using System;
using System.Collections.Generic;
using System.Text;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.MarkovReasoning;

/// <summary>Параметры одной генерации по цепи Маркова.</summary>
public sealed class MarkovChainOptions
{
    /// <summary>Минимальное число токенов (для контроля длины).</summary>
    public int MinTokens { get; set; } = 3;

    /// <summary>Максимальное число токенов (для контроля длины).</summary>
    public int MaxTokens { get; set; } = 18;

    /// <summary>Не повторять подряд один и тот же токен.</summary>
    public bool AvoidImmediateRepeat { get; set; } = true;

    /// <summary>Разрешать откат контекста, если состояние не найдено.</summary>
    public bool AllowBackoff { get; set; } = true;

    /// <summary>Число предложений в одной мысли (1–2).</summary>
    public int SentenceCount { get; set; } = 1;

    /// <summary>Знак конца предложения: <c>.</c>, <c>?</c> или <c>!</c>.</summary>
    public char EndPunctuation { get; set; } = '.';

    /// <summary>Нормализует параметры в допустимые диапазоны.</summary>
    public void Normalize()
    {
        MinTokens = Math.Clamp(MinTokens, 1, 64);
        MaxTokens = Math.Clamp(MaxTokens, MinTokens, 96);
        SentenceCount = Math.Clamp(SentenceCount, 1, 2);
        if (EndPunctuation is not ('.' or '?' or '!'))
        {
            EndPunctuation = '.';
        }
    }
}

/// <summary>Переход цепи: следующий токен и его вес.</summary>
public sealed class MarkovChainEdge
{
    /// <summary>Создаёт переход.</summary>
    /// <param name="token">Токен.</param>
    /// <param name="weight">Вес (больше 0).</param>
    public MarkovChainEdge(string token, int weight)
    {
        Token = token;
        Weight = weight;
    }

    /// <summary>Следующий токен (слово, маркер начала или конца).</summary>
    public string Token { get; }

    /// <summary>Вес перехода (целое, детерминированное).</summary>
    public int Weight { get; }
}

/// <summary>Состояние цепи: контекст из предыдущих токенов и таблица переходов.</summary>
public sealed class MarkovChainNode
{
    private readonly List<MarkovChainEdge> _edges = new();

    internal MarkovChainNode(string key)
    {
        Key = key;
    }

    /// <summary>Ключ состояния (токены контекста через разделитель).</summary>
    public string Key { get; }

    /// <summary>Переходы в порядке первого появления.</summary>
    public IReadOnlyList<MarkovChainEdge> Edges => _edges;

    /// <summary>Суммарный вес всех переходов (без сглаживания).</summary>
    public int TotalWeight { get; private set; }

    internal void Add(string token, int weight)
    {
        for (int i = 0; i < _edges.Count; i++)
        {
            if (string.Equals(_edges[i].Token, token, StringComparison.Ordinal))
            {
                MarkovChainEdge existing = _edges[i];
                _edges[i] = new MarkovChainEdge(existing.Token, existing.Weight + weight);
                TotalWeight += weight;
                return;
            }
        }

        _edges.Add(new MarkovChainEdge(token, weight));
        TotalWeight += weight;
    }
}

/// <summary>
/// Детерминированная цепь Маркова порядка 1–3 по словам.
/// </summary>
/// <remarks>
/// <para>
/// Состояние — контекст из <see cref="Order"/> предыдущих токенов; начало строки
/// кодируется маркером <see cref="StartToken"/>, конец — <see cref="EndToken"/>.
/// Веса переходов — целые (1000 за наблюдение), поэтому выбор не зависит от
/// плавающей арифметики. Сглаживание добавляет виртуальную равномерную ветку
/// по словарю с суммарным весом <c>smoothingWeight × |словарь|</c>.
/// </para>
/// <para>
/// Экземпляр не потокобезопасен: обучение и генерация должны идти последовательно.
/// Порядок состояний и переходов — порядок первого появления, поэтому обход
/// детерминирован и не зависит от хеширования.
/// </para>
/// </remarks>
public sealed class MarkovChain
{
    /// <summary>Маркер начала строки.</summary>
    public const string StartToken = "^";

