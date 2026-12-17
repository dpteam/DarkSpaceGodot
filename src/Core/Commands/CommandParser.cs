using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Commands;

/// <summary>Результат разбора строки читерской/отладочной команды.</summary>
public sealed class CommandParseResult
{
    /// <summary>Исходная строка после обрезки внешних пробелов.</summary>
    public string Raw { get; }

    /// <summary>Строка начинается со слэша.</summary>
    public bool IsCommand { get; }

    /// <summary>Ключ найденной команды или введённое имя.</summary>
    public string Key { get; }

    /// <summary>Определение команды, если она найдена.</summary>
    public CommandDefinition? Definition { get; }

    /// <summary>Разобранные аргументы в порядке определения.</summary>
    public IReadOnlyList<CommandArgumentValue> Arguments { get; }

    /// <summary>Ошибки разбора.</summary>
    public IReadOnlyList<CommandParseError> Errors { get; }

    /// <summary>Подсказки для неизвестной команды.</summary>
    public IReadOnlyList<CommandSuggestion> Suggestions { get; }

    /// <summary>Разбор корректен: команда известна и аргументы валидны.</summary>
    public bool IsValid => IsCommand && Definition is not null && Errors.Count == 0;

    /// <summary>Строка использования или пустая строка.</summary>
    public string Usage => Definition?.Usage ?? string.Empty;

    /// <summary>Первая ошибка или пустая строка.</summary>
    public string Error => Errors.Count == 0 ? string.Empty : Errors[0].Message;

    internal CommandParseResult(
        string raw,
        bool isCommand,
        string key,
        CommandDefinition? definition,
        IReadOnlyList<CommandArgumentValue> arguments,
        IReadOnlyList<CommandParseError> errors,
        IReadOnlyList<CommandSuggestion> suggestions)
    {
        Raw = raw;
        IsCommand = isCommand;
        Key = key;
        Definition = definition;
        Arguments = arguments;
        Errors = errors;
        Suggestions = suggestions;
    }

