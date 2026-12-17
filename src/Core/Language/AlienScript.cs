using System;
using System.Collections.Generic;
using System.Text;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Language;

/// <summary>Строка транскрипции: слова в логическом порядке и визуальный индекс строки.</summary>
/// <param name="LineIndex">Логический номер строки (сверху вниз).</param>
/// <param name="VisualLineIndex">Визуальный номер строки/столбца с учётом направления.</param>
/// <param name="Words">Слова строки; каждое слово — последовательность ключей глифов.</param>
public sealed record AlienTranscriptionRow(
    int LineIndex,
    int VisualLineIndex,
    IReadOnlyList<IReadOnlyList<string>> Words)
{
    /// <summary>Все ключи глифов строки в логическом порядке.</summary>
    public IReadOnlyList<string> GlyphKeys
    {
        get
        {
            var keys = new List<string>();
            foreach (IReadOnlyList<string> word in Words)
            {
                keys.AddRange(word);
            }

            return keys.AsReadOnly();
        }
    }

    /// <summary>Число глифов в строке.</summary>
    public int GlyphCount => GlyphKeys.Count;
}

/// <summary>
/// Результат транскрипции текста: строки, логический и визуальный порядок глифов.
/// </summary>
/// <param name="Source">Исходный романизированный текст.</param>
/// <param name="Direction">Направление письма.</param>
/// <param name="Rows">Строки транскрипции.</param>
public sealed record AlienTranscription(
    string Source,
    AlienScriptDirection Direction,
    IReadOnlyList<AlienTranscriptionRow> Rows)
{
    /// <summary>Число глифов во всём тексте.</summary>
    public int GlyphCount
    {
        get
        {
            int count = 0;
            foreach (AlienTranscriptionRow row in Rows)
            {
                count += row.GlyphCount;
            }

            return count;
        }
    }

    /// <summary>Число слов во всём тексте.</summary>
    public int WordCount
    {
        get
        {
            int count = 0;
            foreach (AlienTranscriptionRow row in Rows)
            {
                count += row.Words.Count;
            }

            return count;
        }
    }

    /// <summary>Ключи глифов в логическом порядке чтения (строка за строкой).</summary>
    public IReadOnlyList<string> LogicalGlyphKeys
    {
        get
        {
            var keys = new List<string>(GlyphCount);
            foreach (AlienTranscriptionRow row in Rows)
            {
                keys.AddRange(row.GlyphKeys);
            }

            return keys.AsReadOnly();
        }
    }

    /// <summary>
    /// Ключи глифов в визуальном порядке отрисовки: RTL разворачивает каждую строку,
    /// вертикальное письмо идёт столбцами справа налево.
    /// </summary>
    public IReadOnlyList<string> VisualGlyphKeys
    {
        get
        {
            var keys = new List<string>(GlyphCount);
            if (Direction == AlienScriptDirection.VerticalTopDown)
            {
                for (int i = Rows.Count - 1; i >= 0; i--)
                {
                    keys.AddRange(Rows[i].GlyphKeys);
                }

                return keys.AsReadOnly();
            }

            foreach (AlienTranscriptionRow row in Rows)
            {
                IReadOnlyList<string> glyphKeys = row.GlyphKeys;
                if (Direction == AlienScriptDirection.RightToLeft)
                {
                    for (int i = glyphKeys.Count - 1; i >= 0; i--)
                    {
                        keys.Add(glyphKeys[i]);
                    }
                }
                else
                {
                    keys.AddRange(glyphKeys);
                }
            }

            return keys.AsReadOnly();
        }
    }
}

