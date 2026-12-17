using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Npc;

namespace DarkSpace.Core.Population;

/// <summary>Визуальный/культурный профиль расы для процедурной внешности NPC.</summary>
public sealed class PopulationRaceProfile
{
    internal PopulationRaceProfile(
        RaceArchetype archetype,
        string label,
        PopulationSurfaceKind surface,
        PopulationEarKind ears,
        PopulationHeadOrnament ornament,
        PopulationBodyBuild build,
        int minHeightCm,
        int maxHeightCm,
        uint[] skinPalette,
        uint[] eyePalette,
        uint[] outfitPalette,
        string languageTemplate,
        PopulationVoiceCharacter[] voiceCharacters,
        PopulationDistrictKind preferredDistrict,
        string cultureNote,
        string biomeAffinity)
    {
        Archetype = archetype;
        Label = label;
        Surface = surface;
        Ears = ears;
        Ornament = ornament;
        Build = build;
        MinHeightCm = minHeightCm;
        MaxHeightCm = maxHeightCm;
        SkinPalette = Array.AsReadOnly((uint[])skinPalette.Clone());
        EyePalette = Array.AsReadOnly((uint[])eyePalette.Clone());
        OutfitPalette = Array.AsReadOnly((uint[])outfitPalette.Clone());
        LanguageTemplate = languageTemplate;
        VoiceCharacters = Array.AsReadOnly((PopulationVoiceCharacter[])voiceCharacters.Clone());
        PreferredDistrict = preferredDistrict;
        CultureNote = cultureNote;
        BiomeAffinity = biomeAffinity;
    }

    /// <summary>Архетип расы.</summary>
    public RaceArchetype Archetype { get; }

    /// <summary>Русская подпись расы.</summary>
    public string Label { get; }

    /// <summary>Тип поверхности тела.</summary>
    public PopulationSurfaceKind Surface { get; }

    /// <summary>Форма ушей/боковых органов.</summary>
    public PopulationEarKind Ears { get; }

    /// <summary>Украшение/орган на голове.</summary>
    public PopulationHeadOrnament Ornament { get; }

    /// <summary>Базовое телосложение.</summary>
    public PopulationBodyBuild Build { get; }

    /// <summary>Минимальный рост, см.</summary>
    public int MinHeightCm { get; }

    /// <summary>Максимальный рост, см.</summary>
    public int MaxHeightCm { get; }

    /// <summary>Палитра оттенков кожи/корпуса (0xRRGGBB).</summary>
    public IReadOnlyList<uint> SkinPalette { get; }

    /// <summary>Палитра глаз/визора (0xRRGGBB).</summary>
    public IReadOnlyList<uint> EyePalette { get; }

    /// <summary>Палитра одежды/акцентов (0xRRGGBB).</summary>
    public IReadOnlyList<uint> OutfitPalette { get; }

    /// <summary>Шаблон русского названия наречия расы.</summary>
    public string LanguageTemplate { get; }

    /// <summary>Допустимые характеры голоса расы.</summary>
    public IReadOnlyList<PopulationVoiceCharacter> VoiceCharacters { get; }

    /// <summary>Предпочитаемый тип квартала/роли в месте.</summary>
    public PopulationDistrictKind PreferredDistrict { get; }

    /// <summary>Безопасная культурная заметка.</summary>
    public string CultureNote { get; }

    /// <summary>Биомная совместимость/тяготение (для весов состава).</summary>
    public string BiomeAffinity { get; }
}

/// <summary>Профиль архетипа NPC в населении: профессия, услуги, товары и заготовки.</summary>
public sealed class PopulationRoleProfile
{
    internal PopulationRoleProfile(
        NpcArchetype archetype,
        string profession,
        string category,
        PopulationServiceKind service,
        string[] tradeGoods,
        string[] questHooks,
        PopulationOutfitKind[] outfits,
        PopulationAnchorKind anchor,
        int shiftStartHour,
        int shiftEndHour)
    {
        Archetype = archetype;
        Profession = profession;
        Category = category;
        Service = service;
        TradeGoods = Array.AsReadOnly((string[])tradeGoods.Clone());
        QuestHooks = Array.AsReadOnly((string[])questHooks.Clone());
        Outfits = Array.AsReadOnly((PopulationOutfitKind[])outfits.Clone());
        Anchor = anchor;
        ShiftStartHour = shiftStartHour;
        ShiftEndHour = shiftEndHour;
    }

    /// <summary>Архетип NPC.</summary>
    public NpcArchetype Archetype { get; }

    /// <summary>Название профессии для карточки.</summary>
    public string Profession { get; }

    /// <summary>Категория роли (торговля, сервис, власть, вера, ремесло, наука, медицина, транспорт, гость).</summary>
    public string Category { get; }

    /// <summary>Основная услуга роли.</summary>
    public PopulationServiceKind Service { get; }

    /// <summary>Типичные товары/предложения (как данные для рынка/диалога).</summary>
    public IReadOnlyList<string> TradeGoods { get; }

    /// <summary>Заготовки поручений/квестовых крючков.</summary>
    public IReadOnlyList<string> QuestHooks { get; }

    /// <summary>Подходящая одежда/форма.</summary>
    public IReadOnlyList<PopulationOutfitKind> Outfits { get; }

