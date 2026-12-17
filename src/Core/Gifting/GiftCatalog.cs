using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Cooking;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.PlanetsExtra;
using DarkSpace.Core.Systems.Items;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Gifting;

/// <summary>Описание категории подарка из каталога.</summary>
public sealed record GiftCategoryDefinition
{
    /// <summary>Стабильный идентификатор (латиница, snake_case).</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Отображаемое русское имя категории.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Категория.</summary>
    public GiftCategory Category { get; init; }

    /// <summary>Базовая привлекательность для примитивного уровня (0…1000).</summary>
    public int PrimitiveAppeal { get; init; }

    /// <summary>Базовая привлекательность для развивающегося уровня (0…1000).</summary>
    public int DevelopingAppeal { get; init; }

    /// <summary>Базовая привлекательность для развитого уровня (0…1000).</summary>
    public int DevelopedAppeal { get; init; }

    /// <summary>Базовая привлекательность для уровня Архитектора (0…1000).</summary>
    public int TranscendentAppeal { get; init; }

    /// <summary>Категория портится со временем (свежесть важна).</summary>
    public bool IsPerishable { get; init; }

    /// <summary>Категория воспринимается воинственными как «милостыня».</summary>
    public bool IsCharity { get; init; }

    /// <summary>Категория относится к знаниям и записям.</summary>
    public bool IsKnowledge { get; init; }

    /// <summary>Базовая привлекательность для технологической полосы получателя.</summary>
    /// <param name="band">Технологическая полоса.</param>
    public int AppealFor(GiftTechBand band) => band switch
    {
        GiftTechBand.Primitive => PrimitiveAppeal,
        GiftTechBand.Developing => DevelopingAppeal,
        GiftTechBand.Developed => DevelopedAppeal,
        GiftTechBand.Transcendent => TranscendentAppeal,
        _ => DevelopingAppeal,
    };
}

/// <summary>Описание вида ответного дара из каталога.</summary>
public sealed record ReciprocalGiftDefinition
{
    /// <summary>Вид ответного дара.</summary>
    public ReciprocalGiftKind Kind { get; init; }

    /// <summary>Отображаемое русское имя вида.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Базовая ценность, кредиты.</summary>
    public int BaseValueCredits { get; init; } = 1;

    /// <summary>Базовые веса по полосам: Primitive, Developing, Developed, Transcendent.</summary>
    public IReadOnlyList<int> BaseWeights { get; init; } = [];

    /// <summary>Может ли вид быть редким коллекционным предметом с историей и свойствами.</summary>
    public bool IsCollectibleCandidate { get; init; }

    /// <summary>Может ли вид выдаваться количеством больше одной единицы.</summary>
    public bool SupportsQuantity { get; init; }

    /// <summary>Вес вида для технологической полосы.</summary>
    /// <param name="band">Технологическая полоса.</param>
    public int WeightFor(GiftTechBand band)
    {
        int index = (int)band;
        if (index < 0 || index >= BaseWeights.Count)
        {
            return 0;
        }

        return BaseWeights[index];
    }
}

/// <summary>
/// Каталог категорий подарков, видов ответных даров, реакций, шаблонов дневника и СМИ,
/// а также словарей процедурных имён.
/// </summary>
/// <remarks>
/// <para>
/// Каталог статический и не зависит от сида. Все словари — обычные массивы строк; выбор
/// выполняется детерминированным <see cref="DeterministicRandom"/> или хешем из <see cref="GiftingSeeds"/>.
/// Никаких ассетов, внешних файлов и системных часов.
/// </para>
/// <para>
/// Реакции и медиа-заголовки заданы шаблонами с плейсхолдерами <c>{0}</c> (имя получателя),
/// <c>{1}</c> (название подарка), <c>{2}</c> (соцсеть), <c>{3}</c> (итоговая фраза).
/// </para>
/// </remarks>
public static class GiftCatalog
{
    private sealed record ReactionEntry(
        GiftReactionStyle Style,
        GiftOutcome Outcome,
        string SpeakerRole,
        DialogueTone Tone,
        string Text);

    private static readonly GiftCategoryDefinition[] CategoryDefinitions =
    [
        new GiftCategoryDefinition
        {
            Id = "food", DisplayName = "Еда", Category = GiftCategory.Food,
            PrimitiveAppeal = 720, DevelopingAppeal = 600, DevelopedAppeal = 520, TranscendentAppeal = 450,
            IsPerishable = true, IsCharity = true,
        },
        new GiftCategoryDefinition
        {
            Id = "fruit", DisplayName = "Фрукты", Category = GiftCategory.Fruit,
            PrimitiveAppeal = 760, DevelopingAppeal = 650, DevelopedAppeal = 560, TranscendentAppeal = 500,
            IsPerishable = true, IsCharity = true,
        },
        new GiftCategoryDefinition
        {
            Id = "water", DisplayName = "Вода", Category = GiftCategory.Water,
            PrimitiveAppeal = 780, DevelopingAppeal = 620, DevelopedAppeal = 500, TranscendentAppeal = 380,
            IsPerishable = true, IsCharity = true,
        },
        new GiftCategoryDefinition
        {
            Id = "resources", DisplayName = "Ресурсы", Category = GiftCategory.Resources,
            PrimitiveAppeal = 560, DevelopingAppeal = 560, DevelopedAppeal = 580, TranscendentAppeal = 560,
        },
        new GiftCategoryDefinition
        {
            Id = "tools", DisplayName = "Инструменты", Category = GiftCategory.Tools,
            PrimitiveAppeal = 680, DevelopingAppeal = 700, DevelopedAppeal = 720, TranscendentAppeal = 650,
        },
        new GiftCategoryDefinition
        {
            Id = "jewelry", DisplayName = "Украшения", Category = GiftCategory.Jewelry,
            PrimitiveAppeal = 650, DevelopingAppeal = 620, DevelopedAppeal = 700, TranscendentAppeal = 760,
        },
        new GiftCategoryDefinition
        {
            Id = "fabric", DisplayName = "Ткань", Category = GiftCategory.Fabric,
            PrimitiveAppeal = 620, DevelopingAppeal = 560, DevelopedAppeal = 500, TranscendentAppeal = 420,
            IsCharity = true,
        },
        new GiftCategoryDefinition
        {
            Id = "weapons", DisplayName = "Оружие", Category = GiftCategory.Weapons,
            PrimitiveAppeal = 600, DevelopingAppeal = 560, DevelopedAppeal = 540, TranscendentAppeal = 500,
        },
        new GiftCategoryDefinition
        {
            Id = "artifacts", DisplayName = "Артефакты", Category = GiftCategory.Artifacts,
            PrimitiveAppeal = 540, DevelopingAppeal = 640, DevelopedAppeal = 760, TranscendentAppeal = 820,
        },
        new GiftCategoryDefinition
        {
            Id = "books_knowledge", DisplayName = "Книги и знания", Category = GiftCategory.BooksKnowledge,
            PrimitiveAppeal = 300, DevelopingAppeal = 560, DevelopedAppeal = 700, TranscendentAppeal = 760,
            IsKnowledge = true,
        },
        new GiftCategoryDefinition
        {
            Id = "toys", DisplayName = "Игрушки", Category = GiftCategory.Toys,
            PrimitiveAppeal = 720, DevelopingAppeal = 560, DevelopedAppeal = 500, TranscendentAppeal = 450,
            IsCharity = true,
        },
        new GiftCategoryDefinition
        {
            Id = "strange_items", DisplayName = "Странные предметы", Category = GiftCategory.StrangeItems,
            PrimitiveAppeal = 520, DevelopingAppeal = 560, DevelopedAppeal = 620, TranscendentAppeal = 700,
        },
    ];

