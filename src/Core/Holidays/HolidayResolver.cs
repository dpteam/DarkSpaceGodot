namespace DarkSpace.Core.Holidays;

/// <summary>
/// Чистый детерминированный резолвер праздника по дате.
/// </summary>
/// <remarks>
/// <para>
/// Вход — календарная дата (UTC, без пересчёта часовых поясов) и конфигурация. Системные часы
/// внутри не читаются: дата приходит параметром или через <see cref="IHolidayDateProvider"/>.
/// </para>
/// <para>
/// Правила: выключенная/пустая конфигурация → <see cref="HolidayIds.None"/>; некорректные и
/// неизвестные определения расписания пропускаются; отключённые через
/// <see cref="HolidayConfig.DisabledIds"/> праздники игнорируются; при пересечении диапазонов
/// побеждает больший <see cref="HolidayDefinition.Priority"/>, при равенстве — более ранний
/// элемент <see cref="HolidayConfig.Schedule"/>.
/// </para>
/// </remarks>
public static class HolidayResolver
{
    /// <summary>Определяет идентификатор праздника по моменту времени (используются только дата UTC).</summary>
    /// <param name="utcDate">Дата/момент в UTC; поля даты не пересчитываются в локальный пояс.</param>
    /// <param name="config">Конфигурация календаря; <see langword="null"/> означает выключенный модуль.</param>
    /// <returns>Канонический id праздника или <see cref="HolidayIds.None"/>.</returns>
    public static string Resolve(DateTime utcDate, HolidayConfig? config)
        => ResolveMonthDay(utcDate.Month, utcDate.Day, config);

    /// <summary>Определяет идентификатор праздника по дате UTC.</summary>
    /// <param name="utcDate">Дата UTC.</param>
    /// <param name="config">Конфигурация календаря; <see langword="null"/> означает выключенный модуль.</param>
    /// <returns>Канонический id праздника или <see cref="HolidayIds.None"/>.</returns>
    public static string Resolve(DateOnly utcDate, HolidayConfig? config)
        => ResolveMonthDay(utcDate.Month, utcDate.Day, config);

    /// <summary>Определяет идентификатор праздника по дате из инъецированного провайдера.</summary>
    /// <param name="dateProvider">Провайдер текущей даты UTC.</param>
    /// <param name="config">Конфигурация календаря; <see langword="null"/> означает выключенный модуль.</param>
    /// <returns>Канонический id праздника или <see cref="HolidayIds.None"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="dateProvider"/> равен <see langword="null"/>.</exception>
    public static string Resolve(IHolidayDateProvider dateProvider, HolidayConfig? config)
    {
        ArgumentNullException.ThrowIfNull(dateProvider);
        return Resolve(dateProvider.UtcDate, config);
    }

    /// <summary>Определяет идентификатор праздника по паре месяц/день.</summary>
    /// <param name="month">Месяц (1..12).</param>
    /// <param name="day">День месяца.</param>
    /// <param name="config">Конфигурация календаря; <see langword="null"/> означает выключенный модуль.</param>
    /// <returns>Канонический id праздника или <see cref="HolidayIds.None"/>.</returns>
    public static string ResolveMonthDay(int month, int day, HolidayConfig? config)
        => ResolveDefinitionMonthDay(month, day, config)?.Id ?? HolidayIds.None;

    /// <summary>Находит определение праздника по моменту времени (используются только дата UTC).</summary>
    /// <param name="utcDate">Дата/момент в UTC; поля даты не пересчитываются в локальный пояс.</param>
    /// <param name="config">Конфигурация календаря; <see langword="null"/> означает выключенный модуль.</param>
    /// <returns>Определение из расписания или <see langword="null"/> для <see cref="HolidayIds.None"/>.</returns>
    public static HolidayDefinition? ResolveDefinition(DateTime utcDate, HolidayConfig? config)
        => ResolveDefinitionMonthDay(utcDate.Month, utcDate.Day, config);

    /// <summary>Находит определение праздника по дате UTC.</summary>
    /// <param name="utcDate">Дата UTC.</param>
    /// <param name="config">Конфигурация календаря; <see langword="null"/> означает выключенный модуль.</param>
    /// <returns>Определение из расписания или <see langword="null"/> для <see cref="HolidayIds.None"/>.</returns>
    public static HolidayDefinition? ResolveDefinition(DateOnly utcDate, HolidayConfig? config)
        => ResolveDefinitionMonthDay(utcDate.Month, utcDate.Day, config);

    /// <summary>Находит определение праздника по дате из инъецированного провайдера.</summary>
    /// <param name="dateProvider">Провайдер текущей даты UTC.</param>
    /// <param name="config">Конфигурация календаря; <see langword="null"/> означает выключенный модуль.</param>
    /// <returns>Определение из расписания или <see langword="null"/> для <see cref="HolidayIds.None"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="dateProvider"/> равен <see langword="null"/>.</exception>
    public static HolidayDefinition? ResolveDefinition(IHolidayDateProvider dateProvider, HolidayConfig? config)
    {
        ArgumentNullException.ThrowIfNull(dateProvider);
        return ResolveDefinition(dateProvider.UtcDate, config);
    }

    /// <summary>Находит определение праздника по паре месяц/день с учётом приоритетов и отключений.</summary>
    /// <param name="month">Месяц (1..12).</param>
    /// <param name="day">День месяца.</param>
    /// <param name="config">Конфигурация календаря; <see langword="null"/> означает выключенный модуль.</param>
    /// <returns>Победившее определение или <see langword="null"/>, если праздник не активен.</returns>
    public static HolidayDefinition? ResolveDefinitionMonthDay(int month, int day, HolidayConfig? config)
    {
        if (config is null || !config.Enabled)
        {
            return null;
        }

        if (!HolidayCalendar.IsValidMonthDay(month, day))
        {
            return null;
        }

        IReadOnlyList<HolidayDefinition>? schedule = config.Schedule;
        if (schedule is null || schedule.Count == 0)
        {
            return null;
        }

        HashSet<string>? disabled = BuildDisabledSet(config.DisabledIds);
        HolidayDefinition? best = null;
        for (int i = 0; i < schedule.Count; i++)
        {
            HolidayDefinition? definition = schedule[i];
            if (!HolidayCalendar.IsValidDefinition(definition))
            {
                continue;
            }

            if (disabled is not null && disabled.Contains(definition!.Id))
            {
                continue;
            }

            if (!definition!.Contains(month, day))
            {
                continue;
            }

            // Строго большее: при равном приоритете остаётся более ранний элемент расписания.
            if (best is null || definition.Priority > best.Priority)
            {
                best = definition;
            }
        }

        return best;
    }

    private static HashSet<string>? BuildDisabledSet(IReadOnlyList<string>? disabledIds)
    {
        if (disabledIds is null || disabledIds.Count == 0)
        {
            return null;
        }

        HashSet<string>? set = null;
        for (int i = 0; i < disabledIds.Count; i++)
        {
            string normalized = HolidayCalendar.NormalizeOrNone(disabledIds[i]);
            if (string.Equals(normalized, HolidayIds.None, StringComparison.Ordinal))
            {
                continue;
            }

            set ??= new HashSet<string>(StringComparer.Ordinal);
            set.Add(normalized);
        }

        return set;
    }
}
