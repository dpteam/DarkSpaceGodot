using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Data.Save;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Surface;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты локальных опасностей поверхности: жара/ожог у лавы, токсины/кислота, радиация и дозиметр,
/// защита модулями и сценарии вылазки на разных типах планет (без изменения снимка/digest).
/// </summary>
public sealed class SurfaceHazardTests
{
    private const ulong LayoutSeed = 0x51A7E5UL;
    private const ulong SiteSeed = 0x5EED51UL;

    [Fact]
    public void Hazard_LavaContact_HotterThanPad_BurnsWithModifiers()
    {
        SurfaceLayout layout = Layout(PlanetType.Volcanic, 1.3, SurfaceLiquid.Lava);
        (double lavaX, double lavaZ) = FindGround(layout, SurfaceGroundKind.Lava);
        EnvironmentProfile ambient = EnvironmentTable.Resolve(PlanetType.Volcanic, 400.0, 1.3, SiteSeed, 0.0);
        var suit = SurvivalSystem.CreateDefaultState();

        SurfaceHazardState lava = SurfaceHazardModel.Evaluate(
            ambient, layout, lavaX, lavaZ, suit, SuitHazardGear.None);
        SurfaceHazardState pad = SurfaceHazardModel.Evaluate(ambient, layout, 0.0, 0.0, suit, SuitHazardGear.None);

        Assert.True(lava.LavaContact01 > 0.9, $"контакт с лавой {lava.LavaContact01}");
        Assert.True(lava.TemperatureC > pad.TemperatureC + 100.0, $"{lava.TemperatureC} vs {pad.TemperatureC}");
        Assert.True(lava.TemperatureC > 600.0);
        Assert.Equal(SurfaceHazardStatus.Burn, lava.Status);
        Assert.True(lava.Has(SurfaceHazardWarning.Burn));
        Assert.True(lava.Has(SurfaceHazardWarning.LavaContact));
        Assert.Equal(SurvivalSystem.LavaBurnDamagePerSecond, lava.BurnDamagePerSecond, 6);
        Assert.True(lava.TotalDamagePerSecond > 5.0);
        Assert.Equal(lava.TemperatureC, lava.Environment.TemperatureC, 9);
        Assert.Equal(0.0, pad.LavaContact01, 9);
        Assert.Equal(0.0, pad.BurnDamagePerSecond, 9);
        Assert.Equal(SurfaceHazardStatus.Hot, pad.Status);
        Assert.True(pad.Has(SurfaceHazardWarning.Hot));
    }

    [Fact]
    public void Hazard_CoolerHalvesBurnAndSoak_HeaterAndFilterAndShieldReduceHazard()
    {
        SurfaceLayout volcanic = Layout(PlanetType.Volcanic, 1.3, SurfaceLiquid.Lava);
        (double lavaX, double lavaZ) = FindGround(volcanic, SurfaceGroundKind.Lava);
        EnvironmentProfile hot = EnvironmentTable.Resolve(PlanetType.Volcanic, 400.0, 1.3, SiteSeed, 0.0);
        var suit = SurvivalSystem.CreateDefaultState();
        SurfaceHazardState bare = SurfaceHazardModel.Evaluate(hot, volcanic, lavaX, lavaZ, suit, SuitHazardGear.None);
        SurfaceHazardState cooled = SurfaceHazardModel.Evaluate(
            hot, volcanic, lavaX, lavaZ, suit, new SuitHazardGear(true, false, false, false, false));
        Assert.Equal(bare.BurnDamagePerSecond * SurvivalSystem.BurnCoolerFactor, cooled.BurnDamagePerSecond, 6);
        Assert.Equal(
            bare.HeatSoakDamagePerSecond * (SurvivalSystem.HeatSoakCoolerFactor / SurvivalSystem.HeatSoakFactor),
            cooled.HeatSoakDamagePerSecond,
            6);

        SurfaceLayout toxic = Layout(PlanetType.Toxic, 1.1, SurfaceLiquid.Acid);
        (double acidX, double acidZ) = FindGround(toxic, SurfaceGroundKind.Acid);
        EnvironmentProfile acid = EnvironmentTable.Resolve(PlanetType.Toxic, 120.0, 1.1, SiteSeed, 0.0);
        SurfaceHazardState noFilter = SurfaceHazardModel.Evaluate(acid, toxic, acidX, acidZ, suit, SuitHazardGear.None);
        SurfaceHazardState filtered = SurfaceHazardModel.Evaluate(
            acid, toxic, acidX, acidZ, suit, new SuitHazardGear(false, false, true, false, false));
        Assert.True(noFilter.AcidProximity01 > 0.9);
        Assert.True(noFilter.ToxicityLevel > acid.ToxicityLevel);
        Assert.True(noFilter.Has(SurfaceHazardWarning.AcidContact));
        Assert.True(noFilter.ToxicityDamagePerSecond > filtered.ToxicityDamagePerSecond * 10.0);
        Assert.False(noFilter.Gear.Filter);
        Assert.True(filtered.Gear.Filter);

        SurfaceLayout ice = Layout(PlanetType.Ice, 0.65, SurfaceLiquid.None);
        EnvironmentProfile cold = EnvironmentTable.Resolve(PlanetType.Ice, -160.0, 0.65, SiteSeed, 0.0);
        SurfaceHazardState warmSuit = SurfaceHazardModel.Evaluate(cold, ice, 0.0, 0.0, suit, SuitHazardGear.None);
        Assert.True(warmSuit.Has(SurfaceHazardWarning.Cold));
        Assert.Equal(SurfaceHazardStatus.Cold, warmSuit.Status);
        Assert.Equal(0.0, warmSuit.ColdDamagePerSecond, 6);

        suit.SuitEnergy = 0.0;
        SurfaceHazardState frozen = SurfaceHazardModel.Evaluate(cold, ice, 0.0, 0.0, suit, SuitHazardGear.None);
        Assert.True(frozen.ColdDamagePerSecond > 1.0);
    }

