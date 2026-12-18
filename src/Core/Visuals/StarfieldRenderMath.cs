using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Visuals;

/// <summary>
/// Арифметика представления звёздного неба: угловой размер пикселя 3D-кадра, минимальный след
/// звезды (антиалиасинг) и ограниченный параллакс оболочек.
/// </summary>
/// <remarks>
/// <para>
/// <b>Зачем в ядре.</b> Шейдер не знает ни FOV, ни разрешения, ни масштаба 3D-буфера, поэтому
/// минимальный размер следа звезды приходит юниформой. Формулы живут здесь, чтобы их можно было
/// проверить без движка (AGENT.md §6) и чтобы шейдер не содержал магических чисел.
/// </para>
/// <para>
/// <b>Антиалиасинг.</b> Звезда меньше пикселя не должна мигать: её энергия распределяется по
/// минимальному следу <see cref="MinPixelFootprint"/> пикселя (в шейдере — гауссово ядро с
/// энергосбережением <c>(r/footprint)²</c>). Именно субпиксельные точки прежнего шейдера при
/// повороте корабля читались как белые штрихи.
/// </para>
/// <para>
/// <b>Параллакс.</b> Настоящий параллакс звёзд на межзвёздных расстояниях невидим, поэтому
/// смещение оболочек делается намеренно преувеличенным и <b>ограниченным</b>
/// (<see cref="MaxParallaxRadians"/>): берётся не позиция (она бы накапливалась и «прыгала» при
/// перебазировании floating origin), а доля скорости. Ближняя оболочка смещается сильнее дальней —
/// это и есть подсказка глубины.
/// </para>
/// </remarks>
public static class StarfieldRenderMath
{
    /// <summary>Минимальный след звезды в пикселях рендера (обычные устройства).</summary>
    public const float DefaultMinPixelFootprint = 1.35f;

    /// <summary>Минимальный след звезды на LowSpec: 3D-буфер мельче, 1 пиксель слишком тонок.</summary>
    public const float LowSpecMinPixelFootprint = 1.6f;

    /// <summary>Максимальное угловое смещение оболочки от параллакса, радианы (≈0.57°).</summary>
    public const double MaxParallaxRadians = 0.010;

    /// <summary>Постоянная сглаживания параллакса, секунды (движение звёзд не «дёргается»).</summary>
    public const double ParallaxSmoothingSeconds = 0.25;

    /// <summary>Высота кадра-фолбэка, если вьюпорт ещё не разложен (пиксели рендера).</summary>
    public const double FallbackRenderHeightPixels = 480.0;

    /// <summary>FOV-фолбэк для нефинитного значения (градусы).</summary>
    public const double FallbackFovDegrees = 75.0;

    /// <summary>Минимальный допустимый FOV, градусы (защита от деления на ноль).</summary>
    public const double MinFovDegrees = 1.0;

    /// <summary>Максимальный допустимый FOV, градусы.</summary>
    public const double MaxFovDegrees = 179.0;

    /// <summary>
    /// Угловой размер одного пикселя 3D-кадра, радианы: <c>FOV / высота кадра в пикселях рендера</c>.
    /// </summary>
    /// <remarks>
    /// Высота должна быть в пикселях <b>рендера</b> (уже умноженной на масштаб 3D-буфера):
    /// при <c>Scaling3DScale = 0.5</c> пиксель вдвое крупнее и звёзды должны светиться шире.
    /// </remarks>
    /// <param name="fieldOfViewDegrees">Вертикальный FOV камеры, градусы.</param>
    /// <param name="renderHeightPixels">Высота 3D-буфера в пикселях.</param>
    /// <returns>Угол пикселя, радианы (всегда конечное положительное число).</returns>
    public static double PixelAngleRadians(double fieldOfViewDegrees, double renderHeightPixels)
    {
        double fov = double.IsFinite(fieldOfViewDegrees)
            ? Math.Clamp(fieldOfViewDegrees, MinFovDegrees, MaxFovDegrees)
            : FallbackFovDegrees;
        double height = double.IsFinite(renderHeightPixels) && renderHeightPixels >= 1.0
            ? renderHeightPixels
            : FallbackRenderHeightPixels;
        return (fov * Math.PI / 180.0) / height;
    }

    /// <summary>Минимальный след звезды в пикселях для класса устройства.</summary>
    /// <param name="lowSpec">true — слабое устройство (крупнее минимальный след).</param>
    public static float MinPixelFootprint(bool lowSpec)
        => lowSpec ? LowSpecMinPixelFootprint : DefaultMinPixelFootprint;

    /// <summary>
    /// Вектор параллакса оболочек: доля скорости вдоль движения, радианы. Длина не превышает
    /// <paramref name="maxRadians"/>, поэтому смещение не накапливается и не «прыгает».
    /// </summary>
    /// <param name="velocity">Скорость корабля в единицах полосы (симуляция, AU/с или км/с).</param>
    /// <param name="maxSpeed">Максимальная скорость полосы для нормировки; ≤ 0 — смещения нет.</param>
    /// <param name="maxRadians">Верхняя граница углового смещения, радианы.</param>
    /// <returns>Вектор в «небесном» пространстве направлений; нулевой при нулевой скорости.</returns>
    public static Vector3D Parallax(Vector3D velocity, double maxSpeed, double maxRadians = MaxParallaxRadians)
    {
        if (!(maxSpeed > 0.0) || !double.IsFinite(maxSpeed) || !(maxRadians > 0.0))
        {
            return Vector3D.Zero;
        }

        double speed = velocity.Length;
        if (!(speed > 1e-12) || !double.IsFinite(speed))
        {
            return Vector3D.Zero;
        }

        double fraction = Math.Clamp(speed / maxSpeed, 0.0, 1.0);
        return velocity.Normalized() * (fraction * maxRadians);
    }

    /// <summary>
    /// Экспоненциальное сглаживание параллакса к цели (устойчиво к неравномерному шагу кадра).
    /// </summary>
    /// <param name="current">Текущее смещение.</param>
    /// <param name="target">Целевое смещение (обычно результат <see cref="Parallax"/>).</param>
    /// <param name="deltaSeconds">Шаг кадра, секунды.</param>
    /// <param name="smoothingSeconds">Постоянная сглаживания, секунды; ≤ 0 — мгновенно.</param>
    public static Vector3D Smooth(
        Vector3D current,
        Vector3D target,
        double deltaSeconds,
        double smoothingSeconds = ParallaxSmoothingSeconds)
    {
        if (!(smoothingSeconds > 0.0))
        {
            return target;
        }

        double delta = double.IsFinite(deltaSeconds) ? Math.Max(0.0, deltaSeconds) : 0.0;
        double blend = 1.0 - Math.Exp(-delta / smoothingSeconds);
        return current + ((target - current) * blend);
    }
}
