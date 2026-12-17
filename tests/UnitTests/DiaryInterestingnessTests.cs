using System;
using System.Collections.Generic;
using DarkSpace.Core.Diary;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты марковской цепи и модели интересности: новизна, контраст, связи и пороги.</summary>
public sealed class DiaryInterestingnessTests
{
    private const ulong WorldSeed = 90210UL;

    [Fact]
    public void Score_ReturnsNormalizedComponents()
    {
        var model = new DiaryMarkovModel();
        var store = new DiaryStore();
        var interest = new DiaryInterestingnessModel();

        foreach (DiaryEventKind kind in Enum.GetValues<DiaryEventKind>())
        {
            DiaryInterest score = interest.Score(
                DiaryEvent.Create(kind, 100, Place(), sourceKey: "k:" + (int)kind),
                store,
                model,
                WorldSeed);
            Assert.InRange(score.Score01, 0.0, 1.0);
            Assert.InRange(score.Novelty01, 0.0, 1.0);
            Assert.InRange(score.Contrast01, 0.0, 1.0);
            Assert.InRange(score.Emotional01, 0.0, 1.0);
            Assert.InRange(score.Link01, 0.0, 1.0);
            Assert.False(score.IsRepeat);
            model.Observe(kind);
        }
    }

    [Fact]
    public void FirstEvent_IsHighlyNovel()
    {
        var interest = new DiaryInterestingnessModel();
        DiaryInterest score = interest.Score(
            DiaryEvent.Create(DiaryEventKind.Meeting, 10, Place(), sourceKey: "first"),
            new DiaryStore(),
            new DiaryMarkovModel(),
            WorldSeed);

        Assert.True(score.ModelEmpty);
        Assert.True(score.Novelty01 > 0.9, $"Новизна первого события {score.Novelty01} слишком мала.");
    }

    [Fact]
    public void RepeatedKind_LowersScoreVersusFreshHistory()
    {
        var interest = new DiaryInterestingnessModel();
        DiaryEvent evt = DiaryEvent.Create(DiaryEventKind.Trade, 1_000, Place(), sourceKey: "trade");
        DiaryInterest fresh = interest.Score(evt, new DiaryStore(), new DiaryMarkovModel(), WorldSeed);

        var busy = new DiaryMarkovModel();
        for (int i = 0; i < 10; i++)
        {
            busy.Observe(DiaryEventKind.Trade);
        }

        DiaryInterest repeated = interest.Score(evt, new DiaryStore(), busy, WorldSeed);
        Assert.True(fresh.Score01 > repeated.Score01, $"Свежая {fresh.Score01} должна быть выше повторной {repeated.Score01}.");
    }

    [Fact]
    public void UnseenKind_ScoresHigherThanCommonKind()
    {
        var interest = new DiaryInterestingnessModel();
        var model = new DiaryMarkovModel();
        for (int i = 0; i < 10; i++)
        {
            model.Observe(DiaryEventKind.Trade);
        }

        DiaryInterest common = interest.Score(
            DiaryEvent.Create(DiaryEventKind.Trade, 100, Place(), sourceKey: "t"),
            new DiaryStore(),
            model,
            WorldSeed);
        DiaryInterest unseen = interest.Score(
            DiaryEvent.Create(DiaryEventKind.Meeting, 100, Place(), sourceKey: "m"),
            new DiaryStore(),
            model,
            WorldSeed);

        Assert.True(unseen.Score01 > common.Score01);
        Assert.True(unseen.Novelty01 > common.Novelty01);
    }

    [Fact]
    public void Contrast_IsHigherForRareKindThanForTheMostLikelyNext()
    {
        var interest = new DiaryInterestingnessModel();
        var model = new DiaryMarkovModel();
        for (int i = 0; i < 10; i++)
        {
            model.Observe(DiaryEventKind.Trade);
        }

        DiaryInterest common = interest.Score(
            DiaryEvent.Create(DiaryEventKind.Trade, 100, Place(), sourceKey: "t"),
            new DiaryStore(),
            model,
            WorldSeed);
        DiaryInterest rare = interest.Score(
            DiaryEvent.Create(DiaryEventKind.Meeting, 100, Place(), sourceKey: "m"),
            new DiaryStore(),
            model,
            WorldSeed);

        Assert.True(rare.Contrast01 > common.Contrast01);
        Assert.True(common.Contrast01 < 0.05);
    }

