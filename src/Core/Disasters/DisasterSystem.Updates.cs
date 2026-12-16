using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Disasters;

/// <summary>Обновление состояния корабля и бедствий на шаге.</summary>
public static partial class DisasterSystem
{
    private static void EmitEvent(
        List<DisasterEvent> events,
        long tick,
        double now,
        DisasterEventKind kind,
        DisasterInstance? instance,
        string code,
        string message,
        double value = 0.0,
        ShipCompartmentKind? compartment = null)
    {
        events.Add(new DisasterEvent(
            tick,
            now,
            kind,
            instance?.InstanceId ?? 0,
            instance?.Kind,
            compartment ?? instance?.Compartment,
            code,
            message,
            value));
    }

    private static void EmitNotification(
        List<DisasterNotification> notifications,
        long tick,
        double now,
        string code,
        string text,
        DisasterAlarmLevel level,
        DisasterInstance? instance = null,
        ShipCompartmentKind? compartment = null)
    {
        notifications.Add(new DisasterNotification(
            tick,
            now,
            code,
            text,
            level,
            instance?.InstanceId ?? 0,
            compartment ?? instance?.Compartment));
    }

    private static void AdvanceDisasterTimers(
        ShipSystemsState state,
        DisasterConfig config,
        double dt,
        long tick,
        double now,
        List<DisasterEvent> events,
        List<DisasterNotification> notifications)
    {
        List<DisasterInstance> active = state.ActiveList;
        for (int i = 0; i < active.Count; i++)
        {
            DisasterInstance instance = active[i];
            if (instance.Phase == DisasterPhase.Telegraphing)
            {
                if (!instance.Announced)
                {
                    instance.Announced = true;
                    DisasterDefinition definition = instance.Definition;
                    EmitEvent(
                        events,
                        tick,
                        now,
                        DisasterEventKind.Telegraph,
                        instance,
                        "telegraph",
                        $"Телеграф: {definition.Title}. {definition.TelegraphText}",
                        definition.TelegraphSeconds);
                    EmitNotification(
                        notifications,
                        tick,
                        now,
                        "disaster.telegraph",
                        $"{definition.Title}: {definition.TelegraphText}",
                        DisasterAlarmLevel.Warning,
                        instance);
                }

                if (dt > 0.0)
                {
                    instance.TelegraphRemainingSeconds -= dt;
                    if (instance.TelegraphRemainingSeconds <= Epsilon)
                    {
                        ActivateDisaster(state, config, instance, tick, now, events, notifications);
                    }
                }
            }
            else if (dt > 0.0)
            {
                instance.ElapsedSeconds += dt;
            }
        }
    }

    private static void ActivateDisaster(
        ShipSystemsState state,
        DisasterConfig config,
        DisasterInstance instance,
        long tick,
        double now,
        List<DisasterEvent> events,
        List<DisasterNotification> notifications)
    {
        instance.Phase = DisasterPhase.Active;
        instance.TelegraphRemainingSeconds = 0.0;
        instance.ElapsedSeconds = 0.0;
        DisasterDefinition definition = instance.Definition;
        double scale = DisasterCatalog.SeverityScale(instance.Severity);
        CompartmentState compartment = state.GetCompartment(instance.Compartment);

        switch (instance.Kind)
        {
            case DisasterKind.ReactorOverheat:
            {
                // Перегрев начинается минимум выше безопасного порога, иначе бедствие
                // немедленно считалось бы устранённым в том же шаге.
                double surged = state.ReactorHeat + (definition.Magnitude * scale);
                double floor = Math.Clamp(config.OverheatSafeHeat + 10.0, 0.0, 100.0);
                state.ReactorHeat = Math.Clamp(Math.Max(surged, floor), 0.0, 100.0);
                break;
            }
            case DisasterKind.GravityFailure:
                state.GravityLevel = 0.0;
                state.GravityRestartRemainingSeconds = 0.0;
                break;
            case DisasterKind.Fire:
                if (!compartment.Destroyed)
                {
                    compartment.Fire = Math.Clamp(Math.Max(compartment.Fire, definition.Magnitude * scale), 0.0, 100.0);
                }

                break;
            case DisasterKind.MeteorBarrage:
                instance.ImpactTimerSeconds = config.MeteorImpactIntervalSeconds;
                instance.ImpactIndex = 0;
                break;
        }

        EmitEvent(
            events,
            tick,
            now,
            DisasterEventKind.Started,
            instance,
            "started." + definition.Id,
            $"Бедствие началось: {definition.Title} ({DisasterCatalog.CompartmentTitle(instance.Compartment)}).",
            scale);
        EmitNotification(
            notifications,
            tick,
            now,
            "disaster.started",
            $"{definition.Title}: {DisasterCatalog.CompartmentTitle(instance.Compartment)}. {definition.TelegraphText}",
            DisasterAlarmLevel.Warning,
            instance);
    }

