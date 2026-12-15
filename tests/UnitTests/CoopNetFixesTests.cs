using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DarkSpace.Core.Network.Net;
using Newtonsoft.Json.Linq;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты исправлений кооп-сети: нормализация кода комнаты (раскладка ЙЦУКЕН), присутствие
/// игроков в хабе (<c>hub_presence</c>) и совместимость со старым хостом.
/// </summary>
public sealed class CoopNetFixesTests
{
    [Theory]
    [InlineData("FECXJ7", "FECXJ7")]
    [InlineData("  fecx-j7  ", "FECXJ7")]
    [InlineData("K7M2Q9", "K7M2Q9")]
    [InlineData("л7ь2-й9", "K7M2Q9")]
    public void RoomCode_NormalizesFormatAndLetterCase(string raw, string expected)
    {
        Assert.Equal(expected, NetRoomCode.Normalize(raw));
        Assert.Equal(expected, NetRoomCode.Normalize(NetRoomCode.Normalize(raw)));
        Assert.True(NetRoomCode.IsValid(expected));
    }

    [Fact]
    public void RoomCode_MapsRussianKeyboardLayoutToQwerty()
    {
        // FECXJ7, набранный в русской раскладке (те же физические клавиши).
        Assert.Equal("FECXJ7", NetRoomCode.Normalize("АУСЧО7"));
        // Весь алфавит кодов, набранный в ЙЦУКЕН: каждая буква возвращается в латиницу.
        const string qwerty = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        foreach (char letter in qwerty)
        {
            if (letter is >= '2' and <= '9')
            {
                Assert.Equal(letter, NetRoomCode.Normalize(letter.ToString())[0]);
                continue;
            }

            char cyrillic = QwertyToCyrillic(letter);
            string normalized = NetRoomCode.Normalize(cyrillic.ToString());
            Assert.Equal(letter.ToString(), normalized);
        }

        Assert.False(NetRoomCode.IsValid("ABC123"));
        Assert.False(NetRoomCode.IsValid("ABC12"));
        Assert.False(NetRoomCode.IsValid(null));
        Assert.False(NetRoomCode.IsValid("K7M2O9"));
        Assert.Equal(string.Empty, NetRoomCode.Normalize(" \t\n "));
    }

    [Fact]
    public void LobbyMessage_FreeAccessDefaultsFalseAndRoundTrips()
    {
        var message = new LobbyMessage(1UL, 0, "lobby", new List<LobbyPlayerDto>(), 4);
        Assert.False(message.FreeAccess);
        var decodedDefault = Assert.IsType<LobbyMessage>(NetMessageCodec.Decode(NetMessageCodec.Encode(message)));
        Assert.False(decodedDefault.FreeAccess);

        var withFree = new LobbyMessage(1UL, 0, "playing", new List<LobbyPlayerDto>(), 4, freeAccess: true);
        string json = NetMessageCodec.Encode(withFree);
        Assert.True((bool)JObject.Parse(json)["freeAccess"]!);
        Assert.True(Assert.IsType<LobbyMessage>(NetMessageCodec.Decode(json)).FreeAccess);

        // Старый хост не присылал freeAccess — новый клиент трактует это как выключенный доступ.
        var legacy = Assert.IsType<LobbyMessage>(
            NetMessageCodec.Decode("{\"type\":\"lobby\",\"worldSeed\":1,\"runIndex\":0,\"status\":\"lobby\",\"players\":[],\"maxPlayers\":4}"));
        Assert.False(legacy.FreeAccess);
        LobbyState state = LobbyState.FromMessage(legacy);
        Assert.False(state.FreeAccess);
        Assert.False(state.ToMessage().FreeAccess);
    }

