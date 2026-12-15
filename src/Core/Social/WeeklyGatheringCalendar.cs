using System;
using System.Globalization;

namespace DarkSpace.Core.Social;

/// <summary>
/// Календарная метка недели сходки: абсолютный номер недели, ISO-год, ISO-неделя и код вида <c>СХ-2026-W51</c>.
/// </summary>
/// <param name="WeekNumber">Абсолютный номер недели от эпохи (0 — ISO-неделя 1970-W01).</param>
/// <param name="IsoYear">ISO-год недели (может отличаться от календарного на границе года).</param>
/// <param name="IsoWeek">Номер ISO-недели в году (1..53).</param>
/// <param name="Code">Человекочитаемый код сходки, например <c>СХ-2026-W51</c>.</param>
public readonly record struct WeekStamp(int WeekNumber, int IsoYear, int IsoWeek, string Code);

/// <summary>
/// Культурно-независимый календарь ISO-недель для «Сходки недели».
/// </summary>
/// <remarks>
/// В ядре нет обращений к <c>DateTime.Now</c>: дата передаётся снаружи (<see cref="DateOnly"/>),
/// а UI-граница сама вычисляет локальную дату и вызывает <see cref="FromDate(DateOnly)"/>.
/// Неделя начинается в понедельник; ISO-год определяется по четвергу недели, поэтому
/// переход через Новый год обрабатывается корректно (например, 30.12.2024 — это уже
/// <c>СХ-2025-W01</c>).
/// </remarks>
public static class WeeklyGatheringCalendar
{
    /// <summary>Понедельник ISO-недели 1970-W01, принятый за абсолютный номер недели 0.</summary>
    public static readonly DateOnly Epoch = new(1969, 12, 29);

    private static readonly int EpochDayNumber = Epoch.DayNumber;

    /// <summary>
    /// Возвращает метку недели для календарной даты (дата инжектируется снаружи, не берётся из системных часов).
    /// </summary>
    /// <param name="date">Локальная или UTC-дата, определённая на границе приложения.</param>
    /// <returns>Метка недели с абсолютным номером, ISO-годом, ISO-неделей и кодом.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если понедельник недели выходит за пределы поддерживаемого календаря.</exception>
    public static WeekStamp FromDate(DateOnly date)
    {
        int days = date.DayNumber - EpochDayNumber;
        int weekNumber = days >= 0 ? days / 7 : -((-days + 6) / 7);
        long mondayDay = EpochDayNumber + ((long)weekNumber * 7L);
        if (mondayDay < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(date), date, "Дата слишком ранняя для недельного календаря сходок.");
        }

        return Build(weekNumber, DateOnly.FromDayNumber((int)mondayDay));
    }

    /// <summary>
    /// Преобразует абсолютный номер недели в метку недели.
    /// </summary>
    /// <param name="weekNumber">Абсолютный номер недели (0 — ISO-неделя 1970-W01).</param>
    /// <returns>Метка недели с ISO-годом и ISO-неделей.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если неделя выходит за пределы календаря <see cref="DateOnly"/>.</exception>
    public static WeekStamp FromWeekNumber(int weekNumber)
    {
        long mondayDay = EpochDayNumber + ((long)weekNumber * 7L);
        if (mondayDay < 0 || mondayDay + 3 > DateOnly.MaxValue.DayNumber)
        {
            throw new ArgumentOutOfRangeException(nameof(weekNumber), weekNumber, "Номер недели вне поддерживаемого диапазона.");
        }

        return Build(weekNumber, DateOnly.FromDayNumber((int)mondayDay));
    }

    /// <summary>
    /// Форматирует код сходки по ISO-году и ISO-неделе в инвариантной культуре.
    /// </summary>
    /// <param name="isoYear">ISO-год.</param>
    /// <param name="isoWeek">ISO-неделя (1..53).</param>
    /// <returns>Код вида <c>СХ-2026-W51</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если год или неделя вне допустимого диапазона.</exception>
    public static string FormatCode(int isoYear, int isoWeek)
    {
        if (isoYear is < 1 or > 9999)
        {
            throw new ArgumentOutOfRangeException(nameof(isoYear), isoYear, "ISO-год должен быть в диапазоне 1..9999.");
        }

        if (isoWeek is < 1 or > 53)
        {
            throw new ArgumentOutOfRangeException(nameof(isoWeek), isoWeek, "ISO-неделя должна быть в диапазоне 1..53.");
        }

        return "СХ-"
            + isoYear.ToString("0000", CultureInfo.InvariantCulture)
            + "-W"
            + isoWeek.ToString("00", CultureInfo.InvariantCulture);
    }

    private static WeekStamp Build(int weekNumber, DateOnly monday)
    {
        DateOnly thursday = monday.AddDays(3);
        int isoYear = thursday.Year;
        int isoWeek = ((thursday.DayOfYear - 1) / 7) + 1;
        return new WeekStamp(weekNumber, isoYear, isoWeek, FormatCode(isoYear, isoWeek));
    }
}
