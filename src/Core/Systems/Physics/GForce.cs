using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.Systems.Physics;

/// <summary>
/// Перегрузка (proper acceleration), которую чувствует пилот: собственное ускорение плюс ω × v,
/// делённые на игровую «1 g».
/// </summary>
/// <remarks>
/// <para>
/// Формула: <c>a = a_тангенц + ω × v</c> (в собственной системе корабля), затем <c>G = |a| / g₀</c>.
/// Член <c>ω × v</c> — центростремительное ускорение, необходимое для вращения вектора скорости
/// вместе с носом в <c>EliteAligned</c>; без него HUD показывал бы почти ноль при манёвре.
/// В <c>Newtonian</c> свободное падение даёт 0 g (в перегрузку входит только тяга).
/// </para>
/// <para>
/// <c>g₀ = ScaleModelV2.StandardGravity = 0.1816013122 AU/с²</c> — реальная земная гравитация
/// в игровых единицах (≡ 9.82 м/с²: 0.1816013122 / κ² · AU = 9.82062 м/с²). Поэтому перегрузка
/// в HUD — настоящие земные g: полная тяга 0.0045/0.1816 = 0.0248 g, максимальный разворот на
/// MaxSpeed = 0.02 AU/с при ω = 1.8 рад/с даёт 0.198 g. Пороги предупреждения 6 g и критической
/// 9 g сохранены для форсажа/боя. Физическая константа 9.80665 м/с² для Isp/v_e — <see cref="Astro.StandardGravity"/>.
/// </para>
/// </remarks>
public static class GForce
{
    /// <summary>Игровая «одна перегрузка»: земная поверхностная гравитация 0.1816013122 AU/с² (≡ 9.82 м/с²).</summary>
    public const double StandardGravity = ScaleModelV2.StandardGravity;

    /// <summary>
    /// Считает вектор перегрузки в локальных осях корабля.
    /// </summary>
    /// <param name="orientation">Ориентация корабля.</param>
    /// <param name="velocity">Скорость в мировых осях (в активной системе отсчёта).</param>
    /// <param name="accelerationWorld">Собственное линейное ускорение в мировых осях (без гравитации, если она не ощущается).</param>
    /// <param name="angularVelocity">Угловая скорость в мировых осях.</param>
    /// <returns>Компоненты перегрузки (вправо, вверх, вперёд) в единицах g.</returns>
    public static Vector3D Local(Quaternion orientation, Vector3D velocity, Vector3D accelerationWorld, Vector3D angularVelocity)
    {
        Vector3D centripetal = Vector3D.Cross(angularVelocity, velocity);
        Vector3D total = accelerationWorld + centripetal;
        (double forward, double strafe, double lift) = ShipAxes.WorldToLocal(orientation, total);
        return new Vector3D(strafe / StandardGravity, lift / StandardGravity, forward / StandardGravity);
    }

    /// <summary>Модуль перегрузки в единицах g.</summary>
    /// <param name="orientation">Ориентация корабля.</param>
    /// <param name="velocity">Скорость в мировых осях.</param>
    /// <param name="accelerationWorld">Линейное ускорение в мировых осях.</param>
    /// <param name="angularVelocity">Угловая скорость в мировых осях.</param>
    public static double Magnitude(Quaternion orientation, Vector3D velocity, Vector3D accelerationWorld, Vector3D angularVelocity)
        => Local(orientation, velocity, accelerationWorld, angularVelocity).Length;

    /// <summary>
    /// Порог «жёлтой зоны» предупреждения в кокпите (6 g): в V2 полная тяга даёт 0.0248 g,
    /// максимальный разворот на MaxSpeed — 0.198 g; порог оставлен для форсажа/боя.
    /// </summary>
    public const double WarningThreshold = 6.0;

    /// <summary>Порог опасной перегрузки (красная зона, потеря сознания в лоре): 9 g.</summary>
    public const double CriticalThreshold = 9.0;
}
