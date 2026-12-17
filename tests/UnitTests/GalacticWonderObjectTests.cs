using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.GalacticWonders;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога, генерации, наблюдаемости, дисков, червоточин и центра галактики.</summary>
public sealed class GalacticWonderObjectTests
{
    private static GalacticWonderConfig Forced => new()
    {
        BinaryStarChanceBasisPoints = 10_000,
        SystemWonderChanceBasisPoints = 10_000,
        MaxWondersPerSystem = 8,
        MaxCometsPerSystem = 3,
        MaxBeltsPerSystem = 1,
    };

    private static GalacticWonderConfig Empty => new()
    {
        BinaryStarChanceBasisPoints = 0,
        SystemWonderChanceBasisPoints = 0,
        MaxWondersPerSystem = 0,
    };

    [Fact]
    public void Catalog_HasNineDefinitions_WithUniqueIds()
    {
        Assert.Equal(9, WonderCatalog.Count);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (WonderDefinition definition in WonderCatalog.All)
        {
            Assert.True(ids.Add(definition.Id));
            Assert.False(string.IsNullOrWhiteSpace(definition.Name));
            Assert.True(definition.MaxDistanceAu >= definition.MinDistanceAu);
        }
    }

    [Fact]
    public void Catalog_CoversAllNineKinds()
    {
        var kinds = new HashSet<WonderKind>();
        foreach (WonderDefinition definition in WonderCatalog.All)
        {
            kinds.Add(definition.Kind);
        }

        foreach (WonderKind kind in Enum.GetValues<WonderKind>())
        {
            if (kind == WonderKind.BinaryStar)
            {
                continue;
            }

            Assert.Contains(kind, kinds);
        }
    }

    [Fact]
    public void Catalog_GetTryGetAndUnknown()
    {
        Assert.Equal(WonderKind.BlackHole, WonderCatalog.Get(WonderCatalog.BlackHoleId).Kind);
        Assert.True(WonderCatalog.TryGet(WonderCatalog.NebulaId, out WonderDefinition? nebula));
        Assert.NotNull(nebula);
        Assert.Null(WonderCatalog.Find("missing"));
        Assert.False(WonderCatalog.TryGet("missing", out _));
        Assert.Throws<KeyNotFoundException>(() => WonderCatalog.Get("missing"));
    }

    [Fact]
    public void BlackHole_IsLinkedToExoticAndWormhole()
    {
        WonderDefinition blackHole = WonderCatalog.Get(WonderCatalog.BlackHoleId);
        Assert.True(blackHole.AllowsWormholeLink);
        Assert.Equal("bh-stellar", blackHole.LinkedExoticId);
        Assert.Equal(WonderHazardLevel.Lethal, blackHole.Hazard);
        Assert.True(blackHole.HazardFlags.HasFlag(WonderHazardFlags.Gravity));
        WonderDefinition wormhole = WonderCatalog.Get(WonderCatalog.WormholeId);
        Assert.True(wormhole.AllowsWormholeLink);
        Assert.Equal(WonderRewardKind.None, wormhole.RewardKind);
    }

    [Fact]
    public void BackgroundObjects_AreMarkedAsBackgroundAndSomeAreScenery()
    {
        Assert.True(WonderCatalog.Get(WonderCatalog.DistantGalaxyId).IsBackground);
        Assert.True(WonderCatalog.Get(WonderCatalog.NebulaId).IsBackground);
        Assert.True(WonderCatalog.Get(WonderCatalog.DistantGalaxyId).IsScenery);
        Assert.False(WonderCatalog.Get(WonderCatalog.BlackHoleId).IsBackground);
        Assert.True(WonderCatalog.Get(WonderCatalog.GalacticCenterId).IsOneTime);
        Assert.True(WonderCatalog.Get(WonderCatalog.GalacticCenterId).IsUnique);
    }

