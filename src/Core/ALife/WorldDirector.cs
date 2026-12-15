using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Economy;

namespace DarkSpace.Core.ALife;

/// <summary>Результат одного вызова продвижения директора Phase 2a.</summary>
/// <param name="Enabled">Был ли слой включён.</param>
/// <param name="FromSecond">Внешние часы директора до вызова.</param>
/// <param name="ToSecond">Внешние часы директора после вызова.</param>
/// <param name="LedgerSecond">Секунда, до которой обработан трафик-леджер.</param>
/// <param name="LastDirectorStepSecond">Секунда последнего выполненного шага директора.</param>
/// <param name="Clamped">Был ли горизонт обрезан лимитом за вызов.</param>
/// <param name="BudgetExhausted">Был ли исчерпан бюджет обновлений за вызов.</param>
/// <param name="LedgerSystemSteps">Выполнено шагов систем трафика.</param>
/// <param name="LedgerShipmentDeliveries">Обработано прибытий отправлений.</param>
/// <param name="ShipmentsDispatched">Создано отправлений.</param>
/// <param name="UnitsDispatched">Отправлено груза, единицы.</param>
/// <param name="UnitsDelivered">Доставлено груза, единицы.</param>
/// <param name="UnitsLost">Потеряно груза, единицы.</param>
/// <param name="NewsDelivered">Доставлено новостей.</param>
/// <param name="DirectorSteps">Выполнено шагов директора.</param>
/// <param name="ActiveSignals">Число активных сигналов дефицита после вызова.</param>
public readonly record struct WorldDirectorAdvanceResult(
    bool Enabled,
    long FromSecond,
    long ToSecond,
    long LedgerSecond,
    long LastDirectorStepSecond,
    bool Clamped,
    bool BudgetExhausted,
    int LedgerSystemSteps,
    int LedgerShipmentDeliveries,
    int ShipmentsDispatched,
    long UnitsDispatched,
    long UnitsDelivered,
    long UnitsLost,
    int NewsDelivered,
    int DirectorSteps,
    int ActiveSignals)
{
    /// <summary>Результат no-op для выключенного A-Life Phase 2a.</summary>
    public static WorldDirectorAdvanceResult Disabled(long second)
        => new(false, second, second, second, second, false, false, 0, 0, 0, 0, 0, 0, 0, 0, 0);
}

/// <summary>Снимок директора Phase 2a для UI/рынка/тестов (только чтение).</summary>
public sealed class WorldDirectorSnapshot
{
    /// <summary>Версия формата снимка Phase 2a.</summary>
    public const string FormatVersion = "darkspace-alife-phase2a-v1";

    /// <summary>Версия формата снимка.</summary>
    public string Version { get; init; } = FormatVersion;

    /// <summary>Включён ли слой.</summary>
    public bool Enabled { get; init; }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Версия контента.</summary>
    public int ContentVersion { get; init; }

    /// <summary>Версия правил.</summary>
    public int RulesetVersion { get; init; }

    /// <summary>Внешние часы директора, игровые секунды.</summary>
    public long ClockSeconds { get; init; }

    /// <summary>Секунда, до которой обработан трафик-леджер.</summary>
    public long LedgerSecond { get; init; }

    /// <summary>Секунда последнего шага директора.</summary>
    public long LastDirectorStepSecond { get; init; }

    /// <summary>Наблюдаемые системы в порядке упаковки ключа.</summary>
    public SystemKey[] ObservedSystems { get; init; } = Array.Empty<SystemKey>();

    /// <summary>Снимок трафик-леджера.</summary>
    public TrafficLedgerSnapshot Traffic { get; init; } = new();

    /// <summary>Активные сигналы дефицита в детерминированном порядке.</summary>
    public DeficitSignal[] Signals { get; init; } = Array.Empty<DeficitSignal>();

    /// <summary>Снимок ленты новостей текущей станции, если запрошен.</summary>
    public NewsBoardSnapshot? NewsBoard { get; init; }

    /// <summary>Всего выполнено шагов директора.</summary>
    public long DirectorStepsTotal { get; init; }

    /// <summary>Всего создано сигналов дефицита.</summary>
    public long SignalsCreatedTotal { get; init; }

    /// <summary>Всего снято сигналов дефицита.</summary>
    public long SignalsResolvedTotal { get; init; }
}

/// <summary>
/// Детерминированный директор Phase 2a: оркестрирует трафик-леджер, очередь новостей с задержкой
/// и сигналы дефицита для будущих динамических миссий.
/// </summary>
/// <remarks>
/// <para>
/// Директор не ссылается на <c>WorldSimulation</c>, <c>SimulationSnapshot</c>, рынок, UI или сеть:
/// его состояние и снимок полностью автономны и не меняют golden-регрессию и поведение Phase 0.
/// При <see cref="Enabled"/> = <see langword="false"/> (из <see cref="ALifeConfig"/>) все методы
/// продвижения и регистрации являются no-op, а сохранение остаётся валидным baseline.
/// </para>
/// <para>
/// Временная схема продвижения: на каждой границе <see cref="WorldDirectorConfig.DirectorStepSeconds"/>
/// сначала продвигается трафик-леджер (до границы), затем директор сканирует наблюдаемые станции и
/// формирует/обновляет <see cref="DeficitSignal"/>, публикует локальные и региональные новости с
/// задержкой, после чего продвигается очередь новостей. В конце вызова леджер и очередь добираются
/// до целевой секунды. Бюджеты лишь откладывают работу, сохраняя хронологический порядок.
/// </para>
/// </remarks>
public sealed class WorldDirector
{
    private const ulong PurposeSignalId = 300;
    private const ulong PurposeRouteParams = 301;
    private const ulong PurposeHop = 302;
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;
    private const int SignalResolvedImportance = 400;
    private const int OtherSystemStationIndex = -1;
    private const int MinRouteCapacity = 4;
    private const int RouteCapacityVariation = 5;
    private const int MinShipCapacity = 2;
    private const int ShipCapacityVariation = 4;
    private const int MaxWireRiskPermille = 700;
    private const int MinWireRiskPermille = 20;

