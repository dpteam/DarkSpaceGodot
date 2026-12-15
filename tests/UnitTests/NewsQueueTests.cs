using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.ALife;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты очереди новостей с задержкой доставки Phase 2a: расписание, дедуп, лимиты, табло.</summary>
public sealed class NewsQueueTests
{
    private static readonly SystemKey Source = new(0, 0);
    private static readonly SystemKey Remote = new(0, 1);
    private static readonly SystemKey Far = new(0, 2);

    [Fact]
    public void DelayFormula_DependsOnChannelAndHops()
    {
        var queue = new NewsQueue(Phase2TestKit.WorldSeed);
        Assert.Equal(0, queue.ComputeDelaySeconds(NewsDeliveryChannel.Local, 0));
        Assert.Equal(120, queue.ComputeDelaySeconds(NewsDeliveryChannel.Regional, 0));
        Assert.Equal(120, queue.ComputeDelaySeconds(NewsDeliveryChannel.Regional, 1));
        Assert.Equal(360, queue.ComputeDelaySeconds(NewsDeliveryChannel.Regional, 3));
        Assert.Equal(600, queue.ComputeDelaySeconds(NewsDeliveryChannel.Galactic, 0));
        Assert.Equal(720, queue.ComputeDelaySeconds(NewsDeliveryChannel.Galactic, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => queue.ComputeDelaySeconds((NewsDeliveryChannel)99, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => queue.ComputeDelaySeconds(NewsDeliveryChannel.Regional, -1));
    }

    [Fact]
    public void News_NotVisibleBeforeDelay_AppearsAtExactSecond()
    {
        var queue = new NewsQueue(Phase2TestKit.WorldSeed);
        long created = 100;
        const string code = "deficit-signal";
        const string text = "Дефицит в системе Alpha: не хватает 12 ед.";
        ulong localId = queue.Publish(new NewsPublishRequest(
            NewsCategory.Shortage, created, code, text, Source, Source, NewsDeliveryChannel.Local, 0, 700, 2000, 0, 1));
        ulong regionalId = queue.Publish(new NewsPublishRequest(
            NewsCategory.Shortage, created, code, text, Source, Remote, NewsDeliveryChannel.Regional, 2, 700, 2000, 0, 2));
        ulong galacticId = queue.Publish(new NewsPublishRequest(
            NewsCategory.Shortage, created, code, text, Source, Far, NewsDeliveryChannel.Galactic, 1, 700, 2000, 0, 3));
        Assert.NotEqual(0UL, localId);
        Assert.NotEqual(localId, regionalId);
        Assert.NotEqual(regionalId, galacticId);

        Assert.Empty(queue.GetDeliveredForSystem(Source));
        Assert.Empty(queue.GetDeliveredForSystem(Remote));
        Assert.Equal(1, queue.GetPendingCountForSystem(Remote));

        queue.AdvanceTo(created - 1);
        Assert.Equal(0, queue.DeliveredCount);
        Assert.Equal(3, queue.PendingCount);

        queue.AdvanceTo(created);
        Assert.Single(queue.GetDeliveredForSystem(Source));
        Assert.Empty(queue.GetDeliveredForSystem(Remote));
        Assert.Empty(queue.GetDeliveredForSystem(Far));
        DelayedNewsItem local = queue.GetDeliveredForSystem(Source)[0];
        Assert.Equal(created, local.CreatedSecond);
        Assert.Equal(created, local.DeliverSecond);
        Assert.Equal(created, local.DeliveredSecond);

        queue.AdvanceTo(339);
        Assert.Empty(queue.GetDeliveredForSystem(Remote));
        Assert.Equal(1, queue.GetPendingCountForSystem(Remote));
        queue.AdvanceTo(340);
        IReadOnlyList<DelayedNewsItem> remoteItems = queue.GetDeliveredForSystem(Remote);
        Assert.Single(remoteItems);
        Assert.Equal(created, remoteItems[0].CreatedSecond);
        Assert.Equal(340, remoteItems[0].DeliverSecond);
        Assert.Equal(340, remoteItems[0].DeliveredSecond);
        Assert.Equal(2, remoteItems[0].HopDistance);
        Assert.Empty(queue.GetDeliveredForSystem(Far));

        queue.AdvanceTo(819);
        Assert.Empty(queue.GetDeliveredForSystem(Far));
        queue.AdvanceTo(820);
        IReadOnlyList<DelayedNewsItem> farItems = queue.GetDeliveredForSystem(Far);
        Assert.Single(farItems);
        Assert.Equal(820, farItems[0].DeliveredSecond);
        Assert.Equal(NewsDeliveryChannel.Galactic, farItems[0].Channel);
    }

    [Fact]
    public void TwoIdenticalRuns_ProduceSameDeliveriesAndBoards()
    {
        string first = RunScenario();
        string second = RunScenario();
        Assert.Equal(first, second);
    }

    [Fact]
    public void DedupAndQueueLimits_AreEnforced()
    {
        var config = new WorldDirectorConfig
        {
            MaxPendingNewsDeliveries = 2,
            MaxDeliveredNews = 1,
            NewsDefaultLifetimeSeconds = 1000,
        };
        var queue = new NewsQueue(Phase2TestKit.WorldSeed, config);
        ulong id = queue.EnqueueEvent(NewsCategory.Economy, 0, "traffic", "Караван прибыл.", Source, 400, 1000, 7);
        ulong duplicate = queue.EnqueueEvent(NewsCategory.Economy, 0, "traffic", "Караван прибыл.", Source, 400, 1000, 7);
        Assert.Equal(id, duplicate);
        Assert.Equal(1, queue.EventCount);
        Assert.Equal(1, queue.DuplicateEvents);

        Assert.True(queue.ScheduleDelivery(id, Source, NewsDeliveryChannel.Local, 0, 0));
        Assert.False(queue.ScheduleDelivery(id, Source, NewsDeliveryChannel.Local, 0, 0));
        Assert.Equal(1, queue.DuplicateDeliveries);
        Assert.True(queue.ScheduleDelivery(id, Remote, NewsDeliveryChannel.Regional, 2, -1));
        Assert.False(queue.ScheduleDelivery(id, Far, NewsDeliveryChannel.Regional, 1, -1));
        Assert.Equal(1, queue.RejectedDeliveries);
        Assert.Equal(2, queue.PendingCount);

        queue.AdvanceTo(0);
        Assert.Equal(1, queue.DeliveredCount);
        Assert.Equal(1, queue.PendingCount);

        ulong secondId = queue.PublishLocal(NewsCategory.Culture, 10, "festival-start", "Праздник начался.", Source, 600, 1000, 0, 9);
        Assert.NotEqual(id, secondId);
        queue.AdvanceTo(10);
        Assert.Equal(1, queue.DeliveredCount);
        Assert.Equal(2, queue.DeliveredTotal);
        Assert.Single(queue.CaptureBoard(Source).Items);
    }

    [Fact]
    public void ExpiredNews_IsDroppedAndNeverVisible()
    {
        var queue = new NewsQueue(Phase2TestKit.WorldSeed);
        ulong id = queue.Publish(new NewsPublishRequest(
            NewsCategory.Shortage, 0, "shortage", "Просроченная новость.", Source, Remote,
            NewsDeliveryChannel.Regional, 2, 500, LifetimeSeconds: 50, StationIndex: -1, EventIndex: 5));
        Assert.Equal(1, queue.PendingCount);
        Assert.NotEqual(0UL, id);
        NewsQueueAdvanceResult result = queue.AdvanceTo(240);
        Assert.True(result.DroppedExpired >= 1);
        Assert.Empty(queue.GetDeliveredForSystem(Remote));
        Assert.Equal(0, queue.DeliveredCount);
        Assert.True(queue.DroppedExpired >= 1);
        Assert.Equal(1, queue.EventCount);
    }

    [Fact]
    public void BoardSnapshot_SortsByImportance_TrimsLines_AndConvertsToWorldNews()
    {
        var queue = new NewsQueue(Phase2TestKit.WorldSeed);
        string longText = new string('Д', 80);
        var station = new StationKey(Source, 0);
        queue.Publish(new NewsPublishRequest(
            NewsCategory.Economy, 0, "traffic", "Обычная новость.", Source, Source,
            NewsDeliveryChannel.Local, 0, 300, 900, 0, 1));
        queue.Publish(new NewsPublishRequest(
            NewsCategory.Shortage, 0, "deficit-signal", longText, Source, Source,
            NewsDeliveryChannel.Local, 0, 900, 900, 0, 2));
        queue.Publish(new NewsPublishRequest(
            NewsCategory.Culture, 0, "festival-start", "Праздничная новость.", Source, Source,
            NewsDeliveryChannel.Local, 0, 600, 900, 0, 3));
        queue.Publish(new NewsPublishRequest(
            NewsCategory.Security, 0, "patrol", "Новость другой станции.", Source, Source,
            NewsDeliveryChannel.Local, 0, 950, 900, 1, 4));
        queue.Publish(new NewsPublishRequest(
            NewsCategory.Security, 0, "system-wide", "Системная новость.", Source, Source,
            NewsDeliveryChannel.Local, 0, 100, 900, -1, 5));
        queue.AdvanceTo(10);

        NewsBoardSnapshot board = queue.CaptureBoard(Source, 0, 4);
        Assert.Equal(4, board.Items.Length);
        Assert.Equal("deficit-signal", board.Items[0].Code);
        Assert.Equal("festival-start", board.Items[1].Code);
        Assert.Equal("traffic", board.Items[2].Code);
        Assert.Equal("system-wide", board.Items[3].Code);
        Assert.Equal(0, board.PendingCount);
        Assert.Equal(longText, board.Headline);
        Assert.Equal(4, board.Lines.Length);
        foreach (string line in board.Lines)
        {
            Assert.True(line.Length <= NewsBoardSnapshot.MaxLineLength);
            Assert.False(string.IsNullOrEmpty(line));
        }

        Assert.EndsWith("…", board.Lines[0]);
        IReadOnlyList<WorldNewsItem> feed = ALifePhase2Bridge.ToWorldNewsFeed(queue, station, 8);
        Assert.Equal(4, feed.Count);
        Assert.Equal(board.Items[0].NewsId, feed[0].NewsId);
        Assert.Equal(board.Items[0].DeliveredSecond, feed[0].CreatedSecond);
        Assert.Equal(board.Items[0].Text, feed[0].Text);

        queue.AdvanceTo(1000);
        NewsBoardSnapshot expiredBoard = queue.CaptureBoard(Source, 0, 4);
        Assert.Empty(expiredBoard.Items);
        Assert.Equal("Сводка: новых сообщений нет.", expiredBoard.Headline);
    }

    [Fact]
    public void SaveRestore_PreservesQueue_AndRejectsCorruptData()
    {
        var queue = new NewsQueue(Phase2TestKit.WorldSeed);
        queue.Publish(new NewsPublishRequest(
            NewsCategory.Economy, 0, "traffic", "Локальная.", Source, Source, NewsDeliveryChannel.Local, 0, 500, 1000, 0, 1));
        queue.Publish(new NewsPublishRequest(
            NewsCategory.Economy, 0, "traffic", "Региональная.", Source, Remote, NewsDeliveryChannel.Regional, 2, 500, 1000, -1, 2));
        queue.AdvanceTo(100);

        NewsQueueSaveData save = queue.CaptureSave();
        var restored = new NewsQueue(Phase2TestKit.WorldSeed);
        restored.RestoreFromSave(save);
        Assert.Equal(queue.ClockSeconds, restored.ClockSeconds);
        Assert.Equal(queue.PendingCount, restored.PendingCount);
        Assert.Equal(queue.DeliveredCount, restored.DeliveredCount);
        Assert.Equal(Fingerprint(queue), Fingerprint(restored));

        queue.AdvanceTo(400);
        restored.AdvanceTo(400);
        Assert.Equal(Fingerprint(queue), Fingerprint(restored));

        save.SchemaVersion = 99;
        Assert.Throws<InvalidDataException>(() => new NewsQueue(Phase2TestKit.WorldSeed).RestoreFromSave(save));
        NewsQueueSaveData bad = queue.CaptureSave();
        bad.Pending.Clear();
        bad.Events.Clear();
        bad.Delivered.Clear();
        bad.Pending.Add(new NewsDeliverySaveData
        {
            DeliveryId = 1,
            NewsId = 123,
            CreatedSecond = 0,
            DeliverSecond = 0,
            Category = NewsCategory.Economy,
            Code = "x",
            Text = "x",
            SourceGalaxyIndex = 0,
            SourceSystemIndex = 0,
            DestinationGalaxyIndex = 0,
            DestinationSystemIndex = 0,
            StationIndex = 0,
            Channel = NewsDeliveryChannel.Local,
            Importance = 100,
            ExpireSecond = 100,
        });
        Assert.Throws<InvalidDataException>(() => new NewsQueue(Phase2TestKit.WorldSeed).RestoreFromSave(bad));
    }

    private static string RunScenario()
    {
        var queue = new NewsQueue(Phase2TestKit.WorldSeed);
        queue.Publish(new NewsPublishRequest(
            NewsCategory.Shortage, 10, "shortage-start", "Дефицит.", Source, Source,
            NewsDeliveryChannel.Local, 0, 700, 900, 0, 1));
        queue.Publish(new NewsPublishRequest(
            NewsCategory.Shortage, 10, "shortage-start", "Дефицит.", Source, Remote,
            NewsDeliveryChannel.Regional, 2, 700, 900, -1, 2));
        queue.AdvanceTo(60);
        queue.PublishLocal(NewsCategory.Culture, 70, "festival-start", "Праздник.", Remote, 600, 900, 0, 3);
        queue.AdvanceTo(250);
        queue.AdvanceTo(400);
        return Fingerprint(queue);
    }

    private static string Fingerprint(NewsQueue queue)
    {
        var board = queue.CaptureBoard(Source, 0, 8);
        var remote = queue.CaptureBoard(Remote, 0, 8);
        var sb = new System.Text.StringBuilder();
        sb.Append(queue.ClockSeconds).Append('|').Append(queue.PendingCount).Append('|')
            .Append(queue.DeliveredCount).Append('|').Append(queue.DeliveredTotal).Append('|')
            .Append(queue.DroppedExpired).Append('|').Append(queue.DuplicateEvents).Append('|')
            .Append(queue.DuplicateDeliveries).Append('|').Append(queue.RejectedDeliveries).Append('\n');
        AppendBoard(sb, board);
        AppendBoard(sb, remote);
        return sb.ToString();
    }

    private static void AppendBoard(System.Text.StringBuilder sb, NewsBoardSnapshot board)
    {
        sb.Append(board.DestinationSystem).Append('|').Append(board.StationIndex).Append('|')
            .Append(board.AsOfSecond).Append('|').Append(board.PendingCount).Append('|')
            .Append(board.Headline).Append('\n');
        foreach (DelayedNewsItem item in board.Items)
        {
            sb.Append(item.NewsId).Append('|').Append(item.DeliveryId).Append('|')
                .Append(item.CreatedSecond).Append('|').Append(item.DeliverSecond).Append('|')
                .Append(item.DeliveredSecond).Append('|').Append(item.Category).Append('|')
                .Append(item.Code).Append('|').Append(item.Text).Append('|')
                .Append(item.Importance).Append('|').Append(item.ExpireSecond).Append('\n');
        }
    }
}
