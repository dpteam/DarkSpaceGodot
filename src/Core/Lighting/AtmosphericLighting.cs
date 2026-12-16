using System;
using DarkSpace.Core.Atmosphere;

namespace DarkSpace.Core.Lighting;

/// <summary>Результат атмосферной передачи света в точке наблюдения.</summary>
public readonly record struct AtmosphericTransfer
{
    /// <summary>Вакуум: пропускание 1, нет сумерек, нет неба, нет рефракции.</summary>
    public static AtmosphericTransfer Vacuum => new()
    {
        Transmission = LightingRgb.White,
        OpticalDepth = 0.0,
        AirMass = 1.0,
        Twilight01 = 0.0,
        SkyColor = LightingRgb.Zero,
        SkyBrightness01 = 0.0,
        RefractionDegrees = 0.0,
        ElevationDegrees = 90.0,
        HasAtmosphere = false,
    };

    /// <summary>Спектральное пропускание атмосферы по лучу к светилу (линейный RGB, 0..1).</summary>
    public LightingRgb Transmission { get; init; }

    /// <summary>Оптическая толща вдоль луча на опорной длине волны (синий канал), безразмерная.</summary>
    public double OpticalDepth { get; init; }

    /// <summary>Атмосферная масса (1 — зенит, ~38 — горизонт).</summary>
    public double AirMass { get; init; }

    /// <summary>Фактор сумерек 0..1 (1 в гражданские сумерки около горизонта, 0 днём и в глубокой ночи).</summary>
    public double Twilight01 { get; init; }

    /// <summary>Цвет неба (линейный RGB-оттенок, нормированный по максимуму).</summary>
    public LightingRgb SkyColor { get; init; }

    /// <summary>Яркость рассеянного неба 0..1 (без учёта абсолютной яркости звезды).</summary>
    public double SkyBrightness01 { get; init; }

    /// <summary>Упрощённая атмосферная рефракция у горизонта, градусы.</summary>
    public double RefractionDegrees { get; init; }

    /// <summary>Высота светила над геометрическим горизонтом, градусы.</summary>
    public double ElevationDegrees { get; init; }

    /// <summary>Истина, если атмосфера учитывалась (не вакуум).</summary>
    public bool HasAtmosphere { get; init; }
}

/// <summary>
/// Упрощённая детерминированная модель атмосферной передачи света для модуля освещения.
/// </summary>
/// <remarks>
/// <para>
/// Использует только параметры <see cref="AtmosphereProfile"/> (только чтение): давление,
/// шкалу высот, турбулентность и токсичность (аэрозоли). Модель не претендует на радиационный
/// перенос: это plane-parallel приближение с экспоненциальной атмосферой и законом Бугера —
/// Ламберта — Бэра, достаточное для согласованных день/ночь, терминатора, сумерек и цвета неба.
/// </para>
/// <para>
/// Вертикальная оптическая толща на уровне моря: <c>τ₀ = 0.10 · (P / 101.325) · (1 + 0.5·turb + 0.3·tox)</c>
/// (для Земли ≈ 0.12). На высоте h: <c>τ(h) = τ₀ · exp(−h / H)</c>, H — шкала высот.
/// Атмосферная масса — приближение Кастена — Янга; каналы ослабляются по Рэлею:
/// <c>τ_канал = τ(h) · m · (0.24, 0.62, 1.0)</c> для R/G/B, пропускание <c>T = exp(−τ_канал)</c>.
/// Поэтому на закате синий гаснет быстрее красного и свет теплеет.
/// </para>
/// <para>
/// Сумерки: <c>twilight = smoothstep(−18°, −1°, e) · (1 − smoothstep(−1°, 6°, e))</c>;
/// фаза суток — по высоте светила (границы 0°, −6°, −12°, −18°).
/// Рефракция — формула Беннета для видимого горизонта (≈ 0.48° на горизонте, 0 в зените).
/// </para>
/// </remarks>
public static class AtmosphericLighting
{
    /// <summary>Опорное давление на уровне моря, кПа.</summary>
    public const double ReferencePressureKPa = 101.325;

    /// <summary>Вертикальная оптическая толща сухой земной атмосферы на уровне моря (синий канал).</summary>
    public const double SeaLevelVerticalOpticalDepth = 0.10;

    /// <summary>Максимальная атмосферная масса (у горизонта).</summary>
    public const double MaxAirMass = 40.0;

    /// <summary>Канальные множители рэлеевского ослабления (R, G, B) относительно синего.</summary>
    public static LightingRgb RayleighChannelFactors { get; } = new(0.24, 0.62, 1.0);

    /// <summary>Дневной цвет рассеянного неба (линейный RGB-оттенок).</summary>
    public static LightingRgb DaySkyTint { get; } = new(0.22, 0.45, 1.0);

