using System;
using System.Collections.Generic;
using System.Text;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Companion;

/// <summary>
/// Детерминированная марковская цепь порядка 2 по словам: обучается на <see cref="MarkovCorpus"/>
/// и порождает последовательности слов по переданному генератору <see cref="DeterministicRandom"/>.
/// </summary>
/// <remarks>
/// <para>
/// Состояние цепи — пара предыдущих слов; переходы хранят следующие слова с учётом частоты
/// (повторы во фразах корпуса увеличивают вес перехода). Генерация не использует
/// <see cref="System.Random"/>, <see cref="DateTime"/> и текущую культуру: результат зависит
/// только от корпуса, порядка обучения и состояния переданного PRNG.
/// </para>
/// <para>
/// Экземпляр после обучения неизменяем и потокобезопасен для чтения; генерация в общий
/// <see cref="List{T}"/> не потокобезопасна (буфер — ответственность вызывающего).
/// </para>
/// </remarks>
public sealed class MarkovChain
{
    /// <summary>Порядок цепи (длина состояния в словах).</summary>
    public const int Order = 2;

    /// <summary>Вероятность остановиться на достижимом состоянии после минимума слов.</summary>
    public const double StopChance = 0.10;

    private const int MaxRepeatAttempts = 2;

    private readonly Dictionary<string, int> _wordIds;
    private readonly List<string> _wordForms;
    private readonly List<StartState> _starts;
    private readonly Dictionary<long, List<int>> _transitions;

    private int _phraseCount;
    private int _tokenCount;

    private MarkovChain(Dictionary<string, int> wordIds, List<string> wordForms, List<StartState> starts, Dictionary<long, List<int>> transitions)
    {
        _wordIds = wordIds;
        _wordForms = wordForms;
        _starts = starts;
        _transitions = transitions;
    }

    /// <summary>Количество обученных фраз (с достаточным числом слов).</summary>
    public int PhraseCount => _phraseCount;

    /// <summary>Общее количество токенов, использованных при обучении.</summary>
    public int TokenCount => _tokenCount;

    /// <summary>Количество уникальных слов в словаре цепи.</summary>
    public int UniqueWordCount => _wordForms.Count;

    /// <summary>Количество стартовых состояний (пар слов, с которых начинались фразы).</summary>
    public int StartStateCount => _starts.Count;

    /// <summary>Количество различных состояний (пар слов), из которых есть переходы.</summary>
    public int StateCount => _transitions.Count;

    /// <summary>
    /// Обучает цепь порядка 2 на корпусе фраз.
    /// </summary>
    /// <param name="corpus">Корпус фраз; фразы короче трёх слов игнорируются.</param>
    /// <returns>Готовая неизменяемая цепь.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="corpus"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если в корпусе нет ни одной фразы из трёх и более слов.</exception>
    public static MarkovChain Train(MarkovCorpus corpus)
    {
        ArgumentNullException.ThrowIfNull(corpus);
        return Train((IEnumerable<string>)corpus.Phrases);
    }

    /// <summary>
    /// Обучает цепь порядка 2 на наборе фраз.
    /// </summary>
    /// <param name="phrases">Фразы; пустые и <see langword="null"/> пропускаются.</param>
    /// <returns>Готовая неизменяемая цепь.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="phrases"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если не набралось ни одной фразы из трёх и более слов.</exception>
    public static MarkovChain Train(IEnumerable<string> phrases)
    {
        ArgumentNullException.ThrowIfNull(phrases);

        var wordIds = new Dictionary<string, int>(StringComparer.Ordinal);
        var wordForms = new List<string>();
        var starts = new List<StartState>();
        var transitions = new Dictionary<long, List<int>>();
        int phraseCount = 0;
        int tokenCount = 0;

        var ids = new List<int>(16);
        foreach (string? phrase in phrases)
        {
            if (string.IsNullOrWhiteSpace(phrase))
            {
                continue;
            }

            string[] tokens = Tokenize(phrase);
            if (tokens.Length < Order + 1)
            {
                continue;
            }

            ids.Clear();
            for (int t = 0; t < tokens.Length; t++)
            {
                ids.Add(GetOrAddWordId(tokens[t], wordIds, wordForms));
            }

            starts.Add(new StartState(ids[0], ids[1]));
            for (int i = 1; i < ids.Count - 1; i++)
            {
                long key = PairKey(ids[i - 1], ids[i]);
                if (!transitions.TryGetValue(key, out List<int>? nexts))
                {
                    nexts = new List<int>(4);
                    transitions[key] = nexts;
                }

                nexts.Add(ids[i + 1]);
            }

            phraseCount++;
            tokenCount += ids.Count;
        }

        if (phraseCount == 0)
        {
            throw new ArgumentException(
                "Корпус не содержит фраз из трёх и более слов — цепь порядка 2 обучить нельзя.",
                nameof(phrases));
        }

        var chain = new MarkovChain(wordIds, wordForms, starts, transitions)
        {
            _phraseCount = phraseCount,
            _tokenCount = tokenCount,
        };
        return chain;
    }

