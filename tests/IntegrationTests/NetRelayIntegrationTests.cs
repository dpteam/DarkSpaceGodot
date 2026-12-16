using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using DarkSpace.Core.Arcade;
using DarkSpace.Core.Data;
using DarkSpace.Core.Minigames;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.Simulation;
using Xunit;

namespace DarkSpace.Tests.Integration;

/// <summary>Интеграционные тесты relay-туннеля: <see cref="RelayHostConnector"/> + <see cref="RelayClientConnector"/> + <see cref="RoomClient"/>.</summary>
public sealed class NetRelayIntegrationTests
{
    private const string RoomCode = "ABC123";
    private const string RelayToken = "secret-token";
    private const ulong WorldSeed = 0x4E455432303236UL;

    [Theory]
    [InlineData(FlightMode.EliteAligned)]
    [InlineData(FlightMode.Newtonian)]
    public async Task Relay_TwoClients_FullFlow_AndSnapshotsMatchHostDigest(FlightMode mode)
    {
        int offerIndex = NetDirectIntegrationTests.FindOfferIndex(WorldSeed, 0);
        using var relay = new FakeRelayServer(RelayToken);
        var host = new RoomHost(WorldSeed, runIndex: 0, hostName: "Host");
        using var connector = new RelayHostConnector(host);
        await connector.ConnectAsync("127.0.0.1", relay.Port, RoomCode, RelayToken);
        Assert.True(connector.IsConnected);

        using var c1 = new RoomClient { AutoPingIntervalMs = 0 };
        using var c2 = new RoomClient { AutoPingIntervalMs = 0 };
        var accepted = new ConcurrentQueue<(int PlayerId, CommandType Type)>();
        host.CommandAccepted += (pid, type) => accepted.Enqueue((pid, type));
        var c1Chat = new ConcurrentQueue<ChatServerMessage>();
        var c2Chat = new ConcurrentQueue<ChatServerMessage>();
        var c1Ticks = new ConcurrentQueue<long>();
        var c2Ticks = new ConcurrentQueue<long>();
        var c1Pongs = new ConcurrentQueue<long>();
        var c1Disconnect = new ConcurrentQueue<string>();
        var startMessages = new ConcurrentQueue<StartMessage>();
        c1.ChatReceived += chat => c1Chat.Enqueue(chat);
        c2.ChatReceived += chat => c2Chat.Enqueue(chat);
        c1.SnapshotReceived += snapshot => c1Ticks.Enqueue(snapshot.Tick);
        c2.SnapshotReceived += snapshot => c2Ticks.Enqueue(snapshot.Tick);
        c1.PongReceived += t => c1Pongs.Enqueue(t);
        c1.Disconnected += reason => c1Disconnect.Enqueue(reason);
        c1.GameStarted += start => startMessages.Enqueue(start);

        try
        {
            await c1.ConnectRelay("127.0.0.1", relay.Port, RoomCode, "Bob");
            await c2.ConnectRelay("127.0.0.1", relay.Port, RoomCode, "Ann");
            Assert.Equal(2, c1.LocalPlayerId);
            Assert.Equal(1, c1.Slot);
            Assert.Equal(3, c2.LocalPlayerId);
            Assert.Equal(2, c2.Slot);
            Assert.Equal(WorldSeed, c1.WorldSeed);

            await WaitUntilAsync(
                () => c1.Lobby is { Players.Count: 3 } && c2.Lobby is { Players.Count: 3 } && host.Players.Count == 3,
                "relay-лобби с тремя игроками");
            Assert.Equal("Bob", c1.Lobby!.Players[1].Name);
            Assert.Equal("Ann", c1.Lobby.Players[2].Name);

            c1.SendRole(NetRole.Pilot);
            c1.SendReady(true);
            c2.SendRole(NetRole.Quartermaster);
            c2.SendReady(true);
            await WaitUntilAsync(
                () => host.Lobby.FindPlayer(2) is { Role: "pilot", Ready: true }
                    && host.Lobby.FindPlayer(3) is { Role: "quartermaster", Ready: true },
                "relay: роли и готовность применены");
            await WaitUntilAsync(
                () => c2.Lobby?.FindPlayer(2) is { Role: "pilot", Ready: true },
                "relay: обновление лобби доставлено");

            host.FlightMode = mode;
            Assert.True(host.StartGame(offerIndex));
            await WaitUntilAsync(
                () => c1.State == RoomClientState.Playing && c2.State == RoomClientState.Playing,
                "relay: клиенты в Playing");
            await WaitUntilAsync(
                () => c1.LatestSnapshot is { Tick: 0 } && c2.LatestSnapshot is { Tick: 0 },
                "relay: начальный снимок tick 0");
            Assert.True(startMessages.TryPeek(out StartMessage? start));
            Assert.Equal(offerIndex, start!.InitialMissionOfferIndex);
            Assert.Equal(mode, start.FlightMode);
            Assert.Equal(mode, c1.FlightMode);
            Assert.Equal(mode, c2.FlightMode);
            Assert.Equal(offerIndex, c1.LatestSnapshot!.Mission!.Offer.OfferIndex);
            Assert.Equal(offerIndex, c2.LatestSnapshot!.Mission!.Offer.OfferIndex);

            for (int i = 0; i < 60; i++)
            {
                host.StepFixed();
            }

            await WaitUntilAsync(
                () => c1.LatestSnapshot?.Tick == 60 && c2.LatestSnapshot?.Tick == 60,
                "relay: снимки tick 60");
            await WaitUntilAsync(() => c1Ticks.Contains(60L) && c2Ticks.Contains(60L), "relay: события tick 60");

            string digest = SnapshotDigest.Compute(host.LatestSnapshot!);
            Assert.Equal(digest, SnapshotDigest.Compute(c1.LatestSnapshot!));
            Assert.Equal(digest, SnapshotDigest.Compute(c2.LatestSnapshot!));
            long[] expectedTicks = Enumerable.Range(0, 21).Select(i => i * 3L).ToArray();
            Assert.Equal(expectedTicks, c1Ticks.ToArray());
            Assert.Equal(expectedTicks, c2Ticks.ToArray());

            c1.SendChat("relay привет");
            await WaitUntilAsync(
                () => c1Chat.Any(m => m.Text == "relay привет") && c2Chat.Any(m => m.Text == "relay привет"),
                "relay: чат доставлен");
            ChatServerMessage chat = c2Chat.First(m => m.Text == "relay привет");
            Assert.Equal(2, chat.From);
            Assert.Equal("Bob", chat.FromName);

            long pingT = c1.SendPing();
            await WaitUntilAsync(() => c1Pongs.Contains(pingT), "relay: pong");
            await WaitUntilAsync(() => c1.PingMs >= 1, "relay: PingMs");

            int acceptedBefore = accepted.Count;
            c2.SubmitCommand(new MoveCommand(1, c2.NextSequence(), 1.0, 0.0, 0.0));
            await WaitUntilAsync(() => c2.LastError == "command_denied:role:Move", "relay: отказ роли");
            Assert.Equal(acceptedBefore, accepted.Count);

            c1.SubmitCommand(new MoveCommand(1, c1.NextSequence(), 0.7, 0.0, 0.0));
            await WaitUntilAsync(() => accepted.Count > acceptedBefore, "relay: команда пилота принята");
            Assert.Contains((2, CommandType.Move), accepted);

            for (int i = 0; i < 3; i++)
            {
                host.StepFixed();
            }

            await WaitUntilAsync(() => c1.LatestSnapshot?.Tick == 63, "relay: снимок tick 63");
            Assert.True(c1.LatestSnapshot!.Thrust.Length > 0.0);
            Assert.Equal(SnapshotDigest.Compute(host.LatestSnapshot!), SnapshotDigest.Compute(c1.LatestSnapshot));

            c1.SubmitCommand(new NextRunCommand(1, c1.NextSequence()));
            await WaitUntilAsync(() => c1.LastError == "command_denied:host:NextRun", "relay: NextRun запрещён");

            // Отключение клиента через relay: relay шлёт relay_peer left, хост обновляет лобби.
            c2.Close();
            await WaitUntilAsync(
                () => host.Lobby.FindPlayer(3) is null && c1.Lobby?.Players.Count == 2,
                "relay: отключённый клиент удалён из лобби");
            for (int i = 0; i < 3; i++)
            {
                host.StepFixed();
            }

            await WaitUntilAsync(() => c1.LatestSnapshot?.Tick == 66, "relay: оставшийся клиент получает снимки");

            // Закрытие хоста: host_closed через relay, оба соединения закрываются.
            connector.Close();
            // RoomClient меняет State до вызова Disconnected в потоке приёма.
            await WaitUntilAsync(() => !c1Disconnect.IsEmpty, "relay: событие Disconnected после закрытия хоста");
            Assert.Equal(RoomClientState.Disconnected, c1.State);
            Assert.Equal("host_closed", Assert.Single(c1Disconnect));
            Assert.True(host.IsClosed);
        }
        finally
        {
            c1.Close();
            c2.Close();
            connector.Close();
        }
    }