    /// <summary>Закатный/сумеречный цвет неба (линейный RGB-оттенок).</summary>
    public static LightingRgb SunsetSkyTint { get; } = new(1.0, 0.42, 0.16);

    /// <summary>
    /// Вычисляет атмосферную передачу для светила на высоте <paramref name="elevationDegrees"/>.
    /// </summary>
    /// <param name="profile">Профиль атмосферы (или <see langword="null"/> — вакуум).</param>
    /// <param name="altitudeKm">Высота наблюдателя над опорным уровнем, км.</param>
    /// <param name="elevationDegrees">Геометрическая высота светила над горизонтом, градусы.</param>
    /// <param name="enableScattering">
    /// Если <see langword="false"/>, атмосфера не ослабляет прямой свет (используется для отладки/кат-сцен),
    /// но геометрия сумерек и фаза суток всё равно считаются.
    /// </param>
    public static AtmosphericTransfer Compute(
        AtmosphereProfile? profile,
        double altitudeKm,
        double elevationDegrees,
        bool enableScattering = true)
    {
        double elevation = double.IsFinite(elevationDegrees) ? Math.Clamp(elevationDegrees, -90.0, 90.0) : 0.0;
        double refraction = RefractionDegrees(elevation);
        if (profile is null || !profile.HasAtmosphere)
        {
            return new AtmosphericTransfer
            {
                Transmission = LightingRgb.White,
                OpticalDepth = 0.0,
                AirMass = 1.0,
                Twilight01 = 0.0,
                SkyColor = LightingRgb.Zero,
                SkyBrightness01 = 0.0,
                RefractionDegrees = 0.0,
                ElevationDegrees = elevation,
                HasAtmosphere = false,
            };
        }

        double airMass = AirMass(elevation);
        double twilight = Twilight01(elevation);
        double verticalDepth = VerticalOpticalDepth(profile) * AltitudeFactor(profile, altitudeKm);
        double opticalDepth = verticalDepth * airMass;

        LightingRgb transmission;
        if (!enableScattering)
        {
            transmission = LightingRgb.White;
        }
        else
        {
            double tauR = opticalDepth * RayleighChannelFactors.R;
            double tauG = opticalDepth * RayleighChannelFactors.G;
            double tauB = opticalDepth * RayleighChannelFactors.B;
            transmission = new LightingRgb(
                Math.Clamp(Math.Exp(-tauR), 0.0, 1.0),
                Math.Clamp(Math.Exp(-tauG), 0.0, 1.0),
                Math.Clamp(Math.Exp(-tauB), 0.0, 1.0));
        }

        double sunsetMix = LightingMath.SmoothStep(1.5, 12.0, airMass);
        LightingRgb sky = LightingRgb.Lerp(DaySkyTint, SunsetSkyTint, sunsetMix).Normalized();
        double sunAbove = LightingMath.SmoothStep(-6.0, 4.0, elevation);
        double extinctionLoss = 1.0 - Math.Clamp(transmission.Luminance, 0.0, 1.0);
        double brightness = LightingMath.SmoothStep01((sunAbove * (0.35 + (0.65 * (1.0 - extinctionLoss)))) + (0.30 * twilight));

        return new AtmosphericTransfer
        {
            Transmission = transmission,
            OpticalDepth = opticalDepth,
            AirMass = airMass,
            Twilight01 = twilight,
            SkyColor = sky,
            SkyBrightness01 = brightness,
            RefractionDegrees = refraction,
            ElevationDegrees = elevation,
            HasAtmosphere = true,
        };
    }

    /// <summary>Вертикальная оптическая толща атмосферы у поверхности (без высотного множителя).</summary>
    /// <param name="profile">Профиль атмосферы.</param>
    /// <returns>Безразмерная оптическая толща на опорной длине волны; 0 для безвоздушных миров.</returns>
    public static double VerticalOpticalDepth(AtmosphereProfile profile)
    {
        if (profile is null || !profile.HasAtmosphere || !(profile.SurfacePressureKPa > 0.0))
        {
            return 0.0;
        }

        double pressureRatio = Math.Clamp(LightingMath.Safe(profile.SurfacePressureKPa), 0.0, 1.0e7) / ReferencePressureKPa;
        double turbulence = LightingMath.ClampFinite(profile.TurbulenceFactor, 0.0, 1.0, 0.0);
        double toxicity = LightingMath.ClampFinite(profile.SurfaceToxicity, 0.0, 1.0, 0.0);
        return SeaLevelVerticalOpticalDepth * pressureRatio * (1.0 + (0.5 * turbulence) + (0.3 * toxicity));
    }

