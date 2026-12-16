using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkSpace.Core.Disasters;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON-сохранения, валидации, клампов и битых данных подсистемы бедствий.</summary>
public sealed class DisastersSaveTests
{
    private const ulong Seed = 0x5A7E5EEDUL;

    private static readonly DisasterConfig ValidConfig = new DisasterConfig
    {
        MaxActiveDisasters = 4,
        MinGapBetweenDisastersSeconds = 0.0,
        MeteorBreachChancePermille = 0,
    }.Normalize();

    private static readonly DisasterContext Context = DisasterContext.Create(Seed, 3, 0.5);

    [Fact]
    public void Json_RoundTrip_PreservesStateAndContinuesDeterministically()
    {
        ShipSystemsState original = CreateRichState();
        string json = DisasterSystem.ToJson(original);
        Assert.Equal(json, DisasterSystem.WriteState(original));
        Assert.Equal(json, DisasterSystem.ToJson(original));

        Assert.Contains("\"schemaVersion\":1", json);
        Assert.Contains("\"contentVersion\":1", json);
        Assert.Contains("\"rulesetVersion\":1", json);
        Assert.Contains("\"reactorHeat\":", json);
        Assert.Contains("\"compartments\":[", json);
        Assert.Contains("\"activeDisasters\":[", json);
        Assert.Contains("\"cooldowns\":[", json);
        Assert.DoesNotContain("\"ReactorHeat\"", json);
        Assert.DoesNotContain("\"ActiveDisasters\"", json);

        ShipSystemsState restored = DisasterSystem.ReadJson(json, ValidConfig);
        Assert.Equal(json, DisasterSystem.ToJson(restored));
        Assert.Equal(original.Tick, restored.Tick);
        Assert.Equal(original.ElapsedSeconds, restored.ElapsedSeconds);
        Assert.Equal(original.NextInstanceId, restored.NextInstanceId);
        Assert.Equal(original.SpawnCount, restored.SpawnCount);
        Assert.Equal(original.ResolvedCount, restored.ResolvedCount);
        Assert.Equal(original.EvacuationsOrdered, restored.EvacuationsOrdered);
        Assert.Equal(original.Status, restored.Status);
        Assert.Equal(original.ReactorHeat, restored.ReactorHeat);
        Assert.Equal(original.ReactorPower, restored.ReactorPower);
        Assert.Equal(original.ReactorScrammed, restored.ReactorScrammed);
        Assert.Equal(original.GravityLevel, restored.GravityLevel);
        Assert.Equal(original.GravityRestartRemainingSeconds, restored.GravityRestartRemainingSeconds);
        Assert.Equal(original.HeatDumpCooldownRemaining, restored.HeatDumpCooldownRemaining);
        Assert.Equal(original.LastDosimetryReading, restored.LastDosimetryReading);
        Assert.Equal(original.LastDosimetryTick, restored.LastDosimetryTick);
        Assert.Equal(original.NextSpawnAllowedSecond, restored.NextSpawnAllowedSecond);
        Assert.Equal(original.LastSpawnedKind, restored.LastSpawnedKind);
        Assert.Equal(original.ActiveDisasters.Count, restored.ActiveDisasters.Count);
        Assert.True(restored.ActiveDisasters.Count >= 3);

        for (int i = 0; i < original.Compartments.Count; i++)
        {
            CompartmentState a = original.Compartments[i];
            CompartmentState b = restored.Compartments[i];
            Assert.Equal(a.Kind, b.Kind);
            Assert.Equal(a.Integrity, b.Integrity);
            Assert.Equal(a.Pressure, b.Pressure);
            Assert.Equal(a.Oxygen, b.Oxygen);
            Assert.Equal(a.Temperature, b.Temperature);
            Assert.Equal(a.Radiation, b.Radiation);
            Assert.Equal(a.Fire, b.Fire);
            Assert.Equal(a.Sealed, b.Sealed);
            Assert.Equal(a.ShieldingRemainingSeconds, b.ShieldingRemainingSeconds);
        }

        for (int i = 0; i < original.ActiveDisasters.Count; i++)
        {
            DisasterInstance a = original.ActiveDisasters[i];
            DisasterInstance b = restored.ActiveDisasters[i];
            Assert.Equal(a.InstanceId, b.InstanceId);
            Assert.Equal(a.Kind, b.Kind);
            Assert.Equal(a.Severity, b.Severity);
            Assert.Equal(a.Compartment, b.Compartment);
            Assert.Equal(a.Source, b.Source);
            Assert.Equal(a.Phase, b.Phase);
            Assert.Equal(a.StartedAtTick, b.StartedAtTick);
            Assert.Equal(a.StartedAtSecond, b.StartedAtSecond);
            Assert.Equal(a.TelegraphRemainingSeconds, b.TelegraphRemainingSeconds);
            Assert.Equal(a.ElapsedSeconds, b.ElapsedSeconds);
            Assert.Equal(a.ContainmentProgress, b.ContainmentProgress);
            Assert.Equal(a.EscalationStage, b.EscalationStage);
            Assert.Equal(a.ChainFired, b.ChainFired);
            Assert.Equal(a.Announced, b.Announced);
            Assert.Equal(a.ImpactTimerSeconds, b.ImpactTimerSeconds);
            Assert.Equal(a.ImpactIndex, b.ImpactIndex);
        }

        // Продолжение совпадает: те же команды/шаги → те же события и JSON.
        for (int step = 0; step < 40; step++)
        {
            IReadOnlyList<CrewCommand>? commands = step switch
            {
                0 => new[] { CrewCommand.WeldBreach(ShipCompartmentKind.Hold) },
                2 => new[] { CrewCommand.Extinguish(ShipCompartmentKind.Quarters) },
                4 => new[] { CrewCommand.RestartGravity() },
                8 => new[] { CrewCommand.Seal(ShipCompartmentKind.Airlock) },
                15 => new[] { CrewCommand.DumpHeat() },
                _ => null,
            };
            DisasterStepResult first = DisasterSystem.Step(original, commands, 0.5, Context);
            DisasterStepResult second = DisasterSystem.Step(restored, commands, 0.5, Context);
            Assert.Equal(Signature(first), Signature(second));
            Assert.Equal(DisasterSystem.ToJson(original), DisasterSystem.ToJson(restored));
        }
    }

