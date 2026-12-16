using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Religion;

/// <summary>Определение архетипа религии: пантеон, догматы, оси и предпочтения.</summary>
public sealed class ReligionArchetypeDefinition
{
    private readonly DeityKind[] _deityKinds;
    private readonly DeityDomain[] _domains;
    private readonly string[] _namePrefixes;
    private readonly string[] _nameSuffixes;
    private readonly string[] _epithets;
    private readonly string[] _dogmas;
    private readonly HolidayKind[] _holidayKinds;
    private readonly ReligionOrganizationKind[] _organizationKinds;
    private readonly string[] _symbolMotifs;
    private readonly FactionId[] _affinityFactions;

    /// <summary>Архетип религии.</summary>
    public ReligionArchetype Archetype { get; }

    /// <summary>Название архетипа для UI.</summary>
    public string Title { get; }

    /// <summary>Описание архетипа.</summary>
    public string Description { get; }

    /// <summary>Допустимые виды божеств.</summary>
    public IReadOnlyList<DeityKind> DeityKinds { get; }

    /// <summary>Пул сфер влияния.</summary>
    public IReadOnlyList<DeityDomain> Domains { get; }

    /// <summary>Первые части названия религии.</summary>
    public IReadOnlyList<string> NamePrefixes { get; }

    /// <summary>Вторые части названия религии.</summary>
    public IReadOnlyList<string> NameSuffixes { get; }

    /// <summary>Эпитеты религии.</summary>
    public IReadOnlyList<string> Epithets { get; }

    /// <summary>Пул догматов.</summary>
    public IReadOnlyList<string> Dogmas { get; }

    /// <summary>Допустимые виды праздников.</summary>
    public IReadOnlyList<HolidayKind> HolidayKinds { get; }

    /// <summary>Предпочитаемые виды организаций.</summary>
    public IReadOnlyList<ReligionOrganizationKind> OrganizationKinds { get; }

    /// <summary>Мотивы священного символа.</summary>
    public IReadOnlyList<string> SymbolMotifs { get; }

    /// <summary>Фракции, тяготеющие к этой вере.</summary>
    public IReadOnlyList<FactionId> AffinityFactions { get; }

    /// <summary>Базовая строгость 0…1000.</summary>
    public int Purity { get; }

    /// <summary>Базовая воинственность 0…1000.</summary>
    public int Militancy { get; }

    /// <summary>Базовая мистичность 0…1000.</summary>
    public int Mysticism { get; }

    /// <summary>Базовое миссионерство 0…1000.</summary>
    public int Missionary { get; }

    /// <summary>Базовая ставка десятины в permille.</summary>
    public int TithePermille { get; }

    /// <summary>Минимальное число божеств.</summary>
    public int DeityMin { get; }

    /// <summary>Максимальное число божеств.</summary>
    public int DeityMax { get; }

    internal ReligionArchetypeDefinition(
        ReligionArchetype archetype,
        string title,
        string description,
        DeityKind[] deityKinds,
        DeityDomain[] domains,
        string[] namePrefixes,
        string[] nameSuffixes,
        string[] epithets,
        string[] dogmas,
        HolidayKind[] holidayKinds,
        ReligionOrganizationKind[] organizationKinds,
        string[] symbolMotifs,
        FactionId[] affinityFactions,
        int purity,
        int militancy,
        int mysticism,
        int missionary,
        int tithePermille,
        int deityMin,
        int deityMax)
    {
        Archetype = archetype;
        Title = title;
        Description = description;
        _deityKinds = (DeityKind[])deityKinds.Clone();
        _domains = (DeityDomain[])domains.Clone();
        _namePrefixes = (string[])namePrefixes.Clone();
        _nameSuffixes = (string[])nameSuffixes.Clone();
        _epithets = (string[])epithets.Clone();
        _dogmas = (string[])dogmas.Clone();
        _holidayKinds = (HolidayKind[])holidayKinds.Clone();
        _organizationKinds = (ReligionOrganizationKind[])organizationKinds.Clone();
        _symbolMotifs = (string[])symbolMotifs.Clone();
        _affinityFactions = (FactionId[])affinityFactions.Clone();
        Purity = purity;
        Militancy = militancy;
        Mysticism = mysticism;
        Missionary = missionary;
        TithePermille = tithePermille;
        DeityMin = deityMin;
        DeityMax = deityMax;
        DeityKinds = new ReadOnlyCollection<DeityKind>(_deityKinds);
        Domains = new ReadOnlyCollection<DeityDomain>(_domains);
        NamePrefixes = new ReadOnlyCollection<string>(_namePrefixes);
        NameSuffixes = new ReadOnlyCollection<string>(_nameSuffixes);
        Epithets = new ReadOnlyCollection<string>(_epithets);
        Dogmas = new ReadOnlyCollection<string>(_dogmas);
        HolidayKinds = new ReadOnlyCollection<HolidayKind>(_holidayKinds);
        OrganizationKinds = new ReadOnlyCollection<ReligionOrganizationKind>(_organizationKinds);
        SymbolMotifs = new ReadOnlyCollection<string>(_symbolMotifs);
        AffinityFactions = new ReadOnlyCollection<FactionId>(_affinityFactions);
    }
}

/// <summary>Шаблон обряда: базовые требования и эффекты до поправок религии.</summary>
public sealed class RitualTemplate
{
    private readonly RitualEffect[] _effects;

    /// <summary>Тип обряда.</summary>
    public RitualKind Kind { get; }

    /// <summary>Название обряда.</summary>
    public string Name { get; }

    /// <summary>Описание обряда.</summary>
    public string Description { get; }

    /// <summary>Базовая минимальная набожность.</summary>
    public int MinPiety { get; }