    private static void UpdateReactor(
        ShipSystemsState state,
        DisasterConfig config,
        DisasterContext ctx,
        double dt,
        long tick,
        double now,
        List<DisasterEvent> events,
        List<DisasterNotification> notifications)
    {
        CompartmentState reactor = state.GetCompartment(ShipCompartmentKind.Reactor);
        if (reactor.Destroyed)
        {
            state.ReactorScrammed = true;
            state.ReactorPower = 0.0;
        }

        double heatDelta = 0.0;
        if (!state.ReactorScrammed && !reactor.Destroyed && dt > 0.0)
        {
            heatDelta += config.ReactorBaseHeatPerSecond * dt;
            heatDelta += config.EngineHeatPerSecondAtFullLoad * ctx.EngineLoad * dt;
        }

        double overheatTemperature = 0.0;
        List<DisasterInstance> active = state.ActiveList;
        for (int i = 0; i < active.Count; i++)
        {
            DisasterInstance instance = active[i];
            if (instance.IsActive && instance.Kind == DisasterKind.ReactorOverheat)
            {
                double scale = DisasterCatalog.SeverityScale(instance.Severity);
                DisasterDefinition definition = instance.Definition;
                if (dt > 0.0 && !state.ReactorScrammed)
                {
                    heatDelta += definition.BaseRatePerSecond * scale * dt;
                }

                if (dt > 0.0)
                {
                    overheatTemperature += definition.SpreadRatePerSecond * scale * dt;
                }
            }
        }

        double fireInEngineRoom = state.GetCompartment(ShipCompartmentKind.Reactor).Fire
            + state.GetCompartment(ShipCompartmentKind.Engine).Fire;
        if (dt > 0.0 && fireInEngineRoom > 0.0)
        {
            heatDelta += fireInEngineRoom * config.FireToReactorHeatFactor * dt;
        }

        if (dt > 0.0)
        {
            double cooling = state.ReactorScrammed
                ? config.ReactorScramCoolingPerSecond
                : config.ReactorPassiveCoolingPerSecond;
            heatDelta -= cooling * dt;
        }

        double previousHeat = state.ReactorHeat;
        state.ReactorHeat = Math.Clamp(state.ReactorHeat + heatDelta, 0.0, 100.0);

        if (!reactor.Destroyed && dt > 0.0)
        {
            if (state.ReactorHeat > config.ReactorHeatAlarmCaution)
            {
                overheatTemperature += (state.ReactorHeat - config.ReactorHeatAlarmCaution)
                    * config.ReactorHeatToTemperatureRate * dt;
            }

            if (overheatTemperature > 0.0)
            {
                reactor.Temperature = Math.Clamp(reactor.Temperature + overheatTemperature, DisasterConfig.MinTemperature, DisasterConfig.MaxTemperature);
            }
        }

        state.ReactorPower = state.ReactorScrammed || reactor.Destroyed ? 0.0 : 100.0;

        if (state.ReactorHeat >= config.AutoScramThreshold - Epsilon && !state.ReactorScrammed)
        {
            state.ReactorScrammed = true;
            state.ReactorPower = 0.0;
            state.ReactorHeat = Math.Clamp(config.AutoScramResetHeat, 0.0, 100.0);
            if (!reactor.Destroyed)
            {
                reactor.Integrity = Math.Clamp(reactor.Integrity - config.AutoScramDamage, 0.0, 100.0);
            }

            string text = $"Автоматическая молитва: защита заглушила реактор (тепло было {previousHeat:0.0}%).";
            EmitEvent(
                events,
                tick,
                now,
                DisasterEventKind.ReactorAutoScram,
                null,
                "reactor.auto_scram",
                text,
                previousHeat,
                ShipCompartmentKind.Reactor);
            EmitNotification(
                notifications,
                tick,
                now,
                "reactor.auto_scram",
                text,
                DisasterAlarmLevel.Critical,
                null,
                ShipCompartmentKind.Reactor);
        }
    }

