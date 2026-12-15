using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Minigames;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты детерминированного «Дартса колобка»: геометрия мишени, сегменты, ходы, детерминизм, сиды.</summary>
public sealed class MinigamesDartsTests
{
    [Fact]
    public void SectorOrder_MatchesStandardClockwiseBoard()
    {
        Assert.Equal(
            new[] { 20, 1, 18, 4, 13, 6, 10, 15, 2, 17, 3, 19, 7, 16, 8, 11, 14, 9, 12, 5 },
            DartsRules.Sectors);
        Assert.Equal(20, DartsRules.SectorNumberAtAngle(0.0));
        Assert.Equal(1, DartsRules.SectorNumberAtAngle(18.0));
        Assert.Equal(18, DartsRules.SectorNumberAtAngle(36.0));
        Assert.Equal(5, DartsRules.SectorNumberAtAngle(350.0));
        Assert.Equal(20, DartsRules.SectorNumberAtAngle(352.0));
        Assert.Equal(20, DartsRules.SectorNumberAtAngle(-8.0));
        Assert.Equal(5, DartsRules.SectorNumberAtAngle(-10.0));
        Assert.Equal(5, DartsRules.SectorNumberAtAngle(342.0));
        Assert.Equal(1, DartsRules.SectorNumberAtAngle(9.0));
        Assert.Equal(20, DartsRules.SectorNumberAtAngle(8.99));
        Assert.Equal(20, DartsRules.SectorNumberAtAngle(360.0));
        Assert.Equal(20, DartsRules.SectorNumberAtAngle(double.NaN));
        Assert.Equal(0.0, DartsRules.SectorCenterAngle(0));
        Assert.Equal(342.0, DartsRules.SectorCenterAngle(-1));
        Assert.Equal(18.0, DartsRules.SnapAngleToSectorCenter(22.0));
        Assert.Equal(0.0, DartsRules.SnapAngleToSectorCenter(355.0));
    }

    [Fact]
    public void RingAtRadius_MapsBandsAndBoundaries()
    {
        Assert.Equal(DartRing.InnerBull, DartsRules.RingAtRadius(0.0));
        Assert.Equal(DartRing.InnerBull, DartsRules.RingAtRadius(0.035));
        Assert.Equal(DartRing.OuterBull, DartsRules.RingAtRadius(0.0351));
        Assert.Equal(DartRing.OuterBull, DartsRules.RingAtRadius(0.085));
        Assert.Equal(DartRing.Single, DartsRules.RingAtRadius(0.0851));
        Assert.Equal(DartRing.Single, DartsRules.RingAtRadius(0.56));
        Assert.Equal(DartRing.Triple, DartsRules.RingAtRadius(0.5601));
        Assert.Equal(DartRing.Triple, DartsRules.RingAtRadius(0.64));
        Assert.Equal(DartRing.Single, DartsRules.RingAtRadius(0.6401));
        Assert.Equal(DartRing.Single, DartsRules.RingAtRadius(0.90));
        Assert.Equal(DartRing.Double, DartsRules.RingAtRadius(0.9001));
        Assert.Equal(DartRing.Double, DartsRules.RingAtRadius(1.0));
        Assert.Equal(DartRing.Miss, DartsRules.RingAtRadius(1.0001));
        Assert.Equal(DartRing.InnerBull, DartsRules.RingAtRadius(-1.0));
        Assert.Equal(DartRing.InnerBull, DartsRules.RingAtRadius(double.NaN));
    }

