using System;
using System.Globalization;
using DarkSpace.Core.Input;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.UI.Input;

namespace DarkSpace.UI.Gameplay;

/// <summary>
/// Тексты и форматирование «быстрых побед» волны 1: расширенные подсказки панелей рынка/доски
/// (без правок <c>src/Core/Input/PromptFormatter.cs</c>), человекочитаемые причины отказов
/// «Каскадёра» и автонавигации, прогноз топлива/заправки.
/// </summary>
/// <remarks>
/// Чисто презентационный слой: ничего не мутирует и не меняет правила игры. Все числа
/// форматируются в инвариантной культуре; глифы действий берутся из <see cref="Controls"/>,
/// чтобы подсказки совпадали с текущим устройством (клавиатура/мышь, Xbox, PlayStation).
/// </remarks>
internal static class QuickWinUi
{
    /// <summary>Порог «мало топлива» для жёлтого цвета (20% бака).</summary>
    public const double FuelWarningFraction = 0.2;

    /// <summary>Порог «критически мало топлива» для красного цвета (10% бака).</summary>
    public const double FuelCriticalFraction = 0.1;

    /// <summary>Порог жёлтого таймера дедлайна контракта, секунды.</summary>
    public const double DeadlineWarningSeconds = 60.0;

    /// <summary>Порог красного/срочного таймера дедлайна контракта, секунды.</summary>
    public const double DeadlineUrgentSeconds = 30.0;

    /// <summary>Клавиатура ли сейчас является устройством подсказок.</summary>
    public static bool KeyboardHints => Controls.HintDevice == InputDeviceKind.KeyboardMouse;

    /// <summary>Подсказка рынка с количеством, сортировкой и прогнозом.</summary>
    public static string MarketHint()
    {
        if (KeyboardHints)
        {
            return "[↑↓] товар · [←→] кол-во: x1/x10/макс · [B] купить · [N] продать · [F] сорт · [M]/[Esc] выход";
        }

        return "D-pad ←→ кол-во · "
            + Controls.Prompt(InputAction.MarketBuy) + " купить · "
            + Controls.Prompt(InputAction.MarketSell) + " продать · "
            + Controls.Prompt(InputAction.UiTabNext) + " сорт · "
            + Controls.Prompt(InputAction.UiBack) + " выход";
    }

    /// <summary>Подсказка доски контрактов с переходом к рынку по «Снабжению».</summary>
    /// <param name="hasActive">Есть ли активный контракт.</param>
    /// <param name="hasOffers">Есть ли предложения на доске.</param>
    /// <param name="supplyCommodityName">Товар «Снабжения» для подсказки рынка (или пусто).</param>
    public static string MissionBoardHint(bool hasActive, bool hasOffers, string? supplyCommodityName)
    {
        bool hasSupply = !string.IsNullOrEmpty(supplyCommodityName);
        if (!hasOffers)
        {
            return KeyboardHints
                ? "Доска пуста · [Esc]/[L] — закрыть"
                : "Доска пуста · " + Controls.Prompt(InputAction.UiBack) + " — закрыть";
        }

        string marketHint = hasSupply
            ? (KeyboardHints ? " · [M]/[B] рынок: «" + supplyCommodityName + "»" : " · " + Controls.Prompt(InputAction.FlightMarket) + " рынок: «" + supplyCommodityName + "»")
            : (KeyboardHints ? " · [M] рынок" : " · " + Controls.Prompt(InputAction.FlightMarket) + " рынок");
        if (KeyboardHints)
        {
            return hasActive
                ? "W/S выбор · [Enter] принять · держите [X] — расторгнуть" + marketHint + " · [Esc]/[L] закрыть"
                : "W/S выбор · [Enter] принять" + marketHint + " · [Esc]/[L] закрыть";
        }

        string abandon = hasActive ? " · держите " + Controls.Prompt(InputAction.MissionAbandon) + " — расторгнуть" : string.Empty;
        return "D-pad выбор · " + Controls.Prompt(InputAction.UiConfirm) + " принять" + abandon + marketHint
            + " · " + Controls.Prompt(InputAction.UiBack) + " закрыть";
    }

    /// <summary>Человекочитаемая причина отказа/события «Каскадёра» по коду <c>CascadeDrive.Reason</c>.</summary>
    /// <param name="reason">Стабильный код из снимка.</param>
    public static string CascadeReasonText(string? reason) => reason switch
    {
        "charging" => "идёт зарядка",
        "jump" => "выполняется прыжок",
        "arrived" => "прибытие, кулдаун",
        "cancelled" => "отменено игроком",
        "target-changed" => "цель изменена",
        "target-invalid" => "цель потеряна",
        "dock-command" => "команда стыковки/посадки",
        "mass-lock" => "гравитационный масс-лок",
        "cooldown" => "привод остывает",
        "landing" => "недоступен в посадке/на поверхности",
        "docked" => "недоступен в доке",
        "flight-mode" => "нужен режим EliteAligned",
        "no-target" => "цель не выбрана",
        "insufficient-fuel" => "недостаточно топлива",
        "no-safe-shell" => "нет безопасной точки прибытия",
        "blocked" => "маршрут заблокирован",
        "destroyed" => "корабль уничтожен",
        "system-changed" => "смена системы",
        "run-abandoned" => "смена прервана",
        "" => string.Empty,
        _ => reason ?? string.Empty,
    };

