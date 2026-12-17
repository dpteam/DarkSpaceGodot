using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Factions;
using DarkSpace.Core.MarkovReasoning;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Seamless;

namespace DarkSpace.Core.Population;

/// <summary>
/// Процедурный PS1-описатель внешности NPC: данные для 3D-модели/портрета/UI.
/// </summary>
/// <remarks>
/// Цвета заданы как <c>0xRRGGBB</c> и не зависят от Godot. Все поля детерминированы
/// от сида участника и профиля расы; описание не содержит внешних ассетов.
/// </remarks>
public sealed class PopulationAppearance
{
    internal PopulationAppearance(
        RaceArchetype race,
        PopulationBodyBuild build,
        int heightCm,
        int headShape,
        int eyes,
        uint skinRgb,
        uint eyeRgb,
        uint hairRgb,
        uint outfitRgb,
        uint accentRgb,
        PopulationSurfaceKind surface,
        PopulationEarKind ears,
        PopulationHeadOrnament headOrnament,
        PopulationMaskKind mask,
        PopulationOutfitKind outfit,
        IReadOnlyList<string> accessories)
    {
        Race = race;
        Build = build;
        HeightCm = heightCm;
        HeadShape = headShape;
        Eyes = eyes;
        SkinRgb = skinRgb;
        EyeRgb = eyeRgb;
        HairRgb = hairRgb;
        OutfitRgb = outfitRgb;
        AccentRgb = accentRgb;
        Surface = surface;
        Ears = ears;
        HeadOrnament = headOrnament;
        Mask = mask;
        Outfit = outfit;
        Accessories = accessories;
    }

    /// <summary>Архетип расы.</summary>
    public RaceArchetype Race { get; }

    /// <summary>Телосложение.</summary>
    public PopulationBodyBuild Build { get; }

    /// <summary>Рост, см (135…230).</summary>
    public int HeightCm { get; }

    /// <summary>Форма головы: 0 — круглая, 1 — квадратная, 2 — вытянутая.</summary>
    public int HeadShape { get; }

    /// <summary>Глаза: 0 — два, 1 — визор, 2 — три, 3 — прищур.</summary>
    public int Eyes { get; }

    /// <summary>Цвет кожи/корпуса (0xRRGGBB).</summary>
    public uint SkinRgb { get; }

    /// <summary>Цвет глаз/визора (0xRRGGBB).</summary>
    public uint EyeRgb { get; }

    /// <summary>Цвет волос/гребня/пластин (0xRRGGBB).</summary>
    public uint HairRgb { get; }

    /// <summary>Цвет одежды/формы (0xRRGGBB).</summary>
    public uint OutfitRgb { get; }

    /// <summary>Акцентный цвет (0xRRGGBB) для UI/маркеров.</summary>
    public uint AccentRgb { get; }

    /// <summary>Тип поверхности тела.</summary>
    public PopulationSurfaceKind Surface { get; }

    /// <summary>Форма ушей/боковых органов.</summary>
    public PopulationEarKind Ears { get; }

    /// <summary>Украшение/орган на голове.</summary>
    public PopulationHeadOrnament HeadOrnament { get; }

    /// <summary>Маска/защита лица.</summary>
    public PopulationMaskKind Mask { get; }

    /// <summary>Тип одежды/формы.</summary>
    public PopulationOutfitKind Outfit { get; }

    /// <summary>Аксессуары (2–3 описания).</summary>
    public IReadOnlyList<string> Accessories { get; }

    /// <summary>Есть ли рога/гребень-рога.</summary>
    public bool HasHorns => HeadOrnament == PopulationHeadOrnament.Horns;

    /// <summary>Есть ли чешуя.</summary>
    public bool HasScales => Surface == PopulationSurfaceKind.Scaly;

    /// <summary>Есть ли перья.</summary>
    public bool HasFeathers => Surface == PopulationSurfaceKind.Feathers;

    /// <summary>Носит ли униформу.</summary>
    public bool HasUniform => Outfit is PopulationOutfitKind.Uniform or PopulationOutfitKind.Armor or PopulationOutfitKind.Hardsuit;

    /// <summary>Ритуальное/храмовое одеяние.</summary>
    public bool IsRitual => Outfit is PopulationOutfitKind.Robe or PopulationOutfitKind.PilgrimWrap or PopulationOutfitKind.DiplomaticDress;
}