    [Fact]
    public void Json_CamelCaseAndInvariantCulture_AreIndependentOfCurrentCulture()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            DisasterSaveState save = DisasterSystem.CaptureSave(CreateRichState());
            save.ReactorHeat = 12.5;
            save.ElapsedSeconds = 3.25;

            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            string invariantJson = DisasterSaveState.ToJson(save);
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            string ruJson = DisasterSaveState.ToJson(save);
            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            string enJson = DisasterSaveState.ToJson(save);

            Assert.Equal(invariantJson, ruJson);
            Assert.Equal(invariantJson, enJson);
            Assert.Contains("\"reactorHeat\":12.5", ruJson);
            Assert.Contains("\"elapsedSeconds\":3.25", ruJson);
            Assert.Contains("\"schemaVersion\":1", ruJson);
            Assert.DoesNotContain("\"ReactorHeat\"", ruJson);
            Assert.DoesNotContain("\"reactorHeat\":12,5", ruJson);
            Assert.DoesNotContain("\"elapsedSeconds\":3,25", ruJson);

            DisasterSaveState parsed = DisasterSaveState.FromJson(ruJson);
            Assert.Equal(ruJson, DisasterSaveState.ToJson(parsed));
            ShipSystemsState restored = DisasterSystem.Restore(parsed, ValidConfig);
            Assert.Equal(invariantJson, DisasterSystem.ToJson(restored));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Json_RoundTripWithRestoredTelegraphingAndMeteorState()
    {
        var config = new DisasterConfig
        {
            MaxActiveDisasters = 4,
            MinGapBetweenDisastersSeconds = 0.0,
            MeteorBreachChancePermille = 0,
        }.Normalize();
        DisasterContext ctx = DisasterContext.Create(Seed, 1, 0.0);
        ShipSystemsState state = DisasterSystem.CreateState(config);
        DisasterSystem.Trigger(state, DisasterKind.MeteorBarrage, DisasterSeverity.Severe, ShipCompartmentKind.Hold);
        DisasterSystem.Trigger(state, DisasterKind.Fire, DisasterSeverity.Minor, ShipCompartmentKind.Bridge);
        DisasterSystem.Step(state, null, 5.0, ctx);
        Assert.All(state.ActiveDisasters, d => Assert.Equal(DisasterPhase.Telegraphing, d.Phase));
        Assert.All(state.ActiveDisasters, d => Assert.True(d.Announced));

        string json = DisasterSystem.ToJson(state);
        ShipSystemsState restored = DisasterSystem.ReadJson(json, config);
        Assert.Equal(json, DisasterSystem.ToJson(restored));
        bool sawMeteorActive = false;
        bool sawImpact = false;
        for (int i = 0; i < 24; i++)
        {
            DisasterStepResult a = DisasterSystem.Step(state, null, 0.5, ctx);
            DisasterStepResult b = DisasterSystem.Step(restored, null, 0.5, ctx);
            Assert.Equal(Signature(a), Signature(b));
            Assert.Equal(DisasterSystem.ToJson(state), DisasterSystem.ToJson(restored));
            sawMeteorActive |= a.HasEvent(DisasterEventKind.Started, "started." + DisasterCatalog.MeteorBarrageId);
            sawImpact |= a.HasEvent(DisasterEventKind.MeteorImpact, "meteor.impact");
        }

        Assert.True(sawMeteorActive);
        Assert.True(sawImpact);
        Assert.Contains(state.ActiveDisasters, d => d.Kind == DisasterKind.MeteorBarrage && d.Phase == DisasterPhase.Active && d.ImpactIndex >= 1);
    }

