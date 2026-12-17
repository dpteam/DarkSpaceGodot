using System;
using System.Collections.Generic;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.MarkovReasoning;

/// <summary>Одна фраза корпуса: текст, вес и происхождение.</summary>
/// <remarks>
/// Вес влияет только на порядок вытеснения при переполнении корпуса, а не на цепь Маркова:
/// цепь учится на текстах, поэтому детерминизм не зависит от весов.
/// </remarks>
public sealed class MarkovPhrase
{
    /// <summary>Текст фразы (нормализованный, с завершающей пунктуацией).</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Вес/важность фразы 1…1000 (для вытеснения при переполнении).</summary>
    public int Weight { get; set; } = 100;

    /// <summary>Игровая секунда добавления.</summary>
    public long AddedSecond { get; set; }

    /// <summary>Происхождение фразы.</summary>
    public MarkovOrigin Origin { get; set; } = MarkovOrigin.Seed;

    /// <summary>Сид, которым фраза была сгенерирована.</summary>
    public ulong Seed { get; set; }

    /// <summary>Создаёт глубокую копию фразы.</summary>
    public MarkovPhrase Clone() => new()
    {
        Text = Text,
        Weight = Weight,
        AddedSecond = AddedSecond,
        Origin = Origin,
        Seed = Seed,
    };

    /// <summary>Нормализует текст, вес и перечисление.</summary>
    /// <param name="maxLength">Максимальная длина текста.</param>
    public void Normalize(int maxLength = MarkovText.MaxPhraseLength)
    {
        Text = MarkovText.Limit(Text, Math.Max(4, maxLength));
        Weight = Math.Clamp(Weight, 1, 1000);
        if (!Enum.IsDefined(Origin))
        {
            Origin = MarkovOrigin.Seed;
        }
    }
}

/// <summary>Лимиты генерации и эволюции корпусов (защита от разрастания и спама).</summary>
public sealed class MarkovCorpusLimits
{
    /// <summary>Минимальное число фраз в корпусе (для сглаживания цепи).</summary>
    public int MinPhrasesPerKind { get; set; } = 4;

    /// <summary>Максимальное число фраз в одном корпусе.</summary>
    public int MaxPhrasesPerKind { get; set; } = 24;

    /// <summary>Максимальное число типов корпусов у одного говорящего.</summary>
    public int MaxKinds { get; set; } = 12;

    /// <summary>Максимальная длина одной фразы, символов.</summary>
    public int MaxPhraseLength { get; set; } = MarkovText.MaxPhraseLength;

    /// <summary>Создаёт лимиты по умолчанию.</summary>
    public static MarkovCorpusLimits Default => new();

    /// <summary>Приводит лимиты в допустимые диапазоны.</summary>
    public void Normalize()
    {
        MinPhrasesPerKind = Math.Clamp(MinPhrasesPerKind, 2, 16);
        MaxPhrasesPerKind = Math.Clamp(MaxPhrasesPerKind, MinPhrasesPerKind, 96);
        MaxKinds = Math.Clamp(MaxKinds, 1, 20);
        MaxPhraseLength = Math.Clamp(MaxPhraseLength, 24, MarkovText.MaxPhraseLength);
    }
}

/// <summary>Корпус одного типа мыслей: фразы, стиль, поколение и лимиты.</summary>
/// <remarks>
/// Корпус — данные. Он не генерирует сам: <see cref="MarkovCorpusLibrary"/> строит корпуса
/// детерминированно, а <see cref="MarkovChain"/> учится на их текстах.
/// </remarks>
public sealed class MarkovCorpus
{
    /// <summary>Тип мыслей корпуса.</summary>
    public MarkovThoughtKind Kind { get; set; }

    /// <summary>Стиль корпуса.</summary>
    public MarkovCorpusStyle Style { get; set; } = MarkovCorpusStyle.Plain;

    /// <summary>Поколение корпуса: увеличивается при обучении/мутациях.</summary>
    public int Generation { get; set; }

    /// <summary>Секунда последнего изменения.</summary>
    public long LastUpdateSecond { get; set; }

    /// <summary>Фразы корпуса в порядке добавления.</summary>
    public List<MarkovPhrase> Phrases { get; set; } = new();

    /// <summary>Число фраз в корпусе.</summary>
    public int Count => Phrases.Count;

