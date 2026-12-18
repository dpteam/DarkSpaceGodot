using System;
using DarkSpace.Core.Network;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.Simulation;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты устойчивости клиентской стороны к битым данным от чужого/сломанного хоста:
/// некорректный снимок и сообщение лобби с отсутствующими полями.
/// </summary>
public sealed class NetClientPayloadRobustnessTests
{
    [Fact]
    public void GameClient_MalformedSnapshot_IsIgnoredWithoutThrowing()
    {
        LoopbackTransport.CreatePair(out LoopbackTransport clientEnd, out LoopbackTransport serverEnd);
        var client = new GameClient(clientEnd);

        // Битый payload не должен бросать исключение в поток отправителя (loopback = поток сервера).
        serverEnd.Send(new NetworkMessage(NetMessageType.Snapshot, 0, 0, "{ битый json"));
        serverEnd.Send(new NetworkMessage(NetMessageType.Snapshot, 0, 1, string.Empty));
        serverEnd.Send(new NetworkMessage(NetMessageType.Snapshot, 0, 2, "{\"Tick\":\"abc\"}"));

        Assert.Null(client.Latest);

        SimulationSnapshot snapshot = new GameServer(7UL, 0).CurrentSnapshot;
        serverEnd.Send(new NetworkMessage(NetMessageType.Snapshot, 0, 3, MessageCodec.EncodePayload(snapshot)));
        Assert.NotNull(client.Latest);
        Assert.Equal(snapshot.Tick, client.Latest!.Tick);
    }

    [Fact]
    public void LobbyState_FromMessage_ToleratesNullPlayersAndBrokenEntries()
    {
        string nullPlayers = "{\"type\":\"lobby\",\"worldSeed\":7,\"runIndex\":1,\"status\":\"lobby\","
            + "\"players\":null,\"maxPlayers\":4}";
        var message = Assert.IsType<LobbyMessage>(NetMessageCodec.Decode(nullPlayers));
        LobbyState state = LobbyState.FromMessage(message);
        Assert.Empty(state.Players);
        Assert.Equal(7UL, state.WorldSeed);
        Assert.Equal(4, state.MaxPlayers);
        Assert.Null(state.FindPlayer(2));

        string brokenEntry = "{\"type\":\"lobby\",\"worldSeed\":7,\"runIndex\":0,\"status\":\"playing\","
            + "\"players\":[null,{\"playerId\":2,\"slot\":1,\"name\":null,\"role\":null}],\"maxPlayers\":4}";
        var brokenMessage = Assert.IsType<LobbyMessage>(NetMessageCodec.Decode(brokenEntry));
        LobbyState brokenState = LobbyState.FromMessage(brokenMessage);
        Assert.Single(brokenState.Players);
        Assert.Equal(string.Empty, brokenState.Players[0].Name);
        Assert.Equal("crew", brokenState.Players[0].Role);
        Assert.Equal(RoomPhase.Playing, brokenState.Status);
    }
}