using System;
using System.Globalization;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Simulation.Missions;

/// <summary>
/// Детерминированные редкие контракты-обёртки: выбор, тексты, таймер и модификаторы выплаты.
/// </summary>
/// <remarks>
/// <para>
/// Выбор использует отдельный производный сид <c>"rare-contracts"</c> и не сдвигает поток
/// случайных чисел базового <see cref="MissionGenerator"/>: обычные предложения остаются
/// байт-в-байт прежними. Кандидат на обёртку — только абсолютный индекс предложения,
/// кратный <see cref="RareSlotPeriod"/> (0, 3, 6, …): в любом окне из трёх подряд идущих
/// индексов такой индекс ровно один, поэтому на доске появляется не более одной обёртки,
/// а перекрывающиеся доски переиспользуют одну и ту же запись по <c>OfferIndex</c>.
/// </para>
/// <para>
/// Обёртка — вариант существующего типа: «Доставка»/«Снабжение» сохраняют тип, цель, товар,
/// количество, награду и репутацию в документированных диапазонах. «Торт особой важности»
/// дополнительно сокращает дедлайн до <see cref="CakeDeadlineFactor"/> от базового (с зажимом
/// в границы доставки, поэтому даже срочный заказ не становится невыполнимым). Особые последствия
/// (бонус/штраф кредитов, уведомления) применяются детерминированно в <c>WorldSimulation</c>
/// при принятии, полёте, посадке и сдаче.
/// </para>
/// <para>
/// Никаких <see cref="System.Random"/>, <see cref="DateTime"/> или текущей культуры:
/// все строки собираются инвариантно, числа форматируются через <see cref="CultureInfo.InvariantCulture"/>.
/// </para>
/// </remarks>
public static class RareContractWrappers
{
    /// <summary>Шаг абсолютных индексов-кандидатов на редкую обёртку (не более одной на доску из 3).</summary>
    public const int RareSlotPeriod = 3;

    /// <summary>Знаменатель вероятности обёртки на слоте-кандидате (1 из 6).</summary>
    public const int RareRollDenominator = 6;

    /// <summary>Метка редкого предложения для UI («РЕДКОЕ ПРЕДЛОЖЕНИЕ»).</summary>
    public const string Badge = "РЕДКОЕ ПРЕДЛОЖЕНИЕ";

    /// <summary>Короткая метка редкого предложения для карточек («РЕДКОЕ»).</summary>
    public const string ShortBadge = "РЕДКОЕ";

    /// <summary>Доля базового дедлайна доставки для срочного торта (0.85).</summary>
    public const double CakeDeadlineFactor = 0.85;

    /// <summary>Порог доли срока для полного бонуса торта за скорость (0.50).</summary>
    public const double CakeFastThreshold = 0.50;

    /// <summary>Порог доли срока для частичного бонуса торта за скорость (0.75).</summary>
    public const double CakeSteadyThreshold = 0.75;

    /// <summary>Порог доли срока, после которого торт считается подтаявшим (0.90).</summary>
    public const double CakeMeltedThreshold = 0.90;

    /// <summary>Доля оставшегося срока, при которой торт выдаёт предупреждение о спешке (0.25).</summary>
    public const double CakeHurryThreshold = 0.25;

    /// <summary>Перегрузка в единицах g, при которой торт «съезжает» и выдаёт шутку.</summary>
    public const double CakeShakeGForce = 1.5;

    /// <summary>Полный бонус «Проклятого тостера» к выплате, кр.</summary>
    public const int ToasterBonusCredits = 60;

    /// <summary>Малый бонус «Проклятого тостера» к выплате, кр.</summary>
    public const int ToasterSmallBonusCredits = 30;

    /// <summary>Штраф «Проклятого тостера» из выплаты, кр. (положительное число).</summary>
    public const int ToasterPenaltyCredits = 30;

    /// <summary>Бонус торта за быструю доставку (≤ 50 % срока), кр.</summary>
    public const int CakeFastBonusCredits = 100;

    /// <summary>Бонус торта за спокойную доставку (≤ 75 % срока), кр.</summary>
    public const int CakeSteadyBonusCredits = 50;

    /// <summary>Штраф торта за подтаявший груз (≥ 90 % срока), кр. (положительное число).</summary>
    public const int CakeMeltedPenaltyCredits = 40;

