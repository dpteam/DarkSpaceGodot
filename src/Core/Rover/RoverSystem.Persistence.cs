using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Inventory;

namespace DarkSpace.Core.Rover;

/// <summary>Сериализация и восстановление состояния ровера Phase 0.</summary>
public static partial class RoverSystem
{
    private const int MaxCargoSlotsRestore = 64;
    private const double MinCargoWeightRestore = 1.0;
    private const double MaxCargoWeightRestore = 2000.0;

    /// <summary>Создаёт DTO сохраняемого состояния ровера.</summary>
    /// <param name="state">Состояние ровера.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="state"/> равен <see langword="null"/>.</exception>
    public static RoverSaveState CaptureSave(RoverState state, RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        RoverConfig cfg = config ?? RoverConfig.Default;
        cfg.Validate();

        return new RoverSaveState
        {
            SchemaVersion = RoverSaveState.CurrentSchemaVersion,
            X = state.X,
            Z = state.Z,
            Y = state.Y,
            HeadingDeg = state.HeadingDeg,
            SpeedKmH = state.SpeedKmH,
            PitchDeg = state.PitchDeg,
            RollDeg = state.RollDeg,
            BatteryCharge = state.BatteryCharge,
            BatteryCapacity = state.BatteryCapacity,
            HullPercent = state.HullPercent,
            DrillDurabilityPercent = state.DrillDurabilityPercent,
            ToolEnergy = state.ToolEnergy,
            ToolEnergyMax = state.ToolEnergyMax,
            Upgrades = state.Upgrades,
            Condition = state.Condition,
            DrillProgressSeconds = state.DrillProgressSeconds,
            DrillCycleCount = state.DrillCycleCount,
            StuckTimerSeconds = state.StuckTimerSeconds,
            HeadlightsOn = state.HeadlightsOn,
            Cargo = CaptureCargo(state.Cargo),
        };
    }

    /// <summary>Сериализует состояние ровера в JSON (camelCase, инвариантная культура).</summary>
    /// <param name="state">Состояние ровера.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    public static string ToJson(RoverState state, RoverConfig? config = null)
        => RoverSaveState.ToJson(CaptureSave(state, config));

