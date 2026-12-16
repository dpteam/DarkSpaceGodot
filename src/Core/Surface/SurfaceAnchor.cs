using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Systems.Planets;

namespace DarkSpace.Core.Surface;

/// <summary>
/// Мировой якорь посадочного участка: переводит локальные метры <see cref="SurfaceLayout"/>
/// (x — вправо, y — вверх, z — назад; нос корабля — в −Z) в мировые координаты системы (AU)
/// и обратно. Чистая детерминированная математика без Godot — основа для встраивания
/// поверхности в единый бесшовный 3D-мир (позиция корабля/точек/люка в AU на орбите планеты).
/// </summary>
/// <remarks>
/// Базис строится из направления площадки от центра планеты (<see cref="UpDirection"/> — радиальная
/// нормаль, <see cref="ForwardDirection"/> — курс носа на поверхности, <see cref="RightDirection"/> —
/// вправо). Мировое смещение локальной точки (x, y, z) метров:
/// <c>Right·x + Up·y − Forward·z</c>, делённое на <see cref="ScaleModelV2.AuKm"/>.
/// </remarks>
public sealed class SurfaceAnchor
{
    private SurfaceAnchor(int bodyIndex, LandingSite site, double bodyRadiusAu, Vector3D bodyPositionAu)
    {
        BodyIndex = bodyIndex;
        Site = site;
        BodyRadiusAu = Math.Max(0.0, bodyRadiusAu);
        BodyPositionAu = bodyPositionAu;
        UpDirection = site.Direction.Length > 1e-12 ? site.Direction.Normalized() : ShipAxes.Up;
        ForwardDirection = HeadingVector(UpDirection, site.HeadingDeg);
        Vector3D right = Vector3D.Cross(UpDirection, ForwardDirection);
        if (right.Length <= 1e-12)
        {
            right = Vector3D.Cross(UpDirection, new Vector3D(1.0, 0.0, 0.0));
            if (right.Length <= 1e-12)
            {
                right = new Vector3D(0.0, 1.0, 0.0);
            }
        }

        RightDirection = right.Normalized();
        SiteWorldPositionAu = bodyPositionAu + (UpDirection * (BodyRadiusAu + site.ElevationAu));
    }

    /// <summary>Индекс планеты в системе (или -1, если якорь построен вручную).</summary>
    public int BodyIndex { get; }

    /// <summary>Посадочная площадка (широта/долгота/курс/высота/сид/тип).</summary>
    public LandingSite Site { get; }

    /// <summary>Радиус планеты в AU.</summary>
    public double BodyRadiusAu { get; }

    /// <summary>Положение центра планеты в мировой системе координат, AU.</summary>
    public Vector3D BodyPositionAu { get; }

    /// <summary>Мировая позиция площадки (центр корабля на поверхности), AU.</summary>
    public Vector3D SiteWorldPositionAu { get; }

    /// <summary>Мировая позиция корабля на площадке (совпадает с <see cref="SiteWorldPositionAu"/>).</summary>
    public Vector3D ShipWorldPositionAu => SiteWorldPositionAu;

    /// <summary>Радиальная нормаль поверхности (локальный +Y), единичный вектор.</summary>
    public Vector3D UpDirection { get; }

    /// <summary>Направление носа корабля на поверхности (локальный −Z), единичный вектор.</summary>
    public Vector3D ForwardDirection { get; }

    /// <summary>Направление вправо на поверхности (локальный +X), единичный вектор.</summary>
    public Vector3D RightDirection { get; }

    /// <summary>Высота площадки над опорной сферой R, км.</summary>
    public double SiteElevationKm => Site.ElevationKm;

    /// <summary>Мировая позиция точки люка/входа в корабль (правый борт), AU.</summary>
    public Vector3D HatchWorldPositionAu
        => LocalPointToWorldAu(SurfaceLayout.DefaultHatchX, 0.0, SurfaceLayout.DefaultHatchZ);

    /// <summary>Мировая позиция точки выхода колобка из корабля, AU.</summary>
    public Vector3D SpawnWorldPositionAu
        => LocalPointToWorldAu(SurfaceLayout.DefaultSpawnX, 0.0, SurfaceLayout.DefaultSpawnZ);

    /// <summary>
    /// Создаёт якорь по посадочной площадке, радиусу планеты и положению её центра.
    /// </summary>
    /// <param name="site">Посадочная площадка.</param>
    /// <param name="bodyRadiusAu">Радиус планеты, AU.</param>
    /// <param name="bodyPositionAu">Положение центра планеты в системе, AU.</param>
    /// <param name="bodyIndex">Индекс планеты (опционально).</param>
    public static SurfaceAnchor Create(LandingSite site, double bodyRadiusAu, Vector3D bodyPositionAu, int bodyIndex = -1)
        => new(bodyIndex, site, bodyRadiusAu, bodyPositionAu);

