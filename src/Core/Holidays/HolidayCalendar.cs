namespace DarkSpace.Core.Holidays;

/// <summary>
/// Встроенный календарь праздников, валидация определений и нормализация идентификаторов.
/// </summary>
/// <remarks>
/// Диапазоны взяты из референса <c>docs/ref-holidays-dpt-social.md</c>:
/// Новый год 12-20..01-10, Осень 09-20..10-20, Хоррор 10-25..11-02.
/// Неизвестный, пустой или выключенный идентификатор всегда нормализуется в <see cref="HolidayIds.None"/>.
/// </remarks>
public static class HolidayCalendar
{
    private const int LeapYearForValidation = 2000;

    private static readonly int[] DaysInMonthTable =
    {
        0, 31, 29, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31,
    };

    private static readonly HolidayDefinition[] BuiltinDefinitions =
    {
        new()
        {
            Id = HolidayIds.NewYear,
            DisplayName = "Новый год",
            FromMonth = 12,
            FromDay = 20,
            ToMonth = 1,
            ToDay = 10,
            Season = HolidaySeason.Winter,
            ThemeId = "newyear",
            PaletteHint = "gold-midnight-blue",
            SkinHint = "newyear",
            VoiceWave = "sine",
            VoiceTranspose = 5,
            VoiceDecayPermille = 1500,
            VoiceWobblePermille = 0,
            ContentWeight = 120,
            Priority = 30,
        },
        new()
        {
            Id = HolidayIds.Autumn,
            DisplayName = "Осень",
            FromMonth = 9,
            FromDay = 20,
            ToMonth = 10,
            ToDay = 20,
            Season = HolidaySeason.Autumn,
            ThemeId = "autumn",
            PaletteHint = "burnt-ochre-parchment",
            SkinHint = "autumn",
            VoiceWave = "triangle",
            VoiceTranspose = -4,
            VoiceDecayPermille = 1250,
            VoiceWobblePermille = 0,
            ContentWeight = 100,
            Priority = 10,
        },
        new()
        {
            Id = HolidayIds.Horror,
            DisplayName = "Хоррор",
            FromMonth = 10,
            FromDay = 25,
            ToMonth = 11,
            ToDay = 2,
            Season = HolidaySeason.Horror,
            ThemeId = "horror",
            PaletteHint = "blood-black-lowchroma",
            SkinHint = "horror",
            VoiceWave = "sawtooth",
            VoiceTranspose = -12,
            VoiceDecayPermille = 1600,
            VoiceWobblePermille = 180,
            ContentWeight = 100,
            Priority = 20,
        },
    };

    /// <summary>Встроенные определения праздников в стабильном порядке (NewYear, Autumn, Horror).</summary>
    public static IReadOnlyList<HolidayDefinition> Builtin { get; } = Array.AsReadOnly(BuiltinDefinitions);

    /// <summary>Возвращает копию встроенного расписания для конфигурации хоста.</summary>
    /// <returns>Новый изменяемый список с копиями ссылок на встроенные определения.</returns>
    public static IReadOnlyList<HolidayDefinition> CreateBuiltinSchedule()
    {
        var copy = new HolidayDefinition[BuiltinDefinitions.Length];
        for (int i = 0; i < BuiltinDefinitions.Length; i++)
        {
            copy[i] = BuiltinDefinitions[i];
        }

        return copy;
    }

    /// <summary>Находит встроенное определение по идентификатору (без учёта регистра и пробелов).</summary>
    /// <param name="id">Идентификатор праздника или <see langword="null"/>.</param>
    /// <returns>Определение праздника или <see langword="null"/>, если id неизвестен или равен <see cref="HolidayIds.None"/>.</returns>
    public static HolidayDefinition? Find(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        string normalized = id.Trim().ToLowerInvariant();
        for (int i = 0; i < BuiltinDefinitions.Length; i++)
        {
            if (string.Equals(BuiltinDefinitions[i].Id, normalized, StringComparison.Ordinal))
            {
                return BuiltinDefinitions[i];
            }
        }

        return null;
    }

    /// <summary>Проверяет, является ли идентификатор известным праздником календаря.</summary>
    /// <param name="id">Проверяемый идентификатор.</param>
    /// <returns><see langword="true"/> для известного праздника; <see langword="false"/> для <c>none</c>/неизвестного.</returns>
    public static bool IsKnownId(string? id) => Find(id) is not null;

    /// <summary>
    /// Нормализует идентификатор: приводит к lowercase-токену известного праздника,
    /// а пустые, <see langword="null"/> и неизвестные значения заменяет на <see cref="HolidayIds.None"/>.
    /// </summary>
    /// <param name="id">Входной идентификатор.</param>
    /// <returns>Канонический id праздника или <see cref="HolidayIds.None"/>.</returns>
    public static string NormalizeOrNone(string? id)
    {
        HolidayDefinition? definition = Find(id);
        return definition is null ? HolidayIds.None : definition.Id;
    }

    /// <summary>Проверяет корректность пары месяц/день (29 февраля допускается).</summary>
    /// <param name="month">Месяц.</param>
    /// <param name="day">День месяца.</param>
    /// <returns><see langword="true"/>, если пара может существовать в календаре.</returns>
    public static bool IsValidMonthDay(int month, int day)
    {
        if (month < 1 || month > 12 || day < 1)
        {
            return false;
        }

        // 2000 — високосный год, поэтому 29 февраля считается допустимой границей диапазона.
        return day <= DaysInMonthTable[month] && day <= DateTime.DaysInMonth(LeapYearForValidation, month);
    }

    /// <summary>
    /// Проверяет, что определение пригодно для расписания: известный канонический id,
    /// непустое имя, корректные даты, сезон, тема и положительный вес.
    /// </summary>
    /// <param name="definition">Проверяемое определение.</param>
    /// <returns><see langword="true"/>, если определение не будет отброшено резолвером.</returns>
    public static bool IsValidDefinition(HolidayDefinition? definition)
    {
        if (definition is null)
        {
            return false;
        }

        string canonicalId = NormalizeOrNone(definition.Id);
        if (string.Equals(canonicalId, HolidayIds.None, StringComparison.Ordinal)
            || !string.Equals(canonicalId, definition.Id, StringComparison.Ordinal))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(definition.DisplayName))
        {
            return false;
        }

        if (!IsValidMonthDay(definition.FromMonth, definition.FromDay)
            || !IsValidMonthDay(definition.ToMonth, definition.ToDay))
        {
            return false;
        }

        if (!Enum.IsDefined(typeof(HolidaySeason), definition.Season))
        {
            return false;
        }

        if (definition.ThemeId is null
            || definition.PaletteHint is null
            || definition.SkinHint is null
            || definition.VoiceWave is null)
        {
            return false;
        }

        if (definition.ContentWeight <= 0 || definition.Priority < 0)
        {
            return false;
        }

        if (definition.VoiceDecayPermille <= 0
            || definition.VoiceWobblePermille < 0
            || definition.VoiceWobblePermille > 1000)
        {
            return false;
        }

        return true;
    }
}
