using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Surface;

/// <summary>
/// Детерминированный генератор локального участка поверхности вокруг площадки: рельеф, жидкость
/// по типу планеты, маяк, ящик, кристаллы и валуны. Зависит только от сида планеты/площадки,
/// типа планеты, гравитации и типа площадки; не использует <see cref="System.Random"/> и время.
/// </summary>
public static class SurfaceLayoutGenerator
{
    /// <summary>Тег сида раскладки точек.</summary>
    public const string PoiSeedTag = "surface-pois-v1";

    /// <summary>Количество генерируемых интерактивных точек (2 кристалла, 2 валуна, ящик, маяк).</summary>
    public const int PoiCount = 6;

    private static readonly PoiSpec[] Specs =
    {
        new("beacon-0", SurfacePoiKind.Beacon, 11.0, 15.0, 0.35, false),
        new("crate-0", SurfacePoiKind.Crate, 16.0, 24.0, 0.55, true),
        new("crystal-0", SurfacePoiKind.Crystal, 22.0, 42.0, 0.55, true),
        new("rock-0", SurfacePoiKind.Rock, 24.0, 48.0, 0.70, true),
        new("crystal-1", SurfacePoiKind.Crystal, 34.0, 68.0, 0.55, true),
        new("rock-1", SurfacePoiKind.Rock, 38.0, 78.0, 0.70, true),
    };

    private readonly record struct PoiSpec(
        string Id,
        SurfacePoiKind Kind,
        double MinRadius,
        double MaxRadius,
        double CollisionRadius,
        bool Collectible);

    /// <summary>
    /// Создаёт детерминированный участок поверхности.
    /// </summary>
    /// <param name="planetSeed">Сид планеты (или мира — важно лишь постоянство).</param>
    /// <param name="planetType">Тип планеты (биом, жидкость).</param>
    /// <param name="gravityInEarthG">Гравитация поверхности в земных g.</param>
    /// <param name="siteSeed">Сид посадочной площадки из <c>LandingSite.Seed</c>.</param>
    /// <param name="siteKind">Тип площадки (открытый грунт/платформа).</param>
    /// <param name="hasLife">Есть ли на планете жизнь (для племён и современных городов).</param>
    public static SurfaceLayout Create(
        ulong planetSeed,
        PlanetType planetType,
        double gravityInEarthG,
        ulong siteSeed,
        LandingSiteKind siteKind,
        bool hasLife = false)
    {
        SurfaceLiquid liquid = LiquidFor(planetType);
        var empty = new SurfaceLayout(
            planetSeed,
            planetType,
            gravityInEarthG,
            siteSeed,
            siteKind,
            liquid,
            Array.Empty<SurfacePointOfInterest>());
        var random = new DeterministicRandom(SeedHelper.Combine(siteSeed, PoiSeedTag));
        var points = new List<SurfacePointOfInterest>(PoiCount);
        int specIndex = 0;
        foreach (PoiSpec spec in Specs)
        {
            double x = 0.0;
            double z = 0.0;
            bool placed = false;
            for (int attempt = 0; attempt < 48 && !placed; attempt++)
            {
                double angle = random.NextDouble(0.0, Math.PI * 2.0);
                double radius = random.NextDouble(spec.MinRadius, spec.MaxRadius);
                double cx = Math.Cos(angle) * radius;
                double cz = Math.Sin(angle) * radius;
                if (!IsCandidateValid(empty, points, cx, cz, specIndex))
                {
                    continue;
                }

                x = cx;
                z = cz;
                placed = true;
            }

            if (!placed)
            {
                // Детерминированный запасной вариант: фиксированная точка на луче с шагом по индексу.
                double fallbackRadius = spec.MinRadius + 1.0;
                double fallbackAngle = (specIndex * 1.31) + 0.4;
                x = Math.Cos(fallbackAngle) * fallbackRadius;
                z = Math.Sin(fallbackAngle) * fallbackRadius;
            }

            double height = empty.HeightAt(x, z);
            (string title, string prompt, string message) = DescribeKind(spec.Kind, planetType);
            points.Add(new SurfacePointOfInterest(
                spec.Id,
                spec.Kind,
                x,
                z,
                height,
                spec.CollisionRadius,
                2.6,
                title,
                prompt,
                message,
                spec.Collectible));
            specIndex++;
        }

        IReadOnlyList<SurfaceFeature> features = SurfaceSettlementPlanner.Plan(
            empty,
            planetSeed,
            siteSeed,
            hasLife,
            points);

        return new SurfaceLayout(
            planetSeed,
            planetType,
            gravityInEarthG,
            siteSeed,
            siteKind,
            liquid,
            points,
            features);
    }

