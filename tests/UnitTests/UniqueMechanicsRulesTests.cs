using System;
using System.Collections.Generic;
using DarkSpace.Core.Unique;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Правила трёх срезов: успех/частичный успех/провал, риски, клампы, исчерпание ресурсов
/// и запрет некорректного ввода.
/// </summary>
public sealed class UniqueMechanicsRulesTests
{
    [Fact]
    public void Slingshot_BelowSurface_FailsWithHullLoss()
    {
        GravitySlingshotRun run = new(seed: 1, difficulty: 1, variant: 0, -10.0, 30.0, 1);
        UniqueMechanicResult result = run.BuildResult();

        Assert.True(run.Crashed);
        Assert.Equal(UniqueMechanicOutcome.Fail, run.Outcome);
        Assert.Equal(0, run.Score);
        Assert.Contains(UniqueRiskCatalog.HullLoss, run.Risks);
        Assert.DoesNotContain(result.Rewards, reward => reward.Kind == UniqueRewardKinds.Fuel);
    }

    [Fact]
    public void Slingshot_AtmosphereDive_BurnsUp()
    {
        GravitySlingshotRun run = new(seed: 2, difficulty: 1, variant: 1, 400.0, 0.0, 1);

        Assert.True(run.Heat > GravitySlingshotPhysics.HullHeatLimit);
        Assert.True(run.Burned);
        Assert.Equal(UniqueMechanicOutcome.Fail, run.Outcome);
        Assert.InRange(run.Score, 0, GravitySlingshotRun.BurnedScoreCap);
        Assert.Contains(UniqueRiskCatalog.BurnUp, run.Risks);
    }

    [Fact]
    public void Slingshot_MatchedDeflection_Succeeds()
    {
        // Газовый гигант: угол поворота при перицентре 5000 км ≈ 156.4°; ставим угол подхода и знак так,
        // чтобы выходящая v∞ легла вдоль скорости тела — это максимум прироста.
        GravitySlingshotRun run = new(seed: 3, difficulty: 1, variant: 1, 5000.0, 156.4, -1);

        Assert.Equal(UniqueMechanicOutcome.Success, run.Outcome);
        Assert.True(run.Score >= GravitySlingshotRun.SuccessScore);
        Assert.True(run.GainKmS > 0.0);
        Assert.True(run.GainKmS <= run.MaxGainKmS + 1e-9);
        Assert.InRange(run.Heat, 0.0, GravitySlingshotPhysics.HullHeatLimit);
        Assert.Contains(run.BuildResult().Rewards, reward => reward.Id == "slingshot-fuel");
    }

    [Fact]
    public void Slingshot_MisalignedGeometry_IsWasted()
    {
        GravitySlingshotRun run = new(seed: 4, difficulty: 1, variant: 0, 200.0, 0.0, 1);

        Assert.True(run.GainKmS < 0.0);
        Assert.Equal(UniqueMechanicOutcome.Fail, run.Outcome);
        Assert.Contains(UniqueRiskCatalog.WastedManeuver, run.Risks);
        Assert.True(run.Score < GravitySlingshotRun.SuccessScore);
    }

