using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Systems.Physics;

/// <summary>
/// Перегрузка (g-force), которую чувствует пилот: тангенциальное ускорение плюс центробежное.
/// </summary>
/// <remarks>
/// <para>
/// Формула: <c>a = a_тангенц + ω × v</c>, затем <c>G = |a| / g₀</c>. Центробежный член важен:
/// при развороте на скорости корабль испытывает перегрузку даже без изменения скалярной скорости.
/// Без него HUD в <c>EliteAligned</c> показывал бы почти ноль при манёвре.
/// </para>
/// <para>
/// <c>g₀</c> — игровая опорная величина в условных единицах (SU/с²), а не физические 9.80665 м/с²:
/// масштаб системы условный, поэтому важна согласованность, а не абсолютная величина.
/// </para>
/// </remarks>
public static class GForce
{
    /// <summary>Опорное ускорение «одна перегрузка» в игровых единицах (SU/с²).</summary>
    public const double StandardGravity = 9.80665;

    /// <summary>
    /// Считает вектор перегрузки в локальных осях корабля.
    /// </summary>
    /// <param name="orientation">Ориентация корабля.</param>
    /// <param name="velocity">Скорость в мировых осях.</param>
    /// <param name="accelerationWorld">Линейное ускорение в мировых осях (без гравитации, если она не ощущается).</param>
    /// <param name="angularVelocity">Угловая скорость в мировых осях.</param>
    /// <returns>Компоненты перегрузки (вправо, вверх, вперёд) в единицах g.</returns>
    public static Vector3D Local(Quaternion orientation, Vector3D velocity, Vector3D accelerationWorld, Vector3D angularVelocity)
    {
        // Центробежное ускорение: ω × v. Именно оно вдавливает пилота в кресло в развороте.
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
    /// Порог «красной зоны» перегрузки для предупреждения в кокпите.
    /// Полная тяга стандартного профиля в EliteAligned даёт ≈11.2 g, поэтому порог выше неё.
    /// </summary>
    public const double WarningThreshold = 12.0;

    /// <summary>Порог опасной перегрузки (потеря сознания в лоре).</summary>
    public const double CriticalThreshold = 18.0;
}
