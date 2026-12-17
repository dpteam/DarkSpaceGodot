using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Localization;

/// <summary>
/// Отсутствующий перевод конкретного ключа на конкретном языке.
/// </summary>
/// <param name="Language">Язык, для которого нет значения.</param>
/// <param name="Key">Ключ строки.</param>
public sealed record MissingTranslation(GameLanguage Language, string Key);

/// <summary>
/// Сводный отчёт аудита каталога: пропущенные переводы и проблемы вёрстки 640×480.
/// </summary>
public sealed class LocalizationAuditReport
{
    /// <summary>Создаёт отчёт аудита.</summary>
    /// <param name="keyCount">Число ключей в каталоге.</param>
    /// <param name="missingTranslations">Пропущенные переводы в детерминированном порядке.</param>
    /// <param name="layout">Отчёт о вёрстке.</param>
    public LocalizationAuditReport(
        int keyCount,
        IReadOnlyList<MissingTranslation> missingTranslations,
        LocalizationLayoutReport layout)
    {
        KeyCount = keyCount;
        MissingTranslations = missingTranslations;
        Layout = layout;
    }

    /// <summary>Число ключей в каталоге.</summary>
    public int KeyCount { get; }

    /// <summary>Пропущенные переводы (ключ → язык).</summary>
    public IReadOnlyList<MissingTranslation> MissingTranslations { get; }

    /// <summary>Отчёт о вёрстке всех значений каталога.</summary>
    public LocalizationLayoutReport Layout { get; }

    /// <summary>Проблемы вёрстки (сокращение для <see cref="LocalizationLayoutReport.Issues"/>).</summary>
    public IReadOnlyList<LocalizationLayoutIssue> LayoutIssues => Layout.Issues;

    /// <summary>Число пропущенных переводов.</summary>
    public int MissingCount => MissingTranslations.Count;

    /// <summary>Число проблем вёрстки.</summary>
    public int LayoutIssueCount => Layout.Issues.Count;

    /// <summary>Каталог чист: нет пропусков и проблем вёрстки.</summary>
    public bool IsClean => MissingCount == 0 && LayoutIssueCount == 0;
}

/// <summary>
/// Аудит каталога локализации: отсутствующие переводы и вёрстка 640×480.
/// </summary>
/// <remarks>
/// Все проверки чистые и детерминированные; порядок результатов — ординальный по ключу
/// и канонический по языкам (RU → EN → LT → PL).
/// </remarks>
public static class LocalizationDiagnostics
{
    /// <summary>
    /// Находит ключи, для которых нет значения в требуемых языках.
    /// </summary>
    /// <param name="catalog">Каталог строк.</param>
    /// <param name="requiredLanguages">Обязательные языки; <see langword="null"/> — все RU/EN/LT/PL.</param>
    /// <returns>Список пропусков в порядке «ключ → язык».</returns>
    /// <exception cref="ArgumentNullException"><paramref name="catalog"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<MissingTranslation> FindMissingTranslations(
        LocalizationCatalog catalog,
        IEnumerable<GameLanguage>? requiredLanguages = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        IReadOnlyList<GameLanguage> languages = NormalizeLanguages(requiredLanguages);
        var missing = new List<MissingTranslation>();
        IReadOnlyList<string> keys = catalog.Keys;
        for (int keyIndex = 0; keyIndex < keys.Count; keyIndex++)
        {
            LocalizationEntry? entry = catalog.GetEntry(keys[keyIndex]);
            if (entry is null)
            {
                continue;
            }

            for (int languageIndex = 0; languageIndex < languages.Count; languageIndex++)
            {
                GameLanguage language = languages[languageIndex];
                if (!entry.HasValue(language))
                {
                    missing.Add(new MissingTranslation(language, entry.Key));
                }
            }
        }

        return missing;
    }

    /// <summary>
    /// Выполняет полный аудит: пропущенные переводы + проверка вёрстки всех значений.
    /// </summary>
    /// <param name="catalog">Каталог строк.</param>
    /// <param name="requiredLanguages">Обязательные языки; <see langword="null"/> — все RU/EN/LT/PL.</param>
    /// <returns>Сводный отчёт аудита.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="catalog"/> равен <see langword="null"/>.</exception>
    public static LocalizationAuditReport Audit(
        LocalizationCatalog catalog,
        IEnumerable<GameLanguage>? requiredLanguages = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        IReadOnlyList<GameLanguage> languages = NormalizeLanguages(requiredLanguages);
        IReadOnlyList<MissingTranslation> missing = FindMissingTranslations(catalog, languages);
        LocalizationLayoutReport layout = LocalizationLayoutValidator.ValidateCatalog(catalog, languages);
        return new LocalizationAuditReport(catalog.Count, missing, layout);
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