    /// <summary>Типичный якорь на месте.</summary>
    public PopulationAnchorKind Anchor { get; }

    /// <summary>Начало смены (час 0…23).</summary>
    public int ShiftStartHour { get; }

    /// <summary>Конец смены (час 0…23).</summary>
    public int ShiftEndHour { get; }
}

/// <summary>Шаблон описания квартала/анклава.</summary>
public sealed class PopulationDistrictTemplate
{
    internal PopulationDistrictTemplate(
        PopulationDistrictKind kind,
        string name,
        string description,
        int baseShare,
        bool isEnclave)
    {
        Kind = kind;
        Name = name;
        Description = description;
        BaseShare = baseShare;
        IsEnclave = isEnclave;
    }

    /// <summary>Тип квартала.</summary>
    public PopulationDistrictKind Kind { get; }

    /// <summary>Название квартала.</summary>
    public string Name { get; }

    /// <summary>Описание атмосферы.</summary>
    public string Description { get; }

    /// <summary>Базовая доля населения в промилле (до нормализации).</summary>
    public int BaseShare { get; }

    /// <summary>Является ли квартал общинным анклавом.</summary>
    public bool IsEnclave { get; }
}

/// <summary>
/// Каталог контента населения: профили 8 рас, 14 ролевых архетипов, культуры, религии,
/// кварталы, безопасные темы напряжённости, аксессуары, маски, приветствия и подписи для UI.
/// </summary>
/// <remarks>
/// Все данные — только чтение, без зависимостей от Godot и состояния мира. Культурные
/// различия описываются через обычаи, ремёсла, календари и политику; формулы не содержат
/// уничижительных стереотипов или «врождённой» враждебности расы.
/// </remarks>
public static class PopulationCatalog
{
    private const string SafeCultural = "Cultural";
    private const string SafePolitical = "Political";
    private const string SafeReligious = "Religious";
    private const string SafeEconomic = "Economic";

    private static readonly string[] CultureNames =
    {
        "Фронтирная",
        "Станционная",
        "Гильдейская",
        "Имперская",
        "Приходская",
        "Клановая",
        "Академическая",
        "Портовая",
    };

    private static readonly string[] CultureNotes =
    {
        "Привычка чинить своими руками, краткие договоры и взаимная выручка.",
        "Распорядок смен, круговая ответственность за герметичность и общие журналы.",
        "Торговая этика, векселя, весы и уважение к точной сделке.",
        "Церемонии, учёт, патрули и уважение к уставу.",
        "Календарь обрядов, тихие праздники и общие трапезы.",
        "Слово старейшины, гостеприимство и память о долгах.",
        "Открытые семинары, архивы и спорные публикации.",
        "Многоязычные причалы, посредничество и обмен новостями.",
    };

    private static readonly string[] ReligionNames =
    {
        "Светский прагматизм",
        "Вселенское Православие (Великий Архитектор)",
        "Устав Ордена Хранителей",
        "Пепельный путь (память предков)",
        "Созерцатели Пустоты",
        "Культ домашнего очага",
    };

    private static readonly string[] ReligionNotes =
    {
        "Без обрядов, но с расчётом и запасным планом.",
        "Архитектор чинит всё; обряды — форма технического обслуживания души.",
        "Знание под замком; порядок и мануалы важнее спешки.",
        "Предки помнят долги; свечи и списки имён.",
        "Тишина, наблюдение и уважение к расстоянию между звёздами.",
        "Гостеприимство, общий стол и память о доме.",
    };

