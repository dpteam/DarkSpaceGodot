using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Station.Mega;

/// <summary>Тип проходимой секции процедурного района мега-хаба.</summary>
public enum MegaHubSectionKind
{
    /// <summary>Коридор/галерея с плоским полом.</summary>
    Corridor = 0,

    /// <summary>Пандус между ярусами района (пол наклонён вдоль X).</summary>
    Ramp = 1,

/// <summary>Лифтовой холл: площадка у шахты лифта, одна дверь в районе и проём к кабине.</summary>
    Lobby = 2,

    /// <summary>
    /// Лестница между ярусами (пол наклонён вдоль Z): видимые ступени и гладкий наклонный коллайдер,
    /// чтобы игрок поднимался пешком без ступенек-телепортов.
    /// </summary>
    Stairs = 3,
}

/// <summary>Стороны секции района, стены которых не строятся (проём/примыкание к другой геометрии).</summary>
[Flags]
public enum MegaHubSectionSides
{
    /// <summary>Все стены строятся.</summary>
    None = 0,

    /// <summary>Не строить северную стену.</summary>
    North = 1,

    /// <summary>Не строить южную стену.</summary>
    South = 2,

    /// <summary>Не строить западную стену (например, проём к кабине лифта).</summary>
    West = 4,

    /// <summary>Не строить восточную стену.</summary>
    East = 8,
}

/// <summary>Тип связи между секциями процедурного района.</summary>
public enum MegaHubDistrictLinkKind
{
    /// <summary>Проём на всю ширину стены: общий коридор без рамы и створок.</summary>
    Opening = 0,

    /// <summary>Дверь комнаты района (рама, порог и вывеска на общей стене).</summary>
    RoomDoor = 1,

    /// <summary>Проём из legacy-комнаты хаба в район (двери нет — только рама и порог).</summary>
    Gate = 2,

    /// <summary>Подошва пандуса: открытая кромка на нижнем ярусе.</summary>
    RampFoot = 3,

    /// <summary>Верх пандуса: открытая кромка на верхнем ярусе.</summary>
    RampTop = 4,

    /// <summary>Подошва лестницы: открытая кромка на нижнем ярусе пролёта.</summary>
    StairFoot = 5,

    /// <summary>Верх лестницы: открытая кромка на верхнем ярусе пролёта.</summary>
    StairTop = 6,

    /// <summary>
    /// Кабина лифта между одноимёнными площадками разных ярусов: вертикальная связь в шахте без
    /// наклонного пола (в плане площадки совпадают, различается только высота пола).
    /// </summary>
    Lift = 7,
}

/// <summary>Проём в стене секции района (координаты вдоль стены, метры).</summary>
/// <param name="Side">Сторона секции, в стене которой сделан проём.</param>
/// <param name="Min">Начало проёма вдоль стены (X для N/S, Z для W/E).</param>
/// <param name="Max">Конец проёма вдоль стены (X для N/S, Z для W/E).</param>
/// <param name="Bottom">Низ проёма от пола секции, метры.</param>
/// <param name="Top">Верх проёма от пола секции, метры.</param>
public readonly record struct MegaHubWallOpening(
    MegaHubPocketSide Side,
    float Min,
    float Max,
    float Bottom,
    float Top);

/// <summary>
/// Коридор, галерея или пандус процедурного района вокруг хаба.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Rect"/> — габарит на полу (X — восток, Z — юг) в координатах яруса; пол яруса задан
/// <see cref="FloorY"/>. Секции разных ярусов могут занимать одну и ту же площадь, но в этом районе
/// ярусы разнесены по полу: наложение прямоугольников запрещено и проверяется тестами.
/// </para>
/// <para>
/// <see cref="Title"/> — заголовок зоны для HUD; <see cref="ZoneId"/> — стабильный идентификатор зоны
/// (<c>mega:route:&lt;SectionId&gt;</c>) для события смены комнаты.
/// </para>
/// </remarks>
public sealed record MegaHubSectionSpec
{
    /// <summary>Порядковый номер секции в плане района.</summary>
    public int Index { get; init; }

    /// <summary>Стабильный ASCII-идентификатор секции (например, <c>ring_west</c>).</summary>
    public string SectionId { get; init; } = string.Empty;

    /// <summary>Тип секции (коридор или пандус).</summary>
    public MegaHubSectionKind Kind { get; init; }

    /// <summary>Габарит секции на полу, метры.</summary>
    public MegaHubPocketRect Rect { get; init; }

    /// <summary>Ярус района: 0 — нижний, 1 — верхний, 2 — третья палуба.</summary>
    public int Level { get; init; }

    /// <summary>Мировая высота пола в начале секции, метры.</summary>
    public float FloorY { get; init; }

    /// <summary>Мировая высота пола в конце пандуса/лестницы (для коридора равно <see cref="FloorY"/>).</summary>
    public float EndFloorY { get; init; }

    /// <summary>Высота потолка над полом секции, метры.</summary>
    public float Height { get; init; }

    /// <summary>Заголовок зоны для HUD.</summary>
    public string Title { get; init; } = string.Empty;

    /// <summary>Код палубы мега-плана, к которой относится секция.</summary>
    public string DeckCode { get; init; } = string.Empty;

    /// <summary>Оценка геометрии секции (условные единицы, LowSpec-бюджет).</summary>
    public int MeshUnits { get; init; }

    /// <summary>Стороны секции, стены которых не строятся (проём/примыкание к другой геометрии).</summary>
    public MegaHubSectionSides SkipWalls { get; init; } = MegaHubSectionSides.None;

    /// <summary>Стабильный идентификатор зоны для <c>RoomChanged</c>.</summary>
    public string ZoneId => "mega:route:" + SectionId;

    /// <summary>Истина для пандуса между ярусами.</summary>
    public bool IsRamp => Kind == MegaHubSectionKind.Ramp;

/// <summary>Истина для лифтового холла (площадка у шахты).</summary>
    public bool IsLobby => Kind == MegaHubSectionKind.Lobby;

    /// <summary>Истина для лестницы между ярусами.</summary>
    public bool IsStairs => Kind == MegaHubSectionKind.Stairs;

    /// <summary>Истина для наклонной связи между ярусами (пандус или лестница).</summary>
    public bool IsInclined => Kind is MegaHubSectionKind.Ramp or MegaHubSectionKind.Stairs;
}

/// <summary>
/// Процедурная комната района, пристроенная к коридору мега-хаба.
/// </summary>
/// <remarks>
/// <see cref="Rect"/> начинается на плоскости общей стены коридора, поэтому геометрия комнаты не
/// пересекается с коридором: стена принадлежит секции, а комната получает раму проёма и вывеску.
/// <see cref="RoomAnchorValue"/>/<see cref="ChunkAnchorValue"/> взяты из
/// <see cref="MegaStationSeamlessBinding"/> — комната продолжает иерархию якорей станции в едином мире.
/// </remarks>
public sealed record MegaHubDistrictRoom
{
    /// <summary>Порядковый номер комнаты района.</summary>
    public int Index { get; init; }

    /// <summary>Стабильный ASCII-идентификатор слота (например, <c>west_2</c>).</summary>
    public string SiteId { get; init; } = string.Empty;

    /// <summary>Ярус района (0 — нижний, 1 — верхний).</summary>
    public int Level { get; init; }

    /// <summary>Мировая высота пола комнаты, метры.</summary>
    public float FloorY { get; init; }

    /// <summary>Высота комнаты, метры.</summary>
    public float Height { get; init; }

    /// <summary>Габарит комнаты на полу, метры.</summary>
    public MegaHubPocketRect Rect { get; init; }

    /// <summary>Сторона комнаты, которой она примыкает к коридору (там же дверь).</summary>
    public MegaHubPocketSide DoorSide { get; init; }

    /// <summary>Идентификатор секции, к которой ведёт дверь.</summary>
    public string CorridorId { get; init; } = string.Empty;

    /// <summary>Центр дверного проёма вдоль общей стены, метры (X или Z — см. remarks типа).</summary>
    public float DoorCenter { get; init; }

    /// <summary>Ширина дверного проёма, метры.</summary>
    public float DoorWidth { get; init; }

    /// <summary>Высота дверного проёма от пола, метры.</summary>
    public float DoorHeight { get; init; }

    /// <summary>Идентификатор комнаты мега-плана.</summary>
    public int MegaRoomId { get; init; }

    /// <summary>Тип комнаты мега-плана.</summary>
    public MegaRoomKind Kind { get; init; }

    /// <summary>Код комнаты (например, <c>B-04</c>).</summary>
    public string Code { get; init; } = string.Empty;

    /// <summary>Процедурное название комнаты.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Текст вывески комнаты.</summary>
    public string SignText { get; init; } = string.Empty;

    /// <summary>Код палубы мега-плана (A, B, C, …).</summary>
    public string DeckCode { get; init; } = string.Empty;

    /// <summary>Индекс палубы мега-плана.</summary>
    public int DeckIndex { get; init; }

    /// <summary>Служба комнаты (ASCII-имя) или пустая строка.</summary>
    public string ServiceLabel { get; init; } = string.Empty;

    /// <summary>Статус привязки комнаты в <see cref="MegaStationHubPlan"/>.</summary>
    public MegaHubMappingStatus MappingStatus { get; init; }

    /// <summary>Истина для тайной комнаты (скрытая комната мега-плана).</summary>
    public bool IsSecret { get; init; }

    /// <summary>Значение якоря комнаты из <see cref="MegaStationSeamlessBinding"/>.</summary>
    public ulong RoomAnchorValue { get; init; }

