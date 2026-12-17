using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Horror;

/// <summary>
/// Каталог жутких рас и существ Phase 0: 10 видов, их внешность, поведение, звуки, запах, следы,
/// иерархия, слабые места, страхи и реакции на свет/огонь/шум/запах/крест/реликвии/укрытие.
/// </summary>
/// <remarks>
/// <para>
/// Все расы по умолчанию агрессивны и враждебны ко всем, включая Сектантов; союз невозможен.
/// Каталог — чистые данные: без движка, без системных часов и без случайности.
/// </para>
/// <para>
/// Добавление расы требует уникального ASCII-слага, покрытия всех <see cref="HorrorStimulus"/>
/// и пяти предупреждений по стадиям; изменение состава требует <see cref="HorrorSeeds.ContentVersion"/>++.
/// </para>
/// </remarks>
public static class HorrorCatalog
{
    /// <summary>Слаг расы «Шёпотники».</summary>
    public const string WhisperKinId = "whisper_kin";

    /// <summary>Слаг расы «Тот, кто сбоку».</summary>
    public const string SideLurkerId = "side_lurker";

    /// <summary>Слаг расы «Подменыши».</summary>
    public const string SkinWearerId = "skin_wearer";

    /// <summary>Слаг расы «Иглостая стая».</summary>
    public const string NeedleSwarmId = "needle_swarm";

    /// <summary>Слаг расы «Червь-в-кишках».</summary>
    public const string GutWormId = "gut_worm";

    /// <summary>Слаг расы «Красный хор».</summary>
    public const string RedChoirId = "red_choir";

    /// <summary>Слаг расы «Дети пустоты».</summary>
    public const string VoidChildrenId = "void_children";

    /// <summary>Слаг расы «Ржавый святой».</summary>
    public const string RustSaintId = "rust_saint";

    /// <summary>Слаг расы «Счётчик».</summary>
    public const string TallyManId = "tally_man";

    /// <summary>Слаг расы «Пожиратель фонарей».</summary>
    public const string LanternEaterId = "lantern_eater";