    [Fact]
    public void Slingshot_GridSweep_KeepsScoreAndGainBounded()
    {
        for (int variant = 0; variant < 3; variant++)
        {
            for (double altitude = 50.0; altitude <= 20_000.0; altitude *= 4.0)
            {
                for (double angle = 0.0; angle <= 180.0; angle += 15.0)
                {
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        GravitySlingshotRun run = new(1, 2, variant, altitude, angle, sign);
                        Assert.InRange(run.Score, 0, UniqueMechanicResult.MaxScore);
                        Assert.InRange(run.Heat, 0.0, 2.0);
                        Assert.InRange(run.Efficiency, 0.0, 1.0);
                        Assert.True(run.GainKmS <= run.MaxGainKmS + 1e-9);
                        Assert.True(run.Outcome != UniqueMechanicOutcome.InProgress);
                    }
                }
            }
        }
    }

    [Fact]
    public void Echo_PingClampsCoordinatesAndCostsNoise()
    {
        EchoLocationRun run = new(seed: 31);
        EchoPingResult result = run.Ping(-100, 500);

        Assert.True(result.Accepted);
        Assert.True(result.Clamped);
        Assert.Equal(1, run.PingsClamped);
        Assert.True(result.Noise > 0.0);
        Assert.InRange(result.Noise, EchoLocationRun.PingBaseNoise, EchoLocationRun.NoiseCap);
        Assert.True(result.RevealedCells > 0);
        Assert.True(run.IsRevealed(0, EchoLocationMap.Height - 1));
    }

    [Fact]
    public void Echo_CavityPing_CountsCavityAndRepeatedPingAddsNoNewCells()
    {
        EchoLocationRun? run = null;
        int index = 0;
        EchoPingResult first = default;
        for (ulong seed = 1; seed <= 100 && run is null; seed++)
        {
            var candidate = new EchoLocationRun(seed);
            int candidateIndex = candidate.Map.CavityIndices[0];
            EchoPingResult candidateResult = candidate.Ping(
                candidateIndex % EchoLocationMap.Width,
                candidateIndex / EchoLocationMap.Width);
            if (!candidate.Finished)
            {
                run = candidate;
                index = candidateIndex;
                first = candidateResult;
            }
        }

        Assert.NotNull(run);
        EchoLocationRun active = run!;
        int x = index % EchoLocationMap.Width;
        int y = index / EchoLocationMap.Width;

        Assert.True(first.Accepted);
        Assert.True(first.CavitiesFound >= 1);
        Assert.True(first.NewlyRevealed > 0);

        int foundBefore = active.CavitiesFound;
        EchoPingResult second = active.Ping(x, y);
        Assert.True(second.Accepted);
        Assert.Equal(0, second.NewlyRevealed);
        Assert.Equal(foundBefore, active.CavitiesFound);
        Assert.True(second.Noise > first.Noise);
    }

    [Fact]
    public void Echo_ExhaustedPings_AreIgnored()
    {
        EchoLocationRun run = new(seed: 33);
        int attempts = 0;
        while (!run.Finished && attempts < 50)
        {
            run.Ping(0, 0);
            attempts++;
        }

        Assert.True(run.Finished);
        int used = run.PingsUsed;
        int ignoredBefore = run.PingsIgnored;
        EchoPingResult extra = run.Ping(5, 5);

        Assert.False(extra.Accepted);
        Assert.Equal("finished", extra.Reason);
        Assert.Equal(used, run.PingsUsed);
        Assert.Equal(ignoredBefore + 1, run.PingsIgnored);
    }

    [Fact]
    public void Echo_QuietCavityScan_CanReachSuccess()
    {
        bool foundSuccess = false;
        for (ulong seed = 1; seed <= 300 && !foundSuccess; seed++)
        {
            EchoLocationRun run = new(seed, difficulty: 1);
            for (int i = 0; i < run.Map.CavityIndices.Count && !run.Finished; i++)
            {
                int index = run.Map.CavityIndices[i];
                run.Ping(index % EchoLocationMap.Width, index / EchoLocationMap.Width);
            }

            UniqueMechanicResult result = run.BuildResult();
            if (result.Outcome == UniqueMechanicOutcome.Success)
            {
                foundSuccess = true;
                Assert.True(result.Score >= EchoLocationRun.SuccessScore);
                Assert.InRange(result.Steps, 1, EchoLocationRun.MaxPings);
                Assert.Contains(result.Rewards, reward => reward.Id == "cave-map");
            }
        }

        Assert.True(foundSuccess, "Ни один сид 1..300 не дал успешного эхо-сканирования.");
    }

    [Fact]
    public void Echo_AbortedBeforeAnyPing_FailsWithMissedTarget()
    {
        EchoLocationRun run = new(seed: 34);
        UniqueMechanicResult result = run.BuildResult();

        Assert.Equal(UniqueMechanicOutcome.Fail, result.Outcome);
        Assert.Equal(0, result.Score);
        Assert.Equal(0, result.Steps);
        Assert.Contains(UniqueRiskCatalog.MissedTarget, result.Risks);
    }

    [Fact]
    public void Echo_NoiseOverflow_AttractsFaunaAndBlocksSuccess()
    {
        bool foundNoise = false;
        for (ulong seed = 1; seed <= 200 && !foundNoise; seed++)
        {
            EchoLocationRun run = new(seed);
            int attempts = 0;
            while (!run.Finished && attempts < EchoLocationRun.MaxPings + 2)
            {
                run.Ping(0, 0);
                attempts++;
            }

            if (!run.FaunaAttracted)
            {
                continue;
            }

            foundNoise = true;
            UniqueMechanicResult result = run.BuildResult();
            Assert.NotEqual(UniqueMechanicOutcome.Success, result.Outcome);
            Assert.Contains(UniqueRiskCatalog.FaunaAttracted, result.Risks);
            Assert.Contains(UniqueRiskCatalog.NoiseWake, result.Risks);
        }

        Assert.True(foundNoise, "Ни один сид 1..200 не привёл фауну на шум.");
    }

    [Fact]
    public void Trade_CorrectCall_SucceedsAndPaysCredits()
    {
        TradeIntuitionRun run = FindNonFlatTradeRun(seedLimit: 200, out _);
        TradeDirection direction = run.RealizedMovePercent >= 0.0
            ? TradeDirection.Bullish
            : TradeDirection.Bearish;

        UniqueMechanicResult result = run.Commit(direction, 3);

        Assert.Equal(UniqueMechanicOutcome.Success, result.Outcome);
        Assert.True(result.Score >= TradeIntuitionRun.SuccessScore);
        Assert.Contains(result.Rewards, reward => reward.Id == "trade-profit");
        Assert.DoesNotContain(UniqueRiskCatalog.BadForecast, result.Risks);
    }

    [Fact]
    public void Trade_WrongCall_FailsWithForecastRisk()
    {
        TradeIntuitionRun run = FindNonFlatTradeRun(seedLimit: 200, out _);
        TradeDirection wrong = run.RealizedMovePercent >= 0.0
            ? TradeDirection.Bearish
            : TradeDirection.Bullish;

        UniqueMechanicResult result = run.Commit(wrong, 3);

        Assert.Equal(UniqueMechanicOutcome.Fail, result.Outcome);
        Assert.Contains(UniqueRiskCatalog.BadForecast, result.Risks);
        Assert.Contains(UniqueRiskCatalog.MarginCall, result.Risks);
        Assert.DoesNotContain(result.Rewards, reward => reward.Kind == UniqueRewardKinds.Credits);
    }

    [Fact]
    public void Trade_FlatMarket_IsFailureEvenWithCorrectGuess()
    {
        TradeIntuitionRun? flat = null;
        for (ulong seed = 1; seed <= 500 && flat is null; seed++)
        {
            var candidate = new TradeIntuitionRun(seed, difficulty: 1);
            if (Math.Abs(candidate.RealizedMovePercent) < TradeIntuitionRun.FlatMovePercent)
            {
                flat = candidate;
            }
        }

        Assert.NotNull(flat);
        UniqueMechanicResult result = flat!.Commit(TradeDirection.Bullish, 1);

        Assert.Equal(UniqueMechanicOutcome.Fail, result.Outcome);
        Assert.Contains("flat-market", result.Tags);
        Assert.Contains(UniqueRiskCatalog.BadForecast, result.Risks);
    }

    [Fact]
    public void Trade_QuestionsReduceScoreDeterministically()
    {
        TradeIntuitionRun silent = FindNonFlatTradeRun(seedLimit: 200, out ulong seed);
        TradeDirection direction = silent.RealizedMovePercent >= 0.0
            ? TradeDirection.Bullish
            : TradeDirection.Bearish;
        int silentScore = silent.Commit(direction, 2).Score;

        var curious = new TradeIntuitionRun(seed, difficulty: 1);
        for (int i = 0; i < TradeIntuitionRun.MaxQuestions; i++)
        {
            curious.Ask(i);
        }

        int curiousScore = curious.Commit(direction, 2).Score;

        Assert.Equal(3, curious.QuestionsAsked);
        Assert.Equal(
            Math.Min(TradeIntuitionRun.QuestionPenalty * TradeIntuitionRun.MaxQuestions, silentScore),
            silentScore - curiousScore);
    }

    [Fact]
    public void Trade_MagnitudeIsClamped()
    {
        TradeIntuitionRun low = new(seed: 55);
        UniqueMechanicResult lowResult = low.Commit(TradeDirection.Bullish, -7);
        Assert.Equal(1, low.CommittedMagnitude);
        Assert.InRange(lowResult.Score, 0, UniqueMechanicResult.MaxScore);

        TradeIntuitionRun high = new(seed: 55);
        UniqueMechanicResult highResult = high.Commit(TradeDirection.Bearish, 99);
        Assert.Equal(3, high.CommittedMagnitude);
        Assert.InRange(highResult.Score, 0, UniqueMechanicResult.MaxScore);
    }

    [Fact]
    public void Trade_AskClampsIndexAndCountsUniqueQuestions()
    {
        TradeIntuitionRun run = new(seed: 56);
        TradeSignal low = run.Ask(-10);
        TradeSignal high = run.Ask(900);
        TradeSignal again = run.Ask(0);

        Assert.Equal(0, low.QuestionIndex);
        Assert.Equal(TradeIntuitionRun.MaxQuestions - 1, high.QuestionIndex);
        Assert.Equal(low.Direction, again.Direction);
        Assert.Equal(2, run.QuestionsAsked);
        Assert.InRange(low.Confidence, 0.5, 0.95);
        Assert.InRange(high.Confidence, 0.5, 0.95);
    }

    [Fact]
    public void Trade_InvalidDirection_Throws()
    {
        TradeIntuitionRun run = new(seed: 57);
        Assert.Throws<ArgumentOutOfRangeException>(() => run.Commit((TradeDirection)0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => run.Commit((TradeDirection)42, 1));
    }

    [Fact]
    public void Trade_DoubleCommitAndPrematurePanel_Throw()
    {
        TradeIntuitionRun run = new(seed: 58);
        Assert.Throws<InvalidOperationException>(() => run.BuildResult());
        Assert.Throws<InvalidOperationException>(() => run.ToPanelModel());

        run.Commit(TradeDirection.Bullish, 1);

        Assert.Throws<InvalidOperationException>(() => run.Commit(TradeDirection.Bearish, 1));
    }

    [Fact]
    public void Trade_ConfidenceAndSignalHonesty_AreInRange()
    {
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var run = new TradeIntuitionRun(seed, difficulty: 3, variant: 2, horizonTicks: 5);
            for (int i = 0; i < TradeIntuitionRun.MaxQuestions; i++)
            {
                TradeSignal signal = run.Ask(i);
                Assert.InRange(signal.Confidence, 0.5, 0.95);
                Assert.True(Enum.IsDefined(signal.Direction));
            }

            Assert.InRange(run.RealizedMovePercent, -100.0, 100.0);
            Assert.Equal(TradeIntuitionRun.MaxHorizonTicks + 1, run.Prices.Count);
        }
    }

    private static TradeIntuitionRun FindNonFlatTradeRun(int seedLimit, out ulong seed)
    {
        for (ulong candidate = 1; candidate <= (ulong)seedLimit; candidate++)
        {
            var run = new TradeIntuitionRun(candidate, difficulty: 1);
            if (Math.Abs(run.RealizedMovePercent) >= TradeIntuitionRun.FlatMovePercent)
            {
                seed = candidate;
                return run;
            }
        }

        throw new InvalidOperationException("Не найден сид с ненулевым движением цены.");
    }
}
