using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkSpace.Core.Combat;
using DarkSpace.Core.Data;
using Xunit;

namespace DarkSpace.Tests.Unit;

internal static class CombatTestKit
{
    public const ulong Seed = 0xC0BA7UL;
    public static readonly Vector3D Forward = new(0.0, 0.0, 1.0);
    public static readonly Vector3D Back = new(0.0, 0.0, -1.0);

    public static CombatGeometry Geo(Vector3D position, Vector3D forward, Vector3D? up = null)
        => new(position, forward, up ?? new Vector3D(0.0, 1.0, 0.0));

    public static CombatContext Duel(
        Vector3D? attackerPos = null,
        Vector3D? attackerForward = null,
        Vector3D? targetPos = null,
        Vector3D? targetForward = null,
        double targetEvasion = 0.0,
        bool targetEcm = false,
        double engineLoad = 0.0,
        double ambient = 1.0,
        ulong seed = Seed,
        Vector3D? targetUp = null)
    {
        Vector3D aPos = attackerPos ?? new Vector3D(0.0, 0.0, 0.0);
        Vector3D aFwd = attackerForward ?? Forward;
        Vector3D tPos = targetPos ?? new Vector3D(0.0, 0.0, 300.0);
        Vector3D tFwd = targetForward ?? Back;
        return new CombatContext(
            Geo(aPos, aFwd),
            Geo(tPos, tFwd, targetUp),
            ambient,
            engineLoad,
            targetEvasion,
            targetEcm,
            seed);
    }

    public static CombatState Spawn(string profileId, string shipId = "ship")
        => CombatSystem.CreateState(profileId, shipId);

    public static CombatStepResult Aim(CombatState state, CombatContext context, int targetId = 1)
        => CombatSystem.Step(state, CombatCommand.Aim(targetId), 0.0, context);

    public static CombatState WithSave(CombatState state, Action<CombatSaveState> mutate)
    {
        CombatSaveState save = CombatSystem.CaptureSave(state);
        mutate(save);
        return CombatSystem.FromSave(save);
    }

    public static (CombatStepResult Result, CombatContext Context) FirePulseWithOutcome(
        string profileId,
        int weaponIndex,
        bool wantHit,
        Vector3D? targetPos = null,
        Vector3D? targetForward = null,
        double targetEvasion = 0.0,
        bool targetEcm = false,
        ulong seedStart = 0,
        ulong seedCount = 500)
    {
        for (ulong s = seedStart; s < seedStart + seedCount; s++)
        {
            CombatContext context = Duel(
                targetPos: targetPos,
                targetForward: targetForward,
                targetEvasion: targetEvasion,
                targetEcm: targetEcm,
                seed: s);
            CombatState state = Spawn(profileId);
            Aim(state, context);
            CombatStepResult result = CombatSystem.Step(state, CombatCommand.FireWeapon(weaponIndex), 0.05, context);
            bool hit = result.DamagePackets.Count > 0;
            if (hit == wantHit)
            {
                return (result, context);
            }
        }

        throw new InvalidOperationException($"Не найден сид с исходом hit={wantHit} для {profileId}.");
    }

    public static void AssertClose(double expected, double actual, double tolerance = 1e-6)
    {
        Assert.InRange(actual, expected - tolerance, expected + tolerance);
    }
}

/// <summary>Unit-тесты ядра боевых подсистем Phase 0: каталог, детерминизм, энергия, тепло, щиты, инварианты.</summary>
public sealed class CombatCoreTests
{
    [Fact]
    public void Catalog_Profiles_Validate_And_CoverLoreFactions()
    {
        Assert.True(ShipCombatCatalog.All.Count >= 4);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var factions = new HashSet<CombatFaction>();
        bool hasThreeArc = false;
        bool hasFourArc = false;
        foreach (ShipCombatProfile profile in ShipCombatCatalog.All)
        {
            profile.Validate();
            Assert.True(ids.Add(profile.Id));
            Assert.False(string.IsNullOrWhiteSpace(profile.Name));
            Assert.True(profile.IsValidDistribution(profile.DefaultEngPips, profile.DefaultSysPips, profile.DefaultWepPips));
            Assert.NotEmpty(profile.Weapons);
            Assert.Contains(profile.Weapons, w => w.Kind == WeaponKind.MissileLauncher);
            Assert.Contains(profile.Weapons, w => w.Kind is WeaponKind.PulseLaser or WeaponKind.BeamLaser);
            factions.Add(profile.Faction);
            hasThreeArc |= profile.ShieldArcCount == 3;
            hasFourArc |= profile.ShieldArcCount == 4;
        }

        Assert.True(hasThreeArc);
        Assert.True(hasFourArc);
        Assert.Contains(CombatFaction.OrderOfKeepers, factions);
        Assert.Contains(CombatFaction.VoidSyndicate, factions);
        Assert.Contains(CombatFaction.FreeClans, factions);
        Assert.Contains(CombatFaction.Architect, factions);
        Assert.Contains("Орден", ShipCombatCatalog.Get(ShipCombatCatalog.OrderCenserId).Name);
        Assert.Contains("Архитектор", ShipCombatCatalog.Get(ShipCombatCatalog.ArchitectInquisitionId).Name);
        Assert.Null(ShipCombatCatalog.Find("no-such-profile"));
        Assert.Throws<ArgumentException>(() => ShipCombatCatalog.Get("no-such-profile"));
    }

