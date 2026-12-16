using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Law;

/// <summary>Входные данные для построения экрана розыска (кошелёк и условия мира).</summary>
public sealed class WantedUiInput
{
    /// <summary>Доступные кредиты игрока.</summary>
    public long Credits { get; init; }

    /// <summary>Находится ли игрок в укрытии (глубокий космос, схрон, тихая станция).</summary>
    public bool InHideout { get; init; }

    /// <summary>Есть ли чистая личность/транспондер для смены.</summary>
    public bool HasCleanTransponder { get; init; } = true;

    /// <summary>Фракция, у которой просят амнистию; <see langword="null"/> — амнистия недоступна.</summary>
    public FactionId? AmnestyFaction { get; init; }
}

/// <summary>Одна строка доказательства для экрана розыска: «что я сделал».</summary>
public sealed class WantedUiEvidence
{
    /// <summary>Причина розыска.</summary>
    public WantedReason Reason { get; }

    /// <summary>Короткое название правонарушения.</summary>
    public string Title { get; }

    /// <summary>Категория доказательства словами («камера», «свидетель», «рапорт»).</summary>
    public string KindLabel { get; }

    /// <summary>Кто свидетель (если известен).</summary>
    public string WitnessLabel { get; }

    /// <summary>Место правонарушения словами.</summary>
    public string AreaLabel { get; }

    /// <summary>Метка места (станция/сектор) из записи.</summary>
    public string LocationLabel { get; }

    /// <summary>Оставшаяся тяжесть записи в милли-единицах.</summary>
    public int RemainingMilli { get; }

    /// <summary>Доля записи в общем «жаре» в permille (0…1000).</summary>
    public int SharePermille { get; }

    /// <summary>Сколько ещё секунд запись будет жить (0 — истекает на этом тике).</summary>
    public int RemainingSeconds { get; }

    /// <summary>Готовая строка для списка: «Убийство · камера · 3 свид. · 2 камеры · место».</summary>
    public string Line { get; }

    /// <summary>Первая строка строки доказательства: «Убийство · камера · свид. 3 · камер 2».</summary>
    public string Details { get; }

    /// <summary>Вторая строка строки доказательства: место и метка («интерьер станции «Буфет»»).</summary>
    public string Place { get; }

    internal WantedUiEvidence(
        WantedReason reason,
        string title,
        string kindLabel,
        string witnessLabel,
        string areaLabel,
        string locationLabel,
        int remainingMilli,
        int sharePermille,
        int remainingSeconds,
        string line,
        string details,
        string place)
    {
        Reason = reason;
        Title = title;
        KindLabel = kindLabel;
        WitnessLabel = witnessLabel;
        AreaLabel = areaLabel;
        LocationLabel = locationLabel;
        RemainingMilli = remainingMilli;
        SharePermille = sharePermille;
        RemainingSeconds = remainingSeconds;
        Line = line;
        Details = details;
        Place = place;
    }
}

/// <summary>Одна строка способа сброса розыска для экрана розыска: «как исправить».</summary>
public sealed class WantedUiMethod
{
    /// <summary>Способ сброса.</summary>
    public WantedResetMethod Method { get; }

    /// <summary>Название кнопки.</summary>
    public string Title { get; }

    /// <summary>Короткое описание способа.</summary>
    public string Description { get; }

    /// <summary>Цена словами («бесплатно», «4 425 кр.»).</summary>
    public string CostLabel { get; }

    /// <summary>Шанс словами («62%», «гарантированно»).</summary>
    public string ChanceLabel { get; }

    /// <summary>Строка состояния: причина отказа или кулдаун; пустая, если способ доступен.</summary>
    public string StatusLabel { get; }

    /// <summary>Доступен ли способ сейчас.</summary>
    public bool Available { get; }

    /// <summary>Требует ли способ подтверждения (риск провала).</summary>
    public bool ConfirmRequired { get; }

    /// <summary>Текст последствий провала; пустая строка для безопасных способов.</summary>
    public string RiskText { get; }

    /// <summary>Цена в кредитах (для повторного расчёта доступности в UI).</summary>
    public long CostCredits { get; }