    [Fact]
    public void Json_InvalidInput_ThrowsInvalidDataOrReturnsFalse()
    {
        Assert.Throws<ArgumentNullException>(() => DisasterSaveState.FromJson(null!));
        Assert.Throws<ArgumentNullException>(() => DisasterSystem.ReadJson(null!, ValidConfig));
        Assert.Throws<ArgumentNullException>(() => DisasterSystem.ToJson(null!));
        Assert.Throws<ArgumentNullException>(() => DisasterSystem.WriteState(null!));
        Assert.Throws<ArgumentNullException>(() => DisasterSystem.CaptureSave(null!));
        Assert.Throws<ArgumentNullException>(() => DisasterSystem.Restore(null!, ValidConfig));

        string[] broken =
        {
            string.Empty,
            "   ",
            "{not-json",
            "null",
            "[]",
            "\"string\"",
            "{\"schemaVersion\":\"not-a-number\"}",
            "{\"reactorHeat\":NaN}",
            "{\"schemaVersion\":1,\"compartments\":null,\"activeDisasters\":[],\"cooldowns\":[]}",
            "{}",
        };
        foreach (string json in broken)
        {
            Assert.Throws<InvalidDataException>(() => DisasterSystem.ReadJson(json, ValidConfig));
            Assert.False(DisasterSystem.TryReadJson(json, out ShipSystemsState? state, ValidConfig));
            Assert.Null(state);
        }

        Assert.Throws<InvalidDataException>(() => DisasterSaveState.FromJson("{not-json"));
        Assert.False(DisasterSaveState.TryFromJson("{not-json", out DisasterSaveState? parsed));
        Assert.Null(parsed);
        Assert.False(DisasterSaveState.TryFromJson(null, out _));
        Assert.False(DisasterSystem.TryReadJson(null, out _));
        Assert.False(DisasterSystem.TryReadJson("   ", out _));

        string valid = DisasterSystem.ToJson(CreateRichState());
        Assert.True(DisasterSaveState.TryFromJson(valid, out DisasterSaveState? ok));
        Assert.NotNull(ok);
        Assert.True(DisasterSystem.TryReadJson(valid, out ShipSystemsState? restored, ValidConfig));
        Assert.NotNull(restored);
        Assert.Equal(valid, DisasterSystem.ToJson(restored!));
    }