    private static readonly ReciprocalGiftDefinition[] ReciprocalDefinitionEntries =
    [
        new ReciprocalGiftDefinition
        {
            Kind = ReciprocalGiftKind.Necklace, DisplayName = "Ожерелье", BaseValueCredits = 130,
            BaseWeights = [18, 10, 10, 14], IsCollectibleCandidate = true,
        },
        new ReciprocalGiftDefinition
        {
            Kind = ReciprocalGiftKind.Amulet, DisplayName = "Амулет", BaseValueCredits = 100,
            BaseWeights = [9, 8, 8, 12], IsCollectibleCandidate = true,
        },
        new ReciprocalGiftDefinition
        {
            Kind = ReciprocalGiftKind.Fruit, DisplayName = "Фрукты", BaseValueCredits = 12,
            BaseWeights = [22, 8, 4, 2], SupportsQuantity = true,
        },
        new ReciprocalGiftDefinition
        {
            Kind = ReciprocalGiftKind.Herbs, DisplayName = "Травы", BaseValueCredits = 16,
            BaseWeights = [16, 8, 5, 3], SupportsQuantity = true,
        },
        new ReciprocalGiftDefinition
        {
            Kind = ReciprocalGiftKind.Craft, DisplayName = "Местная поделка", BaseValueCredits = 35,
            BaseWeights = [16, 14, 5, 3],
        },
        new ReciprocalGiftDefinition
        {
            Kind = ReciprocalGiftKind.Totem, DisplayName = "Тотем", BaseValueCredits = 70,
            BaseWeights = [9, 5, 2, 1],
        },
        new ReciprocalGiftDefinition
        {
            Kind = ReciprocalGiftKind.Recipe, DisplayName = "Рецепт", BaseValueCredits = 45,
            BaseWeights = [4, 10, 8, 6],
        },
        new ReciprocalGiftDefinition
        {
            Kind = ReciprocalGiftKind.Map, DisplayName = "Карта", BaseValueCredits = 35,
            BaseWeights = [3, 8, 8, 8],
        },
        new ReciprocalGiftDefinition
        {
            Kind = ReciprocalGiftKind.Rumor, DisplayName = "Слух", BaseValueCredits = 5,
            BaseWeights = [3, 6, 8, 10],
        },
        new ReciprocalGiftDefinition
        {
            Kind = ReciprocalGiftKind.Blueprint, DisplayName = "Чертёж", BaseValueCredits = 190,
            BaseWeights = [0, 8, 16, 18],
        },
        new ReciprocalGiftDefinition
        {
            Kind = ReciprocalGiftKind.Technology, DisplayName = "Технология", BaseValueCredits = 320,
            BaseWeights = [0, 4, 16, 22],
        },
        new ReciprocalGiftDefinition
        {
            Kind = ReciprocalGiftKind.Goods, DisplayName = "Товары", BaseValueCredits = 55,
            BaseWeights = [0, 11, 13, 10], SupportsQuantity = true,
        },
    ];

