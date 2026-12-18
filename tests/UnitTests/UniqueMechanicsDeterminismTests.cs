using System;
using System.Collections.Generic;
using DarkSpace.Core.Unique;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Детерминизм срезов необычных механик: одинаковый сид/ввод даёт одинаковую карту, цены, сигналы,
/// счёт и JSON; физика пролёта сохраняет относительную скорость в системе тела.
/// </summary>
public sealed class UniqueMechanicsDeterminismTests
{
    [Fact]
    public void Slingshot_SameInput_ProducesSameScoreAndJson()
    {
        GravitySlingshotRun first = new(seed: 777, difficulty: 2, variant: 1, 5000.0, 156.4, -1);
        GravitySlingshotRun second = new(seed: 777, difficulty: 2, variant: 1, 5000.0, 156.4, -1);

        Assert.Equal(first.Outcome, second.Outcome);
        Assert.Equal(first.Score, second.Score);
        Assert.Equal(first.GainKmS, second.GainKmS, 12);
        Assert.Equal(first.Heat, second.Heat, 12);
        Assert.Equal(first.Summary, second.Summary);
        Assert.Equal(first.BuildResult().ToJson(), second.BuildResult().ToJson());
    }

    [Fact]
    public void Slingshot_RelativeSpeedIsConservedInBodyFrame()
    {
        const double vInf = 6.0;
        const double delta = 1.234;
        for (int i = 0; i <= 8; i++)
        {
            double alpha = i * (Math.PI / 8.0);
            double outgoing = GravitySlingshotPhysics.OutgoingSpeed(vInf, 0.0, alpha, delta, 1);
            Assert.Equal(vInf, outgoing, 12);
        }
    }

    [Fact]
    public void Slingshot_EnergyGainMatchesVectorFormula()
    {
        const double vInf = 4.0;
        const double bodySpeed = 9.0;
        const double alpha = 0.4;
        const double delta = 0.7;
        double incoming = GravitySlingshotPhysics.RelativeSpeed(vInf, bodySpeed, alpha);
        double outgoing = GravitySlingshotPhysics.OutgoingSpeed(vInf, bodySpeed, alpha, delta, -1);

        double expected = Math.Sqrt(
            (bodySpeed * bodySpeed) + (vInf * vInf) +
            (2.0 * bodySpeed * vInf * Math.Cos(alpha - delta)));
        Assert.Equal(expected, outgoing, 12);
        Assert.True(incoming > 0.0);
    }

    [Fact]
    public void Slingshot_TurnAngleGrowsAsPeriapsisDrops()
    {
        const double mu = 400_000.0;
        const double vInf = 3.0;
        double far = GravitySlingshotPhysics.TurnAngleRadians(100_000.0, vInf, mu);
        double near = GravitySlingshotPhysics.TurnAngleRadians(2_000.0, vInf, mu);

        Assert.True(near > far);
        Assert.InRange(far, 0.0, Math.PI);
        Assert.InRange(near, 0.0, Math.PI);
        Assert.True(GravitySlingshotPhysics.Eccentricity(2_000.0, vInf, mu) >= 1.0);
    }

    [Fact]
    public void Slingshot_ClampNormalizesBadConfig()
    {
        var config = new GravitySlingshotConfig
        {
            Difficulty = -3,
            Variant = 5000,
            PeriapsisAltitudeKm = double.NaN,
            ApproachAngleDegrees = double.PositiveInfinity,
            TurnSign = 0,
        };

        config.Normalize();

        Assert.Equal(1, config.Difficulty);
        Assert.Equal(999, config.Variant);
        Assert.Equal(GravitySlingshotConfig.DefaultAltitudeKm, config.PeriapsisAltitudeKm);
        Assert.Equal(0.0, config.ApproachAngleDegrees);
        Assert.Equal(1, config.TurnSign);
    }

    [Fact]
    public void Echo_SameSeed_ProducesSameMapAndScan()
    {
        EchoLocationRun first = new(seed: 4242, difficulty: 2, variant: 5);
        EchoLocationRun second = new(seed: 4242, difficulty: 2, variant: 5);
        int[] pings = { 0, 0, 15, 11, 7, 3 };

        for (int i = 0; i < pings.Length; i += 2)
        {
            first.Ping(pings[i], pings[i + 1]);
            second.Ping(pings[i], pings[i + 1]);
        }

        Assert.Equal(first.Noise, second.Noise, 12);
        Assert.Equal(first.CavitiesFound, second.CavitiesFound);
        Assert.Equal(first.PingsUsed, second.PingsUsed);
        Assert.Equal(first.Map.CavityCount, second.Map.CavityCount);
        for (int x = 0; x < EchoLocationMap.Width; x++)
        {
            for (int y = 0; y < EchoLocationMap.Height; y++)
            {
                Assert.Equal(first.TileAt(x, y), second.TileAt(x, y));
                Assert.Equal(first.IsRevealed(x, y), second.IsRevealed(x, y));
            }
        }

        Assert.Equal(first.BuildResult().ToJson(), second.BuildResult().ToJson());
    }

