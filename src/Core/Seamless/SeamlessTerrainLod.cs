using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Seamless;

/// <summary>Полоса LOD земли/террейна (Land LOD): дальность, сетка и число чанков.</summary>
/// <param name="MaxDistanceKm">Верхняя граница полосы по расстоянию, км.</param>
/// <param name="GridQuadsPerSide">Квадратов сетки на сторону чанка (1..1024).</param>
/// <param name="ChunkCount">Число чанков полосы (≥ 1).</param>
public sealed record SeamlessTerrainLodBand(double MaxDistanceKm, int GridQuadsPerSide, int ChunkCount)
{
    /// <summary>Треугольников в одном чанке: <c>2 · GridQuadsPerSide²</c>.</summary>
    public int TrianglesPerChunk
    {
        get
        {
            long triangles = 2L * GridQuadsPerSide * GridQuadsPerSide;
            return triangles > int.MaxValue ? int.MaxValue : (int)triangles;
        }
    }

    /// <summary>Суммарное число треугольников полосы.</summary>
    public int TotalTriangles
    {
        get
        {
            long total = (long)TrianglesPerChunk * ChunkCount;
            return total > int.MaxValue ? int.MaxValue : (int)total;
        }
    }
}

/// <summary>Результат оценки LOD земли/террейна для расстояния до площадки.</summary>
/// <param name="Visible">Нужно ли генерировать/рисовать терраин.</param>
/// <param name="BandIndex">Индекс полосы (0 — ближайшая/самая детальная).</param>
/// <param name="BandCount">Число полос в политике.</param>
/// <param name="DistanceKm">Расстояние, км.</param>
/// <param name="Detail">Непрерывная детализация [0,1].</param>
/// <param name="BandBlend">Непрерывный прогресс внутри полосы [0,1].</param>
/// <param name="GridQuadsPerSide">Сетка чанка полосы.</param>
/// <param name="ChunkCount">Число чанков полосы.</param>
/// <param name="TrianglesPerChunk">Треугольников на чанк.</param>
/// <param name="TotalTriangles">Всего треугольников полосы.</param>
public readonly record struct SeamlessTerrainLodSample(
    bool Visible,
    int BandIndex,
    int BandCount,
    double DistanceKm,
    double Detail,
    double BandBlend,
    int GridQuadsPerSide,
    int ChunkCount,
    int TrianglesPerChunk,
    int TotalTriangles);

/// <summary>
/// Политика LOD земли/террейна: полосы по расстоянию в км с непрерывной детализацией
/// и дискретной сеткой/числом чанков для бюджета генерации.
/// </summary>
/// <remarks>
/// <see cref="SeamlessTerrainLodSample.Detail"/> непрерывен на границах полос и монотонно убывает
/// с расстоянием; сетка и суммарные треугольники монотонно не возрастают в профиле по умолчанию.
/// </remarks>
public sealed class SeamlessTerrainLodPolicy
{
    private static readonly SeamlessTerrainLodPolicy DefaultValue = BuildDefault();

    private readonly SeamlessTerrainLodBand[] _bands;

    /// <summary>Создаёт политику LOD террейна из полос (от ближней к дальней).</summary>
    /// <param name="bands">Полосы с возрастающей <see cref="SeamlessTerrainLodBand.MaxDistanceKm"/>.</param>
    public SeamlessTerrainLodPolicy(IReadOnlyList<SeamlessTerrainLodBand> bands)
    {
        ArgumentNullException.ThrowIfNull(bands);
        if (bands.Count == 0)
        {
            throw new ArgumentException("Нужна хотя бы одна полоса LOD террейна.", nameof(bands));
        }

        _bands = new SeamlessTerrainLodBand[bands.Count];
        double previous = 0.0;
        for (int i = 0; i < bands.Count; i++)
        {
            SeamlessTerrainLodBand band = bands[i] ?? throw new ArgumentException("Полоса LOD террейна не может быть null.", nameof(bands));
            if (!double.IsFinite(band.MaxDistanceKm) || band.MaxDistanceKm <= previous)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(bands),
                    band.MaxDistanceKm,
                    "Дальности полос должны быть конечными и строго возрастать.");
            }

            if (band.GridQuadsPerSide < 1 || band.GridQuadsPerSide > 1024)
            {
                throw new ArgumentOutOfRangeException(nameof(bands), band.GridQuadsPerSide, "Сетка чанка должна быть в диапазоне 1..1024.");
            }