    /// <summary>Множитель оптической толщи по высоте: <c>exp(−h / H)</c>.</summary>
    /// <param name="profile">Профиль атмосферы.</param>
    /// <param name="altitudeKm">Высота над опорным уровнем, км.</param>
    public static double AltitudeFactor(AtmosphereProfile profile, double altitudeKm)
    {
        if (profile is null || !profile.HasAtmosphere)
        {
            return 0.0;
        }

        double scaleHeight = LightingMath.Safe(profile.ScaleHeightKm);
        if (!(scaleHeight > 0.0))
        {
            return 0.0;
        }

        double altitude = Math.Max(0.0, LightingMath.Safe(altitudeKm));
        double exponent = -altitude / scaleHeight;
        return exponent < -700.0 ? 0.0 : Math.Exp(exponent);
    }

    /// <summary>
    /// Атмосферная масса по высоте светила (приближение Кастена — Янга), 1..40.
    /// </summary>
    /// <param name="elevationDegrees">Высота светила над горизонтом, градусы.</param>
    public static double AirMass(double elevationDegrees)
    {
        if (!double.IsFinite(elevationDegrees))
        {
            return MaxAirMass;
        }

        if (elevationDegrees >= 90.0)
        {
            return 1.0;
        }

        if (elevationDegrees < 0.0)
        {
            // Ниже геометрического горизонта луч идёт через всю толщу атмосферы и дальше — предельная масса.
            return MaxAirMass;
        }

        double e = Math.Clamp(elevationDegrees, 0.0, 90.0);
        double radians = e * (Math.PI / 180.0);
        double denominator = Math.Sin(radians) + (0.50572 * Math.Pow(e + 6.07995, -1.6364));
        if (!(denominator > 1.0e-6))
        {
            return MaxAirMass;
        }

        double airMass = 1.0 / denominator;
        return double.IsFinite(airMass) ? Math.Clamp(airMass, 1.0, MaxAirMass) : MaxAirMass;
    }

    /// <summary>
    /// Упрощённая атмосферная рефракция (формула Беннета) для видимой высоты светила, градусы.
    /// </summary>
    /// <param name="elevationDegrees">Высота светила, градусы.</param>
    public static double RefractionDegrees(double elevationDegrees)
    {
        if (!double.IsFinite(elevationDegrees) || elevationDegrees < -1.0 || elevationDegrees > 90.0)
        {
            return 0.0;
        }

        double argumentDegrees = elevationDegrees + (10.3 / (elevationDegrees + 5.11));
        double argumentRadians = argumentDegrees * (Math.PI / 180.0);
        if (argumentRadians <= 1.0e-4 || argumentRadians >= Math.PI * 0.5)
        {
            return 0.0;
        }

        double arcMinutes = 1.02 / Math.Tan(argumentRadians);
        double degrees = arcMinutes / 60.0;
        return double.IsFinite(degrees) ? Math.Clamp(degrees, 0.0, 0.6) : 0.0;
    }

    /// <summary>Фактор сумерек 0..1 по высоте светила (пик около горизонта, 0 днём и в астрономической ночи).</summary>
    /// <param name="elevationDegrees">Высота светила, градусы.</param>
    public static double Twilight01(double elevationDegrees)
    {
        if (!double.IsFinite(elevationDegrees))
        {
            return 0.0;
        }

        double rising = LightingMath.SmoothStep(-18.0, -1.0, elevationDegrees);
        double fading = 1.0 - LightingMath.SmoothStep(-1.0, 6.0, elevationDegrees);
        return Math.Clamp(rising * fading, 0.0, 1.0);
    }

    /// <summary>Мягкий фактор дня 0..1: smoothstep по высоте светила с шириной <paramref name="twilightWidthDegrees"/>.</summary>
    /// <param name="elevationDegrees">Высота светила, градусы.</param>
    /// <param name="twilightWidthDegrees">Полная ширина переходной зоны терминатора, градусы.</param>
    public static double SurfaceDayFactor01(double elevationDegrees, double twilightWidthDegrees)
    {
        double width = LightingMath.ClampFinite(twilightWidthDegrees, LightingSettings.MinTwilightWidthDegrees, LightingSettings.MaxTwilightWidthDegrees, 6.0);
        double half = width * 0.5;
        return LightingMath.SmoothStep(-half, half, elevationDegrees);
    }

    /// <summary>Фаза суток по высоте светила (границы 0°, −6°, −12°, −18°).</summary>
    /// <param name="elevationDegrees">Высота светила, градусы.</param>
    public static DayPhase PhaseForElevation(double elevationDegrees)
    {
        if (!double.IsFinite(elevationDegrees))
        {
            return DayPhase.Night;
        }

        if (elevationDegrees >= 0.0)
        {
            return DayPhase.Day;
        }

        if (elevationDegrees >= -6.0)
        {
            return DayPhase.CivilTwilight;
        }

        if (elevationDegrees >= -12.0)
        {
            return DayPhase.NauticalTwilight;
        }

        if (elevationDegrees >= -18.0)
        {
            return DayPhase.AstronomicalTwilight;
        }

        return DayPhase.Night;
    }
}
