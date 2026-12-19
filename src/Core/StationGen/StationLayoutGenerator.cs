using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.StationGen;

/// <summary>
/// Детерминированный генератор планировки процедурной станции по сиду мира и индексам.
/// </summary>
/// <remarks>
/// <para>
/// Генерация полностью stateless и зависит только от <c>(worldSeed, galaxyIndex, systemIndex, stationIndex)</c>,
/// каталога <see cref="StationCatalog"/> и настроек <see cref="StationGenConfig"/>. Не используются
/// системный ГПСЧ, часы реального времени, <c>Guid</c>, строковые хеши .NET и текущая культура.
/// </para>
/// <para>
/// Алгоритм: взвешенный выбор типа станции → выбор числа комнат и этажей в пределах типа с клампом
/// по <see cref="StationGenConfig"/> → набор обязательных (док, конкорс, комнаты типа) и предпочтительных
/// комнат → распределение по этажам с учётом правил этажа и лимита комнат на палубу → BSP-разбиение
/// каждой палубы на непересекающиеся прямоугольники → остовное дерево проходов по общим стенам,
/// вертикальные лифты/подъёмы и дополнительные петли → двери на общей стене → слоты и вывески комнат.
/// </para>
/// <para>
/// Результат проходит <see cref="StationLayoutValidator.Validate"/>; генератор всегда возвращает связную
/// планировку без пересечений, где все комнаты достижимы от дока и конкорса.
/// </para>
/// </remarks>
public static class StationLayoutGenerator
{
    /// <summary>Минимально допустимое число комнат станции.</summary>
    public const int MinStationRooms = StationGenConfig.MinRoomsSupported;

    /// <summary>Максимально допустимое число комнат станции.</summary>
    public const int MaxStationRooms = StationGenConfig.MaxRoomsSupported;

    /// <summary>Эксклюзивная верхняя граница индекса станции в системе (0..1023).</summary>
    public const int MaxStationIndexExclusive = 1024;

    /// <summary>Эксклюзивная верхняя граница индекса системы (0..4095).</summary>
    public const int MaxSystemIndexExclusive = 4096;

    private const int CellsPerAreaWeight = 130;
    private const int MinGeneratedGridDimension = 12;
    private const int MaxGeneratedGridDimension = StationLayoutValidator.MaxGridDimension;

    private static readonly string[] RegistryLetters =
    {
        "A", "B", "C", "D", "E", "F", "G", "H", "J", "K", "L", "M", "N", "P", "Q", "R", "S", "T", "U", "V", "W", "X", "Y", "Z",
    };

    private static readonly string[] NameStems =
    {
        "Кальдан", "Аврора", "Тихий", "Ржавый", "Северный", "Медный", "Дальний", "Вечерний",
        "Холодный", "Седой", "Красный", "Последний", "Слепой", "Кривой", "Старый", "Новый",
        "Сухой", "Мокрый", "Гулкий", "Усталый", "Светлый", "Тёмный", "Пыльный", "Ясный",
    };

    private static readonly string[] Callsigns =
    {
        "Тихий причал", "Усталый штурман", "Ржавый ключ", "Северный ветер", "Последний рейс",
        "Слепой пилот", "Красный карлик", "Тихая гавань", "Старый долг", "Медный грош",
        "Ночная смена", "Пыльный шлюз", "Кривой компас", "Звёздная пыль", "Долгая вахта",
        "Серый кардинал", "Остывший чайник", "Бумажный тигр", "Седьмой док", "Холодный расчёт",
        "Треснувший колокол", "Поздний гость", "Сухой паёк", "Вечный ремонт",
    };

    private static readonly string[] FloorCodes = { "A", "B", "C", "D", "E", "F", "G", "H" };

    private static readonly string[] FloorNames =
    {
        "Главная палуба", "Верхняя палуба I", "Верхняя палуба II", "Верхняя палуба III",
        "Верхняя палуба IV", "Верхняя палуба V", "Верхняя палуба VI", "Верхняя палуба VII",
    };

    /// <summary>
    /// Генерирует планировку станции по мировому сиду, галактике, системе и индексу станции.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (0..255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики (0..4095).</param>
    /// <param name="stationIndex">Индекс станции в системе (0..1023); разные индексы дают разные станции.</param>
    /// <param name="config">Настройки лимитов; <see langword="null"/> — <see cref="StationGenConfig.Default"/>.</param>
    /// <returns>Валидная детерминированная планировка станции.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы вне диапазона или настройки некорректны.</exception>
    public static StationLayout Generate(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        int stationIndex = 0,
        StationGenConfig? config = null)
    {
        if (galaxyIndex < 0 || galaxyIndex >= GalaxyGenerator.MaxGalaxyCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(galaxyIndex),
                galaxyIndex,
                $"Индекс галактики должен быть в диапазоне 0–{GalaxyGenerator.MaxGalaxyCount - 1}.");
        }

