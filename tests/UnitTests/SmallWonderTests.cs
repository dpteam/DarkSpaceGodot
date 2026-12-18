using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Data;
using DarkSpace.Core.Wonders;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты маленьких чудес: каталог и редкость, детерминированная генерация площадок,
/// одноразовость/кулдауны, JSON, границы текстов и запрещённые API.
/// </summary>
public sealed class SmallWonderTests
{
    private const ulong WorldSeed = 0xD4A7_5EED_5EED_0007UL;
    private const int GalaxyIndex = 3;
    private const int SystemIndex = 11;

    [Fact]
    public void Catalog_HasCuratedSetAcrossRealms()
    {
        IReadOnlyList<SmallWonderDefinition> all = SmallWonderCatalog.All;

        Assert.InRange(all.Count, SmallWonderCatalog.MinCatalogSize, SmallWonderCatalog.MaxCatalogSize);
        Assert.Equal(all.Count, SmallWonderCatalog.TotalCount);
        Assert.True(SmallWonderCatalog.Space.Count >= 6, $"космос: {SmallWonderCatalog.Space.Count}");
        Assert.True(SmallWonderCatalog.Station.Count >= 6, $"станция: {SmallWonderCatalog.Station.Count}");
        Assert.True(SmallWonderCatalog.Surface.Count >= 6, $"поверхность: {SmallWonderCatalog.Surface.Count}");

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var catalogIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (SmallWonderDefinition definition in all)
        {
            Assert.True(ids.Add(definition.Id), $"дубликат id: {definition.Id}");
            Assert.True(catalogIds.Add(definition.CatalogId), $"дубликат номера: {definition.CatalogId}");
            Assert.StartsWith("SW-", definition.CatalogId, StringComparison.Ordinal);
            Assert.InRange(definition.Title.Length, 3, SmallWonderDefinition.MaxTitleLength);
            Assert.InRange(definition.JournalLine.Length, 20, SmallWonderDefinition.MaxTextLength);
            Assert.InRange(definition.BehaviorLine.Length, 10, SmallWonderDefinition.MaxBehaviorLength);
            Assert.InRange(definition.HumorLine.Length, 5, SmallWonderDefinition.MaxHumorLength);
            Assert.Equal(definition, SmallWonderCatalog.Find(definition.Id));
            Assert.Contains(definition, SmallWonderCatalog.ByRealm(definition.Realm));
        }

        Assert.Equal(all.Count, SmallWonderCatalog.ById.Count);
    }

    [Fact]
    public void Catalog_RarityTableIsOrderedAndComplete()
    {
        Assert.True(SmallWonderCatalog.CommonWeight > SmallWonderCatalog.UncommonWeight);
        Assert.True(SmallWonderCatalog.UncommonWeight > SmallWonderCatalog.RareWeight);
        Assert.True(SmallWonderCatalog.RareWeight > SmallWonderCatalog.LegendaryWeight);
        Assert.True(SmallWonderCatalog.LegendaryWeight > 0);
        Assert.Equal(SmallWonderCatalog.CommonWeight, SmallWonderCatalog.WeightOf(SmallWonderRarity.Common));
        Assert.Equal(SmallWonderCatalog.LegendaryWeight, SmallWonderCatalog.WeightOf(SmallWonderRarity.Legendary));
        Assert.Throws<ArgumentOutOfRangeException>(() => SmallWonderCatalog.WeightOf((SmallWonderRarity)42));

        var rarities = new HashSet<SmallWonderRarity>();
        int rare = 0;
        foreach (SmallWonderDefinition definition in SmallWonderCatalog.All)
        {
            rarities.Add(definition.Rarity);
            if (definition.HasRareReward)
            {
                rare++;
            }
        }

        Assert.Equal(4, rarities.Count);
        Assert.InRange(rare, 2, SmallWonderCatalog.TotalCount / 2);
    }