    private static readonly ReactionEntry[] ReactionEntries =
    [
        // Primitive
        new(GiftReactionStyle.Primitive, GiftOutcome.Delighted, "охотник", DialogueTone.Friendly,
            "Духи предков приняли дар! {0} благодарит небесного гостя за {1}."),
        new(GiftReactionStyle.Primitive, GiftOutcome.Delighted, "шаман", DialogueTone.Reverent,
            "Свет принёс {1}! Теперь {0} будет сыт и вспомнит тебя добром."),
        new(GiftReactionStyle.Primitive, GiftOutcome.Accepted, "вождь", DialogueTone.Friendly,
            "Хороший дар. {0} принимает {1} и не прогонит чужака."),
        new(GiftReactionStyle.Primitive, GiftOutcome.Accepted, "старейшина", DialogueTone.Curious,
            "{1} пригодится в хозяйстве. Пусть {0} запомнит твоё лицо."),
        new(GiftReactionStyle.Primitive, GiftOutcome.Awkward, "охотник", DialogueTone.Curious,
            "Что это? {1} блестит, но не режется и не естся. {0} всё равно возьмёт."),
        new(GiftReactionStyle.Primitive, GiftOutcome.Awkward, "шаман", DialogueTone.Wary,
            "Странная вещь из {1}. {0} положит её у тотема, пока духи не объяснят."),
        new(GiftReactionStyle.Primitive, GiftOutcome.Refused, "вождь", DialogueTone.Wary,
            "{0} не возьмёт {1}: не время и не место для такого дара."),
        new(GiftReactionStyle.Primitive, GiftOutcome.Refused, "шаман", DialogueTone.Wary,
            "Оставь {1} себе, чужак. {0} не хочет гнева предков."),
        new(GiftReactionStyle.Primitive, GiftOutcome.Offended, "вождь", DialogueTone.Hostile,
            "Ты смеёшься над {0}?! Забери {1} и уходи, пока цел!"),
        new(GiftReactionStyle.Primitive, GiftOutcome.Offended, "охотник", DialogueTone.Hostile,
            "Это не дар, а насмешка. {1} оскорбляет {0}, и это не забудется."),

        // Developed
        new(GiftReactionStyle.Developed, GiftOutcome.Delighted, "оператор", DialogueTone.Curious,
            "Ого, {1} от чужака! Жители {0} уже обсуждают новость в местной сети."),
        new(GiftReactionStyle.Developed, GiftOutcome.Delighted, "координатор", DialogueTone.Friendly,
            "{0} искренне рад такому дару. {1} займёт достойное место в галерее."),
        new(GiftReactionStyle.Developed, GiftOutcome.Accepted, "клерк", DialogueTone.Friendly,
            "{0} принимает {1} и записывает дар в журнал."),
        new(GiftReactionStyle.Developed, GiftOutcome.Accepted, "прохожий", DialogueTone.Friendly,
            "Спасибо за {1}. Передам в {0}, там разберутся."),
        new(GiftReactionStyle.Developed, GiftOutcome.Awkward, "инженер", DialogueTone.Curious,
            "{1} выглядит странно. {0} изучит, но пока не уверен, что это вообще работает."),
        new(GiftReactionStyle.Developed, GiftOutcome.Awkward, "архивист", DialogueTone.Wary,
            "Мы возьмём {1}, но затрудняемся с описанием. {0} подождёт с выводами."),
        new(GiftReactionStyle.Developed, GiftOutcome.Refused, "инспектор", DialogueTone.Wary,
            "Увы, {1} не подходит. {0} вынужден вернуть дар обратно."),
        new(GiftReactionStyle.Developed, GiftOutcome.Refused, "клерк", DialogueTone.Wary,
            "Подарок отклонён: {0} не может принять {1} по местным правилам."),
        new(GiftReactionStyle.Developed, GiftOutcome.Offended, "пресс-секретарь", DialogueTone.Hostile,
            "Это провокация! {0} официально заявляет: {1} — оскорбление."),
        new(GiftReactionStyle.Developed, GiftOutcome.Offended, "прохожий", DialogueTone.Hostile,
            "Ты серьёзно? После такого {0} не станет разговаривать — забирай {1}."),

        // Warlike
        new(GiftReactionStyle.Warlike, GiftOutcome.Delighted, "комендант", DialogueTone.Friendly,
            "Достойный дар! {1} усилит {0}. Ты понимаешь толк в уважении."),
        new(GiftReactionStyle.Warlike, GiftOutcome.Delighted, "инструктор", DialogueTone.Friendly,
            "{0} принимает {1} с честью. Воины запомнят."),
        new(GiftReactionStyle.Warlike, GiftOutcome.Accepted, "патрульный", DialogueTone.Wary,
            "{1} принято. {0} не выказывает благодарности, но и не гонит тебя."),
        new(GiftReactionStyle.Warlike, GiftOutcome.Accepted, "квартирмейстер", DialogueTone.Wary,
            "Сойдёт. {0} запишет {1} на склад и проверит на уловки."),
        new(GiftReactionStyle.Warlike, GiftOutcome.Awkward, "дозорный", DialogueTone.Wary,
            "{1}... Непонятно, для чего это воину. {0} примет, но с сомнением."),
        new(GiftReactionStyle.Warlike, GiftOutcome.Awkward, "комендант", DialogueTone.Wary,
            "Странный дар — {1}. {0} не станет отказываться, но и радоваться не спешит."),
        new(GiftReactionStyle.Warlike, GiftOutcome.Refused, "патрульный", DialogueTone.Wary,
            "{0} не примет {1}: не по уставу и не ко двору."),
        new(GiftReactionStyle.Warlike, GiftOutcome.Refused, "комендант", DialogueTone.Wary,
            "Забери {1}. {0} не нуждается в таком подношении."),
        new(GiftReactionStyle.Warlike, GiftOutcome.Offended, "комендант", DialogueTone.Hostile,
            "Ты приносишь {1} как милостыню?! {0} считает это оскорблением!"),
        new(GiftReactionStyle.Warlike, GiftOutcome.Offended, "капитан", DialogueTone.Hostile,
            "Насмешка над воинами? {0} запомнит {1} как пощёчину."),

        // Devout
        new(GiftReactionStyle.Devout, GiftOutcome.Delighted, "жрец", DialogueTone.Reverent,
            "Свет принял дар! {1} — добрый знак, и {0} благословляет твой путь."),
        new(GiftReactionStyle.Devout, GiftOutcome.Delighted, "хранитель", DialogueTone.Reverent,
            "{0} склоняет голову перед {1}. Пусть молчание Архитектора хранит тебя."),
        new(GiftReactionStyle.Devout, GiftOutcome.Accepted, "послушник", DialogueTone.Friendly,
            "{0} примет {1} как подношение и помянет дарителя."),
        new(GiftReactionStyle.Devout, GiftOutcome.Accepted, "настоятель", DialogueTone.Wary,
            "Дар благочестив. {0} примет {1}, если помыслы твои чисты."),
        new(GiftReactionStyle.Devout, GiftOutcome.Awkward, "послушник", DialogueTone.Curious,
            "Не знаю, что это, но {0} положит {1} у алтаря. Вдруг пригодится."),
        new(GiftReactionStyle.Devout, GiftOutcome.Awkward, "жрец", DialogueTone.Wary,
            "{1} не вписывается в обряд. {0} примет и будет размышлять."),
        new(GiftReactionStyle.Devout, GiftOutcome.Refused, "настоятель", DialogueTone.Wary,
            "Нет. {0} не осквернит алтарь таким даром, как {1}."),
        new(GiftReactionStyle.Devout, GiftOutcome.Refused, "жрец", DialogueTone.Wary,
            "Забери {1}. {0} не готов принять неподобающее."),
        new(GiftReactionStyle.Devout, GiftOutcome.Offended, "настоятель", DialogueTone.Hostile,
            "Это святотатство! {1} оскорбляет {0} и всё, во что мы верим!"),
        new(GiftReactionStyle.Devout, GiftOutcome.Offended, "хранитель", DialogueTone.Hostile,
            "Уходи с этим. {1} оскорбляет {0} и всё, во что мы верим."),

        // Mercantile
        new(GiftReactionStyle.Mercantile, GiftOutcome.Delighted, "старшина гильдии", DialogueTone.Greedy,
            "Отличный экземпляр! {0} оценил {1} и уже прикидывает цену."),
        new(GiftReactionStyle.Mercantile, GiftOutcome.Delighted, "торговый агент", DialogueTone.Friendly,
            "{0} доволен сделкой... то есть даром {1}. Заходи ещё."),
        new(GiftReactionStyle.Mercantile, GiftOutcome.Accepted, "приказчик", DialogueTone.Friendly,
            "{0} принимает {1}. Запишем в приходную книгу."),
        new(GiftReactionStyle.Mercantile, GiftOutcome.Accepted, "оценщик", DialogueTone.Greedy,
            "Неплохо. {0} найдёт применение для {1}."),
        new(GiftReactionStyle.Mercantile, GiftOutcome.Awkward, "оценщик", DialogueTone.Wary,
            "{1} — сомнительный актив. {0} примет, но на свой страх и риск."),
        new(GiftReactionStyle.Mercantile, GiftOutcome.Awkward, "приказчик", DialogueTone.Curious,
            "Что это за {1}? {0} возьмёт на хранение, пока не найдётся покупатель."),
        new(GiftReactionStyle.Mercantile, GiftOutcome.Refused, "приказчик", DialogueTone.Wary,
            "{0} не возьмёт {1}: книга убытков не резиновая."),
        new(GiftReactionStyle.Mercantile, GiftOutcome.Refused, "оценщик", DialogueTone.Wary,
            "Не тот товар. {1} не стоит места в лавке {0}."),
        new(GiftReactionStyle.Mercantile, GiftOutcome.Offended, "старшина гильдии", DialogueTone.Hostile,
            "Ты сбываешь нам мусор под видом дара? {0} оскорблён, а {1} — насмешка!"),
        new(GiftReactionStyle.Mercantile, GiftOutcome.Offended, "оценщик", DialogueTone.Hostile,
            "{1} — насмешка над {0}. Мы такого не прощаем."),

        // Nomad
        new(GiftReactionStyle.Nomad, GiftOutcome.Delighted, "караванщик", DialogueTone.Friendly,
            "Вот это по нам! {1} пригодится в пути, и {0} споёт о тебе у костра."),
        new(GiftReactionStyle.Nomad, GiftOutcome.Delighted, "проводник", DialogueTone.Friendly,
            "{0} принимает {1} с радостью. Караван не забудет щедрого чужака."),
        new(GiftReactionStyle.Nomad, GiftOutcome.Accepted, "караванщик", DialogueTone.Friendly,
            "Спасибо. {1} уйдёт с нами, и {0} запомнит твой корабль."),
        new(GiftReactionStyle.Nomad, GiftOutcome.Accepted, "сказочник", DialogueTone.Curious,
            "{1} — хороший повод рассказать историю. {0} берёт."),
        new(GiftReactionStyle.Nomad, GiftOutcome.Awkward, "проводник", DialogueTone.Curious,
            "Любопытная штука, {1}. {0} повезёт её, пока не поймёт, зачем."),
        new(GiftReactionStyle.Nomad, GiftOutcome.Awkward, "сказочник", DialogueTone.Wary,
            "{1} странно пахнет и странно блестит. {0} возьмёт, но не сразу."),
        new(GiftReactionStyle.Nomad, GiftOutcome.Refused, "караванщик", DialogueTone.Wary,
            "Нет, {1} обуза в дороге. {0} не возьмёт."),
        new(GiftReactionStyle.Nomad, GiftOutcome.Refused, "проводник", DialogueTone.Wary,
            "{0} вежливо отказывается от {1}: места в тюках мало."),
        new(GiftReactionStyle.Nomad, GiftOutcome.Offended, "караванщик", DialogueTone.Hostile,
            "Ты думаешь, {0} подберёт что попало? {1} — оскорбление для свободных!"),
        new(GiftReactionStyle.Nomad, GiftOutcome.Offended, "сказочник", DialogueTone.Hostile,
            "Эту вещь, {1}, даже в страшной сказке не расскажешь. {0} обижен."),
    ];

