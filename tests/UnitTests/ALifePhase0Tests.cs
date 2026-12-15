using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.ALife;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using Xunit;

namespace DarkSpace.Tests.Unit;

internal static class ALifeTestKit
{
    public const ulong WorldSeed = 0x51A7UL;

    public static (SystemKey StationA, SystemKey StationB, SystemKey NoStation) FindKeys(ulong worldSeed = WorldSeed)
    {
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
        SystemKey? stationA = null;
        SystemKey? stationB = null;
        SystemKey? noStation = null;
        for (int i = 0; i < galaxy.StarCount; i++)
        {
            StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, i);
            if (system.HasStation)
            {
                if (stationA == null)
                {
                    stationA = new SystemKey(0, i);
                }
                else if (stationB == null)
                {
                    stationB = new SystemKey(0, i);
                }
            }
            else if (noStation == null)
            {
                noStation = new SystemKey(0, i);
            }

            if (stationA != null && stationB != null && noStation != null)
            {
                break;
            }
        }

        Assert.NotNull(stationA);
        Assert.NotNull(stationB);
        Assert.NotNull(noStation);
        return (stationA!.Value, stationB!.Value, noStation!.Value);
    }

    public static SystemKey FindKeyWithEconomy(EconomyType economy, ulong worldSeed = WorldSeed)
    {
        for (int galaxyIndex = 0; galaxyIndex < 16; galaxyIndex++)
        {
            GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, galaxyIndex);
            for (int systemIndex = 0; systemIndex < galaxy.StarCount; systemIndex++)
            {
                StarSystemData system = StarSystemGenerator.GenerateSystem(galaxy, systemIndex);
                if (system.HasStation && system.Economy == economy)
                {
                    return new SystemKey(galaxyIndex, systemIndex);
                }
            }
        }

        throw new InvalidOperationException($"Не найдена станция с экономикой {economy}.");
    }

    public static LivingUniverse CreateEnabled(ulong worldSeed = WorldSeed, ALifeConfig? config = null)
        => new(config ?? ALifeConfig.Phase0Enabled, worldSeed);

    public static string FormatNews(WorldNewsItem item)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"{item.NewsId}|{item.CreatedSecond}|{item.Category}|{item.Code}|{item.SourceSystem}|{item.Text}|{item.Importance}|{item.ExpireSecond}");
}

/// <summary>Тесты Phase 0 A-Life: детерминизм, фракции, новости, сохранение, выключенный флаг.</summary>
public sealed class ALifePhase0Tests
{
    [Fact]
    public void Config_DefaultDisabled_AndPhase0Enabled()
    {
        Assert.False(new ALifeConfig().Enabled);
        Assert.False(ALifeConfig.Legacy.Enabled);
        Assert.True(ALifeConfig.Phase0Enabled.Enabled);
    }

    [Fact]
    public void Disabled_IsNoOp_AndDigestStable()
    {
        var universe = new LivingUniverse(new ALifeConfig(), ALifeTestKit.WorldSeed);
        Assert.False(universe.Enabled);
        (SystemKey station, _, _) = ALifeTestKit.FindKeys();
        string before = universe.ComputeMetaDigest();

        ALifeAdvanceResult r1 = universe.AdvanceTo(10_000);
        ALifeAdvanceResult r2 = universe.Advance(500.0);
        Assert.False(r1.Enabled);
        Assert.Equal(0, r1.ToSecond);
        Assert.Equal(0, r1.CellSteps);
        Assert.Equal(0, r2.ToSecond);
        Assert.False(universe.WakeSystem(station, 0));
        Assert.Equal(0, universe.CellCount);
        Assert.False(universe.RecordTrade(new StationKey(station), 0, 5, ALifeTradeSide.Buy));
        Assert.Null(universe.GetStationSnapshot(station));
        Assert.Empty(universe.GetNews());
        Assert.Equal("A-Life выключен.", universe.GetStationHeadline(station));
        Assert.Equal(0, universe.Clock.Seconds);
        Assert.Equal(0, universe.Metrics.AdvanceCalls);
        Assert.Equal(0, universe.Metrics.CellSteps);
        Assert.Equal(before, universe.ComputeMetaDigest());
        Assert.True(universe.CaptureDelta(universe.CaptureMeta()).IsEmpty);
        Assert.False(string.IsNullOrWhiteSpace(universe.WriteState()));
    }

