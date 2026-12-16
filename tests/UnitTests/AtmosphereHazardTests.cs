using System;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Data;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты опасностей поверхности: магма, радиация, токсичность, холод и газовый гигант.</summary>
public sealed class AtmosphereHazardTests
{
    private static readonly ShipAtmosphereProfile Ship = ShipAtmosphereProfile.Default;

    [Fact]
    public void Magma_BurnsUpWithoutCooling_AndSurvivesWithCooling()
    {
        AtmosphereProfile magma = AtmosphereProfile.DefaultFor(PlanetType.Volcanic);
        PlanetHazardState withoutCooling = PlanetHazardModel.RunExposure(magma, Ship, EnvironmentalControls.None, 900.0, 0.5);
        Assert.True(withoutCooling.IsDestroyed);
        Assert.Equal(0.0, withoutCooling.HullIntegrity01);
        Assert.True(withoutCooling.HullTemperatureK > Ship.MaxHullTemperatureK);

        PlanetHazardState withCooling = PlanetHazardModel.RunExposure(
            magma,
            Ship,
            new EnvironmentalControls(CoolingActive: true),
            900.0,
            0.5);
        Assert.False(withCooling.IsDestroyed);
        Assert.Equal(1.0, withCooling.HullIntegrity01);
        Assert.True(withCooling.HullTemperatureK < Ship.MaxHullTemperatureK);

        double equilibriumHot = PlanetHazardModel.EquilibriumHullTemperatureK(magma, Ship, EnvironmentalControls.None);
        double equilibriumCooled = PlanetHazardModel.EquilibriumHullTemperatureK(magma, Ship, new EnvironmentalControls(CoolingActive: true));
        Assert.True(equilibriumHot > Ship.MaxHullTemperatureK);
        Assert.True(equilibriumCooled < Ship.MaxHullTemperatureK);
        Assert.True(equilibriumCooled < equilibriumHot);

        // Без охлаждения нагрев идёт монотонно вверх, с охлаждением температура стабилизируется.
        PlanetHazardState state = PlanetHazardState.Initial(Ship);
        PlanetHazardStep firstStep = PlanetHazardModel.Step(magma, Ship, state, 1.0, 0.0, EnvironmentalControls.None);
        Assert.True(firstStep.State.HullTemperatureK > state.HullTemperatureK);
        Assert.True(firstStep.HullTemperatureRateKPerSec > 0.0);
        PlanetHazardExposure exposure = PlanetHazardModel.Evaluate(magma, Ship, Ship.InitialHullTemperatureK, 0.0, EnvironmentalControls.None);
        Assert.True(exposure.IsOverheating == false);
        Assert.True(exposure.OverheatDamagePerSec == 0.0);
        AtmosphereTestKit.AssertClose(1.0, exposure.SurfaceInfluence01, 1e-9);
    }

