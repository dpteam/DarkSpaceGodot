using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;

namespace DarkSpace.Core.Secrets;

/// <summary>
/// Сохраняемое представление прогресса по одной секретной системе (примитивы и списки).
/// </summary>
public sealed class SecretAccessStateData
{
    /// <summary>Идентификатор секретной системы.</summary>
    public string SecretId { get; set; } = string.Empty;

    /// <summary>Сколько слухов услышано.</summary>
    public int RumorsHeard { get; set; }

    /// <summary>Известны ли координаты.</summary>
    public bool CoordinatesKnown { get; set; }

    /// <summary>Завершён ли квест входа.</summary>
    public bool QuestCompleted { get; set; }

    /// <summary>Сколько раз игрок входил в систему.</summary>
    public int VisitCount { get; set; }

    /// <summary>Игровая секунда первого входа или −1.</summary>
    public long FirstVisitSecond { get; set; } = -1L;

    /// <summary>Игровая секунда последнего входа или −1.</summary>
    public long LastVisitSecond { get; set; } = -1L;

    /// <summary>Доступность системы.</summary>
    public SecretAvailability Availability { get; set; } = SecretAvailability.Available;

    /// <summary>Израсходованные события.</summary>
    public List<string> ConsumedEventIds { get; set; } = new();

    /// <summary>Изменённые тела.</summary>
    public List<int> AlteredBodyIndices { get; set; } = new();

    /// <summary>Разрушенные тела.</summary>
    public List<int> DestroyedBodyIndices { get; set; } = new();

    /// <summary>Разблокированные достижения.</summary>
    public List<string> AchievementIds { get; set; } = new();

    /// <summary>Создаёт DTO из состояния.</summary>
    /// <param name="state">Состояние прогресса.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static SecretAccessStateData FromState(SecretAccessState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var data = new SecretAccessStateData
        {
            SecretId = state.SecretId,
            RumorsHeard = state.RumorsHeard,
            CoordinatesKnown = state.CoordinatesKnown,
            QuestCompleted = state.QuestCompleted,
            VisitCount = state.VisitCount,
            FirstVisitSecond = state.FirstVisitSecond,
            LastVisitSecond = state.LastVisitSecond,
            Availability = state.Availability,
        };

        data.ConsumedEventIds.AddRange(state.ConsumedEventIds);
        data.AlteredBodyIndices.AddRange(state.AlteredBodyIndices);
        data.DestroyedBodyIndices.AddRange(state.DestroyedBodyIndices);
        data.AchievementIds.AddRange(state.AchievementIds);
        return data;
    }

    /// <summary>Пытается восстановить состояние, отбрасывая некорректные элементы.</summary>
    /// <param name="state">Восстановленное состояние или <see langword="null"/>.</param>
    /// <returns><see langword="false"/>, если идентификатор секрета некорректен.</returns>
    public bool TryToState(out SecretAccessState? state)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(SecretId) || SecretId.Length > 64)
        {
            return false;
        }

        var restored = new SecretAccessState(SecretId);
        restored.RestoreProgress(RumorsHeard, CoordinatesKnown, QuestCompleted);
        restored.RestoreVisits(VisitCount, FirstVisitSecond, LastVisitSecond);
        restored.RestoreAvailability(Availability);

        IReadOnlyList<string>? events = ConsumedEventIds;
        if (events != null)
        {
            for (int i = 0; i < events.Count; i++)
            {
                restored.AddConsumedEventUnchecked(events[i]);
            }
        }

        AddBodies(AlteredBodyIndices, restored.AddAlteredBodyUnchecked);
        AddBodies(DestroyedBodyIndices, restored.AddDestroyedBodyUnchecked);

        IReadOnlyList<string>? achievements = AchievementIds;
        if (achievements != null)
        {
            for (int i = 0; i < achievements.Count; i++)
            {
                restored.AddAchievementUnchecked(achievements[i]);
            }
        }

        state = restored;
        return true;
    }

    private static void AddBodies(List<int>? source, Action<int> add)
    {
        if (source == null)
        {
            return;
        }

        for (int i = 0; i < source.Count; i++)
        {
            add(source[i]);
        }
    }
}