    /// <summary>
    /// Восстанавливает состояние ровера из DTO с валидацией и клампами.
    /// </summary>
    /// <param name="save">Сохранённое состояние модуля.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    /// <returns>Восстановленное состояние с проверенными инвариантами.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="save"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidDataException">Если версия схемы несовместима.</exception>
    public static RoverState FromSave(RoverSaveState save, RoverConfig? config = null)
    {
        ArgumentNullException.ThrowIfNull(save);
        RoverConfig cfg = config ?? RoverConfig.Default;
        cfg.Validate();

        if (save.SchemaVersion != RoverSaveState.CurrentSchemaVersion)
        {
            throw new InvalidDataException(string.Create(
                CultureInfo.InvariantCulture,
                $"Несовместимая версия схемы ровера: {save.SchemaVersion}."));
        }

        RoverUpgrade upgrades = save.Upgrades & RoverUpgrade.All;
        var state = new RoverState(cfg)
        {
            X = FiniteOr(save.X, 0.0),
            Z = FiniteOr(save.Z, 0.0),
            Y = FiniteOr(save.Y, 0.0),
            HeadingDeg = NormalizeDegrees(FiniteOr(save.HeadingDeg, 0.0)),
            SpeedKmH = Math.Clamp(
                FiniteOr(save.SpeedKmH, 0.0),
                -(cfg.MaxReverseSpeedKmH * 2.0),
                cfg.MaxForwardSpeedKmH * 2.0),
            PitchDeg = Math.Clamp(FiniteOr(save.PitchDeg, 0.0), -90.0, 90.0),
            RollDeg = Math.Clamp(FiniteOr(save.RollDeg, 0.0), -90.0, 90.0),
            Upgrades = upgrades,
            Condition = Enum.IsDefined(save.Condition) ? save.Condition : RoverCondition.Normal,
            BatteryCapacity = cfg.GetBatteryCapacity(upgrades),
            HullPercent = Math.Clamp(
                FiniteOr(save.HullPercent, RoverState.MaxDurabilityPercent),
                0.0,
                RoverState.MaxDurabilityPercent),
            DrillDurabilityPercent = Math.Clamp(
                FiniteOr(save.DrillDurabilityPercent, RoverState.MaxDurabilityPercent),
                0.0,
                RoverState.MaxDurabilityPercent),
            DrillProgressSeconds = Math.Clamp(
                FiniteOr(save.DrillProgressSeconds, 0.0),
                0.0,
                cfg.DrillCycleSeconds),
            DrillCycleCount = Math.Clamp(save.DrillCycleCount, 0, 1_000_000_000),
            StuckTimerSeconds = Math.Max(0.0, FiniteOr(save.StuckTimerSeconds, 0.0)),
            HeadlightsOn = save.HeadlightsOn,
            Cargo = new ItemContainer(
                StorageKind.Rover,
                Math.Clamp(cfg.GetCargoSlots(upgrades), 1, MaxCargoSlotsRestore),
                Math.Clamp(cfg.GetCargoMaxWeightKg(upgrades), MinCargoWeightRestore, MaxCargoWeightRestore)),
        };

        state.BatteryCharge = Math.Clamp(
            FiniteOr(save.BatteryCharge, state.BatteryCapacity),
            0.0,
            state.BatteryCapacity);

        bool drillInstalled = state.HasUpgrade(RoverUpgrade.Drill);
        state.ToolEnergyMax = drillInstalled ? cfg.DrillToolMaxEnergy : 0.0;
        state.ToolEnergy = drillInstalled
            ? Math.Clamp(FiniteOr(save.ToolEnergy, state.ToolEnergyMax), 0.0, state.ToolEnergyMax)
            : 0.0;
        if (!drillInstalled)
        {
            state.DrillProgressSeconds = 0.0;
        }

        ClampPositionToSite(state, cfg);
        RestoreCargo(state, save.Cargo);
        NormalizeRestoredCondition(state, cfg);
        return state;
    }

    /// <summary>Разбирает JSON и восстанавливает состояние ровера с валидацией.</summary>
    /// <param name="json">JSON, созданный <see cref="ToJson"/>.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    /// <exception cref="InvalidDataException">Если JSON повреждён или версия схемы несовместима.</exception>
    public static RoverState ReadJson(string json, RoverConfig? config = null)
        => FromSave(RoverSaveState.FromJson(json), config);

