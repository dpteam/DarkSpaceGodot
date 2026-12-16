using System;
using System.Collections.Generic;

namespace DarkSpace.Core.StationGen;

/// <summary>
/// Детерминированный валидатор планировки станции: связность, достижимость, отсутствие наложений и лимиты.
/// </summary>
public static class StationLayoutValidator
{
    /// <summary>Минимальный размер сетки палубы по каждой оси (ячейки).</summary>
    public const int MinGridDimension = 4;

    /// <summary>Максимальный размер сетки палубы по каждой оси (ячейки).</summary>
    public const int MaxGridDimension = 128;

    /// <summary>
    /// Проверяет планировку и возвращает список нарушений (пустой список — планировка валидна).
    /// </summary>
    /// <param name="layout">Планировка для проверки; <see langword="null"/> даёт невалидный результат.</param>
    /// <remarks>
    /// Проверяются: метаданные и население, этажи и уникальность кодов, комнаты (тип, допустимость на станции,
    /// правило этажа, границы, площадь, пересечения, слоты и обязательные слоты), обязательные комнаты
    /// (док, конкорс и комнаты типа станции), связи (уникальность пар, соседство на одном этаже, лифты между
    /// соседними этажами, остовное дерево), достижимость всех комнат от дока и конкорса, двери (привязка к связям,
    /// соответствие стене/лифту).
    /// </remarks>
    public static StationLayoutValidationResult Validate(StationLayout? layout)
    {
        var errors = new List<string>();
        if (layout == null)
        {
            errors.Add("Планировка отсутствует.");
            return new StationLayoutValidationResult(errors);
        }

        StationTypeDefinition? stationDef = string.IsNullOrWhiteSpace(layout.StationTypeId)
            ? null
            : StationCatalog.FindStationType(layout.StationTypeId);
        if (stationDef == null)
        {
            errors.Add($"Неизвестный тип станции: «{layout.StationTypeId}».");
        }
        else if (layout.SizeClass != stationDef.SizeClass)
        {
            errors.Add($"Класс размера станции {layout.SizeClass} не совпадает с типом {stationDef.Id} ({stationDef.SizeClass}).");
        }

        if (string.IsNullOrWhiteSpace(layout.Name))
        {
            errors.Add("Название станции пустое.");
        }

        if (string.IsNullOrWhiteSpace(layout.RegistryCode))
        {
            errors.Add("Регистрационный код станции пустой.");
        }

        if (string.IsNullOrWhiteSpace(layout.Description))
        {
            errors.Add("Описание станции пустое.");
        }

        if (layout.Population < 0 || layout.Population > StationGenConfig.MaxPopulationSupported)
        {
            errors.Add($"Население станции вне диапазона 0–{StationGenConfig.MaxPopulationSupported}: {layout.Population}.");
        }

        if (layout.Floors == null)
        {
            errors.Add("Список этажей отсутствует.");
            return new StationLayoutValidationResult(errors);
        }

        if (layout.Rooms == null)
        {
            errors.Add("Список комнат отсутствует.");
            return new StationLayoutValidationResult(errors);
        }

        ValidateFloors(layout, errors);
        ValidateRooms(layout, stationDef, errors);
        ValidateRequiredRooms(layout, stationDef, errors);
        ValidateConnections(layout, errors);
        ValidateDoors(layout, errors);
        return new StationLayoutValidationResult(errors);
    }

