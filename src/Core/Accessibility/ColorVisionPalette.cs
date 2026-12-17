using System;

namespace DarkSpace.Core.Accessibility;

/// <summary>Режим цветового зрения и контраста для палитры доступности.</summary>
public enum ColorVisionMode
{
    /// <summary>Стандартная палитра без изменений.</summary>
    None = 0,

    /// <summary>Протанопия: коррекция восприятия красного канала (Machado 2009, severity 1.0).</summary>
    Protanopia = 1,

    /// <summary>Дейтеранопия: коррекция восприятия зелёного канала (Machado 2009, severity 1.0).</summary>
    Deuteranopia = 2,

    /// <summary>Тританопия: коррекция восприятия синего канала (Machado 2009, severity 1.0).</summary>
    Tritanopia = 3,

    /// <summary>Высокий контраст: каналы разводятся от середины серого.</summary>
    HighContrast = 4,
}

/// <summary>
/// Детерминированное преобразование палитры: коррекция дальтонизма по матрицам
/// Machado et al. (2009) в линейном RGB, высокий контраст и контраст текста субтитров.
/// </summary>
/// <remarks>
/// Чистые функции без состояния и случайности: одинаковый вход всегда даёт одинаковый выход.
/// Матрицы применяются в линейном свете и сохраняют нейтральные серые цвета (сумма строк матрицы
/// равна единице); каналы результата всегда зажаты в [0; 1].
/// </remarks>
public static class ColorVisionPalette
{
    /// <summary>Множитель высокого контраста вокруг середины серого.</summary>
    public const float HighContrastFactor = 1.6f;

    /// <summary>Максимальный множитель контраста, принимаемый <see cref="ApplyContrast"/>.</summary>
    public const float MaxContrastFactor = 4f;

    /// <summary>Середина серого, вокруг которой разводится контраст.</summary>
    public const float ContrastPivot = 0.5f;

    // Machado, Oliveira, Fernandes (2009), severity 1.0; строки — выходные R/G/B, столбцы — входные R/G/B.
    private static readonly float[] ProtanopiaMatrix =
    {
        0.152286f, 1.052583f, -0.204868f,
        0.114503f, 0.786281f, 0.099216f,
        -0.003882f, -0.048116f, 1.051998f,
    };

    private static readonly float[] DeuteranopiaMatrix =
    {
        0.367322f, 0.860646f, -0.227968f,
        0.280085f, 0.672501f, 0.047413f,
        -0.011820f, 0.042940f, 0.968881f,
    };

    private static readonly float[] TritanopiaMatrix =
    {
        1.255528f, -0.076749f, -0.178779f,
        -0.078411f, 0.930809f, 0.147602f,
        0.004733f, 0.691367f, 0.303900f,
    };

    /// <summary>
    /// Применяет выбранный режим к цвету. Неизвестный режим трактуется как <see cref="ColorVisionMode.None"/>.
    /// </summary>
    /// <param name="color">Исходный цвет (каналы зажимаются в [0; 1]).</param>
    /// <param name="mode">Режим цветового зрения/контраста.</param>
    /// <returns>Преобразованный цвет, каналы в [0; 1].</returns>
    public static RgbColor Apply(RgbColor color, ColorVisionMode mode)
    {
        RgbColor clamped = color.Clamped();
        return mode switch
        {
            ColorVisionMode.Protanopia => ApplyLinearMatrix(clamped, ProtanopiaMatrix),
            ColorVisionMode.Deuteranopia => ApplyLinearMatrix(clamped, DeuteranopiaMatrix),
            ColorVisionMode.Tritanopia => ApplyLinearMatrix(clamped, TritanopiaMatrix),
            ColorVisionMode.HighContrast => ApplyContrast(clamped, HighContrastFactor),
            _ => clamped,
        };
    }

    /// <summary>
    /// Разводит каналы цвета вокруг середины серого: <c>(c - 0.5) * factor + 0.5</c>.
    /// Множитель зажимается в [0; <see cref="MaxContrastFactor"/>]; NaN/∞ трактуются как 1 (без изменений).
    /// </summary>
    /// <param name="color">Исходный цвет.</param>
    /// <param name="factor">Множитель контраста (1 — без изменений, больше 1 — сильнее контраст).</param>
    /// <returns>Цвет с каналами в [0; 1].</returns>
    public static RgbColor ApplyContrast(RgbColor color, float factor)
    {
        RgbColor clamped = color.Clamped();
        float safeFactor = float.IsFinite(factor) ? Math.Clamp(factor, 0f, MaxContrastFactor) : 1f;
        if (safeFactor == 1f)
        {
            // Точное тождество без ошибки округления (c - 0.5) * 1 + 0.5.
            return clamped;
        }

        return new RgbColor(
            ContrastChannel(clamped.R, safeFactor),
            ContrastChannel(clamped.G, safeFactor),
            ContrastChannel(clamped.B, safeFactor)).Clamped();
    }

    private static RgbColor ApplyLinearMatrix(RgbColor color, float[] matrix)
    {
        float r = RgbColor.ToLinear(color.R);
        float g = RgbColor.ToLinear(color.G);
        float b = RgbColor.ToLinear(color.B);
        float outR = (matrix[0] * r) + (matrix[1] * g) + (matrix[2] * b);
        float outG = (matrix[3] * r) + (matrix[4] * g) + (matrix[5] * b);
        float outB = (matrix[6] * r) + (matrix[7] * g) + (matrix[8] * b);
        return new RgbColor(
            RgbColor.FromLinear(outR),
            RgbColor.FromLinear(outG),
            RgbColor.FromLinear(outB)).Clamped();
    }

    private static float ContrastChannel(float channel, float factor)
        => ((channel - ContrastPivot) * factor) + ContrastPivot;
}
