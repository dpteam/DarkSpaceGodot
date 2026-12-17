using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Law;
using DarkSpace.Core.Npc;
using DarkSpace.Core.PlanetsExtra;

namespace DarkSpace.Core.Interaction;

/// <summary>Контекст разговора с NPC.</summary>
public sealed class NpcChatContext
{
    /// <summary>Имя игрока; пусто — «пилот».</summary>
    public string PlayerName { get; init; } = string.Empty;

    /// <summary>Мировой сид для детерминизма.</summary>
    public ulong WorldSeed { get; init; }

    /// <summary>Игровое время, с.</summary>
    public long Second { get; init; }

    /// <summary>Отношение NPC к игроку −1000…+1000.</summary>
    public int PlayerStanding { get; init; }

    /// <summary>Доверие NPC к игроку −1000…+1000.</summary>
    public int PlayerTrust { get; init; }

    /// <summary>Текущий страх NPC −1000…+1000.</summary>
    public int NpcFear { get; init; }

    /// <summary>Уровень розыска игрока 0…6.</summary>
    public int PlayerWantedLevel { get; init; }

    /// <summary>Отношение расы игрока к расе NPC −1000…+1000.</summary>
    public int RaceRelation { get; init; }

    /// <summary>Исповедует ли игрок ту же веру.</summary>
    public bool SharesFaith { get; init; }

    /// <summary>Ступень веры игрока.</summary>
    public InteractionFaithStance PlayerFaithStance { get; init; } = InteractionFaithStance.Observant;

    /// <summary>Разговор происходит в храме.</summary>
    public bool IsTemple { get; init; }

    /// <summary>Разговор происходит на похоронах/поминовении.</summary>
    public bool IsFuneral { get; init; }

    /// <summary>Число свидетелей рядом.</summary>
    public int Witnesses { get; init; }

    /// <summary>Размер толпы.</summary>
    public int CrowdSize { get; init; }

    /// <summary>Есть ли камера наблюдения.</summary>
    public bool HasCamera { get; init; }

    /// <summary>Достал ли игрок оружие.</summary>
    public bool PlayerArmed { get; init; }

    /// <summary>Разборчивость языка игрока 0…1000.</summary>
    public int LanguageComprehensionPermille { get; init; } = 1000;

    /// <summary>Есть ли у игрока переводчик.</summary>
    public bool HasTranslator { get; init; }

    /// <summary>Место разговора для правил розыска.</summary>
    public LawAreaKind Area { get; init; } = LawAreaKind.StationInterior;

    /// <summary>Культурный уклад поселения.</summary>
    public SettlementCulture Culture { get; init; } = SettlementCulture.Corporate;
}

/// <summary>
/// Детерминированные правила ответа NPC на текст игрока.
/// </summary>
/// <remarks>
/// Учитывает черты, настроение, архетип, расу, веру, репутацию, розыск, оружие, свидетелей
/// и наличие переводчика. Все выборы реплик — stateless-хеши от сида профиля и контекста;
/// системные часы и ГПСЧ не используются.
/// </remarks>
public static class NpcChatInteraction
{
    private static readonly string[] Hints =
    {
        "Док на нижнем ярусе. Ищите синюю полосу, {player}.",
        "К рынку идите по кольцу, потом налево у генератора.",
        "В {settlement} спрашивайте у грузчиков: они знают все двери.",
        "Ориентир — вывеска {faction}. За ней и будет нужный шлюз.",
    };

    private static readonly string[] Rumors =
    {
        "Говорят, {faction} снова подняла пошлины. И снова молча.",
        "В доке видели корабль без транспондера. Второй раз за смену.",
        "Кто-то скупает старые мануалы. Платит странно щедро.",
        "Ночью в {settlement} выключили свет. Официально — профилактика.",
    };

    private static readonly string[] News =
    {
        "Сводка: рейс задержан, тарифы выросли, праздник всё равно будет.",
        "Последние новости: {faction} обещает порядок. Сроки не названы.",
        "Слышал, что в {settlement} закрыли один шлюз. Причина — «по обстоятельствам».",
    };

    private static readonly string[] MissionHints =
    {
        "Есть работа: доставить груз в соседний док, пока таможня спит.",
        "Нужен человек, который заберёт посылку и не задаст вопросов.",
        "Контракт простой: проверить маяк и вернуться. Опасность — по обстоятельствам.",
    };

