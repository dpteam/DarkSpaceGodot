using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Bases;

/// <summary>Поставщик высоты/уклона поверхности площадки для валидации размещения.</summary>
/// <remarks>
/// Интерфейс отделяет детерминированный рельеф от правила «где можно ставить модуль» и позволяет
/// тестам подставлять плоскую или наклонную поверхность без генерации целой планеты.
/// </remarks>
public interface IBaseTerrainSampler
{
    /// <summary>Высота поверхности в локальных метрах участка.</summary>
    /// <param name="site">Площадка.</param>
    /// <param name="xMeters">Локальная координата X, метры.</param>
    /// <param name="yMeters">Локальная координата Y, метры.</param>
    double HeightMeters(BaseSite site, double xMeters, double yMeters);

    /// <summary>Уклон поверхности под клеткой, градусы.</summary>
    /// <param name="site">Площадка.</param>
    /// <param name="cell">Клетка сетки.</param>
    double SlopeDegrees(BaseSite site, BaseGridCell cell);
}

/// <summary>Плоская поверхность (космические площадки и тесты).</summary>
public sealed class FlatTerrainSampler : IBaseTerrainSampler
{
    /// <summary>Единственный экземпляр (sampler не хранит состояние).</summary>
    public static readonly FlatTerrainSampler Instance = new();

    /// <inheritdoc />
    public double HeightMeters(BaseSite site, double xMeters, double yMeters) => 0.0;

    /// <inheritdoc />
    public double SlopeDegrees(BaseSite site, BaseGridCell cell) => 0.0;
}

/// <summary>
/// Детерминированный рельеф площадки: двухоктавный value-noise от сида площадки.
/// </summary>
/// <remarks>
/// Не использует системный ГПСЧ и время: решётка значений выводится из
/// <see cref="SeedHelper.Combine(ulong, ulong, ulong[])"/> по сиду площадки и координатам.
/// Для орбитальных площадок и точек Лагранжа поверхность плоская.
/// </remarks>
public sealed class BaseTerrainSampler : IBaseTerrainSampler
{
    /// <summary>Единственный экземпляр (sampler не хранит состояние).</summary>
    public static readonly BaseTerrainSampler Instance = new();

    /// <summary>Тег производного сида рельефа базы.</summary>
    public const string TerrainSeedTag = "base-terrain";

    /// <summary>Размер крупной детали рельефа, метры.</summary>
    public const double FeatureSizeMeters = 48.0;

    /// <summary>Частота второй октавы относительно первой.</summary>
    public const double Octave2Frequency = 2.35;

    /// <summary>Вклад второй октавы (0..1).</summary>
    public const double Octave2Weight = 0.35;

    /// <inheritdoc />
    public double HeightMeters(BaseSite site, double xMeters, double yMeters)
    {
        ArgumentNullException.ThrowIfNull(site);
        double amplitude = AmplitudeMeters(site);
        if (amplitude <= 0.0 || !double.IsFinite(xMeters) || !double.IsFinite(yMeters))
        {
            return 0.0;
        }

        ulong seed = SeedHelper.Combine(site.SiteSeed, TerrainSeedTag);
        double coarse = ValueNoise(seed, xMeters / FeatureSizeMeters, yMeters / FeatureSizeMeters);
        double fine = ValueNoise(
            SeedHelper.Combine(seed, 0x9E37UL),
            xMeters / FeatureSizeMeters * Octave2Frequency,
            yMeters / FeatureSizeMeters * Octave2Frequency);
        double shape = (coarse * (1.0 - Octave2Weight)) + (fine * Octave2Weight);
        return amplitude * shape;
    }

    /// <inheritdoc />
    public double SlopeDegrees(BaseSite site, BaseGridCell cell)
    {
        ArgumentNullException.ThrowIfNull(site);
        if (AmplitudeMeters(site) <= 0.0)
        {
            return 0.0;
        }

        double centerX = BasePlacementRules.CellCenterXMeters(cell.X);
        double centerY = BasePlacementRules.CellCenterYMeters(cell.Y);
        double step = BasePlacementRules.SlopeSampleStepMeters;
        double left = HeightMeters(site, centerX - step, centerY);
        double right = HeightMeters(site, centerX + step, centerY);
        double down = HeightMeters(site, centerX, centerY - step);
        double up = HeightMeters(site, centerX, centerY + step);
        double dx = (right - left) / (2.0 * step);
        double dy = (up - down) / (2.0 * step);
        double gradient = Math.Sqrt((dx * dx) + (dy * dy));
        return Math.Atan(gradient) * (180.0 / Math.PI);
    }

    /// <summary>Амплитуда рельефа площадки, метры (0 — плоская поверхность).</summary>
    /// <param name="site">Площадка.</param>
    public static double AmplitudeMeters(BaseSite site)
    {
        ArgumentNullException.ThrowIfNull(site);
        if (site.Kind == BaseSiteKind.Asteroid)
        {
            return 11.0;
        }

        if (site.Kind != BaseSiteKind.Planetary || !site.PlanetType.HasValue)
        {
            return 0.0;
        }

        return site.PlanetType.Value switch
        {
            PlanetType.Volcanic => 26.0,
            PlanetType.Exotic => 18.0,
            PlanetType.Rocky => 14.0,
            PlanetType.Radioactive => 10.0,
            PlanetType.Jungle => 9.0,
            PlanetType.Desert => 8.0,
            PlanetType.Toxic => 7.0,
            PlanetType.Ice => 6.0,
            PlanetType.Oceanic => 5.0,
            _ => 8.0,
        };
    }

    /// <summary>Детерминированный value-noise в диапазоне −1..1.</summary>
    /// <param name="seed">Сид рельефа.</param>
    /// <param name="x">Координата X в клетках шума.</param>
    /// <param name="y">Координата Y в клетках шума.</param>
    public static double ValueNoise(ulong seed, double x, double y)
    {
        if (!double.IsFinite(x) || !double.IsFinite(y))
        {
            return 0.0;
        }

        long x0 = (long)Math.Floor(x);
        long y0 = (long)Math.Floor(y);
        double fx = x - Math.Floor(x);
        double fy = y - Math.Floor(y);
        double sx = Smooth(fx);
        double sy = Smooth(fy);
        double n00 = Lattice(seed, x0, y0);
        double n10 = Lattice(seed, x0 + 1, y0);
        double n01 = Lattice(seed, x0, y0 + 1);
        double n11 = Lattice(seed, x0 + 1, y0 + 1);
        double top = n00 + ((n10 - n00) * sx);
        double bottom = n01 + ((n11 - n01) * sx);
        return top + ((bottom - top) * sy);
    }

    /// <summary>Сглаживание smoothstep для интерполяции шума.</summary>
    /// <param name="value">Дробная часть 0..1.</param>
    public static double Smooth(double value) => value * value * (3.0 - (2.0 * value));

    private static double Lattice(ulong seed, long x, long y)
    {
        ulong hash = SeedHelper.Combine(
            seed,
            unchecked((ulong)x),
            unchecked((ulong)y));
        double unit = (hash >> 11) * (1.0 / 9007199254740992.0);
        return (unit * 2.0) - 1.0;
    }
}