    [Fact]
    public void Toxic_Radiation_Cold_AndBenignWorlds_RespondToPreparation()
    {
        AtmosphereProfile toxic = AtmosphereProfile.DefaultFor(PlanetType.Toxic);
        PlanetHazardState toxicUnfiltered = PlanetHazardModel.RunExposure(toxic, Ship, EnvironmentalControls.None, 300.0, 0.5);
        PlanetHazardState toxicFiltered = PlanetHazardModel.RunExposure(
            toxic,
            Ship,
            new EnvironmentalControls(ToxicFilter: true),
            300.0,
            0.5);
        Assert.True(toxicUnfiltered.IsDestroyed);
        Assert.False(toxicFiltered.IsDestroyed);
        Assert.Equal(1.0, toxicFiltered.HullIntegrity01);

        AtmosphereProfile radioactive = AtmosphereProfile.DefaultFor(PlanetType.Radioactive);
        PlanetHazardState unshielded = PlanetHazardModel.RunExposure(radioactive, Ship, EnvironmentalControls.None, 120.0, 0.5);
        PlanetHazardState shielded = PlanetHazardModel.RunExposure(
            radioactive,
            Ship,
            new EnvironmentalControls(RadiationShielding: true),
            120.0,
            0.5);
        Assert.True(unshielded.IsDestroyed);
        Assert.False(shielded.IsDestroyed);
        Assert.Equal(1.0, shielded.HullIntegrity01);

        AtmosphereProfile ice = AtmosphereProfile.DefaultFor(PlanetType.Ice);
        PlanetHazardState frozen = PlanetHazardModel.RunExposure(ice, Ship, EnvironmentalControls.None, 1200.0, 0.5);
        PlanetHazardState warmed = PlanetHazardModel.RunExposure(
            ice,
            Ship,
            new EnvironmentalControls(HeatingActive: true),
            1200.0,
            0.5);
        Assert.True(frozen.IsDestroyed);
        Assert.True(frozen.HullTemperatureK < Ship.MinHullTemperatureK);
        Assert.False(warmed.IsDestroyed);
        Assert.True(warmed.HullTemperatureK >= Ship.MinHullTemperatureK);
        Assert.True(warmed.HullTemperatureK < Ship.MaxHullTemperatureK);

        AtmosphereProfile earth = AtmosphereProfile.DefaultFor(PlanetType.Oceanic);
        PlanetHazardState benign = PlanetHazardModel.RunExposure(earth, Ship, EnvironmentalControls.None, 600.0, 0.5);
        Assert.False(benign.IsDestroyed);
        Assert.Equal(1.0, benign.HullIntegrity01);
        Assert.InRange(benign.HullTemperatureK, 250.0, 340.0);
    }

    [Fact]
    public void GasGiant_BuoyancyStopsDefaultShip_BeforeCrush_AndHeavyShipIsCrushed()
    {
        AtmosphereProfile gas = AtmosphereProfile.DefaultFor(PlanetType.GasGiant);

        GasGiantEnvelope atSurface = PlanetHazardModel.EvaluateGasGiant(gas, Ship, 0.0);
        GasGiantEnvelope at1000 = PlanetHazardModel.EvaluateGasGiant(gas, Ship, 1000.0);
        Assert.True(atSurface.PressureKPa > at1000.PressureKPa);
        Assert.True(atSurface.DensityKgM3 > at1000.DensityKgM3);
        Assert.True(atSurface.NeutralBuoyancyAltitudeKm > atSurface.CrushAltitudeKm);
        AtmosphereTestKit.AssertClose(atSurface.NeutralBuoyancyAltitudeKm, atSurface.EffectiveLimitAltitudeKm, 1e-9);
        Assert.False(atSurface.IsCrushed);
        Assert.False(atSurface.IsBeingPushedOut);
        Assert.Equal(0.0, atSurface.PushOutAccelerationMps2);

        GasGiantEnvelope shallow = PlanetHazardModel.EvaluateGasGiant(gas, Ship, atSurface.NeutralBuoyancyAltitudeKm + 10.0);
        Assert.False(shallow.IsBeingPushedOut);
        Assert.Equal(0.0, shallow.PushOutAccelerationMps2);

        GasGiantEnvelope atLimit = PlanetHazardModel.EvaluateGasGiant(gas, Ship, atSurface.NeutralBuoyancyAltitudeKm - 1.0);
        Assert.True(atLimit.IsBeingPushedOut);
        Assert.True(atLimit.PushOutAccelerationMps2 > 0.0);
        Assert.True(atLimit.DepthMarginKm < 0.0);
        Assert.False(atLimit.IsCrushed);

        GasGiantEnvelope deep = PlanetHazardModel.EvaluateGasGiant(gas, Ship, -80.0);
        Assert.True(deep.IsCrushed);
        Assert.True(deep.PressureRatio > 1.0);
        Assert.True(deep.PushOutAccelerationMps2 > atLimit.PushOutAccelerationMps2);

        // Монотонность по глубине и непрерывность выталкивания около нейтральной плавучести.
        double previousPressure = -1.0;
        double previousPush = -1.0;
        for (double h = 100.0; h >= -100.0; h -= 5.0)
        {
            GasGiantEnvelope envelope = PlanetHazardModel.EvaluateGasGiant(gas, Ship, h);
            Assert.True(envelope.PressureKPa >= previousPressure * (1.0 - 1e-9));
            Assert.True(envelope.PushOutAccelerationMps2 >= previousPush - 1e-9);
            previousPressure = envelope.PressureKPa;
            previousPush = envelope.PushOutAccelerationMps2;
        }

        double nearLeft = PlanetHazardModel.EvaluateGasGiant(gas, Ship, atSurface.NeutralBuoyancyAltitudeKm - 1e-4).PushOutAccelerationMps2;
        double nearRight = PlanetHazardModel.EvaluateGasGiant(gas, Ship, atSurface.NeutralBuoyancyAltitudeKm + 1e-4).PushOutAccelerationMps2;
        Assert.True(nearLeft < 0.01);
        Assert.True(Math.Abs(nearLeft - nearRight) < 0.01);

        ShipAtmosphereProfile heavy = Ship with { BuoyantDensityKgM3 = 50.0 };
        GasGiantEnvelope heavyEnvelope = PlanetHazardModel.EvaluateGasGiant(gas, heavy, -80.0);
        Assert.True(heavyEnvelope.CrushAltitudeKm > heavyEnvelope.NeutralBuoyancyAltitudeKm);
        AtmosphereTestKit.AssertClose(heavyEnvelope.CrushAltitudeKm, heavyEnvelope.EffectiveLimitAltitudeKm, 1e-9);
        Assert.True(heavyEnvelope.IsCrushed);

        PlanetHazardState initial = PlanetHazardState.Initial(heavy);
        PlanetHazardState crushed = PlanetHazardModel.RunExposure(
            gas,
            heavy,
            EnvironmentalControls.None,
            600.0,
            0.5,
            altitudeKm: -80.0);
        Assert.True(crushed.IsDestroyed);
        Assert.Equal(0.0, crushed.HullIntegrity01);
        Assert.True(crushed.ElapsedSeconds > 0.0 && crushed.ElapsedSeconds < 600.0);
        Assert.True(double.IsFinite(crushed.HullTemperatureK));
        Assert.True(double.IsFinite(initial.HullTemperatureK));
    }