    /// <summary>Пытается разобрать JSON и восстановить состояние ровера без исключения.</summary>
    /// <param name="json">JSON состояния.</param>
    /// <param name="state">Восстановленное состояние или <see langword="null"/>.</param>
    /// <param name="config">Параметры ровера; <see langword="null"/> — значения по умолчанию.</param>
    /// <returns><see langword="true"/>, если JSON корректен и состояние восстановлено.</returns>
    public static bool TryReadJson(string? json, out RoverState? state, RoverConfig? config = null)
    {
        state = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            state = ReadJson(json, config);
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

    private static ContainerSaveData CaptureCargo(ItemContainer cargo)
    {
        var slots = new List<StackSaveData?>(cargo.CapacitySlots);
        for (int i = 0; i < cargo.CapacitySlots; i++)
        {
            ItemStack? stack = cargo.GetSlot(i);
            slots.Add(stack is null
                ? null
                : new StackSaveData
                {
                    ItemId = stack.ItemId,
                    Count = stack.Count,
                    DurabilityPercent = stack.DurabilityPercent,
                    Energy = stack.Energy,
                    GiftId = stack.GiftId,
                    ExtraWeightKg = stack.ExtraWeightKg,
                });
        }

        return new ContainerSaveData
        {
            CapacitySlots = cargo.CapacitySlots,
            MaxWeightKg = cargo.MaxWeightKg,
            Slots = slots,
        };
    }

    private static void RestoreCargo(RoverState state, ContainerSaveData? data)
    {
        if (data?.Slots is null)
        {
            return;
        }

        ItemContainer cargo = state.Cargo;
        for (int i = 0; i < cargo.CapacitySlots && i < data.Slots.Count; i++)
        {
            StackSaveData? dto = data.Slots[i];
            if (!TryBuildStack(dto, out ItemStack? stack) || stack is null)
            {
                continue;
            }

            ItemDef def = ItemDefs.GetById(stack.ItemId);
            if (def.Kind == InventoryItemKind.GiftBox)
            {
                if (stack.GiftId > 0 && stack.ExtraWeightKg > 0.0)
                {
                    stack = stack with { ExtraWeightKg = stack.ExtraWeightKg };
                }
                else
                {
                    stack = stack with { GiftId = 0, ExtraWeightKg = 0.0 };
                }
            }
            else
            {
                stack = stack with { GiftId = 0, ExtraWeightKg = 0.0 };
            }

            double projectedWeight = cargo.WeightKg + stack.TotalWeightKg;
            if (projectedWeight > cargo.MaxWeightKg + WeightEpsilon)
            {
                continue;
            }

            cargo.LoadSlot(i, stack);
        }
    }

    private static bool TryBuildStack(StackSaveData? dto, out ItemStack? stack)
    {
        stack = null;
        if (dto is null)
        {
            return false;
        }

        if (!ItemDefs.TryGet(dto.ItemId, out ItemDef? def) || def is null || dto.Count <= 0)
        {
            return false;
        }

        int count = Math.Clamp(dto.Count, 1, Math.Max(1, def.StackMax));
        if (def.Kind == InventoryItemKind.GiftBox)
        {
            count = 1;
        }

        int durability = Math.Clamp(dto.DurabilityPercent, 0, 100);
        int energy = def.MaxEnergy > 0 ? Math.Clamp(dto.Energy, 0, def.MaxEnergy) : 0;
        int giftId = def.Kind == InventoryItemKind.GiftBox ? Math.Max(0, dto.GiftId) : 0;
        double extraWeight = def.Kind == InventoryItemKind.GiftBox
            && giftId > 0
            && double.IsFinite(dto.ExtraWeightKg)
            && dto.ExtraWeightKg > 0.0
                ? dto.ExtraWeightKg
                : 0.0;
        stack = new ItemStack(dto.ItemId, count, durability, energy, giftId, extraWeight);
        return true;
    }

    private static void ClampPositionToSite(RoverState state, RoverConfig cfg)
    {
        double radius = Math.Sqrt((state.X * state.X) + (state.Z * state.Z));
        if (radius > cfg.SiteRadiusKm)
        {
            double scale = cfg.SiteRadiusKm / radius;
            state.X *= scale;
            state.Z *= scale;
        }
    }

    private static void NormalizeRestoredCondition(RoverState state, RoverConfig cfg)
    {
        if (state.HullPercent <= 0.0)
        {
            state.Condition = RoverCondition.Wrecked;
            state.SpeedKmH = 0.0;
            state.HeadlightsOn = false;
            return;
        }

        if (state.Condition == RoverCondition.Wrecked)
        {
            state.Condition = RoverCondition.Normal;
        }

        if (state.BatteryCharge <= 0.0)
        {
            if (state.Condition is RoverCondition.Normal or RoverCondition.Unpowered)
            {
                state.Condition = RoverCondition.Unpowered;
            }

            state.HeadlightsOn = false;
        }
        else if (state.Condition == RoverCondition.Unpowered)
        {
            state.Condition = RoverCondition.Normal;
        }

        if (state.Condition is RoverCondition.RolledOver or RoverCondition.Wrecked)
        {
            state.SpeedKmH = 0.0;
        }

        if (state.StuckTimerSeconds > cfg.StuckSeconds * 10.0)
        {
            state.StuckTimerSeconds = cfg.StuckSeconds * 10.0;
        }

        if (state.Condition == RoverCondition.Stuck && state.StuckTimerSeconds <= 0.0)
        {
            state.Condition = RoverCondition.Normal;
        }
    }

    private static double FiniteOr(double value, double fallback)
        => double.IsFinite(value) ? value : fallback;
}