    /// <summary>Возвращает аргумент по имени или <see langword="null"/>.</summary>
    /// <param name="name">Имя аргумента.</param>
    public CommandArgumentValue? GetArgument(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        for (int i = 0; i < Arguments.Count; i++)
        {
            if (string.Equals(Arguments[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return Arguments[i];
            }
        }

        return null;
    }

    /// <summary>Пытается получить целое значение аргумента.</summary>
    /// <param name="name">Имя аргумента.</param>
    /// <param name="value">Значение.</param>
    public bool TryGetInteger(string name, out long value)
    {
        CommandArgumentValue? argument = GetArgument(name);
        value = argument?.Integer ?? 0L;
        return argument is not null && argument.IsValid
            && argument.Kind is CommandArgumentKind.Integer;
    }

    /// <summary>Пытается получить вещественное значение аргумента.</summary>
    /// <param name="name">Имя аргумента.</param>
    /// <param name="value">Значение.</param>
    public bool TryGetDecimal(string name, out double value)
    {
        CommandArgumentValue? argument = GetArgument(name);
        value = argument?.Number ?? 0.0;
        return argument is not null && argument.IsValid
            && argument.Kind is CommandArgumentKind.Decimal;
    }

    /// <summary>Пытается получить логическое значение аргумента.</summary>
    /// <param name="name">Имя аргумента.</param>
    /// <param name="value">Значение.</param>
    public bool TryGetBoolean(string name, out bool value)
    {
        CommandArgumentValue? argument = GetArgument(name);
        value = argument?.Boolean ?? false;
        return argument is not null && argument.IsValid
            && argument.Kind is CommandArgumentKind.Boolean;
    }

    /// <summary>Собирает переданные аргументы в строку для аудита.</summary>
    public string ArgumentsText()
    {
        var builder = new StringBuilder();
        for (int i = 0; i < Arguments.Count; i++)
        {
            CommandArgumentValue argument = Arguments[i];
            if (!argument.IsPresent || argument.Raw.Length == 0)
            {
                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append(' ');
            }

            builder.Append(argument.Raw);
        }

        return builder.ToString();
    }
}

/// <summary>Дополнительные правила, зависящие от нескольких аргументов команды.</summary>
public static class CommandRules
{
    /// <summary>Проверяет специальное правило команды.</summary>
    /// <param name="definition">Определение команды.</param>
    /// <param name="arguments">Разобранные аргументы.</param>
    /// <returns>Ошибка или <see langword="null"/>, если правило выполнено.</returns>
    public static CommandParseError? Validate(
        CommandDefinition definition,
        IReadOnlyList<CommandArgumentValue> arguments)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(arguments);

        if (definition.Rule == CommandRule.FlyToStarName)
        {
            CommandArgumentValue? target = Find(arguments, "target");
            CommandArgumentValue? name = Find(arguments, "name");
            bool isStar = target is not null
                && string.Equals(target.Normalized, "star", StringComparison.OrdinalIgnoreCase);
            if (isStar && (name is null || string.IsNullOrWhiteSpace(name.Raw)))
            {
                return new CommandParseError(
                    CommandDenialReason.MissingArgument,
                    "name",
                    "Для цели star укажите имя звезды: /flyto star <имя>.");
            }
        }

        return null;
    }

    private static CommandArgumentValue? Find(
        IReadOnlyList<CommandArgumentValue> arguments,
        string name)
    {
        for (int i = 0; i < arguments.Count; i++)
        {
            if (string.Equals(arguments[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return arguments[i];
            }
        }

        return null;
    }
}

/// <summary>Детерминированный разбор читерских и отладочных команд.</summary>
/// <remarks>
/// Парсер не выполняет команды, не использует культуру текущего потока, часы и генераторы
/// случайных чисел. Ошибки возвращаются данными, исключения не бросаются.
/// </remarks>
public static class CommandParser
{
    /// <summary>Разбирает строку командой каталога по умолчанию.</summary>
    /// <param name="raw">Введённая строка.</param>
    public static CommandParseResult Parse(string? raw) => Parse(raw, CommandRegistry.Default);

    /// <summary>Разбирает строку указанным реестром.</summary>
    /// <param name="raw">Введённая строка.</param>
    /// <param name="registry">Реестр команд; <see langword="null"/> — каталог по умолчанию.</param>
    public static CommandParseResult Parse(string? raw, CommandRegistry? registry)
    {
        registry ??= CommandRegistry.Default;
        string text = (raw ?? string.Empty).Trim();
        if (text.Length == 0 || text[0] != '/')
        {
            return new CommandParseResult(
                text,
                false,
                string.Empty,
                null,
                Array.Empty<CommandArgumentValue>(),
                Array.Empty<CommandParseError>(),
                Array.Empty<CommandSuggestion>());
        }

        int space = IndexOfWhitespace(text);
        string verb = (space < 0 ? text[1..] : text[1..space]).Trim();
        string rest = space < 0 ? string.Empty : text[(space + 1)..];
        IReadOnlyList<string> tokens = Tokenize(rest, out bool unclosedQuote);
        CommandDefinition? definition = registry.Find(verb);
        if (definition is null)
        {
            var unknownError = new CommandParseError(
                CommandDenialReason.UnknownCommand,
                string.Empty,
                verb.Length == 0
                    ? "Пустая команда. Наберите /cheatHelp."
                    : $"Неизвестная команда «/{verb}». Наберите /cheatHelp.");
            IReadOnlyList<CommandSuggestion> suggestions = registry.Complete(verb);
            return new CommandParseResult(
                text,
                true,
                verb,
                null,
                Array.Empty<CommandArgumentValue>(),
                new ReadOnlyCollection<CommandParseError>(new List<CommandParseError> { unknownError }),
                suggestions);
        }

        var errors = new List<CommandParseError>();
        if (unclosedQuote)
        {
            errors.Add(new CommandParseError(
                CommandDenialReason.InvalidArgument,
                string.Empty,
                "Незакрытая кавычка в аргументах команды."));
        }

        CommandArgumentValue[] arguments = Bind(definition, tokens, errors);
        if (errors.Count == 0)
        {
            CommandParseError? special = CommandRules.Validate(definition, arguments);
            if (special.HasValue)
            {
                errors.Add(special.Value);
            }
        }

        return new CommandParseResult(
            text,
            true,
            definition.Key,
            definition,
            new ReadOnlyCollection<CommandArgumentValue>(arguments),
            new ReadOnlyCollection<CommandParseError>(errors),
            Array.Empty<CommandSuggestion>());
    }

    /// <summary>Разбивает строку на аргументы с поддержкой кавычек и экранирования.</summary>
    /// <param name="text">Строка аргументов.</param>
    public static IReadOnlyList<string> Tokenize(string? text) => Tokenize(text, out _);

    /// <summary>Разбивает строку на аргументы с поддержкой кавычек и экранирования.</summary>
    /// <param name="text">Строка аргументов.</param>
    /// <param name="unclosedQuote">В строке осталась незакрытая кавычка.</param>
    public static IReadOnlyList<string> Tokenize(string? text, out bool unclosedQuote)
    {
        unclosedQuote = false;
        var result = new List<string>();
        if (string.IsNullOrEmpty(text))
        {
            return new ReadOnlyCollection<string>(result);
        }

        var current = new StringBuilder();
        bool quoted = false;
        bool started = false;
        bool escaped = false;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (escaped)
            {
                current.Append(c);
                escaped = false;
                started = true;
                continue;
            }

            if (c == '\\')
            {
                escaped = true;
                started = true;
                continue;
            }

            if (c == '"')
            {
                quoted = !quoted;
                started = true;
                continue;
            }

            if (char.IsWhiteSpace(c) && !quoted)
            {
                if (started)
                {
                    result.Add(current.ToString());
                    current.Clear();
                    started = false;
                }

                continue;
            }

            current.Append(c);
            started = true;
        }

        if (escaped)
        {
            current.Append('\\');
            started = true;
        }

        if (quoted)
        {
            unclosedQuote = true;
        }

        if (started)
        {
            result.Add(current.ToString());
        }

        return new ReadOnlyCollection<string>(result);
    }

    private static CommandArgumentValue[] Bind(
        CommandDefinition definition,
        IReadOnlyList<string> tokens,
        List<CommandParseError> errors)
    {
        var values = new CommandArgumentValue[definition.Arguments.Count];
        for (int i = 0; i < definition.Arguments.Count; i++)
        {
            CommandArgumentDefinition argument = definition.Arguments[i];
            string? token = i < tokens.Count ? tokens[i] : null;
            if (token is null)
            {
                if (argument.Required)
                {
                    string message = $"Не хватает аргумента «{argument.Name}».";
                    errors.Add(new CommandParseError(
                        CommandDenialReason.MissingArgument,
                        argument.Name,
                        message));
                    values[i] = Invalid(argument, string.Empty, false, message);
                }
                else if (argument.DefaultValue.Length == 0)
                {
                    values[i] = Absent(argument);
                }
                else
                {
                    values[i] = ParseToken(argument, argument.DefaultValue, false, errors);
                }

                continue;
            }

            values[i] = ParseToken(argument, token, true, errors);
        }

        for (int i = definition.Arguments.Count; i < tokens.Count; i++)
        {
            errors.Add(new CommandParseError(
                CommandDenialReason.UnexpectedArgument,
                string.Empty,
                $"Лишнее значение «{tokens[i]}»."));
        }

        return values;
    }

    private static CommandArgumentValue ParseToken(
        CommandArgumentDefinition argument,
        string token,
        bool present,
        List<CommandParseError> errors)
    {
        string raw = token.Trim();
        switch (argument.Kind)
        {
            case CommandArgumentKind.Text:
                if (raw.Length == 0)
                {
                    return InvalidWithError(
                        argument, raw, present, CommandDenialReason.InvalidArgument,
                        $"Аргумент «{argument.Name}» не может быть пустым.", errors);
                }

                return Valid(argument, raw, raw, present);

            case CommandArgumentKind.Identifier:
                if (!CommandJson.IsValidKey(raw))
                {
                    return InvalidWithError(
                        argument, raw, present, CommandDenialReason.InvalidArgument,
                        $"Аргумент «{argument.Name}» должен быть идентификатором без пробелов.", errors);
                }

                return Valid(argument, raw, raw, present);

            case CommandArgumentKind.Choice:
            case CommandArgumentKind.Boolean:
                CommandChoice? choice = argument.FindChoice(raw);
                if (choice is null)
                {
                    string allowed = argument.FormatChoices();
                    return InvalidWithError(
                        argument, raw, present, CommandDenialReason.InvalidArgument,
                        $"Неверное значение «{raw}» для «{argument.Name}». Допустимо: {allowed}.",
                        errors);
                }

                bool flag = string.Equals(choice.Value, "on", StringComparison.OrdinalIgnoreCase);
                return new CommandArgumentValue(
                    argument,
                    raw,
                    choice.Value,
                    present,
                    true,
                    0L,
                    0.0,
                    flag,
                    string.Empty);

            case CommandArgumentKind.Integer:
                if (!long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long integer))
                {
                    return InvalidWithError(
                        argument, raw, present, CommandDenialReason.InvalidArgument,
                        $"Аргумент «{argument.Name}» должен быть целым числом.", errors);
                }

                if (integer < argument.MinValue || integer > argument.MaxValue)
                {
                    return InvalidWithError(
                        argument, raw, present, CommandDenialReason.ArgumentOutOfRange,
                        $"Аргумент «{argument.Name}» вне диапазона {FormatRange(argument)}.", errors);
                }

                return new CommandArgumentValue(
                    argument,
                    raw,
                    integer.ToString(CultureInfo.InvariantCulture),
                    present,
                    true,
                    integer,
                    integer,
                    false,
                    string.Empty);

            case CommandArgumentKind.Decimal:
                if (!double.TryParse(
                        raw,
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out double number)
                    || !double.IsFinite(number))
                {
                    return InvalidWithError(
                        argument, raw, present, CommandDenialReason.InvalidArgument,
                        $"Аргумент «{argument.Name}» должен быть числом.", errors);
                }

                if (number < argument.MinValue || number > argument.MaxValue)
                {
                    return InvalidWithError(
                        argument, raw, present, CommandDenialReason.ArgumentOutOfRange,
                        $"Аргумент «{argument.Name}» вне диапазона {FormatRange(argument)}.", errors);
                }

                return new CommandArgumentValue(
                    argument,
                    raw,
                    number.ToString("0.###", CultureInfo.InvariantCulture),
                    present,
                    true,
                    0L,
                    number,
                    false,
                    string.Empty);

            default:
                return InvalidWithError(
                    argument, raw, present, CommandDenialReason.InvalidArgument,
                    $"Неизвестный тип аргумента «{argument.Name}».", errors);
        }
    }

    private static CommandArgumentValue InvalidWithError(
        CommandArgumentDefinition argument,
        string raw,
        bool present,
        CommandDenialReason reason,
        string message,
        List<CommandParseError> errors)
    {
        errors.Add(new CommandParseError(reason, argument.Name, message));
        return Invalid(argument, raw, present, message);
    }

    private static CommandArgumentValue Invalid(
        CommandArgumentDefinition argument,
        string raw,
        bool present,
        string message)
        => new(argument, raw, raw, present, false, 0L, 0.0, false, message);

    private static CommandArgumentValue Absent(CommandArgumentDefinition argument)
        => new(argument, string.Empty, string.Empty, false, true, 0L, 0.0, false, string.Empty);

    private static CommandArgumentValue Valid(
        CommandArgumentDefinition argument,
        string raw,
        string normalized,
        bool present)
        => new(argument, raw, normalized, present, true, 0L, 0.0, false, string.Empty);

    private static string FormatRange(CommandArgumentDefinition argument)
    {
        string min = double.IsFinite(argument.MinValue)
            ? argument.MinValue.ToString("0.###", CultureInfo.InvariantCulture)
            : "-∞";
        string max = double.IsFinite(argument.MaxValue)
            ? argument.MaxValue.ToString("0.###", CultureInfo.InvariantCulture)
            : "+∞";
        return $"{min}…{max}";
    }

    private static int IndexOfWhitespace(string text)
    {
        for (int i = 1; i < text.Length; i++)
        {
            if (char.IsWhiteSpace(text[i]))
            {
                return i;
            }
        }

        return -1;
    }
}