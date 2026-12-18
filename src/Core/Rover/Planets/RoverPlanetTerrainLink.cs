using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Surface;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Planets;

namespace DarkSpace.Core.Rover.Planets;

/// <summary>
/// Данные интеграции ровера с рельефом поверхности в бесшовном мире: якорь площадки,
/// локальный базис (восток/вверх/юг), мировая позиция в AU, кольца LOD и размер чанка.
/// </summary>
/// <remarks>
/// <para>
/// Это не сцена и не загрузчик: чистые данные, по которым представление строит меш/чанки
/// поверхности и ставит ровер в общий мир. Соглашения совпадают с <see cref="RoverTerrain"/>:
/// локальные километры, X — восток, Y — вверх, Z — юг. Перевод в мировые AU —
/// <c>(east·x + up·y + south·z) / AuKm</c> от позиции площадки.
/// </para>
/// <para>
/// Все значения детерминированы: зависят только от данных планеты, площадки и позиции тела.
/// Никаких Godot-типов, генераторов случайных чисел и системного времени.
/// </para>
/// </remarks>
public sealed class RoverPlanetTerrainLink
{
    /// <summary>Рекомендуемые кольца LOD поверхности от площадки, км (near/mid/site).</summary>
    public static readonly IReadOnlyList<double> DefaultLodRingKm = new[] { 0.12, 0.5, 2.0 };

    /// <summary>Размер чанка поверхности по умолчанию, км (50 м — как ячейка узлов бура).</summary>
    public const double DefaultChunkSizeKm = RoverConfig.DefaultNodeCellSizeKm;

    private readonly PlanetData _planet;

    private RoverPlanetTerrainLink(
        PlanetData planet,
        LandingSite site,
        Vector3D bodyPositionAu,
        double bodyRadiusAu,
        double chunkSizeKm)
    {
        _planet = planet;
        Site = site;
        BodyPositionAu = bodyPositionAu;
        BodyRadiusAu = Math.Max(0.0, bodyRadiusAu);
        UpDirection = site.Direction.Length > 1e-12
            ? site.Direction.Normalized()
            : new Vector3D(1.0, 0.0, 0.0);
        BuildTangentBasis(UpDirection, out Vector3D east, out Vector3D south);
        EastDirection = east;
        SouthDirection = south;
        SiteWorldPositionAu = bodyPositionAu + (UpDirection * (BodyRadiusAu + site.ElevationAu));
        ChunkSizeKm = double.IsFinite(chunkSizeKm) && chunkSizeKm > 0.0
            ? chunkSizeKm
            : DefaultChunkSizeKm;
        RadiusKm = ScaleModelV2.Planet(planet.Type).RadiusKm;
    }

    /// <summary>Тип планеты.</summary>
    public PlanetType PlanetType => _planet.Type;

    /// <summary>Сид посадочной площадки.</summary>
    public ulong SiteSeed => Site.Seed;

    /// <summary>Посадочная площадка (широта/долгота/курс/высота/сид).</summary>
    public LandingSite Site { get; }

    /// <summary>Положение центра планеты в системе, AU.</summary>
    public Vector3D BodyPositionAu { get; }

    /// <summary>Радиус планеты в AU.</summary>
    public double BodyRadiusAu { get; }

    /// <summary>Опорный радиус планеты, км.</summary>
    public double RadiusKm { get; }

    /// <summary>Радиальная нормаль поверхности (локальный +Y), единичный вектор.</summary>
    public Vector3D UpDirection { get; }

    /// <summary>Локальный восток (X), единичный вектор.</summary>
    public Vector3D EastDirection { get; }

    /// <summary>Локальный юг (Z), единичный вектор.</summary>
    public Vector3D SouthDirection { get; }

    /// <summary>Мировая позиция площадки в системе, AU.</summary>
    public Vector3D SiteWorldPositionAu { get; }

    /// <summary>Размер чанка поверхности, км.</summary>
    public double ChunkSizeKm { get; }

    /// <summary>Кольца LOD поверхности от площадки, км.</summary>
    public IReadOnlyList<double> LodRingKm => DefaultLodRingKm;

    /// <summary>
    /// Создаёт данные интеграции для планеты и площадки.
    /// </summary>
    /// <param name="planet">Данные планеты.</param>
    /// <param name="site">Посадочная площадка.</param>
    /// <param name="bodyPositionAu">Положение центра планеты в системе, AU.</param>
    /// <param name="chunkSizeKm">Размер чанка, км; ≤ 0/NaN — <see cref="DefaultChunkSizeKm"/>.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="planet"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Для газового гиганта или нулевого направления площадки.</exception>
    public static RoverPlanetTerrainLink Create(
        PlanetData planet,
        LandingSite site,
        Vector3D bodyPositionAu,
        double chunkSizeKm = DefaultChunkSizeKm)
    {
        ArgumentNullException.ThrowIfNull(planet);
        if (planet.Type == PlanetType.GasGiant)
        {
            throw new ArgumentOutOfRangeException(nameof(planet), planet.Type, "Газовые гиганты не сажаются.");
        }

        if (site.Direction.Length <= 1e-12)
        {
            throw new ArgumentOutOfRangeException(nameof(site), "Направление площадки не может быть нулевым.");
        }

        return new RoverPlanetTerrainLink(
            planet,
            site,
            bodyPositionAu,
            ScaleModelV2.Planet(planet.Type).RadiusKm / ScaleModelV2.AuKm,
            chunkSizeKm);
    }