/// <summary>Запись распорядка дня NPC: интервал, занятие и якорь в квартале.</summary>
public sealed class PopulationScheduleEntry
{
    internal PopulationScheduleEntry(
        int hourStart,
        int hourEnd,
        string activity,
        int districtId,
        string districtKey,
        string anchorKey,
        PopulationAnchorKind anchorKind,
        string placeName)
    {
        HourStart = hourStart;
        HourEnd = hourEnd;
        Activity = activity;
        DistrictId = districtId;
        DistrictKey = districtKey;
        AnchorKey = anchorKey;
        AnchorKind = anchorKind;
        PlaceName = placeName;
    }

    /// <summary>Час начала (0…23).</summary>
    public int HourStart { get; }

    /// <summary>Час окончания (0…23; может быть меньше начала для ночной смены).</summary>
    public int HourEnd { get; }

    /// <summary>Занятие (работа/обед/отдых/молитва/торговля).</summary>
    public string Activity { get; }

    /// <summary>Идентификатор квартала.</summary>
    public int DistrictId { get; }

    /// <summary>Ключ квартала.</summary>
    public string DistrictKey { get; }

    /// <summary>Стабильный ключ якоря в мире/хабе.</summary>
    public string AnchorKey { get; }

    /// <summary>Тип якоря.</summary>
    public PopulationAnchorKind AnchorKind { get; }

    /// <summary>Человекочитаемое место («стойка у рынка», «жилой отсек»).</summary>
    public string PlaceName { get; }
}

/// <summary>Голосовой профиль NPC для TTS/процедурных блипов (без синтеза).</summary>
public sealed class PopulationVoiceProfile
{
    internal PopulationVoiceProfile(
        ulong ttsSeed,
        PopulationVoiceCharacter character,
        float pitchHz,
        float speed,
        float growl,
        float whisper,
        float breath,
        PopulationSpeechPace pace,
        int pacePercent,
        string description)
    {
        TtsSeed = ttsSeed;
        Character = character;
        PitchHz = pitchHz;
        Speed = speed;
        Growl = growl;
        Whisper = whisper;
        Breath = breath;
        Pace = pace;
        PacePercent = pacePercent;
        Description = description;
    }

    /// <summary>Сид TTS для детерминированной озвучки/блипов.</summary>
    public ulong TtsSeed { get; }

    /// <summary>Характер голоса.</summary>
    public PopulationVoiceCharacter Character { get; }

    /// <summary>Базовая частота 70…320 Гц.</summary>
    public float PitchHz { get; }

    /// <summary>Скорость речи 0.72…1.4.</summary>
    public float Speed { get; }

    /// <summary>Рычание 0…1.</summary>
    public float Growl { get; }

    /// <summary>Шёпот 0…1.</summary>
    public float Whisper { get; }

    /// <summary>Дыхание/шум 0…1.</summary>
    public float Breath { get; }

    /// <summary>Темп речи для UI.</summary>
    public PopulationSpeechPace Pace { get; }

    /// <summary>Темп в процентах (70…140).</summary>
    public int PacePercent { get; }

    /// <summary>Короткое описание тембра/манеры речи.</summary>
    public string Description { get; }
}

/// <summary>Отношение участника к другой расе (без «врождённой» неприязни).</summary>
public sealed class PopulationRaceOpinion
{
    internal PopulationRaceOpinion(RaceArchetype race, string raceName, int score, PopulationAttitude attitude, string reason)
    {
        Race = race;
        RaceName = raceName;
        Score = score;
        Attitude = attitude;
        Reason = reason;
    }

    /// <summary>Раса-цель.</summary>
    public RaceArchetype Race { get; }

    /// <summary>Название расы-цели.</summary>
    public string RaceName { get; }

    /// <summary>Счёт отношения −1000…+1000.</summary>
    public int Score { get; }

    /// <summary>Сводное отношение.</summary>
    public PopulationAttitude Attitude { get; }

    /// <summary>Безопасная причина (торговля, культура, религия, политика).</summary>
    public string Reason { get; }
}

