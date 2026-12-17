using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Language;

/// <summary>Запись выученного слова в JSON-сохранении прогресса.</summary>
public sealed class AlienLearnedWordSave
{
    /// <summary>Стабильный ключ значения корня.</summary>
    public string? Meaning { get; set; }

    /// <summary>Сколько раз слово встречалось/изучалось.</summary>
    public int Discoveries { get; set; }
}

/// <summary>Запись прогресса одного языка в JSON-сохранении.</summary>
public sealed class AlienLearningSaveEntry
{
    /// <summary>Финальный сид языка.</summary>
    public ulong LanguageSeed { get; set; }

    /// <summary>Архетип расы (имя enum).</summary>
    public string? Archetype { get; set; }

    /// <summary>Индекс расы в галактике.</summary>
    public int RaceIndex { get; set; }

    /// <summary>Класс переводчика (имя enum <see cref="AlienTranslatorTier"/>).</summary>
    public string? TranslatorTier { get; set; }

    /// <summary>Выученные слова в стабильном порядке ключей.</summary>
    public List<AlienLearnedWordSave> Words { get; set; } = new();
}

/// <summary>
/// JSON-сохранение прогресса изучения языков и классов переводчиков (schema 1).
/// </summary>
/// <remarks>
/// Контент языка не дублируется: при загрузке язык перегенерируется по сиду, архетипу и
/// индексу расы, а ключи выученных слов проверяются по лексикону. Битые данные, чужая версия
/// схемы, неизвестные классы переводчика и дубликаты отклоняются типизированными ошибками.
/// </remarks>
public sealed class AlienLearningSaveState
{
    /// <summary>Текущая версия схемы.</summary>
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Версия схемы сохранения.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Мировой сид вселенной.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Прогресс по языкам.</summary>
    public List<AlienLearningSaveEntry> Languages { get; set; } = new();

    /// <summary>Создаёт снимок состояния изучения языков.</summary>
    /// <param name="state">Состояние изучения (не <see langword="null"/>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static AlienLearningSaveState Capture(AlienLanguageLearningState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var result = new AlienLearningSaveState
        {
            SchemaVersion = CurrentSchemaVersion,
            WorldSeed = state.WorldSeed,
        };
        foreach (AlienLanguageLearning learning in state.Entries)
        {
            var entry = new AlienLearningSaveEntry
            {
                LanguageSeed = learning.LanguageSeed,
                Archetype = learning.Archetype.ToString(),
                RaceIndex = learning.RaceIndex,
                TranslatorTier = learning.TranslatorTier.ToString(),
            };
            foreach (KeyValuePair<string, int> pair in learning.Discoveries)
            {
                entry.Words.Add(new AlienLearnedWordSave
                {
                    Meaning = pair.Key,
                    Discoveries = pair.Value,
                });
            }

            result.Languages.Add(entry);
        }

