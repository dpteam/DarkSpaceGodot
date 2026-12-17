using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.PhysicsTheory;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Каталог лабораторий, детерминированная оценка, награды и состояние сессий.</summary>
public sealed class PhysicsTheoryLabTests
{
    [Fact]
    public void Labs_CatalogIsValidAndUnique()
    {
        Assert.Equal(6, TheoryLabCatalog.Count);
        Assert.Equal(TheoryLabCatalog.Count, TheoryLabCatalog.All.Count);
        Assert.Equal(TheoryLabCatalog.Count, TheoryLabCatalog.ById.Count);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (TheoryLabActivity activity in TheoryLabCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(activity.Id));
            Assert.False(string.IsNullOrWhiteSpace(activity.Name));
            Assert.False(string.IsNullOrWhiteSpace(activity.Description));
            Assert.False(string.IsNullOrWhiteSpace(activity.PlainExplanation));
            Assert.True(ids.Add(activity.Id), $"Дублирующийся id лаборатории: {activity.Id}");
            Assert.True(Enum.IsDefined(typeof(TheoryLabKind), activity.Kind));
            Assert.InRange(activity.Difficulty, 1, 5);
            Assert.InRange(activity.PhaseCount, 1, 8);
            Assert.InRange(activity.Tolerance, 0.0001, 1.0);
            Assert.True(activity.DurationGameSeconds > 0.0 && double.IsFinite(activity.DurationGameSeconds));
            Assert.InRange(activity.MinimumGrade, 1, TheoryLabScoring.MaximumGrade);
            Assert.InRange(activity.FailureChance, 0.0, 1.0);
            Assert.True(activity.RelatedTheoryIds.Count >= 1);
            Assert.True(activity.Hints.Count >= 1);
            Assert.True(activity.FailureNotes.Count >= 1);

            foreach (string theoryId in activity.RelatedTheoryIds)
            {
                Assert.NotNull(TheoryCatalog.Find(theoryId));
            }

            TheoryLabReward reward = activity.Reward;
            Assert.True(reward.Credits >= 0.0 && double.IsFinite(reward.Credits));
            Assert.True(reward.DataPoints >= 0.0 && double.IsFinite(reward.DataPoints));
            Assert.True(reward.Artifacts >= 0);
            Assert.True(reward.UnderstandingGain >= 0);
            foreach (string blueprint in reward.Blueprints)
            {
                Assert.NotNull(TheoryTree.Find(blueprint));
            }

            TheoryLabPenalty penalty = activity.Penalty;
            Assert.True(penalty.CreditsLoss >= 0.0 && double.IsFinite(penalty.CreditsLoss));
            Assert.True(penalty.DataLoss >= 0.0 && double.IsFinite(penalty.DataLoss));
            Assert.True(penalty.UnderstandingLoss >= 0);
            Assert.True(Enum.IsDefined(typeof(TheoryRiskLevel), penalty.Severity));
        }
    }

    [Fact]
    public void Labs_AllKindsAreRepresentedExactlyOnce()
    {
        TheoryLabKind[] kinds = TheoryLabCatalog.All.Select(activity => activity.Kind).ToArray();
        Assert.Equal(kinds.Length, kinds.Distinct().Count());
        foreach (TheoryLabKind kind in Enum.GetValues<TheoryLabKind>())
        {
            Assert.Contains(kind, kinds);
        }
    }

    [Fact]
    public void Labs_LookupAndTheoryFilterBehave()
    {
        TheoryLabActivity resonator = TheoryLabCatalog.Get(TheoryLabCatalog.StringResonatorLabId);
        Assert.Same(resonator, TheoryLabCatalog.Find(TheoryLabCatalog.StringResonatorLabId));
        Assert.True(TheoryLabCatalog.TryGet(TheoryLabCatalog.E8CalibrationLabId, out TheoryLabActivity? e8));
        Assert.NotNull(e8);
        Assert.Equal(TheoryLabKind.E8Calibration, e8!.Kind);
        Assert.Null(TheoryLabCatalog.Find("no-such-lab"));
        Assert.False(TheoryLabCatalog.TryGet("no-such-lab", out TheoryLabActivity? missing));
        Assert.Null(missing);
        Assert.Throws<KeyNotFoundException>(() => TheoryLabCatalog.Get("no-such-lab"));
        Assert.Throws<ArgumentNullException>(() => TheoryLabCatalog.Get(null!));
        Assert.Throws<ArgumentNullException>(() => TheoryLabCatalog.Find(null!));
        Assert.Throws<ArgumentNullException>(() => TheoryLabCatalog.TryGet(null!, out _));

        IReadOnlyList<TheoryLabActivity> e8Labs = TheoryLabCatalog.ForTheory(TheoryCatalog.E8LieGroupId);
        Assert.Contains(e8Labs, activity => activity.Kind == TheoryLabKind.E8Calibration);
        Assert.Empty(TheoryLabCatalog.ForTheory("no-such-theory"));
        Assert.Throws<ArgumentNullException>(() => TheoryLabCatalog.ForTheory(null!));
    }

    [Fact]
    public void Labs_GradeMappingIsMonotonicAndClamped()
    {
        Assert.Equal(0, TheoryLabScoring.GradeFor(-1.0));
        Assert.Equal(0, TheoryLabScoring.GradeFor(0.0));
        Assert.Equal(0, TheoryLabScoring.GradeFor(0.19));
        Assert.Equal(1, TheoryLabScoring.GradeFor(0.2));
        Assert.Equal(2, TheoryLabScoring.GradeFor(0.5));
        Assert.Equal(4, TheoryLabScoring.GradeFor(0.99));
        Assert.Equal(5, TheoryLabScoring.GradeFor(1.0));
        Assert.Equal(5, TheoryLabScoring.GradeFor(2.0));
        Assert.Equal(0, TheoryLabScoring.GradeFor(double.NaN));
        Assert.Equal(0.0, TheoryLabScoring.ClampPerformance(double.PositiveInfinity));
        Assert.Equal(1.0, TheoryLabScoring.ClampPerformance(1.5));
    }

    [Fact]
    public void Labs_EvaluateBelowMinimumFailsWithoutReward()
    {
        TheoryLabActivity activity = TheoryLabCatalog.Get(TheoryLabCatalog.E8CalibrationLabId);
        TheoryLabOutcome outcome = TheoryLabScoring.Evaluate(activity, 0.6, attemptIndex: 1);
        Assert.False(outcome.Success);
        Assert.Equal(3, outcome.Grade);
        Assert.Equal(0.0, outcome.CreditsEarned);
        Assert.Equal(0.0, outcome.DataEarned);
        Assert.Equal(0, outcome.ArtifactsEarned);
        Assert.Equal(0, outcome.UnderstandingGain);
        Assert.Empty(outcome.EarnedBlueprints);
    }

    [Fact]
    public void Labs_EvaluateAtMinimumGivesPartialReward()
    {
        TheoryLabActivity activity = TheoryLabCatalog.Get(TheoryLabCatalog.StringResonatorLabId);
        TheoryLabOutcome outcome = TheoryLabScoring.Evaluate(activity, 0.6, attemptIndex: 0);
        Assert.True(outcome.Success);
        Assert.Equal(3, outcome.Grade);
        Assert.Equal(133.33, outcome.CreditsEarned);
        Assert.Equal(20.0, outcome.DataEarned);
        Assert.Equal(1, outcome.UnderstandingGain);
        Assert.Equal(0, outcome.ArtifactsEarned);
        Assert.Empty(outcome.EarnedBlueprints);
    }

    [Fact]
    public void Labs_EvaluateAtMaximumGivesFullRewardAndBlueprints()
    {
        TheoryLabActivity activity = TheoryLabCatalog.Get(TheoryLabCatalog.StringResonatorLabId);
        TheoryLabOutcome outcome = TheoryLabScoring.Evaluate(activity, 1.0, attemptIndex: 0);
        Assert.True(outcome.Success);
        Assert.Equal(TheoryLabScoring.MaximumGrade, outcome.Grade);
        Assert.Equal(activity.Reward.Credits, outcome.CreditsEarned);
        Assert.Equal(activity.Reward.DataPoints, outcome.DataEarned);
        Assert.Equal(activity.Reward.Artifacts, outcome.ArtifactsEarned);
        Assert.Equal(activity.Reward.UnderstandingGain, outcome.UnderstandingGain);
        Assert.Equal(activity.Reward.Blueprints, outcome.EarnedBlueprints);
    }

    [Fact]
    public void Labs_RewardsAreMonotonic()
    {
        TheoryLabActivity activity = TheoryLabCatalog.Get(TheoryLabCatalog.StringResonatorLabId);
        TheoryLabOutcome low = TheoryLabScoring.Evaluate(activity, 0.6, attemptIndex: 0);
        TheoryLabOutcome middle = TheoryLabScoring.Evaluate(activity, 0.8, attemptIndex: 0);
        TheoryLabOutcome high = TheoryLabScoring.Evaluate(activity, 1.0, attemptIndex: 0);
        Assert.True(low.CreditsEarned <= middle.CreditsEarned);
        Assert.True(middle.CreditsEarned <= high.CreditsEarned);
        Assert.True(low.DataEarned <= middle.DataEarned);
        Assert.True(middle.DataEarned <= high.DataEarned);
        Assert.True(middle.Grade <= high.Grade);
    }

    [Fact]
    public void Labs_EvaluateIsDeterministic()
    {
        TheoryLabActivity activity = TheoryLabCatalog.Get(TheoryLabCatalog.BraneTuningLabId);
        TheoryLabOutcome first = TheoryLabScoring.Evaluate(activity, 0.75, attemptIndex: 4);
        TheoryLabOutcome second = TheoryLabScoring.Evaluate(activity, 0.75, attemptIndex: 4);
        Assert.Equal(first.Success, second.Success);
        Assert.Equal(first.Grade, second.Grade);
        Assert.Equal(first.Performance, second.Performance);
        Assert.Equal(first.CreditsEarned, second.CreditsEarned);
        Assert.Equal(first.DataEarned, second.DataEarned);
        Assert.Equal(first.AccidentTriggered, second.AccidentTriggered);
        Assert.Equal(first.Risk, second.Risk);
    }

    [Fact]
    public void Labs_AccidentAndPenaltyAreDeterministicAndBounded()
    {
        TheoryLabActivity activity = TheoryLabCatalog.Get(TheoryLabCatalog.StringResonatorLabId);
        TheoryLabActivity forced = activity with { FailureChance = 1.0 };
        TheoryLabOutcome accident = TheoryLabScoring.Evaluate(forced, 0.0, attemptIndex: 7);
        Assert.False(accident.Success);
        Assert.True(accident.AccidentTriggered);
        Assert.NotNull(accident.Penalty);
        Assert.Equal(activity.Penalty.Severity, accident.Risk);

        TheoryLabActivity safe = activity with { FailureChance = 0.0 };
        TheoryLabOutcome noAccident = TheoryLabScoring.Evaluate(safe, 0.0, attemptIndex: 7);
        Assert.False(noAccident.Success);
        Assert.False(noAccident.AccidentTriggered);
        Assert.Null(noAccident.Penalty);
        Assert.Equal(TheoryRiskLevel.None, noAccident.Risk);
    }

    [Fact]
    public void Labs_StateStartsAndCompletesSession()
    {
        var state = new PhysicsTheoryState();
        Assert.True(state.StartLab(TheoryLabCatalog.StringResonatorLabId, 100.0, attemptIndex: 2));
        Assert.False(state.StartLab(TheoryLabCatalog.StringResonatorLabId, 101.0));
        Assert.False(state.StartLab("no-such-lab", 100.0));
        Assert.NotNull(state.ActiveLab);
        Assert.True(state.SetPerformance(0.6));
        Assert.True(state.SetPerformance(double.NaN));
        Assert.Equal(0.0, state.ActiveLab!.Performance);
        Assert.True(state.SetPerformance(0.6));

        TheoryLabOutcome? outcome = state.CompleteLab();
        Assert.NotNull(outcome);
        Assert.True(outcome!.Success);
        Assert.Equal(3, outcome.Grade);
        Assert.Null(state.ActiveLab);
        Assert.Null(state.CompleteLab());
        Assert.Equal(3, state.BestGrade(TheoryLabCatalog.StringResonatorLabId));
        TheoryLabRecord? record = state.GetLabRecord(TheoryLabCatalog.StringResonatorLabId);
        Assert.NotNull(record);
        Assert.Equal(1, record!.Attempts);
        Assert.True(record.LastSuccess);
        Assert.Equal(1, state.Progress.UnderstandingOf(TheoryCatalog.StringTheoryId));
        Assert.Throws<ArgumentNullException>(() => state.StartLab(null!, 0.0));
        Assert.Throws<ArgumentNullException>(() => state.GetLabRecord(null!));
    }

    [Fact]
    public void Labs_StateAdvancesPhasesByGameTime()
    {
        var state = new PhysicsTheoryState();
        TheoryLabActivity activity = TheoryLabCatalog.Get(TheoryLabCatalog.CalabiYauLabId);
        Assert.True(state.StartLab(activity.Id, 10.0));
        Assert.False(state.AdvanceActiveLab(0.0));
        Assert.False(state.AdvanceActiveLab(-5.0));
        Assert.False(state.AdvanceActiveLab(double.NaN));

        double half = activity.DurationGameSeconds * 0.5;
        Assert.True(state.AdvanceActiveLab(half));
        Assert.Equal(2, state.ActiveLab!.PhaseIndex);
        Assert.Equal(half, state.ActiveLab.ElapsedGameSeconds);
        Assert.Equal(10.0, state.ActiveLab.StartedGameSeconds);

        Assert.True(state.AdvanceActiveLab(activity.DurationGameSeconds * 4.0));
        Assert.Equal(activity.PhaseCount - 1, state.ActiveLab!.PhaseIndex);
    }

    [Fact]
    public void Labs_StateCancelsAndTracksBestGrade()
    {
        var state = new PhysicsTheoryState();
        Assert.True(state.StartLab(TheoryLabCatalog.E8CalibrationLabId, 0.0));
        Assert.True(state.CancelLab());
        Assert.False(state.CancelLab());
        Assert.Null(state.ActiveLab);
        Assert.Null(state.CompleteLab());
        Assert.Equal(0, state.BestGrade(TheoryLabCatalog.E8CalibrationLabId));

        Assert.True(state.StartLab(TheoryLabCatalog.E8CalibrationLabId, 0.0));
        Assert.True(state.SetPerformance(1.0));
        TheoryLabOutcome? first = state.CompleteLab();
        Assert.NotNull(first);
        Assert.True(first!.Success);
        Assert.Equal(5, first.Grade);

        Assert.True(state.StartLab(TheoryLabCatalog.E8CalibrationLabId, 100.0));
        Assert.True(state.SetPerformance(0.8));
        TheoryLabOutcome? second = state.CompleteLab();
        Assert.NotNull(second);
        Assert.Equal(4, second!.Grade);

        TheoryLabRecord record = state.GetLabRecord(TheoryLabCatalog.E8CalibrationLabId)!;
        Assert.Equal(5, record.BestGrade);
        Assert.Equal(2, record.Attempts);
        Assert.Equal(1.0, record.BestPerformance);
        Assert.True(record.LastSuccess);
    }

    [Fact]
    public void Labs_StateSequenceIsDeterministic()
    {
        PhysicsTheoryState Run()
        {
            var state = new PhysicsTheoryState();
            state.StartLab(TheoryLabCatalog.HolographicProjectionLabId, 5.0, attemptIndex: 3);
            state.AdvanceActiveLab(400.0);
            state.SetPerformance(0.8);
            state.CompleteLab();
            return state;
        }

        PhysicsTheoryState first = Run();
        PhysicsTheoryState second = Run();
        TheoryLabRecord firstRecord = first.GetLabRecord(TheoryLabCatalog.HolographicProjectionLabId)!;
        TheoryLabRecord secondRecord = second.GetLabRecord(TheoryLabCatalog.HolographicProjectionLabId)!;
        Assert.Equal(firstRecord, secondRecord);
        Assert.Equal(first.Progress.Understanding, second.Progress.Understanding);
        Assert.Equal(first.BestGrade(TheoryLabCatalog.HolographicProjectionLabId), second.BestGrade(TheoryLabCatalog.HolographicProjectionLabId));
    }

    [Fact]
    public void Labs_UnderstandingIsAppliedToFirstRelatedTheory()
    {
        TheoryLabActivity activity = TheoryLabCatalog.Get(TheoryLabCatalog.SupersymmetricPairsLabId);
        var progress = new TheoryProgress();
        TheoryLabOutcome outcome = TheoryLabScoring.Evaluate(activity, 1.0, attemptIndex: 0);
        int level = TheoryLabScoring.ApplyUnderstanding(activity, outcome, progress);
        Assert.Equal(1, level);
        Assert.Equal(1, progress.UnderstandingOf(activity.RelatedTheoryIds[0]));

        TheoryLabOutcome none = TheoryLabScoring.Evaluate(activity, 0.0, attemptIndex: 0);
        Assert.Equal(0, TheoryLabScoring.ApplyUnderstanding(activity, none, progress));
    }

    [Fact]
    public void Labs_NullArgumentsAreRejected()
    {
        TheoryLabActivity activity = TheoryLabCatalog.Get(TheoryLabCatalog.StringResonatorLabId);
        Assert.Throws<ArgumentNullException>(() => TheoryLabScoring.Evaluate(null!, 0.5));
        TheoryLabOutcome outcome = TheoryLabScoring.Evaluate(activity, 1.0);
        Assert.Throws<ArgumentNullException>(() => TheoryLabScoring.ApplyUnderstanding(null!, outcome, new TheoryProgress()));
        Assert.Throws<ArgumentNullException>(() => TheoryLabScoring.ApplyUnderstanding(activity, null!, new TheoryProgress()));
        Assert.Throws<ArgumentNullException>(() => TheoryLabScoring.ApplyUnderstanding(activity, outcome, null!));
    }
}