    [Fact]
    public void Hazard_Dosimeter_ReportsMicroSvPerHourAndDose_WithChemistryKernel()
    {
        SurfaceLayout radioactive = Layout(PlanetType.Radioactive, 1.0, SurfaceLiquid.Acid);
        EnvironmentProfile ambient = EnvironmentTable.Resolve(PlanetType.Radioactive, 200.0, 1.0, SiteSeed, 0.0);
        var suit = SurvivalSystem.CreateDefaultState();
        var withGear = new SuitHazardGear(false, false, false, false, true);
        SurfaceHazardState state = SurfaceHazardModel.Evaluate(ambient, radioactive, 0.0, 0.0, suit, withGear);

        Assert.True(state.RadiationLevel > 0.5);
        Assert.InRange(state.DoseRateMicroSvPerHour, 300.0, 1000.0);
        Assert.True(state.Has(SurfaceHazardWarning.Radiation));
        Assert.True(state.IsAlarm);
        string line = SurfaceHudFormatter.HazardStatusLine(state);
        Assert.Contains("мкЗв/ч", line);
        Assert.Contains("ДОЗА", line);
        Assert.Equal("0 мЗв", SurfaceHudFormatter.Dose(0.0));
        Assert.Equal("300 мЗв", SurfaceHudFormatter.Dose(300.0));
        Assert.Equal("1.2 Зв", SurfaceHudFormatter.Dose(1200.0));

        SurfaceHazardState noDosimeter = state with { Gear = SuitHazardGear.None };
        Assert.Contains("дозиметра нет", SurfaceHudFormatter.HazardStatusLine(noDosimeter));
        Assert.Contains("модулей нет", SurfaceHudFormatter.GearSummary(SuitHazardGear.None));
        Assert.Contains("дозиметр", SurfaceHudFormatter.GearSummary(withGear));

        suit.RadiationDose = SurvivalSystem.RadiationDoseDamageThreshold + 10.0;
        SurfaceHazardState sick = SurfaceHazardModel.Evaluate(ambient, radioactive, 0.0, 0.0, suit, withGear);
        Assert.True(sick.Has(SurfaceHazardWarning.RadiationSickness));
        Assert.True(sick.RadiationDamagePerSecond > 0.0);
        Assert.Contains("радиация", SurfaceHudFormatter.HazardDetailLine(sick));
        Assert.NotEqual("норма", SurfaceHazardModel.RadiationStageLabel(sick.DoseMilliSv));
    }

