using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Sandbox;

/// <summary>Запись журнала аудита: кто, когда, что включил/сделал и почему.</summary>
public sealed class SandboxAuditEntry
{
    /// <summary>Порядковый номер записи (с 1, уникален внутри журнала).</summary>
    public long Sequence { get; set; }

    /// <summary>Игровое время операции в секундах (детерминированное «когда»).</summary>
    public long GameSecond { get; set; }

    /// <summary>Идентификатор игрока/актора.</summary>
    public string ActorId { get; set; } = string.Empty;

    /// <summary>Имя игрока/актора.</summary>
    public string ActorName { get; set; } = string.Empty;

    /// <summary>Роль актора на момент операции.</summary>
    public PlayerRole Role { get; set; }

    /// <summary>Выполненная операция.</summary>
    public SandboxOperationKind Operation { get; set; }

    /// <summary>Затронутая функция песочницы (если применимо).</summary>
    public SandboxFeature Feature { get; set; }

    /// <summary>Операция разрешена.</summary>
    public bool Allowed { get; set; }

    /// <summary>Причина отказа (<see cref="SandboxDenialReason.None"/> при успехе).</summary>
    public SandboxDenialReason Reason { get; set; }

    /// <summary>Текст причины/пояснения для человека.</summary>
    public string ReasonText { get; set; } = string.Empty;

    /// <summary>Детали операции: цель, количество, включённые флаги.</summary>
    public string Detail { get; set; } = string.Empty;

    /// <summary>Мировой сид, к которому относится операция.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Идентификатор песочной сессии (пусто, если операция не относилась к сессии).</summary>
    public string SessionId { get; set; } = string.Empty;

    /// <summary>Код песочной комнаты (пусто в одиночной игре).</summary>
    public string RoomCode { get; set; } = string.Empty;
}

/// <summary>Черновик записи аудита, который передаёт вызывающий слой (симуляция, сеть, UI).</summary>
/// <param name="GameSecond">Игровое время операции, с.</param>
/// <param name="Role">Роль актора.</param>
/// <param name="Operation">Операция.</param>
/// <param name="ActorId">Идентификатор актора.</param>
/// <param name="ActorName">Имя актора.</param>
/// <param name="Allowed">Операция разрешена.</param>
/// <param name="Reason">Причина отказа.</param>
/// <param name="ReasonText">Текст причины/пояснения.</param>
/// <param name="Detail">Детали операции.</param>
/// <param name="WorldSeed">Мировой сид.</param>
/// <param name="SessionId">Идентификатор песочной сессии.</param>
/// <param name="Feature">Затронутая функция.</param>
/// <param name="RoomCode">Код песочной комнаты.</param>
public readonly record struct SandboxAuditDraft(
    long GameSecond,
    PlayerRole Role,
    SandboxOperationKind Operation,
    string ActorId,
    string ActorName,
    bool Allowed,
    SandboxDenialReason Reason,
    string ReasonText,
    string Detail,
    ulong WorldSeed,
    string SessionId,
    SandboxFeature Feature = SandboxFeature.None,
    string RoomCode = "");

/// <summary>
/// Журнал аудита песочницы: кто/когда/что включил, роль, мировой сид и причина.
/// </summary>
/// <remarks>
/// <para>
/// Журнал — чистые данные и JSON schema 1. Токены и секреты в него не пишутся: только результат
/// проверки прав. При переполнении вытесняются самые старые записи, при загрузке битые записи
/// отбрасываются, последовательность нормализуется.
/// </para>
/// <para>
/// Запись детерминирована: время передаётся вызывающим слоем, внутри нет доступа к системным часам.
/// </para>
/// </remarks>
public sealed class SandboxAuditLog
{
    /// <summary>Текущая версия схемы журнала аудита.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Сколько последних записей хранится в журнале.</summary>
    public const int MaxEntries = 1024;

    /// <summary>Версия схемы журнала.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Следующий порядковый номер записи.</summary>
    public long NextSequence { get; set; } = 1;

    /// <summary>Записи журнала в порядке добавления.</summary>
    public List<SandboxAuditEntry> Entries { get; set; } = new();