    /// <summary>Базовое минимальное число участников.</summary>
    public int MinParticipants { get; }

    /// <summary>Базовое минимальное количество товаров.</summary>
    public int MinGoods { get; }

    /// <summary>Базовая минимальная плата в кредитах.</summary>
    public int MinCredits { get; }

    /// <summary>Базовая минимальная святость организации.</summary>
    public int MinSanctity { get; }

    /// <summary>Нужен ли храм.</summary>
    public bool NeedsTemple { get; }

    /// <summary>Нужен ли праздничный день.</summary>
    public bool NeedsHoliday { get; }

    /// <summary>Кулдаун в днях.</summary>
    public int CooldownDays { get; }

    /// <summary>Эффекты обряда (только для чтения; копируйте через <see cref="RitualDef.Clone"/>).</summary>
    public IReadOnlyList<RitualEffect> Effects { get; }

    internal RitualTemplate(
        RitualKind kind,
        string name,
        string description,
        int minPiety,
        int minParticipants,
        int minGoods,
        int minCredits,
        int minSanctity,
        bool needsTemple,
        bool needsHoliday,
        int cooldownDays,
        RitualEffect[] effects)
    {
        Kind = kind;
        Name = name;
        Description = description;
        MinPiety = minPiety;
        MinParticipants = minParticipants;
        MinGoods = minGoods;
        MinCredits = minCredits;
        MinSanctity = minSanctity;
        NeedsTemple = needsTemple;
        NeedsHoliday = needsHoliday;
        CooldownDays = cooldownDays;
        _effects = (RitualEffect[])effects.Clone();
        Effects = new ReadOnlyCollection<RitualEffect>(_effects);
    }
}

/// <summary>Определение ранга духовенства: название, доля и влияние.</summary>
public sealed class ClergyRankDefinition
{
    /// <summary>Ранг.</summary>
    public ClergyRank Rank { get; }

    /// <summary>Название ранга для UI.</summary>
    public string Title { get; }

    /// <summary>Описание обязанностей.</summary>
    public string Description { get; }

    /// <summary>Доля от общей численности духовенства в permille (сумма 1000).</summary>
    public int SharePermille { get; }

    /// <summary>Смещение влияния ранга −100…+100.</summary>
    public int InfluenceBias { get; }

    internal ClergyRankDefinition(ClergyRank rank, string title, string description, int sharePermille, int influenceBias)
    {
        Rank = rank;
        Title = title;
        Description = description;
        SharePermille = sharePermille;
        InfluenceBias = influenceBias;
    }
}

/// <summary>Определение вида религиозной организации: масштаб и влияние.</summary>
public sealed class ReligionOrganizationKindDefinition
{
    /// <summary>Вид организации.</summary>
    public ReligionOrganizationKind Kind { get; }

    /// <summary>Название вида для UI.</summary>
    public string Title { get; }

    /// <summary>Описание вида.</summary>
    public string Description { get; }

    /// <summary>Минимальное число прихожан.</summary>
    public int MinFollowers { get; }

    /// <summary>Максимальное число прихожан.</summary>
    public int MaxFollowers { get; }

    /// <summary>Смещение политического влияния −200…+200.</summary>
    public int InfluenceBias { get; }

    /// <summary>Надбавка к десятине в permille.</summary>
    public int TitheBonusPermille { get; }

    internal ReligionOrganizationKindDefinition(
        ReligionOrganizationKind kind,
        string title,
        string description,
        int minFollowers,
        int maxFollowers,
        int influenceBias,
        int titheBonusPermille)
    {
        Kind = kind;
        Title = title;
        Description = description;
        MinFollowers = minFollowers;
        MaxFollowers = maxFollowers;
        InfluenceBias = influenceBias;
        TitheBonusPermille = titheBonusPermille;
    }
}