    /// <summary>Маркер конца строки.</summary>
    public const string EndToken = "$";

    /// <summary>Минимальный порядок цепи.</summary>
    public const int MinOrder = 1;

    /// <summary>Максимальный порядок цепи.</summary>
    public const int MaxOrder = 3;

    private const int ObservationWeight = 1000;
    private const char KeySeparator = '\u001F';

    private readonly List<MarkovChainNode> _nodes = new();
    private readonly Dictionary<string, int> _nodeIndex = new(StringComparer.Ordinal);
    private readonly List<string> _vocabulary = new();
    private readonly HashSet<string> _vocabularySet = new(StringComparer.Ordinal);

    /// <summary>Создаёт пустую цепь заданного порядка.</summary>
    /// <param name="order">Порядок цепи 1…3 (значения вне диапазона клампятся).</param>
    /// <param name="smoothingWeight">Сглаживание 0…8.</param>
    public MarkovChain(int order = 2, int smoothingWeight = 0)
    {
        Order = Math.Clamp(order, MinOrder, MaxOrder);
        SmoothingWeight = Math.Clamp(smoothingWeight, 0, 8);
    }

    /// <summary>Порядок цепи (сколько предыдущих токенов учитывается).</summary>
    public int Order { get; }

    /// <summary>Сглаживание: вес виртуальной равномерной ветки на слово.</summary>
    public int SmoothingWeight { get; }

    /// <summary>Словарь цепи в порядке первого появления (без маркеров).</summary>
    public IReadOnlyList<string> Vocabulary => _vocabulary;

    /// <summary>Состояния цепи в порядке первого появления.</summary>
    public IReadOnlyList<MarkovChainNode> Nodes => _nodes;

    /// <summary>Число обученных предложений.</summary>
    public int SentenceCount { get; private set; }

    /// <summary>Суммарный вес переходов из стартового состояния (0 — цепь пуста).</summary>
    public int StartWeight => FindNode(StartKey())?.TotalWeight ?? 0;

    /// <summary>Суммарный вес переходов в конец строки.</summary>
    public int EndWeight
    {
        get
        {
            int total = 0;
            for (int i = 0; i < _nodes.Count; i++)
            {
                IReadOnlyList<MarkovChainEdge> edges = _nodes[i].Edges;
                for (int e = 0; e < edges.Count; e++)
                {
                    if (string.Equals(edges[e].Token, EndToken, StringComparison.Ordinal))
                    {
                        total += edges[e].Weight;
                    }
                }
            }

            return total;
        }
    }

    /// <summary>Строит цепь из набора предложений.</summary>
    /// <param name="sentences">Предложения/фразы корпуса.</param>
    /// <param name="order">Порядок цепи 1…3.</param>
    /// <param name="smoothingWeight">Сглаживание 0…8.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="sentences"/> равен <see langword="null"/>.</exception>
    public static MarkovChain Build(IEnumerable<string> sentences, int order = 2, int smoothingWeight = 0)
    {
        ArgumentNullException.ThrowIfNull(sentences);
        var chain = new MarkovChain(order, smoothingWeight);
        foreach (string sentence in sentences)
        {
            chain.Train(sentence);
        }

        return chain;
    }

    /// <summary>Обучает цепь на одной фразе (пустые фразы игнорируются).</summary>
    /// <param name="sentence">Текст фразы.</param>
    public void Train(string? sentence)
    {
        string[] tokens = MarkovText.Tokenize(sentence);
        if (tokens.Length == 0)
        {
            return;
        }

        var context = new string[Order];
        for (int i = 0; i < context.Length; i++)
        {
            context[i] = StartToken;
        }

        for (int i = 0; i < tokens.Length; i++)
        {
            string token = tokens[i];
            if (string.Equals(token, StartToken, StringComparison.Ordinal)
                || string.Equals(token, EndToken, StringComparison.Ordinal))
            {
                continue;
            }

            AddTransition(ContextKey(context), token);
            AddVocabulary(token);
            Shift(context, token);
        }

        AddTransition(ContextKey(context), EndToken);
        SentenceCount++;
    }