    [Fact]
    public void Hazard_BarrenPad_IsNormalWithoutWarningsOrDamage()
    {
        SurfaceLayout rocky = Layout(PlanetType.Rocky, 0.6, SurfaceLiquid.None);
        EnvironmentProfile day = FindDayProfile(PlanetType.Rocky, 10.0, 0.6);
        SurfaceHazardState state = SurfaceHazardModel.Evaluate(
            day, rocky, 0.0, 0.0, SurvivalSystem.CreateDefaultState(), SuitHazardGear.None);
        Assert.Equal(SurfaceHazardStatus.None, state.Status);
        Assert.False(state.Has(SurfaceHazardWarning.Burn));
        Assert.False(state.Has(SurfaceHazardWarning.Hot));
        Assert.False(state.Has(SurfaceHazardWarning.Toxicity));
        Assert.False(state.Has(SurfaceHazardWarning.Radiation));
        Assert.Equal(0.0, state.TotalDamagePerSecond, 9);
        Assert.False(state.IsAlarm);
        Assert.Contains("НОРМА", SurfaceHudFormatter.HazardStatusLine(state));
    }

    [Fact]
    public void Survival_BurnAndHeatSoak_AndRadiationShield_AreApplied()
    {
        SurfaceLayout volcanic = Layout(PlanetType.Volcanic, 1.3, SurfaceLiquid.Lava);
        (double lavaX, double lavaZ) = FindGround(volcanic, SurfaceGroundKind.Lava);
        EnvironmentProfile ambient = EnvironmentTable.Resolve(PlanetType.Volcanic, 400.0, 1.3, SiteSeed, 0.0);

        InventorySystem bare = StarterKit.CreateForSurface(PlanetType.Volcanic);
        SurfaceHazardState bareHazard = SurfaceHazardModel.Evaluate(
            ambient, volcanic, lavaX, lavaZ, bare.Survival, SurfaceHazardModel.DetectGear(bare.Personal.Container));
        SurvivalTickResult burned = bare.TickSurvival(bareHazard.Environment, 1.0, 0x5EEDUL, bareHazard);
        Assert.Equal(bareHazard.TotalDamagePerSecond, burned.HealthDamage, 6);
        Assert.True(bare.Survival.Health < 100.0 - SurvivalSystem.LavaBurnDamagePerSecond);

        InventorySystem cooled = StarterKit.CreateForSurface(PlanetType.Volcanic);
        Assert.True(cooled.Personal.Add(ItemDefs.CoolerId, 1).Success);
        SurfaceHazardState cooledHazard = SurfaceHazardModel.Evaluate(
            ambient, volcanic, lavaX, lavaZ, cooled.Survival, SurfaceHazardModel.DetectGear(cooled.Personal.Container));
        Assert.True(cooledHazard.Gear.Cooler);
        SurvivalTickResult cooledTick = cooled.TickSurvival(cooledHazard.Environment, 1.0, 0x5EEDUL, cooledHazard);
        Assert.True(cooledTick.HealthDamage < burned.HealthDamage * 0.6);

        EnvironmentProfile radioactive = EnvironmentTable.Resolve(PlanetType.Radioactive, 200.0, 1.0, SiteSeed, 0.0);
        InventorySystem noShield = StarterKit.CreateForSurface(PlanetType.Radioactive);
        InventorySystem withShield = StarterKit.CreateForSurface(PlanetType.Radioactive);
        Assert.True(withShield.Personal.Add(ItemDefs.RadiationShieldId, 1).Success);
        SurvivalTickResult plain = noShield.TickSurvival(radioactive, 10.0, 0x5EEDUL);
        SurvivalTickResult shielded = withShield.TickSurvival(radioactive, 10.0, 0x5EEDUL);
        Assert.True(plain.RadiationGain > 0.0);
        Assert.Equal(plain.RadiationGain * SurvivalSystem.RadiationShieldGainFactor, shielded.RadiationGain, 6);
        Assert.True(withShield.Survival.RadiationDose < noShield.Survival.RadiationDose);
    }