    /// <summary>Чаевые «Товарища по грузу» к выплате, кр.</summary>
    public const int CompanionTipCredits = 80;

    /// <summary>Вычет «Товарища по грузу» из выплаты, кр. (положительное число).</summary>
    public const int CompanionDeductionCredits = 20;

    private const string ToasterTitlePrefix = "Доставка: «Проклятый тостер» → ";
    private const string CakeTitlePrefix = "Доставка: «Торт особой важности» → ";
    private const string CompanionDeliveryTitlePrefix = "Доставка: «Товарищ по грузу» → ";
    private const string CompanionSupplyTitlePrefix = "Снабжение: «Товарищ по грузу» → ";

    /// <summary>
    /// Детерминированно выбирает вид редкой обёртки для предложения.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <param name="runIndex">Номер смены.</param>
    /// <param name="offerIndex">Абсолютный индекс предложения.</param>
    /// <param name="baseType">Базовый тип предложения (обёртка сохраняет тип).</param>
    /// <returns>Вид обёртки или <see cref="RareContractKind.None"/>.</returns>
    /// <remarks>
    /// Зависит только от переданных аргументов и тега <c>"rare-contracts"</c>.
    /// Кандидаты — индексы, кратные <see cref="RareSlotPeriod"/>; на таком слоте шанс
    /// <c>1 / RareRollDenominator</c> (1 из 6), причём «Разведка» обёртками не заменяется.
    /// «Доставка» получает один из трёх видов равновероятно, «Снабжение» — только
    /// «Товарища по грузу». Итоговая вероятность редкой доски ≈ 1/9 (1/6 × 2/3).
    /// </remarks>
    public static RareContractKind ChooseKind(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        int runIndex,
        int offerIndex,
        MissionType baseType)
    {
        if (offerIndex % RareSlotPeriod != 0)
        {
            return RareContractKind.None;
        }

        if (baseType == MissionType.Survey)
        {
            return RareContractKind.None;
        }

        ulong seed = SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("rare-contracts"),
            (ulong)(uint)galaxyIndex,
            (ulong)(uint)systemIndex,
            (ulong)(uint)runIndex,
            (ulong)(uint)offerIndex);
        var random = new DeterministicRandom(seed);
        if (random.NextInt(RareRollDenominator) != 0)
        {
            return RareContractKind.None;
        }

        if (baseType == MissionType.Supply)
        {
            return RareContractKind.CargoCompanion;
        }