    [Fact]
    public void GasGiantEnvelope_IsMonotonicAndContinuous_AndSolidWorldsDoNotPushOut()
    {
        AtmosphereProfile gas = AtmosphereProfile.DefaultFor(PlanetType.GasGiant);
        double previousDensity = -1.0;
        double previousBuoyancy = -1.0;
        for (int i = 0; i <= 100; i++)
        {
            double altitude = 200.0 - i * 4.0;
            GasGiantEnvelope envelope = PlanetHazardModel.EvaluateGasGiant(gas, Ship, altitude);
            Assert.True(envelope.DensityKgM3 >= previousDensity * (1.0 - 1e-9));
            Assert.True(envelope.BuoyancyRatio >= previousBuoyancy * (1.0 - 1e-9));
            Assert.True(double.IsFinite(envelope.PushOutAccelerationMps2));
            previousDensity = envelope.DensityKgM3;
            previousBuoyancy = envelope.BuoyancyRatio;
        }

        AtmosphereProfile earth = AtmosphereProfile.DefaultFor(PlanetType.Oceanic);
        GasGiantEnvelope earthEnvelope = PlanetHazardModel.EvaluateGasGiant(earth, Ship, 0.0);
        Assert.Equal(0.0, earthEnvelope.PushOutAccelerationMps2);
        Assert.False(earthEnvelope.IsBeingPushedOut);
    }

