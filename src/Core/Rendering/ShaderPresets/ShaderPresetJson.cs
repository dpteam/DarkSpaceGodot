using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

namespace DarkSpace.Core.Rendering.ShaderPresets;

/// <summary>
/// JSON-обмен каталога пресетов: экспорт схемы 1 (camelCase) и терпимый импорт.
/// </summary>
/// <remarks>
/// <para>
/// Экспорт детерминирован: нет времени, GUID'ов и словарей — только данные в стабильном порядке,
/// поэтому одинаковый каталог всегда даёт одинаковый текст (удобно для diff'ов и golden-тестов).
/// </para>
/// <para>
/// Импорт накладывает поля документа на встроенный пресет с тем же <c>id</c>. Так частичный или
/// старый файл (массив верхнего уровня, PascalCase, строки вместо чисел) не теряет дефолты:
/// неизвестные поля игнорируются, неизвестные пресеты пропускаются с предупреждением, диапазоны
/// зажимаются, нечисловой ввод заменяется значением по умолчанию.
/// </para>
/// </remarks>
internal static class ShaderPresetJson
{
    private const string SchemaField = "schema";
    private const string PresetsField = "presets";
    private const string IdField = "id";
    private const string KeyField = "key";
    private const string PresetField = "preset";
    private const string NameField = "name";
    private const string DescriptionField = "description";
    private const string BackendField = "backend";
    private const string ShaderFileField = "shaderFile";
    private const string AlphaModeField = "alphaMode";
    private const string CullField = "cull";
    private const string DepthWriteField = "depthWrite";
    private const string DoubleSidedField = "doubleSided";
    private const string FullBrightField = "fullBright";
    private const string OverbrightField = "overbright";
    private const string TexturesField = "textures";
    private const string ColorsField = "colors";
    private const string FloatsField = "floats";
    private const string RequiredField = "required";
    private const string MinField = "min";
    private const string MaxField = "max";
    private const string DefaultField = "default";
    private const string RedField = "r";
    private const string GreenField = "g";
    private const string BlueField = "b";
    private const string AlphaField = "a";

    private const string BackendStandard = "standard";
    private const string BackendShader = "shader";
    private const string BackendNone = "none";

    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Indented = true,
        // Кириллица в названиях остаётся читаемой: файл — наш, в HTML не встраивается.
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    /// <summary>Текущая версия схемы JSON-каталога.</summary>
    internal const int CurrentSchema = 1;