    [Fact]
    public void Catalog_Balance_ThreatAndRolesAreOrdered()
    {
        ShipCombatProfile pirate = ShipCombatCatalog.Get(ShipCombatCatalog.FreeClanRustClawId);
        ShipCombatProfile syndicate = ShipCombatCatalog.Get(ShipCombatCatalog.SyndicateQuietId);
        ShipCombatProfile order = ShipCombatCatalog.Get(ShipCombatCatalog.OrderCenserId);
        ShipCombatProfile architect = ShipCombatCatalog.Get(ShipCombatCatalog.ArchitectInquisitionId);

        Assert.True(pirate.ThreatRating < syndicate.ThreatRating);
        Assert.True(syndicate.ThreatRating < order.ThreatRating);
        Assert.True(order.ThreatRating < architect.ThreatRating);
        Assert.Equal(ShipType.Scout, pirate.ShipClass);
        Assert.Equal(ShipType.Trader, syndicate.ShipClass);
        Assert.Equal(ShipType.Frigate, order.ShipClass);
        Assert.Equal(ShipType.Cruiser, architect.ShipClass);
        Assert.True(architect.MaxHull > order.MaxHull);
        Assert.True(order.MaxHull > syndicate.MaxHull);
        Assert.True(syndicate.MaxHull > pirate.MaxHull);
        Assert.True(pirate.BaseEvasion > architect.BaseEvasion);
        Assert.True(syndicate.EcmChargesMax > pirate.EcmChargesMax);
        Assert.True(architect.LockMaxRange > pirate.LockMaxRange);
        foreach (ShipCombatProfile profile in ShipCombatCatalog.All)
        {
            Assert.True(profile.ShieldCapacityPerArc > 0.0);
            Assert.True(profile.CoolingPerSecond > 0.0);
            Assert.True(profile.PowerPips == 4);
            foreach (WeaponBlueprint weapon in profile.Weapons)
            {
                Assert.True(weapon.MaxRange > 0.0);
                Assert.True(weapon.BaseAccuracy > 0.0 && weapon.BaseAccuracy <= 1.0);
            }
        }
    }

    [Fact]
    public void CreateState_InitializesFromProfile()
    {
        ShipCombatProfile profile = ShipCombatCatalog.Get(ShipCombatCatalog.OrderCenserId);
        CombatState state = CombatTestKit.Spawn(profile.Id, "order-1");

        Assert.Equal("order-1", state.ShipId);
        Assert.Equal(profile.Id, state.ProfileId);
        Assert.Equal(profile.MaxHull, state.HullHp);
        Assert.False(state.Destroyed);
        Assert.Equal(0L, state.Tick);
        Assert.Equal(0.0, state.Heat);
        Assert.False(state.Overheated);
        Assert.Equal(profile.DefaultEngPips, state.PowerEngPips);
        Assert.Equal(profile.DefaultSysPips, state.PowerSysPips);
        Assert.Equal(profile.DefaultWepPips, state.PowerWepPips);
        Assert.Equal(profile.WepCapacity, state.WepCharge);
        Assert.Equal(profile.SysCapacity, state.SysCharge);
        Assert.Equal(profile.EngCapacity, state.EngCharge);
        Assert.Equal(profile.ShieldCapacityPerArc, state.ShieldArcs[0]);
        Assert.Equal(profile.ShieldCapacityPerArc, state.ShieldArcs[1]);
        Assert.Equal(profile.ShieldCapacityPerArc, state.ShieldArcs[2]);
        Assert.Equal(0.0, state.ShieldArcs[3]);
        Assert.Equal(profile.EcmChargesMax, state.EcmChargesRemaining);
        Assert.Equal(0, state.TargetId);
        Assert.False(state.Locked);
        Assert.Empty(state.ActiveMissiles);
        Assert.Equal(profile.Weapons.Count, state.Weapons.Count);
        for (int i = 0; i < profile.Weapons.Count; i++)
        {
            Assert.Equal(i, state.Weapons[i].Index);
            Assert.Equal(profile.Weapons[i].Id, state.Weapons[i].WeaponId);
            Assert.Equal(profile.Weapons[i].AmmoMax, state.Weapons[i].AmmoRemaining);
            Assert.Equal(0.0, state.Weapons[i].CooldownRemaining);
            Assert.False(state.Weapons[i].BeamActive);
        }

        CombatState fourArc = CombatTestKit.Spawn(ShipCombatCatalog.SyndicateQuietId);
        for (int i = 0; i < 4; i++)
        {
            Assert.Equal(fourArc.Profile.ShieldCapacityPerArc, fourArc.ShieldArcs[i]);
        }

        Assert.Throws<ArgumentException>(() => CombatSystem.CreateState("missing-profile"));
        Assert.Throws<ArgumentNullException>(() => CombatSystem.CreateState((ShipCombatProfile)null!));
    }

    [Fact]
    public void Determinism_TwoIdenticalRuns_ProduceSameStateEventsAndJson()
    {
        (string stateJsonA, string logA, string damageA) = RunDeterministicScript();
        (string stateJsonB, string logB, string damageB) = RunDeterministicScript();

        Assert.Equal(stateJsonA, stateJsonB);
        Assert.Equal(logA, logB);
        Assert.Equal(damageA, damageB);
        Assert.False(string.IsNullOrWhiteSpace(logA));
    }

    [Fact]
    public void Determinism_DifferentRngSeed_ChangesOutcomeSequence()
    {
        var signatures = new HashSet<string>(StringComparer.Ordinal);
        for (ulong seed = 0; seed < 8; seed++)
        {
            signatures.Add(ShotSignature(seed));
        }

        Assert.True(signatures.Count > 1);
    }

    [Fact]
    public void PowerDistribution_Validated_And_Applied()
    {
        CombatState state = CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId);
        CombatContext context = CombatTestKit.Duel();

        CombatStepResult ok = CombatSystem.Step(state, CombatCommand.SetPowerDistribution(0, 0, 4), 0.0, context);
        Assert.True(ok.CommandResult!.Value.Accepted);
        Assert.Equal(0, state.PowerEngPips);
        Assert.Equal(0, state.PowerSysPips);
        Assert.Equal(4, state.PowerWepPips);
        Assert.Contains(ok.Events, e => e.Type == CombatEventType.PowerDistributionChanged);

