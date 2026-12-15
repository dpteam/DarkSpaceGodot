using System;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Sockets;
using System.Threading.Tasks;
using DarkSpace.Core.Arcade;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Minigames;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Integration;

/// <summary>Интеграционные тесты direct TCP: <see cref="DirectHostListener"/> + <see cref="RoomClient"/>.</summary>
public sealed class NetDirectIntegrationTests
{
    private const ulong WorldSeed = 0x4E455432303236UL; // "NET2O26"

    [Fact]
    public void DefaultPorts_AreDarkSpaceExclusive()
    {
        Assert.Equal(27502, NetDefaults.DirectPort);
        Assert.Equal(27501, NetDefaults.RelayPort);
        Assert.Equal(27500, NetDefaults.MasterHttpPort);
        Assert.Equal(1, NetDefaults.ProtocolVersion);
        Assert.Equal(4, NetDefaults.MaxPlayers);
    }

    [Theory]
    [InlineData(FlightMode.EliteAligned)]
    [InlineData(FlightMode.Newtonian)]
    public async Task Direct_TwoClients_FullLobbyGameFlow_AndSnapshotsMatchHostDigest(FlightMode mode)
    {
        int offerIndex = FindOfferIndex(WorldSeed, 0);
        var host = new RoomHost(WorldSeed, runIndex: 0, hostName: "Host");
        var accepted = new ConcurrentQueue<(int PlayerId, CommandType Type)>();
        var rejected = new ConcurrentQueue<(int PlayerId, CommandType Type, string Reason)>();
        host.CommandAccepted += (pid, type) => accepted.Enqueue((pid, type));
        host.CommandRejected += (pid, type, reason) => rejected.Enqueue((pid, type, reason));

        using var listener = new DirectHostListener(host, port: 0, bindAddress: "127.0.0.1");
        listener.Start();
        Assert.True(listener.Port > 0);
        Assert.True(listener.IsRunning);

        using var c1 = new RoomClient { AutoPingIntervalMs = 0 };
        using var c2 = new RoomClient { AutoPingIntervalMs = 0 };
        var c1LobbyEvents = new ConcurrentQueue<LobbyState>();
        var c1Chat = new ConcurrentQueue<ChatServerMessage>();
        var c2Chat = new ConcurrentQueue<ChatServerMessage>();
        var c1Ticks = new ConcurrentQueue<long>();
        var c2Ticks = new ConcurrentQueue<long>();
        var c1Start = new ConcurrentQueue<StartMessage>();
        var c2Start = new ConcurrentQueue<StartMessage>();
        var c1Pongs = new ConcurrentQueue<long>();
        var c1DisconnectReasons = new ConcurrentQueue<string>();
        c1.LobbyChanged += state => c1LobbyEvents.Enqueue(state);
        c1.SnapshotReceived += snapshot => c1Ticks.Enqueue(snapshot.Tick);
        c2.SnapshotReceived += snapshot => c2Ticks.Enqueue(snapshot.Tick);
        c1.ChatReceived += chat => c1Chat.Enqueue(chat);
        c2.ChatReceived += chat => c2Chat.Enqueue(chat);
        c1.GameStarted += start => c1Start.Enqueue(start);
        c2.GameStarted += start => c2Start.Enqueue(start);
        c1.PongReceived += t => c1Pongs.Enqueue(t);
        c1.Disconnected += reason => c1DisconnectReasons.Enqueue(reason);

        try
        {
            await c1.ConnectDirect("127.0.0.1", listener.Port, "Bob");
            await c2.ConnectDirect("127.0.0.1", listener.Port, "Ann");

            Assert.Equal(2, c1.LocalPlayerId);
            Assert.Equal(1, c1.Slot);
            Assert.Equal(3, c2.LocalPlayerId);
            Assert.Equal(2, c2.Slot);
            Assert.Equal(WorldSeed, c1.WorldSeed);
            Assert.Equal(0, c1.RunIndex);
            Assert.Equal(4, c1.MaxPlayers);
            Assert.Equal("Host", c1.HostName);
            Assert.Equal(RoomClientState.Lobby, c1.State);
            Assert.Equal(RoomClientState.Lobby, c2.State);

            await WaitUntilAsync(
                () => c1.Lobby is { Players.Count: 3 } && c2.Lobby is { Players.Count: 3 } && host.Players.Count == 3,
                "лобби с тремя игроками");

            LobbyPlayerDto hostPlayer = c1.Lobby!.Players[0];
            Assert.Equal(1, hostPlayer.PlayerId);
            Assert.Equal(0, hostPlayer.Slot);
            Assert.Equal("Host", hostPlayer.Name);
            Assert.Equal("pilot", hostPlayer.Role);
            Assert.True(hostPlayer.Ready);
            Assert.True(hostPlayer.IsHost);
            Assert.Equal(0, hostPlayer.PingMs);
            Assert.Equal("Bob", c1.Lobby.Players[1].Name);
            Assert.Equal("navigator", c1.Lobby.Players[1].Role);
            Assert.Equal("Ann", c1.Lobby.Players[2].Name);
            Assert.Equal("quartermaster", c1.Lobby.Players[2].Role);
            Assert.False(c1.Lobby.Players[1].Ready);
            await WaitUntilAsync(() => c1LobbyEvents.Count >= 2, "события лобби для обоих подключений");

            c1.SendRole(NetRole.Pilot);
            c1.SendReady(true);
            c2.SendReady(true);
            await WaitUntilAsync(
                () => host.Lobby.FindPlayer(2) is { Role: "pilot", Ready: true }
                    && host.Lobby.FindPlayer(3) is { Role: "quartermaster", Ready: true },
                "роли и готовность применены хостом");
            await WaitUntilAsync(
                () => c2.Lobby?.FindPlayer(2) is { Role: "pilot", Ready: true }
                    && c1.Lobby?.FindPlayer(3) is { Ready: true },
                "обновления лобби доставлены клиентам");

            host.FlightMode = mode;
            Assert.True(host.StartGame(offerIndex));
            await WaitUntilAsync(
                () => c1.State == RoomClientState.Playing && c2.State == RoomClientState.Playing,
                "клиенты перешли в Playing");
            await WaitUntilAsync(
                () => c1.LatestSnapshot is { Tick: 0 } && c2.LatestSnapshot is { Tick: 0 },
                "начальный снимок tick 0");

            Assert.True(c1Start.TryPeek(out StartMessage? start1));
            Assert.Equal(WorldSeed, start1!.WorldSeed);
            Assert.Equal(0, start1.RunIndex);
            Assert.Equal(offerIndex, start1.InitialMissionOfferIndex);
            Assert.True(c2Start.TryPeek(out StartMessage? start2));
            Assert.Equal(offerIndex, start2!.InitialMissionOfferIndex);
            Assert.Equal(mode, start1.FlightMode);
            Assert.Equal(mode, start2.FlightMode);
            Assert.Equal(mode, c1.FlightMode);
            Assert.Equal(mode, c2.FlightMode);

            Assert.NotNull(c1.LatestSnapshot!.Mission);
            Assert.Equal(offerIndex, c1.LatestSnapshot.Mission!.Offer.OfferIndex);
            Assert.Equal(MissionStatus.Accepted, c1.LatestSnapshot.Mission.Status);
            Assert.Equal(offerIndex, c2.LatestSnapshot!.Mission!.Offer.OfferIndex);
            Assert.Equal(offerIndex, c1.InitialMissionOfferIndex);
            Assert.Equal(offerIndex, c2.InitialMissionOfferIndex);
            Assert.Equal(offerIndex, host.LatestSnapshot!.Mission!.Offer.OfferIndex);

            for (int i = 0; i < 60; i++)
            {
                host.StepFixed();
            }

            await WaitUntilAsync(
                () => c1.LatestSnapshot?.Tick == 60 && c2.LatestSnapshot?.Tick == 60,
                "снимки tick 60 у обоих клиентов");
            await WaitUntilAsync(
                () => c1Ticks.Contains(60L) && c2Ticks.Contains(60L),
                "события SnapshotReceived для tick 60");

            SimulationSnapshot hostSnapshot = host.LatestSnapshot!;
            string hostDigest = SnapshotDigest.Compute(hostSnapshot);
            Assert.Equal(hostDigest, SnapshotDigest.Compute(c1.LatestSnapshot!));
            Assert.Equal(hostDigest, SnapshotDigest.Compute(c2.LatestSnapshot!));
            Assert.Equal(hostSnapshot.Position, c1.LatestSnapshot!.Position);
            Assert.Equal(hostSnapshot.Orientation, c1.LatestSnapshot.Orientation);
            Assert.Equal(hostSnapshot.Credits, c1.LatestSnapshot.Credits);
            Assert.Equal(hostSnapshot.Fuel, c1.LatestSnapshot.Fuel);
            Assert.Equal(hostSnapshot.SystemName, c1.LatestSnapshot.SystemName);
            Assert.Equal(hostDigest, SnapshotDigest.Compute(c1.LatestSnapshot));

            long[] expectedTicks = Enumerable.Range(0, 21).Select(i => i * 3L).ToArray();
            Assert.Equal(expectedTicks, c1Ticks.ToArray());
            Assert.Equal(expectedTicks, c2Ticks.ToArray());

            c1.SendChat("  Привет   экипажу! ");
            await WaitUntilAsync(
                () => c1Chat.Any(m => m.Text == "Привет экипажу!") && c2Chat.Any(m => m.Text == "Привет экипажу!"),
                "чат от клиента доставлен всем");
            ChatServerMessage chat = c2Chat.First(m => m.Text == "Привет экипажу!");
            Assert.Equal(2, chat.From);
            Assert.Equal("Bob", chat.FromName);

            host.SendHostChat("Слушаю");
            await WaitUntilAsync(
                () => c2Chat.Any(m => m.From == 1 && m.FromName == "Host" && m.Text == "Слушаю"),
                "чат от хоста доставлен клиенту");

            long pingT = c1.SendPing();
            await WaitUntilAsync(() => c1Pongs.Contains(pingT), "pong на ping клиента");
            await WaitUntilAsync(() => c1.PingMs >= 1, "PingMs обновлён после pong");

            // Quartermaster (Ann) не может управлять кораблём.
            int acceptedBefore = accepted.Count;
            c2.SubmitCommand(new MoveCommand(1, c2.NextSequence(), 1.0, 0.0, 0.0));
            await WaitUntilAsync(() => c2.LastError == "command_denied:role:Move", "отказ роли Quartermaster на Move");
            await WaitUntilAsync(() => rejected.Contains((3, CommandType.Move, "role")), "событие отказа роли на Move");
            Assert.Equal(acceptedBefore, accepted.Count);

            for (int i = 0; i < 3; i++)
            {
                host.StepFixed();
            }

            await WaitUntilAsync(() => c1.LatestSnapshot?.Tick == 63, "снимок tick 63");
            Assert.Equal(0.0, c1.LatestSnapshot!.Thrust.Length);
            Assert.Equal(SnapshotDigest.Compute(host.LatestSnapshot!), SnapshotDigest.Compute(c1.LatestSnapshot));

            // Pilot (Bob) управляет кораблём; PlayerId команды нормализуется к 2.
            int acceptedBeforePilot = accepted.Count;
            c1.SubmitCommand(new MoveCommand(1, c1.NextSequence(), 0.8, 0.0, 0.0));
            await WaitUntilAsync(() => accepted.Count > acceptedBeforePilot, "Pilot Move принят хостом");
            Assert.Contains((2, CommandType.Move), accepted);

            for (int i = 0; i < 3; i++)
            {
                host.StepFixed();
            }

            await WaitUntilAsync(() => c1.LatestSnapshot?.Tick == 66, "снимок tick 66");
            Assert.True(c1.LatestSnapshot!.Thrust.Length > 0.0);
            Assert.Equal(SnapshotDigest.Compute(host.LatestSnapshot!), SnapshotDigest.Compute(c1.LatestSnapshot));

            // NextRun запрещён клиенту-пилоту.
            int acceptedBeforeNextRun = accepted.Count;
            c1.SubmitCommand(new NextRunCommand(1, c1.NextSequence()));
            await WaitUntilAsync(() => c1.LastError == "command_denied:host:NextRun", "NextRun запрещён клиенту");
            await WaitUntilAsync(() => rejected.Contains((2, CommandType.NextRun, "host")), "событие отказа на NextRun");
            Assert.Equal(acceptedBeforeNextRun, accepted.Count);

            // Свободный доступ: Ann (Quartermaster) может слать Rotate, но NextRun всё ещё нельзя.
            host.SetFreeAccess(true);
            int acceptedBeforeFree = accepted.Count;
            c2.SubmitCommand(new RotateCommand(1, c2.NextSequence(), 0.5, 0.0, 0.0));
            await WaitUntilAsync(() => accepted.Count > acceptedBeforeFree, "freeAccess Rotate принят");
            Assert.Contains((3, CommandType.Rotate), accepted);

            for (int i = 0; i < 3; i++)
            {
                host.StepFixed();
            }

            await WaitUntilAsync(() => c2.LatestSnapshot?.Tick == 69, "снимок tick 69");
            Assert.True(c2.LatestSnapshot!.Rotation.Length > 0.0);
            Assert.Equal(SnapshotDigest.Compute(host.LatestSnapshot!), SnapshotDigest.Compute(c2.LatestSnapshot));

            c2.SubmitCommand(new NextRunCommand(1, c2.NextSequence()));
            await WaitUntilAsync(() => c2.LastError == "command_denied:host:NextRun", "NextRun запрещён и при freeAccess");

            // Отключение клиента: хост убирает его из лобби, второй клиент продолжает получать снимки.
            c2.Close();
            await WaitUntilAsync(
                () => host.Lobby.FindPlayer(3) is null && host.Players.Count == 2,
                "хост удалил отключённого игрока");
            await WaitUntilAsync(() => c1.Lobby?.Players.Count == 2, "лобби обновлено у оставшегося клиента");

            for (int i = 0; i < 3; i++)
            {
                host.StepFixed();
            }

            await WaitUntilAsync(
                () => c1.LatestSnapshot?.Tick == 72 && host.LatestSnapshot?.Tick == 72,
                "оставшийся клиент получает снимки после отключения");

            // Закрытие хоста: host_closed и Disconnected.
            listener.Close();
            // RoomClient меняет State до вызова Disconnected в потоке приёма.
            await WaitUntilAsync(() => !c1DisconnectReasons.IsEmpty, "событие Disconnected после закрытия хоста");
            Assert.Equal(RoomClientState.Disconnected, c1.State);
            Assert.Equal("host_closed", Assert.Single(c1DisconnectReasons));
            Assert.True(host.IsClosed);
            Assert.False(listener.IsRunning);
        }
        finally
        {
            c1.Close();
            c2.Close();
        }
    }

