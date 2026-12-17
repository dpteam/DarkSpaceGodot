using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace DarkSpace.Core.Localization;

/// <summary>
/// Неизменяемая запись каталога строк для одного ключа: обычные переводы и/или формы
/// множественного числа по языкам.
/// </summary>
/// <remarks>
/// Для одного языка запись хранит либо обычный текст, либо набор плюральных форм.
/// Экземпляр полностью иммутабелен и безопасен для чтения из нескольких потоков.
/// </remarks>
public sealed class LocalizationEntry
{
    private readonly ReadOnlyDictionary<GameLanguage, string> _texts;
    private readonly ReadOnlyDictionary<GameLanguage, IReadOnlyDictionary<PluralCategory, string>> _pluralForms;

    internal LocalizationEntry(
        string key,
        IDictionary<GameLanguage, string> texts,
        IDictionary<GameLanguage, IReadOnlyDictionary<PluralCategory, string>> pluralForms)
    {
        Key = key;
        _texts = new ReadOnlyDictionary<GameLanguage, string>(
            new Dictionary<GameLanguage, string>(texts));
        var pluralCopy = new Dictionary<GameLanguage, IReadOnlyDictionary<PluralCategory, string>>();
        foreach (KeyValuePair<GameLanguage, IReadOnlyDictionary<PluralCategory, string>> pair in pluralForms)
        {
            pluralCopy[pair.Key] = new ReadOnlyDictionary<PluralCategory, string>(
                new Dictionary<PluralCategory, string>(pair.Value));
        }

        _pluralForms = new ReadOnlyDictionary<GameLanguage, IReadOnlyDictionary<PluralCategory, string>>(pluralCopy);
    }

    /// <summary>Ключ строки (например, <c>menu.start</c>).</summary>
    public string Key { get; }

    /// <summary>Обычные (неплюральные) переводы по языкам.</summary>
    public IReadOnlyDictionary<GameLanguage, string> Texts => _texts;

    /// <summary>Формы множественного числа по языкам и категориям.</summary>
    public IReadOnlyDictionary<GameLanguage, IReadOnlyDictionary<PluralCategory, string>> PluralForms => _pluralForms;

    /// <summary>Содержит ли запись хотя бы одну плюральную форму.</summary>
    public bool IsPlural => _pluralForms.Count > 0;

    /// <summary>Языки, для которых в записи есть текст или плюральные формы.</summary>
    public IReadOnlyList<GameLanguage> Languages
    {
        get
        {
            var result = new List<GameLanguage>();
            foreach (GameLanguage language in LocalizationLanguages.All)
            {
                if (HasValue(language))
                {
                    result.Add(language);
                }
            }

            return result;
        }
    }

    /// <summary>Проверяет, есть ли для языка обычный текст или плюральные формы.</summary>
    /// <param name="language">Язык.</param>
    public bool HasValue(GameLanguage language) => _texts.ContainsKey(language) || _pluralForms.ContainsKey(language);

    /// <summary>Возвращает обычный текст для языка или <see langword="null"/>.</summary>
    /// <param name="language">Язык.</param>
    public string? GetText(GameLanguage language)
        => _texts.TryGetValue(language, out string? value) ? value : null;

    /// <summary>Возвращает плюральные формы языка или <see langword="null"/>.</summary>
    /// <param name="language">Язык.</param>
    public IReadOnlyDictionary<PluralCategory, string>? GetPluralForms(GameLanguage language)
        => _pluralForms.TryGetValue(language, out IReadOnlyDictionary<PluralCategory, string>? forms) ? forms : null;

    /// <summary>Возвращает конкретную плюральную форму языка или <see langword="null"/>.</summary>
    /// <param name="language">Язык.</param>
    /// <param name="category">Категория множественного числа.</param>
    public string? GetPlural(GameLanguage language, PluralCategory category)
    {
        if (!_pluralForms.TryGetValue(language, out IReadOnlyDictionary<PluralCategory, string>? forms))
        {
            return null;
        }

        return forms.TryGetValue(category, out string? value) ? value : null;
    }
}
