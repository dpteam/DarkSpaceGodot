using System;
using System.Collections.Generic;
using DarkSpace.Core.Factions;

namespace DarkSpace.Core.Npc;

/// <summary>Ситуация для определения реакции NPC (без привязки к сцене/UI).</summary>
public sealed class NpcSituation
{
    /// <summary>Отношение игрока/фракции к NPC в permille-подобной шкале −1000…+1000.</summary>
    public int PlayerStanding { get; init; }

    /// <summary>Уровень розыска игрока (0…6).</summary>
    public int PlayerWantedLevel { get; init; }

    /// <summary>Достал ли игрок оружие.</summary>
    public bool WeaponDrawn { get; init; }

    /// <summary>Событие мира/игрока.</summary>
    public NpcEventKind Event { get; init; } = NpcEventKind.FirstMeeting;

    /// <summary>Отношение расы игрока к расе NPC (−1000…+1000).</summary>
    public int RaceRelation { get; init; }
}

/// <summary>Реакция NPC: тип, интенсивность, тон и причина.</summary>
public sealed class NpcReaction
{
    /// <summary>Тип реакции.</summary>
    public NpcReactionKind Kind { get; }

    /// <summary>Интенсивность 50…1000.</summary>
    public int Intensity { get; }

    /// <summary>Тон реплики.</summary>
    public NpcDialogueTone Tone { get; }

    /// <summary>Причина реакции (для отладки/журнала).</summary>
    public string Reason { get; }

    internal NpcReaction(NpcReactionKind kind, int intensity, NpcDialogueTone tone, string reason)
    {
        Kind = kind;
        Intensity = intensity;
        Tone = tone;
        Reason = reason;
    }
}

/// <summary>Детерминированные правила реакции NPC на игрока и события.</summary>
public static class NpcReactionRules
{
    /// <summary>Вычисляет реакцию NPC по профилю и ситуации.</summary>
    /// <param name="profile">Профиль NPC.</param>
    /// <param name="situation">Ситуация.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="profile"/> или <paramref name="situation"/> равны <see langword="null"/>.</exception>
    public static NpcReaction Resolve(NpcProfile profile, NpcSituation situation)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(situation);
        NpcTraits traits = profile.Traits;
        int score = (situation.PlayerStanding / 6)
            + (situation.RaceRelation / 12)
            - (Math.Clamp(situation.PlayerWantedLevel, 0, 6) * 70)
            - (situation.WeaponDrawn ? 700 : 0)
            - ((traits.Get(NpcTrait.Xenophobia) - NpcTraits.NeutralValue) * 6)
            + (traits.Get(NpcTrait.Humor) - NpcTraits.NeutralValue);

        switch (situation.Event)
        {
            case NpcEventKind.PlayerWeaponDrawn:
                return traits.Get(NpcTrait.Aggression) >= 60
                    ? Create(NpcReactionKind.Hostile, 1000, "оружие в руках и вспыльчивый характер")
                    : Create(NpcReactionKind.Fearful, 900, "оружие в руках");
            case NpcEventKind.Disaster:
                return Create(NpcReactionKind.Grieving, 800, "бедствие");
            case NpcEventKind.Festival:
                return Create(NpcReactionKind.Friendly, 500, "праздник");
            case NpcEventKind.Blockade:
                return traits.Get(NpcTrait.Discipline) >= 50
                    ? Create(NpcReactionKind.Wary, 600, "блокада и дисциплина")
                    : Create(NpcReactionKind.Suspicious, 600, "блокада");
            case NpcEventKind.Crime:
                return Create(NpcReactionKind.Suspicious, 750, "преступление рядом");
            case NpcEventKind.PlayerHelped:
                return Create(NpcReactionKind.Friendly, 800, "игрок помог");
            case NpcEventKind.PlayerCheated:
                return traits.Get(NpcTrait.Aggression) >= 65
                    ? Create(NpcReactionKind.Hostile, 850, "игрок обманул")
                    : Create(NpcReactionKind.Suspicious, 800, "игрок обманул");
            case NpcEventKind.PlayerFactionHero:
                return traits.Get(NpcTrait.Loyalty) >= 60
                    ? Create(NpcReactionKind.Awed, 700, "герой фракции")
                    : Create(NpcReactionKind.Friendly, 650, "герой фракции");
            case NpcEventKind.PlayerWanted:
                break;
        }

