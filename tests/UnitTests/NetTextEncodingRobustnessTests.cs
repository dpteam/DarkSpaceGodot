using System;
using System.Linq;
using DarkSpace.Core.Network.Net;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты устойчивости сетевого текста: непарные суррогаты (битый UTF-16 из чужого JSON)
/// не должны ломать кодирование кадра и широковещание лобби хоста.
/// </summary>
public sealed class NetTextEncodingRobustnessTests
{
    [Fact]
    public void EncodeFrame_UnpairedSurrogate_IsReplacedWithoutThrowing()
    {
        // Раньше строгий UTF-8-кодировщик бросал EncoderFallbackException, и один такой кадр
        // навсегда ломал широковещание лобби хоста.
        string json = "{\"type\":\"chat\",\"text\":\"a" + (char)0xD83D + "\"}";
        byte[] frame = NetFrameCodec.EncodeFrame(json);

        Assert.True(frame.Length > NetFrameCodec.LengthPrefixBytes);
        uint length = NetFrameCodec.ReadLength(frame);
        int payloadLength = NetFrameCodec.ValidateLength(length);
        string decoded = NetFrameCodec.DecodeJson(frame.AsSpan(NetFrameCodec.LengthPrefixBytes, payloadLength));
        Assert.Contains("\uFFFD", decoded, StringComparison.Ordinal);
        Assert.DoesNotContain((char)0xD83D, decoded);
    }

    [Fact]
    public void Sanitizers_NeverEmitUnpairedSurrogates_AndNeverSplitPairs()
    {
        string loneHigh = "Bob" + (char)0xD83D;
        Assert.Equal("Bob", NetTextSanitizer.SanitizeName(loneHigh));
        Assert.Equal("Bob", NetTextSanitizer.SanitizeChat(loneHigh));

        string loneLow = "Bob" + (char)0xDE00;
        Assert.Equal("Bob", NetTextSanitizer.SanitizeName(loneLow));

        // 23 символа + эмодзи: пара не влезает в лимит целиком и отбрасывается, а не режется.
        string truncated = new string('a', 23) + "\U0001F600";
        string name = NetTextSanitizer.SanitizeName(truncated);
        Assert.Equal(NetDefaults.MaxNameLength - 1, name.Length);
        Assert.Equal(new string('a', 23), name);
        Assert.DoesNotContain(name, char.IsSurrogate);

        // Пара, которая влезает целиком, сохраняется как один видимый символ.
        string withPair = new string('a', 20) + "\U0001F600";
        string kept = NetTextSanitizer.SanitizeName(withPair);
        Assert.Equal(22, kept.Length);
        Assert.EndsWith("\U0001F600", kept, StringComparison.Ordinal);

        // Лимит чата тоже не режет пару и не оставляет «половину» символа.
        string chat = new string('b', 199) + "\U0001F600";
        string cleanChat = NetTextSanitizer.SanitizeChat(chat);
        Assert.Equal(199, cleanChat.Length);
        Assert.DoesNotContain(cleanChat, char.IsSurrogate);
        Assert.True(cleanChat.Length <= NetDefaults.MaxChatLength);
    }

    [Fact]
    public void Host_HelloWithBrokenName_KeepsLobbyBroadcastAlive()
    {
        var host = new RoomHost(0x51EEDUL, 0, "Host");
        var peer = new NetTestPeerLink(1);
        int joined = 0;
        host.PeerJoined += (_, _) => joined++;
        host.AddPeer(peer);

        // Имя с непарным суррогатом приходит от клиента в hello.
        peer.DeliverRaw(NetMessageCodec.Encode(new HelloMessage(1, "Bob" + (char)0xD83D, string.Empty)));

        Assert.Equal(1, joined);
        Assert.Equal(2, host.Lobby.Players.Count);
        Assert.Equal("Bob", host.Lobby.Players[1].Name);

        // Любое последующее обновление лобби раньше бросало EncoderFallbackException наружу.
        host.SetFreeAccess(true);
        Assert.True(host.FreeAccess);
        Assert.True(host.SetPlayerRole(2, NetRole.Quartermaster));

        var sent = peer.Messages();
        Assert.Contains(sent, m => m is LobbyMessage lobby && lobby.FreeAccess);

        // Имя длиной в лимит с эмодзи на границе тоже не должно ломать кадр.
        var host2 = new RoomHost(0x51EEDUL, 0, "Host");
        var peer2 = new NetTestPeerLink(1);
        host2.AddPeer(peer2);
        peer2.DeliverRaw(NetMessageCodec.Encode(
            new HelloMessage(1, new string('a', 23) + "\U0001F600", string.Empty)));
        host2.SetFreeAccess(true);
        Assert.Equal(2, host2.Lobby.Players.Count);
        Assert.DoesNotContain(host2.Lobby.Players[1].Name, char.IsSurrogate);
        Assert.Contains(peer2.Messages(), m => m is LobbyMessage);
    }
}