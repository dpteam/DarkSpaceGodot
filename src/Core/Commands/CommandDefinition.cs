using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;
using DarkSpace.Core.Sandbox;

namespace DarkSpace.Core.Commands;

/// <summary>Специальное правило проверки аргументов, зависящее от нескольких значений.</summary>
public enum CommandRule
{
    /// <summary>Дополнительных правил нет.</summary>
    None = 0,

    /// <summary>Для цели <c>star</c> команды <c>/flyto</c> требуется имя звезды.</summary>
    FlyToStarName = 1,
}

/// <summary>
/// Определение читерской/отладочной команды: ключ, алиасы, аргументы, права, опасность и аудит.
/// </summary>
/// <remarks>
/// Определение — чистые данные. Оно ссылается на роли, права и функции
/// <see cref="DarkSpace.Core.Sandbox"/>, но не меняет их и не выполняет команду.
/// </remarks>
public sealed class CommandDefinition
{
    /// <summary>Основной ключ без слэша.</summary>
    public string Key { get; }

    /// <summary>Алиасы без слэша (русские и английские).</summary>
    public IReadOnlyList<string> Aliases { get; }

    /// <summary>Категория команды.</summary>
    public CommandCategory Category { get; }

    /// <summary>Описание для справки.</summary>
    public string Description { get; }

    /// <summary>Пример вызова.</summary>
    public string Example { get; }

    /// <summary>Минимальная роль игрока.</summary>
    public PlayerRole MinimumRole { get; }

    /// <summary>Требуемое право песочницы или <see cref="SandboxPermission.None"/>.</summary>
    public SandboxPermission RequiredPermission { get; }

    /// <summary>Требуемая функция песочницы или <see cref="SandboxFeature.None"/>.</summary>
    public SandboxFeature RequiredFeature { get; }

    /// <summary>Нужна ли включённая песочница.</summary>
    public bool RequiresSandbox { get; }

    /// <summary>Нужно ли подтверждение перед выполнением.</summary>
    public bool RequiresConfirmation { get; }

    /// <summary>Опасность команды.</summary>
    public CommandDanger Danger { get; }

    /// <summary>Флаги безопасности для сейвов, прогресса и отладки.</summary>
    public CommandSafety Safety { get; }

    /// <summary>Метка аудита.</summary>
    public CommandAuditKind AuditKind { get; }

    /// <summary>Операция песочницы для журнала аудита.</summary>
    public SandboxOperationKind SandboxOperation { get; }

    /// <summary>Специальное правило проверки аргументов.</summary>
    public CommandRule Rule { get; }

    /// <summary>Аргументы в порядке ввода.</summary>
    public IReadOnlyList<CommandArgumentDefinition> Arguments { get; }

    /// <summary>Все имена команды: ключ и алиасы.</summary>
    public IReadOnlyList<string> AllNames { get; }

    /// <summary>Строка использования, собранная из ключа и аргументов.</summary>
    public string Usage
    {
        get
        {
            var builder = new StringBuilder();
            builder.Append('/').Append(Key);
            for (int i = 0; i < Arguments.Count; i++)
            {
                builder.Append(' ').Append(Arguments[i].FormatToken());
            }

            return builder.ToString();
        }
    }

    /// <summary>Команда только читает данные и не требует песочницы.</summary>
    public bool IsQuery => !RequiresSandbox && Safety == CommandSafety.None;

