using System;
using System.Collections.Generic;
using DarkSpace.Core.Combat;
using DarkSpace.Core.Data;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Unit-тесты оружия, захвата, ракет, ECM и урона по секторам Phase 0.</summary>
public sealed class CombatWeaponsTests
{
    [Fact]
    public void FireWeapon_RejectsInvalidIndex_MissileViaFire_And_NoTarget()
    {
        CombatState state = CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId);
        CombatContext context = CombatTestKit.Duel();

        CombatStepResult noTarget = CombatSystem.Step(state, CombatCommand.FireWeapon(0), 0.05, context);
        Assert.False(noTarget.CommandResult!.Value.Accepted);
        Assert.Equal(CombatRejectReason.NoTarget, noTarget.CommandResult.Value.Reason);
        CombatTestKit.AssertClose(state.Profile.WepCapacity, state.WepCharge);
        Assert.Equal(0.0, state.Weapons[0].CooldownRemaining);
        Assert.DoesNotContain(noTarget.Events, e => e.Type == CombatEventType.WeaponFired);

        CombatTestKit.Aim(state, context);
        CombatStepResult badLow = CombatSystem.Step(state, CombatCommand.FireWeapon(-1), 0.05, context);
        Assert.Equal(CombatRejectReason.InvalidWeaponIndex, badLow.CommandResult!.Value.Reason);
        CombatStepResult badHigh = CombatSystem.Step(state, CombatCommand.FireWeapon(99), 0.05, context);
        Assert.Equal(CombatRejectReason.InvalidWeaponIndex, badHigh.CommandResult!.Value.Reason);
        CombatStepResult missileSlot = CombatSystem.Step(state, CombatCommand.FireWeapon(2), 0.05, context);
        Assert.Equal(CombatRejectReason.WrongWeaponType, missileSlot.CommandResult!.Value.Reason);

