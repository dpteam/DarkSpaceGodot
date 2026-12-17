using System;
using System.Collections.Generic;
using DarkSpace.Core.Audio;
using DarkSpace.Core.Npc;

namespace DarkSpace.Core.Interaction;

/// <summary>Изменения состояния и данные, которые несёт ответ NPC.</summary>
/// <remarks>
/// Все поля — данные Phase 0: они не меняют мир напрямую. Клампы выполняет
/// <see cref="Normalize"/>, накопление — <see cref="Merge"/> и состояние NPC.
/// </remarks>
public sealed class NpcInteractionEffect
{
    /// <summary>Сдвиг доверия −1000…+1000.</summary>
    public int TrustDelta { get; set; }

    /// <summary>Сдвиг страха −1000…+1000.</summary>
    public int FearDelta { get; set; }

    /// <summary>Сдвиг уважения/репутации −1000…+1000.</summary>
    public int RespectDelta { get; set; }

    /// <summary>Сдвиг тревоги/готовности охраны −1000…+1000.</summary>
    public int AlertDelta { get; set; }

    /// <summary>Сдвиг уровня розыска −6…+6.</summary>
    public int WantedDelta { get; set; }

    /// <summary>Скидка на торговлю 0…500 permille (0 — без скидки).</summary>
    public int TradeDiscountPermille { get; set; }

    /// <summary>Модификатор награды за миссию 500…1800 permille (1000 — норма).</summary>
    public int MissionRewardPermille { get; set; } = 1000;

    /// <summary>Предлагается ли миссия или контракт.</summary>
    public bool OffersMission { get; set; }

    /// <summary>Текст зацепки/миссии (пусто — нет).</summary>
    public string MissionHint { get; set; } = string.Empty;

    /// <summary>Подсказка по навигации или помощи.</summary>
    public string Hint { get; set; } = string.Empty;

    /// <summary>Слух, которым поделился NPC.</summary>
    public string Rumor { get; set; } = string.Empty;

    /// <summary>Новость, которой поделился NPC.</summary>
    public string News { get; set; } = string.Empty;

    /// <summary>Вызывает ли NPC охрану.</summary>
    public bool CallsGuards { get; set; }

    /// <summary>Завершает ли NPC разговор.</summary>
    public bool EndsConversation { get; set; }

    /// <summary>Распространяется ли слух по толпе.</summary>
    public bool SpreadsRumor { get; set; }

    /// <summary>Есть ли хоть один ненулевой эффект или текст.</summary>
    public bool IsEmpty =>
        TrustDelta == 0
        && FearDelta == 0
        && RespectDelta == 0
        && AlertDelta == 0
        && WantedDelta == 0
        && TradeDiscountPermille == 0
        && !OffersMission
        && !CallsGuards
        && !EndsConversation
        && !SpreadsRumor
        && Hint.Length == 0
        && Rumor.Length == 0
        && News.Length == 0;

    /// <summary>Создаёт пустой эффект.</summary>
    public static NpcInteractionEffect Empty => new();

    /// <summary>Копия эффекта.</summary>
    public NpcInteractionEffect Clone() => new()
    {
        TrustDelta = TrustDelta,
        FearDelta = FearDelta,
        RespectDelta = RespectDelta,
        AlertDelta = AlertDelta,
        WantedDelta = WantedDelta,
        TradeDiscountPermille = TradeDiscountPermille,
        MissionRewardPermille = MissionRewardPermille,
        OffersMission = OffersMission,
        MissionHint = MissionHint,
        Hint = Hint,
        Rumor = Rumor,
        News = News,
        CallsGuards = CallsGuards,
        EndsConversation = EndsConversation,
        SpreadsRumor = SpreadsRumor,
    };