    private static readonly string[] OutcomePhrases =
    [
        "принято с благодарностью",   // Accepted
        "принято с восторгом",        // Delighted
        "принято с непониманием",     // Awkward
        "отклонено",                  // Refused
        "сочтено оскорблением",       // Offended
    ];

    private static readonly string[] DiaryTemplates =
    [
        "Подарок для {0}: {1} — {3}.",
        "В {0} отправился дар «{1}»; итог: {3}.",
        "Дар «{1}» жителям {0}: {3}.",
    ];

    private static readonly string[] MediaDelighted =
    [
        "«{2}»: жители {0} в восторге от дара «{1}»",
        "В {0} благодарят чужака за {1} — лента «{2}» набирает обороты",
    ];

    private static readonly string[] MediaAccepted =
    [
        "{0} принял дар: {1} отправился на полку благодарностей — пишут в «{2}»",
        "Хроника «{2}»: чужаки поднесли {1} жителям {0}",
    ];

    private static readonly string[] MediaAwkward =
    [
        "Загадочный дар в {0}: {1} поставил местных в тупик — спорят в «{2}»",
        "«{2}» обсуждает {1}: что с этим делать в {0}?",
    ];

    private static readonly string[] MediaRefused =
    [
        "{0} вернул подарок: {1} оказался не ко двору — обсуждение в «{2}»",
        "Отказ в {0}: почему {1} не приняли — комментарии в «{2}»",
    ];

    private static readonly string[] MediaOffended =
    [
        "Скандал в {0}: {1} назван оскорблением — передовица «{2}»",
        "«{2}»: чужаки рискнули подарить {1} жителям {0} — и пожалели",
    ];

    private static readonly string[] NecklaceMaterials =
    [
        "кости", "речного камня", "обсидиана", "меди", "кристалла", "ракушки",
        "корня", "серебра", "вулканического стекла", "небесного сплава",
    ];

    private static readonly string[] NecklaceEpithets =
    [
        "предков", "тихого очага", "дальней звезды", "первого дождя", "старого вождя",
        "солёного ветра", "молчания Архитектора", "глубокой шахты", "тёплого пепла",
    ];

    private static readonly string[] AncestorNames =
    [
        "Старый Кремень", "Тихая Вода", "Долгий Путь", "Красный Ветер", "Северный Глаз",
        "Третий Смотритель", "Кузнец Без Имени", "Мать Туманов",
    ];

    private static readonly string[] FruitNames =
    [
        "спелых плодов", "диких ягод", "терпких фруктов", "медовых груш",
        "солнечных яблок", "лесных ягод", "сладких стручков",
    ];

    private static readonly string[] HerbNames =
    [
        "горькой полыни", "сонных трав", "душистого корня", "степного чая",
        "лечебных листьев", "жгучей приправы", "прохладного мха",
    ];

    private static readonly string[] CraftNames =
    [
        "резной гребень", "глиняная свистулька", "плетёная корзина", "костяная фигурка",
        "узорчатая ткань", "деревянная чаша", "каменный оберег", "медный колокольчик",
    ];

    private static readonly string[] TotemNames =
    [
        "Хранитель Очага", "Птица Рассвета", "Тихий Зверь", "Долгая Дорога",
        "Свидетель Дождя", "Страж Порога", "Первый Охотник",
    ];

