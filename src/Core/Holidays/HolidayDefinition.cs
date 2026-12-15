namespace DarkSpace.Core.Holidays;

/// <summary>
/// Описание праздника: стабильный id, RU-название, включительный диапазон дат и косметические подсказки.
/// </summary>
/// <remarks>
/// Диапазон задаётся парами месяц/день. Если <see cref="FromMonth"/>·100 + <see cref="FromDay"/>
/// больше <see cref="ToMonth"/>·100 + <see cref="ToDay"/>, диапазон переходит через границу года
/// (например, 20 декабря — 10 января). Обе границы включительны.
/// </remarks>
public sealed record HolidayDefinition
{
    /// <summary>Стабильный строковый идентификатор из <see cref="HolidayIds"/>.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Отображаемое название на русском.</summary>
    public string DisplayName { get; init; } = string.Empty;

    /// <summary>Месяц начала диапазона (1..12), включительно.</summary>
    public int FromMonth { get; init; }

    /// <summary>День месяца начала диапазона (1..31), включительно.</summary>
    public int FromDay { get; init; }

    /// <summary>Месяц конца диапазона (1..12), включительно.</summary>
    public int ToMonth { get; init; }

    /// <summary>День месяца конца диапазона (1..31), включительно.</summary>
    public int ToDay { get; init; }

    /// <summary>Сезонная метка диапазона.</summary>
    public HolidaySeason Season { get; init; }

    /// <summary>Идентификатор сезонной темы оформления.</summary>
    public string ThemeId { get; init; } = string.Empty;

    /// <summary>Подсказка палитры для процедурного оформления.</summary>
    public string PaletteHint { get; init; } = string.Empty;

    /// <summary>Подсказка скина/косметики для UI и процедурных виджетов.</summary>
    public string SkinHint { get; init; } = string.Empty;

    /// <summary>Форма волны процедурного синтезатора голоса.</summary>
    public string VoiceWave { get; init; } = string.Empty;

    /// <summary>Транспозиция голоса синтезатора в полутонах.</summary>
    public int VoiceTranspose { get; init; }

    /// <summary>Длительность затухания голоса в permille (1000 = базовое значение).</summary>
    public int VoiceDecayPermille { get; init; } = 1000;

    /// <summary>Модуляция («wobble») голоса в permille (0..1000).</summary>
    public int VoiceWobblePermille { get; init; }

    /// <summary>Относительный вес праздничного контента (100 — базовый).</summary>
    public int ContentWeight { get; init; } = 100;

    /// <summary>Приоритет при пересечении диапазонов: большее значение побеждает.</summary>
    public int Priority { get; init; }

    /// <summary>
    /// Проверяет, входит ли дата (месяц/день) в диапазон праздника, включая обе границы.
    /// </summary>
    /// <param name="month">Месяц (1..12).</param>
    /// <param name="day">День месяца.</param>
    /// <returns><see langword="true"/>, если дата попадает в диапазон (с учётом перехода через год).</returns>
    public bool Contains(int month, int day)
    {
        int dateKey = month * 100 + day;
        int fromKey = FromMonth * 100 + FromDay;
        int toKey = ToMonth * 100 + ToDay;
        return fromKey <= toKey
            ? dateKey >= fromKey && dateKey <= toKey
            : dateKey >= fromKey || dateKey <= toKey;
    }
}