    [Fact]
    public void Restore_VersionsMustMatchConfig()
    {
        var customConfig = new DisasterConfig
        {
            ContentVersion = 3,
            RulesetVersion = 4,
            MaxActiveDisasters = 4,
            MinGapBetweenDisastersSeconds = 0.0,
            MeteorBreachChancePermille = 0,
        }.Normalize();
        ShipSystemsState state = CreateRichState(customConfig);
        string json = DisasterSystem.ToJson(state);
        Assert.Contains("\"contentVersion\":3", json);
        Assert.Contains("\"rulesetVersion\":4", json);
        ShipSystemsState restored = DisasterSystem.ReadJson(json, customConfig);
        Assert.Equal(json, DisasterSystem.ToJson(restored));
        Assert.Throws<InvalidDataException>(() => DisasterSystem.ReadJson(json, ValidConfig));

        DisasterSaveState save = DisasterSystem.CaptureSave(state);
        save.SchemaVersion = 2;
        Assert.Throws<InvalidDataException>(() => DisasterSystem.Restore(save, customConfig));

        save = DisasterSystem.CaptureSave(state);
        save.ContentVersion = 2;
        Assert.Throws<InvalidDataException>(() => DisasterSystem.Restore(save, customConfig));

        save = DisasterSystem.CaptureSave(state);
        save.RulesetVersion = 2;
        Assert.Throws<InvalidDataException>(() => DisasterSystem.Restore(save, customConfig));
    }

    [Fact]
    public void Restore_StructuralCorruption_ThrowsInvalidData()
    {
        AssertCorrupt(save => save.SchemaVersion = 0);
        AssertCorrupt(save => save.ContentVersion = 99);
        AssertCorrupt(save => save.RulesetVersion = 99);
        AssertCorrupt(save => save.Status = (ShipStatus)99);
        AssertCorrupt(save => save.LastSpawnedKind = (DisasterKind)99);
        AssertCorrupt(save => save.Compartments = null);
        AssertCorrupt(save => save.ActiveDisasters = null);
        AssertCorrupt(save => save.Cooldowns = null);
        AssertCorrupt(save => save.Compartments!.Clear());
        AssertCorrupt(save => save.Compartments!.RemoveAt(0));
        AssertCorrupt(save => save.Compartments![1] = save.Compartments[0]);
        AssertCorrupt(save => save.Compartments![0] = null!);
        AssertCorrupt(save => save.Compartments![0].Kind = (ShipCompartmentKind)99);
        AssertCorrupt(save => save.ActiveDisasters!.Add(save.ActiveDisasters[0]));
        AssertCorrupt(save => save.ActiveDisasters![0] = null!);
        AssertCorrupt(save => save.ActiveDisasters![0].InstanceId = 0);
        AssertCorrupt(save => save.ActiveDisasters![0].InstanceId = -5);
        AssertCorrupt(save => save.ActiveDisasters![0].Kind = (DisasterKind)99);
        AssertCorrupt(save => save.ActiveDisasters![0].Severity = (DisasterSeverity)99);
        AssertCorrupt(save => save.ActiveDisasters![0].Compartment = (ShipCompartmentKind)99);
        AssertCorrupt(save => save.ActiveDisasters![0].Phase = (DisasterPhase)99);
        AssertCorrupt(save => save.ActiveDisasters![0].Source = (DisasterSource)99);
        AssertCorrupt(save =>
        {
            DisasterSaveState.DisasterInstanceSaveData item = save.ActiveDisasters![0];
            item.Kind = DisasterKind.ReactorOverheat;
            item.Compartment = ShipCompartmentKind.Hold;
        });
        AssertCorrupt(save =>
        {
            DisasterSaveState.DisasterInstanceSaveData first = save.ActiveDisasters![0];
            DisasterSaveState.DisasterInstanceSaveData second = save.ActiveDisasters![1];
            second.Kind = first.Kind;
            second.Compartment = first.Compartment;
        });
        AssertCorrupt(save => save.Cooldowns!.Add(null!));
        AssertCorrupt(save => save.Cooldowns!.Add(new DisasterSaveState.DisasterCooldownSaveData
        {
            Kind = (DisasterKind)99,
            CooldownUntilSecond = 10.0,
        }));
        AssertCorrupt(save => save.Cooldowns!.Add(new DisasterSaveState.DisasterCooldownSaveData
        {
            Kind = save.Cooldowns[0].Kind,
            CooldownUntilSecond = 10.0,
        }));
        AssertCorrupt(save => save.Compartments![0].Kind = save.Compartments[1].Kind);
        AssertCorrupt(save => save.ActiveDisasters!.Add(CloneInstance(save.ActiveDisasters![0])), new DisasterConfig
        {
            MaxActiveDisasters = 1,
            MinGapBetweenDisastersSeconds = 0.0,
            MeteorBreachChancePermille = 0,
        }.Normalize());
    }

