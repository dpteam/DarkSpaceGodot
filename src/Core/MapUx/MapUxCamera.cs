using System;
using DarkSpace.Core.UniverseMap;

namespace DarkSpace.Core.MapUx;

/// <summary>
/// Чистая модель камеры карты мироздания: видимый радиус с клампом, панорама с клампом,
/// поворот/наклон и переходы по уровням LOD. Не зависит от движка и детерминирована.
/// </summary>
/// <remarks>
/// Используется как эталон ограничений для UI-слоя: панорама не уводит карту за границы
/// области, видимый радиус всегда лежит в [0.001; 5 000 000] св. лет, наклон — в ±84°.
/// </remarks>
public sealed class MapUxCamera
{
    /// <summary>Шаг зуму (совпадает с <see cref="UniverseMapNavigator.ZoomStepFactor"/>).</summary>
    public const double ZoomStepFactor = UniverseMapNavigator.ZoomStepFactor;

    /// <summary>Максимальная панорама по модулю, логические пиксели (половина области карты 372 px).</summary>
    public const double DefaultMaxPanPixels = UniverseMapNavigator.DefaultMaxPanPixels;

    /// <summary>Ограничение наклона камеры, градусы.</summary>
    public const double PitchLimitDegrees = UniverseMapNavigator.PitchLimitDegrees;

    /// <summary>Поворот по умолчанию, градусы.</summary>
    public const double DefaultYawDegrees = UniverseMapNavigator.DefaultYawDegrees;

    /// <summary>Наклон по умолчанию, градусы.</summary>
    public const double DefaultPitchDegrees = UniverseMapNavigator.DefaultPitchDegrees;

    /// <summary>Создаёт камеру с заданными параметрами и ограничениями панорамы.</summary>
    /// <param name="visibleRadiusLy">Видимый радиус, св. лет (клампится).</param>
    /// <param name="yawDegrees">Поворот вокруг оси Z, градусы.</param>
    /// <param name="pitchDegrees">Наклон, градусы (клампится к ±<see cref="PitchLimitDegrees"/>).</param>
    /// <param name="maxPanPixels">Максимальная панорама по модулю, пиксели (не меньше 0).</param>
    public MapUxCamera(
        double visibleRadiusLy = UniverseMapConfig.GalaxyZoomLy,
        double yawDegrees = DefaultYawDegrees,
        double pitchDegrees = DefaultPitchDegrees,
        double maxPanPixels = DefaultMaxPanPixels)
    {
        MaxPanPixels = double.IsNaN(maxPanPixels) || maxPanPixels < 0.0 ? 0.0 : maxPanPixels;
        VisibleRadiusLy = UniverseMapLod.SanitizeRadius(visibleRadiusLy);
        YawDegrees = NormalizeYaw(double.IsNaN(yawDegrees) ? 0.0 : yawDegrees);
        PitchDegrees = ClampPitch(double.IsNaN(pitchDegrees) ? 0.0 : pitchDegrees);
    }

    /// <summary>Максимальная панорама по модулю, пиксели.</summary>
    public double MaxPanPixels { get; }

    /// <summary>Видимый радиус, св. лет.</summary>
    public double VisibleRadiusLy { get; private set; }

    /// <summary>Текущий уровень LOD, производный от видимого радиуса.</summary>
    public UniverseMapLevel Level => UniverseMapLod.SelectLevel(VisibleRadiusLy);

    /// <summary>Панорама по X, пиксели (в пределах ±<see cref="MaxPanPixels"/>).</summary>
    public double PanXPixels { get; private set; }

    /// <summary>Панорама по Y, пиксели (в пределах ±<see cref="MaxPanPixels"/>).</summary>
    public double PanYPixels { get; private set; }

    /// <summary>Поворот вокруг оси Z, градусы в [0; 360).</summary>
    public double YawDegrees { get; private set; }

    /// <summary>Наклон, градусы в ±<see cref="PitchLimitDegrees"/>.</summary>
    public double PitchDegrees { get; private set; }

