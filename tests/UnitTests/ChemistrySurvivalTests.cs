using System;
using DarkSpace.Core.Chemistry;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Surface;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты интеграции химии/радиации в выживание: дозиметр и стадии, экранирование скафандра,
/// фон предметов, коррозия/токсичность, заражённость, лечение и сейв.
/// </summary>
public sealed class ChemistrySurvivalTests
{
    private const ulong Seed = InventoryTestKit.SiteSeed;

    [Fact]
    public void Protection_DerivedFromChemistryCatalog_KeepsLegacyShieldFactor()
    {
        SuitProtection bare = SurvivalChemistry.ProtectionFor(SuitHazardGear.None);
        Assert.Equal("suit-basic", bare.ProfileId);
        Assert.Equal(0.0, bare.RadiationResistance01, 12);
        Assert.Equal(1.0, bare.RadiationShieldFactor01, 12);
        Assert.Equal(0.0, bare.RadiationEnergyPerSecond, 12);

        SuitProtection shielded = SurvivalChemistry.ProtectionFor(
            new SuitHazardGear(false, false, false, true, false));
        Assert.Equal("suit-radiation", shielded.ProfileId);
        Assert.Equal(SurvivalSystem.RadiationShieldGainFactor, shielded.RadiationShieldFactor01, 12);
        Assert.Equal(SurvivalChemistry.RadiationShieldEnergyPerSecond, shielded.RadiationEnergyPerSecond, 12);

        SuitProtection filtered = SurvivalChemistry.ProtectionFor(
            new SuitHazardGear(false, false, true, false, false));
        Assert.Equal("suit-basic", filtered.ProfileId);
        Assert.Equal(SurvivalChemistry.FilterToxicityResistance01, filtered.ToxicityResistance01, 12);
        Assert.Equal(1.0 - SurvivalChemistry.FilterToxicityResistance01, filtered.ToxicityLeak01, 12);
        Assert.Equal(SurvivalChemistry.FilterEnergyPerSecond, filtered.ToxicityEnergyPerSecond, 12);

        ProtectionProfile profile = SurvivalChemistry.BuildProfile(shielded);
        ProtectionEffect effect = profile.Evaluate(HazardKind.Radiation, 0.9, energyAvailable: true);
        Assert.True(effect.IsActive);
        Assert.Equal(0.9 * SurvivalSystem.RadiationShieldGainFactor, effect.EffectiveLevel, 12);
        ProtectionEffect noEnergy = profile.Evaluate(HazardKind.Radiation, 0.9, energyAvailable: false);
        Assert.False(noEnergy.IsActive);
        Assert.Equal(0.9, noEnergy.EffectiveLevel, 12);
    }

    [Fact]
    public void Evaluate_BackgroundAndShield_ProducesLegacyDoseScaleAndRatio()
    {
        EnvironmentProfile radioactive = EnvironmentTable.Resolve(
            PlanetType.Radioactive, 200.0, 1.0, Seed, 0.0);
        var suit = new SurvivalState();

        SurvivalChemistryState bare = SurvivalChemistry.Evaluate(
            radioactive, suit, SuitHazardGear.None, null);
        SurvivalChemistryState shielded = SurvivalChemistry.Evaluate(
            radioactive, suit, new SuitHazardGear(false, false, false, true, true), null);

        Assert.True(radioactive.RadiationLevel > 0.5);
        Assert.Equal(0.0, bare.CarriedDoseRateSvPerHour, 12);
        Assert.Equal(
            radioactive.RadiationLevel * SurvivalSystem.RadiationGainFactor,
            bare.DoseGainPerSecond,
            12);
        Assert.Equal(
            bare.DoseGainPerSecond * SurvivalSystem.RadiationShieldGainFactor,
            shielded.DoseGainPerSecond,
            12);
        Assert.True(bare.IsAlarm);
        Assert.Equal(RadiationSicknessStage.None, bare.Stage);
        Assert.Equal("норма", bare.StageLabel);
        Assert.True(shielded.DoseRateMicroSvPerHour > 0.0);
        Assert.True(shielded.DoseRateMicroSvPerHour < bare.DoseRateMicroSvPerHour);
        Assert.Equal(0.0, bare.CorrosionDamagePerSecond, 12);
    }

