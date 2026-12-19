using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Station.Mega;

/// <summary>Вид зоны «как построено» в непрерывном 3D-хабе станции.</summary>
public enum HubAreaKind
{
    /// <summary>Центральный зал (конкорс) — самый большой узел хаба.</summary>
    Hall = 0,

    /// <summary>Коридор между зонами.</summary>
    Corridor = 1,

    /// <summary>Комната/отсек (legacy-комната, пристроенный отсек или комната района).</summary>
    Room = 2,

    /// <summary>Наклонный пандус между ярусами.</summary>
    Ramp = 3,

    /// <summary>Галерея верхнего яруса района.</summary>
    Gallery = 4,

    /// <summary>Лестница между ярусами (видимые ступени, гладкий наклонный коллайдер).</summary>
    Stairs = 5,
}

/// <summary>Вид проёма между двумя зонами хаба.</summary>
public enum HubPassageKind
{
    /// <summary>Дверной проём комнаты.</summary>
    Door = 0,

    /// <summary>Открытый проход между коридорами (без створок и рамы).</summary>
    Opening = 1,

    /// <summary>Ворота из legacy-комнаты хаба в процедурный район.</summary>
    Gate = 2,

    /// <summary>Кромка пандуса (подошва или верх).</summary>
    Ramp = 3,

    /// <summary>Кромка лестницы (низ или верх пролёта).</summary>
    Stair = 4,

    /// <summary>Вертикальная связь кабиной лифта между площадками разных ярусов.</summary>
    Lift = 5,
}

/// <summary>
/// Зона хаба «как построено»: реальный прямоугольник на полу той же сцены, ярус, высота,
/// якорь бесшовного мира и оценка геометрии.
/// </summary>
/// <remarks>
/// Зоны описывают именно ту геометрию, которую строит <c>StationHubView</c> (legacy-зал, коридоры,
/// комнаты), <c>MegaHubLayoutBuilder</c> (отсеки у коридоров) и <c>MegaHubDistrictBuilder</c>
/// (кольцо, пандус, галерея, комнаты района) — без абстрактной сетки мега-плана. Это источник
/// истины для карты «СХЕМА ХАБА»: маршрут, проёмы и «вы здесь» считаются по реальным координатам.
/// </remarks>
public sealed record HubAreaSpec
{
    /// <summary>Порядковый номер зоны в схеме.</summary>
    public int Index { get; init; }

    /// <summary>Стабильный ASCII-идентификатор зоны (например, <c>concourse</c> или <c>mega:B-04</c>).</summary>
    public string AreaId { get; init; } = string.Empty;

    /// <summary>Идентификатор зоны для HUD и события смены комнаты (совпадает с <c>CurrentRoomId</c>).</summary>
    public string ZoneId { get; init; } = string.Empty;

    /// <summary>Короткий код зоны для схемы (например, <c>ЗАЛ</c> или <c>B-04</c>).</summary>
    public string Code { get; init; } = string.Empty;

    /// <summary>Название зоны для схемы и HUD.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Вид зоны.</summary>
    public HubAreaKind Kind { get; init; }

    /// <summary>Прямоугольник зоны на полу, метры (та же система координат, что у сцены хаба).</summary>
    public MegaHubPocketRect Rect { get; init; }

    /// <summary>Ярус: 0 — нижний, 1 — верхняя галерея района, 2 — третья палуба.</summary>
    public int Level { get; init; }

    /// <summary>Мировая высота пола зоны, метры.</summary>
    public float FloorY { get; init; }

    /// <summary>Высота потолка зоны, метры.</summary>
    public float HeightMeters { get; init; }

    /// <summary>Истина для скрытой/тайной зоны.</summary>
    public bool IsSecret { get; init; }

    /// <summary>Истина для legacy-зоны исходного хаба (зал, коридоры, канцелярия, храм, буфет, шлюз, кубрик).</summary>
    public bool IsLegacy { get; init; }

    /// <summary>Идентификатор комнаты мега-плана или -1 для legacy-зон.</summary>
    public int MegaRoomId { get; init; } = -1;

    /// <summary>Значение якоря бесшовного мира для зоны мега-палубы (0 — нет якоря).</summary>
    public ulong AnchorValue { get; init; }

    /// <summary>Стабильный ключ якоря зоны (пусто для legacy-зон).</summary>
    public string AnchorStableKey { get; init; } = string.Empty;

    /// <summary>Код палубы мега-плана (пусто для legacy-зон).</summary>
    public string DeckCode { get; init; } = string.Empty;

    /// <summary>Подпись службы зоны (пусто, если службы нет).</summary>
    public string ServiceLabel { get; init; } = string.Empty;

    /// <summary>Оценка геометрии зоны в условных единицах LowSpec-бюджета (0 для legacy-зон).</summary>
    public int MeshUnits { get; init; }

    /// <summary>Центр зоны по X, метры.</summary>
    public float CenterX => Rect.CenterX;

    /// <summary>Центр зоны по Z, метры.</summary>
    public float CenterZ => Rect.CenterZ;
}

/// <summary>
/// Реальный проём между двумя зонами хаба: сторона каждой зоны, мировые координаты центра,
/// ширина/высота и высота пола. Каждый проём — обычная проходимая геометрия в той же сцене.
/// </summary>
/// <param name="Index">Порядковый номер проёма.</param>
/// <param name="PassageId">Стабильный ASCII-идентификатор проёма.</param>
/// <param name="FromAreaId">Зона-источник.</param>
/// <param name="ToAreaId">Зона-цель.</param>
/// <param name="FromSide">Сторона зоны-источника, на которой стоит проём.</param>
/// <param name="ToSide">Сторона зоны-цели, на которой стоит проём.</param>
/// <param name="CenterX">Мировая X центра проёма.</param>
/// <param name="CenterZ">Мировая Z центра проёма.</param>
/// <param name="Width">Ширина проёма, метры.</param>
/// <param name="Height">Высота проёма от пола, метры.</param>
/// <param name="FloorY">Мировая высота пола в проёме, метры.</param>
/// <param name="Kind">Вид проёма.</param>
public sealed record HubPassageSpec(
    int Index,
    string PassageId,
    string FromAreaId,
    string ToAreaId,
    MegaHubPocketSide FromSide,
    MegaHubPocketSide ToSide,
    float CenterX,
    float CenterZ,
    float Width,
    float Height,
    float FloorY,
    HubPassageKind Kind)
{
    /// <summary>Истина для горизонтального проёма (плоскость стены перпендикулярна X).</summary>
    public bool IsAcrossX => FromSide is MegaHubPocketSide.East or MegaHubPocketSide.West;

    /// <summary>Истина для вертикальной связи кабиной лифта (площадки совпадают в плане).</summary>
    public bool IsLift => Kind == HubPassageKind.Lift;
}

