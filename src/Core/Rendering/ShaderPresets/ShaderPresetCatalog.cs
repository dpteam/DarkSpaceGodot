using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Rendering.ShaderPresets;

/// <summary>
/// Каталог пресетов материалов Dark Space — чистое ядро без зависимости от Godot.
/// </summary>
/// <remarks>
/// <para>
/// Каталог описывает 18 пресетов в духе Serious Engine: от простого <c>Base</c> до
/// <c>LavaDisplace</c> с вершинным смещением. Представление (Godot) читает
/// <see cref="ShaderPresetDefinition"/> и собирает материал; ядро не знает про <c>Node</c>,
/// <c>Material</c> и рендер-методы, поэтому проверяется обычными unit-тестами.
/// </para>
/// <para>
/// Все определения неизменяемы и общие: <see cref="All"/> отдаёт один и тот же массив, а не копии,
/// потому что пресеты — справочные данные. Для правок используйте <c>with</c>-выражения.
/// </para>
/// <para>
/// JSON-обмен (<see cref="ExportJson"/>, <see cref="ImportJson"/>) нужен тулзам QA, редактору
/// материалов и будущему стримингу: схема 1, camelCase, неизвестные поля игнорируются.
/// </para>
/// </remarks>
public static class ShaderPresetCatalog
{
    /// <summary>Максимальная длина названия/описания пресета для UI-подсказок.</summary>
    public const int MaxTextLength = 240;

    private static readonly IReadOnlyList<ShaderTextureSlot> NoTextures = Array.Empty<ShaderTextureSlot>();
    private static readonly IReadOnlyList<ShaderColorSlot> NoColors = Array.Empty<ShaderColorSlot>();
    private static readonly IReadOnlyList<ShaderFloatSlot> NoFloats = Array.Empty<ShaderFloatSlot>();

    private static readonly ShaderTextureSlot BaseTexture = new(
        ShaderPresetUniforms.BaseTexture,
        true,
        "Основная текстура слоя (альбедо).");

    private static readonly ShaderTextureSlot DetailTexture = new(
        ShaderPresetUniforms.DetailTexture,
        true,
        "Вторая текстура: детализация/второй слой.");

    private static readonly ShaderTextureSlot ReflectionTexture = new(
        ShaderPresetUniforms.ReflectionTexture,
        true,
        "Текстура фейкового отражения (cubemap не используется).");

    private static readonly ShaderTextureSlot SpecularTexture = new(
        ShaderPresetUniforms.SpecularTexture,
        true,
        "Текстура блика (маска/градиент).");

    private static readonly ShaderColorSlot BaseColor = ShaderColorSlot.White(
        ShaderPresetUniforms.BaseColor,
        "Тинт основного слоя.");

    private static readonly ShaderColorSlot DetailColor = ShaderColorSlot.White(
        ShaderPresetUniforms.DetailColor,
        "Тинт второго слоя.");

    private static readonly ShaderColorSlot EmissionColor = ShaderColorSlot.White(
        ShaderPresetUniforms.EmissionColor,
        "Цвет свечения (Add/full bright).");

    private static readonly ShaderColorSlot ReflectionColor = ShaderColorSlot.White(
        ShaderPresetUniforms.ReflectionColor,
        "Цвет и сила фейкового отражения.");

    private static readonly ShaderColorSlot SpecularColor = ShaderColorSlot.White(
        ShaderPresetUniforms.SpecularColor,
        "Цвет и сила блика.");

    private static readonly ShaderFloatSlot BaseTiling = new(
        ShaderPresetUniforms.BaseTiling,
        ShaderPresetLimits.TilingMin,
        ShaderPresetLimits.TilingMax,
        1f,
        "Тайлинг UV основной текстуры.");

    private static readonly ShaderFloatSlot DetailTiling = new(
        ShaderPresetUniforms.DetailTiling,
        ShaderPresetLimits.TilingMin,
        ShaderPresetLimits.TilingMax,
        4f,
        "Тайлинг UV второй текстуры.");

    private static readonly ShaderFloatSlot Amplitude = new(
        ShaderPresetUniforms.Amplitude,
        ShaderPresetLimits.AmplitudeMin,
        ShaderPresetLimits.AmplitudeMax,
        0.35f,
        "Амплитуда вершинного смещения (не выше 0.75).");