    [Fact]
    public void Markov_OrderTwoUsesLongerContextThanOrderOne()
    {
        DiaryEventKind[] history =
        {
            DiaryEventKind.Meeting,
            DiaryEventKind.Trade,
            DiaryEventKind.Trade,
        };

        var first = new DiaryMarkovModel(1);
        var second = new DiaryMarkovModel(2);
        first.Restore(history);
        second.Restore(history);

        Assert.True(
            second.SurpriseBits(DiaryEventKind.Trade) > first.SurpriseBits(DiaryEventKind.Trade),
            "Порядок 2 должен считать редкий переход неожиданнее, когда пара контекста не встречалась.");
    }

    [Fact]
    public void Score_IsDeterministicForIdenticalInputs()
    {
        DiaryEvent evt = DiaryEvent.Create(DiaryEventKind.Artifact, 777, Place(), itemName: "Гравюра", sourceKey: "artifact:1");
        var interest = new DiaryInterestingnessModel();
        var model = new DiaryMarkovModel();
        model.Observe(DiaryEventKind.Trade);

        DiaryInterest first = interest.Score(evt, new DiaryStore(), model, WorldSeed);
        DiaryInterest second = interest.Score(evt, new DiaryStore(), model, WorldSeed);

        Assert.Equal(first.Score01, second.Score01, 12);
        Assert.Equal(first.Novelty01, second.Novelty01, 12);
        Assert.Equal(first.Emotional01, second.Emotional01, 12);
    }

    [Fact]
    public void Seed_JitterChangesScoreSlightly()
    {
        DiaryEvent evt = DiaryEvent.Create(DiaryEventKind.RareFind, 200, Place(), sourceKey: "find:1");
        var interest = new DiaryInterestingnessModel();
        double min = double.MaxValue;
        double max = double.MinValue;
        for (ulong seed = 1; seed <= 8; seed++)
        {
            DiaryInterest score = interest.Score(evt, new DiaryStore(), new DiaryMarkovModel(), seed);
            min = Math.Min(min, score.Score01);
            max = Math.Max(max, score.Score01);
        }

        Assert.True(max - min > 0.0, "Шум от сида должен различать миры.");
        Assert.True(max - min <= 0.061, $"Разброс от шума {max - min} превышает допустимый.");
    }

    [Fact]
    public void RepeatFingerprint_ReturnsZeroScoreAndFlag()
    {
        DiaryEvent evt = DiaryEvent.Create(DiaryEventKind.FunnyIncident, 1_000, Place(), sourceKey: "funny:1");
        var store = new DiaryStore();
        ulong fingerprint = evt.Fingerprint(WorldSeed);
        store.Add(DiaryEntry.CreateManual(1, "Запись", "Текст", 1_000, place: Place()) with
        {
            Kind = DiaryEntryKind.Auto,
            EventKind = DiaryEventKind.FunnyIncident,
            Fingerprint = fingerprint,
        });

        DiaryInterest score = new DiaryInterestingnessModel().Score(evt, store, new DiaryMarkovModel(), WorldSeed);
        Assert.True(score.IsRepeat);
        Assert.Equal(0.0, score.Score01);
    }

    [Fact]
    public void ParticipantsAndPlace_RaiseLinkScore()
    {
        var store = new DiaryStore();
        store.Add(DiaryEntry.CreateManual(
            1,
            "Встреча",
            "Текст",
            100,
            place: Place(),
            participants: new[] { "Ксения" }) with { EventKind = DiaryEventKind.Meeting });

        var interest = new DiaryInterestingnessModel();
        var model = new DiaryMarkovModel();
        DiaryInterest linked = interest.Score(
            DiaryEvent.Create(DiaryEventKind.Meeting, 200, Place(), participants: new[] { "Ксения" }, sourceKey: "m1"),
            store,
            model,
            WorldSeed);
        DiaryInterest unlinked = interest.Score(
            DiaryEvent.Create(DiaryEventKind.Meeting, 200, Place(9), sourceKey: "m2"),
            store,
            model,
            WorldSeed);

        Assert.True(linked.Link01 > unlinked.Link01);
        Assert.True(linked.Link01 > 0.0);
    }

