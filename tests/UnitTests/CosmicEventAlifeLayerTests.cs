using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkSpace.Core.ALife;
using DarkSpace.Core.CosmicEvents;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Производный A-Life слой космических событий: объявления, новости, задержка света, каналы,
/// детерминизм, бюджеты, восстановление и отсутствие влияния на golden-снимок.
/// </summary>
public sealed class CosmicEventAlifeLayerTests
{
    private static readonly SystemKey ObserverSystem = new(1, 7);

    [Fact]
    public void Step_AnnouncesLocalEventsWithExactAddressAndTime()
    {
        CosmicEventAlifeLayer layer = CreateLayer(out _);

        CosmicEventAlifeStepResult result = layer.Step(7_200L);

        Assert.True(result.Enabled);
        Assert.NotEmpty(result.Started);
        Assert.Equal(7_200L, layer.ClockSecond);
        foreach (CosmicEventAlifeAnnouncement item in result.Started)
        {
            Assert.True(item.ObservedSecond > 0L);
            Assert.True(item.ObservedSecond <= 7_200L);
            Assert.False(string.IsNullOrWhiteSpace(item.AddressText));
            Assert.Contains("Вселенная", item.AddressText, StringComparison.Ordinal);
            Assert.True(item.EndSecond > item.StartSecond);
            Assert.True(double.IsFinite(item.DistanceLy));
            Assert.True(item.LightDelaySeconds >= 0L);
        }
    }

    [Fact]
    public void Step_AnnouncementCarriesObservabilityAndConsequences()
    {
        CosmicEventAlifeLayer layer = CreateLayer(out _);

        CosmicEventAlifeStepResult result = layer.Step(7_200L);

        Assert.NotEmpty(result.Started);
        Assert.All(result.Started, item =>
        {
            Assert.NotEqual(CosmicEventObservability.None, item.Channels);
            Assert.NotNull(item.Consequence);
            Assert.Equal(item.EventId, item.Consequence!.EventId);
            Assert.InRange(item.DangerLevel, 0, 5);
            Assert.InRange(item.Importance, 0, 1000);
        });
    }

