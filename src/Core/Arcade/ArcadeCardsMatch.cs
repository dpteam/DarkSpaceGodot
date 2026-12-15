using System;
using System.Collections.Generic;
using DarkSpace.Core.Minigames;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Arcade;

/// <summary>
/// Детерминированный матч «Очко 21» на 2–4 игроков: общий стол, поочерёдные ходы «взять/хватит»
/// в сессионных фишках, окно ставок между раундами и <see cref="ArcadeTableRules.CardsRounds"/>
/// раунда. У каждого места своя детерминированная рука против дилера «Архитектор-16»;
/// побеждает наибольший банк фишек.
/// </summary>
internal sealed class ArcadeCardsMatch : IArcadeMatch
{
    private readonly List<SeatState> _seats = new();
    private int _roundIndex;
    private bool _betting;
    private bool _finished;
    private int _activeIndex = -1;
    private int _turnTimerMs;
    private int _bettingTimerMs;

    public ArcadeCardsMatch(IReadOnlyList<ArcadeParticipant> participants, ulong matchSeed)
    {
        for (int i = 0; i < participants.Count; i++)
        {
            ArcadeParticipant participant = participants[i];
            ulong seatSeed = SeedHelper.Combine(
                matchSeed,
                "arcade-cards-mp",
                unchecked((ulong)participant.SeatIndex));
            TwentyOneGame game = TwentyOneGame.Create(
                seatSeed,
                TwentyOneRules.StartingChips,
                TwentyOneRules.DefaultBet);
            _seats.Add(new SeatState(
                participant.SeatIndex,
                participant.PlayerId,
                game,
                participant.Connected));
        }

        BeginPlayingStage();
    }

    public bool IsFinished => _finished || _seats.Count == 0;

    public int ActivePlayerId => !IsFinished && !_betting && _activeIndex >= 0
        ? _seats[_activeIndex].PlayerId
        : 0;

    public bool BettingOpen => _betting && !IsFinished;

    public int RoundIndex => Math.Min(_roundIndex, ArcadeTableRules.CardsRounds);

    public int RoundCount => ArcadeTableRules.CardsRounds;

    public int TimerMs
    {
        get
        {
            if (IsFinished)
            {
                return 0;
            }

            if (_betting)
            {
                return Math.Max(0, ArcadeTableRules.BettingTimeoutMs - _bettingTimerMs);
            }

            return _activeIndex >= 0 ? Math.Max(0, ArcadeTableRules.TurnTimeoutMs - _turnTimerMs) : 0;
        }
    }

    public bool TryInput(int playerId, ArcadeInputAction action, double value, double value2, out string error)
    {
        error = string.Empty;
        if (IsFinished)
        {
            error = ArcadeErrors.WrongPhase;
            return false;
        }

        SeatState? seat = FindSeat(playerId);
        if (seat is null || !seat.Connected)
        {
            error = ArcadeErrors.Forbidden;
            return false;
        }

        if (_betting)
        {
            return TryBettingInput(seat, action, out error);
        }

        if (action is not (ArcadeInputAction.CardsHit or ArcadeInputAction.CardsStand))
        {
            error = ArcadeErrors.Invalid;
            return false;
        }

        if (_activeIndex < 0 || _seats[_activeIndex].PlayerId != playerId)
        {
            error = ArcadeErrors.NotYourTurn;
            return false;
        }

        if (seat.Game.Phase != TwentyOnePhase.PlayerTurn)
        {
            error = ArcadeErrors.WrongPhase;
            return false;
        }

        seat.Game = action == ArcadeInputAction.CardsHit ? seat.Game.Hit() : seat.Game.Stand();
        _turnTimerMs = 0;
        if (seat.Game.Phase != TwentyOnePhase.PlayerTurn)
        {
            AdvanceTurn();
        }

        return true;
    }

    public bool Advance(int elapsedMs)
    {
        if (elapsedMs <= 0 || IsFinished)
        {
            return false;
        }

        if (_betting)
        {
            _bettingTimerMs += elapsedMs;
            if (_bettingTimerMs >= ArcadeTableRules.BettingTimeoutMs)
            {
                StartNextRound();
                return true;
            }

            return false;
        }

        bool changed = false;
        int guard = 0;
        while (!IsFinished && !_betting && _activeIndex >= 0 && !_seats[_activeIndex].Connected && guard < 16)
        {
            SeatState disconnected = _seats[_activeIndex];
            if (disconnected.Game.Phase == TwentyOnePhase.PlayerTurn)
            {
                disconnected.Game = disconnected.Game.Stand();
            }

            changed = true;
            AdvanceTurn();
            guard++;
        }

        if (IsFinished || _betting || _activeIndex < 0)
        {
            return changed;
        }

        _turnTimerMs += elapsedMs;
        if (_turnTimerMs >= ArcadeTableRules.TurnTimeoutMs)
        {
            SeatState active = _seats[_activeIndex];
            if (active.Game.Phase == TwentyOnePhase.PlayerTurn)
            {
                active.Game = active.Game.Stand();
                changed = true;
            }

            _turnTimerMs = 0;
            AdvanceTurn();
        }

        return changed;
    }