    /// <summary>Шанс в permille.</summary>
    public int ChancePermille { get; }

    /// <summary>Остаток кулдауна в секундах.</summary>
    public int CooldownRemainingSeconds { get; }

    /// <summary>Готовая строка для кнопки: «Взятка · 4 425 кр. · 62%».</summary>
    public string Line { get; }

    internal WantedUiMethod(
        WantedResetMethod method,
        string title,
        string description,
        string costLabel,
        string chanceLabel,
        string statusLabel,
        bool available,
        bool confirmRequired,
        string riskText,
        long costCredits,
        int chancePermille,
        int cooldownRemainingSeconds,
        string line)
    {
        Method = method;
        Title = title;
        Description = description;
        CostLabel = costLabel;
        ChanceLabel = chanceLabel;
        StatusLabel = statusLabel;
        Available = available;
        ConfirmRequired = confirmRequired;
        RiskText = riskText;
        CostCredits = costCredits;
        ChancePermille = chancePermille;
        CooldownRemainingSeconds = cooldownRemainingSeconds;
        Line = line;
    }
}

/// <summary>
/// Готовая модель экрана/индикатора розыска: уровень, полоса до следующего, доказательства,
/// способы сброса и тексты. Строится из <see cref="WantedSystem"/> без мутации состояния.
/// </summary>
public sealed class WantedUiModel
{
    private readonly WantedUiEvidence[] _evidence;
    private readonly WantedUiMethod[] _methods;

    /// <summary>Текущий уровень розыска (0…<see cref="MaxLevel"/>).</summary>
    public int Level { get; }

    /// <summary>Максимальный уровень розыска (обычно 5, расширенный каталог до 6).</summary>
    public int MaxLevel { get; }

    /// <summary>Название уровня («Чист», «В розыске», …).</summary>
    public string LevelTitle { get; }

    /// <summary>Описание реакции мира на текущий уровень.</summary>
    public string LevelDescription { get; }

    /// <summary>Название юрисдикции («Фронтир»).</summary>
    public string JurisdictionTitle { get; }

    /// <summary>Описание политики юрисдикции.</summary>
    public string JurisdictionDescription { get; }

    /// <summary>Суммарный «жар» розыска в милли-единицах (1000 = 1 балл).</summary>
    public long HeatMilli { get; }

    /// <summary>Порог текущего уровня в милли-единицах.</summary>
    public int LevelFloorMilli { get; }

    /// <summary>Порог следующего уровня в милли-единицах (0 — уровень максимальный).</summary>
    public int NextLevelMilli { get; }

    /// <summary>Прогресс до следующего уровня в permille (0…1000).</summary>
    public int ProgressPermille { get; }

    /// <summary>Полоска уровня из символов: заполненные «#» и пустые «-» (длина = <see cref="MaxLevel"/>).</summary>
    public string Stars { get; }

    /// <summary>Короткая строка для HUD полёта: «РОЗЫСК 2/5 · В РОЗЫСКЕ» или «ЧИСТ».</summary>
    public string HudLine { get; }

    /// <summary>Строка для статуса хаба станции: «Розыск 2/5 · В розыске» или «Розыск: нет».</summary>
    public string HubLine { get; }

    /// <summary>Есть ли розыск (уровень &gt; 0).</summary>
    public bool HasWanted { get; }

    /// <summary>Идёт ли погоня (флаг <see cref="WantedResponseFlags.Pursuit"/>).</summary>
    public bool Chase { get; }

    /// <summary>Скрыт ли игрок (укрытие/фронтир).</summary>
    public bool Hidden { get; }

    /// <summary>Под стражей ли игрок.</summary>
    public bool Detained { get; }

    /// <summary>Назрело ли сканирование патрулём на этой секунде.</summary>
    public bool ScanDue { get; }

    /// <summary>Разрешена ли стыковка со станциями юрисдикции.</summary>
    public bool DockAllowed { get; }

    /// <summary>Причина отказа в стыковке для UI; пустая строка, если стыковка разрешена.</summary>
    public string DockRefusalReason { get; }

