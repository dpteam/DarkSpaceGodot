using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Systems.Orbital;

/// <summary>
/// Опциональный «реалистичный» профиль орбит: те же полуоси и периоды, что у V2, но более
/// разнообразные эксцентриситеты и наклонения (производный сид, не меняет дефолтную симуляцию).
/// </summary>
/// <remarks>
/// <para>
/// По умолчанию <see cref="StarSystemModel"/> использует <see cref="OrbitGeneratorV2"/>:
/// <c>e ≤ 0.2</c>, <c>|i| ≤ 3.4°</c>. Этот генератор — отдельный презентационный/исследовательский
/// слой: он берёт архитектуру больших полуосей и периодов из V2 (планеты не переезжают), а
/// эксцентриситеты и наклонения разыгрывает из собственного сида
/// <see cref="RealisticSeedTag"/>. Поэтому включение профиля не требует менять golden-снимок и не
/// затрагивает существующие системы, пока его явно не вызвали.
/// </para>
/// <para>
/// Физические ограничения: перицентр остаётся выше <c>10·R★</c> и внутренней границы системы;
/// соседние орбиты не пересекаются (пара <c>a_i(1−e_i) &gt; a_{i−1}(1+e_{i−1})</c> ослабляется
/// пропорционально, если разыгранные e её нарушают); периоды считаются по третьему закону Кеплера
/// от уже округлённой полуоси, поэтому <c>T²/a³ = 4π²/μ</c> выполняется с машинной точностью.
/// </para>
/// <para>
/// Детерминирован: только <see cref="DeterministicRandom"/> и <see cref="SeedHelper"/>; никаких
/// <see cref="System.Random"/>, дат и <c>GetHashCode</c>.
/// </para>
/// </remarks>
public static class OrbitRealismGenerator
{
    /// <summary>Тег сида реалистичного профиля (архитектура остаётся от V2).</summary>
    public const string RealisticSeedTag = "orbit-real-v1";

    /// <summary>Тег сида отдельной реалистичной орбиты.</summary>
    public const string RealisticOrbitSeedTag = "orbit-real-body-v1";

    /// <summary>Максимальный эксцентриситет реалистичного профиля.</summary>
    public const double MaxEccentricity = 0.6;

    /// <summary>Максимальное наклонение внутренних орбит, радианы (≈ 10.3°).</summary>
    public const double InnerMaxInclinationRadians = 0.18;

    /// <summary>Максимальное наклонение внешних орбит, радианы (≈ 17.2°).</summary>
    public const double OuterMaxInclinationRadians = 0.30;

    /// <summary>Граница «внутренняя/внешняя» орбита по большой полуоси, AU.</summary>
    public const double InnerOrbitLimitAu = 2.0;

    /// <summary>
    /// Генерирует реалистичные элементы орбит для всех планет системы.
    /// </summary>
    /// <param name="system">Данные звёздной системы.</param>
    /// <param name="muStar">Гравитационный параметр звезды, AU³/с².</param>
    /// <returns>Орбиты с теми же полуосями/периодами, что у V2, но с новыми e, i, Ω, ω, M₀.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="muStar"/> не положителен или не конечен.</exception>
    public static IReadOnlyList<OrbitData> GenerateOrbits(StarSystemData system, double muStar)
    {
        ArgumentNullException.ThrowIfNull(system);
        if (!double.IsFinite(muStar) || muStar <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(muStar), muStar, "Гравитационный параметр звезды должен быть положительным и конечным.");
        }

        IReadOnlyList<OrbitData> baseOrbits = OrbitGeneratorV2.GenerateOrbits(system, muStar);
        if (baseOrbits.Count == 0)
        {
            return Array.Empty<OrbitData>();
        }

        int count = baseOrbits.Count;
        double starRadius = ScaleModelV2.StarRadius(system.Star);
        double innerBoundary = ScaleModelV2.MinOrbitAu(system.Star);
        double minPerihelion = Math.Max(10.0 * starRadius, innerBoundary * 0.85);
        double minGapRatio = ComputeMinGapRatio(baseOrbits);
        double globalMaxEccentricity = Math.Clamp(0.45 * (minGapRatio - 1.0), 0.05, MaxEccentricity);

        var eccentricities = new double[count];
        var inclinations = new double[count];
        var nodes = new double[count];
        var periapsides = new double[count];
        var anomalies = new double[count];