    /// <summary>Прижимает значение панорамы к допустимому диапазону.</summary>
    /// <param name="pixels">Смещение, пиксели.</param>
    /// <param name="maxPanPixels">Предел по модулю, пиксели.</param>
    /// <returns>Значение в [−maxPanPixels; maxPanPixels].</returns>
    public static double ClampPan(double pixels, double maxPanPixels = DefaultMaxPanPixels)
    {
        if (double.IsNaN(pixels))
        {
            return 0.0;
        }

        double limit = double.IsNaN(maxPanPixels) || maxPanPixels < 0.0 ? 0.0 : maxPanPixels;
        return Math.Clamp(pixels, -limit, limit);
    }

    /// <summary>Меняет видимый радиус на шаги зуму (положительное — приближение).</summary>
    /// <param name="steps">Число шагов; 0 — без изменений.</param>
    /// <returns><see langword="true"/>, если радиус изменился.</returns>
    public bool Zoom(int steps)
    {
        if (steps == 0)
        {
            return false;
        }

        double target = VisibleRadiusLy / Math.Pow(ZoomStepFactor, steps);
        return SetVisibleRadius(target);
    }

    /// <summary>Задаёт видимый радиус с прижиманием к допустимому диапазону.</summary>
    /// <param name="visibleRadiusLy">Новый радиус, св. лет.</param>
    /// <returns><see langword="true"/>, если радиус изменился.</returns>
    /// <remarks>Панорама масштабируется вместе с радиусом: объект под центром карты остаётся на месте.</remarks>
    public bool SetVisibleRadius(double visibleRadiusLy)
    {
        double radius = UniverseMapLod.SanitizeRadius(visibleRadiusLy);
        if (Math.Abs(radius - VisibleRadiusLy) <= 1e-9)
        {
            return false;
        }

        double scale = VisibleRadiusLy / radius;
        VisibleRadiusLy = radius;
        PanXPixels = ClampPan(PanXPixels * scale, MaxPanPixels);
        PanYPixels = ClampPan(PanYPixels * scale, MaxPanPixels);
        return true;
    }

    /// <summary>Переходит к типовому радиусу уровня LOD.</summary>
    /// <param name="level">Целевой уровень.</param>
    /// <returns><see langword="true"/>, если радиус изменился.</returns>
    public bool ZoomToLevel(UniverseMapLevel level) => SetVisibleRadius(UniverseMapLod.RadiusForLevel(level));

    /// <summary>Сдвигает панораму с прижиманием к границам.</summary>
    /// <param name="deltaXPixels">Смещение по X, пиксели.</param>
    /// <param name="deltaYPixels">Смещение по Y, пиксели.</param>
    /// <returns><see langword="true"/>, если панорама изменилась.</returns>
    public bool PanBy(double deltaXPixels, double deltaYPixels)
    {
        if (double.IsNaN(deltaXPixels) || double.IsNaN(deltaYPixels))
        {
            return false;
        }

        return SetPan(PanXPixels + deltaXPixels, PanYPixels + deltaYPixels);
    }

    /// <summary>Задаёт панораму с прижиманием к границам.</summary>
    /// <param name="panXPixels">Смещение по X, пиксели.</param>
    /// <param name="panYPixels">Смещение по Y, пиксели.</param>
    /// <returns><see langword="true"/>, если панорама изменилась.</returns>
    public bool SetPan(double panXPixels, double panYPixels)
    {
        double x = ClampPan(panXPixels, MaxPanPixels);
        double y = ClampPan(panYPixels, MaxPanPixels);
        if (Math.Abs(x - PanXPixels) <= 1e-9 && Math.Abs(y - PanYPixels) <= 1e-9)
        {
            return false;
        }

        PanXPixels = x;
        PanYPixels = y;
        return true;
    }

    /// <summary>Сбрасывает панораму (центр карты совпадает с фокусом).</summary>
    /// <returns><see langword="true"/>, если панорама была ненулевой.</returns>
    public bool ResetPan() => SetPan(0.0, 0.0);

