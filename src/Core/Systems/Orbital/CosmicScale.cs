using System;
using System.Globalization;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.Systems.Orbital;

/// <summary>Визуальный класс планеты по её физическому радиусу.</summary>
public enum PlanetSizeClass
{
    /// <summary>Карликовая/малая планета (радиус меньше 4000 км).</summary>
    Dwarf = 0,

    /// <summary>Обычная планета земного класса (4000–6500 км).</summary>
    Terrestrial = 1,

    /// <summary>Суперземля (6500–16 000 км).</summary>
    SuperEarth = 2,

    /// <summary>Ледяной или субгигант (16 000–50 000 км).</summary>
    IceGiant = 3,

    /// <summary>Газовый гигант (≥ 50 000 км).</summary>
    GasGiant = 4,
}

/// <summary>
/// Размещение тела в полосе P (1 единица рендера = 1 км): видимая дистанция, видимый радиус
/// и коэффициент сжатия дистанции/радиуса, сохраняющий истинный угловой размер.
/// </summary>
/// <param name="DistanceKm">Видимая дистанция от камеры до центра тела, км.</param>
/// <param name="VisualRadiusKm">Видимый радиус тела, км.</param>
/// <param name="CompressionFactor">Отношение видимой дистанции к реальной (&lt; 1 — тело сжато к камере).</param>
/// <param name="Compressed">Было ли применено сжатие из-за предела дальней плоскости.</param>
public readonly record struct BodyPlacement(
    double DistanceKm,
    double VisualRadiusKm,
    double CompressionFactor,
    bool Compressed)
{
    /// <summary>Ближайшая к камере точка видимой поверхности, км.</summary>
    public double NearSurfaceKm => DistanceKm - VisualRadiusKm;

    /// <summary>Дальняя точка видимой сферы, км.</summary>
    public double FarSurfaceKm => DistanceKm + VisualRadiusKm;

    /// <summary>Истинный угловой диаметр видимой сферы, градусы.</summary>
    public double AngularDiameterDegrees
        => CosmicScale.AngularDiameterDegrees(DistanceKm, VisualRadiusKm);
}

/// <summary>
/// Чистый слой согласования масштабов представления с физическими размерами ядра V2.
/// </summary>
/// <remarks>
/// <para>
/// Ядро хранит длины в а.е., а полоса P рендерит 1 единицу как 1 км. При реальных размерах
/// (планета 24 592 км, станция 2 км, корабль 20 м) и малой ближней плоскости у станции
/// (0.005 км) предел отношения far/near (2·10⁵) даёт far = 1000 км — меньше орбиты станции.
/// Чтобы не ломать глубину/light culler и не терять планету, далёкое тело сжимается к камере
/// по той же оси: дистанция и радиус умножаются на один коэффициент, поэтому направление на
/// маркер HUD и угловой размер сохраняются точно, а ближняя точка сферы попадает в far.
/// Вблизи поверхности (когда ближняя часть сферы уже в пределах far) сжатие не применяется.
/// </para>
/// <para>
/// Модуль детерминирован, не зависит от Godot и системных часов; используется полётом
/// (<c>FlightScaleBands</c>/<c>SystemFlightView</c>) и проверяется unit-тестами.
/// </para>
/// </remarks>
public static class CosmicScale
{
    /// <summary>Длина корпуса «Утренней Звезды» по интерьеру, км (20 м).</summary>
    public const double ShipLengthKm = 0.020;

    /// <summary>Длина процедурной модели <c>DockedShipModel</c> в её локальных единицах (нос–сопла).</summary>
    public const double DockedShipModelLengthUnits = 4.70;

    /// <summary>Масштаб модели корабля в полосе P: км на локальную единицу модели (≈ 20 м длина).</summary>
    public const double DockedShipModelScaleKmPerUnit = ShipLengthKm / DockedShipModelLengthUnits;

    /// <summary>Доля дальней плоскости, в которую должна помещаться ближняя точка видимой сферы планеты в P.</summary>
    public const double PlanetFrontFarFraction = 0.85;

    /// <summary>Доля дальней плоскости для ближней точки видимой сферы звезды в P (позади планеты).</summary>
    public const double StarFrontFarFraction = 0.97;

    /// <summary>Верхняя граница радиуса карликовой планеты, км.</summary>
    public const double DwarfRadiusKmMax = 4_000.0;

    /// <summary>Верхняя граница радиуса обычной планеты, км.</summary>
    public const double TerrestrialRadiusKmMax = 6_500.0;

