using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using DarkSpace.Core.Disasters;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты детерминированной симуляции бедствий «Течи»: эффекты всех типов, распространение,
/// затухание, действия экипажа и отказы, цепочки, лимиты и инварианты.
/// </summary>
public sealed class DisastersSimulationTests
{
    private const ulong Seed = 0xC0FFEE1234UL;
    private static readonly DisasterContext Context = DisasterContext.Create(Seed, 1, 0.0);

    [Fact]
    public void Simulation_TwoRunsWithSameSeedAndCommands_AreIdentical()
    {
        var config = new DisasterConfig
        {
            MaxActiveDisasters = 4,
            MinGapBetweenDisastersSeconds = 0.0,
            MeteorBreachChancePermille = 0,
        }.Normalize();
        DisasterContext ctx = DisasterContext.Create(Seed, 2, 0.6);
        string transcriptA = RunScenario(config, ctx);
        string transcriptB = RunScenario(config, ctx);
        Assert.Equal(transcriptA, transcriptB);
        Assert.False(string.IsNullOrWhiteSpace(transcriptA));
    }

    [Fact]
    public void Simulation_DifferentSeed_ChangesTranscript()
    {
        var config = new DisasterConfig
        {
            MaxActiveDisasters = 4,
            MinGapBetweenDisastersSeconds = 0.0,
            MeteorBreachChancePermille = 1000,
        }.Normalize();
        string a = RunScenario(config, DisasterContext.Create(Seed, 2, 0.6));
        string b = RunScenario(config, DisasterContext.Create(Seed + 1UL, 2, 0.6));
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Step_ValidatesArgumentsAndNormalizesContext()
    {
        ShipSystemsState state = DisasterSystem.CreateState();
        Assert.Throws<ArgumentNullException>(() => DisasterSystem.Step(null!, null, 0.5, Context));
        Assert.Throws<ArgumentOutOfRangeException>(() => DisasterSystem.Step(state, null, -0.1, Context));
        Assert.Throws<ArgumentOutOfRangeException>(() => DisasterSystem.Step(state, null, double.NaN, Context));
        Assert.Throws<ArgumentOutOfRangeException>(() => DisasterSystem.Step(state, null, double.PositiveInfinity, Context));

        DisasterStepResult zero = DisasterSystem.Step(state, null, 0.0, new DisasterContext
        {
            WorldSeed = Seed,
            RunIndex = -5,
            EngineLoad = double.NaN,
        });
        Assert.Equal(0, zero.Tick);
        Assert.Equal(1, state.Tick);
        Assert.Equal(0.0, state.ElapsedSeconds);
        Assert.Equal(ShipStatus.Operational, zero.Status);
        Assert.Empty(zero.Alarms);

        DisasterStepResult withNullCommand = DisasterSystem.Step(
            state,
            new CrewCommand[] { null! },
            0.1,
            Context);
        Assert.Single(withNullCommand.CommandResults);
        Assert.False(withNullCommand.CommandResults[0].Accepted);
        Assert.Equal(DisasterActionFailReason.UnknownAction, withNullCommand.CommandResults[0].Reason);
        Assert.True(withNullCommand.HasEvent(DisasterEventKind.ActionRejected, "unknown-action"));
    }

    [Fact]
    public void Overheat_TelegraphActiveEscalationAndCrewRecovery()
    {
        ShipSystemsState state = DisasterSystem.CreateState();
        DisasterInstance instance = DisasterSystem.Trigger(
            state,
            DisasterKind.ReactorOverheat,
            DisasterSeverity.Moderate,
            ShipCompartmentKind.Reactor);
        Assert.Equal(DisasterCategory.Thermal, instance.Category);
        Assert.True(instance.IsTelegraphing);
        Assert.Equal(8.0, instance.TelegraphRemainingSeconds);

        DisasterContext ctx = DisasterContext.Create(Seed, 0, 1.0);
        List<DisasterStepResult> telegraph = Advance(state, 8.0, 0.5, ctx);
        Assert.True(telegraph[0].HasEvent(DisasterEventKind.Telegraph, "telegraph"));
        Assert.Contains(telegraph, r => r.HasEvent(DisasterEventKind.Started, "started." + DisasterCatalog.ReactorOverheatId));
        Assert.True(instance.IsActive);
        double heatAfterStart = state.ReactorHeat;
        double tempAfterStart = state.GetCompartment(ShipCompartmentKind.Reactor).Temperature;
        Assert.True(heatAfterStart > 20.0);

        List<DisasterStepResult> active = Advance(state, 10.0, 0.5, ctx);
        Assert.Contains(active, r => r.HasEvent(DisasterEventKind.Escalated, DisasterCatalog.ReactorOverheatId + ".warning"));
        Assert.True(state.ReactorHeat > heatAfterStart);
        Assert.True(state.GetCompartment(ShipCompartmentKind.Reactor).Temperature > tempAfterStart);
        Assert.Contains(active[^1].Alarms, a => a.Code == "reactor.heat");
        Assert.Contains(active, r => r.Notifications.Count > 0);

        double beforeDump = state.ReactorHeat;
        DisasterStepResult dump = DisasterSystem.Step(state, new[] { CrewCommand.DumpHeat() }, 0.5, ctx);
        Assert.True(dump.CommandResults[0].Accepted);
        Assert.Equal("dump-heat", dump.CommandResults[0].Code);
        Assert.True(dump.HasEvent(DisasterEventKind.HeatDumped, "heat.dumped"));
        Assert.True(state.ReactorHeat < beforeDump);
        Assert.Equal(state.Config.HeatDumpCooldownSeconds, state.HeatDumpCooldownRemaining);

        DisasterStepResult scram = DisasterSystem.Step(state, new[] { CrewCommand.Scram() }, 0.5, ctx);
        Assert.True(scram.CommandResults[0].Accepted);
        Assert.True(scram.HasEvent(DisasterEventKind.ReactorScrammed, "reactor.scrammed"));
        Assert.True(state.ReactorScrammed);
        Assert.Equal(0.0, state.ReactorPower);

        // При заглушенном реакторе сброс тепла недоступен (нет энергии).
        Advance(state, 5.0, 0.5, ctx);
        DisasterStepResult noPowerDump = DisasterSystem.Step(state, new[] { CrewCommand.DumpHeat() }, 0.5, ctx);
        Assert.False(noPowerDump.CommandResults[0].Accepted);
        Assert.Equal(DisasterActionFailReason.NoPower, noPowerDump.CommandResults[0].Reason);

        if (state.ReactorHeat > state.Config.ReactorRestartMaxHeat)
        {
            DisasterStepResult tooHot = DisasterSystem.Step(state, new[] { CrewCommand.RestartReactor() }, 0.5, ctx);
            Assert.False(tooHot.CommandResults[0].Accepted);
            Assert.Equal(DisasterActionFailReason.ReactorTooHot, tooHot.CommandResults[0].Reason);
        }

        Advance(state, 30.0, 0.5, ctx);
        Assert.True(state.ReactorHeat <= state.Config.ReactorRestartMaxHeat + 1e-6);
        Assert.DoesNotContain(state.ActiveDisasters, d => d.Kind == DisasterKind.ReactorOverheat);
        Assert.True(state.ResolvedCount >= 1);

        DisasterStepResult restart = DisasterSystem.Step(state, new[] { CrewCommand.RestartReactor() }, 0.5, ctx);
        Assert.True(restart.CommandResults[0].Accepted);
        Assert.True(restart.HasEvent(DisasterEventKind.ReactorRestarted, "reactor.restarted"));
        Assert.False(state.ReactorScrammed);
        Assert.Equal(100.0, state.ReactorPower);
    }

    [Fact]
    public void Overheat_ReachingMaximum_AutoScramsFailForwardWithoutDeath()
    {
        ShipSystemsState state = DisasterSystem.CreateState();
        DisasterInstance instance = DisasterSystem.Trigger(
            state,
            DisasterKind.ReactorOverheat,
            DisasterSeverity.Critical,
            ShipCompartmentKind.Reactor);
        DisasterContext ctx = DisasterContext.Create(Seed, 0, 1.0);

        DisasterStepResult? autoScram = null;
        for (int i = 0; i < 80 && autoScram is null; i++)
        {
            DisasterStepResult result = DisasterSystem.Step(state, null, 0.5, ctx);
            if (result.HasEvent(DisasterEventKind.ReactorAutoScram, "reactor.auto_scram"))
            {
                autoScram = result;
            }
        }

        Assert.NotNull(autoScram);
        Assert.True(state.ReactorScrammed);
        Assert.Equal(0.0, state.ReactorPower);
        Assert.True(state.ReactorHeat <= state.Config.AutoScramResetHeat + 1e-6);
        Assert.Equal(100.0 - state.Config.AutoScramDamage, state.GetCompartment(ShipCompartmentKind.Reactor).Integrity, 3);
        Assert.Equal(ShipStatus.Operational, state.Status);
        Assert.Contains(autoScram!.Notifications, n => n.Code == "reactor.auto_scram");

        // Защита не убивает корабль: после остывания реактор можно запустить.
        Advance(state, 30.0, 0.5, ctx);
        Assert.DoesNotContain(state.ActiveDisasters, d => d.Kind == DisasterKind.ReactorOverheat);
        DisasterStepResult restart = DisasterSystem.Step(state, new[] { CrewCommand.RestartReactor() }, 0.5, ctx);
        Assert.True(restart.CommandResults[0].Accepted);
        Assert.False(state.ReactorScrammed);
        _ = instance;
    }

    [Fact]
    public void HullBreach_DrainsPressureOxygenAndSpreadsToNeighbors_UnlessSealed()
    {
        DisasterContext ctx = DisasterContext.Create(Seed, 0, 0.0);
        ShipSystemsState state = DisasterSystem.CreateState();
        DisasterSystem.Trigger(state, DisasterKind.HullBreach, DisasterSeverity.Moderate, ShipCompartmentKind.Hold);
        Advance(state, 10.0, 0.5, ctx);
        Assert.True(state.ActiveDisasters[0].IsActive);

        CompartmentState hold = state.GetCompartment(ShipCompartmentKind.Hold);
        CompartmentState airlock = state.GetCompartment(ShipCompartmentKind.Airlock);
        double holdPressure = hold.Pressure;
        double holdOxygen = hold.Oxygen;
        double holdIntegrity = hold.Integrity;
        double airlockPressure = airlock.Pressure;
        double airlockOxygen = airlock.Oxygen;

        Advance(state, 2.0, 0.5, ctx);
        Assert.True(hold.Pressure < holdPressure - 10.0);
        Assert.True(hold.Oxygen < holdOxygen - 8.0);
        Assert.True(hold.Integrity < holdIntegrity);
        Assert.True(airlock.Pressure < airlockPressure);
        Assert.True(airlock.Oxygen < airlockOxygen);

        Advance(state, 4.0, 0.5, ctx);
        DisasterStepResult alarms = DisasterSystem.Step(state, null, 0.5, ctx);
        Assert.Contains(alarms.Alarms, a => a.Code == "hold.pressure");
        Assert.Contains(alarms.Alarms, a => a.Code == "hold.oxygen");

        // Перекрытый соседний отсек изолирован от утечки.
        ShipSystemsState sealedState = DisasterSystem.CreateState();
        DisasterSystem.Step(sealedState, new[] { CrewCommand.Seal(ShipCompartmentKind.Airlock) }, 0.0, ctx);
        DisasterSystem.Trigger(sealedState, DisasterKind.HullBreach, DisasterSeverity.Moderate, ShipCompartmentKind.Hold);
        Advance(sealedState, 10.0, 0.5, ctx);
        Advance(sealedState, 2.0, 0.5, ctx);
        Assert.True(sealedState.GetCompartment(ShipCompartmentKind.Airlock).Sealed);
        Assert.Equal(100.0, sealedState.GetCompartment(ShipCompartmentKind.Airlock).Pressure);
        Assert.Equal(100.0, sealedState.GetCompartment(ShipCompartmentKind.Airlock).Oxygen);
        Assert.True(sealedState.GetCompartment(ShipCompartmentKind.Hold).Pressure < 90.0);
    }

    [Fact]
    public void HullBreach_WeldResolvesAndPressureRecovers_ChainToOxygenFiresOnce()
    {
        DisasterContext ctx = DisasterContext.Create(Seed, 0, 0.0);
        ShipSystemsState state = DisasterSystem.CreateState();
        DisasterInstance breach = DisasterSystem.Trigger(
            state,
            DisasterKind.HullBreach,
            DisasterSeverity.Moderate,
            ShipCompartmentKind.Hold);
        Advance(state, 10.0, 0.5, ctx);
        Advance(state, 3.0, 0.5, ctx);
        CompartmentState hold = state.GetCompartment(ShipCompartmentKind.Hold);
        double pressureBeforeWeld = hold.Pressure;

        bool resolved = false;
        for (int i = 0; i < 8 && !resolved; i++)
        {
            DisasterStepResult r = DisasterSystem.Step(
                state,
                new[] { CrewCommand.WeldBreach(ShipCompartmentKind.Hold) },
                0.5,
                ctx);
            Assert.True(r.CommandResults[0].Accepted);
            if (r.HasEvent(DisasterEventKind.Resolved, "resolved.sealed"))
            {
                resolved = true;
            }
        }

        Assert.True(resolved);
        Assert.DoesNotContain(state.ActiveDisasters, d => d.Kind == DisasterKind.HullBreach);
        Assert.Equal(1.0, breach.ContainmentProgress);
        Assert.True(hold.Pressure < pressureBeforeWeld + 0.01);

        double pressureAfterSeal = hold.Pressure;
        Advance(state, 4.0, 0.5, ctx);
        Assert.True(hold.Pressure > pressureAfterSeal + 8.0);
        Assert.True(hold.Oxygen > 0.0);

        // Цепочка «пробоина → кислородное голодание» срабатывает один раз.
        ShipSystemsState chainState = DisasterSystem.CreateState();
        DisasterSystem.Trigger(chainState, DisasterKind.HullBreach, DisasterSeverity.Moderate, ShipCompartmentKind.Hold);
        int chainEvents = 0;
        int chainNotifications = 0;
        for (int i = 0; i < 120; i++)
        {
            DisasterStepResult r = DisasterSystem.Step(chainState, null, 0.5, ctx);
            if (r.HasEvent(DisasterEventKind.ChainTriggered, "hull_breach.oxygen_depletion"))
            {
                chainEvents++;
            }

            chainNotifications += CountNotifications(r, "chain.breach_oxygen");
        }

        Assert.Equal(1, chainEvents);
        Assert.Equal(1, chainNotifications);
        Assert.True(chainState.GetCompartment(ShipCompartmentKind.Hold).Oxygen <= chainState.Config.OxygenChainThreshold + 1e-6);
    }

    [Fact]
    public void GravityFailure_DisablesGravity_AndRestartsAfterCountdown()
    {
        DisasterContext ctx = DisasterContext.Create(Seed, 0, 0.0);
        ShipSystemsState state = DisasterSystem.CreateState();
        DisasterInstance gravity = DisasterSystem.Trigger(
            state,
            DisasterKind.GravityFailure,
            DisasterSeverity.Moderate,
            ShipCompartmentKind.Bridge);
        Assert.Equal(DisasterCategory.Gravity, gravity.Category);
        Advance(state, 7.0, 0.5, ctx);
        Assert.True(gravity.IsActive);
        Assert.Equal(0.0, state.GravityLevel);

        DisasterStepResult alarmResult = DisasterSystem.Step(state, null, 0.5, ctx);
        Assert.Contains(alarmResult.Alarms, a => a.Code == "disaster." + DisasterCatalog.GravityFailureId && a.Level == DisasterAlarmLevel.Critical);

        DisasterStepResult restart = DisasterSystem.Step(state, new[] { CrewCommand.RestartGravity() }, 0.5, ctx);
        Assert.True(restart.CommandResults[0].Accepted);
        Assert.True(restart.HasEvent(DisasterEventKind.GravityRestartStarted, "gravity.restart_started"));
        Assert.True(state.GravityRestartRemainingSeconds > 0.0);

        DisasterStepResult again = DisasterSystem.Step(state, new[] { CrewCommand.RestartGravity() }, 0.5, ctx);
        Assert.False(again.CommandResults[0].Accepted);
        Assert.Equal(DisasterActionFailReason.AlreadyInProgress, again.CommandResults[0].Reason);

        bool restored = false;
        for (int i = 0; i < 12 && !restored; i++)
        {
            DisasterStepResult r = DisasterSystem.Step(state, null, 0.5, ctx);
            if (r.HasEvent(DisasterEventKind.GravityRestored, "gravity.restored"))
            {
                restored = true;
            }
        }

        Assert.True(restored);
        Assert.Equal(100.0, state.GravityLevel);
        Assert.DoesNotContain(state.ActiveDisasters, d => d.Kind == DisasterKind.GravityFailure);
    }

    [Fact]
    public void Fire_BurnsConsumesOxygenAndExtinguishes_WithSpreadAndSealing()
    {
        DisasterContext ctx = DisasterContext.Create(Seed, 0, 0.0);
        ShipSystemsState state = DisasterSystem.CreateState();
        DisasterInstance fire = DisasterSystem.Trigger(
            state,
            DisasterKind.Fire,
            DisasterSeverity.Moderate,
            ShipCompartmentKind.Quarters);
        Advance(state, 8.0, 0.5, ctx);
        Assert.True(fire.IsActive);
        CompartmentState quarters = state.GetCompartment(ShipCompartmentKind.Quarters);
        Assert.Equal(18.0, quarters.Fire, 6);

        double oxygen = quarters.Oxygen;
        double integrity = quarters.Integrity;
        double temperature = quarters.Temperature;
        Advance(state, 2.0, 0.5, ctx);
        Assert.True(quarters.Oxygen < oxygen);
        Assert.True(quarters.Integrity < integrity);
        Assert.True(quarters.Temperature > temperature);

        bool extinguished = false;
        for (int i = 0; i < 20 && !extinguished; i++)
        {
            DisasterStepResult r = DisasterSystem.Step(
                state,
                new[] { CrewCommand.Extinguish(ShipCompartmentKind.Quarters) },
                0.1,
                ctx);
            Assert.True(r.CommandResults[0].Accepted);
            if (r.HasEvent(DisasterEventKind.Resolved, "resolved.extinguished"))
            {
                extinguished = true;
            }
        }

        Assert.True(extinguished);
        Assert.Equal(0.0, quarters.Fire);
        Assert.DoesNotContain(state.ActiveDisasters, d => d.Kind == DisasterKind.Fire);

        double hotTemp = quarters.Temperature;
        Advance(state, 5.0, 0.5, ctx);
        Assert.True(quarters.Temperature < hotTemp);

        // Критический пожар распространяется на соседние незагерметизированные отсеки.
        ShipSystemsState spreadState = DisasterSystem.CreateState(new DisasterConfig
        {
            MaxActiveDisasters = 4,
        }.Normalize());
        DisasterSystem.Step(spreadState, new[] { CrewCommand.Seal(ShipCompartmentKind.Bridge) }, 0.0, ctx);
        DisasterSystem.Trigger(spreadState, DisasterKind.Fire, DisasterSeverity.Critical, ShipCompartmentKind.Quarters);
        List<DisasterStepResult> spreadResults = Advance(spreadState, 8.0, 0.5, ctx);
        spreadResults.AddRange(Advance(spreadState, 1.0, 0.5, ctx));
        Assert.Contains(spreadResults, r => r.HasEvent(DisasterEventKind.Spread, "fire.spread"));
        Assert.Equal(0.0, spreadState.GetCompartment(ShipCompartmentKind.Bridge).Fire);
        Assert.True(spreadState.GetCompartment(ShipCompartmentKind.Airlock).Fire > 0.0);
        Assert.Contains(spreadState.ActiveDisasters, d => d.Kind == DisasterKind.Fire && d.Compartment == ShipCompartmentKind.Airlock);

        // При лимите активных пожар всё равно перекидывается, но новый экземпляр не создаётся.
        ShipSystemsState limitedState = DisasterSystem.CreateState(new DisasterConfig
        {
            MaxActiveDisasters = 1,
        }.Normalize());
        DisasterSystem.Trigger(limitedState, DisasterKind.Fire, DisasterSeverity.Critical, ShipCompartmentKind.Quarters);
        List<DisasterStepResult> limited = Advance(limitedState, 8.0, 0.5, ctx);
        limited.AddRange(Advance(limitedState, 1.0, 0.5, ctx));
        Assert.Contains(limited, r => r.HasEvent(DisasterEventKind.Spread, "fire.spread"));
        Assert.Single(limitedState.ActiveDisasters);
        Assert.True(limitedState.GetCompartment(ShipCompartmentKind.Airlock).Fire > 0.0);
    }

    [Fact]
    public void MeteorBarrage_ImpactsDeterministically_AndCanChainBreachOrBeBlocked()
    {
        DisasterContext ctx = DisasterContext.Create(Seed, 0, 0.0);

        string RunOnce(double chance)
        {
            var c = new DisasterConfig
            {
                MaxActiveDisasters = 3,
                MeteorBreachChancePermille = (int)chance,
            }.Normalize();
            ShipSystemsState state = DisasterSystem.CreateState(c);
            DisasterSystem.Trigger(state, DisasterKind.MeteorBarrage, DisasterSeverity.Moderate, ShipCompartmentKind.Hold);
            Advance(state, 12.0, 0.5, ctx);
            Assert.True(state.ActiveDisasters[0].IsActive);
            double totalBefore = 0.0;
            foreach (CompartmentState comp in state.Compartments)
            {
                totalBefore += comp.Integrity;
            }

            var impacts = new List<string>();
            bool resolved = false;
            for (int i = 0; i < 40 && !resolved; i++)
            {
                DisasterStepResult r = DisasterSystem.Step(state, null, 0.5, ctx);
                foreach (DisasterEvent e in r.Events)
                {
                    if (e.Kind == DisasterEventKind.MeteorImpact)
                    {
                        impacts.Add(e.Compartment + ":" + e.Value.ToString("0.###", CultureInfo.InvariantCulture));
                    }
                }

                resolved = r.HasEvent(DisasterEventKind.Resolved, "resolved.passed");
            }

            double totalAfter = 0.0;
            foreach (CompartmentState comp in state.Compartments)
            {
                totalAfter += comp.Integrity;
            }

            Assert.True(resolved);
            Assert.DoesNotContain(state.ActiveDisasters, d => d.Kind == DisasterKind.MeteorBarrage);
            if (chance == 0.0)
            {
                Assert.Equal(4, impacts.Count);
                Assert.True(totalBefore - totalAfter > 0.0);
            }

            foreach (CompartmentState comp in state.Compartments)
            {
                Assert.InRange(comp.Integrity, 0.0, 100.0);
            }

            return string.Join("|", impacts);
        }

        string first = RunOnce(0);
        string second = RunOnce(0);
        Assert.Equal(first, second);
        Assert.False(string.IsNullOrEmpty(first));
        Assert.NotEmpty(RunOnce(1000));

        // Проверяем именно событие цепочки и лимит активных.
        ShipSystemsState chainState = DisasterSystem.CreateState(new DisasterConfig
        {
            MaxActiveDisasters = 3,
            MeteorBreachChancePermille = 1000,
        }.Normalize());
        DisasterSystem.Trigger(chainState, DisasterKind.MeteorBarrage, DisasterSeverity.Moderate, ShipCompartmentKind.Hold);
        bool chainSeen = false;
        for (int i = 0; i < 80 && !chainSeen; i++)
        {
            DisasterStepResult r = DisasterSystem.Step(chainState, null, 0.5, ctx);
            chainSeen = r.HasEvent(DisasterEventKind.ChainTriggered, "meteor.breach");
        }

        Assert.True(chainSeen);
        Assert.Contains(chainState.ActiveDisasters, d => d.Kind == DisasterKind.HullBreach);

        ShipSystemsState blockedState = DisasterSystem.CreateState(new DisasterConfig
        {
            MaxActiveDisasters = 1,
            MeteorBreachChancePermille = 1000,
        }.Normalize());
        DisasterSystem.Trigger(blockedState, DisasterKind.MeteorBarrage, DisasterSeverity.Moderate, ShipCompartmentKind.Hold);
        bool blockedSeen = false;
        for (int i = 0; i < 80 && !blockedSeen; i++)
        {
            DisasterStepResult r = DisasterSystem.Step(blockedState, null, 0.5, ctx);
            blockedSeen = r.HasEvent(DisasterEventKind.ChainTriggered, "meteor.breach.blocked");
        }

        Assert.True(blockedSeen);
        Assert.Single(blockedState.ActiveDisasters);
    }

    [Fact]
    public void RadiationFlash_RaisesRadiationSealedSlower_DosimetryShieldsAndDecays()
    {
        DisasterContext ctx = DisasterContext.Create(Seed, 0, 0.0);
        ShipSystemsState state = DisasterSystem.CreateState();
        DisasterSystem.Step(state, new[] { CrewCommand.Seal(ShipCompartmentKind.Quarters) }, 0.0, ctx);
        DisasterInstance flash = DisasterSystem.Trigger(
            state,
            DisasterKind.RadiationFlash,
            DisasterSeverity.Moderate,
            ShipCompartmentKind.Hold);
        Advance(state, 15.0, 0.5, ctx);
        Assert.True(flash.IsActive);

        List<DisasterStepResult> results = Advance(state, 4.0, 0.5, ctx);
        CompartmentState hold = state.GetCompartment(ShipCompartmentKind.Hold);
        CompartmentState sealedQuarters = state.GetCompartment(ShipCompartmentKind.Quarters);
        Assert.True(hold.Radiation > 10.0);
        Assert.True(sealedQuarters.Radiation > 0.0);
        Assert.True(sealedQuarters.Radiation < hold.Radiation);
        Assert.Contains(results[^1].Alarms, a => a.Code == "hold.radiation");

        double beforeDeltaRad = hold.Radiation;
        DisasterStepResult dosimetry = DisasterSystem.Step(
            state,
            new[] { CrewCommand.Dosimetry(ShipCompartmentKind.Hold) },
            1.0,
            ctx);
        Assert.True(dosimetry.CommandResults[0].Accepted);
        Assert.True(dosimetry.HasEvent(DisasterEventKind.DosimetryCompleted, "dosimetry.reading"));
        Assert.Equal(beforeDeltaRad, state.LastDosimetryReading, 6);
        Assert.Equal(dosimetry.Tick, state.LastDosimetryTick);
        Assert.Equal(state.Config.DosimetryShieldingSeconds, hold.ShieldingRemainingSeconds);
        double afterDosimetry = hold.Radiation;
        Assert.True(afterDosimetry > beforeDeltaRad);

        // При экранировании прирост радиации меньше, чем до дозиметрии (6 ед./с без экрана).
        DisasterStepResult shieldedStep = DisasterSystem.Step(
            state,
            new[] { CrewCommand.Dosimetry(ShipCompartmentKind.Hold) },
            0.5,
            ctx);
        Assert.True(shieldedStep.CommandResults[0].Accepted);
        double shieldedGain = hold.Radiation - afterDosimetry;
        Assert.InRange(shieldedGain, 0.5, 3.0);

        // Вспышка завершается по таймеру, радиация спадает.
        bool resolved = false;
        for (int i = 0; i < 60 && !resolved; i++)
        {
            DisasterStepResult r = DisasterSystem.Step(state, null, 0.5, ctx);
            resolved = r.HasEvent(DisasterEventKind.Resolved, "resolved.passed");
        }

        Assert.True(resolved);
        double radAfterFlash = hold.Radiation;
        Advance(state, 10.0, 0.5, ctx);
        Assert.True(hold.Radiation < radAfterFlash);
        Advance(state, 120.0, 0.5, ctx);
        Assert.Equal(0.0, hold.Radiation, 6);
    }

    [Fact]
    public void Commands_SealDumpHeatScramRestart_AndTheirFailures()
    {
        DisasterContext ctx = DisasterContext.Create(Seed, 0, 0.0);
        ShipSystemsState state = DisasterSystem.CreateState();

        DisasterStepResult seal = DisasterSystem.Step(state, new[] { CrewCommand.Seal(ShipCompartmentKind.Hold) }, 0.1, ctx);
        Assert.True(seal.CommandResults[0].Accepted);
        Assert.True(state.GetCompartment(ShipCompartmentKind.Hold).Sealed);
        Assert.Contains(seal.Notifications, n => n.Code == "action.seal");

        DisasterStepResult sealAgain = DisasterSystem.Step(state, new[] { CrewCommand.Seal(ShipCompartmentKind.Hold) }, 0.1, ctx);
        Assert.False(sealAgain.CommandResults[0].Accepted);
        Assert.Equal(DisasterActionFailReason.AlreadySealed, sealAgain.CommandResults[0].Reason);
        Assert.Equal("already-sealed", sealAgain.CommandResults[0].Code);

        // Сброс тепла: успех, кулдаун, закрытый клапан, нет энергии.
        DisasterStepResult dump = DisasterSystem.Step(state, new[] { CrewCommand.DumpHeat() }, 0.1, ctx);
        Assert.True(dump.CommandResults[0].Accepted);
        Assert.True(state.ReactorHeat < 20.0);
        DisasterStepResult cooldown = DisasterSystem.Step(state, new[] { CrewCommand.DumpHeat() }, 0.1, ctx);
        Assert.Equal(DisasterActionFailReason.Cooldown, cooldown.CommandResults[0].Reason);

        Advance(state, 4.0, 0.5, ctx);
        DisasterStepResult sealReactor = DisasterSystem.Step(state, new[] { CrewCommand.Seal(ShipCompartmentKind.Reactor) }, 0.1, ctx);
        Assert.True(sealReactor.CommandResults[0].Accepted);
        DisasterStepResult valveClosed = DisasterSystem.Step(state, new[] { CrewCommand.DumpHeat() }, 0.1, ctx);
        Assert.False(valveClosed.CommandResults[0].Accepted);
        Assert.Equal(DisasterActionFailReason.ValveClosed, valveClosed.CommandResults[0].Reason);
        Assert.Equal("valve-closed", valveClosed.CommandResults[0].Code);

        DisasterStepResult scram = DisasterSystem.Step(state, new[] { CrewCommand.Scram() }, 0.1, ctx);
        Assert.True(scram.CommandResults[0].Accepted);
        Assert.True(scram.HasEvent(DisasterEventKind.ReactorScrammed));
        Assert.Equal(0.0, state.ReactorPower);
        DisasterStepResult scramAgain = DisasterSystem.Step(state, new[] { CrewCommand.Scram() }, 0.1, ctx);
        Assert.Equal(DisasterActionFailReason.AlreadyScrammed, scramAgain.CommandResults[0].Reason);

        ShipSystemsState noPowerState = DisasterSystem.CreateState();
        DisasterSystem.Step(noPowerState, new[] { CrewCommand.Scram() }, 0.0, ctx);
        DisasterStepResult noPowerDump = DisasterSystem.Step(noPowerState, new[] { CrewCommand.DumpHeat() }, 0.1, ctx);
        Assert.Equal(DisasterActionFailReason.NoPower, noPowerDump.CommandResults[0].Reason);

        // Перезапуск реактора: не заглушен / слишком горяч / успех.
        ShipSystemsState restartState = DisasterSystem.CreateState();
        DisasterStepResult notScrammed = DisasterSystem.Step(restartState, new[] { CrewCommand.RestartReactor() }, 0.1, ctx);
        Assert.Equal(DisasterActionFailReason.ReactorNotScrammed, notScrammed.CommandResults[0].Reason);

        DisasterSaveState hotSave = DisasterSystem.CaptureSave(restartState);
        hotSave.ReactorScrammed = true;
        hotSave.ReactorPower = 0.0;
        hotSave.ReactorHeat = 80.0;
        ShipSystemsState hotState = DisasterSystem.Restore(hotSave, restartState.Config);
        DisasterStepResult tooHot = DisasterSystem.Step(hotState, new[] { CrewCommand.RestartReactor() }, 0.1, ctx);
        Assert.Equal(DisasterActionFailReason.ReactorTooHot, tooHot.CommandResults[0].Reason);

        hotSave.ReactorHeat = 20.0;
        ShipSystemsState coolState = DisasterSystem.Restore(hotSave, restartState.Config);
        DisasterStepResult restart = DisasterSystem.Step(coolState, new[] { CrewCommand.RestartReactor() }, 0.1, ctx);
        Assert.True(restart.CommandResults[0].Accepted);
        Assert.True(restart.HasEvent(DisasterEventKind.ReactorRestarted));
        Assert.False(coolState.ReactorScrammed);
        Assert.Equal(100.0, coolState.ReactorPower);

        // Неизвестное действие и недопустимый отсек.
        DisasterStepResult unknown = DisasterSystem.Step(
            state,
            new[] { new CrewCommand((DisasterActionKind)99, ShipCompartmentKind.Hold) },
            0.1,
            ctx);
        Assert.Equal(DisasterActionFailReason.UnknownAction, unknown.CommandResults[0].Reason);
        DisasterStepResult invalidCompartment = DisasterSystem.Step(
            state,
            new[] { new CrewCommand(DisasterActionKind.SealCompartment, (ShipCompartmentKind)99) },
            0.1,
            ctx);
        Assert.Equal(DisasterActionFailReason.InvalidCompartment, invalidCompartment.CommandResults[0].Reason);
    }

    [Fact]
    public void Commands_ExtinguishOxygenRepairDosimetryWeld_AndTheirFailures()
    {
        DisasterContext ctx = DisasterContext.Create(Seed, 0, 0.0);
        ShipSystemsState state = DisasterSystem.CreateState();

        Assert.Equal(
            DisasterActionFailReason.NoFire,
            DisasterSystem.Step(state, new[] { CrewCommand.Extinguish(ShipCompartmentKind.Hold) }, 0.1, ctx).CommandResults[0].Reason);
        Assert.Equal(
            DisasterActionFailReason.NoBreach,
            DisasterSystem.Step(state, new[] { CrewCommand.WeldBreach(ShipCompartmentKind.Hold) }, 0.1, ctx).CommandResults[0].Reason);
        Assert.Equal(
            DisasterActionFailReason.NotNeeded,
            DisasterSystem.Step(state, new[] { CrewCommand.EmergencyOxygen(ShipCompartmentKind.Hold) }, 0.1, ctx).CommandResults[0].Reason);
        Assert.Equal(
            DisasterActionFailReason.NotNeeded,
            DisasterSystem.Step(state, new[] { CrewCommand.Repair(ShipCompartmentKind.Hold) }, 0.1, ctx).CommandResults[0].Reason);
        Assert.Equal(
            DisasterActionFailReason.NotNeeded,
            DisasterSystem.Step(state, new[] { CrewCommand.RestartGravity() }, 0.1, ctx).CommandResults[0].Reason);

        DisasterStepResult dosimetry = DisasterSystem.Step(state, new[] { CrewCommand.Dosimetry(ShipCompartmentKind.Hold) }, 0.1, ctx);
        Assert.True(dosimetry.CommandResults[0].Accepted);
        Assert.Equal(dosimetry.Tick, state.LastDosimetryTick);
        Assert.Equal(20.0, state.GetCompartment(ShipCompartmentKind.Hold).ShieldingRemainingSeconds, 6);

        // Нет энергии для кислорода/ремонта/заварки/гравитации.
        ShipSystemsState noPower = DisasterSystem.CreateState();
        DisasterSystem.Step(noPower, new[] { CrewCommand.Scram() }, 0.0, ctx);
        Assert.Equal(
            DisasterActionFailReason.NoPower,
            DisasterSystem.Step(noPower, new[] { CrewCommand.EmergencyOxygen(ShipCompartmentKind.Hold) }, 0.1, ctx).CommandResults[0].Reason);
        Assert.Equal(
            DisasterActionFailReason.NoPower,
            DisasterSystem.Step(noPower, new[] { CrewCommand.Repair(ShipCompartmentKind.Hold) }, 0.1, ctx).CommandResults[0].Reason);
        Assert.Equal(
            DisasterActionFailReason.NoPower,
            DisasterSystem.Step(noPower, new[] { CrewCommand.RestartGravity() }, 0.1, ctx).CommandResults[0].Reason);
        DisasterSystem.Trigger(noPower, DisasterKind.HullBreach, DisasterSeverity.Moderate, ShipCompartmentKind.Hold);
        Advance(noPower, 10.0, 0.5, ctx);
        Assert.True(noPower.GetCompartment(ShipCompartmentKind.Hold).Oxygen < 100.0);
        Assert.Equal(
            DisasterActionFailReason.NoPower,
            DisasterSystem.Step(noPower, new[] { CrewCommand.WeldBreach(ShipCompartmentKind.Hold) }, 0.1, ctx).CommandResults[0].Reason);

        // Кислород, ремонт и тушение работают.
        ShipSystemsState working = DisasterSystem.CreateState();
        DisasterSystem.Trigger(working, DisasterKind.HullBreach, DisasterSeverity.Moderate, ShipCompartmentKind.Hold);
        Advance(working, 12.0, 0.5, ctx);
        CompartmentState hold = working.GetCompartment(ShipCompartmentKind.Hold);
        double o2Before = hold.Oxygen;
        double pressureBefore = hold.Pressure;
        DisasterStepResult oxygen = DisasterSystem.Step(
            working,
            new[] { CrewCommand.EmergencyOxygen(ShipCompartmentKind.Hold) },
            1.0,
            ctx);
        Assert.True(oxygen.CommandResults[0].Accepted);
        Assert.True(hold.Oxygen > o2Before);
        Assert.True(hold.Pressure > pressureBefore);

        ShipSystemsState repaired = DisasterSystem.CreateState();
        DisasterSaveState damagedSave = DisasterSystem.CaptureSave(repaired);
        foreach (DisasterSaveState.CompartmentSaveData data in damagedSave.Compartments!)
        {
            if (data.Kind == ShipCompartmentKind.Hold)
            {
                data.Integrity = 50.0;
            }
        }

        repaired = DisasterSystem.Restore(damagedSave, repaired.Config);
        DisasterStepResult repair = DisasterSystem.Step(
            repaired,
            new[] { CrewCommand.Repair(ShipCompartmentKind.Hold) },
            1.0,
            ctx);
        Assert.True(repair.CommandResults[0].Accepted);
        Assert.Equal(58.0, repaired.GetCompartment(ShipCompartmentKind.Hold).Integrity, 6);

        ShipSystemsState fireState = DisasterSystem.CreateState();
        DisasterSystem.Trigger(fireState, DisasterKind.Fire, DisasterSeverity.Minor, ShipCompartmentKind.Quarters);
        Advance(fireState, 8.0, 0.5, ctx);
        double fireBefore = fireState.GetCompartment(ShipCompartmentKind.Quarters).Fire;
        DisasterStepResult extinguish = DisasterSystem.Step(
            fireState,
            new[] { CrewCommand.Extinguish(ShipCompartmentKind.Quarters) },
            0.2,
            ctx);
        Assert.True(extinguish.CommandResults[0].Accepted);
        Assert.True(fireState.GetCompartment(ShipCompartmentKind.Quarters).Fire < fireBefore);
    }

    [Fact]
    public void DestroyedCompartment_RejectsCrewActions()
    {
        DisasterContext ctx = DisasterContext.Create(Seed, 0, 0.0);
        ShipSystemsState state = DisasterSystem.CreateState();
        DisasterSaveState save = DisasterSystem.CaptureSave(state);
        foreach (DisasterSaveState.CompartmentSaveData data in save.Compartments!)
        {
            if (data.Kind == ShipCompartmentKind.Hold)
            {
                data.Integrity = 0.0;
            }
        }

        state = DisasterSystem.Restore(save, state.Config);
        CompartmentState hold = state.GetCompartment(ShipCompartmentKind.Hold);
        Assert.True(hold.Destroyed);
        Assert.Equal(0.0, hold.Pressure);
        Assert.Equal(0.0, hold.Oxygen);

        var commands = new[]
        {
            CrewCommand.Seal(ShipCompartmentKind.Hold),
            CrewCommand.Extinguish(ShipCompartmentKind.Hold),
            CrewCommand.EmergencyOxygen(ShipCompartmentKind.Hold),
            CrewCommand.WeldBreach(ShipCompartmentKind.Hold),
            CrewCommand.Repair(ShipCompartmentKind.Hold),
            CrewCommand.Dosimetry(ShipCompartmentKind.Hold),
        };
        DisasterStepResult result = DisasterSystem.Step(state, commands, 0.5, ctx);
        foreach (DisasterCommandResult commandResult in result.CommandResults)
        {
            Assert.False(commandResult.Accepted);
            Assert.Equal(DisasterActionFailReason.CompartmentDestroyed, commandResult.Reason);
            Assert.Equal("compartment-destroyed", commandResult.Code);
        }

        // Разрушенный реакторный отсек блокирует действия с реактором.
        DisasterSaveState reactorSave = DisasterSystem.CaptureSave(DisasterSystem.CreateState());
        foreach (DisasterSaveState.CompartmentSaveData data in reactorSave.Compartments!)
        {
            if (data.Kind == ShipCompartmentKind.Reactor)
            {
                data.Integrity = 0.0;
            }
        }

        ShipSystemsState reactorDestroyed = DisasterSystem.Restore(reactorSave, new DisasterConfig());
        DisasterStepResult reactorResult = DisasterSystem.Step(
            reactorDestroyed,
            new[] { CrewCommand.DumpHeat(), CrewCommand.Scram(), CrewCommand.RestartReactor() },
            0.5,
            ctx);
        foreach (DisasterCommandResult commandResult in reactorResult.CommandResults)
        {
            Assert.Equal(DisasterActionFailReason.CompartmentDestroyed, commandResult.Reason);
        }

        // Разрушенный мостик блокирует перезапуск гравитации.
        DisasterSaveState bridgeSave = DisasterSystem.CaptureSave(DisasterSystem.CreateState());
        foreach (DisasterSaveState.CompartmentSaveData data in bridgeSave.Compartments!)
        {
            if (data.Kind == ShipCompartmentKind.Bridge)
            {
                data.Integrity = 0.0;
            }
        }

        ShipSystemsState bridgeDestroyed = DisasterSystem.Restore(bridgeSave, new DisasterConfig());
        DisasterStepResult bridgeResult = DisasterSystem.Step(
            bridgeDestroyed,
            new[] { CrewCommand.RestartGravity() },
            0.5,
            ctx);
        Assert.Equal(DisasterActionFailReason.CompartmentDestroyed, bridgeResult.CommandResults[0].Reason);
    }

    [Fact]
    public void Chain_FireToReactorOverheat_TriggersAndRespectsActiveLimit()
    {
        DisasterContext ctx = DisasterContext.Create(Seed, 0, 0.0);
        ShipSystemsState state = DisasterSystem.CreateState();
        // Соседние отсеки перекрыты, чтобы пожар не занимал второй слот лимита активных.
        DisasterSystem.Step(
            state,
            new[] { CrewCommand.Seal(ShipCompartmentKind.Hold), CrewCommand.Seal(ShipCompartmentKind.Engine) },
            0.0,
            ctx);
        DisasterInstance fire = DisasterSystem.Trigger(
            state,
            DisasterKind.Fire,
            DisasterSeverity.Critical,
            ShipCompartmentKind.Reactor);
        Advance(state, 8.0, 0.5, ctx);
        Assert.True(fire.IsActive);
        Assert.True(state.GetCompartment(ShipCompartmentKind.Reactor).Fire >= 30.0);

        bool chain = false;
        for (int i = 0; i < 20 && !chain; i++)
        {
            DisasterStepResult r = DisasterSystem.Step(state, null, 0.5, ctx);
            chain = r.HasEvent(DisasterEventKind.ChainTriggered, "fire.reactor_overheat");
        }

        Assert.True(chain);
        Assert.True(fire.ChainFired);
        DisasterInstance? overheat = DisasterSystem.FindActiveDisaster(state, DisasterKind.ReactorOverheat, ShipCompartmentKind.Reactor);
        Assert.NotNull(overheat);
        Assert.Equal(DisasterSource.Chain, overheat!.Source);
        Assert.Equal(2, state.ActiveDisasters.Count);

        ShipSystemsState limited = DisasterSystem.CreateState(new DisasterConfig
        {
            MaxActiveDisasters = 1,
        }.Normalize());
        DisasterInstance limitedFire = DisasterSystem.Trigger(
            limited,
            DisasterKind.Fire,
            DisasterSeverity.Critical,
            ShipCompartmentKind.Reactor);
        Advance(limited, 8.0, 0.5, ctx);
        bool blocked = false;
        for (int i = 0; i < 20 && !blocked; i++)
        {
            DisasterStepResult r = DisasterSystem.Step(limited, null, 0.5, ctx);
            blocked = r.HasEvent(DisasterEventKind.ChainTriggered, "fire.reactor_overheat.blocked");
        }

        Assert.True(blocked);
        Assert.True(limitedFire.ChainFired);
        Assert.Single(limited.ActiveDisasters);
        Assert.DoesNotContain(limited.ActiveDisasters, d => d.Kind == DisasterKind.ReactorOverheat);

        // Пожар в двигательном отсеке тоже ведёт к перегреву реактора.
        ShipSystemsState engineState = DisasterSystem.CreateState();
        DisasterSystem.Step(engineState, new[] { CrewCommand.Seal(ShipCompartmentKind.Reactor) }, 0.0, ctx);
        DisasterSystem.Trigger(engineState, DisasterKind.Fire, DisasterSeverity.Critical, ShipCompartmentKind.Engine);
        Advance(engineState, 8.0, 0.5, ctx);
        bool engineChain = false;
        for (int i = 0; i < 20 && !engineChain; i++)
        {
            DisasterStepResult r = DisasterSystem.Step(engineState, null, 0.5, ctx);
            engineChain = r.HasEvent(DisasterEventKind.ChainTriggered, "fire.reactor_overheat");
        }

        Assert.True(engineChain);
    }

    [Fact]
    public void MultipleDisasters_CanBeActiveSimultaneously_ThermalAndPressure()
    {
        DisasterContext ctx = DisasterContext.Create(Seed, 0, 0.0);
        var config = new DisasterConfig { MaxActiveDisasters = 2 }.Normalize();
        ShipSystemsState state = DisasterSystem.CreateState(config);
        DisasterDirector director = DisasterDirector.Create(Seed, 0);
        DisasterSystem.Trigger(state, DisasterKind.Fire, DisasterSeverity.Moderate, ShipCompartmentKind.Hold);
        DisasterSystem.Trigger(state, DisasterKind.HullBreach, DisasterSeverity.Moderate, ShipCompartmentKind.Engine);

        bool startedFire = false;
        bool startedBreach = false;
        for (int i = 0; i < 30; i++)
        {
            DisasterStepResult r = DisasterSystem.Step(state, null, 0.5, ctx);
            startedFire |= r.HasEvent(DisasterEventKind.Started, "started." + DisasterCatalog.FireId);
            startedBreach |= r.HasEvent(DisasterEventKind.Started, "started." + DisasterCatalog.HullBreachId);
            Assert.False(director.TrySpawn(state, out _));
        }

        Assert.True(startedFire);
        Assert.True(startedBreach);
        Assert.Equal(2, state.ActiveDisasters.Count);
        Assert.True(state.GetCompartment(ShipCompartmentKind.Hold).Fire > 0.0);
        Assert.True(state.GetCompartment(ShipCompartmentKind.Engine).Pressure < 100.0);
    }

    [Fact]
    public void Evacuation_FailForward_StatusTransitionsAndDirectorStopsSpawning()
    {
        var config = new DisasterConfig
        {
            MaxActiveDisasters = 4,
            MinGapBetweenDisastersSeconds = 0.0,
            DamagedHullThreshold = 99.0,
            CriticalHullThreshold = 90.0,
            EvacuationHullThreshold = 80.0,
            MeteorBreachChancePermille = 0,
        }.Normalize();
        DisasterContext ctx = DisasterContext.Create(Seed, 0, 0.0);
        ShipSystemsState state = DisasterSystem.CreateState(config);
        DisasterDirector director = DisasterDirector.Create(Seed, 0);
        DisasterSystem.Trigger(state, DisasterKind.MeteorBarrage, DisasterSeverity.Critical, ShipCompartmentKind.Hold);
        DisasterSystem.Trigger(state, DisasterKind.MeteorBarrage, DisasterSeverity.Critical, ShipCompartmentKind.Bridge);
        DisasterSystem.Trigger(state, DisasterKind.MeteorBarrage, DisasterSeverity.Critical, ShipCompartmentKind.Engine);
        DisasterSystem.Trigger(state, DisasterKind.MeteorBarrage, DisasterSeverity.Critical, ShipCompartmentKind.Airlock);

        bool sawDamaged = false;
        bool sawCritical = false;
        bool sawEvacuation = false;
        for (int i = 0; i < 80; i++)
        {
            DisasterStepResult r = DisasterSystem.Step(state, null, 0.5, ctx);
            sawDamaged |= r.HasEvent(DisasterEventKind.ShipStatusChanged, "ship.status.damaged");
            sawCritical |= r.HasEvent(DisasterEventKind.ShipStatusChanged, "ship.status.critical");
            sawEvacuation |= r.HasEvent(DisasterEventKind.EvacuationOrdered, "evacuation.ordered");
        }

        Assert.True(sawDamaged);
        Assert.True(sawCritical);
        Assert.True(sawEvacuation);
        Assert.Equal(ShipStatus.Evacuated, state.Status);
        Assert.Equal(1, state.EvacuationsOrdered);
        Assert.False(director.TrySpawn(state, out _));

        // Эвакуация — не жёсткая смерть: состояние продолжает шагать, действия доступны.
        DisasterStepResult after = DisasterSystem.Step(
            state,
            new[] { CrewCommand.Dosimetry(ShipCompartmentKind.Quarters) },
            0.5,
            ctx);
        Assert.Equal(1, state.EvacuationsOrdered);
        if (!state.GetCompartment(ShipCompartmentKind.Quarters).Destroyed)
        {
            Assert.True(after.CommandResults[0].Accepted);
        }
    }

    [Fact]
    public void Invariants_NoNaNOrNegativeValues_AfterStress()
    {
        var config = new DisasterConfig
        {
            MaxActiveDisasters = 3,
            MinGapBetweenDisastersSeconds = 0.0,
            MeteorBreachChancePermille = 400,
        }.Normalize();
        for (int seed = 0; seed < 6; seed++)
        {
            DisasterContext ctx = DisasterContext.Create(Seed + (ulong)seed * 97UL, seed, 0.8);
            DisasterDirector director = DisasterDirector.Create(ctx.WorldSeed, seed);
            ShipSystemsState state = DisasterSystem.CreateState(config);
            var rng = new DarkSpace.Core.Utils.DeterministicRandom(1234UL + (ulong)seed);

            for (int step = 0; step < 400; step++)
            {
                if (step % 25 == 0 || state.ActiveDisasters.Count < 2)
                {
                    director.TrySpawn(state, out _);
                }

                var commands = new List<CrewCommand>();
                switch (step % 7)
                {
                    case 0:
                        commands.Add(CrewCommand.DumpHeat());
                        break;
                    case 1:
                        commands.Add(CrewCommand.Seal((ShipCompartmentKind)(int)(rng.NextUInt64() % 6UL)));
                        break;
                    case 2:
                        commands.Add(CrewCommand.Extinguish((ShipCompartmentKind)(int)(rng.NextUInt64() % 6UL)));
                        break;
                    case 3:
                        commands.Add(CrewCommand.WeldBreach((ShipCompartmentKind)(int)(rng.NextUInt64() % 6UL)));
                        break;
                    case 4:
                        commands.Add(CrewCommand.EmergencyOxygen((ShipCompartmentKind)(int)(rng.NextUInt64() % 6UL)));
                        break;
                    case 5:
                        commands.Add(CrewCommand.Repair((ShipCompartmentKind)(int)(rng.NextUInt64() % 6UL)));
                        break;
                    case 6:
                        commands.Add(CrewCommand.Dosimetry((ShipCompartmentKind)(int)(rng.NextUInt64() % 6UL)));
                        break;
                }

                if (step % 31 == 10)
                {
                    commands.Add(CrewCommand.Scram());
                }
                else if (step % 31 == 20)
                {
                    commands.Add(CrewCommand.RestartReactor());
                }
                else if (step % 31 == 25)
                {
                    commands.Add(CrewCommand.RestartGravity());
                }

                DisasterStepResult result = DisasterSystem.Step(state, commands, 0.25, ctx);
                foreach (DisasterAlarm alarm in result.Alarms)
                {
                    Assert.True(double.IsFinite(alarm.Value));
                    Assert.True(alarm.Level != DisasterAlarmLevel.Normal);
                }

                AssertStateInvariants(state);
            }
        }
    }

    private static void AssertStateInvariants(ShipSystemsState state)
    {
        Assert.True(double.IsFinite(state.ElapsedSeconds) && state.ElapsedSeconds >= 0.0);
        Assert.True(state.Tick >= 0);
        Assert.True(state.NextInstanceId >= 1);
        Assert.True(state.SpawnCount >= 0);
        Assert.True(state.ResolvedCount >= 0 && state.ResolvedCount <= state.SpawnCount);
        Assert.True(state.EvacuationsOrdered >= 0);
        Assert.InRange(state.ReactorHeat, 0.0, 100.0);
        Assert.InRange(state.ReactorPower, 0.0, 100.0);
        Assert.InRange(state.GravityLevel, 0.0, 100.0);
        Assert.True(double.IsFinite(state.GravityRestartRemainingSeconds) && state.GravityRestartRemainingSeconds >= 0.0);
        Assert.True(double.IsFinite(state.HeatDumpCooldownRemaining) && state.HeatDumpCooldownRemaining >= 0.0);
        Assert.True(double.IsFinite(state.LastDosimetryReading));
        Assert.True(state.ActiveDisasters.Count <= state.Config.MaxActiveDisasters);
        foreach (CompartmentState comp in state.Compartments)
        {
            Assert.True(double.IsFinite(comp.Integrity) && comp.Integrity >= 0.0 && comp.Integrity <= 100.0);
            Assert.True(double.IsFinite(comp.Pressure) && comp.Pressure >= 0.0 && comp.Pressure <= 100.0);
            Assert.True(double.IsFinite(comp.Oxygen) && comp.Oxygen >= 0.0 && comp.Oxygen <= 100.0);
            Assert.True(double.IsFinite(comp.Temperature) && comp.Temperature >= state.Config.TemperatureAmbient && comp.Temperature <= DisasterConfig.MaxTemperature);
            Assert.True(double.IsFinite(comp.Radiation) && comp.Radiation >= 0.0 && comp.Radiation <= 100.0);
            Assert.True(double.IsFinite(comp.Fire) && comp.Fire >= 0.0 && comp.Fire <= 100.0);
            Assert.True(double.IsFinite(comp.ShieldingRemainingSeconds) && comp.ShieldingRemainingSeconds >= 0.0);
        }

        foreach (DisasterInstance instance in state.ActiveDisasters)
        {
            Assert.True(instance.InstanceId > 0);
            Assert.True(double.IsFinite(instance.ElapsedSeconds) && instance.ElapsedSeconds >= 0.0);
            Assert.InRange(instance.ContainmentProgress, 0.0, 1.0);
            Assert.InRange(instance.EscalationStage, 0, 2);
            Assert.True(double.IsFinite(instance.TelegraphRemainingSeconds) && instance.TelegraphRemainingSeconds >= 0.0);
            Assert.True(double.IsFinite(instance.ImpactTimerSeconds) && instance.ImpactTimerSeconds >= 0.0);
        }
    }

    private static string RunScenario(DisasterConfig config, DisasterContext ctx)
    {
        ShipSystemsState state = DisasterSystem.CreateState(config);
        DisasterDirector director = DisasterDirector.Create(ctx.WorldSeed, ctx.RunIndex);
        var builder = new StringBuilder();
        DisasterSystem.Trigger(state, DisasterKind.Fire, DisasterSeverity.Critical, ShipCompartmentKind.Reactor);
        DisasterSystem.Trigger(state, DisasterKind.HullBreach, DisasterSeverity.Moderate, ShipCompartmentKind.Hold);
        DisasterSystem.Trigger(state, DisasterKind.GravityFailure, DisasterSeverity.Severe, ShipCompartmentKind.Quarters);
        for (int step = 0; step < 220; step++)
        {
            if (step == 10)
            {
                director.TrySpawn(state, out _);
            }

            IReadOnlyList<CrewCommand>? commands = step switch
            {
                12 => new[] { CrewCommand.Seal(ShipCompartmentKind.Airlock) },
                20 => new[] { CrewCommand.Extinguish(ShipCompartmentKind.Reactor) },
                30 => new[] { CrewCommand.DumpHeat() },
                45 => new[] { CrewCommand.RestartGravity() },
                60 => new[] { CrewCommand.WeldBreach(ShipCompartmentKind.Hold) },
                90 => new[] { CrewCommand.Dosimetry(ShipCompartmentKind.Hold) },
                120 => new[] { CrewCommand.Scram() },
                170 => new[] { CrewCommand.RestartReactor() },
                _ => null,
            };
            DisasterStepResult result = DisasterSystem.Step(state, commands, 0.5, ctx);
            AppendSignature(builder, result, state);
        }

        builder.Append("|JSON=").Append(DisasterSystem.ToJson(state));
        return builder.ToString();
    }

    private static void AppendSignature(StringBuilder builder, DisasterStepResult result, ShipSystemsState state)
    {
        builder.Append(result.Tick.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(result.Status)
            .Append('|').Append(state.ReactorHeat.ToString("R", CultureInfo.InvariantCulture))
            .Append('|').Append(state.ReactorPower.ToString("R", CultureInfo.InvariantCulture))
            .Append('|').Append(state.ReactorScrammed ? '1' : '0')
            .Append('|').Append(state.GravityLevel.ToString("R", CultureInfo.InvariantCulture))
            .Append('|').Append(state.ElapsedSeconds.ToString("R", CultureInfo.InvariantCulture))
            .Append('|').Append(state.OverallHullIntegrity.ToString("R", CultureInfo.InvariantCulture));
        foreach (CompartmentState comp in state.Compartments)
        {
            builder.Append('|')
                .Append(comp.Kind).Append(':')
                .Append(comp.Integrity.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(comp.Pressure.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(comp.Oxygen.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(comp.Temperature.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(comp.Radiation.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(comp.Fire.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(comp.Sealed ? '1' : '0').Append(',')
                .Append(comp.ShieldingRemainingSeconds.ToString("R", CultureInfo.InvariantCulture));
        }

        foreach (DisasterInstance instance in state.ActiveDisasters)
        {
            builder.Append('|').Append("D:")
                .Append(instance.InstanceId).Append(':')
                .Append(instance.Kind).Append(':')
                .Append(instance.Severity).Append(':')
                .Append(instance.Compartment).Append(':')
                .Append(instance.Phase).Append(':')
                .Append(instance.ElapsedSeconds.ToString("R", CultureInfo.InvariantCulture)).Append(':')
                .Append(instance.ContainmentProgress.ToString("R", CultureInfo.InvariantCulture)).Append(':')
                .Append(instance.TelegraphRemainingSeconds.ToString("R", CultureInfo.InvariantCulture));
        }

        foreach (DisasterEvent ev in result.Events)
        {
            builder.Append('|').Append("E:")
                .Append(ev.Kind).Append(':')
                .Append(ev.Code).Append(':')
                .Append(ev.InstanceId).Append(':')
                .Append(ev.Compartment).Append(':')
                .Append(ev.Value.ToString("R", CultureInfo.InvariantCulture));
        }

        foreach (DisasterNotification note in result.Notifications)
        {
            builder.Append('|').Append("N:").Append(note.Code).Append(':').Append(note.Level);
        }

        foreach (DisasterAlarm alarm in result.Alarms)
        {
            builder.Append('|').Append("A:").Append(alarm.Code).Append(':').Append(alarm.Level).Append(':')
                .Append(alarm.Value.ToString("R", CultureInfo.InvariantCulture));
        }
    }

    private static List<DisasterStepResult> Advance(
        ShipSystemsState state,
        double seconds,
        double dt,
        DisasterContext ctx,
        IReadOnlyList<CrewCommand>? commands = null)
    {
        var results = new List<DisasterStepResult>();
        int steps = (int)Math.Ceiling((seconds / dt) - 1e-9);
        for (int i = 0; i < steps; i++)
        {
            results.Add(DisasterSystem.Step(state, commands, dt, ctx));
        }

        return results;
    }

    private static int CountNotifications(DisasterStepResult result, string code)
    {
        int count = 0;
        for (int i = 0; i < result.Notifications.Count; i++)
        {
            if (string.Equals(result.Notifications[i].Code, code, StringComparison.Ordinal))
            {
                count++;
            }
        }

        return count;
    }
}
