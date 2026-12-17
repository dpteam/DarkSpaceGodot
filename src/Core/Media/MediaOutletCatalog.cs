using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Media;

/// <summary>
/// Каталог архетипов инопланетных СМИ: 16 изданий — от галактического агентства до
/// информационного брокера и сатирического обозрения.
/// </summary>
/// <remarks>
/// <para>
/// Каталог содержит только данные: названия, девизы, стиль, политику проверки и диапазоны
/// характера. Никаких внешних ассетов, случайных значений и обращений к движку.
/// </para>
/// <para>
/// Порядок списка стабилен: он влияет на взвешенный выбор архетипа при генерации набора
/// изданий. Новые архетипы добавляются в конец с увеличением
/// <see cref="MediaSeeds.ContentVersion"/>.
/// </para>
/// </remarks>
public static class MediaOutletCatalog
{
    private static readonly string[] CommonPatterns =
    {
        "«{0}»",
        "{0}",
        "Канал «{0}»",
        "{0}-инфо",
        "Вестник «{0}»",
        "{0} сегодня",
    };

    private static readonly IReadOnlyDictionary<MediaOutletKind, string[]> MottoPools = BuildMottoPools();
    private static readonly IReadOnlyList<MediaOutletDefinition> Definitions = BuildDefinitions();
    private static readonly IReadOnlyDictionary<MediaOutletKind, MediaOutletDefinition> ByKindValue = BuildIndex();

    /// <summary>Все архетипы изданий в стабильном порядке.</summary>
    public static IReadOnlyList<MediaOutletDefinition> All => Definitions;

    /// <summary>Число архетипов.</summary>
    public static int Count => Definitions.Count;

    /// <summary>Индекс архетипов по значению перечисления.</summary>
    public static IReadOnlyDictionary<MediaOutletKind, MediaOutletDefinition> ByKind => ByKindValue;

    /// <summary>Находит описание архетипа.</summary>
    /// <param name="kind">Архетип.</param>
    /// <returns>Описание или <see langword="null"/>, если архетип неизвестен.</returns>
    public static MediaOutletDefinition? Find(MediaOutletKind kind)
        => ByKindValue.TryGetValue(kind, out MediaOutletDefinition? definition) ? definition : null;

    /// <summary>Проверяет, что все значения перечисления описаны в каталоге.</summary>
    /// <exception cref="InvalidOperationException">Если каталог неполон или содержит дубликаты.</exception>
    public static void ValidateCatalog()
    {
        MediaOutletKind[] values = (MediaOutletKind[])Enum.GetValues(typeof(MediaOutletKind));
        if (values.Length != Definitions.Count)
        {
            throw new InvalidOperationException("Каталог изданий не покрывает все архетипы.");
        }

        foreach (MediaOutletKind kind in values)
        {
            if (!ByKindValue.ContainsKey(kind))
            {
                throw new InvalidOperationException($"В каталоге изданий нет архетипа {kind}.");
            }
        }
    }

