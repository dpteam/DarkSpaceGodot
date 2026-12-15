using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DarkSpace.Core.Utils.Logging;

namespace DarkSpace.Core.Network.Net;

/// <summary>
/// Хост-коннектор relay: одно исходящее TCP-соединение к relay, регистрация комнаты
/// (<c>relay_register</c>) и мультиплексирование виртуальных peer-ссылок по <c>connId</c>.
/// </summary>
/// <remarks>
/// Relay-сообщения <c>relay_peer</c> создают/закрывают <see cref="RelayPeerLink"/> и передаются
/// в <see cref="RoomHost.AddPeer"/>/событие <c>Closed</c>; <c>relay_from_client</c> доставляет
/// сырой кадр клиента в виртуальную ссылку; <c>relay_to_client</c> упаковывает кадры хоста.
/// </remarks>
public sealed class RelayHostConnector : IDisposable
{
    private readonly RoomHost _host;
    private readonly object _sync = new();
    private readonly Dictionary<int, RelayPeerLink> _peers = new();
    private FramedTcpConnection? _connection;
    private FramedDuplex? _duplex;
    private bool _closed;
    private bool _localClose;

    /// <summary>Создаёт relay-коннектор для комнаты.</summary>
    /// <param name="host">Комната-хост.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="host"/> равен <see langword="null"/>.</exception>
    public RelayHostConnector(RoomHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
    }

    /// <summary>Подключён ли коннектор к relay.</summary>
    public bool IsConnected => _duplex?.IsConnected == true && !_closed;

    /// <summary>Событие ошибки relay (например, <c>relay_error</c> или обрыв соединения).</summary>
    public event Action<string>? RelayError;

    /// <summary>Событие закрытия relay-соединения (причина).</summary>
    public event Action<string?>? Closed;

    /// <summary>
    /// Подключается к relay, отправляет <c>relay_register</c> и ждёт <c>relay_registered</c>.
    /// После успеха запускает фоновый приём relay-кадров.
    /// </summary>
    /// <param name="relayHost">Адрес relay.</param>
    /// <param name="relayPort">TCP-порт relay (стандартный — <see cref="NetDefaults.RelayPort"/> = 27501).</param>
    /// <param name="roomCode">Код комнаты.</param>
    /// <param name="relayToken">Токен комнаты, выданный мастером.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <exception cref="RelayException">Relay вернул <c>relay_error</c> или неожиданный ответ.</exception>
    public async Task ConnectAsync(
        string relayHost,
        int relayPort,
        string roomCode,
        string relayToken,
        CancellationToken cancellationToken = default)
    {
        if (_connection is not null)
        {
            throw new InvalidOperationException("RelayHostConnector уже использован. Создайте новый экземпляр.");
        }

        FramedTcpConnection connection = await FramedTcpConnection
            .ConnectAsync(relayHost, relayPort, cancellationToken)
            .ConfigureAwait(false);

        try
        {
            string registerJson = NetMessageCodec.Encode(new RelayRegisterMessage(roomCode, relayToken));
            await connection.SendJsonAsync(registerJson, cancellationToken).ConfigureAwait(false);
            string? responseJson = await connection.ReadJsonAsync(cancellationToken).ConfigureAwait(false);
            if (responseJson is null)
            {
                throw new RelayException("Relay закрыл соединение без ответа на relay_register.");
            }

            NetMessage response;
            try
            {
                response = NetMessageCodec.Decode(responseJson);
            }
            catch (FormatException ex)
            {
                throw new RelayException($"Некорректный ответ relay: {ex.Message}");
            }

            switch (response)
            {
                case RelayRegisteredMessage:
                    break;
                case RelayErrorMessage error:
                    throw new RelayException(error.Message);
                default:
                    throw new RelayException($"Неожиданный ответ relay: {response.Type}.");
            }

            var duplex = new FramedDuplex(connection);
            lock (_sync)
            {
                if (_closed)
                {
                    throw new ObjectDisposedException(nameof(RelayHostConnector));
                }

                _connection = connection;
                _duplex = duplex;
            }

            duplex.FrameReceived += OnRelayFrame;
            duplex.Closed += OnRelayClosed;
            _host.Closed += OnHostClosed;
            duplex.Start();
        }
        catch
        {
            connection.Close();
            throw;
        }
    }

    /// <summary>
    /// Закрывает комнату (<see cref="RoomHost.Close"/>, клиенты получают <c>host_closed</c>) и
    /// закрывает relay-соединение после отправки поставленных в очередь кадров.
    /// </summary>
    public void Close()
    {
        bool closeHost;
        lock (_sync)
        {
            if (_localClose)
            {
                return;
            }

            _localClose = true;
            closeHost = !_host.IsClosed;
        }

        if (closeHost)
        {
            _host.Close();
        }

        CloseRelayConnection();
    }