    /// <summary>
    /// Создаёт якорь по снимку посадки: восстанавливает направление площадки из широты/долготы
    /// и разрешает <see cref="LandingSite"/> для тела (высота/курс/сид) через
    /// <see cref="LandingSiteGenerator.Resolve"/>.
    /// </summary>
    /// <param name="bodyIndex">Индекс планеты.</param>
    /// <param name="body">Тело планеты (радиус и данные планеты).</param>
    /// <param name="bodyPositionAu">Положение центра планеты на момент снимка, AU.</param>
    /// <param name="landing">Снимок посадки из ядра.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="body"/> равен <see langword="null"/>.</exception>
    public static SurfaceAnchor Create(int bodyIndex, SystemBody body, Vector3D bodyPositionAu, LandingSnapshot landing)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(landing);
        Vector3D direction = DirectionFromDegrees(landing.SiteLatitudeDeg, landing.SiteLongitudeDeg);
        LandingSite site = LandingSiteGenerator.Resolve(body, direction);
        return new SurfaceAnchor(bodyIndex, site, body.Radius, bodyPositionAu);
    }

    /// <summary>Единичное направление от центра планеты по широте/долготе (градусы).</summary>
    /// <param name="latitudeDeg">Широта, градусы (−90…90).</param>
    /// <param name="longitudeDeg">Долгота, градусы (−180…180).</param>
    public static Vector3D DirectionFromDegrees(double latitudeDeg, double longitudeDeg)
    {
        double lat = latitudeDeg * (Math.PI / 180.0);
        double lon = longitudeDeg * (Math.PI / 180.0);
        double cosLat = Math.Cos(lat);
        return new Vector3D(
            cosLat * Math.Cos(lon),
            cosLat * Math.Sin(lon),
            Math.Sin(lat)).Normalized();
    }

    /// <summary>
    /// Мировое смещение (AU) локальной точки участка: <paramref name="localX"/>/<paramref name="localZ"/>
    /// вправо/назад в метрах и <paramref name="localYMeters"/> вверх от уровня площадки.
    /// </summary>
    /// <param name="localX">Локальная координата X (вправо), метры.</param>
    /// <param name="localYMeters">Локальная высота над площадкой, метры.</param>
    /// <param name="localZ">Локальная координата Z (назад), метры.</param>
    public Vector3D LocalToWorldOffsetAu(double localX, double localYMeters, double localZ)
    {
        Vector3D meters = (RightDirection * localX) + (UpDirection * localYMeters) - (ForwardDirection * localZ);
        return meters * (1.0 / ScaleModelV2.AuKm);
    }

    /// <summary>Мировая позиция (AU) локальной точки участка (метры относительно площадки).</summary>
    /// <param name="localX">Локальная координата X (вправо), метры.</param>
    /// <param name="localYMeters">Локальная высота над площадкой, метры.</param>
    /// <param name="localZ">Локальная координата Z (назад), метры.</param>
    public Vector3D LocalPointToWorldAu(double localX, double localYMeters, double localZ)
        => SiteWorldPositionAu + LocalToWorldOffsetAu(localX, localYMeters, localZ);

    /// <summary>
    /// Переводит мировую точку (AU) в локальные метры участка относительно площадки:
    /// X — вправо, Y — вверх, Z — назад.
    /// </summary>
    /// <param name="worldPointAu">Мировая позиция в системе, AU.</param>
    public Vector3D WorldPointToLocalMeters(Vector3D worldPointAu)
    {
        Vector3D deltaMeters = (worldPointAu - SiteWorldPositionAu) * ScaleModelV2.AuKm;
        return new Vector3D(
            Vector3D.Dot(deltaMeters, RightDirection),
            Vector3D.Dot(deltaMeters, UpDirection),
            -Vector3D.Dot(deltaMeters, ForwardDirection));
    }

    /// <summary>Мировая позиция интерактивной точки участка, AU.</summary>
    /// <param name="point">Точка из <see cref="SurfaceLayout.Points"/>.</param>
    public Vector3D PoiWorldPositionAu(SurfacePointOfInterest point)
        => LocalPointToWorldAu(point.X, point.HeightMeters, point.Z);

    private static Vector3D HeadingVector(Vector3D up, double headingDeg)
    {
        Vector3D upDirection = up.Length > 1e-12 ? up.Normalized() : ShipAxes.Up;
        Vector3D east = Vector3D.Cross(new Vector3D(0.0, 0.0, 1.0), upDirection);
        east = east.Length > 1e-6 ? east.Normalized() : new Vector3D(1.0, 0.0, 0.0);
        Vector3D north = Vector3D.Cross(upDirection, east).Normalized();
        double angle = headingDeg * (Math.PI / 180.0);
        Vector3D heading = (north * Math.Cos(angle)) + (east * Math.Sin(angle));
        return heading.Length > 1e-12 ? heading.Normalized() : east;
    }
}