    [Fact]
    public void Determinism_TwoIdenticalRuns_ProduceSameDigestSnapshotsAndNews()
    {
        (SystemKey a, SystemKey b, SystemKey c) = ALifeTestKit.FindKeys();
        var first = ALifeTestKit.CreateEnabled();
        var second = ALifeTestKit.CreateEnabled();

        foreach (LivingUniverse universe in new[] { first, second })
        {
            universe.WakeSystem(a, 0);
            universe.WakeSystem(b, 0);
            universe.WakeSystem(c, 0);
            for (int day = 1; day <= 30; day++)
            {
                universe.AdvanceTo(day * 300L);
            }
        }

        Assert.Equal(first.ComputeMetaDigest(), second.ComputeMetaDigest());
        StationSnapshot firstSnap = Assert.IsType<StationSnapshot>(first.GetStationSnapshot(a));
        StationSnapshot secondSnap = Assert.IsType<StationSnapshot>(second.GetStationSnapshot(a));
        Assert.Equal(firstSnap.Stock, secondSnap.Stock);
        Assert.Equal(firstSnap.BuyPrice, secondSnap.BuyPrice);
        Assert.Equal(firstSnap.SellPrice, secondSnap.SellPrice);
        Assert.Equal(firstSnap.DemandPermille, secondSnap.DemandPermille);
        Assert.Equal(firstSnap.PriceModifierPermille, secondSnap.PriceModifierPermille);

        IReadOnlyList<WorldNewsItem> firstNews = first.GetNews(64);
        IReadOnlyList<WorldNewsItem> secondNews = second.GetNews(64);
        Assert.Equal(firstNews.Count, secondNews.Count);
        for (int i = 0; i < firstNews.Count; i++)
        {
            Assert.Equal(ALifeTestKit.FormatNews(firstNews[i]), ALifeTestKit.FormatNews(secondNews[i]));
        }
    }

    [Fact]
    public void DifferentSeed_ProducesDifferentWorld()
    {
        (SystemKey a, _, _) = ALifeTestKit.FindKeys();
        var first = ALifeTestKit.CreateEnabled(0x51A7UL);
        var second = ALifeTestKit.CreateEnabled(0x7777UL);
        foreach (LivingUniverse universe in new[] { first, second })
        {
            universe.WakeSystem(a, 0);
            universe.AdvanceTo(9000);
        }

        Assert.NotEqual(first.ComputeMetaDigest(), second.ComputeMetaDigest());
    }

    [Fact]
    public void World_ChangesOverLongRun_AndProducesNews()
    {
        (SystemKey a, SystemKey b, SystemKey c) = ALifeTestKit.FindKeys();
        var universe = ALifeTestKit.CreateEnabled();
        universe.WakeSystem(a, 0);
        universe.WakeSystem(b, 0);
        universe.WakeSystem(c, 0);
        StationSnapshot before = Assert.IsType<StationSnapshot>(universe.GetStationSnapshot(a));

        universe.AdvanceTo(90 * 300L);
        StationSnapshot after = Assert.IsType<StationSnapshot>(universe.GetStationSnapshot(a));
        Assert.NotEqual(before.Stock, after.Stock);
        Assert.NotEqual(before.DemandPermille, after.DemandPermille);
        Assert.True(after.LastEvaluatedSecond > 0);
        Assert.NotEmpty(universe.GetNews(64));
        Assert.True(universe.Metrics.CellSteps > 0);
        Assert.True(universe.Metrics.FactionSteps > 0);
        Assert.True(universe.Metrics.SocialUpdates > 0);
    }

    [Fact]
    public void News_AreDeterministic_AndCultureInvariant()
    {
        (SystemKey a, SystemKey b, _) = ALifeTestKit.FindKeys();
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            CultureInfo.CurrentUICulture = new CultureInfo("ru-RU");
            (string digestRu, List<string> newsRu) = RunNewsScenario(a, b);

            CultureInfo.CurrentCulture = new CultureInfo("en-US");
            CultureInfo.CurrentUICulture = new CultureInfo("en-US");
            (string digestUs, List<string> newsUs) = RunNewsScenario(a, b);

            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
            (string digestInv, List<string> newsInv) = RunNewsScenario(a, b);

            Assert.Equal(digestRu, digestUs);
            Assert.Equal(digestRu, digestInv);
            Assert.Equal(newsRu, newsUs);
            Assert.Equal(newsRu, newsInv);
            Assert.NotEmpty(newsRu);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }

    [Fact]
    public void News_HaveUniqueIdsAndDeterministicNewestFirstOrder()
    {
        (SystemKey a, SystemKey b, _) = ALifeTestKit.FindKeys();
        var universe = ALifeTestKit.CreateEnabled();
        universe.WakeSystem(a, 0);
        universe.WakeSystem(b, 0);
        universe.AdvanceTo(60 * 300L);
        IReadOnlyList<WorldNewsItem> news = universe.GetNews(64);
        Assert.NotEmpty(news);
        var ids = new HashSet<ulong>();
        for (int i = 0; i < news.Count; i++)
        {
            Assert.True(ids.Add(news[i].NewsId), "NewsId должен быть уникальным.");
            Assert.False(string.IsNullOrWhiteSpace(news[i].Text));
            Assert.InRange(news[i].Importance, 0, 1000);
            Assert.True(news[i].CreatedSecond <= universe.Clock.Seconds);
            if (i > 0)
            {
                Assert.True(news[i - 1].CreatedSecond >= news[i].CreatedSecond);
            }
        }
    }