/// <summary>Сгенерированный участник населения: идентичность, внешность, язык/голос, роли, расписание, отношение и реплики.</summary>
public sealed class NpcPopulationMember
{
    internal NpcPopulationMember(
        PopulationPlan plan,
        int slot,
        ulong memberId,
        ulong seed,
        NpcProfile profile,
        string name,
        string nativeName,
        string callsign,
        PopulationDistrict district,
        PopulationRaceShare race,
        string roleTitle,
        string profession,
        PopulationNotableKind notableKind,
        PopulationAppearance appearance,
        PopulationVoiceProfile voice,
        string languageTag,
        string languageName,
        ulong languageSeed,
        int languageId,
        bool speaksCommon,
        bool translatorRequired,
        PopulationSpeechPace speechPace,
        string speechGrammarNote,
        MarkovCorpusStyle markovStyle,
        MarkovTone markovTone,
        ulong markovCorpusKey,
        IReadOnlyList<MarkovThoughtKind> preferredThoughts,
        PopulationAttitude playerAttitude,
        int playerStanding,
        IReadOnlyList<PopulationRaceOpinion> raceOpinions,
        PopulationShift shift,
        int shiftStartHour,
        int shiftEndHour,
        string anchorKey,
        PopulationAnchorKind anchorKind,
        string homeAnchorKey,
        string workAnchorKey,
        IReadOnlyList<PopulationScheduleEntry> schedule,
        string greeting,
        string farewell,
        IReadOnlyList<string> lines,
        IReadOnlyList<ConversationTopic> topics,
        IReadOnlyList<string> rumors,
        IReadOnlyList<string> tradeGoods,
        IReadOnlyList<string> questHooks,
        IReadOnlyList<PopulationServiceKind> services,
        string serviceNote)
    {
        Plan = plan;
        Slot = slot;
        MemberId = memberId;
        Seed = seed;
        Profile = profile;
        Name = name;
        NativeName = nativeName;
        Callsign = callsign;
        DistrictId = district.Id;
        DistrictKey = district.Key;
        DistrictName = district.Name;
        DistrictKind = district.Kind;
        Floor = district.Floor;
        RaceArchetype = race.Archetype;
        RaceIndex = race.RaceIndex;
        RaceName = race.RaceName;
        RaceLabel = race.Label;
        Presence = race.Presence;
        CultureId = plan.Request.CultureId;
        CultureName = PopulationCatalog.CultureName(plan.Request.CultureId);
        FactionId = profile.Faction;
        FactionName = PopulationCatalog.FactionName(profile.Faction);
        ReligionId = plan.Request.ReligionId;
        ReligionName = PopulationCatalog.ReligionName(plan.Request.ReligionId);
        Ideology = profile.Ideology;
        Archetype = profile.Archetype;
        RoleTitle = roleTitle;
        Profession = profession;
        RoleCategory = PopulationCatalog.Role(profile.Archetype).Category;
        NotableKind = notableKind;
        Appearance = appearance;
        Voice = voice;
        LanguageId = languageId;
        LanguageTag = languageTag;
        LanguageName = languageName;
        LanguageSeed = languageSeed;
        SpeaksCommon = speaksCommon;
        TranslatorRequired = translatorRequired;
        SpeechPace = speechPace;
        SpeechGrammarNote = speechGrammarNote;
        MarkovStyle = markovStyle;
        MarkovTone = markovTone;
        MarkovCorpusKey = markovCorpusKey;
        PreferredThoughts = preferredThoughts;
        PlayerAttitude = playerAttitude;
        PlayerStanding = playerStanding;
        RaceOpinions = raceOpinions;
        Shift = shift;
        ShiftStartHour = shiftStartHour;
        ShiftEndHour = shiftEndHour;
        AnchorKey = anchorKey;
        AnchorKind = anchorKind;
        WorldAnchor = WorldAnchorId.FromStableKey(anchorKey);
        HomeAnchorKey = homeAnchorKey;
        WorkAnchorKey = workAnchorKey;
        Schedule = schedule;
        Greeting = greeting;
        Farewell = farewell;
        Lines = lines;
        Topics = topics;
        Rumors = rumors;
        TradeGoods = tradeGoods;
        QuestHooks = questHooks;
        Services = services;
        ServiceNote = serviceNote;
    }

    /// <summary>План места, которому принадлежит участник.</summary>
    public PopulationPlan Plan { get; }

    /// <summary>Номер слота в месте (0…SlotCount−1).</summary>
    public int Slot { get; }

    /// <summary>Стабильный детерминированный id участника.</summary>
    public ulong MemberId { get; }

    /// <summary>Сид участника.</summary>
    public ulong Seed { get; }

    /// <summary>Базовый профиль NPC (характер, идеология, мнения, биография).</summary>
    public NpcProfile Profile { get; }

    /// <summary>Отображаемое имя (из языкового/расового генератора).</summary>
    public string Name { get; }

    /// <summary>Родное (alien) имя из лексикона расы; для людей совпадает с обычным.</summary>
    public string NativeName { get; }

    /// <summary>Позывной/прозвище.</summary>
    public string Callsign { get; }

    /// <summary>Идентификатор квартала.</summary>
    public int DistrictId { get; }

    /// <summary>Ключ квартала.</summary>
    public string DistrictKey { get; }

    /// <summary>Название квартала.</summary>
    public string DistrictName { get; }

    /// <summary>Тип квартала.</summary>
    public PopulationDistrictKind DistrictKind { get; }

