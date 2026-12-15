using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты биомных ресурсов, среды, скафандра и выживания.</summary>
public sealed class InventorySurvivalTests
{
    [Fact]
    public void BiomeResources_Barren_HasStonesOresAndRareEarth()
    {
        IReadOnlyList<int> ids = BiomeResourceTable.GetResourceIds(PlanetType.Rocky);
        Assert.Contains(ItemDefs.StoneId, ids);
        Assert.Contains(ItemDefs.IronOreId, ids);
        Assert.Contains(ItemDefs.NickelId, ids);
        Assert.Contains(ItemDefs.CopperId, ids);
        Assert.Contains(ItemDefs.RareEarthMetalsId, ids);
        Assert.DoesNotContain(ItemDefs.WoodId, ids);
        Assert.DoesNotContain(ItemDefs.WaterId, ids);
        Assert.DoesNotContain(ItemDefs.PlantFoodId, ids);
        Assert.DoesNotContain(ItemDefs.CrudeOilId, ids);

        BiomeHarvestEntry rare = FindEntry(PlanetType.Rocky, ItemDefs.RareEarthMetalsId);
        Assert.True(rare.IsRare);
        Assert.Equal(ToolTier.MkIII, rare.MinTier);
        Assert.Equal(ToolMode.Mining, rare.Mode);
    }

    [Theory]
    [InlineData(PlanetType.Oceanic)]
    [InlineData(PlanetType.Jungle)]
    public void BiomeResources_Earthlike_HasWoodPlantsFoodWaterFiber(PlanetType type)
    {
        IReadOnlyList<int> ids = BiomeResourceTable.GetResourceIds(type);
        Assert.Contains(ItemDefs.WoodId, ids);
        Assert.Contains(ItemDefs.FiberId, ids);
        Assert.Contains(ItemDefs.PlantsId, ids);
        Assert.Contains(ItemDefs.PlantFoodId, ids);
        Assert.Contains(ItemDefs.WaterId, ids);
        Assert.DoesNotContain(ItemDefs.CrudeOilId, ids);
        Assert.DoesNotContain(ItemDefs.RareEarthMetalsId, ids);
    }

    [Fact]
    public void BiomeResources_Desert_HasSandAndRareOil()
    {
        IReadOnlyList<int> ids = BiomeResourceTable.GetResourceIds(PlanetType.Desert);
        Assert.Contains(ItemDefs.SandId, ids);
        Assert.Contains(ItemDefs.CrudeOilId, ids);
        Assert.Contains(ItemDefs.SaltId, ids);
        Assert.DoesNotContain(ItemDefs.WoodId, ids);
        Assert.DoesNotContain(ItemDefs.WaterId, ids);

        BiomeHarvestEntry oil = FindEntry(PlanetType.Desert, ItemDefs.CrudeOilId);
        Assert.True(oil.IsRare);
        Assert.Equal(ToolTier.MkII, oil.MinTier);
        Assert.Equal(ToolMode.Drill, oil.Mode);
        Assert.Equal(ResourceNodeKind.Liquid, oil.NodeKind);
    }

    [Fact]
    public void BiomeResources_IceVolcanicToxicRadioactiveExotic_HaveOwnResources()
    {
        IReadOnlyList<int> ice = BiomeResourceTable.GetResourceIds(PlanetType.Ice);
        Assert.Contains(ItemDefs.IceId, ice);
        Assert.Contains(ItemDefs.MethaneId, ice);
        Assert.True(FindEntry(PlanetType.Ice, ItemDefs.MethaneId).IsRare);

        IReadOnlyList<int> volcanic = BiomeResourceTable.GetResourceIds(PlanetType.Volcanic);
        Assert.Contains(ItemDefs.SulfurId, volcanic);
        Assert.Contains(ItemDefs.BasaltId, volcanic);
        Assert.Contains(ItemDefs.ObsidianId, volcanic);
        Assert.Contains(ItemDefs.IronOreId, volcanic);

        IReadOnlyList<int> toxic = BiomeResourceTable.GetResourceIds(PlanetType.Toxic);
        Assert.Contains(ItemDefs.AcidReagentsId, toxic);
        Assert.Contains(ItemDefs.BiotoxinsId, toxic);
        Assert.Contains(ItemDefs.RareGasesId, toxic);

        IReadOnlyList<int> radioactive = BiomeResourceTable.GetResourceIds(PlanetType.Radioactive);
        Assert.Contains(ItemDefs.UraniumId, radioactive);
        Assert.Contains(ItemDefs.IsotopesId, radioactive);
        Assert.Contains(ItemDefs.RareEarthMetalsId, radioactive);

        IReadOnlyList<int> exotic = BiomeResourceTable.GetResourceIds(PlanetType.Exotic);
        Assert.Contains(ItemDefs.CrystalsId, exotic);
        Assert.Contains(ItemDefs.ExoticElementsId, exotic);
    }

