namespace DarkSpace.Core.Navigation;

/// <summary>
/// Чистые правила доступности действий навигации (кнопки «ЛЕТЕТЬ СЮДА»/«КРЕАТИВ: К ЦЕЛИ» на карте
/// и приём заказа в полёте). Единый источник истины для UI: интерфейс не решает сам, можно ли
/// лететь, а спрашивает ядро — поэтому «цель совпадает с текущим положением» в креативе не
/// блокирует действие, а в обычном режиме блокирует.
/// </summary>
public static class NavigationActionRules
{
    /// <summary>
    /// Проверяет, доступно ли действие полёта к цели для готового плана.
    /// </summary>
    /// <param name="target">Цель полёта или <see langword="null"/>.</param>
    /// <param name="plan">План полёта или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если цель выбрана и план выполним.</returns>
    public static bool CanTravel(NavigationTarget? target, TravelPlan? plan)
        => target is not null
            && target.Kind != NavigationTargetKind.None
            && plan is not null
            && plan.IsFeasible;

    /// <summary>
    /// Проверяет, доступно ли действие креативного перехода: в креативе доступно всё, что даёт
    /// выполнимый план (включая перестановку в текущей системе и свободные координаты).
    /// </summary>
    /// <param name="target">Цель полёта или <see langword="null"/>.</param>
    /// <param name="plan">План полёта или <see langword="null"/>.</param>
    /// <param name="creativeMode">Включён ли креативный режим карты.</param>
    /// <returns><see langword="true"/>, если кнопка креатива должна быть активна.</returns>
    public static bool CanTravelCreative(NavigationTarget? target, TravelPlan? plan, bool creativeMode)
        => creativeMode && CanTravel(target, plan) && plan is not null && plan.IsCreative;

    /// <summary>
    /// Короткая подпись действия для кнопки карты: перестановка, мгновенный переход или обычный полёт.
    /// </summary>
    /// <param name="plan">План полёта или <see langword="null"/>.</param>
    /// <returns>Готовая подпись без культуры-зависимых чисел.</returns>
    public static string ActionLabel(TravelPlan? plan)
    {
        if (plan is null)
        {
            return "ЛЕТЕТЬ СЮДА  [Enter/X]";
        }

        if (plan.IsReposition)
        {
            return "ПЕРЕСТАНОВКА СЮДА  [Enter]";
        }

        return plan.IsCreative ? "КРЕАТИВ: К ЦЕЛИ  [Enter]" : "ЛЕТЕТЬ СЮДА  [Enter/X]";
    }
}