using System;
using System.Collections.Generic;
using System.IO;

namespace DarkSpace.Core.Disasters;

/// <summary>Сериализация, восстановление и санитизация состояния подсистемы бедствий Phase 0.</summary>
public static partial class DisasterSystem
{
    /// <summary>Создаёт DTO сохраняемого состояния подсистемы бедствий.</summary>
    /// <param name="state">Состояние корабля.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static DisasterSaveState CaptureSave(ShipSystemsState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        DisasterConfig config = state.Config;

        var compartments = new List<DisasterSaveState.CompartmentSaveData>(ShipLayout.CompartmentCount);
        for (int i = 0; i < state.CompartmentArray.Length; i++)
        {
            CompartmentState compartment = state.CompartmentArray[i];
            compartments.Add(new DisasterSaveState.CompartmentSaveData
            {
                Kind = compartment.Kind,
                Integrity = compartment.Integrity,
                Pressure = compartment.Pressure,
                Oxygen = compartment.Oxygen,
                Temperature = compartment.Temperature,
                Radiation = compartment.Radiation,
                Fire = compartment.Fire,
                Sealed = compartment.Sealed,
                ShieldingRemainingSeconds = compartment.ShieldingRemainingSeconds,
            });
        }

        List<DisasterInstance> active = state.ActiveList;
        var activeData = new List<DisasterSaveState.DisasterInstanceSaveData>(active.Count);
        for (int i = 0; i < active.Count; i++)
        {
            DisasterInstance instance = active[i];
            activeData.Add(new DisasterSaveState.DisasterInstanceSaveData
            {
                InstanceId = instance.InstanceId,
                Kind = instance.Kind,
                Severity = instance.Severity,
                Compartment = instance.Compartment,
                Source = instance.Source,
                Phase = instance.Phase,
                StartedAtTick = instance.StartedAtTick,
                StartedAtSecond = instance.StartedAtSecond,
                TelegraphRemainingSeconds = instance.TelegraphRemainingSeconds,
                ElapsedSeconds = instance.ElapsedSeconds,
                ContainmentProgress = instance.ContainmentProgress,
                EscalationStage = instance.EscalationStage,
                ChainFired = instance.ChainFired,
                Announced = instance.Announced,
                ImpactTimerSeconds = instance.ImpactTimerSeconds,
                ImpactIndex = instance.ImpactIndex,
            });
        }

        var cooldowns = new List<DisasterSaveState.DisasterCooldownSaveData>();
        for (int i = 0; i < ShipSystemsState.DisasterKindCount; i++)
        {
            var kind = (DisasterKind)i;
            double until = state.CooldownUntilSecond(kind);
            if (until > 0.0)
            {
                cooldowns.Add(new DisasterSaveState.DisasterCooldownSaveData
                {
                    Kind = kind,
                    CooldownUntilSecond = until,
                });
            }
        }

