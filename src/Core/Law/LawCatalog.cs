using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.Law;

/// <summary>Профиль правонарушения: тяжесть, штраф, срок жизни доказательств.</summary>
public sealed class WantedReasonProfile
{
    /// <summary>Причина розыска.</summary>
    public WantedReason Reason { get; }

    /// <summary>Короткое название для UI/журнала.</summary>
    public string Title { get; }

    /// <summary>Пояснение для журнала и подсказок.</summary>
    public string Description { get; }

    /// <summary>Базовая тяжесть в милли-единицах «жара» (1000 = 1 балл).</summary>
    public int BaseSeverityMilli { get; }

    /// <summary>Базовый штраф в кредитах (до множителей уровня/юрисдикции/репутации).</summary>
    public int BaseFineCredits { get; }

    /// <summary>Срок жизни доказательства в секундах.</summary>
    public int EvidenceLifetimeSeconds { get; }

    /// <summary>Тип доказательства по умолчанию.</summary>
    public WantedEvidenceKind DefaultEvidence { get; }

    /// <summary>Считается ли правонарушение станционным (камеры/охрана/паника).</summary>
    public bool StationCrime { get; }

    internal WantedReasonProfile(
        WantedReason reason,
        string title,
        string description,
        int baseSeverityMilli,
        int baseFineCredits,
        int evidenceLifetimeSeconds,
        WantedEvidenceKind defaultEvidence,
        bool stationCrime)
    {
        Reason = reason;
        Title = title;
        Description = description;
        BaseSeverityMilli = baseSeverityMilli;
        BaseFineCredits = baseFineCredits;
        EvidenceLifetimeSeconds = evidenceLifetimeSeconds;
        DefaultEvidence = defaultEvidence;
        StationCrime = stationCrime;
    }
}

/// <summary>Правило реакции правоохранительной системы на уровень розыска.</summary>
public sealed class WantedLevelRule
{
    /// <summary>Уровень розыска (0…6).</summary>
    public int Level { get; }

    /// <summary>Название уровня для UI.</summary>
    public string Title { get; }

    /// <summary>Описание реакции мира.</summary>
    public string Description { get; }

    /// <summary>Минимальный «жар» уровня в милли-единицах.</summary>
    public int MinHeatMilli { get; }

    /// <summary>Флаги реакции (сканирование, погоня, штраф, конфискация, тюрьма, огонь на поражение).</summary>
    public WantedResponseFlags Flags { get; }

    /// <summary>Плотность патрулей в permille от максимума.</summary>
    public int PatrolDensityPermille { get; }

    /// <summary>Интервал сканирования патрулём в секундах.</summary>
    public int ScanIntervalSeconds { get; }

    /// <summary>Число кораблей в погоне.</summary>
    public int ChaseShipCount { get; }

    /// <summary>Потолок штрафа в кредитах.</summary>
    public int FineCeilingCredits { get; }

    /// <summary>Число слотов груза под конфискацию.</summary>
    public int ConfiscationSlots { get; }

    /// <summary>Срок заключения в секундах.</summary>
    public int PrisonSeconds { get; }

    /// <summary>Разрешена ли стыковка со станциями юрисдикции.</summary>
    public bool DockAccess { get; }

    /// <summary>Длительность активного поиска в секундах.</summary>
    public int SearchWindowSeconds { get; }

    internal WantedLevelRule(
        int level,
        string title,
        string description,
        int minHeatMilli,
        WantedResponseFlags flags,
        int patrolDensityPermille,
        int scanIntervalSeconds,
        int chaseShipCount,
        int fineCeilingCredits,
        int confiscationSlots,
        int prisonSeconds,
        bool dockAccess,
        int searchWindowSeconds)
    {
        Level = level;
        Title = title;
        Description = description;
        MinHeatMilli = minHeatMilli;
        Flags = flags;
        PatrolDensityPermille = patrolDensityPermille;
        ScanIntervalSeconds = scanIntervalSeconds;
        ChaseShipCount = chaseShipCount;
        FineCeilingCredits = fineCeilingCredits;
        ConfiscationSlots = confiscationSlots;
        PrisonSeconds = prisonSeconds;
        DockAccess = dockAccess;
        SearchWindowSeconds = searchWindowSeconds;
    }
}

