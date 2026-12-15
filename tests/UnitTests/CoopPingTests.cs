using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.Emotes;
using DarkSpace.Core.Input;
using DarkSpace.Core.Network;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.Simulation;
using Newtonsoft.Json.Linq;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты пинг-маркеров экипажа: каталог, правила, затухание, JSON-кодек и host-authoritative RoomHost.</summary>
public sealed class CoopPingTests
{
    [Fact]
    public void Catalog_HasSixRussianTypes_WithUniqueWireNames()
    {
        Assert.Equal(6, PingMarkerCatalog.Count);
        Assert.Equal(
            new[] { "here", "target", "danger", "help", "thanks", "ack" },
            PingMarkerCatalog.Items.Select(item => item.WireName).ToArray());
        Assert.Equal("Сюда", PingMarkerCatalog.Items[0].Title);
        Assert.Equal("Цель", PingMarkerCatalog.Items[1].Title);
        Assert.Equal("Опасность", PingMarkerCatalog.Items[2].Title);
        Assert.Equal("Нужна помощь", PingMarkerCatalog.Items[3].Title);
        Assert.Equal("Спасибо", PingMarkerCatalog.Items[4].Title);
        Assert.Equal("Есть", PingMarkerCatalog.Items[5].Title);
        Assert.All(PingMarkerCatalog.Items, item =>
        {
            Assert.False(string.IsNullOrWhiteSpace(item.ShortLabel));
            Assert.False(string.IsNullOrWhiteSpace(item.Description));
        });

        Assert.True(PingMarkerCatalog.TryParseWire(" HERE ", out PingMarkerKind here));
        Assert.Equal(PingMarkerKind.Here, here);
        Assert.True(PingMarkerCatalog.TryParseWire("Thanks", out PingMarkerKind thanks));
        Assert.Equal(PingMarkerKind.Thanks, thanks);
        Assert.False(PingMarkerCatalog.TryParseWire("dance", out _));
        Assert.False(PingMarkerCatalog.TryParseWire(null, out _));
        Assert.Equal("ack", PingMarkerCatalog.ToWire(PingMarkerKind.Ack));
        Assert.Equal(5, PingMarkerCatalog.IndexOf(PingMarkerKind.Ack));
        Assert.Equal(0, PingMarkerCatalog.NormalizeIndex(6));
        Assert.Equal(5, PingMarkerCatalog.NormalizeIndex(-1));
        Assert.Null(PingMarkerCatalog.Get(6));
    }

    [Fact]
    public void InputBindings_FlightPing_UseFreeKeyboardAndPadBindings()
    {
        Assert.Equal("flight_ping", InputAction.FlightPing.ToActionName());
        Assert.Contains(
            BindingTable.GetDeviceDefaults(InputDeviceKind.KeyboardMouse, InputAction.FlightPing),
            binding => binding.Device == BindingDevice.Keyboard && binding.Code == (int)KeyId.P && binding.IsPhysical);
        Assert.Contains(
            BindingTable.GetDeviceDefaults(InputDeviceKind.GamepadXbox, InputAction.FlightPing),
            binding => binding.Device == BindingDevice.JoyButton && binding.Code == (int)JoyButtonId.Guide);
        Assert.Null(BindingTable.FindConflict(InputAction.FlightPing, Binding.Key(KeyId.P)));
        Assert.Null(BindingTable.FindConflict(InputAction.FlightPing, Binding.Joy(JoyButtonId.Guide)));
        Assert.True(ContextResolver.IsActionAllowed(InputContext.Flight, InputAction.FlightPing));
        Assert.False(ContextResolver.IsActionAllowed(InputContext.StationRoam, InputAction.FlightPing));
        Assert.Equal("[P]", PromptFormatter.Prompt(InputAction.FlightPing, InputDeviceKind.KeyboardMouse));
        Assert.Equal("(Guide)", PromptFormatter.Prompt(InputAction.FlightPing, InputDeviceKind.GamepadXbox));
        Assert.Equal("пинг-маяк", PromptFormatter.ActionName(InputAction.FlightPing));
    }

