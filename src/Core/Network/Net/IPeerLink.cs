using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using DarkSpace.Core.Utils.Logging;

namespace DarkSpace.Core.Network.Net;

/// <summary>
/// Абстракция удалённого peer-соединения для <see cref="RoomHost"/>: не зависит от сокетов,
/// поэтому хост можно драйвить напрямую в тестах и UI.
/// </summary>
public interface IPeerLink
{
    /// <summary>Числовой идентификатор соединения на транспорте (не PlayerId/слот).</summary>
    int PeerId { get; }

    /// <summary>Признак активного соединения.</summary>
    bool IsConnected { get; }

    /// <summary>Событие входящего JSON-кадра от peer.</summary>
    event Action<IPeerLink, string>? FrameReceived;

    /// <summary>Событие закрытия соединения (причина может быть <see langword="null"/>).</summary>
    event Action<IPeerLink, string?>? Closed;

    /// <summary>Отправляет JSON-кадр peer (неблокирующе, с сохранением порядка).</summary>
    /// <param name="frameJson">JSON-объект кадра.</param>
    void SendFrame(string frameJson);

    /// <summary>
    /// Отправляет кадр, для которого уже вычислены байты (префикс длины + UTF-8).
    /// Реализации без поддержки байтового пути используют <see cref="SendFrame(string)"/>.
    /// </summary>
    /// <param name="frameJson">JSON-объект кадра.</param>
    /// <param name="encodedFrame">Готовый кадр из <see cref="NetFrameCodec.EncodeFrame(string)"/>.</param>
    void SendEncodedFrame(string frameJson, byte[] encodedFrame) => SendFrame(frameJson);

    /// <summary>Закрывает соединение с peer (после отправки уже поставленных в очередь кадров).</summary>
    /// <param name="reason">Причина закрытия для события <see cref="Closed"/>.</param>
    void Close(string? reason = null);
}

/// <summary>
/// Абстракция клиентского соединения с комнатой (direct TCP или relay-туннель) для <see cref="RoomClient"/>.
/// </summary>
public interface IRoomLink : IDisposable
{
    /// <summary>Признак открытого соединения.</summary>
    bool IsConnected { get; }

    /// <summary>Событие входящего JSON-кадра от хоста (или relay).</summary>
    event Action<string>? FrameReceived;

    /// <summary>Событие закрытия соединения (причина может быть <see langword="null"/>).</summary>
    event Action<string?>? Closed;

    /// <summary>Отправляет JSON-кадр (неблокирующе, с сохранением порядка).</summary>
    /// <param name="frameJson">JSON-объект кадра.</param>
    void SendJson(string frameJson);

    /// <summary>Закрывает соединение.</summary>
    void Close();
}

/// <summary>
/// Двунаправленный кадровый канал поверх <see cref="FramedTcpConnection"/>: фоновое чтение,
/// очередь исходящих кадров с сохранением порядка, единое событие закрытия.
/// </summary>
internal sealed class FramedDuplex : IDisposable
{
    private readonly FramedTcpConnection _connection;
    private readonly Channel<byte[]> _outbound = Channel.CreateBounded<byte[]>(
        new BoundedChannelOptions(NetDefaults.MaxQueuedOutboundFrames)
        {
            SingleReader = true,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.Wait,
        });
    private readonly CancellationTokenSource _cts = new();
    private readonly object _reasonLock = new();
    private int _started;
    private int _closed;
    private int _closedRaised;
    private string? _closeReason;

    public FramedDuplex(FramedTcpConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        _connection = connection;
    }

    public bool IsConnected => Volatile.Read(ref _closed) == 0;

    public event Action<string>? FrameReceived;

