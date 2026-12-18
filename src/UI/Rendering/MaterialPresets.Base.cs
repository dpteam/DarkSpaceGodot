using Godot;

namespace DarkSpace.UI.Rendering;

/// <summary>
/// Семейство Base: обычный одиночный слой Serious Engine (<c>BASE_*</c>).
/// </summary>
/// <remarks>
/// <para>
/// Непрозрачный вариант (листва, корпуса, панели, сетки) и прозрачный
/// (<c>BASE_TRANSLUCENT</c> — стекло, дымка, голограммы). Оба есть в двустороннем
/// исполнении (<c>BASE_DOUBLE_SIDED</c>) для плоскостей-«бумаги»: листья, тенты, флаги.
/// </para>
/// <para>
/// Шейдеры: <c>res://assets/shaders/materials/base.gdshader</c>,
/// <c>base_transparent.gdshader</c>, <c>base_ds.gdshader</c>, <c>base_transparent_ds.gdshader</c>.
/// Общие имена uniform'ов и хелперы — в <c>MaterialPresets.cs</c>, здесь только сборка Base-семьи.
/// </para>
/// </remarks>
public static partial class MaterialPresets
{
    /// <summary>Порог alpha-отсечения (листва/сетки). Дополняет общий список uniform'ов.</summary>
    public const string BaseAlphaScissorParam = "alpha_scissor";

    /// <summary>Порог отсечения по умолчанию: половина альфы, как у alpha-scissor в Serious Engine.</summary>
    public const float BaseDefaultAlphaScissor = 0.5f;

    /// <summary>Нижняя граница overbright (обычная яркость).</summary>
    public const float BaseMinOverbright = 1.0f;

    /// <summary>Верхняя граница overbright (PS1-переяркость).</summary>
    public const float BaseMaxOverbright = 2.0f;

    /// <summary>Имя шейдера непрозрачного одиночного слоя.</summary>
    public const string BaseShaderName = "base";

    /// <summary>Имя шейдера прозрачного (alpha blend) одиночного слоя.</summary>
    public const string BaseTransparentShaderName = "base_transparent";

    /// <summary>Имя двустороннего непрозрачного шейдера.</summary>
    public const string BaseDoubleSidedShaderName = "base_ds";

    /// <summary>Имя двустороннего прозрачного шейдера.</summary>
    public const string BaseTransparentDoubleSidedShaderName = "base_transparent_ds";

    /// <summary>Собирает непрозрачный материал Base (Serious Engine <c>BASE_*</c>).</summary>
    /// <param name="texture">Альбедо-текстура; <c>null</c> — белая (плоский цвет из тинта).</param>
    /// <param name="color">Тинт слоя; <c>null</c> — белый.</param>
    /// <param name="doubleSided">Рисовать обе стороны (переключает на <c>base_ds</c>).</param>
    /// <param name="fullBright">Не считать свет: цвет уходит в EMISSION.</param>
    /// <param name="overbright">Множитель переяркости, зажимается в 1…2.</param>
    /// <param name="alphaScissor">Порог alpha-отсечения для листвы/сеток (0…1).</param>
    /// <returns>Готовый материал пресета.</returns>
    public static ShaderMaterial Base(
        Texture2D? texture = null,
        Color? color = null,
        bool doubleSided = false,
        bool fullBright = false,
        float overbright = BaseMinOverbright,
        float alphaScissor = BaseDefaultAlphaScissor)
    {
        return doubleSided
            ? BaseDoubleSided(texture, color, fullBright, overbright, alphaScissor)
            : CreateBaseFamilyMaterial(
                BaseShaderName,
                texture,
                color,
                fullBright,
                overbright,
                alphaScissor,
                doubleSided: false);
    }

    /// <summary>Собирает прозрачный материал Base (Serious Engine <c>BASE_TRANSLUCENT</c>).</summary>
    /// <param name="texture">Альбедо-текстура (альфа — прозрачность); <c>null</c> — белая.</param>
    /// <param name="color">Тинт слоя, альфа тинта тоже учитывается.</param>
    /// <param name="doubleSided">Рисовать обе стороны (переключает на <c>base_transparent_ds</c>).</param>
    /// <param name="fullBright">Не считать свет: цвет уходит в EMISSION.</param>
    /// <param name="overbright">Множитель переяркости, зажимается в 1…2.</param>
    /// <param name="alphaScissor">Порог отсечения до смешивания (0…1).</param>
    /// <returns>Готовый материал пресета.</returns>
    public static ShaderMaterial BaseTransparent(
        Texture2D? texture = null,
        Color? color = null,
        bool doubleSided = false,
        bool fullBright = false,
        float overbright = BaseMinOverbright,
        float alphaScissor = BaseDefaultAlphaScissor)
    {
        return doubleSided
            ? BaseTransparentDoubleSided(texture, color, fullBright, overbright, alphaScissor)
            : CreateBaseFamilyMaterial(
                BaseTransparentShaderName,
                texture,
                color,
                fullBright,
                overbright,
                alphaScissor,
                doubleSided: false);
    }

