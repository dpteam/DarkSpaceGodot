using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DarkSpace.Core.Minigames;
using DarkSpace.Core.Utils;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты детерминированного «Очко 21»: стоимость карт, колода, раздача, ходы, дилер, ставки, банкротство.</summary>
public sealed class MinigamesCardsTests
{
    private static PlayingCard Card(CardSuit suit, int rank) => new(suit, rank);

    [Fact]
    public void CardValues_Totals_AndBlackjackRules()
    {
        Assert.Equal(11, TwentyOneRules.CardValue(1));
        Assert.Equal(2, TwentyOneRules.CardValue(2));
        Assert.Equal(10, TwentyOneRules.CardValue(10));
        Assert.Equal(10, TwentyOneRules.CardValue(11));
        Assert.Equal(10, TwentyOneRules.CardValue(12));
        Assert.Equal(10, TwentyOneRules.CardValue(13));

        Assert.Equal(0, TwentyOneRules.Total(Array.Empty<PlayingCard>()));
        Assert.Equal(21, TwentyOneRules.Total(new[] { Card(CardSuit.Spades, 1), Card(CardSuit.Hearts, 13) }));
        Assert.Equal(12, TwentyOneRules.Total(new[] { Card(CardSuit.Spades, 1), Card(CardSuit.Hearts, 1) }));
        Assert.Equal(21, TwentyOneRules.Total(new[] { Card(CardSuit.Spades, 1), Card(CardSuit.Hearts, 1), Card(CardSuit.Clubs, 9) }));
        Assert.Equal(21, TwentyOneRules.Total(new[] { Card(CardSuit.Spades, 1), Card(CardSuit.Hearts, 5), Card(CardSuit.Clubs, 5) }));
        Assert.Equal(21, TwentyOneRules.Total(new[] { Card(CardSuit.Spades, 1), Card(CardSuit.Hearts, 1), Card(CardSuit.Clubs, 1), Card(CardSuit.Diamonds, 8) }));
        Assert.Equal(25, TwentyOneRules.Total(new[] { Card(CardSuit.Spades, 13), Card(CardSuit.Hearts, 12), Card(CardSuit.Clubs, 5) }));
        Assert.Equal(13, TwentyOneRules.Total(new[] { Card(CardSuit.Spades, 1), Card(CardSuit.Hearts, 13), Card(CardSuit.Clubs, 2) }));
        Assert.Equal(22, TwentyOneRules.Total(new[] { Card(CardSuit.Spades, 12), Card(CardSuit.Hearts, 12), Card(CardSuit.Clubs, 2) }));

        Assert.True(TwentyOneRules.IsBlackjack(new[] { Card(CardSuit.Spades, 1), Card(CardSuit.Hearts, 10) }));
        Assert.False(TwentyOneRules.IsBlackjack(new[] { Card(CardSuit.Spades, 1), Card(CardSuit.Hearts, 5), Card(CardSuit.Clubs, 5) }));
        Assert.False(TwentyOneRules.IsBlackjack(new[] { Card(CardSuit.Spades, 7), Card(CardSuit.Hearts, 7), Card(CardSuit.Clubs, 7) }));

        Assert.Equal("A", TwentyOneRules.RankLabel(1));
        Assert.Equal("10", TwentyOneRules.RankLabel(10));
        Assert.Equal("J", TwentyOneRules.RankLabel(11));
        Assert.Equal("Q", TwentyOneRules.RankLabel(12));
        Assert.Equal("K", TwentyOneRules.RankLabel(13));
        Assert.Equal("S", TwentyOneRules.SuitLetter(CardSuit.Spades));
        Assert.Equal("H", TwentyOneRules.SuitLetter(CardSuit.Hearts));
        Assert.Equal("D", TwentyOneRules.SuitLetter(CardSuit.Diamonds));
        Assert.Equal("C", TwentyOneRules.SuitLetter(CardSuit.Clubs));
    }

