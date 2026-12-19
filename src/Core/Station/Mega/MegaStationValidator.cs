using System;
using System.Collections.Generic;
using DarkSpace.Core.StationGen;

namespace DarkSpace.Core.Station.Mega;

/// <summary>
/// Валидатор мега-плана станции: метаданные, палубы, геометрия, связи, обязательные службы,
/// достижимость от дока, циклы/петли, тайны, слухи, указатели и план стриминга.
/// </summary>
public static class MegaStationValidator
{
    private const int MaxGridDimension = 520;
    private const int MaxSecretRewardCredits = 100000;
    private const double MinRoomCeilingMeters = 2.6;
    private const double MaxCellSizeMeters = 4.0;
    private const double MinCellSizeMeters = 1.5;
    private const double MaxDeckHeightMeters = 16.0;
    private const double MinDeckHeightMeters = 3.0;

    private static readonly string[] HubZoneIds =
    {
        "concourse", "gate_hall", "mission_office", "bar", "chapel", "crew_quarters",
    };

    /// <summary>Проверяет мега-план станции и возвращает список нарушений.</summary>
    /// <param name="plan">План станции; <see langword="null"/> даёт невалидный результат.</param>
    public static MegaStationValidationResult Validate(MegaStationPlan? plan)
    {
        var errors = new List<string>();
        if (plan is null)
        {
            errors.Add("План станции равен null.");
            return new MegaStationValidationResult(errors);
        }

        ValidateMetadata(plan, errors);
        if (plan.Decks is null || plan.Rooms is null || plan.Connections is null
            || plan.Secrets is null || plan.Signs is null || plan.Rumors is null
            || plan.News is null || plan.Streaming is null)
        {
            errors.Add("Один из обязательных списков плана равен null.");
            return new MegaStationValidationResult(errors);
        }

        ValidateScale(plan, errors);
        ValidateDecks(plan, errors);
        ValidateRooms(plan, errors);
        if (errors.Count > 0 && (plan.Rooms.Count == 0 || plan.Decks.Count == 0))
        {
            return new MegaStationValidationResult(errors);
        }

        ValidateConnections(plan, errors);
        ValidateReachabilityAndServices(plan, errors);
        ValidateSecrets(plan, errors);
        ValidateSigns(plan, errors);
        ValidateRumorsAndNews(plan, errors);
        ValidateStreaming(plan, errors);
        return new MegaStationValidationResult(errors);
    }

    private static void ValidateMetadata(MegaStationPlan plan, List<string> errors)
    {
        if (plan.GalaxyIndex < 0 || plan.GalaxyIndex >= Generation.GalaxyGenerator.MaxGalaxyCount)
        {
            errors.Add($"Индекс галактики вне диапазона: {plan.GalaxyIndex}.");
        }

        if (plan.SystemIndex < 0 || plan.SystemIndex >= MegaStationGenerator.MaxSystemIndexExclusive)
        {
            errors.Add($"Индекс системы вне диапазона: {plan.SystemIndex}.");
        }

        if (plan.StationIndex < 0 || plan.StationIndex >= MegaStationGenerator.MaxStationIndexExclusive)
        {
            errors.Add($"Индекс станции вне диапазона: {plan.StationIndex}.");
        }

        StationTypeDefinition? typeDef = StationCatalog.FindStationType(plan.StationTypeId ?? string.Empty);
        if (typeDef is null)
        {
            errors.Add($"Неизвестный тип станции: «{plan.StationTypeId}».");
        }
        else if (typeDef.SizeClass != plan.SizeClass)
        {
            errors.Add($"Класс размера {plan.SizeClass} не совпадает с типом станции {plan.StationTypeId} ({typeDef.SizeClass}).");
        }

        if (!Enum.IsDefined(typeof(MegaStationTier), plan.Tier))
        {
            errors.Add($"Неизвестный тир станции: {plan.Tier}.");
        }

        if (!Enum.IsDefined(typeof(Data.FactionType), plan.Faction))
        {
            errors.Add($"Неизвестная фракция: {plan.Faction}.");
        }

        if (!Enum.IsDefined(typeof(PlanetsExtra.SettlementCulture), plan.Culture))
        {
            errors.Add($"Неизвестный культурный уклад: {plan.Culture}.");
        }

        if (string.IsNullOrWhiteSpace(plan.StationTypeName))
        {
            errors.Add("Пустое имя типа станции.");
        }

        if (string.IsNullOrWhiteSpace(plan.ReligionId) || string.IsNullOrWhiteSpace(plan.ReligionName))
        {
            errors.Add("Пустая религия станции.");
        }

        if (plan.TechLevel < 1 || plan.TechLevel > 10)
        {
            errors.Add($"Уровень технологий вне диапазона 1..10: {plan.TechLevel}.");
        }

        if (plan.Wealth < 1 || plan.Wealth > 10)
        {
            errors.Add($"Уровень богатства вне диапазона 1..10: {plan.Wealth}.");
        }

        if (string.IsNullOrWhiteSpace(plan.Name) || string.IsNullOrWhiteSpace(plan.RegistryCode)
            || string.IsNullOrWhiteSpace(plan.Description))
        {
            errors.Add("Пустые имя, код или описание станции.");
        }

        if (plan.Population < 0 || plan.Population > MegaStationConfig.MaxPopulationSupported)
        {
            errors.Add($"Население вне диапазона 0..{MegaStationConfig.MaxPopulationSupported}: {plan.Population}.");
        }
    }