        for (int i = 0; i < count; i++)
        {
            OrbitData baseOrbit = baseOrbits[i];
            ulong seed = SeedHelper.Combine(system.Seed, RealisticOrbitSeedTag, (ulong)i);
            var random = new DeterministicRandom(seed);
            double axis = baseOrbit.SemiMajorAxis;

            // Разные распределения для внутренних и внешних орбит: упакованные внутренние системы
            // обычно круглее, внешние допускают заметный эксцентриситет.
            double shape = axis < InnerOrbitLimitAu ? 1.5 : 0.85;
            double raw = globalMaxEccentricity * Math.Pow(random.NextDouble(), shape);
            double perihelionLimit = Math.Min(axis * 0.95, minPerihelion);
            double maxByPerihelion = 1.0 - (perihelionLimit / axis);
            eccentricities[i] = Math.Clamp(Math.Min(raw, maxByPerihelion), 0.0, MaxEccentricity);

            double maxInclination = axis < InnerOrbitLimitAu
                ? InnerMaxInclinationRadians
                : OuterMaxInclinationRadians;
            inclinations[i] = Math.Round(random.NextDouble(-maxInclination, maxInclination), 5);
            nodes[i] = Math.Round(random.NextDouble(0.0, Math.Tau), 5);
            periapsides[i] = Math.Round(random.NextDouble(0.0, Math.Tau), 5);
            anomalies[i] = Math.Round(random.NextDouble(0.0, Math.Tau), 5);
        }

        SeparateNeighbourOrbits(baseOrbits, eccentricities, minPerihelion);

        var orbits = new List<OrbitData>(count);
        for (int i = 0; i < count; i++)
        {
            OrbitData baseOrbit = baseOrbits[i];
            orbits.Add(new OrbitData(
                baseOrbit.BodyIndex,
                baseOrbit.SemiMajorAxis,
                Math.Round(eccentricities[i], 4),
                inclinations[i],
                nodes[i],
                periapsides[i],
                anomalies[i],
                baseOrbit.PeriodSeconds,
                SeedHelper.Combine(system.Seed, RealisticOrbitSeedTag, (ulong)i)));
        }

        return orbits;
    }

    /// <summary>Генерирует реалистичную орбиту одной планеты (через полную архитектуру системы).</summary>
    /// <param name="system">Данные звёздной системы.</param>
    /// <param name="planetIndex">Индекс планеты.</param>
    /// <param name="muStar">Гравитационный параметр звезды, AU³/с².</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если индекс вне диапазона или μ★ недопустим.</exception>
    public static OrbitData GenerateOrbit(StarSystemData system, int planetIndex, double muStar)
    {
        ArgumentNullException.ThrowIfNull(system);
        if (planetIndex < 0 || planetIndex >= system.PlanetCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(planetIndex),
                planetIndex,
                $"Индекс планеты должен быть в диапазоне 0–{system.PlanetCount - 1}.");
        }

        return GenerateOrbits(system, muStar)[planetIndex];
    }

    private static double ComputeMinGapRatio(IReadOnlyList<OrbitData> orbits)
    {
        double minimum = double.MaxValue;
        for (int i = 1; i < orbits.Count; i++)
        {
            double ratio = orbits[i].SemiMajorAxis / orbits[i - 1].SemiMajorAxis;
            if (ratio < minimum)
            {
                minimum = ratio;
            }
        }

        return minimum == double.MaxValue ? ScaleModelV2.MaxOrbitRatio : minimum;
    }

    private static void SeparateNeighbourOrbits(
        IReadOnlyList<OrbitData> baseOrbits,
        double[] eccentricities,
        double minPerihelion)
    {
        int count = baseOrbits.Count;
        for (int pass = 0; pass < 4; pass++)
        {
            bool adjusted = false;
            for (int i = 0; i < count; i++)
            {
                double axis = baseOrbits[i].SemiMajorAxis;
                double perihelion = axis * (1.0 - eccentricities[i]);
                if (perihelion < minPerihelion)
                {
                    eccentricities[i] = Math.Max(0.0, 1.0 - (minPerihelion / axis) - 1.0e-4);
                    adjusted = true;
                }

                if (i == 0)
                {
                    continue;
                }

                double innerAxis = baseOrbits[i - 1].SemiMajorAxis;
                double gap = axis - innerAxis;
                if (!(gap > 0.0))
                {
                    continue;
                }

                // a_i(1−e_i) > a_{i−1}(1+e_{i−1})  ⇔  a_i·e_i + a_{i−1}·e_{i−1} < gap.
                double load = (axis * eccentricities[i]) + (innerAxis * eccentricities[i - 1]);
                if (load >= gap)
                {
                    double scale = 0.90 * gap / load;
                    eccentricities[i] *= scale;
                    eccentricities[i - 1] *= scale;
                    adjusted = true;
                }
            }

            if (!adjusted)
            {
                break;
            }
        }

        for (int i = 0; i < count; i++)
        {
            eccentricities[i] = Math.Clamp(eccentricities[i], 0.0, MaxEccentricity);
        }
    }
}