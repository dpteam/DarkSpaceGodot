using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Npc;

/// <summary>Определение архетипа NPC: роль, смещение черт, поселения и реплики.</summary>
public sealed class NpcArchetypeDefinition
{
    private readonly int[] _traitBias;
    private readonly SettlementKind[] _preferredSettlements;
    private readonly string[] _lines;

    /// <summary>Архетип.</summary>
    public NpcArchetype Archetype { get; }

    /// <summary>Название роли для UI.</summary>
    public string Title { get; }

    /// <summary>Краткое описание роли.</summary>
    public string Description { get; }

    /// <summary>Смещение черт характера (10 значений −30…+40) в порядке <see cref="NpcTrait"/>.</summary>
    public IReadOnlyList<int> TraitBias { get; }

    /// <summary>Предпочитаемые типы поселений.</summary>
    public IReadOnlyList<SettlementKind> PreferredSettlements { get; }

    /// <summary>Базовое настроение архетипа.</summary>
    public NpcMood DefaultMood { get; }

    /// <summary>4 реплики-заготовки архетипа (плейсхолдеры <c>{player}</c>, <c>{faction}</c>, <c>{settlement}</c>).</summary>
    public IReadOnlyList<string> Lines { get; }

    internal NpcArchetypeDefinition(
        NpcArchetype archetype,
        string title,
        string description,
        int[] traitBias,
        SettlementKind[] preferredSettlements,
        NpcMood defaultMood,
        string[] lines)
    {
        Archetype = archetype;
        Title = title;
        Description = description;
        _traitBias = (int[])traitBias.Clone();
        _preferredSettlements = (SettlementKind[])preferredSettlements.Clone();
        _lines = (string[])lines.Clone();
        TraitBias = new ReadOnlyCollection<int>(_traitBias);
        PreferredSettlements = new ReadOnlyCollection<SettlementKind>(_preferredSettlements);
        DefaultMood = defaultMood;
        Lines = new ReadOnlyCollection<string>(_lines);
    }
}

/// <summary>Определение идеологии NPC: кредо, фракционная близость и политические оси.</summary>
public sealed class NpcIdeologyDefinition
{
    private readonly int[] _factionStances;

    /// <summary>Идеология.</summary>
    public NpcIdeology Ideology { get; }

    /// <summary>Название идеологии.</summary>
    public string Name { get; }

    /// <summary>Кредо в одну строку.</summary>
    public string Creed { get; }

    /// <summary>Близкая фракция (если есть).</summary>
    public FactionId? Affinity { get; }

    /// <summary>Позиция по отношению к 6 фракциям (−1000…+1000), индекс = <see cref="FactionId"/>.</summary>
    public IReadOnlyList<int> FactionStances { get; }

    /// <summary>Смещение оси «власть ↔ свобода» (−100…+100).</summary>
    public int AuthorityBias { get; }

    /// <summary>Смещение оси «традиция ↔ прогресс» (−100…+100).</summary>
    public int TraditionBias { get; }

    /// <summary>Смещение оси «вера ↔ разум» (−100…+100).</summary>
    public int PietyBias { get; }

    /// <summary>Смещение оси «изоляция ↔ экспансия» (−100…+100).</summary>
    public int ExpansionBias { get; }

    internal NpcIdeologyDefinition(
        NpcIdeology ideology,
        string name,
        string creed,
        FactionId? affinity,
        int[] factionStances,
        int authorityBias,
        int traditionBias,
        int pietyBias,
        int expansionBias)
    {
        Ideology = ideology;
        Name = name;
        Creed = creed;
        Affinity = affinity;
        _factionStances = (int[])factionStances.Clone();
        FactionStances = new ReadOnlyCollection<int>(_factionStances);
        AuthorityBias = authorityBias;
        TraditionBias = traditionBias;
        PietyBias = pietyBias;
        ExpansionBias = expansionBias;
    }

    /// <summary>Возвращает позицию идеологии к фракции.</summary>
    /// <param name="faction">Фракция.</param>
    public int GetFactionStance(FactionId faction)
    {
        int index = (int)faction;
        return index < 0 || index >= _factionStances.Length ? 0 : _factionStances[index];
    }
}

/// <summary>Определение типа поселения: уклад, технологии, настроение жителей.</summary>
public sealed class SettlementDefinition
{
    /// <summary>Тип поселения.</summary>
    public SettlementKind Kind { get; }

    /// <summary>Название типа для UI.</summary>
    public string Title { get; }

