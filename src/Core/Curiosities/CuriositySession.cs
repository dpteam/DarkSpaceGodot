using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Curiosities;

/// <summary>Фильтр отображения диковинок на карте системы.</summary>
public enum CuriosityMapFilter
{
    /// <summary>Показывать все диковинки системы.</summary>
    All = 0,

    /// <summary>Только космические аномальные объекты.</summary>
    SpaceObjects = 1,

    /// <summary>Только аномальные планеты.</summary>
    PlanetAnomalies = 2,

    /// <summary>Только ещё не открытые/не просканированные диковинки.</summary>
    Undiscovered = 3,
}

/// <summary>Диковинка с вычисленной позицией и дистанцией до корабля.</summary>
/// <param name="Instance">Экземпляр диковинки.</param>
/// <param name="Position">Позиция в инерциальной системе, AU.</param>
/// <param name="DistanceAu">Дистанция от корабля, AU.</param>
/// <param name="Discovered">Открыта ли диковинка в журнале сессии.</param>
public readonly record struct CuriosityDistance(
    CuriosityInstance Instance,
    Vector3D Position,
    double DistanceAu,
    bool Discovered);

/// <summary>Исход попытки сканирования диковинки.</summary>
public enum CuriosityScanOutcomeKind
{
    /// <summary>В радиусе сканирования нет подходящей диковинки.</summary>
    NoTargetInRange = 0,

    /// <summary>Диковинка открыта впервые.</summary>
    Discovered = 1,

    /// <summary>Диковинка уже была открыта; счётчик сканирований увеличен.</summary>
    Rescanned = 2,
}

/// <summary>Результат попытки сканирования диковинки из сессии.</summary>
/// <param name="Kind">Исход сканирования.</param>
/// <param name="Instance">Просканированная диковинка или <see langword="null"/>.</param>
/// <param name="Result">Результат журнала (награда/текст) или <see langword="null"/>.</param>
/// <param name="DistanceAu">Дистанция до диковинки в момент сканирования, AU.</param>
public sealed record CuriosityScanOutcome(
    CuriosityScanOutcomeKind Kind,
    CuriosityInstance? Instance,
    CuriosityScanResult? Result,
    double DistanceAu)
{
    /// <summary>Истина, если это первое открытие диковинки.</summary>
    public bool IsNewDiscovery => Kind == CuriosityScanOutcomeKind.Discovered;

    /// <summary>Пустой исход «в радиусе никого нет».</summary>
    public static CuriosityScanOutcome NoTarget { get; } =
        new(CuriosityScanOutcomeKind.NoTargetInRange, null, null, double.PositiveInfinity);
}

/// <summary>
/// Чистая сессия диковинок: текущая система, журнал открытий и операции сканирования/сортировки.
/// </summary>
/// <remarks>
/// <para>
/// Класс не зависит от движка и часов реального времени: все операции детерминированы и
/// используют только переданные позицию корабля, игровое время и производный сид системы.
/// Генерация выполняется через <see cref="CuriosityGenerator.GenerateSystem"/>, а накопленный
/// журнал открытий хранится в <see cref="Log"/> и сериализуется в JSON через
/// <see cref="CuriosityDiscoveryLog.ToJson"/>.
/// </para>
/// <para>
/// Радиус сканирования по умолчанию — <see cref="ScanRadiusAu"/> (0,05 а.е., как зона захвата
/// станции): он достаточно мал, чтобы требовалось подлететь к находке, и не зависит от
/// дальности бортового сканера 45 а.е.
/// </para>
/// </remarks>
public sealed class CuriositySession
{
    /// <summary>Радиус сканирования диковинки по умолчанию, AU.</summary>
    public const double ScanRadiusAu = 0.05;

    private readonly List<CuriosityInstance> _system = new();
    private bool _hasWorld;
    private ulong _worldSeed;
    private int _galaxyIndex = -1;
    private int _systemIndex = -1;

    /// <summary>Журнал открытий и сканирований (переживает смену системы в рамках мира).</summary>
    public CuriosityDiscoveryLog Log { get; private set; } = new();