    /// <inheritdoc />
    public void Dispose() => Close();

    private void CloseRelayConnection()
    {
        FramedDuplex? duplex;
        lock (_sync)
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            duplex = _duplex;
        }

        _host.Closed -= OnHostClosed;
        if (duplex is not null)
        {
            try
            {
                duplex.Close("local_close");
            }
            catch (Exception ex)
            {
                Log.Warning("RelayHostConnector", $"Не удалось закрыть relay-соединение: {ex.Message}");
            }
        }
        else
        {
            CloseVirtualPeers("relay_closed");
        }
    }

    private void OnHostClosed()
    {
        bool closeHost;
        lock (_sync)
        {
            closeHost = _localClose;
            _localClose = true;
        }

        if (!closeHost)
        {
            CloseRelayConnection();
        }
    }

    private void OnRelayFrame(string json)
    {
        NetMessage? message;
        try
        {
            message = NetMessageCodec.Decode(json);
        }
        catch (FormatException)
        {
            RelayError?.Invoke("relay_malformed");
            return;
        }

        switch (message)
        {
            case RelayPeerMessage peer:
                HandlePeerEvent(peer.ConnId, peer.Event, peer.Name);
                break;
            case RelayFromClientMessage from:
                HandleFromClient(from.ConnId, from.Data);
                break;
            case RelayErrorMessage error:
                RelayError?.Invoke(error.Message);
                break;
            default:
                break;
        }
    }

    private void HandlePeerEvent(int connId, string? evt, string? name)
    {
        string eventName = evt?.Trim().ToLowerInvariant() ?? string.Empty;
        if (eventName == "joined")
        {
            RelayPeerLink link;
            lock (_sync)
            {
                if (_closed || _peers.ContainsKey(connId))
                {
                    return;
                }

                link = new RelayPeerLink(this, connId, name ?? string.Empty);
                _peers[connId] = link;
            }

            _host.AddPeer(link);
        }
        else if (eventName == "left")
        {
            RelayPeerLink? link;
            lock (_sync)
            {
                _peers.Remove(connId, out link);
            }

            link?.NotifyClosedFromRelay("relay_left");
        }
    }

    private void HandleFromClient(int connId, string data)
    {
        RelayPeerLink? link;
        lock (_sync)
        {
            _peers.TryGetValue(connId, out link);
        }

        link?.DeliverFrame(data);
    }

    private void OnRelayClosed(string? reason)
    {
        bool notifyError;
        lock (_sync)
        {
            notifyError = !_localClose && !_closed;
            _closed = true;
        }

        _host.Closed -= OnHostClosed;
        CloseVirtualPeers("relay_" + (reason ?? "closed"));
        if (notifyError)
        {
            RelayError?.Invoke("relay_closed:" + (reason ?? "closed"));
        }

        Closed?.Invoke(reason);
    }

    private void CloseVirtualPeers(string reason)
    {
        List<RelayPeerLink> links;
        lock (_sync)
        {
            links = new List<RelayPeerLink>(_peers.Values);
            _peers.Clear();
        }

        for (int i = 0; i < links.Count; i++)
        {
            links[i].NotifyClosedFromRelay(reason);
        }
    }

    internal void SendGameFrameToClient(int connId, string frameJson)
    {
        FramedDuplex? duplex;
        lock (_sync)
        {
            duplex = _duplex;
        }

        if (duplex is null || !duplex.IsConnected)
        {
            throw new InvalidOperationException("Relay-соединение закрыто.");
        }

        string relayJson = NetMessageCodec.Encode(new RelayToClientMessage(connId, frameJson));
        duplex.Send(relayJson);
    }

    internal void ForgetPeer(int connId, RelayPeerLink link)
    {
        lock (_sync)
        {
            if (_peers.TryGetValue(connId, out RelayPeerLink? current) && ReferenceEquals(current, link))
            {
                _peers.Remove(connId);
            }
        }
    }
}

/// <summary>Виртуальная peer-ссылка relay-клиента (одно <c>connId</c> на общем relay-соединении).</summary>
internal sealed class RelayPeerLink : IPeerLink
{
    private readonly RelayHostConnector _connector;
    private int _closedRaised;
    private bool _connected = true;

    public RelayPeerLink(RelayHostConnector connector, int connId, string remoteName)
    {
        _connector = connector;
        PeerId = connId;
        RemoteName = remoteName;
    }

    public int PeerId { get; }

    public string RemoteName { get; }

    public bool IsConnected => _connected;

    public event Action<IPeerLink, string>? FrameReceived;