    /// <summary>Число записей в журнале.</summary>
    [JsonIgnore]
    public int Count => Entries.Count;

    /// <summary>Последняя запись или <see langword="null"/> для пустого журнала.</summary>
    [JsonIgnore]
    public SandboxAuditEntry? Last => Entries.Count == 0 ? null : Entries[^1];

    /// <summary>Добавляет запись в журнал и возвращает её.</summary>
    /// <param name="draft">Черновик записи.</param>
    public SandboxAuditEntry Record(in SandboxAuditDraft draft)
    {
        Entries ??= new List<SandboxAuditEntry>();
        if (Entries.Count >= MaxEntries)
        {
            Entries.RemoveAt(0);
        }

        long sequence = NextSequence <= 0 ? 1 : NextSequence;
        var entry = new SandboxAuditEntry
        {
            Sequence = sequence,
            GameSecond = Math.Max(0L, draft.GameSecond),
            ActorId = SandboxJson.NormalizeText(draft.ActorId, SandboxJson.MaxActorLength),
            ActorName = SandboxJson.NormalizeText(draft.ActorName, SandboxJson.MaxActorLength),
            Role = SandboxJson.IsValidRole(draft.Role) ? draft.Role : PlayerRole.Player,
            Operation = Enum.IsDefined(typeof(SandboxOperationKind), draft.Operation)
                ? draft.Operation
                : SandboxOperationKind.UnknownOperation,
            Feature = (draft.Feature & SandboxFeature.All),
            Allowed = draft.Allowed,
            Reason = Enum.IsDefined(typeof(SandboxDenialReason), draft.Reason)
                ? draft.Reason
                : SandboxDenialReason.UnknownOperation,
            ReasonText = SandboxJson.NormalizeText(draft.ReasonText, SandboxJson.MaxReasonLength),
            Detail = SandboxJson.NormalizeText(draft.Detail, SandboxJson.MaxDetailLength),
            WorldSeed = draft.WorldSeed,
            SessionId = SandboxJson.NormalizeText(draft.SessionId, SandboxJson.MaxSessionLength),
            RoomCode = SandboxJson.NormalizeText(draft.RoomCode, 16),
        };

        Entries.Add(entry);
        NextSequence = sequence >= long.MaxValue ? long.MaxValue : sequence + 1;
        return entry;
    }

    /// <summary>Возвращает копию списка записей (журнал нельзя менять снаружи).</summary>
    public IReadOnlyList<SandboxAuditEntry> Snapshot()
    {
        var copy = new List<SandboxAuditEntry>(Entries.Count);
        for (int i = 0; i < Entries.Count; i++)
        {
            copy.Add(CloneEntry(Entries[i]));
        }

        return copy;
    }

    /// <summary>Возвращает записи указанной операции в порядке добавления.</summary>
    /// <param name="operation">Операция.</param>
    public IReadOnlyList<SandboxAuditEntry> Find(SandboxOperationKind operation)
    {
        var result = new List<SandboxAuditEntry>();
        for (int i = 0; i < Entries.Count; i++)
        {
            if (Entries[i].Operation == operation)
            {
                result.Add(CloneEntry(Entries[i]));
            }
        }

        return result;
    }

    /// <summary>Очищает журнал и сбрасывает последовательность.</summary>
    public void Clear()
    {
        Entries = new List<SandboxAuditEntry>();
        NextSequence = 1;
    }

    /// <summary>Создаёт глубокую копию журнала.</summary>
    public SandboxAuditLog Clone()
    {
        var copy = new SandboxAuditLog
        {
            SchemaVersion = CurrentSchemaVersion,
            NextSequence = NextSequence,
        };
        for (int i = 0; i < Entries.Count; i++)
        {
            copy.Entries.Add(CloneEntry(Entries[i]));
        }

        return copy;
    }

    /// <summary>
    /// Нормализует журнал: чинит null-коллекцию, отбрасывает невалидные записи,
    /// сортирует по последовательности, оставляет последние <see cref="MaxEntries"/> и перенумеровывает.
    /// </summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        Entries ??= new List<SandboxAuditEntry>();

