using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Economy;
using Newtonsoft.Json;

namespace DarkSpace.Core.ALife;

/// <summary>
/// Фасад детерминированного слоя A-Life Phase 0: часы, клетки систем, экономика станций,
/// фракции, новости-заглушки и мета-снимок.
/// </summary>
/// <remarks>
/// <para>
/// Полностью автономен: не ссылается на Godot, <c>WorldSimulation</c>, <c>SimulationSnapshot</c>
/// и golden-регрессию. При <see cref="Enabled"/> = <see langword="false"/> (значение по умолчанию)
/// все мутирующие методы являются no-op, а состояние остаётся пустым/детерминированным.
/// </para>
/// <para>
/// Вся логика целочисленная (permille/кредиты/секунды). Внутри нет <c>System.Random</c>,
/// <c>DateTime.Now</c> и строковых хешей .NET: случайность — stateless-хеши <see cref="ALifeSeeds"/>,
/// реальное время — только через инъецированный <c>Func&lt;DateTime&gt;</c> или параметр <c>DateTime</c>.
/// </para>
/// </remarks>
public sealed partial class LivingUniverse
{
    private const string DisabledHeadline = "A-Life выключен.";
    private const string UnknownCellHeadline = "Нет данных о системе.";
    private const string UnknownStationHeadline = "Станция не найдена.";

    private readonly SortedDictionary<ulong, SystemCellState> _cells = new();
    private readonly FactionState[] _factions = new FactionState[FactionState.FactionCount];
    private readonly List<WorldNewsItem> _news = new();
    private readonly Func<DateTime>? _utcNowProvider;
    private long _lastFactionStepSecond;

    /// <summary>Конфигурация слоя.</summary>
    public ALifeConfig Config { get; }

    /// <summary>Детерминированные часы A-Life (целые игровые секунды).</summary>
    public ALifeClock Clock { get; }

    /// <summary>Включён ли слой (по умолчанию <see langword="false"/>).</summary>
    public bool Enabled { get; }

    /// <summary>Включён ли опциональный слой звёздных войн Phase 3a (по умолчанию <see langword="false"/>).</summary>
    public bool WarsEnabled { get; }

    /// <summary>Общий мировой сид.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Версия контента из конфигурации.</summary>
    public int ContentVersion { get; }

    /// <summary>Версия правил из конфигурации.</summary>
    public int RulesetVersion { get; }

    /// <summary>Корневой сид A-Life (выводится из <see cref="WorldSeed"/> и версий).</summary>
    public ulong RootSeed { get; }

    /// <summary>Операционные счётчики (не влияют на состояние/digest).</summary>
    public ALifeMetrics Metrics { get; }

    /// <summary>Число материализованных (якорных) клеток.</summary>
    public int CellCount => _cells.Count;

