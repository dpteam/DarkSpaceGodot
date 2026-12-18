using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;

namespace DarkSpace.Core.Animation;

/// <summary>
/// Разбор и запись определения анимации в JSON (schema 1, терпимый к «почти правильным» файлам).
/// </summary>
/// <remarks>
/// <para>
/// Чтение сознательно терпимое: имена полей сравниваются без учёта регистра и подчёркиваний
/// (<c>frameDuration</c> == <c>frame_duration</c>), перечисления читаются строками в любом регистре,
/// числа — числом или строкой, комментарии и висячие запятые разрешены, лишние поля игнорируются.
/// Последовательности можно задавать массивом с полем <c>name</c> или объектом-словарём
/// (<c>"idle": { ... }</c>), а определение из одной последовательности без обёртки — прямо в корне через
/// <c>frames</c>. Это позволяет переносить данные из C++-прототипа без ручной переделки.
/// </para>
/// <para>
/// Ошибки при этом остаются строгими и адресными: сообщение содержит имя анимации,
/// последовательности, номер кадра/перехода и причину (<see cref="InvalidDataException"/>).
/// Битый JSON, будущая схема и неизвестные цели перехода не «проглатываются»: молчаливая
/// подмена данных ломает детерминизм и сетевую репликацию.
/// </para>
/// <para>
/// Запись детерминирована: порядок последовательностей/кадров/переходов сохраняется, формат
/// одинаков на всех платформах, поэтому одинаковое определение даёт одинаковый текст.
/// </para>
/// </remarks>
public static class AnimationDefinitionJson
{
    /// <summary>Имя поля, под которым определение анимации встраивается в конфиг сущности.</summary>
    public const string DefinitionPropertyName = "animation";