/// <summary>Политика юрисдикции: строгость, затухание, штрафы и доступные способы сброса.</summary>
public sealed class LawJurisdictionPolicy
{
    /// <summary>Тип юрисдикции.</summary>
    public LawJurisdictionKind Kind { get; }

    /// <summary>Название для UI/журнала.</summary>
    public string Title { get; }

    /// <summary>Описание политики.</summary>
    public string Description { get; }

    /// <summary>Множитель тяжести новых правонарушений в permille (1000 — база).</summary>
    public int SeverityPermille { get; }

    /// <summary>Множитель затухания «жара» в permille (1000 — база, больше — быстрее забывают).</summary>
    public int DecayPermille { get; }

    /// <summary>Множитель штрафов в permille (1000 — база).</summary>
    public int FinePermille { get; }

    /// <summary>Разрешены ли взятки.</summary>
    public bool BribeAllowed { get; }

    /// <summary>Разрешена ли смена транспондера без дополнительной проверки.</summary>
    public bool TransponderSwapAllowed { get; }

    /// <summary>Возможна ли амнистия у местной фракции.</summary>
    public bool AmnestyAllowed { get; }

    /// <summary>Сила сканирования в permille (влияет на интервал сканов).</summary>
    public int ScanPermille { get; }

    /// <summary>Нужны ли свидетели или камеры, чтобы инцидент был записан.</summary>
    public bool RequiresWitnessOrCamera { get; }

    /// <summary>Игнорирует ли юрисдикция правонарушения без потерпевшей фракции (контрабанда, выстрелы в пустоте).</summary>
    public bool IgnoresVictimlessCrimes { get; }

    internal LawJurisdictionPolicy(
        LawJurisdictionKind kind,
        string title,
        string description,
        int severityPermille,
        int decayPermille,
        int finePermille,
        bool bribeAllowed,
        bool transponderSwapAllowed,
        bool amnestyAllowed,
        int scanPermille,
        bool requiresWitnessOrCamera,
        bool ignoresVictimlessCrimes)
    {
        Kind = kind;
        Title = title;
        Description = description;
        SeverityPermille = severityPermille;
        DecayPermille = decayPermille;
        FinePermille = finePermille;
        BribeAllowed = bribeAllowed;
        TransponderSwapAllowed = transponderSwapAllowed;
        AmnestyAllowed = amnestyAllowed;
        ScanPermille = scanPermille;
        RequiresWitnessOrCamera = requiresWitnessOrCamera;
        IgnoresVictimlessCrimes = ignoresVictimlessCrimes;
    }
}

/// <summary>Правило обработки станционного инцидента (паника, штраф, охрана).</summary>
public sealed class StationIncidentRule
{
    /// <summary>Тип инцидента.</summary>
    public StationIncidentKind Kind { get; }

    /// <summary>Причина розыска, которую порождает инцидент.</summary>
    public WantedReason Reason { get; }

    /// <summary>Начинается ли паника среди NPC.</summary>
    public bool Panic { get; }

    /// <summary>Сколько охранников/патрульных реагирует.</summary>
    public int GuardSpawnCount { get; }

    /// <summary>Штраф на месте в кредитах (0 — без штрафа).</summary>
    public int FineCredits { get; }

    /// <summary>Число свидетелей по умолчанию.</summary>
    public int Witnesses { get; }

    /// <summary>Число камер по умолчанию.</summary>
    public int Cameras { get; }

    /// <summary>Описание реакции для журнала/UI.</summary>
    public string Description { get; }

    internal StationIncidentRule(
        StationIncidentKind kind,
        WantedReason reason,
        bool panic,
        int guardSpawnCount,
        int fineCredits,
        int witnesses,
        int cameras,
        string description)
    {
        Kind = kind;
        Reason = reason;
        Panic = panic;
        GuardSpawnCount = guardSpawnCount;
        FineCredits = fineCredits;
        Witnesses = witnesses;
        Cameras = cameras;
        Description = description;
    }
}