    [Fact]
    public async Task Direct_FourthClient_RejectedFull_AndHostRemainsUsable()
    {
        var host = new RoomHost(1UL);
        using var listener = new DirectHostListener(host, port: 0, bindAddress: "127.0.0.1");
        listener.Start();
        var clients = new List<RoomClient>();
        try
        {
            for (int i = 0; i < 3; i++)
            {
                var client = new RoomClient { AutoPingIntervalMs = 0 };
                clients.Add(client);
                await client.ConnectDirect("127.0.0.1", listener.Port, $"P{i}");
            }

            await WaitUntilAsync(() => host.Players.Count == 4 && clients.All(c => c.Lobby?.Players.Count == 4), "4 игрока в лобби");

            var fourth = new RoomClient { AutoPingIntervalMs = 0 };
            clients.Add(fourth);
            RoomRejectedException error = await Assert.ThrowsAsync<RoomRejectedException>(
                () => fourth.ConnectDirect("127.0.0.1", listener.Port, "Fourth"));
            Assert.Equal("full", error.Reason);
            Assert.Equal("full", fourth.RejectReason);
            Assert.Equal(RoomClientState.Disconnected, fourth.State);
            Assert.Equal(4, host.Players.Count);

            var chatReceived = new ConcurrentQueue<ChatServerMessage>();
            clients[0].ChatReceived += chat => chatReceived.Enqueue(chat);
            clients[0].SendChat("still here");
            await WaitUntilAsync(() => chatReceived.Any(m => m.Text == "still here"), "хост продолжает обслуживать клиентов");
        }
        finally
        {
            foreach (RoomClient client in clients)
            {
                client.Dispose();
            }
        }
    }

