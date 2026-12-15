using System;
using System.Collections.Generic;
using DarkSpace.Core.Minigames;
using DarkSpace.Core.Network.Net;

namespace DarkSpace.Core.Arcade;

/// <summary>Место игрока за сетевым аркадным столом (внутреннее состояние хоста).</summary>
internal sealed class ArcadeSeat
{
    public int SeatIndex { get; init; }

    public int PlayerId { get; init; }

    public string Name { get; set; } = string.Empty;

    public bool IsHost { get; init; }

    public bool Ready { get; set; }

    public bool Connected { get; set; } = true;

    public bool RematchVote { get; set; }

    public int LastInputMs { get; set; } = int.MinValue / 2;
}

/// <summary>Наблюдатель за сетевым аркадным столом.</summary>
internal sealed class ArcadeObserver
{
    public int PlayerId { get; init; }

    public string Name { get; init; } = string.Empty;
}

/// <summary>Стол в менеджере сетевых аркадных столов.</summary>
internal sealed class ArcadeTable
{
    public ArcadeTable(string tableId, ArcadeGameKind kind, int maxSeats, ulong matchSeed)
    {
        TableId = tableId;
        Kind = kind;
        MaxSeats = maxSeats;
        MatchSeed = matchSeed;
        Phase = ArcadeTablePhase.Waiting;
    }

    public string TableId { get; }

    public ArcadeGameKind Kind { get; }

    public int MaxSeats { get; }

    public ArcadeTablePhase Phase { get; set; }

    public int Revision { get; set; }

    public int MatchIndex { get; set; }

    public ulong MatchSeed { get; set; }

    public int PeriodicMs { get; set; }

    public List<ArcadeSeat> Seats { get; } = new();

    public List<ArcadeObserver> Observers { get; } = new();

    public List<int> WinnerPlayerIds { get; } = new();

    public IArcadeMatch? Match { get; set; }
}

/// <summary>
/// Чистый хост-авторитетный менеджер мультиплеерных аркадных столов в буфете: создание/вход/выход,
/// готовность и старт, приём и валидация вводов, тики матчей по целым миллисекундам, реванш,
/// наблюдатели, троттлинг и лимиты. Не зависит от сокетов и Godot; <see cref="RoomHost"/> вызывает
/// методы под своей блокировкой и рассылает полученные события.
/// </summary>
public sealed class ArcadeTableManager
{
    private readonly object _sync = new();
    private readonly Dictionary<string, ArcadeTable> _tables = new(StringComparer.Ordinal);
    private readonly ulong _worldSeed;
    private readonly string _roomCode;
    private readonly int _hostPlayerId;
    private int _simMs;

    /// <summary>Создаёт менеджер столов для комнаты.</summary>
    /// <param name="worldSeed">Мировой сид комнаты (входит в сид матчей).</param>
    /// <param name="roomCode">Код комнаты (входит в сид матчей; может быть пустым в direct-режиме).</param>
    /// <param name="hostPlayerId">PlayerId хоста комнаты (по умолчанию 1).</param>
    public ArcadeTableManager(ulong worldSeed, string? roomCode = null, int hostPlayerId = NetDefaults.HostPlayerId)
    {
        _worldSeed = worldSeed;
        _roomCode = string.IsNullOrWhiteSpace(roomCode) ? string.Empty : roomCode.Trim().ToUpperInvariant();
        _hostPlayerId = hostPlayerId > 0 ? hostPlayerId : NetDefaults.HostPlayerId;
    }

    /// <summary>Текущее модельное время менеджера в миллисекундах (целые тики хоста).</summary>
    public int SimMs
    {
        get
        {
            lock (_sync)
            {
                return _simMs;
            }
        }
    }

    /// <summary>Событие нового/обновлённого состояния стола (включая закрытие <see cref="ArcadeTablePhase.Closed"/>).</summary>
    public event Action<ArcadeTableView>? StateProduced;

    /// <summary>Событие завершения матча (итоговая таблица для рассылки <c>arcade_result</c>).</summary>
    public event Action<ArcadeResultView>? ResultProduced;