    [Fact]
    public void WheelGeometry_SelectsSixSectorsAndIgnoresDeadzone()
    {
        Assert.Equal(0, EmoteWheelMath.SelectSlot(0f, -1f, PingMarkerCatalog.Count));
        Assert.Equal(1, EmoteWheelMath.SelectSlot(1f, -0.577f, PingMarkerCatalog.Count));
        Assert.Equal(2, EmoteWheelMath.SelectSlot(1f, 0f, PingMarkerCatalog.Count));
        Assert.Equal(3, EmoteWheelMath.SelectSlot(0f, 1f, PingMarkerCatalog.Count));
        Assert.Equal(4, EmoteWheelMath.SelectSlot(-1f, 0.577f, PingMarkerCatalog.Count));
        Assert.Equal(5, EmoteWheelMath.SelectSlot(-1f, 0f, PingMarkerCatalog.Count));
        Assert.Null(EmoteWheelMath.SelectSlot(0f, 0f, PingMarkerCatalog.Count));
        Assert.Null(EmoteWheelMath.SelectSlot(float.NaN, 1f, PingMarkerCatalog.Count));
    }

    [Fact]
    public void Rules_ValidatePositionTargetsAndCooldown()
    {
        Assert.True(PingMarkerRules.IsValidPosition(0.0, 0.0, 0.0));
        Assert.True(PingMarkerRules.IsValidPosition(1e6, -1e6, 5.0));
        Assert.False(PingMarkerRules.IsValidPosition(1e6 + 0.1, 0.0, 0.0));
        Assert.False(PingMarkerRules.IsValidPosition(double.NaN, 0.0, 0.0));
        Assert.False(PingMarkerRules.IsValidPosition(double.PositiveInfinity, 0.0, 0.0));

        Assert.Equal(WorldSimulation.StationTargetIndex, PingMarkerRules.NormalizeTargetIndex(-2));
        Assert.Equal(0, PingMarkerRules.NormalizeTargetIndex(0));
        Assert.Equal(PingMarkerRules.MaxBodyIndex, PingMarkerRules.NormalizeTargetIndex(PingMarkerRules.MaxBodyIndex));
        Assert.Equal(-1, PingMarkerRules.NormalizeTargetIndex(PingMarkerRules.MaxBodyIndex + 1));
        Assert.Equal(-1, PingMarkerRules.NormalizeTargetIndex(-3));

        Assert.True(PingMarkerRules.IsCooldownElapsed(double.NegativeInfinity, 0.0));
        Assert.False(PingMarkerRules.IsCooldownElapsed(0.0, 0.49));
        Assert.True(PingMarkerRules.IsCooldownElapsed(0.0, 0.5));
        Assert.True(PingMarkerRules.IsCooldownElapsed(0.5, 1.0));
        Assert.False(PingMarkerRules.IsCooldownElapsed(0.5, 0.75));
        Assert.False(PingMarkerRules.IsCooldownElapsed(0.0, double.NaN));
    }

    [Fact]
    public void Alpha_FadesInAndOut_WithHardBounds()
    {
        Assert.Equal(0.0, PingMarkerRules.ComputeAlpha(-0.1));
        Assert.Equal(0.0, PingMarkerRules.ComputeAlpha(0.0));
        Assert.InRange(PingMarkerRules.ComputeAlpha(0.075), 0.49, 0.51);
        Assert.InRange(
            PingMarkerRules.ComputeAlpha(PingMarkerRules.FadeInSeconds),
            1.0 - 1e-9,
            1.0);
        Assert.InRange(
            PingMarkerRules.ComputeAlpha(PingMarkerRules.LifetimeSeconds - PingMarkerRules.FadeOutSeconds),
            1.0 - 1e-9,
            1.0);
        Assert.InRange(
            PingMarkerRules.ComputeAlpha(PingMarkerRules.LifetimeSeconds - (PingMarkerRules.FadeOutSeconds * 0.5)),
            0.49,
            0.51);
        Assert.Equal(0.0, PingMarkerRules.ComputeAlpha(PingMarkerRules.LifetimeSeconds));
        Assert.Equal(0.0, PingMarkerRules.ComputeAlpha(double.NaN));
    }