    /// <summary>Поворачивает камеру: yaw нормализуется в [0; 360), pitch клампится.</summary>
    /// <param name="deltaYawDegrees">Приращение поворота, градусы.</param>
    /// <param name="deltaPitchDegrees">Приращение наклона, градусы.</param>
    public void RotateBy(double deltaYawDegrees, double deltaPitchDegrees)
    {
        if (!double.IsNaN(deltaYawDegrees))
        {
            YawDegrees = NormalizeYaw(YawDegrees + deltaYawDegrees);
        }

        if (!double.IsNaN(deltaPitchDegrees))
        {
            PitchDegrees = ClampPitch(PitchDegrees + deltaPitchDegrees);
        }
    }

    private static double NormalizeYaw(double value)
    {
        double yaw = value % 360.0;
        return yaw < 0.0 ? yaw + 360.0 : yaw;
    }

    private static double ClampPitch(double value) => Math.Clamp(value, -PitchLimitDegrees, PitchLimitDegrees);
}

/// <summary>
/// Детерминированное экспоненциальное сглаживание для визуального слоя (зум в логарифмической
/// шкале, панорама, затухание подсветки). Не зависит от реального времени: вызывающий передаёт
/// <c>delta</c> кадра, поэтому результат воспроизводим в тестах.
/// </summary>
public static class MapUxSmoothStep
{
    /// <summary>Предел шага времени за кадр, секунды (защита от рывка после паузы).</summary>
    public const double MaxDeltaSeconds = 0.25;

    /// <summary>Прижимает шаг времени к [0; <see cref="MaxDeltaSeconds"/>].</summary>
    /// <param name="deltaSeconds">Шаг времени, секунды.</param>
    /// <returns>Безопасный шаг времени.</returns>
    public static double NormalizeDelta(double deltaSeconds)
    {
        if (double.IsNaN(deltaSeconds) || deltaSeconds <= 0.0)
        {
            return 0.0;
        }

        return deltaSeconds > MaxDeltaSeconds ? MaxDeltaSeconds : deltaSeconds;
    }

    /// <summary>Линейное экспоненциальное приближение значения к цели.</summary>
    /// <param name="current">Текущее значение.</param>
    /// <param name="target">Целевое значение.</param>
    /// <param name="deltaSeconds">Шаг времени, секунды.</param>
    /// <param name="sharpness">Скорость отклика (больше — быстрее).</param>
    /// <returns>Новое значение (не выходит за отрезок между current и target).</returns>
    public static double Approach(double current, double target, double deltaSeconds, double sharpness)
    {
        if (double.IsNaN(current))
        {
            return target;
        }

        if (double.IsNaN(target))
        {
            return current;
        }

        double dt = NormalizeDelta(deltaSeconds);
        if (dt <= 0.0 || double.IsNaN(sharpness) || sharpness <= 0.0)
        {
            return current;
        }

        double factor = 1.0 - Math.Exp(-sharpness * dt);
        double next = current + ((target - current) * factor);
        return Math.Abs(next - target) <= 1e-9 ? target : next;
    }

    /// <summary>Экспоненциальное приближение положительного масштаба в логарифмической шкале.</summary>
    /// <param name="current">Текущее значение (радиус, положительный).</param>
    /// <param name="target">Целевое значение (положительное).</param>
    /// <param name="deltaSeconds">Шаг времени, секунды.</param>
    /// <param name="sharpness">Скорость отклика.</param>
    /// <returns>Новое значение; при некорректных входах — безопасный ближайший результат.</returns>
    public static double ApproachLog(double current, double target, double deltaSeconds, double sharpness)
    {
        if (double.IsNaN(target) || target <= 0.0 || double.IsInfinity(target))
        {
            return double.IsNaN(current) || current <= 0.0 ? 1.0 : current;
        }

        if (double.IsNaN(current) || current <= 0.0 || double.IsInfinity(current))
        {
            return target;
        }

        double dt = NormalizeDelta(deltaSeconds);
        if (dt <= 0.0 || double.IsNaN(sharpness) || sharpness <= 0.0)
        {
            return current;
        }

        double logCurrent = Math.Log(current);
        double logTarget = Math.Log(target);
        double factor = 1.0 - Math.Exp(-sharpness * dt);
        double logNext = logCurrent + ((logTarget - logCurrent) * factor);
        return Math.Abs(logNext - logTarget) <= 1e-5 ? target : Math.Exp(logNext);
    }
}