/// <summary>Legacy-зона исходного 3D-хаба: идентификатор, код, название, вид, габарит и высота.</summary>
/// <param name="AreaId">Идентификатор зоны (совпадает с <c>StationHubView.RoomZones</c>).</param>
/// <param name="Code">Короткий код зоны для схемы.</param>
/// <param name="Title">Название зоны.</param>
/// <param name="Kind">Вид зоны.</param>
/// <param name="Rect">Прямоугольник зоны на полу, метры.</param>
/// <param name="HeightMeters">Высота потолка, метры.</param>
/// <param name="IsServiceRoom">Истина для комнаты со службой (не коридора).</param>
public sealed record HubLegacyAreaSpec(
    string AreaId,
    string Code,
    string Title,
    HubAreaKind Kind,
    MegaHubPocketRect Rect,
    float HeightMeters,
    bool IsServiceRoom);

/// <summary>Дверной проём legacy-хаба: зоны, стороны, центр на общей плоскости, ширина и высота.</summary>
/// <param name="PassageId">Стабильный идентификатор проёма.</param>
/// <param name="AreaAId">Первая зона.</param>
/// <param name="AreaBId">Вторая зона.</param>
/// <param name="SideA">Сторона первой зоны.</param>
/// <param name="SideB">Сторона второй зоны.</param>
/// <param name="CenterX">Мировая X центра проёма.</param>
/// <param name="CenterZ">Мировая Z центра проёма.</param>
/// <param name="Width">Ширина проёма, метры.</param>
/// <param name="Height">Высота проёма от пола, метры.</param>
public sealed record HubLegacyDoorSpec(
    string PassageId,
    string AreaAId,
    string AreaBId,
    MegaHubPocketSide SideA,
    MegaHubPocketSide SideB,
    float CenterX,
    float CenterZ,
    float Width,
    float Height);

/// <summary>
/// Раскладка legacy-хаба одной таблицей: 11 зон и 10 реальных дверных проёмов между ними.
/// </summary>
/// <remarks>
/// <para>
/// Таблица — зеркало компоновки <c>StationHubView</c> (<c>StationHubView.World.cs</c>,
/// <c>StationHubView.Rooms.cs</c>): зал, пять коридоров, канцелярия, храм, буфет, шлюз и кубрик.
/// Координаты проёмов совпадают с <c>BuildWallX</c>/<c>BuildWallZ</c> и
/// <c>WallOpening</c> в геометрии, поэтому схема, маршрут и «вы здесь» считаются по той же
/// геометрии, которую видит игрок, а не по абстрактной сетке мега-плана.
/// </para>
/// <para>
/// Двери — это проёмы шириной 2.0–2.2 м и высотой 2.5 м (как в стенах комнат); они не створки,
/// а обычные проходимые отверстия: игрок проходит через них пешком, без телепортов и загрузок.
/// </para>
/// </remarks>
public static class HubLegacyLayout
{
    /// <summary>Высота дверного проёма legacy-комнат, метры (совпадает с <c>WallOpening</c> в геометрии).</summary>
    public const float DoorHeightMeters = 2.5f;

    /// <summary>Идентификатор зала ожидания — корневой узел схемы.</summary>
    public const string HallAreaId = "concourse";

    private static readonly HubLegacyAreaSpec[] LegacyAreas =
    {
        new(HallAreaId, "ЗАЛ", "ЗАЛ ОЖИДАНИЯ", HubAreaKind.Hall,
            new MegaHubPocketRect(-6.0f, 6.0f, -7.0f, 5.0f), 3.9f, false),
        new("corridor_west", "КОР-З", "КОРИДОР · КАНЦЕЛЯРИЯ", HubAreaKind.Corridor,
            new MegaHubPocketRect(-9.5f, -6.0f, -1.1f, 0.9f), 2.7f, false),
        new("mission_office", "ОФИС", "КАНЦЕЛЯРИЯ КОНТРАКТОВ", HubAreaKind.Room,
            new MegaHubPocketRect(-16.0f, -9.5f, -3.4f, 2.8f), 3.4f, true),
        new("corridor_chapel", "КОР-Х", "КОРИДОР · ХРАМ", HubAreaKind.Corridor,
            new MegaHubPocketRect(-5.3f, -3.3f, 5.0f, 8.2f), 2.6f, false),
        new("chapel", "ХРАМ", "ВСЕЛЕНСКОЕ ПРАВОСЛАВИЕ", HubAreaKind.Room,
            new MegaHubPocketRect(-9.5f, 0.9f, 8.2f, 14.8f), 4.6f, true),
        new("corridor_bar", "КОР-Б", "КОРИДОР · БУФЕТ", HubAreaKind.Corridor,
            new MegaHubPocketRect(3.4f, 5.6f, 5.0f, 8.0f), 2.7f, false),
        new("bar", "БУФЕТ", "БУФЕТ «УСТАЛЫЙ ШТОРМАН»", HubAreaKind.Room,
            new MegaHubPocketRect(2.4f, 10.4f, 8.0f, 13.8f), 3.5f, true),
        new("corridor_east", "КОР-В", "КОРИДОР · ШЛЮЗ 3", HubAreaKind.Corridor,
            new MegaHubPocketRect(6.0f, 9.0f, -2.1f, -0.1f), 2.8f, false),
        new("gate_hall", "ШЛЮЗ", "ШЛЮЗ 3 · ПОСАДКА", HubAreaKind.Room,
            new MegaHubPocketRect(9.0f, 15.2f, -3.6f, 2.6f), 3.7f, true),
        new("corridor_crew", "КОР-К", "КОРИДОР · КУБРИК", HubAreaKind.Corridor,
            new MegaHubPocketRect(12.0f, 14.0f, 2.6f, 5.6f), 2.6f, false),
        new("crew_quarters", "КУБРИК", "КУБРИК ЭКИПАЖА", HubAreaKind.Room,
            new MegaHubPocketRect(11.4f, 18.2f, 5.6f, 11.4f), 3.3f, true),
    };

