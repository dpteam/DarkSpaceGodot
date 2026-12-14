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
/// <c>g₀ = 1.0 SU/с²</c> — игровая опорная величина в условных единицах, а не физические
/// 9.80665 м/с² (<see cref="Astro.StandardGravity"/> — физическая константа для связи Isp и v_e,
/// она здесь не используется). При новом профиле полная тяга даёт 0.5 g, максимальный разворот
/// на 4 SU/с — 1.8·4/1.0 = 7.2 g (жёлтая зона предупреждения 6 g, критическая 9 g).
/// </para>
/// </remarks>
public static class GForce
{
    /// <summary>Игровое опорное ускорение «одна перегрузка» (1 SU/с²); не путать с <see cref="Astro.StandardGravity"/>.</summary>
    public const double StandardGravity = 1.0;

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
    /// Порог «жёлтой зоны» предупреждения в кокпите (6 g): полная тяга даёт 0.5 g,
    /// максимальный разворот на 4 SU/с — 7.2 g.
    /// </summary>
    public const double WarningThreshold = 6.0;

    /// <summary>Порог опасной перегрузки (красная зона, потеря сознания в лоре): 9 g.</summary>
    public const double CriticalThreshold = 9.0;
}
