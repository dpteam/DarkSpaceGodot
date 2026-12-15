using System;
using System.Collections.Generic;
using DarkSpace.Core.Minigames;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Arcade;

/// <summary>Участник матча (место и PlayerId), передаваемый в игровые матчи.</summary>
internal sealed class ArcadeParticipant
{
    public ArcadeParticipant(int seatIndex, int playerId)
    {
        SeatIndex = seatIndex;
        PlayerId = playerId;
    }

    public int SeatIndex { get; }

    public int PlayerId { get; }

    public bool Connected { get; set; } = true;
}

/// <summary>
/// Детерминированный матч «Змейки на Archi-16» на 2–4 игроков: у каждого игрока своя змейка
/// на одинаковом поле и с одинаковым сидом (честная гонка за яблоками). Хост шагает всех
/// участников одним и тем же целым временем (мс), поэтому результат воспроизводим.
/// </summary>
internal sealed class ArcadeSnakeMatch : IArcadeMatch
{
    private const int SeedTag = 0;

    private readonly List<SeatState> _seats = new();
    private int _elapsedMs;

    public ArcadeSnakeMatch(IReadOnlyList<ArcadeParticipant> participants, ulong matchSeed)
    {
        ulong seed = SeedHelper.Combine(matchSeed, "arcade-snake-mp", (ulong)SeedTag);
        for (int i = 0; i < participants.Count; i++)
        {
            ArcadeParticipant participant = participants[i];
            var state = new SeatState(
                participant.SeatIndex,
                participant.PlayerId,
                SnakeGame.Create(seed),
                participant.Connected);
            _seats.Add(state);
        }
    }

    public bool IsFinished
    {
        get
        {
            if (_elapsedMs >= ArcadeTableRules.SnakeMatchTimeoutMs)
            {
                return true;
            }

            bool anyConnected = false;
            for (int i = 0; i < _seats.Count; i++)
            {
                SeatState seat = _seats[i];
                if (!seat.Connected)
                {
                    continue;
                }

                anyConnected = true;
                if (seat.Game.Status == SnakeStatus.Running)
                {
                    return false;
                }
            }

            return anyConnected || _seats.Count == 0;
        }
    }

    public int ActivePlayerId => 0;

    public bool BettingOpen => false;

    public int RoundIndex => 0;

    public int RoundCount => 0;

    public int TimerMs => Math.Max(0, ArcadeTableRules.SnakeMatchTimeoutMs - _elapsedMs);

    public bool TryInput(int playerId, ArcadeInputAction action, double value, double value2, out string error)
    {
        error = string.Empty;
        SeatState? seat = FindSeat(playerId);
        if (seat is null || !seat.Connected)
        {
            error = ArcadeErrors.Forbidden;
            return false;
        }

        if (seat.Game.Status != SnakeStatus.Running)
        {
            error = ArcadeErrors.Forbidden;
            return false;
        }

        SnakeDirection? direction = action switch
        {
            ArcadeInputAction.Up => SnakeDirection.Up,
            ArcadeInputAction.Down => SnakeDirection.Down,
            ArcadeInputAction.Left => SnakeDirection.Left,
            ArcadeInputAction.Right => SnakeDirection.Right,
            _ => null,
        };
        if (!direction.HasValue)
        {
            error = ArcadeErrors.Invalid;
            return false;
        }

        seat.Game = seat.Game.QueueDirection(direction.Value);
        return true;
    }

    public bool Advance(int elapsedMs)
    {
        if (elapsedMs <= 0)
        {
            return false;
        }

        _elapsedMs += elapsedMs;
        bool changed = false;
        for (int i = 0; i < _seats.Count; i++)
        {
            SeatState seat = _seats[i];
            if (!seat.Connected || seat.Game.Status != SnakeStatus.Running)
            {
                continue;
            }

            seat.AccumulatorMs += elapsedMs;
            int guard = 0;
            while (seat.Game.Status == SnakeStatus.Running
                && seat.AccumulatorMs >= seat.Game.TickIntervalMs
                && guard < 8)
            {
                int interval = seat.Game.TickIntervalMs;
                seat.AccumulatorMs -= interval;
                seat.Game = seat.Game.Step();
                changed = true;
                guard++;
            }

            if (seat.Game.Status != SnakeStatus.Running)
            {
                seat.AccumulatorMs = 0;
            }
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

    public List<ArcadeSnakeSeatView> BuildSnakeViews()
    {
        var views = new List<ArcadeSnakeSeatView>(_seats.Count);
        for (int i = 0; i < _seats.Count; i++)
        {
            SeatState seat = _seats[i];
            SnakeGame game = seat.Game;
            var body = new List<ArcadeGridPointView>(game.Body.Count);
            for (int j = 0; j < game.Body.Count; j++)
            {
                GridPoint point = game.Body[j];
                body.Add(new ArcadeGridPointView { X = point.X, Y = point.Y });
            }

            views.Add(new ArcadeSnakeSeatView
            {
                SeatIndex = seat.SeatIndex,
                PlayerId = seat.PlayerId,
                Score = game.Score,
                FoodEaten = game.FoodEaten,
                Status = (int)game.Status,
                Direction = (int)game.Direction,
                HasFood = game.HasFood,
                Food = new ArcadeGridPointView { X = game.Food.X, Y = game.Food.Y },
                Body = body,
                TickIntervalMs = game.TickIntervalMs,
            });
        }

        return views;
    }

    public int[] GetWinners()
    {
        var candidates = new List<SeatState>();
        for (int i = 0; i < _seats.Count; i++)
        {
            if (_seats[i].Connected)
            {
                candidates.Add(_seats[i]);
            }
        }

        if (candidates.Count == 0)
        {
            candidates.AddRange(_seats);
        }

        if (candidates.Count == 0)
        {
            return Array.Empty<int>();
        }

        int bestScore = int.MinValue;
        int bestLength = int.MinValue;
        for (int i = 0; i < candidates.Count; i++)
        {
            SeatState seat = candidates[i];
            int score = seat.Game.Score;
            int length = seat.Game.Length;
            if (score > bestScore || (score == bestScore && length > bestLength))
            {
                bestScore = score;
                bestLength = length;
            }
        }

        var winners = new List<int>();
        for (int i = 0; i < candidates.Count; i++)
        {
            SeatState seat = candidates[i];
            if (seat.Game.Score == bestScore && seat.Game.Length == bestLength)
            {
                winners.Add(seat.PlayerId);
            }
        }

        return winners.ToArray();
    }

    public List<ArcadeResultScoreView> BuildResultScores(IReadOnlyList<ArcadeSeat> tableSeats)
    {
        var result = new List<ArcadeResultScoreView>();
        for (int i = 0; i < _seats.Count; i++)
        {
            SeatState seat = _seats[i];
            result.Add(new ArcadeResultScoreView
            {
                PlayerId = seat.PlayerId,
                Name = FindName(tableSeats, seat.PlayerId),
                Score = seat.Game.Score,
            });
        }

        return result;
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

    private sealed class SeatState
    {
        public SeatState(int seatIndex, int playerId, SnakeGame game, bool connected)
        {
            SeatIndex = seatIndex;
            PlayerId = playerId;
            Game = game;
            Connected = connected;
        }

        public int SeatIndex { get; }

        public int PlayerId { get; }

        public SnakeGame Game { get; set; }

        public bool Connected { get; set; }

        public int AccumulatorMs { get; set; }
    }
}
