using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Interaction.MicroInteractions;

/// <summary>
/// Детерминированный каталог «полезных мелочей» для трёх контекстов: станция, корабль и
/// поверхность планеты.
/// </summary>
/// <remarks>
/// <para>
/// Порядок записей фиксирован и является вторичным ключом выбора подсказки при равной дистанции.
/// Каталог — чистое правило мира: он не хранит состояние и не зависит от сида. Для тестов можно
/// создать собственный экземпляр с намеренно битыми записями.
/// </para>
/// <para>
/// Все 25 взаимодействий — presentation/локальная сессия: они не трогают тик симуляции, снимок
/// и digest, не меняют сцены и не телепортируют игрока.
/// </para>
/// </remarks>
public sealed class MicroInteractionCatalog
{
    private static readonly MicroInteractionDefinition[] DefaultDefinitions =
    {
        // ------------------------------ Станция ------------------------------
        Define(
            "station.knock_airlock",
            MicroInteractionContext.Station,
            MicroInteractionTriggerKind.Knock,
            MicroInteractionFrequency.OncePerVisit,
            0,
            2.5,
            "Шлюз 3",
            "Постучать по шлюзу",
            "Шлюз отвечает: «Занято. Стучите в следующей смене».",
            new MicroInteractionReward(MicroRewardKind.Social, 1, "social:airlock-knock", "шлюз запомнил ваш стук"),
            "Изнутри кто-то постучал в ответ. Ровно дважды.",
            "Табличка: «Не стучать. Особенно если стучит в ответ».",
            "Эхо ушло в вентиляцию и не вернулось."),
        Define(
            "station.coffee_vendor",
            MicroInteractionContext.Station,
            MicroInteractionTriggerKind.Interact,
            MicroInteractionFrequency.Repeatable,
            90,
            2.0,
            "Кофейный автомат",
            "Нажать «как в Архитекторе»",
            "Автомат выдаёт стакан. Пахнет вечностью и немного тосолом.",
            new MicroInteractionReward(MicroRewardKind.Consumable, 1, "item:coffee-architect", "стакан «как в Архитекторе»"),
            "Три кнопки: «крепкий», «кислый», «как в Архитекторе». Четвёртая спрятана.",
            "Пустой автомат ехидно предлагает воду из-под крана.",
            "Кофе бодрит. Что именно — наука умалчивает."),
        Define(
            "station.bench_sit",
            MicroInteractionContext.Station,
            MicroInteractionTriggerKind.Sit,
            MicroInteractionFrequency.Repeatable,
            120,
            1.8,
            "Скамейка ожидания",
            "Присесть на скамейку",
            "Спинка помнит больше пилотов, чем хотелось бы.",
            new MicroInteractionReward(MicroRewardKind.Mood, 2, "mood:bench-rest", "минута покоя в зале ожидания"),
            "На спинке выцарапано: «Здесь сидел пилот. И ещё один. И ещё…»",
            "Сидеть можно. Ждать — не обязательно.",
            "Скамейка слегка тёплая. Лучше не думать, почему."),
        Define(
            "station.light_switch",
            MicroInteractionContext.Station,
            MicroInteractionTriggerKind.Interact,
            MicroInteractionFrequency.Repeatable,
            8,
            2.2,
            "Выключатель зала",
            "Щёлкнуть выключателем",
            "Свет мигнул. Где-то в техкоридоре кто-то вздохнул.",
            MicroInteractionReward.None,
            "Щелчок. Тишина. Через секунду свет возвращается сам.",
            "Над выключателем наклейка: «Не трогать. Проверено. Дважды».",
            "Лампа мигнула азбукой Морзе. Кажется, это было «хватит»."),
        Define(
            "station.graffiti",
            MicroInteractionContext.Station,
            MicroInteractionTriggerKind.Interact,
            MicroInteractionFrequency.OneShot,
            0,
            2.0,
            "Стена в техкоридоре",
            "Дописать на стене",
            "Теперь на стене есть ваша подпись. Сектанты будут спорить о её смысле.",
            new MicroInteractionReward(MicroRewardKind.Cosmetic, 1, "cosmetic:sticker-wall-autograph", "подпись на стене техкоридора"),
            "Кто-то уже написал «Архитектор был здесь». Вы дописали: «и ещё раз».",
            "Баллончик нашёлся сам. Как и все неприятности.",
            "Теперь это не вандализм, а культурное наследие."),
        Define(
            "station.archive_terminal",
            MicroInteractionContext.Station,
            MicroInteractionTriggerKind.Interact,
            MicroInteractionFrequency.Repeatable,
            60,
            2.0,
            "Архивный терминал",
            "Запросить «что я пропустил»",
            "Терминал: «Пока вас не было — ничего не взорвалось. Это уже новость».",
            new MicroInteractionReward(MicroRewardKind.Insight, 1, "insight:archive-recap", "сводка последних событий станции"),
            "Три последних события станции. Два скучных, одно подозрительное.",
            "Терминал печатает медленно, как будто ему всё равно.",
            "В архиве кто-то оставил закладку «читать перед сменой»."),
        Define(
            "station.lost_sock",
            MicroInteractionContext.Station,
            MicroInteractionTriggerKind.Interact,
            MicroInteractionFrequency.OneShot,
            0,
            1.5,
            "Потерянный носок",
            "Поднять носок",
            "Носок тёплый. Чей — история умалчивает.",
            new MicroInteractionReward(MicroRewardKind.Cosmetic, 1, "cosmetic:lucky-sock", "счастливый носок в кармане"),
            "Под скамейкой лежал носок. Второй не нашли даже под сканером.",
            "Носок смотрит на вас с надеждой. Или вам кажется.",
            "На носке вышита буква «А». Наверное, «Архитектор»."),
        Define(
            "station.chair_spin",
            MicroInteractionContext.Station,
            MicroInteractionTriggerKind.Interact,
            MicroInteractionFrequency.Repeatable,
            15,
            1.6,
            "Кресло клерка",
            "Крутануть кресло",
            "Кресло сделало два оборота и осуждающе скрипнуло.",
            new MicroInteractionReward(MicroRewardKind.Social, 1, "social:chair-spin", "клерк сделал вид, что не заметил"),
            "Кресло скрипнуло на ноте, которую не берёт ни один синтезатор.",
            "Клерк поднял бровь. Кресло — нет, у него нет бровей.",
            "В кресле стало на один оборот больше смысла."),
        Define(
            "station.plant_water",
            MicroInteractionContext.Station,
            MicroInteractionTriggerKind.Interact,
            MicroInteractionFrequency.Repeatable,
            240,
            1.8,
            "Растение в буфете",
            "Полить растение",
            "Растение довольно шелестит. Бармен делает вид, что не заметил.",
            new MicroInteractionReward(MicroRewardKind.Mood, 1, "mood:plant-watered", "растение в буфете стало чуть зеленее"),
            "Растение называется «Архитекторова радость». Поливать раз в смену.",
            "Листья дрогнули. Кажется, это было «спасибо».",
            "Бармен говорит, что растение здесь ещё до станции. Растение не спорит."),

        // ------------------------------ Корабль ------------------------------
        Define(
            "ship.mug_holder",
            MicroInteractionContext.Ship,
            MicroInteractionTriggerKind.Interact,
            MicroInteractionFrequency.Repeatable,
            30,
            1.6,
            "Кружка в подстаканнике",
            "Поправить кружку",
            "Кружка дрожит в такт манёврам. Пятно на панели уже стало частью интерьера.",
            new MicroInteractionReward(MicroRewardKind.Cosmetic, 1, "cosmetic:coffee-stain", "кофейное пятно на панели"),
            "На ровном ходу кружка парит. На манёврах — дребезжит и мстит.",
            "Пятно от кофе не оттирается. Теперь это декор.",
            "Кружка полна на две трети. Или на одну треть. Зависит от тяги."),
        Define(
            "ship.window_gaze",
            MicroInteractionContext.Ship,
            MicroInteractionTriggerKind.Gaze,
            MicroInteractionFrequency.Repeatable,
            45,
            3.0,
            "Иллюминатор",
            "Посмотреть в иллюминатор",
            "За окном — пустота. Красивая. Немного чужая.",
            new MicroInteractionReward(MicroRewardKind.Insight, 1, "insight:window-view", "честный вид за бортом"),
            "За окном — то, что вы реально видите. Без художественных прикрас.",
            "Звёзды молчат. Им платят не за разговоры.",
            "Если фон не совпал с позицией — за окном технический вакуум."),
        Define(
            "ship.engine_check",
            MicroInteractionContext.Ship,
            MicroInteractionTriggerKind.Interact,
            MicroInteractionFrequency.Repeatable,
            60,
            1.8,
            "Пульт инженера",
            "Проверить всё",
            "Инженер: «Всё в порядке. То есть — пока».",
            new MicroInteractionReward(MicroRewardKind.Insight, 1, "insight:engine-check", "три строки диагностики корабля"),
            "Корпус — цел. Топливо — есть. Кислород — дышится. Пока.",
            "Диагностика из трёх строк. Четвёртая всегда «спросите инженера».",
            "Инженер довольно кивает. Это тревожный знак."),
        Define(
            "ship.bunk_tidy",
            MicroInteractionContext.Ship,
            MicroInteractionTriggerKind.Interact,
            MicroInteractionFrequency.Repeatable,
            120,
            2.0,
            "Кубрик",
            "Прибрать вещи",
            "Койка стала на один носок уютнее.",
            new MicroInteractionReward(MicroRewardKind.Mood, 2, "mood:bunk-tidy", "уют в кубрике"),
            "Под койкой нашёлся носок. Вопрос «чей» остаётся открытым.",
            "Вещи разложены. Через рейс они снова разложатся сами.",
            "Койка заправлена. Фанат Архитектора одобрительно хмыкает из динамика."),
        Define(
            "ship.hull_sticker",
            MicroInteractionContext.Ship,
            MicroInteractionTriggerKind.Interact,
            MicroInteractionFrequency.OneShot,
            0,
            2.0,
            "Рамка кокпита",
            "Приклеить наклейку",
            "Наклейка «Я пережил Каскадёр». Паника при прыжке уважительно молчит.",
            new MicroInteractionReward(MicroRewardKind.Cosmetic, 1, "cosmetic:sticker-cascade", "наклейка «Я пережил Каскадёр»"),
            "Наклейка легла ровно. Почти. На борту теперь есть история.",
            "Сначала царапина, потом наклейка. Так и пишется биография корабля.",
            "Наклейка обещает удачу. Проверять — в следующем прыжке."),
        Define(
            "ship.airlock_bell",
            MicroInteractionContext.Ship,
            MicroInteractionTriggerKind.Knock,
            MicroInteractionFrequency.Repeatable,
            10,
            2.0,
            "Дверной звонок шлюза",
            "Позвонить в шлюз",
            "Шлюз: «Снова вы. Спасибо, что не пришлось выламывать».",
            new MicroInteractionReward(MicroRewardKind.Social, 1, "social:airlock-bell", "шлюз поприветствовал вас по имени"),
            "Шлюз узнаёт пилота и выдаёт короткую реплику.",
            "Дверной звонок звучит как вопрос. Шлюз отвечает как мог.",
            "Шлюз 3 снова открыт. Спасибо, что не пришлось выламывать."),
        Define(
            "ship.manual_shelf",
            MicroInteractionContext.Ship,
            MicroInteractionTriggerKind.Interact,
            MicroInteractionFrequency.Repeatable,
            300,
            1.8,
            "Полка мануалов",
            "Открыть памятку",
            "Памятка: «Как не оскорбить племя за 10 подарков». Закладка на главе 9.",
            new MicroInteractionReward(MicroRewardKind.Insight, 1, "insight:manual-shelf", "нужная статья путеводителя"),
            "Три книжки-памятки: управление, «Каскадёр», этикет племён.",
            "Книга открылась сама. На той самой странице.",
            "На форзаце карандашом: «Читать до посадки, а не после»."),
        Define(
            "ship.cargo_terminal",
            MicroInteractionContext.Ship,
            MicroInteractionTriggerKind.Interact,
            MicroInteractionFrequency.Repeatable,
            90,
            1.8,
            "Терминал трюма",
            "Спросить «что с этим делать»",
            "Терминал: «В системе X за это дают больше. Врут, но иногда».",
            new MicroInteractionReward(MicroRewardKind.Insight, 1, "insight:cargo-terminal", "подсказка, куда деть груз"),
            "По слухам, в соседней системе за это дают больше.",
            "Терминал советует подарить это племени. Или разобрать. Или продать.",
            "Одна строка пользы, две строки сомнений — фирменный стиль."),

        // ------------------------------ Поверхность ------------------------------
        Define(
            "surface.walkaround",
            MicroInteractionContext.Surface,
            MicroInteractionTriggerKind.Interact,
            MicroInteractionFrequency.OncePerVisit,
            0,
            4.0,
            "Корпус корабля",
            "Обойти корабль снаружи",
            "На борту нацарапано: «Здесь был Архитектор. Или метеорит».",
            new MicroInteractionReward(MicroRewardKind.Cosmetic, 1, "cosmetic:sticker-meteor-autograph", "автограф метеорита на борту"),
            "Царапины, наклейки и следы посадки. У каждой — своя история.",
            "На обшивке — вмятина в форме Архитектора. Наверное, совпадение.",
            "Корабль стоит там, где вы его оставили. В отличие от самоуважения."),
        Define(
            "surface.cat",
            MicroInteractionContext.Surface,
            MicroInteractionTriggerKind.Interact,
            MicroInteractionFrequency.Repeatable,
            60,
            1.8,
            "Местный кот",
            "Погладить кота",
            "Кот мурчит на частоте, которую не любит ни один сканер.",
            new MicroInteractionReward(MicroRewardKind.Social, 1, "social:cat-purr", "кот урчит на сканерной частоте"),
            "Кот пришёл сам. Значит, на планете всё не так плохо.",
            "Кот щурится. Это высшая форма доверия в этой системе.",
            "Шерсть кота пахнет дождём и чужим обедом."),
        Define(
            "surface.thermos_tea",
            MicroInteractionContext.Surface,
            MicroInteractionTriggerKind.Interact,
            MicroInteractionFrequency.Repeatable,
            180,
            1.6,
            "Походный термос",
            "Заварить чай",
            "Чай на безвоздушной планете. Стоит каждого кредита.",
            new MicroInteractionReward(MicroRewardKind.Consumable, 1, "item:tea-thermos", "кружка походного чая"),
            "Термос, кружка, немного тепла. В скафандре — неудобно, но тепло.",
            "Чай пахнет домом. Дом далеко. Чай — здесь.",
            "Пар поднимается в небо. Небо не замечает."),
        Define(
            "surface.tracks",
            MicroInteractionContext.Surface,
            MicroInteractionTriggerKind.Gaze,
            MicroInteractionFrequency.Repeatable,
            120,
            3.5,
            "Следы на грунте",
            "Рассмотреть следы",
            "Следы ведут к пещере. И обратно. Причём обратно — свежее.",
            new MicroInteractionReward(MicroRewardKind.Insight, 1, "insight:surface-tracks", "направление к интересному месту"),
            "Кто-то прошёл здесь до вас. И, судя по всему, недавно.",
            "Отпечатки ровные. Этот кто-то точно умеет ходить.",
            "Следы ведут к пещере. В пещере темно и кто-то есть."),
        Define(
            "surface.storm_shelter",
            MicroInteractionContext.Surface,
            MicroInteractionTriggerKind.Proximity,
            MicroInteractionFrequency.Repeatable,
            300,
            3.0,
            "Укрытие от бури",
            "Переждать бурю",
            "Руина не против. Наверное.",
            new MicroInteractionReward(MicroRewardKind.Mood, 1, "mood:storm-shelter", "буря переждана под защитой руины"),
            "За стеной воет буря. Здесь — почти тихо.",
            "Кислорода уходит меньше. Настроение — не измеряется, но стало лучше.",
            "Руина не против. Наверное."),
        Define(
            "surface.sapling",
            MicroInteractionContext.Surface,
            MicroInteractionTriggerKind.Interact,
            MicroInteractionFrequency.Repeatable,
            240,
            1.6,
            "Росток у камня",
            "Полить росток",
            "Росток благодарно выпрямился. Оазис стал на пару литров ближе.",
            new MicroInteractionReward(MicroRewardKind.Cosmetic, 1, "cosmetic:sapling-sprout", "первый росток у камня"),
            "Росток пробился сквозь песок. Упрямства ему не занимать.",
            "Несколько капель — и листья стали чуть зеленее.",
            "Когда-нибудь здесь будет оазис. Может быть, при вашей жизни."),
        Define(
            "surface.kick_rock",
            MicroInteractionContext.Surface,
            MicroInteractionTriggerKind.Interact,
            MicroInteractionFrequency.Repeatable,
            20,
            1.8,
            "Камень",
            "Пнуть камень",
            "Камень улетел. Обиды не затаил — в отличие от геолога.",
            MicroInteractionReward.None,
            "Камень обычный. Для планеты — типичный. Для вас — уже знакомый.",
            "Пыль осела. Камень остался. Геолог в душе — тоже.",
            "Лучше бы это была руда. Но нет, это камень."),
        Define(
            "surface.hull_knock",
            MicroInteractionContext.Surface,
            MicroInteractionTriggerKind.Knock,
            MicroInteractionFrequency.Repeatable,
            30,
            3.0,
            "Корпус «Утренней Звезды»",
            "Постучать по корпусу",
            "Корпус отвечает глухо и надёжно. Пока.",
            new MicroInteractionReward(MicroRewardKind.Social, 1, "social:hull-knock", "корабль отозвался гулом"),
            "Гул уходит в обшивку и возвращается спокойствием.",
            "Корабль молчит. Но как-то по-дружески.",
            "Стук снаружи — единственный способ сказать кораблю «спасибо»."),
    };

