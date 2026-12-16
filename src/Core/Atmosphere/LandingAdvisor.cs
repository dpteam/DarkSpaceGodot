using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Atmosphere;

/// <summary>Сводная оценка пригодности планеты для посадки: риск, опасности и рекомендации для UI.</summary>
public sealed record LandingAssessment
{
    /// <summary>Тип планеты.</summary>
    public PlanetType PlanetType { get; init; }

    /// <summary>Возможна ли посадка в принципе (ложь для газовых гигантов).</summary>
    public bool CanLand { get; init; }

    /// <summary>Уровень риска с учётом переданных систем подготовки.</summary>
    public LandingRiskLevel RiskLevel { get; init; }

    /// <summary>Числовая оценка риска [0, 1] (0 — безопасно, 1 — смертельно).</summary>
    public double RiskScore01 { get; init; }

    /// <summary>Опасности, которые присутствуют на планете без подготовки.</summary>
    public HazardKind Hazards { get; init; }

    /// <summary>Рекомендуемые меры подготовки (флаги для UI).</summary>
    public PreparationAction RecommendedPreparations { get; init; }

    /// <summary>Риск нагрева при эталонном входе [0, 1] с учётом подготовки.</summary>
    public double EntryHeatRisk01 { get; init; }

    /// <summary>Риск перегрева/переохлаждения у поверхности [0, 1] с учётом подготовки.</summary>
    public double SurfaceThermalRisk01 { get; init; }

    /// <summary>Риск радиации [0, 1] с учётом подготовки.</summary>
    public double RadiationRisk01 { get; init; }

    /// <summary>Риск токсичности [0, 1] с учётом подготовки.</summary>
    public double ToxicityRisk01 { get; init; }

    /// <summary>Риск давления/сжатия [0, 1] с учётом подготовки.</summary>
    public double PressureRisk01 { get; init; }

    /// <summary>Равновесная температура обшивки у поверхности с учётом подготовки, К.</summary>
    public double EquilibriumHullTemperatureK { get; init; }

    /// <summary>Эталонный тепловой поток входа для оценки, Вт/м².</summary>
    public double ReferenceEntryHeatFluxWPerM2 { get; init; }

    /// <summary>Высота эталонной оценки входа (плотность ~0.01 кг/м³), км.</summary>
    public double ReferenceEntryAltitudeKm { get; init; }

    /// <summary>Достаточна ли текущая подготовка (риск не выше «Caution»).</summary>
    public bool IsPrepared => RiskLevel <= LandingRiskLevel.Caution;
}

/// <summary>
/// Модель пригодности планеты для посадки и рекомендаций по подготовке корабля.
/// </summary>
/// <remarks>
/// Оценка строится детерминированно из <see cref="AtmosphereProfile"/> и <see cref="ShipAtmosphereProfile"/>
/// и не зависит от времени/ГПСЧ. Опасности и рекомендации определяются по неподготовленному кораблю,
/// а уровень риска — по фактически включённым <see cref="EnvironmentalControls"/>.
/// Поля <see cref="HazardKind"/> и <see cref="PreparationAction"/> — данные для UI (подсказки, иконки, баннеры).
/// </remarks>
public static class LandingAdvisor
{
    /// <summary>Характерная плотность для эталонной оценки нагрева входа, кг/м³.</summary>
    public const double ReferenceEntryDensityKgM3 = 0.01;

    /// <summary>Эталонный угол входа для оценки риска, градусы.</summary>
    public const double ReferenceEntryAngleDeg = 45.0;

