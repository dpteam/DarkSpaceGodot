using System;
using System.Collections.Generic;
using System.IO;

namespace DarkSpace.Core.Wonders;

/// <summary>
/// Кураторский каталог маленьких чудес: 20 детерминированных наблюдений и точек интереса
/// в космосе, на станции и на поверхности.
/// </summary>
/// <remarks>
/// <para>
/// Каталог — чистые данные без движка, случайных значений и обращений к часам. Идентификаторы
/// (<see cref="SmallWonderDefinition.Id"/>) стабильны и используются как ключи журнала и JSON;
/// каталожные номера (<see cref="SmallWonderDefinition.CatalogId"/>) совпадают с дизайн-каталогом
/// <c>docs/small-wonders-ideas.md</c>.
/// </para>
/// <para>
/// Веса редкости: обычная — <see cref="CommonWeight"/>, необычная — <see cref="UncommonWeight"/>,
/// редкая — <see cref="RareWeight"/>, легендарная — <see cref="LegendaryWeight"/>. Числа подобраны так,
/// чтобы редкое чудо оставалось событием, а не ожиданием.
/// </para>
/// </remarks>
public static class SmallWonderCatalog
{
    /// <summary>Вес обычного чуда при взвешенном выборе.</summary>
    public const int CommonWeight = 60;

    /// <summary>Вес необычного чуда при взвешенном выборе.</summary>
    public const int UncommonWeight = 28;

    /// <summary>Вес редкого чуда при взвешенном выборе.</summary>
    public const int RareWeight = 11;

    /// <summary>Вес легендарного чуда при взвешенном выборе.</summary>
    public const int LegendaryWeight = 3;

    /// <summary>Ожидаемое минимальное число чудес в каталоге (защита от случайной потери контента).</summary>
    public const int MinCatalogSize = 15;

    /// <summary>Максимальное число чудес в каталоге.</summary>
    public const int MaxCatalogSize = 25;

    private static readonly IReadOnlyList<SmallWonderDefinition> SpaceValue = BuildSpace();
    private static readonly IReadOnlyList<SmallWonderDefinition> StationValue = BuildStation();
    private static readonly IReadOnlyList<SmallWonderDefinition> SurfaceValue = BuildSurface();
    private static readonly IReadOnlyList<SmallWonderDefinition> AllValue = BuildAll();
    private static readonly IReadOnlyDictionary<string, SmallWonderDefinition> ByIdValue = BuildIndex();

    /// <summary>Все чудеса каталога в порядке: космос, станция, поверхность.</summary>
    public static IReadOnlyList<SmallWonderDefinition> All => AllValue;

    /// <summary>Чудеса космоса и орбиты.</summary>
    public static IReadOnlyList<SmallWonderDefinition> Space => SpaceValue;

    /// <summary>Чудеса станции и хаба.</summary>
    public static IReadOnlyList<SmallWonderDefinition> Station => StationValue;

    /// <summary>Чудеса поверхности и вылазки.</summary>
    public static IReadOnlyList<SmallWonderDefinition> Surface => SurfaceValue;

    /// <summary>Общее число чудес в каталоге.</summary>
    public static int TotalCount => AllValue.Count;

    /// <summary>Индекс чудес по стабильному идентификатору (ordinal).</summary>
    public static IReadOnlyDictionary<string, SmallWonderDefinition> ById => ByIdValue;

