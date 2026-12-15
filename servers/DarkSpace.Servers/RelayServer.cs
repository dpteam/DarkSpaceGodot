using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

namespace DarkSpace.Servers;

/// <summary>Кадр релея превышает допустимый размер (1 МиБ).</summary>
public sealed class FrameTooLargeException : Exception
{
    /// <summary>Создаёт исключение.</summary>
    public FrameTooLargeException()
        : base("relay frame exceeds maximum size")
    {
    }
}

/// <summary>Формат кадра релея: 4-байтная длина big-endian + UTF-8 JSON, максимум 1 048 576 байт.</summary>
public static class RelayFraming
{
    /// <summary>Максимальный размер payload кадра (1 МиБ).</summary>
    public const int MaxFrameBytes = 1024 * 1024;

    /// <summary>Размер заголовка длины.</summary>
    public const int HeaderBytes = 4;

    /// <summary>Оборачивает payload в кадр (длина big-endian + payload).</summary>
    /// <param name="payload">Полезные данные кадра.</param>
    /// <returns>Готовый кадр.</returns>
    public static byte[] Frame(byte[] payload)
    {
        var frame = new byte[HeaderBytes + payload.Length];
        BinaryPrimitives.WriteUInt32BigEndian(frame, (uint)payload.Length);
        payload.CopyTo(frame.AsSpan(HeaderBytes));
        return frame;
    }

    /// <summary>Читает один кадр из потока.</summary>
    /// <param name="stream">Сетевой поток.</param>
    /// <param name="maxBytes">Максимум payload.</param>
    /// <param name="cancellationToken">Отмена.</param>
    /// <returns>Payload кадра.</returns>
    /// <exception cref="FrameTooLargeException">Длина превышает лимит (payload не вычитывается).</exception>
    /// <exception cref="EndOfStreamException">Поток закрыт до полного кадра.</exception>
    public static async ValueTask<byte[]> ReadFrameAsync(Stream stream, int maxBytes, CancellationToken cancellationToken)
    {
        var header = new byte[HeaderBytes];
        await stream.ReadExactlyAsync(header, cancellationToken).ConfigureAwait(false);
        var length = BinaryPrimitives.ReadUInt32BigEndian(header);
        if (length > (uint)maxBytes)
        {
            throw new FrameTooLargeException();
        }

        var payload = new byte[(int)length];
        if (length > 0)
        {
            await stream.ReadExactlyAsync(payload, cancellationToken).ConfigureAwait(false);
        }

        return payload;
    }
}

/// <summary>TCP-релей: комнаты, регистрация хоста, подключение клиентов, пересылка JSON-кадров.</summary>
public sealed class RelayServer
{
    private const string EventJoined = "joined";
    private const string EventLeft = "left";

    private readonly ServerConfig _config;
    private readonly ServerLog _log;
    private readonly RoomRegistry? _registry;
    private readonly object _lock = new();
    private readonly Dictionary<string, RelayRoom> _rooms = new(StringComparer.Ordinal);
    private readonly CancellationTokenSource _stopCts = new();

    private TcpListener? _listener;
    private Task? _acceptTask;
    private Timer? _idleTimer;
    private long _totalConnections;
    private long _totalFrames;
    private long _totalBytesForwarded;

    /// <summary>Создаёт релей.</summary>
    /// <param name="config">Конфигурация.</param>
    /// <param name="log">Журнал.</param>
    /// <param name="registry">Реестр комнат для проверки токенов (режим all); null — отдельный релей (доверенная регистрация).</param>
    public RelayServer(ServerConfig config, ServerLog log, RoomRegistry? registry = null)
    {
        _config = config;
        _log = log;
        _registry = registry;
    }

    /// <summary>Фактический порт прослушивания (после <see cref="Start"/>).</summary>
    public int Port { get; private set; }

    /// <summary>Запущен ли релей.</summary>
    public bool IsStarted => _listener != null;

    /// <summary>Количество комнат, зарегистрированных на релее.</summary>
    public int RoomCount
    {
        get
        {
            lock (_lock)
            {
                return _rooms.Count;
            }
        }
    }