    private static IReadOnlyList<MediaOutletDefinition> BuildDefinitions()
    {
        return new[]
        {
            Create(
                MediaOutletKind.NewsAgency,
                "Галактическое новостное агентство",
                "Скорость, официальные источники и проверенные сводки для всей галактики.",
                MediaBias.Objective,
                MediaTone.Neutral,
                MediaAudience.Galactic,
                MediaReach.Galactic,
                MediaVerificationPolicy.VerifyFirst,
                "◉",
                new[] { "Меридиан", "Орбита", "Контур", "Панорама", "Эфир", "Сводка" },
                new[] { "Меридиан", "Орбита", "Контур", "Панорама", "Эфир", "Сводка" },
                65, 95, 55, 85, 5, 30, 1_800, 14_400, 250, 450, 20),
            Create(
                MediaOutletKind.Tabloid,
                "Таблоид",
                "Крупные заголовки, громкие слухи и уверенность, что правда — это скучно.",
                MediaBias.Sensational,
                MediaTone.Sensational,
                MediaAudience.Regional,
                MediaReach.Regional,
                MediaVerificationPolicy.Sensationalize,
                "▣",
                new[] { "Тихий вопль", "Красный карлик", "Скандал", "Шёпот", "Горячий шлюз", "Паника" },
                new[] { "Тихий вопль", "Красный карлик", "Скандал", "Шёпот", "Горячий шлюз", "Паника" },
                20, 60, 10, 45, 65, 95, 600, 7_200, 80, 250, 50),
            Create(
                MediaOutletKind.StateBroadcaster,
                "Государственное вещание",
                "Официальная линия власти, осторожные формулировки и уверенный голос диктора.",
                MediaBias.Propaganda,
                MediaTone.Official,
                MediaAudience.Faction,
                MediaReach.Galactic,
                MediaVerificationPolicy.FollowLine,
                "▲",
                new[] { "Имперский вестник", "Голос Зари", "Официальный канал", "Держава", "Указ", "Порядок" },
                new[] { "Имперский вестник", "Голос Зари", "Официальный канал", "Держава", "Указ", "Порядок" },
                55, 90, 40, 75, 0, 20, 3_600, 21_600, 350, 600, 120),
            Create(
                MediaOutletKind.PirateRadio,
                "Пиратское радио",
                "Прямой эфир без лицензии, резкие комментарии и минимум проверки.",
                MediaBias.Opposition,
                MediaTone.Pirate,
                MediaAudience.Underground,
                MediaReach.Regional,
                MediaVerificationPolicy.PublishRumors,
                "≈",
                new[] { "Свободная волна", "Чёрный эфир", "Бунт", "Пиратская частота", "Неповиновение", "Открытый канал" },
                new[] { "Свободная волна", "Чёрный эфир", "Бунт", "Пиратская частота", "Неповиновение", "Открытый канал" },
                25, 65, 15, 50, 55, 90, 300, 3_600, 50, 200, 80),
            Create(
                MediaOutletKind.ScienceJournal,
                "Научный журнал",
                "Приборы, ссылки, оговорки и недоверие к красивым заголовкам.",
                MediaBias.Objective,
                MediaTone.Academic,
                MediaAudience.Scientific,
                MediaReach.Galactic,
                MediaVerificationPolicy.PeerReview,
                "✶",
                new[] { "Анналы пустоты", "Журнал точных чудес", "Обсерватория", "Гравитон", "Теорема", "Спектр" },
                new[] { "Анналы пустоты", "Журнал точных чудес", "Обсерватория", "Гравитон", "Теорема", "Спектр" },
                70, 95, 65, 95, 0, 15, 21_600, 259_200, 300, 550, 80),
            Create(
                MediaOutletKind.SocialNetwork,
                "Социальная сеть",
                "Короткие посты, перепосты и слухи, которые обгоняют проверку.",
                MediaBias.Sensational,
                MediaTone.Gossip,
                MediaAudience.Local,
                MediaReach.Regional,
                MediaVerificationPolicy.PublishRumors,
                "▤",
                new[] { "Улей", "Сеть", "Пульс", "Круг", "Тред", "Сигнал" },
                new[] { "Улей", "Сеть", "Пульс", "Круг", "Тред", "Сигнал" },
                10, 55, 5, 40, 50, 90, 60, 1_800, 0, 150, 20),
            Create(
                MediaOutletKind.ReligiousChannel,
                "Религиозный канал",
                "Проповеди, знамения и толкование космоса через веру.",
                MediaBias.Propaganda,
                MediaTone.Religious,
                MediaAudience.Religious,
                MediaReach.Regional,
                MediaVerificationPolicy.FollowLine,
                "✚",
                new[] { "Свет Архитектора", "Канон", "Проповедь", "Завет", "Храм-ТВ", "Литургия" },
                new[] { "Свет Архитектора", "Канон", "Проповедь", "Завет", "Храм-ТВ", "Литургия" },
                50, 90, 45, 85, 20, 55, 86_400, 604_800, 200, 450, 100),
            Create(
                MediaOutletKind.CorporateWire,
                "Корпоративный телеграф",
                "Пресс-релизы, рынки и осторожные новости, одобренные юристами.",
                MediaBias.Propaganda,
                MediaTone.Corporate,
                MediaAudience.Trade,
                MediaReach.Galactic,
                MediaVerificationPolicy.FollowLine,
                "⌁",
                new[] { "Синдикат-инфо", "Курс", "Актив", "Контракт", "Биржа", "Прибыль" },
                new[] { "Синдикат-инфо", "Курс", "Актив", "Контракт", "Биржа", "Прибыль" },
                55, 85, 45, 75, 0, 25, 7_200, 43_200, 250, 500, 60),
            Create(
                MediaOutletKind.LocalBulletin,
                "Местный бюллетень",
                "Новости станции, купола и соседнего шлюза — без лишней галактической паники.",
                MediaBias.Objective,
                MediaTone.Neutral,
                MediaAudience.Local,
                MediaReach.Local,
                MediaVerificationPolicy.VerifyFirst,
                "▦",
                new[] { "Вестник станции", "Соседский листок", "Доковый бюллетень", "Городской вестник", "Окраина", "Купол" },
                new[] { "Вестник станции", "Соседский листок", "Доковый бюллетень", "Городской вестник", "Окраина", "Купол" },
                40, 75, 45, 80, 10, 35, 3_600, 28_800, 100, 300, 40),
            Create(
                MediaOutletKind.OppositionLeaflet,
                "Оппозиционный листок",
                "Подпольные новости, критика власти и привычка не верить официальным сводкам.",
                MediaBias.Opposition,
                MediaTone.Pirate,
                MediaAudience.Underground,
                MediaReach.Regional,
                MediaVerificationPolicy.DenyOpposition,
                "✕",
                new[] { "Подпольный листок", "Тень", "Сопротивление", "Правда окраин", "Листовка", "Голос улиц" },
                new[] { "Подпольный листок", "Тень", "Сопротивление", "Правда окраин", "Листовка", "Голос улиц" },
                20, 60, 20, 55, 35, 70, 7_200, 86_400, 150, 400, 120),
            Create(
                MediaOutletKind.SatiricalReview,
                "Сатирическое обозрение",
                "Пародии, шутки и злая ирония по поводу любых новостей, включая конец света.",
                MediaBias.Sensational,
                MediaTone.Satirical,
                MediaAudience.Regional,
                MediaReach.Regional,
                MediaVerificationPolicy.Sensationalize,
                "☉",
                new[] { "Паника", "Абсурд", "Кривой телескоп", "Сарказм", "Космос сегодня", "Шут и звёзды" },
                new[] { "Паника", "Абсурд", "Кривой телескоп", "Сарказм", "Космос сегодня", "Шут и звёзды" },
                30, 70, 25, 60, 50, 85, 43_200, 604_800, 100, 300, 90),
            Create(
                MediaOutletKind.TradeBulletin,
                "Торговый бюллетень",
                "Фрахт, тарифы, караваны и сухие цифры, которые важнее любых знамений.",
                MediaBias.Objective,
                MediaTone.Corporate,
                MediaAudience.Trade,
                MediaReach.Galactic,
                MediaVerificationPolicy.VerifyFirst,
                "⇄",
                new[] { "Курс и курс", "Караван", "Тариф", "Фрахт", "Рынок", "Сделка" },
                new[] { "Курс и курс", "Караван", "Тариф", "Фрахт", "Рынок", "Сделка" },
                55, 85, 55, 85, 5, 25, 3_600, 21_600, 200, 400, 60),
            Create(
                MediaOutletKind.MilitaryCommunique,
                "Военная сводка",
                "Фронт, кордоны и приказы — коротко, сухо и без лишних вопросов.",
                MediaBias.Propaganda,
                MediaTone.Military,
                MediaAudience.Military,
                MediaReach.Galactic,
                MediaVerificationPolicy.FollowLine,
                "▲",
                new[] { "Фронт", "Сводка флота", "Приказ", "Кордон", "Дозор", "Удар" },
                new[] { "Фронт", "Сводка флота", "Приказ", "Кордон", "Дозор", "Удар" },
                60, 90, 50, 80, 5, 25, 10_800, 86_400, 250, 500, 140),
            Create(
                MediaOutletKind.GossipColumn,
                "Светская хроника",
                "Элиты, скандалы и слухи о правителях, которые официально не существуют.",
                MediaBias.Sensational,
                MediaTone.Gossip,
                MediaAudience.Regional,
                MediaReach.Regional,
                MediaVerificationPolicy.PublishRumors,
                "❖",
                new[] { "Светская орбита", "Сплетни", "Кто с кем", "Скандал-инфо", "Кулуары", "Слухи" },
                new[] { "Светская орбита", "Сплетни", "Кто с кем", "Скандал-инфо", "Кулуары", "Слухи" },
                15, 55, 10, 45, 65, 95, 7_200, 86_400, 50, 250, 50),
            Create(
                MediaOutletKind.FrontierChronicle,
                "Хроника фронтира",
                "Дальние миры, пионеры и маршруты, где карта заканчивается вместе с гарантией.",
                MediaBias.Objective,
                MediaTone.Neutral,
                MediaAudience.Regional,
                MediaReach.Regional,
                MediaVerificationPolicy.VerifyFirst,
                "➤",
                new[] { "Хроники Окраины", "Дальний рубеж", "Фронтир", "За краем", "Пионер", "Дорога" },
                new[] { "Хроники Окраины", "Дальний рубеж", "Фронтир", "За краем", "Пионер", "Дорога" },
                40, 75, 40, 75, 20, 50, 14_400, 172_800, 150, 350, 70),
            Create(
                MediaOutletKind.DataBroker,
                "Информационный брокер",
                "Телеметрия, архивы и сухие цифры без мнений и красивых метафор.",
                MediaBias.Objective,
                MediaTone.Academic,
                MediaAudience.Scientific,
                MediaReach.Galactic,
                MediaVerificationPolicy.PeerReview,
                "▥",
                new[] { "Сводка 24/7", "Телеметрия", "Архив", "Поток", "Данные", "Индекс" },
                new[] { "Сводка 24/7", "Телеметрия", "Архив", "Поток", "Данные", "Индекс" },
                65, 95, 70, 95, 0, 10, 300, 7_200, 100, 350, 30),
        };
    }

