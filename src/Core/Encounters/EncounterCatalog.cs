using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Encounters;

/// <summary>
/// Детерминированный каталог сигналов бедствия и встреч Dark Space.
/// </summary>
/// <remarks>
/// <para>
/// Каталог — чистые данные о лоре, редкости, привязке, геометрии сигнала и вариантах выбора;
/// никаких внешних ассетов и обращений к движку. Все идентификаторы типов — стабильные
/// ASCII-строки, пригодные для JSON-сейва и сетевых сообщений.
/// </para>
/// <para>
/// Взвешенный выбор типа выполняется генератором/директором с учётом редкости из
/// <see cref="EncounterDirectorConfig"/>, поэтому редкость не хранится в весах каталога.
/// </para>
/// </remarks>
public static class EncounterCatalog
{
    /// <summary>Идентификатор типа «Корабль-призрак „Утренняя Звезда“».</summary>
    public const string MorningStarGhostId = "morning_star_ghost";

    /// <summary>Идентификатор типа «SOS с повреждённого корабля».</summary>
    public const string DistressSosId = "distress_sos";

    /// <summary>Идентификатор типа «Пропавший корабль: обломки».</summary>
    public const string MissingShipId = "missing_ship";

    /// <summary>Идентификатор типа «Миграция фауны: косяк».</summary>
    public const string FaunaMigrationId = "fauna_migration";

    /// <summary>Идентификатор типа «Пилигримы „Прихода“».</summary>
    public const string PilgrimFlotillaId = "pilgrim_flotilla";

    /// <summary>Идентификатор типа «Контрабандисты Синдиката».</summary>
    public const string SyndicateSmugglersId = "syndicate_smugglers";

    /// <summary>Идентификатор типа «Патруль Ордена: инспекция».</summary>
    public const string OrderPatrolId = "order_patrol";

    /// <summary>Идентификатор типа «Торговый караван с буксиром».</summary>
    public const string TradeCaravanId = "trade_caravan";

    /// <summary>Идентификатор типа «Странный зонд».</summary>
    public const string StrangeProbeId = "strange_probe";

    private static readonly IReadOnlyList<EncounterDefinition> AllValue = BuildAll();
    private static readonly IReadOnlyDictionary<string, EncounterDefinition> ByIdValue = BuildIndex();

    /// <summary>Все типы встреч каталога в стабильном порядке.</summary>
    public static IReadOnlyList<EncounterDefinition> All => AllValue;

    /// <summary>Число типов встреч в каталоге.</summary>
    public static int Count => AllValue.Count;

    /// <summary>Индекс типов по идентификатору (ordinal).</summary>
    public static IReadOnlyDictionary<string, EncounterDefinition> ById => ByIdValue;

