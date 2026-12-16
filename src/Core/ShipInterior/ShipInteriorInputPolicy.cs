namespace DarkSpace.Core.ShipInterior;

/// <summary>Высокоуровневая команда ввода прогулки по кораблю, вычисляемая чистой политикой.</summary>
public enum ShipInteriorInputCommand
{
    /// <summary>Нет действия.</summary>
    None,

    /// <summary>Закрыть открытую информационную панель (Esc/B/Start/E/Enter/ЛКМ).</summary>
    ClosePanel,

    /// <summary>Открыть паузу поверх интерьера (Esc/B/Start; не выход из корабля).</summary>
    OpenPause,

    /// <summary>Выйти из прогулки в кокпит (K/L3).</summary>
    ExitCockpit,
}

/// <summary>
/// Чистая политика клавиш «назад/пауза/выход» в интерьере корабля: <c>Esc</c>/<c>B</c>/<c>Start</c>
/// открывают паузу, <c>K</c>/<c>L3</c> возвращают в кокпит, а открытая панель первым Esc закрывается.
/// </summary>
public static class ShipInteriorInputPolicy
{
    /// <summary>Разрешает команду верхнего уровня по состояниям модели и нажатым действиям.</summary>
    /// <param name="panelOpen">Открыта ли информационная панель.</param>
    /// <param name="pauseOpen">Открыта ли пауза поверх прогулки.</param>
    /// <param name="uiPausePressed">Нажата ли пауза (Esc/B/Start).</param>
    /// <param name="uiBackPressed">Нажата ли кнопка «назад» (Esc/B/тач-назад).</param>
    /// <param name="uiConfirmPressed">Нажато ли подтверждение (закрывает панель).</param>
    /// <param name="uiInteractPressed">Нажато ли взаимодействие (закрывает панель).</param>
    /// <param name="shipInteriorPressed">Нажата ли клавиша входа/выхода из прогулки (K/L3).</param>
    public static ShipInteriorInputCommand Resolve(
        bool panelOpen,
        bool pauseOpen,
        bool uiPausePressed,
        bool uiBackPressed,
        bool uiConfirmPressed,
        bool uiInteractPressed,
        bool shipInteriorPressed)
    {
        if (pauseOpen)
        {
            return ShipInteriorInputCommand.None;
        }

        if (panelOpen)
        {
            return uiPausePressed || uiBackPressed || uiConfirmPressed || uiInteractPressed
                ? ShipInteriorInputCommand.ClosePanel
                : ShipInteriorInputCommand.None;
        }

        if (uiPausePressed || uiBackPressed)
        {
            return ShipInteriorInputCommand.OpenPause;
        }

        return shipInteriorPressed
            ? ShipInteriorInputCommand.ExitCockpit
            : ShipInteriorInputCommand.None;
    }
}
