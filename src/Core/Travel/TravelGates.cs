using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Navigation;
using DarkSpace.Core.UniverseMap;

namespace DarkSpace.Core.Travel;

/// <summary>Проверяемый гейт полёта.</summary>
public enum TravelGateKind
{
    /// <summary>Цель выбрана и доступна.</summary>
    Target = 0,

    /// <summary>Технология достаточна для масштаба маршрута.</summary>
    Tech = 1,

    /// <summary>Дальность прыжка покрывает участки маршрута.</summary>
    Range = 2,

    /// <summary>Топлива хватает с учётом резерва и текущего бака.</summary>
    Fuel = 3,

    /// <summary>ETA укладывается в бюджет времени.</summary>
    Time = 4,

    /// <summary>Суммарный риск не выше допустимого.</summary>
    Risk = 5,

    /// <summary>Креативный режим: гейты технологии/топлива/времени/риска сняты.</summary>
    Creative = 6,
}

/// <summary>Результат одной проверки гейта.</summary>
/// <param name="Kind">Тип проверки.</param>
/// <param name="Allowed">Проверка пройдена.</param>
/// <param name="Reason">Причина отказа (для UI/логики).</param>
/// <param name="Message">Текст на русском языке.</param>
/// <param name="Value">Фактическое значение.</param>
/// <param name="Limit">Ограничение.</param>
public sealed record TravelGateCheck(
    TravelGateKind Kind,
    bool Allowed,
    NavigationDenialReason Reason,
    string Message,
    double Value,
    double Limit);

/// <summary>Сводка проверок плана полёта: все гейты, причина первого отказа и общий вердикт.</summary>
/// <param name="IsAllowed">Полёт разрешён.</param>
/// <param name="Reason">Причина первого отказа (<see cref="NavigationDenialReason.None"/> при успехе).</param>
/// <param name="Message">Готовая строка для UI.</param>
/// <param name="Checks">Проверки в фиксированном порядке.</param>
public sealed record TravelGateReport(
    bool IsAllowed,
    NavigationDenialReason Reason,
    string Message,
    IReadOnlyList<TravelGateCheck> Checks)
{
    /// <summary>Первая непройденная проверка или <see langword="null"/>.</summary>
    public TravelGateCheck? FirstDenied
    {
        get
        {
            for (int i = 0; i < Checks.Count; i++)
            {
                if (!Checks[i].Allowed)
                {
                    return Checks[i];
                }
            }

            return null;
        }
    }
}

/// <summary>
/// Проверяет готовность плана полёта к исполнению: цель, технология, дальность, топливо (с резервом
/// и текущим баком), ETA и риск. Не мутирует мир и не бросает исключений на отказах.
/// </summary>
public static class TravelGateEvaluator
{
    private const double Epsilon = 1e-9;

    /// <summary>Оценивает план полёта по заказу.</summary>
    /// <param name="order">Заказ на полёт (характеристики и текущее топливо).</param>
    /// <param name="plan">План от <see cref="TravelPlanner"/>.</param>
    /// <param name="options">Бюджеты планировщика или <see langword="null"/>.</param>
    /// <returns>Сводка гейтов; при отказе плана причина сохраняется.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="order"/> или <paramref name="plan"/> равны <see langword="null"/>.</exception>
    public static TravelGateReport Evaluate(
        MapTravelOrder order,
        TravelPlan plan,
        UniverseRoutePlannerOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(plan);
        TravelCapability cap = (order.Capability ?? TravelCapabilityCatalog.Starter).Normalized();
        UniverseRoutePlannerOptions limits = (options ?? UniverseRoutePlannerOptions.Default).Normalized();
        var checks = new List<TravelGateCheck>(6);

        bool creative = plan.IsCreative;
        checks.Add(EvaluateTarget(plan));
        checks.Add(EvaluateTech(plan, cap, creative));
        checks.Add(EvaluateRange(plan, limits, creative));
        checks.Add(EvaluateFuel(order, plan, cap, creative));
        checks.Add(EvaluateTime(plan, cap, creative));
        checks.Add(EvaluateRisk(plan, cap, creative));

        NavigationDenialReason reason = NavigationDenialReason.None;
        string message = string.Empty;
        bool allowed = plan.IsFeasible;
        for (int i = 0; i < checks.Count; i++)
        {
            TravelGateCheck check = checks[i];
            if (check.Allowed)
            {
                continue;
            }

            if (reason == NavigationDenialReason.None)
            {
                reason = check.Reason;
                message = check.Message;
            }

            allowed = false;
        }

        if (allowed)
        {
            message = creative ? "креатив: гейты сняты" : "маршрут доступен";
        }
        else if (string.IsNullOrEmpty(message))
        {
            reason = plan.DenialReason;
            message = string.IsNullOrWhiteSpace(plan.Message) ? NavigationText.Denial(reason) : plan.Message;
        }

        return new TravelGateReport(allowed, reason, message, checks);
    }

