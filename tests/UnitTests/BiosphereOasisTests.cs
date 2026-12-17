using System;
using System.Collections.Generic;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Biosphere;
using DarkSpace.Core.Data;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты оазисов на дюнных планетах: условия, природные/купольные, лимиты, детерминизм.</summary>
public sealed class BiosphereOasisTests
{
    [Fact]
    public void NonDuneWorlds_HaveNoOases()
    {
        foreach (PlanetType type in new[] { PlanetType.Oceanic, PlanetType.Jungle, PlanetType.Ice, PlanetType.Rocky, PlanetType.Volcanic, PlanetType.GasGiant })
        {
            Assert.False(OasisGenerator.IsDuneWorld(type));
            AtmosphereEnvironment env = BiosphereTestKit.Earthlike(type);
            OasisPlan plan = OasisGenerator.Generate(10, 20, type, AtmosphereBiome.Temperate, env);
            Assert.False(plan.IsDuneWorld);
            Assert.Empty(plan.Sites);
            Assert.False(plan.HasOases);
            Assert.Null(plan.PrimaryKind);
            Assert.Equal(0.0, plan.DomedShare01);
            Assert.False(plan.Evaluation.IsDuneWorld);
            Assert.Equal(0.0, plan.Evaluation.DomedChance01);
            Assert.Equal(0.0, plan.Evaluation.NaturalChance01);
            Assert.False(string.IsNullOrWhiteSpace(plan.Evaluation.BlockReason));
        }

        Assert.True(OasisGenerator.IsDuneWorld(PlanetType.Desert));
        var empty = new OasisPlan();
        Assert.False(empty.HasOases);
        Assert.Equal(0, empty.DomedCount);
        Assert.Equal(0, empty.NaturalCount);
        Assert.Null(empty.PrimaryKind);
        Assert.Equal(0.0, empty.DomedShare01);
    }

    [Fact]
    public void ExtremeAtmospheres_BlockOasesCompletely()
    {
        (AtmospherePresetKind Preset, PlanetType Type, string Name)[] cases =
        {
            (AtmospherePresetKind.VenusianAcid, PlanetType.Desert, "Венера"),
            (AtmospherePresetKind.Volcanic, PlanetType.Desert, "вулканическая"),
            (AtmospherePresetKind.ExoticChlorine, PlanetType.Desert, "хлорная"),
            (AtmospherePresetKind.ExoticMetalVapor, PlanetType.Desert, "металлическая"),
            (AtmospherePresetKind.Airless, PlanetType.Desert, "безвоздушная"),
        };
        foreach ((AtmospherePresetKind preset, PlanetType type, string name) in cases)
        {
            AtmosphereEnvironment env = BiosphereTestKit.Preset(preset, type);
            OasisClimateEvaluation evaluation = OasisGenerator.Evaluate(env, type, AtmosphereBiome.Auto);
            Assert.True(evaluation.Extremity01 > 0.3 || !evaluation.IsAtmosphereAllowed, name);
            Assert.Equal(0.0, evaluation.DomedChance01, 6);
            Assert.Equal(0.0, evaluation.NaturalChance01, 6);
            Assert.False(string.IsNullOrWhiteSpace(evaluation.BlockReason), name);
            for (int seed = 1; seed <= 8; seed++)
            {
                OasisPlan plan = OasisGenerator.Generate((ulong)seed, (ulong)seed * 31UL, type, AtmosphereBiome.Auto, env);
                Assert.Empty(plan.Sites);
                Assert.False(plan.HasOases);
            }
        }

        OasisClimateEvaluation venus = OasisGenerator.Evaluate(
            BiosphereTestKit.Preset(AtmospherePresetKind.VenusianAcid, PlanetType.Desert),
            PlanetType.Desert);
        Assert.False(venus.IsAtmosphereAllowed);
        Assert.True(venus.Extremity01 > 0.8, $"Венера: {venus.Extremity01}");
        Assert.True(venus.TemperatureStress01 > 0.9);
        Assert.True(venus.PressureStress01 > 0.9);
        Assert.False(string.IsNullOrWhiteSpace(venus.BlockReason));
    }