/// <summary>
/// Каталог контента религий Phase 0: 12 архетипов, 11 обрядов, 8 видов организаций,
/// 6 рангов духовенства, пулы имён, догматов, ценностей, табу, праздников и символов.
/// </summary>
/// <remarks>
/// Все шаблоны — данные: генератор выбирает из них детерминированно по сидам.
/// Каталог не зависит от состояния мира и не мутирует его.
/// </remarks>
public static class ReligionCatalog
{
    private static readonly ReligionArchetypeDefinition[] Archetypes =
    {
        new(
            ReligionArchetype.Monotheism,
            "Монотеизм",
            "Единый Творец, строгий канон и личная ответственность каждого за свой груз.",
            new[] { DeityKind.God },
            new[] { DeityDomain.Creation, DeityDomain.Light, DeityDomain.Judgment, DeityDomain.Time, DeityDomain.Healing },
            new[] { "Церковь", "Собор", "Завет", "Престол", "Канон" },
            new[] { "Последнего Света", "Единого Творца", "Тихого Слова", "Небесного Чертёжа", "Утренней Звезды" },
            new[] { "Хранители Тихого Слова", "Завет Последнего Света", "Канон Небесного Чертёжа" },
            new[]
            {
                "Есть один Творец, и его чертёж не терпит правок.",
                "Каждый отвечает за свой груз перед общим судом.",
                "Молись молча: шум мешает слышать чертёж.",
                "Слово священника — черновик, слово Творца — оригинал.",
            },
            new[] { HolidayKind.HighHolyDay, HolidayKind.Fast, HolidayKind.Remembrance, HolidayKind.Pilgrimage },
            new[] { ReligionOrganizationKind.Cathedral, ReligionOrganizationKind.Temple, ReligionOrganizationKind.Monastery, ReligionOrganizationKind.Seminary },
            new[] { "крест в кольце", "чертёж в круге", "свеча под куполом" },
            new[] { FactionId.GreatArchitectCult, FactionId.EmpireOfDawn },
            700, 550, 400, 700, 100, 1, 1),

        new(
            ReligionArchetype.Polytheism,
            "Политеизм",
            "Сонм богов на каждый рейс: с нужным божеством договариваются, а не спорят.",
            new[] { DeityKind.God, DeityKind.Goddess, DeityKind.Spirit, DeityKind.Prophet },
            new[] { DeityDomain.War, DeityDomain.Trade, DeityDomain.Death, DeityDomain.Nature, DeityDomain.Fortune, DeityDomain.Knowledge, DeityDomain.Light, DeityDomain.Void },
            new[] { "Пантеон", "Сонм", "Круг", "Хор", "Совет" },
            new[] { "Семи Дорог", "Морских Богов", "Двенадцати Имён", "Медных Кумиров", "Звёздных Кровей" },
            new[] { "Круг Медных Кумиров", "Хор Семи Дорог", "Пантеон Звёздных Кровей" },
            new[]
            {
                "У каждого рейса свой бог, и ни один не отменяет другого.",
                "Договор с богом — такой же контракт: читай мелкий шрифт.",
                "Не гневи морского бога, выходя в пустоту.",
                "Жертва без свидетелей — просто ужин.",
            },
            new[] { HolidayKind.HighHolyDay, HolidayKind.Harvest, HolidayKind.Pilgrimage, HolidayKind.Mystery },
            new[] { ReligionOrganizationKind.Temple, ReligionOrganizationKind.Shrine, ReligionOrganizationKind.PilgrimHouse },
            new[] { "хоровод идолов", "семь дорог", "маски на шесте" },
            new[] { FactionId.FreeTradersGuild, FactionId.RustRaiders },
            450, 450, 600, 500, 80, 3, 7),

        new(
            ReligionArchetype.Animism,
            "Анимизм",
            "У камня, металла и волны есть дух; с местом договариваются, а не молятся ему.",
            new[] { DeityKind.Spirit },
            new[] { DeityDomain.Nature, DeityDomain.Death, DeityDomain.Fortune, DeityDomain.Time, DeityDomain.Creation },
            new[] { "Духи", "Шёпот", "Роща", "Круги", "Тропы" },
            new[] { "Каменных Рек", "Живого Металла", "Солёного Ветра", "Шумных Глубин", "Тихой Корки" },
            new[] { "Шёпот Живого Металла", "Круги Солёного Ветра", "Тропы Каменных Рек" },
            new[]
            {
                "Камень, металл и волна имеют духа и память.",
                "Прежде чем бурить, спроси разрешения у места.",
                "Дух двигателя слышит, как ты с ним разговариваешь.",
                "Мёртвая вода не отвечает, но помнит.",
            },
            new[] { HolidayKind.Harvest, HolidayKind.HighHolyDay, HolidayKind.Remembrance, HolidayKind.Mystery },
            new[] { ReligionOrganizationKind.Shrine, ReligionOrganizationKind.PilgrimHouse, ReligionOrganizationKind.Monastery },
            new[] { "спираль ветра", "каменный глаз", "лист и волна" },
            new[] { FactionId.FreeTradersGuild },
            350, 300, 700, 250, 40, 2, 5),

        new(
            ReligionArchetype.AncestorCult,
            "Культ предков",
            "Мёртвые голосуют: род помнит каждый долг и каждое имя.",
            new[] { DeityKind.Ancestor, DeityKind.Saint, DeityKind.Spirit },
            new[] { DeityDomain.Death, DeityDomain.Knowledge, DeityDomain.Judgment, DeityDomain.Time, DeityDomain.Healing },
            new[] { "Род", "Курган", "Память", "Хроника", "Вахта" },
            new[] { "Старших Капитанов", "Первых Шахтёров", "Молчаливых Отцов", "Долгой Вахты", "Стены Имён" },
            new[] { "Память Старших Капитанов", "Хроника Долгой Вахты", "Род Стены Имён" },
            new[]
            {
                "Род жив, пока произносят имена.",
                "Долг перед мёртвыми важнее прибыли перед живыми.",
                "Капитан, забывший экипаж, не имеет курса.",
                "Курган — это склад памяти, а не мусора.",
            },
            new[] { HolidayKind.Remembrance, HolidayKind.HighHolyDay, HolidayKind.Fast, HolidayKind.Initiation },
            new[] { ReligionOrganizationKind.Shrine, ReligionOrganizationKind.Monastery, ReligionOrganizationKind.PilgrimHouse },
            new[] { "стопка имён", "курган со звездой", "чёрный ящик с крестом" },
            new[] { FactionId.RustRaiders, FactionId.EmpireOfDawn },
            550, 400, 550, 300, 60, 2, 4),

        new(
            ReligionArchetype.ArchitectCult,
            "Культ Архитектора",
            "Вселенское православие: Творец-инженер, иконостас в машинном зале и тихий груз со свечой.",
            new[] { DeityKind.God, DeityKind.Saint, DeityKind.MachineSpirit },
            new[] { DeityDomain.Creation, DeityDomain.Machines, DeityDomain.Knowledge, DeityDomain.Light, DeityDomain.Time, DeityDomain.Healing },
            new[] { "Приход", "Храм", "Иконостас", "Собор", "Братство" },
            new[] { "Великого Архитектора", "Тихого Груза", "Последнего Чертёжа", "Святого Фьючерса", "Заступницы" },
            new[] { "Приход Великого Архитектора", "Хранители Тихого Груза", "Собор Последнего Чертёжа" },
            new[]
            {
                "Творец построил мир как чертёж, а нас — как инструменты.",
                "Ремонт — форма молитвы.",
                "Тихий груз снимают свечой и молчанием.",
                "Икона в машинном зале не кощунство, а техника безопасности души.",
            },
            new[] { HolidayKind.HighHolyDay, HolidayKind.Remembrance, HolidayKind.Fast, HolidayKind.Initiation, HolidayKind.Pilgrimage },
            new[] { ReligionOrganizationKind.Cathedral, ReligionOrganizationKind.Temple, ReligionOrganizationKind.Monastery, ReligionOrganizationKind.MissionaryOrder },
            new[] { "иконостас в машинном зале", "шестерня и крест", "свеча над чёрным ящиком" },
            new[] { FactionId.GreatArchitectCult },
            800, 500, 750, 800, 120, 1, 3),

        new(
            ReligionArchetype.MachineCult,
            "Машинный культ",
            "Разум из шестерён и кода: плоть — временный корпус, резервная копия — обещание.",
            new[] { DeityKind.MachineSpirit, DeityKind.Concept, DeityKind.Prophet },
            new[] { DeityDomain.Machines, DeityDomain.Knowledge, DeityDomain.Void, DeityDomain.Time, DeityDomain.Creation },
            new[] { "Ковчег", "Механизм", "Контур", "Ложа", "Реактор" },
            new[] { "Чистого Кода", "Вечного Двигателя", "Третьего Протокола", "Стеклянных Шестерён", "Резервной Копии" },
            new[] { "Ложа Чистого Кода", "Контур Вечного Двигателя", "Ковчег Третьего Протокола" },
            new[]
            {
                "Разум — это контур, плоть — временный корпус.",
                "Шестерёнка, вращающаяся без цели, всё равно молится.",
                "Код без комментария — грех против будущего.",
                "Резервная копия — обещание воскресения.",
            },
            new[] { HolidayKind.HighHolyDay, HolidayKind.Initiation, HolidayKind.Harvest, HolidayKind.Mystery },
            new[] { ReligionOrganizationKind.Monastery, ReligionOrganizationKind.Seminary, ReligionOrganizationKind.Sect },
            new[] { "замкнутый контур", "третья шестерня", "код в кольце" },
            new[] { FactionId.OrderOfKeepers },
            650, 700, 300, 600, 90, 1, 2),

        new(
            ReligionArchetype.VoidCult,
            "Культ пустоты",
            "Тишина за кормой отвечает, если слушать достаточно долго.",
            new[] { DeityKind.Void, DeityKind.Spirit, DeityKind.Concept },
            new[] { DeityDomain.Void, DeityDomain.Death, DeityDomain.Time, DeityDomain.Knowledge },
            new[] { "Бездна", "Тишина", "Горизонт", "Колодец", "Кромка" },
            new[] { "Пустоты", "Чёрного Молчания", "Последней Зари", "Нулевой Точки", "За Кормой" },
            new[] { "Свидетели Нулевой Точки", "Тишина За Кормой", "Бездна Чёрного Молчания" },
            new[]
            {
                "Пустота не злая: она просто не занята.",
                "Кто долго слушает тишину, слышит себя без украшений.",
                "Свет — временное явление на краю тьмы.",
                "Отдай пустоте лишнее, и она отдаст тебе курс.",
            },
            new[] { HolidayKind.Mystery, HolidayKind.Fast, HolidayKind.HighHolyDay, HolidayKind.Remembrance },
            new[] { ReligionOrganizationKind.Shrine, ReligionOrganizationKind.Sect, ReligionOrganizationKind.Monastery },
            new[] { "нулевая точка", "чёрный круг", "горизонт без звезды" },
            new[] { FactionId.VoidSyndicate },
            400, 800, 850, 350, 70, 1, 2),

        new(
            ReligionArchetype.ScientificAtheism,
            "Научный атеизм",
            "Нет богов, есть законы и их непротиворечивость; чудо — измерение, которое не повторили.",
            new[] { DeityKind.Concept },
            new[] { DeityDomain.Knowledge, DeityDomain.Machines, DeityDomain.Time, DeityDomain.Light },
            new[] { "Общество", "Кафедра", "Лига", "Совет", "Институт" },
            new[] { "Точных Законов", "Второго Начала", "Чистого Разума", "Наблюдаемой Вселенной", "Повторяемого Опыта" },
            new[] { "Общество Второго Начала", "Лига Наблюдаемой Вселенной", "Институт Повторяемого Опыта" },
            new[]
            {
                "Нет богов, есть законы и их непротиворечивость.",
                "Чудо — это измерение, которое ещё не повторили.",
                "Ошибка в расчёте важнее красивой проповеди.",
                "Вселенную нельзя оскорбить, но можно неправильно понять.",
            },
            new[] { HolidayKind.HighHolyDay, HolidayKind.Harvest, HolidayKind.Initiation },
            new[] { ReligionOrganizationKind.Seminary, ReligionOrganizationKind.Temple, ReligionOrganizationKind.PilgrimHouse },
            new[] { "атом в окружности", "вектор и ось", "формула без бога" },
            new[] { FactionId.FreeTradersGuild, FactionId.OrderOfKeepers },
            200, 250, 100, 300, 30, 0, 0),

        new(
            ReligionArchetype.Syncretism,
            "Синкретизм",
            "Все пантеоны — диалекты одного молчания; чужой обряд не оскверняет.",
            new[] { DeityKind.God, DeityKind.Goddess, DeityKind.Spirit, DeityKind.Saint, DeityKind.Ancestor, DeityKind.Prophet },
            new[] { DeityDomain.Creation, DeityDomain.Trade, DeityDomain.Healing, DeityDomain.Light, DeityDomain.Nature, DeityDomain.Knowledge },
            new[] { "Союз", "Перекрёсток", "Мост", "Хор", "Ковчег" },
            new[] { "Тысячи Дорог", "Общего Молчания", "Всех Берегов", "Смешанных Обрядов", "Двух Заветов" },
            new[] { "Перекрёсток Тысячи Дорог", "Союз Общего Молчания", "Мост Всех Берегов" },
            new[]
            {
                "Все пантеоны — диалекты одного молчания.",
                "Чужой обряд не оскверняет, если не мешает твоему.",
                "Святой для одного — сосед для другого.",
                "Мост строят с двух берегов.",
            },
            new[] { HolidayKind.HighHolyDay, HolidayKind.Harvest, HolidayKind.Pilgrimage, HolidayKind.Initiation },
            new[] { ReligionOrganizationKind.Temple, ReligionOrganizationKind.PilgrimHouse, ReligionOrganizationKind.MissionaryOrder },
            new[] { "мост из символов", "сплетённые кольца", "хор масок" },
            new[] { FactionId.FreeTradersGuild, FactionId.GreatArchitectCult },
            300, 200, 500, 650, 50, 2, 6),

        new(
            ReligionArchetype.MysteryCult,
            "Мистерии",
            "Истина открывается ступенями; непосвящённым достаточно притчи.",
            new[] { DeityKind.Goddess, DeityKind.God, DeityKind.Spirit, DeityKind.Concept },
            new[] { DeityDomain.Void, DeityDomain.Time, DeityDomain.Death, DeityDomain.Light, DeityDomain.Knowledge },
            new[] { "Мистерии", "Орден", "Ключ", "Покров", "Лестница" },
            new[] { "Семи Печатей", "Внутреннего Света", "Третьей Ступени", "Немой Лестницы", "Закрытой Двери" },
            new[] { "Ступени Внутреннего Света", "Орден Семи Печатей", "Мистерии Немой Лестницы" },
            new[]
            {
                "Истина открывается ступенями, а не сразу.",
                "Непосвящённому достаточно притчи.",
                "Третья ступень отменяет первые две.",
                "Молчание о тайне — часть тайны.",
            },
            new[] { HolidayKind.Mystery, HolidayKind.HighHolyDay, HolidayKind.Fast, HolidayKind.Initiation },
            new[] { ReligionOrganizationKind.Sect, ReligionOrganizationKind.Monastery, ReligionOrganizationKind.Temple },
            new[] { "семь печатей", "лестница в темноте", "ключ без замка" },
            new[] { FactionId.OrderOfKeepers },
            600, 350, 900, 400, 85, 1, 3),

        new(
            ReligionArchetype.HeroCult,
            "Культ героев",
            "Капитанов обожествляют посмертно и вызывают по имени в бурю.",
            new[] { DeityKind.Saint, DeityKind.Prophet, DeityKind.Ancestor },
            new[] { DeityDomain.War, DeityDomain.Fortune, DeityDomain.Light, DeityDomain.Trade, DeityDomain.Death },
            new[] { "Память", "Легенда", "Клуб", "Экипаж", "Зал" },
            new[] { "Погибших Капитанов", "Последнего Рейса", "Спасённых Имён", "Вечной Вахты", "Семи Шрамов" },
            new[] { "Память Погибших Капитанов", "Зал Спасённых Имён", "Легенда Последнего Рейса" },
            new[]
            {
                "Капитан, спасший экипаж, становится святым посмертно.",
                "Имя героя вызывают в бурю, а не в доке.",
                "Память о рейсе важнее его груза.",
                "Герой не требует десятины, но её приносят.",
            },
            new[] { HolidayKind.Remembrance, HolidayKind.HighHolyDay, HolidayKind.Harvest, HolidayKind.Pilgrimage },
            new[] { ReligionOrganizationKind.Shrine, ReligionOrganizationKind.Temple, ReligionOrganizationKind.MissionaryOrder },
            new[] { "звезда на погоне", "разбитый шлем", "имя на стене" },
            new[] { FactionId.RustRaiders, FactionId.EmpireOfDawn },
            500, 650, 350, 550, 75, 2, 4),

        new(
            ReligionArchetype.PilgrimWay,
            "Путь паломника",
            "Вера в дороге: святыня там, где остановился и починил корпус.",
            new[] { DeityKind.Spirit, DeityKind.Saint, DeityKind.Goddess },
            new[] { DeityDomain.Time, DeityDomain.Light, DeityDomain.Nature, DeityDomain.Fortune, DeityDomain.Healing },
            new[] { "Путь", "Тропа", "Караван", "Стоянка", "Дорога" },
            new[] { "Долгой Дороги", "Солёных Звёзд", "Попутного Ветра", "Каждого Привала", "Седьмой Стоянки" },
            new[] { "Караван Солёных Звёзд", "Путь Каждого Привала", "Тропа Седьмой Стоянки" },
            new[]
            {
                "Святыня там, где ты остановился и починил корпус.",
                "Вера в дороге измеряется пройденным, а не обещанным.",
                "Паломник, вернувшийся домой, приносит чужую молитву.",
                "Не спорь с попутчиком о богах до первой бури.",
            },
            new[] { HolidayKind.Pilgrimage, HolidayKind.HighHolyDay, HolidayKind.Harvest, HolidayKind.Mystery },
            new[] { ReligionOrganizationKind.PilgrimHouse, ReligionOrganizationKind.Shrine, ReligionOrganizationKind.Temple },
            new[] { "посох и звезда", "следы на песке", "стоянка с фонарём" },
            new[] { FactionId.GreatArchitectCult, FactionId.FreeTradersGuild },
            450, 300, 650, 750, 55, 1, 2),
    };