    [Fact]
    public void ScoreOf_CoversSinglesDoublesTriplesAndBulls()
    {
        Assert.Equal(0, DartsRules.ScoreOf(20, DartRing.Miss));
        Assert.Equal(20, DartsRules.ScoreOf(20, DartRing.Single));
        Assert.Equal(40, DartsRules.ScoreOf(20, DartRing.Double));
        Assert.Equal(60, DartsRules.ScoreOf(20, DartRing.Triple));
        Assert.Equal(3, DartsRules.ScoreOf(1, DartRing.Triple));
        Assert.Equal(50, DartsRules.ScoreOf(25, DartRing.InnerBull));
        Assert.Equal(25, DartsRules.ScoreOf(25, DartRing.OuterBull));
        Assert.Equal(50, new DartSegment(25, DartRing.InnerBull).Points);
        Assert.Equal(0, new DartSegment(0, DartRing.Miss).Points);
        DartSegment single = DartsRules.Resolve(18.0, 0.3);
        Assert.Equal(1, single.Sector);
        Assert.Equal(DartRing.Single, single.Ring);
        DartSegment bull = DartsRules.Resolve(123.0, 0.01);
        Assert.Equal(DartsRules.BullSector, bull.Sector);
        Assert.Equal(DartRing.InnerBull, bull.Ring);
        DartSegment miss = DartsRules.Resolve(0.0, 1.1);
        Assert.Equal(0, miss.Sector);
        Assert.Equal(0, miss.Points);
    }

    [Fact]
    public void AimbasedThrows_AreGuaranteedByDeterministicJitterForAllSeeds()
    {
        for (ulong seed = 0; seed < 24; seed++)
        {
            DartsGame game = DartsGame.Create(seed);
            // Тройное 20: угол 0°, сила 0.5 → радиус 0.60 ± 0.03 ⊂ (0.56; 0.64], угол ±5° ⊂ (-9°; 9°).
            DartsThrowResult triple = game.Throw(0.0, 0.5);
            Assert.Equal(new DartSegment(20, DartRing.Triple), triple.Throw.Segment);
            Assert.Equal(60, triple.Throw.Points);

            // Одинарное 20: сила 0.65 → радиус 0.78 ± 0.03 ⊂ (0.64; 0.90].
            DartsThrowResult single = game.Throw(0.0, 0.65);
            Assert.Equal(new DartSegment(20, DartRing.Single), single.Throw.Segment);
            Assert.Equal(20, single.Throw.Points);

            // Удвоение 20: сила 0.8 → радиус 0.96 ± 0.03 ⊂ (0.90; 1.0].
            DartsThrowResult dbl = game.Throw(0.0, 0.8);
            Assert.Equal(new DartSegment(20, DartRing.Double), dbl.Throw.Segment);
            Assert.Equal(40, dbl.Throw.Points);

            // Булл: сила 0 → радиус [0; 0.03) ≤ 0.035.
            DartsThrowResult bull = game.Throw(137.0, 0.0);
            Assert.Equal(new DartSegment(25, DartRing.InnerBull), bull.Throw.Segment);
            Assert.Equal(50, bull.Throw.Points);

            // Промах: сила 1 → радиус [1.17; 1.23) > 1.0.
            DartsThrowResult miss = game.Throw(0.0, 1.0);
            Assert.Equal(DartRing.Miss, miss.Throw.Segment.Ring);
            Assert.Equal(0, miss.Throw.Points);

            // Сектор 1: угол 18°, одинарное → 1 очко.
            DartsThrowResult one = game.Throw(18.0, 0.65);
            Assert.Equal(new DartSegment(1, DartRing.Single), one.Throw.Segment);
            Assert.Equal(1, one.Throw.Points);
        }
    }