    public event Action<string?>? Closed;

    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) != 0)
        {
            return;
        }

        _ = Task.Run(ReadLoopAsync);
        _ = Task.Run(WriteLoopAsync);
    }

    public void Send(string frameJson)
    {
        if (string.IsNullOrEmpty(frameJson))
        {
            throw new ArgumentException("Кадр не может быть пустым.", nameof(frameJson));
        }

        SendEncoded(NetFrameCodec.EncodeFrame(frameJson));
    }

    public void SendEncoded(byte[] encodedFrame)
    {
        ArgumentNullException.ThrowIfNull(encodedFrame);
        if (Volatile.Read(ref _closed) != 0)
        {
            throw new InvalidOperationException("Соединение закрыто.");
        }

        if (!_outbound.Writer.TryWrite(encodedFrame))
        {
            if (Volatile.Read(ref _closed) != 0)
            {
                throw new InvalidOperationException("Соединение закрыто.");
            }

            // Переполнение = принимающая сторона не читает сокет. Раньше очередь росла без
            // границы (утечка памяти хоста на одном медленном клиенте); теперь соединение
            // закрывается, а мир продолжает работать для остальных.
            CloseStalled("queue_overflow");
            throw new InvalidOperationException(
                $"Очередь отправки переполнена (> {NetDefaults.MaxQueuedOutboundFrames} кадров), соединение закрыто.");
        }
    }

    /// <summary>
    /// Немедленно обрывает «залипшее» соединение: очередь переполнена, значит цикл записи стоит
    /// в <c>WriteAsync</c> на сокете, и обычный <see cref="Close"/> (дождаться очереди) не сработает.
    /// </summary>
    /// <param name="reason">Причина закрытия для события <see cref="Closed"/>.</param>
    private void CloseStalled(string reason)
    {
        if (Interlocked.Exchange(ref _closed, 1) != 0)
        {
            return;
        }

        lock (_reasonLock)
        {
            _closeReason = reason;
        }

        _outbound.Writer.TryComplete();
        try
        {
            _cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Токен уже освобождён.
        }

        _connection.Close();
        if (Volatile.Read(ref _started) == 0)
        {
            RaiseClosed(reason);
        }
    }

    public void Close(string? reason = null)
    {
        if (Interlocked.Exchange(ref _closed, 1) != 0)
        {
            return;
        }

        lock (_reasonLock)
        {
            _closeReason = reason;
        }

        _outbound.Writer.TryComplete();
        if (Volatile.Read(ref _started) == 0 && Interlocked.Exchange(ref _closedRaised, 1) == 0)
        {
            _connection.Close();
            try
            {
                Closed?.Invoke(reason ?? "closed");
            }
            catch (Exception ex)
            {
                Log.Warning("Net", $"Обработчик закрытия соединения: {ex.Message}");
            }
        }
    }

    public void Dispose() => Close("disposed");

    private async Task ReadLoopAsync()
    {
        string? detected = null;
        try
        {
            while (true)
            {
                string? json = await _connection.ReadJsonAsync(_cts.Token).ConfigureAwait(false);
                if (json is null)
                {
                    detected = "remote_closed";
                    break;
                }

                try
                {
                    FrameReceived?.Invoke(json);
                }
                catch (Exception ex)
                {
                    Log.Warning("Net", $"Обработчик кадра: {ex.Message}");
                }
            }
        }
        catch (OperationCanceledException)
        {
            detected ??= "cancelled";
        }
        catch (InvalidDataException)
        {
            detected = "invalid_frame";
        }
        catch (Exception ex) when (ex is IOException
            or EndOfStreamException
            or ObjectDisposedException
            or SocketException)
        {
            detected ??= "connection_lost";
        }
        finally
        {
            RaiseClosed(detected);
            _outbound.Writer.TryComplete();
            _connection.Close();
        }
    }

    private async Task WriteLoopAsync()
    {
        try
        {
            await foreach (byte[] frame in _outbound.Reader.ReadAllAsync(_cts.Token).ConfigureAwait(false))
            {
                await _connection.SendEncodedFrameAsync(frame, _cts.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Нормальное завершение при закрытии.
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or SocketException)
        {
            RaiseClosed("write_failed");
        }
        finally
        {
            _outbound.Writer.TryComplete();
            _connection.Close();
        }
    }

    private void RaiseClosed(string? detectedReason)
    {
        Interlocked.Exchange(ref _closed, 1);
        if (Interlocked.Exchange(ref _closedRaised, 1) != 0)
        {
            return;
        }

        string? reason;
        lock (_reasonLock)
        {
            reason = _closeReason ?? detectedReason;
        }

        try
        {
            _cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Токен уже освобождён.
        }

        try
        {
            Closed?.Invoke(reason);
        }
        catch (Exception ex)
        {
            Log.Warning("Net", $"Обработчик закрытия соединения: {ex.Message}");
        }
    }
}

/// <summary>Peer-соединение TCP (direct-режим) поверх <see cref="FramedTcpConnection"/>.</summary>
public sealed class TcpPeerLink : IPeerLink
{
    private readonly FramedDuplex _duplex;

    /// <summary>Создаёт peer-ссылку поверх готового кадрового соединения.</summary>
    /// <param name="connection">TCP-соединение с кадрированием.</param>
    /// <param name="peerId">Транспортный идентификатор peer.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="connection"/> равен <see langword="null"/>.</exception>
    public TcpPeerLink(FramedTcpConnection connection, int peerId)
    {
        ArgumentNullException.ThrowIfNull(connection);
        _duplex = new FramedDuplex(connection);
        PeerId = peerId;
        _duplex.FrameReceived += HandleFrame;
        _duplex.Closed += HandleClosed;
    }

    /// <inheritdoc />
    public int PeerId { get; }

    /// <inheritdoc />
    public bool IsConnected => _duplex.IsConnected;

    /// <inheritdoc />
    public event Action<IPeerLink, string>? FrameReceived;

    /// <inheritdoc />
    public event Action<IPeerLink, string?>? Closed;

    /// <summary>Запускает фоновые циклы чтения и записи (вызывается один раз после создания).</summary>
    public void Start() => _duplex.Start();

    /// <inheritdoc />
    public void SendFrame(string frameJson)
    {
        if (!_duplex.IsConnected)
        {
            throw new InvalidOperationException("Соединение закрыто.");
        }

        _duplex.Send(frameJson);
    }

    /// <inheritdoc />
    public void SendEncodedFrame(string frameJson, byte[] encodedFrame)
    {
        if (!_duplex.IsConnected)
        {
            throw new InvalidOperationException("Соединение закрыто.");
        }

        _duplex.SendEncoded(encodedFrame);
    }

    /// <inheritdoc />
    public void Close(string? reason = null) => _duplex.Close(reason);

    private void HandleFrame(string json) => FrameReceived?.Invoke(this, json);

    private void HandleClosed(string? reason) => Closed?.Invoke(this, reason);
}

/// <summary>Клиентское TCP-соединение direct-режима (<see cref="IRoomLink"/>).</summary>
public sealed class DirectRoomLink : IRoomLink
{
    private readonly FramedDuplex _duplex;

    /// <summary>Создаёт ссылку поверх готового кадрового соединения.</summary>
    /// <param name="connection">TCP-соединение с кадрированием.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="connection"/> равен <see langword="null"/>.</exception>
    public DirectRoomLink(FramedTcpConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        _duplex = new FramedDuplex(connection);
        _duplex.FrameReceived += HandleFrame;
        _duplex.Closed += HandleClosed;
    }

    /// <inheritdoc />
    public bool IsConnected => _duplex.IsConnected;

    /// <inheritdoc />
    public event Action<string>? FrameReceived;

    /// <inheritdoc />
    public event Action<string?>? Closed;

    /// <summary>
    /// Подключается к хосту по TCP и запускает каналы.
    /// </summary>
    /// <param name="host">Адрес хоста.</param>
    /// <param name="port">TCP-порт хоста.</param>
    /// <param name="cancellationToken">Токен отмены подключения.</param>
    public static async Task<DirectRoomLink> ConnectAsync(
        string host,
        int port,
        CancellationToken cancellationToken = default)
    {
        FramedTcpConnection connection = await FramedTcpConnection.ConnectAsync(host, port, cancellationToken)
            .ConfigureAwait(false);
        var link = new DirectRoomLink(connection);
        link._duplex.Start();
        return link;
    }

    /// <inheritdoc />
    public void SendJson(string frameJson)
    {
        if (!_duplex.IsConnected)
        {
            throw new InvalidOperationException("Соединение закрыто.");
        }

        _duplex.Send(frameJson);
    }

    /// <inheritdoc />
    public void Close() => _duplex.Close("local_close");

    /// <inheritdoc />
    public void Dispose() => Close();

    private void HandleFrame(string json) => FrameReceived?.Invoke(json);

    private void HandleClosed(string? reason) => Closed?.Invoke(reason);
}