    private static void UpdateGravity(
        ShipSystemsState state,
        DisasterConfig config,
        double dt,
        long tick,
        double now,
        List<DisasterEvent> events,
        List<DisasterNotification> notifications)
    {
        if (state.GravityRestartRemainingSeconds > 0.0 && dt > 0.0 && state.ReactorPower > Epsilon)
        {
            state.GravityRestartRemainingSeconds = Math.Max(0.0, state.GravityRestartRemainingSeconds - dt);
            if (state.GravityRestartRemainingSeconds <= Epsilon)
            {
                state.GravityRestartRemainingSeconds = 0.0;
                state.GravityLevel = 100.0;
                EmitEvent(
                    events,
                    tick,
                    now,
                    DisasterEventKind.GravityRestored,
                    null,
                    "gravity.restored",
                    "Гравитация восстановлена: пол снова существует.",
                    100.0,
                    ShipCompartmentKind.Bridge);
                EmitNotification(
                    notifications,
                    tick,
                    now,
                    "gravity.restored",
                    "Гравитация восстановлена: пол снова существует.",
                    DisasterAlarmLevel.Caution,
                    null,
                    ShipCompartmentKind.Bridge);
            }
        }
    }

    private static void UpdateCompartments(
        ShipSystemsState state,
        DisasterConfig config,
        double dt,
        long tick,
        double now,
        List<DisasterEvent> events,
        List<DisasterNotification> notifications)
    {
        List<DisasterInstance> active = state.ActiveList;
        double radiationBaseGain = 0.0;

        // 1. Утечки пробоин и прирост радиации от активных вспышек.
        for (int i = 0; i < active.Count; i++)
        {
            DisasterInstance instance = active[i];
            if (!instance.IsActive)
            {
                continue;
            }

            DisasterDefinition definition = instance.Definition;
            double scale = DisasterCatalog.SeverityScale(instance.Severity);
            if (instance.Kind == DisasterKind.HullBreach && dt > 0.0)
            {
                CompartmentState compartment = state.GetCompartment(instance.Compartment);
                if (compartment.Destroyed)
                {
                    continue;
                }

                double leak = definition.BaseRatePerSecond * scale * dt;
                compartment.Pressure = Math.Clamp(compartment.Pressure - leak, 0.0, 100.0);
                compartment.Oxygen = Math.Clamp(compartment.Oxygen - (leak * 0.8), 0.0, 100.0);
                compartment.Integrity = Math.Clamp(
                    compartment.Integrity - (config.BreachIntegrityDamagePerSecond * scale * dt),
                    0.0,
                    100.0);

                IReadOnlyList<ShipCompartmentKind> neighbors = ShipLayout.GetAdjacent(compartment.Kind);
                for (int n = 0; n < neighbors.Count; n++)
                {
                    CompartmentState neighbor = state.GetCompartment(neighbors[n]);
                    if (neighbor.Sealed || neighbor.Destroyed)
                    {
                        continue;
                    }

                    double spread = leak * config.BreachSpreadFraction;
                    neighbor.Pressure = Math.Clamp(neighbor.Pressure - spread, 0.0, 100.0);
                    neighbor.Oxygen = Math.Clamp(neighbor.Oxygen - (spread * 0.5), 0.0, 100.0);
                }
            }
            else if (instance.Kind == DisasterKind.RadiationFlash)
            {
                radiationBaseGain += definition.BaseRatePerSecond * scale;
            }
        }

        // 2. Пожар, радиация, жизнеобеспечение и охлаждение по отсекам.
        DisasterDefinition fireDefinition = DisasterCatalog.Get(DisasterKind.Fire);
        CompartmentState[] compartments = state.CompartmentArray;
        for (int c = 0; c < compartments.Length; c++)
        {
            CompartmentState compartment = compartments[c];
            if (compartment.Destroyed)
            {
                compartment.Fire = 0.0;
                compartment.Pressure = 0.0;
                compartment.Oxygen = 0.0;
            }

            if (compartment.Fire > Epsilon && !compartment.Destroyed && dt > 0.0 && compartment.Oxygen <= 0.5)
            {
                // Без кислорода горение невозможно: очаг гаснет сам (fail-forward).
                compartment.Fire = 0.0;
            }

            if (compartment.Fire > Epsilon && !compartment.Destroyed && dt > 0.0)
            {
                compartment.Oxygen = Math.Clamp(
                    compartment.Oxygen - (compartment.Fire * config.FireOxygenDrainPerSecond * dt),
                    0.0,
                    100.0);
                compartment.Integrity = Math.Clamp(
                    compartment.Integrity - (compartment.Fire * config.FireIntegrityDamagePerSecond * dt),
                    0.0,
                    100.0);
                compartment.Temperature = Math.Clamp(
                    compartment.Temperature + (compartment.Fire * config.FireHeatPerSecond * dt),
                    DisasterConfig.MinTemperature,
                    DisasterConfig.MaxTemperature);

                if (compartment.Fire >= config.FireSpreadThreshold - Epsilon)
                {
                    IReadOnlyList<ShipCompartmentKind> neighbors = ShipLayout.GetAdjacent(compartment.Kind);
                    double spreadRate = fireDefinition.SpreadRatePerSecond * dt * (0.5 + (compartment.Fire / 100.0));
                    for (int n = 0; n < neighbors.Count; n++)
                    {
                        CompartmentState neighbor = state.GetCompartment(neighbors[n]);
                        if (neighbor.Sealed || neighbor.Destroyed || neighbor.Oxygen <= 5.0)
                        {
                            continue;
                        }

                        double before = neighbor.Fire;
                        neighbor.Fire = Math.Clamp(neighbor.Fire + spreadRate, 0.0, 100.0);
                        if (before <= Epsilon && neighbor.Fire > Epsilon)
                        {
                            DisasterInstance? sourceInstance = FindActiveDisaster(
                                state,
                                DisasterKind.Fire,
                                compartment.Kind,
                                onlyActivePhase: true);
                            DisasterSeverity spreadSeverity = sourceInstance?.Severity ?? DisasterSeverity.Moderate;
                            DisasterInstance? created = null;
                            if (!HasActiveDisaster(state, DisasterKind.Fire, neighbor.Kind))
                            {
                                TryStartActiveDisaster(
                                    state,
                                    DisasterKind.Fire,
                                    spreadSeverity,
                                    neighbor.Kind,
                                    DisasterSource.Spread,
                                    tick,
                                    now,
                                    out created);
                            }

                            EmitEvent(
                                events,
                                tick,
                                now,
                                DisasterEventKind.Spread,
                                created ?? sourceInstance,
                                "fire.spread",
                                $"Пожар перекинулся: {DisasterCatalog.CompartmentTitle(compartment.Kind)} → {DisasterCatalog.CompartmentTitle(neighbor.Kind)}.",
                                neighbor.Fire,
                                neighbor.Kind);
                            if (created is not null)
                            {
                                EmitNotification(
                                    notifications,
                                    tick,
                                    now,
                                    "disaster.spread",
                                    $"Пожар перекинулся в отсек: {DisasterCatalog.CompartmentTitle(neighbor.Kind)}.",
                                    DisasterAlarmLevel.Critical,
                                    created);
                            }
                        }
                    }
                }
            }

            if (compartment.Destroyed)
            {
                compartment.Fire = 0.0;
                compartment.Pressure = 0.0;
                compartment.Oxygen = 0.0;
            }

            if (dt > 0.0)
            {
                double gain = radiationBaseGain * dt;
                if (compartment.Sealed)
                {
                    gain *= config.SealedRadiationFactor;
                }

                if (compartment.ShieldingRemainingSeconds > Epsilon)
                {
                    gain *= config.RadiationShieldingFactor;
                }

                compartment.Radiation = Math.Clamp(
                    compartment.Radiation + gain - (config.RadiationDecayPerSecond * dt),
                    0.0,
                    100.0);

                if (compartment.Radiation > config.RadiationDamageThreshold + Epsilon && !compartment.Destroyed)
                {
                    double span = Math.Max(1.0, 100.0 - config.RadiationDamageThreshold);
                    double excess = (compartment.Radiation - config.RadiationDamageThreshold) / span;
                    compartment.Integrity = Math.Clamp(
                        compartment.Integrity - (config.RadiationIntegrityDamagePerSecond * excess * dt),
                        0.0,
                        100.0);
                    if (compartment.Destroyed)
                    {
                        compartment.Fire = 0.0;
                        compartment.Pressure = 0.0;
                        compartment.Oxygen = 0.0;
                    }
                }
            }

            bool hasActiveBreach = FindActiveDisaster(state, DisasterKind.HullBreach, compartment.Kind, onlyActivePhase: true) is not null;
            bool adjacentToBreach = HasAdjacentActiveBreach(state, compartment.Kind);
            if (!compartment.Destroyed && state.ReactorPower > Epsilon && dt > 0.0 && !hasActiveBreach && !adjacentToBreach)
            {
                if (compartment.Pressure < 100.0)
                {
                    compartment.Pressure = Math.Clamp(
                        compartment.Pressure + (config.PressureRecoveryPerSecond * dt),
                        0.0,
                        100.0);
                }

                if (compartment.Fire <= Epsilon && compartment.Oxygen < 100.0)
                {
                    compartment.Oxygen = Math.Clamp(
                        compartment.Oxygen + (config.OxygenRecoveryPerSecond * dt),
                        0.0,
                        100.0);
                }
            }

            if (dt > 0.0)
            {
                if (compartment.Temperature > config.TemperatureAmbient)
                {
                    double cooling = config.CompartmentCoolingPerSecond * (state.ReactorPower > Epsilon ? 1.0 : 0.5) * dt;
                    compartment.Temperature = Math.Max(config.TemperatureAmbient, compartment.Temperature - cooling);
                }
                else if (compartment.Temperature < config.TemperatureAmbient)
                {
                    compartment.Temperature = config.TemperatureAmbient;
                }
            }
        }
    }