        if (systemIndex < 0 || systemIndex >= MaxSystemIndexExclusive)
        {
            throw new ArgumentOutOfRangeException(
                nameof(systemIndex),
                systemIndex,
                $"Индекс системы должен быть в диапазоне 0–{MaxSystemIndexExclusive - 1}.");
        }

        if (stationIndex < 0 || stationIndex >= MaxStationIndexExclusive)
        {
            throw new ArgumentOutOfRangeException(
                nameof(stationIndex),
                stationIndex,
                $"Индекс станции должен быть в диапазоне 0–{MaxStationIndexExclusive - 1}.");
        }

        StationGenConfig cfg = config ?? StationGenConfig.Default;
        cfg.Validate();

        ulong root = StationGenSeeds.Root(worldSeed);
        ulong key = StationGenSeeds.PackLocation(galaxyIndex, systemIndex);
        ulong stationSeed = StationGenSeeds.For(
            root,
            StationGenDomain.Layout,
            key,
            StationGenSeeds.PurposeLayoutSeed,
            stationIndex);

        var typeRandom = new DeterministicRandom(StationGenSeeds.For(
            root,
            StationGenDomain.Layout,
            key,
            StationGenSeeds.PurposeTypePick,
            stationIndex));
        var nameRandom = new DeterministicRandom(StationGenSeeds.For(
            root,
            StationGenDomain.Layout,
            key,
            StationGenSeeds.PurposeName,
            stationIndex));
        var roomNameRandom = new DeterministicRandom(StationGenSeeds.For(
            root,
            StationGenDomain.Interior,
            key,
            StationGenSeeds.PurposeRoomNames,
            stationIndex));
        var slotRandom = new DeterministicRandom(StationGenSeeds.For(
            root,
            StationGenDomain.Interior,
            key,
            StationGenSeeds.PurposeSlots,
            stationIndex));
        var random = new DeterministicRandom(stationSeed);

        StationTypeDefinition stationType = PickStationType(typeRandom);
        string stem = NameStems[nameRandom.NextInt(NameStems.Length)];
        string namePattern = stationType.NamePatterns[nameRandom.NextInt(stationType.NamePatterns.Count)];
        string stationName = string.Format(CultureInfo.InvariantCulture, namePattern, stem);
        string registryCode = CreateRegistryCode(nameRandom);
        string description = stationType.Descriptions[nameRandom.NextInt(stationType.Descriptions.Count)];

        int roomCount = PickRoomCount(random, stationType, cfg);
        int floorCount = PickFloorCount(random, stationType, cfg, roomCount);
        if (roomCount > floorCount * StationGenConfig.MaxRoomsPerFloor)
        {
            roomCount = floorCount * StationGenConfig.MaxRoomsPerFloor;
        }

        List<RoomPlan> plans = SelectRooms(random, stationType, roomCount, floorCount);
        AssignFloors(random, plans, floorCount);

        var floors = new List<StationFloor>(floorCount);
        for (int f = 0; f < floorCount; f++)
        {
            int totalWeight = 0;
            foreach (RoomPlan plan in plans)
            {
                if (plan.Floor == f)
                {
                    totalWeight += plan.Definition.AreaWeight;
                }
            }

            int areaTarget = Math.Max(1, totalWeight) * CellsPerAreaWeight;
            int gridWidth = (int)Math.Round(Math.Sqrt(areaTarget * 1.4), MidpointRounding.AwayFromZero);
            gridWidth = Math.Clamp(gridWidth, MinGeneratedGridDimension, MaxGeneratedGridDimension);
            int gridDepth = (int)Math.Ceiling(areaTarget / (double)gridWidth);
            gridDepth = Math.Clamp(gridDepth, MinGeneratedGridDimension, MaxGeneratedGridDimension);
            floors.Add(new StationFloor(f, FloorCodes[f], FloorNames[f], gridWidth, gridDepth));
        }

        PlaceRoomsOnFloors(random, plans, floors);

        var rooms = new List<RoomNode>(plans.Count);
        for (int i = 0; i < plans.Count; i++)
        {
            plans[i].Id = i;
        }

