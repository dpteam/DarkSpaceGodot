using Godot;

namespace DarkSpace.UI.Rendering;

/// <summary>
/// Пресеты Serious Engine «Specular», «Reflection», «ReflectionAndSpecular» и их двусторонние
/// (<c>_DS</c>) варианты: фейковый блик Блинна-Фонга и фейковое сферическое отражение
/// поверх базового слоя.
/// </summary>
/// <remarks>
/// <para>
/// Реальных источников света, кубмапов, <c>SCREEN_TEXTURE</c> и <c>DEPTH_TEXTURE</c> нет:
/// блик считается от нормали/вида/направления света, отражение — эквиректангулярной выборкой
/// <c>reflection_texture</c> по вектору отражения. Это осознанный бюджет под Compatibility/ANGLE
/// и LowSpec/H700: слой стоит один <c>pow</c> и максимум одну выборку текстуры.
/// </para>
/// <para>
/// Оба эффекта уходят в <c>EMISSION</c> и зажимаются в 0…1, поэтому PS1-палитра не раздувается.
/// Слои не меняют блендинг и не пишут глубину: это надстройка над opaque-базой, а не отдельный
/// проход рендера. Все методы — чистые фабрики/сеттеры без RNG, времени и состояния мира,
/// поэтому материалы одинаковы от запуска к запуску (бесшовный мир: материалы стримятся
/// по сиду вместе с чанками и не зависят от порядка подгрузки).
/// </para>
/// </remarks>
public static partial class MaterialPresets
{
    /// <summary>Ширина/резкость блика (Blinn-Phong exponent).</summary>
    public const string SpecularPowerParam = "specular_power";

    /// <summary>Мировое направление света для фейкового блика.</summary>
    public const string SpecularLightDirectionParam = "light_direction";

    /// <summary>Вес Френеля у отражения: 0 — постоянный, 1 — только скользящие углы.</summary>
    public const string ReflectionFresnelParam = "reflection_fresnel";

    /// <summary>Качество слоя отражения: 0 — выключен, 1 — без Френеля, 2 — с Френелем.</summary>
    public const string ReflectionQualityParam = "reflection_quality";

    /// <summary>Флаг LowSpec для слоёв блика/отражения (экономит выборки текстур).</summary>
    public const string SurfaceLowSpecParam = "low_spec";

    /// <summary>Минимальная ширина блика (совпадает с <c>hint_range</c> шейдера).</summary>
    public const float MinSpecularPower = 1.0f;

    /// <summary>Максимальная ширина блика (совпадает с <c>hint_range</c> шейдера).</summary>
    public const float MaxSpecularPower = 256.0f;

    /// <summary>Минимальное качество отражения (слой выключен).</summary>
    public const int MinReflectionQuality = 0;

    /// <summary>Максимальное качество отражения (слой с Френелем).</summary>
    public const int MaxReflectionQuality = 2;

    /// <summary>Ширина блика по умолчанию.</summary>
    public const float DefaultSpecularPower = 32.0f;

    /// <summary>Качество отражения по умолчанию (2 — с Френелем).</summary>
    public const int DefaultReflectionQuality = 2;

    /// <summary>Вес Френеля по умолчанию: половина между постоянным и скользящим отражением.</summary>
    public const float DefaultReflectionFresnel = 0.5f;

    /// <summary>Цвет блика по умолчанию: холодный белый, сила 0.75 в альфе.</summary>
    public static readonly Color DefaultSpecularColor = new(0.85f, 0.90f, 1.0f, 0.75f);

    /// <summary>Цвет отражения по умолчанию: небесный тинт, отражательная способность 0.35.</summary>
    public static readonly Color DefaultReflectionColor = new(0.70f, 0.82f, 1.0f, 0.35f);

    /// <summary>Направление света по умолчанию (нормализуется уже в шейдере).</summary>
    public static readonly Vector3 DefaultSpecularLightDirection = new(0.35f, 0.80f, 0.45f);