    [Fact]
    public void Board_ReplacesSamePlayerAndExpiresAfterLifetime()
    {
        var board = new PingMarkerBoard();
        Assert.True(board.Add(Message(2, "here", 1, 2, 3), nowSeconds: 10.0));
        Assert.Equal(1, board.Count);
        Assert.Equal(0.0, board.Markers[0].Alpha(10.0));
        Assert.InRange(board.Markers[0].Alpha(10.2), 0.9, 1.0);

        // Новый пинг того же игрока заменяет старый маркер, а не копится.
        Assert.True(board.Add(Message(2, "danger", 4, 5, 6), nowSeconds: 11.0));
        Assert.Single(board.Markers);
        Assert.Equal(PingMarkerKind.Danger, board.Markers[0].Kind);

        Assert.True(board.Add(Message(3, "ack", 0, 0, 0), nowSeconds: 11.0));
        Assert.Equal(2, board.Count);

        Assert.False(board.Tick(15.999));
        Assert.Equal(2, board.Count);
        Assert.True(board.Tick(16.0));
        Assert.Empty(board.Markers);
        Assert.False(board.Tick(16.0));
    }

    [Fact]
    public void Board_RejectsUnknownKindInvalidPositionAndCapsMarkers()
    {
        var board = new PingMarkerBoard();
        Assert.False(board.Add(Message(2, "dance", 0, 0, 0), 0.0));
        Assert.False(board.Add(Message(2, "here", double.NaN, 0, 0), 0.0));
        Assert.False(board.Add(Message(0, "here", 0, 0, 0), 0.0));
        Assert.False(board.Add(Message(2, "here", 0, 0, 0), double.NaN));

        for (int playerId = 1; playerId <= PingMarkerBoard.MaxMarkers + 1; playerId++)
        {
            Assert.True(board.Add(Message(playerId, "here", playerId, 0, 0), playerId));
        }

        Assert.Equal(PingMarkerBoard.MaxMarkers, board.Count);
        Assert.DoesNotContain(board.Markers, marker => marker.Message.PlayerId == 1);
        Assert.True(board.RemovePlayer(2));
        Assert.DoesNotContain(board.Markers, marker => marker.Message.PlayerId == 2);
        board.Clear();
        Assert.Empty(board.Markers);
    }

