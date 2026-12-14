using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.Systems.Planets;

/// <summary>
/// Детерминированный рельеф сферической поверхности планеты (value-noise + ridged, без тригонометрии).
/// </summary>
/// <remarks>
/// <para>
/// Высота зависит только от <see cref="PlanetData.Seed"/> и единичного направления от центра планеты.
/// Реализация использует целочисленный хеш решётки и трилинейную интерполяцию с 4 октавами шума:
/// две гладкие октавы value-noise и две ridged-октавы (гребни гор). Никаких <see cref="System.Random"/>,
/// <c>DateTime</c>, <c>Math.Sin/Cos</c> — результат воспроизводим на любой платформе.
/// </para>
/// <para>
/// Диапазон высот — 0…0.35 км (0…350 м над опорной сферой радиуса R). Это визуально-физическая
/// шероховатость посадочной площадки (не сравнима с радиусом планеты 3389–71 492 км).
/// </para>
/// </remarks>
public static class PlanetTerrain
{
    /// <summary>Максимальная высота рельефа над опорной сферой, км.</summary>
    public const double MaxElevationKm = 0.35;

    /// <summary>Количество октав шума.</summary>
    public const int Octaves = 4;

    /// <summary>Высота поверхности в долях [0, 1] по направлению от центра планеты.</summary>
    /// <param name="planet">Данные планеты (используется сид).</param>
    /// <param name="unitDirection">Направление от центра планеты (нормализуется внутри).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    public static double Elevation01(PlanetData planet, Vector3D unitDirection)
    {
        ArgumentNullException.ThrowIfNull(planet);
        double length = unitDirection.Length;
        if (!(length > 1e-12))
        {
            return 0.0;
        }

        Vector3D dir = unitDirection * (1.0 / length);

        // Гладкая основа: 2 октавы value-noise + 2 ridged-октавы (гребни).
        double smoothSum = 0.0;
        double smoothWeight = 0.0;
        double amplitude = 0.5;
        double frequency = 2.6;
        for (int octave = 0; octave < Octaves; octave++)
        {
            double sample = ValueNoise(dir * frequency, planet.Seed, (uint)octave);
            if (octave < 2)
            {
                smoothSum += sample * amplitude;
                smoothWeight += amplitude;
            }
            else
            {
                double ridge = 1.0 - Math.Abs((2.0 * sample) - 1.0);
                smoothSum += ridge * amplitude * 0.5;
                smoothWeight += amplitude * 0.5;
            }

            amplitude *= 0.5;
            frequency *= 2.13;
        }

        double mixed = smoothWeight > 0.0 ? smoothSum / smoothWeight : 0.0;

        // Дополнительный ridged-хребет для контраста горных районов.
        double ridgeMain = 1.0 - Math.Abs((2.0 * ValueNoise(dir * 6.3, planet.Seed ^ 0xA5A5A5A5A5A5A5A5UL, 11)) - 1.0);
        double ridgeFine = 1.0 - Math.Abs((2.0 * ValueNoise(dir * 13.7, planet.Seed ^ 0x5A5A5A5A5A5A5A5AUL, 13)) - 1.0);
        double elevation = (0.72 * mixed) + (0.20 * ridgeMain) + (0.08 * ridgeFine);
        return Math.Clamp(elevation, 0.0, 1.0);
    }

    /// <summary>Высота рельефа над опорной сферой в километрах: Elevation01 · 0.35 км.</summary>
    /// <param name="planet">Данные планеты.</param>
    /// <param name="unitDirection">Направление от центра планеты.</param>
    public static double ElevationKm(PlanetData planet, Vector3D unitDirection)
        => Elevation01(planet, unitDirection) * MaxElevationKm;

    /// <summary>Высота рельефа над опорной сферой в AU.</summary>
    /// <param name="planet">Данные планеты.</param>
    /// <param name="unitDirection">Направление от центра планеты.</param>
    public static double HeightAu(PlanetData planet, Vector3D unitDirection)
        => ElevationKm(planet, unitDirection) / ScaleModelV2.AuKm;

    /// <summary>Радиус поверхности планеты в направлении <paramref name="unitDirection"/> (R + рельеф), AU.</summary>
    /// <param name="bodyRadiusAu">Опорный радиус планеты R, AU.</param>
    /// <param name="planet">Данные планеты.</param>
    /// <param name="unitDirection">Направление от центра планеты.</param>
    public static double SurfaceRadiusAu(double bodyRadiusAu, PlanetData planet, Vector3D unitDirection)
        => bodyRadiusAu + HeightAu(planet, unitDirection);

    private static double ValueNoise(Vector3D p, ulong seed, uint octave)
    {
        int x0 = (int)Math.Floor(p.X);
        int y0 = (int)Math.Floor(p.Y);
        int z0 = (int)Math.Floor(p.Z);
        double fx = p.X - x0;
        double fy = p.Y - y0;
        double fz = p.Z - z0;
        double ux = fx * fx * (3.0 - (2.0 * fx));
        double uy = fy * fy * (3.0 - (2.0 * fy));
        double uz = fz * fz * (3.0 - (2.0 * fz));

        double c000 = Lattice(x0, y0, z0, seed, octave);
        double c100 = Lattice(x0 + 1, y0, z0, seed, octave);
        double c010 = Lattice(x0, y0 + 1, z0, seed, octave);
        double c110 = Lattice(x0 + 1, y0 + 1, z0, seed, octave);
        double c001 = Lattice(x0, y0, z0 + 1, seed, octave);
        double c101 = Lattice(x0 + 1, y0, z0 + 1, seed, octave);
        double c011 = Lattice(x0, y0 + 1, z0 + 1, seed, octave);
        double c111 = Lattice(x0 + 1, y0 + 1, z0 + 1, seed, octave);

        double x00 = Lerp(c000, c100, ux);
        double x10 = Lerp(c010, c110, ux);
        double x01 = Lerp(c001, c101, ux);
        double x11 = Lerp(c011, c111, ux);
        double y0Value = Lerp(x00, x10, uy);
        double y1Value = Lerp(x01, x11, uy);
        return Lerp(y0Value, y1Value, uz);
    }

    private static double Lattice(int x, int y, int z, ulong seed, uint octave)
    {
        unchecked
        {
            ulong h = seed ^ 0x9E3779B97F4A7C15UL;
            h ^= (ulong)(uint)x * 0xBF58476D1CE4E5B9UL;
            h = (h << 13) | (h >> 51);
            h ^= (ulong)(uint)y * 0x94D049BB133111EBUL;
            h = (h << 17) | (h >> 47);
            h ^= (ulong)(uint)z * 0xD6E8FEB86659FD93UL;
            h ^= (ulong)octave * 0xA0761D6478BD642FUL;
            h ^= h >> 30;
            h *= 0xBF58476D1CE4E5B9UL;
            h ^= h >> 27;
            h *= 0x94D049BB133111EBUL;
            h ^= h >> 31;
            return (h >> 11) * (1.0 / 9007199254740992.0);
        }
    }

    private static double Lerp(double a, double b, double t) => a + ((b - a) * t);
}