    /// <summary>Собирает двусторонний непрозрачный материал Base (<c>BASE_DOUBLE_SIDED</c>).</summary>
    /// <param name="texture">Альбедо-текстура; <c>null</c> — белая.</param>
    /// <param name="color">Тинт слоя; <c>null</c> — белый.</param>
    /// <param name="fullBright">Не считать свет: цвет уходит в EMISSION.</param>
    /// <param name="overbright">Множитель переяркости, зажимается в 1…2.</param>
    /// <param name="alphaScissor">Порог alpha-отсечения для листвы/сеток (0…1).</param>
    /// <returns>Готовый материал пресета.</returns>
    public static ShaderMaterial BaseDoubleSided(
        Texture2D? texture = null,
        Color? color = null,
        bool fullBright = false,
        float overbright = BaseMinOverbright,
        float alphaScissor = BaseDefaultAlphaScissor)
    {
        return CreateBaseFamilyMaterial(
            BaseDoubleSidedShaderName,
            texture,
            color,
            fullBright,
            overbright,
            alphaScissor,
            doubleSided: true);
    }

    /// <summary>
    /// Собирает двусторонний прозрачный материал Base (<c>BASE_TRANSLUCENT</c> + double sided).
    /// </summary>
    /// <param name="texture">Альбедо-текстура (альфа — прозрачность); <c>null</c> — белая.</param>
    /// <param name="color">Тинт слоя, альфа тинта тоже учитывается.</param>
    /// <param name="fullBright">Не считать свет: цвет уходит в EMISSION.</param>
    /// <param name="overbright">Множитель переяркости, зажимается в 1…2.</param>
    /// <param name="alphaScissor">Порог отсечения до смешивания (0…1).</param>
    /// <returns>Готовый материал пресета.</returns>
    public static ShaderMaterial BaseTransparentDoubleSided(
        Texture2D? texture = null,
        Color? color = null,
        bool fullBright = false,
        float overbright = BaseMinOverbright,
        float alphaScissor = BaseDefaultAlphaScissor)
    {
        return CreateBaseFamilyMaterial(
            BaseTransparentDoubleSidedShaderName,
            texture,
            color,
            fullBright,
            overbright,
            alphaScissor,
            doubleSided: true);
    }

    /// <summary>Меняет порог alpha-отсечения у собранного Base-материала.</summary>
    /// <param name="material">Материал пресета.</param>
    /// <param name="threshold">Порог 0…1: ниже — пиксель отбрасывается, выше — рисуется целиком.</param>
    public static void SetBaseAlphaScissor(Material? material, float threshold)
    {
        if (material is not ShaderMaterial shaderMaterial)
        {
            return;
        }

        shaderMaterial.SetShaderParameter(
            BaseAlphaScissorParam,
            Mathf.Clamp(threshold, 0.0f, 1.0f));
    }

    /// <summary>Собирает материал Base-семьи: шейдер по имени + общие uniform'ы пресета.</summary>
    /// <param name="shaderName">Имя файла шейдера без пути (см. <c>BaseShaderName</c> и соседей).</param>
    /// <param name="texture">Альбедо-текстура; <c>null</c> — оставляем белую по умолчанию.</param>
    /// <param name="color">Тинт слоя; <c>null</c> — белый.</param>
    /// <param name="fullBright">Полная яркость через EMISSION.</param>
    /// <param name="overbright">Множитель переяркости.</param>
    /// <param name="alphaScissor">Порог alpha-отсечения.</param>
    /// <param name="doubleSided">Материал собран из DS-шейдера: включить флаг обеих сторон.</param>
    /// <returns>Готовый материал пресета.</returns>
    private static ShaderMaterial CreateBaseFamilyMaterial(
        string shaderName,
        Texture2D? texture,
        Color? color,
        bool fullBright,
        float overbright,
        float alphaScissor,
        bool doubleSided)
    {
        ShaderMaterial material = LoadShaderMaterial(shaderName);

        if (texture is not null)
        {
            material.SetShaderParameter(BaseTextureParam, texture);
        }

        material.SetShaderParameter(BaseColorParam, color ?? Colors.White);
        SetFullBright(material, fullBright);
        SetOverbright(material, Mathf.Clamp(overbright, BaseMinOverbright, BaseMaxOverbright));
        material.SetShaderParameter(BaseAlphaScissorParam, Mathf.Clamp(alphaScissor, 0.0f, 1.0f));

        if (doubleSided)
        {
            // DS-шейдер стартует с double_sided = true; фиксируем явно, чтобы материал
            // не зависел от значений по умолчанию в шейдере.
            SetDoubleSided(material, true);
        }

        return material;
    }
}