    private static TravelGateCheck EvaluateTarget(TravelPlan plan)
    {
        NavigationDenialReason reason = plan.DenialReason;
        bool targetDenied = reason is NavigationDenialReason.NoTarget
            or NavigationDenialReason.SameLocation
            or NavigationDenialReason.UnknownTarget
            or NavigationDenialReason.Blocked
            or NavigationDenialReason.AttractorLocked
            or NavigationDenialReason.InvalidTarget
            or NavigationDenialReason.NoPath;
        if (!targetDenied)
        {
            return new TravelGateCheck(TravelGateKind.Target, true, NavigationDenialReason.None, "цель доступна", 1.0, 1.0);
        }

        string text = string.IsNullOrWhiteSpace(plan.Message) ? NavigationText.Denial(reason) : plan.Message;
        return new TravelGateCheck(TravelGateKind.Target, false, reason, text, 0.0, 1.0);
    }

    private static TravelGateCheck EvaluateTech(TravelPlan plan, TravelCapability cap, bool creative)
    {
        if (creative || cap.HasTech(plan.RequiredTech) && plan.DenialReason != NavigationDenialReason.TechLocked)
        {
            return new TravelGateCheck(
                TravelGateKind.Tech,
                true,
                NavigationDenialReason.None,
                "технология: " + UniverseRouteRules.DescribeTech(cap.Tech),
                (int)cap.Tech,
                (int)plan.RequiredTech);
        }

        string message = "нужна технология «" + UniverseRouteRules.DescribeTech(plan.RequiredTech)
            + "», доступна «" + UniverseRouteRules.DescribeTech(cap.Tech) + "»";
        return new TravelGateCheck(
            TravelGateKind.Tech,
            false,
            NavigationDenialReason.TechLocked,
            message,
            (int)cap.Tech,
            (int)plan.RequiredTech);
    }

    private static TravelGateCheck EvaluateRange(TravelPlan plan, UniverseRoutePlannerOptions limits, bool creative)
    {
        int worst = 0;
        if (plan.Route is { } route)
        {
            for (int i = 0; i < route.Steps.Count; i++)
            {
                UniverseRoute? legRoute = route.Steps[i].Plan.Route;
                if (legRoute is null)
                {
                    continue;
                }

                for (int l = 0; l < legRoute.Legs.Count; l++)
                {
                    worst = Math.Max(worst, legRoute.Legs[l].Jumps);
                }
            }
        }

        bool denied = plan.DenialReason == NavigationDenialReason.RangeExceeded
            || plan.DenialReason == NavigationDenialReason.TooFar
            || (!creative && worst > limits.MaxJumpsPerLeg);
        if (!denied)
        {
            return new TravelGateCheck(
                TravelGateKind.Range,
                true,
                NavigationDenialReason.None,
                "дальность: " + worst.ToString(CultureInfo.InvariantCulture) + " прыжк. на участке",
                worst,
                limits.MaxJumpsPerLeg);
        }

        string message = "слишком длинный участок: " + worst.ToString(CultureInfo.InvariantCulture)
            + " прыжк. при лимите " + limits.MaxJumpsPerLeg.ToString(CultureInfo.InvariantCulture);
        return new TravelGateCheck(
            TravelGateKind.Range,
            false,
            NavigationDenialReason.RangeExceeded,
            message,
            worst,
            limits.MaxJumpsPerLeg);
    }