    private static readonly ShaderFloatSlot Ripples = new(
        ShaderPresetUniforms.Ripples,
        ShaderPresetLimits.RipplesMin,
        ShaderPresetLimits.RipplesMax,
        8f,
        "Плотность волн вершинного смещения.");

    private static readonly ShaderFloatSlot Frequency = new(
        ShaderPresetUniforms.Frequency,
        ShaderPresetLimits.FrequencyMin,
        ShaderPresetLimits.FrequencyMax,
        1.5f,
        "Скорость волн вершинного смещения.");

    private static readonly IReadOnlyList<ShaderTextureSlot> BaseOnlyTextures = new[] { BaseTexture };
    private static readonly IReadOnlyList<ShaderTextureSlot> BaseAndDetailTextures = new[] { BaseTexture, DetailTexture };
    private static readonly IReadOnlyList<ShaderTextureSlot> BaseAndReflectionTextures =
        new[] { BaseTexture, ReflectionTexture };
    private static readonly IReadOnlyList<ShaderTextureSlot> BaseAndSpecularTextures =
        new[] { BaseTexture, SpecularTexture };
    private static readonly IReadOnlyList<ShaderTextureSlot> BaseReflectionSpecularTextures =
        new[] { BaseTexture, ReflectionTexture, SpecularTexture };

    private static readonly IReadOnlyList<ShaderColorSlot> BaseOnlyColors = new[] { BaseColor };
    private static readonly IReadOnlyList<ShaderColorSlot> BaseAndDetailColors = new[] { BaseColor, DetailColor };
    private static readonly IReadOnlyList<ShaderColorSlot> AddColors = new[] { BaseColor, EmissionColor };
    private static readonly IReadOnlyList<ShaderColorSlot> BaseAndReflectionColors =
        new[] { BaseColor, ReflectionColor };
    private static readonly IReadOnlyList<ShaderColorSlot> BaseAndSpecularColors = new[] { BaseColor, SpecularColor };
    private static readonly IReadOnlyList<ShaderColorSlot> BaseReflectionSpecularColors =
        new[] { BaseColor, ReflectionColor, SpecularColor };
    private static readonly IReadOnlyList<ShaderColorSlot> ColorOnlyColors = new[] { BaseColor };

    private static readonly IReadOnlyList<ShaderFloatSlot> DetailTilingOnly = new[] { DetailTiling };
    private static readonly IReadOnlyList<ShaderFloatSlot> BothTilings = new[] { BaseTiling, DetailTiling };
    private static readonly IReadOnlyList<ShaderFloatSlot> LavaFloats = new[] { Amplitude, Ripples, Frequency };

