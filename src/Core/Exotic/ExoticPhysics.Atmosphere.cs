using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.Exotic;

public static partial class ExoticPhysics
{
    /// <summary>Константа Сэттона — Грейвса для оценки конвективного теплового потока, СИ.</summary>
    public const double SuttonGravesConstant = 1.7415e-4;

    /// <summary>
    /// Плотность атмосферы газового гиганта в точке: <c>ρ = ρ₀·exp(−h/H)</c> для высоты
    /// <c>h = r − R</c> в пределах внешней границы атмосферы.
    /// </summary>
    /// <returns>Плотность, кг/м³; 0 вне атмосферы и для объектов без атмосферы.</returns>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    /// <remarks>
    /// На опорном радиусе <c>R</c> плотность равна <c>AtmosphereSurfaceDensityKgM3</c>.
    /// Ниже опорного радиуса экспонента продолжается (сжатие к центру), но показатель ограничен
    /// сверху, чтобы результат оставался конечным; для уровня опасности это всё равно зона Lethal.
    /// </remarks>
    public static double AtmosphereDensityAt(ExoticObjectDefinition definition, Vector3D positionAu)
    {
        RequireValidDefinition(definition);
        RequireFiniteVector(positionAu, nameof(positionAu));
        if (!definition.HasAtmosphere)
        {
            return 0.0;
        }

        double surfaceDensity = definition.Parameters.AtmosphereSurfaceDensityKgM3;
        double scaleHeightKm = definition.Parameters.AtmosphereScaleHeightKm;
        if (!double.IsFinite(surfaceDensity) || surfaceDensity <= 0.0 || !double.IsFinite(scaleHeightKm) || scaleHeightKm <= 0.0)
        {
            return 0.0;
        }

        double radius = positionAu.Length;
        double altitudeAu = radius - definition.RadiusAu;
        double topAltitudeAu = definition.RadiusAu * (definition.Parameters.AtmosphereTopRadiusFactor - 1.0);
        if (altitudeAu > topAltitudeAu)
        {
            return 0.0;
        }

        double altitudeKm = altitudeAu * ScaleModelV2.AuKm;
        double exponent = Math.Clamp(-altitudeKm / scaleHeightKm, -700.0, 50.0);
        return surfaceDensity * Math.Exp(exponent);
    }

    /// <summary>
    /// Давление атмосферы газового гиганта в приближении изотермической гидростатики:
    /// <c>P ≈ ρ·g·H</c>, Па.
    /// </summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    public static double AtmospherePressureAt(ExoticObjectDefinition definition, Vector3D positionAu)
    {
        double density = AtmosphereDensityAt(definition, positionAu);
        if (density <= 0.0)
        {
            return 0.0;
        }

        double scaleHeightMeters = definition.Parameters.AtmosphereScaleHeightKm * 1000.0;
        double gravityAuS2 = GravityMagnitudeAt(definition, positionAu);
        double gravityMps2 = gravityAuS2 * AuMeters / (SecondsPerGameSecond * SecondsPerGameSecond);
        double radius = positionAu.Length;
        if (radius < definition.RadiusAu)
        {
            // Под опорным радиусом экспоненциальная модель уже не описывает гидростатику,
            // но сжатие должно оставаться конечным и монотонно опасным: берём поверхностную g.
            double surfaceGravityAuS2 = GravityMagnitudeAt(definition, new Vector3D(definition.RadiusAu, 0.0, 0.0));
            double surfaceGravityMps2 = surfaceGravityAuS2 * AuMeters / (SecondsPerGameSecond * SecondsPerGameSecond);
            gravityMps2 = Math.Max(gravityMps2, surfaceGravityMps2);
        }

        double pressure = density * gravityMps2 * scaleHeightMeters;
        return double.IsFinite(pressure) ? pressure : AtmosphereLethalPressurePascal * 1.0e3;
    }

    /// <summary>Находится ли точка внутри радиальной границы атмосферы газового гиганта.</summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    public static bool IsInsideAtmosphere(ExoticObjectDefinition definition, Vector3D positionAu)
    {
        RequireValidDefinition(definition);
        RequireFiniteVector(positionAu, nameof(positionAu));
        return IsInsideAtmosphereRadius(definition, positionAu);
    }

    /// <summary>
    /// Тепловой поток при входе в атмосферу газового гиганта по корреляции Сэттона — Грейвса:
    /// <c>q = k·√(ρ/R_n)·v³</c>, Вт/м².
    /// </summary>
    /// <param name="definition">Определение объекта.</param>
    /// <param name="positionAu">Положение относительно центра объекта, AU.</param>
    /// <param name="speedMetersPerSecond">Скорость входа в физических м/с (не в AU/с).</param>
    /// <param name="noseRadiusMeters">Эффективный радиус носка/кромки, м (по умолчанию 1 м).</param>
    public static double EntryHeatingWPerM2(
        ExoticObjectDefinition definition,
        Vector3D positionAu,
        double speedMetersPerSecond,
        double noseRadiusMeters = 1.0)
    {
        double density = AtmosphereDensityAt(definition, positionAu);
        return EntryHeatingFromDensity(density, speedMetersPerSecond, noseRadiusMeters);
    }

    /// <summary>
    /// Тепловой поток по плотности среды, скорости и радиусу носка: <c>q = k·√(ρ/R_n)·v³</c>, Вт/м².
    /// </summary>
    /// <param name="densityKgM3">Плотность среды, кг/м³ (неотрицательная).</param>
    /// <param name="speedMetersPerSecond">Скорость, м/с (неотрицательная).</param>
    /// <param name="noseRadiusMeters">Радиус носка, м (положительный).</param>
    public static double EntryHeatingFromDensity(
        double densityKgM3,
        double speedMetersPerSecond,
        double noseRadiusMeters = 1.0)
    {
        RequireNonNegativeFinite(densityKgM3, nameof(densityKgM3));
        RequireNonNegativeFinite(speedMetersPerSecond, nameof(speedMetersPerSecond));
        RequirePositiveFinite(noseRadiusMeters, nameof(noseRadiusMeters));
        if (densityKgM3 <= 0.0 || speedMetersPerSecond <= 0.0)
        {
            return 0.0;
        }

        double speed = speedMetersPerSecond;
        return SuttonGravesConstant * Math.Sqrt(densityKgM3 / noseRadiusMeters) * speed * speed * speed;
    }

    private static bool IsInsideAtmosphereRadius(ExoticObjectDefinition definition, Vector3D positionAu)
    {
        if (!definition.HasAtmosphere)
        {
            return false;
        }

        double topRadius = AtmosphereTopRadiusAu(definition);
        double radius = positionAu.Length;
        return radius <= topRadius;
    }
}
