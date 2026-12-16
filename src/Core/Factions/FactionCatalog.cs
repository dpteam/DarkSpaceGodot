using System;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.Factions;

/// <summary>
/// Детерминированный каталог фракций, их ниш, рангов, кампаний, межфракционных отношений
/// и шаблонов политических событий Phase 0.
/// </summary>
/// <remarks>
/// Каталог — чистые данные о лоре Dark Space; никаких внешних ассетов, случайных значений
/// и обращений к движку. Идентификаторы фракций и типов событий — стабильные enum-значения,
/// пригодные для JSON-сохранения и будущих сетевых сообщений.
/// </remarks>
public static class FactionCatalog
{
    /// <summary>Минимальная репутация актора у фракции.</summary>
    public const int MinReputation = -1000;

    /// <summary>Максимальная репутация актора у фракции.</summary>
    public const int MaxReputation = 1000;

    /// <summary>Минимальное значение межфракционных отношений.</summary>
    public const int MinRelation = -1000;

    /// <summary>Максимальное значение межфракционных отношений.</summary>
    public const int MaxRelation = 1000;

    /// <summary>Порог союза для межфракционных отношений (включительно).</summary>
    public const int AllianceThreshold = 300;

    /// <summary>Порог вражды для межфракционных отношений (включительно).</summary>
    public const int HostilityThreshold = -300;

    /// <summary>Количество ступеней репутации.</summary>
    public const int RankCount = 6;

    /// <summary>Количество фракций в каталоге.</summary>
    public const int FactionCount = 6;

    private static readonly int[] GoldRushCommoditiesValue = { 12, 13, 14, 15 };
    private static readonly FactionDefinition[] FactionsValue = BuildFactions();
    private static readonly FactionEventDefinition[] EventsValue = BuildEvents();
    private static readonly int[] RelationBaselineValue = BuildRelationBaseline();

    /// <summary>Идентификаторы товаров, участвующих в «золотой лихорадке» (минералы, золото, платина, самоцветы).</summary>
    public static IReadOnlyList<int> GoldRushCommodityIds { get; }
        = new ReadOnlyCollection<int>(GoldRushCommoditiesValue);

    /// <summary>Список фракций в порядке enum (только чтение).</summary>
    public static IReadOnlyList<FactionDefinition> All
        => new ReadOnlyCollection<FactionDefinition>(FactionsValue);

    /// <summary>Список шаблонов политических событий в порядке enum (только чтение).</summary>
    public static IReadOnlyList<FactionEventDefinition> EventDefinitions
        => new ReadOnlyCollection<FactionEventDefinition>(EventsValue);

    /// <summary>Число фракций в каталоге.</summary>
    public static int Count => FactionsValue.Length;

    /// <summary>Проверяет, что значение является известной фракцией.</summary>
    /// <param name="faction">Проверяемое значение.</param>
    public static bool IsKnownFaction(FactionId faction)
    {
        int index = (int)faction;
        return index >= 0 && index < FactionsValue.Length;
    }

    /// <summary>Проверяет, что значение является известным типом события.</summary>
    /// <param name="type">Проверяемое значение.</param>
    public static bool IsKnownEventType(FactionEventType type)
    {
        int index = (int)type;
        return index >= 0 && index < EventsValue.Length;
    }

    /// <summary>Возвращает порядковый индекс фракции (0..5).</summary>
    /// <param name="faction">Фракция.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если фракция неизвестна.</exception>
    public static int Index(FactionId faction)
    {
        int index = (int)faction;
        if (index < 0 || index >= FactionsValue.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(faction), faction, "Неизвестная фракция.");
        }

