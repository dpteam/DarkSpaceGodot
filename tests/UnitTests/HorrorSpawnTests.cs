using System;
using DarkSpace.Core.Horror;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты детерминированной редкости хоррорных появлений: сиды, биомы, ночь, руины, дрейф.</summary>
public sealed class HorrorSpawnTests
{
    [Fact]
    public void Spawner_IsDeterministicForSameInputs()
    {
        HorrorSiteDescriptor site = HorrorTestKit.Site();
        Assert.True(HorrorSpawner.TryPlan(12345UL, site, 7200, HorrorTestKit.ForcedConfig(), out HorrorEncounter? first));
        Assert.True(HorrorSpawner.TryPlan(12345UL, site, 7200, HorrorTestKit.ForcedConfig(), out HorrorEncounter? second));
        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(first!.Id, second!.Id);
        Assert.Equal(first.Seed, second.Seed);
        Assert.Equal(first.RaceId, second.RaceId);
        Assert.Equal(first.PackSize, second.PackSize);
        Assert.Equal(first.SpawnedAtSecond, second.SpawnedAtSecond);
    }

    [Fact]
    public void Spawner_DefaultRarityIsRareButReachable()
    {
        HorrorConfig config = new() { GraceSeconds = 0 };
        HorrorSiteDescriptor site = HorrorTestKit.Site(kind: HorrorSiteKind.Cave);
        int spawned = 0;
        for (ulong seed = 1; seed <= 1000; seed++)
        {
            if (HorrorSpawner.TryPlan(seed, site, 7200, config, out _))
            {
                spawned++;
            }
        }

        Assert.InRange(spawned, 1, 100);
    }

    [Fact]
    public void Spawner_NoSpawnDuringGracePeriod()
    {
        HorrorSiteDescriptor site = HorrorTestKit.Site();
        Assert.Equal(0, HorrorSpawner.SpawnChancePermille(site, 100));
        Assert.False(HorrorSpawner.TryPlan(1UL, site, 100, HorrorConfig.Default, out _));
        Assert.True(HorrorSpawner.SpawnChancePermille(site, 7200) > 0);
    }

    [Fact]
    public void Spawner_SafeZoneBlocksSpawn_UnlessExplicitlyAllowed()
    {
        HorrorSiteDescriptor safe = HorrorTestKit.Site(safeZone: true);
        Assert.Equal(0, HorrorSpawner.SpawnChancePermille(safe, 7200));

        HorrorConfig allowed = new() { GraceSeconds = 0, AllowSafeZones = true, BaseSpawnChancePermille = 1000, MaxSpawnChancePermille = 10000 };
        Assert.True(HorrorSpawner.SpawnChancePermille(safe, 7200, allowed) > 0);
        Assert.True(HorrorSpawner.TryPlan(5UL, safe, 7200, allowed, out _));
    }

    [Fact]
    public void Spawner_NightAndStormIncreaseChance()
    {
        HorrorSiteDescriptor day = HorrorTestKit.Site();
        HorrorSiteDescriptor night = HorrorTestKit.Site(night: true);
        HorrorSiteDescriptor storm = HorrorTestKit.Site(storm: true);
        HorrorSiteDescriptor nightStorm = HorrorTestKit.Site(night: true, storm: true);

        int dayChance = HorrorSpawner.SpawnChancePermille(day, 7200);
        int nightChance = HorrorSpawner.SpawnChancePermille(night, 7200);
        int stormChance = HorrorSpawner.SpawnChancePermille(storm, 7200);
        int bothChance = HorrorSpawner.SpawnChancePermille(nightStorm, 7200);

        Assert.True(nightChance > dayChance);
        Assert.True(stormChance > dayChance);
        Assert.True(bothChance > nightChance);
        Assert.True(bothChance > stormChance);
    }

    [Fact]
    public void Spawner_RuinsAndSiteKindIncreaseChance()
    {
        int surface = HorrorSpawner.SpawnChancePermille(HorrorTestKit.Site(), 7200);
        int cave = HorrorSpawner.SpawnChancePermille(HorrorTestKit.Site(kind: HorrorSiteKind.Cave), 7200);
        int ruinsSite = HorrorSpawner.SpawnChancePermille(HorrorTestKit.Site(kind: HorrorSiteKind.Ruins), 7200);
        int ruinsFlag = HorrorSpawner.SpawnChancePermille(HorrorTestKit.Site(ruins: true), 7200);
        int drift = HorrorSpawner.SpawnChancePermille(
            HorrorTestKit.Site(kind: HorrorSiteKind.DriftingShip, biome: HorrorBiome.Void),
            7200);
        int anomaly = HorrorSpawner.SpawnChancePermille(
            HorrorTestKit.Site(kind: HorrorSiteKind.AnomalousSignal, biome: HorrorBiome.Radioactive),
            7200);

        Assert.True(cave > surface);
        Assert.True(ruinsSite > cave);
        Assert.True(ruinsFlag > surface);
        Assert.True(drift > surface);
        Assert.True(anomaly > cave);
    }

