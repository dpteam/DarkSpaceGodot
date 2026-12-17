using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using DarkSpace.Core.Npc;
using DarkSpace.Core.PlanetsExtra;

namespace DarkSpace.Core.Interaction;

/// <summary>Определение жеста в каталоге.</summary>
public sealed class NpcGestureDefinition
{
    /// <summary>Вид жеста.</summary>
    public NpcGestureKind Kind { get; }

    /// <summary>Название для UI.</summary>
    public string Title { get; }

    /// <summary>Описание жеста.</summary>
    public string Description { get; }

    /// <summary>Базовый смысл вне культурного контекста.</summary>
    public GestureMeaning DefaultMeaning { get; }

    /// <summary>Ритуальный ли жест.</summary>
    public bool IsRitual { get; }

    internal NpcGestureDefinition(
        NpcGestureKind kind,
        string title,
        string description,
        GestureMeaning defaultMeaning,
        bool isRitual)
    {
        Kind = kind;
        Title = title;
        Description = description;
        DefaultMeaning = defaultMeaning;
        IsRitual = isRitual;
    }
}

/// <summary>Каталог жестов Phase 0 (12 жестов).</summary>
public static class NpcGestureCatalog
{
    private static readonly NpcGestureDefinition[] Definitions =
    {
        new(NpcGestureKind.Wave, "Махнуть", "Поднять руку и махнуть.", GestureMeaning.Greeting, false),
        new(NpcGestureKind.Point, "Указать", "Показать направление рукой.", GestureMeaning.Direction, false),
        new(NpcGestureKind.Bow, "Поклониться", "Наклонить голову и корпус.", GestureMeaning.Respect, false),
        new(NpcGestureKind.ThumbsUp, "Большой палец", "Поднятый большой палец.", GestureMeaning.Friendly, false),
        new(NpcGestureKind.Threaten, "Погрозить", "Поднять кулак или погрозить пальцем.", GestureMeaning.Threat, false),
        new(NpcGestureKind.Dance, "Танец", "Короткий танец или движение в такт.", GestureMeaning.Friendly, false),
        new(NpcGestureKind.Cross, "Крест", "Крестное знамение.", GestureMeaning.Sacred, true),
        new(NpcGestureKind.Shrug, "Пожать плечами", "Не знать ответа или сомневаться.", GestureMeaning.Neutral, false),
        new(NpcGestureKind.Sit, "Сесть", "Сесть рядом или на пол.", GestureMeaning.Neutral, false),
        new(NpcGestureKind.LieDown, "Лечь", "Лечь на пол или скамью.", GestureMeaning.Neutral, false),
        new(NpcGestureKind.Salute, "Отдать честь", "Воинское приветствие.", GestureMeaning.Respect, false),
        new(NpcGestureKind.GiveItem, "Отдать предмет", "Протянуть предмет собеседнику.", GestureMeaning.Offer, false),
    };

    /// <summary>Все жесты каталога.</summary>
    public static IReadOnlyList<NpcGestureDefinition> All { get; } =
        new ReadOnlyCollection<NpcGestureDefinition>(Definitions);

    /// <summary>Возвращает определение жеста.</summary>
    /// <param name="gesture">Жест.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если жест неизвестен.</exception>
    public static NpcGestureDefinition Get(NpcGestureKind gesture)
    {
        int index = (int)gesture;
        if (index < 0 || index >= Definitions.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(gesture), gesture, "Неизвестный жест.");
        }

        return Definitions[index];
    }

    /// <summary>Пытается получить определение жеста без исключения.</summary>
    /// <param name="gesture">Жест.</param>
    /// <param name="definition">Определение или <see langword="null"/>.</param>
    public static bool TryGet(NpcGestureKind gesture, out NpcGestureDefinition? definition)
    {
        int index = (int)gesture;
        if (index < 0 || index >= Definitions.Length)
        {
            definition = null;
            return false;
        }

        definition = Definitions[index];
        return true;
    }
}