    /// <summary>Экспортирует пресеты в JSON схемы 1.</summary>
    /// <param name="presets">Пресеты в нужном порядке.</param>
    /// <returns>Текст JSON.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="presets"/> равно <see langword="null"/>.</exception>
    internal static string Export(IEnumerable<ShaderPresetDefinition> presets)
    {
        ArgumentNullException.ThrowIfNull(presets);

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, WriterOptions))
        {
            writer.WriteStartObject();
            writer.WriteNumber(SchemaField, CurrentSchema);
            writer.WriteStartArray(PresetsField);
            foreach (ShaderPresetDefinition preset in presets)
            {
                ArgumentNullException.ThrowIfNull(preset);
                WritePreset(writer, preset);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>Импортирует каталог терпимо к повреждениям и старым форматам.</summary>
    /// <param name="json">Текст JSON.</param>
    /// <returns>Результат импорта; при грубой ошибке — пустой набор с предупреждением.</returns>
    internal static ShaderPresetImportResult Import(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Failed("Пустой JSON каталога пресетов.");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, DocumentOptions);
        }
        catch (JsonException exception)
        {
            return Failed($"JSON каталога пресетов повреждён: {exception.Message}");
        }

        using (document)
        {
            return ReadDocument(document.RootElement);
        }
    }

    /// <summary>Пытается импортировать каталог.</summary>
    /// <param name="json">Текст JSON.</param>
    /// <param name="result">Результат импорта.</param>
    /// <returns><see langword="true"/>, если получен хотя бы один пресет.</returns>
    internal static bool TryImport(string? json, out ShaderPresetImportResult result)
    {
        result = Import(json);
        return result.Succeeded;
    }

    private static ShaderPresetImportResult ReadDocument(JsonElement root)
    {
        var warnings = new List<string>();
        int schema = CurrentSchema;
        JsonElement presetsElement = default;
        bool hasPresets = false;

        if (root.ValueKind == JsonValueKind.Array)
        {
            // Старый формат: голый массив пресетов без обёртки и схемы.
            presetsElement = root;
            hasPresets = true;
            warnings.Add("Каталог без схемы: массив верхнего уровня прочитан как схема 1.");
        }
        else if (root.ValueKind == JsonValueKind.Object)
        {
            if (TryReadFloat(root, SchemaField, out float schemaValue))
            {
                schema = (int)schemaValue;
                if (schema < CurrentSchema)
                {
                    warnings.Add($"Старая схема каталога ({schema}) прочитана как схема {CurrentSchema}.");
                    schema = CurrentSchema;
                }
                else if (schema > CurrentSchema)
                {
                    warnings.Add(
                        $"Схема каталога ({schema}) новее поддерживаемой ({CurrentSchema}); неизвестные поля игнорируются.");
                }
            }
            else if (TryGetProperty(root, SchemaField, out _))
            {
                warnings.Add($"Поле «{SchemaField}» не число — считаем схему {CurrentSchema}.");
            }

            if (TryGetProperty(root, PresetsField, out JsonElement value))
            {
                if (value.ValueKind == JsonValueKind.Array)
                {
                    presetsElement = value;
                    hasPresets = true;
                }
                else
                {
                    warnings.Add($"Поле «{PresetsField}» не массив — каталог пуст.");
                }
            }
            else if (TryGetProperty(root, IdField, out _) || TryGetProperty(root, KeyField, out _))
            {
                // Одиночный пресет без обёртки: тоже допустимый (частичный) документ.
                presetsElement = root;
                hasPresets = true;
            }
        }

        if (!hasPresets)
        {
            warnings.Add("Корень JSON не каталог пресетов (нет массива presets) — каталог пуст.");
            return new ShaderPresetImportResult(schema, Array.Empty<ShaderPresetDefinition>(), warnings, false);
        }

        var presets = new List<ShaderPresetDefinition>();
        var seen = new HashSet<ShaderPresetId>();
        foreach (JsonElement element in presetsElement.EnumerateArray())
        {
            ShaderPresetDefinition? preset = ReadPreset(element, warnings, seen);
            if (preset is not null)
            {
                presets.Add(preset);
            }
        }

        if (presets.Count == 0)
        {
            warnings.Add("В документе не найдено ни одного известного пресета.");
            return new ShaderPresetImportResult(schema, presets, warnings, false);
        }

        if (presets.Count < ShaderPresetCatalog.All.Count)
        {
            warnings.Add($"Прочитано {presets.Count} из {ShaderPresetCatalog.All.Count} пресетов каталога.");
        }

        // Догоняем структурную валидацию: даже терпимый импорт не должен давать кривой пресет.
        foreach (ShaderPresetIssue issue in ShaderPresetCatalog.Validate(presets).Issues)
        {
            warnings.Add(issue.ToString());
        }

        return new ShaderPresetImportResult(schema, presets, warnings, true);
    }

    private static ShaderPresetDefinition? ReadPreset(
        JsonElement element,
        List<string> warnings,
        HashSet<ShaderPresetId> seen)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            warnings.Add("Элемент массива пресетов не объект — пропущен.");
            return null;
        }

        string? rawId = ReadString(element, IdField)
            ?? ReadString(element, KeyField)
            ?? ReadString(element, PresetField);
        if (string.IsNullOrWhiteSpace(rawId))
        {
            warnings.Add("Пресет без поля id — пропущен.");
            return null;
        }

        ShaderPresetDefinition? builtin = ShaderPresetCatalog.Find(rawId);
        if (builtin is null)
        {
            warnings.Add($"Неизвестный пресет «{rawId}» — пропущен.");
            return null;
        }

        if (!seen.Add(builtin.Id))
        {
            warnings.Add($"Дубликат пресета «{rawId}» — повторный экземпляр пропущен.");
            return null;
        }

        string key = builtin.Key;
        string displayName = ReadText(element, NameField, builtin.DisplayName, warnings, key);
        string description = ReadText(element, DescriptionField, builtin.Description, warnings, key);
        ShaderPresetBackend backend = ReadBackend(element, builtin.Backend, warnings, key);
        ShaderAlphaMode alphaMode = ReadAlphaMode(element, builtin.AlphaMode, warnings, key);
        ShaderCullMode cull = ReadCull(element, builtin.Cull, warnings, key);
        bool depthWrite = ReadBool(element, DepthWriteField, builtin.DepthWrite, warnings, key);
        bool doubleSided = ReadBool(element, DoubleSidedField, builtin.DoubleSided, warnings, key);
        bool fullBright = ReadBool(element, FullBrightField, builtin.FullBright, warnings, key);
        float overbright = ReadOverbright(element, builtin.Overbright, warnings, key);
        string? shaderFile = ReadShaderFile(element, builtin, backend, warnings, key);
        IReadOnlyList<ShaderTextureSlot> textures = ReadTextureSlots(element, builtin, warnings, key);
        IReadOnlyList<ShaderColorSlot> colors = ReadColorSlots(element, builtin, warnings, key);
        IReadOnlyList<ShaderFloatSlot> floats = ReadFloatSlots(element, builtin, warnings, key);

        return builtin with
        {
            DisplayName = displayName,
            Description = description,
            Backend = backend,
            ShaderFile = shaderFile,
            AlphaMode = alphaMode,
            Cull = cull,
            DepthWrite = depthWrite,
            DoubleSided = doubleSided,
            FullBright = fullBright,
            Overbright = overbright,
            TextureSlots = textures,
            ColorSlots = colors,
            FloatSlots = floats,
        };
    }

    private static string? ReadShaderFile(
        JsonElement element,
        ShaderPresetDefinition builtin,
        ShaderPresetBackend backend,
        List<string> warnings,
        string key)
    {
        if (!TryGetProperty(element, ShaderFileField, out JsonElement value))
        {
            return backend == ShaderPresetBackend.Shader ? builtin.ShaderFile : null;
        }

        if (value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            warnings.Add($"{key}: имя файла шейдера не строка — оставлено встроенное.");
            return backend == ShaderPresetBackend.Shader ? builtin.ShaderFile : null;
        }

        string? file = value.GetString()?.Trim();
        if (string.IsNullOrEmpty(file))
        {
            return null;
        }

        // Терпимость к пути и расширению: «add.gdshader» → «add».
        int slash = file.LastIndexOfAny(new[] { '/', '\\' });
        if (slash >= 0)
        {
            file = file[(slash + 1)..];
        }

        if (file.EndsWith(".gdshader", StringComparison.OrdinalIgnoreCase))
        {
            file = file[..^".gdshader".Length];
        }

        return file;
    }

    private static string ReadText(
        JsonElement element,
        string field,
        string fallback,
        List<string> warnings,
        string key)
    {
        if (!TryGetProperty(element, field, out JsonElement value))
        {
            return fallback;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            warnings.Add($"{key}: поле «{field}» не строка — оставлено встроенное значение.");
            return fallback;
        }

        string? text = value.GetString()?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            warnings.Add($"{key}: поле «{field}» пустое — оставлено встроенное значение.");
            return fallback;
        }

        return text;
    }

    private static ShaderPresetBackend ReadBackend(
        JsonElement element,
        ShaderPresetBackend fallback,
        List<string> warnings,
        string key)
    {
        if (!TryGetProperty(element, BackendField, out JsonElement value))
        {
            return fallback;
        }

        if (value.ValueKind == JsonValueKind.String && TryParseBackend(value.GetString(), out ShaderPresetBackend backend))
        {
            return backend;
        }

        warnings.Add($"{key}: неизвестный backend — оставлено {fallback}.");
        return fallback;
    }

    private static ShaderAlphaMode ReadAlphaMode(
        JsonElement element,
        ShaderAlphaMode fallback,
        List<string> warnings,
        string key)
    {
        if (!TryGetProperty(element, AlphaModeField, out JsonElement value))
        {
            return fallback;
        }

        if (value.ValueKind == JsonValueKind.String && TryParseAlphaMode(value.GetString(), out ShaderAlphaMode mode))
        {
            return mode;
        }

        warnings.Add($"{key}: неизвестный режим прозрачности — оставлен {fallback}.");
        return fallback;
    }

    private static ShaderCullMode ReadCull(
        JsonElement element,
        ShaderCullMode fallback,
        List<string> warnings,
        string key)
    {
        if (!TryGetProperty(element, CullField, out JsonElement value))
        {
            return fallback;
        }

        if (value.ValueKind == JsonValueKind.String && TryParseCull(value.GetString(), out ShaderCullMode cull))
        {
            return cull;
        }

        warnings.Add($"{key}: неизвестное отсечение граней — оставлено {fallback}.");
        return fallback;
    }

    private static bool ReadBool(
        JsonElement element,
        string field,
        bool fallback,
        List<string> warnings,
        string key)
    {
        if (!TryGetProperty(element, field, out JsonElement value))
        {
            return fallback;
        }

        switch (value.ValueKind)
        {
            case JsonValueKind.True:
                return true;
            case JsonValueKind.False:
                return false;
            case JsonValueKind.Number when value.TryGetDouble(out double number):
                return number != 0d;
            case JsonValueKind.String:
                string text = value.GetString()?.Trim() ?? string.Empty;
                if (bool.TryParse(text, out bool parsed))
                {
                    return parsed;
                }

                if (text == "1")
                {
                    return true;
                }

                if (text == "0")
                {
                    return false;
                }

                break;
        }

        warnings.Add($"{key}: поле «{field}» не bool — оставлено {fallback}.");
        return fallback;
    }

    private static float ReadOverbright(
        JsonElement element,
        float fallback,
        List<string> warnings,
        string key)
    {
        if (!TryReadFloat(element, OverbrightField, out float value))
        {
            if (TryGetProperty(element, OverbrightField, out _))
            {
                warnings.Add($"{key}: overbright не число — оставлено {fallback}.");
            }

            return fallback;
        }

        float clamped = float.IsFinite(value)
            ? Math.Clamp(value, ShaderPresetLimits.OverbrightMin, ShaderPresetLimits.OverbrightMax)
            : fallback;
        if (!clamped.Equals(value))
        {
            warnings.Add(
                $"{key}: overbright {value} зажат в "
                + $"{ShaderPresetLimits.OverbrightMin}…{ShaderPresetLimits.OverbrightMax}.");
        }

        return clamped;
    }

    private static IReadOnlyList<ShaderTextureSlot> ReadTextureSlots(
        JsonElement element,
        ShaderPresetDefinition builtin,
        List<string> warnings,
        string key)
    {
        if (!TryGetProperty(element, TexturesField, out JsonElement array))
        {
            return builtin.TextureSlots;
        }

        if (array.ValueKind != JsonValueKind.Array)
        {
            warnings.Add($"{key}: «{TexturesField}» не массив — оставлены встроенные слоты.");
            return builtin.TextureSlots;
        }

        var slots = new List<ShaderTextureSlot>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonElement item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                warnings.Add($"{key}: текстурный слот не объект — пропущен.");
                continue;
            }

            string? name = ReadString(item, NameField);
            if (string.IsNullOrWhiteSpace(name))
            {
                warnings.Add($"{key}: текстурный слот без имени — пропущен.");
                continue;
            }

            name = name.Trim();
            if (!ShaderPresetUniforms.TextureNames.Contains(name))
            {
                warnings.Add($"{key}: неизвестный текстурный uniform «{name}» — пропущен.");
                continue;
            }

            if (!seen.Add(name))
            {
                warnings.Add($"{key}: дубликат текстуры «{name}» — пропущен.");
                continue;
            }

            bool required = ReadBool(item, RequiredField, true, warnings, key);
            string description = ReadString(item, DescriptionField)
                ?? builtin.FindTextureSlot(name)?.Description
                ?? "Слот импортирован из JSON.";
            slots.Add(new ShaderTextureSlot(name, required, description));
        }

        return slots;
    }

    private static IReadOnlyList<ShaderColorSlot> ReadColorSlots(
        JsonElement element,
        ShaderPresetDefinition builtin,
        List<string> warnings,
        string key)
    {
        if (!TryGetProperty(element, ColorsField, out JsonElement array))
        {
            return builtin.ColorSlots;
        }

        if (array.ValueKind != JsonValueKind.Array)
        {
            warnings.Add($"{key}: «{ColorsField}» не массив — оставлены встроенные слоты.");
            return builtin.ColorSlots;
        }

        var slots = new List<ShaderColorSlot>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonElement item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                warnings.Add($"{key}: цветовой слот не объект — пропущен.");
                continue;
            }

            string? name = ReadString(item, NameField);
            if (string.IsNullOrWhiteSpace(name))
            {
                warnings.Add($"{key}: цветовой слот без имени — пропущен.");
                continue;
            }

            name = name.Trim();
            if (!ShaderPresetUniforms.ColorNames.Contains(name))
            {
                warnings.Add($"{key}: неизвестный цветовой uniform «{name}» — пропущен.");
                continue;
            }

            if (!seen.Add(name))
            {
                warnings.Add($"{key}: дубликат цвета «{name}» — пропущен.");
                continue;
            }

            ShaderColorSlot? reference = builtin.FindColorSlot(name);
            float r = ReadComponent(item, RedField, reference?.R ?? 1f, warnings, key);
            float g = ReadComponent(item, GreenField, reference?.G ?? 1f, warnings, key);
            float b = ReadComponent(item, BlueField, reference?.B ?? 1f, warnings, key);
            float a = ReadComponent(item, AlphaField, reference?.A ?? 1f, warnings, key);
            string description = ReadString(item, DescriptionField)
                ?? reference?.Description
                ?? "Цвет импортирован из JSON.";
            var slot = new ShaderColorSlot(name, r, g, b, a, description);
            if (!slot.IsInRange())
            {
                warnings.Add($"{key}: цвет «{name}» зажат в 0…{ShaderPresetLimits.ColorMax}.");
                slot = slot.Clamped();
            }

            slots.Add(slot);
        }

        return slots;
    }

    private static float ReadComponent(
        JsonElement element,
        string field,
        float fallback,
        List<string> warnings,
        string key)
    {
        if (!TryReadFloat(element, field, out float value))
        {
            if (TryGetProperty(element, field, out _))
            {
                warnings.Add($"{key}: компонент цвета «{field}» не число — оставлен {fallback}.");
            }

            return fallback;
        }

        if (!float.IsFinite(value))
        {
            warnings.Add($"{key}: компонент цвета «{field}» не число — оставлен {fallback}.");
            return fallback;
        }

        return value;
    }

    private static IReadOnlyList<ShaderFloatSlot> ReadFloatSlots(
        JsonElement element,
        ShaderPresetDefinition builtin,
        List<string> warnings,
        string key)
    {
        if (!TryGetProperty(element, FloatsField, out JsonElement array))
        {
            return builtin.FloatSlots;
        }

        if (array.ValueKind != JsonValueKind.Array)
        {
            warnings.Add($"{key}: «{FloatsField}» не массив — оставлены встроенные слоты.");
            return builtin.FloatSlots;
        }

        var slots = new List<ShaderFloatSlot>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonElement item in array.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object)
            {
                warnings.Add($"{key}: числовой слот не объект — пропущен.");
                continue;
            }

            string? name = ReadString(item, NameField);
            if (string.IsNullOrWhiteSpace(name))
            {
                warnings.Add($"{key}: числовой слот без имени — пропущен.");
                continue;
            }

            name = name.Trim();
            if (!ShaderPresetUniforms.FloatNames.Contains(name))
            {
                warnings.Add($"{key}: неизвестный float-uniform «{name}» — пропущен.");
                continue;
            }

            if (!seen.Add(name))
            {
                warnings.Add($"{key}: дубликат числа «{name}» — пропущен.");
                continue;
            }

            ShaderFloatSlot? reference = builtin.FindFloatSlot(name);
            float min = ReadNumber(item, MinField, reference?.Min ?? 0f, warnings, key);
            float max = ReadNumber(item, MaxField, reference?.Max ?? 1f, warnings, key);
            float defaultValue = ReadNumber(item, DefaultField, reference?.Default ?? min, warnings, key);
            string description = ReadString(item, DescriptionField)
                ?? reference?.Description
                ?? "Числовой слот импортирован из JSON.";
            var slot = new ShaderFloatSlot(name, min, max, defaultValue, description);
            if (slot.IsInRange())
            {
                slots.Add(slot);
                continue;
            }

            ShaderFloatSlot normalized = slot.Normalized();
            warnings.Add(
                $"{key}: диапазон «{name}» исправлен: {min}…{max}/{defaultValue} → "
                + $"{normalized.Min}…{normalized.Max}/{normalized.Default}.");
            slots.Add(normalized);
        }

        return slots;
    }

    private static float ReadNumber(
        JsonElement element,
        string field,
        float fallback,
        List<string> warnings,
        string key)
    {
        if (!TryReadFloat(element, field, out float value))
        {
            if (TryGetProperty(element, field, out _))
            {
                warnings.Add($"{key}: поле «{field}» не число — оставлено {fallback}.");
            }

            return fallback;
        }

        if (!float.IsFinite(value))
        {
            warnings.Add($"{key}: поле «{field}» не конечно — оставлено {fallback}.");
            return fallback;
        }

        return value;
    }

    private static bool TryParseBackend(string? raw, out ShaderPresetBackend backend)
    {
        switch (Normalize(raw))
        {
            case BackendStandard:
                backend = ShaderPresetBackend.Standard;
                return true;
            case BackendShader:
                backend = ShaderPresetBackend.Shader;
                return true;
            case BackendNone:
            case "invisible":
                backend = ShaderPresetBackend.None;
                return true;
            default:
                backend = ShaderPresetBackend.Standard;
                return false;
        }
    }

    private static bool TryParseAlphaMode(string? raw, out ShaderAlphaMode mode)
    {
        switch (Normalize(raw))
        {
            case "opaque":
                mode = ShaderAlphaMode.Opaque;
                return true;
            case "alphascissor":
            case "scissor":
            case "alphatest":
                mode = ShaderAlphaMode.AlphaScissor;
                return true;
            case "blendadd":
            case "add":
            case "additive":
                mode = ShaderAlphaMode.BlendAdd;
                return true;
            case "blendalpha":
            case "alpha":
            case "translucent":
                mode = ShaderAlphaMode.BlendAlpha;
                return true;
            case "none":
                mode = ShaderAlphaMode.None;
                return true;
            default:
                mode = ShaderAlphaMode.Opaque;
                return false;
        }
    }

    private static bool TryParseCull(string? raw, out ShaderCullMode cull)
    {
        switch (Normalize(raw))
        {
            case "back":
                cull = ShaderCullMode.Back;
                return true;
            case "none":
            case "disabled":
            case "double":
                cull = ShaderCullMode.None;
                return true;
            case "twopass":
                cull = ShaderCullMode.TwoPass;
                return true;
            default:
                cull = ShaderCullMode.Back;
                return false;
        }
    }

    private static string Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        return ShaderPresetCatalog.NormalizeKey(raw);
    }

    private static bool TryReadFloat(JsonElement parent, string field, out float value)
    {
        value = 0f;
        if (!TryGetProperty(parent, field, out JsonElement element))
        {
            return false;
        }

        switch (element.ValueKind)
        {
            case JsonValueKind.Number:
                if (element.TryGetDouble(out double number) && double.IsFinite(number))
                {
                    double clamped = Math.Clamp(number, -float.MaxValue, float.MaxValue);
                    value = (float)clamped;
                    return float.IsFinite(value);
                }

                return false;
            case JsonValueKind.String:
                string text = element.GetString()?.Trim() ?? string.Empty;
                return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                    && float.IsFinite(value);
            default:
                return false;
        }
    }

    private static string? ReadString(JsonElement element, string field)
    {
        if (!TryGetProperty(element, field, out JsonElement value) || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        return value.GetString();
    }

    /// <summary>Ищет свойство без учёта регистра и разделителей (camelCase/snake_case/PascalCase).</summary>
    /// <param name="element">JSON-объект.</param>
    /// <param name="field">Ожидаемое имя поля.</param>
    /// <param name="value">Найденное значение.</param>
    /// <returns><see langword="true"/>, если поле есть.</returns>
    private static bool TryGetProperty(JsonElement element, string field, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            string normalized = Normalize(field);
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (string.Equals(Normalize(property.Name), normalized, StringComparison.Ordinal))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }

    private static ShaderPresetImportResult Failed(string warning)
    {
        return new ShaderPresetImportResult(
            CurrentSchema,
            Array.Empty<ShaderPresetDefinition>(),
            new[] { warning },
            false);
    }

    private static void WritePreset(Utf8JsonWriter writer, ShaderPresetDefinition preset)
    {
        writer.WriteStartObject();
        writer.WriteString(IdField, preset.Key);
        writer.WriteString(NameField, preset.DisplayName);
        writer.WriteString(DescriptionField, preset.Description);
        writer.WriteString(BackendField, BackendName(preset.Backend));
        if (!string.IsNullOrWhiteSpace(preset.ShaderFile))
        {
            writer.WriteString(ShaderFileField, preset.ShaderFile);
        }

        writer.WriteString(AlphaModeField, AlphaModeName(preset.AlphaMode));
        writer.WriteString(CullField, CullName(preset.Cull));
        writer.WriteBoolean(DepthWriteField, preset.DepthWrite);
        writer.WriteBoolean(DoubleSidedField, preset.DoubleSided);
        writer.WriteBoolean(FullBrightField, preset.FullBright);
        writer.WriteNumber(OverbrightField, preset.Overbright);

        writer.WriteStartArray(TexturesField);
        foreach (ShaderTextureSlot slot in preset.TextureSlots)
        {
            writer.WriteStartObject();
            writer.WriteString(NameField, slot.Name);
            writer.WriteBoolean(RequiredField, slot.Required);
            writer.WriteString(DescriptionField, slot.Description);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();

        writer.WriteStartArray(ColorsField);
        foreach (ShaderColorSlot slot in preset.ColorSlots)
        {
            writer.WriteStartObject();
            writer.WriteString(NameField, slot.Name);
            writer.WriteNumber(RedField, slot.R);
            writer.WriteNumber(GreenField, slot.G);
            writer.WriteNumber(BlueField, slot.B);
            writer.WriteNumber(AlphaField, slot.A);
            writer.WriteString(DescriptionField, slot.Description);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();

        writer.WriteStartArray(FloatsField);
        foreach (ShaderFloatSlot slot in preset.FloatSlots)
        {
            writer.WriteStartObject();
            writer.WriteString(NameField, slot.Name);
            writer.WriteNumber(MinField, slot.Min);
            writer.WriteNumber(MaxField, slot.Max);
            writer.WriteNumber(DefaultField, slot.Default);
            writer.WriteString(DescriptionField, slot.Description);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private static string BackendName(ShaderPresetBackend backend) => backend switch
    {
        ShaderPresetBackend.Shader => BackendShader,
        ShaderPresetBackend.None => BackendNone,
        _ => BackendStandard,
    };

    private static string AlphaModeName(ShaderAlphaMode mode) => mode switch
    {
        ShaderAlphaMode.AlphaScissor => "alphaScissor",
        ShaderAlphaMode.BlendAdd => "blendAdd",
        ShaderAlphaMode.BlendAlpha => "blendAlpha",
        ShaderAlphaMode.None => BackendNone,
        _ => "opaque",
    };

    private static string CullName(ShaderCullMode cull) => cull switch
    {
        ShaderCullMode.None => BackendNone,
        ShaderCullMode.TwoPass => "twoPass",
        _ => "back",
    };
}