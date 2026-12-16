using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Generation;
using DarkSpace.Core.Network;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Simulation.Run;
using DarkSpace.Core.Surface;
using DarkSpace.Core.Systems.Orbital;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Юнит-тесты <see cref="RoomHost"/> на in-memory peer-ссылках (без сокетов).</summary>
public sealed class NetRoomHostTests
{
    private const ulong Seed = 123UL;

    [Fact]
    public void Hello_AssignsSlots_AndSendsWelcomeThenLobby()
    {
        var host = new RoomHost(Seed, runIndex: 0, hostName: "Host");
        var joined = new List<(int PlayerId, string Name)>();
        host.PeerJoined += (id, name) => joined.Add((id, name));

        FakePeerLink bob = JoinClient(host, 1, "Bob");
        FakePeerLink ann = JoinClient(host, 2, "Ann");

        List<NetMessage> bobMessages = bob.Messages();
        var welcome = Assert.IsType<WelcomeMessage>(bobMessages[0]);
        Assert.Equal(2, welcome.PlayerId);
        Assert.Equal(1, welcome.Slot);
        Assert.Equal(Seed, welcome.WorldSeed);
        Assert.Equal(0, welcome.RunIndex);
        Assert.Equal(4, welcome.MaxPlayers);
        Assert.Equal("Host", welcome.HostName);

        var bobLobby = Assert.IsType<LobbyMessage>(bobMessages[1]);
        Assert.Equal(2, bobLobby.Players.Count);
        bobLobby = LastOf<LobbyMessage>(bob);
        Assert.Equal("lobby", bobLobby.Status);
        Assert.Equal(4, bobLobby.MaxPlayers);
        Assert.Equal(3, bobLobby.Players.Count);
        Assert.Equal(1, bobLobby.Players[0].PlayerId);
        Assert.Equal(0, bobLobby.Players[0].Slot);
        Assert.Equal("Host", bobLobby.Players[0].Name);
        Assert.Equal("pilot", bobLobby.Players[0].Role);
        Assert.True(bobLobby.Players[0].Ready);
        Assert.True(bobLobby.Players[0].IsHost);
        Assert.Equal(2, bobLobby.Players[1].PlayerId);
        Assert.Equal(1, bobLobby.Players[1].Slot);
        Assert.Equal("Bob", bobLobby.Players[1].Name);
        Assert.Equal("navigator", bobLobby.Players[1].Role);
        Assert.False(bobLobby.Players[1].Ready);
        Assert.False(bobLobby.Players[1].IsHost);
        Assert.Equal(3, bobLobby.Players[2].PlayerId);
        Assert.Equal(2, bobLobby.Players[2].Slot);
        Assert.Equal("Ann", bobLobby.Players[2].Name);
        Assert.Equal("quartermaster", bobLobby.Players[2].Role);

        Assert.Equal(2, joined.Count);
        Assert.Contains((2, "Bob"), joined);
        Assert.Contains((3, "Ann"), joined);
        Assert.Equal(3, host.Players.Count);
        Assert.Equal(RoomPhase.Lobby, host.Status);
        Assert.False(host.IsRunning);
        Assert.Null(host.LatestSnapshot);
    }

    [Fact]
    public void Hello_RejectsVersionNameFullAndLobbyFull()
    {
        var host = new RoomHost(Seed, maxPlayers: 2);

        var badVersion = new FakePeerLink(1);
        host.AddPeer(badVersion);
        badVersion.DeliverMessage(new HelloMessage(99, "Bob", "ABC123"));
        Assert.Equal("version", LastOf<RejectMessage>(badVersion).Reason);
        Assert.False(badVersion.IsConnected);

        var badName = new FakePeerLink(2);
        host.AddPeer(badName);
        badName.DeliverMessage(new HelloMessage(1, " \t\r\n ", "ABC123"));
        Assert.Equal("name", LastOf<RejectMessage>(badName).Reason);

        FakePeerLink bob = JoinClient(host, 3, "  \tBob\n  ");
        Assert.Equal("Bob", host.Players[1].Name);

        var third = new FakePeerLink(4);
        host.AddPeer(third);
        third.DeliverMessage(new HelloMessage(1, "Cara", "ABC123"));
        Assert.Equal("full", LastOf<RejectMessage>(third).Reason);

        host.StartGame();
        var late = new FakePeerLink(5);
        host.AddPeer(late);
        late.DeliverMessage(new HelloMessage(1, "Late", "ABC123"));
        Assert.Equal("lobby_full", LastOf<RejectMessage>(late).Reason);
    }

