using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Systems.Physics;

/// <summary>
/// Кватернион вращения (w, x, y, z). Ориентация корабля в ядре.
/// </summary>
/// <remarks>
/// Используется для 6-степенной модели полёта: положение + ориентация. Кватернионы выбраны вместо
/// углов Эйлера, потому что они не имеют «шарнирного замка» (gimbal lock) и устойчиво
/// интегрируются по угловой скорости. Единичный кватернион q вращает вектор по формуле v' = q·v·q⁻¹.
/// </remarks>
/// <param name="W">Скалярная часть.</param>
/// <param name="X">Компонента X векторной части.</param>
/// <param name="Y">Компонента Y векторной части.</param>
/// <param name="Z">Компонента Z векторной части.</param>
public readonly record struct Quaternion(double W, double X, double Y, double Z)
{
    /// <summary>Единичный (нулевой поворот) кватернион.</summary>
    public static Quaternion Identity => new(1.0, 0.0, 0.0, 0.0);

    /// <summary>Возвращает кватернион, поворачивающий на угол <paramref name="angle"/> вокруг оси <paramref name="axis"/>.</summary>
    /// <param name="axis">Ось вращения (нормализуется).</param>
    /// <param name="angle">Угол в радианах.</param>
    public static Quaternion FromAxisAngle(Vector3D axis, double angle)
    {
        Vector3D a = axis.Normalized();
        double half = angle * 0.5;
        double s = Math.Sin(half);
        return new Quaternion(Math.Cos(half), a.X * s, a.Y * s, a.Z * s);
    }

    /// <summary>Произведение кватернионов (композиция поворотов).</summary>
    public static Quaternion operator *(Quaternion a, Quaternion b) => new(
        (a.W * b.W) - (a.X * b.X) - (a.Y * b.Y) - (a.Z * b.Z),
        (a.W * b.X) + (a.X * b.W) + (a.Y * b.Z) - (a.Z * b.Y),
        (a.W * b.Y) - (a.X * b.Z) + (a.Y * b.W) + (a.Z * b.X),
        (a.W * b.Z) + (a.X * b.Y) - (a.Y * b.X) + (a.Z * b.W));

    /// <summary>Норма кватерниона.</summary>
    public double Length => Math.Sqrt((W * W) + (X * X) + (Y * Y) + (Z * Z));

    /// <summary>Возвращает нормализованный кватернион.</summary>
    public Quaternion Normalized()
    {
        double length = Length;
        return length > 1e-12
            ? new Quaternion(W / length, X / length, Y / length, Z / length)
            : Identity;
    }

    /// <summary>Поворачивает вектор этим кватернионом (v' = q·v·q⁻¹).</summary>
    /// <param name="v">Вектор в локальной системе координат.</param>
    public Vector3D Rotate(Vector3D v)
    {
        var qv = new Vector3D(X, Y, Z);
        Vector3D t = Vector3D.Cross(qv, v) * 2.0;
        return v + (t * W) + Vector3D.Cross(qv, t);
    }

    /// <summary>Возвращает кватернион, поворачивающий направление <paramref name="from"/> в <paramref name="to"/>.</summary>
    /// <param name="from">Исходное направление (нормализуется).</param>
    /// <param name="to">Целевое направление (нормализуется).</param>
    /// <remarks>
    /// Для противоположных направлений ось поворота выбирается детерминированно (перпендикуляр
    /// к <paramref name="from"/>), чтобы результат не зависел от платформы.
    /// </remarks>
    public static Quaternion FromToRotation(Vector3D from, Vector3D to)
    {
        Vector3D a = from.Normalized();
        Vector3D b = to.Normalized();
        if (a.Length < 1e-9 || b.Length < 1e-9)
        {
            return Identity;
        }

        double dot = Math.Clamp(Vector3D.Dot(a, b), -1.0, 1.0);
        if (dot > 1.0 - 1e-12)
        {
            return Identity;
        }

        if (dot < -1.0 + 1e-12)
        {
            // Противоположные направления: выбираем перпендикулярную ось.
            Vector3D axis = Vector3D.Cross(a, new Vector3D(1.0, 0.0, 0.0));
            if (axis.Length < 1e-9)
            {
                axis = Vector3D.Cross(a, new Vector3D(0.0, 1.0, 0.0));
            }

            return FromAxisAngle(axis, Math.PI);
        }

        Vector3D cross = Vector3D.Cross(a, b);
        return new Quaternion(1.0 + dot, cross.X, cross.Y, cross.Z).Normalized();
    }

    /// <summary>
    /// Сферическая линейная интерполяция ориентаций по кратчайшей дуге.
    /// </summary>
    /// <param name="a">Начальная ориентация.</param>
    /// <param name="b">Конечная ориентация.</param>
    /// <param name="t">Доля [0, 1].</param>
    public static Quaternion Slerp(Quaternion a, Quaternion b, double t)
    {
        Quaternion start = a.Normalized();
        Quaternion end = b.Normalized();
        double blend = Math.Clamp(t, 0.0, 1.0);
        double dot = (start.W * end.W) + (start.X * end.X) + (start.Y * end.Y) + (start.Z * end.Z);
        if (dot < 0.0)
        {
            end = new Quaternion(-end.W, -end.X, -end.Y, -end.Z);
            dot = -dot;
        }

        if (dot > 0.999999)
        {
            return new Quaternion(
                start.W + ((end.W - start.W) * blend),
                start.X + ((end.X - start.X) * blend),
                start.Y + ((end.Y - start.Y) * blend),
                start.Z + ((end.Z - start.Z) * blend)).Normalized();
        }

        double theta = Math.Acos(Math.Clamp(dot, -1.0, 1.0));
        double sinTheta = Math.Sin(theta);
        double weightA = Math.Sin((1.0 - blend) * theta) / sinTheta;
        double weightB = Math.Sin(blend * theta) / sinTheta;
        return new Quaternion(
            (start.W * weightA) + (end.W * weightB),
            (start.X * weightA) + (end.X * weightB),
            (start.Y * weightA) + (end.Y * weightB),
            (start.Z * weightA) + (end.Z * weightB)).Normalized();
    }

    /// <summary>
    /// Интегрирует ориентацию по угловой скорости за шаг <paramref name="deltaSeconds"/>:
    /// q' = normalize(q + 0.5·(0, ω)⊗q·dt). Угловая скорость задана в мировых координатах.
    /// </summary>
    public Quaternion Integrate(Vector3D angularVelocity, double deltaSeconds)
    {
        var omega = new Quaternion(0.0, angularVelocity.X, angularVelocity.Y, angularVelocity.Z);
        Quaternion dq = omega * this;
        return new Quaternion(
            W + (0.5 * dq.W * deltaSeconds),
            X + (0.5 * dq.X * deltaSeconds),
            Y + (0.5 * dq.Y * deltaSeconds),
            Z + (0.5 * dq.Z * deltaSeconds)).Normalized();
    }
}