    /// <summary>Задан ли мировой сид сессии.</summary>
    public bool HasWorld => _hasWorld;

    /// <summary>Мировой сид текущей сессии.</summary>
    public ulong WorldSeed => _worldSeed;

    /// <summary>Индекс галактики загруженной системы (или −1).</summary>
    public int GalaxyIndex => _galaxyIndex;

    /// <summary>Индекс загруженной системы (или −1).</summary>
    public int SystemIndex => _systemIndex;

    /// <summary>Диковинки загруженной системы в порядке <see cref="CuriosityGenerator.GenerateSystem"/>.</summary>
    public IReadOnlyList<CuriosityInstance> Curiosities => _system;

    /// <summary>Число диковинок в загруженной системе.</summary>
    public int Count => _system.Count;

    /// <summary>Полностью сбрасывает сессию: журнал и загруженную систему.</summary>
    public void Reset()
    {
        _system.Clear();
        _hasWorld = false;
        _worldSeed = 0UL;
        _galaxyIndex = -1;
        _systemIndex = -1;
        Log = new CuriosityDiscoveryLog();
    }

    /// <summary>Сбрасывает журнал и систему и задаёт новый мировой сид.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    public void Reset(ulong worldSeed)
    {
        Reset();
        _hasWorld = true;
        _worldSeed = worldSeed;
    }

    /// <summary>
    /// Загружает (или пересчитывает) диковинки системы. Журнал открытий сохраняется,
    /// если мировой сид не изменился; при смене сида мира журнал сбрасывается.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (0–255).</param>
    /// <param name="systemIndex">Индекс системы внутри галактики.</param>
    /// <param name="config">Настройки редкости/лимитов; <see langword="null"/> — значения по умолчанию.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы вне диапазона или конфигурация некорректна.</exception>
    public void LoadSystem(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        CuriosityGenerationConfig? config = null)
    {
        if (_hasWorld && _worldSeed != worldSeed)
        {
            Reset();
        }

        // Сначала считаем список (он может бросить исключение), затем меняем состояние сессии.
        IReadOnlyList<CuriosityInstance> generated =
            CuriosityGenerator.GenerateSystem(worldSeed, galaxyIndex, systemIndex, config);
        _system.Clear();
        for (int i = 0; i < generated.Count; i++)
        {
            _system.Add(generated[i]);
        }

        _hasWorld = true;
        _worldSeed = worldSeed;
        _galaxyIndex = galaxyIndex;
        _systemIndex = systemIndex;
    }

    /// <summary>Открыта ли диковинка с заданным идентификатором.</summary>
    /// <param name="curiosityId">Идентификатор экземпляра.</param>
    public bool IsDiscovered(ulong curiosityId) => Log.IsDiscovered(curiosityId);