    private const int MaxDocumentDepth = 32;

    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        MaxDepth = MaxDocumentDepth,
    };

    private static readonly JsonWriterOptions WriterOptions = new() { Indented = true };

    /// <summary>Сериализует определение в детерминированный JSON schema 1.</summary>
    /// <param name="definition">Определение анимации.</param>
    /// <returns>JSON camelCase с отступами.</returns>
    /// <exception cref="ArgumentNullException">Определение равно <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Определение некорректно.</exception>
    public static string ToJson(AnimationDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        definition.Validate();

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, WriterOptions))
        {
            WriteDefinition(writer, definition);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>Разбирает и проверяет определение анимации из JSON.</summary>
    /// <param name="json">JSON определения (schema 0 или 1).</param>
    /// <returns>Проверенное определение.</returns>
    /// <exception cref="ArgumentNullException">JSON равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">JSON пуст, повреждён или содержит некорректные данные.</exception>
    public static AnimationDefinition FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException("Пустой JSON анимации.");
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(json, DocumentOptions);
            return ReadDefinition(document.RootElement, "Анимация");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Повреждённый JSON анимации.", ex);
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidDataException("Неподдерживаемый формат JSON анимации.", ex);
        }
    }

    /// <summary>Пытается разобрать JSON анимации без исключения.</summary>
    /// <param name="json">JSON определения (может быть <see langword="null"/>).</param>
    /// <param name="definition">Проверенное определение или <see langword="null"/> при ошибке.</param>
    /// <returns><see langword="true"/>, если определение разобрано.</returns>
    public static bool TryFromJson(string? json, out AnimationDefinition? definition)
    {
        definition = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            definition = FromJson(json);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    /// <summary>Читает определение из уже разобранного JSON-элемента (встраивание в конфиг).</summary>
    /// <param name="element">JSON-объект определения.</param>
    /// <param name="path">Префикс сообщений об ошибках.</param>
    /// <returns>Проверенное определение.</returns>
    /// <exception cref="InvalidDataException">Элемент не является корректным определением.</exception>
    public static AnimationDefinition FromJsonElement(JsonElement element, string path = "Анимация")
    {
        return ReadDefinition(element, path);
    }

    private static AnimationDefinition ReadDefinition(JsonElement root, string path)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException($"{path}: ожидался JSON-объект определения.");
        }

        int schemaVersion = CurrentSchemaVersionOrRead(root, path);
        string name = ReadString(root, string.Empty, "name", "id");

        var sequences = new List<AnimationSequence>();
        if (TryGetMember(root, out JsonElement sequencesElement, "sequences", "sequenceList"))
        {
            switch (sequencesElement.ValueKind)
            {
                case JsonValueKind.Array:
                    int index = 0;
                    foreach (JsonElement item in sequencesElement.EnumerateArray())
                    {
                        sequences.Add(ReadSequence(item, null, $"{path}, последовательность {index}"));
                        index++;
                    }

                    break;
                case JsonValueKind.Object:
                    foreach (JsonProperty property in sequencesElement.EnumerateObject())
                    {
                        sequences.Add(ReadSequence(
                            property.Value,
                            property.Name,
                            $"{path}, последовательность «{property.Name}»"));
                    }

                    break;
                default:
                    throw new InvalidDataException($"{path}: поле sequences должно быть массивом или объектом.");
            }
        }
        else if (TryGetMember(root, out _, "frames"))
        {
            // Терпимость к прототипу: односекундное определение без обёртки sequences.
            sequences.Add(ReadSequence(root, ReadOptionalName(root) ?? "default", path));
        }
        else
        {
            throw new InvalidDataException($"{path}: не заданы последовательности (sequences).");
        }

        var definition = new AnimationDefinition
        {
            SchemaVersion = schemaVersion,
            Name = name,
            Sequences = sequences,
        };

        definition.Validate();
        return definition;
    }

    private static AnimationSequence ReadSequence(JsonElement element, string? nameHint, string path)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException($"{path}: ожидался JSON-объект последовательности.");
        }

        string name = ReadString(element, nameHint ?? string.Empty, "name", "sequence", "id");
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidDataException($"{path}: не задано имя последовательности.");
        }

        string sequencePath = $"{path} «{name}»";

        if (!TryGetMember(element, out JsonElement framesElement, "frames", "frameList"))
        {
            throw new InvalidDataException($"{sequencePath}: не заданы кадры (frames).");
        }

        if (framesElement.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException($"{sequencePath}: поле frames должно быть массивом.");
        }

        var frames = new List<AnimationFrame>();
        int frameIndex = 0;
        foreach (JsonElement frameElement in framesElement.EnumerateArray())
        {
            frames.Add(ReadFrame(frameElement, $"{sequencePath}, кадр {frameIndex}"));
            frameIndex++;
        }

        double frameDuration = ReadDouble(
            element,
            AnimationSequence.DefaultFrameDuration,
            "frameDuration",
            "frame_duration",
            "frameTime",
            "duration");

        var durations = new List<double>();
        if (TryGetMember(element, out JsonElement durationsElement, "durations", "frameDurations"))
        {
            if (durationsElement.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidDataException($"{sequencePath}: поле durations должно быть массивом чисел.");
            }

            int durationIndex = 0;
            foreach (JsonElement durationElement in durationsElement.EnumerateArray())
            {
                durations.Add(ReadNumber(durationElement, $"{sequencePath}, длительность {durationIndex}"));
                durationIndex++;
            }
        }

        var transitions = new List<AnimationTransition>();
        if (TryGetMember(element, out JsonElement transitionsElement, "transitions", "transitionList"))
        {
            if (transitionsElement.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidDataException($"{sequencePath}: поле transitions должно быть массивом.");
            }

            int transitionIndex = 0;
            foreach (JsonElement transitionElement in transitionsElement.EnumerateArray())
            {
                transitions.Add(ReadTransition(
                    transitionElement,
                    $"{sequencePath}, переход {transitionIndex}"));
                transitionIndex++;
            }
        }

        return new AnimationSequence
        {
            Name = name,
            Frames = frames,
            Durations = durations,
            Transitions = transitions,
            FrameDuration = frameDuration,
        };
    }

    private static AnimationFrame ReadFrame(JsonElement element, string path)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            // Строка-шорткат: «graphic:door_closed» / «sound:click».
            return ReadFrameShorthand(element.GetString() ?? string.Empty, path);
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException($"{path}: ожидался объект кадра или строка-шорткат.");
        }

        if (!TryGetMember(element, out JsonElement kindElement, "kind", "type"))
        {
            throw new InvalidDataException($"{path}: не задан вид кадра (kind).");
        }

        AnimationFrameKind kind = ReadEnum<AnimationFrameKind>(kindElement, path, "вида кадра");
        string target = ReadString(element, string.Empty, "target", "id");

        return new AnimationFrame
        {
            Kind = kind,
            Target = target,
            Value = ReadDouble(element, 0.0, "value", "volume", "level"),
            Loop = ReadBool(element, false, "loop", "looped"),
            StartFrame = ReadInt(element, 0, "startFrame", "start_frame", "frame"),
        };
    }

    private static AnimationFrame ReadFrameShorthand(string text, string path)
    {
        int separator = text.IndexOf(':', StringComparison.Ordinal);
        if (separator <= 0 || separator == text.Length - 1)
        {
            throw new InvalidDataException(
                $"{path}: строка-шорткат кадра должна быть в виде «kind:target», а не «{text}».");
        }

        string kindText = text[..separator].Trim();
        string target = text[(separator + 1)..].Trim();
        if (!TryParseEnumName(kindText, out AnimationFrameKind kind))
        {
            throw new InvalidDataException($"{path}: неизвестный вид кадра «{kindText}».");
        }

        return new AnimationFrame { Kind = kind, Target = target };
    }

    private static AnimationTransition ReadTransition(JsonElement element, string path)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            // Шорткат: переход по завершении в указанную последовательность.
            string target = element.GetString()?.Trim() ?? string.Empty;
            if (target.Length == 0)
            {
                throw new InvalidDataException($"{path}: пустая цель перехода.");
            }

            return AnimationTransition.Create(target, AnimationRule.Completed());
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException($"{path}: ожидался объект перехода.");
        }

        string targetName = ReadString(element, string.Empty, "target", "to", "sequence");
        if (string.IsNullOrWhiteSpace(targetName))
        {
            throw new InvalidDataException($"{path}: не задана цель перехода (target).");
        }

        var rules = new List<AnimationRule>();
        if (TryGetMember(element, out JsonElement rulesElement, "rules", "ruleList"))
        {
            if (rulesElement.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidDataException($"{path}: поле rules должно быть массивом.");
            }

            int ruleIndex = 0;
            foreach (JsonElement ruleElement in rulesElement.EnumerateArray())
            {
                rules.Add(ReadRule(ruleElement, $"{path}, правило {ruleIndex}"));
                ruleIndex++;
            }
        }

        return new AnimationTransition
        {
            Target = targetName,
            StartFrame = ReadInt(element, 0, "startFrame", "start_frame", "frame"),
            Rules = rules,
        };
    }

    private static AnimationRule ReadRule(JsonElement element, string path)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            if (TryParseEnumName(element.GetString() ?? string.Empty, out AnimationRuleKind shorthand)
                && shorthand == AnimationRuleKind.Completed)
            {
                return AnimationRule.Completed();
            }

            throw new InvalidDataException(
                $"{path}: строкой можно задать только правило completed; остальные задаются объектом.");
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException($"{path}: ожидался объект правила.");
        }

        if (!TryGetMember(element, out JsonElement kindElement, "kind", "type"))
        {
            throw new InvalidDataException($"{path}: не задан вид правила (kind).");
        }

        AnimationRuleKind ruleKind = ReadEnum<AnimationRuleKind>(kindElement, path, "вида правила");

        return new AnimationRule
        {
            Kind = ruleKind,
            Frame = ReadInt(element, 0, "frame", "requestedFrame", "requested_frame"),
            Child = ReadString(element, string.Empty, "child", "sequence", "name"),
            Value = ReadDouble(element, 1.0, "value", "threshold", "level"),
        };
    }

    private static void WriteDefinition(Utf8JsonWriter writer, AnimationDefinition definition)
    {
        writer.WriteStartObject();
        writer.WriteNumber("schemaVersion", definition.SchemaVersion);
        if (!string.IsNullOrWhiteSpace(definition.Name))
        {
            writer.WriteString("name", definition.Name);
        }

        writer.WriteStartArray("sequences");
        for (int i = 0; i < definition.Sequences.Count; i++)
        {
            WriteSequence(writer, definition.Sequences[i]);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteSequence(Utf8JsonWriter writer, AnimationSequence sequence)
    {
        writer.WriteStartObject();
        writer.WriteString("name", sequence.Name);
        writer.WriteNumber("frameDuration", sequence.FrameDuration);

        if (sequence.Durations.Count > 0)
        {
            writer.WriteStartArray("durations");
            for (int i = 0; i < sequence.Durations.Count; i++)
            {
                writer.WriteNumberValue(sequence.Durations[i]);
            }

            writer.WriteEndArray();
        }

        writer.WriteStartArray("frames");
        for (int i = 0; i < sequence.Frames.Count; i++)
        {
            WriteFrame(writer, sequence.Frames[i]);
        }

        writer.WriteEndArray();

        if (sequence.Transitions.Count > 0)
        {
            writer.WriteStartArray("transitions");
            for (int i = 0; i < sequence.Transitions.Count; i++)
            {
                WriteTransition(writer, sequence.Transitions[i]);
            }

            writer.WriteEndArray();
        }

        writer.WriteEndObject();
    }

    private static void WriteFrame(Utf8JsonWriter writer, AnimationFrame frame)
    {
        writer.WriteStartObject();
        writer.WriteString("kind", ToCamelCase(frame.Kind.ToString()));
        writer.WriteString("target", frame.Target);

        if (frame.Kind is AnimationFrameKind.PlaySound or AnimationFrameKind.Wire)
        {
            writer.WriteNumber("value", frame.Value);
        }

        if (frame.Loop)
        {
            writer.WriteBoolean("loop", true);
        }

        if (frame.StartFrame != 0)
        {
            writer.WriteNumber("startFrame", frame.StartFrame);
        }

        writer.WriteEndObject();
    }

    private static void WriteTransition(Utf8JsonWriter writer, AnimationTransition transition)
    {
        writer.WriteStartObject();
        writer.WriteString("target", transition.Target);

        if (transition.StartFrame != 0)
        {
            writer.WriteNumber("startFrame", transition.StartFrame);
        }

        writer.WriteStartArray("rules");
        for (int i = 0; i < transition.Rules.Count; i++)
        {
            WriteRule(writer, transition.Rules[i]);
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static void WriteRule(Utf8JsonWriter writer, AnimationRule rule)
    {
        writer.WriteStartObject();
        writer.WriteString("kind", ToCamelCase(rule.Kind.ToString()));

        switch (rule.Kind)
        {
            case AnimationRuleKind.Requested:
                writer.WriteNumber("frame", rule.Frame);
                break;
            case AnimationRuleKind.ChildState:
                writer.WriteString("child", rule.Child);
                writer.WriteNumber("value", rule.Value);
                break;
        }

        writer.WriteEndObject();
    }

    private static string ToCamelCase(string value)
        => value.Length == 0 ? value : char.ToLowerInvariant(value[0]) + value[1..];

    private static int CurrentSchemaVersionOrRead(JsonElement element, string path)
    {
        if (!TryGetMember(element, out JsonElement value, "schemaVersion", "schema_version", "version"))
        {
            return AnimationDefinition.CurrentSchemaVersion;
        }

        return ReadInt(value, path, "schemaVersion");
    }

    private static string ReadString(JsonElement element, string fallback, params string[] names)
    {
        if (!TryGetMember(element, out JsonElement value, names))
        {
            return fallback;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? fallback,
            JsonValueKind.Null => fallback,
            _ => throw new InvalidDataException(
                $"Поле {names[0]}: ожидалась строка, а не {value.ValueKind}."),
        };
    }

    private static string? ReadOptionalName(JsonElement element)
    {
        string name = ReadString(element, string.Empty, "name", "id");
        return string.IsNullOrWhiteSpace(name) ? null : name;
    }

    private static bool ReadBool(JsonElement element, bool fallback, params string[] names)
    {
        if (!TryGetMember(element, out JsonElement value, names))
        {
            return fallback;
        }

        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String => bool.TryParse(value.GetString(), out bool parsed)
                ? parsed
                : throw new InvalidDataException($"Поле {names[0]}: ожидалось true/false."),
            JsonValueKind.Null => fallback,
            _ => throw new InvalidDataException($"Поле {names[0]}: ожидалось true/false."),
        };
    }

    private static int ReadInt(JsonElement element, int fallback, params string[] names)
    {
        if (!TryGetMember(element, out JsonElement value, names))
        {
            return fallback;
        }

        return ReadInt(value, names[0], names[0], fallback);
    }

    private static int ReadInt(JsonElement value, string path, string fieldName, int fallback = 0)
    {
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number))
        {
            return number;
        }

        if (value.ValueKind == JsonValueKind.String
            && int.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
        {
            return parsed;
        }

        if (value.ValueKind == JsonValueKind.Null)
        {
            return fallback;
        }

        throw new InvalidDataException($"{path}: поле {fieldName} должно быть целым числом.");
    }

    private static double ReadDouble(JsonElement element, double fallback, params string[] names)
    {
        if (!TryGetMember(element, out JsonElement value, names))
        {
            return fallback;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double number) && double.IsFinite(number))
        {
            return number;
        }

        if (value.ValueKind == JsonValueKind.String
            && double.TryParse(
                value.GetString(),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double parsed)
            && double.IsFinite(parsed))
        {
            return parsed;
        }

        if (value.ValueKind == JsonValueKind.Null)
        {
            return fallback;
        }

        throw new InvalidDataException($"Поле {names[0]}: ожидалось конечное число.");
    }

    private static double ReadNumber(JsonElement value, string path)
    {
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double number) && double.IsFinite(number))
        {
            return number;
        }

        if (value.ValueKind == JsonValueKind.String
            && double.TryParse(
                value.GetString(),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double parsed)
            && double.IsFinite(parsed))
        {
            return parsed;
        }

        throw new InvalidDataException($"{path}: ожидалось конечное число.");
    }

    private static TEnum ReadEnum<TEnum>(JsonElement value, string path, string what)
        where TEnum : struct, Enum
    {
        if (value.ValueKind == JsonValueKind.Number
            && value.TryGetInt32(out int raw)
            && Enum.IsDefined(typeof(TEnum), raw))
        {
            return (TEnum)Enum.ToObject(typeof(TEnum), raw);
        }

        if (value.ValueKind == JsonValueKind.String
            && TryParseEnumName(value.GetString() ?? string.Empty, out TEnum parsed))
        {
            return parsed;
        }

        throw new InvalidDataException($"{path}: не удалось разобрать значение {what}.");
    }

    private static bool TryParseEnumName<TEnum>(string text, out TEnum value)
        where TEnum : struct, Enum
    {
        value = default;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string normalized = text.Replace("_", string.Empty, StringComparison.Ordinal)
            .Replace("-", string.Empty, StringComparison.Ordinal);

        foreach (string name in Enum.GetNames(typeof(TEnum)))
        {
            if (string.Equals(name, normalized, StringComparison.OrdinalIgnoreCase))
            {
                value = (TEnum)Enum.Parse(typeof(TEnum), name);
                return true;
            }
        }

        return TryParseAlias(normalized, out value);
    }

    /// <summary>
    /// Псевдонимы для терпимого чтения данных прототипа (например, <c>sound</c> вместо
    /// <c>playSound</c>). Таблица фиксированная, без рефлексии по строке, чтобы разбор был
    /// предсказуемым и одинаковым на всех платформах.
    /// </summary>
    private static bool TryParseAlias<TEnum>(string normalized, out TEnum value)
        where TEnum : struct, Enum
    {
        string? resolved = null;

        if (typeof(TEnum) == typeof(AnimationFrameKind))
        {
            resolved = normalized.ToLowerInvariant() switch
            {
                "sound" or "play" => nameof(AnimationFrameKind.PlaySound),
                "stop" or "silence" => nameof(AnimationFrameKind.StopSound),
                "sprite" or "texture" => nameof(AnimationFrameKind.Graphic),
                "wirelevel" or "signal" => nameof(AnimationFrameKind.Wire),
                "child" => nameof(AnimationFrameKind.ChildTransition),
                _ => null,
            };
        }
        else if (typeof(TEnum) == typeof(AnimationRuleKind))
        {
            resolved = normalized.ToLowerInvariant() switch
            {
                "request" => nameof(AnimationRuleKind.Requested),
                "complete" or "done" or "finished" => nameof(AnimationRuleKind.Completed),
                "child" => nameof(AnimationRuleKind.ChildState),
                _ => null,
            };
        }

        if (resolved is null)
        {
            value = default;
            return false;
        }

        value = (TEnum)Enum.Parse(typeof(TEnum), resolved);
        return true;
    }

    private static bool TryGetMember(JsonElement element, out JsonElement value, params string[] names)
    {
        value = default;
        if (element.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        foreach (JsonProperty property in element.EnumerateObject())
        {
            string normalized = NormalizeName(property.Name);
            for (int i = 0; i < names.Length; i++)
            {
                if (string.Equals(normalized, NormalizeName(names[i]), StringComparison.Ordinal))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        return false;
    }

    private static string NormalizeName(string name)
        => name.Replace("_", string.Empty, StringComparison.Ordinal).ToLowerInvariant();
}