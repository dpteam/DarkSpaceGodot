using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.Systems.Physics;

/// <summary>
/// Ньютоновская гравитация в звёздной системе V2: звезда + все планеты.
/// </summary>
/// <remarks>
/// <para>
/// Ускорение пробной массы: <c>a = −μ★·r/|r|³ + Σ_i −μ_i·(r − r_i(t))/|r − r_i(t)|³</c>.
/// Сглаживание Пламмера <c>ε = ScaleModelV2.GravitySoftening = 1e-6 AU</c> (150 км) применяется
/// к каждому телу и практически не искажает поле вне планет (на поверхности Земли ошибка ~0.1 %,
/// на орбите 0.4 AU — менее 1e-10). Притяжение станции пренебрежимо (2 км, искусственная масса
/// не задана) и в сумму не входит.
/// </para>
/// <para>
/// Позиции планет берутся из аналитического Кеплера модели на момент <c>timeSeconds</c>.
/// Метод детерминирован, без аллокаций и <c>System.Random</c>.
/// </para>
/// </remarks>
public static class GravitySolver
{
    /// <summary>Суммарное гравитационное ускорение от звезды и всех планет в точке <paramref name="position"/>.</summary>
    /// <param name="model">Модель звёздной системы.</param>
    /// <param name="position">Позиция пробной массы относительно звезды, AU.</param>
    /// <param name="timeSeconds">Модельное время, с.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="model"/> равен <see langword="null"/>.</exception>
    public static Vector3D Acceleration(StarSystemModel model, Vector3D position, double timeSeconds)
    {
        ArgumentNullException.ThrowIfNull(model);
        Vector3D acceleration = Astro.SoftenedGravityAcceleration(model.Mu, position, ScaleModelV2.GravitySoftening);
        for (int i = 0; i < model.BodyCount; i++)
        {
            Vector3D delta = position - model.BodyPosition(i, timeSeconds);
            acceleration += Astro.SoftenedGravityAcceleration(model.BodyMu(i), delta, ScaleModelV2.GravitySoftening);
        }

        return acceleration;
    }

    /// <summary>Гравитационное ускорение только от звезды (без планет) — для тестов и оценок.</summary>
    /// <param name="model">Модель звёздной системы.</param>
    /// <param name="position">Позиция пробной массы относительно звезды, AU.</param>
    public static Vector3D StarAcceleration(StarSystemModel model, Vector3D position)
    {
        ArgumentNullException.ThrowIfNull(model);
        return Astro.SoftenedGravityAcceleration(model.Mu, position, ScaleModelV2.GravitySoftening);
    }

    /// <summary>
    /// Собственное ускорение тяги в мировых осях: <c>a = R(q)·u · F·τ/m</c>.
    /// Направление <paramref name="localThrust"/> в локальных осях корабля (forward, right, up),
    /// модуль ≤ 1; при нулевом топливе возвращает нулевой вектор.
    /// </summary>
    /// <param name="profile">Физический профиль корабля.</param>
    /// <param name="orientation">Ориентация корабля.</param>
    /// <param name="localThrust">Вектор тяги в локальных осях (forward, strafe, lift), модуль ≤ 1.</param>
    /// <param name="remainingFuelMass">Остаток топлива (масса).</param>
    public static Vector3D ThrustAcceleration(
        ShipPhysicsProfile profile,
        Quaternion orientation,
        Vector3D localThrust,
        double remainingFuelMass)
    {
        double magnitude = localThrust.Length;
        if (magnitude <= 1e-12 || remainingFuelMass <= 0.0)
        {
            return Vector3D.Zero;
        }

        Vector3D local = magnitude > 1.0 ? localThrust * (1.0 / magnitude) : localThrust;
        double thrust = (magnitude > 1.0 ? 1.0 : magnitude) * profile.Thrust;
        return orientation.Rotate(local) * profile.Acceleration(thrust, remainingFuelMass);
    }
}
