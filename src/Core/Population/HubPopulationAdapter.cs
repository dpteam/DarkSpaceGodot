using System;
using System.Collections.Generic;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Station;

namespace DarkSpace.Core.Population;

/// <summary>NPC населения, готовый для 3D-хаба/ростера: участник, сэмпл присутствия и якорь.</summary>
public sealed class HubPopulationOccupant
{
    internal HubPopulationOccupant(int npcId, NpcPopulationMember member, HubPresenceSample sample, PopulationLod lod, string anchorKey)
    {
        NpcId = npcId;
        Member = member;
        Sample = sample;
        Lod = lod;
        AnchorKey = anchorKey;
    }

    /// <summary>Стабильный синтетический id NPC в <see cref="HubPresenceRoster"/>.</summary>
    public int NpcId { get; }

    /// <summary>Участник населения.</summary>
    public NpcPopulationMember Member { get; }

    /// <summary>Сэмпл присутствия для <see cref="HubPresenceRoster"/>.</summary>
    public HubPresenceSample Sample { get; }

    /// <summary>Уровень детализации.</summary>
    public PopulationLod Lod { get; }

    /// <summary>Стабильный ключ якоря.</summary>
    public string AnchorKey { get; }

    /// <summary>Отображаемое имя для подписи в хабе.</summary>
    public string DisplayName => Sample.Name ?? Member.Name;

    /// <summary>Строка-подсказка для HUD: раса · имя · роль.</summary>
    public string Prompt => $"{Member.RaceLabel} · {DisplayName} · {Member.RoleTitle}";
}

/// <summary>Результат синхронизации населения с <see cref="HubPresenceRoster"/>.</summary>
public sealed class HubPopulationSyncResult
{
    internal HubPopulationSyncResult(
        PopulationFrame frame,
        IReadOnlyList<HubPopulationOccupant> occupants,
        int added,
        int removed,
        int count)
    {
        Frame = frame;
        Occupants = occupants;
        Added = added;
        Removed = removed;
        Count = count;
    }

    /// <summary>Кадр стриминга/планировщика.</summary>
    public PopulationFrame Frame { get; }

    /// <summary>NPC, синхронизированные в этом кадре.</summary>
    public IReadOnlyList<HubPopulationOccupant> Occupants { get; }

    /// <summary>Сколько NPC добавлено/обновлено.</summary>
    public int Added { get; }

    /// <summary>Сколько NPC убрано из ростера (ушли из LOD).</summary>
    public int Removed { get; }

    /// <summary>Текущее число NPC адаптера в ростере.</summary>
    public int Count { get; }
}

/// <summary>
/// Адаптер населения к существующему хабу: превращает кадр <see cref="PopulationPlanner"/>
/// в сэмплы <see cref="HubPresenceRoster"/> и данные для 3D-представления/диалогов.
/// </summary>
/// <remarks>
/// Не меняет <c>StationHubView</c>, <c>StationNpcCatalog</c> и тесты хаба: синтетические id NPC
/// лежат в диапазоне <see cref="NpcIdBase"/>+, поэтому не пересекаются с сетевыми id игроков;
/// метод <see cref="PopulateRoster"/> удаляет только свои id. Результат детерминирован по
/// <c>(plan, slot, view)</c>.
/// </remarks>
public sealed class HubPopulationAdapter
{
    /// <summary>Начало диапазона синтетических id NPC в <see cref="HubPresenceRoster"/>.</summary>
    public const int NpcIdBase = 1_000_000;

    /// <summary>Максимальный id NPC адаптера (по числу адресуемых слотов населения).</summary>
    public const int MaxNpcSlots = PopulationSlotLimits.MaxSlots;

    private readonly HashSet<int> _managedIds = new();

