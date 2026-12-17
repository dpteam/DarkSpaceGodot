using System;
using System.Collections.Generic;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.MarkovReasoning;

/// <summary>Запись памяти о сказанном: текст, тип и секунда.</summary>
public sealed class MarkovMemoryEntry
{
    /// <summary>Текст мысли/реплики.</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Тип мысли.</summary>
    public MarkovThoughtKind Kind { get; set; }

    /// <summary>Игровая секунда, когда это было сказано.</summary>
    public long Second { get; set; }

    /// <summary>Создаёт глубокую копию записи.</summary>
    public MarkovMemoryEntry Clone() => new() { Text = Text, Kind = Kind, Second = Second };

    /// <summary>Нормализует запись.</summary>
    public void Normalize()
    {
        Text = MarkovText.Limit(Text, MarkovText.MaxPhraseLength);
        if (!Enum.IsDefined(Kind))
        {
            Kind = MarkovThoughtKind.Everyday;
        }
    }
}

/// <summary>
/// Короткая память говорящего: недавние фразы для защиты от повторов и учёта контекста.
/// </summary>
/// <remarks>
/// Память хранится как упорядоченный список (старые первыми), ограничен по числу записей.
/// Сравнение — по ключу <see cref="MarkovText.Key(string)"/>, без учёта пунктуации и регистра.
/// </remarks>
public sealed class ThoughtMemory
{
    /// <summary>Ёмкость памяти по умолчанию.</summary>
    public const int DefaultCapacity = 12;

    /// <summary>Идентификатор владельца памяти (сид говорящего).</summary>
    public ulong OwnerId { get; set; }

    /// <summary>Максимальное число записей.</summary>
    public int Capacity { get; set; } = DefaultCapacity;

    /// <summary>Записи от старых к новым.</summary>
    public List<MarkovMemoryEntry> Entries { get; set; } = new();

    /// <summary>Число записей.</summary>
    public int Count => Entries.Count;

