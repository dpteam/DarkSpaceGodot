using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Economy;

namespace DarkSpace.Core.ALife;

/// <summary>Тип абстрактного потока трафика.</summary>
public enum TrafficFlowKind
{
    /// <summary>Торговый грузовой поток (товар QQ23).</summary>
    Goods = 0,

    /// <summary>Срочный курьерский грузовой поток (товар QQ23).</summary>
    Courier = 1,

    /// <summary>Патрули/полиция (без груза).</summary>
    Patrol = 2,

    /// <summary>Пиратские группы/рейды (без груза).</summary>
    Pirate = 3,

    /// <summary>Паломники (без груза).</summary>
    Pilgrim = 4,

    /// <summary>Беженцы/гуманитарный поток (без груза).</summary>
    Refugee = 5,
}

/// <summary>Публичное описание маршрута/потока трафика (снимок, только чтение).</summary>
/// <param name="RouteId">Детерминированный идентификатор маршрута.</param>
/// <param name="From">Система-источник.</param>
/// <param name="To">Система-назначение.</param>
/// <param name="CommodityId">Товар QQ23 (0..16) или −1 для потоков без груза.</param>
/// <param name="Kind">Тип потока.</param>
/// <param name="CapacityPerStep">Максимальная пропускная способность за шаг трафика, единицы/корабли.</param>
/// <param name="TransitSteps">Время в пути в шагах трафика.</param>
/// <param name="TransitSeconds">Время в пути в игровых секундах.</param>
/// <param name="RiskPermille">Базовый риск маршрута, permille.</param>
/// <param name="EffectiveRiskPermille">Риск на последнем шаге с детерминированным шумом, permille.</param>
/// <param name="FlowPerStep">Фактический поток на последнем шаге (единицы товара или корабли).</param>
/// <param name="ShipsPerStep">Абстрактных кораблей на последнем шаге.</param>
/// <param name="ShipsPerDay">Оценка кораблей за экономические сутки (20 шагов).</param>
/// <param name="Active">Активен ли маршрут.</param>
/// <param name="LastUpdatedSecond">Секунда последнего обновления.</param>
/// <param name="TotalDispatchedUnits">Отправлено груза за всё время, единицы.</param>
/// <param name="TotalDeliveredUnits">Доставлено груза за всё время, единицы.</param>
/// <param name="TotalLostUnits">Потеряно груза (риск/переполнение), единицы.</param>
/// <param name="TotalDispatchedShips">Отправлено абстрактных кораблей за всё время.</param>
/// <param name="TotalDeliveredShips">Доставлено абстрактных кораблей за всё время.</param>
/// <param name="TotalLostShips">Потеряно кораблей за всё время.</param>
public sealed record TrafficFlow(
    ulong RouteId,
    SystemKey From,
    SystemKey To,
    int CommodityId,
    TrafficFlowKind Kind,
    int CapacityPerStep,
    int TransitSteps,
    int TransitSeconds,
    int RiskPermille,
    int EffectiveRiskPermille,
    int FlowPerStep,
    int ShipsPerStep,
    int ShipsPerDay,
    bool Active,
    long LastUpdatedSecond,
    long TotalDispatchedUnits,
    long TotalDeliveredUnits,
    long TotalLostUnits,
    long TotalDispatchedShips,
    long TotalDeliveredShips,
    long TotalLostShips);

/// <summary>Публичное описание отправления в пути (снимок, только чтение).</summary>
/// <param name="ShipmentId">Детерминированный идентификатор отправления.</param>
/// <param name="RouteId">Маршрут отправления.</param>
/// <param name="From">Система-источник.</param>
/// <param name="To">Система-назначение.</param>
/// <param name="CommodityId">Товар QQ23 или −1 для потока без груза.</param>
/// <param name="Kind">Тип потока.</param>
/// <param name="Units">Груз в пути, единицы.</param>
/// <param name="Ships">Абстрактные корабли в пути.</param>
/// <param name="DispatchSecond">Секунда отправления.</param>
/// <param name="ArrivalSecond">Секунда прибытия.</param>
public sealed record TrafficShipment(
    ulong ShipmentId,
    ulong RouteId,
    SystemKey From,
    SystemKey To,
    int CommodityId,
    TrafficFlowKind Kind,
    int Units,
    int Ships,
    long DispatchSecond,
    long ArrivalSecond);

/// <summary>Снимок узла-системы трафик-леджера (только чтение, копия массивов).</summary>
public sealed class TrafficSystemSnapshot
{
    /// <summary>Ключ системы.</summary>
    public SystemKey Key { get; init; }

    /// <summary>Имя системы.</summary>
    public string SystemName { get; init; } = string.Empty;

    /// <summary>Есть ли в системе станция.</summary>
    public bool HasStation { get; init; }

    /// <summary>Тип экономики.</summary>
    public EconomyType Economy { get; init; }

    /// <summary>Контролирующая фракция.</summary>
    public FactionType Faction { get; init; }

    /// <summary>Безопасность, permille.</summary>
    public int SecurityPermille { get; init; }

    /// <summary>Пиратская активность, permille.</summary>
    public int PirateHeatPermille { get; init; }

    /// <summary>Активна ли система в LOD-обновлении.</summary>
    public bool Active { get; init; }

    /// <summary>Секунда последнего шага системы.</summary>
    public long LastUpdatedSecond { get; init; }

    /// <summary>Секунда последнего пробуждения/посещения.</summary>
    public long LastVisitedSecond { get; init; }

    /// <summary>Текущий запас по 17 товарам QQ23 (копия).</summary>
    public int[] Stock { get; init; } = Array.Empty<int>();

    /// <summary>Целевой запас по 17 товарам QQ23 (копия).</summary>
    public int[] TargetStock { get; init; } = Array.Empty<int>();

    /// <summary>Отклонение запаса от цели по товарам, permille (положительное — дефицит).</summary>
    public int[] DeviationPermille { get; init; } = Array.Empty<int>();

    /// <summary>Избыток запаса выше цели по товарам, единицы.</summary>
    public int[] SurplusUnits { get; init; } = Array.Empty<int>();

    /// <summary>Дефицит запаса ниже цели по товарам, единицы.</summary>
    public int[] DeficitUnits { get; init; } = Array.Empty<int>();

    /// <summary>Сколько отправлений ушло из системы.</summary>
    public long ShipmentsDeparted { get; init; }

    /// <summary>Сколько отправлений прибыло в систему.</summary>
    public long ShipmentsArrived { get; init; }

    /// <summary>Сколько абстрактных кораблей ушло из системы.</summary>
    public long ShipsDeparted { get; init; }

    /// <summary>Сколько абстрактных кораблей прибыло в систему.</summary>
    public long ShipsArrived { get; init; }
}

/// <summary>Снимок трафик-леджера для UI/рынка/тестов (только чтение).</summary>
public sealed class TrafficLedgerSnapshot
{
    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Версия контента.</summary>
    public int ContentVersion { get; init; }

    /// <summary>Версия правил.</summary>
    public int RulesetVersion { get; init; }

    /// <summary>Секунда, до которой обработаны события леджера.</summary>
    public long LastSecond { get; init; }

    /// <summary>Системы в порядке возрастания упакованного ключа.</summary>
    public TrafficSystemSnapshot[] Systems { get; init; } = Array.Empty<TrafficSystemSnapshot>();

    /// <summary>Потоки в порядке возрастания RouteId.</summary>
    public TrafficFlow[] Flows { get; init; } = Array.Empty<TrafficFlow>();

    /// <summary>Отправления в пути в порядке (ArrivalSecond, ShipmentId).</summary>
    public TrafficShipment[] Shipments { get; init; } = Array.Empty<TrafficShipment>();

    /// <summary>Число активных (бодрствующих) систем.</summary>
    public int ActiveSystemCount { get; init; }

    /// <summary>Число маршрутов.</summary>
    public int RouteCount { get; init; }

    /// <summary>Суммарный стартовый запас при регистрации систем, единицы.</summary>
    public long InitialStockUnits { get; init; }

    /// <summary>Текущий запас во всех узлах, единицы.</summary>
    public long StoredUnits { get; init; }

    /// <summary>Груз в пути, единицы.</summary>
    public long InTransitUnits { get; init; }

    /// <summary>Произведено в леджере за всё время, единицы.</summary>
    public long ProducedUnits { get; init; }

    /// <summary>Потреблено в леджере за всё время, единицы.</summary>
    public long ConsumedUnits { get; init; }

    /// <summary>Потеряно (риск/переполнение), единицы.</summary>
    public long LostUnits { get; init; }

    /// <summary>Потеряно абстрактных кораблей.</summary>
    public long ShipsLost { get; init; }

    /// <summary>Абстрактные корабли в пути.</summary>
    public long ShipsInTransit { get; init; }

