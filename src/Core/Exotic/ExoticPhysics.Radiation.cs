using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Exotic;

public static partial class ExoticPhysics
{
    /// <summary>
    /// Суммарная изотропная светимость объекта, Вт: для чёрной дыры — аккреционный диск
    /// (<c>η·Ṁ·c²</c>) плюс заданная светимость, для остальных — <c>LuminositySolar</c>.
    /// </summary>
    /// <param name="definition">Определение объекта.</param>
    public static double LuminosityWatts(ExoticObjectDefinition definition)
    {
        RequireValidDefinition(definition);
        double luminositySolar = definition.Kind == ExoticObjectKind.BlackHole
            ? DiskLuminositySolar(definition)
            : 0.0;
        double own = definition.Parameters.LuminositySolar;
        if (double.IsFinite(own) && own > 0.0)
        {
            luminositySolar += own;
        }

        return Math.Max(0.0, luminositySolar) * SolarLuminosityW;
    }

    /// <summary>Светимость диска чёрной дыры <c>L = η·(Ṁ_игра/κ)·c²</c> в солнечных светимостях.</summary>
    /// <param name="definition">Определение объекта.</param>
    public static double DiskLuminositySolar(ExoticObjectDefinition definition)
    {
        RequireValidDefinition(definition);
        if (definition.Kind != ExoticObjectKind.BlackHole)
        {
            return 0.0;
        }

        double rate = definition.Parameters.AccretionRateSolarPerGameSecond;
        double efficiency = definition.Parameters.DiskEfficiency;
        if (!double.IsFinite(rate) || rate <= 0.0 || !double.IsFinite(efficiency) || efficiency <= 0.0)
        {
            return 0.0;
        }

        double massRateSi = rate * SolarMassKg / SecondsPerGameSecond;
        double luminosityWatts = efficiency * massRateSi * SpeedOfLightMps * SpeedOfLightMps;
        return luminosityWatts / SolarLuminosityW;
    }

    /// <summary>Внутренний радиус аккреционного диска (ISCO), AU.</summary>
    /// <param name="definition">Определение объекта.</param>
    public static double DiskInnerRadiusAu(ExoticObjectDefinition definition)
    {
        RequireValidDefinition(definition);
        return definition.Kind == ExoticObjectKind.BlackHole ? IscoRadiusAu(definition) : 0.0;
    }

    /// <summary>Внешний радиус аккреционного диска <c>DiskOuterRadiusRs·r_s</c>, AU.</summary>
    /// <param name="definition">Определение объекта.</param>
    public static double DiskOuterRadiusAu(ExoticObjectDefinition definition)
    {
        RequireValidDefinition(definition);
        if (definition.Kind != ExoticObjectKind.BlackHole)
        {
            return 0.0;
        }

        double outerRs = definition.Parameters.DiskOuterRadiusRs;
        if (!double.IsFinite(outerRs) || outerRs <= 0.0)
        {
            return 0.0;
        }

        return outerRs * HorizonRadiusAu(definition);
    }

    /// <summary>Находится ли точка в тонком аккреционном диске (в плоскости XY, в пределах радиусов диска), AU.</summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    public static bool IsInAccretionDisk(ExoticObjectDefinition definition, Vector3D positionAu)
    {
        RequireValidDefinition(definition);
        RequireFiniteVector(positionAu, nameof(positionAu));
        if (definition.Kind != ExoticObjectKind.BlackHole || DiskLuminositySolar(definition) <= 0.0)
        {
            return false;
        }

        double inner = DiskInnerRadiusAu(definition);
        double outer = DiskOuterRadiusAu(definition);
        if (outer <= inner)
        {
            return false;
        }

        double cylindrical = Math.Sqrt((positionAu.X * positionAu.X) + (positionAu.Y * positionAu.Y));
        if (cylindrical < inner || cylindrical > outer)
        {
            return false;
        }

        // Полутолщина тонкого диска: 0.05 от цилиндрического радиуса (геометрически тонкий диск Шакуры—Сюняева).
        const double halfThicknessFactor = 0.05;
        return Math.Abs(positionAu.Z) <= halfThicknessFactor * cylindrical;
    }