    [Fact]
    public async Task Direct_RawRejectionsMalformedAndOversizedFrames_DoNotCrashHost()
    {
        var host = new RoomHost(1UL);
        using var listener = new DirectHostListener(host, port: 0, bindAddress: "127.0.0.1");
        listener.Start();
        using var bob = new RoomClient { AutoPingIntervalMs = 0 };

        try
        {
            await bob.ConnectDirect("127.0.0.1", listener.Port, "Bob");
            await WaitUntilAsync(() => bob.Lobby?.Players.Count == 2, "Bob в лобби");

            // Malformed JSON → error, соединение живо.
            using (var raw = new FramedTcpConnection(await ConnectTcpAsync(listener.Port)))
            {
                await raw.SendJsonAsync("not a json object");
                string? response = await ReadWithTimeoutAsync(raw);
                Assert.NotNull(response);
                var error = Assert.IsType<ErrorMessage>(NetMessageCodec.Decode(response!));
                Assert.Equal("malformed", error.Message);

                await raw.SendJsonAsync(NetMessageCodec.Encode(new HelloMessage(99, "Old", "ABC123")));
                string? rejectJson = await ReadWithTimeoutAsync(raw);
                Assert.NotNull(rejectJson);
                var reject = Assert.IsType<RejectMessage>(NetMessageCodec.Decode(rejectJson!));
                Assert.Equal("version", reject.Reason);
                Assert.Null(await ReadWithTimeoutAsync(raw));
            }

            // Пустое имя → reject name.
            using (var raw = new FramedTcpConnection(await ConnectTcpAsync(listener.Port)))
            {
                await raw.SendJsonAsync(NetMessageCodec.Encode(new HelloMessage(1, " \t\r\n ", "ABC123")));
                string? rejectJson = await ReadWithTimeoutAsync(raw);
                Assert.NotNull(rejectJson);
                var reject = Assert.IsType<RejectMessage>(NetMessageCodec.Decode(rejectJson!));
                Assert.Equal("name", reject.Reason);
            }

            // Валидный raw-клиент получает welcome/lobby, затем malformed-кадр → error, хост жив.
            using (var raw = new FramedTcpConnection(await ConnectTcpAsync(listener.Port)))
            {
                await raw.SendJsonAsync(NetMessageCodec.Encode(new HelloMessage(1, "Raw", "ABC123")));
                string? welcomeJson = await ReadWithTimeoutAsync(raw);
                string? lobbyJson = await ReadWithTimeoutAsync(raw);
                Assert.NotNull(welcomeJson);
                Assert.NotNull(lobbyJson);
                Assert.IsType<WelcomeMessage>(NetMessageCodec.Decode(welcomeJson!));
                Assert.IsType<LobbyMessage>(NetMessageCodec.Decode(lobbyJson!));

                await raw.SendJsonAsync(NetMessageCodec.Encode(new WelcomeMessage(1, 0, 0, 0, 4, "x")));
                string? errorJson = await ReadWithTimeoutAsync(raw);
                Assert.NotNull(errorJson);
                var error = Assert.IsType<ErrorMessage>(NetMessageCodec.Decode(errorJson!));
                Assert.StartsWith("unexpected:", error.Message);
            }

            // Слишком длинный кадр (заголовок > лимита) → хост закрывает только это соединение.
            using (var oversized = new TcpClient())
            {
                await oversized.ConnectAsync("127.0.0.1", listener.Port);
                NetworkStream stream = oversized.GetStream();
                byte[] header = new byte[4];
                BinaryPrimitives.WriteUInt32BigEndian(header, (uint)(NetFrameCodec.MaxFrameBytes + 1));
                await stream.WriteAsync(header);
                await stream.FlushAsync();
                byte[] probe = new byte[1];
                int read = await stream.ReadAsync(probe, 0, 1).WaitAsync(TimeSpan.FromSeconds(5));
                Assert.Equal(0, read);
            }

            // Bob всё ещё в лобби; хост стартует и рассылает снимки.
            await WaitUntilAsync(() => host.Players.Count == 2 || host.Players.Count == 3, "хост обработал плохие соединения");
            Assert.Contains(host.Players, p => p.PlayerId == 2 && p.Name == "Bob");
            Assert.True(host.StartGame());
            for (int i = 0; i < 3; i++)
            {
                host.StepFixed();
            }

            await WaitUntilAsync(() => bob.LatestSnapshot?.Tick == 3, "Bob получает снимки после мусорных peer");

            var late = new RoomClient { AutoPingIntervalMs = 0 };
            try
            {
                RoomRejectedException lateError = await Assert.ThrowsAsync<RoomRejectedException>(
                    () => late.ConnectDirect("127.0.0.1", listener.Port, "Late"));
                Assert.Equal("lobby_full", lateError.Reason);
            }
            finally
            {
                late.Dispose();
            }
        }
        finally
        {
            bob.Close();
        }
    }

