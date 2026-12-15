using System;
using System.Collections.Generic;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.Simulation;
using Newtonsoft.Json.Linq;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON DTO и кодека сообщений сетевого контракта.</summary>
public sealed class NetMessageCodecTests
{
    [Fact]
    public void Hello_Welcome_RoundTrip_WithExactCamelCaseProperties()
    {
        var hello = new HelloMessage(1, "Bob", "ABC123");
        string helloJson = NetMessageCodec.Encode(hello);
        var helloObj = JObject.Parse(helloJson);
        Assert.Equal("hello", (string?)helloObj["type"]);
        Assert.Equal(1, (int)helloObj["version"]!);
        Assert.Equal("Bob", (string?)helloObj["playerName"]);
        Assert.Equal("ABC123", (string?)helloObj["roomCode"]);
        Assert.Equal(4, helloObj.Count);

        var helloBack = Assert.IsType<HelloMessage>(NetMessageCodec.Decode(helloJson));
        Assert.Equal(1, helloBack.Version);
        Assert.Equal("Bob", helloBack.PlayerName);
        Assert.Equal("ABC123", helloBack.RoomCode);

        var welcome = new WelcomeMessage(2, 1, 123UL, 0, 4, "Host");
        string welcomeJson = NetMessageCodec.Encode(welcome);
        var welcomeObj = JObject.Parse(welcomeJson);
        Assert.Equal("welcome", (string?)welcomeObj["type"]);
        Assert.Equal(2, (int)welcomeObj["playerId"]!);
        Assert.Equal(1, (int)welcomeObj["slot"]!);
        Assert.Equal(123UL, (ulong)welcomeObj["worldSeed"]!);
        Assert.Equal(0, (int)welcomeObj["runIndex"]!);
        Assert.Equal(4, (int)welcomeObj["maxPlayers"]!);
        Assert.Equal("Host", (string?)welcomeObj["hostName"]);

        var welcomeBack = Assert.IsType<WelcomeMessage>(NetMessageCodec.Decode(welcomeJson));
        Assert.Equal(2, welcomeBack.PlayerId);
        Assert.Equal(1, welcomeBack.Slot);
        Assert.Equal(123UL, welcomeBack.WorldSeed);
        Assert.Equal(0, welcomeBack.RunIndex);
        Assert.Equal(4, welcomeBack.MaxPlayers);
        Assert.Equal("Host", welcomeBack.HostName);
    }

    [Fact]
    public void Lobby_RoundTrip_PreservesPlayersAndFields()
    {
        var lobby = new LobbyMessage(
            123UL,
            0,
            "lobby",
            new List<LobbyPlayerDto>
            {
                new() { PlayerId = 1, Slot = 0, Name = "Host", Role = "pilot", Ready = true, IsHost = true, PingMs = 0 },
                new() { PlayerId = 2, Slot = 1, Name = "Bob", Role = "navigator", Ready = false, IsHost = false, PingMs = 17 },
            },
            4);
        string json = NetMessageCodec.Encode(lobby);
        var obj = JObject.Parse(json);
        Assert.Equal("lobby", (string?)obj["type"]);
        Assert.Equal(123UL, (ulong)obj["worldSeed"]!);
        Assert.Equal(0, (int)obj["runIndex"]!);
        Assert.Equal("lobby", (string?)obj["status"]);
        Assert.Equal(4, (int)obj["maxPlayers"]!);
        var players = Assert.IsType<JArray>(obj["players"]);
        Assert.Equal(2, players.Count);
        Assert.Equal("pilot", (string?)players[0]!["role"]);
        Assert.True((bool)players[0]!["isHost"]!);
        Assert.Equal(17, (int)players[1]!["pingMs"]!);

        var back = Assert.IsType<LobbyMessage>(NetMessageCodec.Decode(json));
        Assert.Equal(123UL, back.WorldSeed);
        Assert.Equal("lobby", back.Status);
        Assert.Equal(4, back.MaxPlayers);
        Assert.Equal(2, back.Players.Count);
        Assert.Equal("Bob", back.Players[1].Name);
        Assert.Equal("navigator", back.Players[1].Role);
        Assert.False(back.Players[1].Ready);
        Assert.Equal(17, back.Players[1].PingMs);
    }