    [Fact]
    public void RarityAndWeights_AreOrderedByFrequency()
    {
        WonderDefinition comet = WonderCatalog.Get(WonderCatalog.CometId);
        WonderDefinition blackHole = WonderCatalog.Get(WonderCatalog.BlackHoleId);
        WonderDefinition wormhole = WonderCatalog.Get(WonderCatalog.WormholeId);
        Assert.True(comet.SpawnWeight > blackHole.SpawnWeight);
        Assert.True(blackHole.SpawnWeight > wormhole.SpawnWeight);
        Assert.True(comet.Rarity < blackHole.Rarity);
        Assert.Equal(WonderRarity.Unique, WonderCatalog.Get(WonderCatalog.GalacticCenterId).Rarity);
    }

    [Fact]
    public void Visibility_DecreasesWithDistance_AndSupportsDeepScan()
    {
        WonderDefinition comet = WonderCatalog.Get(WonderCatalog.CometId);
        Assert.True(comet.VisibilityAt(1.0) > comet.VisibilityAt(20.0));
        Assert.Equal(0.0, comet.VisibilityAt(1.0, deepScan: true) - comet.VisibilityAt(1.0), 12);

        WonderDefinition blackHole = WonderCatalog.Get(WonderCatalog.BlackHoleId);
        Assert.True(blackHole.RequiresDeepScan);
        Assert.Equal(0.0, blackHole.VisibilityAt(10.0));
        Assert.True(blackHole.VisibilityAt(10.0, deepScan: true) > 0.0);
    }

    [Fact]
    public void IsObservableAt_RespectsScannerRadius()
    {
        WonderDefinition nebula = WonderCatalog.Get(WonderCatalog.NebulaId);
        Assert.False(nebula.IsObservableAt(10_000.0, 100.0));
        Assert.True(nebula.IsObservableAt(5_000.0, 10_000.0));
        Assert.False(nebula.IsObservableAt(5_000.0, 0.0));
    }

    [Fact]
    public void Distribution_SharesSumToOne()
    {
        double sum = 0.0;
        foreach (WonderDefinition definition in WonderCatalog.All)
        {
            if (!definition.IsUnique)
            {
                sum += WonderDistribution.Share(definition);
            }
        }

        Assert.Equal(1.0, sum, 10);
        Assert.Equal(WonderCatalog.CometId, WonderCatalog.All.OrderByDescending(x => WonderDistribution.Share(x)).First().Id);
    }

    [Fact]
    public void Distribution_ExpectedPerSystem_MatchesFormula()
    {
        GalacticWonderConfig config = new()
        {
            BinaryStarChanceBasisPoints = 5000,
            SystemWonderChanceBasisPoints = 5000,
            MaxWondersPerSystem = 4,
        };
        WonderDefinition comet = WonderCatalog.Get(WonderCatalog.CometId);
        double expected = 0.5 * 4 * WonderDistribution.Share(comet);
        Assert.Equal(expected, WonderDistribution.ExpectedPerSystem(comet, config), 12);
        Assert.Equal(expected * 100, WonderDistribution.ExpectedPerGalaxy(comet, config, 100), 9);
        Assert.Equal(0.0, WonderDistribution.ExpectedPerGalaxy(comet, config, 0));
        Assert.Equal(0.5, WonderDistribution.BinaryStarProbability(config), 12);
    }

    [Fact]
    public void GenerateSystem_IsDeterministic()
    {
        WonderSystem first = WonderGenerator.GenerateSystem(GalacticWonderTestKit.DefaultWorldSeed, 2, 3, Forced);
        WonderSystem second = WonderGenerator.GenerateSystem(GalacticWonderTestKit.DefaultWorldSeed, 2, 3, Forced);
        Assert.Equal(first.WonderCount, second.WonderCount);
        Assert.Equal(first.HasBinaryStar, second.HasBinaryStar);
        Assert.Equal(
            string.Join("\n", first.Wonders.Select(GalacticWonderTestKit.FormatWonder)),
            string.Join("\n", second.Wonders.Select(GalacticWonderTestKit.FormatWonder)));
        if (first.BinaryStar is { } a && second.BinaryStar is { } b)
        {
            Assert.Equal(GalacticWonderTestKit.FormatBinary(a), GalacticWonderTestKit.FormatBinary(b));
        }
    }

