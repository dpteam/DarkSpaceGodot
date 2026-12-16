using System;
using DarkSpace.Core.Combat;
using DarkSpace.Core.Data;
using DarkSpace.Core.Shipyard;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Physics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Unit-тесты производных ТТХ: масса, Δv, тяга, трюм, манёвренность, бой и предупреждения.</summary>
public sealed class ShipyardDerivedStatsTests
{
    [Fact]
    public void DefaultBuild_MatchesShipPhysicsProfileDefault()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        ShipDerivedStats stats = ShipyardSystem.ComputeStats(build);
        ShipPhysicsProfile reference = ShipPhysicsProfile.Default;

        Assert.Equal(50.0, stats.DryMass);
        Assert.Equal(50.0, stats.FuelMass);
        Assert.Equal(100.0, stats.LoadedMass);
        Assert.Equal(WorldSimulation.TradeCargoCapacity, stats.CargoCapacity);
        Assert.Equal(reference.DryMass, stats.DryMass);
        Assert.Equal(reference.FuelMass, stats.FuelMass);
        Assert.Equal(reference.TotalMass, stats.LoadedMass);
        Assert.Equal(reference.Thrust, stats.Thrust);
        Assert.Equal(reference.ExhaustVelocity, stats.ExhaustVelocity);
        Assert.Equal(reference.DeltaVBudget, stats.DeltaV);
        Assert.Equal(reference.MassFlowRate(reference.Thrust), stats.MassFlowRate);
        Assert.Equal(0.3742994775, stats.DeltaV, 10);
        Assert.InRange(stats.BurnTimeSeconds, 60.0 - 1e-9, 60.0 + 1e-9);

        Assert.Equal(reference.SpeedAcceleration, stats.InitialAcceleration, 12);
        Assert.Equal(reference.SpeedAcceleration, stats.SpeedAcceleration, 12);
        Assert.Equal(reference.MaxSpeed, stats.MaxSpeed);
        Assert.Equal(reference.AngularAcceleration, stats.AngularAcceleration);
        Assert.Equal(reference.MaxAngularRate, stats.MaxAngularRate);
        Assert.Equal(reference.AngularDamping, stats.AngularDamping);
        Assert.Equal(reference.TurnResponsiveness, stats.TurnResponsiveness);
        Assert.Equal(reference.PitchAuthority, stats.PitchAuthority);
        Assert.Equal(reference.YawAuthority, stats.YawAuthority);
        Assert.Equal(reference.RollAuthority, stats.RollAuthority);
        Assert.Equal(reference.LateralThrustFactor, stats.LateralThrustFactor);
        Assert.Equal(reference.ReverseThrustFactor, stats.ReverseThrustFactor);