            if (band.ChunkCount < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(bands), band.ChunkCount, "Число чанков должно быть положительным.");
            }

            _bands[i] = band;
            previous = band.MaxDistanceKm;
        }
    }

    /// <summary>Политика LOD террейна по умолчанию (6 полос, 1…2000 км).</summary>
    public static SeamlessTerrainLodPolicy Default => DefaultValue;

    /// <summary>Число полос.</summary>
    public int BandCount => _bands.Length;

    /// <summary>Максимальная дальность (последняя полоса), км.</summary>
    public double MaxDistanceKm => _bands[_bands.Length - 1].MaxDistanceKm;

    /// <summary>Полоса по индексу.</summary>
    /// <param name="index">Индекс полосы.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс вне диапазона полос.</exception>
    public SeamlessTerrainLodBand BandAt(int index)
    {
        if (index < 0 || index >= _bands.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "Индекс полосы LOD террейна вне диапазона.");
        }

        return _bands[index];
    }

    /// <summary>Возвращает копию политики с масштабированными дальностями полос.</summary>
    /// <param name="distanceScale">Множитель дальности (конечный, положительный).</param>
    public SeamlessTerrainLodPolicy WithDistanceScale(double distanceScale)
    {
        if (!double.IsFinite(distanceScale) || distanceScale <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(distanceScale), distanceScale, "Масштаб дальности должен быть положительным.");
        }

        if (distanceScale == 1.0)
        {
            return this;
        }

        var scaled = new SeamlessTerrainLodBand[_bands.Length];
        for (int i = 0; i < scaled.Length; i++)
        {
            scaled[i] = _bands[i] with { MaxDistanceKm = _bands[i].MaxDistanceKm * distanceScale };
        }

        return new SeamlessTerrainLodPolicy(scaled);
    }

    /// <summary>Оценивает LOD земли/террейна для расстояния до площадки.</summary>
    /// <param name="distanceKm">Расстояние до площадки/камеры, км (конечное, ≥ 0).</param>
    /// <param name="distanceScale">Множитель дальности (масштаб качества, по умолчанию 1).</param>
    /// <exception cref="ArgumentOutOfRangeException">Некорректное расстояние или масштаб.</exception>
    public SeamlessTerrainLodSample Evaluate(double distanceKm, double distanceScale = 1.0)
    {
        if (!double.IsFinite(distanceKm) || distanceKm < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(distanceKm), distanceKm, "Расстояние должно быть конечным и неотрицательным.");
        }

        if (!double.IsFinite(distanceScale) || distanceScale <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(distanceScale), distanceScale, "Масштаб дальности должен быть положительным.");
        }

        int bandCount = _bands.Length;
        double maxDistance = _bands[bandCount - 1].MaxDistanceKm * distanceScale;
        SeamlessTerrainLodBand last = _bands[bandCount - 1];
        if (distanceKm >= maxDistance)
        {
            return new SeamlessTerrainLodSample(
                false,
                bandCount - 1,
                bandCount,
                distanceKm,
                0.0,
                1.0,
                last.GridQuadsPerSide,
                last.ChunkCount,
                last.TrianglesPerChunk,
                last.TotalTriangles);
        }

        int bandIndex = 0;
        while (bandIndex < bandCount - 1 && distanceKm >= _bands[bandIndex].MaxDistanceKm * distanceScale)
        {
            bandIndex++;
        }

        SeamlessTerrainLodBand band = _bands[bandIndex];
        double lower = bandIndex == 0 ? 0.0 : _bands[bandIndex - 1].MaxDistanceKm * distanceScale;
        double upper = band.MaxDistanceKm * distanceScale;
        double span = upper - lower;
        double progress = span > 0.0 ? (distanceKm - lower) / span : 1.0;
        progress = Math.Clamp(progress, 0.0, 1.0);
        double coordinate = bandIndex + progress;
        double detail = Math.Clamp(1.0 - (coordinate / bandCount), 0.0, 1.0);

        return new SeamlessTerrainLodSample(
            true,
            bandIndex,
            bandCount,
            distanceKm,
            detail,
            progress,
            band.GridQuadsPerSide,
            band.ChunkCount,
            band.TrianglesPerChunk,
            band.TotalTriangles);
    }

    private static SeamlessTerrainLodPolicy BuildDefault()
    {
        return new SeamlessTerrainLodPolicy(new[]
        {
            new SeamlessTerrainLodBand(1.0, 64, 1),
            new SeamlessTerrainLodBand(5.0, 32, 3),
            new SeamlessTerrainLodBand(25.0, 16, 5),
            new SeamlessTerrainLodBand(100.0, 8, 8),
            new SeamlessTerrainLodBand(500.0, 4, 12),
            new SeamlessTerrainLodBand(2000.0, 2, 16),
        });
    }
}
