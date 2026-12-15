using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Companion;

/// <summary>
/// Высокоуровневый генератор реплик «Фаната Архитектора»: марковская цепь порядка 2,
/// контекстные корпуса, обращение к игроку («капитан/шеф/святейший»), ограничение длины
/// 20–160 символов, фильтр запрещённых слов и защита от немедленного повтора.
/// </summary>
/// <remarks>
/// <para>
/// Встроенная библиотека цепей строится лениво один раз из <see cref="FanCompanionCorpus"/>
/// (базовый корпус + отдельный контекстный корпус на каждый тег <see cref="FanEventTags"/>)
/// и безопасна для параллельного чтения. Состояние экземпляра (<see cref="CallCount"/>,
/// <see cref="LastLine"/>) не потокобезопасно; для параллельных вызовов используйте
/// статические <see cref="GenerateLineAt"/> / <see cref="ReactToAt"/>.
/// </para>
/// <para>
/// Детерминизм: результат зависит только от <c>(seed, callIndex, contextTag, previousLine)</c>
/// и встроенного/переданного корпуса. <see cref="System.Random"/>, <see cref="DateTime"/> и
/// текущая культура не используются; сравнения строк — ordinal.
/// </para>
/// </remarks>
public sealed class MarkovTextGenerator
{
    /// <summary>Минимальная длина готовой реплики в символах.</summary>
    public const int MinLineLength = 20;

    /// <summary>Максимальная длина готовой реплики в символах.</summary>
    public const int MaxLineLength = FanLineSanitizer.DefaultMaxLength;

    /// <summary>Минимальное число слов, запрашиваемое у цепи.</summary>
    public const int MinWordsPerLine = 4;

    /// <summary>Максимальное число слов, запрашиваемое у цепи (до обрезки по длине).</summary>
    public const int MaxWordsPerLine = 24;

    private const int MaxAttempts = 8;
    private const double VocativeChance = 0.75;
    private const ulong GeneratorSalt = 0x46414E5445585431UL; // "FANTEXT1"

    private static readonly string[] Vocatives = { "капитан", "шеф", "святейший", "пилот", "командир" };

    private static readonly string[] AddressMarkers = { "капитан", "шеф", "святейш", "пилот", "командир" };

    private static readonly string[] Terminators = { "!", "!", "!", ".", "…", "?", "!!" };

    private static readonly string[] PaddingTails =
    {
        ", капитан, я твой самый преданный фанат",
        ", шеф, я твой самый преданный фанат",
        ", святейший, я твой самый преданный фанат",
        ", я твой самый преданный фанат",
    };

    private static readonly string[] SafeFallbacks =
    {
        "Я твой самый преданный фанат, капитан!",
        "Капитан, я твой самый преданный фанат, честное слово!",
        "Шеф, я твой самый преданный фанат, и это навсегда!",
        "Святейший капитан, я твой самый преданный фанат Архитектора!",
        "Я твой самый преданный фанат, шеф, и я всегда рядом!",
        "Капитан, Архитектор номер один, а я твой самый преданный фанат!",
    };

    private static readonly Lazy<Dictionary<string, MarkovChain>> BuiltInChains = new(
        CreateBuiltInChains,
        LazyThreadSafetyMode.ExecutionAndPublication);

    private readonly MarkovChain? _customChain;
    private int _callCount;
    private string? _lastLine;

    /// <summary>
    /// Создаёт генератор со встроенной библиотекой контекстных цепей «Фаната Архитектора».
    /// </summary>
    public MarkovTextGenerator()
    {
    }

    /// <summary>
    /// Создаёт генератор на пользовательском корпусе (одна цепь для всех контекстов).
    /// </summary>
    /// <param name="corpus">Корпус для обучения; фразы короче трёх слов игнорируются.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="corpus"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если в корпусе нет фраз из трёх и более слов.</exception>
    public MarkovTextGenerator(MarkovCorpus corpus)
    {
        ArgumentNullException.ThrowIfNull(corpus);
        _customChain = MarkovChain.Train(corpus);
    }

    /// <summary>Сколько реплик уже сгенерировано этим экземпляром (счётчик для детерминизма).</summary>
    public int CallCount => _callCount;

    /// <summary>Последняя сгенерированная реплика (или <see langword="null"/>).</summary>
    public string? LastLine => _lastLine;

    /// <summary>
    /// Сбрасывает счётчик вызовов и последнюю реплику (например, при новой сессии/станции).
    /// </summary>
    public void Reset()
    {
        _callCount = 0;
        _lastLine = null;
    }

