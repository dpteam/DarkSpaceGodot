using System;

namespace DarkSpace.Core.Atmosphere;

/// <summary>Мгновенный срез атмосферы на высоте: плотность, давление, температура и слой.</summary>
/// <param name="AltitudeKm">Высота над опорным уровнем (для твёрдых тел — над сферой R), км.</param>
/// <param name="DensityKgM3">Плотность газа, кг/м³.</param>
/// <param name="PressureKPa">Давление газа, кПа.</param>
/// <param name="TemperatureK">Температура газа, К.</param>
/// <param name="Layer">Атмосферный слой.</param>
/// <param name="InAtmosphere">Истина, если высота ниже границы атмосферы/кармана.</param>
/// <param name="DensityRatioToSurface">Отношение плотности к поверхностной (0..∞; у газового гиганта >1 в глубине).</param>
public readonly record struct AtmosphereSample(
    double AltitudeKm,
    double DensityKgM3,
    double PressureKPa,
    double TemperatureK,
    AtmosphereLayerKind Layer,
    bool InAtmosphere,
    double DensityRatioToSurface);

/// <summary>
/// Непрерывная одномерная модель атмосферы планеты: политропная тропосфера с переходом в изотермический
/// слой выше тропопаузы, экспонента для глубин газового гиганта, плавные границы слоёв.
/// </summary>
/// <remarks>
/// <para>
/// Давление и плотность непрерывны и монотонно убывают с высотой; температура непрерывна
/// (линейное падение до <see cref="AtmosphereProfile.TemperatureFloorK"/>, затем пол). Границы слоёв
/// (<see cref="AtmosphereProfile.TroposphereTopKm"/>, <see cref="AtmosphereProfile.StratosphereTopKm"/>,
/// <see cref="AtmosphereProfile.MesosphereTopKm"/>, <see cref="AtmosphereProfile.TopAltitudeKm"/>)
/// влияют только на классификацию <see cref="AtmosphereLayerKind"/>, поэтому скачков плотности/давления
/// на них нет. Для безвоздушных миров плотность и давление тождественно нулевые.
/// </para>
/// <para>Все методы детерминированы, не используют состояние, часы и ГПСЧ.</para>
/// </remarks>
public static class AtmosphereModel
{
    /// <summary>Эталонная шкала высот Земли (справочный ориентир тестов), км.</summary>
    public const double EarthReferenceScaleHeightKm = 8.43;

    /// <summary>Эталонная высота линии Кармана/границы атмосферы Земли, км.</summary>
    public const double EarthReferenceTopAltitudeKm = 100.0;

    /// <summary>Масштаб спада влияния поверхности для безвоздушных миров, км.</summary>
    public const double AirlessInfluenceScaleKm = 50.0;

    /// <summary>Максимальное отношение влияния поверхности (защита от переполнения в глубине гиганта).</summary>
    public const double MaxSurfaceInfluence = 100.0;

    private const double MaxExponent = 700.0;

    /// <summary>
    /// Температура газа на высоте <paramref name="altitudeKm"/> (непрерывная функция, К).
    /// </summary>
    /// <param name="profile">Профиль атмосферы.</param>
    /// <param name="altitudeKm">Высота над опорным уровнем, км (для твёрдых тел отрицательная прижимается к 0).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="profile"/> равен <see langword="null"/>.</exception>
    public static double TemperatureAt(AtmosphereProfile profile, double altitudeKm)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (!profile.HasAtmosphere)
        {
            return SanitizeSurfaceTemperature(profile.SurfaceTemperatureK);
        }

        double h = EffectiveAltitude(profile, altitudeKm);
        double t0 = SanitizeSurfaceTemperature(profile.SurfaceTemperatureK);
        if (h <= 0.0 || profile.LapseRateKPerKm <= 0.0)
        {
            return t0;
        }

