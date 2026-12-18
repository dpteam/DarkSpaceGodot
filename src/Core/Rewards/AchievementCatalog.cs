using System.Collections.Generic;

namespace DarkSpace.Core.Rewards;

/// <summary>
/// Каталог достижений, медалей и косметических наград Dark Space (Phase 0).
/// </summary>
/// <remarks>
/// Каталог полностью статичен и детерминирован: условия заданы данными, а не делегатами,
/// поэтому их можно проверять, перечислять и отображать без запуска симуляции.
/// Награды — только титулы, рамки и памятные записи; они не дают кредитов, предметов или силы.
/// </remarks>
public static partial class AchievementCatalog
{
    private static readonly AchievementDefinition[] Definitions = Build();

    /// <summary>Все достижения в порядке каталога.</summary>
    public static IReadOnlyList<AchievementDefinition> All => Definitions;

    private static AchievementDefinition[] Build()
    {
        var all = new List<AchievementDefinition>();
        all.AddRange(BuildCore());
        all.AddRange(BuildJokes());
        all.AddRange(BuildHardcore());
        all.AddRange(BuildSide());
        return all.ToArray();
    }

    private static AchievementDefinition[] BuildCore()
    {
        return new[]
        {
            // --- Контракты «Смены» ---
            Def(
                "contract_first",
                "Первая подпись",
                "Первый контракт подписан, Архитектор сделал пометку в ведомости, а Приход поставил чайник.",
                AchievementTier.Bronze,
                "★",
                AchievementCategory.Main,
                TitleReward("title_courier", "Курьер Прихода", "Титул для того, кто уже расписался в журнале смены."),
                "Выполнить 1 контракт",
                Stat(AchievementMetric.MissionsCompleted, 1)),
            Def(
                "contract_five",
                "Пять печатей",
                "Пять сданных контрактов: достаточно, чтобы бармен запомнил ваш заказ, но пока не имя.",
                AchievementTier.Bronze,
                "✦",
                AchievementCategory.Main,
                FrameReward("frame_bronze_shift", "Бронзовая рамка смены", "Тёплая бронза для карточки пилота."),
                "Выполнить 5 контрактов",
                Stat(AchievementMetric.MissionsCompleted, 5)),
            Def(
                "contract_fifteen",
                "Полная вахта",
                "Пятнадцать контрактов — уже не случайный рейс, а рабочая биография. Архитектор уважает тех, кто читает мелкий шрифт.",
                AchievementTier.Silver,
                "✧",
                AchievementCategory.Main,
                FrameReward("frame_silver_shift", "Серебряная рамка смены", "Холодное серебро для тех, кто держит слово."),
                "Выполнить 15 контрактов",
                Stat(AchievementMetric.MissionsCompleted, 15)),
            Def(
                "contract_forty",
                "Вековой стаж",
                "Сорок контрактов. В бухгалтерии станции завели отдельную полку под ваши накладные.",
                AchievementTier.Gold,
                "✶",
                AchievementCategory.Main,
                FrameReward("frame_gold_shift", "Золотая рамка смены", "Золото смены: красиво, но кредитов не добавляет."),
                "Выполнить 40 контрактов",
                Stat(AchievementMetric.MissionsCompleted, 40)),
            Def(
                "contract_hundred",
                "Легенда смены",
                "Сто контрактов. Смены стали именем нарицательным, а «Полётный лист» — почти священным текстом.",
                AchievementTier.Legendary,
                "♛",
                AchievementCategory.Main,
                TitleReward("title_legend", "Легенда Сектора", "Титул, который произносят с уважением и лёгкой завистью."),
                "Выполнить 100 контрактов",
                Stat(AchievementMetric.MissionsCompleted, 100)),
            Def(
                "contract_clean_streak",
                "Три чистых смены",
                "Три закрытые смены подряд без единого провала. Даже Орден Хранителей не нашёл, к чему придраться.",
                AchievementTier.Silver,
                "⚑",
                AchievementCategory.Main,
                RecordReward("record_clean_streak", "Три смены без провалов", "Запись в журнале: серия из трёх чистых смен."),
                "3 чистых смены подряд (есть контракты и 0 провалов)",
                Stat(AchievementMetric.CleanRunStreakBest, 3)),
            Def(
                "contract_rare_first",
                "Редкая обёртка",
                "Первый редкий контракт: проклятый тостер, торт особой важности или говорящий ящик — уже событие.",
                AchievementTier.Bronze,
                "✉",
                AchievementCategory.Main,
                RecordReward("record_rare_first", "Первая редкая обёртка", "Запись в журнале: первый выполненный редкий контракт."),
                "Выполнить 1 редкий контракт-обёртку",
                Stat(AchievementMetric.RareContractsCompleted, 1)),
            Def(
                "contract_rare_ten",
                "Знаток обёрток",
                "Десять редких контрактов. Вы уже знаете, какой торт лучше не трясти, и здороваетесь с ящиком по имени.",
                AchievementTier.Gold,
                "✎",
                AchievementCategory.Main,
                TitleReward("title_raremaster", "Знаток редких обёрток", "Титул для ценителя нестандартных накладных."),
                "Выполнить 10 редких контрактов-обёрток",
                Stat(AchievementMetric.RareContractsCompleted, 10)),
            Def(
                "contract_flawless_run",
                "Безупречная смена",
                "Два и более контракта за одну смену и ни одного провала. Архитектор даже проверил журнал дважды.",
                AchievementTier.Silver,
                "✓",
                AchievementCategory.Main,
                RecordReward("record_flawless_run", "Безупречная смена", "Запись в журнале: 2+ контракта за смену без провалов."),
                "Закрыть смену с 2+ выполненными контрактами и 0 провалов",
                Run(AchievementMetric.RunMissionsCompleted, 2),
                Run(AchievementMetric.RunMissionsFailed, 0, AchievementComparison.AtMost)),

            // --- Торговля ---
            Def(
                "trade_first_profit",
                "Барыш на борту",
                "Первые сто кредитов чистой прибыли: трюм купил дёшево, продал дорого, совесть списала разницу на амортизацию.",
                AchievementTier.Bronze,
                "◆",
                AchievementCategory.Main,
                RecordReward("record_first_profit", "Первый барыш", "Запись в журнале: 100 кр. чистой прибыли торговли."),
                "Накопить 100 кр. прибыли торговли",
                Stat(AchievementMetric.TotalTradeProfitCredits, 100)),
            Def(
                "trade_profit_1000",
                "Казначей смены",
                "Тысяча кредитов торговой прибыли. Казначей станции смотрит на вас с профессиональным уважением.",
                AchievementTier.Silver,
                "⚖",
                AchievementCategory.Main,
                TitleReward("title_quartermaster", "Квартирмейстер", "Титул для того, кто считает трюм важнее кресел."),
                "Накопить 1000 кр. прибыли торговли",
                Stat(AchievementMetric.TotalTradeProfitCredits, 1000)),
            Def(
                "trade_profit_10000",
                "Золотой трюм",
                "Десять тысяч кредитов прибыли. Синдикат Пустоты предлагает дружбу, но вы уже научились читать мелкий шрифт.",
                AchievementTier.Gold,
                "⚜",
                AchievementCategory.Main,
                RecordReward("record_golden_hold", "Золотой трюм", "Запись в журнале: 10 000 кр. прибыли торговли."),
                "Накопить 10 000 кр. прибыли торговли",
                Stat(AchievementMetric.TotalTradeProfitCredits, 10000)),
            Def(
                "trade_volume_25000",
                "Оборот трюма",
                "Двадцать пять тысяч кредитов торгового оборота: груз ходит туда-сюда бодрее, чем курьер за чаем.",
                AchievementTier.Silver,
                "⇄",
                AchievementCategory.Main,
                FrameReward("frame_merchant", "Рамка казначея", "Рамка для тех, кто умеет торговать, а не просто летать."),
                "Накопить 25 000 кр. оборота торговли",
                Stat(AchievementMetric.TotalTradeVolumeCredits, 25000)),
            Def(
                "trade_commodities_8",
                "Восемь ящиков",
                "Восемь разных товаров в трюме за карьеру. От продовольствия до ксено-артефактов — и всё это пахнет по-разному.",
                AchievementTier.Bronze,
                "✿",
                AchievementCategory.Main,
                RecordReward("record_eight_commodities", "Восемь товаров", "Запись в журнале: торговля восемью разными товарами."),
                "Торговать 8 разными товарами каталога",
                Stat(AchievementMetric.DistinctCommoditiesTraded, 8)),
            Def(
                "trade_profit_run_500",
                "Удачный рейс",
                "Пятьсот кредитов торговой прибыли за одну смену. Трюм полон, накладные в порядке, бармен уже наливает.",
                AchievementTier.Silver,
                "◇",
                AchievementCategory.Main,
                RecordReward("record_lucky_trade_run", "Удачный рейс", "Запись в журнале: 500 кр. прибыли торговли за смену."),
                "Закрыть смену с 500+ кр. прибыли торговли",
                Run(AchievementMetric.RunTradeProfitCredits, 500)),

            // --- Исследования ---
            Def(
                "explore_first_curiosity",
                "Любопытство не порок",
                "Первая открытая диковинка космоса. Архитектор утверждает, что она просто лежала на видном месте.",
                AchievementTier.Bronze,
                "☄",
                AchievementCategory.Main,
                RecordReward("record_first_curiosity", "Первая диковинка", "Запись в журнале: первая открытая диковинка космоса."),
                "Открыть 1 диковинку космоса",
                Stat(AchievementMetric.CuriositiesDiscovered, 1)),
            Def(
                "explore_curiosities_5",
                "Пять диковинок",
                "Пять находок в пустоте: буи, зонды и прочие странности, которые лучше не трогать руками без перчаток.",
                AchievementTier.Silver,
                "✵",
                AchievementCategory.Main,
                FrameReward("frame_scout", "Рамка разведчика", "Рамка для тех, кто сначала смотрит, а потом летит."),
                "Открыть 5 диковинок космоса",
                Stat(AchievementMetric.CuriositiesDiscovered, 5)),
            Def(
                "explore_curiosities_15",
                "Картограф чудес",
                "Пятнадцать открытых диковинок. Ваши пометки на карте уже похожи на путеводитель по чужим ошибкам.",
                AchievementTier.Gold,
                "☉",
                AchievementCategory.Main,
                TitleReward("title_pathfinder", "Звёздный картограф", "Титул для тех, кто наносит чудеса на карту."),
                "Открыть 15 диковинок космоса",
                Stat(AchievementMetric.CuriositiesDiscovered, 15)),
            Def(
                "explore_planets_10",
                "Десять миров",
                "Десять открытых планет. У каждой свой климат, и только у одной, как назло, нет атмосферы.",
                AchievementTier.Silver,
                "◉",
                AchievementCategory.Main,
                RecordReward("record_ten_planets", "Десять миров", "Запись в журнале: десять открытых планет."),
                "Открыть 10 планет",
                Stat(AchievementMetric.PlanetsDiscovered, 10)),
            Def(
                "explore_longhaul_first",
                "Дальняя вахта",
                "Первая закрытая смена длиной десять минут и больше с результатом. Пустота запомнила ваш позывной.",
                AchievementTier.Bronze,
                "➤",
                AchievementCategory.Main,
                RecordReward("record_first_longhaul", "Первая дальняя вахта", "Запись в журнале: первый дальний рейс с результатом."),
                "Закрыть 1 смену длительностью 600+ с с результатом",
                Stat(AchievementMetric.LongHaulRuns, 1)),
            Def(
                "explore_longhaul_ten",
                "Ветеран дальних рейсов",
                "Десять дальних рейсов. Вы уже различаете оттенки пустоты и знаете, где в ней наливают кофе.",
                AchievementTier.Gold,
                "✈",
                AchievementCategory.Main,
                TitleReward("title_farhauler", "Пилот дальней вахты", "Титул для ветерана долгих смен."),
                "Закрыть 10 смен длительностью 600+ с с результатом",
                Stat(AchievementMetric.LongHaulRuns, 10)),
            Def(
                "explore_jumps_50",
                "Пятьдесят прыжков",
                "Пятьдесят прыжков «Каскадёра». Каждый — небольшое приключение и небольшой расход топлива.",
                AchievementTier.Silver,
                "⚡",
                AchievementCategory.Main,
                RecordReward("record_fifty_jumps", "Пятьдесят прыжков", "Запись в журнале: пятьдесят совершённых прыжков."),
                "Совершить 50 прыжков",
                Stat(AchievementMetric.JumpsMade, 50)),
            Def(
                "explore_landings_10",
                "Посадочная полоса",
                "Десять посадок на чужие миры. Ни одной сломанной опоры — по крайней мере, в официальном журнале.",
                AchievementTier.Silver,
                "⚓",
                AchievementCategory.Main,
                RecordReward("record_ten_landings", "Десять посадок", "Запись в журнале: десять посадок на планеты."),
                "Совершить 10 посадок",
                Stat(AchievementMetric.Landings, 10)),

            // --- Выживание, бедствия и бой ---
            Def(
                "survival_first_disaster",
                "Пережил Чернильницу",
                "Первое пережитое бедствие или станционное событие. Инспектор ушёл, груз поехал, а вы всё ещё на ногах.",
                AchievementTier.Bronze,
                "☼",
                AchievementCategory.Main,
                RecordReward("record_first_disaster", "Первое бедствие", "Запись в журнале: первое пережитое бедствие."),
                "Пережить 1 бедствие или событие",
                Stat(AchievementMetric.DisastersSurvived, 1)),
            Def(
                "survival_disasters_10",
                "Тихий реактор",
                "Десять пережитых бедствий. Реактор молчит, датчики зелёные, а вы уже не верите тишине.",
                AchievementTier.Gold,
                "⛨",
                AchievementCategory.Main,
                TitleReward("title_survivor", "Тот, кто вернулся", "Титул для тех, кто возвращается из любой передряги."),
                "Пережить 10 бедствий или событий",
                Stat(AchievementMetric.DisastersSurvived, 10)),
            Def(
                "survival_evacuation",
                "Эвакуация с достоинством",
                "Первая эвакуация с поверхности. Скафандр списан, добыча частично потеряна, зато ноги целы и есть что рассказать.",
                AchievementTier.Silver,
                "✚",
                AchievementCategory.Main,
                RecordReward("record_evacuation", "Эвакуация с достоинством", "Запись в журнале: первая эвакуация после вылазки."),
                "Пережить 1 эвакуацию",
                Stat(AchievementMetric.Evacuations, 1)),
            Def(
                "combat_first_win",
                "Первая победа",
                "Первый выигранный бой. Архитектор считает это недоразумением, но запись в журнале всё равно сделал.",
                AchievementTier.Bronze,
                "⚔",
                AchievementCategory.Main,
                RecordReward("record_first_combat_win", "Первая победа", "Запись в журнале: первая победа в бою."),
                "Одержать 1 победу в бою",
                Stat(AchievementMetric.CombatWins, 1)),
            Def(
                "combat_wins_10",
                "Гроза пиратов",
                "Десять побед в бою. В баре станции о вас говорят шёпотом, а Синдикат Пустоты — с уважением.",
                AchievementTier.Gold,
                "✹",
                AchievementCategory.Main,
                FrameReward("frame_survivor", "Рамка выжившего", "Рамка для тех, кто выходит из боя с целым корпусом."),
                "Одержать 10 побед в бою",
                Stat(AchievementMetric.CombatWins, 10)),

            // --- Кооператив и сходки ---
            Def(
                "coop_first_run",
                "Вместе веселее",
                "Первая кооперативная смена. Кто-то держал штурвал, кто-то — чайник, и никто не упал в обморок от ответственности.",
                AchievementTier.Bronze,
                "♜",
                AchievementCategory.Main,
                RecordReward("record_first_coop", "Первый совместный рейс", "Запись в журнале: первая кооперативная смена."),
                "Сыграть 1 кооперативную смену (2+ игрока)",
                Stat(AchievementMetric.CoopRuns, 1)),
            Def(
                "coop_pings_25",
                "Язык без микрофона",
                "Двадцать пять кооп-пингов. Экипаж понял всё без слов, а слова потом нашлись в баре.",
                AchievementTier.Bronze,
                "✴",
                AchievementCategory.Main,
                FrameReward("frame_crew", "Рамка экипажа", "Рамка для тех, кто говорит пингами и понимает с полуслова."),
                "Отправить 25 кооп-пингов",
                Stat(AchievementMetric.CoopPings, 25)),
            Def(
                "coop_assists_10",
                "Плечо товарища",
                "Десять раз вы выручили экипаж. На станции говорят, что с вами в рейс идти спокойнее.",
                AchievementTier.Gold,
                "♞",
                AchievementCategory.Main,
                TitleReward("title_crewman", "Надёжный напарник", "Титул для того, на кого можно положиться в коопе."),
                "Оказать помощь экипажу 10 раз",
                Stat(AchievementMetric.CoopAssists, 10)),
            Def(
                "gathering_first",
                "Сходка состоялась",
                "Первая сыгранная сходка недели. Устав соблюдён, чай выпит, печать поставлена.",
                AchievementTier.Bronze,
                "✪",
                AchievementCategory.Main,
                RecordReward("record_first_gathering", "Первая сходка", "Запись в журнале: первая сыгранная сходка."),
                "Сыграть 1 сходку",
                Stat(AchievementMetric.GatheringsPlayed, 1)),
            Def(
                "gathering_seals_5",
                "Пять печатей",
                "Пять полученных печатей признания. Локальная доска почёта стала выглядеть убедительнее.",
                AchievementTier.Silver,
                "❂",
                AchievementCategory.Main,
                RecordReward("record_five_seals", "Пять печатей", "Запись в журнале: пять полученных печатей признания."),
                "Получить 5 печатей признания",
                Stat(AchievementMetric.RecognitionSealsEarned, 5)),

            // --- Станция, буфет и аркада ---
            Def(
                "station_tips_100",
                "Щедрая душа",
                "Сотня кредитов чаевых. Бармен «Усталого штурмана» помнит вас лучше, чем родные системы.",
                AchievementTier.Bronze,
                "☕",
                AchievementCategory.Main,
                RecordReward("record_generous_tips", "Щедрые чаевые", "Запись в журнале: 100 кр. оставленных чаевых."),
                "Оставить 100 кр. чаевых",
                Stat(AchievementMetric.TipsLeft, 100)),
            Def(
                "station_tips_1000",
                "Постоянный гость",
                "Тысяча кредитов чаевых. Ваша кружка уже стоит на стойке с именной табличкой.",
                AchievementTier.Gold,
                "♨",
                AchievementCategory.Main,
                TitleReward("title_friend_of_station", "Постоянный гость «Усталого штурмана»", "Титул для тех, кто платит бармену не только кредитами, но и уважением."),
                "Оставить 1000 кр. чаевых",
                Stat(AchievementMetric.TipsLeft, 1000)),
            Def(
                "station_buffet_10",
                "Десять кружек",
                "Десять покупок в буфете. Чай, кофе и компот — надёжнее любого гироскопа.",
                AchievementTier.Bronze,
                "◍",
                AchievementCategory.Main,
                FrameReward("frame_tavern", "Рамка буфета", "Тёплая рамка для завсегдатая буфета."),
                "Сделать 10 покупок в буфете",
                Stat(AchievementMetric.BuffetVisits, 10)),
            Def(
                "station_arcade_win",
                "Змейка на Archi-16",
                "Первая победа в аркаде буфета. Архитектор-16 засчитал очки и сделал вид, что это входило в план.",
                AchievementTier.Bronze,
                "⚄",
                AchievementCategory.Main,
                RecordReward("record_arcade_win", "Первый рекорд Archi-16", "Запись в журнале: первая победа в аркаде."),
                "Одержать 1 победу в аркаде",
                Stat(AchievementMetric.ArcadeWins, 1)),
            Def(
                "station_arcade_10",
                "Чемпион буфета",
                "Десять побед в аркадных автоматах. Столы в буфете теперь занимают по вашей команде.",
                AchievementTier.Silver,
                "♠",
                AchievementCategory.Main,
                RecordReward("record_arcade_champion", "Чемпион буфета", "Запись в журнале: десять побед в аркаде."),
                "Одержать 10 побед в аркаде",
                Stat(AchievementMetric.ArcadeWins, 10)),
            Def(
                "station_photos_5",
                "Кадр на память",
                "Пять снимков в фото-режиме. Вселенная большая, а хорошие кадры почему-то всегда с чайником на переднем плане.",
                AchievementTier.Bronze,
                "✾",
                AchievementCategory.Main,
                RecordReward("record_photos", "Пять кадров", "Запись в журнале: пять снимков в фото-режиме."),
                "Сделать 5 фото",
                Stat(AchievementMetric.PhotosTaken, 5)),

            // --- Сюжет и секретные записи ---
            Def(
                "story_chapter_first",
                "Глава первая",
                "Первая пройденная сюжетная веха. Сигнал, который звучит твоим голосом, стал чуть громче.",
                AchievementTier.Silver,
                "✷",
                AchievementCategory.Main,
                RecordReward("record_first_chapter", "Глава первая", "Запись в журнале: первая сюжетная веха."),
                "Пройти 1 сюжетную веху",
                Stat(AchievementMetric.StoryMilestones, 1)),
            Def(
                "story_three_chapters",
                "Три главы",
                "Три сюжетные вехи. В летописи Прихода появилось достаточно материала для отдельной страницы.",
                AchievementTier.Gold,
                "✸",
                AchievementCategory.Main,
                FrameReward("frame_legend", "Рамка легенды", "Рамка для тех, чья история уже стала частью летописи."),
                "Пройти 3 сюжетные вехи",
                Stat(AchievementMetric.StoryMilestones, 3)),
            Def(
                "story_guide_20",
                "Хранитель Архива",
                "Двадцать прочитанных статей путеводителя. Технические Мануалы больше не считают вас случайным читателем.",
                AchievementTier.Silver,
                "▤",
                AchievementCategory.Main,
                TitleReward("title_archivist", "Хранитель Архива", "Титул для того, кто читает инструкции до, а не после поломки."),
                "Прочитать 20 статей путеводителя",
                Stat(AchievementMetric.GuideArticlesRead, 20)),
            DefSecret(
                "story_quiet_signal",
                "Тишина отвечает",
                "Тихий сигнал, который никто не должен был услышать, всё-таки нашёл приёмник. Вы не рассказываете об этом Архитектору.",
                AchievementTier.Legendary,
                "☽",
                AchievementCategory.Main,
                TitleReward("title_keeper", "Хранитель Тишины", "Титул для тех, кто слышит то, что не значится в ведомостях."),
                "Услышать тихий сигнал",
                Stat(AchievementMetric.QuietSignalsFound, 1)),

            // --- Безумные трюки ---
            Def(
                "ach-trick-blackhole",
                "Бонус за безумный трюк",
                "Вы разогнались до полной и попытались протаранить чёрную дыру. Дыра не заметила, корпус не выжил, " +
                "а Архитектор открыл отдельную графу: «безумие, подтверждённое телеметрией».",
                AchievementTier.Silver,
                "☠",
                AchievementCategory.Survival,
                RecordReward(
                    "record_trick_blackhole",
                    "Таран чёрной дыры",
                    "Запись в журнале: попытка тарана чёрной дыры на полной скорости."),
                "Попытаться протаранить чёрную дыру на полной скорости",
                Stat(AchievementMetric.BlackHoleRamTricks, 1)),
        };
    }