    private static TravelGateCheck EvaluateFuel(
        MapTravelOrder order,
        TravelPlan plan,
        TravelCapability cap,
        bool creative)
    {
        if (creative)
        {
            return new TravelGateCheck(TravelGateKind.Fuel, true, NavigationDenialReason.None, "креатив: без топлива", 0.0, 0.0);
        }

        double usable = cap.FuelCapacity * (1.0 - cap.FuelReserveFraction);
        double fuel = plan.FuelCost;
        bool denied = plan.DenialReason == NavigationDenialReason.NoFuel
            || fuel > usable + Epsilon
            || HasCurrentFuel(order) && fuel > order.CurrentFuel + Epsilon;
        if (!denied)
        {
            return new TravelGateCheck(
                TravelGateKind.Fuel,
                true,
                NavigationDenialReason.None,
                "топливо: " + NavigationText.Number(fuel) + " из " + NavigationText.Number(usable),
                fuel,
                usable);
        }

        double limit = HasCurrentFuel(order) ? Math.Min(usable, order.CurrentFuel) : usable;
        string message = "не хватает топлива: нужно " + NavigationText.Number(fuel)
            + " ед., доступно " + NavigationText.Number(limit) + " ед.";
        return new TravelGateCheck(TravelGateKind.Fuel, false, NavigationDenialReason.NoFuel, message, fuel, limit);
    }

    private static TravelGateCheck EvaluateTime(TravelPlan plan, TravelCapability cap, bool creative)
    {
        if (!cap.MaxTravelSeconds.HasValue || creative)
        {
            return new TravelGateCheck(
                TravelGateKind.Time,
                true,
                NavigationDenialReason.None,
                "время не ограничено",
                plan.EtaSeconds,
                double.PositiveInfinity);
        }

        double limit = cap.MaxTravelSeconds.Value;
        bool denied = plan.DenialReason == NavigationDenialReason.TimeExceeded || plan.EtaSeconds > limit + Epsilon;
        if (!denied)
        {
            return new TravelGateCheck(
                TravelGateKind.Time,
                true,
                NavigationDenialReason.None,
                "ETA: " + NavigationText.Number(plan.EtaSeconds) + " из " + NavigationText.Number(limit) + " с",
                plan.EtaSeconds,
                limit);
        }

        return new TravelGateCheck(
            TravelGateKind.Time,
            false,
            NavigationDenialReason.TimeExceeded,
            "ETA " + NavigationText.Number(plan.EtaSeconds) + " с дольше бюджета " + NavigationText.Number(limit) + " с",
            plan.EtaSeconds,
            limit);
    }

    private static TravelGateCheck EvaluateRisk(TravelPlan plan, TravelCapability cap, bool creative)
    {
        bool denied = !creative && (plan.DenialReason == NavigationDenialReason.RiskTooHigh || plan.Risk > cap.MaxRisk + Epsilon);
        if (!denied)
        {
            return new TravelGateCheck(
                TravelGateKind.Risk,
                true,
                NavigationDenialReason.None,
                "риск: " + UniverseMapText.Risk(plan.Risk) + " из " + UniverseMapText.Risk(cap.MaxRisk),
                plan.Risk,
                cap.MaxRisk);
        }

        return new TravelGateCheck(
            TravelGateKind.Risk,
            false,
            NavigationDenialReason.RiskTooHigh,
            "риск " + UniverseMapText.Risk(plan.Risk) + " выше лимита " + UniverseMapText.Risk(cap.MaxRisk),
            plan.Risk,
            cap.MaxRisk);
    }

    private static bool HasCurrentFuel(MapTravelOrder order)
        => !double.IsNaN(order.CurrentFuel) && !double.IsInfinity(order.CurrentFuel) && order.CurrentFuel >= 0.0;
}

/// <summary>Коды для UI: русские суффиксы гейтов (без обращения к строкам в презентации).</summary>
public static class TravelGateText
{
    /// <summary>Короткая подпись типа проверки.</summary>
    /// <param name="kind">Тип проверки.</param>
    /// <returns>Подпись на русском языке.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если тип неизвестен.</exception>
    public static string Title(TravelGateKind kind) => kind switch
    {
        TravelGateKind.Target => "цель",
        TravelGateKind.Tech => "технология",
        TravelGateKind.Range => "дальность",
        TravelGateKind.Fuel => "топливо",
        TravelGateKind.Time => "время",
        TravelGateKind.Risk => "риск",
        TravelGateKind.Creative => "креатив",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный гейт путешествий."),
    };
}