/// <summary>
/// Сохраняемое состояние секретных систем: версии, мировой сид, игровые часы и прогресс по
/// каждой системе.
/// </summary>
/// <remarks>
/// <para>
/// Состояние не входит в <c>SimulationSnapshot</c> и не меняет digest/golden: это отдельный слой
/// приключения. Каталог в сейв не пишется — он правило мира, а не состояние; при загрузке он
/// должен совпадать по версиям контента и правил.
/// </para>
/// <para>
/// Битые записи отбрасываются, числа клампятся, дубликаты идентификаторов схлопываются. Поэтому
/// повреждённый сейв не роняет загрузку, а даёт <see cref="SecretSystemStateLoadStatus.Repaired"/>.
/// </para>
/// </remarks>
public sealed class SecretSystemState
{
    /// <summary>Текущая версия схемы сохранения.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальное число записей о секретах.</summary>
    public const int MaxSecrets = 32;

    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        Formatting = Formatting.None,
        Culture = CultureInfo.InvariantCulture,
        TypeNameHandling = TypeNameHandling.None,
        NullValueHandling = NullValueHandling.Include,
    };

    /// <summary>Версия схемы сохранения.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Версия контента каталога.</summary>
    public int ContentVersion { get; set; } = SecretSystemSeeds.ContentVersion;

    /// <summary>Версия правил доступа и наград.</summary>
    public int RulesetVersion { get; set; } = SecretSystemSeeds.RulesetVersion;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Игровые часы состояния, секунды.</summary>
    public long ClockSecond { get; set; }

    /// <summary>Прогресс по секретным системам.</summary>
    public List<SecretAccessStateData> Secrets { get; set; } = new();

    /// <summary>Создаёт состояние из набора прогрессов.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="clockSecond">Игровые часы (отрицательные трактуются как 0).</param>
    /// <param name="states">Прогресс по секретам (порядок сохраняется).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="states"/> равен <see langword="null"/>.</exception>
    public static SecretSystemState Create(
        ulong worldSeed,
        long clockSecond,
        IEnumerable<SecretAccessState> states)
    {
        ArgumentNullException.ThrowIfNull(states);
        var result = new SecretSystemState
        {
            WorldSeed = worldSeed,
            ClockSecond = Math.Max(0L, clockSecond),
        };

        foreach (SecretAccessState state in states)
        {
            if (result.Secrets.Count >= MaxSecrets)
            {
                break;
            }

            result.Secrets.Add(SecretAccessStateData.FromState(state));
        }

        return result;
    }

    /// <summary>Возвращает прогресс по секрету или <see langword="null"/>.</summary>
    /// <param name="secretId">Идентификатор секрета.</param>
    public SecretAccessState? Find(string? secretId)
    {
        if (string.IsNullOrWhiteSpace(secretId))
        {
            return null;
        }

        for (int i = 0; i < Secrets.Count; i++)
        {
            SecretAccessStateData? data = Secrets[i];
            if (data == null || !string.Equals(data.SecretId, secretId, StringComparison.Ordinal))
            {
                continue;
            }

            return data.TryToState(out SecretAccessState? state) ? state : null;
        }

        return null;
    }

    /// <summary>Возвращает прогресс по секрету, создавая пустой при отсутствии.</summary>
    /// <param name="secretId">Идентификатор секрета.</param>
    /// <exception cref="ArgumentException">Если идентификатор некорректен.</exception>
    public SecretAccessState GetOrCreate(string secretId)
    {
        SecretAccessState? existing = Find(secretId);
        if (existing != null)
        {
            return existing;
        }

        return new SecretAccessState(secretId);
    }

    /// <summary>Сохраняет прогресс, заменяя существующую запись или добавляя новую.</summary>
    /// <param name="state">Состояние прогресса.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Если журнал полон и записи для секрета нет.</exception>
    public void Put(SecretAccessState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        for (int i = 0; i < Secrets.Count; i++)
        {
            SecretAccessStateData? data = Secrets[i];
            if (data != null && string.Equals(data.SecretId, state.SecretId, StringComparison.Ordinal))
            {
                Secrets[i] = SecretAccessStateData.FromState(state);
                return;
            }
        }

        if (Secrets.Count >= MaxSecrets)
        {
            throw new InvalidOperationException(
                $"Состояние секретных систем уже содержит {MaxSecrets} записей.");
        }

        Secrets.Add(SecretAccessStateData.FromState(state));
    }

    /// <summary>Возвращает все корректные состояния прогресса в порядке сохранения.</summary>
    public IReadOnlyList<SecretAccessState> CaptureStates()
    {
        var result = new List<SecretAccessState>(Secrets.Count);
        for (int i = 0; i < Secrets.Count; i++)
        {
            SecretAccessStateData? data = Secrets[i];
            if (data != null && data.TryToState(out SecretAccessState? state) && state != null)
            {
                result.Add(state);
            }
        }

        return result;
    }

    /// <summary>Возвращает исправленную копию состояния (клампы, отброшенные записи).</summary>
    public SecretSystemState Clamped()
    {
        var result = new SecretSystemState
        {
            SchemaVersion = Math.Clamp(SchemaVersion, 1, CurrentSchemaVersion),
            ContentVersion = Math.Max(0, ContentVersion),
            RulesetVersion = Math.Max(0, RulesetVersion),
            WorldSeed = WorldSeed,
            ClockSecond = Math.Max(0L, ClockSecond),
        };

        var seen = new HashSet<string>(StringComparer.Ordinal);
        IReadOnlyList<SecretAccessStateData> source = Secrets
            ?? (IReadOnlyList<SecretAccessStateData>)Array.Empty<SecretAccessStateData>();
        for (int i = 0; i < source.Count; i++)
        {
            SecretAccessStateData? data = source[i];
            if (data == null || !data.TryToState(out SecretAccessState? state) || state == null)
            {
                continue;
            }

            if (!seen.Add(state.SecretId))
            {
                continue;
            }

            result.Secrets.Add(SecretAccessStateData.FromState(state));
            if (result.Secrets.Count >= MaxSecrets)
            {
                break;
            }
        }

        return result;
    }

    /// <summary>Сериализует состояние в детерминированную JSON-строку.</summary>
    /// <param name="state">Состояние.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(SecretSystemState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return JsonConvert.SerializeObject(state, JsonSettings);
    }

    /// <summary>Десериализует состояние из JSON-строки без исправлений.</summary>
    /// <param name="json">JSON, полученный из <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или не содержит состояния.</exception>
    public static SecretSystemState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое состояние секретных систем.");
        }

        try
        {
            SecretSystemState? state = JsonConvert.DeserializeObject<SecretSystemState>(json, JsonSettings);
            if (state == null)
            {
                throw new InvalidDataException("Состояние секретных систем не содержит данных.");
            }

            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Состояние секретных систем повреждено.", ex);
        }
    }

    /// <summary>
    /// Пытается загрузить состояние: пустой/битый JSON даёт пустое состояние и типизированный
    /// статус, а частично испорченные поля — <see cref="SecretSystemStateLoadStatus.Repaired"/>.
    /// </summary>
    /// <param name="json">JSON состояния (может быть <see langword="null"/>).</param>
    /// <param name="state">Загруженное (возможно, исправленное) состояние; никогда не <see langword="null"/>.</param>
    public static SecretSystemStateLoadStatus TryLoad(string? json, out SecretSystemState state)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            state = new SecretSystemState();
            return SecretSystemStateLoadStatus.Empty;
        }

        SecretSystemState loaded;
        try
        {
            loaded = FromJson(json);
        }
        catch (InvalidDataException)
        {
            state = new SecretSystemState();
            return SecretSystemStateLoadStatus.Corrupt;
        }

        SecretSystemState clamped = loaded.Clamped();
        state = clamped;
        return string.Equals(ToJson(loaded), ToJson(clamped), StringComparison.Ordinal)
            ? SecretSystemStateLoadStatus.Ok
            : SecretSystemStateLoadStatus.Repaired;
    }
}