    private static readonly HubLegacyDoorSpec[] LegacyDoors =
    {
        new("door_hall_west", HallAreaId, "corridor_west", MegaHubPocketSide.West, MegaHubPocketSide.East,
            -6.0f, -0.1f, 2.0f, DoorHeightMeters),
        new("door_hall_chapel", HallAreaId, "corridor_chapel", MegaHubPocketSide.South, MegaHubPocketSide.North,
            -4.3f, 5.0f, 2.0f, DoorHeightMeters),
        new("door_hall_bar", HallAreaId, "corridor_bar", MegaHubPocketSide.South, MegaHubPocketSide.North,
            4.5f, 5.0f, 2.2f, DoorHeightMeters),
        new("door_hall_east", HallAreaId, "corridor_east", MegaHubPocketSide.East, MegaHubPocketSide.West,
            6.0f, -1.1f, 2.0f, DoorHeightMeters),
        new("door_west_office", "corridor_west", "mission_office", MegaHubPocketSide.West, MegaHubPocketSide.East,
            -9.5f, -0.1f, 2.0f, DoorHeightMeters),
        new("door_chapel", "corridor_chapel", "chapel", MegaHubPocketSide.South, MegaHubPocketSide.North,
            -4.3f, 8.2f, 2.0f, DoorHeightMeters),
        new("door_bar", "corridor_bar", "bar", MegaHubPocketSide.South, MegaHubPocketSide.North,
            4.5f, 8.0f, 2.2f, DoorHeightMeters),
        new("door_east_gate", "corridor_east", "gate_hall", MegaHubPocketSide.East, MegaHubPocketSide.West,
            9.0f, -1.1f, 2.0f, DoorHeightMeters),
        new("door_gate_crew", "gate_hall", "corridor_crew", MegaHubPocketSide.South, MegaHubPocketSide.North,
            13.0f, 2.6f, 2.0f, DoorHeightMeters),
        new("door_crew", "corridor_crew", "crew_quarters", MegaHubPocketSide.South, MegaHubPocketSide.North,
            13.0f, 5.6f, 2.0f, DoorHeightMeters),
    };

    /// <summary>Все legacy-зоны хаба в порядке компоновки.</summary>
    public static IReadOnlyList<HubLegacyAreaSpec> Areas => LegacyAreas;

    /// <summary>Все дверные проёмы legacy-хаба в порядке компоновки.</summary>
    public static IReadOnlyList<HubLegacyDoorSpec> Doors => LegacyDoors;

    /// <summary>Находит legacy-зону по идентификатору (или <see langword="null"/>).</summary>
    /// <param name="areaId">Идентификатор зоны.</param>
    public static HubLegacyAreaSpec? FindArea(string? areaId)
    {
        if (string.IsNullOrEmpty(areaId))
        {
            return null;
        }

        for (int i = 0; i < LegacyAreas.Length; i++)
        {
            if (string.Equals(LegacyAreas[i].AreaId, areaId, StringComparison.Ordinal))
            {
                return LegacyAreas[i];
            }
        }

        return null;
    }
}

/// <summary>Одна ненайденная/битая связь схемы хаба: причина для тестов и отладки.</summary>
/// <param name="AId">Первая зона.</param>
/// <param name="BId">Вторая зона.</param>
/// <param name="Reason">Почему связь признана невалидной.</param>
public sealed record HubSchemeIssue(string AId, string BId, string Reason);

/// <summary>
/// Схема хаба «как построено»: зоны, реальные проёмы и запросы к ним (маршрут, связность,
/// пересечения, тупики). Считается по геометрии той же сцены, детерминирована и не зависит от движка.
/// </summary>
public sealed class HubAsBuiltScheme
{
    /// <summary>Корневая зона схемы (зал ожидания).</summary>
    public string EntryAreaId { get; init; } = HubLegacyLayout.HallAreaId;

    /// <summary>Все зоны хаба в порядке построения.</summary>
    public IReadOnlyList<HubAreaSpec> Areas { get; init; } = Array.Empty<HubAreaSpec>();

    /// <summary>Все проёмы хаба в порядке построения.</summary>
    public IReadOnlyList<HubPassageSpec> Passages { get; init; } = Array.Empty<HubPassageSpec>();

    /// <summary>Габарит всех зон на полу, метры.</summary>
    public MegaHubPocketRect Bounds { get; init; }

    /// <summary>Число ярусов (1–3).</summary>
    public int LevelCount { get; init; } = 1;

    /// <summary>Истина, если схема построена в LowSpec-профиле района (влияет на бюджет геометрии).</summary>
    public bool IsLowSpec { get; init; } = true;