    [Fact]
    public async Task Direct_PingMarkers_BroadcastFromClientsAndHost_WithThrottle()
    {
        var host = new RoomHost(WorldSeed, hostName: "Host");
        using var listener = new DirectHostListener(host, port: 0, bindAddress: "127.0.0.1");
        listener.Start();
        using var bob = new RoomClient { AutoPingIntervalMs = 0 };
        using var ann = new RoomClient { AutoPingIntervalMs = 0 };
        var hostPings = new ConcurrentQueue<PingMarkerMessage>();
        var bobPings = new ConcurrentQueue<PingMarkerMessage>();
        var annPings = new ConcurrentQueue<PingMarkerMessage>();
        host.PingMarkerBroadcast += marker => hostPings.Enqueue(marker);
        bob.PingMarkerReceived += marker => bobPings.Enqueue(marker);
        ann.PingMarkerReceived += marker => annPings.Enqueue(marker);

        try
        {
            await bob.ConnectDirect("127.0.0.1", listener.Port, "Bob");
            await ann.ConnectDirect("127.0.0.1", listener.Port, "Ann");
            await WaitUntilAsync(() => host.Players.Count == 3, "два клиента в лобби");
            Assert.True(host.StartGame());
            await WaitUntilAsync(
                () => bob.State == RoomClientState.Playing && ann.State == RoomClientState.Playing
                    && bob.LatestSnapshot is { Tick: 0 } && ann.LatestSnapshot is { Tick: 0 },
                "клиенты в Playing");

            bob.SendPingMarker(PingMarkerKind.Help, new Vector3D(1.25, -2.5, 3.75), -2, 0.0, 10);
            await WaitUntilAsync(
                () => bobPings.Any(m => m.PlayerId == 2 && m.Id == 10)
                    && annPings.Any(m => m.PlayerId == 2 && m.Id == 10)
                    && hostPings.Any(m => m.PlayerId == 2 && m.Id == 10),
                "пинг Bob доставлен всем через хост");

            PingMarkerMessage marker = annPings.First(m => m.PlayerId == 2 && m.Id == 10);
            Assert.Equal(1, marker.Slot);
            Assert.Equal("Bob", marker.PlayerName);
            Assert.Equal("help", marker.Kind);
            Assert.Equal(1.25, marker.X);
            Assert.Equal(-2.5, marker.Y);
            Assert.Equal(3.75, marker.Z);
            Assert.Equal(-2, marker.TargetBodyIndex);
            Assert.Equal(host.LatestSnapshot!.SimTime, marker.SimTime, 6);

            // Повторный пинг того же игрока в том же модельном времени — отказ без рассылки.
            bob.SendPingMarker(PingMarkerKind.Danger, new Vector3D(0, 0, 0), -1, 0.0, 11);
            await WaitUntilAsync(() => bob.LastError == "ping_throttled", "троттлинг пинга Bob");
            await Task.Delay(50);
            Assert.Equal(1, bobPings.Count(m => m.PlayerId == 2));

            // Собственный пинг хоста использует свой кулдаун и тоже виден всем.
            Assert.True(host.SendHostPingMarker(PingMarkerKind.Here, new Vector3D(4, 5, 6), -1, 12));
            await WaitUntilAsync(
                () => bobPings.Any(m => m.PlayerId == 1 && m.Kind == "here" && m.Id == 12)
                    && annPings.Any(m => m.PlayerId == 1 && m.Kind == "here" && m.Id == 12),
                "пинг хоста доставлен клиентам");

            for (int i = 0; i < 30; i++)
            {
                host.StepFixed();
            }

            await WaitUntilAsync(
                () => bob.LatestSnapshot?.Tick == 30 && ann.LatestSnapshot?.Tick == 30,
                "снимок tick 30");
            ann.SendPingMarker(PingMarkerKind.Ack, new Vector3D(0, 1, 0), -1, 0.5, 13);
            await WaitUntilAsync(
                () => bobPings.Any(m => m.PlayerId == 3 && m.Kind == "ack" && m.PlayerName == "Ann")
                    && hostPings.Any(m => m.PlayerId == 3 && m.Id == 13),
                "пинг Ann доставлен");
            Assert.True(host.SendHostPingMarker(PingMarkerKind.Thanks, new Vector3D(0, 0, 0), -1, 14));
            await WaitUntilAsync(
                () => annPings.Any(m => m.PlayerId == 1 && m.Kind == "thanks" && m.Id == 14),
                "второй пинг хоста после кулдауна");

            // Пинг-маркеры не меняют снимок и его золотой хеш.
            Assert.Equal(SnapshotDigest.Compute(host.LatestSnapshot!), SnapshotDigest.Compute(bob.LatestSnapshot!));
            Assert.Equal(SnapshotDigest.Compute(host.LatestSnapshot!), SnapshotDigest.Compute(ann.LatestSnapshot!));
        }
        finally
        {
            bob.Close();
            ann.Close();
        }
    }