    private static bool HasAdjacentActiveBreach(ShipSystemsState state, ShipCompartmentKind compartment)
    {
        List<DisasterInstance> active = state.ActiveList;
        for (int i = 0; i < active.Count; i++)
        {
            DisasterInstance instance = active[i];
            if (instance.IsActive
                && instance.Kind == DisasterKind.HullBreach
                && ShipLayout.AreAdjacent(instance.Compartment, compartment))
            {
                return true;
            }
        }

        return false;
    }

    private static void UpdateMeteorBarrages(
        ShipSystemsState state,
        DisasterConfig config,
        DisasterContext ctx,
        double dt,
        ulong root,
        long tick,
        double now,
        List<DisasterEvent> events,
        List<DisasterNotification> notifications)
    {
        if (dt <= 0.0)
        {
            return;
        }

        DisasterDefinition definition = DisasterCatalog.Get(DisasterKind.MeteorBarrage);
        List<DisasterInstance> active = state.ActiveList;
        for (int i = 0; i < active.Count; i++)
        {
            DisasterInstance instance = active[i];
            if (!instance.IsActive || instance.Kind != DisasterKind.MeteorBarrage)
            {
                continue;
            }

            if (instance.ElapsedSeconds <= Epsilon)
            {
                // Шаг активации: таймер ударов стартует со следующего шага.
                continue;
            }

            instance.ImpactTimerSeconds -= dt;
            int guard = 0;
            while (instance.ImpactTimerSeconds <= Epsilon && guard < 64)
            {
                guard++;
                instance.ImpactTimerSeconds += config.MeteorImpactIntervalSeconds;
                instance.ImpactIndex++;

                ulong impactHash = DisasterSeeds.For(
                    root,
                    ctx.RunIndex,
                    instance.StartedAtTick,
                    DisasterSeedPurpose.MeteorImpact,
                    (instance.InstanceId * 1000L) + instance.ImpactIndex);
                var target = (ShipCompartmentKind)(int)(impactHash % (ulong)ShipLayout.CompartmentCount);
                double damage = definition.Magnitude * DisasterCatalog.SeverityScale(instance.Severity);
                CompartmentState compartment = state.GetCompartment(target);
                if (!compartment.Destroyed)
                {
                    compartment.Integrity = Math.Clamp(compartment.Integrity - damage, 0.0, 100.0);
                    EmitEvent(
                        events,
                        tick,
                        now,
                        DisasterEventKind.MeteorImpact,
                        instance,
                        "meteor.impact",
                        $"Удар метеорита: {DisasterCatalog.CompartmentTitle(target)} (−{damage:0.0} целостности).",
                        damage,
                        target);
                }
                else
                {
                    EmitEvent(
                        events,
                        tick,
                        now,
                        DisasterEventKind.MeteorImpact,
                        instance,
                        "meteor.impact",
                        $"Удар метеорита пришёлся по разрушенному отсеку: {DisasterCatalog.CompartmentTitle(target)}.",
                        0.0,
                        target);
                }

                ulong chainHash = DisasterSeeds.For(
                    root,
                    ctx.RunIndex,
                    instance.StartedAtTick,
                    DisasterSeedPurpose.ChainRoll,
                    (instance.InstanceId * 1000L) + instance.ImpactIndex);
                bool breachRoll = (int)(chainHash % 1000UL) < config.MeteorBreachChancePermille;
                if (!breachRoll || HasActiveDisaster(state, DisasterKind.HullBreach, target))
                {
                    continue;
                }

                DisasterSeverity breachSeverity = (DisasterSeverity)Math.Max(
                    (int)DisasterSeverity.Minor,
                    (int)instance.Severity - 1);
                if (TryStartDisaster(
                        state,
                        DisasterKind.HullBreach,
                        breachSeverity,
                        target,
                        DisasterSource.Chain,
                        tick,
                        now,
                        out DisasterInstance? breach)
                    && breach is not null)
                {
                    EmitEvent(
                        events,
                        tick,
                        now,
                        DisasterEventKind.ChainTriggered,
                        breach,
                        "meteor.breach",
                        $"Метеорит пробил обшивку: {DisasterCatalog.CompartmentTitle(target)}.",
                        damage,
                        target);
                    EmitNotification(
                        notifications,
                        tick,
                        now,
                        "chain.meteor_breach",
                        $"Пробоина после метеорита: {DisasterCatalog.CompartmentTitle(target)}.",
                        DisasterAlarmLevel.Critical,
                        breach);
                }
                else
                {
                    EmitEvent(
                        events,
                        tick,
                        now,
                        DisasterEventKind.ChainTriggered,
                        instance,
                        "meteor.breach.blocked",
                        $"Лимит активных бедствий: пробоина в отсеке {DisasterCatalog.CompartmentTitle(target)} не зарегистрирована.",
                        0.0,
                        target);
                }
            }

            if (instance.ImpactTimerSeconds < 0.0)
            {
                instance.ImpactTimerSeconds = config.MeteorImpactIntervalSeconds;
            }
        }
    }