    [Fact]
    public void EarthlikeDesert_ProducesMostlyDomedOases_WithRareNaturalOnes()
    {
        AtmosphereEnvironment env = BiosphereTestKit.HumidDune(0.012);
        int seedsWithSites = 0;
        int totalSites = 0;
        int totalDomed = 0;
        int totalNatural = 0;
        for (int i = 1; i <= 120; i++)
        {
            OasisPlan plan = OasisGenerator.Generate(9000UL + (ulong)i, (ulong)i * 104729UL, PlanetType.Desert, AtmosphereBiome.Temperate, env);
            Assert.True(plan.IsDuneWorld);
            Assert.True(plan.Sites.Count <= OasisConfig.Default.MaxSites);
            Assert.True(plan.DomedCount <= OasisConfig.Default.MaxDomed);
            Assert.True(plan.NaturalCount <= OasisConfig.Default.MaxNatural);
            Assert.Equal(plan.Sites.Count, plan.DomedCount + plan.NaturalCount);
            if (plan.Sites.Count > 0)
            {
                seedsWithSites++;
                Assert.Equal(plan.DomedCount > 0 ? OasisKind.Domed : OasisKind.Natural, plan.PrimaryKind);
            }
            else
            {
                Assert.Null(plan.PrimaryKind);
            }

            totalSites += plan.Sites.Count;
            totalDomed += plan.DomedCount;
            totalNatural += plan.NaturalCount;
        }

        Assert.True(seedsWithSites > 70, $"Сид с оазисами: {seedsWithSites}");
        Assert.True(totalSites > 100, $"Всего оазисов: {totalSites}");
        Assert.True(totalDomed > 0);
        Assert.True(totalNatural > 0);
        Assert.True(totalDomed > totalNatural * 2, $"Купольных {totalDomed}, природных {totalNatural}");
        double naturalShare = totalNatural / (double)totalSites;
        Assert.InRange(naturalShare, 0.03, 0.35);
        Assert.InRange(totalDomed / (double)totalSites, 0.65, 0.97);
    }

