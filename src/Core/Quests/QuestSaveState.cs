using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Quests;

/// <summary>
/// Сохраняемое состояние журнала заданий (JSON schema 1).
/// </summary>
/// <remarks>
/// <para>
/// JSON сериализуется в camelCase с инвариантной культурой; перечисления — строками
/// (<see cref="JsonStringEnumConverter"/>). Схема версионируется отдельно от <c>SaveGame</c>
/// и <c>SimulationSnapshot</c>, поэтому ядро контрактов и golden-снимки не затрагиваются.
/// </para>
/// <para>
/// <see cref="Normalize"/> чинит null-коллекции, дубликаты, неизвестные перечисления, отрицательные
/// таймеры, счётчики и превышения лимитов. <see cref="FromJson"/> отвергает пустой/повреждённый JSON
/// и чужую версию схемы через <see cref="InvalidDataException"/>, <see cref="TryFromJson"/> — не бросает.
/// </para>
/// </remarks>
public sealed class QuestSaveState
{
    /// <summary>Текущая версия схемы сохранения заданий.</summary>
    public const int CurrentSchemaVersion = 1;

    /// <summary>Максимальное число записей журнала в сейве.</summary>
    public const int MaxEntries = QuestLimits.MaxEntries;

    /// <summary>Максимальное число цепочек в сейве.</summary>
    public const int MaxChains = QuestLimits.MaxChains;

    /// <summary>Максимальная длина строки в сейве.</summary>
    public const int MaxStringLength = QuestLimits.MaxTextLength * 2;

    private static readonly JsonSerializerOptions JsonOptions = CreateOptions();

    /// <summary>Создаёт настройки сериализации схемы 1 (camelCase, строковые перечисления, комментарии/запятые).</summary>
    public static JsonSerializerOptions CreateOptions() => new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    /// <summary>Версия схемы.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Версия контента каталога заданий.</summary>
    public int ContentVersion { get; set; } = QuestSeeds.ContentVersion;

    /// <summary>Мировой сид.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Текущее игровое время, с.</summary>
    public double SimTime { get; set; }

    /// <summary>Журнал изолирован песочницей.</summary>
    public bool SandboxIsolated { get; set; }

    /// <summary>Всего завершено заданий.</summary>
    public int TotalCompleted { get; set; }

    /// <summary>Всего провалено/просрочено заданий.</summary>
    public int TotalFailed { get; set; }

    /// <summary>Записи журнала.</summary>
    public List<QuestEntry> Entries { get; set; } = new();

    /// <summary>Состояния цепочек.</summary>
    public List<QuestChainState> Chains { get; set; } = new();

    /// <summary>Сериализует состояние в JSON схемы 1.</summary>
    public string ToJson()
    {
        QuestSaveState normalized = Clamped();
        return JsonSerializer.Serialize(normalized, JsonOptions);
    }

    /// <summary>Статическая сериализация состояния в JSON.</summary>
    /// <param name="state">Состояние.</param>
    public static string ToJson(QuestSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.ToJson();
    }

    /// <summary>Разбирает и нормализует JSON схемы 1.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson()"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">JSON пуст, повреждён или версия схемы несовместима.</exception>
    public static QuestSaveState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустой JSON журнала заданий.");
        }

        try
        {
            QuestSaveState? state = JsonSerializer.Deserialize<QuestSaveState>(json, JsonOptions);
            if (state is null)
            {
                throw new InvalidDataException("JSON журнала заданий не содержит объекта.");
            }

            if (state.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы журнала заданий: {state.SchemaVersion}."));
            }

            state.Normalize();
            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("JSON журнала заданий повреждён.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("JSON журнала заданий имеет неподдерживаемый формат.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Результат или <see langword="null"/>.</param>
    public static bool TryFromJson(string? json, out QuestSaveState? state)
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
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>Возвращает нормализованную копию состояния.</summary>
    public QuestSaveState Clamped()
    {
        var copy = new QuestSaveState
        {
            SchemaVersion = SchemaVersion,
            ContentVersion = ContentVersion,
            WorldSeed = WorldSeed,
            SimTime = SimTime,
            SandboxIsolated = SandboxIsolated,
            TotalCompleted = TotalCompleted,
            TotalFailed = TotalFailed,
        };
        if (Entries is not null)
        {
            for (int i = 0; i < Entries.Count; i++)
            {
                if (Entries[i] is not null)
                {
                    copy.Entries.Add(Entries[i].Clone());
                }
            }
        }

        if (Chains is not null)
        {
            for (int i = 0; i < Chains.Count; i++)
            {
                if (Chains[i] is not null)
                {
                    copy.Chains.Add(Chains[i].Clone());
                }
            }
        }

        copy.Normalize();
        return copy;
    }

    /// <summary>Нормализует состояние: версии, числа, записи, цепочки, лимиты, дубликаты.</summary>
    public void Normalize()
    {
        SchemaVersion = CurrentSchemaVersion;
        if (ContentVersion <= 0)
        {
            ContentVersion = QuestSeeds.ContentVersion;
        }

        ContentVersion = QuestMath.Clamp(ContentVersion, 1, 1000);
        SimTime = QuestMath.TimeOrZero(SimTime);
        TotalCompleted = QuestMath.Clamp(TotalCompleted, 0, 10_000_000);
        TotalFailed = QuestMath.Clamp(TotalFailed, 0, 10_000_000);

        var entries = new List<QuestEntry>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (Entries is not null)
        {
            for (int i = 0; i < Entries.Count && entries.Count < MaxEntries; i++)
            {
                QuestEntry? entry = Entries[i];
                if (entry is null)
                {
                    continue;
                }

                if (entry.Definition is null)
                {
                    continue;
                }

                entry.Normalize();
                if (entry.InstanceId.Length == 0)
                {
                    continue;
                }

                if (seen.Add(entry.InstanceId))
                {
                    entries.Add(entry);
                }
            }
        }

        Entries = entries;
        int tracked = 0;
        for (int i = 0; i < Entries.Count; i++)
        {
            QuestEntry entry = Entries[i];
            if (!entry.Tracked)
            {
                continue;
            }

            if (entry.IsActive && tracked < QuestLimits.MaxTracked)
            {
                tracked++;
            }
            else
            {
                entry.Tracked = false;
            }
        }

        int active = 0;
        for (int i = 0; i < Entries.Count; i++)
        {
            QuestEntry entry = Entries[i];
            if (!entry.IsActive)
            {
                continue;
            }

            active++;
            if (active > QuestLimits.MaxActive)
            {
                entry.Status = QuestStatus.Deferred;
                entry.Tracked = false;
            }
        }

        var chains = new List<QuestChainState>();
        var seenChains = new HashSet<string>(StringComparer.Ordinal);
        if (Chains is not null)
        {
            for (int i = 0; i < Chains.Count && chains.Count < MaxChains; i++)
            {
                QuestChainState? chain = Chains[i];
                if (chain is null)
                {
                    continue;
                }

                chain.Normalize();
                if (chain.ChainId.Length > 0 && seenChains.Add(chain.ChainId))
                {
                    chains.Add(chain);
                }
            }
        }

        Chains = chains;
    }
}