    [Fact]
    public void LobbyState_ConvertsBothWays_AndParsesStatus()
    {
        var message = new LobbyMessage(
            7UL,
            2,
            "playing",
            new List<LobbyPlayerDto>
            {
                new() { PlayerId = 1, Slot = 0, Name = "Host", Role = "pilot", Ready = true, IsHost = true },
                new() { PlayerId = 3, Slot = 2, Name = "Ann", Role = "quartermaster", Ready = true },
            },
            4);
        LobbyState state = LobbyState.FromMessage(message);
        Assert.Equal(RoomPhase.Playing, state.Status);
        Assert.True(state.IsPlaying);
        Assert.Equal(2, state.Players.Count);
        Assert.NotNull(state.FindPlayer(3));
        Assert.Equal("Ann", state.FindPlayer(3)!.Name);
        Assert.Null(state.FindPlayer(99));

        LobbyMessage back = state.ToMessage();
        Assert.Equal("playing", back.Status);
        Assert.Equal(2, back.Players.Count);
        Assert.Equal(RoomPhase.Lobby, LobbyState.ParseStatus("lobby"));
        Assert.Equal(RoomPhase.Playing, LobbyState.ParseStatus("PLAYING"));
        Assert.Equal("lobby", LobbyState.StatusToWire(RoomPhase.Lobby));
        Assert.Equal("playing", LobbyState.StatusToWire(RoomPhase.Playing));
    }

    [Fact]
    public void ControlMessages_RoundTrip()
    {
        var ready = Assert.IsType<ReadyMessage>(RoundTrip(new ReadyMessage(true)));
        Assert.True(ready.Ready);
        var role = Assert.IsType<RoleMessage>(RoundTrip(new RoleMessage("quartermaster")));
        Assert.Equal("quartermaster", role.Role);
        var command = Assert.IsType<CommandMessage>(RoundTrip(new CommandMessage("{\"type\":\"Move\"}")));
        Assert.Equal("{\"type\":\"Move\"}", command.Command);
        var snapshot = Assert.IsType<SnapshotMessage>(RoundTrip(new SnapshotMessage("{\"Tick\":0}")));
        Assert.Equal("{\"Tick\":0}", snapshot.Snapshot);
        var error = Assert.IsType<ErrorMessage>(RoundTrip(new ErrorMessage("command_denied:role:Move")));
        Assert.Equal("command_denied:role:Move", error.Message);
        var reject = Assert.IsType<RejectMessage>(RoundTrip(new RejectMessage("full")));
        Assert.Equal("full", reject.Reason);
        var ping = Assert.IsType<PingMessage>(RoundTrip(new PingMessage(123)));
        Assert.Equal(123, ping.T);
        var pong = Assert.IsType<PongMessage>(RoundTrip(new PongMessage(123)));
        Assert.Equal(123, pong.T);
        Assert.IsType<HostClosedMessage>(RoundTrip(new HostClosedMessage()));

        string hostClosedJson = NetMessageCodec.Encode(new HostClosedMessage());
        Assert.Equal("host_closed", (string?)JObject.Parse(hostClosedJson)["type"]);
        string pingJson = NetMessageCodec.Encode(new PingMessage(77));
        var pingObj = JObject.Parse(pingJson);
        Assert.Equal("ping", (string?)pingObj["type"]);
        Assert.Equal(77, (long)pingObj["t"]!);
    }