        return index;
    }

    /// <summary>Возвращает описание фракции по идентификатору.</summary>
    /// <param name="faction">Фракция.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если фракция неизвестна.</exception>
    public static FactionDefinition GetById(FactionId faction) => FactionsValue[Index(faction)];

    /// <summary>Находит описание фракции или возвращает <see langword="null"/> для неизвестного значения.</summary>
    /// <param name="faction">Фракция.</param>
    public static FactionDefinition? FindById(FactionId faction)
    {
        int index = (int)faction;
        return index >= 0 && index < FactionsValue.Length ? FactionsValue[index] : null;
    }

    /// <summary>Возвращает шаблон события по типу.</summary>
    /// <param name="type">Тип события.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если тип события неизвестен.</exception>
    public static FactionEventDefinition GetEventDefinition(FactionEventType type)
    {
        int index = (int)type;
        if (index < 0 || index >= EventsValue.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(type), type, "Неизвестный тип политического события.");
        }

        return EventsValue[index];
    }

    /// <summary>Находит шаблон события или возвращает <see langword="null"/> для неизвестного типа.</summary>
    /// <param name="type">Тип события.</param>
    public static FactionEventDefinition? FindEventDefinition(FactionEventType type)
    {
        int index = (int)type;
        return index >= 0 && index < EventsValue.Length ? EventsValue[index] : null;
    }

    /// <summary>Возвращает базовое (стартовое) отношение между двумя фракциями.</summary>
    /// <param name="first">Первая фракция.</param>
    /// <param name="second">Вторая фракция.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если фракция неизвестна.</exception>
    public static int GetRelationBaseline(FactionId first, FactionId second)
    {
        int a = Index(first);
        int b = Index(second);
        return RelationBaselineValue[(a * FactionCount) + b];
    }

    /// <summary>Возвращает базовую матрицу отношений (6×6, построчно, только чтение).</summary>
    public static int[] GetRelationBaselineArray() => (int[])RelationBaselineValue.Clone();

    /// <summary>Определяет политическую стойку по значению отношений.</summary>
    /// <param name="relation">Отношение −1000…+1000.</param>
    public static FactionRelationStance GetStance(int relation)
    {
        if (relation >= AllianceThreshold)
        {
            return FactionRelationStance.Allied;
        }

        if (relation <= HostilityThreshold)
        {
            return FactionRelationStance.Hostile;
        }

        return FactionRelationStance.Neutral;
    }

    /// <summary>Определяет ступень репутации по значению (с клампом диапазона).</summary>
    /// <param name="reputation">Репутация (любое целое, клампится в −1000…+1000).</param>
    public static ReputationTier GetTier(int reputation)
    {
        int value = Math.Clamp(reputation, MinReputation, MaxReputation);
        return value switch
        {
            <= -600 => ReputationTier.Hated,
            <= -200 => ReputationTier.Hostile,
            < 0 => ReputationTier.Unfriendly,
            < 200 => ReputationTier.Neutral,
            < 600 => ReputationTier.Friendly,
            _ => ReputationTier.Honored,
        };
    }

    /// <summary>Возвращает минимальную репутацию ступени (включительно).</summary>
    /// <param name="tier">Ступень репутации.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если ступень неизвестна.</exception>
    public static int GetTierMin(ReputationTier tier) => tier switch
    {
        ReputationTier.Hated => MinReputation,
        ReputationTier.Hostile => -599,
        ReputationTier.Unfriendly => -199,
        ReputationTier.Neutral => 0,
        ReputationTier.Friendly => 200,
        ReputationTier.Honored => 600,
        _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, "Неизвестная ступень репутации."),
    };

    /// <summary>Возвращает максимальную репутацию ступени (включительно).</summary>
    /// <param name="tier">Ступень репутации.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если ступень неизвестна.</exception>
    public static int GetTierMax(ReputationTier tier) => tier switch
    {
        ReputationTier.Hated => -600,
        ReputationTier.Hostile => -200,
        ReputationTier.Unfriendly => -1,
        ReputationTier.Neutral => 199,
        ReputationTier.Friendly => 599,
        ReputationTier.Honored => MaxReputation,
        _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, "Неизвестная ступень репутации."),
    };

    /// <summary>Возвращает ранг и титул фракции для заданной репутации.</summary>
    /// <param name="faction">Фракция.</param>
    /// <param name="reputation">Репутация (клампится в −1000…+1000).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если фракция неизвестна.</exception>
    public static FactionRankInfo GetRank(FactionId faction, int reputation)
    {
        FactionDefinition definition = GetById(faction);
        int clamped = Math.Clamp(reputation, MinReputation, MaxReputation);
        ReputationTier tier = GetTier(clamped);
        int order = (int)tier;
        return new FactionRankInfo(
            faction,
            tier,
            definition.RankTitles[order],
            GetTierMin(tier),
            GetTierMax(tier),
            order);
    }

    private static FactionDefinition[] BuildFactions()
    {
        return new[]
        {
            new FactionDefinition(
                FactionId.OrderOfKeepers,
                "Орден Хранителей",
                "Хранить Технические Мануалы и не давать никому их читать: знание — грех на максималках.",
                "#D9D2C0",
                "#7A1F1F",
                FactionBehaviorFlags.Patrol | FactionBehaviorFlags.Missions,
                0,
                50,
                true,
                new[] { 16, 5, 1 },
                new[] { 7, 2 },
                new[] { "Настоятель Каллист", "Инквизитор Верес", "Матрона Ольга", "Библиотекарь Тихон" },
                new[]
                {
                    "Проклятый еретик",
                    "Нечестивец",
                    "Подозреваемый",
                    "Мирянин",
                    "Свеченосец",
                    "Хранитель Печати",
                },
                new[]
                {
                    Campaign(
                        "post",
                        FactionCampaignKind.Relief,
                        "Пост",
                        "Удержать пост и сократить расход продовольствия, укрепив спрос на реликвии и ксено-артефакты.",
                        900,
                        12,
                        0,
                        16),
                    Campaign(
                        "seal_manuals",
                        FactionCampaignKind.Defense,
                        "Изъятие ереси",
                        "Изъять читаемые Мануалы и закрыть доступ к компьютерам и ксено-артефактам.",
                        1200,
                        16,
                        7,
                        16),
                }),
            new FactionDefinition(
                FactionId.VoidSyndicate,
                "Синдикат Пустоты",
                "Прибыль священна. Политика — вопрос цены. Контрабанда — просто логистика с рисками.",
                "#3B2F6B",
                "#C0C0C0",
                FactionBehaviorFlags.Trade | FactionBehaviorFlags.Missions,
                -100,
                100,
                false,
                new[] { 5, 13, 14, 15 },
                Array.Empty<int>(),
                new[] { "Арбитр Сольвейг", "Казначей Морроу", "Вектор-7", "Мадам Искра" },
                new[]
                {
                    "Крупный должник",
                    "Нежелательный компаньон",
                    "Клиент на испытательном",
                    "Контрагент",
                    "Доверенный посредник",
                    "Партнёр с правом на скидку",
                },
                new[]
                {
                    Campaign(
                        "amnesty",
                        FactionCampaignKind.Politics,
                        "Амнистия",
                        "Легализовать часть чёрного рынка и снять пошлины на оружие и ксено-артефакты.",
                        900,
                        10,
                        10,
                        16),
                    Campaign(
                        "auction",
                        FactionCampaignKind.Trade,
                        "Большой аукцион",
                        "Собрать редкие товары и провести закрытый аукцион для избранных клиентов.",
                        1200,
                        14,
                        5,
                        13,
                        14,
                        15),
                }),
            new FactionDefinition(
                FactionId.EmpireOfDawn,
                "Империя Зари",
                "Порядок, дисциплина и экспансия во имя света цивилизации.",
                "#C9A227",
                "#1F3A5F",
                FactionBehaviorFlags.Patrol | FactionBehaviorFlags.Missions,
                50,
                150,
                false,
                new[] { 10, 9, 8, 3 },
                new[] { 16 },
                new[] { "Префект Аврелий", "Командор Веста", "Сенатор Люций", "Маршал Тень" },
                new[]
                {
                    "Государственный преступник",
                    "Диссидент",
                    "Поднадзорный",
                    "Гражданин",
                    "Офицер запаса",
                    "Герой Зари",
                },
                new[]
                {
                    Campaign(
                        "mobilization",
                        FactionCampaignKind.Defense,
                        "Мобилизация",
                        "Поднять спрос на топливо и оружие, усилить патрули и собрать налоги.",
                        900,
                        12,
                        9,
                        10,
                        3),
                    Campaign(
                        "garrison_supply",
                        FactionCampaignKind.Industry,
                        "Снабжение гарнизона",
                        "Обеспечить гарнизон продовольствием, механизмами и оружием.",
                        1200,
                        10,
                        0,
                        8,
                        10),
                }),
            new FactionDefinition(
                FactionId.GreatArchitectCult,
                "Приход Великого Архитектора",
                "Великий Архитектор создал вселенную и ушёл в бессрочный отпуск. Мануалы священны, читать их необязательно.",
                "#D8C8A0",
                "#5E7C8C",
                FactionBehaviorFlags.Missions | FactionBehaviorFlags.Pilgrimage,
                0,
                30,
                true,
                new[] { 0, 4, 1 },
                new[] { 7, 16 },
                new[] { "Патриарх Северин", "Бухгалтер Ефрем", "Диакон Клара", "Святой Инженер Матфей" },
                new[]
                {
                    "Отлучённый",
                    "Еретик",
                    "Колеблющийся",
                    "Прихожанин",
                    "Чтец-послушник",
                    "Бухгалтер Душ",
                },
                new[]
                {
                    Campaign(
                        "parish_post",
                        FactionCampaignKind.Relief,
                        "Приходской пост",
                        "Провести пост, поддержав спрос на продовольствие и текстиль.",
                        900,
                        10,
                        0,
                        4,
                        1),
                    Campaign(
                        "pilgrimage",
                        FactionCampaignKind.Pilgrimage,
                        "Паломничество",
                        "Собрать паломников и обеспечить их продовольствием, напитками и реликвиями.",
                        1200,
                        12,
                        0,
                        4,
                        16),
                }),
            new FactionDefinition(
                FactionId.FreeTradersGuild,
                "Гильдия вольных торговцев",
                "Караван идёт туда, где честная цена. Договор дороже родной системы.",
                "#B87333",
                "#2E5E4E",
                FactionBehaviorFlags.Trade | FactionBehaviorFlags.Missions,
                120,
                20,
                false,
                new[] { 8, 3, 7, 12 },
                new[] { 10 },
                new[] { "Магистр Орлов", "Старшина Биржи Ланн", "Капитан Рейн", "Аудитор Сова" },
                new[]
                {
                    "Нарушитель устава",
                    "Сомнительный контрагент",
                    "Новичок без поручительства",
                    "Вольный торговец",
                    "Старший караванщик",
                    "Магистр Гильдии",
                },
                new[]
                {
                    Campaign(
                        "trade_fair",
                        FactionCampaignKind.Trade,
                        "Большая ярмарка",
                        "Провести ярмарку, насытив рынок дронами, компьютерами и механизмами.",
                        900,
                        10,
                        3,
                        7,
                        8),
                    Campaign(
                        "caravan_escort",
                        FactionCampaignKind.Relief,
                        "Охрана каравана",
                        "Провести караван с механизмами, минералами и продовольствием.",
                        1200,
                        12,
                        8,
                        12,
                        0),
                }),
            new FactionDefinition(
                FactionId.RustRaiders,
                "Ржавые",
                "Никакой власти, кроме той, что можешь защитить. Один корабль — один голос.",
                "#8B4513",
                "#4A4A4A",
                FactionBehaviorFlags.Piracy | FactionBehaviorFlags.Missions,
                -400,
                200,
                false,
                new[] { 10, 9, 14, 13 },
                new[] { 5 },
                new[] { "Атаман Кром", "Ржавая Мамаша", "Капитан Гвоздь", "Штурман Пепел" },
                new[]
                {
                    "Дичь",
                    "Крыса трюма",
                    "Новичок на посылках",
                    "Вольный рейдер",
                    "Гроза караванов",
                    "Хан Ржавых",
                },
                new[]
                {
                    Campaign(
                        "raid_season",
                        FactionCampaignKind.Raid,
                        "Сезон рейдов",
                        "Устроить серию пиратских налётов и «налогов» на караваны.",
                        900,
                        12,
                        3,
                        9,
                        10),
                    Campaign(
                        "toll_posts",
                        FactionCampaignKind.Politics,
                        "Таможенные посты",
                        "Узаконить пиратские посты и собирать дань с торговых путей.",
                        1200,
                        14,
                        10,
                        14),
                }),
        };
    }

    private static FactionCampaignDef Campaign(
        string id,
        FactionCampaignKind kind,
        string name,
        string goal,
        int durationSeconds,
        int rewardReputation,
        params int[] targetCommodities)
        => new(id, kind, name, goal, durationSeconds, rewardReputation, targetCommodities);

    private static int[] BuildRelationBaseline()
    {
        int n = FactionCount;
        int[] matrix = new int[n * n];
        void Set(int a, int b, int value)
        {
            matrix[(a * n) + b] = value;
            matrix[(b * n) + a] = value;
        }

        void SetRow(int a, params int[] values)
        {
            for (int b = 0; b < values.Length; b++)
            {
                if (a != b)
                {
                    Set(a, b, values[b]);
                }
            }
        }

        // Порядок: Order, Syndicate, Empire, Cult, Guild, Rust.
        SetRow(0, 0, -450, 250, 400, 0, -700);
        SetRow(1, -450, 0, -250, 0, 150, 100);
        SetRow(2, 250, -250, 0, -100, 200, -800);
        SetRow(3, 400, 0, -100, 0, 50, -300);
        SetRow(4, 0, 150, 200, 50, 0, -400);
        SetRow(5, -700, 100, -800, -300, -400, 0);
        return matrix;
    }

    private static FactionEventDefinition[] BuildEvents()
    {
        return new[]
        {
            new FactionEventDefinition(
                FactionEventType.Strike,
                30,
                240,
                30,
                2,
                "{0}: забастовка докеров",
                "{0}: докеры остановили погрузку. Профсоюз напоминает, что табель — тоже священный текст.",
                new[]
                {
                    Choice(
                        "support",
                        "Поддержать пикет",
                        "Пикетчики запомнили союзника, а очередь у шлюза выросла.",
                        8,
                        10,
                        -40,
                        90,
                        0,
                        80,
                        false,
                        false,
                        240),
                    Choice(
                        "cross",
                        "Перейти линию",
                        "Доки открылись через чёрный ход. Профсоюз этого не забудет.",
                        -6,
                        -10,
                        0,
                        60,
                        0,
                        40,
                        false,
                        false,
                        180),
                    Choice(
                        "mediate",
                        "Организовать переговоры",
                        "Стороны подписали протокол о намерениях. Доки заработали вполсилы.",
                        3,
                        15,
                        -60,
                        40,
                        0,
                        30,
                        false,
                        false,
                        120),
                }),
            new FactionEventDefinition(
                FactionEventType.Election,
                16,
                600,
                45,
                0,
                "Выборы лидера: {0}",
                "{0} выбирает нового руководителя. Каждый голос имеет цену, но прайс-лист пока не опубликован.",
                Array.Empty<FactionEventChoiceDef>()),
            new FactionEventDefinition(
                FactionEventType.Schism,
                8,
                1200,
                45,
                2,
                "Схизма в {0}",
                "{0}: «читающие Мануалы» против официальных бухгалтеров. Обе стороны уверяют, что спасают одну и ту же вечность.",
                new[]
                {
                    Choice(
                        "orthodox",
                        "Поддержать официальную линию",
                        "Официальная линия победила: еретические полки закрыты, склады — по описи.",
                        6,
                        -10,
                        0,
                        50,
                        80,
                        60,
                        false,
                        false,
                        480),
                    Choice(
                        "heretics",
                        "Поддержать читающих Мануалы",
                        "Читающие открыли еретические лавки: запретные товары снова в продаже.",
                        -5,
                        10,
                        0,
                        70,
                        120,
                        100,
                        false,
                        true,
                        480),
                    Choice(
                        "neutral",
                        "Остаться в стороне",
                        "Раскол тлеет сам по себе. Торговля идёт с оговорками.",
                        0,
                        0,
                        0,
                        30,
                        40,
                        30,
                        false,
                        false,
                        240),
                }),
            new FactionEventDefinition(
                FactionEventType.PirateRaid,
                24,
                300,
                25,
                0,
                "Пиратский налёт: {0}",
                "{0}: рейдеры перехватывают караваны и требуют дань. Торговцы просят защиты или хотя бы скидки за молчание.",
                new[]
                {
                    Choice(
                        "repel",
                        "Отбить налёт",
                        "Рейдеры отступили, но за охрану пришлось платить.",
                        6,
                        -20,
                        -120,
                        60,
                        0,
                        150,
                        false,
                        false,
                        180),
                    Choice(
                        "pay_tribute",
                        "Заплатить дань",
                        "Дань уплачена. Пираты вежливо вычеркнули караван из списка.",
                        -3,
                        10,
                        -90,
                        120,
                        0,
                        40,
                        false,
                        false,
                        240),
                    Choice(
                        "hire_escort",
                        "Нанять конвой",
                        "Конвой выставлен. Страховка подорожала вместе с охраной.",
                        2,
                        0,
                        -150,
                        40,
                        60,
                        100,
                        false,
                        false,
                        150),
                }),
            new FactionEventDefinition(
                FactionEventType.Blockade,
                14,
                480,
                35,
                0,
                "Блокада системы: {0}",
                "{0}: патрули перекрыли торговые коридоры. Грузы стоят, пошлины растут, а контрабандисты уже считают прибыль.",
                new[]
                {
                    Choice(
                        "obey",
                        "Соблюдать блокаду",
                        "Блокада действует: полки пустеют, таможня потирает руки.",
                        4,
                        10,
                        0,
                        100,
                        100,
                        100,
                        true,
                        false,
                        240),
                    Choice(
                        "smuggle",
                        "Прорваться с грузом",
                        "Груз прошёл мимо кордона. Патрули запомнили ваш борт.",
                        -10,
                        -20,
                        -150,
                        150,
                        150,
                        200,
                        false,
                        false,
                        300),
                    Choice(
                        "negotiate",
                        "Выступить посредником",
                        "Коридор приоткрыт для гуманитарных рейсов. Бумажная работа оплачена.",
                        3,
                        15,
                        -80,
                        80,
                        40,
                        80,
                        false,
                        false,
                        180),
                }),
            new FactionEventDefinition(
                FactionEventType.Tariff,
                20,
                360,
                30,
                0,
                "Новые пошлины: {0}",
                "{0} вводит пошлины на ввоз. Таможня уже печатает новые бланки, а очереди — новые нормативы.",
                new[]
                {
                    Choice(
                        "pay",
                        "Смириться и платить",
                        "Пошлина вписана в расходы. Бланки приняты в трёх экземплярах.",
                        3,
                        5,
                        0,
                        80,
                        150,
                        60,
                        false,
                        false,
                        300),
                    Choice(
                        "evade",
                        "Уклоняться от пошлин",
                        "Декларация составлена творчески. Таможня обещала разобраться.",
                        -7,
                        -10,
                        40,
                        60,
                        0,
                        120,
                        false,
                        false,
                        240),
                    Choice(
                        "lobby",
                        "Пролоббировать льготу",
                        "Льгота согласована. Подпись пока не высохла.",
                        5,
                        10,
                        -100,
                        40,
                        50,
                        80,
                        false,
                        false,
                        240),
                }),
            new FactionEventDefinition(
                FactionEventType.GoldRush,
                18,
                720,
                35,
                2,
                "Золотая лихорадка: {0}",
                "{0}: в системе нашли жилу. Старатели, скупщики и патрули стекаются к прииску, а цены на металлы уже пошли вверх.",
                new[]
                {
                    Choice(
                        "prospect",
                        "Скупать металлы",
                        "Металлы скупают на корню. Прииск гудит, как улей.",
                        2,
                        0,
                        -100,
                        180,
                        40,
                        120,
                        false,
                        false,
                        360),
                    Choice(
                        "sell_tools",
                        "Продавать инструменты старателям",
                        "Инструменты ушли по тройной цене. Старатели обещали вернуться.",
                        5,
                        5,
                        60,
                        90,
                        0,
                        80,
                        false,
                        false,
                        300),
                    Choice(
                        "ignore",
                        "Не вмешиваться",
                        "Лихорадка прошла стороной, оставив после себя только слухи и цены.",
                        0,
                        0,
                        0,
                        50,
                        0,
                        30,
                        false,
                        false,
                        180),
                }),
        };
    }

    private static FactionEventChoiceDef Choice(
        string id,
        string text,
        string summary,
        int reputationDelta,
        int relationDelta,
        int creditHint,
        int priceBiasPermille,
        int tariffPermille,
        int missionRewardBiasPermille,
        bool blocksTrade,
        bool unlocksForbidden,
        int effectDurationSeconds)
        => new(
            id,
            text,
            summary,
            reputationDelta,
            relationDelta,
            creditHint,
            priceBiasPermille,
            tariffPermille,
            missionRewardBiasPermille,
            blocksTrade,
            unlocksForbidden,
            effectDurationSeconds,
            -1,
            -1);

    internal static int[] GoldRushCommoditiesRaw => GoldRushCommoditiesValue;
}