    /// <summary>Число legacy-зон.</summary>
    public int LegacyAreaCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Areas.Count; i++)
            {
                if (Areas[i].IsLegacy)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Число комнат (отсеков и комнат района) без зала и коридоров.</summary>
    public int RoomCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Areas.Count; i++)
            {
                if (Areas[i].Kind == HubAreaKind.Room)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Число дверных проёмов (комнаты и ворота района).</summary>
    public int DoorCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Passages.Count; i++)
            {
                if (Passages[i].Kind is HubPassageKind.Door or HubPassageKind.Gate)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Суммарная оценка геометрии зон мега-палубы (legacy-зоны не считаются).</summary>
    public int TotalMeshUnits
    {
        get
        {
            int total = 0;
            for (int i = 0; i < Areas.Count; i++)
            {
                total += Areas[i].MeshUnits;
            }

            return total;
        }
    }

    /// <summary>Лимит геометрии коридора/галереи/пандуса района (условные единицы LowSpec).</summary>
    public const int MaxSectionMeshUnits = 64;

    /// <summary>
    /// Истина, если схема уложилась в LowSpec-бюджеты: каждая комната в свой лимит, каждая секция
    /// района — в лимит секции, а вся мега-палуба — в сумму бюджета района и бюджета отсеков.
    /// </summary>
    public bool IsWithinLowSpecBudget
    {
        get
        {
            int roomLimit = IsLowSpec
                ? MegaHubDistrictBuilder.LowSpecMaxMeshUnitsPerRoom
                : MegaHubDistrictBuilder.HighDetailMaxMeshUnitsPerRoom;
            for (int i = 0; i < Areas.Count; i++)
            {
                HubAreaSpec area = Areas[i];
                if (area.MeshUnits <= 0)
                {
                    continue;
                }

                int limit = area.Kind == HubAreaKind.Room ? roomLimit : MaxSectionMeshUnits;
                if (area.MeshUnits > limit)
                {
                    return false;
                }
            }

            int districtBudget = IsLowSpec
                ? MegaHubDistrictBuilder.LowSpecMaxDistrictMeshUnits
                : MegaHubDistrictBuilder.HighDetailMaxDistrictMeshUnits;
            int budget = districtBudget
                + (MegaHubLayoutBuilder.LowSpecMaxMeshUnitsPerPocket * MegaHubLayoutBuilder.MaxPocketCount);
            return TotalMeshUnits <= budget;
        }
    }

    /// <summary>Находит зону по стабильному идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="areaId">Идентификатор зоны.</param>
    public HubAreaSpec? FindArea(string? areaId)
    {
        if (string.IsNullOrEmpty(areaId))
        {
            return null;
        }

        for (int i = 0; i < Areas.Count; i++)
        {
            if (string.Equals(Areas[i].AreaId, areaId, StringComparison.Ordinal))
            {
                return Areas[i];
            }
        }

        return null;
    }

    /// <summary>Находит зону по идентификатору HUD-зоны или возвращает <see langword="null"/>.</summary>
    /// <param name="zoneId">Идентификатор зоны HUD.</param>
    public HubAreaSpec? FindAreaByZone(string? zoneId)
    {
        if (string.IsNullOrEmpty(zoneId))
        {
            return null;
        }

        for (int i = 0; i < Areas.Count; i++)
        {
            if (string.Equals(Areas[i].ZoneId, zoneId, StringComparison.Ordinal)
                || string.Equals(Areas[i].AreaId, zoneId, StringComparison.Ordinal))
            {
                return Areas[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает зону под точкой на указанном ярусе (или -1).</summary>
    /// <param name="x">Мировая X, метры.</param>
    /// <param name="z">Мировая Z, метры.</param>
    /// <param name="level">Ярус.</param>
    public int AreaIndexAt(float x, float z, int level)
    {
        for (int i = 0; i < Areas.Count; i++)
        {
            HubAreaSpec area = Areas[i];
            if (area.Level == level && area.Rect.Contains(x, z))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Все проёмы, которые касаются зоны (в обе стороны).</summary>
    /// <param name="areaId">Идентификатор зоны.</param>
    public List<HubPassageSpec> PassagesOf(string areaId)
    {
        var result = new List<HubPassageSpec>(4);
        if (string.IsNullOrEmpty(areaId))
        {
            return result;
        }

        for (int i = 0; i < Passages.Count; i++)
        {
            HubPassageSpec passage = Passages[i];
            if (string.Equals(passage.FromAreaId, areaId, StringComparison.Ordinal)
                || string.Equals(passage.ToAreaId, areaId, StringComparison.Ordinal))
            {
                result.Add(passage);
            }
        }

        return result;
    }

    /// <summary>Ищет проём между двумя зонами (в любую сторону) или <see langword="null"/>.</summary>
    /// <param name="areaAId">Первая зона.</param>
    /// <param name="areaBId">Вторая зона.</param>
    public HubPassageSpec? FindPassage(string areaAId, string areaBId)
    {
        for (int i = 0; i < Passages.Count; i++)
        {
            HubPassageSpec passage = Passages[i];
            bool direct = string.Equals(passage.FromAreaId, areaAId, StringComparison.Ordinal)
                && string.Equals(passage.ToAreaId, areaBId, StringComparison.Ordinal);
            bool reverse = string.Equals(passage.FromAreaId, areaBId, StringComparison.Ordinal)
                && string.Equals(passage.ToAreaId, areaAId, StringComparison.Ordinal);
            if (direct || reverse)
            {
                return passage;
            }
        }

        return null;
    }

    /// <summary>
    /// Строит кратчайший маршрут по реальным проёмам (BFS). Маршрут пеший: каждый шаг — проход
    /// через существующую геометрию, а не телепорт.
    /// </summary>
    /// <param name="fromAreaId">Начальная зона.</param>
    /// <param name="toAreaId">Целевая зона.</param>
    /// <returns>Идентификаторы зон от начальной до целевой; пусто, если маршрута нет.</returns>
    public List<string> Route(string fromAreaId, string toAreaId)
    {
        var route = new List<string>();
        HubAreaSpec? from = FindArea(fromAreaId);
        HubAreaSpec? to = FindArea(toAreaId);
        if (from is null || to is null)
        {
            return route;
        }

        if (string.Equals(from.AreaId, to.AreaId, StringComparison.Ordinal))
        {
            route.Add(from.AreaId);
            return route;
        }

        Dictionary<string, List<string>> adjacency = BuildAdjacency();
        var previous = new Dictionary<string, string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal) { from.AreaId };
        var queue = new Queue<string>();
        queue.Enqueue(from.AreaId);
        while (queue.Count > 0)
        {
            string current = queue.Dequeue();
            if (string.Equals(current, to.AreaId, StringComparison.Ordinal))
            {
                break;
            }

            if (!adjacency.TryGetValue(current, out List<string>? neighbours))
            {
                continue;
            }

            for (int i = 0; i < neighbours.Count; i++)
            {
                string next = neighbours[i];
                if (!visited.Add(next))
                {
                    continue;
                }

                previous[next] = current;
                queue.Enqueue(next);
            }
        }

        if (!visited.Contains(to.AreaId))
        {
            return route;
        }

        string cursor = to.AreaId;
        while (true)
        {
            route.Add(cursor);
            if (string.Equals(cursor, from.AreaId, StringComparison.Ordinal))
            {
                break;
            }

            if (!previous.TryGetValue(cursor, out string? parent))
            {
                route.Clear();
                return route;
            }

            cursor = parent;
        }

        route.Reverse();
        return route;
    }

    /// <summary>Проверяет, что из зоны достижимы все зоны схемы по реальным проёмам.</summary>
    /// <param name="rootAreaId">Стартовая зона.</param>
    public bool IsConnectedFrom(string rootAreaId)
    {
        HubAreaSpec? root = FindArea(rootAreaId);
        if (root is null)
        {
            return false;
        }

        Dictionary<string, List<string>> adjacency = BuildAdjacency();
        var visited = new HashSet<string>(StringComparer.Ordinal) { root.AreaId };
        var queue = new Queue<string>();
        queue.Enqueue(root.AreaId);
        while (queue.Count > 0)
        {
            string current = queue.Dequeue();
            if (!adjacency.TryGetValue(current, out List<string>? neighbours))
            {
                continue;
            }

            for (int i = 0; i < neighbours.Count; i++)
            {
                if (visited.Add(neighbours[i]))
                {
                    queue.Enqueue(neighbours[i]);
                }
            }
        }

        for (int i = 0; i < Areas.Count; i++)
        {
            if (!visited.Contains(Areas[i].AreaId))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Проверяет каждый проём на «реальность»: обе зоны существуют, их стороны — общая плоскость,
    /// а сам проём лежит внутри кромок обеих зон. Пустой список — проёмы совпадают с геометрией.
    /// </summary>
    public List<HubSchemeIssue> FindInvalidPassages()
    {
        var issues = new List<HubSchemeIssue>();
        for (int i = 0; i < Passages.Count; i++)
        {
            HubPassageSpec passage = Passages[i];
            HubAreaSpec? from = FindArea(passage.FromAreaId);
            HubAreaSpec? to = FindArea(passage.ToAreaId);
            if (from is null || to is null)
            {
                issues.Add(new HubSchemeIssue(
                    passage.FromAreaId,
                    passage.ToAreaId,
                    "зона не найдена: " + passage.PassageId));
                continue;
            }

            if (from.Level != to.Level
                && passage.Kind is not (HubPassageKind.Ramp or HubPassageKind.Stair or HubPassageKind.Lift))
            {
                issues.Add(new HubSchemeIssue(from.AreaId, to.AreaId, "ярусы не совпадают: " + passage.PassageId));
                continue;
            }

            if (passage.IsLift)
            {
                if (!IsLiftFootprintValid(from, to, passage, out string liftReason))
                {
                    issues.Add(new HubSchemeIssue(from.AreaId, to.AreaId, liftReason + ": " + passage.PassageId));
                }

                continue;
            }

            if (!IsPassageGeometryValid(from, to, passage, out string reason))
            {
                issues.Add(new HubSchemeIssue(from.AreaId, to.AreaId, reason + ": " + passage.PassageId));
            }
        }

        return issues;
    }

    /// <summary>
    /// Ищет пересекающиеся зоны одного яруса (двойные стены/наложение геометрии). Допуск
    /// <paramref name="epsilon"/> не считает касание кромок пересечением.
    /// </summary>
    /// <param name="epsilon">Допуск на касание общих кромок, метры.</param>
    public List<HubSchemeIssue> FindOverlappingAreas(float epsilon = 0.02f)
    {
        var issues = new List<HubSchemeIssue>();
        for (int i = 0; i < Areas.Count; i++)
        {
            HubAreaSpec a = Areas[i];
            for (int j = i + 1; j < Areas.Count; j++)
            {
                HubAreaSpec b = Areas[j];
                if (a.Level != b.Level)
                {
                    continue;
                }

                if (a.Rect.Overlaps(b.Rect, -epsilon))
                {
                    issues.Add(new HubSchemeIssue(a.AreaId, b.AreaId, "зоны пересекаются (двойная стена)"));
                }
            }
        }

        return issues;
    }

    /// <summary>Зоны без единого проёма (изолированные «комнаты-пустышки»).</summary>
    public List<string> FindIsolatedAreas()
    {
        var result = new List<string>();
        Dictionary<string, List<string>> adjacency = BuildAdjacency();
        for (int i = 0; i < Areas.Count; i++)
        {
            string id = Areas[i].AreaId;
            if (!adjacency.TryGetValue(id, out List<string>? neighbours) || neighbours.Count == 0)
            {
                result.Add(id);
            }
        }

        return result;
    }

    /// <summary>
    /// Зоны-тупики: ровно один проём, но сама зона — коридор/галерея/пандус (комната с одной
    /// дверью — это норма, а коридор, упирающийся в стену, — потерянный проход).
    /// </summary>
    public List<string> FindCorridorDeadEnds()
    {
        var result = new List<string>();
        Dictionary<string, List<string>> adjacency = BuildAdjacency();
        for (int i = 0; i < Areas.Count; i++)
        {
            HubAreaSpec area = Areas[i];
            if (area.Kind is not (HubAreaKind.Corridor or HubAreaKind.Gallery or HubAreaKind.Ramp or HubAreaKind.Stairs))
            {
                continue;
            }

            if (adjacency.TryGetValue(area.AreaId, out List<string>? neighbours) && neighbours.Count <= 1)
            {
                result.Add(area.AreaId);
            }
        }

        return result;
    }

    /// <summary>Пары зон, соединённые более чем одним проёмом (дубли дверей/стен).</summary>
    public List<HubSchemeIssue> FindDuplicatePassages()
    {
        var result = new List<HubSchemeIssue>();
        var seen = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < Passages.Count; i++)
        {
            HubPassageSpec passage = Passages[i];
            string key = string.CompareOrdinal(passage.FromAreaId, passage.ToAreaId) <= 0
                ? passage.FromAreaId + "|" + passage.ToAreaId
                : passage.ToAreaId + "|" + passage.FromAreaId;
            if (seen.TryGetValue(key, out string? first))
            {
                result.Add(new HubSchemeIssue(
                    passage.FromAreaId,
                    passage.ToAreaId,
                    "дубль проёма: " + first + " / " + passage.PassageId));
                continue;
            }

            seen[key] = passage.PassageId;
        }

        return result;
    }

    /// <summary>Соседние зоны, до которых можно дойти через один проём.</summary>
    /// <param name="areaId">Идентификатор зоны.</param>
    public List<string> NeighbourAreas(string areaId)
    {
        Dictionary<string, List<string>> adjacency = BuildAdjacency();
        return adjacency.TryGetValue(areaId, out List<string>? neighbours)
            ? new List<string>(neighbours)
            : new List<string>();
    }

    private Dictionary<string, List<string>> BuildAdjacency()
    {
        var adjacency = new Dictionary<string, List<string>>(Areas.Count, StringComparer.Ordinal);
        for (int i = 0; i < Areas.Count; i++)
        {
            adjacency[Areas[i].AreaId] = new List<string>(4);
        }

        for (int i = 0; i < Passages.Count; i++)
        {
            HubPassageSpec passage = Passages[i];
            if (!adjacency.TryGetValue(passage.FromAreaId, out List<string>? from)
                || !adjacency.TryGetValue(passage.ToAreaId, out List<string>? to))
            {
                continue;
            }

            if (!from.Contains(passage.ToAreaId))
            {
                from.Add(passage.ToAreaId);
            }

            if (!to.Contains(passage.FromAreaId))
            {
                to.Add(passage.FromAreaId);
            }
        }

        return adjacency;
    }

    /// <summary>Полу-толщина стены legacy-коридора, к которой пристроен отсек, метры.</summary>
    private const float PocketWallHalfThicknessMeters = 0.15f;

    /// <summary>
    /// Проверяет вертикальную связь лифта: площадки разных ярусов обязаны стоять друг над другом
    /// (общий след в плане), иначе кабина «летала» бы сквозь стену.
    /// </summary>
    private static bool IsLiftFootprintValid(
        HubAreaSpec from,
        HubAreaSpec to,
        HubPassageSpec passage,
        out string reason)
    {
        reason = "площадки лифта не совпадают в плане";
        if (from.Level == to.Level)
        {
            reason = "площадки лифта на одном ярусе";
            return false;
        }

        if (!from.Rect.Overlaps(to.Rect, -0.02f))
        {
            return false;
        }

        return passage.Width >= HubCapsuleWalk.CapsuleRadiusMeters * 2.0f
            && passage.Height >= HubCapsuleWalk.CapsuleHeightMeters;
    }

    private static bool IsPassageGeometryValid(
        HubAreaSpec from,
        HubAreaSpec to,
        HubPassageSpec passage,
        out string reason)
    {
        const float tolerance = 0.02f;

        // Отсек у legacy-коридора начинается на внешней плоскости его стены (0.15 м от осевой
        // линии), а прямоугольник коридора — по осевой. Это та же стена, поэтому для дверей
        // отсеков допускается полу-толщина стены, иначе схема «не видела» бы реальный проём.
        float planeTolerance = passage.PassageId.StartsWith("pocket:", StringComparison.Ordinal)
            ? PocketWallHalfThicknessMeters + tolerance
            : tolerance;
        reason = "проём не совпадает с кромками зон";
        if (from.Rect.Equals(default(MegaHubPocketRect)) || to.Rect.Equals(default(MegaHubPocketRect)))
        {
            return false;
        }

        if (!IsOpposite(passage.FromSide, passage.ToSide))
        {
            reason = "стороны проёма не противоположны";
            return false;
        }

        float half = passage.Width * 0.5f;
        if (passage.IsAcrossX)
        {
            if (Math.Abs(SideCoordinate(from.Rect, passage.FromSide) - passage.CenterX) > planeTolerance
                || Math.Abs(SideCoordinate(to.Rect, passage.ToSide) - passage.CenterX) > planeTolerance)
            {
                reason = "плоскость X проёма не совпадает с кромками зон";
                return false;
            }

            float min = passage.CenterZ - half;
            float max = passage.CenterZ + half;
            if (min < from.Rect.MinZ - tolerance || max > from.Rect.MaxZ + tolerance
                || min < to.Rect.MinZ - tolerance || max > to.Rect.MaxZ + tolerance)
            {
                reason = "проём выходит за кромку зоны";
                return false;
            }
        }
        else
        {
            if (Math.Abs(SideCoordinate(from.Rect, passage.FromSide) - passage.CenterZ) > planeTolerance
                || Math.Abs(SideCoordinate(to.Rect, passage.ToSide) - passage.CenterZ) > planeTolerance)
            {
                reason = "плоскость Z проёма не совпадает с кромками зон";
                return false;
            }

            float min = passage.CenterX - half;
            float max = passage.CenterX + half;
            if (min < from.Rect.MinX - tolerance || max > from.Rect.MaxX + tolerance
                || min < to.Rect.MinX - tolerance || max > to.Rect.MaxX + tolerance)
            {
                reason = "проём выходит за кромку зоны";
                return false;
            }
        }

        return true;
    }

    private static bool IsOpposite(MegaHubPocketSide a, MegaHubPocketSide b)
        => (a, b) is (MegaHubPocketSide.North, MegaHubPocketSide.South)
            or (MegaHubPocketSide.South, MegaHubPocketSide.North)
            or (MegaHubPocketSide.West, MegaHubPocketSide.East)
            or (MegaHubPocketSide.East, MegaHubPocketSide.West);

    private static float SideCoordinate(MegaHubPocketRect rect, MegaHubPocketSide side) => side switch
    {
        MegaHubPocketSide.West => rect.MinX,
        MegaHubPocketSide.East => rect.MaxX,
        MegaHubPocketSide.North => rect.MinZ,
        _ => rect.MaxZ,
    };
}

/// <summary>Один шаг пешего прохода капсулой по схеме хаба.</summary>
/// <param name="AreaId">Зона, в которой оканчивается шаг.</param>
/// <param name="PassageId">Проём, через который капсула прошла (пусто для стартового шага).</param>
/// <param name="X">Мировая X точки шага.</param>
/// <param name="Z">Мировая Z точки шага.</param>
/// <param name="Level">Ярус точки шага.</param>
public sealed record HubCapsuleStep(string AreaId, string PassageId, float X, float Z, int Level);

/// <summary>Результат детерминированного прохода капсулы по маршруту схемы.</summary>
/// <param name="Success">Истина, если капсула прошла маршрут целиком.</param>
/// <param name="FailureReason">Причина остановки (пусто при успехе).</param>
/// <param name="Steps">Шаги прохода от стартовой зоны к целевой.</param>
public sealed record HubCapsuleWalkResult(
    bool Success,
    string FailureReason,
    IReadOnlyList<HubCapsuleStep> Steps);

/// <summary>
/// Детерминированный проход капсулы игрока по реальным проёмам хаба (headless-проверка маршрутов).
/// </summary>
/// <remarks>
/// <para>
/// Капсула идёт по прямым отрезкам «центр зоны → центр проёма → центр следующей зоны» и проверяет,
/// что каждый отрезок остаётся внутри зон, а каждый проём вмещает капсулу с зазором. Это та же
/// геометрия, по которой ходит <c>CharacterBody3D</c> игрока: если проход проходит здесь, он
/// проходим и в сцене (никаких загрузок, телепортов и подмены сцен по пути).
/// </para>
/// <para>
/// Модель чистая: без движка, времени и генератора случайных чисел, поэтому проверяется в
/// unit-тестах и годится как headless-регрессия «из зала в канцелярию/буфет/храм/док/кубрик/район».
/// Размеры капсулы совпадают с игроком хаба (r = 0.30 м, h = 1.05 м, см. <c>docs/station-hub-world.md</c>).
/// </para>
/// </remarks>
public static class HubCapsuleWalk
{
    /// <summary>Радиус капсулы игрока, метры (совпадает с <c>CharacterBody3D</c> хаба).</summary>
    public const float CapsuleRadiusMeters = 0.30f;

    /// <summary>Высота капсулы игрока, метры (совпадает с <c>CharacterBody3D</c> хаба).</summary>
    public const float CapsuleHeightMeters = 1.05f;

    /// <summary>Минимальный зазор между капсулой и кромкой проёма, метры.</summary>
    public const float ClearanceMeters = 0.10f;

    /// <summary>Число точек выборки на отрезке (проверка «не вышли за зоны»).</summary>
    private const int SegmentSamples = 9;

    /// <summary>Проходит капсулой маршрут между двумя зонами схемы.</summary>
    /// <param name="scheme">Схема хаба «как построено».</param>
    /// <param name="fromAreaId">Стартовая зона.</param>
    /// <param name="toAreaId">Целевая зона.</param>
    /// <returns>Результат прохода с шагами и причиной остановки.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="scheme"/> равен <see langword="null"/>.</exception>
    public static HubCapsuleWalkResult Simulate(HubAsBuiltScheme scheme, string fromAreaId, string toAreaId)
    {
        ArgumentNullException.ThrowIfNull(scheme);
        var steps = new List<HubCapsuleStep>();
        List<string> route = scheme.Route(fromAreaId, toAreaId);
        if (route.Count == 0)
        {
            return new HubCapsuleWalkResult(false, $"маршрут {fromAreaId} → {toAreaId} не найден", steps);
        }

        HubAreaSpec? start = scheme.FindArea(route[0]);
        if (start is null)
        {
            return new HubCapsuleWalkResult(false, "стартовая зона не найдена", steps);
        }

        steps.Add(new HubCapsuleStep(start.AreaId, string.Empty, start.CenterX, start.CenterZ, start.Level));
        for (int i = 1; i < route.Count; i++)
        {
            HubAreaSpec? from = scheme.FindArea(route[i - 1]);
            HubAreaSpec? to = scheme.FindArea(route[i]);
            if (from is null || to is null)
            {
                return new HubCapsuleWalkResult(false, "зона маршрута не найдена", steps);
            }

            HubPassageSpec? passage = scheme.FindPassage(from.AreaId, to.AreaId);
            if (passage is null)
            {
                return new HubCapsuleWalkResult(false, $"{from.AreaId} → {to.AreaId}: нет проёма", steps);
            }

            float needed = (CapsuleRadiusMeters * 2.0f) + ClearanceMeters;
            if (passage.Width < needed)
            {
                return new HubCapsuleWalkResult(
                    false,
                    $"{passage.PassageId}: проём {passage.Width:0.00} м уже капсулы ({needed:0.00} м)",
                    steps);
            }

            if (passage.Height < CapsuleHeightMeters)
            {
                return new HubCapsuleWalkResult(
                    false,
                    $"{passage.PassageId}: высота {passage.Height:0.00} м ниже капсулы",
                    steps);
            }

            if (!SegmentInside(from, to, from.CenterX, from.CenterZ, passage.CenterX, passage.CenterZ)
                || !SegmentInside(from, to, passage.CenterX, passage.CenterZ, to.CenterX, to.CenterZ))
            {
                return new HubCapsuleWalkResult(false, $"{passage.PassageId}: отрезок выходит за зоны", steps);
            }

            steps.Add(new HubCapsuleStep(to.AreaId, passage.PassageId, to.CenterX, to.CenterZ, to.Level));
        }

        return new HubCapsuleWalkResult(true, string.Empty, steps);
    }

    private static bool SegmentInside(
        HubAreaSpec from,
        HubAreaSpec to,
        float x0,
        float z0,
        float x1,
        float z1)
    {
        const float tolerance = 0.05f;
        for (int i = 0; i <= SegmentSamples; i++)
        {
            float t = i / (float)SegmentSamples;
            float x = x0 + ((x1 - x0) * t);
            float z = z0 + ((z1 - z0) * t);
            if (!InsideWithTolerance(from.Rect, x, z, tolerance) && !InsideWithTolerance(to.Rect, x, z, tolerance))
            {
                return false;
            }
        }

        return true;
    }

    private static bool InsideWithTolerance(MegaHubPocketRect rect, float x, float z, float tolerance)
        => x >= rect.MinX - tolerance && x <= rect.MaxX + tolerance
        && z >= rect.MinZ - tolerance && z <= rect.MaxZ + tolerance;
}

/// <summary>
/// Сборщик схемы хаба «как построено» из готовых планов: мега-плана, отсеков у коридоров и района.
/// </summary>
/// <remarks>
/// <para>
/// Схема склеивает три источника одной сцены: legacy-комнаты/коридоры (<see cref="HubLegacyLayout"/>),
/// отсеки <see cref="MegaHubLayout"/> и район <see cref="MegaHubDistrictPlan"/>. Никаких новых
/// сцен, загрузок и телепортов: каждая зона и каждый проём — уже существующая геометрия хаба.
/// </para>
/// <para>
/// Метод чистый и детерминированный: порядок зон и проёмов задан планами, случайность не используется.
/// </para>
/// </remarks>
public static class HubAsBuiltSchemeBuilder
{
    private const float PocketHeightMeters = 3.0f;

    private const string LegacyPrefix = "legacy:";

    /// <summary>Строит схему хаба из планов отсеков и района.</summary>
    /// <param name="plan">Мега-план станции (для проверки комнат и порядка якорей).</param>
    /// <param name="pockets">План отсеков у коридоров.</param>
    /// <param name="district">План района (может быть <see langword="null"/>, если район не построен).</param>
    /// <returns>Схема зон и проёмов «как построено».</returns>
    /// <exception cref="ArgumentNullException">
    /// Если <paramref name="plan"/> или <paramref name="pockets"/> равны <see langword="null"/>.
    /// </exception>
    public static HubAsBuiltScheme Build(
        MegaStationPlan plan,
        MegaHubLayout pockets,
        MegaHubDistrictPlan? district)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(pockets);

        var areas = new List<HubAreaSpec>(
            HubLegacyLayout.Areas.Count + pockets.PocketCount + MegaHubDistrictBuilder.MaxRoomCount + 10);
        var passages = new List<HubPassageSpec>(HubLegacyLayout.Doors.Count + pockets.PocketCount + 24);
        var ids = new HashSet<string>(StringComparer.Ordinal);

        for (int i = 0; i < HubLegacyLayout.Areas.Count; i++)
        {
            HubLegacyAreaSpec legacy = HubLegacyLayout.Areas[i];
            areas.Add(new HubAreaSpec
            {
                Index = areas.Count,
                AreaId = legacy.AreaId,
                ZoneId = legacy.AreaId,
                Code = legacy.Code,
                Title = legacy.Title,
                Kind = legacy.Kind,
                Rect = legacy.Rect,
                Level = 0,
                FloorY = 0.0f,
                HeightMeters = legacy.HeightMeters,
                IsLegacy = true,
                MegaRoomId = -1,
            });
            ids.Add(legacy.AreaId);
        }

        for (int i = 0; i < HubLegacyLayout.Doors.Count; i++)
        {
            HubLegacyDoorSpec door = HubLegacyLayout.Doors[i];
            passages.Add(new HubPassageSpec(
                passages.Count,
                door.PassageId,
                door.AreaAId,
                door.AreaBId,
                door.SideA,
                door.SideB,
                door.CenterX,
                door.CenterZ,
                door.Width,
                door.Height,
                0.0f,
                HubPassageKind.Door));
        }

        for (int i = 0; i < pockets.Pockets.Count; i++)
        {
            MegaHubPocketSpec pocket = pockets.Pockets[i];
            if (pocket.MegaRoomId < 0 || pocket.MegaRoomId >= plan.Rooms.Count)
            {
                // Битый/старый план: отсек без комнаты не попадает в схему, чтобы карта и маршрут
                // не показывали проход в несуществующую зону.
                continue;
            }

            string areaId = UniqueId(ids, "mega:" + pocket.Code);
            areas.Add(new HubAreaSpec
            {
                Index = areas.Count,
                AreaId = areaId,
                ZoneId = "mega:" + pocket.Code,
                Code = pocket.Code,
                Title = pocket.SignText,
                Kind = HubAreaKind.Room,
                Rect = pocket.Rect,
                Level = 0,
                FloorY = 0.0f,
                HeightMeters = PocketHeightMeters,
                IsSecret = pocket.IsSecret,
                MegaRoomId = pocket.MegaRoomId,
                AnchorValue = pocket.RoomAnchorValue,
                AnchorStableKey = pocket.AnchorStableKey,
                DeckCode = pocket.DeckCode,
                ServiceLabel = pocket.ServiceLabel,
                MeshUnits = pocket.MeshUnits,
            });

            MegaHubPocketSide corridorSide = MegaHubDistrictBuilder.Opposite(pocket.SharedSide);
            passages.Add(new HubPassageSpec(
                passages.Count,
                "pocket:" + pocket.Code,
                pocket.HubZoneId,
                areaId,
                corridorSide,
                pocket.SharedSide,
                pocket.DoorX,
                pocket.DoorZ,
                pocket.DoorWidth,
                pocket.DoorHeight,
                0.0f,
                HubPassageKind.Door));
        }

        var districtIds = new Dictionary<string, string>(StringComparer.Ordinal);
        if (district is not null)
        {
            for (int i = 0; i < district.Sections.Count; i++)
            {
                MegaHubSectionSpec section = district.Sections[i];
                string areaId = UniqueId(ids, section.ZoneId);
                districtIds[section.SectionId] = areaId;
                areas.Add(new HubAreaSpec
                {
                    Index = areas.Count,
                    AreaId = areaId,
                    ZoneId = section.ZoneId,
                    Code = section.DeckCode + "·" + (section.Level + 1),
                    Title = section.Title,
Kind = section.IsStairs
                        ? HubAreaKind.Stairs
                        : section.IsRamp
                            ? HubAreaKind.Ramp
                            : section.IsLobby
                                ? HubAreaKind.Room
                                : section.Level > 0 ? HubAreaKind.Gallery : HubAreaKind.Corridor,
                    Rect = section.Rect,
                    Level = section.Level,
                    FloorY = section.FloorY,
                    HeightMeters = section.Height,
                    DeckCode = section.DeckCode,
                    MeshUnits = section.MeshUnits,
                });
            }

            for (int i = 0; i < district.Rooms.Count; i++)
            {
                MegaHubDistrictRoom room = district.Rooms[i];
                if (room.MegaRoomId < 0 || room.MegaRoomId >= plan.Rooms.Count)
                {
                    continue;
                }

                string areaId = UniqueId(ids, room.ZoneId);
                districtIds[room.SiteId] = areaId;
                areas.Add(new HubAreaSpec
                {
                    Index = areas.Count,
                    AreaId = areaId,
                    ZoneId = room.ZoneId,
                    Code = room.Code,
                    Title = room.SignText,
                    Kind = HubAreaKind.Room,
                    Rect = room.Rect,
                    Level = room.Level,
                    FloorY = room.FloorY,
                    HeightMeters = room.Height,
                    IsSecret = room.IsSecret,
                    MegaRoomId = room.MegaRoomId,
                    AnchorValue = room.RoomAnchorValue,
                    AnchorStableKey = room.AnchorStableKey,
                    DeckCode = room.DeckCode,
                    ServiceLabel = room.ServiceLabel,
                    MeshUnits = room.MeshUnits,
                });
            }

            for (int i = 0; i < district.Links.Count; i++)
            {
                MegaHubDistrictLink link = district.Links[i];
                string fromId = ResolveDistrictAreaId(link.FromId, districtIds);
                string toId = ResolveDistrictAreaId(link.ToId, districtIds);
                if (fromId.Length == 0 || toId.Length == 0)
                {
                    continue;
                }

                passages.Add(new HubPassageSpec(
                    passages.Count,
                    "district:" + link.Index,
                    fromId,
                    toId,
                    link.FromSide,
                    link.ToSide,
                    link.CenterX,
                    link.CenterZ,
                    link.Width,
                    link.Height,
                    link.FloorY,
                    ToPassageKind(link.Kind)));
            }
        }

        return new HubAsBuiltScheme
        {
            EntryAreaId = HubLegacyLayout.HallAreaId,
            Areas = areas,
            Passages = passages,
            Bounds = ComputeBounds(areas),
            LevelCount = ResolveLevelCount(areas),
            IsLowSpec = district?.IsLowSpec ?? true,
        };
    }

    private static HubPassageKind ToPassageKind(MegaHubDistrictLinkKind kind) => kind switch
    {
        MegaHubDistrictLinkKind.Opening => HubPassageKind.Opening,
        MegaHubDistrictLinkKind.Gate => HubPassageKind.Gate,
        MegaHubDistrictLinkKind.Lift => HubPassageKind.Lift,
        MegaHubDistrictLinkKind.StairFoot or MegaHubDistrictLinkKind.StairTop => HubPassageKind.Stair,
        MegaHubDistrictLinkKind.RampFoot or MegaHubDistrictLinkKind.RampTop => HubPassageKind.Ramp,
        _ => HubPassageKind.Door,
    };

    private static string ResolveDistrictAreaId(string linkId, Dictionary<string, string> districtIds)
    {
        if (linkId.StartsWith(LegacyPrefix, StringComparison.Ordinal))
        {
            string zone = linkId.Substring(LegacyPrefix.Length);
            return HubLegacyLayout.FindArea(zone) is null ? string.Empty : zone;
        }

        return districtIds.TryGetValue(linkId, out string? areaId) ? areaId : string.Empty;
    }

    private static string UniqueId(HashSet<string> ids, string id)
    {
        if (ids.Add(id))
        {
            return id;
        }

        // Дубль кода в двух планах (битый/старый план) не должен ломать маршрут: зона получает
        // суффикс и остаётся отдельным узлом схемы.
        int suffix = 2;
        while (!ids.Add(id + "#" + suffix))
        {
            suffix++;
        }

        return id + "#" + suffix;
    }

    private static MegaHubPocketRect ComputeBounds(List<HubAreaSpec> areas)
    {
        if (areas.Count == 0)
        {
            return default;
        }

        float minX = float.MaxValue;
        float maxX = float.MinValue;
        float minZ = float.MaxValue;
        float maxZ = float.MinValue;
        for (int i = 0; i < areas.Count; i++)
        {
            MegaHubPocketRect rect = areas[i].Rect;
            minX = Math.Min(minX, rect.MinX);
            maxX = Math.Max(maxX, rect.MaxX);
            minZ = Math.Min(minZ, rect.MinZ);
            maxZ = Math.Max(maxZ, rect.MaxZ);
        }

        return new MegaHubPocketRect(minX, maxX, minZ, maxZ);
    }

    private static int ResolveLevelCount(List<HubAreaSpec> areas)
    {
        int maxLevel = 0;
        for (int i = 0; i < areas.Count; i++)
        {
            if (areas[i].Level > maxLevel)
            {
                maxLevel = areas[i].Level;
            }
        }

        return maxLevel + 1;
    }
}