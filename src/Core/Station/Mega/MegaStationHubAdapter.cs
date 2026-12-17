using System;
using System.Collections.Generic;
using DarkSpace.Core.StationGen;

namespace DarkSpace.Core.Station.Mega;

/// <summary>Статус привязки комнаты мега-плана к текущему 3D-хабу.</summary>
public enum MegaHubMappingStatus
{
    /// <summary>Комната отображается на существующую зону текущего хаба.</summary>
    Mapped = 0,

    /// <summary>Комната-якорь службы: визуальной оболочки в текущем хабе ещё нет (будущая комната/терминал).</summary>
    Anchor = 1,

    /// <summary>Скрытая/тайная комната (в текущем хабе не представлена).</summary>
    Secret = 2,
}

/// <summary>Привязка комнаты мега-плана к зоне текущего 3D-хаба.</summary>
/// <param name="MegaRoomId">Идентификатор комнаты мега-плана.</param>
/// <param name="Kind">Тип комнаты.</param>
/// <param name="Code">Код комнаты (например, <c>A-07</c>).</param>
/// <param name="Name">Название комнаты.</param>
/// <param name="HubZoneId">Зона текущего хаба или пустая строка.</param>
/// <param name="Status">Статус привязки.</param>
public sealed record MegaHubRoomMapping(
    int MegaRoomId,
    MegaRoomKind Kind,
    string Code,
    string Name,
    string HubZoneId,
    MegaHubMappingStatus Status);

/// <summary>Слот-якорь интерактива: связывает слот мега-плана с точкой взаимодействия хаба.</summary>
/// <param name="RoomId">Комната мега-плана.</param>
/// <param name="SlotIndex">Порядковый номер слота в комнате.</param>
/// <param name="SlotKind">Тип слота.</param>
/// <param name="Label">Подпись слота.</param>
/// <param name="HubInteractableId">Идентификатор интерактива (например, <c>npc:clerk</c>).</param>
/// <param name="IsKnownInCurrentHub">Истина, если интерактив уже существует в текущем 3D-хабе.</param>
public sealed record MegaHubAnchor(
    int RoomId,
    int SlotIndex,
    SlotKind SlotKind,
    string Label,
    string HubInteractableId,
    bool IsKnownInCurrentHub);

/// <summary>Результат адаптации мега-плана к текущему 3D-хабу (данные для будущего расширения и UI).</summary>
public sealed class MegaStationHubPlan
{
    /// <summary>Сидовые/метаданные станции.</summary>
    public ulong StationSeed { get; init; }

    /// <summary>Название станции.</summary>
    public string StationName { get; init; } = string.Empty;

    /// <summary>Идентификатор типа станции.</summary>
    public string StationTypeId { get; init; } = string.Empty;

    /// <summary>Тир станции.</summary>
    public MegaStationTier Tier { get; init; }

    /// <summary>Комната входа (док) мега-плана.</summary>
    public int EntryRoomId { get; init; }

    /// <summary>Комната, отображаемая в центральный зал текущего хаба (конкорс), или -1.</summary>
    public int CentralHubRoomId { get; init; } = -1;

    /// <summary>Истина, если обязательные зоны текущего хаба (конкорс, док, контракты, бар, кубрик) найдены.</summary>
    public bool CanOpenCurrentHub { get; init; }

    /// <summary>Привязки всех комнат мега-плана (в порядке Id).</summary>
    public IReadOnlyList<MegaHubRoomMapping> Rooms { get; init; } = Array.Empty<MegaHubRoomMapping>();

    /// <summary>Все слоты-якоря интерактивов текущего хаба.</summary>
    public IReadOnlyList<MegaHubAnchor> Anchors { get; init; } = Array.Empty<MegaHubAnchor>();

    /// <summary>Число комнат, отображённых на зоны текущего хаба.</summary>
    public int MappedRoomCount { get; init; }

    /// <summary>Число комнат-якорей без визуальной оболочки.</summary>
    public int AnchorRoomCount { get; init; }

    /// <summary>Число тайных комнат.</summary>
    public int SecretRoomCount { get; init; }

    /// <summary>Число слотов-якорей, известных текущему хабу.</summary>
    public int KnownHubSlotCount { get; init; }
}