    private static readonly ShaderPresetDefinition[] Presets =
    {
        new(
            ShaderPresetId.Base,
            "base",
            "Базовый",
            "Непрозрачный слой с отсечением по альфе: корпус, панели, обшивка.",
            ShaderPresetBackend.Standard,
            null,
            ShaderAlphaMode.AlphaScissor,
            ShaderCullMode.Back,
            true,
            false,
            false,
            1f,
            BaseOnlyTextures,
            BaseOnlyColors,
            NoFloats),
        new(
            ShaderPresetId.BaseTransparent,
            "baseTransparent",
            "Базовый прозрачный",
            "Альфа-смешивание базового слоя: стёкла, дымка, голограммы без аддитива.",
            ShaderPresetBackend.Standard,
            null,
            ShaderAlphaMode.BlendAlpha,
            ShaderCullMode.Back,
            false,
            false,
            false,
            1f,
            BaseOnlyTextures,
            BaseOnlyColors,
            NoFloats),
        new(
            ShaderPresetId.BaseDoubleSided,
            "baseDoubleSided",
            "Базовый двусторонний",
            "Базовый слой, видимый с обеих сторон: тонкие листы, решётки, паруса.",
            ShaderPresetBackend.Standard,
            null,
            ShaderAlphaMode.AlphaScissor,
            ShaderCullMode.None,
            true,
            true,
            false,
            1f,
            BaseOnlyTextures,
            BaseOnlyColors,
            NoFloats),
        new(
            ShaderPresetId.BaseTransparentDoubleSided,
            "baseTransparentDoubleSided",
            "Базовый прозрачный двусторонний",
            "Прозрачный слой, видимый с обеих сторон: купола, оранжереи, щиты.",
            ShaderPresetBackend.Standard,
            null,
            ShaderAlphaMode.BlendAlpha,
            ShaderCullMode.None,
            false,
            true,
            false,
            1f,
            BaseOnlyTextures,
            BaseOnlyColors,
            NoFloats),
        new(
            ShaderPresetId.Add,
            "add",
            "Аддитивный",
            "Аддитивное свечение (SRC_ALPHA, ONE) без записи глубины: плазма, искры, трассеры.",
            ShaderPresetBackend.Shader,
            "add",
            ShaderAlphaMode.BlendAdd,
            ShaderCullMode.Back,
            false,
            false,
            true,
            1f,
            BaseOnlyTextures,
            AddColors,
            NoFloats),
        new(
            ShaderPresetId.AddDoubleSided,
            "addDoubleSided",
            "Аддитивный двусторонний",
            "Аддитивное свечение, видимое с обеих сторон: вспышки, ореолы, поля.",
            ShaderPresetBackend.Shader,
            "add",
            ShaderAlphaMode.BlendAdd,
            ShaderCullMode.None,
            false,
            true,
            true,
            1f,
            BaseOnlyTextures,
            AddColors,
            NoFloats),
        new(
            ShaderPresetId.Color,
            "color",
            "Цвет",
            "Чистый цвет без текстуры и освещения: маркеры, подсветка, отладочные объёмы.",
            ShaderPresetBackend.Standard,
            null,
            ShaderAlphaMode.Opaque,
            ShaderCullMode.Back,
            true,
            false,
            true,
            1f,
            NoTextures,
            ColorOnlyColors,
            NoFloats),
        new(
            ShaderPresetId.Invisible,
            "invisible",
            "Невидимый",
            "Пресет «не рисовать»: коллайдеры, зоны, LOD-заглушки и служебные узлы.",
            ShaderPresetBackend.None,
            null,
            ShaderAlphaMode.None,
            ShaderCullMode.Back,
            false,
            false,
            false,
            1f,
            NoTextures,
            NoColors,
            NoFloats),
        new(
            ShaderPresetId.Translucent,
            "translucent",
            "Полупрозрачный",
            "Управляемая прозрачность без аддитива: стекло, вода, дым в атмосфере.",
            ShaderPresetBackend.Standard,
            null,
            ShaderAlphaMode.BlendAlpha,
            ShaderCullMode.Back,
            false,
            false,
            false,
            1f,
            BaseOnlyTextures,
            BaseOnlyColors,
            NoFloats),
        new(
            ShaderPresetId.Detail,
            "detail",
            "Детализация",
            "Второй слой поверх базового: модуляция (умножение) с UV*detail_tiling.",
            ShaderPresetBackend.Shader,
            "detail",
            ShaderAlphaMode.Opaque,
            ShaderCullMode.Back,
            true,
            false,
            false,
            1f,
            BaseAndDetailTextures,
            BaseAndDetailColors,
            DetailTilingOnly),
        new(
            ShaderPresetId.MultiLayer,
            "multiLayer",
            "Многослойный",
            "Два слоя с независимым тайлингом и alpha-mix: сложные панели и обшивка.",
            ShaderPresetBackend.Shader,
            "multi_layer",
            ShaderAlphaMode.BlendAlpha,
            ShaderCullMode.Back,
            false,
            false,
            false,
            1f,
            BaseAndDetailTextures,
            BaseAndDetailColors,
            BothTilings),
        new(
            ShaderPresetId.Reflection,
            "reflection",
            "Отражение",
            "Фейковое отражение по UV без cubemap: металл, витрины, лужи.",
            ShaderPresetBackend.Shader,
            "reflection",
            ShaderAlphaMode.Opaque,
            ShaderCullMode.Back,
            true,
            false,
            false,
            1f,
            BaseAndReflectionTextures,
            BaseAndReflectionColors,
            NoFloats),
        new(
            ShaderPresetId.ReflectionDoubleSided,
            "reflectionDoubleSided",
            "Отражение двустороннее",
            "Фейковое отражение на двусторонней геометрии: фольга, мембраны.",
            ShaderPresetBackend.Shader,
            "reflection",
            ShaderAlphaMode.Opaque,
            ShaderCullMode.None,
            true,
            true,
            false,
            1f,
            BaseAndReflectionTextures,
            BaseAndReflectionColors,
            NoFloats),
        new(
            ShaderPresetId.ReflectionAndSpecular,
            "reflectionAndSpecular",
            "Отражение и блик",
            "Отражение плюс блик одним проходом: полированный металл, шлемы, корпуса.",
            ShaderPresetBackend.Shader,
            "reflection_and_specular",
            ShaderAlphaMode.Opaque,
            ShaderCullMode.Back,
            true,
            false,
            false,
            1f,
            BaseReflectionSpecularTextures,
            BaseReflectionSpecularColors,
            NoFloats),
        new(
            ShaderPresetId.ReflectionAndSpecularDoubleSided,
            "reflectionAndSpecularDoubleSided",
            "Отражение и блик двусторонние",
            "Отражение с бликом на двусторонних листах: солнечные паруса, экраны.",
            ShaderPresetBackend.Shader,
            "reflection_and_specular",
            ShaderAlphaMode.Opaque,
            ShaderCullMode.None,
            true,
            true,
            false,
            1f,
            BaseReflectionSpecularTextures,
            BaseReflectionSpecularColors,
            NoFloats),
        new(
            ShaderPresetId.Specular,
            "specular",
            "Блик",
            "Только фейковый блик поверх базового слоя: пластик, керамика, лёд.",
            ShaderPresetBackend.Shader,
            "specular",
            ShaderAlphaMode.Opaque,
            ShaderCullMode.Back,
            true,
            false,
            false,
            1f,
            BaseAndSpecularTextures,
            BaseAndSpecularColors,
            NoFloats),
        new(
            ShaderPresetId.SpecularDoubleSided,
            "specularDoubleSided",
            "Блик двусторонний",
            "Блик на двусторонней геометрии: плёнки, кристаллы, тонкие стёкла.",
            ShaderPresetBackend.Shader,
            "specular",
            ShaderAlphaMode.Opaque,
            ShaderCullMode.None,
            true,
            true,
            false,
            1f,
            BaseAndSpecularTextures,
            BaseAndSpecularColors,
            NoFloats),
        new(
            ShaderPresetId.LavaDisplace,
            "lavaDisplace",
            "Лава (смещение)",
            "Вершинное смещение sin((y+time*frequency)*ripples)*amplitude: лава, плазма, слизь.",
            ShaderPresetBackend.Shader,
            "lava_displace",
            ShaderAlphaMode.Opaque,
            ShaderCullMode.Back,
            true,
            false,
            false,
            1f,
            BaseOnlyTextures,
            BaseOnlyColors,
            LavaFloats),
    };

