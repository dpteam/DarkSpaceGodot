using System;

namespace DarkSpace.Core.Atmosphere;

/// <summary>Влияние состава и плотности атмосферы на вход корабля (нагрев, торможение, плотность у поверхности).</summary>
public sealed record AtmosphereEntryImpact
{
    /// <summary>Плотность газа у поверхности, кг/м³.</summary>
    public double SurfaceDensityKgM3 { get; init; }

    /// <summary>Шкала высот у поверхности, км.</summary>
    public double ScaleHeightKm { get; init; }

    /// <summary>Масса столба атмосферы p·1000/g, кг/м².</summary>
    public double ColumnMassKgM2 { get; init; }

    /// <summary>Эффективный коэффициент теплового потока входа (доля кинетической энергии потока).</summary>
    public double EntryHeatCoefficient { get; init; }

    /// <summary>Отношение плотности у поверхности к земной (1.225 кг/м³).</summary>
    public double RelativeDensityToEarth { get; init; }

    /// <summary>Относительная тепловая нагрузка входа к земной (плотность × коэффициент × √(H⊕/H)).</summary>
    public double RelativeHeatingToEarth { get; init; }

    /// <summary>Относительное аэродинамическое торможение к земному (по плотности у поверхности).</summary>
    public double RelativeDragToEarth { get; init; }

    /// <summary>Индекс тяжести нагрева входа 1 − exp(−RelativeHeating/10), 0..1.</summary>
    public double HeatingSeverity01 { get; init; }

    /// <summary>Индекс тяжести торможения 1 − exp(−RelativeDrag/8), 0..1.</summary>
    public double DragSeverity01 { get; init; }

    /// <summary>Ориентировочная установившаяся скорость падения для эталонного баллистического коэффициента, м/с.</summary>
    public double TerminalVelocityMps { get; init; }
}

/// <summary>
/// Детерминированная оценка влияния состава атмосферы на вход: плотность → нагрев и торможение.
/// </summary>
/// <remarks>
/// <para>
/// Коэффициент нагрева входа подбирается из показателя адиабаты и молярной массы:
/// k = 1.2e-4 + 0.9e-4·clamp((γ−1.2)/0.47, 0, 1) + 0.5e-4·clamp((M−2)/42, 0, 1), clamp 1.0e-4…3.0e-4
/// (Земля ≈ 1.9e-4, CO2-миры ≈ 1.9e-4, H2/He ≈ 1.7e-4 — согласовано с профилями <see cref="AtmosphereProfile"/>).
/// </para>
/// <para>
/// Относительный нагрев: (ρ/ρ⊕)·(k/2e-4)·√(H⊕/H); индекс тяжести 1 − exp(−RelativeHeating/10).
/// Относительное торможение: ρ/ρ⊕; индекс тяжести 1 − exp(−RelativeDrag/8).
/// Установившаяся скорость: √(2·β·g/ρ) для β = 100 кг/м². Для безвоздушного мира все величины нулевые.
/// </para>
/// </remarks>
public static class AtmosphereEntryModel
{
    /// <summary>Эталонный коэффициент нагрева входа Земли (из профиля атмосферы Земли).</summary>
    public const double EarthReferenceEntryHeatCoefficient = 2.0e-4;

    /// <summary>Эталонный баллистический коэффициент для оценки установившейся скорости, кг/м².</summary>
    public const double ReferenceBallisticCoefficientKgM2 = 100.0;

    /// <summary>Масштаб экспоненты индекса тяжести нагрева.</summary>
    public const double HeatingSeverityScale = 10.0;

    /// <summary>Масштаб экспоненты индекса тяжести торможения.</summary>
    public const double DragSeverityScale = 8.0;

    /// <summary>Минимальный коэффициент нагрева входа.</summary>
    public const double MinEntryHeatCoefficient = 1.0e-4;

    /// <summary>Максимальный коэффициент нагрева входа.</summary>
    public const double MaxEntryHeatCoefficient = 3.0e-4;

    /// <summary>
    /// Строит оценку влияния атмосферы на вход из колонки.
    /// </summary>
    /// <param name="column">Колонка атмосферы.</param>
    /// <returns>Детерминированная оценка нагрева/торможения.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="column"/> равен <see langword="null"/>.</exception>
    public static AtmosphereEntryImpact Derive(AtmosphereColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);
        AtmosphereColumn c = column.Clamped();
        if (c.IsAirless || c.SurfaceDensityKgM3 <= 0.0 || c.ScaleHeightKm <= 0.0)
        {
            return new AtmosphereEntryImpact();
        }

        double gamma = c.AdiabaticIndex;
        double molar = c.MeanMolarMassGPerMol;
        double k = 1.2e-4
            + (0.9e-4 * Math.Clamp((gamma - 1.2) / 0.47, 0.0, 1.0))
            + (0.5e-4 * Math.Clamp((molar - 2.0) / 42.0, 0.0, 1.0));
        k = Math.Clamp(k, MinEntryHeatCoefficient, MaxEntryHeatCoefficient);

        double density = c.SurfaceDensityKgM3;
        double scaleHeight = c.ScaleHeightKm;
        double columnMass = c.SurfacePressureKPa * 1000.0 / c.SurfaceGravityMps2;
        double relativeDensity = density / AtmosphereColumn.EarthSurfaceDensityKgM3;
        double relativeHeating = relativeDensity
            * (k / EarthReferenceEntryHeatCoefficient)
            * Math.Sqrt(AtmosphereColumn.EarthScaleHeightKm / scaleHeight);
        double terminalVelocity = Math.Sqrt(2.0 * ReferenceBallisticCoefficientKgM2 * c.SurfaceGravityMps2 / density);

        return new AtmosphereEntryImpact
        {
            SurfaceDensityKgM3 = density,
            ScaleHeightKm = scaleHeight,
            ColumnMassKgM2 = columnMass,
            EntryHeatCoefficient = k,
            RelativeDensityToEarth = relativeDensity,
            RelativeHeatingToEarth = relativeHeating,
            RelativeDragToEarth = relativeDensity,
            HeatingSeverity01 = Clamp01(1.0 - Math.Exp(-Math.Max(0.0, relativeHeating) / HeatingSeverityScale)),
            DragSeverity01 = Clamp01(1.0 - Math.Exp(-Math.Max(0.0, relativeDensity) / DragSeverityScale)),
            TerminalVelocityMps = double.IsFinite(terminalVelocity) ? terminalVelocity : 0.0,
        };
    }

    private static double Clamp01(double value)
    {
        if (!double.IsFinite(value))
        {
            return 0.0;
        }

        return Math.Clamp(value, 0.0, 1.0);
    }
}