    /// <summary>Проверяет, звучала ли фраза недавно.</summary>
    /// <param name="text">Проверяемый текст.</param>
    public bool IsRecent(string? text)
    {
        string key = MarkovText.Key(text);
        if (key.Length == 0)
        {
            return false;
        }

        for (int i = 0; i < Entries.Count; i++)
        {
            if (string.Equals(MarkovText.Key(Entries[i].Text), key, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Запоминает фразу (дубликат переносится в конец и обновляет секунду).</summary>
    /// <param name="text">Текст фразы.</param>
    /// <param name="kind">Тип мысли.</param>
    /// <param name="second">Игровая секунда.</param>
    /// <returns><see langword="true"/>, если запись добавлена или обновлена.</returns>
    public bool Record(string? text, MarkovThoughtKind kind, long second)
    {
        string normalized = MarkovText.Limit(text, MarkovText.MaxPhraseLength);
        if (normalized.Length < 3 || !MarkovText.HasLetters(normalized))
        {
            return false;
        }

        string key = MarkovText.Key(normalized);
        for (int i = 0; i < Entries.Count; i++)
        {
            if (!string.Equals(MarkovText.Key(Entries[i].Text), key, StringComparison.Ordinal))
            {
                continue;
            }

            MarkovMemoryEntry existing = Entries[i];
            Entries.RemoveAt(i);
            existing.Second = second;
            existing.Kind = Enum.IsDefined(kind) ? kind : MarkovThoughtKind.Everyday;
            Entries.Add(existing);
            Trim();
            return true;
        }

        Entries.Add(new MarkovMemoryEntry
        {
            Text = normalized,
            Kind = Enum.IsDefined(kind) ? kind : MarkovThoughtKind.Everyday,
            Second = second,
        });
        Trim();
        return true;
    }

    /// <summary>Очищает память.</summary>
    public void Clear() => Entries.Clear();

    /// <summary>Создаёт глубокую копию памяти.</summary>
    public ThoughtMemory Clone()
    {
        var copy = new ThoughtMemory
        {
            OwnerId = OwnerId,
            Capacity = Capacity,
        };
        for (int i = 0; i < Entries.Count; i++)
        {
            copy.Entries.Add(Entries[i].Clone());
        }

        return copy;
    }

    /// <summary>Нормализует память: ёмкость, записи, дубликаты.</summary>
    public void Normalize()
    {
        Capacity = Math.Clamp(Capacity, 1, 64);
        Entries ??= new List<MarkovMemoryEntry>();
        var accepted = new List<MarkovMemoryEntry>(Entries.Count);
        var keys = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < Entries.Count; i++)
        {
            MarkovMemoryEntry? entry = Entries[i];
            if (entry is null)
            {
                continue;
            }

            entry.Normalize();
            string key = MarkovText.Key(entry.Text);
            if (key.Length == 0 || !keys.Add(key))
            {
                continue;
            }

            accepted.Add(entry);
        }

        Entries = accepted;
        Trim();
    }

    private void Trim()
    {
        int capacity = Math.Clamp(Capacity, 1, 64);
        while (Entries.Count > capacity)
        {
            Entries.RemoveAt(0);
        }
    }
}

/// <summary>Правила генерации мыслей: попытки, порог качества, длина, пары фраз.</summary>
public sealed class MarkovGenerationRules
{
    /// <summary>Число попыток генерации до перехода к запасной фразе.</summary>
    public int MaxAttempts { get; set; } = 4;

    /// <summary>Минимальная оценка качества (0…1000).</summary>
    public int MinQuality { get; set; } = 620;

    /// <summary>Минимум слов в мысли.</summary>
    public int MinWords { get; set; } = 3;

    /// <summary>Максимум слов в одной фразе.</summary>
    public int MaxWords { get; set; } = 16;

    /// <summary>Вероятность «пары фраз» (0…1000).</summary>
    public int PairChancePermille { get; set; } = 280;

    /// <summary>Запрещать недавно сказанные фразы.</summary>
    public bool AvoidRecent { get; set; } = true;

    /// <summary>Создаёт правила по умолчанию.</summary>
    public static MarkovGenerationRules Default => new();

    /// <summary>Приводит правила в допустимые диапазоны.</summary>
    public void Normalize()
    {
        MaxAttempts = Math.Clamp(MaxAttempts, 1, 12);
        MinQuality = Math.Clamp(MinQuality, 0, 1000);
        MinWords = Math.Clamp(MinWords, 1, 24);
        MaxWords = Math.Clamp(MaxWords, MinWords, 48);
        PairChancePermille = Math.Clamp(PairChancePermille, 0, 1000);
    }
}

/// <summary>Запрос на генерацию мысли/реплики.</summary>
public sealed class MarkovThoughtRequest
{
    /// <summary>Контекст говорящего.</summary>
    public MarkovSpeakerContext Speaker { get; set; } = new();

    /// <summary>Желаемый тип мысли; <see langword="null"/> — выбрать по настроению/личности.</summary>
    public MarkovThoughtKind? Kind { get; set; }

    /// <summary>Желаемый тон; <see langword="null"/> — вывести из типа и настроения.</summary>
    public MarkovTone? Tone { get; set; }

    /// <summary>Игровая секунда.</summary>
    public long Second { get; set; }

    /// <summary>Отношение к слушателю −1000…+1000.</summary>
    public int RelationToListener { get; set; }

    /// <summary>Имя слушателя (для будущих шаблонов; в текст Phase 0 не подставляется).</summary>
    public string ListenerName { get; set; } = string.Empty;

    /// <summary>Максимум слов в одной фразе.</summary>
    public int MaxWords { get; set; } = 16;

    /// <summary>Порядок цепи 1…3.</summary>
    public int ChainOrder { get; set; } = 2;

    /// <summary>Сид генерации; 0 — вывести из контекста и секунды.</summary>
    public ulong Seed { get; set; }
}

/// <summary>Сгенерированная мысль/реплика: текст, тип, тон, качество и происхождение.</summary>
public sealed class MarkovThought
{
    /// <summary>Текст мысли (1–2 короткие фразы).</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>Тип мысли.</summary>
    public MarkovThoughtKind Kind { get; set; }

    /// <summary>Тон.</summary>
    public MarkovTone Tone { get; set; }

    /// <summary>Оценка качества 0…1000.</summary>
    public int Quality { get; set; }

    /// <summary>Сид, которым сгенерирована мысль.</summary>
    public ulong Seed { get; set; }

    /// <summary>Игровая секунда.</summary>
    public long Second { get; set; }

    /// <summary>Число слов.</summary>
    public int WordCount { get; set; }

    /// <summary>Состоит ли мысль из пары фраз.</summary>
    public bool IsPaired { get; set; }

    /// <summary>Использована ли запасная фраза вместо цепи (страховка от бессмыслицы).</summary>
    public bool FromFallback { get; set; }

    /// <summary>Ключ сравнения текста.</summary>
    public string Key => MarkovText.Key(Text);
}

/// <summary>
/// Генератор мыслей и реплик NPC по цепям Маркова.
/// </summary>
/// <remarks>
/// <para>
/// Тип мысли выбирается по настроению и личности, затем цепь строится по корпусу этого типа.
/// Генерация повторяется до <see cref="MarkovGenerationRules.MaxAttempts"/> раз, пока текст
/// не пройдёт порог качества и не окажется новым для <see cref="ThoughtMemory"/>.
/// Если цепь не дала приемлемого текста, берётся фраза корпуса или безопасная запасная фраза
/// из <see cref="MarkovLexicon"/> — модуль не оставляет пустых или мусорных реплик.
/// </para>
/// <para>
/// Все результаты воспроизводятся по <c>(worldSeed, SpeakerSeed, second, seed)</c>.
/// Экземпляр хранит память, поэтому не является потокобезопасным.
/// </para>
/// </remarks>
public sealed class ThoughtGenerator
{
    private readonly MarkovCorpusLibrary _library;
    private readonly ThoughtMemory _memory;
    private readonly MarkovGenerationRules _rules;

    /// <summary>Создаёт генератор мыслей.</summary>
    /// <param name="library">Корпуса говорящего.</param>
    /// <param name="memory">Память (по умолчанию — новая с <see cref="ThoughtMemory.DefaultCapacity"/>).</param>
    /// <param name="rules">Правила (по умолчанию <see cref="MarkovGenerationRules.Default"/>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="library"/> равен <see langword="null"/>.</exception>
    public ThoughtGenerator(
        MarkovCorpusLibrary library,
        ThoughtMemory? memory = null,
        MarkovGenerationRules? rules = null)
    {
        ArgumentNullException.ThrowIfNull(library);
        _library = library;
        _memory = memory ?? new ThoughtMemory();
        _rules = rules ?? MarkovGenerationRules.Default;
        _rules.Normalize();
    }

    /// <summary>Корпуса, по которым работает генератор.</summary>
    public MarkovCorpusLibrary Library => _library;

    /// <summary>Память говорящего.</summary>
    public ThoughtMemory Memory => _memory;

    /// <summary>Правила генерации.</summary>
    public MarkovGenerationRules Rules => _rules;

    /// <summary>Генерирует мысль по запросу.</summary>
    /// <param name="request">Запрос.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="request"/> равен <see langword="null"/>.</exception>
    public MarkovThought Think(MarkovThoughtRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        MarkovSpeakerContext speaker = request.Speaker ?? new MarkovSpeakerContext();
        speaker.Normalize();
        int maxWords = Math.Clamp(request.MaxWords, _rules.MinWords, Math.Max(_rules.MinWords, _rules.MaxWords));
        MarkovThoughtKind kind = ChooseKind(speaker, request.Kind, request.Second, request.Seed);
        ulong seed = request.Seed != 0UL
            ? request.Seed
            : MarkovSeeds.For(
                MarkovSeeds.Root(speaker.WorldSeed),
                MarkovSeedPurpose.Thought,
                speaker.CorpusKey,
                request.Second,
                ((int)kind * 31) + Math.Clamp(request.RelationToListener, -1000, 1000));

        var thought = new MarkovThought
        {
            Kind = kind,
            Seed = seed,
            Second = request.Second,
            Tone = request.Tone ?? speaker.ToneFor(kind, request.RelationToListener),
        };

        MarkovCorpus? corpus = _library.Find(kind);
        if (corpus is null || corpus.Count == 0)
        {
            ApplyFallback(thought, speaker, seed);
            return thought;
        }

        int order = Math.Clamp(request.ChainOrder, MarkovChain.MinOrder, MarkovChain.MaxOrder);
        int smoothing = corpus.Count < 5 ? 1 : 0;
        MarkovChain chain = corpus.BuildChain(order, smoothing);
        var options = new MarkovChainOptions
        {
            MinTokens = _rules.MinWords,
            MaxTokens = maxWords,
            AvoidImmediateRepeat = true,
            AllowBackoff = true,
            SentenceCount = 1,
            EndPunctuation = '.',
        };

        bool pair = _rules.PairChancePermille > 0
            && MarkovSeeds.Permille(MarkovSeeds.Mix(seed)) < _rules.PairChancePermille;
        ulong attemptKey = MarkovSeeds.Pair(speaker.CorpusKey, seed);
        for (int attempt = 0; attempt < _rules.MaxAttempts; attempt++)
        {
            var random = new DeterministicRandom(
                MarkovSeeds.For(
                    MarkovSeeds.Root(speaker.WorldSeed),
                    MarkovSeedPurpose.Thought,
                    attemptKey,
                    request.Second,
                    (attempt * 131) + (int)kind));
            string first = chain.Generate(random, options);
            if (string.IsNullOrWhiteSpace(first))
            {
                continue;
            }

            string text = first;
            if (pair)
            {
                string second = chain.Generate(random, options);
                if (second.Length > 0
                    && !string.Equals(MarkovText.Key(first), MarkovText.Key(second), StringComparison.Ordinal))
                {
                    text = first + " " + second;
                }
            }

            MarkovTextQuality quality = MarkovText.Evaluate(text, _rules.MinWords, maxWords);
            if (quality.Score < _rules.MinQuality)
            {
                continue;
            }

            if (_rules.AvoidRecent && _memory.IsRecent(text))
            {
                continue;
            }

            thought.Text = text;
            thought.Quality = quality.Score;
            thought.WordCount = quality.WordCount;
            thought.IsPaired = pair && text.Length > first.Length;
            _memory.Record(text, kind, request.Second);
            return thought;
        }

        ApplyFallback(thought, speaker, seed);
        return thought;
    }

    /// <summary>Генерирует мысль по контексту (удобная перегрузка).</summary>
    /// <param name="speaker">Контекст говорящего.</param>
    /// <param name="second">Игровая секунда.</param>
    /// <param name="kind">Тип мысли; <see langword="null"/> — выбрать автоматически.</param>
    /// <param name="seed">Сид; 0 — вывести из контекста.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="speaker"/> равен <see langword="null"/>.</exception>
    public MarkovThought Think(MarkovSpeakerContext speaker, long second, MarkovThoughtKind? kind = null, ulong seed = 0UL)
    {
        ArgumentNullException.ThrowIfNull(speaker);
        return Think(new MarkovThoughtRequest
        {
            Speaker = speaker,
            Second = second,
            Kind = kind,
            Seed = seed,
        });
    }

    private MarkovThoughtKind ChooseKind(MarkovSpeakerContext speaker, MarkovThoughtKind? requested, long second, ulong seed)
    {
        if (requested.HasValue && Enum.IsDefined(requested.Value))
        {
            return requested.Value;
        }

        ulong kindSeed = seed != 0UL
            ? MarkovSeeds.Mix(seed)
            : MarkovSeeds.For(
                MarkovSeeds.Root(speaker.WorldSeed),
                MarkovSeedPurpose.KindPick,
                speaker.CorpusKey,
                second,
                0);
        var random = new DeterministicRandom(kindSeed);

        MarkovThoughtKind? moodKind = speaker.MoodKind;
        if (moodKind.HasValue)
        {
            MarkovCorpus? moodCorpus = _library.Find(moodKind.Value);
            int moodChance = Math.Clamp(300 + (speaker.MoodIntensity * 5), 300, 900);
            if (moodCorpus is { Count: > 0 } && random.NextInt(1000) < moodChance)
            {
                return moodKind.Value;
            }
        }

        IReadOnlyList<MarkovThoughtKind> preferred = speaker.PreferredKinds();
        int total = 0;
        for (int i = 0; i < preferred.Count; i++)
        {
            MarkovCorpus? corpus = _library.Find(preferred[i]);
            if (corpus is { Count: > 0 })
            {
                total += WeightFor(speaker, preferred[i]);
            }
        }

        if (total > 0)
        {
            int roll = random.NextInt(total);
            int cumulative = 0;
            for (int i = 0; i < preferred.Count; i++)
            {
                MarkovCorpus? corpus = _library.Find(preferred[i]);
                if (corpus is not { Count: > 0 })
                {
                    continue;
                }

                cumulative += WeightFor(speaker, preferred[i]);
                if (roll < cumulative)
                {
                    return preferred[i];
                }
            }
        }

        for (int i = 0; i < _library.Corpora.Count; i++)
        {
            if (_library.Corpora[i].Count > 0)
            {
                return _library.Corpora[i].Kind;
            }
        }

        return MarkovThoughtKind.Everyday;
    }

    private static int WeightFor(MarkovSpeakerContext speaker, MarkovThoughtKind kind)
    {
        int weight = 100;
        switch (kind)
        {
            case MarkovThoughtKind.Faith:
                weight += speaker.Traits.Get(NpcTrait.Piety) * 2;
                break;
            case MarkovThoughtKind.Fear:
                weight += speaker.Traits.Get(NpcTrait.Caution) * 2;
                break;
            case MarkovThoughtKind.Aggression:
            case MarkovThoughtKind.War:
                weight += speaker.Traits.Get(NpcTrait.Aggression) * 2;
                break;
            case MarkovThoughtKind.Trade:
                weight += speaker.Traits.Get(NpcTrait.Greed) * 2;
                break;
            case MarkovThoughtKind.Gossip:
            case MarkovThoughtKind.Rumor:
                weight += speaker.Traits.Get(NpcTrait.Humor) * 2;
                break;
            case MarkovThoughtKind.Philosophy:
            case MarkovThoughtKind.Dream:
                weight += speaker.Traits.Get(NpcTrait.Curiosity) * 2;
                break;
            case MarkovThoughtKind.Propaganda:
                weight += speaker.Traits.Get(NpcTrait.Loyalty) * 2;
                break;
        }

        return weight;
    }

    private void ApplyFallback(MarkovThought thought, MarkovSpeakerContext speaker, ulong seed)
    {
        MarkovCorpus? corpus = _library.Find(thought.Kind);
        if (corpus is { Count: > 0 })
        {
            int start = MarkovSeeds.Range(seed, 0, corpus.Count);
            for (int i = 0; i < corpus.Count; i++)
            {
                MarkovPhrase phrase = corpus.Phrases[(start + i) % corpus.Count];
                if (!_rules.AvoidRecent || !_memory.IsRecent(phrase.Text))
                {
                    thought.Text = phrase.Text;
                    thought.FromFallback = true;
                    break;
                }
            }

            if (thought.Text.Length == 0)
            {
                thought.Text = corpus.Phrases[start].Text;
                thought.FromFallback = true;
            }
        }
        else
        {
            int index = MarkovSeeds.Range(seed, 0, 4);
            thought.Text = MarkovLexicon.Fallback(thought.Kind, index);
            thought.FromFallback = true;
        }

        MarkovTextQuality quality = MarkovText.Evaluate(thought.Text, _rules.MinWords, _rules.MaxWords);
        thought.Quality = quality.Score;
        thought.WordCount = quality.WordCount;
        thought.IsPaired = false;
        _memory.Record(thought.Text, thought.Kind, thought.Second);
    }
}