    [Fact]
    public void Lobby_ReadyRoleAndHostRoleChanges_BroadcastLobby()
    {
        var host = new RoomHost(Seed);
        var lobbyEvents = new List<LobbyState>();
        host.LobbyChanged += state => lobbyEvents.Add(state);
        FakePeerLink bob = JoinClient(host, 1, "Bob");
        int lobbyCountBefore = lobbyEvents.Count;

        bob.DeliverMessage(new ReadyMessage(true));
        LobbyMessage lobby = LastOf<LobbyMessage>(bob);
        Assert.True(lobby.Players[1].Ready);
        Assert.True(host.Players[1].Ready);
        Assert.True(lobbyEvents.Count > lobbyCountBefore);

        bob.DeliverMessage(new RoleMessage("pilot"));
        Assert.Equal("pilot", host.Players[1].Role);
        Assert.Equal("pilot", LastOf<LobbyMessage>(bob).Players[1].Role);

        bob.DeliverMessage(new RoleMessage("navigator"));
        Assert.Equal("navigator", host.Players[1].Role);

        bob.DeliverMessage(new RoleMessage("wizard"));
        Assert.Equal("invalid_role", LastOf<ErrorMessage>(bob).Message);
        Assert.Equal("navigator", host.Players[1].Role);

        Assert.True(host.SetPlayerRole(2, NetRole.Quartermaster));
        Assert.Equal("quartermaster", host.Players[1].Role);
        Assert.Equal("quartermaster", LastOf<LobbyMessage>(bob).Players[1].Role);

        host.StartGame();
        bob.DeliverMessage(new RoleMessage("pilot"));
        Assert.Equal("role_locked", LastOf<ErrorMessage>(bob).Message);
        Assert.Equal("quartermaster", host.Players[1].Role);
    }

    [Fact]
    public void StartGame_SendsStartAndSnapshotsEveryThirdTick()
    {
        var host = new RoomHost(Seed, runIndex: 2, initialMissionOfferIndex: 1);
        FakePeerLink bob = JoinClient(host, 1, "Bob");

        Assert.True(host.StartGame());
        Assert.False(host.StartGame());
        Assert.True(host.IsRunning);
        Assert.Equal(RoomPhase.Playing, host.Status);

        List<NetMessage> afterStart = bob.Messages();
        var start = Assert.IsType<StartMessage>(afterStart[2]);
        Assert.Equal(Seed, start.WorldSeed);
        Assert.Equal(2, start.RunIndex);
        Assert.Equal(1, start.InitialMissionOfferIndex);
        Assert.Equal(FlightMode.EliteAligned, start.FlightMode);
        var playingLobby = Assert.IsType<LobbyMessage>(afterStart[3]);
        Assert.Equal("playing", playingLobby.Status);
        var initialSnapshot = Assert.IsType<SnapshotMessage>(afterStart[4]);
        Assert.Equal(0, DecodeSnapshot(initialSnapshot).Tick);
        Assert.Equal(0, host.LatestSnapshot!.Tick);

        for (int i = 0; i < 30; i++)
        {
            host.StepFixed();
            Assert.Equal(i + 1, host.LatestSnapshot!.Tick);
        }

        List<SnapshotMessage> snapshots = bob.Messages().OfType<SnapshotMessage>().ToList();
        long[] ticks = snapshots.Select(s => DecodeSnapshot(s).Tick).ToArray();
        Assert.Equal(new long[] { 0, 3, 6, 9, 12, 15, 18, 21, 24, 27, 30 }, ticks);
    }

    [Fact]
    public void StartGame_LocksAnnouncedMode_AndAppliesLateralThrustInNewtonian()
    {
        using var host = new RoomHost(Seed);
        FakePeerLink bob = JoinClient(host, 1, "Bob");
        Assert.Throws<ArgumentOutOfRangeException>(() => host.FlightMode = (FlightMode)99);
        host.FlightMode = FlightMode.Newtonian;
        Assert.True(host.StartGame());
        Assert.Equal(FlightMode.Newtonian, LastOf<StartMessage>(bob).FlightMode);
        Assert.Throws<InvalidOperationException>(() => host.FlightMode = FlightMode.EliteAligned);
        Assert.Equal(FlightMode.Newtonian, host.FlightMode);

        double initialFuel = host.LatestSnapshot!.Fuel;
        Assert.True(host.SubmitLocalCommand(new MoveCommand(1, 1, 0.0, 0.5, -0.5)));
        host.StepFixed();
        Assert.True(host.LatestSnapshot!.Fuel < initialFuel);
    }

