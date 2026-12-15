using System;
using System.Collections.Generic;
using DarkSpace.Core.Systems.Economy;

namespace DarkSpace.Core.ALife;

/// <summary>
/// Мост-адаптер Phase 2a к существующим классам A-Life Phase 0/1.
/// </summary>
/// <remarks>
/// <para>
/// Все методы моста только читают состояние <see cref="LivingUniverse"/> и <see cref="NewsQueue"/>
/// и возвращают производные копии. Они не вызывают <c>AdvanceTo</c>/<c>WakeSystem</c>/<c>RecordTrade</c>,
/// не меняют цены, запасы, <c>WorldSimulation</c>, снимок симуляции и golden-регрессию.
/// </para>
/// <para>
/// Полная интеграция (единый владелец состояния, рынок, контракты, сеть, сейв) остаётся следующими фазами;
/// этот адаптер позволяет уже сейчас получать сигналы дефицита и ленту новостей из Phase 0 без правок
/// существующих файлов.
/// </para>
/// </remarks>
public static class ALifePhase2Bridge
{
    private const ulong PurposeBridgeSignalId = 310;

    /// <summary>
    /// Формирует сигналы дефицита по снимкам станций <see cref="LivingUniverse"/> (только чтение).
    /// </summary>
    /// <param name="universe">Вселенная Phase 0; при выключенном слое возвращается пустой список.</param>
    /// <param name="config">Конфигурация Phase 2a (пороги/лимиты); по умолчанию <see cref="WorldDirectorConfig.Default"/>.</param>
    /// <param name="maxCount">Максимум сигналов (≤ 0 → пусто).</param>
    /// <returns>Сигналы в детерминированном порядке приоритета (копии, не ссылаются на состояние мира).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="universe"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<DeficitSignal> CollectDeficitSignals(
        LivingUniverse universe,
        WorldDirectorConfig? config = null,
        int maxCount = 32)
    {
        ArgumentNullException.ThrowIfNull(universe);
        if (!universe.Enabled || maxCount <= 0)
        {
            return Array.Empty<DeficitSignal>();
        }

        WorldDirectorConfig effectiveConfig = config ?? WorldDirectorConfig.Default;
        effectiveConfig.Validate();
        long now = universe.Clock.Seconds;
        long epoch = now / Math.Max(1L, effectiveConfig.DirectorStepSeconds);
        var signals = new List<DeficitSignal>();
        IReadOnlyList<SystemKey> keys = universe.GetCellKeys();
        for (int k = 0; k < keys.Count; k++)
        {
            SystemKey key = keys[k];
            StationSnapshot? snapshot = universe.GetStationSnapshot(key);
            if (snapshot == null)
            {
                continue;
            }

            int risk = DeficitSignalModel.ComputeRiskPermille(snapshot.SecurityPermille, snapshot.PirateHeatPermille);
            int commodityCount = CommodityCatalog.Count;
            for (int id = 0; id < commodityCount; id++)
            {
                int target = snapshot.TargetStock[id];
                int stock = snapshot.Stock[id];
                int gap = Math.Max(0, target - stock);
                int deviation = EconomyModel.ComputeDeviation(target, stock);
                if (gap < effectiveConfig.SignalMinGapUnits || deviation < effectiveConfig.SignalMinDeviationPermille)
                {
                    continue;
                }

                int urgency = DeficitSignalModel.ComputeUrgencyPermille(deviation, risk);
                int volume = DeficitSignalModel.ComputeRequestedVolumeUnits(gap, effectiveConfig.SignalMaxVolumeUnits);
                int reward = DeficitSignalModel.ComputeRewardCredits(id, volume, urgency, risk);
                ulong signalId = ALifeSeeds.For(
                    universe.RootSeed,
                    ALifeDomain.Missions,
                    key.Pack(),
                    epoch,
                    PurposeBridgeSignalId,
                    id);
                long expires = now > long.MaxValue - effectiveConfig.SignalMaxAgeSeconds
                    ? long.MaxValue
                    : now + effectiveConfig.SignalMaxAgeSeconds;
                signals.Add(new DeficitSignal(
                    signalId,
                    key,
                    snapshot.StationIndex,
                    snapshot.SystemName,
                    id,
                    CommodityCatalog.GetById(id).Name,
                    target,
                    stock,
                    deviation,
                    gap,
                    volume,
                    urgency,
                    risk,
                    reward,
                    now,
                    now,
                    expires));
            }
        }

        signals.Sort(static (left, right) =>
        {
            int urgency = right.UrgencyPermille.CompareTo(left.UrgencyPermille);
            if (urgency != 0)
            {
                return urgency;
            }

            int reward = right.RewardCredits.CompareTo(left.RewardCredits);
            if (reward != 0)
            {
                return reward;
            }

            int system = left.System.Pack().CompareTo(right.System.Pack());
            return system != 0 ? system : left.CommodityId.CompareTo(right.CommodityId);
        });
        if (signals.Count > maxCount)
        {
            signals.RemoveRange(maxCount, signals.Count - maxCount);
        }

        return signals;
    }

    /// <summary>
    /// Преобразует доставленные новости станции из <see cref="NewsQueue"/> в записи Phase 0
    /// <see cref="WorldNewsItem"/> (копия ленты, без изменения очереди).
    /// </summary>
    /// <param name="queue">Очередь новостей с задержкой.</param>
    /// <param name="station">Станция-получатель.</param>
    /// <param name="maxCount">Максимум записей.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="queue"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<WorldNewsItem> ToWorldNewsFeed(
        NewsQueue queue,
        StationKey station,
        int maxCount = 32)
    {
        ArgumentNullException.ThrowIfNull(queue);
        IReadOnlyList<DelayedNewsItem> items = queue.GetDeliveredForStation(station, maxCount);
        if (items.Count == 0)
        {
            return Array.Empty<WorldNewsItem>();
        }

        var result = new WorldNewsItem[items.Count];
        for (int i = 0; i < items.Count; i++)
        {
            result[i] = items[i].ToWorldNewsItem();
        }

        return result;
    }
}
