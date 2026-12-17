using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Language;

/// <summary>Запись языка в JSON-сохранении.</summary>
public sealed class AlienLanguageSaveEntry
{
    /// <summary>Финальный сид языка.</summary>
    public ulong Seed { get; set; }

    /// <summary>Архетип расы (имя enum).</summary>
    public string? Archetype { get; set; }

    /// <summary>Индекс расы в галактике.</summary>
    public int RaceIndex { get; set; }

    /// <summary>Alien-название языка.</summary>
    public string? Name { get; set; }

    /// <summary>Русское название наречия.</summary>
    public string? RussianName { get; set; }

    /// <summary>Число согласных в инвентаре.</summary>
    public int Consonants { get; set; }

    /// <summary>Число гласных в инвентаре.</summary>
    public int Vowels { get; set; }

    /// <summary>Порядок слов (число enum).</summary>
    public int WordOrder { get; set; }

    /// <summary>Падежная система (число enum).</summary>
    public int Cases { get; set; }

    /// <summary>Число корней лексикона.</summary>
    public int Roots { get; set; }

    /// <summary>Число фраз.</summary>
    public int Phrases { get; set; }
}

/// <summary>
/// JSON-сохранение языкового состояния (schema 1): мирового сида и списка языков.
/// </summary>
/// <remarks>
/// Контент языка не дублируется: при загрузке он детерминированно перегенерируется по сиду
/// и архетипу, а сохранённая подпись (имя, размеры инвентаря, порядок слов, число корней и фраз)
/// проверяется. Это ловит смену версии контента и битые данные, не раздувая сейв.
/// </remarks>
public sealed class AlienLanguageSaveState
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

    /// <summary>Сохранённые языки.</summary>
    public List<AlienLanguageSaveEntry> Languages { get; set; } = new();

    /// <summary>Создаёт снимок состояния.</summary>
    /// <param name="state">Состояние языкового модуля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static AlienLanguageSaveState Capture(AlienLanguageState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var result = new AlienLanguageSaveState
        {
            SchemaVersion = CurrentSchemaVersion,
            WorldSeed = state.WorldSeed,
        };
        foreach (AlienLanguage language in state.Languages)
        {
            result.Languages.Add(new AlienLanguageSaveEntry
            {
                Seed = language.Seed,
                Archetype = language.Archetype.ToString(),
                RaceIndex = language.RaceIndex,
                Name = language.Name,
                RussianName = language.RussianName,
                Consonants = language.Phonology.Consonants.Count,
                Vowels = language.Phonology.Vowels.Count,
                WordOrder = (int)language.Grammar.WordOrder,
                Cases = (int)language.Grammar.Cases,
                Roots = language.Lexicon.Roots.Count,
                Phrases = language.Phrases.Count,
            });
        }

        return result;
    }

    /// <summary>Сериализует состояние в JSON camelCase.</summary>
    /// <param name="state">Состояние.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="AlienLanguageException">Если состояние не проходит валидацию.</exception>
    public static string ToJson(AlienLanguageSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Validate();
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Сериализует это состояние в JSON.</summary>
    public string ToJson() => ToJson(this);

    /// <summary>Разбирает JSON сохранения.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson(AlienLanguageSaveState)"/>.</param>
    /// <exception cref="AlienLanguageException">Если JSON повреждён или несовместим.</exception>
    public static AlienLanguageSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw AlienLanguageMessages.Exception(AlienErrorCode.CorruptData, "Пустое сохранение языков.");
        }

        AlienLanguageSaveState? state;
        try
        {
            state = JsonSerializer.Deserialize<AlienLanguageSaveState>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new AlienLanguageException(AlienErrorCode.CorruptData, "Сохранение языков повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new AlienLanguageException(
                AlienErrorCode.CorruptData,
                "Сохранение языков имеет неподдерживаемый формат.",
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
    public static bool TryFromJson(string? json, out AlienLanguageSaveState? state)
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

    /// <summary>Проверяет схему и записи.</summary>
    /// <exception cref="AlienLanguageException">Если данные некорректны.</exception>
    public void Validate()
    {
        if (SchemaVersion != CurrentSchemaVersion)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.InvalidSchema,
                $"Несовместимая версия схемы языков: {SchemaVersion}.");
        }

        if (Languages == null)
        {
            throw AlienLanguageMessages.Exception(
                AlienErrorCode.CorruptData,
                "Сохранение языков не содержит массива languages.");
        }

        var seeds = new HashSet<ulong>();
        foreach (AlienLanguageSaveEntry? entry in Languages)
        {
            if (entry == null)
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.CorruptData,
                    "Пустая запись языка в сохранении.");
            }

            if (!seeds.Add(entry.Seed))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.CorruptData,
                    $"Дублирующийся сид языка: {entry.Seed}.");
            }

            if (!TryParseArchetype(entry.Archetype, out _))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.CorruptData,
                    $"Неизвестный архетип расы: «{entry.Archetype}».");
            }

            if (entry.RaceIndex < 0 || entry.Consonants <= 0 || entry.Vowels <= 0
                || entry.Roots <= 0 || entry.Phrases <= 0)
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.CorruptData,
                    "Размеры инвентаря, число корней или фраз некорректны.");
            }

            if (string.IsNullOrWhiteSpace(entry.Name) || string.IsNullOrWhiteSpace(entry.RussianName))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.CorruptData,
                    "Название языка в сохранении пусто.");
            }

            if (!Enum.IsDefined(typeof(AlienWordOrder), entry.WordOrder)
                || !Enum.IsDefined(typeof(AlienCaseSystem), entry.Cases))
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.CorruptData,
                    "Порядок слов или падежная система в сохранении неизвестны.");
            }
        }
    }

    /// <summary>Восстанавливает состояние с проверкой соответствия сиду.</summary>
    /// <exception cref="AlienLanguageException">Если данные не соответствуют сиду/версии контента.</exception>
    public AlienLanguageState ToState()
    {
        Validate();
        var state = new AlienLanguageState(WorldSeed);
        foreach (AlienLanguageSaveEntry entry in Languages)
        {
            if (!TryParseArchetype(entry.Archetype, out RaceArchetype archetype))
            {
                throw AlienLanguageMessages.Exception(AlienErrorCode.CorruptData);
            }

            AlienLanguage language = state.Get(entry.Seed, archetype, entry.RaceIndex);
            if (!string.Equals(language.Name, entry.Name, StringComparison.Ordinal)
                || !string.Equals(language.RussianName, entry.RussianName, StringComparison.Ordinal)
                || language.Phonology.Consonants.Count != entry.Consonants
                || language.Phonology.Vowels.Count != entry.Vowels
                || (int)language.Grammar.WordOrder != entry.WordOrder
                || (int)language.Grammar.Cases != entry.Cases
                || language.Lexicon.Roots.Count != entry.Roots
                || language.Phrases.Count != entry.Phrases)
            {
                throw AlienLanguageMessages.Exception(
                    AlienErrorCode.CorruptData,
                    $"Язык {entry.Seed} не совпадает с сохранённой подписью (версия контента?).");
            }
        }

        return state;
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