    [Fact]
    public void HubPresenceCodec_RoundTripsClientAndBroadcastShapes()
    {
        var client = new HubPresenceClientMessage(1.5, -2.5, 3.25, 0.75, "emote:wave", 7, left: false);
        string clientJson = NetMessageCodec.Encode(client);
        var clientObj = JObject.Parse(clientJson);
        Assert.Equal("hub_presence", (string?)clientObj["type"]);
        Assert.Equal(1.5, (double)clientObj["x"]!);
        Assert.Equal(-2.5, (double)clientObj["y"]!);
        Assert.Equal(3.25, (double)clientObj["z"]!);
        Assert.Equal(0.75, (double)clientObj["yaw"]!);
        Assert.Equal("emote:wave", (string?)clientObj["anim"]);
        Assert.Equal(7, (long)clientObj["id"]!);
        Assert.False((bool)clientObj["left"]!);
        Assert.False(clientObj.ContainsKey("playerId"));
        Assert.False(clientObj.ContainsKey("name"));
        Assert.False(clientObj.ContainsKey("slot"));
        var clientBack = Assert.IsType<HubPresenceClientMessage>(NetMessageCodec.Decode(clientJson));
        Assert.Equal(1.5, clientBack.X);
        Assert.Equal(-2.5, clientBack.Y);
        Assert.Equal(3.25, clientBack.Z);
        Assert.Equal(0.75, clientBack.Yaw);
        Assert.Equal("emote:wave", clientBack.Anim);
        Assert.Equal(7, clientBack.Id);

        var broadcast = new HubPresenceMessage(2, 1, "Bob", 10.0, 20.0, -30.0, -1.0, "walk", 8, left: false);
        string broadcastJson = NetMessageCodec.Encode(broadcast);
        var broadcastObj = JObject.Parse(broadcastJson);
        Assert.Equal("hub_presence", (string?)broadcastObj["type"]);
        Assert.Equal(2, (int)broadcastObj["playerId"]!);
        Assert.Equal(1, (int)broadcastObj["slot"]!);
        Assert.Equal("Bob", (string?)broadcastObj["name"]);
        Assert.Equal(10.0, (double)broadcastObj["x"]!);
        Assert.Equal("walk", (string?)broadcastObj["anim"]);
        var broadcastBack = Assert.IsType<HubPresenceMessage>(NetMessageCodec.Decode(broadcastJson));
        Assert.Equal(2, broadcastBack.PlayerId);
        Assert.Equal(1, broadcastBack.Slot);
        Assert.Equal("Bob", broadcastBack.Name);
        Assert.Equal(8, broadcastBack.Id);
        Assert.False(broadcastBack.Left);

        var left = new HubPresenceMessage(2, 1, "Bob", 0, 0, 0, 0, string.Empty, 9, left: true);
        string leftJson = NetMessageCodec.Encode(left);
        var leftObj = JObject.Parse(leftJson);
        Assert.True((bool)leftObj["left"]!);
        Assert.True(Assert.IsType<HubPresenceMessage>(NetMessageCodec.Decode(leftJson)).Left);

        var tolerant = Assert.IsType<HubPresenceClientMessage>(
            NetMessageCodec.Decode("{\"type\":\"HUB_PRESENCE\",\"x\":1,\"extra\":[1,2]}"));
        Assert.Equal(1.0, tolerant.X);
        Assert.Equal(0.0, tolerant.Yaw);
        Assert.Equal(string.Empty, tolerant.Anim);
        Assert.False(tolerant.Left);
    }

    [Fact]
    public void HubPresenceRules_ValidateClampYawAnimAndThrottle()
    {
        Assert.True(HubPresenceRules.AreFinite(1, 2, 3, 4));
        Assert.False(HubPresenceRules.AreFinite(double.NaN, 2, 3, 4));
        Assert.False(HubPresenceRules.AreFinite(1, double.PositiveInfinity, 3, 4));

        Assert.Equal(50.0, HubPresenceRules.ClampCoordinate(1000.0));
        Assert.Equal(-50.0, HubPresenceRules.ClampCoordinate(-1000.0));
        Assert.Equal(12.5, HubPresenceRules.ClampCoordinate(12.5));
        Assert.Equal(0.0, HubPresenceRules.ClampCoordinate(double.NaN));

        Assert.Equal(0.0, HubPresenceRules.NormalizeYaw(0.0));
        Assert.Equal(Math.PI, HubPresenceRules.NormalizeYaw(3.0 * Math.PI), 6);
        Assert.Equal(Math.PI, HubPresenceRules.NormalizeYaw(-Math.PI), 6);
        Assert.InRange(HubPresenceRules.NormalizeYaw(10.0), -Math.PI, Math.PI);
        Assert.Equal(0.0, HubPresenceRules.NormalizeYaw(double.NaN));

        Assert.Equal(string.Empty, HubPresenceRules.NormalizeAnim(null));
        Assert.Equal(string.Empty, HubPresenceRules.NormalizeAnim("   "));
        Assert.Equal("walk", HubPresenceRules.NormalizeAnim(" WALK "));
        Assert.Equal("emote:wave", HubPresenceRules.NormalizeAnim("emote:wave"));
        Assert.Equal(HubPresenceRules.DefaultAnim, HubPresenceRules.NormalizeAnim("dance"));
        Assert.Equal(HubPresenceRules.DefaultAnim, HubPresenceRules.NormalizeAnim(new string('x', 100)));

        Assert.True(HubPresenceRules.IsThrottleElapsed(double.NegativeInfinity, 0.0));
        Assert.False(HubPresenceRules.IsThrottleElapsed(0.0, 0.099));
        Assert.True(HubPresenceRules.IsThrottleElapsed(0.0, 0.1));
        Assert.True(HubPresenceRules.IsThrottleElapsed(0.1, 0.2));
        Assert.False(HubPresenceRules.IsThrottleElapsed(0.0, double.NaN));
    }

