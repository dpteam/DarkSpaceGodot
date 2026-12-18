namespace DarkSpace.Core.UI;

/// <summary>
/// Политика подтверждения выхода в главное меню из паузы. Удержание «да» защищает от случайной
/// потери смены, поэтому оно нужно только тогда, когда терять действительно есть что: если смена
/// не начата (хаб до старта, отмена новой игры, пустая сессия), выход выполняется сразу.
/// </summary>
/// <remarks>
/// Чистая логика без Godot-типов: UI паузы лишь спрашивает, нужен ли удерживаемый шаг и сколько
/// секунд держать. Длительность берётся из <see cref="DangerCooldown.MenuExitHoldSeconds"/>.
/// </remarks>
public static class MenuExitPolicy
{
    /// <summary>
    /// Нужно ли удерживать «да» перед выходом в меню.
    /// </summary>
    /// <param name="hasUnsavedRun">
    /// Есть ли незаписанный прогресс смены: активная смена в полёте, в доковом хабе или в интерьере.
    /// </param>
    /// <returns><see langword="true"/> — подтверждение требуется; <see langword="false"/> — выход сразу.</returns>
    public static bool RequiresHold(bool hasUnsavedRun) => hasUnsavedRun;

    /// <summary>
    /// Сколько секунд держать «да» перед выходом в меню.
    /// </summary>
    /// <param name="hasUnsavedRun">Есть ли незаписанный прогресс смены.</param>
    /// <returns>
    /// <see cref="DangerCooldown.MenuExitHoldSeconds"/> для активной смены; 0 — подтверждение
    /// пропускается и выход выполняется немедленно.
    /// </returns>
    public static double EffectiveHoldSeconds(bool hasUnsavedRun)
        => RequiresHold(hasUnsavedRun) ? DangerCooldown.MenuExitHoldSeconds : 0.0;
}