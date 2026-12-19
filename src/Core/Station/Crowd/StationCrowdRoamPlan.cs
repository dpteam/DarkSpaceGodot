using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Population;
using DarkSpace.Core.Station.Mega;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Station.Crowd;

/// <summary>
/// Точка пешего маршрута жителя по реальной схеме станции «как построено».
/// </summary>
/// <param name="AreaIndex">Индекс зоны в <see cref="StationCrowdRoamPlan.Areas"/>.</param>
/// <param name="X">Мировая X, метры.</param>
/// <param name="Y">Мировая высота пола, метры.</param>
/// <param name="Z">Мировая Z, метры.</param>
/// <param name="Level">Ярус зоны (0 — нижний).</param>
public readonly record struct StationCrowdPathPoint(int AreaIndex, float X, float Y, float Z, int Level);

/// <summary>
/// Зона станции, по которой ходит и стоит процедурная толпа: реальный прямоугольник,
/// ярус и высота пола из <see cref="HubAsBuiltScheme"/>.
/// </summary>
/// <remarks>
/// Это данные представления: план толпы не меняет симуляцию, снимок мира и golden-тесты.
/// </remarks>
public sealed class StationCrowdRoamArea
{
    internal StationCrowdRoamArea(
        int index,
        string areaId,
        string zoneId,
        string code,
        string title,
        HubAreaKind kind,
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        int level,
        float floorY,
        int weight,
        bool isLegacy)
    {
        Index = index;
        AreaId = areaId;
        ZoneId = zoneId;
        Code = code;
        Title = title;
        Kind = kind;
        MinX = minX;
        MaxX = maxX;
        MinZ = minZ;
        MaxZ = maxZ;
        Level = level;
        FloorY = floorY;
        Weight = weight;
        IsLegacy = isLegacy;
    }

    /// <summary>Индекс зоны в <see cref="StationCrowdRoamPlan.Areas"/>.</summary>
    public int Index { get; }

    /// <summary>Идентификатор зоны схемы «как построено».</summary>
    public string AreaId { get; }

    /// <summary>Идентификатор зоны для HUD (совпадает с <c>CurrentRoomId</c>).</summary>
    public string ZoneId { get; }

    /// <summary>Короткий код зоны для схемы.</summary>
    public string Code { get; }

    /// <summary>Название зоны.</summary>
    public string Title { get; }

    /// <summary>Вид зоны (зал, коридор, комната, галерея, пандус, лестница).</summary>
    public HubAreaKind Kind { get; }

    /// <summary>Минимальная X проходимой зоны.</summary>
    public float MinX { get; }

    /// <summary>Максимальная X проходимой зоны.</summary>
    public float MaxX { get; }

    /// <summary>Минимальная Z проходимой зоны.</summary>
    public float MinZ { get; }

    /// <summary>Максимальная Z проходимой зоны.</summary>
    public float MaxZ { get; }

    /// <summary>Ярус зоны (0 — нижний, 1 — галерея, 2 — третья палуба).</summary>
    public int Level { get; }

    /// <summary>Мировая высота пола зоны, метры.</summary>
    public float FloorY { get; }

    /// <summary>Вес зоны при распределении жителей.</summary>
    public int Weight { get; }

    /// <summary>Истина для legacy-зоны исходного хаба (зал, коридоры, комнаты).</summary>
    public bool IsLegacy { get; }

    /// <summary>Проверяет, попадает ли точка в прямоугольник зоны.</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="z">Координата Z.</param>
    public bool Contains(float x, float z) => x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ;

    /// <summary>Зажимает точку в зону с отступом от кромок.</summary>
    /// <param name="x">Исходная X.</param>
    /// <param name="z">Исходная Z.</param>
    /// <param name="margin">Отступ от кромок, метры.</param>
    public (float X, float Z) Clamp(float x, float z, float margin = 0.35f)
    {
        float minX = MinX + margin;
        float maxX = MaxX - margin;
        float minZ = MinZ + margin;
        float maxZ = MaxZ - margin;
        if (maxX < minX)
        {
            float centerX = (MinX + MaxX) * 0.5f;
            minX = centerX;
            maxX = centerX;
        }

        if (maxZ < minZ)
        {
            float centerZ = (MinZ + MaxZ) * 0.5f;
            minZ = centerZ;
            maxZ = centerZ;
        }

        return (Math.Clamp(x, minX, maxX), Math.Clamp(z, minZ, maxZ));
    }
}

/// <summary>
/// Один житель, который ходит по маршруту через комнаты, коридоры, лестницу/лифт
/// или стоит в точке интереса на своём ярусе.
/// </summary>
/// <remarks>
/// Поза не хранится как состояние: она вычисляется по времени, поэтому толпа
/// воспроизводима от сида и не накапливает ошибок между кадрами.
/// </remarks>
public sealed class StationCrowdRoamer
{
    private readonly StationCrowdPathPoint[] _path;
    private readonly float _pathLength;
    private readonly int _standLevel;