    /// <summary>Описание уклада.</summary>
    public string Description { get; }

    /// <summary>Условный технологический уровень 0…10.</summary>
    public int TechLevel { get; }

    /// <summary>Смещение настроения жителей.</summary>
    public NpcMood MoodBias { get; }

    internal SettlementDefinition(SettlementKind kind, string title, string description, int techLevel, NpcMood moodBias)
    {
        Kind = kind;
        Title = title;
        Description = description;
        TechLevel = techLevel;
        MoodBias = moodBias;
    }
}

/// <summary>
/// Каталог контента NPC Phase 0: 14 архетипов с репликами, 11 идеологий, 8 типов поселений,
/// пулы имён, убеждений и предпочтений.
/// </summary>
/// <remarks>
/// Все шаблоны — данные: подстановка плейсхолдеров выполняется детерминированным селектором
/// реплик. Каталог не зависит от фракционного состояния и не мутирует его.
/// </remarks>
public static class NpcCatalog
{
    // Порядок фракций в массивах: OrderOfKeepers, VoidSyndicate, EmpireOfDawn,
    // GreatArchitectCult, FreeTradersGuild, RustRaiders.
    private static readonly NpcArchetypeDefinition[] Archetypes =
    {
        new(NpcArchetype.Dockworker, "Грузчик", "Таскает контейнеры и знает, что в них на самом деле.",
            new[] { 15, 5, 10, 0, 10, 20, 10, 5, 15, 0 },
            new[] { SettlementKind.OrbitalStation, SettlementKind.Town, SettlementKind.AsteroidColony },
            NpcMood.Tired,
            new[]
            {
                "Контейнеры сами себя не разгрузят, {player}. Хотя пытаются.",
                "На этой станции {faction} считает каждый грамм. Даже пыль.",
                "Я работаю здесь дольше, чем стоит {settlement}. И выгляжу так же.",
                "Хочешь совет? Не открывай контейнер, который шипит.",
            }),
        new(NpcArchetype.Trader, "Торговец", "Считает выгоду быстрее, чем опаздывает.",
            new[] { 10, 15, 35, 0, 20, 15, 5, 15, 5, 20 },
            new[] { SettlementKind.Megacity, SettlementKind.Town, SettlementKind.OrbitalStation },
            NpcMood.Cheerful,
            new[]
            {
                "Цены честные, {player}. Честнее, чем у {faction}.",
                "Берите две — вторая всё равно со склада {settlement}.",
                "Скидка? Конечно. Только сначала купите что-нибудь.",
                "Убыток — это когда товар увезли, а деньги забыли.",
            }),
        new(NpcArchetype.Pilgrim, "Паломник", "Идёт туда, куда указывает вера и дешёвый билет.",
            new[] { 0, 20, 0, 40, 25, 10, 30, 15, 10, 5 },
            new[] { SettlementKind.Dome, SettlementKind.Tribe, SettlementKind.Ruin },
            NpcMood.Awed,
            new[]
            {
                "Великий Архитектор чинит даже {faction}, {player}. Терпите.",
                "Я видел свет в {settlement}. Или это был ремонтный дрон.",
                "Путь долог, зато скидка на паломнический тариф.",
                "Не богохульствуйте в шлюзе — там плохая вентиляция.",
            }),
        new(NpcArchetype.Guard, "Охрана", "Порядок через протокол, протокол через дубинку.",
            new[] { 40, 0, 0, 10, 45, 5, 25, 20, 20, 15 },
            new[] { SettlementKind.OrbitalStation, SettlementKind.OrbitalStation, SettlementKind.Megacity },
            NpcMood.Wary,
            new[]
            {
                "Оружие сдайте, {player}. И чувство юмора тоже.",
                "На территории {faction} правила простые: не бегать.",
                "Инцидент в {settlement} — это не происшествие, это отчёт.",
                "Я вас не задерживаю. Пока.",
            }),
        new(NpcArchetype.Pirate, "Пират", "Десятина добровольная. Формально.",
            new[] { 45, 10, 25, 0, 5, 25, 10, 5, 30, 25 },
            new[] { SettlementKind.AsteroidColony, SettlementKind.Ruin, SettlementKind.OrbitalStation },
            NpcMood.Angry,
            new[]
            {
                "Транспондер, {player}. Или груз. Или оба, я не жадный.",
                "У {faction} тут свои законы. У меня — свои цены.",
                "{settlement} не платит за защиту. Значит, платит за визит.",
                "Свобода — это когда никто не проверяет декларацию.",
            }),
        new(NpcArchetype.Engineer, "Инженер", "Верит в схему, паяльник и запасной болт.",
            new[] { 5, 30, 5, 5, 35, 25, 10, 25, 5, 10 },
            new[] { SettlementKind.OrbitalStation, SettlementKind.AsteroidColony, SettlementKind.Dome },
            NpcMood.Calm,
            new[]
            {
                "Если это скрипит, {player}, значит, ещё держится.",
                "Мануалы {faction} читать бесполезно: там всё «по обстоятельствам».",
                "В {settlement} реактор старше меня. И ведёт себя так же.",
                "Не трогайте синий провод. Я его люблю.",
            }),
        new(NpcArchetype.Barkeep, "Бармен", "Слышит все сплетни и половину из них придумывает.",
            new[] { 10, 25, 20, 5, 15, 35, 15, 10, 5, 5 },
            new[] { SettlementKind.Megacity, SettlementKind.Town, SettlementKind.OrbitalStation },
            NpcMood.Cheerful,
            new[]
            {
                "Первая кружка — {player} за счёт заведения. Вторая — кредит.",
                "В {settlement} говорят, что {faction} снова подняла пошлины. Кто бы мог подумать.",
                "Здесь не судят. Здесь только наливают и запоминают.",
                "Если история плохая, я всё равно её запомню. Для точности.",
            }),
        new(NpcArchetype.Scientist, "Учёный", "Ищет истину там, где её нет в продаже.",
            new[] { 0, 45, 0, 10, 25, 20, 10, 20, 0, 20 },
            new[] { SettlementKind.Megacity, SettlementKind.Dome, SettlementKind.FloatingCity },
            NpcMood.Hopeful,
            new[]
            {
                "Данные, {player}, не врут. Врут интерпретаторы.",
                "{faction} финансирует то, что потом назовут наукой. Или убытком.",
                "В {settlement} зафиксирована аномалия. Или отчёты зафиксировал я.",
                "Не называйте это сверхъестественным. Пока не опубликовано.",
            }),
        new(NpcArchetype.Colonist, "Колонист", "Держится за клочок почвы и надежду.",
            new[] { 15, 10, 10, 20, 30, 15, 30, 25, 15, 5 },
            new[] { SettlementKind.Dome, SettlementKind.Town, SettlementKind.Tribe },
            NpcMood.Hopeful,
            new[]
            {
                "Здесь {player} всё стоит на нас, а не на {faction}.",
                "Дождь в {settlement} — это когда протекает купол.",
                "Мы не бедные. Мы просто ещё не накопили.",
                "Если уходите, заберите с собой новости.",
            }),
        new(NpcArchetype.Priest, "Проповедник", "Порядок через обряд и объяснение цен на свечи.",
            new[] { 0, 5, 5, 45, 30, 10, 35, 20, 20, 10 },
            new[] { SettlementKind.Dome, SettlementKind.Ruin, SettlementKind.Megacity },
            NpcMood.Awed,
            new[]
            {
                "Архитектор видит всё, {player}. Даже переплаты.",
                "В {settlement} нужна новая свеча. И новый паства, если честно.",
                "Не всякая ересь опасна. Некоторые просто плохо торгуют.",
                "Молитесь, чините, платите. Желательно в таком порядке.",
            }),
        new(NpcArchetype.Mercenary, "Наёмник", "Война — работа, отпуск — когда платят.",
            new[] { 35, 10, 20, 0, 25, 20, 10, 10, 20, 30 },
            new[] { SettlementKind.OrbitalStation, SettlementKind.Ruin, SettlementKind.AsteroidColony },
            NpcMood.Calm,
            new[]
            {
                "Контракт есть, {player}? Тогда говорите. Нет — проходите.",
                "{faction} платит вовремя. Это почти уважение.",
                "В {settlement} стреляют реже. Но качественнее.",
                "Не люблю войну. Деньги от неё люблю больше.",
            }),
        new(NpcArchetype.Smuggler, "Контрабандист", "Декларация — это черновик.",
            new[] { 20, 25, 30, 5, 10, 25, 10, 20, 5, 20 },
            new[] { SettlementKind.AsteroidColony, SettlementKind.OrbitalStation, SettlementKind.FloatingCity },
            NpcMood.Suspicious,
            new[]
            {
                "Тихо, {player}. У {faction} тут сканеры получше совести.",
                "Груз в {settlement} ждёт. А он, как и вы, не любит ждать.",
                "Это не взятка. Это плата за консультацию.",
                "Транспондер — как имя: меняется, а привычки остаются.",
            }),
        new(NpcArchetype.Medic, "Медик", "Лечит всех, судит тихо.",
            new[] { 0, 20, 10, 15, 35, 25, 20, 25, 5, 10 },
            new[] { SettlementKind.Megacity, SettlementKind.Dome, SettlementKind.OrbitalStation },
            NpcMood.Calm,
            new[]
            {
                "Жить будете, {player}. Жалеть — не обязан.",
                "{faction} прислала аптечки. Без инструкций, зато с гравировкой.",
                "В {settlement} раненых больше, чем населения. Странно, да?",
                "Держитесь подальше от острого. И от протоколов.",
            }),
        new(NpcArchetype.Courier, "Курьер", "Везёт то, что нельзя доверить надёжным.",
            new[] { 10, 30, 15, 0, 30, 20, 15, 20, 5, 20 },
            new[] { SettlementKind.OrbitalStation, SettlementKind.Megacity, SettlementKind.FloatingCity },
            NpcMood.Hopeful,
            new[]
            {
                "Пакет, код, подпись, {player}. Всё как в {faction}.",
                "В {settlement} письма идут быстрее, чем доносы. Иногда.",
                "Не спрашивайте, что в посылке. Я не знаю. Правда.",
                "Курьер не спорит о политике. Курьер перевозит её в коробке.",
            }),
    };

