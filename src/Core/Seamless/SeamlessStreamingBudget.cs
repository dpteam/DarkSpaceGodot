using System;

namespace DarkSpace.Core.Seamless;

/// <summary>
/// Числовой бюджет стриминга/генерации на кадр (тик) и ограничения кеша.
/// </summary>
/// <remarks>
/// Все значения проходят кламп в <see cref="Clamped"/>. <see cref="GenerationSpeedMultiplier"/>
/// масштабирует эффективные лимиты за кадр (0 — генерация остановлена; 1 — номинал;
/// больше 1 — ускоренная генерация). <see cref="LodDetailScale"/> масштабирует дистанционные
/// пороги LOD (меньше 1 — раньше упрощает детализацию).
/// </remarks>
public sealed record SeamlessStreamingBudget
{
    /// <summary>Максимально допустимое число объектов на кадр.</summary>
    public const int MaxObjectsPerFrameCap = 256;

    /// <summary>Максимально допустимое число чанков на кадр.</summary>
    public const int MaxChunksPerFrameCap = 1024;

    /// <summary>Максимально допустимое число треугольников на кадр.</summary>
    public const int MaxTrianglesPerFrameCap = 4_000_000;

    /// <summary>Максимально допустимый объём памяти на кадр (512 МиБ).</summary>
    public const long MaxMemoryBytesPerFrameCap = 512L * 1024L * 1024L;

    /// <summary>Максимально допустимое число объектов в кеше.</summary>
    public const int MaxCachedObjectsCap = 4096;

    /// <summary>Максимально допустимое число чанков в кеше.</summary>
    public const int MaxCachedChunksCap = 8192;

    /// <summary>Максимально допустимое число треугольников в кеше.</summary>
    public const int MaxCachedTrianglesCap = 16_000_000;

    /// <summary>Максимально допустимый объём памяти кеша (8 ГиБ).</summary>
    public const long MaxCachedMemoryBytesCap = 8L * 1024L * 1024L * 1024L;

    /// <summary>Максимальный множитель скорости генерации.</summary>
    public const double MaxSpeedMultiplier = 4.0;

    /// <summary>Минимальный масштаб дистанций LOD.</summary>
    public const double MinLodDetailScale = 0.25;

    /// <summary>Максимальный масштаб дистанций LOD.</summary>
    public const double MaxLodDetailScale = 4.0;

    /// <summary>Максимум объектов, генерируемых за кадр.</summary>
    public int MaxObjectsPerFrame { get; init; } = 4;

    /// <summary>Максимум чанков, генерируемых за кадр.</summary>
    public int MaxChunksPerFrame { get; init; } = 6;

    /// <summary>Максимум треугольников, генерируемых за кадр.</summary>
    public int MaxTrianglesPerFrame { get; init; } = 16_000;

    /// <summary>Максимум памяти (байт), генерируемой за кадр.</summary>
    public long MaxMemoryBytesPerFrame { get; init; } = 8L * 1024L * 1024L;

    /// <summary>Максимум резидентных объектов в кеше.</summary>
    public int MaxCachedObjects { get; init; } = 128;

    /// <summary>Максимум резидентных чанков в кеше.</summary>
    public int MaxCachedChunks { get; init; } = 128;

    /// <summary>Максимум резидентных треугольников в кеше.</summary>
    public int MaxCachedTriangles { get; init; } = 320_000;

    /// <summary>Максимум памяти кеша (байт).</summary>
    public long MaxCachedMemoryBytes { get; init; } = 128L * 1024L * 1024L;

    /// <summary>Множитель скорости генерации [0, 4].</summary>
    public double GenerationSpeedMultiplier { get; init; } = 1.0;

    /// <summary>Масштаб дистанционных порогов LOD [0.25, 4].</summary>
    public double LodDetailScale { get; init; } = 1.0;

    /// <summary>Бюджет по умолчанию.</summary>
    public static SeamlessStreamingBudget Default => new();

    /// <summary>Возвращает копию бюджета с приведёнными к допустимым диапазонам значениями.</summary>
    public SeamlessStreamingBudget Clamped()
    {
        return new SeamlessStreamingBudget
        {
            MaxObjectsPerFrame = Math.Clamp(MaxObjectsPerFrame, 0, MaxObjectsPerFrameCap),
            MaxChunksPerFrame = Math.Clamp(MaxChunksPerFrame, 0, MaxChunksPerFrameCap),
            MaxTrianglesPerFrame = Math.Clamp(MaxTrianglesPerFrame, 0, MaxTrianglesPerFrameCap),
            MaxMemoryBytesPerFrame = Math.Clamp(MaxMemoryBytesPerFrame, 0L, MaxMemoryBytesPerFrameCap),
            MaxCachedObjects = Math.Clamp(MaxCachedObjects, 0, MaxCachedObjectsCap),
            MaxCachedChunks = Math.Clamp(MaxCachedChunks, 0, MaxCachedChunksCap),
            MaxCachedTriangles = Math.Clamp(MaxCachedTriangles, 0, MaxCachedTrianglesCap),
            MaxCachedMemoryBytes = Math.Clamp(MaxCachedMemoryBytes, 0L, MaxCachedMemoryBytesCap),
            GenerationSpeedMultiplier = ClampDouble(GenerationSpeedMultiplier, 0.0, MaxSpeedMultiplier, 1.0),
            LodDetailScale = ClampDouble(LodDetailScale, MinLodDetailScale, MaxLodDetailScale, 1.0),
        };
    }

    internal static double ClampDouble(double value, double min, double max, double fallback)
    {
        if (double.IsNaN(value))
        {
            return fallback;
        }

        if (double.IsPositiveInfinity(value))
        {
            return max;
        }

        if (double.IsNegativeInfinity(value))
        {
            return min;
        }

        return Math.Clamp(value, min, max);
    }
}