    /// <summary>Текущая задолженность по штрафам (с учётом потолка уровня).</summary>
    public int FineDueCredits { get; }

    /// <summary>Штраф словами («штраф 1 500 кр.» / «штрафов нет»).</summary>
    public string FineLabel { get; }

    /// <summary>Остаток активного поиска в секундах.</summary>
    public int SearchWindowRemainingSeconds { get; }

    /// <summary>Поиск словами («поиск 12:30» / «поиска нет»).</summary>
    public string SearchLabel { get; }

    /// <summary>Скорость естественного затухания в милли-единицах за минуту.</summary>
    public int DecayMilliPerMinute { get; }

    /// <summary>Оценка «когда отпустит» словами; пустая строка, если розыска нет.</summary>
    public string DecayLabel { get; }

    /// <summary>Число активных записей доказательств.</summary>
    public int EvidenceCount { get; }

    /// <summary>Сколько раз игрок уже отбывал срок (влияет на тяжесть будущих правонарушений).</summary>
    public int PrisonRecords { get; }

    /// <summary>Активные доказательства от старых к новым.</summary>
    public IReadOnlyList<WantedUiEvidence> Evidence => new ReadOnlyCollection<WantedUiEvidence>(_evidence);

    /// <summary>Способы сброса розыска в порядке показа.</summary>
    public IReadOnlyList<WantedUiMethod> Methods => new ReadOnlyCollection<WantedUiMethod>(_methods);

    internal WantedUiModel(
        int level,
        int maxLevel,
        string levelTitle,
        string levelDescription,
        string jurisdictionTitle,
        string jurisdictionDescription,
        long heatMilli,
        int levelFloorMilli,
        int nextLevelMilli,
        int progressPermille,
        string stars,
        string hudLine,
        string hubLine,
        bool chase,
        bool hidden,
        bool detained,
        bool scanDue,
        bool dockAllowed,
        string dockRefusalReason,
        int fineDueCredits,
        string fineLabel,
        int searchWindowRemainingSeconds,
        string searchLabel,
        int decayMilliPerMinute,
        string decayLabel,
        int prisonRecords,
        WantedUiEvidence[] evidence,
        WantedUiMethod[] methods)
    {
        Level = level;
        MaxLevel = maxLevel;
        LevelTitle = levelTitle;
        LevelDescription = levelDescription;
        JurisdictionTitle = jurisdictionTitle;
        JurisdictionDescription = jurisdictionDescription;
        HeatMilli = heatMilli;
        LevelFloorMilli = levelFloorMilli;
        NextLevelMilli = nextLevelMilli;
        ProgressPermille = progressPermille;
        Stars = stars;
        HudLine = hudLine;
        HubLine = hubLine;
        HasWanted = level > 0;
        Chase = chase;
        Hidden = hidden;
        Detained = detained;
        ScanDue = scanDue;
        DockAllowed = dockAllowed;
        DockRefusalReason = dockRefusalReason;
        FineDueCredits = fineDueCredits;
        FineLabel = fineLabel;
        SearchWindowRemainingSeconds = searchWindowRemainingSeconds;
        SearchLabel = searchLabel;
        DecayMilliPerMinute = decayMilliPerMinute;
        DecayLabel = decayLabel;
        PrisonRecords = prisonRecords;
        _evidence = evidence;
        _methods = methods;
        EvidenceCount = evidence.Length;
    }
}

/// <summary>
/// Чистая логика экрана и индикаторов розыска: порог реакции, полоса/«звёзды», тексты,
/// доступность кнопок сброса, причины отказа, форматирование и мигание погони.
/// </summary>
/// <remarks>
/// Без зависимости от Godot и без мутации мира: тестируется unit-тестами. Все строки —
/// инвариантная культура, чтобы отображение не зависело от локали ОС.
/// </remarks>
public static class WantedUiPolicy
{
    /// <summary>Период мигания индикатора погони в секундах.</summary>
    public const double ChaseBlinkPeriodSeconds = 0.4;

