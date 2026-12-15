using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Curiosities;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты журнала открытий/сканирования, JSON round-trip и запрещённых API.</summary>
public sealed class CuriositiesDiscoveryTests
{
    [Fact]
    public void EmptyLog_HasNoEntries_AndRoundTrips()
    {
        var log = new CuriosityDiscoveryLog();
        Assert.Equal(0, log.Count);
        Assert.Empty(log.Entries);
        Assert.False(log.IsDiscovered(42UL));
        Assert.Null(log.GetEntry(42UL));

        string json = log.ToJson();
        Assert.False(string.IsNullOrWhiteSpace(json));
        CuriosityDiscoveryLog restored = CuriosityDiscoveryLog.FromJson(json);
        Assert.Equal(0, restored.Count);
        Assert.Empty(restored.Entries);
        Assert.Equal(json, restored.ToJson());
    }

    [Fact]
    public void RecordScan_FirstTimeDiscovers_RepeatIncrementsAndKeepsReward()
    {
        CuriosityInstance instance = CuriosityTestKit.FindAnySpaceInstance();
        var log = new CuriosityDiscoveryLog();

        CuriosityScanResult first = log.RecordScan(instance, 100);
        Assert.True(first.IsNewDiscovery);
        Assert.Equal(1, first.ScanCount);
        Assert.Equal(instance.Id, first.CuriosityId);
        Assert.Equal(instance.RewardKind, first.RewardKind);
        Assert.Equal(instance.RewardText, first.RewardText);
        Assert.Equal(1, log.Count);
        Assert.True(log.IsDiscovered(instance.Id));

        CuriosityDiscoveryEntry? entry = log.GetEntry(instance.Id);
        Assert.NotNull(entry);
        Assert.Equal(instance.TypeId, entry!.TypeId);
        Assert.Equal(instance.Name, entry.Name);
        Assert.Equal(instance.Kind, entry.Kind);
        Assert.Equal(instance.Rarity, entry.Rarity);
        Assert.Equal(instance.GalaxyIndex, entry.GalaxyIndex);
        Assert.Equal(instance.SystemIndex, entry.SystemIndex);
        Assert.Equal(instance.HostBodyIndex, entry.HostBodyIndex);
        Assert.Equal(100, entry.DiscoveredAtSecond);
        Assert.Equal(100, entry.LastScanSecond);
        Assert.Equal(1, entry.ScanCount);

        CuriosityScanResult second = log.RecordScan(instance, 250);
        Assert.False(second.IsNewDiscovery);
        Assert.Equal(2, second.ScanCount);
        Assert.Equal(instance.RewardText, second.RewardText);
        Assert.Equal(1, log.Count);
        Assert.Equal(250, log.GetEntry(instance.Id)!.LastScanSecond);
        Assert.Equal(100, log.GetEntry(instance.Id)!.DiscoveredAtSecond);
    }

    [Fact]
    public void RecordDiscovery_DoesNotIncrementScanCountTwice()
    {
        CuriosityInstance instance = CuriosityTestKit.FindAnyPlanetInstance();
        var log = new CuriosityDiscoveryLog();
        Assert.True(log.RecordDiscovery(instance, 10));
        Assert.False(log.RecordDiscovery(instance, 20));
        Assert.Equal(1, log.Count);
        CuriosityDiscoveryEntry entry = Assert.IsType<CuriosityDiscoveryEntry>(log.GetEntry(instance.Id));
        Assert.Equal(1, entry.ScanCount);
        Assert.Equal(10, entry.DiscoveredAtSecond);
        Assert.Equal(10, entry.LastScanSecond);

        CuriositySnapshot snapshot = instance.ToSnapshot(discovered: true);
        Assert.False(log.RecordDiscovery(snapshot, 30));

        CuriosityInstance other = CuriosityTestKit.FindAnySpaceInstance();
        if (other.Id != instance.Id)
        {
            Assert.True(log.RecordDiscovery(other.ToSnapshot(discovered: true), 40));
            Assert.Equal(2, log.Count);
        }
    }