    private static readonly string[] Answers =
    {
        "Смотря что вы называете ответом, {player}.",
        "Официально — не знаю. Неофициально — спросите у {faction}.",
        "Если бы я знал всё, стоял бы не здесь.",
    };

    /// <summary>Оценивает ответ NPC на намерение без текста.</summary>
    /// <param name="profile">Профиль NPC.</param>
    /// <param name="intent">Намерение игрока.</param>
    /// <param name="context">Контекст разговора.</param>
    /// <returns>Детерминированный результат взаимодействия.</returns>
    /// <exception cref="ArgumentNullException">Если профиль или контекст равны <see langword="null"/>.</exception>
    public static NpcInteractionResult Evaluate(
        NpcProfile profile,
        NpcChatIntent intent,
        NpcChatContext context)
        => EvaluateCore(profile, intent, ChatLanguage.Unknown, context);

    /// <summary>Оценивает ответ NPC на разобранный текст игрока.</summary>
    /// <param name="profile">Профиль NPC.</param>
    /// <param name="parse">Результат <see cref="NpcChatParser.Parse"/>.</param>
    /// <param name="context">Контекст разговора.</param>
    /// <returns>Детерминированный результат взаимодействия.</returns>
    /// <exception cref="ArgumentNullException">Если любой аргумент равен <see langword="null"/>.</exception>
    public static NpcInteractionResult Evaluate(
        NpcProfile profile,
        NpcChatParseResult parse,
        NpcChatContext context)
    {
        ArgumentNullException.ThrowIfNull(parse);
        return EvaluateCore(profile, parse.Intent, parse.Language, context);
    }

    private static NpcInteractionResult EvaluateCore(
        NpcProfile profile,
        NpcChatIntent intent,
        ChatLanguage language,
        NpcChatContext context)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(context);
        if (!Enum.IsDefined(intent))
        {
            intent = NpcChatIntent.Unknown;
        }

        NpcTraits traits = profile.Traits;
        int wanted = InteractionJson.Clamp(context.PlayerWantedLevel, 0, 6);
        ulong root = InteractionSeeds.Root(context.WorldSeed != 0UL ? context.WorldSeed : profile.Seed);
        ulong key = profile.NpcId != 0UL ? profile.NpcId : profile.Seed != 0UL ? profile.Seed : 1UL;
        ulong hash = InteractionSeeds.For(
            root,
            InteractionSeedPurpose.ChatResponse,
            key,
            context.Second,
            (int)intent + ((int)language * 31) + (wanted * 7));

        int comprehension = ComputeUnderstanding(profile, context);
        bool understood = comprehension >= 350;
        NpcInteractionLinks links = BuildLinks(profile, context, language, comprehension, understood);

        if (!understood)
        {
            var ignored = new NpcInteractionEffect
            {
                FearDelta = intent == NpcChatIntent.Threat ? 60 : 0,
                AlertDelta = intent is NpcChatIntent.Threat or NpcChatIntent.Command ? 80 : 0,
            };
            ignored.Normalize();
            NpcCrowdReaction ignoredCrowd = BuildCrowd(profile, intent, ignored, context);
            var ignoredLines = new List<NpcInteractionLine>(1)
            {
                new(
                    NpcText.Format("«…» — {name} не понимает ваш язык.", profile, context.PlayerName),
                    NpcDialogueTone.Dry,
                    0),
            };

            return new NpcInteractionResult(
                intent,
                NpcInteractionSource.Chat,
                NpcReactionKind.Wary,
                NpcMood.Suspicious,
                NpcDialogueTone.Dry,
                ignoredLines,
                ignored,
                ignoredCrowd,
                links,
                comprehension,
                false,
                false,
                hash,
                null,
                string.Create(CultureInfo.InvariantCulture, $"{intent} → не понял"));
        }

        var situation = new NpcSituation
        {
            PlayerStanding = context.PlayerStanding,
            PlayerWantedLevel = wanted,
            WeaponDrawn = context.PlayerArmed,
            Event = NpcEventKind.FirstMeeting,
            RaceRelation = context.RaceRelation,
        };
        NpcReaction baseReaction = NpcReactionRules.Resolve(profile, situation);
        NpcReactionKind kind = baseReaction.Kind;
        NpcMood mood = profile.Mood;
        var effect = new NpcInteractionEffect();