    /// <summary>Добавляет дельты и флаги другого эффекта (скидки/награды — максимум).</summary>
    /// <param name="other">Другой эффект.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="other"/> равен <see langword="null"/>.</exception>
    public void Merge(NpcInteractionEffect other)
    {
        ArgumentNullException.ThrowIfNull(other);
        TrustDelta += other.TrustDelta;
        FearDelta += other.FearDelta;
        RespectDelta += other.RespectDelta;
        AlertDelta += other.AlertDelta;
        WantedDelta += other.WantedDelta;
        TradeDiscountPermille = Math.Max(TradeDiscountPermille, other.TradeDiscountPermille);
        if (other.OffersMission)
        {
            OffersMission = true;
            MissionRewardPermille = other.MissionRewardPermille;
            if (other.MissionHint.Length > 0)
            {
                MissionHint = other.MissionHint;
            }
        }

        if (other.Hint.Length > 0)
        {
            Hint = other.Hint;
        }

        if (other.Rumor.Length > 0)
        {
            Rumor = other.Rumor;
        }

        if (other.News.Length > 0)
        {
            News = other.News;
        }

        CallsGuards |= other.CallsGuards;
        EndsConversation |= other.EndsConversation;
        SpreadsRumor |= other.SpreadsRumor;
        Normalize();
    }

    /// <summary>Клампит дельты и текстовые поля.</summary>
    public void Normalize()
    {
        TrustDelta = InteractionJson.Clamp(TrustDelta, -1000, 1000);
        FearDelta = InteractionJson.Clamp(FearDelta, -1000, 1000);
        RespectDelta = InteractionJson.Clamp(RespectDelta, -1000, 1000);
        AlertDelta = InteractionJson.Clamp(AlertDelta, -1000, 1000);
        WantedDelta = InteractionJson.Clamp(WantedDelta, -6, 6);
        TradeDiscountPermille = InteractionJson.Clamp(TradeDiscountPermille, 0, 500);
        MissionRewardPermille = InteractionJson.Clamp(MissionRewardPermille, 500, 1800);
        MissionHint = InteractionJson.NormalizeText(MissionHint, InteractionJson.MaxTextLength);
        Hint = InteractionJson.NormalizeText(Hint, InteractionJson.MaxTextLength);
        Rumor = InteractionJson.NormalizeText(Rumor, InteractionJson.MaxTextLength);
        News = InteractionJson.NormalizeText(News, InteractionJson.MaxTextLength);
    }
}

/// <summary>Реакция толпы и свидетелей на взаимодействие (данные, без мира).</summary>
public sealed class NpcCrowdReaction
{
    /// <summary>Число свидетелей рядом.</summary>
    public int Witnesses { get; set; }

    /// <summary>Размер толпы.</summary>
    public int CrowdSize { get; set; }

    /// <summary>Сдвиг тревоги окружения 0…1000.</summary>
    public int AlertDelta { get; set; }

    /// <summary>Сдвиг розыска от свидетелей −6…+6.</summary>
    public int WantedDelta { get; set; }

    /// <summary>Начинается ли паника.</summary>
    public bool Panic { get; set; }

    /// <summary>Зовут ли охрану.</summary>
    public bool GuardsCalled { get; set; }

    /// <summary>Расходится ли слух.</summary>
    public bool SpreadsRumor { get; set; }

    /// <summary>Сводная реакция толпы.</summary>
    public NpcReactionKind Reaction { get; set; } = NpcReactionKind.Greeting;

    /// <summary>Короткое пояснение для журнала/UI.</summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>Копия реакции толпы.</summary>
    public NpcCrowdReaction Clone() => new()
    {
        Witnesses = Witnesses,
        CrowdSize = CrowdSize,
        AlertDelta = AlertDelta,
        WantedDelta = WantedDelta,
        Panic = Panic,
        GuardsCalled = GuardsCalled,
        SpreadsRumor = SpreadsRumor,
        Reaction = Reaction,
        Summary = Summary,
    };

    /// <summary>Клампит числовые поля и обрезает пояснение.</summary>
    public void Normalize()
    {
        Witnesses = InteractionJson.Clamp(Witnesses, 0, 512);
        CrowdSize = InteractionJson.Clamp(CrowdSize, 0, 4096);
        AlertDelta = InteractionJson.Clamp(AlertDelta, 0, 1000);
        WantedDelta = InteractionJson.Clamp(WantedDelta, -6, 6);
        if (!Enum.IsDefined(Reaction))
        {
            Reaction = NpcReactionKind.Greeting;
        }

        Summary = InteractionJson.NormalizeText(Summary, InteractionJson.MaxTextLength);
    }
}