    [Fact]
    public void SettlementPayout_HandlesAllOutcomes()
    {
        Assert.Equal(25, TwentyOneRules.SettlementPayout(TwentyOneOutcome.PlayerBlackjack, 10));
        Assert.Equal(50, TwentyOneRules.SettlementPayout(TwentyOneOutcome.PlayerBlackjack, 20));
        Assert.Equal(20, TwentyOneRules.SettlementPayout(TwentyOneOutcome.PlayerWin, 10));
        Assert.Equal(20, TwentyOneRules.SettlementPayout(TwentyOneOutcome.DealerBust, 10));
        Assert.Equal(10, TwentyOneRules.SettlementPayout(TwentyOneOutcome.Push, 10));
        Assert.Equal(0, TwentyOneRules.SettlementPayout(TwentyOneOutcome.DealerWin, 10));
        Assert.Equal(0, TwentyOneRules.SettlementPayout(TwentyOneOutcome.PlayerBust, 10));
        Assert.Equal(0, TwentyOneRules.SettlementPayout(TwentyOneOutcome.None, 10));
        Assert.Equal(0, TwentyOneRules.SettlementPayout(TwentyOneOutcome.PlayerWin, 0));
        Assert.Equal(0, TwentyOneRules.SettlementPayout(TwentyOneOutcome.PlayerWin, -10));
    }

    [Fact]
    public void OrderedDeck_Has52UniqueCards_AndShuffleIsDeterministicPermutation()
    {
        PlayingCard[] ordered = TwentyOneRules.CreateOrderedDeck();
        Assert.Equal(52, ordered.Length);
        Assert.Equal(52, ordered.Distinct().Count());
        foreach (CardSuit suit in Enum.GetValues<CardSuit>())
        {
            int[] ranks = ordered.Where(card => card.Suit == suit).Select(card => card.Rank).OrderBy(rank => rank).ToArray();
            Assert.Equal(Enumerable.Range(1, 13).ToArray(), ranks);
        }

        var rngA = new DeterministicRandom(123UL);
        var rngB = new DeterministicRandom(123UL);
        PlayingCard[] shuffleA = TwentyOneRules.ShuffleDeck(rngA);
        PlayingCard[] shuffleB = TwentyOneRules.ShuffleDeck(rngB);
        Assert.Equal(shuffleA, shuffleB);
        Assert.Equal(rngA.State, rngB.State);
        Assert.Equal(52, shuffleA.Distinct().Count());
        Assert.NotEqual(ordered, shuffleA);

        var rngC = new DeterministicRandom(124UL);
        PlayingCard[] shuffleC = TwentyOneRules.ShuffleDeck(rngC);
        Assert.NotEqual(shuffleA, shuffleC);
        Assert.Throws<ArgumentNullException>(() => TwentyOneRules.ShuffleDeck(null!));
    }

