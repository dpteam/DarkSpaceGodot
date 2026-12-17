using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace DarkSpace.Core.Cheats.SecretCodes;

/// <summary>Запись журнала аудита секретных кодов: когда, какой код, принят ли и какой эффект.</summary>
public sealed class SecretCodeAuditEntry
{
    /// <summary>Порядковый номер записи (с 1, уникален внутри журнала).</summary>
    public long Sequence { get; set; }

    /// <summary>Игровое время попытки в секундах (детерминированное «когда»).</summary>
    public double GameSecond { get; set; }

    /// <summary>Идентификатор кода из каталога.</summary>
    public string CodeId { get; set; } = string.Empty;

    /// <summary>Тип ввода кода на момент попытки.</summary>
    public SecretCodeKind CodeKind { get; set; }

    /// <summary>Попытка принята (код сработал).</summary>
    public bool Allowed { get; set; }

    /// <summary>Причина отказа (<see cref="SecretCodeDenialReason.None"/> при успехе).</summary>
    public SecretCodeDenialReason Reason { get; set; }

    /// <summary>Тип эффекта кода (контракт).</summary>
    public SecretEffectKind EffectKind { get; set; }

    /// <summary>Ключ эффекта кода (контракт).</summary>
    public string EffectKey { get; set; } = string.Empty;

    /// <summary>Детали попытки: первый ли раз, состояние переключателя и т.п.</summary>
    public string Detail { get; set; } = string.Empty;

    /// <summary>Мировой сид, к которому относится попытка.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Идентификатор игрока/актора.</summary>
    public string ActorId { get; set; } = string.Empty;
}

/// <summary>Черновик записи аудита, который передаёт контроллер секретных кодов.</summary>
/// <param name="GameSecond">Игровое время попытки, с.</param>
/// <param name="CodeId">Идентификатор кода.</param>
/// <param name="CodeKind">Тип ввода.</param>
/// <param name="Allowed">Попытка принята.</param>
/// <param name="Reason">Причина отказа (<see cref="SecretCodeDenialReason.None"/> при успехе).</param>
/// <param name="EffectKind">Тип эффекта.</param>
/// <param name="EffectKey">Ключ эффекта.</param>
/// <param name="Detail">Детали попытки.</param>
/// <param name="WorldSeed">Мировой сид.</param>
/// <param name="ActorId">Идентификатор актора.</param>
public readonly record struct SecretCodeAuditDraft(
    double GameSecond,
    string CodeId,
    SecretCodeKind CodeKind,
    bool Allowed,
    SecretCodeDenialReason Reason,
    SecretEffectKind EffectKind,
    string EffectKey,
    string Detail,
    ulong WorldSeed,
    string ActorId);

/// <summary>
/// Журнал аудита секретных кодов: кто/когда/какой код/принят ли/какой эффект.
/// </summary>
/// <remarks>
/// <para>
/// Журнал — чистые данные и JSON schema 1 (camelCase, инвариантная культура). Время передаётся
/// вызывающим слоем, внутри нет доступа к системным часам и системному ГПСЧ.
/// </para>
/// <para>
/// При переполнении вытесняются самые старые записи (<see cref="MaxEntries"/>). При загрузке
/// битые записи отбрасываются, последовательность нормализуется и перенумеровывается.
/// </para>
/// </remarks>
public sealed class SecretCodeAuditLog
{
    /// <summary>Текущая версия схемы журнала аудита.</summary>
    public const int CurrentSchemaVersion = SecretCodesJson.CurrentSchemaVersion;

    /// <summary>Сколько последних записей хранится в журнале.</summary>
    public const int MaxEntries = 256;

    /// <summary>Версия схемы журнала.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Следующий порядковый номер записи.</summary>
    public long NextSequence { get; set; } = 1;

    /// <summary>Записи журнала в порядке добавления.</summary>
    public List<SecretCodeAuditEntry> Entries { get; set; } = new();

    /// <summary>Число записей в журнале.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int Count => Entries?.Count ?? 0;

    /// <summary>Последняя запись или <see langword="null"/> для пустого журнала.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public SecretCodeAuditEntry? Last => Entries is { Count: > 0 } ? Entries[^1] : null;

