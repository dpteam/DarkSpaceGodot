using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Station.Mega;

/// <summary>
/// Небольшой потокобезопасный FIFO-кэш мега-планов по сиду, настройкам и переопределениям запроса
/// (для UI-карты и повторных запросов в рамках сессии). Генерация детерминирована, поэтому кэш —
/// только оптимизация.
/// </summary>
public static class MegaStationPlanCache
{
    /// <summary>Ёмкость кэша по умолчанию.</summary>
    public const int DefaultCapacity = 8;

    private readonly record struct CacheKey(
        ulong WorldSeed,
        int GalaxyIndex,
        int SystemIndex,
        int StationIndex,
        string StationId,
        string StationTypeId,
        int Tier,
        int Faction,
        int Culture,
        int TechLevel,
        int Wealth,
        int MinRooms,
        int MaxRooms,
        int MinDecks,
        int MaxDecks,
        int MaxSecrets,
        StationQualityProfile Quality);

    private static readonly object Sync = new();
    private static readonly Dictionary<CacheKey, MegaStationPlan> Plans = new();
    private static readonly Queue<CacheKey> Order = new();

    /// <summary>Текущее число закэшированных планов.</summary>
    public static int Count
    {
        get
        {
            lock (Sync)
            {
                return Plans.Count;
            }
        }
    }

    /// <summary>
    /// Возвращает план из кэша или генерирует его и кладёт в кэш (с вытеснением самых старых записей).
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="galaxyIndex">Индекс галактики (0..255).</param>
    /// <param name="systemIndex">Индекс системы (0..4095).</param>
    /// <param name="stationIndex">Индекс станции (0..1023).</param>
    /// <param name="config">Настройки; <see langword="null"/> — <see cref="MegaStationConfig.Default"/>.</param>
    /// <exception cref="System.ArgumentOutOfRangeException">Некорректные индексы или настройки.</exception>
    public static MegaStationPlan GetOrGenerate(
        ulong worldSeed,
        int galaxyIndex,
        int systemIndex,
        int stationIndex = 0,
        MegaStationConfig? config = null)
        => GetOrGenerate(new MegaStationRequest
        {
            WorldSeed = worldSeed,
            GalaxyIndex = galaxyIndex,
            SystemIndex = systemIndex,
            StationIndex = stationIndex,
            Config = config,
        });

    /// <summary>
    /// Возвращает план из кэша или генерирует его по полному запросу (с учётом переопределений типа,
    /// тира, фракции, культуры, теха, богатства и строкового id станции) и кладёт в кэш.
    /// </summary>
    /// <param name="request">Параметры генерации; <see langword="null"/> запрещён.</param>
    /// <returns>Тот же экземпляр плана для эквивалентного запроса или новый детерминированный план.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="request"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Некорректные индексы, переопределения или настройки.</exception>
    /// <exception cref="ArgumentException">Неизвестный идентификатор типа станции.</exception>
    public static MegaStationPlan GetOrGenerate(MegaStationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        MegaStationConfig cfg = request.Config ?? MegaStationConfig.Default;
        cfg.Validate();
        var key = new CacheKey(
            request.WorldSeed,
            request.GalaxyIndex,
            request.SystemIndex,
            request.StationIndex,
            request.StationId ?? string.Empty,
            request.StationTypeId ?? string.Empty,
            request.Tier.HasValue ? (int)request.Tier.Value : -1,
            request.Faction.HasValue ? (int)request.Faction.Value : -1,
            request.Culture.HasValue ? (int)request.Culture.Value : -1,
            request.TechLevel ?? -1,
            request.Wealth ?? -1,
            cfg.MinRooms,
            cfg.MaxRooms,
            cfg.MinDecks,
            cfg.MaxDecks,
            cfg.MaxSecrets,
            cfg.Quality);

        lock (Sync)
        {
            if (Plans.TryGetValue(key, out MegaStationPlan? cached))
            {
                return cached;
            }
        }

        MegaStationPlan generated = MegaStationGenerator.Generate(request);
        lock (Sync)
        {
            if (Plans.TryGetValue(key, out MegaStationPlan? cached))
            {
                return cached;
            }

            while (Order.Count >= DefaultCapacity)
            {
                CacheKey oldest = Order.Dequeue();
                Plans.Remove(oldest);
            }

            Plans[key] = generated;
            Order.Enqueue(key);
            return generated;
        }
    }

    /// <summary>Очищает кэш планов.</summary>
    public static void Clear()
    {
        lock (Sync)
        {
            Plans.Clear();
            Order.Clear();
        }
    }
}
