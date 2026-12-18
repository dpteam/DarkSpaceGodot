namespace DarkSpace.Core.Rendering.ShaderPresets;

/// <summary>
/// Границы числовых параметров пресетов. Значения совпадают с проверками в шейдерах и
/// в <c>MaterialPresets</c>, поэтому вынесены в одно место.
/// </summary>
public static class ShaderPresetLimits
{
    /// <summary>Минимальный тайлинг UV (0.01 — текстура растянута в 100 раз).</summary>
    public const float TilingMin = 0.01f;

    /// <summary>Максимальный тайлинг UV (64 — мелкая «рябь» без потери стабильности UV).</summary>
    public const float TilingMax = 64f;

    /// <summary>Минимальная амплитуда вершинного смещения.</summary>
    public const float AmplitudeMin = 0f;

    /// <summary>Максимальная амплитуда вершинного смещения: выше 0.75 ломается коллизия.</summary>
    public const float AmplitudeMax = 0.75f;

    /// <summary>Минимальная плотность волн LavaDisplace.</summary>
    public const float RipplesMin = 0.5f;

    /// <summary>Максимальная плотность волн LavaDisplace (выше — алиасинг на LowSpec).</summary>
    public const float RipplesMax = 64f;

    /// <summary>Минимальная скорость волн LavaDisplace (0 — «замёрзшая» лава).</summary>
    public const float FrequencyMin = 0f;

    /// <summary>Максимальная скорость волн LavaDisplace.</summary>
    public const float FrequencyMax = 16f;

    /// <summary>Минимальный множитель переяркости (обычная яркость).</summary>
    public const float OverbrightMin = 1f;

    /// <summary>Максимальный множитель переяркости (PS1 overbright).</summary>
    public const float OverbrightMax = 2f;

    /// <summary>Максимальная яркость компонента цвета (эмиссия может быть ярче единицы).</summary>
    public const float ColorMax = 4f;
}