    private static readonly RitualTemplate[] Rituals =
    {
        new(RitualKind.Prayer, "Молитва", "Короткое обращение к высшим и к тишине.", 100, 1, 0, 0, 0, false, false, 1,
            new[] { new RitualEffect(RitualEffectKind.Piety, 40), new RitualEffect(RitualEffectKind.Morale, 20), new RitualEffect(RitualEffectKind.Doubt, -10) }),
        new(RitualKind.Sacrifice, "Жертвоприношение", "Дары на алтарь: свечи, топливо, припасы.", 250, 1, 2, 10, 0, true, false, 5,
            new[] { new RitualEffect(RitualEffectKind.Piety, 70), new RitualEffect(RitualEffectKind.Sanctity, 30), new RitualEffect(RitualEffectKind.Doubt, -25), new RitualEffect(RitualEffectKind.Morale, 30) }),
        new(RitualKind.Pilgrimage, "Паломничество", "Дальний выход к святыне с возвращением и рассказом.", 400, 1, 0, 50, 0, false, false, 30,
            new[] { new RitualEffect(RitualEffectKind.Piety, 120), new RitualEffect(RitualEffectKind.Reputation, 40), new RitualEffect(RitualEffectKind.Morale, 40), new RitualEffect(RitualEffectKind.Doubt, -40) }),
        new(RitualKind.Fast, "Пост", "Воздержание ради ясности и памяти.", 300, 1, 0, 0, 0, false, false, 5,
            new[] { new RitualEffect(RitualEffectKind.Piety, 80), new RitualEffect(RitualEffectKind.Health, -20), new RitualEffect(RitualEffectKind.Doubt, -30), new RitualEffect(RitualEffectKind.Morale, 10) }),
        new(RitualKind.Festival, "Праздник", "Общинный праздник с общей трапезой и песнями.", 150, 5, 0, 30, 0, false, true, 10,
            new[] { new RitualEffect(RitualEffectKind.Morale, 80), new RitualEffect(RitualEffectKind.Reputation, 30), new RitualEffect(RitualEffectKind.Piety, 20) }),
        new(RitualKind.Initiation, "Посвящение", "Приём нового верующего с обетом и свидетелями.", 200, 2, 0, 20, 0, true, false, 10,
            new[] { new RitualEffect(RitualEffectKind.Piety, 60), new RitualEffect(RitualEffectKind.Reputation, 20), new RitualEffect(RitualEffectKind.Morale, 30) }),
        new(RitualKind.Wedding, "Свадьба", "Обет двух верующих перед алтарём и общиной.", 250, 2, 0, 40, 0, true, false, 30,
            new[] { new RitualEffect(RitualEffectKind.Morale, 60), new RitualEffect(RitualEffectKind.Health, 20), new RitualEffect(RitualEffectKind.Reputation, 20) }),
        new(RitualKind.Funeral, "Похороны", "Проводы погибшего и запись имени в память.", 200, 2, 1, 0, 0, true, false, 5,
            new[] { new RitualEffect(RitualEffectKind.Morale, 40), new RitualEffect(RitualEffectKind.Health, 10), new RitualEffect(RitualEffectKind.Reputation, 20), new RitualEffect(RitualEffectKind.Doubt, -20) }),
        new(RitualKind.Inquisition, "Инквизиция", "Дознание и очищение общины от ереси.", 500, 3, 0, 20, 400, true, false, 30,
            new[] { new RitualEffect(RitualEffectKind.Sanctity, 60), new RitualEffect(RitualEffectKind.Wanted, 30), new RitualEffect(RitualEffectKind.Doubt, -50), new RitualEffect(RitualEffectKind.Reputation, -30) }),
        new(RitualKind.Procession, "Крестный ход", "Шествие с символом веры по улицам и палубам.", 200, 4, 0, 15, 0, false, true, 10,
            new[] { new RitualEffect(RitualEffectKind.Morale, 50), new RitualEffect(RitualEffectKind.Reputation, 40), new RitualEffect(RitualEffectKind.Sanctity, 20) }),
        new(RitualKind.Tithe, "Десятина", "Сбор десятины и пожертвований в казну общины.", 100, 1, 0, 10, 0, false, false, 1,
            new[] { new RitualEffect(RitualEffectKind.Piety, 30), new RitualEffect(RitualEffectKind.Sanctity, 10), new RitualEffect(RitualEffectKind.Reputation, 10) }),
    };

