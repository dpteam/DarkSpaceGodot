using DarkSpace.Core.Visuals;
using Godot;

namespace DarkSpace.UI.Rendering;

// Материалы полёта/космоса: один вход для всех пресетов Serious-стиля. План (какой пресет,
// флаги, тайлинг, амплитуда) приходит из ядра (FlightMaterialCatalog), здесь он превращается
// в ShaderMaterial из res://assets/shaders/materials/ либо в StandardMaterial3D-фолбэк.
// Файл partial: другие семьи пресетов живут в своих файлах и не конфликтуют с этим.
public static partial class MaterialPresets
{
    /// <summary>
    /// Собирает материал поверхности полёта по плану ядра. Если шейдер пресета не найден
    /// (нет файла/упал импорт), возвращается <see cref="StandardMaterial3D"/> с тем же цветом
    /// и режимом прозрачности: игра остаётся играбельной без шейдеров.
    /// </summary>
    /// <param name="plan">План материала (пресет, флаги Serious-семантики, параметры слоёв).</param>
    /// <param name="baseColor">Тинт основного слоя.</param>
    /// <param name="detailColor">Тинт слоя детали/отражения; альфа — доля второго слоя (MultiLayer).</param>
    /// <param name="baseTexture">Процедурная текстура основного слоя (может быть <see langword="null"/>).</param>
    /// <param name="detailTexture">Процедурная текстура детали (может быть <see langword="null"/>).</param>
    /// <param name="specularTexture">Процедурная маска блика (может быть <see langword="null"/>).</param>
    /// <param name="reflectionTexture">Процедурная маска отражения (может быть <see langword="null"/>).</param>
    /// <returns>Готовый материал: шейдерный пресет либо встроенный фолбэк.</returns>
    public static Material CreateFlightMaterial(
        FlightMaterialPlan plan,
        Color baseColor,
        Color detailColor,
        Texture2D? baseTexture = null,
        Texture2D? detailTexture = null,
        Texture2D? specularTexture = null,
        Texture2D? reflectionTexture = null)
    {
        System.ArgumentNullException.ThrowIfNull(plan);
        if (plan.Hidden)
        {
            return CreateFlightFallback(plan, baseColor, detailColor);
        }

        // Корабль/корпус с включённым бликом берёт семейство Specular/Reflection,
        // остальные поверхности — канонический шейдер своего пресета.
        string shaderName = plan.Preset == FlightMaterialPreset.Base && plan.SpecularEnabled
            ? (plan.ReflectionEnabled ? "reflection_specular" : "specular")
            : plan.ShaderName;
        ShaderMaterial material = LoadShaderMaterial(shaderName);
        if (material.Shader is null)
        {
            // Шейдер не подключился (нет файла в сборке/ошибка компиляции): встроенный материал.
            return CreateFlightFallback(plan, baseColor, detailColor);
        }

        material.SetShaderParameter(BaseColorParam, baseColor);
        // Необязательные слои: null-текстуру не передаём, чтобы Godot не ругался на пустой Variant
        // и слой оставался выключенным (в шейдере он гасится альфой цвета).
        if (baseTexture is not null)
        {
            material.SetShaderParameter(BaseTextureParam, baseTexture);
        }

        if (detailTexture is not null)
        {
            material.SetShaderParameter(DetailTextureParam, detailTexture);
        }

        if (specularTexture is not null)
        {
            material.SetShaderParameter(SpecularTextureParam, specularTexture);
        }

        if (reflectionTexture is not null)
        {
            material.SetShaderParameter(ReflectionTextureParam, reflectionTexture);
        }
        SetIfDeclared(material, DetailColorParam, detailColor);
        SetIfDeclared(material, EmissionColorParam, baseColor);
        float tiling = plan.BaseTiling > 0.0f ? plan.BaseTiling : 1.0f;
        float detailTiling = plan.DetailTiling > 0.0f ? plan.DetailTiling : 1.0f;
        // Семьи Detail/MultiLayer используют float-тайлинг, LavaDisplace — vec2.
        if (HasUniform(material, BaseTilingParam))
        {
            SetIfDeclared(
                material,
                BaseTilingParam,
                plan.Preset == FlightMaterialPreset.LavaDisplace
                    ? new Vector2(tiling, tiling)
                    : tiling);
        }

        if (HasUniform(material, DetailTilingParam))
        {
            SetIfDeclared(
                material,
                DetailTilingParam,
                plan.Preset == FlightMaterialPreset.LavaDisplace
                    ? new Vector2(detailTiling, detailTiling)
                    : detailTiling);
        }

        // Сила фейковых слоёв — альфа-канал цвета: 0 полностью выключает слой в шейдере,
        // поэтому LowSpec не тратит выборки текстур на блик и отражение.
        SetIfDeclared(
            material,
            SpecularColorParam,
            plan.SpecularEnabled ? new Color(1.0f, 1.0f, 1.0f, 0.55f) : new Color(1.0f, 1.0f, 1.0f, 0.0f));
        SetIfDeclared(
            material,
            ReflectionColorParam,
            plan.ReflectionEnabled ? new Color(0.85f, 0.92f, 1.0f, 0.35f) : new Color(0.85f, 0.92f, 1.0f, 0.0f));
        SetIfDeclared(material, AmplitudeParam, plan.Amplitude);
        SetIfDeclared(material, RipplesParam, plan.Ripples);
        SetIfDeclared(material, FrequencyParam, plan.Frequency);
        // Ambient-пол читаемости: ночная сторона корпуса/станции не проваливается в чёрный силуэт.
        // Шейдеры без этого uniform'а (Add/Translucent/Invisible) его игнорируют.
        SetIfDeclared(material, AmbientFillParam, plan.AmbientFill);
        SetIfDeclared(material, TimeSecondsParam, 0.0f);
        SetDoubleSided(material, plan.DoubleSided);
        SetFullBright(material, plan.FullBright);
        SetOverbright(material, plan.Overbright);
        return material;
    }