    public event Action<IPeerLink, string?>? Closed;

    public void SendFrame(string frameJson)
    {
        if (!_connected)
        {
            throw new InvalidOperationException("Relay peer закрыт.");
        }

        _connector.SendGameFrameToClient(PeerId, frameJson);
    }

    public void SendEncodedFrame(string frameJson, byte[] encodedFrame) => SendFrame(frameJson);

    public void Close(string? reason = null)
    {
        _connector.ForgetPeer(PeerId, this);
        NotifyClosedFromRelay(reason ?? "closed");
    }

    internal void DeliverFrame(string json)
    {
        if (!_connected)
        {
            return;
        }

        FrameReceived?.Invoke(this, json);
    }

    internal void NotifyClosedFromRelay(string? reason)
    {
        if (Interlocked.Exchange(ref _closedRaised, 1) != 0)
        {
            return;
        }

        _connected = false;
        Closed?.Invoke(this, reason);
    }
}

/// <summary>
/// Клиентский relay-коннектор: подключается к relay, отправляет <c>relay_join</c>, ждёт
/// <c>relay_joined</c> и далее работает как <see cref="IRoomLink"/> с сырыми игровыми кадрами.
/// </summary>
public sealed class RelayClientConnector : IRoomLink
{
    private readonly FramedDuplex _duplex;
    private bool _closed;

    private RelayClientConnector(FramedTcpConnection connection, int connId, string room, string playerName)
    {
        _duplex = new FramedDuplex(connection);
        ConnId = connId;
        Room = room;
        PlayerName = playerName;
        _duplex.FrameReceived += HandleFrame;
        _duplex.Closed += HandleClosed;
    }

    /// <summary>Идентификатор подключения, назначенный relay (<c>connId</c>).</summary>
    public int ConnId { get; }

    /// <summary>Код комнаты, подтверждённый relay.</summary>
    public string Room { get; }

    /// <summary>Имя, отправленное в <c>relay_join</c>.</summary>
    public string PlayerName { get; }

    /// <inheritdoc />
    public bool IsConnected => _duplex.IsConnected;

    /// <inheritdoc />
    public event Action<string>? FrameReceived;

    /// <inheritdoc />
    public event Action<string?>? Closed;

    /// <summary>
    /// Подключается к relay и выполняет handshake <c>relay_join</c>/<c>relay_joined</c>.
    /// </summary>
    /// <param name="relayHost">Адрес relay.</param>
    /// <param name="relayPort">TCP-порт relay (стандартный — <see cref="NetDefaults.RelayPort"/> = 27501).</param>
    /// <param name="roomCode">Код комнаты.</param>
    /// <param name="playerName">Имя клиента.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Готовый клиентский relay-линк.</returns>
    /// <exception cref="RelayException">Relay вернул <c>relay_error</c> или неожиданный ответ.</exception>
    public static async Task<RelayClientConnector> ConnectAsync(
        string relayHost,
        int relayPort,
        string roomCode,
        string playerName,
        CancellationToken cancellationToken = default)
    {
        FramedTcpConnection connection = await FramedTcpConnection
            .ConnectAsync(relayHost, relayPort, cancellationToken)
            .ConfigureAwait(false);

        try
        {
            string joinJson = NetMessageCodec.Encode(new RelayJoinMessage(roomCode, playerName));
            await connection.SendJsonAsync(joinJson, cancellationToken).ConfigureAwait(false);
            string? responseJson = await connection.ReadJsonAsync(cancellationToken).ConfigureAwait(false);
            if (responseJson is null)
            {
                throw new RelayException("Relay закрыл соединение без ответа на relay_join.");
            }

            NetMessage response;
            try
            {
                response = NetMessageCodec.Decode(responseJson);
            }
            catch (FormatException ex)
            {
                throw new RelayException($"Некорректный ответ relay: {ex.Message}");
            }

            if (response is RelayErrorMessage error)
            {
                throw new RelayException(error.Message);
            }

            if (response is not RelayJoinedMessage joined)
            {
                throw new RelayException($"Неожиданный ответ relay: {response.Type}.");
            }

            var link = new RelayClientConnector(connection, joined.ConnId, joined.Room, playerName);
            link._duplex.Start();
            return link;
        }
        catch
        {
            connection.Close();
            throw;
        }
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
    public void Close()
    {
        if (_closed)
        {
            return;
        }

        _closed = true;
        _duplex.Close("local_close");
    }

    /// <inheritdoc />
    public void Dispose() => Close();

    private void HandleFrame(string json) => FrameReceived?.Invoke(json);

    private void HandleClosed(string? reason) => Closed?.Invoke(reason);
}