    /// <summary>Значение якоря чанка стриминга, содержащего комнату.</summary>
    public ulong ChunkAnchorValue { get; init; }

    /// <summary>Индекс чанка стриминга или -1.</summary>
    public int ChunkIndex { get; init; }

    /// <summary>Стабильный ключ якоря комнаты (сеть/отладка).</summary>
    public string AnchorStableKey { get; init; } = string.Empty;

    /// <summary>Цвет освещения комнаты из мега-плана.</summary>
    public MegaHubRgb LightColor { get; init; } = MegaHubRgb.Amber;

    /// <summary>Освещённость комнаты 0..100 из мега-плана.</summary>
    public int LightLevelPercent { get; init; }

    /// <summary>Оценка геометрии комнаты (условные единицы, LowSpec-бюджет).</summary>
    public int MeshUnits { get; init; }

    /// <summary>Детерминированная соль для мелкого декора.</summary>
    public int SeedSalt { get; init; }

    /// <summary>Мировая X центра дверного проёма.</summary>
    public float DoorX => DoorSide switch
    {
        MegaHubPocketSide.West => Rect.MinX,
        MegaHubPocketSide.East => Rect.MaxX,
        _ => DoorCenter,
    };

    /// <summary>Мировая Z центра дверного проёма.</summary>
    public float DoorZ => DoorSide switch
    {
        MegaHubPocketSide.North => Rect.MinZ,
        MegaHubPocketSide.South => Rect.MaxZ,
        _ => DoorCenter,
    };

    /// <summary>Заголовок зоны комнаты для HUD.</summary>
    public string ZoneTitle => $"{Code} · {Name}";

    /// <summary>Стабильный идентификатор зоны комнаты для <c>RoomChanged</c>.</summary>
    public string ZoneId => "mega:" + Code;
}

/// <summary>Проходимая связь между секциями района (или между районом и legacy-комнатой хаба).</summary>
/// <param name="Index">Порядковый номер связи.</param>
/// <param name="FromId">Идентификатор секции-источника либо <c>legacy:&lt;зона&gt;</c>.</param>
/// <param name="ToId">Идентификатор секции-цели либо <c>legacy:&lt;зона&gt;</c>.</param>
/// <param name="Kind">Тип связи.</param>
/// <param name="FromSide">Сторона источника, через которую проходит связь.</param>
/// <param name="ToSide">Сторона цели, через которую проходит связь.</param>
/// <param name="CenterX">Мировая X центра проёма.</param>
/// <param name="CenterZ">Мировая Z центра проёма.</param>
/// <param name="Width">Ширина проёма, метры.</param>
/// <param name="Height">Высота проёма, метры.</param>
/// <param name="FloorY">Мировая высота пола в проёме, метры.</param>
public sealed record MegaHubDistrictLink(
    int Index,
    string FromId,
    string ToId,
    MegaHubDistrictLinkKind Kind,
    MegaHubPocketSide FromSide,
    MegaHubPocketSide ToSide,
    float CenterX,
    float CenterZ,
    float Width,
    float Height,
    float FloorY);

/// <summary>Строка справочника процедурного района (терминал у входа в район).</summary>
/// <param name="Index">Порядковый номер комнаты.</param>
/// <param name="SiteId">Стабильный идентификатор слота.</param>
/// <param name="Code">Код комнаты.</param>
/// <param name="Name">Название комнаты.</param>
/// <param name="DeckCode">Код палубы.</param>
/// <param name="Level">Ярус района.</param>
/// <param name="Status">Статус привязки к хабу.</param>
/// <param name="AnchorStableKey">Стабильный ключ якоря.</param>
public sealed record MegaHubDistrictDirectoryEntry(
    int Index,
    string SiteId,
    string Code,
    string Name,
    string DeckCode,
    int Level,
    MegaHubMappingStatus Status,
    string AnchorStableKey);

/// <summary>Навигационная вывеска процедурного района (перекрёсток, пандус, дверь комнаты).</summary>
/// <param name="Index">Порядковый номер.</param>
/// <param name="SignId">Стабильный ASCII-идентификатор вывески.</param>
/// <param name="SectionId">Секция или комната, к которой относится вывеска.</param>
/// <param name="Level">Ярус района.</param>
/// <param name="X">Мировая X центра вывески.</param>
/// <param name="Y">Мировая высота центра вывески.</param>
/// <param name="Z">Мировая Z центра вывески.</param>
/// <param name="YawDegrees">Поворот вывески вокруг Y (лицо смотрит в локальную +Z).</param>
/// <param name="Text">Текст вывески.</param>
public sealed record MegaHubWayfindingSign(
    int Index,
    string SignId,
    string SectionId,
    int Level,
    float X,
    float Y,
    float Z,
    float YawDegrees,
    string Text);

/// <summary>Готовый детерминированный план процедурного района вокруг хаба.</summary>
public sealed class MegaHubDistrictPlan
{
    /// <summary>Коридоры, галереи и пандусы района.</summary>
    public IReadOnlyList<MegaHubSectionSpec> Sections { get; init; } = Array.Empty<MegaHubSectionSpec>();

    /// <summary>Процедурные комнаты района.</summary>
    public IReadOnlyList<MegaHubDistrictRoom> Rooms { get; init; } = Array.Empty<MegaHubDistrictRoom>();

    /// <summary>Связи между секциями, комнатами и legacy-зонами хаба.</summary>
    public IReadOnlyList<MegaHubDistrictLink> Links { get; init; } = Array.Empty<MegaHubDistrictLink>();

    /// <summary>Строки справочника района.</summary>
    public IReadOnlyList<MegaHubDistrictDirectoryEntry> Directory { get; init; } = Array.Empty<MegaHubDistrictDirectoryEntry>();

    /// <summary>Навигационные вывески района.</summary>
    public IReadOnlyList<MegaHubWayfindingSign> Signs { get; init; } = Array.Empty<MegaHubWayfindingSign>();

    /// <summary>Габарит всего района на полу, метры.</summary>
    public MegaHubPocketRect Bounds { get; init; }

    /// <summary>Число ярусов района (1–3).</summary>
    public int LevelCount { get; init; } = 1;

    /// <summary>Истина, если район собран в LowSpec-профиле (влияет на бюджеты геометрии).</summary>
    public bool IsLowSpec { get; init; } = true;

    /// <summary>Высота верхнего яруса над нижним, метры.</summary>
    public float LevelHeightMeters { get; init; }

    /// <summary>Число комнат района.</summary>
    public int RoomCount => Rooms.Count;

