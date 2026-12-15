using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Arcade;
using DarkSpace.Core.Minigames;
using DarkSpace.Core.Network;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.Simulation;
using Newtonsoft.Json.Linq;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты мультиплеерных аркадных столов в буфете: детерминированные сиды, матчи
/// «Змейки»/«Дартса»/«Очка 21», хост-авторитетный менеджер, JSON-кодек и RoomHost.
/// </summary>
public sealed class ArcadeMpTests
{
    private const int Host = 1;
    private const int Bob = 2;
    private const int Ann = 3;

    [Fact]
    public void Rules_Seeds_AreDeterministicFromWorldRoomTableAndMatch()
    {
        ulong seed = ArcadeTableRules.ComputeMatchSeed(12345UL, "ABC123", "s1", 0);
        Assert.Equal(seed, ArcadeTableRules.ComputeMatchSeed(12345UL, " abc123 ", "S1", 0));
        Assert.NotEqual(seed, ArcadeTableRules.ComputeMatchSeed(12346UL, "ABC123", "S1", 0));
        Assert.NotEqual(seed, ArcadeTableRules.ComputeMatchSeed(12345UL, "ABC124", "S1", 0));
        Assert.NotEqual(seed, ArcadeTableRules.ComputeMatchSeed(12345UL, "ABC123", "S2", 0));
        Assert.NotEqual(seed, ArcadeTableRules.ComputeMatchSeed(12345UL, "ABC123", "S1", 1));

        Assert.Equal("S-1", ArcadeTableRules.NormalizeTableId("  s-1  "));
        Assert.Equal(string.Empty, ArcadeTableRules.NormalizeTableId("??"));
        Assert.True(ArcadeTableRules.IsValidTableId("ARCHI_16-A"));
        Assert.False(ArcadeTableRules.IsValidTableId("плохой"));
        Assert.False(ArcadeTableRules.IsValidTableId(new string('A', 25)));
        Assert.Equal(2, ArcadeTableRules.ClampMaxSeats(-5));
        Assert.Equal(4, ArcadeTableRules.ClampMaxSeats(99));

        Assert.Equal("snake", ArcadeTableRules.KindToWire(ArcadeGameKind.Snake));
        Assert.Equal("darts", ArcadeTableRules.KindToWire(ArcadeGameKind.Darts));
        Assert.Equal("cards", ArcadeTableRules.KindToWire(ArcadeGameKind.Cards));
        Assert.True(ArcadeTableRules.TryParseKind(" DARTS ", out ArcadeGameKind darts));
        Assert.Equal(ArcadeGameKind.Darts, darts);
        Assert.False(ArcadeTableRules.TryParseKind("poker", out _));
        Assert.False(ArcadeTableRules.TryParseKind(null, out _));
        Assert.False(ArcadeTableRules.IsValidKind((ArcadeGameKind)99));
    }

    [Fact]
    public void Manager_SeatsLimitsReadyStart_ObserversAndHostLeave()
    {
        var manager = new ArcadeTableManager(12345UL, "ABC123");
        var states = new List<ArcadeTableView>();
        manager.StateProduced += states.Add;

        // Стол создаёт хост: место 0, готов, сгенерирован id.
        ArcadeActionResult created = manager.CreateTable(Host, "Host", ArcadeGameKind.Snake, maxSeats: 2);
        Assert.True(created.Ok);
        Assert.Equal("S1", created.TableId);
        Assert.True(states.Count > 0);
        ArcadeTableView waiting = states[^1];
        Assert.Equal((int)ArcadeTablePhase.Waiting, waiting.Phase);
        Assert.Single(waiting.Seats);
        Assert.Equal(0, waiting.Seats[0].SeatIndex);
        Assert.Equal(Host, waiting.Seats[0].PlayerId);
        Assert.Equal("Host", waiting.Seats[0].Name);
        Assert.True(waiting.Seats[0].IsHost);
        Assert.True(waiting.Seats[0].Ready);
        Assert.True(ArcadeViewValidator.IsValid(waiting));

        // Хост уже за столом — второй стол ему недоступен.
        Assert.Equal(ArcadeErrors.Busy, manager.CreateTable(Host, "Host", ArcadeGameKind.Darts).Error);

        // Второй игрок занимает место; третий при полном столе получает отказ, но может наблюдать.
        Assert.True(manager.Join(Bob, "Bob", "s1").Ok);
        ArcadeTableView two = states[^1];
        Assert.Equal(2, two.Seats.Count);
        Assert.False(two.Seats[1].Ready);
        Assert.Equal(ArcadeErrors.Full, manager.Join(Ann, "Ann", "S1").Error);
        Assert.True(manager.Join(Ann, "Ann", "S1", observe: true).Ok);
        ArcadeTableView withObserver = states[^1];
        Assert.Single(withObserver.Observers);
        Assert.Equal(Ann, withObserver.Observers[0].PlayerId);
        Assert.True(ArcadeViewValidator.IsValid(withObserver));

        // Наблюдатель не может слать ввод; хост не может стартовать, пока не все готовы.
        Assert.Equal(ArcadeErrors.Forbidden, manager.Input(Ann, "S1", ArcadeInputAction.Up).Error);
        Assert.Equal(ArcadeErrors.NotReady, manager.Start(Host, "S1").Error);

        // Готовность: не-хост может менять, хост — всегда готов; старт только у хоста комнаты.
        Assert.True(manager.Input(Bob, "S1", ArcadeInputAction.Ready, 1.0).Ok);
        Assert.True(states[^1].Seats.Single(seat => seat.PlayerId == Bob).Ready);
        Assert.Equal(ArcadeErrors.Forbidden, manager.Start(Bob, "S1").Error);
        Assert.True(manager.Start(Host, "S1").Ok);
        ArcadeTableView playing = states[^1];
        Assert.Equal((int)ArcadeTablePhase.Playing, playing.Phase);
        Assert.Equal(2, playing.Snake.Count);
        Assert.Equal(0, playing.RoundCount);
        Assert.Equal(0, playing.ActivePlayerId);
        Assert.Equal(ArcadeTableRules.ComputeMatchSeed(12345UL, "ABC123", "S1", 0), playing.MatchSeed);
        Assert.True(ArcadeViewValidator.IsValid(playing));

        // Во время матча новое место занять нельзя (только наблюдать), дубль входа идемпотентен.
        Assert.True(manager.Join(Bob, "Bob", "S1").Ok);
        Assert.Equal(2, states[^1].Seats.Count);
        ArcadeTableView snapshot = states[^1];

        // Наблюдатель уходит без изменения мест.
        Assert.True(manager.Leave(Ann, "S1").Ok);
        Assert.Empty(states[^1].Observers);
        Assert.Equal(2, states[^1].Seats.Count);

        // Выход хоста закрывает стол и рассылает Closed.
        Assert.True(manager.Leave(Host, "S1").Ok);
        Assert.False(manager.ContainsTable("S1"));
        ArcadeTableView closed = states[^1];
        Assert.Equal((int)ArcadeTablePhase.Closed, closed.Phase);
        Assert.Empty(closed.Seats);
        Assert.True(ArcadeViewValidator.IsValid(closed));
        Assert.Equal(ArcadeErrors.NotFound, manager.Leave(Host, "S1").Error);
        Assert.Equal(ArcadeErrors.NotFound, manager.Join(Host, "Host", "S1").Error);
        Assert.Equal(2, snapshot.Seats.Count);
    }