    [Fact]
    public void Craft_DosimeterAndRadiationShield_RecipesExistAndWork()
    {
        InventorySystem system = new();
        Assert.True(system.Personal.Add(ItemDefs.QuartzId, 2).Success);
        Assert.True(system.Personal.Add(ItemDefs.CopperId, 1).Success);
        Assert.True(system.Personal.Add(ItemDefs.RareEarthMetalsId, 1).Success);
        InventoryResult dosimeter = system.Craft(RecipeCatalog.Dosimeter);
        Assert.True(dosimeter.Success, dosimeter.Message);
        Assert.Equal(1, system.Personal.Container.CountOf(ItemDefs.DosimeterId));

        InventorySystem shield = new();
        Assert.True(shield.Personal.Add(ItemDefs.IronOreId, 3).Success);
        Assert.True(shield.Personal.Add(ItemDefs.UraniumId, 1).Success);
        Assert.True(shield.Personal.Add(ItemDefs.CryoSaltsId, 1).Success);
        InventoryResult made = shield.Craft(RecipeCatalog.RadiationShield);
        Assert.True(made.Success, made.Message);
        Assert.Equal(1, shield.Personal.Container.CountOf(ItemDefs.RadiationShieldId));
    }

    [Fact]
    public void Scenario_Integrated_VolcanicToxicRadioactive_AndProtectedRuns()
    {
        (ulong vSeed, int vSys, int vBody) = FindBody(PlanetType.Volcanic);
        (ulong tSeed, int tSys, int tBody) = FindBody(PlanetType.Toxic);
        (ulong rSeed, int rSys, int rBody) = FindBody(PlanetType.Radioactive);
        (ulong bSeed, int bSys, int bBody) = FindBody(PlanetType.Rocky);

        // Barren: 20 секунд на поверхности — здоровье целое, доза мизерная, энергия почти не тратится.
        SimulationSnapshot barren = WalkFor(bSeed, bSys, bBody, StarterKit.CreateForSurface(PlanetType.Rocky), 20.0);
        Assert.Equal(100.0, barren.Expedition.Survival.Health, 6);
        Assert.True(barren.Expedition.Survival.RadiationDose < SurvivalSystem.RadiationDoseDamageThreshold);
        Assert.True(barren.Expedition.Survival.SuitEnergy > 85.0);

        // Вулкан: жарко, энергия тает на охлаждение, идёт урон; с охладителем медленнее.
        SimulationSnapshot volcanic = WalkFor(vSeed, vSys, vBody, StarterKit.CreateForSurface(PlanetType.Volcanic), 20.0);
        InventorySystem volcanicCooled = StarterKit.CreateForSurface(PlanetType.Volcanic);
        Assert.True(volcanicCooled.Personal.Add(ItemDefs.CoolerId, 1).Success);
        SimulationSnapshot cooled = WalkFor(vSeed, vSys, vBody, volcanicCooled, 20.0);
        Assert.True(volcanic.Expedition.Environment!.TemperatureC > EnvironmentTable.HotThresholdC);
        Assert.True(volcanic.Expedition.Survival.SuitEnergy < 60.0, $"энергия {volcanic.Expedition.Survival.SuitEnergy}");
        Assert.True(volcanic.Expedition.Survival.Health < 100.0, $"здоровье {volcanic.Expedition.Survival.Health}");
        Assert.True(cooled.Expedition.Survival.SuitEnergy > volcanic.Expedition.Survival.SuitEnergy);
        Assert.True(cooled.Expedition.Survival.Health > volcanic.Expedition.Survival.Health);

        // Токсичная: без фильтра здоровье падает; с фильтром — заметно медленнее.
        SimulationSnapshot toxic = WalkFor(tSeed, tSys, tBody, StarterKit.CreateForSurface(PlanetType.Toxic), 20.0);
        InventorySystem toxicFilter = StarterKit.CreateForSurface(PlanetType.Toxic);
        Assert.True(toxicFilter.Personal.Add(ItemDefs.FilterId, 1).Success);
        SimulationSnapshot filtered = WalkFor(tSeed, tSys, tBody, toxicFilter, 20.0);
        Assert.True(toxic.Expedition.Environment!.ToxicityLevel > 0.5);
        Assert.True(toxic.Expedition.Survival.Health < 100.0, $"здоровье {toxic.Expedition.Survival.Health}");
        Assert.True(filtered.Expedition.Survival.Health > toxic.Expedition.Survival.Health);

        // Радиоактивная: доза растёт; с радиационной защитой — медленнее.
        SimulationSnapshot radioactive = WalkFor(rSeed, rSys, rBody, StarterKit.CreateForSurface(PlanetType.Radioactive), 20.0);
        InventorySystem radioactiveShield = StarterKit.CreateForSurface(PlanetType.Radioactive);
        Assert.True(radioactiveShield.Personal.Add(ItemDefs.RadiationShieldId, 1).Success);
        SimulationSnapshot shielded = WalkFor(rSeed, rSys, rBody, radioactiveShield, 20.0);
        Assert.True(radioactive.Expedition.Survival.RadiationDose > 1.0);
        Assert.True(shielded.Expedition.Survival.RadiationDose < radioactive.Expedition.Survival.RadiationDose);
    }

