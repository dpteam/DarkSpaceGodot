using System;
using System.Collections.Generic;
using System.Text;

namespace DarkSpace.Core.Localization;

/// <summary>
/// Диагностика одного значения каталога: превышение длины или невместимость в 640×480.
/// </summary>
/// <param name="Key">Ключ строки.</param>
/// <param name="Variant">Категория множественного числа или <see langword="null"/> для обычного текста.</param>
/// <param name="Language">Язык значения.</param>
/// <param name="PresetName">Имя применённого пресета вёрстки.</param>
/// <param name="Reason">Причина: <c>length</c>, <c>too-wide</c> или <c>too-many-lines</c>.</param>
/// <param name="Characters">Число символов в проверяемом тексте.</param>
/// <param name="MaxCharacters">Лимит символов пресета.</param>
/// <param name="WidestLinePx">Ширина самой длинной строки после подгонки.</param>
/// <param name="MaxWidthPx">Допустимая ширина пресета.</param>
/// <param name="FittedText">Текст после подгонки (для отладки).</param>
public sealed record LocalizationLayoutIssue(
    string Key,
    string? Variant,
    GameLanguage Language,
    string PresetName,
    string Reason,
    int Characters,
    int MaxCharacters,
    float WidestLinePx,
    float MaxWidthPx,
    string FittedText);

/// <summary>
/// Итог проверки вёрстки набора строк: сколько значений проверено и список проблем.
/// </summary>
public sealed class LocalizationLayoutReport
{
    /// <summary>Создаёт отчёт о вёрстке.</summary>
    /// <param name="checkedCount">Число проверенных значений.</param>
    /// <param name="issues">Найденные проблемы в детерминированном порядке.</param>
    public LocalizationLayoutReport(int checkedCount, IReadOnlyList<LocalizationLayoutIssue> issues)
    {
        CheckedCount = checkedCount;
        Issues = issues;
    }

    /// <summary>Число проверенных текстов/плюральных форм.</summary>
    public int CheckedCount { get; }

    /// <summary>Проблемы вёрстки и длины.</summary>
    public IReadOnlyList<LocalizationLayoutIssue> Issues { get; }

    /// <summary>Нет ли проблем вёрстки.</summary>
    public bool IsClean => Issues.Count == 0;
}

/// <summary>
/// Валидатор вёрстки каталога под 640×480: длина в символах + ширина/строки через
/// <see cref="LocalizationTextFitter"/> и пресеты <see cref="LocalizationTextLayout"/>.
/// </summary>
public static class LocalizationLayoutValidator
{
    /// <summary>Причина проблемы: превышен лимит символов.</summary>
    public const string LengthReason = "length";

    private static readonly PluralCategory[] CanonicalCategories =
    {
        PluralCategory.One,
        PluralCategory.Few,
        PluralCategory.Many,
        PluralCategory.Other,
    };

    private const string PlaceholderSample = "2222";

    /// <summary>
    /// Подставляет безопасные образцы вместо плейсхолдеров <c>{0}</c>, <c>{1}</c>, чтобы
    /// измерить ширину строки в худшем случае; экранированные <c>{{</c>/<c>}}</c>
    /// превращаются в литеральные скобки.
    /// </summary>
    /// <param name="template">Шаблон строки.</param>
    /// <returns>Текст для измерения.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="template"/> равен <see langword="null"/>.</exception>
    public static string PrepareSample(string template)
    {
        ArgumentNullException.ThrowIfNull(template);
        if (template.IndexOf('{') < 0 && template.IndexOf('}') < 0)
        {
            return template;
        }

        var builder = new StringBuilder(template.Length + 16);
        for (int i = 0; i < template.Length; i++)
        {
            char symbol = template[i];
            if (symbol == '{')
            {
                if (i + 1 < template.Length && template[i + 1] == '{')
                {
                    builder.Append('{');
                    i++;
                    continue;
                }

                int close = template.IndexOf('}', i + 1);
                if (close < 0)
                {
                    builder.Append(symbol);
                    continue;
                }

                string inner = template.Substring(i + 1, close - i - 1);
                if (inner.Length > 0 && IsPlaceholderIndex(inner))
                {
                    builder.Append(PlaceholderSample);
                    i = close;
                    continue;
                }

                builder.Append(symbol);
                continue;
            }

            if (symbol == '}' && i + 1 < template.Length && template[i + 1] == '}')
            {
                builder.Append('}');
                i++;
                continue;
            }

            builder.Append(symbol);
        }

        return builder.ToString();
    }

    /// <summary>Проверяет одно значение каталога под пресет вёрстки.</summary>
    /// <param name="key">Ключ (нужен для выбора пресета, если <paramref name="preset"/> не задан).</param>
    /// <param name="variant">Категория множественного числа или <see langword="null"/>.</param>
    /// <param name="language">Язык значения.</param>
    /// <param name="text">Шаблон текста.</param>
    /// <param name="preset">Пресет; <see langword="null"/> — <see cref="LocalizationTextLayout.ForKey"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="key"/> или <paramref name="text"/> равны <see langword="null"/>.</exception>
    public static LocalizationLayoutReport ValidateText(
        string key,
        string? variant,
        GameLanguage language,
        string text,
        LocalizationLayoutPreset? preset = null)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(text);
        if (!LocalizationLanguages.IsDefined(language))
        {
            throw new ArgumentOutOfRangeException(nameof(language), language, "Unknown game language.");
        }