    /// <summary>Собирает материал <c>specular</c>: opaque-база + фейковый блик.</summary>
    /// <param name="baseTexture">Базовая текстура; <c>null</c> — белая (виден только тинт).</param>
    /// <param name="specularTexture">Маска блика (rgb тонирует, альфа маскирует) или <c>null</c>.</param>
    /// <param name="baseColor">Тинт базы; <c>null</c> — белый.</param>
    /// <param name="specularColor">Тинт/сила блика (сила в альфе); <c>null</c> — значение по умолчанию.</param>
    /// <param name="specularPower">Ширина блика, зажимается в 1…256.</param>
    /// <param name="fullBright">Не считать свет (текстура уходит в эмиссию).</param>
    /// <param name="overbright">Множитель переяркости PS1, зажимается в 1…2.</param>
    /// <returns>Новый <see cref="ShaderMaterial"/>; при отсутствии шейдера — пустой материал.</returns>
    public static ShaderMaterial Specular(
        Texture2D? baseTexture = null,
        Texture2D? specularTexture = null,
        Color? baseColor = null,
        Color? specularColor = null,
        float specularPower = DefaultSpecularPower,
        bool fullBright = false,
        float overbright = 1.0f)
    {
        return CreateSpecularMaterial(
            "specular",
            baseTexture,
            specularTexture,
            baseColor,
            specularColor,
            specularPower,
            doubleSided: false,
            fullBright,
            overbright);
    }

    /// <summary>Собирает двусторонний материал <c>specular_ds</c> (тот же блик с двух сторон).</summary>
    /// <param name="baseTexture">Базовая текстура; <c>null</c> — белая.</param>
    /// <param name="specularTexture">Маска блика или <c>null</c>.</param>
    /// <param name="baseColor">Тинт базы; <c>null</c> — белый.</param>
    /// <param name="specularColor">Тинт/сила блика; <c>null</c> — значение по умолчанию.</param>
    /// <param name="specularPower">Ширина блика, зажимается в 1…256.</param>
    /// <param name="fullBright">Не считать свет (текстура уходит в эмиссию).</param>
    /// <param name="overbright">Множитель переяркости PS1, зажимается в 1…2.</param>
    /// <returns>Новый двусторонний <see cref="ShaderMaterial"/>.</returns>
    public static ShaderMaterial SpecularDoubleSided(
        Texture2D? baseTexture = null,
        Texture2D? specularTexture = null,
        Color? baseColor = null,
        Color? specularColor = null,
        float specularPower = DefaultSpecularPower,
        bool fullBright = false,
        float overbright = 1.0f)
    {
        return CreateSpecularMaterial(
            "specular_ds",
            baseTexture,
            specularTexture,
            baseColor,
            specularColor,
            specularPower,
            doubleSided: true,
            fullBright,
            overbright);
    }

    /// <summary>Собирает материал <c>reflection</c>: opaque-база + фейковое отражение.</summary>
    /// <param name="baseTexture">Базовая текстура; <c>null</c> — белая (виден только тинт).</param>
    /// <param name="reflectionTexture">Карта отражения (equirect) или <c>null</c> — процедурный градиент.</param>
    /// <param name="baseColor">Тинт базы; <c>null</c> — белый.</param>
    /// <param name="reflectionColor">Тинт/сила отражения (сила в альфе); <c>null</c> — по умолчанию.</param>
    /// <param name="reflectionQuality">0 — слой выключен, 1 — без Френеля, 2 — с Френелем.</param>
    /// <param name="fresnel">Вес Френеля 0…1 (только при качестве 2).</param>
    /// <param name="fullBright">Не считать свет (текстура уходит в эмиссию).</param>
    /// <param name="overbright">Множитель переяркости PS1, зажимается в 1…2.</param>
    /// <returns>Новый <see cref="ShaderMaterial"/>; при отсутствии шейдера — пустой материал.</returns>
    public static ShaderMaterial Reflection(
        Texture2D? baseTexture = null,
        Texture2D? reflectionTexture = null,
        Color? baseColor = null,
        Color? reflectionColor = null,
        int reflectionQuality = DefaultReflectionQuality,
        float fresnel = DefaultReflectionFresnel,
        bool fullBright = false,
        float overbright = 1.0f)
    {
        return CreateReflectionMaterial(
            "reflection",
            baseTexture,
            reflectionTexture,
            baseColor,
            reflectionColor,
            reflectionQuality,
            fresnel,
            doubleSided: false,
            fullBright,
            overbright);
    }