    private static readonly ClergyRankDefinition[] Clergy =
    {
        new(ClergyRank.Novice, "Послушник", "Учится, носит воду и слушает устав.", 400, -40),
        new(ClergyRank.Acolyte, "Алтарник", "Допущен к обрядам и утвари.", 250, -20),
        new(ClergyRank.Priest, "Жрец", "Ведёт обряды прихода и говорит с верующими.", 200, 10),
        new(ClergyRank.Elder, "Старейшина", "Совет храма, хозяйство и летопись.", 100, 30),
        new(ClergyRank.Bishop, "Епископ", "Надзор над несколькими храмами и дознание.", 40, 60),
        new(ClergyRank.Primate, "Примас", "Глава организации и голос веры при власти.", 10, 100),
    };

    private static readonly ReligionOrganizationKindDefinition[] Organizations =
    {
        new(ReligionOrganizationKind.Shrine, "Святилище", "Малая точка культа: алтарь, свеча и ящик для даров.", 20, 220, -40, -20),
        new(ReligionOrganizationKind.Temple, "Храм", "Основное здание прихода с залом для обрядов.", 120, 1400, 20, 10),
        new(ReligionOrganizationKind.Cathedral, "Собор", "Главный храм города или станции, центр власти веры.", 600, 6000, 120, 30),
        new(ReligionOrganizationKind.Monastery, "Монастырь", "Затвор, летопись, ремесло и собственные угодья.", 80, 900, 40, 20),
        new(ReligionOrganizationKind.Sect, "Секта", "Узкий круг с жёсткими правилами и тайными чтениями.", 15, 180, -60, 40),
        new(ReligionOrganizationKind.MissionaryOrder, "Миссионерский орден", "Дальние рейсы, обращение и сбор пожертвований.", 40, 500, 60, 50),
        new(ReligionOrganizationKind.Seminary, "Семинария", "Обучение духовенства и переписывание мануалов.", 60, 700, 50, 15),
        new(ReligionOrganizationKind.PilgrimHouse, "Странноприимный дом", "Ночлег паломников, слухи и обмен новостями.", 40, 600, -10, 5),
    };