    [Fact]
    public void BiomeResources_GasGiant_IsEmptyAndForbidden()
    {
        Assert.Empty(BiomeResourceTable.GetEntries(PlanetType.GasGiant));
        Assert.Empty(BiomeResourceTable.GetResourceIds(PlanetType.GasGiant));
        Assert.False(BiomeResourceTable.CanHarvest(PlanetType.GasGiant));
        Assert.Null(BiomeResourceTable.RollNode(PlanetType.GasGiant, InventoryTestKit.SiteSeed, 0));
        Assert.True(BiomeResourceTable.CanHarvest(PlanetType.Rocky));
    }

    [Fact]
    public void BiomeResources_RollNode_IsDeterministicAndChecksTier()
    {
        for (int node = 0; node < 32; node++)
        {
            BiomeResourceRoll? first = BiomeResourceTable.RollNode(PlanetType.Rocky, InventoryTestKit.SiteSeed, node, ToolTier.MkI);
            BiomeResourceRoll? second = BiomeResourceTable.RollNode(PlanetType.Rocky, InventoryTestKit.SiteSeed, node, ToolTier.MkI);
            Assert.NotNull(first);
            Assert.Equal(first, second);
            Assert.InRange(first!.Amount, 1, 3);
            Assert.True(ItemDefs.TryGet(first.ItemId, out _));
        }

        int rareNodeIndex = -1;
        BiomeResourceRoll? rare = null;
        for (int node = 0; node < 4000; node++)
        {
            BiomeResourceRoll? roll = BiomeResourceTable.RollNode(PlanetType.Rocky, InventoryTestKit.SiteSeed, node, ToolTier.MkI);
            if (roll is not null && roll.ItemId == ItemDefs.RareEarthMetalsId)
            {
                rare = roll;
                rareNodeIndex = node;
                break;
            }
        }

        Assert.NotNull(rare);
        Assert.False(rare!.TierSufficient);
        Assert.Equal(ToolTier.MkIII, rare.RequiredTier);
        BiomeResourceRoll? rareWithTier3 = BiomeResourceTable.RollNode(
            PlanetType.Rocky,
            InventoryTestKit.SiteSeed,
            rareNodeIndex,
            ToolTier.MkIII);
        Assert.NotNull(rareWithTier3);
        Assert.True(rareWithTier3!.TierSufficient);

        BiomeResourceRoll? oil = null;
        for (int node = 0; node < 4000; node++)
        {
            BiomeResourceRoll? roll = BiomeResourceTable.RollNode(PlanetType.Desert, InventoryTestKit.SiteSeed, node, ToolTier.MkI);
            if (roll is not null && roll.ItemId == ItemDefs.CrudeOilId)
            {
                oil = roll;
                break;
            }
        }

        Assert.NotNull(oil);
        Assert.False(oil!.TierSufficient);
        Assert.Equal(ToolMode.Drill, oil.Mode);
        Assert.Equal(ToolTier.MkII, oil.RequiredTier);
    }

    private static BiomeHarvestEntry FindEntry(PlanetType type, int itemId)
    {
        foreach (BiomeHarvestEntry entry in BiomeResourceTable.GetEntries(type))
        {
            if (entry.ItemId == itemId)
            {
                return entry;
            }
        }

        throw new InvalidOperationException($"Нет ресурса id={itemId} для {type}.");
    }

