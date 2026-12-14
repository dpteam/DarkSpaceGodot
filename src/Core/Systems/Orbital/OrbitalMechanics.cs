using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Systems.Orbital;

/// <summary>
/// Кеплерова орбитальная механика V2: положение и скорость тела на эллиптической орбите.
/// </summary>
/// <remarks>
/// <para>
/// Детерминирована и не зависит от Godot. Поддерживаются эллиптические орбиты <c>0 ≤ e &lt; 1</c>;
/// для <c>e ≥ 1</c> (парабола/гипербола) методы явно бросают <see cref="ArgumentOutOfRangeException"/>
/// (универсальные переменные/гиперболические орбиты в V2 не используются генератором).
/// </para>
/// <para>
/// Уравнение Кеплера <c>E − e·sinE = M</c> решается методом Галлея (кубическая сходимость):
/// стартер <c>M + e·sinM</c> при <c>e &lt; 0.8</c> и Данби <c>M + 0.85·e·sign(sinM)</c> при <c>e ≥ 0.8</c>;
/// не более 20 итераций; остановка при <c>|δ| ≤ 2e-15·(1 + |E|)</c> или <c>|f(E)| ≤ 1e-14</c>.
/// Никакого молчаливого ограничения эксцентриситета.
/// </para>
/// <para>
/// Поворот из перифокальной плоскости в инерциальную: <c>R = Rz(Ω)·Rx(i)·Rz(ω)</c> (активные
/// повороты против часовой стрелки, сначала <c>Rz(ω)</c>, затем <c>Rx(i)</c>, затем <c>Rz(Ω)</c>).
/// </para>
/// </remarks>
public static class OrbitalMechanics
{
    private const int MaxKeplerIterations = 20;
    private const double TwoPi = Math.Tau;

    /// <summary>
    /// Возвращает положение тела на орбите в заданный момент времени.
    /// </summary>
    /// <param name="orbit">Кеплеровы элементы орбиты.</param>
    /// <param name="timeSeconds">Время с начала отсчёта, в секундах.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="orbit"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если время не конечно или <c>e ≥ 1</c>.</exception>
    /// <exception cref="ArgumentException">Если элементы орбиты некорректны.</exception>
    public static Vector3D PositionAt(OrbitData orbit, double timeSeconds)
    {
        ArgumentNullException.ThrowIfNull(orbit);
        ValidateOrbit(orbit, timeSeconds);

        double meanAnomaly = Wrap(orbit.MeanAnomalyAtEpoch + (TwoPi * timeSeconds / orbit.PeriodSeconds));
        double eccentricAnomaly = SolveKepler(meanAnomaly, orbit.Eccentricity);

        double cosE = Math.Cos(eccentricAnomaly);
        double sinE = Math.Sin(eccentricAnomaly);
        double x = orbit.SemiMajorAxis * (cosE - orbit.Eccentricity);
        double y = orbit.SemiMajorAxis * Math.Sqrt(1.0 - (orbit.Eccentricity * orbit.Eccentricity)) * sinE;
        return RotateToEcliptic(new Vector3D(x, y, 0.0), orbit);
    }

    /// <summary>
    /// Возвращает скорость тела на орбите в заданный момент времени (в инерциальной системе).
    /// </summary>
    /// <remarks>
    /// Среднее движение берётся из сохранённого периода <c>n = 2π/T</c>, что согласовано с
    /// <see cref="PositionAt"/> (период хранится без округления). В перифокальной плоскости:
    /// <c>vx = −a·n·sinE/(1 − e·cosE)</c>, <c>vy = a·n·√(1−e²)·cosE/(1 − e·cosE)</c>.
    /// </remarks>
    /// <param name="orbit">Кеплеровы элементы орбиты.</param>
    /// <param name="timeSeconds">Время с начала отсчёта, в секундах.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="orbit"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если время не конечно или <c>e ≥ 1</c>.</exception>
    /// <exception cref="ArgumentException">Если элементы орбиты некорректны.</exception>
    public static Vector3D VelocityAt(OrbitData orbit, double timeSeconds)
    {
        ArgumentNullException.ThrowIfNull(orbit);
        ValidateOrbit(orbit, timeSeconds);

        double meanAnomaly = Wrap(orbit.MeanAnomalyAtEpoch + (TwoPi * timeSeconds / orbit.PeriodSeconds));
        double eccentricAnomaly = SolveKepler(meanAnomaly, orbit.Eccentricity);

        double cosE = Math.Cos(eccentricAnomaly);
        double sinE = Math.Sin(eccentricAnomaly);
        double e = orbit.Eccentricity;
        double n = TwoPi / orbit.PeriodSeconds;
        double denominator = 1.0 - (e * cosE);
        double scale = orbit.SemiMajorAxis * n / denominator;
        double vx = -scale * sinE;
        double vy = scale * Math.Sqrt(1.0 - (e * e)) * cosE;
        return RotateToEcliptic(new Vector3D(vx, vy, 0.0), orbit);
    }