    [Fact]
    public void Host_HubPresence_RequiresPlayingValidatesClampsAndBroadcastsAuthoritativeFields()
    {
        var host = new FakeHubHost(123UL, hostName: "Host");
        Peer bob = host.Join(1, "Bob");
        Peer ann = host.Join(2, "Ann");
        var broadcasts = new List<HubPresenceMessage>();
        host.Room.HubPresenceBroadcast += message => broadcasts.Add(message);

        bob.Deliver(new HubPresenceClientMessage(1, 2, 3, 0, "idle", 1));
        Assert.Equal("not_started", LastError(bob));
        Assert.Empty(broadcasts);

        Assert.True(host.Room.StartGame());
        host.Room.StepFixed();

        bob.Deliver(new HubPresenceClientMessage(100.0, -200.0, 25.0, 10.0, " EMOTE:WAVE ", 7));
        HubPresenceMessage toBob = Assert.Single(bob.Messages().OfType<HubPresenceMessage>());
        HubPresenceMessage toAnn = Assert.Single(ann.Messages().OfType<HubPresenceMessage>());
        Assert.Equal(2, toBob.PlayerId);
        Assert.Equal(1, toBob.Slot);
        Assert.Equal("Bob", toBob.Name);
        Assert.Equal(50.0, toBob.X);
        Assert.Equal(-50.0, toBob.Y);
        Assert.Equal(25.0, toBob.Z);
        Assert.Equal(HubPresenceRules.NormalizeYaw(10.0), toBob.Yaw, 6);
        Assert.Equal("emote:wave", toBob.Anim);
        Assert.Equal(7, toBob.Id);
        Assert.False(toBob.Left);
        Assert.Equal(2, toAnn.PlayerId);
        Assert.Equal("Bob", toAnn.Name);
        Assert.Single(broadcasts);
        Assert.Equal(2, broadcasts[0].PlayerId);

        // Троттлинг 10 Гц на игрока: второе обновление в том же тике молча отбрасывается.
        bob.Deliver(new HubPresenceClientMessage(1, 1, 1, 0, "walk", 8));
        Assert.Single(bob.Messages().OfType<HubPresenceMessage>());
        Assert.Single(broadcasts);

        // Второй игрок имеет собственный троттлинг.
        ann.Deliver(new HubPresenceClientMessage(2, 2, 2, 0.5, "unknown-anim", 0));
        HubPresenceMessage annPresence = ann.Messages().OfType<HubPresenceMessage>().Last(m => m.PlayerId == 3);
        Assert.Equal(3, annPresence.PlayerId);
        Assert.Equal(2, annPresence.Slot);
        Assert.Equal("Ann", annPresence.Name);
        Assert.Equal(HubPresenceRules.DefaultAnim, annPresence.Anim);
        Assert.True(annPresence.Id > 0);

        // Через 0.1 с модельного времени (6 тиков 60 Гц) обновление снова принимается.
        for (int i = 0; i < 6; i++)
        {
            host.Room.StepFixed();
        }

        bob.Deliver(new HubPresenceClientMessage(3, 4, 5, 0, string.Empty, 9));
        Assert.Equal(2, bob.Messages().OfType<HubPresenceMessage>().Count(message => message.PlayerId == 2));

        bob.Deliver(new HubPresenceClientMessage(double.NaN, 0, 0, 0, "idle", 10));
        Assert.Equal("hub_presence_invalid", LastError(bob));
    }