    /// <summary>Число коридоров (без пандусов и лестниц).</summary>
    public int CorridorCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Sections.Count; i++)
            {
                if (!Sections[i].IsInclined)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Число пандусов между ярусами.</summary>
    public int RampCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Sections.Count; i++)
            {
                if (Sections[i].IsRamp)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Число лестниц между ярусами.</summary>
    public int StairCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Sections.Count; i++)
            {
                if (Sections[i].IsStairs)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Число кабин лифта между ярусами.</summary>
    public int LiftCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Links.Count; i++)
            {
                if (Links[i].Kind == MegaHubDistrictLinkKind.Lift)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Число дверей: двери комнат и проёмы из legacy-комнат.</summary>
    public int DoorCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Links.Count; i++)
            {
                if (Links[i].Kind is MegaHubDistrictLinkKind.RoomDoor or MegaHubDistrictLinkKind.Gate)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Число открытых проходов между секциями (без рам и створок).</summary>
    public int OpeningCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Links.Count; i++)
            {
                if (Links[i].Kind == MegaHubDistrictLinkKind.Opening)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Число тайных комнат района.</summary>
    public int SecretRoomCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < Rooms.Count; i++)
            {
                if (Rooms[i].IsSecret)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Индексы чанков стриминга, покрытых комнатами района (по возрастанию).</summary>
    public IReadOnlyList<int> StreamingChunkIndices
    {
        get
        {
            var seen = new List<int>(Rooms.Count);
            for (int i = 0; i < Rooms.Count; i++)
            {
                int chunk = Rooms[i].ChunkIndex;
                if (chunk >= 0 && !seen.Contains(chunk))
                {
                    seen.Add(chunk);
                }
            }

            seen.Sort();
            return seen;
        }
    }

    /// <summary>Суммарная оценка геометрии района.</summary>
    public int TotalMeshUnits
    {
        get
        {
            int total = 0;
            for (int i = 0; i < Sections.Count; i++)
            {
                total += Sections[i].MeshUnits;
            }

            for (int i = 0; i < Rooms.Count; i++)
            {
                total += Rooms[i].MeshUnits;
            }

            return total;
        }
    }

    /// <summary>Истина, если каждая комната и палуба уложились в бюджет геометрии своего профиля.</summary>
    public bool IsWithinLowSpecBudget
    {
        get
        {
            int roomLimit = IsLowSpec
                ? MegaHubDistrictBuilder.LowSpecMaxMeshUnitsPerRoom
                : MegaHubDistrictBuilder.HighDetailMaxMeshUnitsPerRoom;
            int deckLimit = IsLowSpec
                ? MegaHubDistrictBuilder.LowSpecMaxDistrictMeshUnits
                : MegaHubDistrictBuilder.HighDetailMaxDistrictMeshUnits;
            for (int i = 0; i < Rooms.Count; i++)
            {
                if (Rooms[i].MeshUnits > roomLimit)
                {
                    return false;
                }
            }

            for (int i = 0; i < Sections.Count; i++)
            {
                if (Sections[i].MeshUnits > MegaHubDistrictBuilder.LowSpecMaxSectionMeshUnits)
                {
                    return false;
                }
            }

            // Бюджет считается на палубу, а не на весь район: третья палуба не «съедает» запас
            // нижних ярусов, а каждая палуба остаётся в том же лимите своего профиля.
            for (int level = 0; level < LevelCount; level++)
            {
                if (LevelMeshUnits(level) > deckLimit)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>Суммарная оценка геометрии одной палубы района (секции и комнаты этого яруса).</summary>
    /// <param name="level">Ярус района (0 — нижний).</param>
    /// <returns>Условные единицы LowSpec-бюджета.</returns>
    public int LevelMeshUnits(int level)
    {
        int total = 0;
        for (int i = 0; i < Sections.Count; i++)
        {
            if (Sections[i].Level == level)
            {
                total += Sections[i].MeshUnits;
            }
        }

        for (int i = 0; i < Rooms.Count; i++)
        {
            if (Rooms[i].Level == level)
            {
                total += Rooms[i].MeshUnits;
            }
        }

        return total;
    }

    /// <summary>Все секции указанного яруса.</summary>
    /// <param name="level">Ярус района.</param>
    public List<MegaHubSectionSpec> SectionsAtLevel(int level)
    {
        var result = new List<MegaHubSectionSpec>(8);
        for (int i = 0; i < Sections.Count; i++)
        {
            if (Sections[i].Level == level)
            {
                result.Add(Sections[i]);
            }
        }

        return result;
    }

    /// <summary>Все комнаты указанного яруса.</summary>
    /// <param name="level">Ярус района.</param>
    public List<MegaHubDistrictRoom> RoomsAtLevel(int level)
    {
        var result = new List<MegaHubDistrictRoom>(8);
        for (int i = 0; i < Rooms.Count; i++)
        {
            if (Rooms[i].Level == level)
            {
                result.Add(Rooms[i]);
            }
        }

        return result;
    }

    /// <summary>Находит секцию по идентификатору.</summary>
    /// <param name="sectionId">Идентификатор секции.</param>
    /// <returns>Секция или <see langword="null"/>.</returns>
    public MegaHubSectionSpec? FindSection(string? sectionId)
    {
        if (string.IsNullOrEmpty(sectionId))
        {
            return null;
        }

        for (int i = 0; i < Sections.Count; i++)
        {
            if (string.Equals(Sections[i].SectionId, sectionId, StringComparison.Ordinal))
            {
                return Sections[i];
            }
        }

        return null;
    }

    /// <summary>Находит комнату по коду мега-плана.</summary>
    /// <param name="code">Код комнаты (например, <c>B-04</c>).</param>
    /// <returns>Комната или <see langword="null"/>.</returns>
    public MegaHubDistrictRoom? FindRoomByCode(string? code)
    {
        if (string.IsNullOrEmpty(code))
        {
            return null;
        }

        for (int i = 0; i < Rooms.Count; i++)
        {
            if (string.Equals(Rooms[i].Code, code, StringComparison.Ordinal))
            {
                return Rooms[i];
            }
        }

        return null;
    }

    /// <summary>Находит комнату или секцию района по точке на заданном ярусе.</summary>
    /// <param name="x">Координата X, метры.</param>
    /// <param name="z">Координата Z, метры.</param>
    /// <param name="level">Ярус района (0 — нижний, 1 — верхний).</param>
    /// <returns>Идентификатор зоны или пустая строка.</returns>
    public string FindZoneId(float x, float z, int level)
    {
        for (int i = 0; i < Rooms.Count; i++)
        {
            MegaHubDistrictRoom room = Rooms[i];
            if (room.Level == level && room.Rect.Contains(x, z))
            {
                return room.ZoneId;
            }
        }

        for (int i = 0; i < Sections.Count; i++)
        {
            MegaHubSectionSpec section = Sections[i];
            if (section.Level == level && section.Rect.Contains(x, z))
            {
                return section.ZoneId;
            }
        }

        return string.Empty;
    }

    /// <summary>
    /// Проёмы в стене секции (для построения геометрии) в порядке добавления: проходы между
    /// секциями, кромки пандуса, двери комнат и ворота из legacy-комнат. Проём на всю ширину стены
    /// на всю высоту даёт пустую стену, поэтому отдельный список «открытых сторон» не нужен.
    /// </summary>
    /// <param name="sectionId">Идентификатор секции.</param>
    /// <returns>Список проёмов; пустой, если проёмов нет.</returns>
    public IReadOnlyList<MegaHubWallOpening> WallOpenings(string sectionId)
    {
        var result = new List<MegaHubWallOpening>(4);
        for (int i = 0; i < Links.Count; i++)
        {
            MegaHubDistrictLink link = Links[i];
            if (link.Kind == MegaHubDistrictLinkKind.Lift)
            {
                // Кабина лифта — вертикальная связь через шахту: в стенах площадок проёма нет,
                // створки и проём кабины строит отдельная геометрия шахты.
                continue;
            }

            if (string.Equals(link.FromId, sectionId, StringComparison.Ordinal))
            {
                result.Add(BuildOpening(link.FromSide, link));
            }
            else if (string.Equals(link.ToId, sectionId, StringComparison.Ordinal))
            {
                result.Add(BuildOpening(link.ToSide, link));
            }
        }

        return result;
    }

    /// <summary>
    /// Проверяет, что сторона секции района — это общая стена legacy-комнаты хаба (ворота <see cref="MegaHubDistrictLinkKind.Gate"/>).
    /// </summary>
    /// <remarks>
    /// На такой стороне стену уже построила сама legacy-комната: у ворот нет собственной створки, только
    /// проём в её стене. Если район построит здесь ещё одну стену, перемычка и наличник лягут ровно на
    /// стену комнаты (совпадающие грани → z-fighting и «двойная дверь»). Поэтому построитель геометрии
    /// пропускает такие стены, а тесты проверяют, что каждая стена-в-стену помечена планом.
    /// </remarks>
    /// <param name="sectionId">Идентификатор секции района.</param>
    /// <param name="side">Сторона секции.</param>
    /// <returns><see langword="true"/>, если на этой стороне стоит стена legacy-комнаты.</returns>
    public bool IsLegacyGateSide(string? sectionId, MegaHubPocketSide side)
    {
        if (string.IsNullOrEmpty(sectionId))
        {
            return false;
        }

        for (int i = 0; i < Links.Count; i++)
        {
            MegaHubDistrictLink link = Links[i];
            if (link.Kind != MegaHubDistrictLinkKind.Gate)
            {
                continue;
            }

            if (string.Equals(link.FromId, sectionId, StringComparison.Ordinal) && link.FromSide == side)
            {
                return true;
            }

            if (string.Equals(link.ToId, sectionId, StringComparison.Ordinal) && link.ToSide == side)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Проверяет связность района: все комнаты и секции достижимы из указанного узла.
    /// </summary>
    /// <param name="rootId">Стартовый узел (например, <c>legacy:mission_office</c>).</param>
    /// <returns>Истина, если достижимы все комнаты и секции района.</returns>
    public bool IsConnectedFrom(string rootId)
    {
        if (string.IsNullOrEmpty(rootId))
        {
            return false;
        }

        var adjacency = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        AddNode(adjacency, rootId);
        for (int i = 0; i < Sections.Count; i++)
        {
            AddNode(adjacency, Sections[i].SectionId);
        }

        for (int i = 0; i < Rooms.Count; i++)
        {
            AddNode(adjacency, Rooms[i].SiteId);
        }

        for (int i = 0; i < Links.Count; i++)
        {
            MegaHubDistrictLink link = Links[i];
            if (!adjacency.TryGetValue(link.FromId, out List<string>? from) || !adjacency.TryGetValue(link.ToId, out List<string>? to))
            {
                continue;
            }

            if (!from.Contains(link.ToId))
            {
                from.Add(link.ToId);
            }

            if (!to.Contains(link.FromId))
            {
                to.Add(link.FromId);
            }
        }

        var visited = new HashSet<string>(StringComparer.Ordinal) { rootId };
        var queue = new Queue<string>();
        queue.Enqueue(rootId);
        while (queue.Count > 0)
        {
            string node = queue.Dequeue();
            if (!adjacency.TryGetValue(node, out List<string>? neighbours))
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

        for (int i = 0; i < Sections.Count; i++)
        {
            if (!visited.Contains(Sections[i].SectionId))
            {
                return false;
            }
        }

        for (int i = 0; i < Rooms.Count; i++)
        {
            if (!visited.Contains(Rooms[i].SiteId))
            {
                return false;
            }
        }

        return true;
    }

    private static void AddNode(Dictionary<string, List<string>> adjacency, string id)
    {
        if (!adjacency.ContainsKey(id))
        {
            adjacency[id] = new List<string>(4);
        }
    }

    private static MegaHubWallOpening BuildOpening(MegaHubPocketSide side, MegaHubDistrictLink link)
    {
        float half = link.Width * 0.5f;
        return side switch
        {
            MegaHubPocketSide.North or MegaHubPocketSide.South
                => new MegaHubWallOpening(side, link.CenterX - half, link.CenterX + half, 0.0f, link.Height),
            _ => new MegaHubWallOpening(side, link.CenterZ - half, link.CenterZ + half, 0.0f, link.Height),
        };
    }
}

/// <summary>Настройки построения процедурного района вокруг хаба.</summary>
public sealed record MegaHubDistrictOptions
{
    /// <summary>Истина для урезанного LowSpec-декора и бюджетов.</summary>
    public bool LowSpec { get; init; } = true;

    /// <summary>Истина, если строится второй ярус с пандусом (две палубы в одном районе).</summary>
    public bool EnableUpperDeck { get; init; } = true;

    /// <summary>
/// Истина, если строится лифтовой холл у кольцевого коридора (площадка шахты лифта).
    /// По умолчанию выключено: старые планы района и их тесты остаются без изменений,
    /// а хаб включает холл явно вместе с адаптером лифта.
    /// </summary>
    public bool EnableElevator { get; init; }

    /// <summary>
    /// Истина, если строится третья палуба: шахта лифта на два яруса, лестница на верхнюю галерею
    /// и комнаты третьего яруса. Требует <see cref="EnableUpperDeck"/>; по умолчанию выключено,
    /// чтобы район оставался двухъярусным для старых сцен и тестов.
    /// </summary>
    public bool EnableThirdDeck { get; init; }
}

/// <summary>
/// Детерминированный планировщик процедурного района мега-станции: кольцевые коридоры вокруг
/// legacy-хаба, комнаты второго десятка из мега-плана, пандус на второй ярус, двери, вывески,
/// справочник, якоря бесшовного мира и LowSpec-бюджеты.
/// </summary>
/// <remarks>
/// <para>
/// Район — это «обёртка» вокруг legacy-хаба: кольцо коридоров идёт по свободной площади вне
/// существующих комнат и коридоров (северное кольцо не строится — там окно зала с планетой) и
/// соединяется с залом через канцелярию и кубрик. Комнаты района выбираются из
/// <see cref="MegaStationPlan.Rooms"/>, которых не заняли курируемые отсеки
/// <see cref="MegaHubLayout"/>: нижний ярус берёт комнаты первой палубы плана, верхний — второй.
/// </para>
/// <para>
/// Габариты секций заданы константами-слотами; выбор комнат зависит только от
/// <see cref="MegaStationPlan.StationSeed"/> и списка уже занятых комнат, поэтому один и тот же
/// мега-план всегда даёт один и тот же район. Встроенный генератор случайных чисел, время, GUID и
/// хеш-коды объектов не используются.
/// </para>
/// <para>
/// Один непрерывный мир: район строится в той же сцене вокруг хаба. Пандус соединяет два яруса
/// без загрузки, лифтовых телепортов и шторок; каждый проём — обычная проходимая геометрия.
/// </para>
/// </remarks>
public static class MegaHubDistrictBuilder
{
    /// <summary>Ширина коридора района, метры.</summary>
    public const float CorridorWidthMeters = 2.6f;

    /// <summary>Высота коридора района, метры.</summary>
    public const float CorridorHeightMeters = 3.0f;

    /// <summary>Высота комнаты района, метры.</summary>
    public const float RoomHeightMeters = 3.0f;

    /// <summary>Ширина дверного проёма комнаты района, метры.</summary>
    public const float DoorWidthMeters = 1.2f;

    /// <summary>Высота дверного проёма комнаты района, метры.</summary>
    public const float DoorHeightMeters = 2.3f;

    /// <summary>Высота второго яруса над первым (пол верхней галереи), метры.</summary>
    public const float LevelHeightMeters = 3.6f;

    /// <summary>Мировая высота пола третьей палубы (второй верхний ярус), метры.</summary>
    public const float ThirdDeckFloorY = LevelHeightMeters * 2.0f;

    /// <summary>LowSpec-бюджет геометрии на одну комнату района (условные единицы).</summary>
    public const int LowSpecMaxMeshUnitsPerRoom = 40;

    /// <summary>LowSpec-бюджет геометрии одной секции района (коридор, пандус, лестница), условные единицы.</summary>
    public const int LowSpecMaxSectionMeshUnits = 64;

    /// <summary>Бюджет геометрии на комнату района для профилей выше LowSpec.</summary>
    public const int HighDetailMaxMeshUnitsPerRoom = 64;

    /// <summary>LowSpec-бюджет геометрии всего района (условные единицы).</summary>
    public const int LowSpecMaxDistrictMeshUnits = 640;

    /// <summary>Бюджет геометрии всего района для профилей выше LowSpec.</summary>
    public const int HighDetailMaxDistrictMeshUnits = 980;

    /// <summary>Число слотов комнат на нижнем ярусе.</summary>
    public const int GroundRoomSlotCount = 8;

    /// <summary>Число слотов комнат на верхнем ярусе.</summary>
    public const int UpperRoomSlotCount = 5;

    /// <summary>Число слотов комнат на третьей палубе.</summary>
    public const int ThirdDeckRoomSlotCount = 4;

    /// <summary>Максимальное число комнат района (нижний + верхний ярусы).</summary>
    public const int MaxRoomCount = GroundRoomSlotCount + UpperRoomSlotCount;

    /// <summary>Максимальное число комнат района при включённой третьей палубе.</summary>
    public const int MaxRoomCountWithThirdDeck = MaxRoomCount + ThirdDeckRoomSlotCount;

    /// <summary>Идентификатор секции площадки лифта нижнего яруса.</summary>
    public const string LiftLobbyGroundSectionId = "lift_lobby_0";

    /// <summary>Идентификатор секции площадки лифта верхнего яруса.</summary>
    public const string LiftLobbyUpperSectionId = "lift_lobby_1";

    /// <summary>Идентификатор секции лестницы между верхним ярусом и третьей палубой.</summary>
    public const string StairsSectionId = "stair_up";

    /// <summary>Идентификатор секции площадки лестницы на третьей палубе.</summary>
    public const string UpperLandingSectionId = "upper_landing";

    /// <summary>Идентификатор секции галереи третьей палубы.</summary>
    public const string UpperGallerySectionId = "gallery_upper";

    /// <summary>Габарит шахты лифта (X min, X max, Z min, Z max), метры.</summary>
    /// <remarks>
    /// Шахта стоит восточнее площадок лифта: кабина поднимается в собственном стволе, поэтому пол
    /// верхних площадок не нужно резать отверстием, а створки на каждом ярусе открываются только
    /// когда кабина стоит на месте. Это та же сцена хаба — без телепортов и смены сцен.
    /// </remarks>
    public static MegaHubPocketRect LiftShaftRect { get; } = new(23.4f, 25.8f, 19.2f, 21.8f);

    /// <summary>Габарит площадки лифта на каждом ярусе (X min, X max, Z min, Z max), метры.</summary>
    public static MegaHubPocketRect LiftLobbyRect { get; } = new(20.8f, 23.4f, 19.2f, 21.8f);

    /// <summary>Идентификатор legacy-зоны хаба, через которую район соединяется с залом (западный вход).</summary>
    public const string WestGateLegacyZoneId = "mission_office";

    /// <summary>Идентификатор legacy-зоны хаба, через которую район соединяется с залом (восточный вход).</summary>
    public const string EastGateLegacyZoneId = "crew_quarters";

    /// <summary>Идентификатор секции лифтового холла (включается <see cref="MegaHubDistrictOptions.EnableElevator"/>).</summary>
    public const string ElevatorLobbySectionId = "elevator_lobby";

    /// <summary>Западная кромка лифтового холла (плоскость шахты), метры.</summary>
    public const float ElevatorLobbyMinX = 18.2f;

    /// <summary>Восточная кромка лифтового холла (общая стена с кольцевым коридором), метры.</summary>
    public const float ElevatorLobbyMaxX = 20.8f;

    /// <summary>Северная кромка лифтового холла, метры.</summary>
    public const float ElevatorLobbyMinZ = -7.0f;

    /// <summary>Южная кромка лифтового холла, метры.</summary>
    public const float ElevatorLobbyMaxZ = -3.8f;

    /// <summary>Центр проёма из кольцевого коридора в лифтовой холл по Z, метры.</summary>
    public const float ElevatorLobbyDoorCenterZ = -5.4f;

    /// <summary>Ширина проёма из кольцевого коридора в лифтовой холл, метры.</summary>
    public const float ElevatorLobbyDoorWidthMeters = 2.0f;

    /// <summary>Ширина дверей кабины лифта (проём в стене шахты), метры.</summary>
    public const float ElevatorShaftDoorWidthMeters = 1.6f;

    /// <summary>Высота дверей кабины лифта, метры.</summary>
    public const float ElevatorShaftDoorHeightMeters = 2.3f;

    /// <summary>Габариты legacy-комнат и коридоров хаба на полу (X min, X max, Z min, Z max), метры.</summary>
    /// <remarks>
    /// Зеркало компоновки <c>StationHubView</c>: зал, коридоры, канцелярия, храм, буфет, шлюз и
    /// кубрик. Район не заходит на эти прямоугольники; тесты проверяют это явно.
    /// </remarks>
    public static IReadOnlyList<MegaHubPocketRect> LegacyZoneRects { get; } = new[]
    {
        new MegaHubPocketRect(-6.0f, 6.0f, -7.0f, 5.0f),
        new MegaHubPocketRect(-9.5f, -6.0f, -1.1f, 0.9f),
        new MegaHubPocketRect(-16.0f, -9.5f, -3.4f, 2.8f),
        new MegaHubPocketRect(-5.3f, -3.3f, 5.0f, 8.2f),
        new MegaHubPocketRect(-9.5f, 0.9f, 8.2f, 14.8f),
        new MegaHubPocketRect(3.4f, 5.6f, 5.0f, 8.0f),
        new MegaHubPocketRect(2.4f, 10.4f, 8.0f, 13.8f),
        new MegaHubPocketRect(6.0f, 9.0f, -2.1f, -0.1f),
        new MegaHubPocketRect(9.0f, 15.2f, -3.6f, 2.6f),
        new MegaHubPocketRect(12.0f, 14.0f, 2.6f, 5.6f),
        new MegaHubPocketRect(11.4f, 18.2f, 5.6f, 11.4f),
    };

    // Слоты комнат: стабильная геометрия вокруг кольца. Порядок задаёт индексы и соль декора.
    private static readonly RoomSlot[] GroundSlots =
    {
        new("west_1", MegaHubPocketSide.East, "ring_west", -26.0f, -21.4f, -7.4f, -2.6f),
        new("west_2", MegaHubPocketSide.East, "ring_west", -26.0f, -21.4f, -1.6f, 3.2f),
        new("west_3", MegaHubPocketSide.East, "ring_west", -26.0f, -21.4f, 4.4f, 9.2f),
        new("west_4", MegaHubPocketSide.East, "ring_west", -26.0f, -21.4f, 10.4f, 15.2f),
        new("east_1", MegaHubPocketSide.West, "ring_east", 23.4f, 28.0f, -7.4f, -2.6f),
        new("east_2", MegaHubPocketSide.West, "ring_east", 23.4f, 28.0f, -1.6f, 3.2f),
        new("east_3", MegaHubPocketSide.West, "ring_east", 23.4f, 28.0f, 4.4f, 9.2f),
        new("east_4", MegaHubPocketSide.West, "ring_east", 23.4f, 28.0f, 10.4f, 15.2f),
    };

    private static readonly RoomSlot[] UpperSlots =
    {
        new("gallery_1", MegaHubPocketSide.North, "gallery", -9.4f, -4.8f, 21.8f, 26.4f),
        new("gallery_2", MegaHubPocketSide.North, "gallery", -3.4f, 1.2f, 21.8f, 26.4f),
        new("gallery_3", MegaHubPocketSide.North, "gallery", 2.6f, 7.2f, 21.8f, 26.4f),
        new("gallery_4", MegaHubPocketSide.North, "gallery", 8.4f, 13.0f, 21.8f, 26.4f),
        new("gallery_5", MegaHubPocketSide.North, "gallery", 14.4f, 19.0f, 21.8f, 26.4f),
    };

    // Третья палуба: комнаты южнее верхней галереи, двери — на север, в галерею третьего яруса.
    private static readonly RoomSlot[] ThirdDeckSlots =
    {
        new("sky_1", MegaHubPocketSide.North, UpperGallerySectionId, -8.6f, -3.4f, 29.0f, 32.6f),
        new("sky_2", MegaHubPocketSide.North, UpperGallerySectionId, -2.6f, 2.6f, 29.0f, 32.6f),
        new("sky_3", MegaHubPocketSide.North, UpperGallerySectionId, 3.4f, 8.6f, 29.0f, 32.6f),
        new("sky_4", MegaHubPocketSide.North, UpperGallerySectionId, 9.4f, 14.6f, 29.0f, 32.6f),
    };

    /// <summary>Строит район вокруг хаба по готовому мега-плану, адаптеру, привязке и плану отсеков.</summary>
    /// <param name="plan">Мега-план станции.</param>
    /// <param name="hubPlan">План привязки комнат к зонам хаба.</param>
    /// <param name="binding">Бесшовная привязка якорей того же плана.</param>
    /// <param name="pockets">Уже построенные курируемые отсеки (их комнаты район не занимает).</param>
    /// <param name="options">Настройки; <see langword="null"/> — LowSpec и два яруса.</param>
    /// <returns>Детерминированный план района.</returns>
    /// <exception cref="ArgumentNullException">Любой обязательный аргумент равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="binding"/> построен для другого плана.</exception>
    public static MegaHubDistrictPlan Build(
        MegaStationPlan plan,
        MegaStationHubPlan hubPlan,
        MegaStationSeamlessBinding binding,
        MegaHubLayout pockets,
        MegaHubDistrictOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(hubPlan);
        ArgumentNullException.ThrowIfNull(binding);
        ArgumentNullException.ThrowIfNull(pockets);
        if (!ReferenceEquals(binding.Plan, plan))
        {
            throw new ArgumentException("Бесшовная привязка построена для другого мега-плана.", nameof(binding));
        }

        options ??= new MegaHubDistrictOptions();
        var used = new HashSet<int>();
        for (int i = 0; i < pockets.Pockets.Count; i++)
        {
            used.Add(pockets.Pockets[i].MegaRoomId);
        }

        int groundDeck = ResolveDeckIndex(plan, 0);
        int upperDeck = options.EnableUpperDeck ? ResolveDeckIndex(plan, 1) : -1;
        bool thirdDeckEnabled = options.EnableThirdDeck && options.EnableUpperDeck && plan.Decks.Count >= 3;
        int thirdDeck = thirdDeckEnabled ? ResolveDeckIndex(plan, 2) : -1;
        List<int> groundRooms = SelectRooms(plan, groundDeck, GroundSlots.Length, used, plan.StationSeed, 0x47524F554E44UL);
        for (int i = 0; i < groundRooms.Count; i++)
        {
            used.Add(groundRooms[i]);
        }

        List<int> upperRooms = upperDeck >= 0
            ? SelectRooms(plan, upperDeck, UpperSlots.Length, used, plan.StationSeed, 0x55505045525550UL)
            : new List<int>();
        for (int i = 0; i < upperRooms.Count; i++)
        {
            used.Add(upperRooms[i]);
        }

        List<int> thirdRooms = thirdDeck >= 0
            ? SelectRooms(plan, thirdDeck, ThirdDeckSlots.Length, used, plan.StationSeed, 0x5448495244UL)
            : new List<int>();

        var sections = new List<MegaHubSectionSpec>(16);
        BuildSections(plan, options, thirdDeck, upperDeck, sections);
        MegaHubSectionSpec? gallery = sections.Find(section => section.SectionId == "gallery");
        if (gallery is null)
        {
            // Район без верхнего яруса: третьей палубы быть не может, секции уже построены.
            thirdRooms.Clear();
        }

        var rooms = new List<MegaHubDistrictRoom>(groundRooms.Count + upperRooms.Count);
        var links = new List<MegaHubDistrictLink>(sections.Count * 2 + rooms.Count);
        int maxRoomUnits = options.LowSpec ? LowSpecMaxMeshUnitsPerRoom : HighDetailMaxMeshUnitsPerRoom;

        for (int i = 0; i < groundRooms.Count && i < GroundSlots.Length; i++)
        {
            AddRoom(plan, hubPlan, binding, GroundSlots[i], groundRooms[i], 0, 0.0f, i, options.LowSpec, maxRoomUnits, rooms);
        }

        if (upperRooms.Count > 0)
        {
            for (int i = 0; i < upperRooms.Count && i < UpperSlots.Length; i++)
            {
                AddRoom(plan, hubPlan, binding, UpperSlots[i], upperRooms[i], 1, LevelHeightMeters, rooms.Count, options.LowSpec, maxRoomUnits, rooms);
            }
        }

        if (thirdRooms.Count > 0)
        {
            for (int i = 0; i < thirdRooms.Count && i < ThirdDeckSlots.Length; i++)
            {
                AddRoom(plan, hubPlan, binding, ThirdDeckSlots[i], thirdRooms[i], 2, ThirdDeckFloorY, rooms.Count, options.LowSpec, maxRoomUnits, rooms);
            }
        }

        AddSectionLinks(options, sections, gallery, links);
        for (int i = 0; i < rooms.Count; i++)
        {
            MegaHubDistrictRoom room = rooms[i];
            links.Add(new MegaHubDistrictLink(
                links.Count,
                room.CorridorId,
                room.SiteId,
                MegaHubDistrictLinkKind.RoomDoor,
                CorridorSideFor(room),
                room.DoorSide,
                room.DoorX,
                room.DoorZ,
                room.DoorWidth,
                room.DoorHeight,
                room.FloorY));
        }

        var directory = new List<MegaHubDistrictDirectoryEntry>(rooms.Count);
        for (int i = 0; i < rooms.Count; i++)
        {
            MegaHubDistrictRoom room = rooms[i];
            directory.Add(new MegaHubDistrictDirectoryEntry(
                room.Index,
                room.SiteId,
                room.Code,
                room.Name,
                room.DeckCode,
                room.Level,
                room.MappingStatus,
                room.AnchorStableKey));
        }

        return new MegaHubDistrictPlan
        {
            Sections = sections,
            Rooms = rooms,
            Links = links,
            Directory = directory,
            Signs = BuildSigns(sections, rooms),
            Bounds = ComputeBounds(sections, rooms),
            LevelCount = ResolveLevelCount(sections, rooms),
            IsLowSpec = options.LowSpec,
            LevelHeightMeters = options.EnableUpperDeck ? LevelHeightMeters : 0.0f,
        };
    }

    /// <summary>Строит район, самостоятельно вычисляя отсеки, адаптер хаба и бесшовную привязку.</summary>
    /// <param name="plan">Мега-план станции.</param>
    /// <param name="options">Настройки; <see langword="null"/> — LowSpec и два яруса.</param>
    /// <returns>Детерминированный план района.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    public static MegaHubDistrictPlan Build(MegaStationPlan plan, MegaHubDistrictOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(plan);
        MegaStationHubPlan hubPlan = MegaStationHubAdapter.Build(plan);
        MegaStationSeamlessBinding binding = MegaStationSeamlessBinding.Create(plan);
        MegaHubLayout pockets = MegaHubLayoutBuilder.Build(plan, hubPlan, binding);
        return Build(plan, hubPlan, binding, pockets, options);
    }

    /// <summary>Сторона коридора, в стене которой находится дверь комнаты.</summary>
    /// <param name="room">Комната района.</param>
    /// <returns>Сторона коридора.</returns>
    public static MegaHubPocketSide CorridorSideFor(MegaHubDistrictRoom room)
    {
        ArgumentNullException.ThrowIfNull(room);
        return Opposite(room.DoorSide);
    }

    /// <summary>Противоположная сторона прямоугольника.</summary>
    /// <param name="side">Исходная сторона.</param>
    /// <returns>Противоположная сторона.</returns>
    public static MegaHubPocketSide Opposite(MegaHubPocketSide side) => side switch
    {
        MegaHubPocketSide.North => MegaHubPocketSide.South,
        MegaHubPocketSide.South => MegaHubPocketSide.North,
        MegaHubPocketSide.West => MegaHubPocketSide.East,
        _ => MegaHubPocketSide.West,
    };

    private static void BuildSections(
        MegaStationPlan plan,
        MegaHubDistrictOptions options,
        int thirdDeck,
        int upperDeck,
        List<MegaHubSectionSpec> sections)
    {
        string groundDeckCode = DeckCode(plan, ResolveDeckIndex(plan, 0));
        string upperDeckCode = upperDeck >= 0 ? DeckCode(plan, upperDeck) : groundDeckCode;
        string thirdDeckCode = thirdDeck >= 0 ? DeckCode(plan, thirdDeck) : upperDeckCode;
        float height = CorridorHeightMeters;

        sections.Add(new MegaHubSectionSpec
        {
            Index = sections.Count,
            SectionId = "ring_west",
            Kind = MegaHubSectionKind.Corridor,
            Rect = new MegaHubPocketRect(-21.4f, -18.8f, -8.8f, 16.6f),
            Level = 0,
            FloorY = 0.0f,
            EndFloorY = 0.0f,
            Height = height,
            Title = "КОЛЬЦЕВОЙ ПЕРЕХОД · ЗАПАД",
            DeckCode = groundDeckCode,
            MeshUnits = CorridorMeshUnits(25.4f),
        });
        sections.Add(new MegaHubSectionSpec
        {
            Index = sections.Count,
            SectionId = "ring_south",
            Kind = MegaHubSectionKind.Corridor,
            Rect = new MegaHubPocketRect(-21.4f, 23.4f, 16.6f, 19.2f),
            Level = 0,
            FloorY = 0.0f,
            EndFloorY = 0.0f,
            Height = height,
            Title = "КОЛЬЦЕВОЙ ПЕРЕХОД · ЮГ",
            DeckCode = groundDeckCode,
            MeshUnits = CorridorMeshUnits(44.8f),
        });
        sections.Add(new MegaHubSectionSpec
        {
            Index = sections.Count,
            SectionId = "ring_east",
            Kind = MegaHubSectionKind.Corridor,
            Rect = new MegaHubPocketRect(20.8f, 23.4f, -8.8f, 16.6f),
            Level = 0,
            FloorY = 0.0f,
            EndFloorY = 0.0f,
            Height = height,
            Title = "КОЛЬЦЕВОЙ ПЕРЕХОД · ВОСТОК",
            DeckCode = groundDeckCode,
            MeshUnits = CorridorMeshUnits(25.4f),
        });
        sections.Add(new MegaHubSectionSpec
        {
            Index = sections.Count,
            SectionId = "gate_west",
            Kind = MegaHubSectionKind.Corridor,
            Rect = new MegaHubPocketRect(-18.8f, -16.0f, -3.3f, -2.1f),
            Level = 0,
            FloorY = 0.0f,
            EndFloorY = 0.0f,
            Height = height,
            Title = "ПЕРЕХОД · КАНЦЕЛЯРИЯ",
            DeckCode = groundDeckCode,
            MeshUnits = CorridorMeshUnits(2.8f),
        });
        sections.Add(new MegaHubSectionSpec
        {
            Index = sections.Count,
            SectionId = "gate_east",
            Kind = MegaHubSectionKind.Corridor,
            Rect = new MegaHubPocketRect(18.2f, 20.8f, 8.3f, 9.5f),
            Level = 0,
            FloorY = 0.0f,
            EndFloorY = 0.0f,
            Height = height,
            Title = "ПЕРЕХОД · КУБРИК",
            DeckCode = groundDeckCode,
            MeshUnits = CorridorMeshUnits(2.8f),
        });

        if (options.EnableElevator)
        {
            // Лифтовой холл у восточного кольца: площадка шахты на всех палубах.
            // Западная стена не строится — там проём к кабине лифта (его делает адаптер хаба).
            sections.Add(new MegaHubSectionSpec
            {
                Index = sections.Count,
                SectionId = ElevatorLobbySectionId,
                Kind = MegaHubSectionKind.Lobby,
                Rect = new MegaHubPocketRect(
                    ElevatorLobbyMinX,
                    ElevatorLobbyMaxX,
                    ElevatorLobbyMinZ,
                    ElevatorLobbyMaxZ),
                Level = 0,
                FloorY = 0.0f,
                EndFloorY = 0.0f,
                Height = height,
                Title = "ЛИФТОВОЙ ХОЛЛ",
                DeckCode = groundDeckCode,
                MeshUnits = CorridorMeshUnits(2.6f),
                SkipWalls = MegaHubSectionSides.West,
            });
        }

        if (!options.EnableUpperDeck)
        {
            return;
        }

        sections.Add(new MegaHubSectionSpec
        {
            Index = sections.Count,
            SectionId = "ramp_landing",
            Kind = MegaHubSectionKind.Corridor,
            Rect = new MegaHubPocketRect(-21.4f, -18.8f, 19.2f, 21.8f),
            Level = 0,
            FloorY = 0.0f,
            EndFloorY = 0.0f,
            Height = height,
            Title = "ПЛОЩАДКА ПАНДУСА",
            DeckCode = groundDeckCode,
            MeshUnits = CorridorMeshUnits(2.6f),
        });
        sections.Add(new MegaHubSectionSpec
        {
            Index = sections.Count,
            SectionId = "ramp_up",
            Kind = MegaHubSectionKind.Ramp,
            Rect = new MegaHubPocketRect(-18.8f, -11.0f, 19.2f, 21.8f),
            Level = 0,
            FloorY = 0.0f,
            EndFloorY = LevelHeightMeters,
            Height = height,
            Title = $"ПАНДУС НА ПАЛУБУ {upperDeckCode}",
            DeckCode = upperDeckCode,
            MeshUnits = 18,
        });
        sections.Add(new MegaHubSectionSpec
        {
            Index = sections.Count,
            SectionId = "gallery",
            Kind = MegaHubSectionKind.Corridor,
            Rect = new MegaHubPocketRect(-11.0f, 20.8f, 19.2f, 21.8f),
            Level = 1,
            FloorY = LevelHeightMeters,
            EndFloorY = LevelHeightMeters,
            Height = height,
            Title = $"ГАЛЕРЕЯ · ПАЛУБА {upperDeckCode}",
            DeckCode = upperDeckCode,
            MeshUnits = CorridorMeshUnits(31.8f),
        });

        if (!options.EnableThirdDeck || thirdDeck < 0)
        {
            return;
        }

        // Третья палуба — реальный этаж той же сцены: шахта лифта на два яруса (площадки друг над
        // другом), лестница с верхней галереи на третий ярус, площадка лестницы и галерея третьего
        // яруса с комнатами. Все проёмы — обычная геометрия с коллизиями, без загрузок и телепортов.
        sections.Add(new MegaHubSectionSpec
        {
            Index = sections.Count,
            SectionId = LiftLobbyGroundSectionId,
            Kind = MegaHubSectionKind.Corridor,
            Rect = LiftLobbyRect,
            Level = 0,
            FloorY = 0.0f,
            EndFloorY = 0.0f,
            Height = height,
            Title = $"ЛИФТ · ПАЛУБА {groundDeckCode}",
            DeckCode = groundDeckCode,
            MeshUnits = CorridorMeshUnits(LiftLobbyRect.Depth),
        });
        sections.Add(new MegaHubSectionSpec
        {
            Index = sections.Count,
            SectionId = LiftLobbyUpperSectionId,
            Kind = MegaHubSectionKind.Corridor,
            Rect = LiftLobbyRect,
            Level = 1,
            FloorY = LevelHeightMeters,
            EndFloorY = LevelHeightMeters,
            Height = height,
            Title = $"ЛИФТ · ПАЛУБА {upperDeckCode}",
            DeckCode = upperDeckCode,
            MeshUnits = CorridorMeshUnits(LiftLobbyRect.Depth),
        });
        sections.Add(new MegaHubSectionSpec
        {
            Index = sections.Count,
            SectionId = StairsSectionId,
            Kind = MegaHubSectionKind.Stairs,
            Rect = new MegaHubPocketRect(20.8f, 23.4f, 21.8f, 26.4f),
            Level = 1,
            FloorY = LevelHeightMeters,
            EndFloorY = ThirdDeckFloorY,
            Height = height,
            Title = $"ЛЕСТНИЦА НА ПАЛУБУ {thirdDeckCode}",
            DeckCode = thirdDeckCode,
            MeshUnits = 20,
        });
        sections.Add(new MegaHubSectionSpec
        {
            Index = sections.Count,
            SectionId = UpperLandingSectionId,
            Kind = MegaHubSectionKind.Corridor,
            Rect = new MegaHubPocketRect(20.8f, 23.4f, 26.4f, 29.0f),
            Level = 2,
            FloorY = ThirdDeckFloorY,
            EndFloorY = ThirdDeckFloorY,
            Height = height,
            Title = $"ПЛОЩАДКА ЛЕСТНИЦЫ · ПАЛУБА {thirdDeckCode}",
            DeckCode = thirdDeckCode,
            MeshUnits = CorridorMeshUnits(2.6f),
        });
        sections.Add(new MegaHubSectionSpec
        {
            Index = sections.Count,
            SectionId = UpperGallerySectionId,
            Kind = MegaHubSectionKind.Corridor,
            Rect = new MegaHubPocketRect(-11.0f, 20.8f, 26.4f, 29.0f),
            Level = 2,
            FloorY = ThirdDeckFloorY,
            EndFloorY = ThirdDeckFloorY,
            Height = height,
            Title = $"ГАЛЕРЕЯ · ПАЛУБА {thirdDeckCode}",
            DeckCode = thirdDeckCode,
            MeshUnits = CorridorMeshUnits(31.8f),
        });
    }

    private static void AddSectionLinks(
        MegaHubDistrictOptions options,
        List<MegaHubSectionSpec> sections,
        MegaHubSectionSpec? gallery,
        List<MegaHubDistrictLink> links)
    {
        float width = CorridorWidthMeters;
        links.Add(new MegaHubDistrictLink(links.Count, "ring_west", "ring_south", MegaHubDistrictLinkKind.Opening,
            MegaHubPocketSide.South, MegaHubPocketSide.North, -20.1f, 16.6f, width, CorridorHeightMeters, 0.0f));
        links.Add(new MegaHubDistrictLink(links.Count, "ring_south", "ring_east", MegaHubDistrictLinkKind.Opening,
            MegaHubPocketSide.North, MegaHubPocketSide.South, 22.1f, 16.6f, width, CorridorHeightMeters, 0.0f));
        links.Add(new MegaHubDistrictLink(links.Count, "ring_west", "gate_west", MegaHubDistrictLinkKind.Opening,
            MegaHubPocketSide.East, MegaHubPocketSide.West, -18.8f, -2.7f, DoorWidthMeters, CorridorHeightMeters, 0.0f));
        links.Add(new MegaHubDistrictLink(links.Count, "ring_east", "gate_east", MegaHubDistrictLinkKind.Opening,
            MegaHubPocketSide.West, MegaHubPocketSide.East, 20.8f, 8.9f, DoorWidthMeters, CorridorHeightMeters, 0.0f));
        links.Add(new MegaHubDistrictLink(links.Count, "gate_west", "legacy:" + WestGateLegacyZoneId, MegaHubDistrictLinkKind.Gate,
            MegaHubPocketSide.East, MegaHubPocketSide.West, -16.0f, -2.7f, DoorWidthMeters, DoorHeightMeters, 0.0f));
        links.Add(new MegaHubDistrictLink(links.Count, "gate_east", "legacy:" + EastGateLegacyZoneId, MegaHubDistrictLinkKind.Gate,
            MegaHubPocketSide.West, MegaHubPocketSide.East, 18.2f, 8.9f, DoorWidthMeters, DoorHeightMeters, 0.0f));

if (options.EnableElevator)
        {
            // Проём из восточного кольца в лифтовой холл (обычный открытый проход).
            links.Add(new MegaHubDistrictLink(
                links.Count,
                "ring_east",
                ElevatorLobbySectionId,
                MegaHubDistrictLinkKind.Opening,
                MegaHubPocketSide.West,
                MegaHubPocketSide.East,
                ElevatorLobbyMaxX,
                ElevatorLobbyDoorCenterZ,
                ElevatorLobbyDoorWidthMeters,
                CorridorHeightMeters,
                0.0f));
        }

        if (!options.EnableUpperDeck || gallery is null)
        {
            return;
        }

        links.Add(new MegaHubDistrictLink(links.Count, "ring_south", "ramp_landing", MegaHubDistrictLinkKind.Opening,
            MegaHubPocketSide.South, MegaHubPocketSide.North, -20.1f, 19.2f, width, CorridorHeightMeters, 0.0f));
        links.Add(new MegaHubDistrictLink(links.Count, "ramp_landing", "ramp_up", MegaHubDistrictLinkKind.RampFoot,
            MegaHubPocketSide.East, MegaHubPocketSide.West, -18.8f, 20.5f, width, CorridorHeightMeters, 0.0f));
        links.Add(new MegaHubDistrictLink(links.Count, "ramp_up", gallery.SectionId, MegaHubDistrictLinkKind.RampTop,
            MegaHubPocketSide.East, MegaHubPocketSide.West, gallery.Rect.MinX, 20.5f, width, CorridorHeightMeters, LevelHeightMeters));

        MegaHubSectionSpec? stairs = sections.Find(section => section.SectionId == StairsSectionId);
        MegaHubSectionSpec? landing = sections.Find(section => section.SectionId == UpperLandingSectionId);
        MegaHubSectionSpec? upperGallery = sections.Find(section => section.SectionId == UpperGallerySectionId);
        if (stairs is null || landing is null || upperGallery is null)
        {
            return;
        }

        MegaHubPocketRect lobby = MegaHubDistrictBuilder.LiftLobbyRect;
        links.Add(new MegaHubDistrictLink(links.Count, "ring_south", LiftLobbyGroundSectionId, MegaHubDistrictLinkKind.Opening,
            MegaHubPocketSide.South, MegaHubPocketSide.North, lobby.CenterX, lobby.MinZ, lobby.Width, CorridorHeightMeters, 0.0f));
        links.Add(new MegaHubDistrictLink(links.Count, LiftLobbyGroundSectionId, LiftLobbyUpperSectionId, MegaHubDistrictLinkKind.Lift,
            MegaHubPocketSide.North, MegaHubPocketSide.North, lobby.CenterX, lobby.CenterZ, 2.0f, 2.4f, 0.0f));
        links.Add(new MegaHubDistrictLink(links.Count, "gallery", LiftLobbyUpperSectionId, MegaHubDistrictLinkKind.Opening,
            MegaHubPocketSide.East, MegaHubPocketSide.West, lobby.MinX, lobby.CenterZ, lobby.Depth, CorridorHeightMeters, LevelHeightMeters));
        links.Add(new MegaHubDistrictLink(links.Count, LiftLobbyUpperSectionId, stairs.SectionId, MegaHubDistrictLinkKind.StairFoot,
            MegaHubPocketSide.South, MegaHubPocketSide.North, stairs.Rect.CenterX, stairs.Rect.MinZ, stairs.Rect.Width, CorridorHeightMeters, LevelHeightMeters));
        links.Add(new MegaHubDistrictLink(links.Count, stairs.SectionId, landing.SectionId, MegaHubDistrictLinkKind.StairTop,
            MegaHubPocketSide.South, MegaHubPocketSide.North, stairs.Rect.CenterX, stairs.Rect.MaxZ, stairs.Rect.Width, CorridorHeightMeters, ThirdDeckFloorY));
        links.Add(new MegaHubDistrictLink(links.Count, upperGallery.SectionId, landing.SectionId, MegaHubDistrictLinkKind.Opening,
            MegaHubPocketSide.East, MegaHubPocketSide.West, upperGallery.Rect.MaxX, upperGallery.Rect.CenterZ, upperGallery.Rect.Depth, CorridorHeightMeters, ThirdDeckFloorY));
    }

    private static void AddRoom(
        MegaStationPlan plan,
        MegaStationHubPlan hubPlan,
        MegaStationSeamlessBinding binding,
        RoomSlot slot,
        int megaRoomId,
        int level,
        float floorY,
        int index,
        bool lowSpec,
        int maxMeshUnits,
        List<MegaHubDistrictRoom> rooms)
    {
        StationRoom room = plan.Rooms[megaRoomId];
        MegaHubRoomMapping mapping = hubPlan.Rooms[megaRoomId];
        int chunkIndex = binding.ChunkIndexForRoom(megaRoomId);
        ulong chunkAnchor = chunkIndex >= 0 ? binding.ChunkAnchorId(chunkIndex).Value : 0UL;
        MegaStationSeamlessAnchor anchor = binding.RoomAnchors[megaRoomId];
        MegaHubPocketRect rect = slot.Rect;
        float doorCenter = slot.DoorSide switch
        {
            MegaHubPocketSide.North or MegaHubPocketSide.South => rect.CenterX,
            _ => rect.CenterZ,
        };

        rooms.Add(new MegaHubDistrictRoom
        {
            Index = index,
            SiteId = slot.SiteId,
            Level = level,
            FloorY = floorY,
            Height = RoomHeightMeters,
            Rect = rect,
            DoorSide = slot.DoorSide,
            CorridorId = slot.CorridorId,
            DoorCenter = doorCenter,
            DoorWidth = DoorWidthMeters,
            DoorHeight = DoorHeightMeters,
            MegaRoomId = megaRoomId,
            Kind = room.Kind,
            Code = mapping.Code,
            Name = mapping.Name,
            SignText = string.IsNullOrWhiteSpace(room.SignText) ? mapping.Name : room.SignText,
            DeckCode = DeckCode(plan, room.DeckIndex),
            DeckIndex = room.DeckIndex,
            ServiceLabel = room.Service?.ToString() ?? string.Empty,
            MappingStatus = mapping.Status,
            IsSecret = room.IsSecret || mapping.Status == MegaHubMappingStatus.Secret,
            RoomAnchorValue = anchor.AnchorId.Value,
            ChunkAnchorValue = chunkAnchor,
            ChunkIndex = chunkIndex,
            AnchorStableKey = anchor.StableKey,
            LightColor = ParseColor(room.LightColorHex, room.Definition.LightColorHex),
            LightLevelPercent = room.LightLevelPercent > 0 ? room.LightLevelPercent : room.Definition.LightLevelPercent,
            MeshUnits = EstimateRoomMeshUnits(room, lowSpec, maxMeshUnits),
            SeedSalt = RoomSalt(plan.StationSeed, index),
        });
    }

    private static List<int> SelectRooms(
        MegaStationPlan plan,
        int preferredDeck,
        int count,
        HashSet<int> used,
        ulong seed,
        ulong salt)
    {
        var preferred = new List<int>(count);
        var fallback = new List<int>(16);
        for (int i = 0; i < plan.Rooms.Count; i++)
        {
            StationRoom room = plan.Rooms[i];
            if (used.Contains(room.Id))
            {
                continue;
            }

            if (room.DeckIndex == preferredDeck)
            {
                preferred.Add(room.Id);
            }
            else
            {
                fallback.Add(room.Id);
            }
        }

        List<int> rotated = Rotate(preferred, (int)(Mix64(seed ^ salt) % (ulong)Math.Max(1, preferred.Count)));
        List<int> fallbackRotated = Rotate(fallback, (int)(Mix64(seed ^ (salt + 0x9E3779B9UL)) % (ulong)Math.Max(1, fallback.Count)));
        var ordered = new List<int>(rotated.Count + fallbackRotated.Count);
        ordered.AddRange(rotated);
        ordered.AddRange(fallbackRotated);

        var picked = new List<int>(count);
        var kinds = new HashSet<MegaRoomKind>();
        for (int i = 0; i < ordered.Count && picked.Count < count; i++)
        {
            if (kinds.Add(plan.Rooms[ordered[i]].Kind))
            {
                picked.Add(ordered[i]);
            }
        }

        for (int i = 0; i < ordered.Count && picked.Count < count; i++)
        {
            if (!picked.Contains(ordered[i]))
            {
                picked.Add(ordered[i]);
            }
        }

        return picked;
    }

    private static List<int> Rotate(List<int> source, int rotation)
    {
        var result = new List<int>(source.Count);
        if (source.Count == 0)
        {
            return result;
        }

        int start = rotation % source.Count;
        for (int i = 0; i < source.Count; i++)
        {
            result.Add(source[(start + i) % source.Count]);
        }

        return result;
    }

    private static IReadOnlyList<MegaHubWayfindingSign> BuildSigns(
        List<MegaHubSectionSpec> sections,
        List<MegaHubDistrictRoom> rooms)
    {
        var signs = new List<MegaHubWayfindingSign>(sections.Count + rooms.Count);
        for (int i = 0; i < sections.Count; i++)
        {
            MegaHubSectionSpec section = sections[i];
            float y = section.FloorY + 2.62f;
            float x = section.Rect.CenterX;
            float z = section.Rect.CenterZ;
            float yaw;
            if (section.Kind == MegaHubSectionKind.Ramp)
            {
                // Вывеска пандуса висит поперёк движения: лицом на запад (к подошве).
                yaw = -90.0f;
                y = section.FloorY + 4.4f;
            }
            else if (section.Kind == MegaHubSectionKind.Stairs)
            {
                // Лестница поднимается вдоль Z: вывеска висит поперёк хода, в проёме шахты.
                yaw = 0.0f;
                y = section.FloorY + 3.1f;
            }
            else if (section.Rect.Width >= section.Rect.Depth)
            {
                yaw = 0.0f;
            }
            else
            {
                yaw = 90.0f;
            }

            signs.Add(new MegaHubWayfindingSign(
                signs.Count,
                "route_" + section.SectionId,
                section.SectionId,
                section.Level,
                x,
                y,
                z,
                yaw,
                section.Title));
        }

        for (int i = 0; i < rooms.Count; i++)
        {
            MegaHubDistrictRoom room = rooms[i];
            Vector2Like signPoint = DoorSignPoint(room);
            signs.Add(new MegaHubWayfindingSign(
                signs.Count,
                "door_" + room.SiteId,
                room.SiteId,
                room.Level,
                signPoint.X,
                room.FloorY + 2.62f,
                signPoint.Z,
                DoorSignYaw(room.DoorSide),
                room.Code));
        }

        return signs;
    }

    private static Vector2Like DoorSignPoint(MegaHubDistrictRoom room)
    {
        MegaHubPocketRect rect = room.Rect;
        const float inset = 0.22f;
        return room.DoorSide switch
        {
            MegaHubPocketSide.North => new Vector2Like(rect.CenterX, rect.MinZ + inset),
            MegaHubPocketSide.South => new Vector2Like(rect.CenterX, rect.MaxZ - inset),
            MegaHubPocketSide.West => new Vector2Like(rect.MinX + inset, rect.CenterZ),
            _ => new Vector2Like(rect.MaxX - inset, rect.CenterZ),
        };
    }

    private static float DoorSignYaw(MegaHubPocketSide doorSide) => doorSide switch
    {
        MegaHubPocketSide.North => 0.0f,
        MegaHubPocketSide.South => 180.0f,
        MegaHubPocketSide.West => 90.0f,
        _ => -90.0f,
    };

    private static MegaHubPocketRect ComputeBounds(
        List<MegaHubSectionSpec> sections,
        List<MegaHubDistrictRoom> rooms)
    {
        float minX = float.MaxValue;
        float maxX = float.MinValue;
        float minZ = float.MaxValue;
        float maxZ = float.MinValue;
        for (int i = 0; i < sections.Count; i++)
        {
            MegaHubPocketRect rect = sections[i].Rect;
            minX = Math.Min(minX, rect.MinX);
            maxX = Math.Max(maxX, rect.MaxX);
            minZ = Math.Min(minZ, rect.MinZ);
            maxZ = Math.Max(maxZ, rect.MaxZ);
        }

        for (int i = 0; i < rooms.Count; i++)
        {
            MegaHubPocketRect rect = rooms[i].Rect;
            minX = Math.Min(minX, rect.MinX);
            maxX = Math.Max(maxX, rect.MaxX);
            minZ = Math.Min(minZ, rect.MinZ);
            maxZ = Math.Max(maxZ, rect.MaxZ);
        }

        return minX > maxX ? default : new MegaHubPocketRect(minX, maxX, minZ, maxZ);
    }

    private static int ResolveLevelCount(
        List<MegaHubSectionSpec> sections,
        List<MegaHubDistrictRoom> rooms)
    {
        int maxLevel = 0;
        for (int i = 0; i < sections.Count; i++)
        {
            if (sections[i].Level > maxLevel)
            {
                maxLevel = sections[i].Level;
            }
        }

        for (int i = 0; i < rooms.Count; i++)
        {
            if (rooms[i].Level > maxLevel)
            {
                maxLevel = rooms[i].Level;
            }
        }

        return maxLevel + 1;
    }

    private static int ResolveDeckIndex(MegaStationPlan plan, int preferred)
    {
        if (plan.Decks.Count == 0)
        {
            return 0;
        }

        if (preferred < plan.Decks.Count)
        {
            return plan.Decks[preferred].Index;
        }

        return plan.Decks[plan.Decks.Count - 1].Index;
    }

    private static string DeckCode(MegaStationPlan plan, int deckIndex)
    {
        StationDeck? deck = plan.FindDeck(deckIndex);
        return deck?.Code ?? "?";
    }

    private static int EstimateRoomMeshUnits(StationRoom room, bool lowSpec, int maxMeshUnits)
    {
        // Пол/потолок + три стены + рама проёма + свет + вывеска — база; декор добирается по службе.
        int units = 24 + (lowSpec ? 0 : 16) + (room.Service.HasValue ? 3 : 0) + (room.IsSecret ? 2 : 0);
        return Math.Min(units, maxMeshUnits);
    }

    private static int CorridorMeshUnits(float length)
        => 8 + (int)MathF.Ceiling(length * 0.8f);

    private static int RoomSalt(ulong stationSeed, int index)
    {
        ulong mixed = Mix64(stationSeed ^ ((ulong)(index + 1) * 0x9E3779B97F4A7C15UL));
        return (int)(mixed & 0x7FFFFFFFUL);
    }

    private static ulong Mix64(ulong value)
    {
        unchecked
        {
            value += 0x9E3779B97F4A7C15UL;
            value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
            value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
            return value ^ (value >> 31);
        }
    }

    private static MegaHubRgb ParseColor(string? primary, string? fallback)
    {
        return TryParseHex(primary, out MegaHubRgb color) || TryParseHex(fallback, out color)
            ? color
            : MegaHubRgb.Amber;
    }

    private static bool TryParseHex(string? text, out MegaHubRgb color)
    {
        color = MegaHubRgb.Amber;
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        int start = text[0] == '#' ? 1 : 0;
        if (text.Length - start < 6)
        {
            return false;
        }

        if (!TryParseByte(text, start, out int r) || !TryParseByte(text, start + 2, out int g)
            || !TryParseByte(text, start + 4, out int b))
        {
            return false;
        }

        color = new MegaHubRgb(r / 255.0f, g / 255.0f, b / 255.0f);
        return true;
    }

    private static bool TryParseByte(string text, int index, out int value)
    {
        value = 0;
        int high = HexDigit(text[index]);
        int low = HexDigit(text[index + 1]);
        if (high < 0 || low < 0)
        {
            return false;
        }

        value = (high * 16) + low;
        return true;
    }

    private static int HexDigit(char c)
    {
        if (c >= '0' && c <= '9')
        {
            return c - '0';
        }

        if (c >= 'a' && c <= 'f')
        {
            return 10 + (c - 'a');
        }

        if (c >= 'A' && c <= 'F')
        {
            return 10 + (c - 'A');
        }

        return -1;
    }

    private readonly record struct RoomSlot(
        string SiteId,
        MegaHubPocketSide DoorSide,
        string CorridorId,
        float MinX,
        float MaxX,
        float MinZ,
        float MaxZ)
    {
        public MegaHubPocketRect Rect => new(MinX, MaxX, MinZ, MaxZ);
    }

    private readonly record struct Vector2Like(float X, float Z);
}