    /// <summary>Проверяет, существует ли стол с указанным идентификатором.</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <returns><see langword="true"/>, если стол есть в менеджере.</returns>
    public bool ContainsTable(string? tableId)
    {
        string id = ArcadeTableRules.NormalizeTableId(tableId);
        lock (_sync)
        {
            return id.Length > 0 && _tables.ContainsKey(id);
        }
    }

    /// <summary>
    /// Создаёт стол от имени игрока (хост или клиент): создатель автоматически садится на место 0
    /// с готовностью. Идентификатор стола либо задаётся явно (нормализуется), либо генерируется
    /// (<c>S1</c>/<c>D1</c>/<c>C1</c>…). Старт матча всё равно доступен только хосту комнаты.
    /// </summary>
    /// <param name="playerId">PlayerId создателя.</param>
    /// <param name="playerName">Имя создателя (санитизируется).</param>
    /// <param name="kind">Вид игры.</param>
    /// <param name="maxSeats">Максимум мест (зажимается в 2..4).</param>
    /// <param name="desiredTableId">Желаемый идентификатор или <see langword="null"/> для автогенерации.</param>
    /// <returns>Результат с идентификатором созданного стола.</returns>
    public ArcadeActionResult CreateTable(
        int playerId,
        string? playerName,
        ArcadeGameKind kind,
        int maxSeats = ArcadeTableRules.MaxSeats,
        string? desiredTableId = null)
    {
        lock (_sync)
        {
            if (playerId <= 0)
            {
                return ArcadeActionResult.Fail(ArcadeErrors.Forbidden);
            }

            if (!ArcadeTableRules.IsValidKind(kind))
            {
                return ArcadeActionResult.Fail(ArcadeErrors.Invalid);
            }

            if (FindTableOfPlayerLocked(playerId, null) is not null)
            {
                return ArcadeActionResult.Fail(ArcadeErrors.Busy);
            }

            if (_tables.Count >= ArcadeTableRules.MaxTables)
            {
                return ArcadeActionResult.Fail(ArcadeErrors.Limit);
            }

            string tableId;
            if (!string.IsNullOrWhiteSpace(desiredTableId))
            {
                tableId = ArcadeTableRules.NormalizeTableId(desiredTableId);
                if (!ArcadeTableRules.IsValidTableId(tableId))
                {
                    return ArcadeActionResult.Fail(ArcadeErrors.Invalid);
                }

                if (_tables.ContainsKey(tableId))
                {
                    return ArcadeActionResult.Fail(ArcadeErrors.Exists);
                }
            }
            else
            {
                tableId = GenerateTableIdLocked(kind);
            }

            int seats = ArcadeTableRules.ClampMaxSeats(maxSeats);
            ulong seed = ArcadeTableRules.ComputeMatchSeed(_worldSeed, _roomCode, tableId, 0);
            var table = new ArcadeTable(tableId, kind, seats, seed);
            var creatorSeat = new ArcadeSeat
            {
                SeatIndex = 0,
                PlayerId = playerId,
                Name = SanitizeName(playerName, playerId),
                IsHost = playerId == _hostPlayerId,
                Ready = true,
                Connected = true,
            };
            table.Seats.Add(creatorSeat);
            _tables[tableId] = table;
            EmitStateLocked(table);
            return ArcadeActionResult.Success(tableId);
        }
    }