    [Fact]
    public void Environment_AllTypes_LandableAndBreathableRules()
    {
        foreach (PlanetType type in Enum.GetValues<PlanetType>())
        {
            EnvironmentProfile profile = EnvironmentTable.Resolve(type, InventoryTestKit.SiteSeed, 10);
            Assert.Equal(type, profile.PlanetType);
            Assert.Equal(type != PlanetType.GasGiant, profile.IsLandable);
            Assert.InRange(profile.TemperatureC, -300, 1000);
            Assert.InRange(profile.PressureKPa, 0, 200_000);
            Assert.InRange(profile.RadiationLevel, 0, 1);
            Assert.InRange(profile.ToxicityLevel, 0, 1);
            Assert.InRange(profile.WeatherIntensity01, 0, 1);
            Assert.False(string.IsNullOrWhiteSpace(profile.AtmosphereSummary));
            Assert.True(double.IsFinite(profile.GravityG) && profile.GravityG > 0);
        }

        Assert.True(EnvironmentTable.IsBreathable(PlanetType.Oceanic));
        Assert.True(EnvironmentTable.IsBreathable(PlanetType.Jungle));
        Assert.False(EnvironmentTable.IsBreathable(PlanetType.Rocky));
        Assert.False(EnvironmentTable.IsBreathable(PlanetType.Toxic));
        Assert.False(EnvironmentTable.IsBreathable(PlanetType.Radioactive));
        Assert.False(EnvironmentTable.IsLandable(PlanetType.GasGiant));

        EnvironmentProfile earth = EnvironmentTable.Resolve(PlanetType.Oceanic, InventoryTestKit.SiteSeed, 0);
        Assert.True(earth.Breathable);
        Assert.True(earth.HasAtmosphere);
        EnvironmentProfile barren = EnvironmentTable.Resolve(PlanetType.Rocky, InventoryTestKit.SiteSeed, 0);
        Assert.False(barren.Breathable);
        Assert.True(barren.GravityG > 0);
    }

    [Fact]
    public void Environment_DayNightWeather_DeterministicAndColdAtNight()
    {
        int cycle = EnvironmentTable.DayCycleSeconds(InventoryTestKit.SiteSeed);
        Assert.InRange(cycle, 180, 420);
        Assert.Equal(cycle, EnvironmentTable.DayCycleSeconds(InventoryTestKit.SiteSeed));

        bool firstNight = EnvironmentTable.IsNightAt(InventoryTestKit.SiteSeed, 123.4);
        bool secondNight = EnvironmentTable.IsNightAt(InventoryTestKit.SiteSeed, 123.4);
        Assert.Equal(firstNight, secondNight);

        double? nightTime = null;
        double? dayTime = null;
        for (int t = 0; t <= 2000; t += 5)
        {
            if (EnvironmentTable.IsNightAt(InventoryTestKit.SiteSeed, t))
            {
                nightTime ??= t;
            }
            else
            {
                dayTime ??= t;
            }

            if (nightTime is not null && dayTime is not null)
            {
                break;
            }
        }

        Assert.NotNull(nightTime);
        Assert.NotNull(dayTime);
        EnvironmentProfile nightProfile = EnvironmentTable.Resolve(
            PlanetType.Rocky, 10.0, 0.6, InventoryTestKit.SiteSeed, nightTime!.Value);
        EnvironmentProfile dayProfile = EnvironmentTable.Resolve(
            PlanetType.Rocky, 10.0, 0.6, InventoryTestKit.SiteSeed, dayTime!.Value);
        Assert.True(nightProfile.IsNight);
        Assert.False(dayProfile.IsNight);
        Assert.True(nightProfile.TemperatureC < dayProfile.TemperatureC);
        Assert.Equal(nightProfile, EnvironmentTable.Resolve(
            PlanetType.Rocky, 10.0, 0.6, InventoryTestKit.SiteSeed, nightTime.Value));

        bool sawWeather = false;
        for (int t = 0; t < 2000; t += 90)
        {
            EnvironmentProfile desert = EnvironmentTable.Resolve(PlanetType.Desert, InventoryTestKit.SiteSeed, t);
            if (desert.Weather != WeatherKind.Clear)
            {
                sawWeather = true;
                Assert.InRange(desert.WeatherIntensity01, 0.35, 1.0);
                break;
            }
        }

        Assert.True(sawWeather);
    }