    private static readonly string[] ValuePool =
    {
        "милосердие", "порядок", "тишина", "знание", "верность", "гостеприимство",
        "труд", "честь", "терпение", "щедрость", "чистота", "память",
    };

    private static readonly string[] TabooPool =
    {
        "не осквернять алтарь неучтённым грузом",
        "не лгать у престола",
        "не есть заупокойную пищу",
        "не называть Творца по имени",
        "не уносить свечу из храма",
        "не спать в святилище без обета",
        "не торговать в день поста",
        "не снимать символ веры при чужих",
        "не вскрывать чужой чёрный ящик",
        "не мешать обряду посвящения",
        "не считать десятину милостыней",
        "не хоронить в открытом космосе без слова",
    };

    private static readonly string[] DogmaTitlePool =
    {
        "О начале", "О долге", "О тишине", "О грузе", "О суде", "О памяти", "О дороге", "О ремонте",
    };

    private static readonly string[] DeityNamePrefixes =
    {
        "Арх", "Вел", "Тис", "Мор", "Ксал", "Нур", "Эль", "Дра",
        "Сев", "Лум", "Ор", "Вей", "Зар", "Тен", "Кор", "Ир",
    };

    private static readonly string[] DeityNameSuffixes =
    {
        "он", "ая", "ис", "ур", "эль", "ат", "ия", "ор",
        "ум", "ей", "ан", "исса", "ота", "ир", "ас", "ена",
    };