    /// <summary>
    /// Занимает свободное место за столом или садится наблюдателем. В фазе матча занять место
    /// нельзя (только наблюдать); после завершения матча свободные места снова доступны.
    /// </summary>
    /// <param name="playerId">PlayerId игрока.</param>
    /// <param name="playerName">Имя (санитизируется).</param>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <param name="observe">Наблюдатель (не занимает место).</param>
    /// <returns>Результат операции.</returns>
    public ArcadeActionResult Join(int playerId, string? playerName, string? tableId, bool observe = false)
    {
        lock (_sync)
        {
            string id = ArcadeTableRules.NormalizeTableId(tableId);
            if (!_tables.TryGetValue(id, out ArcadeTable? table))
            {
                return ArcadeActionResult.Fail(ArcadeErrors.NotFound);
            }

            if (playerId <= 0)
            {
                return ArcadeActionResult.Fail(ArcadeErrors.Forbidden);
            }

            if (FindSeatLocked(table, playerId) is not null || FindObserverLocked(table, playerId) is not null)
            {
                return ArcadeActionResult.Success(table.TableId);
            }

            if (FindTableOfPlayerLocked(playerId, table) is not null)
            {
                return ArcadeActionResult.Fail(ArcadeErrors.Busy);
            }

            string name = SanitizeName(playerName, playerId);
            if (observe)
            {
                if (table.Observers.Count >= ArcadeTableRules.MaxObservers)
                {
                    return ArcadeActionResult.Fail(ArcadeErrors.Full);
                }

                table.Observers.Add(new ArcadeObserver { PlayerId = playerId, Name = name });
                EmitStateLocked(table);
                return ArcadeActionResult.Success(table.TableId);
            }

            if (table.Phase == ArcadeTablePhase.Playing)
            {
                return ArcadeActionResult.Fail(ArcadeErrors.WrongPhase);
            }

            if (table.Seats.Count >= table.MaxSeats)
            {
                return ArcadeActionResult.Fail(ArcadeErrors.Full);
            }

            int seatIndex = FindFreeSeatLocked(table);
            if (seatIndex < 0)
            {
                return ArcadeActionResult.Fail(ArcadeErrors.Full);
            }

            table.Seats.Add(new ArcadeSeat
            {
                SeatIndex = seatIndex,
                PlayerId = playerId,
                Name = name,
                IsHost = playerId == _hostPlayerId,
                Ready = playerId == _hostPlayerId,
                Connected = true,
            });
            SortSeats(table);
            EmitStateLocked(table);
            return ArcadeActionResult.Success(table.TableId);
        }
    }

    /// <summary>
    /// Покидает стол. В лобби/после матча место освобождается; во время матча игрок помечается
    /// отключившимся (матч продолжается, а если активных мест осталось меньше двух — завершается
    /// победой оставшегося). Выход хоста закрывает стол для всех.
    /// </summary>
    /// <param name="playerId">PlayerId игрока.</param>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <returns>Результат операции.</returns>
    public ArcadeActionResult Leave(int playerId, string? tableId)
    {
        lock (_sync)
        {
            string id = ArcadeTableRules.NormalizeTableId(tableId);
            if (!_tables.TryGetValue(id, out ArcadeTable? table))
            {
                return ArcadeActionResult.Fail(ArcadeErrors.NotFound);
            }

            ArcadeObserver? observer = FindObserverLocked(table, playerId);
            if (observer is not null)
            {
                table.Observers.Remove(observer);
                EmitStateLocked(table);
                return ArcadeActionResult.Success(table.TableId);
            }

            ArcadeSeat? seat = FindSeatLocked(table, playerId);
            if (seat is null)
            {
                return ArcadeActionResult.Fail(ArcadeErrors.Forbidden);
            }

            if (seat.PlayerId == _hostPlayerId)
            {
                CloseTableLocked(table);
                return ArcadeActionResult.Success(table.TableId);
            }

            if (table.Phase == ArcadeTablePhase.Playing)
            {
                seat.Connected = false;
                table.Match?.MarkDisconnected(playerId);
                if (CountConnectedSeatsLocked(table) < ArcadeTableRules.MinSeats)
                {
                    FinalizePlayingLocked(table);
                }
                else
                {
                    EmitStateLocked(table);
                }

                return ArcadeActionResult.Success(table.TableId);
            }

            table.Seats.Remove(seat);
            if (table.Seats.Count == 0)
            {
                CloseTableLocked(table);
                return ArcadeActionResult.Success(table.TableId);
            }

            if (table.Phase == ArcadeTablePhase.Finished)
            {
                if (TryStartRematchIfReadyLocked(table))
                {
                    return ArcadeActionResult.Success(table.TableId);
                }
            }

            EmitStateLocked(table);
            return ArcadeActionResult.Success(table.TableId);
        }
    }