    /// <summary>Снимает замер рельефа в локальной точке (км) для текущего курса.</summary>
    /// <param name="xKm">Локальная координата X (восток), км.</param>
    /// <param name="zKm">Локальная координата Z (юг), км.</param>
    /// <param name="headingDeg">Курс ровера, градусы (0° — север).</param>
    /// <exception cref="ArgumentOutOfRangeException">Для нечисловых координат или курса.</exception>
    public RoverTerrainSample Sample(double xKm, double zKm, double headingDeg)
        => RoverTerrain.Sample(_planet, Site, xKm, zKm, headingDeg);

    /// <summary>
    /// Переводит локальную точку ровера (км) в мировую позицию системы (AU).
    /// </summary>
    /// <param name="xKm">Локальная координата X (восток), км.</param>
    /// <param name="yKm">Высота над уровнем площадки, км.</param>
    /// <param name="zKm">Локальная координата Z (юг), км.</param>
    /// <exception cref="ArgumentOutOfRangeException">Для нечисловых координат.</exception>
    public Vector3D LocalToWorldAu(double xKm, double yKm, double zKm)
    {
        if (!double.IsFinite(xKm) || !double.IsFinite(yKm) || !double.IsFinite(zKm))
        {
            throw new ArgumentOutOfRangeException(nameof(xKm), "Локальные координаты должны быть конечными.");
        }

        Vector3D meters = (EastDirection * (xKm * 1000.0))
            + (UpDirection * (yKm * 1000.0))
            + (SouthDirection * (zKm * 1000.0));
        return SiteWorldPositionAu + (meters * (1.0 / ScaleModelV2.AuKm));
    }

    /// <summary>Переводит мировую позицию (AU) в локальные км ровера (X — восток, Y — вверх, Z — юг).</summary>
    /// <param name="worldPointAu">Мировая позиция в системе, AU.</param>
    /// <exception cref="ArgumentOutOfRangeException">Для нечисловых координат.</exception>
    public Vector3D WorldToLocalKm(Vector3D worldPointAu)
    {
        if (!double.IsFinite(worldPointAu.X) || !double.IsFinite(worldPointAu.Y) || !double.IsFinite(worldPointAu.Z))
        {
            throw new ArgumentOutOfRangeException(nameof(worldPointAu), "Мировые координаты должны быть конечными.");
        }

        Vector3D meters = (worldPointAu - SiteWorldPositionAu) * ScaleModelV2.AuKm;
        return new Vector3D(
            Vector3D.Dot(meters, EastDirection) / 1000.0,
            Vector3D.Dot(meters, UpDirection) / 1000.0,
            Vector3D.Dot(meters, SouthDirection) / 1000.0);
    }

    /// <summary>
    /// Возвращает индекс кольца LOD для локальной точки (0 — ближнее, 2 — участок), −1 — вне участка.
    /// </summary>
    /// <param name="xKm">Локальная координата X, км.</param>
    /// <param name="zKm">Локальная координата Z, км.</param>
    public int GetLodRing(double xKm, double zKm)
    {
        if (!double.IsFinite(xKm) || !double.IsFinite(zKm))
        {
            return -1;
        }

        double distance = Math.Sqrt((xKm * xKm) + (zKm * zKm));
        for (int i = 0; i < DefaultLodRingKm.Count; i++)
        {
            if (distance <= DefaultLodRingKm[i])
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Создаёт мировой якорь площадки для общего пространства (без сцены и загрузки).</summary>
    /// <param name="bodyIndex">Индекс планеты в системе (или −1).</param>
    public SurfaceAnchor ToSurfaceAnchor(int bodyIndex = -1)
        => SurfaceAnchor.Create(Site, BodyRadiusAu, BodyPositionAu, bodyIndex);

    private static void BuildTangentBasis(Vector3D up, out Vector3D east, out Vector3D south)
    {
        // Ось планеты Z; восток = normalize(Z × up); юг = −normalize(up × восток).
        Vector3D axis = new(0.0, 0.0, 1.0);
        Vector3D eastRaw = Vector3D.Cross(axis, up);
        if (eastRaw.Length <= 1e-9)
        {
            Vector3D fallback = new(1.0, 0.0, 0.0);
            eastRaw = Vector3D.Cross(fallback, up);
            if (eastRaw.Length <= 1e-9)
            {
                eastRaw = Vector3D.Cross(new Vector3D(0.0, 1.0, 0.0), up);
            }
        }

        east = eastRaw.Normalized();
        south = Vector3D.Cross(up, east).Normalized() * -1.0;
    }
}