        ShipPhysicsProfile mapped = stats.ToPhysicsProfile();
        mapped.Validate();
        Assert.Equal(reference.DryMass, mapped.DryMass);
        Assert.Equal(reference.FuelMass, mapped.FuelMass);
        Assert.Equal(reference.Thrust, mapped.Thrust);
        Assert.Equal(reference.ExhaustVelocity, mapped.ExhaustVelocity);
        Assert.Equal(reference.SpeedAcceleration, mapped.SpeedAcceleration, 12);
        Assert.Equal(reference.MaxSpeed, mapped.MaxSpeed);
        Assert.Equal(reference.AngularAcceleration, mapped.AngularAcceleration);
        Assert.Equal(reference.MaxAngularRate, mapped.MaxAngularRate);
        Assert.Equal(reference.AngularDamping, mapped.AngularDamping);
        Assert.Equal(reference.TurnResponsiveness, mapped.TurnResponsiveness);
        Assert.Equal(reference.PitchAuthority, mapped.PitchAuthority);
        Assert.Equal(reference.YawAuthority, mapped.YawAuthority);
        Assert.Equal(reference.RollAuthority, mapped.RollAuthority);
        Assert.Equal(reference.LateralThrustFactor, mapped.LateralThrustFactor);
        Assert.Equal(reference.ReverseThrustFactor, mapped.ReverseThrustFactor);
        Assert.Equal(reference.DeltaVBudget, mapped.DeltaVBudget);
    }

    [Fact]
    public void CargoMass_UsesTsiolkovsky_AndClampsInvalidValues()
    {
        ShipDerivedStats stats = ShipyardSystem.ComputeStats(ShipyardSystem.CreateDefault());
        const double cargo = 50.0;

        Assert.Equal(150.0, stats.MassWithCargo(cargo));
        Assert.Equal(100.0, stats.MassWithCargo(0.0));
        Assert.Equal(100.0, stats.MassWithCargo(-25.0));
        Assert.Equal(100.0, stats.MassWithCargo(double.NaN));
        Assert.Equal(100.0, stats.MassWithCargo(double.PositiveInfinity));

        double expected = 0.54 * Math.Log(150.0 / 100.0);
        Assert.Equal(expected, stats.DeltaVWithCargo(cargo), 12);
        Assert.Equal(Astro.RocketDeltaV(0.54, 150.0, 100.0), stats.DeltaVWithCargo(cargo));
        Assert.True(stats.DeltaVWithCargo(cargo) < stats.DeltaV);
        Assert.Equal(stats.DeltaV, stats.DeltaVWithCargo(0.0));
        Assert.Equal(0.45 / 150.0, stats.InitialAccelerationWithCargo(cargo), 12);
        Assert.Equal(stats.InitialAcceleration, stats.InitialAccelerationWithCargo(-1.0));
    }

    [Fact]
    public void CargoAndFuelUtilities_ChangeCargoFuelAndDeltaV()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        Assert.True(ShipyardSystem.InstallUtility(build, ShipyardCatalog.CargoPodId).Accepted);
        Assert.True(ShipyardSystem.InstallUtility(build, ShipyardCatalog.FuelTankId).Accepted);

        ShipDerivedStats stats = ShipyardSystem.ComputeStats(build);
        Assert.Equal(65, stats.CargoCapacity);
        Assert.Equal(57.0, stats.DryMass);
        Assert.Equal(70.0, stats.FuelMass);
        Assert.Equal(127.0, stats.LoadedMass);
        Assert.Equal(10100.0, stats.TotalCost);
        Assert.Equal(0.45, stats.Thrust);
        Assert.Equal(0.54, stats.ExhaustVelocity);
        Assert.Equal(0.45 / 0.54, stats.MassFlowRate, 12);
        Assert.True(stats.DeltaV > ShipyardSystem.ComputeStats(ShipyardSystem.CreateDefault()).DeltaV);
        Assert.Equal(0.54 * Math.Log(127.0 / 57.0), stats.DeltaV, 12);
        Assert.Equal(0.45 / 127.0, stats.InitialAcceleration, 12);
        Assert.Equal(2, stats.UsedUtilitySlots);
        Assert.Equal(4, stats.UtilitySlots);
        Assert.False(stats.HasTug);
        Assert.False(stats.HasDrill);
    }

    [Fact]
    public void WingsAndHull_ScaleManeuverSpeedAndStability()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        Assert.True(ShipyardSystem.SetWings(build, ShipyardCatalog.SweptWingsId).Accepted);
        ShipDerivedStats stats = ShipyardSystem.ComputeStats(build);

        double massFactor = Math.Sqrt(50.0 / 53.0);
        Assert.Equal(53.0, stats.DryMass);
        Assert.Equal(9700.0, stats.TotalCost);
        Assert.Equal(0.02 * 1.05, stats.MaxSpeed, 12);
        Assert.Equal(1.8 * 1.15 * massFactor, stats.MaxAngularRate, 12);
        Assert.Equal(5.0 * 1.15 * massFactor, stats.AngularAcceleration, 12);
        Assert.Equal(3.0 * 0.90, stats.AngularDamping, 12);
        Assert.Equal(14.0 * 1.15 * massFactor, stats.TurnResponsiveness, 12);

        ShipDerivedStats cruiser = ShipyardSystem.ComputeStats(ShipyardSystem.CreatePreset(ShipyardPresets.CruiserId));
        ShipDerivedStats reference = ShipyardSystem.ComputeStats(ShipyardSystem.CreateDefault());
        Assert.True(cruiser.MaxAngularRate < reference.MaxAngularRate);
        Assert.True(cruiser.DryMass > reference.DryMass);
        Assert.True(cruiser.AngularDamping > reference.AngularDamping);
        Assert.Equal(117.0, cruiser.DryMass);
        Assert.Equal(197.0, cruiser.LoadedMass);
        Assert.Equal(80.0, cruiser.FuelMass);
        Assert.Equal(30, cruiser.CargoCapacity);
        Assert.Equal(30400.0, cruiser.TotalCost);
        Assert.Equal(0.95, cruiser.Thrust);
        Assert.Equal(0.50, cruiser.ExhaustVelocity);
        Assert.Equal(0.018 * 0.82 * 0.95, cruiser.MaxSpeed, 12);
        Assert.Equal(5, cruiser.UtilitySlots);
        Assert.Equal(5, cruiser.UsedUtilitySlots);
        Assert.True(cruiser.HasTug);
        Assert.False(cruiser.HasDrill);
        Assert.Equal(1, cruiser.LayoutBalance);
    }

    [Fact]
    public void CombatStats_AreCompatibleWithCombatCatalogProfiles()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        ShipDerivedStats stats = ShipyardSystem.ComputeStats(build);
        ShipCombatProfile template = ShipCombatCatalog.Get(ShipCombatCatalog.SyndicateQuietId);

        Assert.Equal(template.MaxHull, stats.MaxHull);
        Assert.Equal(template.ArmorMitigation, stats.ArmorMitigation);
        Assert.Equal(template.ShieldArcCount, stats.ShieldArcCount);
        Assert.Equal(template.ShieldCapacityPerArc, stats.ShieldCapacityPerArc);
        Assert.Equal(template.ShieldRegenPerSecond, stats.ShieldRegenPerSecond);
        Assert.Equal(template.WepCapacity, stats.WepCapacity);
        Assert.Equal(template.WepRechargePerSecond, stats.WepRechargePerSecond);
        Assert.Equal(template.SysCapacity, stats.SysCapacity);
        Assert.Equal(template.SysRechargePerSecond, stats.SysRechargePerSecond);
        Assert.Equal(template.EngCapacity, stats.EngCapacity);
        Assert.Equal(template.EngRechargePerSecond, stats.EngRechargePerSecond);
        Assert.Equal(template.MaxHeat, stats.MaxHeat);
        Assert.Equal(template.OverheatThreshold, stats.OverheatThreshold);
        Assert.Equal(template.CoolingPerSecond, stats.CoolingPerSecond);
        Assert.Equal(template.EngineHeatPerSecond, stats.EngineHeatPerSecond);
        Assert.Equal(template.EngineDrainPerSecond, stats.EngineDrainPerSecond);
        Assert.Equal(template.BaseEvasion, stats.BaseEvasion);
        Assert.Equal(template.LockRatePerSecond, stats.LockRatePerSecond);
        Assert.Equal(template.LockMaxRange, stats.LockMaxRange);
        Assert.Equal(template.EcmChargesMax, stats.EcmChargesMax);

        ShipCombatProfile profile = ShipyardSystem.ToCombatProfile(build);
        profile.Validate();
        Assert.Equal(ShipyardCatalog.DefaultHullId, profile.Id);
        Assert.Equal(build.Name, profile.Name);
        Assert.Equal(ShipType.Trader, profile.ShipClass);
        Assert.Equal(CombatFaction.VoidSyndicate, profile.Faction);
        Assert.Equal(template.Weapons.Count, profile.Weapons.Count);

        ShipBuild frigate = ShipyardSystem.CreatePreset(ShipyardPresets.FrigateId);
        ShipDerivedStats frigateStats = ShipyardSystem.ComputeStats(frigate);
        Assert.Equal(270.0, frigateStats.MaxHull);
        Assert.Equal(0.28, frigateStats.ArmorMitigation, 12);
        Assert.Equal(115.0, frigateStats.ShieldCapacityPerArc, 12);
        Assert.Equal(6.5, frigateStats.ShieldRegenPerSecond, 12);
        Assert.True(ShipyardSystem.InstallUtility(frigate, ShipyardCatalog.ScannerId).Accepted);
        ShipDerivedStats scanned = ShipyardSystem.ComputeStats(frigate);
        Assert.Equal(1900.0, scanned.LockMaxRange, 12);
        Assert.Equal(0.85, scanned.LockRatePerSecond, 12);

        ShipCombatProfile custom = ShipyardSystem.ToCombatProfile(
            frigate,
            "custom-frigate",
            "Канонир-2",
            CombatFaction.FreeClans,
            "Тестовый профиль");
        custom.Validate();
        Assert.Equal("custom-frigate", custom.Id);
        Assert.Equal("Канонир-2", custom.Name);
        Assert.Equal(CombatFaction.FreeClans, custom.Faction);
        Assert.Equal(ShipType.Frigate, custom.ShipClass);
        Assert.Equal(4, custom.Weapons.Count);
        Assert.Equal("util-pulse-laser-1", custom.Weapons[3].Id);
        Assert.Equal(WeaponKind.PulseLaser, custom.Weapons[3].Kind);

        ShipBuild invalid = ShipyardSystem.CreateDefault();
        invalid.HullId = "ghost";
        Assert.Throws<InvalidOperationException>(() => ShipyardSystem.ToCombatProfile(invalid));
    }

    [Fact]
    public void Presets_KeepExpectedRoles()
    {
        ShipDerivedStats reference = ShipyardSystem.ComputeStats(ShipyardSystem.CreateDefault());
        ShipDerivedStats courier = ShipyardSystem.ComputeStats(ShipyardSystem.CreatePreset(ShipyardPresets.CourierId));
        ShipDerivedStats miner = ShipyardSystem.ComputeStats(ShipyardSystem.CreatePreset(ShipyardPresets.MinerId));
        ShipDerivedStats frigate = ShipyardSystem.ComputeStats(ShipyardSystem.CreatePreset(ShipyardPresets.FrigateId));
        ShipDerivedStats cruiser = ShipyardSystem.ComputeStats(ShipyardSystem.CreatePreset(ShipyardPresets.CruiserId));

        Assert.Equal(37.0, courier.DryMass);
        Assert.Equal(33, courier.CargoCapacity);
        Assert.Equal(30.0, courier.FuelMass);
        Assert.True(courier.MaxSpeed > reference.MaxSpeed);
        Assert.True(courier.UsedUtilitySlots <= courier.UtilitySlots);

        Assert.Equal(69.0, miner.DryMass);
        Assert.Equal(65, miner.CargoCapacity);
        Assert.True(miner.HasDrill);
        Assert.False(miner.HasTug);

        Assert.Equal(25, frigate.CargoCapacity);
        Assert.Equal(60.0, frigate.FuelMass);
        Assert.Equal(2, frigate.UsedUtilitySlots);

        Assert.Equal(5, cruiser.UsedUtilitySlots);
        Assert.True(cruiser.HasTug);
        Assert.Equal(30, cruiser.CargoCapacity);
    }

    [Fact]
    public void Warnings_CoverOverweight_ThrustDeficit_ManeuverDeficit_Imbalance()
    {
        ShipBuild overweight = ShipyardSystem.CreateDefault();
        Assert.True(ShipyardSystem.SetCabin(overweight, ShipyardCatalog.ArmoredCabinId).Accepted);
        Assert.True(ShipyardSystem.SetWings(overweight, ShipyardCatalog.BracedWingsId).Accepted);
        ShipyardValidationResult overweightResult = ShipyardSystem.Validate(overweight);
        Assert.True(overweightResult.IsValid);
        ShipyardValidationIssue overweightIssue = Assert.Single(overweightResult.Warnings);
        Assert.Equal(ShipyardIssueCode.Overweight, overweightIssue.Code);
        Assert.Contains("Перевес", overweightIssue.Message);

        ShipBuild weak = ShipyardSystem.CreateDefault();
        Assert.True(ShipyardSystem.SetCabin(weak, ShipyardCatalog.ArmoredCabinId).Accepted);
        Assert.True(ShipyardSystem.SetEngine(weak, ShipyardCatalog.LightEngineId).Accepted);
        Assert.True(ShipyardSystem.SetWings(weak, ShipyardCatalog.BracedWingsId).Accepted);
        ShipyardValidationResult weakResult = ShipyardSystem.Validate(weak);
        Assert.True(weakResult.IsValid);
        ShipyardValidationIssue thrustIssue = Assert.Single(weakResult.Warnings);
        Assert.Equal(ShipyardIssueCode.ThrustDeficit, thrustIssue.Code);
        Assert.Contains("Недостаток тяги", thrustIssue.Message);

        ShipBuild frigate = ShipyardSystem.CreatePreset(ShipyardPresets.FrigateId);
        ShipyardValidationResult frigateResult = ShipyardSystem.Validate(frigate);
        Assert.True(frigateResult.IsValid);
        ShipyardValidationIssue maneuverIssue = Assert.Single(frigateResult.Warnings);
        Assert.Equal(ShipyardIssueCode.ManeuverDeficit, maneuverIssue.Code);
        Assert.Contains("Дисбаланс манёвренности", maneuverIssue.Message);

        ShipBuild cruiser = ShipyardSystem.CreatePreset(ShipyardPresets.CruiserId);
        while (cruiser.UtilityCount > 0)
        {
            Assert.True(ShipyardSystem.RemoveUtility(cruiser, 0).Accepted);
        }

        Assert.True(ShipyardSystem.InstallUtility(cruiser, ShipyardCatalog.CargoPodId).Accepted);
        Assert.True(ShipyardSystem.InstallUtility(cruiser, ShipyardCatalog.DrillRigId).Accepted);
        Assert.True(ShipyardSystem.InstallUtility(cruiser, ShipyardCatalog.TugClampId).Accepted);
        ShipyardValidationResult cruiserResult = ShipyardSystem.Validate(cruiser);
        Assert.True(cruiserResult.IsValid);
        Assert.Contains(cruiserResult.Warnings, w => w.Code == ShipyardIssueCode.LayoutImbalance
            && w.Message.Contains("компоновки")
            && w.Message.Contains("кормы"));
        Assert.Equal(-3, ShipyardSystem.ComputeStats(cruiser).LayoutBalance);
    }
}