    /// <summary>
    /// Разбивает фразу на слова: убирает пунктуацию, схлопывает пробелы, сохраняет дефисы
    /// внутри слов (например, «шеф-капитан») и возвращает слова в исходном регистре.
    /// </summary>
    /// <param name="phrase">Исходная фраза (может быть <see langword="null"/>).</param>
    /// <returns>Массив слов; для пустой строки — пустой массив.</returns>
    public static string[] Tokenize(string? phrase)
    {
        if (string.IsNullOrWhiteSpace(phrase))
        {
            return Array.Empty<string>();
        }

        var tokens = new List<string>(16);
        var buffer = new StringBuilder(32);
        for (int i = 0; i < phrase.Length; i++)
        {
            char c = phrase[i];
            if (IsTokenChar(c))
            {
                buffer.Append(c);
                continue;
            }

            if (c == '-' && buffer.Length > 0 && i + 1 < phrase.Length && IsTokenChar(phrase[i + 1]))
            {
                buffer.Append(c);
                continue;
            }

            Flush(buffer, tokens);
        }

        Flush(buffer, tokens);
        return tokens.Count == 0 ? Array.Empty<string>() : tokens.ToArray();
    }

    /// <summary>
    /// Порождает последовательность слов по марковской цепи, записывая её в <paramref name="output"/>
    /// (буфер очищается в начале вызова). Результат детерминирован от состояния <paramref name="random"/>.
    /// </summary>
    /// <param name="random">Детерминированный генератор (обязателен).</param>
    /// <param name="minWords">Минимальное число слов, после которого разрешена случайная остановка (≥ 2).</param>
    /// <param name="maxWords">Жёсткий предел числа слов (≥ <paramref name="minWords"/>).</param>
    /// <param name="output">Буфер для слов (очищается).</param>
    /// <returns>Фактическое число записанных слов (0, если цепь пуста или <paramref name="maxWords"/> мало).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="random"/> или <paramref name="output"/> — <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="minWords"/> &lt; <see cref="Order"/> или <paramref name="maxWords"/> &lt; <paramref name="minWords"/>.</exception>
    public int GenerateWords(DeterministicRandom random, int minWords, int maxWords, List<string> output)
    {
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(output);
        if (minWords < Order)
        {
            throw new ArgumentOutOfRangeException(nameof(minWords), minWords, "Минимум слов не может быть меньше порядка цепи (2).");
        }

        if (maxWords < minWords)
        {
            throw new ArgumentOutOfRangeException(nameof(maxWords), maxWords, "Максимум слов не может быть меньше минимума.");
        }

        output.Clear();
        if (_starts.Count == 0)
        {
            return 0;
        }

        StartState start = _starts[random.NextInt(_starts.Count)];
        output.Add(_wordForms[start.First]);
        output.Add(_wordForms[start.Second]);
        int prev2 = start.First;
        int prev1 = start.Second;

        while (output.Count < maxWords)
        {
            long key = PairKey(prev2, prev1);
            if (!_transitions.TryGetValue(key, out List<int>? nexts) || nexts.Count == 0)
            {
                break;
            }

            if (output.Count >= minWords && random.NextDouble() < StopChance)
            {
                break;
            }

            int next = nexts[random.NextInt(nexts.Count)];
            // Не даём цепи уйти в бесконечное «фанат фанат фанат…»: третье одинаковое слово
            // подряд заменяем альтернативой (если есть) или завершаем фразу.
            if (next == prev1 && prev1 == prev2)
            {
                if (nexts.Count <= 1)
                {
                    break;
                }

                bool resolved = false;
                for (int attempt = 0; attempt < MaxRepeatAttempts; attempt++)
                {
                    int alternative = nexts[random.NextInt(nexts.Count)];
                    if (alternative != prev1)
                    {
                        next = alternative;
                        resolved = true;
                        break;
                    }
                }

                if (!resolved)
                {
                    break;
                }
            }

            output.Add(_wordForms[next]);
            prev2 = prev1;
            prev1 = next;
        }

        return output.Count;
    }

    private static bool IsTokenChar(char c) => (c >= 'а' && c <= 'я') || (c >= 'А' && c <= 'Я') || c == 'ё' || c == 'Ё' || (c >= '0' && c <= '9');

    private static void Flush(StringBuilder buffer, List<string> tokens)
    {
        if (buffer.Length == 0)
        {
            return;
        }

        tokens.Add(buffer.ToString());
        buffer.Clear();
    }

    private static long PairKey(int first, int second) => ((long)first << 32) | (uint)second;

    private static int GetOrAddWordId(string token, Dictionary<string, int> wordIds, List<string> wordForms)
    {
        string key = token.ToLowerInvariant();
        if (wordIds.TryGetValue(key, out int id))
        {
            return id;
        }

        id = wordForms.Count;
        wordIds[key] = id;
        wordForms.Add(token);
        return id;
    }

    private readonly record struct StartState(int First, int Second);
}
