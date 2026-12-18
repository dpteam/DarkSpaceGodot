using System;
using System.Globalization;
using DarkSpace.Core.UniverseMap;

namespace DarkSpace.Core.Navigation;

/// <summary>Русские подписи и форматирование навигации/посещённых мест (инвариантная культура).</summary>
public static class NavigationText
{
    /// <summary>Русское название вида цели.</summary>
    /// <param name="kind">Вид цели.</param>
    /// <returns>Подпись.</returns>
    public static string TargetKind(NavigationTargetKind kind) => kind switch
    {
        NavigationTargetKind.MapNode => "узел карты",
        NavigationTargetKind.System => "система",
        NavigationTargetKind.Planet => "планета",
        NavigationTargetKind.Body => "тело",
        NavigationTargetKind.Station => "станция",
        NavigationTargetKind.Attractor => "аттрактор",
        NavigationTargetKind.NegativeIndex => "отрицательный индекс",
        NavigationTargetKind.Coordinates => "координаты",
        _ => "нет цели",
    };

    /// <summary>Короткая причина отказа.</summary>
    /// <param name="reason">Причина.</param>
    /// <returns>Подпись.</returns>
    public static string Denial(NavigationDenialReason reason) => reason switch
    {
        NavigationDenialReason.None => "можно лететь",
        NavigationDenialReason.NoTarget => "цель не выбрана",
        NavigationDenialReason.SameLocation => "цель совпадает с текущим положением",
        NavigationDenialReason.UnknownTarget => "цель неизвестна",
        NavigationDenialReason.NoFuel => "не хватает топлива",
        NavigationDenialReason.TechLocked => "нужна технология выше",
        NavigationDenialReason.TooFar => "слишком далеко",
        NavigationDenialReason.RangeExceeded => "дальность прыжка мала",
        NavigationDenialReason.Blocked => "цель заблокирована",
        NavigationDenialReason.AttractorLocked => "Аттрактор без допуска",
        NavigationDenialReason.NoPath => "путь не найден",
        NavigationDenialReason.RiskTooHigh => "риск выше допустимого",
        NavigationDenialReason.TimeExceeded => "не хватает времени",
        NavigationDenialReason.InvalidTarget => "некорректная цель",
        _ => "отказ",
    };

    /// <summary>Практическая подсказка к причине отказа.</summary>
    /// <param name="reason">Причина.</param>
    /// <returns>Совет или пустая строка.</returns>
    public static string DenialHint(NavigationDenialReason reason) => reason switch
    {
        NavigationDenialReason.None => string.Empty,
        NavigationDenialReason.NoTarget => "выберите узел карты, Аттрактор или место из списка посещённых",
        NavigationDenialReason.SameLocation => "выберите другую цель или вернитесь в полёт",
        NavigationDenialReason.UnknownTarget => "проверьте имя/индекс цели или обновите карту",
        NavigationDenialReason.NoFuel => "заправьтесь (R в доке), смените корабль или выберите цель ближе",
        NavigationDenialReason.TechLocked => "переключите прогноз технологии клавишей X или изучите технологию",
        NavigationDenialReason.TooFar => "разбейте путь промежуточными точками (R) или используйте Креатив",
        NavigationDenialReason.RangeExceeded => "добавьте промежуточные точки (R) или улучшите двигатель",
        NavigationDenialReason.Blocked => "цель закрыта: снимите блокировку или используйте Креатив",
        NavigationDenialReason.AttractorLocked => "нужен ранг Архитектора и очки входа или включите Креатив (V)",
        NavigationDenialReason.NoPath => "нет пути по иерархии карты — выберите другой узел",
        NavigationDenialReason.RiskTooHigh => "выберите более безопасный маршрут или снизьте риск",
        NavigationDenialReason.TimeExceeded => "сократите маршрут или смените технологию",
        NavigationDenialReason.InvalidTarget => "проверьте параметры цели",
        _ => string.Empty,
    };

    /// <summary>Короткое название шага полёта.</summary>
    /// <param name="kind">Вид шага.</param>
    /// <returns>Подпись.</returns>
    public static string StepKind(TravelStepKind kind) => kind switch
    {
        TravelStepKind.Jump => "прыжок",
        TravelStepKind.Supercruise => "суперкруиз",
        TravelStepKind.Align => "наведение",
        TravelStepKind.Approach => "заход",
        TravelStepKind.Land => "посадка",
        TravelStepKind.Dock => "стыковка",
        TravelStepKind.Scan => "сканирование",
        TravelStepKind.Arrive => "прибытие",
        TravelStepKind.CreativeJump => "креатив-прыжок",
        TravelStepKind.CreativeInstant => "креатив-переход",
        _ => "шаг",
    };

    /// <summary>Короткая сводка плана: дистанция, время, топливо, риск, прыжки.</summary>
    /// <param name="plan">План полёта.</param>
    /// <returns>Строка для карточки/футера.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="plan"/> равен <see langword="null"/>.</exception>
    public static string PlanSummary(TravelPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (!plan.IsFeasible)
        {
            string hint = plan.DenialHint.Length > 0 ? " · " + plan.DenialHint : string.Empty;
            return "НЕЛЬЗЯ: " + Denial(plan.DenialReason) + hint;
        }

        if (plan.IsCreative)
        {
            string arrival = plan.HasArrivalSystem
                ? " · прибытие " + plan.ArrivalGalaxyIndex.ToString(CultureInfo.InvariantCulture)
                    + ":" + plan.ArrivalSystemIndex.ToString(CultureInfo.InvariantCulture)
                : string.Empty;
            if (plan.IsReposition)
            {
                return "КРЕАТИВ: вы уже здесь · перестановка к точке прибытия" + arrival;
            }

            return "КРЕАТИВ: бесплатно и мгновенно · " + plan.Steps.Count.ToString(CultureInfo.InvariantCulture)
                + " шаг. · " + (plan.IsInstant ? "мгновенный переход" : "свободный маршрут") + arrival;
        }

        return (plan.JumpCount > 0 ? "прыжков " + plan.JumpCount.ToString(CultureInfo.InvariantCulture) + " · " : string.Empty)
            + UniverseMapText.Distance(plan.DistanceLy) + " · "
            + UniverseMapText.Eta(plan.EtaSeconds) + " · топливо "
            + UniverseMapText.Fuel(plan.FuelCost) + " · риск "
            + UniverseMapText.Risk(plan.Risk);
    }

    /// <summary>Форматирует число с инвариантной культурой (для отладочных строк).</summary>
    /// <param name="value">Значение.</param>
    /// <param name="format">Формат.</param>
    /// <returns>Строка.</returns>
    public static string Number(double value, string format = "0.##")
        => value.ToString(format, CultureInfo.InvariantCulture);
}