        if (situation.PlayerWantedLevel >= 3)
        {
            return traits.Get(NpcTrait.Aggression) >= 65
                ? Create(NpcReactionKind.Hostile, 900, "игрок в розыске, но NPC готов драться")
                : Create(NpcReactionKind.Fearful, 850, "игрок в розыске");
        }

        if (situation.WeaponDrawn)
        {
            return traits.Get(NpcTrait.Aggression) >= 60
                ? Create(NpcReactionKind.Hostile, 950, "оружие в руках")
                : Create(NpcReactionKind.Fearful, 850, "оружие в руках");
        }

        NpcReactionKind kind;
        string reason;
        if (score >= 200)
        {
            kind = NpcReactionKind.Friendly;
            reason = "высокая репутация";
        }
        else if (score >= 50)
        {
            kind = NpcReactionKind.Greeting;
            reason = "доброжелательный настрой";
        }
        else if (score > -80)
        {
            kind = profile.Archetype is NpcArchetype.Trader or NpcArchetype.Engineer or NpcArchetype.Courier or NpcArchetype.Medic
                ? NpcReactionKind.Businesslike
                : NpcReactionKind.Greeting;
            reason = "нейтральное знакомство";
        }
        else if (score > -250)
        {
            kind = NpcReactionKind.Wary;
            reason = "настороженность";
        }
        else if (score > -450)
        {
            kind = NpcReactionKind.Suspicious;
            reason = "подозрение";
        }
        else
        {
            kind = profile.Mood == NpcMood.Afraid ? NpcReactionKind.Fearful : NpcReactionKind.Hostile;
            reason = "стойкая неприязнь";
        }

        if (profile.Mood == NpcMood.Cheerful && kind == NpcReactionKind.Wary)
        {
            kind = NpcReactionKind.Greeting;
            reason = "весёлое настроение";
        }

        int intensity = Math.Clamp(50 + (Math.Abs(score) / 4), 50, 1000);
        return Create(kind, intensity, reason);
    }

    /// <summary>Возвращает тон реплики для типа реакции и настроения.</summary>
    /// <param name="kind">Тип реакции.</param>
    /// <param name="mood">Настроение NPC.</param>
    public static NpcDialogueTone ToneFor(NpcReactionKind kind, NpcMood mood) => kind switch
    {
        NpcReactionKind.Friendly => NpcDialogueTone.Warm,
        NpcReactionKind.Greeting => mood == NpcMood.Cheerful ? NpcDialogueTone.Warm : NpcDialogueTone.Neutral,
        NpcReactionKind.Businesslike => NpcDialogueTone.Dry,
        NpcReactionKind.Wary => NpcDialogueTone.Dry,
        NpcReactionKind.Suspicious => NpcDialogueTone.Dry,
        NpcReactionKind.Hostile => NpcDialogueTone.Aggressive,
        NpcReactionKind.Fearful => NpcDialogueTone.Fearful,
        NpcReactionKind.Awed => NpcDialogueTone.Reverent,
        NpcReactionKind.Mocking => NpcDialogueTone.Wry,
        NpcReactionKind.Grieving => NpcDialogueTone.Neutral,
        _ => NpcDialogueTone.Neutral,
    };

    private static NpcReaction Create(NpcReactionKind kind, int intensity, string reason)
    {
        // Тон уточняется вызывающим кодом через Mood; здесь используем нейтральное настроение по умолчанию.
        return new NpcReaction(kind, Math.Clamp(intensity, 50, 1000), ToneFor(kind, NpcMood.Calm), reason);
    }
}

/// <summary>Контекст генерации реплик NPC.</summary>
public sealed class NpcDialogueContext
{
    /// <summary>Имя игрока; пусто — «пилот».</summary>
    public string PlayerName { get; init; } = string.Empty;

    /// <summary>Событие мира/игрока.</summary>
    public NpcEventKind Event { get; init; } = NpcEventKind.FirstMeeting;

    /// <summary>Отношение к игроку −1000…+1000.</summary>
    public int PlayerStanding { get; init; }

    /// <summary>Уровень розыска игрока 0…6.</summary>
    public int PlayerWantedLevel { get; init; }

    /// <summary>Достал ли игрок оружие.</summary>
    public bool WeaponDrawn { get; init; }

    /// <summary>Отношение расы игрока к расе NPC −1000…+1000.</summary>
    public int RaceRelation { get; init; }

    /// <summary>Сколько реплик вернуть (клампится в 2…4).</summary>
    public int MaxLines { get; init; } = 4;
}

