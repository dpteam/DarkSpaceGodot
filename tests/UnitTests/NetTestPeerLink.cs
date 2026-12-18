using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Network.Net;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Peer-заглушка сетевого слоя: принимает кадры строками и позволяет «прислать» входящий кадр.</summary>
public sealed class NetTestPeerLink : IPeerLink
{
    private readonly object _sync = new();
    private readonly List<string> _sent = new();

    /// <summary>Создаёт заглушку с заданным транспортным идентификатором.</summary>
    /// <param name="peerId">Транспортный идентификатор peer.</param>
    public NetTestPeerLink(int peerId)
    {
        PeerId = peerId;
    }

    /// <inheritdoc />
    public int PeerId { get; }

    /// <inheritdoc />
    public bool IsConnected { get; private set; } = true;

    /// <summary>Причина последнего закрытия (для проверок в тестах).</summary>
    public string? LastCloseReason { get; private set; }

    /// <inheritdoc />
    public event Action<IPeerLink, string>? FrameReceived;

    /// <inheritdoc />
    public event Action<IPeerLink, string?>? Closed;

    /// <inheritdoc />
    public void SendFrame(string frameJson)
    {
        lock (_sync)
        {
            if (!IsConnected)
            {
                throw new InvalidOperationException("Test peer closed.");
            }

            _sent.Add(frameJson);
        }
    }

    /// <inheritdoc />
    public void Close(string? reason = null)
    {
        if (!IsConnected)
        {
            return;
        }

        IsConnected = false;
        LastCloseReason = reason;
        Closed?.Invoke(this, reason);
    }

    /// <summary>Доставляет кадр как будто он пришёл от remote-клиента.</summary>
    /// <param name="json">JSON-кадр.</param>
    public void DeliverRaw(string json) => FrameReceived?.Invoke(this, json);

    /// <summary>Доставляет типизированное сообщение.</summary>
    /// <param name="message">Сообщение протокола.</param>
    public void DeliverMessage(NetMessage message) => DeliverRaw(NetMessageCodec.Encode(message));

    /// <summary>Расшифрованные кадры, отправленные хостом этому peer.</summary>
    public List<NetMessage> Messages()
    {
        lock (_sync)
        {
            return _sent.Select(NetMessageCodec.Decode).ToList();
        }
    }
}