    [Fact]
    public void Spawner_ChanceIsClampedByMaxSetting()
    {
        HorrorConfig config = new()
        {
            GraceSeconds = 0,
            BaseSpawnChancePermille = 1000,
            MaxSpawnChancePermille = 4000,
        };
        HorrorSiteDescriptor site = HorrorTestKit.Site(kind: HorrorSiteKind.Cave, night: true, storm: true, ruins: true);
        Assert.Equal(4000, HorrorSpawner.SpawnChancePermille(site, 7200, config));
    }

    [Fact]
    public void Spawner_MaxChanceAlwaysSpawns_WithConsistentMetadata()
    {
        HorrorSiteDescriptor site = HorrorTestKit.Site();
        for (ulong seed = 0; seed < 50; seed++)
        {
            Assert.True(HorrorSpawner.TryPlan(seed, site, 3600, HorrorTestKit.ForcedConfig(), out HorrorEncounter? encounter));
            Assert.NotNull(encounter);
            Assert.True(encounter!.Race.SupportsSite(site.Kind));
            Assert.True(encounter.Race.SupportsBiome(site.Biome));
            Assert.InRange(encounter.PackSize, encounter.Race.PackMin, encounter.Race.PackMax);
            Assert.Equal(HorrorEncounterStage.Tracks, encounter.Stage);
            Assert.True(encounter.ExpiresAtSecond > encounter.SpawnedAtSecond);
            Assert.Equal(3600, encounter.SpawnedAtSecond);
        }
    }

    [Fact]
    public void Spawner_PickRaceRespectsSiteAndBiome()
    {
        HorrorSiteDescriptor anomaly = HorrorTestKit.Site(
            kind: HorrorSiteKind.AnomalousSignal,
            biome: HorrorBiome.Radioactive);
        for (ulong seed = 0; seed < 30; seed++)
        {
            HorrorRaceDefinition? race = HorrorSpawner.PickRace(seed, anomaly, 3600);
            Assert.NotNull(race);
            Assert.Equal(HorrorCatalog.VoidChildrenId, race!.Id);
        }

        HorrorSiteDescriptor ocean = HorrorTestKit.Site(kind: HorrorSiteKind.PlanetSurface, biome: HorrorBiome.Oceanic);
        for (ulong seed = 0; seed < 30; seed++)
        {
            HorrorRaceDefinition? race = HorrorSpawner.PickRace(seed, ocean, 3600);
            Assert.NotNull(race);
            Assert.True(race!.Id is HorrorCatalog.SkinWearerId or HorrorCatalog.GutWormId);
        }
    }

    [Fact]
    public void Spawner_RejectsInvalidSite()
    {
        Assert.Throws<ArgumentNullException>(() => HorrorSpawner.SpawnChancePermille(null!, 7200));
        Assert.Throws<ArgumentException>(() => HorrorSpawner.SpawnChancePermille(new HorrorSiteDescriptor(), 7200));
        Assert.Throws<ArgumentException>(() => HorrorSpawner.SpawnChancePermille(
            new HorrorSiteDescriptor { SiteKey = 1, Kind = (HorrorSiteKind)99 },
            7200));
        Assert.Throws<ArgumentException>(() => HorrorSpawner.SpawnChancePermille(
            new HorrorSiteDescriptor { SiteKey = 1, Biome = (HorrorBiome)99 },
            7200));
        Assert.Throws<ArgumentException>(() => HorrorSpawner.TryPlan(1UL, new HorrorSiteDescriptor(), 7200, null, out _));
    }

    [Fact]
    public void Spawner_ZeroChanceNeverSpawns()
    {
        HorrorSiteDescriptor site = HorrorTestKit.Site(kind: HorrorSiteKind.Ruins);
        HorrorConfig zeroBase = new() { GraceSeconds = 0, BaseSpawnChancePermille = 0 };
        Assert.Equal(0, HorrorSpawner.SpawnChancePermille(site, 7200, zeroBase));
        for (ulong seed = 0; seed < 30; seed++)
        {
            Assert.False(HorrorSpawner.TryPlan(seed, site, 7200, zeroBase, out _));
            Assert.False(HorrorSpawner.TryPlan(seed, site, 7200, new HorrorConfig { Intensity = HorrorIntensity.Off, GraceSeconds = 0 }, out _));
        }
    }

    private static HorrorEncounter Spawn(ulong worldSeed, HorrorSiteDescriptor site)
    {
        Assert.True(HorrorSpawner.TryPlan(worldSeed, site, 3600, HorrorTestKit.ForcedConfig(), out HorrorEncounter? encounter));
        Assert.NotNull(encounter);
        return encounter!;
    }
}