    /// <summary>Находит состояние по контексту или <see langword="null"/>.</summary>
    /// <param name="key">Ключ состояния (контекст через разделитель).</param>
    public MarkovChainNode? FindNode(string key)
        => _nodeIndex.TryGetValue(key, out int index) ? _nodes[index] : null;

    /// <summary>Возвращает стартовое состояние цепи или <see langword="null"/>.</summary>
    public MarkovChainNode? StartNode => FindNode(StartKey());

    /// <summary>
    /// Генерирует токены одного или нескольких предложений (без пунктуации).
    /// </summary>
    /// <param name="random">Детерминированный ГПСЧ.</param>
    /// <param name="options">Параметры генерации; <see langword="null"/> — по умолчанию.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="random"/> равен <see langword="null"/>.</exception>
    public string[] GenerateTokens(DeterministicRandom random, MarkovChainOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(random);
        var safeOptions = options ?? new MarkovChainOptions();
        safeOptions.Normalize();

        var all = new List<string>(safeOptions.MaxTokens);
        for (int sentenceIndex = 0; sentenceIndex < safeOptions.SentenceCount; sentenceIndex++)
        {
            string[] tokens = GenerateSentence(random, safeOptions);
            for (int i = 0; i < tokens.Length; i++)
            {
                all.Add(tokens[i]);
            }
        }

        return all.ToArray();
    }

    /// <summary>
    /// Генерирует текст (токены + заглавная буква + знак конца).
    /// </summary>
    /// <param name="random">Детерминированный ГПСЧ.</param>
    /// <param name="options">Параметры генерации; <see langword="null"/> — по умолчанию.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="random"/> равен <see langword="null"/>.</exception>
    public string Generate(DeterministicRandom random, MarkovChainOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(random);
        var safeOptions = options ?? new MarkovChainOptions();
        safeOptions.Normalize();
        var parts = new List<string>(safeOptions.SentenceCount);
        for (int sentenceIndex = 0; sentenceIndex < safeOptions.SentenceCount; sentenceIndex++)
        {
            string[] tokens = GenerateSentence(random, safeOptions);
            if (tokens.Length == 0)
            {
                continue;
            }

            string sentence = string.Join(' ', tokens);
            parts.Add(MarkovText.Finish(sentence, safeOptions.EndPunctuation));
        }

        return parts.Count == 0 ? string.Empty : string.Join(' ', parts);
    }

    private string[] GenerateSentence(DeterministicRandom random, MarkovChainOptions options)
    {
        MarkovChainNode? node = StartNode;
        var tokens = new List<string>(options.MaxTokens);
        if (node is null)
        {
            return Array.Empty<string>();
        }

        while (tokens.Count < options.MaxTokens)
        {
            string? token = Sample(node, random, options.AvoidImmediateRepeat && tokens.Count > 0 ? tokens[^1] : null);
            if (token is null || string.Equals(token, EndToken, StringComparison.Ordinal))
            {
                break;
            }

            tokens.Add(token);

            // Контекст собирается из хвоста сгенерированной цепочки и выравнивается вправо:
            // при нехватке токенов слева остаются маркеры начала.
            var context = new string[Order];
            for (int i = 0; i < context.Length; i++)
            {
                context[i] = StartToken;
            }

            int length = Math.Min(Order, tokens.Count);
            int start = tokens.Count - length;
            for (int i = 0; i < length; i++)
            {
                context[Order - length + i] = tokens[start + i];
            }

            node = FindNode(ContextKey(context));
            if (node is null && options.AllowBackoff)
            {
                node = Backoff(context, tokens);
            }

            if (node is null)
            {
                break;
            }
        }

        return tokens.ToArray();
    }