/// <summary>Адаптер мега-плана к текущему 3D-хабу: зоны, якоря интерактивов и статусы комнат.</summary>
public static class MegaStationHubAdapter
{
    private static readonly (MegaRoomKind Kind, string Zone)[] HubZones =
    {
        (MegaRoomKind.Concourse, "concourse"),
        (MegaRoomKind.Dock, "gate_hall"),
        (MegaRoomKind.ContractOffice, "mission_office"),
        (MegaRoomKind.Bar, "bar"),
        (MegaRoomKind.Chapel, "chapel"),
        (MegaRoomKind.CrewQuarters, "crew_quarters"),
    };

    private static readonly string[] RequiredZones =
    {
        "concourse", "gate_hall", "mission_office", "bar", "crew_quarters",
    };

    /// <summary>Строит план адаптации мега-плана к текущему 3D-хабу.</summary>
    /// <param name="plan">Мега-план станции.</param>
    /// <returns>Данные привязки комнат и слотов-якорей.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    public static MegaStationHubPlan Build(MegaStationPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var usedZones = new HashSet<string>(StringComparer.Ordinal);
        var mappings = new List<MegaHubRoomMapping>(plan.Rooms.Count);
        var anchors = new List<MegaHubAnchor>();
        int mappedRooms = 0;
        int anchorRooms = 0;
        int secretRooms = 0;
        int knownHubSlots = 0;
        int centralHubRoomId = -1;

        for (int i = 0; i < plan.Rooms.Count; i++)
        {
            StationRoom room = plan.Rooms[i];
            if (room.IsSecret)
            {
                secretRooms++;
                mappings.Add(new MegaHubRoomMapping(
                    room.Id, room.Kind, room.Code, room.Name, string.Empty, MegaHubMappingStatus.Secret));
                continue;
            }

            string zone = string.Empty;
            for (int z = 0; z < HubZones.Length; z++)
            {
                if (HubZones[z].Kind == room.Kind)
                {
                    zone = HubZones[z].Zone;
                    break;
                }
            }

            if (zone.Length > 0 && usedZones.Add(zone))
            {
                mappedRooms++;
                mappings.Add(new MegaHubRoomMapping(
                    room.Id, room.Kind, room.Code, room.Name, zone, MegaHubMappingStatus.Mapped));
                if (zone == "concourse")
                {
                    centralHubRoomId = room.Id;
                }
            }
            else
            {
                anchorRooms++;
                mappings.Add(new MegaHubRoomMapping(
                    room.Id, room.Kind, room.Code, room.Name, string.Empty, MegaHubMappingStatus.Anchor));
            }

            for (int s = 0; s < room.Slots.Count; s++)
            {
                StationSlot slot = room.Slots[s];
                if (string.IsNullOrEmpty(slot.HubInteractableId))
                {
                    continue;
                }

                bool known = IsKnownInCurrentHub(slot.HubInteractableId);
                if (known)
                {
                    knownHubSlots++;
                }

                anchors.Add(new MegaHubAnchor(
                    room.Id,
                    slot.Id,
                    slot.Kind,
                    slot.Label,
                    slot.HubInteractableId,
                    known));
            }
        }

        bool canOpen = centralHubRoomId >= 0;
        if (canOpen)
        {
            for (int z = 0; z < RequiredZones.Length; z++)
            {
                if (!usedZones.Contains(RequiredZones[z]))
                {
                    canOpen = false;
                    break;
                }
            }
        }

        return new MegaStationHubPlan
        {
            StationSeed = plan.StationSeed,
            StationName = plan.Name,
            StationTypeId = plan.StationTypeId,
            Tier = plan.Tier,
            EntryRoomId = plan.EntryRoomId,
            CentralHubRoomId = centralHubRoomId,
            CanOpenCurrentHub = canOpen,
            Rooms = mappings,
            Anchors = anchors,
            MappedRoomCount = mappedRooms,
            AnchorRoomCount = anchorRooms,
            SecretRoomCount = secretRooms,
            KnownHubSlotCount = knownHubSlots,
        };
    }

    /// <summary>Проверяет, существует ли интерактив с указанным id в текущем 3D-хабе.</summary>
    /// <param name="interactableId">Идентификатор интерактива.</param>
    public static bool IsKnownInCurrentHub(string interactableId)
    {
        if (string.IsNullOrEmpty(interactableId))
        {
            return false;
        }

        // npc:station_ai есть в каталоге NPC, но в текущем 3D-хабе пока нет физической точки.
        return !string.Equals(interactableId, "npc:station_ai", StringComparison.Ordinal);
    }
}