/// <summary>Одна реплика NPC с тоном и индексом слота.</summary>
public sealed class NpcDialogueLine
{
    /// <summary>Текст реплики (плейсхолдеры подставлены).</summary>
    public string Text { get; }

    /// <summary>Тон реплики.</summary>
    public NpcDialogueTone Tone { get; }

    /// <summary>Индекс слота (0 — приветствие, 1 — реакция, 2 — мнение, 3 — событие/убеждение).</summary>
    public int Slot { get; }

    internal NpcDialogueLine(string text, NpcDialogueTone tone, int slot)
    {
        Text = text;
        Tone = tone;
        Slot = slot;
    }
}

/// <summary>
/// Детерминированный селектор реплик NPC: 2–4 строки на архетип с учётом реакции, мнения и события.
/// </summary>
/// <remarks>
/// Все выборы — stateless-хеши от <see cref="NpcProfile.VoiceSeed"/> и <see cref="NpcProfile.NpcId"/>,
/// поэтому один и тот же профиль и контекст всегда дают одинаковый набор реплик.
/// </remarks>
public static class NpcDialogueSelector
{
    /// <summary>Минимальное число реплик.</summary>
    public const int MinLines = 2;

    /// <summary>Максимальное число реплик.</summary>
    public const int MaxLinesLimit = 4;

    private static readonly string[] FriendlyLines =
    {
        "Рад видеть вас, {player}. Правда, без лишних обещаний.",
        "Для вас, {player}, найдётся и место, и разговор.",
    };

    private static readonly string[] GreetingLines =
    {
        "Доброго цикла, {player}. Что привело в наши края?",
        "Здравствуйте, {player}. Здесь редко бывает тихо, пользуйтесь.",
        "Приветствую, {player}. Только не задерживайтесь в проходе.",
    };

    private static readonly string[] BusinesslikeLines =
    {
        "Говорите по делу, {player}. Время — тоже товар.",
        "Коротко: что нужно и сколько платите?",
    };

    private static readonly string[] WaryLines =
    {
        "Держите дистанцию, {player}. Я вас не знаю.",
        "Сначала представьтесь. Потом посмотрим.",
    };

    private static readonly string[] SuspiciousLines =
    {
        "Что-то вы нервничаете, {player}. Или мне кажется?",
        "Я запомнил ваш транспондер. На всякий случай.",
    };

    private static readonly string[] HostileLines =
    {
        "Уходите, {player}. Иначе разговор закончится плохо для вас.",
        "У вас есть ровно один шанс уйти по-хорошему.",
    };

    private static readonly string[] FearfulLines =
    {
        "Я не хочу проблем, {player}. Я просто здесь работаю.",
        "Пожалуйста, не надо. Я сделаю всё, что скажете.",
    };

    private static readonly string[] AwedLines =
    {
        "Такие, как вы, {player}, бывают раз в поколение. Или в отчёте.",
        "Я слышал о вас. Истории не врут хотя бы наполовину.",
    };

    private static readonly string[] GrievingLines =
    {
        "Сейчас не время для разговоров, {player}.",
        "Сначала переживём это. Потом поговорим.",
    };

    private static readonly string[] EventLines =
    {
        "{player}, вы слышали последние новости? Лучше бы не слышали.",
        "События в {settlement} не дают расслабиться даже по праздникам.",
        "Если {faction} снова что-то затевает, я первый об этом узнаю. Или последний.",
    };

    /// <summary>Подбирает 2–4 реплики NPC для контекста.</summary>
    /// <param name="profile">Профиль NPC.</param>
    /// <param name="context">Контекст: имя игрока, событие, розыск, отношение.</param>
    /// <returns>Список реплик от приветствия к убеждению/событию.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="profile"/> или <paramref name="context"/> равны <see langword="null"/>.</exception>
    public static IReadOnlyList<NpcDialogueLine> Select(NpcProfile profile, NpcDialogueContext context)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(context);
        var situation = new NpcSituation
        {
            PlayerStanding = context.PlayerStanding,
            PlayerWantedLevel = context.PlayerWantedLevel,
            WeaponDrawn = context.WeaponDrawn,
            Event = context.Event,
            RaceRelation = context.RaceRelation,
        };
        NpcReaction reaction = NpcReactionRules.Resolve(profile, situation);
        NpcDialogueTone reactionTone = NpcReactionRules.ToneFor(reaction.Kind, profile.Mood);
        int maxLines = Math.Clamp(context.MaxLines, MinLines, MaxLinesLimit);
        ulong root = profile.VoiceSeed == 0UL ? 1UL : profile.VoiceSeed;
        ulong key = profile.NpcId == 0UL ? profile.Seed : profile.NpcId;

