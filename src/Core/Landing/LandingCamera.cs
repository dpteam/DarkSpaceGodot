using System;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Landing;

/// <summary>
/// Поза посадочной камеры в локальном кадре площадки (метры; X — вправо, Y — вверх, Z — назад;
/// нос корабля смотрит в −Z). Чистые данные без Godot.
/// </summary>
/// <param name="Position">Позиция камеры относительно центра площадки, метры.</param>
/// <param name="Forward">Единичное направление взгляда в локальном кадре.</param>
/// <param name="Fov">Вертикальный угол обзора, градусы.</param>
public readonly record struct LandingCameraPose(Vector3D Position, Vector3D Forward, double Fov);

/// <summary>
/// Единая траектория посадочной камеры: от высокой точки над площадкой (стык с 3D-миром полёта)
/// до кокпита корабля на площадке. Используется <c>SurfaceWorldView</c> и для снижения, и для
/// взлёта (в обратную сторону), поэтому камера нигде не «прыгает» между разными картинками.
/// </summary>
/// <remarks>
/// Доля <c>camera01</c> берётся из <see cref="LandingTransitionPolicy"/>: 0 — кокпит у площадки
/// (совпадает с <see cref="Cockpit"/>), 1 — верхняя точка (~820 м над площадкой, взгляд с небольшим
/// наклоном к горизонту). Высота растёт как <c>camera01^2.6</c>, поэтому основное время камера
/// проводит вблизи поверхности, а верхняя точка достигается только под атмосферной дымкой.
/// </remarks>
public static class LandingCameraRig
{
    /// <summary>Позиция камеры в кокпите по X, метры.</summary>
    public const double CockpitX = 0.0;

    /// <summary>Позиция камеры в кокпите по высоте, метры.</summary>
    public const double CockpitY = 1.16;

    /// <summary>Позиция камеры в кокпите по Z (чуть впереди центра площадки), метры.</summary>
    public const double CockpitZ = -0.28;

    /// <summary>Вертикальный FOV кокпита, градусы.</summary>
    public const double CockpitFov = 72.0;

    /// <summary>Высота верхней точки захода над кокпитом, метры.</summary>
    public const double HighAltitudeMeters = 820.0;

    /// <summary>Отход камеры назад (в +Z) в верхней точке захода, метры.</summary>
    public const double HighBackOffsetMeters = 72.0;

    /// <summary>Наклон взгляда вниз в верхней точке захода, градусы.</summary>
    public const double HighPitchDegrees = 24.0;

    /// <summary>Вертикальный FOV в верхней точке захода, градусы.</summary>
    public const double HighFov = 62.0;

    private const double DescentAltitudeExponent = 2.6;

    /// <summary>Угол взгляда кокпита вниз, градусы (соответствует <see cref="CockpitForward"/>).</summary>
    public static double CockpitPitchDegrees => Math.Atan(0.035) * (180.0 / Math.PI);

    /// <summary>Единичное направление взгляда из кокпита (вдоль носа, чуть к горизонту).</summary>
    public static Vector3D CockpitForward => new Vector3D(0.0, -0.035, -1.0).Normalized();

    /// <summary>Поза кокпита на площадке.</summary>
    public static LandingCameraPose Cockpit => new(
        new Vector3D(CockpitX, CockpitY, CockpitZ),
        CockpitForward,
        CockpitFov);

    /// <summary>Поза посадочной камеры для доли <paramref name="camera01"/> [0, 1].</summary>
    /// <param name="camera01">0 — кокпит у площадки, 1 — верхняя точка над площадкой.</param>
    public static LandingCameraPose ForSurfaceCamera(double camera01)
    {
        double c = double.IsFinite(camera01) ? Math.Clamp(camera01, 0.0, 1.0) : 0.0;
        if (c <= 0.0)
        {
            return Cockpit;
        }

        double height = HighAltitudeMeters * Math.Pow(c, DescentAltitudeExponent);
        double back = HighBackOffsetMeters * c * c;
        double eased = c * c * (3.0 - (2.0 * c));
        double pitchDegrees = CockpitPitchDegrees + ((HighPitchDegrees - CockpitPitchDegrees) * eased);
        double pitch = pitchDegrees * (Math.PI / 180.0);
        var forward = new Vector3D(0.0, -Math.Sin(pitch), -Math.Cos(pitch));
        var position = new Vector3D(CockpitX, CockpitY + height, CockpitZ + back);
        double fov = CockpitFov + ((HighFov - CockpitFov) * eased);
        return new LandingCameraPose(position, forward, fov);
    }

    /// <summary>Высота камеры над кокпитом (метры) для доли <paramref name="camera01"/>.</summary>
    /// <param name="camera01">0 — кокпит у площадки, 1 — верхняя точка над площадкой.</param>
    public static double HeightMeters(double camera01)
        => ForSurfaceCamera(camera01).Position.Y - CockpitY;
}
