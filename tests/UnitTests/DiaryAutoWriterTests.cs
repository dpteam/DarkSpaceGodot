using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Diary;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты автозаписей: контекст события, дедуп, кулдауны, лимиты и отбор интересного.</summary>
public sealed class DiaryAutoWriterTests
{
    private const ulong WorldSeed = 424242UL;

    [Fact]
    public void Event_WritesEntryWithPlaceParticipantsSourceAndNarration()
    {
        DiaryState state = NewState();
        DiaryEvent evt = DiaryEvent.Create(
            DiaryEventKind.Meeting,
            1_000,
            Place(7, 2),
            source: DiaryEventSource.Npc,
            participants: new[] { "Ксения" },
            tags: new[] { "npc" },
            sourceKey: "npc:42",
            sourceEventId: 42);

        DiaryWriteResult result = state.RecordEvent(evt);

        Assert.True(result.Written);
        Assert.Equal(DiaryWriteStatus.Written, result.Status);
        Assert.NotNull(result.Entry);
        Assert.NotNull(result.Interest);
        DiaryEntry entry = result.Entry!;
        Assert.Equal(DiaryEntryKind.Auto, entry.Kind);
        Assert.Equal(DiaryEventKind.Meeting, entry.EventKind);
        Assert.Equal(1_000L, entry.GameSecond);
        Assert.Equal(Place(7, 2).CanonicalId, entry.Place.CanonicalId);
        Assert.Equal(new[] { "Ксения" }, entry.Participants.ToArray());
        Assert.Contains("npc", entry.Tags);
        Assert.Equal(DiaryEventSource.Npc, entry.Source);
        Assert.Equal(42UL, entry.SourceEventId);
        Assert.Equal("npc:42", entry.SourceNote);
        Assert.NotEqual(0UL, entry.Seed);
        Assert.Equal(result.Interest!.Score01, entry.Interest01, 9);
        Assert.False(string.IsNullOrWhiteSpace(entry.Title));
        Assert.False(string.IsNullOrWhiteSpace(entry.Text));
        Assert.Equal(1, state.Store.Count);
    }

    [Fact]
    public void Event_AllKindsProduceWritableEntries()
    {
        DiaryState state = NewState(verbosity: DiaryVerbosity.Gossipy, maxPerHour: 0);
        DiaryEventKind[] kinds = Enum.GetValues<DiaryEventKind>();
        int second = 100;
        foreach (DiaryEventKind kind in kinds)
        {
            DiaryEvent evt = DiaryEvent.Create(
                kind,
                second,
                Place(7, 2),
                sourceKey: "kind:" + (int)kind);
            DiaryWriteResult result = state.RecordEvent(evt);
            Assert.True(result.Written, $"Тип {kind} не записан: {result.Status}.");
            second += 1_000;
        }

        Assert.Equal(kinds.Length, state.Store.Count);
        Assert.Equal(kinds.Length, state.Markov.Count);
    }

    [Fact]
    public void Duplicate_WithinWindowIsSuppressed()
    {
        DiaryState state = NewState();
        DiaryEvent evt = DiaryEvent.Create(
            DiaryEventKind.RareFind,
            500,
            Place(7, 2),
            itemName: "Фолиант науки",
            sourceKey: "find:7");

        Assert.True(state.RecordEvent(evt).Written);
        DiaryWriteResult second = state.RecordEvent(evt with { Subject = "то же самое" });

        Assert.Equal(DiaryWriteStatus.Duplicate, second.Status);
        Assert.Null(second.Entry);
        Assert.Equal(1, state.Store.Count);
        Assert.Equal(1, state.Markov.Count);
        Assert.Equal(1L, state.Writer.WrittenTotal);
        Assert.Equal(1L, state.Writer.SuppressedTotal);
    }

    [Fact]
    public void Duplicate_BeyondDedupAndRepeatWindowsIsWrittenAgain()
    {
        DiaryState state = NewState(dedupSeconds: 60);
        DiaryEvent evt = DiaryEvent.Create(
            DiaryEventKind.ShipLoss,
            100,
            Place(7, 2),
            sourceKey: "loss:1");

        Assert.True(state.RecordEvent(evt).Written);
        DiaryWriteResult later = state.RecordEvent(evt with { GameSecond = 30_000 });

        Assert.Equal(DiaryWriteStatus.Written, later.Status);
        Assert.Equal(2, state.Store.Count);
    }

