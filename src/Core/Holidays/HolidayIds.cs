namespace DarkSpace.Core.Holidays;

/// <summary>
/// Стабильные строковые идентификаторы праздников (lowercase-токены).
/// </summary>
/// <remarks>
/// Строка <see cref="None"/> означает отсутствие праздника и базовый контент.
/// Идентификаторы попадают в сохранения и сетевые снимки, поэтому менять их нельзя.
/// </remarks>
public static class HolidayIds
{
    /// <summary>Праздник отсутствует (базовый контент).</summary>
    public const string None = "none";

    /// <summary>Новый год (зимний диапазон, переходит через границу года).</summary>
    public const string NewYear = "newyear";

    /// <summary>Осень (сезонный диапазон).</summary>
    public const string Autumn = "autumn";

    /// <summary>Хоррор (сезонный диапазон).</summary>
    public const string Horror = "horror";
}

/// <summary>Сезонная метка праздничного диапазона.</summary>
public enum HolidaySeason
{
    /// <summary>Сезон не задан / базовый контент.</summary>
    None = 0,

    /// <summary>Зима.</summary>
    Winter = 1,

    /// <summary>Осень.</summary>
    Autumn = 2,

    /// <summary>Хоррор.</summary>
    Horror = 3,
}