    [Fact]
    public void Create_IsDeterministic_AndDealsTwoCardsToEach()
    {
        for (ulong seed = 0; seed < 12; seed++)
        {
            TwentyOneGame first = TwentyOneGame.Create(seed);
            TwentyOneGame second = TwentyOneGame.Create(seed);
            Assert.Equal(seed, first.Seed);
            Assert.Equal(first.RngState, second.RngState);
            Assert.Equal(first.Phase, second.Phase);
            Assert.Equal(first.Outcome, second.Outcome);
            Assert.Equal(first.Chips, second.Chips);
            Assert.Equal(first.Bet, second.Bet);
            Assert.Equal(first.RoundsPlayed, second.RoundsPlayed);
            Assert.Equal(100, first.BestChips);
            Assert.Equal(2, first.PlayerCards.Count);
            Assert.Equal(2, first.DealerCards.Count);
            Assert.Equal(48, first.Deck.Count);
            Assert.Equal(first.PlayerCards.ToArray(), second.PlayerCards.ToArray());
            Assert.Equal(first.DealerCards.ToArray(), second.DealerCards.ToArray());
            Assert.Equal(first.Deck.Take(10).ToArray(), second.Deck.Take(10).ToArray());
            Assert.Equal(100 - first.Bet, first.Chips);
            Assert.Equal(52, first.PlayerCards.Concat(first.DealerCards).Concat(first.Deck).Distinct().Count());

            if (first.Phase == TwentyOnePhase.PlayerTurn)
            {
                Assert.Equal(TwentyOneOutcome.None, first.Outcome);
                Assert.True(first.DealerHoleHidden);
                Assert.Equal(TwentyOneRules.CardValue(first.DealerCards[0].Rank), first.DealerVisibleTotal);
                Assert.False(TwentyOneRules.IsBlackjack(first.PlayerCards));
                Assert.False(TwentyOneRules.IsBlackjack(first.DealerCards));
            }
            else
            {
                Assert.Equal(TwentyOnePhase.RoundOver, first.Phase);
                Assert.NotEqual(TwentyOneOutcome.None, first.Outcome);
                Assert.False(first.DealerHoleHidden);
                Assert.Equal(first.DealerTotal, first.DealerVisibleTotal);
                Assert.Equal(1, first.RoundsPlayed);
                Assert.Equal(1, first.Wins + first.Losses + first.Pushes);
                Assert.Equal(100 - first.Bet + TwentyOneRules.SettlementPayout(first.Outcome, first.Bet), first.Chips);
                Assert.Equal(first.Chips, first.BestChips);
            }
        }
    }

    [Fact]
    public void InitialDeals_VaryWithSeed()
    {
        var deals = new HashSet<string>();
        for (ulong seed = 0; seed < 24; seed++)
        {
            TwentyOneGame game = TwentyOneGame.Create(seed);
            string key = string.Join(",", game.PlayerCards.Concat(game.DealerCards).Select(card => $"{card.Suit}{card.Rank}"));
            deals.Add(key);
        }

        Assert.True(deals.Count > 12, $"Ожидалось разнообразие раздач, получено {deals.Count}.");
    }