    private static void ValidateScale(MegaStationPlan plan, List<string> errors)
    {
        if (!double.IsFinite(plan.CellSizeMeters)
            || plan.CellSizeMeters < MinCellSizeMeters || plan.CellSizeMeters > MaxCellSizeMeters)
        {
            errors.Add($"Размер ячейки плана вне диапазона {MinCellSizeMeters}..{MaxCellSizeMeters} м: {plan.CellSizeMeters}.");
        }

        if (!double.IsFinite(plan.DeckHeightMeters)
            || plan.DeckHeightMeters < MinDeckHeightMeters || plan.DeckHeightMeters > MaxDeckHeightMeters)
        {
            errors.Add($"Высота палубы вне диапазона {MinDeckHeightMeters}..{MaxDeckHeightMeters} м: {plan.DeckHeightMeters}.");
        }
    }

    private static void ValidateDecks(MegaStationPlan plan, List<string> errors)
    {
        if (plan.Decks.Count < MegaStationConfig.MinDecksSupported || plan.Decks.Count > MegaStationConfig.MaxDecksSupported)
        {
            errors.Add($"Число палуб вне диапазона {MegaStationConfig.MinDecksSupported}..{MegaStationConfig.MaxDecksSupported}: {plan.Decks.Count}.");
        }

        var codes = new HashSet<string>(StringComparer.Ordinal);
        var seenRooms = new HashSet<int>();
        for (int d = 0; d < plan.Decks.Count; d++)
        {
            StationDeck deck = plan.Decks[d];
            if (deck.Index != d)
            {
                errors.Add($"Индекс палубы {deck.Index} не совпадает с позицией {d}.");
            }

            if (string.IsNullOrWhiteSpace(deck.Code) || !codes.Add(deck.Code))
            {
                errors.Add($"Пустой или повторяющийся код палубы: «{deck.Code}».");
            }

            if (string.IsNullOrWhiteSpace(deck.Name) || string.IsNullOrWhiteSpace(deck.Description))
            {
                errors.Add($"Палуба {d}: пустое имя или описание.");
            }

            if (!Enum.IsDefined(typeof(StationDeckTheme), deck.Theme))
            {
                errors.Add($"Палуба {d}: неизвестная тема {deck.Theme}.");
            }

            if (deck.GridWidth < 12 || deck.GridWidth > MaxGridDimension || deck.GridDepth < 12 || deck.GridDepth > MaxGridDimension)
            {
                errors.Add($"Палуба {d}: размер сетки вне диапазона 12..{MaxGridDimension} ({deck.GridWidth}x{deck.GridDepth}).");
            }

            if (!double.IsFinite(deck.CeilingMeters) || deck.CeilingMeters < MinRoomCeilingMeters
                || deck.CeilingMeters > plan.DeckHeightMeters)
            {
                errors.Add($"Палуба {d}: потолок {deck.CeilingMeters} вне диапазона 2.6..{plan.DeckHeightMeters} м.");
            }

            if (deck.RoomIds is null || deck.RoomIds.Count == 0)
            {
                errors.Add($"Палуба {d}: пустой список комнат.");
                continue;
            }

            if (deck.RoomIds.Count > MegaStationConfig.MaxRoomsPerDeck)
            {
                errors.Add($"Палуба {d}: слишком много комнат ({deck.RoomIds.Count} > {MegaStationConfig.MaxRoomsPerDeck}).");
            }

            for (int i = 0; i < deck.RoomIds.Count; i++)
            {
                int roomId = deck.RoomIds[i];
                if (roomId < 0 || roomId >= plan.Rooms.Count)
                {
                    errors.Add($"Палуба {d}: ссылка на несуществующую комнату {roomId}.");
                    continue;
                }

                if (!seenRooms.Add(roomId))
                {
                    errors.Add($"Комната {roomId} указана в нескольких палубах или дважды.");
                }

                if (plan.Rooms[roomId].DeckIndex != d)
                {
                    errors.Add($"Комната {roomId} указана на палубе {d}, но имеет DeckIndex {plan.Rooms[roomId].DeckIndex}.");
                }
            }
        }
    }

