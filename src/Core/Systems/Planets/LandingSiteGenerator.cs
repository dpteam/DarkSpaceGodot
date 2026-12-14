using System;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Systems.Planets;

/// <summary>
/// Выбор детерминированной посадочной площадки по направлению подхода и сиду планеты.
/// </summary>
/// <remarks>
/// Чистая функция от <see cref="PlanetData.Seed"/> и направления подхода: широта/долгота квантуются
/// с шагом 0.5°, для водных типов (<see cref="PlanetType.Oceanic"/>, <see cref="PlanetType.Jungle"/>)
/// выполняется детерминированный спиральный поиск до 24 соседних ячеек с высотой ≥ 0.62; если суши
/// рядом нет, площадка ставится на платформе (<see cref="LandingSiteKind.Pad"/>) на уровне 0.62.
/// </remarks>
public static class LandingSiteGenerator
{
    /// <summary>Тег сида посадочной площадки.</summary>
    public const string SiteSeedTag = "landing-site";

    /// <summary>Шаг квантования широты/долготы, градусы.</summary>
    public const double GridStepDeg = 0.5;

    /// <summary>Минимальная высота (доля 0..1) для суши водных планет.</summary>
    public const double WaterMinElevation01 = 0.62;

    /// <summary>Максимальное число соседних ячеек при спиральном поиске суши.</summary>
    public const int MaxNeighborSearch = 24;

    /// <summary>Определяет площадку посадки по телу и направлению подхода.</summary>
    /// <param name="body">Тело (планета), к которому выполняется подход.</param>
    /// <param name="approachDirection">Направление от центра планеты к кораблю (нормализуется).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="body"/> равен <see langword="null"/>.</exception>
    public static LandingSite Resolve(SystemBody body, Vector3D approachDirection)
    {
        ArgumentNullException.ThrowIfNull(body);
        PlanetData planet = body.Planet;
        Vector3D dir = approachDirection.Length > 1e-9 ? approachDirection.Normalized() : ShipAxes.Up;

        double latitude = Math.Asin(Math.Clamp(dir.Z, -1.0, 1.0)) * (180.0 / Math.PI);
        double longitude = Math.Atan2(dir.Y, dir.X) * (180.0 / Math.PI);
        int latKey = QuantizeKey(latitude, 90);
        int lonKey = QuantizeKey(longitude, 360);
        double latQ = latKey * GridStepDeg;
        double lonQ = lonKey * GridStepDeg;

        bool waterWorld = planet.Type is PlanetType.Oceanic or PlanetType.Jungle;
        Vector3D centerDirection = DirectionFrom(latQ, lonQ);

        if (!waterWorld)
        {
            return BuildSite(planet, latKey, lonKey, latQ, lonQ, centerDirection, LandingSiteKind.OpenGround);
        }

        double centerElevation = PlanetTerrain.Elevation01(planet, centerDirection);
        if (centerElevation >= WaterMinElevation01)
        {
            return BuildSite(planet, latKey, lonKey, latQ, lonQ, centerDirection, LandingSiteKind.OpenGround);
        }

        int searched = 0;
        for (int ring = 1; ring <= 3 && searched < MaxNeighborSearch; ring++)
        {
            for (int dLat = -ring; dLat <= ring && searched < MaxNeighborSearch; dLat++)
            {
                for (int dLon = -ring; dLon <= ring && searched < MaxNeighborSearch; dLon++)
                {
                    if (Math.Abs(dLat) != ring && Math.Abs(dLon) != ring)
                    {
                        continue; // только периметр кольца
                    }

                    searched++;
                    int candLatKey = Math.Clamp(latKey + dLat, -180, 180);
                    int candLonKey = WrapLonKey(lonKey + dLon);
                    double candLat = candLatKey * GridStepDeg;
                    double candLon = candLonKey * GridStepDeg;
                    Vector3D candDirection = DirectionFrom(candLat, candLon);
                    double candElevation = PlanetTerrain.Elevation01(planet, candDirection);
                    if (candElevation >= WaterMinElevation01)
                    {
                        return BuildSite(planet, candLatKey, candLonKey, candLat, candLon, candDirection, LandingSiteKind.OpenGround);
                    }
                }
            }
        }

        // Суши рядом нет — платформа над водой на фиксированном уровне 0.62.
        return BuildSite(
            planet,
            latKey,
            lonKey,
            latQ,
            lonQ,
            centerDirection,
            LandingSiteKind.Pad,
            forcedElevation01: WaterMinElevation01);
    }

    private static LandingSite BuildSite(
        PlanetData planet,
        int latKey,
        int lonKey,
        double latitudeDeg,
        double longitudeDeg,
        Vector3D direction,
        LandingSiteKind kind,
        double? forcedElevation01 = null)
    {
        ulong seed = SeedHelper.Combine(
            planet.Seed,
            SeedHelper.FromString(SiteSeedTag),
            (ulong)(uint)(latKey + 100_000),
            (ulong)(uint)(lonKey + 200_000));
        double elevation01 = forcedElevation01 ?? PlanetTerrain.Elevation01(planet, direction);
        double elevationKm = elevation01 * PlanetTerrain.MaxElevationKm;
        double headingDeg = (double)((seed >> 11) % 360UL);
        return new LandingSite(latitudeDeg, longitudeDeg, headingDeg, direction, elevationKm, seed, kind);
    }

    private static int QuantizeKey(double degrees, double limitDeg)
    {
        double scaled = Math.Floor((degrees / GridStepDeg) + 0.5);
        double quantized = Math.Clamp(scaled * GridStepDeg, -limitDeg, limitDeg);
        return (int)Math.Round(quantized / GridStepDeg);
    }

    private static int WrapLonKey(int lonKey)
    {
        int wrapped = ((lonKey + 360) % 720 + 720) % 720;
        return wrapped - 360;
    }

    private static Vector3D DirectionFrom(double latitudeDeg, double longitudeDeg)
    {
        double lat = latitudeDeg * (Math.PI / 180.0);
        double lon = longitudeDeg * (Math.PI / 180.0);
        double cosLat = Math.Cos(lat);
        return new Vector3D(
            cosLat * Math.Cos(lon),
            cosLat * Math.Sin(lon),
            Math.Sin(lat));
    }
}