    /// <summary>Возвращает диковинку по идентификатору среди загруженной системы или <see langword="null"/>.</summary>
    /// <param name="curiosityId">Идентификатор экземпляра.</param>
    public CuriosityInstance? FindById(ulong curiosityId)
    {
        for (int i = 0; i < _system.Count; i++)
        {
            if (_system[i].Id == curiosityId)
            {
                return _system[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает аномалию планеты-хозяина по индексу тела или <see langword="null"/>.</summary>
    /// <param name="bodyIndex">Индекс планеты в системе.</param>
    public CuriosityInstance? FindHostAnomaly(int bodyIndex)
    {
        for (int i = 0; i < _system.Count; i++)
        {
            CuriosityInstance item = _system[i];
            if (item.Kind == CuriosityKind.PlanetAnomaly && item.HostBodyIndex == bodyIndex)
            {
                return item;
            }
        }

        return null;
    }

    /// <summary>
    /// Вычисляет позицию диковинки в инерциальной системе на заданное время.
    /// Для аномальных планет требуется список позиций планет-хозяев (<paramref name="bodyPositions"/>).
    /// </summary>
    /// <param name="instance">Экземпляр диковинки.</param>
    /// <param name="timeSeconds">Игровое время, с (конечное и неотрицательное).</param>
    /// <param name="bodyPositions">Позиции планет системы по индексам, AU (может быть <see langword="null"/>, если планет-аномалий нет).</param>
    /// <returns>Позиция в инерциальной системе, AU.</returns>
    /// <exception cref="ArgumentNullException">Если для аномалии планеты не передан список позиций.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если время или индекс планеты-хозяина некорректны.</exception>
    public Vector3D PositionOf(
        CuriosityInstance instance,
        double timeSeconds,
        IReadOnlyList<Vector3D>? bodyPositions = null)
    {
        ArgumentNullException.ThrowIfNull(instance);
        if (instance.Anchor == CuriosityAnchor.PlanetBody)
        {
            if (bodyPositions is null)
            {
                throw new ArgumentNullException(
                    nameof(bodyPositions),
                    "Для позиции аномалии планеты нужны позиции планет-хозяев.");
            }

            if (instance.HostBodyIndex < 0 || instance.HostBodyIndex >= bodyPositions.Count)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(bodyPositions),
                    instance.HostBodyIndex,
                    "Индекс планеты-хозяина вне переданного списка позиций.");
            }

            return instance.PositionAt(timeSeconds, bodyPositions[instance.HostBodyIndex]);
        }

        return instance.PositionAt(timeSeconds);
    }

    /// <summary>
    /// Фильтрует диковинки по режиму карты, сохраняя исходный порядок.
    /// </summary>
    /// <param name="items">Исходный список диковинок.</param>
    /// <param name="log">Журнал открытий для фильтра <see cref="CuriosityMapFilter.Undiscovered"/>.</param>
    /// <param name="filter">Режим фильтра.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="items"/> или <paramref name="log"/> равны <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если режим фильтра неизвестен.</exception>
    public static IReadOnlyList<CuriosityInstance> ApplyFilter(
        IReadOnlyList<CuriosityInstance> items,
        CuriosityDiscoveryLog log,
        CuriosityMapFilter filter)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(log);
        RequireFilter(filter);
        var result = new List<CuriosityInstance>(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            CuriosityInstance item = items[i];
            if (MatchesFilter(item, log, filter))
            {
                result.Add(item);
            }
        }

        return result;
    }

    /// <summary>Проверяет, проходит ли диковинка фильтр карты.</summary>
    /// <param name="item">Экземпляр диковинки.</param>
    /// <param name="log">Журнал открытий (может быть <see langword="null"/> — тогда всё считается неоткрытым).</param>
    /// <param name="filter">Режим фильтра.</param>
    /// <returns>Истина, если диковинку нужно показывать при данном фильтре.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="item"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если режим фильтра неизвестен.</exception>
    public static bool MatchesFilter(CuriosityInstance item, CuriosityDiscoveryLog? log, CuriosityMapFilter filter)
    {
        ArgumentNullException.ThrowIfNull(item);
        RequireFilter(filter);
        return filter switch
        {
            CuriosityMapFilter.All => true,
            CuriosityMapFilter.SpaceObjects => item.Kind == CuriosityKind.SpaceObject,
            CuriosityMapFilter.PlanetAnomalies => item.Kind == CuriosityKind.PlanetAnomaly,
            CuriosityMapFilter.Undiscovered => log is null || !log.IsDiscovered(item.Id),
            _ => false,
        };
    }

    private static void RequireFilter(CuriosityMapFilter filter)
    {
        if (!Enum.IsDefined(typeof(CuriosityMapFilter), filter))
        {
            throw new ArgumentOutOfRangeException(nameof(filter), filter, "Неизвестный фильтр карты диковинок.");
        }
    }

    /// <summary>
    /// Возвращает диковинки загруженной системы, прошедшие фильтр, отсортированные по дистанции
    /// до корабля (при равенстве — по возрастанию <see cref="CuriosityInstance.Id"/>).
    /// </summary>
    /// <param name="shipPosition">Позиция корабля, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <param name="bodyPositions">Позиции планет системы, AU (нужны при наличии планет-аномалий).</param>
    /// <param name="filter">Режим фильтра карты.</param>
    /// <exception cref="ArgumentNullException">Если для аномалии планеты не передан список позиций.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если время, позиции или фильтр некорректны.</exception>
    public IReadOnlyList<CuriosityDistance> RankByDistance(
        Vector3D shipPosition,
        double timeSeconds,
        IReadOnlyList<Vector3D>? bodyPositions = null,
        CuriosityMapFilter filter = CuriosityMapFilter.All)
    {
        IReadOnlyList<CuriosityInstance> filtered = ApplyFilter(_system, Log, filter);
        var ranked = new List<CuriosityDistance>(filtered.Count);
        for (int i = 0; i < filtered.Count; i++)
        {
            CuriosityInstance item = filtered[i];
            Vector3D position = PositionOf(item, timeSeconds, bodyPositions);
            double distance = (position - shipPosition).Length;
            ranked.Add(new CuriosityDistance(item, position, distance, Log.IsDiscovered(item.Id)));
        }

        ranked.Sort(CompareByDistance);
        return ranked;
    }

    /// <summary>
    /// Находит ближайшую диковинку в радиусе сканирования; неоткрытые имеют приоритет над
    /// уже открытыми, чтобы повторное нажатие не мешало открыть новую находку.
    /// </summary>
    /// <param name="shipPosition">Позиция корабля, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    /// <param name="bodyPositions">Позиции планет системы, AU.</param>
    /// <param name="scanRadiusAu">Радиус сканирования, AU (положительный и конечный).</param>
    /// <returns>Кандидат на сканирование или <see langword="null"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если радиус сканирования некорректен.</exception>
    public CuriosityDistance? FindScanCandidate(
        Vector3D shipPosition,
        double timeSeconds,
        IReadOnlyList<Vector3D>? bodyPositions = null,
        double scanRadiusAu = ScanRadiusAu)
    {
        RequireScanRadius(scanRadiusAu);
        CuriosityDistance? best = null;
        for (int i = 0; i < _system.Count; i++)
        {
            CuriosityDistance candidate = BuildDistance(_system[i], shipPosition, timeSeconds, bodyPositions);
            if (candidate.DistanceAu > scanRadiusAu)
            {
                continue;
            }

            if (best is null || CompareScanCandidates(candidate, best.Value) < 0)
            {
                best = candidate;
            }
        }

        return best;
    }

    /// <summary>
    /// Сканирует ближайшую подходящую диковинку в радиусе и записывает результат в журнал.
    /// </summary>
    /// <param name="shipPosition">Позиция корабля, AU.</param>
    /// <param name="simTime">Игровое время, с (неотрицательное).</param>
    /// <param name="bodyPositions">Позиции планет системы, AU.</param>
    /// <param name="scanRadiusAu">Радиус сканирования, AU (положительный и конечный).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если радиус сканирования некорректен.</exception>
    public CuriosityScanOutcome TryScanNearest(
        Vector3D shipPosition,
        double simTime,
        IReadOnlyList<Vector3D>? bodyPositions = null,
        double scanRadiusAu = ScanRadiusAu)
    {
        CuriosityDistance? candidate = FindScanCandidate(shipPosition, simTime, bodyPositions, scanRadiusAu);
        if (candidate is not { } target)
        {
            return CuriosityScanOutcome.NoTarget;
        }

        return ScanResolved(target, simTime);
    }

    /// <summary>
    /// Сканирует конкретную диковинку, если она находится в радиусе сканирования.
    /// </summary>
    /// <param name="instance">Экземпляр диковинки.</param>
    /// <param name="shipPosition">Позиция корабля, AU.</param>
    /// <param name="simTime">Игровое время, с (неотрицательное).</param>
    /// <param name="bodyPositions">Позиции планет системы, AU.</param>
    /// <param name="scanRadiusAu">Радиус сканирования, AU (положительный и конечный).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="instance"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если радиус сканирования некорректен.</exception>
    public CuriosityScanOutcome TryScan(
        CuriosityInstance instance,
        Vector3D shipPosition,
        double simTime,
        IReadOnlyList<Vector3D>? bodyPositions = null,
        double scanRadiusAu = ScanRadiusAu)
    {
        ArgumentNullException.ThrowIfNull(instance);
        RequireScanRadius(scanRadiusAu);
        CuriosityInstance? known = FindById(instance.Id);
        CuriosityInstance resolved = known ?? instance;
        CuriosityDistance target = BuildDistance(resolved, shipPosition, simTime, bodyPositions);
        if (target.DistanceAu > scanRadiusAu)
        {
            return CuriosityScanOutcome.NoTarget;
        }

        return ScanResolved(target, simTime);
    }

    /// <summary>Сериализует журнал открытий сессии в детерминированный JSON.</summary>
    public string ExportJson() => Log.ToJson();

    /// <summary>
    /// Восстанавливает сессию из JSON журнала открытий и заново строит диковинки системы по сиду.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="json">JSON журнала, полученный из <see cref="ExportJson"/>.</param>
    /// <param name="config">Настройки генерации; <see langword="null"/> — значения по умолчанию.</param>
    /// <returns>Сессия с восстановленным журналом и загруженной системой.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="System.IO.InvalidDataException">Если JSON журнала повреждён или несовместим.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы системы некорректны.</exception>
    public static CuriositySession FromJson(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        string json,
        CuriosityGenerationConfig? config = null)
    {
        CuriosityDiscoveryLog log = CuriosityDiscoveryLog.FromJson(json);
        var session = new CuriositySession { Log = log };
        session.LoadSystem(worldSeed, galaxyIndex, systemIndex, config);
        return session;
    }

    /// <summary>Преобразует игровое время в неотрицательную целую секунду журнала.</summary>
    /// <param name="simTime">Игровое время, с.</param>
    public static long GameSecond(double simTime)
    {
        if (!double.IsFinite(simTime) || simTime <= 0.0)
        {
            return 0L;
        }

        double rounded = Math.Floor(simTime);
        return rounded >= long.MaxValue ? long.MaxValue : (long)rounded;
    }

    private CuriosityScanOutcome ScanResolved(CuriosityDistance target, double simTime)
    {
        long second = GameSecond(simTime);
        CuriosityScanResult result = Log.RecordScan(target.Instance, second);
        CuriosityScanOutcomeKind kind = result.IsNewDiscovery
            ? CuriosityScanOutcomeKind.Discovered
            : CuriosityScanOutcomeKind.Rescanned;
        return new CuriosityScanOutcome(kind, target.Instance, result, target.DistanceAu);
    }

    private CuriosityDistance BuildDistance(
        CuriosityInstance item,
        Vector3D shipPosition,
        double timeSeconds,
        IReadOnlyList<Vector3D>? bodyPositions)
    {
        Vector3D position = PositionOf(item, timeSeconds, bodyPositions);
        double distance = (position - shipPosition).Length;
        return new CuriosityDistance(item, position, distance, Log.IsDiscovered(item.Id));
    }

    private static int CompareByDistance(CuriosityDistance a, CuriosityDistance b)
    {
        int byDistance = a.DistanceAu.CompareTo(b.DistanceAu);
        return byDistance != 0 ? byDistance : a.Instance.Id.CompareTo(b.Instance.Id);
    }

    private static int CompareScanCandidates(CuriosityDistance a, CuriosityDistance b)
    {
        // Неоткрытые находки важнее уже открытых, затем — ближайшая, затем стабильный Id.
        int byDiscovered = (a.Discovered ? 1 : 0).CompareTo(b.Discovered ? 1 : 0);
        if (byDiscovered != 0)
        {
            return byDiscovered;
        }

        return CompareByDistance(a, b);
    }

    private static void RequireScanRadius(double scanRadiusAu)
    {
        if (!double.IsFinite(scanRadiusAu) || scanRadiusAu <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(scanRadiusAu),
                scanRadiusAu,
                "Радиус сканирования должен быть положительным и конечным.");
        }
    }
}