    /// <summary>Все пресеты каталога в порядке объявления (18 штук).</summary>
    public static IReadOnlyList<ShaderPresetDefinition> All => Presets;

    /// <summary>Ищет пресет по ключу, имени enum или названию без учёта регистра и разделителей.</summary>
    /// <param name="key">
    /// Например <c>base</c>, <c>base_transparent</c>, <c>BaseTransparent</c> или «Базовый прозрачный».
    /// </param>
    /// <returns>Определение пресета или <see langword="null"/>, если ничего не совпало.</returns>
    public static ShaderPresetDefinition? Find(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        string normalized = NormalizeKey(key);
        foreach (ShaderPresetDefinition preset in Presets)
        {
            if (string.Equals(NormalizeKey(preset.Key), normalized, StringComparison.Ordinal))
            {
                return preset;
            }
        }

        foreach (ShaderPresetDefinition preset in Presets)
        {
            if (string.Equals(NormalizeKey(preset.Id.ToString()), normalized, StringComparison.Ordinal))
            {
                return preset;
            }
        }

        foreach (ShaderPresetDefinition preset in Presets)
        {
            if (string.Equals(preset.DisplayName.Trim(), key.Trim(), StringComparison.CurrentCultureIgnoreCase))
            {
                return preset;
            }
        }

        return null;
    }