    /// <summary>Устанавливает готовность игрока в фазе ожидания (хост всегда готов).</summary>
    /// <param name="playerId">PlayerId игрока.</param>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <param name="ready">Готовность.</param>
    /// <returns>Результат операции.</returns>
    public ArcadeActionResult SetReady(int playerId, string? tableId, bool ready)
    {
        lock (_sync)
        {
            string id = ArcadeTableRules.NormalizeTableId(tableId);
            if (!_tables.TryGetValue(id, out ArcadeTable? table))
            {
                return ArcadeActionResult.Fail(ArcadeErrors.NotFound);
            }

            if (table.Phase != ArcadeTablePhase.Waiting)
            {
                return ArcadeActionResult.Fail(ArcadeErrors.WrongPhase);
            }

            ArcadeSeat? seat = FindSeatLocked(table, playerId);
            if (seat is null || !seat.Connected)
            {
                return ArcadeActionResult.Fail(ArcadeErrors.Forbidden);
            }

            bool value = seat.IsHost || ready;
            if (seat.Ready != value)
            {
                seat.Ready = value;
                EmitStateLocked(table);
            }

            return ArcadeActionResult.Success(table.TableId);
        }
    }

    /// <summary>
    /// Запускает матч (только хост комнаты, фаза ожидания, минимум два игрока, все готовы).
    /// </summary>
    /// <param name="playerId">PlayerId инициатора (хост).</param>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <returns>Результат операции.</returns>
    public ArcadeActionResult Start(int playerId, string? tableId)
    {
        lock (_sync)
        {
            string id = ArcadeTableRules.NormalizeTableId(tableId);
            if (!_tables.TryGetValue(id, out ArcadeTable? table))
            {
                return ArcadeActionResult.Fail(ArcadeErrors.NotFound);
            }

            if (playerId != _hostPlayerId)
            {
                return ArcadeActionResult.Fail(ArcadeErrors.Forbidden);
            }

            if (table.Phase != ArcadeTablePhase.Waiting)
            {
                return ArcadeActionResult.Fail(ArcadeErrors.WrongPhase);
            }

            if (table.Seats.Count < ArcadeTableRules.MinSeats)
            {
                return ArcadeActionResult.Fail(ArcadeErrors.NotEnoughPlayers);
            }

            for (int i = 0; i < table.Seats.Count; i++)
            {
                ArcadeSeat seat = table.Seats[i];
                if (!seat.Connected || (!seat.IsHost && !seat.Ready))
                {
                    return ArcadeActionResult.Fail(ArcadeErrors.NotReady);
                }
            }

            StartMatchLocked(table, nextMatch: false);
            return ArcadeActionResult.Success(table.TableId);
        }
    }

    /// <summary>
    /// Принимает ввод игрока за столом (хост-авторитетно, с проверкой фазы/хода/члена стола и
    /// троттлингом на игрока). <see cref="ArcadeInputAction.Ready"/> в фазе ожидания меняет готовность.
    /// </summary>
    /// <param name="playerId">PlayerId игрока (подставляется хостом из сессии).</param>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <param name="action">Действие ввода.</param>
    /// <param name="value">Первый числовой аргумент.</param>
    /// <param name="value2">Второй числовой аргумент.</param>
    /// <returns>Результат операции.</returns>
    public ArcadeActionResult Input(
        int playerId,
        string? tableId,
        ArcadeInputAction action,
        double value = 0.0,
        double value2 = 0.0)
    {
        lock (_sync)
        {
            string id = ArcadeTableRules.NormalizeTableId(tableId);
            if (!_tables.TryGetValue(id, out ArcadeTable? table))
            {
                return ArcadeActionResult.Fail(ArcadeErrors.NotFound);
            }

            if (!Enum.IsDefined(action))
            {
                return ArcadeActionResult.Fail(ArcadeErrors.Invalid);
            }

            ArcadeSeat? seat = FindSeatLocked(table, playerId);
            if (seat is null || !seat.Connected)
            {
                return ArcadeActionResult.Fail(ArcadeErrors.Forbidden);
            }

            if (action == ArcadeInputAction.Ready)
            {
                if (table.Phase != ArcadeTablePhase.Waiting)
                {
                    return ArcadeActionResult.Fail(ArcadeErrors.WrongPhase);
                }

                if (!ArcadeTableRules.IsInputThrottleElapsed(seat.LastInputMs, _simMs))
                {
                    return ArcadeActionResult.Fail(ArcadeErrors.Throttled);
                }

                seat.LastInputMs = _simMs;
                bool wantReady = seat.IsHost || value >= 0.5;
                if (seat.Ready != wantReady)
                {
                    seat.Ready = wantReady;
                    EmitStateLocked(table);
                }

                return ArcadeActionResult.Success(table.TableId);
            }

            if (table.Phase != ArcadeTablePhase.Playing || table.Match is null)
            {
                return ArcadeActionResult.Fail(ArcadeErrors.WrongPhase);
            }

            if (!ArcadeTableRules.IsInputThrottleElapsed(seat.LastInputMs, _simMs))
            {
                return ArcadeActionResult.Fail(ArcadeErrors.Throttled);
            }

            if (!table.Match.TryInput(playerId, action, value, value2, out string error))
            {
                return ArcadeActionResult.Fail(error);
            }

            seat.LastInputMs = _simMs;
            if (table.Match.IsFinished)
            {
                FinalizePlayingLocked(table);
            }
            else
            {
                EmitStateLocked(table);
            }

            return ArcadeActionResult.Success(table.TableId);
        }
    }

