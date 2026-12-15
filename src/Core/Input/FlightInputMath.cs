using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Control;

namespace DarkSpace.Core.Input;

/// <summary>Результирующие оси вращения корабля (−1..1): тангаж, рыскание, крен.</summary>
public readonly record struct FlightAxes(double Pitch, double Yaw, double Roll);

/// <summary>Вектор ходьбы по станции: X — вправо, Forward — вперёд (−1..1, длина ≤ 1).</summary>
public readonly record struct StationMove(double X, double Forward);

/// <summary>Скорость обзора на станции от правого стика (рад/с): yaw и pitch.</summary>
public readonly record struct StationLook(double YawRate, double PitchRate);

/// <summary>
/// Чистая математика осей полёта и станции: смешивание цифровых клавиш/кнопок и аналоговых
/// стиков/триггеров, мёртвые зоны, экспонента, инверсия, сглаживание тяги.
/// </summary>
public static class FlightInputMath
{
    /// <summary>Порог «нуля» тяги для отсечения хвоста экспоненциального сглаживания.</summary>
    public const double ThrustSnapEpsilon = 0.002;

    /// <summary>Цифровая ось из двух кнопок: −1 / 0 / +1.</summary>
    public static double KeyboardAxis(bool negative, bool positive)
    {
        double value = 0.0;
        if (positive)
        {
            value += 1.0;
        }

        if (negative)
        {
            value -= 1.0;
        }

        return value;
    }

    /// <summary>Суммирует значения и клампит в [−1; 1].</summary>
    public static double ClampAxis(double value)
    {
        if (!double.IsFinite(value))
        {
            return 0.0;
        }

        return Math.Clamp(value, -1.0, 1.0);
    }

    /// <summary>Применяет пользовательскую мёртвую зону и экспоненту к оси стика (−1..1).</summary>
    public static double ApplyStick(double raw, double deadzone, double exponent)
    {
        if (!double.IsFinite(raw) || raw == 0.0)
        {
            return 0.0;
        }

        double dz = double.IsFinite(deadzone) ? Math.Clamp(deadzone, 0.0, 0.95) : ControlsSettings.DefaultDeadzone;
        double exp = double.IsFinite(exponent) ? Math.Clamp(exponent, 0.1, 8.0) : ControlsSettings.DefaultExponent;
        return ControlCurves.Apply(raw, dz, exp);
    }

    /// <summary>Применяет мёртвую зону/экспоненту с учётом пользовательских настроек.</summary>
    public static double ApplyStick(double raw, ControlsSettings settings, double sensitivity = 1.0, bool invert = false)
    {
        ArgumentNullException.ThrowIfNull(settings);
        double shaped = ApplyStick(raw, settings.StickDeadzone, settings.StickExponent) * sensitivity;
        if (invert)
        {
            shaped = -shaped;
        }

        return ClampAxis(shaped);
    }

    /// <summary>Нормализует значение триггера: max(0, raw), мёртвая зона, перенормировка до 0..1.</summary>
    public static double TriggerAxis(double raw, double deadzone = BindingTable.TriggerDeadzone)
    {
        if (!double.IsFinite(raw))
        {
            return 0.0;
        }

        double value = Math.Clamp(raw, 0.0, 1.0);
        double dz = Math.Clamp(deadzone, 0.0, 0.95);
        if (value <= dz)
        {
            return 0.0;
        }

        return Math.Clamp((value - dz) / (1.0 - dz), 0.0, 1.0);
    }

    /// <summary>
    /// Цель тяги: клавиши дают ровно ±1 (как раньше), триггеры — аналог; сумма клампится.
    /// </summary>
    public static double ThrustTarget(bool forwardKey, bool backKey, double triggerRight, double triggerLeft)
    {
        double target = KeyboardAxis(backKey, forwardKey);
        target += TriggerAxis(triggerRight);
        target -= TriggerAxis(triggerLeft);
        return ClampAxis(target);
    }

    /// <summary>
    /// Аналоговая цель тяги из уже обработанных действий (0..1): вперёд минус назад.
    /// Цифровая клавиша даёт 1.0, триггер — плавное значение.
    /// </summary>
    public static double ThrustTargetAnalog(double forwardStrength, double backStrength)
    {
        double fwd = double.IsFinite(forwardStrength) ? Math.Clamp(forwardStrength, 0.0, 1.0) : 0.0;
        double back = double.IsFinite(backStrength) ? Math.Clamp(backStrength, 0.0, 1.0) : 0.0;
        return ClampAxis(fwd - back);
    }

    /// <summary>Шаг сглаживания тяги (та же формула, что и в виде полёта).</summary>
    public static double SmoothThrust(double current, double target, double response, double tickSeconds)
    {
        double dt = Math.Max(0.0, tickSeconds);
        double next = current + ((target - current) * (1.0 - Math.Exp(-response * dt)));
        if (Math.Abs(next) < ThrustSnapEpsilon)
        {
            next = 0.0;
        }

        return ClampAxis(next);
    }