    private static void UpdateChains(
        ShipSystemsState state,
        DisasterConfig config,
        DisasterContext ctx,
        long tick,
        double now,
        List<DisasterEvent> events,
        List<DisasterNotification> notifications)
    {
        List<DisasterInstance> active = state.ActiveList;
        for (int i = 0; i < active.Count; i++)
        {
            DisasterInstance instance = active[i];
            if (!instance.IsActive)
            {
                continue;
            }

            if (instance.Kind == DisasterKind.Fire && !instance.ChainFired)
            {
                if (instance.Compartment != ShipCompartmentKind.Reactor
                    && instance.Compartment != ShipCompartmentKind.Engine)
                {
                    continue;
                }

                CompartmentState compartment = state.GetCompartment(instance.Compartment);
                if (instance.ElapsedSeconds < config.FireToReactorChainSeconds - Epsilon
                    || compartment.Fire < config.FireToReactorChainIntensity - Epsilon)
                {
                    continue;
                }

                if (HasActiveDisaster(state, DisasterKind.ReactorOverheat, ShipCompartmentKind.Reactor))
                {
                    instance.ChainFired = true;
                    continue;
                }

                if (TryStartDisaster(
                        state,
                        DisasterKind.ReactorOverheat,
                        instance.Severity,
                        ShipCompartmentKind.Reactor,
                        DisasterSource.Chain,
                        tick,
                        now,
                        out DisasterInstance? overheat)
                    && overheat is not null)
                {
                    instance.ChainFired = true;
                    EmitEvent(
                        events,
                        tick,
                        now,
                        DisasterEventKind.ChainTriggered,
                        overheat,
                        "fire.reactor_overheat",
                        "Пожар в энергоотсеке перегрел реактор: цепочка «пожар → перегрев».",
                        compartment.Fire,
                        ShipCompartmentKind.Reactor);
                    EmitNotification(
                        notifications,
                        tick,
                        now,
                        "chain.fire_overheat",
                        "Пожар добрался до реактора: перегрев неизбежен.",
                        DisasterAlarmLevel.Critical,
                        overheat);
                }
                else
                {
                    instance.ChainFired = true;
                    EmitEvent(
                        events,
                        tick,
                        now,
                        DisasterEventKind.ChainTriggered,
                        instance,
                        "fire.reactor_overheat.blocked",
                        "Лимит активных бедствий не позволил запустить цепочку «пожар → перегрев».",
                        compartment.Fire);
                }
            }
            else if (instance.Kind == DisasterKind.HullBreach && !instance.ChainFired)
            {
                CompartmentState compartment = state.GetCompartment(instance.Compartment);
                if (compartment.Oxygen <= config.OxygenChainThreshold + Epsilon)
                {
                    instance.ChainFired = true;
                    EmitEvent(
                        events,
                        tick,
                        now,
                        DisasterEventKind.ChainTriggered,
                        instance,
                        "hull_breach.oxygen_depletion",
                        $"Кислородное голодание в отсеке: {DisasterCatalog.CompartmentTitle(instance.Compartment)} (O2 {compartment.Oxygen:0.0}%).",
                        compartment.Oxygen);
                    EmitNotification(
                        notifications,
                        tick,
                        now,
                        "chain.breach_oxygen",
                        $"Кислородное голодание: {DisasterCatalog.CompartmentTitle(instance.Compartment)}.",
                        DisasterAlarmLevel.Critical,
                        instance);
                }
            }
        }
    }