        var candidates = new List<SandboxAuditEntry>(Entries.Count);
        for (int i = 0; i < Entries.Count; i++)
        {
            SandboxAuditEntry? entry = Entries[i];
            if (entry is null
                || !SandboxJson.IsValidRole(entry.Role)
                || !Enum.IsDefined(typeof(SandboxOperationKind), entry.Operation)
                || !Enum.IsDefined(typeof(SandboxDenialReason), entry.Reason))
            {
                continue;
            }

            entry.GameSecond = Math.Max(0L, entry.GameSecond);
            entry.ActorId = SandboxJson.NormalizeText(entry.ActorId, SandboxJson.MaxActorLength);
            entry.ActorName = SandboxJson.NormalizeText(entry.ActorName, SandboxJson.MaxActorLength);
            entry.Feature &= SandboxFeature.All;
            entry.ReasonText = SandboxJson.NormalizeText(entry.ReasonText, SandboxJson.MaxReasonLength);
            entry.Detail = SandboxJson.NormalizeText(entry.Detail, SandboxJson.MaxDetailLength);
            entry.SessionId = SandboxJson.NormalizeText(entry.SessionId, SandboxJson.MaxSessionLength);
            entry.RoomCode = SandboxJson.NormalizeText(entry.RoomCode, 16);
            candidates.Add(entry);
        }

        candidates.Sort(static (left, right) =>
        {
            int bySequence = left.Sequence.CompareTo(right.Sequence);
            if (bySequence != 0)
            {
                return bySequence;
            }

            int bySecond = left.GameSecond.CompareTo(right.GameSecond);
            return bySecond != 0
                ? bySecond
                : string.Compare(left.ActorId, right.ActorId, StringComparison.Ordinal);
        });

        int start = candidates.Count > MaxEntries ? candidates.Count - MaxEntries : 0;
        var normalized = new List<SandboxAuditEntry>(candidates.Count - start);
        for (int i = start; i < candidates.Count; i++)
        {
            SandboxAuditEntry entry = candidates[i];
            entry.Sequence = normalized.Count + 1L;
            normalized.Add(entry);
        }

        Entries = normalized;
        NextSequence = normalized.Count + 1L;
    }

    /// <summary>Сериализует журнал в детерминированный JSON camelCase.</summary>
    /// <param name="log">Журнал аудита.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="log"/> равен <see langword="null"/>.</exception>
    public static string ToJson(SandboxAuditLog log)
    {
        ArgumentNullException.ThrowIfNull(log);
        return JsonSerializer.Serialize(log.Clone(), SandboxJson.Options);
    }

    /// <summary>Разбирает и нормализует JSON журнала аудита.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или версия схемы несовместима.</exception>
    public static SandboxAuditLog FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустой журнал аудита песочницы.");
        }

        try
        {
            SandboxAuditLog? log = JsonSerializer.Deserialize<SandboxAuditLog>(
                json,
                SandboxJson.Options);
            if (log is null)
            {
                throw new InvalidDataException("Журнал аудита песочницы не содержит состояния.");
            }

            if (log.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы журнала аудита песочницы: {log.SchemaVersion}."));
            }

            log.Normalize();
            return log;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Журнал аудита песочницы повреждён.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Журнал аудита песочницы имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON журнала аудита без исключения.</summary>
    /// <param name="json">JSON журнала (может быть <see langword="null"/>).</param>
    /// <param name="log">Нормализованный журнал или <see langword="null"/> при ошибке.</param>
    public static bool TryFromJson(string? json, out SandboxAuditLog? log)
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

    private static SandboxAuditEntry CloneEntry(SandboxAuditEntry entry) => new()
    {
        Sequence = entry.Sequence,
        GameSecond = entry.GameSecond,
        ActorId = entry.ActorId,
        ActorName = entry.ActorName,
        Role = entry.Role,
        Operation = entry.Operation,
        Feature = entry.Feature,
        Allowed = entry.Allowed,
        Reason = entry.Reason,
        ReasonText = entry.ReasonText,
        Detail = entry.Detail,
        WorldSeed = entry.WorldSeed,
        SessionId = entry.SessionId,
        RoomCode = entry.RoomCode,
    };
}