    private static MediaOutletDefinition Create(
        MediaOutletKind kind,
        string title,
        string description,
        MediaBias bias,
        MediaTone tone,
        MediaAudience audience,
        MediaReach reach,
        MediaVerificationPolicy policy,
        string logoPrefix,
        string[] words,
        string[] mottos,
        int minReputation,
        int maxReputation,
        int minTrust,
        int maxTrust,
        int minSensationalism,
        int maxSensationalism,
        long minInterval,
        long maxInterval,
        int minImportance,
        int maxImportance,
        int silencePermille)
        => new(
            kind,
            title,
            description,
            bias,
            tone,
            audience,
            reach,
            policy,
            logoPrefix,
            words,
            CommonPatterns,
            MottoPools.TryGetValue(kind, out string[]? mottoPool) ? mottoPool : mottos,
            minReputation,
            maxReputation,
            minTrust,
            maxTrust,
            minSensationalism,
            maxSensationalism,
            minInterval,
            maxInterval,
            minImportance,
            maxImportance,
            silencePermille);

    private static IReadOnlyDictionary<MediaOutletKind, string[]> BuildMottoPools()
    {
        return new Dictionary<MediaOutletKind, string[]>
        {
            [MediaOutletKind.NewsAgency] = new[] { "Факты — по расписанию", "Скорость без паники", "Проверено — значит известно" },
            [MediaOutletKind.Tabloid] = new[] { "Мы не врём, мы украшаем", "Правда — это скучно", "Громче фактов" },
            [MediaOutletKind.StateBroadcaster] = new[] { "Официально — значит верно", "Порядок в эфире", "Слушайте, что разрешено" },
            [MediaOutletKind.PirateRadio] = new[] { "Никаких хозяев в эфире", "Волна не спрашивает разрешения", "Правда на короткой волне" },
            [MediaOutletKind.ScienceJournal] = new[] { "Сначала данные, потом выводы", "Проверяем даже очевидное", "Погрешность честнее сенсации" },
            [MediaOutletKind.SocialNetwork] = new[] { "Перепост — это тоже мнение", "Коротко, громко, без проверки", "Весь улей в одном потоке" },
            [MediaOutletKind.ReligiousChannel] = new[] { "Так было предсказано", "Свет идёт изнутри", "Слушайте тишину" },
            [MediaOutletKind.CorporateWire] = new[] { "Рынок знает", "Сначала прибыль, потом новости", "Контракт важнее заголовка" },
            [MediaOutletKind.LocalBulletin] = new[] { "Всё, что за шлюзом", "Соседи расскажут", "Новости без галактической паники" },
            [MediaOutletKind.OppositionLeaflet] = new[] { "Власти не всё расскажут", "Правда окраин", "Читайте между строк" },
            [MediaOutletKind.SatiricalReview] = new[] { "Смешно, пока не проверили", "Абсурд — наша специализация", "Космос смеётся последним" },
            [MediaOutletKind.TradeBulletin] = new[] { "Курс важнее знамений", "Фрахт не ждёт", "Цифры сходятся" },
            [MediaOutletKind.MilitaryCommunique] = new[] { "Приказ выполняется", "Коротко и по существу", "Фронт не терпит слухов" },
            [MediaOutletKind.GossipColumn] = new[] { "Все слухи подтверждаются", "Кулуары знают", "Светская орбита не спит" },
            [MediaOutletKind.FrontierChronicle] = new[] { "За краем карты", "Дорога сама расскажет", "Пионеры не ждут сводок" },
            [MediaOutletKind.DataBroker] = new[] { "Только телеметрия", "Без мнений", "Архив не врёт" },
        };
    }

    private static IReadOnlyDictionary<MediaOutletKind, MediaOutletDefinition> BuildIndex()
    {
        var index = new Dictionary<MediaOutletKind, MediaOutletDefinition>(Definitions.Count);
        foreach (MediaOutletDefinition definition in Definitions)
        {
            index.Add(definition.Kind, definition);
        }

        return index;
    }
}