    [Fact]
    public void Codec_PingMarkerClientAndBroadcast_RoundTripWithExactCamelCase()
    {
        var client = new PingMarkerClientMessage("target", 1.25, -2.5, 3.75, -2, 12.5, 77);
        string clientJson = NetMessageCodec.Encode(client);
        var clientObj = JObject.Parse(clientJson);
        Assert.Equal("ping_marker", (string?)clientObj["type"]);
        Assert.Equal("target", (string?)clientObj["kind"]);
        Assert.Equal(1.25, (double)clientObj["x"]!);
        Assert.Equal(-2.5, (double)clientObj["y"]!);
        Assert.Equal(3.75, (double)clientObj["z"]!);
        Assert.Equal(-2, (int)clientObj["targetBodyIndex"]!);
        Assert.Equal(12.5, (double)clientObj["simTime"]!);
        Assert.Equal(77, (long)clientObj["id"]!);
        Assert.False(clientObj.ContainsKey("playerId"));

        var clientBack = Assert.IsType<PingMarkerClientMessage>(NetMessageCodec.Decode(clientJson));
        Assert.Equal("target", clientBack.Kind);
        Assert.Equal(1.25, clientBack.X);
        Assert.Equal(-2.5, clientBack.Y);
        Assert.Equal(3.75, clientBack.Z);
        Assert.Equal(-2, clientBack.TargetBodyIndex);
        Assert.Equal(12.5, clientBack.SimTime);
        Assert.Equal(77, clientBack.Id);

        var server = new PingMarkerMessage(2, 1, "Bob", "help", 4.5, -5.5, 6.5, -2, 42.25, 88);
        string serverJson = NetMessageCodec.Encode(server);
        var serverObj = JObject.Parse(serverJson);
        Assert.Equal("ping_marker", (string?)serverObj["type"]);
        Assert.Equal(2, (int)serverObj["playerId"]!);
        Assert.Equal(1, (int)serverObj["slot"]!);
        Assert.Equal("Bob", (string?)serverObj["playerName"]);
        Assert.Equal("help", (string?)serverObj["kind"]);
        Assert.Equal(42.25, (double)serverObj["simTime"]!);
        Assert.Equal(88, (long)serverObj["id"]!);

        var serverBack = Assert.IsType<PingMarkerMessage>(NetMessageCodec.Decode(serverJson));
        Assert.Equal(2, serverBack.PlayerId);
        Assert.Equal(1, serverBack.Slot);
        Assert.Equal("Bob", serverBack.PlayerName);
        Assert.Equal("help", serverBack.Kind);
        Assert.Equal(-2, serverBack.TargetBodyIndex);
        Assert.Equal(88, serverBack.Id);
    }

    [Fact]
    public void Codec_PingMarkerDefaultsAndUnknownFields_AreTolerant()
    {
        var empty = Assert.IsType<PingMarkerClientMessage>(NetMessageCodec.Decode("{\"type\":\"ping_marker\"}"));
        Assert.Equal(string.Empty, empty.Kind);
        Assert.Equal(-1, empty.TargetBodyIndex);
        Assert.Equal(0.0, empty.SimTime);
        Assert.Equal(0, empty.Id);

        string tolerant = "{\"type\":\"PING_MARKER\",\"kind\":\"future\",\"x\":1,\"y\":2,\"z\":3,"
            + "\"targetBodyIndex\":4,\"simTime\":5,\"id\":6,\"extra\":{\"nested\":[1,2]}}";
        var client = Assert.IsType<PingMarkerClientMessage>(NetMessageCodec.Decode(tolerant));
        Assert.Equal("future", client.Kind);
        Assert.Equal(4, client.TargetBodyIndex);
        Assert.False(PingMarkerCatalog.TryParseWire(client.Kind, out _));

        string broadcastWithUnknownFields = "{\"type\":\"ping_marker\",\"playerId\":3,\"slot\":2,"
            + "\"playerName\":\"Ann\",\"kind\":\"ack\",\"x\":0,\"y\":0,\"z\":0,"
            + "\"targetBodyIndex\":-1,\"simTime\":1,\"id\":2,\"newField\":true}";
        var broadcast = Assert.IsType<PingMarkerMessage>(NetMessageCodec.Decode(broadcastWithUnknownFields));
        Assert.Equal(3, broadcast.PlayerId);
        Assert.Equal("Ann", broadcast.PlayerName);
        Assert.Equal("ack", broadcast.Kind);

        // Старый RTT-пинг не перепутан с ping_marker.
        Assert.IsType<PingMessage>(NetMessageCodec.Decode("{\"type\":\"ping\",\"t\":5}"));
    }

