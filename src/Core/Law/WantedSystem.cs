using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Law;

/// <summary>
/// Детерминированная система права и розыска Phase 0: уровни 0…5+, доказательства, свидетели,
/// камеры, штрафы, реакция патрулей, станционные инциденты и способы сброса розыска.
/// </summary>
/// <remarks>
/// <para>
/// Автономный модуль без интеграции в <c>WorldSimulation</c>, <c>SimulationSnapshot</c>, golden,
/// UI, сеть и сейв: наружу отдаются данные (<see cref="WantedResponsePlan"/>,
/// <see cref="WantedIncidentResult"/>, <see cref="WantedResetResult"/>, <see cref="WantedSnapshot"/>).
/// Фракционные данные читаются через <see cref="IFactionStandingSource"/> и не изменяются.
/// </para>
/// <para>
/// Модель «жара»: сумма <see cref="WantedEvidence.RemainingMilli"/> активных доказательств.
/// Уровень — ступень по порогам <see cref="WantedConfig.LevelThresholdsMilli"/>; затухание
/// уменьшает старые записи первыми, истечение срока удаляет запись. Всё детерминировано:
/// время передаётся явно (<see cref="AdvanceTo"/>/<see cref="Tick"/>), броски — stateless-хеши
/// <see cref="LawSeeds"/> от мирового сида, версий, уровня, секунды и счётчика попыток.
/// </para>
/// </remarks>
public sealed class WantedSystem
{
    private readonly WantedConfig _config;
    private readonly ulong _root;
    private readonly ulong _worldSeed;
    private readonly IFactionStandingSource _standings;
    private readonly List<WantedEvidence> _evidence = new();

    private long _currentSecond;
    private LawJurisdictionKind _jurisdiction = LawJurisdictionKind.Frontier;
    private PrisonStatus _prisonStatus = PrisonStatus.Free;
    private long _detainedUntil;
    private long _searchWindowUntil;
    private long _lastCrimeSecond;
    private long _quietSinceSecond;
    private long _nextScanSecond;
    private long _bribeCooldownUntil;
    private long _transponderCooldownUntil;
    private long _transponderGraceUntil;
    private long _amnestyCooldownUntil;
    private long _lastResetSecond;
    private ulong _transponderId;
    private long _sequence;
    private int _prisonRecords;
    private int _incidents;
    private int _suppressed;
    private int _mitigated;
    private int _resetAttempts;
    private int _fineDueCredits;
    private bool _hidden;

    /// <summary>Создаёт систему розыска с заданным мировым сидом.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="config">Настройки; <see langword="null"/> — по умолчанию.</param>
    /// <param name="standings">Источник фракционных отношений; <see langword="null"/> — нейтральный.</param>
    /// <param name="startSecond">Стартовая игровая секунда (≥ 0).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если стартовая секунда отрицательна.</exception>
    public WantedSystem(
        ulong worldSeed,
        WantedConfig? config = null,
        IFactionStandingSource? standings = null,
        long startSecond = 0)
    {
        if (startSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(startSecond), startSecond, "Стартовая секунда не может быть отрицательной.");
        }