    /// <summary>
    /// Вектор ретро-торможения в локальных осях корабля (forward, strafe, lift): направлен против
    /// вектора скорости и ограничен силой 0..1. В Frontier6DOF Ctrl с этим вектором гасит дрейф
    /// по всем осям, не меняя инерции свободного полёта.
    /// </summary>
    /// <param name="localVelocity">Скорость корабля в локальных осях (forward, strafe, lift).</param>
    /// <param name="strength">Сила торможения 0..1 (доля тяги).</param>
    public static Vector3D RetroBrake(Vector3D localVelocity, double strength)
    {
        double amount = double.IsFinite(strength) ? Math.Clamp(strength, 0.0, 1.0) : 0.0;
        double speed = localVelocity.Length;
        if (amount <= 0.0 || !double.IsFinite(speed) || speed <= 1.0e-12)
        {
            return Vector3D.Zero;
        }

        return localVelocity * (-amount / speed);
    }

    /// <summary>Смешивает цифровые кнопки и стик. Настройки стика не ослабляют клавиши или бамперы.</summary>
    public static double MixAxis(bool negative, bool positive, double stick, ControlsSettings settings, bool invert = false) =>
        ClampAxis(KeyboardAxis(negative, positive) + ApplyStick(stick, settings, settings.StickSensitivity, invert));

    /// <summary>
    /// Собирает оси вращения корабля:
    /// тангаж = клавиши (W/S) + стик LS Y (вверх = +1, с инверсией), рыскание = клавиши (Q/E) + LS X,
    /// крен = клавиши (A/D + ←/→), бамперы, RS X; мышь добавляется отдельным импульсом.
    /// </summary>
    public static FlightAxes ComputeRotation(
        bool pitchUp,
        bool pitchDown,
        bool yawLeft,
        bool yawRight,
        bool rollLeft,
        bool rollRight,
        double stickPitchUp,
        double stickYawRight,
        double stickRollRight,
        double mousePitch,
        double mouseYaw,
        ControlsSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        double pitch = MixAxis(pitchDown, pitchUp, stickPitchUp, settings, settings.InvertFlightY);
        double yaw = MixAxis(yawLeft, yawRight, stickYawRight, settings);
        double roll = MixAxis(rollLeft, rollRight, stickRollRight, settings);

        // Мышь — короткий импульс: чувствительность масштабирует уже накопленный импульс.
        double mousePitchScaled = settings.InvertFlightY ? -ClampAxis(mousePitch) : ClampAxis(mousePitch);
        double mouseYawScaled = ClampAxis(mouseYaw);

        return new FlightAxes(
            ClampAxis(pitch + mousePitchScaled),
            ClampAxis(yaw + mouseYawScaled),
            ClampAxis(roll));
    }

    /// <summary>
    /// Собирает оси вращения из уже смешанных действий InputMap (клавиши ±1 + стик/бамперы):
    /// мёртвая зона/экспонента применяются к суммарной оси, цифровые ±1 остаются ровно ±1.
    /// </summary>
    public static FlightAxes ComputeRotationFromAxes(
        double rawPitchUp,
        double rawYawRight,
        double rawRollRight,
        double mousePitch,
        double mouseYaw,
        ControlsSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        double pitch = ApplyStick(rawPitchUp, settings, settings.StickSensitivity, settings.InvertFlightY);
        double yaw = ApplyStick(rawYawRight, settings, settings.StickSensitivity);
        double roll = ApplyStick(rawRollRight, settings, settings.StickSensitivity);
        double mousePitchScaled = settings.InvertFlightY ? -ClampAxis(mousePitch) : ClampAxis(mousePitch);
        double mouseYawScaled = ClampAxis(mouseYaw);
        return new FlightAxes(
            ClampAxis(pitch + mousePitchScaled),
            ClampAxis(yaw + mouseYawScaled),
            ClampAxis(roll));
    }

    /// <summary>
    /// Ходьба на станции: цифровые клавиши (±1) + левый стик (мёртвая зона/экспонента);
    /// диагональ ограничивается единичной длиной.
    /// </summary>
    public static StationMove StationMove(
        double rawRight,
        double rawForward,
        double deadzone,
        double exponent,
        bool invertForward = false)
    {
        double shapedRight = ApplyStick(rawRight, deadzone, exponent);
        double shapedForward = ApplyStick(rawForward, deadzone, exponent);
        if (invertForward)
        {
            shapedForward = -shapedForward;
        }

        double length = Math.Sqrt((shapedRight * shapedRight) + (shapedForward * shapedForward));
        if (length > 1.0)
        {
            shapedRight /= length;
            shapedForward /= length;
        }

        return new StationMove(shapedRight, shapedForward);
    }

    /// <summary>Ходьба на станции с настройками пользователя.</summary>
    public static StationMove StationMove(double rawRight, double rawForward, ControlsSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return StationMove(rawRight, rawForward, settings.StickDeadzone, settings.StickExponent);
    }

    /// <summary>Скорость обзора на станции от правого стика (рад/с) с учётом чувствительности и инверсии.</summary>
    public static StationLook StationLook(double rawYawRight, double rawPitchUp, double sensitivity, bool invertY, double maxRate)
    {
        double shapedYaw = ApplyStick(rawYawRight, ControlsSettings.DefaultDeadzone, ControlsSettings.DefaultExponent);
        double shapedPitch = ApplyStick(rawPitchUp, ControlsSettings.DefaultDeadzone, ControlsSettings.DefaultExponent);
        double sens = double.IsFinite(sensitivity) ? Math.Clamp(sensitivity, ControlsSettings.MinSensitivity, ControlsSettings.MaxSensitivity) : 1.0;
        double rate = Math.Max(0.0, maxRate);
        double pitchSign = invertY ? -1.0 : 1.0;
        return new StationLook(shapedYaw * sens * rate, shapedPitch * sens * rate * pitchSign);
    }
}