    [Fact]
    public void Create_InvalidStartingChips_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TwentyOneGame.Create(1UL, startingChips: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => TwentyOneGame.Create(1UL, startingChips: TwentyOneRules.MinBet - 1));
        TwentyOneGame clampedLow = TwentyOneGame.Create(1UL, startingChips: 100, bet: 1);
        Assert.Equal(TwentyOneRules.MinBet, clampedLow.Bet);
        TwentyOneGame clampedHigh = TwentyOneGame.Create(1UL, startingChips: 100, bet: 999);
        Assert.Equal(TwentyOneRules.MaxBet, clampedHigh.Bet);
    }

    [Fact]
    public void Stand_RevealsDealer_DrawsTo17_AndSettlesChips()
    {
        ulong seed = FindSeed(game => game.Phase == TwentyOnePhase.PlayerTurn);
        TwentyOneGame game = TwentyOneGame.Create(seed);
        Assert.Equal(90, game.Chips);
        int playerTotal = game.PlayerTotal;

        TwentyOneGame settled = game.Stand();
        Assert.Equal(TwentyOnePhase.RoundOver, settled.Phase);
        Assert.False(settled.DealerHoleHidden);
        Assert.Equal(settled.DealerTotal, settled.DealerVisibleTotal);
        Assert.Equal(1, settled.RoundsPlayed);
        Assert.Equal(1, settled.Wins + settled.Losses + settled.Pushes);
        Assert.Equal(game.Deck.Count + game.DealerCards.Count - settled.DealerCards.Count, settled.Deck.Count);
        Assert.True(settled.DealerTotal >= TwentyOneRules.DealerStandTotal || settled.DealerTotal > TwentyOneRules.Blackjack);
        Assert.True(settled.DealerCards.Count >= 2);

        TwentyOneOutcome expected;
        if (settled.DealerTotal > TwentyOneRules.Blackjack)
        {
            expected = TwentyOneOutcome.DealerBust;
        }
        else if (playerTotal > settled.DealerTotal)
        {
            expected = TwentyOneOutcome.PlayerWin;
        }
        else if (playerTotal < settled.DealerTotal)
        {
            expected = TwentyOneOutcome.DealerWin;
        }
        else
        {
            expected = TwentyOneOutcome.Push;
        }

        Assert.Equal(expected, settled.Outcome);
        int payout = TwentyOneRules.SettlementPayout(expected, 10);
        Assert.Equal(90 + payout, settled.Chips);
        Assert.Equal(Math.Max(100, settled.Chips), settled.BestChips);
        Assert.True(settled.CanNextRound);
        Assert.False(settled.IsBankrupt);
        Assert.Same(settled, settled.Stand());
        Assert.Same(settled, settled.Hit());
    }

    [Fact]
    public void Stand_OutcomeDistribution_CoversWinsLossesPushes_OverManySeeds()
    {
        var outcomes = new HashSet<TwentyOneOutcome>();
        for (ulong seed = 0; seed < 400; seed++)
        {
            TwentyOneGame game = TwentyOneGame.Create(seed);
            if (game.Phase == TwentyOnePhase.PlayerTurn)
            {
                game = game.Stand();
            }

            outcomes.Add(game.Outcome);
            Assert.InRange(game.Chips, 0, 200);
            Assert.Equal(Math.Max(100, game.Chips), game.BestChips);
        }

        Assert.Contains(TwentyOneOutcome.PlayerWin, outcomes);
        Assert.Contains(TwentyOneOutcome.DealerWin, outcomes);
        Assert.Contains(TwentyOneOutcome.Push, outcomes);
        Assert.Contains(TwentyOneOutcome.DealerBust, outcomes);
    }

    [Fact]
    public void Hit_BustsAbove21_AndSettlesAsLossWithoutDealerDraw()
    {
        ulong? bustSeed = null;
        TwentyOneGame bust = null!;
        for (ulong seed = 0; seed < 1000; seed++)
        {
            TwentyOneGame game = TwentyOneGame.Create(seed);
            if (game.Phase != TwentyOnePhase.PlayerTurn)
            {
                continue;
            }

            TwentyOneGame played = game;
            while (played.Phase == TwentyOnePhase.PlayerTurn)
            {
                played = played.Hit();
            }

            if (played.Outcome == TwentyOneOutcome.PlayerBust)
            {
                bustSeed = seed;
                bust = played;
                break;
            }
        }

        Assert.NotNull(bustSeed);
        Assert.Equal(TwentyOneOutcome.PlayerBust, bust.Outcome);
        Assert.True(bust.PlayerTotal > 21);
        Assert.Equal(TwentyOnePhase.RoundOver, bust.Phase);
        Assert.Equal(90, bust.Chips);
        Assert.Equal(1, bust.Losses);
        Assert.Equal(1, bust.RoundsPlayed);
        Assert.Equal(2, bust.DealerCards.Count);
        Assert.Equal(100, bust.BestChips);
        Assert.Same(bust, bust.Hit());
        Assert.Same(bust, bust.Stand());
    }

    [Fact]
    public void HitThenStand_IsDeterministic_ForSameSeedAndActions()
    {
        for (ulong seed = 0; seed < 10; seed++)
        {
            TwentyOneGame first = TwentyOneGame.Create(seed);
            TwentyOneGame second = TwentyOneGame.Create(seed);
            for (int step = 0; step < 8 && first.Phase == TwentyOnePhase.PlayerTurn; step++)
            {
                if (first.PlayerTotal < 15)
                {
                    first = first.Hit();
                    second = second.Hit();
                }
                else
                {
                    first = first.Stand();
                    second = second.Stand();
                }

                Assert.Equal(first.Phase, second.Phase);
                Assert.Equal(first.PlayerTotal, second.PlayerTotal);
                Assert.Equal(first.DealerTotal, second.DealerTotal);
                Assert.Equal(first.Chips, second.Chips);
                Assert.Equal(first.Outcome, second.Outcome);
                Assert.Equal(first.PlayerCards.ToArray(), second.PlayerCards.ToArray());
                Assert.Equal(first.DealerCards.ToArray(), second.DealerCards.ToArray());
            }

            Assert.Equal(TwentyOnePhase.RoundOver, first.Phase);
        }
    }

    [Fact]
    public void NaturalBlackjacks_ArePaidCorrectly_IncludingBothBlackjacksPush()
    {
        ulong? playerOnly = null;
        ulong? dealerOnly = null;
        ulong? both = null;
        for (ulong seed = 0; seed < 20000 && (playerOnly is null || dealerOnly is null || both is null); seed++)
        {
            TwentyOneGame game = TwentyOneGame.Create(seed);
            if (game.Phase == TwentyOnePhase.RoundOver)
            {
                if (game.Outcome == TwentyOneOutcome.PlayerBlackjack && playerOnly is null)
                {
                    Assert.Equal(115, game.Chips);
                    Assert.Equal(115, game.BestChips);
                    Assert.Equal(1, game.Wins);
                    Assert.Equal(0, game.Losses);
                    Assert.Equal(0, game.Pushes);
                    Assert.Equal(1, game.RoundsPlayed);
                    Assert.True(TwentyOneRules.IsBlackjack(game.PlayerCards));
                    Assert.False(TwentyOneRules.IsBlackjack(game.DealerCards));
                    Assert.Equal(2, game.DealerCards.Count);
                    playerOnly = seed;
                }
                else if (game.Outcome == TwentyOneOutcome.Push && TwentyOneRules.IsBlackjack(game.PlayerCards) && TwentyOneRules.IsBlackjack(game.DealerCards))
                {
                    Assert.Equal(100, game.Chips);
                    Assert.Equal(100, game.BestChips);
                    Assert.Equal(1, game.Pushes);
                    Assert.Equal(0, game.Wins);
                    Assert.Equal(0, game.Losses);
                    both = seed;
                }
                else if (game.Outcome == TwentyOneOutcome.DealerWin
                    && TwentyOneRules.IsBlackjack(game.DealerCards)
                    && !TwentyOneRules.IsBlackjack(game.PlayerCards))
                {
                    Assert.Equal(90, game.Chips);
                    Assert.Equal(100, game.BestChips);
                    Assert.Equal(1, game.Losses);
                    Assert.Equal(0, game.Wins);
                    Assert.Equal(0, game.Pushes);
                    dealerOnly = seed;
                }
            }
        }

        Assert.NotNull(playerOnly);
        Assert.NotNull(dealerOnly);
        Assert.NotNull(both);
    }

    [Fact]
    public void SetBet_IsClamped_OnlyAtRoundOver_AndNextRoundUsesIt()
    {
        ulong seed = FindSeed(game => game.Phase == TwentyOnePhase.PlayerTurn);
        TwentyOneGame inTurn = TwentyOneGame.Create(seed);
        Assert.Same(inTurn, inTurn.SetBet(30));

        TwentyOneGame over = inTurn.Stand();
        TwentyOneGame raised = over.SetBet(999);
        Assert.Equal(Math.Min(TwentyOneRules.MaxBet, over.Chips), raised.Bet);
        TwentyOneGame lowered = raised.SetBet(-100);
        Assert.Equal(TwentyOneRules.MinBet, lowered.Bet);
        TwentyOneGame chosen = raised.SetBet(20);
        Assert.Equal(20, chosen.Bet);
        Assert.Equal(over.Chips, chosen.Chips);
        Assert.Equal(over.Outcome, chosen.Outcome);

        int chipsBefore = chosen.Chips;
        TwentyOneGame next = chosen.NextRound();
        Assert.Equal(20, next.Bet);
        Assert.Equal(
            next.Outcome == TwentyOneOutcome.None ? chipsBefore - 20 : chipsBefore - 20 + TwentyOneRules.SettlementPayout(next.Outcome, 20),
            next.Chips);
        Assert.Equal(2, next.PlayerCards.Count);
        Assert.Equal(2, next.DealerCards.Count);

        // Ставка не может превысить банк: при 15 фишках максимум = 15.
        ulong lowSeed = 0;
        TwentyOneGame low = null!;
        for (ulong candidate = 0; candidate < 5000; candidate++)
        {
            TwentyOneGame probe = TwentyOneGame.Create(candidate, startingChips: 15, bet: 15);
            if (probe.Phase == TwentyOnePhase.PlayerTurn)
            {
                lowSeed = candidate;
                low = probe;
                break;
            }
        }

        Assert.Equal(15, low.Bet);
        Assert.Equal(0, low.Chips);
        Assert.Equal(0, low.SetBet(50).Chips);
        Assert.Equal(15, low.SetBet(50).Bet);
        TwentyOneGame afterLow = low.Stand();
        if (afterLow.CanNextRound)
        {
            Assert.True(afterLow.Bet <= afterLow.Chips);
            Assert.True(afterLow.NextRound().Chips >= 0);
        }

        Assert.True(lowSeed < 5000);
    }

    [Fact]
    public void Bankrupt_BlocksNextRoundAndSetBet_UntilRestart()
    {
        TwentyOneGame? bankrupt = null;
        ulong bankruptSeed = 0;
        for (ulong seed = 0; seed < 2000; seed++)
        {
            TwentyOneGame game = TwentyOneGame.Create(seed, startingChips: 10, bet: 10);
            if (game.Phase == TwentyOnePhase.PlayerTurn)
            {
                game = game.Stand();
            }

            if (game.IsBankrupt)
            {
                bankrupt = game;
                bankruptSeed = seed;
                break;
            }
        }

        Assert.NotNull(bankrupt);
        Assert.Equal(0, bankrupt!.Chips);
        Assert.False(bankrupt.CanNextRound);
        Assert.Same(bankrupt, bankrupt.NextRound());
        Assert.Same(bankrupt, bankrupt.SetBet(10));
        Assert.Equal(0, bankrupt.Chips);
        Assert.Equal(1, bankrupt.RoundsPlayed);

        ulong restartSeed = 7000UL + bankruptSeed;
        TwentyOneGame restarted = bankrupt.Restart(restartSeed);
        Assert.Equal(restartSeed, restarted.Seed);
        Assert.Equal(0, restarted.RoundsPlayed);
        Assert.Equal(0, restarted.Wins);
        Assert.Equal(0, restarted.Losses);
        Assert.Equal(0, restarted.Pushes);
        Assert.Equal(100, restarted.BestChips);
        Assert.Equal(TwentyOneRules.DefaultBet, restarted.Bet);
        Assert.Equal(TwentyOneRules.StartingChips - TwentyOneRules.DefaultBet, restarted.Chips);
        Assert.Equal(2, restarted.PlayerCards.Count);
        Assert.Equal(2, restarted.DealerCards.Count);
    }

    [Fact]
    public void LongSessionAcrossSeeds_KeepsInvariants()
    {
        int settledRounds = 0;
        for (ulong seed = 0; seed < 24; seed++)
        {
            TwentyOneGame game = TwentyOneGame.Create(seed);
            for (int round = 0; round < 30; round++)
            {
                if (game.Phase == TwentyOnePhase.RoundOver)
                {
                    if (!game.CanNextRound)
                    {
                        break;
                    }

                    game = game.NextRound();
                }

                for (int hit = 0; hit < 12 && game.Phase == TwentyOnePhase.PlayerTurn && game.PlayerTotal < 15; hit++)
                {
                    game = game.Hit();
                }

                if (game.Phase == TwentyOnePhase.PlayerTurn)
                {
                    game = game.Stand();
                }

                settledRounds++;
                Assert.Equal(TwentyOnePhase.RoundOver, game.Phase);
                Assert.NotEqual(TwentyOneOutcome.None, game.Outcome);
                Assert.InRange(game.Chips, 0, 100000);
                Assert.True(game.BestChips >= game.Chips);
                Assert.True(game.BestChips >= 100);
                Assert.Equal(game.RoundsPlayed, game.Wins + game.Losses + game.Pushes);
                Assert.True(game.Deck.Count >= 0);
                // Колода — это колода текущей «тузы»: без дублей внутри себя (после пересборки
                // на столе могут быть карты из прежней колоды, как в реальном шузе).
                Assert.Equal(
                    game.Deck.Count,
                    game.Deck.Select(card => (card.Suit, card.Rank)).Distinct().Count());
                Assert.All(game.PlayerCards.Concat(game.DealerCards), card =>
                {
                    Assert.InRange(card.Rank, 1, TwentyOneRules.RanksPerSuit);
                    Assert.True(Enum.IsDefined(card.Suit));
                });
                Assert.InRange(game.PlayerTotal, 4, 40);
                Assert.InRange(game.DealerTotal, 4, 40);
                Assert.Equal(game.DealerTotal, game.DealerVisibleTotal);
                Assert.True(game.Chips >= TwentyOneRules.MinBet || game.IsBankrupt);
            }
        }

        Assert.True(settledRounds > 300);
    }

    [Fact]
    public void Cards_IsCultureInvariant()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            string baseline = RunCultureScript(CultureInfo.InvariantCulture);
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            Assert.Equal(baseline, RunCultureScript(CultureInfo.InvariantCulture));
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Assert.Equal(baseline, RunCultureScript(CultureInfo.InvariantCulture));
            CultureInfo.CurrentCulture = new CultureInfo("ar-SA");
            Assert.Equal(baseline, RunCultureScript(CultureInfo.InvariantCulture));
            for (int rank = 1; rank <= 13; rank++)
            {
                string label = TwentyOneRules.RankLabel(rank);
                Assert.All(label, ch => Assert.True((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9'), $"Не ASCII-метка: {label}"));
            }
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
            var parts = new List<string>();
            for (ulong seed = 0; seed < 8; seed++)
            {
                TwentyOneGame game = TwentyOneGame.Create(seed);
                for (int round = 0; round < 4; round++)
                {
                    if (game.Phase == TwentyOnePhase.RoundOver)
                    {
                        if (!game.CanNextRound)
                        {
                            break;
                        }

                        if (game.Chips > 40)
                        {
                            game = game.SetBet(30);
                        }

                        game = game.NextRound();
                    }

                    if (game.Phase == TwentyOnePhase.PlayerTurn && game.PlayerTotal < 14)
                    {
                        game = game.Hit();
                    }

                    if (game.Phase == TwentyOnePhase.PlayerTurn)
                    {
                        game = game.Stand();
                    }

                    string hand = string.Join(" ", game.PlayerCards.Select(card => TwentyOneRules.RankLabel(card.Rank) + TwentyOneRules.SuitLetter(card.Suit)));
                    string dealer = string.Join(" ", game.DealerCards.Select(card => TwentyOneRules.RankLabel(card.Rank) + TwentyOneRules.SuitLetter(card.Suit)));
                    parts.Add($"{seed}:{round}:{hand}:{dealer}:{game.PlayerTotal}:{game.DealerTotal}:{game.Outcome}:{game.Chips}:{game.BestChips}");
                }
            }

            return string.Join(";", parts);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    private static ulong FindSeed(Func<TwentyOneGame, bool> predicate, int maxSeeds = 5000)
    {
        for (ulong seed = 0; seed < (ulong)maxSeeds; seed++)
        {
            if (predicate(TwentyOneGame.Create(seed)))
            {
                return seed;
            }
        }

        throw new InvalidOperationException("Не найден подходящий сид для теста.");
    }
}