    [Fact]
    public void Manager_ClientCanCreateTable_ButOnlyRoomHostStarts()
    {
        var manager = new ArcadeTableManager(777UL, "ROOM42");
        var states = new List<ArcadeTableView>();
        manager.StateProduced += states.Add;

        ArcadeActionResult created = manager.CreateTable(Bob, "Bob", ArcadeGameKind.Darts, maxSeats: 3);
        Assert.True(created.Ok);
        Assert.Equal("D1", created.TableId);
        ArcadeTableView waiting = states[^1];
        Assert.Equal(Bob, waiting.Seats[0].PlayerId);
        Assert.False(waiting.Seats[0].IsHost);
        Assert.True(waiting.Seats[0].Ready);

        // Хост комнаты входит вторым и может стартовать; создатель-клиент — нет.
        Assert.True(manager.Join(Host, "Host", "D1").Ok);
        ArcadeTableView two = states[^1];
        Assert.Equal(Host, two.Seats.Single(seat => seat.PlayerId == Host).PlayerId);
        Assert.True(two.Seats.Single(seat => seat.PlayerId == Host).IsHost);
        Assert.True(two.Seats.Single(seat => seat.PlayerId == Host).Ready);
        Assert.Equal(ArcadeErrors.Forbidden, manager.Start(Bob, "D1").Error);
        Assert.True(manager.Start(Host, "D1").Ok);
        Assert.Equal((int)ArcadeTablePhase.Playing, states[^1].Phase);
        Assert.Equal(2, states[^1].Darts.Count);
        Assert.Equal(Bob, states[^1].ActivePlayerId);
        Assert.Equal(ArcadeTableRules.ComputeMatchSeed(777UL, "ROOM42", "D1", 0), states[^1].MatchSeed);

        // Один игрок — один стол.
        Assert.Equal(ArcadeErrors.Busy, manager.CreateTable(Bob, "Bob", ArcadeGameKind.Cards).Error);
    }

    [Fact]
    public void Manager_TableLimitAndExplicitIds_AreEnforced()
    {
        var manager = new ArcadeTableManager(1UL, "ABC123");
        for (int i = 1; i <= ArcadeTableRules.MaxTables; i++)
        {
            int playerId = 10 + i;
            ArcadeActionResult result = manager.CreateTable(playerId, "P" + i, ArcadeGameKind.Snake, 2);
            Assert.True(result.Ok, result.Error);
            Assert.Equal("S" + i, result.TableId);
        }

        Assert.Equal(ArcadeErrors.Busy, manager.CreateTable(10 + 1, "P1", ArcadeGameKind.Darts).Error);
        Assert.Equal(ArcadeErrors.Limit, manager.CreateTable(100, "Extra", ArcadeGameKind.Darts).Error);
        Assert.Equal(ArcadeErrors.Forbidden, manager.CreateTable(0, "Zero", ArcadeGameKind.Darts).Error);

        var second = new ArcadeTableManager(1UL, "ABC123");
        Assert.True(second.CreateTable(Host, "Host", ArcadeGameKind.Darts, 2, "S1").Ok);
        Assert.Equal(ArcadeErrors.Exists, second.CreateTable(99, "P", ArcadeGameKind.Darts, 2, "S1").Error);
        Assert.Equal(ArcadeErrors.Invalid, second.CreateTable(98, "P", (ArcadeGameKind)99).Error);
        Assert.Equal(ArcadeErrors.Invalid, second.CreateTable(97, "P", ArcadeGameKind.Darts, 2, "??").Error);
        Assert.Equal(ArcadeErrors.Invalid, second.Input(Bob, "S1", (ArcadeInputAction)999).Error);
    }

    [Fact]
    public void SnakeMatch_IsDeterministic_AndFinishesWithResult()
    {
        (ArcadeTableManager Manager, ArcadeTableView Final, ArcadeResultView Result) Run()
        {
            var manager = new ArcadeTableManager(12345UL, "ABC123");
            var states = new List<ArcadeTableView>();
            var results = new List<ArcadeResultView>();
            manager.StateProduced += states.Add;
            manager.ResultProduced += results.Add;

            Assert.True(manager.CreateTable(Host, "Host", ArcadeGameKind.Snake, 2).Ok);
            Assert.True(manager.Join(Bob, "Bob", "S1").Ok);
            Assert.True(manager.Input(Bob, "S1", ArcadeInputAction.Ready, 1.0).Ok);
            Assert.True(manager.Start(Host, "S1").Ok);
            string seedBefore = NetMessageCodec.Encode(new ArcadeStateMessage("S1", "snake", 1, 0, states[^1]));

            Assert.True(manager.Input(Host, "S1", ArcadeInputAction.Up).Ok);
            Assert.True(manager.Input(Bob, "S1", ArcadeInputAction.Up).Ok);
            // Слишком частый повторный ввод хоста отклоняется троттлингом.
            Assert.Equal(ArcadeErrors.Throttled, manager.Input(Host, "S1", ArcadeInputAction.Right).Error);

            for (int i = 0; i < 4; i++)
            {
                manager.Advance(ArcadeTableRules.ArcadeTickMs);
            }

            ArcadeTableView moved = states[^1];
            Assert.Equal(2, moved.Snake.Count);
            foreach (ArcadeSnakeSeatView snake in moved.Snake)
            {
                Assert.Equal(12, snake.Body[0].X);
                Assert.Equal(7, snake.Body[0].Y);
                Assert.Equal(3, snake.Body.Count);
            }

            Assert.NotEqual(seedBefore, NetMessageCodec.Encode(new ArcadeStateMessage("S1", "snake", 1, 0, moved)));

            // После 20 мс троттлинг проходит; очередь направлений принимает поворот.
            manager.Advance(20);
            Assert.True(manager.Input(Host, "S1", ArcadeInputAction.Right).Ok);
            Assert.Equal(ArcadeErrors.Forbidden, manager.Input(Ann, "S1", ArcadeInputAction.Up).Error);

            int guard = 0;
            while (states[^1].Phase == (int)ArcadeTablePhase.Playing && guard < 2500)
            {
                manager.Advance(ArcadeTableRules.ArcadeTickMs);
                guard++;
            }

            Assert.Equal((int)ArcadeTablePhase.Finished, states[^1].Phase);
            ArcadeResultView result = Assert.Single(results);
            Assert.Equal("S1", result.TableId);
            Assert.Equal("snake", result.Kind);
            Assert.Equal(0, result.MatchIndex);
            Assert.Equal(2, result.Scores.Count);
            Assert.NotEmpty(result.WinnerPlayerIds);
            Assert.True(ArcadeViewValidator.IsValid(states[^1]));
            Assert.True(ArcadeViewValidator.IsValid(result));
            return (manager, states[^1], result);
        }

        var first = Run();
        var second = Run();
        Assert.Equal(
            NetMessageCodec.Encode(new ArcadeStateMessage("S1", "snake", first.Final.Phase, first.Final.Revision, first.Final)),
            NetMessageCodec.Encode(new ArcadeStateMessage("S1", "snake", second.Final.Phase, second.Final.Revision, second.Final)));
        Assert.Equal(
            NetMessageCodec.Encode(new ArcadeResultMessage("S1", "snake", 0, first.Result.Revision, first.Result)),
            NetMessageCodec.Encode(new ArcadeResultMessage("S1", "snake", 0, second.Result.Revision, second.Result)));
        Assert.Equal(first.Result.WinnerPlayerIds, second.Result.WinnerPlayerIds);
    }

