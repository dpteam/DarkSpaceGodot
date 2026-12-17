using System.Collections.Generic;

namespace DarkSpace.Core.Station.Mega;

/// <summary>
/// Небольшой потокобезопасный FIFO-кэш мега-планов по сиду и настройкам (для UI-карты и повторных
/// запросов в рамках сессии). Генерация детерминирована, поэтому кэш — только оптимизация.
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
    {
        MegaStationConfig cfg = config ?? MegaStationConfig.Default;
        cfg.Validate();
        var key = new CacheKey(
            worldSeed,
            galaxyIndex,
            systemIndex,
            stationIndex,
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

        MegaStationPlan generated = MegaStationGenerator.Generate(worldSeed, galaxyIndex, systemIndex, stationIndex, cfg);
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