    private static void UpdateEscalations(
        ShipSystemsState state,
        DisasterConfig config,
        long tick,
        double now,
        List<DisasterEvent> events,
        List<DisasterNotification> notifications)
    {
        List<DisasterInstance> active = state.ActiveList;
        for (int i = 0; i < active.Count; i++)
        {
            DisasterInstance instance = active[i];
            if (!instance.IsActive)
            {
                continue;
            }

            DisasterDefinition definition = instance.Definition;
            double metric = ComputeEscalationMetric(state, instance);
            if (metric >= definition.CriticalThreshold - Epsilon && instance.EscalationStage < 2)
            {
                instance.EscalationStage = 2;
                string code = definition.Id + ".critical";
                string text = $"Критическая эскалация: {definition.Title} ({DisasterCatalog.CompartmentTitle(instance.Compartment)}).";
                EmitEvent(events, tick, now, DisasterEventKind.Escalated, instance, code, text, metric);
                EmitNotification(notifications, tick, now, "disaster.critical", text, DisasterAlarmLevel.Critical, instance);
            }
            else if (metric >= definition.WarningThreshold - Epsilon && instance.EscalationStage < 1)
            {
                instance.EscalationStage = 1;
                string code = definition.Id + ".warning";
                string text = $"Предупреждение: {definition.Title} ({DisasterCatalog.CompartmentTitle(instance.Compartment)}).";
                EmitEvent(events, tick, now, DisasterEventKind.Escalated, instance, code, text, metric);
                EmitNotification(notifications, tick, now, "disaster.warning", text, DisasterAlarmLevel.Warning, instance);
            }
        }
    }

