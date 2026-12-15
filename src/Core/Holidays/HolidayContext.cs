namespace DarkSpace.Core.Holidays;

/// <summary>
/// Разрешённый контекст праздника: id, определение и удобные детерминированные производные.
/// </summary>
public sealed record HolidayContext
{
    /// <summary>Канонический id праздника; <see cref="HolidayIds.None"/> для базового контента.</summary>
    public string HolidayId { get; init; } = HolidayIds.None;

    /// <summary>Определение праздника из расписания или <see langword="null"/> для <see cref="HolidayIds.None"/>.</summary>
    public HolidayDefinition? Definition { get; init; }

    /// <summary><see langword="true"/>, если праздник не активен.</summary>
    public bool IsNone => string.Equals(HolidayId, HolidayIds.None, StringComparison.Ordinal);

    /// <summary><see langword="true"/>, если активен известный праздник.</summary>
    public bool IsActive => !IsNone;

    /// <summary>Нейтральный контекст без праздника.</summary>
    public static HolidayContext None { get; } = new();

    /// <summary>Создаёт контекст по id; неизвестный или пустой id превращается в <see cref="None"/>.</summary>
    /// <param name="holidayId">Идентификатор праздника.</param>
    /// <returns>Контекст активного праздника или <see cref="None"/>.</returns>
    public static HolidayContext FromId(string? holidayId)
    {
        HolidayDefinition? definition = HolidayCalendar.Find(holidayId);
        return definition is null
            ? None
            : new HolidayContext { HolidayId = definition.Id, Definition = definition };
    }

    /// <summary>Создаёт контекст по определению из расписания.</summary>
    /// <param name="definition">Определение праздника или <see langword="null"/>.</param>
    /// <returns>Контекст праздника или <see cref="None"/>.</returns>
    public static HolidayContext FromDefinition(HolidayDefinition? definition)
    {
        if (definition is null)
        {
            return None;
        }

        HolidayDefinition? known = HolidayCalendar.Find(definition.Id);
        return known is null
            ? None
            : new HolidayContext { HolidayId = known.Id, Definition = definition };
    }

    /// <summary>Определяет праздник по моменту времени UTC и конфигурации.</summary>
    /// <param name="utcDate">Дата/момент в UTC.</param>
    /// <param name="config">Конфигурация календаря.</param>
    /// <returns>Контекст праздника или <see cref="None"/>.</returns>
    public static HolidayContext Resolve(DateTime utcDate, HolidayConfig? config)
        => FromDefinition(HolidayResolver.ResolveDefinition(utcDate, config));

    /// <summary>Определяет праздник по дате UTC и конфигурации.</summary>
    /// <param name="utcDate">Дата UTC.</param>
    /// <param name="config">Конфигурация календаря.</param>
    /// <returns>Контекст праздника или <see cref="None"/>.</returns>
    public static HolidayContext Resolve(DateOnly utcDate, HolidayConfig? config)
        => FromDefinition(HolidayResolver.ResolveDefinition(utcDate, config));

    /// <summary>Определяет праздник по дате из инъецированного провайдера.</summary>
    /// <param name="dateProvider">Провайдер текущей даты UTC.</param>
    /// <param name="config">Конфигурация календаря.</param>
    /// <returns>Контекст праздника или <see cref="None"/>.</returns>
    public static HolidayContext Resolve(IHolidayDateProvider dateProvider, HolidayConfig? config)
        => FromDefinition(HolidayResolver.ResolveDefinition(dateProvider, config));

    /// <summary>
    /// Выводит детерминированный сид с учётом текущего праздника.
    /// Для <see cref="HolidayIds.None"/> совпадает с legacy-сидом.
    /// </summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <param name="baseKind">Базовый тип генератора/контента.</param>
    /// <param name="index">Индекс элемента/попытки.</param>
    /// <returns>Детерминированный 64-битный сид.</returns>
    public ulong DeriveSeed(ulong worldSeed, string baseKind, int index)
        => HolidaySeeds.DeriveSeed(worldSeed, baseKind, index, HolidayId);

    /// <summary>Возвращает детерминированные модификаторы праздника для данного мира.</summary>
    /// <param name="worldSeed">Мировой сид.</param>
    /// <returns>Модификаторы; для <see cref="HolidayIds.None"/> — нейтральные.</returns>
    public HolidayModifiers GetModifiers(ulong worldSeed)
        => HolidayModifiers.For(worldSeed, HolidayId);
}