    [Fact]
    public void Step_Accumulator_UsesFixed60HzAndCapsCatchUpSteps()
    {
        var host = new RoomHost(Seed);
        host.StartGame();
        host.Step(1.0 / 60.0);
        Assert.Equal(1, host.LatestSnapshot!.Tick);
        host.Step(3.0 / 60.0);
        Assert.Equal(4, host.LatestSnapshot!.Tick);
        host.Step(1.0);
        Assert.Equal(4 + RoomHost.MaxSimStepsPerFrame, host.LatestSnapshot!.Tick);
        host.Step(1.0 / 60.0);
        Assert.Equal(4 + RoomHost.MaxSimStepsPerFrame + 1, host.LatestSnapshot!.Tick);
        Assert.Throws<ArgumentOutOfRangeException>(() => host.Step(-1));
    }

    /// <summary>Пилот управляет вылазкой от своего сетевого id, остальные не меняют общий рюкзак.</summary>
    [Fact]
    public void Expedition_ValidatesRoleIdentityAndFiniteCoordinates()
    {
        using var host = new RoomHost(Seed);
        FakePeerLink pilot = JoinClient(host, 1, "Pilot");
        FakePeerLink quartermaster = JoinClient(host, 2, "Quartermaster");
        Assert.True(host.SetPlayerRole(2, NetRole.Pilot));
        Assert.True(host.StartGame());
        var accepted = new List<(int, CommandType)>();
        host.CommandAccepted += (id, type) => accepted.Add((id, type));

        var request = new ExpeditionCommand(1, 0, ExpeditionAction.BindQuick, 1, 3);
        var walk = new SurfaceMoveCommand(1, 1, new SurfaceWalkInput(0, 1, 0, false, false));
        foreach (IGameCommand command in new IGameCommand[] { request, walk })
        {
            var packet = new CommandMessage(EncodeCommand(command));
            quartermaster.DeliverMessage(packet);
            Assert.Equal($"command_denied:role:{command.Type}", LastOf<ErrorMessage>(quartermaster).Message);
            pilot.DeliverMessage(packet);
        }

        var invalid = walk with { Input = walk.Input with { CameraYaw = double.NaN } };
        pilot.DeliverMessage(new CommandMessage(EncodeCommand(invalid)));
        Assert.Equal("command_invalid", LastOf<ErrorMessage>(pilot).Message);
        Assert.False(host.SubmitLocalCommand(invalid));
        Assert.Equal(new[] { (2, CommandType.Expedition), (2, CommandType.SurfaceMove) }, accepted);
    }