    /// <summary>Всего принято TCP-подключений (метрика).</summary>
    public long TotalConnections => Interlocked.Read(ref _totalConnections);

    /// <summary>Всего принято кадров (метрика).</summary>
    public long TotalFrames => Interlocked.Read(ref _totalFrames);

    /// <summary>Всего байт пересланных payload'ов (метрика).</summary>
    public long TotalBytesForwarded => Interlocked.Read(ref _totalBytesForwarded);

    /// <summary>Запускает TCP-листенер релея.</summary>
    /// <exception cref="InvalidOperationException">Некорректный адрес привязки.</exception>
    /// <exception cref="SocketException">Порт занят или недоступен.</exception>
    public void Start()
    {
        if (_listener != null)
        {
            return;
        }

        if (!IPAddress.TryParse(_config.Bind, out var address))
        {
            throw new InvalidOperationException($"invalid bind address '{_config.Bind}'");
        }

        var listener = new TcpListener(address, _config.RelayPort);
        listener.Start(512);
        _listener = listener;
        Port = ((IPEndPoint)listener.LocalEndpoint).Port;

        if (_registry != null)
        {
            _registry.RoomRemoved += OnRegistryRoomRemoved;
        }

        _acceptTask = Task.Run(() => AcceptLoopAsync(_stopCts.Token));
        if (_config.IdleTimeoutSeconds > 0)
        {
            var intervalMs = Math.Max(1000, (int)(_config.IdleTimeoutSeconds * 1000 / 2));
            _idleTimer = new Timer(_ => SweepIdleConnections(), null, intervalMs, intervalMs);
        }

        _log.Info(_registry != null
            ? $"relay: listening on tcp://{_config.Bind}:{Port} (validates rooms/tokens via shared registry)"
            : $"relay: listening on tcp://{_config.Bind}:{Port} (STANDALONE: registration is trusted, tokens are NOT verified)");
    }

