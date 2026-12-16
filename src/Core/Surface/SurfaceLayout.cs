using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;

namespace DarkSpace.Core.Surface;

/// <summary>
/// Чистое детерминированное описание локального участка поверхности вокруг посадочной площадки:
/// рельеф в метрах, границы, коллайдеры корабля/точек, точки взаимодействия и точка выхода.
/// </summary>
/// <remarks>
/// Координаты локальные: площадка и корабль — в начале координат (X — вправо, Z — назад;
/// нос корабля смотрит в −Z). Высота площадки — 0; <see cref="HeightAt"/> — чистая функция
/// от координат и сида площадки (целочисленный хеш-шум, без <see cref="System.Random"/> и
/// <c>DateTime</c>). Генератор — <see cref="SurfaceLayoutGenerator"/>.
/// </remarks>
public sealed class SurfaceLayout
{
    /// <summary>Полуразмер участка поверхности, метры.</summary>
    public const double DefaultHalfExtentMeters = 150.0;

    /// <summary>Радиус ровной площадки вокруг корабля, метры.</summary>
    public const double DefaultPadRadiusMeters = 7.5;

    /// <summary>Радиус плавного перехода от площадки к рельефу, метры.</summary>
    public const double DefaultPadBlendRadiusMeters = 22.0;

    /// <summary>Уровень жидкости/лавы относительно площадки, метры.</summary>
    public const double DefaultLiquidLevelMeters = -0.65;

    /// <summary>Зазор от края участка до границы ходьбы, метры.</summary>
    public const double WalkableMarginMeters = 5.0;

    /// <summary>Полуразмер коллайдера корпуса корабля по X, метры (размах крыльев).</summary>
    public const double DefaultShipHalfX = 2.25;

    /// <summary>Полуразмер коллайдера корпуса корабля по Z, метры (длина с носом и соплами).</summary>
    public const double DefaultShipHalfZ = 2.2;

    /// <summary>Смещение центра коллайдера корабля по Z (от носа к соплам), метры.</summary>
    public const double DefaultShipCenterZ = 0.2;

    /// <summary>Точка люка/входа в корабль по X (правый борт), метры.</summary>
    public const double DefaultHatchX = 2.35;

    /// <summary>Точка люка/входа в корабль по Z, метры.</summary>
    public const double DefaultHatchZ = 0.6;

    /// <summary>Радиус взаимодействия с кораблём вокруг люка, метры.</summary>
    public const double DefaultHatchRadiusMeters = 2.8;

    /// <summary>Точка появления колобка после выхода из корабля по X, метры.</summary>
    public const double DefaultSpawnX = 3.5;

    /// <summary>Точка появления колобка после выхода из корабля по Z, метры.</summary>
    public const double DefaultSpawnZ = 0.9;

    /// <summary>Желаемое расстояние между интерактивными точками, метры.</summary>
    public const double PoiMinSpacingMeters = 4.5;

    private const double MinHeightMeters = -3.5;
    private const double MaxHeightMeters = 16.0;
    private readonly ulong _heightSeed;

    internal SurfaceLayout(
        ulong planetSeed,
        PlanetType planetType,
        double gravityG,
        ulong siteSeed,
        LandingSiteKind siteKind,
        SurfaceLiquid liquid,
        IReadOnlyList<SurfacePointOfInterest> points,
        IReadOnlyList<SurfaceFeature>? features = null)
    {
        PlanetSeed = planetSeed;
        PlanetType = planetType;
        GravityG = double.IsFinite(gravityG) ? Math.Max(0.0, gravityG) : 1.0;
        SiteSeed = siteSeed;
        SiteKind = siteKind;
        Liquid = liquid;
        Points = points;
        Features = features ?? Array.Empty<SurfaceFeature>();
        _heightSeed = DarkSpace.Core.Utils.SeedHelper.Combine(siteSeed, "surface-height-v1");
    }

    /// <summary>Сид планеты (или мира), из которого построен участок.</summary>
    public ulong PlanetSeed { get; }

    /// <summary>Тип планеты (биом/палитра/жидкость).</summary>
    public PlanetType PlanetType { get; }

    /// <summary>Гравитация поверхности в земных g.</summary>
    public double GravityG { get; }

    /// <summary>Сид посадочной площадки из ядра.</summary>
    public ulong SiteSeed { get; }

    /// <summary>Тип посадочной площадки (открытый грунт/платформа).</summary>
    public LandingSiteKind SiteKind { get; }