/// <summary>Одна реплика ответа NPC.</summary>
public sealed class NpcInteractionLine
{
    /// <summary>Текст с подставленными плейсхолдерами.</summary>
    public string Text { get; }

    /// <summary>Тон реплики для UI/озвучки.</summary>
    public NpcDialogueTone Tone { get; }

    /// <summary>Слот реплики (0 — основной ответ, 1 — последствие, 2 — подсказка/слух).</summary>
    public int Slot { get; }

    internal NpcInteractionLine(string text, NpcDialogueTone tone, int slot)
    {
        Text = InteractionJson.NormalizeText(text, InteractionJson.MaxTextLength);
        Tone = tone;
        Slot = InteractionJson.Clamp(slot, 0, 8);
    }
}

/// <summary>Связи ответа с языком, переводчиком и будущей озвучкой.</summary>
public sealed class NpcInteractionLinks
{
    /// <summary>Тег языка реплики (<c>ru</c>, <c>en</c>, <c>x-race-N</c>).</summary>
    public string LanguageTag { get; }

    /// <summary>Нужен ли переводчик, чтобы понять ответ.</summary>
    public bool TranslatorRequired { get; }

    /// <summary>Разборчивость/качество перевода 0…1000.</summary>
    public int TranslationPermille { get; }

    /// <summary>Сид процедурного голоса для TTS.</summary>
    public ulong TtsVoiceSeed { get; }

    /// <summary>Рекомендуемый стиль озвучки ответа.</summary>
    public VoiceStyle SuggestedVoiceStyle { get; }

    /// <summary>Индекс расы NPC (0 — без инопланетного языка).</summary>
    public int AlienRaceIndex { get; }

    internal NpcInteractionLinks(
        string languageTag,
        bool translatorRequired,
        int translationPermille,
        ulong ttsVoiceSeed,
        VoiceStyle suggestedVoiceStyle,
        int alienRaceIndex)
    {
        LanguageTag = InteractionJson.NormalizeText(languageTag, 32);
        TranslatorRequired = translatorRequired;
        TranslationPermille = InteractionJson.Clamp(translationPermille, 0, 1000);
        TtsVoiceSeed = ttsVoiceSeed;
        SuggestedVoiceStyle = Enum.IsDefined(suggestedVoiceStyle) ? suggestedVoiceStyle : VoiceStyle.Calm;
        AlienRaceIndex = InteractionJson.Clamp(alienRaceIndex, 0, 4096);
    }
}

/// <summary>Полный детерминированный результат взаимодействия с NPC.</summary>
/// <remarks>
/// Результат — чистые данные: реплики, эмоция, эффекты, толпа и ссылки на язык/TTS.
/// Применение эффектов к миру/сейву — задача следующих фаз; состояние NPC можно обновить
/// через <see cref="NpcInteractionState.Apply"/>.
/// </remarks>
public sealed class NpcInteractionResult
{
    /// <summary>Распознанное намерение.</summary>
    public NpcChatIntent Intent { get; }

    /// <summary>Источник взаимодействия.</summary>
    public NpcInteractionSource Source { get; }

    /// <summary>Тип реакции NPC.</summary>
    public NpcReactionKind ResponseKind { get; }

    /// <summary>Эмоция NPC.</summary>
    public NpcMood Emotion { get; }

    /// <summary>Тон реплик.</summary>
    public NpcDialogueTone Tone { get; }

    /// <summary>Реплики ответа (1–3).</summary>
    public IReadOnlyList<NpcInteractionLine> Lines { get; }

    /// <summary>Эффекты ответа.</summary>
    public NpcInteractionEffect Effect { get; }

    /// <summary>Реакция толпы и свидетелей.</summary>
    public NpcCrowdReaction Crowd { get; }

    /// <summary>Ссылки на язык, переводчик и TTS.</summary>
    public NpcInteractionLinks Links { get; }

    /// <summary>Разборчивость/понимание 0…1000.</summary>
    public int UnderstandingPermille { get; }

