using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Gameplay.World;

/// <summary>
/// Детерминированные математические помощники бесшовной сцены: сглаживания, интерполяция
/// направлений и локальный шум рельефа по целочисленному хешу решётки.
/// </summary>
/// <remarks>
/// Не использует <see cref="System.Random"/>, <c>DateTime</c> и тригонометрию внутри шума;
/// все результаты воспроизводимы по сиду планеты на любой платформе.
/// </remarks>
public static class SeamlessDeterministic
{
    /// <summary>Ограничивает значение отрезком [0, 1].</summary>
    /// <param name="value">Исходное значение.</param>
    public static double Clamp01(double value) => value <= 0.0 ? 0.0 : value >= 1.0 ? 1.0 : value;

    /// <summary>Линейная интерполяция.</summary>
    /// <param name="a">Значение при <paramref name="t"/> = 0.</param>
    /// <param name="b">Значение при <paramref name="t"/> = 1.</param>
    /// <param name="t">Доля смещения.</param>
    public static double Lerp(double a, double b, double t) => a + ((b - a) * t);

    /// <summary>Кубическое сглаживание smoothstep; при обратных краях возвращает ступеньку.</summary>
    /// <param name="edge0">Нижний край.</param>
    /// <param name="edge1">Верхний край.</param>
    /// <param name="value">Значение.</param>
    public static double SmoothStep(double edge0, double edge1, double value)
    {
        if (edge1 <= edge0)
        {
            return value >= edge0 ? 1.0 : 0.0;
        }

        double t = Clamp01((value - edge0) / (edge1 - edge0));
        return t * t * (3.0 - (2.0 * t));
    }

    /// <summary>Интерполирует два единичных направления по кратчайшей дуге (через normalized lerp).</summary>
    /// <param name="from">Начальное направление.</param>
    /// <param name="to">Конечное направление.</param>
    /// <param name="t">Доля [0, 1].</param>
    public static Vector3D SlerpDirection(Vector3D from, Vector3D to, double t)
    {
        Vector3D a = from.Normalized();
        Vector3D b = to.Normalized();
        if (a.Length <= 0.0)
        {
            return b;
        }

        if (b.Length <= 0.0)
        {
            return a;
        }

        Vector3D mixed = a * (1.0 - t) + b * t;
        if (mixed.Length > 1e-6)
        {
            return mixed.Normalized();
        }

        Vector3D fallback = Math.Abs(a.Y) < 0.9 ? new Vector3D(0.0, 1.0, 0.0) : new Vector3D(1.0, 0.0, 0.0);
        return Vector3D.Cross(a, fallback).Normalized();
    }

    /// <summary>Строит ортонормированный базис (восток, север) в касательной плоскости к направлению.</summary>
    /// <param name="up">Радиальное направление (единичное).</param>
    /// <param name="east">Касательный вектор «восток».</param>
    /// <param name="north">Касательный вектор «север» = up × east.</param>
    public static void TangentBasis(Vector3D up, out Vector3D east, out Vector3D north)
    {
        Vector3D u = up.Normalized();
        if (u.Length <= 0.0)
        {
            u = new Vector3D(0.0, 0.0, 1.0);
        }

        Vector3D hint = Math.Abs(u.Y) < 0.92 ? new Vector3D(0.0, 1.0, 0.0) : new Vector3D(1.0, 0.0, 0.0);
        east = Vector3D.Cross(hint, u).Normalized();
        if (east.Length <= 0.0)
        {
            east = new Vector3D(1.0, 0.0, 0.0);
        }

        north = Vector3D.Cross(u, east).Normalized();
    }

    /// <summary>
    /// Локальная детализация рельефа 0..1 по направлению от центра планеты: три октавы
    /// value-noise (длина волны ~22, 10 и 5 км) плюс ridged-гребни.
    /// </summary>
    /// <param name="planetSeed">Сид планеты (<see cref="PlanetData.Seed"/>).</param>
    /// <param name="radiusKm">Радиус планеты в км (задаёт масштаб длины волны).</param>
    /// <param name="unitDirection">Направление от центра планеты.</param>
    /// <returns>Значение в диапазоне [0, 1]; детерминировано по сиду и направлению.</returns>
    public static double LocalDetail01(ulong planetSeed, double radiusKm, Vector3D unitDirection)
    {
        Vector3D dir = unitDirection.Normalized();
        if (dir.Length <= 0.0)
        {
            dir = new Vector3D(0.0, 0.0, 1.0);
        }

        double frequency = Math.Max(1.0, radiusKm / 22.0);
        double smooth = 0.0;
        double smoothWeight = 0.0;
        double ridged = 0.0;
        double ridgeWeight = 0.0;
        double amplitude = 0.5;
        for (int octave = 0; octave < 3; octave++)
        {
            double sample = ValueNoise3(dir * frequency, planetSeed ^ 0x51EED5EED1234567UL, (uint)(octave + 3));
            if (octave == 0)
            {
                smooth += sample * amplitude;
                smoothWeight += amplitude;
            }
            else
            {
                double ridge = 1.0 - Math.Abs((2.0 * sample) - 1.0);
                ridged += ridge * amplitude;
                ridgeWeight += amplitude;
                smooth += sample * amplitude * 0.35;
                smoothWeight += amplitude * 0.35;
            }

            amplitude *= 0.5;
            frequency *= 2.13;
        }

        double a = smoothWeight > 0.0 ? smooth / smoothWeight : 0.0;
        double b = ridgeWeight > 0.0 ? ridged / ridgeWeight : 0.0;
        return Clamp01((a * 0.58) + (b * 0.42));
    }

    /// <summary>Трилинейный value-noise по целочисленной решётке (квинтика), результат [0, 1].</summary>
    /// <param name="p">Точка в пространстве решётки.</param>
    /// <param name="seed">Сид.</param>
    /// <param name="octave">Номер октавы (соль).</param>
    public static double ValueNoise3(Vector3D p, ulong seed, uint octave)
    {
        int x0 = (int)Math.Floor(p.X);
        int y0 = (int)Math.Floor(p.Y);
        int z0 = (int)Math.Floor(p.Z);
        double fx = p.X - x0;
        double fy = p.Y - y0;
        double fz = p.Z - z0;
        double ux = fx * fx * fx * (fx * ((fx * 6.0) - 15.0) + 10.0);
        double uy = fy * fy * fy * (fy * ((fy * 6.0) - 15.0) + 10.0);
        double uz = fz * fz * fz * (fz * ((fz * 6.0) - 15.0) + 10.0);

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
            ulong h = seed ^ 0xD1B54A32D192ED03UL;
            h ^= (ulong)(uint)x * 0x9E3779B97F4A7C15UL;
            h = (h << 13) | (h >> 51);
            h ^= (ulong)(uint)y * 0xC2B2AE3D27D4EB4FUL;
            h = (h << 17) | (h >> 47);
            h ^= (ulong)(uint)z * 0x165667B19E3779F9UL;
            h ^= (ulong)octave * 0x27D4EB2F165667C5UL;
            h ^= h >> 30;
            h *= 0xBF58476D1CE4E5B9UL;
            h ^= h >> 27;
            h *= 0x94D049BB133111EBUL;
            h ^= h >> 31;
            return (h >> 11) * (1.0 / 9007199254740992.0);
        }
    }
}
