namespace DarkSpace.Core.MathCore;

/// <summary>
/// Точные значения математических и физических констант, используемых ядром Dark Space.
/// </summary>
/// <remarks>
/// <para>
/// Значения заданы литералами двойной точности (<see cref="double"/>, IEEE 754 binary64), чтобы
/// каталог не зависел от платформенных реализаций <c>Math.Sqrt</c>/<c>Math.Pow</c>. Приближённые
/// константы сопровождаются абсолютным допуском в <see cref="MathConstantCatalog"/>.
/// </para>
/// <para>
/// Модуль не читает конфигурационные файлы и не использует системные часы: значения фиксированы
/// в сборке и одинаковы на всех платформах.
/// </para>
/// </remarks>
public static class MathConstants
{
    /// <summary>Число π (отношение длины окружности к диаметру).</summary>
    public const double Pi = 3.14159265358979323846;

    /// <summary>Основание натурального логарифма e.</summary>
    public const double E = 2.71828182845904523536;

    /// <summary>Золотое сечение φ = (1 + √5) / 2.</summary>
    public const double Phi = 1.61803398874989484820;

    /// <summary>Сверхзолотое сечение ψ — действительный корень x³ = x² + 1.</summary>
    public const double SuperGolden = 1.46557123187676802665;

    /// <summary>Пластическое число ρ — действительный корень x³ = x + 1.</summary>
    public const double Plastic = 1.32471795724474602596;

    /// <summary>Первая постоянная Фейгенбаума δ (отношение длин бифуркационных интервалов).</summary>
    public const double FeigenbaumDelta = 4.66920160910299067185;

    /// <summary>Вторая постоянная Фейгенбаума α (масштабный коэффициент каскада).</summary>
    public const double FeigenbaumAlpha = 2.50290787509589282228;

    /// <summary>Точка накопления бифуркаций логистического отображения (начало хаоса).</summary>
    public const double FeigenbaumPoint = 3.56994567187094490184;

    /// <summary>Постоянная Апери ζ(3).</summary>
    public const double Apery = 1.20205690315959428540;

    /// <summary>Постоянная Гельфонда e^π.</summary>
    public const double Gelfond = 23.14069263277926900573;

    /// <summary>Квадратный корень из 2.</summary>
    public const double Sqrt2 = 1.41421356237309504880;

    /// <summary>Квадратный корень из 3.</summary>
    public const double Sqrt3 = 1.73205080756887729352;

    /// <summary>Квадратный корень из 5.</summary>
    public const double Sqrt5 = 2.23606797749978969640;

    /// <summary>Натуральный логарифм 2.</summary>
    public const double Ln2 = 0.69314718055994530941;

    /// <summary>Натуральный логарифм 10.</summary>
    public const double Ln10 = 2.30258509299404568401;

    /// <summary>Постоянная Каталана G.</summary>
    public const double Catalan = 0.91596559417721901505;

    /// <summary>Скорость света в вакууме, м/с (точное определение СИ).</summary>
    public const double SpeedOfLightMetersPerSecond = 299_792_458.0;

    /// <summary>Гравитационная постоянная, м³·кг⁻¹·с⁻² (CODATA 2018).</summary>
    public const double GravitationalConstant = 6.67430e-11;

    /// <summary>Астрономическая единица, м (точное определение IAU 2012).</summary>
    public const double AstronomicalUnitMeters = 149_597_870_700.0;

    /// <summary>Парсек, м.</summary>
    public const double ParsecMeters = 3.0856775814913673e16;

    /// <summary>Световой год, м.</summary>
    public const double LightYearMeters = 9.4607304725808e15;

    /// <summary>Масса Солнца, кг (номинальное значение IAU).</summary>
    public const double SolarMassKilograms = 1.98847e30;

    /// <summary>Золотой угол в радианах: 2π·(1 − 1/φ).</summary>
    public const double GoldenAngleRadians = 2.39996322972865332223;

    /// <summary>Золотой угол в оборотах: 1 − 1/φ.</summary>
    public const double GoldenAngleTurns = 0.38196601125010515180;

    /// <summary>Отношение полутона равномерно темперированного строя: 2^(1/12).</summary>
    public const double EqualTemperamentSemitone = 1.05946309435929526456;

    /// <summary>Отношение чистой квинты в равномерной темперации: 2^(7/12).</summary>
    public const double EqualTemperamentFifth = 1.49830707687668149880;

    /// <summary>Отношение кварт-тонового шага интерфейса: 2^(1/4).</summary>
    public const double QuarterToneRatio = 1.18920711500272102690;
}