    /// <summary>Добавляет запись в журнал и возвращает её.</summary>
    /// <param name="draft">Черновик записи.</param>
    /// <returns>Добавленная запись с присвоенным номером.</returns>
    public SecretCodeAuditEntry Record(in SecretCodeAuditDraft draft)
    {
        Entries ??= new List<SecretCodeAuditEntry>();
        if (Entries.Count >= MaxEntries)
        {
            Entries.RemoveAt(0);
        }

        long sequence = NextSequence <= 0 ? 1 : NextSequence;
        bool allowed = draft.Allowed;
        SecretCodeDenialReason reason = allowed
            ? SecretCodeDenialReason.None
            : (Enum.IsDefined(typeof(SecretCodeDenialReason), draft.Reason)
                && draft.Reason != SecretCodeDenialReason.None
                ? draft.Reason
                : SecretCodeDenialReason.InvalidInput);
        SecretCodeKind kind = Enum.IsDefined(typeof(SecretCodeKind), draft.CodeKind)
            ? draft.CodeKind
            : SecretCodeKind.Unknown;
        SecretEffectKind effectKind = Enum.IsDefined(typeof(SecretEffectKind), draft.EffectKind)
            ? draft.EffectKind
            : SecretEffectKind.None;

        var entry = new SecretCodeAuditEntry
        {
            Sequence = sequence,
            GameSecond = SecretCodesJson.SanitizeSeconds(draft.GameSecond),
            CodeId = SecretCodesJson.NormalizeText(draft.CodeId, SecretCodesJson.MaxCodeIdLength),
            CodeKind = kind,
            Allowed = allowed,
            Reason = reason,
            EffectKind = effectKind,
            EffectKey = SecretCodesJson.NormalizeText(draft.EffectKey, SecretCodesJson.MaxCodeIdLength),
            Detail = SecretCodesJson.NormalizeText(draft.Detail, SecretCodesJson.MaxDetailLength),
            WorldSeed = draft.WorldSeed,
            ActorId = SecretCodesJson.NormalizeText(draft.ActorId, SecretCodesJson.MaxActorLength),
        };

        Entries.Add(entry);
        NextSequence = sequence >= long.MaxValue ? long.MaxValue : sequence + 1;
        return entry;
    }

    /// <summary>Возвращает копию списка записей (журнал нельзя менять снаружи).</summary>
    /// <returns>Копия записей в порядке добавления.</returns>
    public IReadOnlyList<SecretCodeAuditEntry> Snapshot()
    {
        var copy = new List<SecretCodeAuditEntry>(Count);
        if (Entries is null)
        {
            return copy;
        }

        for (int i = 0; i < Entries.Count; i++)
        {
            if (Entries[i] is not null)
            {
                copy.Add(CloneEntry(Entries[i]));
            }
        }

        return copy;
    }

    /// <summary>Возвращает записи указанного кода в порядке добавления.</summary>
    /// <param name="codeId">Идентификатор кода.</param>
    /// <returns>Копия подходящих записей.</returns>
    public IReadOnlyList<SecretCodeAuditEntry> Find(string? codeId)
    {
        var result = new List<SecretCodeAuditEntry>();
        string normalized = SecretCodesJson.NormalizeText(codeId, SecretCodesJson.MaxCodeIdLength);
        if (normalized.Length == 0 || Entries is null)
        {
            return result;
        }

        for (int i = 0; i < Entries.Count; i++)
        {
            SecretCodeAuditEntry? entry = Entries[i];
            if (entry is not null && string.Equals(entry.CodeId, normalized, StringComparison.OrdinalIgnoreCase))
            {
                result.Add(CloneEntry(entry));
            }
        }

        return result;
    }

    /// <summary>Очищает журнал и сбрасывает последовательность.</summary>
    public void Clear()
    {
        Entries = new List<SecretCodeAuditEntry>();
        NextSequence = 1;
    }

    /// <summary>Создаёт глубокую копию журнала.</summary>
    /// <returns>Независимая копия журнала.</returns>
    public SecretCodeAuditLog Clone()
    {
        var copy = new SecretCodeAuditLog
        {
            SchemaVersion = CurrentSchemaVersion,
            NextSequence = NextSequence,
            Entries = new List<SecretCodeAuditEntry>(Count),
        };

        if (Entries is not null)
        {
            for (int i = 0; i < Entries.Count; i++)
            {
                if (Entries[i] is not null)
                {
                    copy.Entries.Add(CloneEntry(Entries[i]));
                }
            }
        }

        return copy;
    }