/// <summary>
/// Каталог правил права Phase 0: тяжесть правонарушений, уровни розыска, политики юрисдикций
/// и станционные инциденты.
/// </summary>
public static class LawCatalog
{
    private static readonly WantedReasonProfile[] Reasons =
    {
        new(WantedReason.UnauthorizedFire, "Выстрел в запретной зоне", "Оружие на станции — это не аргумент в споре о цене топлива.", 8000, 250, 1800, WantedEvidenceKind.Camera, true),
        new(WantedReason.NpcAssault, "Нападение на гражданина", "Пострадавший жив, но теперь он рассказывает об этом всем.", 15000, 600, 2400, WantedEvidenceKind.Witness, true),
        new(WantedReason.NpcMurder, "Убийство", "Станционный журнал фиксирует имя, камеры — лицо.", 60000, 2500, 7200, WantedEvidenceKind.Camera, true),
        new(WantedReason.GuardAssault, "Нападение на охрану", "Охрана запомнила ваш транспондер быстрее, чем вы — свою совесть.", 45000, 4000, 7200, WantedEvidenceKind.FactionReport, true),
        new(WantedReason.PropertyDamage, "Порча имущества", "Станция переживёт, счёт — нет.", 5000, 400, 1800, WantedEvidenceKind.Camera, true),
        new(WantedReason.Contraband, "Контрабанда", "В декларации было написано «сувениры». Сканер думал иначе.", 12000, 1200, 3600, WantedEvidenceKind.ShipScanner, false),
        new(WantedReason.Smuggling, "Контрабандная перевозка", "Грузовой манифест и реальность наконец встретились.", 20000, 1800, 3600, WantedEvidenceKind.StationLog, false),
        new(WantedReason.Piracy, "Пиратство", "Нападение на гражданский корабль в юрисдикции фракции.", 50000, 5000, 7200, WantedEvidenceKind.FactionReport, false),
        new(WantedReason.ShipDestroyed, "Уничтожение корабля", "Страховщики уже составляют список причин отказа.", 40000, 3500, 7200, WantedEvidenceKind.ShipScanner, false),
        new(WantedReason.BriberyAttempt, "Попытка подкупа", "Деньги взяли, но не в том смысле, на который вы рассчитывали.", 25000, 1500, 3600, WantedEvidenceKind.FactionReport, true),
        new(WantedReason.TransponderForgery, "Подделка транспондера", "Корабль представился чужим именем. Имя обиделось.", 30000, 2200, 5400, WantedEvidenceKind.ShipScanner, false),
        new(WantedReason.Trespassing, "Проникновение", "Табличку «НЕ ВХОДИТЬ» обычно ставят для тех, кто умеет читать.", 6000, 300, 1200, WantedEvidenceKind.Camera, true),
        new(WantedReason.PrisonEscape, "Побег из-под стражи", "Койка пуста, камера смотрит в пустоту, охрана — на вас.", 80000, 6000, 10800, WantedEvidenceKind.FactionReport, true),
        new(WantedReason.FalseDistressCall, "Ложный сигнал бедствия", "Спасательная команда потратила топливо на вашу шутку.", 10000, 900, 2400, WantedEvidenceKind.StationLog, false),
        new(WantedReason.ResistingArrest, "Сопротивление при задержании", "Бегать по станции — плохая идея. Бегать быстро — хуже.", 18000, 1000, 3600, WantedEvidenceKind.Witness, true),
    };