        var lines = new List<NpcDialogueLine>(maxLines);

        // Слот 0: приветствие архетипа.
        IReadOnlyList<string> archetypeLines = NpcCatalog.GetArchetype(profile.Archetype).Lines;
        int greetingIndex = NpcSeeds.Range(
            NpcSeeds.For(root, NpcSeedPurpose.DialoguePick, key, (long)context.Event, 0),
            0,
            archetypeLines.Count);
        lines.Add(new NpcDialogueLine(
            NpcText.Format(archetypeLines[greetingIndex], profile, context.PlayerName),
            reactionTone,
            0));

        // Слот 1: реплика реакции.
        string[] reactionPool = ReactionPool(reaction.Kind);
        int reactionIndex = NpcSeeds.Range(
            NpcSeeds.For(root, NpcSeedPurpose.DialoguePick, key, (long)context.Event, 1),
            0,
            reactionPool.Length);
        lines.Add(new NpcDialogueLine(
            NpcText.Format(reactionPool[reactionIndex], profile, context.PlayerName),
            reactionTone,
            1));

        if (maxLines >= 3)
        {
            // Слот 2: самое яркое мнение о фракции.
            NpcPoliticalView? strongest = StrongestOpinion(profile);
            string opinionLine = strongest is null
                ? NpcText.Format("О {faction} у меня нет мнения. Пока.", profile, context.PlayerName)
                : string.Create(
                    System.Globalization.CultureInfo.InvariantCulture,
                    $"О {NpcText.FactionName(strongest.Faction)}: {NpcPoliticsModel.DescribeStance(strongest.Stance)}. {strongest.Reason}");
            lines.Add(new NpcDialogueLine(opinionLine, NpcPoliticsModel.StanceTone(strongest?.Stance), 2));
        }

        if (maxLines >= 4)
        {
            // Слот 3: убеждение (или событийная реплика для немирного события).
            string eventOrBelief;
            if (context.Event is NpcEventKind.Festival or NpcEventKind.Disaster or NpcEventKind.Blockade
                or NpcEventKind.Crime or NpcEventKind.PlayerFactionHero)
            {
                int eventIndex = NpcSeeds.Range(
                    NpcSeeds.For(root, NpcSeedPurpose.DialoguePick, key, (long)context.Event, 3),
                    0,
                    EventLines.Length);
                eventOrBelief = NpcText.Format(EventLines[eventIndex], profile, context.PlayerName);
            }
            else if (profile.Beliefs.Count > 0)
            {
                int beliefIndex = NpcSeeds.Range(
                    NpcSeeds.For(root, NpcSeedPurpose.DialoguePick, key, (long)context.Event, 3),
                    0,
                    profile.Beliefs.Count);
                eventOrBelief = NpcText.Format(profile.Beliefs[beliefIndex], profile, context.PlayerName);
            }
            else
            {
                eventOrBelief = NpcText.Format("Я не люблю лишних слов, {player}.", profile, context.PlayerName);
            }

            lines.Add(new NpcDialogueLine(eventOrBelief, NpcDialogueTone.Neutral, 3));
        }

        return lines;
    }

    private static string[] ReactionPool(NpcReactionKind kind) => kind switch
    {
        NpcReactionKind.Friendly => FriendlyLines,
        NpcReactionKind.Greeting => GreetingLines,
        NpcReactionKind.Businesslike => BusinesslikeLines,
        NpcReactionKind.Wary => WaryLines,
        NpcReactionKind.Suspicious => SuspiciousLines,
        NpcReactionKind.Hostile => HostileLines,
        NpcReactionKind.Fearful => FearfulLines,
        NpcReactionKind.Awed => AwedLines,
        NpcReactionKind.Grieving => GrievingLines,
        NpcReactionKind.Mocking => BusinesslikeLines,
        _ => GreetingLines,
    };

    private static NpcPoliticalView? StrongestOpinion(NpcProfile profile)
    {
        NpcPoliticalView? best = null;
        for (int i = 0; i < profile.Opinions.Count; i++)
        {
            NpcPoliticalView view = profile.Opinions[i];
            if (best is null || view.Intensity > best.Intensity)
            {
                best = view;
            }
        }

        return best;
    }
}