    [Fact]
    public void NaturalOasisChance_DependsOnHumidityLiquidWaterAndToxicity()
    {
        AtmosphereComposition dry = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.N2, 0.79),
            (AtmosphereSpecies.O2, 0.21));
        AtmosphereComposition moderate = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.N2, 0.784),
            (AtmosphereSpecies.O2, 0.21),
            (AtmosphereSpecies.H2O, 0.006));
        AtmosphereComposition humid = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.N2, 0.76),
            (AtmosphereSpecies.O2, 0.21),
            (AtmosphereSpecies.H2O, 0.03));
        AtmosphereComposition toxic = AtmosphereComposition.FromParts(
            (AtmosphereSpecies.N2, 0.737),
            (AtmosphereSpecies.O2, 0.21),
            (AtmosphereSpecies.H2O, 0.02),
            (AtmosphereSpecies.SO2, 0.003));

        OasisClimateEvaluation dryEval = OasisGenerator.Evaluate(BiosphereTestKit.Earthlike(PlanetType.Desert, 293.15, 101.325, dry), PlanetType.Desert, AtmosphereBiome.Temperate);
        OasisClimateEvaluation moderateEval = OasisGenerator.Evaluate(BiosphereTestKit.Earthlike(PlanetType.Desert, 293.15, 101.325, moderate), PlanetType.Desert, AtmosphereBiome.Temperate);
        OasisClimateEvaluation humidEval = OasisGenerator.Evaluate(BiosphereTestKit.Earthlike(PlanetType.Desert, 293.15, 101.325, humid), PlanetType.Desert, AtmosphereBiome.Temperate);
        OasisClimateEvaluation toxicEval = OasisGenerator.Evaluate(BiosphereTestKit.Earthlike(PlanetType.Desert, 293.15, 101.325, toxic), PlanetType.Desert, AtmosphereBiome.Temperate);
        OasisClimateEvaluation coldEval = OasisGenerator.Evaluate(BiosphereTestKit.Earthlike(PlanetType.Desert, 263.15, 101.325, humid), PlanetType.Desert, AtmosphereBiome.Temperate);
        OasisClimateEvaluation thinEval = OasisGenerator.Evaluate(BiosphereTestKit.Earthlike(PlanetType.Desert, 293.15, 8.0, humid), PlanetType.Desert, AtmosphereBiome.Temperate);

        Assert.False(dryEval.IsNaturalWaterAllowed);
        Assert.Equal(0.0, dryEval.NaturalChance01);
        Assert.True(moderateEval.IsNaturalWaterAllowed);
        Assert.True(moderateEval.NaturalChance01 > 0.0);
        Assert.True(humidEval.IsNaturalWaterAllowed);
        Assert.True(humidEval.NaturalChance01 > moderateEval.NaturalChance01);
        Assert.True(humidEval.Humidity01 > moderateEval.Humidity01);
        Assert.True(humidEval.DomedChance01 > 0.0);

        Assert.False(toxicEval.IsAtmosphereAllowed);
        Assert.Equal(0.0, toxicEval.NaturalChance01);
        Assert.Equal(0.0, toxicEval.DomedChance01);
        Assert.False(string.IsNullOrWhiteSpace(toxicEval.BlockReason));

        Assert.False(coldEval.IsNaturalWaterAllowed);
        Assert.Equal(0.0, coldEval.NaturalChance01);
        Assert.True(coldEval.DomedChance01 > 0.0);

        Assert.False(thinEval.IsNaturalWaterAllowed);
        Assert.Equal(0.0, thinEval.NaturalChance01);
    }

    [Fact]
    public void DomedChance_DependsOnExtremity_PressureAndRadiation()
    {
        OasisClimateEvaluation earth = OasisGenerator.Evaluate(BiosphereTestKit.Earthlike(PlanetType.Desert), PlanetType.Desert, AtmosphereBiome.Temperate);
        OasisClimateEvaluation mars = OasisGenerator.Evaluate(
            BiosphereTestKit.Preset(AtmospherePresetKind.ThinMartian, PlanetType.Desert),
            PlanetType.Desert,
            AtmosphereBiome.Desert);
        OasisClimateEvaluation venus = OasisGenerator.Evaluate(
            BiosphereTestKit.Preset(AtmospherePresetKind.VenusianAcid, PlanetType.Desert),
            PlanetType.Desert,
            AtmosphereBiome.Acid);
        Assert.True(earth.Extremity01 < 0.2, $"Земля: {earth.Extremity01}");
        Assert.True(mars.Extremity01 > earth.Extremity01 && mars.Extremity01 < 0.62, $"Марс: {mars.Extremity01}");
        Assert.True(venus.Extremity01 > mars.Extremity01);
        Assert.True(earth.Suitability01 > mars.Suitability01);
        Assert.True(earth.DomedChance01 > 0.3);
        Assert.True(mars.DomedChance01 > 0.0 && mars.DomedChance01 < earth.DomedChance01 * 0.6);
        Assert.Equal(0.0, venus.DomedChance01);

        // Давление/радиация: тонкая атмосфера (3 кПа) экстремальнее и снижает шанс купола.
        OasisClimateEvaluation thin = OasisGenerator.Evaluate(
            BiosphereTestKit.Earthlike(PlanetType.Desert, 293.15, 3.0),
            PlanetType.Desert,
            AtmosphereBiome.Temperate);
        Assert.True(thin.PressureStress01 > earth.PressureStress01);
        Assert.True(thin.RadiationStress01 > earth.RadiationStress01);
        Assert.True(thin.Extremity01 > earth.Extremity01);
        Assert.True(thin.DomedChance01 < earth.DomedChance01);

        // Жара также увеличивает экстремальность.
        OasisClimateEvaluation hot = OasisGenerator.Evaluate(
            BiosphereTestKit.Earthlike(PlanetType.Desert, 430.0, 101.325),
            PlanetType.Desert,
            AtmosphereBiome.Temperate);
        Assert.True(hot.TemperatureStress01 > earth.TemperatureStress01);
        Assert.True(hot.Extremity01 > earth.Extremity01);
        Assert.True(hot.DomedChance01 <= earth.DomedChance01);

        // Марсианский лёд/холод: домены допустимы, но природной воды нет.
        Assert.False(mars.IsNaturalWaterAllowed);
        Assert.True(mars.IsAtmosphereAllowed);
    }

    [Fact]
    public void DomedOasis_HasWaterGardensTradeContractsAndLandingPad()
    {
        OasisPlan plan = BiosphereTestKit.FindOasisPlanWithKind(OasisKind.Domed);
        OasisSite? site = null;
        foreach (OasisSite candidate in plan.Sites)
        {
            if (candidate.Kind == OasisKind.Domed)
            {
                site = candidate;
                break;
            }
        }

        Assert.NotNull(site);
        OasisSite s = site!;
        Assert.True(s.IsDomed);
        Assert.Equal(OasisKind.Domed, s.Kind);
        Assert.StartsWith("oasis-domed-", s.Id, StringComparison.Ordinal);
        Assert.Contains("Купол", s.Name, StringComparison.Ordinal);
        Assert.Contains("купольное", s.Description, StringComparison.OrdinalIgnoreCase);
        Assert.True(s.HasFeature(OasisFeature.Water));
        Assert.True(s.HasFeature(OasisFeature.Garden));
        Assert.True(s.HasFeature(OasisFeature.Shade));
        Assert.True(s.HasFeature(OasisFeature.Trade));
        Assert.True(s.HasFeature(OasisFeature.Contracts));
        Assert.True(s.HasFeature(OasisFeature.Shelter));
        Assert.True(s.HasFeature(OasisFeature.LandingPad));
        Assert.True(s.HasFeature(OasisFeature.FactionHub));
        Assert.True(s.HasFeature(OasisFeature.CaravanStop));
        Assert.True(s.WaterSource is OasisWaterSource.Condenser or OasisWaterSource.ArtesianWell);
        Assert.False(s.HasOpenWater);
        Assert.Contains("water", s.Resources);
        Assert.Contains("food", s.Resources);
        Assert.Contains("garden-produce", s.Resources);
        Assert.Contains("spare-parts", s.Resources);
        Assert.NotEmpty(s.TradeGoods);
        Assert.Contains("water", s.TradeGoods);
        Assert.NotEmpty(s.ContractIds);
        Assert.Contains("water-delivery", s.ContractIds);
        Assert.Contains(OasisEventKind.WaterTrade, s.Events);
        Assert.Contains(OasisEventKind.CaravanRest, s.Events);
        Assert.Contains(OasisEventKind.ResearchContract, s.Events);
        Assert.NotEmpty(s.FloraSpeciesIds);
        Assert.InRange(s.FactionAttraction01, 0.65, 0.95);
        Assert.InRange(s.CaravanAttraction01, 0.70, 0.95);
        Assert.InRange(s.Danger01, 0.05, 0.25);
        Assert.InRange(s.PopulationEstimate, 40, 600);
        Assert.InRange(s.LandingPadRadiusMeters, 8.0, 14.0);
        Assert.InRange(s.ScannerSignal01, 0.75, 0.95);
        Assert.InRange(s.LatitudeDegrees, -90.0, 90.0);
        Assert.InRange(s.LongitudeDegrees, -180.0, 180.0);
        Assert.InRange(s.RadiusMeters, 38.0, 75.0);
        AssertUnique(s.Resources);
        AssertUnique(s.TradeGoods);
        AssertUnique(s.ContractIds);
        AssertUnique(s.FloraSpeciesIds);
        AssertUniqueEnums(s.Events);
        Assert.Contains(s, plan.Sites);
    }

    [Fact]
    public void NaturalOasis_HasOpenWaterPalmsShadeAndCaravanStop()
    {
        OasisPlan plan = BiosphereTestKit.FindOasisPlanWithKind(OasisKind.Natural);
        OasisSite? site = null;
        foreach (OasisSite candidate in plan.Sites)
        {
            if (candidate.Kind == OasisKind.Natural)
            {
                site = candidate;
                break;
            }
        }

        Assert.NotNull(site);
        OasisSite s = site!;
        Assert.Equal(OasisKind.Natural, s.Kind);
        Assert.False(s.IsDomed);
        Assert.StartsWith("oasis-natural-", s.Id, StringComparison.Ordinal);
        Assert.Contains("Оазис", s.Name, StringComparison.Ordinal);
        Assert.True(s.HasOpenWater);
        Assert.True(s.WaterSource is OasisWaterSource.Spring or OasisWaterSource.Aquifer);
        Assert.True(s.HasFeature(OasisFeature.Water));
        Assert.True(s.HasFeature(OasisFeature.Shade));
        Assert.True(s.HasFeature(OasisFeature.Garden));
        Assert.False(s.HasFeature(OasisFeature.LandingPad));
        Assert.False(s.HasFeature(OasisFeature.FactionHub));
        Assert.False(s.HasFeature(OasisFeature.Contracts));
        Assert.Equal(0.0, s.LandingPadRadiusMeters);
        Assert.Contains("water", s.Resources);
        Assert.Contains("dates", s.Resources);
        Assert.Contains("herbs", s.Resources);
        Assert.Contains("water", s.TradeGoods);
        Assert.Empty(s.ContractIds);
        Assert.Contains(OasisEventKind.CaravanRest, s.Events);
        Assert.Contains("palm_dune", s.FloraSpeciesIds);
        Assert.InRange(s.FactionAttraction01, 0.25, 0.50);
        Assert.InRange(s.CaravanAttraction01, 0.50, 0.75);
        Assert.InRange(s.Danger01, 0.15, 0.40);
        Assert.InRange(s.PopulationEstimate, 0, 40);
        Assert.InRange(s.ScannerSignal01, 0.45, 0.70);
        Assert.InRange(s.RadiusMeters, 16.0, 34.0);
        Assert.InRange(s.LatitudeDegrees, -90.0, 90.0);
        Assert.InRange(s.LongitudeDegrees, -180.0, 180.0);
        Assert.Contains("природный", s.Description, StringComparison.OrdinalIgnoreCase);
        AssertUnique(s.Resources);
        AssertUnique(s.TradeGoods);
        AssertUnique(s.FloraSpeciesIds);
        AssertUniqueEnums(s.Events);
    }

    [Fact]
    public void ConfigLimits_MaxSitesDomedNatural_AndScales_AreRespected()
    {
        AtmosphereEnvironment env = BiosphereTestKit.HumidDune(0.02);
        var tight = new OasisConfig { MaxSites = 2, MaxDomed = 1, MaxNatural = 1 };
        for (int i = 1; i <= 60; i++)
        {
            OasisPlan plan = OasisGenerator.Generate(500 + (ulong)i, (ulong)i * 733UL, PlanetType.Desert, AtmosphereBiome.Temperate, env, tight);
            Assert.True(plan.Sites.Count <= 2);
            Assert.True(plan.DomedCount <= 1);
            Assert.True(plan.NaturalCount <= 1);
        }

        OasisPlan none = OasisGenerator.Generate(1, 2, PlanetType.Desert, AtmosphereBiome.Temperate, env, new OasisConfig { MaxSites = 0 });
        Assert.Empty(none.Sites);

        for (int i = 1; i <= 60; i++)
        {
            OasisPlan naturalOnly = OasisGenerator.Generate(
                700 + (ulong)i,
                (ulong)i * 977UL,
                PlanetType.Desert,
                AtmosphereBiome.Temperate,
                env,
                new OasisConfig { MaxSites = 2, MaxDomed = 0, MaxNatural = 2, NaturalChanceScale01 = 2.0 });
            Assert.Equal(0, naturalOnly.DomedCount);
            Assert.True(naturalOnly.NaturalCount <= 2);
        }

        for (int i = 1; i <= 60; i++)
        {
            OasisPlan domedOnly = OasisGenerator.Generate(
                800 + (ulong)i,
                (ulong)i * 991UL,
                PlanetType.Desert,
                AtmosphereBiome.Temperate,
                env,
                new OasisConfig { MaxSites = 3, MaxDomed = 2, MaxNatural = 0 });
            Assert.Equal(0, domedOnly.NaturalCount);
            Assert.True(domedOnly.DomedCount <= 2);
        }

        OasisPlan zeroScales = OasisGenerator.Generate(
            1,
            2,
            PlanetType.Desert,
            AtmosphereBiome.Temperate,
            env,
            new OasisConfig { DomedChanceScale01 = 0.0, NaturalChanceScale01 = 0.0 });
        Assert.Empty(zeroScales.Sites);
    }

    [Fact]
    public void Config_Clamped_IsSafeAndIdempotent()
    {
        OasisConfig broken = new OasisConfig
        {
            MaxSites = 999,
            MaxDomed = -5,
            MaxNatural = 999,
            DomedChanceScale01 = double.NaN,
            NaturalChanceScale01 = double.PositiveInfinity,
            ExtremityCutoff01 = -1.0,
            SlotDecay = 5.0,
            BaseDomedChance01 = 7.0,
            BaseNaturalChance01 = -2.0,
            MinLandingPadRadiusMeters = double.NaN,
            MaxLandingPadRadiusMeters = -100.0,
        }.Clamped();
        Assert.Equal(8, broken.MaxSites);
        Assert.Equal(0, broken.MaxDomed);
        Assert.Equal(8, broken.MaxNatural);
        Assert.Equal(1.0, broken.DomedChanceScale01);
        Assert.Equal(1.0, broken.NaturalChanceScale01);
        Assert.Equal(0.0, broken.ExtremityCutoff01);
        Assert.Equal(1.0, broken.SlotDecay);
        Assert.Equal(1.0, broken.BaseDomedChance01);
        Assert.Equal(0.0, broken.BaseNaturalChance01);
        Assert.InRange(broken.MinLandingPadRadiusMeters, 4.0, 30.0);
        Assert.True(broken.MaxLandingPadRadiusMeters >= broken.MinLandingPadRadiusMeters);
        OasisConfig again = broken.Clamped();
        Assert.Equal(broken, again);
        Assert.Equal(OasisConfig.Default, OasisConfig.Default.Clamped());
    }

    [Fact]
    public void Oasis_Deterministic_AndVariesBySeed()
    {
        AtmosphereEnvironment env = BiosphereTestKit.HumidDune(0.01);
        OasisPlan first = OasisGenerator.Generate(111, 222, PlanetType.Desert, AtmosphereBiome.Temperate, env);
        OasisPlan second = OasisGenerator.Generate(111, 222, PlanetType.Desert, AtmosphereBiome.Temperate, env);
        Assert.Equal(Fingerprint(first), Fingerprint(second));
        Assert.Equal(first.Evaluation, second.Evaluation);

        OasisPlan otherPlanet = OasisGenerator.Generate(111, 223, PlanetType.Desert, AtmosphereBiome.Temperate, env);
        OasisPlan otherWorld = OasisGenerator.Generate(112, 222, PlanetType.Desert, AtmosphereBiome.Temperate, env);
        Assert.NotEqual(Fingerprint(first), Fingerprint(otherPlanet));
        Assert.NotEqual(Fingerprint(first), Fingerprint(otherWorld));
    }

    [Fact]
    public void Oasis_Sites_AreWithinBoundsSpacedAndValid()
    {
        AtmosphereEnvironment env = BiosphereTestKit.HumidDune(0.012);
        for (int i = 1; i <= 40; i++)
        {
            OasisPlan plan = OasisGenerator.Generate(1300 + (ulong)i, (ulong)i * 3571UL, PlanetType.Desert, AtmosphereBiome.Temperate, env);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int a = 0; a < plan.Sites.Count; a++)
            {
                OasisSite site = plan.Sites[a];
                Assert.True(ids.Add(site.Id));
                Assert.InRange(site.X, -OasisGenerator.PlacementHalfExtentMeters, OasisGenerator.PlacementHalfExtentMeters);
                Assert.InRange(site.Z, -OasisGenerator.PlacementHalfExtentMeters, OasisGenerator.PlacementHalfExtentMeters);
                Assert.InRange(site.RadiusMeters, 16.0, 75.0);
                Assert.InRange(site.ScannerSignal01, 0.0, 1.0);
                Assert.InRange(site.Danger01, 0.0, 1.0);
                Assert.InRange(site.FactionAttraction01, 0.0, 1.0);
                Assert.InRange(site.CaravanAttraction01, 0.0, 1.0);
                Assert.InRange(site.LatitudeDegrees, -90.0, 90.0);
                Assert.InRange(site.LongitudeDegrees, -180.0, 180.0);
                Assert.False(string.IsNullOrWhiteSpace(site.Name));
                Assert.False(string.IsNullOrWhiteSpace(site.Description));
                for (int b = a + 1; b < plan.Sites.Count; b++)
                {
                    OasisSite other = plan.Sites[b];
                    double dx = site.X - other.X;
                    double dz = site.Z - other.Z;
                    double distance = Math.Sqrt((dx * dx) + (dz * dz));
                    Assert.True(distance >= OasisGenerator.MinSiteSpacingMeters, $"Расстояние {distance}");
                    Assert.True(distance >= site.RadiusMeters + other.RadiusMeters - 0.01);
                }
            }
        }
    }

    [Fact]
    public void InvalidArguments_ThrowTypedExceptions()
    {
        AtmosphereEnvironment env = BiosphereTestKit.Earthlike(PlanetType.Desert);
        Assert.Throws<ArgumentNullException>(() => OasisGenerator.Evaluate(null!, PlanetType.Desert));
        Assert.Throws<ArgumentOutOfRangeException>(() => OasisGenerator.Evaluate(env, (PlanetType)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => OasisGenerator.Evaluate(env, PlanetType.Desert, (AtmosphereBiome)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => OasisGenerator.Generate(1, 2, (PlanetType)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => OasisGenerator.Generate(1, 2, PlanetType.Desert, (AtmosphereBiome)999));
        Assert.False(OasisGenerator.IsDuneWorld((PlanetType)999));
        OasisSite site = new OasisSite { Features = OasisFeature.Water | OasisFeature.Garden };
        Assert.True(site.HasFeature(OasisFeature.Water));
        Assert.False(site.HasFeature(OasisFeature.Water | OasisFeature.Trade));
    }

    private static void AssertUnique(IReadOnlyList<string> items)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string item in items)
        {
            Assert.False(string.IsNullOrWhiteSpace(item));
            Assert.True(seen.Add(item), $"Дубликат: {item}");
        }
    }

    private static void AssertUniqueEnums(IReadOnlyList<OasisEventKind> events)
    {
        var seen = new HashSet<OasisEventKind>();
        foreach (OasisEventKind item in events)
        {
            Assert.True(Enum.IsDefined(typeof(OasisEventKind), item));
            Assert.True(seen.Add(item), $"Дубликат события: {item}");
        }
    }

    private static string Fingerprint(OasisPlan plan)
    {
        var parts = new List<string> { plan.Sites.Count.ToString(), plan.DomedCount.ToString(), plan.NaturalCount.ToString() };
        for (int i = 0; i < plan.Sites.Count; i++)
        {
            OasisSite site = plan.Sites[i];
            parts.Add($"{site.Id}:{site.Kind}:{site.Name}:{site.X:0.###}:{site.Z:0.###}:{site.Seed}:{string.Join(",", site.Resources)}:{string.Join(",", site.Events)}");
        }

        return string.Join("|", parts);
    }
}
