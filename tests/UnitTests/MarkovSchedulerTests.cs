using System;
using System.Collections.Generic;
using DarkSpace.Core.MarkovReasoning;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты планировщика разговоров: пары, лимиты, приоритеты, кулдауны и места.</summary>
public sealed class MarkovSchedulerTests
{
    private static ConversationCandidate Candidate(
        ulong id,
        SpeechPlaceKind place = SpeechPlaceKind.StationHub,
        int drive = 600,
        int urgency = 0,
        bool available = true,
        long lastTalk = -1L)
        => new()
        {
            NpcId = id,
            Place = place,
            SocialDrive = drive,
            Urgency = urgency,
            Available = available,
            LastTalkSecond = lastTalk,
        };

    [Fact]
    public void Plan_IsDeterministicAndRespectsLimits()
    {
        var config = new ConversationSchedulerConfig
        {
            MaxPerTick = 2,
            MaxPerPlace = 1,
            CooldownSeconds = 0,
        };
        var candidates = new List<ConversationCandidate>();
        for (ulong id = 1; id <= 6; id++)
        {
            candidates.Add(Candidate(id));
        }

        var first = new ConversationScheduler(config);
        var second = new ConversationScheduler(config);
        IReadOnlyList<ScheduledConversation> left = first.Plan(1000, candidates);
        IReadOnlyList<ScheduledConversation> right = second.Plan(1000, candidates);
        Assert.Single(left);
        Assert.Single(right);
        Assert.Equal(left[0].Seed, right[0].Seed);
        Assert.Equal(left[0].StartSecond, right[0].StartSecond);
        Assert.Equal(left[0].ParticipantIds, right[0].ParticipantIds);
        Assert.Equal(2, left[0].ParticipantIds.Count);
        Assert.InRange(left[0].DurationSeconds, 10, 30);
    }

    [Fact]
    public void Plan_PrioritizesUrgentCandidates()
    {
        var config = new ConversationSchedulerConfig
        {
            MaxPerTick = 1,
            MaxPerPlace = 1,
            CooldownSeconds = 0,
        };
        var scheduler = new ConversationScheduler(config);
        var candidates = new List<ConversationCandidate>
        {
            Candidate(1UL, drive: 300, urgency: 0),
            Candidate(2UL, drive: 900, urgency: 800),
            Candidate(3UL, drive: 300, urgency: 0),
            Candidate(4UL, drive: 900, urgency: 800),
        };
        IReadOnlyList<ScheduledConversation> plan = scheduler.Plan(2000, candidates);
        ScheduledConversation conversation = Assert.Single(plan);
        Assert.Contains(2UL, conversation.ParticipantIds);
        Assert.Contains(4UL, conversation.ParticipantIds);
        Assert.True(conversation.Priority > 0);
    }

    [Fact]
    public void Plan_RespectsCooldownAfterCompletion()
    {
        var config = new ConversationSchedulerConfig
        {
            MaxPerTick = 4,
            MaxPerPlace = 4,
            CooldownSeconds = 100,
            MaxStartDelaySeconds = 0,
        };
        var scheduler = new ConversationScheduler(config);
        var candidates = new List<ConversationCandidate> { Candidate(1UL), Candidate(2UL) };
        ScheduledConversation conversation = Assert.Single(scheduler.Plan(1000, candidates));
        scheduler.RecordCompleted(conversation, 1000);
        Assert.False(scheduler.IsReady(1UL, 1001));
        Assert.Empty(scheduler.Plan(1050, candidates));
        Assert.True(scheduler.IsReady(1UL, 1200));
        Assert.Single(scheduler.Plan(1200, candidates));
        Assert.Equal(1L, scheduler.State.TotalScheduled);
    }

    [Fact]
    public void Plan_RequiresSamePlaceAndSkipsBusyNpcs()
    {
        var config = new ConversationSchedulerConfig
        {
            MaxPerTick = 4,
            MaxPerPlace = 4,
            CooldownSeconds = 0,
            RequireSamePlace = true,
        };
        var scheduler = new ConversationScheduler(config);
        var differentPlaces = new List<ConversationCandidate>
        {
            Candidate(1UL, SpeechPlaceKind.Bar),
            Candidate(2UL, SpeechPlaceKind.Market),
        };
        Assert.Empty(scheduler.Plan(3000, differentPlaces));

        var busy = new List<ConversationCandidate>
        {
            Candidate(3UL, available: false),
            Candidate(4UL),
        };
        Assert.Empty(scheduler.Plan(3000, busy));

        var ready = new List<ConversationCandidate>
        {
            Candidate(5UL, drive: 700),
            Candidate(6UL, drive: 650),
        };
        ScheduledConversation conversation = Assert.Single(scheduler.Plan(3000, ready));
        Assert.Equal(SpeechPlaceKind.StationHub, conversation.Place);
        Assert.Equal(ConversationTopic.SmallTalk, conversation.Topic);
    }
}