    /// <summary>Собирает двусторонний материал <c>reflection_ds</c>.</summary>
    /// <param name="baseTexture">Базовая текстура; <c>null</c> — белая.</param>
    /// <param name="reflectionTexture">Карта отражения или <c>null</c> — процедурный градиент.</param>
    /// <param name="baseColor">Тинт базы; <c>null</c> — белый.</param>
    /// <param name="reflectionColor">Тинт/сила отражения; <c>null</c> — по умолчанию.</param>
    /// <param name="reflectionQuality">0 — слой выключен, 1 — без Френеля, 2 — с Френелем.</param>
    /// <param name="fresnel">Вес Френеля 0…1.</param>
    /// <param name="fullBright">Не считать свет (текстура уходит в эмиссию).</param>
    /// <param name="overbright">Множитель переяркости PS1, зажимается в 1…2.</param>
    /// <returns>Новый двусторонний <see cref="ShaderMaterial"/>.</returns>
    public static ShaderMaterial ReflectionDoubleSided(
        Texture2D? baseTexture = null,
        Texture2D? reflectionTexture = null,
        Color? baseColor = null,
        Color? reflectionColor = null,
        int reflectionQuality = DefaultReflectionQuality,
        float fresnel = DefaultReflectionFresnel,
        bool fullBright = false,
        float overbright = 1.0f)
    {
        return CreateReflectionMaterial(
            "reflection_ds",
            baseTexture,
            reflectionTexture,
            baseColor,
            reflectionColor,
            reflectionQuality,
            fresnel,
            doubleSided: true,
            fullBright,
            overbright);
    }

    /// <summary>Собирает материал <c>reflection_specular</c>: база + блик + отражение.</summary>
    /// <param name="baseTexture">Базовая текстура; <c>null</c> — белая (виден только тинт).</param>
    /// <param name="reflectionTexture">Карта отражения или <c>null</c> — процедурный градиент.</param>
    /// <param name="specularTexture">Маска блика или <c>null</c>.</param>
    /// <param name="baseColor">Тинт базы; <c>null</c> — белый.</param>
    /// <param name="specularColor">Тинт/сила блика; <c>null</c> — по умолчанию.</param>
    /// <param name="reflectionColor">Тинт/сила отражения; <c>null</c> — по умолчанию.</param>
    /// <param name="specularPower">Ширина блика, зажимается в 1…256.</param>
    /// <param name="reflectionQuality">0 — слой отражения выключен, 1 — без Френеля, 2 — с Френелем.</param>
    /// <param name="fresnel">Вес Френеля 0…1.</param>
    /// <param name="fullBright">Не считать свет (текстура уходит в эмиссию).</param>
    /// <param name="overbright">Множитель переяркости PS1, зажимается в 1…2.</param>
    /// <returns>Новый <see cref="ShaderMaterial"/>; при отсутствии шейдера — пустой материал.</returns>
    public static ShaderMaterial ReflectionAndSpecular(
        Texture2D? baseTexture = null,
        Texture2D? reflectionTexture = null,
        Texture2D? specularTexture = null,
        Color? baseColor = null,
        Color? specularColor = null,
        Color? reflectionColor = null,
        float specularPower = DefaultSpecularPower,
        int reflectionQuality = DefaultReflectionQuality,
        float fresnel = DefaultReflectionFresnel,
        bool fullBright = false,
        float overbright = 1.0f)
    {
        return CreateReflectionSpecularMaterial(
            "reflection_specular",
            baseTexture,
            reflectionTexture,
            specularTexture,
            baseColor,
            specularColor,
            reflectionColor,
            specularPower,
            reflectionQuality,
            fresnel,
            doubleSided: false,
            fullBright,
            overbright);
    }