    [Fact]
    public void Host_PingMarker_RequiresPlayingAndBroadcastsAuthoritativeFields()
    {
        var host = new RoomHost(123UL, hostName: "Host");
        PingFakeLink bob = Join(host, 1, "Bob");
        PingFakeLink ann = Join(host, 2, "Ann");

        var broadcasts = new List<PingMarkerMessage>();
        host.PingMarkerBroadcast += marker => broadcasts.Add(marker);

        bob.Deliver(new PingMarkerClientMessage("here", 1, 2, 3, 0, 0, 11));
        Assert.Equal("not_started", LastError(bob));
        Assert.Empty(broadcasts);
        Assert.DoesNotContain(bob.Messages(), message => message is PingMarkerMessage);

        Assert.True(host.StartGame());
        host.StepFixed();
        host.StepFixed();
        host.StepFixed();
        double hostSimTime = host.LatestSnapshot!.SimTime;
        Assert.Equal(0.05, hostSimTime, 6);
        string snapshotBefore = MessageCodec.EncodePayload(host.LatestSnapshot!);
        string digestBefore = SnapshotDigest.Compute(host.LatestSnapshot!);

        bob.Deliver(new PingMarkerClientMessage("target", 1.5, -2.5, 3.5, -2, 999.0, 77));

        var sentToBob = Assert.Single(bob.Messages().OfType<PingMarkerMessage>());
        var sentToAnn = Assert.Single(ann.Messages().OfType<PingMarkerMessage>());
        Assert.Equal(2, sentToBob.PlayerId);
        Assert.Equal(1, sentToBob.Slot);
        Assert.Equal("Bob", sentToBob.PlayerName);
        Assert.Equal("target", sentToBob.Kind);
        Assert.Equal(1.5, sentToBob.X);
        Assert.Equal(-2.5, sentToBob.Y);
        Assert.Equal(3.5, sentToBob.Z);
        Assert.Equal(-2, sentToBob.TargetBodyIndex);
        Assert.Equal(hostSimTime, sentToBob.SimTime, 6);
        Assert.Equal(77, sentToBob.Id);
        Assert.Equal(sentToBob.PlayerId, sentToAnn.PlayerId);
        Assert.Equal(sentToBob.Kind, sentToAnn.Kind);

        var broadcast = Assert.Single(broadcasts);
        Assert.Equal(2, broadcast.PlayerId);
        Assert.Equal("Bob", broadcast.PlayerName);

        // Сетевой пинг не меняет снимок/тик и не входит в золотой хеш.
        Assert.Equal(snapshotBefore, MessageCodec.EncodePayload(host.LatestSnapshot!));
        Assert.Equal(digestBefore, SnapshotDigest.Compute(host.LatestSnapshot!));
        Assert.Equal(3, host.LatestSnapshot!.Tick);
    }

    [Fact]
    public void Host_PingMarker_RejectsUnknownKindBadPositionAndNormalizesTarget()
    {
        var host = new RoomHost(123UL);
        PingFakeLink bob = Join(host, 1, "Bob");
        host.StartGame();

        bob.Deliver(new PingMarkerClientMessage("dance", 0, 0, 0, 0, 0, 1));
        Assert.Equal("ping_invalid", LastError(bob));

        bob.Deliver(new PingMarkerClientMessage("here", 1e9, 0, 0, 0, 0, 2));
        Assert.Equal("ping_invalid", LastError(bob));

        bob.Deliver(new PingMarkerClientMessage("target", 0, 0, 0, 99999, 0, 3));
        PingMarkerMessage marker = Assert.Single(bob.Messages().OfType<PingMarkerMessage>());
        Assert.Equal("target", marker.Kind);
        Assert.Equal(-1, marker.TargetBodyIndex);

        for (int i = 0; i < 30; i++)
        {
            host.StepFixed();
        }

        bob.Deliver(new PingMarkerClientMessage("target", 0, 0, 0, WorldSimulation.StationTargetIndex, 0, 4));
        PingMarkerMessage stationMarker = bob.Messages().OfType<PingMarkerMessage>().Last();
        Assert.Equal(WorldSimulation.StationTargetIndex, stationMarker.TargetBodyIndex);
        Assert.Equal(4, stationMarker.Id);
    }