    [Fact]
    public void Environment_ExtremeTypes_HaveExpectedProfile()
    {
        EnvironmentProfile ice = EnvironmentTable.Resolve(PlanetType.Ice, 0x1234UL, 0);
        Assert.True(ice.TemperatureC < -80);
        Assert.True(ice.HeatingEnergyPerSecond > 0);
        Assert.True(ice.CoolingEnergyPerSecond == 0);

        EnvironmentProfile volcanic = EnvironmentTable.Resolve(PlanetType.Volcanic, 0x1234UL, 0);
        Assert.True(volcanic.TemperatureC > 200);
        Assert.True(volcanic.CoolingEnergyPerSecond > 0);
        Assert.True(volcanic.ToxicityLevel > 0.3);

        EnvironmentProfile toxic = EnvironmentTable.Resolve(PlanetType.Toxic, 0x1234UL, 0);
        Assert.True(toxic.ToxicityLevel > 0.5);

        EnvironmentProfile radioactive = EnvironmentTable.Resolve(PlanetType.Radioactive, 0x1234UL, 0);
        Assert.True(radioactive.RadiationLevel > 0.5);

        EnvironmentProfile exoticOverride = EnvironmentTable.Resolve(
            PlanetType.Exotic, 5.0, 1.0, InventoryTestKit.SiteSeed, 0, breathableOverride: true);
        Assert.True(exoticOverride.Breathable);
        EnvironmentProfile gas = EnvironmentTable.Resolve(PlanetType.GasGiant, InventoryTestKit.SiteSeed, 0);
        Assert.False(gas.IsLandable);
        Assert.False(gas.Breathable);
    }

    [Fact]
    public void StarterKit_NewGameAndSurfaceKits()
    {
        InventorySystem newGame = StarterKit.CreateNewGame();
        Assert.Equal(1, newGame.Personal.Container.CountOf(ItemDefs.MultitoolMkIId));
        Assert.Equal(1, newGame.Personal.Container.CountOf(12));
        Assert.Equal(1, newGame.Personal.Container.CountOf(ItemDefs.SuitBatteryId));
        Assert.Equal(1, newGame.Personal.Container.CountOf(ItemDefs.OxygenTankSmallId));
        Assert.Equal(1, newGame.Personal.Container.CountOf(ItemDefs.AirConverterId));
        Assert.True(newGame.Personal.WeightKg <= newGame.Personal.MaxWeightKg);

        InventorySystem barren = StarterKit.CreateForSurface(PlanetType.Rocky);
        Assert.Equal(1, barren.Personal.Container.CountOf(ItemDefs.MultitoolMkIId));
        Assert.Equal(1, barren.Personal.Container.CountOf(ItemDefs.OxygenTankSmallId));
        Assert.Equal(0, barren.Personal.Container.CountOf(ItemDefs.AirConverterId));

        InventorySystem earth = StarterKit.CreateForSurface(PlanetType.Oceanic);
        Assert.Equal(1, earth.Personal.Container.CountOf(ItemDefs.AirConverterId));
        Assert.Equal(0, earth.Personal.Container.CountOf(ItemDefs.OxygenTankSmallId));

        Assert.Throws<ArgumentOutOfRangeException>(() => StarterKit.CreateForSurface(PlanetType.GasGiant));
    }

    [Fact]
    public void Survival_BarrenOxygenTank_LastsAbout600Seconds_ThenSuffocation()
    {
        InventorySystem system = StarterKit.CreateForSurface(PlanetType.Rocky);
        EnvironmentProfile env = EnvironmentTable.Resolve(
            PlanetType.Rocky, 35.0, 0.6, InventoryTestKit.SiteSeed, 0);
        Assert.False(env.Breathable);

        SurvivalTickResult? last = null;
        for (int second = 0; second < 600; second++)
        {
            last = system.TickSurvival(env, 1.0, 0x777UL);
            Assert.True(last.Valid);
            Assert.False(last.AirConverterActive);
            Assert.False(last.Evacuated);
        }

        Assert.NotNull(last);
        InventoryTestKit.Close(0, system.Survival.OxygenSeconds, 1e-6);
        InventoryTestKit.Close(100, system.Survival.Health, 1e-6);
        Assert.True(system.Survival.SuitSealed);

        SurvivalTickResult suffocating = system.TickSurvival(env, 1.0, 0x777UL);
        Assert.Equal(5.0, suffocating.HealthDamage, 6);
        InventoryTestKit.Close(95, system.Survival.Health, 1e-6);
        Assert.False(suffocating.Evacuated);
    }