    private static readonly PopulationRaceProfile[] RaceProfilesValue =
    {
        new(RaceArchetype.Human, "Люди", PopulationSurfaceKind.Smooth, PopulationEarKind.Round, PopulationHeadOrnament.None,
            PopulationBodyBuild.Average, 158, 192,
            new uint[] { 0xF1C9A5u, 0xD9A77Au, 0xB9825Au, 0x8D5E43u, 0xE8C3A0u },
            new uint[] { 0x3B6E8Fu, 0x5A4632u, 0x4F7A52u, 0x6B5B95u },
            new uint[] { 0x3E6B89u, 0x8A5A3Cu, 0x5B7A4Eu, 0x7A4E6Bu, 0x4D5B6Bu },
            "Наречие",
            new[] { PopulationVoiceCharacter.Neutral, PopulationVoiceCharacter.Resonant, PopulationVoiceCharacter.Growl },
            PopulationDistrictKind.Residential,
            "Колониальные привычки: быстро чинить, громко спорить и помогать соседям.",
            "умеренные миры и орбитальные узлы"),
        new(RaceArchetype.Reptilian, "Рептилоиды", PopulationSurfaceKind.Scaly, PopulationEarKind.None, PopulationHeadOrnament.Crest,
            PopulationBodyBuild.Slender, 170, 210,
            new uint[] { 0x5E8C61u, 0x3F7259u, 0x7A9351u, 0x9C7A4Cu, 0x4C6E6Au },
            new uint[] { 0xD9B44Au, 0xC46A3Au, 0x9CCF6Au, 0xE0C878u },
            new uint[] { 0x6B4E2Eu, 0x7A5C3Au, 0x4F5D3Au, 0x8A6A45u, 0x5C4A5Eu },
            "Шипящее наречие",
            new[] { PopulationVoiceCharacter.Growl, PopulationVoiceCharacter.Resonant, PopulationVoiceCharacter.Whisper },
            PopulationDistrictKind.TradeQuarter,
            "Долгий счёт и память о договорах; не любят спешки и открытого огня в помещениях.",
            "тёплые пустынные и вулканические миры"),
        new(RaceArchetype.Insectoid, "Насекомообразные", PopulationSurfaceKind.Chitin, PopulationEarKind.Antennae, PopulationHeadOrnament.Antennae,
            PopulationBodyBuild.Small, 135, 175,
            new uint[] { 0x6E4A3Au, 0x4E3A5Eu, 0x5C6E3Au, 0x8A5E3Au, 0x3A5E5Eu },
            new uint[] { 0xE0C040u, 0x8FD0A0u, 0xD08050u, 0xB0A0F0u },
            new uint[] { 0x5A6B3Au, 0x6B4A5Eu, 0x3A5E6Bu, 0x7A5A3Au, 0x4E4E5Eu },
            "Кликовое наречие",
            new[] { PopulationVoiceCharacter.Click, PopulationVoiceCharacter.Buzz, PopulationVoiceCharacter.Neutral },
            PopulationDistrictKind.Industrial,
            "Коллективные артели и общие журналы; ценят точность и не любят громких одиночек.",
            "джунглевые и радиоактивные миры"),
        new(RaceArchetype.EnergyBeing, "Энергетические сущности", PopulationSurfaceKind.Energy, PopulationEarKind.None, PopulationHeadOrnament.Halo,
            PopulationBodyBuild.Floating, 150, 230,
            new uint[] { 0x7FD8FFu, 0xB58CFFu, 0xFFD27Fu, 0x8CFFD0u, 0xFF9CE0u },
            new uint[] { 0xFFFFFFu, 0x9CE8FFu, 0xFFE2A0u, 0xD8B0FFu },
            new uint[] { 0x3E6B9Au, 0x6E4E9Au, 0x2E8A8Au, 0x9A6E3Eu, 0x4E5E8Au },
            "Певучее наречие",
            new[] { PopulationVoiceCharacter.Chant, PopulationVoiceCharacter.Warble, PopulationVoiceCharacter.Whisper },
            PopulationDistrictKind.Temple,
            "Мыслят образами и паузами; к материальным вещам относятся как к гостям.",
            "газовые гиганты и звёздные короны"),
        new(RaceArchetype.Cyborg, "Киборги", PopulationSurfaceKind.Synthetic, PopulationEarKind.Round, PopulationHeadOrnament.Plates,
            PopulationBodyBuild.Broad, 165, 205,
            new uint[] { 0xB8BCC4u, 0x8E96A0u, 0xC9B8A0u, 0x9AA8B8u, 0xD0C4B0u },
            new uint[] { 0x7DFF5Au, 0xFFB347u, 0x7FD8FFu, 0xFF6E6Eu },
            new uint[] { 0x5A6470u, 0x6B5A4Au, 0x3E5E6Bu, 0x7A6E5Au, 0x4A5A4Eu },
            "Машинное наречие",
            new[] { PopulationVoiceCharacter.Neutral, PopulationVoiceCharacter.Buzz, PopulationVoiceCharacter.Resonant },
            PopulationDistrictKind.Docking,
            "Вечный ремонт и апгрейд; дружбу меряют совместимостью разъёмов и надёжностью.",
            "станции и миры с металлом"),
        new(RaceArchetype.Synthetic, "Синтетики", PopulationSurfaceKind.Synthetic, PopulationEarKind.None, PopulationHeadOrnament.Antennae,
            PopulationBodyBuild.Slender, 160, 200,
            new uint[] { 0xD8DEE6u, 0xA8B4C0u, 0xB8C8D8u, 0xC8C0B0u, 0x9FB0C0u },
            new uint[] { 0x4DA3FFu, 0x7DFF5Au, 0xFFD166u, 0xFF7F9Au },
            new uint[] { 0x4A5A6Bu, 0x5E6B7Au, 0x6B5E4Au, 0x3E5E5Eu, 0x5A4E6Bu },
            "Дискретное наречие",
            new[] { PopulationVoiceCharacter.Neutral, PopulationVoiceCharacter.Buzz, PopulationVoiceCharacter.Whisper },
            PopulationDistrictKind.TradeQuarter,
            "Логика, ирония по расчёту и уважение к протоколам; не понимают спешки без причины.",
            "станции и планеты-фабрики"),
        new(RaceArchetype.Amphibious, "Амфибии", PopulationSurfaceKind.Amphibian, PopulationEarKind.Fin, PopulationHeadOrnament.Frills,
            PopulationBodyBuild.Slender, 162, 198,
            new uint[] { 0x5FA8A0u, 0x4A8A9Au, 0x6AA87Au, 0x7A9CB0u, 0x4E9E8Au },
            new uint[] { 0xE8D87Au, 0x9CE8F0u, 0xFFB070u, 0xC0F0A0u },
            new uint[] { 0x3E7A8Au, 0x4A6B9Au, 0x3E8A6Au, 0x8A6A4Au, 0x5E5A9Au },
            "Хоровое наречие",
            new[] { PopulationVoiceCharacter.Chant, PopulationVoiceCharacter.Resonant, PopulationVoiceCharacter.Warble },
            PopulationDistrictKind.HarborQuarters,
            "Две среды и хоровое согласие; ценят навигацию, воду и вежливые переговоры.",
            "океанические миры и подповерхностные купола"),
        new(RaceArchetype.Fungoid, "Грибоиды", PopulationSurfaceKind.Mycelial, PopulationEarKind.Cilia, PopulationHeadOrnament.Crest,
            PopulationBodyBuild.Broad, 150, 190,
            new uint[] { 0xC8B89Au, 0xA89A7Au, 0xB8C8A0u, 0xD0B8B0u, 0x9AA88Au },
            new uint[] { 0xD8E8A0u, 0xFFD0A0u, 0xC0B0F0u, 0x9AE8C0u },
            new uint[] { 0x6B6A4Au, 0x7A5A5Eu, 0x4E6A4Au, 0x8A7A5Au, 0x5A5A6Au },
            "Мицелиальное наречие",
            new[] { PopulationVoiceCharacter.Whisper, PopulationVoiceCharacter.Resonant, PopulationVoiceCharacter.Warble },
            PopulationDistrictKind.HarborQuarters,
            "Сети взаимопомощи и терпение; обмениваются новостями и спорами, как спорами мицелия.",
            "токсичные и джунглевые миры"),
    };