    [Fact]
    public void Restore_ClampsOutOfRangeAndNonFiniteValues()
    {
        DisasterSaveState save = DisasterSystem.CaptureSave(CreateRichState());
        save.Tick = -10;
        save.ElapsedSeconds = -5.0;
        save.NextInstanceId = 0;
        save.SpawnCount = -7;
        save.ResolvedCount = 999;
        save.EvacuationsOrdered = -3;
        save.NextSpawnAllowedSecond = -1.0;
        save.ReactorHeat = 999.0;
        save.ReactorPower = 150.0;
        save.ReactorScrammed = false;
        save.GravityLevel = 200.0;
        save.GravityRestartRemainingSeconds = -5.0;
        save.HeatDumpCooldownRemaining = double.NaN;
        save.LastDosimetryReading = -4.0;
        save.LastDosimetryTick = -99;

        foreach (DisasterSaveState.CompartmentSaveData data in save.Compartments!)
        {
            if (data.Kind == ShipCompartmentKind.Hold)
            {
                data.Integrity = 999.0;
                data.Pressure = -10.0;
                data.Oxygen = 150.0;
                data.Temperature = -100.0;
                data.Radiation = 500.0;
                data.Fire = -1.0;
                data.ShieldingRemainingSeconds = -5.0;
            }
            else if (data.Kind == ShipCompartmentKind.Bridge)
            {
                data.Integrity = 0.0;
                data.Pressure = 50.0;
                data.Oxygen = 50.0;
                data.Fire = 20.0;
                data.Temperature = double.NaN;
                data.Radiation = double.PositiveInfinity;
            }
            else if (data.Kind == ShipCompartmentKind.Engine)
            {
                data.Integrity = double.NaN;
                data.Pressure = double.NaN;
                data.Oxygen = double.NaN;
                data.Temperature = double.PositiveInfinity;
                data.Radiation = double.NaN;
                data.Fire = double.NaN;
                data.ShieldingRemainingSeconds = double.NaN;
            }
        }

        save.ActiveDisasters![0].Phase = DisasterPhase.Telegraphing;
        foreach (DisasterSaveState.DisasterInstanceSaveData instance in save.ActiveDisasters!)
        {
            instance.ContainmentProgress = 5.0;
            instance.EscalationStage = 99;
            instance.ImpactIndex = -4;
            instance.ElapsedSeconds = -2.0;
            instance.TelegraphRemainingSeconds = 999.0;
            instance.ImpactTimerSeconds = -3.0;
            instance.StartedAtTick = -5;
            instance.StartedAtSecond = -1.0;
        }

        foreach (DisasterSaveState.DisasterCooldownSaveData cooldown in save.Cooldowns!)
        {
            cooldown.CooldownUntilSecond = -15.0;
        }

        ShipSystemsState restored = DisasterSystem.Restore(save, ValidConfig);
        Assert.Equal(0, restored.Tick);
        Assert.Equal(0.0, restored.ElapsedSeconds);
        Assert.Equal(0, restored.SpawnCount);
        Assert.Equal(0, restored.ResolvedCount);
        Assert.Equal(0, restored.EvacuationsOrdered);
        Assert.True(restored.NextInstanceId > 0);
        Assert.Equal(5, restored.NextInstanceId);
        Assert.Equal(0.0, restored.NextSpawnAllowedSecond);
        Assert.InRange(restored.ReactorHeat, 0.0, 100.0);
        Assert.InRange(restored.ReactorPower, 0.0, 100.0);
        Assert.InRange(restored.GravityLevel, 0.0, 100.0);
        Assert.Equal(0.0, restored.GravityRestartRemainingSeconds);
        Assert.Equal(0.0, restored.HeatDumpCooldownRemaining);
        Assert.Equal(0.0, restored.LastDosimetryReading);
        Assert.Equal(-1, restored.LastDosimetryTick);
        foreach (DisasterKind kind in Enum.GetValues<DisasterKind>())
        {
            Assert.Equal(0.0, restored.CooldownUntilSecond(kind));
        }

        CompartmentState hold = restored.GetCompartment(ShipCompartmentKind.Hold);
        Assert.Equal(100.0, hold.Integrity);
        Assert.Equal(0.0, hold.Pressure);
        Assert.Equal(100.0, hold.Oxygen);
        Assert.Equal(ValidConfig.TemperatureAmbient, hold.Temperature);
        Assert.Equal(100.0, hold.Radiation);
        Assert.Equal(0.0, hold.Fire);
        Assert.Equal(0.0, hold.ShieldingRemainingSeconds);

        CompartmentState bridge = restored.GetCompartment(ShipCompartmentKind.Bridge);
        Assert.True(bridge.Destroyed);
        Assert.Equal(0.0, bridge.Pressure);
        Assert.Equal(0.0, bridge.Oxygen);
        Assert.Equal(0.0, bridge.Fire);
        Assert.Equal(ValidConfig.TemperatureAmbient, bridge.Temperature);
        Assert.Equal(0.0, bridge.Radiation);

        CompartmentState engine = restored.GetCompartment(ShipCompartmentKind.Engine);
        Assert.Equal(100.0, engine.Integrity);
        Assert.Equal(100.0, engine.Pressure);
        Assert.Equal(100.0, engine.Oxygen);
        Assert.Equal(ValidConfig.TemperatureAmbient, engine.Temperature);
        Assert.Equal(0.0, engine.Radiation);
        Assert.Equal(0.0, engine.Fire);
        Assert.Equal(0.0, engine.ShieldingRemainingSeconds);

        Assert.All(restored.ActiveDisasters, instance =>
        {
            Assert.InRange(instance.ContainmentProgress, 0.0, 1.0);
            Assert.InRange(instance.EscalationStage, 0, 2);
            Assert.True(instance.ImpactIndex >= 0);
            Assert.True(instance.ElapsedSeconds >= 0.0);
            Assert.InRange(instance.TelegraphRemainingSeconds, 0.0, instance.Definition.TelegraphSeconds);
            Assert.True(instance.ImpactTimerSeconds >= 0.0);
            Assert.True(instance.StartedAtTick >= 0);
            Assert.True(instance.StartedAtSecond >= 0.0);
        });
        Assert.Equal(DisasterPhase.Telegraphing, restored.ActiveDisasters[0].Phase);
        Assert.Equal(
            restored.ActiveDisasters[0].Definition.TelegraphSeconds,
            restored.ActiveDisasters[0].TelegraphRemainingSeconds);

        // Заглушенный реактор всегда имеет нулевую мощность после санитизации.
        DisasterSaveState scramSave = DisasterSystem.CaptureSave(CreateRichState());
        scramSave.ReactorScrammed = true;
        scramSave.ReactorPower = 50.0;
        ShipSystemsState scramRestored = DisasterSystem.Restore(scramSave, ValidConfig);
        Assert.True(scramRestored.ReactorScrammed);
        Assert.Equal(0.0, scramRestored.ReactorPower);
    }

