using Godot;

namespace DarkSpace.UI.Rendering;

/// <summary>
/// Материальные пресеты в духе шейдеров Serious Engine (Base/Add/Detail/MultiLayer/
/// Specular/Reflection/LavaDisplace/Translucent/Color/Invisible).
/// </summary>
/// <remarks>
/// <para>
/// Единая точка входа для процедурных материалов Dark Space: пресеты собирают либо
/// <see cref="StandardMaterial3D"/> там, где хватает встроенного рендера (Compatibility,
/// LowSpec), либо <see cref="ShaderMaterial"/> с нашими PS1-шейдерами из
/// <c>res://assets/shaders/materials/</c> там, где нужны слои/UV-тайлинг/вершинное смещение.
/// </para>
/// <para>
/// Класс <c>partial</c>: каждая семья пресетов живёт в своём файле
/// (<c>MaterialPresets.Base.cs</c>, <c>.Add.cs</c>, <c>.Detail.cs</c>, …), поэтому файлы можно
/// добавлять параллельно, не конфликтуя. Общие имена uniform'ов и флагов — здесь, чтобы шейдеры
/// и C#-код не расходились.
/// </para>
/// </remarks>
public static partial class MaterialPresets
{
    /// <summary>Каталог шейдеров материалов (внутри <c>res://</c>).</summary>
    public const string ShaderDirectory = "res://assets/shaders/materials/";

    /// <summary>Флаг «рисовать обе стороны» (аналог <c>BASE_DOUBLE_SIDED</c>).</summary>
    public const string DoubleSidedParam = "double_sided";

    /// <summary>Флаг «полная яркость»: без расчёта света (аналог <c>BASE_FULL_BRIGHT</c>).</summary>
    public const string FullBrightParam = "full_bright";

    /// <summary>Множитель «переяркости» текстуры (1 — обычный, 2 — overbright).</summary>
    public const string OverbrightParam = "overbright";

    /// <summary>Основная текстура/альбедо.</summary>
    public const string BaseTextureParam = "base_texture";

    /// <summary>Текстура второго слоя (Detail/MultiLayer/Reflection).</summary>
    public const string DetailTextureParam = "detail_texture";

    /// <summary>Цвет основного слоя (тинт).</summary>
    public const string BaseColorParam = "base_color";

    /// <summary>Цвет второго слоя.</summary>
    public const string DetailColorParam = "detail_color";

    /// <summary>Тайлинг UV второго слоя (Detail/MultiLayer).</summary>
    public const string DetailTilingParam = "detail_tiling";

    /// <summary>Тайлинг UV основного слоя (MultiLayer).</summary>
    public const string BaseTilingParam = "base_tiling";

    /// <summary>Текстура отражения (Specular/Reflection).</summary>
    public const string ReflectionTextureParam = "reflection_texture";

    /// <summary>Цвет отражения.</summary>
    public const string ReflectionColorParam = "reflection_color";

    /// <summary>Текстура блика (Specular).</summary>
    public const string SpecularTextureParam = "specular_texture";

    /// <summary>Цвет/сила блика.</summary>
    public const string SpecularColorParam = "specular_color";

    /// <summary>Амплитуда вершинного смещения (LavaDisplace, 0…0.75).</summary>
    public const string AmplitudeParam = "amplitude";

    /// <summary>Плотность волн вершинного смещения.</summary>
    public const string RipplesParam = "ripples";

    /// <summary>Скорость волн вершинного смещения.</summary>
    public const string FrequencyParam = "frequency";

    /// <summary>Игровое время в секундах для анимации (детерминированное, из симуляции).</summary>
    public const string TimeSecondsParam = "time_seconds";

    /// <summary>Цвет свечения/эмиссии для full-bright и Add-пресетов.</summary>
    public const string EmissionColorParam = "emission_color";

/// <summary>Флаг «умножать альбедо на вершинный цвет» (плитка пола хаба, Detail-пресет).</summary>
    public const string UseVertexColorParam = "use_vertex_color";

    /// <summary>
    /// Ambient-пол читаемости: доля тинта, уходящая в EMISSION у lit-поверхностей (0 — выключен).
    /// </summary>
    public const string AmbientFillParam = "ambient_fill";

    /// <summary>Включает/выключает двустороннюю отрисовку у собранного материала.</summary>
    /// <param name="material">Материал пресета.</param>
    /// <param name="doubleSided">Рисовать обе стороны.</param>
    public static void SetDoubleSided(Material material, bool doubleSided)
    {
        switch (material)
        {
            case ShaderMaterial shaderMaterial:
                shaderMaterial.SetShaderParameter(DoubleSidedParam, doubleSided);
                break;
            case BaseMaterial3D baseMaterial:
                baseMaterial.CullMode = doubleSided
                    ? BaseMaterial3D.CullModeEnum.Disabled
                    : BaseMaterial3D.CullModeEnum.Back;
                break;
        }
    }

    /// <summary>Включает/выключает полную яркость (без расчёта света) у материала.</summary>
    /// <param name="material">Материал пресета.</param>
    /// <param name="fullBright">Не считать свет.</param>
    public static void SetFullBright(Material material, bool fullBright)
    {
        switch (material)
        {
            case ShaderMaterial shaderMaterial:
                shaderMaterial.SetShaderParameter(FullBrightParam, fullBright);
                break;
            case BaseMaterial3D baseMaterial:
                baseMaterial.ShadingMode = fullBright
                    ? BaseMaterial3D.ShadingModeEnum.Unshaded
                    : BaseMaterial3D.ShadingModeEnum.PerPixel;
                break;
        }
    }

    /// <summary>Ставит множитель переяркости текстуры (1 — обычный, 2 — overbright PS1).</summary>
    /// <param name="material">Материал пресета.</param>
    /// <param name="factor">Множитель, зажимается в 1…2.</param>
    public static void SetOverbright(Material material, float factor)
    {
        float clamped = Mathf.Clamp(factor, 1.0f, 2.0f);
        switch (material)
        {
            case ShaderMaterial shaderMaterial:
                shaderMaterial.SetShaderParameter(OverbrightParam, clamped);
                break;
            case BaseMaterial3D baseMaterial:
                // Встроенный материал не умеет «overbright» отдельным флагом: умножаем albedo.
                baseMaterial.AlbedoColor = baseMaterial.AlbedoColor with { R = baseMaterial.AlbedoColor.R * clamped, G = baseMaterial.AlbedoColor.G * clamped, B = baseMaterial.AlbedoColor.B * clamped };
                break;
        }
    }

    /// <summary>Загружает шейдер материала по имени файла и собирает пустой <see cref="ShaderMaterial"/>.</summary>
    /// <param name="shaderName">Имя без пути, например <c>base</c> или <c>lava_displace</c>.</param>
    /// <returns>Материал с назначенным шейдером; при ошибке — пустой материал и предупреждение.</returns>
    public static ShaderMaterial LoadShaderMaterial(string shaderName)
    {
        string path = ShaderDirectory + shaderName + ".gdshader";
        Shader? shader = ResourceLoader.Load<Shader>(path);
        if (shader is null)
        {
            GD.PushWarning($"MaterialPresets: не найден шейдер {path}");
            return new ShaderMaterial();
        }

        return new ShaderMaterial { Shader = shader };
    }
}