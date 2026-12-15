using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Holidays;

/// <summary>
/// Небольшой набор русских тематических фраз для косметического использования
/// (приветствия станции, уведомления, подписи).
/// </summary>
/// <remarks>
/// Тексты — константы, не зависят от текущей культуры и форматирования чисел.
/// Для <see cref="HolidayIds.None"/> и неизвестного id возвращается пустой список/строка.
/// </remarks>
public static class HolidayPhrases
{
    /// <summary>Максимальная длина одной фразы в символах (включая пробелы).</summary>
    public const int MaxLineLength = 120;

    /// <summary>Фразы Нового года.</summary>
    public static IReadOnlyList<string> NewYear { get; } = Array.AsReadOnly(new[]
    {
        "Снег за бортом, оливье в трюме, салют в реакторе. С Новым годом, капитан!",
        "Дед Мороз с грузом подарков уже на подходе — не перехватите его первым.",
        "Ёлка в шлюзе — это не пожар, а корпоративный стандарт праздника.",
        "Бой курантов отменяется: осталось двенадцать кредитов и три рациона.",
        "С Новым годом! Желаем, чтобы льды были только на планетах.",
    });

    /// <summary>Фразы Осени.</summary>
    public static IReadOnlyList<string> Autumn { get; } = Array.AsReadOnly(new[]
    {
        "Листопад в шлюзе: техобслуживание просит не считать это метеоритным потоком.",
        "Урожай собран, налоговая уже точит серпы.",
        "Осень на станции: свет тусклее, чай крепче, трюм тяжелее.",
        "Тыквенный сироп в реакции синтеза — на свой страх и риск.",
        "Пахнет дождём и дешёвым антифризом — значит, сезон открыт.",
    });

    /// <summary>Фразы Хоррора.</summary>
    public static IReadOnlyList<string> Horror { get; } = Array.AsReadOnly(new[]
    {
        "Из тёмного коридора доносится странный скрип. Это просто вентиляция. Наверное.",
        "Не смотрите в иллюминатор после полуночи: там всё равно пустота и один любопытный дрон.",
        "Кассета с записью экипажа стёрлась сама. Списывайте на магнитные бури.",
        "Хэллоуин на орбите: тыквы нет, зато есть аварийное освещение.",
        "Если ваш колобок заговорил голосом станции — это не баг, это атмосфера.",
    });

    /// <summary>Возвращает список фраз для праздника.</summary>
    /// <param name="holidayId">Идентификатор праздника или <see langword="null"/>.</param>
    /// <returns>Непустой список для известного праздника; пустой массив для <c>none</c>/неизвестного id.</returns>
    public static IReadOnlyList<string> Get(string? holidayId)
    {
        string normalized = HolidayCalendar.NormalizeOrNone(holidayId);
        return normalized switch
        {
            HolidayIds.NewYear => NewYear,
            HolidayIds.Autumn => Autumn,
            HolidayIds.Horror => Horror,
            _ => Array.Empty<string>(),
        };
    }

    /// <summary>
    /// Детерминированно выбирает фразу по сиду и индексу.
    /// </summary>
    /// <param name="holidayId">Идентификатор праздника или <see langword="null"/>.</param>
    /// <param name="seed">Сид выбора.</param>
    /// <param name="index">Индекс слота/попытки.</param>
    /// <returns>Выбранная фраза или пустая строка для <c>none</c>/неизвестного id.</returns>
    public static string Pick(string? holidayId, ulong seed, int index = 0)
    {
        string normalized = HolidayCalendar.NormalizeOrNone(holidayId);
        if (string.Equals(normalized, HolidayIds.None, StringComparison.Ordinal))
        {
            return string.Empty;
        }

        IReadOnlyList<string> lines = Get(normalized);
        if (lines.Count == 0)
        {
            return string.Empty;
        }

        ulong hash = SeedHelper.Combine(
            seed,
            SeedHelper.FromString("holiday-phrase"),
            (ulong)(uint)index,
            SeedHelper.FromString(normalized));
        int pick = (int)(hash % (ulong)lines.Count);
        return lines[pick];
    }
}