    [Fact]
    public void Cooldown_BlocksRepeatedKindUntilExpiry()
    {
        DiaryState state = NewState();
        Assert.True(state.RecordEvent(DiaryEvent.Create(
            DiaryEventKind.Danger,
            100,
            Place(7, 2),
            dangerLevel: 5,
            sourceKey: "danger:a")).Written);

        DiaryWriteResult blocked = state.RecordEvent(DiaryEvent.Create(
            DiaryEventKind.Danger,
            200,
            Place(7, 3),
            dangerLevel: 5,
            sourceKey: "danger:b"));
        Assert.Equal(DiaryWriteStatus.Cooldown, blocked.Status);
        Assert.Equal(1, state.Store.Count);

        DiaryWriteResult later = state.RecordEvent(DiaryEvent.Create(
            DiaryEventKind.Danger,
            900,
            Place(7, 3),
            dangerLevel: 5,
            sourceKey: "danger:c"));
        Assert.Equal(DiaryWriteStatus.Written, later.Status);
        Assert.Equal(2, state.Store.Count);
    }

    [Fact]
    public void RateLimit_BlocksEntriesAboveHourlyMaximum()
    {
        DiaryState state = NewState(maxPerHour: 3);
        DiaryEventKind[] kinds =
        {
            DiaryEventKind.WarDeclared,
            DiaryEventKind.PeaceSigned,
            DiaryEventKind.Alliance,
            DiaryEventKind.Betrayal,
        };

        for (int i = 0; i < 3; i++)
        {
            Assert.True(state.RecordEvent(DiaryEvent.Create(kinds[i], 10 + (i * 10), Place(7, 2), sourceKey: "rate:" + i)).Written);
        }

        DiaryWriteResult blocked = state.RecordEvent(DiaryEvent.Create(kinds[3], 50, Place(7, 2), sourceKey: "rate:3"));
        Assert.Equal(DiaryWriteStatus.RateLimited, blocked.Status);
        Assert.Equal(3, state.Store.Count);
    }

    [Fact]
    public void Disabled_WritesNothing()
    {
        DiaryState state = NewState(enabled: false);
        DiaryWriteResult result = state.RecordEvent(DiaryEvent.Create(DiaryEventKind.CrewDeath, 100, Place(7, 2), sourceKey: "death:1"));

        Assert.Equal(DiaryWriteStatus.Disabled, result.Status);
        Assert.Null(result.Entry);
        Assert.Equal(0, state.Store.Count);
        Assert.Equal(0, state.Markov.Count);
    }

    [Fact]
    public void BoringRepeatedTrade_IsSuppressedButStillObserved()
    {
        DiaryState state = NewState(verbosity: DiaryVerbosity.Quiet);
        for (int i = 0; i < 12; i++)
        {
            state.Markov.Observe(DiaryEventKind.Trade);
        }

        DiaryWriteResult result = state.RecordEvent(DiaryEvent.Create(
            DiaryEventKind.Trade,
            10_000,
            Place(7, 2),
            sourceKey: "trade:boring"));

        Assert.Equal(DiaryWriteStatus.NotInteresting, result.Status);
        Assert.Null(result.Entry);
        Assert.NotNull(result.Interest);
        Assert.True(result.Interest!.Score01 < 0.58, $"Оценка {result.Interest.Score01} не должна проходить порог.");
        Assert.Equal(0, state.Store.Count);
        Assert.Equal(13, state.Markov.Count);
        Assert.Equal(DiaryEventKind.Trade, state.Markov.LastKind);
    }

    [Fact]
    public void MajorAndDangerousEvents_BypassVerbosityThreshold()
    {
        DiaryState state = NewState(verbosity: DiaryVerbosity.Quiet);
        DiaryWriteResult death = state.RecordEvent(DiaryEvent.Create(
            DiaryEventKind.CrewDeath,
            100,
            Place(7, 2),
            sourceKey: "death:42"));
        DiaryWriteResult danger = state.RecordEvent(DiaryEvent.Create(
            DiaryEventKind.Danger,
            200,
            Place(7, 2),
            dangerLevel: 5,
            sourceKey: "danger:5"));

        Assert.True(death.Written);
        Assert.Equal(DiaryImportance.Historic, death.Entry!.Importance);
        Assert.True(danger.Written);
        Assert.Equal(DiaryImportance.Notable, danger.Entry!.Importance);
    }