    private MarkovChainNode? Backoff(string[] context, List<string> tokens)
    {
        // Откат: всё более короткий суффикс контекста, дополненный маркерами начала.
        for (int drop = 1; drop <= context.Length; drop++)
        {
            var candidate = new string[Order];
            for (int i = 0; i < candidate.Length; i++)
            {
                candidate[i] = StartToken;
            }

            int start = Math.Min(drop, tokens.Count);
            int length = Math.Min(Order, tokens.Count - start);
            for (int i = 0; i < length; i++)
            {
                candidate[Order - length + i] = tokens[start + i];
            }

            MarkovChainNode? node = FindNode(ContextKey(candidate));
            if (node is not null && node.TotalWeight > 0)
            {
                return node;
            }
        }

        return null;
    }

    private string? Sample(MarkovChainNode node, DeterministicRandom random, string? excludedToken)
    {
        int nodeTotal = 0;
        for (int i = 0; i < node.Edges.Count; i++)
        {
            MarkovChainEdge edge = node.Edges[i];
            if (excludedToken is not null && string.Equals(edge.Token, excludedToken, StringComparison.Ordinal))
            {
                continue;
            }

            nodeTotal += edge.Weight;
        }

        bool excluded = excludedToken is not null;
        if (excluded && nodeTotal == 0)
        {
            // Единственный переход повторяет предыдущий токен — повтор лучше обрыва фразы.
            excludedToken = null;
            excluded = false;
            nodeTotal = node.TotalWeight;
        }

        int smoothingTotal = SmoothingWeight > 0
            ? SmoothingWeight * Math.Max(1, _vocabulary.Count)
            : 0;
        int total = nodeTotal + smoothingTotal;
        if (total <= 0)
        {
            return null;
        }

        int roll = random.NextInt(total);
        if (roll < nodeTotal)
        {
            int cumulative = 0;
            for (int i = 0; i < node.Edges.Count; i++)
            {
                MarkovChainEdge edge = node.Edges[i];
                if (excluded && string.Equals(edge.Token, excludedToken, StringComparison.Ordinal))
                {
                    continue;
                }

                cumulative += edge.Weight;
                if (roll < cumulative)
                {
                    return edge.Token;
                }
            }

            return null;
        }

        if (_vocabulary.Count == 0)
        {
            return null;
        }

        int index = random.NextInt(_vocabulary.Count);
        string candidate = _vocabulary[index];
        if (excluded && _vocabulary.Count > 1 && string.Equals(candidate, excludedToken, StringComparison.Ordinal))
        {
            candidate = _vocabulary[(index + 1) % _vocabulary.Count];
        }

        return candidate;
    }

    private void AddTransition(string key, string token)
    {
        if (!_nodeIndex.TryGetValue(key, out int index))
        {
            index = _nodes.Count;
            _nodes.Add(new MarkovChainNode(key));
            _nodeIndex.Add(key, index);
        }

        _nodes[index].Add(token, ObservationWeight);
    }

    private void AddVocabulary(string token)
    {
        if (_vocabularySet.Add(token))
        {
            _vocabulary.Add(token);
        }
    }

    private static void Shift(string[] context, string token)
    {
        for (int i = 0; i < context.Length - 1; i++)
        {
            context[i] = context[i + 1];
        }

        context[^1] = token;
    }

    private string StartKey()
    {
        var context = new string[Order];
        for (int i = 0; i < context.Length; i++)
        {
            context[i] = StartToken;
        }

        return ContextKey(context);
    }

    private static string ContextKey(string[] context)
    {
        var builder = new StringBuilder(context.Length * 8);
        for (int i = 0; i < context.Length; i++)
        {
            if (i > 0)
            {
                builder.Append(KeySeparator);
            }

            builder.Append(context[i]);
        }

        return builder.ToString();
    }
}