using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Physics;

namespace DarkSpace.Gameplay.Ship;

/// <summary>
/// Строит презентационный снимок между двумя последними фиксированными тиками симуляции.
/// </summary>
/// <remarks>
/// <para>
/// Используется только слоем представления (<see cref="SystemFlightView"/>): детерминированное ядро,
/// сериализация снимков и golden-дайджест не затрагиваются. Снимок на момент
/// <c>t = prev.SimTime + alpha·(curr.SimTime − prev.SimTime)</c> позволяет рисовать мир плавно
/// на любом FPS, даже когда между кадрами выполняется 0, 1, 2 или N тиков фиксированного шага.
/// </para>
/// <para>
/// Позиция, скорость, угловая скорость, перегрузка и скорость вперёд интерполируются линейно в
/// <see cref="double"/>; ориентация — nlerp по короткой дуге с ренормализацией (за тик корабль
/// поворачивает не более чем на ~1.72°, поэтому погрешность nlerp пренебрежимо мала).
/// Тела и станция не интерполируются здесь: они аналитически вычисляются на <c>present.SimTime</c>
/// в <see cref="SystemFlightView"/>.
/// </para>
/// </remarks>
public static class FlightPresentationInterpolator
{
    /// <summary>Минимальный модуль скалярного произведения кватернионов соседних тиков (≈60° за тик).</summary>
    public const double MinOrientationDot = 0.866;

    /// <summary>Допустимый скачок позиции сверх ожидаемого хода за тик, SU (стыковка/посадка не считаются разрывом).</summary>
    public const double PositionJumpAllowance = 5.0;

    /// <summary>Множитель ожидаемого хода корабля (<c>|v|·dt</c>) в пороге разрыва позиции.</summary>
    public const double PositionJumpVelocityFactor = 2.0;

    /// <summary>
    /// Вычисляет долю интервала между предыдущим и текущим тиками по остатку аккумулятора.
    /// </summary>
    /// <param name="accumulator">Остаток времени после выполнения фиксированных шагов, секунды.</param>
    /// <param name="fixedDelta">Длительность фиксированного тика, секунды.</param>
    /// <returns><c>alpha</c>, ограниченная диапазоном [0, 1].</returns>
    public static double ComputeAlpha(double accumulator, double fixedDelta)
    {
        if (!double.IsFinite(accumulator) || !double.IsFinite(fixedDelta) || fixedDelta <= 0.0)
        {
            return 1.0;
        }

        double alpha = accumulator / fixedDelta;
        if (alpha <= 0.0)
        {
            return 0.0;
        }

        return alpha >= 1.0 ? 1.0 : alpha;
    }

    /// <summary>
    /// Проверяет, что между соседними снимками нет телепорта, смены системы или аномального поворота,
    /// и их можно безопасно смешивать.
    /// </summary>
    /// <param name="previous">Снимок предыдущего тика.</param>
    /// <param name="current">Снимок текущего тика.</param>
    /// <param name="fixedDelta">Длительность фиксированного тика, секунды.</param>
    /// <returns><see langword="true"/>, если интерполировать через эти снимки нельзя.</returns>
    public static bool IsDiscontinuity(SimulationSnapshot previous, SimulationSnapshot current, double fixedDelta)
    {
        if (current.Tick != previous.Tick + 1)
        {
            return true;
        }

        if (previous.WorldSeed != current.WorldSeed
            || previous.GalaxyIndex != current.GalaxyIndex
            || previous.SystemIndex != current.SystemIndex)
        {
            return true;
        }

        double dt = current.SimTime - previous.SimTime;
        if (fixedDelta > 0.0 && (dt <= 0.5 * fixedDelta || dt > 2.0 * fixedDelta))
        {
            return true;
        }

        // Стыковка/посадка сдвигают корабль на ~0.01 SU — это ниже порога; телепорт/переход — выше.
        double jump = (current.Position - previous.Position).Length;
        double speed = Math.Max(previous.Velocity.Length, current.Velocity.Length);
        double maxStep = PositionJumpAllowance + (PositionJumpVelocityFactor * speed * Math.Max(dt, 0.0));
        if (jump > maxStep)
        {
            return true;
        }

        double dot = Math.Abs(QuaternionDot(previous.Orientation, current.Orientation));
        return dot < MinOrientationDot;
    }

