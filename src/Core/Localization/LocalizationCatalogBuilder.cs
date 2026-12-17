using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Localization;

/// <summary>
/// Конструктор <see cref="LocalizationCatalog"/> с валидацией ключей, языков и плюральных категорий.
/// </summary>
/// <remarks>
/// Builder не потокобезопасен и предназначен для сборки каталога на этапе загрузки/тестов.
/// <see cref="Build"/> создаёт независимый неизменяемый снимок; дальнейшие изменения builder
/// на уже собранный каталог не влияют.
/// </remarks>
public sealed class LocalizationCatalogBuilder
{
    private const int MaxKeyLength = 128;

    private readonly Dictionary<string, EntryDraft> _entries = new(StringComparer.Ordinal);

    /// <summary>Добавляет обычный перевод ключа для языка.</summary>
    /// <param name="key">Ключ строки (<c>a-z0-9._-</c>, без пробелов).</param>
    /// <param name="language">Язык перевода.</param>
    /// <param name="value">Текст перевода (непустой).</param>
    /// <returns>Этот builder для цепочки вызовов.</returns>
    /// <exception cref="ArgumentException">Некорректный ключ, язык, значение или конфликт с формой числа.</exception>
    public LocalizationCatalogBuilder AddText(string key, GameLanguage language, string value)
    {
        ValidateKey(key);
        ValidateLanguage(language);
        ValidateValue(value, nameof(value));
        EntryDraft draft = GetOrCreateDraft(key);
        if (draft.Plurals.ContainsKey(language))
        {
            throw new ArgumentException(
                $"Key '{key}' already has plural forms for language '{language}'.",
                nameof(language));
        }

        if (draft.Texts.ContainsKey(language))
        {
            throw new ArgumentException(
                $"Key '{key}' already has text for language '{language}'.",
                nameof(language));
        }

        draft.Texts[language] = value;
        return this;
    }

    /// <summary>Добавляет одну форму множественного числа для языка.</summary>
    /// <param name="key">Ключ строки.</param>
    /// <param name="language">Язык перевода.</param>
    /// <param name="category">Категория множественного числа, поддерживаемая языком.</param>
    /// <param name="value">Шаблон формы (непустой; обычно содержит <c>{0}</c> для числа).</param>
    /// <returns>Этот builder для цепочки вызовов.</returns>
    /// <exception cref="ArgumentException">Некорректные параметры или конфликт с обычным текстом.</exception>
    public LocalizationCatalogBuilder AddPlural(
        string key,
        GameLanguage language,
        PluralCategory category,
        string value)
    {
        ValidateKey(key);
        ValidateLanguage(language);
        if (!PluralRules.IsCategorySupported(language, category))
        {
            throw new ArgumentException(
                $"Plural category '{category}' is not valid for language '{language}'.",
                nameof(category));
        }

        ValidateValue(value, nameof(value));
        EntryDraft draft = GetOrCreateDraft(key);
        if (draft.Texts.ContainsKey(language))
        {
            throw new ArgumentException(
                $"Key '{key}' already has plain text for language '{language}'.",
                nameof(language));
        }

        if (!draft.Plurals.TryGetValue(language, out Dictionary<PluralCategory, string>? forms))
        {
            forms = new Dictionary<PluralCategory, string>();
            draft.Plurals[language] = forms;
        }

        if (forms.ContainsKey(category))
        {
            throw new ArgumentException(
                $"Key '{key}' already has plural category '{category}' for language '{language}'.",
                nameof(category));
        }

        forms[category] = value;
        return this;
    }