    private static readonly PopulationRoleProfile[] RoleProfilesValue =
    {
        new(NpcArchetype.Dockworker, "Грузчик", "Ремесло и логистика", PopulationServiceKind.Information,
            new[] { "Паллеты", "Кабельные стяжки", "Рабочие перчатки" },
            new[] { "Помочь разгрузить контейнер с маркировкой «не трясти».", "Найти пропавший манифест в доке." },
            new[] { PopulationOutfitKind.WorkVest, PopulationOutfitKind.UtilitySuit, PopulationOutfitKind.Hardsuit },
            PopulationAnchorKind.Dockside, 6, 20),
        new(NpcArchetype.Trader, "Торговец", "Торговля", PopulationServiceKind.Trade,
            new[] { "Чай", "Специи", "Ремкомплекты", "Ткань", "Мелкие приборы" },
            new[] { "Привезти партию товара по фиксированной цене.", "Проверить слух о дефиците в соседнем узле." },
            new[] { PopulationOutfitKind.MerchantCoat, PopulationOutfitKind.Suit, PopulationOutfitKind.Cloak },
            PopulationAnchorKind.Stall, 8, 22),
        new(NpcArchetype.Pilgrim, "Паломник", "Гости и вера", PopulationServiceKind.Blessing,
            new[] { "Свечи", "Дорожные амулеты", "Сухой паёк" },
            new[] { "Проводить до храма или тихого угла.", "Передать письмо общине в другом порту." },
            new[] { PopulationOutfitKind.PilgrimWrap, PopulationOutfitKind.Robe, PopulationOutfitKind.Cloak },
            PopulationAnchorKind.Shrine, 7, 21),
        new(NpcArchetype.Guard, "Охрана", "Власть и порядок", PopulationServiceKind.Information,
            new[] { "Служебные бланки", "Фонари" },
            new[] { "Сообщить о подозрительном грузе у шлюза.", "Помочь с регистрацией транспондера." },
            new[] { PopulationOutfitKind.Uniform, PopulationOutfitKind.Armor, PopulationOutfitKind.Hardsuit },
            PopulationAnchorKind.Gate, 0, 24),
        new(NpcArchetype.Pirate, "Рейдер", "Криминал и фронтир", PopulationServiceKind.Trade,
            new[] { "Серый груз", "Снятые детали", "Контрабандный чай" },
            new[] { "Перевезти груз без декларации.", "Найти должника до того, как его найдут другие." },
            new[] { PopulationOutfitKind.Cloak, PopulationOutfitKind.Armor, PopulationOutfitKind.UtilitySuit },
            PopulationAnchorKind.Street, 18, 4),
        new(NpcArchetype.Engineer, "Инженер", "Ремесло и логистика", PopulationServiceKind.Repair,
            new[] { "Уплотнители", "Предохранители", "Смазка", "Кабели" },
            new[] { "Починить насос в жилом отсеке.", "Найти причину ложных сирен в доке." },
            new[] { PopulationOutfitKind.UtilitySuit, PopulationOutfitKind.WorkVest, PopulationOutfitKind.Hardsuit },
            PopulationAnchorKind.Workstation, 6, 22),
        new(NpcArchetype.Barkeep, "Бармен", "Сервис", PopulationServiceKind.Board,
            new[] { "Компот", "Чай", "Похлёбка", "Сухари" },
            new[] { "Выслушать посетителя и передать слух.", "Уладить спор за столиком без драки." },
            new[] { PopulationOutfitKind.Apron, PopulationOutfitKind.Robe, PopulationOutfitKind.WorkVest },
            PopulationAnchorKind.Counter, 9, 23),
        new(NpcArchetype.Scientist, "Учёный", "Наука", PopulationServiceKind.Information,
            new[] { "Карты данных", "Фильтры", "Дозиметры" },
            new[] { "Снять показания с аномалии рядом с местом.", "Найти пропавшую экспедиционную капсулу." },
            new[] { PopulationOutfitKind.Suit, PopulationOutfitKind.UtilitySuit, PopulationOutfitKind.Robe },
            PopulationAnchorKind.Workstation, 8, 20),
        new(NpcArchetype.Colonist, "Колонист", "Жители", PopulationServiceKind.Rumors,
            new[] { "Сушёные овощи", "Семена", "Кустарная утварь" },
            new[] { "Принести воду или фильтр для общины.", "Помочь с ремонтом общего генератора." },
            new[] { PopulationOutfitKind.WorkVest, PopulationOutfitKind.PilgrimWrap, PopulationOutfitKind.Cloak },
            PopulationAnchorKind.Quarters, 6, 19),
        new(NpcArchetype.Priest, "Проповедник", "Гости и вера", PopulationServiceKind.Blessing,
            new[] { "Свечи", "Книжицы", "Ладан" },
            new[] { "Записать имя в поминальный список.", "Провести тихий обряд в храме." },
            new[] { PopulationOutfitKind.Robe, PopulationOutfitKind.PilgrimWrap, PopulationOutfitKind.DiplomaticDress },
            PopulationAnchorKind.Shrine, 6, 22),
        new(NpcArchetype.Mercenary, "Наёмник", "Власть и порядок", PopulationServiceKind.Quest,
            new[] { "Бронепластины", "Аптечки", "Боеприпасы" },
            new[] { "Сопроводить караван до шлюза.", "Проверить старый маяк на окраине." },
            new[] { PopulationOutfitKind.Armor, PopulationOutfitKind.UtilitySuit, PopulationOutfitKind.Cloak },
            PopulationAnchorKind.Gate, 8, 4),
        new(NpcArchetype.Smuggler, "Контрабандист", "Криминал и фронтир", PopulationServiceKind.Trade,
            new[] { "Неучтённые детали", "Печати", "Редкие специи" },
            new[] { "Передать посылку без досмотра.", "Найти тихий маршрут мимо поста." },
            new[] { PopulationOutfitKind.Cloak, PopulationOutfitKind.MerchantCoat, PopulationOutfitKind.UtilitySuit },
            PopulationAnchorKind.Corridor, 20, 5),
        new(NpcArchetype.Medic, "Медик", "Медицина", PopulationServiceKind.Healing,
            new[] { "Аптечки", "Витамины", "Обезболивающее" },
            new[] { "Доставить лекарство в жилой квартал.", "Осмотреть пострадавшего в доке." },
            new[] { PopulationOutfitKind.Suit, PopulationOutfitKind.Robe, PopulationOutfitKind.UtilitySuit },
            PopulationAnchorKind.Workstation, 7, 21),
        new(NpcArchetype.Courier, "Курьер", "Транспорт и связь", PopulationServiceKind.Passage,
            new[] { "Письма", "Малые посылки", "Карты маршрутов" },
            new[] { "Доставить пакет на соседнюю станцию.", "Найти адресата по старому позывному." },
            new[] { PopulationOutfitKind.UtilitySuit, PopulationOutfitKind.MerchantCoat, PopulationOutfitKind.Suit },
            PopulationAnchorKind.Gate, 7, 23),
    };