    /// <summary>Верхняя граница радиуса суперземли, км.</summary>
    public const double SuperEarthRadiusKmMax = 16_000.0;

    /// <summary>Верхняя граница радиуса ледяного гиганта/субгиганта, км.</summary>
    public const double IceGiantRadiusKmMax = 50_000.0;

    /// <summary>Число уровней 24-битного буфера глубины (для оценки разрешения по глубине).</summary>
    public const double DepthLevels24Bit = 16_777_216.0;

    /// <summary>
    /// Классифицирует планету по физическому радиусу: карлик / земная / суперземля / ледяной / газовый.
    /// </summary>
    /// <param name="radiusKm">Физический радиус планеты, км.</param>
    /// <returns>Визуальный класс планеты.</returns>
    public static PlanetSizeClass ClassifyPlanetRadius(double radiusKm)
    {
        if (!double.IsFinite(radiusKm) || radiusKm <= 0.0)
        {
            return PlanetSizeClass.Dwarf;
        }

        if (radiusKm < DwarfRadiusKmMax)
        {
            return PlanetSizeClass.Dwarf;
        }

        if (radiusKm < TerrestrialRadiusKmMax)
        {
            return PlanetSizeClass.Terrestrial;
        }

        if (radiusKm < SuperEarthRadiusKmMax)
        {
            return PlanetSizeClass.SuperEarth;
        }

        return radiusKm < IceGiantRadiusKmMax ? PlanetSizeClass.IceGiant : PlanetSizeClass.GasGiant;
    }

    /// <summary>Классифицирует планету по типу из ядра (радиус берётся из <see cref="ScaleModelV2.Planet"/>).</summary>
    /// <param name="type">Тип планеты.</param>
    /// <returns>Визуальный класс планеты.</returns>
    public static PlanetSizeClass ClassifyPlanet(PlanetType type)
        => ClassifyPlanetRadius(ScaleModelV2.Planet(type).RadiusKm);

    /// <summary>Русское название класса планеты для подписей и документации.</summary>
    /// <param name="sizeClass">Визуальный класс.</param>
    /// <returns>Человекочитаемое название класса.</returns>
    public static string PlanetClassName(PlanetSizeClass sizeClass) => sizeClass switch
    {
        PlanetSizeClass.Dwarf => "карликовая",
        PlanetSizeClass.Terrestrial => "обычная",
        PlanetSizeClass.SuperEarth => "суперземля",
        PlanetSizeClass.IceGiant => "ледяной гигант",
        PlanetSizeClass.GasGiant => "газовый гигант",
        _ => "обычная",
    };

    /// <summary>Угловой диаметр сферы радиуса <paramref name="radiusKm"/> с дистанции <paramref name="distanceKm"/>, градусы.</summary>
    /// <param name="distanceKm">Дистанция до центра сферы, км.</param>
    /// <param name="radiusKm">Радиус сферы, км.</param>
    /// <returns>Угловой диаметр в градусах (0 при некорректных/неконечных данных).</returns>
    public static double AngularDiameterDegrees(double distanceKm, double radiusKm)
    {
        if (!double.IsFinite(distanceKm) || !double.IsFinite(radiusKm) || distanceKm <= 0.0 || radiusKm <= 0.0)
        {
            return 0.0;
        }

        double ratio = radiusKm / distanceKm;
        if (ratio >= 1.0)
        {
            return 180.0;
        }

        return 2.0 * Math.Asin(ratio) * (180.0 / Math.PI);
    }

    /// <summary>
    /// Диаметр проекции сферы на экране в пикселях по вертикальному FOV и высоте вьюпорта
    /// (перспективная проекция: <c>height · (R/d) / tan(FOV/2)</c>).
    /// </summary>
    /// <param name="distanceKm">Дистанция до центра сферы, км.</param>
    /// <param name="radiusKm">Радиус сферы, км.</param>
    /// <param name="verticalFovDegrees">Вертикальный угол обзора камеры, градусы.</param>
    /// <param name="viewportHeightPx">Высота вьюпорта, пиксели.</param>
    /// <returns>Диаметр проекции в пикселях.</returns>
    public static double ScreenDiameterPixels(
        double distanceKm,
        double radiusKm,
        double verticalFovDegrees,
        double viewportHeightPx)
    {
        if (!double.IsFinite(distanceKm) || !double.IsFinite(radiusKm) || distanceKm <= 0.0 || radiusKm <= 0.0
            || !double.IsFinite(verticalFovDegrees) || verticalFovDegrees <= 0.0 || verticalFovDegrees >= 180.0
            || !double.IsFinite(viewportHeightPx) || viewportHeightPx <= 0.0)
        {
            return 0.0;
        }

        double halfFov = verticalFovDegrees * 0.5 * (Math.PI / 180.0);
        double tanHalf = Math.Tan(halfFov);
        if (!(tanHalf > 1e-12))
        {
            return 0.0;
        }

        return viewportHeightPx * (radiusKm / distanceKm) / tanHalf;
    }