    /// <summary>Жидкость/расплав по типу планеты.</summary>
    /// <param name="planetType">Тип планеты.</param>
    public static SurfaceLiquid LiquidFor(PlanetType planetType) => planetType switch
    {
        PlanetType.Oceanic or PlanetType.Jungle => SurfaceLiquid.Water,
        PlanetType.Volcanic => SurfaceLiquid.Lava,
        PlanetType.Toxic or PlanetType.Radioactive => SurfaceLiquid.Acid,
        _ => SurfaceLiquid.None,
    };

    private static bool IsCandidateValid(
        SurfaceLayout layout,
        List<SurfacePointOfInterest> points,
        double x,
        double z,
        int selfIndex)
    {
        if (!layout.IsWithinWalkableBounds(x, z))
        {
            return false;
        }

        if ((x * x) + (z * z) < 10.5 * 10.5)
        {
            return false;
        }

        if (layout.DistanceToShipHull(x, z) < 2.2)
        {
            return false;
        }

        // Не ставим точку на точку выхода из корабля и слишком близко к уже размещённым.
        double spawnDx = x - layout.SpawnX;
        double spawnDz = z - layout.SpawnZ;
        if ((spawnDx * spawnDx) + (spawnDz * spawnDz) < 6.0 * 6.0)
        {
            return false;
        }

        for (int i = 0; i < points.Count; i++)
        {
            double dx = x - points[i].X;
            double dz = z - points[i].Z;
            if ((dx * dx) + (dz * dz) < SurfaceLayout.PoiMinSpacingMeters * SurfaceLayout.PoiMinSpacingMeters)
            {
                return false;
            }
        }

        if (layout.Liquid != SurfaceLiquid.None && layout.HeightAt(x, z) < layout.LiquidLevelMeters + 0.12)
        {
            return false;
        }

        return selfIndex >= 0;
    }

    private static (string Title, string Prompt, string Message) DescribeKind(SurfacePoiKind kind, PlanetType planetType)
    {
        string sample = planetType switch
        {
            PlanetType.Ice => "ледяной образец",
            PlanetType.Volcanic => "оплавленная порода",
            PlanetType.Desert => "песчаник",
            PlanetType.Toxic or PlanetType.Radioactive => "токсичный минерал",
            PlanetType.Exotic => "странный минерал",
            PlanetType.Oceanic or PlanetType.Jungle => "влажный образец",
            _ => "образец породы",
        };

        return kind switch
        {
            SurfacePoiKind.Crystal => (
                "Кристаллический кластер",
                "осмотреть кристаллы",
                "Кристаллы отзываются тёплым гулом. В журнал записали «образец», в карман — «сувенир»."),
            SurfacePoiKind.Rock => (
                "Странный валун",
                "взять пробу",
                "Обычный валун. Порода №7, если верить бирке, которой нет. Взяли «" + sample + "»."),
            SurfacePoiKind.Crate => (
                "Грузовой ящик",
                "открыть ящик",
                "В ящике — пломба и инструкция «Не открывать в вакууме». Оба уже неактуальны."),
            SurfacePoiKind.Beacon => (
                "Маяк площадки",
                "осмотреть маяк",
                "Маяк мигает по расписанию. Единственный механизм здесь, который читал инструкцию."),
            _ => ("Находка", "осмотреть", "Ничего особенного."),
        };
    }
}
