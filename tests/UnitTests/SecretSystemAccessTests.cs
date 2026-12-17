using System;
using DarkSpace.Core.Secrets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Условия входа в секретные системы: слухи, координаты, квест, предмет, ранг, читерский флаг,
/// одноразовость, исчезновение и кулдаун.
/// </summary>
public sealed class SecretSystemAccessTests
{
    private const ulong WorldSeed = 197_457_255UL;

    [Fact]
    public void Evaluate_NullDefinition_IsInvalidRequest()
    {
        SecretAccessDecision decision = SecretAccessEvaluator.Evaluate(null, null, null, 0L);
        Assert.False(decision.Granted);
        Assert.Equal(SecretAccessRefusal.InvalidRequest, decision.Refusal);
        Assert.False(string.IsNullOrWhiteSpace(decision.Reason));
    }

    [Fact]
    public void Evaluate_SolarWithoutCoordinates_Denies()
    {
        var state = new SecretAccessState("solar-system");
        state.RecordRumor();
        state.RecordRumor();
        state.RecordRumor();

        SecretAccessDecision decision = SecretAccessEvaluator.Evaluate(
            SecretSystemCatalog.SolarSystem,
            SecretAccessContext.Empty,
            state,
            0L);

        Assert.False(decision.Granted);
        Assert.Equal(SecretAccessRefusal.CoordinatesUnknown, decision.Refusal);
        Assert.Equal(SecretAccessGateKind.None, decision.SatisfiedGates);
    }

    [Fact]
    public void Evaluate_SolarWithCoordinatesButFewRumors_Denies()
    {
        var state = new SecretAccessState("solar-system");
        state.RevealCoordinates();
        state.RecordRumor();

        SecretAccessDecision decision = SecretAccessEvaluator.Evaluate(
            SecretSystemCatalog.SolarSystem,
            SecretAccessContext.Empty,
            state,
            0L);

        Assert.False(decision.Granted);
        Assert.Equal(SecretAccessRefusal.RumorsInsufficient, decision.Refusal);
        Assert.Equal(SecretAccessGateKind.Coordinates, decision.SatisfiedGates);
    }

    [Fact]
    public void Evaluate_SolarReady_GrantsWithBothGates()
    {
        var state = new SecretAccessState("solar-system");
        state.RevealCoordinates();
        state.RecordRumor();
        state.RecordRumor();
        state.RecordRumor();

        SecretAccessDecision decision = SecretAccessEvaluator.Evaluate(
            SecretSystemCatalog.SolarSystem,
            SecretAccessContext.Empty,
            state,
            0L);

        Assert.True(decision.Granted);
        Assert.False(decision.IsSandbox);
        Assert.Equal(SecretAccessRefusal.None, decision.Refusal);
        Assert.True((decision.SatisfiedGates & SecretAccessGateKind.Coordinates) != 0);
        Assert.True((decision.SatisfiedGates & SecretAccessGateKind.Rumors) != 0);
    }

    [Fact]
    public void Evaluate_Paradise_MissingQuestAndItem_DenyInOrder()
    {
        SecretAccessDecision noQuest = SecretAccessEvaluator.Evaluate(
            SecretSystemCatalog.ArchitectParadise,
            SecretAccessContext.Empty,
            new SecretAccessState("architect-paradise"),
            0L);

        Assert.False(noQuest.Granted);
        Assert.Equal(SecretAccessRefusal.QuestIncomplete, noQuest.Refusal);

        var state = new SecretAccessState("architect-paradise");
        state.CompleteQuest();
        var context = new SecretAccessContext { Rank = 5 };

        SecretAccessDecision noItem = SecretAccessEvaluator.Evaluate(
            SecretSystemCatalog.ArchitectParadise,
            context,
            state,
            0L);

        Assert.False(noItem.Granted);
        Assert.Equal(SecretAccessRefusal.ItemMissing, noItem.Refusal);
        Assert.True((noItem.SatisfiedGates & SecretAccessGateKind.Quest) != 0);
    }

    [Fact]
    public void Evaluate_Paradise_MissingRank_Denies()
    {
        var state = new SecretAccessState("architect-paradise");
        state.CompleteQuest();
        var context = new SecretAccessContext
        {
            Rank = 2,
            InventoryItems = new[] { "quiet-candle" },
        };

        SecretAccessDecision decision = SecretAccessEvaluator.Evaluate(
            SecretSystemCatalog.ArchitectParadise,
            context,
            state,
            0L);

        Assert.False(decision.Granted);
        Assert.Equal(SecretAccessRefusal.RankTooLow, decision.Refusal);
        Assert.True((decision.SatisfiedGates & SecretAccessGateKind.Quest) != 0);
        Assert.True((decision.SatisfiedGates & SecretAccessGateKind.Item) != 0);
    }

    [Fact]
    public void Evaluate_ParadiseReady_Grants()
    {
        var state = new SecretAccessState("architect-paradise");
        state.CompleteQuest();
        var context = new SecretAccessContext
        {
            Rank = 3,
            InventoryItems = new[] { "quiet-candle", "lunar-salt" },
        };

        SecretAccessDecision decision = SecretAccessEvaluator.Evaluate(
            SecretSystemCatalog.ArchitectParadise,
            context,
            state,
            0L);

        Assert.True(decision.Granted);
        Assert.False(decision.IsSandbox);
        Assert.True((decision.SatisfiedGates & SecretAccessGateKind.Rank) != 0);
    }

