using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Systems.Orbital;

/// <summary>
/// Процедурный генератор орбит планет V2: реалистичная архитектура в AU (0.3–40 AU) по сиду системы.
/// </summary>
/// <remarks>
/// <para>
/// Детерминирован: зависит только от сида системы, спектрального класса звезды, числа планет и μ★.
/// Никаких <see cref="System.Random"/>, <c>DateTime</c> и обращений к рендеру.
/// </para>
/// <para>
/// Алгоритм (сид <c>SeedHelper.Combine(system.Seed, "orbit-arch-v2")</c>):
/// 1) внутренняя граница <c>a_min = max(10·R★, 0.01, 0.45·√(M★/M☉))</c> AU (Меркурий-подобная зона
///    у G-звезды — 0.45…0.61 AU; у O-звезды — 2.0…2.7 AU, чтобы не быть внутри звезды);
/// 2) <c>a_0 = a_min · U(1.0, 1.35)</c>, шаги <c>r_i = U(1.25, 2.1)</c>;
/// 3) если сумма логарифмов шагов выводит за <see cref="MaxSemiMajorAxis"/> (40 AU), логарифмы
///    отношений сжимаются к <c>ln(1.25)</c>: <c>l_i' = l_min + (l_i − l_min)·s</c> с
///    <c>s = (ln(a_max/a_0) − n·l_min)/(Σl_i − n·l_min)</c>; внутренняя граница не сдвигается,
///    а отношение любых соседних орбит остаётся ≥ 1.25;
/// 4) большие полуоси округляются до 6 знаков, затем <c>T = 2π√(a³/μ★)</c> (без округления
///    периода, чтобы <c>T²/a³ = 4π²/μ★</c> выполнялось до машинной точности);
/// 5) <c>e = Round(U(0, a &lt; 1.5 ? 0.12 : 0.20), 4)</c> (все e ∈ [0, 0.2], ближние орбиты круглее);
///    <c>i = Round(U(−0.06, 0.06), 4)</c> (≈ ±3.4°); Ω, ω, M0 = Round(U(0, 2π), 4).
/// </para>
/// <para>
/// Отличия от эскиза <c>docs/physics-fix-scale-landing.md</c> §2.6 (в пользу физической корректности):
/// эскиз не масштабирует шаги, а умножает все a_i на a_max/a_{n−1}, что при больших шагах опускает
/// внутреннюю планету ниже a_min (вплоть до звезды); здесь шаги масштабируются в логарифме, а a_0
/// остаётся ≥ a_min. Внешняя граница — 40 AU (диапазон 0.3–40 AU), эксцентриситет ограничен 0.2.
/// </para>
/// </remarks>
public static class OrbitGeneratorV2
{
    /// <summary>Тег сида архитектуры орбит V2.</summary>
    public const string ArchitectureSeedTag = "orbit-arch-v2";

    /// <summary>Тег сида отдельной орбиты V2 (поле <see cref="OrbitData.Seed"/>).</summary>
    public const string OrbitSeedTag = "orbit-v2";

    /// <summary>Максимальная большая полуось орбиты, AU (край системы).</summary>
    public const double MaxSemiMajorAxis = ScaleModelV2.MaxOrbit;

    /// <summary>Минимальное отношение соседних больших полуосей.</summary>
    public const double MinOrbitRatio = ScaleModelV2.MinOrbitRatio;

    /// <summary>Максимальное отношение соседних больших полуосей до масштабирования.</summary>
    public const double MaxOrbitRatio = ScaleModelV2.MaxOrbitRatio;

    /// <summary>Гравитационный параметр по умолчанию (μ☉) для вызовов без явной звезды.</summary>
    public const double DefaultGravitationalParameter = ScaleModelV2.MuSun;

    /// <summary>Генерирует орбиты для всех планет системы.</summary>
    /// <param name="system">Данные звёздной системы.</param>
    /// <param name="muStar">Гравитационный параметр звезды μ★, AU³/с².</param>
    /// <returns>Список орбит, по одной на каждую планету, в порядке возрастания полуоси.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="system"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если <paramref name="muStar"/> не положителен или не конечен.</exception>
    public static IReadOnlyList<OrbitData> GenerateOrbits(StarSystemData system, double muStar)
    {
        ArgumentNullException.ThrowIfNull(system);
        if (!double.IsFinite(muStar) || muStar <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(muStar), muStar, "Гравитационный параметр звезды должен быть положительным и конечным.");
        }