    /// <summary>Понял ли NPC игрока.</summary>
    public bool IsUnderstood { get; }

    /// <summary>Принят ли ответ (нет — враждебность/насмешка/обрыв).</summary>
    public bool Accepted { get; }

    /// <summary>Детерминированный хеш решения.</summary>
    public ulong DecisionHash { get; }

    /// <summary>Ответный жест NPC (для жестов; иначе <see langword="null"/>).</summary>
    public NpcGestureKind? ResponseGesture { get; }

    /// <summary>Короткое машинное описание результата для журнала.</summary>
    public string Summary { get; }

    internal NpcInteractionResult(
        NpcChatIntent intent,
        NpcInteractionSource source,
        NpcReactionKind responseKind,
        NpcMood emotion,
        NpcDialogueTone tone,
        IReadOnlyList<NpcInteractionLine> lines,
        NpcInteractionEffect effect,
        NpcCrowdReaction crowd,
        NpcInteractionLinks links,
        int understandingPermille,
        bool isUnderstood,
        bool accepted,
        ulong decisionHash,
        NpcGestureKind? responseGesture,
        string summary)
    {
        Intent = intent;
        Source = source;
        ResponseKind = responseKind;
        Emotion = emotion;
        Tone = tone;
        Lines = lines;
        Effect = effect;
        Crowd = crowd;
        Links = links;
        UnderstandingPermille = InteractionJson.Clamp(understandingPermille, 0, 1000);
        IsUnderstood = isUnderstood;
        Accepted = accepted;
        DecisionHash = decisionHash;
        ResponseGesture = responseGesture;
        Summary = InteractionJson.NormalizeText(summary, InteractionJson.MaxTextLength);
    }
}

/// <summary>Контекст голосового восприятия игрока NPC.</summary>
public sealed class NpcHearingContext
{
    /// <summary>Дистанция до говорящего, м.</summary>
    public double DistanceMeters { get; init; } = 2.0;

    /// <summary>Окклюзия/заслон 0…1.</summary>
    public double Occlusion01 { get; init; }

    /// <summary>Число стен между говорящим и NPC.</summary>
    public int Walls { get; init; }

    /// <summary>Фоновый шум 0…1.</summary>
    public double AmbientNoise01 { get; init; }

    /// <summary>Вакуум за бортом.</summary>
    public bool IsVacuum { get; init; }

    /// <summary>Есть ли радиоканал.</summary>
    public bool Radio { get; init; }

    /// <summary>Говорящий в шлеме.</summary>
    public bool SpeakerHelmet { get; init; }

    /// <summary>Слушатель в шлеме.</summary>
    public bool ListenerHelmet { get; init; }

    /// <summary>Разборчивость языка 0…1000.</summary>
    public int LanguageComprehensionPermille { get; init; } = 1000;

    /// <summary>Слух NPC 0…1.</summary>
    public double ListenerHearing01 { get; init; } = 1.0;

    /// <summary>Включён ли HRTF-спатиализатор.</summary>
    public bool HrtfEnabled { get; init; } = true;

    /// <summary>Азимут источника, рад.</summary>
    public float AzimuthRad { get; init; }

    /// <summary>Элевация источника, рад.</summary>
    public float ElevationRad { get; init; }
}

/// <summary>Результат модели слуха: слышимость, разборчивость и акустический маршрут.</summary>
public sealed class NpcHearingResult
{
    /// <summary>Слышен ли голос вообще.</summary>
    public bool Audible { get; init; }

    /// <summary>Разборчивость 0…1.</summary>
    public double Clarity01 { get; init; }

    /// <summary>Эффективная громкость 0…1.</summary>
    public double EffectiveVolume01 { get; init; }

    /// <summary>Расчётная дальность стиля, м.</summary>
    public double RangeMeters { get; init; }

    /// <summary>Затухание по дистанции 0…1.</summary>
    public double DistanceGain01 { get; init; }

    /// <summary>Затухание от окклюзии/стен 0…1.</summary>
    public double OcclusionGain01 { get; init; }

    /// <summary>Маршрут распространения звука.</summary>
    public SoundRoute Route { get; init; }