        switch (baseReaction.Kind)
        {
            case NpcReactionKind.Friendly:
                effect.TrustDelta += 20;
                break;
            case NpcReactionKind.Greeting:
                effect.TrustDelta += 5;
                break;
            case NpcReactionKind.Wary:
                effect.TrustDelta -= 10;
                break;
            case NpcReactionKind.Suspicious:
                effect.TrustDelta -= 20;
                break;
            case NpcReactionKind.Hostile:
                effect.TrustDelta -= 50;
                break;
            case NpcReactionKind.Fearful:
                effect.FearDelta += 40;
                break;
            case NpcReactionKind.Awed:
                effect.RespectDelta += 15;
                break;
            case NpcReactionKind.Mocking:
                effect.RespectDelta -= 15;
                break;
        }

        switch (intent)
        {
            case NpcChatIntent.Threat:
                effect.FearDelta += 200;
                effect.TrustDelta -= 200;
                effect.RespectDelta -= 150;
                effect.AlertDelta += 250;
                effect.EndsConversation = true;
                AddWantedFromWitnesses(effect, context, 1);
                if (traits.Get(NpcTrait.Aggression) >= 60 || context.NpcFear >= 400)
                {
                    kind = NpcReactionKind.Hostile;
                    mood = NpcMood.Angry;
                }
                else
                {
                    kind = NpcReactionKind.Fearful;
                    mood = NpcMood.Afraid;
                }

                if (context.Witnesses >= 2
                    || context.Area is LawAreaKind.StationInterior or LawAreaKind.Settlement)
                {
                    effect.CallsGuards = true;
                }

                break;

            case NpcChatIntent.Insult:
                effect.TrustDelta -= 180;
                effect.RespectDelta -= 250;
                effect.AlertDelta += 150;
                AddWantedFromWitnesses(effect, context, 1);
                if (traits.Get(NpcTrait.Humor) >= 60 && traits.Get(NpcTrait.Aggression) < 60)
                {
                    kind = NpcReactionKind.Mocking;
                    mood = NpcMood.Cheerful;
                }
                else if (traits.Get(NpcTrait.Aggression) >= 55)
                {
                    kind = NpcReactionKind.Hostile;
                    mood = NpcMood.Angry;
                }
                else
                {
                    kind = NpcReactionKind.Suspicious;
                    mood = NpcMood.Suspicious;
                }

                if (traits.Get(NpcTrait.Discipline) >= 65 && context.Witnesses >= 2)
                {
                    effect.CallsGuards = true;
                }

                break;

            case NpcChatIntent.Joke:
                if (context.IsFuneral)
                {
                    effect.RespectDelta -= 150;
                    effect.TrustDelta -= 80;
                    effect.AlertDelta += 100;
                    kind = NpcReactionKind.Suspicious;
                    mood = NpcMood.Angry;
                }
                else if (traits.Get(NpcTrait.Humor) >= 55 || profile.Mood == NpcMood.Cheerful)
                {
                    effect.TrustDelta += 100;
                    effect.RespectDelta += 50;
                    kind = NpcReactionKind.Friendly;
                    mood = NpcMood.Cheerful;
                }
                else
                {
                    effect.TrustDelta -= 40;
                    effect.RespectDelta -= 30;
                    kind = NpcReactionKind.Mocking;
                    mood = NpcMood.Calm;
                }

                break;

            case NpcChatIntent.Flirt:
                if (traits.Sociability >= 55 && traits.Get(NpcTrait.Xenophobia) < 65 && wanted < 3)
                {
                    effect.TrustDelta += 120;
                    effect.RespectDelta += 40;
                    kind = NpcReactionKind.Friendly;
                    mood = NpcMood.Cheerful;
                }
                else
                {
                    effect.TrustDelta -= 60;
                    effect.RespectDelta -= 40;
                    kind = NpcReactionKind.Mocking;
                    mood = NpcMood.Suspicious;
                }

                if (context.SharesFaith && context.PlayerFaithStance >= InteractionFaithStance.Devout)
                {
                    effect.RespectDelta -= 60;
                }

                break;

            case NpcChatIntent.Compliment:
                effect.TrustDelta += 80;
                effect.RespectDelta += 90;
                kind = NpcReactionKind.Friendly;
                mood = NpcMood.Hopeful;
                if (traits.Get(NpcTrait.Xenophobia) >= 65)
                {
                    effect.TrustDelta -= 20;
                    kind = NpcReactionKind.Suspicious;
                    mood = NpcMood.Wary;
                }

                if (context.SharesFaith)
                {
                    effect.RespectDelta += 40;
                }

                break;

            case NpcChatIntent.Apology:
                if (wanted >= 3)
                {
                    effect.TrustDelta -= 40;
                    effect.RespectDelta -= 50;
                    kind = NpcReactionKind.Suspicious;
                    mood = NpcMood.Suspicious;
                }
                else
                {
                    effect.TrustDelta += 120;
                    effect.RespectDelta += 60;
                    effect.FearDelta -= 50;
                    kind = NpcReactionKind.Greeting;
                    mood = NpcMood.Calm;
                }

                break;

            case NpcChatIntent.Introduce:
                effect.TrustDelta += 80;
                effect.RespectDelta += 50;
                kind = wanted >= 3 ? NpcReactionKind.Wary : NpcReactionKind.Greeting;
                mood = NpcMood.Calm;
                break;

            case NpcChatIntent.Help:
                if (wanted >= 3)
                {
                    effect.TrustDelta -= 100;
                    effect.EndsConversation = true;
                    kind = NpcReactionKind.Wary;
                }
                else if (context.PlayerStanding >= 0 || traits.Sociability >= 55 || IsHelpful(profile.Archetype))
                {
                    effect.TrustDelta += 80;
                    effect.Hint = Pick(Hints, hash, 5);
                    kind = NpcReactionKind.Friendly;
                    mood = NpcMood.Hopeful;
                }
                else
                {
                    effect.TrustDelta -= 20;
                    kind = NpcReactionKind.Businesslike;
                }

                break;

            case NpcChatIntent.Trade:
                if (wanted >= 3)
                {
                    effect.TrustDelta -= 60;
                    effect.EndsConversation = true;
                    kind = NpcReactionKind.Businesslike;
                    mood = NpcMood.Wary;
                }
                else
                {
                    int discount = 40
                        + (context.PlayerStanding / 20)
                        + (context.PlayerTrust / 25)
                        + ((traits.Get(NpcTrait.Greed) - NpcTraits.NeutralValue) / 5)
                        - (traits.Get(NpcTrait.Xenophobia) / 8);
                    if (profile.Archetype == NpcArchetype.Trader)
                    {
                        discount += 40;
                    }

                    effect.TradeDiscountPermille = InteractionJson.Clamp(discount, 0, 350);
                    effect.TrustDelta += 20;
                    kind = context.PlayerStanding >= 300 ? NpcReactionKind.Friendly : NpcReactionKind.Businesslike;
                    mood = NpcMood.Calm;
                }

                break;

            case NpcChatIntent.Offer:
                if (wanted >= 2)
                {
                    effect.TrustDelta -= 40;
                    kind = NpcReactionKind.Wary;
                    mood = NpcMood.Wary;
                }
                else if (context.PlayerTrust >= 150 || context.PlayerStanding >= 200)
                {
                    effect.OffersMission = true;
                    effect.MissionRewardPermille = InteractionJson.Clamp(
                        1000 + (context.PlayerStanding / 10) + (context.PlayerTrust / 10) - (context.NpcFear / 20),
                        500,
                        1800);
                    effect.MissionHint = Pick(MissionHints, hash, 6);
                    effect.TrustDelta += 40;
                    kind = NpcReactionKind.Friendly;
                    mood = NpcMood.Hopeful;
                }
                else
                {
                    kind = NpcReactionKind.Businesslike;
                    mood = NpcMood.Calm;
                }

                break;

            case NpcChatIntent.Refusal:
                effect.TrustDelta -= 60;
                effect.RespectDelta -= 40;
                kind = NpcReactionKind.Businesslike;
                mood = NpcMood.Calm;
                if (wanted >= 2)
                {
                    effect.AlertDelta += 80;
                }

                break;

            case NpcChatIntent.News:
                effect.TrustDelta += 30;
                effect.News = Pick(News, hash, 7);
                effect.SpreadsRumor = true;
                kind = NpcReactionKind.Greeting;
                mood = NpcMood.Cheerful;
                break;

            case NpcChatIntent.Rumors:
                if (context.PlayerTrust >= 0 || context.PlayerStanding >= 0)
                {
                    effect.TrustDelta += 40;
                    effect.Rumor = Pick(Rumors, hash, 8);
                    effect.SpreadsRumor = true;
                    kind = NpcReactionKind.Friendly;
                    mood = NpcMood.Calm;
                }
                else
                {
                    effect.TrustDelta -= 30;
                    kind = NpcReactionKind.Wary;
                    mood = NpcMood.Suspicious;
                }

                break;

            case NpcChatIntent.AskDirections:
                if (wanted >= 3)
                {
                    effect.TrustDelta -= 40;
                    kind = NpcReactionKind.Wary;
                }
                else
                {
                    effect.TrustDelta += 20;
                    effect.Hint = Pick(Hints, hash, 9);
                    kind = NpcReactionKind.Greeting;
                    mood = NpcMood.Calm;
                }

                break;

            case NpcChatIntent.Question:
                if (wanted >= 3)
                {
                    effect.TrustDelta -= 30;
                    kind = NpcReactionKind.Wary;
                    mood = NpcMood.Suspicious;
                }
                else if (traits.Get(NpcTrait.Curiosity) >= 55 || context.PlayerTrust >= 0)
                {
                    effect.TrustDelta += 20;
                    effect.Hint = Pick(Answers, hash, 10);
                    kind = NpcReactionKind.Greeting;
                    mood = NpcMood.Calm;
                }
                else
                {
                    kind = NpcReactionKind.Wary;
                    mood = NpcMood.Wary;
                }

                break;

            case NpcChatIntent.Command:
                if (context.NpcFear >= 450
                    || (traits.Get(NpcTrait.Discipline) >= 60 && context.PlayerStanding >= 0)
                    || (traits.Get(NpcTrait.Loyalty) >= 65 && context.PlayerStanding >= 200))
                {
                    effect.TrustDelta += 30;
                    kind = NpcReactionKind.Greeting;
                    mood = NpcMood.Calm;
                }
                else
                {
                    effect.TrustDelta -= 80;
                    effect.AlertDelta += 120;
                    kind = NpcReactionKind.Hostile;
                    mood = NpcMood.Angry;
                }

                if (wanted >= 3)
                {
                    effect.CallsGuards = true;
                    kind = NpcReactionKind.Hostile;
                }

                break;

            case NpcChatIntent.Greeting:
                effect.TrustDelta += 30;
                if (kind is NpcReactionKind.Greeting or NpcReactionKind.Friendly)
                {
                    mood = profile.Mood == NpcMood.Cheerful ? NpcMood.Cheerful : NpcMood.Calm;
                }

                break;

            default:
                effect.TrustDelta -= 10;
                kind = NpcReactionKind.Wary;
                mood = NpcMood.Suspicious;
                break;
        }