    /// <summary>Этаж/палуба квартала.</summary>
    public int Floor { get; }

    /// <summary>Архетип расы.</summary>
    public RaceArchetype RaceArchetype { get; }

    /// <summary>Индекс расы (совместим с сидом языка/расы).</summary>
    public int RaceIndex { get; }

    /// <summary>Название расы.</summary>
    public string RaceName { get; }

    /// <summary>Русская подпись расы.</summary>
    public string RaceLabel { get; }

    /// <summary>Тип присутствия расы в месте.</summary>
    public PopulationPresence Presence { get; }

    /// <summary>Индекс культуры места.</summary>
    public int CultureId { get; }

    /// <summary>Название культуры.</summary>
    public string CultureName { get; }

    /// <summary>Фракция NPC.</summary>
    public FactionId FactionId { get; }

    /// <summary>Название фракции.</summary>
    public string FactionName { get; }

    /// <summary>Индекс религии места.</summary>
    public int ReligionId { get; }

    /// <summary>Название религии.</summary>
    public string ReligionName { get; }

    /// <summary>Идеология NPC.</summary>
    public NpcIdeology Ideology { get; }

    /// <summary>Архетип NPC.</summary>
    public NpcArchetype Archetype { get; }

    /// <summary>Заголовок роли (с учётом особой роли).</summary>
    public string RoleTitle { get; }

    /// <summary>Профессия для карточки.</summary>
    public string Profession { get; }

    /// <summary>Категория роли.</summary>
    public string RoleCategory { get; }

    /// <summary>Особая роль (или <see cref="PopulationNotableKind.None"/>).</summary>
    public PopulationNotableKind NotableKind { get; }

    /// <summary>Является ли NPC особым/редким.</summary>
    public bool IsNotable => NotableKind != PopulationNotableKind.None;

    /// <summary>Редкий визитёр или редкая группа.</summary>
    public bool IsRare => Presence == PopulationPresence.Rare || NotableKind == PopulationNotableKind.RareVisitor;

    /// <summary>Политически/криминально враждебная роль (не по признаку расы).</summary>
    public bool IsHostile => Presence == PopulationPresence.Hostile || Archetype is NpcArchetype.Pirate or NpcArchetype.Smuggler;

    /// <summary>Процедурная внешность (PS1-описатель).</summary>
    public PopulationAppearance Appearance { get; }

    /// <summary>Голосовой профиль для TTS/блипов.</summary>
    public PopulationVoiceProfile Voice { get; }

    /// <summary>Индекс языка.</summary>
    public int LanguageId { get; }

    /// <summary>Тег языка для Markov/UI.</summary>
    public string LanguageTag { get; }

    /// <summary>Название наречия.</summary>
    public string LanguageName { get; }

    /// <summary>Сид языка для языкового модуля (совместим с расчётом сида расы).</summary>
    public ulong LanguageSeed { get; }

    /// <summary>Говорит ли NPC на общем языке.</summary>
    public bool SpeaksCommon { get; }

    /// <summary>Нужен ли переводчик для общения.</summary>
    public bool TranslatorRequired { get; }

    /// <summary>Темп речи.</summary>
    public PopulationSpeechPace SpeechPace { get; }

    /// <summary>Заметка о грамматике/манере речи.</summary>
    public string SpeechGrammarNote { get; }

    /// <summary>Стиль корпуса Маркова.</summary>
    public MarkovCorpusStyle MarkovStyle { get; }

    /// <summary>Базовый тон реплик.</summary>
    public MarkovTone MarkovTone { get; }

    /// <summary>Ключ корпуса Маркова (для <c>MarkovCorpusLibrary</c>).</summary>
    public ulong MarkovCorpusKey { get; }

    /// <summary>Предпочитаемые типы мыслей Маркова.</summary>
    public IReadOnlyList<MarkovThoughtKind> PreferredThoughts { get; }

    /// <summary>Отношение NPC к игроку (базовое).</summary>
    public PopulationAttitude PlayerAttitude { get; }

    /// <summary>Базовое отношение к игроку −1000…+1000.</summary>
    public int PlayerStanding { get; }

    /// <summary>Отношение к расам, представленным в месте.</summary>
    public IReadOnlyList<PopulationRaceOpinion> RaceOpinions { get; }

    /// <summary>Взгляды на фракции из профиля.</summary>
    public IReadOnlyList<NpcPoliticalView> FactionOpinions => Profile.Opinions;

    /// <summary>Убеждения NPC.</summary>
    public IReadOnlyList<string> Beliefs => Profile.Beliefs;

    /// <summary>Рабочая смена.</summary>
    public PopulationShift Shift { get; }

