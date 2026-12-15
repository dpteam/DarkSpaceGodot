namespace DarkSpace.Core.Holidays;

/// <summary>
/// Источник текущей даты (UTC, только дата) для определения праздника.
/// </summary>
/// <remarks>
/// Реализация подставляется на границе сессии/хоста; вся логика календаря получает дату
/// только через этот интерфейс или параметр метода, поэтому системные часы в ядре не читаются.
/// </remarks>
public interface IHolidayDateProvider
{
    /// <summary>Текущая дата в UTC без времени и без привязки к часовому поясу.</summary>
    DateOnly UtcDate { get; }
}

/// <summary>
/// Провайдер фиксированной даты для тестов и детерминированных сценариев.
/// </summary>
public sealed class FixedHolidayDateProvider : IHolidayDateProvider
{
    /// <summary>Создаёт провайдер с фиксированной датой UTC.</summary>
    /// <param name="utcDate">Дата, которую будет возвращать провайдер.</param>
    public FixedHolidayDateProvider(DateOnly utcDate)
    {
        UtcDate = utcDate;
    }

    /// <summary>
    /// Создаёт провайдер из момента времени, беря только календарные поля даты без пересчёта пояса.
    /// </summary>
    /// <param name="utcDate">Момент времени, календарная дата которого используется как UTC-дата.</param>
    public FixedHolidayDateProvider(DateTime utcDate)
        : this(DateOnly.FromDateTime(utcDate))
    {
    }

    /// <inheritdoc />
    public DateOnly UtcDate { get; }
}
