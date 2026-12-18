using System;

namespace DarkSpace.Core.Unique;

/// <summary>
/// Чистая физика гиперболического пролёта (gravity assist) для слингшота.
/// </summary>
/// <remarks>
/// <para>Используются только законы Ньютона и сохранение энергии в системе тела:</para>
/// <list type="bullet">
/// <item><description>эксцентриситет e = 1 + r_p·v_∞²/μ (для незахваченной гиперболы e ≥ 1);</description></item>
/// <item><description>угол поворота δ = 2·asin(1/e);</description></item>
/// <item><description>скорость в системе звезды |v| = √(v_b² + v_∞² + 2·v_b·v_∞·cos α),
/// где α — угол между v_∞ и v_b;</description></item>
/// <item><description>после пролёта α → α + δ·sign, при этом модуль относительной скорости |v_∞|
/// сохраняется.</description></item>
/// </list>
/// <para>Все методы детерминированы, не используют ГПСЧ и не зависят от времени.</para>
/// </remarks>
public static class GravitySlingshotPhysics
{
    /// <summary>Радианы в градусах.</summary>
    public const double DegreesPerRadian = 180.0 / Math.PI;

    /// <summary>Минимальная скорость на бесконечности, км/с (защита от деления на ноль).</summary>
    public const double MinInfinitySpeedKmS = 0.05;

    /// <summary>Порог нагрева, выше которого корпус разрушается.</summary>
    public const double HullHeatLimit = 1.0;

    /// <summary>Порог нагрева, с которого появляется предупреждение о риске ожога.</summary>
    public const double HeatWarningLimit = 0.75;

    /// <summary>Кламп скорости на бесконечности в [<see cref="MinInfinitySpeedKmS"/>; 500] км/с; NaN → минимум.</summary>
    /// <param name="vInf">Скорость на бесконечности, км/с.</param>
    public static double ClampInfinitySpeed(double vInf)
    {
        if (double.IsNaN(vInf))
        {
            return MinInfinitySpeedKmS;
        }

        return Math.Clamp(vInf, MinInfinitySpeedKmS, 500.0);
    }

    /// <summary>
    /// Эксцентриситет гиперболической орбиты e = 1 + r_p·v_∞²/μ.
    /// </summary>
    /// <param name="periapsisRadiusKm">Радиус перицентра от центра тела, км (> 0).</param>
    /// <param name="vInf">Скорость на бесконечности, км/с.</param>
    /// <param name="mu">Гравитационный параметр μ, км³/с² (> 0).</param>
    /// <exception cref="ArgumentOutOfRangeException">Некорректные r_p, μ или скорость.</exception>
    public static double Eccentricity(double periapsisRadiusKm, double vInf, double mu)
    {
        ValidateBody(mu);
        ValidateRadius(periapsisRadiusKm);
        double speed = ValidateSpeed(vInf);
        return 1.0 + (periapsisRadiusKm * speed * speed) / mu;
    }

    /// <summary>
    /// Угол поворота вектора скорости δ = 2·asin(1/e) в радианах [0; π].
    /// </summary>
    /// <param name="periapsisRadiusKm">Радиус перицентра, км (> 0).</param>
    /// <param name="vInf">Скорость на бесконечности, км/с.</param>
    /// <param name="mu">Гравитационный параметр μ, км³/с² (> 0).</param>
    /// <exception cref="ArgumentOutOfRangeException">Некорректные параметры.</exception>
    public static double TurnAngleRadians(double periapsisRadiusKm, double vInf, double mu)
    {
        double eccentricity = Eccentricity(periapsisRadiusKm, vInf, mu);
        return 2.0 * Math.Asin(Math.Clamp(1.0 / eccentricity, -1.0, 1.0));
    }

    /// <summary>
    /// Модуль скорости в системе звезды до пролёта: √(v_b² + v_∞² + 2·v_b·v_∞·cos α).
    /// </summary>
    /// <param name="vInf">Скорость на бесконечности относительно тела, км/с.</param>
    /// <param name="bodySpeed">Скорость тела, км/с (≥ 0).</param>
    /// <param name="approachAngleRad">Угол α между v_∞ и скоростью тела, радианы.</param>
    /// <exception cref="ArgumentOutOfRangeException">Отрицательная скорость тела или нечисловые параметры.</exception>
    public static double RelativeSpeed(double vInf, double bodySpeed, double approachAngleRad)
    {
        double speed = ValidateSpeed(vInf);
        double body = ValidateBodySpeed(bodySpeed);
        double cos = FiniteCos(approachAngleRad);
        double squared = (body * body) + (speed * speed) + (2.0 * body * speed * cos);
        return Math.Sqrt(Math.Max(0.0, squared));
    }

