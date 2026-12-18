using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using DarkSpace.Core.Network;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.Simulation;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты лимитов хоста: повторная регистрация peer, поток «молчащих» соединений без hello
/// и переполнение исходящей очереди «залипшего» клиента.
/// </summary>
public sealed class NetHostLimitsTests
{
    [Fact]
    public void Host_DuplicateAddPeer_KeepsOneSessionAndDispatchesEachFrameOnce()
    {
        var host = new RoomHost(11UL, 0, "Host", freeAccess: true);
        var peer = new NetTestPeerLink(1);
        host.AddPeer(peer);
        host.AddPeer(peer); // вторая регистрация той же ссылки — сирота + двойная обработка кадров

        peer.DeliverMessage(new HelloMessage(1, "Bob", string.Empty));
        Assert.Equal(2, host.Lobby.Players.Count);

        host.StartGame();
        int accepted = 0;
        host.CommandAccepted += (_, _) => accepted++;
        string commandJson = CommandCodec.Encode(new MoveCommand(2, 0, 1.0, 0.0, 0.0));
        peer.DeliverMessage(new CommandMessage(commandJson));
        Assert.Equal(1, accepted);
    }

    [Fact]
    public void Host_TooManySilentPeers_EvictsOldestInsteadOfLeakingSessions()
    {
        var host = new RoomHost(13UL, 0, "Host");
        var peers = new List<NetTestPeerLink>();
        for (int i = 0; i < NetDefaults.MaxPendingPeers; i++)
        {
            var peer = new NetTestPeerLink(i + 1);
            peers.Add(peer);
            host.AddPeer(peer);
            Assert.True(peer.IsConnected, $"Молчащий peer #{i + 1} должен быть принят до лимита.");
        }

        // Новое (живое) соединение всегда получает шанс: вытесняется самое старое молчащее.
        var client = new NetTestPeerLink(999);
        host.AddPeer(client);
        Assert.True(client.IsConnected);
        Assert.False(peers[0].IsConnected);
        Assert.Equal("pending_evicted", peers[0].LastCloseReason);

        // Слоты игроков по-прежнему свободны: молчащие соединения не блокируют вход.
        client.DeliverMessage(new HelloMessage(1, "Bob", string.Empty));
        Assert.Equal(2, host.Lobby.Players.Count);
    }

    [Fact]
    public void TcpPeerLink_StalledPeer_ClosesOnOutboundQueueOverflow()
    {
        var link = new TcpPeerLink(new FramedTcpConnection(new StallingStream(), ownsStream: false), 1);
        using var closedRaised = new ManualResetEventSlim(false);
        string? closeReason = null;
        link.Closed += (_, reason) =>
        {
            closeReason = reason;
            closedRaised.Set();
        };

        link.Start();

        int accepted = 0;
        bool overflowed = false;
        try
        {
            for (int i = 0; i < NetDefaults.MaxQueuedOutboundFrames + 64; i++)
            {
                link.SendFrame("{\"type\":\"ping\",\"t\":1}");
                accepted++;
            }
        }
        catch (InvalidOperationException)
        {
            overflowed = true;
        }

        Assert.True(overflowed, "Очередь отправки должна переполниться и закрыть соединение.");
        Assert.True(
            accepted <= NetDefaults.MaxQueuedOutboundFrames + 8,
            $"Принято слишком много кадров: {accepted}.");
        Assert.False(link.IsConnected);

        // Closed поднимает фоновый цикл чтения; под нагрузкой thread pool даём ему время.
        Assert.True(closedRaised.Wait(TimeSpan.FromSeconds(20)), "Событие Closed не пришло после переполнения.");
        Assert.Equal("queue_overflow", closeReason);
        Assert.Throws<InvalidOperationException>(() => link.SendFrame("{\"type\":\"pong\",\"t\":1}"));
    }

    /// <summary>Поток, который принимает данные, но никогда их не отдаёт (имитация «залипшего» клиента).</summary>
    private sealed class StallingStream : Stream
    {
        private readonly CancellationTokenSource _lifetime = new();

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            _lifetime.Token.WaitHandle.WaitOne();
            throw new OperationCanceledException(_lifetime.Token);
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => Task.Delay(Timeout.Infinite, cancellationToken).ContinueWith<int>(_ => 0, CancellationToken.None);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => new(Task.Delay(Timeout.Infinite, cancellationToken).ContinueWith<int>(_ => 0, CancellationToken.None));

        public override void Write(byte[] buffer, int offset, int count)
        {
            _lifetime.Token.WaitHandle.WaitOne();
            throw new OperationCanceledException(_lifetime.Token);
        }

        public override Task WriteAsync(
            byte[] buffer,
            int offset,
            int count,
            CancellationToken cancellationToken)
            => Task.Delay(Timeout.Infinite, cancellationToken);

        public override ValueTask WriteAsync(
            ReadOnlyMemory<byte> buffer,
            CancellationToken cancellationToken = default)
            => new(Task.Delay(Timeout.Infinite, cancellationToken));

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            _lifetime.Cancel();
            base.Dispose(disposing);
        }
    }
}