    [Fact]
    public async Task Direct_DisconnectOfPilot_ClearsThrustAndRotation_WithoutBlockingOthers()
    {
        var host = new RoomHost(1UL);
        using var listener = new DirectHostListener(host, port: 0, bindAddress: "127.0.0.1");
        listener.Start();
        using var bob = new RoomClient { AutoPingIntervalMs = 0 };
        using var ann = new RoomClient { AutoPingIntervalMs = 0 };
        var accepted = new ConcurrentQueue<(int PlayerId, CommandType Type)>();
        host.CommandAccepted += (pid, type) => accepted.Enqueue((pid, type));
        try
        {
            await bob.ConnectDirect("127.0.0.1", listener.Port, "Bob");
            await ann.ConnectDirect("127.0.0.1", listener.Port, "Ann");
            await WaitUntilAsync(() => host.Players.Count == 3, "два клиента в лобби");

            bob.SendRole(NetRole.Pilot);
            ann.SendRole(NetRole.Crew);
            await WaitUntilAsync(
                () => host.Lobby.FindPlayer(2)?.Role == "pilot" && host.Lobby.FindPlayer(3)?.Role == "crew",
                "роли применены");
            Assert.True(host.StartGame());
            await WaitUntilAsync(() => bob.LatestSnapshot is { Tick: 0 } && ann.LatestSnapshot is { Tick: 0 }, "старт игры");

            int before = accepted.Count;
            bob.SubmitCommand(new MoveCommand(1, bob.NextSequence(), 0.7, 0.2, 0.0));
            bob.SubmitCommand(new RotateCommand(1, bob.NextSequence(), 0.3, 0.0, 0.0));
            await WaitUntilAsync(() => accepted.Count >= before + 2, "команды пилота приняты");

            for (int i = 0; i < 3; i++)
            {
                host.StepFixed();
            }

            await WaitUntilAsync(() => ann.LatestSnapshot?.Tick == 3, "снимок tick 3 у наблюдателя");
            Assert.True(host.LatestSnapshot!.Thrust.Length > 0.0);
            Assert.True(host.LatestSnapshot.Rotation.Length > 0.0);

            bob.Close();
            await WaitUntilAsync(
                () => host.Lobby.FindPlayer(2) is null && ann.Lobby?.Players.Count == 2,
                "пилот отключён и удалён из лобби");

            for (int i = 0; i < 3; i++)
            {
                host.StepFixed();
            }

            await WaitUntilAsync(() => ann.LatestSnapshot?.Tick == 6, "оставшийся клиент получает tick 6");
            Assert.Equal(0.0, host.LatestSnapshot!.Thrust.Length);
            Assert.Equal(0.0, host.LatestSnapshot.Rotation.Length);
            Assert.Equal(SnapshotDigest.Compute(host.LatestSnapshot), SnapshotDigest.Compute(ann.LatestSnapshot!));
        }
        finally
        {
            bob.Close();
            ann.Close();
        }
    }

    [Fact]
    public async Task Direct_DefaultRoles_NonPilotCannotMoveOrRotate_AndFreeAccessIsExplicit()
    {
        var host = new RoomHost(WorldSeed, hostName: "Host");
        using var listener = new DirectHostListener(host, port: 0, bindAddress: "127.0.0.1");
        listener.Start();
        using var bob = new RoomClient { AutoPingIntervalMs = 0 };
        using var ann = new RoomClient { AutoPingIntervalMs = 0 };
        var rejected = new ConcurrentQueue<(int PlayerId, CommandType Type, string Reason)>();
        var accepted = new ConcurrentQueue<(int PlayerId, CommandType Type)>();
        host.CommandRejected += (pid, type, reason) => rejected.Enqueue((pid, type, reason));
        host.CommandAccepted += (pid, type) => accepted.Enqueue((pid, type));

        try
        {
            await bob.ConnectDirect("127.0.0.1", listener.Port, "Bob");
            await ann.ConnectDirect("127.0.0.1", listener.Port, "Ann");
            await WaitUntilAsync(
                () => bob.Lobby is { Players.Count: 3 } && ann.Lobby is { Players.Count: 3 },
                "оба клиента в лобби");

            Assert.Equal("navigator", bob.Lobby!.FindPlayer(2)!.Role);
            Assert.Equal("quartermaster", ann.Lobby!.FindPlayer(3)!.Role);
            Assert.False(bob.Lobby.FreeAccess);
            Assert.False(ann.Lobby!.FreeAccess);
            Assert.False(host.FreeAccess);

            Assert.True(host.StartGame());
            await WaitUntilAsync(
                () => bob.State == RoomClientState.Playing && ann.State == RoomClientState.Playing
                    && bob.LatestSnapshot is { Tick: 0 } && ann.LatestSnapshot is { Tick: 0 },
                "старт игры");

            bob.SubmitCommand(new MoveCommand(1, bob.NextSequence(), 1.0, 0.0, 0.0));
            bob.SubmitCommand(new RotateCommand(1, bob.NextSequence(), 1.0, 0.0, 0.0));
            await WaitUntilAsync(
                () => bob.LastError == "command_denied:role:Rotate"
                    && rejected.Any(r => r.PlayerId == 2 && r.Type == CommandType.Move && r.Reason == "role")
                    && rejected.Any(r => r.PlayerId == 2 && r.Type == CommandType.Rotate && r.Reason == "role"),
                "Navigator не может Move/Rotate без freeAccess");
            ann.SubmitCommand(new MoveCommand(1, ann.NextSequence(), 1.0, 0.0, 0.0));
            await WaitUntilAsync(() => ann.LastError == "command_denied:role:Move", "Quartermaster не может Move");

            for (int i = 0; i < 3; i++)
            {
                host.StepFixed();
            }

            await WaitUntilAsync(() => bob.LatestSnapshot?.Tick == 3 && ann.LatestSnapshot?.Tick == 3, "снимок tick 3");
            Assert.Equal(0.0, host.LatestSnapshot!.Thrust.Length);
            Assert.Equal(0.0, host.LatestSnapshot.Rotation.Length);
            Assert.Equal(SnapshotDigest.Compute(host.LatestSnapshot), SnapshotDigest.Compute(bob.LatestSnapshot!));
            Assert.Equal(SnapshotDigest.Compute(host.LatestSnapshot), SnapshotDigest.Compute(ann.LatestSnapshot!));

            // Свободный доступ включается только явно и приходит клиентам в lobby.
            host.SetFreeAccess(true);
            await WaitUntilAsync(
                () => bob.Lobby?.FreeAccess == true && ann.Lobby?.FreeAccess == true,
                "freeAccess доставлен клиентам");

            int acceptedBefore = accepted.Count;
            bob.SubmitCommand(new MoveCommand(1, bob.NextSequence(), 0.6, 0.0, 0.0));
            await WaitUntilAsync(() => accepted.Count > acceptedBefore, "freeAccess: Move принят");
            for (int i = 0; i < 3; i++)
            {
                host.StepFixed();
            }

            await WaitUntilAsync(() => bob.LatestSnapshot?.Tick == 6 && ann.LatestSnapshot?.Tick == 6, "снимок tick 6");
            Assert.True(host.LatestSnapshot!.Thrust.Length > 0.0);
            Assert.Equal(SnapshotDigest.Compute(host.LatestSnapshot), SnapshotDigest.Compute(bob.LatestSnapshot!));
            Assert.Equal(SnapshotDigest.Compute(host.LatestSnapshot), SnapshotDigest.Compute(ann.LatestSnapshot!));
        }
        finally
        {
            bob.Close();
            ann.Close();
        }
    }