    private static readonly NpcIdeologyDefinition[] Ideologies =
    {
        new(NpcIdeology.ArchitectOrthodox, "Ортодоксальный Архитектор",
            "Архитектор чинит всё; порядок — главный инструмент.",
            FactionId.GreatArchitectCult,
            new[] { 200, -100, -200, 800, 200, -400 }, 60, 40, 90, -20),
        new(NpcIdeology.ArchitectReformist, "Архитектурный реформизм",
            "Вера — не в молитве, а в починке.",
            FactionId.GreatArchitectCult,
            new[] { 300, 100, -100, 600, 300, -200 }, 20, -20, 50, 10),
        new(NpcIdeology.KeeperOrthodox, "Ортодоксальный Орден",
            "Знание — под замком, потому что люди не готовы.",
            FactionId.OrderOfKeepers,
            new[] { 900, -500, 200, 200, -100, -700 }, 70, 60, 40, 0),
        new(NpcIdeology.KeeperSchism, "Раскол Ордена",
            "Мануалы должны быть открыты, даже если мир от них сломается.",
            FactionId.OrderOfKeepers,
            new[] { 500, 0, -300, 300, 200, -300 }, -40, -30, 60, 30),
        new(NpcIdeology.SyndicatePragmatist, "Прагматик Синдиката",
            "Всё имеет цену. Осталось договориться о валюте.",
            FactionId.VoidSyndicate,
            new[] { -100, 800, 0, -100, 400, 200 }, -10, -20, -30, 20),
        new(NpcIdeology.SyndicateMilitant, "Воинствующий Синдикат",
            "Контракт сильнее закона, если контракт подписан вовремя.",
            FactionId.VoidSyndicate,
            new[] { -400, 600, -300, -300, -100, 400 }, 30, -30, -50, 60),
        new(NpcIdeology.ImperialOrder, "Имперский порядок",
            "Флот, закон и учёт — три опоры цивилизации.",
            FactionId.EmpireOfDawn,
            new[] { 300, -200, 900, 0, 100, -800 }, 90, 50, 20, 0),
        new(NpcIdeology.ImperialExpansionist, "Имперская экспансия",
            "Границы существуют, чтобы их двигать.",
            FactionId.EmpireOfDawn,
            new[] { 0, -100, 700, -200, 0, -900 }, 70, -10, -10, 90),
        new(NpcIdeology.FreeClanAnarchist, "Анархист Свободных Кланов",
            "Никаких хозяев. Даже добрых.",
            FactionId.RustRaiders,
            new[] { -600, 100, -900, -300, 200, 800 }, -90, -30, -20, 10),
        new(NpcIdeology.FreeClanTraditionalist, "Традиционалист Свободных Кланов",
            "Десятина, обычай и слово капитана.",
            FactionId.RustRaiders,
            new[] { -400, 0, -700, 100, 100, 700 }, -40, 60, 30, -30),
        new(NpcIdeology.SecularPragmatist, "Светский прагматик",
            "Без веры, но с расчётом и запасным планом.",
            null,
            new[] { 0, 100, 100, -100, 200, 0 }, 0, 0, -60, 10),
        new(NpcIdeology.GuildPragmatist, "Гильдейский прагматик",
            "Рынок важнее знамён: контракт дороже присяги.",
            FactionId.FreeTradersGuild,
            new[] { -100, 400, 100, -100, 800, 100 }, 10, 20, -10, 30),
    };