    private readonly SortedDictionary<ulong, ObservedSystem> _observed = new();
    private readonly SortedDictionary<(ulong SystemPacked, int CommodityId), DeficitSignal> _signals = new();
    private readonly ALifeConfig _alifeConfig;
    private readonly WorldDirectorConfig _config;
    private readonly TrafficLedger _ledger;
    private readonly NewsQueue _news;
    private long _clockSecond;
    private long _lastDirectorStepSecond;
    private bool _routesDirty = true;
    private long _directorStepsTotal;
    private long _signalsCreatedTotal;
    private long _signalsResolvedTotal;

    /// <summary>Базовая конфигурация A-Life (флаг <see cref="ALifeConfig.Enabled"/> и версии).</summary>
    public ALifeConfig LifeConfig => _alifeConfig;

    /// <summary>Конфигурация Phase 2a (шаги, бюджеты, задержки новостей, пороги сигналов).</summary>
    public WorldDirectorConfig Config => _config;

    /// <summary>Включён ли слой.</summary>
    public bool Enabled { get; }

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Версия контента.</summary>
    public int ContentVersion { get; }

    /// <summary>Версия правил.</summary>
    public int RulesetVersion { get; }

    /// <summary>Корневой сид A-Life.</summary>
    public ulong RootSeed { get; }

    /// <summary>Внешние часы директора, игровые секунды.</summary>
    public long ClockSeconds => _clockSecond;

    /// <summary>Секунда последнего выполненного шага директора.</summary>
    public long LastDirectorStepSecond => _lastDirectorStepSecond;

    /// <summary>Число наблюдаемых систем.</summary>
    public int ObservedSystemCount => _observed.Count;

    /// <summary>Число активных сигналов дефицита.</summary>
    public int ActiveSignalCount => _signals.Count;

    /// <summary>Трафик-леджер директора (для чтения снимков; мутировать напрямую не следует).</summary>
    public TrafficLedger Ledger => _ledger;

    /// <summary>Очередь новостей с задержкой (для чтения снимков; мутировать напрямую не следует).</summary>
    public NewsQueue News => _news;