        double floor = Math.Clamp(profile.TemperatureFloorK, 1.0, t0);
        double temperature = t0 - (profile.LapseRateKPerKm * h);
        return Math.Max(floor, temperature);
    }

    /// <summary>
    /// Давление газа на высоте <paramref name="altitudeKm"/>, кПа (непрерывно и монотонно убывает с высотой).
    /// </summary>
    /// <param name="profile">Профиль атмосферы.</param>
    /// <param name="altitudeKm">Высота над опорным уровнем, км.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="profile"/> равен <see langword="null"/>.</exception>
    public static double PressureAt(AtmosphereProfile profile, double altitudeKm)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (!profile.HasAtmosphere || profile.SurfacePressureKPa <= 0.0 || profile.SurfaceDensityKgM3 <= 0.0)
        {
            return 0.0;
        }

        double ratio = DensityRatio(profile, altitudeKm);
        return ClampProduct(profile.SurfacePressureKPa, ratio);
    }

    /// <summary>
    /// Плотность газа на высоте <paramref name="altitudeKm"/>, кг/м³ (непрерывно и монотонно убывает с высотой).
    /// </summary>
    /// <param name="profile">Профиль атмосферы.</param>
    /// <param name="altitudeKm">Высота над опорным уровнем, км.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="profile"/> равен <see langword="null"/>.</exception>
    public static double DensityAt(AtmosphereProfile profile, double altitudeKm)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (!profile.HasAtmosphere || profile.SurfaceDensityKgM3 <= 0.0)
        {
            return 0.0;
        }

        double ratio = DensityRatio(profile, altitudeKm);
        return ClampProduct(profile.SurfaceDensityKgM3, ratio);
    }

    /// <summary>
    /// Возвращает полный срез атмосферы на высоте <paramref name="altitudeKm"/>.
    /// </summary>
    /// <param name="profile">Профиль атмосферы.</param>
    /// <param name="altitudeKm">Высота над опорным уровнем, км.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="profile"/> равен <see langword="null"/>.</exception>
    public static AtmosphereSample Sample(AtmosphereProfile profile, double altitudeKm)
    {
        ArgumentNullException.ThrowIfNull(profile);
        double h = double.IsFinite(altitudeKm) ? altitudeKm : 0.0;
        double ratio = DensityRatio(profile, altitudeKm);
        double density = profile.HasAtmosphere && profile.SurfaceDensityKgM3 > 0.0
            ? ClampProduct(profile.SurfaceDensityKgM3, ratio)
            : 0.0;
        double pressure = profile.HasAtmosphere && profile.SurfacePressureKPa > 0.0
            ? ClampProduct(profile.SurfacePressureKPa, ratio)
            : 0.0;
        AtmosphereLayerKind layer = LayerAt(profile, h);
        bool inAtmosphere = profile.HasAtmosphere && h < profile.TopAltitudeKm;
        return new AtmosphereSample(
            h,
            density,
            pressure,
            TemperatureAt(profile, altitudeKm),
            layer,
            inAtmosphere,
            profile.HasAtmosphere ? ratio : 0.0);
    }

    /// <summary>
    /// Классифицирует высоту по атмосферным слоям. Границы слоёв не влияют на непрерывные поля.
    /// </summary>
    /// <param name="profile">Профиль атмосферы.</param>
    /// <param name="altitudeKm">Высота над опорным уровнем, км.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="profile"/> равен <see langword="null"/>.</exception>
    public static AtmosphereLayerKind LayerAt(AtmosphereProfile profile, double altitudeKm)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (!profile.HasAtmosphere || profile.TopAltitudeKm <= 0.0)
        {
            return AtmosphereLayerKind.Space;
        }

        double h = double.IsFinite(altitudeKm) ? altitudeKm : 0.0;
        if (h >= profile.TopAltitudeKm)
        {
            return AtmosphereLayerKind.Space;
        }

        if (h <= 0.0)
        {
            return AtmosphereLayerKind.Troposphere;
        }

        if (h < profile.TroposphereTopKm)
        {
            return AtmosphereLayerKind.Troposphere;
        }

        if (h < profile.StratosphereTopKm)
        {
            return AtmosphereLayerKind.Stratosphere;
        }

        if (h < profile.MesosphereTopKm)
        {
            return AtmosphereLayerKind.Mesosphere;
        }

        return AtmosphereLayerKind.Thermosphere;
    }

    /// <summary>
    /// Доля влияния поверхности на высоте <paramref name="altitudeKm"/> (0..<see cref="MaxSurfaceInfluence"/>):
    /// для атмосферных миров — отношение плотности к поверхностной, для безвоздушных — экспоненциальный спад.
    /// Непрерывна по высоте.
    /// </summary>
    /// <param name="profile">Профиль атмосферы/поверхности.</param>
    /// <param name="altitudeKm">Высота над поверхностью, км.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="profile"/> равен <see langword="null"/>.</exception>
    public static double SurfaceInfluence01(AtmosphereProfile profile, double altitudeKm)
    {
        ArgumentNullException.ThrowIfNull(profile);
        double h = double.IsFinite(altitudeKm) ? altitudeKm : 0.0;
        if (profile.HasAtmosphere && profile.SurfaceDensityKgM3 > 0.0)
        {
            double ratio = DensityRatio(profile, h);
            return Math.Clamp(ratio, 0.0, MaxSurfaceInfluence);
        }

        double positive = Math.Max(0.0, h);
        double exponent = -positive / AirlessInfluenceScaleKm;
        return exponent < -MaxExponent ? 0.0 : Math.Exp(exponent);
    }

    /// <summary>
    /// Находит высоту, на которой плотность равна <paramref name="densityKgM3"/> (детерминированная бисекция).
    /// </summary>
    /// <param name="profile">Профиль атмосферы.</param>
    /// <param name="densityKgM3">Целевая плотность, кг/м³.</param>
    /// <returns>Высота в [0, TopAltitudeKm]; 0 если целевая плотность не меньше поверхностной.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="profile"/> равен <see langword="null"/>.</exception>
    public static double AltitudeForDensity(AtmosphereProfile profile, double densityKgM3)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (!profile.HasAtmosphere || profile.SurfaceDensityKgM3 <= 0.0 || profile.TopAltitudeKm <= 0.0)
        {
            return 0.0;
        }

        if (!double.IsFinite(densityKgM3) || densityKgM3 <= 0.0)
        {
            return profile.TopAltitudeKm;
        }

        if (profile.SurfaceDensityKgM3 <= densityKgM3)
        {
            return 0.0;
        }

        double low = 0.0;
        double high = profile.TopAltitudeKm;
        if (DensityAt(profile, high) >= densityKgM3)
        {
            return high;
        }

        for (int i = 0; i < 80; i++)
        {
            double mid = (low + high) * 0.5;
            if (DensityAt(profile, mid) > densityKgM3)
            {
                low = mid;
            }
            else
            {
                high = mid;
            }
        }

        return (low + high) * 0.5;
    }

    /// <summary>
    /// Отношение плотности на высоте к поверхностной (без клампа сверху; для газового гиганта в глубине >1).
    /// </summary>
    internal static double DensityRatio(AtmosphereProfile profile, double altitudeKm)
    {
        if (!profile.HasAtmosphere || profile.SurfaceDensityKgM3 <= 0.0)
        {
            return 0.0;
        }

        double h = EffectiveAltitude(profile, altitudeKm);
        double t0 = SanitizeSurfaceTemperature(profile.SurfaceTemperatureK);
        double gravity = profile.SurfaceGravityMps2 > 0.0 ? profile.SurfaceGravityMps2 : AtmosphereMath.StandardGravityMps2;
        double specific = profile.SpecificGasConstantJPerKgK;
        if (specific <= 0.0)
        {
            specific = AtmosphereMath.UniversalGasConstant / 28.97;
        }

        // Для газового гиганта отрицательная высота — продолжение изотермической экспоненты вглубь.
        if (h <= 0.0)
        {
            if (profile.HasSolidSurface)
            {
                return 1.0;
            }

            double h0Meters = specific * t0 / gravity;
            double exponentDown = -h * 1000.0 / h0Meters;
            if (exponentDown > MaxExponent)
            {
                return Math.Exp(MaxExponent);
            }

            return Math.Exp(exponentDown);
        }

        double lapsePerMeter = profile.LapseRateKPerKm / 1000.0;
        double floor = Math.Clamp(profile.TemperatureFloorK, 1.0, t0);
        if (lapsePerMeter <= 0.0 || t0 <= floor)
        {
            double hMeters = h * 1000.0;
            double hScale = specific * t0 / gravity;
            double exponent = -hMeters / hScale;
            return exponent < -MaxExponent ? 0.0 : Math.Exp(exponent);
        }

        double tropopauseMeters = (t0 - floor) / lapsePerMeter;
        double n = gravity / (specific * lapsePerMeter);
        if (h * 1000.0 <= tropopauseMeters)
        {
            double temperature = t0 - (lapsePerMeter * h * 1000.0);
            double temperatureRatio = temperature / t0;
            return temperatureRatio <= 0.0 ? 0.0 : Math.Pow(temperatureRatio, n - 1.0);
        }

        double tropRatio = Math.Pow(floor / t0, n - 1.0);
        double floorScale = specific * floor / gravity;
        double aboveMeters = (h * 1000.0) - tropopauseMeters;
        double exponentAbove = -aboveMeters / floorScale;
        if (exponentAbove < -MaxExponent)
        {
            return 0.0;
        }

        return tropRatio * Math.Exp(exponentAbove);
    }

    private static double EffectiveAltitude(AtmosphereProfile profile, double altitudeKm)
    {
        double h = double.IsFinite(altitudeKm) ? altitudeKm : 0.0;
        if (profile.HasSolidSurface)
        {
            return Math.Max(0.0, h);
        }

        double min = -Math.Clamp(profile.MaxDepthKm, 0.0, AtmosphereProfile.MaxDepthLimitKm);
        return Math.Clamp(h, min, AtmosphereProfile.MaxTopAltitudeKm * 2.0);
    }

    private static double SanitizeSurfaceTemperature(double temperatureK)
    {
        if (!double.IsFinite(temperatureK) || temperatureK <= 0.0)
        {
            return 288.15;
        }

        return temperatureK;
    }

    private static double ClampProduct(double factor, double ratio)
    {
        if (!double.IsFinite(ratio) || ratio <= 0.0 || !double.IsFinite(factor) || factor <= 0.0)
        {
            return 0.0;
        }

        double product = factor * ratio;
        return double.IsFinite(product) ? product : double.MaxValue;
    }
}
