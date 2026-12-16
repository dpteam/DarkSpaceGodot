using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Disasters;

/// <summary>
/// Детерминированная подсистема бедствий «Течи» Phase 0: фиксированный шаг
/// <see cref="Step(ShipSystemsState, IReadOnlyList{CrewCommand}?, double, DisasterContext)"/>,
/// действия экипажа, распространение/затухание эффектов, цепочки и восстановление.
/// </summary>
/// <remarks>
/// <para>
/// Модуль полностью автономен: не зависит от движка, <c>WorldSimulation</c>, снимка и сети.
/// Время задаётся шагом <c>dt</c> и счётчиком <see cref="ShipSystemsState.Tick"/>; системные часы
/// и недетерминированный ГСЧ не используются. Случайность только детерминированная:
/// <see cref="DisasterSeeds"/> и <see cref="Utils.DeterministicRandom"/>.
/// </para>
/// <para>
/// Порядок шага: команды экипажа → таймеры/телеграфы → реактор → гравитация → отсеки →
/// метеоритный обстрел → цепочки → эскалация → завершение бедствий → статус/эвакуация →
/// тревоги. Все эффекты — данные (<see cref="DisasterEvent"/>, <see cref="DisasterNotification"/>,
/// <see cref="DisasterAlarm"/>).
/// </para>
/// </remarks>
public static partial class DisasterSystem
{
    private const double Epsilon = 1e-9;

    /// <summary>Создаёт начальное состояние корабля с номинальными отсеками и системами.</summary>
    /// <param name="config">Настройки; <see langword="null"/> — по умолчанию.</param>
    public static ShipSystemsState CreateState(DisasterConfig? config = null) => new(config ?? new DisasterConfig());

    /// <summary>
    /// Запускает бедствие вручную/скриптом (минуя кулдауны и редкость, но с соблюдением лимита активных).
    /// </summary>
    /// <param name="state">Состояние корабля.</param>
    /// <param name="kind">Тип бедствия.</param>
    /// <param name="severity">Тяжесть (клампится в допустимый диапазон определения).</param>
    /// <param name="compartment">Отсек (должен входить в маску определения).</param>
    /// <param name="source">Источник запуска; по умолчанию <see cref="DisasterSource.Script"/>.</param>
    /// <returns>Созданный экземпляр бедствия.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если тип/тяжесть/отсек не определены.</exception>
    /// <exception cref="ArgumentException">Если отсек недопустим для данного бедствия.</exception>
    /// <exception cref="InvalidOperationException">Если достигнут лимит активных бедствий.</exception>
    public static DisasterInstance Trigger(
        ShipSystemsState state,
        DisasterKind kind,
        DisasterSeverity severity,
        ShipCompartmentKind compartment,
        DisasterSource source = DisasterSource.Script)
    {
        ValidateTriggerArguments(state, kind, severity, compartment);
        DisasterDefinition definition = DisasterCatalog.Get(kind);
        if ((DisasterCatalog.ToMask(compartment) & definition.Compartments) == 0)
        {
            throw new ArgumentException("Отсек недопустим для данного типа бедствия.", nameof(compartment));
        }

        if (!TryStartDisaster(state, kind, severity, compartment, source, state.Tick, state.ElapsedSeconds, out DisasterInstance? instance)
            || instance is null)
        {
            throw new InvalidOperationException("Достигнут лимит одновременно активных бедствий.");
        }

        return instance;
    }