    /// <summary>Порядок показа способов сброса розыска.</summary>
    public static IReadOnlyList<WantedResetMethod> MethodOrder { get; } = new ReadOnlyCollection<WantedResetMethod>(
        new[]
        {
            WantedResetMethod.Hideout,
            WantedResetMethod.Bribe,
            WantedResetMethod.TransponderSwap,
            WantedResetMethod.FrontierExit,
            WantedResetMethod.PrisonSentence,
            WantedResetMethod.Amnesty,
        });

    /// <summary>Строит модель экрана/индикаторов розыска по состоянию системы.</summary>
    /// <param name="system">Система розыска (не изменяется).</param>
    /// <param name="input">Кошелёк и условия мира; <see langword="null"/> — значения по умолчанию.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    public static WantedUiModel Build(WantedSystem system, WantedUiInput? input = null)
    {
        ArgumentNullException.ThrowIfNull(system);
        input ??= new WantedUiInput();
        WantedSnapshot snapshot = system.CaptureSnapshot();
        WantedResponsePlan plan = snapshot.Response;
        WantedLevelRule rule = LawCatalog.GetLevelRule(snapshot.Level);
        LawJurisdictionPolicy policy = LawCatalog.GetJurisdictionPolicy(snapshot.Jurisdiction);
        int maxLevel = system.Config.MaxLevel;
        int floor = LevelFloorMilli(system, snapshot.Level);
        int next = LawCatalog.HeatToNextLevel(snapshot.Level, maxLevel, system.Config.LevelThresholdsMilli);
        int progress = next <= 0
            ? 1000
            : (int)Math.Clamp((snapshot.HeatMilli - floor) * 1000L / Math.Max(1, next - floor), 0L, 1000L);

        var evidence = BuildEvidence(snapshot);
        var methods = new WantedUiMethod[MethodOrder.Count];
        for (int i = 0; i < MethodOrder.Count; i++)
        {
            methods[i] = BuildMethod(system, snapshot, MethodOrder[i], input);
        }

        return new WantedUiModel(
            snapshot.Level,
            maxLevel,
            rule.Title,
            rule.Description,
            policy.Title,
            policy.Description,
            snapshot.HeatMilli,
            floor,
            next,
            progress,
            Stars(snapshot.Level, maxLevel),
            HudLine(snapshot.Level, maxLevel, rule.Title),
            HubLine(snapshot.Level, maxLevel, rule.Title),
            plan.Flags.HasFlag(WantedResponseFlags.Pursuit),
            plan.IsHidden,
            snapshot.PrisonStatus == PrisonStatus.Detained,
            plan.ScanDue,
            plan.DockAccess,
            DockRefusalReason(snapshot, plan, maxLevel),
            plan.FineDueCredits,
            plan.FineDueCredits > 0 ? "штраф " + Credits(plan.FineDueCredits) : "штрафов нет",
            plan.SearchWindowRemainingSeconds,
            plan.SearchWindowRemainingSeconds > 0 ? "поиск " + Clock(plan.SearchWindowRemainingSeconds) : "поиска нет",
            system.DecayMilliPerMinute,
            DecayLabel(snapshot.HeatMilli, system.DecayMilliPerMinute),
            snapshot.PrisonRecords,
            evidence,
            methods);
    }

    /// <summary>Порог текущего уровня: минимальный «жар», при котором уровень уже наступил.</summary>
    /// <param name="system">Система розыска.</param>
    /// <param name="level">Уровень розыска.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    public static int LevelFloorMilli(WantedSystem system, int level)
    {
        ArgumentNullException.ThrowIfNull(system);
        int[] thresholds = system.Config.LevelThresholdsMilli;
        int index = Math.Clamp(level, 0, thresholds.Length - 1);
        return thresholds[index];
    }

    /// <summary>Полоска уровня из символов: заполнено <paramref name="level"/> позиций из <paramref name="maxLevel"/>.</summary>
    /// <param name="level">Текущий уровень.</param>
    /// <param name="maxLevel">Максимальный уровень (клампится в 0…6).</param>
    public static string Stars(int level, int maxLevel)
    {
        int limit = Math.Clamp(maxLevel, 0, WantedConfig.MaxLevelLimit);
        int filled = Math.Clamp(level, 0, limit);
        return new string('#', filled) + new string('-', limit - filled);
    }