    [Fact]
    public void DartsMatch_TurnsThrottleTimeoutDisconnectAndDeterministicTie()
    {
        (ArcadeTableManager Manager, ArcadeTableView Final, ArcadeResultView Result) RunFullMatch()
        {
            var manager = new ArcadeTableManager(555UL, "ABC123");
            var states = new List<ArcadeTableView>();
            var results = new List<ArcadeResultView>();
            manager.StateProduced += states.Add;
            manager.ResultProduced += results.Add;

            Assert.True(manager.CreateTable(Host, "Host", ArcadeGameKind.Darts, 2).Ok);
            Assert.True(manager.Join(Bob, "Bob", "D1").Ok);
            Assert.True(manager.Input(Bob, "D1", ArcadeInputAction.Ready, 1.0).Ok);
            Assert.True(manager.Start(Host, "D1").Ok);
            Assert.Equal(Host, states[^1].ActivePlayerId);
            Assert.Equal(ArcadeTableRules.DartsRounds, states[^1].RoundCount);
            Assert.Equal(0, states[^1].RoundIndex);

            // Не тот игрок, плохие числа.
            Assert.Equal(ArcadeErrors.NotYourTurn, manager.Input(Bob, "D1", ArcadeInputAction.ThrowDart, 0.0, 0.65).Error);
            Assert.Equal(ArcadeErrors.Invalid, manager.Input(Host, "D1", ArcadeInputAction.ThrowDart, double.NaN, 0.65).Error);
            Assert.Equal(ArcadeErrors.Invalid, manager.Input(Host, "D1", ArcadeInputAction.CardsHit).Error);

            // Первый бросок по центру «20» с силой 0.65 гарантированно даёт 20 (разброс не выбивает из зоны).
            Assert.True(manager.Input(Host, "D1", ArcadeInputAction.ThrowDart, 0.0, 0.65).Ok);
            ArcadeTableView afterThrow = states[^1];
            ArcadeDartsSeatView hostSeat = afterThrow.Darts.Single(seat => seat.PlayerId == Host);
            Assert.Equal(20, hostSeat.TotalScore);
            Assert.Equal(1, hostSeat.DartsInTurn);
            Assert.Equal(Host, afterThrow.ActivePlayerId);
            Assert.NotNull(afterThrow.LastDart);
            Assert.Equal(Host, afterThrow.LastDart!.PlayerId);
            Assert.Equal(20, afterThrow.LastDart.Points);
            Assert.Equal(1, afterThrow.LastDart.DartInTurn);
            Assert.Equal(0, afterThrow.RoundIndex);

            // Мгновенный повтор — троттлинг; после тика 50 мс — снова можно.
            Assert.Equal(ArcadeErrors.Throttled, manager.Input(Host, "D1", ArcadeInputAction.ThrowDart, 0.0, 0.65).Error);
            manager.Advance(ArcadeTableRules.ArcadeTickMs);

            for (int round = 0; round < ArcadeTableRules.DartsRounds; round++)
            {
                int hostDarts = round == 0 ? 1 : 0;
                for (int dart = hostDarts; dart < DartsRules.DartsPerTurn; dart++)
                {
                    Assert.True(manager.Input(Host, "D1", ArcadeInputAction.ThrowDart, 0.0, 0.65).Ok);
                    manager.Advance(ArcadeTableRules.ArcadeTickMs);
                }

                if (round == 0)
                {
                    Assert.Equal(Bob, states[^1].ActivePlayerId);
                }

                for (int dart = 0; dart < DartsRules.DartsPerTurn; dart++)
                {
                    Assert.True(manager.Input(Bob, "D1", ArcadeInputAction.ThrowDart, 0.0, 0.65).Ok);
                    manager.Advance(ArcadeTableRules.ArcadeTickMs);
                }
            }

            Assert.Equal((int)ArcadeTablePhase.Finished, states[^1].Phase);
            Assert.Equal(180, states[^1].Darts.Single(seat => seat.PlayerId == Host).TotalScore);
            Assert.Equal(180, states[^1].Darts.Single(seat => seat.PlayerId == Bob).TotalScore);
            ArcadeResultView result = Assert.Single(results);
            Assert.Equal(new[] { Host, Bob }, result.WinnerPlayerIds);
            Assert.Equal(180, result.Scores.Single(score => score.PlayerId == Host).Score);
            Assert.True(ArcadeViewValidator.IsValid(result));
            return (manager, states[^1], result);
        }

        var first = RunFullMatch();
        var second = RunFullMatch();
        Assert.Equal(
            NetMessageCodec.Encode(new ArcadeStateMessage("D1", "darts", first.Final.Phase, first.Final.Revision, first.Final)),
            NetMessageCodec.Encode(new ArcadeStateMessage("D1", "darts", second.Final.Phase, second.Final.Revision, second.Final)));
        Assert.Equal(first.Result.WinnerPlayerIds, second.Result.WinnerPlayerIds);

        // Таймаут хода: через 30 секунд хост автоматически бросает оставшиеся дротики хода.
        var timeout = new ArcadeTableManager(9UL, "ABC123");
        var timeoutStates = new List<ArcadeTableView>();
        timeout.StateProduced += timeoutStates.Add;
        Assert.True(timeout.CreateTable(Host, "Host", ArcadeGameKind.Darts, 2).Ok);
        Assert.True(timeout.Join(Bob, "Bob", "D1").Ok);
        Assert.True(timeout.Input(Bob, "D1", ArcadeInputAction.Ready, 1.0).Ok);
        Assert.True(timeout.Start(Host, "D1").Ok);
        for (int i = 0; i < ArcadeTableRules.TurnTimeoutMs / 1000; i++)
        {
            timeout.Advance(1000);
        }

        ArcadeTableView timedOut = timeoutStates[^1];
        Assert.Equal(60, timedOut.Darts.Single(seat => seat.PlayerId == Host).TotalScore);
        Assert.Equal(Bob, timedOut.ActivePlayerId);
        Assert.Equal(0, timedOut.Darts.Single(seat => seat.PlayerId == Bob).DartsInTurn);

        // Отключение активного игрока при 3 местах: матч идёт дальше, его ход доигрывается автоматически.
        var three = new ArcadeTableManager(9UL, "ABC123");
        var threeStates = new List<ArcadeTableView>();
        var threeResults = new List<ArcadeResultView>();
        three.StateProduced += threeStates.Add;
        three.ResultProduced += threeResults.Add;
        Assert.True(three.CreateTable(Host, "Host", ArcadeGameKind.Darts, 3).Ok);
        Assert.True(three.Join(Bob, "Bob", "D1").Ok);
        Assert.True(three.Join(Ann, "Ann", "D1").Ok);
        Assert.True(three.Input(Bob, "D1", ArcadeInputAction.Ready, 1.0).Ok);
        Assert.True(three.Input(Ann, "D1", ArcadeInputAction.Ready, 1.0).Ok);
        Assert.True(three.Start(Host, "D1").Ok);
        for (int dart = 0; dart < DartsRules.DartsPerTurn; dart++)
        {
            Assert.True(three.Input(Host, "D1", ArcadeInputAction.ThrowDart, 0.0, 0.65).Ok);
            three.Advance(ArcadeTableRules.ArcadeTickMs);
        }

        Assert.Equal(Bob, threeStates[^1].ActivePlayerId);
        three.Disconnect(Bob);
        ArcadeTableView afterDisconnect = threeStates[^1];
        Assert.Equal((int)ArcadeTablePhase.Playing, afterDisconnect.Phase);
        Assert.False(afterDisconnect.Seats.Single(seat => seat.PlayerId == Bob).Connected);
        three.Advance(ArcadeTableRules.ArcadeTickMs);
        ArcadeTableView afterAuto = threeStates[^1];
        Assert.Equal(60, afterAuto.Darts.Single(seat => seat.PlayerId == Bob).TotalScore);
        Assert.Equal(Ann, afterAuto.ActivePlayerId);
        Assert.Empty(threeResults);
    }