    [Fact]
    public void Headline_UsesNewsOrStateSummary()
    {
        (SystemKey a, _, SystemKey noStation) = ALifeTestKit.FindKeys();
        var universe = ALifeTestKit.CreateEnabled();
        Assert.Equal("Нет данных о системе.", universe.GetStationHeadline(a));
        Assert.Equal("Станция не найдена.", universe.GetStationHeadline(a, 1));
        universe.WakeSystem(a, 0);
        universe.WakeSystem(noStation, 0);
        string calm = universe.GetStationHeadline(a);
        Assert.False(string.IsNullOrWhiteSpace(calm));
        Assert.Contains("рынок стабилен", calm);
        string noStationLine = universe.GetStationHeadline(noStation);
        Assert.Contains("Система", noStationLine);

        universe.AdvanceTo(15);
        Assert.False(string.IsNullOrWhiteSpace(universe.GetStationHeadline(a)));
    }

    [Fact]
    public void ShortageAndRecovery_UpdateFlagsHeadlineAndNews()
    {
        (SystemKey a, _, _) = ALifeTestKit.FindKeys();
        var universe = ALifeTestKit.CreateEnabled();
        universe.WakeSystem(a, 0);
        StationSnapshot before = Assert.IsType<StationSnapshot>(universe.GetStationSnapshot(a));
        int commodity = 4;
        int stock = before.Stock[commodity];
        Assert.True(stock > 0);
        Assert.True(universe.RecordTrade(new StationKey(a), commodity, stock, ALifeTradeSide.Buy));
        universe.AdvanceTo(15);
        StationSnapshot afterBuy = Assert.IsType<StationSnapshot>(universe.GetStationSnapshot(a));
        Assert.InRange(afterBuy.Stock[commodity], 0, stock - 1);
        Assert.True((afterBuy.Flags & StationFlags.Shortage) != 0);
        IReadOnlyList<WorldNewsItem> news = universe.GetNewsForSystem(a, 16);
        Assert.NotEmpty(news);
        Assert.Contains(news, item => item.Code == "shortage-start");
        Assert.Contains("Дефицит", universe.GetStationHeadline(a));
        Assert.Equal(afterBuy.Headline, universe.GetStationHeadline(a));

        Assert.True(universe.RecordTrade(new StationKey(a), commodity, 9000, ALifeTradeSide.Sell));
        universe.AdvanceTo(30);
        StationSnapshot afterSell = Assert.IsType<StationSnapshot>(universe.GetStationSnapshot(a));
        Assert.True((afterSell.Flags & StationFlags.Shortage) == 0);
        Assert.Contains(universe.GetNewsForSystem(a, 16), item => item.Code == "shortage-end");
    }

    [Fact]
    public void Factions_AdvanceSlowly_Deterministically_AndStaySymmetric()
    {
        var universe = ALifeTestKit.CreateEnabled();
        FactionState[] initial = new FactionState[FactionState.FactionCount];
        for (int i = 0; i < initial.Length; i++)
        {
            initial[i] = universe.GetFactionState((FactionType)i);
        }

        for (int i = 0; i < initial.Length; i++)
        {
            Assert.InRange(initial[i].MilitaryStrength, 0, 1000);
            Assert.InRange(initial[i].StabilityPermille, 0, 1000);
            Assert.InRange(initial[i].AggressionPermille, 0, 1000);
            Assert.Equal(0, initial[i].Relations[i]);
            for (int j = 0; j < FactionState.FactionCount; j++)
            {
                int a = initial[i].Relations[j];
                int b = initial[j].Relations[i];
                Assert.Equal(a, b);
                Assert.InRange(a, FactionState.MinRelation, FactionState.MaxRelation);
            }
        }

        universe.AdvanceTo(15);
        Assert.Equal(0, universe.GetFactionState(FactionType.EmpireOfDawn).LastStepSecond);
        universe.AdvanceTo(300);
        Assert.Equal(300, universe.GetFactionState(FactionType.EmpireOfDawn).LastStepSecond);

        universe.AdvanceTo(60 * 300L);
        for (int i = 0; i < initial.Length; i++)
        {
            FactionState current = universe.GetFactionState((FactionType)i);
            Assert.Equal(60 * 300L, current.LastStepSecond);
            Assert.InRange(current.MilitaryStrength, 0, 1000);
            Assert.InRange(current.StabilityPermille, 0, 1000);
            Assert.InRange(current.AggressionPermille, 0, 1000);
            Assert.InRange(current.WarWearinessPermille, 0, 1000);
            Assert.True(current.Treasury >= 0);
            Assert.InRange(Math.Abs(current.MilitaryStrength - initial[i].MilitaryStrength), 0, 1000);
            for (int j = 0; j < FactionState.FactionCount; j++)
            {
                Assert.Equal(current.Relations[j], universe.GetFactionState((FactionType)j).Relations[i]);
            }
        }

        Assert.NotEqual(initial[0].Treasury, universe.GetFactionState(FactionType.EmpireOfDawn).Treasury);
    }

