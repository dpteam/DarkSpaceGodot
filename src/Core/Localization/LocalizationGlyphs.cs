using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Localization;

/// <summary>
/// Метаданные обязательных глифов для RU / EN / LT / PL: алфавиты, пунктуация,
/// Unicode-блоки и пробные панграммы.
/// </summary>
/// <remarks>
/// Используется пайплайном шрифтов и диагностикой: шрифт обязан содержать кириллицу
/// (RU), латиницу с диакритикой LT (ą č ę ė į š ų ū ž) и PL (ą ć ę ł ń ó ś ź ż),
/// цифры, неразрывный пробел и типографскую пунктуацию.
/// </remarks>
public static class LocalizationGlyphs
{
    /// <summary>Латинский алфавит EN (A–Z, a–z).</summary>
    public const string EnglishAlphabet =
        "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";

    /// <summary>Русский алфавит (33 буквы, включая Ё/ё).</summary>
    public const string RussianAlphabet =
        "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя";

    /// <summary>Литовский алфавит с диакритикой (Ą Č Ę Ė Į Š Ų Ū Ž).</summary>
    public const string LithuanianAlphabet =
        "AĄBCČDEĘĖFGHIĮYJKLMNOPRSŠTUŲŪVZŽaąbcčdeęėfghiįyjklmnoprsštuųūvzž";

    /// <summary>Польский алфавит с диакритикой (Ą Ć Ę Ł Ń Ó Ś Ź Ż).</summary>
    public const string PolishAlphabet =
        "AĄBCĆDEĘFGHIJKLŁMNŃOÓPQRSŚTUVWXYZŹŻaąbcćdeęfghijklłmnńoópqrsśtuvwxyzźż";

    /// <summary>Цифры и общая пунктуация UI, включая неразрывный пробел (<c>U+00A0</c>).</summary>
    public const string RequiredPunctuation =
        " 0123456789.,:;!?()[]{}-+/%№«»—–…\u00A0";

    private static readonly GlyphBlock BasicLatin = new(
        "Basic Latin",
        0x0020,
        0x007E,
        "Латинские буквы EN, цифры и базовая пунктуация");

    private static readonly GlyphBlock Latin1Supplement = new(
        "Latin-1 Supplement",
        0x00A0,
        0x00FF,
        "Неразрывный пробел, «», польские Ó/ó");

    private static readonly GlyphBlock LatinExtendedA = new(
        "Latin Extended-A",
        0x0100,
        0x017F,
        "Диакритика LT (ą č ę ė į š ų ū ž) и PL (ą ć ę ł ń ś ź ż)");

    private static readonly GlyphBlock GeneralPunctuation = new(
        "General Punctuation",
        0x2010,
        0x2026,
        "Тире, многоточие; кавычки-ёлочки лежат в Latin-1");

    private static readonly GlyphBlock NumberForms = new(
        "Number Forms (№)",
        0x2116,
        0x2116,
        "Знак номера №");

    private static readonly GlyphBlock Cyrillic = new(
        "Cyrillic",
        0x0400,
        0x04FF,
        "Русский алфавит RU, включая Ё/ё");

    private static readonly IReadOnlyDictionary<GameLanguage, IReadOnlyList<int>> RequiredCache =
        BuildRequiredCache();

    private static readonly IReadOnlyList<int> AllRequiredCache = BuildAllRequiredCache();

    /// <summary>Возвращает алфавит языка (буквы в верхнем и нижнем регистре).</summary>
    /// <param name="language">Язык.</param>
    /// <exception cref="ArgumentOutOfRangeException">Язык не определён.</exception>
    public static string GetAlphabet(GameLanguage language)
    {
        EnsureLanguage(language);
        return language switch
        {
            GameLanguage.Ru => RussianAlphabet,
            GameLanguage.En => EnglishAlphabet,
            GameLanguage.Lt => LithuanianAlphabet,
            GameLanguage.Pl => PolishAlphabet,
            _ => EnglishAlphabet,
        };
    }

    /// <summary>Возвращает алфавит и обязательную пунктуацию языка.</summary>
    /// <param name="language">Язык.</param>
    public static string GetRequiredText(GameLanguage language) => GetAlphabet(language) + RequiredPunctuation;

    /// <summary>Возвращает отсортированный список обязательных кодпоинтов языка.</summary>
    /// <param name="language">Язык.</param>
    /// <exception cref="ArgumentOutOfRangeException">Язык не определён.</exception>
    public static IReadOnlyList<int> GetRequiredCodepoints(GameLanguage language)
    {
        EnsureLanguage(language);
        return RequiredCache[language];
    }

    /// <summary>Возвращает объединение обязательных кодпоинтов всех поддерживаемых языков.</summary>
    public static IReadOnlyList<int> GetAllRequiredCodepoints() => AllRequiredCache;

    /// <summary>Возвращает Unicode-блоки, необходимые для языка.</summary>
    /// <param name="language">Язык.</param>
    /// <exception cref="ArgumentOutOfRangeException">Язык не определён.</exception>
    public static IReadOnlyList<GlyphBlock> GetRequiredBlocks(GameLanguage language)
    {
        EnsureLanguage(language);
        var blocks = new List<GlyphBlock>
        {
            BasicLatin,
            Latin1Supplement,
            GeneralPunctuation,
            NumberForms,
        };

        if (language is GameLanguage.Lt or GameLanguage.Pl)
        {
            blocks.Add(LatinExtendedA);
        }

        if (language == GameLanguage.Ru)
        {
            blocks.Add(Cyrillic);
        }

        return blocks;
    }

    /// <summary>Возвращает пробную панграмму языка для визуальной проверки глифов.</summary>
    /// <param name="language">Язык.</param>
    /// <exception cref="ArgumentOutOfRangeException">Язык не определён.</exception>
    public static string GetProbeText(GameLanguage language)
    {
        EnsureLanguage(language);
        return language switch
        {
            GameLanguage.Ru => "Съешь же ещё этих мягких французских булок, да выпей чаю.",
            GameLanguage.En => "The quick brown fox jumps over the lazy dog.",
            GameLanguage.Lt => "Įlinkdama fechtuotojo špaga sublykčiojusi pragręžė apvalų arbūzą.",
            GameLanguage.Pl => "Pchnąć w tę łódź jeża lub ośm skrzyń fig.",
            _ => "The quick brown fox jumps over the lazy dog.",
        };
    }

    private static IReadOnlyDictionary<GameLanguage, IReadOnlyList<int>> BuildRequiredCache()
    {
        var cache = new Dictionary<GameLanguage, IReadOnlyList<int>>();
        foreach (GameLanguage language in LocalizationLanguages.All)
        {
            var seen = new HashSet<int>();
            string required = GetRequiredText(language);
            for (int i = 0; i < required.Length; i++)
            {
                seen.Add(required[i]);
            }

            var sorted = new List<int>(seen);
            sorted.Sort();
            cache[language] = sorted;
        }

        return cache;
    }

    private static IReadOnlyList<int> BuildAllRequiredCache()
    {
        var seen = new HashSet<int>();
        foreach (GameLanguage language in LocalizationLanguages.All)
        {
            foreach (int codepoint in RequiredCache[language])
            {
                seen.Add(codepoint);
            }
        }

        var sorted = new List<int>(seen);
        sorted.Sort();
        return sorted;
    }

    private static void EnsureLanguage(GameLanguage language)
    {
        if (!LocalizationLanguages.IsDefined(language))
        {
            throw new ArgumentOutOfRangeException(nameof(language), language, "Unknown game language.");
        }
    }
}
