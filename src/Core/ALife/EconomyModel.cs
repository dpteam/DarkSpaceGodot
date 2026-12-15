using System;
using DarkSpace.Core.Systems.Economy;

namespace DarkSpace.Core.ALife;

/// <summary>
/// Целочисленные формулы экономики A-Life Phase 0 (без double, без культуры, без NaN).
/// </summary>
/// <remarks>
/// Базовая цена и базовый запас совпадают с формулой QQ23 (<see cref="StationMarket"/>):
/// <c>BasePriceNow = max(1, BasePrice + EconomicFactor·EconomyLevel + Fluctuation)</c>,
/// <c>BaseTarget = max(0, BaseQuantity + Jitter − EconomicFactor·EconomyLevel/4)</c>.
/// Поверх них A-Life добавляет спрос (permille), запас-к-цели и множитель цены
/// <c>PriceModifier</c>, ограниченный ±20 % (<see cref="ALifeConfig.MinPriceModifierPermille"/>…
/// <see cref="ALifeConfig.MaxPriceModifierPermille"/>).
/// </remarks>
public static class EconomyModel
{
    /// <summary>База permille (1000 = 100 %).</summary>
    public const int PermilleBase = 1000;

    /// <summary>Доля цены, которую станция платит игроку при продаже (0.82, как в QQ23).</summary>
    public const int SellMarginPermille = 820;

    /// <summary>Предел отклонения запаса от цели, permille.</summary>
    public const int MaxDeviationPermille = 1000;

    /// <summary>Минимальное время пополнения запаса, игровые секунды.</summary>
    public const int RestockBaseSeconds = 300;

    /// <summary>Шаг вариации времени пополнения по id товара, игровые секунды.</summary>
    public const int RestockStepSeconds = 60;

    /// <summary>Модуль вариации времени пополнения (300 + 60·(id % 7) = 300..660 с).</summary>
    public const int RestockModulus = 7;

    /// <summary>Доля отклонения, переносимая в множитель цены (Deviation / 4 = ±250 permille).</summary>
    public const int DeviationPriceDivisor = 4;

    /// <summary>Минимальная цена/запас — не меньше 1 кредита/единицы.</summary>
    private const int MinimumPrice = 1;

    /// <summary>Целочисленное деление с округлением от нуля (симметрично для положительных и отрицательных).</summary>
    /// <exception cref="DivideByZeroException">Если знаменатель равен нулю.</exception>
    public static long DivRoundAwayFromZero(long numerator, long denominator)
    {
        if (denominator == 0)
        {
            throw new DivideByZeroException("Деление на ноль в целочисленной формуле A-Life.");
        }

        if (denominator < 0)
        {
            numerator = -numerator;
            denominator = -denominator;
        }

        if (numerator >= 0)
        {
            return (numerator + (denominator / 2)) / denominator;
        }

        return -((-numerator + (denominator / 2)) / denominator);
    }

    /// <summary>Кламп целого значения в [<paramref name="min"/>; <paramref name="max"/>].</summary>
    public static int Clamp(int value, int min, int max)
        => value < min ? min : (value > max ? max : value);

    /// <summary>Время пополнения запаса товара: 300 + 60·(id % 7) секунд (300..660).</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если товар вне каталога.</exception>
    public static int RestockSeconds(int commodityId)
    {
        if (commodityId < 0 || commodityId >= CommodityCatalog.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(commodityId), commodityId, "Нет товара с таким id.");
        }