    /// <summary>
    /// Добавляет фразу, если она не пустая, содержит буквы и ещё не встречалась.
    /// </summary>
    /// <param name="text">Текст фразы.</param>
    /// <param name="second">Игровая секунда добавления.</param>
    /// <param name="origin">Происхождение.</param>
    /// <param name="weight">Вес 1…1000.</param>
    /// <param name="seed">Сид генерации фразы.</param>
    /// <param name="maxLength">Максимальная длина текста.</param>
    /// <returns>Добавленная фраза или <see langword="null"/>, если фраза отклонена.</returns>
    public MarkovPhrase? AddPhrase(
        string? text,
        long second,
        MarkovOrigin origin,
        int weight = 100,
        ulong seed = 0UL,
        int maxLength = MarkovText.MaxPhraseLength)
    {
        string normalized = MarkovText.Finish(MarkovText.Limit(text, maxLength));
        if (normalized.Length < 3 || !MarkovText.HasLetters(normalized))
        {
            return null;
        }

        string key = MarkovText.Key(normalized);
        if (key.Length == 0 || ContainsKey(key))
        {
            return null;
        }

        var phrase = new MarkovPhrase
        {
            Text = normalized,
            Weight = Math.Clamp(weight, 1, 1000),
            AddedSecond = second,
            Origin = Enum.IsDefined(origin) ? origin : MarkovOrigin.Seed,
            Seed = seed,
        };
        Phrases.Add(phrase);
        Generation++;
        if (second > LastUpdateSecond)
        {
            LastUpdateSecond = second;
        }

        return phrase;
    }