    [Fact]
    public void CardsMatch_SequentialTurnsBettingHoleCardAndDeterministicResult()
    {
        (ArcadeTableView Final, ArcadeResultView Result) Run(bool adjustBets)
        {
            var manager = new ArcadeTableManager(2026UL, "ABC123");
            var states = new List<ArcadeTableView>();
            var results = new List<ArcadeResultView>();
            manager.StateProduced += states.Add;
            manager.ResultProduced += results.Add;

            Assert.True(manager.CreateTable(Host, "Host", ArcadeGameKind.Cards, 2).Ok);
            Assert.True(manager.Join(Bob, "Bob", "C1").Ok);
            Assert.True(manager.Input(Bob, "C1", ArcadeInputAction.Ready, 1.0).Ok);
            Assert.True(manager.Start(Host, "C1").Ok);
            Assert.Equal(ArcadeTableRules.CardsRounds, states[^1].RoundCount);
            Assert.True(states[^1].Cards.Count == 2);
            foreach (ArcadeCardsSeatView cards in states[^1].Cards)
            {
                Assert.Equal(TwentyOneRules.DefaultBet, cards.Bet);
                if (cards.Phase == (int)TwentyOnePhase.PlayerTurn)
                {
                    Assert.Equal(TwentyOneRules.StartingChips - TwentyOneRules.DefaultBet, cards.Chips);
                    Assert.True(cards.DealerHoleHidden);
                    Assert.Single(cards.DealerCards);
                    Assert.Equal(2, cards.PlayerCards.Count);
                }
                else
                {
                    // Натуральный блекджек/перебор могли завершить раунд сразу после раздачи.
                    Assert.InRange(
                        cards.Chips,
                        TwentyOneRules.StartingChips - TwentyOneRules.DefaultBet,
                        TwentyOneRules.StartingChips + (TwentyOneRules.DefaultBet * 3 / 2));
                }
            }

            int handledBettingRound = -1;
            bool wrongTurnChecked = false;
            for (int guard = 0; guard < 300 && states[^1].Phase == (int)ArcadeTablePhase.Playing; guard++)
            {
                ArcadeTableView view = states[^1];
                if (view.BettingOpen)
                {
                    Assert.Equal(0, view.ActivePlayerId);
                    if (handledBettingRound != view.RoundIndex)
                    {
                        handledBettingRound = view.RoundIndex;
                        if (adjustBets)
                        {
                            ArcadeCardsSeatView hostBefore = view.Cards.Single(c => c.PlayerId == Host);
                            int hostBet = hostBefore.Bet;
                            Assert.True(manager.Input(Host, "C1", ArcadeInputAction.CardsBetUp).Ok);
                            Assert.True(manager.Input(Bob, "C1", ArcadeInputAction.CardsBetDown).Ok);
                            ArcadeTableView afterBets = states[^1];
                            Assert.True(afterBets.BettingOpen);
                            int expectedHostBet = hostBet >= TwentyOneRules.MaxBet
                                ? hostBet
                                : hostBet + TwentyOneRules.BetStep;
                            Assert.Equal(expectedHostBet, afterBets.Cards.Single(c => c.PlayerId == Host).Bet);
                            manager.Advance(ArcadeTableRules.ArcadeTickMs);
                        }
                    }

                    Assert.True(manager.Input(Host, "C1", ArcadeInputAction.CardsDeal).Ok);
                    manager.Advance(ArcadeTableRules.ArcadeTickMs);
                    if (states[^1].BettingOpen)
                    {
                        // Второй игрок ещё не подтвердил ставку — ждём его.
                        Assert.True(manager.Input(Bob, "C1", ArcadeInputAction.CardsDeal).Ok);
                        manager.Advance(ArcadeTableRules.ArcadeTickMs);
                    }

                    continue;
                }

                int active = view.ActivePlayerId;
                if (active == 0)
                {
                    manager.Advance(ArcadeTableRules.ArcadeTickMs);
                    continue;
                }

                ArcadeCardsSeatView activeSeat = view.Cards.Single(c => c.PlayerId == active);
                Assert.Equal((int)TwentyOnePhase.PlayerTurn, activeSeat.Phase);
                if (!wrongTurnChecked)
                {
                    wrongTurnChecked = true;
                    int other = active == Host ? Bob : Host;
                    Assert.Equal(ArcadeErrors.NotYourTurn, manager.Input(other, "C1", ArcadeInputAction.CardsHit).Error);
                }

                ArcadeInputAction action = activeSeat.PlayerTotal <= 11
                    ? ArcadeInputAction.CardsHit
                    : ArcadeInputAction.CardsStand;
                Assert.True(manager.Input(active, "C1", action).Ok);
                manager.Advance(ArcadeTableRules.ArcadeTickMs);
            }

            Assert.True(wrongTurnChecked);
            Assert.Equal((int)ArcadeTablePhase.Finished, states[^1].Phase);
            ArcadeResultView result = Assert.Single(results);
            Assert.Equal("C1", result.TableId);
            Assert.Equal("cards", result.Kind);
            Assert.Equal(2, result.Scores.Count);
            Assert.NotEmpty(result.WinnerPlayerIds);
            Assert.True(ArcadeViewValidator.IsValid(states[^1]));
            Assert.True(ArcadeViewValidator.IsValid(result));
            return (states[^1], result);
        }

        var plain1 = Run(adjustBets: false);
        var plain2 = Run(adjustBets: false);
        Assert.Equal(
            NetMessageCodec.Encode(new ArcadeResultMessage("C1", "cards", 0, plain1.Result.Revision, plain1.Result)),
            NetMessageCodec.Encode(new ArcadeResultMessage("C1", "cards", 0, plain2.Result.Revision, plain2.Result)));
        Assert.Equal(plain1.Result.WinnerPlayerIds, plain2.Result.WinnerPlayerIds);
        Assert.Equal(plain1.Result.Scores.Select(s => s.Score), plain2.Result.Scores.Select(s => s.Score));

        var withBets = Run(adjustBets: true);
        Assert.NotEmpty(withBets.Result.Scores);
    }

