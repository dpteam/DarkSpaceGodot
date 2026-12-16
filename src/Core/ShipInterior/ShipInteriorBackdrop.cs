using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;

namespace DarkSpace.Core.ShipInterior;

/// <summary>Режим окружения за иллюминаторами интерьера корабля.</summary>
public enum ShipInteriorBackdropMode
{
    /// <summary>Открытый космос вдали от тел: звёзды/звезда и, возможно, далёкие маленькие планеты.</summary>
    DeepSpace,

    /// <summary>Корабль рядом с планетой (в локальной зоне тела): крупный диск этой планеты.</summary>
    OrbitingPlanet,

    /// <summary>Корабль пристыкован к станции: док-узел станции и планета-хозяин.</summary>
    DockedStation,
}

/// <summary>
/// Направление из корабля на объект в локальных осях интерьера (метры/безразмерно):
/// <see cref="Right"/> — вправо (+X), <see cref="Up"/> — вверх (+Y), <see cref="Forward"/> — к носу (−Z в сцене).
/// </summary>
/// <param name="Right">Компонента вправо.</param>
/// <param name="Up">Компонента вверх.</param>
/// <param name="Forward">Компонента вперёд (к носу).</param>
public readonly record struct ShipInteriorDirection(double Right, double Up, double Forward)
{
    /// <summary>Длина вектора направления.</summary>
    public double Length => Math.Sqrt((Right * Right) + (Up * Up) + (Forward * Forward));

    /// <summary>Возвращает нормализованное направление (или направление на нос, если длина близка к нулю).</summary>
    public ShipInteriorDirection Normalized()
    {
        double length = Length;
        return length > 1e-9
            ? new ShipInteriorDirection(Right / length, Up / length, Forward / length)
            : new ShipInteriorDirection(0.0, 0.0, 1.0);
    }

    /// <summary>
    /// Переводит мировой вектор (ядро, оси корабля right/up/forward = +X/+Z/−Y)
    /// в локальные оси интерьера с учётом ориентации корабля.
    /// </summary>
    /// <param name="shipOrientation">Ориентация корабля (кватернион ядра).</param>
    /// <param name="worldDirection">Направление в мировых координатах ядра.</param>
    public static ShipInteriorDirection FromWorld(Quaternion shipOrientation, Vector3D worldDirection)
    {
        (double forward, double strafe, double lift) = ShipAxes.WorldToLocal(shipOrientation, worldDirection);
        return new ShipInteriorDirection(strafe, lift, forward).Normalized();
    }
}

/// <summary>Видимый за окном диск небесного тела (планеты/луны) с реальными направлением, размером и типом.</summary>
/// <param name="BodyIndex">Индекс тела в модели системы.</param>
/// <param name="Name">Название планеты.</param>
/// <param name="Type">Тип планеты (шейдер/палитра).</param>
/// <param name="Seed">Сид планеты (рисунок поверхности).</param>
/// <param name="Direction">Направление из корабля в локальных осях интерьера.</param>
/// <param name="DistanceAu">Расстояние от корабля до центра тела, а.е.</param>
/// <param name="AngularRadiusRadians">Угловой радиус диска, радианы (asin(R/d)).</param>
/// <param name="IsPrimary">Главное тело текущего контекста (планета в локальной зоне/хозяин дока).</param>
public sealed record ShipInteriorCelestialDisc(
    int BodyIndex,
    string Name,
    PlanetType Type,
    ulong Seed,
    ShipInteriorDirection Direction,
    double DistanceAu,
    double AngularRadiusRadians,
    bool IsPrimary);

/// <summary>
/// Чистый снимок реального окружения корабля для фона/иллюминаторов интерьера:
/// режим (космос/орбита у планеты/док), звезда, главная и второстепенные планеты, станция.
/// </summary>
/// <param name="Mode">Режим окружения.</param>
/// <param name="StarClass">Спектральный класс звезды системы.</param>
/// <param name="StarDirection">Направление на звезду в осях интерьера.</param>
/// <param name="StarDistanceAu">Расстояние до звезды, а.е.</param>
/// <param name="StarAngularRadiusRadians">Угловой радиус звезды, радианы.</param>
/// <param name="StarVisible">Видна ли звезда как диск (не внутри звезды/чёрной дыры).</param>
/// <param name="PrimaryBody">Главная планета контекста или <see langword="null"/> в пустоте.</param>
/// <param name="SecondaryBodies">Остальные видимые тела системы (до <see cref="ShipInteriorBackdropBuilder.MaxSecondaryBodies"/>).</param>
/// <param name="StationVisible">Показывать ли станцию/док (в доке или вплотную к станции).</param>
/// <param name="StationDirection">Направление на станцию в осях интерьера.</param>
/// <param name="StationDistanceKm">Расстояние до центра станции, км.</param>
/// <param name="StationAngularRadiusRadians">Угловой радиус станции, радианы.</param>
/// <param name="StationName">Название станции (или пустая строка).</param>
/// <param name="SystemName">Название текущей системы (или пустая строка).</param>
public sealed record ShipInteriorBackdrop(
    ShipInteriorBackdropMode Mode,
    SpectralClass StarClass,
    ShipInteriorDirection StarDirection,
    double StarDistanceAu,
    double StarAngularRadiusRadians,
    bool StarVisible,
    ShipInteriorCelestialDisc? PrimaryBody,
    IReadOnlyList<ShipInteriorCelestialDisc> SecondaryBodies,
    bool StationVisible,
    ShipInteriorDirection StationDirection,
    double StationDistanceKm,
    double StationAngularRadiusRadians,
    string StationName,
    string SystemName)
{
    /// <summary>Индекс главной планеты контекста или -1.</summary>
    public int PrimaryBodyIndex => PrimaryBody?.BodyIndex ?? -1;
}