    /// <summary>Возвращает вес редкости для взвешенного выбора.</summary>
    /// <param name="rarity">Редкость чуда.</param>
    /// <returns>Положительный вес.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если редкость неизвестна.</exception>
    public static int WeightOf(SmallWonderRarity rarity) => rarity switch
    {
        SmallWonderRarity.Common => CommonWeight,
        SmallWonderRarity.Uncommon => UncommonWeight,
        SmallWonderRarity.Rare => RareWeight,
        SmallWonderRarity.Legendary => LegendaryWeight,
        _ => throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "Неизвестная редкость маленького чуда."),
    };

    /// <summary>Возвращает чудеса выбранного пространства.</summary>
    /// <param name="realm">Пространство.</param>
    /// <returns>Список чудес в порядке каталога.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если пространство неизвестно.</exception>
    public static IReadOnlyList<SmallWonderDefinition> ByRealm(SmallWonderRealm realm) => realm switch
    {
        SmallWonderRealm.Space => SpaceValue,
        SmallWonderRealm.Station => StationValue,
        SmallWonderRealm.Surface => SurfaceValue,
        _ => throw new ArgumentOutOfRangeException(nameof(realm), realm, "Неизвестное пространство маленького чуда."),
    };

    /// <summary>Находит чудо по стабильному идентификатору.</summary>
    /// <param name="id">Идентификатор чуда.</param>
    /// <returns>Описание или <see langword="null"/>, если чудо не найдено.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public static SmallWonderDefinition? Find(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return ByIdValue.TryGetValue(id, out SmallWonderDefinition? definition) ? definition : null;
    }

    /// <summary>
    /// Сериализует каталог в детерминированный JSON (компактный, инвариантная культура).
    /// </summary>
    /// <returns>JSON-массив описаний чудес в порядке каталога.</returns>
    public static string ExportJson() => SmallWonderJson.SerializeCatalog(AllValue);

    /// <summary>
    /// Разбирает каталог из JSON, созданного <see cref="ExportJson"/>, и проверяет каждый элемент.
    /// </summary>
    /// <param name="json">JSON-массив описаний чудес.</param>
    /// <returns>Проверенный список чудес.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON повреждён, пуст или нарушает инварианты.</exception>
    public static IReadOnlyList<SmallWonderDefinition> ImportJson(string json)
        => SmallWonderJson.DeserializeCatalog(json);

    private static IReadOnlyList<SmallWonderDefinition> BuildAll()
    {
        var all = new List<SmallWonderDefinition>(SpaceValue.Count + StationValue.Count + SurfaceValue.Count);
        all.AddRange(SpaceValue);
        all.AddRange(StationValue);
        all.AddRange(SurfaceValue);
        if (all.Count < MinCatalogSize || all.Count > MaxCatalogSize)
        {
            throw new InvalidOperationException(
                $"Каталог маленьких чудес должен содержать {MinCatalogSize}–{MaxCatalogSize} записей, найдено {all.Count}.");
        }

        return all;
    }

    private static IReadOnlyDictionary<string, SmallWonderDefinition> BuildIndex()
    {
        var index = new Dictionary<string, SmallWonderDefinition>(StringComparer.Ordinal);
        for (int i = 0; i < AllValue.Count; i++)
        {
            SmallWonderDefinition definition = AllValue[i];
            if (!index.TryAdd(definition.Id, definition))
            {
                throw new InvalidOperationException($"Дубликат идентификатора маленького чуда: {definition.Id}.");
            }
        }

        return index;
    }

    private static IReadOnlyList<SmallWonderDefinition> BuildSpace()
    {
        return new[]
        {
            new SmallWonderDefinition(
                "orbit_chime",
                "SW-FLY-01",
                SmallWonderRealm.Space,
                SmallWonderRarity.Uncommon,
                SmallWonderTriggerKind.Observation,
                false,
                600.0,
                0.0,
                0.0,
                "Звон орбит",
                "Пересёк орбиту — и услышал короткий звон. У каждой планеты своя нота, и система тихо наигрывает что-то своё.",
                "Пять-шесть тел складываются в «песню системы»; ноты копятся в журнале и читают карту на слух.",
                "Архитектор был бы композитором, если бы не был в отпуске.",
                new SmallWonderReward(SmallWonderRewardKind.Cosmetic, "song_of_system", "Песня системы (запись)")),
            new SmallWonderDefinition(
                "ring_shadow",
                "SW-FLY-02",
                SmallWonderRealm.Space,
                SmallWonderRarity.Rare,
                SmallWonderTriggerKind.Proximity,
                false,
                1800.0,
                0.02,
                0.0,
                "Тень колец",
                "Корабль на несколько секунд провалился в холодную сине-фиолетовую тень колец. HUD приглушился сам.",
                "Тень движется по орбите; её можно поймать снова, если подгадать момент и крен.",
                "Никто не поверит — поэтому лучше сфотографировать.",
                new SmallWonderReward(SmallWonderRewardKind.CollectorCard, "ring_shadow_frame", "Кадр «Тень колец»")),
            new SmallWonderDefinition(
                "station_blink",
                "SW-FLY-03",
                SmallWonderRealm.Space,
                SmallWonderRarity.Common,
                SmallWonderTriggerKind.Proximity,
                false,
                300.0,
                0.01,
                0.0,
                "Станция мигает фарами",
                "Посадочные огни станции коротко мигнули серией, будто «привет». Можно ответить двумя вспышками.",
                "Паттерн зависит от станции и визита; станция повторит ритм или добавит свой.",
                "Она мигнула. Ты мигнул. Это уже отношения.",
                new SmallWonderReward(SmallWonderRewardKind.JournalNote, "station_blink_note", "Привет-паттерн станции")),
            new SmallWonderDefinition(
                "map_trail",
                "SW-FLY-05",
                SmallWonderRealm.Space,
                SmallWonderRarity.Common,
                SmallWonderTriggerKind.Observation,
                false,
                1200.0,
                0.0,
                0.0,
                "След карты",
                "На карте системы тонкой линией проступил твой маршрут — с крошечными значками посадок и находок.",
                "Карта копит личные тропы и не показывает их другим; след можно отключить в настройках.",
                "Карта помнит, что ты летал кругами. Карта тактична.",
                new SmallWonderReward(SmallWonderRewardKind.JournalNote, "map_trail_note", "Личный маршрут на карте")),
            new SmallWonderDefinition(
                "satellite_painter",
                "SW-FLY-06",
                SmallWonderRealm.Space,
                SmallWonderRarity.Legendary,
                SmallWonderTriggerKind.Scan,
                true,
                0.0,
                0.015,
                0.0,
                "Спутник-художник",
                "Дрейфующий спутник с детской росписью. На записи голос: «привет, если слышишь — передай, что я долетел».",
                "Спутник не числится в реестре станции и отвечает только на сканирование вблизи.",
                "Архитектор подписал на корпусе: «принято».",
                new SmallWonderReward(SmallWonderRewardKind.CollectorCard, "echo_of_pilots", "Эхо пилотов: «Я долетел»")),
            new SmallWonderDefinition(
                "sunbeam_panel",
                "SW-FLY-07",
                SmallWonderRealm.Space,
                SmallWonderRarity.Common,
                SmallWonderTriggerKind.Observation,
                false,
                900.0,
                0.0,
                0.0,
                "Солнечный зайчик",
                "Луч звезды на секунду пробежал по приборной панели тёплым бликом — и исчез, будто звезда подмигнула.",
                "Блик зависит от угла звезды и крена; на LowSpec он короче, но всё равно виден.",
                "Звезда тоже иногда играет с пилотом. Особенно на скучных орбитах.",
                new SmallWonderReward(SmallWonderRewardKind.Cosmetic, "sunbeam_glint", "Блик на панели")),
            new SmallWonderDefinition(
                "autopilot_sigh",
                "SW-FLY-08",
                SmallWonderRealm.Space,
                SmallWonderRarity.Common,
                SmallWonderTriggerKind.Observation,
                false,
                600.0,
                0.0,
                0.0,
                "Автопилот вздыхает",
                "Ручной перехват удался. Автопилот после паузы выдал: «Ну ладно. Я только разогнался».",
                "Реплика выбирается по сиду корабля, уважает настройку болтливости и не повторяется подряд.",
                "Автопилот не обиделся. Автопилот запомнил.",
                new SmallWonderReward(SmallWonderRewardKind.JournalNote, "autopilot_sigh_note", "Реплика автопилота")),
        };
    }

    private static IReadOnlyList<SmallWonderDefinition> BuildStation()
    {
        return new[]
        {
            new SmallWonderDefinition(
                "station_night_shift",
                "SW-HUB-01",
                SmallWonderRealm.Station,
                SmallWonderRarity.Uncommon,
                SmallWonderTriggerKind.Observation,
                false,
                1200.0,
                0.0,
                0.0,
                "Ночная смена станции",
                "Свет в хабе приглушили, жители говорят шёпотом, по связи идёт тихая версия гимна. Станция дышит медленнее.",
                "Ночные часы считаются от сида станции; зал на пару секунд темнеет и снова включается.",
                "Ночью станция живёт медленнее. Как и её обитатели.",
                new SmallWonderReward(SmallWonderRewardKind.JournalNote, "night_shift_note", "Ночная смена станции")),
            new SmallWonderDefinition(
                "lost_property",
                "SW-HUB-02",
                SmallWonderRealm.Station,
                SmallWonderRarity.Common,
                SmallWonderTriggerKind.Scan,
                false,
                600.0,
                6.0,
                0.0,
                "Бюро находок",
                "Стол у шлюза, куда станция складывает потерянное: перчатка, пустая банка, чужой пропуск. На бирке: «Если ваше — заберите».",
                "Иногда среди вещей находится что-то из твоих прошлых рейсов или вылазок.",
                "Если нет — оно уже ваше.",
                new SmallWonderReward(SmallWonderRewardKind.ItemToken, "lost_glove", "Перчатка из бюро находок")),
            new SmallWonderDefinition(
                "station_cat",
                "SW-HUB-04",
                SmallWonderRealm.Station,
                SmallWonderRarity.Uncommon,
                SmallWonderTriggerKind.Proximity,
                false,
                240.0,
                5.0,
                0.0,
                "Кот станции",
                "Станционный кот сидит в одном из шести мест и смотрит на тебя, как на временного сотрудника. Его можно погладить.",
                "После трёх визитов с поглаживанием он оставит у трапа «трофей» с подписью «принесено котом».",
                "Кот не принадлежит станции. Станция принадлежит коту.",
                new SmallWonderReward(SmallWonderRewardKind.ItemToken, "cat_trophy", "Трофей, принесённый котом")),
            new SmallWonderDefinition(
                "window_transit",
                "SW-HUB-05",
                SmallWonderRealm.Station,
                SmallWonderRarity.Rare,
                SmallWonderTriggerKind.Proximity,
                true,
                0.0,
                4.0,
                3.0,
                "Транзит в окне зала",
                "Постоял у окна три секунды — и по диску планеты медленно пошла тень её луны. Я видел это из окна.",
                "Окно показывает реальное небо системы; совпадение зависит от визита и орбит.",
                "Из окна буфета видно то же, что из кокпита. Только с супом.",
                new SmallWonderReward(SmallWonderRewardKind.CollectorCard, "window_transit", "«Я видел это из окна»")),
            new SmallWonderDefinition(
                "complaint_book",
                "SW-HUB-06",
                SmallWonderRealm.Station,
                SmallWonderRarity.Common,
                SmallWonderTriggerKind.Scan,
                false,
                480.0,
                4.0,
                0.0,
                "Книга жалоб",
                "Жалоба №12: «Архитектор не отвечает на письма». Ответ клерка со штампом: «Архитектор в отпуске. Ждите».",
                "Остальные записи не менее серьёзны: «суп холодный, как вакуум», «слишком громко тикают часы».",
                "Книга лежит у стойки. Ручка привязана. Это единственное, что здесь надёжно.",
                new SmallWonderReward(SmallWonderRewardKind.LoreFragment, "clerk_reply", "Ответ клерка со штампом")),
            new SmallWonderDefinition(
                "thirteenth_button",
                "SW-HUB-07",
                SmallWonderRealm.Station,
                SmallWonderRarity.Rare,
                SmallWonderTriggerKind.Scan,
                true,
                0.0,
                3.0,
                0.0,
                "Тринадцатая кнопка лифта",
                "Кнопка без цифры. После нажатия — двухсекундное гудение, глухой свет и объявление: «Этаж отсутствует. Спасибо, что нажали».",
                "Иногда в нише за панелью лежит пыльный жетон отсутствующего этажа.",
                "Этаж есть. Просто его не построили.",
                new SmallWonderReward(SmallWonderRewardKind.ItemToken, "dusty_token", "Пыльный жетон отсутствующего этажа")),
            new SmallWonderDefinition(
                "pilot_graffiti",
                "SW-HUB-08",
                SmallWonderRealm.Station,
                SmallWonderRarity.Common,
                SmallWonderTriggerKind.Scan,
                false,
                600.0,
                3.0,
                0.0,
                "Граффити чужих советов",
                "На стене у автомата выцарапано: «не бери тостер», «суп дня — вчерашний», «проверь днище перед посадкой».",
                "Один из советов оказывается настоящей подсказкой к контракту, погоде или безопасной посадке.",
                "Здесь был пилот. Он был не прав. Но надпись осталась.",
                new SmallWonderReward(SmallWonderRewardKind.LoreFragment, "graffiti_tip", "Совет прошлого пилота")),
        };
    }

    private static IReadOnlyList<SmallWonderDefinition> BuildSurface()
    {
        return new[]
        {
            new SmallWonderDefinition(
                "visor_dust",
                "SW-SURF-01",
                SmallWonderRealm.Surface,
                SmallWonderRarity.Common,
                SmallWonderTriggerKind.Observation,
                false,
                420.0,
                0.0,
                0.0,
                "Пыль и иней на визоре",
                "На стекле шлема осели пыль и иней — по краям обзора, ровно настолько, чтобы вспомнить, что планета настоящая.",
                "Узор зависит от биома и погоды: кислотный дождь оставляет разводы, снег — иней, пустыня — пыль.",
                "Протри визор. Или носи как напоминание, что планета была против.",
                new SmallWonderReward(SmallWonderRewardKind.Cosmetic, "visor_frost", "Иней на визоре")),
            new SmallWonderDefinition(
                "first_footprint",
                "SW-SURF-02",
                SmallWonderRealm.Surface,
                SmallWonderRarity.Rare,
                SmallWonderTriggerKind.Proximity,
                true,
                0.0,
                6.0,
                0.0,
                "Первый след остаётся",
                "Самый первый шаг из корабля остался на грунте. Он сохранится в журнале и встретит тебя при следующем визите.",
                "На негостеприимной планете след постепенно заносит песком или снегом, но запись остаётся.",
                "Первый шаг не стирается. Он ждёт, пока ты вернёшься.",
                new SmallWonderReward(SmallWonderRewardKind.CollectorCard, "first_footprint", "Отпечаток первого шага")),
            new SmallWonderDefinition(
                "ship_lights_home",
                "SW-SURF-03",
                SmallWonderRealm.Surface,
                SmallWonderRarity.Uncommon,
                SmallWonderTriggerKind.Observation,
                false,
                600.0,
                0.0,
                0.0,
                "Корабль светит тебе вслед",
                "Стемнело, и посадочные огни корабля включились тёплым светом. На обратном пути они мигнут один раз — «узнал».",
                "Огни горят, пока ты дальше ста двадцати метров от корабля, и мягко пульсируют в сумерках.",
                "Он не умеет скучать. Но старается.",
                new SmallWonderReward(SmallWonderRewardKind.JournalNote, "ship_lights_note", "Тёплый свет посадочных огней")),
            new SmallWonderDefinition(
                "horizon_mirage",
                "SW-SURF-06",
                SmallWonderRealm.Surface,
                SmallWonderRarity.Uncommon,
                SmallWonderTriggerKind.Proximity,
                false,
                900.0,
                30.0,
                0.0,
                "Мираж на горизонте",
                "Над дюнами дрожит «второй корабль». Сканер честно подписывает: «мираж». При приближении он тает или оказывается скалой.",
                "Редко мираж оказывается настоящим оазисом; тогда сканер смущённо молчит.",
                "Впереди вода. Или Архитектор шутит с преломлением.",
                new SmallWonderReward(SmallWonderRewardKind.LoreFragment, "mirage_note", "Запись о мираже")),
            new SmallWonderDefinition(
                "old_expedition",
                "SW-SURF-07",
                SmallWonderRealm.Surface,
                SmallWonderRarity.Uncommon,
                SmallWonderTriggerKind.Scan,
                false,
                720.0,
                8.0,
                0.0,
                "Следы прошлой экспедиции",
                "Выжженный круг от дюз, забытый ящик и флажок. Кто-то уже садился здесь — и оставил после себя тишину.",
                "В ящике иногда находится полезная мелочь: фильтр, батарейка или записка.",
                "Кто-то уже садился здесь. Он оставил ящик и чувство, что за тобой наблюдают.",
                new SmallWonderReward(SmallWonderRewardKind.ItemToken, "old_filter", "Фильтр из старого ящика")),
            new SmallWonderDefinition(
                "spore_cloak",
                "SW-SURF-08",
                SmallWonderRealm.Surface,
                SmallWonderRarity.Common,
                SmallWonderTriggerKind.Observation,
                false,
                480.0,
                0.0,
                0.0,
                "Плащ из спор",
                "Воздух наполнился пушистыми спорами. Они оседают на скафандр и меняют звук шагов, а ветер несёт их по рельефу.",
                "Вернувшись на корабль, споры опадают в шлюзе маленьким пятнышком.",
                "Дышать можно. Но лучше не вдыхать историю планеты.",
                new SmallWonderReward(SmallWonderRewardKind.Cosmetic, "spore_tint", "Пятнышко спор в шлюзе")),
        };
    }
}