    [Fact]
    public void ThreeDartsPerTurn_CompleteTurn_AndClassifyAgainstTarget()
    {
        DartsGame game = DartsGame.Create(42UL);
        DartsThrowResult first = game.Throw(0.0, 0.65);
        Assert.False(first.Throw.TurnCompleted);
        Assert.Equal(DartsTurnOutcome.InProgress, first.Throw.Outcome);
        Assert.Equal(1, first.Throw.DartInTurn);
        Assert.Equal(1, first.Next.TurnNumber);
        Assert.Equal(1, first.Next.DartsThrownInTurn);
        Assert.Equal(20, first.Next.CurrentTurnScore);
        Assert.False(first.Next.TurnComplete);
        Assert.Equal(DartsTurnOutcome.InProgress, first.Next.CurrentOutcome);

        DartsThrowResult second = first.Next.Throw(0.0, 0.65);
        Assert.False(second.Throw.TurnCompleted);
        Assert.Equal(40, second.Next.CurrentTurnScore);

        DartsThrowResult third = second.Next.Throw(0.0, 0.65);
        Assert.True(third.Throw.TurnCompleted);
        Assert.Equal(3, third.Throw.DartInTurn);
        Assert.Equal(60, third.Throw.TurnScore);
        Assert.Equal(DartsTurnOutcome.OnTarget, third.Throw.Outcome);
        Assert.True(third.Next.TurnComplete);
        Assert.Equal(60, third.Next.CurrentTurnScore);
        Assert.Equal(60, third.Next.LastCompletedTurnScore);
        Assert.Equal(60, third.Next.BestTurnScore);
        Assert.Equal(1, third.Next.TurnsCompleted);
        Assert.Equal(60, third.Next.TotalScore);
        Assert.Equal(3, third.Next.DartsThrown);

        // Следующий бросок начинает новый ход.
        DartsThrowResult fourth = third.Next.Throw(18.0, 0.65);
        Assert.Equal(2, fourth.Next.TurnNumber);
        Assert.Equal(1, fourth.Next.DartsThrownInTurn);
        Assert.Equal(1, fourth.Next.CurrentTurnScore);
        Assert.Equal(60, fourth.Next.LastCompletedTurnScore);
        Assert.False(fourth.Next.TurnComplete);
        Assert.Equal(61, fourth.Next.TotalScore);
        Assert.Equal(4, fourth.Next.DartsThrown);

        // Добиваем второй ход тремя «1» и проверяем классификацию BelowTarget.
        DartsThrowResult fifth = fourth.Next.Throw(18.0, 0.65);
        DartsThrowResult sixth = fifth.Next.Throw(18.0, 0.65);
        Assert.True(sixth.Throw.TurnCompleted);
        Assert.Equal(3, sixth.Throw.TurnScore);
        Assert.Equal(DartsTurnOutcome.BelowTarget, sixth.Throw.Outcome);
        Assert.Equal(3, sixth.Next.LastCompletedTurnScore);
        Assert.Equal(60, sixth.Next.BestTurnScore);
        Assert.Equal(2, sixth.Next.TurnsCompleted);

        // Третий ход — три булла = 150 > 60.
        DartsGame third3 = sixth.Next.Throw(0.0, 0.0).Next.Throw(0.0, 0.0).Next.Throw(0.0, 0.0).Next;
        Assert.Equal(150, third3.LastCompletedTurnScore);
        Assert.Equal(DartsTurnOutcome.AboveTarget, third3.CurrentOutcome);
        Assert.Equal(150, third3.BestTurnScore);
        Assert.Equal(3, third3.TurnsCompleted);
        Assert.Equal(3, third3.TurnNumber);
    }

    [Fact]
    public void SameSeedAndThrows_ProduceIdenticalResults_AndDifferentSeedsVary()
    {
        (DartsGame Game, List<DartThrow> Throws) Run(ulong seed)
        {
            DartsGame game = DartsGame.Create(seed);
            var throws = new List<DartThrow>();
            double[] aims = { 0.0, 18.0, 54.0, 126.0, 250.0, 333.0, 90.0, 180.0, 270.0 };
            double[] powers = { 0.65, 0.5, 0.8, 0.0, 0.2, 0.95, 0.5, 0.65, 0.4 };
            for (int i = 0; i < aims.Length; i++)
            {
                DartsThrowResult result = game.Throw(aims[i], powers[i]);
                throws.Add(result.Throw);
                game = result.Next;
            }

            return (game, throws);
        }

        (DartsGame firstGame, List<DartThrow> firstThrows) = Run(0xBEEFUL);
        (DartsGame secondGame, List<DartThrow> secondThrows) = Run(0xBEEFUL);
        Assert.Equal(firstGame.TotalScore, secondGame.TotalScore);
        Assert.Equal(firstGame.BestTurnScore, secondGame.BestTurnScore);
        Assert.Equal(firstGame.RngState, secondGame.RngState);
        Assert.Equal(firstThrows.Count, secondThrows.Count);
        for (int i = 0; i < firstThrows.Count; i++)
        {
            Assert.Equal(firstThrows[i], secondThrows[i]);
        }

        var landingAngles = new HashSet<double>();
        for (ulong seed = 0; seed < 16; seed++)
        {
            landingAngles.Add(Run(seed).Throws[0].LandedAngleDegrees);
        }

        Assert.True(landingAngles.Count > 8, $"Ожидался разброс угла по сидам, получено {landingAngles.Count}.");
    }