    /// <summary>Начало смены (час 0…23).</summary>
    public int ShiftStartHour { get; }

    /// <summary>Конец смены (час 0…23).</summary>
    public int ShiftEndHour { get; }

    /// <summary>Основной якорь текущего/рабочего места.</summary>
    public string AnchorKey { get; }

    /// <summary>Тип основного якоря.</summary>
    public PopulationAnchorKind AnchorKind { get; }

    /// <summary>Якорь в иерархии бесшовного мира.</summary>
    public WorldAnchorId WorldAnchor { get; }

    /// <summary>Домашний якорь (жилой квартал).</summary>
    public string HomeAnchorKey { get; }

    /// <summary>Рабочий якорь.</summary>
    public string WorkAnchorKey { get; }

    /// <summary>Распорядок дня (2–4 записи).</summary>
    public IReadOnlyList<PopulationScheduleEntry> Schedule { get; }

    /// <summary>Приветствие.</summary>
    public string Greeting { get; }

    /// <summary>Прощание.</summary>
    public string Farewell { get; }

    /// <summary>Тематические реплики (2–4).</summary>
    public IReadOnlyList<string> Lines { get; }

    /// <summary>Темы разговоров.</summary>
    public IReadOnlyList<ConversationTopic> Topics { get; }

    /// <summary>Слухи (1–2).</summary>
    public IReadOnlyList<string> Rumors { get; }

    /// <summary>Товары/предложения (может быть пустым).</summary>
    public IReadOnlyList<string> TradeGoods { get; }

    /// <summary>Заготовки поручений (может быть пустым).</summary>
    public IReadOnlyList<string> QuestHooks { get; }

    /// <summary>Доступные услуги.</summary>
    public IReadOnlyList<PopulationServiceKind> Services { get; }

    /// <summary>Краткая заметка об услугах/условиях.</summary>
    public string ServiceNote { get; }

    /// <summary>Короткая строка для списка/строки состояния.</summary>
    public string ShortLine => RaceLabel + " · " + Name + " · " + RoleTitle + " · " + DistrictName;
}

/// <summary>Контекст игрока для расчёта реакции NPC (репутация, розыск, оружие, вера).</summary>
public sealed class PopulationPlayerContext
{
    /// <summary>Имя игрока для реплик; пусто — «пилот».</summary>
    public string PlayerName { get; init; } = string.Empty;

    /// <summary>Отношение/репутация игрока у фракции места −1000…+1000.</summary>
    public int Standing { get; init; }

    /// <summary>Уровень розыска 0…6.</summary>
    public int WantedLevel { get; init; }

    /// <summary>Отношение расы игрока к расе NPC −1000…+1000.</summary>
    public int RaceRelation { get; init; }

    /// <summary>Достал ли игрок оружие.</summary>
    public bool WeaponDrawn { get; init; }

    /// <summary>Совпадает ли вера/приход игрока с местным.</summary>
    public bool SameFaith { get; init; }

    /// <summary>Есть ли у игрока переводчик.</summary>
    public bool TranslatorAvailable { get; init; }
}

/// <summary>Результат реакции NPC на контекст игрока (данные для диалога/торговли).</summary>
public sealed class PopulationReaction
{
    internal PopulationReaction(
        PopulationAttitude attitude,
        int score,
        int priceMultiplierPermille,
        bool refusesService,
        bool translatorRequired,
        string reactionLine,
        IReadOnlyList<string> reasons)
    {
        Attitude = attitude;
        Score = score;
        PriceMultiplierPermille = priceMultiplierPermille;
        RefusesService = refusesService;
        TranslatorRequired = translatorRequired;
        ReactionLine = reactionLine;
        Reasons = reasons;
    }

    /// <summary>Итоговое отношение.</summary>
    public PopulationAttitude Attitude { get; }

    /// <summary>Итоговый счёт −1000…+1000.</summary>
    public int Score { get; }

    /// <summary>Множитель цен в промилле (1000 — нейтрально; 800 — скидка 20 %, 1250 — наценка 25 %).</summary>
    public int PriceMultiplierPermille { get; }

    /// <summary>Отказывает ли NPC в услуге (например, при высоком уровне розыска).</summary>
    public bool RefusesService { get; }

    /// <summary>Нужен ли переводчик (инопланетный язык без общего/переводчика).</summary>
    public bool TranslatorRequired { get; }

    /// <summary>Готовая реплика реакции.</summary>
    public string ReactionLine { get; }

    /// <summary>Безопасные причины/пояснения для UI/журнала.</summary>
    public IReadOnlyList<string> Reasons { get; }
}
