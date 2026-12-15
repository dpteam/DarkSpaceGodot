using System;
using System.Collections.Generic;
using DarkSpace.Core.Minigames;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты сессионного счёта и детерминированных сидов аркадного автомата.</summary>
public sealed class MinigamesSessionTests
{
    [Fact]
    public void ForGame_IsDeterministic_AndVariesByKindRoundAndRoot()
    {
        const ulong root = 0x1234567890ABCDEFUL;
        foreach (ArcadeGameKind kind in Enum.GetValues<ArcadeGameKind>())
        {
            ulong first = ArcadeSeeds.ForGame(root, kind, 0);
            ulong second = ArcadeSeeds.ForGame(root, kind, 0);
            Assert.Equal(first, second);
            Assert.NotEqual(first, ArcadeSeeds.ForGame(root, kind, 1));
            Assert.NotEqual(first, ArcadeSeeds.ForGame(root + 1, kind, 0));
            // Отрицательный номер партии зажимается в 0 и даёт тот же сид.
            Assert.Equal(first, ArcadeSeeds.ForGame(root, kind, -1));
        }

        var seeds = new HashSet<ulong>
        {
            ArcadeSeeds.ForGame(root, ArcadeGameKind.Snake, 0),
            ArcadeSeeds.ForGame(root, ArcadeGameKind.Darts, 0),
            ArcadeSeeds.ForGame(root, ArcadeGameKind.Cards, 0),
        };
        Assert.Equal(3, seeds.Count);
        Assert.Equal(ArcadeSeeds.DefaultRootSeed, new ArcadeSession().RootSeed);
    }

    [Fact]
    public void NextSeed_IsDeterministicPerSession_AndIndependentPerGame()
    {
        var sessionA = new ArcadeSession(42UL);
        var sessionB = new ArcadeSession(42UL);
        ulong snake0 = sessionA.NextSeed(ArcadeGameKind.Snake);
        ulong snake1 = sessionA.NextSeed(ArcadeGameKind.Snake);
        ulong darts0 = sessionA.NextSeed(ArcadeGameKind.Darts);
        ulong cards0 = sessionA.NextSeed(ArcadeGameKind.Cards);

        Assert.Equal(ArcadeSeeds.ForGame(42UL, ArcadeGameKind.Snake, 0), snake0);
        Assert.Equal(ArcadeSeeds.ForGame(42UL, ArcadeGameKind.Snake, 1), snake1);
        Assert.Equal(ArcadeSeeds.ForGame(42UL, ArcadeGameKind.Darts, 0), darts0);
        Assert.Equal(ArcadeSeeds.ForGame(42UL, ArcadeGameKind.Cards, 0), cards0);
        Assert.NotEqual(snake0, snake1);

        Assert.Equal(snake0, sessionB.NextSeed(ArcadeGameKind.Snake));
        Assert.Equal(snake1, sessionB.NextSeed(ArcadeGameKind.Snake));
        Assert.Equal(darts0, sessionB.NextSeed(ArcadeGameKind.Darts));
        Assert.Equal(cards0, sessionB.NextSeed(ArcadeGameKind.Cards));

        Assert.Equal(2, sessionA.RoundsStarted(ArcadeGameKind.Snake));
        Assert.Equal(1, sessionA.RoundsStarted(ArcadeGameKind.Darts));
        Assert.Equal(1, sessionA.RoundsStarted(ArcadeGameKind.Cards));
    }

    [Fact]
    public void Records_KeepOnlyMaximums_AndResetClearsEverything()
    {
        var session = new ArcadeSession(7UL);
        Assert.Equal(0, session.SnakeBestScore);
        Assert.Equal(0, session.DartsBestTurn);
        Assert.Equal(0, session.CardsBestChips);

        session.RecordSnakeScore(30);
        session.RecordSnakeScore(10);
        session.RecordSnakeScore(50);
        session.RecordSnakeScore(-5);
        Assert.Equal(50, session.SnakeBestScore);

        session.RecordDartsTurn(60);
        session.RecordDartsTurn(59);
        session.RecordDartsTurn(120);
        Assert.Equal(120, session.DartsBestTurn);

        session.RecordCardsChips(90);
        session.RecordCardsChips(130);
        session.RecordCardsChips(100);
        Assert.Equal(130, session.CardsBestChips);

        session.NextSeed(ArcadeGameKind.Snake);
        session.NextSeed(ArcadeGameKind.Cards);
        session.Reset();
        Assert.Equal(0, session.SnakeBestScore);
        Assert.Equal(0, session.DartsBestTurn);
        Assert.Equal(0, session.CardsBestChips);
        Assert.Equal(0, session.RoundsStarted(ArcadeGameKind.Snake));
        Assert.Equal(0, session.RoundsStarted(ArcadeGameKind.Cards));
        Assert.Equal(7UL, session.RootSeed);
        Assert.Equal(ArcadeSeeds.ForGame(7UL, ArcadeGameKind.Snake, 0), session.NextSeed(ArcadeGameKind.Snake));

        session.RecordSnakeScore(40);
        session.Reset(99UL);
        Assert.Equal(99UL, session.RootSeed);
        Assert.Equal(0, session.SnakeBestScore);
        Assert.Equal(ArcadeSeeds.ForGame(99UL, ArcadeGameKind.Darts, 0), session.NextSeed(ArcadeGameKind.Darts));
    }

    [Fact]
    public void Games_CreatedFromSessionSeeds_AreReproducible()
    {
        var first = new ArcadeSession(0xCAFEUL);
        var second = new ArcadeSession(0xCAFEUL);

        SnakeGame snakeA = SnakeGame.Create(first.NextSeed(ArcadeGameKind.Snake));
        SnakeGame snakeB = SnakeGame.Create(second.NextSeed(ArcadeGameKind.Snake));
        Assert.Equal(snakeA.Food, snakeB.Food);
        Assert.Equal(snakeA.Body[0], snakeB.Body[0]);
        Assert.Equal(snakeA.Step().Head, snakeB.Step().Head);

        DartsGame dartsA = DartsGame.Create(first.NextSeed(ArcadeGameKind.Darts));
        DartsGame dartsB = DartsGame.Create(second.NextSeed(ArcadeGameKind.Darts));
        DartsThrowResult throwA = dartsA.Throw(0.0, 0.5);
        DartsThrowResult throwB = dartsB.Throw(0.0, 0.5);
        Assert.Equal(throwA.Throw, throwB.Throw);

        TwentyOneGame cardsA = TwentyOneGame.Create(first.NextSeed(ArcadeGameKind.Cards));
        TwentyOneGame cardsB = TwentyOneGame.Create(second.NextSeed(ArcadeGameKind.Cards));
        Assert.Equal(cardsA.PlayerCards, cardsB.PlayerCards);
        Assert.Equal(cardsA.DealerCards, cardsB.DealerCards);
        Assert.Equal(cardsA.Outcome, cardsB.Outcome);
    }
}
