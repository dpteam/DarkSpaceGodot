using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Localization;

/// <summary>
/// Неизменяемые метаданные одного языка: код, самоназвание, fallback и формат даты.
/// </summary>
/// <param name="Language">Перечисление языка.</param>
/// <param name="Code">Двухбуквенный ISO-код в нижнем регистре (ru/en/lt/pl).</param>
/// <param name="NativeName">Самоназвание языка для переключателя в настройках.</param>
/// <param name="EnglishName">Английское название языка для диагностики.</param>
/// <param name="Fallback">Язык, на который откатываемся при отсутствии строки.</param>
public sealed record LocalizationLanguageInfo(
    GameLanguage Language,
    string Code,
    string NativeName,
    string EnglishName,
    GameLanguage? Fallback);

/// <summary>
/// Реестр поддерживаемых языков и их fallback-цепочек.
/// </summary>
/// <remarks>
/// Цепочка всегда заканчивается <see cref="GameLanguage.En"/>: например, для PL это PL → EN.
/// Все методы чистые и детерминированные, не зависят от системной культуры.
/// </remarks>
public static class LocalizationLanguages
{
    /// <summary>Язык по умолчанию и корень fallback-цепочек.</summary>
    public const GameLanguage DefaultLanguage = GameLanguage.En;

    private static readonly LocalizationLanguageInfo[] Infos =
    {
        new(GameLanguage.Ru, "ru", "Русский", "Russian", GameLanguage.En),
        new(GameLanguage.En, "en", "English", "English", null),
        new(GameLanguage.Lt, "lt", "Lietuvių", "Lithuanian", GameLanguage.En),
        new(GameLanguage.Pl, "pl", "Polski", "Polish", GameLanguage.En),
    };

    private static readonly IReadOnlyList<GameLanguage> AllLanguages = new[]
    {
        GameLanguage.Ru,
        GameLanguage.En,
        GameLanguage.Lt,
        GameLanguage.Pl,
    };

    /// <summary>Все поддерживаемые языки в каноническом порядке перечисления.</summary>
    public static IReadOnlyList<GameLanguage> All => AllLanguages;

    /// <summary>Возвращает <see langword="true"/>, если значение определено в <see cref="GameLanguage"/>.</summary>
    /// <param name="language">Проверяемый язык.</param>
    public static bool IsDefined(GameLanguage language)
        => language is GameLanguage.Ru or GameLanguage.En or GameLanguage.Lt or GameLanguage.Pl;

    /// <summary>Возвращает метаданные языка.</summary>
    /// <param name="language">Язык.</param>
    /// <exception cref="ArgumentOutOfRangeException">Язык не определён.</exception>
    public static LocalizationLanguageInfo GetInfo(GameLanguage language)
    {
        EnsureDefined(language);
        return Infos[(int)language];
    }

    /// <summary>Возвращает двухбуквенный код языка (ru/en/lt/pl).</summary>
    /// <param name="language">Язык.</param>
    /// <exception cref="ArgumentOutOfRangeException">Язык не определён.</exception>
    public static string GetCode(GameLanguage language) => GetInfo(language).Code;

    /// <summary>Возвращает самоназвание языка.</summary>
    /// <param name="language">Язык.</param>
    /// <exception cref="ArgumentOutOfRangeException">Язык не определён.</exception>
    public static string GetNativeName(GameLanguage language) => GetInfo(language).NativeName;

    /// <summary>
    /// Разбирает код языка без учёта регистра и пробелов по краям.
    /// </summary>
    /// <param name="code">Код вида <c>ru</c>, <c>EN</c>, <c> lt </c>.</param>
    /// <param name="language">Распознанный язык.</param>
    /// <returns><see langword="true"/>, если код поддерживается.</returns>
    public static bool TryParseCode(string? code, out GameLanguage language)
    {
        language = DefaultLanguage;
        if (string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        string normalized = code.Trim();
        for (int i = 0; i < Infos.Length; i++)
        {
            if (string.Equals(Infos[i].Code, normalized, StringComparison.OrdinalIgnoreCase))
            {
                language = Infos[i].Language;
                return true;
            }
        }

        return false;
    }

    /// <summary>Разбирает код языка; при неизвестном коде бросает исключение.</summary>
    /// <param name="code">Код языка.</param>
    /// <exception cref="ArgumentException">Код не поддерживается.</exception>
    public static GameLanguage ParseCode(string code)
    {
        if (!TryParseCode(code, out GameLanguage language))
        {
            throw new ArgumentException($"Unsupported language code '{code}'.", nameof(code));
        }

        return language;
    }

    /// <summary>
    /// Возвращает fallback-цепочку языка: сам язык, затем <see cref="GameLanguage.En"/>.
    /// </summary>
    /// <param name="language">Исходный язык.</param>
    /// <exception cref="ArgumentOutOfRangeException">Язык не определён.</exception>
    public static IReadOnlyList<GameLanguage> GetFallbackChain(GameLanguage language)
    {
        EnsureDefined(language);
        if (language == DefaultLanguage)
        {
            return new[] { DefaultLanguage };
        }

        return new[] { language, DefaultLanguage };
    }

    private static void EnsureDefined(GameLanguage language)
    {
        if (!IsDefined(language))
        {
            throw new ArgumentOutOfRangeException(nameof(language), language, "Unknown game language.");
        }
    }
}