    [Fact]
    public void Evaluate_StageAndAlarm_FollowDoseThresholdsFromKernel()
    {
        EnvironmentProfile rocky = EnvironmentTable.Resolve(PlanetType.Rocky, 10.0, 0.6, Seed, 0.0);
        var suit = new SurvivalState { RadiationDose = 30.0 };
        SurvivalChemistryState prodromal = SurvivalChemistry.Evaluate(
            rocky, suit, SuitHazardGear.None, null);
        Assert.Equal(RadiationSicknessStage.Prodromal, prodromal.Stage);
        Assert.Equal("продромальная", prodromal.StageLabel);
        Assert.False(prodromal.IsAlarm);

        suit.RadiationDose = 100.0;
        SurvivalChemistryState mild = SurvivalChemistry.Evaluate(
            rocky, suit, SuitHazardGear.None, null);
        Assert.Equal(RadiationSicknessStage.Mild, mild.Stage);
        Assert.True(mild.IsAlarm);
    }

    [Fact]
    public void Scan_RadioactiveItems_IsDeterministicAndOrdered()
    {
        ItemStack uranium = new(ItemDefs.UraniumId, 2);
        ItemStack isotopes = new(ItemDefs.IsotopesId, 1);
        ItemStack stone = new(ItemDefs.StoneId, 5);
        ItemStack?[] slots = { uranium, stone, isotopes };

        var first = SurvivalChemistry.ScanContainer(slots, 0.02);
        var second = SurvivalChemistry.ScanContainer(slots, 0.02);
        Assert.Equal(first, second);
        Assert.Equal(2, first.Count);
        Assert.Equal(0, first[0].SlotIndex);
        Assert.Equal(ItemDefs.UraniumId, first[0].ItemId);
        Assert.Equal(2, first[1].SlotIndex);
        Assert.Equal(ItemDefs.IsotopesId, first[1].ItemId);
        Assert.True(first[0].Profile.DoseRateAtDistanceSvPerHour > 0.0);
        Assert.True(
            first[1].Profile.DoseRateAtDistanceSvPerHour > first[0].Profile.DoseRateAtDistanceSvPerHour);
        Assert.True(first[1].Profile.RequiresShielding);
        Assert.True(first[1].Profile.RequiredResistance01 > 0.0);

        Assert.True(SurvivalChemistry.IsRadioactiveItem(ItemDefs.UraniumId));
        Assert.False(SurvivalChemistry.IsRadioactiveItem(ItemDefs.StoneId));
        Assert.Null(SurvivalChemistry.ScanItem(stone, 1.0));
        Assert.Contains("ФОН ПРЕДМЕТА", SurvivalChemistry.ItemScanLine(isotopes, 0.02));
        Assert.Equal(string.Empty, SurvivalChemistry.ItemScanLine(stone, 0.02));

        string cargo = SurvivalChemistry.CargoScanLine(slots, 0.02);
        Assert.Contains("ФОН ГРУЗА", cargo);
        Assert.Contains("НУЖНА ЗАЩИТА", cargo);
        Assert.Equal(string.Empty, SurvivalChemistry.CargoScanLine(new ItemStack?[] { stone }, 0.02));
    }

    [Fact]
    public void Hud_DosimeterLine_AddsRadiationStageAtThreshold()
    {
        EnvironmentProfile radioactive = EnvironmentTable.Resolve(
            PlanetType.Radioactive, 200.0, 1.0, Seed, 0.0);
        SurfaceLayout layout = SurfaceLayoutGenerator.Create(
            Seed, PlanetType.Radioactive, 1.0, Seed, LandingSiteKind.OpenGround);
        var suit = new SurvivalState { RadiationDose = 30.0 };
        SurfaceHazardState state = SurfaceHazardModel.Evaluate(
            radioactive, layout, 0.0, 0.0, suit,
            new SuitHazardGear(false, false, false, false, true));

        string line = SurfaceHudFormatter.HazardStatusLine(state);
        Assert.Contains("ДОЗИМЕТР", line);
        Assert.Contains("продромальная", line);
    }