        _worldSeed = worldSeed;
        _config = (config ?? new WantedConfig()).Normalize();
        _standings = standings ?? NeutralFactionStandingSource.Instance;
        _root = LawSeeds.Root(worldSeed, _config.ContentVersion, _config.RulesetVersion);
        _currentSecond = startSecond;
        _quietSinceSecond = startSecond;
        _transponderId = LawSeeds.For(_root, LawSeedPurpose.TransponderInit, 0UL, startSecond, 0);
        if (_transponderId == 0UL)
        {
            _transponderId = 1UL;
        }
    }

    /// <summary>Фабричный алиас конструктора.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="config">Настройки; <see langword="null"/> — по умолчанию.</param>
    /// <param name="standings">Источник фракционных отношений; <see langword="null"/> — нейтральный.</param>
    /// <param name="startSecond">Стартовая игровая секунда (≥ 0).</param>
    public static WantedSystem Create(
        ulong worldSeed,
        WantedConfig? config = null,
        IFactionStandingSource? standings = null,
        long startSecond = 0)
        => new(worldSeed, config, standings, startSecond);

    /// <summary>Нормализованная конфигурация модуля.</summary>
    public WantedConfig Config => _config;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed => _worldSeed;

    /// <summary>Корневой сид модуля.</summary>
    public ulong SeedRoot => _root;

    /// <summary>Текущая игровая секунда.</summary>
    public long CurrentSecond => _currentSecond;

    /// <summary>Текущая юрисдикция (влияет на затухание, штрафы и доступные способы сброса).</summary>
    public LawJurisdictionKind Jurisdiction => _jurisdiction;

    /// <summary>Текущий уровень розыска (0…<see cref="WantedConfig.MaxLevel"/>).</summary>
    public int Level => LawCatalog.LevelForHeat(HeatMilli, _config.MaxLevel, _config.LevelThresholdsMilli);

    /// <summary>Суммарный «жар» розыска в милли-единицах (1000 = 1 балл).</summary>
    public long HeatMilli
    {
        get
        {
            long total = 0L;
            for (int i = 0; i < _evidence.Count; i++)
            {
                total += _evidence[i].RemainingMilli;
            }

            return total;
        }
    }

    /// <summary>Число активных записей доказательств.</summary>
    public int EvidenceCount => _evidence.Count;

    /// <summary>Копии активных доказательств (от старых к новым).</summary>
    public IReadOnlyList<WantedEvidence> Evidence
    {
        get
        {
            var copy = new WantedEvidence[_evidence.Count];
            for (int i = 0; i < _evidence.Count; i++)
            {
                copy[i] = _evidence[i].Clone();
            }

            return copy;
        }
    }

    /// <summary>Состояние заключения.</summary>
    public PrisonStatus PrisonStatus => _prisonStatus;

    /// <summary>Секунда окончания срока заключения (0 — срок не назначен).</summary>
    public long DetainedUntilSecond => _detainedUntil;

    /// <summary>Сколько сроков игрок уже отбыл.</summary>
    public int PrisonRecords => _prisonRecords;

    /// <summary>Текущий транспондер корабля.</summary>
    public ulong TransponderId => _transponderId;

    /// <summary>Задолженность по штрафам в кредитах.</summary>
    public int FineDueCredits => Level == 0 ? 0 : _fineDueCredits;

    /// <summary>Скрыт ли игрок (укрытие/фронтир): затухание ускоряется, сканирование не срабатывает.</summary>
    public bool IsHidden => _hidden;

    /// <summary>Секунда последнего записанного правонарушения.</summary>
    public long LastCrimeSecond => _lastCrimeSecond;

    /// <summary>Секунда начала «тишины» (последнее правонарушение или сброс).</summary>
    public long QuietSinceSecond => _quietSinceSecond;

    /// <summary>Секунда, до которой действует активный поиск.</summary>
    public long SearchWindowUntilSecond => _searchWindowUntil;

    /// <summary>Секунда следующего сканирования патрулём.</summary>
    public long NextScanSecond => _nextScanSecond;

    /// <summary>Всего записанных инцидентов.</summary>
    public int IncidentCount => _incidents;

    /// <summary>Сколько инцидентов подавлено юрисдикцией.</summary>
    public int SuppressedIncidentCount => _suppressed;

    /// <summary>Сколько инцидентов записано со смягчением.</summary>
    public int MitigatedIncidentCount => _mitigated;

    /// <summary>Меняет юрисдикцию (перелёт в другую систему/зону) и пересчитывает таймер сканирования.</summary>
    /// <param name="kind">Новая юрисдикция.</param>
    /// <param name="second">Игровая секунда; <see langword="null"/> — текущая.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если юрисдикция неизвестна или секунда отрицательна.</exception>
    public void SetJurisdiction(LawJurisdictionKind kind, long? second = null)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестная юрисдикция.");
        }

        if (second.HasValue && second.Value < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(second), second, "Секунда не может быть отрицательной.");
        }

        if (second.HasValue && second.Value > _currentSecond)
        {
            AdvanceTo(second.Value);
        }

        _jurisdiction = kind;
        _hidden = kind is LawJurisdictionKind.Frontier or LawJurisdictionKind.PirateHaven or LawJurisdictionKind.Lawless;
        _nextScanSecond = _currentSecond + GetScanIntervalSeconds();
    }

    /// <summary>
    /// Вычисляет тяжесть правонарушения в милли-единицах без записи в состояние.
    /// </summary>
    /// <param name="incident">Описание правонарушения.</param>
    /// <returns>Итоговая тяжесть с учётом юрисдикции, доказательств, репутации и прошлых сроков.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если причина розыска неизвестна.</exception>
    public int GetIncidentSeverityMilli(WantedIncident incident)
    {
        ArgumentNullException.ThrowIfNull(incident);
        WantedReasonProfile profile = LawCatalog.GetReasonProfile(incident.Reason);
        LawJurisdictionPolicy policy = LawCatalog.GetJurisdictionPolicy(incident.Jurisdiction);
        int reputation = LawStandingRules.TryGetReputation(_standings, incident.AuthorityFaction);
        int sensitivity = LawStandingRules.EnforcementSensitivityPermille(
            _standings,
            incident.AuthorityFaction,
            incident.VictimFaction,
            reputation);
        int evidenceStrength = ComputeEvidenceStrength(incident);
        int recordMultiplier = 1000 + Math.Min(
            _config.PrisonRecordSeverityCapPermille,
            _prisonRecords * _config.PrisonRecordSeverityStepPermille);

        long severity = profile.BaseSeverityMilli;
        severity = Scale(severity, policy.SeverityPermille);
        severity = Scale(severity, evidenceStrength);
        severity = Scale(severity, recordMultiplier);
        severity = Scale(severity, sensitivity);
        return (int)Math.Clamp(severity, 1000L, WantedConfig.MaxHeatMilli);
    }

    /// <summary>
    /// Записывает правонарушение: создаёт доказательство, повышает «жар» и пересчитывает уровень.
    /// </summary>
    /// <param name="incident">Описание правонарушения.</param>
    /// <param name="second">Игровая секунда; <see langword="null"/> — текущая.</param>
    /// <returns>Результат записи, включая созданное доказательство и дельту штрафа.</returns>
    /// <remarks>
    /// Правила подавления: юрисдикция с <see cref="LawJurisdictionPolicy.RequiresWitnessOrCamera"/> не
    /// записывает инцидент без свидетелей/камер/рапорта, а с
    /// <see cref="LawJurisdictionPolicy.IgnoresVictimlessCrimes"/> игнорирует не-станционные
    /// правонарушения без потерпевшего.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Если причина розыска или юрисдикция неизвестны.</exception>
    public WantedIncidentResult ReportIncident(WantedIncident incident, long? second = null)
    {
        ArgumentNullException.ThrowIfNull(incident);
        WantedReasonProfile profile = LawCatalog.GetReasonProfile(incident.Reason);
        LawJurisdictionPolicy policy = LawCatalog.GetJurisdictionPolicy(incident.Jurisdiction);
        AdvanceTo(ResolveSecond(second));

        int previousLevel = Level;
        long heatBefore = HeatMilli;
        int witnesses = Math.Clamp(incident.Witnesses, 0, 256);
        int cameras = Math.Clamp(incident.Cameras, 0, 256);
        bool hasSource = witnesses > 0 || cameras > 0 || incident.FactionReport || incident.ShipScannerConfirmed;

        if (!hasSource && (policy.RequiresWitnessOrCamera || profile.StationCrime))
        {
            _suppressed++;
            return new WantedIncidentResult(
                WantedIncidentStatus.Suppressed,
                previousLevel,
                previousLevel,
                heatBefore,
                0,
                0,
                null,
                "Инцидент не записан: нет свидетелей, камер или рапорта.");
        }

        if (policy.IgnoresVictimlessCrimes && !profile.StationCrime && !incident.HasVictim)
        {
            _suppressed++;
            return new WantedIncidentResult(
                WantedIncidentStatus.Suppressed,
                previousLevel,
                previousLevel,
                heatBefore,
                0,
                0,
                null,
                "Юрисдикция не считает это правонарушением: потерпевших нет.");
        }

        int severity = GetIncidentSeverityMilli(incident);
        int reputation = LawStandingRules.TryGetReputation(_standings, incident.AuthorityFaction);
        int fine = Scale(profile.BaseFineCredits, policy.FinePermille);
        fine = Scale(fine, LawStandingRules.FinePermille(reputation));

        WantedEvidence evidence = CreateEvidence(incident, profile, severity, witnesses, cameras);
        AddEvidence(evidence);

        _incidents++;
        WantedIncidentStatus status = policy.SeverityPermille < 800
            ? WantedIncidentStatus.Mitigated
            : WantedIncidentStatus.Recorded;
        if (status == WantedIncidentStatus.Mitigated)
        {
            _mitigated++;
        }

        _fineDueCredits = ClampFine(_fineDueCredits + fine);
        _lastCrimeSecond = _currentSecond;
        _quietSinceSecond = _currentSecond;
        _hidden = false;
        int newLevel = Level;
        if (newLevel > previousLevel)
        {
            WantedLevelRule rule = LawCatalog.GetLevelRule(newLevel);
            long searchUntil = AddSeconds(_currentSecond, rule.SearchWindowSeconds);
            if (searchUntil > _searchWindowUntil)
            {
                _searchWindowUntil = searchUntil;
            }

            int interval = GetScanIntervalSeconds();
            if (interval > 0)
            {
                long nextScan = AddSeconds(_currentSecond, Math.Min(interval, 30));
                if (_nextScanSecond == 0L || nextScan < _nextScanSecond)
                {
                    _nextScanSecond = nextScan;
                }
            }
        }

        return new WantedIncidentResult(
            status,
            previousLevel,
            newLevel,
            HeatMilli,
            (int)(HeatMilli - heatBefore),
            fine,
            evidence,
            status == WantedIncidentStatus.Mitigated
                ? string.Create(CultureInfo.InvariantCulture, $"{profile.Title}: записано со смягчением (юрисдикция {policy.Title}).")
                : string.Create(CultureInfo.InvariantCulture, $"{profile.Title}: розыск усилен."));
    }

    /// <summary>
    /// Обрабатывает станционный инцидент по правилам «выстрел → паника/штраф/охрана» и
    /// «попадание в NPC → розыск».
    /// </summary>
    /// <param name="kind">Тип инцидента.</param>
    /// <param name="context">Контекст станции: юрисдикция, фракции, место, свидетели.</param>
    /// <returns>Паника, число охранников, штраф на месте и результат записи в розыск.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public StationIncidentResult ApplyStationIncident(StationIncidentKind kind, StationIncidentContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        StationIncidentRule rule = LawCatalog.GetStationRule(kind);
        LawJurisdictionPolicy policy = LawCatalog.GetJurisdictionPolicy(context.Jurisdiction);
        long now = ResolveSecond(context.Second);
        AdvanceTo(now);

        int witnesses = Math.Clamp(rule.Witnesses + context.ExtraWitnesses, 0, 256);
        int cameras = Math.Clamp(rule.Cameras + context.ExtraCameras, 0, 256);
        if (context.Jurisdiction == LawJurisdictionKind.Lawless)
        {
            witnesses = 0;
            cameras = 0;
        }

        var incident = new WantedIncident
        {
            Reason = rule.Reason,
            Jurisdiction = context.Jurisdiction,
            Area = kind == StationIncidentKind.UnauthorizedDocking ? LawAreaKind.StationDock : LawAreaKind.StationInterior,
            AuthorityFaction = context.AuthorityFaction,
            VictimFaction = context.VictimFaction,
            GalaxyIndex = context.GalaxyIndex,
            SystemIndex = context.SystemIndex,
            LocationLabel = context.LocationLabel,
            Witnesses = witnesses,
            Cameras = cameras,
            WitnessKind = kind == StationIncidentKind.GuardAssault ? WitnessKind.Guard : WitnessKind.Dockworker,
            FactionReport = kind == StationIncidentKind.GuardAssault,
        };

        WantedIncidentResult result = ReportIncident(incident, now);
        int reputation = LawStandingRules.TryGetReputation(_standings, context.AuthorityFaction);
        int fine = Scale(rule.FineCredits, policy.FinePermille);
        fine = Scale(fine, LawStandingRules.FinePermille(reputation));
        if (result.Status == WantedIncidentStatus.Suppressed)
        {
            fine = 0;
        }

        if (fine > 0)
        {
            _fineDueCredits = ClampFine(_fineDueCredits + fine);
        }

        bool panic = rule.Panic && policy.SeverityPermille >= 600;
        int guards = result.Status == WantedIncidentStatus.Suppressed ? 0 : rule.GuardSpawnCount;
        return new StationIncidentResult(rule, panic, guards, fine, result);
    }

    /// <summary>
    /// Продвигает игровые часы: затухание «жара», истечение доказательств, окончание срока.
    /// </summary>
    /// <param name="targetSecond">Целевая игровая секунда (≥ 0).</param>
    /// <returns>Результат шага: сколько затухло, какие записи истекли, изменился ли уровень.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если целевая секунда отрицательна.</exception>
    public WantedAdvanceResult AdvanceTo(long targetSecond)
    {
        if (targetSecond < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(targetSecond), targetSecond, "Секунда не может быть отрицательной.");
        }

        long from = _currentSecond;
        if (targetSecond <= from)
        {
            return new WantedAdvanceResult(from, targetSecond, from, 0L, 0, Level, false, false);
        }

        int levelBefore = Level;
        long decayed = ApplyDecay(targetSecond - from);
        int expired = RemoveExpiredEvidence(targetSecond);
        _currentSecond = targetSecond;

        bool released = false;
        if (_prisonStatus == PrisonStatus.Detained && targetSecond >= _detainedUntil)
        {
            _prisonStatus = PrisonStatus.Released;
            _detainedUntil = 0L;
            _evidence.Clear();
            _fineDueCredits = 0;
            _hidden = false;
            released = true;
        }

        if (Level == 0)
        {
            _fineDueCredits = 0;
        }

        int levelAfter = Level;
        return new WantedAdvanceResult(
            from,
            targetSecond,
            _currentSecond,
            decayed,
            expired,
            levelAfter,
            levelAfter != levelBefore,
            released);
    }

    /// <summary>Продвигает часы на целое число секунд (≤ 0 — no-op).</summary>
    /// <param name="deltaSeconds">Число секунд.</param>
    public WantedAdvanceResult Tick(long deltaSeconds)
    {
        if (deltaSeconds <= 0)
        {
            long now = _currentSecond;
            return new WantedAdvanceResult(now, now, now, 0L, 0, Level, false, false);
        }

        return AdvanceTo(AddSeconds(_currentSecond, deltaSeconds));
    }

    /// <summary>Продвигает часы на дробное число секунд (floor; ≤ 0/NaN/∞ — no-op).</summary>
    /// <param name="deltaSeconds">Число секунд.</param>
    public WantedAdvanceResult Advance(double deltaSeconds)
    {
        if (double.IsNaN(deltaSeconds) || double.IsInfinity(deltaSeconds) || deltaSeconds <= 0.0)
        {
            return Tick(0L);
        }

        double floored = Math.Floor(deltaSeconds + 1e-9);
        if (floored < 1.0)
        {
            return Tick(0L);
        }

        long whole = floored >= long.MaxValue ? long.MaxValue : (long)floored;
        return Tick(whole);
    }

    /// <summary>Возвращает план реакции на текущий уровень розыска (данные, без мутации состояния).</summary>
    public WantedResponsePlan GetResponsePlan()
    {
        int level = Level;
        WantedLevelRule rule = LawCatalog.GetLevelRule(level);
        LawJurisdictionPolicy policy = LawCatalog.GetJurisdictionPolicy(_jurisdiction);
        int scanInterval = rule.ScanIntervalSeconds <= 0 ? 0 : GetScanIntervalSeconds();
        bool scanDue = level > 0
            && scanInterval > 0
            && _prisonStatus != PrisonStatus.Detained
            && !_hidden
            && _currentSecond >= _nextScanSecond
            && _currentSecond >= _transponderGraceUntil;
        int fineDue = level == 0 ? 0 : Math.Min(_fineDueCredits, rule.FineCeilingCredits);
        int searchRemaining = (int)Math.Clamp(_searchWindowUntil - _currentSecond, 0L, (long)WantedConfig.MaxTimerSeconds);
        int graceRemaining = (int)Math.Clamp(_transponderGraceUntil - _currentSecond, 0L, (long)WantedConfig.MaxTimerSeconds);
        return new WantedResponsePlan(
            level,
            rule.Title,
            rule.Description,
            rule.Flags,
            Math.Min(1000, Scale(rule.PatrolDensityPermille, LawStandingRules.PatrolStrengthPermille(level, 1000))),
            scanInterval,
            scanDue,
            rule.ChaseShipCount,
            fineDue,
            rule.ConfiscationSlots,
            rule.PrisonSeconds,
            rule.DockAccess && _prisonStatus != PrisonStatus.Detained,
            rule.Flags.HasFlag(WantedResponseFlags.LethalForce),
            searchRemaining,
            _hidden,
            graceRemaining);
    }

    /// <summary>Потребляет проверку сканирования, если она назрела, и планирует следующую.</summary>
    /// <returns><see langword="true"/>, если патруль сканирует игрока на этой секунде.</returns>
    public bool TryConsumeScan()
    {
        WantedResponsePlan plan = GetResponsePlan();
        if (!plan.ScanDue)
        {
            return false;
        }

        _nextScanSecond = AddSeconds(_currentSecond, plan.ScanIntervalSeconds);
        return true;
    }

    /// <summary>Задерживает игрока (если уровень позволяет) и назначает срок заключения.</summary>
    /// <param name="second">Игровая секунда; <see langword="null"/> — текущая.</param>
    /// <returns>Назначенный срок в секундах (0 — задерживать не за что).</returns>
    public int Arrest(long? second = null)
    {
        long now = ResolveSecond(second);
        AdvanceTo(now);
        WantedLevelRule rule = LawCatalog.GetLevelRule(Level);
        if (Level == 0 || rule.PrisonSeconds <= 0)
        {
            return 0;
        }

        _prisonStatus = PrisonStatus.Detained;
        _detainedUntil = AddSeconds(_currentSecond, rule.PrisonSeconds);
        _searchWindowUntil = _currentSecond;
        _hidden = false;
        return rule.PrisonSeconds;
    }

    /// <summary>Совершает побег из-под стражи: добавляет розыск за побег.</summary>
    /// <param name="second">Игровая секунда; <see langword="null"/> — текущая.</param>
    /// <returns>Результат записи побега или <see langword="null"/>, если игрок не под стражей.</returns>
    public WantedIncidentResult? EscapePrison(long? second = null)
    {
        if (_prisonStatus != PrisonStatus.Detained)
        {
            return null;
        }

        long now = ResolveSecond(second);
        AdvanceTo(now);
        _prisonStatus = PrisonStatus.Escaped;
        _detainedUntil = 0L;
        var incident = new WantedIncident
        {
            Reason = WantedReason.PrisonEscape,
            Jurisdiction = _jurisdiction,
            Area = LawAreaKind.StationInterior,
            AuthorityFaction = null,
            VictimFaction = null,
            GalaxyIndex = 0,
            SystemIndex = 0,
            LocationLabel = "Блок содержания",
            Witnesses = 1,
            Cameras = 1,
            WitnessKind = WitnessKind.Guard,
            FactionReport = true,
        };
        return ReportIncident(incident, now);
    }

    /// <summary>Возвращает шанс успеха способа сброса розыска в permille (0…1000) без мутации состояния.</summary>
    /// <param name="method">Способ сброса.</param>
    /// <param name="context">Контекст мира и кредитов.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public int GetResetChance(WantedResetMethod method, WantedResetContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        int level = Level;
        int reputation = LawStandingRules.TryGetReputation(_standings, context.Faction);
        return method switch
        {
            WantedResetMethod.Time => level == 0 ? 1000 : 0,
            WantedResetMethod.Hideout => Math.Clamp(
                _config.HideoutChanceBasePermille - (level * _config.HideoutChanceLevelPenalty),
                0,
                1000),
            WantedResetMethod.Bribe => Math.Clamp(
                _config.BribeChanceBasePermille
                    - (level * _config.BribeChanceLevelPenalty)
                    + LawStandingRules.BribeChanceBonusPermille(reputation),
                0,
                1000),
            WantedResetMethod.TransponderSwap => Math.Clamp(
                _config.TransponderChanceBasePermille - (level * _config.TransponderChanceLevelPenalty),
                0,
                1000),
            WantedResetMethod.FrontierExit => Math.Clamp(
                _config.FrontierChanceBasePermille - (level * _config.FrontierChanceLevelPenalty),
                0,
                1000),
            WantedResetMethod.PrisonSentence => level == 0 ? 1000 : 0,
            WantedResetMethod.Amnesty => level == 0 ? 1000 : 0,
            _ => 0,
        };
    }

    /// <summary>Возвращает стоимость способа сброса розыска в кредитах (0 — бесплатно).</summary>
    /// <param name="method">Способ сброса.</param>
    /// <param name="context">Контекст мира и кредитов.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public long GetResetCost(WantedResetMethod method, WantedResetContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        int level = Level;
        return method switch
        {
            WantedResetMethod.Bribe => _config.BribeBaseCredits
                + ((long)_config.BribeLevelStepCredits * level)
                + (FineDueCredits / 2L),
            WantedResetMethod.TransponderSwap => _config.TransponderCostCredits,
            WantedResetMethod.PrisonSentence => FineDueCredits,
            _ => 0L,
        };
    }

    /// <summary>Остаток кулдауна способа сброса в секундах (0 — кулдауна нет или он истёк).</summary>
    /// <param name="method">Способ сброса.</param>
    public int GetResetCooldownSeconds(WantedResetMethod method)
    {
        long until = method switch
        {
            WantedResetMethod.Bribe => _bribeCooldownUntil,
            WantedResetMethod.TransponderSwap => _transponderCooldownUntil,
            WantedResetMethod.Amnesty => _amnestyCooldownUntil,
            _ => 0L,
        };
        long remaining = until - _currentSecond;
        return (int)Math.Clamp(remaining, 0L, (long)WantedConfig.MaxTimerSeconds);
    }

    /// <summary>Скорость естественного затухания «жара» в милли-единицах за игровую минуту.</summary>
    /// <remarks>Учитывает юрисдикцию и укрытие — то же, что применяет <see cref="AdvanceTo"/>.</remarks>
    public int DecayMilliPerMinute
    {
        get
        {
            LawJurisdictionPolicy policy = LawCatalog.GetJurisdictionPolicy(_jurisdiction);
            long rate = _config.EvidenceDecayMilliPerSecond;
            rate = rate * policy.DecayPermille / 1000L;
            if (_hidden)
            {
                // В укрытии «жар» остывает вдвое быстрее — та же поправка, что в ApplyDecay.
                rate *= 2L;
            }

            return (int)Math.Clamp(rate * 60L, 0L, int.MaxValue);
        }
    }

    /// <summary>
    /// Описывает способ сброса розыска для UI без выполнения попытки: доступность, причина отказа,
    /// шанс, стоимость, кулдаун и риск провала.
    /// </summary>
    /// <param name="method">Способ сброса.</param>
    /// <param name="context">Контекст мира и кредитов.</param>
    /// <remarks>
    /// Ничего не мутирует: броски не делаются, кулдауны и доказательства не меняются.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public WantedResetOption DescribeReset(WantedResetMethod method, WantedResetContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        int level = Level;
        int chance = GetResetChance(method, context);
        long cost = GetResetCost(method, context);
        int cooldown = GetResetCooldownSeconds(method);
        WantedResetStatus? rejection = CheckResetEligibility(method, context, level, cost);
        bool available = method == WantedResetMethod.Time ? level == 0 : !rejection.HasValue;
        string reason = available
            ? string.Empty
            : method == WantedResetMethod.Time
                ? "Розыска нет: время уже всё уладило."
                : DescribeRejection(method, rejection ?? WantedResetStatus.Rejected);
        return new WantedResetOption(
            method,
            available,
            reason,
            rejection,
            chance,
            cost,
            cooldown,
            ResetRisk(method),
            DescribeResetRisk(method),
            method is WantedResetMethod.Hideout
                or WantedResetMethod.Bribe
                or WantedResetMethod.TransponderSwap
                or WantedResetMethod.FrontierExit);
    }

    private static bool ResetRisk(WantedResetMethod method)
        => method is WantedResetMethod.Hideout
            or WantedResetMethod.Bribe
            or WantedResetMethod.TransponderSwap
            or WantedResetMethod.FrontierExit;

    private static string DescribeResetRisk(WantedResetMethod method) => method switch
    {
        WantedResetMethod.Hideout => "Провал: обыск схрона, розыск вырастет, тишина сбросится.",
        WantedResetMethod.Bribe => "Провал: деньги уйдут, а в дело добавят попытку подкупа.",
        WantedResetMethod.TransponderSwap => "Провал: деньги уйдут, транспондер запомнят как подделку.",
        WantedResetMethod.FrontierExit => "Провал: патруль передаст ориентировку — сопротивление задержанию.",
        _ => string.Empty,
    };

    /// <summary>
    /// Пытается сбросить розыск выбранным способом с учётом условий, стоимости, риска и вероятности.
    /// </summary>
    /// <param name="method">Способ сброса.</param>
    /// <param name="context">Контекст мира, кредитов и целевой юрисдикции.</param>
    /// <returns>Итог попытки: статус, потраченные кредиты, шанс, «жар» до/после и сработавший риск.</returns>
    /// <remarks>
    /// Броски детерминированы: <see cref="LawSeeds"/> от корневого сида, способа, уровня, секунды и
    /// счётчика попыток. Провал взятки/транспондера/укрытия добавляет новое доказательство и повышает розыск.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public WantedResetResult TryReset(WantedResetMethod method, WantedResetContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        long now = ResolveSecond(context.Second);
        AdvanceTo(now);
        int levelBefore = Level;
        long heatBefore = HeatMilli;
        int chance = GetResetChance(method, context);
        long cost = GetResetCost(method, context);

        WantedResetStatus? rejection = CheckResetEligibility(method, context, levelBefore, cost);
        if (rejection.HasValue)
        {
            return CreateResetResult(
                method,
                rejection.Value,
                chance,
                0L,
                heatBefore,
                levelBefore,
                false,
                DescribeRejection(method, rejection.Value));
        }

        if (method == WantedResetMethod.Time)
        {
            return CreateResetResult(
                method,
                WantedResetStatus.Applied,
                chance,
                0L,
                heatBefore,
                levelBefore,
                false,
                "Розыска нет: время уже всё уладило.");
        }

        if (method == WantedResetMethod.Amnesty)
        {
            _amnestyCooldownUntil = AddSeconds(_currentSecond, _config.AmnestyCooldownSeconds);
            _evidence.Clear();
            _fineDueCredits = 0;
            _hidden = false;
            _lastResetSecond = _currentSecond;
            return CreateResetResult(
                method,
                WantedResetStatus.Applied,
                chance,
                0L,
                heatBefore,
                levelBefore,
                false,
                "Фракция оформила амнистию и закрыла дело.");
        }

        if (method == WantedResetMethod.PrisonSentence)
        {
            _fineDueCredits = ClampFine(_fineDueCredits - (int)Math.Min(cost, _fineDueCredits));
            _prisonStatus = PrisonStatus.Released;
            _detainedUntil = 0L;
            _prisonRecords = Math.Min(1000, _prisonRecords + 1);
            _evidence.Clear();
            _hidden = false;
            _lastResetSecond = _currentSecond;
            return CreateResetResult(
                method,
                WantedResetStatus.Applied,
                chance,
                cost,
                heatBefore,
                levelBefore,
                false,
                "Срок отбыт: журнал закрыт, привычки остались.");
        }

        if (method == WantedResetMethod.FrontierExit)
        {
            _resetAttempts++;
            if (RollReset(method, levelBefore, now) < chance)
            {
                _jurisdiction = context.TargetJurisdiction;
                _evidence.Clear();
                _fineDueCredits = 0;
                _hidden = true;
                _searchWindowUntil = _currentSecond;
                _lastResetSecond = _currentSecond;
                return CreateResetResult(
                    method,
                    WantedResetStatus.Applied,
                    chance,
                    0L,
                    heatBefore,
                    levelBefore,
                    false,
                    "Вы ушли в дальние системы: здесь вами не интересуются.");
            }

            AddResetEvidence(WantedReason.ResistingArrest, levelBefore, now, 15000, 1, 0, "Погоня на границе");
            return CreateResetResult(
                method,
                WantedResetStatus.Failed,
                chance,
                0L,
                heatBefore,
                levelBefore,
                true,
                "Патруль успел передать ориентировку: уйти тихо не вышло.");
        }

        if (method == WantedResetMethod.Hideout)
        {
            _resetAttempts++;
            if (RollReset(method, levelBefore, now) < chance)
            {
                _hidden = true;
                _evidence.Clear();
                _fineDueCredits = 0;
                _searchWindowUntil = _currentSecond;
                _lastResetSecond = _currentSecond;
                return CreateResetResult(
                    method,
                    WantedResetStatus.Applied,
                    chance,
                    0L,
                    heatBefore,
                    levelBefore,
                    false,
                    "Схрон сработал: о вас забыли раньше, чем нашли.");
            }

            long failSeverity = Math.Max(2000L, heatBefore * _config.HideoutFailHeatPermille / 1000L);
            AddResetEvidence(
                WantedReason.ResistingArrest,
                levelBefore,
                now,
                (int)Math.Min(failSeverity, WantedConfig.MaxHeatMilli),
                1,
                0,
                "Обыск схрона",
                LawAreaKind.DeepSpace);
            _quietSinceSecond = _currentSecond;
            _hidden = false;
            return CreateResetResult(
                method,
                WantedResetStatus.Failed,
                chance,
                0L,
                heatBefore,
                levelBefore,
                true,
                "Обыск прошёл по вашему следу: стало шумнее.");
        }

        // Взятка и смена транспондера тратят кредиты даже при провале.
        if (method == WantedResetMethod.Bribe)
        {
            _bribeCooldownUntil = AddSeconds(_currentSecond, _config.BribeCooldownSeconds);
            _resetAttempts++;
            if (RollReset(method, levelBefore, now) < chance)
            {
                _evidence.Clear();
                _fineDueCredits = 0;
                _hidden = false;
                _lastResetSecond = _currentSecond;
                return CreateResetResult(
                    method,
                    WantedResetStatus.Applied,
                    chance,
                    cost,
                    heatBefore,
                    levelBefore,
                    false,
                    "Взятка принята: дело закрыто, совесть — нет.");
            }

            WantedReasonProfile profile = LawCatalog.GetReasonProfile(WantedReason.BriberyAttempt);
            AddResetEvidence(WantedReason.BriberyAttempt, levelBefore, now, profile.BaseSeverityMilli, 1, 1, "Кабинет дознания");
            return CreateResetResult(
                method,
                WantedResetStatus.Failed,
                chance,
                cost,
                heatBefore,
                levelBefore,
                true,
                "Деньги ушли, протокол остался: теперь вы ещё и взяточник.");
        }

        if (method == WantedResetMethod.TransponderSwap)
        {
            _transponderCooldownUntil = AddSeconds(_currentSecond, _config.TransponderCooldownSeconds);
            _resetAttempts++;
            if (RollReset(method, levelBefore, now) < chance)
            {
                _transponderId = NewTransponderId(now);
                _transponderGraceUntil = AddSeconds(_currentSecond, _config.TransponderGraceSeconds);
                _evidence.Clear();
                _fineDueCredits = 0;
                _hidden = false;
                _lastResetSecond = _currentSecond;
                return CreateResetResult(
                    method,
                    WantedResetStatus.Applied,
                    chance,
                    cost,
                    heatBefore,
                    levelBefore,
                    false,
                    "Транспондер сменён: корабль теперь зовут иначе, а вы — никто.");
            }

            WantedReasonProfile profile = LawCatalog.GetReasonProfile(WantedReason.TransponderForgery);
            AddResetEvidence(WantedReason.TransponderForgery, levelBefore, now, profile.BaseSeverityMilli, 1, 1, "Стыковочный контроль");
            return CreateResetResult(
                method,
                WantedResetStatus.Failed,
                chance,
                cost,
                heatBefore,
                levelBefore,
                true,
                "Подделка не прошла проверку: транспондер запомнили.");
        }

        return CreateResetResult(
            method,
            WantedResetStatus.Rejected,
            chance,
            0L,
            heatBefore,
            levelBefore,
            false,
            "Неизвестный способ сброса.");
    }

    /// <summary>Снимает независимый снимок состояния розыска для UI/журнала.</summary>
    public WantedSnapshot CaptureSnapshot()
    {
        var copy = new WantedEvidence[_evidence.Count];
        for (int i = 0; i < _evidence.Count; i++)
        {
            copy[i] = _evidence[i].Clone();
        }

        return new WantedSnapshot(
            _worldSeed,
            _currentSecond,
            Level,
            HeatMilli,
            _jurisdiction,
            _prisonStatus,
            _prisonRecords,
            _transponderId,
            FineDueCredits,
            copy,
            GetResponsePlan());
    }

    /// <summary>Создаёт сохраняемый DTO текущего состояния.</summary>
    public WantedSaveState CaptureSave()
    {
        var state = new WantedSaveState
        {
            SchemaVersion = WantedSaveState.CurrentSchemaVersion,
            ContentVersion = _config.ContentVersion,
            RulesetVersion = _config.RulesetVersion,
            WorldSeed = _worldSeed,
            CurrentSecond = _currentSecond,
            Jurisdiction = _jurisdiction,
            PrisonStatus = _prisonStatus,
            DetainedUntilSecond = _detainedUntil,
            SearchWindowUntilSecond = _searchWindowUntil,
            LastCrimeSecond = _lastCrimeSecond,
            QuietSinceSecond = _quietSinceSecond,
            NextScanSecond = _nextScanSecond,
            BribeCooldownUntilSecond = _bribeCooldownUntil,
            TransponderCooldownUntilSecond = _transponderCooldownUntil,
            TransponderGraceUntilSecond = _transponderGraceUntil,
            AmnestyCooldownUntilSecond = _amnestyCooldownUntil,
            LastResetSecond = _lastResetSecond,
            TransponderId = _transponderId,
            Sequence = _sequence,
            PrisonRecords = _prisonRecords,
            Incidents = _incidents,
            Suppressed = _suppressed,
            Mitigated = _mitigated,
            ResetAttempts = _resetAttempts,
            FineDueCredits = _fineDueCredits,
            Hidden = _hidden,
        };

        for (int i = 0; i < _evidence.Count; i++)
        {
            state.Evidence.Add(_evidence[i].Clone());
        }

        state.Normalize();
        return state;
    }

    /// <summary>Сериализует состояние в JSON (camelCase, инвариантная культура).</summary>
    public string ToJson() => WantedSaveState.ToJson(CaptureSave());

    /// <summary>Восстанавливает систему из DTO сохранения с нормализацией и проверкой версий.</summary>
    /// <param name="state">Состояние модуля розыска.</param>
    /// <param name="config">Ожидаемые настройки; <see langword="null"/> — по умолчанию.</param>
    /// <param name="standings">Источник фракционных отношений; <see langword="null"/> — нейтральный.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если версия схемы/контента/правил несовместима.</exception>
    public static WantedSystem Restore(
        WantedSaveState state,
        WantedConfig? config = null,
        IFactionStandingSource? standings = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        WantedConfig expected = (config ?? new WantedConfig()).Normalize();
        if (state.SchemaVersion != WantedSaveState.CurrentSchemaVersion)
        {
            throw new InvalidDataException(string.Create(
                CultureInfo.InvariantCulture,
                $"Несовместимая версия схемы розыска: {state.SchemaVersion}."));
        }

        if (state.ContentVersion != expected.ContentVersion || state.RulesetVersion != expected.RulesetVersion)
        {
            throw new InvalidDataException(string.Create(
                CultureInfo.InvariantCulture,
                $"Несовместимые версии контента/правил розыска: {state.ContentVersion}/{state.RulesetVersion}."));
        }

        WantedSaveState normalized = state.Clone();
        var system = new WantedSystem(
            normalized.WorldSeed,
            expected,
            standings,
            normalized.CurrentSecond)
        {
            _jurisdiction = normalized.Jurisdiction,
            _prisonStatus = normalized.PrisonStatus,
            _detainedUntil = normalized.DetainedUntilSecond,
            _searchWindowUntil = normalized.SearchWindowUntilSecond,
            _lastCrimeSecond = normalized.LastCrimeSecond,
            _quietSinceSecond = normalized.QuietSinceSecond,
            _nextScanSecond = normalized.NextScanSecond,
            _bribeCooldownUntil = normalized.BribeCooldownUntilSecond,
            _transponderCooldownUntil = normalized.TransponderCooldownUntilSecond,
            _transponderGraceUntil = normalized.TransponderGraceUntilSecond,
            _amnestyCooldownUntil = normalized.AmnestyCooldownUntilSecond,
            _lastResetSecond = normalized.LastResetSecond,
            _transponderId = normalized.TransponderId,
            _sequence = normalized.Sequence,
            _prisonRecords = normalized.PrisonRecords,
            _incidents = normalized.Incidents,
            _suppressed = normalized.Suppressed,
            _mitigated = normalized.Mitigated,
            _resetAttempts = normalized.ResetAttempts,
            _fineDueCredits = normalized.FineDueCredits,
            _hidden = normalized.Hidden,
        };

        for (int i = 0; i < normalized.Evidence.Count; i++)
        {
            system._evidence.Add(normalized.Evidence[i].Clone());
        }

        system.SortEvidence();
        return system;
    }

    /// <summary>Разбирает JSON и восстанавливает систему розыска.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <param name="config">Ожидаемые настройки; <see langword="null"/> — по умолчанию.</param>
    /// <param name="standings">Источник фракционных отношений; <see langword="null"/> — нейтральный.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON повреждён или версии несовместимы.</exception>
    public static WantedSystem ReadJson(
        string json,
        WantedConfig? config = null,
        IFactionStandingSource? standings = null)
        => Restore(WantedSaveState.FromJson(json), config, standings);

    /// <summary>Пытается разобрать JSON и восстановить систему розыска без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="system">Восстановленная система или <see langword="null"/> при ошибке.</param>
    /// <param name="config">Ожидаемые настройки; <see langword="null"/> — по умолчанию.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран и восстановлен.</returns>
    public static bool TryReadJson(string? json, out WantedSystem? system, WantedConfig? config = null)
    {
        system = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            system = ReadJson(json, config);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private WantedResetResult CreateResetResult(
        WantedResetMethod method,
        WantedResetStatus status,
        int chance,
        long cost,
        long heatBefore,
        int levelBefore,
        bool risk,
        string message)
    {
        return new WantedResetResult(
            method,
            status,
            chance,
            cost,
            heatBefore,
            HeatMilli,
            levelBefore,
            Level,
            risk,
            message);
    }

    private WantedResetStatus? CheckResetEligibility(
        WantedResetMethod method,
        WantedResetContext context,
        int levelBefore,
        long cost)
    {
        LawJurisdictionPolicy policy = LawCatalog.GetJurisdictionPolicy(_jurisdiction);
        if (!Enum.IsDefined(method))
        {
            return WantedResetStatus.Rejected;
        }

        if (levelBefore == 0 && method != WantedResetMethod.Time)
        {
            return WantedResetStatus.NotEligible;
        }

        switch (method)
        {
            case WantedResetMethod.Time:
                return null;
            case WantedResetMethod.Hideout:
                if (!context.InHideout)
                {
                    return WantedResetStatus.Rejected;
                }

                if (_currentSecond - _quietSinceSecond < _config.HideoutQuietSeconds)
                {
                    return WantedResetStatus.Rejected;
                }

                return null;
            case WantedResetMethod.Bribe:
                if (!policy.BribeAllowed)
                {
                    return WantedResetStatus.Rejected;
                }

                if (_currentSecond < _bribeCooldownUntil)
                {
                    return WantedResetStatus.Cooldown;
                }

                return context.Credits >= cost ? null : WantedResetStatus.NotEnoughCredits;
            case WantedResetMethod.TransponderSwap:
                if (!context.HasCleanTransponder || !policy.TransponderSwapAllowed)
                {
                    return WantedResetStatus.Rejected;
                }

                if (_currentSecond < _transponderCooldownUntil)
                {
                    return WantedResetStatus.Cooldown;
                }

                return context.Credits >= cost ? null : WantedResetStatus.NotEnoughCredits;
            case WantedResetMethod.FrontierExit:
                if (context.TargetJurisdiction is not (LawJurisdictionKind.Frontier
                    or LawJurisdictionKind.PirateHaven
                    or LawJurisdictionKind.Lawless))
                {
                    return WantedResetStatus.Rejected;
                }

                return null;
            case WantedResetMethod.PrisonSentence:
                if (_prisonStatus == PrisonStatus.Escaped)
                {
                    return WantedResetStatus.Rejected;
                }

                if (_prisonStatus != PrisonStatus.Detained)
                {
                    return WantedResetStatus.NotEligible;
                }

                return context.Credits >= cost ? null : WantedResetStatus.NotEnoughCredits;
            case WantedResetMethod.Amnesty:
                if (!context.Faction.HasValue || !policy.AmnestyAllowed)
                {
                    return WantedResetStatus.Rejected;
                }

                if (_currentSecond < _amnestyCooldownUntil)
                {
                    return WantedResetStatus.Cooldown;
                }

                int reputation = LawStandingRules.TryGetReputation(_standings, context.Faction);
                return reputation >= _config.AmnestyReputationThreshold
                    ? null
                    : WantedResetStatus.Rejected;
            default:
                return WantedResetStatus.Rejected;
        }
    }

    private static string DescribeRejection(WantedResetMethod method, WantedResetStatus status)
        => status switch
        {
            WantedResetStatus.NotEnoughCredits => "Не хватает кредитов.",
            WantedResetStatus.Cooldown => "Способ ещё на кулдауне.",
            WantedResetStatus.NotEligible => "Сбрасывать нечего.",
            _ => method switch
            {
                WantedResetMethod.Hideout => "Нужно укрытие и достаточно тишины.",
                WantedResetMethod.Bribe => "Здесь взятки не берут.",
                WantedResetMethod.TransponderSwap => "Смена транспондера недоступна.",
                WantedResetMethod.FrontierExit => "Уходить нужно во фронтир, пиратскую или беззаконную систему.",
                WantedResetMethod.PrisonSentence => "Вы не под стражей.",
                WantedResetMethod.Amnesty => "Амнистия недоступна: нужна высокая репутация фракции.",
                _ => "Способ недоступен.",
            },
        };

    private int RollReset(WantedResetMethod method, int level, long now)
    {
        ulong hash = LawSeeds.For(
            _root,
            LawSeedPurpose.ResetChance,
            unchecked((ulong)(uint)method | ((ulong)(uint)level << 8)),
            now,
            _resetAttempts);
        return LawSeeds.Permille(hash);
    }

    private void AddResetEvidence(
        WantedReason reason,
        int level,
        long now,
        int baseSeverityMilli,
        int witnesses,
        int cameras,
        string location,
        LawAreaKind area = LawAreaKind.SystemSpace)
    {
        LawJurisdictionPolicy policy = LawCatalog.GetJurisdictionPolicy(_jurisdiction);
        int severity = (int)Math.Clamp(
            Scale((long)baseSeverityMilli, policy.SeverityPermille),
            1000L,
            WantedConfig.MaxHeatMilli);
        var incident = new WantedIncident
        {
            Reason = reason,
            Jurisdiction = _jurisdiction,
            Area = area,
            AuthorityFaction = null,
            VictimFaction = null,
            GalaxyIndex = 0,
            SystemIndex = 0,
            LocationLabel = location,
            Witnesses = witnesses,
            Cameras = cameras,
            WitnessKind = witnesses > 0 ? WitnessKind.Guard : WitnessKind.None,
            FactionReport = true,
        };
        WantedReasonProfile profile = LawCatalog.GetReasonProfile(reason);
        long lifetime = Math.Max(60, profile.EvidenceLifetimeSeconds);
        var evidence = new WantedEvidence
        {
            EvidenceId = NextEvidenceId(now),
            Reason = reason,
            Kind = cameras > 0 ? WantedEvidenceKind.Camera : WantedEvidenceKind.FactionReport,
            Witness = incident.WitnessKind,
            Area = incident.Area,
            Jurisdiction = _jurisdiction,
            Faction = null,
            GalaxyIndex = 0,
            SystemIndex = 0,
            LocationLabel = location,
            BaseSeverityMilli = severity,
            RemainingMilli = severity,
            WitnessCount = witnesses,
            CameraCount = cameras,
            CreatedSecond = now,
            ExpiresSecond = AddSeconds(now, lifetime),
        };
        AddEvidence(evidence);
        _incidents++;
        int levelNow = Level;
        if (levelNow > level)
        {
            WantedLevelRule rule = LawCatalog.GetLevelRule(levelNow);
            _searchWindowUntil = Math.Max(_searchWindowUntil, AddSeconds(now, rule.SearchWindowSeconds));
        }

        _lastCrimeSecond = now;
    }

    private WantedEvidence CreateEvidence(
        WantedIncident incident,
        WantedReasonProfile profile,
        int severity,
        int witnesses,
        int cameras)
    {
        WantedEvidenceKind kind = cameras > 0
            ? WantedEvidenceKind.Camera
            : witnesses > 0
                ? WantedEvidenceKind.Witness
                : incident.ShipScannerConfirmed
                    ? WantedEvidenceKind.ShipScanner
                    : incident.FactionReport
                        ? WantedEvidenceKind.FactionReport
                        : profile.DefaultEvidence;
        WitnessKind witness = incident.WitnessKind;
        if (witness == WitnessKind.None && witnesses > 0)
        {
            ulong witnessHash = LawSeeds.For(
                _root,
                LawSeedPurpose.WitnessPick,
                LawSeeds.PackSystem(incident.GalaxyIndex, incident.SystemIndex),
                _currentSecond,
                (int)(_sequence & 0xFFFF));
            witness = (WitnessKind)(1 + LawSeeds.Range(witnessHash, 0, 5));
        }

        long lifetime = Math.Clamp(
            profile.EvidenceLifetimeSeconds,
            60,
            WantedConfig.MaxTimerSeconds);
        var evidence = new WantedEvidence
        {
            EvidenceId = NextEvidenceId(_currentSecond),
            Reason = incident.Reason,
            Kind = kind,
            Witness = witness,
            Area = Enum.IsDefined(incident.Area) ? incident.Area : LawAreaKind.SystemSpace,
            Jurisdiction = incident.Jurisdiction,
            Faction = incident.AuthorityFaction ?? incident.VictimFaction,
            GalaxyIndex = Math.Max(0, incident.GalaxyIndex),
            SystemIndex = Math.Max(0, incident.SystemIndex),
            LocationLabel = Truncate(incident.LocationLabel, 64),
            BaseSeverityMilli = severity,
            RemainingMilli = severity,
            WitnessCount = witnesses,
            CameraCount = cameras,
            CreatedSecond = _currentSecond,
            ExpiresSecond = AddSeconds(_currentSecond, lifetime),
        };
        return evidence;
    }

    private ulong NextEvidenceId(long now)
    {
        _sequence++;
        ulong id = LawSeeds.For(
            _root,
            LawSeedPurpose.EvidenceId,
            LawSeeds.PackSystem(0, 0),
            now,
            (int)(_sequence & 0x7FFFFFFF));
        return id == 0UL ? 1UL : id;
    }

    private ulong NewTransponderId(long now)
    {
        _sequence++;
        ulong id = LawSeeds.For(_root, LawSeedPurpose.TransponderInit, 1UL, now, (int)(_sequence & 0x7FFFFFFF));
        return id == 0UL ? 1UL : id;
    }

    private void AddEvidence(WantedEvidence evidence)
    {
        evidence.Normalize();
        _evidence.Add(evidence);
        SortEvidence();
        if (_evidence.Count > _config.MaxEvidenceRecords)
        {
            // Старые записи вытесняются первыми: они и так ближе всех к затуханию.
            _evidence.RemoveRange(0, _evidence.Count - _config.MaxEvidenceRecords);
        }
    }

    private void SortEvidence()
    {
        _evidence.Sort(static (left, right) =>
        {
            int bySecond = left.CreatedSecond.CompareTo(right.CreatedSecond);
            return bySecond != 0 ? bySecond : left.EvidenceId.CompareTo(right.EvidenceId);
        });
    }

    private long ApplyDecay(long elapsedSeconds)
    {
        if (elapsedSeconds <= 0 || _config.EvidenceDecayMilliPerSecond <= 0)
        {
            return 0L;
        }

        LawJurisdictionPolicy policy = LawCatalog.GetJurisdictionPolicy(_jurisdiction);
        long rate = _config.EvidenceDecayMilliPerSecond;
        rate = rate * policy.DecayPermille / 1000L;
        if (_hidden)
        {
            rate *= 2L;
        }

        if (rate <= 0L)
        {
            return 0L;
        }

        long amount = elapsedSeconds > long.MaxValue / rate ? long.MaxValue : elapsedSeconds * rate;
        long remaining = amount;
        long decayed = 0L;
        for (int i = 0; i < _evidence.Count && remaining > 0L; i++)
        {
            WantedEvidence evidence = _evidence[i];
            long take = Math.Min(evidence.RemainingMilli, remaining);
            if (take <= 0L)
            {
                continue;
            }

            evidence.RemainingMilli -= (int)take;
            remaining -= take;
            decayed += take;
        }

        return decayed;
    }

    private int RemoveExpiredEvidence(long second)
    {
        int removed = 0;
        for (int i = _evidence.Count - 1; i >= 0; i--)
        {
            WantedEvidence evidence = _evidence[i];
            if (evidence.RemainingMilli <= 0 || evidence.ExpiresSecond <= second)
            {
                _evidence.RemoveAt(i);
                removed++;
            }
        }

        return removed;
    }

    private int GetScanIntervalSeconds()
    {
        WantedLevelRule rule = LawCatalog.GetLevelRule(Level);
        if (rule.ScanIntervalSeconds <= 0)
        {
            return 0;
        }

        LawJurisdictionPolicy policy = LawCatalog.GetJurisdictionPolicy(_jurisdiction);
        int scanPermille = Math.Clamp(policy.ScanPermille, 100, 2000);
        int interval = (int)((long)rule.ScanIntervalSeconds * 1000L / scanPermille);
        return Math.Clamp(interval, 10, 86400);
    }

    private int ComputeEvidenceStrength(WantedIncident incident)
    {
        int value = 1000;
        value += Math.Min(700, Math.Clamp(incident.Witnesses, 0, 256) * 140);
        value += Math.Min(500, Math.Clamp(incident.Cameras, 0, 256) * 120);
        if (incident.ShipScannerConfirmed)
        {
            value += 200;
        }

        if (incident.FactionReport)
        {
            value += 300;
        }

        return Math.Clamp(value, 1000, 2500);
    }

    private long ResolveSecond(long? second)
    {
        if (!second.HasValue)
        {
            return _currentSecond;
        }

        if (second.Value < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(second), second, "Секунда не может быть отрицательной.");
        }

        return Math.Max(second.Value, _currentSecond);
    }

    private int ClampFine(int value) => Math.Clamp(value, 0, 2000000);

    private static int Scale(int value, int permille) => (int)((long)value * permille / 1000L);

    private static long Scale(long value, int permille) => value * permille / 1000L;

    private static long AddSeconds(long second, long delta)
    {
        if (delta <= 0L)
        {
            return second;
        }

        return second > long.MaxValue - delta ? long.MaxValue : second + delta;
    }

    private static string Truncate(string? value, int maxLength)
    {
        string text = (value ?? string.Empty).Trim();
        return text.Length <= maxLength ? text : text[..maxLength];
    }
}
