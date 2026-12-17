using System;
using System.Buffers;
using System.Collections.Generic;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace DarkSpace.Core.Localization;

/// <summary>
/// Ошибка чтения JSON-каталога локализации (некорректный JSON, схема, язык, форма числа).
/// </summary>
public sealed class LocalizationJsonException : Exception
{
    /// <summary>Создаёт исключение с сообщением.</summary>
    /// <param name="message">Описание ошибки.</param>
    public LocalizationJsonException(string message)
        : base(message)
    {
    }

    /// <summary>Создаёт исключение с сообщением и внутренней причиной.</summary>
    /// <param name="message">Описание ошибки.</param>
    /// <param name="innerException">Исходное исключение.</param>
    public LocalizationJsonException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// Детерминированный JSON-формат каталога локализации: загрузка и экспорт.
/// </summary>
/// <remarks>
/// <para>Схема версии 1:</para>
/// <code>
/// {
///   "schemaVersion": 1,
///   "entries": {
///     "menu.start": { "ru": "Начать", "en": "Start", "lt": "Pradėti", "pl": "Rozpocznij" },
///     "hud.ships": {
///       "ru": { "one": "{0} корабль", "few": "{0} корабля", "many": "{0} кораблей", "other": "{0} корабля" },
///       "en": { "one": "{0} ship", "other": "{0} ships" }
///     }
///   }
/// }
/// </code>
/// <para>
/// Экспорт сортирует ключи ординально, языки — в порядке <see cref="LocalizationLanguages.All"/>,
/// категории множественного числа — One, Few, Many, Other; не-ASCII символы пишутся как есть
/// (UTF-8), поэтому файл удобен для переводов сообществом. Загрузка допускает комментарии
/// и висячие запятые, но строго проверяет версию схемы, ключи, коды языков и категории.
/// </para>
/// </remarks>
public static class LocalizationJson
{
    /// <summary>Текущая версия схемы JSON.</summary>
    public const int SchemaVersion = 1;

    private const string SchemaVersionProperty = "schemaVersion";
    private const string EntriesProperty = "entries";

    private static readonly PluralCategory[] CanonicalCategories =
    {
        PluralCategory.One,
        PluralCategory.Few,
        PluralCategory.Many,
        PluralCategory.Other,
    };

    private static readonly JsonWriterOptions CompactWriterOptions = new()
    {
        Indented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonWriterOptions IndentedWriterOptions = new()
    {
        Indented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    /// <summary>Экспортирует каталог в JSON.</summary>
    /// <param name="catalog">Каталог строк.</param>
    /// <param name="indented">Форматировать с отступами (по умолчанию да).</param>
    /// <returns>JSON-строка UTF-8.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="catalog"/> равен <see langword="null"/>.</exception>
    public static string Serialize(LocalizationCatalog catalog, bool indented = true)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, indented ? IndentedWriterOptions : CompactWriterOptions))
        {
            writer.WriteStartObject();
            writer.WriteNumber(SchemaVersionProperty, SchemaVersion);
            writer.WriteStartObject(EntriesProperty);
            IReadOnlyList<string> keys = catalog.Keys;
            for (int keyIndex = 0; keyIndex < keys.Count; keyIndex++)
            {
                string key = keys[keyIndex];
                if (!catalog.TryGetEntry(key, out LocalizationEntry entry))
                {
                    continue;
                }

                writer.WriteStartObject(key);
                for (int languageIndex = 0; languageIndex < LocalizationLanguages.All.Count; languageIndex++)
                {
                    GameLanguage language = LocalizationLanguages.All[languageIndex];
                    string code = LocalizationLanguages.GetCode(language);
                    string? text = entry.GetText(language);
                    if (text is not null)
                    {
                        writer.WriteString(code, text);
                        continue;
                    }

                    IReadOnlyDictionary<PluralCategory, string>? forms = entry.GetPluralForms(language);
                    if (forms is null)
                    {
                        continue;
                    }

                    writer.WriteStartObject(code);
                    for (int categoryIndex = 0; categoryIndex < CanonicalCategories.Length; categoryIndex++)
                    {
                        PluralCategory category = CanonicalCategories[categoryIndex];
                        if (forms.TryGetValue(category, out string? form))
                        {
                            writer.WriteString(CategoryToCode(category), form);
                        }
                    }

                    writer.WriteEndObject();
                }

                writer.WriteEndObject();
            }

            writer.WriteEndObject();
            writer.WriteEndObject();
            writer.Flush();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    /// <summary>Загружает каталог из JSON.</summary>
    /// <param name="json">JSON-строка схемы версии 1.</param>
    /// <returns>Новый каталог.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="LocalizationJsonException">JSON некорректен или нарушает схему.</exception>
    public static LocalizationCatalog Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, DocumentOptions);
        }
        catch (JsonException exception)
        {
            throw new LocalizationJsonException("Invalid localization JSON: " + exception.Message, exception);
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new LocalizationJsonException("Localization JSON root must be an object.");
            }

            ReadRoot(root, out JsonElement entriesElement);
            var builder = new LocalizationCatalogBuilder();
            var seenKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (JsonProperty entryProperty in entriesElement.EnumerateObject())
            {
                string key = entryProperty.Name;
                if (!LocalizationCatalogBuilder.IsValidKey(key))
                {
                    throw new LocalizationJsonException($"Invalid localization key '{key}'.");
                }

                if (!seenKeys.Add(key))
                {
                    throw new LocalizationJsonException($"Duplicate localization key '{key}'.");
                }

                if (entryProperty.Value.ValueKind != JsonValueKind.Object)
                {
                    throw new LocalizationJsonException($"Entry '{key}' must be an object of languages.");
                }

                ReadEntry(key, entryProperty.Value, builder);
            }