    /// <summary>Человекочитаемая причина отказа/отмены автонавигации по коду <c>AutoNav.Reason</c>.</summary>
    /// <param name="reason">Стабильный код из снимка.</param>
    public static string AutoNavReasonText(string? reason) => reason switch
    {
        "no-target" => "цель не выбрана",
        "insufficient-fuel" => "недостаточно топлива",
        "docked" => "корабль в доке/на поверхности",
        "landing" => "идёт посадка или взлёт",
        "flight-mode" => "нужен режим EliteAligned",
        "cascade-active" => "«Каскадёр» занят",
        "target-too-fast" => "цель слишком быстрая",
        "destroyed" => "корабль уничтожен",
        "cancelled" => "отменена игроком",
        "manual-thrust" => "ручная тяга",
        "manual-rotation" => "ручное вращение",
        "manual-supercruise" => "ручной суперкруиз",
        "manual-cascade" => "ручной «Каскадёр»",
        "target-changed" => "смена цели",
        "target-invalid" => "цель потеряна",
        "no-progress" => "нет сближения — автопилот снят",
        "brake-distance" => "тормозной путь больше дистанции",
        "overshoot" => "перелёт — аварийное торможение",
        "dock-command" => "команда стыковки/посадки",
        "fuel-low" => "топливо на исходе",
        "fuel-empty" => "топливо закончилось",
        "cascade" => "запущен «Каскадёр»",
        "jump" => "межгалактический прыжок",
        "run-abandoned" => "смена прервана",
        "system-changed" => "смена системы",
        "engaged" => "активна",
        "arrived" => "прибытие",
        "" => string.Empty,
        _ => reason ?? string.Empty,
    };

    /// <summary>Стоимость заправки до полного бака по той же формуле, что и в ядре.</summary>
    /// <param name="fuel">Текущее топливо (масса).</param>
    /// <returns>Цена в кредитах (0 — бак полон).</returns>
    public static int RefuelCost(double fuel)
    {
        double missing = ShipPhysicsProfile.Default.FuelMass - fuel;
        if (missing <= 1e-9)
        {
            return 0;
        }

        return Math.Max(0, (int)Math.Ceiling((missing * WorldSimulation.RefuelPricePerUnit) - 1e-9));
    }

    /// <summary>Доля топлива в баке 0..1.</summary>
    /// <param name="fuel">Текущее топливо (масса).</param>
    public static double FuelFraction(double fuel)
        => Math.Clamp(fuel / ShipPhysicsProfile.Default.FuelMass, 0.0, 1.0);

    /// <summary>Цвет шкалы топлива: зелёный → жёлтый (≤20%) → красный (≤10%).</summary>
    /// <param name="fuel">Текущее топливо (масса).</param>
    public static Godot.Color FuelColor(double fuel)
    {
        double fraction = FuelFraction(fuel);
        if (fraction <= FuelCriticalFraction)
        {
            return RunUiFormat.Red;
        }

        return fraction <= FuelWarningFraction ? RunUiFormat.Yellow : RunUiFormat.Green;
    }

    /// <summary>Цвет таймера дедлайна: зелёный → жёлтый (≤60 с) → красный (≤30 с).</summary>
    /// <param name="remainingSeconds">Остаток времени, секунды.</param>
    public static Godot.Color DeadlineColor(double remainingSeconds)
    {
        if (remainingSeconds <= DeadlineUrgentSeconds)
        {
            return RunUiFormat.Red;
        }

        return remainingSeconds <= DeadlineWarningSeconds ? RunUiFormat.Yellow : RunUiFormat.Green;
    }

    /// <summary>
    /// Цвет таймера дедлайна с учётом полного срока: жёлтый на 25 % срока, красный на 10 % (но не позже 60/30 с).
    /// </summary>
    /// <param name="remainingSeconds">Остаток времени, секунды.</param>
    /// <param name="deadlineSeconds">Полный срок контракта, секунды.</param>
    public static Godot.Color DeadlineColor(double remainingSeconds, double deadlineSeconds)
    {
        return MissionDeadline.LevelFor(remainingSeconds, deadlineSeconds) switch
        {
            MissionDeadline.Level.Expired or MissionDeadline.Level.Urgent => RunUiFormat.Red,
            MissionDeadline.Level.Warning => RunUiFormat.Yellow,
            _ => RunUiFormat.Green,
        };
    }

    /// <summary>Форматирует число с одним знаком после запятой в инвариантной культуре.</summary>
    /// <param name="value">Значение.</param>
    public static string Number1(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);

    /// <summary>Форматирует число с двумя знаками после запятой в инвариантной культуре.</summary>
    /// <param name="value">Значение.</param>
    public static string Number2(double value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>Форматирует целое число в инвариантной культуре.</summary>
    /// <param name="value">Значение.</param>
    public static string Int(double value) => Math.Round(value, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);
}
