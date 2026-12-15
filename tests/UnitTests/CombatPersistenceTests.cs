using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using DarkSpace.Core.Combat;
using DarkSpace.Core.Data;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Unit-тесты JSON-сохранения, валидации и клампов боевой подсистемы Phase 0.</summary>
public sealed class CombatPersistenceTests
{
    [Fact]
    public void Json_RoundTrip_PreservesStateAndDeterministicContinuation()
    {
        ShipCombatProfile profile = ShipCombatCatalog.Get(ShipCombatCatalog.OrderCenserId);
        CombatContext context = CombatTestKit.Duel(seed: 31337);
        CombatState original = CombatTestKit.Spawn(profile.Id, "order-7");
        CombatSystem.Step(original, CombatCommand.SetPowerDistribution(2, 1, 1), 0.0, context);
        CombatSystem.Step(original, CombatCommand.Aim(3), 0.0, context);
        CombatSystem.Step(original, null, 1.5, context);
        CombatSystem.Step(original, CombatCommand.LaunchMissile(), 0.05, context);
        CombatSystem.Step(original, CombatCommand.ToggleEcm(), 0.0, context);
        CombatSystem.Step(original, CombatCommand.FireWeapon(0), 0.05, context);
        CombatSystem.ApplyDamage(
            original,
            new DamagePacket(3, ShieldArc.Fore, 40.0, DamageKind.Thermal, 0.0, 0, "enemy"));

        string json = CombatSystem.ToJson(original);
        Assert.Contains("\"schemaVersion\":1", json);
        Assert.Contains("\"catalogVersion\":1", json);
        Assert.Contains("\"profileId\":\"order-censer\"", json);
        Assert.Contains("\"shipId\":\"order-7\"", json);
        Assert.Contains("\"shieldArcs\":", json);
        Assert.Contains("\"weapons\":", json);
        Assert.Contains("\"activeMissiles\":", json);

        CombatState restored = CombatSystem.ReadJson(json);
        Assert.Equal(json, CombatSystem.ToJson(restored));
        Assert.Equal(original.ShipId, restored.ShipId);
        Assert.Equal(original.TargetId, restored.TargetId);
        Assert.Equal(original.Locked, restored.Locked);
        Assert.Equal(original.EcmActive, restored.EcmActive);
        Assert.Equal(original.ActiveMissiles.Count, restored.ActiveMissiles.Count);
        Assert.Equal(original.Weapons[0].CooldownRemaining, restored.Weapons[0].CooldownRemaining);
        Assert.Equal(original.Weapons[2].AmmoRemaining, restored.Weapons[2].AmmoRemaining);
        Assert.Equal(original.GetShield(ShieldArc.Fore), restored.GetShield(ShieldArc.Fore));
        Assert.Equal(original.ShieldRegenDelayRemaining, restored.ShieldRegenDelayRemaining);

        for (int i = 0; i < 40; i++)
        {
            CombatCommand? command = i switch
            {
                0 => CombatCommand.FireWeapon(0),
                12 => CombatCommand.ToggleEcm(),
                20 => CombatCommand.LaunchMissile(),
                _ => null,
            };
            CombatStepResult first = CombatSystem.Step(original, command, 0.05, context);
            CombatStepResult second = CombatSystem.Step(restored, command, 0.05, context);
            Assert.Equal(Signature(first), Signature(second));
            Assert.Equal(CombatSystem.ToJson(original), CombatSystem.ToJson(restored));
        }
    }