    private static void ResolveDisasters(
        ShipSystemsState state,
        DisasterConfig config,
        long tick,
        double now,
        List<DisasterEvent> events,
        List<DisasterNotification> notifications)
    {
        List<DisasterInstance> active = state.ActiveList;
        List<DisasterInstance>? resolved = null;
        for (int i = 0; i < active.Count; i++)
        {
            DisasterInstance instance = active[i];
            if (!instance.IsActive)
            {
                continue;
            }

            string? resolvedCode = null;
            string? resolvedText = null;
            double resolvedValue = 0.0;
            CompartmentState compartment = state.GetCompartment(instance.Compartment);
            DisasterDefinition definition = instance.Definition;

            switch (instance.Kind)
            {
                case DisasterKind.ReactorOverheat:
                    if (compartment.Destroyed)
                    {
                        resolvedCode = "compartment_lost";
                        resolvedText = "Реакторный отсек разрушен: перегрев больше не имеет значения.";
                    }
                    else if (state.ReactorHeat <= config.OverheatSafeHeat + Epsilon)
                    {
                        resolvedCode = "cooled";
                        resolvedText = "Реактор остыл: перегрев устранён.";
                        resolvedValue = state.ReactorHeat;
                    }

                    break;
                case DisasterKind.HullBreach:
                    if (compartment.Destroyed)
                    {
                        resolvedCode = "compartment_lost";
                        resolvedText = "Отсек разрушен: пробоина списана вместе с отсеком.";
                    }
                    else if (instance.ContainmentProgress >= 1.0 - Epsilon)
                    {
                        resolvedCode = "sealed";
                        resolvedText = "Пробоина заварена: контур герметичен.";
                        compartment.Integrity = Math.Clamp(
                            compartment.Integrity + config.BreachSealIntegrityRestore,
                            0.0,
                            100.0);
                        resolvedValue = 1.0;
                    }

                    break;
                case DisasterKind.GravityFailure:
                    if (state.GravityLevel >= 100.0 - Epsilon)
                    {
                        resolvedCode = "restored";
                        resolvedText = "Гравитационный контур восстановлен.";
                        resolvedValue = state.GravityLevel;
                    }

                    break;
                case DisasterKind.Fire:
                    if (compartment.Destroyed)
                    {
                        resolvedCode = "compartment_lost";
                        resolvedText = "Отсек разрушен: пожар прекратился сам.";
                    }
                    else if (compartment.Fire <= Epsilon)
                    {
                        resolvedCode = "extinguished";
                        resolvedText = "Пожар потушен.";
                        resolvedValue = 0.0;
                    }

                    break;
                case DisasterKind.MeteorBarrage:
                    if (instance.ElapsedSeconds >= definition.DurationSeconds - Epsilon)
                    {
                        resolvedCode = "passed";
                        resolvedText = "Метеоритный обстрел закончился.";
                        resolvedValue = instance.ElapsedSeconds;
                    }

                    break;
                case DisasterKind.RadiationFlash:
                    if (instance.ElapsedSeconds >= definition.DurationSeconds - Epsilon)
                    {
                        resolvedCode = "passed";
                        resolvedText = "Радиационная вспышка прошла; фон спадает.";
                        resolvedValue = instance.ElapsedSeconds;
                    }

                    break;
            }

            if (resolvedCode is null)
            {
                continue;
            }

            resolved ??= new List<DisasterInstance>();
            resolved.Add(instance);
            state.ResolvedCount++;
            string message = resolvedText ?? "Бедствие завершено.";
            EmitEvent(
                events,
                tick,
                now,
                DisasterEventKind.Resolved,
                instance,
                "resolved." + resolvedCode,
                message,
                resolvedValue);
            EmitNotification(
                notifications,
                tick,
                now,
                "disaster.resolved",
                $"{definition.Title}: {message}",
                DisasterAlarmLevel.Caution,
                instance);
        }

        if (resolved is null)
        {
            return;
        }

        for (int i = 0; i < resolved.Count; i++)
        {
            active.Remove(resolved[i]);
        }
    }