    [Fact]
    public void RemoteCommands_RespectRolesFreeAccessAndHostOnly()
    {
        var host = new RoomHost(Seed);
        FakePeerLink bob = JoinClient(host, 1, "Bob");
        FakePeerLink ann = JoinClient(host, 2, "Ann");
        var rejected = new List<(int PlayerId, CommandType Type, string Reason)>();
        host.CommandRejected += (id, type, reason) => rejected.Add((id, type, reason));

        // До старта команды отклоняются.
        bob.DeliverMessage(new CommandMessage(EncodeCommand(new MoveCommand(2, 0, 1, 0, 0))));
        Assert.Equal("not_started", LastOf<ErrorMessage>(bob).Message);

        host.StartGame();

        // Bob по умолчанию Navigator: Move запрещён, SetTarget разрешён.
        bob.DeliverMessage(new CommandMessage(EncodeCommand(new MoveCommand(2, 0, 1, 0, 0))));
        Assert.Equal("command_denied:role:Move", LastOf<ErrorMessage>(bob).Message);
        Assert.Contains((2, CommandType.Move, "role"), rejected);

        bob.DeliverMessage(new CommandMessage(EncodeCommand(new SetTargetCommand(2, 0, 1))));
        host.StepFixed();
        Assert.Equal(1, host.LatestSnapshot!.TargetBodyIndex);

        // NextRun всегда host-only для клиента.
        bob.DeliverMessage(new CommandMessage(EncodeCommand(new NextRunCommand(2, 5))));
        Assert.Equal("command_denied:host:NextRun", LastOf<ErrorMessage>(bob).Message);
        Assert.Contains((2, CommandType.NextRun, "host"), rejected);

        // Ann по умолчанию Quartermaster: Move запрещён, BuyItem разрешён.
        ann.DeliverMessage(new CommandMessage(EncodeCommand(new MoveCommand(3, 0, 1, 0, 0))));
        Assert.Equal("command_denied:role:Move", LastOf<ErrorMessage>(ann).Message);
        ann.DeliverMessage(new CommandMessage(EncodeCommand(new BuyItemCommand(99, 0, 12, 4))));
        host.StepFixed();
        Assert.Equal(4, host.LatestSnapshot!.Cargo[12]);
        Assert.True(host.LatestSnapshot.Credits < WorldSimulation.StartingCredits);

        // ChatCommand с подменённым PlayerId получает PlayerId отправителя (2).
        bob.DeliverMessage(new CommandMessage(EncodeCommand(new ChatCommand(1, 1, "я на связи"))));
        host.StepFixed();
        Assert.Contains("[2] я на связи", host.LatestSnapshot.ChatLog);

        // Свободный доступ: Ann (Quartermaster) может слать Move; NextRun по-прежнему нельзя.
        host.SetFreeAccess(true);
        Assert.True(host.FreeAccess);
        double speedBefore = host.LatestSnapshot.Speed;
        ann.DeliverMessage(new CommandMessage(EncodeCommand(new MoveCommand(1, 2, 0.5, 0.0, 0.0))));
        host.StepFixed();
        Assert.True(host.LatestSnapshot.Speed > speedBefore);
        Assert.Equal(1, rejected.Count(r => r.PlayerId == 3 && r.Type == CommandType.Move));

        bob.DeliverMessage(new CommandMessage(EncodeCommand(new NextRunCommand(2, 5))));
        Assert.Equal("command_denied:host:NextRun", LastOf<ErrorMessage>(bob).Message);
        Assert.Equal(2, rejected.Count(r => r.PlayerId == 2 && r.Type == CommandType.NextRun && r.Reason == "host"));

        // Хост может всё локально: NextRun только после AbandonRun.
        Assert.True(host.SubmitLocalCommand(new AbandonRunCommand(99, 0)));
        host.StepFixed();
        Assert.Equal(RunStatus.Abandoned, host.LatestSnapshot.Run.Status);
        Assert.True(host.SubmitLocalCommand(new NextRunCommand(99, 1)));
        host.StepFixed();
        Assert.Equal(1, host.LatestSnapshot.Run.RunIndex);
        Assert.Equal(RunStatus.Active, host.LatestSnapshot.Run.Status);

        // Хост-команда ChatCommand нормализуется к PlayerId 1.
        Assert.True(host.SubmitLocalCommand(new ChatCommand(42, 2, "хост говорит")));
        host.StepFixed();
        Assert.Contains("[1] хост говорит", host.LatestSnapshot.ChatLog);

        // Мусорная/нечисловая команда не роняет хост.
        bob.DeliverMessage(new CommandMessage("{ мусор"));
        Assert.Equal("command_invalid", LastOf<ErrorMessage>(bob).Message);
        bob.DeliverMessage(new CommandMessage(EncodeCommand(new MoveCommand(2, 0, double.NaN, 0, 0))));
        Assert.Equal("command_invalid", LastOf<ErrorMessage>(bob).Message);
    }

    [Fact]
    public void Chat_PingPong_AndSanitization()
    {
        var host = new RoomHost(Seed);
        FakePeerLink bob = JoinClient(host, 1, "Bob");
        FakePeerLink ann = JoinClient(host, 2, "Ann");
        var broadcasts = new List<ChatServerMessage>();
        host.ChatBroadcast += message => broadcasts.Add(message);

        host.StartGame();

        bob.DeliverMessage(new ChatClientMessage("  привет\n\tмир  "));
        var chat = LastOf<ChatServerMessage>(ann);
        Assert.Equal(2, chat.From);
        Assert.Equal("Bob", chat.FromName);
        Assert.Equal("привет мир", chat.Text);
        Assert.Single(broadcasts);
        Assert.Equal("привет мир", broadcasts[0].Text);

        host.SendHostChat("  от хоста ");
        var hostChat = LastOf<ChatServerMessage>(bob);
        Assert.Equal(1, hostChat.From);
        Assert.Equal("Host", hostChat.FromName);
        Assert.Equal("от хоста", hostChat.Text);
        int messagesBeforeEmpty = bob.Messages().Count;
        host.SendHostChat(" \n ");
        Assert.Equal(messagesBeforeEmpty, bob.Messages().Count);

        // Клиентский ping → немедленный pong.
        bob.DeliverMessage(new PingMessage(55));
        Assert.Equal(55, LastOf<PongMessage>(bob).T);

        // Хост шлёт ping раз в 2 секунды; pong клиента обновляет pingMs в лобби.
        for (int i = 0; i < 125; i++)
        {
            host.StepFixed();
        }

        PingMessage hostPing = LastOf<PingMessage>(bob);
        bob.DeliverMessage(new PongMessage(hostPing.T));
        Assert.True(host.Lobby.FindPlayer(2)!.PingMs >= 1);
    }