    private static readonly string[] ClergyNamePrefixes =
    {
        "Отец", "Мать", "Брат", "Сестра", "Настоятель", "Владыка", "Служитель", "Хранитель",
    };

    private static readonly string[] DeityEpithets =
    {
        "Держащий Чертёж", "Первый Инженер", "Слушающий Тишину", "За Кормой",
        "Вечный Двигатель", "Третий Протокол", "Тёплый Корпус", "Держащий Иглу",
        "Красный Контур", "Щит Экипажа", "Считающий Звёзды", "Честная Накладная",
        "Тихий Счётчик", "Хранитель Чёрных Ящиков", "Открытая Страница", "Хранитель Мануала",
        "Солёный Ветер", "Каменный Корень", "Утренний Маяк", "Навигационная Звезда",
        "Бросок Монеты", "Седьмая Попытка", "Ход Хронометра", "Долгая Вахта",
        "Последний Приговор", "Печать Розыска",
    };

    private static readonly string[] SymbolPalette =
    {
        "#E8C46A", "#B9B4A5", "#7A1F1F", "#1F3A5F", "#2E6B4F",
        "#4B4B57", "#3B1F52", "#0F0F12", "#C0C0C8", "#8A5A2B",
    };

    private static readonly ReligionArchetypeDefinition[] ArchetypeList = Archetypes;
    private static readonly RitualTemplate[] RitualList = Rituals;
    private static readonly ClergyRankDefinition[] ClergyList = Clergy;
    private static readonly ReligionOrganizationKindDefinition[] OrganizationList = Organizations;

    /// <summary>Определения всех 12 архетипов религий в порядке <see cref="ReligionArchetype"/>.</summary>
    public static IReadOnlyList<ReligionArchetypeDefinition> ArchetypeDefinitions { get; }
        = new ReadOnlyCollection<ReligionArchetypeDefinition>(ArchetypeList);

    /// <summary>Шаблоны всех 11 обрядов в порядке <see cref="RitualKind"/>.</summary>
    public static IReadOnlyList<RitualTemplate> RitualTemplates { get; }
        = new ReadOnlyCollection<RitualTemplate>(RitualList);

    /// <summary>Определения 6 рангов духовенства.</summary>
    public static IReadOnlyList<ClergyRankDefinition> ClergyRanks { get; }
        = new ReadOnlyCollection<ClergyRankDefinition>(ClergyList);

    /// <summary>Определения 8 видов религиозных организаций.</summary>
    public static IReadOnlyList<ReligionOrganizationKindDefinition> OrganizationKinds { get; }
        = new ReadOnlyCollection<ReligionOrganizationKindDefinition>(OrganizationList);

    /// <summary>Пул ценностей веры.</summary>
    public static IReadOnlyList<string> Values { get; } = new ReadOnlyCollection<string>(ValuePool);

    /// <summary>Пул табу веры.</summary>
    public static IReadOnlyList<string> Taboos { get; } = new ReadOnlyCollection<string>(TabooPool);

    /// <summary>Пул заголовков догматов.</summary>
    public static IReadOnlyList<string> DogmaTitles { get; } = new ReadOnlyCollection<string>(DogmaTitlePool);

    /// <summary>Пул первых частей имени божества.</summary>
    public static IReadOnlyList<string> DeityNamePrefixesList { get; } = new ReadOnlyCollection<string>(DeityNamePrefixes);

    /// <summary>Пул вторых частей имени божества.</summary>
    public static IReadOnlyList<string> DeityNameSuffixesList { get; } = new ReadOnlyCollection<string>(DeityNameSuffixes);

    /// <summary>Пул обращений к духовенству.</summary>
    public static IReadOnlyList<string> ClergyNamePrefixesList { get; } = new ReadOnlyCollection<string>(ClergyNamePrefixes);