    /// <summary>
    /// Генерирует очередную реплику для контекста <paramref name="contextTag"/>.
    /// При последовательных вызовах с одним и тем же <paramref name="seed"/> результат
    /// детерминирован: номер вызова и предыдущая реплика учитываются автоматически.
    /// </summary>
    /// <param name="seed">Сид сессии/станции (одинаковый сид → одинаковая последовательность).</param>
    /// <param name="contextTag">Тег контекста/события (<see cref="FanEventTags"/>); пусто/неизвестно → random.</param>
    /// <returns>Готовая реплика длиной 20–160 символов без запрещённых слов.</returns>
    public string GenerateLine(ulong seed, string? contextTag = null)
    {
        int index = _callCount;
        string canonical = FanEventTags.Normalize(contextTag);
        string line = _customChain != null
            ? GenerateCore(null, _customChain, seed, index, canonical, _lastLine)
            : GenerateCore(BuiltInChains.Value, null, seed, index, canonical, _lastLine);
        _callCount = index + 1;
        _lastLine = line;
        return line;
    }

    /// <summary>
    /// Генерирует реакцию на событие <paramref name="eventTag"/> (алиасы нормализуются).
    /// </summary>
    /// <param name="eventTag">Тег события, например <see cref="FanEventTags.FuelLow"/>.</param>
    /// <param name="seed">Сид сессии/станции.</param>
    /// <returns>Реплика фаната, соответствующая контексту события.</returns>
    public string ReactTo(string eventTag, ulong seed)
        => GenerateLine(seed, FanEventTags.Normalize(eventTag));

    /// <summary>
    /// Чистая детерминированная генерация без состояния (встроенная библиотека):
    /// результат зависит только от аргументов.
    /// </summary>
    /// <param name="seed">Сид сессии/станции.</param>
    /// <param name="callIndex">Номер вызова (обычно 0, 1, 2, …; отрицательные допустимы).</param>
    /// <param name="contextTag">Тег контекста/события; пусто/неизвестно → random.</param>
    /// <param name="previousLine">Предыдущая реплика, которую нежелательно повторять (необязательно).</param>
    /// <returns>Реплика длиной 20–160 символов.</returns>
    public static string GenerateLineAt(ulong seed, int callIndex, string? contextTag = null, string? previousLine = null)
        => GenerateCore(BuiltInChains.Value, null, seed, callIndex, FanEventTags.Normalize(contextTag), previousLine);

    /// <summary>
    /// Чистая детерминированная реакция на событие без состояния (встроенная библиотека).
    /// </summary>
    /// <param name="eventTag">Тег события или алиас.</param>
    /// <param name="seed">Сид сессии/станции.</param>
    /// <param name="callIndex">Номер вызова.</param>
    /// <param name="previousLine">Предыдущая реплика (необязательно).</param>
    /// <returns>Реплика длиной 20–160 символов.</returns>
    public static string ReactToAt(string eventTag, ulong seed, int callIndex, string? previousLine = null)
        => GenerateCore(BuiltInChains.Value, null, seed, callIndex, FanEventTags.Normalize(eventTag), previousLine);

    private static string GenerateCore(
        Dictionary<string, MarkovChain>? chains,
        MarkovChain? singleChain,
        ulong seed,
        int callIndex,
        string canonicalTag,
        string? previousLine)
    {
        MarkovChain chain = singleChain ?? chains![canonicalTag];
        ulong baseSeed = SeedHelper.Combine(
            seed,
            SeedHelper.FromString(canonicalTag),
            unchecked((ulong)(uint)callIndex),
            GeneratorSalt);

        for (int attempt = 0; attempt < MaxAttempts; attempt++)
        {
            ulong attemptSeed = attempt == 0
                ? baseSeed
                : SeedHelper.Combine(baseSeed, SeedHelper.FromString("retry"), (ulong)attempt);
            var random = new DeterministicRandom(attemptSeed);
            if (TryBuildCandidate(chain, random, out string candidate) && !LinesEqual(candidate, previousLine))
            {
                return candidate;
            }
        }

        return PickFallback(baseSeed, previousLine);
    }