    private static readonly SettlementDefinition[] Settlements =
    {
        new(SettlementKind.Tribe, "Племя", "Устные обычаи, костёр и один исправный генератор.", 1, NpcMood.Wary),
        new(SettlementKind.Town, "Город", "Рынок, стража и слухи, которые ходят быстрее почты.", 4, NpcMood.Calm),
        new(SettlementKind.Megacity, "Мегаполис", "Плотность, корпорации и полное одиночество в толпе.", 8, NpcMood.Tired),
        new(SettlementKind.Dome, "Купол", "Изоляция, регламент и общий воздух.", 5, NpcMood.Wary),
        new(SettlementKind.FloatingCity, "Летающий город", "Высокие технологии, касты и вид с высоты.", 9, NpcMood.Awed),
        new(SettlementKind.OrbitalStation, "Орбитальная станция", "Шлюзы, таможня и вечная нехватка места.", 7, NpcMood.Calm),
        new(SettlementKind.AsteroidColony, "Астероидная колония", "Шахта, пыль и очень длинные смены.", 6, NpcMood.Tired),
        new(SettlementKind.Ruin, "Руины", "Память о погибшем поселении и плохие находки.", 2, NpcMood.Grieving),
    };

    private static readonly string[] NameStarts =
    {
        "Ар", "Вел", "Гор", "Дар", "Зен", "Ир", "Кар", "Лан", "Мор", "Ним",
        "Ор", "Пел", "Рат", "Сав", "Тир", "Ул", "Фар", "Хал", "Цер", "Шан",
        "Эл", "Юр", "Яр", "Аст", "Бран", "Вор", "Гил", "Дру", "Кел", "Мат",
    };

