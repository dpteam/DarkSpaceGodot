using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using DarkSpace.Core.Simulation.Run;

namespace DarkSpace.Core.Rewards;

/// <summary>Сохранённая разблокировка достижения с игровой секундой.</summary>
public sealed class UnlockedAchievementData
{
    /// <summary>Идентификатор достижения.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Игровая секунда разблокировки (не меньше нуля).</summary>
    public long UnlockedAtSecond { get; set; }
}

/// <summary>Сохранённая идентичность учтённого закрытого рейса.</summary>
public sealed class RecordedRunData
{
    /// <summary>Номер смены.</summary>
    public int RunIndex { get; set; }

    /// <summary>Сид смены.</summary>
    public ulong RunSeed { get; set; }

    /// <summary>Статус закрытой смены.</summary>
    public RunStatus Status { get; set; }

    /// <summary>Ключ идентичности рейса (сид + номер смены).</summary>
    [JsonIgnore]
    public string RunKey => $"{RunSeed}:{RunIndex}";
}

/// <summary>
/// Сериализуемое состояние системы наград: статистика, разблокировки, активные титул/рамка
/// и журнал учтённых рейсов.
/// </summary>
/// <remarks>
/// <para>
/// Формат JSON — camelCase, инвариантная культура, версия схемы <see cref="CurrentSchemaVersion"/>.
/// Неизвестная или будущая версия схемы, пустой или битый JSON отвергаются
/// <see cref="TryFromJson"/>; загрузка нормализует отрицательные/нечисловые значения,
/// дубликаты, неизвестные идентификаторы и недоступные активные косметические награды.
/// </para>
/// <para>
/// Полей ежедневных серий, таймеров сгорания, платных валют и иных механик упущенной выгоды нет.
/// </para>
/// </remarks>
public sealed class RewardsSaveState
{
    /// <summary>Текущая версия схемы JSON.</summary>
    /// <remarks>
    /// v2 добавил категории «Основные», «Рофлы», «314ZD3C» и побочные ветки. Разблокировки
    /// по-прежнему хранятся по стабильным id, поэтому миграция v1→v2 сохраняет статистику,
    /// открытые достижения и косметику без переименований.
    /// </remarks>
    public const int CurrentSchemaVersion = 2;

    /// <summary>Минимальная поддерживаемая версия схемы (v1 читается и мигрирует в v2).</summary>
    public const int OldestSupportedSchemaVersion = 1;

    /// <summary>Максимум хранимых идентичностей учтённых рейсов.</summary>
    public const int MaxRecordedRuns = 256;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    /// <summary>Версия схемы состояния.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Накопленная статистика пилота.</summary>
    public PlayerStats Stats { get; set; } = new();

    /// <summary>Разблокированные достижения в порядке каталога.</summary>
    public List<UnlockedAchievementData> Unlocked { get; set; } = new();

    /// <summary>Активный титул или пустая строка.</summary>
    public string ActiveTitleId { get; set; } = string.Empty;

    /// <summary>Активная рамка или пустая строка.</summary>
    public string ActiveFrameId { get; set; } = string.Empty;

    /// <summary>Учтённые закрытые рейсы (от старых к новым, не больше <see cref="MaxRecordedRuns"/>).</summary>
    public List<RecordedRunData> RecordedRuns { get; set; } = new();

    /// <summary>
    /// Сериализует состояние в отформатированный JSON (camelCase, инвариантная культура).
    /// </summary>
    public string ToJson()
    {
        Normalize();
        return JsonSerializer.Serialize(this, JsonOptions);
    }

    /// <summary>
    /// Разбирает JSON состояния наград; при ошибке, пустом вводе или несовместимой версии схемы
    /// возвращает <see langword="false"/> и новое пустое состояние.
    /// </summary>
    /// <param name="json">Текст JSON.</param>
    /// <param name="state">Разобранное нормализованное состояние или новое пустое при ошибке.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран и прошёл проверку схемы.</returns>
    public static bool TryFromJson(string? json, out RewardsSaveState state)
    {
        state = new RewardsSaveState();
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            RewardsSaveState? parsed = JsonSerializer.Deserialize<RewardsSaveState>(json, JsonOptions);
            if (parsed is null
                || parsed.SchemaVersion < OldestSupportedSchemaVersion
                || parsed.SchemaVersion > CurrentSchemaVersion)
            {
                return false;
            }

            parsed.Migrate();
            parsed.Normalize();
            state = parsed;
            return true;
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>
    /// Разбирает JSON состояния наград, бросая исключение на битых данных.
    /// </summary>
    /// <param name="json">Текст JSON.</param>
    /// <returns>Восстановленное нормализованное состояние.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или несовместим по версии.</exception>
    public static RewardsSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (!TryFromJson(json, out RewardsSaveState state))
        {
            throw new InvalidDataException("Сохранение наград пусто, повреждено или имеет несовместимую версию схемы.");
        }

        return state;
    }

