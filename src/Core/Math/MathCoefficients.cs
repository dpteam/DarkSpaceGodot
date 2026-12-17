using SysMath = System.Math;

namespace DarkSpace.Core.MathCore;

/// <summary>
/// Именованные производные коэффициенты для процедурной генерации, звука и интерфейса.
/// </summary>
/// <remarks>
/// <para>
/// Коэффициенты вычисляются из <see cref="MathConstants"/> базовыми операциями IEEE 754
/// (сложение, умножение, деление, квадратный корень). Такие операции детерминированы на всех
/// поддерживаемых платформах; тригонометрические функции в этом классе не используются.
/// </para>
/// <para>
/// Для каждого коэффициента в <see cref="MathCoefficientCatalog"/> задан допустимый диапазон,
/// чтобы генератор мог безопасно клампить значения после домножения на сид.
/// </para>
/// </remarks>
public static class MathCoefficients
{
    /// <summary>Отношение золотого сечения к π.</summary>
    public static readonly double PhiOverPi = MathConstants.Phi / MathConstants.Pi;

    /// <summary>Отношение π к e.</summary>
    public static readonly double PiOverE = MathConstants.Pi / MathConstants.E;

    /// <summary>Отношение второй постоянной Фейгенбаума к золотому сечению.</summary>
    public static readonly double FeigenbaumAlphaOverPhi = MathConstants.FeigenbaumAlpha / MathConstants.Phi;

    /// <summary>Отношение постоянной Апери к π.</summary>
    public static readonly double AperyOverPi = MathConstants.Apery / MathConstants.Pi;

    /// <summary>Отношение постоянной Гельфонда к e.</summary>
    public static readonly double GelfondOverE = MathConstants.Gelfond / MathConstants.E;

    /// <summary>Золотой угол в радианах.</summary>
    public static readonly double GoldenAngleRadians = MathConstants.GoldenAngleRadians;

    /// <summary>Золотой угол в оборотах (доля полного круга).</summary>
    public static readonly double GoldenAngleTurns = MathConstants.GoldenAngleTurns;

    /// <summary>Нормировка диагонали квадрата: √2 / 2 = 1 / √2.</summary>
    public static readonly double Sqrt2Half = MathConstants.Sqrt2 / 2.0;

    /// <summary>Десятичный логарифм двух: ln 2 / ln 10.</summary>
    public static readonly double Log10Two = MathConstants.Ln2 / MathConstants.Ln10;

    /// <summary>Квадрат золотого сечения: φ² = φ + 1.</summary>
    public static readonly double PhiSquared = MathConstants.Phi * MathConstants.Phi;

    /// <summary>Квадрат пластического числа.</summary>
    public static readonly double PlasticSquared = MathConstants.Plastic * MathConstants.Plastic;

    /// <summary>Радиальный шаг орбит: √φ — несоизмеримый с единицей коэффициент.</summary>
    public static readonly double OrbitRadiusStep = SysMath.Sqrt(MathConstants.Phi);

    /// <summary>Фазовый шаг орбит в оборотах (золотой угол).</summary>
    public static readonly double OrbitPhaseTurns = MathConstants.GoldenAngleTurns;

    /// <summary>Высотный спад атмосферы: 1/e.</summary>
    public static readonly double AtmosphereScaleFalloff = 1.0 / MathConstants.E;

    /// <summary>Отношение ширины облачных полос: φ / 2.</summary>
    public static readonly double CloudBandRatio = MathConstants.Phi / 2.0;

    /// <summary>Октавное отношение облачных деталей: 1/√2.</summary>
    public static readonly double CloudOctaveRatio = 1.0 / MathConstants.Sqrt2;

    /// <summary>Отношение гребней рельефа: 1/φ.</summary>
    public static readonly double TerrainRidgeRatio = 1.0 / MathConstants.Phi;

    /// <summary>Отношение деталей ландшафта: ln 2.</summary>
    public static readonly double TerrainDetailRatio = MathConstants.Ln2;

    /// <summary>Отношение октавы: 2.</summary>
    public static readonly double AudioOctaveRatio = 2.0;

    /// <summary>Отношение полутона равномерной темперации: 2^(1/12).</summary>
    public static readonly double AudioSemitoneRatio = MathConstants.EqualTemperamentSemitone;

    /// <summary>Отношение квинты равномерной темперации: 2^(7/12).</summary>
    public static readonly double AudioFifthRatio = MathConstants.EqualTemperamentFifth;

    /// <summary>Отношение шага интерфейса: φ.</summary>
    public static readonly double UiSpacingRatio = MathConstants.Phi;

    /// <summary>Отношение типографической шкалы: 2^(1/4).</summary>
    public static readonly double UiTypeScale = MathConstants.QuarterToneRatio;

    /// <summary>Отношение высоты строки: 3/2.</summary>
    public static readonly double UiLineHeight = 3.0 / 2.0;
}