    /// <summary>
    /// Температура стандартного тонкого диска Шакуры — Сюняева с нулевым моментом на внутреннем крае:
    /// <c>T(r) = [3GMṀ/(8πσr³)·(1 − √(r_in/r))]^(1/4)</c>, К.
    /// </summary>
    /// <returns>Температура в кельвинах; 0 вне диска, при нулевой аккреции или для не-чёрной дыры.</returns>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="radiusAu">Цилиндрический радиус от центра, AU (неотрицательный и конечный).</param>
    /// <remarks>
    /// Профиль имеет максимум при <c>r = (49/36)·r_in</c> и обращается в ноль на <c>r_in</c>
    /// (условие нулевого вращающего момента на ISCO). За внешним радиусом диска температура равна нулю.
    /// </remarks>
    public static double AccretionDiskTemperature(ExoticObjectDefinition definition, double radiusAu)
    {
        RequireValidDefinition(definition);
        RequireNonNegativeFinite(radiusAu, nameof(radiusAu));
        if (definition.Kind != ExoticObjectKind.BlackHole || DiskLuminositySolar(definition) <= 0.0 || radiusAu <= 0.0)
        {
            return 0.0;
        }

        double inner = DiskInnerRadiusAu(definition);
        double outer = DiskOuterRadiusAu(definition);
        if (outer <= inner || radiusAu < inner || radiusAu > outer)
        {
            return 0.0;
        }

        double rate = definition.Parameters.AccretionRateSolarPerGameSecond;
        double massRateSi = rate * SolarMassKg / SecondsPerGameSecond;
        double muSi = GravitationalConstantSi * definition.MassSolar * SolarMassKg;
        double radiusMeters = radiusAu * AuMeters;
        double innerMeters = inner * AuMeters;
        double factor = 1.0 - Math.Sqrt(innerMeters / radiusMeters);
        if (factor <= 0.0)
        {
            return 0.0;
        }

        double numerator = 3.0 * muSi * massRateSi * factor;
        double denominator = 8.0 * Math.PI * StefanBoltzmannSi * radiusMeters * radiusMeters * radiusMeters;
        double temperatureFourth = numerator / denominator;
        return temperatureFourth <= 0.0 ? 0.0 : Math.Pow(temperatureFourth, 0.25);
    }

    /// <summary>Пиковая температура аккреционного диска при r = (49/36)·r_in, К.</summary>
    /// <param name="definition">Определение объекта.</param>
    public static double AccretionDiskPeakTemperature(ExoticObjectDefinition definition)
    {
        RequireValidDefinition(definition);
        if (definition.Kind != ExoticObjectKind.BlackHole || DiskLuminositySolar(definition) <= 0.0)
        {
            return 0.0;
        }

        double inner = DiskInnerRadiusAu(definition);
        double outer = DiskOuterRadiusAu(definition);
        if (outer <= inner)
        {
            return 0.0;
        }

        double peakRadius = Math.Clamp(49.0 / 36.0 * inner, inner, outer);
        return AccretionDiskTemperature(definition, peakRadius);
    }

    /// <summary>Относительная яркость диска <c>(T(r)/T_peak)^4</c> в диапазоне 0..1.</summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="radiusAu">Цилиндрический радиус, AU.</param>
    public static double AccretionDiskIntensity(ExoticObjectDefinition definition, double radiusAu)
    {
        double peak = AccretionDiskPeakTemperature(definition);
        if (peak <= 0.0)
        {
            return 0.0;
        }

        double temperature = AccretionDiskTemperature(definition, radiusAu);
        if (temperature <= 0.0)
        {
            return 0.0;
        }

        double ratio = temperature / peak;
        double ratio2 = ratio * ratio;
        return ratio2 * ratio2;
    }

    /// <summary>Цвет диска по локальной температуре чёрного тела (чёрный вне диска).</summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="radiusAu">Цилиндрический радиус, AU.</param>
    public static ExoticColor AccretionDiskColor(ExoticObjectDefinition definition, double radiusAu)
    {
        double temperature = AccretionDiskTemperature(definition, radiusAu);
        return temperature > 0.0 ? BlackbodyColor(temperature) : ExoticColor.Black;
    }

    /// <summary>
    /// Приближение цвета абсолютно чёрного тела по температуре (1000..1e9 К).
    /// </summary>
    /// <remarks>
    /// Детерминированная аппроксимация (логарифмические/степенные кривые): при низкой температуре
    /// преобладает красный, около 6500 К цвет близок к белому, выше — растёт доля синего и падает
    /// красный. Для T ≤ 0 возвращает чёрный. Используется для цвета диска и звёзд в данных визуала.
    /// </remarks>
    /// <param name="kelvin">Температура в кельвинах.</param>
    public static ExoticColor BlackbodyColor(double kelvin)
    {
        if (!double.IsFinite(kelvin) || kelvin <= 0.0)
        {
            return ExoticColor.Black;
        }

        double t = Math.Clamp(kelvin, 1000.0, 1.0e9);
        double x = t / 100.0;

        double red = t <= 6600.0
            ? 255.0
            : 329.698727446 * Math.Pow(x - 60.0, -0.1332047592);
        double green = t <= 6600.0
            ? 99.4708025861 * Math.Log(x) - 161.1195681661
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
            blue = 138.5177312231 * Math.Log(x - 10.0) - 305.0447927307;
        }