    [Fact]
    public void SaveLoad_RoundTrip_PreservesDigest_AndContinuesIdentically()
    {
        (SystemKey a, SystemKey b, _) = ALifeTestKit.FindKeys();
        ALifeConfig config = ALifeConfig.Phase0Enabled;
        var original = ALifeTestKit.CreateEnabled(ALifeTestKit.WorldSeed, config);
        original.WakeSystem(a, 0);
        original.WakeSystem(b, 0);
        original.AdvanceTo(3000);
        original.RecordTrade(new StationKey(a), 4, 25, ALifeTradeSide.Buy);

        string json = original.WriteState();
        Assert.False(string.IsNullOrWhiteSpace(json));
        var restored = LivingUniverse.ReadState(json, config);
        Assert.Equal(original.ComputeMetaDigest(), restored.ComputeMetaDigest());
        Assert.Equal(original.Clock.Seconds, restored.Clock.Seconds);
        Assert.Equal(original.CellCount, restored.CellCount);

        var original2 = ALifeTestKit.CreateEnabled(ALifeTestKit.WorldSeed, config);
        original2.WakeSystem(a, 0);
        original2.WakeSystem(b, 0);
        original2.AdvanceTo(3000);
        original2.RecordTrade(new StationKey(a), 4, 25, ALifeTradeSide.Buy);
        Assert.Equal(original2.WriteState(), json);

        original.AdvanceTo(6000);
        restored.AdvanceTo(6000);
        Assert.Equal(original.ComputeMetaDigest(), restored.ComputeMetaDigest());

        ALifeSaveState badSchema = ALifeSaveState.FromJson(json);
        badSchema.SchemaVersion = 99;
        Assert.Throws<InvalidDataException>(() => LivingUniverse.ReadState(ALifeSaveState.ToJson(badSchema), config));
        Assert.Throws<InvalidDataException>(() => LivingUniverse.ReadState("{not-json", config));
        var wrongConfig = new ALifeConfig { Enabled = true, RulesetVersion = 99 };
        Assert.Throws<InvalidDataException>(() => LivingUniverse.ReadState(json, wrongConfig));
        Assert.Throws<InvalidDataException>(() => LivingUniverse.ReadState("null", config));
    }

    [Fact]
    public void SaveLoad_DisabledWorld_RoundTrips()
    {
        var universe = new LivingUniverse(new ALifeConfig(), ALifeTestKit.WorldSeed);
        string json = universe.WriteState();
        LivingUniverse restored = LivingUniverse.ReadState(json, new ALifeConfig());
        Assert.False(restored.Enabled);
        Assert.Equal(universe.ComputeMetaDigest(), restored.ComputeMetaDigest());
        Assert.Equal(0, restored.Clock.Seconds);
        Assert.Equal(0, restored.CellCount);
    }

    [Fact]
    public void Delta_DetectsChangesAndEmptyBaseline()
    {
        (SystemKey a, _, _) = ALifeTestKit.FindKeys();
        var universe = ALifeTestKit.CreateEnabled();
        universe.WakeSystem(a, 0);
        WorldMetaSnapshot baseline = universe.CaptureMeta();
        WorldDelta empty = universe.CaptureDelta(baseline);
        Assert.True(empty.IsEmpty);

        universe.AdvanceTo(600);
        WorldDelta changed = universe.CaptureDelta(baseline);
        Assert.False(changed.IsEmpty);
        Assert.Contains(a, changed.ChangedCells);
        Assert.Equal(0, changed.FromSecond);
        Assert.Equal(600, changed.ToSecond);
    }

    private static (string Digest, List<string> News) RunNewsScenario(SystemKey a, SystemKey b)
    {
        var universe = ALifeTestKit.CreateEnabled();
        universe.WakeSystem(a, 0);
        universe.WakeSystem(b, 0);
        universe.AdvanceTo(45 * 300L);
        var formatted = new List<string>();
        foreach (WorldNewsItem item in universe.GetNews(64))
        {
            formatted.Add(ALifeTestKit.FormatNews(item));
        }

        return (universe.ComputeMetaDigest(), formatted);
    }
}