    [Fact]
    public void Disconnect_InLobby_FreesSlotAndBroadcastsLobby()
    {
        var host = new RoomHost(Seed);
        FakePeerLink bob = JoinClient(host, 1, "Bob");
        FakePeerLink ann = JoinClient(host, 2, "Ann");
        int annMessagesBefore = ann.Messages().Count;

        bob.Close("bye");
        Assert.Null(host.Lobby.FindPlayer(2));
        Assert.Equal(2, host.Players.Count);
        Assert.Equal(3, host.Players[1].PlayerId);
        Assert.True(ann.Messages().Count > annMessagesBefore);
        Assert.Equal(2, LastOf<LobbyMessage>(ann).Players.Count);

        FakePeerLink cara = JoinClient(host, 3, "Cara");
        var welcome = FirstOf<WelcomeMessage>(cara);
        Assert.Equal(2, welcome.PlayerId);
        Assert.Equal(1, welcome.Slot);
        Assert.Equal("Cara", host.Lobby.FindPlayer(2)!.Name);
    }

    [Fact]
    public void Disconnect_OfPilot_ClearsThrustAndRotation_AndRemainingClientKeepsReceiving()
    {
        var host = new RoomHost(Seed);
        FakePeerLink bob = JoinClient(host, 1, "Bob");
        FakePeerLink ann = JoinClient(host, 2, "Ann");
        bob.DeliverMessage(new RoleMessage("pilot"));
        host.StartGame();

        bob.DeliverMessage(new CommandMessage(EncodeCommand(new RotateCommand(2, 0, 1.0, 0.0, 0.0))));
        bob.DeliverMessage(new CommandMessage(EncodeCommand(new MoveCommand(2, 1, 1.0, 0.0, 0.0))));
        host.StepFixed();
        Assert.True(host.LatestSnapshot!.Thrust.Length > 0 || host.LatestSnapshot.Rotation.Length > 0);

        int annSnapshotsBefore = ann.Messages().OfType<SnapshotMessage>().Count();
        var left = new List<(int PlayerId, string Name)>();
        host.PeerLeft += (id, name) => left.Add((id, name));
        bob.Close("network_lost");

        Assert.Null(host.Lobby.FindPlayer(2));
        Assert.NotNull(host.Lobby.FindPlayer(3));
        Assert.True(host.Lobby.IsPlaying);
        Assert.Single(left);
        Assert.Equal((2, "Bob"), left[0]);
        LobbyMessage annLobby = LastOf<LobbyMessage>(ann);
        Assert.Equal(2, annLobby.Players.Count);
        Assert.Equal(3, annLobby.Players[1].PlayerId);

        host.StepFixed();
        host.StepFixed();
        host.StepFixed();
        Assert.Equal(0.0, host.LatestSnapshot!.Thrust.Length);
        Assert.Equal(0.0, host.LatestSnapshot.Rotation.Length);
        Assert.True(ann.Messages().OfType<SnapshotMessage>().Count() > annSnapshotsBefore);

        // Во время игры late join закрыт: новый клиент получает reject lobby_full.
        FakePeerLink cara = JoinClient(host, 3, "Cara");
        Assert.Equal("lobby_full", LastOf<RejectMessage>(cara).Reason);
    }

    /// <summary>Высадка идёт на хосте, при потере связи персонаж тормозит, скафандр продолжает расходовать O2.</summary>
    [Fact]
    public void Disconnect_OfPilot_StopsSurfaceWalkButKeepsExpeditionActive()
    {
        using var host = new RoomHost(Seed);
        FakePeerLink pilot = JoinClient(host, 1, "Pilot");
        Assert.True(host.SetPlayerRole(2, NetRole.Pilot));
        Assert.True(host.StartGame());

        void Send(IGameCommand command) => pilot.DeliverMessage(new CommandMessage(EncodeCommand(command)));
        void Advance(int ticks)
        {
            for (int tick = 0; tick < ticks; tick++)
            {
                host.StepFixed();
            }
        }

        // На сиде 123 станция рядом с ледяной планетой 0. Секунда на автопилот и восемь на посадку.
        Send(new SetTargetCommand(2, 0, 0));
        Send(new SetAutoNavigateCommand(2, 1, true));
        Advance(60);
        Send(new DockCommand(2, 2));
        Advance(480);
        Assert.Equal(LandingPhase.Landed, host.LatestSnapshot!.Landing.Phase);

        Send(new ExpeditionCommand(2, 3, ExpeditionAction.ExitShip));
        Send(new SurfaceMoveCommand(2, 4, new SurfaceWalkInput(1, 0, 0, false, false)));
        Advance(12);
        SimulationSnapshot moving = DecodeSnapshot(LastOf<SnapshotMessage>(pilot));
        Assert.True(moving.Expedition.Outside);
        Assert.True(moving.Expedition.Walker.HorizontalSpeed > 0);
        Assert.Equal(SnapshotDigest.Compute(host.LatestSnapshot), SnapshotDigest.Compute(moving));

        pilot.Close("network_lost");
        Advance(15);
        ExpeditionSnapshot stopped = host.LatestSnapshot.Expedition;
        Assert.True(stopped.Outside);
        Assert.Equal(0, stopped.Walker.HorizontalSpeed);
        Assert.True(stopped.Survival.OxygenSeconds < moving.Expedition.Survival.OxygenSeconds);
    }