    /// <summary>
    /// Пытается запустить бедствие вручную/скриптом; возвращает <see langword="false"/> при лимите активных.
    /// </summary>
    /// <param name="state">Состояние корабля.</param>
    /// <param name="kind">Тип бедствия.</param>
    /// <param name="severity">Тяжесть (клампится в допустимый диапазон).</param>
    /// <param name="compartment">Отсек (должен входить в маску определения).</param>
    /// <param name="instance">Созданный экземпляр или <see langword="null"/>.</param>
    /// <param name="source">Источник запуска; по умолчанию <see cref="DisasterSource.Script"/>.</param>
    public static bool TryTrigger(
        ShipSystemsState state,
        DisasterKind kind,
        DisasterSeverity severity,
        ShipCompartmentKind compartment,
        out DisasterInstance? instance,
        DisasterSource source = DisasterSource.Script)
    {
        ValidateTriggerArguments(state, kind, severity, compartment);
        DisasterDefinition definition = DisasterCatalog.Get(kind);
        if ((DisasterCatalog.ToMask(compartment) & definition.Compartments) == 0)
        {
            throw new ArgumentException("Отсек недопустим для данного типа бедствия.", nameof(compartment));
        }

        return TryStartDisaster(state, kind, severity, compartment, source, state.Tick, state.ElapsedSeconds, out instance);
    }

