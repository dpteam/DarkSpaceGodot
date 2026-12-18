using Godot;

namespace DarkSpace.UI.Rendering;

/// <summary>
/// Пресет <c>LavaDisplace</c>: лава/магма с вершинным смещением вдоль нормали и
/// detail-слоем трещин поверх основы.
/// </summary>
/// <remarks>
/// <para>
/// Семантика Serious Engine: как Base (opaque/alpha-scissor, cull back) плюс вершинная
/// волна <c>sin((y + t·frequency)·ripples)·amplitude</c>. Вторая текстура модулирует
/// основу (UV × <c>detail_tiling</c>), full bright уводит цвет в эмиссию.
/// </para>
/// <para>
/// Детерминизм: анимация управляется <c>time_seconds</c> из симуляции, а не кадрами
/// рендера; <c>TIME</c> в шейдере — только fallback для меню/редактора. LowSpec-путь —
/// <c>amplitude = 0</c> (смещение физически не считается, материал статичен).
/// </para>
/// </remarks>
public static partial class MaterialPresets
{
    /// <summary>Имя шейдера пресета (см. <c>assets/shaders/materials/lava_displace.gdshader</c>).</summary>
    public const string LavaDisplaceShaderName = "lava_displace";

    /// <summary>Верхняя граница амплитуды смещения: выше поверхность ломает коллизию и LOD.</summary>
    public const float MaxLavaAmplitude = 0.75f;

    /// <summary>Амплитуда по умолчанию — заметная волна без «взрыва» геометрии.</summary>
    public const float DefaultLavaAmplitude = 0.25f;

    /// <summary>Плотность волн по умолчанию (сколько гребней на единицу высоты).</summary>
    public const float DefaultLavaRipples = 8.0f;

    /// <summary>Скорость волн по умолчанию (единиц игрового времени в секунду).</summary>
    public const float DefaultLavaFrequency = 1.5f;

    /// <summary>Тайлинг detail-слоя по умолчанию: трещины мельче основы.</summary>
    public static readonly Vector2 DefaultLavaDetailTiling = new(2.0f, 2.0f);

    /// <summary>Тёплый цвет эмиссии по умолчанию для full-bright лавы.</summary>
    public static readonly Color DefaultLavaEmission = new(1.0f, 0.62f, 0.28f, 1.0f);

    /// <summary>
    /// Собирает материал лавы: основа + detail-слой, вершинная волна и переключатели
    /// Base-семантики (full bright, overbright, двусторонность).
    /// </summary>
    /// <param name="baseTexture">Основная текстура лавы; null — белая (тинт цветом).</param>
    /// <param name="detailTexture">Текстура трещин/корки; null — без модуляции (белая).</param>
    /// <param name="amplitude">Амплитуда смещения вдоль нормали, зажимается в 0…0.75.</param>
    /// <param name="ripples">Плотность волн (сколько гребней на единицу высоты).</param>
    /// <param name="frequency">Скорость волн в единицах игрового времени.</param>
    /// <param name="baseColor">Тинт основы; null — белый.</param>
    /// <param name="detailColor">Тинт detail-слоя; null — белый.</param>
    /// <param name="detailTiling">Тайлинг UV detail-слоя; null — 2×2.</param>
    /// <param name="fullBright">Не считать свет: цвет уходит в эмиссию.</param>
    /// <param name="overbright">Множитель переяркости 1…2.</param>
    /// <param name="doubleSided">Рисовать обе стороны (иначе задние грани отсекаются).</param>
    /// <param name="emissionColor">Цвет эмиссии для full bright; null — тёплый оранжевый.</param>
    /// <returns>Материал с шейдером <c>lava_displace</c>; при отсутствии шейдера — пустой.</returns>
    public static ShaderMaterial LavaDisplace(
        Texture2D? baseTexture,
        Texture2D? detailTexture = null,
        float amplitude = DefaultLavaAmplitude,
        float ripples = DefaultLavaRipples,
        float frequency = DefaultLavaFrequency,
        Color? baseColor = null,
        Color? detailColor = null,
        Vector2? detailTiling = null,
        bool fullBright = false,
        float overbright = 1.0f,
        bool doubleSided = false,
        Color? emissionColor = null)
    {
        ShaderMaterial material = LoadShaderMaterial(LavaDisplaceShaderName);
        if (material.Shader is null)
        {
            return material;
        }

        if (baseTexture is not null)
        {
            material.SetShaderParameter(BaseTextureParam, baseTexture);
        }

        if (detailTexture is not null)
        {
            material.SetShaderParameter(DetailTextureParam, detailTexture);
        }

        material.SetShaderParameter(BaseColorParam, baseColor ?? Colors.White);
        material.SetShaderParameter(DetailColorParam, detailColor ?? Colors.White);
        material.SetShaderParameter(DetailTilingParam, detailTiling ?? DefaultLavaDetailTiling);
        material.SetShaderParameter(EmissionColorParam, emissionColor ?? DefaultLavaEmission);

        // Волна стартует с нуля: время выставит симуляция через SetLavaTime,
        // поэтому в меню/редакторе материал не «прыгает» от TIME до первого тика.
        material.SetShaderParameter(TimeSecondsParam, 0.0f);
        material.SetShaderParameter(RipplesParam, Mathf.Max(0.0f, ripples));
        material.SetShaderParameter(FrequencyParam, Mathf.Max(0.0f, frequency));
        SetLavaAmplitude(material, amplitude);

        SetFullBright(material, fullBright);
        SetOverbright(material, overbright);
        SetDoubleSided(material, doubleSided);
        return material;
    }

    /// <summary>
    /// Выставляет детерминированное игровое время анимации лавы.
    /// </summary>
    /// <param name="material">Материал пресета (обычно из <see cref="LavaDisplace"/>).</param>
    /// <param name="seconds">Секунды игрового времени; отрицательное/NaN/∞ трактуется как 0.</param>
    public static void SetLavaTime(Material material, float seconds)
    {
        if (material is not ShaderMaterial shaderMaterial || shaderMaterial.Shader is null)
        {
            return;
        }

        // 0 — «времени ещё нет»: шейдер сам возьмёт визуальный fallback TIME.
        float time = seconds;
        if (!float.IsFinite(time) || time < 0.0f)
        {
            time = 0.0f;
        }

        shaderMaterial.SetShaderParameter(TimeSecondsParam, time);
    }

    /// <summary>Меняет амплитуду смещения у готового материала (с зажимом 0…0.75).</summary>
    /// <param name="material">Материал пресета.</param>
    /// <param name="amplitude">Желаемая амплитуда; 0 — статичная лава (LowSpec).</param>
    public static void SetLavaAmplitude(Material material, float amplitude)
    {
        if (material is not ShaderMaterial shaderMaterial || shaderMaterial.Shader is null)
        {
            return;
        }

        shaderMaterial.SetShaderParameter(AmplitudeParam, ClampLavaAmplitude(amplitude));
    }

    /// <summary>Зажимает амплитуду смещения в допустимый диапазон 0…0.75 и убирает NaN.</summary>
    /// <param name="amplitude">Исходное значение.</param>
    /// <returns>Безопасная амплитуда для uniform'а и шейдера.</returns>
    public static float ClampLavaAmplitude(float amplitude)
    {
        if (float.IsNaN(amplitude))
        {
            return 0.0f;
        }

        return Mathf.Clamp(amplitude, 0.0f, MaxLavaAmplitude);
    }
}
