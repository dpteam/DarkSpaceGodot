using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Economy;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.ALife;

/// <summary>Настроение станции (ось «спокойно / нервно / ажиотаж / уныние»).</summary>
public enum StationMood
{
    /// <summary>Спокойно: станция живёт размеренно.</summary>
    Calm = 0,

    /// <summary>Нервно: напряжение в залах и у шлюза.</summary>
    Uneasy = 1,

    /// <summary>Ажиотаж: док и рынок перегружены.</summary>
    Bustling = 2,

    /// <summary>Уныние: дела идут вяло, надежды мало.</summary>
    Gloomy = 3,
}

/// <summary>Загруженность дока/трафика станции (вторая ось настроения).</summary>
public enum StationTraffic
{
    /// <summary>Тихо: караванов почти нет.</summary>
    Quiet = 0,

    /// <summary>Обычный фон.</summary>
    Steady = 1,

    /// <summary>Многолюдно: очередь у шлюза.</summary>
    Busy = 2,
}

/// <summary>Направление ценового слуха (только текст, без влияния на реальные цены).</summary>
public enum PriceRumorDirection
{
    /// <summary>Слух о снижении цены.</summary>
    Down = 0,

    /// <summary>Слух о росте цены.</summary>
    Up = 1,
}

/// <summary>Свежая новость табло станции.</summary>
/// <param name="Code">Стабильный код шаблона (например, <c>shortage</c>, <c>prihod</c>).</param>
/// <param name="Category">Категория новости.</param>
/// <param name="Text">Готовый короткий русский текст (инвариантная культура).</param>
/// <param name="ImportancePermille">Важность 0..999 (больше — выше на табло).</param>
/// <param name="CreatedSecond">Игровая секунда начала экономических суток новости.</param>
public sealed record LivingStationNews(
    string Code,
    NewsCategory Category,
    string Text,
    int ImportancePermille,
    long CreatedSecond);

/// <summary>Ценовой слух рынка станции.</summary>
/// <remarks>
/// Слух — исключительно текст для табло/бара/инфо-плашки. Он не меняет ни
/// <see cref="StationSnapshot"/>, ни <c>StationMarket</c>, ни golden-котировки ядра.
/// </remarks>
/// <param name="CommodityId">Идентификатор товара QQ23 (0..16).</param>
/// <param name="CommodityName">Название товара из каталога.</param>
/// <param name="Direction">Направление слуха (рост/снижение).</param>
/// <param name="ConfidencePermille">Уверенность слуха 0..999 (всегда «слух», не факт).</param>
/// <param name="Text">Готовая фраза для UI.</param>
public sealed record StationPriceRumor(
    int CommodityId,
    string CommodityName,
    PriceRumorDirection Direction,
    int ConfidencePermille,
    string Text);

/// <summary>Реплика-слух бармена, привязанная к A-Life теме станции.</summary>
/// <param name="Code">Код темы: <c>traffic</c>, <c>shortage</c>, <c>faction</c>, <c>architect</c>, <c>prihod</c>.</param>
/// <param name="Text">Готовая реплика (≤ 74 символов, влезает в диалоговое окно 640×480).</param>
public sealed record BartenderRumor(string Code, string Text);

/// <summary>Пункт сводки «Пока вас не было».</summary>
/// <param name="Code">Стабильный код изменения (<c>shift</c>, <c>mood</c>, <c>traffic</c>, <c>news</c>, <c>same</c>).</param>
/// <param name="Text">Готовый короткий текст.</param>
public sealed record StationVisitChange(string Code, string Text);

/// <summary>
/// Запоминаемый итог последнего визита на станцию — вход для расчёта «Пока вас не было».
/// </summary>
/// <param name="TimeSeconds">Игровая секунда визита.</param>
/// <param name="RunIndex">Номер смены визита.</param>
/// <param name="VisitNumber">Порядковый номер визита (с 1).</param>
/// <param name="Mood">Настроение станции на момент визита.</param>
/// <param name="Traffic">Загруженность дока на момент визита.</param>
/// <param name="NewsCodes">Коды новостей табло на момент визита.</param>
public sealed record LivingStationVisitRecord(
    long TimeSeconds,
    int RunIndex,
    int VisitNumber,
    StationMood Mood,
    StationTraffic Traffic,
    IReadOnlyList<string> NewsCodes);