    [Fact]
    public void MalformedFrames_ExpectedHello_AndHostClose_AreHandled()
    {
        var host = new RoomHost(Seed);
        FakePeerLink bob = JoinClient(host, 1, "Bob");
        int bobMessages = bob.Messages().Count;

        bob.DeliverRaw("{ not json");
        Assert.Equal("malformed", LastOf<ErrorMessage>(bob).Message);
        Assert.Equal(bobMessages + 1, bob.Messages().Count);

        bob.DeliverMessage(new HelloMessage(1, "Bob2", "ABC123"));
        Assert.Equal("already_joined", LastOf<ErrorMessage>(bob).Message);

        var silent = new FakePeerLink(2);
        host.AddPeer(silent);
        silent.DeliverMessage(new ReadyMessage(true));
        Assert.Equal("expected_hello", LastOf<ErrorMessage>(silent).Message);
        Assert.False(silent.IsConnected);

        host.StartGame();
        host.StepFixed();
        host.StepFixed();
        host.StepFixed();
        Assert.Contains(bob.Messages().OfType<SnapshotMessage>(), s => DecodeSnapshot(s).Tick == 3);

        bool closedEvent = false;
        host.Closed += () => closedEvent = true;
        host.Close();
        Assert.True(closedEvent);
        Assert.True(host.IsClosed);
        Assert.Contains(bob.Messages(), m => m is HostClosedMessage);
        Assert.False(bob.IsConnected);
        Assert.False(host.SubmitLocalCommand(new MoveCommand(1, 0, 1, 0, 0)));
        host.Close(); // повторно безопасно

        var late = new FakePeerLink(9);
        host.AddPeer(late);
        Assert.False(late.IsConnected);
    }

    [Fact]
    public void Roles_DefaultFreeAccessOff_SingleRemotePilot_AndFreeAccessBroadcast()
    {
        var host = new RoomHost(Seed, hostName: "Host");
        Assert.False(host.FreeAccess);
        FakePeerLink bob = JoinClient(host, 1, "Bob");
        FakePeerLink ann = JoinClient(host, 2, "Ann");
        var lobbies = new List<LobbyState>();
        host.LobbyChanged += state => lobbies.Add(state);

        // Клиент по умолчанию — Штурман: Move/Rotate отклоняются, SetTarget разрешён.
        host.StartGame();
        bob.DeliverMessage(new CommandMessage(EncodeCommand(new MoveCommand(2, 0, 1, 0, 0))));
        Assert.Equal("command_denied:role:Move", LastOf<ErrorMessage>(bob).Message);
        bob.DeliverMessage(new CommandMessage(EncodeCommand(new RotateCommand(2, 1, 1, 0, 0))));
        Assert.Equal("command_denied:role:Rotate", LastOf<ErrorMessage>(bob).Message);
        bob.DeliverMessage(new CommandMessage(EncodeCommand(new SetTargetCommand(2, 2, 1))));
        host.StepFixed();
        Assert.Equal(1, host.LatestSnapshot!.TargetBodyIndex);
        Assert.Equal(0.0, host.LatestSnapshot.Rotation.Length);

        // Включение свободного доступа рассылает lobby с freeAccess=true.
        int lobbiesBefore = lobbies.Count;
        host.SetFreeAccess(true);
        Assert.True(host.FreeAccess);
        Assert.True(lobbies.Count > lobbiesBefore);
        Assert.True(LastOf<LobbyMessage>(bob).FreeAccess);
        Assert.True(LastOf<LobbyMessage>(ann).FreeAccess);
        bob.DeliverMessage(new CommandMessage(EncodeCommand(new MoveCommand(2, 3, 0.5, 0, 0))));
        host.StepFixed();
        Assert.True(host.LatestSnapshot.Thrust.Length > 0.0);
        host.SetFreeAccess(false);
        Assert.False(LastOf<LobbyMessage>(bob).FreeAccess);
    }