    /// <summary>Собирает двусторонний материал <c>reflection_specular_ds</c>.</summary>
    /// <param name="baseTexture">Базовая текстура; <c>null</c> — белая.</param>
    /// <param name="reflectionTexture">Карта отражения или <c>null</c> — процедурный градиент.</param>
    /// <param name="specularTexture">Маска блика или <c>null</c>.</param>
    /// <param name="baseColor">Тинт базы; <c>null</c> — белый.</param>
    /// <param name="specularColor">Тинт/сила блика; <c>null</c> — по умолчанию.</param>
    /// <param name="reflectionColor">Тинт/сила отражения; <c>null</c> — по умолчанию.</param>
    /// <param name="specularPower">Ширина блика, зажимается в 1…256.</param>
    /// <param name="reflectionQuality">0 — слой отражения выключен, 1 — без Френеля, 2 — с Френелем.</param>
    /// <param name="fresnel">Вес Френеля 0…1.</param>
    /// <param name="fullBright">Не считать свет (текстура уходит в эмиссию).</param>
    /// <param name="overbright">Множитель переяркости PS1, зажимается в 1…2.</param>
    /// <returns>Новый двусторонний <see cref="ShaderMaterial"/>.</returns>
    public static ShaderMaterial ReflectionAndSpecularDoubleSided(
        Texture2D? baseTexture = null,
        Texture2D? reflectionTexture = null,
        Texture2D? specularTexture = null,
        Color? baseColor = null,
        Color? specularColor = null,
        Color? reflectionColor = null,
        float specularPower = DefaultSpecularPower,
        int reflectionQuality = DefaultReflectionQuality,
        float fresnel = DefaultReflectionFresnel,
        bool fullBright = false,
        float overbright = 1.0f)
    {
        return CreateReflectionSpecularMaterial(
            "reflection_specular_ds",
            baseTexture,
            reflectionTexture,
            specularTexture,
            baseColor,
            specularColor,
            reflectionColor,
            specularPower,
            reflectionQuality,
            fresnel,
            doubleSided: true,
            fullBright,
            overbright);
    }

    /// <summary>Ставит ширину блика (Blinn-Phong exponent), зажимая её в 1…256.</summary>
    /// <param name="material">Материал пресета (для не-шейдерных материалов — no-op).</param>
    /// <param name="power">Желаемая ширина блика.</param>
    public static void SetSpecularPower(Material material, float power)
    {
        if (material is ShaderMaterial shaderMaterial)
        {
            float clamped = Mathf.Clamp(power, MinSpecularPower, MaxSpecularPower);
            shaderMaterial.SetShaderParameter(SpecularPowerParam, clamped);
        }
    }

    /// <summary>Ставит цвет блика: rgb — тинт, альфа — сила (0 гасит блик).</summary>
    /// <param name="material">Материал пресета (для не-шейдерных материалов — no-op).</param>
    /// <param name="color">Цвет блика.</param>
    public static void SetSpecularColor(Material material, Color color)
    {
        if (material is ShaderMaterial shaderMaterial)
        {
            shaderMaterial.SetShaderParameter(SpecularColorParam, color);
        }
    }

    /// <summary>Ставит мировое направление света для фейкового блика.</summary>
    /// <param name="material">Материал пресета (для не-шейдерных материалов — no-op).</param>
    /// <param name="direction">Направление; нулевой вектор заменяется значением по умолчанию.</param>
    public static void SetSpecularLightDirection(Material material, Vector3 direction)
    {
        if (material is not ShaderMaterial shaderMaterial)
        {
            return;
        }

        // Нулевое направление дало бы NaN в normalize внутри шейдера.
        Vector3 safe = direction.LengthSquared() > 0.0f ? direction.Normalized() : DefaultSpecularLightDirection;
        shaderMaterial.SetShaderParameter(SpecularLightDirectionParam, safe);
    }

    /// <summary>Ставит цвет отражения: rgb — тинт, альфа — отражательная способность.</summary>
    /// <param name="material">Материал пресета (для не-шейдерных материалов — no-op).</param>
    /// <param name="color">Цвет/сила отражения.</param>
    public static void SetReflectionColor(Material material, Color color)
    {
        if (material is ShaderMaterial shaderMaterial)
        {
            shaderMaterial.SetShaderParameter(ReflectionColorParam, color);
        }
    }

    /// <summary>Ставит вес Френеля у отражения (0 — постоянный, 1 — только скользящие углы).</summary>
    /// <param name="material">Материал пресета (для не-шейдерных материалов — no-op).</param>
    /// <param name="fresnel">Вес, зажимается в 0…1.</param>
    public static void SetReflectionFresnel(Material material, float fresnel)
    {
        if (material is ShaderMaterial shaderMaterial)
        {
            shaderMaterial.SetShaderParameter(ReflectionFresnelParam, Mathf.Clamp(fresnel, 0.0f, 1.0f));
        }
    }

    /// <summary>Ставит качество слоя отражения: 0 — выключен, 1 — без Френеля, 2 — с Френелем.</summary>
    /// <param name="material">Материал пресета (для не-шейдерных материалов — no-op).</param>
    /// <param name="quality">Качество, зажимается в 0…2.</param>
    public static void SetReflectionQuality(Material material, int quality)
    {
        if (material is ShaderMaterial shaderMaterial)
        {
            int clamped = Mathf.Clamp(quality, MinReflectionQuality, MaxReflectionQuality);
            shaderMaterial.SetShaderParameter(ReflectionQualityParam, clamped);
        }
    }