    [Fact]
    public void Evaluate_CarriedItems_AddFieldAndRaiseDoseGain()
    {
        EnvironmentProfile rocky = EnvironmentTable.Resolve(PlanetType.Rocky, 10.0, 0.6, Seed, 0.0);
        var suit = new SurvivalState();
        ItemStack?[] empty = Array.Empty<ItemStack?>();
        ItemStack?[] cargo = { new ItemStack(ItemDefs.IsotopesId, 3) };

        SurvivalChemistryState clean = SurvivalChemistry.Evaluate(
            rocky, suit, SuitHazardGear.None, empty);
        SurvivalChemistryState hot = SurvivalChemistry.Evaluate(
            rocky, suit, SuitHazardGear.None, cargo);

        Assert.Equal(0.0, clean.CarriedDoseRateSvPerHour, 12);
        Assert.True(hot.CarriedDoseRateSvPerHour > 0.0);
        Assert.True(hot.BackgroundDoseRateSvPerHour > 0.0);
        Assert.True(hot.DoseGainPerSecond > clean.DoseGainPerSecond);
        Assert.Single(hot.Carried);
        Assert.Equal(ItemDefs.IsotopesId, hot.Carried[0].ItemId);
    }

    [Fact]
    public void Tick_ChemistryPath_AccumulatesDoseAndContamination_ThenDamages()
    {
        EnvironmentProfile radioactive = EnvironmentTable.Resolve(
            PlanetType.Radioactive, 200.0, 1.0, Seed, 0.0);
        InventorySystem system = new();
        SurvivalChemistryState chemistry = SurvivalChemistry.Evaluate(
            radioactive, system.Survival, SuitHazardGear.None, system.Personal.Slots);

        SurvivalTickResult tick = system.TickSurvival(radioactive, 60.0, 0x777UL, null, chemistry);
        Assert.True(tick.Valid);
        Assert.True(tick.RadiationGain > 0.0);
        Assert.True(system.Survival.RadiationDose > 5.0);
        Assert.True(system.Survival.ContaminationBq > 0.0);
        Assert.Equal(tick.RadiationGain, system.Survival.RadiationDose, 9);

        system.Survival.RadiationDose = SurvivalSystem.RadiationDoseDamageThreshold + 20.0;
        chemistry = SurvivalChemistry.Evaluate(
            radioactive, system.Survival, SuitHazardGear.None, system.Personal.Slots);
        SurvivalTickResult damage = system.TickSurvival(radioactive, 1.0, 0x777UL, null, chemistry);
        Assert.True(damage.HealthDamage > 0.1);
        Assert.True(system.Survival.Health < 100.0);
    }

