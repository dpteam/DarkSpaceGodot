using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Npc.Sleep;

/// <summary>
/// Сохраняемый снимок состояния сна NPC (JSON schema 1, camelCase, строковые enum-ы).
/// </summary>
/// <remarks>
/// При загрузке <see cref="Normalize"/> чинит null-коллекции, нормализует записи, отбрасывает
/// дубликаты/пустые id и ограничивает размер набора <see cref="MaxRecords"/>. Культура
/// инвариантна; системные часы и ГПСЧ не используются.
/// </remarks>
public sealed class NpcSleepSaveState
{
    /// <summary>Текущая версия схемы сохранения.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальное число записей NPC в одном сохранении.</summary>
    public const int MaxRecords = 256;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Версия схемы.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Игровая секунда снимка.</summary>
    public long GameSecond { get; set; }

    /// <summary>Записи NPC.</summary>
    public List<NpcSleepRecord> Records { get; set; } = new();

    /// <summary>Сериализует снимок в JSON camelCase (инвариантная культура).</summary>
    /// <param name="state">Снимок.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(NpcSleepSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.Normalize();
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    /// <summary>Разбирает и нормализует JSON снимка.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или версия схемы несовместима.</exception>
    public static NpcSleepSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое сохранение сна NPC.");
        }

        try
        {
            NpcSleepSaveState? state = JsonSerializer.Deserialize<NpcSleepSaveState>(json, JsonOptions);
            if (state is null)
            {
                throw new InvalidDataException("Сохранение сна NPC не содержит состояния.");
            }

            if (state.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы сна NPC: {state.SchemaVersion}."));
            }

            state.Normalize();
            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Сохранение сна NPC повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Сохранение сна NPC имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON снимка без исключения.</summary>
    /// <param name="json">JSON.</param>
    /// <param name="state">Нормализованный снимок или <see langword="null"/> при ошибке.</param>
    public static bool TryFromJson(string? json, out NpcSleepSaveState? state)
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
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentNullException)
        {
            return false;
        }
    }

    /// <summary>Создаёт нормализованную глубокую копию снимка.</summary>
    public NpcSleepSaveState Clone()
    {
        var copy = new NpcSleepSaveState { SchemaVersion = CurrentSchemaVersion, GameSecond = GameSecond };
        if (Records is not null)
        {
            for (int i = 0; i < Records.Count; i++)
            {
                NpcSleepRecord? record = Records[i];
                if (record is not null)
                {
                    copy.Records.Add(record.Clone());
                }
            }
        }

        copy.Normalize();
        return copy;
    }

    /// <summary>Нормализует снимок: id, дубликаты, лимит, сортировка по id и клампы.</summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        GameSecond = NpcSleepRecord.ClampTimestamp(GameSecond);
        Records ??= new List<NpcSleepRecord>();
        var accepted = new List<NpcSleepRecord>(Math.Min(Records.Count, MaxRecords));
        for (int i = 0; i < Records.Count && accepted.Count < MaxRecords; i++)
        {
            NpcSleepRecord? record = Records[i];
            if (record is null)
            {
                continue;
            }

            record.Normalize();
            if (record.NpcId.Length == 0)
            {
                continue;
            }

            bool duplicate = false;
            for (int j = 0; j < accepted.Count; j++)
            {
                if (string.Equals(accepted[j].NpcId, record.NpcId, StringComparison.Ordinal))
                {
                    duplicate = true;
                    break;
                }
            }

            if (!duplicate)
            {
                accepted.Add(record);
            }
        }

        accepted.Sort((left, right) => string.CompareOrdinal(left.NpcId, right.NpcId));
        Records = accepted;
    }
}
