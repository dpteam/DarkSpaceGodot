using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Commands;

/// <summary>
/// Сохраняемое состояние каталога читов: отключённые и закреплённые команды, недавние вызовы
/// и счётчики проверок. JSON schema 1, детерминированная нормализация.
/// </summary>
/// <remarks>
/// Состояние не содержит секретов и не зависит от системных часов: игровое время и мировой
/// сид передаются явно. При загрузке неизвестные ключи отбрасываются, дубликаты удаляются,
/// отрицательные счётчики клампятся.
/// </remarks>
public sealed class CommandCatalogState
{
    /// <summary>Текущая версия схемы состояния каталога.</summary>
    public const int CurrentSchemaVersion = CommandJson.CurrentSchemaVersion;

    /// <summary>Версия схемы состояния.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Мировой сид, к которому относится состояние.</summary>
    public ulong WorldSeed { get; set; }

    /// <summary>Отключённые команды.</summary>
    public List<string> DisabledKeys { get; set; } = new();

    /// <summary>Закреплённые команды для быстрого доступа.</summary>
    public List<string> PinnedKeys { get; set; } = new();

    /// <summary>Недавно проверенные команды, самые свежие — первыми.</summary>
    public List<string> RecentKeys { get; set; } = new();

    /// <summary>Ключ последней проверенной команды или пустая строка.</summary>
    public string LastCommandKey { get; set; } = string.Empty;

    /// <summary>Всего проверок.</summary>
    public long TotalEvaluations { get; set; }

    /// <summary>Разрешённых проверок.</summary>
    public long AllowedCount { get; set; }

    /// <summary>Отклонённых проверок.</summary>
    public long DeniedCount { get; set; }

    /// <summary>Проверок, ожидающих подтверждения.</summary>
    public long ConfirmationCount { get; set; }

    /// <summary>Команда включена (не отключена в состоянии).</summary>
    /// <param name="key">Ключ или алиас команды.</param>
    public bool IsEnabled(string? key)
    {
        CommandDefinition? definition = CommandCatalog.Find(key);
        return definition is not null && IsEnabled(definition);
    }

