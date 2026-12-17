using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;

namespace DarkSpace.Core.Commands;

/// <summary>Допустимое значение аргумента с русскими и английскими алиасами.</summary>
public sealed class CommandChoice
{
    /// <summary>Каноническое значение, которое попадает в разобранный аргумент.</summary>
    public string Value { get; }

    /// <summary>Дополнительные написания без учёта регистра.</summary>
    public IReadOnlyList<string> Aliases { get; }

    /// <summary>Создаёт допустимое значение.</summary>
    /// <param name="value">Каноническое значение.</param>
    /// <param name="aliases">Дополнительные написания.</param>
    public CommandChoice(string value, params string[] aliases)
    {
        Value = CommandJson.NormalizeText(value, CommandJson.MaxKeyLength);
        Aliases = new ReadOnlyCollection<string>(aliases ?? Array.Empty<string>());
    }

    /// <summary>Создаёт допустимое значение.</summary>
    /// <param name="value">Каноническое значение.</param>
    /// <param name="aliases">Дополнительные написания.</param>
    public static CommandChoice Of(string value, params string[] aliases) => new(value, aliases);

    /// <summary>Проверяет совпадение канонического значения или алиаса.</summary>
    /// <param name="raw">Проверяемая строка.</param>
    public bool Matches(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        string value = raw.Trim();
        if (string.Equals(Value, value, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        for (int i = 0; i < Aliases.Count; i++)
        {
            if (string.Equals(Aliases[i], value, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>Описание аргумента команды: имя, тип, обязательность, диапазон и варианты.</summary>
public sealed class CommandArgumentDefinition
{
    /// <summary>Имя аргумента для справки и разбора.</summary>
    public string Name { get; }

    /// <summary>Тип аргумента.</summary>
    public CommandArgumentKind Kind { get; }

    /// <summary>Аргумент обязателен.</summary>
    public bool Required { get; }

    /// <summary>Описание для справки и подсказок.</summary>
    public string Description { get; }

    /// <summary>Допустимые значения для <see cref="CommandArgumentKind.Choice"/> и <see cref="CommandArgumentKind.Boolean"/>.</summary>
    public IReadOnlyList<CommandChoice> Choices { get; }

    /// <summary>Минимальное числовое значение.</summary>
    public double MinValue { get; }

    /// <summary>Максимальное числовое значение.</summary>
    public double MaxValue { get; }

    /// <summary>Значение по умолчанию для необязательного аргумента.</summary>
    public string DefaultValue { get; }

    /// <summary>Есть ли ограничение диапазона.</summary>
    public bool HasRange => double.IsFinite(MinValue) || double.IsFinite(MaxValue);

    /// <summary>Создаёт описание аргумента.</summary>
    /// <param name="name">Имя.</param>
    /// <param name="kind">Тип.</param>
    /// <param name="required">Обязательность.</param>
    /// <param name="description">Описание.</param>
    /// <param name="choices">Допустимые значения.</param>
    /// <param name="minValue">Минимум.</param>
    /// <param name="maxValue">Максимум.</param>
    /// <param name="defaultValue">Значение по умолчанию.</param>
    public CommandArgumentDefinition(
        string name,
        CommandArgumentKind kind,
        bool required,
        string description,
        IReadOnlyList<CommandChoice>? choices = null,
        double minValue = double.NegativeInfinity,
        double maxValue = double.PositiveInfinity,
        string defaultValue = "")
    {
        Name = CommandJson.NormalizeText(name, CommandJson.MaxKeyLength);
        Kind = kind;
        Required = required;
        Description = CommandJson.NormalizeText(description, CommandJson.MaxMessageLength);
        Choices = new ReadOnlyCollection<CommandChoice>(choices is null
            ? Array.Empty<CommandChoice>()
            : new List<CommandChoice>(choices));
        MinValue = minValue;
        MaxValue = maxValue;
        DefaultValue = CommandJson.NormalizeText(defaultValue, CommandJson.MaxMessageLength);
    }

    /// <summary>Создаёт текстовый аргумент.</summary>
    /// <param name="name">Имя.</param>
    /// <param name="required">Обязательность.</param>
    /// <param name="description">Описание.</param>
    /// <param name="defaultValue">Значение по умолчанию.</param>
    public static CommandArgumentDefinition Text(
        string name,
        bool required,
        string description,
        string defaultValue = "")
        => new(name, CommandArgumentKind.Text, required, description, null,
            double.NegativeInfinity, double.PositiveInfinity, defaultValue);

    /// <summary>Создаёт аргумент-идентификатор без пробелов.</summary>
    /// <param name="name">Имя.</param>
    /// <param name="required">Обязательность.</param>
    /// <param name="description">Описание.</param>
    /// <param name="defaultValue">Значение по умолчанию.</param>
    public static CommandArgumentDefinition Identifier(
        string name,
        bool required,
        string description,
        string defaultValue = "")
        => new(name, CommandArgumentKind.Identifier, required, description, null,
            double.NegativeInfinity, double.PositiveInfinity, defaultValue);

    /// <summary>Создаёт аргумент из списка допустимых значений.</summary>
    /// <param name="name">Имя.</param>
    /// <param name="required">Обязательность.</param>
    /// <param name="description">Описание.</param>
    /// <param name="choices">Допустимые значения.</param>
    public static CommandArgumentDefinition Choice(
        string name,
        bool required,
        string description,
        params CommandChoice[] choices)
        => new(name, CommandArgumentKind.Choice, required, description, choices);

    /// <summary>Создаёт целочисленный аргумент с диапазоном.</summary>
    /// <param name="name">Имя.</param>
    /// <param name="required">Обязательность.</param>
    /// <param name="description">Описание.</param>
    /// <param name="min">Минимум.</param>
    /// <param name="max">Максимум.</param>
    /// <param name="defaultValue">Значение по умолчанию.</param>
    public static CommandArgumentDefinition Integer(
        string name,
        bool required,
        string description,
        long min,
        long max,
        long? defaultValue = null)
        => new(
            name,
            CommandArgumentKind.Integer,
            required,
            description,
            null,
            min,
            max,
            defaultValue.HasValue ? defaultValue.Value.ToString(CultureInfo.InvariantCulture) : string.Empty);

    /// <summary>Создаёт вещественный аргумент с диапазоном.</summary>
    /// <param name="name">Имя.</param>
    /// <param name="required">Обязательность.</param>
    /// <param name="description">Описание.</param>
    /// <param name="min">Минимум.</param>
    /// <param name="max">Максимум.</param>
    /// <param name="defaultValue">Значение по умолчанию.</param>
    public static CommandArgumentDefinition Decimal(
        string name,
        bool required,
        string description,
        double min,
        double max,
        double? defaultValue = null)
        => new(
            name,
            CommandArgumentKind.Decimal,
            required,
            description,
            null,
            min,
            max,
            defaultValue.HasValue
                ? defaultValue.Value.ToString("0.###", CultureInfo.InvariantCulture)
                : string.Empty);

    /// <summary>Создаёт логический аргумент on/off с русскими алиасами.</summary>
    /// <param name="name">Имя.</param>
    /// <param name="required">Обязательность.</param>
    /// <param name="description">Описание.</param>
    /// <param name="defaultValue">Значение по умолчанию.</param>
    public static CommandArgumentDefinition Boolean(
        string name,
        bool required,
        string description,
        bool? defaultValue = null)
        => new(
            name,
            CommandArgumentKind.Boolean,
            required,
            description,
            new[]
            {
                CommandChoice.Of("on", "1", "вкл", "да", "true", "yes"),
                CommandChoice.Of("off", "0", "выкл", "нет", "false", "no"),
            },
            double.NegativeInfinity,
            double.PositiveInfinity,
            defaultValue.HasValue ? (defaultValue.Value ? "on" : "off") : string.Empty);

    /// <summary>Возвращает допустимое значение по строке или <see langword="null"/>.</summary>
    /// <param name="raw">Строка.</param>
    public CommandChoice? FindChoice(string? raw)
    {
        for (int i = 0; i < Choices.Count; i++)
        {
            if (Choices[i].Matches(raw))
            {
                return Choices[i];
            }
        }

        return null;
    }

    /// <summary>Форматирует аргумент для строки использования.</summary>
    public string FormatToken()
    {
        string token = Required ? $"<{Name}>" : $"[{Name}]";
        return token;
    }

    /// <summary>Форматирует список допустимых значений для справки.</summary>
    public string FormatChoices()
    {
        if (Choices.Count == 0)
        {
            return string.Empty;
        }

        var values = new List<string>(Choices.Count);
        for (int i = 0; i < Choices.Count; i++)
        {
            values.Add(Choices[i].Value);
        }

        return string.Join('|', values);
    }
}

/// <summary>Разобранное значение аргумента команды.</summary>
public sealed class CommandArgumentValue
{
    /// <summary>Имя аргумента.</summary>
    public string Name { get; }

    /// <summary>Тип аргумента.</summary>
    public CommandArgumentKind Kind { get; }

    /// <summary>Исходное значение (после снятия кавычек).</summary>
    public string Raw { get; }

    /// <summary>Нормализованное значение: канонический вариант, число или текст.</summary>
    public string Normalized { get; }

    /// <summary>Аргумент реально передан в строке.</summary>
    public bool IsPresent { get; }

    /// <summary>Значение корректно.</summary>
    public bool IsValid { get; }

    /// <summary>Целое значение (0, если тип другой).</summary>
    public long Integer { get; }

    /// <summary>Вещественное значение (0, если тип другой).</summary>
    public double Number { get; }

    /// <summary>Логическое значение (false, если тип другой).</summary>
    public bool Boolean { get; }

    /// <summary>Текст ошибки разбора или пустая строка.</summary>
    public string Error { get; }

    internal CommandArgumentValue(
        CommandArgumentDefinition definition,
        string raw,
        string normalized,
        bool isPresent,
        bool isValid,
        long integer,
        double number,
        bool boolean,
        string error)
    {
        Name = definition.Name;
        Kind = definition.Kind;
        Raw = raw;
        Normalized = normalized;
        IsPresent = isPresent;
        IsValid = isValid;
        Integer = integer;
        Number = number;
        Boolean = boolean;
        Error = error;
    }

    /// <summary>Возвращает значение для лога и аудита.</summary>
    public override string ToString() => Normalized;
}

/// <summary>Ошибка разбора команды с причиной и именем аргумента.</summary>
/// <param name="Reason">Причина.</param>
/// <param name="Argument">Имя аргумента или пустая строка.</param>
/// <param name="Message">Готовая фраза для игрока.</param>
public readonly record struct CommandParseError(
    CommandDenialReason Reason,
    string Argument,
    string Message);

/// <summary>Подсказка автодополнения команды.</summary>
/// <param name="Key">Ключ команды.</param>
/// <param name="Usage">Строка использования.</param>
/// <param name="Description">Описание.</param>
/// <param name="Score">Вес совпадения: 2 — ключ, 1 — алиас.</param>
/// <param name="MatchedName">Совпавшее имя или алиас.</param>
public readonly record struct CommandSuggestion(
    string Key,
    string Usage,
    string Description,
    int Score,
    string MatchedName);