    /// <summary>Находит тип встречи по идентификатору или возвращает <see langword="null"/>.</summary>
    /// <param name="id">Идентификатор типа.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public static EncounterDefinition? FindById(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return ByIdValue.TryGetValue(id, out EncounterDefinition? definition) ? definition : null;
    }

    /// <summary>Возвращает тип встречи по идентификатору или бросает исключение.</summary>
    /// <param name="id">Идентификатор типа.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если тип не найден.</exception>
    public static EncounterDefinition GetById(string id)
    {
        EncounterDefinition? definition = FindById(id);
        if (definition is null)
        {
            throw new KeyNotFoundException($"Неизвестный тип встречи: {id}.");
        }

        return definition;
    }

    private static IReadOnlyDictionary<string, EncounterDefinition> BuildIndex()
    {
        var map = new Dictionary<string, EncounterDefinition>(StringComparer.Ordinal);
        for (int i = 0; i < AllValue.Count; i++)
        {
            map.Add(AllValue[i].Id, AllValue[i]);
        }

        return map;
    }

    private static IReadOnlyList<EncounterDefinition> BuildAll()
    {
        var list = new List<EncounterDefinition>
        {
            BuildMorningStarGhost(),
            BuildDistressSos(),
            BuildMissingShip(),
            BuildFaunaMigration(),
            BuildPilgrimFlotilla(),
            BuildSyndicateSmugglers(),
            BuildOrderPatrol(),
            BuildTradeCaravan(),
            BuildStrangeProbe(),
        };
        return list.AsReadOnly();
    }

    private static EncounterOutcomeDef Outcome(string id, int weight, params EncounterEffect[] effects)
        => new(id, weight, Array.AsReadOnly(effects));

    private static EncounterChoiceDef Choice(
        string id,
        EncounterChoiceKind kind,
        string text,
        int riskBasisPoints,
        params EncounterOutcomeDef[] outcomes)
        => new(id, kind, text, riskBasisPoints, outcomes);

    private static EncounterDefinition BuildMorningStarGhost()
    {
        EncounterChoiceDef[] choices =
        {
            Choice(
                "scan",
                EncounterChoiceKind.Scan,
                "Просканировать обшивку",
                1500,
                Outcome(
                    "clean",
                    85,
                    EncounterEffect.Notice(
                        "Сканер подтверждает: лайнер пуст уже двести лет, но стулья в салоне всё ещё застланы."),
                    EncounterEffect.Discovery("morning_star_log"),
                    EncounterEffect.Joke("Вендомат на борту вежливо просит считать его членом экипажа.")),
                Outcome(
                    "ghost_echo",
                    15,
                    EncounterEffect.Notice(
                        "Сканер ловит эхо собственного сигнала: приборы показывают гостя, сидящего за столом."),
                    EncounterEffect.Fuel(-3),
                    EncounterEffect.Discovery("morning_star_echo"))),
            Choice(
                "board",
                EncounterChoiceKind.Investigate,
                "Осмотреть салон",
                3500,
                Outcome(
                    "vendomat",
                    65,
                    EncounterEffect.Notice(
                        "В салоне гудит одинокий вендомат. Он просит вынести его и предлагает скидку."),
                    EncounterEffect.Credits(120),
                    EncounterEffect.Discovery("morning_star_vendomat"),
                    EncounterEffect.Joke("Вендомат согласен на рассрочку: триста лет по одному кредиту.")),
                Outcome(
                    "cursed_cargo",
                    35,
                    EncounterEffect.Notice(
                        "Столы сервированы, но ваш трюм внезапно пахнет чужим ужином."),
                    EncounterEffect.Cargo(-2),
                    EncounterEffect.Reputation(EncounterFaction.Order, -4),
                    EncounterEffect.Joke("Проклятый груз не едят. Его просто невозможно выбросить."))),
            Choice(
                "help",
                EncounterChoiceKind.Help,
                "Помочь пассажирам",
                4500,
                Outcome(
                    "relic",
                    45,
                    EncounterEffect.Notice(
                        "Пассажиры принимают помощь и дарят реликвию с гербом лайнера."),
                    EncounterEffect.Credits(60),
                    EncounterEffect.Reputation(EncounterFaction.Order, 5),
                    EncounterEffect.Discovery("morning_star_relic")),
                Outcome(
                    "waiting",
                    55,
                    EncounterEffect.Notice(
                        "Вы просидели за сервированным столом двадцать минут. Ужин остыл двести лет назад."),
                    EncounterEffect.Fuel(-6),
                    EncounterEffect.HullDamage(3))),
            Choice(
                "retreat",
                EncounterChoiceKind.Retreat,
                "Уйти на соседнюю орбиту",
                0,
                Outcome(
                    "leave",
                    100,
                    EncounterEffect.Notice(
                        "Вы уходите, не приняв приглашение. В списке гостей появляется ваше имя."),
                    EncounterEffect.Fuel(-2))),
        };

        return new EncounterDefinition(
            MorningStarGhostId,
            "Корабль-призрак «Утренняя Звезда»",
            EncounterKind.GhostShip,
            EncounterRarity.Legendary,
            EncounterFaction.None,
            EncounterAnchor.StarOrbit,
            weight: 20,
            cooldownSeconds: 1800,
            lifetimeSeconds: 240,
            minRadiusAu: 0.0008,
            maxRadiusAu: 0.0025,
            signalRadiusAu: 5.5,
            interactionRadiusAu: 1.6,
            signature: 72,
            telegraphText:
                "Лайнер «Утренняя Звезда» дрейфует по орбите. На борту сервирован ужин, которому двести лет.",
            description:
                "Корпус собран из обломков трёх кораблей; двигатель работает на честном слове и молитвах. " +
                "Пассажиры всё ещё «в пути».",
            choices,
            timeoutChoiceIndex: 3);
    }

    private static EncounterDefinition BuildDistressSos()
    {
        EncounterChoiceDef[] choices =
        {
            Choice(
                "help",
                EncounterChoiceKind.Help,
                "Ответить на SOS",
                3000,
                Outcome(
                    "rewarded",
                    70,
                    EncounterEffect.Notice(
                        "Повреждённый корабль заправляется и переводит благодарность."),
                    EncounterEffect.Credits(50),
                    EncounterEffect.Reputation(EncounterFaction.Order, 8),
                    EncounterEffect.Fuel(-2)),
                Outcome(
                    "trap",
                    30,
                    EncounterEffect.Notice(
                        "Из-под обломков выходит десантный катер: вас обстреляли и вычли «за спасение»."),
                    EncounterEffect.HullDamage(4),
                    EncounterEffect.Fuel(-5),
                    EncounterEffect.Reputation(EncounterFaction.FreeClans, -3))),
            Choice(
                "scan",
                EncounterChoiceKind.Scan,
                "Сначала просканировать",
                1000,
                Outcome(
                    "truth",
                    80,
                    EncounterEffect.Notice(
                        "Сканер показывает одного выжившего и пустой бак. Сигнал настоящий."),
                    EncounterEffect.Discovery("sos_transcript"),
                    EncounterEffect.Joke("Выживший утверждает, что уже звал на помощь в прошлом году.")),
                Outcome(
                    "static",
                    20,
                    EncounterEffect.Notice(
                        "Сигнал рассыпается в помехи, как только вы пытаетесь его измерить."),
                    EncounterEffect.Fuel(-2))),
            Choice(
                "retreat",
                EncounterChoiceKind.Retreat,
                "Пройти мимо",
                0,
                Outcome(
                    "pass",
                    100,
                    EncounterEffect.Notice(
                        "SOS стихает за кормой. Через минуту его снова кто-то услышит."))),
        };

        return new EncounterDefinition(
            DistressSosId,
            "SOS с повреждённого корабля",
            EncounterKind.DistressSignal,
            EncounterRarity.Common,
            EncounterFaction.None,
            EncounterAnchor.FixedPoint,
            weight: 90,
            cooldownSeconds: 180,
            lifetimeSeconds: 120,
            minRadiusAu: 0.0002,
            maxRadiusAu: 0.0008,
            signalRadiusAu: 4.0,
            interactionRadiusAu: 1.2,
            signature: 55,
            telegraphText:
                "В эфире повторяется SOS. Голос просит топливо и обещает заплатить, когда «всё это закончится».",
            description:
                "Аварийный маяк трещит на открытой частоте; источник то приближается, то замирает в помехах.",
            choices,
            timeoutChoiceIndex: 2);
    }

    private static EncounterDefinition BuildMissingShip()
    {
        EncounterChoiceDef[] choices =
        {
            Choice(
                "investigate",
                EncounterChoiceKind.Investigate,
                "Осмотреть обломки",
                2500,
                Outcome(
                    "salvage",
                    70,
                    EncounterEffect.Notice(
                        "В обломках находится уцелевший контейнер и журнал с грузом."),
                    EncounterEffect.Cargo(2),
                    EncounterEffect.Credits(30),
                    EncounterEffect.Discovery("missing_ship_manifest")),
                Outcome(
                    "hull",
                    30,
                    EncounterEffect.Notice(
                        "Осколок пробивает обшивку, пока вы тянетесь к ящику."),
                    EncounterEffect.HullDamage(4),
                    EncounterEffect.Fuel(-3))),
            Choice(
                "scan",
                EncounterChoiceKind.Scan,
                "Сканировать чёрный ящик",
                1000,
                Outcome(
                    "record",
                    85,
                    EncounterEffect.Notice(
                        "Чёрный ящик отдаёт последнюю запись экипажа."),
                    EncounterEffect.Discovery("missing_ship_blackbox"),
                    EncounterEffect.Joke("Последние слова капитана: «Проверьте ещё раз курс».")),
                Outcome(
                    "silence",
                    15,
                    EncounterEffect.Notice(
                        "Ящик замолкает на середине фразы."),
                    EncounterEffect.Fuel(-2))),
            Choice(
                "retreat",
                EncounterChoiceKind.Retreat,
                "Отступить",
                0,
                Outcome(
                    "leave",
                    100,
                    EncounterEffect.Notice(
                        "Вы оставляете обломки дрейфовать дальше."),
                    EncounterEffect.Fuel(-1))),
        };

        return new EncounterDefinition(
            MissingShipId,
            "Пропавший корабль: обломки",
            EncounterKind.MissingShip,
            EncounterRarity.Uncommon,
            EncounterFaction.None,
            EncounterAnchor.StarOrbit,
            weight: 55,
            cooldownSeconds: 300,
            lifetimeSeconds: 180,
            minRadiusAu: 0.0004,
            maxRadiusAu: 0.0015,
            signalRadiusAu: 4.5,
            interactionRadiusAu: 1.3,
            signature: 35,
            telegraphText:
                "На орбите вращаются обломки пропавшего корабля. Чёрный ящик ещё подаёт голос.",
            description:
                "В бортовом журнале не хватает последней страницы, зато она есть в памяти чёрного ящика.",
            choices,
            timeoutChoiceIndex: 2);
    }

    private static EncounterDefinition BuildFaunaMigration()
    {
        EncounterChoiceDef[] choices =
        {
            Choice(
                "investigate",
                EncounterChoiceKind.Investigate,
                "Пройти сквозь косяк",
                4000,
                Outcome(
                    "song",
                    60,
                    EncounterEffect.Notice(
                        "Косяк расступается и оставляет после себя биообразец и запись песни."),
                    EncounterEffect.Cargo(1),
                    EncounterEffect.Discovery("fauna_song"),
                    EncounterEffect.Joke("Существа приняли ваш корабль за крупную рыбу и вежливо пропустили.")),
                Outcome(
                    "collision",
                    40,
                    EncounterEffect.Notice(
                        "Одно из существ решает проверить обшивку на прочность."),
                    EncounterEffect.HullDamage(6),
                    EncounterEffect.Fuel(-3))),
            Choice(
                "scan",
                EncounterChoiceKind.Scan,
                "Записать песню косяка",
                1200,
                Outcome(
                    "echo",
                    80,
                    EncounterEffect.Notice(
                        "Песня косяка записана; сканер на минуту перестаёт врать."),
                    EncounterEffect.Discovery("fauna_migration_log")),
                Outcome(
                    "noise",
                    20,
                    EncounterEffect.Notice(
                        "Песня оказывается слишком громкой для ваших антенн."),
                    EncounterEffect.Fuel(-2))),
            Choice(
                "retreat",
                EncounterChoiceKind.Retreat,
                "Обойти стороной",
                0,
                Outcome(
                    "detour",
                    100,
                    EncounterEffect.Notice(
                        "Вы обходите косяк по дуге. Существа не возражают."))),
        };

        return new EncounterDefinition(
            FaunaMigrationId,
            "Миграция фауны: косяк",
            EncounterKind.FaunaMigration,
            EncounterRarity.Common,
            EncounterFaction.None,
            EncounterAnchor.StarOrbit,
            weight: 85,
            cooldownSeconds: 240,
            lifetimeSeconds: 150,
            minRadiusAu: 0.02,
            maxRadiusAu: 0.06,
            signalRadiusAu: 6.0,
            interactionRadiusAu: 2.0,
            signature: 80,
            telegraphText:
                "Огромный косяк космических существ идёт по орбите. Их песня сбивает показания сканера.",
            description:
                "Существа мигрируют к месту, где тишина громче; их стая занимает заметный объём пространства.",
            choices,
            timeoutChoiceIndex: 2);
    }

    private static EncounterDefinition BuildPilgrimFlotilla()
    {
        EncounterChoiceDef[] choices =
        {
            Choice(
                "help",
                EncounterChoiceKind.Help,
                "Поделиться топливом",
                2000,
                Outcome(
                    "blessing",
                    60,
                    EncounterEffect.Notice(
                        "Пилигримы благодарят вас и молятся за ваш бак."),
                    EncounterEffect.Fuel(-4),
                    EncounterEffect.Reputation(EncounterFaction.Pilgrims, 12),
                    EncounterEffect.Discovery("pilgrim_blessing")),
                Outcome(
                    "siphon",
                    40,
                    EncounterEffect.Notice(
                        "Шланг пилигримов случайно остаётся подключённым дольше обещанного."),
                    EncounterEffect.Fuel(-7),
                    EncounterEffect.Reputation(EncounterFaction.Pilgrims, -3))),
            Choice(
                "trade",
                EncounterChoiceKind.Trade,
                "Купить реликвию",
                2500,
                Outcome(
                    "relic",
                    55,
                    EncounterEffect.Notice(
                        "Реликвия оказывается настоящей деталью старого корабля."),
                    EncounterEffect.Credits(-40),
                    EncounterEffect.Cargo(1),
                    EncounterEffect.Reputation(EncounterFaction.Pilgrims, 4)),
                Outcome(
                    "fake",
                    45,
                    EncounterEffect.Notice(
                        "Реликвия делает то, что и положено: тихо лежит в трюме."),
                    EncounterEffect.Credits(-55),
                    EncounterEffect.Joke("Продавец клянётся, что это ключ от шлюза Архитектора."))),
            Choice(
                "retreat",
                EncounterChoiceKind.Retreat,
                "Попрощаться",
                0,
                Outcome(
                    "wave",
                    100,
                    EncounterEffect.Notice(
                        "Пилигримы машут вслед и продолжают петь."))),
        };

        return new EncounterDefinition(
            PilgrimFlotillaId,
            "Пилигримы «Прихода»",
            EncounterKind.Pilgrims,
            EncounterRarity.Uncommon,
            EncounterFaction.Pilgrims,
            EncounterAnchor.FixedPoint,
            weight: 50,
            cooldownSeconds: 300,
            lifetimeSeconds: 180,
            minRadiusAu: 0.0005,
            maxRadiusAu: 0.0018,
            signalRadiusAu: 4.0,
            interactionRadiusAu: 1.5,
            signature: 45,
            telegraphText:
                "Флотилия «Прихода» просит благословения и топлива. Они уверяют, что путь недалёк.",
            description:
                "Несколько старых кораблей идут к святыне без карты; на борту поют гимн возвращения.",
            choices,
            timeoutChoiceIndex: 2);
    }

    private static EncounterDefinition BuildSyndicateSmugglers()
    {
        EncounterChoiceDef[] choices =
        {
            Choice(
                "trade",
                EncounterChoiceKind.Trade,
                "Купить контрабанду",
                3500,
                Outcome(
                    "deal",
                    65,
                    EncounterEffect.Notice(
                        "Товар в трюме; Синдикат доволен и исчезает."),
                    EncounterEffect.Credits(-60),
                    EncounterEffect.Cargo(3),
                    EncounterEffect.Reputation(EncounterFaction.Syndicate, 5)),
                Outcome(
                    "counterfeit",
                    35,
                    EncounterEffect.Notice(
                        "Половина ящиков оказывается пустой, а счёт — полным."),
                    EncounterEffect.Credits(-80),
                    EncounterEffect.Reputation(EncounterFaction.Syndicate, -4),
                    EncounterEffect.Joke("Синдикат называет это «свободным наполнением тары»."))),
            Choice(
                "scan",
                EncounterChoiceKind.Scan,
                "Просканировать трюм",
                1500,
                Outcome(
                    "manifest",
                    80,
                    EncounterEffect.Notice(
                        "Скан выдаёт накладную и страховочную ведомость Синдиката."),
                    EncounterEffect.Discovery("syndicate_manifest")),
                Outcome(
                    "jammed",
                    20,
                    EncounterEffect.Notice(
                        "Синдикат глушит сканер и посылает вас подальше."),
                    EncounterEffect.Fuel(-3))),
            Choice(
                "attack",
                EncounterChoiceKind.Attack,
                "Потребовать пошлину",
                5000,
                Outcome(
                    "loot",
                    45,
                    EncounterEffect.Notice(
                        "Синдикат откупается кредитами и одним ящиком."),
                    EncounterEffect.Credits(90),
                    EncounterEffect.Cargo(1),
                    EncounterEffect.Reputation(EncounterFaction.Syndicate, -10),
                    EncounterEffect.Reputation(EncounterFaction.Order, 6)),
                Outcome(
                    "return_fire",
                    55,
                    EncounterEffect.Notice(
                        "Синдикат отвечает точнее, чем вы ожидали."),
                    EncounterEffect.HullDamage(9),
                    EncounterEffect.Fuel(-5),
                    EncounterEffect.Reputation(EncounterFaction.Syndicate, -6))),
            Choice(
                "retreat",
                EncounterChoiceKind.Retreat,
                "Уйти",
                0,
                Outcome(
                    "leave",
                    100,
                    EncounterEffect.Notice(
                        "Синдикат провожает вас вежливым молчанием."))),
        };

        return new EncounterDefinition(
            SyndicateSmugglersId,
            "Контрабандисты Синдиката",
            EncounterKind.Smugglers,
            EncounterRarity.Uncommon,
            EncounterFaction.Syndicate,
            EncounterAnchor.FixedPoint,
            weight: 55,
            cooldownSeconds: 300,
            lifetimeSeconds: 150,
            minRadiusAu: 0.0003,
            maxRadiusAu: 0.0012,
            signalRadiusAu: 3.5,
            interactionRadiusAu: 1.2,
            signature: 40,
            telegraphText:
                "Корабль Синдиката Пустоты предлагает «логистическую сделку» прямо на месте.",
            description:
                "Независимый предприниматель в сфере свободного перемещения чужих грузов. Документы — по запросу.",
            choices,
            timeoutChoiceIndex: 3);
    }

    private static EncounterDefinition BuildOrderPatrol()
    {
        EncounterChoiceDef[] choices =
        {
            Choice(
                "investigate",
                EncounterChoiceKind.Investigate,
                "Пройти досмотр",
                2000,
                Outcome(
                    "clean",
                    70,
                    EncounterEffect.Notice(
                        "Инспектор не находит ереси и берёт только канцелярский сбор."),
                    EncounterEffect.Credits(-25),
                    EncounterEffect.Reputation(EncounterFaction.Order, 5)),
                Outcome(
                    "fine",
                    30,
                    EncounterEffect.Notice(
                        "Инспектор находит нарушение в документах, которых у вас нет."),
                    EncounterEffect.Credits(-60),
                    EncounterEffect.Reputation(EncounterFaction.Order, -5),
                    EncounterEffect.Joke("Штраф выписан на имя «неизвестный нарушитель» и передан вам."))),
            Choice(
                "help",
                EncounterChoiceKind.Help,
                "Пожертвовать на Мануалы",
                1500,
                Outcome(
                    "seal",
                    60,
                    EncounterEffect.Notice(
                        "Орден выдаёт печать благочестия и не задаёт лишних вопросов."),
                    EncounterEffect.Credits(-40),
                    EncounterEffect.Reputation(EncounterFaction.Order, 10),
                    EncounterEffect.Discovery("order_seal")),
                Outcome(
                    "suspicion",
                    40,
                    EncounterEffect.Notice(
                        "Инспектор подозрительно пересчитывает ваши молитвы."),
                    EncounterEffect.Credits(-40),
                    EncounterEffect.Reputation(EncounterFaction.Order, -2))),
            Choice(
                "retreat",
                EncounterChoiceKind.Retreat,
                "Уклониться от досмотра",
                4500,
                Outcome(
                    "escape",
                    50,
                    EncounterEffect.Notice(
                        "Вы уходите на форсаже, пока патруль сверяет список."),
                    EncounterEffect.Fuel(-4),
                    EncounterEffect.Reputation(EncounterFaction.Order, -4)),
                Outcome(
                    "caught",
                    50,
                    EncounterEffect.Notice(
                        "Патруль догоняет вас и выписывает протокол с ущербом."),
                    EncounterEffect.HullDamage(4),
                    EncounterEffect.Fuel(-3),
                    EncounterEffect.Reputation(EncounterFaction.Order, -8))),
        };

        return new EncounterDefinition(
            OrderPatrolId,
            "Патруль Ордена: инспекция",
            EncounterKind.Patrol,
            EncounterRarity.Common,
            EncounterFaction.Order,
            EncounterAnchor.PlanetBody,
            weight: 80,
            cooldownSeconds: 240,
            lifetimeSeconds: 150,
            minRadiusAu: 0.0003,
            maxRadiusAu: 0.001,
            signalRadiusAu: 4.2,
            interactionRadiusAu: 1.4,
            signature: 50,
            telegraphText:
                "Патруль Ордена Хранителей требует остановиться для проверки трюма и помыслов.",
            description:
                "Инспекция помнит, что знание — грех на максималках, и проверяет, не читали ли вы лишнего.",
            choices,
            timeoutChoiceIndex: 2);
    }

    private static EncounterDefinition BuildTradeCaravan()
    {
        EncounterChoiceDef[] choices =
        {
            Choice(
                "trade",
                EncounterChoiceKind.Trade,
                "Обменять груз",
                1800,
                Outcome(
                    "bargain",
                    70,
                    EncounterEffect.Notice(
                        "Караван уступает два ящика по честной цене."),
                    EncounterEffect.Credits(-35),
                    EncounterEffect.Cargo(2),
                    EncounterEffect.Reputation(EncounterFaction.Syndicate, 4)),
                Outcome(
                    "overprice",
                    30,
                    EncounterEffect.Notice(
                        "После торга вы платите больше, а получаете меньше."),
                    EncounterEffect.Credits(-45),
                    EncounterEffect.Cargo(1))),
            Choice(
                "help",
                EncounterChoiceKind.Help,
                "Помочь буксиру",
                3000,
                Outcome(
                    "tug_fixed",
                    60,
                    EncounterEffect.Notice(
                        "Буксир починен, караван благодарит вас топливом и кредитами."),
                    EncounterEffect.Credits(35),
                    EncounterEffect.Fuel(-3),
                    EncounterEffect.Reputation(EncounterFaction.Syndicate, 8)),
                Outcome(
                    "snap",
                    40,
                    EncounterEffect.Notice(
                        "Трос лопается и хлещет по обшивке."),
                    EncounterEffect.HullDamage(5),
                    EncounterEffect.Fuel(-3),
                    EncounterEffect.Reputation(EncounterFaction.Syndicate, -2))),
            Choice(
                "retreat",
                EncounterChoiceKind.Retreat,
                "Идти дальше",
                0,
                Outcome(
                    "leave",
                    100,
                    EncounterEffect.Notice(
                        "Караван уходит к следующей станции."))),
        };

        return new EncounterDefinition(
            TradeCaravanId,
            "Торговый караван с буксиром",
            EncounterKind.Caravan,
            EncounterRarity.Common,
            EncounterFaction.Syndicate,
            EncounterAnchor.FixedPoint,
            weight: 90,
            cooldownSeconds: 180,
            lifetimeSeconds: 180,
            minRadiusAu: 0.001,
            maxRadiusAu: 0.004,
            signalRadiusAu: 5.0,
            interactionRadiusAu: 1.6,
            signature: 65,
            telegraphText:
                "Караван с буксиром предлагает обмен. Буксир просит не смотреть на его счётчик топлива.",
            description:
                "Несколько транспортных кораблей и один упрямый буксир держат курс между станциями.",
            choices,
            timeoutChoiceIndex: 2);
    }

    private static EncounterDefinition BuildStrangeProbe()
    {
        EncounterChoiceDef[] choices =
        {
            Choice(
                "scan",
                EncounterChoiceKind.Scan,
                "Сканировать зонд",
                1200,
                Outcome(
                    "telemetry",
                    80,
                    EncounterEffect.Notice(
                        "Зонд передаёт телеметрию и координаты давно исчезнувшей станции."),
                    EncounterEffect.Discovery("probe_telemetry")),
                Outcome(
                    "feedback",
                    20,
                    EncounterEffect.Notice(
                        "Зонд отвечает импульсом, который выбивает предохранитель."),
                    EncounterEffect.Fuel(-3),
                    EncounterEffect.HullDamage(2))),
            Choice(
                "investigate",
                EncounterChoiceKind.Investigate,
                "Забрать зонд на борт",
                3500,
                Outcome(
                    "core",
                    55,
                    EncounterEffect.Notice(
                        "Внутри зонда — источник питания и запись на незнакомом языке."),
                    EncounterEffect.Credits(70),
                    EncounterEffect.Discovery("probe_core"),
                    EncounterEffect.Joke("Зонд продолжает слать простые числа уже в трюме.")),
                Outcome(
                    "defense",
                    45,
                    EncounterEffect.Notice(
                        "Зонд принимает шлюз за угрозу и разряжается в обшивку."),
                    EncounterEffect.HullDamage(8),
                    EncounterEffect.Fuel(-4))),
            Choice(
                "retreat",
                EncounterChoiceKind.Retreat,
                "Не трогать",
                0,
                Outcome(
                    "ignore",
                    100,
                    EncounterEffect.Notice(
                        "Зонд провожает вас очередным простым числом."))),
        };

        return new EncounterDefinition(
            StrangeProbeId,
            "Странный зонд",
            EncounterKind.StrangeProbe,
            EncounterRarity.Rare,
            EncounterFaction.None,
            EncounterAnchor.StarOrbit,
            weight: 25,
            cooldownSeconds: 600,
            lifetimeSeconds: 200,
            minRadiusAu: 0.0002,
            maxRadiusAu: 0.0009,
            signalRadiusAu: 3.8,
            interactionRadiusAu: 1.0,
            signature: 30,
            telegraphText:
                "Неизвестный зонд шлёт последовательность простых чисел и ждёт ответа.",
            description:
                "Ни маркировки, ни производителя: только корпус, антенна и вежливое ожидание.",
            choices,
            timeoutChoiceIndex: 2);
    }
}