/// <summary>
/// Культурная матрица жестов и реакция NPC.
/// </summary>
/// <remarks>
/// Один и тот же жест у разных культур значит разное: например, поднятый большой палец
/// у фронтира — дружелюбие, а у религиозной культуры — оскорбление. Контекст (торговля,
/// бой, храм, похороны) может усилить, ослабить или перевернуть смысл. Все правила
/// детерминированы; выбор реплик — stateless-хеш от сида профиля и контекста.
/// </remarks>
public static class NpcGestureInterpreter
{
    private static readonly string[] GreetingLines =
    {
        "И вам доброго цикла, {player}.",
        "Вижу жест. Отвечаю тем же.",
        "Приветствие принято, {player}.",
    };

    private static readonly string[] RespectLines =
    {
        "Уважение видно без слов, {player}.",
        "Кивок принят. Здесь это ещё помнят.",
        "Благодарю. Редкость в этом доке.",
    };

    private static readonly string[] InsultLines =
    {
        "Это оскорбление, {player}. Здесь за такое отвечают.",
        "Уберите руку, пока я не позвал охрану.",
        "В {settlement} такие жесты заканчиваются плохо.",
    };

    private static readonly string[] ThreatLines =
    {
        "Угроза? Я запомнил, {player}.",
        "Ещё один такой жест — и разговор закончится.",
        "Не пугайте меня. Я работаю рядом с опасными вещами.",
    };

    private static readonly string[] SacredLines =
    {
        "Свет Архитектора видит нас, {player}.",
        "В храме такие знаки не случайны.",
        "Пусть это будет знаком, а не привычкой.",
    };

    private static readonly string[] FriendlyLines =
    {
        "Дружелюбно. Продолжайте, {player}.",
        "Вижу, вы не с пустыми руками и не с пустыми словами.",
        "Хороший жест. Здесь это ценят.",
    };

    private static readonly string[] OfferLines =
    {
        "Подарок? Тогда и разговор будет другим.",
        "Предмет вижу, цену пока нет.",
        "Сделка начинается с жеста, {player}.",
    };

    private static readonly string[] NeutralLines =
    {
        "Не понял жеста. Или не захотел.",
        "Пожали плечами. Я тоже.",
        "Ладно. Дальше словами, {player}.",
    };

    /// <summary>Определяет культурную рамку по индексу расы.</summary>
    /// <param name="raceIndex">Индекс расы (может быть отрицательным).</param>
    public static GestureCulture CultureForRace(int raceIndex)
    {
        int normalized = ((raceIndex % 5) + 5) % 5;
        return (GestureCulture)normalized;
    }

    /// <summary>Определяет культурную рамку по укладу поселения.</summary>
    /// <param name="culture">Уклад поселения.</param>
    public static GestureCulture CultureFor(SettlementCulture culture) => culture switch
    {
        SettlementCulture.Clan => GestureCulture.Nomadic,
        SettlementCulture.Guild => GestureCulture.Mercantile,
        SettlementCulture.Theocracy => GestureCulture.Devout,
        SettlementCulture.Corporate => GestureCulture.Mercantile,
        SettlementCulture.Collective => GestureCulture.Devout,
        SettlementCulture.Caste => GestureCulture.Martial,
        SettlementCulture.Nomadic => GestureCulture.Nomadic,
        _ => GestureCulture.Frontier,
    };

    /// <summary>Интерпретирует жест с учётом культуры и ситуации.</summary>
    /// <param name="gesture">Жест.</param>
    /// <param name="culture">Культура.</param>
    /// <param name="context">Контекст жеста.</param>
    /// <returns>Смысл и последствия жеста.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public static GestureInterpretation Interpret(
        NpcGestureKind gesture,
        GestureCulture culture,
        GestureContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        NpcGestureCatalog.Get(gesture);
        GestureMeaning meaning = Matrix(gesture, culture);
        string reason = string.Create(
            CultureInfo.InvariantCulture,
            $"культура {culture}: жест понят как {meaning}");