    private static readonly PopulationDistrictTemplate[] DistrictTemplatesValue =
    {
        new(PopulationDistrictKind.Docking, "Доки и причалы", "Стыковочные фермы, погрузчики и запах озона.", 160, false),
        new(PopulationDistrictKind.Market, "Рынок", "Лотки, весы, чайные лавки и новости, которые дешевле товара.", 200, false),
        new(PopulationDistrictKind.Residential, "Жилой квартал", "Тесные коридоры, общие кухни и двери с одинаковыми номерами.", 190, false),
        new(PopulationDistrictKind.Temple, "Храм и тихий угол", "Свечи, скамьи, запах воска и место, где можно помолчать.", 120, false),
        new(PopulationDistrictKind.Embassy, "Посольский квартал", "Двери с печатями, охрана по протоколу и вежливые споры о пошлинах.", 90, true),
        new(PopulationDistrictKind.TradeQuarter, "Торговый квартал", "Конторы, склады и переговорные с честными замками.", 140, false),
        new(PopulationDistrictKind.Industrial, "Промзона", "Ремонтные цеха, трубы, вентиляторы и гул генератора.", 130, false),
        new(PopulationDistrictKind.HarborQuarters, "Квартал диаспоры", "Вывески на нескольких языках, общие трапезы и приём новых соседей.", 110, true),
        new(PopulationDistrictKind.Transit, "Транзит и ворота", "Главный проход, табло рейсов и вечная очередь у шлюзов.", 140, false),
    };

    private static readonly string[] AccessoryPool =
    {
        "Фонарь на поясе",
        "Планшет с царапинами",
        "Кружка с гравировкой",
        "Ключ-карта на шнурке",
        "Старый мануал под мышкой",
        "Шарф с эмблемой общины",
        "Сумка с инструментами",
        "Печать в чехле",
        "Рация с заглушкой",
        "Бирка-жетон",
        "Моток изоленты",
        "Небольшой термос",
    };

