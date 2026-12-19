using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Systems.MultiStar;

/// <summary>
/// Многосветовые дескрипторы освещения: направления, цвет, относительный поток и мгновенные
/// затмения от нескольких звёзд в заданной точке (планета/корабль/наблюдатель).
/// </summary>
/// <remarks>
/// Поток каждой звезды оценивается законом обратных квадратов <c>F = L / d²</c> в долях
/// солнечной постоянной на 1 AU. Затмения учитываются геометрически по угловым дискам звёзд
/// с точки наблюдения: ближайшая к наблюдателю звезда перекрывает часть диска дальней.
/// Все вычисления чисто детерминированы и не зависят от движка/времени суток.
/// </remarks>
public static class MultiStarLighting
{
    /// <summary>
    /// Строит сводку освещения в точке <paramref name="targetAu"/> в момент <paramref name="timeSeconds"/>.
    /// </summary>
    /// <param name="system">Кратная система.</param>
    /// <param name="timeSeconds">Модельное время, с.</param>
    /// <param name="targetAu">Точка наблюдения/планеты в барицентрических координатах, AU.</param>
    /// <returns>Дескрипторы светящих звёзд, суммарный поток и взвешенный цвет.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если время или координаты не конечны.</exception>
    public static MultiStarLightingSummary Describe(MultiStarSystem system, double timeSeconds, MultiStarVec3 targetAu)
        => Describe(system, timeSeconds, targetAu.X, targetAu.Y, targetAu.Z);