    private readonly MicroInteractionDefinition[] _items;
    private readonly Dictionary<string, int> _indexById;
    private readonly Dictionary<MicroInteractionContext, MicroInteractionDefinition[]> _byContext;

    /// <summary>Каталог по умолчанию (25 взаимодействий, фиксированный порядок).</summary>
    public static MicroInteractionCatalog Default { get; } = new(DefaultDefinitions);

    /// <summary>Создаёт каталог из набора определений (порядок сохраняется).</summary>
    /// <param name="items">Определения; копируются в массив.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="items"/> равен <see langword="null"/>.</exception>
    public MicroInteractionCatalog(IEnumerable<MicroInteractionDefinition> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var list = new List<MicroInteractionDefinition>();
        foreach (MicroInteractionDefinition item in items)
        {
            if (item is not null)
            {
                list.Add(item);
            }
        }

        _items = list.ToArray();
        _indexById = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < _items.Length; i++)
        {
            string id = _items[i].Id ?? string.Empty;
            if (id.Length > 0 && !_indexById.ContainsKey(id))
            {
                _indexById.Add(id, i);
            }
        }

        _byContext = new Dictionary<MicroInteractionContext, MicroInteractionDefinition[]>();
        foreach (MicroInteractionContext context in Enum.GetValues<MicroInteractionContext>())
        {
            var filtered = new List<MicroInteractionDefinition>();
            for (int i = 0; i < _items.Length; i++)
            {
                if (_items[i].Context == context)
                {
                    filtered.Add(_items[i]);
                }
            }

            _byContext[context] = filtered.ToArray();
        }
    }

    /// <summary>Все определения в порядке объявления.</summary>
    public IReadOnlyList<MicroInteractionDefinition> Items => _items;

    /// <summary>Число взаимодействий в каталоге.</summary>
    public int Count => _items.Length;

    /// <summary>Находит определение по стабильному id (ординарное сравнение, без культуры).</summary>
    /// <param name="id">Идентификатор или <see langword="null"/>.</param>
    /// <returns>Определение или <see langword="null"/>.</returns>
    public MicroInteractionDefinition? Find(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        return _indexById.TryGetValue(id, out int index) ? _items[index] : null;
    }

    /// <summary>Возвращает позицию определения в каталоге (для стабильного тай-брейка) или −1.</summary>
    /// <param name="id">Идентификатор.</param>
    public int IndexOf(string? id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return -1;
        }

        return _indexById.TryGetValue(id, out int index) ? index : -1;
    }

    /// <summary>Определения одного контекста в порядке каталога.</summary>
    /// <param name="context">Контекст.</param>
    public IReadOnlyList<MicroInteractionDefinition> ByContext(MicroInteractionContext context)
    {
        return _byContext.TryGetValue(context, out MicroInteractionDefinition[]? items)
            ? items
            : Array.Empty<MicroInteractionDefinition>();
    }

    /// <summary>Проверяет весь каталог: поля записей и уникальность идентификаторов.</summary>
    /// <returns>Список проблем; пустой — каталог корректен.</returns>
    public IReadOnlyList<string> Validate()
    {
        var problems = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < _items.Length; i++)
        {
            MicroInteractionDefinition item = _items[i];
            item.Validate(problems);
            if (!string.IsNullOrEmpty(item.Id) && !seen.Add(item.Id))
            {
                problems.Add("дублирующийся id: " + item.Id);
            }
        }

        return problems;
    }

    private static MicroInteractionDefinition Define(
        string id,
        MicroInteractionContext context,
        MicroInteractionTriggerKind trigger,
        MicroInteractionFrequency frequency,
        int cooldownSeconds,
        double radiusMeters,
        string title,
        string actionText,
        string resultText,
        MicroInteractionReward reward,
        params string[] flavorLines)
    {
        return new MicroInteractionDefinition
        {
            Id = id,
            Context = context,
            Trigger = trigger,
            Frequency = frequency,
            CooldownSeconds = cooldownSeconds,
            UseRadiusMeters = radiusMeters,
            Title = title,
            ActionText = actionText,
            ResultText = resultText,
            FlavorLines = flavorLines,
            Reward = reward,
        };
    }
}