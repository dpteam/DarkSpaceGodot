using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Physics;

namespace DarkSpace.Core.Systems.Orbital;

/// <summary>Тип твёрдой сферы, с которой столкнулся корабль.</summary>
public enum ContactKind
{
    /// <summary>Контакта нет.</summary>
    None = 0,

    /// <summary>Звезда (включая нейтронную звезду и чёрную дыру).</summary>
    Star = 1,

    /// <summary>Планета (индекс в <see cref="Contact.BodyIndex"/>).</summary>
    Planet = 2,

    /// <summary>Космическая станция системы.</summary>
    Station = 3,
}

/// <summary>Контакт корабля с твёрдой сферой за один тик (непрерывная проверка).</summary>
/// <param name="Kind">Тип тела.</param>
/// <param name="BodyIndex">Индекс планеты для <see cref="ContactKind.Planet"/>, иначе -1.</param>
/// <param name="TimeOfImpact">Доля тика [0, 1], в которой произошёл самый ранний контакт.</param>
/// <param name="Radius">Радиус контактной сферы (R тела + HullClearance), AU.</param>
/// <param name="Normal">Единичная нормаль от центра тела к точке удара.</param>
/// <param name="RelativeVelocity">Относительная скорость корабля и тела на конце тика, AU/с.</param>
/// <param name="RelativeSpeed">Модуль относительной скорости, AU/с.</param>
/// <param name="ClosingSpeed">Скорость сближения вдоль нормали max(0, −v_rel·n), AU/с.</param>
public readonly record struct Contact(
    ContactKind Kind,
    int BodyIndex,
    double TimeOfImpact,
    double Radius,
    Vector3D Normal,
    Vector3D RelativeVelocity,
    double RelativeSpeed,
    double ClosingSpeed);

/// <summary>
/// Непрерывные столкновения корабля с твёрдыми сферами (звезда, планеты, станция).
/// </summary>
/// <remarks>
/// <para>
/// Свип-тест «сфера против отрезка» в относительных координатах тела: за тик корабль и тело
/// движутся линейно (<c>p_rel = ship − body</c>), поэтому пересечение обнаруживается при любой
/// скорости и шаге dt — туннелирование невозможно геометрически.
/// </para>
/// <para>
/// Контактные радиусы: звезда/планета — <c>R + HullClearance</c> (20 м), станция —
/// <c>R_st + HullClearance</c>. Порядок проверки фиксирован: звезда, планеты 0..N−1, станция;
/// при равном времени удара выбирается тело, проверенное раньше (строгое сравнение t &lt; bestT).
/// </para>
/// </remarks>
public static class CollisionSystem
{
    /// <summary>
    /// Отрезок <c>p0 → p0 + d</c> против сферы радиуса <paramref name="radius"/> в начале координат.
    /// </summary>
    /// <param name="p0">Начальная точка относительно центра сферы.</param>
    /// <param name="d">Перемещение за тик.</param>
    /// <param name="radius">Радиус сферы.</param>
    /// <param name="tHit">Доля пути [0, 1] до первого касания.</param>
    /// <param name="normal">Единичная нормаль из центра сферы в точку касания.</param>
    /// <returns><see langword="true"/>, если отрезок пересекает сферу или начинается внутри неё.</returns>
    public static bool SweepSphere(Vector3D p0, Vector3D d, double radius, out double tHit, out Vector3D normal)
    {
        double c = Vector3D.Dot(p0, p0) - (radius * radius);
        if (c <= 0.0)
        {
            tHit = 0.0;
            normal = SafeNormalize(p0);
            return true;
        }

        double a = Vector3D.Dot(d, d);
        if (a <= 1e-30)
        {
            tHit = 0.0;
            normal = default;
            return false;
        }

        double b = Vector3D.Dot(p0, d);
        double discriminant = (b * b) - (a * c);
        if (discriminant < 0.0)
        {
            tHit = 0.0;
            normal = default;
            return false;
        }

        double t = (-b - Math.Sqrt(discriminant)) / a;
        if (t < 0.0 || t > 1.0)
        {
            tHit = 0.0;
            normal = default;
            return false;
        }

        tHit = t;
        normal = SafeNormalize(p0 + (d * t));
        return true;
    }