        int count = system.PlanetCount;
        var orbits = new List<OrbitData>(count);
        if (count <= 0)
        {
            return orbits;
        }

        var random = new DeterministicRandom(SeedHelper.Combine(system.Seed, ArchitectureSeedTag));

        // 1) Внутренняя граница и стартовая полуось.
        double minAxis = ScaleModelV2.MinOrbitAu(system.Star);
        double feasibleStart = MaxSemiMajorAxis / Math.Pow(MinOrbitRatio, count - 1);
        double startAxis = Math.Min(minAxis, feasibleStart);
        if (feasibleStart > minAxis)
        {
            startAxis = Math.Min(minAxis * random.NextDouble(1.0, 1.35), feasibleStart);
        }

        // 2) Шаги между соседними орбитами (логарифмы отношений).
        int gapCount = Math.Max(0, count - 1);
        double[] logRatios = new double[gapCount];
        double logSum = 0.0;
        for (int i = 0; i < gapCount; i++)
        {
            logRatios[i] = Math.Log(random.NextDouble(MinOrbitRatio, MaxOrbitRatio));
            logSum += logRatios[i];
        }

        // 3) Если сумма логарифмов выводит за MaxSemiMajorAxis, сжимаем логарифмы к нижней границе
        // ln(MinOrbitRatio): l_i' = l_min + (l_i − l_min)·s, s = (budget − n·l_min)/(sum − n·l_min).
        // Это сохраняет a_0, строго монотонные орбиты, верхнюю границу и отношение ≥ 1.25 для каждой пары.
        if (gapCount > 0 && logSum > 0.0)
        {
            double logMin = Math.Log(MinOrbitRatio);
            double logBudget = Math.Log(MaxSemiMajorAxis / startAxis);
            if (logSum > logBudget)
            {
                double minimumSum = gapCount * logMin;
                double shrink = logSum > minimumSum
                    ? Math.Clamp((logBudget - minimumSum) / (logSum - minimumSum), 0.0, 1.0)
                    : 0.0;
                for (int i = 0; i < gapCount; i++)
                {
                    logRatios[i] = logMin + ((logRatios[i] - logMin) * shrink);
                }
            }
        }

        double[] ratios = new double[gapCount];
        for (int i = 0; i < gapCount; i++)
        {
            ratios[i] = Math.Exp(logRatios[i]);
        }

        // 4) Полуоси и периоды (период считается от уже округлённой полуоси).
        double[] axes = new double[count];
        double raw = startAxis;
        for (int i = 0; i < count; i++)
        {
            if (i > 0)
            {
                raw *= ratios[i - 1];
            }

            double rounded = Math.Round(Math.Min(raw, MaxSemiMajorAxis), 6);
            if (i > 0 && rounded <= axes[i - 1])
            {
                rounded = Math.Round(axes[i - 1] + 1e-6, 6);
            }

            axes[i] = rounded;
        }

        // 5) Элементы орбит.
        for (int i = 0; i < count; i++)
        {
            double semiMajorAxis = axes[i];
            double eccentricity = Math.Round(random.NextDouble(0.0, semiMajorAxis < 1.5 ? 0.12 : 0.20), 4);
            double inclination = Math.Round(random.NextDouble(-0.06, 0.06), 4);
            double node = Math.Round(random.NextDouble(0.0, Math.Tau), 4);
            double periapsis = Math.Round(random.NextDouble(0.0, Math.Tau), 4);
            double meanAnomaly = Math.Round(random.NextDouble(0.0, Math.Tau), 4);
            double period = Astro.OrbitalPeriod(muStar, semiMajorAxis);

            orbits.Add(new OrbitData(
                i,
                semiMajorAxis,
                eccentricity,
                inclination,
                node,
                periapsis,
                meanAnomaly,
                period,
                SeedHelper.Combine(system.Seed, OrbitSeedTag, (ulong)i)));
        }

        return orbits;
    }

    /// <summary>Генерирует орбиту одной планеты (детерминированно, через полную архитектуру системы).</summary>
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

    /// <summary>Период обращения по третьему закону Кеплера: T = 2π·√(a³/μ★).</summary>
    /// <param name="semiMajorAxis">Большая полуось, AU.</param>
    /// <param name="muStar">Гравитационный параметр звезды, AU³/с².</param>
    public static double ComputePeriod(double semiMajorAxis, double muStar)
        => Astro.OrbitalPeriod(muStar, semiMajorAxis);
}