    private static SimulationSnapshot WalkFor(
        ulong seed, int systemIndex, int bodyIndex, InventorySystem kit, double seconds)
    {
        var state = new ExpeditionSaveState { Inventory = kit.CaptureSave() };
        var sim = new WorldSimulation(seed, initialExpedition: state);
        sim.SetCurrentSystem(0, systemIndex);
        M0TestKit.LandOnBody(sim, bodyIndex);
        sim.Enqueue(new ExpeditionCommand(1, sim.Tick, ExpeditionAction.ExitShip, 0, 0));
        sim.Advance(M0TestKit.Dt);
        Assert.True(sim.CaptureSnapshot().Expedition.Outside);
        int ticks = (int)Math.Round(seconds / M0TestKit.Dt);
        for (int i = 0; i < ticks; i++)
        {
            sim.Advance(M0TestKit.Dt);
        }

        return sim.CaptureSnapshot();
    }

    private static SurfaceLayout Layout(PlanetType type, double gravity, SurfaceLiquid expectedLiquid)
    {
        SurfaceLayout layout = SurfaceLayoutGenerator.Create(
            LayoutSeed, type, gravity, SiteSeed, LandingSiteKind.OpenGround);
        Assert.Equal(expectedLiquid, layout.Liquid);
        return layout;
    }

    private static EnvironmentProfile FindDayProfile(PlanetType type, double temperature, double gravity)
    {
        for (double time = 0; time < 2000; time += 5)
        {
            EnvironmentProfile profile = EnvironmentTable.Resolve(type, temperature, gravity, SiteSeed, time);
            if (!profile.IsNight)
            {
                return profile;
            }
        }

        throw new InvalidOperationException("Не найдено дневное время суток.");
    }

    private static (double X, double Z) FindGround(SurfaceLayout layout, SurfaceGroundKind kind)
    {
        double limit = layout.WalkableLimitMeters;
        for (double z = -limit; z <= limit; z += 2.0)
        {
            for (double x = -limit; x <= limit; x += 2.0)
            {
                if (Math.Sqrt((x * x) + (z * z)) <= layout.PadBlendRadiusMeters + 1.0)
                {
                    continue;
                }

                if (SurfaceGroundModel.KindAt(layout, x, z) == kind)
                {
                    return (x, z);
                }
            }
        }

        throw new InvalidOperationException($"На участке {layout.PlanetType} не найден грунт {kind}.");
    }

    private static readonly object BodyGate = new();
    private static readonly Dictionary<PlanetType, (ulong Seed, int System, int Body)> BodyCache = new();
    private static readonly ulong[] CandidateSeeds = BuildCandidateSeeds();

    private static ulong[] BuildCandidateSeeds()
    {
        var seeds = new ulong[24];
        for (int i = 0; i < seeds.Length; i++)
        {
            seeds[i] = 0x571A7104UL + (ulong)i;
        }

        return seeds;
    }

    private static (ulong Seed, int System, int Body) FindBody(PlanetType type)
    {
        lock (BodyGate)
        {
            if (BodyCache.TryGetValue(type, out var cached))
            {
                return cached;
            }
        }

        foreach (ulong seed in CandidateSeeds)
        {
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(seed, 0);
            for (int system = 0; system < galaxy.StarCount; system++)
            {
                StarSystemModel model = StarSystemModel.Create(galaxy, system);
                for (int body = 0; body < model.BodyCount; body++)
                {
                    PlanetData planet = model.Body(body).Planet;
                    if (planet.Type != type)
                    {
                        continue;
                    }

                    // «Barren — нормально»: берём умеренный каменный мир, а не раскалённую случайную скалу.
                    if (type == PlanetType.Rocky && (planet.TemperatureCelsius < -5.0 || planet.TemperatureCelsius > 25.0))
                    {
                        continue;
                    }

                    var found = (seed, system, body);
                    lock (BodyGate)
                    {
                        BodyCache[type] = found;
                    }

                    return found;
                }
            }
        }

        throw new InvalidOperationException($"Не найдена планета типа {type}.");
    }
}