    /// <summary>
    /// Находит самый ранний контакт среди звезды, планет и станции на отрезке [t0, t1].
    /// </summary>
    /// <param name="model">Модель звёздной системы.</param>
    /// <param name="shipStart">Позиция корабля в начале тика (мировая, AU).</param>
    /// <param name="shipEnd">Позиция корабля в конце тика (мировая, AU).</param>
    /// <param name="shipVelocity">Инерциальная скорость корабля на конце тика, AU/с.</param>
    /// <param name="t0">Модельное время начала тика, с.</param>
    /// <param name="t1">Модельное время конца тика, с.</param>
    /// <returns>Самый ранний контакт или контакт с <see cref="ContactKind.None"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="model"/> равен <see langword="null"/>.</exception>
    public static Contact FindEarliest(
        StarSystemModel model,
        Vector3D shipStart,
        Vector3D shipEnd,
        Vector3D shipVelocity,
        double t0,
        double t1)
    {
        ArgumentNullException.ThrowIfNull(model);

        bool found = false;
        double bestTime = double.MaxValue;
        Contact best = default;

        double starRadius = model.StarRadius + ScaleModelV2.HullClearanceAu;
        if (SweepSphere(shipStart, shipEnd - shipStart, starRadius, out double starHit, out Vector3D starNormal))
        {
            double closing = Math.Max(0.0, -Vector3D.Dot(shipVelocity, starNormal));
            best = new Contact(ContactKind.Star, -1, starHit, starRadius, starNormal, shipVelocity, shipVelocity.Length, closing);
            bestTime = starHit;
            found = true;
        }

        for (int i = 0; i < model.BodyCount; i++)
        {
            double radius = model.ContactRadius(i);
            Vector3D bodyStart = model.BodyPosition(i, t0);
            Vector3D bodyEnd = model.BodyPosition(i, t1);
            Vector3D relativeStart = shipStart - bodyStart;
            Vector3D relativeDisplacement = (shipEnd - bodyEnd) - relativeStart;
            if (!SweepSphere(relativeStart, relativeDisplacement, radius, out double hit, out Vector3D normal))
            {
                continue;
            }

            if (found && hit >= bestTime)
            {
                continue;
            }

            Vector3D relativeVelocity = shipVelocity - model.BodyVelocity(i, t1);
            double closing = Math.Max(0.0, -Vector3D.Dot(relativeVelocity, normal));
            best = new Contact(ContactKind.Planet, i, hit, radius, normal, relativeVelocity, relativeVelocity.Length, closing);
            bestTime = hit;
            found = true;
        }

        if (model.HasStation)
        {
            double radius = model.StationRadius + ScaleModelV2.HullClearanceAu;
            Vector3D stationStart = model.StationPosition(t0);
            Vector3D stationEnd = model.StationPosition(t1);
            Vector3D relativeStart = shipStart - stationStart;
            Vector3D relativeDisplacement = (shipEnd - stationEnd) - relativeStart;
            if (SweepSphere(relativeStart, relativeDisplacement, radius, out double hit, out Vector3D normal)
                && (!found || hit < bestTime))
            {
                Vector3D relativeVelocity = shipVelocity - model.StationVelocity(t1);
                double closing = Math.Max(0.0, -Vector3D.Dot(relativeVelocity, normal));
                best = new Contact(ContactKind.Station, -1, hit, radius, normal, relativeVelocity, relativeVelocity.Length, closing);
                bestTime = hit;
                found = true;
            }
        }

        return found ? best : new Contact(ContactKind.None, -1, 0.0, 0.0, default, default, 0.0, 0.0);
    }

    private static Vector3D SafeNormalize(Vector3D value)
    {
        double length = value.Length;
        return length > 1e-18 ? value * (1.0 / length) : ShipAxes.Up;
    }
}