    /// <summary>Проверяет, есть ли в корпусе фраза с таким ключом сравнения.</summary>
    /// <param name="key">Ключ <see cref="MarkovText.Key(string)"/>.</param>
    public bool ContainsKey(string key)
    {
        for (int i = 0; i < Phrases.Count; i++)
        {
            if (string.Equals(MarkovText.Key(Phrases[i].Text), key, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Находит фразу по ключу или <see langword="null"/>.</summary>
    /// <param name="key">Ключ <see cref="MarkovText.Key(string)"/>.</param>
    public MarkovPhrase? FindByKey(string key)
    {
        for (int i = 0; i < Phrases.Count; i++)
        {
            if (string.Equals(MarkovText.Key(Phrases[i].Text), key, StringComparison.Ordinal))
            {
                return Phrases[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Вытесняет слабейшие фразы, пока корпус не влезет в лимит.
    /// </summary>
    /// <param name="maxPhrases">Максимальное число фраз (не меньше 2).</param>
    /// <param name="minKeep">Минимум, который не вытесняется (не больше лимита).</param>
    public void Trim(int maxPhrases = 24, int minKeep = 2)
    {
        int limit = Math.Max(2, maxPhrases);
        while (Phrases.Count > limit)
        {
            int weakest = FindWeakest();
            if (weakest < 0)
            {
                break;
            }

            Phrases.RemoveAt(weakest);
            Generation++;
        }
    }

    /// <summary>Строит цепь Маркова по фразам корпуса.</summary>
    /// <param name="order">Порядок цепи 1…3.</param>
    /// <param name="smoothingWeight">Сглаживание (0 — без виртуальных переходов).</param>
    public MarkovChain BuildChain(int order = 2, int smoothingWeight = 0)
    {
        var texts = new string[Phrases.Count];
        for (int i = 0; i < Phrases.Count; i++)
        {
            texts[i] = Phrases[i].Text;
        }

        return MarkovChain.Build(texts, order, smoothingWeight);
    }

    /// <summary>Создаёт глубокую копию корпуса.</summary>
    public MarkovCorpus Clone()
    {
        var copy = new MarkovCorpus
        {
            Kind = Kind,
            Style = Style,
            Generation = Generation,
            LastUpdateSecond = LastUpdateSecond,
        };
        for (int i = 0; i < Phrases.Count; i++)
        {
            copy.Phrases.Add(Phrases[i].Clone());
        }

        return copy;
    }

    /// <summary>Нормализует корпус: перечисления, фразы, дубликаты и лимиты.</summary>
    /// <param name="maxPhrases">Максимум фраз.</param>
    /// <param name="maxLength">Максимум длины фразы.</param>
    public void Normalize(int maxPhrases = 24, int maxLength = MarkovText.MaxPhraseLength)
    {
        if (!Enum.IsDefined(Kind))
        {
            Kind = MarkovThoughtKind.Everyday;
        }

        if (!Enum.IsDefined(Style))
        {
            Style = MarkovCorpusStyle.Plain;
        }

        Generation = Math.Clamp(Generation, 0, int.MaxValue);
        Phrases ??= new List<MarkovPhrase>();
        var accepted = new List<MarkovPhrase>(Phrases.Count);
        var keys = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < Phrases.Count; i++)
        {
            MarkovPhrase? phrase = Phrases[i];
            if (phrase is null)
            {
                continue;
            }

            phrase.Normalize(maxLength);
            string key = MarkovText.Key(phrase.Text);
            if (key.Length == 0 || !MarkovText.HasLetters(phrase.Text) || !keys.Add(key))
            {
                continue;
            }

            accepted.Add(phrase);
        }

        Phrases = accepted;
        Trim(maxPhrases);
    }

    private int FindWeakest()
    {
        int index = -1;
        int bestWeight = int.MaxValue;
        long bestSecond = long.MaxValue;
        for (int i = 0; i < Phrases.Count; i++)
        {
            MarkovPhrase phrase = Phrases[i];
            if (index < 0 || phrase.Weight < bestWeight || (phrase.Weight == bestWeight && phrase.AddedSecond < bestSecond))
            {
                index = i;
                bestWeight = phrase.Weight;
                bestSecond = phrase.AddedSecond;
            }
        }

        return index;
    }
}

/// <summary>Запрос на эволюцию корпуса событием мира или разговором.</summary>
public sealed class MarkovEvolutionRequest
{
    /// <summary>Мировой сид (для детерминизма мутации).</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Игровая секунда события.</summary>
    public long Second { get; set; }

    /// <summary>Источник/происхождение новых фраз.</summary>
    public MarkovOrigin Source { get; set; } = MarkovOrigin.News;

    /// <summary>Тег события (название фракции, места, войны; очищается).</summary>
    public string EventTag { get; set; } = string.Empty;

    /// <summary>Интенсивность события 0…1000 (влияет на число новых фраз).</summary>
    public int Intensity { get; set; } = 500;

    /// <summary>Целевой тип мысли; <see langword="null"/> — определить по источнику.</summary>
    public MarkovThoughtKind? TargetKind { get; set; }
}

/// <summary>
/// Набор корпусов одного говорящего и операции их детерминированной генерации,
/// эволюции и обучения.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Build"/> выводит корпуса из <see cref="MarkovSpeakerContext"/>: типы мыслей
/// зависят от архетипа, черт, настроения, фракции и поселения; стиль — от архетипа и черт;
/// фразы — из процедурной лексики <see cref="MarkovLexicon"/>.
/// </para>
/// <para>
/// <see cref="Evolve"/> добавляет новые фразы из событий (новости, война, религия, рынок,
/// бедствие, праздник, пропаганда, слух, сон, дорога) с мутациями, диалектом и сленгом.
/// Все операции воспроизводятся по сиду; лимиты ограничивают размер и число корпусов.
/// </para>
/// </remarks>
public sealed class MarkovCorpusLibrary
{
    private readonly List<MarkovCorpus> _corpora;

    /// <summary>Создаёт пустую библиотеку корпусов.</summary>
    public MarkovCorpusLibrary()
    {
        _corpora = new List<MarkovCorpus>();
    }

    /// <summary>Создаёт библиотеку из готовых корпусов (без нормализации).</summary>
    /// <param name="corpora">Корпуса.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="corpora"/> равен <see langword="null"/>.</exception>
    public MarkovCorpusLibrary(IEnumerable<MarkovCorpus> corpora)
    {
        ArgumentNullException.ThrowIfNull(corpora);
        _corpora = new List<MarkovCorpus>(corpora);
    }

    /// <summary>Корпуса в порядке добавления.</summary>
    public IReadOnlyList<MarkovCorpus> Corpora => _corpora;

    /// <summary>Мировой сид, от которого строились корпуса.</summary>
    public ulong WorldSeed { get; private set; }

    /// <summary>Ключ корпуса говорящего (раса/культура/личность).</summary>
    public ulong CorpusKey { get; private set; }

    /// <summary>Индекс культуры/диалекта говорящего.</summary>
    public int CultureId { get; private set; }

    /// <summary>Стиль по умолчанию для новых корпусов.</summary>
    public MarkovCorpusStyle DefaultStyle { get; private set; } = MarkovCorpusStyle.Plain;

    /// <summary>Суммарное число фраз во всех корпусах.</summary>
    public int TotalPhrases
    {
        get
        {
            int total = 0;
            for (int i = 0; i < _corpora.Count; i++)
            {
                total += _corpora[i].Count;
            }

            return total;
        }
    }

    /// <summary>
    /// Строит корпуса говорящего детерминированно.
    /// </summary>
    /// <param name="context">Контекст говорящего.</param>
    /// <param name="limits">Лимиты (по умолчанию <see cref="MarkovCorpusLimits.Default"/>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="context"/> равен <see langword="null"/>.</exception>
    public static MarkovCorpusLibrary Build(MarkovSpeakerContext context, MarkovCorpusLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        context.Normalize();
        MarkovCorpusLimits safeLimits = limits ?? MarkovCorpusLimits.Default;
        safeLimits.Normalize();

        var library = new MarkovCorpusLibrary
        {
            WorldSeed = context.WorldSeed,
            CorpusKey = context.CorpusKey,
            CultureId = context.CultureId,
            DefaultStyle = context.Style,
        };

        IReadOnlyList<MarkovThoughtKind> kinds = context.PreferredKinds();
        int kindCount = Math.Min(kinds.Count, safeLimits.MaxKinds);
        for (int index = 0; index < kindCount; index++)
        {
            MarkovThoughtKind kind = kinds[index];
            ulong seed = MarkovSeeds.For(
                context.RootSeed,
                MarkovSeedPurpose.Corpus,
                context.CorpusKey,
                0L,
                (int)kind);
            var random = new DeterministicRandom(seed);
            var corpus = new MarkovCorpus
            {
                Kind = kind,
                Style = context.Style,
            };

            int emphasis = Emphasis(context, kind);
            int target = 5 + (emphasis / 12) + random.NextInt(5);
            target = Math.Clamp(target, safeLimits.MinPhrasesPerKind, safeLimits.MaxPhrasesPerKind);
            int attempts = 0;
            int guard = target * 4;
            while (corpus.Count < target && attempts < guard)
            {
                string text = MarkovLexicon.BuildPhrase(kind, corpus.Style, context.CultureId, random);
                corpus.AddPhrase(
                    text,
                    0L,
                    MarkovOrigin.Seed,
                    100 + random.NextInt(80),
                    random.NextUInt64(),
                    safeLimits.MaxPhraseLength);
                attempts++;
            }

            library._corpora.Add(corpus);
        }

        return library;
    }

    /// <summary>Находит корпус по типу мыслей или <see langword="null"/>.</summary>
    /// <param name="kind">Тип мыслей.</param>
    public MarkovCorpus? Find(MarkovThoughtKind kind)
    {
        for (int i = 0; i < _corpora.Count; i++)
        {
            if (_corpora[i].Kind == kind)
            {
                return _corpora[i];
            }
        }

        return null;
    }

    /// <summary>Возвращает корпус по типу, создавая пустой при отсутствии.</summary>
    /// <param name="kind">Тип мыслей.</param>
    /// <param name="style">Стиль нового корпуса; <see langword="null"/> — стиль по умолчанию.</param>
    public MarkovCorpus GetOrCreate(MarkovThoughtKind kind, MarkovCorpusStyle? style = null)
    {
        MarkovCorpus? existing = Find(kind);
        if (existing is not null)
        {
            return existing;
        }

        var corpus = new MarkovCorpus
        {
            Kind = Enum.IsDefined(kind) ? kind : MarkovThoughtKind.Everyday,
            Style = style ?? DefaultStyle,
        };
        _corpora.Add(corpus);
        return corpus;
    }

    /// <summary>Создаёт глубокую копию библиотеки.</summary>
    public MarkovCorpusLibrary Clone()
    {
        var copy = new MarkovCorpusLibrary
        {
            WorldSeed = WorldSeed,
            CorpusKey = CorpusKey,
            CultureId = CultureId,
            DefaultStyle = DefaultStyle,
        };
        for (int i = 0; i < _corpora.Count; i++)
        {
            copy._corpora.Add(_corpora[i].Clone());
        }

        return copy;
    }

    /// <summary>
    /// Обучает корпус на готовом тексте (например, на реплике разговора или новости).
    /// </summary>
    /// <param name="text">Текст для изучения.</param>
    /// <param name="kind">Тип корпуса.</param>
    /// <param name="second">Игровая секунда.</param>
    /// <param name="origin">Происхождение фразы.</param>
    /// <param name="limits">Лимиты (по умолчанию <see cref="MarkovCorpusLimits.Default"/>).</param>
    /// <returns><see langword="true"/>, если фраза добавлена.</returns>
    public bool Learn(
        string? text,
        MarkovThoughtKind kind,
        long second,
        MarkovOrigin origin = MarkovOrigin.Conversation,
        MarkovCorpusLimits? limits = null)
    {
        MarkovCorpusLimits safeLimits = limits ?? MarkovCorpusLimits.Default;
        safeLimits.Normalize();
        MarkovCorpus corpus = GetOrCreate(kind);
        MarkovPhrase? phrase = corpus.AddPhrase(
            text,
            second,
            origin,
            90,
            0UL,
            safeLimits.MaxPhraseLength);
        if (phrase is null)
        {
            return false;
        }

        corpus.Trim(safeLimits.MaxPhrasesPerKind, safeLimits.MinPhrasesPerKind);
        return true;
    }

    /// <summary>
    /// Эволюционирует корпуса событием: добавляет новые фразы с мутациями и диалектом.
    /// </summary>
    /// <param name="request">Параметры события.</param>
    /// <param name="limits">Лимиты (по умолчанию <see cref="MarkovCorpusLimits.Default"/>).</param>
    /// <returns>Число добавленных фраз.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="request"/> равен <see langword="null"/>.</exception>
    public int Evolve(MarkovEvolutionRequest request, MarkovCorpusLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        MarkovCorpusLimits safeLimits = limits ?? MarkovCorpusLimits.Default;
        safeLimits.Normalize();
        int intensity = Math.Clamp(request.Intensity, 0, 1000);
        int targetCount = 1 + (intensity / 400);
        ulong eventKey = SeedHelper.FromString(MarkovLexicon.SanitizeTag(request.EventTag));
        ulong root = MarkovSeeds.Root(request.WorldSeed == 0UL ? WorldSeed : request.WorldSeed);
        int added = 0;

        if (request.TargetKind.HasValue)
        {
            added += EvolveKind(
                request,
                request.TargetKind.Value,
                targetCount,
                root,
                eventKey,
                safeLimits);
        }
        else
        {
            IReadOnlyList<MarkovThoughtKind> kinds = KindsFor(request.Source);
            for (int i = 0; i < kinds.Count; i++)
            {
                added += EvolveKind(request, kinds[i], Math.Max(1, targetCount - i), root, eventKey, safeLimits);
            }
        }

        return added;
    }

    /// <summary>Нормализует библиотеку: корпуса, дубликаты, лимиты и число типов.</summary>
    /// <param name="limits">Лимиты (по умолчанию <see cref="MarkovCorpusLimits.Default"/>).</param>
    public void Normalize(MarkovCorpusLimits? limits = null)
    {
        MarkovCorpusLimits safeLimits = limits ?? MarkovCorpusLimits.Default;
        safeLimits.Normalize();
        var accepted = new List<MarkovCorpus>(_corpora.Count);
        var seen = new HashSet<MarkovThoughtKind>();
        for (int i = 0; i < _corpora.Count && accepted.Count < safeLimits.MaxKinds; i++)
        {
            MarkovCorpus? corpus = _corpora[i];
            if (corpus is null)
            {
                continue;
            }

            corpus.Normalize(safeLimits.MaxPhrasesPerKind, safeLimits.MaxPhraseLength);
            if (corpus.Count == 0 || !seen.Add(corpus.Kind))
            {
                continue;
            }

            accepted.Add(corpus);
        }

        _corpora.Clear();
        _corpora.AddRange(accepted);
    }

    /// <summary>Возвращает типы мыслей, которые затрагивает событие.</summary>
    /// <param name="source">Источник события.</param>
    public static IReadOnlyList<MarkovThoughtKind> KindsFor(MarkovOrigin source) => source switch
    {
        MarkovOrigin.News => new[] { MarkovThoughtKind.News, MarkovThoughtKind.Rumor },
        MarkovOrigin.War => new[] { MarkovThoughtKind.War, MarkovThoughtKind.Fear, MarkovThoughtKind.News },
        MarkovOrigin.Religion => new[] { MarkovThoughtKind.Faith, MarkovThoughtKind.Propaganda, MarkovThoughtKind.Philosophy },
        MarkovOrigin.Conversation => new[] { MarkovThoughtKind.Everyday, MarkovThoughtKind.Gossip, MarkovThoughtKind.Rumor },
        MarkovOrigin.Market => new[] { MarkovThoughtKind.Trade, MarkovThoughtKind.News },
        MarkovOrigin.Disaster => new[] { MarkovThoughtKind.Fear, MarkovThoughtKind.Grief, MarkovThoughtKind.Rumor },
        MarkovOrigin.Festival => new[] { MarkovThoughtKind.Joy, MarkovThoughtKind.Love, MarkovThoughtKind.Gossip },
        MarkovOrigin.Propaganda => new[] { MarkovThoughtKind.Propaganda, MarkovThoughtKind.News },
        MarkovOrigin.Rumor => new[] { MarkovThoughtKind.Rumor, MarkovThoughtKind.Gossip },
        MarkovOrigin.Dream => new[] { MarkovThoughtKind.Dream, MarkovThoughtKind.Philosophy },
        MarkovOrigin.Travel => new[] { MarkovThoughtKind.News, MarkovThoughtKind.Work },
        _ => new[] { MarkovThoughtKind.Everyday, MarkovThoughtKind.Rumor },
    };

    private int EvolveKind(
        MarkovEvolutionRequest request,
        MarkovThoughtKind kind,
        int count,
        ulong root,
        ulong eventKey,
        MarkovCorpusLimits limits)
    {
        MarkovCorpus corpus = GetOrCreate(kind);
        int added = 0;
        for (int i = 0; i < count; i++)
        {
            ulong seed = MarkovSeeds.For(root, MarkovSeedPurpose.Mutation, CorpusKey ^ eventKey, request.Second, i);
            var random = new DeterministicRandom(seed);
            string text;
            if (corpus.Count > 0 && random.NextInt(1000) < 450)
            {
                MarkovPhrase basePhrase = corpus.Phrases[random.NextInt(corpus.Count)];
                text = MarkovLexicon.Mutate(
                    basePhrase.Text,
                    corpus.Style,
                    CultureId,
                    request.EventTag,
                    random);
            }
            else
            {
                text = MarkovLexicon.BuildEventPhrase(
                    kind,
                    corpus.Style,
                    CultureId,
                    request.EventTag,
                    random);
            }

            MarkovPhrase? phrase = corpus.AddPhrase(
                text,
                request.Second,
                request.Source,
                120 + random.NextInt(80),
                seed,
                limits.MaxPhraseLength);
            if (phrase is not null)
            {
                added++;
            }
        }

        corpus.Trim(limits.MaxPhrasesPerKind, limits.MinPhrasesPerKind);
        return added;
    }

    private static int Emphasis(MarkovSpeakerContext context, MarkovThoughtKind kind) => kind switch
    {
        MarkovThoughtKind.Faith => context.Traits.Get(NpcTrait.Piety),
        MarkovThoughtKind.War => context.Traits.Get(NpcTrait.Aggression),
        MarkovThoughtKind.Aggression => context.Traits.Get(NpcTrait.Aggression),
        MarkovThoughtKind.Trade => context.Traits.Get(NpcTrait.Greed),
        MarkovThoughtKind.Gossip => context.Traits.Get(NpcTrait.Humor),
        MarkovThoughtKind.Philosophy => context.Traits.Get(NpcTrait.Curiosity),
        MarkovThoughtKind.Fear => context.Traits.Get(NpcTrait.Caution),
        MarkovThoughtKind.Propaganda => context.Traits.Get(NpcTrait.Loyalty),
        MarkovThoughtKind.Love => context.Traits.Get(NpcTrait.Loyalty),
        _ => 50,
    };
}