    /// <summary>
    /// Возвращает положение и скорость тела за один вызов решателя Кеплера.
    /// </summary>
    /// <param name="orbit">Кеплеровы элементы орбиты.</param>
    /// <param name="timeSeconds">Время с начала отсчёта, в секундах.</param>
    public static (Vector3D Position, Vector3D Velocity) StateAt(OrbitData orbit, double timeSeconds)
    {
        ArgumentNullException.ThrowIfNull(orbit);
        ValidateOrbit(orbit, timeSeconds);

        double meanAnomaly = Wrap(orbit.MeanAnomalyAtEpoch + (TwoPi * timeSeconds / orbit.PeriodSeconds));
        double eccentricAnomaly = SolveKepler(meanAnomaly, orbit.Eccentricity);

        double cosE = Math.Cos(eccentricAnomaly);
        double sinE = Math.Sin(eccentricAnomaly);
        double e = orbit.Eccentricity;
        double sqrtOneMinusE2 = Math.Sqrt(1.0 - (e * e));
        double x = orbit.SemiMajorAxis * (cosE - e);
        double y = orbit.SemiMajorAxis * sqrtOneMinusE2 * sinE;
        double n = TwoPi / orbit.PeriodSeconds;
        double scale = orbit.SemiMajorAxis * n / (1.0 - (e * cosE));
        double vx = -scale * sinE;
        double vy = scale * sqrtOneMinusE2 * cosE;

        return (RotateToEcliptic(new Vector3D(x, y, 0.0), orbit), RotateToEcliptic(new Vector3D(vx, vy, 0.0), orbit));
    }

    /// <summary>
    /// Возвращает расстояние от фокуса (звезды) в заданный момент времени.
    /// </summary>
    /// <param name="orbit">Кеплеровы элементы орбиты.</param>
    /// <param name="timeSeconds">Время с начала отсчёта, в секундах.</param>
    public static double RadiusAt(OrbitData orbit, double timeSeconds)
    {
        ArgumentNullException.ThrowIfNull(orbit);
        ValidateOrbit(orbit, timeSeconds);
        double meanAnomaly = Wrap(orbit.MeanAnomalyAtEpoch + (TwoPi * timeSeconds / orbit.PeriodSeconds));
        double eccentricAnomaly = SolveKepler(meanAnomaly, orbit.Eccentricity);
        return orbit.SemiMajorAxis * (1.0 - (orbit.Eccentricity * Math.Cos(eccentricAnomaly)));
    }