    [Fact]
    public void Host_HubPresence_LeaveAndDisconnectRemovePresence()
    {
        var host = new FakeHubHost(321UL, hostName: "Host");
        Peer bob = host.Join(1, "Bob");
        Peer ann = host.Join(2, "Ann");
        Assert.True(host.Room.StartGame());
        host.Room.StepFixed();

        bob.Deliver(new HubPresenceClientMessage(1, 2, 3, 0, "idle", 1));
        ann.Deliver(new HubPresenceClientMessage(4, 5, 6, 0, "walk", 2));
        Assert.Single(bob.Messages().OfType<HubPresenceMessage>(), m => m.PlayerId == 3);
        Assert.Single(ann.Messages().OfType<HubPresenceMessage>(), m => m.PlayerId == 2);

        // Явный выход из хаба: left=true и очистка троттлинга (следующее присутствие сразу принимается).
        bob.Deliver(new HubPresenceClientMessage(0, 0, 0, 0, string.Empty, 11, left: true));
        HubPresenceMessage left = ann.Messages().OfType<HubPresenceMessage>().Last(m => m.PlayerId == 2);
        Assert.True(left.Left);
        Assert.Equal("Bob", left.Name);
        Assert.Equal(1, left.Slot);
        Assert.Equal(11, left.Id);

        bob.Deliver(new HubPresenceClientMessage(7, 8, 9, 0, "walk", 12));
        HubPresenceMessage again = ann.Messages().OfType<HubPresenceMessage>().Last(m => m.PlayerId == 2);
        Assert.False(again.Left);
        Assert.Equal(7.0, again.X);

        // Дисконнект игрока, который был в хабе: оставшийся клиент получает left=true.
        ann.Close("network_lost");
        HubPresenceMessage disconnectLeft = bob.Messages().OfType<HubPresenceMessage>().Last(m => m.PlayerId == 3);
        Assert.True(disconnectLeft.Left);
        Assert.Equal("Ann", disconnectLeft.Name);
    }

    [Fact]
    public void Host_OwnHubPresence_ThrottlesBroadcastsAndLeaves()
    {
        var host = new FakeHubHost(123UL, hostName: "Host");
        Peer bob = host.Join(1, "Bob");
        Assert.False(host.Room.SendHostHubPresence(1, 2, 3, 0, "idle"));

        Assert.True(host.Room.StartGame());
        host.Room.StepFixed();
        Assert.True(host.Room.SendHostHubPresence(60, -60, 5, 0, "emote:nod", 5));
        HubPresenceMessage presence = Assert.Single(bob.Messages().OfType<HubPresenceMessage>());
        Assert.Equal(1, presence.PlayerId);
        Assert.Equal(0, presence.Slot);
        Assert.Equal("Host", presence.Name);
        Assert.Equal(50.0, presence.X);
        Assert.Equal(-50.0, presence.Y);
        Assert.Equal("emote:nod", presence.Anim);
        Assert.Equal(5, presence.Id);

        Assert.False(host.Room.SendHostHubPresence(1, 1, 1, 0, "walk"));
        for (int i = 0; i < 6; i++)
        {
            host.Room.StepFixed();
        }

        Assert.True(host.Room.SendHostHubPresence(1, 1, 1, 0, "walk", 6));
        Assert.Equal(2, bob.Messages().OfType<HubPresenceMessage>().Count(m => m.PlayerId == 1));
        Assert.True(host.Room.SendHostHubPresenceLeft());
        HubPresenceMessage left = bob.Messages().OfType<HubPresenceMessage>().Last(m => m.PlayerId == 1);
        Assert.True(left.Left);
        Assert.False(host.Room.SendHostHubPresenceLeft());
    }

    [Fact]
    public async Task RoomClient_OldHostRejectsHubPresence_DisablesSendingWithoutCrashing()
    {
        var link = new FakeRoomLink();
        using var client = new RoomClient { AutoPingIntervalMs = 0 };
        Task connect = client.ConnectLinkAsync(link, "Bob", "K7M2Q9");
        Assert.Contains(link.SentJson, json => json.Contains("\"type\":\"hello\"", StringComparison.Ordinal));
        link.Deliver(new WelcomeMessage(2, 1, 123UL, 0, 4, "Host"));
        await connect;

        // Присутствие в лобби (до старта) не шлётся.
        Assert.False(client.SendHubPresence(1, 2, 3, 0, "idle"));
        link.Deliver(new LobbyMessage(123UL, 0, "playing", new List<LobbyPlayerDto>
        {
            new() { PlayerId = 1, Slot = 0, Name = "Host", Role = "pilot", Ready = true, IsHost = true },
            new() { PlayerId = 2, Slot = 1, Name = "Bob", Role = "pilot", Ready = true },
        }, 4, freeAccess: false));
        link.Deliver(new StartMessage(123UL, 0, null));

        Assert.True(client.SendHubPresence(1, 2, 3, 0, "idle"));
        Assert.Contains(link.SentJson, json => json.Contains("\"type\":\"hub_presence\"", StringComparison.Ordinal));

        // Старый хост отвечает error:"malformed" на неизвестный тип.
        link.Deliver(new ErrorMessage("malformed"));
        Assert.True(client.HubPresenceUnsupported);
        Assert.False(client.SendHubPresence(4, 5, 6, 0, "walk"));
        Assert.False(client.SendHubPresenceLeft());
        Assert.Equal("malformed", client.LastError);
    }

