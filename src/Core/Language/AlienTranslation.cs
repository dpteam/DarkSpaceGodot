using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Language;

/// <summary>Класс предмета-переводчика: от отсутствия до артефактного всеязычного.</summary>
public enum AlienTranslatorTier
{
    /// <summary>Переводчика нет: alien-текст показывается как есть.</summary>
    None = 0,

    /// <summary>Класс I: базовые слова и имена, только частичное понимание.</summary>
    ClassI = 1,

    /// <summary>Класс II: шире словарь, появляются полностью понятные слова.</summary>
    ClassII = 2,

    /// <summary>Класс III: большинство обиходных слов понятно.</summary>
    ClassIII = 3,

    /// <summary>Класс IV: почти полный словарь с редкими пробелами.</summary>
    ClassIV = 4,

    /// <summary>Класс V: полный словарь, редкие ошибки.</summary>
    ClassV = 5,

    /// <summary>Артефактный переводчик: понимает все слова любого языка.</summary>
    Artifact = 6,
}

/// <summary>Уровень понимания слова или фразы: неизвестно / частично / полностью.</summary>
public enum AlienTranslationLevel
{
    /// <summary>Перевод недоступен — показывается alien-текст как есть.</summary>
    Unknown = 0,

    /// <summary>Перевод неточен или неполон (предположение).</summary>
    Partial = 1,

    /// <summary>Перевод полный и точный.</summary>
    Full = 2,
}

/// <summary>Порог покрытия слова переводчиком данного класса.</summary>
/// <param name="Tier">Класс переводчика.</param>
/// <param name="Roman">Короткое обозначение класса (I…V, АРТ, —).</param>
/// <param name="RussianName">Русское название для интерфейса.</param>
/// <param name="PartialThresholdPermille">Порог частичного понимания (рейтинг слова &lt; порога).</param>
/// <param name="FullThresholdPermille">Порог полного понимания (рейтинг слова &lt; порога).</param>
public sealed record AlienTranslatorTierProfile(
    AlienTranslatorTier Tier,
    string Roman,
    string RussianName,
    int PartialThresholdPermille,
    int FullThresholdPermille)
{
    /// <summary>Является ли класс артефактным переводчиком.</summary>
    public bool IsArtifact => Tier == AlienTranslatorTier.Artifact;
}

/// <summary>
/// Детерминированный каталог классов переводчиков и оценка покрытия слов.
/// </summary>
/// <remarks>
/// Каждое слово получает рейтинг 0…999 из сида языка и ключа значения; чем ниже рейтинг,
/// тем легче оно даётся переводчику. Базовые слова (цена, покупка, рынок, имя, корабль и т.п.)
/// получают скидку к рейтингу. Пороги классов монотонно растут, поэтому повышение класса
/// переводчика может только повысить уровень понимания (Unknown → Partial → Full), но не понизить.
/// </remarks>
public static class AlienTranslatorCatalog
{
    /// <summary>Скидка к рейтингу базового слова (в процентах от исходного рейтинга).</summary>
    public const int BasicWordRatingPercent = 60;

    private static readonly AlienTranslatorTierProfile[] ProfilesValue =
    {
        new(AlienTranslatorTier.None, "—", "Без переводчика", 0, 0),
        new(AlienTranslatorTier.ClassI, "I", "Переводчик I класса", 220, 0),
        new(AlienTranslatorTier.ClassII, "II", "Переводчик II класса", 480, 120),
        new(AlienTranslatorTier.ClassIII, "III", "Переводчик III класса", 740, 360),
        new(AlienTranslatorTier.ClassIV, "IV", "Переводчик IV класса", 920, 680),
        new(AlienTranslatorTier.ClassV, "V", "Переводчик V класса", 990, 900),
        new(AlienTranslatorTier.Artifact, "АРТ", "Артефактный переводчик", 1000, 1000),
    };

    private static readonly IReadOnlyList<AlienTranslatorTierProfile> ProfilesReadOnly =
        Array.AsReadOnly(ProfilesValue);

    private static readonly string[] BasicMeanings =
    {
        "price", "buy", "give", "good", "market", "name", "you", "i", "where",
        "ship", "gate", "death", "friend", "food",
    };

    /// <summary>Все профили классов переводчиков в порядке возрастания.</summary>
    public static IReadOnlyList<AlienTranslatorTierProfile> Profiles => ProfilesReadOnly;