        result.Validate();
        return result;
    }

    /// <summary>Сериализует состояние в JSON camelCase.</summary>
    /// <param name="state">Состояние (не <see langword="null"/>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="AlienLanguageException">Если состояние не проходит валидацию.</exception>
    public static string ToJson(AlienLearningSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Validate();
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Сериализует это состояние в JSON.</summary>
    public string ToJson() => ToJson(this);

    /// <summary>Разбирает JSON сохранения прогресса.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson(AlienLearningSaveState)"/>.</param>
    /// <exception cref="AlienLanguageException">Если JSON повреждён или несовместим.</exception>
    public static AlienLearningSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw AlienLanguageMessages.Exception(AlienErrorCode.CorruptData, "Пустое сохранение прогресса языков.");
        }

        AlienLearningSaveState? state;
        try
        {
            state = JsonSerializer.Deserialize<AlienLearningSaveState>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new AlienLanguageException(AlienErrorCode.CorruptData, "Сохранение прогресса языков повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new AlienLanguageException(
                AlienErrorCode.CorruptData,
                "Сохранение прогресса языков имеет неподдерживаемый формат.",
                ex);
        }

        if (state == null)
        {
            throw AlienLanguageMessages.Exception(AlienErrorCode.CorruptData);
        }

        state.Validate();
        return state;
    }

    /// <summary>Пытается разобрать JSON без исключения.</summary>
    /// <param name="json">JSON сохранения.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    public static bool TryFromJson(string? json, out AlienLearningSaveState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = FromJson(json);
            return true;
        }
        catch (AlienLanguageException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Проверяет схему, записи языков и выученные слова.</summary>
    /// <exception cref="AlienLanguageException">Если данные некорректны.</exception>
    public void Validate()
    {
        if (SchemaVersion != CurrentSchemaVersion)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidSchema,
                $"Несовместимая версия схемы прогресса языков: {SchemaVersion}.");
        }

        if (Languages == null)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.CorruptData,
                "Сохранение прогресса не содержит массива languages.");
        }

        var seeds = new HashSet<ulong>();
        foreach (AlienLearningSaveEntry? entry in Languages)
        {
            if (entry == null)
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.CorruptData,
                    "Пустая запись языка в сохранении прогресса.");
            }

            if (!seeds.Add(entry.LanguageSeed))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.CorruptData,
                    $"Дублирующийся сид языка: {entry.LanguageSeed}.");
            }

            if (!TryParseArchetype(entry.Archetype, out _))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.CorruptData,
                    $"Неизвестный архетип расы: «{entry.Archetype}».");
            }

            if (entry.RaceIndex < 0)
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.CorruptData,
                    "Индекс расы в сохранении прогресса отрицателен.");
            }

            if (!AlienTranslatorCatalog.TryParse(entry.TranslatorTier, out _))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.CorruptData,
                    $"Неизвестный класс переводчика: «{entry.TranslatorTier}».");
            }

            if (entry.Words == null)
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.CorruptData,
                    $"Запись языка {entry.LanguageSeed} не содержит массива words.");
            }

            var meanings = new HashSet<string>(StringComparer.Ordinal);
            foreach (AlienLearnedWordSave? word in entry.Words)
            {
                if (word == null || string.IsNullOrWhiteSpace(word.Meaning))
                {
                    throw AlienLanguageMessages.Exception(
                        AlienErrorCode.CorruptData,
                        "Пустая запись выученного слова.");
                }

                if (!meanings.Add(word.Meaning))
                {
                    throw AlienLanguageMessages.Exception(
                        AlienErrorCode.CorruptData,
                        $"Дублирующееся слово «{word.Meaning}» в сохранении прогресса.");
                }

                if (word.Discoveries < AlienLanguageLearning.DiscoveriesForPartial
                    || word.Discoveries > AlienLanguageLearning.MaxDiscoveries)
                {
                    throw AlienLanguageMessages.Exception(
                        AlienErrorCode.CorruptData,
                        $"Некорректное число встреч слова «{word.Meaning}»: {word.Discoveries}.");
                }
            }
        }
    }

    /// <summary>Восстанавливает состояние изучения с проверкой слов по лексикону языка.</summary>
    /// <exception cref="AlienLanguageException">Если данные не соответствуют сиду/версии контента.</exception>
    public AlienLanguageLearningState ToState()
    {
        Validate();
        var result = new AlienLanguageLearningState(WorldSeed);
        var languages = new AlienLanguageState(WorldSeed);
        foreach (AlienLearningSaveEntry entry in Languages)
        {
            if (!TryParseArchetype(entry.Archetype, out RaceArchetype archetype)
                || !AlienTranslatorCatalog.TryParse(entry.TranslatorTier, out AlienTranslatorTier tier))
            {
                throw AlienLanguageMessages.Exception(AlienErrorCode.CorruptData);
            }

            AlienLanguage language = languages.Get(entry.LanguageSeed, archetype, entry.RaceIndex);
            var learning = new AlienLanguageLearning(language, tier);
            foreach (AlienLearnedWordSave word in entry.Words)
            {
                string meaning = word.Meaning!;
                AlienRoot? root = language.Lexicon.Root(meaning);
                if (root == null)
                {
                    throw AlienLanguageMessages.Exception(
                        AlienErrorCode.CorruptData,
                        $"Слово «{meaning}» отсутствует в лексиконе языка {entry.LanguageSeed} (версия контента?).");
                }

                learning.RestoreDiscoveries(language, root.Meaning, word.Discoveries);
            }

            result.AddRestored(learning);
        }

        return result;
    }

    private static bool TryParseArchetype(string? value, out RaceArchetype archetype)
    {
        archetype = default;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        if (!Enum.TryParse(value, ignoreCase: true, out archetype))
        {
            return false;
        }

        return Enum.IsDefined(typeof(RaceArchetype), archetype);
    }
}