    /// <summary>
    /// Голос за реванш в фазе завершённого матча. Когда все оставшиеся за столом игроки
    /// проголосовали (и их минимум двое), стартует новый детерминированный матч с новым сидом.
    /// </summary>
    /// <param name="playerId">PlayerId игрока.</param>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <returns>Результат операции.</returns>
    public ArcadeActionResult Rematch(int playerId, string? tableId)
    {
        lock (_sync)
        {
            string id = ArcadeTableRules.NormalizeTableId(tableId);
            if (!_tables.TryGetValue(id, out ArcadeTable? table))
            {
                return ArcadeActionResult.Fail(ArcadeErrors.NotFound);
            }

            if (table.Phase != ArcadeTablePhase.Finished)
            {
                return ArcadeActionResult.Fail(ArcadeErrors.WrongPhase);
            }

            ArcadeSeat? seat = FindSeatLocked(table, playerId);
            if (seat is null || !seat.Connected)
            {
                return ArcadeActionResult.Fail(ArcadeErrors.Forbidden);
            }

            if (table.Seats.Count < ArcadeTableRules.MinSeats)
            {
                return ArcadeActionResult.Fail(ArcadeErrors.NotEnoughPlayers);
            }

            if (seat.RematchVote)
            {
                return ArcadeActionResult.Success(table.TableId);
            }

            seat.RematchVote = true;
            if (!TryStartRematchIfReadyLocked(table))
            {
                EmitStateLocked(table);
            }

            return ArcadeActionResult.Success(table.TableId);
        }
    }

    /// <summary>
    /// Продвигает все идущие матчи на указанное целое время (мс): шаги «Змейки», таймауты ходов
    /// и ставок «Дартса»/«Очка 21», периодическая рассылка состояния. Вызывается хостом раз в
    /// аркадный тик (50 мс).
    /// </summary>
    /// <param name="elapsedMs">Прошедшее время, миллисекунды (1..1000).</param>
    public void Advance(int elapsedMs)
    {
        if (elapsedMs <= 0)
        {
            return;
        }

        lock (_sync)
        {
            int step = Math.Min(elapsedMs, 1000);
            _simMs += step;
            var tables = new List<ArcadeTable>(_tables.Values);
            for (int i = 0; i < tables.Count; i++)
            {
                ArcadeTable table = tables[i];
                if (table.Phase != ArcadeTablePhase.Playing || table.Match is null)
                {
                    continue;
                }

                table.PeriodicMs += step;
                bool changed = table.Match.Advance(step);
                if (table.Match.IsFinished)
                {
                    FinalizePlayingLocked(table);
                    continue;
                }

                bool periodic = table.Kind == ArcadeGameKind.Snake
                    && table.PeriodicMs >= ArcadeTableRules.SnakeStatePeriodMs;
                if (changed || periodic)
                {
                    table.PeriodicMs = 0;
                    EmitStateLocked(table);
                }
            }
        }
    }