    [Fact]
    public void Log_Entries_AreSortedById_AndJsonRoundTripIsDeterministic()
    {
        var log = new CuriosityDiscoveryLog();
        CuriosityInstance first = CuriosityTestKit.FindAnySpaceInstance();
        CuriosityInstance second = CuriosityTestKit.FindAnyPlanetInstance();
        Assert.NotEqual(first.Id, second.Id);
        log.RecordScan(second, 20);
        log.RecordScan(first, 10);
        log.RecordScan(second, 30);
        log.RecordScan(first, 15);

        IReadOnlyList<CuriosityDiscoveryEntry> entries = log.Entries;
        Assert.Equal(2, entries.Count);
        Assert.True(entries[0].Id < entries[1].Id);

        string json = log.ToJson();
        CuriosityDiscoveryLog restored = CuriosityDiscoveryLog.FromJson(json);
        Assert.Equal(log.Count, restored.Count);
        Assert.Equal(json, restored.ToJson());
        for (int i = 0; i < entries.Count; i++)
        {
            CuriosityDiscoveryEntry expected = entries[i];
            CuriosityDiscoveryEntry actual = restored.Entries[i];
            Assert.Equal(expected.Id, actual.Id);
            Assert.Equal(expected.TypeId, actual.TypeId);
            Assert.Equal(expected.Name, actual.Name);
            Assert.Equal(expected.Kind, actual.Kind);
            Assert.Equal(expected.Rarity, actual.Rarity);
            Assert.Equal(expected.GalaxyIndex, actual.GalaxyIndex);
            Assert.Equal(expected.SystemIndex, actual.SystemIndex);
            Assert.Equal(expected.HostBodyIndex, actual.HostBodyIndex);
            Assert.Equal(expected.DiscoveredAtSecond, actual.DiscoveredAtSecond);
            Assert.Equal(expected.ScanCount, actual.ScanCount);
            Assert.Equal(expected.LastScanSecond, actual.LastScanSecond);
        }

        Assert.Equal(20, restored.GetEntry(second.Id)!.DiscoveredAtSecond);
        Assert.Equal(2, restored.GetEntry(second.Id)!.ScanCount);
        Assert.Equal(30, restored.GetEntry(second.Id)!.LastScanSecond);
    }