    /// <summary>Создаёт адаптер для плана населения.</summary>
    /// <param name="plan">План населения.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    public HubPopulationAdapter(PopulationPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        Plan = plan;
    }

    /// <summary>План населения.</summary>
    public PopulationPlan Plan { get; }

    /// <summary>Число NPC, которыми сейчас управляет адаптер.</summary>
    public int ManagedCount => _managedIds.Count;

    /// <summary>Стабильный синтетический id NPC для слота.</summary>
    /// <param name="slot">Номер слота.</param>
    public static int NpcIdForSlot(int slot) => NpcIdBase + Math.Clamp(slot, 0, MaxNpcSlots - 1);

    /// <summary>Возвращает определение архетипа из существующего <see cref="NpcCatalog"/> для участника.</summary>
    /// <param name="member">Участник населения.</param>
    public static NpcArchetypeDefinition CatalogArchetype(NpcPopulationMember member)
    {
        ArgumentNullException.ThrowIfNull(member);
        return NpcCatalog.GetArchetype(member.Archetype);
    }

    /// <summary>Строит сэмпл присутствия хаба для участника в заданной точке.</summary>
    /// <param name="member">Участник населения.</param>
    /// <param name="x">Локальная X, метры.</param>
    /// <param name="y">Локальная высота, метры.</param>
    /// <param name="z">Локальная Z, метры.</param>
    /// <param name="yaw">Поворот, радианы.</param>
    public static HubPresenceSample BuildSample(NpcPopulationMember member, float x, float y, float z, float yaw)
    {
        ArgumentNullException.ThrowIfNull(member);
        float safeX = Math.Clamp(x, HubPresenceRoster.MinX, HubPresenceRoster.MaxX);
        float safeY = Math.Clamp(y, HubPresenceRoster.MinY, HubPresenceRoster.MaxY);
        float safeZ = Math.Clamp(z, HubPresenceRoster.MinZ, HubPresenceRoster.MaxZ);
        string name = member.Name.Length > HubPresenceRoster.MaxNameLength
            ? member.Name[..HubPresenceRoster.MaxNameLength]
            : member.Name;
        return new HubPresenceSample(NpcIdForSlot(member.Slot), name, safeX, safeY, safeZ, HubPresenceRoster.NormalizeYaw(yaw));
    }

    /// <summary>Строит список NPC хаба из кадра планировщика (активные + видимые).</summary>
    /// <param name="frame">Кадр стриминга.</param>
    /// <param name="includeBackground">Включать ли фоновые NPC (по умолчанию нет).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="frame"/> равен <see langword="null"/>.</exception>
    public IReadOnlyList<HubPopulationOccupant> BuildOccupants(PopulationFrame frame, bool includeBackground = false)
    {
        ArgumentNullException.ThrowIfNull(frame);
        var result = new List<HubPopulationOccupant>(frame.Active.Count + frame.Visible.Count);
        AddPlaced(result, frame.Active, includeBackground);
        AddPlaced(result, frame.Visible, includeBackground);
        if (includeBackground)
        {
            AddPlaced(result, frame.Background, true);
        }

        result.Sort((a, b) => a.Member.Slot.CompareTo(b.Member.Slot));
        return result.AsReadOnly();
    }

    /// <summary>
    /// Синхронизирует активных/видимых NPC с <see cref="HubPresenceRoster"/>: обновляет свои id
    /// и убирает те, что ушли из LOD. Чужие id (реальные игроки) не затрагиваются.
    /// </summary>
    /// <param name="roster">Ростер присутствия хаба.</param>
    /// <param name="frame">Кадр стриминга населения.</param>
    /// <param name="includeBackground">Включать ли фоновых NPC.</param>
    /// <returns>Результат синхронизации.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="roster"/> или <paramref name="frame"/> равны <see langword="null"/>.</exception>
    public HubPopulationSyncResult PopulateRoster(HubPresenceRoster roster, PopulationFrame frame, bool includeBackground = false)
    {
        ArgumentNullException.ThrowIfNull(roster);
        ArgumentNullException.ThrowIfNull(frame);
        IReadOnlyList<HubPopulationOccupant> occupants = BuildOccupants(frame, includeBackground);
        var current = new HashSet<int>();
        int added = 0;
        for (int i = 0; i < occupants.Count; i++)
        {
            HubPopulationOccupant occupant = occupants[i];
            current.Add(occupant.NpcId);
            if (roster.Upsert(occupant.Sample, out _))
            {
                added++;
            }
        }

        int removed = 0;
        var stale = new List<int>();
        foreach (int id in _managedIds)
        {
            if (!current.Contains(id))
            {
                stale.Add(id);
            }
        }

        stale.Sort();
        for (int i = 0; i < stale.Count; i++)
        {
            if (roster.Remove(stale[i]))
            {
                removed++;
            }

            _managedIds.Remove(stale[i]);
        }

        foreach (int id in current)
        {
            _managedIds.Add(id);
        }

        return new HubPopulationSyncResult(frame, occupants, added, removed, _managedIds.Count);
    }

    /// <summary>Убирает всех NPC, добавленных адаптером, из ростера (закрытие/смена места).</summary>
    /// <param name="roster">Ростер присутствия.</param>
    /// <returns>Сколько записей удалено.</returns>
    public int ClearFromRoster(HubPresenceRoster roster)
    {
        ArgumentNullException.ThrowIfNull(roster);
        var ids = new List<int>(_managedIds);
        ids.Sort();
        int removed = 0;
        for (int i = 0; i < ids.Count; i++)
        {
            if (roster.Remove(ids[i]))
            {
                removed++;
            }
        }

        _managedIds.Clear();
        return removed;
    }

    /// <summary>Возвращает подходящий для хаба слой/этаж по умолчанию по имени квартала.</summary>
    /// <param name="member">Участник населения.</param>
    public static string HubAnchorLabel(NpcPopulationMember member)
    {
        ArgumentNullException.ThrowIfNull(member);
        return PopulationCatalog.AnchorLabel(member.AnchorKind) + " · " + member.DistrictName;
    }

    private static void AddPlaced(List<HubPopulationOccupant> result, IReadOnlyList<PopulationPlacedMember> members, bool include)
    {
        for (int i = 0; i < members.Count; i++)
        {
            PopulationPlacedMember placed = members[i];
            if (!include && placed.Lod == PopulationLod.Background)
            {
                continue;
            }

            HubPresenceSample sample = BuildSample(placed.Member, placed.X, placed.Y, placed.Z, placed.YawRadians);
            result.Add(new HubPopulationOccupant(
                NpcIdForSlot(placed.Slot),
                placed.Member,
                sample,
                placed.Lod,
                placed.AnchorKey));
        }
    }

    /// <summary>Возвращает колонку/роль фракции для HUD-подсказки хаба.</summary>
    /// <param name="member">Участник населения.</param>
    public static string FactionLine(NpcPopulationMember member)
    {
        ArgumentNullException.ThrowIfNull(member);
        return member.FactionName + " · " + member.CultureName;
    }
}