    [Fact]
    public void Evaluate_ParadiseQuestFromContext_AlsoWorks()
    {
        var context = new SecretAccessContext
        {
            Rank = 4,
            InventoryItems = new[] { "quiet-candle" },
            CompletedQuests = new[] { "quiet-cargo-pilgrimage" },
        };

        SecretAccessDecision decision = SecretAccessEvaluator.Evaluate(
            SecretSystemCatalog.ArchitectParadise,
            context,
            new SecretAccessState("architect-paradise"),
            0L);

        Assert.True(decision.Granted);
    }

    [Fact]
    public void Evaluate_Sandbox_BypassesAllGates()
    {
        var context = new SecretAccessContext { CheatFlagEnabled = true };
        SecretAccessDecision decision = SecretAccessEvaluator.Evaluate(
            SecretSystemCatalog.ArchitectParadise,
            context,
            new SecretAccessState("architect-paradise"),
            0L);

        Assert.True(decision.Granted);
        Assert.True(decision.IsSandbox);
        Assert.True((decision.SatisfiedGates & SecretAccessGateKind.CheatFlag) != 0);
    }

    [Fact]
    public void Evaluate_SandboxDisallowed_StillChecksGates()
    {
        SecretSystemDefinition strict = SecretSystemCatalog.SolarSystem with
        {
            Access = SecretSystemCatalog.SolarSystem.Access with { AllowCheatFlag = false },
        };
        var context = new SecretAccessContext { CheatFlagEnabled = true };

        SecretAccessDecision decision = SecretAccessEvaluator.Evaluate(
            strict,
            context,
            new SecretAccessState("solar-system"),
            0L);

        Assert.False(decision.Granted);
        Assert.False(decision.IsSandbox);
    }

    [Fact]
    public void Evaluate_VanishedSystem_DeniesEvenInSandbox()
    {
        var state = new SecretAccessState("architect-paradise");
        state.MarkVanished();
        var context = new SecretAccessContext { CheatFlagEnabled = true };

        SecretAccessDecision decision = SecretAccessEvaluator.Evaluate(
            SecretSystemCatalog.ArchitectParadise,
            context,
            state,
            0L);

        Assert.False(decision.Granted);
        Assert.Equal(SecretAccessRefusal.SystemVanished, decision.Refusal);
    }

    [Fact]
    public void Evaluate_ConsumedOneShot_Denies()
    {
        var state = new SecretAccessState("architect-paradise");
        state.CompleteQuest();
        state.MarkConsumed();
        var context = new SecretAccessContext
        {
            Rank = 3,
            InventoryItems = new[] { "quiet-candle" },
        };

        SecretAccessDecision decision = SecretAccessEvaluator.Evaluate(
            SecretSystemCatalog.ArchitectParadise,
            context,
            state,
            0L);

        Assert.False(decision.Granted);
        Assert.Equal(SecretAccessRefusal.AlreadyConsumed, decision.Refusal);
    }

    [Fact]
    public void Evaluate_Cooldown_ActiveThenElapsed()
    {
        SecretSystemDefinition forge = SecretSystemCatalog.ById("architect-forge")!;
        var state = new SecretAccessState(forge.Id);
        state.RecordVisit(1_000L);
        var context = new SecretAccessContext
        {
            Rank = 5,
            InventoryItems = new[] { "forge-key" },
        };

        SecretAccessDecision active = SecretAccessEvaluator.Evaluate(forge, context, state, 1_000L + 60L);
        Assert.False(active.Granted);
        Assert.Equal(SecretAccessRefusal.CooldownActive, active.Refusal);

        SecretAccessDecision elapsed = SecretAccessEvaluator.Evaluate(
            forge,
            context,
            state,
            1_000L + forge.Access.CooldownSeconds);
        Assert.True(elapsed.Granted);
    }

    [Fact]
    public void Evaluate_DoesNotMutateProgress()
    {
        var state = new SecretAccessState("solar-system");
        state.RevealCoordinates();
        state.RecordRumor();
        state.RecordRumor();
        state.RecordRumor();

        SecretAccessEvaluator.Evaluate(SecretSystemCatalog.SolarSystem, SecretAccessContext.Empty, state, 500L);
        Assert.Equal(0, state.VisitCount);
        Assert.Equal(-1L, state.FirstVisitSecond);
        Assert.Equal(-1L, state.LastVisitSecond);
    }

    [Fact]
    public void AccessState_TracksRumorsEventsBodiesAndAchievements()
    {
        var state = new SecretAccessState("solar-system");
        for (int i = 0; i < 20; i++)
        {
            state.RecordRumor();
        }

        Assert.Equal(SecretAccessState.MaxRumors, state.RumorsHeard);

        Assert.True(state.TryConsumeEvent("solar-homecoming"));
        Assert.False(state.TryConsumeEvent("solar-homecoming"));
        Assert.False(state.TryConsumeEvent(""));
        Assert.True(state.IsEventConsumed("solar-homecoming"));
        Assert.Single(state.ConsumedEventIds);

        Assert.True(state.TryDestroyBody(5));
        Assert.False(state.TryDestroyBody(5));
        Assert.Equal(SecretAvailability.Altered, state.Availability);
        Assert.True(state.TryAlterBody(5));
        Assert.Equal(SecretAvailability.Altered, state.Availability);

        Assert.True(state.TryUnlockAchievement("secret-sol-oh-humanity"));
        Assert.False(state.TryUnlockAchievement("secret-sol-oh-humanity"));
        Assert.True(state.HasAchievement("secret-sol-oh-humanity"));

        state.MarkConsumed();
        Assert.Equal(SecretAvailability.Consumed, state.Availability);
        state.MarkVanished();
        Assert.Equal(SecretAvailability.Vanished, state.Availability);
    }
}