    [Fact]
    public void Restore_DerivesStatusFromRecoveredHull_AndClampsSeverity()
    {
        DisasterSaveState save = DisasterSystem.CaptureSave(CreateRichState());
        foreach (DisasterSaveState.CompartmentSaveData data in save.Compartments!)
        {
            data.Integrity = 60.0;
        }

        save.Status = ShipStatus.Operational;
        foreach (DisasterSaveState.DisasterInstanceSaveData instance in save.ActiveDisasters!)
        {
            instance.Severity = DisasterSeverity.Critical;
        }

        ShipSystemsState restored = DisasterSystem.Restore(save, ValidConfig);
        Assert.Equal(ShipStatus.Damaged, restored.Status);

        bool foundGravity = false;
        foreach (DisasterInstance instance in restored.ActiveDisasters)
        {
            Assert.True(instance.Severity <= instance.Definition.MaxSeverity);
            if (instance.Kind == DisasterKind.GravityFailure)
            {
                foundGravity = true;
                Assert.Equal(DisasterSeverity.Severe, instance.Severity);
            }
        }

        Assert.True(foundGravity);

        foreach (DisasterSaveState.CompartmentSaveData data in save.Compartments!)
        {
            data.Integrity = 10.0;
        }

        save.Status = ShipStatus.Operational;
        ShipSystemsState evacuated = DisasterSystem.Restore(save, ValidConfig);
        Assert.Equal(ShipStatus.Evacuated, evacuated.Status);
        Assert.True(evacuated.IsEvacuated);
    }