    /// <summary>Возвращает нормализованную глубокую копию состояния.</summary>
    public RewardsSaveState CloneNormalized()
    {
        var copy = new RewardsSaveState
        {
            SchemaVersion = SchemaVersion,
            Stats = Stats is null ? new PlayerStats() : Stats.Clone(),
            Unlocked = new List<UnlockedAchievementData>(),
            ActiveTitleId = ActiveTitleId ?? string.Empty,
            ActiveFrameId = ActiveFrameId ?? string.Empty,
            RecordedRuns = new List<RecordedRunData>(),
        };

        if (Unlocked is not null)
        {
            foreach (UnlockedAchievementData entry in Unlocked)
            {
                if (entry is null)
                {
                    continue;
                }

                copy.Unlocked.Add(new UnlockedAchievementData
                {
                    Id = entry.Id ?? string.Empty,
                    UnlockedAtSecond = entry.UnlockedAtSecond,
                });
            }
        }

        if (RecordedRuns is not null)
        {
            foreach (RecordedRunData run in RecordedRuns)
            {
                if (run is null)
                {
                    continue;
                }

                copy.RecordedRuns.Add(new RecordedRunData
                {
                    RunIndex = run.RunIndex,
                    RunSeed = run.RunSeed,
                    Status = run.Status,
                });
            }
        }

        copy.Normalize();
        return copy;
    }

    /// <summary>
    /// Приводит старую схему к текущей. v1→v2 не переименовывает достижения: категории
    /// вычисляются кодом, а сохранённые id и статистика остаются прежними.
    /// </summary>
    public void Migrate()
    {
        if (SchemaVersion < 2)
        {
            SchemaVersion = 2;
        }
    }

    /// <summary>
    /// Приводит состояние к допустимому виду: чинит null-списки, зажимает статистику, убирает
    /// дубликаты и неизвестные достижения/рейсы, сбрасывает недоступные активные титул и рамку.
    /// </summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        Stats ??= new PlayerStats();
        Stats.Normalize();

        var times = new Dictionary<string, long>(StringComparer.Ordinal);
        if (Unlocked is not null)
        {
            foreach (UnlockedAchievementData entry in Unlocked)
            {
                if (entry is null || string.IsNullOrEmpty(entry.Id) || RewardCatalog.Get(entry.Id) is null)
                {
                    continue;
                }

                long second = entry.UnlockedAtSecond < 0 ? 0 : entry.UnlockedAtSecond;
                if (!times.TryGetValue(entry.Id, out long existing) || second < existing)
                {
                    times[entry.Id] = second;
                }
            }
        }

        var normalizedUnlocked = new List<UnlockedAchievementData>(times.Count);
        var unlockedIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (AchievementDefinition definition in AchievementCatalog.All)
        {
            if (times.TryGetValue(definition.Id, out long second))
            {
                normalizedUnlocked.Add(new UnlockedAchievementData
                {
                    Id = definition.Id,
                    UnlockedAtSecond = second,
                });
                unlockedIds.Add(definition.Id);
            }
        }

        Unlocked = normalizedUnlocked;

        ActiveTitleId ??= string.Empty;
        ActiveFrameId ??= string.Empty;
        if (!IsRewardUnlocked(ActiveTitleId, RewardKind.Title, unlockedIds))
        {
            ActiveTitleId = string.Empty;
        }

        if (!IsRewardUnlocked(ActiveFrameId, RewardKind.Frame, unlockedIds))
        {
            ActiveFrameId = string.Empty;
        }

        var seenRuns = new HashSet<string>(StringComparer.Ordinal);
        var normalizedRuns = new List<RecordedRunData>();
        if (RecordedRuns is not null)
        {
            foreach (RecordedRunData run in RecordedRuns)
            {
                if (run is null || !IsClosedStatus(run.Status))
                {
                    continue;
                }

                int runIndex = run.RunIndex < 0 ? 0 : run.RunIndex;
                string key = $"{run.RunSeed}:{runIndex}";
                if (!seenRuns.Add(key))
                {
                    continue;
                }

                normalizedRuns.Add(new RecordedRunData
                {
                    RunIndex = runIndex,
                    RunSeed = run.RunSeed,
                    Status = run.Status,
                });
            }
        }

        while (normalizedRuns.Count > MaxRecordedRuns)
        {
            normalizedRuns.RemoveAt(0);
        }

        RecordedRuns = normalizedRuns;
    }

    /// <summary>Проверяет, что статус рейса закрыт и известен.</summary>
    internal static bool IsClosedStatus(RunStatus status)
        => status != RunStatus.Active && Enum.IsDefined(status);

    private static bool IsRewardUnlocked(
        string rewardId,
        RewardKind kind,
        HashSet<string> unlockedIds)
    {
        if (string.IsNullOrEmpty(rewardId))
        {
            return false;
        }

        AchievementReward? reward = RewardCatalog.GetReward(rewardId);
        if (reward is null || reward.Kind != kind)
        {
            return false;
        }

        string? owner = RewardCatalog.GetOwnerAchievementId(rewardId);
        return owner is not null && unlockedIds.Contains(owner);
    }
}