    [Fact]
    public void Host_PingMarker_ThrottlesPerPlayerAtHalfASecond()
    {
        var host = new RoomHost(123UL, hostName: "Host");
        PingFakeLink bob = Join(host, 1, "Bob");
        PingFakeLink ann = Join(host, 2, "Ann");
        host.StartGame();

        bob.Deliver(new PingMarkerClientMessage("here", 0, 0, 0, -1, 0, 1));
        Assert.Single(bob.Messages().OfType<PingMarkerMessage>(), marker => marker.PlayerId == 2);

        bob.Deliver(new PingMarkerClientMessage("here", 0, 0, 0, -1, 0, 2));
        Assert.Equal("ping_throttled", LastError(bob));
        Assert.Single(bob.Messages().OfType<PingMarkerMessage>(), marker => marker.PlayerId == 2);

        // Второй игрок имеет собственный кулдаун.
        ann.Deliver(new PingMarkerClientMessage("danger", 0, 0, 0, -1, 0, 3));
        Assert.Single(ann.Messages().OfType<PingMarkerMessage>(), marker => marker.PlayerId == 3);

        for (int i = 0; i < 29; i++)
        {
            host.StepFixed();
        }

        bob.Deliver(new PingMarkerClientMessage("here", 0, 0, 0, -1, 0, 4));
        Assert.Equal("ping_throttled", LastError(bob));
        Assert.Single(bob.Messages().OfType<PingMarkerMessage>(), marker => marker.PlayerId == 2);

        host.StepFixed();
        bob.Deliver(new PingMarkerClientMessage("here", 0, 0, 0, -1, 0, 5));
        Assert.Equal(2, bob.Messages().OfType<PingMarkerMessage>().Count(marker => marker.PlayerId == 2));
    }

    [Fact]
    public void Host_OwnPing_ThrottlesAndBroadcastsAsHostPlayer()
    {
        var host = new RoomHost(123UL, hostName: "Host");
        PingFakeLink bob = Join(host, 1, "Bob");
        var broadcasts = new List<PingMarkerMessage>();
        host.PingMarkerBroadcast += marker => broadcasts.Add(marker);

        Assert.False(host.SendHostPingMarker(PingMarkerKind.Here, new Vector3D(0, 0, 0)));
        Assert.True(host.StartGame());
        Assert.True(host.SendHostPingMarker(PingMarkerKind.Thanks, new Vector3D(1, 2, 3), -1, 5));
        Assert.False(host.SendHostPingMarker(PingMarkerKind.Thanks, new Vector3D(1, 2, 3)));
        Assert.False(host.SendHostPingMarker(PingMarkerKind.Here, new Vector3D(double.NaN, 0, 0)));

        PingMarkerMessage marker = Assert.Single(bob.Messages().OfType<PingMarkerMessage>());
        Assert.Equal(1, marker.PlayerId);
        Assert.Equal(0, marker.Slot);
        Assert.Equal("Host", marker.PlayerName);
        Assert.Equal("thanks", marker.Kind);
        Assert.Equal(5, marker.Id);
        Assert.Single(broadcasts);

        for (int i = 0; i < 30; i++)
        {
            host.StepFixed();
        }

        Assert.True(host.SendHostPingMarker(PingMarkerKind.Ack, new Vector3D(0, 0, 0), -1, 6));
    }

    private static PingMarkerMessage Message(int playerId, string kind, double x, double y, double z) =>
        new(playerId, playerId - 1, "P" + playerId, kind, x, y, z, -1, 0.0, playerId);

    private static PingFakeLink Join(RoomHost host, int peerId, string name)
    {
        var link = new PingFakeLink(peerId);
        host.AddPeer(link);
        link.Deliver(new HelloMessage(1, name, "ABC123"));
        return link;
    }

    private static string LastError(PingFakeLink link) =>
        link.Messages().OfType<ErrorMessage>().LastOrDefault()?.Message ?? string.Empty;

    private sealed class PingFakeLink : IPeerLink
    {
        private readonly List<string> _sent = new();

        public PingFakeLink(int peerId)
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
