using System;
using System.Collections.Generic;
using DarkSpace.Core.Systems.Economy;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Social;

/// <summary>
/// Генератор «Сходки недели»: детерминированная функция от абсолютного номера недели и мирового сида.
/// </summary>
/// <remarks>
/// Не использует <c>DateTime.Now</c>, <see cref="System.Random"/> и текущую культуру.
/// Одинаковые <c>(weekNumber, worldSeed)</c> всегда дают одинаковую сходку.
/// Награда косметическая: запись, глиф и печать. Пропуск недели ничего не отнимает.
/// </remarks>
public static class WeeklyGatheringGenerator
{
    private static readonly string[] SystemNames =
    {
        "Одиалют-Прайм", "Тихий Штурман", "Приход-12", "Седьмой Каскад",
        "Врата Ордена", "Бэкап-Прайм", "Архив-16", "Соляной Предел",
        "Окраина Одиалюты", "Свеча Архитектора", "Усталый Маяк", "Полустанок-9",
    };

    private static readonly string[] PlanetNames =
    {
        "Тёплый Пир", "Стеклянная Нива", "Ржавый Рассвет", "Тихая Заводь",
        "Соль-4", "Последний Сад", "Угольный Приход", "Латунная Луна",
        "Медный Ветер", "Ковчег-Малый", "Пепел-2", "Рай-Склад",
    };

    private static readonly string[] TradeTitles =
    {
        "Сходка «Десятина наоборот»",
        "Сходка «Усталый штурман»",
        "Сходка «Золотая каюта»",
    };

    private static readonly string[] SurveyTitles =
    {
        "Сходка «Чистый компас»",
        "Сходка «Карта без белых пятен»",
        "Сходка «Тихая разведка»",
    };

    private static readonly string[] LongHaulTitles =
    {
        "Сходка «Полный бак»",
        "Сходка «Край карты»",
        "Сходка «Ни шагу назад»",
    };

    private static readonly string[] TradeModifiers =
    {
        "Устав «Десятина наоборот»",
        "Устав «Рынок без выходных»",
        "Устав «Считаем чужие кредиты»",
    };

    private static readonly string[] SurveyModifiers =
    {
        "Устав «Чистый компас»",
        "Устав «Без белых пятен»",
        "Устав «Тихая разведка»",
    };

    private static readonly string[] LongHaulModifiers =
    {
        "Устав «Полный бак»",
        "Устав «Край карты»",
        "Устав «Ни шагу назад»",
    };

    private static readonly string[] TradeDescriptions =
    {
        "Архитектор открыл небесную биржу: Орден спорит с Приходом, чья очередь платить десятину. Считайте каждый кредит и не спрашивайте, куда ушёл один.",
        "Приход объявил неделю честной торговли: Архитектор видит каждую сделку, а Орден делает вид, что не подглядывает.",
        "Усталый штурман загрузил трюм сомнительным оптимизмом. Приход обещает премию, а Архитектор — бэкап души каждому, кто закончит сделку в плюс.",
    };

    private static readonly string[] SurveyDescriptions =
    {
        "Орден снаряжает разведку к краю карты, а Приход делает ставки, вернётся ли кто-нибудь. Архитектор уже сохранил черновик отчёта.",
        "На этой неделе Архитектор просит негеройских подвигов: долететь, посмотреть, записать. Орден зовёт это наукой, Приход - командировкой.",
        "Космос молчит, и это подозрительно. Приход считает, что это план Архитектора, а Орден - что это его инициатива.",
    };

    private static readonly string[] LongHaulDescriptions =
    {
        "Приход отправляет дальний рейс за горизонт карты: обратно вернутся не все, но отчёт сдадут точно в срок. Архитектор лично поставит печать.",
        "Орден напоминает: долгий рейс - не повод забыть про десятину. Архитектор напоминает: долгий рейс - не повод забыть про топливо.",
        "Архитектор продлил смену в свою честь: летите далеко, работайте долго, жалуйтесь вежливо. Приход уже готовит благодарственное письмо.",
    };

    /// <summary>
    /// Генерирует сходку для абсолютного номера недели и мирового сида.
    /// </summary>
    /// <param name="weekNumber">Абсолютный номер недели (0 - ISO-неделя 1970-W01).</param>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <returns>Детерминированная сходка недели.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="weekNumber"/> вне календарного диапазона.</exception>
    public static WeeklyGathering Generate(int weekNumber, ulong worldSeed)
    {
        WeekStamp stamp = WeeklyGatheringCalendar.FromWeekNumber(weekNumber);
        ulong weekSeed = SeedHelper.Combine(worldSeed, "friendslop", unchecked((ulong)(long)weekNumber));
        ulong seed = SeedHelper.Combine(weekSeed, stamp.Code);
        var random = new DeterministicRandom(seed);

        GatheringTheme theme = (GatheringTheme)random.NextInt(0, 3);
        string[] titles = theme switch
        {
            GatheringTheme.Trade => TradeTitles,
            GatheringTheme.Survey => SurveyTitles,
            _ => LongHaulTitles,
        };
        string[] modifiers = theme switch
        {
            GatheringTheme.Trade => TradeModifiers,
            GatheringTheme.Survey => SurveyModifiers,
            _ => LongHaulModifiers,
        };
        string[] descriptions = theme switch
        {
            GatheringTheme.Trade => TradeDescriptions,
            GatheringTheme.Survey => SurveyDescriptions,
            _ => LongHaulDescriptions,
        };
        string themeId = theme switch
        {
            GatheringTheme.Trade => "trade",
            GatheringTheme.Survey => "survey",
            _ => "long-haul",
        };
        string themeTitle = theme switch
        {
            GatheringTheme.Trade => "ТОРГОВАЯ СХОДКА",
            GatheringTheme.Survey => "ИССЛЕДОВАТЕЛЬСКАЯ СХОДКА",
            _ => "ДАЛЬНИЙ РЕЙС",
        };
        string rewardGlyph = theme switch
        {
            GatheringTheme.Trade => "◆",
            GatheringTheme.Survey => "✦",
            _ => "➤",
        };
        string rewardSeal = theme switch
        {
            GatheringTheme.Trade => "Казначея",
            GatheringTheme.Survey => "Разведчика",
            _ => "Дальнего рейса",
        };
        string rewardMark = theme switch
        {
            GatheringTheme.Trade => "Торговая жилка",
            GatheringTheme.Survey => "Чистый маршрут",
            _ => "Край карты",
        };

        int titleIndex = random.NextInt(titles.Length);
        int modifierIndex = random.NextInt(modifiers.Length);
        int descriptionIndex = random.NextInt(descriptions.Length);
        string system = SystemNames[random.NextInt(SystemNames.Length)];
        string planet = PlanetNames[random.NextInt(PlanetNames.Length)];
        int commodityId = random.NextInt(CommodityCatalog.Count);
        string commodity = CommodityCatalog.GetById(commodityId).Name;

        string rewardTitle = "Запись «" + rewardMark + "» и печать «" + rewardSeal + "»";
        string rewardDescription = "Косметика и запись на доске почёта, без кредитов и силы. Пропуск недели ничего не отнимает.";

        return new WeeklyGathering(
            stamp.WeekNumber,
            stamp.IsoYear,
            stamp.IsoWeek,
            stamp.Code,
            seed,
            theme,
            themeId,
            themeTitle,
            titles[titleIndex],
            modifiers[modifierIndex],
            descriptions[descriptionIndex],
            system,
            planet,
            commodity,
            commodityId,
            rewardGlyph,
            rewardTitle,
            rewardDescription);
    }
}