    [Fact]
    public void Throw_SanitizesNonFiniteAndOutOfRangeInputs()
    {
        DartsGame game = DartsGame.Create(7UL);
        DartsThrowResult nan = game.Throw(double.NaN, double.NaN);
        Assert.Equal(0.0, nan.Throw.AimAngleDegrees);
        Assert.Equal(0.0, nan.Throw.Power);
        Assert.InRange(nan.Throw.LandedRadius, 0.0, DartsRules.RadialJitter);
        Assert.Equal(DartRing.InnerBull, nan.Throw.Segment.Ring);

        DartsThrowResult over = game.Throw(9999.0, 5.0);
        Assert.InRange(over.Throw.AimAngleDegrees, 0.0, 360.0);
        Assert.Equal(1.0, over.Throw.Power);
        Assert.True(over.Throw.LandedRadius > 1.0);
        Assert.Equal(DartRing.Miss, over.Throw.Segment.Ring);

        DartsThrowResult under = game.Throw(-731.0, -3.0);
        Assert.Equal(0.0, under.Throw.Power);
        Assert.InRange(under.Throw.AimAngleDegrees, 0.0, 360.0);
        Assert.True(double.IsFinite(under.Throw.LandedAngleDegrees));
        Assert.True(double.IsFinite(under.Throw.LandedRadius));

        DartsThrowResult infinity = game.Throw(double.PositiveInfinity, double.NegativeInfinity);
        Assert.Equal(0.0, infinity.Throw.AimAngleDegrees);
        Assert.Equal(0.0, infinity.Throw.Power);
    }

    [Fact]
    public void Create_InvalidArguments_Throw_AndRestartResetsSeries()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DartsGame.Create(1UL, dartsPerTurn: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => DartsGame.Create(1UL, dartsPerTurn: 11));
        Assert.Throws<ArgumentOutOfRangeException>(() => DartsGame.Create(1UL, turnTarget: -1));

        DartsGame game = DartsGame.Create(5UL);
        DartsThrowResult r1 = game.Throw(0.0, 0.5);
        DartsThrowResult r2 = r1.Next.Throw(0.0, 0.5);
        DartsThrowResult r3 = r2.Next.Throw(0.0, 0.5);
        Assert.Equal(180, r3.Next.BestTurnScore);

        DartsGame restarted = r3.Next.Restart(99UL);
        Assert.Equal(99UL, restarted.Seed);
        Assert.Equal(1, restarted.TurnNumber);
        Assert.Equal(0, restarted.DartsThrownInTurn);
        Assert.Equal(0, restarted.TurnsCompleted);
        Assert.Equal(0, restarted.TotalScore);
        Assert.Equal(0, restarted.BestTurnScore);
    }

    [Fact]
    public void Darts_IsCultureInvariant()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            string baseline = RunCultureScript(CultureInfo.InvariantCulture);
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            Assert.Equal(baseline, RunCultureScript(CultureInfo.InvariantCulture));
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Assert.Equal(baseline, RunCultureScript(CultureInfo.InvariantCulture));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    private static string RunCultureScript(CultureInfo culture)
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = culture;
        try
        {
            DartsGame game = DartsGame.Create(0xDA275UL);
            var parts = new List<string>();
            double[] aims = { 0.0, 0.0, 0.0, 18.0, 54.0, 126.0 };
            double[] powers = { 0.5, 0.5, 0.5, 0.65, 0.65, 0.65 };
            for (int i = 0; i < aims.Length; i++)
            {
                DartsThrowResult result = game.Throw(aims[i], powers[i]);
                game = result.Next;
                parts.Add(
                    $"{result.Throw.Segment.Sector}/{result.Throw.Segment.Ring}/{result.Throw.Points}/"
                    + $"{result.Throw.TurnScore.ToString("R", CultureInfo.InvariantCulture)}/{result.Throw.Outcome}/{game.TotalScore}");
            }

            return string.Join(";", parts);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}