    private static readonly string[] NameMiddles =
    {
        "а", "е", "и", "о", "у", "ан", "ен", "ин", "ор", "ул", "ат", "ер", "ис", "ом", "ад",
    };

    private static readonly string[] NameEnds =
    {
        "ак", "ар", "ек", "ил", "ин", "ир", "он", "ор", "ус", "эй",
        "ан", "ат", "ер", "ий", "ис", "ов", "ун", "ыр", "эль", "юм",
    };

    private static readonly string[] CallsignWords =
    {
        "Тихий", "Ржавый", "Поздний", "Синий", "Гулкий", "Вечный", "Долгий", "Острый",
        "Кривой", "Медленный", "Холодный", "Последний", "Чужой", "Дешёвый", "Точный", "Ночной",
    };

    private static readonly string[] BeliefTemplates =
    {
        "Верит, что Архитектор чинит мир изнутри, а не снаружи.",
        "Считает, что любой приказ можно обсудить, если рядом нет начальства.",
        "Уверен: налоги придумали те, кто не умеет чинить руками.",
        "Повторяет, что звёзды молчат только из вежливости.",
        "Говорит, что {deity} однажды вернётся и первым делом спросит про отчёты.",
        "Верит в порядок, но не в тех, кто его наводит.",
        "Считает контрабанду честнее пошлины.",
        "Убеждён, что фракции меняются, а очереди остаются.",
        "Держит при себе старый мануал и никому не даёт.",
        "Верит, что в {settlement} ещё можно жить по-человечески.",
        "Говорит: «Если {faction} обещает защиту, считай, что уже заплатил».",
        "Считает, что чужие обычаи надо уважать. Издалека.",
        "Уверен, что ремонт — это форма молитвы, только с болгаркой.",
        "Верит, что каждый контракт можно переписать, кроме последнего.",
        "Повторяет, что честных людей видно по дешёвому скафандру.",
        "Считает, что {deity} создал станции, а люди — очередь в них.",
    };

    private static readonly string[] PreferenceTemplates =
    {
        "Крепкий чай сомнительного происхождения",
        "Тихая смена без инспекций",
        "Старые мануалы с пометками на полях",
        "Дешёвый ремонт, который держится дольше гарантии",
        "Новости из {settlement}",
        "Разговоры о {faction} без свидетелей",
        "Редкие сплавы и честные весы",
        "Музыка, записанная до Коллапса",
        "Дешёвые обещания и дорогие инструменты",
        "Места, где не задают лишних вопросов",
        "Истории о чужих звёздах",
        "Еда, которую не надо синтезировать",
    };

