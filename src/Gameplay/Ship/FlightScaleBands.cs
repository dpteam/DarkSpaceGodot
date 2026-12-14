using System;
using System.Globalization;
using DarkSpace.Core.Systems.Orbital;

namespace DarkSpace.Gameplay.Ship;

/// <summary>
/// Полоса масштаба рендера полёта: какие единицы и какие плоскости отсечения использовать.
/// </summary>
public enum FlightRenderBand
{
    /// <summary>Орбитальная полоса: 1 единица рендера = 1 а.е., origin — корабль.</summary>
    Orbit = 0,

    /// <summary>Планетарная полоса: 1 единица рендера = 1 км, origin — корабль у планеты/станции.</summary>
    Planet = 1,

    /// <summary>Полоса посадки: 3D-сцена скрыта, работает посадочный оверлей.</summary>
    Landing = 2,
}

/// <summary>
/// Константы и формулы полос масштаба V2 для слоя представления, а также человекочитаемые форматы AU/км.
/// </summary>
/// <remarks>
/// Ядро и снимок всегда хранят длины в AU (1 AU = 149 597 870.7 км), время — в игровых секундах
/// (κ = 52 596). Здесь только перевод в единицы рендера и текстовые форматы; детерминированная
/// математика ядра не дублируется.
/// </remarks>
public static class FlightScaleBands
{
    /// <summary>Километров в одной астрономической единице (IAU 2012).</summary>
    public const double AuKm = ScaleModelV2.AuKm;

    /// <summary>Дальность сканера в орбитальной полосе, а.е.</summary>
    public const double ScannerRangeAu = 45.0;

    /// <summary>Опорная дистанция логарифмической шкалы сканера, а.е.</summary>
    public const double ScannerLogBaseAu = 0.5;

    /// <summary>Дальняя плоскость орбитальной полосы, а.е. (перекрывает систему 2·45 + запас).</summary>
    public const double OrbitFarAu = 100.0;

    /// <summary>Минимальная ближняя плоскость орбитальной полосы, а.е. (в Compatibility/ANGLE ниже нельзя).</summary>
    public const double OrbitNearMinAu = 1.0e-4;

    /// <summary>Максимальная ближняя плоскость орбитальной полосы, а.е.</summary>
    public const double OrbitNearMaxAu = 0.01;

    /// <summary>Ограничение отношения far/near в орбитальной полосе (защита light culler в ANGLE).</summary>
    public const double OrbitFarNearRatioMax = 5.0e5;

    /// <summary>Доля зазора до ближайшей поверхности для ближней плоскости орбитальной полосы.</summary>
    public const double OrbitNearClearanceFactor = 0.05;

    /// <summary>Минимальная ближняя плоскость планетарной полосы, км.</summary>
    public const double PlanetNearMinKm = 0.005;

    /// <summary>Максимальная ближняя плоскость планетарной полосы, км.</summary>
    public const double PlanetNearMaxKm = 20.0;

    /// <summary>Доля зазора до ближайшей поверхности для ближней плоскости планетарной полосы.</summary>
    public const double PlanetNearClearanceFactor = 0.02;

    /// <summary>Базовая дальняя плоскость планетарной полосы, км.</summary>
    public const double PlanetFarMinKm = 3.0e6;

    /// <summary>Потолок дальней плоскости планетарной полосы, км.</summary>
    public const double PlanetFarMaxKm = 2.0e8;

    /// <summary>
    /// Максимальное отношение far/near в планетарной полосе: при near ~0.007 км (стыковка)
    /// огромное far ломает frustum light culler в Compatibility/ANGLE, поэтому far поджимается.
    /// </summary>
    public const double PlanetFarNearRatioMax = 2.0e5;

    /// <summary>Ближняя плоскость полосы посадки, км.</summary>
    public const double LandingNearKm = 0.002;

    /// <summary>Дальняя плоскость полосы посадки, км.</summary>
    public const double LandingFarKm = 150.0;

    /// <summary>Смещение глаза камеры от центра корабля в орбитальной полосе, а.е. (0 — без параллакса).</summary>
    public const float OrbitEyeOffsetAu = 0.0f;

    /// <summary>Смещение глаза камеры от центра корабля в планетарной полосе, км (20 м).</summary>
    public const float PlanetEyeOffsetKm = 0.02f;

    /// <summary>Гистерезис переключения полосы O↔P (5 %).</summary>
    public const double BandHysteresis = 1.05;

    /// <summary>Сколько единиц рендера приходится на 1 а.е. в данной полосе.</summary>
    /// <param name="band">Полоса масштаба.</param>
    public static double UnitsPerAu(FlightRenderBand band)
        => band == FlightRenderBand.Orbit ? 1.0 : AuKm;