    [Fact]
    public void Echo_DifferentSeed_ChangesMapButKeepsMinimumCavities()
    {
        EchoLocationRun first = new(seed: 1);
        EchoLocationRun second = new(seed: 2);

        Assert.True(first.Map.CavityCount >= EchoLocationRun.RequiredFinds);
        Assert.True(second.Map.CavityCount >= EchoLocationRun.RequiredFinds);

        bool differs = false;
        for (int x = 0; x < EchoLocationMap.Width && !differs; x++)
        {
            for (int y = 0; y < EchoLocationMap.Height && !differs; y++)
            {
                differs = first.TileAt(x, y) != second.TileAt(x, y);
            }
        }

        Assert.True(differs);
    }

    [Fact]
    public void Trade_SameSeed_ProducesSamePricesSignalsAndScore()
    {
        TradeIntuitionRun first = new(seed: 909, difficulty: 2, variant: 11, horizonTicks: 4);
        TradeIntuitionRun second = new(seed: 909, difficulty: 2, variant: 11, horizonTicks: 4);

        Assert.Equal(first.Prices.Count, second.Prices.Count);
        for (int i = 0; i < first.Prices.Count; i++)
        {
            Assert.Equal(first.Prices[i], second.Prices[i], 12);
        }

        for (int i = 0; i < TradeIntuitionRun.MaxQuestions; i++)
        {
            TradeSignal firstSignal = first.Ask(i);
            TradeSignal secondSignal = second.Ask(i);
            Assert.Equal(firstSignal.Direction, secondSignal.Direction);
            Assert.Equal(firstSignal.Confidence, secondSignal.Confidence, 12);
            Assert.Equal(firstSignal.Honest, secondSignal.Honest);
        }

        TradeDirection direction = first.RealizedMovePercent >= 0.0
            ? TradeDirection.Bullish
            : TradeDirection.Bearish;
        UniqueMechanicResult a = first.Commit(direction, 2);
        UniqueMechanicResult b = second.Commit(direction, 2);

        Assert.Equal(a.Outcome, b.Outcome);
        Assert.Equal(a.Score, b.Score);
        Assert.Equal(a.ToJson(), b.ToJson());
    }

    [Fact]
    public void PanelModels_AreDeterministic()
    {
        GravitySlingshotRun slingshot = new(seed: 3, difficulty: 1, variant: 0, 100.0, 65.7, -1);
        UniquePanelModel first = slingshot.ToPanelModel();
        UniquePanelModel second = slingshot.ToPanelModel();
        Assert.Equal(first.Path.Count, second.Path.Count);
        Assert.Equal(first.Focus, second.Focus);
        for (int i = 0; i < first.Path.Count; i++)
        {
            Assert.Equal(first.Path[i], second.Path[i]);
        }

        EchoLocationRun echo = new(seed: 5);
        echo.Ping(4, 4);
        UniquePanelModel echoFirst = echo.ToPanelModel();
        UniquePanelModel echoSecond = echo.ToPanelModel();
        Assert.Equal(echoFirst.GridCells, echoSecond.GridCells);
        Assert.Equal(echoFirst.GridRevealed, echoSecond.GridRevealed);

        TradeIntuitionRun trade = new(seed: 12);
        TradeDirection direction = trade.RealizedMovePercent >= 0.0
            ? TradeDirection.Bullish
            : TradeDirection.Bearish;
        trade.Commit(direction, 1);
        UniquePanelModel tradeFirst = trade.ToPanelModel();
        UniquePanelModel tradeSecond = trade.ToPanelModel();
        Assert.Equal(tradeFirst.Series.Length, tradeSecond.Series.Length);
        for (int i = 0; i < tradeFirst.Series.Length; i++)
        {
            Assert.Equal(tradeFirst.Series[i], tradeSecond.Series[i], 12);
        }
    }
}