    [Fact]
    public void Entry_PropagatesToneTagsAndSourceEventKind()
    {
        DiaryState state = NewState();
        state.Tone = DiaryTone.Pirate;
        DiaryWriteResult result = state.RecordEvent(DiaryEvent.Create(
            DiaryEventKind.Artifact,
            900,
            Place(7, 2),
            itemName: "Гравюра Архитектора",
            tags: new[] { "редкость" },
            source: DiaryEventSource.Exploration,
            sourceKey: "artifact:9"));

        Assert.True(result.Written);
        DiaryEntry entry = result.Entry!;
        Assert.Equal(DiaryTone.Pirate, entry.Tone);
        Assert.Equal(DiaryEventSource.Exploration, entry.Source);
        Assert.Equal(DiaryEventKind.Artifact, entry.EventKind);
        Assert.Contains("редкость", entry.Tags);
        Assert.Contains("артефакт", entry.Tags);
        Assert.Equal(DiaryImportance.Major, entry.Importance);
    }

    [Fact]
    public void Writer_ResetClearsCooldownsAndCounters()
    {
        DiaryState state = NewState();
        Assert.True(state.RecordEvent(DiaryEvent.Create(
            DiaryEventKind.Danger,
            100,
            Place(7, 2),
            dangerLevel: 5,
            sourceKey: "a")).Written);
        state.Writer.Reset();

        Assert.Equal(0L, state.Writer.WrittenTotal);
        Assert.Equal(0L, state.Writer.SuppressedTotal);
        Assert.True(state.RecordEvent(DiaryEvent.Create(
            DiaryEventKind.Danger,
            200,
            Place(7, 3),
            dangerLevel: 5,
            sourceKey: "b")).Written);
    }

    [Fact]
    public void Writer_RestoresCooldownFromSnapshot()
    {
        DiaryState state = NewState();
        Assert.True(state.RecordEvent(DiaryEvent.Create(DiaryEventKind.Meeting, 100, Place(7, 2), sourceKey: "a")).Written);
        IReadOnlyList<DiaryCooldown> cooldowns = state.Writer.CaptureCooldowns();
        Assert.Contains(cooldowns, c => c.Kind == DiaryEventKind.Meeting && c.LastSecond == 100);

        var writer = new DiaryAutoWriter(new DiaryAutoWriterConfig { MaxEntriesPerHour = 0 });
        writer.RestoreCooldowns(cooldowns);
        DiaryWriteResult result = writer.TryWrite(
            DiaryEvent.Create(DiaryEventKind.Meeting, 200, Place(7, 2), sourceKey: "b"),
            state.Store,
            state.Markov,
            state.Interest,
            state.Narrator,
            DiaryTone.DryLog,
            WorldSeed);

        Assert.Equal(DiaryWriteStatus.Cooldown, result.Status);
    }

    [Fact]
    public void InvalidEvent_ReturnsInvalidWithoutThrowing()
    {
        DiaryState state = NewState();
        DiaryWriteResult result = state.RecordEvent(new DiaryEvent
        {
            Kind = (DiaryEventKind)99,
            GameSecond = 1,
            Place = Place(7, 2),
        });

        Assert.Equal(DiaryWriteStatus.Invalid, result.Status);
        Assert.Equal(0, state.Store.Count);
    }

    private static DiaryState NewState(
        DiaryVerbosity verbosity = DiaryVerbosity.Normal,
        int maxPerHour = 6,
        long dedupSeconds = 21_600L,
        bool enabled = true)
        => new(
            WorldSeed,
            new DiaryAutoWriterConfig
            {
                Enabled = enabled,
                Verbosity = verbosity,
                MaxEntriesPerHour = maxPerHour,
                DedupWindowSeconds = dedupSeconds,
            });

    private static DiaryPlace Place(int system, int planet)
        => new(1, 3, system, planet, -1, systemName: "Sol", planetName: "Земля");
}