        return random.NextInt(3) switch
        {
            0 => RareContractKind.CursedToaster,
            1 => RareContractKind.SpecialCake,
            _ => RareContractKind.CargoCompanion,
        };
    }

    /// <summary>
    /// Определяет вид редкой обёртки по заголовку предложения (без изменения схемы снимка).
    /// </summary>
    /// <param name="offer">Предложение контракта.</param>
    /// <returns>Вид обёртки или <see cref="RareContractKind.None"/> для обычного контракта.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="offer"/> равен <see langword="null"/>.</exception>
    public static RareContractKind Classify(MissionOffer offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        string title = offer.Title ?? string.Empty;
        if (title.StartsWith(ToasterTitlePrefix, StringComparison.Ordinal))
        {
            return RareContractKind.CursedToaster;
        }

        if (title.StartsWith(CakeTitlePrefix, StringComparison.Ordinal))
        {
            return RareContractKind.SpecialCake;
        }

        if (title.StartsWith(CompanionDeliveryTitlePrefix, StringComparison.Ordinal)
            || title.StartsWith(CompanionSupplyTitlePrefix, StringComparison.Ordinal))
        {
            return RareContractKind.CargoCompanion;
        }

        return RareContractKind.None;
    }

    /// <summary>Возвращает <see langword="true"/>, если предложение является редкой обёрткой.</summary>
    /// <param name="offer">Предложение контракта.</param>
    /// <returns>Признак редкой обёртки.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="offer"/> равен <see langword="null"/>.</exception>
    public static bool IsRare(MissionOffer offer) => Classify(offer) != RareContractKind.None;

    /// <summary>Человекочитаемое название обёртки в кавычках-ёлочках (для UI/уведомлений).</summary>
    /// <param name="kind">Вид обёртки.</param>
    /// <returns>Название или пустая строка для <see cref="RareContractKind.None"/>.</returns>
    public static string DisplayName(RareContractKind kind) => kind switch
    {
        RareContractKind.CursedToaster => "«Проклятый тостер»",
        RareContractKind.SpecialCake => "«Торт особой важности»",
        RareContractKind.CargoCompanion => "«Товарищ по грузу»",
        _ => string.Empty,
    };

    /// <summary>
    /// Собирает особый заголовок предложения с сохранением префикса типа.
    /// </summary>
    /// <param name="kind">Вид обёртки.</param>
    /// <param name="type">Базовый тип контракта.</param>
    /// <param name="planetName">Имя планеты-цели.</param>
    /// <returns>Заголовок предложения.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="kind"/> неизвестен.</exception>
    public static string ComposeTitle(RareContractKind kind, MissionType type, string planetName)
    {
        return kind switch
        {
            RareContractKind.CursedToaster => ToasterTitlePrefix + planetName,
            RareContractKind.SpecialCake => CakeTitlePrefix + planetName,
            RareContractKind.CargoCompanion => type == MissionType.Supply
                ? CompanionSupplyTitlePrefix + planetName
                : CompanionDeliveryTitlePrefix + planetName,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Обычный контракт не имеет заголовка-обёртки."),
        };
    }

    /// <summary>
    /// Собирает особое описание (брифинг) редкой обёртки с лором и чёрным юмором.
    /// </summary>
    /// <param name="kind">Вид обёртки.</param>
    /// <param name="planetName">Имя планеты-цели (обязательно упоминается в тексте).</param>
    /// <param name="planetType">Русское название типа планеты.</param>
    /// <param name="gravity">Гравитация планеты, текстовый формат с точкой.</param>
    /// <param name="commodityName">Название товара контракта.</param>
    /// <param name="quantity">Количество товара.</param>
    /// <param name="planetDescription">Необязательное описание планеты из модели.</param>
    /// <returns>Текст брифинга.</returns>
    public static string ComposeSummary(
        RareContractKind kind,
        string planetName,
        string planetType,
        string gravity,
        string commodityName,
        int quantity,
        string? planetDescription)
    {
        string qty = quantity.ToString(CultureInfo.InvariantCulture);
        string place = planetName + " (" + planetType + ", " + gravity + " g)";
        string body = kind switch
        {
            RareContractKind.CursedToaster =>
                Badge + ". «Проклятый тостер»: доставьте " + qty + " ед. «" + commodityName
                + "» на планету " + place + " вместе с проклятым прибором. Тостер всю дорогу не одобряет ваш курс, "
                + "но управление не трогает: он же тостер, а не Архитектор.",
            RareContractKind.SpecialCake =>
                Badge + ". «Торт особой важности»: срочно доставьте " + qty + " ед. «" + commodityName
                + "» на планету " + place + ". Груз хрупкий: НЕ КАНТОВАТЬ, ЭТО ЮБИЛЕЙ. Срок сокращён, "
                + "за скорость доплата, за подтаявший крем — вычет.",
            RareContractKind.CargoCompanion =>
                Badge + ". «Товарищ по грузу»: доставьте " + qty + " ед. «" + commodityName
                + "» на планету " + place + ". В контейнере — говорящий ящик с иконами: он прокомментирует "
                + "пилотаж и напишет отзыв о пилоте. Управление не блокирует, терпение проверяет.",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Обычный контракт не имеет описания-обёртки."),
        };

        return string.IsNullOrWhiteSpace(planetDescription) ? body : body + " " + planetDescription;
    }

    /// <summary>
    /// Сокращает дедлайн «Торта особой важности» на <see cref="CakeDeadlineFactor"/> с зажимом в границы доставки.
    /// </summary>
    /// <remarks>
    /// Сокращение считается от уже рассчитанного срока доставки (он учитывает дистанцию), поэтому
    /// «торт» на дальнюю планету остаётся сложным, но выполнимым; нижняя граница доставки не даёт
    /// срочному заказу превратиться в гарантированный провал.
    /// </remarks>
    /// <param name="baseDeadlineSeconds">Базовый дедлайн доставки, с.</param>
    /// <param name="minDeadlineSeconds">Минимальный дедлайн доставки, с.</param>
    /// <param name="maxDeadlineSeconds">Максимальный дедлайн доставки, с.</param>
    /// <returns>Сокращённый дедлайн в тех же границах.</returns>
    public static double ApplyCakeDeadline(double baseDeadlineSeconds, double minDeadlineSeconds, double maxDeadlineSeconds)
    {
        double shortened = Math.Round(baseDeadlineSeconds * CakeDeadlineFactor, MidpointRounding.AwayFromZero);
        return Math.Clamp(shortened, minDeadlineSeconds, maxDeadlineSeconds);
    }

    /// <summary>
    /// Детерминированный модификатор выплаты «Проклятого тостера»: бонус или мелкий штраф.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="offerIndex">Абсолютный индекс предложения.</param>
    /// <returns>+60, +30 или −30 кр. (положительное — бонус, отрицательное — штраф).</returns>
    public static int ToasterAdjustment(ulong worldSeed, int offerIndex)
    {
        int roll = new DeterministicRandom(ModifierSeed(worldSeed, "toaster", offerIndex)).NextInt(3);
        return roll switch
        {
            0 => ToasterBonusCredits,
            1 => ToasterSmallBonusCredits,
            _ => -ToasterPenaltyCredits,
        };
    }

    /// <summary>Детерминированный модификатор выплаты «Товарища по грузу»: чаевые или вычет.</summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="offerIndex">Абсолютный индекс предложения.</param>
    /// <returns>+80 или −20 кр.</returns>
    public static int CompanionAdjustment(ulong worldSeed, int offerIndex)
    {
        int roll = new DeterministicRandom(ModifierSeed(worldSeed, "companion", offerIndex)).NextInt(3);
        return roll == 0 ? CompanionTipCredits : -CompanionDeductionCredits;
    }

    /// <summary>
    /// Модификатор выплаты «Торта особой важности» по времени выполнения контракта.
    /// </summary>
    /// <param name="elapsedSeconds">Прошедшее время с принятия до сдачи, с.</param>
    /// <param name="deadlineSeconds">Дедлайн контракта, с.</param>
    /// <returns>Бонус за скорость, ноль или штраф за подтаявший торт.</returns>
    public static int CakeAdjustment(double elapsedSeconds, double deadlineSeconds)
    {
        if (!(deadlineSeconds > 0.0) || double.IsNaN(elapsedSeconds) || double.IsInfinity(elapsedSeconds))
        {
            return 0;
        }

        double ratio = Math.Max(0.0, elapsedSeconds) / deadlineSeconds;
        if (ratio <= CakeFastThreshold)
        {
            return CakeFastBonusCredits;
        }

        if (ratio <= CakeSteadyThreshold)
        {
            return CakeSteadyBonusCredits;
        }

        if (ratio >= CakeMeltedThreshold)
        {
            return -CakeMeltedPenaltyCredits;
        }

        return 0;
    }

    /// <summary>
    /// Итоговый модификатор выплаты для редкой обёртки (0 для обычного контракта).
    /// </summary>
    /// <param name="kind">Вид обёртки.</param>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="offerIndex">Абсолютный индекс предложения.</param>
    /// <param name="elapsedSeconds">Прошедшее время с принятия до сдачи, с (для торта).</param>
    /// <param name="deadlineSeconds">Дедлайн контракта, с (для торта).</param>
    /// <returns>Модификатор выплаты в кредитах.</returns>
    public static int CompletionAdjustment(
        RareContractKind kind,
        ulong worldSeed,
        int offerIndex,
        double elapsedSeconds,
        double deadlineSeconds)
    {
        return kind switch
        {
            RareContractKind.CursedToaster => ToasterAdjustment(worldSeed, offerIndex),
            RareContractKind.SpecialCake => CakeAdjustment(elapsedSeconds, deadlineSeconds),
            RareContractKind.CargoCompanion => CompanionAdjustment(worldSeed, offerIndex),
            _ => 0,
        };
    }

    private static ulong ModifierSeed(ulong worldSeed, string kindTag, int offerIndex)
    {
        return SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString("rare-contract-modifier"),
            SeedHelper.FromString(kindTag),
            (ulong)(uint)offerIndex);
    }
}