    [Fact]
    public void Survival_AirConverter_WorksOnlyOnBreathableAtmosphereWithEnergy()
    {
        InventorySystem withConverter = new();
        Assert.True(withConverter.Personal.Add(ItemDefs.AirConverterId, 1).Success);
        withConverter.Survival.OxygenSeconds = 300;
        EnvironmentProfile earth = EnvironmentTable.Resolve(
            PlanetType.Oceanic, 18.0, 1.0, InventoryTestKit.SiteSeed, 0);

        for (int i = 0; i < 10; i++)
        {
            SurvivalTickResult tick = withConverter.TickSurvival(earth, 1.0, 0x777UL);
            Assert.True(tick.Valid);
            Assert.True(tick.AirConverterActive);
            InventoryTestKit.Close(0, tick.OxygenUsed, 1e-9);
        }

        InventoryTestKit.Close(340, withConverter.Survival.OxygenSeconds, 1e-6);
        InventoryTestKit.Close(98, withConverter.Survival.SuitEnergy, 1e-6);
        Assert.True(withConverter.Survival.AirConverterActive);
        Assert.False(withConverter.Survival.SuitSealed);

        withConverter.Survival.SuitEnergy = 0;
        withConverter.Survival.OxygenSeconds = 100;
        SurvivalTickResult noEnergy = withConverter.TickSurvival(earth, 1.0, 0x777UL);
        Assert.False(noEnergy.AirConverterActive);
        InventoryTestKit.Close(99.5, withConverter.Survival.OxygenSeconds, 1e-6);
        Assert.True(withConverter.Survival.SuitSealed);

        InventorySystem noConverter = new();
        noConverter.Survival.OxygenSeconds = 100;
        SurvivalTickResult reserve = noConverter.TickSurvival(earth, 1.0, 0x777UL);
        Assert.False(reserve.AirConverterActive);
        InventoryTestKit.Close(99.5, noConverter.Survival.OxygenSeconds, 1e-6);
        InventoryTestKit.Close(0.5, reserve.OxygenUsed, 1e-6);

        InventorySystem barrenWithConverter = new();
        Assert.True(barrenWithConverter.Personal.Add(ItemDefs.AirConverterId, 1).Success);
        barrenWithConverter.Survival.OxygenSeconds = 100;
        EnvironmentProfile rocky = EnvironmentTable.Resolve(
            PlanetType.Rocky, 35.0, 0.6, InventoryTestKit.SiteSeed, 0);
        SurvivalTickResult useless = barrenWithConverter.TickSurvival(rocky, 1.0, 0x777UL);
        Assert.False(useless.AirConverterActive);
        InventoryTestKit.Close(99, barrenWithConverter.Survival.OxygenSeconds, 1e-6);
    }

    [Fact]
    public void Survival_Filter_ReducesToxicityAndDustOxygenDrain()
    {
        EnvironmentProfile toxic = EnvironmentTable.Resolve(
            PlanetType.Toxic, 35.0, 1.1, InventoryTestKit.SiteSeed, 0);
        InventorySystem withoutFilter = new();
        withoutFilter.Survival.OxygenSeconds = 600;
        SurvivalTickResult dirty = withoutFilter.TickSurvival(toxic, 1.0, 0x777UL);
        Assert.False(dirty.FilterActive);
        Assert.True(dirty.HealthDamage > 0.5);

        InventorySystem withFilter = new();
        Assert.True(withFilter.Personal.Add(ItemDefs.FilterId, 1).Success);
        withFilter.Survival.OxygenSeconds = 600;
        SurvivalTickResult clean = withFilter.TickSurvival(toxic, 1.0, 0x777UL);
        Assert.True(clean.FilterActive);
        Assert.True(clean.HealthDamage > 0);
        Assert.True(dirty.HealthDamage > clean.HealthDamage * 10);
        Assert.True(withFilter.Survival.Health > withoutFilter.Survival.Health);

        EnvironmentProfile desert = EnvironmentTable.Resolve(
            PlanetType.Desert, 35.0, 0.8, InventoryTestKit.SiteSeed, 0);
        InventorySystem dustyNoFilter = new();
        dustyNoFilter.Survival.OxygenSeconds = 600;
        SurvivalTickResult dusty = dustyNoFilter.TickSurvival(desert, 10.0, 0x777UL);

        InventorySystem dustyFilter = new();
        Assert.True(dustyFilter.Personal.Add(ItemDefs.FilterId, 1).Success);
        dustyFilter.Survival.OxygenSeconds = 600;
        SurvivalTickResult filtered = dustyFilter.TickSurvival(desert, 10.0, 0x777UL);
        Assert.True(filtered.OxygenUsed < dusty.OxygenUsed);
        InventoryTestKit.Close(dusty.OxygenUsed * 0.8, filtered.OxygenUsed, 1e-6);
    }

