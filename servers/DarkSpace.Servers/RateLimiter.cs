namespace DarkSpace.Servers;

/// <summary>Простой оконный rate-limiter по ключу (IP + категория запроса).</summary>
public sealed class RateLimiter
{
    private const int MaxBuckets = 4096;
    private const long CleanupIntervalMs = 60_000;
    private const long BucketLifetimeMs = 120_000;

    private readonly object _lock = new();
    private readonly Dictionary<string, Bucket> _buckets = new(StringComparer.Ordinal);
    private long _lastCleanupMs;

    /// <summary>Проверяет и учитывает запрос.</summary>
    /// <param name="key">Ключ (например, "create:1.2.3.4").</param>
    /// <param name="limit">Максимум запросов в окне.</param>
    /// <param name="windowSeconds">Длина окна в секундах.</param>
    /// <returns><c>true</c>, если запрос разрешён.</returns>
    public bool Allow(string key, int limit, int windowSeconds)
    {
        var now = Environment.TickCount64;
        lock (_lock)
        {
            if (now - _lastCleanupMs >= CleanupIntervalMs)
            {
                _lastCleanupMs = now;
                if (_buckets.Count > 0)
                {
                    var stale = new List<string>();
                    foreach (var pair in _buckets)
                    {
                        if (now - pair.Value.WindowStartMs > BucketLifetimeMs)
                        {
                            stale.Add(pair.Key);
                        }
                    }

                    foreach (var staleKey in stale)
                    {
                        _buckets.Remove(staleKey);
                    }
                }
            }

            if (!_buckets.TryGetValue(key, out var bucket) || now - bucket.WindowStartMs >= windowSeconds * 1000L)
            {
                if (bucket == null && _buckets.Count >= MaxBuckets)
                {
                    return false;
                }

                bucket = new Bucket { WindowStartMs = now };
                _buckets[key] = bucket;
            }

            if (bucket.Count >= limit)
            {
                return false;
            }

            bucket.Count++;
            return true;
        }
    }

    private sealed class Bucket
    {
        public long WindowStartMs;
        public int Count;
    }
}