    private static readonly string[] TensionTexts =
    {
        "Спор о пошлинах между торговцами и администрацией: обе стороны считают по-своему.",
        "Разница календарей: две общины по-разному отмечают сезонные праздники и сдвигают смены.",
        "Расписание тихих часов в храме и ночные смены в доках мешают друг другу.",
        "Гильдия просит открыть лишний склад, жители опасаются шума и очередей.",
        "Спор о том, на каком языке дублировать объявления у шлюзов.",
        "Вопрос о том, кому платить за ремонт общей вентиляции.",
        "Старые долги между двумя общинами вспомнили после смены курса валют.",
        "Кто-то предложил перенести рынок ближе к жилым кварталам — и все сразу стали архитекторами.",
    };

    private static readonly string[] TensionTopics =
    {
        "tariff-dispute",
        "holiday-calendar",
        "quiet-hours",
        "warehouse-zoning",
        "sign-language",
        "shared-maintenance",
        "old-debts",
        "market-relocation",
    };

    private static readonly string[] TensionCategories =
    {
        SafeEconomic,
        SafeCultural,
        SafeReligious,
        SafeEconomic,
        SafeCultural,
        SafePolitical,
        SafeEconomic,
        SafePolitical,
    };

    private static readonly string[] GreetingTemplates =
    {
        "Мир этому месту, {player}. Смена идёт своим чередом.",
        "{player}, добро пожаловать в {settlement}. Правила простые: не шуметь и не терять бирки.",
        "Слышал, {player}? В {district} снова спорят о расписании, но чай всё ещё горячий.",
    };

    private static readonly string[] TensionTemplates =
    {
        "Говорят, {tension}",
        "В {district} обсуждают одно и то же: {tension}",
    };

    private static readonly string[] NotableDescriptions =
    {
        "Посол общины: говорит медленно, записывает имена и помнит все обещания.",
        "Настоятель храма: принимает исповеди, ведёт поминальный список и мирит соседей.",
        "Редкий визитёр: держится особняком, но знает дороги, которых нет на картах.",
        "Серый посредник: не афиширует груз, зато всегда готов обменяться новостями.",
        "Ветеран: любит порядок, не любит громких речей и учит новичков проверять швы скафандра.",
        "Исследователь: собирает обрывки карт и просит принести странные образцы.",
        "Уличный артист: играет на инструменте из кабеля и собирает вокруг себя слушателей.",
    };

    private static readonly IReadOnlyList<PopulationRaceProfile> RaceProfilesReadOnly =
        Array.AsReadOnly(RaceProfilesValue);

    private static readonly IReadOnlyList<PopulationRoleProfile> RoleProfilesReadOnly =
        Array.AsReadOnly(RoleProfilesValue);

    private static readonly IReadOnlyList<PopulationDistrictTemplate> DistrictTemplatesReadOnly =
        Array.AsReadOnly(DistrictTemplatesValue);

    /// <summary>Профили всех 8 рас.</summary>
    public static IReadOnlyList<PopulationRaceProfile> RaceProfiles => RaceProfilesReadOnly;

    /// <summary>Профили всех 14 ролевых архетипов.</summary>
    public static IReadOnlyList<PopulationRoleProfile> RoleProfiles => RoleProfilesReadOnly;

    /// <summary>Шаблоны кварталов (9 типов).</summary>
    public static IReadOnlyList<PopulationDistrictTemplate> DistrictTemplates => DistrictTemplatesReadOnly;

    /// <summary>Пул аксессуаров внешности.</summary>
    public static IReadOnlyList<string> Accessories => Array.AsReadOnly(AccessoryPool);

    /// <summary>Возвращает профиль расы по архетипу.</summary>
    /// <param name="archetype">Архетип расы.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если архетип неизвестен.</exception>
    public static PopulationRaceProfile Race(RaceArchetype archetype)
    {
        int index = (int)archetype;
        if (index < 0 || index >= RaceProfilesValue.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(archetype), archetype, "Неизвестный архетип расы.");
        }

