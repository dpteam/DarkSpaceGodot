using System;
using DarkSpace.Core.Systems.Economy;

namespace DarkSpace.Core.ALife;

/// <summary>
/// Сигнал дефицита товара в системе/станции — причина для будущих динамических миссий Phase 2a+.
/// </summary>
/// <remarks>
/// Сигнал не меняет <c>WorldSimulation</c>, снимок симуляции, рынок и golden-регрессию:
/// это производная запись для директора, UI-сводок и будущего композера контрактов.
/// Все поля целочисленные; награда — целые кредиты, срочность/риск/отклонение — permille.
/// </remarks>
/// <param name="SignalId">Детерминированный идентификатор сигнала (стабилен, пока дефицит активен).</param>
/// <param name="System">Система, в которой возник дефицит.</param>
/// <param name="StationIndex">Индекс станции в системе (0).</param>
/// <param name="SystemName">Имя системы для текстов/UI.</param>
/// <param name="CommodityId">Идентификатор товара QQ23 (0..16).</param>
/// <param name="CommodityName">Название товара из каталога.</param>
/// <param name="TargetStock">Целевой запас товара, единицы.</param>
/// <param name="Stock">Текущий запас товара, единицы.</param>
/// <param name="DeviationPermille">Отклонение запаса от цели, permille (положительное — дефицит).</param>
/// <param name="GapUnits">Разрыв Target − Stock, единицы (≥ 0).</param>
/// <param name="RequestedVolumeUnits">Рекомендуемый объём поставки, единицы.</param>
/// <param name="UrgencyPermille">Срочность 0..1000 permille.</param>
/// <param name="RiskPermille">Риск доставки/региона 0..1000 permille.</param>
/// <param name="RewardCredits">Награда за поставку, целые кредиты.</param>
/// <param name="CreatedSecond">Секунда первого обнаружения дефицита.</param>
/// <param name="UpdatedSecond">Секунда последнего обновления сигнала.</param>
/// <param name="ExpiresSecond">Секунда, после которой сигнал устаревает без обновления.</param>
public sealed record DeficitSignal(
    ulong SignalId,
    SystemKey System,
    int StationIndex,
    string SystemName,
    int CommodityId,
    string CommodityName,
    int TargetStock,
    int Stock,
    int DeviationPermille,
    int GapUnits,
    int RequestedVolumeUnits,
    int UrgencyPermille,
    int RiskPermille,
    int RewardCredits,
    long CreatedSecond,
    long UpdatedSecond,
    long ExpiresSecond);

/// <summary>
/// Целочисленные формулы сигнала дефицита: риск, срочность, объём и награда.
/// </summary>
/// <remarks>
/// Формулы зафиксированы и покрыты тестами; изменение требует <c>RulesetVersion++</c>
/// в <see cref="ALifeConfig"/>/<see cref="WorldDirectorConfig"/> и обновления ожиданий тестов.
/// </remarks>
public static class DeficitSignalModel
{
    /// <summary>Максимальная срочность/риск, permille.</summary>
    public const int MaxPermille = 1000;

    /// <summary>Минимальная ненулевая награда за поставку, кредиты.</summary>
    public const int MinRewardCredits = 25;

    /// <summary>Максимальная награда за поставку, кредиты.</summary>
    public const int MaxRewardCredits = 1_000_000;

    /// <summary>Базовый коэффициент награды (1200 = +20 % к стоимости товара).</summary>
    public const int RewardBasePermille = 1200;

    /// <summary>Доля риска, добавляемая к награде (Risk / 2).</summary>
    public const int RewardRiskDivisor = 2;

    /// <summary>Доля риска, добавляемая к срочности (Risk / 5).</summary>
    public const int UrgencyRiskDivisor = 5;

    /// <summary>
    /// Риск региона/доставки: пиратская активность плюс половина нехватки безопасности, кламп 0..1000.
    /// </summary>
    public static int ComputeRiskPermille(int securityPermille, int pirateHeatPermille)
    {
        int security = EconomyModel.Clamp(securityPermille, 0, MaxPermille);
        int pirate = EconomyModel.Clamp(pirateHeatPermille, 0, MaxPermille);
        return EconomyModel.Clamp(pirate + ((MaxPermille - security) / 2), 0, MaxPermille);
    }

    /// <summary>
    /// Срочность: положительное отклонение запаса плюс пятая часть риска, кламп 0..1000 permille.
    /// </summary>
    public static int ComputeUrgencyPermille(int deviationPermille, int riskPermille)
    {
        int deviation = Math.Max(0, deviationPermille);
        int risk = EconomyModel.Clamp(riskPermille, 0, MaxPermille);
        return EconomyModel.Clamp(deviation + (risk / UrgencyRiskDivisor), 0, MaxPermille);
    }

    /// <summary>Рекомендуемый объём поставки: clamp(gap, 1, maxVolume), при gap ≤ 0 — 0.</summary>
    public static int ComputeRequestedVolumeUnits(int gapUnits, int maxVolumeUnits)
    {
        if (gapUnits <= 0 || maxVolumeUnits <= 0)
        {
            return 0;
        }

        return gapUnits > maxVolumeUnits ? maxVolumeUnits : gapUnits;
    }

    /// <summary>
    /// Награда за поставку: <c>round(volume · BasePrice · (1200 + urgency) · (1000 + risk/2) / 1_000_000)</c>,
    /// кламп [25; 1 000 000] для ненулевого объёма.
    /// </summary>
    /// <param name="commodityId">Идентификатор товара QQ23.</param>
    /// <param name="volumeUnits">Объём поставки (≥ 0).</param>
    /// <param name="urgencyPermille">Срочность 0..1000.</param>
    /// <param name="riskPermille">Риск 0..1000.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если товар вне каталога или объём отрицателен.</exception>
    public static int ComputeRewardCredits(int commodityId, int volumeUnits, int urgencyPermille, int riskPermille)
    {
        if (volumeUnits < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(volumeUnits), volumeUnits, "Объём не может быть отрицательным.");
        }

        Commodity commodity = CommodityCatalog.GetById(commodityId);
        if (volumeUnits == 0)
        {
            return 0;
        }

        int urgency = EconomyModel.Clamp(urgencyPermille, 0, MaxPermille);
        int risk = EconomyModel.Clamp(riskPermille, 0, MaxPermille);
        long baseValue = (long)volumeUnits * Math.Max(commodity.BasePrice, 1);
        long withUrgency = EconomyModel.DivRoundAwayFromZero(baseValue * (RewardBasePermille + urgency), 1000);
        long withRisk = EconomyModel.DivRoundAwayFromZero(
            withUrgency * (1000 + (risk / RewardRiskDivisor)),
            1000);
        if (withRisk < MinRewardCredits)
        {
            return MinRewardCredits;
        }

        return withRisk > MaxRewardCredits ? MaxRewardCredits : (int)withRisk;
    }
}