    /// <summary>Включает/выключает LowSpec-бюджет слоёв (маска блика не выбирается).</summary>
    /// <param name="material">Материал пресета (для не-шейдерных материалов — no-op).</param>
    /// <param name="lowSpec">Экономить выборки текстуры.</param>
    public static void SetSurfaceLowSpec(Material material, bool lowSpec)
    {
        if (material is ShaderMaterial shaderMaterial)
        {
            shaderMaterial.SetShaderParameter(SurfaceLowSpecParam, lowSpec);
        }
    }

    private static ShaderMaterial CreateSpecularMaterial(
        string shaderName,
        Texture2D? baseTexture,
        Texture2D? specularTexture,
        Color? baseColor,
        Color? specularColor,
        float specularPower,
        bool doubleSided,
        bool fullBright,
        float overbright)
    {
        ShaderMaterial material = LoadShaderMaterial(shaderName);
        ApplySurfaceParameters(material, baseTexture, baseColor, doubleSided, fullBright, overbright);
        if (specularTexture is not null)
        {
            material.SetShaderParameter(SpecularTextureParam, specularTexture);
        }

        SetSpecularColor(material, specularColor ?? DefaultSpecularColor);
        SetSpecularPower(material, specularPower);
        SetSpecularLightDirection(material, DefaultSpecularLightDirection);
        return material;
    }

    private static ShaderMaterial CreateReflectionMaterial(
        string shaderName,
        Texture2D? baseTexture,
        Texture2D? reflectionTexture,
        Color? baseColor,
        Color? reflectionColor,
        int reflectionQuality,
        float fresnel,
        bool doubleSided,
        bool fullBright,
        float overbright)
    {
        ShaderMaterial material = LoadShaderMaterial(shaderName);
        ApplySurfaceParameters(material, baseTexture, baseColor, doubleSided, fullBright, overbright);
        if (reflectionTexture is not null)
        {
            material.SetShaderParameter(ReflectionTextureParam, reflectionTexture);
        }

        SetReflectionColor(material, reflectionColor ?? DefaultReflectionColor);
        SetReflectionFresnel(material, fresnel);
        SetReflectionQuality(material, reflectionQuality);
        return material;
    }

    private static ShaderMaterial CreateReflectionSpecularMaterial(
        string shaderName,
        Texture2D? baseTexture,
        Texture2D? reflectionTexture,
        Texture2D? specularTexture,
        Color? baseColor,
        Color? specularColor,
        Color? reflectionColor,
        float specularPower,
        int reflectionQuality,
        float fresnel,
        bool doubleSided,
        bool fullBright,
        float overbright)
    {
        ShaderMaterial material = LoadShaderMaterial(shaderName);
        ApplySurfaceParameters(material, baseTexture, baseColor, doubleSided, fullBright, overbright);
        if (specularTexture is not null)
        {
            material.SetShaderParameter(SpecularTextureParam, specularTexture);
        }

        if (reflectionTexture is not null)
        {
            material.SetShaderParameter(ReflectionTextureParam, reflectionTexture);
        }

        SetSpecularColor(material, specularColor ?? DefaultSpecularColor);
        SetSpecularPower(material, specularPower);
        SetSpecularLightDirection(material, DefaultSpecularLightDirection);
        SetReflectionColor(material, reflectionColor ?? DefaultReflectionColor);
        SetReflectionFresnel(material, fresnel);
        SetReflectionQuality(material, reflectionQuality);
        return material;
    }

    /// <summary>Общие параметры всех пресетов семьи: база, тинт, стороны, яркость.</summary>
    private static void ApplySurfaceParameters(
        ShaderMaterial material,
        Texture2D? baseTexture,
        Color? baseColor,
        bool doubleSided,
        bool fullBright,
        float overbright)
    {
        if (baseTexture is not null)
        {
            material.SetShaderParameter(BaseTextureParam, baseTexture);
        }

        material.SetShaderParameter(BaseColorParam, baseColor ?? Colors.White);
        SetDoubleSided(material, doubleSided);
        SetFullBright(material, fullBright);
        SetOverbright(material, overbright);
    }
}