    private static readonly HorrorRaceDefinition[] Definitions =
    {
        new()
        {
            Id = WhisperKinId,
            Name = "Шёпотники",
            Epithet = "Те, кто говорит твоим голосом",
            Kind = HorrorRaceKind.Whisperer,
            Appearance = "Слишком высокие и слишком тонкие. Лиц нет — только рябь кожи, повторяющая лицо того, кто смотрит.",
            Behavior = "Держатся на границе света и повторяют разговоры экипажа, вставляя фразы, которых никто не произносил.",
            Sounds = "Шёпот в вентиляции, обрывки имён, смех на полтона ниже.",
            Smell = "Мокрая пыль и старая бумага.",
            Tracks = "Тонкие борозды в пыли, будто кто-то шёл на цыпочках и считал шаги.",
            Lore = "Считается, что Шёпотники не трогают молчащих. Проверить это никто не захотел — даже сектантские проповедники обходят такие места стороной.",
            Threat = HorrorThreat.Severe,
            Traits = HorrorTraits.Whispers | HorrorTraits.CopiesVoices | HorrorTraits.Asymmetric,
            Dread = 78,
            Aggression = 86,
            Cruelty = 82,
            Cunning = 90,
            Weight = 60,
            PackMin = 3,
            PackMax = 9,
            AlphaLed = true,
            AlphaTitle = "Первый голос",
            Weaknesses = new[] { "Прямой свет", "Открытый огонь", "Освящённый символ" },
            Fears = new[] { "Свет в лицо", "Собственный записанный голос" },
            Reactions = new[]
            {
                Reaction(HorrorStimulus.Light, HorrorReaction.Repelled, 650, "Свет рвёт шёпот на обрывки."),
                Reaction(HorrorStimulus.Fire, HorrorReaction.Repelled, 800, "Огонь они не переносят."),
                Reaction(HorrorStimulus.Noise, HorrorReaction.Attracted, 500, "Громкие голоса — приглашение."),
                Reaction(HorrorStimulus.Scent, HorrorReaction.Neutral, 300, "Запах почти не важен."),
                Reaction(HorrorStimulus.Cross, HorrorReaction.Repelled, 700, "Знак Ордена заставляет замолчать."),
                Reaction(HorrorStimulus.Relic, HorrorReaction.Repelled, 900, "Реликвии для них — боль."),
                Reaction(HorrorStimulus.Cover, HorrorReaction.Neutral, 300, "Укрытие помогает, пока ты молчишь."),
            },
            Sites = new[] { HorrorSiteKind.Cave, HorrorSiteKind.Ruins, HorrorSiteKind.PlanetSurface, HorrorSiteKind.AnomalousSignal },
            Biomes = new[] { HorrorBiome.Rocky, HorrorBiome.Ice, HorrorBiome.Toxic, HorrorBiome.Void },
            Warnings = new[]
            {
                "В пыли — цепочка тонких следов. Она начинается у тебя за спиной.",
                "В вентиляции кто-то повторяет твоё имя. С паузой не в том месте.",
                "Шёпот стих. У них тишина означает, что они уже рядом.",
                "Сзади шорох шагов без веса. Не оборачивайся — беги.",
                "Тебя ведут в темноту, и кто-то впереди считает шаги вслух.",
            },
            NightAffinityPermille = 2200,
            StormAffinityPermille = 1400,
            EscalationPermille = 900,
            CaptureChancePermille = 380,
            KillAppetitePermille = 350,
            EscapeBaseChancePermille = 420,
            RansomInterestPermille = 0,
            HostilityToAllScore = -1000,
            HostilityToSectantsScore = -1000,
            TrophyId = "trophy_whisper_bell",
        },
        new()
        {
            Id = SideLurkerId,
            Name = "Тот, кто сбоку",
            Epithet = "Не смотри в глаза — их у него три",
            Kind = HorrorRaceKind.Stalker,
            Appearance = "Слишком много суставов и одна рука длиннее другой. Когда поворачивается, видно: с той стороны глаза нет.",
            Behavior = "Никогда не подходит спереди. Ждёт, пока ты посмотришь в сторону, и оказывается сбоку.",
            Sounds = "Сухой щёлк, будто кто-то разминает пальцы перед работой.",
            Smell = "Ржавчина и перегретая электроника.",
            Tracks = "Следы босых ног, но ступни повёрнуты не в ту сторону.",
            Lore = "Инструкция выживших состоит из трёх слов: не смотри в глаза. Четвёртое слово — «беги» — произнести обычно не успевают.",
            Threat = HorrorThreat.Severe,
            Traits = HorrorTraits.Asymmetric | HorrorTraits.NeverLookInEyes | HorrorTraits.PlaysWithPrey,
            Dread = 90,
            Aggression = 93,
            Cruelty = 96,
            Cunning = 70,
            Weight = 45,
            PackMin = 1,
            PackMax = 1,
            Weaknesses = new[] { "Огонь", "Реликвии", "Собственная тень" },
            Fears = new[] { "Освящённые реликвии", "Открытое пламя" },
            Reactions = new[]
            {
                Reaction(HorrorStimulus.Light, HorrorReaction.Neutral, 400, "Свет его не пугает, но выдаёт тебя."),
                Reaction(HorrorStimulus.Fire, HorrorReaction.Repelled, 600, "Огонь держит дистанцию."),
                Reaction(HorrorStimulus.Noise, HorrorReaction.Attracted, 350, "Шум подсказывает, где ты."),
                Reaction(HorrorStimulus.Scent, HorrorReaction.Attracted, 600, "Идёт по запаху уверенно."),
                Reaction(HorrorStimulus.Cross, HorrorReaction.Enraged, 400, "Знак Ордена его злит."),
                Reaction(HorrorStimulus.Relic, HorrorReaction.Terrified, 650, "Настоящая реликвия обращает его в бегство."),
                Reaction(HorrorStimulus.Cover, HorrorReaction.Ignored, 350, "Укрытие почти не помогает: он и так сбоку."),
            },
            Sites = new[] { HorrorSiteKind.PlanetSurface, HorrorSiteKind.Ruins, HorrorSiteKind.Cave },
            Biomes = new[] { HorrorBiome.Rocky, HorrorBiome.Desert, HorrorBiome.Jungle, HorrorBiome.Volcanic },
            Warnings = new[]
            {
                "Кто-то стоит сбоку от тени. Тень не совпадает с тобой.",
                "Тихий щёлк за плечом. Не поворачивайся всем корпусом.",
                "Оно уже сбоку. Смотри в пол, только не в глаза.",
                "Шаги вразнобой: четыре ноги, две из них лишние.",
                "Тебя тащат боком, чтобы ты не видел, куда.",
            },
            NightAffinityPermille = 2600,
            StormAffinityPermille = 1500,
            EscalationPermille = 1100,
            CaptureChancePermille = 520,
            KillAppetitePermille = 650,
            EscapeBaseChancePermille = 350,
            RansomInterestPermille = 0,
            HostilityToAllScore = -1000,
            HostilityToSectantsScore = -1000,
            TrophyId = "trophy_side_eye",
        },
        new()
        {
            Id = SkinWearerId,
            Name = "Подменыши",
            Epithet = "Ношу твоё лицо аккуратнее, чем ты",
            Kind = HorrorRaceKind.Mimic,
            Appearance = "Выглядит как твой напарник. Чуть-чуть не так сидит куртка и слишком ровно дышит.",
            Behavior = "Носит чужие лица, повторяет привычки, а потом уводит туда, где нет свидетелей.",
            Sounds = "Твой собственный голос, произносящий фразы, которых ты не говорил.",
            Smell = "Чужой парфюм поверх запаха мокрой кожи.",
            Tracks = "Два комплекта следов: один твой, второй идеально повторяет твой.",
            Lore = "Подменыши появились в дрейфующих колониях, где никто не помнит, сколько людей было на борту изначально. В журналах число пассажиров всегда «уточняется».",
            Threat = HorrorThreat.Severe,
            Traits = HorrorTraits.Mimicry | HorrorTraits.CopiesVoices | HorrorTraits.Whispers,
            Dread = 84,
            Aggression = 88,
            Cruelty = 90,
            Cunning = 96,
            Weight = 50,
            PackMin = 1,
            PackMax = 2,
            Weaknesses = new[] { "Свет в лицо", "Вопрос, на который знает ответ только настоящий напарник", "Огонь" },
            Fears = new[] { "Разоблачение", "Открытый огонь" },
            Reactions = new[]
            {
                Reaction(HorrorStimulus.Light, HorrorReaction.Repelled, 450, "Свет показывает шов на лице."),
                Reaction(HorrorStimulus.Fire, HorrorReaction.Repelled, 700, "Огонь портит костюм."),
                Reaction(HorrorStimulus.Noise, HorrorReaction.Neutral, 300, "Шум ему безразличен."),
                Reaction(HorrorStimulus.Scent, HorrorReaction.Ignored, 500, "Запах он подделывает."),
                Reaction(HorrorStimulus.Cross, HorrorReaction.Repelled, 350, "Символ сбивает с роли."),
                Reaction(HorrorStimulus.Relic, HorrorReaction.Repelled, 400, "Реликвия обнажает подмену."),
                Reaction(HorrorStimulus.Cover, HorrorReaction.Attracted, 400, "Уединение — его приглашение."),
            },
            Sites = new[] { HorrorSiteKind.DriftingShip, HorrorSiteKind.Ruins, HorrorSiteKind.PlanetSurface },
            Biomes = new[] { HorrorBiome.Rocky, HorrorBiome.Oceanic, HorrorBiome.Jungle, HorrorBiome.Void },
            Warnings = new[]
            {
                "На стене два одинаковых отпечатка ладони. Один — твой.",
                "Напарник называет тебя старым позывным, который знал только один человек.",
                "За дверью — тишина. Слишком ровное дыхание.",
                "Шаги повторяют твои с задержкой в полсекунды.",
                "Тебя ведут под руку и говорят твоим голосом, что всё в порядке.",
            },
            NightAffinityPermille = 1800,
            StormAffinityPermille = 1200,
            EscalationPermille = 1000,
            CaptureChancePermille = 450,
            KillAppetitePermille = 400,
            EscapeBaseChancePermille = 380,
            RansomInterestPermille = 100,
            IsNegotiable = true,
            HostilityToAllScore = -900,
            HostilityToSectantsScore = -1000,
            TrophyId = "trophy_worn_face",
        },
        new()
        {
            Id = NeedleSwarmId,
            Name = "Иглостая стая",
            Epithet = "Считает тебя ульем",
            Kind = HorrorRaceKind.Swarm,
            Appearance = "Облако тонких тел на грани видимости; в свете фонаря — тысячи игл, летящих строем.",
            Behavior = "Нападает всей стаей, заходит в щели, забивает фильтры, ищет тёплое.",
            Sounds = "Сухой шелест, как дождь по жести, только дождя нет.",
            Smell = "Озон и сладкая гниль.",
            Tracks = "Мелкие проколы на всём, что мягче камня.",
            Lore = "Стая не имеет вожака в привычном смысле: матка сидит глубже, и её никто не видел. Убить матку — значит разом оглушить тысячи тел.",
            Threat = HorrorThreat.Serious,
            Traits = HorrorTraits.Swarm | HorrorTraits.Asymmetric | HorrorTraits.StalksByScent,
            Dread = 72,
            Aggression = 95,
            Cruelty = 84,
            Cunning = 50,
            Weight = 70,
            PackMin = 12,
            PackMax = 60,
            AlphaLed = true,
            AlphaTitle = "Матка",
            Weaknesses = new[] { "Огонь", "Герметичный костюм", "Сирена, сбивающая строй" },
            Fears = new[] { "Открытый огонь", "Холод" },
            Reactions = new[]
            {
                Reaction(HorrorStimulus.Light, HorrorReaction.Attracted, 500, "Свет собирает стаю плотнее."),
                Reaction(HorrorStimulus.Fire, HorrorReaction.Repelled, 900, "Огонь выжигает строй."),
                Reaction(HorrorStimulus.Noise, HorrorReaction.Neutral, 350, "Шелест перекрывает шум."),
                Reaction(HorrorStimulus.Scent, HorrorReaction.Attracted, 700, "Тёплый запах — цель."),
                Reaction(HorrorStimulus.Cross, HorrorReaction.Ignored, 400, "Символы им непонятны."),
                Reaction(HorrorStimulus.Relic, HorrorReaction.Repelled, 450, "Реликвия почему-то их разгоняет."),
                Reaction(HorrorStimulus.Cover, HorrorReaction.Ignored, 400, "Щели — их дом."),
            },
            Sites = new[] { HorrorSiteKind.Cave, HorrorSiteKind.PlanetSurface, HorrorSiteKind.Ruins },
            Biomes = new[] { HorrorBiome.Jungle, HorrorBiome.Desert, HorrorBiome.Toxic, HorrorBiome.Volcanic },
            Warnings = new[]
            {
                "Мелкие проколы на рукаве. Ты не замечал, когда это случилось.",
                "Шелест дождя по жести. Небо чистое.",
                "Шелест приближается стеной. Не стой на открытом.",
                "Воздух гудит. Иглы уже в костюме, ищут шов.",
                "Тебя несут, как мешок, и вокруг всё шелестит.",
            },
            NightAffinityPermille = 1700,
            StormAffinityPermille = 1900,
            EscalationPermille = 1300,
            CaptureChancePermille = 300,
            KillAppetitePermille = 700,
            EscapeBaseChancePermille = 450,
            RansomInterestPermille = 0,
            HostilityToAllScore = -1000,
            HostilityToSectantsScore = -1000,
            TrophyId = "trophy_needle_queen",
        },
        new()
        {
            Id = GutWormId,
            Name = "Червь-в-кишках",
            Epithet = "Он уже внутри, просто вежливо ждёт",
            Kind = HorrorRaceKind.Parasite,
            Appearance = "Сначала кажется, что у человека просто болит живот. Потом он улыбается не своей улыбкой.",
            Behavior = "Живёт внутри носителя, шепчет ему мысли и выводит к другим людям. Заражённый не считает себя заражённым.",
            Sounds = "Тишина. Потом — чужой голос из твоего собственного рта.",
            Smell = "Металл и сладкое, как от приторного сиропа.",
            Tracks = "Никаких следов. Только люди, которые перестали есть и перестали спать.",
            Lore = "Ксенобиологи спорят, паразит это или симбионт. Спорящие тоже перестали есть и спать.",
            Threat = HorrorThreat.Severe,
            Traits = HorrorTraits.Parasite | HorrorTraits.Whispers | HorrorTraits.Mimicry,
            Dread = 92,
            Aggression = 84,
            Cruelty = 78,
            Cunning = 88,
            Weight = 35,
            PackMin = 1,
            PackMax = 3,
            Weaknesses = new[] { "Огонь и стерилизация", "Биометрия и сканер", "Обряд очищения" },
            Fears = new[] { "Огонь", "Стерилизация" },
            Reactions = new[]
            {
                Reaction(HorrorStimulus.Light, HorrorReaction.Repelled, 250, "Свет неприятен, но не решает."),
                Reaction(HorrorStimulus.Fire, HorrorReaction.Terrified, 800, "Огонь уничтожает носителя вместе с ним."),
                Reaction(HorrorStimulus.Noise, HorrorReaction.Ignored, 400, "Шум он пропускает."),
                Reaction(HorrorStimulus.Scent, HorrorReaction.Neutral, 350, "Запах выдаёт носителя."),
                Reaction(HorrorStimulus.Cross, HorrorReaction.Repelled, 550, "Символ вызывает у носителя панику."),
                Reaction(HorrorStimulus.Relic, HorrorReaction.Repelled, 600, "Реликвия заставляет его отступить."),
                Reaction(HorrorStimulus.Cover, HorrorReaction.Ignored, 400, "Прятаться бессмысленно: он уже внутри."),
            },
            Sites = new[] { HorrorSiteKind.DriftingShip, HorrorSiteKind.PlanetSurface, HorrorSiteKind.Cave },
            Biomes = new[] { HorrorBiome.Toxic, HorrorBiome.Jungle, HorrorBiome.Oceanic, HorrorBiome.Radioactive },
            Warnings = new[]
            {
                "Ты не помнишь, когда последний раз ел. И не хочешь.",
                "Кто-то твоим голосом просит открыть дверь. Ты ещё ничего не сказал.",
                "В отсеке тихо, и все смотрят в одну сторону. В твою.",
                "Ноги идут сами. Ты просто смотришь, куда.",
                "Тебя ведут к остальным, и все улыбаются одинаково.",
            },
            NightAffinityPermille = 1400,
            StormAffinityPermille = 1200,
            EscalationPermille = 800,
            CaptureChancePermille = 420,
            KillAppetitePermille = 300,
            EscapeBaseChancePermille = 400,
            RansomInterestPermille = 0,
            HostilityToAllScore = -1000,
            HostilityToSectantsScore = -900,
            TrophyId = "trophy_worm_sample",
        },
        new()
        {
            Id = RedChoirId,
            Name = "Красный хор",
            Epithet = "Поёт, пока режет",
            Kind = HorrorRaceKind.CannibalCult,
            Appearance = "Люди в мокрых балахонах, сшитых из чужой одежды. Поют в унисон, даже когда режут.",
            Behavior = "Окружают, поют, предлагают присоединиться. Отказ считают согласием.",
            Sounds = "Хор без слов, ровно на той ноте, от которой ломит зубы.",
            Smell = "Сырое мясо, ладан и дешёвый спирт.",
            Tracks = "Круги из камней и кости, уложенные аккуратно, как столовые приборы.",
            Lore = "Красный хор не признаёт ни Орден, ни Приход, ни Сектантов. Последние пробовали договориться — хор спел им то же, что и всем.",
            Threat = HorrorThreat.Severe,
            Traits = HorrorTraits.CannibalCult | HorrorTraits.Whispers | HorrorTraits.AlphaLed | HorrorTraits.PlaysWithPrey,
            Dread = 86,
            Aggression = 91,
            Cruelty = 100,
            Cunning = 65,
            Weight = 55,
            PackMin = 4,
            PackMax = 12,
            AlphaLed = true,
            AlphaTitle = "Запевала",
            Weaknesses = new[] { "Огонь", "Сбивающий ритм громкий шум", "Укрытие вне круга" },
            Fears = new[] { "Тишина", "Огонь" },
            Reactions = new[]
            {
                Reaction(HorrorStimulus.Light, HorrorReaction.Enraged, 400, "Свет мешает петь."),
                Reaction(HorrorStimulus.Fire, HorrorReaction.Repelled, 550, "Огонь разрывает круг."),
                Reaction(HorrorStimulus.Noise, HorrorReaction.Attracted, 600, "Громкий ритм они принимают за приглашение."),
                Reaction(HorrorStimulus.Scent, HorrorReaction.Attracted, 500, "Запах крови для них — нота."),
                Reaction(HorrorStimulus.Cross, HorrorReaction.Enraged, 600, "Чужой символ оскорбляет хор."),
                Reaction(HorrorStimulus.Relic, HorrorReaction.Attracted, 400, "Реликвию хотят разобрать на части."),
                Reaction(HorrorStimulus.Cover, HorrorReaction.Neutral, 300, "Вне круга можно переждать."),
            },
            Sites = new[] { HorrorSiteKind.Ruins, HorrorSiteKind.Cave, HorrorSiteKind.PlanetSurface },
            Biomes = new[] { HorrorBiome.Jungle, HorrorBiome.Desert, HorrorBiome.Volcanic, HorrorBiome.Rocky },
            Warnings = new[]
            {
                "Кто-то аккуратно разложил кости вокруг твоего лагеря.",
                "Из темноты доносится хор без слов. Он не фальшивит.",
                "Пение приближается с двух сторон. Круг почти замкнут.",
                "Хор затих — значит, они уже стоят вокруг.",
                "Тебя ведут в круг и просят подпевать.",
            },
            NightAffinityPermille = 2000,
            StormAffinityPermille = 1300,
            EscalationPermille = 950,
            CaptureChancePermille = 500,
            KillAppetitePermille = 600,
            EscapeBaseChancePermille = 340,
            RansomInterestPermille = 50,
            IsNegotiable = true,
            HostilityToAllScore = -1000,
            HostilityToSectantsScore = -1000,
            TrophyId = "trophy_choir_bell",
        },
        new()
        {
            Id = VoidChildrenId,
            Name = "Дети пустоты",
            Epithet = "Родились там, где нет верха",
            Kind = HorrorRaceKind.VoidChild,
            Appearance = "Силуэты, которые не отбрасывают тени. Гладкие, будто их вырезали из отсутствия.",
            Behavior = "Появляются там, где нет света и верха. Забирают тех, кто остался один.",
            Sounds = "Ничего. Потом — твой собственный вдох, но не в твоей груди.",
            Smell = "Холод и пустота, как в разгерметизированном отсеке.",
            Tracks = "Нет следов. Только иней там, где не должно быть инея.",
            Lore = "Дети пустоты не рождаются — их «находит» экипаж, вернувшийся из прыжка не тем составом. Перепись всегда сходится, если не считать.",
            Threat = HorrorThreat.Apocalyptic,
            Traits = HorrorTraits.VoidBorn | HorrorTraits.Asymmetric | HorrorTraits.NeverLookInEyes,
            Dread = 96,
            Aggression = 88,
            Cruelty = 88,
            Cunning = 75,
            Weight = 30,
            PackMin = 2,
            PackMax = 6,
            Weaknesses = new[] { "Свет", "Реликвии", "Присутствие второго человека" },
            Fears = new[] { "Свет", "Освящённые реликвии" },
            Reactions = new[]
            {
                Reaction(HorrorStimulus.Light, HorrorReaction.Terrified, 750, "Свет для них — боль."),
                Reaction(HorrorStimulus.Fire, HorrorReaction.Repelled, 650, "Огонь отгоняет их."),
                Reaction(HorrorStimulus.Noise, HorrorReaction.Attracted, 400, "Звук указывает на одинокого."),
                Reaction(HorrorStimulus.Scent, HorrorReaction.Ignored, 500, "Запах им не нужен."),
                Reaction(HorrorStimulus.Cross, HorrorReaction.Terrified, 550, "Символ напоминает им о чём-то."),
                Reaction(HorrorStimulus.Relic, HorrorReaction.Repelled, 850, "Реликвии почти изгоняют их."),
                Reaction(HorrorStimulus.Cover, HorrorReaction.Ignored, 400, "Укрытие не спасает от отсутствия."),
            },
            Sites = new[] { HorrorSiteKind.AnomalousSignal, HorrorSiteKind.DriftingShip, HorrorSiteKind.Cave, HorrorSiteKind.PlanetSurface },
            Biomes = new[] { HorrorBiome.Void, HorrorBiome.Ice, HorrorBiome.Radioactive, HorrorBiome.Exotic },
            Warnings = new[]
            {
                "Иней на переборке. Внутри корабля. Рядом с тобой.",
                "Тишина стала плотнее. Твой вдох звучит не из твоей груди.",
                "Тени пропали. Не только твоя.",
                "Воздух не двигается. Они стоят вокруг и ждут, когда ты побежишь.",
                "Тебя несут в пустоту, и там нет ни верха, ни низа.",
            },
            NightAffinityPermille = 2800,
            StormAffinityPermille = 2400,
            EscalationPermille = 1000,
            CaptureChancePermille = 480,
            KillAppetitePermille = 550,
            EscapeBaseChancePermille = 300,
            RansomInterestPermille = 0,
            HostilityToAllScore = -1000,
            HostilityToSectantsScore = -1000,
            TrophyId = "trophy_void_shard",
        },
        new()
        {
            Id = RustSaintId,
            Name = "Ржавый святой",
            Epithet = "Молится ржавчиной, крестится гвоздями",
            Kind = HorrorRaceKind.HollowSaint,
            Appearance = "Высокая фигура в ржавой броне, сваренной из обломков. Вместо лица — решётка, из которой сыплется пыль.",
            Behavior = "Считает себя святым, а всех остальных — подношением. Молится вслух, пока не закончит.",
            Sounds = "Скрип металла и монотонная молитва на языке, которого нет ни в одном справочнике.",
            Smell = "Ржавчина, машинное масло и ладан.",
            Tracks = "Отпечатки колёс и следы, будто тело тащили, а оно молилось.",
            Lore = "Ржавые святые появились на заводах, где рабочие молились о смене, которая никогда не кончится. Молитвы были услышаны.",
            Threat = HorrorThreat.Severe,
            Traits = HorrorTraits.Whispers | HorrorTraits.AlphaLed | HorrorTraits.PlaysWithPrey,
            Dread = 88,
            Aggression = 89,
            Cruelty = 94,
            Cunning = 70,
            Weight = 40,
            PackMin = 3,
            PackMax = 7,
            AlphaLed = true,
            AlphaTitle = "Настоятель",
            Weaknesses = new[] { "Тишина", "Огонь", "Реликвии, но не крест" },
            Fears = new[] { "Тишина", "Огонь" },
            Reactions = new[]
            {
                Reaction(HorrorStimulus.Light, HorrorReaction.Neutral, 350, "Свет он терпит."),
                Reaction(HorrorStimulus.Fire, HorrorReaction.Attracted, 300, "Огонь считает свечой."),
                Reaction(HorrorStimulus.Noise, HorrorReaction.Repelled, 550, "Шум оскорбляет обряд."),
                Reaction(HorrorStimulus.Scent, HorrorReaction.Repelled, 450, "Запах отвлекает от молитвы."),
                Reaction(HorrorStimulus.Cross, HorrorReaction.Enraged, 850, "Чужой крест — ересь."),
                Reaction(HorrorStimulus.Relic, HorrorReaction.Attracted, 600, "Реликвию хочет присвоить."),
                Reaction(HorrorStimulus.Cover, HorrorReaction.Repelled, 300, "Укрытие прерывает обряд."),
            },
            Sites = new[] { HorrorSiteKind.Ruins, HorrorSiteKind.Cave, HorrorSiteKind.DriftingShip },
            Biomes = new[] { HorrorBiome.Radioactive, HorrorBiome.Volcanic, HorrorBiome.Rocky, HorrorBiome.Void },
            Warnings = new[]
            {
                "На стене свежие моления, процарапанные ржавчиной.",
                "Скрип металла и монотонная молитва где-то в глубине.",
                "Молитва стала громче и ближе. Тебя уже заметили.",
                "Ржавая тень идёт за тобой, не ускоряясь. Она знает, что догонит.",
                "Тебя тащат к алтарю и просят не мешать обряду.",
            },
            NightAffinityPermille = 2100,
            StormAffinityPermille = 1600,
            EscalationPermille = 1050,
            CaptureChancePermille = 460,
            KillAppetitePermille = 600,
            EscapeBaseChancePermille = 330,
            RansomInterestPermille = 0,
            HostilityToAllScore = -1000,
            HostilityToSectantsScore = -1000,
            TrophyId = "trophy_rust_halo",
        },
        new()
        {
            Id = TallyManId,
            Name = "Счётчик",
            Epithet = "Он уже посчитал твои пальцы",
            Kind = HorrorRaceKind.Tallyman,
            Appearance = "Очень вежливый силуэт в пальто не по размеру. Всегда что-то считает на пальцах, которых больше, чем нужно.",
            Behavior = "Не убивает сразу: сначала ведёт учёт. Забирает по одному пальцу за каждую ложь.",
            Sounds = "Щелчок счётчика и бормотание чисел.",
            Smell = "Чернила и старая кожа.",
            Tracks = "Ровные ряды отметин на стенах. Числа растут к логову.",
            Lore = "Счётчик не торгуется, но любит сделки. Условия он всегда трактует в свою пользу — и всегда честно предупреждает об этом.",
            Threat = HorrorThreat.Serious,
            Traits = HorrorTraits.CountsVictims | HorrorTraits.PlaysWithPrey | HorrorTraits.NeverLookInEyes,
            Dread = 82,
            Aggression = 87,
            Cruelty = 86,
            Cunning = 100,
            Weight = 35,
            PackMin = 1,
            PackMax = 1,
            Weaknesses = new[] { "Огонь", "Доказуемая ложь", "Сбитый счёт" },
            Fears = new[] { "Огонь", "Потеря счёта" },
            Reactions = new[]
            {
                Reaction(HorrorStimulus.Light, HorrorReaction.Attracted, 250, "Свет помогает ему считать."),
                Reaction(HorrorStimulus.Fire, HorrorReaction.Repelled, 650, "Огонь портит учёт."),
                Reaction(HorrorStimulus.Noise, HorrorReaction.Repelled, 350, "Шум сбивает числа."),
                Reaction(HorrorStimulus.Scent, HorrorReaction.Neutral, 300, "Запах он вносит в журнал."),
                Reaction(HorrorStimulus.Cross, HorrorReaction.Neutral, 300, "Символ он считает ошибкой."),
                Reaction(HorrorStimulus.Relic, HorrorReaction.Repelled, 500, "Реликвия ломает арифметику."),
                Reaction(HorrorStimulus.Cover, HorrorReaction.Repelled, 400, "Прятаться — значит выйти из счёта."),
            },
            Sites = new[] { HorrorSiteKind.DriftingShip, HorrorSiteKind.Ruins, HorrorSiteKind.PlanetSurface },
            Biomes = new[] { HorrorBiome.Void, HorrorBiome.Ice, HorrorBiome.Rocky, HorrorBiome.Desert },
            Warnings = new[]
            {
                "На стене ряд отметин. Последняя — свежая и ровно твоего роста.",
                "Щелчок счётчика за спиной. Один, два, три.",
                "Бормотание чисел стало внятным. Он считает вслух твои шаги.",
                "Счётчик догоняет ровным шагом. Он не устаёт.",
                "Тебя ведут в логово и просят подтвердить количество пальцев.",
            },
            NightAffinityPermille = 1700,
            StormAffinityPermille = 1300,
            EscalationPermille = 900,
            CaptureChancePermille = 560,
            KillAppetitePermille = 250,
            EscapeBaseChancePermille = 320,
            RansomInterestPermille = 350,
            IsNegotiable = true,
            HostilityToAllScore = -900,
            HostilityToSectantsScore = -950,
            TrophyId = "trophy_tally_ledger",
        },
        new()
        {
            Id = LanternEaterId,
            Name = "Пожиратель фонарей",
            Epithet = "Свет — это сервировка",
            Kind = HorrorRaceKind.LanternEater,
            Appearance = "Длинное существо с кожистым капюшоном вместо головы. В темноте виден только отблеск там, где должны быть глаза.",
            Behavior = "Идёт на любой свет. Гасит лампы одну за другой и только потом подходит к человеку.",
            Sounds = "Глухой хлопок — будто кто-то накрывает фонарь ладонью.",
            Smell = "Горелая изоляция и воск.",
            Tracks = "Разбитые лампы и следы, ведущие от одной к другой.",
            Lore = "Выжившие рассказывают одно и то же: выключите свет, сядьте в темноте и не дышите. Существо придёт на свет, а не на человека.",
            Threat = HorrorThreat.Severe,
            Traits = HorrorTraits.LightHunter | HorrorTraits.StalksByScent | HorrorTraits.Asymmetric,
            Dread = 84,
            Aggression = 94,
            Cruelty = 90,
            Cunning = 75,
            Weight = 55,
            PackMin = 1,
            PackMax = 2,
            Weaknesses = new[] { "Темнота и тишина", "Огонь как приманка", "Холод" },
            Fears = new[] { "Полная темнота", "Холод" },
            Reactions = new[]
            {
                Reaction(HorrorStimulus.Light, HorrorReaction.Attracted, 950, "Свет — его столовая."),
                Reaction(HorrorStimulus.Fire, HorrorReaction.Attracted, 700, "Огонь тоже годится."),
                Reaction(HorrorStimulus.Noise, HorrorReaction.Attracted, 350, "Шум помогает найти источник."),
                Reaction(HorrorStimulus.Scent, HorrorReaction.Attracted, 500, "Тёплый запах ведёт к цели."),
                Reaction(HorrorStimulus.Cross, HorrorReaction.Repelled, 250, "Символ слегка сбивает."),
                Reaction(HorrorStimulus.Relic, HorrorReaction.Repelled, 350, "Реликвия ему неприятна."),
                Reaction(HorrorStimulus.Cover, HorrorReaction.Ignored, 300, "Без света укрытие работает."),
            },
            Sites = new[] { HorrorSiteKind.Cave, HorrorSiteKind.PlanetSurface, HorrorSiteKind.DriftingShip },
            Biomes = new[] { HorrorBiome.Rocky, HorrorBiome.Volcanic, HorrorBiome.Ice, HorrorBiome.Toxic },
            Warnings = new[]
            {
                "Лампа мигнула. На панели — отпечаток, будто кто-то накрыл её ладонью.",
                "Глухой хлопок в темноте. Один фонарь стал тише.",
                "Свет вокруг гаснет по одному. Не включай новый.",
                "Существо уже рядом. Оно идёт на свет, а не на тебя.",
                "Тебя тащат в темноту, и лампы гаснут по дороге.",
            },
            NightAffinityPermille = 2600,
            StormAffinityPermille = 1600,
            EscalationPermille = 1200,
            CaptureChancePermille = 440,
            KillAppetitePermille = 650,
            EscapeBaseChancePermille = 360,
            RansomInterestPermille = 0,
            HostilityToAllScore = -1000,
            HostilityToSectantsScore = -1000,
            TrophyId = "trophy_lamp_husk",
        },
    };