/// <summary>
/// Вход генератора «живой станции». Всё время и номер визита инъецируются снаружи.
/// </summary>
/// <remarks>
/// <see cref="Economy"/> и <see cref="Faction"/> — статические признаки станции-хоста; если не заданы,
/// генератор пытается вывести их из сида через <see cref="ALifeSystemStatics.Describe"/>.
/// </remarks>
/// <param name="WorldSeed">Мировой сид вселенной.</param>
/// <param name="SystemIndex">Индекс системы станции (≥ 0).</param>
/// <param name="StationName">Название станции (пустое заменяется на «ТИХАЯ ПРИСТАНЬ»).</param>
/// <param name="HostPlanetType">Тип планеты-хозяина (входит в сид).</param>
/// <param name="RunIndex">Номер смены (≥ 0).</param>
/// <param name="TimeSeconds">Игровое время визита в секундах (инъецируется; отрицательное трактуется как 0).</param>
/// <param name="VisitNumber">Порядковый номер визита (с 1; 0 допустим как «первый»).</param>
/// <param name="Economy">Необязательный тип экономики станции.</param>
/// <param name="Faction">Необязательная контролирующая фракция.</param>
/// <param name="PreviousVisit">Запись прошлого визита или <see langword="null"/> для первого визита.</param>
/// <param name="GalaxyIndex">Индекс галактики (по умолчанию 0; ≥ 0).</param>
public sealed record LivingStationRequest(
    ulong WorldSeed,
    int SystemIndex,
    string StationName,
    PlanetType HostPlanetType,
    int RunIndex,
    long TimeSeconds,
    int VisitNumber,
    EconomyType? Economy = null,
    FactionType? Faction = null,
    LivingStationVisitRecord? PreviousVisit = null,
    int GalaxyIndex = 0);

/// <summary>
/// Детерминированный снимок «живой станции» для станционного хаба Phase 1.
/// </summary>
/// <remarks>
/// Слой автономен и не влияет на <c>SimulationSnapshot</c>, golden, сеть и баланс:
/// это только текстовые/данные подсказки для табло, бара, рынка (слухи) и сводки возврата.
/// </remarks>
public sealed class LivingStationSnapshot
{
    /// <summary>Мировой сид, для которого построен снимок.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Индекс галактики.</summary>
    public int GalaxyIndex { get; init; }

    /// <summary>Индекс системы.</summary>
    public int SystemIndex { get; init; }

    /// <summary>Нормализованное название станции.</summary>
    public string StationName { get; init; } = string.Empty;

    /// <summary>Тип планеты-хозяина.</summary>
    public PlanetType HostPlanetType { get; init; }

    /// <summary>Тип экономики станции.</summary>
    public EconomyType Economy { get; init; }

    /// <summary>Контролирующая фракция.</summary>
    public FactionType Faction { get; init; }

    /// <summary>Номер смены.</summary>
    public int RunIndex { get; init; }

    /// <summary>Игровая секунда снимка.</summary>
    public long TimeSeconds { get; init; }

    /// <summary>Порядковый номер визита (с 1).</summary>
    public int VisitNumber { get; init; }

    /// <summary>Настроение станции.</summary>
    public StationMood Mood { get; init; }

    /// <summary>Русская подпись настроения («спокойно», «нервно», …).</summary>
    public string MoodLabel { get; init; } = string.Empty;

    /// <summary>Числовая оценка настроения 0..999 (для шкалы/цвета).</summary>
    public int MoodPermille { get; init; }

    /// <summary>Загруженность дока.</summary>
    public StationTraffic Traffic { get; init; }

    /// <summary>Русская подпись трафика («тихо», «обычно», «многолюдно»).</summary>
    public string TrafficLabel { get; init; } = string.Empty;

    /// <summary>2–4 свежие новости табло (отсортированы по важности).</summary>
    public IReadOnlyList<LivingStationNews> News { get; init; } = Array.Empty<LivingStationNews>();

    /// <summary>2–3 ценовых слуха рынка (только текст).</summary>
    public IReadOnlyList<StationPriceRumor> PriceRumors { get; init; } = Array.Empty<StationPriceRumor>();

    /// <summary>2–3 реплики-слуха бармена.</summary>
    public IReadOnlyList<BartenderRumor> BartenderRumors { get; init; } = Array.Empty<BartenderRumor>();