    /// <summary>Добавляет сразу несколько форм множественного числа одного языка.</summary>
    /// <param name="key">Ключ строки.</param>
    /// <param name="language">Язык перевода.</param>
    /// <param name="forms">Пары «категория → шаблон».</param>
    /// <returns>Этот builder для цепочки вызовов.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="forms"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Некорректные параметры или конфликт с обычным текстом.</exception>
    public LocalizationCatalogBuilder AddPlurals(
        string key,
        GameLanguage language,
        IEnumerable<KeyValuePair<PluralCategory, string>> forms)
    {
        ArgumentNullException.ThrowIfNull(forms);
        foreach (KeyValuePair<PluralCategory, string> pair in forms)
        {
            AddPlural(key, language, pair.Key, pair.Value);
        }

        return this;
    }

    /// <summary>Проверяет, добавлен ли ключ в builder.</summary>
    /// <param name="key">Ключ строки.</param>
    /// <returns><see langword="true"/>, если ключ уже добавлен.</returns>
    public bool ContainsKey(string key) => _entries.ContainsKey(key);

    /// <summary>Собирает неизменяемый каталог из накопленных записей.</summary>
    /// <returns>Новый экземпляр <see cref="LocalizationCatalog"/>.</returns>
    public LocalizationCatalog Build()
    {
        var entries = new Dictionary<string, LocalizationEntry>(_entries.Count, StringComparer.Ordinal);
        foreach (KeyValuePair<string, EntryDraft> pair in _entries)
        {
            var texts = new Dictionary<GameLanguage, string>();
            var plurals = new Dictionary<GameLanguage, IReadOnlyDictionary<PluralCategory, string>>();
            foreach (KeyValuePair<GameLanguage, string> text in pair.Value.Texts)
            {
                texts[text.Key] = text.Value;
            }

            foreach (KeyValuePair<GameLanguage, Dictionary<PluralCategory, string>> plural in pair.Value.Plurals)
            {
                var forms = new Dictionary<PluralCategory, string>();
                foreach (KeyValuePair<PluralCategory, string> form in plural.Value)
                {
                    forms[form.Key] = form.Value;
                }

                plurals[plural.Key] = forms;
            }

            entries[pair.Key] = new LocalizationEntry(pair.Key, texts, plurals);
        }

        return new LocalizationCatalog(entries);
    }

    /// <summary>
    /// Проверяет синтаксис ключа локализации: непустой, до 128 символов, только
    /// латиница, цифры и разделители <c>. _ -</c>.
    /// </summary>
    /// <param name="key">Проверяемый ключ.</param>
    /// <returns><see langword="true"/> для допустимого ключа.</returns>
    public static bool IsValidKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > MaxKeyLength)
        {
            return false;
        }

        if (key[0] == '.' || key[key.Length - 1] == '.' || key.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }

        for (int i = 0; i < key.Length; i++)
        {
            char symbol = key[i];
            bool allowed = (symbol >= 'a' && symbol <= 'z')
                || (symbol >= 'A' && symbol <= 'Z')
                || (symbol >= '0' && symbol <= '9')
                || symbol == '.' || symbol == '_' || symbol == '-';
            if (!allowed)
            {
                return false;
            }
        }

        return true;
    }

    private EntryDraft GetOrCreateDraft(string key)
    {
        if (!_entries.TryGetValue(key, out EntryDraft? draft))
        {
            draft = new EntryDraft();
            _entries[key] = draft;
        }

        return draft;
    }

    private static void ValidateKey(string key)
    {
        if (!IsValidKey(key))
        {
            throw new ArgumentException(
                $"Invalid localization key '{key}'. Expected [A-Za-z0-9._-] without leading/trailing/double dots.",
                nameof(key));
        }
    }

    private static void ValidateLanguage(GameLanguage language)
    {
        if (!LocalizationLanguages.IsDefined(language))
        {
            throw new ArgumentException($"Unknown game language '{language}'.", nameof(language));
        }
    }

    private static void ValidateValue(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Localization value must not be null or empty.", parameterName);
        }
    }

    private sealed class EntryDraft
    {
        public Dictionary<GameLanguage, string> Texts { get; } = new();

        public Dictionary<GameLanguage, Dictionary<PluralCategory, string>> Plurals { get; } = new();
    }
}
