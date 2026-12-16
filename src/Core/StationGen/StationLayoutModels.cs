using System;
using System.Collections.Generic;

namespace DarkSpace.Core.StationGen;

/// <summary>Этаж (палуба) станции: индекс, код, название и размер сетки в ячейках.</summary>
/// <param name="Index">Индекс этажа (0 — главная палуба).</param>
/// <param name="Code">Короткий код палубы (A, B, C, D).</param>
/// <param name="Name">Название палубы для UI.</param>
/// <param name="GridWidth">Ширина сетки палубы в ячейках.</param>
/// <param name="GridDepth">Глубина сетки палубы в ячейках.</param>
public sealed record StationFloor(int Index, string Code, string Name, int GridWidth, int GridDepth);

/// <summary>Слот или интерактивная точка внутри комнаты (NPC, терминал, автомат, койка и т. п.).</summary>
/// <param name="Id">Порядковый номер слота внутри комнаты (0..N-1).</param>
/// <param name="Kind">Тип слота.</param>
/// <param name="Label">Подпись слота для HUD и визуализации.</param>
/// <param name="CellX">Координата X ячейки слота на сетке палубы (абсолютная).</param>
/// <param name="CellY">Координата Y ячейки слота на сетке палубы (абсолютная).</param>
/// <param name="IsInteractable">Слот подразумевает взаимодействие игрока.</param>
/// <param name="IsRequired">Слот обязателен для комнаты данного типа.</param>
public sealed record RoomSlot(
    int Id,
    SlotKind Kind,
    string Label,
    int CellX,
    int CellY,
    bool IsInteractable,
    bool IsRequired);

/// <summary>Комната станции: прямоугольник на сетке этажа, слоты, вывеска и код секции.</summary>
public sealed class RoomNode
{
    /// <summary>Порядковый номер комнаты (0..N-1, совпадает с индексом в <see cref="StationLayout.Rooms"/>).</summary>
    public int Id { get; init; }

    /// <summary>Индекс этажа, на котором расположена комната.</summary>
    public int Floor { get; init; }

    /// <summary>Идентификатор типа комнаты из <see cref="StationCatalog"/>.</summary>
    public string TypeId { get; init; } = string.Empty;

    /// <summary>Процедурное название комнаты (вывеска с позывным).</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Код секции/таблички (например, <c>A-01</c>).</summary>
    public string Code { get; init; } = string.Empty;

    /// <summary>Текст вывески комнаты.</summary>
    public string SignText { get; init; } = string.Empty;

    /// <summary>Минимальная координата X прямоугольника комнаты на сетке этажа (ячейки).</summary>
    public int X { get; init; }

    /// <summary>Минимальная координата Y прямоугольника комнаты на сетке этажа (ячейки).</summary>
    public int Y { get; init; }

    /// <summary>Ширина прямоугольника комнаты в ячейках.</summary>
    public int Width { get; init; }

    /// <summary>Глубина прямоугольника комнаты в ячейках.</summary>
    public int Depth { get; init; }

    /// <summary>Слоты и интерактивные точки комнаты в порядке <see cref="RoomSlot.Id"/>.</summary>
    public IReadOnlyList<RoomSlot> Slots { get; init; } = Array.Empty<RoomSlot>();

    /// <summary>Площадь комнаты в ячейках (<see cref="Width"/> × <see cref="Depth"/>).</summary>
    public int AreaCells => Width * Depth;

    /// <summary>Координата X центральной ячейки комнаты (для маркеров и лифтов).</summary>
    public int CenterX => X + (Width / 2);

    /// <summary>Координата Y центральной ячейки комнаты (для маркеров и лифтов).</summary>
    public int CenterY => Y + (Depth / 2);

    /// <summary>Описание типа комнаты из каталога или <see langword="null"/>, если тип неизвестен.</summary>
    public RoomTypeDefinition? Definition => StationCatalog.FindRoomType(TypeId);

    /// <summary>Атмосфера комнаты (звук, свет) из каталога или <see langword="null"/>.</summary>
    public RoomAtmosphere? Atmosphere => Definition?.Atmosphere;

    /// <summary>Проверяет, принадлежит ли ячейка прямоугольнику комнаты.</summary>
    /// <param name="cellX">Координата X на сетке этажа.</param>
    /// <param name="cellY">Координата Y на сетке этажа.</param>
    public bool ContainsCell(int cellX, int cellY)
        => cellX >= X && cellX < X + Width && cellY >= Y && cellY < Y + Depth;
}