    [Fact]
    public void Step_PublishesCosmicNewsToQueue()
    {
        CosmicEventAlifeLayer layer = CreateLayer(out NewsQueue news);

        CosmicEventAlifeStepResult result = layer.Step(7_200L);

        Assert.NotEmpty(result.Started);
        Assert.True(result.NewsEnqueued > 0);
        Assert.True(news.EventCount > 0);
        IReadOnlyList<DelayedNewsItem> delivered = news.GetDeliveredForSystem(ObserverSystem, 0, 64);
        Assert.NotEmpty(delivered);
        Assert.All(delivered, item =>
        {
            Assert.Equal(NewsCategory.Cosmic, item.Category);
            Assert.StartsWith("cosmic-", item.Code, StringComparison.Ordinal);
            Assert.Equal(ObserverSystem, item.DestinationSystem);
            Assert.Contains("Вселенная", item.Text, StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData("black-hole-merger")]
    [InlineData("supernova")]
    [InlineData("star-collision")]
    [InlineData("planet-capture")]
    [InlineData("pulsar-glitch")]
    [InlineData("magnetic-storm")]
    [InlineData("station-destroyed")]
    public void Compose_CoversListedRareEventTypes(string typeId)
    {
        CosmicEventAddress address = CosmicEventTestKit.DefaultAddress;
        CosmicEventInstance instance = CosmicEventTestKit.Event(typeId, address, start: 5_000L, duration: 1_200L);
        CosmicEventObservation observation = CosmicEventObservation.Build(
            instance,
            CosmicEventTestKit.DefaultAddress,
            instance.StartSecond);

        CosmicEventAlifeAnnouncement announcement = CosmicEventAlifeNews.Compose(
            instance,
            observation,
            ObserverSystem,
            ObserverSystem,
            CosmicEventAlifeConfig.Default);

        Assert.Equal(typeId, announcement.TypeId);
        Assert.Equal(instance.Kind, announcement.Kind);
        Assert.NotNull(announcement.Consequence);
        Assert.Contains(announcement.Title, announcement.NewsText, StringComparison.Ordinal);
        Assert.Equal(instance.Address, announcement.Address);
    }

    [Fact]
    public void LayerNews_ReachesStationFeedThroughPhase2Bridge()
    {
        CosmicEventAlifeLayer layer = CreateLayer(out NewsQueue news);

        layer.Step(7_200L);

        IReadOnlyList<WorldNewsItem> feed = ALifePhase2Bridge.ToWorldNewsFeed(
            news,
            new StationKey(ObserverSystem, 0),
            32);
        Assert.Contains(feed, item => item.Category == NewsCategory.Cosmic);
    }

    [Fact]
    public void Step_DoesNotAdvanceNewsPastLightDelayForDistantEvent()
    {
        CosmicEventInstance instance = CosmicEventTestKit.Event(
            "supernova",
            CosmicEventAddress.System(0, 0, 1, 2, 4095),
            start: 1_000L,
            duration: 600L);
        CosmicEventAddress observer = CosmicEventTestKit.DefaultAddress;
        CosmicEventObservation observation = CosmicEventObservation.Build(
            instance,
            observer,
            instance.StartSecond,
            CosmicEventPlanConfig.DefaultInstrumentRangeLy,
            CosmicEventPlanConfig.DefaultSkyRangeLy);
        Assert.True(observation.LightDelaySeconds > 1_000L);
        CosmicEventAlifeAnnouncement announcement = CosmicEventAlifeNews.Compose(
            instance,
            observation,
            ObserverSystem,
            ObserverSystem,
            CosmicEventAlifeConfig.Default);
        Assert.False(announcement.HasNews);
        Assert.Contains("задержка", announcement.NewsText, StringComparison.Ordinal);
        Assert.Equal(observation.LightDelaySeconds, announcement.LightDelaySeconds);
    }

    [Fact]
    public void ChooseChannel_IsLocalForSameSystem()
    {
        CosmicEventInstance instance = CosmicEventTestKit.Event("supernova");
        CosmicEventObservation observation = CosmicEventObservation.Build(
            instance,
            CosmicEventTestKit.DefaultAddress,
            instance.StartSecond);

        NewsDeliveryChannel channel = CosmicEventAlifeNews.ChooseChannel(
            observation,
            500.0,
            64,
            out int hops);

        Assert.Equal(NewsDeliveryChannel.Local, channel);
        Assert.Equal(0, hops);
    }

    [Fact]
    public void ChooseChannel_IsRegionalForNearbySkyEvent()
    {
        CosmicEventInstance instance = CosmicEventTestKit.Event(
            "supernova",
            CosmicEventAddress.System(0, 0, 1, 2, 8));
        CosmicEventObservation observation = CosmicEventObservation.Build(
            instance,
            CosmicEventTestKit.DefaultAddress,
            instance.StartSecond);
        Assert.True(observation.FromSky);
        Assert.True(observation.DistanceLy > CosmicEventAlifeConfig.LocalDistanceLy);

        NewsDeliveryChannel channel = CosmicEventAlifeNews.ChooseChannel(
            observation,
            500.0,
            64,
            out int hops);

        Assert.Equal(NewsDeliveryChannel.Regional, channel);
        Assert.InRange(hops, 1, 64);
    }

    [Fact]
    public void ChooseChannel_IsGalacticForRumorsOnly()
    {
        CosmicEventInstance instance = CosmicEventTestKit.Event(
            "black-hole-merger",
            CosmicEventAddress.System(0, 0, 1, 2, 4095));
        CosmicEventObservation observation = CosmicEventObservation.Build(
            instance,
            CosmicEventTestKit.DefaultAddress,
            instance.StartSecond);
        Assert.False(observation.FromSky);
        Assert.False(observation.FromInstruments);
        Assert.True(observation.FromRumors);

        NewsDeliveryChannel channel = CosmicEventAlifeNews.ChooseChannel(
            observation,
            500.0,
            64,
            out int hops);

        Assert.Equal(NewsDeliveryChannel.Galactic, channel);
        Assert.Equal(64, hops);
    }

    [Fact]
    public void Compose_ContainsAddressTimeChannelsAndConsequences()
    {
        CosmicEventInstance instance = CosmicEventTestKit.Event(
            "magnetic-storm",
            CosmicEventTestKit.DefaultBodyAddress,
            start: 42_000L,
            duration: 900L);
        CosmicEventObservation observation = CosmicEventObservation.Build(
            instance,
            CosmicEventTestKit.DefaultAddress,
            instance.PeakSecond);

        CosmicEventAlifeAnnouncement announcement = CosmicEventAlifeNews.Compose(
            instance,
            observation,
            ObserverSystem,
            ObserverSystem,
            CosmicEventAlifeConfig.Default with { MaxNewsTextLength = 480 });

        Assert.Contains(instance.Title, announcement.NewsText, StringComparison.Ordinal);
        Assert.Contains(announcement.AddressText, announcement.NewsText, StringComparison.Ordinal);
        Assert.Contains(CosmicEventText.FormatGameTime(42_000L), announcement.NewsText, StringComparison.Ordinal);
        Assert.Contains("каналы:", announcement.NewsText, StringComparison.Ordinal);
        Assert.Contains("последствия:", announcement.NewsText, StringComparison.Ordinal);
        Assert.Contains("опасность", announcement.NewsText, StringComparison.Ordinal);
        Assert.Equal("cosmic-magnetic-storm", CosmicEventAlifeNews.BuildCode(instance.TypeId));
        Assert.False(announcement.HasNews);
    }

    [Fact]
    public void Compose_TruncatesNewsText()
    {
        CosmicEventInstance instance = CosmicEventTestKit.Event(
            "black-hole-merger",
            CosmicEventAddress.Body(0, 0, 1, 2, 4095, 63, "Длинное-имя-системы", "Длинное-имя-тела"));
        CosmicEventObservation observation = CosmicEventObservation.Build(
            instance,
            CosmicEventTestKit.DefaultAddress,
            instance.StartSecond);

        CosmicEventAlifeAnnouncement announcement = CosmicEventAlifeNews.Compose(
            instance,
            observation,
            ObserverSystem,
            ObserverSystem,
            CosmicEventAlifeConfig.Default with { MaxNewsTextLength = 64 });

        Assert.True(announcement.NewsText.Length <= 64);
        Assert.EndsWith("…", announcement.NewsText, StringComparison.Ordinal);
    }

    [Fact]
    public void ComputeImportance_RisesWithRarityAndDanger()
    {
        CosmicEventInstance comet = CosmicEventTestKit.Event("wandering-comet");
        CosmicEventInstance hypernova = CosmicEventTestKit.Event("hypernova");

        Assert.True(
            CosmicEventAlifeNews.ComputeImportance(hypernova)
            > CosmicEventAlifeNews.ComputeImportance(comet));
    }

    [Fact]
    public void Step_IsDeterministicForSameSeed()
    {
        CosmicEventAlifeLayer first = CreateLayer(out NewsQueue firstNews);
        CosmicEventAlifeLayer second = CreateLayer(out NewsQueue secondNews);

        for (long secondTime = 1_800L; secondTime <= 7_200L; secondTime += 1_800L)
        {
            first.Step(secondTime);
            second.Step(secondTime);
        }

        Assert.Equal(first.Feed.Count, second.Feed.Count);
        for (int i = 0; i < first.Feed.Count; i++)
        {
            Assert.Equal(first.Feed[i].EventId, second.Feed[i].EventId);
            Assert.Equal(first.Feed[i].NewsId, second.Feed[i].NewsId);
            Assert.Equal(first.Feed[i].DeliverSecond, second.Feed[i].DeliverSecond);
            Assert.Equal(first.Feed[i].NewsText, second.Feed[i].NewsText);
            Assert.Equal(first.Feed[i].Address, second.Feed[i].Address);
        }

        Assert.Equal(firstNews.EventCount, secondNews.EventCount);
        Assert.Equal(firstNews.DeliveredTotal, secondNews.DeliveredTotal);
        Assert.Equal(first.WriteState(), second.WriteState());
    }

    [Fact]
    public void Step_DifferentSeedProducesDifferentSchedule()
    {
        CosmicEventAlifeLayer first = CreateLayer(out _, seed: CosmicEventTestKit.WorldSeed);
        CosmicEventAlifeLayer second = CreateLayer(out _, seed: CosmicEventTestKit.WorldSeed + 1UL);

        first.Step(7_200L);
        second.Step(7_200L);

        ulong[] firstIds = first.Feed.Select(item => item.EventId).ToArray();
        ulong[] secondIds = second.Feed.Select(item => item.EventId).ToArray();
        Assert.NotEqual(firstIds, secondIds);
    }

    [Fact]
    public void Step_RepeatedAtSameTimeIsIdempotent()
    {
        CosmicEventAlifeLayer layer = CreateLayer(out NewsQueue news);
        CosmicEventAlifeStepResult first = layer.Step(3_600L);
        int feedCount = layer.Feed.Count;
        long delivered = news.DeliveredTotal;

        CosmicEventAlifeStepResult second = layer.Step(3_600L);

        Assert.Empty(second.Started);
        Assert.Equal(feedCount, layer.Feed.Count);
        Assert.Equal(delivered, news.DeliveredTotal);
        Assert.Equal(first.ToSecond, second.ToSecond);
    }

    [Fact]
    public void Step_ClampsAdvanceBudgetAndContinues()
    {
        var config = CosmicEventAlifeConfig.Default with { MaxAdvanceSecondsPerCall = 600L };
        CosmicEventAlifeLayer layer = CreateLayer(out _, config: config);

        CosmicEventAlifeStepResult first = layer.Step(7_200L);
        Assert.True(first.BudgetExhausted);
        Assert.Equal(600L, first.ToSecond);

        CosmicEventAlifeStepResult second = layer.Step(7_200L);
        Assert.Equal(1_200L, second.ToSecond);
        Assert.True(second.FromSecond < second.ToSecond);
    }

    [Fact]
    public void DisabledLayer_IsNoOp()
    {
        var config = CosmicEventAlifeConfig.Default with { Enabled = false };
        CosmicEventAlifeLayer layer = CreateLayer(out NewsQueue news, config: config);

        CosmicEventAlifeStepResult result = layer.Step(7_200L);

        Assert.False(result.Enabled);
        Assert.Empty(result.Started);
        Assert.Equal(0L, layer.ClockSecond);
        Assert.Equal(0, news.EventCount);
        Assert.Equal(0L, news.ClockSeconds);
    }

    [Fact]
    public void NoObserver_ProducesNoAnnouncements()
    {
        var layer = new CosmicEventAlifeLayer(
            CosmicEventTestKit.WorldSeed,
            news: null,
            config: null,
            planConfig: CosmicEventTestKit.Dense,
            startSecond: 0L,
            region: null,
            observer: null);

        CosmicEventAlifeStepResult result = layer.Step(7_200L);

        Assert.Empty(result.Started);
        Assert.Empty(layer.Feed);
    }

    [Fact]
    public void MinRarity_FiltersAnnouncements()
    {
        CosmicEventAlifeLayer all = CreateLayer(out _);
        CosmicEventAlifeLayer filtered = CreateLayer(
            out _,
            config: CosmicEventAlifeConfig.Default with { MinRarity = CosmicEventRarity.Legendary });

        all.Step(7_200L);
        filtered.Step(7_200L);

        Assert.All(filtered.Feed, item => Assert.Equal(CosmicEventRarity.Legendary, item.Rarity));
        Assert.True(filtered.Feed.Count <= all.Feed.Count);
    }

    [Fact]
    public void ReadState_RestoresClockLogAndFeed()
    {
        CosmicEventAlifeLayer layer = CreateLayer(out _);
        layer.Step(7_200L);
        Assert.NotEmpty(layer.Feed);
        string json = layer.WriteState();

        CosmicEventAlifeLayer restored = CosmicEventAlifeLayer.ReadState(
            json,
            news: null,
            config: null,
            planConfig: CosmicEventTestKit.Dense);

        Assert.Equal(layer.ClockSecond, restored.ClockSecond);
        Assert.Equal(layer.Director.Log.Count, restored.Director.Log.Count);
        Assert.Equal(layer.Feed.Count, restored.Feed.Count);
        for (int i = 0; i < layer.Feed.Count; i++)
        {
            Assert.Equal(layer.Feed[i].EventId, restored.Feed[i].EventId);
            Assert.Equal(layer.Feed[i].ObservedSecond, restored.Feed[i].ObservedSecond);
            Assert.Equal(0UL, restored.Feed[i].NewsId);
        }
    }

    [Fact]
    public void ReadState_RejectsForeignNewsQueue()
    {
        CosmicEventAlifeLayer layer = CreateLayer(out _);
        layer.Step(3_600L);
        string json = layer.WriteState();
        var foreignNews = new NewsQueue(CosmicEventTestKit.WorldSeed + 99UL);

        Assert.Throws<ArgumentException>(() => CosmicEventAlifeLayer.ReadState(
            json,
            foreignNews,
            config: null,
            planConfig: CosmicEventTestKit.Dense));
    }

    [Fact]
    public void NewsQueue_PersistsCosmicCategory()
    {
        var queue = new NewsQueue(CosmicEventTestKit.WorldSeed);
        queue.PublishLocal(
            NewsCategory.Cosmic,
            10L,
            "cosmic-supernova",
            "Сверхновая в дальней системе.",
            ObserverSystem,
            importance: 800,
            lifetimeSeconds: 10_000L);
        queue.AdvanceTo(10L);
        var save = queue.CaptureSave();

        var restored = new NewsQueue(CosmicEventTestKit.WorldSeed);
        restored.RestoreFromSave(save);

        IReadOnlyList<DelayedNewsItem> delivered = restored.GetDeliveredForSystem(ObserverSystem, 0, 8);
        DelayedNewsItem item = Assert.Single(delivered);
        Assert.Equal(NewsCategory.Cosmic, item.Category);
        Assert.Equal("cosmic-supernova", item.Code);
    }

    [Fact]
    public void LayerSources_UseNoForbiddenApisOrSimulationState()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string directory = Path.Combine(root!, "src", "Core", "ALife");
        string[] files = Directory.GetFiles(directory, "CosmicEventAlife*.cs");
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "DateTime",
            "DateTimeOffset",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "Thread.Sleep",
            "Stopwatch",
            "Environment.TickCount",
            "CultureInfo.CurrentCulture",
            "CultureInfo.CurrentUICulture",
            "WorldSimulation",
            "SimulationSnapshot",
            "SnapshotDigest",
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

    private static CosmicEventAlifeLayer CreateLayer(
        out NewsQueue news,
        CosmicEventAlifeConfig? config = null,
        ulong seed = CosmicEventTestKit.WorldSeed)
    {
        news = new NewsQueue(seed);
        return new CosmicEventAlifeLayer(
            seed,
            news,
            config,
            CosmicEventTestKit.Dense,
            startSecond: 0L,
            region: CosmicEventTestKit.DefaultRegion,
            observer: CosmicEventTestKit.DefaultAddress);
    }

    private static string? FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DarkSpace.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }
}