        return new ExoticColor(ToColorByte(red), ToColorByte(green), ToColorByte(blue));
    }

    /// <summary>Изотропный поток радиации объекта на расстоянии точки без временной модуляции, Вт/м².</summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    public static double RadiationFluxAt(ExoticObjectDefinition definition, Vector3D positionAu)
    {
        RequireValidDefinition(definition);
        RequireFiniteVector(positionAu, nameof(positionAu));
        double luminosity = LuminosityWatts(definition);
        if (luminosity <= 0.0)
        {
            return 0.0;
        }

        double radiusMeters = Math.Max(positionAu.Length * AuMeters, 1.0);
        return luminosity / (4.0 * Math.PI * radiusMeters * radiusMeters);
    }

    /// <summary>
    /// Поток радиации с учётом вспышки активной звезды и лучей компактного объекта, Вт/м².
    /// Пространственная зависимость остаётся <c>1/r²</c>: модуляция зависит только от направления и времени.
    /// </summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public static double RadiationFluxAt(
        ExoticObjectDefinition definition,
        Vector3D positionAu,
        double timeSeconds)
    {
        RequireFiniteTime(timeSeconds, nameof(timeSeconds));
        double baseFlux = RadiationFluxAt(definition, positionAu);
        if (baseFlux <= 0.0)
        {
            return 0.0;
        }

        double factor = 1.0;
        if (definition.Kind == ExoticObjectKind.ActiveStar && definition.Parameters.FlareMultiplier > 1.0)
        {
            factor *= 1.0
                + ((definition.Parameters.FlareMultiplier - 1.0) * FlareIntensityAt(definition, timeSeconds));
        }

        if (definition.IsCompactObject
            && definition.Parameters.BeamHalfAngleRadians > 0.0
            && definition.Parameters.BeamLuminosityFactor > 0.0)
        {
            factor += definition.Parameters.BeamLuminosityFactor
                * BeamVisibilityAt(definition, positionAu, timeSeconds);
        }

        return baseFlux * factor;
    }

    /// <summary>Мощность эквивалентной дозы в точке с учётом модуляции, Зв за игровую секунду.</summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public static double DoseRateAt(
        ExoticObjectDefinition definition,
        Vector3D positionAu,
        double timeSeconds)
        => RadiationFluxAt(definition, positionAu, timeSeconds) * DoseRateSvPerGameSecondPerFlux;

    /// <summary>Мощность дозы в точке на эпохе t = 0, Зв за игровую секунду.</summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    public static double DoseRateAt(ExoticObjectDefinition definition, Vector3D positionAu)
        => DoseRateAt(definition, positionAu, 0.0);

    /// <summary>Интенсивность вспышки активной звезды 0..1 (синусоидальный импульс в окне длительности).</summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="timeSeconds">Игровое время, с.</param>
    public static double FlareIntensityAt(ExoticObjectDefinition definition, double timeSeconds)
    {
        RequireValidDefinition(definition);
        RequireFiniteTime(timeSeconds, nameof(timeSeconds));
        double interval = definition.Parameters.FlareIntervalGameSeconds;
        double duration = definition.Parameters.FlareDurationGameSeconds;
        if (!double.IsFinite(interval) || interval <= 0.0 || !double.IsFinite(duration) || duration <= 0.0)
        {
            return 0.0;
        }

        double effectiveDuration = Math.Min(duration, interval);
        double phase = Fraction((timeSeconds / interval) + definition.Parameters.FlarePhase);
        double local = phase * interval;
        if (local >= effectiveDuration)
        {
            return 0.0;
        }

        return Math.Sin(Math.PI * local / effectiveDuration);
    }

    /// <summary>Плотность звёздного ветра в точке: ρ = ρ₁AU / r², кг/м³.</summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    public static double StellarWindDensityAt(ExoticObjectDefinition definition, Vector3D positionAu)
    {
        RequireValidDefinition(definition);
        RequireFiniteVector(positionAu, nameof(positionAu));
        double densityAtOneAu = definition.Parameters.StellarWindDensity1AuKgM3;
        if (!double.IsFinite(densityAtOneAu) || densityAtOneAu <= 0.0)
        {
            return 0.0;
        }

        double radiusAu = Math.Max(positionAu.Length, 1.0e-9);
        return densityAtOneAu / (radiusAu * radiusAu);
    }

    /// <summary>Динамическое давление звёздного ветра ρ·v², Па.</summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    public static double StellarWindPressureAt(ExoticObjectDefinition definition, Vector3D positionAu)
    {
        RequireValidDefinition(definition);
        double speedKm = definition.Parameters.StellarWindSpeedKmPerSec;
        if (!double.IsFinite(speedKm) || speedKm <= 0.0)
        {
            return 0.0;
        }

        double density = StellarWindDensityAt(definition, positionAu);
        double speedMeters = speedKm * 1000.0;
        return density * speedMeters * speedMeters;
    }

    private static byte ToColorByte(double value)
    {
        if (!double.IsFinite(value))
        {
            return 0;
        }

        int rounded = (int)Math.Round(Math.Clamp(value, 0.0, 255.0));
        return (byte)rounded;
    }

    private static double Fraction(double value)
    {
        if (!double.IsFinite(value))
        {
            return 0.0;
        }

        double wrapped = value - Math.Floor(value);
        if (wrapped < 0.0)
        {
            wrapped += 1.0;
        }

        return wrapped >= 1.0 || wrapped < 0.0 ? 0.0 : wrapped;
    }
}