    /// <summary>
    /// Обрабатывает отключение игрока от комнаты: наблюдатель удаляется, место в лобби
    /// освобождается, во время матча игрок помечается отключившимся; выход хоста закрывает стол.
    /// </summary>
    /// <param name="playerId">PlayerId отключившегося игрока.</param>
    public void Disconnect(int playerId)
    {
        lock (_sync)
        {
            var affected = new List<ArcadeTable>();
            foreach (ArcadeTable table in _tables.Values)
            {
                if (FindSeatLocked(table, playerId) is not null || FindObserverLocked(table, playerId) is not null)
                {
                    affected.Add(table);
                }
            }

            for (int i = 0; i < affected.Count; i++)
            {
                ArcadeTable table = affected[i];
                if (!_tables.ContainsKey(table.TableId))
                {
                    continue;
                }

                ArcadeObserver? observer = FindObserverLocked(table, playerId);
                if (observer is not null)
                {
                    table.Observers.Remove(observer);
                    EmitStateLocked(table);
                    continue;
                }

                ArcadeSeat? seat = FindSeatLocked(table, playerId);
                if (seat is null)
                {
                    continue;
                }

                if (playerId == _hostPlayerId)
                {
                    CloseTableLocked(table);
                    continue;
                }

                if (table.Phase == ArcadeTablePhase.Playing)
                {
                    seat.Connected = false;
                    table.Match?.MarkDisconnected(playerId);
                    if (CountConnectedSeatsLocked(table) < ArcadeTableRules.MinSeats)
                    {
                        FinalizePlayingLocked(table);
                    }
                    else
                    {
                        EmitStateLocked(table);
                    }

                    continue;
                }

                table.Seats.Remove(seat);
                if (table.Seats.Count == 0)
                {
                    CloseTableLocked(table);
                    continue;
                }

                if (table.Phase == ArcadeTablePhase.Finished && TryStartRematchIfReadyLocked(table))
                {
                    continue;
                }

                EmitStateLocked(table);
            }
        }
    }

    private void StartMatchLocked(ArcadeTable table, bool nextMatch)
    {
        if (nextMatch)
        {
            table.MatchIndex++;
        }

        table.MatchSeed = ArcadeTableRules.ComputeMatchSeed(_worldSeed, _roomCode, table.TableId, table.MatchIndex);
        table.Phase = ArcadeTablePhase.Playing;
        table.PeriodicMs = 0;
        table.WinnerPlayerIds.Clear();
        var participants = new List<ArcadeParticipant>(table.Seats.Count);
        for (int i = 0; i < table.Seats.Count; i++)
        {
            ArcadeSeat seat = table.Seats[i];
            seat.RematchVote = false;
            seat.LastInputMs = int.MinValue / 2;
            if (seat.Connected)
            {
                participants.Add(new ArcadeParticipant(seat.SeatIndex, seat.PlayerId));
            }
        }

        table.Match = table.Kind switch
        {
            ArcadeGameKind.Snake => new ArcadeSnakeMatch(participants, table.MatchSeed),
            ArcadeGameKind.Darts => new ArcadeDartsMatch(participants, table.MatchSeed),
            _ => new ArcadeCardsMatch(participants, table.MatchSeed),
        };
        EmitStateLocked(table);
    }

    private bool TryStartRematchIfReadyLocked(ArcadeTable table)
    {
        if (table.Phase != ArcadeTablePhase.Finished || table.Seats.Count < ArcadeTableRules.MinSeats)
        {
            return false;
        }

        for (int i = 0; i < table.Seats.Count; i++)
        {
            if (!table.Seats[i].Connected || !table.Seats[i].RematchVote)
            {
                return false;
            }
        }

        StartMatchLocked(table, nextMatch: true);
        return true;
    }

