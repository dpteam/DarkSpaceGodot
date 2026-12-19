using System;
using DarkSpace.Core.Navigation;
using DarkSpace.Core.UniverseMap;
using UniverseMapModel = DarkSpace.Core.UniverseMap.UniverseMap;

namespace DarkSpace.Core.Travel;

/// <summary>Решение по прыжку: план, гейты и прогресс после исполнения.</summary>
/// <param name="Plan">План полёта (может быть отказом).</param>
/// <param name="Gates">Сводка гейтов по плану.</param>
/// <param name="ProgressAfter">Прогресс после успешного прыжка (при отказе — без изменений).</param>
public sealed record TravelJumpDecision(
    TravelPlan Plan,
    TravelGateReport Gates,
    TravelProgress ProgressAfter)
{
    /// <summary>Прыжок разрешён.</summary>
    public bool IsAllowed => Plan.IsFeasible && Gates.IsAllowed;

    /// <summary>Причина отказа (None при успехе).</summary>
    public NavigationDenialReason DenialReason
        => IsAllowed ? NavigationDenialReason.None : (Gates.Reason != NavigationDenialReason.None ? Gates.Reason : Plan.DenialReason);

    /// <summary>Готовая строка для карты/журнала.</summary>
    public string Message
    {
        get
        {
            if (IsAllowed)
            {
                return Plan.IsCreative ? "креатив: гейты сняты" : Plan.Message;
            }

            return string.IsNullOrWhiteSpace(Gates.Message) ? Plan.Message : Gates.Message;
        }
    }
}

/// <summary>
/// Интеграция <see cref="TravelCapability"/> и <see cref="TravelProgress"/> в прыжки:
/// прогресс выбирает технологию, план строится <see cref="TravelPlanner"/>, гейты проверяются
/// <see cref="TravelGateEvaluator"/>, а успешное исполнение списывает топливо и записывает прыжок.
/// </summary>
/// <remarks>
/// Чистое ядро: не мутирует мир, не меняет снимок симуляции/golden и не использует системные часы.
/// Реальный полёт исполняет симуляция; здесь — детерминированный прогноз/допуск для UI и сейва.
/// </remarks>
public static class TravelJumpPlanner
{
    /// <summary>Готовит решение по прыжку к цели из заказа.</summary>
    /// <param name="map">Карта мироздания.</param>
    /// <param name="progress">Профиль путешествий (технология, топливо, прогресс).</param>
    /// <param name="order">Заказ на полёт; характеристики и топливо берутся из прогресса.</param>
    /// <param name="options">Бюджеты планировщика или <see langword="null"/>.</param>
    /// <returns>План, гейты и прогресс после успешного прыжка.</returns>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    public static TravelJumpDecision Prepare(
        UniverseMapModel map,
        TravelProgress progress,
        MapTravelOrder order,
        UniverseRoutePlannerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(progress);
        ArgumentNullException.ThrowIfNull(order);

        TravelProgress normalized = progress.Normalized(progress.WorldSeed, out _);
        TravelCapability capability = normalized.Capability;
        MapTravelOrder effectiveOrder = order with
        {
            Capability = capability,
            CurrentFuel = normalized.Fuel,
        };

        TravelPlan plan = TravelPlanner.Plan(map, effectiveOrder, options);
        TravelGateReport gates = TravelGateEvaluator.Evaluate(effectiveOrder, plan, options);
        TravelProgress after = TravelExecution.Apply(normalized, effectiveOrder, plan, gates);
        return new TravelJumpDecision(plan, gates, after);
    }

    /// <summary>
    /// Применяет успешный план к профилю: списывает топливо и записывает прыжок.
    /// Отказ/креативный план не меняют прогресс.
    /// </summary>
    /// <param name="progress">Текущий профиль.</param>
    /// <param name="order">Заказ, по которому построен план.</param>
    /// <param name="plan">План полёта.</param>
    /// <param name="gates">Сводка гейтов.</param>
    /// <returns>Профиль после исполнения (или исходный при отказе).</returns>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    public static TravelProgress Apply(
        TravelProgress progress,
        MapTravelOrder order,
        TravelPlan plan,
        TravelGateReport gates)
        => TravelExecution.Apply(progress, order, plan, gates);
}

/// <summary>Детерминированное исполнение прыжка над профилем путешествий.</summary>
public static class TravelExecution
{
    /// <summary>
    /// Применяет успешный план к профилю: топливо уменьшается на <see cref="TravelPlan.FuelCost"/>,
    /// счётчики прыжков/систем/дистанции растут, открывшаяся технология выбирается автоматически.
    /// Отказ/креативный план не меняют профиль (креатив не начисляет прогресс).
    /// </summary>
    /// <param name="progress">Текущий профиль.</param>
    /// <param name="order">Заказ на полёт.</param>
    /// <param name="plan">План полёта.</param>
    /// <param name="gates">Сводка гейтов.</param>
    /// <returns>Профиль после исполнения.</returns>
    /// <exception cref="ArgumentNullException">Если аргументы равны <see langword="null"/>.</exception>
    public static TravelProgress Apply(
        TravelProgress progress,
        MapTravelOrder order,
        TravelPlan plan,
        TravelGateReport gates)
    {
        ArgumentNullException.ThrowIfNull(progress);
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(gates);

        if (!plan.IsFeasible || !gates.IsAllowed || plan.IsCreative)
        {
            return progress;
        }

        double fuel = double.IsNaN(order.CurrentFuel) || double.IsInfinity(order.CurrentFuel) || order.CurrentFuel < 0.0
            ? progress.Fuel
            : order.CurrentFuel;
        fuel = Math.Max(0.0, fuel - Math.Max(0.0, plan.FuelCost));
        int newSystems = plan.JumpCount > 0 ? 1 : 0;
        return progress.WithFuel(fuel).RecordJump(plan.JumpCount, plan.DistanceLy, newSystems);
    }
}