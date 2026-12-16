using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;

namespace DarkSpace.Core.StationGen;

/// <summary>
/// Сериализуемое состояние планировки станции для кеша/сейва с JSON round-trip.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="FromLayout"/> копирует планировку в DTO, <see cref="ToLayout"/> восстанавливает её и
/// прогоняет через <see cref="StationLayoutValidator"/>; структурные нарушения (пересечения, разрывы
/// связности, неизвестные типы, ссылки на несуществующие комнаты, неверные enum) приводят к
/// <see cref="InvalidDataException"/>. Неструктурное поле <see cref="Population"/> при восстановлении
/// прижимается к диапазону 0..<see cref="StationGenConfig.MaxPopulationSupported"/>.
/// </para>
/// <para>
/// JSON сериализуется с <see cref="Formatting.None"/>, инвариантной культурой и
/// <c>TypeNameHandling.None</c>; порядок списков сохраняется, поэтому повторный round-trip даёт ту же строку.
/// </para>
/// </remarks>
public sealed class StationLayoutSaveState
{
    /// <summary>Текущая версия схемы JSON планировки станции.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        Formatting = Formatting.None,
        Culture = CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None,
        NullValueHandling = NullValueHandling.Include,
    };

    /// <summary>Версия схемы JSON (должна совпадать с <see cref="CurrentSchemaVersion"/>).</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; set; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; set; }

    /// <summary>Индекс станции в системе.</summary>
    public int StationIndex { get; set; }

    /// <summary>Производный сид экземпляра станции.</summary>
    public ulong StationSeed { get; set; }

    /// <summary>Идентификатор типа станции.</summary>
    public string? StationTypeId { get; set; }

    /// <summary>Название станции.</summary>
    public string? Name { get; set; }

    /// <summary>Регистрационный код станции.</summary>
    public string? RegistryCode { get; set; }

    /// <summary>Описание станции.</summary>
    public string? Description { get; set; }

    /// <summary>Класс размера станции.</summary>
    public StationSizeClass SizeClass { get; set; }

    /// <summary>Численность населения станции.</summary>
    public int Population { get; set; }

    /// <summary>Этажи станции.</summary>
    public List<StationFloorSaveState>? Floors { get; set; }

    /// <summary>Комнаты станции.</summary>
    public List<RoomSaveState>? Rooms { get; set; }

    /// <summary>Связи между комнатами.</summary>
    public List<ConnectionSaveState>? Connections { get; set; }

    /// <summary>Дверные проёмы.</summary>
    public List<DoorSaveState>? Doors { get; set; }

    /// <summary>Создаёт DTO состояния из готовой планировки.</summary>
    /// <param name="layout">Планировка станции.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="layout"/> равен <see langword="null"/>.</exception>
    public static StationLayoutSaveState FromLayout(StationLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var state = new StationLayoutSaveState
        {
            SchemaVersion = CurrentSchemaVersion,
            WorldSeed = layout.WorldSeed,
            GalaxyIndex = layout.GalaxyIndex,
            SystemIndex = layout.SystemIndex,
            StationIndex = layout.StationIndex,
            StationSeed = layout.StationSeed,
            StationTypeId = layout.StationTypeId,
            Name = layout.Name,
            RegistryCode = layout.RegistryCode,
            Description = layout.Description,
            SizeClass = layout.SizeClass,
            Population = layout.Population,
            Floors = new List<StationFloorSaveState>(layout.Floors.Count),
            Rooms = new List<RoomSaveState>(layout.Rooms.Count),
            Connections = new List<ConnectionSaveState>(layout.Connections.Count),
            Doors = new List<DoorSaveState>(layout.Doors.Count),
        };

        foreach (StationFloor floor in layout.Floors)
        {
            state.Floors.Add(new StationFloorSaveState
            {
                Index = floor.Index,
                Code = floor.Code,
                Name = floor.Name,
                GridWidth = floor.GridWidth,
                GridDepth = floor.GridDepth,
            });
        }

        foreach (RoomNode room in layout.Rooms)
        {
            var roomSave = new RoomSaveState
            {
                Id = room.Id,
                Floor = room.Floor,
                TypeId = room.TypeId,
                Name = room.Name,
                Code = room.Code,
                SignText = room.SignText,
                X = room.X,
                Y = room.Y,
                Width = room.Width,
                Depth = room.Depth,
                Slots = new List<RoomSlotSaveState>(room.Slots.Count),
            };
            foreach (RoomSlot slot in room.Slots)
            {
                roomSave.Slots.Add(new RoomSlotSaveState
                {
                    Id = slot.Id,
                    Kind = slot.Kind,
                    Label = slot.Label,
                    CellX = slot.CellX,
                    CellY = slot.CellY,
                    IsInteractable = slot.IsInteractable,
                    IsRequired = slot.IsRequired,
                });
            }

            state.Rooms.Add(roomSave);
        }

        foreach (RoomConnection connection in layout.Connections)
        {
            state.Connections.Add(new ConnectionSaveState
            {
                Id = connection.Id,
                RoomAId = connection.RoomAId,
                RoomBId = connection.RoomBId,
                Kind = connection.Kind,
                IsLoop = connection.IsLoop,
                FloorA = connection.FloorA,
                FloorB = connection.FloorB,
            });
        }

        foreach (DoorDef door in layout.Doors)
        {
            state.Doors.Add(new DoorSaveState
            {
                Id = door.Id,
                ConnectionId = door.ConnectionId,
                RoomAId = door.RoomAId,
                RoomBId = door.RoomBId,
                Kind = door.Kind,
                Floor = door.Floor,
                Side = door.Side,
                CellX = door.CellX,
                CellY = door.CellY,
            });
        }

        return state;
    }

    /// <summary>
    /// Восстанавливает планировку из DTO с клампом населения и полной валидацией.
    /// </summary>
    /// <returns>Валидная планировка станции.</returns>
    /// <exception cref="InvalidDataException">Если DTO повреждён, неполон или нарушает инварианты планировки.</exception>
    public StationLayout ToLayout()
    {
        if (SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Неподдерживаемая версия схемы планировки станции: {SchemaVersion}.");
        }

        if (Floors == null || Rooms == null || Connections == null || Doors == null)
        {
            throw new InvalidDataException("Планировка станции не содержит одного из обязательных списков.");
        }

        var floors = new List<StationFloor>(Floors.Count);
        foreach (StationFloorSaveState? floor in Floors)
        {
            if (floor == null)
            {
                throw new InvalidDataException("Пустая запись этажа в планировке станции.");
            }

            floors.Add(new StationFloor(
                floor.Index,
                floor.Code ?? string.Empty,
                floor.Name ?? string.Empty,
                floor.GridWidth,
                floor.GridDepth));
        }

        var rooms = new List<RoomNode>(Rooms.Count);
        foreach (RoomSaveState? room in Rooms)
        {
            if (room == null)
            {
                throw new InvalidDataException("Пустая запись комнаты в планировке станции.");
            }

            if (room.Slots == null)
            {
                throw new InvalidDataException($"Комната {room.Id} не содержит списка слотов.");
            }

            var slots = new List<RoomSlot>(room.Slots.Count);
            foreach (RoomSlotSaveState? slot in room.Slots)
            {
                if (slot == null)
                {
                    throw new InvalidDataException($"Комната {room.Id} содержит пустую запись слота.");
                }

                slots.Add(new RoomSlot(
                    slot.Id,
                    slot.Kind,
                    slot.Label ?? string.Empty,
                    slot.CellX,
                    slot.CellY,
                    slot.IsInteractable,
                    slot.IsRequired));
            }

            rooms.Add(new RoomNode
            {
                Id = room.Id,
                Floor = room.Floor,
                TypeId = room.TypeId ?? string.Empty,
                Name = room.Name ?? string.Empty,
                Code = room.Code ?? string.Empty,
                SignText = room.SignText ?? string.Empty,
                X = room.X,
                Y = room.Y,
                Width = room.Width,
                Depth = room.Depth,
                Slots = slots,
            });
        }

        var connections = new List<RoomConnection>(Connections.Count);
        foreach (ConnectionSaveState? connection in Connections)
        {
            if (connection == null)
            {
                throw new InvalidDataException("Пустая запись связи в планировке станции.");
            }

            connections.Add(new RoomConnection(
                connection.Id,
                connection.RoomAId,
                connection.RoomBId,
                connection.Kind,
                connection.IsLoop,
                connection.FloorA,
                connection.FloorB));
        }

        var doors = new List<DoorDef>(Doors.Count);
        foreach (DoorSaveState? door in Doors)
        {
            if (door == null)
            {
                throw new InvalidDataException("Пустая запись двери в планировке станции.");
            }

            doors.Add(new DoorDef(
                door.Id,
                door.ConnectionId,
                door.RoomAId,
                door.RoomBId,
                door.Kind,
                door.Floor,
                door.Side,
                door.CellX,
                door.CellY));
        }

        var layout = new StationLayout
        {
            WorldSeed = WorldSeed,
            GalaxyIndex = GalaxyIndex,
            SystemIndex = SystemIndex,
            StationIndex = StationIndex,
            StationSeed = StationSeed,
            StationTypeId = StationTypeId ?? string.Empty,
            Name = Name ?? string.Empty,
            RegistryCode = RegistryCode ?? string.Empty,
            Description = Description ?? string.Empty,
            SizeClass = SizeClass,
            Population = Math.Clamp(Population, 0, StationGenConfig.MaxPopulationSupported),
            Floors = floors,
            Rooms = rooms,
            Connections = connections,
            Doors = doors,
        };

        StationLayoutValidationResult validation = StationLayoutValidator.Validate(layout);
        if (!validation.IsValid)
        {
            throw new InvalidDataException(
                "Повреждённая планировка станции: " + string.Join("; ", validation.Errors));
        }

        return layout;
    }

    /// <summary>Сериализует состояние в детерминированную JSON-строку (инвариантная культура).</summary>
    public string ToJson() => JsonConvert.SerializeObject(this, JsonSettings);

    /// <summary>Десериализует состояние из JSON-строки с проверкой схемы и структуры списков.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <returns>Восстановленное DTO состояния.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён, имеет неверную схему или пустые списки/записи.</exception>
    public static StationLayoutSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустой JSON планировки станции.");
        }

        StationLayoutSaveState? state;
        try
        {
            state = JsonConvert.DeserializeObject<StationLayoutSaveState>(json, JsonSettings);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("JSON планировки станции повреждён.", ex);
        }

        if (state == null)
        {
            throw new InvalidDataException("JSON планировки станции не содержит данных.");
        }

        if (state.SchemaVersion != CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Неподдерживаемая версия схемы планировки станции: {state.SchemaVersion}.");
        }

        if (state.Floors == null || state.Rooms == null || state.Connections == null || state.Doors == null)
        {
            throw new InvalidDataException("Планировка станции не содержит одного из обязательных списков.");
        }

        foreach (StationFloorSaveState? floor in state.Floors)
        {
            if (floor == null)
            {
                throw new InvalidDataException("Пустая запись этажа в планировке станции.");
            }
        }

        foreach (RoomSaveState? room in state.Rooms)
        {
            if (room == null)
            {
                throw new InvalidDataException("Пустая запись комнаты в планировке станции.");
            }

            if (room.Slots == null)
            {
                throw new InvalidDataException($"Комната {room.Id} не содержит списка слотов.");
            }

            foreach (RoomSlotSaveState? slot in room.Slots)
            {
                if (slot == null)
                {
                    throw new InvalidDataException($"Комната {room.Id} содержит пустую запись слота.");
                }
            }
        }

        foreach (ConnectionSaveState? connection in state.Connections)
        {
            if (connection == null)
            {
                throw new InvalidDataException("Пустая запись связи в планировке станции.");
            }
        }

        foreach (DoorSaveState? door in state.Doors)
        {
            if (door == null)
            {
                throw new InvalidDataException("Пустая запись двери в планировке станции.");
            }
        }

        return state;
    }

    /// <summary>DTO этажа для JSON.</summary>
    public sealed class StationFloorSaveState
    {
        /// <summary>Индекс этажа.</summary>
        public int Index { get; set; }

        /// <summary>Код палубы.</summary>
        public string? Code { get; set; }

        /// <summary>Название палубы.</summary>
        public string? Name { get; set; }

        /// <summary>Ширина сетки палубы.</summary>
        public int GridWidth { get; set; }

        /// <summary>Глубина сетки палубы.</summary>
        public int GridDepth { get; set; }
    }

    /// <summary>DTO слота комнаты для JSON.</summary>
    public sealed class RoomSlotSaveState
    {
        /// <summary>Порядковый номер слота.</summary>
        public int Id { get; set; }

        /// <summary>Тип слота.</summary>
        public SlotKind Kind { get; set; }

        /// <summary>Подпись слота.</summary>
        public string? Label { get; set; }

        /// <summary>Координата X ячейки слота.</summary>
        public int CellX { get; set; }

        /// <summary>Координата Y ячейки слота.</summary>
        public int CellY { get; set; }

        /// <summary>Признак интерактивности.</summary>
        public bool IsInteractable { get; set; }

        /// <summary>Признак обязательности.</summary>
        public bool IsRequired { get; set; }
    }

    /// <summary>DTO комнаты для JSON.</summary>
    public sealed class RoomSaveState
    {
        /// <summary>Идентификатор комнаты.</summary>
        public int Id { get; set; }

        /// <summary>Индекс этажа.</summary>
        public int Floor { get; set; }

        /// <summary>Идентификатор типа комнаты.</summary>
        public string? TypeId { get; set; }

        /// <summary>Название комнаты.</summary>
        public string? Name { get; set; }

        /// <summary>Код секции.</summary>
        public string? Code { get; set; }

        /// <summary>Текст вывески.</summary>
        public string? SignText { get; set; }

        /// <summary>Минимальная координата X прямоугольника.</summary>
        public int X { get; set; }

        /// <summary>Минимальная координата Y прямоугольника.</summary>
        public int Y { get; set; }

        /// <summary>Ширина прямоугольника.</summary>
        public int Width { get; set; }

        /// <summary>Глубина прямоугольника.</summary>
        public int Depth { get; set; }

        /// <summary>Слоты комнаты.</summary>
        public List<RoomSlotSaveState>? Slots { get; set; }
    }

    /// <summary>DTO связи между комнатами для JSON.</summary>
    public sealed class ConnectionSaveState
    {
        /// <summary>Идентификатор связи.</summary>
        public int Id { get; set; }

        /// <summary>Идентификатор первой комнаты.</summary>
        public int RoomAId { get; set; }

        /// <summary>Идентификатор второй комнаты.</summary>
        public int RoomBId { get; set; }

        /// <summary>Тип прохода.</summary>
        public RoomConnectionKind Kind { get; set; }

        /// <summary>Признак дополнительной петли.</summary>
        public bool IsLoop { get; set; }

        /// <summary>Этаж первой комнаты.</summary>
        public int FloorA { get; set; }

        /// <summary>Этаж второй комнаты.</summary>
        public int FloorB { get; set; }
    }

    /// <summary>DTO двери для JSON.</summary>
    public sealed class DoorSaveState
    {
        /// <summary>Идентификатор двери.</summary>
        public int Id { get; set; }

        /// <summary>Идентификатор связи.</summary>
        public int ConnectionId { get; set; }

        /// <summary>Идентификатор первой комнаты.</summary>
        public int RoomAId { get; set; }

        /// <summary>Идентификатор второй комнаты.</summary>
        public int RoomBId { get; set; }

        /// <summary>Тип двери.</summary>
        public DoorKind Kind { get; set; }

        /// <summary>Этаж проёма.</summary>
        public int Floor { get; set; }

        /// <summary>Сторона стены комнаты A.</summary>
        public EdgeSide Side { get; set; }

        /// <summary>Координата X ячейки проёма.</summary>
        public int CellX { get; set; }

        /// <summary>Координата Y ячейки проёма.</summary>
        public int CellY { get; set; }
    }
}