        if (context.Situation == GestureSituation.Funeral)
        {
            if (gesture is NpcGestureKind.Wave or NpcGestureKind.ThumbsUp or NpcGestureKind.Dance
                or NpcGestureKind.LieDown)
            {
                meaning = GestureMeaning.Disrespect;
                reason = "на похоронах этот жест неуместен";
            }
            else if (gesture is NpcGestureKind.Cross or NpcGestureKind.Bow or NpcGestureKind.Salute)
            {
                meaning = gesture == NpcGestureKind.Cross ? GestureMeaning.Sacred : GestureMeaning.Respect;
                reason = "на похоронах жест уместен";
            }
        }
        else if (context.Situation == GestureSituation.Temple)
        {
            if (gesture is NpcGestureKind.Cross or NpcGestureKind.Bow or NpcGestureKind.Salute)
            {
                meaning = gesture == NpcGestureKind.Cross ? GestureMeaning.Sacred : GestureMeaning.Respect;
                reason = "в храме жест уместен";
            }
            else if (gesture is NpcGestureKind.Dance or NpcGestureKind.ThumbsUp or NpcGestureKind.Sit
                or NpcGestureKind.LieDown)
            {
                meaning = GestureMeaning.Insult;
                reason = "в храме этот жест оскорбителен";
            }
        }
        else if (context.Situation == GestureSituation.Combat)
        {
            if (gesture is NpcGestureKind.Bow or NpcGestureKind.Sit or NpcGestureKind.LieDown)
            {
                meaning = GestureMeaning.Insult;
                reason = "в бою этот жест показывает слабость";
            }
            else if (gesture == NpcGestureKind.ThumbsUp)
            {
                meaning = GestureMeaning.Mockery;
                reason = "в бою большой палец — насмешка";
            }
        }
        else if (context.Situation == GestureSituation.Trade && gesture == NpcGestureKind.GiveItem)
        {
            meaning = GestureMeaning.Offer;
            reason = "на торге протянутый предмет — предложение";
        }
        else if (context.Situation == GestureSituation.Formal
            && gesture is NpcGestureKind.Sit or NpcGestureKind.LieDown)
        {
            meaning = GestureMeaning.Disrespect;
            reason = "на церемонии этот жест неуважителен";
        }

        int respect = 0;
        int trust = 0;
        int fear = 0;
        int alert = 0;
        int wanted = 0;
        switch (meaning)
        {
            case GestureMeaning.Greeting:
                trust += 20;
                break;
            case GestureMeaning.Respect:
                respect += 60;
                trust += 40;
                break;
            case GestureMeaning.Friendly:
                respect += 20;
                trust += 30;
                break;
            case GestureMeaning.Insult:
                respect -= 200;
                trust -= 100;
                alert += 150;
                break;
            case GestureMeaning.Threat:
                fear += 200;
                trust -= 150;
                alert += 250;
                break;
            case GestureMeaning.Sacred:
                respect += 80;
                trust += 20;
                break;
            case GestureMeaning.Mockery:
                respect -= 60;
                trust -= 20;
                break;
            case GestureMeaning.Offer:
                trust += 40;
                break;
            case GestureMeaning.Disrespect:
                respect -= 120;
                trust -= 80;
                alert += 100;
                break;
            case GestureMeaning.Submission:
                respect += 40;
                trust += 20;
                break;
            case GestureMeaning.Direction:
                trust += 20;
                break;
        }

        bool publicPlace = context.IsPublic
            && (context.Witnesses > 0 || context.Situation is GestureSituation.Trade or GestureSituation.Formal);
        if (publicPlace && meaning is GestureMeaning.Insult or GestureMeaning.Threat or GestureMeaning.Disrespect)
        {
            wanted += 1;
            alert += 100;
        }

        if (context.WantedLevel >= 3 && meaning is GestureMeaning.Insult or GestureMeaning.Threat)
        {
            wanted += 1;
            alert += 100;
        }