    [Fact]
    public void Tick_ChemistryPath_FilterReducesToxicityAndCorrosion_CostsEnergy()
    {
        EnvironmentProfile toxic = EnvironmentTable.Resolve(
            PlanetType.Toxic, 35.0, 1.1, Seed, 0.0);
        InventorySystem bare = new();
        InventorySystem filtered = new();
        Assert.True(filtered.Personal.Add(ItemDefs.FilterId, 1).Success);

        SurvivalChemistryState bareChem = SurvivalChemistry.Evaluate(
            toxic, bare.Survival, SuitHazardGear.None, bare.Personal.Slots);
        SurvivalChemistryState filterChem = SurvivalChemistry.Evaluate(
            toxic, filtered.Survival,
            new SuitHazardGear(false, false, true, false, false), filtered.Personal.Slots);

        Assert.True(bareChem.ToxicityDamagePerSecond > 0.0);
        Assert.True(bareChem.CorrosionDamagePerSecond > 0.0);
        Assert.True(filterChem.ToxicityDamagePerSecond < bareChem.ToxicityDamagePerSecond);
        Assert.True(filterChem.CorrosionDamagePerSecond < bareChem.CorrosionDamagePerSecond);
        Assert.True(filterChem.EnergyCostPerSecond > bareChem.EnergyCostPerSecond);

        SurvivalTickResult dirty = bare.TickSurvival(toxic, 10.0, 0x777UL, null, bareChem);
        SurvivalTickResult clean = filtered.TickSurvival(toxic, 10.0, 0x777UL, null, filterChem);
        Assert.True(dirty.EnergyUsed < clean.EnergyUsed);
        Assert.True(dirty.HealthDamage > clean.HealthDamage);
        Assert.True(filtered.Survival.Health > bare.Survival.Health);
    }

    [Fact]
    public void Tick_ChemistryPath_RadiationShieldReducesDose_AndConsumesEnergy()
    {
        EnvironmentProfile radioactive = EnvironmentTable.Resolve(
            PlanetType.Radioactive, 200.0, 1.0, Seed, 0.0);
        InventorySystem bare = new();
        InventorySystem shielded = new();
        Assert.True(shielded.Personal.Add(ItemDefs.RadiationShieldId, 1).Success);
        Assert.True(shielded.Personal.Add(ItemDefs.DosimeterId, 1).Success);

        SurvivalChemistryState bareChem = SurvivalChemistry.Evaluate(
            radioactive, bare.Survival, SuitHazardGear.None, bare.Personal.Slots);
        SurvivalChemistryState shieldChem = SurvivalChemistry.Evaluate(
            radioactive, shielded.Survival,
            new SuitHazardGear(false, false, false, true, true), shielded.Personal.Slots);

        SurvivalTickResult plain = bare.TickSurvival(radioactive, 10.0, 0x5EEDUL, null, bareChem);
        SurvivalTickResult protectedTick = shielded.TickSurvival(
            radioactive, 10.0, 0x5EEDUL, null, shieldChem);

        Assert.Equal(
            plain.RadiationGain * SurvivalSystem.RadiationShieldGainFactor,
            protectedTick.RadiationGain,
            9);
        Assert.True(protectedTick.EnergyUsed > plain.EnergyUsed);
        Assert.True(shielded.Survival.RadiationDose < bare.Survival.RadiationDose);
    }

    [Fact]
    public void Save_PersistsContaminationAndDose()
    {
        InventorySystem system = new();
        system.Survival.RadiationDose = 42.5;
        system.Survival.ContaminationBq = 12_345.0;

        string json = system.ToJson();
        InventorySystem restored = InventorySystem.ReadJson(json);

        Assert.Equal(json, restored.ToJson());
        InventoryTestKit.Close(42.5, restored.Survival.RadiationDose, 1e-9);
        InventoryTestKit.Close(12_345.0, restored.Survival.ContaminationBq, 1e-9);
        Assert.Contains("\"contaminationBq\":12345", json);
    }

    [Fact]
    public void Treatment_AntiRad_RemovesDoseAndMostContamination()
    {
        InventorySystem system = new();
        Assert.True(system.Personal.Add(ItemDefs.AntiRadId, 1).Success);
        system.Survival.RadiationDose = 60.0;
        system.Survival.ContaminationBq = 1_000.0;
        int slot = InventoryTestKit.FindSlot(system.Personal, ItemDefs.AntiRadId);

        InventoryResult result = system.UseSlot(slot);
        Assert.True(result.Success, result.Message);
        InventoryTestKit.Close(10.0, system.Survival.RadiationDose, 1e-9);
        InventoryTestKit.Close(100.0, system.Survival.ContaminationBq, 1e-9);
        Assert.Equal(0, system.Personal.Container.CountOf(ItemDefs.AntiRadId));
    }
}