        if (context.PlayerArmed)
        {
            effect.FearDelta += 80;
            effect.TrustDelta -= 30;
            effect.AlertDelta += 60;
        }

        if (context.IsTemple && intent is NpcChatIntent.Insult or NpcChatIntent.Threat)
        {
            effect.RespectDelta -= 200;
            effect.AlertDelta += 150;
            AddWantedFromWitnesses(effect, context, 1);
        }

        if (context.SharesFaith && intent is NpcChatIntent.Apology or NpcChatIntent.Compliment or NpcChatIntent.Introduce)
        {
            effect.RespectDelta += 60;
            effect.TrustDelta += 40;
        }

        if (context.PlayerFaithStance == InteractionFaithStance.Heretical
            && traits.Get(NpcTrait.Piety) >= 60
            && intent is NpcChatIntent.Apology or NpcChatIntent.Introduce)
        {
            effect.TrustDelta -= 60;
        }

        if (kind == NpcReactionKind.Hostile)
        {
            mood = NpcMood.Angry;
        }
        else if (kind == NpcReactionKind.Fearful)
        {
            mood = NpcMood.Afraid;
        }

        effect.Normalize();
        NpcCrowdReaction crowd = BuildCrowd(profile, intent, effect, context);
        NpcDialogueTone tone = NpcReactionRules.ToneFor(kind, mood);
        var lines = BuildLines(profile, intent, kind, tone, effect, context, hash);
        bool accepted = kind is not (NpcReactionKind.Hostile or NpcReactionKind.Mocking) && !effect.EndsConversation;