    [Fact]
    public void GenerateSystem_RespectsConfiguredLimits()
    {
        for (int system = 0; system < 20; system++)
        {
            WonderSystem result = WonderGenerator.GenerateSystem(GalacticWonderTestKit.DefaultWorldSeed, 0, system, Forced);
            Assert.True(result.WonderCount <= Forced.MaxWondersPerSystem);
            Assert.True(result.Wonders.Count(x => x.Kind == WonderKind.Comet) <= Forced.MaxCometsPerSystem);
            Assert.True(result.Wonders.Count(x => x.Kind == WonderKind.AsteroidBelt) <= Forced.MaxBeltsPerSystem);
        }
    }

    [Fact]
    public void GenerateSystem_EmptyConfig_ProducesNoWondersOrBinary()
    {
        WonderSystem result = WonderGenerator.GenerateSystem(GalacticWonderTestKit.DefaultWorldSeed, 0, 0, Empty);
        Assert.Empty(result.Wonders);
        Assert.False(result.HasBinaryStar);
    }

    [Fact]
    public void GenerateSystem_BinaryClassForcesBinary()
    {
        WonderSystem result = WonderGenerator.GenerateSystem(
            GalacticWonderTestKit.DefaultWorldSeed,
            0,
            0,
            Empty,
            SpectralClass.Binary);
        Assert.True(result.HasBinaryStar);
        Assert.NotNull(result.BinaryStar);
    }

    [Fact]
    public void GenerateSystem_MapsExistingStarToBinaryType()
    {
        WonderSystem result = WonderGenerator.GenerateSystem(
            GalacticWonderTestKit.DefaultWorldSeed,
            0,
            1,
            Forced,
            SpectralClass.G);
        Assert.NotNull(result.BinaryStar);
        Assert.Contains(result.BinaryStar!.Type, new[] { BinaryStarType.GG, BinaryStarType.GO });
    }

    [Fact]
    public void GenerateGalaxy_ContainsCenterAndAllSystems()
    {
        GalacticWonderGalaxy galaxy = WonderGenerator.GenerateGalaxy(
            GalacticWonderTestKit.DefaultWorldSeed,
            3,
            5,
            Empty);
        Assert.Equal(3, galaxy.GalaxyIndex);
        Assert.Equal(5, galaxy.Systems.Count);
        Assert.Equal(0, galaxy.WonderCount);
        Assert.Equal(0, galaxy.BinaryStarCount);
        Assert.Equal(GalacticCenterGenerator.CenterId, galaxy.Center.Id);
        Assert.Throws<ArgumentOutOfRangeException>(() => WonderGenerator.GenerateGalaxy(1UL, 0, -1));
    }

    [Fact]
    public void GenerateGalaxy_Statistics_CommonObjectsAreMoreFrequent()
    {
        GalacticWonderGalaxy galaxy = WonderGenerator.GenerateGalaxy(
            GalacticWonderTestKit.DefaultWorldSeed,
            0,
            200,
            Forced);
        int comets = 0;
        int belts = 0;
        int blackHoles = 0;
        int wormholes = 0;
        foreach (WonderSystem system in galaxy.Systems)
        {
            foreach (WonderInstance wonder in system.Wonders)
            {
                switch (wonder.DefinitionId)
                {
                    case WonderCatalog.CometId:
                        comets++;
                        break;
                    case WonderCatalog.AsteroidBeltId:
                        belts++;
                        break;
                    case WonderCatalog.BlackHoleId:
                        blackHoles++;
                        break;
                    case WonderCatalog.WormholeId:
                        wormholes++;
                        break;
                }
            }
        }

        Assert.True(comets > belts);
        Assert.True(belts > blackHoles);
        Assert.True(blackHoles > 0);
        Assert.True(wormholes > 0);
        Assert.True(comets > wormholes * 5);
    }

