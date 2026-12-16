using System;
using System.Text.Json.Serialization;

namespace DarkSpace.Core.Lighting;

/// <summary>
/// Линейный RGB-цвет освещения (без гамма-кривой и без привязки к движку/UI-типам).
/// </summary>
/// <remarks>
/// <para>
/// Компоненты — неотрицательные линейные величины (обычно 0..1 для нормированных цветов источников,
/// либо произвольные для сумм «цвет × энергия»). Пространство линейное, поэтому суммирование
/// вкладов и умножение на поток/освещённость физически корректны; перевод в sRGB выполняется
/// только на слое представления.
/// </para>
/// <para>Все операции детерминированы и не используют ГПСЧ, даты или культуру.</para>
/// </remarks>
/// <param name="R">Красная компонента (линейная).</param>
/// <param name="G">Зелёная компонента (линейная).</param>
/// <param name="B">Синяя компонента (линейная).</param>
public readonly record struct LightingRgb(double R, double G, double B)
{
    /// <summary>Чёрный цвет (отсутствие света).</summary>
    public static LightingRgb Zero => new(0.0, 0.0, 0.0);

    /// <summary>Белый цвет (1, 1, 1).</summary>
    public static LightingRgb White => new(1.0, 1.0, 1.0);

    /// <summary>Максимальная из трёх компонент.</summary>
    [JsonIgnore]
    public double MaxChannel => Math.Max(R, Math.Max(G, B));

    /// <summary>Минимальная из трёх компонент.</summary>
    [JsonIgnore]
    public double MinChannel => Math.Min(R, Math.Min(G, B));

    /// <summary>Относительная яркость (линейная светимость ITU-R BT.709: 0.2126R + 0.7152G + 0.0722B).</summary>
    [JsonIgnore]
    public double Luminance => (0.2126 * R) + (0.7152 * G) + (0.0722 * B);

    /// <summary>Истина, если все компоненты конечны.</summary>
    [JsonIgnore]
    public bool IsFinite => double.IsFinite(R) && double.IsFinite(G) && double.IsFinite(B);

    /// <summary>Покоординатное сложение цветов.</summary>
    public static LightingRgb operator +(LightingRgb a, LightingRgb b) => new(a.R + b.R, a.G + b.G, a.B + b.B);

    /// <summary>Покоординатное вычитание цветов.</summary>
    public static LightingRgb operator -(LightingRgb a, LightingRgb b) => new(a.R - b.R, a.G - b.G, a.B - b.B);

    /// <summary>Умножение цвета на скаляр (усиление/затухание).</summary>
    public static LightingRgb operator *(LightingRgb color, double scalar) => new(color.R * scalar, color.G * scalar, color.B * scalar);

    /// <summary>Умножение скаляра на цвет.</summary>
    public static LightingRgb operator *(double scalar, LightingRgb color) => color * scalar;

    /// <summary>Линейная интерполяция цветов: <c>a + (b − a)·t</c>.</summary>
    /// <param name="a">Цвет при t = 0.</param>
    /// <param name="b">Цвет при t = 1.</param>
    /// <param name="t">Параметр интерполяции.</param>
    public static LightingRgb Lerp(LightingRgb a, LightingRgb b, double t)
    {
        double u = double.IsFinite(t) ? t : 0.0;
        return new LightingRgb(a.R + ((b.R - a.R) * u), a.G + ((b.G - a.G) * u), a.B + ((b.B - a.B) * u));
    }

    /// <summary>Покоординатное произведение цветов (например, цвет света × цвет альбедо).</summary>
    public static LightingRgb Multiply(LightingRgb a, LightingRgb b) => new(a.R * b.R, a.G * b.G, a.B * b.B);

    /// <summary>Копия с компонентами, зажатыми в [0, 1]; нефинитные компоненты заменяются нулём.</summary>
    public LightingRgb Clamped01()
    {
        return new LightingRgb(
            LightingMath.ClampFinite(R, 0.0, 1.0, 0.0),
            LightingMath.ClampFinite(G, 0.0, 1.0, 0.0),
            LightingMath.ClampFinite(B, 0.0, 1.0, 0.0));
    }

    /// <summary>Копия с нефинитными компонентами, заменёнными нулём (диапазон не меняется).</summary>
    public LightingRgb Sanitized()
        => new(LightingMath.Safe(R), LightingMath.Safe(G), LightingMath.Safe(B));

    /// <summary>
    /// Нормирует цвет по максимальной компоненте (сохраняет оттенок, яркость = 1).
    /// Для нулевого/нефинитного цвета возвращает чёрный.
    /// </summary>
    public LightingRgb Normalized()
    {
        if (!IsFinite)
        {
            return Zero;
        }

        double max = MaxChannel;
        if (!(max > LightingMath.Epsilon))
        {
            return Zero;
        }

        return new LightingRgb(R / max, G / max, B / max);
    }

    /// <summary>Масштабирует цвет так, чтобы его линейная яркость стала равна <paramref name="luminance"/>.</summary>
    /// <param name="luminance">Желаемая яркость (≥ 0).</param>
    public LightingRgb ScaledToLuminance(double luminance)
    {
        double source = Luminance;
        if (!(source > LightingMath.Epsilon) || !(luminance > 0.0) || !double.IsFinite(luminance))
        {
            return Zero;
        }

        return this * (luminance / source);
    }

    /// <summary>
    /// Преобразует линейный цвет в sRGB-компоненты 0..255 (для UI/подсказок представления).
    /// </summary>
    public (byte R, byte G, byte B) ToSrgbBytes()
    {
        return (ToSrgbByte(R), ToSrgbByte(G), ToSrgbByte(B));
    }

    /// <summary>
    /// Приближение цвета абсолютно чёрного тела по температуре (линейный RGB, максимум компоненты ≈ 1).
    /// </summary>
    /// <remarks>
    /// Используется та же детерминированная аппроксимация, что и в модуле экзотических объектов
    /// (<c>ExoticPhysics.BlackbodyColor</c>): логарифмические/степенные кривые в sRGB с последующей
    /// линеаризацией. При T ≤ 0 или нефинитной температуре возвращает чёрный цвет.
    /// </remarks>
    /// <param name="kelvin">Цветовая температура, К.</param>
    public static LightingRgb FromBlackbodyKelvin(double kelvin)
    {
        if (!double.IsFinite(kelvin) || kelvin <= 0.0)
        {
            return Zero;
        }

        double t = Math.Clamp(kelvin, 1000.0, 1.0e9);
        double x = t / 100.0;

        double red = t <= 6600.0
            ? 255.0
            : 329.698727446 * Math.Pow(x - 60.0, -0.1332047592);
        double green = t <= 6600.0
            ? (99.4708025861 * Math.Log(x)) - 161.1195681661
            : 288.1221695283 * Math.Pow(x - 60.0, -0.0755148492);
        double blue;
        if (t >= 6600.0)
        {
            blue = 255.0;
        }
        else if (t <= 1900.0)
        {
            blue = 0.0;
        }
        else
        {
            blue = (138.5177312231 * Math.Log(x - 10.0)) - 305.0447927307;
        }

        return new LightingRgb(
            SrgbToLinear(red / 255.0),
            SrgbToLinear(green / 255.0),
            SrgbToLinear(blue / 255.0)).Clamped01();
    }

    /// <summary>Создаёт линейный цвет из sRGB-байтов 0..255.</summary>
    /// <param name="r">Красная компонента 0..255.</param>
    /// <param name="g">Зелёная компонента 0..255.</param>
    /// <param name="b">Синяя компонента 0..255.</param>
    public static LightingRgb FromSrgbBytes(byte r, byte g, byte b)
        => new(SrgbToLinear(r / 255.0), SrgbToLinear(g / 255.0), SrgbToLinear(b / 255.0));

    private static double SrgbToLinear(double value)
    {
        double v = Math.Clamp(value, 0.0, 1.0);
        return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
    }

    private static double LinearToSrgb(double value)
    {
        double v = double.IsFinite(value) ? Math.Clamp(value, 0.0, 1.0) : 0.0;
        return v <= 0.0031308 ? v * 12.92 : (1.055 * Math.Pow(v, 1.0 / 2.4)) - 0.055;
    }

    private static byte ToSrgbByte(double linear)
        => (byte)Math.Clamp(Math.Round(LinearToSrgb(linear) * 255.0, MidpointRounding.AwayFromZero), 0.0, 255.0);
}