    /// <summary>Проверяет, что класс переводчика определён.</summary>
    /// <param name="tier">Класс переводчика.</param>
    public static bool IsDefined(AlienTranslatorTier tier)
        => Enum.IsDefined(typeof(AlienTranslatorTier), tier);

    /// <summary>Возвращает профиль класса переводчика.</summary>
    /// <param name="tier">Класс переводчика.</param>
    /// <exception cref="AlienLanguageException">Если класс не определён.</exception>
    public static AlienTranslatorTierProfile Profile(AlienTranslatorTier tier)
    {
        if (!IsDefined(tier))
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                $"Неизвестный класс переводчика: {(int)tier}.");
        }

        return ProfilesValue[(int)tier];
    }

    /// <summary>Короткое обозначение класса (I…V, АРТ, —).</summary>
    /// <param name="tier">Класс переводчика.</param>
    public static string Roman(AlienTranslatorTier tier) => Profile(tier).Roman;

    /// <summary>Русское название класса переводчика.</summary>
    /// <param name="tier">Класс переводчика.</param>
    public static string RussianName(AlienTranslatorTier tier) => Profile(tier).RussianName;

    /// <summary>Строка для интерфейса: «III · Переводчик III класса».</summary>
    /// <param name="tier">Класс переводчика.</param>
    public static string Describe(AlienTranslatorTier tier)
    {
        AlienTranslatorTierProfile profile = Profile(tier);
        return profile.Roman + " · " + profile.RussianName;
    }

    /// <summary>Циклически переключает класс переводчика (например, для UI-кнопки).</summary>
    /// <param name="tier">Текущий класс.</param>
    /// <param name="step">Шаг переключения (+1 / -1).</param>
    public static AlienTranslatorTier Cycle(AlienTranslatorTier tier, int step)
    {
        int count = ProfilesValue.Length;
        int current = IsDefined(tier) ? (int)tier : 0;
        int next = ((current + step) % count + count) % count;
        return (AlienTranslatorTier)next;
    }

    /// <summary>Разбирает имя класса переводчика (без учёта регистра).</summary>
    /// <param name="value">Строка из JSON.</param>
    /// <param name="tier">Результат разбора.</param>
    /// <returns><see langword="true"/>, если класс известен.</returns>
    public static bool TryParse(string? value, out AlienTranslatorTier tier)
    {
        tier = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        if (!Enum.TryParse(value, ignoreCase: true, out tier))
        {
            return false;
        }

        return IsDefined(tier);
    }

    /// <summary>Проверяет, является ли значение базовым (лёгким для переводчика).</summary>
    /// <param name="meaning">Стабильный ключ значения.</param>
    public static bool IsBasicMeaning(string meaning)
    {
        ArgumentNullException.ThrowIfNull(meaning);
        foreach (string basic in BasicMeanings)
        {
            if (string.Equals(basic, meaning, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Детерминированный рейтинг сложности слова 0…999 (меньше — легче).</summary>
    /// <param name="language">Язык.</param>
    /// <param name="meaning">Стабильный ключ значения.</param>
    /// <exception cref="ArgumentNullException">Если аргумент равен <see langword="null"/>.</exception>
    public static int WordRatingPermille(AlienLanguage language, string meaning)
    {
        ArgumentNullException.ThrowIfNull(language);
        ArgumentNullException.ThrowIfNull(meaning);
        ulong hash = AlienLanguageSeeds.For(
            language.Seed,
            AlienSeedPurpose.TranslatorPick,
            SeedHelper.FromString(meaning),
            0L,
            0);
        int rating = AlienLanguageSeeds.Permille(hash);
        if (IsBasicMeaning(meaning))
        {
            rating = (rating * BasicWordRatingPercent) / 100;
        }

        return rating;
    }

    /// <summary>Уровень понимания слова одним только переводчиком (без обучения).</summary>
    /// <param name="language">Язык.</param>
    /// <param name="tier">Класс переводчика.</param>
    /// <param name="meaning">Стабильный ключ значения.</param>
    public static AlienTranslationLevel TranslatorLevel(
        AlienLanguage language,
        AlienTranslatorTier tier,
        string meaning)
    {
        ArgumentNullException.ThrowIfNull(language);
        AlienTranslatorTierProfile profile = Profile(tier);
        if (profile.PartialThresholdPermille <= 0)
        {
            return AlienTranslationLevel.Unknown;
        }

        int rating = WordRatingPermille(language, meaning);
        if (profile.FullThresholdPermille > 0 && rating < profile.FullThresholdPermille)
        {
            return AlienTranslationLevel.Full;
        }

        return rating < profile.PartialThresholdPermille
            ? AlienTranslationLevel.Partial
            : AlienTranslationLevel.Unknown;
    }
}

/// <summary>Перевод одного слова с указанием источника понимания.</summary>
/// <param name="Meaning">Стабильный ключ значения (или <c>particle.*</c>).</param>
/// <param name="Form">Alien-форма слова.</param>
/// <param name="RussianGloss">Русский глосс.</param>
/// <param name="Level">Итоговый уровень понимания.</param>
/// <param name="ConfidencePercent">Уверенность перевода: 0 / 50 / 100.</param>
/// <param name="FromTranslator">Слово понято благодаря переводчику.</param>
/// <param name="FromLearner">Слово изучено учеником.</param>
/// <param name="Discoveries">Сколько раз слово встречалось/изучалось.</param>
/// <param name="IsParticle">Служебная ли это частица.</param>
public sealed record AlienWordTranslation(
    string Meaning,
    string Form,
    string RussianGloss,
    AlienTranslationLevel Level,
    int ConfidencePercent,
    bool FromTranslator,
    bool FromLearner,
    int Discoveries,
    bool IsParticle)
{
    /// <summary>Понятно ли слово хотя бы частично.</summary>
    public bool IsKnown => Level != AlienTranslationLevel.Unknown;

    /// <summary>Возвращает стабильную подпись перевода слова.</summary>
    public string Signature()
    {
        var builder = new StringBuilder(64);
        builder.Append(Meaning);
        builder.Append('|');
        builder.Append(Form);
        builder.Append('|');
        builder.Append((int)Level);
        builder.Append('|');
        builder.Append(ConfidencePercent.ToString(CultureInfo.InvariantCulture));
        builder.Append('|');
        builder.Append(FromTranslator ? '1' : '0');
        builder.Append(FromLearner ? '1' : '0');
        return builder.ToString();
    }
}

/// <summary>Результат перевода фразы с учётом класса переводчика и прогресса обучения.</summary>
/// <param name="Key">Ключ фразы книги фраз.</param>
/// <param name="Category">Категория фразы.</param>
/// <param name="Alien">Alien-текст без пунктуации.</param>
/// <param name="Russian">Полный эталонный русский перевод.</param>
/// <param name="Literal">Буквальный подстрочник.</param>
/// <param name="Phonemes">Произношение (фонемная строка).</param>
/// <param name="DisplayRussian">Что показывать игроку: перевод, частичный перевод или alien-текст.</param>
/// <param name="Level">Итоговый уровень понимания фразы.</param>
/// <param name="CoveragePercent">Покрытие знаменательных слов 0…100.</param>
/// <param name="IsInexact">Перевод неточен (частичное понимание).</param>
/// <param name="IsGuess">Перевод является предположением.</param>
/// <param name="Note">Русская пометка для интерфейса.</param>
/// <param name="Words">Переводы слов фразы в порядке произношения.</param>
public sealed record AlienPhraseTranslation(
    string Key,
    AlienPhraseCategory Category,
    string Alien,
    string Russian,
    string Literal,
    string Phonemes,
    string DisplayRussian,
    AlienTranslationLevel Level,
    int CoveragePercent,
    bool IsInexact,
    bool IsGuess,
    string Note,
    IReadOnlyList<AlienWordTranslation> Words)
{
    /// <summary>Возвращает стабильную подпись результата перевода.</summary>
    public string Signature()
    {
        var builder = new StringBuilder(160);
        builder.Append(Key);
        builder.Append('|');
        builder.Append((int)Level);
        builder.Append('|');
        builder.Append(CoveragePercent.ToString(CultureInfo.InvariantCulture));
        builder.Append('|');
        builder.Append(DisplayRussian);
        builder.Append('|');
        builder.Append(Note);
        foreach (AlienWordTranslation word in Words)
        {
            builder.Append(';');
            builder.Append(word.Signature());
        }

        return builder.ToString();
    }
}

/// <summary>Результат открытия/повторения слова учеником.</summary>
/// <param name="Meaning">Ключ значения.</param>
/// <param name="Form">Alien-форма.</param>
/// <param name="Discoveries">Накопленное число встреч слова.</param>
/// <param name="IsNew">Слово увидено впервые.</param>
/// <param name="LevelBefore">Уровень изучения до встречи.</param>
/// <param name="LevelAfter">Уровень изучения после встречи.</param>
public sealed record AlienWordDiscovery(
    string Meaning,
    string Form,
    int Discoveries,
    bool IsNew,
    AlienTranslationLevel LevelBefore,
    AlienTranslationLevel LevelAfter);

/// <summary>
/// Прогресс изучения одного инопланетного языка: класс переводчика и выученные слова.
/// </summary>
/// <remarks>
/// <para>
/// Итоговое понимание слова — максимум из уровня переводчика и уровня ученика. Первое
/// обнаружение слова учеником даёт частичное понимание, третье — полное; повторные встречи
/// сверх максимума не учитываются. Все решения детерминированы и не зависят от часов/ГПСЧ.
/// </para>
/// <para>
/// Экземпляр не потокобезопасен и не является частью <c>WorldSimulation</c>; для сохранения
/// используйте <see cref="AlienLearningSaveState"/> или <see cref="AlienLanguageLearningState"/>.
/// </para>
/// </remarks>
public sealed class AlienLanguageLearning
{
    /// <summary>Сколько встреч с словом нужно для частичного понимания учеником.</summary>
    public const int DiscoveriesForPartial = 1;

    /// <summary>Сколько встреч с словом нужно для полного понимания учеником.</summary>
    public const int DiscoveriesForFull = 3;

    /// <summary>Максимальное учитываемое число встреч слова.</summary>
    public const int MaxDiscoveries = 99;

    private readonly SortedDictionary<string, int> _discoveries = new(StringComparer.Ordinal);

    /// <summary>Создаёт прогресс для языка с указанным классом переводчика.</summary>
    /// <param name="language">Язык (не <see langword="null"/>).</param>
    /// <param name="tier">Начальный класс переводчика.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="language"/> равен <see langword="null"/>.</exception>
    /// <exception cref="AlienLanguageException">Если класс переводчика неизвестен.</exception>
    public AlienLanguageLearning(AlienLanguage language, AlienTranslatorTier tier = AlienTranslatorTier.None)
    {
        ArgumentNullException.ThrowIfNull(language);
        AlienTranslatorCatalog.Profile(tier);
        LanguageSeed = language.Seed;
        Archetype = language.Archetype;
        RaceIndex = language.RaceIndex;
        TranslatorTier = tier;
    }

    /// <summary>Сид языка, к которому относится прогресс.</summary>
    public ulong LanguageSeed { get; }

    /// <summary>Архетип расы языка.</summary>
    public RaceArchetype Archetype { get; }

    /// <summary>Индекс расы в галактике.</summary>
    public int RaceIndex { get; }

    /// <summary>Текущий класс переводчика.</summary>
    public AlienTranslatorTier TranslatorTier { get; private set; }

    /// <summary>Сколько слов хотя бы раз обнаружено учеником.</summary>
    public int LearnedWordCount => _discoveries.Count;

    /// <summary>Сколько слов ученик знает полностью.</summary>
    public int MasteredWordCount
    {
        get
        {
            int count = 0;
            foreach (int discoveries in _discoveries.Values)
            {
                if (LevelForCount(discoveries) == AlienTranslationLevel.Full)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Копия карты «ключ значения → число встреч» в стабильном порядке ключей.</summary>
    public IReadOnlyDictionary<string, int> Discoveries
    {
        get
        {
            var copy = new Dictionary<string, int>(_discoveries.Count, StringComparer.Ordinal);
            foreach (KeyValuePair<string, int> pair in _discoveries)
            {
                copy.Add(pair.Key, pair.Value);
            }

            return copy;
        }
    }

    /// <summary>Устанавливает класс переводчика.</summary>
    /// <param name="tier">Новый класс.</param>
    /// <exception cref="AlienLanguageException">Если класс неизвестен.</exception>
    public void SetTranslatorTier(AlienTranslatorTier tier)
    {
        AlienTranslatorCatalog.Profile(tier);
        TranslatorTier = tier;
    }

    /// <summary>Циклически переключает класс переводчика и возвращает новый класс.</summary>
    /// <param name="step">Шаг переключения (+1 / -1).</param>
    public AlienTranslatorTier CycleTranslatorTier(int step)
    {
        TranslatorTier = AlienTranslatorCatalog.Cycle(TranslatorTier, step);
        return TranslatorTier;
    }

    /// <summary>Сбрасывает переводчик и весь прогресс изучения.</summary>
    public void Reset()
    {
        _discoveries.Clear();
        TranslatorTier = AlienTranslatorTier.None;
    }

    /// <summary>Уровень понимания слова только учеником (без переводчика).</summary>
    /// <param name="meaning">Ключ значения.</param>
    public AlienTranslationLevel LearnerLevel(string meaning)
    {
        ArgumentNullException.ThrowIfNull(meaning);
        return _discoveries.TryGetValue(meaning, out int count)
            ? LevelForCount(count)
            : AlienTranslationLevel.Unknown;
    }

    /// <summary>Итоговый уровень понимания слова: максимум из переводчика и ученика.</summary>
    /// <param name="language">Язык.</param>
    /// <param name="meaning">Ключ значения.</param>
    public AlienTranslationLevel EffectiveLevel(AlienLanguage language, string meaning)
    {
        EnsureLanguage(language);
        ArgumentNullException.ThrowIfNull(meaning);
        AlienTranslationLevel translator = AlienTranslatorCatalog.TranslatorLevel(language, TranslatorTier, meaning);
        AlienTranslationLevel learner = LearnerLevel(meaning);
        return translator >= learner ? translator : learner;
    }

    /// <summary>Открывает или повторяет слово (по ключу значения или alien-форме).</summary>
    /// <param name="language">Язык.</param>
    /// <param name="wordOrMeaning">Ключ значения либо романизированная форма корня.</param>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    /// <exception cref="AlienLanguageException">Если язык не совпадает или слово не найдено.</exception>
    public AlienWordDiscovery DiscoverWord(AlienLanguage language, string wordOrMeaning)
    {
        EnsureLanguage(language);
        ArgumentNullException.ThrowIfNull(wordOrMeaning);
        AlienRoot root = ResolveRoot(language, wordOrMeaning);
        int before = _discoveries.TryGetValue(root.Meaning, out int existing) ? existing : 0;
        int after = Math.Min(MaxDiscoveries, before + 1);
        _discoveries[root.Meaning] = after;
        AlienTranslationLevel levelBefore = LevelForCount(before);
        AlienTranslationLevel levelAfter = LevelForCount(after);
        return new AlienWordDiscovery(root.Meaning, root.Form, after, before == 0, levelBefore, levelAfter);
    }

    /// <summary>Открывает все знакомые лексикону слова из alien-текста (по одному разу за вхождение).</summary>
    /// <param name="language">Язык.</param>
    /// <param name="alienText">Alien-текст (допустима пунктуация).</param>
    /// <exception cref="AlienLanguageException">Если текст пуст или язык не совпадает.</exception>
    public IReadOnlyList<AlienWordDiscovery> DiscoverWordsFromText(AlienLanguage language, string alienText)
    {
        EnsureLanguage(language);
        if (string.IsNullOrWhiteSpace(alienText))
        {
            throw AlienLanguageMessages.Exception(AlienErrorCode.EmptyText);
        }

        var results = new List<AlienWordDiscovery>();
        string[] tokens = alienText.Split(
            new[] { ' ', '\t', '\r', '\n' },
            StringSplitOptions.RemoveEmptyEntries);
        foreach (string raw in tokens)
        {
            string token = raw.Trim('.', ',', '?', '!', ';', ':', '(', ')', '[', ']', '"', '\'');
            if (token.Length == 0)
            {
                continue;
            }

            AlienRoot? root = FindRootByForm(language, token);
            if (root != null)
            {
                results.Add(DiscoverWord(language, root.Meaning));
            }
        }

        return results.AsReadOnly();
    }

    /// <summary>Открывает все знаменательные слова фразы книги фраз (частицы пропускаются).</summary>
    /// <param name="language">Язык.</param>
    /// <param name="entry">Фраза книги фраз.</param>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    /// <exception cref="AlienLanguageException">Если язык не совпадает или слово не найдено.</exception>
    public IReadOnlyList<AlienWordDiscovery> DiscoverEntry(AlienLanguage language, AlienPhrasebookEntry entry)
    {
        EnsureLanguage(language);
        ArgumentNullException.ThrowIfNull(entry);
        var results = new List<AlienWordDiscovery>(entry.Words.Count);
        foreach (AlienPhrasebookWord word in entry.Words)
        {
            if (word.IsParticle)
            {
                continue;
            }

            results.Add(DiscoverWord(language, word.Meaning));
        }

        return results.AsReadOnly();
    }

    /// <summary>Переводит одно слово с учётом переводчика и обучения.</summary>
    /// <param name="language">Язык.</param>
    /// <param name="meaning">Ключ значения корня.</param>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    /// <exception cref="AlienLanguageException">Если язык не совпадает или значения нет в лексиконе.</exception>
    public AlienWordTranslation TranslateWord(AlienLanguage language, string meaning)
    {
        EnsureLanguage(language);
        ArgumentNullException.ThrowIfNull(meaning);
        AlienRoot root = language.Lexicon.Root(meaning)
            ?? throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidWord,
                $"В лексиконе нет значения «{meaning}».");
        int discoveries = _discoveries.TryGetValue(root.Meaning, out int count) ? count : 0;
        AlienTranslationLevel translator = AlienTranslatorCatalog.TranslatorLevel(language, TranslatorTier, root.Meaning);
        AlienTranslationLevel learner = LevelForCount(discoveries);
        AlienTranslationLevel effective = translator >= learner ? translator : learner;
        return new AlienWordTranslation(
            root.Meaning,
            root.Form,
            root.RussianGloss,
            effective,
            ConfidenceFor(effective),
            translator != AlienTranslationLevel.Unknown,
            learner != AlienTranslationLevel.Unknown,
            discoveries,
            false);
    }

    /// <summary>Переводит фразу книги фраз с частичным раскрытием и пометками неточности.</summary>
    /// <param name="language">Язык.</param>
    /// <param name="entry">Фраза книги фраз.</param>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    /// <exception cref="AlienLanguageException">Если язык не совпадает или слово отсутствует в лексиконе.</exception>
    public AlienPhraseTranslation TranslatePhrase(AlienLanguage language, AlienPhrasebookEntry entry)
    {
        EnsureLanguage(language);
        ArgumentNullException.ThrowIfNull(entry);

        var translations = new AlienWordTranslation[entry.Words.Count];
        int contentCount = 0;
        int score = 0;
        bool allFull = true;
        bool anyKnown = false;
        for (int index = 0; index < entry.Words.Count; index++)
        {
            AlienPhrasebookWord word = entry.Words[index];
            if (word.IsParticle)
            {
                continue;
            }

            AlienWordTranslation translation = TranslateWord(language, word.Meaning);
            translations[index] = translation;
            contentCount++;
            if (translation.Level == AlienTranslationLevel.Full)
            {
                score += 100;
                anyKnown = true;
            }
            else if (translation.Level == AlienTranslationLevel.Partial)
            {
                score += 50;
                allFull = false;
                anyKnown = true;
            }
            else
            {
                allFull = false;
            }
        }

        AlienTranslationLevel phraseLevel;
        if (contentCount == 0 || (!anyKnown && !allFull))
        {
            phraseLevel = AlienTranslationLevel.Unknown;
        }
        else
        {
            phraseLevel = allFull ? AlienTranslationLevel.Full : AlienTranslationLevel.Partial;
        }

        int coverage = contentCount == 0 ? 0 : score / contentCount;
        int particleConfidence = ConfidenceFor(phraseLevel);
        for (int index = 0; index < entry.Words.Count; index++)
        {
            AlienPhrasebookWord word = entry.Words[index];
            if (!word.IsParticle)
            {
                continue;
            }

            translations[index] = new AlienWordTranslation(
                word.Meaning,
                word.Form,
                word.RussianGloss,
                phraseLevel,
                particleConfidence,
                false,
                false,
                0,
                true);
        }

        var wordList = new List<AlienWordTranslation>(translations.Length);
        foreach (AlienWordTranslation translation in translations)
        {
            wordList.Add(translation);
        }

        string displayRussian;
        string note;
        switch (phraseLevel)
        {
            case AlienTranslationLevel.Full:
                displayRussian = entry.Russian;
                note = "перевод полный";
                break;
            case AlienTranslationLevel.Partial:
                displayRussian = BuildPartialRussian(entry, translations);
                note = "перевод неточен (предположение)";
                break;
            default:
                displayRussian = entry.Alien;
                note = "перевод недоступен — текст как есть";
                break;
        }

        return new AlienPhraseTranslation(
            entry.Key,
            entry.Category,
            entry.Alien,
            entry.Russian,
            entry.Literal,
            entry.Phonemes,
            displayRussian,
            phraseLevel,
            coverage,
            phraseLevel == AlienTranslationLevel.Partial,
            phraseLevel == AlienTranslationLevel.Partial,
            note,
            wordList.AsReadOnly());
    }

    /// <summary>Восстанавливает число встреч слова из сохранения (без повторной валидации формы).</summary>
    /// <param name="language">Язык.</param>
    /// <param name="meaning">Ключ значения.</param>
    /// <param name="discoveries">Число встреч.</param>
    internal void RestoreDiscoveries(AlienLanguage language, string meaning, int discoveries)
    {
        EnsureLanguage(language);
        AlienRoot root = language.Lexicon.Root(meaning)
            ?? throw AlienLanguageMessages.Exception(
                AlienErrorCode.CorruptData,
                $"В лексиконе нет значения «{meaning}» из сохранения.");
        _discoveries[root.Meaning] = Math.Clamp(discoveries, DiscoveriesForPartial, MaxDiscoveries);
    }

    /// <summary>Уровень понимания учеником по числу встреч слова.</summary>
    /// <param name="discoveries">Число встреч.</param>
    public static AlienTranslationLevel LevelForCount(int discoveries)
    {
        if (discoveries >= DiscoveriesForFull)
        {
            return AlienTranslationLevel.Full;
        }

        return discoveries >= DiscoveriesForPartial
            ? AlienTranslationLevel.Partial
            : AlienTranslationLevel.Unknown;
    }

    /// <summary>Уверенность перевода в процентах по уровню понимания.</summary>
    /// <param name="level">Уровень понимания.</param>
    public static int ConfidenceFor(AlienTranslationLevel level) => level switch
    {
        AlienTranslationLevel.Full => 100,
        AlienTranslationLevel.Partial => 50,
        _ => 0,
    };

    private void EnsureLanguage(AlienLanguage language)
    {
        ArgumentNullException.ThrowIfNull(language);
        if (language.Seed != LanguageSeed
            || language.Archetype != Archetype
            || language.RaceIndex != RaceIndex)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                "Язык не соответствует прогрессу изучения.");
        }
    }

    private static AlienRoot ResolveRoot(AlienLanguage language, string wordOrMeaning)
    {
        string trimmed = wordOrMeaning.Trim();
        if (trimmed.Length == 0)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidWord,
                "Пустое слово нельзя открыть.");
        }

        AlienRoot? byMeaning = language.Lexicon.Root(trimmed);
        if (byMeaning != null)
        {
            return byMeaning;
        }

        return FindRootByForm(language, trimmed)
            ?? throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidWord,
                $"В лексиконе нет слова «{wordOrMeaning}».");
    }

    private static AlienRoot? FindRootByForm(AlienLanguage language, string form)
    {
        foreach (AlienRoot root in language.Lexicon.Roots)
        {
            if (string.Equals(root.Form, form, StringComparison.OrdinalIgnoreCase))
            {
                return root;
            }
        }

        return null;
    }

    private static string BuildPartialRussian(
        AlienPhrasebookEntry entry,
        AlienWordTranslation[] translations)
    {
        var builder = new StringBuilder();
        for (int index = 0; index < entry.Words.Count; index++)
        {
            if (entry.Words[index].IsParticle)
            {
                continue;
            }

            AlienWordTranslation translation = translations[index];
            if (builder.Length > 0)
            {
                builder.Append(' ');
            }

            switch (translation.Level)
            {
                case AlienTranslationLevel.Full:
                    builder.Append(translation.RussianGloss);
                    break;
                case AlienTranslationLevel.Partial:
                    builder.Append(translation.RussianGloss);
                    builder.Append('?');
                    break;
                default:
                    builder.Append('[');
                    builder.Append(translation.Form);
                    builder.Append(']');
                    break;
            }
        }

        if (entry.IsQuestion)
        {
            builder.Append(" ?");
        }

        return builder.ToString();
    }
}
