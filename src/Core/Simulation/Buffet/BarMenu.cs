using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Simulation.Buffet;

/// <summary>
/// Позиция меню буфета «Усталый штурман»: стабильный id, название, цена и реплики бармена.
/// </summary>
/// <param name="Id">Стабильный id позиции (0..4, совпадает с индексом в <see cref="BarMenu.Items"/>).</param>
/// <param name="Name">Полное название позиции для меню и уведомлений.</param>
/// <param name="ShortName">Короткое название («чай», «компот», …) для строки «С собой: …».</param>
/// <param name="Description">Короткая строка вкуса/эффекта для панели заказа.</param>
/// <param name="PriceCredits">Цена в кредитах.</param>
/// <param name="TakeawayAllowed">Можно ли взять с собой (борщ «Орбита» — только здесь).</param>
/// <param name="HereLine">Реплика бармена для заказа «здесь» (без префикса).</param>
/// <param name="TakeawayLine">Реплика бармена для заказа «с собой» (пустая, если навынос нельзя).</param>
public sealed record BarMenuItem(
    int Id,
    string Name,
    string ShortName,
    string Description,
    int PriceCredits,
    bool TakeawayAllowed,
    string HereLine,
    string TakeawayLine);

/// <summary>Результат проверки/применения заказа буфета (data-only, не зависит от Godot).</summary>
/// <param name="Success">Заказ принят и оплачен.</param>
/// <param name="Code">Стабильный код уведомления ядра (<c>bar-order-here</c>, <c>bar-order-takeaway</c>, <c>bar-order-denied</c>, <c>bar-order-credits</c>).</param>
/// <param name="Text">Готовый текст уведомления/реплики бармена.</param>
/// <param name="Item">Выбранная позиция меню или <see langword="null"/> для несуществующего id.</param>
/// <param name="PriceCredits">Цена позиции (0 для несуществующего id).</param>
/// <param name="Takeaway">Заказ был «с собой».</param>
public sealed record BarOrderOutcome(
    bool Success,
    string Code,
    string Text,
    BarMenuItem? Item,
    int PriceCredits,
    bool Takeaway);

/// <summary>
/// Детерминированное меню буфета «Усталый штурман»: пять позиций, цены 6–15 кр.
/// </summary>
/// <remarks>
/// Чистые данные без Godot-типов и без текущей культуры: одинаковые id всегда дают одинаковые
/// названия/цены/реплики. Продажа еды обратно не предусмотрена — только покупка и употребление.
/// </remarks>
public static class BarMenu
{
    /// <summary>Id чая «Калибровка Души» (8 кр., можно с собой).</summary>
    public const int TeaId = 0;

    /// <summary>Id компота «Тёмный Разрыв» (6 кр., можно с собой).</summary>
    public const int KompotId = 1;

    /// <summary>Id кофе «Доп» (10 кр., можно с собой).</summary>
    public const int CoffeeId = 2;

    /// <summary>Id рационов «Валидол» (12 кр., можно с собой).</summary>
    public const int RationsId = 3;

    /// <summary>Id борща «Орбита» (15 кр., только здесь).</summary>
    public const int BorschId = 4;

    /// <summary>Число позиций меню.</summary>
    public const int Count = 5;

    private static readonly BarMenuItem[] MenuItems =
    {
        new(
            TeaId,
            "Чай «Калибровка Души»",
            "чай",
            "Тёплый. Калибрует душу и настроение.",
            8,
            true,
            "Тёплый. Второй глоток — как молитва, третий — как незакрытый тикет.",
            "Держи. Крышка закручена, надежда — тоже. В инвентарь — после обновления."),
        new(
            KompotId,
            "Компот «Тёмный Разрыв»",
            "компот",
            "Прохладный. Витамины и немного тишины.",
            6,
            true,
            "Двадцать лет выдержки в вакууме. Кредиты списаны, совесть — нет.",
            "Не открывай в шлюзе: вакуум обидится."),
        new(
            CoffeeId,
            "Кофе «Доп»",
            "кофе",
            "Бодрит. Допинг для единицы учёта.",
            10,
            true,
            "Два глотка — и ты снова похож на единицу учёта.",
            "Термокружка держит тепло дольше, чем Архитектор — обещания."),
        new(
            RationsId,
            "Рационы «Валидол»",
            "рационы",
            "Сухпаёк. Сытно, дёшево, по-походному.",
            12,
            true,
            "Сухпаёк сухой, зато настроение сытое.",
            "Вскроешь на планете — вспомнишь буфет добрым словом."),
        new(
            BorschId,
            "Борщ «Орбита»",
            "борщ",
            "Горячее. Только здесь, навынос нельзя.",
            15,
            false,
            "Только здесь: в скафандре борщ — это уже подвиг.",
            string.Empty),
    };