    [Fact]
    public void Instance_PositionAndOrbitWork()
    {
        WonderSystem system = WonderGenerator.GenerateSystem(GalacticWonderTestKit.DefaultWorldSeed, 0, 2, Forced);
        WonderInstance? comet = system.Wonders.FirstOrDefault(x => x.Kind == WonderKind.Comet);
        Assert.NotNull(comet);
        Vector3D first = comet!.PositionAt(0.0);
        Vector3D second = comet.PositionAt(comet.Orbit!.PeriodSeconds / 4.0);
        Assert.True(comet.HasOrbit);
        Assert.NotEqual(first, second);
        Assert.True(comet.VelocityAt(0.0).Length > 0.0);
    }

    [Fact]
    public void Discover_IssuesPioneerBadge_AndIsIdempotent()
    {
        WonderInstance instance = MakeWonder(WonderCatalog.BlackHoleId);
        WonderInstance discovered = instance.Discover(100.0, isFirstDiscoverer: true);
        Assert.True(discovered.Discovered);
        Assert.True(discovered.IsFirstDiscoverer);
        Assert.Equal(DiscoveryBadge.Pioneer, discovered.Badge);
        Assert.Equal(100.0, discovered.FirstSeenGameSecond);

        WonderInstance again = discovered.Discover(200.0, isFirstDiscoverer: false);
        Assert.Equal(100.0, again.FirstSeenGameSecond);
        Assert.Equal(DiscoveryBadge.Pioneer, again.Badge);
        Assert.Throws<ArgumentOutOfRangeException>(() => instance.Discover(-1.0, true));
    }

    [Fact]
    public void Discover_CenterIssuesCoreCartographer()
    {
        WonderInstance center = MakeWonder(WonderCatalog.GalacticCenterId);
        WonderInstance discovered = center.Discover(1.0, isFirstDiscoverer: true);
        Assert.Equal(DiscoveryBadge.CoreCartographer, discovered.Badge);
    }

    [Fact]
    public void ClaimReward_RespectsRewardedFlagAndRange()
    {
        WonderInstance comet = MakeWonder(WonderCatalog.CometId);
        WonderReward reward = comet.ClaimReward();
        Assert.Equal(WonderRewardKind.ScienceData, reward.Kind);
        Assert.InRange(reward.Amount, 1, 3);
        Assert.True(reward.HasReward);
        Assert.Equal(WonderRewardKind.None, comet.WithRewarded().ClaimReward().Kind);
        Assert.False(comet.WithRewarded().IsClaimable);
    }

    [Fact]
    public void HazardLevelAt_ZonesWork()
    {
        WonderInstance blackHole = MakeWonder(WonderCatalog.BlackHoleId);
        Assert.Equal(WonderHazardLevel.Lethal, blackHole.HazardLevelAt(0.1));
        Assert.Equal(WonderHazardLevel.Low, blackHole.HazardLevelAt(4.0));
        Assert.Equal(WonderHazardLevel.None, blackHole.HazardLevelAt(100.0));
        Assert.Equal(WonderHazardLevel.None, blackHole.HazardLevelAt(double.NaN));

        WonderInstance galaxy = MakeWonder(WonderCatalog.DistantGalaxyId);
        Assert.Equal(WonderHazardLevel.None, galaxy.HazardLevelAt(0.0));
    }