    /// <summary>Всего шагов систем.</summary>
    public long TotalSystemSteps { get; init; }

    /// <summary>Всего доставок отправлений.</summary>
    public long TotalShipmentDeliveries { get; init; }

    /// <summary>Всего отправлений создано.</summary>
    public long TotalShipmentsDispatched { get; init; }

    /// <summary>Сколько отправлений не создано из-за лимита мест в пути.</summary>
    public long BlockedDispatches { get; init; }

    /// <summary>
    /// Невязка закона сохранения: <c>Stored + InTransit + Lost + Consumed − Initial − Produced</c>.
    /// Для корректного леджера всегда 0.
    /// </summary>
    public long ConservationResidual
        => StoredUnits + InTransitUnits + LostUnits + ConsumedUnits - InitialStockUnits - ProducedUnits;
}

/// <summary>Результат одного вызова продвижения трафик-леджера.</summary>
/// <param name="FromSecond">Секунда леджера до вызова.</param>
/// <param name="ToSecond">Секунда леджера после вызова.</param>
/// <param name="SystemSteps">Выполнено шагов систем.</param>
/// <param name="ShipmentDeliveries">Обработано прибытий отправлений.</param>
/// <param name="ShipmentsDispatched">Создано новых отправлений.</param>
/// <param name="UnitsDispatched">Отправлено груза, единицы.</param>
/// <param name="UnitsDelivered">Доставлено груза, единицы.</param>
/// <param name="UnitsLost">Потеряно груза, единицы.</param>
/// <param name="BudgetExhausted">Был ли исчерпан бюджет обновлений за вызов.</param>
public readonly record struct TrafficLedgerAdvanceResult(
    long FromSecond,
    long ToSecond,
    int SystemSteps,
    int ShipmentDeliveries,
    int ShipmentsDispatched,
    long UnitsDispatched,
    long UnitsDelivered,
    long UnitsLost,
    bool BudgetExhausted);

/// <summary>
/// Детерминированный трафик-леджер Phase 2a: агрегаты товаров/кораблей между системами.
/// </summary>
/// <remarks>
/// <para>
/// Вместо поштучных кораблей леджер хранит узлы-системы (запас/цель по 17 товарам QQ23),
/// маршруты-потоки и ограниченное число отправлений в пути. Решения принимаются по stateless-хешам
/// <see cref="ALifeSeeds"/> в домене <see cref="ALifeDomain.Traffic"/> от <see cref="RootSeed"/> и
/// целого шага времени; системные часы, системный ГПСЧ и строковые хеши не используются.
/// </para>
/// <para>
/// Закон сохранения: каждый шаг переводит товар только между счётчиками
/// <see cref="TrafficLedgerSnapshot.StoredUnits"/>, <see cref="TrafficLedgerSnapshot.InTransitUnits"/>,
/// <see cref="TrafficLedgerSnapshot.LostUnits"/>, <see cref="TrafficLedgerSnapshot.ConsumedUnits"/>,
/// <see cref="TrafficLedgerSnapshot.InitialStockUnits"/> и <see cref="TrafficLedgerSnapshot.ProducedUnits"/>;
/// невязка <see cref="TrafficLedgerSnapshot.ConservationResidual"/> всегда равна нулю.
/// </para>
/// <para>
/// LOD: обновляются только активные системы (не больше <see cref="WorldDirectorConfig.MaxActiveSystems"/>);
/// спящие не тратят шаги и при пробуждении ре-базируются на текущее время. Бюджеты за вызов
/// детерминированно откладывают работу, не меняя порядок событий и итоговый результат.
/// </para>
/// </remarks>
public sealed class TrafficLedger
{
    private const ulong PurposeBaseline = 200;
    private const ulong PurposeStock = 201;
    private const ulong PurposeSocial = 202;
    private const ulong PurposeRouteId = 203;
    private const ulong PurposeRiskNoise = 204;
    private const ulong PurposeShipmentId = 205;
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;
    private const int StepsPerEconomyDay = 20;

    private const int BaseTargetMin = 60;
    private const int BaseTargetVariation = 80;
    private const int MinTargetUnits = 20;
    private const int MaxTargetUnits = 500;
    private const int ProductionDivisor = 30;
    private const int ConsumptionDivisor = 25;
    private const int ProductionCeilingNumerator = 3;
    private const int ProductionCeilingDenominator = 2;
    private const int ProductionCeilingBonus = 5;
    private const int RiskNoiseAmplitude = 40;
    private const int MaxTransitSteps = 240;
    private const int MaxCapacityPerStep = 10_000;

    private readonly SortedDictionary<ulong, NodeState> _nodes = new();
    private readonly SortedDictionary<ulong, RouteState> _routes = new();
    private readonly SortedDictionary<ulong, ShipmentState> _shipments = new();
    private long _processedSecond;
    private long _initialStockUnits;
    private long _producedUnits;
    private long _consumedUnits;
    private long _lostUnits;
    private long _shipsLost;
    private long _inTransitUnits;
    private long _totalSystemSteps;
    private long _totalShipmentDeliveries;
    private long _totalShipmentsDispatched;
    private long _blockedDispatches;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Версия контента.</summary>
    public int ContentVersion { get; }

    /// <summary>Версия правил.</summary>
    public int RulesetVersion { get; }

    /// <summary>Корневой сид A-Life.</summary>
    public ulong RootSeed { get; }

    /// <summary>Конфигурация Phase 2a.</summary>
    public WorldDirectorConfig Config { get; }

    /// <summary>Секунда, до которой обработаны события леджера.</summary>
    public long LastSecond => _processedSecond;

    /// <summary>Число хранимых систем-узлов.</summary>
    public int SystemCount => _nodes.Count;

    /// <summary>Число маршрутов.</summary>
    public int RouteCount => _routes.Count;

    /// <summary>Число отправлений в пути.</summary>
    public int PendingShipmentCount => _shipments.Count;

    /// <summary>Число активных (бодрствующих) систем.</summary>
    public int ActiveSystemCount
    {
        get
        {
            int count = 0;
            foreach (KeyValuePair<ulong, NodeState> pair in _nodes)
            {
                if (pair.Value.Active)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Создаёт пустой детерминированный трафик-леджер.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="config">Конфигурация Phase 2a (по умолчанию <see cref="WorldDirectorConfig.Default"/>).</param>
    /// <param name="contentVersion">Версия контента (≥ 0).</param>
    /// <param name="rulesetVersion">Версия правил (≥ 0).</param>
    /// <param name="startSecond">Стартовая игровая секунда (≥ 0).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если версии/время/конфигурация некорректны.</exception>
    public TrafficLedger(
        ulong worldSeed,
        WorldDirectorConfig? config = null,
        int contentVersion = 1,
        int rulesetVersion = 1,
        long startSecond = 0)
    {
        if (contentVersion < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(contentVersion), contentVersion, "Версия контента не может быть отрицательной.");
        }

        if (rulesetVersion < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rulesetVersion), rulesetVersion, "Версия правил не может быть отрицательной.");
        }

        if (startSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(startSecond), startSecond, "Стартовое время не может быть отрицательным.");
        }