    private static void UpdateShipStatus(
        ShipSystemsState state,
        DisasterConfig config,
        long tick,
        double now,
        List<DisasterEvent> events,
        List<DisasterNotification> notifications)
    {
        double hull = state.OverallHullIntegrity;
        ShipStatus next = hull <= config.EvacuationHullThreshold + Epsilon
            ? ShipStatus.Evacuated
            : hull <= config.CriticalHullThreshold + Epsilon
                ? ShipStatus.Critical
                : hull <= config.DamagedHullThreshold + Epsilon
                    ? ShipStatus.Damaged
                    : ShipStatus.Operational;

        if (next == state.Status)
        {
            return;
        }

        ShipStatus previous = state.Status;
        state.Status = next;
        string statusCode = StatusCode(next);
        string statusTitle = StatusTitle(next);
        EmitEvent(
            events,
            tick,
            now,
            DisasterEventKind.ShipStatusChanged,
            null,
            "ship.status." + statusCode,
            $"Статус корабля: {statusTitle}.",
            (double)(int)next);
        EmitNotification(
            notifications,
            tick,
            now,
            "ship.status",
            $"Статус корабля: {statusTitle}.",
            next == ShipStatus.Operational ? DisasterAlarmLevel.Caution : DisasterAlarmLevel.Warning,
            null,
            null);

        if (next == ShipStatus.Evacuated && previous != ShipStatus.Evacuated)
        {
            state.EvacuationsOrdered++;
            string text = "Отдан приказ об эвакуации. Экипаж покидает корабль; смена завершается без жёсткой смерти.";
            EmitEvent(
                events,
                tick,
                now,
                DisasterEventKind.EvacuationOrdered,
                null,
                "evacuation.ordered",
                text,
                hull);
            EmitNotification(
                notifications,
                tick,
                now,
                "evacuation.ordered",
                text,
                DisasterAlarmLevel.Critical,
                null,
                null);
        }
    }

    internal static string StatusCode(ShipStatus status) => status switch
    {
        ShipStatus.Operational => "operational",
        ShipStatus.Damaged => "damaged",
        ShipStatus.Critical => "critical",
        ShipStatus.Evacuated => "evacuated",
        _ => "unknown",
    };

    internal static string StatusTitle(ShipStatus status) => status switch
    {
        ShipStatus.Operational => "Норма",
        ShipStatus.Damaged => "Повреждён",
        ShipStatus.Critical => "Критическое состояние",
        ShipStatus.Evacuated => "Эвакуация",
        _ => "Неизвестно",
    };
}
