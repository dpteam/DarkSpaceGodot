using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Accessibility;

/// <summary>
/// Справочник доступности: стабильные списки режимов, подписи, множители и образцы палитры для превью.
/// </summary>
public static class AccessibilityCatalog
{
    /// <summary>Множитель размера мелких субтитров.</summary>
    public const float SmallSubtitleScale = 0.85f;

    /// <summary>Множитель размера средних субтитров.</summary>
    public const float MediumSubtitleScale = 1.0f;

    /// <summary>Множитель размера крупных субтитров.</summary>
    public const float LargeSubtitleScale = 1.25f;

    /// <summary>Прозрачность подложки субтитров без фона.</summary>
    public const float NoBackgroundAlpha = 0.0f;

    /// <summary>Прозрачность полупрозрачной подложки субтитров.</summary>
    public const float DimBackgroundAlpha = 0.55f;

    /// <summary>Прозрачность плотной подложки субтитров.</summary>
    public const float SolidBackgroundAlpha = 0.92f;

    /// <summary>Множитель чувствительности ввода для низкого пресета.</summary>
    public const float LowSensitivityMultiplier = 0.75f;

    /// <summary>Множитель чувствительности ввода для обычного пресета.</summary>
    public const float NormalSensitivityMultiplier = 1.0f;

    /// <summary>Множитель чувствительности ввода для высокого пресета.</summary>
    public const float HighSensitivityMultiplier = 1.25f;

    /// <summary>Режимы цветового зрения в стабильном порядке обхода в UI.</summary>
    public static readonly IReadOnlyList<ColorVisionMode> ColorVisionModes = Array.AsReadOnly(new[]
    {
        ColorVisionMode.None,
        ColorVisionMode.Protanopia,
        ColorVisionMode.Deuteranopia,
        ColorVisionMode.Tritanopia,
        ColorVisionMode.HighContrast,
    });

    /// <summary>Размеры субтитров в стабильном порядке обхода в UI.</summary>
    public static readonly IReadOnlyList<SubtitleSize> SubtitleSizes = Array.AsReadOnly(new[]
    {
        SubtitleSize.Small,
        SubtitleSize.Medium,
        SubtitleSize.Large,
    });

    /// <summary>Варианты подложки субтитров в стабильном порядке обхода в UI.</summary>
    public static readonly IReadOnlyList<SubtitleBackground> SubtitleBackgrounds = Array.AsReadOnly(new[]
    {
        SubtitleBackground.None,
        SubtitleBackground.Dim,
        SubtitleBackground.Solid,
    });

    /// <summary>Стили подтверждения в стабильном порядке обхода в UI.</summary>
    public static readonly IReadOnlyList<PromptStyle> PromptStyles = Array.AsReadOnly(new[]
    {
        PromptStyle.Hold,
        PromptStyle.Toggle,
    });

    /// <summary>Пресеты чувствительности ввода в стабильном порядке обхода в UI.</summary>
    public static readonly IReadOnlyList<InputSensitivityPreset> InputSensitivityPresets = Array.AsReadOnly(new[]
    {
        InputSensitivityPreset.Low,
        InputSensitivityPreset.Normal,
        InputSensitivityPreset.High,
    });

    /// <summary>
    /// Образцы цветов для превью палитры (красный, зелёный, синий, жёлтый, голубой, пурпурный,
    /// оранжевый, светло-серый). Фиксированный порядок, без случайности.
    /// </summary>
    public static readonly IReadOnlyList<RgbColor> PreviewSwatches = Array.AsReadOnly(new[]
    {
        RgbColor.FromBytes(220, 50, 47),
        RgbColor.FromBytes(60, 180, 75),
        RgbColor.FromBytes(50, 110, 230),
        RgbColor.FromBytes(240, 200, 40),
        RgbColor.FromBytes(60, 200, 210),
        RgbColor.FromBytes(200, 80, 190),
        RgbColor.FromBytes(240, 130, 40),
        RgbColor.FromBytes(220, 220, 220),
    });

