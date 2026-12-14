using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Core.Systems.Physics;

namespace DarkSpace.Tests.Unit;

/// <summary>Общие помощники тестов физики V2 (реалистичный масштаб AU/κ).</summary>
internal static class V2TestKit
{
    public const double Dt60 = 1.0 / 60.0;
    public const double Dt30 = 1.0 / 30.0;

    /// <summary>Синтетическая звёздная система с заданным классом звезды, числом планет и станцией.</summary>
    public static StarSystemData System(
        SpectralClass star,
        int planetCount,
        bool hasStation = false,
        ulong seed = 777UL,
        string name = "V2Test")
        => new(
            0,
            0,
            name,
            star,
            planetCount,
            false,
            hasStation,
            EconomyType.Industrial,
            FactionType.EmpireOfDawn,
            0.0,
            0.0,
            0.0,
            seed);

    /// <summary>Модель синтетической системы.</summary>
    public static StarSystemModel Model(SpectralClass star, int planetCount, bool hasStation = false, ulong seed = 777UL)
        => new(System(star, planetCount, hasStation, seed));

    /// <summary>Ставит корабль в точку с заданным направлением носа и скоростью вдоль носа (скорость в активной системе).</summary>
    public static void PlaceAt(WorldSimulation sim, Vector3D position, Vector3D noseDirection, double speed = 0.0)
    {
        Vector3D nose = noseDirection.Length > 1e-12 ? noseDirection.Normalized() : new Vector3D(0.0, 0.0, 1.0);
        Quaternion orientation = Quaternion.FromToRotation(ShipAxes.Forward, nose);
        sim.InitializeShip(position, nose * speed, orientation, Vector3D.Zero);
    }

    /// <summary>
    /// Точка над планетой по нормали к её орбитальной плоскости на расстоянии clearance над
    /// поверхностью; нос направлен к планете. Подходит для подлёта/суперкруиза без соседних тел.
    /// </summary>
    public static (Vector3D Start, Vector3D Nose) PlanetNormalApproach(WorldSimulation sim, int bodyIndex, double clearance)
    {
        Vector3D position = sim.SystemModel.BodyPosition(bodyIndex, sim.SimTime);
        Vector3D velocity = sim.SystemModel.BodyVelocity(bodyIndex, sim.SimTime);
        Vector3D normal = Vector3D.Cross(position, velocity);
        normal = normal.Length > 1e-12 ? normal.Normalized() : new Vector3D(0.0, 0.0, 1.0);
        double radius = sim.SystemModel.BodyRadius(bodyIndex);
        return (position + (normal * (radius + clearance)), normal * -1.0);
    }

    /// <summary>Абсолютная проверка с явным допуском.</summary>
    public static void Close(double expected, double actual, double tolerance, string? message = null)
    {
        double diff = Math.Abs(expected - actual);
        if (!(diff <= tolerance))
        {
            throw new Xunit.Sdk.XunitException(
                $"{message ?? "Значения расходятся"}: expected={expected:R}, actual={actual:R}, diff={diff:E3}, tol={tolerance:E3}");
        }
    }

    /// <summary>Относительная проверка с явным допуском.</summary>
    public static void Relative(double expected, double actual, double relativeTolerance, string? message = null)
    {
        double scale = Math.Max(Math.Abs(expected), 1e-300);
        double rel = Math.Abs(actual - expected) / scale;
        if (!(rel <= relativeTolerance))
        {
            throw new Xunit.Sdk.XunitException(
                $"{message ?? "Относительная ошибка"}: expected={expected:R}, actual={actual:R}, rel={rel:E3}, tol={relativeTolerance:E3}");
        }
    }

    /// <summary>
    /// Находит детерминированный мировой сид, у которого в системе 0 планета 0 удовлетворяет условию
    /// (и при необходимости есть станция). Результат кешируется на время тестового прогона.
    /// </summary>
    public static ulong FindWorldSeed(Func<PlanetType, bool> planet0Predicate, bool requireStation)
    {
        string key = $"{requireStation}:{planet0Predicate}";
        lock (SeedCache)
        {
            if (SeedCache.TryGetValue(key, out ulong cached))
            {
                return cached;
            }
        }

        for (ulong seed = 0; seed < 4096; seed++)
        {
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(seed, 0);
            StarSystemModel model = StarSystemModel.Create(galaxy, 0);
            if (model.BodyCount > 0 && model.HasStation == requireStation && planet0Predicate(model.Body(0).Planet.Type))
            {
                lock (SeedCache)
                {
                    SeedCache[key] = seed;
                }

                return seed;
            }
        }

        throw new Xunit.Sdk.XunitException("Не найден подходящий мировой сид для теста.");
    }

    private static readonly Dictionary<string, ulong> SeedCache = new();

    /// <summary>Минимальный зазор от точки до поверхностей всех тел системы (отрицательный — внутри тела).</summary>
    public static double MinimumClearance(StarSystemModel model, Vector3D position, double time)
    {
        double min = position.Length - model.StarRadius;
        for (int i = 0; i < model.BodyCount; i++)
        {
            double clearance = model.DistanceToBody(i, position, time) - model.BodyRadius(i);
            if (clearance < min)
            {
                min = clearance;
            }
        }

        if (model.HasStation)
        {
            double clearance = model.DistanceToStation(position, time) - model.StationRadius;
            if (clearance < min)
            {
                min = clearance;
            }
        }

        return min;
    }
}
