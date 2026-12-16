using System;
using DarkSpace.Core.Shipyard;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.ShipMarket;

/// <summary>
/// Чистые формулы цен верфи: стоимость предложения, зачёт за продажу, цена сборки и ремонта.
/// </summary>
/// <remarks>
/// Все функции детерминированы: зависят только от ТТХ сборки, состояния, редкости и сида
/// предложения. Округление — до 10 кредитов (вверх от середины), чтобы витрина не показывала
/// копейки; ремонт округляется вверх до кредита, как в <see cref="ShipDerivedStats"/>.
/// </remarks>
public static class ShipMarketPricing
{
    /// <summary>Минимальная доля цены при полностью убитом корпусе.</summary>
    public const double MinConditionFactor = 0.55;

    /// <summary>Доля цены покупки, которую верфь возвращает при продаже корабля.</summary>
    public const double SaleFraction = 0.55;

    /// <summary>Нижняя граница рыночного разброса цены станции.</summary>
    public const double MinMarketFactor = 0.94;

    /// <summary>Верхняя граница рыночного разброса цены станции.</summary>
    public const double MaxMarketFactor = 1.10;

    /// <summary>Шаг округления цен витрины, кредиты.</summary>
    public const double PriceStep = 10.0;

    /// <summary>Множитель цены по состоянию корпуса: 0.55 (хлам) … 1.0 (с иглы).</summary>
    /// <param name="conditionPercent">Прочность корпуса 0..100.</param>
    public static double ConditionFactor(double conditionPercent)
    {
        double condition = double.IsFinite(conditionPercent) ? Math.Clamp(conditionPercent, 0.0, 100.0) : 0.0;
        return MinConditionFactor + ((1.0 - MinConditionFactor) * condition / 100.0);
    }

    /// <summary>Множитель цены по редкости предложения.</summary>
    /// <param name="rarity">Редкость предложения.</param>
    public static double RarityFactor(ShipOfferRarity rarity) => rarity switch
    {
        ShipOfferRarity.Uncommon => 1.06,
        ShipOfferRarity.Rare => 1.15,
        ShipOfferRarity.Exotic => 1.30,
        _ => 1.0,
    };

    /// <summary>
    /// Рыночный разброс цен станции для позиции витрины: 0.94 … 1.10, детерминирован от сида.
    /// </summary>
    /// <param name="key">Ключ витрины.</param>
    /// <param name="offerIndex">Индекс предложения.</param>
    public static double MarketFactor(ShipMarketKey key, int offerIndex)
    {
        ulong hash = SeedHelper.Combine(
            key.OfferSeed(offerIndex),
            SeedHelper.FromString("ship-market-price"));
        int bucket = (int)(hash % 17UL);
        return MinMarketFactor + (bucket * 0.01);
    }

    /// <summary>
    /// Цена предложения: стоимость модулей × состояние × редкость × рынок станции, округлённая до 10 кредитов.
    /// </summary>
    /// <param name="stats">ТТХ сборки предложения.</param>
    /// <param name="conditionPercent">Прочность корпуса 0..100.</param>
    /// <param name="rarity">Редкость предложения.</param>
    /// <param name="marketFactor">Рыночный множитель станции (обычно из <see cref="MarketFactor"/>).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="stats"/> равен <see langword="null"/>.</exception>
    public static double ComputeOfferPrice(
        ShipDerivedStats stats,
        double conditionPercent,
        ShipOfferRarity rarity,
        double marketFactor)
    {
        ArgumentNullException.ThrowIfNull(stats);
        double market = double.IsFinite(marketFactor)
            ? Math.Clamp(marketFactor, MinMarketFactor, MaxMarketFactor)
            : 1.0;
        double raw = stats.TotalCost * ConditionFactor(conditionPercent) * RarityFactor(rarity) * market;
        return RoundCredits(raw);
    }

    /// <summary>Цена корабля, собранного игроком в редакторе: стоимость модулей по каталогу.</summary>
    /// <param name="stats">ТТХ сборки.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="stats"/> равен <see langword="null"/>.</exception>
    public static double ComputeCommissionPrice(ShipDerivedStats stats)
    {
        ArgumentNullException.ThrowIfNull(stats);
        return RoundCredits(stats.TotalCost);
    }

    /// <summary>Сумма, которую верфь вернёт при продаже корабля за указанную цену покупки.</summary>
    /// <param name="purchasePriceCredits">Цена, за которую корабль был получен (покупка или сборка).</param>
    public static double ComputeSaleValue(double purchasePriceCredits)
    {
        double price = double.IsFinite(purchasePriceCredits) ? Math.Max(0.0, purchasePriceCredits) : 0.0;
        double raw = price * SaleFraction;
        double roundedDown = Math.Floor((raw / PriceStep) + 1e-9) * PriceStep;
        return Math.Clamp(roundedDown, 0.0, price);
    }

    /// <summary>
    /// Цена ремонта корпуса до 100 % по текущему состоянию (та же формула, что у редактора кораблей).
    /// </summary>
    /// <param name="stats">ТТХ сборки.</param>
    /// <param name="conditionPercent">Текущая прочность корпуса 0..100.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="stats"/> равен <see langword="null"/>.</exception>
    public static double ComputeRepairPrice(ShipDerivedStats stats, double conditionPercent)
    {
        ArgumentNullException.ThrowIfNull(stats);
        return stats.RepairCostForCondition(conditionPercent);
    }

    /// <summary>Округляет цену до шага витрины (10 кредитов) вверх от середины.</summary>
    /// <param name="value">Сырая цена, кредиты.</param>
    public static double RoundCredits(double value)
    {
        if (!double.IsFinite(value) || value <= 0.0)
        {
            return 0.0;
        }

        return Math.Round(value / PriceStep, MidpointRounding.AwayFromZero) * PriceStep;
    }
}