    [Fact]
    public void ProtoplanetaryDisk_HasValidRangesAndKeplerProfile()
    {
        for (ulong seed = 1; seed <= 50; seed++)
        {
            ProtoplanetaryDisk disk = ProtoplanetaryDiskGenerator.Generate(seed);
            Assert.True(disk.InnerRadiusAu > 0.0);
            Assert.True(disk.OuterRadiusAu >= disk.InnerRadiusAu);
            Assert.True(disk.GasMassSolar > 0.0);
            Assert.True(disk.DustMassSolar >= 0.0);
            Assert.True(disk.RotationPeriodAtInnerSeconds > 0.0);
            Assert.InRange(disk.ResultingPlanetCount, 1, 12);
            Assert.True(disk.OrbitalSpeedAt(disk.InnerRadiusAu) > disk.OrbitalSpeedAt(disk.OuterRadiusAu));
            Assert.True(disk.OrbitalPeriodAt(disk.InnerRadiusAu) < disk.OrbitalPeriodAt(disk.OuterRadiusAu));
            Assert.True(disk.TemperatureAt(disk.InnerRadiusAu) > disk.TemperatureAt(disk.OuterRadiusAu));
        }
    }

    [Fact]
    public void ProtoplanetaryDisk_BlackHoleVariantIsRareAndDangerous()
    {
        ProtoplanetaryDisk disk = ProtoplanetaryDiskGenerator.Generate(123UL, aroundBlackHole: true);
        Assert.True(disk.AroundBlackHole);
        Assert.True(disk.CentralMassSolar > 1.0);
        Assert.InRange(disk.ResultingPlanetCount, 0, 4);
        Assert.Equal(new WonderColor(170, 205, 255), disk.Color);
    }

    [Fact]
    public void DiskCollapse_ReturnsDeterministicSystemData()
    {
        ProtoplanetaryDisk disk = ProtoplanetaryDiskGenerator.Generate(999UL);
        DiskCollapseResult first = ProtoplanetaryDiskGenerator.Collapse(disk);
        DiskCollapseResult second = ProtoplanetaryDiskGenerator.Collapse(disk);
        Assert.Equal(first, second);
        Assert.InRange(first.PlanetCount, 1, 12);
        Assert.InRange(first.GasGiantCount, 0, first.PlanetCount);
        Assert.True(first.AgeMillionYears > disk.AgeMillionYears);
        Assert.Equal(ProtoplanetaryDiskStage.Collapse, first.FinalStage);
        Assert.Throws<ArgumentNullException>(() => ProtoplanetaryDiskGenerator.Collapse(null!));
    }

    [Fact]
    public void WormholePair_IsLinked_AndTravelHasNoDamage()
    {
        WormholePair pair = WormholePair.Create(GalacticWonderTestKit.DefaultWorldSeed, 0, 1, 0, 9);
        Assert.True(WormholeTransition.IsLinkedPair(pair.Entry, pair.Exit));
        Assert.True(pair.Entry.IsWormholeMouth);
        Assert.NotEqual(pair.Entry.Id, pair.Exit.Id);
        WormholeTravel travel = WormholeTransition.Between(pair.Entry, pair.Exit, 10.0);
        Assert.True(travel.IsValid);
        Assert.Equal(0.0, travel.HullDamage);
        Assert.False(travel.RequiresTool);
        Assert.InRange(travel.TravelSeconds, WormholeTransition.BaseTravelSeconds, WormholeTransition.MaxTravelSeconds);
        Assert.True(travel.EntryDistanceAu > 0.0);
    }

    [Fact]
    public void WormholeTransition_RejectsBrokenPairs()
    {
        WormholePair pair = WormholePair.Create(GalacticWonderTestKit.DefaultWorldSeed, 0, 1, 0, 9);
        WonderInstance unrelated = MakeWonder(WonderCatalog.WormholeId);
        Assert.False(WormholeTransition.IsLinkedPair(pair.Entry, unrelated));
        Assert.False(WormholeTransition.Between(pair.Entry, unrelated, 0.0).IsValid);
        Assert.False(WormholeTransition.IsLinkedPair(pair.Entry, pair.Entry));
        Assert.Throws<ArgumentNullException>(() => WormholeTransition.Between(null!, pair.Exit, 0.0));
    }