        return new DisasterSaveState
        {
            SchemaVersion = DisasterSaveState.CurrentSchemaVersion,
            ContentVersion = config.ContentVersion,
            RulesetVersion = config.RulesetVersion,
            Tick = state.Tick,
            ElapsedSeconds = state.ElapsedSeconds,
            NextInstanceId = state.NextInstanceId,
            SpawnCount = state.SpawnCount,
            ResolvedCount = state.ResolvedCount,
            EvacuationsOrdered = state.EvacuationsOrdered,
            Status = state.Status,
            NextSpawnAllowedSecond = state.NextSpawnAllowedSecond,
            LastSpawnedKind = state.LastSpawnedKind,
            ReactorHeat = state.ReactorHeat,
            ReactorPower = state.ReactorPower,
            ReactorScrammed = state.ReactorScrammed,
            GravityLevel = state.GravityLevel,
            GravityRestartRemainingSeconds = state.GravityRestartRemainingSeconds,
            HeatDumpCooldownRemaining = state.HeatDumpCooldownRemaining,
            LastDosimetryReading = state.LastDosimetryReading,
            LastDosimetryTick = state.LastDosimetryTick,
            Compartments = compartments,
            ActiveDisasters = activeData,
            Cooldowns = cooldowns,
        };
    }

    /// <summary>Сериализует состояние корабля в JSON camelCase (инвариантная культура).</summary>
    /// <param name="state">Состояние корабля.</param>
    public static string ToJson(ShipSystemsState state) => DisasterSaveState.ToJson(CaptureSave(state));

    /// <summary>Синоним <see cref="ToJson"/> для единообразия с директором событий.</summary>
    /// <param name="state">Состояние корабля.</param>
    public static string WriteState(ShipSystemsState state) => ToJson(state);

    /// <summary>
    /// Восстанавливает состояние корабля из DTO с валидацией структуры и клампами числовых значений:
    /// несовместимая версия/битые списки/неизвестные enum-значения отклоняются
    /// <see cref="InvalidDataException"/>, выходные за диапазоны/нечисловые значения клампятся.
    /// </summary>
    /// <param name="save">Сохранённое состояние.</param>
    /// <param name="config">Ожидаемая конфигурация (версии должны совпасть); <see langword="null"/> — по умолчанию.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="save"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если состояние структурно повреждено или несовместимо.</exception>
    public static ShipSystemsState Restore(DisasterSaveState save, DisasterConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(save);
        DisasterConfig effective = (config ?? new DisasterConfig()).Normalize();

        if (save.SchemaVersion != DisasterSaveState.CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Неподдерживаемая версия схемы сохранения бедствий: {save.SchemaVersion}.");
        }

        if (save.ContentVersion != effective.ContentVersion || save.RulesetVersion != effective.RulesetVersion)
        {
            throw new InvalidDataException("Версии контента/правил сохранения бедствий не совпадают с конфигурацией.");
        }

        if (!Enum.IsDefined(save.Status))
        {
            throw new InvalidDataException("Сохранение бедствий содержит недопустимый статус корабля.");
        }

        if (save.LastSpawnedKind is { } lastKind && !Enum.IsDefined(lastKind))
        {
            throw new InvalidDataException("Сохранение бедствий содержит недопустимый тип последнего бедствия.");
        }

        List<DisasterSaveState.CompartmentSaveData>? compartmentData = save.Compartments;
        List<DisasterSaveState.DisasterInstanceSaveData>? activeData = save.ActiveDisasters;
        List<DisasterSaveState.DisasterCooldownSaveData>? cooldownData = save.Cooldowns;
        if (compartmentData is null || activeData is null || cooldownData is null)
        {
            throw new InvalidDataException("Сохранение бедствий не содержит обязательных списков.");
        }

        var state = new ShipSystemsState(effective)
        {
            Tick = save.Tick,
            ElapsedSeconds = save.ElapsedSeconds,
            NextInstanceId = save.NextInstanceId,
            SpawnCount = save.SpawnCount,
            ResolvedCount = save.ResolvedCount,
            EvacuationsOrdered = save.EvacuationsOrdered,
            Status = save.Status,
            NextSpawnAllowedSecond = save.NextSpawnAllowedSecond,
            LastSpawnedKind = save.LastSpawnedKind,
            ReactorHeat = save.ReactorHeat,
            ReactorPower = save.ReactorPower,
            ReactorScrammed = save.ReactorScrammed,
            GravityLevel = save.GravityLevel,
            GravityRestartRemainingSeconds = save.GravityRestartRemainingSeconds,
            HeatDumpCooldownRemaining = save.HeatDumpCooldownRemaining,
            LastDosimetryReading = save.LastDosimetryReading,
            LastDosimetryTick = save.LastDosimetryTick,
        };

        if (compartmentData.Count != ShipLayout.CompartmentCount)
        {
            throw new InvalidDataException("Сохранение бедствий должно содержать ровно 6 отсеков.");
        }

        bool[] seenCompartments = new bool[ShipLayout.CompartmentCount];
        for (int i = 0; i < compartmentData.Count; i++)
        {
            DisasterSaveState.CompartmentSaveData? data = compartmentData[i];
            if (data is null || !ShipLayout.IsValid(data.Kind))
            {
                throw new InvalidDataException("Сохранение бедствий содержит недопустимый отсек.");
            }

            int index = (int)data.Kind;
            if (seenCompartments[index])
            {
                throw new InvalidDataException("Сохранение бедствий содержит повторяющийся отсек.");
            }

            seenCompartments[index] = true;
            CompartmentState target = state.CompartmentArray[index];
            target.Integrity = data.Integrity;
            target.Pressure = data.Pressure;
            target.Oxygen = data.Oxygen;
            target.Temperature = data.Temperature;
            target.Radiation = data.Radiation;
            target.Fire = data.Fire;
            target.Sealed = data.Sealed;
            target.ShieldingRemainingSeconds = data.ShieldingRemainingSeconds;
        }

        for (int i = 0; i < seenCompartments.Length; i++)
        {
            if (!seenCompartments[i])
            {
                throw new InvalidDataException("Сохранение бедствий не содержит всех отсеков корабля.");
            }
        }

        if (activeData.Count > effective.MaxActiveDisasters)
        {
            throw new InvalidDataException("Число активных бедствий превышает лимит конфигурации.");
        }

        var instanceIds = new HashSet<long>();
        var instancePairs = new HashSet<int>();
        for (int i = 0; i < activeData.Count; i++)
        {
            DisasterSaveState.DisasterInstanceSaveData? data = activeData[i];
            if (data is null)
            {
                throw new InvalidDataException("Активное бедствие не может быть null.");
            }

            if (data.InstanceId <= 0 || !instanceIds.Add(data.InstanceId))
            {
                throw new InvalidDataException("Недопустимый или повторяющийся идентификатор активного бедствия.");
            }

            if (!Enum.IsDefined(data.Kind) || !Enum.IsDefined(data.Severity)
                || !ShipLayout.IsValid(data.Compartment)
                || !Enum.IsDefined(data.Phase) || !Enum.IsDefined(data.Source))
            {
                throw new InvalidDataException("Активное бедствие содержит недопустимые enum-значения.");
            }

            DisasterDefinition definition = DisasterCatalog.Get(data.Kind);
            if ((DisasterCatalog.ToMask(data.Compartment) & definition.Compartments) == 0)
            {
                throw new InvalidDataException("Отсек активного бедствия недопустим для его типа.");
            }

            int pairKey = ((int)data.Kind * 100) + (int)data.Compartment;
            if (!instancePairs.Add(pairKey))
            {
                throw new InvalidDataException("Повторяющийся тип бедствия в одном отсеке.");
            }

            double startedAtSecond = double.IsFinite(data.StartedAtSecond) && data.StartedAtSecond >= 0.0
                ? data.StartedAtSecond
                : 0.0;
            var instance = new DisasterInstance(
                data.InstanceId,
                data.Kind,
                ClampSeverity(definition, data.Severity),
                data.Compartment,
                data.Source,
                data.Phase,
                Math.Max(0L, data.StartedAtTick),
                startedAtSecond,
                data.TelegraphRemainingSeconds,
                data.Announced)
            {
                ElapsedSeconds = data.ElapsedSeconds,
                ContainmentProgress = data.ContainmentProgress,
                EscalationStage = data.EscalationStage,
                ChainFired = data.ChainFired,
                ImpactTimerSeconds = data.ImpactTimerSeconds,
                ImpactIndex = data.ImpactIndex,
            };
            state.ActiveList.Add(instance);
        }

        var seenCooldowns = new HashSet<DisasterKind>();
        for (int i = 0; i < cooldownData.Count; i++)
        {
            DisasterSaveState.DisasterCooldownSaveData? data = cooldownData[i];
            if (data is null || !Enum.IsDefined(data.Kind))
            {
                throw new InvalidDataException("Кулдаун бедствий содержит недопустимый тип.");
            }

            if (!seenCooldowns.Add(data.Kind))
            {
                throw new InvalidDataException("Сохранение бедствий содержит повторяющийся кулдаун.");
            }

            state.SetCooldownUntilSecond(data.Kind, data.CooldownUntilSecond);
        }

        SanitizeState(state);
        state.Status = ComputeShipStatus(state.OverallHullIntegrity, effective);
        return state;
    }

    /// <summary>Разбирает JSON и восстанавливает состояние корабля с валидацией.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <param name="config">Ожидаемая конфигурация; <see langword="null"/> — по умолчанию.</param>
    /// <exception cref="InvalidDataException">Если JSON повреждён или несовместим.</exception>
    public static ShipSystemsState ReadJson(string json, DisasterConfig? config = null)
        => Restore(DisasterSaveState.FromJson(json), config);

    /// <summary>Пытается разобрать JSON и восстановить состояние без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Восстановленное состояние или <see langword="null"/>.</param>
    /// <param name="config">Ожидаемая конфигурация; <see langword="null"/> — по умолчанию.</param>
    /// <returns><see langword="true"/>, если JSON успешно разобран и состояние валидно.</returns>
    public static bool TryReadJson(string? json, out ShipSystemsState? state, DisasterConfig? config = null)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = ReadJson(json!, config);
            return true;
        }
        catch (InvalidDataException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    internal static ShipStatus ComputeShipStatus(double overallHullIntegrity, DisasterConfig config)
    {
        if (overallHullIntegrity <= config.EvacuationHullThreshold + Epsilon)
        {
            return ShipStatus.Evacuated;
        }

        if (overallHullIntegrity <= config.CriticalHullThreshold + Epsilon)
        {
            return ShipStatus.Critical;
        }

        if (overallHullIntegrity <= config.DamagedHullThreshold + Epsilon)
        {
            return ShipStatus.Damaged;
        }

        return ShipStatus.Operational;
    }

    internal static void SanitizeState(ShipSystemsState state)
    {
        DisasterConfig config = state.Config;
        state.Tick = Math.Max(0L, state.Tick);
        state.ElapsedSeconds = FiniteClamp(state.ElapsedSeconds, 0.0, 1e12, 0.0);
        state.SpawnCount = Math.Max(0L, state.SpawnCount);
        state.ResolvedCount = Math.Clamp(state.ResolvedCount, 0L, state.SpawnCount);
        state.EvacuationsOrdered = Math.Max(0, state.EvacuationsOrdered);
        if (!Enum.IsDefined(state.Status))
        {
            state.Status = ShipStatus.Operational;
        }

        state.NextSpawnAllowedSecond = FiniteClamp(state.NextSpawnAllowedSecond, 0.0, 1e12, 0.0);
        if (state.LastSpawnedKind is { } lastKind && !Enum.IsDefined(lastKind))
        {
            state.LastSpawnedKind = null;
        }

        state.ReactorHeat = FiniteClamp(state.ReactorHeat, 0.0, 100.0, config.InitialReactorHeat);
        double fallbackPower = state.ReactorScrammed ? 0.0 : 100.0;
        state.ReactorPower = FiniteClamp(state.ReactorPower, 0.0, 100.0, fallbackPower);
        if (state.ReactorScrammed)
        {
            state.ReactorPower = 0.0;
        }

        state.GravityLevel = FiniteClamp(state.GravityLevel, 0.0, 100.0, 100.0);
        state.GravityRestartRemainingSeconds = FiniteClamp(
            state.GravityRestartRemainingSeconds,
            0.0,
            DisasterConfig.MaxSecondsLimit,
            0.0);
        state.HeatDumpCooldownRemaining = FiniteClamp(
            state.HeatDumpCooldownRemaining,
            0.0,
            DisasterConfig.MaxSecondsLimit,
            0.0);
        state.LastDosimetryReading = FiniteClamp(state.LastDosimetryReading, 0.0, 100.0, 0.0);
        if (state.LastDosimetryTick < -1)
        {
            state.LastDosimetryTick = -1;
        }

        double[] cooldowns = state.CooldownUntilArray;
        for (int i = 0; i < cooldowns.Length; i++)
        {
            cooldowns[i] = FiniteClamp(cooldowns[i], 0.0, 1e12, 0.0);
        }

        for (int i = 0; i < state.CompartmentArray.Length; i++)
        {
            CompartmentState compartment = state.CompartmentArray[i];
            compartment.Integrity = FiniteClamp(compartment.Integrity, 0.0, 100.0, 100.0);
            compartment.Pressure = FiniteClamp(compartment.Pressure, 0.0, 100.0, 100.0);
            compartment.Oxygen = FiniteClamp(compartment.Oxygen, 0.0, 100.0, 100.0);
            compartment.Temperature = FiniteClamp(
                compartment.Temperature,
                config.TemperatureAmbient,
                DisasterConfig.MaxTemperature,
                config.TemperatureAmbient);
            compartment.Radiation = FiniteClamp(compartment.Radiation, 0.0, 100.0, 0.0);
            compartment.Fire = FiniteClamp(compartment.Fire, 0.0, 100.0, 0.0);
            compartment.ShieldingRemainingSeconds = FiniteClamp(
                compartment.ShieldingRemainingSeconds,
                0.0,
                DisasterConfig.MaxSecondsLimit,
                0.0);
            if (compartment.Destroyed)
            {
                compartment.Fire = 0.0;
                compartment.Pressure = 0.0;
                compartment.Oxygen = 0.0;
            }
        }

        List<DisasterInstance> active = state.ActiveList;
        long maxInstanceId = 0;
        for (int i = 0; i < active.Count; i++)
        {
            DisasterInstance instance = active[i];
            DisasterDefinition definition = instance.Definition;
            instance.Severity = ClampSeverity(definition, instance.Severity);
            if (instance.InstanceId > maxInstanceId)
            {
                maxInstanceId = instance.InstanceId;
            }

            if (instance.IsActive)
            {
                instance.TelegraphRemainingSeconds = 0.0;
            }
            else
            {
                instance.TelegraphRemainingSeconds = FiniteClamp(
                    instance.TelegraphRemainingSeconds,
                    0.0,
                    definition.TelegraphSeconds,
                    definition.TelegraphSeconds);
            }

            instance.ElapsedSeconds = FiniteClamp(instance.ElapsedSeconds, 0.0, 1e9, 0.0);
            instance.ContainmentProgress = FiniteClamp(instance.ContainmentProgress, 0.0, 1.0, 0.0);
            instance.EscalationStage = Math.Clamp(instance.EscalationStage, 0, 2);
            instance.ImpactTimerSeconds = FiniteClamp(
                instance.ImpactTimerSeconds,
                0.0,
                DisasterConfig.MaxSecondsLimit,
                config.MeteorImpactIntervalSeconds);
            instance.ImpactIndex = Math.Max(0, instance.ImpactIndex);
        }

        if (state.NextInstanceId < 1 || state.NextInstanceId <= maxInstanceId)
        {
            state.NextInstanceId = maxInstanceId + 1;
        }
    }

    private static double FiniteClamp(double value, double min, double max, double fallback)
        => double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
}
