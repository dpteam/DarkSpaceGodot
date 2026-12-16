using System;
using System.Collections.Generic;
using DarkSpace.Core.Curiosities;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты чистой сессии диковинок: загрузка системы, журнал, сортировка, фильтры и сканирование.</summary>
public sealed class CuriositySessionTests
{
    private const ulong Seed = CuriosityTestKit.DefaultWorldSeed;

    private static CuriosityGenerationConfig BothGuaranteed => new()
    {
        SpaceObjectChanceBasisPoints = 10000,
        MaxSpaceObjectsPerSystem = 1,
        PlanetAnomalyChanceBasisPoints = 10000,
        MaxPlanetAnomaliesPerSystem = 1,
        MaxTotalPerSystem = 2,
    };

    private static (int Galaxy, int System) FindBothSystem()
    {
        (ulong _, int galaxyIndex, int systemIndex) = CuriosityTestKit.FindSystem(
            items =>
            {
                bool hasSpace = false;
                bool hasPlanet = false;
                for (int i = 0; i < items.Count; i++)
                {
                    hasSpace |= items[i].Kind == CuriosityKind.SpaceObject;
                    hasPlanet |= items[i].Kind == CuriosityKind.PlanetAnomaly;
                }

                return hasSpace && hasPlanet;
            },
            BothGuaranteed,
            Seed,
            maxGalaxies: 1);
        return (galaxyIndex, systemIndex);
    }

    private static Vector3D[] BodyPositions(int galaxyIndex, int systemIndex, double time)
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(Seed, galaxyIndex);
        StarSystemModel model = StarSystemModel.Create(galaxy, systemIndex);
        var positions = new Vector3D[model.BodyCount];
        for (int i = 0; i < model.BodyCount; i++)
        {
            positions[i] = model.BodyPosition(i, time);
        }