    /// <summary>Строит сводку освещения в точке (x, y, z), AU.</summary>
    /// <param name="system">Кратная система.</param>
    /// <param name="timeSeconds">Модельное время, с.</param>
    /// <param name="targetXAu">Координата X цели, AU.</param>
    /// <param name="targetYAu">Координата Y цели, AU.</param>
    /// <param name="targetZAu">Координата Z цели (к наблюдателю), AU.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если время или координаты не конечны.</exception>
    public static MultiStarLightingSummary Describe(
        MultiStarSystem system,
        double timeSeconds,
        double targetXAu,
        double targetYAu,
        double targetZAu)
    {
        ArgumentNullException.ThrowIfNull(system);
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(timeSeconds), timeSeconds, "Время должно быть конечным.");
        }

        if (!double.IsFinite(targetXAu) || !double.IsFinite(targetYAu) || !double.IsFinite(targetZAu))
        {
            throw new ArgumentOutOfRangeException(nameof(targetXAu), targetXAu, "Координаты цели должны быть конечными.");
        }

        MultiStarVec3 target = new(targetXAu, targetYAu, targetZAu);
        MultiStarVec3[] positions = KeplerMechanics.ComputeStarPositionsAu(system, timeSeconds);
        int count = system.Stars.Count;
        var direction = new MultiStarVec3[count];
        var distance = new double[count];
        var angularRadius = new double[count];

        for (int i = 0; i < count; i++)
        {
            MultiStarStar star = system.Stars[i];
            MultiStarVec3 delta = positions[i] - target;
            double d = delta.Length;
            distance[i] = d;
            direction[i] = d > 1.0e-12 ? delta * (1.0 / d) : new MultiStarVec3(0.0, 0.0, 1.0);
            double radiusAu = Math.Max(0.0, star.RadiusAu);
            angularRadius[i] = d <= radiusAu && radiusAu > 0.0
                ? Math.PI * 0.5
                : (d > 0.0 ? Math.Asin(Math.Clamp(radiusAu / d, 0.0, 1.0)) : 0.0);
        }

        var summary = new MultiStarLightingSummary
        {
            TargetAu = target,
            TimeSeconds = timeSeconds,
        };

        double totalFlux = 0.0;
        int dominantIndex = -1;
        double dominantFlux = -1.0;
        double weightedR = 0.0;
        double weightedG = 0.0;
        double weightedB = 0.0;

        for (int i = 0; i < count; i++)
        {
            MultiStarStar star = system.Stars[i];
            if (!star.IsLuminous || !(star.LuminositySolar > 0.0))
            {
                continue;
            }

            double eclipseFactor = ComputeEclipseFactor(i, distance, direction, angularRadius);
            double fluxDistance = Math.Max(distance[i], 1.0e-6);
            double flux = Math.Max(0.0, star.LuminositySolar) / (fluxDistance * fluxDistance) * eclipseFactor;
            if (!double.IsFinite(flux))
            {
                continue;
            }

            MultiStarVec3 delta = positions[i] - target;
            uint color = star.ColorRgb != 0 || star.TemperatureK <= 0.0
                ? star.ColorRgb
                : MultiStarCatalog.TemperatureToRgb(star.TemperatureK);
            var descriptor = new MultiStarLightDescriptor
            {
                StarIndex = i,
                StarId = star.Id,
                SpectralLabel = star.SpectralLabel,
                DistanceAu = distance[i],
                RelativeFlux = flux,
                LuminositySolar = star.LuminositySolar,
                EclipseFactor = eclipseFactor,
                DirectionX = delta.X,
                DirectionY = delta.Y,
                DirectionZ = delta.Z,
                ColorRgb = color,
            };

            summary.Descriptors.Add(descriptor);
            totalFlux += flux;
            if (flux > dominantFlux)
            {
                dominantFlux = flux;
                dominantIndex = i;
            }

            (byte r, byte g, byte b) = MultiStarPalette.Unpack(color);
            weightedR += r * flux;
            weightedG += g * flux;
            weightedB += b * flux;
        }

        if (totalFlux > 0.0)
        {
            weightedR /= totalFlux;
            weightedG /= totalFlux;
            weightedB /= totalFlux;
        }

        summary.TotalRelativeFlux = totalFlux;
        summary.DominantStarIndex = dominantIndex;
        summary.WeightedColorRgb = totalFlux > 0.0
            ? MultiStarPalette.Pack(ToByte(weightedR), ToByte(weightedG), ToByte(weightedB))
            : 0x000000;

        for (int i = 0; i < summary.Descriptors.Count; i++)
        {
            summary.Descriptors[i].IsDominant = summary.Descriptors[i].StarIndex == dominantIndex;
        }

        return summary;
    }

    /// <summary>
    /// Множитель видимости звезды с точки наблюдения: 1 — не затмена, 0 — полностью скрыта.
    /// </summary>
    /// <param name="system">Кратная система.</param>
    /// <param name="timeSeconds">Модельное время, с.</param>
    /// <param name="targetAu">Точка наблюдения, AU.</param>
    /// <param name="starIndex">Индекс звезды.</param>
    public static double EclipseFactorForStar(MultiStarSystem system, double timeSeconds, MultiStarVec3 targetAu, int starIndex)
    {
        ArgumentNullException.ThrowIfNull(system);
        if (starIndex < 0 || starIndex >= system.Stars.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(starIndex), starIndex, "Индекс звезды вне диапазона.");
        }

        MultiStarVec3[] positions = KeplerMechanics.ComputeStarPositionsAu(system, timeSeconds);
        int count = system.Stars.Count;
        var direction = new MultiStarVec3[count];
        var distance = new double[count];
        var angularRadius = new double[count];
        for (int i = 0; i < count; i++)
        {
            MultiStarStar star = system.Stars[i];
            MultiStarVec3 delta = positions[i] - targetAu;
            double d = delta.Length;
            distance[i] = d;
            direction[i] = d > 1.0e-12 ? delta * (1.0 / d) : new MultiStarVec3(0.0, 0.0, 1.0);
            double radiusAu = Math.Max(0.0, star.RadiusAu);
            angularRadius[i] = d <= radiusAu && radiusAu > 0.0
                ? Math.PI * 0.5
                : (d > 0.0 ? Math.Asin(Math.Clamp(radiusAu / d, 0.0, 1.0)) : 0.0);
        }

        return ComputeEclipseFactor(starIndex, distance, direction, angularRadius);
    }

    /// <summary>
    /// Множитель видимости звезды по уже вычисленной геометрии (расстояния, единичные направления
    /// «наблюдатель → звезда» и угловые радиусы дисков), без повторного решения уравнения Кеплера.
    /// </summary>
    /// <remarks>
    /// Нужен рендеру/карте, которые уже посчитали позиции звёзд на кадр: повторный вызов
    /// <see cref="EclipseFactorForStar"/> на каждую звезду решал бы иерархию заново.
    /// </remarks>
    /// <param name="starIndex">Индекс затмеваемой звезды.</param>
    /// <param name="distance">Расстояния до звёзд, AU (индекс — звезда).</param>
    /// <param name="direction">Единичные направления на звёзды (индекс — звезда).</param>
    /// <param name="angularRadius">Угловые радиусы дисков, рад (индекс — звезда).</param>
    /// <returns>1 — диск не затмен, 0 — полностью скрыт.</returns>
    /// <exception cref="ArgumentNullException">Если любой из массивов равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс звезды вне диапазона.</exception>
    public static double EclipseFactorFromGeometry(
        int starIndex,
        IReadOnlyList<double> distance,
        IReadOnlyList<MultiStarVec3> direction,
        IReadOnlyList<double> angularRadius)
    {
        ArgumentNullException.ThrowIfNull(distance);
        ArgumentNullException.ThrowIfNull(direction);
        ArgumentNullException.ThrowIfNull(angularRadius);
        if (starIndex < 0 || starIndex >= distance.Count
            || starIndex >= direction.Count
            || starIndex >= angularRadius.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(starIndex), starIndex, "Индекс звезды вне диапазона геометрии.");
        }

        return ComputeEclipseFactor(
            starIndex,
            distance as double[] ?? ToArray(distance),
            direction as MultiStarVec3[] ?? ToArray(direction),
            angularRadius as double[] ?? ToArray(angularRadius));
    }

    private static double[] ToArray(IReadOnlyList<double> values)
    {
        var copy = new double[values.Count];
        for (int i = 0; i < copy.Length; i++)
        {
            copy[i] = values[i];
        }

        return copy;
    }

    private static MultiStarVec3[] ToArray(IReadOnlyList<MultiStarVec3> values)
    {
        var copy = new MultiStarVec3[values.Count];
        for (int i = 0; i < copy.Length; i++)
        {
            copy[i] = values[i];
        }

        return copy;
    }

    private static double ComputeEclipseFactor(
        int starIndex,
        double[] distance,
        MultiStarVec3[] direction,
        double[] angularRadius)
    {
        double thetaI = angularRadius[starIndex];
        if (!(thetaI > 0.0))
        {
            return 1.0;
        }

        double remaining = 1.0;
        for (int j = 0; j < distance.Length; j++)
        {
            if (j == starIndex)
            {
                continue;
            }

            // Затмевать может только более близкий к наблюдателю объект.
            if (distance[j] > distance[starIndex] + 1.0e-12)
            {
                continue;
            }

            if (distance[j] == distance[starIndex] && j > starIndex)
            {
                continue;
            }

            double thetaJ = angularRadius[j];
            if (!(thetaJ > 0.0))
            {
                continue;
            }

            double cosSeparation = Math.Clamp(direction[starIndex].Dot(direction[j]), -1.0, 1.0);
            double separation = Math.Acos(cosSeparation);
            if (separation >= thetaI + thetaJ)
            {
                continue;
            }

            double overlap = MultiStarEclipses.CircleOverlapArea(separation, thetaI, thetaJ);
            double areaI = Math.PI * thetaI * thetaI;
            double covered = areaI > 0.0 ? Math.Clamp(overlap / areaI, 0.0, 1.0) : 0.0;
            remaining *= 1.0 - covered;
            if (remaining <= 0.0)
            {
                return 0.0;
            }
        }

        return Math.Clamp(remaining, 0.0, 1.0);
    }

    private static byte ToByte(double value)
    {
        if (!double.IsFinite(value))
        {
            return 0;
        }

        return (byte)Math.Clamp((int)Math.Round(value, MidpointRounding.AwayFromZero), 0, 255);
    }
}