    /// <summary>1–3 пункта сводки «Пока вас не было» (пусто на первом визите).</summary>
    public IReadOnlyList<StationVisitChange> WhileAway { get; init; } = Array.Empty<StationVisitChange>();

    /// <summary>Сколько игровых секунд прошло с прошлого визита (0 на первом визите).</summary>
    public long WhileAwayElapsedSeconds { get; init; }

    /// <summary>Есть ли что показать в сводке «Пока вас не было».</summary>
    public bool HasWhileAway => WhileAway.Count > 0;

    /// <summary>Короткая строка настроения и трафика для инфо-плашки.</summary>
    public string MoodSummary
        => string.Create(CultureInfo.InvariantCulture, $"Настроение: {MoodLabel} · трафик: {TrafficLabel}");

    /// <summary>Формирует запись визита для <see cref="LivingStationVisitLedger"/>.</summary>
    public LivingStationVisitRecord ToVisitRecord()
    {
        var codes = new string[News.Count];
        for (int i = 0; i < News.Count; i++)
        {
            codes[i] = News[i].Code;
        }

        return new LivingStationVisitRecord(TimeSeconds, RunIndex, VisitNumber, Mood, Traffic, codes);
    }
}

/// <summary>Русские подписи осей настроения и статических признаков станции.</summary>
public static class LivingStationLabels
{
    /// <summary>Русская подпись настроения станции.</summary>
    public static string MoodLabel(StationMood mood) => mood switch
    {
        StationMood.Calm => "спокойно",
        StationMood.Uneasy => "нервно",
        StationMood.Bustling => "ажиотаж",
        StationMood.Gloomy => "уныние",
        _ => "неизвестно",
    };

    /// <summary>Русская подпись загруженности дока.</summary>
    public static string TrafficLabel(StationTraffic traffic) => traffic switch
    {
        StationTraffic.Quiet => "тихо",
        StationTraffic.Steady => "обычно",
        StationTraffic.Busy => "многолюдно",
        _ => "неизвестно",
    };

    /// <summary>Краткое наречие трафика для новостей и реплик («тихо», «людно», «жарко»).</summary>
    public static string TrafficAdverb(StationTraffic traffic) => traffic switch
    {
        StationTraffic.Quiet => "тихо",
        StationTraffic.Steady => "людно",
        StationTraffic.Busy => "жарко",
        _ => "обычно",
    };

    /// <summary>Русское имя фракции для новостей и слухов.</summary>
    public static string FactionName(FactionType faction) => faction switch
    {
        FactionType.EmpireOfDawn => "Империя Зари",
        FactionType.VoidSyndicate => "Синдикат Пустоты",
        FactionType.OrderOfKeepers => "Орден Хранителей",
        FactionType.FreeClans => "Свободные Кланы",
        _ => faction.ToString(),
    };
}

/// <summary>
/// Детерминированный генератор снимка «живой станции» Phase 1.
/// </summary>
/// <remarks>
/// <para>
/// Результат зависит только от <see cref="LivingStationRequest"/>: мирового сида, системы,
/// названия/типа планеты станции, смены, инъецированного времени, номера визита и (необязательно)
/// прошлого визита. Внутри нет системных часов, системного генератора случайных чисел и
/// зависимости от текущей культуры; все решения — stateless-хеши <see cref="ALifeSeeds"/>
/// в домене <see cref="ALifeDomain.StationLife"/>.
/// </para>
/// <para>
/// Слой ничего не мутирует: цены/торговля/снимок симуляции и golden остаются прежними.
/// </para>
/// </remarks>
public static class LivingStationGenerator
{
    /// <summary>Длительность экономических суток для темпа новостей, игровые секунды.</summary>
    public const long NewsCycleSeconds = 300;

    /// <summary>Максимальная длина строки новости табло (символов).</summary>
    public const int MaxNewsTextLength = 52;

    /// <summary>Максимальная длина реплики бармена (символов).</summary>
    public const int MaxBartenderLineLength = 74;

    private const ulong PurposeCycle = 100;
    private const ulong PurposeMood = 101;
    private const ulong PurposeTraffic = 102;
    private const ulong PurposeNewsOrder = 103;
    private const ulong PurposeNewsCount = 104;
    private const ulong PurposeNewsVariant = 105;
    private const ulong PurposeNewsCommodity = 106;
    private const ulong PurposeNewsTicket = 107;
    private const ulong PurposePriceOrder = 108;
    private const ulong PurposePriceCount = 109;
    private const ulong PurposePriceDirection = 110;
    private const ulong PurposePriceVariant = 111;
    private const ulong PurposePriceConfidence = 112;
    private const ulong PurposeBartenderTheme = 113;
    private const ulong PurposeBartenderVariant = 114;
    private const ulong PurposeBartenderCommodity = 115;
    private const ulong PurposeBartenderStep = 116;