    internal StationCrowdRoamer(
        int slot,
        int homeAreaIndex,
        StationCrowdBehaviour behaviour,
        int paletteIndex,
        float scale,
        float stepPhase,
        StationCrowdPathPoint[] path,
        float pathLength,
        float speed,
        float phaseDistance,
        float standX,
        float standY,
        float standZ,
        float standYaw,
        int standLevel,
        int populationSlot,
        RaceArchetype race,
        StationCrowdBody body,
        float heightScale,
        float widthScale)
    {
        Slot = slot;
        HomeAreaIndex = homeAreaIndex;
        Behaviour = behaviour;
        PaletteIndex = paletteIndex;
        Scale = scale;
        StepPhase = stepPhase;
        _path = path;
        _pathLength = pathLength;
        Speed = speed;
        PhaseDistance = phaseDistance;
        StandX = standX;
        StandY = standY;
        StandZ = standZ;
        StandYaw = standYaw;
        _standLevel = standLevel;
        PopulationSlot = populationSlot;
        Race = race;
        Body = body;
        HeightScale = heightScale;
        WidthScale = widthScale;
    }

    /// <summary>Номер слота (стабилен для сида).</summary>
    public int Slot { get; }

    /// <summary>Индекс зоны, в которой житель «живёт» по плану (дом).</summary>
    public int HomeAreaIndex { get; }

    /// <summary>Поведение: ходьба по маршруту или стойка.</summary>
    public StationCrowdBehaviour Behaviour { get; }

    /// <summary>Индекс палитры костюма.</summary>
    public int PaletteIndex { get; }

    /// <summary>Масштаб модели.</summary>
    public float Scale { get; }

    /// <summary>Начальная фаза шага/дыхания, радианы.</summary>
    public float StepPhase { get; }

    /// <summary>Скорость ходьбы, м/с.</summary>
    public float Speed { get; }

    /// <summary>Начальное пройденное расстояние по маршруту, метры.</summary>
    public float PhaseDistance { get; }

    /// <summary>X точки стойки.</summary>
    public float StandX { get; }

    /// <summary>Y пола точки стойки.</summary>
    public float StandY { get; }

    /// <summary>Z точки стойки.</summary>
    public float StandZ { get; }

    /// <summary>Поворот стоящего жителя, радианы.</summary>
    public float StandYaw { get; }

    /// <summary>Слот жителя в плане населения станции или -1.</summary>
    public int PopulationSlot { get; }

    /// <summary>Архетип расы жителя.</summary>
    public RaceArchetype Race { get; }

    /// <summary>Семейство силуэта для 3D-геометрии.</summary>
    public StationCrowdBody Body { get; }

    /// <summary>Множитель роста расы.</summary>
    public float HeightScale { get; }

    /// <summary>Множитель ширины корпуса расы.</summary>
    public float WidthScale { get; }

    /// <summary>Точки пешего маршрута (пусто для стоящего жителя).</summary>
    public IReadOnlyList<StationCrowdPathPoint> Path => _path;

    /// <summary>Длина маршрута в 3D, метры.</summary>
    public float PathLength => _pathLength;

