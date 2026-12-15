using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Inventory;

/// <summary>
/// Детерминированные правила выживания: кислород/конвертер, энергия скафандра, среда,
/// урон, смерть и fail-forward эвакуация на корабль.
/// </summary>
public static class SurvivalSystem
{
    /// <summary>Расход энергии «Конвертором воздуха», единиц/с.</summary>
    public const double ConverterEnergyPerSecond = 0.2;

    /// <summary>Восстановление кислорода конвертером, секунд/с.</summary>
    public const double ConverterOxygenRecoveryPerSecond = 4.0;

    /// <summary>Урон при нулевом кислороде, здоровье/с.</summary>
    public const double SuffocationDamagePerSecond = 5.0;

    /// <summary>Доза радиации, выше которой начинается урон здоровью.</summary>
    public const double RadiationDoseDamageThreshold = 30.0;

    /// <summary>Коэффициент урона здоровью от превышения дозы радиации.</summary>
    public const double RadiationHealthDamageFactor = 0.025;

    /// <summary>Набор дозы радиации: доля уровня радиации в секунду.</summary>
    public const double RadiationGainFactor = 0.25;

    /// <summary>Множитель урона токсинами без фильтра.</summary>
    public const double ToxicityDamageFactor = 1.5;

    /// <summary>Множитель урона токсинами с фильтром.</summary>
    public const double FilterToxicityFactor = 0.08;

    /// <summary>Множитель расхода кислорода в пыли с фильтром.</summary>
    public const double FilterDustOxygenFactor = 0.8;

    /// <summary>Снижение расхода энергии обогревателем.</summary>
    public const double HeaterEnergyFactor = 0.5;

    /// <summary>Снижение расхода энергии охладителем.</summary>
    public const double CoolerEnergyFactor = 0.5;

    /// <summary>Базовый урон переохлаждения, здоровье/с.</summary>
    public const double ColdDamageBase = 0.4;

    /// <summary>Дополнительный урон переохлаждения за градус ниже порога, здоровье/с.</summary>
    public const double ColdDamagePerDegree = 0.02;

    /// <summary>Базовый урон перегрева, здоровье/с.</summary>
    public const double HeatDamageBase = 0.5;

    /// <summary>Дополнительный урон перегрева за градус выше порога, здоровье/с.</summary>
    public const double HeatDamagePerDegree = 0.025;

    /// <summary>Порог пыли, при котором фильтр снижает расход кислорода.</summary>
    public const double DustFilterThreshold = 0.4;

    private static readonly string[] EvacuationJokes =
    {
        "Вас списали с планеты как бракованную отчётность: медотсек подлатал, часть добычи осталась местной фауне.",
        "Эвакуация прошла успешно. Добыча — не совсем: часть осталась планете на память.",
        "Медотсек вернул вас в строй. Часть груза вернуть не удалось — планета взяла чаевые себе.",
    };

    /// <summary>Создаёт стартовое состояние скафандра (здоровье 100, O2 600 с, энергия 100).</summary>
    public static SurvivalState CreateDefaultState() => new();