    /// <summary>
    /// Размещает тело в полосе P так, чтобы его ближняя видимая точка помещалась в
    /// <paramref name="frontFarFraction"/>·far. Дистанция и радиус сжимаются одним коэффициентом,
    /// поэтому угловой размер и направление сохраняются; если тело уже помещается — без изменений.
    /// </summary>
    /// <param name="distanceKm">Реальная дистанция до центра, км.</param>
    /// <param name="radiusKm">Реальный радиус, км.</param>
    /// <param name="farKm">Дальняя плоскость камеры в полосе P, км.</param>
    /// <param name="frontFarFraction">Доля far для ближней точки сферы (0..1).</param>
    /// <returns>Параметры видимого размещения тела.</returns>
    public static BodyPlacement PlaceBody(double distanceKm, double radiusKm, double farKm, double frontFarFraction)
    {
        if (!double.IsFinite(distanceKm) || !double.IsFinite(radiusKm) || distanceKm <= 0.0 || radiusKm <= 0.0
            || !double.IsFinite(farKm) || farKm <= 0.0 || !double.IsFinite(frontFarFraction) || frontFarFraction <= 0.0)
        {
            return new BodyPlacement(
                Math.Max(0.0, distanceKm),
                Math.Max(0.0, radiusKm),
                1.0,
                false);
        }

        if (distanceKm <= radiusKm)
        {
            // Камера внутри/на поверхности сферы: сжатие бессмысленно и сломало бы near.
            return new BodyPlacement(distanceKm, radiusKm, 1.0, false);
        }

        double nearSurface = distanceKm - radiusKm;
        double farSurface = distanceKm + radiusKm;
        double fraction = Math.Min(1.0, frontFarFraction);
        double frontLimit = fraction * farKm;

        if (nearSurface <= frontLimit)
        {
            // Ближняя точка видимой сферы уже впереди far (в т.ч. полёт у поверхности, где виден
            // только ближний капсульный сегмент) — сжатие не нужно и сломало бы near.
            return new BodyPlacement(distanceKm, radiusKm, 1.0, false);
        }

        double factor = frontLimit / nearSurface;
        // Дальняя точка сферы тоже должна оставаться внутри far (актуально для далёких крупных тел).
        double farLimitFactor = farKm / farSurface;
        if (factor > farLimitFactor)
        {
            factor = farLimitFactor;
        }

        if (factor >= 1.0 - 1e-12)
        {
            return new BodyPlacement(distanceKm, radiusKm, 1.0, false);
        }

        double safeFactor = Math.Max(0.0, factor);
        return new BodyPlacement(
            distanceKm * safeFactor,
            radiusKm * safeFactor,
            safeFactor,
            true);
    }

    /// <summary>Ближняя плоскость орбитальной полосы (а.е.) по зазору до ближайшей поверхности.</summary>
    /// <param name="clearanceAu">Зазор до ближайшей поверхности, а.е.</param>
    /// <param name="minAu">Минимальная ближняя плоскость, а.е.</param>
    /// <param name="maxAu">Максимальная ближняя плоскость, а.е.</param>
    /// <param name="clearanceFactor">Доля зазора.</param>
    /// <returns>Ближняя плоскость, а.е.</returns>
    public static double OrbitNearAu(double clearanceAu, double minAu, double maxAu, double clearanceFactor)
    {
        double clearance = Math.Max(0.0, clearanceAu);
        return Math.Clamp(clearanceFactor * clearance, minAu, maxAu);
    }

    /// <summary>Ближняя плоскость планетарной полосы (км) по зазору до ближайшей поверхности.</summary>
    /// <param name="clearanceKm">Зазор до ближайшей поверхности, км.</param>
    /// <param name="minKm">Минимальная ближняя плоскость, км.</param>
    /// <param name="maxKm">Максимальная ближняя плоскость, км.</param>
    /// <param name="clearanceFactor">Доля зазора.</param>
    /// <returns>Ближняя плоскость, км.</returns>
    public static double PlanetNearKm(double clearanceKm, double minKm, double maxKm, double clearanceFactor)
    {
        double clearance = Math.Max(0.0, clearanceKm);
        return Math.Clamp(clearanceFactor * clearance, minKm, maxKm);
    }