        return positions;
    }

    [Fact]
    public void LoadSystem_IsDeterministic_AndMatchesGenerator()
    {
        (int galaxy, int system) = FindBothSystem();
        var first = new CuriositySession();
        var second = new CuriositySession();
        first.LoadSystem(Seed, galaxy, system, BothGuaranteed);
        second.LoadSystem(Seed, galaxy, system, BothGuaranteed);

        IReadOnlyList<CuriosityInstance> expected =
            CuriosityGenerator.GenerateSystem(Seed, galaxy, system, BothGuaranteed);
        Assert.Equal(expected.Count, first.Count);
        Assert.Equal(first.Count, second.Count);
        for (int i = 0; i < expected.Count; i++)
        {
            Assert.Equal(CuriosityTestKit.Format(expected[i]), CuriosityTestKit.Format(first.Curiosities[i]));
            Assert.Equal(CuriosityTestKit.Format(first.Curiosities[i]), CuriosityTestKit.Format(second.Curiosities[i]));
        }

        Assert.True(first.HasWorld);
        Assert.Equal(Seed, first.WorldSeed);
        Assert.Equal(galaxy, first.GalaxyIndex);
        Assert.Equal(system, first.SystemIndex);
    }

    [Fact]
    public void Log_PersistsAcrossSystems_AndResetsOnDifferentWorldSeed()
    {
        (int galaxy, int system) = FindBothSystem();
        var session = new CuriositySession();
        session.LoadSystem(Seed, galaxy, system, BothGuaranteed);
        CuriosityInstance item = session.Curiosities[0];
        Vector3D[] positions = BodyPositions(galaxy, system, 100.0);
        Vector3D atItem = session.PositionOf(item, 100.0, positions);

        CuriosityScanOutcome scan = session.TryScan(item, atItem, 100.0, positions);
        Assert.Equal(CuriosityScanOutcomeKind.Discovered, scan.Kind);
        Assert.True(session.IsDiscovered(item.Id));

        session.LoadSystem(Seed, galaxy, 0);
        Assert.True(session.IsDiscovered(item.Id));
        Assert.Equal(1, session.Log.Count);

        session.LoadSystem(Seed + 1UL, galaxy, system, BothGuaranteed);
        Assert.False(session.IsDiscovered(item.Id));
        Assert.Equal(0, session.Log.Count);
    }

    [Fact]
    public void PositionOf_ResolvesOrbitAndHostPlanet_AndValidatesArguments()
    {
        (int galaxy, int system) = FindBothSystem();
        var session = new CuriositySession();
        session.LoadSystem(Seed, galaxy, system, BothGuaranteed);
        CuriosityInstance space = session.Curiosities[0].Kind == CuriosityKind.SpaceObject
            ? session.Curiosities[0]
            : session.Curiosities[1];
        CuriosityInstance planet = session.Curiosities[0].Kind == CuriosityKind.PlanetAnomaly
            ? session.Curiosities[0]
            : session.Curiosities[1];

        const double time = 321.5;
        Vector3D[] positions = BodyPositions(galaxy, system, time);
        Vector3D spacePos = session.PositionOf(space, time);
        Assert.Equal(space.PositionAt(time), spacePos);
        Vector3D planetPos = session.PositionOf(planet, time, positions);
        Assert.Equal(positions[planet.HostBodyIndex], planetPos);
        Assert.Throws<ArgumentNullException>(() => session.PositionOf(planet, time));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.PositionOf(planet, time, Array.Empty<Vector3D>()));
    }

    [Fact]
    public void RankByDistance_SortsAscending_AndFiltersByKindAndDiscovery()
    {
        (int galaxy, int system) = FindBothSystem();
        var session = new CuriositySession();
        session.LoadSystem(Seed, galaxy, system, BothGuaranteed);
        CuriosityInstance space = session.FindHostAnomaly(0) is not null
            ? session.Curiosities[0].Kind == CuriosityKind.SpaceObject ? session.Curiosities[0] : session.Curiosities[1]
            : session.Curiosities[0];
        CuriosityInstance planet = session.FindHostAnomaly(0)
            ?? (session.Curiosities[0].Kind == CuriosityKind.PlanetAnomaly ? session.Curiosities[0] : session.Curiosities[1]);

        const double time = 222.0;
        Vector3D[] positions = BodyPositions(galaxy, system, time);
        Vector3D ship = session.PositionOf(space, time, positions);

        IReadOnlyList<CuriosityDistance> all = session.RankByDistance(ship, time, positions);
        Assert.Equal(2, all.Count);
        Assert.Equal(space.Id, all[0].Instance.Id);
        Assert.True(all[0].DistanceAu <= all[1].DistanceAu);

        IReadOnlyList<CuriosityDistance> spaceOnly =
            session.RankByDistance(ship, time, positions, CuriosityMapFilter.SpaceObjects);
        Assert.Single(spaceOnly);
        Assert.Equal(CuriosityKind.SpaceObject, spaceOnly[0].Instance.Kind);

        IReadOnlyList<CuriosityDistance> planetsOnly =
            session.RankByDistance(ship, time, positions, CuriosityMapFilter.PlanetAnomalies);
        Assert.Single(planetsOnly);
        Assert.Equal(planet.Id, planetsOnly[0].Instance.Id);

        session.TryScan(space, ship, time, positions);
        IReadOnlyList<CuriosityDistance> undiscovered =
            session.RankByDistance(ship, time, positions, CuriosityMapFilter.Undiscovered);
        Assert.Single(undiscovered);
        Assert.Equal(planet.Id, undiscovered[0].Instance.Id);
        Assert.True(all[0].Discovered == false);
    }

    [Fact]
    public void RankByDistance_UsesStableIdTieBreak()
    {
        // Обе диковинки в одной точке: корабль в позиции планеты-хозяина, а радиус орбиты
        // космического объекта игнорируется — проверяем детерминированный порядок по Id.
        (int galaxy, int system) = FindBothSystem();
        var session = new CuriositySession();
        session.LoadSystem(Seed, galaxy, system, BothGuaranteed);
        const double time = 10.0;
        Vector3D[] positions = BodyPositions(galaxy, system, time);
        Vector3D ship = session.PositionOf(session.Curiosities[0], time, positions);
        IReadOnlyList<CuriosityDistance> first = session.RankByDistance(ship, time, positions);
        IReadOnlyList<CuriosityDistance> second = session.RankByDistance(ship, time, positions);
        Assert.Equal(first.Count, second.Count);
        for (int i = 0; i < first.Count; i++)
        {
            Assert.Equal(first[i].Instance.Id, second[i].Instance.Id);
            if (i > 0)
            {
                bool sameDistance = Math.Abs(first[i - 1].DistanceAu - first[i].DistanceAu) < 1e-12;
                if (sameDistance)
                {
                    Assert.True(first[i - 1].Instance.Id < first[i].Instance.Id);
                }
            }
        }
    }

    [Fact]
    public void TryScanNearest_OutOfRange_ReturnsNoTarget()
    {
        (int galaxy, int system) = FindBothSystem();
        var session = new CuriositySession();
        session.LoadSystem(Seed, galaxy, system, BothGuaranteed);
        Vector3D far = new(1000.0, 1000.0, 1000.0);
        CuriosityScanOutcome outcome = session.TryScanNearest(far, 5.0, BodyPositions(galaxy, system, 5.0));
        Assert.Equal(CuriosityScanOutcomeKind.NoTargetInRange, outcome.Kind);
        Assert.Null(outcome.Instance);
        Assert.Null(outcome.Result);
        Assert.Equal(0, session.Log.Count);
    }

    [Fact]
    public void TryScanNearest_PrioritizesUndiscovered_ThenRescans()
    {
        (int galaxy, int system) = FindBothSystem();
        var session = new CuriositySession();
        session.LoadSystem(Seed, galaxy, system, BothGuaranteed);
        CuriosityInstance space = session.Curiosities[0].Kind == CuriosityKind.SpaceObject
            ? session.Curiosities[0]
            : session.Curiosities[1];
        CuriosityInstance planet = session.Curiosities[0].Kind == CuriosityKind.PlanetAnomaly
            ? session.Curiosities[0]
            : session.Curiosities[1];

        const double time = 50.0;
        Vector3D[] positions = BodyPositions(galaxy, system, time);
        Vector3D ship = session.PositionOf(space, time, positions);
        const double wide = 1000.0;

        CuriosityScanOutcome first = session.TryScanNearest(ship, time, positions, wide);
        Assert.Equal(CuriosityScanOutcomeKind.Discovered, first.Kind);
        Assert.True(first.IsNewDiscovery);
        Assert.Equal(space.Id, first.Instance!.Id);
        Assert.NotNull(first.Result);
        Assert.Equal(1, first.Result!.ScanCount);
        Assert.Equal(1, session.Log.Count);
        Assert.Equal(50L, session.Log.GetEntry(space.Id)!.DiscoveredAtSecond);

        // Космический объект всё ещё ближе, но неоткрытая планета важнее повторного скана.
        CuriosityScanOutcome second = session.TryScanNearest(ship, time + 1.0, positions, wide);
        Assert.Equal(CuriosityScanOutcomeKind.Discovered, second.Kind);
        Assert.Equal(planet.Id, second.Instance!.Id);
        Assert.Equal(2, session.Log.Count);

        CuriosityScanOutcome third = session.TryScanNearest(ship, time + 2.0, positions, wide);
        Assert.Equal(CuriosityScanOutcomeKind.Rescanned, third.Kind);
        Assert.False(third.IsNewDiscovery);
        Assert.Equal(space.Id, third.Instance!.Id);
        Assert.Equal(2, third.Result!.ScanCount);
        Assert.Equal(52L, session.Log.GetEntry(space.Id)!.LastScanSecond);
    }

    [Fact]
    public void TryScan_RejectsOutOfRange_AndInvalidRadius()
    {
        (int galaxy, int system) = FindBothSystem();
        var session = new CuriositySession();
        session.LoadSystem(Seed, galaxy, system, BothGuaranteed);
        CuriosityInstance space = session.Curiosities[0].Kind == CuriosityKind.SpaceObject
            ? session.Curiosities[0]
            : session.Curiosities[1];
        const double time = 77.0;
        Vector3D[] positions = BodyPositions(galaxy, system, time);
        Vector3D atItem = session.PositionOf(space, time, positions);

        CuriosityScanOutcome far = session.TryScan(space, atItem + new Vector3D(1.0, 0.0, 0.0), time, positions);
        Assert.Equal(CuriosityScanOutcomeKind.NoTargetInRange, far.Kind);
        Assert.Equal(0, session.Log.Count);

        Assert.Throws<ArgumentOutOfRangeException>(() => session.TryScan(space, atItem, time, positions, 0.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.TryScanNearest(atItem, time, positions, -1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => session.FindScanCandidate(atItem, time, positions, double.NaN));
    }

    [Fact]
    public void ExportJson_AndFromJson_RoundTripJournalAndSystem()
    {
        (int galaxy, int system) = FindBothSystem();
        var session = new CuriositySession();
        session.LoadSystem(Seed, galaxy, system, BothGuaranteed);
        CuriosityInstance space = session.Curiosities[0].Kind == CuriosityKind.SpaceObject
            ? session.Curiosities[0]
            : session.Curiosities[1];
        const double time = 90.0;
        Vector3D[] positions = BodyPositions(galaxy, system, time);
        Vector3D atItem = session.PositionOf(space, time, positions);
        session.TryScan(space, atItem, time, positions);

        string json = session.ExportJson();
        CuriositySession restored = CuriositySession.FromJson(Seed, galaxy, system, json, BothGuaranteed);
        Assert.Equal(json, restored.ExportJson());
        Assert.Equal(session.Count, restored.Count);
        Assert.True(restored.IsDiscovered(space.Id));
        CuriosityDiscoveryEntry? original = session.Log.GetEntry(space.Id);
        CuriosityDiscoveryEntry? copy = restored.Log.GetEntry(space.Id);
        Assert.NotNull(original);
        Assert.NotNull(copy);
        Assert.Equal(original!.Name, copy!.Name);
        Assert.Equal(original.TypeId, copy.TypeId);
        Assert.Equal(original.DiscoveredAtSecond, copy.DiscoveredAtSecond);
    }

    [Fact]
    public void Reset_ClearsLogAndSystem_AndGameSecondClamps()
    {
        (int galaxy, int system) = FindBothSystem();
        var session = new CuriositySession();
        session.LoadSystem(Seed, galaxy, system, BothGuaranteed);
        Assert.True(session.Count > 0);
        session.Reset(1234UL);
        Assert.True(session.HasWorld);
        Assert.Equal(1234UL, session.WorldSeed);
        Assert.Equal(0, session.Count);
        Assert.Equal(0, session.Log.Count);
        Assert.Equal(-1, session.GalaxyIndex);
        Assert.Equal(-1, session.SystemIndex);

        Assert.Equal(0L, CuriositySession.GameSecond(-5.0));
        Assert.Equal(0L, CuriositySession.GameSecond(double.NaN));
        Assert.Equal(0L, CuriositySession.GameSecond(double.PositiveInfinity));
        Assert.Equal(0L, CuriositySession.GameSecond(0.99));
        Assert.Equal(42L, CuriositySession.GameSecond(42.75));
        Assert.Equal(long.MaxValue, CuriositySession.GameSecond(1e30));
    }

    [Fact]
    public void ApplyFilter_ValidatesArguments()
    {
        var log = new CuriosityDiscoveryLog();
        IReadOnlyList<CuriosityInstance> empty = Array.Empty<CuriosityInstance>();
        Assert.Throws<ArgumentNullException>(() => CuriositySession.ApplyFilter(null!, log, CuriosityMapFilter.All));
        Assert.Throws<ArgumentNullException>(() => CuriositySession.ApplyFilter(empty, null!, CuriosityMapFilter.All));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CuriositySession.ApplyFilter(empty, log, (CuriosityMapFilter)999));
        Assert.Empty(CuriositySession.ApplyFilter(empty, log, CuriosityMapFilter.All));

        CuriosityInstance space = CuriosityTestKit.FindAnySpaceInstance();
        CuriosityInstance planet = CuriosityTestKit.FindAnyPlanetInstance();
        Assert.True(CuriositySession.MatchesFilter(space, null, CuriosityMapFilter.Undiscovered));
        Assert.False(CuriositySession.MatchesFilter(space, null, CuriosityMapFilter.PlanetAnomalies));
        Assert.True(CuriositySession.MatchesFilter(planet, log, CuriosityMapFilter.PlanetAnomalies));
        Assert.True(CuriositySession.MatchesFilter(planet, log, CuriosityMapFilter.Undiscovered));
        Assert.Throws<ArgumentNullException>(() => CuriositySession.MatchesFilter(null!, log, CuriosityMapFilter.All));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => CuriositySession.MatchesFilter(space, log, (CuriosityMapFilter)(-1)));
    }
}