    /// <summary>Проверяет наличие модуля скафандра (по id предмета) в личном инвентаре.</summary>
    /// <param name="inventory">Личный инвентарь.</param>
    /// <param name="moduleItemId">Идентификатор модуля (например, <see cref="ItemDefs.AirConverterId"/>).</param>
    public static bool HasModule(PlayerInventory inventory, int moduleItemId)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ItemContainer container = inventory.Container;
        for (int i = 0; i < container.CapacitySlots; i++)
        {
            ItemStack? stack = container.GetSlot(i);
            if (stack is not null && stack.ItemId == moduleItemId)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Выполняет один тик выживания. При здоровье ≤ 0 запускает fail-forward эвакуацию:
    /// теряется 25–50 % ресурсов, здоровье/кислород/энергия/доза сбрасываются в медотсеке.
    /// </summary>
    /// <param name="state">Состояние скафандра (изменяется на месте).</param>
    /// <param name="inventory">Личный инвентарь (модули и потеря ресурсов при эвакуации).</param>
    /// <param name="profile">Профиль среды.</param>
    /// <param name="dt">Шаг времени, секунды (&gt; 0).</param>
    /// <param name="seed">Сид эвакуации (детерминированная потеря добычи и шутка).</param>
    public static SurvivalTickResult Tick(
        SurvivalState state,
        PlayerInventory inventory,
        EnvironmentProfile profile,
        double dt,
        ulong seed)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(profile);

        if (!profile.IsLandable)
        {
            return new SurvivalTickResult(
                false, false, false, false, false, 0, 0, 0, 0,
                SurvivalDeathCause.None, false, null,
                "Газовые гиганты не сажаются: выживание на поверхности невозможно.");
        }

        if (!double.IsFinite(dt) || dt <= 0)
        {
            return new SurvivalTickResult(
                true, state.AirConverterActive, false, false, false, 0, 0, 0, 0,
                SurvivalDeathCause.None, false, null, string.Empty);
        }

        state.Clamp();

        bool hasConverter = HasModule(inventory, ItemDefs.AirConverterId);
        bool hasFilter = HasModule(inventory, ItemDefs.FilterId);
        bool hasHeater = HasModule(inventory, ItemDefs.HeaterId);
        bool hasCooler = HasModule(inventory, ItemDefs.CoolerId);

        double energyBefore = state.SuitEnergy;
        double energyBudget = energyBefore;
        bool hadEnergy = energyBefore > 0;

        bool converterActive = profile.Breathable && hasConverter && hadEnergy;
        if (converterActive)
        {
            double converterCost = ConverterEnergyPerSecond * dt;
            double spent = Math.Min(energyBudget, converterCost);
            energyBudget -= spent;
        }

        bool heatingActive = hadEnergy && profile.HeatingEnergyPerSecond > 0;
        if (heatingActive)
        {
            double demand = profile.HeatingEnergyPerSecond * (hasHeater ? HeaterEnergyFactor : 1.0) * dt;
            double spent = Math.Min(energyBudget, demand);
            energyBudget -= spent;
        }

        bool coolingActive = hadEnergy && profile.CoolingEnergyPerSecond > 0;
        if (coolingActive)
        {
            double demand = profile.CoolingEnergyPerSecond * (hasCooler ? CoolerEnergyFactor : 1.0) * dt;
            double spent = Math.Min(energyBudget, demand);
            energyBudget -= spent;
        }

        state.SuitEnergy = Math.Max(0, energyBudget);
        double energyUsed = energyBefore - state.SuitEnergy;

        double oxygenUsed;
        double suffocationDamage = 0;
        if (converterActive)
        {
            state.OxygenSeconds = Math.Min(
                state.MaxOxygenSeconds,
                state.OxygenSeconds + (ConverterOxygenRecoveryPerSecond * dt));
            oxygenUsed = 0;
        }
        else
        {
            double rate = profile.OxygenDrainPerSecond;
            if (hasFilter && profile.DustLevel >= DustFilterThreshold)
            {
                rate *= FilterDustOxygenFactor;
            }

            double available = state.OxygenSeconds;
            double drain = rate * dt;
            oxygenUsed = Math.Min(available, drain);
            state.OxygenSeconds = Math.Max(0, available - drain);
            double suffocationTime;
            if (available <= 0)
            {
                suffocationTime = dt;
            }
            else if (drain > available && rate > 0)
            {
                suffocationTime = Math.Min(dt, (drain - available) / rate);
            }
            else
            {
                suffocationTime = 0;
            }

            suffocationDamage = suffocationTime * SuffocationDamagePerSecond;
        }

        double radiationGain = profile.RadiationLevel * RadiationGainFactor * dt;
        state.RadiationDose = Math.Min(100.0, state.RadiationDose + radiationGain);
        double radiationDamage = state.RadiationDose > RadiationDoseDamageThreshold
            ? (state.RadiationDose - RadiationDoseDamageThreshold) * RadiationHealthDamageFactor * dt
            : 0;

        double toxicityRate = profile.ToxicityLevel * (hasFilter ? FilterToxicityFactor : ToxicityDamageFactor);
        double toxicityDamage = toxicityRate * dt;

        double coldDamage = 0;
        if (profile.TemperatureC < EnvironmentTable.ColdThresholdC && !heatingActive)
        {
            double delta = EnvironmentTable.ColdThresholdC - profile.TemperatureC;
            coldDamage = (ColdDamageBase + (delta * ColdDamagePerDegree)) * dt;
        }

        double heatDamage = 0;
        if (profile.TemperatureC > EnvironmentTable.HotThresholdC && !coolingActive)
        {
            double delta = profile.TemperatureC - EnvironmentTable.HotThresholdC;
            heatDamage = (HeatDamageBase + (delta * HeatDamagePerDegree)) * dt;
        }

        if (heatingActive || coolingActive)
        {
            state.BodyTemperatureC = MoveToward(state.BodyTemperatureC, SurvivalState.NormalBodyTemperatureC, 2.0 * dt);
        }
        else if (profile.TemperatureC < EnvironmentTable.ColdThresholdC)
        {
            double coldDelta = EnvironmentTable.ColdThresholdC - profile.TemperatureC;
            state.BodyTemperatureC = Math.Max(-20.0, state.BodyTemperatureC - ((1.0 + (coldDelta * 0.05)) * dt));
        }
        else if (profile.TemperatureC > EnvironmentTable.HotThresholdC)
        {
            double heatDelta = profile.TemperatureC - EnvironmentTable.HotThresholdC;
            state.BodyTemperatureC = Math.Min(60.0, state.BodyTemperatureC + ((1.0 + (heatDelta * 0.04)) * dt));
        }
        else
        {
            state.BodyTemperatureC = MoveToward(state.BodyTemperatureC, SurvivalState.NormalBodyTemperatureC, dt);
        }

        double totalDamage = suffocationDamage + radiationDamage + toxicityDamage + coldDamage + heatDamage;
        double appliedDamage = Math.Min(state.Health, totalDamage);
        state.Health -= appliedDamage;
        state.AirConverterActive = converterActive;
        state.SuitSealed = !converterActive;

        SurvivalDeathCause cause = SelectCause(suffocationDamage, coldDamage, heatDamage, radiationDamage, toxicityDamage);
        if (state.Health <= 0)
        {
            state.Health = 0;
            EvacuationReport report = Evacuate(state, inventory, seed, cause);
            return new SurvivalTickResult(
                true, converterActive, hasFilter, heatingActive, coolingActive,
                oxygenUsed, energyUsed, appliedDamage, radiationGain, cause, true, report, report.Message);
        }

        state.Clamp();
        return new SurvivalTickResult(
            true, converterActive, hasFilter, heatingActive, coolingActive,
            oxygenUsed, energyUsed, appliedDamage, radiationGain, SurvivalDeathCause.None, false, null, string.Empty);
    }

