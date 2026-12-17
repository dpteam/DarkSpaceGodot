using System;
using System.Collections.Generic;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.MarkovReasoning;

/// <summary>Участник разговора NPC друг с другом.</summary>
public sealed class ConversationParticipant
{
    /// <summary>Детерминированный идентификатор NPC.</summary>
    public ulong NpcId { get; set; }

    /// <summary>Контекст говорящего (раса, культура, вера, личность, язык).</summary>
    public MarkovSpeakerContext Context { get; set; } = new();

    /// <summary>Отношение участника к остальным −1000…+1000.</summary>
    public int RelationToOthers { get; set; }

    /// <summary>Есть ли у участника переводчик.</summary>
    public bool Translator { get; set; }

    /// <summary>Разговорчивость 0…1000 (влияет на очередь реплик).</summary>
    public int Talkativeness { get; set; } = 500;

    /// <summary>Нормализует участника и его контекст.</summary>
    public void Normalize()
    {
        Context ??= new MarkovSpeakerContext();
        Context.Normalize();
        RelationToOthers = Math.Clamp(RelationToOthers, -1000, 1000);
        Talkativeness = Math.Clamp(Talkativeness, 0, 1000);
    }

    /// <summary>Создаёт глубокую копию участника.</summary>
    public ConversationParticipant Clone() => new()
    {
        NpcId = NpcId,
        Context = Context.Clone(),
        RelationToOthers = RelationToOthers,
        Translator = Translator,
        Talkativeness = Talkativeness,
    };
}

/// <summary>Один фактор совместимости и его вклад в итоговый счёт.</summary>
/// <param name="Name">Название фактора (для отладки/журнала).</param>
/// <param name="Delta">Вклад в счёт (может быть отрицательным).</param>
public readonly record struct CompatibilityFactor(string Name, int Delta);

/// <summary>Результат оценки совместимости двух NPC.</summary>
public sealed class CompatibilityResult
{
    /// <summary>Создаёт результат совместимости.</summary>
    /// <param name="score">Итоговый счёт 0…1000.</param>
    /// <param name="understood">Понимают ли участники друг друга.</param>
    /// <param name="factors">Факторы, повлиявшие на счёт.</param>
    internal CompatibilityResult(int score, bool understood, List<CompatibilityFactor> factors)
    {
        Score = Math.Clamp(score, 0, 1000);
        Understood = understood;
        Factors = factors;
    }

    /// <summary>Итоговый счёт 0…1000.</summary>
    public int Score { get; }

    /// <summary>Есть ли общий язык без переводчика.</summary>
    public bool Understood { get; }

    /// <summary>Факторы совместимости в порядке применения.</summary>
    public IReadOnlyList<CompatibilityFactor> Factors { get; }

    /// <summary>Совместимы ли NPC для содержательного разговора (счёт ≥ 420).</summary>
    public bool IsCompatible => Score >= ConversationCompatibility.CompatibleThreshold;

    /// <summary>Есть ли риск конфликта (счёт &lt; 300).</summary>
    public bool IsConflict => Score < ConversationCompatibility.ConflictThreshold;
}

/// <summary>Детерминированная оценка совместимости NPC для разговора.</summary>
public static class ConversationCompatibility
{
    /// <summary>Порог содержательного разговора.</summary>
    public const int CompatibleThreshold = 420;

    /// <summary>Порог риска конфликта.</summary>
    public const int ConflictThreshold = 300;