/// <summary>Связь (проход) между двумя комнатами: дверь, коридор, служебный проход или лифт.</summary>
/// <param name="Id">Порядковый номер связи (0..M-1).</param>
/// <param name="RoomAId">Идентификатор первой комнаты.</param>
/// <param name="RoomBId">Идентификатор второй комнаты.</param>
/// <param name="Kind">Тип прохода.</param>
/// <param name="IsLoop">Истина для дополнительной петли сверх остовного дерева.</param>
/// <param name="FloorA">Этаж первой комнаты.</param>
/// <param name="FloorB">Этаж второй комнаты.</param>
public sealed record RoomConnection(
    int Id,
    int RoomAId,
    int RoomBId,
    RoomConnectionKind Kind,
    bool IsLoop,
    int FloorA,
    int FloorB)
{
    /// <summary>Истина, если связь вертикальная (соединяет комнаты на разных этажах).</summary>
    public bool IsVertical => FloorA != FloorB;
}

/// <summary>Дверной проём или створ, привязанный к связи между комнатами.</summary>
/// <param name="Id">Порядковый номер двери (0..K-1).</param>
/// <param name="ConnectionId">Идентификатор связи <see cref="RoomConnection.Id"/>.</param>
/// <param name="RoomAId">Идентификатор первой комнаты.</param>
/// <param name="RoomBId">Идентификатор второй комнаты.</param>
/// <param name="Kind">Тип двери/створа.</param>
/// <param name="Floor">Этаж, на котором расположен проём (для лифта — этаж комнаты A).</param>
/// <param name="Side">Сторона стены комнаты A, ведущая к комнате B; <see cref="EdgeSide.Internal"/> для лифта.</param>
/// <param name="CellX">Координата X ячейки проёма на сетке этажа.</param>
/// <param name="CellY">Координата Y ячейки проёма на сетке этажа.</param>
public sealed record DoorDef(
    int Id,
    int ConnectionId,
    int RoomAId,
    int RoomBId,
    DoorKind Kind,
    int Floor,
    EdgeSide Side,
    int CellX,
    int CellY);

/// <summary>
/// Полная детерминированная планировка станции: метаданные, палубы, комнаты, связи и двери.
/// </summary>
/// <remarks>
/// Объект неизменяем после создания; все коллекции перечисляются в стабильном детерминированном порядке.
/// Планировка восстанавливается из сида (<see cref="StationLayoutGenerator.Generate"/>) или из
/// <see cref="StationLayoutSaveState"/>; для будущей визуализации доступны прямоугольники комнат,
/// слоты, атмосфера из каталога, связи и двери.
/// </remarks>
public sealed class StationLayout
{
    /// <summary>Мировой сид вселенной, из которого сгенерирована станция.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Индекс галактики (0–255).</summary>
    public int GalaxyIndex { get; init; }

    /// <summary>Индекс системы внутри галактики.</summary>
    public int SystemIndex { get; init; }

    /// <summary>Индекс станции в системе (0..1023).</summary>
    public int StationIndex { get; init; }

    /// <summary>Производный сид экземпляра станции.</summary>
    public ulong StationSeed { get; init; }

    /// <summary>Стабильный идентификатор типа станции из <see cref="StationCatalog"/>.</summary>
    public string StationTypeId { get; init; } = string.Empty;

    /// <summary>Процедурное название станции.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Регистрационный код станции (например, <c>K-417</c>).</summary>
    public string RegistryCode { get; init; } = string.Empty;

    /// <summary>Лорное описание станции.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Класс размера станции.</summary>
    public StationSizeClass SizeClass { get; init; }

    /// <summary>Численность населения станции.</summary>
    public int Population { get; init; }

    /// <summary>Этажи (палубы) станции по возрастанию индекса.</summary>
    public IReadOnlyList<StationFloor> Floors { get; init; } = Array.Empty<StationFloor>();

    /// <summary>Комнаты станции по возрастанию <see cref="RoomNode.Id"/>.</summary>
    public IReadOnlyList<RoomNode> Rooms { get; init; } = Array.Empty<RoomNode>();

    /// <summary>Связи между комнатами (остовное дерево + петли + лифты).</summary>
    public IReadOnlyList<RoomConnection> Connections { get; init; } = Array.Empty<RoomConnection>();

    /// <summary>Дверные проёмы, соответствующие связям.</summary>
    public IReadOnlyList<DoorDef> Doors { get; init; } = Array.Empty<DoorDef>();

    /// <summary>Описание типа станции из каталога или <see langword="null"/>, если тип неизвестен.</summary>
    public StationTypeDefinition? TypeDefinition => StationCatalog.FindStationType(StationTypeId);

    /// <summary>Находит комнату по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="roomId">Идентификатор комнаты.</param>
    public RoomNode? FindRoom(int roomId)
    {
        if (roomId < 0 || roomId >= Rooms.Count)
        {
            return null;
        }

        RoomNode room = Rooms[roomId];
        return room.Id == roomId ? room : null;
    }
}