        Config = config ?? WorldDirectorConfig.Default;
        Config.Validate();
        WorldSeed = worldSeed;
        ContentVersion = contentVersion;
        RulesetVersion = rulesetVersion;
        RootSeed = ALifeSeeds.Root(worldSeed, contentVersion, rulesetVersion);
        _processedSecond = (startSecond / Config.TrafficStepSeconds) * Config.TrafficStepSeconds;
    }

    /// <summary>Есть ли система в леджере.</summary>
    public bool HasSystem(SystemKey key) => _nodes.ContainsKey(key.Pack());

    /// <summary>
    /// Регистрирует систему, выводя её статические признаки из генераторов/сида (только чтение).
    /// Для несуществующего индекса используется детерминированный fallback.
    /// </summary>
    /// <param name="key">Ключ системы.</param>
    /// <param name="active">Сделать ли систему активной (с учётом лимита активных).</param>
    /// <returns><see langword="true"/>, если система добавлена; <see langword="false"/>, если уже есть или достигнут лимит.</returns>
    public bool EnsureSystem(SystemKey key, bool active = true)
    {
        if (_nodes.ContainsKey(key.Pack()))
        {
            return false;
        }

        SystemStaticInfo info;
        try
        {
            info = ALifeSystemStatics.Describe(WorldSeed, key);
        }
        catch (ArgumentOutOfRangeException)
        {
            ulong h = ALifeSeeds.For(RootSeed, ALifeDomain.Traffic, key.Pack(), 0, PurposeBaseline, 100);
            EconomyType economy = (EconomyType)(int)(h % 6UL);
            FactionType faction = (FactionType)(int)((h >> 8) % 4UL);
            string fallbackName = string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"SYS-{key.GalaxyIndex}:{key.SystemIndex}");
            info = new SystemStaticInfo(key, fallbackName, true, economy, faction, h);
        }

        return EnsureSystem(key, info.Economy, info.Faction, info.HasStation, info.Name, active);
    }

    /// <summary>
    /// Регистрирует систему с явно заданными признаками (детерминированный baseline из сида).
    /// </summary>
    /// <param name="key">Ключ системы.</param>
    /// <param name="economy">Тип экономики.</param>
    /// <param name="faction">Контролирующая фракция.</param>
    /// <param name="hasStation">Есть ли станция.</param>
    /// <param name="systemName">Имя системы (пустое заменяется ключом).</param>
    /// <param name="active">Сделать ли систему активной.</param>
    /// <returns><see langword="true"/>, если система добавлена.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если тип экономики или фракция вне диапазона.</exception>
    public bool EnsureSystem(
        SystemKey key,
        EconomyType economy,
        FactionType faction,
        bool hasStation = true,
        string? systemName = null,
        bool active = true)
    {
        ValidateEconomy(economy);
        ValidateFaction(faction);
        if (_nodes.ContainsKey(key.Pack()))
        {
            return false;
        }

        if (_nodes.Count >= Config.MaxSystems)
        {
            return false;
        }

        NodeState node = CreateNode(key, economy, faction, hasStation, systemName, active);
        _nodes.Add(key.Pack(), node);
        _initialStockUnits += SumArray(node.Stock);
        if (active)
        {
            ActivateNode(node, key.Pack());
        }

        return true;
    }

    /// <summary>Активирует систему (или добавляет из сида) и обновляет время визита.</summary>
    /// <param name="key">Ключ системы.</param>
    /// <param name="now">Игровая секунда визита (клампится к текущему времени леджера).</param>
    /// <returns><see langword="true"/>, если система активна.</returns>
    public bool WakeSystem(SystemKey key, long now)
    {
        long effectiveNow = now < 0 ? 0 : (now > _processedSecond ? _processedSecond : now);
        if (!_nodes.TryGetValue(key.Pack(), out NodeState? node))
        {
            if (!EnsureSystem(key, active: false))
            {
                return false;
            }

            node = _nodes[key.Pack()];
        }

        node.Active = true;
        if (effectiveNow > node.LastVisitedSecond)
        {
            node.LastVisitedSecond = effectiveNow;
        }

        if (_processedSecond > node.LastUpdatedSecond)
        {
            node.LastUpdatedSecond = _processedSecond;
        }

        ActivateNode(node, key.Pack());
        return true;
    }

    /// <summary>Переводит систему в спящий режим (состояние и маршруты сохраняются).</summary>
    /// <returns><see langword="true"/>, если система существовала.</returns>
    public bool SleepSystem(SystemKey key)
    {
        if (!_nodes.TryGetValue(key.Pack(), out NodeState? node))
        {
            return false;
        }

        node.Active = false;
        return true;
    }

    /// <summary>
    /// Регистрирует детерминированный маршрут/поток между системами.
    /// </summary>
    /// <param name="from">Система-источник.</param>
    /// <param name="to">Система-назначение (не совпадает с источником).</param>
    /// <param name="commodityId">Товар QQ23 (0..16) для грузовых потоков или −1 для потоков без груза.</param>
    /// <param name="kind">Тип потока.</param>
    /// <param name="capacityPerStep">Пропускная способность за шаг (1..10 000).</param>
    /// <param name="transitSteps">Время в пути в шагах трафика (1..240).</param>
    /// <param name="riskPermille">Базовый риск 0..1000 permille.</param>
    /// <returns>Идентификатор маршрута, существующий идентификатор при дубликате или 0 при отказе/лимите.</returns>
    /// <exception cref="ArgumentException">Если источник и назначение совпадают или комбинация типа и товара некорректна.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если параметры маршрута вне допустимых границ.</exception>
    public ulong RegisterRoute(
        SystemKey from,
        SystemKey to,
        int commodityId,
        TrafficFlowKind kind,
        int capacityPerStep,
        int transitSteps,
        int riskPermille)
    {
        if (from == to)
        {
            throw new ArgumentException("Маршрут не может соединять систему саму с собой.");
        }

        if (!Enum.IsDefined(typeof(TrafficFlowKind), kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный тип потока.");
        }

        bool goods = IsGoodsKind(kind);
        if (goods)
        {
            if (commodityId < 0 || commodityId >= CommodityCatalog.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(commodityId), commodityId, "Для грузового потока нужен товар QQ23.");
            }
        }
        else if (commodityId != -1)
        {
            throw new ArgumentException("Для потока без груза CommodityId должен быть равен −1.", nameof(commodityId));
        }

        if (capacityPerStep <= 0 || capacityPerStep > MaxCapacityPerStep)
        {
            throw new ArgumentOutOfRangeException(nameof(capacityPerStep), capacityPerStep, "Некорректная пропускная способность маршрута.");
        }

        if (transitSteps < 1 || transitSteps > MaxTransitSteps)
        {
            throw new ArgumentOutOfRangeException(nameof(transitSteps), transitSteps, "Некорректное время в пути маршрута.");
        }

        if (riskPermille < 0 || riskPermille > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(riskPermille), riskPermille, "Риск маршрута должен быть в 0..1000 permille.");
        }

        if (!_nodes.ContainsKey(from.Pack()) && !EnsureSystem(from, active: true))
        {
            return 0;
        }

        if (!_nodes.ContainsKey(to.Pack()) && !EnsureSystem(to, active: true))
        {
            return 0;
        }

        ulong routeId = ComputeRouteId(from, to, commodityId, kind);
        if (_routes.TryGetValue(routeId, out RouteState? existing))
        {
            return existing.From == from
                && existing.To == to
                && existing.CommodityId == commodityId
                && existing.Kind == kind
                ? routeId
                : 0;
        }

        if (_routes.Count >= Config.MaxRoutes)
        {
            return 0;
        }

        var route = new RouteState
        {
            RouteId = routeId,
            From = from,
            To = to,
            CommodityId = commodityId,
            Kind = kind,
            CapacityPerStep = capacityPerStep,
            TransitSteps = transitSteps,
            RiskPermille = riskPermille,
            EffectiveRiskPermille = riskPermille,
            Active = true,
            LastUpdatedSecond = _processedSecond,
        };
        _routes.Add(routeId, route);
        return routeId;
    }

    /// <summary>Возвращает снимок системы-узла или <see langword="null"/>.</summary>
    public TrafficSystemSnapshot? GetSystemSnapshot(SystemKey key)
    {
        if (!_nodes.TryGetValue(key.Pack(), out NodeState? node))
        {
            return null;
        }

        return BuildSystemSnapshot(node);
    }

    /// <summary>Возвращает снимок потока или <see langword="null"/>.</summary>
    public TrafficFlow? GetFlow(ulong routeId)
    {
        return _routes.TryGetValue(routeId, out RouteState? route) ? BuildFlow(route) : null;
    }

    /// <summary>Снимки всех потоков в порядке RouteId.</summary>
    public IReadOnlyList<TrafficFlow> GetFlows()
    {
        var list = new List<TrafficFlow>(_routes.Count);
        foreach (KeyValuePair<ulong, RouteState> pair in _routes)
        {
            list.Add(BuildFlow(pair.Value));
        }

        return list;
    }

    /// <summary>Снимки всех отправлений в пути в порядке (ArrivalSecond, ShipmentId).</summary>
    public IReadOnlyList<TrafficShipment> GetShipments()
    {
        var list = new List<ShipmentState>(_shipments.Values);
        list.Sort(CompareShipments);
        var result = new TrafficShipment[list.Count];
        for (int i = 0; i < list.Count; i++)
        {
            result[i] = BuildShipment(list[i]);
        }

        return result;
    }

    /// <summary>Захватывает полный снимок леджера (копии массивов; не мутирует состояние).</summary>
    public TrafficLedgerSnapshot CaptureSnapshot()
    {
        var systems = new TrafficSystemSnapshot[_nodes.Count];
        int index = 0;
        long stored = 0;
        int active = 0;
        foreach (KeyValuePair<ulong, NodeState> pair in _nodes)
        {
            systems[index++] = BuildSystemSnapshot(pair.Value);
            stored += SumArray(pair.Value.Stock);
            if (pair.Value.Active)
            {
                active++;
            }
        }

        var flows = new List<TrafficFlow>(_routes.Count);
        foreach (KeyValuePair<ulong, RouteState> pair in _routes)
        {
            flows.Add(BuildFlow(pair.Value));
        }

        var shipments = new List<ShipmentState>(_shipments.Values);
        shipments.Sort(CompareShipments);
        var shipmentSnapshots = new TrafficShipment[shipments.Count];
        long shipsInTransit = 0;
        for (int i = 0; i < shipments.Count; i++)
        {
            shipmentSnapshots[i] = BuildShipment(shipments[i]);
            shipsInTransit += shipments[i].Ships;
        }

        return new TrafficLedgerSnapshot
        {
            WorldSeed = WorldSeed,
            ContentVersion = ContentVersion,
            RulesetVersion = RulesetVersion,
            LastSecond = _processedSecond,
            Systems = systems,
            Flows = flows.ToArray(),
            Shipments = shipmentSnapshots,
            ActiveSystemCount = active,
            RouteCount = _routes.Count,
            InitialStockUnits = _initialStockUnits,
            StoredUnits = stored,
            InTransitUnits = _inTransitUnits,
            ProducedUnits = _producedUnits,
            ConsumedUnits = _consumedUnits,
            LostUnits = _lostUnits,
            ShipsLost = _shipsLost,
            ShipsInTransit = shipsInTransit,
            TotalSystemSteps = _totalSystemSteps,
            TotalShipmentDeliveries = _totalShipmentDeliveries,
            TotalShipmentsDispatched = _totalShipmentsDispatched,
            BlockedDispatches = _blockedDispatches,
        };
    }

    /// <summary>
    /// Продвигает леджер до <paramref name="targetSecond"/> с бюджетами из <see cref="Config"/>.
    /// </summary>
    /// <remarks>
    /// Обработка идёт строго в хронологическом порядке (прибытия раньше шагов систем на той же секунде,
    /// системы — по упаковке ключа). При исчерпании бюджета незавершённые события остаются до следующего
    /// вызова (в том числе с той же целью), итоговый результат от разбиения не зависит.
    /// </remarks>
    public TrafficLedgerAdvanceResult AdvanceTo(long targetSecond)
    {
        int systemBudget = Config.MaxLedgerSystemStepsPerAdvance;
        int shipmentBudget = Config.MaxLedgerShipmentStepsPerAdvance;
        return AdvanceToWithBudget(targetSecond, ref systemBudget, ref shipmentBudget);
    }

    internal TrafficLedgerAdvanceResult AdvanceToWithBudget(
        long targetSecond,
        ref int systemStepsBudget,
        ref int shipmentStepsBudget)
    {
        long from = _processedSecond;
        if (targetSecond <= _processedSecond)
        {
            return new TrafficLedgerAdvanceResult(from, _processedSecond, 0, 0, 0, 0, 0, 0, false);
        }

        if (systemStepsBudget < 0)
        {
            systemStepsBudget = 0;
        }

        if (shipmentStepsBudget < 0)
        {
            shipmentStepsBudget = 0;
        }

        int systemSteps = 0;
        int shipmentDeliveries = 0;
        int shipmentsDispatched = 0;
        long unitsDispatched = 0;
        long unitsDelivered = 0;
        long unitsLost = 0;
        bool exhausted = false;

        while (!exhausted)
        {
            long? nextEvent = FindNextEventSecond();
            if (!nextEvent.HasValue || nextEvent.Value > targetSecond)
            {
                break;
            }

            long eventSecond = nextEvent.Value;

            while (true)
            {
                ShipmentState? shipment = FindEarliestDueShipment(eventSecond);
                if (shipment == null)
                {
                    break;
                }

                if (shipmentStepsBudget <= 0)
                {
                    exhausted = true;
                    break;
                }

                DeliverShipment(shipment, ref unitsDelivered, ref unitsLost);
                shipmentStepsBudget--;
                shipmentDeliveries++;
            }

            if (exhausted)
            {
                break;
            }

            while (true)
            {
                NodeState? node = FindEarliestDueNode(eventSecond);
                if (node == null)
                {
                    break;
                }

                if (systemStepsBudget <= 0)
                {
                    exhausted = true;
                    break;
                }

                long stepSecond = node.LastUpdatedSecond + Config.TrafficStepSeconds;
                StepNode(node, stepSecond, ref shipmentsDispatched, ref unitsDispatched);
                node.LastUpdatedSecond = stepSecond;
                systemStepsBudget--;
                systemSteps++;
            }

            if (exhausted)
            {
                break;
            }

            _processedSecond = eventSecond;
        }

        if (!exhausted && targetSecond > _processedSecond)
        {
            _processedSecond = targetSecond;
        }

        _totalSystemSteps += systemSteps;
        _totalShipmentDeliveries += shipmentDeliveries;
        return new TrafficLedgerAdvanceResult(
            from,
            _processedSecond,
            systemSteps,
            shipmentDeliveries,
            shipmentsDispatched,
            unitsDispatched,
            unitsDelivered,
            unitsLost,
            exhausted);
    }

    /// <summary>Захватывает сохраняемое состояние леджера (для JSON round-trip).</summary>
    public TrafficLedgerSaveData CaptureSave()
    {
        var data = new TrafficLedgerSaveData
        {
            SchemaVersion = TrafficLedgerSaveData.CurrentSchemaVersion,
            ContentVersion = ContentVersion,
            RulesetVersion = RulesetVersion,
            WorldSeed = WorldSeed,
            LastSecond = _processedSecond,
            InitialStockUnits = _initialStockUnits,
            ProducedUnits = _producedUnits,
            ConsumedUnits = _consumedUnits,
            LostUnits = _lostUnits,
            ShipsLost = _shipsLost,
            TotalSystemSteps = _totalSystemSteps,
            TotalShipmentDeliveries = _totalShipmentDeliveries,
            TotalShipmentsDispatched = _totalShipmentsDispatched,
            BlockedDispatches = _blockedDispatches,
        };

        foreach (KeyValuePair<ulong, NodeState> pair in _nodes)
        {
            NodeState node = pair.Value;
            data.Nodes.Add(new TrafficNodeSaveData
            {
                GalaxyIndex = node.Key.GalaxyIndex,
                SystemIndex = node.Key.SystemIndex,
                SystemName = node.SystemName,
                HasStation = node.HasStation,
                Economy = node.Economy,
                Faction = node.Faction,
                SecurityPermille = node.SecurityPermille,
                PirateHeatPermille = node.PirateHeatPermille,
                Active = node.Active,
                LastUpdatedSecond = node.LastUpdatedSecond,
                LastVisitedSecond = node.LastVisitedSecond,
                Stock = (int[])node.Stock.Clone(),
                Target = (int[])node.Target.Clone(),
                ShipmentsDeparted = node.ShipmentsDeparted,
                ShipmentsArrived = node.ShipmentsArrived,
                ShipsDeparted = node.ShipsDeparted,
                ShipsArrived = node.ShipsArrived,
            });
        }

        foreach (KeyValuePair<ulong, RouteState> pair in _routes)
        {
            RouteState route = pair.Value;
            data.Routes.Add(new TrafficRouteSaveData
            {
                RouteId = route.RouteId,
                FromGalaxyIndex = route.From.GalaxyIndex,
                FromSystemIndex = route.From.SystemIndex,
                ToGalaxyIndex = route.To.GalaxyIndex,
                ToSystemIndex = route.To.SystemIndex,
                CommodityId = route.CommodityId,
                Kind = route.Kind,
                CapacityPerStep = route.CapacityPerStep,
                TransitSteps = route.TransitSteps,
                RiskPermille = route.RiskPermille,
                EffectiveRiskPermille = route.EffectiveRiskPermille,
                FlowPerStep = route.FlowPerStep,
                ShipsPerStep = route.ShipsPerStep,
                Active = route.Active,
                LastUpdatedSecond = route.LastUpdatedSecond,
                DispatchCounter = route.DispatchCounter,
                TotalDispatchedUnits = route.TotalDispatchedUnits,
                TotalDeliveredUnits = route.TotalDeliveredUnits,
                TotalLostUnits = route.TotalLostUnits,
                TotalDispatchedShips = route.TotalDispatchedShips,
                TotalDeliveredShips = route.TotalDeliveredShips,
                TotalLostShips = route.TotalLostShips,
            });
        }

        var shipments = new List<ShipmentState>(_shipments.Values);
        shipments.Sort(CompareShipments);
        foreach (ShipmentState shipment in shipments)
        {
            data.Shipments.Add(new TrafficShipmentSaveData
            {
                ShipmentId = shipment.ShipmentId,
                RouteId = shipment.RouteId,
                FromGalaxyIndex = shipment.From.GalaxyIndex,
                FromSystemIndex = shipment.From.SystemIndex,
                ToGalaxyIndex = shipment.To.GalaxyIndex,
                ToSystemIndex = shipment.To.SystemIndex,
                CommodityId = shipment.CommodityId,
                Kind = shipment.Kind,
                Units = shipment.Units,
                Ships = shipment.Ships,
                DispatchSecond = shipment.DispatchSecond,
                ArrivalSecond = shipment.ArrivalSecond,
            });
        }

        return data;
    }

    /// <summary>Восстанавливает состояние леджера из DTO с полной валидацией.</summary>
    /// <exception cref="ArgumentNullException">Если <paramref name="data"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если данные повреждены или несовместимы.</exception>
    public void RestoreFromSave(TrafficLedgerSaveData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.SchemaVersion != TrafficLedgerSaveData.CurrentSchemaVersion)
        {
            throw new InvalidDataException($"Неподдерживаемая версия схемы трафик-леджера: {data.SchemaVersion}.");
        }

        if (data.ContentVersion != ContentVersion || data.RulesetVersion != RulesetVersion)
        {
            throw new InvalidDataException("Версии контента/правил трафик-леджера не совпадают с конфигурацией.");
        }

        if (data.WorldSeed != WorldSeed)
        {
            throw new InvalidDataException("Мировой сид трафик-леджера не совпадает.");
        }

        if (data.LastSecond < 0)
        {
            throw new InvalidDataException("Отрицательное время трафик-леджера.");
        }

        if (data.Nodes == null || data.Routes == null || data.Shipments == null)
        {
            throw new InvalidDataException("Трафик-леджер не содержит списков узлов/маршрутов/отправлений.");
        }

        if (data.Nodes.Count > Config.MaxSystems || data.Routes.Count > Config.MaxRoutes || data.Shipments.Count > Config.MaxPendingShipments)
        {
            throw new InvalidDataException("Превышены лимиты трафик-леджера в сохранении.");
        }

        if (data.InitialStockUnits < 0 || data.ProducedUnits < 0 || data.ConsumedUnits < 0 || data.LostUnits < 0
            || data.ShipsLost < 0 || data.TotalSystemSteps < 0 || data.TotalShipmentDeliveries < 0
            || data.TotalShipmentsDispatched < 0 || data.BlockedDispatches < 0)
        {
            throw new InvalidDataException("Отрицательный счётчик трафик-леджера в сохранении.");
        }

        var nodes = new SortedDictionary<ulong, NodeState>();
        int activeCount = 0;
        int commodityCount = CommodityCatalog.Count;
        foreach (TrafficNodeSaveData? nodeData in data.Nodes)
        {
            if (nodeData == null)
            {
                throw new InvalidDataException("Пустая запись узла трафика.");
            }

            if (nodeData.GalaxyIndex < 0 || nodeData.SystemIndex < 0)
            {
                throw new InvalidDataException("Некорректный ключ узла трафика.");
            }

            ValidateEconomyRestore(nodeData.Economy);
            ValidateFactionRestore(nodeData.Faction);
            if (nodeData.SecurityPermille < 0 || nodeData.SecurityPermille > 1000
                || nodeData.PirateHeatPermille < 0 || nodeData.PirateHeatPermille > 1000)
            {
                throw new InvalidDataException("Некорректные социальные скаляры узла трафика.");
            }

            ValidateLedgerArray(nodeData.Stock, commodityCount, "Stock");
            ValidateLedgerArray(nodeData.Target, commodityCount, "Target");
            for (int id = 0; id < commodityCount; id++)
            {
                if (nodeData.Stock[id] < 0 || nodeData.Stock[id] > Config.StockCap
                    || nodeData.Target[id] < 0 || nodeData.Target[id] > Config.StockCap)
                {
                    throw new InvalidDataException("Запас/цель узла трафика вне допустимых границ.");
                }
            }

            if (nodeData.LastUpdatedSecond < 0 || nodeData.LastVisitedSecond < 0
                || nodeData.ShipmentsDeparted < 0 || nodeData.ShipmentsArrived < 0
                || nodeData.ShipsDeparted < 0 || nodeData.ShipsArrived < 0)
            {
                throw new InvalidDataException("Отрицательные поля узла трафика.");
            }

            var key = new SystemKey(nodeData.GalaxyIndex, nodeData.SystemIndex);
            if (nodes.ContainsKey(key.Pack()))
            {
                throw new InvalidDataException("Дубликат узла трафика в сохранении.");
            }

            if (nodeData.Active)
            {
                activeCount++;
            }

            nodes.Add(key.Pack(), new NodeState
            {
                Key = key,
                SystemName = nodeData.SystemName ?? string.Empty,
                HasStation = nodeData.HasStation,
                Economy = nodeData.Economy,
                Faction = nodeData.Faction,
                SecurityPermille = nodeData.SecurityPermille,
                PirateHeatPermille = nodeData.PirateHeatPermille,
                Active = nodeData.Active,
                LastUpdatedSecond = nodeData.LastUpdatedSecond,
                LastVisitedSecond = nodeData.LastVisitedSecond,
                Stock = (int[])nodeData.Stock.Clone(),
                Target = (int[])nodeData.Target.Clone(),
                ShipmentsDeparted = nodeData.ShipmentsDeparted,
                ShipmentsArrived = nodeData.ShipmentsArrived,
                ShipsDeparted = nodeData.ShipsDeparted,
                ShipsArrived = nodeData.ShipsArrived,
            });
        }

        if (activeCount > Config.MaxActiveSystems)
        {
            throw new InvalidDataException("Превышен лимит активных систем трафика в сохранении.");
        }

        var routes = new SortedDictionary<ulong, RouteState>();
        foreach (TrafficRouteSaveData? routeData in data.Routes)
        {
            if (routeData == null)
            {
                throw new InvalidDataException("Пустая запись маршрута трафика.");
            }

            if (routeData.FromGalaxyIndex < 0 || routeData.FromSystemIndex < 0
                || routeData.ToGalaxyIndex < 0 || routeData.ToSystemIndex < 0)
            {
                throw new InvalidDataException("Некорректный ключ маршрута трафика.");
            }

            var from = new SystemKey(routeData.FromGalaxyIndex, routeData.FromSystemIndex);
            var to = new SystemKey(routeData.ToGalaxyIndex, routeData.ToSystemIndex);
            if (from == to || !nodes.ContainsKey(from.Pack()) || !nodes.ContainsKey(to.Pack()))
            {
                throw new InvalidDataException("Маршрут трафика ссылается на некорректные системы.");
            }

            if (!Enum.IsDefined(typeof(TrafficFlowKind), routeData.Kind))
            {
                throw new InvalidDataException("Неизвестный тип потока трафика в сохранении.");
            }

            bool goods = IsGoodsKind(routeData.Kind);
            if (goods)
            {
                if (routeData.CommodityId < 0 || routeData.CommodityId >= commodityCount)
                {
                    throw new InvalidDataException("Некорректный товар грузового потока.");
                }
            }
            else if (routeData.CommodityId != -1)
            {
                throw new InvalidDataException("Поток без груза не может иметь товар.");
            }

            if (routeData.CapacityPerStep <= 0 || routeData.CapacityPerStep > MaxCapacityPerStep
                || routeData.TransitSteps < 1 || routeData.TransitSteps > MaxTransitSteps
                || routeData.RiskPermille < 0 || routeData.RiskPermille > 1000
                || routeData.EffectiveRiskPermille < 0 || routeData.EffectiveRiskPermille > 1000
                || routeData.FlowPerStep < 0 || routeData.FlowPerStep > routeData.CapacityPerStep
                || routeData.ShipsPerStep < 0
                || routeData.LastUpdatedSecond < 0
                || routeData.DispatchCounter < 0
                || routeData.TotalDispatchedUnits < 0 || routeData.TotalDeliveredUnits < 0 || routeData.TotalLostUnits < 0
                || routeData.TotalDispatchedShips < 0 || routeData.TotalDeliveredShips < 0 || routeData.TotalLostShips < 0)
            {
                throw new InvalidDataException("Некорректные поля маршрута трафика.");
            }

            if (routes.ContainsKey(routeData.RouteId))
            {
                throw new InvalidDataException("Дубликат маршрута трафика в сохранении.");
            }

            routes.Add(routeData.RouteId, new RouteState
            {
                RouteId = routeData.RouteId,
                From = from,
                To = to,
                CommodityId = routeData.CommodityId,
                Kind = routeData.Kind,
                CapacityPerStep = routeData.CapacityPerStep,
                TransitSteps = routeData.TransitSteps,
                RiskPermille = routeData.RiskPermille,
                EffectiveRiskPermille = routeData.EffectiveRiskPermille,
                FlowPerStep = routeData.FlowPerStep,
                ShipsPerStep = routeData.ShipsPerStep,
                Active = routeData.Active,
                LastUpdatedSecond = routeData.LastUpdatedSecond,
                DispatchCounter = routeData.DispatchCounter,
                TotalDispatchedUnits = routeData.TotalDispatchedUnits,
                TotalDeliveredUnits = routeData.TotalDeliveredUnits,
                TotalLostUnits = routeData.TotalLostUnits,
                TotalDispatchedShips = routeData.TotalDispatchedShips,
                TotalDeliveredShips = routeData.TotalDeliveredShips,
                TotalLostShips = routeData.TotalLostShips,
            });
        }

        var shipments = new SortedDictionary<ulong, ShipmentState>();
        long inTransit = 0;
        long shipsInTransit = 0;
        foreach (TrafficShipmentSaveData? shipmentData in data.Shipments)
        {
            if (shipmentData == null)
            {
                throw new InvalidDataException("Пустая запись отправления трафика.");
            }

            if (shipmentData.FromGalaxyIndex < 0 || shipmentData.FromSystemIndex < 0
                || shipmentData.ToGalaxyIndex < 0 || shipmentData.ToSystemIndex < 0)
            {
                throw new InvalidDataException("Некорректный ключ отправления трафика.");
            }

            var from = new SystemKey(shipmentData.FromGalaxyIndex, shipmentData.FromSystemIndex);
            var to = new SystemKey(shipmentData.ToGalaxyIndex, shipmentData.ToSystemIndex);
            if (from == to || !nodes.ContainsKey(from.Pack()) || !nodes.ContainsKey(to.Pack()))
            {
                throw new InvalidDataException("Отправление трафика ссылается на некорректные системы.");
            }

            if (!routes.TryGetValue(shipmentData.RouteId, out RouteState? route))
            {
                throw new InvalidDataException("Отправление трафика ссылается на отсутствующий маршрут.");
            }

            if (route.From != from || route.To != to || route.CommodityId != shipmentData.CommodityId || route.Kind != shipmentData.Kind)
            {
                throw new InvalidDataException("Отправление трафика не совпадает со своим маршрутом.");
            }

            if (shipmentData.Units < 0 || shipmentData.Ships < 0 || (shipmentData.Units == 0 && shipmentData.Ships == 0)
                || shipmentData.DispatchSecond < 0 || shipmentData.ArrivalSecond <= shipmentData.DispatchSecond)
            {
                throw new InvalidDataException("Некорректные поля отправления трафика.");
            }

            if (shipments.ContainsKey(shipmentData.ShipmentId))
            {
                throw new InvalidDataException("Дубликат отправления трафика в сохранении.");
            }

            var shipment = new ShipmentState
            {
                ShipmentId = shipmentData.ShipmentId,
                RouteId = shipmentData.RouteId,
                From = from,
                To = to,
                CommodityId = shipmentData.CommodityId,
                Kind = shipmentData.Kind,
                Units = shipmentData.Units,
                Ships = shipmentData.Ships,
                DispatchSecond = shipmentData.DispatchSecond,
                ArrivalSecond = shipmentData.ArrivalSecond,
            };
            shipments.Add(shipment.ShipmentId, shipment);
            inTransit += shipment.Units;
            shipsInTransit += shipment.Ships;
        }

        long stored = 0;
        foreach (KeyValuePair<ulong, NodeState> pair in nodes)
        {
            stored += SumArray(pair.Value.Stock);
        }

        long residual = stored + inTransit + data.LostUnits + data.ConsumedUnits - data.InitialStockUnits - data.ProducedUnits;
        if (residual != 0)
        {
            throw new InvalidDataException("Нарушен баланс сохранения трафик-леджера.");
        }

        _nodes.Clear();
        foreach (KeyValuePair<ulong, NodeState> pair in nodes)
        {
            _nodes.Add(pair.Key, pair.Value);
        }

        _routes.Clear();
        foreach (KeyValuePair<ulong, RouteState> pair in routes)
        {
            _routes.Add(pair.Key, pair.Value);
        }

        _shipments.Clear();
        foreach (KeyValuePair<ulong, ShipmentState> pair in shipments)
        {
            _shipments.Add(pair.Key, pair.Value);
        }

        _processedSecond = data.LastSecond;
        _initialStockUnits = data.InitialStockUnits;
        _producedUnits = data.ProducedUnits;
        _consumedUnits = data.ConsumedUnits;
        _lostUnits = data.LostUnits;
        _shipsLost = data.ShipsLost;
        _inTransitUnits = inTransit;
        _totalSystemSteps = data.TotalSystemSteps;
        _totalShipmentDeliveries = data.TotalShipmentDeliveries;
        _totalShipmentsDispatched = data.TotalShipmentsDispatched;
        _blockedDispatches = data.BlockedDispatches;
    }

    private static bool IsGoodsKind(TrafficFlowKind kind)
        => kind == TrafficFlowKind.Goods || kind == TrafficFlowKind.Courier;

    private static void ValidateEconomy(EconomyType economy)
    {
        if (!Enum.IsDefined(typeof(EconomyType), economy))
        {
            throw new ArgumentOutOfRangeException(nameof(economy), economy, "Неизвестный тип экономики.");
        }
    }

    private static void ValidateFaction(FactionType faction)
    {
        if (!Enum.IsDefined(typeof(FactionType), faction))
        {
            throw new ArgumentOutOfRangeException(nameof(faction), faction, "Неизвестная фракция.");
        }
    }

    private static void ValidateEconomyRestore(EconomyType economy)
    {
        if (!Enum.IsDefined(typeof(EconomyType), economy))
        {
            throw new InvalidDataException("Неизвестный тип экономики узла трафика в сохранении.");
        }
    }

    private static void ValidateFactionRestore(FactionType faction)
    {
        if (!Enum.IsDefined(typeof(FactionType), faction))
        {
            throw new InvalidDataException("Неизвестная фракция узла трафика в сохранении.");
        }
    }

    private static void ValidateLedgerArray(int[]? values, int expectedLength, string name)
    {
        if (values == null || values.Length != expectedLength)
        {
            throw new InvalidDataException($"Некорректный массив {name} в сохранении трафик-леджера.");
        }
    }

    private static long SumArray(int[] values)
    {
        long sum = 0;
        for (int i = 0; i < values.Length; i++)
        {
            sum += values[i];
        }

        return sum;
    }

    private ulong ComputeRouteId(SystemKey from, SystemKey to, int commodityId, TrafficFlowKind kind)
    {
        ulong pairKey = from.Pack() ^ ALifeSeeds.Mix(to.Pack() + GoldenGamma);
        return ALifeSeeds.For(RootSeed, ALifeDomain.Traffic, pairKey, commodityId + 1, PurposeRouteId, (int)kind);
    }

    private NodeState CreateNode(
        SystemKey key,
        EconomyType economy,
        FactionType faction,
        bool hasStation,
        string? systemName,
        bool active)
    {
        int commodityCount = CommodityCatalog.Count;
        var stock = new int[commodityCount];
        var target = new int[commodityCount];
        ulong packed = key.Pack();
        for (int id = 0; id < commodityCount; id++)
        {
            ulong baselineHash = ALifeSeeds.For(RootSeed, ALifeDomain.Traffic, packed, 0, PurposeBaseline, id);
            int baseTarget = BaseTargetMin + ALifeSeeds.Range(baselineHash, 0, BaseTargetVariation);
            if (StationEconomyProfiles.IsProduced(economy, id))
            {
                baseTarget += baseTarget / 3;
            }
            else if (StationEconomyProfiles.IsConsumed(economy, id))
            {
                baseTarget -= baseTarget / 4;
            }

            baseTarget = EconomyModel.Clamp(baseTarget, MinTargetUnits, MaxTargetUnits);
            ulong stockHash = ALifeSeeds.For(RootSeed, ALifeDomain.Traffic, packed, 0, PurposeStock, id);
            int stockValue = baseTarget + ALifeSeeds.Signed(stockHash, baseTarget / 4);
            if (StationEconomyProfiles.IsProduced(economy, id))
            {
                stockValue += baseTarget / 2;
            }
            else if (StationEconomyProfiles.IsConsumed(economy, id))
            {
                stockValue -= baseTarget / 4;
            }

            stock[id] = EconomyModel.Clamp(stockValue, 0, Config.StockCap);
            target[id] = baseTarget;
        }

        ulong socialHash = ALifeSeeds.For(RootSeed, ALifeDomain.Traffic, packed, 0, PurposeSocial, 0);
        int security = 350 + ALifeSeeds.Range(socialHash, 0, 501);
        if (economy == EconomyType.Pirate)
        {
            security -= 180;
        }
        else if (economy == EconomyType.Military)
        {
            security += 100;
        }

        if (faction == FactionType.EmpireOfDawn)
        {
            security += 80;
        }
        else if (faction == FactionType.FreeClans)
        {
            security -= 60;
        }

        security = EconomyModel.Clamp(security, 50, 1000);
        int pirateHeat = EconomyModel.Clamp(
            1000 - security
            + (economy == EconomyType.Pirate ? 150 : 0)
            + ALifeSeeds.Signed(socialHash >> 16, 80),
            0,
            1000);
        string name = string.IsNullOrWhiteSpace(systemName) ? key.ToString() : systemName.Trim();
        return new NodeState
        {
            Key = key,
            SystemName = name,
            HasStation = hasStation,
            Economy = economy,
            Faction = faction,
            SecurityPermille = security,
            PirateHeatPermille = pirateHeat,
            Active = active,
            LastUpdatedSecond = _processedSecond,
            LastVisitedSecond = _processedSecond,
            Stock = stock,
            Target = target,
        };
    }

    private void ActivateNode(NodeState node, ulong protectedPacked)
    {
        int activeCount = 0;
        foreach (KeyValuePair<ulong, NodeState> pair in _nodes)
        {
            if (pair.Value.Active)
            {
                activeCount++;
            }
        }

        if (node.Active)
        {
            // Новая/пробуждённая система ещё не входит в подсчёт до добавления в словарь либо уже активна.
            if (!_nodes.ContainsKey(node.Key.Pack()))
            {
                activeCount++;
            }
        }

        while (activeCount > Config.MaxActiveSystems)
        {
            NodeState? victim = null;
            ulong victimKey = 0;
            foreach (KeyValuePair<ulong, NodeState> pair in _nodes)
            {
                if (!pair.Value.Active || pair.Key == protectedPacked)
                {
                    continue;
                }

                if (victim == null
                    || pair.Value.LastVisitedSecond < victim.LastVisitedSecond
                    || (pair.Value.LastVisitedSecond == victim.LastVisitedSecond && pair.Key < victimKey))
                {
                    victim = pair.Value;
                    victimKey = pair.Key;
                }
            }

            if (victim == null)
            {
                break;
            }

            victim.Active = false;
            activeCount--;
        }
    }

    private long? FindNextEventSecond()
    {
        long? next = null;
        foreach (KeyValuePair<ulong, ShipmentState> pair in _shipments)
        {
            long arrival = pair.Value.ArrivalSecond;
            if (!next.HasValue || arrival < next.Value)
            {
                next = arrival;
            }
        }

        long step = Config.TrafficStepSeconds;
        foreach (KeyValuePair<ulong, NodeState> pair in _nodes)
        {
            NodeState node = pair.Value;
            if (!node.Active)
            {
                continue;
            }

            long due = node.LastUpdatedSecond > long.MaxValue - step
                ? long.MaxValue
                : node.LastUpdatedSecond + step;
            if (!next.HasValue || due < next.Value)
            {
                next = due;
            }
        }

        return next;
    }

    private ShipmentState? FindEarliestDueShipment(long eventSecond)
    {
        ShipmentState? best = null;
        foreach (KeyValuePair<ulong, ShipmentState> pair in _shipments)
        {
            ShipmentState shipment = pair.Value;
            if (shipment.ArrivalSecond > eventSecond)
            {
                continue;
            }

            if (best == null
                || shipment.ArrivalSecond < best.ArrivalSecond
                || (shipment.ArrivalSecond == best.ArrivalSecond && shipment.ShipmentId < best.ShipmentId))
            {
                best = shipment;
            }
        }

        return best;
    }

    private NodeState? FindEarliestDueNode(long eventSecond)
    {
        long step = Config.TrafficStepSeconds;
        NodeState? best = null;
        long bestDue = 0;
        ulong bestPacked = 0;
        foreach (KeyValuePair<ulong, NodeState> pair in _nodes)
        {
            NodeState node = pair.Value;
            if (!node.Active)
            {
                continue;
            }

            long due = node.LastUpdatedSecond > long.MaxValue - step
                ? long.MaxValue
                : node.LastUpdatedSecond + step;
            if (due > eventSecond)
            {
                continue;
            }

            if (best == null
                || due < bestDue
                || (due == bestDue && pair.Key < bestPacked))
            {
                best = node;
                bestDue = due;
                bestPacked = pair.Key;
            }
        }

        return best;
    }

    private void StepNode(NodeState node, long stepSecond, ref int shipmentsDispatched, ref long unitsDispatched)
    {
        StepNodeEconomy(node);
        foreach (KeyValuePair<ulong, RouteState> pair in _routes)
        {
            RouteState route = pair.Value;
            if (!route.Active || route.From != node.Key)
            {
                continue;
            }

            DispatchRoute(node, route, stepSecond, ref shipmentsDispatched, ref unitsDispatched);
        }
    }

    private void StepNodeEconomy(NodeState node)
    {
        int commodityCount = CommodityCatalog.Count;
        for (int id = 0; id < commodityCount; id++)
        {
            if (StationEconomyProfiles.IsProduced(node.Economy, id))
            {
                int rate = Math.Max(1, node.Target[id] / ProductionDivisor);
                int ceiling = Math.Min(
                    Config.StockCap,
                    ((node.Target[id] * ProductionCeilingNumerator) / ProductionCeilingDenominator) + ProductionCeilingBonus);
                int room = ceiling - node.Stock[id];
                if (room > 0)
                {
                    int add = Math.Min(rate, room);
                    node.Stock[id] += add;
                    _producedUnits += add;
                }
            }
            else if (StationEconomyProfiles.IsConsumed(node.Economy, id))
            {
                int rate = Math.Max(1, node.Target[id] / ConsumptionDivisor);
                int take = Math.Min(rate, node.Stock[id]);
                if (take > 0)
                {
                    node.Stock[id] -= take;
                    _consumedUnits += take;
                }
            }
        }
    }

    private void DispatchRoute(
        NodeState fromNode,
        RouteState route,
        long stepSecond,
        ref int shipmentsDispatched,
        ref long unitsDispatched)
    {
        int effectiveRisk = EconomyModel.Clamp(
            route.RiskPermille
            + ALifeSeeds.Signed(
                ALifeSeeds.For(RootSeed, ALifeDomain.Traffic, route.RouteId, stepSecond, PurposeRiskNoise, 0),
                RiskNoiseAmplitude),
            0,
            1000);
        route.EffectiveRiskPermille = effectiveRisk;
        route.LastUpdatedSecond = stepSecond;
        if (!_nodes.TryGetValue(route.To.Pack(), out NodeState? toNode))
        {
            route.Active = false;
            route.FlowPerStep = 0;
            route.ShipsPerStep = 0;
            return;
        }

        if (IsGoodsKind(route.Kind))
        {
            int id = route.CommodityId;
            int surplusFrom = Math.Max(0, fromNode.Stock[id] - fromNode.Target[id]);
            int deviationTo = EconomyModel.ComputeDeviation(toNode.Target[id], toNode.Stock[id]);
            int surplusPermilleFrom = Math.Max(0, -EconomyModel.ComputeDeviation(fromNode.Target[id], fromNode.Stock[id]));
            int profitSignal = EconomyModel.Clamp((deviationTo + surplusPermilleFrom) / 2, -500, 500);
            int factor = EconomyModel.Clamp(1000 - (effectiveRisk / 2) + profitSignal, 0, 1500);
            int flowPerStep = EconomyModel.Clamp(
                (int)EconomyModel.DivRoundAwayFromZero((long)route.CapacityPerStep * factor, 1000),
                0,
                route.CapacityPerStep);
            int dispatch = Math.Min(flowPerStep, Math.Min(surplusFrom, fromNode.Stock[id]));
            route.FlowPerStep = dispatch;
            if (dispatch <= 0)
            {
                route.ShipsPerStep = 0;
                return;
            }

            if (_shipments.Count >= Config.MaxPendingShipments)
            {
                _blockedDispatches++;
                route.FlowPerStep = 0;
                route.ShipsPerStep = 0;
                return;
            }

            int totalShips = Math.Max(1, (dispatch + Config.UnitsPerShip - 1) / Config.UnitsPerShip);
            int lossPermille = effectiveRisk / 4;
            int lost = (int)EconomyModel.DivRoundAwayFromZero((long)dispatch * lossPermille, 1000);
            int inTransit = dispatch - lost;
            int remainingShips = inTransit > 0
                ? Math.Max(1, (inTransit + Config.UnitsPerShip - 1) / Config.UnitsPerShip)
                : 0;
            int lostShips = Math.Max(0, totalShips - remainingShips);

            fromNode.Stock[id] -= dispatch;
            _lostUnits += lost;
            _shipsLost += lostShips;
            route.ShipsPerStep = totalShips;
            route.TotalDispatchedUnits += dispatch;
            route.TotalLostUnits += lost;
            route.TotalDispatchedShips += totalShips;
            route.TotalLostShips += lostShips;
            unitsDispatched += dispatch;

            if (inTransit > 0)
            {
                CreateShipment(route, stepSecond, inTransit, remainingShips);
                _inTransitUnits += inTransit;
                shipmentsDispatched++;
            }

            route.DispatchCounter++;
            return;
        }

        int nonGoodsFactor = EconomyModel.Clamp(1000 - (effectiveRisk / 2), 0, 1500);
        int shipsFlow = EconomyModel.Clamp(
            (int)EconomyModel.DivRoundAwayFromZero((long)route.CapacityPerStep * nonGoodsFactor, 1000),
            0,
            route.CapacityPerStep);
        route.FlowPerStep = shipsFlow;
        route.ShipsPerStep = shipsFlow;
        if (shipsFlow <= 0)
        {
            return;
        }

        if (_shipments.Count >= Config.MaxPendingShipments)
        {
            _blockedDispatches++;
            route.FlowPerStep = 0;
            route.ShipsPerStep = 0;
            return;
        }

        int lostShipsCount = (int)EconomyModel.DivRoundAwayFromZero((long)shipsFlow * (effectiveRisk / 4), 1000);
        int remaining = shipsFlow - lostShipsCount;
        _shipsLost += lostShipsCount;
        route.TotalDispatchedShips += shipsFlow;
        route.TotalLostShips += lostShipsCount;
        if (remaining > 0)
        {
            CreateShipment(route, stepSecond, 0, remaining);
            shipmentsDispatched++;
        }

        route.DispatchCounter++;
    }

    private void CreateShipment(RouteState route, long stepSecond, int units, int ships)
    {
        int counterIndex = (int)(route.DispatchCounter % int.MaxValue);
        ulong shipmentId = ALifeSeeds.For(
            RootSeed,
            ALifeDomain.Traffic,
            route.RouteId,
            stepSecond,
            PurposeShipmentId,
            counterIndex);
        while (_shipments.ContainsKey(shipmentId))
        {
            shipmentId = ALifeSeeds.Mix(shipmentId + GoldenGamma);
        }

        long arrival = stepSecond + (route.TransitSteps * Config.TrafficStepSeconds);
        var shipment = new ShipmentState
        {
            ShipmentId = shipmentId,
            RouteId = route.RouteId,
            From = route.From,
            To = route.To,
            CommodityId = route.CommodityId,
            Kind = route.Kind,
            Units = units,
            Ships = ships,
            DispatchSecond = stepSecond,
            ArrivalSecond = arrival,
        };
        _shipments.Add(shipmentId, shipment);
        _totalShipmentsDispatched++;

        if (_nodes.TryGetValue(route.From.Pack(), out NodeState? fromNode))
        {
            fromNode.ShipmentsDeparted++;
            fromNode.ShipsDeparted += ships;
        }
    }

    private void DeliverShipment(ShipmentState shipment, ref long unitsDelivered, ref long unitsLost)
    {
        _shipments.Remove(shipment.ShipmentId);
        _routes.TryGetValue(shipment.RouteId, out RouteState? route);
        if (!_nodes.TryGetValue(shipment.To.Pack(), out NodeState? destination))
        {
            if (shipment.Units > 0)
            {
                _inTransitUnits -= shipment.Units;
                _lostUnits += shipment.Units;
                unitsLost += shipment.Units;
                if (route != null)
                {
                    route.TotalLostUnits += shipment.Units;
                }
            }

            return;
        }

        if (shipment.Units > 0)
        {
            int id = shipment.CommodityId;
            int free = Math.Max(0, Config.StockCap - destination.Stock[id]);
            int accepted = Math.Min(shipment.Units, free);
            int discarded = shipment.Units - accepted;
            destination.Stock[id] += accepted;
            _inTransitUnits -= shipment.Units;
            _lostUnits += discarded;
            unitsDelivered += accepted;
            unitsLost += discarded;
            if (route != null)
            {
                route.TotalDeliveredUnits += accepted;
                route.TotalLostUnits += discarded;
            }
        }

        if (shipment.Ships > 0)
        {
            destination.ShipsArrived += shipment.Ships;
            if (route != null)
            {
                route.TotalDeliveredShips += shipment.Ships;
            }
        }

        destination.ShipmentsArrived++;
        _totalShipmentDeliveries++;
    }

    private static int CompareShipments(ShipmentState a, ShipmentState b)
    {
        int arrival = a.ArrivalSecond.CompareTo(b.ArrivalSecond);
        return arrival != 0 ? arrival : a.ShipmentId.CompareTo(b.ShipmentId);
    }

    private TrafficSystemSnapshot BuildSystemSnapshot(NodeState node)
    {
        int count = CommodityCatalog.Count;
        var deviation = new int[count];
        var surplus = new int[count];
        var deficit = new int[count];
        for (int id = 0; id < count; id++)
        {
            deviation[id] = EconomyModel.ComputeDeviation(node.Target[id], node.Stock[id]);
            surplus[id] = Math.Max(0, node.Stock[id] - node.Target[id]);
            deficit[id] = Math.Max(0, node.Target[id] - node.Stock[id]);
        }

        return new TrafficSystemSnapshot
        {
            Key = node.Key,
            SystemName = node.SystemName,
            HasStation = node.HasStation,
            Economy = node.Economy,
            Faction = node.Faction,
            SecurityPermille = node.SecurityPermille,
            PirateHeatPermille = node.PirateHeatPermille,
            Active = node.Active,
            LastUpdatedSecond = node.LastUpdatedSecond,
            LastVisitedSecond = node.LastVisitedSecond,
            Stock = (int[])node.Stock.Clone(),
            TargetStock = (int[])node.Target.Clone(),
            DeviationPermille = deviation,
            SurplusUnits = surplus,
            DeficitUnits = deficit,
            ShipmentsDeparted = node.ShipmentsDeparted,
            ShipmentsArrived = node.ShipmentsArrived,
            ShipsDeparted = node.ShipsDeparted,
            ShipsArrived = node.ShipsArrived,
        };
    }

    private TrafficFlow BuildFlow(RouteState route)
    {
        long shipsPerDay = (long)route.ShipsPerStep * StepsPerEconomyDay;
        return new TrafficFlow(
            route.RouteId,
            route.From,
            route.To,
            route.CommodityId,
            route.Kind,
            route.CapacityPerStep,
            route.TransitSteps,
            (int)(route.TransitSteps * Config.TrafficStepSeconds),
            route.RiskPermille,
            route.EffectiveRiskPermille,
            route.FlowPerStep,
            route.ShipsPerStep,
            shipsPerDay > int.MaxValue ? int.MaxValue : (int)shipsPerDay,
            route.Active,
            route.LastUpdatedSecond,
            route.TotalDispatchedUnits,
            route.TotalDeliveredUnits,
            route.TotalLostUnits,
            route.TotalDispatchedShips,
            route.TotalDeliveredShips,
            route.TotalLostShips);
    }

    private static TrafficShipment BuildShipment(ShipmentState shipment)
        => new(
            shipment.ShipmentId,
            shipment.RouteId,
            shipment.From,
            shipment.To,
            shipment.CommodityId,
            shipment.Kind,
            shipment.Units,
            shipment.Ships,
            shipment.DispatchSecond,
            shipment.ArrivalSecond);

    private sealed class NodeState
    {
        public SystemKey Key { get; init; }

        public string SystemName { get; init; } = string.Empty;

        public bool HasStation { get; init; }

        public EconomyType Economy { get; init; }

        public FactionType Faction { get; init; }

        public int SecurityPermille { get; init; }

        public int PirateHeatPermille { get; init; }

        public bool Active { get; set; }

        public long LastUpdatedSecond { get; set; }

        public long LastVisitedSecond { get; set; }

        public int[] Stock { get; init; } = Array.Empty<int>();

        public int[] Target { get; init; } = Array.Empty<int>();

        public long ShipmentsDeparted { get; set; }

        public long ShipmentsArrived { get; set; }

        public long ShipsDeparted { get; set; }

        public long ShipsArrived { get; set; }
    }

    private sealed class RouteState
    {
        public ulong RouteId { get; init; }

        public SystemKey From { get; init; }

        public SystemKey To { get; init; }

        public int CommodityId { get; init; }

        public TrafficFlowKind Kind { get; init; }

        public int CapacityPerStep { get; init; }

        public int TransitSteps { get; init; }

        public int RiskPermille { get; init; }

        public int EffectiveRiskPermille { get; set; }

        public int FlowPerStep { get; set; }

        public int ShipsPerStep { get; set; }

        public bool Active { get; set; }

        public long LastUpdatedSecond { get; set; }

        public long DispatchCounter { get; set; }

        public long TotalDispatchedUnits { get; set; }

        public long TotalDeliveredUnits { get; set; }

        public long TotalLostUnits { get; set; }

        public long TotalDispatchedShips { get; set; }

        public long TotalDeliveredShips { get; set; }

        public long TotalLostShips { get; set; }
    }

    private sealed class ShipmentState
    {
        public ulong ShipmentId { get; init; }

        public ulong RouteId { get; init; }

        public SystemKey From { get; init; }

        public SystemKey To { get; init; }

        public int CommodityId { get; init; }

        public TrafficFlowKind Kind { get; init; }

        public int Units { get; init; }

        public int Ships { get; init; }

        public long DispatchSecond { get; init; }

        public long ArrivalSecond { get; init; }
    }
}