    private static void ValidateRooms(MegaStationPlan plan, List<string> errors)
    {
        if (plan.Rooms.Count < MegaStationConfig.MinRoomsSupported || plan.Rooms.Count > MegaStationConfig.MaxRoomsSupported)
        {
            errors.Add($"Число комнат вне диапазона {MegaStationConfig.MinRoomsSupported}..{MegaStationConfig.MaxRoomsSupported}: {plan.Rooms.Count}.");
        }

        var codes = new HashSet<string>(StringComparer.Ordinal);
        var hubZones = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < plan.Rooms.Count; i++)
        {
            StationRoom room = plan.Rooms[i];
            if (room.Id != i)
            {
                errors.Add($"Комната {i}: Id {room.Id} не совпадает с позицией.");
            }

            if (!Enum.IsDefined(typeof(MegaRoomKind), room.Kind) || !MegaStationCatalog.TryGetRoom(room.Kind, out MegaRoomDefinition? def) || def is null)
            {
                errors.Add($"Комната {i}: неизвестный тип {room.Kind}.");
                continue;
            }

            if (!string.Equals(room.TypeId, def.Id, StringComparison.Ordinal))
            {
                errors.Add($"Комната {i}: TypeId «{room.TypeId}» не совпадает с каталогом «{def.Id}».");
            }

            if (room.DeckIndex < 0 || room.DeckIndex >= plan.Decks.Count)
            {
                errors.Add($"Комната {i}: DeckIndex вне диапазона: {room.DeckIndex}.");
                continue;
            }

            if (!Contains(plan.Decks[room.DeckIndex].RoomIds, i))
            {
                errors.Add($"Комната {i}: отсутствует в списке RoomIds своей палубы {room.DeckIndex}.");
            }

            if (string.IsNullOrWhiteSpace(room.Name) || string.IsNullOrWhiteSpace(room.SignText)
                || string.IsNullOrWhiteSpace(room.Description) || string.IsNullOrWhiteSpace(room.Code)
                || !codes.Add(room.Code))
            {
                errors.Add($"Комната {i}: пустые или повторяющиеся имя/вывеска/описание/код «{room.Code}».");
            }

            if (room.SizeWeight != def.SizeWeight || room.SizeWeight < 1 || room.SizeWeight > 3)
            {
                errors.Add($"Комната {i}: SizeWeight {room.SizeWeight} не совпадает с каталогом ({def.SizeWeight}).");
            }

            if (room.Service != def.Service)
            {
                errors.Add($"Комната {i}: служба {room.Service} не совпадает с каталогом ({def.Service}).");
            }

            if (room.Services is null || room.Services.Count > 1
                || (def.Service.HasValue && (room.Services.Count != 1 || room.Services[0] != def.Service.Value))
                || (!def.Service.HasValue && room.Services.Count != 0))
            {
                errors.Add($"Комната {i}: некорректный список служб.");
            }

            if (room.IsSecret && !Contains(MegaStationCatalog.HiddenOnlyRooms, room.Kind))
            {
                errors.Add($"Комната {i}: скрытой может быть только тайная комната каталога ({room.Kind}).");
            }

            if (!room.IsSecret && Contains(MegaStationCatalog.HiddenOnlyRooms, room.Kind))
            {
                errors.Add($"Комната {i}: тайная комната каталога ({room.Kind}) не может быть обычной.");
            }

            if (room.IsSecret && plan.Decks[room.DeckIndex].IsSecret == false && room.Kind == MegaRoomKind.TransitHub)
            {
                errors.Add($"Комната {i}: TransitHub не может быть тайной.");
            }

            if (room.Width < 6 || room.Depth < 6 || room.AreaCells < 36)
            {
                errors.Add($"Комната {i}: слишком мала ({room.Width}x{room.Depth}).");
            }

            if (!double.IsFinite(room.CeilingMeters) || room.CeilingMeters < MinRoomCeilingMeters
                || room.CeilingMeters > plan.Decks[room.DeckIndex].CeilingMeters + 0.0001)
            {
                errors.Add($"Комната {i}: потолок {room.CeilingMeters} м не согласован с палубой {room.DeckIndex}.");
            }

            StationDeck deck = plan.Decks[room.DeckIndex];
            if (room.X < 0 || room.Y < 0 || room.X + room.Width > deck.GridWidth || room.Y + room.Depth > deck.GridDepth)
            {
                errors.Add($"Комната {i}: выходит за границы палубы {room.DeckIndex} ({room.X},{room.Y} {room.Width}x{room.Depth} vs {deck.GridWidth}x{deck.GridDepth}).");
            }

            if (room.Slots is null || room.Slots.Count == 0)
            {
                errors.Add($"Комната {i}: нет слотов.");
            }
            else
            {
                for (int s = 0; s < room.Slots.Count; s++)
                {
                    StationSlot slot = room.Slots[s];
                    if (slot.Id != s)
                    {
                        errors.Add($"Комната {i}: Id слота {slot.Id} не совпадает с позицией {s}.");
                    }

                    if (!Enum.IsDefined(typeof(SlotKind), slot.Kind) || string.IsNullOrWhiteSpace(slot.Label))
                    {
                        errors.Add($"Комната {i}: некорректный слот {s}.");
                    }

                    if (!string.IsNullOrEmpty(slot.HubInteractableId)
                        && !Contains(MegaStationCatalog.KnownHubInteractableIds, slot.HubInteractableId))
                    {
                        errors.Add($"Комната {i}: слот {s} ссылается на неизвестный интерактив «{slot.HubInteractableId}».");
                    }
                }
            }

            if (room.IsHubAnchor)
            {
                if (!Contains(HubZoneIds, room.HubRoomId) || !hubZones.Add(room.HubRoomId))
                {
                    errors.Add($"Комната {i}: некорректная или повторяющаяся привязка к хабу «{room.HubRoomId}».");
                }
            }
            else if (!string.IsNullOrEmpty(room.HubRoomId))
            {
                errors.Add($"Комната {i}: HubRoomId задан без IsHubAnchor.");
            }

            if (string.IsNullOrWhiteSpace(room.IconKey) || string.IsNullOrWhiteSpace(room.AmbientSoundId)
                || !IsHexColor(room.LightColorHex) || room.LightLevelPercent < 0 || room.LightLevelPercent > 100)
            {
                errors.Add($"Комната {i}: некорректные атмосфера/иконка/свет.");
            }
        }