    [Fact]
    public void Survival_Radiation_AccumulatesCausesDamageAndAntiRadWorks()
    {
        InventorySystem system = new();
        EnvironmentProfile radioactive = EnvironmentTable.Resolve(
            PlanetType.Radioactive, 35.0, 1.0, InventoryTestKit.SiteSeed, 0);
        SurvivalTickResult first = system.TickSurvival(radioactive, 100.0, 0x777UL);
        Assert.True(first.Valid);
        Assert.True(first.RadiationGain > 0);
        Assert.True(system.Survival.RadiationDose > 20);
        Assert.Equal(0, first.HealthDamage, 6);

        SurvivalTickResult second = system.TickSurvival(radioactive, 100.0, 0x777UL);
        Assert.True(system.Survival.RadiationDose > SurvivalSystem.RadiationDoseDamageThreshold);
        Assert.True(second.HealthDamage > 0);
        Assert.True(system.Survival.Health < 100);

        Assert.True(system.Personal.Add(ItemDefs.AntiRadId, 1).Success);
        int antiRadSlot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.AntiRadId);
        double doseBefore = system.Survival.RadiationDose;
        Assert.True(system.UseSlot(antiRadSlot).Success);
        Assert.True(system.Survival.RadiationDose < doseBefore);
        InventoryTestKit.Close(Math.Max(0, doseBefore - 50), system.Survival.RadiationDose, 1e-6);
    }

    [Fact]
    public void Survival_IceHeating_UsesEnergyAndHeaterHalvesDrain_ThenHypothermia()
    {
        EnvironmentProfile ice = EnvironmentTable.Resolve(
            PlanetType.Ice, -120.0, 0.65, InventoryTestKit.SiteSeed, 0);
        Assert.True(ice.TemperatureC < EnvironmentTable.ColdThresholdC);

        InventorySystem withoutHeater = new();
        withoutHeater.Survival.OxygenSeconds = 600;
        SurvivalTickResult cold = withoutHeater.TickSurvival(ice, 10.0, 0x777UL);
        Assert.True(cold.HeaterActive);
        Assert.True(cold.EnergyUsed > 0);
        Assert.Equal(0, cold.HealthDamage, 6);
        Assert.True(withoutHeater.Survival.SuitEnergy < 100);

        InventorySystem withHeater = new();
        Assert.True(withHeater.Personal.Add(ItemDefs.HeaterId, 1).Success);
        withHeater.Survival.OxygenSeconds = 600;
        SurvivalTickResult warm = withHeater.TickSurvival(ice, 10.0, 0x777UL);
        Assert.True(warm.HeaterActive);
        InventoryTestKit.Close(cold.EnergyUsed * SurvivalSystem.HeaterEnergyFactor, warm.EnergyUsed, 1e-6);
        Assert.Equal(0, warm.HealthDamage, 6);

        InventorySystem frozen = new();
        frozen.Survival.SuitEnergy = 0;
        frozen.Survival.Health = 100;
        frozen.Survival.OxygenSeconds = 600;
        SurvivalTickResult freezing = frozen.TickSurvival(ice, 1.0, 0x777UL);
        Assert.False(freezing.HeaterActive);
        Assert.True(freezing.HealthDamage > 1.0);
        Assert.True(frozen.Survival.BodyTemperatureC < SurvivalState.NormalBodyTemperatureC);

        InventorySystem dying = new();
        dying.Survival.SuitEnergy = 0;
        dying.Survival.Health = 1;
        dying.Survival.OxygenSeconds = 600;
        SurvivalTickResult death = dying.TickSurvival(ice, 1.0, 0x777UL);
        Assert.True(death.Evacuated);
        Assert.Equal(SurvivalDeathCause.Hypothermia, death.DeathCause);
        InventoryTestKit.Close(100, dying.Survival.Health, 1e-6);
    }

    [Fact]
    public void Survival_VolcanicCooling_OverheatsWithoutEnergy()
    {
        EnvironmentProfile volcanic = EnvironmentTable.Resolve(
            PlanetType.Volcanic, 320.0, 1.3, InventoryTestKit.SiteSeed, 0);
        Assert.True(volcanic.TemperatureC > EnvironmentTable.HotThresholdC);

        InventorySystem cooled = new();
        cooled.Survival.OxygenSeconds = 600;
        SurvivalTickResult active = cooled.TickSurvival(volcanic, 1.0, 0x777UL);
        Assert.True(active.CoolerActive);
        Assert.True(active.EnergyUsed > 0);
        Assert.True(active.HealthDamage < 1.0);

        InventorySystem hot = new();
        hot.Survival.SuitEnergy = 0;
        hot.Survival.OxygenSeconds = 600;
        SurvivalTickResult burned = hot.TickSurvival(volcanic, 1.0, 0x777UL);
        Assert.False(burned.CoolerActive);
        Assert.True(burned.HealthDamage > 2.0);
        Assert.True(hot.Survival.BodyTemperatureC > SurvivalState.NormalBodyTemperatureC);

        InventorySystem dying = new();
        dying.Survival.SuitEnergy = 0;
        dying.Survival.Health = 1;
        dying.Survival.OxygenSeconds = 600;
        SurvivalTickResult death = dying.TickSurvival(volcanic, 1.0, 0x777UL);
        Assert.True(death.Evacuated);
        Assert.Equal(SurvivalDeathCause.Hyperthermia, death.DeathCause);
    }

    [Fact]
    public void Survival_Death_EvacuatesLosesPartOfLoot_KeepsGearAndQuestItems()
    {
        InventorySystem Build()
        {
            var system = new InventorySystem();
            Assert.True(system.Personal.Add(ItemDefs.StoneId, 10).Success);
            Assert.True(system.Personal.Add(ItemDefs.IronOreId, 5).Success);
            Assert.True(system.Personal.Add(ItemDefs.MultitoolMkIId, 1).Success);
            Assert.True(system.Personal.Add(16, 1).Success);
            Assert.True(system.Personal.Add(12, 1).Success);
            system.Survival.OxygenSeconds = 0;
            system.Survival.Health = 1;
            return system;
        }

        InventorySystem first = Build();
        InventorySystem second = Build();
        EnvironmentProfile rocky = EnvironmentTable.Resolve(
            PlanetType.Rocky, 35.0, 0.6, InventoryTestKit.SiteSeed, 0);

        SurvivalTickResult r1 = first.TickSurvival(rocky, 1.0, 0xDEADBEEFUL);
        SurvivalTickResult r2 = second.TickSurvival(rocky, 1.0, 0xDEADBEEFUL);

        Assert.True(r1.Evacuated);
        Assert.Equal(SurvivalDeathCause.Suffocation, r1.DeathCause);
        Assert.NotNull(r1.Evacuation);
        assertEqualEvac(r1.Evacuation!, r2.Evacuation!);
        Assert.Equal(r1.Message, r2.Message);
        Assert.False(string.IsNullOrWhiteSpace(r1.Message));
        Assert.Equal(first.ToJson(), second.ToJson());

        EvacuationReport report = r1.Evacuation!;
        Assert.Equal(1, report.EvacuationCount);
        Assert.InRange(report.LostPercent, 25, 50);
        Assert.NotEmpty(report.Lost);
        int lostStone = 0;
        int lostIron = 0;
        foreach (EvacuatedLoss loss in report.Lost)
        {
            if (loss.ItemId == ItemDefs.StoneId)
            {
                lostStone += loss.Count;
            }
            else if (loss.ItemId == ItemDefs.IronOreId)
            {
                lostIron += loss.Count;
            }
        }

        Assert.True(lostStone > 0);
        Assert.True(lostIron > 0);
        Assert.Equal(10 - lostStone, first.Personal.Container.CountOf(ItemDefs.StoneId));
        Assert.Equal(5 - lostIron, first.Personal.Container.CountOf(ItemDefs.IronOreId));
        Assert.Equal(1, first.Personal.Container.CountOf(ItemDefs.MultitoolMkIId));
        Assert.Equal(1, first.Personal.Container.CountOf(16));
        Assert.Equal(1, first.Personal.Container.CountOf(12));

        InventoryTestKit.Close(100, first.Survival.Health, 1e-6);
        InventoryTestKit.Close(first.Survival.MaxOxygenSeconds, first.Survival.OxygenSeconds, 1e-6);
        InventoryTestKit.Close(first.Survival.MaxSuitEnergy, first.Survival.SuitEnergy, 1e-6);
        InventoryTestKit.Close(0, first.Survival.RadiationDose, 1e-6);
        Assert.Equal(1, first.Survival.EvacuationCount);
        Assert.Equal(SurvivalDeathCause.Suffocation, first.Survival.LastDeathCause);
    }

    private static void assertEqualEvac(EvacuationReport left, EvacuationReport right)
    {
        Assert.Equal(left.EvacuationCount, right.EvacuationCount);
        Assert.Equal(left.Cause, right.Cause);
        Assert.Equal(left.LostPercent, right.LostPercent);
        Assert.Equal(left.Lost, right.Lost);
        Assert.Equal(left.Message, right.Message);
    }

    [Fact]
    public void Survival_GasGiant_RefusedWithoutStateChanges()
    {
        InventorySystem system = new();
        EnvironmentProfile gas = EnvironmentTable.Resolve(PlanetType.GasGiant, InventoryTestKit.SiteSeed, 0);
        double oxygenBefore = system.Survival.OxygenSeconds;
        SurvivalTickResult result = system.TickSurvival(gas, 10.0, 0x777UL);
        Assert.False(result.Valid);
        Assert.False(result.Evacuated);
        Assert.Contains("не сажаются", result.Message);
        InventoryTestKit.Close(oxygenBefore, system.Survival.OxygenSeconds, 1e-9);
        InventoryTestKit.Close(100, system.Survival.Health, 1e-9);
    }

    [Fact]
    public void Survival_InvalidDelta_IsNoOp()
    {
        InventorySystem system = new();
        EnvironmentProfile env = EnvironmentTable.Resolve(PlanetType.Oceanic, 18.0, 1.0, InventoryTestKit.SiteSeed, 0);
        SurvivalTickResult zero = system.TickSurvival(env, 0, 0x777UL);
        Assert.True(zero.Valid);
        Assert.Equal(0, zero.HealthDamage, 9);
        SurvivalTickResult negative = system.TickSurvival(env, -5, 0x777UL);
        Assert.True(negative.Valid);
        InventoryTestKit.Close(600, system.Survival.OxygenSeconds, 1e-9);
        InventoryTestKit.Close(100, system.Survival.Health, 1e-9);
    }

    [Fact]
    public void Survival_WeatherSequence_AndTwoRuns_Deterministic()
    {
        InventorySystem first = StarterKit.CreateNewGame();
        InventorySystem second = StarterKit.CreateNewGame();
        ulong seed = 0xACDCUL;
        for (int tick = 0; tick < 120; tick++)
        {
            double time = tick * 5.0;
            PlanetType type = tick < 40 ? PlanetType.Desert : tick < 80 ? PlanetType.Ice : PlanetType.Toxic;
            EnvironmentProfile env = EnvironmentTable.Resolve(type, seed, time);
            SurvivalTickResult a = first.TickSurvival(env, 5.0, seed);
            SurvivalTickResult b = second.TickSurvival(env, 5.0, seed);
            Assert.Equal(a.Valid, b.Valid);
            Assert.Equal(a.AirConverterActive, b.AirConverterActive);
            Assert.Equal(a.OxygenUsed, b.OxygenUsed);
            Assert.Equal(a.EnergyUsed, b.EnergyUsed);
            Assert.Equal(a.HealthDamage, b.HealthDamage);
            Assert.Equal(a.RadiationGain, b.RadiationGain);
            Assert.Equal(a.Evacuated, b.Evacuated);
            Assert.Equal(a.Message, b.Message);
        }

        Assert.Equal(first.ToJson(), second.ToJson());
        Assert.Equal(first.Survival.Health, second.Survival.Health);
        Assert.Equal(first.Survival.OxygenSeconds, second.Survival.OxygenSeconds);
    }
}