    /// <summary>Позиции меню в стабильном порядке id 0..4 (только чтение).</summary>
    public static IReadOnlyList<BarMenuItem> Items => MenuItems;

    /// <summary>Находит позицию меню по id или возвращает <see langword="null"/>.</summary>
    /// <param name="itemId">Стабильный id позиции.</param>
    public static BarMenuItem? Find(int itemId)
        => itemId >= 0 && itemId < MenuItems.Length ? MenuItems[itemId] : null;

    /// <summary>Возвращает цену позиции в кредитах (0 для несуществующего id).</summary>
    /// <param name="itemId">Стабильный id позиции.</param>
    public static int PriceOf(int itemId) => Find(itemId)?.PriceCredits ?? 0;
}

/// <summary>
/// Правила заказа буфета: проверка позиции, режима «здесь/с собой» и кредитов, сборка реплики бармена.
/// Используется и ядром (<see cref="WorldSimulation"/>), и предрейсовым кошельком хаба (<c>GameContext</c>).
/// </summary>
public static class BarOrderRules
{
    /// <summary>Код отказа: неверная позиция/режим/условия.</summary>
    public const string DeniedCode = "bar-order-denied";

    /// <summary>Код отказа: не хватает кредитов.</summary>
    public const string CreditsCode = "bar-order-credits";

    /// <summary>Код успешного заказа «здесь».</summary>
    public const string HereCode = "bar-order-here";

    /// <summary>Код успешного заказа «с собой».</summary>
    public const string TakeawayCode = "bar-order-takeaway";

    /// <summary>Код шуточной реплики бармена после пятой позиции «здесь» за смену.</summary>
    public const string FifthOrderCode = "bar-order-fifth";

    /// <summary>Реплика бармена на пятую позицию «здесь» за смену.</summary>
    public const string FifthOrderLine =
        "Бармен: «Ты не первый, кто считает, что чай заменяет сон. Сон, кстати, бесплатный — койки в кубрике.»";

    /// <summary>
    /// Проверяет заказ буфета и возвращает результат с готовой репликой; кредиты не меняет.
    /// </summary>
    /// <param name="itemId">Стабильный id позиции меню.</param>
    /// <param name="takeaway"><see langword="true"/> — «с собой», <see langword="false"/> — «здесь».</param>
    /// <param name="credits">Доступный баланс кредитов.</param>
    /// <returns>Итог проверки; при <see cref="BarOrderOutcome.Success"/> вызывающий списывает цену и пишет счётчики.</returns>
    public static BarOrderOutcome Evaluate(int itemId, bool takeaway, double credits)
    {
        BarMenuItem? item = BarMenu.Find(itemId);
        if (item is null)
        {
            return new BarOrderOutcome(
                false,
                DeniedCode,
                "Буфет: такого блюда в меню нет. Архитектор не одобряет импровизацию.",
                null,
                0,
                takeaway);
        }

        if (takeaway && !item.TakeawayAllowed)
        {
            return new BarOrderOutcome(
                false,
                DeniedCode,
                "Буфет: " + item.Name + " — только здесь. В скафандре борщ — это уже вызов.",
                item,
                item.PriceCredits,
                takeaway);
        }

        if (!double.IsFinite(credits) || credits + 1e-9 < item.PriceCredits)
        {
            string have = (double.IsFinite(credits) ? Math.Max(0.0, credits) : 0.0)
                .ToString("0.##", CultureInfo.InvariantCulture);
            string price = item.PriceCredits.ToString(CultureInfo.InvariantCulture);
            return new BarOrderOutcome(
                false,
                CreditsCode,
                "Буфет: кредитов не хватает — " + item.Name + " стоит " + price + " кр, есть " + have
                + ". Архитектор в долг не даёт.",
                item,
                item.PriceCredits,
                takeaway);
        }

        string code = takeaway ? TakeawayCode : HereCode;
        string text = takeaway
            ? "Буфет: " + item.Name + " с собой (в инвентарь). " + item.TakeawayLine
            : "Буфет: " + item.Name + " здесь. " + item.HereLine;
        return new BarOrderOutcome(true, code, text, item, item.PriceCredits, takeaway);
    }
}