    [Fact]
    public async Task Direct_PilotControlsShip_NonPilotDenied_SnapshotsStayInSync()
    {
        var host = new RoomHost(WorldSeed, hostName: "Host");
        using var listener = new DirectHostListener(host, port: 0, bindAddress: "127.0.0.1");
        listener.Start();
        using var bob = new RoomClient { AutoPingIntervalMs = 0 };
        using var ann = new RoomClient { AutoPingIntervalMs = 0 };
        var accepted = new ConcurrentQueue<(int PlayerId, CommandType Type)>();

        try
        {
            await bob.ConnectDirect("127.0.0.1", listener.Port, "Bob");
            await ann.ConnectDirect("127.0.0.1", listener.Port, "Ann");
            await WaitUntilAsync(() => host.Players.Count == 3 && bob.Lobby is { Players.Count: 3 }, "лобби");
            bob.SendRole(NetRole.Pilot);
            ann.SendRole(NetRole.Quartermaster);
            await WaitUntilAsync(
                () => host.Lobby.FindPlayer(2)?.Role == "pilot" && host.Lobby.FindPlayer(3)?.Role == "quartermaster",
                "роли в лобби");
            host.CommandAccepted += (pid, type) => accepted.Enqueue((pid, type));

            Assert.True(host.StartGame());
            await WaitUntilAsync(
                () => bob.LatestSnapshot is { Tick: 0 } && ann.LatestSnapshot is { Tick: 0 },
                "старт игры");

            int before = accepted.Count;
            bob.SubmitCommand(new MoveCommand(1, bob.NextSequence(), 0.7, 0.0, 0.0));
            bob.SubmitCommand(new RotateCommand(1, bob.NextSequence(), 0.0, 0.4, 0.0));
            await WaitUntilAsync(() => accepted.Count >= before + 2, "Пилот: Move/Rotate приняты");
            Assert.Contains((2, CommandType.Move), accepted);
            Assert.Contains((2, CommandType.Rotate), accepted);

            ann.SubmitCommand(new MoveCommand(1, ann.NextSequence(), 1.0, 0.0, 0.0));
            await WaitUntilAsync(() => ann.LastError == "command_denied:role:Move", "не-Пилот отклонён");

            for (int i = 0; i < 3; i++)
            {
                host.StepFixed();
            }

            await WaitUntilAsync(() => bob.LatestSnapshot?.Tick == 3 && ann.LatestSnapshot?.Tick == 3, "снимок tick 3");
            Assert.True(host.LatestSnapshot!.Thrust.Length > 0.0);
            Assert.True(host.LatestSnapshot.Rotation.Length > 0.0);
            Assert.Equal(SnapshotDigest.Compute(host.LatestSnapshot), SnapshotDigest.Compute(bob.LatestSnapshot!));
            Assert.Equal(SnapshotDigest.Compute(host.LatestSnapshot), SnapshotDigest.Compute(ann.LatestSnapshot!));
        }
        finally
        {
            bob.Close();
            ann.Close();
        }
    }