/// <summary>
/// Письменность инопланетного языка: стиль, направление, варианты начертаний, глифы и метрики.
/// </summary>
/// <remarks>
/// <para>
/// Генерация детерминирована по сиду. Стиль, направление и параметры вариантов зависят только
/// от сида (не от расы), а набор фонемных глифов — от переданной фонологии, чтобы один и тот же
/// сид давал согласованные язык, шрифт и голос.
/// </para>
/// <para>
/// Глифы хранятся как нормализованные векторные пути без Godot: линии, кривые Безье и точки.
/// Растеризация в 1-бит/альфа-битмап выполняет <see cref="AlienGlyphAtlas"/>.
/// </para>
/// </remarks>
public sealed record AlienScript(
    ulong Seed,
    AlienGlyphStyle PrimaryStyle,
    AlienScriptDirection Direction,
    IReadOnlyList<AlienScriptVariant> Variants,
    AlienGlyphMetrics Metrics,
    float LetterSpacing,
    float LineHeight,
    bool WordsJoined,
    IReadOnlyList<AlienGlyph> Glyphs,
    IReadOnlyList<IReadOnlyList<AlienGlyph>> VariantGlyphs)
{
    /// <summary>Генерирует письменность по сиду (фонология выводится из того же сида).</summary>
    /// <param name="seed">Сид языка/письменности.</param>
    public static AlienScript Generate(ulong seed)
        => Generate(seed, AlienPhonology.Generate(seed));

    /// <summary>Генерирует письменность по сиду и фонологии языка.</summary>
    /// <param name="seed">Сид языка/письменности.</param>
    /// <param name="phonology">Фонология, для которой нужны фонемные глифы.</param>
    public static AlienScript Generate(ulong seed, AlienPhonology phonology)
    {
        ArgumentNullException.ThrowIfNull(phonology);
        phonology.Validate();

        var random = new DeterministicRandom(SeedHelper.Combine(seed, "script"));
        RaceArchetype styleHint = AlienLanguageCatalog.PickArchetype(
            AlienLanguageSeeds.For(seed, AlienSeedPurpose.ScriptStylePick, 0UL, 0L, 0));
        AlienArchetypeProfile profile = AlienLanguageCatalog.Profile(styleHint);

        AlienGlyphStyle primaryStyle = profile.Styles[random.NextInt(profile.Styles.Count)];
        int variantCount = random.NextInt(3, 6);
        IReadOnlyList<AlienScriptVariant> variants = BuildVariants(primaryStyle, variantCount, random);
        AlienScriptDirection direction = (AlienScriptDirection)random.NextInt(0, 3);
        AlienGlyphMetrics metrics = new(
            1f,
            AlienLanguageSeeds.Range(
                AlienLanguageSeeds.For(seed, AlienSeedPurpose.ScriptStylePick, 1UL, 0L, 0), 0.72f, 0.84f),
            AlienLanguageSeeds.Range(
                AlienLanguageSeeds.For(seed, AlienSeedPurpose.ScriptStylePick, 2UL, 0L, 0), 0.16f, 0.26f),
            AlienLanguageSeeds.Range(
                AlienLanguageSeeds.For(seed, AlienSeedPurpose.ScriptStylePick, 3UL, 0L, 0), 0.74f, 0.82f),
            AlienLanguageSeeds.Range(
                AlienLanguageSeeds.For(seed, AlienSeedPurpose.ScriptStylePick, 4UL, 0L, 0), 1.04f, 1.24f),
            AlienLanguageSeeds.Range(
                AlienLanguageSeeds.For(seed, AlienSeedPurpose.ScriptStylePick, 5UL, 0L, 0), 0.62f, 0.84f));
        float letterSpacing = AlienLanguageSeeds.Range(
            AlienLanguageSeeds.For(seed, AlienSeedPurpose.ScriptStylePick, 6UL, 0L, 0), 0.02f, 0.1f);
        bool wordsJoined = variants[0].IsConnected && random.NextDouble() < 0.6;
        IReadOnlyList<GlyphSpec> specs = BuildGlyphSpecs(phonology, random);

        var variantGlyphs = new List<IReadOnlyList<AlienGlyph>>(variants.Count);
        foreach (AlienScriptVariant variant in variants)
        {
            variantGlyphs.Add(BuildGlyphs(specs, variant, seed));
        }

        var script = new AlienScript(
            seed,
            primaryStyle,
            direction,
            variants,
            metrics,
            letterSpacing,
            metrics.LineHeight,
            wordsJoined,
            variantGlyphs[0],
            variantGlyphs.AsReadOnly());
        script.Validate();
        return script;
    }

    /// <summary>Проверяет инварианты письменности.</summary>
    /// <exception cref="AlienLanguageException">Если письменность некорректна.</exception>
    public void Validate()
    {
        if (Variants.Count is < 3 or > 5)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidGlyph,
                $"Ожидалось 3…5 вариантов начертания, найдено {Variants.Count}.");
        }

        if (VariantGlyphs.Count != Variants.Count || Glyphs.Count == 0)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidGlyph,
                "Наборы глифов не соответствуют вариантам начертания.");
        }

        var variantKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (AlienGlyph glyph in Glyphs)
        {
            if (!variantKeys.Add(glyph.Key) || glyph.IsEmpty || !glyph.IsFinite)
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.InvalidGlyph,
                    $"Некорректный или повторный глиф: {glyph.Key}.");
            }
        }

        if (LineHeight < 0.8f || LetterSpacing < 0f)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidGlyph,
                "Метрики строки или межбуквенный интервал некорректны.");
        }
    }

    /// <summary>Возвращает вариант начертания по индексу.</summary>
    /// <param name="variantIndex">Индекс варианта (0 — основной).</param>
    /// <exception cref="AlienLanguageException">Если индекс вне диапазона.</exception>
    public AlienScriptVariant Variant(int variantIndex)
    {
        if (variantIndex < 0 || variantIndex >= Variants.Count)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                $"Индекс варианта вне диапазона: {variantIndex}.");
        }

        return Variants[variantIndex];
    }

    /// <summary>Ищет глиф по ключу.</summary>
    /// <param name="key">Ключ глифа.</param>
    /// <param name="variantIndex">Индекс варианта.</param>
    /// <returns>Глиф или <see langword="null"/>.</returns>
    public AlienGlyph? FindGlyph(string key, int variantIndex = 0)
    {
        if (string.IsNullOrEmpty(key) || variantIndex < 0 || variantIndex >= VariantGlyphs.Count)
        {
            return null;
        }

        foreach (AlienGlyph glyph in VariantGlyphs[variantIndex])
        {
            if (string.Equals(glyph.Key, key, StringComparison.Ordinal))
            {
                return glyph;
            }
        }

        return null;
    }

    /// <summary>Возвращает глиф по ключу или бросает типизированную ошибку.</summary>
    /// <param name="key">Ключ глифа.</param>
    /// <param name="variantIndex">Индекс варианта.</param>
    /// <exception cref="AlienLanguageException">Если глиф не найден.</exception>
    public AlienGlyph RequireGlyph(string key, int variantIndex = 0)
    {
        AlienGlyph? glyph = FindGlyph(key, variantIndex);
        if (glyph == null)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.UnknownGlyph,
                $"Глиф «{key}» не найден.");
        }

        return glyph;
    }

    /// <summary>Возвращает последовательность глифов для слова.</summary>
    /// <param name="word">Романизированное слово (без пробелов).</param>
    /// <param name="variantIndex">Индекс варианта.</param>
    /// <exception cref="AlienLanguageException">Если слово пустое или содержит неподдерживаемый символ.</exception>
    public IReadOnlyList<AlienGlyph> GlyphsFor(string word, int variantIndex = 0)
    {
        if (string.IsNullOrWhiteSpace(word))
        {
            throw AlienLanguageMessages.Exception(AlienErrorCode.EmptyText);
        }

        if (variantIndex < 0 || variantIndex >= VariantGlyphs.Count)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidParameter,
                $"Индекс варианта вне диапазона: {variantIndex}.");
        }

        var result = new List<AlienGlyph>(word.Length);
        int index = 0;
        while (index < word.Length)
        {
            char symbol = char.ToLowerInvariant(word[index]);
            if (symbol == ' ' || symbol == '\t' || symbol == '\r' || symbol == '\n')
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.InvalidWord,
                    "GlyphsFor принимает одно слово без пробелов; для текста используйте Transcribe.");
            }

            AlienPhoneme? phoneme = AlienPhonemeCatalog.FindByRoman(symbol);
            string key;
            if (phoneme != null)
            {
                bool isLong = false;
                if (phoneme.IsVowel
                    && index + 1 < word.Length
                    && char.ToLowerInvariant(word[index + 1]) == symbol)
                {
                    isLong = true;
                    index++;
                }

                key = PhonemeKey(phoneme, isLong);
            }
            else if (symbol is >= 'a' and <= 'z')
            {
                key = "l:" + symbol;
            }
            else
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.UnsupportedCharacter,
                    $"Символ «{symbol}» не поддерживается письменностью.");
            }

            index++;
            AlienGlyph? glyph = FindGlyph(key, variantIndex);
            result.Add(glyph ?? RequireGlyph("x:?", variantIndex));
        }

        return result.AsReadOnly();
    }

    /// <summary>Транскрибирует многострочный текст в глифы с учётом направления письма.</summary>
    /// <param name="text">Романизированный текст (пробелы — границы слов, переводы строк — строки).</param>
    /// <param name="variantIndex">Индекс варианта.</param>
    /// <exception cref="AlienLanguageException">Если текст пуст или содержит неподдерживаемый символ.</exception>
    public AlienTranscription Transcribe(string text, int variantIndex = 0)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw AlienLanguageMessages.Exception(AlienErrorCode.EmptyText);
        }

        string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n');
        var rows = new List<AlienTranscriptionRow>(lines.Length);
        for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
        {
            string[] rawWords = lines[lineIndex].Split(
                new[] { ' ', '\t' },
                StringSplitOptions.RemoveEmptyEntries);
            var words = new List<IReadOnlyList<string>>(rawWords.Length);
            foreach (string word in rawWords)
            {
                IReadOnlyList<AlienGlyph> glyphs = GlyphsFor(word, variantIndex);
                var keys = new List<string>(glyphs.Count);
                foreach (AlienGlyph glyph in glyphs)
                {
                    keys.Add(glyph.Key);
                }

                words.Add(keys.AsReadOnly());
            }

            int visualIndex = Direction == AlienScriptDirection.VerticalTopDown
                ? lines.Length - 1 - lineIndex
                : lineIndex;
            rows.Add(new AlienTranscriptionRow(lineIndex, visualIndex, words.AsReadOnly()));
        }

        return new AlienTranscription(text, Direction, rows.AsReadOnly());
    }

    /// <summary>Строит растровый атлас основного (или заданного) варианта начертания.</summary>
    /// <param name="options">Параметры атласа или <see langword="null"/> для значений по умолчанию.</param>
    /// <param name="variantIndex">Индекс варианта.</param>
    public AlienGlyphAtlas BuildAtlas(AlienAtlasOptions? options = null, int variantIndex = 0)
        => AlienGlyphAtlas.Build(this, options, variantIndex);

    /// <summary>Возвращает стабильную подпись письменности для тестов и сохранения.</summary>
    public string Signature()
    {
        var builder = new StringBuilder(256);
        builder.Append((int)PrimaryStyle);
        builder.Append('|');
        builder.Append((int)Direction);
        builder.Append('|');
        builder.Append(LetterSpacing.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture));
        builder.Append('|');
        foreach (AlienScriptVariant variant in Variants)
        {
            builder.Append((int)variant.Style);
            builder.Append(',');
        }

        builder.Append('|');
        foreach (AlienGlyph glyph in Glyphs)
        {
            builder.Append(glyph.Signature());
            builder.Append(';');
        }

        return builder.ToString();
    }

    private static IReadOnlyList<AlienScriptVariant> BuildVariants(
        AlienGlyphStyle primaryStyle,
        int count,
        DeterministicRandom random)
    {
        var allStyles = (AlienGlyphStyle[])Enum.GetValues(typeof(AlienGlyphStyle));
        var pool = new List<AlienGlyphStyle>(allStyles.Length);
        foreach (AlienGlyphStyle style in allStyles)
        {
            if (style != primaryStyle)
            {
                pool.Add(style);
            }
        }

        random.Shuffle(pool);
        var variants = new List<AlienScriptVariant>(count)
        {
            MakeVariant(0, primaryStyle, random),
        };
        for (int i = 1; i < count; i++)
        {
            AlienGlyphStyle style = pool[(i - 1) % pool.Count];
            variants.Add(MakeVariant(i, style, random));
        }

        return variants.AsReadOnly();
    }

    private static AlienScriptVariant MakeVariant(int index, AlienGlyphStyle style, DeterministicRandom random)
    {
        bool connected = style is AlienGlyphStyle.Flowing or AlienGlyphStyle.ArcWire && random.NextDouble() < 0.7;
        return new AlienScriptVariant(
            index,
            StyleName(style),
            style,
            (float)random.NextDouble() * 0.18f - 0.06f,
            0.05f + ((float)random.NextDouble() * 0.09f),
            (float)random.NextDouble(),
            0.02f + ((float)random.NextDouble() * 0.08f),
            connected);
    }

    private static string StyleName(AlienGlyphStyle style) => style switch
    {
        AlienGlyphStyle.Strokes => "Штриховой",
        AlienGlyphStyle.Runic => "Рунический",
        AlienGlyphStyle.Cuneiform => "Клинописный",
        AlienGlyphStyle.Flowing => "Потоковый",
        AlienGlyphStyle.Geometric => "Геометрический",
        AlienGlyphStyle.DotMatrix => "Точечный",
        AlienGlyphStyle.ArcWire => "Проволочный",
        _ => "Процедурный",
    };

    private static IReadOnlyList<GlyphSpec> BuildGlyphSpecs(AlienPhonology phonology, DeterministicRandom random)
    {
        var specs = new List<GlyphSpec>(96);
        foreach (AlienPhoneme phoneme in AlienPhonemeCatalog.Consonants)
        {
            specs.Add(new GlyphSpec("p:" + phoneme.Code, AlienGlyphKind.Phoneme, phoneme.Code));
        }

        foreach (AlienPhoneme phoneme in AlienPhonemeCatalog.Vowels)
        {
            specs.Add(new GlyphSpec("v:" + phoneme.Code, AlienGlyphKind.Phoneme, phoneme.Code));
            specs.Add(new GlyphSpec("v:" + phoneme.Code + ":", AlienGlyphKind.Phoneme, phoneme.Code));
        }

        var syllables = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int attempts = 0;
        while (syllables.Count < 16 && attempts < 128)
        {
            attempts++;
            AlienPhoneme consonant = phonology.Consonants[random.NextInt(phonology.Consonants.Count)];
            AlienPhoneme vowel = phonology.Vowels[random.NextInt(phonology.Vowels.Count)];
            string syllable = consonant.Roman + vowel.Roman;
            if (seen.Add(syllable))
            {
                syllables.Add(syllable);
            }
        }

        syllables.Sort(StringComparer.Ordinal);
        foreach (string syllable in syllables)
        {
            specs.Add(new GlyphSpec("s:" + syllable, AlienGlyphKind.Syllable, string.Empty));
        }

        for (char letter = 'a'; letter <= 'z'; letter++)
        {
            specs.Add(new GlyphSpec("l:" + letter, AlienGlyphKind.Letter, string.Empty));
        }

        specs.Add(new GlyphSpec("x:.", AlienGlyphKind.Punctuation, string.Empty));
        specs.Add(new GlyphSpec("x:,", AlienGlyphKind.Punctuation, string.Empty));
        specs.Add(new GlyphSpec("x:?", AlienGlyphKind.Punctuation, string.Empty));
        specs.Add(new GlyphSpec("x:!", AlienGlyphKind.Punctuation, string.Empty));
        specs.Add(new GlyphSpec("x:-", AlienGlyphKind.Punctuation, string.Empty));
        return specs.AsReadOnly();
    }

    private static IReadOnlyList<AlienGlyph> BuildGlyphs(
        IReadOnlyList<GlyphSpec> specs,
        AlienScriptVariant variant,
        ulong seed)
    {
        var glyphs = new List<AlienGlyph>(specs.Count);
        var signatures = new HashSet<string>(StringComparer.Ordinal);
        foreach (GlyphSpec spec in specs)
        {
            AlienGlyph glyph = AlienGlyphFactory.Build(
                spec.Key,
                spec.Kind,
                spec.PhonemeCode,
                variant,
                seed,
                0);
            int attempt = 0;
            while (!signatures.Add(glyph.Signature()) && attempt < 24)
            {
                attempt++;
                glyph = AlienGlyphFactory.Build(
                    spec.Key,
                    spec.Kind,
                    spec.PhonemeCode,
                    variant,
                    seed,
                    attempt);
            }

            glyphs.Add(glyph);
        }

        return glyphs.AsReadOnly();
    }

    private static string PhonemeKey(AlienPhoneme phoneme, bool isLong)
    {
        string prefix = phoneme.IsVowel ? "v:" : "p:";
        return isLong ? prefix + phoneme.Code + ":" : prefix + phoneme.Code;
    }

    /// <summary>Описание глифа до генерации формы.</summary>
    private readonly record struct GlyphSpec(string Key, AlienGlyphKind Kind, string PhonemeCode);
}