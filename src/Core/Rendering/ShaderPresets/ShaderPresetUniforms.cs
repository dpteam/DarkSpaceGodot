using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Rendering.ShaderPresets;

/// <summary>
/// Имена uniform'ов шейдеров материалов — единственный источник истины для ядра.
/// </summary>
/// <remarks>
/// <para>
/// Зеркало констант <c>DarkSpace.UI.Rendering.MaterialPresets</c>: ядро не может ссылаться на
/// Godot-слой, поэтому строки продублированы здесь, а не импортированы. Менять имена можно только
/// одновременно в обоих местах — иначе материалы молча потеряют параметр.
/// </para>
/// <para>
/// Все имена — snake_case, как в GLSL/Godot shader language.
/// </para>
/// </remarks>
public static class ShaderPresetUniforms
{
    /// <summary>Основная текстура/альбедо.</summary>
    public const string BaseTexture = "base_texture";

    /// <summary>Текстура второго слоя (Detail/MultiLayer).</summary>
    public const string DetailTexture = "detail_texture";

    /// <summary>Цвет/тинт основного слоя.</summary>
    public const string BaseColor = "base_color";

    /// <summary>Цвет второго слоя.</summary>
    public const string DetailColor = "detail_color";

    /// <summary>Тайлинг UV второго слоя.</summary>
    public const string DetailTiling = "detail_tiling";

    /// <summary>Тайлинг UV основного слоя (MultiLayer).</summary>
    public const string BaseTiling = "base_tiling";

    /// <summary>Текстура фейкового отражения.</summary>
    public const string ReflectionTexture = "reflection_texture";

    /// <summary>Цвет/сила отражения.</summary>
    public const string ReflectionColor = "reflection_color";

    /// <summary>Текстура блика.</summary>
    public const string SpecularTexture = "specular_texture";

    /// <summary>Цвет/сила блика.</summary>
    public const string SpecularColor = "specular_color";

    /// <summary>Амплитуда вершинного смещения (LavaDisplace, 0…0.75).</summary>
    public const string Amplitude = "amplitude";

    /// <summary>Плотность волн вершинного смещения.</summary>
    public const string Ripples = "ripples";

    /// <summary>Скорость волн вершинного смещения.</summary>
    public const string Frequency = "frequency";

    /// <summary>Игровое время в секундах (детерминированная анимация).</summary>
    public const string TimeSeconds = "time_seconds";

    /// <summary>Цвет свечения/эмиссии (Add, full bright).</summary>
    public const string EmissionColor = "emission_color";

    /// <summary>Флаг двусторонней отрисовки.</summary>
    public const string DoubleSided = "double_sided";

    /// <summary>Флаг «без расчёта света».</summary>
    public const string FullBright = "full_bright";

    /// <summary>Множитель переяркости (1…2).</summary>
    public const string Overbright = "overbright";

    /// <summary>Имена текстурных слотов.</summary>
    public static readonly IReadOnlySet<string> TextureNames = new HashSet<string>(StringComparer.Ordinal)
    {
        BaseTexture,
        DetailTexture,
        ReflectionTexture,
        SpecularTexture,
    };

    /// <summary>Имена цветовых слотов.</summary>
    public static readonly IReadOnlySet<string> ColorNames = new HashSet<string>(StringComparer.Ordinal)
    {
        BaseColor,
        DetailColor,
        EmissionColor,
        ReflectionColor,
        SpecularColor,
    };

    /// <summary>Имена float-слотов.</summary>
    public static readonly IReadOnlySet<string> FloatNames = new HashSet<string>(StringComparer.Ordinal)
    {
        DetailTiling,
        BaseTiling,
        Amplitude,
        Ripples,
        Frequency,
    };

    /// <summary>Имена флагов (задаются полями <see cref="ShaderPresetDefinition"/>, не слотами).</summary>
    public static readonly IReadOnlySet<string> FlagNames = new HashSet<string>(StringComparer.Ordinal)
    {
        DoubleSided,
        FullBright,
        Overbright,
    };

    /// <summary>Все имена uniform'ов, которые вправе использовать пресет.</summary>
    public static readonly IReadOnlySet<string> All = BuildAll();

    /// <summary>Тайлинг-слоты, для которых действует общий диапазон 0.01…64.</summary>
    public static readonly IReadOnlySet<string> TilingNames = new HashSet<string>(StringComparer.Ordinal)
    {
        DetailTiling,
        BaseTiling,
    };

    private static HashSet<string> BuildAll()
    {
        var all = new HashSet<string>(StringComparer.Ordinal);
        foreach (string name in TextureNames)
        {
            all.Add(name);
        }

        foreach (string name in ColorNames)
        {
            all.Add(name);
        }

        foreach (string name in FloatNames)
        {
            all.Add(name);
        }

        foreach (string name in FlagNames)
        {
            all.Add(name);
        }

        return all;
    }
}