        return new NpcInteractionResult(
            intent,
            NpcInteractionSource.Chat,
            kind,
            mood,
            tone,
            lines,
            effect,
            crowd,
            links,
            comprehension,
            true,
            accepted,
            hash,
            null,
            string.Create(CultureInfo.InvariantCulture, $"{intent} → {kind}"));
    }

    private static int ComputeUnderstanding(NpcProfile profile, NpcChatContext context)
    {
        int comprehension = InteractionJson.Clamp(context.LanguageComprehensionPermille, 0, 1000);
        if (profile.RaceIndex > 0 && !context.HasTranslator)
        {
            comprehension = Math.Min(comprehension, 180);
        }
        else if (context.HasTranslator)
        {
            comprehension = Math.Max(comprehension, 850);
        }

        if (profile.Traits.Get(NpcTrait.Xenophobia) >= 70)
        {
            comprehension -= 100;
        }

        if (context.PlayerStanding < -500)
        {
            comprehension -= 100;
        }

        return InteractionJson.Clamp(comprehension, 0, 1000);
    }

    private static NpcInteractionLinks BuildLinks(
        NpcProfile profile,
        NpcChatContext context,
        ChatLanguage language,
        int comprehension,
        bool understood)
    {
        string tag = profile.RaceIndex > 0
            ? string.Create(CultureInfo.InvariantCulture, $"x-race-{profile.RaceIndex}")
            : language switch
            {
                ChatLanguage.English => "en",
                ChatLanguage.Mixed => "ru-en",
                _ => "ru",
            };
        bool translator = !understood || (profile.RaceIndex > 0 && !context.HasTranslator);
        ulong voiceSeed = profile.VoiceSeed != 0UL ? profile.VoiceSeed : profile.NpcId;
        return new NpcInteractionLinks(
            tag,
            translator,
            comprehension,
            voiceSeed,
            VoiceStyle.Calm,
            profile.RaceIndex);
    }

    private static NpcCrowdReaction BuildCrowd(
        NpcProfile profile,
        NpcChatIntent intent,
        NpcInteractionEffect effect,
        NpcChatContext context)
    {
        int witnesses = InteractionJson.Clamp(context.Witnesses, 0, 512);
        int crowdSize = InteractionJson.Clamp(context.CrowdSize, 0, 4096);
        bool activity = intent is NpcChatIntent.Threat or NpcChatIntent.Insult or NpcChatIntent.Command
            || effect.AlertDelta >= 150;
        bool panic = activity
            && witnesses > 0
            && (intent == NpcChatIntent.Threat
                || (profile.Archetype != NpcArchetype.Guard && witnesses >= 2 && effect.FearDelta >= 100));
        bool guards = effect.CallsGuards || (panic && (witnesses >= 2 || context.HasCamera));
        int alert = activity
            ? InteractionJson.Clamp((effect.AlertDelta / 2) + (witnesses * 60) + (crowdSize * 5), 0, 1000)
            : InteractionJson.Clamp(effect.AlertDelta / 3, 0, 1000);
        int wantedDelta = activity ? InteractionJson.Clamp(effect.WantedDelta, -6, 6) : 0;
        NpcReactionKind reaction = panic
            ? NpcReactionKind.Hostile
            : activity
                ? NpcReactionKind.Suspicious
                : effect.TrustDelta > 0
                    ? NpcReactionKind.Friendly
                    : NpcReactionKind.Greeting;

        var crowd = new NpcCrowdReaction
        {
            Witnesses = witnesses,
            CrowdSize = crowdSize,
            AlertDelta = alert,
            WantedDelta = wantedDelta,
            Panic = panic,
            GuardsCalled = guards,
            SpreadsRumor = effect.SpreadsRumor || intent is NpcChatIntent.Joke or NpcChatIntent.Rumors or NpcChatIntent.News,
            Reaction = reaction,
            Summary = panic ? "толпа в панике" : activity ? "свидетели настороже" : "толпа спокойна",
        };
        crowd.Normalize();
        return crowd;
    }

    private static IReadOnlyList<NpcInteractionLine> BuildLines(
        NpcProfile profile,
        NpcChatIntent intent,
        NpcReactionKind kind,
        NpcDialogueTone tone,
        NpcInteractionEffect effect,
        NpcChatContext context,
        ulong hash)
    {
        var lines = new List<NpcInteractionLine>(3);
        string main = NpcText.Format(Pick(IntentLines(intent), hash, 0), profile, context.PlayerName);
        lines.Add(new NpcInteractionLine(main, tone, 0));

        string consequence = NpcText.Format(Pick(KindLines(kind), hash, 1), profile, context.PlayerName);
        lines.Add(new NpcInteractionLine(consequence, tone, 1));

        if (effect.Hint.Length > 0)
        {
            lines.Add(new NpcInteractionLine(effect.Hint, NpcDialogueTone.Neutral, 2));
        }
        else if (effect.Rumor.Length > 0)
        {
            lines.Add(new NpcInteractionLine(effect.Rumor, NpcDialogueTone.Wry, 2));
        }
        else if (effect.News.Length > 0)
        {
            lines.Add(new NpcInteractionLine(effect.News, NpcDialogueTone.Neutral, 2));
        }
        else if (effect.OffersMission)
        {
            lines.Add(new NpcInteractionLine(effect.MissionHint, NpcDialogueTone.Dry, 2));
        }

        return lines.AsReadOnly();
    }

    private static string Pick(string[] pool, ulong hash, int index)
    {
        if (pool.Length == 0)
        {
            return string.Empty;
        }

        int offset = InteractionSeeds.Range(hash, 0, pool.Length);
        return pool[(offset + index) % pool.Length];
    }

    private static bool IsHelpful(NpcArchetype archetype) => archetype
        is NpcArchetype.Medic
        or NpcArchetype.Engineer
        or NpcArchetype.Courier
        or NpcArchetype.Guard
        or NpcArchetype.Barkeep;

    private static void AddWantedFromWitnesses(NpcInteractionEffect effect, NpcChatContext context, int amount)
    {
        bool publicPlace = context.Area is LawAreaKind.StationInterior
            or LawAreaKind.StationDock
            or LawAreaKind.Settlement
            or LawAreaKind.PlanetSurface;
        if (publicPlace && (context.Witnesses > 0 || context.HasCamera))
        {
            effect.WantedDelta += amount;
        }
    }

    private static string[] IntentLines(NpcChatIntent intent) => intent switch
    {
        NpcChatIntent.Greeting => new[]
        {
            "Доброго цикла, {player}. Что привело в наши края?",
            "Приветствую, {player}. Только не задерживайтесь в проходе.",
            "Здравствуйте. Здесь редко бывает тихо, пользуйтесь.",
        },
        NpcChatIntent.Question => new[]
        {
            "Вопрос по делу, {player}. Попробую ответить.",
            "Спрашивайте. Только не всё, что я знаю, стоит рассказывать.",
            "Ответ будет коротким: время — тоже товар.",
        },
        NpcChatIntent.Help => new[]
        {
            "Помогу, чем смогу, {player}. Не обещаю чудес.",
            "Смотря какая помощь. Иногда проще дать совет.",
            "Вы просите, а я слушаю. Пока.",
        },
        NpcChatIntent.Trade => new[]
        {
            "Товар есть, цены — почти честные.",
            "Покупаете, продаёте или просто сравниваете?",
            "Скидка возможна. После первой покупки.",
        },
        NpcChatIntent.Threat => new[]
        {
            "Угрожать мне? Смело. И глупо.",
            "Уберите это, {player}. Пока я не позвал охрану.",
            "Ещё одно слово — и разговор закончится.",
        },
        NpcChatIntent.Insult => new[]
        {
            "Следите за словами, {player}.",
            "Я запомню это. И транспондер тоже.",
            "В {settlement} за такое бьют вежливее.",
        },
        NpcChatIntent.Joke => new[]
        {
            "Шутка? Здесь? Ну, попробуйте.",
            "Смешно. Почти.",
            "Юмор — единственное, что здесь не облагается пошлиной.",
        },
        NpcChatIntent.Flirt => new[]
        {
            "Вы не первый, кто это говорит. И не последний.",
            "Флирт оставьте для рынка, {player}.",
            "Красиво сказано. Дальше по делу.",
        },
        NpcChatIntent.Compliment => new[]
        {
            "Благодарю. Редкость в этом доке.",
            "Приятно слышать, {player}. Даже если это лесть.",
            "Спасибо. Я передам смене. Или нет.",
        },
        NpcChatIntent.Apology => new[]
        {
            "Извинения приняты. Пока.",
            "Ладно, {player}. Но это было на вашей стороне.",
            "Проехали. В следующий раз думайте раньше.",
        },
        NpcChatIntent.Introduce => new[]
        {
            "Значит, {player}. Запомню.",
            "Имя есть — уже неплохо.",
            "Представились. Теперь можно и поговорить.",
        },
        NpcChatIntent.AskDirections => new[]
        {
            "Дорогу покажу. Но не бесплатно.",
            "Идите за вывеску {faction}. Там разберётесь.",
            "В {settlement} все дороги ведут к очереди.",
        },
        NpcChatIntent.News => new[]
        {
            "Новости есть. Хороших мало.",
            "Сводка: всё как обычно, только дороже.",
            "Слушайте, {player}, но не записывайте.",
        },
        NpcChatIntent.Rumors => new[]
        {
            "Слухи? Здесь их больше, чем воздуха.",
            "Говорят разное. Правда дороже.",
            "Спросите у грузчиков. Они знают даже лишнее.",
        },
        NpcChatIntent.Offer => new[]
        {
            "Предложение? Я слушаю.",
            "Сделка начинается с цены. Начинайте.",
            "Контракт — это обещание с процентами.",
        },
        NpcChatIntent.Refusal => new[]
        {
            "Отказ — тоже ответ. Понял.",
            "Не хотите — не надо. Очередь не стоит.",
            "Ладно. Но предложение было выгодным.",
        },
        NpcChatIntent.Command => new[]
        {
            "Вы здесь не капитан, {player}.",
            "Приказ? В этом доке есть только правила.",
            "Повторите повежливее.",
        },
        _ => new[]
        {
            "Не понял. Повторите по-другому.",
            "Вы это мне? Серьёзно?",
        },
    };

    private static string[] KindLines(NpcReactionKind kind) => kind switch
    {
        NpcReactionKind.Friendly => new[]
        {
            "Для вас найдётся и место, и разговор.",
            "Рад видеть вас, {player}.",
        },
        NpcReactionKind.Greeting => new[]
        {
            "Говорите, я слушаю.",
            "Продолжайте, {player}.",
        },
        NpcReactionKind.Businesslike => new[]
        {
            "Коротко: что нужно и сколько платите?",
            "Время — тоже товар, {player}.",
        },
        NpcReactionKind.Wary => new[]
        {
            "Держите дистанцию, {player}.",
            "Сначала представьтесь. Потом посмотрим.",
        },
        NpcReactionKind.Suspicious => new[]
        {
            "Что-то вы нервничаете, {player}. Или мне кажется?",
            "Я запомнил ваш транспондер. На всякий случай.",
        },
        NpcReactionKind.Hostile => new[]
        {
            "Уходите, {player}. Иначе разговор закончится плохо.",
            "У вас есть ровно один шанс уйти по-хорошему.",
        },
        NpcReactionKind.Fearful => new[]
        {
            "Я не хочу проблем, {player}. Я просто здесь работаю.",
            "Пожалуйста, не надо. Я сделаю всё, что скажете.",
        },
        NpcReactionKind.Awed => new[]
        {
            "Такие, как вы, {player}, бывают раз в поколение.",
            "Я слышал о вас. Истории не врут хотя бы наполовину.",
        },
        NpcReactionKind.Mocking => new[]
        {
            "Остроумно. Для этого места — почти.",
            "Смеяться будете у выхода, {player}.",
        },
        NpcReactionKind.Grieving => new[]
        {
            "Сейчас не время для разговоров, {player}.",
            "Сначала переживём это. Потом поговорим.",
        },
        _ => new[]
        {
            "Продолжайте, {player}.",
            "Я слушаю.",
        },
    };
}