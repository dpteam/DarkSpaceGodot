using System;
using System.Globalization;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Core.Landing;

/// <summary>
/// Чистые культуронезависимые форматы посадки/поверхности (высота, вертикальная скорость, проценты,
/// координаты, гравитация). Не зависят от Godot и пригодны для unit-тестов.
/// </summary>
public static class LandingFormat
{
    /// <summary>Форматирует высоту над площадкой в километрах: «12.4 км».</summary>
    /// <param name="altitudeKm">Высота, км (отрицательные значения трактуются как 0).</param>
    public static string AltitudeKm(double altitudeKm)
        => Math.Max(0.0, altitudeKm).ToString("0.0", CultureInfo.InvariantCulture) + " км";

    /// <summary>Форматирует высоту над площадкой в метрах: «4.2 м» (для прогулки по поверхности).</summary>
    /// <param name="altitudeMeters">Высота, метры.</param>
    public static string AltitudeMeters(double altitudeMeters)
        => altitudeMeters.ToString("0.0", CultureInfo.InvariantCulture) + " м";

    /// <summary>Форматирует вертикальную скорость в км/с со знаком: «+1.2», «-18», «0.0».</summary>
    /// <param name="kilometersPerSecond">Вертикальная скорость, км/с.</param>
    public static string VerticalSpeedNumber(double kilometersPerSecond)
    {
        if (!double.IsFinite(kilometersPerSecond))
        {
            return "0.0";
        }

        return Math.Abs(kilometersPerSecond) >= 100.0
            ? kilometersPerSecond.ToString("+0;-0;0", CultureInfo.InvariantCulture)
            : kilometersPerSecond.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture);
    }

    /// <summary>Форматирует вертикальную скорость в км/с с единицей измерения.</summary>
    /// <param name="kilometersPerSecond">Вертикальная скорость, км/с.</param>
    public static string VerticalSpeedKmPerSec(double kilometersPerSecond)
        => VerticalSpeedNumber(kilometersPerSecond) + " км/с";

    /// <summary>Форматирует прогресс [0, 1] в целые проценты: «42».</summary>
    /// <param name="progress01">Доля выполнения.</param>
    public static string Percent(double progress01)
    {
        double clamped = double.IsFinite(progress01) ? Math.Clamp(progress01, 0.0, 1.0) : 0.0;
        return (clamped * 100.0).ToString("0", CultureInfo.InvariantCulture);
    }

    /// <summary>Форматирует широту и долготу площадки: «12.5° -45.0°».</summary>
    /// <param name="latitudeDeg">Широта, градусы.</param>
    /// <param name="longitudeDeg">Долгота, градусы.</param>
    public static string Coordinates(double latitudeDeg, double longitudeDeg)
        => latitudeDeg.ToString("0.0", CultureInfo.InvariantCulture) + "° "
            + longitudeDeg.ToString("0.0", CultureInfo.InvariantCulture) + "°";

    /// <summary>Форматирует гравитацию поверхности: «g 1.00 (9.8 м/с²)».</summary>
    /// <param name="gravityInEarthG">Гравитация в земных g.</param>
    public static string Gravity(double gravityInEarthG)
    {
        double g = double.IsFinite(gravityInEarthG) ? Math.Max(0.0, gravityInEarthG) : 0.0;
        double metersPerSecondSquared = ScaleModelV2.PhysicalMetersPerSecondSquared(
            g * ScaleModelV2.StandardGravity);
        return "g " + g.ToString("0.00", CultureInfo.InvariantCulture) + " ("
            + metersPerSecondSquared.ToString("0.0", CultureInfo.InvariantCulture) + " м/с²)";
    }

    /// <summary>Форматирует массу топлива с одним знаком после запятой.</summary>
    /// <param name="fuel">Топливо, единицы массы.</param>
    public static string Fuel(double fuel)
        => (double.IsFinite(fuel) ? Math.Max(0.0, fuel) : 0.0).ToString("0.0", CultureInfo.InvariantCulture);
}