    /// <summary>Создаёт (или восстанавливает из DTO) вселенную A-Life.</summary>
    /// <param name="config">Конфигурация; <c>Enabled=false</c> по умолчанию — no-op.</param>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="restored">Необязательное сохранённое состояние Phase 0.</param>
    /// <param name="utcNowProvider">Инъецированный источник UTC для режима <see cref="ALifeClockMode.RealTime"/>.</param>
    /// <param name="clockMode">Режим часов для нового мира.</param>
    /// <param name="startSecond">Стартовое игровое время нового мира, целые секунды.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="config"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если конфигурация или <paramref name="startSecond"/> некорректны.</exception>
    /// <exception cref="System.IO.InvalidDataException">Если сохранение несовместимо/повреждено.</exception>
    public LivingUniverse(
        ALifeConfig config,
        ulong worldSeed,
        ALifeSaveState? restored = null,
        Func<DateTime>? utcNowProvider = null,
        ALifeClockMode clockMode = ALifeClockMode.GameSeconds,
        long startSecond = 0)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();
        if (startSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(startSecond), startSecond, "Стартовое время не может быть отрицательным.");
        }

        Config = config;
        WorldSeed = worldSeed;
        ContentVersion = config.ContentVersion;
        RulesetVersion = config.RulesetVersion;
        RootSeed = ALifeSeeds.Root(worldSeed, ContentVersion, RulesetVersion);
        Enabled = config.Enabled;
        WarsEnabled = config.Enabled && config.Wars is { Enabled: true };
        _utcNowProvider = utcNowProvider;
        Metrics = new ALifeMetrics();

        if (restored != null)
        {
            ValidateRestoredSave(restored, worldSeed);
            DateTime? anchor = null;
            if (restored.ClockHasAnchor)
            {
                if (restored.ClockAnchorUtcTicks < 0 || restored.ClockAnchorUtcTicks > DateTime.MaxValue.Ticks)
                {
                    throw new System.IO.InvalidDataException("Некорректные UTC-тики якоря часов A-Life.");
                }

                anchor = new DateTime(restored.ClockAnchorUtcTicks, DateTimeKind.Utc);
            }

            Clock = new ALifeClock(restored.ClockSeconds, restored.ClockMode, anchor);
            _lastFactionStepSecond = restored.LastFactionStepSecond;
            RestoreFactionState(restored.Factions);
            RestoreCellState(restored.Cells);
            RestoreNewsState(restored.News);
            RestoreWarsState(restored.Wars);
        }
        else
        {
            Clock = new ALifeClock(startSecond, clockMode, null);
            _lastFactionStepSecond = (startSecond / Config.FactionStepSeconds) * Config.FactionStepSeconds;
            InitializeFactionState();
        }
    }

    /// <summary>
    /// Детерминированно доганяет мир до <paramref name="targetSecond"/> (игровые секунды).
    /// </summary>
    /// <remarks>
    /// <para>
    /// При выключенном слое — no-op. Сдвиг часов за один вызов ограничен
    /// <see cref="ALifeConfig.MaxAdvanceSecondsPerCall"/> (флаг <see cref="ALifeAdvanceResult.Clamped"/>).
    /// Работа клеток ограничена детерминированным лимитом <see cref="ALifeConfig.MaxCellStepsPerAdvance"/>;
    /// если бюджет исчерпан, отставшие бодрствующие клетки догоняются следующим вызовом (в том числе с тем же
    /// <paramref name="targetSecond"/>), итоговое состояние от разбиения на вызовы не зависит.
    /// </para>
    /// </remarks>
    public ALifeAdvanceResult AdvanceTo(long targetSecond)
    {
        if (!Enabled)
        {
            return ALifeAdvanceResult.Disabled(Clock.Seconds);
        }

        Metrics.AdvanceCalls++;
        long current = Clock.Seconds;
        long effectiveTarget;
        bool clamped = false;
        if (targetSecond > current)
        {
            long cap = current > long.MaxValue - Config.MaxAdvanceSecondsPerCall
                ? long.MaxValue
                : current + Config.MaxAdvanceSecondsPerCall;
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
        else
        {
            effectiveTarget = current;
        }

        return AdvanceWorld(current, effectiveTarget, clamped, advanceClock: true);
    }

    /// <summary>
    /// Продвигает игровые часы на <paramref name="seconds"/> (дробная часть отбрасывается через <c>floor(s + ε)</c>).
    /// </summary>
    public ALifeAdvanceResult Advance(double seconds)
    {
        if (!Enabled)
        {
            return ALifeAdvanceResult.Disabled(Clock.Seconds);
        }

        long whole = ALifeClock.FromSimTime(seconds);
        if (whole <= 0)
        {
            return ALifeAdvanceResult.NoOp(Clock.Seconds);
        }

        long current = Clock.Seconds;
        long target = current > long.MaxValue - whole ? long.MaxValue : current + whole;
        return AdvanceTo(target);
    }

    /// <summary>
    /// Продвигает часы по переданному UTC-моменту в режиме <see cref="ALifeClockMode.RealTime"/>.
    /// </summary>
    /// <param name="utcNow">Текущий момент UTC (передаётся снаружи; не DateTime.Now).</param>
    /// <exception cref="InvalidOperationException">Если часы не в режиме RealTime.</exception>
    public ALifeAdvanceResult Advance(DateTime utcNow)
    {
        if (!Enabled)
        {
            return ALifeAdvanceResult.Disabled(Clock.Seconds);
        }

        if (Clock.Mode != ALifeClockMode.RealTime)
        {
            throw new InvalidOperationException("Advance(DateTime) доступен только в режиме ALifeClockMode.RealTime.");
        }

        Metrics.AdvanceCalls++;
        long from = Clock.Seconds;
        bool clamped = false;
        if (Clock.HasAnchor)
        {
            long diffTicks = utcNow.Ticks - Clock.AnchorUtcTicks;
            if (diffTicks / TimeSpan.TicksPerSecond > Config.MaxAdvanceSecondsPerCall)
            {
                clamped = true;
            }
        }

        long delta = Clock.AdvanceRealTime(utcNow, Config.MaxAdvanceSecondsPerCall);
        if (delta <= 0)
        {
            return ALifeAdvanceResult.NoOp(from);
        }

        return AdvanceWorld(from, Clock.Seconds, clamped, advanceClock: false);
    }

    /// <summary>
    /// Продвигает RealTime-часы, читая текущий UTC из инъецированного провайдера.
    /// </summary>
    /// <exception cref="InvalidOperationException">Если слой не в RealTime-режиме или провайдер не задан.</exception>
    public ALifeAdvanceResult Advance()
    {
        if (!Enabled)
        {
            return ALifeAdvanceResult.Disabled(Clock.Seconds);
        }

        if (Clock.Mode != ALifeClockMode.RealTime)
        {
            throw new InvalidOperationException("Advance() без аргументов доступен только в режиме ALifeClockMode.RealTime.");
        }

        if (_utcNowProvider == null)
        {
            throw new InvalidOperationException("Инъецированный провайдер UTC-времени не задан.");
        }

        return Advance(_utcNowProvider());
    }

    /// <summary>
    /// Пробуждает клетку системы на текущем времени часов (эквивалент <see cref="WakeSystem(SystemKey, long)"/>
    /// с <c>now = Clock.Seconds</c>).
    /// </summary>
    public bool WakeSystem(SystemKey key) => WakeSystem(key, Clock.Seconds);

    /// <summary>
    /// Пробуждает (материализует или догоняет) клетку системы и делает её активной.
    /// </summary>
    /// <param name="key">Ключ системы.</param>
    /// <param name="now">Текущая игровая секунда; ограничивается часами мира (не может быть в будущем).</param>
    /// <returns><see langword="true"/>, если клетка разбужена; <see langword="false"/> при выключенном A-Life.</returns>
    /// <remarks>
    /// Нетронутая клетка материализуется из сида на <paramref name="now"/> как базовое состояние без
    /// ретроспективной симуляции. Ранее якорная спящая клетка догоняется от <see cref="SystemCellState.LastEvaluatedSecond"/>
    /// до <paramref name="now"/> в пределах <see cref="ALifeConfig.MaxCellCatchUpStepsPerWake"/> шагов;
    /// остаток догоняется последующими вызовами Advance. Результат не зависит от порядка пробуждения клеток.
    /// </remarks>
    public bool WakeSystem(SystemKey key, long now)
    {
        if (!Enabled)
        {
            return false;
        }

        Metrics.WakeCalls++;
        long clock = Clock.Seconds;
        long effectiveNow = now < 0 ? 0 : (now > clock ? clock : now);
        ulong packed = key.Pack();
        if (_cells.TryGetValue(packed, out SystemCellState? existing))
        {
            existing.Active = true;
            existing.Anchored = true;
            if (effectiveNow > existing.LastVisitedSecond)
            {
                existing.LastVisitedSecond = effectiveNow;
            }

            if (effectiveNow > existing.LastEvaluatedSecond)
            {
                int remaining = Config.MaxCellCatchUpStepsPerWake;
                AdvanceCell(existing, effectiveNow, ref remaining);
            }

            return true;
        }

        SystemStaticInfo info = ALifeSystemStatics.Describe(WorldSeed, key);
        SystemCellState cell = MaterializeCell(info, effectiveNow);
        cell.Active = true;
        cell.Anchored = true;
        cell.LastVisitedSecond = effectiveNow;
        _cells.Add(packed, cell);
        EnforceWakeLimit(key);
        EnforceAnchoredLimit(key);
        return true;
    }

    /// <summary>Переводит клетку в спящий режим (состояние и якорь сохраняются, шаги не выполняются).</summary>
    /// <returns><see langword="true"/>, если клетка существовала и усыплена.</returns>
    public bool SleepSystem(SystemKey key)
    {
        if (!Enabled)
        {
            return false;
        }

        if (!_cells.TryGetValue(key.Pack(), out SystemCellState? cell))
        {
            return false;
        }

        cell.Active = false;
        return true;
    }

    /// <summary>
    /// Хук влияния сделки игрока (Phase 1 подключит его к <c>IWorldEffectSink</c>).
    /// </summary>
    /// <param name="stationKey">Ключ станции (индекс станции в Phase 0 только 0).</param>
    /// <param name="commodityId">Идентификатор товара QQ23.</param>
    /// <param name="quantity">Желаемое количество (положительное; клампится запасом/StockCap).</param>
    /// <param name="side">Покупка (запас ↓, давление цены ↑) или продажа (запас ↑, давление цены ↓).</param>
    /// <returns><see langword="true"/>, если сделка применена.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если товар вне каталога.</exception>
    public bool RecordTrade(StationKey stationKey, int commodityId, int quantity, ALifeTradeSide side)
    {
        if (!Enabled)
        {
            return false;
        }

        _ = CommodityCatalog.GetById(commodityId);
        if (quantity <= 0 || stationKey.StationIndex != 0)
        {
            return false;
        }

        if (side != ALifeTradeSide.Buy && side != ALifeTradeSide.Sell)
        {
            throw new ArgumentOutOfRangeException(nameof(side), side, "Неизвестная сторона сделки.");
        }

        SystemKey key = stationKey.System;
        if (!_cells.TryGetValue(key.Pack(), out SystemCellState? cell))
        {
            if (!WakeSystem(key, Clock.Seconds))
            {
                return false;
            }

            cell = _cells[key.Pack()];
        }

        if (!cell.HasStation || cell.Station == null)
        {
            return false;
        }

        StationState station = cell.Station;
        int baseTarget = Math.Max(station.BaseTarget[commodityId], 1);
        int applied;
        int biasSign;
        if (side == ALifeTradeSide.Buy)
        {
            applied = Math.Min(quantity, station.Stock[commodityId]);
            if (applied <= 0)
            {
                return false;
            }

            station.Stock[commodityId] -= applied;
            biasSign = 1;
        }
        else
        {
            applied = Math.Min(quantity, Config.StockCap - station.Stock[commodityId]);
            if (applied <= 0)
            {
                return false;
            }

            station.Stock[commodityId] += applied;
            biasSign = -1;
        }

        int delta = EconomyModel.ComputeTradeBiasDelta(applied, baseTarget);
        int bias = station.TradeBiasPermille[commodityId] + (biasSign * delta);
        station.TradeBiasPermille[commodityId] = EconomyModel.Clamp(bias, -Config.MaxTradeBiasPermille, Config.MaxTradeBiasPermille);
        if (Clock.Seconds > cell.LastVisitedSecond)
        {
            cell.LastVisitedSecond = Clock.Seconds;
        }

        Metrics.TradeApplications++;
        return true;
    }

    /// <summary>Возвращает ключи материализованных клеток в стабильном отсортированном порядке.</summary>
    public IReadOnlyList<SystemKey> GetCellKeys()
    {
        var keys = new List<SystemKey>(_cells.Count);
        foreach (KeyValuePair<ulong, SystemCellState> pair in _cells)
        {
            keys.Add(SystemKey.Unpack(pair.Key));
        }

        return keys;
    }

    /// <summary>Возвращает <see cref="SystemCellState.LastEvaluatedSecond"/> клетки или −1, если клетка не материализована.</summary>
    public long GetCellLastEvaluatedSecond(SystemKey key)
    {
        return _cells.TryGetValue(key.Pack(), out SystemCellState? cell) ? cell.LastEvaluatedSecond : -1;
    }

    /// <summary>Возвращает копию состояния фракции (не позволяет мутировать мир извне).</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если фракция вне диапазона.</exception>
    public FactionState GetFactionState(FactionType faction)
    {
        int index = (int)faction;
        if (index < 0 || index >= FactionState.FactionCount)
        {
            throw new ArgumentOutOfRangeException(nameof(faction), faction, "Неизвестная фракция.");
        }

        return _factions[index].Clone();
    }

    /// <summary>Возвращает наблюдаемый снимок станции или <see langword="null"/>, если клетка/станция не существует.</summary>
    /// <param name="key">Ключ системы.</param>
    /// <param name="stationIndex">Индекс станции (в Phase 0 поддерживается только 0).</param>
    public StationSnapshot? GetStationSnapshot(SystemKey key, int stationIndex = 0)
    {
        if (!Enabled || stationIndex != 0)
        {
            return null;
        }

        if (!_cells.TryGetValue(key.Pack(), out SystemCellState? cell))
        {
            return null;
        }

        if (!cell.HasStation || cell.Station == null)
        {
            return null;
        }

        return BuildStationSnapshot(cell, stationIndex);
    }

    /// <summary>Возвращает новости мира от новых к старым (детерминированный порядок).</summary>
    /// <param name="maxCount">Максимум записей (≤ 0 → пустой список).</param>
    public IReadOnlyList<WorldNewsItem> GetNews(int maxCount = 32)
    {
        if (!Enabled || maxCount <= 0 || _news.Count == 0)
        {
            return Array.Empty<WorldNewsItem>();
        }

        var list = new List<WorldNewsItem>(_news);
        list.Sort(CompareNewsNewestFirst);
        if (list.Count > maxCount)
        {
            list.RemoveRange(maxCount, list.Count - maxCount);
        }

        return list;
    }

    /// <summary>Возвращает новости конкретной системы от новых к старым.</summary>
    public IReadOnlyList<WorldNewsItem> GetNewsForSystem(SystemKey key, int maxCount = 32)
    {
        if (!Enabled || maxCount <= 0 || _news.Count == 0)
        {
            return Array.Empty<WorldNewsItem>();
        }

        var list = new List<WorldNewsItem>();
        foreach (WorldNewsItem item in _news)
        {
            if (item.SourceSystem == key)
            {
                list.Add(item);
            }
        }

        list.Sort(CompareNewsNewestFirst);
        if (list.Count > maxCount)
        {
            list.RemoveRange(maxCount, list.Count - maxCount);
        }

        return list;
    }

    /// <summary>
    /// Локальный заголовок станции/системы: последняя новость клетки либо сводка состояния с причиной.
    /// </summary>
    public string GetStationHeadline(SystemKey key, int stationIndex = 0)
    {
        if (!Enabled)
        {
            return DisabledHeadline;
        }

        if (stationIndex != 0)
        {
            return UnknownStationHeadline;
        }

        if (!_cells.TryGetValue(key.Pack(), out SystemCellState? cell))
        {
            return UnknownCellHeadline;
        }

        return BuildHeadline(cell);
    }

    /// <summary>
    /// Захватывает мета-снимок мира (отдельный от <c>SimulationSnapshot</c>).
    /// </summary>
    /// <param name="currentSystem">Необязательная текущая система для заполнения <see cref="WorldMetaSnapshot.CurrentStation"/>.</param>
    /// <param name="stationIndex">Индекс станции (0).</param>
    public WorldMetaSnapshot CaptureMeta(SystemKey? currentSystem = null, int stationIndex = 0)
    {
        var factions = new FactionMeta[FactionState.FactionCount];
        for (int i = 0; i < factions.Length; i++)
        {
            FactionState state = _factions[i];
            factions[i] = new FactionMeta
            {
                Faction = state.Faction,
                Treasury = state.Treasury,
                MilitaryStrength = state.MilitaryStrength,
                StabilityPermille = state.StabilityPermille,
                AggressionPermille = state.AggressionPermille,
                WarWearinessPermille = state.WarWearinessPermille,
                Goal = state.Goal,
                Relations = (int[])state.Relations.Clone(),
                LastStepSecond = state.LastStepSecond,
            };
        }

        var cells = new List<SystemCellMeta>(_cells.Count);
        foreach (KeyValuePair<ulong, SystemCellState> pair in _cells)
        {
            SystemCellState cell = pair.Value;
            cells.Add(new SystemCellMeta
            {
                Key = cell.Key,
                SystemName = cell.SystemName,
                HasStation = cell.HasStation,
                Economy = cell.Economy,
                ControllingFaction = cell.ControllingFaction,
                Flags = cell.Flags,
                SecurityPermille = cell.SecurityPermille,
                PirateHeatPermille = cell.PirateHeatPermille,
                HappinessPermille = cell.HappinessPermille,
                ProsperityPermille = cell.ProsperityPermille,
                Population = cell.Population,
                LastEvaluatedSecond = cell.LastEvaluatedSecond,
                Anchored = cell.Anchored,
                Active = cell.Active,
                SocialStepCounter = cell.SocialStepCounter,
                LocalDay = cell.LocalDay,
                NewsCount = cell.NewsCount,
                Station = cell.HasStation && cell.Station != null ? BuildStationSnapshot(cell, 0) : null,
            });
        }

        var sortedNews = new List<WorldNewsItem>(_news);
        sortedNews.Sort(CompareNewsChronological);
        StationSnapshot? current = currentSystem.HasValue
            ? GetStationSnapshot(currentSystem.Value, stationIndex)
            : null;
        return new WorldMetaSnapshot
        {
            ClockSeconds = Clock.Seconds,
            WorldSeed = WorldSeed,
            ContentVersion = ContentVersion,
            RulesetVersion = RulesetVersion,
            Factions = factions,
            Cells = cells.ToArray(),
            News = sortedNews.ToArray(),
            CurrentStation = current,
        };
    }

    /// <summary>
    /// Захватывает placeholder-дельту относительно базового снимка меты (Phase 0).
    /// </summary>
    /// <exception cref="ArgumentNullException">Если <paramref name="baseline"/> равен <see langword="null"/>.</exception>
    public WorldDelta CaptureDelta(WorldMetaSnapshot baseline)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        if (!Enabled)
        {
            return new WorldDelta { FromSecond = baseline.ClockSeconds, ToSecond = Clock.Seconds };
        }

        WorldMetaSnapshot current = CaptureMeta();
        var baselineCells = new Dictionary<ulong, SystemCellMeta>();
        foreach (SystemCellMeta cell in baseline.Cells)
        {
            baselineCells[cell.Key.Pack()] = cell;
        }

        var changed = new List<SystemKey>();
        foreach (SystemCellMeta cell in current.Cells)
        {
            if (!baselineCells.TryGetValue(cell.Key.Pack(), out SystemCellMeta? oldCell) || !CellMetaEquals(oldCell, cell))
            {
                changed.Add(cell.Key);
            }
        }

        var oldNewsIds = new HashSet<ulong>();
        foreach (WorldNewsItem item in baseline.News)
        {
            oldNewsIds.Add(item.NewsId);
        }

        var newIds = new List<ulong>();
        foreach (WorldNewsItem item in current.News)
        {
            if (!oldNewsIds.Contains(item.NewsId))
            {
                newIds.Add(item.NewsId);
            }
        }

        newIds.Sort();
        return new WorldDelta
        {
            FromSecond = baseline.ClockSeconds,
            ToSecond = current.ClockSeconds,
            ChangedCells = changed.ToArray(),
            NewNewsIds = newIds.ToArray(),
        };
    }

    /// <summary>Вычисляет SHA-256 меты мира (без текущей станции).</summary>
    public string ComputeMetaDigest() => WorldMetaDigest.Compute(CaptureMeta());

    private static bool CellMetaEquals(SystemCellMeta a, SystemCellMeta b)
    {
        string left = JsonConvert.SerializeObject(a, MetaCompareSettings);
        string right = JsonConvert.SerializeObject(b, MetaCompareSettings);
        return string.Equals(left, right, StringComparison.Ordinal);
    }

    private static readonly JsonSerializerSettings MetaCompareSettings = new()
    {
        Formatting = Formatting.None,
        Culture = CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None,
    };

    private static int CompareNewsChronological(WorldNewsItem a, WorldNewsItem b)
    {
        int created = a.CreatedSecond.CompareTo(b.CreatedSecond);
        if (created != 0)
        {
            return created;
        }

        int source = a.SourceSystem.Pack().CompareTo(b.SourceSystem.Pack());
        if (source != 0)
        {
            return source;
        }

        return a.NewsId.CompareTo(b.NewsId);
    }

    private static int CompareNewsNewestFirst(WorldNewsItem a, WorldNewsItem b)
        => CompareNewsChronological(b, a);
}