        CombatStepResult launchPulse = CombatSystem.Step(state, CombatCommand.LaunchMissile(0), 0.05, context);
        Assert.Equal(CombatRejectReason.WrongWeaponType, launchPulse.CommandResult!.Value.Reason);
        CombatStepResult launchBad = CombatSystem.Step(state, CombatCommand.LaunchMissile(99), 0.05, context);
        Assert.Equal(CombatRejectReason.InvalidWeaponIndex, launchBad.CommandResult!.Value.Reason);
        CombatStepResult launchAuto = CombatSystem.Step(state, CombatCommand.LaunchMissile(), 0.05, context);
        Assert.Equal(CombatRejectReason.NoLock, launchAuto.CommandResult!.Value.Reason);
        Assert.Equal(state.Profile.Weapons[2].AmmoMax, state.Weapons[2].AmmoRemaining);
    }

    [Fact]
    public void Pulse_OutsideArc_TooFar_AndTooClose_RejectedWithoutConsumption()
    {
        ShipCombatProfile profile = ShipCombatCatalog.Get(ShipCombatCatalog.OrderCenserId);
        CombatState state = CombatTestKit.Spawn(profile.Id);
        CombatContext outsideArc = CombatTestKit.Duel(targetPos: new Vector3D(200.0, 0.0, 300.0));
        CombatTestKit.Aim(state, outsideArc);
        CombatStepResult arcResult = CombatSystem.Step(state, CombatCommand.FireWeapon(0), 0.05, outsideArc);
        Assert.False(arcResult.CommandResult!.Value.Accepted);
        Assert.Equal(CombatRejectReason.OutsideFiringArc, arcResult.CommandResult.Value.Reason);
        CombatTestKit.AssertClose(profile.WepCapacity, state.WepCharge);
        CombatTestKit.AssertClose(0.0, state.Heat);
        Assert.Equal(0.0, state.Weapons[0].CooldownRemaining);
        Assert.Empty(arcResult.DamagePackets);

        CombatContext far = CombatTestKit.Duel(targetPos: new Vector3D(0.0, 0.0, 1000.0));
        CombatTestKit.Aim(state, far);
        CombatStepResult farResult = CombatSystem.Step(state, CombatCommand.FireWeapon(0), 0.05, far);
        Assert.Equal(CombatRejectReason.OutOfRange, farResult.CommandResult!.Value.Reason);
        Assert.Equal(0.0, state.Weapons[0].CooldownRemaining);
        CombatTestKit.AssertClose(0.0, state.Heat);

        CombatContext close = CombatTestKit.Duel(targetPos: new Vector3D(0.0, 0.0, 50.0));
        CombatState missileState = CombatTestKit.Spawn(profile.Id);
        CombatTestKit.Aim(missileState, close);
        for (int i = 0; i < 40; i++)
        {
            CombatSystem.Step(missileState, null, 0.05, close);
        }

        Assert.True(missileState.Locked);
        CombatStepResult tooClose = CombatSystem.Step(missileState, CombatCommand.LaunchMissile(), 0.05, close);
        Assert.Equal(CombatRejectReason.TooClose, tooClose.CommandResult!.Value.Reason);
        Assert.Equal(profile.Weapons[2].AmmoMax, missileState.Weapons[2].AmmoRemaining);
        Assert.Empty(missileState.ActiveMissiles);
    }

    [Fact]
    public void Pulse_Hit_ProducesDamagePacket_AndMiss_ProducesNone()
    {
        (CombatStepResult hitResult, _) = CombatTestKit.FirePulseWithOutcome(
            ShipCombatCatalog.OrderCenserId,
            0,
            wantHit: true);
        ShipCombatProfile profile = ShipCombatCatalog.Get(ShipCombatCatalog.OrderCenserId);
        Assert.True(hitResult.CommandResult!.Value.Accepted);
        Assert.Contains(hitResult.Events, e => e.Type == CombatEventType.WeaponFired);
        Assert.Contains(hitResult.Events, e => e.Type == CombatEventType.WeaponHit);
        CombatEvent hitEvent = FindEvent(hitResult.Events, CombatEventType.WeaponHit);
        Assert.InRange(hitEvent.HitChance, 0.0, 1.0);
        Assert.Single(hitResult.DamagePackets);
        DamagePacket packet = hitResult.DamagePackets[0];
        Assert.Equal(1, packet.TargetId);
        Assert.Equal(ShieldArc.Fore, packet.Arc);
        Assert.Equal(DamageKind.Thermal, packet.Kind);
        Assert.Equal(0, packet.WeaponIndex);
        Assert.Equal("ship", packet.SourceId);
        CombatTestKit.AssertClose(profile.Weapons[0].Damage, packet.Amount);
        CombatTestKit.AssertClose(profile.Weapons[0].ShieldBleedFraction, packet.ShieldBleedFraction);

        (CombatStepResult missResult, _) = CombatTestKit.FirePulseWithOutcome(
            ShipCombatCatalog.OrderCenserId,
            0,
            wantHit: false);
        Assert.True(missResult.CommandResult!.Value.Accepted);
        Assert.Contains(missResult.Events, e => e.Type == CombatEventType.WeaponFired);
        Assert.Contains(missResult.Events, e => e.Type == CombatEventType.WeaponMissed);
        Assert.Empty(missResult.DamagePackets);
    }

    [Fact]
    public void Pulse_DistanceFalloff_ReducesDamageAndHitChance()
    {
        ShipCombatProfile profile = ShipCombatCatalog.Get(ShipCombatCatalog.OrderCenserId);
        WeaponBlueprint pulse = profile.Weapons[0];
        (CombatStepResult nearHit, _) = CombatTestKit.FirePulseWithOutcome(
            profile.Id,
            0,
            wantHit: true,
            targetPos: new Vector3D(0.0, 0.0, 300.0));
        (CombatStepResult farHit, _) = CombatTestKit.FirePulseWithOutcome(
            profile.Id,
            0,
            wantHit: true,
            targetPos: new Vector3D(0.0, 0.0, 880.0));
        Assert.Single(nearHit.DamagePackets);
        Assert.Single(farHit.DamagePackets);
        double nearFactor = pulse.RangeFactor(300.0);
        double farFactor = pulse.RangeFactor(880.0);
        Assert.True(farFactor < nearFactor);
        CombatTestKit.AssertClose(pulse.Damage * nearFactor, nearHit.DamagePackets[0].Amount);
        CombatTestKit.AssertClose(pulse.Damage * farFactor, farHit.DamagePackets[0].Amount);
        Assert.True(
            FindEvent(farHit.Events, CombatEventType.WeaponHit).HitChance
            < FindEvent(nearHit.Events, CombatEventType.WeaponHit).HitChance);
    }

    [Fact]
    public void Pulse_HitChance_DependsOnAngleEvasionAndEcm()
    {
        double baseline = FireChance(CombatTestKit.Duel(seed: 100));
        double angled = FireChance(CombatTestKit.Duel(targetPos: new Vector3D(60.0, 0.0, 290.0), seed: 100));
        double evasive = FireChance(CombatTestKit.Duel(targetEvasion: 0.5, seed: 100));
        double slightlyEvasive = FireChance(CombatTestKit.Duel(targetEvasion: 0.2, seed: 100));
        double jammed = FireChance(CombatTestKit.Duel(targetEvasion: 0.2, targetEcm: true, seed: 100));

        CombatTestKit.AssertClose(0.86, baseline);
        Assert.True(angled < baseline);
        Assert.True(angled > 0.5);
        CombatTestKit.AssertClose(baseline * 0.5, evasive);
        CombatTestKit.AssertClose(baseline * 0.8, slightlyEvasive);
        CombatTestKit.AssertClose(slightlyEvasive * CombatRules.EcmAccuracyMultiplier, jammed);
        Assert.True(jammed < slightlyEvasive);
    }

    [Fact]
    public void Beam_Toggles_ConsumesEnergyAndHeat_AndDealsTickDamage()
    {
        ShipCombatProfile profile = ShipCombatCatalog.Get(ShipCombatCatalog.OrderCenserId);
        CombatContext context = CombatTestKit.Duel(ambient: 0.0, seed: 0);
        CombatState state = CombatTestKit.WithSave(
            CombatTestKit.Spawn(profile.Id),
            s =>
            {
                s.PowerEngPips = 2;
                s.PowerSysPips = 2;
                s.PowerWepPips = 0;
                s.WepCharge = 100.0;
                s.Heat = 0.0;
            });
        CombatTestKit.Aim(state, context);

        ulong hitSeed = 0;
        bool foundSeed = false;
        for (ulong s = 0; s < 50 && !foundSeed; s++)
        {
            CombatContext probe = CombatTestKit.Duel(ambient: 0.0, seed: s);
            CombatState probeState = CombatTestKit.WithSave(
                CombatTestKit.Spawn(profile.Id),
                saved =>
                {
                    saved.PowerEngPips = 2;
                    saved.PowerSysPips = 2;
                    saved.PowerWepPips = 0;
                    saved.WepCharge = 100.0;
                    saved.Heat = 0.0;
                });
            CombatTestKit.Aim(probeState, probe);
            CombatStepResult probeResult = CombatSystem.Step(probeState, CombatCommand.FireWeapon(1), 0.1, probe);
            if (probeResult.DamagePackets.Count > 0 && probeState.Weapons[1].BeamActive)
            {
                hitSeed = s;
                foundSeed = true;
            }
        }

        Assert.True(foundSeed);
        CombatContext hitContext = CombatTestKit.Duel(ambient: 0.0, seed: hitSeed);
        CombatStepResult on = CombatSystem.Step(state, CombatCommand.FireWeapon(1), 0.1, hitContext);
        Assert.True(on.CommandResult!.Value.Accepted);
        Assert.Contains(on.Events, e => e.Type == CombatEventType.BeamStarted);
        Assert.True(state.Weapons[1].BeamActive);
        Assert.Single(on.DamagePackets);
        WeaponBlueprint beam = profile.Weapons[1];
        double expectedTickDamage = beam.Damage * beam.RangeFactor(300.0) * 0.1;
        CombatTestKit.AssertClose(expectedTickDamage, on.DamagePackets[0].Amount, 1e-9);
        Assert.Equal(DamageKind.Thermal, on.DamagePackets[0].Kind);
        double expectedEnergy = 100.0 - (beam.EnergyCost * 0.1)
            + (profile.WepRechargePerSecond * CombatRules.PipScale(0) * 0.1);
        CombatTestKit.AssertClose(expectedEnergy, state.WepCharge);
        double expectedHeat = (beam.HeatPerUse * 0.1) + (profile.EngineHeatPerSecond * 0.5 * 0.1);
        CombatTestKit.AssertClose(expectedHeat, state.Heat);

        for (int i = 0; i < 3; i++)
        {
            CombatStepResult tick = CombatSystem.Step(state, null, 0.1, hitContext);
            Assert.DoesNotContain(tick.Events, e => e.Type == CombatEventType.BeamStarted);
            Assert.True(state.Weapons[1].BeamActive);
        }

        Assert.True(state.WepCharge < 100.0);
        Assert.True(state.Heat > expectedHeat);

        double energyBeforeOff = state.WepCharge;
        double heatBeforeOff = state.Heat;
        CombatStepResult off = CombatSystem.Step(state, CombatCommand.FireWeapon(1), 0.1, hitContext);
        Assert.True(off.CommandResult!.Value.Accepted);
        Assert.Contains(off.Events, e => e.Type == CombatEventType.BeamStopped);
        Assert.False(state.Weapons[1].BeamActive);
        CombatTestKit.AssertClose(beam.CooldownSeconds - 0.1, state.Weapons[1].CooldownRemaining);
        Assert.True(state.WepCharge > energyBeforeOff);
        Assert.True(state.Heat > heatBeforeOff);
        Assert.DoesNotContain(off.Events, e => e.Type == CombatEventType.WeaponHit);

        CombatStepResult cooling = CombatSystem.Step(state, CombatCommand.FireWeapon(1), 0.1, hitContext);
        Assert.False(cooling.CommandResult!.Value.Accepted);
        Assert.Equal(CombatRejectReason.Cooldown, cooling.CommandResult.Value.Reason);
    }

    [Fact]
    public void Beam_Stops_WhenTargetLeavesRange_OrEnergyRunsOut()
    {
        ShipCombatProfile profile = ShipCombatCatalog.Get(ShipCombatCatalog.OrderCenserId);
        CombatContext context = CombatTestKit.Duel();
        CombatState state = CombatTestKit.Spawn(profile.Id);
        CombatTestKit.Aim(state, context);
        CombatStepResult on = CombatSystem.Step(state, CombatCommand.FireWeapon(1), 0.05, context);
        Assert.True(on.CommandResult!.Value.Accepted);
        Assert.True(state.Weapons[1].BeamActive);

        CombatContext far = CombatTestKit.Duel(targetPos: new Vector3D(0.0, 0.0, 5000.0));
        CombatStepResult farStep = CombatSystem.Step(state, null, 0.05, far);
        Assert.False(state.Weapons[1].BeamActive);
        Assert.Contains(farStep.Events, e => e.Type == CombatEventType.BeamStopped);
        Assert.True(state.Weapons[1].CooldownRemaining > 0.0);

        CombatState dry = CombatTestKit.WithSave(
            CombatTestKit.Spawn(profile.Id),
            s =>
            {
                s.PowerEngPips = 2;
                s.PowerSysPips = 2;
                s.PowerWepPips = 0;
                s.WepCharge = 10.0;
                s.Heat = 0.0;
            });
        CombatTestKit.Aim(dry, context);
        CombatStepResult dryOn = CombatSystem.Step(dry, CombatCommand.FireWeapon(1), 1.0, context);
        Assert.True(dryOn.CommandResult!.Value.Accepted);
        Assert.True(dry.Weapons[1].BeamActive);
        bool stoppedByEnergy = false;
        for (int i = 0; i < 10 && dry.Weapons[1].BeamActive; i++)
        {
            CombatStepResult step = CombatSystem.Step(dry, null, 1.0, context);
            if (ContainsEvent(step.Events, CombatEventType.BeamStopped))
            {
                stoppedByEnergy = true;
            }
        }

        Assert.True(stoppedByEnergy);
        Assert.False(dry.Weapons[1].BeamActive);
        Assert.True(dry.WepCharge >= 0.0);
        Assert.False(dry.Overheated);
    }

    [Fact]
    public void Lock_BuildsOverTime_Events_AndDecaysOutOfCone()
    {
        CombatState state = CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId);
        CombatContext context = CombatTestKit.Duel();
        CombatStepResult aim = CombatTestKit.Aim(state, context, targetId: 5);
        Assert.Contains(aim.Events, e => e.Type == CombatEventType.Aimed);
        Assert.Equal(5, state.TargetId);
        Assert.Equal(5, state.LockTargetId);
        Assert.Equal(0.0, state.LockProgress);

        CombatStepResult half = CombatSystem.Step(state, null, 0.5, context);
        Assert.False(state.Locked);
        CombatTestKit.AssertClose(state.Profile.LockRatePerSecond * 0.5, state.LockProgress);
        Assert.DoesNotContain(half.Events, e => e.Type == CombatEventType.LockAcquired);

        CombatStepResult complete = CombatSystem.Step(state, null, 1.0, context);
        Assert.True(state.Locked);
        Assert.Equal(1.0, state.LockProgress);
        Assert.Equal(5, state.LockTargetId);
        Assert.Contains(complete.Events, e => e.Type == CombatEventType.LockAcquired);
        Assert.Contains(complete.Events, e => e.TargetId == 5);

        CombatContext outOfCone = CombatTestKit.Duel(targetPos: new Vector3D(300.0, 0.0, 300.0));
        CombatStepResult lost = CombatSystem.Step(state, null, 0.5, outOfCone);
        Assert.False(state.Locked);
        Assert.Contains(lost.Events, e => e.Type == CombatEventType.LockLost);
        Assert.True(state.LockProgress < 1.0);
        Assert.True(state.LockProgress >= 0.0);

        CombatContext far = CombatTestKit.Duel(targetPos: new Vector3D(0.0, 0.0, 2000.0));
        double progressBefore = state.LockProgress;
        CombatSystem.Step(state, null, 1.0, far);
        Assert.False(state.Locked);
        Assert.True(state.LockProgress < progressBefore);
        Assert.True(state.LockProgress >= 0.0);
    }

    [Fact]
    public void Lock_BlockedAndBrokenByTargetEcm()
    {
        CombatContext context = CombatTestKit.Duel();
        CombatState fresh = CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId);
        CombatTestKit.Aim(fresh, context);
        CombatContext jammed = CombatTestKit.Duel(targetEcm: true);
        CombatStepResult blocked = CombatSystem.Step(fresh, null, 1.0, jammed);
        Assert.False(fresh.Locked);
        Assert.Equal(0.0, fresh.LockProgress);
        Assert.DoesNotContain(blocked.Events, e => e.Type == CombatEventType.LockAcquired);

        CombatState lockedState = CombatTestKit.WithSave(
            CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId),
            s =>
            {
                s.TargetId = 7;
                s.LockTargetId = 7;
                s.LockProgress = 1.0;
                s.Locked = true;
            });
        CombatContext jammedSeven = CombatTestKit.Duel(targetEcm: true);
        CombatStepResult broken = CombatSystem.Step(lockedState, null, 0.1, jammedSeven);
        Assert.False(lockedState.Locked);
        Assert.Contains(broken.Events, e => e.Type == CombatEventType.LockLost);
        Assert.True(lockedState.LockProgress < 1.0);
        Assert.True(lockedState.LockProgress >= 0.0);
    }

    [Fact]
    public void Aim_SwitchTarget_ResetsLockAndStopsBeam()
    {
        CombatState state = CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId);
        CombatContext context = CombatTestKit.Duel();
        CombatTestKit.Aim(state, context, targetId: 1);
        CombatStepResult beamOn = CombatSystem.Step(state, CombatCommand.FireWeapon(1), 0.05, context);
        Assert.True(beamOn.CommandResult!.Value.Accepted);
        Assert.True(state.Weapons[1].BeamActive);
        CombatSystem.Step(state, null, 1.5, context);
        Assert.True(state.Locked);

        CombatStepResult switchResult = CombatTestKit.Aim(state, context, targetId: 2);
        Assert.True(switchResult.CommandResult!.Value.Accepted);
        Assert.Equal(2, state.TargetId);
        Assert.Equal(2, state.LockTargetId);
        Assert.Equal(0.0, state.LockProgress);
        Assert.False(state.Locked);
        Assert.False(state.Weapons[1].BeamActive);
        Assert.Contains(switchResult.Events, e => e.Type == CombatEventType.BeamStopped);
        Assert.Contains(switchResult.Events, e => e.Type == CombatEventType.Aimed);

        CombatStepResult clear = CombatTestKit.Aim(state, context, targetId: 0);
        Assert.True(clear.CommandResult!.Value.Accepted);
        Assert.Equal(0, state.TargetId);
        Assert.Equal(0, state.LockTargetId);
        Assert.False(state.Locked);

        CombatStepResult invalid = CombatTestKit.Aim(state, context, targetId: -3);
        Assert.False(invalid.CommandResult!.Value.Accepted);
        Assert.Equal(CombatRejectReason.InvalidTarget, invalid.CommandResult.Value.Reason);
        Assert.Equal(0, state.TargetId);
    }

    [Fact]
    public void Missile_RequiresLock_ThenFliesAndCanHitOrMiss()
    {
        ShipCombatProfile profile = ShipCombatCatalog.Get(ShipCombatCatalog.OrderCenserId);
        WeaponBlueprint launcher = profile.Weapons[2];

        CombatState noLock = CombatTestKit.Spawn(profile.Id);
        CombatContext context = CombatTestKit.Duel(seed: 5);
        CombatTestKit.Aim(noLock, context);
        CombatStepResult early = CombatSystem.Step(noLock, CombatCommand.LaunchMissile(), 0.05, context);
        Assert.Equal(CombatRejectReason.NoLock, early.CommandResult!.Value.Reason);
        Assert.Empty(noLock.ActiveMissiles);

        ulong hitSeed = 0;
        bool hitFound = false;
        for (ulong s = 0; s < 100 && !hitFound; s++)
        {
            MissileRun run = RunMissile(profile.Id, s, 0.0, false);
            if (run.Hit)
            {
                hitSeed = s;
                hitFound = true;
            }
        }

        Assert.True(hitFound);
        MissileRun hitRun = RunMissile(profile.Id, hitSeed, 0.0, false);
        Assert.True(hitRun.Hit);
        Assert.NotNull(hitRun.Packet);
        DamagePacket packet = hitRun.Packet!;
        Assert.Equal(1, packet.TargetId);
        Assert.Equal(ShieldArc.Fore, packet.Arc);
        Assert.Equal(DamageKind.Explosive, packet.Kind);
        Assert.Equal(2, packet.WeaponIndex);
        CombatTestKit.AssertClose(launcher.Damage, packet.Amount);
        CombatTestKit.AssertClose(launcher.ShieldBleedFraction, packet.ShieldBleedFraction);
        Assert.Contains(hitRun.Events, e => e.Type == CombatEventType.MissileHit && e.Amount == launcher.Damage);
        CombatTestKit.AssertClose(launcher.CooldownSeconds, hitRun.CooldownAfterLaunch + 0.05, 1e-6);

        ulong missSeed = 0;
        bool missFound = false;
        for (ulong s = 0; s < 200 && !missFound; s++)
        {
            MissileRun run = RunMissile(profile.Id, s, 0.8, true);
            if (!run.Hit && run.MissileResolved)
            {
                missSeed = s;
                missFound = true;
            }
        }

        Assert.True(missFound);
        MissileRun missRun = RunMissile(profile.Id, missSeed, 0.8, true);
        Assert.False(missRun.Hit);
        Assert.Null(missRun.Packet);
        Assert.Contains(missRun.Events, e => e.Type == CombatEventType.MissileEvaded);
        Assert.True(missRun.HitChance < 0.5);
    }

    [Fact]
    public void Missile_LaunchConsumesAmmo_AndRecordsFlightTime()
    {
        ShipCombatProfile profile = ShipCombatCatalog.Get(ShipCombatCatalog.OrderCenserId);
        WeaponBlueprint launcher = profile.Weapons[2];
        CombatState state = CombatTestKit.Spawn(profile.Id);
        CombatContext context = CombatTestKit.Duel();
        CombatTestKit.Aim(state, context);
        CombatSystem.Step(state, null, 1.5, context);
        Assert.True(state.Locked);

        CombatStepResult launch = CombatSystem.Step(state, CombatCommand.LaunchMissile(), 0.05, context);
        Assert.True(launch.CommandResult!.Value.Accepted);
        Assert.Contains(launch.Events, e => e.Type == CombatEventType.MissileLaunched);
        Assert.Equal(launcher.AmmoMax - 1, state.Weapons[2].AmmoRemaining);
        Assert.Single(state.ActiveMissiles);
        ActiveMissile missile = state.ActiveMissiles[0];
        Assert.Equal(1, missile.TargetId);
        Assert.Equal(2, missile.LauncherIndex);
        Assert.Equal(launcher.Id, missile.WeaponId);
        const double distance = 300.0;
        double expectedFlight = Math.Max(launcher.MissileMinFlightSeconds, distance / launcher.MissileSpeed);
        CombatTestKit.AssertClose(expectedFlight, missile.TotalFlightTime);
        CombatTestKit.AssertClose(expectedFlight - 0.05, missile.FlightTimeRemaining);
        CombatTestKit.AssertClose(launcher.CooldownSeconds - 0.05, state.Weapons[2].CooldownRemaining);

        CombatStepResult second = CombatSystem.Step(state, CombatCommand.LaunchMissile(), 0.05, context);
        Assert.False(second.CommandResult!.Value.Accepted);
        Assert.Equal(CombatRejectReason.Cooldown, second.CommandResult.Value.Reason);
        Assert.Equal(launcher.AmmoMax - 1, state.Weapons[2].AmmoRemaining);
    }

    [Fact]
    public void Missile_AmmoLimit_RejectsWhenEmpty_And_TargetEcmJamsLaunch()
    {
        ShipCombatProfile profile = ShipCombatCatalog.Get(ShipCombatCatalog.OrderCenserId);
        CombatContext context = CombatTestKit.Duel(seed: 9);
        CombatState state = CombatTestKit.WithSave(
            CombatTestKit.Spawn(profile.Id),
            s => s.Weapons![2].AmmoRemaining = 0);
        CombatTestKit.Aim(state, context);
        CombatSystem.Step(state, null, 1.5, context);
        Assert.True(state.Locked);
        CombatStepResult empty = CombatSystem.Step(state, CombatCommand.LaunchMissile(), 0.05, context);
        Assert.False(empty.CommandResult!.Value.Accepted);
        Assert.Equal(CombatRejectReason.NoAmmo, empty.CommandResult.Value.Reason);
        Assert.Equal(0, state.Weapons[2].AmmoRemaining);
        Assert.Empty(state.ActiveMissiles);

        CombatState jammed = CombatTestKit.Spawn(profile.Id);
        CombatTestKit.Aim(jammed, context);
        CombatSystem.Step(jammed, null, 1.5, context);
        Assert.True(jammed.Locked);
        CombatContext ecmContext = CombatTestKit.Duel(targetEcm: true, seed: 9);
        CombatStepResult jamResult = CombatSystem.Step(jammed, CombatCommand.LaunchMissile(), 0.05, ecmContext);
        Assert.False(jamResult.CommandResult!.Value.Accepted);
        Assert.Equal(CombatRejectReason.TargetJammed, jamResult.CommandResult.Value.Reason);
        Assert.Equal(profile.Weapons[2].AmmoMax, jammed.Weapons[2].AmmoRemaining);
        Assert.Empty(jammed.ActiveMissiles);
    }

    [Fact]
    public void Ecm_ToggleChargesCooldownExpiry_AndNoChargesRejection()
    {
        ShipCombatProfile profile = ShipCombatCatalog.Get(ShipCombatCatalog.ArchitectInquisitionId);
        CombatState state = CombatTestKit.Spawn(profile.Id);
        CombatContext context = CombatTestKit.Duel();

        CombatStepResult on = CombatSystem.Step(state, CombatCommand.ToggleEcm(), 0.0, context);
        Assert.True(on.CommandResult!.Value.Accepted);
        Assert.True(state.EcmActive);
        Assert.Equal(profile.EcmChargesMax - 1, state.EcmChargesRemaining);
        CombatTestKit.AssertClose(profile.EcmDurationSeconds, state.EcmActiveRemaining);
        CombatTestKit.AssertClose(profile.EcmCooldownSeconds, state.EcmCooldownRemaining);
        Assert.Contains(on.Events, e => e.Type == CombatEventType.EcmActivated);

        CombatStepResult manualOff = CombatSystem.Step(state, CombatCommand.ToggleEcm(), 0.0, context);
        Assert.True(manualOff.CommandResult!.Value.Accepted);
        Assert.False(state.EcmActive);
        Assert.Contains(manualOff.Events, e => e.Type == CombatEventType.EcmDeactivated);
        Assert.Equal(profile.EcmChargesMax - 1, state.EcmChargesRemaining);
        CombatTestKit.AssertClose(profile.EcmCooldownSeconds, state.EcmCooldownRemaining);

        CombatStepResult cooling = CombatSystem.Step(state, CombatCommand.ToggleEcm(), 0.0, context);
        Assert.False(cooling.CommandResult!.Value.Accepted);
        Assert.Equal(CombatRejectReason.EcmCooldown, cooling.CommandResult.Value.Reason);
        Assert.Equal(profile.EcmChargesMax - 1, state.EcmChargesRemaining);

        CombatSystem.Step(state, null, profile.EcmCooldownSeconds, context);
        CombatTestKit.AssertClose(0.0, state.EcmCooldownRemaining);
        CombatStepResult secondOn = CombatSystem.Step(state, CombatCommand.ToggleEcm(), 0.0, context);
        Assert.True(secondOn.CommandResult!.Value.Accepted);
        Assert.Equal(0, state.EcmChargesRemaining);
        Assert.True(state.EcmActive);

        CombatStepResult? expiryStep = null;
        for (int i = 0; i < 4; i++)
        {
            expiryStep = CombatSystem.Step(state, null, 1.0, context);
        }

        Assert.False(state.EcmActive);
        Assert.NotNull(expiryStep);
        Assert.Contains(expiryStep!.Events, e => e.Type == CombatEventType.EcmDeactivated);

        CombatSystem.Step(state, null, profile.EcmCooldownSeconds, context);
        CombatTestKit.AssertClose(0.0, state.EcmCooldownRemaining);
        CombatStepResult empty = CombatSystem.Step(state, CombatCommand.ToggleEcm(), 0.0, context);
        Assert.False(empty.CommandResult!.Value.Accepted);
        Assert.Equal(CombatRejectReason.NoEcmCharges, empty.CommandResult.Value.Reason);
        Assert.False(state.EcmActive);
    }

    [Fact]
    public void Step_ComputesDamagePacketArc_AndAppliesDamageToCorrectSector()
    {
        (CombatStepResult result, _) = CombatTestKit.FirePulseWithOutcome(
            ShipCombatCatalog.OrderCenserId,
            0,
            wantHit: true,
            targetForward: CombatTestKit.Forward);
        Assert.Single(result.DamagePackets);
        Assert.Equal(ShieldArc.Aft, result.DamagePackets[0].Arc);

        CombatState defender = CombatTestKit.Spawn(ShipCombatCatalog.SyndicateQuietId);
        ShipCombatProfile defenderProfile = defender.Profile;
        DamageResult damage = CombatSystem.ApplyDamage(defender, result.DamagePackets[0]);
        Assert.Equal(ShieldArc.Aft, damage.Arc);
        CombatTestKit.AssertClose(defenderProfile.ShieldCapacityPerArc, defender.GetShield(ShieldArc.Fore));
        Assert.True(defender.GetShield(ShieldArc.Aft) < defenderProfile.ShieldCapacityPerArc);
        Assert.True(damage.ShieldAbsorbed > 0.0);
        Assert.True(damage.HullDamage > 0.0);
        Assert.True(damage.HullDamage < damage.ShieldBleedthrough + 1e-6);
        Assert.True(defender.HullHp < defenderProfile.MaxHull);
    }

    private static double FireChance(CombatContext context)
    {
        CombatState state = CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId);
        CombatTestKit.Aim(state, context);
        CombatStepResult result = CombatSystem.Step(state, CombatCommand.FireWeapon(0), 0.05, context);
        Assert.True(result.CommandResult!.Value.Accepted);
        return FindEvent(result.Events, CombatEventType.WeaponFired).HitChance;
    }

    private static CombatEvent FindEvent(IReadOnlyList<CombatEvent> events, CombatEventType type)
    {
        for (int i = 0; i < events.Count; i++)
        {
            if (events[i].Type == type)
            {
                return events[i];
            }
        }

        throw new InvalidOperationException($"Событие {type} не найдено.");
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

    private sealed class MissileRun
    {
        public bool Hit { get; init; }
        public bool MissileResolved { get; init; }
        public CombatState? State { get; init; }
        public CombatStepResult? LastResult { get; init; }
        public DamagePacket? Packet { get; init; }
        public double CooldownAfterLaunch { get; init; }
        public double HitChance { get; init; }
        public IReadOnlyList<CombatEvent> Events { get; init; } = Array.Empty<CombatEvent>();
    }

    private static MissileRun RunMissile(
        string profileId,
        ulong seed,
        double impactEvasion,
        bool impactEcm)
    {
        CombatContext launchContext = CombatTestKit.Duel(seed: seed);
        CombatState state = CombatTestKit.Spawn(profileId);
        CombatTestKit.Aim(state, launchContext);
        CombatSystem.Step(state, null, 1.5, launchContext);
        if (!state.Locked)
        {
            return new MissileRun { State = state };
        }

        CombatStepResult launch = CombatSystem.Step(state, CombatCommand.LaunchMissile(), 0.05, launchContext);
        double cooldown = state.Weapons[2].CooldownRemaining;
        Assert.True(launch.CommandResult!.Value.Accepted);
        CombatContext impactContext = CombatTestKit.Duel(
            targetEvasion: impactEvasion,
            targetEcm: impactEcm,
            seed: seed);
        CombatStepResult last = launch;
        for (int i = 0; i < 40 && state.ActiveMissiles.Count > 0; i++)
        {
            last = CombatSystem.Step(state, null, 0.1, impactContext);
            foreach (CombatEvent item in last.Events)
            {
                if (item.Type is CombatEventType.MissileHit or CombatEventType.MissileEvaded)
                {
                    bool hit = item.Type == CombatEventType.MissileHit;
                    return new MissileRun
                    {
                        Hit = hit,
                        MissileResolved = true,
                        State = state,
                        LastResult = last,
                        Packet = last.DamagePackets.Count > 0 ? last.DamagePackets[0] : null,
                        CooldownAfterLaunch = cooldown,
                        HitChance = item.HitChance,
                        Events = last.Events,
                    };
                }
            }
        }

        return new MissileRun
        {
            State = state,
            LastResult = last,
            MissileResolved = false,
            CooldownAfterLaunch = cooldown,
        };
    }
}