    [Fact]
    public void Catalog_HasNoHiddenSeasonalContent()
    {
        string[] forbidden =
        {
            "праздник",
            "новогод",
            "рождеств",
            "1 апреля",
            "первое апреля",
            "пасхал",
            "easter",
            "april",
            "новый год",
        };

        foreach (SmallWonderDefinition definition in SmallWonderCatalog.All)
        {
            string text = string.Join(
                " | ",
                definition.Title,
                definition.JournalLine,
                definition.BehaviorLine,
                definition.HumorLine,
                definition.Reward.Title);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.OrdinalIgnoreCase);
            }
        }
    }

    [Fact]
    public void Definition_RejectsInvalidBoundsAndCombinations()
    {
        var reward = new SmallWonderReward(SmallWonderRewardKind.JournalNote, "test_reward", "Тестовая награда");

        Assert.Throws<ArgumentException>(() => new SmallWonderReward(SmallWonderRewardKind.JournalNote, "BAD ID", "x"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SmallWonderReward((SmallWonderRewardKind)99, "test_reward", "x"));
        Assert.Throws<ArgumentException>(() => new SmallWonderReward(SmallWonderRewardKind.JournalNote, "ok_reward", string.Empty));

        Assert.Throws<ArgumentException>(() => Define("Bad Slug", reward));
        Assert.Throws<ArgumentException>(() => Define("ok_slug", reward, catalogId: "XX-123"));
        Assert.Throws<ArgumentOutOfRangeException>(() => Define("ok_slug", reward, trigger: SmallWonderTriggerKind.Observation, radius: 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Define("ok_slug", reward, oneShot: true, cooldown: 10.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Define("ok_slug", reward, radius: -1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Define("ok_slug", reward, dwell: -1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Define("ok_slug", reward, cooldown: SmallWonderDefinition.MaxCooldownSeconds + 1.0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Define("ok_slug", reward, title: new string('я', SmallWonderDefinition.MaxTitleLength + 1)));
        Assert.Throws<ArgumentNullException>(() => new SmallWonderDefinition(
            "ok_slug", "SW-FLY-99", SmallWonderRealm.Space, SmallWonderRarity.Common,
            SmallWonderTriggerKind.Observation, false, 0.0, 0.0, 0.0,
            "Тест", new string('т', 30), new string('п', 20), new string('ш', 10), null!));
    }

    [Fact]
    public void GenerationConfig_RejectsInvalidValues()
    {
        var valid = new SmallWonderGenerationConfig();
        valid.Validate();
        Assert.Equal(valid.SpaceRadiusAu, valid.RadiusFor(SmallWonderRealm.Space));
        Assert.Equal(valid.StationRadiusMeters, valid.RadiusFor(SmallWonderRealm.Station));
        Assert.Equal(valid.SurfaceRadiusMeters, valid.RadiusFor(SmallWonderRealm.Surface));

        Assert.Throws<ArgumentOutOfRangeException>(() => new SmallWonderGenerationConfig { WondersPerSite = 0 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new SmallWonderGenerationConfig { WondersPerSite = 99 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new SmallWonderGenerationConfig { SpaceRadiusAu = 0.0 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new SmallWonderGenerationConfig { SpaceRadiusAu = double.NaN }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => new SmallWonderGenerationConfig { SurfaceRadiusMeters = -5.0 }.Validate());
        Assert.Throws<ArgumentOutOfRangeException>(() => valid.RadiusFor((SmallWonderRealm)9));
    }

    [Fact]
    public void GenerateSite_IsDeterministicForSameInputs()
    {
        foreach (SmallWonderRealm realm in Enum.GetValues<SmallWonderRealm>())
        {
            SmallWonderSite first = SmallWonderGenerator.GenerateSite(WorldSeed, GalaxyIndex, SystemIndex, realm, 7);
            SmallWonderSite second = SmallWonderGenerator.GenerateSite(WorldSeed, GalaxyIndex, SystemIndex, realm, 7);

            Assert.Equal(first.Seed, second.Seed);
            Assert.Equal(first.Count, second.Count);
            Assert.True(first.Count > 0);
            for (int i = 0; i < first.Count; i++)
            {
                Assert.Equal(first.Wonders[i].Id, second.Wonders[i].Id);
                Assert.Equal(first.Wonders[i].Seed, second.Wonders[i].Seed);
                Assert.Equal(first.Wonders[i].Definition.Id, second.Wonders[i].Definition.Id);
                Assert.Equal(first.Wonders[i].Position, second.Wonders[i].Position);
            }
        }
    }

    [Fact]
    public void GenerateSite_DependsOnAddressAndIgnoresExclusionOrder()
    {
        SmallWonderSite baseSite = SmallWonderGenerator.GenerateSite(WorldSeed, GalaxyIndex, SystemIndex, SmallWonderRealm.Space, 2);
        SmallWonderSite otherSite = SmallWonderGenerator.GenerateSite(WorldSeed, GalaxyIndex, SystemIndex, SmallWonderRealm.Space, 3);
        SmallWonderSite otherSystem = SmallWonderGenerator.GenerateSite(WorldSeed, GalaxyIndex, SystemIndex + 1, SmallWonderRealm.Space, 2);

        Assert.NotEqual(baseSite.Seed, otherSite.Seed);
        Assert.NotEqual(baseSite.Seed, otherSystem.Seed);
        Assert.NotEqual(
            string.Join(",", baseSite.Wonders.Select(w => w.Id)),
            string.Join(",", otherSite.Wonders.Select(w => w.Id)));
        Assert.NotEqual(
            string.Join(",", baseSite.Wonders.Select(w => w.Id)),
            string.Join(",", otherSystem.Wonders.Select(w => w.Id)));

        string[] excludedA = { SmallWonderCatalog.Space[0].Id, SmallWonderCatalog.Space[1].Id };
        string[] excludedB = { SmallWonderCatalog.Space[1].Id, SmallWonderCatalog.Space[0].Id };
        SmallWonderSite siteA = SmallWonderGenerator.GenerateSite(WorldSeed, GalaxyIndex, SystemIndex, SmallWonderRealm.Space, 2, excludedA);
        SmallWonderSite siteB = SmallWonderGenerator.GenerateSite(WorldSeed, GalaxyIndex, SystemIndex, SmallWonderRealm.Space, 2, excludedB);
        Assert.Equal(siteA.Seed, siteB.Seed);
        Assert.Equal(
            string.Join(",", siteA.Wonders.Select(w => w.Id)),
            string.Join(",", siteB.Wonders.Select(w => w.Id)));
    }

    [Fact]
    public void GenerateSite_RespectsCountsExclusionsAndBounds()
    {
        var config = new SmallWonderGenerationConfig
        {
            WondersPerSite = 4,
            SpaceRadiusAu = 5.0,
            StationRadiusMeters = 9.0,
            SurfaceRadiusMeters = 12.0,
        };

        foreach (SmallWonderRealm realm in Enum.GetValues<SmallWonderRealm>())
        {
            IReadOnlyList<SmallWonderDefinition> realmCatalog = SmallWonderCatalog.ByRealm(realm);
            var excluded = new List<string> { realmCatalog[0].Id, realmCatalog[1].Id };
            SmallWonderSite site = SmallWonderGenerator.GenerateSite(
                WorldSeed,
                GalaxyIndex,
                SystemIndex,
                realm,
                5,
                excluded,
                config);

            Assert.True(site.Count <= config.WondersPerSite);
            Assert.True(site.Count >= 1);
            double radius = config.RadiusFor(realm);
            foreach (SmallWonderInstance instance in site.Wonders)
            {
                Assert.DoesNotContain(instance.Definition.Id, excluded);
                if (instance.HasPosition)
                {
                    Assert.True(instance.Position.Length <= (radius * 0.85) + 1e-6, $"{instance.Definition.Id}: {instance.Position.Length}");
                }
                else
                {
                    Assert.Equal(Vector3D.Zero, instance.Position);
                }
            }

            SmallWonderSite empty = SmallWonderGenerator.GenerateSite(
                WorldSeed,
                GalaxyIndex,
                SystemIndex,
                realm,
                5,
                realmCatalog.Select(d => d.Id).ToArray(),
                config);
            Assert.Equal(0, empty.Count);
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => SmallWonderGenerator.GenerateSite(WorldSeed, -1, SystemIndex, SmallWonderRealm.Space, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SmallWonderGenerator.GenerateSite(WorldSeed, 256, SystemIndex, SmallWonderRealm.Space, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SmallWonderGenerator.GenerateSite(WorldSeed, GalaxyIndex, -1, SmallWonderRealm.Space, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SmallWonderGenerator.GenerateSite(WorldSeed, GalaxyIndex, SystemIndex, SmallWonderRealm.Space, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => SmallWonderGenerator.GenerateSite(WorldSeed, GalaxyIndex, SystemIndex, (SmallWonderRealm)9, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SmallWonderGenerator.GenerateSite(
            WorldSeed, GalaxyIndex, SystemIndex, SmallWonderRealm.Space, 0,
            null,
            new SmallWonderGenerationConfig { WondersPerSite = 0 }));
    }

    [Fact]
    public void Journal_FirstTriggerWritesEntryAndRewardOnce()
    {
        SmallWonderDefinition definition = Definition("orbit_chime");
        var journal = new SmallWonderJournal(WorldSeed);

        SmallWonderTriggerResult first = journal.TryTrigger(definition, 10.0);
        Assert.True(first.IsSuccess);
        Assert.True(first.JournalEntryCreated);
        Assert.True(first.RewardGranted);
        Assert.Equal(1, journal.Count);
        Assert.True(journal.TryGetRecord(definition.Id, out SmallWonderRecord? record));
        Assert.NotNull(record);
        Assert.Equal(1, record!.DiscoveredCount);
        Assert.Equal(10, record.FirstSeenSecond);
        Assert.Equal(10, record.LastSeenSecond);
        Assert.True(record.RewardClaimed);
        Assert.Equal(definition.Reward.Id, record.RewardId);

        SmallWonderTriggerResult second = journal.TryTrigger(definition, 610.0);
        Assert.True(second.IsSuccess);
        Assert.False(second.JournalEntryCreated);
        Assert.False(second.RewardGranted);
        Assert.Equal(1, journal.Count);
        Assert.Equal(2, record.DiscoveredCount);
        Assert.Equal(610, record.LastSeenSecond);
    }

    [Fact]
    public void Journal_CooldownBlocksThenAllows()
    {
        SmallWonderDefinition definition = Definition("orbit_chime");
        var journal = new SmallWonderJournal(WorldSeed);
        Assert.True(journal.TryTrigger(definition, 0.0).IsSuccess);

        SmallWonderTriggerResult blocked = journal.TryTrigger(definition, 599.0);
        Assert.Equal(SmallWonderTriggerOutcome.OnCooldown, blocked.Outcome);
        Assert.Equal(1.0, blocked.CooldownRemainingSeconds, 6);

        Assert.True(journal.TryTrigger(definition, 600.0).IsSuccess);
        Assert.True(journal.TryGetRecord(definition.Id, out SmallWonderRecord? record));
        Assert.Equal(2, record!.DiscoveredCount);
    }

    [Fact]
    public void Journal_OneShotConsumesAndStaysConsumed()
    {
        SmallWonderDefinition definition = Definition("satellite_painter");
        var journal = new SmallWonderJournal(WorldSeed);

        SmallWonderTriggerResult first = journal.TryTrigger(definition, 100.0);
        Assert.True(first.IsSuccess);
        Assert.True(journal.IsConsumed(definition.Id));
        Assert.Contains(definition.Id, journal.ConsumedIds);

        SmallWonderTriggerResult second = journal.TryTrigger(definition, 9999.0);
        Assert.Equal(SmallWonderTriggerOutcome.Consumed, second.Outcome);
        Assert.False(second.JournalEntryCreated);
        Assert.False(second.RewardGranted);
        Assert.Equal(1, journal.Count);
    }

    [Fact]
    public void Journal_RejectsTimeRegressionAndInvalidTime()
    {
        SmallWonderDefinition definition = Definition("orbit_chime");
        var journal = new SmallWonderJournal(WorldSeed);
        Assert.True(journal.TryTrigger(definition, 100.0).IsSuccess);

        Assert.Equal(
            SmallWonderTriggerOutcome.TimeRegression,
            journal.TryTrigger(definition, 50.0).Outcome);

        Assert.Throws<ArgumentOutOfRangeException>(() => journal.TryTrigger(definition, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => journal.TryTrigger(definition, double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => journal.TryTrigger(definition, -1.0));
        Assert.Throws<ArgumentNullException>(() => journal.TryTrigger(null!, 1.0));
        Assert.Equal(0, SmallWonderTime.GameSecond(0.5));
        Assert.Equal(long.MaxValue, SmallWonderTime.GameSecond(double.MaxValue));
        Assert.Equal("00:01:05", SmallWonderTime.Clock(65));
        Assert.Equal("00:00:00", SmallWonderTime.Clock(-10));
    }

    [Fact]
    public void Session_ProximityDwellTriggersAfterExactWait()
    {
        int siteIndex = FindSiteIndexWith("window_transit", SmallWonderRealm.Station);
        var session = new SmallWonderSession();
        session.LoadSite(WorldSeed, GalaxyIndex, SystemIndex, SmallWonderRealm.Station, siteIndex);
        SmallWonderInstance instance = session.Site!.Find("window_transit")!;
        Assert.True(instance.DwellSeconds > 0.0);

        Assert.Null(session.UpdateProximity(instance.Position, 0.0));
        Assert.Null(session.UpdateProximity(instance.Position, instance.DwellSeconds - 0.1));
        SmallWonderTriggerResult triggered = session.UpdateProximity(instance.Position, instance.DwellSeconds)!;
        Assert.True(triggered.IsSuccess);
        Assert.True(triggered.JournalEntryCreated);
        Assert.Equal("window_transit", triggered.Definition!.Id);
        Assert.Equal(instance.Id, triggered.Instance!.Id);
    }

    [Fact]
    public void Session_ScanIsRangeLimitedAndOneShotFriendly()
    {
        int siteIndex = FindSiteIndexWith("lost_property", SmallWonderRealm.Station);
        var session = new SmallWonderSession();
        session.LoadSite(WorldSeed, GalaxyIndex, SystemIndex, SmallWonderRealm.Station, siteIndex);
        SmallWonderInstance instance = session.Site!.Find("lost_property")!;

        Vector3D far = new(10000.0, 10000.0, 10000.0);
        SmallWonderTriggerResult outOfRange = session.TryScanNearest(far, 5.0);
        Assert.Equal(SmallWonderTriggerOutcome.OutOfRange, outOfRange.Outcome);
        Assert.Equal(instance.Id, outOfRange.Instance!.Id);

        SmallWonderTriggerResult success = session.TryScanNearest(instance.Position, 5.0);
        Assert.True(success.IsSuccess);
        Assert.True(success.JournalEntryCreated);
        Assert.Equal("lost_property", success.Definition!.Id);
    }

    [Fact]
    public void Session_ObservationRequiresObservationTrigger()
    {
        int siteIndex = FindSiteIndexWithMixedTriggers(SmallWonderRealm.Space);
        var session = new SmallWonderSession();
        session.LoadSite(WorldSeed, GalaxyIndex, SystemIndex, SmallWonderRealm.Space, siteIndex);

        SmallWonderInstance observation = session.Site!.Wonders.First(w => w.Definition.Trigger == SmallWonderTriggerKind.Observation);
        SmallWonderInstance point = session.Site.Wonders.First(w => w.Definition.Trigger != SmallWonderTriggerKind.Observation);

        Assert.Equal(
            SmallWonderTriggerOutcome.WrongTrigger,
            session.ObserveEvent(point.Definition.Id, 1.0).Outcome);
        Assert.Equal(
            SmallWonderTriggerOutcome.NotFound,
            session.ObserveEvent("ghost_wonder", 1.0).Outcome);
        Assert.True(session.ObserveEvent(observation.Definition.Id, 1.0).IsSuccess);

        var empty = new SmallWonderSession();
        Assert.Equal(SmallWonderTriggerOutcome.NoSite, empty.ObserveEvent("orbit_chime", 1.0).Outcome);
        Assert.Equal(SmallWonderTriggerOutcome.NoSite, empty.TryScanNearest(Vector3D.Zero, 1.0).Outcome);
        Assert.Throws<ArgumentNullException>(() => empty.ObserveEvent(null!, 1.0));
    }

    [Fact]
    public void Session_SuppressedFreezesTriggers()
    {
        int siteIndex = FindSiteIndexWith("lost_property", SmallWonderRealm.Station);
        var session = new SmallWonderSession();
        session.LoadSite(WorldSeed, GalaxyIndex, SystemIndex, SmallWonderRealm.Station, siteIndex);
        SmallWonderInstance instance = session.Site!.Find("lost_property")!;
        session.Suppressed = true;

        SmallWonderTriggerResult suppressed = session.TryScanNearest(instance.Position, 5.0);
        Assert.Equal(SmallWonderTriggerOutcome.Suppressed, suppressed.Outcome);
        Assert.Equal(0, session.Journal.Count);

        int proximitySite = FindSiteIndexWith("station_cat", SmallWonderRealm.Station);
        session.LoadSite(WorldSeed, GalaxyIndex, SystemIndex, SmallWonderRealm.Station, proximitySite);
        session.Suppressed = true;
        Assert.Null(session.UpdateProximity(session.Site!.Find("station_cat")!.Position, 5.0));
        Assert.Equal(0, session.Journal.Count);
    }

    [Fact]
    public void Session_ConsumedOneShotIsExcludedOnReload()
    {
        int siteIndex = FindSiteIndexWith("satellite_painter", SmallWonderRealm.Space);
        var session = new SmallWonderSession();
        session.LoadSite(WorldSeed, GalaxyIndex, SystemIndex, SmallWonderRealm.Space, siteIndex);
        SmallWonderInstance instance = session.Site!.Find("satellite_painter")!;
        Assert.True(session.TryScanNearest(instance.Position, 10.0).IsSuccess);

        session.LoadSite(WorldSeed, GalaxyIndex, SystemIndex, SmallWonderRealm.Space, siteIndex);
        Assert.Null(session.Site!.Find("satellite_painter"));
        Assert.DoesNotContain("satellite_painter", session.Site.Wonders.Select(w => w.Definition.Id));
    }

    [Fact]
    public void Session_JournalJsonRoundTripsAndRejectsForeignWorld()
    {
        int siteIndex = FindSiteIndexWith("complaint_book", SmallWonderRealm.Station);
        var session = new SmallWonderSession();
        session.LoadSite(WorldSeed, GalaxyIndex, SystemIndex, SmallWonderRealm.Station, siteIndex);
        SmallWonderInstance instance = session.Site!.Find("complaint_book")!;
        Assert.True(session.TryScanNearest(instance.Position, 42.0).IsSuccess);

        string json = session.ExportJson();
        var restored = new SmallWonderSession();
        restored.LoadJournalFromJson(WorldSeed, json);
        Assert.Equal(1, restored.Journal.Count);
        Assert.True(restored.Journal.IsDiscovered("complaint_book"));
        Assert.Equal(json, restored.ExportJson());

        Assert.Throws<InvalidDataException>(() => restored.LoadJournalFromJson(WorldSeed + 1, json));
    }

    [Fact]
    public void Catalog_JsonRoundTripsDeterministically()
    {
        string first = SmallWonderCatalog.ExportJson();
        string second = SmallWonderCatalog.ExportJson();
        Assert.Equal(first, second);
        Assert.Contains("\"Id\":\"orbit_chime\"", first, StringComparison.Ordinal);
        Assert.DoesNotContain("\n", first, StringComparison.Ordinal);

        IReadOnlyList<SmallWonderDefinition> imported = SmallWonderCatalog.ImportJson(first);
        Assert.Equal(SmallWonderCatalog.TotalCount, imported.Count);

        for (int i = 0; i < imported.Count; i++)
        {
            SmallWonderDefinition original = SmallWonderCatalog.All[i];
            SmallWonderDefinition copy = imported[i];
            Assert.Equal(original.Id, copy.Id);
            Assert.Equal(original.CatalogId, copy.CatalogId);
            Assert.Equal(original.Realm, copy.Realm);
            Assert.Equal(original.Rarity, copy.Rarity);
            Assert.Equal(original.Trigger, copy.Trigger);
            Assert.Equal(original.OneShot, copy.OneShot);
            Assert.Equal(original.CooldownSeconds, copy.CooldownSeconds);
            Assert.Equal(original.TriggerRadius, copy.TriggerRadius);
            Assert.Equal(original.DwellSeconds, copy.DwellSeconds);
            Assert.Equal(original.Title, copy.Title);
            Assert.Equal(original.JournalLine, copy.JournalLine);
            Assert.Equal(original.BehaviorLine, copy.BehaviorLine);
            Assert.Equal(original.HumorLine, copy.HumorLine);
            Assert.Equal(original.Reward.Id, copy.Reward.Id);
            Assert.Equal(original.Reward.Kind, copy.Reward.Kind);
            Assert.Equal(original.Reward.Title, copy.Reward.Title);
        }
    }

    [Fact]
    public void Catalog_JsonRejectsCorruptPayloads()
    {
        Assert.Throws<InvalidDataException>(() => SmallWonderCatalog.ImportJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => SmallWonderCatalog.ImportJson("   "));
        Assert.Throws<InvalidDataException>(() => SmallWonderCatalog.ImportJson("{broken"));
        Assert.Throws<InvalidDataException>(() => SmallWonderCatalog.ImportJson("[]"));
        Assert.Throws<InvalidDataException>(() => SmallWonderCatalog.ImportJson("null"));
    }

    [Fact]
    public void Journal_JsonRoundTripsAndIsStable()
    {
        var journal = new SmallWonderJournal(WorldSeed);
        Assert.True(journal.TryTrigger(Definition("station_cat"), 12.0).IsSuccess);
        Assert.True(journal.TryTrigger(Definition("orbit_chime"), 30.0).IsSuccess);
        Assert.True(journal.TryTrigger(Definition("satellite_painter"), 50.0).IsSuccess);

        string json = journal.ToJson();
        Assert.Equal(json, journal.ToJson());
        Assert.Contains("\"SchemaVersion\":1", json, StringComparison.Ordinal);
        Assert.Contains("\"WorldSeed\":", json, StringComparison.Ordinal);
        // Записи сериализуются по идентификатору, а не по порядку открытий.
        Assert.True(
            json.IndexOf("\"Id\":\"orbit_chime\"", StringComparison.Ordinal)
            < json.IndexOf("\"Id\":\"station_cat\"", StringComparison.Ordinal));

        SmallWonderJournal restored = SmallWonderJournal.FromJson(json);
        Assert.Equal(journal.WorldSeed, restored.WorldSeed);
        Assert.Equal(journal.Count, restored.Count);
        Assert.Equal(json, restored.ToJson());
        Assert.True(restored.IsConsumed("satellite_painter"));
        Assert.True(restored.TryGetRecord("station_cat", out SmallWonderRecord? record));
        Assert.Equal(1, record!.DiscoveredCount);
        Assert.Equal(12, record.FirstSeenSecond);

        SmallWonderJournal reset = SmallWonderJournal.FromJson(json);
        reset.Reset(WorldSeed + 5);
        Assert.Equal(0, reset.Count);
        Assert.Equal(WorldSeed + 5, reset.WorldSeed);
    }

    [Fact]
    public void Journal_JsonRejectsCorruptPayloadsAndSkipsUnknownIds()
    {
        Assert.Throws<InvalidDataException>(() => SmallWonderJournal.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => SmallWonderJournal.FromJson("   "));
        Assert.Throws<InvalidDataException>(() => SmallWonderJournal.FromJson("{broken"));
        Assert.Throws<InvalidDataException>(() => SmallWonderJournal.FromJson("null"));
        Assert.Throws<InvalidDataException>(() => SmallWonderJournal.FromJson(
            "{\"SchemaVersion\":99,\"WorldSeed\":1,\"Records\":[]}"));
        Assert.Throws<InvalidDataException>(() => SmallWonderJournal.FromJson(
            "{\"SchemaVersion\":1,\"WorldSeed\":1,\"Records\":null}"));
        Assert.Throws<InvalidDataException>(() => SmallWonderJournal.FromJson(
            "{\"SchemaVersion\":1,\"WorldSeed\":1,\"Records\":[" +
            "{\"Id\":\"orbit_chime\",\"DiscoveredCount\":1,\"FirstSeenSecond\":5,\"LastSeenSecond\":4,\"RewardClaimed\":false,\"OneShotConsumed\":false,\"RewardId\":\"\",\"RewardTitle\":\"\",\"RewardKind\":0}]}"));
        Assert.Throws<InvalidDataException>(() => SmallWonderJournal.FromJson(
            "{\"SchemaVersion\":1,\"WorldSeed\":1,\"Records\":[" +
            "{\"Id\":\"orbit_chime\",\"DiscoveredCount\":1,\"FirstSeenSecond\":0,\"LastSeenSecond\":0,\"RewardClaimed\":true,\"OneShotConsumed\":false,\"RewardId\":\"\",\"RewardTitle\":\"\",\"RewardKind\":0}]}"));
        Assert.Throws<InvalidDataException>(() => SmallWonderJournal.FromJson(
            "{\"SchemaVersion\":1,\"WorldSeed\":1,\"Records\":[" +
            "{\"Id\":\"orbit_chime\",\"DiscoveredCount\":1,\"FirstSeenSecond\":0,\"LastSeenSecond\":0,\"RewardClaimed\":false,\"OneShotConsumed\":true,\"RewardId\":\"\",\"RewardTitle\":\"\",\"RewardKind\":0}]}"));

        SmallWonderJournal tolerant = SmallWonderJournal.FromJson(
            "{\"SchemaVersion\":1,\"WorldSeed\":7,\"Records\":[" +
            "{\"Id\":\"ghost_wonder\",\"DiscoveredCount\":1,\"FirstSeenSecond\":0,\"LastSeenSecond\":0,\"RewardClaimed\":false,\"OneShotConsumed\":false,\"RewardId\":\"\",\"RewardTitle\":\"\",\"RewardKind\":0}]}");
        Assert.Equal(7UL, tolerant.WorldSeed);
        Assert.Equal(0, tolerant.Count);
    }

    [Fact]
    public void ToastModel_ShowsOneAtATimeAndRespectsFades()
    {
        var journal = new SmallWonderJournal(WorldSeed);
        var toast = new SmallWonderToastModel();
        SmallWonderTriggerResult first = journal.TryTrigger(Definition("orbit_chime"), 1.0);
        SmallWonderTriggerResult second = journal.TryTrigger(Definition("autopilot_sigh"), 2.0);

        Assert.True(toast.Enqueue(first));
        Assert.True(toast.IsShowing);
        Assert.Equal("orbit_chime", toast.Current!.WonderId);
        Assert.False(toast.Enqueue(first));
        Assert.True(toast.Enqueue(second));
        Assert.Equal(1, toast.QueuedCount);
        Assert.InRange(toast.Alpha01, 0f, 1f);

        for (int i = 0; i < 17; i++)
        {
            toast.Tick(0.25);
        }

        Assert.False(toast.IsShowing);
        Assert.Equal(1, toast.QueuedCount);
        toast.Tick(0.25);
        Assert.True(toast.IsShowing);
        Assert.Equal("autopilot_sigh", toast.Current!.WonderId);

        toast.Clear();
        Assert.False(toast.IsShowing);
        Assert.Equal(0, toast.QueuedCount);
        Assert.Equal(0f, toast.Alpha01);

        Assert.False(toast.Enqueue(SmallWonderTriggerResultReject()));
        Assert.Throws<ArgumentNullException>(() => toast.Enqueue(null!));
    }

    [Fact]
    public void JournalModel_FiltersSortsAndNavigates()
    {
        var journal = new SmallWonderJournal(WorldSeed);
        Assert.True(journal.TryTrigger(Definition("orbit_chime"), 10.0).IsSuccess);
        Assert.True(journal.TryTrigger(Definition("satellite_painter"), 20.0).IsSuccess);
        Assert.True(journal.TryTrigger(Definition("station_cat"), 30.0).IsSuccess);
        Assert.True(journal.TryTrigger(Definition("first_footprint"), 40.0).IsSuccess);

        var model = new SmallWonderJournalModel(journal);
        Assert.Equal(4, model.Rows.Count);
        Assert.Equal(2, model.CountFor(SmallWonderTab.Space));
        Assert.Equal(1, model.CountFor(SmallWonderTab.Station));
        Assert.Equal(1, model.CountFor(SmallWonderTab.Surface));
        Assert.Equal(4, model.CountFor(SmallWonderTab.All));

        // Сортировка: сначала легендарное, затем редкое, затем обычное.
        Assert.Equal("satellite_painter", model.Rows[0].Id);
        Assert.Equal("first_footprint", model.Rows[1].Id);
        Assert.Equal("orbit_chime", model.Rows[2].Id);
        Assert.Equal("station_cat", model.Rows[3].Id);

        model.SetTab(SmallWonderTab.Station);
        Assert.Single(model.Rows);
        Assert.Equal("station_cat", model.SelectedRecord!.Id);

        model.SetTab(SmallWonderTab.All);
        model.SelectRow(0);
        model.MoveSelection(-1);
        Assert.Equal(3, model.SelectedIndex);
        model.MoveSelection(1);
        Assert.Equal(0, model.SelectedIndex);
        model.SelectRow(99);
        Assert.Equal(3, model.SelectedIndex);

        Assert.Contains("Найдено 4 из", model.HeaderLine, StringComparison.Ordinal);
        Assert.Throws<ArgumentOutOfRangeException>(() => model.SetTab((SmallWonderTab)9));
        Assert.Throws<ArgumentNullException>(() => model.Bind(null!));
    }

    [Fact]
    public void JournalModel_DetailLinesStayWithinPanelBounds()
    {
        var journal = new SmallWonderJournal(WorldSeed);
        foreach (SmallWonderDefinition definition in SmallWonderCatalog.All)
        {
            Assert.True(journal.TryTrigger(definition, 1.0).IsSuccess);
        }

        var model = new SmallWonderJournalModel(journal);
        foreach (SmallWonderRecord record in journal.Records)
        {
            IReadOnlyList<SmallWonderDetailLine> lines = model.BuildDetailLines(record);
            Assert.InRange(lines.Count, 5, 8);
            foreach (SmallWonderDetailLine line in lines)
            {
                Assert.False(string.IsNullOrWhiteSpace(line.Text));
                Assert.InRange(line.Text.Length, 1, SmallWonderDefinition.MaxTextLength + 40);
            }
        }

        Assert.Throws<ArgumentNullException>(() => model.BuildDetailLines(null!));
    }

    [Fact]
    public void UiText_FitAndLabelsStayCompact()
    {
        Assert.Equal("аб", SmallWonderUiText.Fit("аб", 5));
        string fitted = SmallWonderUiText.Fit("маленькое чудо на станции", 12);
        Assert.True(fitted.Length <= 12, fitted);
        Assert.EndsWith("…", fitted, StringComparison.Ordinal);
        Assert.Equal("ЧУДО · редкое · КОСМОС", SmallWonderUiText.ToastTitle(Definition("ring_shadow")));
        Assert.Equal("Награда: " + Definition("ring_shadow").Reward.Title + " · редкая", SmallWonderUiText.RewardLine(Definition("ring_shadow")));
        Assert.Equal("готово", SmallWonderUiText.CooldownLabel(0.0));
        Assert.Equal("ещё 3 с", SmallWonderUiText.CooldownLabel(2.1));
        Assert.Equal("рядом", SmallWonderUiText.TriggerHint(SmallWonderTriggerKind.Proximity));
        Assert.Throws<ArgumentOutOfRangeException>(() => SmallWonderUiText.Fit("текст", 1));
        Assert.Throws<ArgumentNullException>(() => SmallWonderUiText.Fit(null!, 5));
    }

    [Fact]
    public void CoreWondersSources_HaveNoForbiddenApisOrGodotTypes()
    {
        string root = FindRepositoryRoot();
        string directory = Path.Combine(root, "src", "Core", "Wonders");
        string[] files = Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories);
        Assert.True(files.Length >= 10, $"Ожидалось минимум 10 файлов модуля, найдено {files.Length}.");

        string[] forbidden =
        {
            "DateTime",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid",
            "GetHashCode",
            "using Godot",
            "Console.WriteLine",
            "GD.Print",
            "Environment.TickCount",
            "Stopwatch",
            "CultureInfo.CurrentCulture",
            "TODO: [TECH]",
        };

        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.False(
                    text.Contains(token, StringComparison.OrdinalIgnoreCase),
                    $"{Path.GetFileName(file)} содержит запрещённый токен «{token}».");
            }
        }
    }

    [Fact]
    public void PanelSource_IsSceneFreeAndUsesPs1Grid()
    {
        string root = FindRepositoryRoot();
        string path = Path.Combine(root, "src", "UI", "Gameplay", "SmallWondersPanel.cs");
        Assert.True(File.Exists(path), "Не найден SmallWondersPanel.cs.");
        string text = File.ReadAllText(path);

        Assert.Contains("_Draw", text, StringComparison.Ordinal);
        Assert.Contains("HudLayoutZones", text, StringComparison.Ordinal);
        Assert.DoesNotContain("PackedScene", text, StringComparison.Ordinal);
        Assert.DoesNotContain("ChangeScene", text, StringComparison.Ordinal);
        Assert.DoesNotContain("res://", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Teleport", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("GD.Load", text, StringComparison.Ordinal);
    }

    private static SmallWonderDefinition Definition(string id)
    {
        SmallWonderDefinition? definition = SmallWonderCatalog.Find(id);
        Assert.NotNull(definition);
        return definition!;
    }

    private static SmallWonderTriggerResult SmallWonderTriggerResultReject()
        => SmallWonderTriggerResult.Reject(SmallWonderTriggerOutcome.Consumed, Definition("satellite_painter"), 1);

    private static SmallWonderDefinition Define(
        string id,
        SmallWonderReward reward,
        string catalogId = "SW-FLY-99",
        SmallWonderTriggerKind trigger = SmallWonderTriggerKind.Proximity,
        bool oneShot = false,
        double cooldown = 0.0,
        double radius = 1.0,
        double dwell = 0.0,
        string title = "Тестовое чудо")
        => new(
            id,
            catalogId,
            SmallWonderRealm.Space,
            SmallWonderRarity.Common,
            trigger,
            oneShot,
            cooldown,
            radius,
            dwell,
            title,
            new string('ж', 40),
            new string('п', 30),
            new string('ш', 10),
            reward);

    private static int FindSiteIndexWith(string wonderId, SmallWonderRealm realm)
    {
        for (int siteIndex = 0; siteIndex < 400; siteIndex++)
        {
            SmallWonderSite site = SmallWonderGenerator.GenerateSite(
                WorldSeed,
                GalaxyIndex,
                SystemIndex,
                realm,
                siteIndex);
            if (site.Find(wonderId) is not null)
            {
                return siteIndex;
            }
        }

        throw new InvalidOperationException($"Не найдена площадка с чудом {wonderId}.");
    }

    private static int FindSiteIndexWithMixedTriggers(SmallWonderRealm realm)
    {
        for (int siteIndex = 0; siteIndex < 400; siteIndex++)
        {
            SmallWonderSite site = SmallWonderGenerator.GenerateSite(
                WorldSeed,
                GalaxyIndex,
                SystemIndex,
                realm,
                siteIndex);
            bool hasObservation = false;
            bool hasPoint = false;
            foreach (SmallWonderInstance instance in site.Wonders)
            {
                if (instance.Definition.Trigger == SmallWonderTriggerKind.Observation)
                {
                    hasObservation = true;
                }
                else
                {
                    hasPoint = true;
                }
            }

            if (hasObservation && hasPoint)
            {
                return siteIndex;
            }
        }

        throw new InvalidOperationException("Не найдена площадка со смешанными триггерами.");
    }

    private static string FindRepositoryRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(directory))
        {
            if (File.Exists(Path.Combine(directory, "DarkSpace.sln")))
            {
                return directory;
            }

            directory = Directory.GetParent(directory)?.FullName;
        }

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }
}