    private const int NewsTopicCount = 11;
    private const int BartenderThemeCount = 5;

    private static readonly string[] BartenderThemeCodes = { "traffic", "shortage", "faction", "architect", "prihod" };

    /// <summary>
    /// Строит детерминированный снимок станции. Повторный вызов с теми же аргументами даёт
    /// идентичные данные; разные сид/время/визит дают разные новости, слухи и настроение.
    /// </summary>
    /// <param name="request">Параметры станции, инъецированное время и прошлый визит.</param>
    /// <returns>Снимок «живой станции» (только данные/текст).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="request"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если индексы систем/галактик/смен/визитов отрицательны.</exception>
    public static LivingStationSnapshot Generate(LivingStationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.GalaxyIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(request), request.GalaxyIndex, "Индекс галактики не может быть отрицательным.");
        }

        if (request.SystemIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(request), request.SystemIndex, "Индекс системы не может быть отрицательным.");
        }

        if (request.RunIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(request), request.RunIndex, "Индекс смены не может быть отрицательным.");
        }

        if (request.VisitNumber < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(request), request.VisitNumber, "Номер визита не может быть отрицательным.");
        }

        string stationName = NormalizeStationName(request.StationName);
        long timeSeconds = Math.Max(0L, request.TimeSeconds);
        int visitNumber = Math.Max(1, request.VisitNumber);
        (EconomyType economy, FactionType faction) = ResolveTraits(request, stationName);
        ulong systemKey = ((ulong)(uint)request.GalaxyIndex << 32) | (uint)request.SystemIndex;
        ulong root = BuildRoot(request, systemKey, stationName);
        long epoch = timeSeconds / NewsCycleSeconds;
        ulong cycleKey = ALifeSeeds.For(root, ALifeDomain.StationLife, systemKey, epoch, PurposeCycle, visitNumber);

        StationMood mood = ComputeMood(cycleKey, systemKey, epoch, economy, faction, out int moodPermille);
        string moodLabel = LivingStationLabels.MoodLabel(mood);
        StationTraffic traffic = ComputeTraffic(cycleKey, systemKey, epoch, mood);
        string trafficLabel = LivingStationLabels.TrafficLabel(traffic);

        IReadOnlyList<LivingStationNews> news = BuildNews(cycleKey, systemKey, epoch, traffic, faction);
        IReadOnlyList<StationPriceRumor> priceRumors = BuildPriceRumors(cycleKey, systemKey, epoch, economy);
        IReadOnlyList<BartenderRumor> bartenderRumors = BuildBartenderRumors(cycleKey, systemKey, epoch, traffic, faction);
        (IReadOnlyList<StationVisitChange> whileAway, long elapsed) = BuildWhileAway(
            request.PreviousVisit,
            timeSeconds,
            request.RunIndex,
            mood,
            traffic,
            news);

        return new LivingStationSnapshot
        {
            WorldSeed = request.WorldSeed,
            GalaxyIndex = request.GalaxyIndex,
            SystemIndex = request.SystemIndex,
            StationName = stationName,
            HostPlanetType = request.HostPlanetType,
            Economy = economy,
            Faction = faction,
            RunIndex = request.RunIndex,
            TimeSeconds = timeSeconds,
            VisitNumber = visitNumber,
            Mood = mood,
            MoodLabel = moodLabel,
            MoodPermille = moodPermille,
            Traffic = traffic,
            TrafficLabel = trafficLabel,
            News = news,
            PriceRumors = priceRumors,
            BartenderRumors = bartenderRumors,
            WhileAway = whileAway,
            WhileAwayElapsedSeconds = elapsed,
        };
    }

    private static (EconomyType Economy, FactionType Faction) ResolveTraits(LivingStationRequest request, string stationName)
    {
        if (request.Economy is { } economy && request.Faction is { } faction)
        {
            return (economy, faction);
        }

        try
        {
            SystemStaticInfo info = ALifeSystemStatics.Describe(
                request.WorldSeed,
                new SystemKey(request.GalaxyIndex, request.SystemIndex));
            return (request.Economy ?? info.Economy, request.Faction ?? info.Faction);
        }
        catch (ArgumentOutOfRangeException)
        {
            ulong fallback = SeedHelperCombine(request.WorldSeed, stationName, request.SystemIndex, request.RunIndex);
            EconomyType fallbackEconomy = (EconomyType)(int)(fallback % 6UL);
            FactionType fallbackFaction = (FactionType)(int)((fallback >> 8) % 4UL);
            return (request.Economy ?? fallbackEconomy, request.Faction ?? fallbackFaction);
        }
    }

    private static ulong SeedHelperCombine(ulong worldSeed, string stationName, int systemIndex, int runIndex)
    {
        // Локальный fallback для несуществующих систем: без обращения к генераторам и без культуры.
        ulong h = ALifeSeeds.Mix(worldSeed ^ 0x53544154494F4E31UL);
        h = ALifeSeeds.Mix(h ^ SeedHelper.FromString(stationName));
        h = ALifeSeeds.Mix(h ^ (ulong)(uint)systemIndex);
        h = ALifeSeeds.Mix(h ^ ((ulong)(uint)runIndex + 0x9E3779B97F4A7C15UL));
        return h;
    }

    private static ulong BuildRoot(LivingStationRequest request, ulong systemKey, string stationName)
    {
        ulong h = ALifeSeeds.Mix(request.WorldSeed ^ 0x4C4956494E475354UL);
        h = ALifeSeeds.Mix(h ^ systemKey);
        h = ALifeSeeds.Mix(h ^ SeedHelper.FromString(stationName.ToUpperInvariant()));
        h = ALifeSeeds.Mix(h ^ ((ulong)(uint)request.HostPlanetType + 0x9E3779B97F4A7C15UL));
        h = ALifeSeeds.Mix(h ^ ((ulong)(uint)request.RunIndex + 0xBF58476D1CE4E5B9UL));
        h = ALifeSeeds.Mix(h ^ ((ulong)(uint)request.GalaxyIndex + 0x94D049BB133111EBUL));
        return h;
    }

    private static string NormalizeStationName(string? stationName)
    {
        string trimmed = (stationName ?? string.Empty).Trim();
        return trimmed.Length == 0 ? "ТИХАЯ ПРИСТАНЬ" : trimmed;
    }

    private static StationMood ComputeMood(
        ulong cycleKey,
        ulong systemKey,
        long epoch,
        EconomyType economy,
        FactionType faction,
        out int moodPermille)
    {
        int roll = ALifeSeeds.Permille(ALifeSeeds.For(cycleKey, ALifeDomain.StationLife, systemKey, epoch, PurposeMood, 0));
        int bias = EconomyMoodBias(economy) + FactionMoodBias(faction);
        int score = ((roll + bias) % 1000 + 1000) % 1000;
        moodPermille = score;
        return score < 300 ? StationMood.Calm
            : score < 550 ? StationMood.Uneasy
            : score < 800 ? StationMood.Bustling
            : StationMood.Gloomy;
    }

    private static int EconomyMoodBias(EconomyType economy) => economy switch
    {
        EconomyType.Pirate => 110,
        EconomyType.Military => 40,
        EconomyType.Technocratic => 10,
        EconomyType.Religious => -20,
        EconomyType.Agricultural => -30,
        _ => 0,
    };

    private static int FactionMoodBias(FactionType faction) => faction switch
    {
        FactionType.VoidSyndicate => 60,
        FactionType.FreeClans => -20,
        FactionType.OrderOfKeepers => -10,
        _ => 0,
    };

    private static StationTraffic ComputeTraffic(
        ulong cycleKey,
        ulong systemKey,
        long epoch,
        StationMood mood)
    {
        int roll = ALifeSeeds.Permille(ALifeSeeds.For(cycleKey, ALifeDomain.StationLife, systemKey, epoch, PurposeTraffic, 0));
        if (mood == StationMood.Bustling)
        {
            roll = Math.Min(999, roll + 150);
        }
        else if (mood == StationMood.Gloomy)
        {
            roll = Math.Max(0, roll - 120);
        }

        return roll < 300 ? StationTraffic.Quiet
            : roll < 700 ? StationTraffic.Steady
            : StationTraffic.Busy;
    }

    private static IReadOnlyList<LivingStationNews> BuildNews(
        ulong cycleKey,
        ulong systemKey,
        long epoch,
        StationTraffic traffic,
        FactionType faction)
    {
        int itemCount = 2 + ALifeSeeds.Range(
            ALifeSeeds.For(cycleKey, ALifeDomain.StationLife, systemKey, epoch, PurposeNewsCount, 0),
            0,
            3);
        ulong orderHash = ALifeSeeds.For(cycleKey, ALifeDomain.StationLife, systemKey, epoch, PurposeNewsOrder, 0);
        int start = ALifeSeeds.Range(orderHash, 0, NewsTopicCount);
        int step = 1 + ALifeSeeds.Range(orderHash >> 16, 0, NewsTopicCount - 1);
        long createdSecond = epoch * NewsCycleSeconds;
        var items = new List<LivingStationNews>(itemCount);
        for (int slot = 0; slot < itemCount; slot++)
        {
            int topic = (start + (slot * step)) % NewsTopicCount;
            ulong variantHash = ALifeSeeds.For(cycleKey, ALifeDomain.StationLife, systemKey, epoch, PurposeNewsVariant, topic);
            ulong commodityHash = ALifeSeeds.For(cycleKey, ALifeDomain.StationLife, systemKey, epoch, PurposeNewsCommodity, topic);
            ulong ticketHash = ALifeSeeds.For(cycleKey, ALifeDomain.StationLife, systemKey, epoch, PurposeNewsTicket, topic);
            string commodity = CommodityCatalog.GetById(ALifeSeeds.Range(commodityHash, 0, CommodityCatalog.Count)).Name;
            string trafficWord = LivingStationLabels.TrafficAdverb(traffic);
            string factionName = LivingStationLabels.FactionName(faction);
            int ticket = 100 + ALifeSeeds.Range(ticketHash, 0, 900);
            (string code, NewsCategory category, string text, int importance) = topic switch
            {
                0 => ("shortage", NewsCategory.Shortage, $"Дефицит: «{commodity}» на исходе.", 780),
                1 => ("traffic", NewsCategory.Economy, $"В доках {trafficWord}: караваны идут косяком.", 520),
                2 => ("patrol", NewsCategory.Security, $"«{factionName}» усиливает патрули у шлюза.", 640),
                3 => ("architect", NewsCategory.Culture, $"Архитектор продлил отпуск. Тикет №{ticket.ToString(CultureInfo.InvariantCulture)} открыт.", 480),
                4 => ("prihod", NewsCategory.Culture, "«Приход» зовёт экипажи: сходка у друзей.", 500),
                5 => ("price-up", NewsCategory.Economy, $"Слух: «{commodity}» скоро подорожает.", 460),
                6 => ("price-down", NewsCategory.Economy, $"Слух: «{commodity}» скоро подешевеет.", 460),
                7 => ("temple", NewsCategory.Culture, "В храме день тишины: жалобы шёпотом.", 360),
                8 => ("bar", NewsCategory.Culture, "Бармен: слухи по акции — три за репутацию.", 340),
                9 => ("pirates", NewsCategory.Security, "На орбите пираты: держитесь от бара подальше.", 680),
                _ => ("meteo", NewsCategory.Economy, "Метеосводка: солнечный ветер, видимость норм.", 300),
            };
            int importancePermille = Math.Clamp(importance + ALifeSeeds.Signed(variantHash, 40), 0, 999);
            items.Add(new LivingStationNews(code, category, text, importancePermille, createdSecond));
        }

        items.Sort(static (left, right) =>
        {
            int byImportance = right.ImportancePermille.CompareTo(left.ImportancePermille);
            return byImportance != 0 ? byImportance : string.CompareOrdinal(left.Code, right.Code);
        });
        return items;
    }

    private static IReadOnlyList<StationPriceRumor> BuildPriceRumors(
        ulong cycleKey,
        ulong systemKey,
        long epoch,
        EconomyType economy)
    {
        int itemCount = 2 + ALifeSeeds.Range(
            ALifeSeeds.For(cycleKey, ALifeDomain.StationLife, systemKey, epoch, PurposePriceCount, 0),
            0,
            2);
        ulong orderHash = ALifeSeeds.For(cycleKey, ALifeDomain.StationLife, systemKey, epoch, PurposePriceOrder, 0);
        int start = ALifeSeeds.Range(orderHash, 0, CommodityCatalog.Count);
        int step = 1 + ALifeSeeds.Range(orderHash >> 16, 0, CommodityCatalog.Count - 1);
        var rumors = new List<StationPriceRumor>(itemCount);
        for (int slot = 0; slot < itemCount; slot++)
        {
            int commodityId = (start + (slot * step)) % CommodityCatalog.Count;
            string name = CommodityCatalog.GetById(commodityId).Name;
            ulong directionHash = ALifeSeeds.For(cycleKey, ALifeDomain.StationLife, systemKey, epoch, PurposePriceDirection, slot);
            int bias = StationEconomyProfiles.IsConsumed(economy, commodityId) ? 200
                : StationEconomyProfiles.IsProduced(economy, commodityId) ? -200
                : 0;
            bool up = ALifeSeeds.Permille(directionHash) < 500 + bias;
            int confidence = 300 + ALifeSeeds.Range(
                ALifeSeeds.For(cycleKey, ALifeDomain.StationLife, systemKey, epoch, PurposePriceConfidence, slot),
                0,
                400);
            int phraseIndex = ALifeSeeds.Range(
                ALifeSeeds.For(cycleKey, ALifeDomain.StationLife, systemKey, epoch, PurposePriceVariant, slot),
                0,
                4);
            string phrase = phraseIndex switch
            {
                0 => "Говорят",
                1 => "Шепчут",
                2 => "Слух",
                _ => "На рынке судачат",
            };
            string text = up
                ? $"{phrase}: «{name}» подорожает."
                : $"{phrase}: «{name}» подешевеет.";
            rumors.Add(new StationPriceRumor(
                commodityId,
                name,
                up ? PriceRumorDirection.Up : PriceRumorDirection.Down,
                confidence,
                text));
        }

        return rumors;
    }

    private static IReadOnlyList<BartenderRumor> BuildBartenderRumors(
        ulong cycleKey,
        ulong systemKey,
        long epoch,
        StationTraffic traffic,
        FactionType faction)
    {
        ulong orderHash = ALifeSeeds.For(cycleKey, ALifeDomain.StationLife, systemKey, epoch, PurposeBartenderTheme, 0);
        int start = ALifeSeeds.Range(orderHash, 0, BartenderThemeCount);
        int step = 1 + ALifeSeeds.Range(
            ALifeSeeds.For(cycleKey, ALifeDomain.StationLife, systemKey, epoch, PurposeBartenderStep, 0),
            0,
            BartenderThemeCount - 1);
        string trafficWord = LivingStationLabels.TrafficAdverb(traffic);
        string factionName = LivingStationLabels.FactionName(faction);
        string commodity = CommodityCatalog.GetById(ALifeSeeds.Range(
            ALifeSeeds.For(cycleKey, ALifeDomain.StationLife, systemKey, epoch, PurposeBartenderCommodity, 0),
            0,
            CommodityCatalog.Count)).Name;
        var rumors = new List<BartenderRumor>(3);
        for (int slot = 0; slot < 3; slot++)
        {
            int theme = (start + (slot * step)) % BartenderThemeCount;
            bool second = ALifeSeeds.Permille(ALifeSeeds.For(
                cycleKey,
                ALifeDomain.StationLife,
                systemKey,
                epoch,
                PurposeBartenderVariant,
                theme)) >= 500;
            string text = theme switch
            {
                0 => second
                    ? $"Слышал, в доке {trafficWord}. Компот от этого не дешевеет."
                    : $"В доке {trafficWord}: караваны не ждут, а я наливаю.",
                1 => second
                    ? $"Дефицит на «{commodity}»? В баре всегда есть компот."
                    : $"Говорят, «{commodity}» на исходе. Бери, пока Архитектор не заметил.",
                2 => second
                    ? $"Люди «{factionName}» хмурые. Не спорь с ними о кредитах."
                    : $"«{factionName}» снова делит орбиту. Ставлю на тех, кто платит.",
                3 => second
                    ? "Архитектор не отвечает на тикеты. Зато отвечает касса."
                    : "Архитектор в отпуске, а склад пустеет? Так бывает.",
                _ => second
                    ? "В «Приходе» говорят: делить добычу — дело невозможное."
                    : "Слыхал про «Приход»? Сходка у друзей — дело добровольное.",
            };
            rumors.Add(new BartenderRumor(BartenderThemeCodes[theme], text));
        }

        return rumors;
    }

    private static (IReadOnlyList<StationVisitChange> Changes, long ElapsedSeconds) BuildWhileAway(
        LivingStationVisitRecord? previous,
        long timeSeconds,
        int runIndex,
        StationMood mood,
        StationTraffic traffic,
        IReadOnlyList<LivingStationNews> news)
    {
        if (previous is null)
        {
            return (Array.Empty<StationVisitChange>(), 0);
        }

        long elapsed = Math.Max(0L, timeSeconds - Math.Max(0L, previous.TimeSeconds));
        var changes = new List<StationVisitChange>(4);
        if (previous.RunIndex != runIndex)
        {
            changes.Add(new StationVisitChange(
                "shift",
                $"Смена №{(runIndex + 1).ToString(CultureInfo.InvariantCulture)}: дежурство сменилось, доска обновлена."));
        }

        if (previous.Mood != mood)
        {
            changes.Add(new StationVisitChange(
                "mood",
                $"Настроение станции: «{LivingStationLabels.MoodLabel(previous.Mood)}» → «{LivingStationLabels.MoodLabel(mood)}»."));
        }

        if (previous.Traffic != traffic)
        {
            changes.Add(new StationVisitChange(
                "traffic",
                $"Трафик в доке: «{LivingStationLabels.TrafficLabel(previous.Traffic)}» → «{LivingStationLabels.TrafficLabel(traffic)}»."));
        }

        for (int i = 0; i < news.Count && changes.Count < 4; i++)
        {
            bool known = false;
            for (int j = 0; j < previous.NewsCodes.Count; j++)
            {
                if (string.Equals(previous.NewsCodes[j], news[i].Code, StringComparison.Ordinal))
                {
                    known = true;
                    break;
                }
            }

            if (!known)
            {
                changes.Add(new StationVisitChange("news", "На табло: " + news[i].Text));
            }
        }

        if (changes.Count == 0)
        {
            changes.Add(new StationVisitChange("same", "Всё по-прежнему. Даже Архитектор всё ещё в отпуске."));
        }

        while (changes.Count > 3)
        {
            changes.RemoveAt(changes.Count - 1);
        }

        return (changes, elapsed);
    }
}