    [Fact]
    public async Task Relay_Errors_WrongTokenAndUnknownRoom_AreReported()
    {
        using var relay = new FakeRelayServer(RelayToken);
        var host = new RoomHost(1UL);
        using var badConnector = new RelayHostConnector(host);
        RelayException badToken = await Assert.ThrowsAsync<RelayException>(
            () => badConnector.ConnectAsync("127.0.0.1", relay.Port, RoomCode, "wrong-token"));
        Assert.Contains("bad token", badToken.Message);
        Assert.False(badConnector.IsConnected);

        using var goodConnector = new RelayHostConnector(host);
        await goodConnector.ConnectAsync("127.0.0.1", relay.Port, RoomCode, RelayToken);
        Assert.True(goodConnector.IsConnected);

        using var client = new RoomClient { AutoPingIntervalMs = 0 };
        RelayException noRoom = await Assert.ThrowsAsync<RelayException>(
            () => client.ConnectRelay("127.0.0.1", relay.Port, "NOPE99", "Bob"));
        Assert.Contains("room", noRoom.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(RoomClientState.Idle, client.State);
        goodConnector.Close();
    }

    [Fact]
    public async Task Relay_PingMarkers_AreBroadcastThroughRelay_WithThrottle()
    {
        using var relay = new FakeRelayServer(RelayToken);
        var host = new RoomHost(WorldSeed, runIndex: 0, hostName: "Host");
        using var connector = new RelayHostConnector(host);
        await connector.ConnectAsync("127.0.0.1", relay.Port, RoomCode, RelayToken);

        using var c1 = new RoomClient { AutoPingIntervalMs = 0 };
        using var c2 = new RoomClient { AutoPingIntervalMs = 0 };
        var hostPings = new ConcurrentQueue<PingMarkerMessage>();
        var c1Pings = new ConcurrentQueue<PingMarkerMessage>();
        var c2Pings = new ConcurrentQueue<PingMarkerMessage>();
        host.PingMarkerBroadcast += marker => hostPings.Enqueue(marker);
        c1.PingMarkerReceived += marker => c1Pings.Enqueue(marker);
        c2.PingMarkerReceived += marker => c2Pings.Enqueue(marker);

        try
        {
            await c1.ConnectRelay("127.0.0.1", relay.Port, RoomCode, "Bob");
            await c2.ConnectRelay("127.0.0.1", relay.Port, RoomCode, "Ann");
            await WaitUntilAsync(() => host.Players.Count == 3, "relay: лобби из трёх игроков");
            Assert.True(host.StartGame());
            await WaitUntilAsync(
                () => c1.State == RoomClientState.Playing && c2.State == RoomClientState.Playing
                    && c1.LatestSnapshot is { Tick: 0 } && c2.LatestSnapshot is { Tick: 0 },
                "relay: клиенты в Playing");

            c1.SendPingMarker(PingMarkerKind.Target, new Vector3D(1.5, -0.5, 2.5), -2, 0.0, 21);
            await WaitUntilAsync(
                () => c1Pings.Any(m => m.PlayerId == 2 && m.Id == 21)
                    && c2Pings.Any(m => m.PlayerId == 2 && m.Id == 21)
                    && hostPings.Any(m => m.PlayerId == 2 && m.Id == 21),
                "relay: пинг клиента доставлен всем");

            PingMarkerMessage marker = c2Pings.First(m => m.PlayerId == 2 && m.Id == 21);
            Assert.Equal(1, marker.Slot);
            Assert.Equal("Bob", marker.PlayerName);
            Assert.Equal("target", marker.Kind);
            Assert.Equal(1.5, marker.X);
            Assert.Equal(-0.5, marker.Y);
            Assert.Equal(2.5, marker.Z);
            Assert.Equal(-2, marker.TargetBodyIndex);

            c1.SendPingMarker(PingMarkerKind.Danger, new Vector3D(0, 0, 0), -1, 0.0, 22);
            await WaitUntilAsync(() => c1.LastError == "ping_throttled", "relay: троттлинг пинга");
            await Task.Delay(50);
            Assert.Equal(1, c1Pings.Count(m => m.PlayerId == 2));

            Assert.True(host.SendHostPingMarker(PingMarkerKind.Here, new Vector3D(0.25, 0.5, 0.75), -1, 23));
            await WaitUntilAsync(
                () => c1Pings.Any(m => m.PlayerId == 1 && m.Kind == "here" && m.Id == 23)
                    && c2Pings.Any(m => m.PlayerId == 1 && m.Kind == "here" && m.Id == 23),
                "relay: пинг хоста доставлен клиентам");

            Assert.Equal(SnapshotDigest.Compute(host.LatestSnapshot!), SnapshotDigest.Compute(c1.LatestSnapshot!));
            Assert.Equal(SnapshotDigest.Compute(host.LatestSnapshot!), SnapshotDigest.Compute(c2.LatestSnapshot!));
        }
        finally
        {
            c1.Close();
            c2.Close();
            connector.Close();
        }
    }

    [Fact]
    public async Task Relay_SeparateControl_PilotOnly_AndExplicitFreeAccess()
    {
        using var relay = new FakeRelayServer(RelayToken);
        var host = new RoomHost(WorldSeed, runIndex: 0, hostName: "Host");
        using var connector = new RelayHostConnector(host);
        await connector.ConnectAsync("127.0.0.1", relay.Port, RoomCode, RelayToken);
        using var c1 = new RoomClient { AutoPingIntervalMs = 0 };
        using var c2 = new RoomClient { AutoPingIntervalMs = 0 };
        var accepted = new ConcurrentQueue<(int PlayerId, CommandType Type)>();

        try
        {
            await c1.ConnectRelay("127.0.0.1", relay.Port, RoomCode, "Bob");
            await c2.ConnectRelay("127.0.0.1", relay.Port, RoomCode, "Ann");
            await WaitUntilAsync(() => host.Players.Count == 3 && c1.Lobby is { Players.Count: 3 }, "relay: лобби");
            Assert.False(c1.Lobby!.FreeAccess);
            Assert.Equal("navigator", c1.Lobby.FindPlayer(2)!.Role);

            c1.SendRole(NetRole.Pilot);
            c2.SendRole(NetRole.Quartermaster);
            await WaitUntilAsync(
                () => host.Lobby.FindPlayer(2)?.Role == "pilot" && host.Lobby.FindPlayer(3)?.Role == "quartermaster",
                "relay: роли применены");
            host.CommandAccepted += (pid, type) => accepted.Enqueue((pid, type));

            Assert.True(host.StartGame());
            await WaitUntilAsync(
                () => c1.LatestSnapshot is { Tick: 0 } && c2.LatestSnapshot is { Tick: 0 },
                "relay: старт игры");

            // Без freeAccess не-Пилот не может управлять кораблём, Пилот может.
            c2.SubmitCommand(new MoveCommand(1, c2.NextSequence(), 1.0, 0.0, 0.0));
            c2.SubmitCommand(new RotateCommand(1, c2.NextSequence(), 1.0, 0.0, 0.0));
            await WaitUntilAsync(
                () => c2.LastError == "command_denied:role:Rotate",
                "relay: Quartermaster не может Move/Rotate");
            int before = accepted.Count;
            c1.SubmitCommand(new MoveCommand(1, c1.NextSequence(), 0.7, 0.0, 0.0));
            c1.SubmitCommand(new RotateCommand(1, c1.NextSequence(), 0.0, 0.4, 0.0));
            // Слоты вылазки общие для экипажа. Клавише 4 назначаем батарею из третьей ячейки.
            Assert.Equal(3, c1.LatestSnapshot!.Expedition.QuickSlots[3]);
            c1.SubmitCommand(new ExpeditionCommand(1, c1.NextSequence(), ExpeditionAction.BindQuick, 2, 3));
            await WaitUntilAsync(() => accepted.Count >= before + 3, "relay: Пилот принят");
            Assert.Contains((2, CommandType.Move), accepted);
            Assert.Contains((2, CommandType.Rotate), accepted);
            Assert.Contains((2, CommandType.Expedition), accepted);

            for (int i = 0; i < 3; i++)
            {
                host.StepFixed();
            }

            await WaitUntilAsync(() => c1.LatestSnapshot?.Tick == 3 && c2.LatestSnapshot?.Tick == 3, "relay: tick 3");
            Assert.True(c1.LatestSnapshot!.Thrust.Length > 0.0);
            Assert.True(c2.LatestSnapshot!.Rotation.Length > 0.0);
            Assert.Equal(2, host.LatestSnapshot!.Expedition.QuickSlots[3]);
            Assert.Equal(2, c1.LatestSnapshot.Expedition.QuickSlots[3]);
            Assert.Equal(2, c2.LatestSnapshot.Expedition.QuickSlots[3]);
            Assert.Equal(SnapshotDigest.Compute(host.LatestSnapshot!), SnapshotDigest.Compute(c1.LatestSnapshot!));
            Assert.Equal(SnapshotDigest.Compute(host.LatestSnapshot!), SnapshotDigest.Compute(c2.LatestSnapshot!));

            host.SetFreeAccess(true);
            await WaitUntilAsync(() => c1.Lobby?.FreeAccess == true && c2.Lobby?.FreeAccess == true, "relay: freeAccess");
            int beforeFree = accepted.Count;
            c2.SubmitCommand(new RotateCommand(1, c2.NextSequence(), 0.0, 0.5, 0.0));
            await WaitUntilAsync(() => accepted.Count > beforeFree, "relay: freeAccess принят");
        }
        finally
        {
            c1.Close();
            c2.Close();
            connector.Close();
        }
    }

    [Fact]
    public async Task Relay_HubPresence_BroadcastThroughRelay_AndClearedOnDisconnect()
    {
        using var relay = new FakeRelayServer(RelayToken);
        var host = new RoomHost(WorldSeed, runIndex: 0, hostName: "Host");
        using var connector = new RelayHostConnector(host);
        await connector.ConnectAsync("127.0.0.1", relay.Port, RoomCode, RelayToken);
        using var c1 = new RoomClient { AutoPingIntervalMs = 0 };
        using var c2 = new RoomClient { AutoPingIntervalMs = 0 };
        var hostEvents = new ConcurrentQueue<HubPresenceMessage>();
        var c1Events = new ConcurrentQueue<HubPresenceEvent>();
        var c2Events = new ConcurrentQueue<HubPresenceEvent>();
        var c2Left = new ConcurrentQueue<HubPresenceEvent>();
        host.HubPresenceBroadcast += message => hostEvents.Enqueue(message);
        c1.HubPresenceReceived += presence => c1Events.Enqueue(presence);
        c2.HubPresenceReceived += presence => c2Events.Enqueue(presence);
        c2.HubPresenceLeft += presence => c2Left.Enqueue(presence);

        try
        {
            await c1.ConnectRelay("127.0.0.1", relay.Port, RoomCode, "Bob");
            await c2.ConnectRelay("127.0.0.1", relay.Port, RoomCode, "Ann");
            await WaitUntilAsync(() => host.Players.Count == 3 && c1.Lobby is { Players.Count: 3 }, "relay: лобби");
            Assert.True(host.StartGame());
            await WaitUntilAsync(
                () => c1.State == RoomClientState.Playing && c2.State == RoomClientState.Playing
                    && c1.LatestSnapshot is { Tick: 0 } && c2.LatestSnapshot is { Tick: 0 },
                "relay: старт игры");

            c1.SendHubPresence(5, 6, 7, 0.25f, "walk", 31);
            await WaitUntilAsync(
                () => c1Events.Any(e => e.PlayerId == 2 && e.Id == 31)
                    && c2Events.Any(e => e.PlayerId == 2 && e.Id == 31)
                    && hostEvents.Any(e => e.PlayerId == 2 && e.Id == 31),
                "relay: присутствие Bob доставлено");
            HubPresenceEvent pres = c2Events.First(e => e.PlayerId == 2 && e.Id == 31);
            Assert.Equal("Bob", pres.Name);
            Assert.Equal(1, pres.Slot);
            Assert.Equal(5.0, pres.X);
            Assert.Equal(6.0, pres.Y);
            Assert.Equal(7.0, pres.Z);
            Assert.Equal("walk", pres.Anim);

            Assert.True(host.SendHostHubPresence(1, 2, 3, 0, "idle", 32));
            await WaitUntilAsync(
                () => c1Events.Any(e => e.PlayerId == 1 && e.Id == 32) && c2Events.Any(e => e.PlayerId == 1 && e.Id == 32),
                "relay: присутствие хоста доставлено");

            int leftBefore = c2Left.Count;
            c1.Close();
            await WaitUntilAsync(
                () => c2Left.Count > leftBefore && c2Left.Any(e => e.PlayerId == 2 && e.Left),
                "relay: дисконнект Bob убирает аватар");
        }
        finally
        {
            c1.Close();
            c2.Close();
            connector.Close();
        }
    }

    [Fact]
    public async Task Relay_ArcadeCards_StateInputResultAndDisconnect_AreDeliveredThroughRelay()
    {
        using var relay = new FakeRelayServer(RelayToken);
        var host = new RoomHost(WorldSeed, runIndex: 0, hostName: "Host", roomCode: RoomCode);
        using var connector = new RelayHostConnector(host);
        await connector.ConnectAsync("127.0.0.1", relay.Port, RoomCode, RelayToken);
        using var c1 = new RoomClient { AutoPingIntervalMs = 0 };
        using var c2 = new RoomClient { AutoPingIntervalMs = 0 };

        var hostStates = new ConcurrentQueue<ArcadeStateMessage>();
        var hostResults = new ConcurrentQueue<ArcadeResultMessage>();
        var c1States = new ConcurrentQueue<ArcadeStateMessage>();
        var c2States = new ConcurrentQueue<ArcadeStateMessage>();
        var c2Results = new ConcurrentQueue<ArcadeResultMessage>();
        host.ArcadeStateBroadcast += message => hostStates.Enqueue(message);
        host.ArcadeResultBroadcast += message => hostResults.Enqueue(message);
        c1.ArcadeStateReceived += message => c1States.Enqueue(message);
        c2.ArcadeStateReceived += message => c2States.Enqueue(message);
        c2.ArcadeResultReceived += message => c2Results.Enqueue(message);

        try
        {
            await c1.ConnectRelay("127.0.0.1", relay.Port, RoomCode, "Bob");
            await c2.ConnectRelay("127.0.0.1", relay.Port, RoomCode, "Ann");
            await WaitUntilAsync(() => host.Players.Count == 3 && c1.Lobby is { Players.Count: 3 }, "relay: лобби");
            Assert.True(host.StartGame());
            await WaitUntilAsync(
                () => c1.State == RoomClientState.Playing && c2.State == RoomClientState.Playing
                    && c1.LatestSnapshot is { Tick: 0 } && c2.LatestSnapshot is { Tick: 0 },
                "relay: старт игры");

            // Создаёт стол клиент (arcade_create через relay), хост-комната садится вторым и стартует.
            Assert.True(c1.SendArcadeCreate(ArcadeGameKind.Cards, 2));
            await WaitUntilAsync(
                () => hostStates.Any(m => m.Kind == "cards" && m.State.Seats.Count == 1 && m.State.Seats[0].PlayerId == 2)
                    && c1States.Any(m => m.Kind == "cards")
                    && c2States.Any(m => m.Kind == "cards"),
                "relay: стол создан клиентом и разослан");
            ArcadeStateMessage created = hostStates.First(m => m.Kind == "cards");
            string tableId = created.TableId;
            Assert.Equal("C1", tableId);
            Assert.Equal("Bob", created.State.Seats[0].Name);
            Assert.True(created.State.Seats[0].Ready);

            Assert.True(host.JoinArcadeTable(tableId).Ok);
            await WaitUntilAsync(
                () => c1States.Last(m => m.TableId == tableId).State.Seats.Count == 2
                    && c1States.Last(m => m.TableId == tableId).State.ActivePlayerId == 0,
                "relay: хост занял второе место");
            Assert.True(host.StartArcadeTable(tableId).Ok);
            await WaitUntilAsync(
                () => c1States.Any(m => m.TableId == tableId && m.Phase == (int)ArcadeTablePhase.Playing)
                    && c2States.Any(m => m.TableId == tableId && m.Phase == (int)ArcadeTablePhase.Playing),
                "relay: матч 21 начат");
            ArcadeStateMessage started = c1States.Last(m => m.TableId == tableId);
            Assert.Equal(
                ArcadeTableRules.ComputeMatchSeed(WorldSeed, RoomCode, tableId, 0),
                started.State.MatchSeed);

            // Пара ходов через relay: активный игрок «хватит» (или ставки/раздача, если открылось окно ставок).
            for (int step = 0; step < 3; step++)
            {
                ArcadeTableView view = c1States.Last(m => m.TableId == tableId).State;
                if (view.Phase != (int)ArcadeTablePhase.Playing)
                {
                    break;
                }

                int revisionBefore = c1States.Last(m => m.TableId == tableId).Revision;
                int expectedRevision = revisionBefore + 1;
                if (view.BettingOpen)
                {
                    expectedRevision = revisionBefore + 2;
                    Assert.True(host.SubmitArcadeInput(tableId, ArcadeInputAction.CardsDeal).Ok);
                    Assert.True(c1.SendArcadeInput(tableId, ArcadeInputAction.CardsDeal));
                }
                else if (view.ActivePlayerId == 1)
                {
                    Assert.True(host.SubmitArcadeInput(tableId, ArcadeInputAction.CardsStand).Ok);
                }
                else if (view.ActivePlayerId == 2)
                {
                    Assert.True(c1.SendArcadeInput(tableId, ArcadeInputAction.CardsStand));
                }
                else
                {
                    break;
                }

                await WaitUntilAsync(
                    () => c1States.Any(m => m.TableId == tableId && m.Revision >= expectedRevision),
                    $"relay: состояние после шага {step + 1}");
                for (int i = 0; i < 3; i++)
                {
                    host.StepFixed();
                }
            }

            // Выход клиента из-за стола во время матча: матч завершается, результат доходит по relay.
            ArcadeTableView beforeLeave = c1States.Last(m => m.TableId == tableId).State;
            Assert.Equal((int)ArcadeTablePhase.Playing, beforeLeave.Phase);
            c1.Close();
            await WaitUntilAsync(
                () => hostStates.Any(m => m.TableId == tableId && m.Phase == (int)ArcadeTablePhase.Finished
                    && m.State.Seats.Count == 1 && m.State.Seats[0].PlayerId == 1)
                    && hostResults.Count >= 1 && c2Results.Count >= 1,
                "relay: выход Bob завершил матч и доставил результат");
            ArcadeResultMessage result = c2Results.Last();
            Assert.Equal(tableId, result.TableId);
            Assert.Equal("cards", result.Kind);
            Assert.Equal(new[] { 1 }, result.Result.WinnerPlayerIds);
            Assert.True(ArcadeViewValidator.IsValid(result.Result));

            // Хост закрывает стол — клиенты получают Closed.
            Assert.True(host.LeaveArcadeTable(tableId).Ok);
            await WaitUntilAsync(
                () => c2States.Any(m => m.TableId == tableId && m.Phase == (int)ArcadeTablePhase.Closed),
                "relay: стол закрыт хостом");
        }
        finally
        {
            c1.Close();
            c2.Close();
            connector.Close();
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition, string description, int timeoutMs = 5000)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        while (!condition())
        {
            if (stopwatch.ElapsedMilliseconds >= timeoutMs)
            {
                throw new Xunit.Sdk.XunitException($"Таймаут {timeoutMs} мс: {description}");
            }

            await Task.Delay(10);
        }
    }

    /// <summary>
    /// Минимальный TCP-relay по замороженному протоколу: комнаты, connId, relay_peer/from_client/to_client.
    /// Использует реальные сокеты localhost и <see cref="FramedTcpConnection"/>.
    /// </summary>
    private sealed class FakeRelayServer : IDisposable
    {
        private readonly string _expectedToken;
        private readonly TcpListener _listener;
        private readonly CancellationTokenSource _cts = new();
        private readonly object _sync = new();
        private readonly Dictionary<string, RoomState> _rooms = new();
        private readonly List<FramedTcpConnection> _connections = new();
        private readonly Task _acceptTask;
        private bool _disposed;

        public FakeRelayServer(string expectedToken)
        {
            _expectedToken = expectedToken;
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            _acceptTask = Task.Run(AcceptLoopAsync);
        }

        public int Port { get; }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            try
            {
                _cts.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }

            try
            {
                _listener.Stop();
            }
            catch (SocketException)
            {
            }

            List<FramedTcpConnection> connections;
            lock (_sync)
            {
                connections = new List<FramedTcpConnection>(_connections);
                _connections.Clear();
            }

            foreach (FramedTcpConnection connection in connections)
            {
                connection.Close();
            }

            try
            {
                _acceptTask.Wait(1000);
            }
            catch (AggregateException)
            {
            }
        }

        private async Task AcceptLoopAsync()
        {
            while (!_cts.IsCancellationRequested)
            {
                TcpClient tcp;
                try
                {
                    tcp = await _listener.AcceptTcpClientAsync(_cts.Token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (SocketException)
                {
                    break;
                }

                var connection = new FramedTcpConnection(tcp);
                lock (_sync)
                {
                    _connections.Add(connection);
                }

                _ = Task.Run(() => HandleConnectionAsync(connection));
            }
        }

        private async Task HandleConnectionAsync(FramedTcpConnection connection)
        {
            try
            {
                string? firstJson = await connection.ReadJsonAsync(_cts.Token);
                if (firstJson is null)
                {
                    return;
                }

                NetMessage first;
                try
                {
                    first = NetMessageCodec.Decode(firstJson);
                }
                catch (FormatException)
                {
                    await SendAndCloseAsync(connection, new RelayErrorMessage("bad frame"));
                    return;
                }

                if (first is RelayRegisterMessage register)
                {
                    await HandleHostAsync(connection, register);
                }
                else if (first is RelayJoinMessage join)
                {
                    await HandleClientAsync(connection, join);
                }
                else
                {
                    await SendAndCloseAsync(connection, new RelayErrorMessage("expected relay_register or relay_join"));
                }
            }
            catch (Exception ex) when (ex is OperationCanceledException
                or IOException
                or ObjectDisposedException
                or SocketException
                or EndOfStreamException
                or InvalidDataException)
            {
                // Соединение закрыто.
            }
            finally
            {
                connection.Close();
                lock (_sync)
                {
                    _connections.Remove(connection);
                }
            }
        }

        private async Task HandleHostAsync(FramedTcpConnection connection, RelayRegisterMessage register)
        {
            RoomState room;
            lock (_sync)
            {
                if (register.Token != _expectedToken)
                {
                    room = null!;
                }
                else if (_rooms.TryGetValue(register.Room, out RoomState? existing) && existing.Host is not null)
                {
                    room = null!;
                }
                else
                {
                    room = new RoomState(register.Room);
                    _rooms[register.Room] = room;
                    room.Host = connection;
                }
            }

            if (room is null)
            {
                string error = register.Token != _expectedToken ? "bad token" : "room busy";
                await SendAndCloseAsync(connection, new RelayErrorMessage(error));
                return;
            }

            await connection.SendJsonAsync(
                NetMessageCodec.Encode(new RelayRegisteredMessage(register.Room)),
                _cts.Token);

            try
            {
                while (true)
                {
                    string? json = await connection.ReadJsonAsync(_cts.Token);
                    if (json is null)
                    {
                        break;
                    }

                    NetMessage message;
                    try
                    {
                        message = NetMessageCodec.Decode(json);
                    }
                    catch (FormatException)
                    {
                        continue;
                    }

                    if (message is RelayToClientMessage toClient)
                    {
                        FramedTcpConnection? target = null;
                        lock (_sync)
                        {
                            if (room.Clients.TryGetValue(toClient.ConnId, out ClientEntry? entry))
                            {
                                target = entry.Connection;
                            }
                        }

                        if (target is not null)
                        {
                            try
                            {
                                await target.SendJsonAsync(toClient.Data, _cts.Token);
                            }
                            catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException or SocketException)
                            {
                                // Клиент уже закрылся.
                            }
                        }
                    }
                }
            }
            finally
            {
                lock (_sync)
                {
                    if (ReferenceEquals(room.Host, connection))
                    {
                        room.Host = null;
                    }
                }
            }
        }

        private async Task HandleClientAsync(FramedTcpConnection connection, RelayJoinMessage join)
        {
            int connId;
            RoomState room;
            FramedTcpConnection? hostConnection;
            lock (_sync)
            {
                if (!_rooms.TryGetValue(join.Room, out RoomState? found) || found.Host is null)
                {
                    room = null!;
                    connId = 0;
                    hostConnection = null;
                }
                else
                {
                    room = found;
                    connId = ++found.NextConnId;
                    hostConnection = found.Host;
                }
            }

            if (room is null)
            {
                await SendAndCloseAsync(connection, new RelayErrorMessage("room not found"));
                return;
            }

            // Сначала relay_joined клиенту, затем регистрируем и уведомляем хоста.
            await connection.SendJsonAsync(
                NetMessageCodec.Encode(new RelayJoinedMessage(connId, join.Room)),
                _cts.Token);

            lock (_sync)
            {
                room.Clients[connId] = new ClientEntry(connection, join.Name);
            }

            await hostConnection!.SendJsonAsync(
                NetMessageCodec.Encode(new RelayPeerMessage(connId, "joined", join.Name ?? string.Empty)),
                _cts.Token);

            try
            {
                while (true)
                {
                    string? json = await connection.ReadJsonAsync(_cts.Token);
                    if (json is null)
                    {
                        break;
                    }

                    FramedTcpConnection? host = null;
                    lock (_sync)
                    {
                        if (ReferenceEquals(room.Host, hostConnection))
                        {
                            host = hostConnection;
                        }
                    }

                    if (host is not null)
                    {
                        await host.SendJsonAsync(
                            NetMessageCodec.Encode(new RelayFromClientMessage(connId, json)),
                            _cts.Token);
                    }
                }
            }
            finally
            {
                bool removed = false;
                lock (_sync)
                {
                    if (room.Clients.TryGetValue(connId, out ClientEntry? current)
                        && ReferenceEquals(current.Connection, connection))
                    {
                        removed = room.Clients.Remove(connId);
                    }
                }

                if (removed)
                {
                    FramedTcpConnection? host = null;
                    lock (_sync)
                    {
                        if (ReferenceEquals(room.Host, hostConnection))
                        {
                            host = hostConnection;
                        }
                    }

                    if (host is not null)
                    {
                        try
                        {
                            await host.SendJsonAsync(
                                NetMessageCodec.Encode(new RelayPeerMessage(connId, "left", join.Name ?? string.Empty)),
                                _cts.Token);
                        }
                        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException or SocketException)
                        {
                            // Хост уже закрыт.
                        }
                    }
                }
            }
        }

        private static async Task SendAndCloseAsync(FramedTcpConnection connection, NetMessage message)
        {
            try
            {
                await connection.SendJsonAsync(NetMessageCodec.Encode(message));
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException or SocketException)
            {
            }

            connection.Close();
        }

        private sealed class RoomState
        {
            public RoomState(string room)
            {
                Room = room;
            }

            public string Room { get; }

            public FramedTcpConnection? Host { get; set; }

            public Dictionary<int, ClientEntry> Clients { get; } = new();

            public int NextConnId { get; set; }
        }

        private sealed class ClientEntry
        {
            public ClientEntry(FramedTcpConnection connection, string name)
            {
                Connection = connection;
                Name = name;
            }

            public FramedTcpConnection Connection { get; }

            public string Name { get; }
        }
    }
}