    /// <summary>
    /// Нормализует журнал: чинит null-коллекцию, отбрасывает некорректные записи,
    /// сортирует по последовательности/времени/коду и перенумеровывает последние <see cref="MaxEntries"/>.
    /// </summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        Entries ??= new List<SecretCodeAuditEntry>();

        var candidates = new List<SecretCodeAuditEntry>(Entries.Count);
        for (int i = 0; i < Entries.Count; i++)
        {
            SecretCodeAuditEntry? entry = Entries[i];
            if (entry is null)
            {
                continue;
            }

            string codeId = SecretCodesJson.NormalizeText(entry.CodeId, SecretCodesJson.MaxCodeIdLength);
            if (codeId.Length == 0
                || !Enum.IsDefined(typeof(SecretCodeKind), entry.CodeKind)
                || entry.CodeKind == SecretCodeKind.Unknown)
            {
                continue;
            }

            SecretCodeDenialReason reason = Enum.IsDefined(typeof(SecretCodeDenialReason), entry.Reason)
                ? entry.Reason
                : SecretCodeDenialReason.InvalidInput;
            if (entry.Allowed)
            {
                reason = SecretCodeDenialReason.None;
            }
            else if (reason == SecretCodeDenialReason.None)
            {
                reason = SecretCodeDenialReason.InvalidInput;
            }

            SecretEffectKind effectKind = Enum.IsDefined(typeof(SecretEffectKind), entry.EffectKind)
                ? entry.EffectKind
                : SecretEffectKind.None;

            entry.Sequence = Math.Max(0L, entry.Sequence);
            entry.GameSecond = SecretCodesJson.SanitizeSeconds(entry.GameSecond);
            entry.CodeId = codeId;
            entry.Reason = reason;
            entry.EffectKind = effectKind;
            entry.EffectKey = SecretCodesJson.NormalizeText(entry.EffectKey, SecretCodesJson.MaxCodeIdLength);
            entry.Detail = SecretCodesJson.NormalizeText(entry.Detail, SecretCodesJson.MaxDetailLength);
            entry.ActorId = SecretCodesJson.NormalizeText(entry.ActorId, SecretCodesJson.MaxActorLength);
            candidates.Add(entry);
        }

        candidates.Sort(static (left, right) =>
        {
            int bySequence = left.Sequence.CompareTo(right.Sequence);
            if (bySequence != 0)
            {
                return bySequence;
            }

            int byTime = left.GameSecond.CompareTo(right.GameSecond);
            if (byTime != 0)
            {
                return byTime;
            }

            int byCode = string.Compare(left.CodeId, right.CodeId, StringComparison.Ordinal);
            return byCode != 0 ? byCode : left.Allowed.CompareTo(right.Allowed);
        });

        int start = candidates.Count > MaxEntries ? candidates.Count - MaxEntries : 0;
        var normalized = new List<SecretCodeAuditEntry>(candidates.Count - start);
        for (int i = start; i < candidates.Count; i++)
        {
            SecretCodeAuditEntry entry = candidates[i];
            entry.Sequence = normalized.Count + 1L;
            normalized.Add(entry);
        }