    [Fact]
    public void CardsMatch_TimeoutAutoStands_AndRematchStartsNewSeed()
    {
        var manager = new ArcadeTableManager(4242UL, "ROOM99");
        var states = new List<ArcadeTableView>();
        var results = new List<ArcadeResultView>();
        manager.StateProduced += states.Add;
        manager.ResultProduced += results.Add;
        Assert.True(manager.CreateTable(Host, "Host", ArcadeGameKind.Cards, 2).Ok);
        Assert.True(manager.Join(Bob, "Bob", "C1").Ok);
        Assert.True(manager.Input(Bob, "C1", ArcadeInputAction.Ready, 1.0).Ok);
        Assert.True(manager.Start(Host, "C1").Ok);
        ulong firstSeed = states[^1].MatchSeed;

        // 30 секунд без ввода: активный игрок автоматически «хватит», ход переходит дальше.
        ArcadeTableView before = states[^1];
        for (int i = 0; i < ArcadeTableRules.TurnTimeoutMs / 1000; i++)
        {
            manager.Advance(1000);
        }

        ArcadeTableView afterTimeout = states[^1];
        Assert.True(
            afterTimeout.Revision > before.Revision
            && (afterTimeout.ActivePlayerId != before.ActivePlayerId
                || afterTimeout.BettingOpen
                || afterTimeout.Phase != before.Phase
                || afterTimeout.Cards.Sum(c => c.RoundsPlayed) > before.Cards.Sum(c => c.RoundsPlayed)));

        // Доигрываем матч таймаутами (30 с на ход, 15 с на ставки).
        int guard = 0;
        while (states[^1].Phase == (int)ArcadeTablePhase.Playing && guard < 400)
        {
            manager.Advance(1000);
            guard++;
        }

        Assert.Equal((int)ArcadeTablePhase.Finished, states[^1].Phase);
        Assert.Single(results);
        Assert.Empty(states[^1].RematchVotePlayerIds());

        // Реванш: голос хоста ещё не стартует; голос второго игрока запускает новый матч с новым сидом.
        Assert.Equal(ArcadeErrors.WrongPhase, manager.Input(Bob, "C1", ArcadeInputAction.CardsHit).Error);
        Assert.True(manager.Rematch(Host, "C1").Ok);
        Assert.Equal((int)ArcadeTablePhase.Finished, states[^1].Phase);
        Assert.True(states[^1].Seats.Single(s => s.PlayerId == Host).RematchVote);
        Assert.True(manager.Rematch(Host, "C1").Ok);
        Assert.Equal((int)ArcadeTablePhase.Finished, states[^1].Phase);
        Assert.True(manager.Rematch(Bob, "C1").Ok);
        ArcadeTableView rematch = states[^1];
        Assert.Equal((int)ArcadeTablePhase.Playing, rematch.Phase);
        Assert.Equal(1, rematch.MatchIndex);
        Assert.NotEqual(firstSeed, rematch.MatchSeed);
        Assert.Equal(ArcadeTableRules.ComputeMatchSeed(4242UL, "ROOM99", "C1", 1), rematch.MatchSeed);
        Assert.Empty(rematch.WinnerPlayerIds);
        Assert.All(rematch.Seats, seat => Assert.False(seat.RematchVote));
        Assert.Equal(2, rematch.Cards.Count);
    }

    [Fact]
    public void Manager_LeaveDuringMatch_FinishesWithRemainingPlayer_AndAllowsRematchAfterJoin()
    {
        var manager = new ArcadeTableManager(31337UL, "ABC123");
        var states = new List<ArcadeTableView>();
        var results = new List<ArcadeResultView>();
        manager.StateProduced += states.Add;
        manager.ResultProduced += results.Add;
        Assert.True(manager.CreateTable(Host, "Host", ArcadeGameKind.Darts, 2).Ok);
        Assert.True(manager.Join(Bob, "Bob", "D1").Ok);
        Assert.True(manager.Input(Bob, "D1", ArcadeInputAction.Ready, 1.0).Ok);
        Assert.True(manager.Start(Host, "D1").Ok);
        Assert.True(manager.Input(Host, "D1", ArcadeInputAction.ThrowDart, 0.0, 0.65).Ok);

        // Bob выходит из-за стола во время матча: матч завершается победой оставшегося хоста.
        Assert.True(manager.Leave(Bob, "D1").Ok);
        ArcadeTableView finished = states[^1];
        Assert.Equal((int)ArcadeTablePhase.Finished, finished.Phase);
        Assert.Single(finished.Seats);
        Assert.Equal(Host, finished.Seats[0].PlayerId);
        ArcadeResultView result = Assert.Single(results);
        Assert.Equal(new[] { Host }, result.WinnerPlayerIds);

        // Одному реванш недоступен; новый игрок может занять свободное место и проголосовать.
        Assert.Equal(ArcadeErrors.NotEnoughPlayers, manager.Rematch(Host, "D1").Error);
        Assert.True(manager.Join(Bob, "Bob", "D1").Ok);
        Assert.Equal((int)ArcadeTablePhase.Finished, states[^1].Phase);
        Assert.True(manager.Rematch(Host, "D1").Ok);
        Assert.True(manager.Rematch(Bob, "D1").Ok);
        Assert.Equal((int)ArcadeTablePhase.Playing, states[^1].Phase);
        Assert.Equal(1, states[^1].MatchIndex);
        Assert.Equal(2, states[^1].Seats.Count);
        Assert.Equal(2, states[^1].Darts.Count);
    }