    [Fact]
    public void StartMessage_SerializesNullableOfferIndex()
    {
        string nullJson = NetMessageCodec.Encode(new StartMessage(123UL, 0, null));
        var obj = JObject.Parse(nullJson);
        Assert.Equal("start", (string?)obj["type"]);
        Assert.Equal(123UL, (ulong)obj["worldSeed"]!);
        Assert.Equal(0, (int)obj["runIndex"]!);
        Assert.True(obj.ContainsKey("initialMissionOfferIndex"));
        Assert.Equal(JTokenType.Null, obj["initialMissionOfferIndex"]!.Type);
        Assert.False(obj.ContainsKey("flightMode"));

        var backNull = Assert.IsType<StartMessage>(NetMessageCodec.Decode(nullJson));
        Assert.Null(backNull.InitialMissionOfferIndex);
        Assert.Equal(FlightMode.EliteAligned, backNull.FlightMode);

        var withOffer = Assert.IsType<StartMessage>(RoundTrip(new StartMessage(123UL, 1, 42)));
        Assert.Equal(42, withOffer.InitialMissionOfferIndex);
        Assert.Equal(1, withOffer.RunIndex);
    }

    [Fact]
    public void StartMessage_Newtonian_RoundTripsAsOptionalString()
    {
        string json = NetMessageCodec.Encode(new StartMessage(123UL, 1, 42, FlightMode.Newtonian));
        Assert.Equal("newtonian", (string?)JObject.Parse(json)["flightMode"]);
        var start = Assert.IsType<StartMessage>(NetMessageCodec.Decode(json));
        Assert.Equal(FlightMode.Newtonian, start.FlightMode);
        Assert.Equal(42, start.InitialMissionOfferIndex);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"future\"")]
    [InlineData("1")]
    [InlineData("{}")]
    public void StartMessage_UnknownMode_DefaultsToEliteAligned(string mode)
    {
        string json = $$"""{"type":"start","worldSeed":123,"runIndex":1,"flightMode":{{mode}}}""";
        var start = Assert.IsType<StartMessage>(NetMessageCodec.Decode(json));
        Assert.Equal(FlightMode.EliteAligned, start.FlightMode);
        Assert.Equal(123UL, start.WorldSeed);
        Assert.Equal(1, start.RunIndex);
    }

    [Fact]
    public void Chat_DistinguishesClientAndBroadcastShapes()
    {
        string clientJson = NetMessageCodec.Encode(new ChatClientMessage("Привет"));
        var client = Assert.IsType<ChatClientMessage>(NetMessageCodec.Decode(clientJson));
        Assert.Equal("Привет", client.Text);
        Assert.Equal("chat", (string?)JObject.Parse(clientJson)["type"]);

        string serverJson = NetMessageCodec.Encode(new ChatServerMessage(2, "Bob", "Привет"));
        var serverObj = JObject.Parse(serverJson);
        Assert.Equal("chat", (string?)serverObj["type"]);
        Assert.Equal(2, (int)serverObj["from"]!);
        Assert.Equal("Bob", (string?)serverObj["fromName"]);
        Assert.Equal("Привет", (string?)serverObj["text"]);
        var server = Assert.IsType<ChatServerMessage>(NetMessageCodec.Decode(serverJson));
        Assert.Equal(2, server.From);
        Assert.Equal("Bob", server.FromName);
        Assert.Equal("Привет", server.Text);
    }

    [Fact]
    public void RelayMessages_RoundTrip_WithExactPropertyNames()
    {
        var register = Assert.IsType<RelayRegisterMessage>(
            RoundTrip(new RelayRegisterMessage("ABC123", "secret")));
        Assert.Equal("ABC123", register.Room);
        Assert.Equal("secret", register.Token);
        string registerJson = NetMessageCodec.Encode(new RelayRegisterMessage("ABC123", "secret"));
        var registerObj = JObject.Parse(registerJson);
        Assert.Equal("relay_register", (string?)registerObj["type"]);
        Assert.Equal("ABC123", (string?)registerObj["room"]);
        Assert.Equal("secret", (string?)registerObj["token"]);

        var registered = Assert.IsType<RelayRegisteredMessage>(
            RoundTrip(new RelayRegisteredMessage("ABC123")));
        Assert.Equal("ABC123", registered.Room);

        var join = Assert.IsType<RelayJoinMessage>(RoundTrip(new RelayJoinMessage("ABC123", "Bob")));
        Assert.Equal("Bob", join.Name);

        var joined = Assert.IsType<RelayJoinedMessage>(RoundTrip(new RelayJoinedMessage(1, "ABC123")));
        Assert.Equal(1, joined.ConnId);
        Assert.Equal("ABC123", joined.Room);

        string peerJson = NetMessageCodec.Encode(new RelayPeerMessage(1, "joined", "Bob"));
        var peerObj = JObject.Parse(peerJson);
        Assert.Equal("relay_peer", (string?)peerObj["type"]);
        Assert.Equal(1, (int)peerObj["connId"]!);
        Assert.Equal("joined", (string?)peerObj["event"]);
        Assert.Equal("Bob", (string?)peerObj["name"]);
        var peer = Assert.IsType<RelayPeerMessage>(NetMessageCodec.Decode(peerJson));
        Assert.Equal(1, peer.ConnId);
        Assert.Equal("joined", peer.Event);
        Assert.Equal("Bob", peer.Name);

        var fromClient = Assert.IsType<RelayFromClientMessage>(
            RoundTrip(new RelayFromClientMessage(3, "{\"type\":\"ping\",\"t\":1}")));
        Assert.Equal(3, fromClient.ConnId);
        Assert.Equal("{\"type\":\"ping\",\"t\":1}", fromClient.Data);

        var toClient = Assert.IsType<RelayToClientMessage>(
            RoundTrip(new RelayToClientMessage(2, "{\"type\":\"pong\",\"t\":1}")));
        Assert.Equal(2, toClient.ConnId);
        Assert.Equal("{\"type\":\"pong\",\"t\":1}", toClient.Data);

        var relayError = Assert.IsType<RelayErrorMessage>(RoundTrip(new RelayErrorMessage("bad token")));
        Assert.Equal("bad token", relayError.Message);
    }

    [Fact]
    public void Decode_IsTolerantToUnknownFieldsAndCase()
    {
        string json = "{\"type\":\"PING\",\"T\":42,\"extra\":{\"nested\":[1,2,3]},\"unknown\":true}";
        var ping = Assert.IsType<PingMessage>(NetMessageCodec.Decode(json));
        Assert.Equal(42, ping.T);

        string hello = "{\"Type\":\"hello\",\"VERSION\":1,\"playername\":\"Bob\",\"roomCode\":\"ABC123\",\"x\":1}";
        var decoded = Assert.IsType<HelloMessage>(NetMessageCodec.Decode(hello));
        Assert.Equal(1, decoded.Version);
        Assert.Equal("Bob", decoded.PlayerName);
    }

    [Fact]
    public void Decode_RejectsMalformedOrUnknownMessages()
    {
        Assert.Throws<FormatException>(() => NetMessageCodec.Decode(string.Empty));
        Assert.Throws<FormatException>(() => NetMessageCodec.Decode("{ мусор"));
        Assert.Throws<FormatException>(() => NetMessageCodec.Decode("{}"));
        Assert.Throws<FormatException>(() => NetMessageCodec.Decode("{\"type\":\"unknown_kind\"}"));
        Assert.Throws<FormatException>(() => NetMessageCodec.Decode("{\"type\":\"ping\",\"t\":\"not-a-number\"}"));
        Assert.False(NetMessageCodec.TryDecode("{bad", out NetMessage? message));
        Assert.Null(message);
        Assert.True(NetMessageCodec.TryDecode("{\"type\":\"host_closed\"}", out NetMessage? ok));
        Assert.IsType<HostClosedMessage>(ok);
    }

    private static T RoundTrip<T>(T message) where T : NetMessage
    {
        string json = NetMessageCodec.Encode(message);
        NetMessage decoded = NetMessageCodec.Decode(json);
        return Assert.IsType<T>(decoded);
    }
}
