using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Social;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты «Печати признания»: виды, пороги, отказы, NaN и детерминизм.</summary>
public sealed class RecognitionSealTests
{
    private static RunSnapshot MakeRun(
        RunStatus status = RunStatus.TimeExpired,
        int completed = 0,
        int failed = 0,
        double earned = 0.0,
        double reward = 0.0,
        double profit = 0.0,
        double elapsed = 120.0,
        double quota = 2500.0,
        int reputationDelta = 0)
        => new(
            RunIndex: 0,
            RunSeed: 123UL,
            Status: status,
            TimeLimitSeconds: 900.0,
            TimeRemainingSeconds: Math.Max(0.0, 900.0 - elapsed),
            ElapsedSeconds: elapsed,
            QuotaCredits: quota,
            EarnedCredits: earned,
            MissionRewardCredits: reward,
            TradeProfitCredits: profit,
            RefuelSpentCredits: 0.0,
            MissionsCompleted: completed,
            MissionsFailed: failed,
            MissionsExpired: failed,
            MissionsAbandoned: 0,
            ReputationDelta: reputationDelta,
            Faction: FactionType.OrderOfKeepers,
            FactionName: "Орден",
            RankTitle: "Курьер на испытательном сроке");

    [Fact]
    public void Catalog_HasFourDistinctSeals_WithGlyphsAndTexts()
    {
        Assert.Equal(4, RecognitionSealCatalog.All.Count);
        var kinds = new HashSet<RecognitionSealKind>();
        var glyphs = new HashSet<string>(StringComparer.Ordinal);
        var titles = new HashSet<string>(StringComparer.Ordinal);
        foreach (RecognitionSeal seal in RecognitionSealCatalog.All)
        {
            Assert.True(seal.Awarded);
            Assert.NotEqual(RecognitionSealKind.None, seal.Kind);
            Assert.False(string.IsNullOrWhiteSpace(seal.Glyph));
            Assert.False(string.IsNullOrWhiteSpace(seal.Title));
            Assert.False(string.IsNullOrWhiteSpace(seal.Description));
            Assert.False(string.IsNullOrWhiteSpace(seal.Criterion));
            Assert.True(kinds.Add(seal.Kind));
            Assert.True(glyphs.Add(seal.Glyph));
            Assert.True(titles.Add(seal.Title));
            Assert.Equal(seal, RecognitionSealCatalog.Get(seal.Kind));
        }

        Assert.False(RecognitionSeal.None.Awarded);
        Assert.Equal(RecognitionSeal.None, RecognitionSealCatalog.Get(RecognitionSealKind.None));
        Assert.Equal(RecognitionSeal.None, RecognitionSealCatalog.Get((RecognitionSealKind)999));
    }

    [Fact]
    public void Evaluate_ActiveRun_ReturnsNone_EvenWithHugeStats()
    {
        RunSnapshot run = MakeRun(
            status: RunStatus.Active,
            completed: 10,
            earned: 99999.0,
            reward: 99999.0,
            profit: 99999.0,
            elapsed: 899.0,
            reputationDelta: 50);

        Assert.Equal(RecognitionSeal.None, RecognitionSealCatalog.Evaluate(run));
    }

    [Fact]
    public void Evaluate_ContractHeavyRun_GivesContractSeal()
    {
        RunSnapshot run = MakeRun(
            completed: 2,
            earned: 1300.0,
            reward: 1300.0,
            elapsed: 300.0);

        RecognitionSeal seal = RecognitionSealCatalog.Evaluate(run);

        Assert.Equal(RecognitionSealKind.Contract, seal.Kind);
        Assert.Equal("Печать Кормчего", seal.Title);
    }

    [Fact]
    public void Evaluate_ProfitableTradeRun_GivesProfitSeal()
    {
        RunSnapshot run = MakeRun(
            profit: 250.0,
            elapsed: 300.0);

        RecognitionSeal seal = RecognitionSealCatalog.Evaluate(run);

        Assert.Equal(RecognitionSealKind.Profit, seal.Kind);
        Assert.Equal("Печать Казначея", seal.Title);
    }

    [Fact]
    public void Evaluate_CleanSingleContract_GivesResearchSeal()
    {
        RunSnapshot run = MakeRun(
            completed: 1,
            failed: 0,
            earned: 600.0,
            reward: 600.0,
            elapsed: 300.0,
            reputationDelta: 4);

        RecognitionSeal seal = RecognitionSealCatalog.Evaluate(run);

        Assert.Equal(RecognitionSealKind.Research, seal.Kind);
        Assert.Equal("Печать Разведчика", seal.Title);
    }