    [Fact]
    public void CaptureSave_CooldownOrderAndDeterministicJson()
    {
        ShipSystemsState state = CreateRichState();
        DisasterSaveState save = DisasterSystem.CaptureSave(state);
        Assert.NotNull(save.Cooldowns);
        int previous = -1;
        foreach (DisasterSaveState.DisasterCooldownSaveData cooldown in save.Cooldowns!)
        {
            Assert.True((int)cooldown.Kind > previous);
            previous = (int)cooldown.Kind;
            Assert.True(cooldown.CooldownUntilSecond > 0.0);
        }

        string[] jsonA = { DisasterSystem.ToJson(state), DisasterSystem.ToJson(state) };
        Assert.Equal(jsonA[0], jsonA[1]);
        DisasterSaveState jsonSave = DisasterSaveState.FromJson(jsonA[0]);
        Assert.Equal(jsonA[0], DisasterSaveState.ToJson(jsonSave));
    }

    private static DisasterSaveState CaptureValidState() => DisasterSystem.CaptureSave(CreateRichState());

    private static void AssertCorrupt(Action<DisasterSaveState> mutate, DisasterConfig? config = null)
    {
        DisasterSaveState save = CaptureValidState();
        mutate(save);
        Assert.Throws<InvalidDataException>(() => DisasterSystem.Restore(save, config ?? ValidConfig));
    }