    /// <summary>Жидкость/расплав на участке (или <see cref="SurfaceLiquid.None"/>).</summary>
    public SurfaceLiquid Liquid { get; }

    /// <summary>Уровень жидкости/расплава относительно площадки, метры.</summary>
    public double LiquidLevelMeters => DefaultLiquidLevelMeters;

    /// <summary>Полуразмер участка поверхности, метры.</summary>
    public double HalfExtentMeters => DefaultHalfExtentMeters;

    /// <summary>Радиус ровной площадки, метры.</summary>
    public double PadRadiusMeters => DefaultPadRadiusMeters;

    /// <summary>Радиус перехода площадки в рельеф, метры.</summary>
    public double PadBlendRadiusMeters => DefaultPadBlendRadiusMeters;

    /// <summary>Центр коллайдера корабля по X, метры.</summary>
    public double ShipCenterX => 0.0;

    /// <summary>Центр коллайдера корабля по Z, метры.</summary>
    public double ShipCenterZ => DefaultShipCenterZ;

    /// <summary>Полуразмер коллайдера корабля по X, метры.</summary>
    public double ShipHalfX => DefaultShipHalfX;

    /// <summary>Полуразмер коллайдера корабля по Z, метры.</summary>
    public double ShipHalfZ => DefaultShipHalfZ;

    /// <summary>Точка люка по X, метры.</summary>
    public double HatchX => DefaultHatchX;

    /// <summary>Точка люка по Z, метры.</summary>
    public double HatchZ => DefaultHatchZ;

    /// <summary>Радиус взаимодействия с кораблём, метры.</summary>
    public double HatchRadiusMeters => DefaultHatchRadiusMeters;

    /// <summary>Точка выхода из корабля по X, метры.</summary>
    public double SpawnX => DefaultSpawnX;

    /// <summary>Точка выхода из корабля по Z, метры.</summary>
    public double SpawnZ => DefaultSpawnZ;

    /// <summary>Начальное рыскание камеры при выходе из корабля (взгляд на корабль), радианы.</summary>
    public double SpawnYawRadians => Math.PI * 0.5;

    /// <summary>Начальный разворот модели колобка (лицом к кораблю), радианы.</summary>
    public double SpawnFacingYawRadians => Math.Atan2(-SpawnX, -SpawnZ);

    /// <summary>Детерминированный список интерактивных точек на участке.</summary>
    public IReadOnlyList<SurfacePointOfInterest> Points { get; }

    /// <summary>
    /// Крупные объекты участка (руины и поселения), детерминированно расставленные вокруг площадки.
    /// Не входят в счётчик «Находки n/5» и не меняют существующие <see cref="Points"/>.
    /// </summary>
    public IReadOnlyList<SurfaceFeature> Features { get; }

    /// <summary>Максимальная координата ходьбы по модулю (полуразмер минус запас), метры.</summary>
    public double WalkableLimitMeters => HalfExtentMeters - WalkableMarginMeters;

    /// <summary>
    /// Высота рельефа в локальной точке (метры относительно уровня площадки). Внутри радиуса площадки
    /// ровно 0; далее плавно переходит в детерминированные холмы/гряды; для миров с жидкостью
    /// часть низин уходит ниже <see cref="LiquidLevelMeters"/>.
    /// </summary>
    /// <param name="x">Локальная координата X, метры.</param>
    /// <param name="z">Локальная координата Z, метры.</param>
    public double HeightAt(double x, double z)
    {
        if (!double.IsFinite(x) || !double.IsFinite(z))
        {
            return 0.0;
        }

        double r = Math.Sqrt((x * x) + (z * z));
        double flat = SmoothStep(PadRadiusMeters, PadBlendRadiusMeters, r);
        if (flat <= 0.0)
        {
            return 0.0;
        }

        double n1 = ValueNoise2(x / 46.0, z / 46.0, _heightSeed);
        double n2 = ValueNoise2((x / 19.0) + 11.3, (z / 19.0) - 7.1, _heightSeed ^ 0xA5A5A5A5A5A5A5A5UL);
        double n3 = ValueNoise2((x / 7.5) - 3.7, (z / 7.5) + 5.9, _heightSeed ^ 0x5A5A5A5A5A5A5A5AUL);
        double baseHeight = Liquid != SurfaceLiquid.None
            ? -2.8 + (n1 * 8.6) + (n2 * 3.2) + (n3 * 0.7)
            : 0.8 + (n1 * 6.8) + (n2 * 2.7) + (n3 * 0.6);
        double farRidge = SmoothStep(45.0, 135.0, r) * ((n1 - 0.45) * 4.5);
        double raw = baseHeight + farRidge;
        return Math.Clamp(raw * flat, MinHeightMeters, MaxHeightMeters);
    }