    [Fact]
    public void Evaluate_LongRunWithResult_GivesLongHaulSeal()
    {
        RunSnapshot run = MakeRun(
            completed: 1,
            failed: 1,
            earned: 600.0,
            reward: 600.0,
            elapsed: 750.0,
            reputationDelta: -3);

        RecognitionSeal seal = RecognitionSealCatalog.Evaluate(run);

        Assert.Equal(RecognitionSealKind.LongHaul, seal.Kind);
        Assert.Equal("Печать Дальнего рейса", seal.Title);
    }

    [Fact]
    public void Evaluate_CleanLongRun_LongHaulBeatsResearch()
    {
        RunSnapshot run = MakeRun(
            completed: 1,
            failed: 0,
            earned: 600.0,
            reward: 600.0,
            elapsed: 650.0,
            reputationDelta: 5);

        RecognitionSeal seal = RecognitionSealCatalog.Evaluate(run);

        Assert.Equal(RecognitionSealKind.LongHaul, seal.Kind);
    }

    [Fact]
    public void Evaluate_ClosedRunsWithoutResult_AreRefused()
    {
        RunSnapshot expired = MakeRun(status: RunStatus.TimeExpired, elapsed: 200.0);
        RunSnapshot abandoned = MakeRun(status: RunStatus.Abandoned, elapsed: 30.0);
        RunSnapshot destroyed = MakeRun(status: RunStatus.ShipDestroyed, elapsed: 500.0);

        Assert.Equal(RecognitionSealKind.None, RecognitionSealCatalog.Evaluate(expired).Kind);
        Assert.Equal(RecognitionSealKind.None, RecognitionSealCatalog.Evaluate(abandoned).Kind);
        Assert.Equal(RecognitionSealKind.None, RecognitionSealCatalog.Evaluate(destroyed).Kind);
    }

    [Fact]
    public void Evaluate_ThresholdEdges_AreExact()
    {
        RunSnapshot justBelow = MakeRun(
            completed: 1,
            failed: 1,
            profit: 99.99,
            elapsed: 599.99,
            reputationDelta: -5);
        Assert.Equal(RecognitionSealKind.None, RecognitionSealCatalog.Evaluate(justBelow).Kind);

        RunSnapshot enoughProfit = MakeRun(profit: RecognitionSealCatalog.ProfitMinCredits);
        Assert.Equal(RecognitionSealKind.Profit, RecognitionSealCatalog.Evaluate(enoughProfit).Kind);

        RunSnapshot enoughLong = MakeRun(
            completed: 1,
            failed: 1,
            earned: 1.0,
            elapsed: RecognitionSealCatalog.LongHaulMinElapsedSeconds,
            reputationDelta: -5);
        Assert.Equal(RecognitionSealKind.LongHaul, RecognitionSealCatalog.Evaluate(enoughLong).Kind);

        RunSnapshot twoContracts = MakeRun(completed: RecognitionSealCatalog.ContractMinCompleted);
        Assert.Equal(RecognitionSealKind.Contract, RecognitionSealCatalog.Evaluate(twoContracts).Kind);
    }

    [Fact]
    public void Evaluate_NonFiniteAndNegativeValues_AreSafe()
    {
        RunSnapshot nan = MakeRun(
            status: RunStatus.TimeExpired,
            earned: double.NaN,
            reward: double.NaN,
            profit: double.NaN,
            elapsed: double.NaN,
            reputationDelta: -1);
        RunSnapshot infinity = MakeRun(
            earned: double.PositiveInfinity,
            profit: double.NegativeInfinity,
            elapsed: double.PositiveInfinity);
        RunSnapshot negative = MakeRun(
            completed: -5,
            failed: -2,
            earned: -100.0,
            profit: -50.0,
            elapsed: -10.0,
            reputationDelta: -7);

        Assert.Equal(RecognitionSealKind.None, RecognitionSealCatalog.Evaluate(nan).Kind);
        Assert.Equal(RecognitionSealKind.None, RecognitionSealCatalog.Evaluate(infinity).Kind);
        Assert.Equal(RecognitionSealKind.None, RecognitionSealCatalog.Evaluate(negative).Kind);
    }

    [Fact]
    public void Evaluate_IsDeterministic_AndDoesNotDependOnRankOrFactionName()
    {
        RunSnapshot first = MakeRun(completed: 3, earned: 2000.0, reward: 2000.0, elapsed: 400.0);
        RunSnapshot second = first with { RankTitle = "Другое звание", FactionName = "Приход" };

        Assert.Equal(
            RecognitionSealCatalog.Evaluate(first),
            RecognitionSealCatalog.Evaluate(first));
        Assert.Equal(
            RecognitionSealCatalog.Evaluate(first),
            RecognitionSealCatalog.Evaluate(second));
    }
}