    /// <summary>
    /// Решает уравнение Кеплера E − e·sinE = M методом Галлея с ограничением 20 итераций.
    /// </summary>
    /// <param name="meanAnomaly">Средняя аномалия M, в радианах.</param>
    /// <param name="eccentricity">Эксцентриситет e в диапазоне [0, 1).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если M не конечно, e вне [0, 1) или не конечно.</exception>
    public static double SolveKepler(double meanAnomaly, double eccentricity)
    {
        if (!double.IsFinite(meanAnomaly))
        {
            throw new ArgumentOutOfRangeException(nameof(meanAnomaly), meanAnomaly, "Средняя аномалия должна быть конечной.");
        }

        if (!double.IsFinite(eccentricity) || eccentricity < 0.0 || eccentricity >= 1.0)
        {
            throw new ArgumentOutOfRangeException(nameof(eccentricity), eccentricity, "Эксцентриситет должен быть в диапазоне [0, 1).");
        }

        double m = WrapSigned(meanAnomaly);
        if (eccentricity == 0.0 || m == 0.0)
        {
            return m;
        }

        // Стартер: для умеренных e — M + e·sinM; для e ≥ 0.8 — приближение Данби.
        double eccAnomaly = eccentricity < 0.8
            ? m + (eccentricity * Math.Sin(m))
            : m + (0.85 * eccentricity * Math.Sign(Math.Sin(m)));

        for (int i = 0; i < MaxKeplerIterations; i++)
        {
            double sinE = Math.Sin(eccAnomaly);
            double cosE = Math.Cos(eccAnomaly);
            double f = eccAnomaly - (eccentricity * sinE) - m;
            double fPrime = 1.0 - (eccentricity * cosE);
            if (Math.Abs(f) <= 1e-14)
            {
                break;
            }

            // Галлей: δ = −f / (f' − f·f''/(2·f')), f'' = e·sinE.
            double fSecond = eccentricity * sinE;
            double halleyDenominator = fPrime - (f * fSecond / (2.0 * fPrime));
            double delta = halleyDenominator != 0.0 ? -f / halleyDenominator : -f / fPrime;
            eccAnomaly += delta;

            if (Math.Abs(delta) <= 2e-15 * (1.0 + Math.Abs(eccAnomaly)))
            {
                break;
            }
        }

        return eccAnomaly;
    }

    private static void ValidateOrbit(OrbitData orbit, double timeSeconds)
    {
        if (!double.IsFinite(timeSeconds))
        {
            throw new ArgumentOutOfRangeException(nameof(timeSeconds), timeSeconds, "Время должно быть конечным.");
        }

        if (!double.IsFinite(orbit.PeriodSeconds) || orbit.PeriodSeconds <= 0.0)
        {
            throw new ArgumentException("Период орбиты должен быть положительным и конечным.", nameof(orbit));
        }

        if (!double.IsFinite(orbit.SemiMajorAxis) || orbit.SemiMajorAxis <= 0.0)
        {
            throw new ArgumentException("Большая полуось должна быть положительной и конечной.", nameof(orbit));
        }

        if (!double.IsFinite(orbit.Eccentricity) || orbit.Eccentricity < 0.0 || orbit.Eccentricity >= 1.0)
        {
            throw new ArgumentException("Эксцентриситет орбиты должен быть в диапазоне [0, 1).", nameof(orbit));
        }
    }

    private static Vector3D RotateToEcliptic(Vector3D inPlane, OrbitData orbit)
    {
        // Поворот: сначала ω вокруг Z (в плоскости), затем i вокруг X, затем Ω вокруг Z.
        double cw = Math.Cos(orbit.ArgumentOfPeriapsis);
        double sw = Math.Sin(orbit.ArgumentOfPeriapsis);
        double ci = Math.Cos(orbit.Inclination);
        double si = Math.Sin(orbit.Inclination);
        double cn = Math.Cos(orbit.LongitudeOfAscendingNode);
        double sn = Math.Sin(orbit.LongitudeOfAscendingNode);

        // Rz(ω)
        double x1 = (inPlane.X * cw) - (inPlane.Y * sw);
        double y1 = (inPlane.X * sw) + (inPlane.Y * cw);
        double z1 = inPlane.Z;

        // Rx(i)
        double x2 = x1;
        double y2 = (y1 * ci) - (z1 * si);
        double z2 = (y1 * si) + (z1 * ci);

        // Rz(Ω)
        double x3 = (x2 * cn) - (y2 * sn);
        double y3 = (x2 * sn) + (y2 * cn);
        double z3 = z2;

        return new Vector3D(x3, y3, z3);
    }

    private static double Wrap(double angle)
    {
        double wrapped = angle % TwoPi;
        if (wrapped < 0)
        {
            wrapped += TwoPi;
        }

        return wrapped;
    }

    private static double WrapSigned(double angle)
    {
        double wrapped = Wrap(angle);
        return wrapped > Math.PI ? wrapped - TwoPi : wrapped;
    }
}