    /// <summary>
    /// Выполняет один детерминированный шаг подсистемы бедствий.
    /// </summary>
    /// <param name="state">Состояние корабля (изменяется на месте).</param>
    /// <param name="commands">Команды экипажа на этот шаг или <see langword="null"/>.</param>
    /// <param name="dt">Длительность шага, секунды (≥ 0, конечная).</param>
    /// <param name="context">Сиды и внешние условия; нормализуется внутри.</param>
    /// <returns>События, уведомления, тревоги и результаты команд шага.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="dt"/> отрицателен или не конечен.</exception>
    public static DisasterStepResult Step(
        ShipSystemsState state,
        IReadOnlyList<CrewCommand>? commands,
        double dt,
        DisasterContext context)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!double.IsFinite(dt) || dt < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(dt), dt, "Шаг времени должен быть конечным и неотрицательным.");
        }

        DisasterConfig config = state.Config;
        DisasterContext ctx = context.Normalize();
        long tick = state.Tick;
        double now = state.ElapsedSeconds;
        ulong root = DisasterSeeds.Root(ctx.WorldSeed, config.ContentVersion, config.RulesetVersion);
        var events = new List<DisasterEvent>();
        var notifications = new List<DisasterNotification>();
        var commandResults = new List<DisasterCommandResult>();

        SanitizeState(state);

        // Таймеры действий уменьшаются в начале шага, чтобы не «съедать» время в том же шаге,
        // где действие было выдано.
        if (dt > 0.0)
        {
            state.HeatDumpCooldownRemaining = Math.Max(0.0, state.HeatDumpCooldownRemaining - dt);
            for (int i = 0; i < state.CompartmentArray.Length; i++)
            {
                CompartmentState compartment = state.CompartmentArray[i];
                compartment.ShieldingRemainingSeconds = Math.Max(0.0, compartment.ShieldingRemainingSeconds - dt);
            }
        }

        if (commands is not null)
        {
            for (int i = 0; i < commands.Count; i++)
            {
                CrewCommand? command = commands[i];
                if (command is null)
                {
                    var rejected = new DisasterCommandResult(
                        (DisasterActionKind)(-1),
                        ShipCompartmentKind.Bridge,
                        false,
                        DisasterActionFailReason.UnknownAction,
                        "unknown-action",
                        "Пустая команда экипажа.");
                    commandResults.Add(rejected);
                    events.Add(new DisasterEvent(
                        tick,
                        now,
                        DisasterEventKind.ActionRejected,
                        0,
                        null,
                        null,
                        rejected.Code,
                        rejected.Message,
                        0.0));
                    continue;
                }

                DisasterCommandResult result = ExecuteCommand(state, command, dt, config, tick, now, events, notifications);
                commandResults.Add(result);
                events.Add(new DisasterEvent(
                    tick,
                    now,
                    result.Accepted ? DisasterEventKind.ActionApplied : DisasterEventKind.ActionRejected,
                    0,
                    null,
                    ShipLayout.IsValid(command.Compartment) ? command.Compartment : null,
                    result.Code,
                    result.Message,
                    0.0));
            }
        }

        AdvanceDisasterTimers(state, config, dt, tick, now, events, notifications);
        UpdateReactor(state, config, ctx, dt, tick, now, events, notifications);
        UpdateGravity(state, config, dt, tick, now, events, notifications);
        UpdateCompartments(state, config, dt, tick, now, events, notifications);
        UpdateMeteorBarrages(state, config, ctx, dt, root, tick, now, events, notifications);
        UpdateChains(state, config, ctx, tick, now, events, notifications);
        UpdateEscalations(state, config, tick, now, events, notifications);
        ResolveDisasters(state, config, tick, now, events, notifications);
        UpdateShipStatus(state, config, tick, now, events, notifications);

        SanitizeState(state);
        IReadOnlyList<DisasterAlarm> alarms = BuildAlarms(state);
        state.Tick = tick + 1;
        double nextElapsed = now + dt;
        state.ElapsedSeconds = double.IsFinite(nextElapsed) && nextElapsed >= 0.0 ? nextElapsed : now;

        return new DisasterStepResult(
            tick,
            state.ElapsedSeconds,
            state.Status,
            commandResults,
            events,
            notifications,
            alarms,
            state.ActiveList.Count);
    }

    internal static bool TryStartDisaster(
        ShipSystemsState state,
        DisasterKind kind,
        DisasterSeverity severity,
        ShipCompartmentKind compartment,
        DisasterSource source,
        long tick,
        double now,
        out DisasterInstance? instance)
    {
        instance = null;
        if (state.ActiveList.Count >= state.Config.MaxActiveDisasters)
        {
            return false;
        }

        DisasterDefinition definition = DisasterCatalog.Get(kind);
        if ((DisasterCatalog.ToMask(compartment) & definition.Compartments) == 0)
        {
            return false;
        }

        DisasterSeverity effectiveSeverity = ClampSeverity(definition, severity);
        var created = new DisasterInstance(
            state.NextInstanceId,
            kind,
            effectiveSeverity,
            compartment,
            source,
            DisasterPhase.Telegraphing,
            tick < 0 ? 0 : tick,
            now < 0.0 || !double.IsFinite(now) ? 0.0 : now,
            definition.TelegraphSeconds,
            announced: false);
        state.NextInstanceId++;
        state.SpawnCount++;
        state.LastSpawnedKind = kind;
        ApplyCooldown(state, definition, now);
        state.ActiveList.Add(created);
        instance = created;
        return true;
    }

    internal static bool TryStartActiveDisaster(
        ShipSystemsState state,
        DisasterKind kind,
        DisasterSeverity severity,
        ShipCompartmentKind compartment,
        DisasterSource source,
        long tick,
        double now,
        out DisasterInstance? instance)
    {
        instance = null;
        if (state.ActiveList.Count >= state.Config.MaxActiveDisasters)
        {
            return false;
        }

        DisasterDefinition definition = DisasterCatalog.Get(kind);
        if ((DisasterCatalog.ToMask(compartment) & definition.Compartments) == 0)
        {
            return false;
        }

        DisasterSeverity effectiveSeverity = ClampSeverity(definition, severity);
        var created = new DisasterInstance(
            state.NextInstanceId,
            kind,
            effectiveSeverity,
            compartment,
            source,
            DisasterPhase.Active,
            tick < 0 ? 0 : tick,
            now < 0.0 || !double.IsFinite(now) ? 0.0 : now,
            telegraphRemainingSeconds: 0.0,
            announced: true);
        state.NextInstanceId++;
        state.SpawnCount++;
        state.LastSpawnedKind = kind;
        ApplyCooldown(state, definition, now);
        state.ActiveList.Add(created);
        instance = created;
        return true;
    }

    internal static DisasterSeverity ClampSeverity(DisasterDefinition definition, DisasterSeverity severity)
    {
        int value = (int)severity;
        int min = (int)definition.MinSeverity;
        int max = (int)definition.MaxSeverity;
        if (value < min)
        {
            value = min;
        }
        else if (value > max)
        {
            value = max;
        }

        return (DisasterSeverity)value;
    }

    /// <summary>Ищет активный/телеграфируемый экземпляр бедствия заданного типа и отсека.</summary>
    /// <param name="state">Состояние корабля.</param>
    /// <param name="kind">Тип бедствия.</param>
    /// <param name="compartment">Отсек или <see langword="null"/> — любой отсек.</param>
    /// <returns>Первый подходящий экземпляр или <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static DisasterInstance? FindActiveDisaster(
        ShipSystemsState state,
        DisasterKind kind,
        ShipCompartmentKind? compartment = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        List<DisasterInstance> active = state.ActiveList;
        for (int i = 0; i < active.Count; i++)
        {
            DisasterInstance instance = active[i];
            if (instance.Kind == kind && (compartment is null || instance.Compartment == compartment.Value))
            {
                return instance;
            }
        }

        return null;
    }

    internal static DisasterInstance? FindActiveDisaster(
        ShipSystemsState state,
        DisasterKind kind,
        ShipCompartmentKind compartment,
        bool onlyActivePhase)
    {
        List<DisasterInstance> active = state.ActiveList;
        for (int i = 0; i < active.Count; i++)
        {
            DisasterInstance instance = active[i];
            if (instance.Kind == kind
                && instance.Compartment == compartment
                && (!onlyActivePhase || instance.IsActive))
            {
                return instance;
            }
        }

        return null;
    }

    internal static bool HasActiveDisaster(ShipSystemsState state, DisasterKind kind, ShipCompartmentKind? compartment = null)
    {
        List<DisasterInstance> active = state.ActiveList;
        for (int i = 0; i < active.Count; i++)
        {
            DisasterInstance instance = active[i];
            if (instance.Kind == kind && (compartment is null || instance.Compartment == compartment.Value))
            {
                return true;
            }
        }

        return false;
    }

    private static void ApplyCooldown(ShipSystemsState state, DisasterDefinition definition, double now)
    {
        double until = now + definition.CooldownSeconds;
        if (!double.IsFinite(until) || until < 0.0)
        {
            until = 0.0;
        }

        if (until > state.CooldownUntilSecond(definition.Kind))
        {
            state.SetCooldownUntilSecond(definition.Kind, until);
        }
    }

    private static void ValidateTriggerArguments(
        ShipSystemsState state,
        DisasterKind kind,
        DisasterSeverity severity,
        ShipCompartmentKind compartment)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный тип бедствия.");
        }

        if (!Enum.IsDefined(severity))
        {
            throw new ArgumentOutOfRangeException(nameof(severity), severity, "Неизвестная тяжесть бедствия.");
        }

        if (!ShipLayout.IsValid(compartment))
        {
            throw new ArgumentOutOfRangeException(nameof(compartment), compartment, "Неизвестный отсек корабля.");
        }
    }

    private static DisasterCommandResult ExecuteCommand(
        ShipSystemsState state,
        CrewCommand command,
        double dt,
        DisasterConfig config,
        long tick,
        double now,
        List<DisasterEvent> events,
        List<DisasterNotification> notifications)
    {
        if (!Enum.IsDefined(command.Action))
        {
            return Reject(command, DisasterActionFailReason.UnknownAction);
        }

        if (!ShipLayout.IsValid(command.Compartment))
        {
            return Reject(command, DisasterActionFailReason.InvalidCompartment);
        }

        switch (command.Action)
        {
            case DisasterActionKind.SealCompartment:
            {
                CompartmentState compartment = state.GetCompartment(command.Compartment);
                if (compartment.Destroyed)
                {
                    return Reject(command, DisasterActionFailReason.CompartmentDestroyed);
                }

                if (compartment.Sealed)
                {
                    return Reject(command, DisasterActionFailReason.AlreadySealed);
                }

                compartment.Sealed = true;
                string text = $"Переборка перекрыта: {DisasterCatalog.CompartmentTitle(command.Compartment)} изолирован.";
                notifications.Add(new DisasterNotification(tick, now, "action.seal", text, DisasterAlarmLevel.Caution, 0, command.Compartment));
                return Accept(command, text);
            }

            case DisasterActionKind.DumpHeat:
            {
                CompartmentState reactor = state.GetCompartment(ShipCompartmentKind.Reactor);
                if (reactor.Destroyed)
                {
                    return Reject(command, DisasterActionFailReason.CompartmentDestroyed);
                }

                if (state.ReactorPower <= Epsilon)
                {
                    return Reject(command, DisasterActionFailReason.NoPower);
                }

                if (reactor.Sealed)
                {
                    return Reject(command, DisasterActionFailReason.ValveClosed);
                }

                if (state.HeatDumpCooldownRemaining > Epsilon)
                {
                    return Reject(command, DisasterActionFailReason.Cooldown);
                }

                double before = state.ReactorHeat;
                state.ReactorHeat = Math.Clamp(state.ReactorHeat - config.HeatDumpAmount, 0.0, 100.0);
                double dumped = before - state.ReactorHeat;
                state.HeatDumpCooldownRemaining = config.HeatDumpCooldownSeconds;
                string text = $"Аварийный сброс тепла: −{dumped:0.0}%.";
                events.Add(new DisasterEvent(
                    tick,
                    now,
                    DisasterEventKind.HeatDumped,
                    0,
                    DisasterKind.ReactorOverheat,
                    ShipCompartmentKind.Reactor,
                    "heat.dumped",
                    text,
                    dumped));
                notifications.Add(new DisasterNotification(tick, now, "action.heat_dump", text, DisasterAlarmLevel.Caution, 0, ShipCompartmentKind.Reactor));
                return Accept(command, text);
            }

            case DisasterActionKind.ScramReactor:
            {
                CompartmentState reactor = state.GetCompartment(ShipCompartmentKind.Reactor);
                if (reactor.Destroyed)
                {
                    return Reject(command, DisasterActionFailReason.CompartmentDestroyed);
                }

                if (state.ReactorScrammed)
                {
                    return Reject(command, DisasterActionFailReason.AlreadyScrammed);
                }

                state.ReactorScrammed = true;
                state.ReactorPower = 0.0;
                string text = "Реактор заглушен: энергия снята, нагрев прекращён.";
                events.Add(new DisasterEvent(
                    tick,
                    now,
                    DisasterEventKind.ReactorScrammed,
                    0,
                    null,
                    ShipCompartmentKind.Reactor,
                    "reactor.scrammed",
                    text,
                    0.0));
                notifications.Add(new DisasterNotification(tick, now, "action.scram", text, DisasterAlarmLevel.Warning, 0, ShipCompartmentKind.Reactor));
                return Accept(command, text);
            }

            case DisasterActionKind.RestartReactor:
            {
                CompartmentState reactor = state.GetCompartment(ShipCompartmentKind.Reactor);
                if (reactor.Destroyed)
                {
                    return Reject(command, DisasterActionFailReason.CompartmentDestroyed);
                }

                if (!state.ReactorScrammed)
                {
                    return Reject(command, DisasterActionFailReason.ReactorNotScrammed);
                }

                if (state.ReactorHeat > config.ReactorRestartMaxHeat + Epsilon)
                {
                    return Reject(command, DisasterActionFailReason.ReactorTooHot);
                }

                state.ReactorScrammed = false;
                state.ReactorPower = 100.0;
                string text = "Реактор запущен: энергия вернулась на шину.";
                events.Add(new DisasterEvent(
                    tick,
                    now,
                    DisasterEventKind.ReactorRestarted,
                    0,
                    null,
                    ShipCompartmentKind.Reactor,
                    "reactor.restarted",
                    text,
                    0.0));
                notifications.Add(new DisasterNotification(tick, now, "action.restart_reactor", text, DisasterAlarmLevel.Caution, 0, ShipCompartmentKind.Reactor));
                return Accept(command, text);
            }

            case DisasterActionKind.Extinguish:
            {
                CompartmentState compartment = state.GetCompartment(command.Compartment);
                if (compartment.Destroyed)
                {
                    return Reject(command, DisasterActionFailReason.CompartmentDestroyed);
                }

                if (compartment.Fire <= Epsilon)
                {
                    return Reject(command, DisasterActionFailReason.NoFire);
                }

                double amount = config.ExtinguishRatePerSecond * dt;
                compartment.Fire = Math.Clamp(compartment.Fire - amount, 0.0, 100.0);
                string text = $"Тушение пожара: {DisasterCatalog.CompartmentTitle(command.Compartment)}.";
                return Accept(command, text);
            }

            case DisasterActionKind.EmergencyOxygen:
            {
                CompartmentState compartment = state.GetCompartment(command.Compartment);
                if (compartment.Destroyed)
                {
                    return Reject(command, DisasterActionFailReason.CompartmentDestroyed);
                }

                if (state.ReactorPower <= Epsilon)
                {
                    return Reject(command, DisasterActionFailReason.NoPower);
                }

                if (compartment.Oxygen >= 100.0 - Epsilon)
                {
                    return Reject(command, DisasterActionFailReason.NotNeeded);
                }

                double step = config.EmergencyOxygenRatePerSecond * dt;
                compartment.Oxygen = Math.Clamp(compartment.Oxygen + step, 0.0, 100.0);
                compartment.Pressure = Math.Clamp(compartment.Pressure + step * 0.5, 0.0, 100.0);
                string text = $"Аварийная подача кислорода: {DisasterCatalog.CompartmentTitle(command.Compartment)}.";
                return Accept(command, text);
            }

            case DisasterActionKind.WeldBreach:
            {
                CompartmentState compartment = state.GetCompartment(command.Compartment);
                if (compartment.Destroyed)
                {
                    return Reject(command, DisasterActionFailReason.CompartmentDestroyed);
                }

                DisasterInstance? breach = FindActiveDisaster(state, DisasterKind.HullBreach, command.Compartment, onlyActivePhase: true);
                if (breach is null)
                {
                    return Reject(command, DisasterActionFailReason.NoBreach);
                }

                if (state.ReactorPower <= Epsilon)
                {
                    return Reject(command, DisasterActionFailReason.NoPower);
                }

                breach.ContainmentProgress = Math.Clamp(
                    breach.ContainmentProgress + (config.WeldBreachRatePerSecond * dt),
                    0.0,
                    1.0);
                string text = $"Заваривание пробоины: {breach.ContainmentProgress * 100.0:0}%.";
                return Accept(command, text);
            }

            case DisasterActionKind.RepairCompartment:
            {
                CompartmentState compartment = state.GetCompartment(command.Compartment);
                if (compartment.Destroyed)
                {
                    return Reject(command, DisasterActionFailReason.CompartmentDestroyed);
                }

                if (state.ReactorPower <= Epsilon)
                {
                    return Reject(command, DisasterActionFailReason.NoPower);
                }

                if (compartment.Integrity >= 100.0 - Epsilon)
                {
                    return Reject(command, DisasterActionFailReason.NotNeeded);
                }

                compartment.Integrity = Math.Clamp(compartment.Integrity + (config.RepairIntegrityRatePerSecond * dt), 0.0, 100.0);
                string text = $"Ремонт отсека: {DisasterCatalog.CompartmentTitle(command.Compartment)}.";
                return Accept(command, text);
            }

            case DisasterActionKind.Dosimetry:
            {
                CompartmentState compartment = state.GetCompartment(command.Compartment);
                if (compartment.Destroyed)
                {
                    return Reject(command, DisasterActionFailReason.CompartmentDestroyed);
                }

                double maxRadiation = 0.0;
                for (int i = 0; i < state.CompartmentArray.Length; i++)
                {
                    if (state.CompartmentArray[i].Radiation > maxRadiation)
                    {
                        maxRadiation = state.CompartmentArray[i].Radiation;
                    }
                }

                state.LastDosimetryReading = maxRadiation;
                state.LastDosimetryTick = tick;
                compartment.ShieldingRemainingSeconds = Math.Max(compartment.ShieldingRemainingSeconds, config.DosimetryShieldingSeconds);
                string text = $"Дозиметрия: {DisasterCatalog.CompartmentTitle(command.Compartment)} — {compartment.Radiation:0.0}, максимум по борту {maxRadiation:0.0}.";
                events.Add(new DisasterEvent(
                    tick,
                    now,
                    DisasterEventKind.DosimetryCompleted,
                    0,
                    DisasterKind.RadiationFlash,
                    command.Compartment,
                    "dosimetry.reading",
                    text,
                    maxRadiation));
                notifications.Add(new DisasterNotification(tick, now, "action.dosimetry", text, DisasterAlarmLevel.Caution, 0, command.Compartment));
                return Accept(command, text);
            }

            case DisasterActionKind.RestartGravity:
            {
                CompartmentState compartment = state.GetCompartment(command.Compartment);
                if (compartment.Destroyed)
                {
                    return Reject(command, DisasterActionFailReason.CompartmentDestroyed);
                }

                if (state.ReactorPower <= Epsilon)
                {
                    return Reject(command, DisasterActionFailReason.NoPower);
                }

                bool gravityFailureExists = HasActiveDisaster(state, DisasterKind.GravityFailure);
                if (state.GravityLevel >= 100.0 - Epsilon && !gravityFailureExists)
                {
                    return Reject(command, DisasterActionFailReason.NotNeeded);
                }

                if (state.GravityRestartRemainingSeconds > Epsilon)
                {
                    return Reject(command, DisasterActionFailReason.AlreadyInProgress);
                }

                state.GravityRestartRemainingSeconds = config.GravityRestartSeconds;
                string text = "Перезапуск гравитационного контура запущен.";
                events.Add(new DisasterEvent(
                    tick,
                    now,
                    DisasterEventKind.GravityRestartStarted,
                    0,
                    DisasterKind.GravityFailure,
                    command.Compartment,
                    "gravity.restart_started",
                    text,
                    config.GravityRestartSeconds));
                notifications.Add(new DisasterNotification(tick, now, "action.restart_gravity", text, DisasterAlarmLevel.Caution, 0, command.Compartment));
                return Accept(command, text);
            }

            default:
                return Reject(command, DisasterActionFailReason.UnknownAction);
        }
    }

    private static DisasterCommandResult Accept(CrewCommand command, string message)
        => new(
            command.Action,
            command.Compartment,
            true,
            DisasterActionFailReason.None,
            DisasterCatalog.ActionCode(command.Action),
            message);

    private static DisasterCommandResult Reject(CrewCommand command, DisasterActionFailReason reason)
        => new(
            command.Action,
            command.Compartment,
            false,
            reason,
            DisasterCommandResult.ReasonCode(reason),
            RejectMessage(reason, command.Action));

    private static string RejectMessage(DisasterActionFailReason reason, DisasterActionKind action)
    {
        string actionTitle = DisasterCatalog.ActionTitle(action);
        return reason switch
        {
            DisasterActionFailReason.UnknownAction => $"Неизвестное действие: {actionTitle}.",
            DisasterActionFailReason.InvalidCompartment => $"Недопустимый отсек для действия «{actionTitle}».",
            DisasterActionFailReason.CompartmentDestroyed => $"Отсек разрушен: «{actionTitle}» невозможно.",
            DisasterActionFailReason.NoPower => $"Нет энергии: «{actionTitle}» недоступно при заглушенном/разрушенном реакторе.",
            DisasterActionFailReason.ValveClosed => "Клапан контура охлаждения перекрыт: сброс тепла невозможен.",
            DisasterActionFailReason.AlreadySealed => "Клапан/переборка уже перекрыты.",
            DisasterActionFailReason.NoFire => "В отсеке нет пожара.",
            DisasterActionFailReason.NoBreach => "В отсеке нет активной пробоины.",
            DisasterActionFailReason.AlreadyScrammed => "Реактор уже заглушен.",
            DisasterActionFailReason.ReactorNotScrammed => "Реактор не заглушен.",
            DisasterActionFailReason.ReactorTooHot => "Реактор слишком горяч для запуска.",
            DisasterActionFailReason.Cooldown => "Действие ещё на кулдауне.",
            DisasterActionFailReason.AlreadyInProgress => "Перезапуск уже выполняется.",
            DisasterActionFailReason.NotNeeded => "Действие сейчас не требуется.",
            DisasterActionFailReason.NoDisaster => "Нет подходящего активного бедствия.",
            _ => $"Действие отклонено: {actionTitle}.",
        };
    }
}