    private static readonly WantedLevelRule[] Levels =
    {
        new(0, "Чист", "Вас не ищут. Пока.", 0, WantedResponseFlags.None, 0, 0, 0, 0, 0, 0, true, 0),
        new(1, "Замечен", "Патрули присматриваются, сканеры работают чаще.", 8000, WantedResponseFlags.PatrolScan, 250, 240, 0, 500, 0, 0, true, 900),
        new(2, "В розыске", "Вас вызывают на связь и выписывают штраф.", 25000, WantedResponseFlags.PatrolScan | WantedResponseFlags.Hail | WantedResponseFlags.Fine, 450, 180, 1, 1500, 0, 0, true, 1200),
        new(3, "Преследуемый", "Патрули начинают погоню, стоянка ограничена.", 60000, WantedResponseFlags.PatrolScan | WantedResponseFlags.Hail | WantedResponseFlags.Fine | WantedResponseFlags.Pursuit, 650, 120, 2, 4000, 0, 300, false, 1800),
        new(4, "Опасный", "Конфискация груза и усиленная погоня.", 140000, WantedResponseFlags.PatrolScan | WantedResponseFlags.Hail | WantedResponseFlags.Fine | WantedResponseFlags.Pursuit | WantedResponseFlags.Confiscation, 800, 90, 4, 9000, 4, 600, false, 2400),
        new(5, "Особо опасный", "Задержание и тюрьма; охрана стреляет при сопротивлении.", 300000, WantedResponseFlags.PatrolScan | WantedResponseFlags.Hail | WantedResponseFlags.Fine | WantedResponseFlags.Pursuit | WantedResponseFlags.Confiscation | WantedResponseFlags.Arrest, 950, 60, 6, 25000, 8, 900, false, 3600),
        new(6, "Военный протокол", "Огонь на поражение без предупреждения.", 600000, WantedResponseFlags.PatrolScan | WantedResponseFlags.Hail | WantedResponseFlags.Fine | WantedResponseFlags.Pursuit | WantedResponseFlags.Confiscation | WantedResponseFlags.Arrest | WantedResponseFlags.LethalForce, 1000, 30, 8, 50000, 16, 1800, false, 7200),
    };

    private static readonly LawJurisdictionPolicy[] Jurisdictions =
    {
        new(LawJurisdictionKind.CoreWorld, "Столичный мир", "Строгий закон, камеры на каждом углу, взятки почти невозможны.", 1250, 800, 1250, false, false, true, 1200, true, false),
        new(LawJurisdictionKind.Corporate, "Корпоративная зона", "Служба безопасности работает по контракту и по счёту.", 1100, 900, 1100, true, true, true, 1000, true, false),
        new(LawJurisdictionKind.Frontier, "Фронтир", "Закон есть, но договариваться дешевле, чем стрелять.", 800, 1100, 900, true, true, true, 700, false, false),
        new(LawJurisdictionKind.PirateHaven, "Пиратская гавань", "Свои правила: часть преступлений здесь просто бизнес.", 500, 1400, 600, true, true, true, 400, false, true),
        new(LawJurisdictionKind.Lawless, "Беззаконие", "Никто не ведёт учёт. Пока не заденет своих.", 400, 1800, 500, true, true, false, 200, true, true),
        new(LawJurisdictionKind.Quarantine, "Карантинная зона", "Каждый досмотрен дважды, каждый груз — трижды.", 1150, 850, 1200, false, true, true, 1400, true, false),
    };

    private static readonly StationIncidentRule[] StationRules =
    {
        new(StationIncidentKind.WeaponDischarged, WantedReason.UnauthorizedFire, true, 2, 250, 3, 2, "Очередь в буфете разбегается, охрана достаёт табельное."),
        new(StationIncidentKind.NpcHit, WantedReason.NpcAssault, true, 3, 600, 4, 2, "Пострадавший держится за бок, толпа требует вызвать всех сразу."),
        new(StationIncidentKind.NpcKilled, WantedReason.NpcMurder, true, 5, 2500, 6, 3, "Станционный журнал пишет протокол, охрана перекрывает шлюзы."),
        new(StationIncidentKind.PropertyDamage, WantedReason.PropertyDamage, true, 2, 400, 2, 2, "Ремонтный дрон оценивает ущерб быстрее, чем вы извиняетесь."),
        new(StationIncidentKind.ContrabandFound, WantedReason.Contraband, false, 2, 1200, 2, 1, "Таможня просит открыть тот самый контейнер. Ещё раз."),
        new(StationIncidentKind.GuardAssault, WantedReason.GuardAssault, true, 6, 4000, 5, 3, "Охрана не обсуждает инцидент — она его закрывает."),
        new(StationIncidentKind.UnauthorizedDocking, WantedReason.Trespassing, false, 1, 300, 1, 1, "Стыковочный протокол требует объяснений в трёх копиях."),
    };

    /// <summary>Профили всех причин розыска в порядке объявления перечисления.</summary>
    public static IReadOnlyList<WantedReasonProfile> ReasonProfiles { get; } =
        new ReadOnlyCollection<WantedReasonProfile>(Reasons);