    private static readonly string[] TechNames =
    [
        "тихий двигатель", "водяной фильтр", "орбитальный парус", "аварийный маяк",
        "гильзовый насос", "энергосборщик", "мембранный купол", "акустический зонд",
        "гелиевый конденсатор", "плавучий якорь",
    ];

    private static readonly string[] MapRegions =
    [
        "Северное плато", "Сухой каньон", "Тихая котловина", "Старые раскопки",
        "Красные пески", "Гряда Ветров", "Нижние ярусы", "Облачный пояс",
    ];

    private static readonly string[] MapLandmarks =
    [
        "заброшенный маяк", "ручей у скалы", "старый тотем", "обломок корабля",
        "пещера с кристаллами", "заметная скала", "устье реки", "кратер с рудой",
    ];

    private static readonly string[] Rumors =
    [
        "говорят, у границы системы видели корабль без огней",
        "в соседнем поселении снова спорят о воле Архитектора",
        "караваны скупают воду по двойной цене",
        "в старой шахте нашли странный металл",
        "ночью над планетой видели падающую звезду",
        "местные мастера берут редкоземы за хорошую цену",
        "в туманной долине снова пропал разведчик",
        "на орбите открылся новый док",
    ];

    private static readonly string[] CollectibleProperties =
    [
        "Считается хранителем очага: местные верят, что вещь приносит удачу (данные).",
        "Знак предков: жители {0} видят в нём напоминание о договоре гостеприимства (данные).",
        "Оберег дороги: по преданию, помогает вернуться к {0} (данные).",
        "Память о щедром даре: старейшины упоминают вещь в песнях {0} (данные).",
        "Символ мира: при виде вещи жители {0} вспоминают о дружбе с чужаками (данные).",
        "Талисман странника: местные считают, что вещь хранит от бурь (данные).",
    ];

    private static readonly string[] CollectibleStories =
    [
        "По преданию {0}, эту вещь вынес из {1} предок по имени {3}. С тех пор её надевают в дни {2}.",
        "Знахари {0} утверждают, что вещь сделана из {2} и хранит память о {3}.",
        "Украшение пережило три зимы {1} и сменило нескольких владельцев из {0}, прежде чем попасть к чужаку.",
        "Говорят, {3} вырезал этот знак в честь {2}, чтобы {0} помнил дорогу домой.",
        "Старики {0} рассказывают, что вещь сделана в год великой засухи, когда {1} казалась краем света.",
    ];

    private static readonly string[] RecipientFallbackNames =
    [
        "поселение", "стойбище", "колония", "община",
    ];

    /// <summary>Все категории подарков в порядке каталога.</summary>
    public static IReadOnlyList<GiftCategoryDefinition> Categories => CategoryDefinitions;

    /// <summary>Все виды ответных даров в порядке каталога.</summary>
    public static IReadOnlyList<ReciprocalGiftDefinition> ReciprocalDefinitions => ReciprocalDefinitionEntries;

