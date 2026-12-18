using Godot;

namespace DarkSpace.UI.Rendering;

/// <summary>
/// Пресеты Detail и MultiLayer в духе Serious Engine: двухслойные материалы с независимым тайлингом UV.
/// </summary>
/// <remarks>
/// <para>
/// Оба пресета — один <see cref="ShaderMaterial"/> с нашим шейдером из
/// <c>res://assets/shaders/materials/</c>: слои считаются в одном проходе, поэтому Compatibility/ANGLE
/// и LowSpec/H700 не платят за второй blend-проход, который был бы у классического Serious Engine.
/// </para>
/// <para>
/// Detail модулирует базу (<c>DST_COLOR * SRC_COLOR</c>), MultiLayer — alpha-mix по альфе второго слоя.
/// Тайлинг клампится в <see cref="MinTiling"/>…<see cref="MaxTiling"/>, чтобы процедурные текстуры
/// не превращались в шум из-за нулевого или гигантского UV-масштаба.
/// </para>
/// <para>
/// Детерминизм: методы только собирают материал из явно переданных параметров (без сидов, времени и
/// случайности), поэтому один и тот же вызов на клиенте и сервере даёт одинаковый визуал.
/// </para>
/// </remarks>
public static partial class MaterialPresets
{
    /// <summary>Минимальный тайлинг UV слоя: меньше — текстура «размазывается» на всю поверхность.</summary>
    public const float MinTiling = 0.01f;

    /// <summary>Максимальный тайлинг UV слоя: больше — деталь вырождается в шум и мерцает на 640×480.</summary>
    public const float MaxTiling = 64.0f;

    /// <summary>Имя шейдера Detail (без пути и расширения).</summary>
    public const string DetailShaderName = "detail";

    /// <summary>Имя шейдера MultiLayer (без пути и расширения).</summary>
    public const string MultiLayerShaderName = "multilayer";

    /// <summary>
    /// Зажимает тайлинг UV слоя в допустимый диапазон <see cref="MinTiling"/>…<see cref="MaxTiling"/>.
    /// </summary>
    /// <param name="tiling">Желаемый тайлинг (1 — без масштабирования).</param>
    /// <returns>Тайлинг, безопасный для шейдера.</returns>
    public static float ClampTiling(float tiling)
    {
        return Mathf.Clamp(tiling, MinTiling, MaxTiling);
    }

    /// <summary>
    /// Собирает Detail-материал: база плюс мелкая деталь с UV * <paramref name="tiling"/>,
    /// цвет = <c>base.rgb * (detail.rgb * 2)</c> (аналог <c>DST_COLOR * SRC_COLOR</c>).
    /// </summary>
    /// <param name="baseTexture">Текстура базы; <c>null</c> оставляет белый сэмплер по умолчанию.</param>
    /// <param name="detailTexture">Детальная текстура; <c>null</c> оставляет белую.</param>
    /// <param name="baseColor">Тинт базы.</param>
    /// <param name="detailColor">Тинт детали (обычно нейтральный).</param>
    /// <param name="tiling">Тайлинг UV детали, клампится в <see cref="MinTiling"/>…<see cref="MaxTiling"/>.</param>
    /// <param name="doubleSided">Рисовать обе стороны (иначе изнанка отбрасывается в шейдере).</param>
    /// <param name="fullBright">Без расчёта света: цвет уходит в эмиссию.</param>
    /// <param name="overbright">Множитель яркости 1…2 (PS1 overbright).</param>
    /// <returns>Материал с назначенным шейдером Detail.</returns>
    public static ShaderMaterial Detail(
        Texture2D? baseTexture,
        Texture2D? detailTexture,
        Color baseColor,
        Color detailColor,
        float tiling,
        bool doubleSided = false,
        bool fullBright = false,
        float overbright = 1.0f)
    {
        ShaderMaterial material = LoadShaderMaterial(DetailShaderName);

        SetTextureParameter(material, BaseTextureParam, baseTexture);
        SetTextureParameter(material, DetailTextureParam, detailTexture);
        material.SetShaderParameter(BaseColorParam, baseColor);
        material.SetShaderParameter(DetailColorParam, detailColor);
        material.SetShaderParameter(DetailTilingParam, ClampTiling(tiling));

        SetDoubleSided(material, doubleSided);
        SetFullBright(material, fullBright);
        SetOverbright(material, overbright);

        return material;
    }

    /// <summary>
    /// Собирает MultiLayer-материал: база с UV * <paramref name="baseTiling"/> и второй слой с
    /// UV * <paramref name="layerTiling"/>, итог — <c>mix(base, layer, layer.a)</c>.
    /// </summary>
    /// <param name="baseTexture">Текстура базы; <c>null</c> оставляет белый сэмплер по умолчанию.</param>
    /// <param name="layerTexture">Текстура второго слоя; её альфа задаёт силу наложения.</param>
    /// <param name="baseColor">Тинт базового слоя.</param>
    /// <param name="layerColor">Тинт второго слоя.</param>
    /// <param name="baseTiling">Тайлинг UV базы, клампится в <see cref="MinTiling"/>…<see cref="MaxTiling"/>.</param>
    /// <param name="layerTiling">Тайлинг UV второго слоя, клампится так же.</param>
    /// <param name="doubleSided">Рисовать обе стороны (иначе изнанка отбрасывается в шейдере).</param>
    /// <param name="fullBright">Без расчёта света: цвет уходит в эмиссию.</param>
    /// <param name="overbright">Множитель яркости 1…2 (PS1 overbright).</param>
    /// <returns>Материал с назначенным шейдером MultiLayer.</returns>
    public static ShaderMaterial MultiLayer(
        Texture2D? baseTexture,
        Texture2D? layerTexture,
        Color baseColor,
        Color layerColor,
        float baseTiling,
        float layerTiling,
        bool doubleSided = false,
        bool fullBright = false,
        float overbright = 1.0f)
    {
        ShaderMaterial material = LoadShaderMaterial(MultiLayerShaderName);

        SetTextureParameter(material, BaseTextureParam, baseTexture);
        SetTextureParameter(material, DetailTextureParam, layerTexture);
        material.SetShaderParameter(BaseColorParam, baseColor);
        material.SetShaderParameter(DetailColorParam, layerColor);
        material.SetShaderParameter(BaseTilingParam, ClampTiling(baseTiling));
        material.SetShaderParameter(DetailTilingParam, ClampTiling(layerTiling));

        SetDoubleSided(material, doubleSided);
        SetFullBright(material, fullBright);
        SetOverbright(material, overbright);

        return material;
    }

    /// <summary>
    /// Назначает текстуру в uniform только если она передана: <c>null</c> оставляет дефолт шейдера,
    /// чтобы материал оставался валидным (важно для процедурных текстур, которые появляются позже).
    /// </summary>
    /// <param name="material">Собираемый материал.</param>
    /// <param name="parameter">Имя uniform-текстуры.</param>
    /// <param name="texture">Текстура или <c>null</c>.</param>
    private static void SetTextureParameter(ShaderMaterial material, string parameter, Texture2D? texture)
    {
        if (texture is not null)
        {
            material.SetShaderParameter(parameter, texture);
        }
    }
}