    /// <summary>
    /// Оценивает посадку на планету с заданным профилем корабля и активными системами подготовки.
    /// </summary>
    /// <param name="atmosphere">Профиль атмосферы/поверхности.</param>
    /// <param name="ship">Профиль корабля.</param>
    /// <param name="controls">Активные системы подготовки (по умолчанию — без подготовки).</param>
    /// <returns>Сводная оценка риска, опасностей и рекомендаций.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="atmosphere"/> или <paramref name="ship"/> равны <see langword="null"/>.</exception>
    public static LandingAssessment Assess(
        AtmosphereProfile atmosphere,
        ShipAtmosphereProfile ship,
        EnvironmentalControls controls = default)
    {
        ArgumentNullException.ThrowIfNull(atmosphere);
        ArgumentNullException.ThrowIfNull(ship);
        AtmosphereProfile profile = atmosphere.Clamped();
        ShipAtmosphereProfile vessel = ship.Clamped();
        EnvironmentalControls unprepared = default;

        double entryAltitude = profile.HasAtmosphere
            ? AtmosphereModel.AltitudeForDensity(profile, ReferenceEntryDensityKgM3)
            : 0.0;
        AtmosphericEntrySample referenceEntry = AtmosphericEntryModel.Sample(
            profile,
            vessel,
            entryAltitude,
            vessel.ReferenceEntrySpeedKmPerSec,
            ReferenceEntryAngleDeg);
        double referenceFlux = referenceEntry.HeatFluxWPerM2;
        double baseEntryRisk = vessel.MaxHeatFluxWPerM2 > 0.0
            ? Math.Clamp(referenceFlux / vessel.MaxHeatFluxWPerM2, 0.0, 1.0)
            : 0.0;

        double teqUnprepared = PlanetHazardModel.EquilibriumHullTemperatureK(profile, vessel, unprepared);
        double teqPrepared = PlanetHazardModel.EquilibriumHullTemperatureK(profile, vessel, controls);
        double thermalUnprepared = ThermalRisk(teqUnprepared, vessel);
        double thermalPrepared = ThermalRisk(teqPrepared, vessel);

        double radiationUnpreparedDose = profile.SurfaceRadiationSvPerHour;
        double radiationPreparedDose = radiationUnpreparedDose * (controls.RadiationShielding ? vessel.RadiationShieldFactor : 1.0);
        double radiationUnprepared = NormalizedExcessRisk(radiationUnpreparedDose, vessel.RadiationToleranceSvPerHour);
        double radiationPrepared = NormalizedExcessRisk(radiationPreparedDose, vessel.RadiationToleranceSvPerHour);

        double toxicityUnpreparedValue = profile.SurfaceToxicity;
        double toxicityPreparedValue = toxicityUnpreparedValue * (controls.ToxicFilter ? vessel.ToxicFilterFactor : 1.0);
        double toxicityUnprepared = NormalizedExcessRisk(toxicityUnpreparedValue, vessel.ToxicityTolerance);
        double toxicityPrepared = NormalizedExcessRisk(toxicityPreparedValue, vessel.ToxicityTolerance);

        double pressureRatio = profile.SurfacePressureKPa / vessel.MaxPressureKPa;
        double pressurePrepared = Math.Clamp((pressureRatio - 0.8) / 0.2, 0.0, 1.0);

        double entryPrepared = controls.ReinforcedHeatShield
            ? baseEntryRisk * vessel.ReinforcedHeatShieldFactor
            : baseEntryRisk;

        bool solid = profile.HasSolidSurface;
        HazardKind hazards = HazardKind.None;
        if (baseEntryRisk > 0.05)
        {
            hazards |= HazardKind.EntryHeating;
        }

        if (thermalUnprepared > 0.01)
        {
            hazards |= teqUnprepared > vessel.MaxHullTemperatureK ? HazardKind.SurfaceHeat : HazardKind.SurfaceCold;
        }

        if (radiationUnprepared > 0.01)
        {
            hazards |= HazardKind.Radiation;
        }

        if (toxicityUnprepared > 0.01)
        {
            hazards |= HazardKind.Toxicity;
        }

        if (pressurePrepared > 0.01 && solid)
        {
            hazards |= HazardKind.Pressure;
        }

        if (!solid)
        {
            hazards |= HazardKind.Crush | HazardKind.Pressure;
        }

        if (profile.TurbulenceFactor >= 0.7 || !solid)
        {
            hazards |= HazardKind.Turbulence;
        }

        PreparationAction recommendations = PreparationAction.None;
        if ((hazards & HazardKind.SurfaceHeat) != 0)
        {
            recommendations |= PreparationAction.Cooling;
            recommendations |= PreparationAction.ThermalInsulation;
        }

        if ((hazards & HazardKind.SurfaceCold) != 0)
        {
            recommendations |= PreparationAction.Heating;
            recommendations |= PreparationAction.ThermalInsulation;
        }

        if ((hazards & HazardKind.Radiation) != 0)
        {
            recommendations |= PreparationAction.RadiationShielding;
        }

        if ((hazards & HazardKind.Toxicity) != 0)
        {
            recommendations |= PreparationAction.ToxicFilter;
        }

        if ((hazards & HazardKind.Crush) != 0)
        {
            recommendations |= PreparationAction.PressureHull;
        }

        if (baseEntryRisk > 0.12)
        {
            recommendations |= PreparationAction.ReinforcedHeatShield;
        }

        if (baseEntryRisk > 0.17)
        {
            recommendations |= PreparationAction.ReduceEntrySpeed;
        }

        double pressureRisk = solid ? pressurePrepared : 1.0;
        double riskScore = Math.Max(
            Math.Max(entryPrepared, thermalPrepared),
            Math.Max(Math.Max(radiationPrepared, toxicityPrepared), Math.Max(pressureRisk, solid ? 0.0 : 1.0)));
        riskScore = Math.Clamp(riskScore, 0.0, 1.0);

        LandingRiskLevel riskLevel = riskScore < 0.15
            ? LandingRiskLevel.Safe
            : riskScore < 0.4
                ? LandingRiskLevel.Caution
                : riskScore < 0.8
                    ? LandingRiskLevel.Dangerous
                    : LandingRiskLevel.Lethal;

        if (!solid)
        {
            riskScore = 1.0;
            riskLevel = LandingRiskLevel.Lethal;
        }

        return new LandingAssessment
        {
            PlanetType = profile.PlanetType,
            CanLand = solid,
            RiskLevel = riskLevel,
            RiskScore01 = riskScore,
            Hazards = hazards,
            RecommendedPreparations = recommendations,
            EntryHeatRisk01 = Clamp01(entryPrepared),
            SurfaceThermalRisk01 = Clamp01(thermalPrepared),
            RadiationRisk01 = Clamp01(radiationPrepared),
            ToxicityRisk01 = Clamp01(toxicityPrepared),
            PressureRisk01 = Clamp01(pressureRisk),
            EquilibriumHullTemperatureK = teqPrepared,
            ReferenceEntryHeatFluxWPerM2 = referenceFlux,
            ReferenceEntryAltitudeKm = entryAltitude,
        };
    }

    private static double ThermalRisk(double equilibriumK, ShipAtmosphereProfile ship)
    {
        double over = Math.Max(0.0, equilibriumK - ship.MaxHullTemperatureK) / (0.25 * ship.MaxHullTemperatureK);
        double cold = Math.Max(0.0, ship.MinHullTemperatureK - equilibriumK) / (0.5 * ship.MinHullTemperatureK);
        return Clamp01(Math.Max(over, cold));
    }

    private static double NormalizedExcessRisk(double value, double tolerance)
    {
        if (!(tolerance > 0.0))
        {
            return 0.0;
        }

        double excess = AtmosphereMath.SmoothExcess(value, tolerance, tolerance * 0.1) / tolerance;
        return Clamp01(excess * 0.5);
    }

    private static double Clamp01(double value) => double.IsFinite(value) ? Math.Clamp(value, 0.0, 1.0) : 0.0;
}