    [Fact]
    public void Json_CamelCase_AndInvariantCultureIndependent()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            CombatState state = CombatTestKit.WithSave(
                CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId, "ship"),
                s =>
                {
                    s.Heat = 12.5;
                    s.WepCharge = 99.25;
                    s.ShieldArcs = new[] { 11.5, 80.25, 0.0, 0.0 };
                });
            string invariantJson;
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            invariantJson = CombatSystem.ToJson(state);

            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            string ruJson = CombatSystem.ToJson(state);
            Assert.Equal(invariantJson, ruJson);
            Assert.Contains("\"heat\":12.5", ruJson);
            Assert.Contains("\"wepCharge\":99.25", ruJson);
            Assert.Contains("\"profileId\":", ruJson);
            Assert.DoesNotContain("\"Heat\"", ruJson);
            CombatState parsed = CombatSystem.ReadJson(ruJson);
            Assert.Equal(invariantJson, CombatSystem.ToJson(parsed));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Json_BrokenOrUnsupportedData_RejectsGracefully()
    {
        Assert.False(CombatSaveState.TryFromJson(null, out _));
        Assert.False(CombatSaveState.TryFromJson("", out _));
        Assert.False(CombatSaveState.TryFromJson("not json", out _));
        Assert.False(CombatSaveState.TryFromJson("null", out _));
        Assert.False(CombatSaveState.TryFromJson("[]", out _));
        Assert.Throws<InvalidDataException>(() => CombatSaveState.FromJson(""));
        Assert.Throws<InvalidDataException>(() => CombatSaveState.FromJson("not json"));
        Assert.Throws<InvalidDataException>(() => CombatSaveState.FromJson("null"));
        Assert.Throws<ArgumentNullException>(() => CombatSaveState.FromJson(null!));

        Assert.False(CombatSystem.TryReadJson(null, out _));
        Assert.False(CombatSystem.TryReadJson("", out _));
        Assert.False(CombatSystem.TryReadJson("{}", out _));
        Assert.False(CombatSystem.TryReadJson("{\"schemaVersion\":99,\"profileId\":\"order-censer\"}", out _));
        Assert.False(CombatSystem.TryReadJson("{\"schemaVersion\":1,\"profileId\":\"no-such\"}", out _));
        Assert.False(CombatSystem.TryReadJson("{\"schemaVersion\":1,\"profileId\":null}", out _));
        Assert.Throws<InvalidDataException>(() =>
            CombatSystem.ReadJson("{\"schemaVersion\":99,\"profileId\":\"order-censer\"}"));
        Assert.Throws<InvalidDataException>(() =>
            CombatSystem.ReadJson("{\"schemaVersion\":1,\"profileId\":\"no-such\"}"));
        Assert.Throws<ArgumentNullException>(() => CombatSystem.FromSave(null!));
        Assert.Throws<ArgumentNullException>(() => CombatSystem.CaptureSave(null!));

        string valid = CombatSystem.ToJson(CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId));
        Assert.True(CombatSystem.TryReadJson(valid, out CombatState? restored));
        Assert.NotNull(restored);
        Assert.Equal(valid, CombatSystem.ToJson(restored!));
    }

    [Fact]
    public void FromSave_ClampsCorruptedValues_AndDiscardsInvalidEntries()
    {
        ShipCombatProfile profile = ShipCombatCatalog.Get(ShipCombatCatalog.SyndicateQuietId);
        CombatState fresh = CombatTestKit.Spawn(profile.Id);
        CombatSaveState save = CombatSystem.CaptureSave(fresh);
        save.ShipId = "   ";
        save.Tick = -17;
        save.HullHp = 999999.0;
        save.Heat = 999.0;
        save.WepCharge = -50.0;
        save.SysCharge = 1e9;
        save.EngCharge = double.NaN;
        save.PowerEngPips = 2;
        save.PowerSysPips = 2;
        save.PowerWepPips = 2;
        save.ShieldArcs = new[] { double.NaN, -5.0, 9999.0, 50.0 };
        save.ShieldRegenDelayRemaining = 9999.0;
        save.TargetId = 5;
        save.LockTargetId = 5;
        save.LockProgress = 2.0;
        save.Locked = true;
        save.Overheated = false;
        save.OverheatLockoutRemaining = 999.0;
        save.EcmActiveRemaining = 9999.0;
        save.EcmCooldownRemaining = 9999.0;
        save.EcmChargesRemaining = 99;
        save.Weapons = new List<CombatWeaponSaveData>
        {
            new() { Index = -1, WeaponId = "pulse-commission", AmmoRemaining = 0 },
            new() { Index = 99, WeaponId = "pulse-commission", AmmoRemaining = 0 },
            new() { Index = 0, WeaponId = "wrong-id", CooldownRemaining = 999.0, AmmoRemaining = 0 },
            new() { Index = 1, WeaponId = profile.Weapons[1].Id, CooldownRemaining = 999.0, AmmoRemaining = 5, BeamActive = true },
            new() { Index = 2, WeaponId = profile.Weapons[2].Id, CooldownRemaining = -3.0, AmmoRemaining = 999, BeamActive = false },
            null!,
        };
        string missileId = profile.Weapons[2].Id;
        save.ActiveMissiles = new List<CombatMissileSaveData>
        {
            null!,
            new() { TargetId = 1, LauncherIndex = 0, WeaponId = profile.Weapons[0].Id, Damage = 50.0, FlightTimeRemaining = 1.0 },
            new() { TargetId = 1, LauncherIndex = 99, WeaponId = missileId, Damage = 50.0, FlightTimeRemaining = 1.0 },
            new() { TargetId = 1, LauncherIndex = 2, WeaponId = "wrong-id", Damage = 50.0, FlightTimeRemaining = 1.0 },
            new() { TargetId = 0, LauncherIndex = 2, WeaponId = missileId, Damage = 50.0, FlightTimeRemaining = 1.0 },
            new() { TargetId = 1, LauncherIndex = 2, WeaponId = missileId, Damage = double.NaN, FlightTimeRemaining = 1.0 },
            new() { TargetId = 1, LauncherIndex = 2, WeaponId = missileId, Damage = 50.0, FlightTimeRemaining = double.NaN },
            new()
            {
                TargetId = 7,
                LauncherIndex = 2,
                WeaponId = missileId,
                Damage = 70.0,
                ShieldBleedFraction = 5.0,
                BaseAccuracy = -2.0,
                FlightTimeRemaining = 9999.0,
                TotalFlightTime = 1.0,
            },
            new()
            {
                TargetId = 8,
                LauncherIndex = 2,
                WeaponId = missileId,
                Damage = 50.0,
                ShieldBleedFraction = 0.2,
                BaseAccuracy = 0.8,
                FlightTimeRemaining = 0.5,
                TotalFlightTime = 0.5,
            },
        };

        CombatState restored = CombatSystem.FromSave(save);
        Assert.Equal("ship", restored.ShipId);
        Assert.Equal(0L, restored.Tick);
        Assert.Equal(profile.MaxHull, restored.HullHp);
        Assert.Equal(profile.MaxHeat, restored.Heat);
        Assert.Equal(0.0, restored.WepCharge);
        Assert.Equal(profile.SysCapacity, restored.SysCharge);
        Assert.Equal(0.0, restored.EngCharge);
        Assert.Equal(profile.DefaultEngPips, restored.PowerEngPips);
        Assert.Equal(profile.DefaultSysPips, restored.PowerSysPips);
        Assert.Equal(profile.DefaultWepPips, restored.PowerWepPips);
        CombatTestKit.AssertClose(0.0, restored.ShieldArcs[0]);
        CombatTestKit.AssertClose(0.0, restored.ShieldArcs[1]);
        CombatTestKit.AssertClose(profile.ShieldCapacityPerArc, restored.ShieldArcs[2]);
        CombatTestKit.AssertClose(50.0, restored.ShieldArcs[3]);
        CombatTestKit.AssertClose(profile.ShieldRegenDelaySeconds, restored.ShieldRegenDelayRemaining);
        Assert.Equal(5, restored.TargetId);
        Assert.True(restored.Locked);
        CombatTestKit.AssertClose(1.0, restored.LockProgress);
        Assert.False(restored.Overheated);
        Assert.Equal(0.0, restored.OverheatLockoutRemaining);
        CombatTestKit.AssertClose(profile.EcmDurationSeconds, restored.EcmActiveRemaining);
        CombatTestKit.AssertClose(profile.EcmCooldownSeconds, restored.EcmCooldownRemaining);
        Assert.Equal(profile.EcmChargesMax, restored.EcmChargesRemaining);

        WeaponSlotState pulse = restored.Weapons[0];
        Assert.Equal(0.0, pulse.CooldownRemaining);
        Assert.Equal(-1, pulse.AmmoRemaining);
        Assert.False(pulse.BeamActive);
        WeaponSlotState beam = restored.Weapons[1];
        CombatTestKit.AssertClose(profile.Weapons[1].CooldownSeconds, beam.CooldownRemaining);
        Assert.Equal(-1, beam.AmmoRemaining);
        Assert.True(beam.BeamActive);
        WeaponSlotState launcher = restored.Weapons[2];
        Assert.Equal(0.0, launcher.CooldownRemaining);
        Assert.Equal(profile.Weapons[2].AmmoMax, launcher.AmmoRemaining);
        Assert.False(launcher.BeamActive);

        Assert.Equal(2, restored.ActiveMissiles.Count);
        ActiveMissile first = restored.ActiveMissiles[0];
        Assert.Equal(7, first.TargetId);
        Assert.Equal(2, first.LauncherIndex);
        Assert.Equal(missileId, first.WeaponId);
        CombatTestKit.AssertClose(70.0, first.Damage);
        CombatTestKit.AssertClose(1.0, first.ShieldBleedFraction);
        CombatTestKit.AssertClose(0.0, first.BaseAccuracy);
        CombatTestKit.AssertClose(3600.0, first.FlightTimeRemaining);
        CombatTestKit.AssertClose(3600.0, first.TotalFlightTime);
        ActiveMissile second = restored.ActiveMissiles[1];
        Assert.Equal(8, second.TargetId);
        CombatTestKit.AssertClose(0.5, second.FlightTimeRemaining);
        CombatTestKit.AssertClose(0.5, second.TotalFlightTime);
        Assert.Equal(CombatSystem.ToJson(restored), CombatSystem.ToJson(CombatSystem.ReadJson(CombatSystem.ToJson(restored))));
    }

    [Fact]
    public void FromSave_NonFiniteValues_FallBackSafely_And_PipsValidate()
    {
        ShipCombatProfile profile = ShipCombatCatalog.Get(ShipCombatCatalog.OrderCenserId);
        CombatState fresh = CombatTestKit.Spawn(profile.Id);
        CombatSaveState save = CombatSystem.CaptureSave(fresh);
        save.HullHp = double.NaN;
        save.Heat = double.NegativeInfinity;
        save.WepCharge = double.NaN;
        save.SysCharge = double.PositiveInfinity;
        save.EngCharge = double.NaN;
        save.ShieldArcs = new[] { double.NaN, double.PositiveInfinity, -1.0 };
        save.ShieldRegenDelayRemaining = double.NaN;
        save.TargetId = 3;
        save.LockTargetId = 4;
        save.LockProgress = 1.0;
        save.Locked = true;
        save.Overheated = true;
        save.OverheatLockoutRemaining = double.NaN;
        save.EcmActiveRemaining = double.NaN;
        save.EcmCooldownRemaining = double.PositiveInfinity;
        save.EcmChargesRemaining = -4;
        save.PowerEngPips = 5;
        save.PowerSysPips = -1;
        save.PowerWepPips = 0;
        save.Weapons = new List<CombatWeaponSaveData>
        {
            new() { Index = 0, CooldownRemaining = double.NaN, AmmoRemaining = -99, BeamActive = true },
            new() { Index = 1, CooldownRemaining = double.PositiveInfinity, AmmoRemaining = 99, BeamActive = true },
        };
        save.ActiveMissiles = null;

        CombatState restored = CombatSystem.FromSave(save);
        Assert.Equal(profile.MaxHull, restored.HullHp);
        Assert.Equal(0.0, restored.Heat);
        Assert.Equal(0.0, restored.WepCharge);
        Assert.Equal(0.0, restored.SysCharge);
        Assert.Equal(0.0, restored.EngCharge);
        Assert.Equal(0.0, restored.ShieldArcs[0]);
        Assert.Equal(0.0, restored.ShieldArcs[1]);
        Assert.Equal(0.0, restored.ShieldArcs[2]);
        Assert.Equal(0.0, restored.ShieldArcs[3]);
        Assert.Equal(0.0, restored.ShieldRegenDelayRemaining);
        Assert.Equal(3, restored.TargetId);
        Assert.Equal(3, restored.LockTargetId);
        Assert.Equal(0.0, restored.LockProgress);
        Assert.False(restored.Locked);
        Assert.True(restored.Overheated);
        Assert.Equal(0.0, restored.OverheatLockoutRemaining);
        Assert.Equal(0.0, restored.EcmActiveRemaining);
        Assert.Equal(0.0, restored.EcmCooldownRemaining);
        Assert.Equal(0, restored.EcmChargesRemaining);
        Assert.True(profile.IsValidDistribution(restored.PowerEngPips, restored.PowerSysPips, restored.PowerWepPips));
        Assert.Equal(0.0, restored.Weapons[0].CooldownRemaining);
        Assert.Equal(-1, restored.Weapons[0].AmmoRemaining);
        Assert.False(restored.Weapons[0].BeamActive);
        Assert.Equal(0.0, restored.Weapons[1].CooldownRemaining);
        Assert.Equal(-1, restored.Weapons[1].AmmoRemaining);
        Assert.False(restored.Weapons[1].BeamActive);
        Assert.Empty(restored.ActiveMissiles);
    }

    [Fact]
    public void FromSave_DestroyedState_ClearsActiveSystems()
    {
        ShipCombatProfile profile = ShipCombatCatalog.Get(ShipCombatCatalog.SyndicateQuietId);
        CombatSaveState save = CombatSystem.CaptureSave(CombatTestKit.Spawn(profile.Id));
        save.HullHp = 0.0;
        save.TargetId = 4;
        save.LockTargetId = 4;
        save.LockProgress = 1.0;
        save.Locked = true;
        save.EcmActiveRemaining = 2.0;
        save.Weapons![1].BeamActive = true;
        save.ActiveMissiles = new List<CombatMissileSaveData>
        {
            new()
            {
                TargetId = 4,
                LauncherIndex = 2,
                WeaponId = profile.Weapons[2].Id,
                Damage = 70.0,
                ShieldBleedFraction = 0.2,
                BaseAccuracy = 0.8,
                FlightTimeRemaining = 1.0,
                TotalFlightTime = 1.0,
            },
        };

        CombatState restored = CombatSystem.FromSave(save);
        Assert.True(restored.Destroyed);
        Assert.Equal(0.0, restored.HullHp);
        Assert.False(restored.Locked);
        Assert.False(restored.EcmActive);
        Assert.Equal(0, restored.TargetId);
        Assert.Equal(0, restored.LockTargetId);
        Assert.Equal(0.0, restored.LockProgress);
        Assert.Empty(restored.ActiveMissiles);
        foreach (WeaponSlotState slot in restored.Weapons)
        {
            Assert.False(slot.BeamActive);
        }
    }

    [Fact]
    public void FromSave_MissingLists_UseDefaults_AndMissileCountIsCapped()
    {
        ShipCombatProfile profile = ShipCombatCatalog.Get(ShipCombatCatalog.OrderCenserId);
        CombatSaveState save = CombatSystem.CaptureSave(CombatTestKit.Spawn(profile.Id));
        save.Weapons = null;
        save.ActiveMissiles = null;
        CombatState defaults = CombatSystem.FromSave(save);
        Assert.Equal(profile.Weapons.Count, defaults.Weapons.Count);
        for (int i = 0; i < profile.Weapons.Count; i++)
        {
            Assert.Equal(0.0, defaults.Weapons[i].CooldownRemaining);
            Assert.Equal(profile.Weapons[i].AmmoMax, defaults.Weapons[i].AmmoRemaining);
            Assert.False(defaults.Weapons[i].BeamActive);
        }

        Assert.Empty(defaults.ActiveMissiles);

        CombatSaveState many = CombatSystem.CaptureSave(CombatTestKit.Spawn(profile.Id));
        many.ActiveMissiles = new List<CombatMissileSaveData>();
        for (int i = 0; i < 50; i++)
        {
            many.ActiveMissiles.Add(new CombatMissileSaveData
            {
                TargetId = 1,
                LauncherIndex = 2,
                WeaponId = profile.Weapons[2].Id,
                Damage = 10.0,
                ShieldBleedFraction = 0.25,
                BaseAccuracy = 0.8,
                FlightTimeRemaining = 1.0,
                TotalFlightTime = 1.0,
            });
        }

        CombatState restored = CombatSystem.FromSave(many);
        Assert.Equal(32, restored.ActiveMissiles.Count);
    }

    [Fact]
    public void FromSave_TruncatesLongShipId_AndPreservesNormal()
    {
        ShipCombatProfile profile = ShipCombatCatalog.Get(ShipCombatCatalog.OrderCenserId);
        CombatSaveState save = CombatSystem.CaptureSave(CombatTestKit.Spawn(profile.Id));
        save.ShipId = "  " + new string('x', 100) + "  ";
        CombatState restored = CombatSystem.FromSave(save);
        Assert.Equal(64, restored.ShipId.Length);
        Assert.Equal(new string('x', 64), restored.ShipId);

        save.ShipId = "  keeper-01  ";
        CombatState normal = CombatSystem.FromSave(save);
        Assert.Equal("keeper-01", normal.ShipId);
    }

    [Fact]
    public void Persistence_SaveLoadEachTenTicks_MatchesUninterruptedRun()
    {
        CombatState original = CombatTestKit.Spawn(ShipCombatCatalog.OrderCenserId, "order-a");
        CombatState restored = CombatSystem.ReadJson(CombatSystem.ToJson(original));
        CombatContext context = CombatTestKit.Duel(seed: 555);

        for (int i = 0; i < 130; i++)
        {
            CombatCommand? command = i switch
            {
                0 => CombatCommand.Aim(1),
                1 => CombatCommand.SetPowerDistribution(1, 1, 2),
                20 => CombatCommand.ToggleEcm(),
                40 => CombatCommand.LaunchMissile(),
                55 => CombatCommand.FireWeapon(1),
                70 => CombatCommand.FireWeapon(1),
                _ => i % 12 == 5 ? CombatCommand.FireWeapon(0) : null,
            };
            CombatStepResult first = CombatSystem.Step(original, command, 0.05, context);
            CombatStepResult second = CombatSystem.Step(restored, command, 0.05, context);
            Assert.Equal(Signature(first), Signature(second));
            Assert.Equal(CombatSystem.ToJson(original), CombatSystem.ToJson(restored));

            if (i == 32)
            {
                DamageResult d1 = CombatSystem.ApplyDamage(
                    original,
                    new DamagePacket(1, ShieldArc.Fore, 45.0, DamageKind.Thermal, 0.05, 0, "test"));
                DamageResult d2 = CombatSystem.ApplyDamage(
                    restored,
                    new DamagePacket(1, ShieldArc.Fore, 45.0, DamageKind.Thermal, 0.05, 0, "test"));
                Assert.Equal(d1.HullDamage, d2.HullDamage);
                Assert.Equal(CombatSystem.ToJson(original), CombatSystem.ToJson(restored));
            }

            if (i % 10 == 9)
            {
                restored = CombatSystem.ReadJson(CombatSystem.ToJson(original));
                Assert.Equal(CombatSystem.ToJson(original), CombatSystem.ToJson(restored));
            }
        }
    }

    private static string Signature(CombatStepResult result)
    {
        var builder = new StringBuilder();
        builder.Append(result.Tick).Append(':')
            .Append(result.CommandResult?.Accepted).Append(':')
            .Append(result.CommandResult?.Reason).Append(':');
        foreach (CombatEvent item in result.Events)
        {
            builder.Append(item.Type).Append(',').Append(item.WeaponIndex).Append(',')
                .Append(item.TargetId).Append(',').Append(item.Arc).Append(',')
                .Append(item.Amount.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(item.HitChance.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(item.Remaining.ToString("R", CultureInfo.InvariantCulture)).Append(';');
        }

        builder.Append('|');
        foreach (DamagePacket packet in result.DamagePackets)
        {
            builder.Append(packet.TargetId).Append(',').Append(packet.Arc).Append(',')
                .Append(packet.Kind).Append(',')
                .Append(packet.Amount.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(packet.ShieldBleedFraction.ToString("R", CultureInfo.InvariantCulture)).Append(';');
        }

        return builder.ToString();
    }
}