    /// <summary>Ищет категорию по стабильному идентификатору.</summary>
    /// <param name="id">Идентификатор из <see cref="GiftCategoryDefinition.Id"/>.</param>
    /// <returns>Описание категории или <see langword="null"/>.</returns>
    public static GiftCategoryDefinition? FindCategory(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        for (int i = 0; i < CategoryDefinitions.Length; i++)
        {
            if (string.Equals(CategoryDefinitions[i].Id, id, StringComparison.Ordinal))
            {
                return CategoryDefinitions[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает описание категории по перечислению.</summary>
    /// <param name="category">Категория подарка.</param>
    public static GiftCategoryDefinition GetCategory(GiftCategory category)
    {
        for (int i = 0; i < CategoryDefinitions.Length; i++)
        {
            if (CategoryDefinitions[i].Category == category)
            {
                return CategoryDefinitions[i];
            }
        }

        return CategoryDefinitions[0];
    }

    /// <summary>Возвращает описание вида ответного дара по перечислению.</summary>
    /// <param name="kind">Вид ответного дара.</param>
    public static ReciprocalGiftDefinition GetReciprocalDefinition(ReciprocalGiftKind kind)
    {
        for (int i = 0; i < ReciprocalDefinitionEntries.Length; i++)
        {
            if (ReciprocalDefinitions[i].Kind == kind)
            {
                return ReciprocalDefinitions[i];
            }
        }

        return ReciprocalDefinitions[0];
    }

    /// <summary>Технологическая полоса для уровня развития поселения.</summary>
    /// <param name="techLevel">Технологический уровень.</param>
    public static GiftTechBand TechBandFor(SettlementTechLevel techLevel) => techLevel switch
    {
        SettlementTechLevel.Stone or SettlementTechLevel.Bronze => GiftTechBand.Primitive,
        SettlementTechLevel.Industrial or SettlementTechLevel.Information => GiftTechBand.Developing,
        SettlementTechLevel.Interplanetary or SettlementTechLevel.Stellar => GiftTechBand.Developed,
        SettlementTechLevel.Architect => GiftTechBand.Transcendent,
        _ => GiftTechBand.Primitive,
    };

    /// <summary>Портится ли категория со временем.</summary>
    /// <param name="category">Категория подарка.</param>
    public static bool IsPerishableCategory(GiftCategory category)
        => GetCategory(category).IsPerishable;

    /// <summary>Относится ли категория к «милостыне» для воинственных получателей.</summary>
    /// <param name="category">Категория подарка.</param>
    public static bool IsCharityCategory(GiftCategory category)
        => GetCategory(category).IsCharity;

    /// <summary>Атмосфера, выводимая из биома планеты.</summary>
    /// <param name="biome">Биом планеты.</param>
    public static GiftAtmosphere AtmosphereFor(PlanetType biome) => biome switch
    {
        PlanetType.Oceanic or PlanetType.Jungle => GiftAtmosphere.Breathable,
        PlanetType.Rocky or PlanetType.Desert or PlanetType.Ice => GiftAtmosphere.Thin,
        PlanetType.Volcanic or PlanetType.Toxic or PlanetType.Radioactive => GiftAtmosphere.Toxic,
        PlanetType.Exotic => GiftAtmosphere.Dense,
        PlanetType.GasGiant => GiftAtmosphere.Supercritical,
        _ => GiftAtmosphere.Thin,
    };

    /// <summary>Русское отображаемое имя биома.</summary>
    /// <param name="biome">Биом планеты.</param>
    public static string BiomeDisplayName(PlanetType biome) => biome switch
    {
        PlanetType.Rocky => "каменистая планета",
        PlanetType.GasGiant => "газовый гигант",
        PlanetType.Ice => "ледяная планета",
        PlanetType.Oceanic => "океаническая планета",
        PlanetType.Volcanic => "вулканическая планета",
        PlanetType.Toxic => "токсичная планета",
        PlanetType.Radioactive => "радиоактивная планета",
        PlanetType.Desert => "пустынная планета",
        PlanetType.Jungle => "джунглевая планета",
        PlanetType.Exotic => "экзотическая планета",
        _ => "неизвестный мир",
    };

    /// <summary>Религия по умолчанию для культуры, экономики и типа поселения.</summary>
    /// <param name="culture">Культура поселения.</param>
    /// <param name="economy">Тип экономики.</param>
    /// <param name="kind">Тип поселения.</param>
    /// <param name="techLevel">Технологический уровень.</param>
    public static GiftReligion DefaultReligionFor(
        SettlementCulture culture,
        EconomyType economy,
        SettlementKind kind,
        SettlementTechLevel techLevel)
    {
        if (culture == SettlementCulture.Theocracy || economy == EconomyType.Religious)
        {
            return GiftReligion.Architect;
        }

        if (kind == SettlementKind.Tribal || techLevel <= SettlementTechLevel.Bronze)
        {
            return GiftReligion.Ancestors;
        }

        if (culture == SettlementCulture.Nomadic || economy == EconomyType.Pirate)
        {
            return GiftReligion.Void;
        }

        if (culture == SettlementCulture.Collective)
        {
            return GiftReligion.Sun;
        }

        if (culture is SettlementCulture.Guild or SettlementCulture.Corporate
            || economy is EconomyType.Industrial or EconomyType.Technocratic)
        {
            return GiftReligion.Machine;
        }

        return GiftReligion.None;
    }

    /// <summary>Настроение по умолчанию из базового отношения местных.</summary>
    /// <param name="disposition">Отношение местных.</param>
    public static int MoodFor(SettlementDisposition disposition) => disposition switch
    {
        SettlementDisposition.Friendly => 200,
        SettlementDisposition.Curious => 100,
        SettlementDisposition.Wary => -100,
        SettlementDisposition.Fearful => -250,
        SettlementDisposition.Hostile => -400,
        _ => 0,
    };

    /// <summary>Щедрость по умолчанию из культуры, типа поселения и экономики (0…1000).</summary>
    /// <param name="culture">Культура.</param>
    /// <param name="kind">Тип поселения.</param>
    /// <param name="economy">Экономика.</param>
    public static int GenerosityFor(SettlementCulture culture, SettlementKind kind, EconomyType economy)
    {
        int value = culture switch
        {
            SettlementCulture.Clan => 700,
            SettlementCulture.Guild => 600,
            SettlementCulture.Theocracy => 500,
            SettlementCulture.Corporate => 300,
            SettlementCulture.Collective => 650,
            SettlementCulture.Caste => 350,
            SettlementCulture.Nomadic => 550,
            _ => 500,
        };
        value += kind switch
        {
            SettlementKind.Tribal => 100,
            SettlementKind.DomeHabitat => 20,
            SettlementKind.AsteroidColony => 10,
            SettlementKind.OrbitalColony => -10,
            SettlementKind.ModernCity => -20,
            SettlementKind.SpacerMegacity => -40,
            _ => 0,
        };
        value += economy switch
        {
            EconomyType.Agricultural => 50,
            EconomyType.Religious => 50,
            EconomyType.Industrial => -10,
            EconomyType.Military => -60,
            EconomyType.Pirate => -40,
            _ => 0,
        };
        return Math.Clamp(value, 0, 1000);
    }

    /// <summary>Определяет речевой стиль получателя для шаблонов реакций.</summary>
    /// <param name="recipient">Получатель подарка.</param>
    public static GiftReactionStyle ReactionStyleFor(GiftRecipient recipient)
    {
        ArgumentNullException.ThrowIfNull(recipient);
        if (recipient.Kind == SettlementKind.Tribal || recipient.TechLevel <= SettlementTechLevel.Bronze)
        {
            return GiftReactionStyle.Primitive;
        }

        if (recipient.Economy == EconomyType.Military
            || recipient.Culture == SettlementCulture.Caste
            || recipient.ReactionKind == SettlementReactionKind.MilitaryAlarm)
        {
            return GiftReactionStyle.Warlike;
        }

        if (recipient.Culture == SettlementCulture.Theocracy || recipient.Economy == EconomyType.Religious)
        {
            return GiftReactionStyle.Devout;
        }

        if (recipient.Culture == SettlementCulture.Nomadic || recipient.Economy == EconomyType.Pirate)
        {
            return GiftReactionStyle.Nomad;
        }

        if (recipient.Culture is SettlementCulture.Guild or SettlementCulture.Corporate)
        {
            return GiftReactionStyle.Mercantile;
        }

        return GiftReactionStyle.Developed;
    }

    /// <summary>Можно ли подарить предмет из каталога инвентаря.</summary>
    /// <param name="itemId">Идентификатор предмета в <see cref="ItemDefs"/>.</param>
    public static bool IsGiftableItem(int itemId)
    {
        if (!ItemDefs.TryGet(itemId, out ItemDef? definition) || definition is null)
        {
            return false;
        }

        return definition.Giftable
            && !definition.IsQuestItem
            && definition.Kind != InventoryItemKind.GiftBox;
    }

    /// <summary>Определяет категорию подарка по предмету инвентаря.</summary>
    /// <param name="itemId">Идентификатор предмета в <see cref="ItemDefs"/>.</param>
    public static GiftCategory CategorizeItem(int itemId)
    {
        if (itemId == ItemDefs.WaterId)
        {
            return GiftCategory.Water;
        }

        if (itemId == ItemDefs.PlantFoodId)
        {
            return GiftCategory.Food;
        }

        if (itemId == ItemDefs.PlantsId)
        {
            return GiftCategory.Fruit;
        }

        if (itemId == ItemDefs.WoodId)
        {
            return GiftCategory.Resources;
        }

        if (itemId == ItemDefs.FiberId)
        {
            return GiftCategory.Fabric;
        }

        if (itemId >= 0 && itemId < ItemCatalog.Count)
        {
            Item baseItem = ItemCatalog.GetById(itemId);
            return baseItem.Category switch
            {
                ItemCategory.Weapon => GiftCategory.Weapons,
                ItemCategory.Armor => GiftCategory.Tools,
                ItemCategory.ShipModule => GiftCategory.Tools,
                ItemCategory.Consumable => itemId switch
                {
                    13 => GiftCategory.Resources,
                    14 or 15 => GiftCategory.Food,
                    _ => GiftCategory.Tools,
                },
                ItemCategory.Relic => GiftCategory.Artifacts,
                ItemCategory.QuestItem => GiftCategory.BooksKnowledge,
                _ => GiftCategory.Resources,
            };
        }

        if (ItemDefs.TryGet(itemId, out ItemDef? definition) && definition is not null)
        {
            return definition.Kind switch
            {
                InventoryItemKind.Weapon => GiftCategory.Weapons,
                InventoryItemKind.Armor => GiftCategory.Tools,
                InventoryItemKind.ShipModule => GiftCategory.Tools,
                InventoryItemKind.Multitool => GiftCategory.Tools,
                InventoryItemKind.SuitModule => GiftCategory.Tools,
                InventoryItemKind.Consumable => GiftCategory.Tools,
                InventoryItemKind.Relic => GiftCategory.Artifacts,
                InventoryItemKind.QuestItem => GiftCategory.BooksKnowledge,
                InventoryItemKind.GiftBox => GiftCategory.StrangeItems,
                _ => GiftCategory.Resources,
            };
        }

        return GiftCategory.Resources;
    }

    /// <summary>
    /// Строит реплику реакции получателя из шаблонов каталога.
    /// </summary>
    /// <param name="style">Речевой стиль получателя.</param>
    /// <param name="outcome">Итог вручения.</param>
    /// <param name="recipientName">Имя получателя.</param>
    /// <param name="giftName">Название подарка.</param>
    /// <param name="hash">Детерминированный хеш выбора варианта.</param>
    public static GiftReactionLine BuildReaction(
        GiftReactionStyle style,
        GiftOutcome outcome,
        string recipientName,
        string giftName,
        ulong hash)
    {
        int count = 0;
        for (int i = 0; i < ReactionEntries.Length; i++)
        {
            if (ReactionEntries[i].Style == style && ReactionEntries[i].Outcome == outcome)
            {
                count++;
            }
        }

        if (count == 0)
        {
            style = GiftReactionStyle.Developed;
            for (int i = 0; i < ReactionEntries.Length; i++)
            {
                if (ReactionEntries[i].Style == style && ReactionEntries[i].Outcome == outcome)
                {
                    count++;
                }
            }
        }

        if (count == 0)
        {
            return new GiftReactionLine("житель", DialogueTone.Wary, string.Empty);
        }

        int target = (int)(hash % (ulong)count);
        for (int i = 0; i < ReactionEntries.Length; i++)
        {
            ReactionEntry entry = ReactionEntries[i];
            if (entry.Style != style || entry.Outcome != outcome)
            {
                continue;
            }

            if (target == 0)
            {
                string text = string.Format(
                    CultureInfo.InvariantCulture,
                    entry.Text,
                    ResolveRecipientName(recipientName),
                    GiftItem.NormalizeText(giftName, 120));
                return new GiftReactionLine(entry.SpeakerRole, entry.Tone, text);
            }

            target--;
        }

        ReactionEntry fallback = ReactionEntries[0];
        return new GiftReactionLine(
            fallback.SpeakerRole,
            fallback.Tone,
            string.Format(
                CultureInfo.InvariantCulture,
                fallback.Text,
                ResolveRecipientName(recipientName),
                GiftItem.NormalizeText(giftName, 120)));
    }

    /// <summary>Строит запись дневника о вручении подарка (данные, без сохранения в дневник).</summary>
    /// <param name="outcome">Итог вручения.</param>
    /// <param name="recipientName">Имя получателя.</param>
    /// <param name="giftName">Название подарка.</param>
    /// <param name="hash">Детерминированный хеш выбора шаблона.</param>
    public static string BuildDiaryEntry(
        GiftOutcome outcome,
        string recipientName,
        string giftName,
        ulong hash)
    {
        string template = DiaryTemplates[(int)(hash % (ulong)DiaryTemplates.Length)];
        return string.Format(
            CultureInfo.InvariantCulture,
            template,
            ResolveRecipientName(recipientName),
            GiftItem.NormalizeText(giftName, 120),
            "местные новости",
            OutcomePhrase(outcome));
    }

    /// <summary>Строит заголовок локального СМИ о вручении подарка (данные, без публикации).</summary>
    /// <param name="outcome">Итог вручения.</param>
    /// <param name="recipientName">Имя получателя.</param>
    /// <param name="giftName">Название подарка.</param>
    /// <param name="socialNetworkName">Название локальной соцсети/издания.</param>
    /// <param name="hash">Детерминированный хеш выбора шаблона.</param>
    public static string BuildMediaHeadline(
        GiftOutcome outcome,
        string recipientName,
        string giftName,
        string? socialNetworkName,
        ulong hash)
    {
        string[] templates = outcome switch
        {
            GiftOutcome.Delighted => MediaDelighted,
            GiftOutcome.Accepted => MediaAccepted,
            GiftOutcome.Awkward => MediaAwkward,
            GiftOutcome.Refused => MediaRefused,
            GiftOutcome.Offended => MediaOffended,
            _ => MediaAccepted,
        };
        string template = templates[(int)(hash % (ulong)templates.Length)];
        string network = string.IsNullOrWhiteSpace(socialNetworkName)
            ? "местные новости"
            : GiftItem.NormalizeText(socialNetworkName, 120);
        return string.Format(
            CultureInfo.InvariantCulture,
            template,
            ResolveRecipientName(recipientName),
            GiftItem.NormalizeText(giftName, 120),
            network,
            OutcomePhrase(outcome));
    }

    /// <summary>Фраза итога для дневника и СМИ.</summary>
    /// <param name="outcome">Итог вручения.</param>
    public static string OutcomePhrase(GiftOutcome outcome)
    {
        int index = (int)outcome;
        if (index < 0 || index >= OutcomePhrases.Length)
        {
            return OutcomePhrases[0];
        }

        return OutcomePhrases[index];
    }

    /// <summary>
    /// Проверяет целостность каталогов (уникальность, диапазоны, наличие шаблонов и словарей).
    /// </summary>
    /// <returns>Список ошибок; пустой список — каталог корректен.</returns>
    public static IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        foreach (GiftCategory category in Enum.GetValues<GiftCategory>())
        {
            int matches = 0;
            for (int i = 0; i < CategoryDefinitions.Length; i++)
            {
                GiftCategoryDefinition definition = CategoryDefinitions[i];
                if (definition.Category != category)
                {
                    continue;
                }

                matches++;
                if (string.IsNullOrWhiteSpace(definition.Id) || string.IsNullOrWhiteSpace(definition.DisplayName))
                {
                    errors.Add($"Категория {category}: пустой id или имя.");
                }

                if (definition.PrimitiveAppeal < 0 || definition.PrimitiveAppeal > 1000
                    || definition.DevelopingAppeal < 0 || definition.DevelopingAppeal > 1000
                    || definition.DevelopedAppeal < 0 || definition.DevelopedAppeal > 1000
                    || definition.TranscendentAppeal < 0 || definition.TranscendentAppeal > 1000)
                {
                    errors.Add($"Категория {category}: привлекательность вне 0..1000.");
                }
            }

            if (matches != 1)
            {
                errors.Add($"Категория {category}: записей в каталоге {matches}, ожидалась 1.");
            }
        }

        foreach (ReciprocalGiftKind kind in Enum.GetValues<ReciprocalGiftKind>())
        {
            int matches = 0;
            for (int i = 0; i < ReciprocalDefinitionEntries.Length; i++)
            {
                ReciprocalGiftDefinition definition = ReciprocalDefinitionEntries[i];
                if (definition.Kind != kind)
                {
                    continue;
                }

                matches++;
                if (definition.BaseValueCredits <= 0)
                {
                    errors.Add($"Ответный дар {kind}: неположительная базовая ценность.");
                }

                if (definition.BaseWeights.Count != 4)
                {
                    errors.Add($"Ответный дар {kind}: нужно 4 веса по полосам.");
                }
                else
                {
                    for (int w = 0; w < definition.BaseWeights.Count; w++)
                    {
                        if (definition.BaseWeights[w] < 0)
                        {
                            errors.Add($"Ответный дар {kind}: отрицательный вес.");
                        }
                    }
                }
            }

            if (matches != 1)
            {
                errors.Add($"Ответный дар {kind}: записей в каталоге {matches}, ожидалась 1.");
            }
        }

        foreach (GiftReactionStyle style in Enum.GetValues<GiftReactionStyle>())
        {
            foreach (GiftOutcome outcome in Enum.GetValues<GiftOutcome>())
            {
                int count = 0;
                for (int i = 0; i < ReactionEntries.Length; i++)
                {
                    ReactionEntry entry = ReactionEntries[i];
                    if (entry.Style != style || entry.Outcome != outcome)
                    {
                        continue;
                    }

                    count++;
                    if (string.IsNullOrWhiteSpace(entry.Text)
                        || string.IsNullOrWhiteSpace(entry.SpeakerRole)
                        || !entry.Text.Contains("{0}", StringComparison.Ordinal)
                        || !entry.Text.Contains("{1}", StringComparison.Ordinal))
                    {
                        errors.Add($"Реакция {style}/{outcome}: некорректный шаблон.");
                    }
                }

                if (count == 0)
                {
                    errors.Add($"Реакция {style}/{outcome}: нет ни одного шаблона.");
                }
            }
        }

        if (DiaryTemplates.Length == 0 || MediaDelighted.Length == 0 || MediaAccepted.Length == 0
            || MediaAwkward.Length == 0 || MediaRefused.Length == 0 || MediaOffended.Length == 0)
        {
            errors.Add("Пустые шаблоны дневника или СМИ.");
        }

        if (NecklaceMaterials.Length == 0 || NecklaceEpithets.Length == 0 || AncestorNames.Length == 0
            || FruitNames.Length == 0 || HerbNames.Length == 0 || CraftNames.Length == 0
            || TotemNames.Length == 0 || TechNames.Length == 0 || MapRegions.Length == 0
            || MapLandmarks.Length == 0 || Rumors.Length == 0 || CollectibleProperties.Length == 0
            || CollectibleStories.Length == 0)
        {
            errors.Add("Пустой процедурный словарь имён/историй.");
        }

        return errors;
    }

    internal static string ResolveRecipientName(string? name)
    {
        return string.IsNullOrWhiteSpace(name)
            ? RecipientFallbackNames[0]
            : GiftItem.NormalizeText(name, 120);
    }

    internal static string PickNecklaceMaterial(DeterministicRandom random)
        => NecklaceMaterials[random.NextInt(NecklaceMaterials.Length)];

    internal static string PickNecklaceEpithet(DeterministicRandom random)
        => NecklaceEpithets[random.NextInt(NecklaceEpithets.Length)];

    internal static string PickAncestorName(DeterministicRandom random)
        => AncestorNames[random.NextInt(AncestorNames.Length)];

    internal static string PickFruitName(DeterministicRandom random)
        => FruitNames[random.NextInt(FruitNames.Length)];

    internal static string PickHerbName(DeterministicRandom random)
        => HerbNames[random.NextInt(HerbNames.Length)];

    internal static string PickCraftName(DeterministicRandom random)
        => CraftNames[random.NextInt(CraftNames.Length)];

    internal static string PickTotemName(DeterministicRandom random)
        => TotemNames[random.NextInt(TotemNames.Length)];

    internal static string PickTechName(DeterministicRandom random)
        => TechNames[random.NextInt(TechNames.Length)];

    internal static string PickMapRegion(DeterministicRandom random)
        => MapRegions[random.NextInt(MapRegions.Length)];

    internal static string PickMapLandmark(DeterministicRandom random)
        => MapLandmarks[random.NextInt(MapLandmarks.Length)];

    internal static string PickRumor(DeterministicRandom random)
        => Rumors[random.NextInt(Rumors.Length)];

    internal static string PickCollectibleProperty(DeterministicRandom random, string recipientName)
    {
        string template = CollectibleProperties[random.NextInt(CollectibleProperties.Length)];
        return string.Format(
            CultureInfo.InvariantCulture,
            template,
            ResolveRecipientName(recipientName));
    }

    internal static string PickCollectibleStory(
        DeterministicRandom random,
        GiftRecipient recipient,
        string material,
        string epithet)
    {
        string template = CollectibleStories[random.NextInt(CollectibleStories.Length)];
        string ancestor = PickAncestorName(random);
        return string.Format(
            CultureInfo.InvariantCulture,
            template,
            ResolveRecipientName(recipient.Name),
            BiomeDisplayName(recipient.Biome),
            epithet,
            ancestor,
            material);
    }

    internal static bool TryPickRecipe(DeterministicRandom random, out string recipeId, out string displayName)
    {
        IReadOnlyList<CookingRecipe> recipes = CookingRecipeCatalog.All;
        if (recipes.Count == 0)
        {
            recipeId = string.Empty;
            displayName = string.Empty;
            return false;
        }

        CookingRecipe recipe = recipes[random.NextInt(recipes.Count)];
        recipeId = recipe.Id;
        displayName = recipe.DisplayName;
        return true;
    }
}