    /// <summary>
    /// Модуль скорости в системе звезды после пролёта при повороте относительной скорости на угол δ
    /// в сторону <paramref name="turnSign"/>.
    /// </summary>
    /// <param name="vInf">Скорость на бесконечности относительно тела, км/с.</param>
    /// <param name="bodySpeed">Скорость тела, км/с.</param>
    /// <param name="approachAngleRad">Угол α между v_∞ и скоростью тела, радианы.</param>
    /// <param name="turnAngleRad">Угол поворота δ, радианы.</param>
    /// <param name="turnSign">Направление поворота: &lt; 0 — минус, иначе плюс.</param>
    /// <exception cref="ArgumentOutOfRangeException">Отрицательная скорость тела или нечисловые параметры.</exception>
    public static double OutgoingSpeed(
        double vInf,
        double bodySpeed,
        double approachAngleRad,
        double turnAngleRad,
        int turnSign)
    {
        double speed = ValidateSpeed(vInf);
        double body = ValidateBodySpeed(bodySpeed);
        int sign = turnSign < 0 ? -1 : 1;
        double cos = FiniteCos(approachAngleRad + (sign * turnAngleRad));
        double squared = (body * body) + (speed * speed) + (2.0 * body * speed * cos);
        return Math.Sqrt(Math.Max(0.0, squared));
    }

    /// <summary>
    /// Максимально возможный прирост скорости при данной геометрии (поворот v_∞ точно вдоль v_b):
    /// (v_b + v_∞) − |v_до|.
    /// </summary>
    /// <param name="vInf">Скорость на бесконечности, км/с.</param>
    /// <param name="bodySpeed">Скорость тела, км/с.</param>
    /// <param name="incomingSpeed">Скорость до пролёта в системе звезды, км/с.</param>
    public static double MaxGain(double vInf, double bodySpeed, double incomingSpeed)
    {
        double speed = ValidateSpeed(vInf);
        double body = ValidateBodySpeed(bodySpeed);
        if (double.IsNaN(incomingSpeed) || double.IsInfinity(incomingSpeed) || incomingSpeed < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(incomingSpeed), "Скорость должна быть конечной и неотрицательной.");
        }

        return Math.Max(0.0, (body + speed) - incomingSpeed);
    }

    /// <summary>
    /// Доля нагрева корпуса [0; 2]: 0 — выше атмосферы или атмосферы нет, 1 — предел корпуса.
    /// Глубина погружения в атмосферу возводится в степень 1.5 и умножается на квадрат отношения скорости
    /// к опорной скорости тела.
    /// </summary>
    /// <param name="altitudeKm">Высота перицентра над поверхностью, км.</param>
    /// <param name="vInf">Скорость на бесконечности, км/с.</param>
    /// <param name="body">Тело пролёта.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="body"/> равен <see langword="null"/>.</exception>
    public static double HeatFraction(double altitudeKm, double vInf, GravitySlingshotBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (double.IsNaN(altitudeKm))
        {
            return 2.0;
        }

        if (altitudeKm <= 0.0)
        {
            return 2.0;
        }

        if (body.AtmosphereTopKm <= 0.0 || altitudeKm >= body.AtmosphereTopKm)
        {
            return 0.0;
        }

        double speed = ClampInfinitySpeed(vInf);
        double depth = Math.Clamp((body.AtmosphereTopKm - altitudeKm) / body.AtmosphereTopKm, 0.0, 1.0);
        double reference = Math.Max(MinInfinitySpeedKmS, body.ReferenceHeatSpeedKmS);
        double ratio = speed / reference;
        return Math.Clamp(Math.Pow(depth, 1.5) * ratio * ratio, 0.0, 2.0);
    }

    /// <summary>
    /// Нормированный прирост скорости [0; 1] относительно максимально возможного при данной геометрии.
    /// </summary>
    /// <param name="gain">Фактический прирост, км/с.</param>
    /// <param name="maxGain">Максимально возможный прирост, км/с.</param>
    public static double Efficiency(double gain, double maxGain)
    {
        if (double.IsNaN(gain) || double.IsNaN(maxGain) || maxGain <= 1e-12 || gain <= 0.0)
        {
            return 0.0;
        }

        return Math.Clamp(gain / maxGain, 0.0, 1.0);
    }

    private static double ValidateSpeed(double vInf)
    {
        if (double.IsNaN(vInf) || double.IsInfinity(vInf) || vInf < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(vInf), "Скорость должна быть конечной и неотрицательной.");
        }

        return Math.Max(vInf, MinInfinitySpeedKmS);
    }

    private static double ValidateBodySpeed(double bodySpeed)
    {
        if (double.IsNaN(bodySpeed) || double.IsInfinity(bodySpeed) || bodySpeed < 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(bodySpeed), "Скорость тела должна быть конечной и неотрицательной.");
        }

        return bodySpeed;
    }

    private static void ValidateBody(double mu)
    {
        if (double.IsNaN(mu) || double.IsInfinity(mu) || mu <= 0.0)
        {
            throw new ArgumentOutOfRangeException(nameof(mu), "Гравитационный параметр должен быть положительным и конечным.");
        }
    }

    private static void ValidateRadius(double periapsisRadiusKm)
    {
        if (double.IsNaN(periapsisRadiusKm) || double.IsInfinity(periapsisRadiusKm) || periapsisRadiusKm <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(periapsisRadiusKm),
                "Радиус перицентра должен быть положительным и конечным.");
        }
    }

    private static double FiniteCos(double angleRad)
    {
        if (double.IsNaN(angleRad) || double.IsInfinity(angleRad))
        {
            throw new ArgumentOutOfRangeException(nameof(angleRad), "Угол должен быть конечным.");
        }

        return Math.Cos(angleRad);
    }
}