    [Fact]
    public async Task Direct_HubPresence_BroadcastsThrottlesAndClearsOnLeaveAndDisconnect()
    {
        var host = new RoomHost(WorldSeed, hostName: "Host");
        using var listener = new DirectHostListener(host, port: 0, bindAddress: "127.0.0.1");
        listener.Start();
        using var bob = new RoomClient { AutoPingIntervalMs = 0 };
        using var ann = new RoomClient { AutoPingIntervalMs = 0 };
        var hostEvents = new ConcurrentQueue<HubPresenceMessage>();
        var bobEvents = new ConcurrentQueue<HubPresenceEvent>();
        var annEvents = new ConcurrentQueue<HubPresenceEvent>();
        var annLeft = new ConcurrentQueue<HubPresenceEvent>();
        host.HubPresenceBroadcast += message => hostEvents.Enqueue(message);
        bob.HubPresenceReceived += presence => bobEvents.Enqueue(presence);
        ann.HubPresenceReceived += presence => annEvents.Enqueue(presence);
        ann.HubPresenceLeft += presence => annLeft.Enqueue(presence);

        try
        {
            await bob.ConnectDirect("127.0.0.1", listener.Port, "Bob");
            await ann.ConnectDirect("127.0.0.1", listener.Port, "Ann");
            await WaitUntilAsync(() => host.Players.Count == 3 && bob.Lobby is { Players.Count: 3 }, "лобби");
            Assert.False(bob.SendHubPresence(1, 2, 3, 0, "idle"));
            Assert.True(host.StartGame());
            await WaitUntilAsync(
                () => bob.State == RoomClientState.Playing && ann.State == RoomClientState.Playing
                    && bob.LatestSnapshot is { Tick: 0 } && ann.LatestSnapshot is { Tick: 0 },
                "старт игры");

            Assert.True(bob.SendHubPresence(100, -100, 5, 10, "emote:wave", 21));
            await WaitUntilAsync(
                () => bobEvents.Any(e => e.PlayerId == 2 && e.Id == 21)
                    && annEvents.Any(e => e.PlayerId == 2 && e.Id == 21)
                    && hostEvents.Any(e => e.PlayerId == 2 && e.Id == 21),
                "присутствие Bob доставлено всем");
            HubPresenceEvent pres = annEvents.First(e => e.PlayerId == 2 && e.Id == 21);
            Assert.Equal(1, pres.Slot);
            Assert.Equal("Bob", pres.Name);
            Assert.Equal(50.0, pres.X);
            Assert.Equal(-50.0, pres.Y);
            Assert.Equal(5.0, pres.Z);
            Assert.InRange(pres.Yaw, -Math.PI, Math.PI);
            Assert.Equal("emote:wave", pres.Anim);

            // Троттлинг 10 Гц: без продвижения модельного времени второе обновление отбрасывается.
            Assert.True(bob.SendHubPresence(1, 1, 1, 0, "walk", 22));
            await Task.Delay(120);
            Assert.Single(annEvents, e => e.PlayerId == 2 && !e.Left);

            for (int i = 0; i < 6; i++)
            {
                host.StepFixed();
            }

            Assert.True(bob.SendHubPresence(2, 2, 2, 0, "walk", 23));
            await WaitUntilAsync(() => annEvents.Any(e => e.PlayerId == 2 && e.Id == 23), "обновление после 0.1 с");

            // Присутствие хоста тоже широковещательное.
            Assert.True(host.SendHostHubPresence(1, 2, 3, 0, "idle", 31));
            await WaitUntilAsync(
                () => bobEvents.Any(e => e.PlayerId == 1 && e.Id == 31 && e.Slot == 0 && e.Name == "Host")
                    && annEvents.Any(e => e.PlayerId == 1 && e.Id == 31),
                "присутствие хоста доставлено");

            // Явный выход из хаба.
            Assert.True(bob.SendHubPresenceLeft());
            await WaitUntilAsync(
                () => annLeft.Any(e => e.PlayerId == 2 && e.Left) && hostEvents.Any(e => e.PlayerId == 2 && e.Left),
                "Bob покинул хаб");

            // Дисконнект игрока, который был в хабе, тоже рассылает left=true.
            Assert.True(bob.SendHubPresence(4, 5, 6, 0, "idle", 24));
            await WaitUntilAsync(() => annEvents.Any(e => e.PlayerId == 2 && e.Id == 24), "Bob снова в хабе");
            int leftCountBefore = annLeft.Count;
            bob.Close();
            await WaitUntilAsync(
                () => annLeft.Count > leftCountBefore && annLeft.Any(e => e.PlayerId == 2 && e.Left),
                "дисконнект Bob в хабе убирает аватар");
            await WaitUntilAsync(() => host.Lobby.FindPlayer(2) is null, "Bob удалён из ростера");
        }
        finally
        {
            bob.Close();
            ann.Close();
        }
    }