    /// <summary>Проверяет, есть ли у участников общий язык или переводчик.</summary>
    /// <param name="a">Первый участник.</param>
    /// <param name="b">Второй участник.</param>
    public static bool SharesLanguage(ConversationParticipant a, ConversationParticipant b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        if (a.Context.LanguageId == b.Context.LanguageId)
        {
            return true;
        }

        return string.Equals(a.Context.LanguageTag, b.Context.LanguageTag, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Вычисляет совместимость пары: язык, раса, вера, фракция, отношения, настроение,
    /// архетипы и разговорчивость.
    /// </summary>
    /// <param name="a">Первый участник.</param>
    /// <param name="b">Второй участник.</param>
    /// <exception cref="ArgumentNullException">Если участник равен <see langword="null"/>.</exception>
    public static CompatibilityResult Compute(ConversationParticipant a, ConversationParticipant b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        a.Normalize();
        b.Normalize();

        var factors = new List<CompatibilityFactor>(10);
        int score = 500;

        void Add(string name, int delta)
        {
            if (delta == 0)
            {
                return;
            }

            score += delta;
            factors.Add(new CompatibilityFactor(name, delta));
        }

        bool shares = SharesLanguage(a, b);
        bool translator = a.Translator || b.Translator;
        bool understood = shares;
        if (shares)
        {
            Add("общий язык", 80);
        }
        else if (translator)
        {
            Add("через переводчик", -50);
        }
        else
        {
            Add("нет общего языка", -300);
        }

        if (a.Context.RaceIndex == b.Context.RaceIndex)
        {
            Add("одна раса", 60);
        }
        else
        {
            int xenophobia = (a.Context.Traits.Get(NpcTrait.Xenophobia) + b.Context.Traits.Get(NpcTrait.Xenophobia)) / 2;
            Add("чужая раса", -(30 + (xenophobia / 4)));
        }

        if (a.Context.ReligionId == b.Context.ReligionId)
        {
            if (a.Context.ReligionId > 0)
            {
                Add("общая вера", 70);
            }
        }
        else if (a.Context.ReligionId > 0 && b.Context.ReligionId > 0)
        {
            Add("разная вера", -50);
        }

        if (a.Context.Faction == b.Context.Faction)
        {
            Add("одна фракция", 100);
        }
        else if ((a.Context.Faction is FactionId.EmpireOfDawn or FactionId.RustRaiders)
            && (b.Context.Faction is FactionId.EmpireOfDawn or FactionId.RustRaiders))
        {
            Add("старая вражда фракций", -140);
        }

        int relation = Math.Clamp((a.RelationToOthers + b.RelationToOthers) / 2, -1000, 1000);
        Add("личные отношения", relation / 5);

        Add("настроения", MoodDelta(a.Context.Mood, b.Context.Mood));
        Add("архетипы", ArchetypeDelta(a.Context.Archetype, b.Context.Archetype));
        int talk = ((a.Talkativeness + b.Talkativeness) / 10) - 100;
        Add("разговорчивость", talk);

        return new CompatibilityResult(score, understood, factors);
    }

    /// <summary>Вклад пары настроений в совместимость.</summary>
    /// <param name="a">Настроение первого.</param>
    /// <param name="b">Настроение второго.</param>
    public static int MoodDelta(NpcMood a, NpcMood b)
    {
        if (a == b)
        {
            return a switch
            {
                NpcMood.Cheerful => 60,
                NpcMood.Calm => 20,
                NpcMood.Angry => 20,
                NpcMood.Hopeful => 40,
                NpcMood.Tired => 10,
                _ => 0,
            };
        }

        if ((a == NpcMood.Cheerful && b == NpcMood.Grieving) || (a == NpcMood.Grieving && b == NpcMood.Cheerful))
        {
            return -80;
        }

        if ((a == NpcMood.Afraid && b == NpcMood.Angry) || (a == NpcMood.Angry && b == NpcMood.Afraid))
        {
            return -90;
        }

        if ((a == NpcMood.Afraid && b == NpcMood.Afraid) || (a == NpcMood.Grieving && b == NpcMood.Grieving))
        {
            return 30;
        }

        return -10;
    }

    /// <summary>Вклад пары архетипов в совместимость.</summary>
    /// <param name="a">Архетип первого.</param>
    /// <param name="b">Архетип второго.</param>
    public static int ArchetypeDelta(NpcArchetype a, NpcArchetype b)
    {
        if (a == b)
        {
            return a is NpcArchetype.Guard or NpcArchetype.Pirate ? -20 : 20;
        }

        if ((a == NpcArchetype.Guard && b == NpcArchetype.Pirate)
            || (a == NpcArchetype.Pirate && b == NpcArchetype.Guard))
        {
            return -160;
        }

        if (a == NpcArchetype.Barkeep || b == NpcArchetype.Barkeep)
        {
            return 40;
        }

        if ((a == NpcArchetype.Priest && b == NpcArchetype.Pilgrim)
            || (a == NpcArchetype.Pilgrim && b == NpcArchetype.Priest))
        {
            return 50;
        }

        if (a == NpcArchetype.Trader && b == NpcArchetype.Trader)
        {
            return -30;
        }

        if ((a == NpcArchetype.Medic && b == NpcArchetype.Colonist)
            || (a == NpcArchetype.Colonist && b == NpcArchetype.Medic))
        {
            return 40;
        }

        return 0;
    }
}

/// <summary>Правила генерации разговора NPC.</summary>
public sealed class ConversationRules
{
    /// <summary>Минимальное число реплик.</summary>
    public int MinTurns { get; set; } = 2;

    /// <summary>Максимальное число реплик.</summary>
    public int MaxTurns { get; set; } = 6;

    /// <summary>Максимум слов в одной реплике.</summary>
    public int MaxTurnWords { get; set; } = 12;

    /// <summary>Минимальный счёт совместимости для разговора.</summary>
    public int MinCompatibility { get; set; } = ConversationCompatibility.ConflictThreshold;

    /// <summary>Разрешать конфликтные исходы.</summary>
    public bool AllowConflict { get; set; } = true;

    /// <summary>Создаёт правила по умолчанию.</summary>
    public static ConversationRules Default => new();

    /// <summary>Приводит правила в допустимые диапазоны.</summary>
    public void Normalize()
    {
        MinTurns = Math.Clamp(MinTurns, 2, 8);
        MaxTurns = Math.Clamp(MaxTurns, MinTurns, 12);
        MaxTurnWords = Math.Clamp(MaxTurnWords, 4, 24);
        MinCompatibility = Math.Clamp(MinCompatibility, 0, 1000);
    }
}

/// <summary>Запрос на разговор NPC друг с другом.</summary>
public sealed class ConversationRequest
{
    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Игровая секунда начала разговора.</summary>
    public long Second { get; set; }

    /// <summary>Сид разговора; 0 — вывести из участников и секунды.</summary>
    public ulong Seed { get; set; }

    /// <summary>Место разговора.</summary>
    public SpeechPlaceKind Place { get; set; } = SpeechPlaceKind.StationHub;

    /// <summary>Желаемая тема; <see langword="null"/> — выбрать по месту/совместимости.</summary>
    public ConversationTopic? Topic { get; set; }

    /// <summary>Участники (не меньше двух).</summary>
    public List<ConversationParticipant> Participants { get; set; } = new();

    /// <summary>Максимум реплик (клампится правилами).</summary>
    public int MaxTurns { get; set; } = 6;

    /// <summary>Разрешать конфликтный исход.</summary>
    public bool ConflictAllowed { get; set; } = true;
}

/// <summary>Реплика в разговоре.</summary>
public sealed class ConversationTurn
{
    /// <summary>Индекс говорящего в списке участников.</summary>
    public int SpeakerIndex { get; set; }

    /// <summary>Идентификатор говорящего.</summary>
    public ulong SpeakerId { get; set; }

    /// <summary>Текст реплики.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Перевод (если есть переводчик), иначе <see langword="null"/>.</summary>
    public string? Translation { get; set; }

    /// <summary>Тип мысли, по которому построена реплика.</summary>
    public MarkovThoughtKind Kind { get; set; }

    /// <summary>Тон реплики.</summary>
    public MarkovTone Tone { get; set; }

    /// <summary>Оценка качества 0…1000.</summary>
    public int Quality { get; set; }

    /// <summary>Число слов.</summary>
    public int Words { get; set; }

    /// <summary>Задержка перед репликой, секунд.</summary>
    public int DelaySeconds { get; set; }

    /// <summary>Понимают ли реплику остальные участники.</summary>
    public bool Understood { get; set; }

    /// <summary>Тег языка оригинала.</summary>
    public string LanguageTag { get; set; } = "ru";
}

/// <summary>Эффект разговора как данные для мира/A-Life.</summary>
public sealed class ConversationEffect
{
    /// <summary>Вид эффекта.</summary>
    public ConversationEffectKind Kind { get; set; }

    /// <summary>Магнитуда −1000…+1000 (знак зависит от эффекта).</summary>
    public int Magnitude { get; set; }

    /// <summary>Источник эффекта (NPC).</summary>
    public ulong SourceId { get; set; }

    /// <summary>Цель эффекта (NPC; 0 — все/мир).</summary>
    public ulong TargetId { get; set; }

    /// <summary>Тег темы/слуха.</summary>
    public string TopicTag { get; set; } = string.Empty;
}

/// <summary>Результат разговора NPC: реплики, тема, тон, совместимость и эффекты.</summary>
public sealed class ConversationResult
{
    /// <summary>Сид разговора.</summary>
    public ulong Seed { get; set; }

    /// <summary>Игровая секунда начала.</summary>
    public long Second { get; set; }

    /// <summary>Место разговора.</summary>
    public SpeechPlaceKind Place { get; set; }

    /// <summary>Тема разговора.</summary>
    public ConversationTopic Topic { get; set; }

    /// <summary>Общий тон разговора.</summary>
    public MarkovTone Tone { get; set; }

    /// <summary>Итог разговора.</summary>
    public ConversationOutcome Outcome { get; set; }

    /// <summary>Минимальная совместимость пары участников 0…1000.</summary>
    public int Compatibility { get; set; }

    /// <summary>Длительность разговора, секунд.</summary>
    public int DurationSeconds { get; set; }

    /// <summary>Понимают ли участники друг друга (язык/переводчик).</summary>
    public bool Understood { get; set; }

    /// <summary>Реплики по порядку.</summary>
    public List<ConversationTurn> Turns { get; set; } = new();

    /// <summary>Эффекты разговора.</summary>
    public List<ConversationEffect> Effects { get; set; } = new();
}

/// <summary>
/// Генератор разговора двух и более NPC: тема, совместимость, очередь реплик, эффекты.
/// </summary>
/// <remarks>
/// <para>
/// Разговор — чистая детерминированная функция от <c>(worldSeed, участники, секунда, seed)</c>
/// и заранее построенных корпусов. Модуль не меняет отношения, настроение или мир: он отдаёт
/// <see cref="ConversationEffect"/> как данные для будущей интеграции с A-Life и СМИ.
/// </para>
/// <para>
/// Понимание речи: общий язык или переводчик у любого участника. Без общего языка и без
/// переводчика разговор остаётся коротким, реплики помечаются <see cref="ConversationTurn.Understood"/>
/// = false, а перевод отсутствует.
/// </para>
/// </remarks>
public static class NpcConversation
{
    /// <summary>Запускает разговор и возвращает его результат.</summary>
    /// <param name="request">Запрос разговора.</param>
    /// <param name="libraries">Корпуса участников (по индексу участника).</param>
    /// <param name="rules">Правила; <see langword="null"/> — по умолчанию.</param>
    /// <exception cref="ArgumentNullException">Если запрос, корпуса или участник равны <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если участников меньше двух или корпусов меньше, чем участников.</exception>
    public static ConversationResult Run(
        ConversationRequest request,
        IReadOnlyList<MarkovCorpusLibrary> libraries,
        ConversationRules? rules = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(libraries);
        if (request.Participants is null || request.Participants.Count < 2)
        {
            throw new ArgumentException("Для разговора нужно не меньше двух участников.", nameof(request));
        }

        if (libraries.Count < request.Participants.Count)
        {
            throw new ArgumentException("Корпусов меньше, чем участников разговора.", nameof(libraries));
        }

        ConversationRules safeRules = rules ?? ConversationRules.Default;
        safeRules.Normalize();
        for (int i = 0; i < request.Participants.Count; i++)
        {
            ConversationParticipant? participant = request.Participants[i];
            if (participant is null)
            {
                throw new ArgumentException("Участник разговора не может быть null.", nameof(request));
            }

            participant.Normalize();
        }

        int compatibility = ComputeGroupCompatibility(request.Participants, out bool understood);
        bool translatorAvailable = false;
        for (int i = 0; i < request.Participants.Count; i++)
        {
            translatorAvailable |= request.Participants[i].Translator;
        }

        bool comprehended = understood || translatorAvailable;
        bool conflictAllowed = request.ConflictAllowed && safeRules.AllowConflict;
        if (!conflictAllowed)
        {
            compatibility = Math.Max(compatibility, ConversationCompatibility.ConflictThreshold);
        }

        ulong participantKey = 0UL;
        for (int i = 0; i < request.Participants.Count; i++)
        {
            participantKey = MarkovSeeds.Pair(participantKey, request.Participants[i].NpcId);
        }

        ulong seed = request.Seed != 0UL
            ? request.Seed
            : MarkovSeeds.For(
                MarkovSeeds.Root(request.WorldSeed),
                MarkovSeedPurpose.Conversation,
                participantKey,
                request.Second,
                (int)request.Place);

        var random = new DeterministicRandom(seed);
        ConversationTopic topic = PickTopic(request, compatibility, random);
        int maxTurns = Math.Clamp(request.MaxTurns, safeRules.MinTurns, safeRules.MaxTurns);
        int turnCount = safeRules.MinTurns + random.NextInt(maxTurns - safeRules.MinTurns + 1);
        if (compatibility < ConversationCompatibility.ConflictThreshold)
        {
            turnCount = Math.Min(turnCount, safeRules.MinTurns + 1);
        }

        if (!comprehended)
        {
            turnCount = Math.Min(turnCount, safeRules.MinTurns);
        }

        ConversationOutcome outcome = ResolveOutcome(topic, compatibility, comprehended, request.Participants, conflictAllowed);
        var result = new ConversationResult
        {
            Seed = seed,
            Second = request.Second,
            Place = request.Place,
            Topic = topic,
            Outcome = outcome,
            Tone = ResolveTone(outcome),
            Compatibility = compatibility,
            Understood = understood,
        };

        var memories = new ThoughtMemory[request.Participants.Count];
        var generators = new ThoughtGenerator[request.Participants.Count];
        for (int i = 0; i < request.Participants.Count; i++)
        {
            memories[i] = new ThoughtMemory { OwnerId = request.Participants[i].NpcId };
            generators[i] = new ThoughtGenerator(libraries[i], memories[i]);
        }

        int previousSpeaker = -1;
        for (int turnIndex = 0; turnIndex < turnCount; turnIndex++)
        {
            int speaker = PickSpeaker(request.Participants, previousSpeaker, seed, turnIndex);
            ConversationParticipant participant = request.Participants[speaker];
            ulong turnSeed = MarkovSeeds.For(
                MarkovSeeds.Root(request.WorldSeed),
                MarkovSeedPurpose.SpeakerPick,
                seed,
                request.Second,
                turnIndex);
            var turnRandom = new DeterministicRandom(turnSeed);
            MarkovThought thought = generators[speaker].Think(new MarkovThoughtRequest
            {
                Speaker = participant.Context,
                Kind = MarkovLexicon.ThoughtKindFor(topic),
                Second = request.Second + (turnIndex * 4L),
                RelationToListener = participant.RelationToOthers,
                MaxWords = safeRules.MaxTurnWords,
                ChainOrder = 2 + (turnIndex % 2),
                Seed = turnSeed,
            });

            bool turnUnderstood = comprehended;
            string? translation = null;
            if (!understood && translatorAvailable)
            {
                translation = thought.Text;
                turnUnderstood = true;
            }

            result.Turns.Add(new ConversationTurn
            {
                SpeakerIndex = speaker,
                SpeakerId = participant.NpcId,
                Text = thought.Text,
                Translation = translation,
                Kind = thought.Kind,
                Tone = thought.Tone,
                Quality = thought.Quality,
                Words = thought.WordCount,
                DelaySeconds = 1 + turnRandom.NextInt(3),
                Understood = turnUnderstood,
                LanguageTag = participant.Context.LanguageTag,
            });
            previousSpeaker = speaker;
        }

        result.DurationSeconds = result.Turns.Count * 5;
        BuildEffects(result, request, compatibility, comprehended);
        return result;
    }

    /// <summary>Вычисляет минимальную совместимость по всем парам участников.</summary>
    /// <param name="participants">Участники.</param>
    /// <param name="understood">Понимают ли все участники друг друга.</param>
    private static int ComputeGroupCompatibility(
        IReadOnlyList<ConversationParticipant> participants,
        out bool understood)
    {
        int worst = 1000;
        understood = true;
        for (int a = 0; a < participants.Count; a++)
        {
            for (int b = a + 1; b < participants.Count; b++)
            {
                CompatibilityResult pair = ConversationCompatibility.Compute(participants[a], participants[b]);
                worst = Math.Min(worst, pair.Score);
                understood &= pair.Understood;
            }
        }

        return worst;
    }

    /// <summary>Выбирает тему разговора по месту, совместимости и участникам.</summary>
    /// <param name="request">Запрос.</param>
    /// <param name="compatibility">Совместимость пары.</param>
    /// <param name="random">Детерминированный ГПСЧ.</param>
    private static ConversationTopic PickTopic(
        ConversationRequest request,
        int compatibility,
        DeterministicRandom random)
    {
        if (request.Topic.HasValue && Enum.IsDefined(request.Topic.Value))
        {
            return request.Topic.Value;
        }

        var candidates = new List<(ConversationTopic Topic, int Weight)>(10);
        AddTopic(candidates, ConversationTopic.SmallTalk, 100);
        switch (request.Place)
        {
            case SpeechPlaceKind.Bar:
                AddTopic(candidates, ConversationTopic.Gossip, 140);
                AddTopic(candidates, ConversationTopic.Love, 60);
                break;
            case SpeechPlaceKind.Market:
                AddTopic(candidates, ConversationTopic.Trade, 160);
                AddTopic(candidates, ConversationTopic.News, 80);
                break;
            case SpeechPlaceKind.Temple:
                AddTopic(candidates, ConversationTopic.Faith, 180);
                AddTopic(candidates, ConversationTopic.Philosophy, 80);
                break;
            case SpeechPlaceKind.Dock:
                AddTopic(candidates, ConversationTopic.Ship, 140);
                AddTopic(candidates, ConversationTopic.Work, 100);
                break;
            case SpeechPlaceKind.ShipInterior:
                AddTopic(candidates, ConversationTopic.Work, 120);
                AddTopic(candidates, ConversationTopic.Fear, 70);
                break;
            case SpeechPlaceKind.Surface:
                AddTopic(candidates, ConversationTopic.Weather, 120);
                AddTopic(candidates, ConversationTopic.Fear, 70);
                break;
            case SpeechPlaceKind.Street:
                AddTopic(candidates, ConversationTopic.Rumor, 110);
                AddTopic(candidates, ConversationTopic.News, 90);
                break;
            default:
                AddTopic(candidates, ConversationTopic.News, 100);
                AddTopic(candidates, ConversationTopic.Rumor, 90);
                break;
        }

        bool hasFaith = false;
        bool hasNews = false;
        bool hasTrade = false;
        for (int i = 0; i < request.Participants.Count; i++)
        {
            MarkovSpeakerContext context = request.Participants[i].Context;
            hasFaith |= context.ReligionId > 0 || context.Traits.Get(NpcTrait.Piety) >= 60;
            hasNews |= context.Archetype is NpcArchetype.Courier or NpcArchetype.Barkeep or NpcArchetype.Scientist;
            hasTrade |= context.Archetype == NpcArchetype.Trader;
        }

        if (hasFaith)
        {
            AddTopic(candidates, ConversationTopic.Faith, 90);
        }

        if (hasNews)
        {
            AddTopic(candidates, ConversationTopic.News, 80);
        }

        if (hasTrade)
        {
            AddTopic(candidates, ConversationTopic.Trade, 90);
        }

        if (compatibility < ConversationCompatibility.ConflictThreshold)
        {
            AddTopic(candidates, ConversationTopic.Politics, 120);
            AddTopic(candidates, ConversationTopic.War, 100);
        }
        else if (compatibility >= 700)
        {
            AddTopic(candidates, ConversationTopic.Family, 60);
            AddTopic(candidates, ConversationTopic.Philosophy, 50);
        }

        int total = 0;
        for (int i = 0; i < candidates.Count; i++)
        {
            total += candidates[i].Weight;
        }

        int roll = random.NextInt(total);
        int cumulative = 0;
        for (int i = 0; i < candidates.Count; i++)
        {
            cumulative += candidates[i].Weight;
            if (roll < cumulative)
            {
                return candidates[i].Topic;
            }
        }

        return ConversationTopic.SmallTalk;
    }

    private static void AddTopic(List<(ConversationTopic Topic, int Weight)> candidates, ConversationTopic topic, int weight)
    {
        for (int i = 0; i < candidates.Count; i++)
        {
            if (candidates[i].Topic == topic)
            {
                candidates[i] = (topic, candidates[i].Weight + weight);
                return;
            }
        }

        candidates.Add((topic, weight));
    }

    private static int PickSpeaker(
        IReadOnlyList<ConversationParticipant> participants,
        int previousSpeaker,
        ulong seed,
        int turnIndex)
    {
        if (participants.Count == 2)
        {
            return previousSpeaker == 0 ? 1 : 0;
        }

        ulong hash = MarkovSeeds.For(seed, MarkovSeedPurpose.SpeakerPick, (ulong)turnIndex, turnIndex, 0);
        int total = 0;
        for (int i = 0; i < participants.Count; i++)
        {
            if (i == previousSpeaker)
            {
                continue;
            }

            total += 50 + participants[i].Talkativeness;
        }

        if (total <= 0)
        {
            return 0;
        }

        int roll = MarkovSeeds.Range(hash, 0, total);
        int cumulative = 0;
        for (int i = 0; i < participants.Count; i++)
        {
            if (i == previousSpeaker)
            {
                continue;
            }

            cumulative += 50 + participants[i].Talkativeness;
            if (roll < cumulative)
            {
                return i;
            }
        }

        return participants.Count - 1;
    }

    private static ConversationOutcome ResolveOutcome(
        ConversationTopic topic,
        int compatibility,
        bool understood,
        IReadOnlyList<ConversationParticipant> participants,
        bool conflictAllowed)
    {
        if (!understood)
        {
            return ConversationOutcome.Awkward;
        }

        if (conflictAllowed && compatibility < ConversationCompatibility.ConflictThreshold)
        {
            return compatibility < 180 ? ConversationOutcome.Hostile : ConversationOutcome.Tense;
        }

        if (topic == ConversationTopic.Love
            && compatibility >= 650
            && participants.Count >= 2
            && participants[0].RelationToOthers >= 300
            && participants[1].RelationToOthers >= 300)
        {
            return ConversationOutcome.Romantic;
        }

        if (topic == ConversationTopic.Trade && compatibility >= 520)
        {
            return ConversationOutcome.TradeAgreed;
        }

        if (compatibility >= 700)
        {
            return ConversationOutcome.Friendly;
        }

        if (compatibility >= 520)
        {
            return topic is ConversationTopic.News or ConversationTopic.Rumor or ConversationTopic.Faith
                ? ConversationOutcome.Informative
                : ConversationOutcome.Friendly;
        }

        return compatibility >= ConversationCompatibility.CompatibleThreshold
            ? ConversationOutcome.Neutral
            : ConversationOutcome.Tense;
    }

    private static MarkovTone ResolveTone(ConversationOutcome outcome) => outcome switch
    {
        ConversationOutcome.Hostile => MarkovTone.Aggressive,
        ConversationOutcome.Tense => MarkovTone.Dry,
        ConversationOutcome.Romantic => MarkovTone.Tender,
        ConversationOutcome.Friendly => MarkovTone.Warm,
        ConversationOutcome.Awkward => MarkovTone.Wry,
        ConversationOutcome.Informative => MarkovTone.Dry,
        _ => MarkovTone.Neutral,
    };

    private static void BuildEffects(
        ConversationResult result,
        ConversationRequest request,
        int compatibility,
        bool understood)
    {
        string tag = result.Topic.ToString();
        int participants = request.Participants.Count;
        for (int i = 0; i < participants; i++)
        {
            ConversationParticipant participant = request.Participants[i];
            int relationDelta = (compatibility - 500) / 5;
            if (relationDelta != 0)
            {
                result.Effects.Add(new ConversationEffect
                {
                    Kind = ConversationEffectKind.RelationShift,
                    Magnitude = Math.Clamp(relationDelta, -200, 200),
                    SourceId = participant.NpcId,
                    TargetId = 0UL,
                    TopicTag = tag,
                });
            }

            if (compatibility < 300)
            {
                result.Effects.Add(new ConversationEffect
                {
                    Kind = ConversationEffectKind.MoodShift,
                    Magnitude = -Math.Clamp(300 - compatibility, 50, 300),
                    SourceId = participant.NpcId,
                    TargetId = participant.NpcId,
                    TopicTag = tag,
                });
            }
            else if (compatibility >= 700)
            {
                result.Effects.Add(new ConversationEffect
                {
                    Kind = ConversationEffectKind.MoodShift,
                    Magnitude = Math.Clamp(compatibility - 600, 50, 300),
                    SourceId = participant.NpcId,
                    TargetId = participant.NpcId,
                    TopicTag = tag,
                });
            }
        }

        if (result.Topic is ConversationTopic.Rumor or ConversationTopic.Gossip)
        {
            result.Effects.Add(new ConversationEffect
            {
                Kind = ConversationEffectKind.RumorSpread,
                Magnitude = Math.Clamp(compatibility, 100, 1000),
                SourceId = request.Participants[0].NpcId,
                TargetId = 0UL,
                TopicTag = tag,
            });
        }

        if (result.Topic is ConversationTopic.News or ConversationTopic.Rumor)
        {
            result.Effects.Add(new ConversationEffect
            {
                Kind = ConversationEffectKind.NewsShare,
                Magnitude = understood ? 700 : 200,
                SourceId = request.Participants[0].NpcId,
                TargetId = 0UL,
                TopicTag = tag,
            });
            result.Effects.Add(new ConversationEffect
            {
                Kind = ConversationEffectKind.ALifeSignal,
                Magnitude = Math.Clamp(compatibility, 100, 1000),
                SourceId = request.Participants[0].NpcId,
                TargetId = 0UL,
                TopicTag = tag,
            });
        }

        if (result.Topic == ConversationTopic.Trade && compatibility >= 520)
        {
            result.Effects.Add(new ConversationEffect
            {
                Kind = ConversationEffectKind.TradeIntent,
                Magnitude = Math.Clamp(compatibility, 100, 1000),
                SourceId = request.Participants[0].NpcId,
                TargetId = participants > 1 ? request.Participants[1].NpcId : 0UL,
                TopicTag = tag,
            });
        }

        if (result.Outcome is ConversationOutcome.Hostile or ConversationOutcome.Tense)
        {
            result.Effects.Add(new ConversationEffect
            {
                Kind = ConversationEffectKind.ConflictRisk,
                Magnitude = Math.Clamp(1000 - compatibility, 100, 1000),
                SourceId = request.Participants[0].NpcId,
                TargetId = participants > 1 ? request.Participants[1].NpcId : 0UL,
                TopicTag = tag,
            });
        }

        if ((result.Topic is ConversationTopic.Faith or ConversationTopic.Philosophy) && compatibility >= 520)
        {
            result.Effects.Add(new ConversationEffect
            {
                Kind = ConversationEffectKind.TrustShift,
                Magnitude = Math.Clamp(compatibility / 2, 50, 500),
                SourceId = request.Participants[0].NpcId,
                TargetId = participants > 1 ? request.Participants[1].NpcId : 0UL,
                TopicTag = tag,
            });
        }
    }
}