    /// <summary>
    /// Вычисляет позу жителя в момент времени <paramref name="timeSeconds"/>.
    /// </summary>
    /// <param name="timeSeconds">Время прогулки по станции, секунды (детерминированное).</param>
    /// <param name="x">Итоговая X.</param>
    /// <param name="y">Итоговая высота пола.</param>
    /// <param name="z">Итоговая Z.</param>
    /// <param name="yawRadians">Итоговый поворот модели.</param>
    /// <param name="walkBlend">Вес походки (1 — идёт, 0 — стоит).</param>
    /// <param name="stepPhase">Фаза шага/дыхания.</param>
    /// <param name="areaIndex">Индекс зоны, где житель находится в этот момент.</param>
    /// <param name="level">Ярус, на котором житель находится.</param>
    public void Evaluate(
        float timeSeconds,
        out float x,
        out float y,
        out float z,
        out float yawRadians,
        out float walkBlend,
        out float stepPhase,
        out int areaIndex,
        out int level)
    {
        if (Behaviour == StationCrowdBehaviour.Standing || _path.Length < 2 || _pathLength < 0.05f)
        {
            x = StandX;
            y = StandY;
            z = StandZ;
            yawRadians = StandYaw;
            walkBlend = 0.0f;
            stepPhase = StepPhase;
            areaIndex = HomeAreaIndex;
            level = _standLevel;
            return;
        }

        float cycle = _pathLength * 2.0f;
        float travelled = PhaseDistance + (timeSeconds * Speed);
        travelled -= MathF.Floor(travelled / cycle) * cycle;
        bool forward = travelled < _pathLength;
        float along = forward ? travelled : cycle - travelled;

        int segment = 0;
        float accumulated = 0.0f;
        for (int i = 0; i < _path.Length - 1; i++)
        {
            float length = SegmentLength(i);
            if (along <= accumulated + length || i == _path.Length - 2)
            {
                segment = i;
                break;
            }

            accumulated += length;
        }

        StationCrowdPathPoint a = _path[segment];
        StationCrowdPathPoint b = _path[segment + 1];
        float segmentLength = SegmentLength(segment);
        float t = segmentLength <= 0.0001f ? 0.0f : Math.Clamp((along - accumulated) / segmentLength, 0.0f, 1.0f);
        x = a.X + ((b.X - a.X) * t);
        y = a.Y + ((b.Y - a.Y) * t);
        z = a.Z + ((b.Z - a.Z) * t);
        float dx = b.X - a.X;
        float dz = b.Z - a.Z;
        float horizontal = MathF.Sqrt((dx * dx) + (dz * dz));
        if (horizontal < 0.0001f)
        {
            // Вертикальный участок (кабина лифта): смотрим лицом в сторону следующего участка.
            StationCrowdPathPoint look = ResolveLookPoint(segment, forward);
            dx = look.X - x;
            dz = look.Z - z;
            horizontal = MathF.Sqrt((dx * dx) + (dz * dz));
        }

        float dirX = horizontal < 0.0001f ? 0.0f : dx / horizontal;
        float dirZ = horizontal < 0.0001f ? 1.0f : dz / horizontal;
        if (!forward)
        {
            dirX = -dirX;
            dirZ = -dirZ;
        }

        yawRadians = MathF.Atan2(dirX, dirZ);
        walkBlend = 1.0f;
        stepPhase = StepPhase + (travelled * 5.0f);
        bool secondHalf = t >= 0.5f;
        areaIndex = forward ? (secondHalf ? b.AreaIndex : a.AreaIndex) : (secondHalf ? a.AreaIndex : b.AreaIndex);
        level = forward ? (secondHalf ? b.Level : a.Level) : (secondHalf ? a.Level : b.Level);
    }

    private StationCrowdPathPoint ResolveLookPoint(int segment, bool forward)
    {
        if (forward)
        {
            return segment + 2 < _path.Length ? _path[segment + 2] : _path[segment + 1];
        }

        return segment - 1 >= 0 ? _path[segment - 1] : _path[segment];
    }

    private float SegmentLength(int index)
    {
        StationCrowdPathPoint a = _path[index];
        StationCrowdPathPoint b = _path[index + 1];
        float dx = b.X - a.X;
        float dy = b.Y - a.Y;
        float dz = b.Z - a.Z;
        return MathF.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
    }
}

/// <summary>
/// Детерминированный план толпы по всей станции: все палубы, комнаты и коридоры схемы
/// «как построено» (<see cref="HubAsBuiltScheme"/>), а не только зал ожидания.
/// </summary>
/// <remarks>
/// <para>
/// Жители распределяются по зонам взвешенно (зал/комнаты/коридоры/галереи), ходят по реальным
/// проёмам — включая лифт и лестницу между ярусами. План не влияет на симуляцию, снимок мира
/// и golden-тесты: это данные представления.
/// </para>
/// <para>
/// Население станции в данных остаётся большим: этот план — только видимая толпа, а её
/// плотность на экране дополнительно ограничивают бюджеты и стриминг по комнате.
/// </para>
/// </remarks>
public sealed class StationCrowdRoamPlan
{
    /// <summary>Тег подсистемы для производного сида.</summary>
    public const string SeedTag = "station-crowd-roam-v1";

    private readonly StationCrowdRoamer[] _residents;
    private readonly int[][] _neighbours;
    private readonly Dictionary<string, int> _areaIds;

    private StationCrowdRoamPlan(
        HubAsBuiltScheme scheme,
        ulong worldSeed,
        StationCrowdRoamer[] residents,
        StationCrowdRoamArea[] areas,
        int[][] neighbours,
        Dictionary<string, int> areaIds,
        int populationSlotCount,
        IReadOnlyList<StationCrowdRaceShare> raceShares,
        int levelCount)
    {
        Scheme = scheme;
        WorldSeed = worldSeed;
        _residents = residents;
        Areas = areas;
        _neighbours = neighbours;
        _areaIds = areaIds;
        PopulationSlotCount = populationSlotCount;
        RaceShares = raceShares;
        LevelCount = levelCount;
    }

    /// <summary>Схема станции «как построено», по которой построен план.</summary>
    public HubAsBuiltScheme Scheme { get; }

    /// <summary>Мировой сид, из которого построен план.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Зоны плана (без скрытых/тайных комнат).</summary>
    public IReadOnlyList<StationCrowdRoamArea> Areas { get; }

    /// <summary>Число жителей в плане.</summary>
    public int Density => _residents.Length;

    /// <summary>Жители плана (порядок стабилен по слоту).</summary>
    public IReadOnlyList<StationCrowdRoamer> Residents => _residents;

    /// <summary>Число зон плана.</summary>
    public int AreaCount => Areas.Count;

    /// <summary>Число ярусов, по которым распределена толпа.</summary>
    public int LevelCount { get; }