        return RaceProfilesValue[index];
    }

    /// <summary>Возвращает профиль роли по архетипу NPC.</summary>
    /// <param name="archetype">Архетип NPC.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если архетип неизвестен.</exception>
    public static PopulationRoleProfile Role(NpcArchetype archetype)
    {
        int index = (int)archetype;
        if (index < 0 || index >= RoleProfilesValue.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(archetype), archetype, "Неизвестный архетип NPC.");
        }

        return RoleProfilesValue[index];
    }

    /// <summary>Возвращает шаблон квартала по типу.</summary>
    /// <param name="kind">Тип квартала.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если тип неизвестен.</exception>
    public static PopulationDistrictTemplate DistrictTemplate(PopulationDistrictKind kind)
    {
        int index = (int)kind;
        if (index < 0 || index >= DistrictTemplatesValue.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный тип квартала.");
        }

        return DistrictTemplatesValue[index];
    }

    /// <summary>Русская подпись расы.</summary>
    /// <param name="archetype">Архетип расы.</param>
    public static string RaceLabel(RaceArchetype archetype) => Race(archetype).Label;

    /// <summary>Название культуры по индексу (по модулю).</summary>
    /// <param name="cultureId">Индекс культуры.</param>
    public static string CultureName(int cultureId)
    {
        int index = Mod(cultureId, CultureNames.Length);
        return CultureNames[index];
    }

    /// <summary>Безопасная заметка о культуре по индексу (по модулю).</summary>
    /// <param name="cultureId">Индекс культуры.</param>
    public static string CultureNote(int cultureId) => CultureNotes[Mod(cultureId, CultureNotes.Length)];

    /// <summary>Название религии по индексу (по модулю).</summary>
    /// <param name="religionId">Индекс религии.</param>
    public static string ReligionName(int religionId) => ReligionNames[Mod(religionId, ReligionNames.Length)];

    /// <summary>Безопасная заметка о религии по индексу (по модулю).</summary>
    /// <param name="religionId">Индекс религии.</param>
    public static string ReligionNote(int religionId) => ReligionNotes[Mod(religionId, ReligionNotes.Length)];

    /// <summary>Русское название фракции для UI.</summary>
    /// <param name="faction">Фракция.</param>
    public static string FactionName(FactionId faction) => NpcText.FactionName(faction);

    /// <summary>Русская подпись типа присутствия.</summary>
    /// <param name="presence">Тип присутствия.</param>
    public static string PresenceLabel(PopulationPresence presence) => presence switch
    {
        PopulationPresence.Local => "местные",
        PopulationPresence.Minority => "меньшинство",
        PopulationPresence.Diaspora => "диаспора",
        PopulationPresence.Embassy => "посольство",
        PopulationPresence.Pilgrim => "паломники",
        PopulationPresence.Seasonal => "сезонные мигранты",
        PopulationPresence.Trader => "торговые гости",
        PopulationPresence.Rare => "редкие визитёры",
        PopulationPresence.Hostile => "криминальная группа",
        _ => "жители",
    };

    /// <summary>Русская подпись типа присутствия (строка для безопасной формулировки).</summary>
    /// <param name="presence">Тип присутствия.</param>
    public static string PresenceReason(PopulationPresence presence) => presence switch
    {
        PopulationPresence.Local => "живут здесь постоянно",
        PopulationPresence.Minority => "община на постоянном месте",
        PopulationPresence.Diaspora => "квартал переселенцев и несколько поколений соседей",
        PopulationPresence.Embassy => "официальное представительство и переговорщики",
        PopulationPresence.Pilgrim => "сезонное паломничество к храму",
        PopulationPresence.Seasonal => "сезонные контракты и смены",
        PopulationPresence.Trader => "торговый караван и обмен товарами",
        PopulationPresence.Rare => "редкий визит по особым делам",
        PopulationPresence.Hostile => "политический конфликт или криминальная схема, а не признак расы",
        _ => "жители места",
    };

    /// <summary>Русская подпись типа анклава.</summary>
    /// <param name="kind">Тип анклава.</param>
    public static string EnclaveLabel(PopulationEnclaveKind kind) => kind switch
    {
        PopulationEnclaveKind.DiasporaQuarter => "квартал диаспоры",
        PopulationEnclaveKind.Embassy => "посольство",
        PopulationEnclaveKind.Temple => "храм",
        PopulationEnclaveKind.Market => "рынок общины",
        PopulationEnclaveKind.TradeQuarter => "торговая контора",
        _ => "анклав",
    };

    /// <summary>Русская подпись особой роли.</summary>
    /// <param name="kind">Особая роль.</param>
    public static string NotableTitle(PopulationNotableKind kind) => kind switch
    {
        PopulationNotableKind.Ambassador => "Посол",
        PopulationNotableKind.HighPriest => "Настоятель",
        PopulationNotableKind.RareVisitor => "Редкий визитёр",
        PopulationNotableKind.Smuggler => "Серый посредник",
        PopulationNotableKind.Veteran => "Ветеран",
        PopulationNotableKind.Scholar => "Исследователь",
        PopulationNotableKind.Performer => "Уличный артист",
        _ => string.Empty,
    };

    /// <summary>Описание особой роли.</summary>
    /// <param name="kind">Особая роль.</param>
    public static string NotableDescription(PopulationNotableKind kind)
    {
        int index = (int)kind - 1;
        return index < 0 || index >= NotableDescriptions.Length ? string.Empty : NotableDescriptions[index];
    }

    /// <summary>Русская подпись услуги.</summary>
    /// <param name="service">Услуга.</param>
    public static string ServiceLabel(PopulationServiceKind service) => service switch
    {
        PopulationServiceKind.Trade => "торговля",
        PopulationServiceKind.Board => "еда и напитки",
        PopulationServiceKind.Rumors => "слухи",
        PopulationServiceKind.Healing => "медпомощь",
        PopulationServiceKind.Repair => "ремонт",
        PopulationServiceKind.Passage => "проход/посылки",
        PopulationServiceKind.Blessing => "обряд",
        PopulationServiceKind.Information => "справка",
        PopulationServiceKind.Quest => "поручение",
        _ => "нет",
    };

    /// <summary>Русская подпись отношения к игроку.</summary>
    /// <param name="attitude">Отношение.</param>
    public static string AttitudeLabel(PopulationAttitude attitude) => attitude switch
    {
        PopulationAttitude.Friendly => "дружелюбно",
        PopulationAttitude.Warm => "тепло",
        PopulationAttitude.Neutral => "нейтрально",
        PopulationAttitude.Wary => "настороженно",
        PopulationAttitude.Cold => "прохладно",
        PopulationAttitude.Suspicious => "подозрительно",
        PopulationAttitude.Hostile => "враждебно",
        _ => "нейтрально",
    };

    /// <summary>Русская подпись смены.</summary>
    /// <param name="shift">Смена.</param>
    public static string ShiftLabel(PopulationShift shift) => shift switch
    {
        PopulationShift.Dawn => "рассвет",
        PopulationShift.Day => "день",
        PopulationShift.Evening => "вечер",
        PopulationShift.Night => "ночь",
        _ => "отдых",
    };

    /// <summary>Русская подпись темпа речи.</summary>
    /// <param name="pace">Темп речи.</param>
    public static string PaceLabel(PopulationSpeechPace pace) => pace switch
    {
        PopulationSpeechPace.Slow => "медленно",
        PopulationSpeechPace.Measured => "размеренно",
        PopulationSpeechPace.Normal => "обычно",
        PopulationSpeechPace.Brisk => "бодро",
        _ => "быстро",
    };

    /// <summary>Русская подпись LOD.</summary>
    /// <param name="lod">Уровень детализации.</param>
    public static string LodLabel(PopulationLod lod) => lod switch
    {
        PopulationLod.Active => "активный",
        PopulationLod.Visible => "видимый",
        PopulationLod.Background => "фон",
        _ => "вне зоны",
    };

    /// <summary>Русская подпись якоря.</summary>
    /// <param name="anchor">Тип якоря.</param>
    public static string AnchorLabel(PopulationAnchorKind anchor) => anchor switch
    {
        PopulationAnchorKind.Counter => "стойка",
        PopulationAnchorKind.Stall => "лоток",
        PopulationAnchorKind.Workstation => "рабочее место",
        PopulationAnchorKind.Bench => "скамья",
        PopulationAnchorKind.Shrine => "алтарь",
        PopulationAnchorKind.Gate => "ворота/шлюз",
        PopulationAnchorKind.Corridor => "переход",
        PopulationAnchorKind.Quarters => "жилой отсек",
        PopulationAnchorKind.Dockside => "док",
        _ => "улица",
    };

    /// <summary>Русская подпись типа населённого места.</summary>
    /// <param name="kind">Тип места.</param>
    public static string SiteKindLabel(PopulationSiteKind kind) => kind switch
    {
        PopulationSiteKind.Station => "станция",
        PopulationSiteKind.City => "город",
        PopulationSiteKind.Settlement => "поселение",
        PopulationSiteKind.Capital => "столица",
        PopulationSiteKind.Outpost => "аванпост",
        _ => "караван",
    };

    /// <summary>Подбирает приветствие по индексу и подставляет плейсхолдеры.</summary>
    /// <param name="index">Индекс шаблона (по модулю).</param>
    /// <param name="playerName">Имя игрока; пусто — «пилот».</param>
    /// <param name="siteName">Название места.</param>
    /// <param name="districtName">Название квартала.</param>
    public static string FormatGreeting(int index, string? playerName, string siteName, string districtName)
    {
        string template = GreetingTemplates[Mod(index, GreetingTemplates.Length)];
        string player = string.IsNullOrWhiteSpace(playerName) ? "пилот" : playerName.Trim();
        return template
            .Replace("{player}", player, StringComparison.Ordinal)
            .Replace("{settlement}", siteName, StringComparison.Ordinal)
            .Replace("{district}", districtName, StringComparison.Ordinal);
    }

    /// <summary>Строит безопасную фразу о напряжённости по индексу темы.</summary>
    /// <param name="index">Индекс темы.</param>
    /// <param name="districtName">Название квартала.</param>
    public static string FormatTension(int index, string districtName)
    {
        int topic = Mod(index, TensionTexts.Length);
        string text = TensionTexts[topic];
        string template = TensionTemplates[Mod(index, TensionTemplates.Length)];
        return template
            .Replace("{tension}", LowerFirst(text), StringComparison.Ordinal)
            .Replace("{district}", districtName, StringComparison.Ordinal);
    }

    /// <summary>Возвращает набор доступных рас/архетипов (8).</summary>
    public static IReadOnlyList<RaceArchetype> AllRaces { get; } = Array.AsReadOnly(new[]
    {
        RaceArchetype.Human,
        RaceArchetype.Reptilian,
        RaceArchetype.Insectoid,
        RaceArchetype.EnergyBeing,
        RaceArchetype.Cyborg,
        RaceArchetype.Synthetic,
        RaceArchetype.Amphibious,
        RaceArchetype.Fungoid,
    });

    /// <summary>Возвращает категорию темы напряжённости по индексу.</summary>
    /// <param name="index">Индекс темы.</param>
    public static string TensionCategory(int index) => TensionCategories[Mod(index, TensionCategories.Length)];

    /// <summary>Возвращает ключ темы напряжённости по индексу.</summary>
    /// <param name="index">Индекс темы.</param>
    public static string TensionTopic(int index) => TensionTopics[Mod(index, TensionTopics.Length)];

    private static int Mod(int value, int count)
    {
        int result = value % count;
        return result < 0 ? result + count : result;
    }

    private static string LowerFirst(string text)
        => string.IsNullOrEmpty(text) ? text : char.ToLowerInvariant(text[0]) + text[1..];
}
