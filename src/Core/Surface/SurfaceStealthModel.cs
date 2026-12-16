using System;

namespace DarkSpace.Core.Surface;

/// <summary>
/// Чистая модель шума/скрытности прогулки: насколько игрок слышен и заметен при текущей скорости,
/// грунте и приседе. Питает HUD-индикатор «крадёшься / шум» и готовую дистанцию обнаружения для
/// будущей фауны/NPC (сейчас на поверхности нет существ, поэтому значение только выставляется).
/// </summary>
/// <remarks>
/// Все входы — скорость, опора, грунт и флаг приседа; модель детерминирована и не зависит от
/// кадрового времени напрямую (сглаживание идёт по <c>dt</c> с фиксированными постоянными времени).
/// </remarks>
public sealed class SurfaceStealthModel
{
    /// <summary>Базовый радиус слышимости обычного шага, метры.</summary>
    public const double BaseAudibleRadiusMeters = 16.0;

    /// <summary>Доля шума крадущейся ходьбы (присед), 0..1.</summary>
    public const double SneakNoiseScale = 0.30;

    /// <summary>Шумовой пол дыхания в покое (слышно вблизи), 0..1.</summary>
    public const double IdleNoiseFloor = 0.05;

    /// <summary>Скорость роста шума при разгоне, 1/с.</summary>
    public const double NoiseAttackRate = 6.0;

    /// <summary>Скорость спада шума при остановке, 1/с.</summary>
    public const double NoiseReleaseRate = 2.5;

    private double _noise;

    /// <summary>Крадётся ли игрок сейчас.</summary>
    public bool IsSneaking { get; private set; }

    /// <summary>Текущий уровень шума 0..1 (0 — тишина, 1 — бег по металлу).</summary>
    public double Noise01 => _noise;

    /// <summary>Радиус, на котором шаги игрока ещё слышны, метры.</summary>
    public double AudibleRadiusMeters => BaseAudibleRadiusMeters * _noise;

    /// <summary>Множитель заметности для будущей фауны/NPC (присед прячет в 1.8 раза).</summary>
    public double VisibilityMultiplier => IsSneaking ? 0.55 : 1.0;

    /// <summary>Сбрасывает шум (вход в прогулку/после эвакуации).</summary>
    public void Reset()
    {
        _noise = 0.0;
        IsSneaking = false;
    }

    /// <summary>Продвигает сглаженный уровень шума на шаг времени.</summary>
    /// <param name="deltaSeconds">Шаг времени, секунды.</param>
    /// <param name="horizontalSpeed">Горизонтальная скорость колобка, м/с.</param>
    /// <param name="grounded">Стоит ли колобок на поверхности (в прыжке шагов нет).</param>
    /// <param name="sneaking">Крадётся ли игрок.</param>
    /// <param name="ground">Тип грунта под ногами.</param>
    public void Advance(double deltaSeconds, double horizontalSpeed, bool grounded, bool sneaking, SurfaceGroundKind ground)
    {
        IsSneaking = sneaking;
        if (!double.IsFinite(deltaSeconds) || deltaSeconds <= 0.0)
        {
            return;
        }

        double dt = Math.Min(deltaSeconds, SurfaceWalker.MaxStepSeconds);
        double speed = double.IsFinite(horizontalSpeed) ? Math.Max(0.0, horizontalSpeed) : 0.0;
        double target;
        if (!grounded)
        {
            // В воздухе шагов нет: остаётся только дыхание.
            target = IdleNoiseFloor;
        }
        else
        {
            double speedNorm = Math.Clamp(speed / SurfaceWalker.SprintSpeed, 0.0, 1.0);
            target = Math.Pow(speedNorm, 1.15) * SurfaceGroundModel.LoudnessFactor(ground);
            if (sneaking)
            {
                target *= SneakNoiseScale;
            }

            target = Math.Max(IdleNoiseFloor, Math.Min(1.0, target));
        }

        double rate = target > _noise ? NoiseAttackRate : NoiseReleaseRate;
        double step = rate * dt;
        double delta = target - _noise;
        _noise = Math.Abs(delta) <= step ? target : _noise + (Math.Sign(delta) * step);
    }

    /// <summary>
    /// Дистанция обнаружения игрока существом с базовым радиусом восприятия: тихий шаг/присед
    /// подпускает ближе, бег по металлу выдаёт с большего расстояния.
    /// </summary>
    /// <param name="baseDetectionRangeMeters">Базовый радиус восприятия существа, метры.</param>
    public double DetectionRangeMeters(double baseDetectionRangeMeters)
    {
        double baseRange = double.IsFinite(baseDetectionRangeMeters) ? Math.Max(0.0, baseDetectionRangeMeters) : 0.0;
        return baseRange * (0.35 + (0.65 * Math.Clamp(_noise, 0.0, 1.0))) * VisibilityMultiplier;
    }
}