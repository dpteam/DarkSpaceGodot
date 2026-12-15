using System;
using System.Collections.Generic;
using DarkSpace.Core.Minigames;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Arcade;

/// <summary>
/// Детерминированный поочерёдный матч «Дартс колобка»: игроки по очереди делают ходы из трёх
/// дротиков, всего <see cref="ArcadeTableRules.DartsRounds"/> раунда; побеждает наибольшая сумма.
/// Разброс каждого игрока выводится из сида матча и индекса места.
/// </summary>
internal sealed class ArcadeDartsMatch : IArcadeMatch
{
    private readonly List<SeatState> _seats = new();
    private int _activeIndex;
    private int _roundIndex;
    private int _turnTimerMs;
    private DartThrow? _lastThrow;
    private int _lastThrowPlayerId;

    public ArcadeDartsMatch(IReadOnlyList<ArcadeParticipant> participants, ulong matchSeed)
    {
        for (int i = 0; i < participants.Count; i++)
        {
            ArcadeParticipant participant = participants[i];
            ulong seatSeed = SeedHelper.Combine(
                matchSeed,
                "arcade-darts-mp",
                unchecked((ulong)participant.SeatIndex));
            _seats.Add(new SeatState(
                participant.SeatIndex,
                participant.PlayerId,
                DartsGame.Create(seatSeed),
                participant.Connected));
        }

        _activeIndex = 0;
        _roundIndex = 0;
    }

    public bool IsFinished => _roundIndex >= ArcadeTableRules.DartsRounds || _seats.Count == 0;

    public int ActivePlayerId => IsFinished || _seats.Count == 0 ? 0 : _seats[_activeIndex].PlayerId;

    public bool BettingOpen => false;

    public int RoundIndex => Math.Min(_roundIndex, ArcadeTableRules.DartsRounds);

    public int RoundCount => ArcadeTableRules.DartsRounds;

    public int TimerMs => IsFinished ? 0 : Math.Max(0, ArcadeTableRules.TurnTimeoutMs - _turnTimerMs);

    public bool TryInput(int playerId, ArcadeInputAction action, double value, double value2, out string error)
    {
        error = string.Empty;
        if (action != ArcadeInputAction.ThrowDart)
        {
            error = ArcadeErrors.Invalid;
            return false;
        }

        if (!double.IsFinite(value) || !double.IsFinite(value2))
        {
            error = ArcadeErrors.Invalid;
            return false;
        }

        if (IsFinished || ActivePlayerId != playerId)
        {
            error = ArcadeErrors.NotYourTurn;
            return false;
        }

        SeatState seat = _seats[_activeIndex];
        if (!seat.Connected)
        {
            error = ArcadeErrors.Forbidden;
            return false;
        }

        ThrowForSeat(seat, value, value2);
        return true;
    }

    public bool Advance(int elapsedMs)
    {
        if (elapsedMs <= 0 || IsFinished)
        {
            return false;
        }

        bool changed = false;
        bool autoPlayed = false;
        while (!IsFinished && !_seats[_activeIndex].Connected)
        {
            AutoCompleteTurn(_seats[_activeIndex]);
            autoPlayed = true;
            changed = true;
        }

        if (IsFinished)
        {
            return changed;
        }

        if (autoPlayed)
        {
            _turnTimerMs = 0;
            return changed;
        }

        _turnTimerMs += elapsedMs;
        if (_turnTimerMs >= ArcadeTableRules.TurnTimeoutMs)
        {
            AutoCompleteTurn(_seats[_activeIndex]);
            _turnTimerMs = 0;
            changed = true;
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

    public List<ArcadeDartsSeatView> BuildDartsViews()
    {
        var views = new List<ArcadeDartsSeatView>(_seats.Count);
        for (int i = 0; i < _seats.Count; i++)
        {
            SeatState seat = _seats[i];
            DartsGame game = seat.Game;
            views.Add(new ArcadeDartsSeatView
            {
                SeatIndex = seat.SeatIndex,
                PlayerId = seat.PlayerId,
                TotalScore = game.TotalScore,
                TurnScore = game.DartsThrownInTurn > 0 || game.TurnComplete ? game.CurrentTurnScore : 0,
                DartsInTurn = game.DartsThrownInTurn,
                TurnsCompleted = game.TurnsCompleted,
                BestTurnScore = game.BestTurnScore,
            });
        }

        return views;
    }

    public ArcadeDartsThrowView? BuildLastDart()
    {
        if (_lastThrow is null)
        {
            return null;
        }

        DartThrow info = _lastThrow;
        return new ArcadeDartsThrowView
        {
            PlayerId = _lastThrowPlayerId,
            Points = info.Points,
            Sector = info.Segment.Sector,
            Ring = (int)info.Segment.Ring,
            LandedAngleDegrees = info.LandedAngleDegrees,
            LandedRadius = info.LandedRadius,
            TurnScore = info.TurnScore,
            DartInTurn = info.DartInTurn,
            TurnCompleted = info.TurnCompleted,
        };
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
            best = Math.Max(best, candidates[i].Game.TotalScore);
        }

        var winners = new List<int>();
        for (int i = 0; i < candidates.Count; i++)
        {
            if (candidates[i].Game.TotalScore == best)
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
                Score = seat.Game.TotalScore,
            });
        }

        return result;
    }

    private void ThrowForSeat(SeatState seat, double aimAngle, double power)
    {
        DartsThrowResult result = seat.Game.Throw(aimAngle, power);
        seat.Game = result.Next;
        _lastThrow = result.Throw;
        _lastThrowPlayerId = seat.PlayerId;
        if (result.Throw.TurnCompleted)
        {
            AdvanceTurn();
        }
    }

    private void AutoCompleteTurn(SeatState seat)
    {
        int guard = 0;
        while (!seat.Game.TurnComplete && guard < DartsRules.DartsPerTurn)
        {
            DartsThrowResult result = seat.Game.Throw(DartsRules.DefaultAimDegrees, DartsRules.DefaultPower);
            seat.Game = result.Next;
            _lastThrow = result.Throw;
            _lastThrowPlayerId = seat.PlayerId;
            guard++;
        }

        AdvanceTurn();
    }

    private void AdvanceTurn()
    {
        _turnTimerMs = 0;
        if (_seats.Count == 0)
        {
            return;
        }

        _activeIndex++;
        if (_activeIndex >= _seats.Count)
        {
            _activeIndex = 0;
            _roundIndex++;
        }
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
        public SeatState(int seatIndex, int playerId, DartsGame game, bool connected)
        {
            SeatIndex = seatIndex;
            PlayerId = playerId;
            Game = game;
            Connected = connected;
        }

        public int SeatIndex { get; }

        public int PlayerId { get; }

        public DartsGame Game { get; set; }

        public bool Connected { get; set; }
    }
}
