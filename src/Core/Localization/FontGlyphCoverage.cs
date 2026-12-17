using System;
using System.Collections.Generic;
using System.Text;

namespace DarkSpace.Core.Localization;

/// <summary>
/// Профиль покрытия шрифта: какие кодпоинты умеет рисовать конкретный шрифт,
/// и проверка покрытия языков RU / EN / LT / PL и произвольного текста.
/// </summary>
/// <remarks>
/// Ядро не зависит от Godot-шрифтов: UI-слой или пайплайн шрифтов один раз заполняет
/// профиль реальными глифами (например, через <c>Font.HasChar</c>) и передаёт его сюда.
/// Профиль иммутабелен и потокобезопасен.
/// </remarks>
public sealed class FontGlyphCoverage
{
    private readonly HashSet<int> _codepoints;

    /// <summary>Создаёт профиль по набору кодпоинтов.</summary>
    /// <param name="fontName">Имя шрифта или профиля.</param>
    /// <param name="codepoints">Кодпоинты, которые шрифт умеет отображать.</param>
    /// <exception cref="ArgumentException"><paramref name="fontName"/> пуст.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="codepoints"/> равен <see langword="null"/>.</exception>
    public FontGlyphCoverage(string fontName, IEnumerable<int> codepoints)
    {
        if (string.IsNullOrWhiteSpace(fontName))
        {
            throw new ArgumentException("Font name must not be empty.", nameof(fontName));
        }

        ArgumentNullException.ThrowIfNull(codepoints);
        FontName = fontName;
        _codepoints = new HashSet<int>();
        foreach (int codepoint in codepoints)
        {
            if (codepoint >= 0)
            {
                _codepoints.Add(codepoint);
            }
        }
    }

    /// <summary>Создаёт профиль по строке символов.</summary>
    /// <param name="fontName">Имя шрифта.</param>
    /// <param name="characters">Строка, каждый Unicode-скаляр которой считается доступным глифом.</param>
    /// <exception cref="ArgumentNullException"><paramref name="characters"/> равен <see langword="null"/>.</exception>
    public FontGlyphCoverage(string fontName, string characters)
        : this(fontName, EnumerateCodepoints(characters))
    {
    }

    /// <summary>Имя шрифта/профиля.</summary>
    public string FontName { get; }

    /// <summary>Число заявленных глифов.</summary>
    public int GlyphCount => _codepoints.Count;

    /// <summary>Есть ли в профиле указанный кодпоинт.</summary>
    /// <param name="codepoint">Кодпоинт Unicode.</param>
    public bool HasGlyph(int codepoint) => _codepoints.Contains(codepoint);

    /// <summary>Полностью ли профиль покрывает язык.</summary>
    /// <param name="language">Язык.</param>
    public bool CoversLanguage(GameLanguage language) => GetMissingGlyphs(language).Count == 0;

    /// <summary>Возвращает отсутствующие для языка кодпоинты в возрастающем порядке.</summary>
    /// <param name="language">Язык.</param>
    public IReadOnlyList<int> GetMissingGlyphs(GameLanguage language)
    {
        IReadOnlyList<int> required = LocalizationGlyphs.GetRequiredCodepoints(language);
        var missing = new List<int>();
        for (int i = 0; i < required.Count; i++)
        {
            if (!_codepoints.Contains(required[i]))
            {
                missing.Add(required[i]);
            }
        }

        return missing;
    }

    /// <summary>Строит отчёт о покрытии языка.</summary>
    /// <param name="language">Язык.</param>
    public GlyphCoverageReport Analyze(GameLanguage language)
    {
        IReadOnlyList<int> required = LocalizationGlyphs.GetRequiredCodepoints(language);
        return new GlyphCoverageReport(FontName, language, required.Count, GetMissingGlyphs(language));
    }

    /// <summary>
    /// Возвращает отсутствующие в профиле кодпоинты для произвольного текста
    /// (управляющие символы вроде <c>\n</c> игнорируются).
    /// </summary>
    /// <param name="text">Проверяемый текст.</param>
    /// <returns>Отсортированные отсутствующие кодпоинты.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> равен <see langword="null"/>.</exception>
    public IReadOnlyList<int> GetMissingInText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var seen = new HashSet<int>();
        foreach (Rune rune in text.EnumerateRunes())
        {
            int value = rune.Value;
            if (Rune.IsControl(rune))
            {
                continue;
            }

            if (!_codepoints.Contains(value))
            {
                seen.Add(value);
            }
        }

        var sorted = new List<int>(seen);
        sorted.Sort();
        return sorted;
    }

    /// <summary>Создаёт профиль, покрывающий объединение требований указанных языков.</summary>
    /// <param name="fontName">Имя шрифта/профиля.</param>
    /// <param name="languages">Языки, которые должен поддерживать профиль.</param>
    public static FontGlyphCoverage FromLanguages(string fontName, IEnumerable<GameLanguage> languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        var codepoints = new HashSet<int>();
        foreach (GameLanguage language in languages)
        {
            foreach (int codepoint in LocalizationGlyphs.GetRequiredCodepoints(language))
            {
                codepoints.Add(codepoint);
            }
        }

        return new FontGlyphCoverage(fontName, codepoints);
    }

    /// <summary>Создаёт профиль, покрывающий все поддерживаемые языки (RU/EN/LT/PL).</summary>
    /// <param name="fontName">Имя шрифта/профиля.</param>
    public static FontGlyphCoverage CreateComplete(string fontName)
        => FromLanguages(fontName, LocalizationLanguages.All);

    /// <summary>
    /// Создаёт базовый латинский профиль (только EN + пунктуация) — полезен для
    /// диагностики шрифтов без кириллицы и диакритики LT/PL.
    /// </summary>
    /// <param name="fontName">Имя шрифта/профиля.</param>
    public static FontGlyphCoverage CreateLatinOnlyBaseline(string fontName)
        => FromLanguages(fontName, new[] { GameLanguage.En });

    private static IEnumerable<int> EnumerateCodepoints(string characters)
    {
        ArgumentNullException.ThrowIfNull(characters);
        var result = new List<int>();
        foreach (Rune rune in characters.EnumerateRunes())
        {
            result.Add(rune.Value);
        }

        return result;
    }
}