    /// <summary>Команда включена (не отключена в состоянии).</summary>
    /// <param name="definition">Определение команды.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definition"/> равен <see langword="null"/>.</exception>
    public bool IsEnabled(CommandDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        DisabledKeys ??= new List<string>();
        for (int i = 0; i < DisabledKeys.Count; i++)
        {
            if (string.Equals(DisabledKeys[i], definition.Key, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Включает или отключает команду по ключу или алиасу.</summary>
    /// <param name="key">Ключ или алиас.</param>
    /// <param name="enabled">Включить команду.</param>
    /// <returns><see langword="true"/>, если команда найдена.</returns>
    public bool SetEnabled(string? key, bool enabled)
    {
        CommandDefinition? definition = CommandCatalog.Find(key);
        if (definition is null)
        {
            return false;
        }

        DisabledKeys ??= new List<string>();
        RemoveKey(DisabledKeys, definition.Key);
        if (!enabled)
        {
            DisabledKeys.Add(definition.Key);
        }

        Normalize();
        return true;
    }

    /// <summary>Отключает команду.</summary>
    /// <param name="key">Ключ или алиас.</param>
    public bool Disable(string? key) => SetEnabled(key, false);

    /// <summary>Включает команду.</summary>
    /// <param name="key">Ключ или алиас.</param>
    public bool Enable(string? key) => SetEnabled(key, true);

    /// <summary>Закрепляет команду.</summary>
    /// <param name="key">Ключ или алиас.</param>
    public bool Pin(string? key)
    {
        CommandDefinition? definition = CommandCatalog.Find(key);
        if (definition is null)
        {
            return false;
        }

        PinnedKeys ??= new List<string>();
        RemoveKey(PinnedKeys, definition.Key);
        PinnedKeys.Add(definition.Key);
        Normalize();
        return true;
    }

    /// <summary>Снимает закрепление команды.</summary>
    /// <param name="key">Ключ или алиас.</param>
    public bool Unpin(string? key)
    {
        CommandDefinition? definition = CommandCatalog.Find(key);
        if (definition is null)
        {
            return false;
        }

        PinnedKeys ??= new List<string>();
        RemoveKey(PinnedKeys, definition.Key);
        Normalize();
        return true;
    }

    /// <summary>Проверяет, закреплена ли команда.</summary>
    /// <param name="key">Ключ или алиас.</param>
    public bool IsPinned(string? key)
    {
        CommandDefinition? definition = CommandCatalog.Find(key);
        if (definition is null)
        {
            return false;
        }

        PinnedKeys ??= new List<string>();
        for (int i = 0; i < PinnedKeys.Count; i++)
        {
            if (string.Equals(PinnedKeys[i], definition.Key, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Учитывает проверку команды в счётчиках и недавних вызовах.</summary>
    /// <param name="invocation">Проверенная команда.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="invocation"/> равен <see langword="null"/>.</exception>
    public void Record(CommandInvocation invocation)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        TotalEvaluations = Increment(TotalEvaluations);
        switch (invocation.Decision.Status)
        {
            case CommandDecisionStatus.Allow:
                AllowedCount = Increment(AllowedCount);
                break;
            case CommandDecisionStatus.Deny:
                DeniedCount = Increment(DeniedCount);
                break;
            default:
                ConfirmationCount = Increment(ConfirmationCount);
                break;
        }

        CommandDefinition? definition = invocation.Definition;
        if (definition is not null)
        {
            LastCommandKey = definition.Key;
            RecentKeys ??= new List<string>();
            RemoveKey(RecentKeys, definition.Key);
            RecentKeys.Insert(0, definition.Key);
        }

        Normalize();
    }

    /// <summary>Создаёт глубокую копию состояния.</summary>
    public CommandCatalogState Clone() => new()
    {
        SchemaVersion = SchemaVersion,
        WorldSeed = WorldSeed,
        DisabledKeys = DisabledKeys is null ? new List<string>() : new List<string>(DisabledKeys),
        PinnedKeys = PinnedKeys is null ? new List<string>() : new List<string>(PinnedKeys),
        RecentKeys = RecentKeys is null ? new List<string>() : new List<string>(RecentKeys),
        LastCommandKey = LastCommandKey,
        TotalEvaluations = TotalEvaluations,
        AllowedCount = AllowedCount,
        DeniedCount = DeniedCount,
        ConfirmationCount = ConfirmationCount,
    };

    /// <summary>Нормализует состояние: чинит коллекции, отбрасывает неизвестные ключи, клампит счётчики.</summary>
    /// <param name="registry">Реестр для проверки ключей; <see langword="null"/> — каталог по умолчанию.</param>
    public void Normalize(CommandRegistry? registry = null)
    {
        SchemaVersion = CurrentSchemaVersion;
        registry ??= CommandRegistry.Default;
        DisabledKeys = NormalizeKeys(DisabledKeys, CommandLimits.MaxDisabledCommands, registry, sort: true);
        PinnedKeys = NormalizeKeys(PinnedKeys, CommandLimits.MaxPinnedCommands, registry, sort: true);
        RecentKeys = NormalizeKeys(RecentKeys, CommandLimits.MaxRecentCommands, registry, sort: false);
        TotalEvaluations = Math.Max(0L, TotalEvaluations);
        AllowedCount = Math.Max(0L, AllowedCount);
        DeniedCount = Math.Max(0L, DeniedCount);
        ConfirmationCount = Math.Max(0L, ConfirmationCount);
        long counted = AllowedCount + DeniedCount + ConfirmationCount;
        if (counted > TotalEvaluations)
        {
            TotalEvaluations = counted;
        }

        LastCommandKey = CommandJson.NormalizeText(LastCommandKey, CommandJson.MaxKeyLength);
        if (LastCommandKey.Length > 0)
        {
            CommandDefinition? definition = registry.Find(LastCommandKey);
            LastCommandKey = definition?.Key ?? string.Empty;
        }
    }

    /// <summary>Возвращает список проблем состояния; пустой список означает корректность.</summary>
    public IReadOnlyList<string> Validate()
    {
        var issues = new List<string>();
        if (SchemaVersion != CurrentSchemaVersion)
        {
            issues.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"Несовместимая версия схемы состояния каталога: {SchemaVersion}."));
        }

        CheckKeys(DisabledKeys, CommandLimits.MaxDisabledCommands, "отключённых", issues);
        CheckKeys(PinnedKeys, CommandLimits.MaxPinnedCommands, "закреплённых", issues);
        CheckKeys(RecentKeys, CommandLimits.MaxRecentCommands, "недавних", issues);

        if (TotalEvaluations < 0L || AllowedCount < 0L || DeniedCount < 0L || ConfirmationCount < 0L)
        {
            issues.Add("Счётчики проверок не могут быть отрицательными.");
        }

        if (AllowedCount + DeniedCount + ConfirmationCount > TotalEvaluations)
        {
            issues.Add("Сумма счётчиков больше общего числа проверок.");
        }

        if (LastCommandKey.Length > 0 && !CommandCatalog.Contains(LastCommandKey))
        {
            issues.Add("Последняя команда отсутствует в каталоге.");
        }

        return issues;
    }

    /// <summary>Сериализует состояние в детерминированный JSON camelCase.</summary>
    /// <param name="state">Состояние каталога.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static string ToJson(CommandCatalogState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        CommandCatalogState snapshot = state.Clone();
        snapshot.Normalize();
        return JsonSerializer.Serialize(snapshot, CommandJson.Options);
    }

    /// <summary>Разбирает и нормализует JSON состояния каталога.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="json"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если JSON пуст, повреждён или версия схемы несовместима.</exception>
    public static CommandCatalogState FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустое состояние каталога команд.");
        }

        try
        {
            CommandCatalogState? state = JsonSerializer.Deserialize<CommandCatalogState>(
                json,
                CommandJson.Options);
            if (state is null)
            {
                throw new InvalidDataException("Состояние каталога команд не содержит данных.");
            }

            if (state.SchemaVersion != CurrentSchemaVersion)
            {
                throw new InvalidDataException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Несовместимая версия схемы состояния каталога команд: {state.SchemaVersion}."));
            }

            state.Normalize();
            return state;
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Состояние каталога команд повреждено.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException(
                "Состояние каталога команд имеет неподдерживаемый формат.",
                ex);
        }
    }

    /// <summary>Пытается разобрать JSON состояния каталога без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Нормализованное состояние или <see langword="null"/>.</param>
    public static bool TryFromJson(string? json, out CommandCatalogState? state)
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

    private static List<string> NormalizeKeys(
        List<string>? source,
        int max,
        CommandRegistry registry,
        bool sort)
    {
        var result = new List<string>();
        if (source is null)
        {
            return result;
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < source.Count; i++)
        {
            string raw = CommandJson.NormalizeText(source[i], CommandJson.MaxKeyLength);
            if (!CommandJson.IsValidKey(raw))
            {
                continue;
            }

            CommandDefinition? definition = registry.Find(raw);
            if (definition is null || !seen.Add(definition.Key))
            {
                continue;
            }

            result.Add(definition.Key);
            if (result.Count >= max)
            {
                break;
            }
        }

        if (sort)
        {
            result.Sort(StringComparer.Ordinal);
        }

        return result;
    }

    private static void RemoveKey(List<string> keys, string key)
    {
        for (int i = keys.Count - 1; i >= 0; i--)
        {
            if (string.Equals(keys[i], key, StringComparison.OrdinalIgnoreCase))
            {
                keys.RemoveAt(i);
            }
        }
    }

    private static long Increment(long value)
        => value >= long.MaxValue ? long.MaxValue : value + 1L;

    private static void CheckKeys(
        List<string>? keys,
        int max,
        string title,
        List<string> issues)
    {
        if (keys is null)
        {
            return;
        }

        if (keys.Count > max)
        {
            issues.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"Слишком много {title} команд: {keys.Count} (максимум {max})."));
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < keys.Count; i++)
        {
            string key = CommandJson.NormalizeText(keys[i], CommandJson.MaxKeyLength);
            if (!CommandJson.IsValidKey(key) || !CommandCatalog.Contains(key))
            {
                issues.Add(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Неизвестный ключ в списке {title} команд: «{key}»."));
                continue;
            }

            if (!seen.Add(key))
            {
                issues.Add(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Дубликат в списке {title} команд: «{key}»."));
            }
        }
    }
}