    /// <summary>HRTF-затухание по дистанции (для будущего микшера).</summary>
    public double HrtfDistanceGain01 { get; init; }

    /// <summary>Срез воздушного поглощения ВЧ, Гц (≤ 0 — без фильтра).</summary>
    public double AirCutoffHz { get; init; }

    /// <summary>Короткое пояснение для журнала.</summary>
    public string Summary { get; init; } = string.Empty;
}

/// <summary>Результат голосовой реакции NPC.</summary>
public sealed class NpcVoiceReactionResult
{
    /// <summary>Услышал ли NPC игрока.</summary>
    public bool Heard { get; init; }

    /// <summary>Стиль голоса.</summary>
    public VoiceStyle Style { get; init; }

    /// <summary>Вложенный ответ NPC (если услышал).</summary>
    public NpcInteractionResult? Chat { get; init; }

    /// <summary>Сдвиг тревоги −1000…+1000.</summary>
    public int AlertDelta { get; init; }

    /// <summary>Сдвиг страха −1000…+1000.</summary>
    public int FearDelta { get; init; }

    /// <summary>Сдвиг доверия −1000…+1000.</summary>
    public int TrustDelta { get; init; }

    /// <summary>Скрытность шёпота 0…1000.</summary>
    public int StealthPermille { get; init; }

    /// <summary>Зовёт ли NPC охрану.</summary>
    public bool GuardsCalled { get; init; }

    /// <summary>Детерминированный хеш решения.</summary>
    public ulong DecisionHash { get; init; }

    /// <summary>Короткое пояснение для журнала.</summary>
    public string Summary { get; init; } = string.Empty;
}

/// <summary>Контекст интерпретации жеста.</summary>
public sealed class GestureContext
{
    /// <summary>Имя игрока; пусто — «пилот».</summary>
    public string PlayerName { get; init; } = string.Empty;

    /// <summary>Культурная рамка.</summary>
    public GestureCulture Culture { get; init; } = GestureCulture.Frontier;

    /// <summary>Ситуация.</summary>
    public GestureSituation Situation { get; init; } = GestureSituation.Casual;

    /// <summary>Источник жеста.</summary>
    public GestureSource Source { get; init; } = GestureSource.EmotionWheel;

    /// <summary>Публичное ли место.</summary>
    public bool IsPublic { get; init; } = true;

    /// <summary>Число свидетелей.</summary>
    public int Witnesses { get; init; }

    /// <summary>Размер толпы.</summary>
    public int CrowdSize { get; init; }

    /// <summary>Отношение игрока к NPC −1000…+1000.</summary>
    public int PlayerStanding { get; init; }

    /// <summary>Уровень розыска игрока 0…6.</summary>
    public int WantedLevel { get; init; }

    /// <summary>Достал ли игрок оружие.</summary>
    public bool PlayerArmed { get; init; }

    /// <summary>Игровое время, с.</summary>
    public long Second { get; init; }

    /// <summary>Мировой сид для детерминизма.</summary>
    public ulong WorldSeed { get; init; }
}

/// <summary>Культурная интерпретация жеста.</summary>
public sealed class GestureInterpretation
{
    /// <summary>Понятый смысл жеста.</summary>
    public GestureMeaning Meaning { get; init; }

    /// <summary>Сдвиг уважения −1000…+1000.</summary>
    public int RespectDelta { get; init; }

    /// <summary>Сдвиг доверия −1000…+1000.</summary>
    public int TrustDelta { get; init; }

    /// <summary>Сдвиг страха −1000…+1000.</summary>
    public int FearDelta { get; init; }

    /// <summary>Сдвиг тревоги 0…1000.</summary>
    public int AlertDelta { get; init; }

    /// <summary>Сдвиг розыска −6…+6.</summary>
    public int WantedDelta { get; init; }

    /// <summary>Считается ли жест оскорбительным.</summary>
    public bool IsInsult { get; init; }

    /// <summary>Считается ли жест уважительным.</summary>
    public bool IsRespectful { get; init; }

    /// <summary>Пояснение для журнала.</summary>
    public string Reason { get; init; } = string.Empty;
}