        Entries = normalized;
        NextSequence = normalized.Count + 1L;
    }

    /// <summary>Возвращает список проблем журнала; пустой список означает корректность.</summary>
    /// <returns>Текстовые описания проблем.</returns>
    public IReadOnlyList<string> Validate()
    {
        var issues = new List<string>();
        if (SchemaVersion != CurrentSchemaVersion)
        {
            issues.Add("Несовместимая версия схемы журнала аудита секретных кодов.");
        }

        if (Entries is null)
        {
            issues.Add("Список записей журнала аудита отсутствует.");
            return issues;
        }

        if (Entries.Count > MaxEntries)
        {
            issues.Add("Журнал аудита превышает максимальный размер.");
        }

        var seenSequences = new HashSet<long>();
        for (int i = 0; i < Entries.Count; i++)
        {
            SecretCodeAuditEntry? entry = Entries[i];
            if (entry is null)
            {
                issues.Add("Журнал аудита содержит пустую запись.");
                continue;
            }

            if (entry.Sequence != i + 1L)
            {
                issues.Add("Последовательность записей журнала аудита нарушена.");
            }

            if (!seenSequences.Add(entry.Sequence))
            {
                issues.Add("Дублирующийся номер записи журнала аудита.");
            }

            if (!SecretCodesJson.IsValidSeconds(entry.GameSecond))
            {
                issues.Add("Некорректное игровое время в записи журнала аудита.");
            }

            if (string.IsNullOrWhiteSpace(entry.CodeId) || entry.CodeId.Length > SecretCodesJson.MaxCodeIdLength)
            {
                issues.Add("Некорректный идентификатор кода в журнале аудита.");
            }

            if (!Enum.IsDefined(typeof(SecretCodeKind), entry.CodeKind) || entry.CodeKind == SecretCodeKind.Unknown)
            {
                issues.Add("Некорректный тип кода в журнале аудита.");
            }

            if (!Enum.IsDefined(typeof(SecretCodeDenialReason), entry.Reason))
            {
                issues.Add("Некорректная причина отказа в журнале аудита.");
            }

            if (!Enum.IsDefined(typeof(SecretEffectKind), entry.EffectKind))
            {
                issues.Add("Некорректный тип эффекта в журнале аудита.");
            }

            if (entry.Allowed && entry.Reason != SecretCodeDenialReason.None)
            {
                issues.Add("Принятая запись журнала аудита не может иметь причину отказа.");
            }

            if (!entry.Allowed && entry.Reason == SecretCodeDenialReason.None)
            {
                issues.Add("Отклонённая запись журнала аудита должна иметь причину отказа.");
            }

            if (entry.Detail is null || entry.Detail.Length > SecretCodesJson.MaxDetailLength)
            {
                issues.Add("Некорректные детали записи журнала аудита.");
            }

            if (entry.EffectKey is null || entry.EffectKey.Length > SecretCodesJson.MaxCodeIdLength)
            {
                issues.Add("Некорректный ключ эффекта в журнале аудита.");
            }

            if (entry.ActorId is null || entry.ActorId.Length > SecretCodesJson.MaxActorLength)
            {
                issues.Add("Некорректный идентификатор актора в журнале аудита.");
            }
        }

        if (NextSequence != Entries.Count + 1L)
        {
            issues.Add("Следующий номер записи журнала аудита не согласован с числом записей.");
        }

        return issues;
    }

    /// <summary>Сериализует журнал в детерминированный JSON camelCase.</summary>
    /// <param name="log">Журнал аудита.</param>
    /// <returns>JSON-строка.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="log"/> равен <see langword="null"/>.</exception>
    public static string ToJson(SecretCodeAuditLog log)
    {
        ArgumentNullException.ThrowIfNull(log);
        return JsonSerializer.Serialize(log.Clone(), SecretCodesJson.Options);
    }

    /// <summary>Разбирает и нормализует JSON журнала аудита.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <returns>Нормализованный журнал.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или версия схемы несовместима.</exception>
    public static SecretCodeAuditLog FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустой журнал аудита секретных кодов.");
        }

        try
        {
            SecretCodeAuditLog? log = JsonSerializer.Deserialize<SecretCodeAuditLog>(
                json,
                SecretCodesJson.Options);
            if (log is null)
            {
                throw new InvalidDataException("Журнал аудита секретных кодов не содержит состояния.");
            }

            if (log.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы журнала аудита секретных кодов: {log.SchemaVersion}."));
            }

            log.Normalize();
            return log;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Журнал аудита секретных кодов повреждён.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Журнал аудита секретных кодов имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON журнала аудита без исключения.</summary>
    /// <param name="json">JSON журнала (может быть <see langword="null"/>).</param>
    /// <param name="log">Нормализованный журнал или <see langword="null"/> при ошибке.</param>
    /// <returns><see langword="true"/> при успехе.</returns>
    public static bool TryFromJson(string? json, out SecretCodeAuditLog? log)
    {
        log = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            log = FromJson(json);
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

    private static SecretCodeAuditEntry CloneEntry(SecretCodeAuditEntry source) => new()
    {
        Sequence = source.Sequence,
        GameSecond = source.GameSecond,
        CodeId = source.CodeId,
        CodeKind = source.CodeKind,
        Allowed = source.Allowed,
        Reason = source.Reason,
        EffectKind = source.EffectKind,
        EffectKey = source.EffectKey,
        Detail = source.Detail,
        WorldSeed = source.WorldSeed,
        ActorId = source.ActorId,
    };
}