    /// <summary>Короткая строка HUD полёта: «ЧИСТ» или «РОЗЫСК 2/5 · В РОЗЫСКЕ».</summary>
    /// <param name="level">Текущий уровень.</param>
    /// <param name="maxLevel">Максимальный уровень.</param>
    /// <param name="title">Название уровня.</param>
    public static string HudLine(int level, int maxLevel, string title)
        => level <= 0
            ? "ЧИСТ"
            : "РОЗЫСК " + Int(level) + "/" + Int(Math.Max(level, maxLevel)) + " · " + title.ToUpperInvariant();

    /// <summary>Строка статуса хаба станции: «Розыск: нет» или «Розыск 2/5 · В розыске».</summary>
    /// <param name="level">Текущий уровень.</param>
    /// <param name="maxLevel">Максимальный уровень.</param>
    /// <param name="title">Название уровня.</param>
    public static string HubLine(int level, int maxLevel, string title)
        => level <= 0
            ? "Розыск: нет"
            : "Розыск " + Int(level) + "/" + Int(Math.Max(level, maxLevel)) + " · " + title;

    /// <summary>Мигание индикатора погони: чередование яркой и тёмной фазы с периодом <see cref="ChaseBlinkPeriodSeconds"/>.</summary>
    /// <param name="elapsedSeconds">Время с начала мигания, с (отрицательное считается нулём).</param>
    /// <returns><see langword="true"/> — яркая фаза.</returns>
    public static bool BlinkOn(double elapsedSeconds)
    {
        double time = double.IsNaN(elapsedSeconds) || elapsedSeconds < 0.0 ? 0.0 : elapsedSeconds;
        return (int)(time / ChaseBlinkPeriodSeconds) % 2 == 0;
    }

    /// <summary>Нужно ли подтверждение перед выполнением способа (если у него есть риск провала).</summary>
    /// <param name="method">Способ сброса.</param>
    public static bool NeedsConfirmation(WantedResetMethod method)
        => method is WantedResetMethod.Hideout
            or WantedResetMethod.Bribe
            or WantedResetMethod.TransponderSwap
            or WantedResetMethod.FrontierExit;

