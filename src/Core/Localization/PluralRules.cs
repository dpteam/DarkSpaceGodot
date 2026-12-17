using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Localization;

/// <summary>
/// Детерминированные правила множественного числа для RU / EN / LT / PL.
/// </summary>
/// <remarks>
/// Реализованы правила CLDR без обращения к <see cref="System.Globalization.CultureInfo"/>:
/// <list type="bullet">
/// <item>EN: <see cref="PluralCategory.One"/> для 1 (без дробной части), иначе Other.</item>
/// <item>RU: One — 1, 21, 31… (не 11); Few — 2–4, 22–24… (не 12–14); Many — остальные целые;
/// дробные — Other.</item>
/// <item>PL: One — только 1; Few — 2–4, 22–24… (не 12–14); Many — 0, 5–21, 25–31…;
/// дробные — Other.</item>
/// <item>LT: One — 1, 21, 31… (не 11–19); Few — 2–9, 22–29… (не 11–19); Many — дробные;
/// Other — 0, 10–20, 30…</item>
/// </list>
/// Отрицательные значения используют модуль числа.
/// </remarks>
public static class PluralRules
{
    private static readonly PluralCategory[] EnglishCategories =
    {
        PluralCategory.One,
        PluralCategory.Other,
    };

    private static readonly PluralCategory[] SlavicCategories =
    {
        PluralCategory.One,
        PluralCategory.Few,
        PluralCategory.Many,
        PluralCategory.Other,
    };

    /// <summary>Возвращает категорию множественного числа для числа в указанном языке.</summary>
    /// <param name="language">Язык.</param>
    /// <param name="count">Число (целое или дробное; знак не важен).</param>
    /// <exception cref="ArgumentOutOfRangeException">Язык не определён.</exception>
    public static PluralCategory Select(GameLanguage language, decimal count)
    {
        EnsureLanguage(language);
        decimal absolute = Math.Abs(count);
        decimal truncated = decimal.Truncate(absolute);
        bool hasFraction = absolute != truncated;
        int lastDigit = (int)(truncated % 10m);
        int lastTwoDigits = (int)(truncated % 100m);

        return language switch
        {
            GameLanguage.En => !hasFraction && truncated == 1m
                ? PluralCategory.One
                : PluralCategory.Other,
            GameLanguage.Ru => SelectRussian(hasFraction, lastDigit, lastTwoDigits),
            GameLanguage.Pl => SelectPolish(hasFraction, truncated, lastDigit, lastTwoDigits),
            GameLanguage.Lt => SelectLithuanian(hasFraction, lastDigit, lastTwoDigits),
            _ => PluralCategory.Other,
        };
    }

    /// <summary>Возвращает категории, которые язык реально использует.</summary>
    /// <param name="language">Язык.</param>
    /// <exception cref="ArgumentOutOfRangeException">Язык не определён.</exception>
    public static IReadOnlyList<PluralCategory> SupportedCategories(GameLanguage language)
    {
        EnsureLanguage(language);
        return language == GameLanguage.En ? EnglishCategories : SlavicCategories;
    }

    /// <summary>
    /// Проверяет, допустима ли категория для данного языка.
    /// </summary>
    /// <param name="language">Язык.</param>
    /// <param name="category">Категория множественного числа.</param>
    /// <exception cref="ArgumentOutOfRangeException">Язык не определён.</exception>
    public static bool IsCategorySupported(GameLanguage language, PluralCategory category)
    {
        EnsureLanguage(language);
        if (category is not (PluralCategory.One or PluralCategory.Few
            or PluralCategory.Many or PluralCategory.Other))
        {
            return false;
        }

        return language == GameLanguage.En
            ? category is PluralCategory.One or PluralCategory.Other
            : true;
    }

    private static PluralCategory SelectRussian(bool hasFraction, int lastDigit, int lastTwoDigits)
    {
        if (hasFraction)
        {
            return PluralCategory.Other;
        }

        if (lastDigit == 1 && lastTwoDigits != 11)
        {
            return PluralCategory.One;
        }

        if (lastDigit >= 2 && lastDigit <= 4 && (lastTwoDigits < 12 || lastTwoDigits > 14))
        {
            return PluralCategory.Few;
        }

        return PluralCategory.Many;
    }

    private static PluralCategory SelectPolish(bool hasFraction, decimal truncated, int lastDigit, int lastTwoDigits)
    {
        if (hasFraction)
        {
            return PluralCategory.Other;
        }

        if (truncated == 1m)
        {
            return PluralCategory.One;
        }

        if (lastDigit >= 2 && lastDigit <= 4 && (lastTwoDigits < 12 || lastTwoDigits > 14))
        {
            return PluralCategory.Few;
        }

        return PluralCategory.Many;
    }

    private static PluralCategory SelectLithuanian(bool hasFraction, int lastDigit, int lastTwoDigits)
    {
        if (hasFraction)
        {
            return PluralCategory.Many;
        }

        if (lastDigit == 1 && lastTwoDigits != 11)
        {
            return PluralCategory.One;
        }

        if (lastDigit >= 2 && lastDigit <= 9 && (lastTwoDigits < 11 || lastTwoDigits > 19))
        {
            return PluralCategory.Few;
        }

        return PluralCategory.Other;
    }

    private static void EnsureLanguage(GameLanguage language)
    {
        if (!LocalizationLanguages.IsDefined(language))
        {
            throw new ArgumentOutOfRangeException(nameof(language), language, "Unknown game language.");
        }
    }
}