    /// <summary>
    /// Возвращает презентационный снимок между <paramref name="previous"/> и <paramref name="current"/>
    /// на долю <paramref name="alpha"/>; дискретные поля (флаги, цель, стыковка, рынок, а также поля M0
    /// <c>Run</c>, <c>Mission</c>, <c>MissionOffers</c>, <c>Notices</c>, <c>Reputation</c>,
    /// <c>TradeCargoCapacity</c>) берутся из текущего тика без смешивания.
    /// </summary>
    /// <param name="previous">Снимок предыдущего тика.</param>
    /// <param name="current">Снимок текущего тика.</param>
    /// <param name="alpha">Доля интервала [0, 1].</param>
    /// <returns>Снимок для рендера; на границах диапазона возвращается исходный снимок без копирования.</returns>
    public static SimulationSnapshot Interpolate(SimulationSnapshot previous, SimulationSnapshot current, double alpha)
    {
        if (previous.Tick == current.Tick || alpha >= 1.0)
        {
            return current;
        }

        if (!(alpha > 0.0))
        {
            return previous;
        }

        double dt = current.SimTime - previous.SimTime;
        double t = alpha;
        bool supercruiseChanged = previous.Supercruise != current.Supercruise;

        // При включении/выключении суперкруиза скорость в ядре меняется скачком (200 ↔ ≤4 SU/s):
        // берём её из текущего тика, чтобы пыль и HUD не показывали промежуточные 100 SU/s.
        Vector3D velocity = supercruiseChanged
            ? current.Velocity
            : Lerp(previous.Velocity, current.Velocity, t);
        double speed = supercruiseChanged
            ? current.Speed
            : previous.Speed + ((current.Speed - previous.Speed) * t);

        // Посадка/взлёт длятся секунды: прогресс, высота и нагрев должны быть плавными между тиками.
        LandingSnapshot landing = current.Landing;
        if (previous.Landing.Phase == current.Landing.Phase
            && previous.Landing.BodyIndex == current.Landing.BodyIndex
            && (current.Landing.Phase == LandingPhase.Descent || current.Landing.Phase == LandingPhase.Takeoff))
        {
            landing = current.Landing with
            {
                Progress = previous.Landing.Progress + ((current.Landing.Progress - previous.Landing.Progress) * t),
                AltitudeKm = previous.Landing.AltitudeKm
                    + ((current.Landing.AltitudeKm - previous.Landing.AltitudeKm) * t),
                EntryHeat = previous.Landing.EntryHeat + ((current.Landing.EntryHeat - previous.Landing.EntryHeat) * t),
            };
        }

        ExpeditionSnapshot expedition = current.Expedition;
        if (expedition.Outside && previous.Expedition.Outside && previous.Landing.SiteSeed == landing.SiteSeed)
        {
            WalkerSnapshot from = previous.Expedition.Walker;
            WalkerSnapshot to = expedition.Walker;
            expedition = expedition with
            {
                Walker = to with
                {
                    X = from.X + ((to.X - from.X) * t),
                    Y = from.Y + ((to.Y - from.Y) * t),
                    Z = from.Z + ((to.Z - from.Z) * t),
                },
            };
        }

        return current with
        {
            Expedition = expedition,
            SimTime = previous.SimTime + (dt * t),
            Position = Lerp(previous.Position, current.Position, t),
            Velocity = velocity,
            Speed = speed,
            Orientation = NlerpShortest(previous.Orientation, current.Orientation, t),
            AngularVelocity = Lerp(previous.AngularVelocity, current.AngularVelocity, t),
            GForce = Lerp(previous.GForce, current.GForce, t),
            Thrust = Lerp(previous.Thrust, current.Thrust, t),
            Landing = landing,
        };
    }

    /// <summary>
    /// Линейная интерполяция кватернионов по короткой дуге с ренормализацией результата.
    /// </summary>
    /// <param name="from">Начальная ориентация.</param>
    /// <param name="to">Конечная ориентация.</param>
    /// <param name="t">Доля интервала [0, 1].</param>
    /// <returns>Единичный кватернион между <paramref name="from"/> и <paramref name="to"/>.</returns>
    public static Quaternion NlerpShortest(Quaternion from, Quaternion to, double t)
    {
        double dot = QuaternionDot(from, to);
        if (dot < 0.0)
        {
            // q и −q задают один поворот; выбираем короткую дугу, иначе корабль крутанётся на 360°.
            to = new Quaternion(-to.W, -to.X, -to.Y, -to.Z);
        }

        double w = from.W + ((to.W - from.W) * t);
        double x = from.X + ((to.X - from.X) * t);
        double y = from.Y + ((to.Y - from.Y) * t);
        double z = from.Z + ((to.Z - from.Z) * t);
        double lengthSq = (w * w) + (x * x) + (y * y) + (z * z);
        if (lengthSq <= 1e-24)
        {
            return from.Normalized();
        }

        double inverseLength = 1.0 / Math.Sqrt(lengthSq);
        return new Quaternion(w * inverseLength, x * inverseLength, y * inverseLength, z * inverseLength);
    }

    private static Vector3D Lerp(Vector3D a, Vector3D b, double t) => new(
        a.X + ((b.X - a.X) * t),
        a.Y + ((b.Y - a.Y) * t),
        a.Z + ((b.Z - a.Z) * t));

    private static double QuaternionDot(Quaternion a, Quaternion b)
        => (a.W * b.W) + (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);
}