/// <summary>
/// Детерминированный построитель контекстного фона интерьера по реальной модели системы,
/// позиции/ориентации корабля и времени симуляции. Без Godot-типов, пригоден для unit-тестов.
/// </summary>
/// <remarks>
/// Направления переводятся в систему корабля (нос — <c>-Z</c> интерьера) через
/// <see cref="ShipInteriorDirection.FromWorld"/>; угловой размер диска считается как
/// <c>asin(R/d)</c>. В доке главной планетой берётся тело-хозяин станции и включается станция.
/// </remarks>
public static class ShipInteriorBackdropBuilder
{
    /// <summary>Сколько остальных планет максимум попадает в контекст (сортировка по угловому размеру).</summary>
    public const int MaxSecondaryBodies = 3;

    /// <summary>Минимальный угловой радиус (рад), при котором планета вне локальной зоны считается главной.</summary>
    public const double MinPrimaryAngularRadiusRadians = 0.005;

    /// <summary>Во сколько раз радиус зоны близости станции больше док-радиуса (для показа станции вне дока).</summary>
    public const double StationNearDockRadiusFactor = 4.0;

    /// <summary>Строит контекстный фон интерьера по текущему состоянию системы и корабля.</summary>
    /// <param name="model">Модель звёздной системы.</param>
    /// <param name="shipPositionAu">Позиция корабля в системе, а.е.</param>
    /// <param name="shipOrientation">Ориентация корабля.</param>
    /// <param name="timeSeconds">Модельное время симуляции, с.</param>
    /// <param name="dockedStation">Пристыкован ли корабль к станции.</param>
    /// <param name="stationName">Название станции из снимка (может быть пустым).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="model"/> равен <see langword="null"/>.</exception>
    public static ShipInteriorBackdrop Build(
        StarSystemModel model,
        Vector3D shipPositionAu,
        Quaternion shipOrientation,
        double timeSeconds,
        bool dockedStation,
        string? stationName)
    {
        ArgumentNullException.ThrowIfNull(model);

        Quaternion orientation = shipOrientation.Normalized();
        double time = double.IsFinite(timeSeconds) ? timeSeconds : 0.0;
        Vector3D ship = shipPositionAu;

        ShipInteriorDirection starDirection = ShipInteriorDirection.FromWorld(orientation, (Vector3D.Zero - ship).Normalized());
        double starDistance = ship.Length;
        double starAngular = AngularRadius(model.StarRadius, starDistance);
        bool starVisible = starDistance > model.StarRadius && starDistance > 1e-12;
        if (model.System.Star == SpectralClass.BlackHole)
        {
            // У чёрной дыры нет светящегося диска звезды: показываем только тёмный горизонт/линзу.
            starVisible = starDistance > model.StarRadius;
        }

        var discs = new List<ShipInteriorCelestialDisc>(model.BodyCount);
        int primaryIndex = -1;
        if (dockedStation && model.Station is { } dockStation && model.BodyCount > 0)
        {
            primaryIndex = Math.Clamp(dockStation.HostBodyIndex, 0, model.BodyCount - 1);
        }
        else
        {
            double bestBandDistance = double.MaxValue;
            int nearestInBand = -1;
            int largestIndex = -1;
            double largestAngular = -1.0;
            for (int i = 0; i < model.BodyCount; i++)
            {
                Vector3D bodyPos = model.BodyPosition(i, time);
                double distance = (bodyPos - ship).Length;
                double angular = AngularRadius(model.BodyRadius(i), distance);
                if (distance <= BodyLocalBandRadiusAu(model, i) && distance < bestBandDistance)
                {
                    bestBandDistance = distance;
                    nearestInBand = i;
                }

                if (angular > largestAngular)
                {
                    largestAngular = angular;
                    largestIndex = i;
                }
            }

            if (nearestInBand >= 0)
            {
                primaryIndex = nearestInBand;
            }
            else if (largestIndex >= 0 && largestAngular >= MinPrimaryAngularRadiusRadians)
            {
                primaryIndex = largestIndex;
            }
        }

        for (int i = 0; i < model.BodyCount; i++)
        {
            SystemBody body = model.Body(i);
            Vector3D bodyPos = model.BodyPosition(i, time);
            Vector3D relative = bodyPos - ship;
            double distance = relative.Length;
            discs.Add(new ShipInteriorCelestialDisc(
                i,
                body.Planet.Name,
                body.Planet.Type,
                body.Planet.Seed,
                ShipInteriorDirection.FromWorld(orientation, relative.Normalized()),
                distance,
                AngularRadius(body.Radius, distance),
                i == primaryIndex));
        }

        ShipInteriorCelestialDisc? primary = null;
        var secondary = new List<ShipInteriorCelestialDisc>();
        for (int i = 0; i < discs.Count; i++)
        {
            if (discs[i].BodyIndex == primaryIndex)
            {
                primary = discs[i];
                break;
            }
        }

        // Остальные тела — по убыванию углового размера (детерминированно по индексу при равенстве).
        discs.Sort(static (a, b) =>
        {
            int byAngular = b.AngularRadiusRadians.CompareTo(a.AngularRadiusRadians);
            return byAngular != 0 ? byAngular : a.BodyIndex.CompareTo(b.BodyIndex);
        });
        for (int i = 0; i < discs.Count && secondary.Count < MaxSecondaryBodies; i++)
        {
            if (discs[i].BodyIndex == primaryIndex)
            {
                continue;
            }

            secondary.Add(discs[i]);
        }

        bool hasStation = model.HasStation;
        double stationDistanceAu = 0.0;
        double stationDistanceKm = 0.0;
        double stationAngular = 0.0;
        bool stationVisible = false;
        ShipInteriorDirection stationDirection = new(0.0, 0.0, 1.0);
        if (hasStation)
        {
            Vector3D stationPos = model.StationPosition(time);
            Vector3D relativeStation = stationPos - ship;
            stationDistanceAu = relativeStation.Length;
            stationDistanceKm = stationDistanceAu * ScaleModelV2.AuKm;
            stationDirection = ShipInteriorDirection.FromWorld(orientation, relativeStation.Normalized());
            stationAngular = AngularRadius(model.StationRadius, stationDistanceAu);
            stationVisible = dockedStation
                || stationDistanceAu <= model.StationDockRadius * StationNearDockRadiusFactor;
        }

        ShipInteriorBackdropMode mode = dockedStation && hasStation
            ? ShipInteriorBackdropMode.DockedStation
            : primary is not null
                ? ShipInteriorBackdropMode.OrbitingPlanet
                : ShipInteriorBackdropMode.DeepSpace;

        string resolvedStationName = !string.IsNullOrWhiteSpace(stationName)
            ? stationName.Trim()
            : model.Station?.Name?.Trim() ?? string.Empty;

        return new ShipInteriorBackdrop(
            mode,
            model.System.Star,
            starDirection,
            starDistance,
            starAngular,
            starVisible,
            primary,
            secondary,
            stationVisible,
            stationDirection,
            stationDistanceKm,
            stationAngular,
            resolvedStationName,
            model.System.Name ?? string.Empty);
    }

    /// <summary>Радиус локальной зоны тела (а.е.): как полоса P полёта (2.5·a_станции для хозяина станции, иначе 8·R).</summary>
    /// <param name="model">Модель системы.</param>
    /// <param name="bodyIndex">Индекс тела.</param>
    public static double BodyLocalBandRadiusAu(StarSystemModel model, int bodyIndex)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (model.Station is { } station && station.HostBodyIndex == bodyIndex)
        {
            return Math.Max(2.5 * station.OrbitRadius, 8.0 * model.BodyRadius(bodyIndex));
        }

        return model.LocalFrameRadius(bodyIndex);
    }

    private static double AngularRadius(double radius, double distance)
    {
        if (!(radius > 0.0) || !double.IsFinite(distance) || distance <= 1e-15)
        {
            return distance <= radius && radius > 0.0 ? Math.PI * 0.5 : 0.0;
        }

        double ratio = radius / distance;
        if (ratio >= 1.0)
        {
            return Math.PI * 0.5;
        }

        return Math.Asin(Math.Clamp(ratio, 0.0, 1.0));
    }
}