    private static AchievementDefinition Def(
        string id,
        string title,
        string description,
        AchievementTier tier,
        string glyph,
        AchievementCategory category,
        AchievementReward reward,
        string criterion,
        params AchievementClause[] clauses)
        => new(id, title, description, tier, glyph, category, false, clauses, reward, criterion);

    private static AchievementDefinition DefSecret(
        string id,
        string title,
        string description,
        AchievementTier tier,
        string glyph,
        AchievementCategory category,
        AchievementReward reward,
        string criterion,
        params AchievementClause[] clauses)
        => new(id, title, description, tier, glyph, category, true, clauses, reward, criterion);

    private static AchievementReward TitleReward(string id, string title, string description)
        => new(RewardKind.Title, id, title, description);

    private static AchievementReward FrameReward(string id, string title, string description)
        => new(RewardKind.Frame, id, title, description);

    private static AchievementReward RecordReward(string id, string title, string description)
        => new(RewardKind.Record, id, title, description);

    private static AchievementClause Stat(
        AchievementMetric metric,
        long threshold,
        AchievementComparison comparison = AchievementComparison.AtLeast)
        => new(AchievementScope.Lifetime, metric, comparison, threshold);

    private static AchievementClause Run(
        AchievementMetric metric,
        long threshold,
        AchievementComparison comparison = AchievementComparison.AtLeast)
        => new(AchievementScope.Run, metric, comparison, threshold);
}