    /// <summary>Число слотов в связанном <c>PopulationPlan</c> (0 — связь не задана).</summary>
    public int PopulationSlotCount { get; }

    /// <summary>Доли рас, по которым распределены жители (промилле).</summary>
    public IReadOnlyList<StationCrowdRaceShare> RaceShares { get; }

    /// <summary>Строит план толпы по схеме станции (расы по умолчанию).</summary>
    /// <param name="scheme">Схема станции «как построено».</param>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="density">Желаемая плотность (0…<see cref="StationCrowdCatalog.MaxResidents"/>).</param>
    /// <returns>Детерминированный план по всей станции.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="scheme"/> равен <see langword="null"/>.</exception>
    public static StationCrowdRoamPlan Build(
        HubAsBuiltScheme scheme,
        ulong worldSeed,
        int density = StationCrowdCatalog.MaxResidents)
        => BuildInternal(scheme, worldSeed, density, 0, null);

    /// <summary>Строит план толпы по схеме и числу слотов населения (расы по умолчанию).</summary>
    /// <param name="scheme">Схема станции «как построено».</param>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="density">Желаемая плотность.</param>
    /// <param name="populationSlotCount">Число слотов населения (≤ 0 — без связи).</param>
    public static StationCrowdRoamPlan BuildWithPopulation(
        HubAsBuiltScheme scheme,
        ulong worldSeed,
        int density,
        int populationSlotCount)
        => BuildInternal(scheme, worldSeed, density, Math.Max(0, populationSlotCount), null);

    /// <summary>Строит план толпы по схеме и <see cref="PopulationPlan"/> станции.</summary>
    /// <param name="scheme">Схема станции «как построено».</param>
    /// <param name="population">План населения станции.</param>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="density">Желаемая плотность.</param>
    /// <exception cref="ArgumentNullException">Если схема или план населения равны <see langword="null"/>.</exception>
    public static StationCrowdRoamPlan BuildForPopulation(
        HubAsBuiltScheme scheme,
        PopulationPlan population,
        ulong worldSeed,
        int density = StationCrowdCatalog.MaxResidents)
    {
        ArgumentNullException.ThrowIfNull(population);
        return BuildInternal(scheme, worldSeed, density, Math.Max(0, population.SlotCount), population);
    }

    /// <summary>Находит индекс зоны по идентификатору зоны/схемы или -1.</summary>
    /// <param name="areaId">Идентификатор зоны.</param>
    public int FindAreaIndex(string? areaId)
    {
        if (string.IsNullOrEmpty(areaId))
        {
            return -1;
        }

        return _areaIds.TryGetValue(areaId, out int index) ? index : -1;
    }

    /// <summary>Возвращает зону по индексу или <see langword="null"/>.</summary>
    /// <param name="areaIndex">Индекс зоны.</param>
    public StationCrowdRoamArea? FindArea(int areaIndex)
        => areaIndex >= 0 && areaIndex < Areas.Count ? Areas[areaIndex] : null;

    /// <summary>Соседние зоны, до которых можно дойти через один проём.</summary>
    /// <param name="areaIndex">Индекс зоны.</param>
    public IReadOnlyList<int> NeighboursOf(int areaIndex)
        => areaIndex >= 0 && areaIndex < _neighbours.Length ? _neighbours[areaIndex] : Array.Empty<int>();

    /// <summary>
    /// Определяет ярус по позиции и высоте: зона под точкой с ближайшим полом, иначе 0.
    /// </summary>
    /// <param name="x">Мировая X.</param>
    /// <param name="z">Мировая Z.</param>
    /// <param name="y">Мировая высота (пол игрока).</param>
    public int LevelAt(float x, float z, float y)
    {
        int best = 0;
        float bestDelta = float.MaxValue;
        for (int i = 0; i < Areas.Count; i++)
        {
            StationCrowdRoamArea area = Areas[i];
            if (!area.Contains(x, z))
            {
                continue;
            }

            float delta = MathF.Abs(area.FloorY - y);
            if (delta < bestDelta)
            {
                bestDelta = delta;
                best = area.Level;
            }
        }

        return best;
    }

    /// <summary>
    /// Находит зону под точкой и высотой: ближайший по высоте пол зоны, содержащей X/Z.
    /// </summary>
    /// <param name="x">Мировая X.</param>
    /// <param name="z">Мировая Z.</param>
    /// <param name="y">Мировая высота (пол игрока).</param>
    /// <returns>Индекс зоны или -1.</returns>
    public int FindAreaAt(float x, float z, float y)
    {
        int best = -1;
        float bestDelta = float.MaxValue;
        for (int i = 0; i < Areas.Count; i++)
        {
            StationCrowdRoamArea area = Areas[i];
            if (!area.Contains(x, z))
            {
                continue;
            }

            float delta = MathF.Abs(area.FloorY - y);
            if (best < 0 || delta < bestDelta)
            {
                best = i;
                bestDelta = delta;
            }
        }

        return best;
    }