        // Пересечения прямоугольников и требования к палубам.
        for (int d = 0; d < plan.Decks.Count; d++)
        {
            StationDeck deck = plan.Decks[d];
            var normalOnDeck = 0;
            for (int i = 0; i < deck.RoomIds.Count; i++)
            {
                int roomId = deck.RoomIds[i];
                if (roomId < 0 || roomId >= plan.Rooms.Count)
                {
                    continue;
                }

                StationRoom room = plan.Rooms[roomId];
                if (deck.IsSecret && !room.IsSecret)
                {
                    errors.Add($"Секретная палуба {d} содержит обычную комнату {roomId}.");
                }

                if (!room.IsSecret)
                {
                    normalOnDeck++;
                }

                for (int j = i + 1; j < deck.RoomIds.Count; j++)
                {
                    int otherId = deck.RoomIds[j];
                    if (otherId < 0 || otherId >= plan.Rooms.Count)
                    {
                        continue;
                    }

                    StationRoom other = plan.Rooms[otherId];
                    if (room.X < other.X + other.Width && other.X < room.X + room.Width
                        && room.Y < other.Y + other.Depth && other.Y < room.Y + room.Depth)
                    {
                        errors.Add($"Палуба {d}: комнаты {roomId} и {otherId} пересекаются.");
                    }
                }
            }

            if (!deck.IsSecret && normalOnDeck == 0)
            {
                errors.Add($"Обычная палуба {d} не содержит обычных комнат.");
            }
        }
    }

    private static void ValidateConnections(MegaStationPlan plan, List<string> errors)
    {
        var pairs = new HashSet<ulong>();
        for (int i = 0; i < plan.Connections.Count; i++)
        {
            StationConnection c = plan.Connections[i];
            if (c.Id != i)
            {
                errors.Add($"Связь {i}: Id {c.Id} не совпадает с позицией.");
            }

            if (c.RoomAId < 0 || c.RoomAId >= plan.Rooms.Count || c.RoomBId < 0 || c.RoomBId >= plan.Rooms.Count)
            {
                errors.Add($"Связь {i}: ссылка на несуществующую комнату ({c.RoomAId}, {c.RoomBId}).");
                continue;
            }

            if (c.RoomAId == c.RoomBId)
            {
                errors.Add($"Связь {i}: петля на комнате {c.RoomAId}.");
                continue;
            }

            int low = Math.Min(c.RoomAId, c.RoomBId);
            int high = Math.Max(c.RoomAId, c.RoomBId);
            ulong key = ((ulong)(uint)low << 32) | (uint)high;
            if (!pairs.Add(key))
            {
                errors.Add($"Связь {i}: дубликат пары комнат ({low}, {high}).");
            }

            if (!Enum.IsDefined(typeof(StationConnectionKind), c.Kind))
            {
                errors.Add($"Связь {i}: неизвестный тип {c.Kind}.");
            }

            StationRoom a = plan.Rooms[c.RoomAId];
            StationRoom b = plan.Rooms[c.RoomBId];
            if (c.DeckA != a.DeckIndex || c.DeckB != b.DeckIndex)
            {
                errors.Add($"Связь {i}: палубы не совпадают с комнатами.");
            }

            bool vertical = a.DeckIndex != b.DeckIndex;
            if (c.IsVertical != vertical)
            {
                errors.Add($"Связь {i}: IsVertical не совпадает с палубами комнат.");
            }

            if (vertical)
            {
                if (Math.Abs(a.DeckIndex - b.DeckIndex) != 1)
                {
                    errors.Add($"Связь {i}: вертикальная связь только между соседними палубами ({a.DeckIndex}, {b.DeckIndex}).");
                }

                if (c.Kind is not (StationConnectionKind.Elevator or StationConnectionKind.CargoLift or StationConnectionKind.Stairwell))
                {
                    errors.Add($"Связь {i}: недопустимый тип вертикальной связи {c.Kind}.");
                }
            }
            else if (c.Kind is StationConnectionKind.Elevator or StationConnectionKind.CargoLift or StationConnectionKind.Stairwell)
            {
                errors.Add($"Связь {i}: вертикальный тип {c.Kind} на одной палубе.");
            }

            if ((a.IsSecret || b.IsSecret) && !c.IsSecret)
            {
                errors.Add($"Связь {i}: связь со скрытой комнатой должна быть тайной.");
            }
        }
    }

    private static void ValidateReachabilityAndServices(MegaStationPlan plan, List<string> errors)
    {
        if (plan.EntryRoomId < 0 || plan.EntryRoomId >= plan.Rooms.Count)
        {
            errors.Add($"EntryRoomId вне диапазона: {plan.EntryRoomId}.");
            return;
        }

        StationRoom entry = plan.Rooms[plan.EntryRoomId];
        if (entry.IsSecret || entry.Kind != MegaRoomKind.Dock || entry.DeckIndex != 0 || !entry.HasService(StationServiceKind.Dock))
        {
            errors.Add("Комната входа должна быть обычным доком на главной палубе.");
        }

        int roomCount = plan.Rooms.Count;
        var adjacency = new List<int>[roomCount];
        var allAdjacency = new List<int>[roomCount];
        for (int i = 0; i < roomCount; i++)
        {
            adjacency[i] = new List<int>(4);
            allAdjacency[i] = new List<int>(4);
        }

        for (int i = 0; i < plan.Connections.Count; i++)
        {
            StationConnection c = plan.Connections[i];
            if (c.RoomAId < 0 || c.RoomAId >= roomCount || c.RoomBId < 0 || c.RoomBId >= roomCount)
            {
                continue;
            }

            allAdjacency[c.RoomAId].Add(c.RoomBId);
            allAdjacency[c.RoomBId].Add(c.RoomAId);

            if (!c.IsSecret)
            {
                adjacency[c.RoomAId].Add(c.RoomBId);
                adjacency[c.RoomBId].Add(c.RoomAId);
            }
        }

        bool[] reachable = Bfs(plan.EntryRoomId, adjacency);
        for (int i = 0; i < roomCount; i++)
        {
            StationRoom room = plan.Rooms[i];
            if (!room.IsSecret && !reachable[i])
            {
                errors.Add($"Комната {i} ({room.Kind}) недостижима от дока по обычным связям.");
            }

            if (allAdjacency[i].Count == 0)
            {
                errors.Add($"Комната {i} изолирована (нет ни одной связи).");
            }
        }

        foreach (StationServiceKind service in MegaStationCatalog.MandatoryServices)
        {
            bool found = false;
            for (int i = 0; i < roomCount; i++)
            {
                StationRoom room = plan.Rooms[i];
                if (!room.IsSecret && room.Service == service)
                {
                    found = true;
                    if (!reachable[i])
                    {
                        errors.Add($"Обязательная служба {service} (комната {i}) недостижима от дока.");
                    }
                }
            }

            if (!found)
            {
                errors.Add($"На станции отсутствует обязательная служба {service}.");
            }
        }

        // Службы и залы, гарантированные тиром (больше служб на крупных станциях).
        ValidateGuaranteedRooms(plan, MegaStationCatalog.ExtraServiceRooms(plan.Tier, plan.StationTypeId ?? string.Empty), reachable, errors);
        ValidateGuaranteedRooms(plan, MegaStationCatalog.HallRooms(plan.Tier, plan.StationTypeId ?? string.Empty), reachable, errors);

        // Вертикальные границы между обычными палубами.
        for (int d = 0; d < plan.Decks.Count - 1; d++)
        {
            if (plan.Decks[d].IsSecret || plan.Decks[d + 1].IsSecret)
            {
                continue;
            }

            bool hasVertical = false;
            for (int i = 0; i < plan.Connections.Count; i++)
            {
                StationConnection c = plan.Connections[i];
                if (!c.IsSecret && c.IsVertical && c.Kind == StationConnectionKind.Elevator
                    && ((c.DeckA == d && c.DeckB == d + 1) || (c.DeckA == d + 1 && c.DeckB == d)))
                {
                    hasVertical = true;
                    break;
                }
            }

            if (!hasVertical)
            {
                errors.Add($"Нет лифта между палубами {d} и {d + 1}.");
            }
        }

        // Кольцевые/петлевые коридоры на каждой обычной палубе с 3+ комнатами.
        for (int d = 0; d < plan.Decks.Count; d++)
        {
            StationDeck deck = plan.Decks[d];
            if (deck.IsSecret)
            {
                continue;
            }

            int normalCount = 0;
            for (int i = 0; i < deck.RoomIds.Count; i++)
            {
                // Битая ссылка на комнату уже помечена в ValidateDecks; здесь её пропускаем,
                // чтобы валидатор отдавал отчёт, а не падал с IndexOutOfRange.
                int deckRoomId = deck.RoomIds[i];
                if (deckRoomId < 0 || deckRoomId >= plan.Rooms.Count)
                {
                    continue;
                }

                if (!plan.Rooms[deckRoomId].IsSecret)
                {
                    normalCount++;
                }
            }

            if (normalCount < 3)
            {
                continue;
            }

            bool hasLoop = false;
            for (int i = 0; i < plan.Connections.Count; i++)
            {
                StationConnection c = plan.Connections[i];
                if (!c.IsSecret && c.IsLoop && !c.IsVertical && c.DeckA == d && c.DeckB == d)
                {
                    hasLoop = true;
                    break;
                }
            }

            if (!hasLoop)
            {
                errors.Add($"Палуба {d}: нет кольцевой петли среди обычных связей.");
            }
        }
    }

    private static void ValidateGuaranteedRooms(
        MegaStationPlan plan,
        IReadOnlyList<MegaRequiredRoom> required,
        bool[] reachable,
        List<string> errors)
    {
        for (int r = 0; r < required.Count; r++)
        {
            MegaRequiredRoom requirement = required[r];
            int count = 0;
            bool reachableFound = false;
            for (int i = 0; i < plan.Rooms.Count; i++)
            {
                StationRoom room = plan.Rooms[i];
                if (room.IsSecret || room.Kind != requirement.Kind)
                {
                    continue;
                }

                count++;
                reachableFound |= reachable[i];
            }

            if (count < requirement.Count)
            {
                errors.Add($"Для тира {plan.Tier} не хватает комнат {requirement.Kind}: {count} < {requirement.Count}.");
            }

            if (count > 0 && !reachableFound)
            {
                errors.Add($"Комнаты {requirement.Kind} недостижимы от дока.");
            }
        }
    }

    private static void ValidateSecrets(MegaStationPlan plan, List<string> errors)
    {
        if (plan.Secrets.Count < 1 || plan.Secrets.Count > MegaStationConfig.MaxSecretsSupported)
        {
            errors.Add($"Число тайн вне диапазона 1..{MegaStationConfig.MaxSecretsSupported}: {plan.Secrets.Count}.");
        }

        var referencedSecretRooms = new HashSet<int>();
        var referencedSecrets = new HashSet<int>();
        for (int i = 0; i < plan.Secrets.Count; i++)
        {
            StationSecret secret = plan.Secrets[i];
            if (secret.Id != i)
            {
                errors.Add($"Тайна {i}: Id {secret.Id} не совпадает с позицией.");
            }

            if (!Enum.IsDefined(typeof(StationSecretKind), secret.Kind))
            {
                errors.Add($"Тайна {i}: неизвестный вид {secret.Kind}.");
            }

            if (secret.RoomId < 0 || secret.RoomId >= plan.Rooms.Count)
            {
                errors.Add($"Тайна {i}: RoomId вне диапазона: {secret.RoomId}.");
                continue;
            }

            if (secret.EntryRoomId < 0 || secret.EntryRoomId >= plan.Rooms.Count)
            {
                errors.Add($"Тайна {i}: EntryRoomId вне диапазона: {secret.EntryRoomId}.");
                continue;
            }

            StationRoom secretRoom = plan.Rooms[secret.RoomId];
            StationRoom entryRoom = plan.Rooms[secret.EntryRoomId];
            if (secret.DeckIndex != secretRoom.DeckIndex)
            {
                errors.Add($"Тайна {i}: DeckIndex {secret.DeckIndex} не совпадает с палубой комнаты {secretRoom.DeckIndex}.");
            }

            if (entryRoom.IsSecret)
            {
                errors.Add($"Тайна {i}: входная комната {secret.EntryRoomId} не может быть скрытой.");
            }

            if (secret.IsHiddenRoom)
            {
                if (!secretRoom.IsSecret)
                {
                    errors.Add($"Тайна {i}: IsHiddenRoom=true, но комната {secret.RoomId} не скрытая.");
                }

                if (!referencedSecretRooms.Add(secret.RoomId))
                {
                    errors.Add($"Тайна {i}: скрытая комната {secret.RoomId} уже занята другой тайной.");
                }

                if (secret.ConnectionId < 0 || secret.ConnectionId >= plan.Connections.Count)
                {
                    errors.Add($"Тайна {i}: некорректный ConnectionId {secret.ConnectionId}.");
                }
                else
                {
                    StationConnection c = plan.Connections[secret.ConnectionId];
                    bool linked = (c.RoomAId == secret.RoomId && c.RoomBId == secret.EntryRoomId)
                        || (c.RoomBId == secret.RoomId && c.RoomAId == secret.EntryRoomId);
                    if (!c.IsSecret || !linked)
                    {
                        errors.Add($"Тайна {i}: ConnectionId {secret.ConnectionId} не является тайной связью комнат {secret.RoomId} и {secret.EntryRoomId}.");
                    }
                }
            }
            else
            {
                if (secret.RoomId != secret.EntryRoomId || secretRoom.IsSecret)
                {
                    errors.Add($"Тайна {i}: тайна на месте должна ссылаться на обычную комнату входа.");
                }
            }

            if (string.IsNullOrWhiteSpace(secret.Name) || string.IsNullOrWhiteSpace(secret.Hint)
                || string.IsNullOrWhiteSpace(secret.RumorText))
            {
                errors.Add($"Тайна {i}: пустые имя/подсказка/слух.");
            }

            const StationSecretDetection allDetectionFlags =
                StationSecretDetection.Perception | StationSecretDetection.Profession | StationSecretDetection.Item
                | StationSecretDetection.Rumor | StationSecretDetection.RandomFind | StationSecretDetection.HiddenPassage
                | StationSecretDetection.Puzzle;
            if (secret.Detection == StationSecretDetection.None || (secret.Detection & ~allDetectionFlags) != 0)
            {
                errors.Add($"Тайна {i}: нет допустимого способа обнаружения.");
            }

            if (secret.RequiredSkill < 0 || secret.RequiredSkill > 6)
            {
                errors.Add($"Тайна {i}: RequiredSkill вне диапазона 0..6: {secret.RequiredSkill}.");
            }

            if (secret.LockDifficulty < 0 || secret.LockDifficulty > 5)
            {
                errors.Add($"Тайна {i}: LockDifficulty вне диапазона 0..5: {secret.LockDifficulty}.");
            }

            if (secret.Detection.HasFlag(StationSecretDetection.Profession) && string.IsNullOrWhiteSpace(secret.RequiredProfessionId))
            {
                errors.Add($"Тайна {i}: флаг Profession без RequiredProfessionId.");
            }

            if (secret.Detection.HasFlag(StationSecretDetection.Item) && string.IsNullOrWhiteSpace(secret.RequiredItemId))
            {
                errors.Add($"Тайна {i}: флаг Item без RequiredItemId.");
            }

            if (secret.Detection.HasFlag(StationSecretDetection.RandomFind)
                && (secret.RandomFindChanceBasisPoints < MegaStationSecrets.RandomFindMinBasisPoints
                    || secret.RandomFindChanceBasisPoints > MegaStationSecrets.RandomFindMaxBasisPoints))
            {
                errors.Add($"Тайна {i}: шанс случайной находки вне диапазона.");
            }

            if (!Enum.IsDefined(typeof(StationSecretRewardKind), secret.RewardKind)
                || string.IsNullOrWhiteSpace(secret.RewardLabel)
                || secret.RewardCredits < 0 || secret.RewardCredits > MaxSecretRewardCredits)
            {
                errors.Add($"Тайна {i}: некорректная награда.");
            }

            if (secret.DangerLevel < 1 || secret.DangerLevel > 5)
            {
                errors.Add($"Тайна {i}: DangerLevel вне диапазона 1..5: {secret.DangerLevel}.");
            }

            referencedSecrets.Add(secret.Id);
        }

        // Каждая скрытая комната должна быть привязана к тайне и к тайной связи.
        for (int i = 0; i < plan.Rooms.Count; i++)
        {
            StationRoom room = plan.Rooms[i];
            if (!room.IsSecret)
            {
                continue;
            }

            if (!referencedSecretRooms.Contains(i) && !IsSecretDeck(plan, room.DeckIndex))
            {
                errors.Add($"Скрытая комната {i} не привязана ни к одной тайне.");
            }

            bool hasSecretEdge = false;
            for (int c = 0; c < plan.Connections.Count; c++)
            {
                StationConnection connection = plan.Connections[c];
                if (connection.IsSecret && (connection.RoomAId == i || connection.RoomBId == i))
                {
                    hasSecretEdge = true;
                    break;
                }
            }

            if (!hasSecretEdge)
            {
                errors.Add($"Скрытая комната {i} не имеет тайной связи.");
            }
        }
    }

    private static void ValidateSigns(MegaStationPlan plan, List<string> errors)
    {
        if (plan.Signs.Count == 0)
        {
            errors.Add("Нет указателей/табличек.");
            return;
        }

        var signedRooms = new HashSet<int>();
        for (int i = 0; i < plan.Signs.Count; i++)
        {
            StationSign sign = plan.Signs[i];
            if (sign.Id != i)
            {
                errors.Add($"Указатель {i}: Id {sign.Id} не совпадает с позицией.");
            }

            if (sign.DeckIndex < 0 || sign.DeckIndex >= plan.Decks.Count)
            {
                errors.Add($"Указатель {i}: DeckIndex вне диапазона.");
                continue;
            }

            if (sign.RoomId < 0 || sign.RoomId >= plan.Rooms.Count)
            {
                errors.Add($"Указатель {i}: RoomId вне диапазона.");
                continue;
            }

            if (plan.Rooms[sign.RoomId].DeckIndex != sign.DeckIndex)
            {
                errors.Add($"Указатель {i}: комната не на той палубе.");
            }

            if (string.IsNullOrWhiteSpace(sign.Text) || string.IsNullOrWhiteSpace(sign.Direction)
                || string.IsNullOrWhiteSpace(sign.IconKey))
            {
                errors.Add($"Указатель {i}: пустой текст/направление/иконка.");
            }

            signedRooms.Add(sign.RoomId);
        }

        for (int i = 0; i < plan.Rooms.Count; i++)
        {
            StationRoom room = plan.Rooms[i];
            if (!room.IsSecret && room.Service.HasValue && Contains(MegaStationCatalog.MandatoryServices, room.Service.Value)
                && !signedRooms.Contains(i))
            {
                errors.Add($"Комната обязательной службы {room.Service} ({i}) не имеет указателя.");
            }
        }
    }

    private static void ValidateRumorsAndNews(MegaStationPlan plan, List<string> errors)
    {
        if (plan.Rumors.Count == 0)
        {
            errors.Add("Нет слухов.");
        }

        var secretsWithRumor = new HashSet<int>();
        for (int i = 0; i < plan.Rumors.Count; i++)
        {
            StationRumor rumor = plan.Rumors[i];
            if (rumor.Id != i)
            {
                errors.Add($"Слух {i}: Id {rumor.Id} не совпадает с позицией.");
            }

            if (rumor.RoomId < 0 || rumor.RoomId >= plan.Rooms.Count)
            {
                errors.Add($"Слух {i}: RoomId вне диапазона.");
            }

            if (rumor.SecretId != -1)
            {
                if (rumor.SecretId < 0 || rumor.SecretId >= plan.Secrets.Count)
                {
                    errors.Add($"Слух {i}: SecretId вне диапазона.");
                }
                else
                {
                    secretsWithRumor.Add(rumor.SecretId);
                }
            }

            if (string.IsNullOrWhiteSpace(rumor.Text) || string.IsNullOrWhiteSpace(rumor.Source))
            {
                errors.Add($"Слух {i}: пустой текст или источник.");
            }
        }

        for (int i = 0; i < plan.Secrets.Count; i++)
        {
            if (!secretsWithRumor.Contains(i))
            {
                errors.Add($"Для тайны {i} нет слуха-подсказки.");
            }
        }

        if (plan.News.Count == 0)
        {
            errors.Add("Нет новостей станции.");
        }

        for (int i = 0; i < plan.News.Count; i++)
        {
            StationNewsItem item = plan.News[i];
            if (item.Id != i || string.IsNullOrWhiteSpace(item.Headline)
                || string.IsNullOrWhiteSpace(item.Text) || string.IsNullOrWhiteSpace(item.Tone))
            {
                errors.Add($"Новость {i}: некорректные поля.");
            }
        }
    }

    private static void ValidateStreaming(MegaStationPlan plan, List<string> errors)
    {
        MegaStationStreamingPlan streaming = plan.Streaming;
        if (streaming.Chunks is null)
        {
            errors.Add("План стриминга без списка чанков.");
            return;
        }

        if (!Enum.IsDefined(typeof(StationQualityProfile), streaming.Quality)
            || streaming.ActiveRoomBudget < 1 || streaming.ActiveDeckBudget < 1
            || streaming.MaxLoadedChunks < 1 || streaming.ChunkSize < 1
            || streaming.ChunkSize > streaming.ActiveRoomBudget || streaming.Lod0RoomLimit < 1
            || streaming.MeshUnitBudget < 1 || streaming.MemoryBudgetKb < 1
            || streaming.EstimatedPeakChunkMeshUnits < 0 || streaming.EstimatedLoadedMemoryKb < 0)
        {
            errors.Add("Некорректные бюджеты плана стриминга.");
        }

        if (streaming.EstimatedPeakChunkMeshUnits > streaming.MeshUnitBudget)
        {
            errors.Add(
                $"Пиковый чанк {streaming.EstimatedPeakChunkMeshUnits} > бюджета геометрии {streaming.MeshUnitBudget}.");
        }

        if (streaming.EstimatedLoadedMemoryKb > streaming.MemoryBudgetKb)
        {
            errors.Add(
                $"Память активного набора {streaming.EstimatedLoadedMemoryKb} КБ > бюджета {streaming.MemoryBudgetKb} КБ.");
        }

        if (streaming.Chunks.Count == 0)
        {
            errors.Add("План стриминга не содержит чанков.");
            return;
        }

        var seen = new bool[plan.Rooms.Count];
        for (int i = 0; i < streaming.Chunks.Count; i++)
        {
            MegaStationStreamChunk chunk = streaming.Chunks[i];
            if (chunk.Index != i)
            {
                errors.Add($"Чанк {i}: Index {chunk.Index} не совпадает с позицией.");
            }

            if (chunk.DeckIndex < 0 || chunk.DeckIndex >= plan.Decks.Count)
            {
                errors.Add($"Чанк {i}: DeckIndex вне диапазона.");
                continue;
            }

            if (chunk.RoomIds is null || chunk.RoomIds.Count == 0 || chunk.RoomIds.Count > streaming.ChunkSize)
            {
                errors.Add($"Чанк {i}: некорректное число комнат.");
                continue;
            }

            if (chunk.EstimatedMeshUnits < 1 || chunk.EstimatedMeshUnits > streaming.MeshUnitBudget)
            {
                errors.Add($"Чанк {i}: геометрия {chunk.EstimatedMeshUnits} вне бюджета 1..{streaming.MeshUnitBudget}.");
            }

            if (chunk.EstimatedMeshUnits <= 0 || chunk.LodLevel < 0 || chunk.LodLevel > 3)
            {
                errors.Add($"Чанк {i}: некорректная оценка или LOD.");
            }

            bool hasSecret = false;
            for (int k = 0; k < chunk.RoomIds.Count; k++)
            {
                int roomId = chunk.RoomIds[k];
                if (roomId < 0 || roomId >= plan.Rooms.Count)
                {
                    errors.Add($"Чанк {i}: ссылка на несуществующую комнату {roomId}.");
                    continue;
                }

                if (seen[roomId])
                {
                    errors.Add($"Чанк {i}: комната {roomId} встречается повторно.");
                }

                seen[roomId] = true;
                if (plan.Rooms[roomId].DeckIndex != chunk.DeckIndex)
                {
                    errors.Add($"Чанк {i}: комната {roomId} не на палубе {chunk.DeckIndex}.");
                }

                if (plan.Rooms[roomId].IsSecret)
                {
                    hasSecret = true;
                }
            }

            if (hasSecret != chunk.ContainsSecretRoom)
            {
                errors.Add($"Чанк {i}: флаг ContainsSecretRoom не совпадает с составом.");
            }
        }

        for (int i = 0; i < seen.Length; i++)
        {
            if (!seen[i])
            {
                errors.Add($"Комната {i} не покрыта планом стриминга.");
            }
        }
    }

    private static bool[] Bfs(int start, List<int>[] adjacency)
    {
        var visited = new bool[adjacency.Length];
        if (start < 0 || start >= adjacency.Length)
        {
            return visited;
        }

        var queue = new Queue<int>();
        visited[start] = true;
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            int current = queue.Dequeue();
            List<int> neighbours = adjacency[current];
            for (int i = 0; i < neighbours.Count; i++)
            {
                int next = neighbours[i];
                if (!visited[next])
                {
                    visited[next] = true;
                    queue.Enqueue(next);
                }
            }
        }

        return visited;
    }

    /// <summary>
    /// Истина, если палуба с указанным индексом существует и помечена как секретная.
    /// </summary>
    /// <remarks>
    /// Битый <c>DeckIndex</c> комнаты уже отмечен в <see cref="ValidateRooms"/>; проверка не должна
    /// падать на таком плане — иначе валидатор бросает исключение вместо списка нарушений.
    /// </remarks>
    private static bool IsSecretDeck(MegaStationPlan plan, int deckIndex)
        => deckIndex >= 0 && deckIndex < plan.Decks.Count && plan.Decks[deckIndex].IsSecret;

    private static bool Contains<T>(IReadOnlyList<T> items, T value)
    {
        for (int i = 0; i < items.Count; i++)
        {
            if (EqualityComparer<T>.Default.Equals(items[i], value))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsHexColor(string? value)
    {
        if (value is null || value.Length != 7 || value[0] != '#')
        {
            return false;
        }

        for (int i = 1; i < value.Length; i++)
        {
            char c = value[i];
            bool hex = (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F') || (c >= 'a' && c <= 'f');
            if (!hex)
            {
                return false;
            }
        }

        return true;
    }
}