    [Fact]
    public void Advisor_AssessesHazardsRisksAndPreparationRecommendations()
    {
        ShipAtmosphereProfile ship = Ship;

        LandingAssessment oceanic = LandingAdvisor.Assess(AtmosphereProfile.DefaultFor(PlanetType.Oceanic), ship);
        Assert.True(oceanic.CanLand);
        Assert.True(oceanic.RiskLevel <= LandingRiskLevel.Caution);
        Assert.True((oceanic.RecommendedPreparations & PreparationAction.ReinforcedHeatShield) != 0);
        LandingAssessment oceanicReady = LandingAdvisor.Assess(
            AtmosphereProfile.DefaultFor(PlanetType.Oceanic),
            ship,
            new EnvironmentalControls(ReinforcedHeatShield: true));
        Assert.Equal(LandingRiskLevel.Safe, oceanicReady.RiskLevel);
        Assert.True(oceanicReady.IsPrepared);

        LandingAssessment volcanic = LandingAdvisor.Assess(AtmosphereProfile.DefaultFor(PlanetType.Volcanic), ship);
        Assert.True(volcanic.CanLand);
        Assert.True((volcanic.Hazards & HazardKind.SurfaceHeat) != 0);
        Assert.True((volcanic.RecommendedPreparations & PreparationAction.Cooling) != 0);
        Assert.True(volcanic.RiskLevel >= LandingRiskLevel.Dangerous);
        Assert.True(volcanic.EquilibriumHullTemperatureK > ship.MaxHullTemperatureK);
        LandingAssessment volcanicCooled = LandingAdvisor.Assess(
            AtmosphereProfile.DefaultFor(PlanetType.Volcanic),
            ship,
            new EnvironmentalControls(CoolingActive: true, ThermalInsulation: true, ReinforcedHeatShield: true));
        Assert.True(volcanicCooled.RiskScore01 < volcanic.RiskScore01);
        Assert.True(volcanicCooled.RiskLevel <= LandingRiskLevel.Caution);
        Assert.True(volcanicCooled.EquilibriumHullTemperatureK < ship.MaxHullTemperatureK);

        LandingAssessment gas = LandingAdvisor.Assess(AtmosphereProfile.DefaultFor(PlanetType.GasGiant), ship);
        Assert.False(gas.CanLand);
        Assert.Equal(LandingRiskLevel.Lethal, gas.RiskLevel);
        Assert.True((gas.Hazards & HazardKind.Crush) != 0);
        Assert.True((gas.RecommendedPreparations & PreparationAction.PressureHull) != 0);
        Assert.Equal(1.0, gas.RiskScore01);
        LandingAssessment gasPrepared = LandingAdvisor.Assess(
            AtmosphereProfile.DefaultFor(PlanetType.GasGiant),
            ship,
            new EnvironmentalControls(ReinforcedHeatShield: true, RadiationShielding: true));
        Assert.False(gasPrepared.CanLand);
        Assert.Equal(LandingRiskLevel.Lethal, gasPrepared.RiskLevel);

        LandingAssessment rocky = LandingAdvisor.Assess(AtmosphereProfile.DefaultFor(PlanetType.Rocky), ship);
        Assert.True(rocky.CanLand);
        Assert.Equal(0.0, rocky.EntryHeatRisk01);
        Assert.True((rocky.Hazards & HazardKind.EntryHeating) == 0);
        Assert.True((rocky.Hazards & HazardKind.Radiation) != 0);
        Assert.True((rocky.RecommendedPreparations & PreparationAction.RadiationShielding) != 0);
        LandingAssessment rockyShielded = LandingAdvisor.Assess(
            AtmosphereProfile.DefaultFor(PlanetType.Rocky),
            ship,
            new EnvironmentalControls(RadiationShielding: true));
        Assert.Equal(LandingRiskLevel.Safe, rockyShielded.RiskLevel);

        LandingAssessment toxic = LandingAdvisor.Assess(AtmosphereProfile.DefaultFor(PlanetType.Toxic), ship);
        Assert.True(toxic.CanLand);
        Assert.True((toxic.Hazards & HazardKind.Toxicity) != 0);
        Assert.True((toxic.RecommendedPreparations & PreparationAction.ToxicFilter) != 0);
        Assert.True(toxic.RiskLevel >= LandingRiskLevel.Dangerous);
        LandingAssessment toxicFiltered = LandingAdvisor.Assess(
            AtmosphereProfile.DefaultFor(PlanetType.Toxic),
            ship,
            new EnvironmentalControls(ToxicFilter: true, ReinforcedHeatShield: true));
        Assert.True(toxicFiltered.RiskLevel <= LandingRiskLevel.Caution);

        LandingAssessment radioactive = LandingAdvisor.Assess(AtmosphereProfile.DefaultFor(PlanetType.Radioactive), ship);
        Assert.True(radioactive.CanLand);
        Assert.True((radioactive.Hazards & HazardKind.Radiation) != 0);
        Assert.True((radioactive.RecommendedPreparations & PreparationAction.RadiationShielding) != 0);
        LandingAssessment radioactiveShielded = LandingAdvisor.Assess(
            AtmosphereProfile.DefaultFor(PlanetType.Radioactive),
            ship,
            new EnvironmentalControls(RadiationShielding: true, ReinforcedHeatShield: true));
        Assert.True(radioactiveShielded.RiskLevel <= LandingRiskLevel.Caution);

        LandingAssessment ice = LandingAdvisor.Assess(AtmosphereProfile.DefaultFor(PlanetType.Ice), ship);
        Assert.True(ice.CanLand);
        Assert.True((ice.Hazards & HazardKind.SurfaceCold) != 0);
        Assert.True((ice.RecommendedPreparations & PreparationAction.Heating) != 0);
        Assert.True((ice.RecommendedPreparations & PreparationAction.ThermalInsulation) != 0);
        LandingAssessment iceWarmed = LandingAdvisor.Assess(
            AtmosphereProfile.DefaultFor(PlanetType.Ice),
            ship,
            new EnvironmentalControls(HeatingActive: true, ThermalInsulation: true));
        Assert.Equal(LandingRiskLevel.Safe, iceWarmed.RiskLevel);

        // Детерминированность и независимость от подготовки для списка опасностей.
        LandingAssessment again = LandingAdvisor.Assess(AtmosphereProfile.DefaultFor(PlanetType.Volcanic), ship);
        Assert.Equal(volcanic, again);

        Assert.Throws<ArgumentNullException>(() => LandingAdvisor.Assess(null!, ship));
        Assert.Throws<ArgumentNullException>(() => LandingAdvisor.Assess(AtmosphereProfile.DefaultFor(PlanetType.Oceanic), null!));
    }

