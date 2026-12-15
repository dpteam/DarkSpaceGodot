namespace DarkSpace.Core.Holidays;

/// <summary>
/// Простой DTO для хранения/передачи идентификатора праздника в сохранении.
/// </summary>
/// <remarks>
/// Свойство <see cref="HolidayId"/> при записи нормализует значение: неизвестный, пустой
/// или <see langword="null"/> идентификатор читается как <see cref="HolidayIds.None"/>,
/// поэтому повреждённый или устаревший сейв не ломает загрузку.
/// </remarks>
public sealed record HolidaySaveTag
{
    private readonly string _holidayId = HolidayIds.None;

    /// <summary>Создаёт тег без праздника.</summary>
    public HolidaySaveTag()
    {
    }

    /// <summary>Создаёт тег с нормализацией идентификатора.</summary>
    /// <param name="holidayId">Идентификатор праздника или <see langword="null"/>.</param>
    public HolidaySaveTag(string? holidayId)
    {
        _holidayId = HolidayCalendar.NormalizeOrNone(holidayId);
    }

    /// <summary>
    /// Канонический идентификатор праздника; при установке неизвестное значение превращается
    /// в <see cref="HolidayIds.None"/>.
    /// </summary>
    public string HolidayId
    {
        get => _holidayId;
        init => _holidayId = HolidayCalendar.NormalizeOrNone(value);
    }

    /// <summary><see langword="true"/>, если тег не содержит активного праздника.</summary>
    public bool IsNone => string.Equals(_holidayId, HolidayIds.None, StringComparison.Ordinal);

    /// <summary>Нейтральный тег без праздника.</summary>
    public static HolidaySaveTag None { get; } = new();
}