    /// <summary>Возвращает пресет по идентификатору.</summary>
    /// <param name="id">Идентификатор пресета.</param>
    /// <returns>Определение пресета (все значения <see cref="ShaderPresetId"/> описаны).</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Если <paramref name="id"/> не описан в каталоге (например, значение появилось, а пресет — нет).
    /// </exception>
    public static ShaderPresetDefinition ById(ShaderPresetId id)
    {
        foreach (ShaderPresetDefinition preset in Presets)
        {
            if (preset.Id == id)
            {
                return preset;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(id), id, "Пресет не описан в каталоге шейдеров.");
    }

    /// <summary>
    /// Проверяет набор пресетов: уникальность id/ключей/названий, файлы шейдеров, имена и диапазоны слотов,
    /// согласованность флагов (двусторонность ↔ cull, прозрачность ↔ запись глубины).
    /// </summary>
    /// <param name="presets">Набор пресетов; <see langword="null"/> — весь каталог <see cref="All"/>.</param>
    /// <returns>Результат с перечнем проблем; пустой список означает успех.</returns>
    public static ShaderPresetValidationResult Validate(IEnumerable<ShaderPresetDefinition>? presets = null)
    {
        IEnumerable<ShaderPresetDefinition> source = presets ?? Presets;
        var issues = new List<ShaderPresetIssue>();
        var ids = new HashSet<ShaderPresetId>();
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var names = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);

        foreach (ShaderPresetDefinition preset in source)
        {
            if (preset is null)
            {
                issues.Add(new ShaderPresetIssue(null, "В каталоге есть null-пресет."));
                continue;
            }

            if (!ids.Add(preset.Id))
            {
                issues.Add(new ShaderPresetIssue(preset.Key, $"дубликат идентификатора {preset.Id}."));
            }

            if (!keys.Add(preset.Key ?? string.Empty))
            {
                issues.Add(new ShaderPresetIssue(preset.Key, "дубликат ключа пресета."));
            }

            if (!names.Add(preset.DisplayName ?? string.Empty))
            {
                issues.Add(new ShaderPresetIssue(preset.Key, "дубликат названия пресета."));
            }

            ValidatePreset(preset, issues);
        }

        return new ShaderPresetValidationResult(issues);
    }

    /// <summary>
    /// Проверяет, что каталог корректен и покрывает все значения <see cref="ShaderPresetId"/>.
    /// </summary>
    /// <returns>Результат проверки; отсутствие любого пресета — проблема.</returns>
    public static ShaderPresetValidationResult ValidateComplete()
    {
        var issues = new List<ShaderPresetIssue>(Validate(Presets).Issues);
        var present = new HashSet<ShaderPresetId>();
        foreach (ShaderPresetDefinition preset in Presets)
        {
            present.Add(preset.Id);
        }

        foreach (ShaderPresetId id in Enum.GetValues<ShaderPresetId>())
        {
            if (!present.Contains(id))
            {
                issues.Add(new ShaderPresetIssue(null, $"пресет {id} отсутствует в каталоге."));
            }
        }

        return new ShaderPresetValidationResult(issues);
    }

    /// <summary>Экспортирует каталог (или переданный набор) в JSON схемы 1.</summary>
    /// <param name="presets">Набор пресетов; <see langword="null"/> — весь каталог.</param>
    /// <returns>JSON-текст в camelCase, детерминированный по содержимому.</returns>
    public static string ExportJson(IEnumerable<ShaderPresetDefinition>? presets = null)
    {
        return ShaderPresetJson.Export(presets ?? Presets);
    }

    /// <summary>
    /// Импортирует JSON каталога терпимо к повреждениям: неизвестные поля и пресеты игнорируются,
    /// нечисловые значения заменяются дефолтами, диапазоны зажимаются.
    /// </summary>
    /// <param name="json">JSON-текст (схема 1, допускаются старые/частичные документы).</param>
    /// <returns>Результат импорта с предупреждениями; при грубой ошибке — пустой набор.</returns>
    public static ShaderPresetImportResult ImportJson(string? json)
    {
        return ShaderPresetJson.Import(json);
    }

    /// <summary>Пытается импортировать JSON каталога.</summary>
    /// <param name="json">JSON-текст.</param>
    /// <param name="result">Результат импорта (пустой набор при ошибке).</param>
    /// <returns><see langword="true"/>, если документ разобран как каталог пресетов.</returns>
    public static bool TryImportJson(string? json, out ShaderPresetImportResult result)
    {
        return ShaderPresetJson.TryImport(json, out result);
    }

    /// <summary>Приводит ключ к сравнимому виду: нижний регистр без разделителей.</summary>
    /// <param name="value">Ключ, имя enum или название.</param>
    /// <returns>Нормализованная строка.</returns>
    internal static string NormalizeKey(string value)
    {
        var builder = new System.Text.StringBuilder(value.Length);
        foreach (char symbol in value)
        {
            if (symbol is '_' or '-' or ' ' or '.')
            {
                continue;
            }

            builder.Append(char.ToLowerInvariant(symbol));
        }

        return builder.ToString();
    }