    /// <summary>
    /// Высота, по которой ходит колобок: рельеф, но для миров с жидкостью не ниже поверхности
    /// жидкости (мелководье проходимо, глубокие низины — нет).
    /// </summary>
    /// <param name="x">Локальная координата X, метры.</param>
    /// <param name="z">Локальная координата Z, метры.</param>
    public double WalkableHeight(double x, double z)
    {
        double h = HeightAt(x, z);
        if (Liquid != SurfaceLiquid.None)
        {
            h = Math.Max(h, LiquidLevelMeters + 0.04);
        }

        return h;
    }

    /// <summary>Расстояние от точки до прямоугольника корпуса корабля в плане (0 внутри), метры.</summary>
    /// <param name="x">Локальная координата X, метры.</param>
    /// <param name="z">Локальная координата Z, метры.</param>
    public double DistanceToShipHull(double x, double z)
    {
        double dx = Math.Max(0.0, Math.Abs(x - ShipCenterX) - ShipHalfX);
        double dz = Math.Max(0.0, Math.Abs(z - ShipCenterZ) - ShipHalfZ);
        return Math.Sqrt((dx * dx) + (dz * dz));
    }

    /// <summary>Находится ли точка в пределах участка ходьбы.</summary>
    /// <param name="x">Локальная координата X, метры.</param>
    /// <param name="z">Локальная координата Z, метры.</param>
    public bool IsWithinWalkableBounds(double x, double z)
    {
        double limit = WalkableLimitMeters;
        return x >= -limit && x <= limit && z >= -limit && z <= limit;
    }