    [Fact]
    public void Lobby_SingleRemotePilot_PromotingSecondDemotesFirst()
    {
        var host = new RoomHost(Seed, hostName: "Host");
        FakePeerLink bob = JoinClient(host, 1, "Bob");
        FakePeerLink ann = JoinClient(host, 2, "Ann");

        Assert.True(host.SetPlayerRole(2, NetRole.Pilot));
        Assert.Equal("pilot", host.Lobby.FindPlayer(2)!.Role);
        Assert.Equal("quartermaster", host.Lobby.FindPlayer(3)!.Role);

        // Клиент тоже может выбрать Пилота в лобби, но двоих удалённых Пилотов не бывает.
        ann.DeliverMessage(new RoleMessage("pilot"));
        Assert.Equal("pilot", host.Lobby.FindPlayer(3)!.Role);
        Assert.Equal("navigator", host.Lobby.FindPlayer(2)!.Role);
        Assert.Equal("pilot", LastOf<LobbyMessage>(bob).Players.Single(p => p.PlayerId == 3).Role);

        // Хост может вернуть Пилота другому слоту.
        Assert.True(host.SetPlayerRole(2, NetRole.Pilot));
        Assert.Equal("pilot", host.Lobby.FindPlayer(2)!.Role);
        Assert.NotEqual("pilot", host.Lobby.FindPlayer(3)!.Role);

        // После старта роли заперты.
        host.StartGame();
        Assert.False(host.SetPlayerRole(3, NetRole.Pilot));
        Assert.NotEqual("pilot", host.Lobby.FindPlayer(3)!.Role);
    }

    [Fact]
    public void Determinism_RoomHostRunMatchesGameServerRun()
    {
        const ulong worldSeed = 0x4E455432303236UL;
        const int runIndex = 0;
        StarSystemModel model = StarSystemModel.Create(GalaxyGenerator.GenerateGalaxy(worldSeed, 0), 0);
        IReadOnlyList<MissionOffer> offers = MissionGenerator.GenerateOffers(worldSeed, 0, 0, runIndex, 0, model);
        int offerIndex = offers[0].OfferIndex;

        var host = new RoomHost(
            worldSeed,
            runIndex,
            "Host",
            freeAccess: true,
            maxPlayers: 4,
            initialMissionOfferIndex: offerIndex);
        FakePeerLink bob = JoinClient(host, 1, "Bob");
        host.StartGame();
        Assert.NotNull(host.LatestSnapshot?.Mission);
        Assert.Equal(offerIndex, host.LatestSnapshot!.Mission!.Offer.OfferIndex);

        var server = new GameServer(worldSeed, runIndex: runIndex, initialMissionOfferIndex: offerIndex);
        LoopbackTransport.CreatePair(out LoopbackTransport c1, out LoopbackTransport s1);
        LoopbackTransport.CreatePair(out LoopbackTransport c2, out LoopbackTransport s2);
        var gc1 = new GameClient(c1);
        var gc2 = new GameClient(c2);
        server.AddConnection(1, s1);
        server.AddConnection(2, s2);

        int[] checkpoints = { 0, 5, 10, 20, 30, 45, 60, 120, 180 };
        var checkpointSet = new HashSet<int>(checkpoints);
        for (int tick = 0; tick < 180; tick++)
        {
            switch (tick)
            {
                case 0:
                    host.SubmitLocalCommand(new RotateCommand(1, 0, 1.0, 0.2, 0.0));
                    gc1.Send(new RotateCommand(1, 0, 1.0, 0.2, 0.0));
                    break;
                case 5:
                    // Клиент подменяет PlayerId на 1 — хост нормализует к 2.
                    bob.DeliverMessage(new CommandMessage(EncodeCommand(new MoveCommand(1, 0, 0.7, -0.1, 0.2))));
                    gc2.Send(new MoveCommand(2, 0, 0.7, -0.1, 0.2));
                    break;
                case 10:
                    host.SubmitLocalCommand(new MoveCommand(1, 1, 0.4, 0.0, 0.0));
                    gc1.Send(new MoveCommand(1, 1, 0.4, 0.0, 0.0));
                    break;
                case 20:
                    bob.DeliverMessage(new CommandMessage(EncodeCommand(new ChatCommand(99, 1, "экипаж"))));
                    gc2.Send(new ChatCommand(2, 1, "экипаж"));
                    break;
                case 30:
                    host.SubmitLocalCommand(new SetTargetCommand(1, 2, 1));
                    gc1.Send(new SetTargetCommand(1, 2, 1));
                    break;
                case 40:
                    bob.DeliverMessage(new CommandMessage(EncodeCommand(new SetSupercruiseCommand(5, 2, false))));
                    gc2.Send(new SetSupercruiseCommand(2, 2, false));
                    break;
                case 50:
                    host.SubmitLocalCommand(new AbandonRunCommand(1, 3));
                    gc1.Send(new AbandonRunCommand(1, 3));
                    break;
                case 60:
                    host.SubmitLocalCommand(new NextRunCommand(1, 4));
                    gc1.Send(new NextRunCommand(1, 4));
                    break;
                case 70:
                    host.SubmitLocalCommand(new MoveCommand(1, 5, 0.6, 0.1, 0.0));
                    gc1.Send(new MoveCommand(1, 5, 0.6, 0.1, 0.0));
                    break;
                case 90:
                    bob.DeliverMessage(new CommandMessage(EncodeCommand(new ChatCommand(2, 6, "после смены"))));
                    gc2.Send(new ChatCommand(2, 6, "после смены"));
                    break;
            }

            host.StepFixed();
            server.Step(RoomHost.FixedDeltaSeconds);
            SimulationSnapshot hostSnapshot = host.LatestSnapshot!;
            SimulationSnapshot serverSnapshot = server.CurrentSnapshot;

            if (checkpointSet.Contains(tick + 1))
            {
                Assert.Equal(serverSnapshot.Tick, hostSnapshot.Tick);
                Assert.Equal(MessageCodec.EncodePayload(serverSnapshot), MessageCodec.EncodePayload(hostSnapshot));
                Assert.Equal(SnapshotDigest.Compute(serverSnapshot), SnapshotDigest.Compute(hostSnapshot));
            }
        }

        Assert.Equal(180, host.LatestSnapshot!.Tick);
        Assert.Equal(SnapshotDigest.Compute(server.CurrentSnapshot), SnapshotDigest.Compute(host.LatestSnapshot));
        Assert.Equal(1, host.LatestSnapshot.Run.RunIndex);
    }