    private static void ValidatePreset(ShaderPresetDefinition preset, List<ShaderPresetIssue> issues)
    {
        string key = preset.Key ?? string.Empty;
        if (!IsCamelKey(key))
        {
            issues.Add(new ShaderPresetIssue(key, "ключ должен быть camelCase: a-z, A-Z, 0-9."));
        }

        if (string.IsNullOrWhiteSpace(preset.DisplayName))
        {
            issues.Add(new ShaderPresetIssue(key, "пустое название."));
        }
        else if (preset.DisplayName.Length > MaxTextLength)
        {
            issues.Add(new ShaderPresetIssue(key, $"название длиннее {MaxTextLength} символов."));
        }

        if (string.IsNullOrWhiteSpace(preset.Description))
        {
            issues.Add(new ShaderPresetIssue(key, "пустое описание."));
        }
        else if (preset.Description.Length > MaxTextLength)
        {
            issues.Add(new ShaderPresetIssue(key, $"описание длиннее {MaxTextLength} символов."));
        }

        ValidateBackend(preset, issues);
        ValidateRenderState(preset, issues);
        ValidateTextureSlots(preset, issues);
        ValidateColorSlots(preset, issues);
        ValidateFloatSlots(preset, issues);
    }

    private static void ValidateBackend(ShaderPresetDefinition preset, List<ShaderPresetIssue> issues)
    {
        string key = preset.Key ?? string.Empty;
        string? file = preset.ShaderFile;
        bool hasFile = !string.IsNullOrWhiteSpace(file);

        if (preset.Backend == ShaderPresetBackend.Shader)
        {
            if (!hasFile)
            {
                issues.Add(new ShaderPresetIssue(key, "шейдерному пресету нужен файл шейдера."));
            }
            else if (!IsSnakeFileName(file!))
            {
                issues.Add(new ShaderPresetIssue(key, $"имя файла шейдера «{file}» должно быть snake_case без пути."));
            }

            if (preset.TextureSlots.Count == 0)
            {
                issues.Add(new ShaderPresetIssue(key, "шейдерному пресету нужен хотя бы один текстурный слот."));
            }
        }
        else if (hasFile)
        {
            issues.Add(new ShaderPresetIssue(key, "встроенному/невидимому пресету не нужен файл шейдера."));
        }

        if (preset.Backend == ShaderPresetBackend.None)
        {
            if (preset.AlphaMode != ShaderAlphaMode.None)
            {
                issues.Add(new ShaderPresetIssue(key, "пресет без бэкенда обязан иметь режим прозрачности None."));
            }

            if (preset.TextureSlots.Count > 0 || preset.ColorSlots.Count > 0 || preset.FloatSlots.Count > 0)
            {
                issues.Add(new ShaderPresetIssue(key, "невидимый пресет не должен объявлять слоты."));
            }
        }
        else if (preset.AlphaMode == ShaderAlphaMode.None)
        {
            issues.Add(new ShaderPresetIssue(key, "режим прозрачности None допустим только для невидимого пресета."));
        }
    }

    private static void ValidateRenderState(ShaderPresetDefinition preset, List<ShaderPresetIssue> issues)
    {
        string key = preset.Key ?? string.Empty;
        if (!float.IsFinite(preset.Overbright)
            || preset.Overbright < ShaderPresetLimits.OverbrightMin
            || preset.Overbright > ShaderPresetLimits.OverbrightMax)
        {
            issues.Add(new ShaderPresetIssue(
                key,
                $"overbright должен быть в {ShaderPresetLimits.OverbrightMin}…{ShaderPresetLimits.OverbrightMax}."));
        }

        bool cullsBack = preset.Cull == ShaderCullMode.Back;
        if (cullsBack == preset.DoubleSided)
        {
            issues.Add(new ShaderPresetIssue(
                key,
                "doubleSided должен совпадать с cull: cull=back только для односторонних, иначе cull=none/twoPass."));
        }

        bool writesDepth = preset.AlphaMode is ShaderAlphaMode.Opaque or ShaderAlphaMode.AlphaScissor;
        if (writesDepth != preset.DepthWrite)
        {
            issues.Add(new ShaderPresetIssue(
                key,
                "запись глубины разрешена только для opaque/alphaScissor и обязательна для них."));
        }
    }