    [Fact]
    public void VerbosityThresholds_ChangeDecisionForMidScoreEvent()
    {
        var config = new DiaryInterestingnessConfig
        {
            ThresholdQuiet = 0.8,
            ThresholdNormal = 0.5,
            ThresholdGossipy = 0.05,
        };
        var interest = new DiaryInterestingnessModel(config);
        var model = new DiaryMarkovModel();
        for (int i = 0; i < 10; i++)
        {
            model.Observe(DiaryEventKind.Trade);
        }

        DiaryEvent evt = DiaryEvent.Create(DiaryEventKind.Trade, 10_000, Place(), sourceKey: "trade:mid");
        DiaryInterest score = interest.Score(evt, new DiaryStore(), model, WorldSeed);
        Assert.InRange(score.Score01, 0.05, 0.5);

        Assert.False(interest.IsInteresting(score, DiaryVerbosity.Quiet, evt));
        Assert.False(interest.IsInteresting(score, DiaryVerbosity.Normal, evt));
        Assert.True(interest.IsInteresting(score, DiaryVerbosity.Gossipy, evt));
    }

    [Fact]
    public void Markov_ProbabilitiesSumToOne()
    {
        var model = new DiaryMarkovModel();
        model.Restore(new[]
        {
            DiaryEventKind.Meeting,
            DiaryEventKind.Trade,
            DiaryEventKind.Trade,
            DiaryEventKind.Artifact,
        });

        double sum = 0.0;
        foreach (DiaryEventKind kind in Enum.GetValues<DiaryEventKind>())
        {
            sum += model.TransitionProbability(kind);
        }

        Assert.Equal(1.0, sum, 9);
    }

    [Fact]
    public void Markov_ClampsOrderAndLimitsHistory()
    {
        Assert.Equal(1, new DiaryMarkovModel(0).Order);
        Assert.Equal(2, new DiaryMarkovModel(9).Order);

        var model = new DiaryMarkovModel();
        for (int i = 0; i < 100; i++)
        {
            model.Observe(DiaryEventKind.Trade);
        }

        Assert.Equal(DiaryMarkovModel.MaxHistory, model.Count);
        Assert.Equal(DiaryEventKind.Trade, model.LastKind);

        model.Restore(new[] { (DiaryEventKind)99, DiaryEventKind.Meeting });
        Assert.Equal(1, model.Count);
        Assert.Equal(DiaryEventKind.Meeting, model.LastKind);
    }

    [Fact]
    public void Markov_MostLikelyNextFollowsContext()
    {
        var model = new DiaryMarkovModel();
        model.Restore(new[]
        {
            DiaryEventKind.Meeting,
            DiaryEventKind.Trade,
            DiaryEventKind.Meeting,
            DiaryEventKind.Trade,
            DiaryEventKind.Meeting,
            DiaryEventKind.Trade,
        });

        Assert.Equal(DiaryEventKind.Meeting, model.MostLikelyNext());
        Assert.True(model.MostLikelyProbability() > model.TransitionProbability(DiaryEventKind.Trade));
    }

    [Fact]
    public void EventTimingAndDangerAffectEmotionalWeight()
    {
        var interest = new DiaryInterestingnessModel();
        DiaryInterest calm = interest.Score(
            DiaryEvent.Create(DiaryEventKind.Trade, 10, Place(), sourceKey: "calm"),
            new DiaryStore(),
            new DiaryMarkovModel(),
            WorldSeed);
        DiaryInterest grim = interest.Score(
            DiaryEvent.Create(DiaryEventKind.CrewDeath, 10, Place(), dangerLevel: 5, outcome: DiaryEventOutcome.Bad, sourceKey: "grim"),
            new DiaryStore(),
            new DiaryMarkovModel(),
            WorldSeed);

        Assert.True(grim.Emotional01 > calm.Emotional01);
    }

    private static DiaryPlace Place(int system = 7)
        => new(1, 3, system, 2, -1, systemName: "Sol", planetName: "Земля");
}