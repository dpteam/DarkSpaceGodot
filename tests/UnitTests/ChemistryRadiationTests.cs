using System;
using System.Collections.Generic;
using DarkSpace.Core.Chemistry;
using DarkSpace.Core.Data;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class ChemistryRadiationTests
{
    [Fact]
    public void DecayModel_HalfLifeAndActivityDecayAreDeterministic()
    {
        Assert.Equal(1.0, DecayModel.RemainingFraction(1000.0, 0.0), 12);
        Assert.Equal(0.5, DecayModel.RemainingFraction(1000.0, 1000.0), 12);
        Assert.Equal(0.25, DecayModel.RemainingFraction(1000.0, 2000.0), 12);
        Assert.Equal(0.125, DecayModel.RemainingFraction(1000.0, 3000.0), 9);
        Assert.Equal(1.0, DecayModel.RemainingFraction(double.PositiveInfinity, 1e9));
        Assert.Equal(1.0, DecayModel.RemainingFraction(double.NaN, 10.0));
        Assert.Equal(1.0, DecayModel.RemainingFraction(-5.0, 10.0));
        Assert.Equal(1.0, DecayModel.RemainingFraction(1000.0, double.NaN));
        Assert.Equal(1.0, DecayModel.RemainingFraction(1000.0, -10.0));
        Assert.Equal(0.0, DecayModel.RemainingFraction(1.0, 1.0e9));
        Assert.Equal(500.0, DecayModel.ActivityAfter(1000.0, 10.0, 10.0), 9);
        Assert.Equal(0.0, DecayModel.ActivityAfter(-5.0, 10.0, 10.0));
        Assert.Equal(0.0, DecayModel.ActivityAfter(double.NaN, 10.0, 10.0));
    }

    [Fact]
    public void RadionuclideCatalog_SpecificActivityMatchesNuclearPhysics()
    {
        double u235 = RadionuclideCatalog.SpecificActivityBqPerKg("U-235");
        double u238 = RadionuclideCatalog.SpecificActivityBqPerKg("U-238");
        double ra226 = RadionuclideCatalog.SpecificActivityBqPerKg("Ra-226");
        double co60 = RadionuclideCatalog.SpecificActivityBqPerKg("Co-60");
        double cs137 = RadionuclideCatalog.SpecificActivityBqPerKg("Cs-137");
        double i131 = RadionuclideCatalog.SpecificActivityBqPerKg("I-131");
        double h3 = RadionuclideCatalog.SpecificActivityBqPerKg("H-3");
        Assert.InRange(u235, 7.9e7, 8.1e7);
        Assert.InRange(u238, 1.2e7, 1.3e7);
        Assert.InRange(ra226, 3.5e13, 3.8e13);
        Assert.InRange(co60, 4.0e16, 4.3e16);
        Assert.InRange(cs137, 3.1e15, 3.3e15);
        Assert.InRange(i131, 4.5e18, 4.7e18);
        Assert.InRange(h3, 3.5e17, 3.7e17);
        Assert.Equal(0.0, RadionuclideCatalog.SpecificActivityBqPerKg("Fe-56"));
        Assert.Equal(0.0, RadionuclideCatalog.SpecificActivityBqPerKg("nonsense"));
        Assert.True(u235 > u238);
        Assert.True(co60 > cs137);

        Assert.True(RadionuclideCatalog.TryGet("Co-60", out RadionuclideData? co));
        Assert.Equal(RadiationKind.Gamma, co!.ExternalKind);
        Assert.True((co.DecayKind & RadiationKind.Gamma) != 0);
        Assert.True(co.GammaDoseConstantSvM2PerHourPerBq > 0);
        Assert.True(RadionuclideCatalog.TryGet("Cs-137", out _));
        Assert.True(RadionuclideCatalog.TryGet("I-131", out _));
        Assert.True(RadionuclideCatalog.TryGet("Pu-239", out RadionuclideData? pu));
        Assert.Equal(RadiationKind.Alpha, pu!.ExternalKind);
        Assert.True(RadionuclideCatalog.Resolve("U-238").SpecificActivityBqPerKg > 0);
        Assert.Throws<ArgumentException>(() => RadionuclideCatalog.Resolve("Fe-56"));
        Assert.Throws<ArgumentException>(() => RadionuclideCatalog.Resolve("Xx-99"));
        Assert.NotEmpty(RadionuclideCatalog.All);
    }

    [Fact]
    public void InverseSquareLaw_AndDistanceSanitization()
    {
        RadiationSource source = RadiationSource.FromMaterial("test", 1000.0, RadiationKind.Gamma, 1.0, "src");
        Assert.Equal(1.0, source.DoseRateAtDistanceSvPerHour(1.0), 12);
        Assert.Equal(0.25, source.DoseRateAtDistanceSvPerHour(2.0), 12);
        Assert.Equal(4.0, source.DoseRateAtDistanceSvPerHour(0.5), 12);
        Assert.Equal(1.0 / 9.0, source.DoseRateAtDistanceSvPerHour(3.0), 12);
        Assert.Equal(400.0, source.DoseRateAtDistanceSvPerHour(0.0), 9);
        Assert.Equal(400.0, source.DoseRateAtDistanceSvPerHour(-2.0), 9);
        Assert.Equal(400.0, source.DoseRateAtDistanceSvPerHour(double.NaN), 9);
        Assert.Equal(400.0, source.DoseRateAtDistanceSvPerHour(double.PositiveInfinity), 9);

        RadiationSource zero = RadiationSource.FromMaterial("zero", 0.0, RadiationKind.Gamma, double.NaN);
        Assert.Equal(0.0, zero.DoseRateAtDistanceSvPerHour(1.0));
        Assert.Equal(0.0, RadiationSource.FromMaterial("neg", -1.0, RadiationKind.Gamma, -5.0).DoseRateAtDistanceSvPerHour(1.0));
    }

    [Fact]
    public void RadiationSource_FromIsotopeAndDecayOverTime()
    {
        RadiationSource co60 = RadiationSource.FromIsotope("Co-60", 1.0e9);
        Assert.Equal(RadiationKind.Gamma, co60.Kind);
        Assert.Equal("Co-60", co60.IsotopeOrMaterialId);
        Assert.Equal(0.00035, co60.DoseRateAtDistanceSvPerHour(1.0), 9);
        Assert.Equal(0.0000875, co60.DoseRateAtDistanceSvPerHour(2.0), 9);
        Assert.Equal(co60.DoseRateAtOneMeterSvPerHour, co60.AfterTime(double.NaN).DoseRateAtOneMeterSvPerHour, 12);

        double halfLife = co60.HalfLifeSeconds;
        Assert.True(halfLife > 0.0 && double.IsFinite(halfLife));
        RadiationSource afterOne = co60.AfterTime(halfLife);
        Assert.Equal(co60.ActivityBq * 0.5, afterOne.ActivityBq, 3);
        Assert.Equal(co60.DoseRateAtOneMeterSvPerHour * 0.5, afterOne.DoseRateAtOneMeterSvPerHour, 12);
        RadiationSource afterTwo = co60.AfterTime(2.0 * halfLife);
        Assert.Equal(co60.ActivityBq * 0.25, afterTwo.ActivityBq, 3);

        RadiationSource pu = RadiationSource.FromIsotope("Pu-239", 1.0e6);
        Assert.Equal(RadiationKind.Alpha, pu.Kind);
        Assert.Equal(0.0, pu.DoseRateAtDistanceSvPerHour(1.0));
        Assert.True(pu.ActivityBq > 0);

        RadiationSource explicitBeta = RadiationSource.FromMaterial("beta", 1e8, RadiationKind.Beta, 1.0e-4);
        Assert.True(explicitBeta.DoseRateAtDistanceSvPerHour(1.0) > 0);
    }

    [Fact]
    public void Shielding_AttenuatesByRadiationKindMaterialAndThickness()
    {
        Assert.Equal(1.0, RadiationShielding.AttenuationFactor(RadiationKind.Gamma, MediumKind.Vacuum, 10.0));
        Assert.Equal(1.0, RadiationShielding.AttenuationFactor(RadiationKind.Gamma, MediumKind.Lead, 0.0));
        Assert.Equal(1.0, RadiationShielding.AttenuationFactor(RadiationKind.Gamma, MediumKind.Lead, -1.0));
        Assert.Equal(1.0, RadiationShielding.AttenuationFactor(RadiationKind.Gamma, MediumKind.Lead, double.NaN));
        Assert.Equal(1.0, RadiationShielding.AttenuationFactor(RadiationKind.None, MediumKind.Lead, 1.0));
        Assert.Equal(0.0, RadiationShielding.ArealDensityKgPerM2(MediumKind.Lead, double.NaN));

        double alphaSuit = RadiationShielding.AttenuationFactor(RadiationKind.Alpha, MediumKind.Spacesuit, 0.001);
        Assert.True(alphaSuit < 1e-9);
        double alphaAir = RadiationShielding.AttenuationFactor(RadiationKind.Alpha, MediumKind.Air, 0.1);
        Assert.True(alphaAir < 0.05);
        Assert.True(RadiationShielding.AttenuationFactor(RadiationKind.Alpha, MediumKind.Air, 1.0) < alphaAir);

        double betaSuit = RadiationShielding.AttenuationFactor(RadiationKind.Beta, MediumKind.Spacesuit, 0.002);
        Assert.True(betaSuit < 0.2);
        double betaMetal = RadiationShielding.AttenuationFactor(RadiationKind.Beta, MediumKind.Metal, 0.01);
        Assert.True(betaMetal < 0.01);

        double gammaLead5 = RadiationShielding.AttenuationFactor(RadiationKind.Gamma, MediumKind.Lead, 0.05);
        double gammaWater5 = RadiationShielding.AttenuationFactor(RadiationKind.Gamma, MediumKind.Water, 0.05);
        double gammaLead10 = RadiationShielding.AttenuationFactor(RadiationKind.Gamma, MediumKind.Lead, 0.10);
        Assert.InRange(gammaLead5, 0.004, 0.02);
        Assert.InRange(gammaWater5, 0.65, 0.75);
        Assert.True(gammaLead10 < gammaLead5);
        Assert.True(gammaLead5 < gammaWater5);
        Assert.True(RadiationShielding.AttenuationFactor(RadiationKind.Gamma, MediumKind.Regolith, 0.5) < 0.1);

        double neutronWater = RadiationShielding.AttenuationFactor(RadiationKind.Neutron, MediumKind.Water, 0.05);
        double neutronLeadThin = RadiationShielding.AttenuationFactor(RadiationKind.Neutron, MediumKind.Lead, 0.005);
        Assert.True(neutronWater < neutronLeadThin);
        Assert.True(RadiationShielding.HalfValueLayerKgPerM2(RadiationKind.Neutron, MediumKind.Water)
            < RadiationShielding.HalfValueLayerKgPerM2(RadiationKind.Neutron, MediumKind.Lead));

        var lead = new ShieldingLayer(MediumKind.Lead, 0.05);
        var suit = new ShieldingLayer(MediumKind.Spacesuit, 0.002);
        double single = RadiationShielding.Transmit(RadiationKind.Gamma, new[] { lead });
        double combined = RadiationShielding.Transmit(RadiationKind.Gamma, new[] { lead, suit });
        Assert.Equal(single, RadiationShielding.Transmit(RadiationKind.Gamma, new[] { lead }), 12);
        Assert.True(combined < single);
        Assert.Equal(1.0, RadiationShielding.Transmit(RadiationKind.Gamma, null));
        Assert.Equal(1.0, RadiationShielding.Transmit(RadiationKind.Gamma, Array.Empty<ShieldingLayer>()));

        double multi = RadiationShielding.AttenuationFactor(RadiationKind.Alpha | RadiationKind.Gamma, MediumKind.Spacesuit, 0.002);
        double alpha = RadiationShielding.AttenuationFactor(RadiationKind.Alpha, MediumKind.Spacesuit, 0.002);
        double gamma = RadiationShielding.AttenuationFactor(RadiationKind.Gamma, MediumKind.Spacesuit, 0.002);
        Assert.Equal((alpha + gamma) * 0.5, multi, 9);
    }

    [Fact]
    public void Shielding_ReducesSourceDoseByLayerProduct()
    {
        RadiationSource src = RadiationSource.FromMaterial("x", 1.0, RadiationKind.Gamma, 1.0);
        ShieldingLayer lead = new(MediumKind.Lead, 0.05);
        ShieldingLayer suit = new(MediumKind.Spacesuit, 0.002);
        double bare = src.DoseRateAtDistanceSvPerHour(1.0);
        double shielded = src.DoseRateAtDistanceSvPerHour(1.0, new[] { lead });
        double expected = bare * RadiationShielding.AttenuationFactor(RadiationKind.Gamma, MediumKind.Lead, 0.05);
        Assert.Equal(expected, shielded, 12);
        Assert.True(shielded < bare * 0.02);
        double both = src.DoseRateAtDistanceSvPerHour(2.0, new[] { lead, suit });
        double bothExpected = bare / 4.0
            * RadiationShielding.AttenuationFactor(RadiationKind.Gamma, MediumKind.Lead, 0.05)
            * RadiationShielding.AttenuationFactor(RadiationKind.Gamma, MediumKind.Spacesuit, 0.002);
        Assert.Equal(bothExpected, both, 12);
    }

    [Fact]
    public void RadiationField_BackgroundFromPlanetLevelAndSources()
    {
        RadiationField level = RadiationField.FromPlaceLevel(0.9);
        Assert.Equal(0.9, level.BackgroundDoseRateSvPerHour, 12);
        Assert.Equal(0.9, level.DoseRateAt(new Vector3D(10, 0, 0)), 12);
        Assert.Equal(1.0, RadiationField.FromPlaceLevel(5.0).BackgroundDoseRateSvPerHour);
        Assert.Equal(0.0, RadiationField.FromPlaceLevel(-1.0).BackgroundDoseRateSvPerHour);
        Assert.Equal(0.0, RadiationField.FromPlaceLevel(double.NaN).BackgroundDoseRateSvPerHour);
        Assert.Equal(0.0, RadiationField.Empty.DoseRateAt(Vector3D.Zero));

        var source = new PlacedRadiationSource(
            RadiationSource.FromMaterial("point", 1.0, RadiationKind.Gamma, 1.0, "p"),
            new Vector3D(0.0, 0.0, 0.0));
        var field = new RadiationField(0.01, RadiationKind.Gamma, new[] { source });
        Assert.Equal(1.01, field.DoseRateAt(new Vector3D(1, 0, 0)), 9);
        Assert.Equal(0.01 + 0.25, field.DoseRateAt(new Vector3D(2, 0, 0)), 9);
        Assert.Equal(0.01 + 1.0 / 25.0, field.DoseRateAt(new Vector3D(3, 4, 0)), 9);
        Assert.Equal(0.01 + 1.0 / (0.05 * 0.05), field.DoseRateAt(Vector3D.Zero), 6);

        ShieldingLayer lead = new(MediumKind.Lead, 0.05);
        double shielded = field.DoseRateAt(new Vector3D(1, 0, 0), new[] { lead });
        double trans = RadiationShielding.AttenuationFactor(RadiationKind.Gamma, MediumKind.Lead, 0.05);
        Assert.Equal(1.01 * trans, shielded, 9);
        Assert.True(double.IsFinite(field.DoseRateAt(new Vector3D(double.NaN, 0, 0))));

        var second = new PlacedRadiationSource(
            RadiationSource.FromMaterial("point2", 1.0, RadiationKind.Gamma, 1.0, "p2"),
            new Vector3D(2.0, 0.0, 0.0));
        var sum = new RadiationField(0.0, RadiationKind.Gamma, new[] { source, second });
        Assert.Equal(1.0 + 1.0, sum.DoseRateAt(new Vector3D(1, 0, 0)), 9);
    }

    [Fact]
    public void DoseThresholds_ClassifyArsAndEffectsData()
    {
        Assert.Equal(RadiationSicknessStage.None, RadiationDoseModel.ClassifyAcuteDose(0.0));
        Assert.Equal(RadiationSicknessStage.None, RadiationDoseModel.ClassifyAcuteDose(0.05));
        Assert.Equal(RadiationSicknessStage.None, RadiationDoseModel.ClassifyAcuteDose(-5.0));
        Assert.Equal(RadiationSicknessStage.None, RadiationDoseModel.ClassifyAcuteDose(double.NaN));
        Assert.Equal(RadiationSicknessStage.Prodromal, RadiationDoseModel.ClassifyAcuteDose(0.1));
        Assert.Equal(RadiationSicknessStage.Prodromal, RadiationDoseModel.ClassifyAcuteDose(0.5));
        Assert.Equal(RadiationSicknessStage.Mild, RadiationDoseModel.ClassifyAcuteDose(1.0));
        Assert.Equal(RadiationSicknessStage.Moderate, RadiationDoseModel.ClassifyAcuteDose(2.0));
        Assert.Equal(RadiationSicknessStage.Severe, RadiationDoseModel.ClassifyAcuteDose(4.0));
        Assert.Equal(RadiationSicknessStage.VerySevere, RadiationDoseModel.ClassifyAcuteDose(6.0));
        Assert.Equal(RadiationSicknessStage.Lethal, RadiationDoseModel.ClassifyAcuteDose(8.0));
        Assert.Equal(RadiationSicknessStage.Lethal, RadiationDoseModel.ClassifyAcuteDose(50.0));

        RadiationEffects none = RadiationDoseModel.EvaluateEffects(0.0);
        Assert.Equal(0.0, none.MortalityRisk01);
        Assert.False(none.IsLethal);
        Assert.False(string.IsNullOrWhiteSpace(none.Summary));
        RadiationEffects moderate = RadiationDoseModel.EvaluateEffects(3.0);
        RadiationEffects severe = RadiationDoseModel.EvaluateEffects(5.0);
        RadiationEffects lethal = RadiationDoseModel.EvaluateEffects(10.0);
        Assert.True(moderate.MortalityRisk01 > 0.0);
        Assert.True(severe.MortalityRisk01 > moderate.MortalityRisk01);
        Assert.True(lethal.IsLethal);
        Assert.Equal(1.0, lethal.MortalityRisk01, 9);
        Assert.True(severe.HealthDamagePerDay > moderate.HealthDamagePerDay);
        Assert.Equal(RadiationSicknessStage.None, RadiationDoseModel.EvaluateEffects(double.NaN).Stage);
    }

    [Fact]
    public void ExposureTick_AccumulatesDoseContaminationAndClamps()
    {
        var state = new RadiationExposureState();
        RadiationTickResult tick = RadiationDoseModel.Tick(state, 3.6, 1000.0, contaminationRateBqPerSec: 10.0);
        Assert.Equal(1.0, tick.NewAccumulatedDoseSv, 9);
        Assert.Equal(1.0, tick.DoseAddedSv, 9);
        Assert.Equal(10000.0, tick.ContaminationAddedBq, 6);
        Assert.Equal(10000.0, state.ContaminationBq, 6);
        Assert.Equal(RadiationSicknessStage.Mild, tick.Stage);
        Assert.False(tick.IsLethal);
        Assert.Equal(3.6, state.LastDoseRateSvPerHour, 12);

        RadiationDoseModel.Tick(state, 3.6, 1000.0);
        Assert.Equal(2.0, state.AccumulatedDoseSv, 9);
        Assert.Equal(RadiationSicknessStage.Moderate, RadiationDoseModel.ClassifyAcuteDose(state.AccumulatedDoseSv));

        double doseBefore = state.AccumulatedDoseSv;
        double contamBefore = state.ContaminationBq;
        RadiationTickResult invalidDt = RadiationDoseModel.Tick(state, 5.0, double.NaN, 100.0);
        Assert.Equal(0.0, invalidDt.DoseAddedSv);
        Assert.Equal(doseBefore, state.AccumulatedDoseSv);
        Assert.Equal(contamBefore, state.ContaminationBq);
        RadiationTickResult zeroDt = RadiationDoseModel.Tick(state, 5.0, 0.0);
        Assert.Equal(0.0, zeroDt.DoseAddedSv);

        RadiationDoseModel.Tick(state, -5.0, 100.0);
        Assert.Equal(doseBefore, state.AccumulatedDoseSv);
        RadiationDoseModel.Tick(state, double.NaN, 100.0);
        Assert.Equal(doseBefore, state.AccumulatedDoseSv);

        state.AccumulatedDoseSv = 999.0;
        state.ContaminationBq = RadiationExposureState.MaxContaminationBq;
        RadiationDoseModel.Tick(state, 100.0, 1000.0, 1e12);
        Assert.Equal(RadiationExposureState.MaxAccumulatedDoseSv, state.AccumulatedDoseSv);
        Assert.Equal(RadiationExposureState.MaxContaminationBq, state.ContaminationBq);

        state.AccumulatedDoseSv = double.NaN;
        state.ContaminationBq = double.PositiveInfinity;
        state.LastDoseRateSvPerHour = -1.0;
        state.Clamp();
        Assert.Equal(0.0, state.AccumulatedDoseSv);
        Assert.Equal(0.0, state.ContaminationBq);
        Assert.Equal(0.0, state.LastDoseRateSvPerHour);
    }

    [Fact]
    public void Contamination_DecontaminationAndDoseRates()
    {
        double alpha = RadiationDoseModel.ContaminationDoseRateSvPerHour(1000.0, RadiationKind.Alpha);
        double beta = RadiationDoseModel.ContaminationDoseRateSvPerHour(1000.0, RadiationKind.Beta);
        double gamma = RadiationDoseModel.ContaminationDoseRateSvPerHour(1000.0, RadiationKind.Gamma);
        double neutron = RadiationDoseModel.ContaminationDoseRateSvPerHour(1000.0, RadiationKind.Neutron);
        Assert.Equal(0.002, alpha, 9);
        Assert.Equal(0.00003, beta, 9);
        Assert.Equal(0.00001, gamma, 9);
        Assert.Equal(0.00001, neutron, 9);
        Assert.True(alpha > beta);
        Assert.True(beta > gamma);
        Assert.Equal(0.0, RadiationDoseModel.ContaminationDoseRateSvPerHour(-1.0, RadiationKind.Alpha));
        Assert.Equal(0.0, RadiationDoseModel.ContaminationDoseRateSvPerHour(double.NaN, RadiationKind.Alpha));
        Assert.Equal(0.0, RadiationDoseModel.ContaminationDoseRateSvPerHour(1000.0, RadiationKind.None));

        var state = new RadiationExposureState { ContaminationBq = 500.0 };
        double effective = RadiationDoseModel.GetEffectiveDoseRateSvPerHour(0.001, state, RadiationKind.Alpha);
        Assert.Equal(0.001 + 500.0 * RadiationDoseModel.AlphaContaminationFactor, effective, 12);
        Assert.Equal(0.0, RadiationDoseModel.GetEffectiveDoseRateSvPerHour(double.NaN, new RadiationExposureState()));

        Assert.Equal(200.0, RadiationDoseModel.Decontaminate(state, 200.0), 9);
        Assert.Equal(300.0, state.ContaminationBq, 9);
        Assert.Equal(300.0, RadiationDoseModel.Decontaminate(state, 1e9), 9);
        Assert.Equal(0.0, state.ContaminationBq);
        Assert.Equal(0.0, RadiationDoseModel.Decontaminate(state, -5.0));
        Assert.Equal(0.0, RadiationDoseModel.Decontaminate(state, double.NaN));
    }

    [Fact]
    public void Dosimeter_ReadsMicroSvTotalDoseContaminationAndAlarm()
    {
        var state = new RadiationExposureState();
        var field = RadiationField.FromPlaceLevel(0.1); // 100 мкЗв/ч
        DosimeterReading reading = DosimeterModel.Read(state, field, new Vector3D(1, 0, 0));
        Assert.Equal(0.1, reading.ExternalDoseRateSvPerHour, 12);
        Assert.Equal(100000.0, reading.DoseRateMicroSvPerHour, 6);
        Assert.Equal(0.0, reading.ContaminationDoseRateSvPerHour);
        Assert.Equal(0.0, reading.AccumulatedDoseSv);
        Assert.Equal(0.0, reading.AccumulatedDoseMilliSv);
        Assert.True(reading.IsAlarm);
        Assert.Equal(RadiationSicknessStage.None, reading.Stage);

        var low = RadiationField.FromPlaceLevel(0.00001); // 10 мкЗв/ч
        DosimeterReading lowReading = DosimeterModel.Read(state, low, Vector3D.Zero);
        Assert.Equal(10.0, lowReading.DoseRateMicroSvPerHour, 6);
        Assert.False(lowReading.IsAlarm);

        state.ContaminationBq = 1000.0;
        DosimeterReading contaminated = DosimeterModel.Read(state, RadiationField.Empty, Vector3D.Zero, null, RadiationKind.Alpha);
        Assert.Equal(0.002, contaminated.ContaminationDoseRateSvPerHour, 9);
        Assert.Equal(0.002, contaminated.TotalDoseRateSvPerHour, 9);
        Assert.Equal(2000.0, contaminated.DoseRateMicroSvPerHour, 6);
        Assert.Equal(1000.0, contaminated.ContaminationBq, 9);
        Assert.True(contaminated.IsAlarm);

        state = new RadiationExposureState();
        var bigField = RadiationField.FromPlaceLevel(1.0); // 1 Зв/ч
        DosimeterReading tick = DosimeterModel.Tick(state, bigField, new Vector3D(0, 0, 0), null, RadiationKind.Alpha, 3600.0);
        Assert.Equal(1.0, state.AccumulatedDoseSv, 9);
        Assert.Equal(1000.0, tick.AccumulatedDoseMilliSv, 6);
        Assert.Equal(RadiationSicknessStage.Mild, tick.Stage);
        Assert.True(tick.IsAlarm);
        Assert.Equal(1.0, tick.AccumulatedDoseSv, 9);

        ShieldingLayer lead = new(MediumKind.Lead, 0.05);
        state = new RadiationExposureState();
        DosimeterReading shielded = DosimeterModel.Read(state, bigField, new Vector3D(0, 0, 0), new[] { lead });
        Assert.True(shielded.DoseRateMicroSvPerHour < 1000000.0);
        Assert.True(shielded.DoseRateMicroSvPerHour > 0.0);
        Assert.Throws<ArgumentNullException>(() => DosimeterModel.Read(null!, field, Vector3D.Zero));
        Assert.Throws<ArgumentNullException>(() => DosimeterModel.Read(state, null!, Vector3D.Zero));
    }

    [Fact]
    public void Activation_NeutronFluenceSaturationAndDecay()
    {
        Assert.False(ActivationModel.TryGetSpec("wood", out _));
        Assert.True(ActivationModel.TryGetSpec("steel", out MaterialActivationSpec? steel));
        Assert.Equal("Co-60", steel!.IsotopeId);
        Assert.NotEmpty(ActivationModel.All);

        ActivatedMaterial none = ActivationModel.Activate("steel", 0.0);
        Assert.False(none.IsActivated);
        Assert.Equal(0.0, none.InitialActivityBqPerKg);
        Assert.Equal(0.0, none.ActivityBqPerKgAfter(100.0));
        Assert.False(ActivationModel.Activate("wood", 1e20).IsActivated);
        Assert.False(ActivationModel.Activate("steel", -1.0).IsActivated);
        Assert.False(ActivationModel.Activate("steel", double.NaN).IsActivated);
        Assert.False(ActivationModel.Activate(null, 1e20).IsActivated);

        ActivatedMaterial atSaturation = ActivationModel.Activate("steel", 1.0e16);
        Assert.True(atSaturation.IsActivated);
        Assert.Equal("Co-60", atSaturation.IsotopeId);
        Assert.Equal(RadiationKind.Gamma, atSaturation.Kind);
        Assert.Equal(1.0e9 * (1.0 - Math.Exp(-1.0)), atSaturation.InitialActivityBqPerKg, 3);
        Assert.InRange(atSaturation.InitialActivityBqPerKg, 6.3e8, 6.4e8);

        ActivatedMaterial saturated = ActivationModel.Activate("steel", 1.0e20);
        Assert.InRange(saturated.InitialActivityBqPerKg, 0.999e9, 1.0e9);
        double halfLife = saturated.HalfLifeSeconds;
        Assert.True(halfLife > 0.0 && double.IsFinite(halfLife));
        Assert.Equal(saturated.InitialActivityBqPerKg * 0.5, saturated.ActivityBqPerKgAfter(halfLife), 3);
        Assert.Equal(saturated.InitialActivityBqPerKg * 0.25, saturated.ActivityBqPerKgAfter(2.0 * halfLife), 3);
        Assert.Equal(saturated.InitialActivityBqPerKg, saturated.ActivityBqPerKgAfter(double.NaN), 3);

        ActivatedMaterial water = ActivationModel.Activate("water", 1.0e17);
        Assert.True(water.IsActivated);
        Assert.Equal("H-3", water.IsotopeId);
        Assert.Equal(RadiationKind.Beta, water.Kind);
        ActivatedMaterial aluminum = ActivationModel.Activate("Aluminum", 1.0e16);
        Assert.Equal("Na-24", aluminum.IsotopeId);
    }

    [Fact]
    public void MaterialRadiationEffects_DegradesByDoseTolerance()
    {
        Assert.Equal(1.0e3, MaterialRadiationEffects.DoseToleranceGy("electronics"));
        Assert.Equal(1.0e8, MaterialRadiationEffects.DoseToleranceGy("STEEL"));
        Assert.Equal(1.0e6, MaterialRadiationEffects.DoseToleranceGy("unknown"));
        Assert.Equal(1.0e6, MaterialRadiationEffects.DoseToleranceGy(null));

        MaterialDegradation untouched = MaterialRadiationEffects.Evaluate("steel", -10.0);
        Assert.Equal(0.0, untouched.AbsorbedDoseGy);
        Assert.Equal(1.0, untouched.Integrity01);
        Assert.False(untouched.IsEmbrittled);
        MaterialDegradation nan = MaterialRadiationEffects.Evaluate("steel", double.NaN);
        Assert.Equal(1.0, nan.Integrity01);

        MaterialDegradation chipHalf = MaterialRadiationEffects.Evaluate("electronics", 500.0);
        Assert.InRange(chipHalf.Integrity01, 0.49, 0.51);
        Assert.True(chipHalf.IsEmbrittled);
        MaterialDegradation chip = MaterialRadiationEffects.Evaluate("electronics", 1000.0);
        Assert.Equal(0.0, chip.Integrity01);
        MaterialDegradation overwhelmed = MaterialRadiationEffects.Evaluate("electronics", 1.0e9);
        Assert.Equal(0.0, overwhelmed.Integrity01);
        MaterialDegradation steel = MaterialRadiationEffects.Evaluate("steel", 1.0e7);
        Assert.InRange(steel.Integrity01, 0.89, 0.91);
        Assert.False(steel.IsEmbrittled);
        MaterialDegradation steelHalf = MaterialRadiationEffects.Evaluate("steel", 5.0e7);
        Assert.True(steelHalf.IsEmbrittled);
    }
}