    private void FinalizePlayingLocked(ArcadeTable table)
    {
        if (table.Phase != ArcadeTablePhase.Playing || table.Match is null)
        {
            return;
        }

        IArcadeMatch match = table.Match;
        int[] winners = match.GetWinners();
        List<ArcadeResultScoreView> scores = match.BuildResultScores(table.Seats);
        table.Phase = ArcadeTablePhase.Finished;
        table.WinnerPlayerIds.Clear();
        for (int i = 0; i < winners.Length; i++)
        {
            table.WinnerPlayerIds.Add(winners[i]);
        }

        for (int i = table.Seats.Count - 1; i >= 0; i--)
        {
            if (!table.Seats[i].Connected)
            {
                table.Seats.RemoveAt(i);
            }
        }

        for (int i = 0; i < table.Seats.Count; i++)
        {
            table.Seats[i].RematchVote = false;
        }

        EmitStateLocked(table);
        var result = new ArcadeResultView
        {
            TableId = table.TableId,
            Kind = ArcadeTableRules.KindToWire(table.Kind),
            MatchIndex = table.MatchIndex,
            Revision = table.Revision,
            WinnerPlayerIds = new List<int>(winners),
            Scores = scores,
        };
        ResultProduced?.Invoke(result);

        if (table.Seats.Count == 0)
        {
            CloseTableLocked(table);
        }
    }

    private void CloseTableLocked(ArcadeTable table)
    {
        _tables.Remove(table.TableId);
        table.Revision++;
        var closed = new ArcadeTableView
        {
            TableId = table.TableId,
            Kind = ArcadeTableRules.KindToWire(table.Kind),
            Phase = (int)ArcadeTablePhase.Closed,
            Revision = table.Revision,
            MatchIndex = table.MatchIndex,
            MatchSeed = table.MatchSeed,
            MaxSeats = table.MaxSeats,
        };
        StateProduced?.Invoke(closed);
    }

    private void EmitStateLocked(ArcadeTable table)
    {
        table.Revision++;
        ArcadeTableView view = BuildViewLocked(table);
        StateProduced?.Invoke(view);
    }

    private ArcadeTableView BuildViewLocked(ArcadeTable table)
    {
        var snakeViews = table.Kind == ArcadeGameKind.Snake && table.Match is ArcadeSnakeMatch snakeMatch
            ? snakeMatch.BuildSnakeViews()
            : new List<ArcadeSnakeSeatView>();
        var dartsViews = table.Kind == ArcadeGameKind.Darts && table.Match is ArcadeDartsMatch dartsMatch
            ? dartsMatch.BuildDartsViews()
            : new List<ArcadeDartsSeatView>();
        ArcadeDartsThrowView? lastDart = table.Kind == ArcadeGameKind.Darts && table.Match is ArcadeDartsMatch dartsLast
            ? dartsLast.BuildLastDart()
            : null;
        var cardsViews = table.Kind == ArcadeGameKind.Cards && table.Match is ArcadeCardsMatch cardsMatch
            ? cardsMatch.BuildCardsViews()
            : new List<ArcadeCardsSeatView>();

        var seats = new List<ArcadeSeatView>(table.Seats.Count);
        for (int i = 0; i < table.Seats.Count; i++)
        {
            ArcadeSeat seat = table.Seats[i];
            seats.Add(new ArcadeSeatView
            {
                SeatIndex = seat.SeatIndex,
                PlayerId = seat.PlayerId,
                Name = seat.Name,
                IsHost = seat.IsHost,
                Ready = seat.Ready,
                Connected = seat.Connected,
                RematchVote = seat.RematchVote,
                Score = ScoreOf(table.Kind, seat.PlayerId, snakeViews, dartsViews, cardsViews),
            });
        }

        var observers = new List<ArcadeObserverView>(table.Observers.Count);
        for (int i = 0; i < table.Observers.Count; i++)
        {
            ArcadeObserver observer = table.Observers[i];
            observers.Add(new ArcadeObserverView { PlayerId = observer.PlayerId, Name = observer.Name });
        }

        IArcadeMatch? match = table.Match;
        return new ArcadeTableView
        {
            TableId = table.TableId,
            Kind = ArcadeTableRules.KindToWire(table.Kind),
            Phase = (int)table.Phase,
            Revision = table.Revision,
            MatchIndex = table.MatchIndex,
            MatchSeed = table.MatchSeed,
            MaxSeats = table.MaxSeats,
            ActivePlayerId = match?.ActivePlayerId ?? 0,
            BettingOpen = match?.BettingOpen ?? false,
            RoundIndex = match?.RoundIndex ?? 0,
            RoundCount = match?.RoundCount ?? 0,
            TimerMs = match?.TimerMs ?? 0,
            Seats = seats,
            Observers = observers,
            WinnerPlayerIds = new List<int>(table.WinnerPlayerIds),
            Snake = snakeViews,
            Darts = dartsViews,
            LastDart = lastDart,
            Cards = cardsViews,
        };
    }