    private static readonly Dictionary<string, HorrorRaceDefinition> ById = BuildIndex();

    /// <summary>Все расы каталога в фиксированном порядке (порядок важен для детерминизма).</summary>
    public static IReadOnlyList<HorrorRaceDefinition> All { get; } = Array.AsReadOnly(Definitions);

    /// <summary>Число рас в каталоге.</summary>
    public static int Count => Definitions.Length;

    /// <summary>Возвращает расу по слагу или <see langword="null"/>, если слаг неизвестен.</summary>
    /// <param name="id">ASCII-слаг расы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    public static HorrorRaceDefinition? FindById(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        return ById.TryGetValue(id, out HorrorRaceDefinition? definition) ? definition : null;
    }

    /// <summary>Возвращает расу по слагу или бросает исключение.</summary>
    /// <param name="id">ASCII-слаг расы.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="id"/> равен <see langword="null"/>.</exception>
    /// <exception cref="KeyNotFoundException">Если раса с таким слагом не найдена.</exception>
    public static HorrorRaceDefinition GetById(string id)
    {
        ArgumentNullException.ThrowIfNull(id);
        if (ById.TryGetValue(id, out HorrorRaceDefinition? definition))
        {
            return definition;
        }

        throw new KeyNotFoundException($"Неизвестная хоррорная раса: {id}.");
    }

    /// <summary>Проверяет каталог на полноту, уникальность и корректные диапазоны.</summary>
    /// <param name="error">Описание первой проблемы или <see langword="null"/>.</param>
    public static bool Validate(out string? error)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var kinds = new HashSet<HorrorRaceKind>();
        for (int i = 0; i < Definitions.Length; i++)
        {
            HorrorRaceDefinition race = Definitions[i];
            if (string.IsNullOrWhiteSpace(race.Id) || !IsSlug(race.Id))
            {
                error = $"Некорректный id расы: «{race.Id}».";
                return false;
            }

            if (!ids.Add(race.Id))
            {
                error = $"Дубликат расы: {race.Id}.";
                return false;
            }

            if (!Enum.IsDefined(typeof(HorrorRaceKind), race.Kind) || !kinds.Add(race.Kind))
            {
                error = $"Дубликат или неизвестный вид расы: {race.Id}.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(race.Name) || string.IsNullOrWhiteSpace(race.Epithet)
                || string.IsNullOrWhiteSpace(race.Appearance) || string.IsNullOrWhiteSpace(race.Behavior)
                || string.IsNullOrWhiteSpace(race.Sounds) || string.IsNullOrWhiteSpace(race.Smell)
                || string.IsNullOrWhiteSpace(race.Tracks) || string.IsNullOrWhiteSpace(race.Lore))
            {
                error = $"Пустое описание расы: {race.Id}.";
                return false;
            }

            if (race.Dread is < 0 or > 100 || race.Aggression is < 0 or > 100
                || race.Cruelty is < 0 or > 100 || race.Cunning is < 0 or > 100)
            {
                error = $"Неверные характеристики расы: {race.Id}.";
                return false;
            }

            if (race.Aggression < 80 || race.Cruelty < 70)
            {
                error = $"Хоррорная раса обязана быть агрессивной и жестокой: {race.Id}.";
                return false;
            }

            if (race.HostilityToAllScore > -500 || race.HostilityToSectantsScore > -500)
            {
                error = $"Хоррорная раса обязана быть враждебной ко всем, включая Сектантов: {race.Id}.";
                return false;
            }

            if (race.CanAlly)
            {
                error = $"С хоррорной расой нельзя вступить в союз: {race.Id}.";
                return false;
            }

            if (race.Weight is < 1 or > 100)
            {
                error = $"Вес расы вне 1..100: {race.Id}.";
                return false;
            }

            if (race.PackMin < 1 || race.PackMax < race.PackMin || race.PackMax > HorrorRaceDefinition.MaxPackSize)
            {
                error = $"Неверный размер стаи: {race.Id}.";
                return false;
            }

            if (race.AlphaLed && string.IsNullOrWhiteSpace(race.AlphaTitle))
            {
                error = $"У расы с иерархией нет названия вожака: {race.Id}.";
                return false;
            }

            if (race.Weaknesses.Count < 2 || race.Fears.Count < 1)
            {
                error = $"У расы должно быть минимум два слабых места и один страх: {race.Id}.";
                return false;
            }

            if (race.Warnings.Count != HorrorRaceDefinition.WarningCount)
            {
                error = $"Раса обязана иметь {HorrorRaceDefinition.WarningCount} предупреждений: {race.Id}.";
                return false;
            }

            for (int w = 0; w < race.Warnings.Count; w++)
            {
                if (string.IsNullOrWhiteSpace(race.Warnings[w]))
                {
                    error = $"Пустое предупреждение стадии {w}: {race.Id}.";
                    return false;
                }
            }

            if (race.Reactions.Count != Enum.GetValues<HorrorStimulus>().Length)
            {
                error = $"Реакции обязаны покрывать все раздражители: {race.Id}.";
                return false;
            }

            var stimuli = new HashSet<HorrorStimulus>();
            for (int r = 0; r < race.Reactions.Count; r++)
            {
                HorrorReactionEntry entry = race.Reactions[r];
                if (!Enum.IsDefined(typeof(HorrorStimulus), entry.Stimulus)
                    || !Enum.IsDefined(typeof(HorrorReaction), entry.Reaction)
                    || !stimuli.Add(entry.Stimulus))
                {
                    error = $"Некорректная или повторная реакция: {race.Id}.";
                    return false;
                }

                if (entry.StrengthPermille is < 0 or > 1000 || string.IsNullOrWhiteSpace(entry.Note))
                {
                    error = $"Неверная сила реакции: {race.Id}.";
                    return false;
                }
            }

            if (race.Sites.Count == 0 || race.Biomes.Count == 0
                || !AreDefined(race.Sites) || !AreDefined(race.Biomes))
            {
                error = $"Раса обязана поддерживать места и биомы: {race.Id}.";
                return false;
            }

            if (race.NightAffinityPermille is < 1 or > 10000
                || race.StormAffinityPermille is < 1 or > 10000
                || race.EscalationPermille is < 200 or > 3000)
            {
                error = $"Множитель расы вне допустимого диапазона: {race.Id}.";
                return false;
            }

            if (race.CaptureChancePermille is < 0 or > 1000
                || race.KillAppetitePermille is < 0 or > 1000
                || race.EscapeBaseChancePermille is < 0 or > 1000
                || race.RansomInterestPermille is < 0 or > 1000)
            {
                error = $"Шанс расы вне 0..1000: {race.Id}.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(race.TrophyId) || !IsSlug(race.TrophyId))
            {
                error = $"Некорректный трофей расы: {race.Id}.";
                return false;
            }
        }

        for (int kind = 0; kind <= (int)HorrorRaceKind.LanternEater; kind++)
        {
            if (!kinds.Contains((HorrorRaceKind)kind))
            {
                error = $"В каталоге нет расы вида: {(HorrorRaceKind)kind}.";
                return false;
            }
        }

        error = null;
        return true;
    }

    private static HorrorReactionEntry Reaction(
        HorrorStimulus stimulus,
        HorrorReaction reaction,
        int strengthPermille,
        string note)
        => new(stimulus, reaction, strengthPermille, note);

    private static bool AreDefined<TEnum>(IReadOnlyList<TEnum> values)
        where TEnum : struct, Enum
    {
        var seen = new HashSet<TEnum>();
        for (int i = 0; i < values.Count; i++)
        {
            if (!Enum.IsDefined(typeof(TEnum), values[i]) || !seen.Add(values[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsSlug(string value)
    {
        if (value.Length is < 1 or > 64)
        {
            return false;
        }

        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            bool ok = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_';
            if (!ok)
            {
                return false;
            }
        }

        return true;
    }

    private static Dictionary<string, HorrorRaceDefinition> BuildIndex()
    {
        var index = new Dictionary<string, HorrorRaceDefinition>(Definitions.Length, StringComparer.Ordinal);
        for (int i = 0; i < Definitions.Length; i++)
        {
            index[Definitions[i].Id] = Definitions[i];
        }

        return index;
    }
}