    private static readonly string[] DislikeTemplates =
    {
        "Инспекторы с планшетом",
        "Очереди на шлюзе",
        "Открытый огонь в помещении",
        "Начальство, которое не помнит имён",
        "Синтетическая еда без соли",
        "Купола, которые протекают по расписанию",
        "Фракционные речи на рынке",
        "Долги, записанные на бумаге",
        "Чужие расы, которые не убирают за собой",
        "Пираты с принципами и без скидок",
        "Праздники, которые заканчиваются отчётом",
        "Медицинские сканеры с комментариями",
    };

    /// <summary>Архетипы NPC.</summary>
    public static IReadOnlyList<NpcArchetypeDefinition> ArchetypeDefinitions { get; } =
        new ReadOnlyCollection<NpcArchetypeDefinition>(Archetypes);

    /// <summary>Идеологии NPC.</summary>
    public static IReadOnlyList<NpcIdeologyDefinition> IdeologyDefinitions { get; } =
        new ReadOnlyCollection<NpcIdeologyDefinition>(Ideologies);

    /// <summary>Типы поселений.</summary>
    public static IReadOnlyList<SettlementDefinition> SettlementDefinitions { get; } =
        new ReadOnlyCollection<SettlementDefinition>(Settlements);

    /// <summary>Пулы убеждений (шаблоны с плейсхолдерами).</summary>
    public static IReadOnlyList<string> Beliefs { get; } = new ReadOnlyCollection<string>(BeliefTemplates);

    /// <summary>Пулы предпочтений.</summary>
    public static IReadOnlyList<string> Preferences { get; } = new ReadOnlyCollection<string>(PreferenceTemplates);

    /// <summary>Пулы непредпочтений.</summary>
    public static IReadOnlyList<string> Dislikes { get; } = new ReadOnlyCollection<string>(DislikeTemplates);

    /// <summary>Начала имён.</summary>
    public static IReadOnlyList<string> NameStartsPool { get; } = new ReadOnlyCollection<string>(NameStarts);

    /// <summary>Середины имён.</summary>
    public static IReadOnlyList<string> NameMiddlesPool { get; } = new ReadOnlyCollection<string>(NameMiddles);

    /// <summary>Окончания имён.</summary>
    public static IReadOnlyList<string> NameEndsPool { get; } = new ReadOnlyCollection<string>(NameEnds);

    /// <summary>Слова для позывных.</summary>
    public static IReadOnlyList<string> CallsignWordsPool { get; } = new ReadOnlyCollection<string>(CallsignWords);

    /// <summary>Возвращает определение архетипа.</summary>
    /// <param name="archetype">Архетип.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если архетип неизвестен.</exception>
    public static NpcArchetypeDefinition GetArchetype(NpcArchetype archetype)
    {
        int index = (int)archetype;
        if (index < 0 || index >= Archetypes.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(archetype), archetype, "Неизвестный архетип NPC.");
        }

        return Archetypes[index];
    }

    /// <summary>Возвращает определение идеологии.</summary>
    /// <param name="ideology">Идеология.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если идеология неизвестна.</exception>
    public static NpcIdeologyDefinition GetIdeology(NpcIdeology ideology)
    {
        int index = (int)ideology;
        if (index < 0 || index >= Ideologies.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(ideology), ideology, "Неизвестная идеология NPC.");
        }

        return Ideologies[index];
    }

    /// <summary>Возвращает определение типа поселения.</summary>
    /// <param name="kind">Тип поселения.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если тип поселения неизвестен.</exception>
    public static SettlementDefinition GetSettlement(SettlementKind kind)
    {
        int index = (int)kind;
        if (index < 0 || index >= Settlements.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный тип поселения.");
        }

        return Settlements[index];
    }

    /// <summary>Возвращает идеологии, близкие фракции (для генерации политических взглядов).</summary>
    /// <param name="faction">Фракция.</param>
    public static IReadOnlyList<NpcIdeology> GetIdeologiesForFaction(FactionId faction)
    {
        var result = new List<NpcIdeology>();
        for (int i = 0; i < Ideologies.Length; i++)
        {
            if (Ideologies[i].Affinity == faction)
            {
                result.Add(Ideologies[i].Ideology);
            }
        }

        return result;
    }
}