        // Коды секций: буква палубы + порядковый номер комнаты на этой палубе.
        var floorOrdinals = new int[floorCount];
        for (int i = 0; i < plans.Count; i++)
        {
            RoomPlan plan = plans[i];
            plan.Code = string.Create(
                CultureInfo.InvariantCulture,
                $"{floors[plan.Floor].Code}-{++floorOrdinals[plan.Floor]:00}");
            string callsign = Callsigns[roomNameRandom.NextInt(Callsigns.Length)];
            string signPattern = plan.Definition.SignPatterns[roomNameRandom.NextInt(plan.Definition.SignPatterns.Count)];
            plan.Name = string.Format(CultureInfo.InvariantCulture, signPattern, callsign);
        }

        for (int i = 0; i < plans.Count; i++)
        {
            RoomPlan plan = plans[i];
            IReadOnlyList<RoomSlot> slots = CreateSlots(plan, slotRandom);
            rooms.Add(new RoomNode
            {
                Id = plan.Id,
                Floor = plan.Floor,
                TypeId = plan.Definition.Id,
                Name = plan.Name,
                Code = plan.Code,
                SignText = plan.Name,
                X = plan.X,
                Y = plan.Y,
                Width = plan.Width,
                Depth = plan.Depth,
                Slots = slots,
            });
        }

        List<RoomConnection> connections = BuildConnections(random, rooms, floors.Count, cfg);
        List<DoorDef> doors = BuildDoors(connections, rooms);

        int population = random.NextInt(stationType.PopulationMin, stationType.PopulationMax + 1);
        population = Math.Clamp(population, 0, StationGenConfig.MaxPopulationSupported);

        var layout = new StationLayout
        {
            WorldSeed = worldSeed,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            StationIndex = stationIndex,
            StationSeed = stationSeed,
            StationTypeId = stationType.Id,
            Name = stationName,
            RegistryCode = registryCode,
            Description = description,
            SizeClass = stationType.SizeClass,
            Population = population,
            Floors = floors,
            Rooms = rooms,
            Connections = connections,
            Doors = doors,
        };

