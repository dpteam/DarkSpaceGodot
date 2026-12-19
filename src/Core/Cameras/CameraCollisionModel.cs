using System;

namespace DarkSpace.Core.Cameras;

/// <summary>
/// Чистая модель границ камеры пешей прогулки: сферический отступ от стен, кламп по высоте
/// (пол/потолок) и безопасная дистанция от точки головы.
/// </summary>
/// <remarks>
/// <para>
/// Здесь нет Godot и физики: сюда приходят уже измеренные числа (доля безопасного хода сферы,
/// высоты пола/потолка из лучей), а функции лишь детерминированно превращают их в границы камеры.
/// Поэтому поведение одинаково в хабе станции, лифте, интерьере корабля и узких коридорах, а
/// ошибки вида «камера прошла сквозь стену» ловятся unit-тестами без запуска движка.
/// </para>
/// <para>
/// Единственный вход — арифметика (без <see cref="Random"/>, <c>DateTime</c>, <c>GetHashCode</c>):
/// одинаковые числа дают одинаковый кадр.
/// </para>
/// </remarks>
public static class CameraCollisionModel
{
    /// <summary>Минимальный радиус сферы камеры, метры (защита от нулевого near-clip).</summary>
    public const double MinCameraRadiusMeters = 0.02;

    /// <summary>Максимальная длина вертикального зонда пола/потолка, метры.</summary>
    public const double MaxVerticalProbeMeters = 4.0;

    /// <summary>Порог, ниже которого камера считается стоящей в голове (без луча), метры.</summary>
    public const double MinCastLengthMeters = 0.0001;

    /// <summary>
    /// Безопасная длина хода сферы по результату shape cast: доля хода до касания минус зазор.
    /// </summary>
    /// <param name="requestedDistanceMeters">Полная длина желаемого хода сферы, метры.</param>
    /// <param name="safeFraction">Доля безопасного хода 0..1 из физического shape cast.</param>
    /// <param name="wallMarginMeters">Зазор между сферой камеры и геометрией, метры.</param>
    /// <returns>Допустимая длина хода сферы, метры (не больше желаемой и не меньше нуля).</returns>
    public static double ResolveCastDistance(
        double requestedDistanceMeters,
        double safeFraction,
        double wallMarginMeters)
    {
        if (!double.IsFinite(requestedDistanceMeters) || requestedDistanceMeters <= 0.0)
        {
            return 0.0;
        }

        double fraction = double.IsFinite(safeFraction) ? Math.Clamp(safeFraction, 0.0, 1.0) : 0.0;
        double margin = Sanitize(wallMarginMeters);
        return Math.Max(0.0, (requestedDistanceMeters * fraction) - margin);
    }

    /// <summary>
    /// Клампит высоту камеры между полом и потолком с зазорами; отсутствующая граница
    /// (<see cref="double.NegativeInfinity"/> / <see cref="double.PositiveInfinity"/> или NaN) не режет.
    /// </summary>
    /// <param name="heightMeters">Желаемая высота центра камеры, метры.</param>
    /// <param name="floorMeters">Высота пола под игроком, метры (нечисловая — границы нет).</param>
    /// <param name="ceilingMeters">Высота потолка над игроком, метры (нечисловая — границы нет).</param>
    /// <param name="floorClearanceMeters">Зазор камеры над полом, метры.</param>
    /// <param name="ceilingClearanceMeters">Зазор камеры под потолком, метры.</param>
    /// <returns>Высота центра камеры внутри границ, метры.</returns>
    public static double ClampHeight(
        double heightMeters,
        double floorMeters,
        double ceilingMeters,
        double floorClearanceMeters,
        double ceilingClearanceMeters)
    {
        double floorGap = Sanitize(floorClearanceMeters);
        double ceilingGap = Sanitize(ceilingClearanceMeters);
        bool hasFloor = double.IsFinite(floorMeters);
        bool hasCeiling = double.IsFinite(ceilingMeters);

        double minY = hasFloor ? floorMeters + floorGap : double.NegativeInfinity;
        double maxY = hasCeiling ? ceilingMeters - ceilingGap : double.PositiveInfinity;

        if (!double.IsFinite(heightMeters))
        {
            if (hasFloor && hasCeiling)
            {
                return (minY + maxY) * 0.5;
            }

            return hasFloor ? minY : (hasCeiling ? maxY : 0.0);
        }

        // В очень тесной камере (лифт/ниша) зазоры могут пересечься: берём середину просвета,
        // а не «перевёрнутый» диапазон, иначе Math.Clamp бросил бы исключение.
        if (hasFloor && hasCeiling && maxY < minY)
        {
            return (minY + maxY) * 0.5;
        }

        return Math.Clamp(heightMeters, minY, maxY);
    }

    /// <summary>
    /// Радиус сферы камеры из near-clip: сфера не меньше near-плоскости, чтобы стена не попадала
    /// в кадр до отсечения, и не меньше <see cref="MinCameraRadiusMeters"/>.
    /// </summary>
    /// <param name="nearPlaneMeters">Ближняя плоскость отсечения, метры.</param>
    /// <param name="radiusScale">Множитель запаса поверх near-clip (обычно 1.5–2.0).</param>
    public static double RadiusFromNearPlane(double nearPlaneMeters, double radiusScale)
    {
        double near = double.IsFinite(nearPlaneMeters) ? Math.Max(0.0, nearPlaneMeters) : 0.0;
        double scale = double.IsFinite(radiusScale) && radiusScale > 0.0 ? radiusScale : 1.5;
        return Math.Max(MinCameraRadiusMeters, near * scale);
    }

    /// <summary>Безопасная дистанция до стены: дальше попадания с учётом радиуса и зазора.</summary>
    /// <param name="desiredDistanceMeters">Желаемая дистанция, метры.</param>
    /// <param name="hitDistanceMeters">Расстояние до попадания, метры (0/NaN — попадания нет).</param>
    /// <param name="wallMarginMeters">Зазор до стены, метры.</param>
    /// <param name="cameraRadiusMeters">Радиус сферы камеры, метры.</param>
    public static double ResolveHitDistance(
        double desiredDistanceMeters,
        double hitDistanceMeters,
        double wallMarginMeters,
        double cameraRadiusMeters)
    {
        if (!double.IsFinite(desiredDistanceMeters) || desiredDistanceMeters <= 0.0)
        {
            return 0.0;
        }

        if (!double.IsFinite(hitDistanceMeters) || hitDistanceMeters <= 0.0)
        {
            return desiredDistanceMeters;
        }

        double clearance = Sanitize(wallMarginMeters) + Sanitize(cameraRadiusMeters);
        return Math.Clamp(hitDistanceMeters - clearance, 0.0, desiredDistanceMeters);
    }

    private static double Sanitize(double value) => double.IsFinite(value) && value > 0.0 ? value : 0.0;
}