    private static ShipSystemsState CreateRichState(DisasterConfig? config = null)
    {
        DisasterConfig cfg = config ?? ValidConfig;
        ShipSystemsState state = DisasterSystem.CreateState(cfg);
        DisasterSystem.Step(
            state,
            new[] { CrewCommand.Seal(ShipCompartmentKind.Airlock), CrewCommand.Dosimetry(ShipCompartmentKind.Quarters) },
            0.5,
            Context);
        DisasterSystem.Trigger(state, DisasterKind.Fire, DisasterSeverity.Critical, ShipCompartmentKind.Quarters);
        DisasterSystem.Trigger(state, DisasterKind.HullBreach, DisasterSeverity.Moderate, ShipCompartmentKind.Hold);
        DisasterSystem.Trigger(state, DisasterKind.GravityFailure, DisasterSeverity.Moderate, ShipCompartmentKind.Bridge);
        Advance(state, 11.0, 0.5);
        Advance(state, 0.5, 0.5, new[] { CrewCommand.WeldBreach(ShipCompartmentKind.Hold) });
        Advance(state, 0.5, 0.5, new[] { CrewCommand.WeldBreach(ShipCompartmentKind.Hold) });
        DisasterSystem.Step(state, new[] { CrewCommand.DumpHeat() }, 0.0, Context);
        return state;
    }

    private static void Advance(ShipSystemsState state, double seconds, double dt, IReadOnlyList<CrewCommand>? commands = null)
    {
        int steps = (int)Math.Ceiling((seconds / dt) - 1e-9);
        for (int i = 0; i < steps; i++)
        {
            DisasterSystem.Step(state, commands, dt, Context);
        }
    }

    private static DisasterSaveState.DisasterInstanceSaveData CloneInstance(DisasterSaveState.DisasterInstanceSaveData source)
    {
        return new DisasterSaveState.DisasterInstanceSaveData
        {
            InstanceId = source.InstanceId,
            Kind = source.Kind,
            Severity = source.Severity,
            Compartment = source.Compartment,
            Source = source.Source,
            Phase = source.Phase,
            StartedAtTick = source.StartedAtTick,
            StartedAtSecond = source.StartedAtSecond,
            TelegraphRemainingSeconds = source.TelegraphRemainingSeconds,
            ElapsedSeconds = source.ElapsedSeconds,
            ContainmentProgress = source.ContainmentProgress,
            EscalationStage = source.EscalationStage,
            ChainFired = source.ChainFired,
            Announced = source.Announced,
            ImpactTimerSeconds = source.ImpactTimerSeconds,
            ImpactIndex = source.ImpactIndex,
        };
    }

    private static string Signature(DisasterStepResult result)
    {
        var builder = new StringBuilder();
        builder.Append(result.Tick.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(result.Status)
            .Append('|').Append(result.ElapsedSeconds.ToString("R", CultureInfo.InvariantCulture))
            .Append('|').Append(result.ActiveDisasterCount);
        foreach (DisasterCommandResult command in result.CommandResults)
        {
            builder.Append("|C:").Append(command.Action).Append(':').Append(command.Accepted ? '1' : '0').Append(':').Append(command.Reason);
        }

        foreach (DisasterEvent ev in result.Events)
        {
            builder.Append("|E:").Append(ev.Kind).Append(':').Append(ev.Code).Append(':')
                .Append(ev.InstanceId).Append(':').Append(ev.Compartment).Append(':')
                .Append(ev.Value.ToString("R", CultureInfo.InvariantCulture));
        }

        foreach (DisasterNotification note in result.Notifications)
        {
            builder.Append("|N:").Append(note.Code).Append(':').Append(note.Level);
        }

        foreach (DisasterAlarm alarm in result.Alarms)
        {
            builder.Append("|A:").Append(alarm.Code).Append(':').Append(alarm.Level).Append(':')
                .Append(alarm.Value.ToString("R", CultureInfo.InvariantCulture));
        }

        return builder.ToString();
    }
}