        LocalizationLayoutPreset activePreset = preset ?? LocalizationTextLayout.ForKey(key);
        string sample = PrepareSample(text);
        LocalizationTextLengthResult length = LocalizationTextLength.Validate(sample, activePreset.MaxCharacters);
        LocalizationTextFitResult fit = LocalizationTextFitter.Fit(
            sample,
            LocalizationTextFitOptions.FromPreset(activePreset));

        var issues = new List<LocalizationLayoutIssue>();
        if (!length.WithinLimit)
        {
            issues.Add(new LocalizationLayoutIssue(
                key,
                variant,
                language,
                activePreset.Name,
                LengthReason,
                length.CharacterCount,
                length.MaxCharacters,
                fit.WidestLinePx,
                activePreset.MaxWidthPx,
                fit.FittedText));
        }

        if (!fit.Fits)
        {
            issues.Add(new LocalizationLayoutIssue(
                key,
                variant,
                language,
                activePreset.Name,
                fit.FailureReason ?? "fit",
                length.CharacterCount,
                length.MaxCharacters,
                fit.WidestLinePx,
                activePreset.MaxWidthPx,
                fit.FittedText));
        }

        return new LocalizationLayoutReport(1, issues);
    }

    /// <summary>
    /// Проверяет все значения каталога (обычные тексты и все плюральные формы) для
    /// указанных языков; по умолчанию — для всех RU/EN/LT/PL.
    /// </summary>
    /// <param name="catalog">Каталог строк.</param>
    /// <param name="languages">Языки для проверки или <see langword="null"/> — все.</param>
    /// <returns>Сводный отчёт в детерминированном порядке ключей, языков и форм.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="catalog"/> равен <see langword="null"/>.</exception>
    public static LocalizationLayoutReport ValidateCatalog(
        LocalizationCatalog catalog,
        IEnumerable<GameLanguage>? languages = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        IReadOnlyList<GameLanguage> selected = NormalizeLanguages(languages);
        var issues = new List<LocalizationLayoutIssue>();
        int checkedCount = 0;
        IReadOnlyList<string> keys = catalog.Keys;
        for (int keyIndex = 0; keyIndex < keys.Count; keyIndex++)
        {
            string key = keys[keyIndex];
            if (!catalog.TryGetEntry(key, out LocalizationEntry entry))
            {
                continue;
            }

            LocalizationLayoutPreset preset = LocalizationTextLayout.ForKey(key);
            for (int languageIndex = 0; languageIndex < selected.Count; languageIndex++)
            {
                GameLanguage language = selected[languageIndex];
                string? text = entry.GetText(language);
                if (text is not null)
                {
                    LocalizationLayoutReport single = ValidateText(key, null, language, text, preset);
                    checkedCount += single.CheckedCount;
                    issues.AddRange(single.Issues);
                }

                IReadOnlyDictionary<PluralCategory, string>? forms = entry.GetPluralForms(language);
                if (forms is null)
                {
                    continue;
                }

                for (int categoryIndex = 0; categoryIndex < CanonicalCategories.Length; categoryIndex++)
                {
                    PluralCategory category = CanonicalCategories[categoryIndex];
                    if (forms.TryGetValue(category, out string? form))
                    {
                        LocalizationLayoutReport single = ValidateText(
                            key,
                            category.ToString(),
                            language,
                            form,
                            preset);
                        checkedCount += single.CheckedCount;
                        issues.AddRange(single.Issues);
                    }
                }
            }
        }

        return new LocalizationLayoutReport(checkedCount, issues);
    }

    private static bool IsPlaceholderIndex(string inner)
    {
        int colon = inner.IndexOf(':');
        int end = colon >= 0 ? colon : inner.Length;
        if (end == 0)
        {
            return false;
        }

        for (int i = 0; i < end; i++)
        {
            char symbol = inner[i];
            if (symbol < '0' || symbol > '9')
            {
                return false;
            }
        }

        return true;
    }

    private static IReadOnlyList<GameLanguage> NormalizeLanguages(IEnumerable<GameLanguage>? languages)
    {
        if (languages is null)
        {
            return LocalizationLanguages.All;
        }

        var seen = new HashSet<GameLanguage>();
        foreach (GameLanguage language in languages)
        {
            if (!LocalizationLanguages.IsDefined(language))
            {
                throw new ArgumentOutOfRangeException(nameof(languages), language, "Unknown game language.");
            }

            seen.Add(language);
        }

        var sorted = new List<GameLanguage>();
        for (int i = 0; i < LocalizationLanguages.All.Count; i++)
        {
            GameLanguage language = LocalizationLanguages.All[i];
            if (seen.Contains(language))
            {
                sorted.Add(language);
            }
        }

        return sorted;
    }
}