    /// <summary>Причина отказа в стыковке по плану реакции; пустая строка, если стыковка разрешена.</summary>
    /// <param name="snapshot">Снимок розыска.</param>
    /// <param name="plan">План реакции.</param>
    /// <param name="maxLevel">Максимальный уровень для подписи «N/M»; по умолчанию предел каталога.</param>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    public static string DockRefusalReason(
        WantedSnapshot snapshot,
        WantedResponsePlan plan,
        int maxLevel = WantedConfig.MaxLevelLimit)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.DockAccess)
        {
            return string.Empty;
        }

        if (snapshot.PrisonStatus == PrisonStatus.Detained)
        {
            return "Под стражей: стыковка закрыта до конца срока.";
        }

        WantedLevelRule rule = LawCatalog.GetLevelRule(plan.Level);
        return "Розыск " + Int(plan.Level) + "/" + Int(Math.Max(1, maxLevel))
            + " («" + rule.Title + "»): станция закрывает стыковку. Сбросьте розыск — взятка, транспондер, схрон или срок.";
    }

    /// <summary>
    /// Короткий текст отказа в стыковке для строки цели полётного HUD (помещается в одну строку),
    /// в отличие от полного <see cref="DockRefusalReason"/>, который уходит в тост.
    /// </summary>
    /// <param name="plan">План реакции.</param>
    /// <param name="maxLevel">Максимальный уровень для подписи «N/M»; по умолчанию предел каталога.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    public static string ShortDockRefusal(WantedResponsePlan plan, int maxLevel = WantedConfig.MaxLevelLimit)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return "СТЫКОВКА ЗАПРЕЩЕНА: РОЗЫСК " + Int(plan.Level) + "/" + Int(Math.Max(1, maxLevel));
    }

    /// <summary>Форматирует кредиты без разделителей групп: «4425 кр.».</summary>
    /// <param name="credits">Сумма.</param>
    public static string Credits(long credits)
        => Math.Max(0L, credits).ToString("0", CultureInfo.InvariantCulture) + " кр.";

    /// <summary>Форматирует время в мм:сс (округление вверх до целой секунды).</summary>
    /// <param name="seconds">Длительность, с.</param>
    public static string Clock(int seconds)
    {
        int total = Math.Max(0, seconds);
        return (total / 60).ToString("00", CultureInfo.InvariantCulture)
            + ":" + (total % 60).ToString("00", CultureInfo.InvariantCulture);
    }

    /// <summary>Форматирует «жар» в баллах с одним знаком: 12 345 милли → «12.3».</summary>
    /// <param name="milli">«Жар» в милли-единицах.</param>
    public static string Heat(long milli)
        => (Math.Max(0L, milli) / 1000.0).ToString("0.0", CultureInfo.InvariantCulture);

    /// <summary>Оценка «когда отпустит» по текущему «жару» и скорости затухания.</summary>
    /// <param name="heatMilli">Текущий «жар».</param>
    /// <param name="decayMilliPerMinute">Затухание в милли-единицах за минуту.</param>
    public static string DecayLabel(long heatMilli, int decayMilliPerMinute)
    {
        if (heatMilli <= 0L)
        {
            return string.Empty;
        }

        if (decayMilliPerMinute <= 0)
        {
            return "затухание остановлено юрисдикцией";
        }

        long minutes = (heatMilli + decayMilliPerMinute - 1L) / decayMilliPerMinute;
        return "остынет за ≈ " + (minutes >= 60L ? (minutes / 60L) + " ч" : minutes + " мин")
            + " (без новых нарушений)";
    }

    /// <summary>Подпись категории доказательства.</summary>
    /// <param name="kind">Тип доказательства.</param>
    public static string EvidenceKindLabel(WantedEvidenceKind kind) => kind switch
    {
        WantedEvidenceKind.Witness => "свидетель",
        WantedEvidenceKind.Camera => "камера",
        WantedEvidenceKind.ShipScanner => "сканер корабля",
        WantedEvidenceKind.StationLog => "журнал станции",
        WantedEvidenceKind.FactionReport => "рапорт фракции",
        _ => "запись",
    };

    /// <summary>Подпись категории свидетеля.</summary>
    /// <param name="witness">Категория свидетеля.</param>
    public static string WitnessLabel(WitnessKind witness) => witness switch
    {
        WitnessKind.Civilian => "гражданский",
        WitnessKind.Dockworker => "докер",
        WitnessKind.Guard => "охрана",
        WitnessKind.Officer => "офицер",
        WitnessKind.Pilot => "пилот",
        WitnessKind.Drone => "дрон",
        _ => "нет",
    };

    /// <summary>Подпись места правонарушения.</summary>
    /// <param name="area">Место.</param>
    public static string AreaLabel(LawAreaKind area) => area switch
    {
        LawAreaKind.StationInterior => "интерьер станции",
        LawAreaKind.StationDock => "док станции",
        LawAreaKind.SystemSpace => "космос системы",
        LawAreaKind.PlanetSurface => "поверхность планеты",
        LawAreaKind.Settlement => "поселение",
        LawAreaKind.DeepSpace => "глубокий космос",
        _ => "неизвестно",
    };

    /// <summary>Подпись способа сброса для кнопки.</summary>
    /// <param name="method">Способ.</param>
    public static string MethodTitle(WantedResetMethod method) => method switch
    {
        WantedResetMethod.Hideout => "Схрон",
        WantedResetMethod.Bribe => "Взятка",
        WantedResetMethod.TransponderSwap => "Сменить транспондер",
        WantedResetMethod.FrontierExit => "Уйти во фронтир",
        WantedResetMethod.PrisonSentence => "Отбыть срок",
        WantedResetMethod.Amnesty => "Амнистия",
        WantedResetMethod.Time => "Подождать",
        _ => "Способ",
    };

    /// <summary>Короткое описание способа сброса.</summary>
    /// <param name="method">Способ.</param>
    public static string MethodDescription(WantedResetMethod method) => method switch
    {
        WantedResetMethod.Hideout => "Переждать в тихом месте, пока о вас не забудут.",
        WantedResetMethod.Bribe => "Заплатить тому, кто ведёт ваше дело.",
        WantedResetMethod.TransponderSwap => "Новое имя корабля: старое дело останется в архиве.",
        WantedResetMethod.FrontierExit => "Уйти туда, где вами не интересуются.",
        WantedResetMethod.PrisonSentence => "Заплатить штраф и отбыть срок; рецидив повысит будущую тяжесть.",
        WantedResetMethod.Amnesty => "Фракция закрывает дело за былые заслуги.",
        WantedResetMethod.Time => "Естественное затухание: просто не нарушать.",
        _ => string.Empty,
    };

    private static WantedUiEvidence[] BuildEvidence(WantedSnapshot snapshot)
    {
        IReadOnlyList<WantedEvidence> source = snapshot.Evidence;
        long heat = Math.Max(1L, snapshot.HeatMilli);
        var result = new WantedUiEvidence[source.Count];
        for (int i = 0; i < source.Count; i++)
        {
            WantedEvidence record = source[i];
            WantedReasonProfile profile = LawCatalog.GetReasonProfile(record.Reason);
            string kind = EvidenceKindLabel(record.Kind);
            string witness = WitnessLabel(record.Witness);
            string area = AreaLabel(record.Area);
            string location = record.LocationLabel;
            string place = location.Length == 0 ? area : area + " «" + location + "»";
            string details = profile.Title + " · " + kind;
            if (record.WitnessCount > 0)
            {
                details += " · свид. " + Int(record.WitnessCount);
            }

            if (record.CameraCount > 0)
            {
                details += " · камер " + Int(record.CameraCount);
            }

            if (record.Witness != WitnessKind.None)
            {
                details += " (" + witness + ")";
            }

            int share = (int)Math.Clamp(record.RemainingMilli * 1000L / heat, 0L, 1000L);
            result[i] = new WantedUiEvidence(
                record.Reason,
                profile.Title,
                kind,
                witness,
                area,
                location,
                record.RemainingMilli,
                share,
                (int)Math.Clamp(record.ExpiresSecond - snapshot.CurrentSecond, 0L, (long)WantedConfig.MaxTimerSeconds),
                details + " · " + place,
                details,
                place);
        }

        return result;
    }

    private static WantedUiMethod BuildMethod(
        WantedSystem system,
        WantedSnapshot snapshot,
        WantedResetMethod method,
        WantedUiInput input)
    {
        var context = new WantedResetContext
        {
            Credits = input.Credits,
            InHideout = input.InHideout,
            HasCleanTransponder = input.HasCleanTransponder,
            TargetJurisdiction = LawJurisdictionKind.Frontier,
            Faction = method == WantedResetMethod.Amnesty ? input.AmnestyFaction : null,
            Second = snapshot.CurrentSecond,
        };
        WantedResetOption option = system.DescribeReset(method, context);
        string cost = option.CostCredits <= 0 ? "бесплатно" : Credits(option.CostCredits);
        string chance = option.Rolled
            ? (option.ChancePermille / 10).ToString(CultureInfo.InvariantCulture) + "%"
            : "гарантированно";
        string status = option.Available
            ? string.Empty
            : option.CooldownRemainingSeconds > 0
                ? "кулдаун " + Clock(option.CooldownRemainingSeconds)
                : option.Reason;
        return new WantedUiMethod(
            method,
            MethodTitle(method),
            MethodDescription(method),
            cost,
            chance,
            status,
            option.Available,
            option.Risky,
            option.RiskText,
            option.CostCredits,
            option.ChancePermille,
            option.CooldownRemainingSeconds,
            MethodTitle(method) + " · " + cost + " · " + chance);
    }

    private static string Int(int value) => value.ToString(CultureInfo.InvariantCulture);
}