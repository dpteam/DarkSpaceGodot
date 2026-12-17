using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;

namespace DarkSpace.Core.Commands;

/// <summary>Реестр команд: поиск, автодополнение и справка.</summary>
/// <remarks>
/// Реестр проверяет уникальность ключей и алиасов при создании. Он не выполняет команды,
/// а только предоставляет данные для парсера, чата, консоли и UI.
/// </remarks>
public sealed class CommandRegistry
{
    private readonly CommandDefinition[] _definitions;
    private readonly Dictionary<string, CommandDefinition> _byName;

    /// <summary>Реестр по умолчанию с полным каталогом Dark Space.</summary>
    public static CommandRegistry Default { get; } = new(CommandCatalog.CreateDefinitions());

    /// <summary>Все команды реестра в порядке объявления.</summary>
    public IReadOnlyList<CommandDefinition> All { get; }

    /// <summary>Создаёт реестр из определений.</summary>
    /// <param name="definitions">Определения команд.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="definitions"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если ключ или алиас повторяются.</exception>
    public CommandRegistry(IEnumerable<CommandDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        var list = new List<CommandDefinition>();
        _byName = new Dictionary<string, CommandDefinition>(StringComparer.OrdinalIgnoreCase);
        foreach (CommandDefinition definition in definitions)
        {
            if (definition is null)
            {
                continue;
            }

            for (int i = 0; i < definition.AllNames.Count; i++)
            {
                string name = definition.AllNames[i];
                if (string.IsNullOrWhiteSpace(name))
                {
                    throw new ArgumentException("Команда содержит пустой ключ или алиас.", nameof(definitions));
                }

                if (!_byName.TryAdd(name, definition))
                {
                    throw new ArgumentException(
                        $"Ключ или алиас «{name}» повторяется в каталоге команд.",
                        nameof(definitions));
                }
            }

            list.Add(definition);
        }

        _definitions = list.ToArray();
        All = new ReadOnlyCollection<CommandDefinition>(_definitions);
    }

    /// <summary>Находит команду по ключу или алиасу без учёта регистра.</summary>
    /// <param name="name">Имя без слэша.</param>
    public CommandDefinition? Find(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        string value = name.Trim();
        if (value.StartsWith('/'))
        {
            value = value[1..];
        }

        return _byName.TryGetValue(value, out CommandDefinition? definition) ? definition : null;
    }

    /// <summary>Проверяет, известна ли команда реестру.</summary>
    /// <param name="name">Имя без слэша.</param>
    public bool Contains(string? name) => Find(name) is not null;

    /// <summary>Возвращает подсказки автодополнения по префиксу.</summary>
    /// <param name="prefix">Префикс имени (может начинаться со слэша).</param>
    /// <param name="max">Максимум подсказок.</param>
    public IReadOnlyList<CommandSuggestion> Complete(
        string? prefix,
        int max = CommandLimits.MaxSuggestions)
    {
        int limit = CommandJson.Clamp(max, 1, 64);
        string value = (prefix ?? string.Empty).Trim();
        if (value.StartsWith('/'))
        {
            value = value[1..];
        }

        var suggestions = new List<CommandSuggestion>();
        for (int i = 0; i < _definitions.Length; i++)
        {
            CommandDefinition definition = _definitions[i];
            int score = 0;
            string matched = string.Empty;
            if (value.Length == 0 || definition.Key.StartsWith(value, StringComparison.OrdinalIgnoreCase))
            {
                score = 2;
                matched = definition.Key;
            }
            else
            {
                for (int a = 0; a < definition.Aliases.Count; a++)
                {
                    if (definition.Aliases[a].StartsWith(value, StringComparison.OrdinalIgnoreCase))
                    {
                        score = 1;
                        matched = definition.Aliases[a];
                        break;
                    }
                }
            }

            if (score > 0)
            {
                suggestions.Add(new CommandSuggestion(
                    definition.Key,
                    definition.Usage,
                    definition.Description,
                    score,
                    matched));
            }
        }

        suggestions.Sort(static (left, right) =>
        {
            int byScore = right.Score.CompareTo(left.Score);
            return byScore != 0
                ? byScore
                : string.Compare(left.Key, right.Key, StringComparison.Ordinal);
        });

        if (suggestions.Count > limit)
        {
            suggestions.RemoveRange(limit, suggestions.Count - limit);
        }

        return new ReadOnlyCollection<CommandSuggestion>(suggestions);
    }

    /// <summary>Возвращает подсказки для значения аргумента.</summary>
    /// <param name="definition">Команда.</param>
    /// <param name="argumentIndex">Индекс аргумента.</param>
    /// <param name="prefix">Префикс значения.</param>
    /// <param name="max">Максимум подсказок.</param>
    public IReadOnlyList<string> CompleteArguments(
        CommandDefinition definition,
        int argumentIndex,
        string? prefix,
        int max = CommandLimits.MaxSuggestions)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (argumentIndex < 0 || argumentIndex >= definition.Arguments.Count)
        {
            return Array.Empty<string>();
        }

        CommandArgumentDefinition argument = definition.Arguments[argumentIndex];
        if (argument.Choices.Count == 0)
        {
            return Array.Empty<string>();
        }

        int limit = CommandJson.Clamp(max, 1, 64);
        string value = (prefix ?? string.Empty).Trim();
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < argument.Choices.Count; i++)
        {
            CommandChoice choice = argument.Choices[i];
            bool matches = value.Length == 0
                || choice.Value.StartsWith(value, StringComparison.OrdinalIgnoreCase);
            if (!matches && value.Length > 0)
            {
                for (int a = 0; a < choice.Aliases.Count; a++)
                {
                    if (choice.Aliases[a].StartsWith(value, StringComparison.OrdinalIgnoreCase))
                    {
                        matches = true;
                        break;
                    }
                }
            }

            if (matches && seen.Add(choice.Value))
            {
                result.Add(choice.Value);
                if (result.Count >= limit)
                {
                    break;
                }
            }
        }

        return new ReadOnlyCollection<string>(result);
    }

    /// <summary>Форматирует справку по каталогу, при необходимости — по одной категории.</summary>
    /// <param name="category">Категория или <see langword="null"/> для всех.</param>
    public string FormatHelp(CommandCategory? category = null)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Команды Dark Space (Phase 0: только каталог и проверка, без выполнения).");

        CommandCategory[] order =
        {
            CommandCategory.Spawn,
            CommandCategory.Travel,
            CommandCategory.Debug,
            CommandCategory.World,
            CommandCategory.Economy,
            CommandCategory.Meta,
        };

        for (int c = 0; c < order.Length; c++)
        {
            CommandCategory current = order[c];
            if (category.HasValue && category.Value != current)
            {
                continue;
            }

            bool headerWritten = false;
            for (int i = 0; i < _definitions.Length; i++)
            {
                CommandDefinition definition = _definitions[i];
                if (definition.Category != current)
                {
                    continue;
                }

                if (!headerWritten)
                {
                    if (builder.Length > 0)
                    {
                        builder.AppendLine();
                    }

                    builder.Append("[").Append(current).AppendLine("]");
                    headerWritten = true;
                }

                builder.Append("  ").AppendLine(definition.FormatHelpLine());
            }
        }

        return builder.ToString().TrimEnd();
    }
}