    /// <summary>Подпись режима цветового зрения.</summary>
    /// <param name="mode">Режим; неизвестное значение даёт подпись обычной палитры.</param>
    public static string ColorVisionTitle(ColorVisionMode mode) => mode switch
    {
        ColorVisionMode.Protanopia => "Протанопия",
        ColorVisionMode.Deuteranopia => "Дейтеранопия",
        ColorVisionMode.Tritanopia => "Тританопия",
        ColorVisionMode.HighContrast => "Высокий контраст",
        _ => "Обычная палитра",
    };

    /// <summary>Подпись размера субтитров.</summary>
    /// <param name="size">Размер; неизвестное значение даёт «Средний».</param>
    public static string SubtitleSizeTitle(SubtitleSize size) => size switch
    {
        SubtitleSize.Small => "Мелкий",
        SubtitleSize.Large => "Крупный",
        _ => "Средний",
    };

    /// <summary>Подпись варианта подложки субтитров.</summary>
    /// <param name="background">Вариант; неизвестное значение даёт «Тёмная подложка».</param>
    public static string SubtitleBackgroundTitle(SubtitleBackground background) => background switch
    {
        SubtitleBackground.None => "Без фона",
        SubtitleBackground.Solid => "Плотная подложка",
        _ => "Тёмная подложка",
    };

    /// <summary>Подпись стиля подтверждения (удержание или переключение).</summary>
    /// <param name="style">Стиль; неизвестное значение даёт «Удержание».</param>
    public static string PromptStyleTitle(PromptStyle style) => style switch
    {
        PromptStyle.Toggle => "Переключение",
        _ => "Удержание",
    };

    /// <summary>Подпись пресета чувствительности ввода.</summary>
    /// <param name="preset">Пресет; неизвестное значение даёт «Обычная».</param>
    public static string InputSensitivityTitle(InputSensitivityPreset preset) => preset switch
    {
        InputSensitivityPreset.Low => "Низкая",
        InputSensitivityPreset.High => "Высокая",
        _ => "Обычная",
    };

    /// <summary>Множитель размера субтитров (0.85 — мелкие, 1.0 — средние, 1.25 — крупные).</summary>
    /// <param name="size">Размер субтитров.</param>
    public static float SubtitleSizeScale(SubtitleSize size) => size switch
    {
        SubtitleSize.Small => SmallSubtitleScale,
        SubtitleSize.Large => LargeSubtitleScale,
        _ => MediumSubtitleScale,
    };

    /// <summary>Прозрачность подложки субтитров (0 — без фона, 0.55 — тёмная, 0.92 — плотная).</summary>
    /// <param name="background">Вариант подложки.</param>
    public static float SubtitleBackgroundAlpha(SubtitleBackground background) => background switch
    {
        SubtitleBackground.None => NoBackgroundAlpha,
        SubtitleBackground.Solid => SolidBackgroundAlpha,
        _ => DimBackgroundAlpha,
    };

    /// <summary>Множитель чувствительности ввода (0.75 — низкая, 1.0 — обычная, 1.25 — высокая).</summary>
    /// <param name="preset">Пресет чувствительности.</param>
    public static float InputSensitivityMultiplier(InputSensitivityPreset preset) => preset switch
    {
        InputSensitivityPreset.Low => LowSensitivityMultiplier,
        InputSensitivityPreset.High => HighSensitivityMultiplier,
        _ => NormalSensitivityMultiplier,
    };

    /// <summary>
    /// Переходит к следующему (direction &gt; 0) или предыдущему (direction &lt; 0) значению списка
    /// с циклическим обёртыванием. direction == 0 или пустой список возвращают текущее значение;
    /// неизвестное текущее значение даёт первый элемент списка.
    /// </summary>
    /// <typeparam name="T">Тип значения списка.</typeparam>
    /// <param name="values">Упорядоченный список допустимых значений.</param>
    /// <param name="current">Текущее значение.</param>
    /// <param name="direction">Направление шага.</param>
    public static T Cycle<T>(IReadOnlyList<T> values, T current, int direction) where T : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count == 0 || direction == 0)
        {
            return current;
        }

        int index = -1;
        for (int i = 0; i < values.Count; i++)
        {
            if (EqualityComparer<T>.Default.Equals(values[i], current))
            {
                index = i;
                break;
            }
        }

        if (index < 0)
        {
            return values[0];
        }

        int step = direction > 0 ? 1 : -1;
        int next = ((index + step) % values.Count + values.Count) % values.Count;
        return values[next];
    }
}