    /// <summary>Создаёт директора Phase 2a.</summary>
    /// <param name="config">Базовая конфигурация A-Life; <c>Enabled=false</c> — no-op.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="directorConfig">Конфигурация Phase 2a (по умолчанию <see cref="WorldDirectorConfig.Default"/>).</param>
    /// <param name="startSecond">Стартовая игровая секунда (≥ 0).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="config"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если конфигурация или время некорректны.</exception>
    public WorldDirector(
        ALifeConfig config,
        ulong worldSeed,
        WorldDirectorConfig? directorConfig = null,
        long startSecond = 0)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();
        if (startSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(startSecond), startSecond, "Стартовое время не может быть отрицательным.");
        }

        _alifeConfig = config;
        _config = directorConfig ?? WorldDirectorConfig.Default;
        _config.Validate();
        Enabled = config.Enabled;
        WorldSeed = worldSeed;
        ContentVersion = config.ContentVersion;
        RulesetVersion = config.RulesetVersion;
        RootSeed = ALifeSeeds.Root(worldSeed, ContentVersion, RulesetVersion);
        _ledger = new TrafficLedger(worldSeed, _config, ContentVersion, RulesetVersion, startSecond);
        _news = new NewsQueue(worldSeed, _config, ContentVersion, RulesetVersion, startSecond);
        _clockSecond = startSecond;
        _lastDirectorStepSecond = (startSecond / Config.DirectorStepSeconds) * Config.DirectorStepSeconds;
    }

    /// <summary>
    /// Регистрирует наблюдаемую систему, выводя её статические признаки из генераторов/сида.
    /// </summary>
    /// <param name="key">Ключ системы.</param>
    /// <returns><see langword="true"/>, если система добавлена.</returns>
    public bool RegisterSystem(SystemKey key)
    {
        if (!Enabled)
        {
            return false;
        }

        ulong packed = key.Pack();
        if (_observed.ContainsKey(packed) || _observed.Count >= Config.MaxSystems)
        {
            return false;
        }

        if (!_ledger.EnsureSystem(key, active: true))
        {
            return false;
        }

        TrafficSystemSnapshot? snapshot = _ledger.GetSystemSnapshot(key);
        if (snapshot == null)
        {
            return false;
        }

        _observed.Add(packed, new ObservedSystem(key, snapshot.Economy, snapshot.Faction, snapshot.HasStation, snapshot.SystemName));
        _routesDirty = true;
        return true;
    }

    /// <summary>Регистрирует наблюдаемую систему с явно заданными признаками.</summary>
    /// <param name="key">Ключ системы.</param>
    /// <param name="economy">Тип экономики.</param>
    /// <param name="faction">Контролирующая фракция.</param>
    /// <param name="hasStation">Есть ли станция.</param>
    /// <param name="systemName">Имя системы (пустое заменяется ключом).</param>
    /// <returns><see langword="true"/>, если система добавлена.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если тип экономики/фракция вне диапазона.</exception>
    public bool RegisterSystem(
        SystemKey key,
        EconomyType economy,
        FactionType faction,
        bool hasStation = true,
        string? systemName = null)
    {
        if (!Enabled)
        {
            return false;
        }

        ulong packed = key.Pack();
        if (_observed.ContainsKey(packed) || _observed.Count >= Config.MaxSystems)
        {
            return false;
        }

        if (!_ledger.EnsureSystem(key, economy, faction, hasStation, systemName, active: true))
        {
            return false;
        }

        TrafficSystemSnapshot? snapshot = _ledger.GetSystemSnapshot(key);
        if (snapshot == null)
        {
            return false;
        }

        _observed.Add(packed, new ObservedSystem(key, snapshot.Economy, snapshot.Faction, snapshot.HasStation, snapshot.SystemName));
        _routesDirty = true;
        return true;
    }

    /// <summary>Возвращает наблюдаемые системы в порядке возрастания упакованного ключа.</summary>
    public IReadOnlyList<SystemKey> GetObservedSystems()
    {
        var keys = new List<SystemKey>(_observed.Count);
        foreach (KeyValuePair<ulong, ObservedSystem> pair in _observed)
        {
            keys.Add(pair.Value.Key);
        }

        return keys;
    }

    /// <summary>Пробуждает систему трафика (или добавляет её из сида) и обновляет время визита.</summary>
    public bool WakeSystem(SystemKey key, long now) => Enabled && _ledger.WakeSystem(key, now);

    /// <summary>Переводит систему трафика в спящий режим.</summary>
    public bool SleepSystem(SystemKey key) => Enabled && _ledger.SleepSystem(key);

    /// <summary>
    /// Детерминированно прокладывает маршруты между наблюдаемыми системами:
    /// произведённые товары ведут к ближайшей потребляющей системе, плюс абстрактные потоки
    /// (патрули/пираты/паломники) по профилю экономики и фракции.
    /// </summary>
    /// <returns>Сколько новых маршрутов добавлено.</returns>
    public int WireRoutes()
    {
        if (!Enabled)
        {
            return 0;
        }

        _routesDirty = false;
        var systems = new List<ObservedSystem>(_observed.Values);
        if (systems.Count < 2)
        {
            return 0;
        }

        int before = _ledger.RouteCount;
        int commodityCount = CommodityCatalog.Count;
        for (int i = 0; i < systems.Count; i++)
        {
            ObservedSystem from = systems[i];
            if (from.HasStation)
            {
                for (int id = 0; id < commodityCount; id++)
                {
                    if (!StationEconomyProfiles.IsProduced(from.Economy, id))
                    {
                        continue;
                    }

                    ObservedSystem? target = null;
                    for (int step = 1; step < systems.Count; step++)
                    {
                        ObservedSystem candidate = systems[(i + step) % systems.Count];
                        if (candidate.HasStation && StationEconomyProfiles.IsConsumed(candidate.Economy, id))
                        {
                            target = candidate;
                            break;
                        }
                    }

                    if (target == null)
                    {
                        continue;
                    }

                    ulong pairKey = from.Key.Pack() ^ ALifeSeeds.Mix(target.Key.Pack() + GoldenGamma);
                    ulong hash = ALifeSeeds.For(RootSeed, ALifeDomain.Director, pairKey, id, PurposeRouteParams, 0);
                    int capacity = MinRouteCapacity + (int)(hash % (ulong)RouteCapacityVariation);
                    int transit = 1 + (int)((hash >> 8) % 3UL);
                    int risk = ComputeWireRisk(from.Key, target.Key, hash >> 16);
                    _ledger.RegisterRoute(from.Key, target.Key, id, TrafficFlowKind.Goods, capacity, transit, risk);
                }
            }

            TrafficFlowKind? shipKind = SelectShipFlowKind(from);
            if (shipKind.HasValue)
            {
                ObservedSystem target = systems[(i + 1) % systems.Count];
                ulong pairKey = from.Key.Pack() ^ ALifeSeeds.Mix(target.Key.Pack() + GoldenGamma);
                ulong hash = ALifeSeeds.For(
                    RootSeed,
                    ALifeDomain.Director,
                    pairKey,
                    (int)shipKind.Value + 100,
                    PurposeRouteParams,
                    0);
                int capacity = MinShipCapacity + (int)(hash % (ulong)ShipCapacityVariation);
                int transit = 1 + (int)((hash >> 8) % 3UL);
                int risk = ComputeWireRisk(from.Key, target.Key, hash >> 16);
                _ledger.RegisterRoute(from.Key, target.Key, -1, shipKind.Value, capacity, transit, risk);
            }
        }

        return _ledger.RouteCount - before;
    }

    /// <summary>
    /// Продвигает трафик, сигналы дефицита и очередь новостей до <paramref name="targetSecond"/>.
    /// </summary>
    /// <remarks>
    /// При выключенном слое — no-op. Сдвиг внешних часов за вызов ограничен
    /// <see cref="WorldDirectorConfig.MaxAdvanceSecondsPerCall"/>. Бюджеты трафика, новостей и директора
    /// ограничивают работу за вызов; при исчерпании <see cref="WorldDirectorAdvanceResult.BudgetExhausted"/>
    /// равен <see langword="true"/>, а повторный вызов с той же целью продолжает работу с прежнего места.
    /// </remarks>
    public WorldDirectorAdvanceResult AdvanceTo(long targetSecond)
    {
        if (!Enabled)
        {
            return WorldDirectorAdvanceResult.Disabled(_clockSecond);
        }

        if (_routesDirty)
        {
            WireRoutes();
        }

        long from = _clockSecond;
        long effectiveTarget = from;
        bool clamped = false;
        if (targetSecond > from)
        {
            long cap = from > long.MaxValue - Config.MaxAdvanceSecondsPerCall
                ? long.MaxValue
                : from + Config.MaxAdvanceSecondsPerCall;
            if (targetSecond > cap)
            {
                effectiveTarget = cap;
                clamped = true;
            }
            else
            {
                effectiveTarget = targetSecond;
            }
        }

        int systemBudget = Config.MaxLedgerSystemStepsPerAdvance;
        int shipmentBudget = Config.MaxLedgerShipmentStepsPerAdvance;
        int newsBudget = Config.MaxNewsDeliveriesPerAdvance;
        int directorBudget = Config.MaxDirectorStepsPerAdvance;

        int ledgerSystemSteps = 0;
        int ledgerShipmentDeliveries = 0;
        int shipmentsDispatched = 0;
        int newsDelivered = 0;
        int directorSteps = 0;
        long unitsDispatched = 0;
        long unitsDelivered = 0;
        long unitsLost = 0;
        bool budgetExhausted = false;
        bool stopped = false;

        long nextBoundary = _lastDirectorStepSecond > long.MaxValue - Config.DirectorStepSeconds
            ? long.MaxValue
            : _lastDirectorStepSecond + Config.DirectorStepSeconds;
        while (nextBoundary <= effectiveTarget)
        {
            TrafficLedgerAdvanceResult ledgerStep = _ledger.AdvanceToWithBudget(nextBoundary, ref systemBudget, ref shipmentBudget);
            AccumulateLedger(
                ledgerStep,
                ref ledgerSystemSteps,
                ref ledgerShipmentDeliveries,
                ref shipmentsDispatched,
                ref unitsDispatched,
                ref unitsDelivered,
                ref unitsLost);
            if (ledgerStep.BudgetExhausted || ledgerStep.ToSecond < nextBoundary)
            {
                budgetExhausted = true;
                stopped = true;
                break;
            }

            if (directorBudget <= 0)
            {
                budgetExhausted = true;
                stopped = true;
                break;
            }

            StepDirector(nextBoundary);
            directorBudget--;
            directorSteps++;

            NewsQueueAdvanceResult newsStep = _news.AdvanceToWithBudget(nextBoundary, ref newsBudget);
            newsDelivered += newsStep.Delivered;
            _lastDirectorStepSecond = nextBoundary;
            if (newsStep.BudgetExhausted)
            {
                budgetExhausted = true;
                stopped = true;
                break;
            }

            if (nextBoundary == long.MaxValue)
            {
                break;
            }

            nextBoundary += Config.DirectorStepSeconds;
        }

        if (!stopped)
        {
            TrafficLedgerAdvanceResult tailLedger = _ledger.AdvanceToWithBudget(effectiveTarget, ref systemBudget, ref shipmentBudget);
            AccumulateLedger(
                tailLedger,
                ref ledgerSystemSteps,
                ref ledgerShipmentDeliveries,
                ref shipmentsDispatched,
                ref unitsDispatched,
                ref unitsDelivered,
                ref unitsLost);
            if (tailLedger.BudgetExhausted || tailLedger.ToSecond < effectiveTarget)
            {
                budgetExhausted = true;
            }

            NewsQueueAdvanceResult tailNews = _news.AdvanceToWithBudget(effectiveTarget, ref newsBudget);
            newsDelivered += tailNews.Delivered;
            if (tailNews.BudgetExhausted)
            {
                budgetExhausted = true;
            }
        }

        _clockSecond = effectiveTarget;
        return new WorldDirectorAdvanceResult(
            true,
            from,
            _clockSecond,
            _ledger.LastSecond,
            _lastDirectorStepSecond,
            clamped,
            budgetExhausted,
            ledgerSystemSteps,
            ledgerShipmentDeliveries,
            shipmentsDispatched,
            unitsDispatched,
            unitsDelivered,
            unitsLost,
            newsDelivered,
            directorSteps,
            _signals.Count);
    }

    /// <summary>Возвращает активные сигналы дефицита в детерминированном порядке приоритета.</summary>
    public IReadOnlyList<DeficitSignal> GetDeficitSignals()
    {
        var list = new List<DeficitSignal>(_signals.Values);
        list.Sort(CompareSignalDisplay);
        return list;
    }

    /// <summary>Возвращает активный сигнал дефицита для системы и товара или <see langword="null"/>.</summary>
    public DeficitSignal? GetDeficitSignal(SystemKey system, int commodityId)
    {
        return _signals.TryGetValue((system.Pack(), commodityId), out DeficitSignal? signal) ? signal : null;
    }

    /// <summary>Строит снимок ленты новостей для CRT-табло/слухов (только доставленные новости).</summary>
    public NewsBoardSnapshot CaptureNewsBoard(SystemKey destination, int stationIndex = 0, int maxCount = 4)
        => _news.CaptureBoard(destination, stationIndex, maxCount);

    /// <summary>Захватывает снимок директора Phase 2a (трафик, сигналы, необязательная лента станции).</summary>
    /// <param name="currentSystem">Необязательная система для снимка ленты новостей.</param>
    /// <param name="stationIndex">Индекс станции для ленты.</param>
    public WorldDirectorSnapshot CaptureSnapshot(SystemKey? currentSystem = null, int stationIndex = 0)
    {
        var observed = new SystemKey[_observed.Count];
        int index = 0;
        foreach (KeyValuePair<ulong, ObservedSystem> pair in _observed)
        {
            observed[index++] = pair.Value.Key;
        }

        var signals = GetDeficitSignals();
        var signalArray = new DeficitSignal[signals.Count];
        for (int i = 0; i < signals.Count; i++)
        {
            signalArray[i] = signals[i];
        }

        return new WorldDirectorSnapshot
        {
            Enabled = Enabled,
            WorldSeed = WorldSeed,
            ContentVersion = ContentVersion,
            RulesetVersion = RulesetVersion,
            ClockSeconds = _clockSecond,
            LedgerSecond = _ledger.LastSecond,
            LastDirectorStepSecond = _lastDirectorStepSecond,
            ObservedSystems = observed,
            Traffic = _ledger.CaptureSnapshot(),
            Signals = signalArray,
            NewsBoard = Enabled && currentSystem.HasValue ? _news.CaptureBoard(currentSystem.Value, stationIndex) : null,
            DirectorStepsTotal = _directorStepsTotal,
            SignalsCreatedTotal = _signalsCreatedTotal,
            SignalsResolvedTotal = _signalsResolvedTotal,
        };
    }

    /// <summary>Захватывает сохраняемое состояние директора Phase 2a.</summary>
    public WorldDirectorSaveState CaptureSave()
    {
        var state = new WorldDirectorSaveState
        {
            SchemaVersion = WorldDirectorSaveState.CurrentSchemaVersion,
            ContentVersion = ContentVersion,
            RulesetVersion = RulesetVersion,
            WorldSeed = WorldSeed,
            Enabled = Enabled,
            ClockSeconds = _clockSecond,
            LastDirectorStepSecond = _lastDirectorStepSecond,
            RoutesPending = _routesDirty,
            Ledger = _ledger.CaptureSave(),
            News = _news.CaptureSave(),
            DirectorStepsTotal = _directorStepsTotal,
            SignalsCreatedTotal = _signalsCreatedTotal,
            SignalsResolvedTotal = _signalsResolvedTotal,
        };

        foreach (KeyValuePair<ulong, ObservedSystem> pair in _observed)
        {
            ObservedSystem system = pair.Value;
            state.ObservedSystems.Add(new DirectorObservedSystemSaveData
            {
                GalaxyIndex = system.Key.GalaxyIndex,
                SystemIndex = system.Key.SystemIndex,
                Economy = system.Economy,
                Faction = system.Faction,
                HasStation = system.HasStation,
                SystemName = system.SystemName,
            });
        }

        foreach (KeyValuePair<(ulong SystemPacked, int CommodityId), DeficitSignal> pair in _signals)
        {
            DeficitSignal signal = pair.Value;
            state.Signals.Add(new DirectorDeficitSignalSaveData
            {
                SignalId = signal.SignalId,
                GalaxyIndex = signal.System.GalaxyIndex,
                SystemIndex = signal.System.SystemIndex,
                StationIndex = signal.StationIndex,
                SystemName = signal.SystemName,
                CommodityId = signal.CommodityId,
                CommodityName = signal.CommodityName,
                TargetStock = signal.TargetStock,
                Stock = signal.Stock,
                DeviationPermille = signal.DeviationPermille,
                GapUnits = signal.GapUnits,
                RequestedVolumeUnits = signal.RequestedVolumeUnits,
                UrgencyPermille = signal.UrgencyPermille,
                RiskPermille = signal.RiskPermille,
                RewardCredits = signal.RewardCredits,
                CreatedSecond = signal.CreatedSecond,
                UpdatedSecond = signal.UpdatedSecond,
                ExpiresSecond = signal.ExpiresSecond,
            });
        }

        return state;
    }

    /// <summary>Сериализует состояние директора Phase 2a в JSON (детерминированно, инвариантная культура).</summary>
    public string WriteState() => WorldDirectorSaveState.ToJson(CaptureSave());

    /// <summary>Восстанавливает состояние директора из DTO с полной валидацией.</summary>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если состояние повреждено или несовместимо.</exception>
    public void RestoreFromSave(WorldDirectorSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.SchemaVersion != WorldDirectorSaveState.CurrentSchemaVersion)
        {
            throw new InvalidDataException($"Неподдерживаемая версия схемы директора A-Life: {state.SchemaVersion}.");
        }

        if (state.ContentVersion != ContentVersion || state.RulesetVersion != RulesetVersion)
        {
            throw new InvalidDataException("Версии контента/правил сохранения директора A-Life не совпадают с конфигурацией.");
        }

        if (state.WorldSeed != WorldSeed)
        {
            throw new InvalidDataException("Мировой сид сохранения директора A-Life не совпадает.");
        }

        if (state.ClockSeconds < 0 || state.LastDirectorStepSecond < 0
            || state.DirectorStepsTotal < 0 || state.SignalsCreatedTotal < 0 || state.SignalsResolvedTotal < 0)
        {
            throw new InvalidDataException("Некорректные часы/счётчики директора A-Life в сохранении.");
        }

        if (state.Ledger == null || state.News == null || state.ObservedSystems == null || state.Signals == null)
        {
            throw new InvalidDataException("Сохранение директора A-Life не содержит обязательных секций.");
        }

        if (state.ObservedSystems.Count > Config.MaxSystems || state.Signals.Count > Config.MaxDeficitSignals)
        {
            throw new InvalidDataException("Превышены лимиты наблюдаемых систем/сигналов директора в сохранении.");
        }

        _ledger.RestoreFromSave(state.Ledger);
        _news.RestoreFromSave(state.News);

        var observed = new SortedDictionary<ulong, ObservedSystem>();
        foreach (DirectorObservedSystemSaveData? data in state.ObservedSystems)
        {
            if (data == null)
            {
                throw new InvalidDataException("Пустая запись наблюдаемой системы директора.");
            }

            if (data.GalaxyIndex < 0 || data.SystemIndex < 0)
            {
                throw new InvalidDataException("Некорректный ключ наблюдаемой системы директора.");
            }

            if (!Enum.IsDefined(typeof(EconomyType), data.Economy) || !Enum.IsDefined(typeof(FactionType), data.Faction))
            {
                throw new InvalidDataException("Неизвестная экономика/фракция наблюдаемой системы директора.");
            }

            var key = new SystemKey(data.GalaxyIndex, data.SystemIndex);
            if (observed.ContainsKey(key.Pack()))
            {
                throw new InvalidDataException("Дубликат наблюдаемой системы директора.");
            }

            if (!_ledger.HasSystem(key))
            {
                throw new InvalidDataException("Наблюдаемая система директора отсутствует в трафик-леджере.");
            }

            observed.Add(key.Pack(), new ObservedSystem(
                key,
                data.Economy,
                data.Faction,
                data.HasStation,
                data.SystemName ?? string.Empty));
        }

        var signals = new SortedDictionary<(ulong SystemPacked, int CommodityId), DeficitSignal>();
        foreach (DirectorDeficitSignalSaveData? data in state.Signals)
        {
            if (data == null)
            {
                throw new InvalidDataException("Пустая запись сигнала дефицита директора.");
            }

            if (data.GalaxyIndex < 0 || data.SystemIndex < 0 || data.StationIndex < 0)
            {
                throw new InvalidDataException("Некорректный ключ системы/станции в сигнале дефицита.");
            }

            if (data.CommodityId < 0 || data.CommodityId >= CommodityCatalog.Count)
            {
                throw new InvalidDataException("Некорректный товар в сигнале дефицита.");
            }

            if (data.TargetStock < 0 || data.Stock < 0 || data.GapUnits <= 0 || data.RequestedVolumeUnits <= 0
                || data.DeviationPermille < 0 || data.DeviationPermille > EconomyModel.MaxDeviationPermille
                || data.UrgencyPermille < 0 || data.UrgencyPermille > DeficitSignalModel.MaxPermille
                || data.RiskPermille < 0 || data.RiskPermille > DeficitSignalModel.MaxPermille
                || data.RewardCredits < 0 || data.RewardCredits > DeficitSignalModel.MaxRewardCredits
                || data.CreatedSecond < 0 || data.UpdatedSecond < data.CreatedSecond || data.ExpiresSecond < data.UpdatedSecond)
            {
                throw new InvalidDataException("Некорректные поля сигнала дефицита.");
            }

            var key = new SystemKey(data.GalaxyIndex, data.SystemIndex);
            if (!observed.ContainsKey(key.Pack()))
            {
                throw new InvalidDataException("Сигнал дефицита ссылается на ненаблюдаемую систему.");
            }

            var slot = (key.Pack(), data.CommodityId);
            if (signals.ContainsKey(slot))
            {
                throw new InvalidDataException("Дубликат сигнала дефицита для системы/товара.");
            }

            signals.Add(slot, new DeficitSignal(
                data.SignalId,
                key,
                data.StationIndex,
                data.SystemName ?? string.Empty,
                data.CommodityId,
                data.CommodityName ?? string.Empty,
                data.TargetStock,
                data.Stock,
                data.DeviationPermille,
                data.GapUnits,
                data.RequestedVolumeUnits,
                data.UrgencyPermille,
                data.RiskPermille,
                data.RewardCredits,
                data.CreatedSecond,
                data.UpdatedSecond,
                data.ExpiresSecond));
        }

        _observed.Clear();
        foreach (KeyValuePair<ulong, ObservedSystem> pair in observed)
        {
            _observed.Add(pair.Key, pair.Value);
        }

        _signals.Clear();
        foreach (KeyValuePair<(ulong SystemPacked, int CommodityId), DeficitSignal> pair in signals)
        {
            _signals.Add(pair.Key, pair.Value);
        }

        _clockSecond = state.ClockSeconds;
        _lastDirectorStepSecond = state.LastDirectorStepSecond;
        _routesDirty = state.RoutesPending;
        _directorStepsTotal = state.DirectorStepsTotal;
        _signalsCreatedTotal = state.SignalsCreatedTotal;
        _signalsResolvedTotal = state.SignalsResolvedTotal;
    }

    /// <summary>Восстанавливает директора из DTO состояния.</summary>
    /// <param name="config">Базовая конфигурация A-Life.</param>
    /// <param name="state">Сохранённое состояние директора.</param>
    /// <param name="directorConfig">Конфигурация Phase 2a (должна совпадать по версиям/сиду).</param>
    /// <exception cref="ArgumentNullException">Если конфигурация или состояние равны null.</exception>
    /// <exception cref="InvalidDataException">Если состояние несовместимо или повреждено.</exception>
    public static WorldDirector Restore(
        ALifeConfig config,
        WorldDirectorSaveState state,
        WorldDirectorConfig? directorConfig = null)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(state);
        var director = new WorldDirector(config, state.WorldSeed, directorConfig);
        director.RestoreFromSave(state);
        return director;
    }

    /// <summary>Читает директора Phase 2a из JSON, созданного <see cref="WriteState"/>.</summary>
    /// <exception cref="ArgumentNullException">Если JSON или конфигурация равны null.</exception>
    /// <exception cref="InvalidDataException">Если JSON повреждён или состояние несовместимо.</exception>
    public static WorldDirector ReadState(
        string json,
        ALifeConfig config,
        WorldDirectorConfig? directorConfig = null)
    {
        WorldDirectorSaveState state = WorldDirectorSaveState.FromJson(json);
        return Restore(config, state, directorConfig);
    }

    private static void AccumulateLedger(
        TrafficLedgerAdvanceResult result,
        ref int ledgerSystemSteps,
        ref int ledgerShipmentDeliveries,
        ref int shipmentsDispatched,
        ref long unitsDispatched,
        ref long unitsDelivered,
        ref long unitsLost)
    {
        ledgerSystemSteps += result.SystemSteps;
        ledgerShipmentDeliveries += result.ShipmentDeliveries;
        shipmentsDispatched += result.ShipmentsDispatched;
        unitsDispatched += result.UnitsDispatched;
        unitsDelivered += result.UnitsDelivered;
        unitsLost += result.UnitsLost;
    }

    private void StepDirector(long stepSecond)
    {
        _directorStepsTotal++;
        foreach (KeyValuePair<ulong, ObservedSystem> pair in _observed)
        {
            ObservedSystem observed = pair.Value;
            if (!observed.HasStation)
            {
                continue;
            }

            TrafficSystemSnapshot? snapshot = _ledger.GetSystemSnapshot(observed.Key);
            if (snapshot == null || !snapshot.HasStation)
            {
                continue;
            }

            int risk = DeficitSignalModel.ComputeRiskPermille(snapshot.SecurityPermille, snapshot.PirateHeatPermille);
            string systemName = string.IsNullOrWhiteSpace(snapshot.SystemName)
                ? observed.Key.ToString()
                : snapshot.SystemName;
            int commodityCount = CommodityCatalog.Count;
            for (int id = 0; id < commodityCount; id++)
            {
                int target = snapshot.TargetStock[id];
                int stock = snapshot.Stock[id];
                int gap = Math.Max(0, target - stock);
                int deviation = EconomyModel.ComputeDeviation(target, stock);
                var slot = (observed.Key.Pack(), id);
                if (gap >= Config.SignalMinGapUnits && deviation >= Config.SignalMinDeviationPermille)
                {
                    int urgency = DeficitSignalModel.ComputeUrgencyPermille(deviation, risk);
                    int volume = DeficitSignalModel.ComputeRequestedVolumeUnits(gap, Config.SignalMaxVolumeUnits);
                    int reward = DeficitSignalModel.ComputeRewardCredits(id, volume, urgency, risk);
                    string commodityName = CommodityCatalog.GetById(id).Name;
                    long expires = SaturatingAdd(stepSecond, Config.SignalMaxAgeSeconds);
                    if (_signals.TryGetValue(slot, out DeficitSignal? existing))
                    {
                        _signals[slot] = existing with
                        {
                            SystemName = systemName,
                            CommodityName = commodityName,
                            TargetStock = target,
                            Stock = stock,
                            DeviationPermille = deviation,
                            GapUnits = gap,
                            RequestedVolumeUnits = volume,
                            UrgencyPermille = urgency,
                            RiskPermille = risk,
                            RewardCredits = reward,
                            UpdatedSecond = stepSecond,
                            ExpiresSecond = expires,
                        };
                    }
                    else
                    {
                        ulong signalId = CreateSignalId(observed.Key, id, stepSecond);
                        var signal = new DeficitSignal(
                            signalId,
                            observed.Key,
                            0,
                            systemName,
                            id,
                            commodityName,
                            target,
                            stock,
                            deviation,
                            gap,
                            volume,
                            urgency,
                            risk,
                            reward,
                            stepSecond,
                            stepSecond,
                            expires);
                        _signals.Add(slot, signal);
                        _signalsCreatedTotal++;
                        PublishDeficitNews(signal);
                    }
                }
                else if (_signals.Remove(slot, out DeficitSignal? existing))
                {
                    _signalsResolvedTotal++;
                    PublishDeficitClearedNews(existing, stepSecond);
                }
            }
        }

        List<(ulong SystemPacked, int CommodityId)>? expired = null;
        foreach (KeyValuePair<(ulong SystemPacked, int CommodityId), DeficitSignal> pair in _signals)
        {
            if (pair.Value.ExpiresSecond <= stepSecond)
            {
                expired ??= new List<(ulong, int)>();
                expired.Add(pair.Key);
            }
        }

        if (expired != null)
        {
            for (int i = 0; i < expired.Count; i++)
            {
                _signals.Remove(expired[i]);
                _signalsResolvedTotal++;
            }
        }

        TrimSignals();
    }

    private void TrimSignals()
    {
        int overflow = _signals.Count - Config.MaxDeficitSignals;
        if (overflow <= 0)
        {
            return;
        }

        var list = new List<KeyValuePair<(ulong SystemPacked, int CommodityId), DeficitSignal>>(_signals);
        list.Sort(static (left, right) => CompareSignalAscending(left.Value, right.Value));
        for (int i = 0; i < overflow && i < list.Count; i++)
        {
            _signals.Remove(list[i].Key);
        }
    }

    private ulong CreateSignalId(SystemKey system, int commodityId, long stepSecond)
    {
        long epoch = stepSecond / Config.DirectorStepSeconds;
        ulong id = ALifeSeeds.For(RootSeed, ALifeDomain.Missions, system.Pack(), epoch, PurposeSignalId, commodityId);
        int salt = 1;
        while (SignalIdExists(id))
        {
            id = ALifeSeeds.For(RootSeed, ALifeDomain.Missions, system.Pack(), epoch, PurposeSignalId, commodityId + (salt * 1000));
            salt++;
        }

        return id;
    }

    private bool SignalIdExists(ulong signalId)
    {
        foreach (KeyValuePair<(ulong SystemPacked, int CommodityId), DeficitSignal> pair in _signals)
        {
            if (pair.Value.SignalId == signalId)
            {
                return true;
            }
        }

        return false;
    }

    private void PublishDeficitNews(DeficitSignal signal)
    {
        string text = string.Create(
            CultureInfo.InvariantCulture,
            $"Дефицит в системе {signal.SystemName}: «{signal.CommodityName}» — не хватает {signal.GapUnits} ед.");
        long expire = SaturatingAdd(signal.CreatedSecond, Config.NewsDefaultLifetimeSeconds);
        int importance = EconomyModel.Clamp(signal.UrgencyPermille, 0, 1000);
        ulong newsId = _news.EnqueueEvent(
            NewsCategory.Shortage,
            signal.CreatedSecond,
            "deficit-signal",
            text,
            signal.System,
            importance,
            expire,
            eventIndex: signal.CommodityId);
        _news.ScheduleDelivery(newsId, signal.System, NewsDeliveryChannel.Local, 0, signal.StationIndex);
        int recipients = 0;
        foreach (KeyValuePair<ulong, ObservedSystem> pair in _observed)
        {
            ObservedSystem target = pair.Value;
            if (target.Key == signal.System)
            {
                continue;
            }

            if (recipients >= Config.MaxNewsRecipientsPerEvent)
            {
                break;
            }

            int hops = ComputeHopDistance(signal.System, target.Key);
            _news.ScheduleDelivery(newsId, target.Key, NewsDeliveryChannel.Regional, hops, OtherSystemStationIndex);
            recipients++;
        }
    }

    private void PublishDeficitClearedNews(DeficitSignal signal, long second)
    {
        string text = string.Create(
            CultureInfo.InvariantCulture,
            $"Система {signal.SystemName}: дефицит «{signal.CommodityName}» спал.");
        long expire = SaturatingAdd(second, Config.NewsDefaultLifetimeSeconds);
        ulong newsId = _news.EnqueueEvent(
            NewsCategory.Shortage,
            second,
            "deficit-cleared",
            text,
            signal.System,
            SignalResolvedImportance,
            expire,
            eventIndex: 1000 + signal.CommodityId);
        _news.ScheduleDelivery(newsId, signal.System, NewsDeliveryChannel.Local, 0, signal.StationIndex);
    }

    private int ComputeWireRisk(SystemKey from, SystemKey to, ulong hash)
    {
        TrafficSystemSnapshot? fromSnapshot = _ledger.GetSystemSnapshot(from);
        TrafficSystemSnapshot? toSnapshot = _ledger.GetSystemSnapshot(to);
        int securityFrom = fromSnapshot?.SecurityPermille ?? 500;
        int pirateFrom = fromSnapshot?.PirateHeatPermille ?? 300;
        int securityTo = toSnapshot?.SecurityPermille ?? 500;
        int risk = DeficitSignalModel.ComputeRiskPermille(securityFrom, pirateFrom);
        risk += (500 - securityTo) / 5;
        risk += ALifeSeeds.Signed(hash, 80);
        return EconomyModel.Clamp(risk, MinWireRiskPermille, MaxWireRiskPermille);
    }

    private int ComputeHopDistance(SystemKey from, SystemKey to)
    {
        ulong pairKey = from.Pack() ^ ALifeSeeds.Mix(to.Pack() + GoldenGamma);
        ulong hash = ALifeSeeds.For(RootSeed, ALifeDomain.Director, pairKey, 0, PurposeHop, 0);
        int baseHops = from.GalaxyIndex == to.GalaxyIndex ? 1 : 2;
        return baseHops + (int)(hash % 3UL);
    }

    private static TrafficFlowKind? SelectShipFlowKind(ObservedSystem system)
    {
        if (system.Economy == EconomyType.Pirate)
        {
            return TrafficFlowKind.Pirate;
        }

        if (system.Economy == EconomyType.Religious)
        {
            return TrafficFlowKind.Pilgrim;
        }

        if (system.Faction == FactionType.EmpireOfDawn || system.Faction == FactionType.OrderOfKeepers)
        {
            return TrafficFlowKind.Patrol;
        }

        return null;
    }

    private static int CompareSignalDisplay(DeficitSignal a, DeficitSignal b)
    {
        int urgency = b.UrgencyPermille.CompareTo(a.UrgencyPermille);
        if (urgency != 0)
        {
            return urgency;
        }

        int reward = b.RewardCredits.CompareTo(a.RewardCredits);
        if (reward != 0)
        {
            return reward;
        }

        int system = a.System.Pack().CompareTo(b.System.Pack());
        return system != 0 ? system : a.CommodityId.CompareTo(b.CommodityId);
    }

    private static int CompareSignalAscending(DeficitSignal a, DeficitSignal b)
        => CompareSignalDisplay(b, a);

    private static long SaturatingAdd(long left, long right)
    {
        if (right > 0 && left > long.MaxValue - right)
        {
            return long.MaxValue;
        }

        return left + right;
    }

    private sealed class ObservedSystem
    {
        public ObservedSystem(SystemKey key, EconomyType economy, FactionType faction, bool hasStation, string systemName)
        {
            Key = key;
            Economy = economy;
            Faction = faction;
            HasStation = hasStation;
            SystemName = systemName;
        }

        public SystemKey Key { get; }

        public EconomyType Economy { get; }

        public FactionType Faction { get; }

        public bool HasStation { get; }

        public string SystemName { get; }
    }
}