    private static void ValidateTextureSlots(ShaderPresetDefinition preset, List<ShaderPresetIssue> issues)
    {
        string key = preset.Key ?? string.Empty;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        bool hasBase = false;

        foreach (ShaderTextureSlot slot in preset.TextureSlots)
        {
            if (slot is null || string.IsNullOrWhiteSpace(slot.Name))
            {
                issues.Add(new ShaderPresetIssue(key, "текстурный слот без имени."));
                continue;
            }

            if (!slot.IsKnownName())
            {
                issues.Add(new ShaderPresetIssue(key, $"неизвестный текстурный uniform «{slot.Name}»."));
            }

            if (!seen.Add(slot.Name))
            {
                issues.Add(new ShaderPresetIssue(key, $"дубликат текстурного слота «{slot.Name}»."));
            }

            if (string.Equals(slot.Name, ShaderPresetUniforms.BaseTexture, StringComparison.Ordinal))
            {
                hasBase = true;
                if (!slot.Required)
                {
                    issues.Add(new ShaderPresetIssue(key, "base_texture обязан быть обязательным слотом."));
                }
            }

            if (string.IsNullOrWhiteSpace(slot.Description))
            {
                issues.Add(new ShaderPresetIssue(key, $"текстурный слот «{slot.Name}» без описания."));
            }
        }

        if (preset.TextureSlots.Count > 0 && !hasBase)
        {
            issues.Add(new ShaderPresetIssue(key, "текстурный пресет обязан содержать base_texture."));
        }
    }

    private static void ValidateColorSlots(ShaderPresetDefinition preset, List<ShaderPresetIssue> issues)
    {
        string key = preset.Key ?? string.Empty;
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (ShaderColorSlot slot in preset.ColorSlots)
        {
            if (slot is null || string.IsNullOrWhiteSpace(slot.Name))
            {
                issues.Add(new ShaderPresetIssue(key, "цветовой слот без имени."));
                continue;
            }

            if (!slot.IsKnownName())
            {
                issues.Add(new ShaderPresetIssue(key, $"неизвестный цветовой uniform «{slot.Name}»."));
            }

            if (!seen.Add(slot.Name))
            {
                issues.Add(new ShaderPresetIssue(key, $"дубликат цветового слота «{slot.Name}»."));
            }

            if (!slot.IsInRange())
            {
                issues.Add(new ShaderPresetIssue(key, $"цвет «{slot.Name}» вне диапазона 0…{ShaderPresetLimits.ColorMax}."));
            }

            if (string.IsNullOrWhiteSpace(slot.Description))
            {
                issues.Add(new ShaderPresetIssue(key, $"цветовой слот «{slot.Name}» без описания."));
            }
        }
    }

    private static void ValidateFloatSlots(ShaderPresetDefinition preset, List<ShaderPresetIssue> issues)
    {
        string key = preset.Key ?? string.Empty;
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (ShaderFloatSlot slot in preset.FloatSlots)
        {
            if (slot is null || string.IsNullOrWhiteSpace(slot.Name))
            {
                issues.Add(new ShaderPresetIssue(key, "числовой слот без имени."));
                continue;
            }

            if (!slot.IsKnownName())
            {
                issues.Add(new ShaderPresetIssue(key, $"неизвестный float-uniform «{slot.Name}»."));
            }

            if (!seen.Add(slot.Name))
            {
                issues.Add(new ShaderPresetIssue(key, $"дубликат числового слота «{slot.Name}»."));
            }

            if (!slot.IsInRange())
            {
                issues.Add(new ShaderPresetIssue(
                    key,
                    $"диапазон «{slot.Name}» недопустим: {slot.Min}…{slot.Max}, default {slot.Default}."));
            }

            if (string.IsNullOrWhiteSpace(slot.Description))
            {
                issues.Add(new ShaderPresetIssue(key, $"числовой слот «{slot.Name}» без описания."));
            }
        }
    }

    private static bool IsCamelKey(string value)
    {
        if (value.Length == 0 || !IsAsciiLowerLetter(value[0]))
        {
            return false;
        }

        foreach (char symbol in value)
        {
            if (!char.IsAsciiLetterOrDigit(symbol))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsSnakeFileName(string value)
    {
        if (value.Length == 0 || !IsAsciiLowerLetter(value[0]))
        {
            return false;
        }

        foreach (char symbol in value)
        {
            if (!IsAsciiLowerLetter(symbol) && !char.IsAsciiDigit(symbol) && symbol != '_')
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsAsciiLowerLetter(char symbol) => symbol >= 'a' && symbol <= 'z';
}