    private static int ScoreOf(
        ArcadeGameKind kind,
        int playerId,
        List<ArcadeSnakeSeatView> snake,
        List<ArcadeDartsSeatView> darts,
        List<ArcadeCardsSeatView> cards)
    {
        switch (kind)
        {
            case ArcadeGameKind.Snake:
                for (int i = 0; i < snake.Count; i++)
                {
                    if (snake[i].PlayerId == playerId)
                    {
                        return snake[i].Score;
                    }
                }

                break;
            case ArcadeGameKind.Darts:
                for (int i = 0; i < darts.Count; i++)
                {
                    if (darts[i].PlayerId == playerId)
                    {
                        return darts[i].TotalScore;
                    }
                }

                break;
            default:
                for (int i = 0; i < cards.Count; i++)
                {
                    if (cards[i].PlayerId == playerId)
                    {
                        return cards[i].Chips;
                    }
                }

                break;
        }

        return 0;
    }

    private string GenerateTableIdLocked(ArcadeGameKind kind)
    {
        string prefix = kind switch
        {
            ArcadeGameKind.Snake => "S",
            ArcadeGameKind.Darts => "D",
            _ => "C",
        };
        for (int n = 1; n <= ArcadeTableRules.MaxTables; n++)
        {
            string candidate = prefix + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (!_tables.ContainsKey(candidate))
            {
                return candidate;
            }
        }

        return prefix + ArcadeTableRules.MaxTables.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private static void SortSeats(ArcadeTable table)
    {
        table.Seats.Sort((a, b) => a.SeatIndex.CompareTo(b.SeatIndex));
    }

    private static int FindFreeSeatLocked(ArcadeTable table)
    {
        for (int seatIndex = 0; seatIndex < table.MaxSeats; seatIndex++)
        {
            bool used = false;
            for (int i = 0; i < table.Seats.Count; i++)
            {
                if (table.Seats[i].SeatIndex == seatIndex)
                {
                    used = true;
                    break;
                }
            }

            if (!used)
            {
                return seatIndex;
            }
        }

        return -1;
    }

    private static ArcadeSeat? FindSeatLocked(ArcadeTable table, int playerId)
    {
        for (int i = 0; i < table.Seats.Count; i++)
        {
            if (table.Seats[i].PlayerId == playerId)
            {
                return table.Seats[i];
            }
        }

        return null;
    }

    private static ArcadeObserver? FindObserverLocked(ArcadeTable table, int playerId)
    {
        for (int i = 0; i < table.Observers.Count; i++)
        {
            if (table.Observers[i].PlayerId == playerId)
            {
                return table.Observers[i];
            }
        }

        return null;
    }

    private ArcadeTable? FindTableOfPlayerLocked(int playerId, ArcadeTable? exclude)
    {
        foreach (ArcadeTable table in _tables.Values)
        {
            if (ReferenceEquals(table, exclude))
            {
                continue;
            }

            if (FindSeatLocked(table, playerId) is not null || FindObserverLocked(table, playerId) is not null)
            {
                return table;
            }
        }

        return null;
    }

    private static int CountConnectedSeatsLocked(ArcadeTable table)
    {
        int count = 0;
        for (int i = 0; i < table.Seats.Count; i++)
        {
            if (table.Seats[i].Connected)
            {
                count++;
            }
        }

        return count;
    }

    private static string SanitizeName(string? raw, int playerId)
    {
        string clean = NetTextSanitizer.SanitizeName(raw);
        return clean.Length > 0 ? clean : "Игрок " + playerId.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