        CombatStepResult badSum = CombatSystem.Step(state, CombatCommand.SetPowerDistribution(2, 2, 2), 0.0, context);
        Assert.False(badSum.CommandResult!.Value.Accepted);
        Assert.Equal(CombatRejectReason.InvalidPowerDistribution, badSum.CommandResult.Value.Reason);
        Assert.Equal(4, state.PowerWepPips);

        CombatStepResult negative = CombatSystem.Step(state, CombatCommand.SetPowerDistribution(-1, 2, 3), 0.0, context);
        Assert.False(negative.CommandResult!.Value.Accepted);
        Assert.Equal(CombatRejectReason.InvalidPowerDistribution, negative.CommandResult.Value.Reason);

        CombatStepResult tooMany = CombatSystem.Step(state, CombatCommand.SetPowerDistribution(5, 0, -1), 0.0, context);
        Assert.False(tooMany.CommandResult!.Value.Accepted);
        Assert.Equal(CombatRejectReason.InvalidPowerDistribution, tooMany.CommandResult.Value.Reason);
        Assert.Equal(0, state.PowerEngPips);
        Assert.Equal(4, state.PowerWepPips);
    }

    [Fact]
    public void Energy_RegenScalesWithPips_AndClampsToCapacity()
    {
        CombatContext context = CombatTestKit.Duel();
        CombatState zeroWep = CombatTestKit.WithSave(
            CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId),
            s =>
            {
                s.WepCharge = 0.0;
                s.SysCharge = 0.0;
                s.EngCharge = 0.0;
                s.PowerEngPips = 0;
                s.PowerSysPips = 4;
                s.PowerWepPips = 0;
            });
        CombatStepResult stepA = CombatSystem.Step(zeroWep, null, 1.0, context);
        Assert.True(stepA.CommandResult is null);
        ShipCombatProfile profile = zeroWep.Profile;
        CombatTestKit.AssertClose(profile.WepRechargePerSecond * 0.5, zeroWep.WepCharge);
        CombatTestKit.AssertClose(profile.SysRechargePerSecond * 2.5, zeroWep.SysCharge);
        CombatTestKit.AssertClose(profile.EngRechargePerSecond * 0.5, zeroWep.EngCharge);

        CombatState fourWep = CombatTestKit.WithSave(
            CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId),
            s =>
            {
                s.WepCharge = 0.0;
                s.EngCharge = 0.0;
                s.PowerEngPips = 4;
                s.PowerSysPips = 0;
                s.PowerWepPips = 0;
            });
        CombatSystem.Step(fourWep, null, 1.0, context);
        CombatTestKit.AssertClose(profile.WepRechargePerSecond * 0.5, fourWep.WepCharge);
        CombatTestKit.AssertClose(profile.EngRechargePerSecond * 2.5, fourWep.EngCharge);

        CombatState nearFull = CombatTestKit.WithSave(
            CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId),
            s =>
            {
                s.WepCharge = s.WepCharge;
                s.PowerEngPips = 0;
                s.PowerSysPips = 0;
                s.PowerWepPips = 4;
            });
        nearFull = CombatTestKit.WithSave(nearFull, s => s.WepCharge = profile.WepCapacity - 1.0);
        CombatSystem.Step(nearFull, null, 1.0, context);
        Assert.Equal(profile.WepCapacity, nearFull.WepCharge);
    }

    [Fact]
    public void Energy_WeaponFireConsumesWep_AndRejectsWhenEmpty()
    {
        CombatState state = CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId);
        CombatContext context = CombatTestKit.Duel();
        CombatTestKit.Aim(state, context);
        ShipCombatProfile profile = state.Profile;

        CombatStepResult shot = CombatSystem.Step(state, CombatCommand.FireWeapon(0), 0.0, context);
        Assert.True(shot.CommandResult!.Value.Accepted);
        CombatTestKit.AssertClose(profile.WepCapacity - profile.Weapons[0].EnergyCost, state.WepCharge);
        CombatTestKit.AssertClose(profile.Weapons[0].HeatPerUse, state.Heat);
        CombatTestKit.AssertClose(profile.Weapons[0].CooldownSeconds, state.Weapons[0].CooldownRemaining);

        CombatState dry = CombatTestKit.WithSave(
            state,
            s =>
            {
                s.WepCharge = 1.0;
                s.Heat = 0.0;
                s.Weapons![0].CooldownRemaining = 0.0;
            });
        double heatBefore = dry.Heat;
        CombatStepResult rejected = CombatSystem.Step(dry, CombatCommand.FireWeapon(0), 0.0, context);
        Assert.False(rejected.CommandResult!.Value.Accepted);
        Assert.Equal(CombatRejectReason.NoEnergy, rejected.CommandResult.Value.Reason);
        CombatTestKit.AssertClose(1.0, dry.WepCharge);
        CombatTestKit.AssertClose(heatBefore, dry.Heat);
        Assert.Empty(rejected.DamagePackets);
        Assert.Equal(0.0, dry.Weapons[0].CooldownRemaining);
    }

    [Fact]
    public void Heat_PulseHeats_Cools_And_AmbientMatters()
    {
        CombatContext context = CombatTestKit.Duel();
        CombatState state = CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId);
        ShipCombatProfile profile = state.Profile;
        CombatTestKit.Aim(state, context);

        CombatStepResult shot = CombatSystem.Step(state, CombatCommand.FireWeapon(0), 0.0, context);
        Assert.True(shot.CommandResult!.Value.Accepted);
        CombatTestKit.AssertClose(profile.Weapons[0].HeatPerUse, state.Heat);
        Assert.False(state.Overheated);

        CombatContext noCooling = CombatTestKit.Duel(ambient: 0.0);
        CombatSystem.Step(state, null, 1.0, noCooling);
        CombatTestKit.AssertClose(profile.Weapons[0].HeatPerUse + profile.EngineHeatPerSecond * 0.5, state.Heat);

        CombatContext normal = CombatTestKit.Duel(ambient: 1.0);
        CombatSystem.Step(state, null, 1.0, normal);
        CombatTestKit.AssertClose(0.0, state.Heat);
        CombatSystem.Step(state, null, 1.0, normal);
        Assert.Equal(0.0, state.Heat);
        CombatTestKit.AssertClose(0.0, state.Heat);
    }

    [Fact]
    public void Heat_EngineLoad_DrainsEngAndAddsHeat()
    {
        CombatContext idle = CombatTestKit.Duel(engineLoad: 0.0, ambient: 0.0);
        CombatContext loaded = CombatTestKit.Duel(engineLoad: 1.0, ambient: 0.0);
        CombatState a = CombatTestKit.WithSave(
            CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId),
            s =>
            {
                s.EngCharge = 50.0;
                s.PowerEngPips = 0;
                s.PowerSysPips = 0;
                s.PowerWepPips = 4;
            });
        CombatState b = CombatTestKit.WithSave(
            CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId),
            s =>
            {
                s.EngCharge = 50.0;
                s.PowerEngPips = 0;
                s.PowerSysPips = 0;
                s.PowerWepPips = 4;
            });
        CombatSystem.Step(a, null, 1.0, idle);
        CombatSystem.Step(b, null, 1.0, loaded);
        Assert.True(b.Heat > a.Heat);
        Assert.True(b.EngCharge < a.EngCharge);
        CombatTestKit.AssertClose(50.0 - b.Profile.EngineDrainPerSecond + (b.Profile.EngRechargePerSecond * 0.5), b.EngCharge);
        CombatTestKit.AssertClose(50.0 + (a.Profile.EngRechargePerSecond * 0.5), a.EngCharge);
    }

    [Fact]
    public void Heat_Overheat_TriggersLockout_BlocksFire_AndRecovers()
    {
        CombatContext context = CombatTestKit.Duel();
        CombatState state = CombatTestKit.WithSave(
            CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId),
            s => s.Heat = 86.0);
        ShipCombatProfile profile = state.Profile;
        Assert.True(profile.OverheatThreshold <= 86.0 + profile.Weapons[0].HeatPerUse);
        CombatTestKit.Aim(state, context);

        CombatStepResult trigger = CombatSystem.Step(state, CombatCommand.FireWeapon(0), 0.0, context);
        Assert.True(trigger.CommandResult!.Value.Accepted);
        Assert.True(state.Overheated);
        CombatTestKit.AssertClose(profile.OverheatLockoutSeconds, state.OverheatLockoutRemaining);
        Assert.Contains(trigger.Events, e => e.Type == CombatEventType.Overheated);

        CombatStepResult blocked = CombatSystem.Step(state, CombatCommand.FireWeapon(0), 0.0, context);
        Assert.False(blocked.CommandResult!.Value.Accepted);
        Assert.Equal(CombatRejectReason.Overheated, blocked.CommandResult.Value.Reason);

        CombatSystem.Step(state, null, 2.0, context);
        Assert.True(state.Overheated);
        Assert.True(state.OverheatLockoutRemaining > 0.0);

        CombatStepResult? last = null;
        for (int i = 0; i < 10 && state.Overheated; i++)
        {
            last = CombatSystem.Step(state, null, 1.0, context);
        }

        Assert.False(state.Overheated);
        Assert.NotNull(last);
        Assert.Contains(last!.Events, e => e.Type == CombatEventType.OverheatEnded);
        Assert.True(state.Heat < profile.OverheatThreshold);

        CombatStepResult afterRecovery = CombatSystem.Step(state, CombatCommand.FireWeapon(0), 0.0, context);
        Assert.True(afterRecovery.CommandResult!.Value.Accepted);
    }

    [Fact]
    public void Heat_BeamOverheat_StopsBeamAndLocksWeapon()
    {
        CombatState state = CombatTestKit.WithSave(
            CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId),
            s => s.Heat = 87.9);
        CombatContext context = CombatTestKit.Duel();
        CombatTestKit.Aim(state, context);

        CombatStepResult on = CombatSystem.Step(state, CombatCommand.FireWeapon(1), 0.05, context);
        Assert.True(on.CommandResult!.Value.Accepted);
        Assert.True(state.Overheated);
        Assert.False(state.Weapons[1].BeamActive);
        Assert.Contains(on.Events, e => e.Type == CombatEventType.Overheated);
        Assert.Contains(on.Events, e => e.Type == CombatEventType.BeamStopped);
    }

    [Fact]
    public void Shields_ArcResolution_SupportsFourAndThreeSectors()
    {
        var defender = new CombatGeometry(new Vector3D(0.0, 0.0, 0.0), new Vector3D(0.0, 0.0, 1.0), new Vector3D(0.0, 1.0, 0.0));
        Assert.Equal(ShieldArc.Fore, ShieldGeometry.ResolveArc(defender, new Vector3D(0.0, 0.0, 10.0), 4));
        Assert.Equal(ShieldArc.Aft, ShieldGeometry.ResolveArc(defender, new Vector3D(0.0, 0.0, -10.0), 4));
        Assert.Equal(ShieldArc.Starboard, ShieldGeometry.ResolveArc(defender, new Vector3D(10.0, 0.0, 0.0), 4));
        Assert.Equal(ShieldArc.Port, ShieldGeometry.ResolveArc(defender, new Vector3D(-10.0, 0.0, 0.0), 4));
        Assert.Equal(ShieldArc.Fore, ShieldGeometry.ResolveArc(defender, new Vector3D(0.0, 0.0, 0.0), 4));

        Assert.Equal(ShieldArc.Port, ShieldGeometry.ResolveArc(defender, new Vector3D(10.0, 0.0, 0.0), 3));
        Assert.Equal(ShieldArc.Port, ShieldGeometry.ResolveArc(defender, new Vector3D(-10.0, 0.0, 0.0), 3));
        Assert.Equal(ShieldArc.Port, ShieldGeometry.NormalizeArc(ShieldArc.Starboard, 3));
        Assert.Equal(ShieldArc.Starboard, ShieldGeometry.NormalizeArc(ShieldArc.Starboard, 4));
        Assert.Equal(ShieldArc.Fore, ShieldGeometry.NormalizeArc(ShieldArc.Fore, 3));

        Assert.Throws<ArgumentOutOfRangeException>(() => ShieldGeometry.NormalizeArc(ShieldArc.Fore, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => ShieldGeometry.NormalizeArc((ShieldArc)99, 4));
    }

    [Fact]
    public void Shields_AbsorbDamage_ApplyDelay_ThenRegenerateFromSys()
    {
        CombatState state = CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId);
        ShipCombatProfile profile = state.Profile;
        double hullBefore = state.HullHp;

        DamageResult hit = CombatSystem.ApplyDamage(
            state,
            new DamagePacket(1, ShieldArc.Fore, 50.0, DamageKind.Thermal, 0.0, 0, "attacker"));
        Assert.Equal(ShieldArc.Fore, hit.Arc);
        CombatTestKit.AssertClose(50.0, hit.ShieldAbsorbed);
        Assert.Equal(0.0, hit.ShieldOverflow);
        Assert.Equal(0.0, hit.HullDamage);
        Assert.Equal(0.0, hit.ShieldBleedthrough);
        Assert.False(hit.Destroyed);
        CombatTestKit.AssertClose(profile.ShieldCapacityPerArc - 50.0, state.GetShield(ShieldArc.Fore));
        CombatTestKit.AssertClose(hullBefore, state.HullHp);
        Assert.Contains(hit.Events, e => e.Type == CombatEventType.ShieldHit);
        CombatTestKit.AssertClose(profile.ShieldRegenDelaySeconds, state.ShieldRegenDelayRemaining);

        CombatContext context = CombatTestKit.Duel();
        for (int i = 0; i < 5; i++)
        {
            CombatSystem.Step(state, null, 1.0, context);
            CombatTestKit.AssertClose(profile.ShieldCapacityPerArc - 50.0, state.GetShield(ShieldArc.Fore));
        }

        CombatTestKit.AssertClose(0.0, state.ShieldRegenDelayRemaining);
        double sysBefore = state.SysCharge;
        double expectedRegen = profile.ShieldRegenPerSecond * 0.5;
        CombatStepResult regen = CombatSystem.Step(state, null, 0.5, context);
        CombatTestKit.AssertClose(profile.ShieldCapacityPerArc - 50.0 + expectedRegen, state.GetShield(ShieldArc.Fore));
        CombatTestKit.AssertClose(sysBefore - (expectedRegen * profile.ShieldRegenEnergyPerPoint), state.SysCharge);
        Assert.DoesNotContain(regen.Events, e => e.Type == CombatEventType.ShieldRestored);

        bool restoredEvent = false;
        for (int i = 0; i < 20 && state.GetShield(ShieldArc.Fore) < profile.ShieldCapacityPerArc - 1e-9; i++)
        {
            CombatStepResult step = CombatSystem.Step(state, null, 1.0, context);
            restoredEvent |= ContainsEvent(step.Events, CombatEventType.ShieldRestored);
        }

        Assert.True(restoredEvent);
        CombatTestKit.AssertClose(profile.ShieldCapacityPerArc, state.GetShield(ShieldArc.Fore));
        Assert.True(state.Heat < profile.OverheatThreshold);
    }

    [Fact]
    public void Shields_Bleedthrough_Overflow_AndArmor_AreApplied()
    {
        CombatState order = CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId);
        ShipCombatProfile orderProfile = order.Profile;
        DamageResult small = CombatSystem.ApplyDamage(
            order,
            new DamagePacket(1, ShieldArc.Fore, 40.0, DamageKind.Explosive, 0.25, 0, "x"));
        CombatTestKit.AssertClose(10.0, small.ShieldBleedthrough);
        CombatTestKit.AssertClose(30.0, small.ShieldAbsorbed);
        Assert.Equal(0.0, small.ShieldOverflow);
        Assert.False(small.ShieldDepleted);
        double expectedHull = 10.0 * (1.0 - orderProfile.ArmorMitigation);
        CombatTestKit.AssertClose(expectedHull, small.HullDamage);
        CombatTestKit.AssertClose(orderProfile.MaxHull - expectedHull, order.HullHp);
        CombatTestKit.AssertClose(orderProfile.ShieldCapacityPerArc - 30.0, order.GetShield(ShieldArc.Fore));

        CombatState syndicate = CombatTestKit.Spawn(ShipCombatCatalog.SyndicateQuietId);
        ShipCombatProfile syndicateProfile = syndicate.Profile;
        DamageResult big = CombatSystem.ApplyDamage(
            syndicate,
            new DamagePacket(2, ShieldArc.Fore, 100.0, DamageKind.Explosive, 0.25, 0, "x"));
        CombatTestKit.AssertClose(25.0, big.ShieldBleedthrough);
        CombatTestKit.AssertClose(syndicateProfile.ShieldCapacityPerArc, big.ShieldAbsorbed);
        CombatTestKit.AssertClose(5.0, big.ShieldOverflow);
        Assert.True(big.ShieldDepleted);
        double expectedBigHull = (25.0 + 5.0) * (1.0 - syndicateProfile.ArmorMitigation);
        CombatTestKit.AssertClose(expectedBigHull, big.HullDamage);
        CombatTestKit.AssertClose(syndicateProfile.MaxHull - expectedBigHull, syndicate.HullHp);
        CombatTestKit.AssertClose(0.0, big.ShieldRemaining);
        Assert.Contains(big.Events, e => e.Type == CombatEventType.ShieldHit);
        Assert.Contains(big.Events, e => e.Type == CombatEventType.ShieldDepleted);
        Assert.Contains(big.Events, e => e.Type == CombatEventType.HullHit);
    }

    [Fact]
    public void Shields_ThreeArcShip_NormalizesStarboardToPort_AndExtraArcStaysZero()
    {
        CombatState order = CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId);
        Assert.Equal(3, order.Profile.ShieldArcCount);
        double portBefore = order.GetShield(ShieldArc.Port);

        DamageResult hit = CombatSystem.ApplyDamage(
            order,
            new DamagePacket(1, ShieldArc.Starboard, 30.0, DamageKind.Thermal, 0.0, 0, "x"));
        Assert.Equal(ShieldArc.Port, hit.Arc);
        CombatTestKit.AssertClose(portBefore - 30.0, order.GetShield(ShieldArc.Port));
        CombatTestKit.AssertClose(portBefore - 30.0, order.GetShield(ShieldArc.Starboard));
        Assert.Equal(0.0, order.ShieldArcs[3]);
        Assert.Equal(portBefore, order.GetShield(ShieldArc.Fore));
    }

    [Fact]
    public void Shields_RegenIsLimitedBySysEnergy()
    {
        CombatState state = CombatTestKit.WithSave(
            CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId),
            s =>
            {
                s.ShieldArcs![0] = 0.0;
                s.ShieldArcs[1] = s.ShieldArcs[1];
                s.ShieldRegenDelayRemaining = 0.0;
                s.SysCharge = 0.0;
                s.PowerEngPips = 4;
                s.PowerSysPips = 0;
                s.PowerWepPips = 0;
            });
        ShipCombatProfile profile = state.Profile;
        CombatContext context = CombatTestKit.Duel();
        CombatSystem.Step(state, null, 1.0, context);

        double sysRecharge = profile.SysRechargePerSecond * CombatRules.PipScale(0);
        double affordable = sysRecharge / profile.ShieldRegenEnergyPerPoint;
        Assert.True(affordable < profile.ShieldRegenPerSecond);
        CombatTestKit.AssertClose(affordable, state.GetShield(ShieldArc.Fore));
        CombatTestKit.AssertClose(0.0, state.SysCharge);
    }

    [Fact]
    public void Shields_RegenerationAddsHeat_AndAmbientAffectsCooling()
    {
        CombatState state = CombatTestKit.WithSave(
            CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId),
            s =>
            {
                s.ShieldArcs![0] = 0.0;
                s.ShieldRegenDelayRemaining = 0.0;
                s.Heat = 0.0;
            });
        ShipCombatProfile profile = state.Profile;
        CombatContext noCooling = CombatTestKit.Duel(ambient: 0.0);
        CombatSystem.Step(state, null, 0.5, noCooling);
        double addedShield = profile.ShieldRegenPerSecond * 0.5;
        double expectedHeat = (addedShield * profile.ShieldRegenHeatPerPoint)
            + (profile.EngineHeatPerSecond * 0.5 * 0.5);
        CombatTestKit.AssertClose(expectedHeat, state.Heat);
        CombatTestKit.AssertClose(addedShield, state.GetShield(ShieldArc.Fore));
    }

    [Fact]
    public void Hull_Destruction_ClearsSystems_AndRejectsCommands()
    {
        CombatState state = CombatTestKit.Spawn(ShipCombatCatalog.ArchitectInquisitionId, "architect");
        CombatContext context = CombatTestKit.Duel(targetPos: new Vector3D(0.0, 0.0, 400.0));
        CombatTestKit.Aim(state, context);
        CombatSystem.Step(state, CombatCommand.ToggleEcm(), 0.0, context);
        for (int i = 0; i < 60; i++)
        {
            CombatSystem.Step(state, null, 0.05, context);
        }

        Assert.True(state.Locked);
        Assert.True(state.EcmActive);

        DamageResult kill = CombatSystem.ApplyDamage(
            state,
            new DamagePacket(1, ShieldArc.Fore, 100000.0, DamageKind.Explosive, 0.2, 0, "x"));
        Assert.True(kill.Destroyed);
        Assert.True(state.Destroyed);
        Assert.Equal(0.0, state.HullHp);
        Assert.False(state.Locked);
        Assert.False(state.EcmActive);
        Assert.Equal(0, state.TargetId);
        Assert.Empty(state.ActiveMissiles);
        Assert.Contains(kill.Events, e => e.Type == CombatEventType.ShipDestroyed);
        Assert.Contains(kill.Events, e => e.Type == CombatEventType.HullHit);

        long tickBefore = state.Tick;
        CombatStepResult after = CombatSystem.Step(state, CombatCommand.FireWeapon(0), 0.05, context);
        Assert.False(after.CommandResult!.Value.Accepted);
        Assert.Equal(CombatRejectReason.ShipDestroyed, after.CommandResult.Value.Reason);
        Assert.Equal(tickBefore + 1, state.Tick);
        Assert.Equal(0.0, state.HullHp);

        DamageResult again = CombatSystem.ApplyDamage(
            state,
            new DamagePacket(1, ShieldArc.Fore, 50.0, DamageKind.Thermal, 0.0, 0, "x"));
        Assert.True(again.Destroyed);
        Assert.Equal(0.0, again.HullDamage);
        Assert.Empty(again.Events);
    }

    [Fact]
    public void Step_RejectsInvalidArguments()
    {
        CombatState state = CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId);
        CombatContext context = CombatTestKit.Duel();
        Assert.Throws<ArgumentNullException>(() => CombatSystem.Step(null!, null, 0.05, context));
        Assert.Throws<ArgumentOutOfRangeException>(() => CombatSystem.Step(state, null, -0.01, context));
        Assert.Throws<ArgumentOutOfRangeException>(() => CombatSystem.Step(state, null, double.NaN, context));
        Assert.Throws<ArgumentOutOfRangeException>(() => CombatSystem.Step(state, null, double.PositiveInfinity, context));
        Assert.Throws<ArgumentNullException>(() => CombatSystem.ApplyDamage(null!, new DamagePacket(1, ShieldArc.Fore, 1.0, DamageKind.Thermal, 0.0)));
        Assert.Throws<ArgumentNullException>(() => CombatSystem.ApplyDamage(state, null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => CombatSystem.ApplyDamage(
            state,
            new DamagePacket(1, ShieldArc.Fore, -1.0, DamageKind.Thermal, 0.0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => CombatSystem.ApplyDamage(
            state,
            new DamagePacket(1, ShieldArc.Fore, double.NaN, DamageKind.Thermal, 0.0)));
    }

    [Fact]
    public void Invariants_StateStaysFiniteAndBounded_DuringMixedScenario()
    {
        CombatState state = CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId);
        for (int i = 0; i < 400; i++)
        {
            double dt = (i % 5) switch { 0 => 0.05, 1 => 0.1, 2 => 0.016, 3 => 0.5, _ => 0.25 };
            bool targetFar = i % 37 == 0;
            bool targetBehind = i % 29 == 0;
            Vector3D targetPos = targetFar
                ? new Vector3D(0.0, 0.0, 5000.0)
                : targetBehind ? new Vector3D(0.0, 0.0, -200.0) : new Vector3D(40.0 * Math.Sin(i * 0.1), 0.0, 300.0);
            CombatContext context = CombatTestKit.Duel(
                targetPos: targetPos,
                targetEvasion: (i % 11) * 0.05,
                targetEcm: i % 13 == 0,
                engineLoad: (i % 7) * 0.15,
                ambient: 0.5 + (i % 3) * 0.5,
                seed: 4242);
            CombatCommand? command = (i % 17) switch
            {
                0 => CombatCommand.SetPowerDistribution(i % 2 == 0 ? 1 : 2, i % 3 == 0 ? 2 : 1, 1),
                1 => CombatCommand.Aim(i % 4 == 0 ? 0 : 1),
                3 => CombatCommand.FireWeapon(i % 3),
                5 => CombatCommand.FireWeapon(0),
                7 => CombatCommand.LaunchMissile(),
                9 => CombatCommand.ToggleEcm(),
                11 => CombatCommand.FireWeapon(1),
                13 => CombatCommand.LaunchMissile(0),
                _ => null,
            };
            if (command is { Kind: CombatCommandKind.SetPowerDistribution } candidate
                && !state.Profile.IsValidDistribution(candidate.EngPips, candidate.SysPips, candidate.WepPips))
            {
                command = CombatCommand.SetPowerDistribution(1, 1, 2);
            }

            CombatStepResult result = CombatSystem.Step(state, command, dt, context);
            Assert.Equal(i, result.Tick);
            foreach (DamagePacket packet in result.DamagePackets)
            {
                Assert.True(double.IsFinite(packet.Amount));
                Assert.True(packet.Amount >= 0.0);
            }

            if (i % 10 == 0 && !state.Destroyed)
            {
                CombatSystem.ApplyDamage(
                    state,
                    new DamagePacket(9, (ShieldArc)(i % 4), 35.0, DamageKind.Thermal, 0.05, 0, "test"));
            }

            AssertInvariants(state);
        }
    }

    private static void AssertInvariants(CombatState state)
    {
        ShipCombatProfile profile = state.Profile;
        Assert.True(double.IsFinite(state.HullHp));
        Assert.InRange(state.HullHp, 0.0, profile.MaxHull);
        Assert.True(double.IsFinite(state.Heat));
        Assert.InRange(state.Heat, 0.0, profile.MaxHeat);
        Assert.True(double.IsFinite(state.OverheatLockoutRemaining));
        Assert.True(state.OverheatLockoutRemaining >= 0.0);
        Assert.True(double.IsFinite(state.WepCharge));
        Assert.InRange(state.WepCharge, 0.0, profile.WepCapacity);
        Assert.True(double.IsFinite(state.SysCharge));
        Assert.InRange(state.SysCharge, 0.0, profile.SysCapacity);
        Assert.True(double.IsFinite(state.EngCharge));
        Assert.InRange(state.EngCharge, 0.0, profile.EngCapacity);
        Assert.True(profile.IsValidDistribution(state.PowerEngPips, state.PowerSysPips, state.PowerWepPips));
        Assert.Equal(4, state.ShieldArcs.Count);
        for (int i = 0; i < 4; i++)
        {
            double shield = state.ShieldArcs[i];
            Assert.True(double.IsFinite(shield));
            if (i < profile.ShieldArcCount)
            {
                Assert.InRange(shield, 0.0, profile.ShieldCapacityPerArc);
            }
            else
            {
                Assert.Equal(0.0, shield);
            }
        }

        Assert.True(double.IsFinite(state.ShieldRegenDelayRemaining));
        Assert.True(state.ShieldRegenDelayRemaining >= 0.0);
        Assert.True(double.IsFinite(state.LockProgress));
        Assert.InRange(state.LockProgress, 0.0, 1.0);
        Assert.True(state.LockTargetId >= 0);
        Assert.True(state.TargetId >= 0);
        Assert.True(double.IsFinite(state.EcmActiveRemaining));
        Assert.True(double.IsFinite(state.EcmCooldownRemaining));
        Assert.True(state.EcmActiveRemaining >= 0.0);
        Assert.True(state.EcmCooldownRemaining >= 0.0);
        Assert.InRange(state.EcmChargesRemaining, 0, profile.EcmChargesMax);
        Assert.Equal(profile.Weapons.Count, state.Weapons.Count);
        for (int i = 0; i < state.Weapons.Count; i++)
        {
            WeaponSlotState slot = state.Weapons[i];
            WeaponBlueprint blueprint = profile.Weapons[i];
            Assert.True(double.IsFinite(slot.CooldownRemaining));
            Assert.InRange(slot.CooldownRemaining, 0.0, blueprint.CooldownSeconds);
            if (blueprint.AmmoMax < 0)
            {
                Assert.Equal(-1, slot.AmmoRemaining);
            }
            else
            {
                Assert.InRange(slot.AmmoRemaining, 0, blueprint.AmmoMax);
            }

            if (slot.BeamActive)
            {
                Assert.Equal(WeaponKind.BeamLaser, blueprint.Kind);
                Assert.False(state.Overheated);
                Assert.False(state.Destroyed);
            }
        }

        Assert.True(state.ActiveMissiles.Count >= 0);
        foreach (ActiveMissile missile in state.ActiveMissiles)
        {
            Assert.True(double.IsFinite(missile.FlightTimeRemaining));
            Assert.True(double.IsFinite(missile.Damage));
            Assert.True(missile.FlightTimeRemaining >= 0.0);
            Assert.True(missile.Damage > 0.0);
        }

        if (state.Destroyed)
        {
            Assert.Equal(0.0, state.HullHp);
            Assert.False(state.Locked);
            Assert.Empty(state.ActiveMissiles);
            Assert.False(state.EcmActive);
        }
    }

    private static bool ContainsEvent(IReadOnlyList<CombatEvent> events, CombatEventType type)
    {
        for (int i = 0; i < events.Count; i++)
        {
            if (events[i].Type == type)
            {
                return true;
            }
        }

        return false;
    }

    private static (string StateJson, string Log, string DamageLog) RunDeterministicScript()
    {
        CombatState order = CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId, "order");
        CombatState pirate = CombatTestKit.Spawn(ShipCombatCatalog.FreeClanRustClawId, "pirate");
        var log = new StringBuilder();
        var damage = new StringBuilder();
        CombatGeometry orderGeo = CombatTestKit.Geo(new Vector3D(0.0, 0.0, 320.0), CombatTestKit.Back);
        CombatGeometry pirateGeo = CombatTestKit.Geo(new Vector3D(0.0, 0.0, 0.0), CombatTestKit.Forward);

        for (int i = 0; i < 240; i++)
        {
            var context = new CombatContext(
                orderGeo,
                pirateGeo,
                AmbientCoolingMultiplier: 1.0,
                EngineLoad: (i % 4) * 0.25,
                TargetEvasion: CombatSystem.EvasionOf(pirate),
                TargetEcmActive: pirate.EcmActive,
                RngSeed: 777UL);
            CombatCommand? command = i switch
            {
                0 => CombatCommand.SetPowerDistribution(1, 1, 2),
                1 => CombatCommand.Aim(2),
                15 => CombatCommand.ToggleEcm(),
                40 => CombatCommand.LaunchMissile(),
                60 => CombatCommand.FireWeapon(1),
                75 => CombatCommand.FireWeapon(1),
                _ => i % 12 == 3 ? CombatCommand.FireWeapon(0) : null,
            };
            CombatStepResult result = CombatSystem.Step(order, command, 0.05, context);
            log.Append(result.Tick).Append(':').Append(result.CommandResult?.Accepted).Append(':')
                .Append(result.CommandResult?.Reason).Append(':');
            foreach (CombatEvent item in result.Events)
            {
                log.Append(item.Type).Append(',').Append(item.WeaponIndex).Append(',')
                    .Append(item.Amount.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                    .Append(item.HitChance.ToString("R", CultureInfo.InvariantCulture)).Append(';');
            }

            log.Append('\n');
            foreach (DamagePacket packet in result.DamagePackets)
            {
                damage.Append(packet.Amount.ToString("R", CultureInfo.InvariantCulture)).Append('|')
                    .Append(packet.Arc).Append('|').Append(packet.Kind).Append('>');
                DamageResult applied = CombatSystem.ApplyDamage(pirate, packet);
                damage.Append(applied.ShieldAbsorbed.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                    .Append(applied.HullDamage.ToString("R", CultureInfo.InvariantCulture)).Append(';');
            }

            damage.Append('\n');
        }

        string json = CombatSystem.ToJson(order) + "\n" + CombatSystem.ToJson(pirate);
        return (json, log.ToString(), damage.ToString());
    }

    private static string ShotSignature(ulong seed)
    {
        CombatState state = CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId);
        CombatContext context = CombatTestKit.Duel(seed: seed);
        CombatTestKit.Aim(state, context);
        var signature = new StringBuilder();
        for (int shot = 0; shot < 10; shot++)
        {
            if (shot > 0)
            {
                for (int i = 0; i < 9; i++)
                {
                    CombatSystem.Step(state, null, 0.05, context);
                }
            }

            CombatStepResult result = CombatSystem.Step(state, CombatCommand.FireWeapon(0), 0.05, context);
            signature.Append(result.DamagePackets.Count > 0 ? 'H' : 'M');
            signature.Append(result.CommandResult?.Accepted == true ? "+" : "-");
        }

        return signature.ToString();
    }
}