/// <summary>
/// Сессионный журнал визитов на станции (ключ — сид/галактика/система/название станции).
/// </summary>
/// <remarks>
/// Не влияет на детерминизм генератора: хранит только прошлый <see cref="LivingStationVisitRecord"/>
/// и используется UI/сессией, чтобы показать «Пока вас не было» при повторном визите.
/// В сейв не входит (Phase 1); при перезапуске игры журнал пуст.
/// </remarks>
public sealed class LivingStationVisitLedger
{
    private readonly Dictionary<string, LivingStationVisitRecord> _records = new(StringComparer.Ordinal);

    /// <summary>Сколько станций сейчас в журнале.</summary>
    public int Count => _records.Count;

    /// <summary>Возвращает прошлую запись визита для станции или <see langword="null"/>.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="stationName">Название станции (нормализуется).</param>
    public LivingStationVisitRecord? GetPrevious(ulong worldSeed, int galaxyIndex, int systemIndex, string? stationName)
    {
        string key = BuildKey(worldSeed, galaxyIndex, systemIndex, stationName);
        return _records.TryGetValue(key, out LivingStationVisitRecord? record) ? record : null;
    }

    /// <summary>Запоминает итог текущего визита для станции.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="stationName">Название станции (нормализуется).</param>
    /// <param name="record">Запись визита (<see cref="LivingStationSnapshot.ToVisitRecord"/>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="record"/> равен <see langword="null"/>.</exception>
    public void Record(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        string? stationName,
        LivingStationVisitRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        _records[BuildKey(worldSeed, galaxyIndex, systemIndex, stationName)] = record;
    }

    /// <summary>Очищает журнал (новая игра/выход в меню).</summary>
    public void Clear() => _records.Clear();

    /// <summary>Строит стабильный ключ станции (инвариантная культура).</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="stationName">Название станции.</param>
    public static string BuildKey(ulong worldSeed, int galaxyIndex, int systemIndex, string? stationName)
    {
        string trimmed = (stationName ?? string.Empty).Trim();
        string normalized = trimmed.Length == 0 ? "ТИХАЯ ПРИСТАНЬ" : trimmed.ToUpperInvariant();
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{worldSeed:X16}|{galaxyIndex}|{systemIndex}|{normalized}");
    }
}