    /// <summary>Ставит uniform только если шейдер его объявляет (один материал на семью).</summary>
    private static void SetIfDeclared(ShaderMaterial material, string name, Variant value)
    {
        if (HasUniform(material, name))
        {
            material.SetShaderParameter(name, value);
        }
    }

    /// <summary>Проверяет, объявлен ли uniform в шейдере материала.</summary>
    private static bool HasUniform(ShaderMaterial material, string name)
    {
        if (material.Shader is null)
        {
            return false;
        }

        foreach (Variant item in material.Shader.GetShaderUniformList())
        {
            Godot.Collections.Dictionary uniform = item.AsGodotDictionary();
            if (uniform.TryGetValue("name", out Variant uniformName)
                && string.Equals(uniformName.AsString(), name, System.StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Встроенный фолбэк материала поверхности: повторяет Serious-семантику доступными
    /// средствами <see cref="StandardMaterial3D"/> (Add — аддитивный, Translucent — alpha,
    /// Invisible — не рисуется, LavaDisplace — полная яркость без смещения вершин).
    /// </summary>
    private static StandardMaterial3D CreateFlightFallback(
        FlightMaterialPlan plan,
        Color baseColor,
        Color detailColor)
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = baseColor,
            CullMode = plan.DoubleSided ? BaseMaterial3D.CullModeEnum.Disabled : BaseMaterial3D.CullModeEnum.Back,
        };

        if (plan.Hidden)
        {
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            material.AlbedoColor = new Color(0.0f, 0.0f, 0.0f, 0.0f);
            return material;
        }

        if (plan.Additive)
        {
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            material.BlendMode = BaseMaterial3D.BlendModeEnum.Add;
            material.DisableReceiveShadows = true;
            return material;
        }

        if (plan.Translucent)
        {
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            material.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
            material.AlbedoColor = new Color(baseColor.R, baseColor.G, baseColor.B, detailColor.A);
            material.DisableReceiveShadows = true;
            return material;
        }

        if (plan.Preset == FlightMaterialPreset.LavaDisplace)
        {
            material.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
            material.AlbedoColor = baseColor * plan.Overbright;
            return material;
        }

        material.ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel;
        material.Metallic = 0.15f;
        material.Roughness = 0.6f;
        material.AlbedoColor = new Color(
            baseColor.R * plan.Overbright,
            baseColor.G * plan.Overbright,
            baseColor.B * plan.Overbright,
            baseColor.A);
        // Тот же ambient-пол, что у шейдерных пресетов: фолбэк не должен быть темнее (задача
        // читаемости не зависит от того, загрузился ли шейдер).
        if (plan.AmbientFill > 0.0f)
        {
            material.EmissionEnabled = true;
            material.Emission = baseColor;
            material.EmissionEnergyMultiplier = plan.AmbientFill;
        }

        return material;
    }
}