    [Fact]
    public void RecordScan_AndRecordDiscovery_RejectNullAndNegativeSecond()
    {
        var log = new CuriosityDiscoveryLog();
        CuriosityInstance instance = CuriosityTestKit.FindAnySpaceInstance();
        Assert.Throws<ArgumentNullException>(() => log.RecordScan((CuriosityInstance)null!, 0));
        Assert.Throws<ArgumentNullException>(() => log.RecordScan((CuriositySnapshot)null!, 0));
        Assert.Throws<ArgumentNullException>(() => log.RecordDiscovery((CuriosityInstance)null!, 0));
        Assert.Throws<ArgumentNullException>(() => log.RecordDiscovery((CuriositySnapshot)null!, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => log.RecordScan(instance, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => log.RecordScan(instance.ToSnapshot(), -5));
        Assert.Throws<ArgumentOutOfRangeException>(() => log.RecordDiscovery(instance, -2));
        Assert.Equal(0, log.Count);
        Assert.Equal(1, log.RecordScan(instance, 0).ScanCount);
    }

    [Fact]
    public void Snapshot_ToInstance_PreservesFieldsAndGeometry()
    {
        CuriosityInstance space = CuriosityTestKit.FindAnySpaceInstance();
        CuriositySnapshot spaceSnapshot = space.ToSnapshot(discovered: true);
        Assert.True(spaceSnapshot.Discovered);
        Assert.Equal(space.Id, spaceSnapshot.Id);
        Assert.Equal(space.Seed, spaceSnapshot.Seed);
        Assert.Equal(space.TypeId, spaceSnapshot.TypeId);
        Assert.Equal(space.Name, spaceSnapshot.Name);
        Assert.Equal(space.Description, spaceSnapshot.Description);
        Assert.Equal(space.RadiusAu, spaceSnapshot.RadiusAu);
        Assert.Equal(space.Orbit, spaceSnapshot.Orbit);
        Assert.Equal(space.PositionAt(12.5), spaceSnapshot.PositionAt(12.5));

        CuriosityInstance restored = spaceSnapshot.ToInstance();
        Assert.Equal(CuriosityTestKit.Format(space), CuriosityTestKit.Format(restored));

        CuriosityInstance planet = CuriosityTestKit.FindAnyPlanetInstance();
        CuriositySnapshot planetSnapshot = planet.ToSnapshot();
        Assert.False(planetSnapshot.Discovered);
        Assert.Equal(planet.HostBodyIndex, planetSnapshot.HostBodyIndex);
        Assert.Equal(planet.BasePlanetType, planetSnapshot.BasePlanetType);
        Assert.Equal(planet.ModifierCode, planetSnapshot.ModifierCode);
        Assert.Equal(CuriosityTestKit.Format(planet), CuriosityTestKit.Format(planetSnapshot.ToInstance()));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"SchemaVersion\":999,\"Entries\":[]}")]
    [InlineData("{\"SchemaVersion\":1,\"Entries\":null}")]
    [InlineData("{\"SchemaVersion\":1,\"Entries\":[null]}")]
    [InlineData("{\"SchemaVersion\":1,\"Entries\":[{\"Id\":1,\"TypeId\":\"\",\"Name\":\"X\",\"Kind\":0,\"Rarity\":0,\"GalaxyIndex\":0,\"SystemIndex\":0,\"HostBodyIndex\":-1,\"DiscoveredAtSecond\":0,\"ScanCount\":1,\"LastScanSecond\":0}]}")]
    [InlineData("{\"SchemaVersion\":1,\"Entries\":[{\"Id\":1,\"TypeId\":\"quiet_buoy\",\"Name\":\"\",\"Kind\":0,\"Rarity\":0,\"GalaxyIndex\":0,\"SystemIndex\":0,\"HostBodyIndex\":-1,\"DiscoveredAtSecond\":0,\"ScanCount\":1,\"LastScanSecond\":0}]}")]
    [InlineData("{\"SchemaVersion\":1,\"Entries\":[{\"Id\":1,\"TypeId\":\"quiet_buoy\",\"Name\":\"X\",\"Kind\":99,\"Rarity\":0,\"GalaxyIndex\":0,\"SystemIndex\":0,\"HostBodyIndex\":-1,\"DiscoveredAtSecond\":0,\"ScanCount\":1,\"LastScanSecond\":0}]}")]
    [InlineData("{\"SchemaVersion\":1,\"Entries\":[{\"Id\":1,\"TypeId\":\"quiet_buoy\",\"Name\":\"X\",\"Kind\":0,\"Rarity\":99,\"GalaxyIndex\":0,\"SystemIndex\":0,\"HostBodyIndex\":-1,\"DiscoveredAtSecond\":0,\"ScanCount\":1,\"LastScanSecond\":0}]}")]
    [InlineData("{\"SchemaVersion\":1,\"Entries\":[{\"Id\":1,\"TypeId\":\"quiet_buoy\",\"Name\":\"X\",\"Kind\":0,\"Rarity\":0,\"GalaxyIndex\":-1,\"SystemIndex\":0,\"HostBodyIndex\":-1,\"DiscoveredAtSecond\":0,\"ScanCount\":1,\"LastScanSecond\":0}]}")]
    [InlineData("{\"SchemaVersion\":1,\"Entries\":[{\"Id\":1,\"TypeId\":\"quiet_buoy\",\"Name\":\"X\",\"Kind\":0,\"Rarity\":0,\"GalaxyIndex\":0,\"SystemIndex\":0,\"HostBodyIndex\":-2,\"DiscoveredAtSecond\":0,\"ScanCount\":1,\"LastScanSecond\":0}]}")]
    [InlineData("{\"SchemaVersion\":1,\"Entries\":[{\"Id\":1,\"TypeId\":\"quiet_buoy\",\"Name\":\"X\",\"Kind\":0,\"Rarity\":0,\"GalaxyIndex\":0,\"SystemIndex\":0,\"HostBodyIndex\":-1,\"DiscoveredAtSecond\":-1,\"ScanCount\":1,\"LastScanSecond\":0}]}")]
    [InlineData("{\"SchemaVersion\":1,\"Entries\":[{\"Id\":1,\"TypeId\":\"quiet_buoy\",\"Name\":\"X\",\"Kind\":0,\"Rarity\":0,\"GalaxyIndex\":0,\"SystemIndex\":0,\"HostBodyIndex\":-1,\"DiscoveredAtSecond\":0,\"ScanCount\":0,\"LastScanSecond\":0}]}")]
    [InlineData("{\"SchemaVersion\":1,\"Entries\":[{\"Id\":1,\"TypeId\":\"quiet_buoy\",\"Name\":\"X\",\"Kind\":0,\"Rarity\":0,\"GalaxyIndex\":0,\"SystemIndex\":0,\"HostBodyIndex\":-1,\"DiscoveredAtSecond\":10,\"ScanCount\":1,\"LastScanSecond\":5}]}")]
    [InlineData("{\"SchemaVersion\":1,\"Entries\":[{\"Id\":1,\"TypeId\":\"quiet_buoy\",\"Name\":\"X\",\"Kind\":0,\"Rarity\":0,\"GalaxyIndex\":0,\"SystemIndex\":0,\"HostBodyIndex\":-1,\"DiscoveredAtSecond\":0,\"ScanCount\":1,\"LastScanSecond\":0},{\"Id\":1,\"TypeId\":\"quiet_buoy\",\"Name\":\"Y\",\"Kind\":0,\"Rarity\":0,\"GalaxyIndex\":0,\"SystemIndex\":0,\"HostBodyIndex\":-1,\"DiscoveredAtSecond\":1,\"ScanCount\":1,\"LastScanSecond\":1}]}")]
    public void FromJson_RejectsCorruptedOrInvalidData(string json)
    {
        Assert.Throws<InvalidDataException>(() => CuriosityDiscoveryLog.FromJson(json));
    }

    [Fact]
    public void FromJson_RejectsNullString()
    {
        Assert.Throws<ArgumentNullException>(() => CuriosityDiscoveryLog.FromJson(null!));
    }

    [Fact]
    public void CoreCuriositySources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string curiositiesDir = Path.Combine(root!, "src", "Core", "Curiosities");
        string[] files = Directory.GetFiles(curiositiesDir, "*.cs");
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
        };
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    private static string? FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}