    private static void ValidateFloors(StationLayout layout, List<string> errors)
    {
        int floorCount = layout.Floors.Count;
        if (floorCount < StationGenConfig.MinFloorsSupported || floorCount > StationGenConfig.MaxFloorsSupported)
        {
            errors.Add($"Число этажей вне диапазона {StationGenConfig.MinFloorsSupported}–{StationGenConfig.MaxFloorsSupported}: {floorCount}.");
        }

        var codes = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < floorCount; i++)
        {
            StationFloor? floor = layout.Floors[i];
            if (floor == null)
            {
                errors.Add($"Этаж {i} отсутствует (null).");
                continue;
            }

            if (floor.Index != i)
            {
                errors.Add($"Индекс этажа {floor.Index} не совпадает с позицией {i}.");
            }

            if (string.IsNullOrWhiteSpace(floor.Code) || !codes.Add(floor.Code))
            {
                errors.Add($"Код этажа {i} пустой или неуникальный: «{floor.Code}».");
            }

            if (string.IsNullOrWhiteSpace(floor.Name))
            {
                errors.Add($"Название этажа {i} пустое.");
            }

            if (floor.GridWidth < MinGridDimension || floor.GridWidth > MaxGridDimension
                || floor.GridDepth < MinGridDimension || floor.GridDepth > MaxGridDimension)
            {
                errors.Add($"Размер сетки этажа {i} вне диапазона {MinGridDimension}–{MaxGridDimension}: {floor.GridWidth}×{floor.GridDepth}.");
            }
        }
    }

    private static void ValidateRooms(StationLayout layout, StationTypeDefinition? stationDef, List<string> errors)
    {
        int roomCount = layout.Rooms.Count;
        if (roomCount < StationGenConfig.MinRoomsSupported || roomCount > StationGenConfig.MaxRoomsSupported)
        {
            errors.Add($"Число комнат вне диапазона {StationGenConfig.MinRoomsSupported}–{StationGenConfig.MaxRoomsSupported}: {roomCount}.");
        }

        var rooms = new Dictionary<int, RoomNode>();
        var codes = new HashSet<string>(StringComparer.Ordinal);
        var typeCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        var perFloorCounts = new int[layout.Floors.Count];

        for (int i = 0; i < roomCount; i++)
        {
            RoomNode? room = layout.Rooms[i];
            if (room == null)
            {
                errors.Add($"Комната {i} отсутствует (null).");
                continue;
            }

            if (room.Id != i)
            {
                errors.Add($"Идентификатор комнаты {room.Id} не совпадает с позицией {i}.");
            }

            if (!rooms.TryAdd(room.Id, room))
            {
                errors.Add($"Дубликат идентификатора комнаты: {room.Id}.");
            }

            RoomTypeDefinition? roomDef = StationCatalog.FindRoomType(room.TypeId);
            if (roomDef == null)
            {
                errors.Add($"Комната {room.Id}: неизвестный тип «{room.TypeId}».");
            }
            else
            {
                if (stationDef != null && !StationCatalog.IsRoomAllowedOnStation(roomDef, stationDef.Id))
                {
                    errors.Add($"Комната {room.Id} типа «{roomDef.Id}» запрещена на станции типа «{stationDef.Id}».");
                }

                if (roomDef.FloorRule == RoomFloorRule.GroundOnly && room.Floor != 0)
                {
                    errors.Add($"Комната {room.Id} типа «{roomDef.Id}» должна быть на главной палубе.");
                }

                if (roomDef.FloorRule == RoomFloorRule.UpperOnly && room.Floor <= 0)
                {
                    errors.Add($"Комната {room.Id} типа «{roomDef.Id}» должна быть на верхнем этаже.");
                }

                if (room.AreaCells < roomDef.MinAreaCells || room.AreaCells > roomDef.MaxAreaCells)
                {
                    errors.Add(
                        $"Комната {room.Id} типа «{roomDef.Id}» имеет площадь {room.AreaCells}, "
                        + $"вне диапазона {roomDef.MinAreaCells}–{roomDef.MaxAreaCells}.");
                }

                int count = typeCounts.TryGetValue(room.TypeId, out int existing) ? existing + 1 : 1;
                typeCounts[room.TypeId] = count;
                if (roomDef.MaxPerStation > 0 && count > roomDef.MaxPerStation)
                {
                    errors.Add($"Комната типа «{roomDef.Id}» встречается {count} раз при лимите {roomDef.MaxPerStation}.");
                }
            }

            if (room.Floor < 0 || room.Floor >= layout.Floors.Count)
            {
                errors.Add($"Комната {room.Id}: этаж {room.Floor} вне диапазона 0–{layout.Floors.Count - 1}.");
            }
            else
            {
                perFloorCounts[room.Floor]++;
                StationFloor? floor = layout.Floors[room.Floor];
                if (floor != null
                    && (room.X < 0 || room.Y < 0
                        || room.Width <= 0 || room.Depth <= 0
                        || room.X + room.Width > floor.GridWidth
                        || room.Y + room.Depth > floor.GridDepth))
                {
                    errors.Add($"Комната {room.Id} выходит за границы сетки этажа {room.Floor}.");
                }
            }

            if (room.Width <= 0 || room.Depth <= 0)
            {
                errors.Add($"Комната {room.Id} имеет неположительный размер {room.Width}×{room.Depth}.");
            }

            if (string.IsNullOrWhiteSpace(room.Name))
            {
                errors.Add($"Комната {room.Id}: пустое название.");
            }

            if (string.IsNullOrWhiteSpace(room.Code) || !codes.Add(room.Code))
            {
                errors.Add($"Комната {room.Id}: код секции пустой или неуникальный: «{room.Code}».");
            }

            if (string.IsNullOrWhiteSpace(room.SignText))
            {
                errors.Add($"Комната {room.Id}: пустая вывеска.");
            }

            ValidateSlots(room, roomDef, errors);
        }

        for (int f = 0; f < perFloorCounts.Length; f++)
        {
            if (perFloorCounts[f] == 0)
            {
                errors.Add($"Этаж {f} не содержит комнат.");
            }
            else if (perFloorCounts[f] > StationGenConfig.MaxRoomsPerFloor)
            {
                errors.Add($"Этаж {f} содержит {perFloorCounts[f]} комнат при лимите {StationGenConfig.MaxRoomsPerFloor}.");
            }
        }

        // Проверка пересечений внутри каждого этажа (комнат не больше 30 — квадратичный перебор дёшев).
        for (int i = 0; i < layout.Rooms.Count; i++)
        {
            RoomNode? a = layout.Rooms[i];
            if (a == null)
            {
                continue;
            }

            for (int j = i + 1; j < layout.Rooms.Count; j++)
            {
                RoomNode? b = layout.Rooms[j];
                if (b == null || a.Floor != b.Floor)
                {
                    continue;
                }

                if (StationLayoutGeometry.Overlaps(a, b))
                {
                    errors.Add($"Комнаты {a.Id} и {b.Id} пересекаются на этаже {a.Floor}.");
                }
            }
        }
    }

    private static void ValidateSlots(RoomNode room, RoomTypeDefinition? roomDef, List<string> errors)
    {
        if (room.Slots == null)
        {
            errors.Add($"Комната {room.Id}: список слотов отсутствует.");
            return;
        }

        var slotIds = new HashSet<int>();
        var countsByKind = new Dictionary<SlotKind, int>();
        for (int i = 0; i < room.Slots.Count; i++)
        {
            RoomSlot? slot = room.Slots[i];
            if (slot == null)
            {
                errors.Add($"Комната {room.Id}: слот {i} отсутствует (null).");
                continue;
            }

            if (slot.Id != i)
            {
                errors.Add($"Комната {room.Id}: идентификатор слота {slot.Id} не совпадает с позицией {i}.");
            }

            if (!slotIds.Add(slot.Id))
            {
                errors.Add($"Комната {room.Id}: дубликат слота {slot.Id}.");
            }

            if (!Enum.IsDefined(typeof(SlotKind), slot.Kind))
            {
                errors.Add($"Комната {room.Id}: неизвестный тип слота {slot.Kind}.");
            }

            if (string.IsNullOrWhiteSpace(slot.Label))
            {
                errors.Add($"Комната {room.Id}: слот {slot.Id} имеет пустую подпись.");
            }

            if (!room.ContainsCell(slot.CellX, slot.CellY))
            {
                errors.Add($"Комната {room.Id}: слот {slot.Id} вне прямоугольника комнаты ({slot.CellX};{slot.CellY}).");
            }

            countsByKind[slot.Kind] = countsByKind.TryGetValue(slot.Kind, out int existing) ? existing + 1 : 1;
        }

        if (room.Slots.Count == 0)
        {
            errors.Add($"Комната {room.Id}: нет ни одного слота.");
        }

        if (roomDef == null)
        {
            return;
        }

        var requiredByKind = new Dictionary<SlotKind, int>();
        foreach (RoomSlotSpec spec in roomDef.Slots)
        {
            if (!spec.IsRequired)
            {
                continue;
            }

            requiredByKind[spec.Kind] = requiredByKind.TryGetValue(spec.Kind, out int existing) ? existing + 1 : 1;
        }

        foreach (KeyValuePair<SlotKind, int> pair in requiredByKind)
        {
            int actual = countsByKind.TryGetValue(pair.Key, out int existing) ? existing : 0;
            if (actual < pair.Value)
            {
                errors.Add(
                    $"Комната {room.Id} типа «{roomDef.Id}»: обязательных слотов {pair.Key} требуется {pair.Value}, найдено {actual}.");
            }
        }
    }

    private static void ValidateRequiredRooms(
        StationLayout layout,
        StationTypeDefinition? stationDef,
        List<string> errors)
    {
        var present = new HashSet<string>(StringComparer.Ordinal);
        RoomNode? dock = null;
        RoomNode? concourse = null;
        foreach (RoomNode room in layout.Rooms)
        {
            if (room == null)
            {
                continue;
            }

            present.Add(room.TypeId);
            if (room.TypeId == "dock" && dock == null)
            {
                dock = room;
            }
            else if (room.TypeId == "concourse" && concourse == null)
            {
                concourse = room;
            }
        }

        foreach (string requiredId in StationCatalog.GlobalRequiredRoomTypes)
        {
            if (!present.Contains(requiredId))
            {
                errors.Add($"На станции отсутствует обязательная комната «{requiredId}».");
            }
        }

        if (stationDef != null)
        {
            foreach (string requiredId in stationDef.RequiredRoomTypes)
            {
                if (!present.Contains(requiredId))
                {
                    errors.Add($"На станции типа «{stationDef.Id}» отсутствует обязательная комната «{requiredId}».");
                }
            }
        }

        if (dock != null && dock.Floor != 0)
        {
            errors.Add("Док должен находиться на главной палубе (этаж 0).");
        }

        if (concourse != null && concourse.Floor != 0)
        {
            errors.Add("Конкорс должен находиться на главной палубе (этаж 0).");
        }
    }

    private static void ValidateConnections(StationLayout layout, List<string> errors)
    {
        if (layout.Connections == null)
        {
            errors.Add("Список связей отсутствует.");
            return;
        }

        var rooms = IndexRooms(layout, errors);
        var pairs = new HashSet<(int, int)>();
        var adjacency = new List<int>[layout.Rooms.Count];
        var treeAdjacency = new List<int>[layout.Rooms.Count];
        for (int i = 0; i < adjacency.Length; i++)
        {
            adjacency[i] = new List<int>();
            treeAdjacency[i] = new List<int>();
        }

        int nonLoopCount = 0;
        for (int i = 0; i < layout.Connections.Count; i++)
        {
            RoomConnection? connection = layout.Connections[i];
            if (connection == null)
            {
                errors.Add($"Связь {i} отсутствует (null).");
                continue;
            }

            if (connection.Id != i)
            {
                errors.Add($"Идентификатор связи {connection.Id} не совпадает с позицией {i}.");
            }

            if (!Enum.IsDefined(typeof(RoomConnectionKind), connection.Kind))
            {
                errors.Add($"Связь {connection.Id}: неизвестный тип {connection.Kind}.");
            }

            if (!rooms.TryGetValue(connection.RoomAId, out RoomNode? roomA))
            {
                errors.Add($"Связь {connection.Id} ссылается на неизвестную комнату A={connection.RoomAId}.");
            }

            if (!rooms.TryGetValue(connection.RoomBId, out RoomNode? roomB))
            {
                errors.Add($"Связь {connection.Id} ссылается на неизвестную комнату B={connection.RoomBId}.");
            }

            if (connection.RoomAId == connection.RoomBId)
            {
                errors.Add($"Связь {connection.Id} соединяет комнату {connection.RoomAId} саму с собой.");
            }

            if (roomA != null && roomB != null)
            {
                int a = Math.Min(connection.RoomAId, connection.RoomBId);
                int b = Math.Max(connection.RoomAId, connection.RoomBId);
                if (!pairs.Add((a, b)))
                {
                    errors.Add($"Дубликат связи между комнатами {a} и {b}.");
                }

                if (connection.FloorA != roomA.Floor || connection.FloorB != roomB.Floor)
                {
                    errors.Add($"Связь {connection.Id}: этажи не совпадают с этажами комнат.");
                }

                if (roomA.Floor == roomB.Floor)
                {
                    if (connection.Kind == RoomConnectionKind.Elevator || connection.Kind == RoomConnectionKind.CargoLift)
                    {
                        errors.Add($"Связь {connection.Id}: лифт/подъёмник не может соединять комнаты одного этажа.");
                    }

                    if (!StationLayoutGeometry.AreAdjacent(roomA, roomB))
                    {
                        errors.Add($"Связь {connection.Id}: комнаты {roomA.Id} и {roomB.Id} не имеют общей стены.");
                    }
                }
                else
                {
                    if (connection.Kind != RoomConnectionKind.Elevator && connection.Kind != RoomConnectionKind.CargoLift)
                    {
                        errors.Add($"Связь {connection.Id}: между этажами допустим только лифт или грузовой подъёмник.");
                    }

                    if (Math.Abs(roomA.Floor - roomB.Floor) != 1)
                    {
                        errors.Add($"Связь {connection.Id}: вертикальная связь должна соединять соседние этажи.");
                    }
                }

                adjacency[connection.RoomAId].Add(connection.RoomBId);
                adjacency[connection.RoomBId].Add(connection.RoomAId);
                if (!connection.IsLoop)
                {
                    nonLoopCount++;
                    treeAdjacency[connection.RoomAId].Add(connection.RoomBId);
                    treeAdjacency[connection.RoomBId].Add(connection.RoomAId);
                }
            }
        }

        if (layout.Rooms.Count > 0 && layout.Connections.Count == 0)
        {
            errors.Add("У станции отсутствуют связи между комнатами.");
        }

        if (nonLoopCount != layout.Rooms.Count - 1)
        {
            errors.Add($"Остовных (не петлевых) связей {nonLoopCount}, ожидается {layout.Rooms.Count - 1}.");
        }

        // Достижимость от дока и конкорса (и вообще связность всех комнат).
        int dockIndex = FindFirstRoomIndex(layout.Rooms, "dock");
        int concourseIndex = FindFirstRoomIndex(layout.Rooms, "concourse");
        if (dockIndex >= 0)
        {
            int visited = CountReachable(adjacency, dockIndex);
            if (visited != layout.Rooms.Count)
            {
                errors.Add($"От дока достижимо {visited} из {layout.Rooms.Count} комнат.");
            }

            int treeVisited = CountReachable(treeAdjacency, dockIndex);
            if (treeVisited != layout.Rooms.Count)
            {
                errors.Add($"Остовное дерево связей не связывает все комнаты от дока ({treeVisited} из {layout.Rooms.Count}).");
            }
        }

        if (concourseIndex >= 0)
        {
            int visited = CountReachable(adjacency, concourseIndex);
            if (visited != layout.Rooms.Count)
            {
                errors.Add($"От конкорса достижимо {visited} из {layout.Rooms.Count} комнат.");
            }
        }
    }

    private static void ValidateDoors(StationLayout layout, List<string> errors)
    {
        if (layout.Doors == null)
        {
            errors.Add("Список дверей отсутствует.");
            return;
        }

        if (layout.Connections == null)
        {
            return;
        }

        var rooms = IndexRooms(layout, errors);
        var connections = new Dictionary<int, RoomConnection>();
        foreach (RoomConnection connection in layout.Connections)
        {
            if (connection != null)
            {
                connections[connection.Id] = connection;
            }
        }

        var referenced = new HashSet<int>();
        for (int i = 0; i < layout.Doors.Count; i++)
        {
            DoorDef? door = layout.Doors[i];
            if (door == null)
            {
                errors.Add($"Дверь {i} отсутствует (null).");
                continue;
            }

            if (door.Id != i)
            {
                errors.Add($"Идентификатор двери {door.Id} не совпадает с позицией {i}.");
            }

            if (!Enum.IsDefined(typeof(DoorKind), door.Kind))
            {
                errors.Add($"Дверь {door.Id}: неизвестный тип {door.Kind}.");
            }

            if (!Enum.IsDefined(typeof(EdgeSide), door.Side))
            {
                errors.Add($"Дверь {door.Id}: неизвестная сторона {door.Side}.");
            }

            if (!connections.TryGetValue(door.ConnectionId, out RoomConnection? connection))
            {
                errors.Add($"Дверь {door.Id} ссылается на неизвестную связь {door.ConnectionId}.");
                continue;
            }

            referenced.Add(connection.Id);
            if (door.RoomAId != connection.RoomAId || door.RoomBId != connection.RoomBId)
            {
                errors.Add($"Дверь {door.Id}: комнаты не совпадают со связью {connection.Id}.");
                continue;
            }

            if (!rooms.TryGetValue(door.RoomAId, out RoomNode? roomA) || !rooms.TryGetValue(door.RoomBId, out RoomNode? roomB))
            {
                continue;
            }

            if (roomA.Floor == roomB.Floor)
            {
                if (door.Side == EdgeSide.Internal)
                {
                    errors.Add($"Дверь {door.Id}: внутренняя сторона допустима только для лифта.");
                    continue;
                }

                if (door.Floor != roomA.Floor)
                {
                    errors.Add($"Дверь {door.Id}: этаж {door.Floor} не совпадает с этажом комнат {roomA.Floor}.");
                }

                if (door.Kind == DoorKind.Elevator || door.Kind == DoorKind.CargoLift)
                {
                    errors.Add($"Дверь {door.Id}: дверь лифта не может стоять в горизонтальном проходе.");
                }

                if (StationLayoutGeometry.TryComputeDoor(roomA, roomB, out EdgeSide side, out int cellX, out int cellY))
                {
                    if (door.Side != side || door.CellX != cellX || door.CellY != cellY)
                    {
                        errors.Add(
                            $"Дверь {door.Id}: координаты ({door.CellX};{door.CellY},{door.Side}) "
                            + $"не совпадают с общей стеной ({cellX};{cellY},{side}).");
                    }
                }
                else
                {
                    errors.Add($"Дверь {door.Id}: у комнат {roomA.Id} и {roomB.Id} нет общей стены.");
                }
            }
            else
            {
                if (door.Side != EdgeSide.Internal)
                {
                    errors.Add($"Дверь {door.Id}: вертикальный проход должен иметь сторону Internal.");
                }

                if (door.Floor != connection.FloorA)
                {
                    errors.Add($"Дверь {door.Id}: этаж {door.Floor} не совпадает с этажом комнаты A ({connection.FloorA}).");
                }

                bool expectedKind = connection.Kind == RoomConnectionKind.CargoLift
                    ? door.Kind == DoorKind.CargoLift
                    : connection.Kind == RoomConnectionKind.Elevator && door.Kind == DoorKind.Elevator;
                if (!expectedKind)
                {
                    errors.Add($"Дверь {door.Id}: тип {door.Kind} не соответствует вертикальной связи {connection.Kind}.");
                }

                if (!roomA.ContainsCell(door.CellX, door.CellY))
                {
                    errors.Add($"Дверь {door.Id}: ячейка ({door.CellX};{door.CellY}) вне комнаты A.");
                }
            }
        }

        foreach (RoomConnection connection in layout.Connections)
        {
            if (connection != null && !referenced.Contains(connection.Id))
            {
                errors.Add($"У связи {connection.Id} нет двери/проёма.");
            }
        }
    }

    private static Dictionary<int, RoomNode> IndexRooms(StationLayout layout, List<string> errors)
    {
        var rooms = new Dictionary<int, RoomNode>();
        foreach (RoomNode room in layout.Rooms)
        {
            if (room == null)
            {
                continue;
            }

            if (!rooms.TryAdd(room.Id, room))
            {
                if (!errors.Contains($"Дубликат идентификатора комнаты: {room.Id}."))
                {
                    errors.Add($"Дубликат идентификатора комнаты: {room.Id}.");
                }
            }
        }

        return rooms;
    }

    private static int FindFirstRoomIndex(IReadOnlyList<RoomNode> rooms, string typeId)
    {
        for (int i = 0; i < rooms.Count; i++)
        {
            RoomNode? room = rooms[i];
            if (room != null && string.Equals(room.TypeId, typeId, StringComparison.Ordinal))
            {
                return room.Id;
            }
        }

        return -1;
    }

    private static int CountReachable(List<int>[] adjacency, int start)
    {
        if (start < 0 || start >= adjacency.Length)
        {
            return 0;
        }

        var visited = new bool[adjacency.Length];
        var queue = new Queue<int>();
        visited[start] = true;
        queue.Enqueue(start);
        int count = 0;
        while (queue.Count > 0)
        {
            int current = queue.Dequeue();
            count++;
            foreach (int next in adjacency[current])
            {
                if (next < 0 || next >= adjacency.Length || visited[next])
                {
                    continue;
                }

                visited[next] = true;
                queue.Enqueue(next);
            }
        }

        return count;
    }
}