    /// <summary>Останавливает листенер и закрывает все подключения (graceful shutdown).</summary>
    /// <returns>Задача остановки.</returns>
    public async Task StopAsync()
    {
        if (_registry != null)
        {
            _registry.RoomRemoved -= OnRegistryRoomRemoved;
        }

        try
        {
            _stopCts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Уже остановлен.
        }

        var listener = _listener;
        _listener = null;
        if (listener != null)
        {
            try
            {
                listener.Stop();
            }
            catch (SocketException)
            {
                // Игнорируем ошибку закрытия сокета.
            }
        }

        var acceptTask = _acceptTask;
        _acceptTask = null;
        if (acceptTask != null)
        {
            try
            {
                await acceptTask.WaitAsync(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Таймаут/отмена accept-цикла при остановке.
            }
        }

        if (_idleTimer != null)
        {
            await _idleTimer.DisposeAsync().ConfigureAwait(false);
            _idleTimer = null;
        }

        List<RelayRoom> rooms;
        lock (_lock)
        {
            rooms = new List<RelayRoom>(_rooms.Values);
            _rooms.Clear();
        }

        if (rooms.Count > 0)
        {
            var frame = RelayErrorFrame("server_shutdown");
            foreach (var room in rooms)
            {
                try
                {
                    room.Host.TrySend(frame);
                    room.Host.CompleteSending();
                }
                catch (Exception)
                {
                    // Подключение уже закрыто.
                }

                foreach (var client in room.Clients.Values)
                {
                    try
                    {
                        client.Connection.TrySend(frame);
                        client.Connection.CompleteSending();
                    }
                    catch (Exception)
                    {
                        // Подключение уже закрыто.
                    }
                }
            }

            // Даём writer-циклам дописать кадры server_shutdown.
            await Task.Delay(150).ConfigureAwait(false);
        }

        _log.Info($"relay: stopped (connections={_totalConnections}, frames={_totalFrames}, forwardedBytes={_totalBytesForwarded})");
    }

    /// <summary>Принудительно закрывает комнату релея (например, после DELETE/истечения TTL в реестре мастера).</summary>
    /// <param name="code">Код комнаты.</param>
    /// <param name="reason">Причина для relay_error.</param>
    public void CloseRoom(string code, string reason)
    {
        RelayRoom? room;
        List<RelayClient> clients;
        lock (_lock)
        {
            if (!_rooms.Remove(code, out room))
            {
                return;
            }

            clients = new List<RelayClient>(room.Clients.Values);
            room.Clients.Clear();
        }

        _log.Info($"relay: closing room={code} ({reason}): host + {clients.Count} client(s)");
        var frame = RelayErrorFrame(reason);
        try
        {
            room.Host.TrySend(frame);
            room.Host.CompleteSending();
        }
        catch (Exception)
        {
            // Подключение уже закрыто.
        }

        foreach (var client in clients)
        {
            try
            {
                client.Connection.TrySend(frame);
                client.Connection.CompleteSending();
            }
            catch (Exception)
            {
                // Подключение уже закрыто.
            }
        }
    }

    private void OnRegistryRoomRemoved(string code, string reason)
    {
        CloseRoom(code, reason);
    }

    private async Task AcceptLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                var listener = _listener ?? throw new ObjectDisposedException(nameof(RelayServer));
                client = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException ex)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                _log.Warn($"relay: accept failed: {ex.SocketErrorCode}");
                continue;
            }
            catch (Exception ex)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                _log.Warn($"relay: accept failed: {ex.Message}");
                continue;
            }

            Interlocked.Increment(ref _totalConnections);
            _ = Task.Run(() => HandleConnectionAsync(client));
        }
    }

    private async Task HandleConnectionAsync(TcpClient tcp)
    {
        RelayConnection? connection = null;
        RelayRoom? room = null;
        RelayClient? client = null;
        var isHost = false;
        try
        {
            connection = new RelayConnection(tcp);
            var remote = connection.Remote;

            byte[] first;
            using (var handshakeCts = CancellationTokenSource.CreateLinkedTokenSource(connection.Token))
            {
                handshakeCts.CancelAfter(TimeSpan.FromSeconds(_config.HandshakeTimeoutSeconds));
                try
                {
                    first = await RelayFraming.ReadFrameAsync(connection.Stream, RelayFraming.MaxFrameBytes, handshakeCts.Token).ConfigureAwait(false);
                }
                catch (FrameTooLargeException)
                {
                    _log.Warn($"relay: oversize handshake frame from {remote}");
                    connection.TrySend(RelayErrorFrame("frame_too_large"));
                    return;
                }
                catch (OperationCanceledException)
                {
                    _log.Verbose($"relay: handshake timeout/closed from {remote}");
                    return;
                }
                catch (Exception)
                {
                    return;
                }
            }

            connection.Touch();
            Interlocked.Increment(ref _totalFrames);
            if (!WireJson.TryParseJsonObject(first, out var firstDocument))
            {
                _log.Verbose($"relay: malformed handshake JSON from {remote}");
                connection.TrySend(RelayErrorFrame("invalid_json"));
                return;
            }

            using (firstDocument)
            {
                var root = firstDocument!.RootElement;
                var type = WireJson.GetString(root, "type");
                if (type == "relay_register")
                {
                    var code = RoomRegistry.NormalizeCode(WireJson.GetString(root, "room"));
                    var token = WireJson.GetString(root, "token") ?? string.Empty;
                    if (code == null)
                    {
                        connection.TrySend(RelayErrorFrame("invalid_room"));
                        return;
                    }

                    if (_registry != null)
                    {
                        var auth = _registry.ValidateRelay(code, token);
                        if (auth == RelayAuthResult.NotFound)
                        {
                            _log.Verbose($"relay: register rejected (unknown/expired room {code}) from {remote}");
                            connection.TrySend(RelayErrorFrame("room_not_found"));
                            return;
                        }

                        if (auth == RelayAuthResult.InvalidToken)
                        {
                            _log.Warn($"relay: register rejected (bad relay token) room={code} from {remote}");
                            connection.TrySend(RelayErrorFrame("invalid_token"));
                            return;
                        }
                    }
                    else if (string.IsNullOrEmpty(token))
                    {
                        connection.TrySend(RelayErrorFrame("invalid_token"));
                        return;
                    }

                    RelayRoom? registered = null;
                    string? registerError = null;
                    lock (_lock)
                    {
                        if (_rooms.ContainsKey(code))
                        {
                            registerError = "room_already_registered";
                        }
                        else if (_rooms.Count >= _config.MaxRooms)
                        {
                            registerError = "server_full";
                        }
                        else
                        {
                            registered = new RelayRoom(code, connection);
                            _rooms[code] = registered;
                        }
                    }

                    if (registerError != null)
                    {
                        _log.Verbose($"relay: register rejected ({registerError}) room={code} from {remote}");
                        connection.TrySend(RelayErrorFrame(registerError));
                        return;
                    }

                    var hostRoom = registered!;
                    room = hostRoom;
                    isHost = true;
                    if (!connection.TrySend(WireJson.Serialize(new { type = "relay_registered", room = code })))
                    {
                        return;
                    }

                    _log.Info($"relay: host registered room={code} from {remote}");
                    await HostLoopAsync(connection, hostRoom).ConfigureAwait(false);
                }
                else if (type == "relay_join")
                {
                    var code = RoomRegistry.NormalizeCode(WireJson.GetString(root, "room"));
                    var name = RoomRegistry.SanitizeText(WireJson.GetString(root, "name"), RoomRegistry.MaxClientNameLength, "Player");
                    if (code == null)
                    {
                        connection.TrySend(RelayErrorFrame("room_not_found"));
                        return;
                    }

                    RelayRoom? joinedRoom = null;
                    RelayClient? joinedClient = null;
                    string? joinError = null;
                    lock (_lock)
                    {
                        if (!_rooms.TryGetValue(code, out var existing) || existing.Host.IsFinished)
                        {
                            joinError = "room_not_found";
                        }
                        else if (existing.Clients.Count >= _config.MaxClientsPerRoom)
                        {
                            joinError = "room_full";
                        }
                        else
                        {
                            joinedRoom = existing;
                            var connId = existing.NextConnId++;
                            joinedClient = new RelayClient(connId, name, connection);
                            existing.Clients[connId] = joinedClient;
                        }
                    }

                    if (joinError != null)
                    {
                        _log.Verbose($"relay: join rejected ({joinError}) room={code} from {remote}");
                        connection.TrySend(RelayErrorFrame(joinError));
                        return;
                    }

                    room = joinedRoom;
                    client = joinedClient;
                    if (!connection.TrySend(WireJson.Serialize(new { type = "relay_joined", connId = client!.ConnId, room = room!.Code })))
                    {
                        return;
                    }

                    _log.Info($"relay: client #{client.ConnId} '{client.Name}' joined room={room.Code} from {remote}");
                    var peerJoined = WireJson.Serialize(new { type = "relay_peer", connId = client.ConnId, @event = EventJoined, name = client.Name });
                    if (!room.Host.TrySend(peerJoined))
                    {
                        room.Host.Abort();
                    }

                    await ClientLoopAsync(connection, room, client).ConfigureAwait(false);
                }
                else
                {
                    _log.Verbose($"relay: unexpected first frame type '{type}' from {remote}");
                    connection.TrySend(RelayErrorFrame("expected_register_or_join"));
                }
            }
        }
        catch (Exception ex)
        {
            _log.Warn($"relay: connection error: {ex.Message}");
        }
        finally
        {
            if (connection != null)
            {
                try
                {
                    CleanupConnection(connection, room, client, isHost);
                }
                catch (Exception ex)
                {
                    _log.Warn($"relay: cleanup error: {ex.Message}");
                }

                try
                {
                    await connection.CloseAsync().ConfigureAwait(false);
                }
                catch (Exception)
                {
                    // Сокет уже закрыт.
                }
            }
        }
    }

    private async Task HostLoopAsync(RelayConnection connection, RelayRoom room)
    {
        while (!connection.Token.IsCancellationRequested)
        {
            byte[] payload;
            try
            {
                payload = await RelayFraming.ReadFrameAsync(connection.Stream, RelayFraming.MaxFrameBytes, connection.Token).ConfigureAwait(false);
            }
            catch (FrameTooLargeException)
            {
                _log.Warn($"relay: oversize frame from host room={room.Code}; closing host connection");
                connection.TrySend(RelayErrorFrame("frame_too_large"));
                break;
            }
            catch (Exception)
            {
                break;
            }

            connection.Touch();
            Interlocked.Increment(ref _totalFrames);
            if (!WireJson.TryParseJsonObject(payload, out var document))
            {
                _log.Warn($"relay: malformed JSON from host room={room.Code}; closing host connection");
                break;
            }

            var closeHost = false;
            using (document)
            {
                var root = document!.RootElement;
                var type = WireJson.GetString(root, "type");
                if (type == "relay_to_client")
                {
                    var connId = WireJson.GetInt(root, "connId");
                    var data = WireJson.GetString(root, "data");
                    if (connId == null || data == null)
                    {
                        _log.Warn($"relay: malformed relay_to_client from host room={room.Code}; closing host connection");
                        closeHost = true;
                    }
                    else
                    {
                        var raw = Encoding.UTF8.GetBytes(data);
                        if (raw.Length > RelayFraming.MaxFrameBytes)
                        {
                            _log.Warn($"relay: relay_to_client payload exceeds limit room={room.Code}; frame dropped");
                            continue;
                        }

                        var target = FindClient(room, connId.Value);
                        if (target == null)
                        {
                            _log.Verbose($"relay: relay_to_client unknown connId={connId.Value} room={room.Code}");
                            continue;
                        }

                        Interlocked.Add(ref _totalBytesForwarded, raw.Length);
                        if (!target.Connection.TrySend(raw))
                        {
                            _log.Warn($"relay: client #{connId.Value} send queue is full/closed room={room.Code}; dropping client");
                            target.Connection.Abort();
                        }
                    }
                }
                else if (type == "relay_broadcast")
                {
                    var data = WireJson.GetString(root, "data");
                    if (data == null)
                    {
                        _log.Warn($"relay: malformed relay_broadcast from host room={room.Code}; closing host connection");
                        closeHost = true;
                    }
                    else
                    {
                        var raw = Encoding.UTF8.GetBytes(data);
                        if (raw.Length > RelayFraming.MaxFrameBytes)
                        {
                            _log.Warn($"relay: relay_broadcast payload exceeds limit room={room.Code}; frame dropped");
                            continue;
                        }

                        List<RelayClient> clients;
                        lock (_lock)
                        {
                            clients = new List<RelayClient>(room.Clients.Values);
                        }

                        foreach (var target in clients)
                        {
                            if (!target.Connection.TrySend(raw))
                            {
                                _log.Warn($"relay: client #{target.ConnId} send queue is full/closed room={room.Code}; dropping client");
                                target.Connection.Abort();
                            }
                        }

                        Interlocked.Add(ref _totalBytesForwarded, (long)raw.Length * clients.Count);
                    }
                }
                else
                {
                    _log.Warn($"relay: unknown frame type '{type}' from host room={room.Code}; closing host connection");
                    closeHost = true;
                }
            }

            if (closeHost)
            {
                break;
            }
        }
    }

    private async Task ClientLoopAsync(RelayConnection connection, RelayRoom room, RelayClient client)
    {
        while (!connection.Token.IsCancellationRequested)
        {
            byte[] payload;
            try
            {
                payload = await RelayFraming.ReadFrameAsync(connection.Stream, RelayFraming.MaxFrameBytes, connection.Token).ConfigureAwait(false);
            }
            catch (FrameTooLargeException)
            {
                _log.Warn($"relay: oversize frame from client #{client.ConnId} room={room.Code}; closing client connection");
                connection.TrySend(RelayErrorFrame("frame_too_large"));
                break;
            }
            catch (Exception)
            {
                break;
            }

            connection.Touch();
            Interlocked.Increment(ref _totalFrames);
            if (!WireJson.TryParseJson(payload, out var document))
            {
                _log.Warn($"relay: malformed JSON from client #{client.ConnId} room={room.Code}; closing client connection");
                break;
            }

            document?.Dispose();
            var rawFrameJson = Encoding.UTF8.GetString(payload);
            var forwarded = WireJson.Serialize(new { type = "relay_from_client", connId = client.ConnId, data = rawFrameJson });
            Interlocked.Add(ref _totalBytesForwarded, payload.Length);
            if (!room.Host.TrySend(forwarded))
            {
                _log.Verbose($"relay: host send queue full/closed room={room.Code}; aborting host");
                room.Host.Abort();
                break;
            }
        }
    }

    private void CleanupConnection(RelayConnection connection, RelayRoom? room, RelayClient? client, bool isHost)
    {
        if (isHost && room != null)
        {
            List<RelayClient> clients = new();
            var removed = false;
            lock (_lock)
            {
                if (_rooms.TryGetValue(room.Code, out var current) && ReferenceEquals(current, room))
                {
                    _rooms.Remove(room.Code);
                    clients.AddRange(current.Clients.Values);
                    current.Clients.Clear();
                    removed = true;
                }
            }

            if (removed)
            {
                _log.Info($"relay: host left room={room.Code}; closing {clients.Count} client(s)");
                var frame = RelayErrorFrame("host_disconnected");
                foreach (var entry in clients)
                {
                    entry.Connection.TrySend(frame);
                    entry.Connection.CompleteSending();
                }
            }

            return;
        }

        if (client != null && room != null)
        {
            RelayConnection? hostToNotify = null;
            var removed = false;
            lock (_lock)
            {
                if (_rooms.TryGetValue(room.Code, out var current) && ReferenceEquals(current, room) &&
                    current.Clients.TryGetValue(client.ConnId, out var entry) && ReferenceEquals(entry, client))
                {
                    current.Clients.Remove(client.ConnId);
                    removed = true;
                    hostToNotify = current.Host;
                }
            }

            if (removed && hostToNotify != null)
            {
                _log.Info($"relay: client #{client.ConnId} '{client.Name}' left room={room.Code}");
                var peerLeft = WireJson.Serialize(new { type = "relay_peer", connId = client.ConnId, @event = EventLeft, name = client.Name });
                if (!hostToNotify.TrySend(peerLeft))
                {
                    hostToNotify.Abort();
                }
            }
        }
    }

    private RelayClient? FindClient(RelayRoom room, int connId)
    {
        lock (_lock)
        {
            return room.Clients.TryGetValue(connId, out var client) ? client : null;
        }
    }

    private void SweepIdleConnections()
    {
        if (_config.IdleTimeoutSeconds <= 0)
        {
            return;
        }

        var cutoff = Environment.TickCount64 - (long)(_config.IdleTimeoutSeconds * 1000);
        var stale = new List<RelayConnection>();
        lock (_lock)
        {
            foreach (var room in _rooms.Values)
            {
                if (room.Host.LastActivityMs < cutoff)
                {
                    stale.Add(room.Host);
                }

                foreach (var client in room.Clients.Values)
                {
                    if (client.Connection.LastActivityMs < cutoff)
                    {
                        stale.Add(client.Connection);
                    }
                }
            }
        }

        foreach (var connection in stale)
        {
            _log.Info($"relay: idle timeout ({_config.IdleTimeoutSeconds:0.#}s), closing {connection.Remote}");
            connection.CompleteSending();
        }
    }

    private static byte[] RelayErrorFrame(string message)
    {
        return WireJson.Serialize(new { type = "relay_error", message });
    }

    private sealed class RelayRoom
    {
        public RelayRoom(string code, RelayConnection host)
        {
            Code = code;
            Host = host;
        }

        public string Code { get; }

        public RelayConnection Host { get; }

        public Dictionary<int, RelayClient> Clients { get; } = new();

        public int NextConnId { get; set; } = 1;
    }

    private sealed class RelayClient
    {
        public RelayClient(int connId, string name, RelayConnection connection)
        {
            ConnId = connId;
            Name = name;
            Connection = connection;
        }

        public int ConnId { get; }

        public string Name { get; }

        public RelayConnection Connection { get; }
    }
}