    [Fact]
    public async Task Direct_ArcadeDarts_FullMatchRematchLeave_AndSnapshotsStayConsistent()
    {
        var host = new RoomHost(WorldSeed, hostName: "Host");
        using var listener = new DirectHostListener(host, port: 0, bindAddress: "127.0.0.1");
        listener.Start();
        using var bob = new RoomClient { AutoPingIntervalMs = 0 };
        using var ann = new RoomClient { AutoPingIntervalMs = 0 };

        var hostStates = new ConcurrentQueue<ArcadeStateMessage>();
        var hostResults = new ConcurrentQueue<ArcadeResultMessage>();
        var bobStates = new ConcurrentQueue<ArcadeStateMessage>();
        var bobResults = new ConcurrentQueue<ArcadeResultMessage>();
        var annStates = new ConcurrentQueue<ArcadeStateMessage>();
        var annResults = new ConcurrentQueue<ArcadeResultMessage>();
        host.ArcadeStateBroadcast += message => hostStates.Enqueue(message);
        host.ArcadeResultBroadcast += message => hostResults.Enqueue(message);
        bob.ArcadeStateReceived += message => bobStates.Enqueue(message);
        bob.ArcadeResultReceived += message => bobResults.Enqueue(message);
        ann.ArcadeStateReceived += message => annStates.Enqueue(message);
        ann.ArcadeResultReceived += message => annResults.Enqueue(message);

        try
        {
            await bob.ConnectDirect("127.0.0.1", listener.Port, "Bob");
            await ann.ConnectDirect("127.0.0.1", listener.Port, "Ann");
            await WaitUntilAsync(() => host.Players.Count == 3 && bob.Lobby is { Players.Count: 3 }, "лобби из трёх");
            Assert.False(bob.SendArcadeCreate(ArcadeGameKind.Darts, 2));
            Assert.True(host.StartGame());
            await WaitUntilAsync(
                () => bob.State == RoomClientState.Playing && ann.State == RoomClientState.Playing
                    && bob.LatestSnapshot is { Tick: 0 } && ann.LatestSnapshot is { Tick: 0 },
                "старт игры");

            // Клиент тоже может создать стол; здесь создаёт хост, а Bob занимает второе место.
            ArcadeActionResult created = host.CreateArcadeTable(ArcadeGameKind.Darts, 2);
            Assert.True(created.Ok, created.Error);
            string tableId = created.TableId;
            await WaitUntilAsync(
                () => bobStates.Any(m => m.TableId == tableId) && annStates.Any(m => m.TableId == tableId),
                "состояние стола доставлено клиентам");

            Assert.True(bob.SendArcadeJoin(tableId));
            await WaitUntilAsync(
                () => hostStates.Any(m => m.TableId == tableId && m.State.Seats.Count == 2 && m.State.Seats.Any(s => s.PlayerId == 2 && !s.Ready)),
                "Bob занял место");
            Assert.True(bob.SendArcadeInput(tableId, ArcadeInputAction.Ready, 1.0));
            await WaitUntilAsync(
                () => hostStates.Any(m => m.TableId == tableId && m.State.Seats.Any(s => s.PlayerId == 2 && s.Ready)),
                "Bob готов");
            Assert.True(host.StartArcadeTable(tableId).Ok);
            await WaitUntilAsync(
                () => bobStates.Any(m => m.TableId == tableId && m.Phase == (int)ArcadeTablePhase.Playing)
                    && hostStates.Last(m => m.TableId == tableId).State.ActivePlayerId == 1,
                "матч начат, ход хоста");

            // Полный матч: 3 раунда, по 3 дротика; центр «20» с силой 0.65 даёт ровно 20 очков.
            for (int round = 0; round < ArcadeTableRules.DartsRounds; round++)
            {
                for (int seat = 0; seat < 2; seat++)
                {
                    int playerId = seat == 0 ? 1 : 2;
                    for (int dart = 0; dart < DartsRules.DartsPerTurn; dart++)
                    {
                        int expected = ((round * DartsRules.DartsPerTurn) + dart + 1) * 20;
                        if (playerId == 1)
                        {
                            ArcadeActionResult input = host.SubmitArcadeInput(tableId, ArcadeInputAction.ThrowDart, 0.0, 0.65);
                            Assert.True(input.Ok, input.Error);
                        }
                        else
                        {
                            Assert.True(bob.SendArcadeInput(tableId, ArcadeInputAction.ThrowDart, 0.0, 0.65));
                        }

                        await WaitUntilAsync(
                            () => hostStates.Any(m => m.TableId == tableId
                                && m.State.Darts.Any(d => d.PlayerId == playerId && d.TotalScore == expected)),
                            $"бросок игрока {playerId}: {expected}");

                        for (int i = 0; i < 3; i++)
                        {
                            host.StepFixed();
                        }
                    }
                }
            }

            await WaitUntilAsync(
                () => hostResults.Count >= 1 && bobResults.Count >= 1 && annResults.Count >= 1,
                "результат матча доставлен всем");
            ArcadeResultMessage result = hostResults.Last();
            Assert.Equal(tableId, result.TableId);
            Assert.Equal("darts", result.Kind);
            Assert.Equal(0, result.MatchIndex);
            Assert.Equal(new[] { 1, 2 }, result.Result.WinnerPlayerIds);
            Assert.Equal(180, result.Result.Scores.Single(s => s.PlayerId == 1).Score);
            Assert.Equal(180, result.Result.Scores.Single(s => s.PlayerId == 2).Score);
            await WaitUntilAsync(
                () => bobStates.LastOrDefault(m => m.TableId == tableId) is { } state
                    && state.Phase == (int)ArcadeTablePhase.Finished,
                "Bob видит завершение матча");

            // Реванш: голоса хоста и клиента поднимают новый матч с новым сидом.
            ulong firstSeed = hostStates.First(m => m.TableId == tableId && m.Phase == (int)ArcadeTablePhase.Playing).State.MatchSeed;
            Assert.True(host.RequestArcadeRematch(tableId).Ok);
            Assert.True(bob.SendArcadeRematch(tableId));
            await WaitUntilAsync(
                () => bobStates.Any(m => m.TableId == tableId && m.State.MatchIndex == 1 && m.Phase == (int)ArcadeTablePhase.Playing)
                    && bobStates.Last(m => m.TableId == tableId).State.MatchIndex == 1,
                "реванш начат");
            ArcadeStateMessage rematch = bobStates.Last(m => m.TableId == tableId);
            Assert.Equal((int)ArcadeTablePhase.Playing, rematch.Phase);
            Assert.NotEqual(firstSeed, rematch.State.MatchSeed);
            Assert.Equal(ArcadeTableRules.ComputeMatchSeed(WorldSeed, string.Empty, tableId, 1), rematch.State.MatchSeed);

            // Выход Bob во время матча не ломает партию: хост-авторитетно остаётся победителем.
            Assert.True(bob.SendArcadeLeave(tableId));
            await WaitUntilAsync(
                () => hostStates.Last(m => m.TableId == tableId) is { } state
                    && state.State.MatchIndex == 1
                    && state.Phase == (int)ArcadeTablePhase.Finished
                    && state.State.Seats.Count == 1
                    && state.State.WinnerPlayerIds.Count == 1
                    && state.State.WinnerPlayerIds[0] == 1,
                "выход Bob завершил матч победой хоста");
            await WaitUntilAsync(() => hostResults.Count >= 2 && bobResults.Count >= 2 && annResults.Count >= 2, "второй результат доставлен");

            // Снимки мира у всех совпадают (аркада не меняет состояние симуляции).
            await WaitUntilAsync(
                () => bob.LatestSnapshot?.Tick == host.LatestSnapshot!.Tick
                    && ann.LatestSnapshot?.Tick == host.LatestSnapshot!.Tick,
                "клиенты получили актуальный тик снимка");
            string digest = SnapshotDigest.Compute(host.LatestSnapshot!);
            Assert.Equal(digest, SnapshotDigest.Compute(bob.LatestSnapshot!));
            Assert.Equal(digest, SnapshotDigest.Compute(ann.LatestSnapshot!));
        }
        finally
        {
            bob.Close();
            ann.Close();
        }
    }

    internal static int FindOfferIndex(ulong worldSeed, int runIndex)
    {
        StarSystemModel model = StarSystemModel.Create(GalaxyGenerator.GenerateGalaxy(worldSeed, 0), 0);
        IReadOnlyList<MissionOffer> offers = MissionGenerator.GenerateOffers(worldSeed, 0, 0, runIndex, 0, model);
        Assert.NotEmpty(offers);
        return offers[0].OfferIndex;
    }

    internal static async Task WaitUntilAsync(Func<bool> condition, string description, int timeoutMs = 5000)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!condition())
        {
            if (stopwatch.ElapsedMilliseconds >= timeoutMs)
            {
                throw new Xunit.Sdk.XunitException($"Таймаут {timeoutMs} мс: {description}");
            }

            await Task.Delay(10);
        }
    }

    private static async Task<TcpClient> ConnectTcpAsync(int port)
    {
        var client = new TcpClient { NoDelay = true };
        await client.ConnectAsync("127.0.0.1", port);
        return client;
    }

    private static Task<string?> ReadWithTimeoutAsync(FramedTcpConnection connection)
    {
        return connection.ReadJsonAsync().WaitAsync(TimeSpan.FromSeconds(5));
    }
}