        StationLayoutValidationResult validation = StationLayoutValidator.Validate(layout);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException(
                "Сгенерированная планировка не прошла валидацию: " + string.Join("; ", validation.Errors));
        }

        return layout;
    }

    internal static StationTypeDefinition PickStationType(DeterministicRandom random)
    {
        int roll = random.NextInt(StationCatalog.TotalStationSelectionWeight);
        foreach (StationTypeDefinition definition in StationCatalog.StationTypes)
        {
            roll -= definition.SelectionWeight;
            if (roll < 0)
            {
                return definition;
            }
        }

        return StationCatalog.StationTypes[StationCatalog.StationTypes.Count - 1];
    }

    private static int PickRoomCount(DeterministicRandom random, StationTypeDefinition stationType, StationGenConfig cfg)
    {
        StationGenConfig clamped = cfg.Clamped();
        int minRooms = Math.Max(stationType.MinRooms, clamped.MinRooms);
        int maxRooms = Math.Min(stationType.MaxRooms, clamped.MaxRooms);
        if (minRooms > maxRooms)
        {
            minRooms = clamped.MinRooms;
            maxRooms = clamped.MaxRooms;
        }

        minRooms = Math.Clamp(minRooms, MinStationRooms, MaxStationRooms);
        maxRooms = Math.Clamp(maxRooms, minRooms, MaxStationRooms);
        return random.NextInt(minRooms, maxRooms + 1);
    }

    private static int PickFloorCount(
        DeterministicRandom random,
        StationTypeDefinition stationType,
        StationGenConfig cfg,
        int roomCount)
    {
        StationGenConfig clamped = cfg.Clamped();
        int minFloors = Math.Max(stationType.MinFloors, clamped.MinFloors);
        int maxFloors = Math.Min(stationType.MaxFloors, clamped.MaxFloors);
        if (minFloors > maxFloors)
        {
            minFloors = clamped.MinFloors;
            maxFloors = clamped.MaxFloors;
        }

        minFloors = Math.Clamp(minFloors, StationGenConfig.MinFloorsSupported, StationGenConfig.MaxFloorsSupported);
        maxFloors = Math.Clamp(maxFloors, minFloors, StationGenConfig.MaxFloorsSupported);
        int floors = random.NextInt(minFloors, maxFloors + 1);

        // Комнатам с правилом UpperOnly (обязательным для курорта и обсерватории) нужен верхний этаж.
        int requiredMinFloors = 1;
        foreach (string requiredId in stationType.RequiredRoomTypes)
        {
            RoomTypeDefinition? requiredDef = StationCatalog.FindRoomType(requiredId);
            if (requiredDef != null && requiredDef.FloorRule == RoomFloorRule.UpperOnly)
            {
                requiredMinFloors = 2;
                break;
            }
        }

        if (floors < requiredMinFloors)
        {
            floors = requiredMinFloors;
        }

        int neededForRooms = (roomCount + StationGenConfig.MaxRoomsPerFloor - 1) / StationGenConfig.MaxRoomsPerFloor;
        if (floors < neededForRooms)
        {
            floors = Math.Min(
                Math.Min(stationType.MaxFloors, StationGenConfig.MaxFloorsSupported),
                Math.Max(floors, neededForRooms));
        }

        if (floors < neededForRooms)
        {
            // Конфигурация ограничила этажи сильнее, чем нужно для комнат: поднимаем этажи до минимума,
            // необходимого для вместимости (в пределах глобального лимита), чтобы не терять комнаты.
            floors = Math.Min(neededForRooms, StationGenConfig.MaxFloorsSupported);
        }

        if (floors < requiredMinFloors)
        {
            floors = Math.Min(requiredMinFloors, StationGenConfig.MaxFloorsSupported);
        }

        return Math.Clamp(floors, StationGenConfig.MinFloorsSupported, StationGenConfig.MaxFloorsSupported);
    }

    private static List<RoomPlan> SelectRooms(
        DeterministicRandom random,
        StationTypeDefinition stationType,
        int roomCount,
        int floorCount)
    {
        var plans = new List<RoomPlan>(roomCount);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);

        foreach (string requiredId in StationCatalog.GlobalRequiredRoomTypes)
        {
            AddRequiredRoom(plans, counts, requiredId);
        }

        foreach (string requiredId in stationType.RequiredRoomTypes)
        {
            RoomTypeDefinition? requiredDef = StationCatalog.FindRoomType(requiredId);
            if (requiredDef == null)
            {
                throw new InvalidOperationException($"Каталог станций ссылается на неизвестную комнату «{requiredId}».");
            }

            if (requiredDef.FloorRule == RoomFloorRule.UpperOnly && floorCount <= 1)
            {
                continue;
            }

            if (!ContainsRoom(plans, requiredId))
            {
                AddRequiredRoom(plans, counts, requiredId);
            }
        }

        // Если обязательных комнат больше лимита (не должно случаться с текущим каталогом) — обрезаем.
        while (plans.Count > roomCount)
        {
            plans.RemoveAt(plans.Count - 1);
        }

        int safety = 0;
        while (plans.Count < roomCount && safety < roomCount * 8)
        {
            safety++;
            int totalWeight = 0;
            foreach (StationRoomWeight preferred in stationType.PreferredRooms)
            {
                RoomTypeDefinition? def = StationCatalog.FindRoomType(preferred.RoomTypeId);
                if (def == null || preferred.Weight <= 0)
                {
                    continue;
                }

                if (!StationCatalog.IsRoomAllowedOnStation(def, stationType.Id))
                {
                    continue;
                }

                if (def.FloorRule == RoomFloorRule.UpperOnly && floorCount <= 1)
                {
                    continue;
                }

                int existing = counts.TryGetValue(def.Id, out int value) ? value : 0;
                if (def.MaxPerStation > 0 && existing >= def.MaxPerStation)
                {
                    continue;
                }

                totalWeight += preferred.Weight;
            }

            if (totalWeight <= 0)
            {
                break;
            }

            int roll = random.NextInt(totalWeight);
            foreach (StationRoomWeight preferred in stationType.PreferredRooms)
            {
                RoomTypeDefinition? def = StationCatalog.FindRoomType(preferred.RoomTypeId);
                if (def == null || preferred.Weight <= 0
                    || !StationCatalog.IsRoomAllowedOnStation(def, stationType.Id))
                {
                    continue;
                }

                if (def.FloorRule == RoomFloorRule.UpperOnly && floorCount <= 1)
                {
                    continue;
                }

                int existing = counts.TryGetValue(def.Id, out int value) ? value : 0;
                if (def.MaxPerStation > 0 && existing >= def.MaxPerStation)
                {
                    continue;
                }

                roll -= preferred.Weight;
                if (roll < 0)
                {
                    plans.Add(new RoomPlan(def));
                    counts[def.Id] = existing + 1;
                    break;
                }
            }
        }

        return plans;
    }

    private static void AddRequiredRoom(
        List<RoomPlan> plans,
        Dictionary<string, int> counts,
        string roomTypeId)
    {
        RoomTypeDefinition? def = StationCatalog.FindRoomType(roomTypeId);
        if (def == null)
        {
            throw new InvalidOperationException($"Каталог станций ссылается на неизвестную комнату «{roomTypeId}».");
        }

        if (def.MaxPerStation > 0 && counts.TryGetValue(roomTypeId, out int existing) && existing >= def.MaxPerStation)
        {
            return;
        }

        plans.Add(new RoomPlan(def));
        counts[roomTypeId] = (counts.TryGetValue(roomTypeId, out int value) ? value : 0) + 1;
    }

    private static bool ContainsRoom(List<RoomPlan> plans, string roomTypeId)
    {
        for (int i = 0; i < plans.Count; i++)
        {
            if (string.Equals(plans[i].Definition.Id, roomTypeId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static void AssignFloors(DeterministicRandom random, List<RoomPlan> plans, int floorCount)
    {
        var counts = new int[floorCount];

        // Сначала комнаты с жёсткими правилами этажа (GroundOnly и UpperOnly): их немного,
        // и они должны получить места до того, как универсальные комнаты займут палубы.
        foreach (RoomPlan plan in plans)
        {
            if (plan.Definition.FloorRule == RoomFloorRule.GroundOnly)
            {
                plan.Floor = 0;
                counts[0]++;
            }
        }

        foreach (RoomPlan plan in plans)
        {
            if (plan.Definition.FloorRule == RoomFloorRule.UpperOnly)
            {
                int floor = PickFloorForRoom(random, plan.Definition, floorCount, counts);
                plan.Floor = floor;
                counts[floor]++;
            }
        }

        foreach (RoomPlan plan in plans)
        {
            if (plan.Definition.FloorRule == RoomFloorRule.Any)
            {
                int floor = PickFloorForRoom(random, plan.Definition, floorCount, counts);
                plan.Floor = floor;
                counts[floor]++;
            }
        }

        // Гарантия непустоты каждого этажа: переносим одну Any-комнату с самой загруженной палубы.
        for (int f = 0; f < floorCount; f++)
        {
            if (counts[f] > 0)
            {
                continue;
            }

            RoomPlan? candidate = null;
            int candidateSourceFloor = -1;
            for (int i = plans.Count - 1; i >= 0; i--)
            {
                RoomPlan plan = plans[i];
                if (plan.Definition.FloorRule != RoomFloorRule.Any || plan.Floor == 0 && plan.Definition.Id == "concourse")
                {
                    continue;
                }

                if (counts[plan.Floor] <= 1)
                {
                    continue;
                }

                if (candidate == null || counts[plan.Floor] > counts[candidateSourceFloor])
                {
                    candidate = plan;
                    candidateSourceFloor = plan.Floor;
                }
            }

            if (candidate != null)
            {
                counts[candidate.Floor]--;
                candidate.Floor = f;
                counts[f]++;
            }
        }
    }

    private static int PickFloorForRoom(
        DeterministicRandom random,
        RoomTypeDefinition definition,
        int floorCount,
        int[] counts)
    {
        int minFloor;
        int maxFloor;
        if (definition.FloorRule == RoomFloorRule.GroundOnly)
        {
            minFloor = 0;
            maxFloor = 0;
        }
        else if (definition.FloorRule == RoomFloorRule.UpperOnly)
        {
            minFloor = Math.Min(1, floorCount - 1);
            maxFloor = floorCount - 1;
        }
        else
        {
            minFloor = 0;
            maxFloor = floorCount - 1;
        }

        int totalWeight = 0;
        for (int f = minFloor; f <= maxFloor; f++)
        {
            int free = StationGenConfig.MaxRoomsPerFloor - counts[f];
            if (free > 0)
            {
                totalWeight += free;
            }
        }

        if (totalWeight <= 0)
        {
            // Свободных мест на разрешённых этажах нет: для Any ищем любой этаж со свободным местом,
            // для жёстких правил остаёмся в разрешённом диапазоне (валидатор поймает переполнение).
            if (definition.FloorRule == RoomFloorRule.Any)
            {
                for (int f = 0; f < floorCount; f++)
                {
                    int free = StationGenConfig.MaxRoomsPerFloor - counts[f];
                    if (free > 0)
                    {
                        return f;
                    }
                }
            }

            return Math.Clamp(minFloor, 0, floorCount - 1);
        }

        int roll = random.NextInt(totalWeight);
        for (int f = minFloor; f <= maxFloor; f++)
        {
            int free = StationGenConfig.MaxRoomsPerFloor - counts[f];
            if (free <= 0)
            {
                continue;
            }

            roll -= free;
            if (roll < 0)
            {
                return f;
            }
        }

        return minFloor;
    }

    private static void PlaceRoomsOnFloors(
        DeterministicRandom random,
        List<RoomPlan> plans,
        List<StationFloor> floors)
    {
        for (int f = 0; f < floors.Count; f++)
        {
            var floorPlans = new List<RoomPlan>();
            foreach (RoomPlan plan in plans)
            {
                if (plan.Floor == f)
                {
                    floorPlans.Add(plan);
                }
            }

            random.Shuffle(floorPlans);
            StationFloor floor = floors[f];
            PlaceGroup(floorPlans, 0, 0, floor.GridWidth, floor.GridDepth, 0, floorPlans.Count);
        }
    }

    private static void PlaceGroup(
        List<RoomPlan> group,
        int x,
        int y,
        int width,
        int depth,
        int start,
        int count)
    {
        if (count == 1)
        {
            RoomPlan plan = group[start];
            plan.X = x;
            plan.Y = y;
            plan.Width = width;
            plan.Depth = depth;
            return;
        }

        int totalWeight = 0;
        for (int i = 0; i < count; i++)
        {
            totalWeight += group[start + i].Definition.AreaWeight;
        }

        int bestSplit = 1;
        long bestDifference = long.MaxValue;
        int leftWeight = 0;
        for (int split = 1; split < count; split++)
        {
            leftWeight += group[start + split - 1].Definition.AreaWeight;
            int rightWeight = totalWeight - leftWeight;
            long difference = Math.Abs((long)leftWeight - rightWeight);
            if (difference < bestDifference)
            {
                bestDifference = difference;
                bestSplit = split;
            }
        }

        int actualLeftWeight = 0;
        for (int i = 0; i < bestSplit; i++)
        {
            actualLeftWeight += group[start + i].Definition.AreaWeight;
        }

        bool splitVertically = width >= depth;
        if (splitVertically)
        {
            int minSide = width >= 4 ? 2 : 1;
            double ratio = actualLeftWeight / (double)totalWeight;
            int splitX = (int)Math.Round(width * ratio, MidpointRounding.AwayFromZero);
            splitX = Math.Clamp(splitX, Math.Min(minSide, width - 1), Math.Max(1, width - Math.Min(minSide, width - 1)));
            if (splitX <= 0 || splitX >= width)
            {
                splitX = Math.Max(1, width / 2);
            }

            PlaceGroup(group, x, y, splitX, depth, start, bestSplit);
            PlaceGroup(group, x + splitX, y, width - splitX, depth, start + bestSplit, count - bestSplit);
        }
        else
        {
            int minSide = depth >= 4 ? 2 : 1;
            double ratio = actualLeftWeight / (double)totalWeight;
            int splitY = (int)Math.Round(depth * ratio, MidpointRounding.AwayFromZero);
            splitY = Math.Clamp(splitY, Math.Min(minSide, depth - 1), Math.Max(1, depth - Math.Min(minSide, depth - 1)));
            if (splitY <= 0 || splitY >= depth)
            {
                splitY = Math.Max(1, depth / 2);
            }

            PlaceGroup(group, x, y, width, splitY, start, bestSplit);
            PlaceGroup(group, x, y + splitY, width, depth - splitY, start + bestSplit, count - bestSplit);
        }
    }

    private static IReadOnlyList<RoomSlot> CreateSlots(RoomPlan plan, DeterministicRandom random)
    {
        var selected = new List<RoomSlotSpec>();
        foreach (RoomSlotSpec spec in plan.Definition.Slots)
        {
            if (spec.IsRequired || random.NextInt(10000) < spec.ChanceBasisPoints)
            {
                selected.Add(spec);
            }
        }

        int cellCount = plan.Width * plan.Depth;
        var cells = new List<int>(cellCount);
        for (int i = 0; i < cellCount; i++)
        {
            cells.Add(i);
        }

        random.Shuffle(cells);
        int slotCount = Math.Min(selected.Count, cells.Count);
        var slots = new List<RoomSlot>(slotCount);
        for (int i = 0; i < slotCount; i++)
        {
            RoomSlotSpec spec = selected[i];
            int cell = cells[i];
            int localX = cell % plan.Width;
            int localY = cell / plan.Width;
            slots.Add(new RoomSlot(
                i,
                spec.Kind,
                spec.Label,
                plan.X + localX,
                plan.Y + localY,
                spec.IsInteractable,
                spec.IsRequired));
        }

        return slots;
    }

    private static List<RoomConnection> BuildConnections(
        DeterministicRandom random,
        List<RoomNode> rooms,
        int floorCount,
        StationGenConfig cfg)
    {
        var connections = new List<RoomConnection>();
        var treePairs = new HashSet<(int, int)>();
        var adjacency = new List<int>[rooms.Count];
        for (int i = 0; i < rooms.Count; i++)
        {
            adjacency[i] = new List<int>();
        }

        // Соседство по общей стене внутри каждого этажа.
        var edgePairs = new List<(int A, int B)>();
        for (int i = 0; i < rooms.Count; i++)
        {
            for (int j = i + 1; j < rooms.Count; j++)
            {
                if (rooms[i].Floor != rooms[j].Floor)
                {
                    continue;
                }

                if (StationLayoutGeometry.TryComputeDoor(rooms[i], rooms[j], out _, out _, out _))
                {
                    adjacency[i].Add(j);
                    adjacency[j].Add(i);
                    edgePairs.Add((i, j));
                }
            }
        }

        // Остовное дерево проходов на каждой палубе (BFS от первой комнаты палубы; для этажа 0 — от дока).
        for (int f = 0; f < floorCount; f++)
        {
            int start = -1;
            for (int i = 0; i < rooms.Count; i++)
            {
                if (rooms[i].Floor == f)
                {
                    start = i;
                    if (f == 0 && rooms[i].TypeId == "dock")
                    {
                        break;
                    }
                }
            }

            if (start < 0)
            {
                continue;
            }

            var visited = new bool[rooms.Count];
            var queue = new Queue<int>();
            visited[start] = true;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                foreach (int neighbor in adjacency[current])
                {
                    if (visited[neighbor])
                    {
                        continue;
                    }

                    visited[neighbor] = true;
                    queue.Enqueue(neighbor);
                    int a = Math.Min(current, neighbor);
                    int b = Math.Max(current, neighbor);
                    treePairs.Add((a, b));
                    RoomConnectionKind kind = ChooseTreeKind(rooms[a], rooms[b], random);
                    AddConnection(connections, rooms, a, b, kind, false);
                }
            }
        }

        // Вертикальные связи: лифт или грузовой подъёмник между соседними этажами.
        for (int f = 1; f < floorCount; f++)
        {
            var lower = new List<int>();
            var upper = new List<int>();
            for (int i = 0; i < rooms.Count; i++)
            {
                if (rooms[i].Floor == f - 1)
                {
                    lower.Add(i);
                }
                else if (rooms[i].Floor == f)
                {
                    upper.Add(i);
                }
            }

            if (lower.Count == 0 || upper.Count == 0)
            {
                continue;
            }

            int lowerPick = lower[random.NextInt(lower.Count)];
            int upperPick = upper[random.NextInt(upper.Count)];
            bool cargo = rooms[lowerPick].Definition?.Category == RoomCategory.Cargo
                || rooms[upperPick].Definition?.Category == RoomCategory.Cargo
                || rooms[lowerPick].Definition?.Category == RoomCategory.Garage
                || rooms[upperPick].Definition?.Category == RoomCategory.Garage;
            RoomConnectionKind verticalKind = cargo ? RoomConnectionKind.CargoLift : RoomConnectionKind.Elevator;
            AddConnection(connections, rooms, lowerPick, upperPick, verticalKind, false);
        }

        // Дополнительные петли по оставшимся общим стенам.
        int loops = 0;
        foreach ((int a, int b) edge in edgePairs)
        {
            if (loops >= cfg.MaxExtraLoops)
            {
                break;
            }

            if (treePairs.Contains(edge))
            {
                continue;
            }

            if (random.NextInt(10000) >= cfg.LoopChanceBasisPoints)
            {
                continue;
            }

            RoomConnectionKind kind = ChooseLoopKind(rooms[edge.a], rooms[edge.b], random);
            AddConnection(connections, rooms, edge.a, edge.b, kind, true);
            loops++;
        }

        return connections;
    }

    private static void AddConnection(
        List<RoomConnection> connections,
        List<RoomNode> rooms,
        int roomAId,
        int roomBId,
        RoomConnectionKind kind,
        bool isLoop)
    {
        RoomNode roomA = rooms[roomAId];
        RoomNode roomB = rooms[roomBId];
        connections.Add(new RoomConnection(
            connections.Count,
            roomAId,
            roomBId,
            kind,
            isLoop,
            roomA.Floor,
            roomB.Floor));
    }

    private static RoomConnectionKind ChooseTreeKind(RoomNode roomA, RoomNode roomB, DeterministicRandom random)
    {
        RoomCategory categoryA = roomA.Definition?.Category ?? RoomCategory.Concourse;
        RoomCategory categoryB = roomB.Definition?.Category ?? RoomCategory.Concourse;
        if (categoryA == RoomCategory.Technical || categoryB == RoomCategory.Technical)
        {
            return RoomConnectionKind.ServiceDoor;
        }

        if (categoryA == RoomCategory.Cargo || categoryB == RoomCategory.Cargo
            || categoryA == RoomCategory.Garage || categoryB == RoomCategory.Garage
            || categoryA == RoomCategory.Dock || categoryB == RoomCategory.Dock)
        {
            return RoomConnectionKind.Corridor;
        }

        int roll = random.NextInt(100);
        if (roll < 70)
        {
            return RoomConnectionKind.Doorway;
        }

        return roll < 92 ? RoomConnectionKind.Corridor : RoomConnectionKind.EmergencyPassage;
    }

    private static RoomConnectionKind ChooseLoopKind(RoomNode roomA, RoomNode roomB, DeterministicRandom random)
    {
        RoomCategory categoryA = roomA.Definition?.Category ?? RoomCategory.Concourse;
        RoomCategory categoryB = roomB.Definition?.Category ?? RoomCategory.Concourse;
        if (categoryA == RoomCategory.Technical || categoryB == RoomCategory.Technical)
        {
            return RoomConnectionKind.ServiceDoor;
        }

        int roll = random.NextInt(100);
        if (roll < 65)
        {
            return RoomConnectionKind.Corridor;
        }

        return roll < 90 ? RoomConnectionKind.Doorway : RoomConnectionKind.EmergencyPassage;
    }

    private static List<DoorDef> BuildDoors(List<RoomConnection> connections, List<RoomNode> rooms)
    {
        var doors = new List<DoorDef>(connections.Count);
        foreach (RoomConnection connection in connections)
        {
            RoomNode roomA = rooms[connection.RoomAId];
            RoomNode roomB = rooms[connection.RoomBId];
            DoorKind doorKind = MapDoorKind(connection.Kind);
            if (connection.IsVertical)
            {
                doors.Add(new DoorDef(
                    doors.Count,
                    connection.Id,
                    connection.RoomAId,
                    connection.RoomBId,
                    doorKind,
                    connection.FloorA,
                    EdgeSide.Internal,
                    roomA.CenterX,
                    roomA.CenterY));
            }
            else
            {
                if (!StationLayoutGeometry.TryComputeDoor(
                        roomA,
                        roomB,
                        out EdgeSide side,
                        out int cellX,
                        out int cellY))
                {
                    throw new InvalidOperationException(
                        $"Связь {connection.Id} соединяет комнаты без общей стены.");
                }

                doors.Add(new DoorDef(
                    doors.Count,
                    connection.Id,
                    connection.RoomAId,
                    connection.RoomBId,
                    doorKind,
                    connection.FloorA,
                    side,
                    cellX,
                    cellY));
            }
        }

        return doors;
    }

    private static DoorKind MapDoorKind(RoomConnectionKind kind) => kind switch
    {
        RoomConnectionKind.Corridor => DoorKind.Archway,
        RoomConnectionKind.Doorway => DoorKind.SlidingDoor,
        RoomConnectionKind.ServiceDoor => DoorKind.ServiceHatch,
        RoomConnectionKind.Elevator => DoorKind.Elevator,
        RoomConnectionKind.CargoLift => DoorKind.CargoLift,
        RoomConnectionKind.EmergencyPassage => DoorKind.EmergencyDoor,
        _ => DoorKind.Archway,
    };

    private static string CreateRegistryCode(DeterministicRandom random)
    {
        string letter = RegistryLetters[random.NextInt(RegistryLetters.Length)];
        int number = random.NextInt(100, 1000);
        return string.Create(CultureInfo.InvariantCulture, $"{letter}-{number:000}");
    }

    private sealed class RoomPlan
    {
        public RoomPlan(RoomTypeDefinition definition)
        {
            Definition = definition;
        }

        public RoomTypeDefinition Definition { get; }

        public int Id { get; set; }

        public int Floor { get; set; }

        public int X { get; set; }

        public int Y { get; set; }

        public int Width { get; set; }

        public int Depth { get; set; }

        public string Code { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;
    }
}