/// <summary>Одно TCP-подключение релея с очередью исходящих кадров и одним writer-циклом.</summary>
internal sealed class RelayConnection
{
    private const int SendQueueCapacity = 512;
    private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(5);

    private readonly TcpClient _client;
    private readonly NetworkStream _stream;
    private readonly Channel<byte[]> _sendQueue;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _writerTask;
    private int _aborted;
    private long _lastActivityMs;

    public RelayConnection(TcpClient client)
    {
        _client = client;
        _client.NoDelay = true;
        _stream = client.GetStream();
        Remote = client.Client.RemoteEndPoint?.ToString() ?? "?";
        _lastActivityMs = Environment.TickCount64;
        _sendQueue = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(SendQueueCapacity)
        {
            SingleReader = true,
            SingleWriter = false,
            FullMode = BoundedChannelFullMode.Wait,
        });
        _writerTask = Task.Run(WriterLoopAsync);
    }

    public string Remote { get; }

    public NetworkStream Stream => _stream;

    public CancellationToken Token => _cts.Token;

    public long LastActivityMs => Interlocked.Read(ref _lastActivityMs);

    public bool IsFinished => Volatile.Read(ref _aborted) != 0 || _writerTask.IsCompleted;

    public void Touch()
    {
        Interlocked.Exchange(ref _lastActivityMs, Environment.TickCount64);
    }

    /// <summary>Ставит payload (без заголовка длины) в очередь на отправку. false — очередь переполнена/закрыта.</summary>
    public bool TrySend(byte[] payload)
    {
        if (IsFinished)
        {
            return false;
        }

        return _sendQueue.Writer.TryWrite(payload);
    }

    /// <summary>Завершает очередь: writer дописывает уже поставленные кадры и закрывает сокет (не дольше 5 с).</summary>
    public void CompleteSending()
    {
        _sendQueue.Writer.TryComplete();
        try
        {
            _cts.CancelAfter(DrainTimeout);
        }
        catch (ObjectDisposedException)
        {
            // Уже освобождён.
        }
    }

    /// <summary>Немедленно прерывает подключение.</summary>
    public void Abort()
    {
        if (Interlocked.Exchange(ref _aborted, 1) != 0)
        {
            return;
        }

        try
        {
            _cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Уже освобождён.
        }

        _sendQueue.Writer.TryComplete();
        try
        {
            _client.Close();
        }
        catch (Exception)
        {
            // Сокет уже закрыт.
        }
    }

    /// <summary>Дожидается отправки очереди (с таймаутом) и прерывает подключение.</summary>
    public async Task CloseAsync()
    {
        CompleteSending();
        try
        {
            await _writerTask.WaitAsync(TimeSpan.FromSeconds(6)).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Таймаут/ошибка writer-цикла — ниже принудительное закрытие.
        }

        Abort();
    }

    private async Task WriterLoopAsync()
    {
        try
        {
            var reader = _sendQueue.Reader;
            while (await reader.WaitToReadAsync(_cts.Token).ConfigureAwait(false))
            {
                while (reader.TryRead(out var payload))
                {
                    var frame = RelayFraming.Frame(payload);
                    await _stream.WriteAsync(frame, _cts.Token).ConfigureAwait(false);
                }

                await _stream.FlushAsync(_cts.Token).ConfigureAwait(false);
            }

            try
            {
                await _stream.FlushAsync().ConfigureAwait(false);
            }
            catch (Exception)
            {
                // Сокет уже закрыт.
            }
        }
        catch (Exception)
        {
            // Отмена/обрыв — закрываем подключение в finally.
        }
        finally
        {
            Abort();
        }
    }
}