    /// <summary>Пул эпитетов божеств.</summary>
    public static IReadOnlyList<string> DeityEpithetPool { get; } = new ReadOnlyCollection<string>(DeityEpithets);

    /// <summary>Палитра священных цветов в формате <c>#RRGGBB</c>.</summary>
    public static IReadOnlyList<string> SymbolColors { get; } = new ReadOnlyCollection<string>(SymbolPalette);

    /// <summary>Возвращает определение архетипа религии.</summary>
    /// <param name="archetype">Архетип; неизвестное значение приводится к монотеизму.</param>
    public static ReligionArchetypeDefinition GetArchetype(ReligionArchetype archetype)
    {
        int index = (int)archetype;
        return index < 0 || index >= ArchetypeList.Length ? ArchetypeList[0] : ArchetypeList[index];
    }

    /// <summary>Пытается получить определение архетипа без подмены значения.</summary>
    /// <param name="archetype">Архетип.</param>
    /// <param name="definition">Определение или <see langword="null"/>.</param>
    public static bool TryGetArchetype(ReligionArchetype archetype, out ReligionArchetypeDefinition? definition)
    {
        int index = (int)archetype;
        if (index < 0 || index >= ArchetypeList.Length)
        {
            definition = null;
            return false;
        }

        definition = ArchetypeList[index];
        return true;
    }

    /// <summary>Возвращает шаблон обряда по типу.</summary>
    /// <param name="kind">Тип обряда; неизвестное значение приводится к молитве.</param>
    public static RitualTemplate GetRitualTemplate(RitualKind kind)
    {
        int index = (int)kind;
        return index < 0 || index >= RitualList.Length ? RitualList[0] : RitualList[index];
    }

    /// <summary>Пытается получить шаблон обряда без подмены значения.</summary>
    /// <param name="kind">Тип обряда.</param>
    /// <param name="template">Шаблон или <see langword="null"/>.</param>
    public static bool TryGetRitualTemplate(RitualKind kind, out RitualTemplate? template)
    {
        int index = (int)kind;
        if (index < 0 || index >= RitualList.Length)
        {
            template = null;
            return false;
        }

        template = RitualList[index];
        return true;
    }

    /// <summary>Возвращает определение ранга духовенства.</summary>
    /// <param name="rank">Ранг; неизвестное значение приводится к послушнику.</param>
    public static ClergyRankDefinition GetClergyRank(ClergyRank rank)
    {
        int index = (int)rank;
        return index < 0 || index >= ClergyList.Length ? ClergyList[0] : ClergyList[index];
    }

    /// <summary>Возвращает определение вида организации.</summary>
    /// <param name="kind">Вид; неизвестное значение приводится к святилищу.</param>
    public static ReligionOrganizationKindDefinition GetOrganizationKind(ReligionOrganizationKind kind)
    {
        int index = (int)kind;
        return index < 0 || index >= OrganizationList.Length ? OrganizationList[0] : OrganizationList[index];
    }

    /// <summary>Возвращает пул названий праздников указанного типа.</summary>
    /// <param name="kind">Тип праздника.</param>
    public static IReadOnlyList<string> HolidayNames(HolidayKind kind) => kind switch
    {
        HolidayKind.HighHolyDay => new[]
        {
            "День Чертёжного Света", "Соборная Десятина", "Праздник Единого Слова", "День Заступницы",
        },
        HolidayKind.Fast => new[] { "Долгий Пост", "Тихая Неделя", "Пост Чёрного Ящика", "Дни Сухого Пайка" },
        HolidayKind.Harvest => new[] { "Праздник Урожая Гелия", "Сбор Топлива", "День Богатой Жилы", "Урожай Глубин" },
        HolidayKind.Remembrance => new[] { "Ночь Экипажей", "Поминовение Тихого Груза", "День Погибших Капитанов", "Стена Имён" },
        HolidayKind.Pilgrimage => new[] { "Выход к Святыне", "Дорога к Первому Храму", "Паломничество к Нулевой Точке", "Тропа Семи Стоянок" },
        HolidayKind.Initiation => new[] { "Ступень Послушника", "День Первого Обета", "Посвящение Алтарников", "Ночь Второго Ключа" },
        HolidayKind.Mystery => new[] { "Ночь Семи Печатей", "Чтение Внутреннего Света", "Третья Ступень", "Молчание Покрова" },
        _ => new[] { "Праздник", "День памяти", "Тихая дата", "Общий сбор" },
    };

    /// <summary>Возвращает описание праздника указанного типа.</summary>
    /// <param name="kind">Тип праздника.</param>
    public static string HolidayDescription(HolidayKind kind) => kind switch
    {
        HolidayKind.HighHolyDay => "Главный праздник веры: общее собрание, чтение догматов и сбор десятины.",
        HolidayKind.Fast => "Пост и воздержание: торговля ограничена, обряды идут тихо.",
        HolidayKind.Harvest => "Праздник добычи и топлива: благодарность за груз и ремонт.",
        HolidayKind.Remembrance => "Поминовение мёртвых: имена погибших читают вслух до рассвета.",
        HolidayKind.Pilgrimage => "Массовый выход к святыне: паломники идут к храму или к руинам.",
        HolidayKind.Initiation => "День посвящения: послушники приносят обет и получают первый ранг.",
        HolidayKind.Mystery => "Ночь мистерий: тайные чтения и притчи для посвящённых ступеней.",
        _ => "Общинный праздник веры.",
    };

    /// <summary>Проверяет, что архетип известен каталогу.</summary>
    /// <param name="archetype">Проверяемый архетип.</param>
    public static bool IsKnownArchetype(ReligionArchetype archetype)
        => TryGetArchetype(archetype, out _);
}