    [Fact]
    public async Task RoomClient_HubPresenceReceived_ValidatesAndRaisesLeave()
    {
        var link = new FakeRoomLink();
        using var client = new RoomClient { AutoPingIntervalMs = 0 };
        var events = new List<HubPresenceEvent>();
        var lefts = new List<HubPresenceEvent>();
        client.HubPresenceReceived += presence => events.Add(presence);
        client.HubPresenceLeft += presence => lefts.Add(presence);
        Task connect = client.ConnectLinkAsync(link, "Bob", "K7M2Q9");
        link.Deliver(new WelcomeMessage(2, 1, 123UL, 0, 4, "Host"));
        await connect;

        link.Deliver(new HubPresenceMessage(3, 2, "Ann", 100, -100, 5, 10, "emote:dance", 1));
        HubPresenceEvent received = Assert.Single(events);
        Assert.Equal(3, received.PlayerId);
        Assert.Equal(2, received.Slot);
        Assert.Equal("Ann", received.Name);
        Assert.Equal(50.0, received.X);
        Assert.Equal(-50.0, received.Y);
        Assert.Equal("emote:dance", received.Anim);
        Assert.False(received.Left);
        Assert.Empty(lefts);

        link.Deliver(new HubPresenceMessage(3, 2, "Ann", 0, 0, 0, 0, string.Empty, 2, left: true));
        Assert.Equal(2, events.Count);
        HubPresenceEvent left = Assert.Single(lefts);
        Assert.True(left.Left);
        Assert.Equal(0.0, left.X);

        // Битые данные от хоста/будущей версии игнорируются без исключения.
        link.Deliver(new HubPresenceMessage(3, 2, "Ann", double.NaN, 0, 0, 0, "walk", 3));
        link.Deliver(new HubPresenceMessage(0, 0, "Zero", 0, 0, 0, 0, "idle", 4));
        Assert.Equal(2, events.Count);
    }

    private static char QwertyToCyrillic(char qwerty) => qwerty switch
    {
        'A' => 'Ф',
        'B' => 'И',
        'C' => 'С',
        'D' => 'В',
        'E' => 'У',
        'F' => 'А',
        'G' => 'П',
        'H' => 'Р',
        'I' => 'Ш',
        'J' => 'О',
        'K' => 'Л',
        'L' => 'Д',
        'M' => 'Ь',
        'N' => 'Т',
        'O' => 'Щ',
        'P' => 'З',
        'Q' => 'Й',
        'R' => 'К',
        'S' => 'Ы',
        'T' => 'Е',
        'U' => 'Г',
        'V' => 'М',
        'W' => 'Ц',
        'X' => 'Ч',
        'Y' => 'Н',
        'Z' => 'Я',
        _ => throw new ArgumentOutOfRangeException(nameof(qwerty)),
    };

    private static string LastError(Peer peer) =>
        peer.Messages().OfType<ErrorMessage>().LastOrDefault()?.Message ?? string.Empty;

    private sealed class FakeHubHost
    {
        public FakeHubHost(ulong seed, string hostName = "Host")
        {
            Room = new RoomHost(seed, hostName: hostName);
        }

        public RoomHost Room { get; }

        public Peer Join(int peerId, string name)
        {
            var peer = new Peer(peerId);
            Room.AddPeer(peer);
            peer.Deliver(new HelloMessage(1, name, "K7M2Q9"));
            return peer;
        }
    }

    private sealed class Peer : IPeerLink
    {
        private readonly object _sync = new();
        private readonly List<string> _sent = new();

        public Peer(int peerId)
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
                    throw new InvalidOperationException("Peer closed.");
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

        public void Deliver(NetMessage message) => FrameReceived?.Invoke(this, NetMessageCodec.Encode(message));

        public List<NetMessage> Messages()
        {
            lock (_sync)
            {
                return _sent.Select(NetMessageCodec.Decode).ToList();
            }
        }
    }

    private sealed class FakeRoomLink : IRoomLink
    {
        private readonly List<string> _sent = new();

        public bool IsConnected { get; private set; } = true;

        public event Action<string>? FrameReceived;

        public event Action<string?>? Closed;

        public IReadOnlyList<string> SentJson => _sent;

        public void SendJson(string frameJson)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("Link closed.");
            }

            _sent.Add(frameJson);
        }

        public void Close()
        {
            if (!IsConnected)
            {
                return;
            }

            IsConnected = false;
            Closed?.Invoke("local_close");
        }

        public void Dispose() => Close();

        public void Deliver(NetMessage message) => FrameReceived?.Invoke(NetMessageCodec.Encode(message));
    }
}