    /// <summary>
    /// Разрешает столкновения колобка с корпусом корабля, препятствиями-точками (кроме собранных)
    /// и границей участка; корректирует позицию и гасит скорость внутрь препятствия.
    /// </summary>
    /// <param name="x">Локальная координата X, метры (изменяется).</param>
    /// <param name="z">Локальная координата Z, метры (изменяется).</param>
    /// <param name="velocityX">Скорость по X, м/с (изменяется).</param>
    /// <param name="velocityZ">Скорость по Z, м/с (изменяется).</param>
    /// <param name="playerRadius">Радиус колобка, метры.</param>
    /// <param name="collectedIds">Идентификаторы собранных точек, чьи коллайдеры уже не мешают.</param>
    public void ResolveWalkCollision(
        ref double x,
        ref double z,
        ref double velocityX,
        ref double velocityZ,
        double playerRadius,
        IReadOnlySet<string>? collectedIds)
    {
        double radius = Math.Max(0.0, playerRadius);

        // Корпус корабля — прямоугольник в плане (AABB), расширенный на радиус колобка.
        double minX = ShipCenterX - ShipHalfX - radius;
        double maxX = ShipCenterX + ShipHalfX + radius;
        double minZ = ShipCenterZ - ShipHalfZ - radius;
        double maxZ = ShipCenterZ + ShipHalfZ + radius;
        if (x > minX && x < maxX && z > minZ && z < maxZ)
        {
            double toLeft = x - minX;
            double toRight = maxX - x;
            double toNear = z - minZ;
            double toFar = maxZ - z;
            double smallest = Math.Min(Math.Min(toLeft, toRight), Math.Min(toNear, toFar));
            if (smallest == toLeft)
            {
                x = minX;
                if (velocityX > 0.0)
                {
                    velocityX = 0.0;
                }
            }
            else if (smallest == toRight)
            {
                x = maxX;
                if (velocityX < 0.0)
                {
                    velocityX = 0.0;
                }
            }
            else if (smallest == toNear)
            {
                z = minZ;
                if (velocityZ > 0.0)
                {
                    velocityZ = 0.0;
                }
            }
            else
            {
                z = maxZ;
                if (velocityZ < 0.0)
                {
                    velocityZ = 0.0;
                }
            }
        }

        // Точечные препятствия (кристаллы, валуны, ящики, маяк) — окружности.
        for (int i = 0; i < Points.Count; i++)
        {
            SurfacePointOfInterest point = Points[i];
            if (point.CollisionRadius <= 0.0)
            {
                continue;
            }

            if (collectedIds != null && collectedIds.Contains(point.Id))
            {
                continue;
            }

            double minDistance = point.CollisionRadius + radius;
            double dx = x - point.X;
            double dz = z - point.Z;
            double distanceSquared = (dx * dx) + (dz * dz);
            if (distanceSquared >= minDistance * minDistance)
            {
                continue;
            }

            double distance = Math.Sqrt(distanceSquared);
            double nx;
            double nz;
            if (distance > 1e-9)
            {
                nx = dx / distance;
                nz = dz / distance;
            }
            else
            {
                nx = 1.0;
                nz = 0.0;
            }

            x = point.X + (nx * minDistance);
            z = point.Z + (nz * minDistance);
            double inward = (velocityX * nx) + (velocityZ * nz);
            if (inward < 0.0)
            {
                velocityX -= inward * nx;
                velocityZ -= inward * nz;
            }
        }

        // Крупные объекты (руины/поселения) — окружности вокруг центра застройки. Статус осмотра
        // не убирает коллизию: стены и купола остаются на месте даже после лута.
        for (int i = 0; i < Features.Count; i++)
        {
            SurfaceFeature feature = Features[i];
            if (feature.CollisionRadius <= 0.0)
            {
                continue;
            }

            double minDistance = feature.CollisionRadius + radius;
            double dx = x - feature.X;
            double dz = z - feature.Z;
            double distanceSquared = (dx * dx) + (dz * dz);
            if (distanceSquared >= minDistance * minDistance)
            {
                continue;
            }

            double distance = Math.Sqrt(distanceSquared);
            double nx;
            double nz;
            if (distance > 1e-9)
            {
                nx = dx / distance;
                nz = dz / distance;
            }
            else
            {
                nx = 1.0;
                nz = 0.0;
            }

            x = feature.X + (nx * minDistance);
            z = feature.Z + (nz * minDistance);
            double inward = (velocityX * nx) + (velocityZ * nz);
            if (inward < 0.0)
            {
                velocityX -= inward * nx;
                velocityZ -= inward * nz;
            }
        }

        double limit = WalkableLimitMeters;
        if (x < -limit)
        {
            x = -limit;
            if (velocityX < 0.0)
            {
                velocityX = 0.0;
            }
        }
        else if (x > limit)
        {
            x = limit;
            if (velocityX > 0.0)
            {
                velocityX = 0.0;
            }
        }

        if (z < -limit)
        {
            z = -limit;
            if (velocityZ < 0.0)
            {
                velocityZ = 0.0;
            }
        }
        else if (z > limit)
        {
            z = limit;
            if (velocityZ > 0.0)
            {
                velocityZ = 0.0;
            }
        }
    }

    private static double SmoothStep(double edge0, double edge1, double value)
    {
        if (edge1 <= edge0)
        {
            return value >= edge1 ? 1.0 : 0.0;
        }

        double t = Math.Clamp((value - edge0) / (edge1 - edge0), 0.0, 1.0);
        return t * t * (3.0 - (2.0 * t));
    }

    private static double ValueNoise2(double x, double z, ulong seed)
    {
        int x0 = (int)Math.Floor(x);
        int z0 = (int)Math.Floor(z);
        double fx = x - x0;
        double fz = z - z0;
        double ux = fx * fx * (3.0 - (2.0 * fx));
        double uz = fz * fz * (3.0 - (2.0 * fz));
        double c00 = Lattice(x0, z0, seed);
        double c10 = Lattice(x0 + 1, z0, seed);
        double c01 = Lattice(x0, z0 + 1, seed);
        double c11 = Lattice(x0 + 1, z0 + 1, seed);
        double a = c00 + ((c10 - c00) * ux);
        double b = c01 + ((c11 - c01) * ux);
        return a + ((b - a) * uz);
    }

    private static double Lattice(int x, int z, ulong seed)
    {
        unchecked
        {
            ulong h = seed ^ 0x9E3779B97F4A7C15UL;
            h ^= (ulong)(uint)x * 0xBF58476D1CE4E5B9UL;
            h = (h << 13) | (h >> 51);
            h ^= (ulong)(uint)z * 0x94D049BB133111EBUL;
            h = (h << 17) | (h >> 47);
            h ^= h >> 30;
            h *= 0xBF58476D1CE4E5B9UL;
            h ^= h >> 27;
            h *= 0x94D049BB133111EBUL;
            h ^= h >> 31;
            return (h >> 11) * (1.0 / 9007199254740992.0);
        }
    }
}