    [Fact]
    public void Codec_ArcadeStateAndResultMessages_RoundTripWithCamelCase()
    {
        var manager = new ArcadeTableManager(888UL, "ABC123");
        var states = new List<ArcadeTableView>();
        var results = new List<ArcadeResultView>();
        manager.StateProduced += states.Add;
        manager.ResultProduced += results.Add;
        Assert.True(manager.CreateTable(Host, "Host", ArcadeGameKind.Darts, 3).Ok);
        Assert.True(manager.Join(Bob, "Bob", "D1").Ok);
        Assert.True(manager.Join(Ann, "Ann", "D1", observe: true).Ok);
        Assert.True(manager.Input(Bob, "D1", ArcadeInputAction.Ready, 1.0).Ok);
        Assert.True(manager.Start(Host, "D1").Ok);
        Assert.True(manager.Input(Host, "D1", ArcadeInputAction.ThrowDart, 0.0, 0.65).Ok);
        ArcadeTableView view = states[^1];

        var stateMessage = new ArcadeStateMessage(view.TableId, view.Kind, view.Phase, view.Revision, view);
        string stateJson = NetMessageCodec.Encode(stateMessage);
        var stateObj = JObject.Parse(stateJson);
        Assert.Equal("arcade_state", (string?)stateObj["type"]);
        Assert.Equal("D1", (string?)stateObj["tableId"]);
        Assert.Equal("darts", (string?)stateObj["kind"]);
        Assert.Equal((int)ArcadeTablePhase.Playing, (int)stateObj["phase"]!);
        Assert.Equal(view.Revision, (int)stateObj["revision"]!);
        Assert.Equal("D1", (string?)stateObj["state"]!["tableId"]);
        Assert.Equal(Bob, (int)stateObj["state"]!["seats"]![1]!["playerId"]!);
        Assert.Equal("Bob", (string?)stateObj["state"]!["seats"]![1]!["name"]);
        Assert.Single((JArray)stateObj["state"]!["observers"]!);
        Assert.Equal("Ann", (string?)stateObj["state"]!["observers"]![0]!["name"]);
        Assert.Equal(20, (int)stateObj["state"]!["darts"]![0]!["totalScore"]!);
        Assert.Equal(Host, (int)stateObj["state"]!["lastDart"]!["playerId"]!);

        var decodedState = Assert.IsType<ArcadeStateMessage>(NetMessageCodec.Decode(stateJson));
        Assert.Equal("D1", decodedState.TableId);
        Assert.Equal("darts", decodedState.Kind);
        Assert.Equal(view.Revision, decodedState.Revision);
        Assert.True(ArcadeViewValidator.IsValid(decodedState.State));
        Assert.Equal(view.MatchSeed, decodedState.State.MatchSeed);
        Assert.Equal(2, decodedState.State.Seats.Count);
        Assert.Equal(Bob, decodedState.State.Seats[1].PlayerId);
        Assert.Equal("Bob", decodedState.State.Seats[1].Name);
        Assert.Equal(Ann, decodedState.State.Observers[0].PlayerId);
        Assert.Equal(20, decodedState.State.Darts[0].TotalScore);
        Assert.Equal(view.LastDart!.Points, decodedState.State.LastDart!.Points);
        Assert.Equal(view.LastDart.LandedAngleDegrees, decodedState.State.LastDart.LandedAngleDegrees, 12);

        var resultView = new ArcadeResultView
        {
            TableId = "D1",
            Kind = "darts",
            MatchIndex = 0,
            Revision = view.Revision + 1,
            WinnerPlayerIds = new List<int> { Host },
            Scores = new List<ArcadeResultScoreView>
            {
                new() { PlayerId = Host, Name = "Host", Score = 20 },
                new() { PlayerId = Bob, Name = "Bob", Score = 0 },
            },
        };
        var resultMessage = new ArcadeResultMessage("D1", "darts", 0, resultView.Revision, resultView);
        string resultJson = NetMessageCodec.Encode(resultMessage);
        var resultObj = JObject.Parse(resultJson);
        Assert.Equal("arcade_result", (string?)resultObj["type"]);
        var decodedResult = Assert.IsType<ArcadeResultMessage>(NetMessageCodec.Decode(resultJson));
        Assert.Equal(1, decodedResult.Result.WinnerPlayerIds[0]);
        Assert.Equal(20, decodedResult.Result.Scores[0].Score);
        Assert.Equal("Host", decodedResult.Result.Scores[0].Name);
        Assert.True(ArcadeViewValidator.IsValid(decodedResult.Result));

        // Клиентские сообщения.
        var create = new ArcadeCreateClientMessage("cards", 3, "C7");
        string createJson = NetMessageCodec.Encode(create);
        Assert.Equal("arcade_create", (string?)JObject.Parse(createJson)["type"]);
        var createBack = Assert.IsType<ArcadeCreateClientMessage>(NetMessageCodec.Decode(createJson));
        Assert.Equal("cards", createBack.Kind);
        Assert.Equal(3, createBack.MaxSeats);
        Assert.Equal("C7", createBack.TableId);

        var joinBack = Assert.IsType<ArcadeJoinClientMessage>(
            NetMessageCodec.Decode(NetMessageCodec.Encode(new ArcadeJoinClientMessage("D1", observe: true))));
        Assert.Equal("D1", joinBack.TableId);
        Assert.True(joinBack.Observe);

        var leaveBack = Assert.IsType<ArcadeLeaveClientMessage>(
            NetMessageCodec.Decode(NetMessageCodec.Encode(new ArcadeLeaveClientMessage("D1"))));
        Assert.Equal("D1", leaveBack.TableId);

        var inputBack = Assert.IsType<ArcadeInputClientMessage>(
            NetMessageCodec.Decode(NetMessageCodec.Encode(new ArcadeInputClientMessage("D1", 5, 12.5, 0.65))));
        Assert.Equal("D1", inputBack.TableId);
        Assert.Equal(5, inputBack.Action);
        Assert.Equal(12.5, inputBack.Value);
        Assert.Equal(0.65, inputBack.Value2);

        var rematchBack = Assert.IsType<ArcadeRematchClientMessage>(
            NetMessageCodec.Decode(NetMessageCodec.Encode(new ArcadeRematchClientMessage("D1"))));
        Assert.Equal("D1", rematchBack.TableId);
    }

