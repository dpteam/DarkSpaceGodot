using System;
using System.Linq;
using DarkSpace.Core.Chemistry;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class ChemistryProtectionTests
{
    [Fact]
    public void ProtectionCatalog_ContainsSuitAndShipProfilesWithUniqueIds()
    {
        Assert.True(ProtectionCatalog.All.Count >= 6);
        var ids = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (ProtectionProfile profile in ProtectionCatalog.All)
        {
            Assert.True(ids.Add(profile.Id));
            Assert.False(string.IsNullOrWhiteSpace(profile.DisplayName));
            Assert.NotEmpty(profile.ShieldingLayers);
            Assert.Equal(HazardKind.Radiation, profile.Radiation.Kind);
            Assert.Equal(HazardKind.Cold, profile.Cold.Kind);
            Assert.Equal(HazardKind.Heat, profile.Heat.Kind);
            Assert.Equal(HazardKind.Toxicity, profile.Toxicity.Kind);
            Assert.NotNull(ProtectionCatalog.Get(profile.Id.ToUpperInvariant()));
        }

        Assert.True(ProtectionCatalog.Get("suit-basic")!.DisplayName.Length > 0);
        Assert.False(ProtectionCatalog.Get("suit-basic")!.IsShip);
        Assert.True(ProtectionCatalog.Get("ship-basic")!.IsShip);
        Assert.NotNull(ProtectionCatalog.Get("suit-radiation"));
        Assert.NotNull(ProtectionCatalog.Get("ship-radiation"));
        Assert.Null(ProtectionCatalog.Get("unknown"));
        Assert.Null(ProtectionCatalog.Get(null));
        Assert.False(ProtectionCatalog.TryGet("unknown", out _));
        Assert.True(ProtectionCatalog.TryGet("suit-cold", out ProtectionProfile? cold));
        Assert.NotNull(cold);
    }

    [Fact]
    public void ColdAndHeat_ResistanceThresholdEnergyPenaltyAndNoEnergyFallback()
    {
        ProtectionProfile basic = ProtectionCatalog.Get("suit-basic")!;
        ProtectionProfile insulated = ProtectionCatalog.Get("suit-cold")!;
        ProtectionProfile thermal = ProtectionCatalog.Get("suit-heat")!;

        ProtectionEffect warm = basic.EvaluateCold(20.0);
        Assert.False(warm.IsActive);
        Assert.Equal(0.0, warm.RawSeverity);
        Assert.Equal(0.0, warm.EnergyCostPerSecond);
        Assert.Equal(20.0, warm.EffectiveLevel);

        ProtectionEffect basicCold = basic.EvaluateCold(-40.0);
        Assert.True(basicCold.IsActive);
        Assert.Equal(30.0, basicCold.RawSeverity, 9);
        Assert.Equal(30.0 * 0.65, basicCold.ResidualSeverity, 9);
        Assert.Equal(-10.0 - (30.0 * 0.65), basicCold.EffectiveLevel, 9);
        Assert.Equal(0.10, basicCold.EnergyCostPerSecond, 12);
        Assert.Equal(0.35, basicCold.EffectiveResistance01, 12);

        ProtectionEffect insulatedCold = insulated.EvaluateCold(-40.0);
        Assert.True(insulatedCold.IsActive);
        Assert.True(insulatedCold.ResidualSeverity < basicCold.ResidualSeverity);
        Assert.True(insulatedCold.EffectiveLevel > basicCold.EffectiveLevel);
        Assert.True(insulatedCold.EnergyCostPerSecond > basicCold.EnergyCostPerSecond);
        Assert.Equal(0.10, insulatedCold.Penalty01, 12);

        ProtectionEffect noEnergy = insulated.EvaluateCold(-40.0, energyAvailable: false);
        Assert.False(noEnergy.IsActive);
        Assert.Equal(-40.0, noEnergy.EffectiveLevel, 9);
        Assert.Equal(30.0, noEnergy.ResidualSeverity, 9);
        Assert.Equal(0.0, noEnergy.EnergyCostPerSecond);
        Assert.Equal(0.0, noEnergy.Penalty01);

        ProtectionEffect basicHeat = basic.EvaluateHeat(70.0);
        Assert.True(basicHeat.IsActive);
        Assert.Equal(25.0, basicHeat.RawSeverity, 9);
        Assert.Equal(45.0 + (25.0 * 0.75), basicHeat.EffectiveLevel, 9);
        ProtectionEffect thermalHeat = thermal.EvaluateHeat(70.0);
        Assert.True(thermalHeat.IsActive);
        Assert.True(thermalHeat.ResidualSeverity < basicHeat.ResidualSeverity);
        Assert.Equal(0.80, thermalHeat.EffectiveResistance01, 12);
        Assert.True(thermalHeat.EnergyCostPerSecond > basicHeat.EnergyCostPerSecond);
        Assert.Equal(0.10, thermalHeat.Penalty01, 12);

        ProtectionEffect comfortable = basic.EvaluateHeat(30.0);
        Assert.False(comfortable.IsActive);
        Assert.Equal(30.0, comfortable.EffectiveLevel);

        ProtectionEffect tox = basic.EvaluateToxicity(0.8);
        Assert.True(tox.IsActive);
        Assert.Equal(0.7, tox.RawSeverity, 9);
        Assert.Equal(0.1 + (0.7 * 0.8), tox.EffectiveLevel, 9);
        Assert.Equal(0.02, tox.EnergyCostPerSecond, 12);
        Assert.False(basic.EvaluateToxicity(0.05).IsActive);
    }

    [Fact]
    public void RadiationProtection_UsesLayersAndActiveResistance()
    {
        ProtectionProfile basic = ProtectionCatalog.Get("suit-basic")!;
        ProtectionProfile radiation = ProtectionCatalog.Get("suit-radiation")!;
        ProtectionProfile shipBasic = ProtectionCatalog.Get("ship-basic")!;
        ProtectionProfile shipRad = ProtectionCatalog.Get("ship-radiation")!;

        double basicTransmission = basic.RadiationTransmission(RadiationKind.Gamma);
        double radTransmission = radiation.RadiationTransmission(RadiationKind.Gamma);
        Assert.True(radTransmission < basicTransmission);
        Assert.True(radTransmission > 0.0 && radTransmission < 1.0);
        Assert.True(shipRad.RadiationTransmission(RadiationKind.Gamma) < shipBasic.RadiationTransmission(RadiationKind.Gamma));

        double rawDose = 0.1; // Зв/ч
        double effectiveDoseBasic = basic.EffectiveDoseRate(rawDose);
        Assert.Equal(rawDose * basicTransmission, effectiveDoseBasic, 12);
        Assert.Equal(0.0, basic.EffectiveDoseRate(-1.0));
        Assert.Equal(0.0, basic.EffectiveDoseRate(double.NaN));

        ProtectionEffect basicEffect = basic.EvaluateRadiationDose(rawDose);
        ProtectionEffect radEffect = radiation.EvaluateRadiationDose(rawDose);
        Assert.True(basicEffect.IsActive);
        Assert.True(radEffect.IsActive);
        Assert.True(basicEffect.EffectiveLevel < effectiveDoseBasic);
        Assert.True(radEffect.EffectiveLevel < basicEffect.EffectiveLevel);
        Assert.True(radEffect.EnergyCostPerSecond > basicEffect.EnergyCostPerSecond);
        Assert.Equal(0.15, radEffect.Penalty01, 12);
        Assert.Equal(0.85 + 0.0, radEffect.EffectiveResistance01, 12);

        ProtectionEffect background = basic.EvaluateRadiationDose(0.0);
        Assert.False(background.IsActive);
        Assert.Equal(0.0, background.EffectiveLevel);
        ProtectionEffect belowThreshold = basic.Evaluate(HazardKind.Radiation, 1e-7);
        Assert.False(belowThreshold.IsActive);
        Assert.Equal(1e-7, belowThreshold.EffectiveLevel, 12);
        ProtectionEffect belowThresholdLayered = basic.EvaluateRadiationDose(1e-7);
        Assert.False(belowThresholdLayered.IsActive);
        Assert.Equal(1e-7 * basic.RadiationTransmission(RadiationKind.Gamma), belowThresholdLayered.EffectiveLevel, 12);

        ProtectionEffect noEnergy = radiation.EvaluateRadiationDose(rawDose, RadiationKind.Gamma, energyAvailable: false);
        Assert.False(noEnergy.IsActive);
        Assert.Equal(radiation.EffectiveDoseRate(rawDose), noEnergy.EffectiveLevel, 12);
        Assert.Equal(0.0, noEnergy.EnergyCostPerSecond);

        // Физические слои: тяжёлый скафандр лучше защищает от альфы, чем от гаммы.
        Assert.True(radiation.RadiationTransmission(RadiationKind.Alpha) < radiation.RadiationTransmission(RadiationKind.Gamma));
    }

    [Fact]
    public void Protection_BonusPenaltyClampsAndEvaluateAll()
    {
        var resistance = new HazardResistance(HazardKind.Radiation, 0.30, 0.0, 0.5, 0.2, 0.2);
        Assert.Equal(0.50, resistance.EffectiveResistance01, 12);
        var bonusProfile = new ProtectionProfile(
            "test-bonus",
            "Тестовый профиль",
            false,
            new[] { new ShieldingLayer(MediumKind.Vacuum, 1.0) },
            resistance,
            new HazardResistance(HazardKind.Cold, double.NaN, double.NaN, double.PositiveInfinity, double.NaN, 5.0),
            new HazardResistance(HazardKind.Heat, -5.0, 45.0, -10.0, -1.0, -1.0),
            new HazardResistance(HazardKind.Toxicity, 2.0, 0.1, 0.0, 2.0, 2.0));

        ProtectionEffect rad = bonusProfile.Evaluate(HazardKind.Radiation, 1.0);
        Assert.True(rad.IsActive);
        Assert.Equal(0.5, rad.ResidualSeverity, 12);
        Assert.Equal(0.50, rad.EffectiveResistance01, 12);
        Assert.Equal(0.2, rad.Penalty01, 12);
        Assert.Equal(0.2, rad.Bonus01, 12);
        Assert.Equal(0.5, rad.EnergyCostPerSecond, 12);

        ProtectionEffect weirdCold = bonusProfile.EvaluateCold(-50.0);
        Assert.True(weirdCold.IsActive);
        Assert.Equal(0.99, weirdCold.EffectiveResistance01, 12);
        Assert.Equal(0.5, weirdCold.ResidualSeverity, 12);
        Assert.Equal(-0.5, weirdCold.EffectiveLevel, 12);
        Assert.Equal(0.0, weirdCold.EnergyCostPerSecond);

        ProtectionEffect weirdHeat = bonusProfile.EvaluateHeat(50.0);
        Assert.False(weirdHeat.IsActive);
        Assert.Equal(50.0, weirdHeat.EffectiveLevel);

        ProtectionEffect capped = bonusProfile.EvaluateToxicity(0.6);
        Assert.True(capped.IsActive);
        Assert.Equal(0.99, capped.EffectiveResistance01, 12);
        Assert.Equal(0.1 + (0.5 * 0.01), capped.EffectiveLevel, 9);
        Assert.Equal(0.0, capped.EnergyCostPerSecond);

        ProtectionEffect nanLevel = bonusProfile.Evaluate(HazardKind.Heat, double.NaN);
        Assert.False(nanLevel.IsActive);

        ProtectionProfile real = ProtectionCatalog.Get("suit-heat")!;
        var all = real.EvaluateAll(80.0, 1.0e-3, 0.9);
        Assert.Equal(4, all.Count);
        Assert.Equal(HazardKind.Radiation, all[0].Kind);
        Assert.Equal(HazardKind.Cold, all[1].Kind);
        Assert.Equal(HazardKind.Heat, all[2].Kind);
        Assert.Equal(HazardKind.Toxicity, all[3].Kind);
        double sum = all.Sum(e => e.EnergyCostPerSecond);
        Assert.Equal(sum, real.TotalEnergyCostPerSecond(80.0, 1.0e-3, 0.9), 9);
        Assert.True(sum > 0.0);
        Assert.Equal(0.0, real.TotalEnergyCostPerSecond(20.0, 0.0, 0.0, energyAvailable: true));
        Assert.Equal(0.0, real.TotalEnergyCostPerSecond(80.0, 1.0e-3, 0.9, energyAvailable: false));
        Assert.All(real.EvaluateAll(80.0, 1.0e-3, 0.9, energyAvailable: false), e => Assert.False(e.IsActive));
    }

    [Fact]
    public void ItemRadiationEstimator_ScalesWithOriginMaterialIsotopeAndDistance()
    {
        ItemRadiationProfile clean = ItemRadiationEstimator.Estimate(0.0, "steel", null, 5.0);
        Assert.Equal(0.0, clean.ActivityBq);
        Assert.Equal(0.0, clean.DoseRateAtOneMeterSvPerHour);
        Assert.Equal(0.0, clean.DoseRateAtDistanceSvPerHour);
        Assert.False(clean.RequiresShielding);
        Assert.Equal(0.0, clean.RequiredResistance01);

        ItemRadiationProfile uranium = ItemRadiationEstimator.Estimate(0.9, "uranium", null, 10.0, 1.0);
        Assert.True(uranium.ActivityBq > 0.0);
        Assert.True(uranium.DoseRateAtDistanceSvPerHour > 0.0);
        Assert.Equal(RadiationKind.Gamma, uranium.Kind);
        ItemRadiationProfile closer = ItemRadiationEstimator.Estimate(0.9, "uranium", null, 10.0, 0.1);
        Assert.Equal(uranium.DoseRateAtDistanceSvPerHour * 100.0, closer.DoseRateAtDistanceSvPerHour, 9);
        Assert.True(closer.DoseRateAtOneMeterSvPerHour == uranium.DoseRateAtOneMeterSvPerHour);
        Assert.True(closer.RequiresShielding);
        Assert.True(closer.RequiredResistance01 > uranium.RequiredResistance01);
        Assert.InRange(closer.RequiredResistance01, 0.0, 0.99);

        Assert.True(ItemRadiationEstimator.MaterialActivityFactor("uranium") > ItemRadiationEstimator.MaterialActivityFactor("granite"));
        Assert.True(ItemRadiationEstimator.MaterialActivityFactor("granite") > ItemRadiationEstimator.MaterialActivityFactor("soil"));
        Assert.True(ItemRadiationEstimator.MaterialActivityFactor("soil") > ItemRadiationEstimator.MaterialActivityFactor("steel"));
        Assert.Equal(1.0, ItemRadiationEstimator.MaterialActivityFactor("unknown"));
        Assert.Equal(1.0, ItemRadiationEstimator.MaterialActivityFactor(null));

        ItemRadiationProfile isotopeItem = ItemRadiationEstimator.Estimate(0.0, null, "Co-60", 1.0, 1.0);
        double specific = RadionuclideCatalog.SpecificActivityBqPerKg("Co-60");
        Assert.Equal(specific, isotopeItem.ActivityBq, 0);
        Assert.True(isotopeItem.DoseRateAtOneMeterSvPerHour > 0.0);
        Assert.Equal(RadiationKind.Gamma, isotopeItem.Kind);
        Assert.True(isotopeItem.RequiresShielding);
        Assert.True(isotopeItem.RequiredResistance01 > 0.9);

        ItemRadiationProfile alphaIsotope = ItemRadiationEstimator.Estimate(0.0, null, "Pu-239", 1.0, 1.0);
        Assert.Equal(RadiationKind.Alpha, alphaIsotope.Kind);
        Assert.True(alphaIsotope.ActivityBq > 0.0);
        Assert.Equal(0.0, alphaIsotope.DoseRateAtOneMeterSvPerHour);
        Assert.False(alphaIsotope.RequiresShielding);
        Assert.True(alphaIsotope.ActivityBq > uranium.ActivityBq);

        ItemRadiationProfile sanitized = ItemRadiationEstimator.Estimate(double.NaN, "steel", null, double.NaN, 0.0);
        Assert.Equal(0.0, sanitized.PlaceRadiationLevel01);
        Assert.Equal(0.0, sanitized.MassKg);
        Assert.Equal(0.05, sanitized.DistanceMeters, 9);
        Assert.True(ItemRadiationEstimator.Estimate(5.0, "steel", null, 1.0).PlaceRadiationLevel01 == 1.0);
        Assert.True(ItemRadiationEstimator.Estimate(-1.0, "steel", null, 1.0).PlaceRadiationLevel01 == 0.0);
    }

    [Fact]
    public void RequiredResistanceForDoseRate_IsMonotonicAndClamped()
    {
        Assert.Equal(0.0, ItemRadiationEstimator.RequiredResistanceForDoseRate(0.0));
        Assert.Equal(0.0, ItemRadiationEstimator.RequiredResistanceForDoseRate(double.NaN));
        Assert.Equal(0.0, ItemRadiationEstimator.RequiredResistanceForDoseRate(1.0e-5));
        Assert.Equal(0.5, ItemRadiationEstimator.RequiredResistanceForDoseRate(2.0e-5), 9);
        double high = ItemRadiationEstimator.RequiredResistanceForDoseRate(1.0);
        Assert.InRange(high, 0.98, 0.99);
        Assert.Equal(0.99, ItemRadiationEstimator.RequiredResistanceForDoseRate(1.0e9), 9);
        Assert.Equal(0.5, ItemRadiationEstimator.RequiredResistanceForDoseRate(2.0e-5, 1.0e-5), 9);
        Assert.Equal(0.5, ItemRadiationEstimator.RequiredResistanceForDoseRate(2.0e-5, double.NaN), 9);
    }
}