        return RestockBaseSeconds + (RestockStepSeconds * (commodityId % RestockModulus));
    }

    /// <summary>Базовый запас QQ23: <c>max(0, BaseQuantity + jitter − EconomicFactor·EconomyLevel/4)</c>.</summary>
    public static int ComputeBaseStock(Commodity commodity, int economyLevel, int stockJitter)
    {
        ArgumentNullException.ThrowIfNull(commodity);
        return Math.Max(0, commodity.BaseQuantity + stockJitter - (commodity.EconomicFactor * economyLevel / 4));
    }

    /// <summary>Базовая цена QQ23 без модификатора: <c>max(1, BasePrice + EconomicFactor·EconomyLevel + Fluctuation)</c>.</summary>
    public static int ComputeBasePriceNow(Commodity commodity, int economyLevel, int fluctuation)
    {
        ArgumentNullException.ThrowIfNull(commodity);
        return Math.Max(MinimumPrice, commodity.BasePrice + (commodity.EconomicFactor * economyLevel) + fluctuation);
    }

    /// <summary>
    /// Шаг целого значения к цели за <paramref name="stepSeconds"/> из горизонта <paramref name="durationSeconds"/>.
    /// Если округление даёт 0 при ненулевой разнице, шаг равен ±1 (гарантия сходимости без «залипания»).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Если длительность не положительна или шаг отрицателен.</exception>
    public static int StepToward(int current, int target, int stepSeconds, int durationSeconds)
    {
        if (durationSeconds <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(durationSeconds), durationSeconds, "Длительность должна быть положительной.");
        }

        if (stepSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(stepSeconds), stepSeconds, "Шаг не может быть отрицательным.");
        }

        long diff = (long)target - current;
        if (diff == 0 || stepSeconds == 0)
        {
            return current;
        }

        long magnitude = Math.Abs(DivRoundAwayFromZero(diff * stepSeconds, durationSeconds));
        if (magnitude == 0)
        {
            magnitude = 1;
        }

        long maxMagnitude = Math.Abs(diff);
        if (magnitude > maxMagnitude)
        {
            magnitude = maxMagnitude;
        }

        long next = current + (diff > 0 ? magnitude : -magnitude);
        return (int)next;
    }

    /// <summary>Целевой запас: <c>round(BaseTarget · Demand / 1000)</c>, не меньше нуля.</summary>
    public static int ComputeTarget(int baseTarget, int demandPermille)
    {
        long target = DivRoundAwayFromZero((long)baseTarget * demandPermille, PermilleBase);
        return Math.Max(0, (int)target);
    }

    /// <summary>
    /// Отклонение запаса от цели в permille: положительное — дефицит (Stock &lt; Target),
    /// отрицательное — избыток; клампится в [−1000; +1000].
    /// </summary>
    public static int ComputeDeviation(int target, int stock)
    {
        long denominator = Math.Max(target, 1);
        long deviation = DivRoundAwayFromZero(((long)target - stock) * PermilleBase, denominator);
        return Clamp((int)deviation, -MaxDeviationPermille, MaxDeviationPermille);
    }

    /// <summary>
    /// Множитель цены: <c>1000 + Deviation/4 + EventBias + TradeBias</c>, кламп в заданных границах.
    /// </summary>
    public static int ComputePriceModifier(
        int deviationPermille,
        int eventBiasPermille,
        int tradeBiasPermille,
        int minPermille,
        int maxPermille)
    {
        long value = PermilleBase
            + DivRoundAwayFromZero(deviationPermille, DeviationPriceDivisor)
            + eventBiasPermille
            + tradeBiasPermille;
        if (value < minPermille)
        {
            return minPermille;
        }

        return value > maxPermille ? maxPermille : (int)value;
    }

    /// <summary>Цена покупки игроком: <c>max(1, round(BasePriceNow · PriceModifier / 1000))</c>.</summary>
    public static int ComputeBuyPrice(int basePriceNow, int priceModifierPermille)
    {
        long price = DivRoundAwayFromZero((long)basePriceNow * priceModifierPermille, PermilleBase);
        return Math.Max(MinimumPrice, (int)price);
    }

    /// <summary>Цена продажи игроком: <c>max(1, BuyPrice · 820 / 1000)</c>; всегда ≤ BuyPrice.</summary>
    public static int ComputeSellPrice(int buyPrice)
    {
        long sell = ((long)buyPrice * SellMarginPermille) / PermilleBase;
        return Math.Max(MinimumPrice, (int)sell);
    }

    /// <summary>
    /// Шаг mean-reverting спроса: движение к равновесию + детерминированный шум, кламп в границы.
    /// </summary>
    public static int StepDemand(
        int current,
        int equilibrium,
        int stepSeconds,
        int reversionSeconds,
        int noisePermille,
        int minPermille,
        int maxPermille)
    {
        int reverted = StepToward(current, equilibrium, stepSeconds, reversionSeconds);
        long next = (long)reverted + noisePermille;
        return Clamp((int)next, minPermille, maxPermille);
    }

    /// <summary>
    /// Шаг запаса к цели. При <paramref name="restockFrozen"/> (stub забастовки) запас не пополняется.
    /// </summary>
    public static int StepStock(
        int current,
        int target,
        int stepSeconds,
        int restockSeconds,
        bool restockFrozen,
        int stockCap)
    {
        if (restockFrozen)
        {
            return Clamp(current, 0, stockCap);
        }

        int next = StepToward(current, target, stepSeconds, restockSeconds);
        return Clamp(next, 0, stockCap);
    }

    /// <summary>Затухание давления сделки: <c>round(current / decayDivisor)</c> к нулю.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Если делитель не положителен.</exception>
    public static int DecayTradeBias(int current, int decayDivisor)
    {
        if (decayDivisor <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(decayDivisor), decayDivisor, "Делитель должен быть положительным.");
        }

        return current == 0 ? 0 : (int)DivRoundAwayFromZero(current, decayDivisor);
    }

    /// <summary>Импульс давления сделки в permille: <c>round(quantity · 1000 / max(baseTarget, 1))</c>.</summary>
    public static int ComputeTradeBiasDelta(int quantity, int baseTarget)
    {
        if (quantity <= 0)
        {
            return 0;
        }

        long delta = DivRoundAwayFromZero((long)quantity * PermilleBase, Math.Max(baseTarget, 1));
        return (int)Math.Min(delta, int.MaxValue);
    }
}