    /// <summary>Создаёт определение команды.</summary>
    /// <param name="key">Основной ключ.</param>
    /// <param name="aliases">Алиасы.</param>
    /// <param name="category">Категория.</param>
    /// <param name="description">Описание.</param>
    /// <param name="example">Пример.</param>
    /// <param name="minimumRole">Минимальная роль.</param>
    /// <param name="requiresSandbox">Нужна ли песочница.</param>
    /// <param name="requiredFeature">Функция песочницы.</param>
    /// <param name="requiredPermission">Право песочницы.</param>
    /// <param name="requiresConfirmation">Нужно ли подтверждение.</param>
    /// <param name="danger">Опасность.</param>
    /// <param name="safety">Флаги безопасности.</param>
    /// <param name="auditKind">Метка аудита.</param>
    /// <param name="sandboxOperation">Операция песочницы.</param>
    /// <param name="rule">Специальное правило.</param>
    /// <param name="arguments">Аргументы.</param>
    public CommandDefinition(
        string key,
        IReadOnlyList<string> aliases,
        CommandCategory category,
        string description,
        string example,
        PlayerRole minimumRole,
        bool requiresSandbox,
        SandboxFeature requiredFeature,
        SandboxPermission requiredPermission,
        bool requiresConfirmation,
        CommandDanger danger,
        CommandSafety safety,
        CommandAuditKind auditKind,
        SandboxOperationKind sandboxOperation,
        CommandRule rule,
        IReadOnlyList<CommandArgumentDefinition> arguments)
    {
        Key = CommandJson.NormalizeText(key, CommandJson.MaxKeyLength);
        var uniqueAliases = new List<string>();
        var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Key };
        if (aliases is not null)
        {
            for (int i = 0; i < aliases.Count; i++)
            {
                string alias = CommandJson.NormalizeText(aliases[i], CommandJson.MaxKeyLength);
                if (alias.Length > 0 && seenNames.Add(alias))
                {
                    uniqueAliases.Add(alias);
                }
            }
        }

        Aliases = new ReadOnlyCollection<string>(uniqueAliases);
        Category = category;
        Description = CommandJson.NormalizeText(description, CommandJson.MaxMessageLength);
        Example = CommandJson.NormalizeText(example, CommandJson.MaxMessageLength);
        MinimumRole = minimumRole;
        RequiresSandbox = requiresSandbox;
        RequiredFeature = requiredFeature;
        RequiredPermission = requiredPermission;
        RequiresConfirmation = requiresConfirmation;
        Danger = danger;
        Safety = safety;
        AuditKind = auditKind;
        SandboxOperation = sandboxOperation;
        Rule = rule;
        Arguments = new ReadOnlyCollection<CommandArgumentDefinition>(arguments is null
            ? Array.Empty<CommandArgumentDefinition>()
            : new List<CommandArgumentDefinition>(arguments));

        var names = new List<string>(Aliases.Count + 1) { Key };
        names.AddRange(Aliases);
        AllNames = new ReadOnlyCollection<string>(names);
    }

    /// <summary>Проверяет совпадение ключа или алиаса без учёта регистра.</summary>
    /// <param name="name">Имя без слэша.</param>
    public bool Matches(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        string value = name.Trim();
        for (int i = 0; i < AllNames.Count; i++)
        {
            if (string.Equals(AllNames[i], value, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Форматирует короткую строку справки для списка команд.</summary>
    public string FormatHelpLine()
    {
        var builder = new StringBuilder();
        builder.Append(Usage);
        if (Aliases.Count > 0)
        {
            builder.Append(" (");
            for (int i = 0; i < Aliases.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(", ");
                }

                builder.Append('/').Append(Aliases[i]);
            }

            builder.Append(')');
        }

        builder.Append(" — ").Append(Description);
        return builder.ToString();
    }

    /// <summary>Возвращает роль и ограничения одной строкой.</summary>
    public string FormatPolicy()
    {
        string role = MinimumRole switch
        {
            PlayerRole.Developer => "разработчик",
            PlayerRole.Admin => "администратор",
            PlayerRole.Host => "хост",
            _ => "игрок",
        };

        var parts = new List<string> { $"роль: {role}" };
        parts.Add(RequiresSandbox ? "песочница: да" : "песочница: нет");
        if (RequiredFeature != SandboxFeature.None)
        {
            parts.Add($"функция: {RequiredFeature}");
        }

        if (RequiresConfirmation)
        {
            parts.Add("подтверждение: да");
        }

        parts.Add($"риск: {Danger}");
        return string.Join("; ", parts);
    }
}