    public bool MarkDisconnected(int playerId)
    {
        SeatState? seat = FindSeat(playerId);
        if (seat is null || !seat.Connected)
        {
            return false;
        }

        seat.Connected = false;
        return true;
    }

    public List<ArcadeCardsSeatView> BuildCardsViews()
    {
        var views = new List<ArcadeCardsSeatView>(_seats.Count);
        for (int i = 0; i < _seats.Count; i++)
        {
            SeatState seat = _seats[i];
            TwentyOneGame game = seat.Game;
            var playerCards = new List<ArcadeCardView>(game.PlayerCards.Count);
            for (int c = 0; c < game.PlayerCards.Count; c++)
            {
                PlayingCard card = game.PlayerCards[c];
                playerCards.Add(new ArcadeCardView { Suit = (int)card.Suit, Rank = card.Rank });
            }

            var dealerCards = new List<ArcadeCardView>(game.DealerCards.Count);
            int visibleDealerCards = game.DealerHoleHidden
                ? Math.Min(1, game.DealerCards.Count)
                : game.DealerCards.Count;
            for (int c = 0; c < visibleDealerCards; c++)
            {
                PlayingCard card = game.DealerCards[c];
                dealerCards.Add(new ArcadeCardView { Suit = (int)card.Suit, Rank = card.Rank });
            }

            views.Add(new ArcadeCardsSeatView
            {
                SeatIndex = seat.SeatIndex,
                PlayerId = seat.PlayerId,
                Chips = game.Chips,
                Bet = game.Bet,
                Phase = (int)game.Phase,
                Outcome = (int)game.Outcome,
                DealerHoleHidden = game.DealerHoleHidden,
                PlayerTotal = game.PlayerTotal,
                DealerVisibleTotal = game.DealerVisibleTotal,
                RoundsPlayed = game.RoundsPlayed,
                IsBankrupt = game.IsBankrupt,
                PlayerCards = playerCards,
                DealerCards = dealerCards,
            });
        }

        return views;
    }

    public int[] GetWinners()
    {
        var candidates = ConnectedSeats();
        if (candidates.Count == 0)
        {
            candidates.AddRange(_seats);
        }

        if (candidates.Count == 0)
        {
            return Array.Empty<int>();
        }

        int best = int.MinValue;
        for (int i = 0; i < candidates.Count; i++)
        {
            best = Math.Max(best, candidates[i].Game.Chips);
        }

        var winners = new List<int>();
        for (int i = 0; i < candidates.Count; i++)
        {
            if (candidates[i].Game.Chips == best)
            {
                winners.Add(candidates[i].PlayerId);
            }
        }

        return winners.ToArray();
    }

    public List<ArcadeResultScoreView> BuildResultScores(IReadOnlyList<ArcadeSeat> tableSeats)
    {
        var result = new List<ArcadeResultScoreView>(_seats.Count);
        for (int i = 0; i < _seats.Count; i++)
        {
            SeatState seat = _seats[i];
            result.Add(new ArcadeResultScoreView
            {
                PlayerId = seat.PlayerId,
                Name = FindName(tableSeats, seat.PlayerId),
                Score = seat.Game.Chips,
            });
        }

        return result;
    }

    private bool TryBettingInput(SeatState seat, ArcadeInputAction action, out string error)
    {
        error = string.Empty;
        if (seat.Game.Phase != TwentyOnePhase.RoundOver || seat.Game.Chips < TwentyOneRules.MinBet)
        {
            error = ArcadeErrors.Forbidden;
            return false;
        }

        switch (action)
        {
            case ArcadeInputAction.CardsBetUp:
                seat.Game = seat.Game.SetBet(seat.Game.Bet + TwentyOneRules.BetStep);
                return true;

            case ArcadeInputAction.CardsBetDown:
                seat.Game = seat.Game.SetBet(seat.Game.Bet - TwentyOneRules.BetStep);
                return true;

            case ArcadeInputAction.CardsDeal:
                seat.ReadyForDeal = true;
                if (AllReadyToDeal())
                {
                    StartNextRound();
                }

                return true;

            default:
                error = ArcadeErrors.Invalid;
                return false;
        }
    }