    /// <summary>Радиус планетарной полосы для тела: 2.5·a_станции для планеты-хозяина станции, иначе локальный фрейм 8·R.</summary>
    /// <param name="model">Модель системы.</param>
    /// <param name="bodyIndex">Индекс планеты.</param>
    public static double PlanetBandRadiusAu(StarSystemModel model, int bodyIndex)
    {
        if (model.Station is { } station && station.HostBodyIndex == bodyIndex)
        {
            return Math.Max(2.5 * station.OrbitRadius, 8.0 * model.BodyRadius(bodyIndex));
        }

        return model.LocalFrameRadius(bodyIndex);
    }

    /// <summary>Ближняя плоскость орбитальной полосы по зазору до ближайшей поверхности, а.е.</summary>
    /// <param name="clearanceAu">Зазор до ближайшей поверхности, а.е. (отрицательный трактуется как 0).</param>
    public static double OrbitNear(double clearanceAu)
    {
        double clearance = Math.Max(0.0, clearanceAu);
        return Math.Clamp(OrbitNearClearanceFactor * clearance, OrbitNearMinAu, OrbitNearMaxAu);
    }

    /// <summary>Ближняя плоскость планетарной полосы по зазору до ближайшей поверхности, км.</summary>
    /// <param name="clearanceKm">Зазор до ближайшей поверхности, км (отрицательный трактуется как 0).</param>
    public static double PlanetNear(double clearanceKm)
    {
        double clearance = Math.Max(0.0, clearanceKm);
        return Math.Clamp(PlanetNearClearanceFactor * clearance, PlanetNearMinKm, PlanetNearMaxKm);
    }

    /// <summary>Дальняя плоскость планетарной полосы: не меньше 3 млн км и покрывает 2 радиуса Хилла.</summary>
    /// <param name="hillRadiusAu">Радиус Хилла планеты, а.е.</param>
    public static double PlanetFar(double hillRadiusAu)
    {
        double hillKm = Math.Max(0.0, hillRadiusAu) * AuKm;
        return Math.Clamp(Math.Max(PlanetFarMinKm, 2.0 * hillKm), PlanetFarMinKm, PlanetFarMaxKm);
    }

    /// <summary>Переводит ускорение свободного падения в долях земного g в м/с² (физический эквивалент V2).</summary>
    /// <param name="gravityInEarthG">Гравитация в земных g (например, <c>PlanetData.Gravity</c>).</param>
    public static double GravityMetersPerSecondSquared(double gravityInEarthG)
        => ScaleModelV2.PhysicalMetersPerSecondSquared(gravityInEarthG * ScaleModelV2.StandardGravity);

    /// <summary>Форматирует дистанцию в AU: ближе 0.01 а.е. — в километрах, иначе в а.е.</summary>
    /// <param name="distanceAu">Дистанция, а.е.</param>
    public static string FormatDistanceAu(double distanceAu)
    {
        if (!double.IsFinite(distanceAu) || distanceAu < 0.0)
        {
            return "—";
        }

        if (distanceAu < 0.01)
        {
            double km = distanceAu * AuKm;
            return km < 100.0
                ? km.ToString("0.0", CultureInfo.InvariantCulture) + " км"
                : km.ToString("0", CultureInfo.InvariantCulture) + " км";
        }

        return distanceAu < 10.0
            ? distanceAu.ToString("0.000", CultureInfo.InvariantCulture) + " а.е."
            : distanceAu.ToString("0.00", CultureInfo.InvariantCulture) + " а.е.";
    }

    /// <summary>Форматирует высоту в км для посадочного HUD.</summary>
    /// <param name="altitudeKm">Высота, км.</param>
    public static string FormatAltitudeKm(double altitudeKm)
        => Math.Max(0.0, altitudeKm).ToString("0.0", CultureInfo.InvariantCulture) + " км";

    /// <summary>Форматирует скорость в AU/с: обычный полёт — 4 знака, суперкруиз — 2 знака.</summary>
    /// <param name="speedAu">Скорость, а.е./с.</param>
    /// <param name="supercruise">Активен ли суперкруиз.</param>
    public static string FormatSpeedAu(double speedAu, bool supercruise)
    {
        double speed = Math.Max(0.0, speedAu);
        return supercruise
            ? speed.ToString("0.00", CultureInfo.InvariantCulture) + " а.е./с"
            : speed.ToString("0.0000", CultureInfo.InvariantCulture) + " а.е./с";
    }

    /// <summary>Форматирует Δv в AU/с.</summary>
    /// <param name="deltaVAu">Характеристическая скорость, а.е./с.</param>
    public static string FormatDeltaVAu(double deltaVAu)
        => Math.Max(0.0, deltaVAu).ToString("0.000", CultureInfo.InvariantCulture) + " а.е./с";
}