    [Fact]
    public void Step_IsContinuousAndRespectsInvalidDeltaAndDestroyedState()
    {
        AtmosphereProfile earth = AtmosphereProfile.DefaultFor(PlanetType.Oceanic);
        PlanetHazardState initial = PlanetHazardState.Initial(Ship);
        Assert.Equal(Ship.InitialHullTemperatureK, initial.HullTemperatureK);
        Assert.Equal(1.0, initial.HullIntegrity01);
        Assert.Equal(Ship.AblatorMassKg, initial.AblatorMassKg);

        PlanetHazardStep zero = PlanetHazardModel.Step(earth, Ship, initial, 0.0, 0.0);
        Assert.Equal(initial, zero.State);
        PlanetHazardStep negative = PlanetHazardModel.Step(earth, Ship, initial, -5.0, 0.0);
        Assert.Equal(initial, negative.State);
        PlanetHazardStep nan = PlanetHazardModel.Step(earth, Ship, initial, double.NaN, 0.0);
        Assert.Equal(initial, nan.State);

        PlanetHazardState destroyed = initial with { HullIntegrity01 = 0.0, IsDestroyed = true };
        PlanetHazardStep afterDestroyed = PlanetHazardModel.Step(earth, Ship, destroyed, 10.0, 0.0);
        Assert.Equal(destroyed, afterDestroyed.State);
        Assert.Equal(0.0, afterDestroyed.HullDamagePerSec);

        // Дробление шага: результат при большом dt и при подшагах близок и конечен.
        PlanetHazardState bigStep = PlanetHazardModel.Step(earth, Ship, initial, 10.0, 0.0).State;
        PlanetHazardState manySteps = PlanetHazardModel.RunExposure(earth, Ship, EnvironmentalControls.None, 10.0, 0.25);
        AtmosphereTestKit.AssertClose(bigStep.HullTemperatureK, manySteps.HullTemperatureK, 1e-9);
        AtmosphereTestKit.AssertClose(bigStep.HullIntegrity01, manySteps.HullIntegrity01, 1e-9);

        // Непрерывность экспозиции по высоте у поверхности.
        PlanetHazardExposure ground = PlanetHazardModel.Evaluate(earth, Ship, Ship.InitialHullTemperatureK, 0.0);
        PlanetHazardExposure nearGround = PlanetHazardModel.Evaluate(earth, Ship, Ship.InitialHullTemperatureK, 0.001);
        Assert.True(Math.Abs(ground.SurfaceInfluence01 - nearGround.SurfaceInfluence01) < 1e-4);
        Assert.True(Math.Abs(ground.PressureKPa - nearGround.PressureKPa) < 1.0);

        Assert.Throws<ArgumentOutOfRangeException>(() => PlanetHazardModel.RunExposure(earth, Ship, EnvironmentalControls.None, -1.0, 0.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => PlanetHazardModel.RunExposure(earth, Ship, EnvironmentalControls.None, 10.0, 0.0));
        Assert.Throws<ArgumentNullException>(() => PlanetHazardModel.Evaluate(null!, Ship, 300.0, 0.0));
        Assert.Throws<ArgumentNullException>(() => PlanetHazardModel.Evaluate(earth, null!, 300.0, 0.0));
    }

    [Fact]
    public void PlanetHazardState_ClampsAndHandlesCustomProfiles()
    {
        PlanetHazardState state = PlanetHazardState.Initial(Ship);
        Assert.Equal(Ship.InitialHullTemperatureK, state.HullTemperatureK);
        PlanetHazardState destroyed = state with { HullIntegrity01 = 0.0, IsDestroyed = true };
        PlanetHazardStep step = PlanetHazardModel.StepWithEntry(
            AtmosphereProfile.DefaultFor(PlanetType.Oceanic),
            Ship,
            destroyed,
            1.0,
            25.0,
            EnvironmentalControls.None,
            AtmosphericEntryModel.Sample(AtmosphereProfile.DefaultFor(PlanetType.Oceanic), 25.0, 10.0, 90.0));
        Assert.Equal(destroyed, step.State);

        // Вход с большой скоростью без охлаждения/щита должен быстро повреждать корпус.
        AtmosphereProfile venusLike = AtmosphereProfile.DefaultFor(PlanetType.Toxic);
        AtmosphericEntrySample severe = AtmosphericEntryModel.Sample(venusLike, 25.0, 14.0, 90.0);
        Assert.True(severe.HullDamagePerSec > 0.0);
        PlanetHazardState hot = PlanetHazardState.Initial(Ship);
        PlanetHazardState burned = PlanetHazardModel.RunExposure(venusLike, Ship, EnvironmentalControls.None, 500.0, 1.0);
        Assert.True(burned.IsDestroyed);

        PlanetHazardState hotEntry = state;
        for (int i = 0; i < 60 && !hotEntry.IsDestroyed; i++)
        {
            hotEntry = PlanetHazardModel.StepWithEntry(
                AtmosphereProfile.DefaultFor(PlanetType.Oceanic),
                Ship,
                hotEntry,
                1.0,
                25.0,
                EnvironmentalControls.None,
                AtmosphericEntryModel.Sample(AtmosphereProfile.DefaultFor(PlanetType.Oceanic), 25.0, 14.0, 90.0)).State;
        }

        Assert.True(hotEntry.IsDestroyed);
        Assert.True(hotEntry.AblatorMassKg < hot.AblatorMassKg);
    }
}