    [Fact]
    public void Codec_ArcadeDefaultsUnknownFieldsAndMalformedData()
    {
        var empty = Assert.IsType<ArcadeInputClientMessage>(NetMessageCodec.Decode("{\"type\":\"arcade_input\"}"));
        Assert.Equal(string.Empty, empty.TableId);
        Assert.Equal(0, empty.Action);
        Assert.Equal(0.0, empty.Value);
        Assert.Equal(0.0, empty.Value2);

        var tolerant = Assert.IsType<ArcadeJoinClientMessage>(
            NetMessageCodec.Decode("{\"type\":\"ARCADE_JOIN\",\"tableId\":\"S1\",\"observe\":true,\"future\":[1,2]}"));
        Assert.Equal("S1", tolerant.TableId);
        Assert.True(tolerant.Observe);

        var emptyCreate = Assert.IsType<ArcadeCreateClientMessage>(NetMessageCodec.Decode("{\"type\":\"arcade_create\"}"));
        Assert.Equal(string.Empty, emptyCreate.Kind);
        Assert.Equal(ArcadeTableRules.MaxSeats, emptyCreate.MaxSeats);
        Assert.Equal(string.Empty, emptyCreate.TableId);

        var emptyState = Assert.IsType<ArcadeStateMessage>(NetMessageCodec.Decode("{\"type\":\"arcade_state\"}"));
        Assert.Equal(string.Empty, emptyState.TableId);
        Assert.False(ArcadeViewValidator.IsValid(emptyState.State));
        var emptyResult = Assert.IsType<ArcadeResultMessage>(NetMessageCodec.Decode("{\"type\":\"arcade_result\"}"));
        Assert.False(ArcadeViewValidator.IsValid(emptyResult.Result));

        // Битые данные: неверные типы/JSON/неизвестный тип.
        Assert.Throws<FormatException>(() => NetMessageCodec.Decode("{\"type\":\"arcade_state\",\"state\":\"broken\"}"));
        Assert.Throws<FormatException>(() => NetMessageCodec.Decode("{\"type\":\"arcade_input\",\"action\":{}}"));
        Assert.Throws<FormatException>(() => NetMessageCodec.Decode("{\"type\":\"arcade_state\",\"state\":{\"seats\":\"nope\"}}"));
        Assert.Throws<FormatException>(() => NetMessageCodec.Decode("{\"type\":\"arcade_unknown\"}"));
        Assert.Throws<FormatException>(() => NetMessageCodec.Decode("not json at all"));
        Assert.False(NetMessageCodec.TryDecode("{\"type\":\"arcade_result\",\"result\":{\"scores\":\"x\"}}", out _));

        // Старые типы не затронуты.
        Assert.IsType<PingMessage>(NetMessageCodec.Decode("{\"type\":\"ping\",\"t\":7}"));
        Assert.IsType<ChatClientMessage>(NetMessageCodec.Decode("{\"type\":\"chat\",\"text\":\"привет\"}"));
    }

    [Fact]
    public void ViewValidator_RejectsInvalidStatesAndResults()
    {
        Assert.False(ArcadeViewValidator.IsValid((ArcadeTableView?)null));
        Assert.False(ArcadeViewValidator.IsValid((ArcadeResultView?)null));

        ArcadeTableView Valid() => new()
        {
            TableId = "S1",
            Kind = "snake",
            Phase = (int)ArcadeTablePhase.Waiting,
            Revision = 1,
            MatchIndex = 0,
            MaxSeats = 4,
            Seats = new List<ArcadeSeatView>
            {
                new() { SeatIndex = 0, PlayerId = 1, Name = "Host", IsHost = true, Connected = true, Ready = true, Score = 0 },
            },
        };

        Assert.True(ArcadeViewValidator.IsValid(Valid()));
        Assert.False(ArcadeViewValidator.IsValid(new ArcadeTableView { TableId = "bad id!", Kind = "snake", Phase = 0, MaxSeats = 4 }));
        Assert.False(ArcadeViewValidator.IsValid(new ArcadeTableView { TableId = "S1", Kind = "poker", Phase = 0, MaxSeats = 4 }));
        Assert.False(ArcadeViewValidator.IsValid(new ArcadeTableView { TableId = "S1", Kind = "snake", Phase = 99, MaxSeats = 4 }));
        Assert.False(ArcadeViewValidator.IsValid(new ArcadeTableView { TableId = "S1", Kind = "snake", Phase = 0, MaxSeats = 1 }));

        ArcadeTableView duplicatePlayers = Valid();
        duplicatePlayers.Seats.Add(new ArcadeSeatView { SeatIndex = 1, PlayerId = 1, Name = "Dup" });
        Assert.False(ArcadeViewValidator.IsValid(duplicatePlayers));

        ArcadeTableView badSnake = Valid();
        badSnake.Snake.Add(new ArcadeSnakeSeatView
        {
            SeatIndex = 0,
            PlayerId = 1,
            Body = new List<ArcadeGridPointView> { new() { X = 99, Y = 0 } },
            Food = new ArcadeGridPointView { X = 1, Y = 1 },
            TickIntervalMs = SnakeRules.BaseTickIntervalMs,
        });
        Assert.False(ArcadeViewValidator.IsValid(badSnake));

        ArcadeTableView badCard = new()
        {
            TableId = "C1",
            Kind = "cards",
            Phase = (int)ArcadeTablePhase.Waiting,
            Revision = 1,
            MaxSeats = 4,
            Cards = new List<ArcadeCardsSeatView>
            {
                new()
                {
                    SeatIndex = 0,
                    PlayerId = 1,
                    PlayerCards = new List<ArcadeCardView> { new() { Suit = 0, Rank = 99 } },
                },
            },
        };
        Assert.False(ArcadeViewValidator.IsValid(badCard));

        ArcadeTableView badDart = new()
        {
            TableId = "D1",
            Kind = "darts",
            Phase = (int)ArcadeTablePhase.Waiting,
            Revision = 1,
            MaxSeats = 4,
            LastDart = new ArcadeDartsThrowView { PlayerId = 1, LandedAngleDegrees = double.NaN, LandedRadius = 0.5 },
        };
        Assert.False(ArcadeViewValidator.IsValid(badDart));

        Assert.False(ArcadeViewValidator.IsValid(new ArcadeResultView { TableId = "", Kind = "darts" }));
        Assert.False(ArcadeViewValidator.IsValid(new ArcadeResultView
        {
            TableId = "D1",
            Kind = "darts",
            Scores = new List<ArcadeResultScoreView> { new() { PlayerId = 1, Score = -1, Name = "X" } },
        }));
    }