    /// <summary>
    /// Проводит fail-forward эвакуацию: теряет 25–50 % ресурсов из личного инвентаря,
    /// восстанавливает здоровье/O2/энергию/дозу и возвращает отчёт с шуткой.
    /// </summary>
    /// <param name="state">Состояние скафандра.</param>
    /// <param name="inventory">Личный инвентарь.</param>
    /// <param name="seed">Сид эвакуации.</param>
    /// <param name="cause">Причина смерти.</param>
    public static EvacuationReport Evacuate(
        SurvivalState state,
        PlayerInventory inventory,
        ulong seed,
        SurvivalDeathCause cause)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(inventory);

        state.EvacuationCount++;
        int evacuationIndex = state.EvacuationCount;
        var random = new DeterministicRandom(SeedHelper.Combine(
            seed,
            SeedHelper.FromString("evacuation"),
            (ulong)(uint)evacuationIndex));

        int lostPercent = random.NextInt(25, 51);
        var lost = new List<EvacuatedLoss>();
        ItemContainer container = inventory.Container;
        for (int i = 0; i < container.CapacitySlots; i++)
        {
            ItemStack? stack = container.GetSlot(i);
            if (stack is null || !ItemDefs.TryGet(stack.ItemId, out ItemDef? def) || def is null)
            {
                continue;
            }

            if (def.Kind != InventoryItemKind.Resource)
            {
                continue;
            }

            int loss = Math.Max(1, (int)(((long)stack.Count * lostPercent) / 100));
            if (loss > stack.Count)
            {
                loss = stack.Count;
            }

            if (loss <= 0)
            {
                continue;
            }

            if (loss == stack.Count)
            {
                container.LoadSlot(i, null);
            }
            else
            {
                container.LoadSlot(i, stack with { Count = stack.Count - loss });
            }

            lost.Add(new EvacuatedLoss(stack.ItemId, loss));
        }

        inventory.RefreshQuickSlots();

        state.Health = SurvivalState.MaxHealthValue;
        state.OxygenSeconds = state.MaxOxygenSeconds;
        state.SuitEnergy = state.MaxSuitEnergy;
        state.RadiationDose = 0;
        state.BodyTemperatureC = SurvivalState.NormalBodyTemperatureC;
        state.AirConverterActive = false;
        state.SuitSealed = true;
        state.LastDeathCause = cause;
        state.Clamp();

        string message = EvacuationJokes[random.NextInt(EvacuationJokes.Length)];
        return new EvacuationReport(evacuationIndex, cause, lostPercent, lost, message);
    }

    private static SurvivalDeathCause SelectCause(
        double suffocation,
        double cold,
        double heat,
        double radiation,
        double toxicity)
    {
        double best = Math.Max(Math.Max(suffocation, cold), Math.Max(heat, Math.Max(radiation, toxicity)));
        if (best <= 0)
        {
            return SurvivalDeathCause.None;
        }

        if (suffocation >= best)
        {
            return SurvivalDeathCause.Suffocation;
        }

        if (cold >= best)
        {
            return SurvivalDeathCause.Hypothermia;
        }

        if (heat >= best)
        {
            return SurvivalDeathCause.Hyperthermia;
        }

        if (radiation >= best)
        {
            return SurvivalDeathCause.Radiation;
        }

        return SurvivalDeathCause.Toxicity;
    }

    private static double MoveToward(double current, double target, double maxDelta)
    {
        if (maxDelta <= 0)
        {
            return current;
        }

        if (current < target)
        {
            return Math.Min(target, current + maxDelta);
        }

        if (current > target)
        {
            return Math.Max(target, current - maxDelta);
        }

        return target;
    }
}