    [Fact]
    public void GalacticCenter_IsDeterministic_AndVisitIsOneTime()
    {
        GalacticCenter first = GalacticCenterGenerator.Generate(GalacticWonderTestKit.DefaultWorldSeed, 4);
        GalacticCenter second = GalacticCenterGenerator.Generate(GalacticWonderTestKit.DefaultWorldSeed, 4);
        Assert.Equal(first.Seed, second.Seed);
        Assert.Equal(first.EntityName, second.EntityName);
        Assert.Equal(first.DialogueLines, second.DialogueLines);
        Assert.Equal(3, first.DialogueLines.Count);
        Assert.True(first.EndsGame);
        Assert.True(first.IsOneTime);
        Assert.Equal(WonderRewardKind.EndGame, first.RewardKind);

        GalacticCenterVisit visit = GalacticCenterEncounter.Visit(first, alreadyVisited: false);
        Assert.True(visit.Granted);
        Assert.True(visit.EndsGame);
        Assert.Equal(DiscoveryBadge.CoreCartographer, visit.Badge);
        Assert.Equal(WonderConstants.ArchitectGiftId, visit.RewardItemId);

        GalacticCenterVisit repeat = GalacticCenterEncounter.Visit(first, alreadyVisited: true);
        Assert.False(repeat.Granted);
        Assert.True(repeat.IsRepeat);
        Assert.False(repeat.EndsGame);
        Assert.Equal(WonderRewardKind.None, repeat.RewardKind);
    }

    [Fact]
    public void GalacticCenterGradient_IsMonotonicAndHasEndpoints()
    {
        Assert.Equal(1.0, GalacticCenterGradient.Redness(0.0, 40_000.0), 12);
        Assert.Equal(0.0, GalacticCenterGradient.Redness(40_000.0, 40_000.0), 12);
        Assert.True(GalacticCenterGradient.Redness(10_000.0, 40_000.0) > GalacticCenterGradient.Redness(30_000.0, 40_000.0));
        Assert.Equal(GalacticCenterGradient.InnerTint, GalacticCenterGradient.Tint(0.0, 40_000.0));
        Assert.Equal(GalacticCenterGradient.OuterTint, GalacticCenterGradient.Tint(40_000.0, 40_000.0));
        GalacticBackgroundSample sample = GalacticCenterGradient.Sample(new Vector3D(20_000.0, 0.0, 0.0), 40_000.0);
        Assert.Equal(20_000.0, sample.DistanceAu, 9);
        Assert.Equal(1.0 + (2.5 * sample.Redness), sample.StarDensityMultiplier, 12);
        Assert.Equal(0.0, GalacticCenterGradient.Redness(0.0, 0.0));
    }

    [Fact]
    public void ManualBeltAndComet_CarryInteractionData()
    {
        WonderInstance belt = MakeWonder(WonderCatalog.AsteroidBeltId) with
        {
            BeltInnerAu = 2.0,
            BeltOuterAu = 4.0,
            BodyCount = 12_345,
            CollisionRiskPerCrossing = 0.25,
        };
        Assert.Equal(2.0, belt.BeltInnerAu);
        Assert.Equal(12_345, belt.BodyCount);
        Assert.True(belt.DangerRadiusAu >= 0.1);
        Assert.Equal(WonderHazardLevel.Low, belt.HazardLevelAt(1.0));

        WonderInstance comet = MakeWonder(WonderCatalog.CometId) with
        {
            TailLengthAu = 0.02,
            CollisionRiskPerCrossing = 0.1,
        };
        Assert.Equal(0.02, comet.TailLengthAu);
        Assert.True(comet.Definition.CanCollide);
        Assert.True(comet.DangerRadiusAu > 0.0);
    }

    private static WonderInstance MakeWonder(string definitionId)
    {
        WonderDefinition definition = WonderCatalog.Get(definitionId);
        return new WonderInstance
        {
            Id = 1,
            Seed = 1,
            DefinitionId = definition.Id,
            GalaxyIndex = 0,
            SystemIndex = 0,
            LocalPositionAu = new Vector3D(10.0, 0.0, 0.0),
            VisualRadiusAu = definition.RadiusMinAu,
            RotationPeriodSeconds = 1.0,
            Tint = WonderColor.White,
        };
    }
}