    private static bool TryBuildCandidate(MarkovChain chain, DeterministicRandom random, out string candidate)
    {
        candidate = string.Empty;
        var words = new List<string>(MaxWordsPerLine);
        int maxWords = MinWordsPerLine + 4 + random.NextInt(MaxWordsPerLine - MinWordsPerLine - 3);
        int minWords = MinWordsPerLine + random.NextInt(3);
        int count = chain.GenerateWords(random, minWords, maxWords, words);
        if (count < 3)
        {
            return false;
        }

        bool hasAddress = false;
        for (int i = 0; i < count; i++)
        {
            if (HasAddressMarker(words[i]))
            {
                hasAddress = true;
                break;
            }
        }

        string vocative = string.Empty;
        if (!hasAddress && random.NextDouble() < VocativeChance)
        {
            vocative = Vocatives[random.NextInt(Vocatives.Length)];
        }

        string terminator = Terminators[random.NextInt(Terminators.Length)];
        string text = JoinWords(words, vocative, terminator);
        if (text.Length > MaxLineLength)
        {
            text = TruncateToLength(words, vocative, terminator, MaxLineLength);
        }

        if (text.Length < MinLineLength)
        {
            string tail = PaddingTails[random.NextInt(PaddingTails.Length)];
            string padded = JoinWords(words, vocative, string.Empty) + tail + terminator;
            text = padded.Length > MaxLineLength
                ? TruncateText(padded, MaxLineLength)
                : padded;
        }

        if (text.Length < MinLineLength || text.Length > MaxLineLength)
        {
            return false;
        }

        if (FanLineSanitizer.ContainsBannedWord(text))
        {
            return false;
        }

        if (text.IndexOf("  ", StringComparison.Ordinal) >= 0)
        {
            return false;
        }

        candidate = text;
        return true;
    }

    private static string JoinWords(List<string> words, string vocative, string terminator)
    {
        var builder = new StringBuilder(128);
        for (int i = 0; i < words.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(' ');
            }

            builder.Append(words[i]);
        }

        if (vocative.Length > 0)
        {
            builder.Append(", ").Append(vocative);
        }

        if (terminator.Length > 0)
        {
            builder.Append(terminator);
        }

        string text = builder.ToString();
        if (text.Length == 0)
        {
            return text;
        }

        return char.ToUpperInvariant(text[0]) + text.Substring(1);
    }

    private static string TruncateToLength(List<string> words, string vocative, string terminator, int maxLength)
    {
        var builder = new StringBuilder(maxLength);
        for (int i = 0; i < words.Count; i++)
        {
            string word = words[i];
            int needed = builder.Length == 0 ? word.Length : word.Length + 1;
            // Оставляем место под обращение (если есть) и знак конца.
            int reserve = (i == words.Count - 1 && vocative.Length > 0 ? vocative.Length + 2 : 0) + terminator.Length;
            if (builder.Length + needed + reserve > maxLength)
            {
                break;
            }

            if (i > 0)
            {
                builder.Append(' ');
            }

            builder.Append(word);
        }

        if (builder.Length == 0)
        {
            return string.Empty;
        }

        if (vocative.Length > 0 && builder.Length + vocative.Length + 2 + terminator.Length <= maxLength)
        {
            builder.Append(", ").Append(vocative);
        }

        // Если обращение не поместилось, а запас остался — ставим многоточие.
        if (builder.Length + terminator.Length > maxLength)
        {
            builder.Length = Math.Max(0, maxLength - 1);
        }

        builder.Append(terminator.Length > 0 && builder.Length + terminator.Length <= maxLength ? terminator : "…");
        string text = builder.ToString();
        return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
    }

    private static string TruncateText(string text, int maxLength)
    {
        if (text.Length <= maxLength)
        {
            return text;
        }

        int cut = maxLength - 1;
        int lastSpace = text.LastIndexOf(' ', Math.Min(cut, text.Length - 1));
        if (lastSpace > 0)
        {
            cut = lastSpace;
        }

        string trimmed = text.Substring(0, cut).TrimEnd(' ', ',', '.', '!', '?', '…', ':', ';', '—', '-');
        return trimmed.Length == 0 ? string.Empty : trimmed + "…";
    }

    private static string PickFallback(ulong baseSeed, string? previousLine)
    {
        var random = new DeterministicRandom(SeedHelper.Combine(baseSeed, SeedHelper.FromString("fallback")));
        int index = random.NextInt(SafeFallbacks.Length);
        for (int i = 0; i < SafeFallbacks.Length; i++)
        {
            string candidate = SafeFallbacks[(index + i) % SafeFallbacks.Length];
            if (!LinesEqual(candidate, previousLine))
            {
                return candidate;
            }
        }

        return SafeFallbacks[0];
    }

    private static bool HasAddressMarker(string word)
    {
        for (int i = 0; i < AddressMarkers.Length; i++)
        {
            if (word.IndexOf(AddressMarkers[i], StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    private static bool LinesEqual(string a, string? b)
        => b != null && string.Equals(a, b, StringComparison.Ordinal);

    private static Dictionary<string, MarkovChain> CreateBuiltInChains()
    {
        var chains = new Dictionary<string, MarkovChain>(StringComparer.Ordinal);
        foreach (string tag in FanEventTags.All)
        {
            chains[tag] = MarkovChain.Train(FanCompanionCorpus.ForContext(tag));
        }

        return chains;
    }
}