        if (context.PlayerArmed && meaning == GestureMeaning.Threat)
        {
            fear += 100;
            alert += 100;
        }

        return new GestureInterpretation
        {
            Meaning = meaning,
            RespectDelta = InteractionJson.Clamp(respect, -1000, 1000),
            TrustDelta = InteractionJson.Clamp(trust, -1000, 1000),
            FearDelta = InteractionJson.Clamp(fear, -1000, 1000),
            AlertDelta = InteractionJson.Clamp(alert, 0, 1000),
            WantedDelta = InteractionJson.Clamp(wanted, -6, 6),
            IsInsult = meaning is GestureMeaning.Insult or GestureMeaning.Mockery or GestureMeaning.Disrespect,
            IsRespectful = meaning is GestureMeaning.Greeting or GestureMeaning.Respect
                or GestureMeaning.Friendly or GestureMeaning.Sacred
                or GestureMeaning.Offer or GestureMeaning.Submission,
            Reason = reason,
        };
    }

    /// <summary>Оценивает жест игрока и ответ NPC.</summary>
    /// <param name="profile">Профиль NPC.</param>
    /// <param name="gesture">Жест.</param>
    /// <param name="context">Контекст жеста.</param>
    /// <returns>Результат взаимодействия с ответным жестом и репликами.</returns>
    /// <exception cref="ArgumentNullException">Если профиль или контекст равны <see langword="null"/>.</exception>
    public static NpcInteractionResult Evaluate(
        NpcProfile profile,
        NpcGestureKind gesture,
        GestureContext context)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(context);
        NpcGestureCatalog.Get(gesture);
        GestureInterpretation interp = Interpret(gesture, context.Culture, context);
        NpcChatIntent intent = IntentFor(interp.Meaning);
        NpcReactionKind kind = ResponseKind(profile, interp, context.WantedLevel);
        NpcMood mood = EmotionFor(profile, interp.Meaning);
        NpcDialogueTone tone = NpcReactionRules.ToneFor(kind, mood);
        ulong root = InteractionSeeds.Root(context.WorldSeed != 0UL ? context.WorldSeed : profile.Seed);
        ulong key = profile.NpcId != 0UL ? profile.NpcId : profile.Seed != 0UL ? profile.Seed : 1UL;
        ulong hash = InteractionSeeds.For(
            root,
            InteractionSeedPurpose.GestureResponse,
            key,
            context.Second,
            (int)gesture + ((int)context.Culture * 23) + ((int)context.Situation * 7));

        var effect = new NpcInteractionEffect
        {
            TrustDelta = interp.TrustDelta,
            RespectDelta = interp.RespectDelta,
            FearDelta = interp.FearDelta,
            AlertDelta = interp.AlertDelta,
            WantedDelta = interp.WantedDelta,
            CallsGuards = interp.Meaning == GestureMeaning.Threat && context.Witnesses >= 2,
            EndsConversation = interp.Meaning is GestureMeaning.Threat or GestureMeaning.Disrespect,
            SpreadsRumor = interp.Meaning is GestureMeaning.Insult or GestureMeaning.Disrespect,
        };
        kind = ApplyTraitModifiers(profile, interp, context, ref effect, kind);
        effect.Normalize();
        NpcCrowdReaction crowd = BuildCrowd(profile, interp, context);
        string[] pool = LinesFor(interp.Meaning);
        string text = NpcText.Format(Pick(pool, hash), profile, context.PlayerName);
        var lines = new List<NpcInteractionLine>(2)
        {
            new(text, tone, 0),
            new(interp.Reason, NpcDialogueTone.Neutral, 1),
        };
        NpcGestureKind response = ResponseGestureFor(interp.Meaning);
        bool accepted = kind is not (NpcReactionKind.Hostile or NpcReactionKind.Mocking);
        var links = new NpcInteractionLinks(
            "gesture",
            false,
            1000,
            profile.VoiceSeed != 0UL ? profile.VoiceSeed : profile.NpcId,
            VoiceStyle.Calm,
            profile.RaceIndex);

        return new NpcInteractionResult(
            intent,
            NpcInteractionSource.Gesture,
            kind,
            mood,
            tone,
            lines.AsReadOnly(),
            effect,
            crowd,
            links,
            1000,
            true,
            accepted,
            hash,
            response,
            string.Create(
                CultureInfo.InvariantCulture,
                $"{gesture} → {interp.Meaning} → {kind}"));
    }

    private static GestureMeaning Matrix(NpcGestureKind gesture, GestureCulture culture) => culture switch
    {
        GestureCulture.Martial => gesture switch
        {
            NpcGestureKind.Wave => GestureMeaning.Greeting,
            NpcGestureKind.Point => GestureMeaning.Direction,
            NpcGestureKind.Bow => GestureMeaning.Respect,
            NpcGestureKind.ThumbsUp => GestureMeaning.Friendly,
            NpcGestureKind.Threaten => GestureMeaning.Threat,
            NpcGestureKind.Dance => GestureMeaning.Mockery,
            NpcGestureKind.Cross => GestureMeaning.Neutral,
            NpcGestureKind.Shrug => GestureMeaning.Neutral,
            NpcGestureKind.Sit => GestureMeaning.Neutral,
            NpcGestureKind.LieDown => GestureMeaning.Insult,
            NpcGestureKind.Salute => GestureMeaning.Respect,
            NpcGestureKind.GiveItem => GestureMeaning.Respect,
            _ => GestureMeaning.Neutral,
        },
        GestureCulture.Devout => gesture switch
        {
            NpcGestureKind.Wave => GestureMeaning.Greeting,
            NpcGestureKind.Point => GestureMeaning.Direction,
            NpcGestureKind.Bow => GestureMeaning.Respect,
            NpcGestureKind.ThumbsUp => GestureMeaning.Insult,
            NpcGestureKind.Threaten => GestureMeaning.Threat,
            NpcGestureKind.Dance => GestureMeaning.Insult,
            NpcGestureKind.Cross => GestureMeaning.Sacred,
            NpcGestureKind.Shrug => GestureMeaning.Neutral,
            NpcGestureKind.Sit => GestureMeaning.Disrespect,
            NpcGestureKind.LieDown => GestureMeaning.Insult,
            NpcGestureKind.Salute => GestureMeaning.Respect,
            NpcGestureKind.GiveItem => GestureMeaning.Offer,
            _ => GestureMeaning.Neutral,
        },
        GestureCulture.Mercantile => gesture switch
        {
            NpcGestureKind.Wave => GestureMeaning.Greeting,
            NpcGestureKind.Point => GestureMeaning.Direction,
            NpcGestureKind.Bow => GestureMeaning.Respect,
            NpcGestureKind.ThumbsUp => GestureMeaning.Friendly,
            NpcGestureKind.Threaten => GestureMeaning.Threat,
            NpcGestureKind.Dance => GestureMeaning.Mockery,
            NpcGestureKind.Cross => GestureMeaning.Neutral,
            NpcGestureKind.Shrug => GestureMeaning.Neutral,
            NpcGestureKind.Sit => GestureMeaning.Neutral,
            NpcGestureKind.LieDown => GestureMeaning.Insult,
            NpcGestureKind.Salute => GestureMeaning.Respect,
            NpcGestureKind.GiveItem => GestureMeaning.Offer,
            _ => GestureMeaning.Neutral,
        },
        GestureCulture.Nomadic => gesture switch
        {
            NpcGestureKind.Wave => GestureMeaning.Greeting,
            NpcGestureKind.Point => GestureMeaning.Direction,
            NpcGestureKind.Bow => GestureMeaning.Respect,
            NpcGestureKind.ThumbsUp => GestureMeaning.Friendly,
            NpcGestureKind.Threaten => GestureMeaning.Threat,
            NpcGestureKind.Dance => GestureMeaning.Sacred,
            NpcGestureKind.Cross => GestureMeaning.Sacred,
            NpcGestureKind.Shrug => GestureMeaning.Neutral,
            NpcGestureKind.Sit => GestureMeaning.Neutral,
            NpcGestureKind.LieDown => GestureMeaning.Neutral,
            NpcGestureKind.Salute => GestureMeaning.Respect,
            NpcGestureKind.GiveItem => GestureMeaning.Offer,
            _ => GestureMeaning.Neutral,
        },
        _ => gesture switch
        {
            NpcGestureKind.Wave => GestureMeaning.Greeting,
            NpcGestureKind.Point => GestureMeaning.Direction,
            NpcGestureKind.Bow => GestureMeaning.Respect,
            NpcGestureKind.ThumbsUp => GestureMeaning.Friendly,
            NpcGestureKind.Threaten => GestureMeaning.Threat,
            NpcGestureKind.Dance => GestureMeaning.Friendly,
            NpcGestureKind.Cross => GestureMeaning.Sacred,
            NpcGestureKind.Shrug => GestureMeaning.Neutral,
            NpcGestureKind.Sit => GestureMeaning.Neutral,
            NpcGestureKind.LieDown => GestureMeaning.Neutral,
            NpcGestureKind.Salute => GestureMeaning.Respect,
            NpcGestureKind.GiveItem => GestureMeaning.Offer,
            _ => GestureMeaning.Neutral,
        },
    };

    private static NpcReactionKind ResponseKind(
        NpcProfile profile,
        GestureInterpretation interp,
        int wantedLevel)
    {
        return interp.Meaning switch
        {
            GestureMeaning.Greeting => NpcReactionKind.Greeting,
            GestureMeaning.Respect => profile.Traits.Get(NpcTrait.Loyalty) >= 60
                ? NpcReactionKind.Awed
                : NpcReactionKind.Friendly,
            GestureMeaning.Friendly => NpcReactionKind.Friendly,
            GestureMeaning.Insult => profile.Traits.Get(NpcTrait.Aggression) >= 55 || wantedLevel >= 3
                ? NpcReactionKind.Hostile
                : NpcReactionKind.Suspicious,
            GestureMeaning.Threat => profile.Traits.Get(NpcTrait.Aggression) >= 60
                ? NpcReactionKind.Hostile
                : NpcReactionKind.Fearful,
            GestureMeaning.Sacred => NpcReactionKind.Awed,
            GestureMeaning.Mockery => NpcReactionKind.Mocking,
            GestureMeaning.Offer => NpcReactionKind.Businesslike,
            GestureMeaning.Disrespect => NpcReactionKind.Suspicious,
            GestureMeaning.Submission => NpcReactionKind.Awed,
            GestureMeaning.Direction => NpcReactionKind.Greeting,
            _ => NpcReactionKind.Greeting,
        };
    }

    private static NpcMood EmotionFor(NpcProfile profile, GestureMeaning meaning) => meaning switch
    {
        GestureMeaning.Greeting or GestureMeaning.Friendly or GestureMeaning.Offer => NpcMood.Cheerful,
        GestureMeaning.Respect or GestureMeaning.Sacred or GestureMeaning.Submission => NpcMood.Awed,
        GestureMeaning.Insult or GestureMeaning.Disrespect => profile.Traits.Get(NpcTrait.Aggression) >= 55
            ? NpcMood.Angry
            : NpcMood.Wary,
        GestureMeaning.Threat => profile.Traits.Get(NpcTrait.Aggression) >= 60 ? NpcMood.Angry : NpcMood.Afraid,
        GestureMeaning.Mockery => NpcMood.Cheerful,
        GestureMeaning.Direction => NpcMood.Calm,
        _ => NpcMood.Calm,
    };

    private static NpcReactionKind ApplyTraitModifiers(
        NpcProfile profile,
        GestureInterpretation interp,
        GestureContext context,
        ref NpcInteractionEffect effect,
        NpcReactionKind kind)
    {
        if (interp.Meaning == GestureMeaning.Threat)
        {
            effect.CallsGuards |= profile.Archetype == NpcArchetype.Guard || context.Witnesses >= 3;
        }

        if (interp.Meaning is GestureMeaning.Insult or GestureMeaning.Threat
            && profile.Traits.Get(NpcTrait.Discipline) >= 65
            && context.Witnesses >= 2)
        {
            effect.CallsGuards = true;
        }

        return kind;
    }

    private static NpcCrowdReaction BuildCrowd(
        NpcProfile profile,
        GestureInterpretation interp,
        GestureContext context)
    {
        bool activity = interp.Meaning is GestureMeaning.Insult or GestureMeaning.Threat
            or GestureMeaning.Disrespect;
        bool panic = activity && context.Witnesses >= 2;
        var crowd = new NpcCrowdReaction
        {
            Witnesses = InteractionJson.Clamp(context.Witnesses, 0, 512),
            CrowdSize = InteractionJson.Clamp(context.CrowdSize, 0, 4096),
            AlertDelta = activity
                ? InteractionJson.Clamp(interp.AlertDelta + (context.Witnesses * 50), 0, 1000)
                : 0,
            WantedDelta = interp.WantedDelta,
            Panic = panic,
            GuardsCalled = activity && (context.Witnesses >= 3 || profile.Archetype == NpcArchetype.Guard),
            SpreadsRumor = activity,
            Reaction = panic ? NpcReactionKind.Hostile : activity
                ? NpcReactionKind.Suspicious
                : NpcReactionKind.Greeting,
            Summary = panic ? "толпа в панике" : activity ? "свидетели заметили жест" : "толпа спокойна",
        };
        crowd.Normalize();
        return crowd;
    }

    private static NpcGestureKind ResponseGestureFor(GestureMeaning meaning) => meaning switch
    {
        GestureMeaning.Greeting => NpcGestureKind.Wave,
        GestureMeaning.Respect => NpcGestureKind.Bow,
        GestureMeaning.Friendly => NpcGestureKind.ThumbsUp,
        GestureMeaning.Insult or GestureMeaning.Threat => NpcGestureKind.Threaten,
        GestureMeaning.Sacred => NpcGestureKind.Cross,
        GestureMeaning.Offer => NpcGestureKind.GiveItem,
        GestureMeaning.Submission => NpcGestureKind.Bow,
        GestureMeaning.Direction => NpcGestureKind.Point,
        _ => NpcGestureKind.Shrug,
    };

    private static NpcChatIntent IntentFor(GestureMeaning meaning) => meaning switch
    {
        GestureMeaning.Greeting => NpcChatIntent.Greeting,
        GestureMeaning.Respect or GestureMeaning.Friendly or GestureMeaning.Sacred
            or GestureMeaning.Submission => NpcChatIntent.Compliment,
        GestureMeaning.Insult or GestureMeaning.Disrespect => NpcChatIntent.Insult,
        GestureMeaning.Threat => NpcChatIntent.Threat,
        GestureMeaning.Offer => NpcChatIntent.Offer,
        GestureMeaning.Mockery => NpcChatIntent.Joke,
        GestureMeaning.Direction => NpcChatIntent.AskDirections,
        _ => NpcChatIntent.Question,
    };

    private static string[] LinesFor(GestureMeaning meaning) => meaning switch
    {
        GestureMeaning.Greeting => GreetingLines,
        GestureMeaning.Respect or GestureMeaning.Submission => RespectLines,
        GestureMeaning.Insult or GestureMeaning.Disrespect => InsultLines,
        GestureMeaning.Threat => ThreatLines,
        GestureMeaning.Sacred => SacredLines,
        GestureMeaning.Friendly or GestureMeaning.Mockery => FriendlyLines,
        GestureMeaning.Offer => OfferLines,
        _ => NeutralLines,
    };

    private static string Pick(string[] pool, ulong hash)
        => pool.Length == 0 ? string.Empty : pool[InteractionSeeds.Range(hash, 0, pool.Length)];
}