    private void BeginPlayingStage()
    {
        _betting = false;
        _bettingTimerMs = 0;
        _turnTimerMs = 0;
        _activeIndex = -1;
        for (int i = 0; i < _seats.Count; i++)
        {
            if (_seats[i].Game.Phase == TwentyOnePhase.PlayerTurn)
            {
                _activeIndex = i;
                return;
            }
        }

        OnRoundComplete();
    }

    private void AdvanceTurn()
    {
        _turnTimerMs = 0;
        if (_activeIndex < 0)
        {
            return;
        }

        for (int i = _activeIndex + 1; i < _seats.Count; i++)
        {
            if (_seats[i].Game.Phase == TwentyOnePhase.PlayerTurn)
            {
                _activeIndex = i;
                return;
            }
        }

        _activeIndex = -1;
        OnRoundComplete();
    }

    private void OnRoundComplete()
    {
        if (_finished)
        {
            return;
        }

        if (_roundIndex + 1 >= ArcadeTableRules.CardsRounds)
        {
            FinishMatch();
            return;
        }

        int solventConnected = 0;
        for (int i = 0; i < _seats.Count; i++)
        {
            SeatState seat = _seats[i];
            if (seat.Connected && seat.Game.Chips >= TwentyOneRules.MinBet)
            {
                solventConnected++;
            }
        }

        if (solventConnected <= 1)
        {
            FinishMatch();
            return;
        }

        _roundIndex++;
        _betting = true;
        _bettingTimerMs = 0;
        _turnTimerMs = 0;
        _activeIndex = -1;
        for (int i = 0; i < _seats.Count; i++)
        {
            _seats[i].ReadyForDeal = false;
        }
    }

    private void FinishMatch()
    {
        _finished = true;
        _betting = false;
        _activeIndex = -1;
    }

    private bool AllReadyToDeal()
    {
        int count = 0;
        for (int i = 0; i < _seats.Count; i++)
        {
            SeatState seat = _seats[i];
            if (!seat.Connected || seat.Game.Phase != TwentyOnePhase.RoundOver || seat.Game.Chips < TwentyOneRules.MinBet)
            {
                continue;
            }

            count++;
            if (!seat.ReadyForDeal)
            {
                return false;
            }
        }

        return count > 0;
    }

    private void StartNextRound()
    {
        for (int i = 0; i < _seats.Count; i++)
        {
            SeatState seat = _seats[i];
            seat.ReadyForDeal = false;
            if (seat.Connected && seat.Game.Phase == TwentyOnePhase.RoundOver && seat.Game.Chips >= TwentyOneRules.MinBet)
            {
                seat.Game = seat.Game.NextRound();
            }
        }

        _betting = false;
        _bettingTimerMs = 0;
        _turnTimerMs = 0;
        _activeIndex = -1;
        for (int i = 0; i < _seats.Count; i++)
        {
            if (_seats[i].Game.Phase == TwentyOnePhase.PlayerTurn)
            {
                _activeIndex = i;
                return;
            }
        }

        OnRoundComplete();
    }

    private List<SeatState> ConnectedSeats()
    {
        var result = new List<SeatState>();
        for (int i = 0; i < _seats.Count; i++)
        {
            if (_seats[i].Connected)
            {
                result.Add(_seats[i]);
            }
        }

        return result;
    }

    private SeatState? FindSeat(int playerId)
    {
        for (int i = 0; i < _seats.Count; i++)
        {
            if (_seats[i].PlayerId == playerId)
            {
                return _seats[i];
            }
        }

        return null;
    }

    private static string FindName(IReadOnlyList<ArcadeSeat> seats, int playerId)
    {
        for (int i = 0; i < seats.Count; i++)
        {
            if (seats[i].PlayerId == playerId)
            {
                return seats[i].Name;
            }
        }

        return "Игрок " + playerId;
    }

    private sealed class SeatState
    {
        public SeatState(int seatIndex, int playerId, TwentyOneGame game, bool connected)
        {
            SeatIndex = seatIndex;
            PlayerId = playerId;
            Game = game;
            Connected = connected;
        }

        public int SeatIndex { get; }

        public int PlayerId { get; }

        public TwentyOneGame Game { get; set; }

        public bool Connected { get; set; }

        public bool ReadyForDeal { get; set; }
    }
}