    /// <summary>Правила уровней розыска 0…6.</summary>
    public static IReadOnlyList<WantedLevelRule> LevelRules { get; } =
        new ReadOnlyCollection<WantedLevelRule>(Levels);

    /// <summary>Политики всех юрисдикций.</summary>
    public static IReadOnlyList<LawJurisdictionPolicy> JurisdictionPolicies { get; } =
        new ReadOnlyCollection<LawJurisdictionPolicy>(Jurisdictions);

    /// <summary>Правила всех станционных инцидентов.</summary>
    public static IReadOnlyList<StationIncidentRule> StationIncidentRules { get; } =
        new ReadOnlyCollection<StationIncidentRule>(StationRules);

    /// <summary>Возвращает профиль причины розыска.</summary>
    /// <param name="reason">Причина.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если причина неизвестна.</exception>
    public static WantedReasonProfile GetReasonProfile(WantedReason reason)
    {
        int index = (int)reason;
        if (index < 0 || index >= Reasons.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Неизвестная причина розыска.");
        }

        return Reasons[index];
    }

    /// <summary>Возвращает правило уровня розыска.</summary>
    /// <param name="level">Уровень (клампится в 0…6).</param>
    public static WantedLevelRule GetLevelRule(int level)
        => Levels[Math.Clamp(level, 0, Levels.Length - 1)];

    /// <summary>Возвращает политику юрисдикции.</summary>
    /// <param name="kind">Тип юрисдикции.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если юрисдикция неизвестна.</exception>
    public static LawJurisdictionPolicy GetJurisdictionPolicy(LawJurisdictionKind kind)
    {
        int index = (int)kind;
        if (index < 0 || index >= Jurisdictions.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестная юрисдикция.");
        }

        return Jurisdictions[index];
    }

    /// <summary>Возвращает правило станционного инцидента.</summary>
    /// <param name="kind">Тип инцидента.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если инцидент неизвестен.</exception>
    public static StationIncidentRule GetStationRule(StationIncidentKind kind)
    {
        int index = (int)kind;
        if (index < 0 || index >= StationRules.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный станционный инцидент.");
        }

        return StationRules[index];
    }

    /// <summary>
    /// Вычисляет уровень розыска по суммарному «жару».
    /// </summary>
    /// <param name="heatMilli">Суммарный «жар» в милли-единицах.</param>
    /// <param name="maxLevel">Максимальный уровень (клампится в 1…6).</param>
    /// <param name="thresholdsMilli">Пороги уровней (7 значений), <see langword="null"/> — пороги по умолчанию.</param>
    /// <returns>Уровень розыска 0…<paramref name="maxLevel"/>.</returns>
    public static int LevelForHeat(long heatMilli, int maxLevel, int[]? thresholdsMilli = null)
    {
        int[] thresholds = thresholdsMilli ?? new WantedConfig().Normalize().LevelThresholdsMilli;
        int limit = Math.Clamp(maxLevel, 1, WantedConfig.MaxLevelLimit);
        long heat = Math.Max(0L, heatMilli);
        int level = 0;
        for (int i = 1; i <= limit; i++)
        {
            if (heat >= thresholds[i])
            {
                level = i;
            }
            else
            {
                break;
            }
        }

        return level;
    }

    /// <summary>Возвращает название уровня розыска для UI.</summary>
    /// <param name="level">Уровень (клампится в 0…6).</param>
    public static string GetLevelTitle(int level) => GetLevelRule(level).Title;

    /// <summary>Возвращает суммарный «жар» всех уровней, нужный для следующего уровня; 0 — максимум.</summary>
    /// <param name="level">Текущий уровень (клампится в 0…6).</param>
    /// <param name="maxLevel">Максимальный уровень.</param>
    /// <param name="thresholdsMilli">Пороги уровней, <see langword="null"/> — по умолчанию.</param>
    public static int HeatToNextLevel(int level, int maxLevel, int[]? thresholdsMilli = null)
    {
        int[] thresholds = thresholdsMilli ?? new WantedConfig().Normalize().LevelThresholdsMilli;
        int limit = Math.Clamp(maxLevel, 1, WantedConfig.MaxLevelLimit);
        int current = Math.Clamp(level, 0, limit);
        return current >= limit ? 0 : thresholds[current + 1];
    }
}
