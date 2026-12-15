namespace DarkSpace.Core.Holidays;

/// <summary>
/// Конфигурация праздничного календаря.
/// </summary>
/// <remarks>
/// По умолчанию модуль выключен: <see cref="Enabled"/> = <see langword="false"/>,
/// <see cref="Schedule"/> пуст, поэтому резолвер возвращает <see cref="HolidayIds.None"/>
/// и игра ведёт себя как с базовым контентом. Готовая включённая конфигурация —
/// <see cref="BuiltinEnabled"/>.
/// </remarks>
public sealed class HolidayConfig
{
    /// <summary>Флаг включения праздничного календаря. По умолчанию <see langword="false"/>.</summary>
    public bool Enabled { get; init; }

    /// <summary>Расписание праздников; пустой список означает базовый контент.</summary>
    public IReadOnlyList<HolidayDefinition> Schedule { get; init; } = Array.Empty<HolidayDefinition>();

    /// <summary>Идентификаторы праздников, принудительно отключённых хостом (без учёта регистра).</summary>
    public IReadOnlyList<string> DisabledIds { get; init; } = Array.Empty<string>();

    /// <summary>Конфигурация по умолчанию: праздники выключены, расписание пустое.</summary>
    public static HolidayConfig Disabled { get; } = new();

    /// <summary>Включённая конфигурация со встроенным расписанием (NewYear, Autumn, Horror).</summary>
    public static HolidayConfig BuiltinEnabled { get; } = new()
    {
        Enabled = true,
        Schedule = HolidayCalendar.CreateBuiltinSchedule(),
    };
}