            return builder.Build();
        }
    }

    private static void ReadRoot(JsonElement root, out JsonElement entries)
    {
        bool hasSchema = false;
        bool hasEntries = false;
        entries = default;
        foreach (JsonProperty property in root.EnumerateObject())
        {
            if (property.NameEquals(SchemaVersionProperty))
            {
                if (hasSchema)
                {
                    throw new LocalizationJsonException($"Duplicate property '{SchemaVersionProperty}'.");
                }

                hasSchema = true;
                if (property.Value.ValueKind != JsonValueKind.Number
                    || !property.Value.TryGetInt32(out int version))
                {
                    throw new LocalizationJsonException("Property 'schemaVersion' must be an integer.");
                }

                if (version != SchemaVersion)
                {
                    throw new LocalizationJsonException(
                        $"Unsupported localization schemaVersion {version}; expected {SchemaVersion}.");
                }
            }
            else if (property.NameEquals(EntriesProperty))
            {
                if (hasEntries)
                {
                    throw new LocalizationJsonException($"Duplicate property '{EntriesProperty}'.");
                }

                hasEntries = true;
                if (property.Value.ValueKind != JsonValueKind.Object)
                {
                    throw new LocalizationJsonException("Property 'entries' must be an object.");
                }

                entries = property.Value;
            }
        }

        if (!hasSchema)
        {
            throw new LocalizationJsonException("Missing required property 'schemaVersion'.");
        }

        if (!hasEntries)
        {
            throw new LocalizationJsonException("Missing required property 'entries'.");
        }
    }

    private static void ReadEntry(string key, JsonElement entryElement, LocalizationCatalogBuilder builder)
    {
        var seenLanguages = new HashSet<GameLanguage>();
        bool hasAnyLanguage = false;
        foreach (JsonProperty languageProperty in entryElement.EnumerateObject())
        {
            hasAnyLanguage = true;
            if (!LocalizationLanguages.TryParseCode(languageProperty.Name, out GameLanguage language))
            {
                throw new LocalizationJsonException(
                    $"Entry '{key}' uses unsupported language '{languageProperty.Name}'.");
            }

            if (!seenLanguages.Add(language))
            {
                throw new LocalizationJsonException(
                    $"Entry '{key}' repeats language '{LocalizationLanguages.GetCode(language)}'.");
            }

            JsonElement value = languageProperty.Value;
            if (value.ValueKind == JsonValueKind.String)
            {
                string? text = value.GetString();
                if (string.IsNullOrWhiteSpace(text))
                {
                    throw new LocalizationJsonException(
                        $"Entry '{key}' language '{LocalizationLanguages.GetCode(language)}' has empty text.");
                }

                builder.AddText(key, language, text);
            }
            else if (value.ValueKind == JsonValueKind.Object)
            {
                ReadPluralForms(key, language, value, builder);
            }
            else
            {
                throw new LocalizationJsonException(
                    $"Entry '{key}' language '{LocalizationLanguages.GetCode(language)}' "
                    + "must be a string or an object of plural forms.");
            }
        }

        if (!hasAnyLanguage)
        {
            throw new LocalizationJsonException($"Entry '{key}' has no translations.");
        }
    }

    private static void ReadPluralForms(
        string key,
        GameLanguage language,
        JsonElement formsElement,
        LocalizationCatalogBuilder builder)
    {
        var seenCategories = new HashSet<PluralCategory>();
        bool hasAnyCategory = false;
        string code = LocalizationLanguages.GetCode(language);
        foreach (JsonProperty formProperty in formsElement.EnumerateObject())
        {
            hasAnyCategory = true;
            if (!TryParseCategory(formProperty.Name, out PluralCategory category))
            {
                throw new LocalizationJsonException(
                    $"Entry '{key}' language '{code}' has unknown plural category '{formProperty.Name}'.");
            }

            if (!PluralRules.IsCategorySupported(language, category))
            {
                throw new LocalizationJsonException(
                    $"Entry '{key}' language '{code}' does not support plural category '{formProperty.Name}'.");
            }

            if (!seenCategories.Add(category))
            {
                throw new LocalizationJsonException(
                    $"Entry '{key}' language '{code}' repeats plural category '{formProperty.Name}'.");
            }

            if (formProperty.Value.ValueKind != JsonValueKind.String)
            {
                throw new LocalizationJsonException(
                    $"Entry '{key}' language '{code}' plural category '{formProperty.Name}' must be a string.");
            }

            string? form = formProperty.Value.GetString();
            if (string.IsNullOrWhiteSpace(form))
            {
                throw new LocalizationJsonException(
                    $"Entry '{key}' language '{code}' plural category '{formProperty.Name}' is empty.");
            }

            builder.AddPlural(key, language, category, form);
        }

        if (!hasAnyCategory)
        {
            throw new LocalizationJsonException(
                $"Entry '{key}' language '{code}' has an empty plural form object.");
        }
    }

    private static string CategoryToCode(PluralCategory category)
        => category switch
        {
            PluralCategory.One => "one",
            PluralCategory.Few => "few",
            PluralCategory.Many => "many",
            PluralCategory.Other => "other",
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, "Unknown plural category."),
        };

    private static bool TryParseCategory(string code, out PluralCategory category)
    {
        switch (code)
        {
            case "one":
                category = PluralCategory.One;
                return true;
            case "few":
                category = PluralCategory.Few;
                return true;
            case "many":
                category = PluralCategory.Many;
                return true;
            case "other":
                category = PluralCategory.Other;
                return true;
            default:
                category = PluralCategory.Other;
                return false;
        }
    }
}