    private static FakePeerLink JoinClient(RoomHost host, int peerId, string name)
    {
        var link = new FakePeerLink(peerId);
        host.AddPeer(link);
        link.DeliverMessage(new HelloMessage(1, name, "ABC123"));
        return link;
    }

    private static string EncodeCommand(IGameCommand command) => CommandCodec.Encode(command);

    private static T FirstOf<T>(FakePeerLink link) where T : NetMessage
    {
        List<NetMessage> messages = link.Messages();
        for (int i = 0; i < messages.Count; i++)
        {
            if (messages[i] is T typed)
            {
                return typed;
            }
        }

        throw new Xunit.Sdk.XunitException($"В очереди peer нет сообщения {typeof(T).Name}.");
    }

    private static T LastOf<T>(FakePeerLink link) where T : NetMessage
    {
        List<NetMessage> messages = link.Messages();
        for (int i = messages.Count - 1; i >= 0; i--)
        {
            if (messages[i] is T typed)
            {
                return typed;
            }
        }

        throw new Xunit.Sdk.XunitException($"В очереди peer нет сообщения {typeof(T).Name}.");
    }

    private static SimulationSnapshot DecodeSnapshot(SnapshotMessage message)
    {
        SimulationSnapshot? snapshot = MessageCodec.DecodePayload<SimulationSnapshot>(message.Snapshot);
        Assert.NotNull(snapshot);
        return snapshot!;
    }

    private sealed class FakePeerLink : IPeerLink
    {
        private readonly object _sync = new();
        private readonly List<string> _sent = new();

        public FakePeerLink(int peerId)
        {
            PeerId = peerId;
        }

        public int PeerId { get; }

        public bool IsConnected { get; private set; } = true;

        public event Action<IPeerLink, string>? FrameReceived;

        public event Action<IPeerLink, string?>? Closed;

        public void SendFrame(string frameJson)
        {
            lock (_sync)
            {
                if (!IsConnected)
                {
                    throw new InvalidOperationException("Fake link closed.");
                }

                _sent.Add(frameJson);
            }
        }

        public void Close(string? reason = null)
        {
            if (!IsConnected)
            {
                return;
            }

            IsConnected = false;
            Closed?.Invoke(this, reason);
        }

        public void DeliverRaw(string json) => FrameReceived?.Invoke(this, json);

        public void DeliverMessage(NetMessage message) => DeliverRaw(NetMessageCodec.Encode(message));

        public List<NetMessage> Messages()
        {
            lock (_sync)
            {
                return _sent.Select(NetMessageCodec.Decode).ToList();
            }
        }
    }
}