    /// <summary>Сколько жителей «живёт» на ярусе по плану.</summary>
    /// <param name="level">Ярус.</param>
    public int ResidentsOnLevel(int level)
    {
        int count = 0;
        for (int i = 0; i < _residents.Length; i++)
        {
            if (Areas[_residents[i].HomeAreaIndex].Level == level)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Сколько жителей «живёт» в зоне по плану.</summary>
    /// <param name="areaIndex">Индекс зоны.</param>
    public int ResidentsInArea(int areaIndex)
    {
        int count = 0;
        for (int i = 0; i < _residents.Length; i++)
        {
            if (_residents[i].HomeAreaIndex == areaIndex)
            {
                count++;
            }
        }

        return count;
    }

    private static StationCrowdRoamPlan BuildInternal(
        HubAsBuiltScheme scheme,
        ulong worldSeed,
        int density,
        int populationSlots,
        PopulationPlan? population)
    {
        ArgumentNullException.ThrowIfNull(scheme);
        int count = Math.Clamp(density, 0, StationCrowdCatalog.MaxResidents);
        var areas = new List<StationCrowdRoamArea>(scheme.Areas.Count);
        var areaIds = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < scheme.Areas.Count; i++)
        {
            HubAreaSpec spec = scheme.Areas[i];
            if (spec.IsSecret)
            {
                continue;
            }

            var area = new StationCrowdRoamArea(
                areas.Count,
                spec.AreaId,
                spec.ZoneId,
                spec.Code,
                spec.Title,
                spec.Kind,
                spec.Rect.MinX,
                spec.Rect.MaxX,
                spec.Rect.MinZ,
                spec.Rect.MaxZ,
                spec.Level,
                spec.FloorY,
                WeightFor(spec.Kind),
                spec.IsLegacy);
            areas.Add(area);
            areaIds.TryAdd(area.AreaId, area.Index);
            areaIds.TryAdd(area.ZoneId, area.Index);
        }

        IReadOnlyList<StationCrowdRaceShare> raceShares = population is null
            ? StationCrowdRaceCatalog.DefaultShares
            : SharesFromPopulation(population);
        int levelCount = CountLevels(areas);
        if (areas.Count == 0 || count == 0)
        {
            return new StationCrowdRoamPlan(
                scheme,
                worldSeed,
                Array.Empty<StationCrowdRoamer>(),
                areas.ToArray(),
                BuildNeighbours(scheme, areaIds, areas.Count),
                areaIds,
                populationSlots,
                raceShares,
                levelCount);
        }

        int[][] neighbours = BuildNeighbours(scheme, areaIds, areas.Count);
        int[] areaCounts = Allocate(count, areas);
        var usedSpots = new List<(float X, float Z)>[areas.Count];
        var residents = new StationCrowdRoamer[count];
        ulong raceSeedSalt = SeedHelper.FromString(SeedTag + "-race");
        int areaCursor = 0;
        int areaLeft = areaCounts.Length > 0 ? areaCounts[0] : 0;
        for (int slot = 0; slot < count; slot++)
        {
            while (areaLeft == 0 && areaCursor < areaCounts.Length - 1)
            {
                areaCursor++;
                areaLeft = areaCounts[areaCursor];
            }

            if (areaLeft > 0)
            {
                areaLeft--;
            }

            StationCrowdRoamArea home = areas[Math.Clamp(areaCursor, 0, areas.Count - 1)];
            var rng = new DeterministicRandom(SeedHelper.Combine(worldSeed, SeedTag, (ulong)slot));
            var raceRng = new DeterministicRandom(SeedHelper.Combine(worldSeed, raceSeedSalt, (ulong)slot));
            RaceArchetype race = PickRace(raceShares, raceRng);
            StationCrowdRaceProfile raceProfile = StationCrowdRaceCatalog.Profile(race);
            float heightScale = raceRng.NextFloat(raceProfile.MinHeightScale, raceProfile.MaxHeightScale);
            int palette = rng.NextInt(StationCrowdCatalog.PaletteCount);
            float scale = rng.NextFloat(0.93f, 1.07f);
            float stepPhase = rng.NextFloat(0.0f, MathF.PI * 2.0f);
            int populationSlot = populationSlots > 0 ? slot % populationSlots : -1;
            bool walking = rng.NextFloat() < WalkProbability(home.Kind);

            StationCrowdPathPoint[] path = walking
                ? BuildPath(scheme, areas, areaIds, neighbours, home, rng)
                : Array.Empty<StationCrowdPathPoint>();
            float pathLength = PathLength(path);
            if (pathLength < 0.6f)
            {
                walking = false;
                path = Array.Empty<StationCrowdPathPoint>();
                pathLength = 0.0f;
            }

            if (walking)
            {
                float speed = rng.NextFloat(0.55f, 1.05f);
                float phaseDistance = rng.NextFloat(0.0f, MathF.Max(0.01f, pathLength * 2.0f));
                residents[slot] = new StationCrowdRoamer(
                    slot,
                    home.Index,
                    StationCrowdBehaviour.Walking,
                    palette,
                    scale,
                    stepPhase,
                    path,
                    pathLength,
                    speed,
                    phaseDistance,
                    home.MinX,
                    home.FloorY,
                    home.MinZ,
                    MathF.Atan2(path[^1].X - path[0].X, path[^1].Z - path[0].Z),
                    home.Level,
                    populationSlot,
                    race,
                    raceProfile.Body,
                    heightScale,
                    raceProfile.WidthScale);
                continue;
            }

            List<(float X, float Z)> used = usedSpots[home.Index] ??= new List<(float X, float Z)>();
            (float standX, float standZ, float standYaw) = PickStandSpot(home, rng, used);
            used.Add((standX, standZ));
            residents[slot] = new StationCrowdRoamer(
                slot,
                home.Index,
                StationCrowdBehaviour.Standing,
                palette,
                scale,
                stepPhase,
                Array.Empty<StationCrowdPathPoint>(),
                0.0f,
                0.0f,
                0.0f,
                standX,
                home.FloorY,
                standZ,
                standYaw,
                home.Level,
                populationSlot,
                race,
                raceProfile.Body,
                heightScale,
                raceProfile.WidthScale);
        }

        return new StationCrowdRoamPlan(
            scheme,
            worldSeed,
            residents,
            areas.ToArray(),
            neighbours,
            areaIds,
            populationSlots,
            raceShares,
            levelCount);
    }

    private const float StandSpacing = 0.8f;

    private static int WeightFor(HubAreaKind kind) => kind switch
    {
        HubAreaKind.Hall => 40,
        HubAreaKind.Room => 12,
        HubAreaKind.Corridor => 5,
        HubAreaKind.Gallery => 6,
        _ => 3,
    };

    private static float WalkProbability(HubAreaKind kind) => kind switch
    {
        HubAreaKind.Hall => 0.72f,
        HubAreaKind.Corridor => 0.95f,
        HubAreaKind.Room => 0.55f,
        HubAreaKind.Gallery => 0.70f,
        _ => 0.92f,
    };

    private static int CountLevels(List<StationCrowdRoamArea> areas)
    {
        int max = 0;
        for (int i = 0; i < areas.Count; i++)
        {
            max = Math.Max(max, areas[i].Level);
        }

        return areas.Count == 0 ? 0 : max + 1;
    }

    private static int[][] BuildNeighbours(HubAsBuiltScheme scheme, Dictionary<string, int> areaIds, int areaCount)
    {
        var neighbours = new List<int>[areaCount];
        for (int i = 0; i < areaCount; i++)
        {
            neighbours[i] = new List<int>(4);
        }

        for (int i = 0; i < scheme.Passages.Count; i++)
        {
            HubPassageSpec passage = scheme.Passages[i];
            if (!areaIds.TryGetValue(passage.FromAreaId, out int a)
                || !areaIds.TryGetValue(passage.ToAreaId, out int b)
                || a == b)
            {
                continue;
            }

            if (!neighbours[a].Contains(b))
            {
                neighbours[a].Add(b);
            }

            if (!neighbours[b].Contains(a))
            {
                neighbours[b].Add(a);
            }
        }

        var result = new int[areaCount][];
        for (int i = 0; i < areaCount; i++)
        {
            neighbours[i].Sort();
            result[i] = neighbours[i].ToArray();
        }

        return result;
    }

    /// <summary>
    /// Детерминированно раскладывает жителей по зонам: каждая зона получает минимум одного
    /// жителя при достаточной плотности, остаток распределяется по весам (метод наибольших остатков).
    /// </summary>
    private static int[] Allocate(int count, List<StationCrowdRoamArea> areas)
    {
        int n = areas.Count;
        var result = new int[n];
        int minimum = count >= n ? 1 : 0;
        long totalWeight = 0;
        for (int i = 0; i < n; i++)
        {
            result[i] = minimum;
            totalWeight += Math.Max(1, areas[i].Weight);
        }

        int pool = count - (minimum * n);
        if (pool <= 0)
        {
            if (count < n)
            {
                // Плотность меньше числа зон: самые весомые зоны получают по одному жителю.
                var order = new int[n];
                for (int i = 0; i < n; i++)
                {
                    order[i] = i;
                }

                Array.Sort(order, (a, b) =>
                {
                    int byWeight = areas[b].Weight.CompareTo(areas[a].Weight);
                    return byWeight != 0 ? byWeight : a.CompareTo(b);
                });
                for (int i = 0; i < count; i++)
                {
                    result[order[i]] = 1;
                }
            }

            return result;
        }

        var remainders = new long[n];
        int assigned = 0;
        for (int i = 0; i < n; i++)
        {
            long scaled = (long)pool * Math.Max(1, areas[i].Weight);
            result[i] += (int)(scaled / totalWeight);
            remainders[i] = scaled % totalWeight;
            assigned += (int)(scaled / totalWeight);
        }

        int left = pool - assigned;
        while (left > 0)
        {
            int best = -1;
            for (int i = 0; i < n; i++)
            {
                if (best < 0 || remainders[i] > remainders[best]
                    || (remainders[i] == remainders[best] && i < best))
                {
                    best = i;
                }
            }

            if (best < 0)
            {
                break;
            }

            result[best]++;
            remainders[best] -= totalWeight;
            left--;
        }

        return result;
    }

    private static StationCrowdPathPoint[] BuildPath(
        HubAsBuiltScheme scheme,
        List<StationCrowdRoamArea> areas,
        Dictionary<string, int> areaIds,
        int[][] neighbours,
        StationCrowdRoamArea home,
        DeterministicRandom rng)
    {
        int destination = PickDestination(areas, neighbours, home, rng);
        if (destination < 0)
        {
            return LocalLoop(home, rng);
        }

        List<string> route = scheme.Route(home.AreaId, areas[destination].AreaId);
        if (route.Count < 2)
        {
            return LocalLoop(home, rng);
        }

        var points = new List<StationCrowdPathPoint>(route.Count * 2);
        (float startX, float startZ) = InteriorPoint(home, rng, 0.45f);
        points.Add(new StationCrowdPathPoint(home.Index, startX, home.FloorY, startZ, home.Level));
        for (int i = 1; i < route.Count; i++)
        {
            HubAreaSpec? fromSpec = scheme.FindArea(route[i - 1]);
            HubAreaSpec? toSpec = scheme.FindArea(route[i]);
            if (fromSpec is null || toSpec is null || fromSpec.IsSecret || toSpec.IsSecret)
            {
                return LocalLoop(home, rng);
            }

            if (!areaIds.TryGetValue(fromSpec.AreaId, out int fromIndex)
                || !areaIds.TryGetValue(toSpec.AreaId, out int toIndex))
            {
                return LocalLoop(home, rng);
            }

            HubPassageSpec? passage = scheme.FindPassage(fromSpec.AreaId, toSpec.AreaId);
            if (passage is null)
            {
                return LocalLoop(home, rng);
            }

            if (passage.IsLift)
            {
                points.Add(new StationCrowdPathPoint(fromIndex, passage.CenterX, fromSpec.FloorY, passage.CenterZ, fromSpec.Level));
                points.Add(new StationCrowdPathPoint(toIndex, passage.CenterX, toSpec.FloorY, passage.CenterZ, toSpec.Level));
            }
            else
            {
                points.Add(new StationCrowdPathPoint(fromIndex, passage.CenterX, passage.FloorY, passage.CenterZ, fromSpec.Level));
                (float x, float z) = InteriorPoint(areas[toIndex], rng, 0.45f);
                points.Add(new StationCrowdPathPoint(toIndex, x, toSpec.FloorY, z, toSpec.Level));
            }
        }

        return Dedupe(points);
    }

    private static int PickDestination(
        List<StationCrowdRoamArea> areas,
        int[][] neighbours,
        StationCrowdRoamArea home,
        DeterministicRandom rng)
    {
        if (areas.Count <= 1)
        {
            return -1;
        }

        bool hasOtherLevel = false;
        for (int i = 0; i < areas.Count; i++)
        {
            if (areas[i].Level != home.Level)
            {
                hasOtherLevel = true;
                break;
            }
        }

        bool wantOtherLevel = hasOtherLevel && rng.NextFloat() < 0.35f;
        int total = 0;
        for (int i = 0; i < areas.Count; i++)
        {
            if (i == home.Index || (wantOtherLevel && areas[i].Level == home.Level))
            {
                continue;
            }

            total += Math.Max(1, areas[i].Weight);
        }

        if (total <= 0)
        {
            return -1;
        }

        int roll = rng.NextInt(total);
        int cumulative = 0;
        for (int i = 0; i < areas.Count; i++)
        {
            if (i == home.Index || (wantOtherLevel && areas[i].Level == home.Level))
            {
                continue;
            }

            cumulative += Math.Max(1, areas[i].Weight);
            if (roll < cumulative)
            {
                return i;
            }
        }

        // Детерминированный запас: любая соседняя зона, чтобы житель не стоял на месте.
        IReadOnlyList<int> next = neighbours[home.Index];
        return next.Count > 0 ? next[0] : -1;
    }

    private static StationCrowdPathPoint[] LocalLoop(StationCrowdRoamArea area, DeterministicRandom rng)
    {
        var points = new List<StationCrowdPathPoint>(4);
        (float ax, float az) = InteriorPoint(area, rng, 0.6f);
        (float bx, float bz) = InteriorPoint(area, rng, 0.6f);
        (float cx, float cz) = InteriorPoint(area, rng, 0.6f);
        points.Add(new StationCrowdPathPoint(area.Index, ax, area.FloorY, az, area.Level));
        points.Add(new StationCrowdPathPoint(area.Index, bx, area.FloorY, bz, area.Level));
        points.Add(new StationCrowdPathPoint(area.Index, cx, area.FloorY, cz, area.Level));
        points.Add(new StationCrowdPathPoint(area.Index, ax, area.FloorY, az, area.Level));
        return Dedupe(points);
    }

    private static StationCrowdPathPoint[] Dedupe(List<StationCrowdPathPoint> points)
    {
        var result = new List<StationCrowdPathPoint>(points.Count);
        for (int i = 0; i < points.Count; i++)
        {
            StationCrowdPathPoint point = points[i];
            if (result.Count > 0)
            {
                StationCrowdPathPoint last = result[^1];
                float dx = point.X - last.X;
                float dy = point.Y - last.Y;
                float dz = point.Z - last.Z;
                if ((dx * dx) + (dy * dy) + (dz * dz) < 0.0025f)
                {
                    continue;
                }
            }

            result.Add(point);
        }

        return result.ToArray();
    }

    private static float PathLength(StationCrowdPathPoint[] path)
    {
        float total = 0.0f;
        for (int i = 0; i < path.Length - 1; i++)
        {
            float dx = path[i + 1].X - path[i].X;
            float dy = path[i + 1].Y - path[i].Y;
            float dz = path[i + 1].Z - path[i].Z;
            total += MathF.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
        }

        return total;
    }

    private static (float X, float Z) InteriorPoint(StationCrowdRoamArea area, DeterministicRandom rng, float margin)
    {
        float halfWidth = (area.MaxX - area.MinX) * 0.5f;
        float halfDepth = (area.MaxZ - area.MinZ) * 0.5f;
        float safe = MathF.Min(margin, MathF.Max(0.05f, MathF.Min(halfWidth, halfDepth) * 0.5f));
        return area.Clamp(
            rng.NextFloat(area.MinX + safe, area.MaxX - safe),
            rng.NextFloat(area.MinZ + safe, area.MaxZ - safe),
            safe);
    }

    private static (float X, float Z, float Yaw) PickStandSpot(
        StationCrowdRoamArea area,
        DeterministicRandom rng,
        List<(float X, float Z)> used)
    {
        for (int attempt = 0; attempt < 12; attempt++)
        {
            (float x, float z) = InteriorPoint(area, rng, 0.5f);
            if (area.IsLegacy && StationCrowdCatalog.IsKeepout(x, z))
            {
                continue;
            }

            if (IsStandSpotFree(used, x, z))
            {
                return (x, z, rng.NextFloat(-MathF.PI, MathF.PI));
            }
        }

        // Свободная точка детерминированной сеткой: толпа не слипается в одну модель.
        float spacing = StandSpacing;
        for (float z = area.MinZ + 0.5f; z <= area.MaxZ - 0.5f; z += spacing)
        {
            for (float x = area.MinX + 0.5f; x <= area.MaxX - 0.5f; x += spacing)
            {
                if ((!area.IsLegacy || !StationCrowdCatalog.IsKeepout(x, z)) && IsStandSpotFree(used, x, z))
                {
                    return (x, z, rng.NextFloat(-MathF.PI, MathF.PI));
                }
            }
        }

        return ((area.MinX + area.MaxX) * 0.5f, (area.MinZ + area.MaxZ) * 0.5f, 0.0f);
    }

    private static bool IsStandSpotFree(List<(float X, float Z)> used, float x, float z)
    {
        for (int i = 0; i < used.Count; i++)
        {
            float dx = used[i].X - x;
            float dz = used[i].Z - z;
            if ((dx * dx) + (dz * dz) < StandSpacing * StandSpacing)
            {
                return false;
            }
        }

        return true;
    }

    private static IReadOnlyList<StationCrowdRaceShare> SharesFromPopulation(PopulationPlan population)
    {
        var shares = new List<StationCrowdRaceShare>(population.Races.Count);
        for (int i = 0; i < population.Races.Count; i++)
        {
            PopulationRaceShare race = population.Races[i];
            if (race.SharePermille > 0)
            {
                shares.Add(new StationCrowdRaceShare(race.Archetype, race.SharePermille));
            }
        }

        return shares.Count > 0 ? shares : StationCrowdRaceCatalog.DefaultShares;
    }

    private static RaceArchetype PickRace(IReadOnlyList<StationCrowdRaceShare> shares, DeterministicRandom rng)
    {
        if (shares.Count == 0)
        {
            return RaceArchetype.Human;
        }

        int total = 0;
        for (int i = 0; i < shares.Count; i++)
        {
            total += Math.Max(0, shares[i].SharePermille);
        }

        if (total <= 0)
        {
            return shares[0].Race;
        }

        int roll = rng.NextInt(total);
        int cumulative = 0;
        for (int i = 0; i < shares.Count; i++)
        {
            cumulative += Math.Max(0, shares[i].SharePermille);
            if (roll < cumulative)
            {
                return shares[i].Race;
            }
        }

        return shares[^1].Race;
    }
}