    /// <summary>Дальняя плоскость планетарной полосы (км): не меньше минимума и покрывает два радиуса Хилла.</summary>
    /// <param name="hillRadiusAu">Радиус Хилла планеты, а.е.</param>
    /// <param name="minKm">Минимальная дальняя плоскость, км.</param>
    /// <param name="maxKm">Потолок дальней плоскости, км.</param>
    /// <returns>Дальняя плоскость, км.</returns>
    public static double PlanetFarKm(double hillRadiusAu, double minKm, double maxKm)
    {
        double hillKm = Math.Max(0.0, hillRadiusAu) * ScaleModelV2.AuKm;
        return Math.Clamp(Math.Max(minKm, 2.0 * hillKm), minKm, maxKm);
    }

    /// <summary>Ограничивает дальнюю плоскость отношением far/near для защиты light culler в Compatibility/ANGLE.</summary>
    /// <param name="farKm">Желаемая дальняя плоскость, км.</param>
    /// <param name="nearKm">Ближняя плоскость, км.</param>
    /// <param name="ratioMax">Максимальное отношение far/near.</param>
    /// <returns>Скорректированная дальняя плоскость, км.</returns>
    public static double ClampFarByRatioKm(double farKm, double nearKm, double ratioMax)
    {
        if (!double.IsFinite(farKm) || farKm <= 0.0)
        {
            return 0.0;
        }

        if (!double.IsFinite(nearKm) || nearKm <= 0.0 || !double.IsFinite(ratioMax) || ratioMax <= 0.0)
        {
            return farKm;
        }

        return Math.Min(farKm, nearKm * ratioMax);
    }

    /// <summary>
    /// Оценка разрешения 24-битного буфера глубины на дистанции <paramref name="distanceKm"/>
    /// при ближней плоскости <paramref name="nearKm"/>: <c>z² / (near · 2²⁴)</c>.
    /// </summary>
    /// <param name="distanceKm">Дистанция от камеры, км.</param>
    /// <param name="nearKm">Ближняя плоскость, км.</param>
    /// <returns>Шаг глубины в км (0 при некорректных данных).</returns>
    public static double DepthResolutionKm(double distanceKm, double nearKm)
    {
        if (!double.IsFinite(distanceKm) || distanceKm <= 0.0 || !double.IsFinite(nearKm) || nearKm <= 0.0)
        {
            return 0.0;
        }

        return distanceKm * distanceKm / (nearKm * DepthLevels24Bit);
    }

    /// <summary>Форматирует дистанцию в AU: ближе 0.01 а.е. — в километрах, иначе в а.е.</summary>
    /// <param name="distanceAu">Дистанция, а.е.</param>
    /// <returns>Строка для HUD.</returns>
    public static string FormatDistanceAu(double distanceAu)
    {
        if (!double.IsFinite(distanceAu) || distanceAu < 0.0)
        {
            return "—";
        }

        if (distanceAu < 0.01)
        {
            double km = distanceAu * ScaleModelV2.AuKm;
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
    /// <returns>Строка для HUD.</returns>
    public static string FormatAltitudeKm(double altitudeKm)
        => Math.Max(0.0, altitudeKm).ToString("0.0", CultureInfo.InvariantCulture) + " км";

    /// <summary>Форматирует скорость в AU/с: обычный полёт — 4 знака, суперкруиз — 2 знака.</summary>
    /// <param name="speedAu">Скорость, а.е./с (игровые секунды).</param>
    /// <param name="supercruise">Активен ли суперкруиз.</param>
    /// <returns>Строка для HUD.</returns>
    public static string FormatSpeedAu(double speedAu, bool supercruise)
    {
        double speed = Math.Max(0.0, speedAu);
        return supercruise
            ? speed.ToString("0.00", CultureInfo.InvariantCulture) + " а.е./с"
            : speed.ToString("0.0000", CultureInfo.InvariantCulture) + " а.е./с";
    }

    /// <summary>Форматирует Δv в AU/с.</summary>
    /// <param name="deltaVAu">Характеристическая скорость, а.е./с.</param>
    /// <returns>Строка для HUD.</returns>
    public static string FormatDeltaVAu(double deltaVAu)
        => Math.Max(0.0, deltaVAu).ToString("0.000", CultureInfo.InvariantCulture) + " а.е./с";
}