    [Fact]
    public void RoomHost_Arcade_IsAuthoritative_ValidatesErrors_AndDoesNotTouchSnapshot()
    {
        var host = new RoomHost(123UL, hostName: "Host", roomCode: "ABC123");
        var hostStates = new List<ArcadeStateMessage>();
        var hostResults = new List<ArcadeResultMessage>();
        host.ArcadeStateBroadcast += message => hostStates.Add(message);
        host.ArcadeResultBroadcast += message => hostResults.Add(message);
        ArcadeFakeLink bob = Join(host, 1, "Bob");
        ArcadeFakeLink ann = Join(host, 2, "Ann");

        // До старта игры столы недоступны.
        bob.Deliver(new ArcadeCreateClientMessage("darts", 3));
        Assert.Equal("not_started", LastError(bob));

        Assert.True(host.StartGame());
        string snapshotBefore = MessageCodec.EncodePayload(host.LatestSnapshot!);
        string digestBefore = SnapshotDigest.Compute(host.LatestSnapshot!);

        // Клиент создаёт стол: хост подставляет его PlayerId/имя (авторитетно), id генерирует сам.
        bob.Deliver(new ArcadeCreateClientMessage("darts", 2, "  "));
        ArcadeStateMessage created = bob.Messages().OfType<ArcadeStateMessage>().Last();
        Assert.Equal("D1", created.TableId);
        Assert.Equal("darts", created.Kind);
        Assert.Equal((int)ArcadeTablePhase.Waiting, created.Phase);
        Assert.Single(created.State.Seats);
        Assert.Equal(Bob, created.State.Seats[0].PlayerId);
        Assert.Equal("Bob", created.State.Seats[0].Name);
        Assert.False(created.State.Seats[0].IsHost);
        Assert.True(created.State.Seats[0].Ready);
        Assert.Single(hostStates);

        // Хост входит вторым, стартует (создатель-клиент стартовать не может), остальные получают состояние.
        Assert.True(host.JoinArcadeTable("D1").Ok);
        bob.Deliver(new ArcadeInputClientMessage("D1", (int)ArcadeInputAction.Ready, 1));
        Assert.True(host.StartArcadeTable("D1").Ok);
        ArcadeTableView playing = hostStates[^1].State;
        Assert.Equal((int)ArcadeTablePhase.Playing, playing.Phase);
        Assert.Equal(Bob, playing.ActivePlayerId);
        Assert.Equal(2, playing.Darts.Count);

        // Снимок мира не изменился от аркадных действий.
        Assert.Equal(snapshotBefore, MessageCodec.EncodePayload(host.LatestSnapshot!));
        Assert.Equal(digestBefore, SnapshotDigest.Compute(host.LatestSnapshot!));

        // Ход принадлежит Bob; хост не может бросить за него.
        Assert.Equal(ArcadeErrors.NotYourTurn, host.SubmitArcadeInput("D1", ArcadeInputAction.ThrowDart, 0.0, 0.65).Error);
        bob.Deliver(new ArcadeInputClientMessage("D1", (int)ArcadeInputAction.ThrowDart, 0.0, 0.65));
        ArcadeTableView afterThrow = hostStates[^1].State;
        Assert.Equal(20, afterThrow.Darts.Single(d => d.PlayerId == Bob).TotalScore);
        Assert.Equal(Bob, afterThrow.LastDart!.PlayerId);
        Assert.Equal(20, afterThrow.LastDart.Points);
        Assert.Single(bob.Messages().OfType<ArcadeStateMessage>(), m => m.Revision == afterThrow.Revision);
        Assert.Single(ann.Messages().OfType<ArcadeStateMessage>(), m => m.Revision == afterThrow.Revision);

        // Троттлинг на игрока.
        bob.Deliver(new ArcadeInputClientMessage("D1", (int)ArcadeInputAction.ThrowDart, 0.0, 0.65));
        Assert.Equal(ArcadeErrors.Throttled, LastError(bob));

        // Ошибки: неизвестный стол, мусорный ввод, наблюдатель, чужой ввод.
        bob.Deliver(new ArcadeJoinClientMessage("NOPE"));
        Assert.Equal(ArcadeErrors.NotFound, LastError(bob));
        bob.Deliver(new ArcadeInputClientMessage("D1", 999));
        Assert.Equal(ArcadeErrors.Invalid, LastError(bob));
        ann.Deliver(new ArcadeJoinClientMessage("D1", observe: true));
        Assert.Single(hostStates[^1].State.Observers);
        ann.Deliver(new ArcadeInputClientMessage("D1", (int)ArcadeInputAction.ThrowDart, 0.0, 0.65));
        Assert.Equal(ArcadeErrors.Forbidden, LastError(ann));
        ann.Deliver(new ArcadeLeaveClientMessage("D1"));
        Assert.Empty(hostStates[^1].State.Observers);

        // Выход Bob во время матча: хост-авторитетно завершает матч победой оставшегося.
        bob.Deliver(new ArcadeLeaveClientMessage("D1"));
        ArcadeStateMessage finished = hostStates[^1];
        Assert.Equal((int)ArcadeTablePhase.Finished, finished.Phase);
        Assert.Equal(new[] { Host }, finished.State.WinnerPlayerIds);
        ArcadeResultMessage result = Assert.Single(hostResults);
        Assert.Equal("D1", result.TableId);
        Assert.Equal(Host, result.Result.WinnerPlayerIds[0]);
        Assert.Single(bob.Messages().OfType<ArcadeResultMessage>());
        Assert.Single(ann.Messages().OfType<ArcadeResultMessage>());

        // Отключение клиента от комнаты освобождает/закрывает столы.
        ann.Deliver(new ArcadeJoinClientMessage("D1"));
        Assert.Equal(2, hostStates[^1].State.Seats.Count);
        ann.Close();
        Assert.NotEqual((int)ArcadeTablePhase.Closed, hostStates[^1].State.Phase);
        Assert.True(host.LeaveArcadeTable("D1").Ok);
        Assert.Equal((int)ArcadeTablePhase.Closed, hostStates[^1].State.Phase);

        // Снимок мира всё ещё не тронут аркадой (симуляция не шагала).
        Assert.Equal(snapshotBefore, MessageCodec.EncodePayload(host.LatestSnapshot!));
        Assert.Equal(digestBefore, SnapshotDigest.Compute(host.LatestSnapshot!));
        Assert.Equal(0, host.LatestSnapshot!.Tick);
    }

    private static ArcadeFakeLink Join(RoomHost host, int peerId, string name)
    {
        var link = new ArcadeFakeLink(peerId);
        host.AddPeer(link);
        link.Deliver(new HelloMessage(1, name, "ABC123"));
        return link;
    }

    private static string LastError(ArcadeFakeLink link) =>
        link.Messages().OfType<ErrorMessage>().LastOrDefault()?.Message ?? string.Empty;

    private sealed class ArcadeFakeLink : IPeerLink
    {
        private readonly List<string> _sent = new();

        public ArcadeFakeLink(int peerId)
        {
            PeerId = peerId;
        }

        public int PeerId { get; }

        public bool IsConnected { get; private set; } = true;

        public event Action<IPeerLink, string>? FrameReceived;

        public event Action<IPeerLink, string?>? Closed;

        public void SendFrame(string frameJson)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("Peer closed.");
            }

            _sent.Add(frameJson);
        }

        public void Close(string? reason = null)
        {
            IsConnected = false;
            Closed?.Invoke(this, reason);
        }

        public void Deliver(NetMessage message) => FrameReceived?.Invoke(this, NetMessageCodec.Encode(message));

        public List<NetMessage> Messages() => _sent.Select(NetMessageCodec.Decode).ToList();
    }
}

internal static class ArcadeTestExtensions
{
    public static List<int> RematchVotePlayerIds(this ArcadeTableView view)
        => view.Seats.Where(seat => seat.RematchVote).Select(seat => seat.PlayerId).ToList();
}
