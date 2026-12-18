using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using DarkSpace.Core.Arcade;
using DarkSpace.Core.Data;
using DarkSpace.Core.Minigames;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Social.DrawingBoard;

namespace DarkSpace.Core.Network.Net;

/// <summary>Состояние клиента комнаты.</summary>
public enum RoomClientState
{
    /// <summary>Клиент ещё не подключался.</summary>
    Idle = 0,

    /// <summary>Идёт подключение/ожидание <c>welcome</c>.</summary>
    Connecting = 1,

    /// <summary>Клиент в лобби (получил <c>welcome</c>).</summary>
    Lobby = 2,

    /// <summary>Игра идёт, клиент получает снимки.</summary>
    Playing = 3,

    /// <summary>Соединение закрыто/отклонено/потеряно.</summary>
    Disconnected = 4,
}

/// <summary>
/// Клиент комнаты: транспорт-независимая машина состояний поверх <see cref="IRoomLink"/>
/// (direct TCP или relay-туннель).
/// </summary>
/// <remarks>
/// <para>
/// Жизненный цикл: <c>Idle → Connecting → Lobby → Playing → Disconnected</c>. После подключения
/// отправляет <c>hello</c>, обрабатывает <c>welcome/lobby/start/snapshot/chat/ping/pong/error/
/// host_closed/reject</c>. Клиент не запускает <see cref="WorldSimulation"/>: он лишь хранит
/// последний присланный снимок и отправляет команды/сообщения хосту.
/// </para>
/// <para>
/// События приходят на фоновом потоке приёма (кроме локальных вызовов Close). UI должен
/// маршалить их в главный поток. Свойства потокобезопасны.
/// </para>
/// </remarks>
public sealed class RoomClient : IDisposable
{
    /// <summary>Таймаут ожидания <c>welcome</c> по умолчанию, мс.</summary>
    public const int DefaultConnectTimeoutMs = 10_000;

    /// <summary>Интервал автоматического пинга по умолчанию, мс.</summary>
    public const int DefaultAutoPingIntervalMs = 2000;

    /// <summary>Максимум хранимых сообщений чата в <see cref="ChatHistory"/>.</summary>
    public const int ChatHistoryLimit = 100;

    private readonly object _sync = new();
    private readonly Dictionary<long, long> _pendingPings = new();
    private readonly List<ChatServerMessage> _chatHistory = new();
    private IRoomLink? _link;
    private TaskCompletionSource<WelcomeMessage>? _welcomeTcs;
    private RoomClientState _state = RoomClientState.Idle;
    private int _localPlayerId;
    private int _slot = -1;
    private ulong _worldSeed;
    private int _runIndex;
    private int _maxPlayers;
    private string _hostName = string.Empty;
    private string _playerName = string.Empty;
    private LobbyState? _lobby;
    private SimulationSnapshot? _latestSnapshot;
    private StartMessage? _start;
    private int _pingMs;
    private double _lastRttMs;
    private long _nextPingId;
    private long _sequence;
    private long _snapshotsReceived;
    private bool _disconnectRaised;
    private string? _lastError;
    private string? _rejectReason;
    private CancellationTokenSource? _autoPingCts;
    private bool _autoPingStarted;
    private bool _hubPresenceUnsupported;
    private long _lastHubPresenceSentTicks;

    /// <summary>Создаёт клиент комнаты в состоянии <see cref="RoomClientState.Idle"/>.</summary>
    public RoomClient()
    {
    }

    /// <summary>Текущее состояние клиента.</summary>
    public RoomClientState State
    {
        get
        {
            lock (_sync)
            {
                return _state;
            }
        }
    }

    /// <summary>Подключён ли клиент (Connecting/Lobby/Playing).</summary>
    public bool IsConnected => State is RoomClientState.Connecting or RoomClientState.Lobby or RoomClientState.Playing;

    /// <summary>Назначенный хостом PlayerId (2..4) или 0 до <c>welcome</c>.</summary>
    public int LocalPlayerId
    {
        get
        {
            lock (_sync)
            {
                return _localPlayerId;
            }
        }
    }

    /// <summary>Назначенный хостом слот (1..3) или -1 до <c>welcome</c>.</summary>
    public int Slot
    {
        get
        {
            lock (_sync)
            {
                return _slot;
            }
        }
    }

    /// <summary>Мировой сид комнаты (из <c>welcome</c>/<c>start</c>).</summary>
    public ulong WorldSeed
    {
        get
        {
            lock (_sync)
            {
                return _worldSeed;
            }
        }
    }

    /// <summary>Номер смены комнаты (из <c>welcome</c>/<c>start</c>).</summary>
    public int RunIndex
    {
        get
        {
            lock (_sync)
            {
                return _runIndex;
            }
        }
    }

    /// <summary>Максимум игроков комнаты (из <c>welcome</c>/<c>lobby</c>).</summary>
    public int MaxPlayers
    {
        get
        {
            lock (_sync)
            {
                return _maxPlayers;
            }
        }
    }

    /// <summary>Имя хоста (из <c>welcome</c>).</summary>
    public string HostName
    {
        get
        {
            lock (_sync)
            {
                return _hostName;
            }
        }
    }

    /// <summary>Локальное имя, отправленное в <c>hello</c>.</summary>
    public string PlayerName
    {
        get
        {
            lock (_sync)
            {
                return _playerName;
            }
        }
    }

    /// <summary>Последнее полученное состояние лобби (или <see langword="null"/> до первого <c>lobby</c>).</summary>
    public LobbyState? Lobby
    {
        get
        {
            lock (_sync)
            {
                return _lobby;
            }
        }
    }

    /// <summary>Включён ли «Свободный доступ» хоста (из последнего <c>lobby</c>; у старых хостов — <see langword="false"/>).</summary>
    public bool FreeAccess
    {
        get
        {
            lock (_sync)
            {
                return _lobby?.FreeAccess ?? false;
            }
        }
    }

    /// <summary>
    /// Отверг ли хост сообщения <c>hub_presence</c> как неизвестные (старая версия хоста).
    /// После этого клиент перестаёт слать присутствие в хабе до нового подключения.
    /// </summary>
    public bool HubPresenceUnsupported
    {
        get
        {
            lock (_sync)
            {
                return _hubPresenceUnsupported;
            }
        }
    }

    /// <summary>Последний декодированный снимок мира (или <see langword="null"/>).</summary>
    public SimulationSnapshot? LatestSnapshot
    {
        get
        {
            lock (_sync)
            {
                return _latestSnapshot;
            }
        }
    }

    /// <summary>Индекс стартового контракта из сообщения <c>start</c> (или <see langword="null"/>).</summary>
    public int? InitialMissionOfferIndex
    {
        get
        {
            lock (_sync)
            {
                return _start?.InitialMissionOfferIndex;
            }
        }
    }

    /// <summary>Режим полёта общего корабля из <c>start</c>. До старта и со старым хостом — EliteAligned.</summary>
    public FlightMode FlightMode
    {
        get
        {
            lock (_sync)
            {
                return _start?.FlightMode ?? FlightMode.EliteAligned;
            }
        }
    }

    /// <summary>Последний измеренный клиентом RTT в миллисекундах (0 — пинг ещё не приходил).</summary>
    public int PingMs
    {
        get
        {
            lock (_sync)
            {
                return _pingMs;
            }
        }
    }

    /// <summary>Последний RTT в миллисекундах с дробной частью (для диагностики).</summary>
    public double LastRttMs
    {
        get
        {
            lock (_sync)
            {
                return _lastRttMs;
            }
        }
    }

    /// <summary>Количество принятых снимков мира.</summary>
    public long SnapshotsReceived
    {
        get
        {
            lock (_sync)
            {
                return _snapshotsReceived;
            }
        }
    }

    /// <summary>Последний текст ошибки <c>error</c> от хоста (или <see langword="null"/>).</summary>
    public string? LastError
    {
        get
        {
            lock (_sync)
            {
                return _lastError;
            }
        }
    }

    /// <summary>Код причины отказа <c>reject</c> (или <see langword="null"/>).</summary>
    public string? RejectReason
    {
        get
        {
            lock (_sync)
            {
                return _rejectReason;
            }
        }
    }

    /// <summary>Копия последних сообщений чата (до <see cref="ChatHistoryLimit"/>).</summary>
    public IReadOnlyList<ChatServerMessage> ChatHistory
    {
        get
        {
            lock (_sync)
            {
                return _chatHistory.ToArray();
            }
        }
    }

    /// <summary>Таймаут ожидания <c>welcome</c> в миллисекундах.</summary>
    public int ConnectTimeoutMs { get; set; } = DefaultConnectTimeoutMs;

    /// <summary>Интервал автоматического пинга в миллисекундах (0 — отключить).</summary>
    public int AutoPingIntervalMs { get; set; } = DefaultAutoPingIntervalMs;

    /// <summary>Событие получения/обновления лобби.</summary>
    public event Action<LobbyState>? LobbyChanged;

    /// <summary>Событие старта игры хостом (сообщение <c>start</c>).</summary>
    public event Action<StartMessage>? GameStarted;

    /// <summary>Событие получения нового снимка мира.</summary>
    public event Action<SimulationSnapshot>? SnapshotReceived;

    /// <summary>Событие широковещательного чата от хоста.</summary>
    public event Action<ChatServerMessage>? ChatReceived;

    /// <summary>Событие широковещательного пинг-маркера от хоста (проверенный пинг любого игрока, включая локального).</summary>
    public event Action<PingMarkerMessage>? PingMarkerReceived;

    /// <summary>Событие проверенного присутствия игрока в хабе станции (включая <c>Left=true</c>).</summary>
    public event Action<HubPresenceEvent>? HubPresenceReceived;

    /// <summary>Событие выхода игрока из хаба станции (удаление его аватара).</summary>
    public event Action<HubPresenceEvent>? HubPresenceLeft;

    /// <summary>Событие хост-авторитетного состояния аркадного стола в буфете.</summary>
    public event Action<ArcadeStateMessage>? ArcadeStateReceived;

    /// <summary>Событие итога завершённого аркадного матча.</summary>
    public event Action<ArcadeResultMessage>? ArcadeResultReceived;

    /// <summary>Событие хост-авторитетного снимка стенной доски буфета.</summary>
    public event Action<DrawingBoardStateMessage>? DrawingBoardStateReceived;

    /// <summary>Событие закрытия/отказа/потери соединения (причина).</summary>
    public event Action<string>? Disconnected;

    /// <summary>Событие сообщения <c>error</c> от хоста.</summary>
    public event Action<ErrorMessage>? ErrorReceived;

    /// <summary>Событие отказа <c>reject</c> после <c>hello</c>.</summary>
    public event Action<RejectMessage>? Rejected;

    /// <summary>Событие получения <c>pong</c> (эхо метки <c>t</c>).</summary>
    public event Action<long>? PongReceived;

    /// <summary>Событие получения <c>host_closed</c> от хоста.</summary>
    public event Action? HostClosed;

    /// <summary>Событие изменения состояния клиента.</summary>
    public event Action<RoomClientState>? StateChanged;

    /// <summary>Подключается напрямую к TCP-хосту и выполняет handshake <c>hello</c>/<c>welcome</c>.</summary>
    /// <param name="host">Адрес хоста.</param>
    /// <param name="port">TCP-порт хоста (стандартный — <see cref="NetDefaults.DirectPort"/> = 27502).</param>
    /// <param name="playerName">Желаемое имя игрока.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Задача, завершающаяся после получения <c>welcome</c>.</returns>
    public Task ConnectDirect(string host, int port, string playerName, CancellationToken cancellationToken = default)
        => ConnectDirectAsync(host, port, playerName, string.Empty, cancellationToken);

    /// <summary>Асинхронно подключается напрямую к TCP-хосту (с кодом комнаты в <c>hello</c>).</summary>
    /// <param name="host">Адрес хоста.</param>
    /// <param name="port">TCP-порт хоста.</param>
    /// <param name="playerName">Желаемое имя игрока.</param>
    /// <param name="roomCode">Код комнаты для поля <c>roomCode</c> (в direct-режиме информационный).</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public async Task ConnectDirectAsync(
        string host,
        int port,
        string playerName,
        string roomCode = "",
        CancellationToken cancellationToken = default)
    {
        EnsureNotConnected();
        DirectRoomLink link = await DirectRoomLink.ConnectAsync(host, port, cancellationToken).ConfigureAwait(false);
        await AttachAndHandshakeAsync(link, playerName, roomCode, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Подключается к комнате через relay-туннель (протокол <c>relay_join</c>).</summary>
    /// <param name="relayHost">Адрес relay.</param>
    /// <param name="relayPort">TCP-порт relay (стандартный — <see cref="NetDefaults.RelayPort"/> = 27501).</param>
    /// <param name="roomCode">Код комнаты.</param>
    /// <param name="playerName">Желаемое имя игрока.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public Task ConnectRelay(
        string relayHost,
        int relayPort,
        string roomCode,
        string playerName,
        CancellationToken cancellationToken = default)
        => ConnectRelayAsync(relayHost, relayPort, roomCode, playerName, cancellationToken);

    /// <summary>Асинхронно подключается к комнате через relay-туннель.</summary>
    /// <param name="relayHost">Адрес relay.</param>
    /// <param name="relayPort">TCP-порт relay.</param>
    /// <param name="roomCode">Код комнаты.</param>
    /// <param name="playerName">Желаемое имя игрока.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    public async Task ConnectRelayAsync(
        string relayHost,
        int relayPort,
        string roomCode,
        string playerName,
        CancellationToken cancellationToken = default)
    {
        EnsureNotConnected();
        RelayClientConnector link = await RelayClientConnector
            .ConnectAsync(relayHost, relayPort, roomCode, playerName, cancellationToken)
            .ConfigureAwait(false);
        await AttachAndHandshakeAsync(link, playerName, roomCode, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Подключает клиент поверх готового <see cref="IRoomLink"/> (например, собственного транспорта
    /// или тестовой заглушки), отправляет <c>hello</c> и ждёт <c>welcome</c>.
    /// </summary>
    /// <param name="link">Открытая ссылка на комнату.</param>
    /// <param name="playerName">Желаемое имя игрока.</param>
    /// <param name="roomCode">Код комнаты для поля <c>roomCode</c>.</param>
    /// <param name="cancellationToken">Токен отмены.</param>
    /// <returns>Задача, завершающаяся после получения <c>welcome</c>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="link"/> равен <see langword="null"/>.</exception>
    public Task ConnectLinkAsync(
        IRoomLink link,
        string playerName,
        string roomCode = "",
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(link);
        EnsureNotConnected();
        return AttachAndHandshakeAsync(link, playerName, roomCode, cancellationToken);
    }

    /// <summary>Возвращает следующий монотонный номер последовательности команд (с 0).</summary>
    public long NextSequence() => Interlocked.Increment(ref _sequence) - 1;

    /// <summary>
    /// Отправляет игровую команду хосту. <c>PlayerId</c> принудительно заменяется на
    /// <see cref="LocalPlayerId"/>; <c>Sequence</c> сохраняется как задан в команде.
    /// </summary>
    /// <param name="command">Команда.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="command"/> равен <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">Клиент ещё не получил <c>welcome</c> или отключён.</exception>
    public void SubmitCommand(IGameCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        int playerId;
        lock (_sync)
        {
            if (_state is RoomClientState.Idle or RoomClientState.Connecting or RoomClientState.Disconnected
                || _localPlayerId <= 0)
            {
                throw new InvalidOperationException("Клиент не подключён к комнате.");
            }

            playerId = _localPlayerId;
        }

        IGameCommand normalized = NetCommandHelper.WithPlayerId(command, playerId);
        string encoded = CommandCodec.Encode(normalized);
        SendRaw(new CommandMessage(encoded));
    }

    /// <summary>Отправляет команду, созданную фабрикой по номеру из <see cref="NextSequence"/>.</summary>
    /// <param name="factory">Фабрика команды.</param>
    public void SubmitCommand(Func<long, IGameCommand> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        SubmitCommand(factory(NextSequence()));
    }

    /// <summary>Отправляет готовность в лобби.</summary>
    /// <param name="ready">Готовность.</param>
    public void SendReady(bool ready) => SendRaw(new ReadyMessage(ready));

    /// <summary>Отправляет выбранную роль в лобби (проверяется хостом).</summary>
    /// <param name="role">Роль.</param>
    public void SendRole(NetRole role) => SendRaw(new RoleMessage(NetRoleParser.ToWire(role)));

    /// <summary>Отправляет роль строкой wire-контракта (например, из UI).</summary>
    /// <param name="role">Строковое имя роли.</param>
    public void SendRole(string role) => SendRaw(new RoleMessage(role ?? string.Empty));

    /// <summary>Отправляет сообщение чата хосту (совместимый общий канал).</summary>
    /// <param name="text">Текст сообщения.</param>
    public void SendChat(string text) => SendRaw(new ChatClientMessage(text ?? string.Empty));

    /// <summary>Отправляет сообщение чата хосту с аддитивными полями канала/получателя.</summary>
    /// <param name="text">Текст сообщения.</param>
    /// <param name="channel">Сетевое имя канала (<c>general/crew/local/direct</c>) или <see langword="null"/> для общего.</param>
    /// <param name="toName">Имя получателя для личного сообщения.</param>
    public void SendChat(string text, string? channel, string? toName = null)
    {
        if (string.IsNullOrEmpty(channel))
        {
            SendRaw(new ChatClientMessage(text ?? string.Empty));
            return;
        }

        SendRaw(new ChatClientMessage(text ?? string.Empty, channel, toName));
    }

    /// <summary>
    /// Отправляет пинг-маркер хосту (host-authoritative: хост проверит поля, троттлинг и
    /// разошлёт <see cref="PingMarkerMessage"/> всем, включая отправителя).
    /// </summary>
    /// <param name="kind">Тип пинга.</param>
    /// <param name="position">Позиция в AU (обычно позиция корабля из снимка).</param>
    /// <param name="targetBodyIndex">Индекс цели-тела (<c>-2</c> — станция, <c>-1</c> — нет).</param>
    /// <param name="simTime">Модельное время снимка отправителя, секунды.</param>
    /// <param name="id">Необязательный номер пинга (0 — хост назначит свой).</param>
    public void SendPingMarker(PingMarkerKind kind, Vector3D position, int targetBodyIndex, double simTime, long id = 0)
    {
        SendRaw(new PingMarkerClientMessage(
            PingMarkerCatalog.ToWire(kind),
            position.X,
            position.Y,
            position.Z,
            targetBodyIndex,
            simTime,
            id));
    }

    /// <summary>
    /// Отправляет присутствие локального игрока в хабе станции (host-authoritative: хост
    /// проверит поля, троттлинг 10 Гц и разошлёт всем). Отправляется только в фазе
    /// <see cref="RoomClientState.Playing"/>.
    /// </summary>
    /// <param name="x">Координата X в метрах локального пространства хаба.</param>
    /// <param name="y">Координата Y в метрах.</param>
    /// <param name="z">Координата Z в метрах.</param>
    /// <param name="yaw">Поворот вокруг вертикальной оси, радианы.</param>
    /// <param name="anim">Идентификатор анимации/эмоции из белого списка.</param>
    /// <param name="id">Необязательный номер обновления (0 — хост назначит свой).</param>
    /// <returns><see langword="true"/>, если сообщение поставлено в отправку.</returns>
    public bool SendHubPresence(float x, float y, float z, float yaw, string anim, long id = 0)
        => SendHubPresenceCore(x, y, z, yaw, anim, id, left: false);

    /// <summary>
    /// Сообщает хосту, что локальный игрок покинул хаб станции (удаление аватара у остальных).
    /// </summary>
    /// <returns><see langword="true"/>, если сообщение поставлено в отправку.</returns>
    public bool SendHubPresenceLeft() => SendHubPresenceCore(0.0, 0.0, 0.0, 0.0, string.Empty, 0, left: true);

    private bool SendHubPresenceCore(double x, double y, double z, double yaw, string anim, long id, bool left)
    {
        lock (_sync)
        {
            if (_state != RoomClientState.Playing || _hubPresenceUnsupported)
            {
                return false;
            }

            _lastHubPresenceSentTicks = Stopwatch.GetTimestamp();
        }

        try
        {
            SendRaw(new HubPresenceClientMessage(x, y, z, yaw, anim ?? string.Empty, id, left));
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Просит хоста создать аркадный стол в буфете (доступно в фазе <see cref="RoomClientState.Playing"/>).</summary>
    /// <param name="kind">Вид игры.</param>
    /// <param name="maxSeats">Максимум мест (2..4).</param>
    /// <param name="tableId">Желаемый идентификатор стола (пусто — хост назначит сам).</param>
    /// <returns><see langword="true"/>, если сообщение поставлено в отправку.</returns>
    public bool SendArcadeCreate(ArcadeGameKind kind, int maxSeats = ArcadeTableRules.MaxSeats, string tableId = "")
        => TrySendArcade(new ArcadeCreateClientMessage(
            ArcadeTableRules.KindToWire(kind),
            ArcadeTableRules.ClampMaxSeats(maxSeats),
            tableId ?? string.Empty));

    /// <summary>Занимает место или становится наблюдателем за аркадным столом.</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <param name="observe">Только наблюдать.</param>
    /// <returns><see langword="true"/>, если сообщение поставлено в отправку.</returns>
    public bool SendArcadeJoin(string tableId, bool observe = false)
        => TrySendArcade(new ArcadeJoinClientMessage(tableId ?? string.Empty, observe));

    /// <summary>Покидает аркадный стол.</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <returns><see langword="true"/>, если сообщение поставлено в отправку.</returns>
    public bool SendArcadeLeave(string tableId)
        => TrySendArcade(new ArcadeLeaveClientMessage(tableId ?? string.Empty));

    /// <summary>Отправляет игровой ввод/готовность за аркадным столом.</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <param name="action">Действие ввода.</param>
    /// <param name="value">Первый числовой аргумент.</param>
    /// <param name="value2">Второй числовой аргумент.</param>
    /// <returns><see langword="true"/>, если сообщение поставлено в отправку.</returns>
    public bool SendArcadeInput(string tableId, ArcadeInputAction action, double value = 0.0, double value2 = 0.0)
        => TrySendArcade(new ArcadeInputClientMessage(tableId ?? string.Empty, (int)action, value, value2));

    /// <summary>Голосует за реванш после завершённого матча.</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <returns><see langword="true"/>, если сообщение поставлено в отправку.</returns>
    public bool SendArcadeRematch(string tableId)
        => TrySendArcade(new ArcadeRematchClientMessage(tableId ?? string.Empty));

    /// <summary>
    /// Отправляет хосту действие над стенной доской буфета (мазок/очистка/отмена).
    /// </summary>
    /// <param name="actionWire">Строка действия <see cref="DrawingBoardActionCodec"/>.</param>
    /// <param name="revision">Ревизия доски на стороне клиента (диагностика).</param>
    /// <returns><see langword="true"/>, если сообщение поставлено в отправку.</returns>
    public bool SendDrawingBoardAction(string actionWire, int revision = 0)
    {
        if (string.IsNullOrWhiteSpace(actionWire) || actionWire.Length > DrawingBoardActionCodec.MaxWireLength)
        {
            return false;
        }

        return TrySendArcade(new DrawingBoardSubmitClientMessage(actionWire, revision));
    }

    /// <summary>
    /// Просит хоста прислать текущий снимок стенной доски буфета (панель открылась позже старта).
    /// </summary>
    /// <returns><see langword="true"/>, если запрос поставлен в отправку.</returns>
    public bool SendDrawingBoardRequest()
        => TrySendArcade(new DrawingBoardRequestClientMessage());

    private bool TrySendArcade(NetMessage message)
    {
        lock (_sync)
        {
            if (_state != RoomClientState.Playing)
            {
                return false;
            }
        }

        try
        {
            SendRaw(message);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Отправляет <c>ping</c> и запоминает метку для расчёта RTT.</summary>
    /// <returns>Метка <c>t</c>, которая вернётся в <c>pong</c>.</returns>
    public long SendPing()
    {
        long t = Interlocked.Increment(ref _nextPingId);
        lock (_sync)
        {
            if (_state == RoomClientState.Disconnected || _link is null)
            {
                throw new InvalidOperationException("Клиент не подключён к комнате.");
            }

            _pendingPings[t] = Stopwatch.GetTimestamp();
            if (_pendingPings.Count > 64)
            {
                _pendingPings.Clear();
                _pendingPings[t] = Stopwatch.GetTimestamp();
            }
        }

        SendRaw(new PingMessage(t));
        return t;
    }

    /// <summary>Закрывает соединение локально (с событием <see cref="Disconnected"/> с причиной <c>local_close</c>).</summary>
    public void Close()
    {
        IRoomLink? link;
        lock (_sync)
        {
            link = _link;
        }

        try
        {
            link?.Close();
        }
        catch (Exception)
        {
            // Локальное закрытие не должно бросать наружу.
        }

        RaiseDisconnected("local_close");
    }

    /// <inheritdoc />
    public void Dispose() => Close();

    private void EnsureNotConnected()
    {
        lock (_sync)
        {
            if (_state is RoomClientState.Connecting or RoomClientState.Lobby or RoomClientState.Playing)
            {
                throw new InvalidOperationException("Клиент уже подключён. Создайте новый RoomClient или закройте текущий.");
            }
        }
    }

    private async Task AttachAndHandshakeAsync(
        IRoomLink link,
        string playerName,
        string roomCode,
        CancellationToken cancellationToken)
    {
        var tcs = new TaskCompletionSource<WelcomeMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_sync)
        {
            ResetLocked();
            _playerName = playerName ?? string.Empty;
            _link = link;
            _state = RoomClientState.Connecting;
            _welcomeTcs = tcs;
        }

        link.FrameReceived += OnLinkFrame;
        link.Closed += OnLinkClosed;
        RaiseStateChanged(RoomClientState.Connecting);

        try
        {
            string helloJson = NetMessageCodec.Encode(new HelloMessage(
                NetDefaults.ProtocolVersion,
                playerName ?? string.Empty,
                roomCode ?? string.Empty));
            link.SendJson(helloJson);
        }
        catch
        {
            link.FrameReceived -= OnLinkFrame;
            link.Closed -= OnLinkClosed;
            link.Close();
            RaiseDisconnected("connect_failed");
            throw;
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        int timeoutMs = ConnectTimeoutMs > 0 ? ConnectTimeoutMs : DefaultConnectTimeoutMs;
        timeoutCts.CancelAfter(timeoutMs);
        try
        {
            await tcs.Task.WaitAsync(timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            link.FrameReceived -= OnLinkFrame;
            link.Closed -= OnLinkClosed;
            link.Close();
            RaiseDisconnected("timeout");
            throw new TimeoutException("Истекло время ожидания welcome от хоста.");
        }
        catch
        {
            link.FrameReceived -= OnLinkFrame;
            link.Closed -= OnLinkClosed;
            link.Close();
            RaiseDisconnected("connect_failed");
            throw;
        }

        StartAutoPing();
    }

    private void ResetLocked()
    {
        _link = null;
        _welcomeTcs = null;
        _localPlayerId = 0;
        _slot = -1;
        _worldSeed = 0;
        _runIndex = 0;
        _maxPlayers = 0;
        _hostName = string.Empty;
        _playerName = string.Empty;
        _lobby = null;
        _latestSnapshot = null;
        _start = null;
        _pingMs = 0;
        _lastRttMs = 0;
        _nextPingId = 0;
        _sequence = 0;
        _snapshotsReceived = 0;
        _disconnectRaised = false;
        _lastError = null;
        _rejectReason = null;
        _autoPingStarted = false;
        _hubPresenceUnsupported = false;
        _lastHubPresenceSentTicks = 0;
        _pendingPings.Clear();
        _chatHistory.Clear();
        CancellationTokenSource? oldAutoPing = _autoPingCts;
        _autoPingCts = null;
        if (oldAutoPing is not null)
        {
            try
            {
                oldAutoPing.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Уже освобождён.
            }
        }
    }

    private void StartAutoPing()
    {
        CancellationTokenSource? cts = null;
        lock (_sync)
        {
            if (_autoPingStarted || AutoPingIntervalMs <= 0 || _state == RoomClientState.Disconnected)
            {
                return;
            }

            _autoPingStarted = true;
            cts = new CancellationTokenSource();
            _autoPingCts = cts;
        }

        _ = Task.Run(() => AutoPingLoopAsync(cts.Token));
    }

    private async Task AutoPingLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                int interval = AutoPingIntervalMs;
                if (interval <= 0)
                {
                    break;
                }

                await Task.Delay(interval, cancellationToken).ConfigureAwait(false);
                if (!IsConnected)
                {
                    break;
                }

                SendPing();
            }
        }
        catch (OperationCanceledException)
        {
            // Нормальное завершение.
        }
        catch (InvalidOperationException)
        {
            // Соединение закрылось между проверкой и отправкой.
        }
    }

    private void OnLinkFrame(string json)
    {
        NetMessage? message;
        try
        {
            message = NetMessageCodec.Decode(json);
        }
        catch (FormatException)
        {
            return;
        }

        switch (message)
        {
            case WelcomeMessage welcome:
                HandleWelcome(welcome);
                break;
            case LobbyMessage lobby:
                HandleLobby(lobby);
                break;
            case StartMessage start:
                HandleStart(start);
                break;
            case SnapshotMessage snapshot:
                HandleSnapshot(snapshot);
                break;
            case ChatServerMessage chat:
                HandleChat(chat);
                break;
            case ChatClientMessage:
                break;
            case PingMarkerMessage marker:
                HandlePingMarker(marker);
                break;
            case PingMarkerClientMessage:
                break;
            case HubPresenceMessage presence:
                HandleHubPresence(presence);
                break;
            case HubPresenceClientMessage:
                break;
            case ArcadeStateMessage arcadeState:
                HandleArcadeState(arcadeState);
                break;
            case ArcadeResultMessage arcadeResult:
                HandleArcadeResult(arcadeResult);
                break;
            case ArcadeCreateClientMessage:
            case ArcadeJoinClientMessage:
            case ArcadeLeaveClientMessage:
            case ArcadeInputClientMessage:
            case ArcadeRematchClientMessage:
                break;
            case DrawingBoardStateMessage drawingBoardState:
                HandleDrawingBoardState(drawingBoardState);
                break;
            case DrawingBoardSubmitClientMessage:
                break;
            case DrawingBoardRequestClientMessage:
                break;
            case PingMessage ping:
                TrySendReply(new PongMessage(ping.T));
                break;
            case PongMessage pong:
                HandlePong(pong);
                break;
            case ErrorMessage error:
                HandleError(error);
                break;
            case RejectMessage reject:
                HandleReject(reject);
                break;
            case HostClosedMessage:
                HandleHostClosed();
                break;
            default:
                break;
        }
    }

    private void HandleWelcome(WelcomeMessage welcome)
    {
        TaskCompletionSource<WelcomeMessage>? tcs;
        lock (_sync)
        {
            if (_state != RoomClientState.Connecting)
            {
                return;
            }

            _localPlayerId = welcome.PlayerId;
            _slot = welcome.Slot;
            _worldSeed = welcome.WorldSeed;
            _runIndex = welcome.RunIndex;
            _maxPlayers = welcome.MaxPlayers;
            _hostName = welcome.HostName ?? string.Empty;
            _state = RoomClientState.Lobby;
            tcs = _welcomeTcs;
            _welcomeTcs = null;
        }

        tcs?.TrySetResult(welcome);
        RaiseStateChanged(RoomClientState.Lobby);
    }

    private void HandleLobby(LobbyMessage message)
    {
        LobbyState state = LobbyState.FromMessage(message);
        RoomClientState? stateChanged = null;
        lock (_sync)
        {
            _lobby = state;
            _maxPlayers = state.MaxPlayers;
            if (state.Status == RoomPhase.Playing && _state == RoomClientState.Lobby)
            {
                _state = RoomClientState.Playing;
                stateChanged = RoomClientState.Playing;
            }
        }

        if (stateChanged is RoomClientState newState)
        {
            RaiseStateChanged(newState);
        }

        LobbyChanged?.Invoke(state);
    }

    private void HandleStart(StartMessage start)
    {
        lock (_sync)
        {
            if (_start is not null || _state == RoomClientState.Disconnected)
            {
                return;
            }

            _start = start;
            _worldSeed = start.WorldSeed;
            _runIndex = start.RunIndex;
            _state = RoomClientState.Playing;
        }

        RaiseStateChanged(RoomClientState.Playing);
        GameStarted?.Invoke(start);
    }

    private void HandleSnapshot(SnapshotMessage message)
    {
        SimulationSnapshot? snapshot;
        try
        {
            snapshot = MessageCodec.DecodePayload<SimulationSnapshot>(message.Snapshot);
        }
        catch (Exception ex) when (ex is FormatException or Newtonsoft.Json.JsonException or ArgumentException)
        {
            return;
        }

        if (snapshot is null)
        {
            return;
        }

        lock (_sync)
        {
            _latestSnapshot = snapshot;
            _snapshotsReceived++;
        }

        SnapshotReceived?.Invoke(snapshot);
    }

    private void HandleChat(ChatServerMessage chat)
    {
        lock (_sync)
        {
            _chatHistory.Add(chat);
            if (_chatHistory.Count > ChatHistoryLimit)
            {
                _chatHistory.RemoveAt(0);
            }
        }

        ChatReceived?.Invoke(chat);
    }

    private void HandlePingMarker(PingMarkerMessage marker)
    {
        // Неизвестный тип или некорректная позиция от хоста/новой версии — молча игнорируем.
        if (!PingMarkerCatalog.TryParseWire(marker.Kind, out _)
            || marker.PlayerId <= 0
            || !PingMarkerRules.IsValidPosition(marker.X, marker.Y, marker.Z))
        {
            return;
        }

        PingMarkerReceived?.Invoke(marker);
    }

    private void HandleHubPresence(HubPresenceMessage message)
    {
        if (message.PlayerId <= 0 || string.IsNullOrWhiteSpace(message.Name))
        {
            return;
        }

        if (!message.Left
            && !HubPresenceRules.AreFinite(message.X, message.Y, message.Z, message.Yaw))
        {
            return;
        }

        var presence = new HubPresenceEvent(
            message.PlayerId,
            message.Slot,
            message.Name,
            message.Left ? 0.0 : HubPresenceRules.ClampCoordinate(message.X),
            message.Left ? 0.0 : HubPresenceRules.ClampCoordinate(message.Y),
            message.Left ? 0.0 : HubPresenceRules.ClampCoordinate(message.Z),
            message.Left ? 0.0 : HubPresenceRules.NormalizeYaw(message.Yaw),
            message.Left ? string.Empty : HubPresenceRules.NormalizeAnim(message.Anim),
            message.Id,
            message.Left);
        HubPresenceReceived?.Invoke(presence);
        if (presence.Left)
        {
            HubPresenceLeft?.Invoke(presence);
        }
    }

    private void HandleArcadeState(ArcadeStateMessage message)
    {
        if (string.IsNullOrWhiteSpace(message.TableId) || !ArcadeViewValidator.IsValid(message.State))
        {
            return;
        }

        if (!string.Equals(message.TableId, message.State.TableId, StringComparison.Ordinal))
        {
            return;
        }

        ArcadeStateReceived?.Invoke(message);
    }

    private void HandleDrawingBoardState(DrawingBoardStateMessage message)
    {
        if (message.State is null || !message.State.IsValid(out _))
        {
            // Битый/несовместимый снимок доски молча игнорируется: следующий снимок хоста исправит.
            return;
        }

        DrawingBoardStateReceived?.Invoke(message);
    }

    private void HandleArcadeResult(ArcadeResultMessage message)
    {
        if (!ArcadeViewValidator.IsValid(message.Result))
        {
            return;
        }

        if (!string.Equals(message.TableId, message.Result.TableId, StringComparison.Ordinal))
        {
            return;
        }

        ArcadeResultReceived?.Invoke(message);
    }

    private void HandlePong(PongMessage pong)
    {
        long receivedAt = Stopwatch.GetTimestamp();
        bool updated = false;
        double rttMs = 0;
        lock (_sync)
        {
            if (_pendingPings.Remove(pong.T, out long sentAt))
            {
                rttMs = (receivedAt - sentAt) * 1000.0 / Stopwatch.Frequency;
                _lastRttMs = rttMs;
                _pingMs = Math.Clamp((int)Math.Ceiling(rttMs), 1, 9999);
                updated = true;
            }
        }

        if (updated)
        {
            PongReceived?.Invoke(pong.T);
        }
    }

    private void HandleError(ErrorMessage error)
    {
        lock (_sync)
        {
            _lastError = error.Message;
            if (error.Message == "malformed" && _lastHubPresenceSentTicks != 0)
            {
                // Старый хост не знает тип hub_presence и отвечает error:"malformed" на каждый кадр.
                // Помечаем присутствие неподдерживаемым, чтобы не заливать сеть и чат повторами.
                double elapsedSeconds = (Stopwatch.GetTimestamp() - _lastHubPresenceSentTicks) / (double)Stopwatch.Frequency;
                if (elapsedSeconds >= 0.0 && elapsedSeconds < 2.0)
                {
                    _hubPresenceUnsupported = true;
                }
            }
        }

        ErrorReceived?.Invoke(error);
    }

    private void HandleReject(RejectMessage reject)
    {
        TaskCompletionSource<WelcomeMessage>? tcs;
        IRoomLink? link;
        lock (_sync)
        {
            _rejectReason = reject.Reason;
            tcs = _welcomeTcs;
            _welcomeTcs = null;
            link = _link;
        }

        tcs?.TrySetException(new RoomRejectedException(reject.Reason ?? string.Empty));
        Rejected?.Invoke(reject);
        RaiseDisconnected("rejected:" + reject.Reason);
        try
        {
            link?.Close();
        }
        catch (Exception)
        {
            // Соединение уже могло закрыться.
        }
    }

    private void HandleHostClosed()
    {
        HostClosed?.Invoke();
        IRoomLink? link;
        lock (_sync)
        {
            link = _link;
        }

        RaiseDisconnected("host_closed");
        try
        {
            link?.Close();
        }
        catch (Exception)
        {
            // Соединение уже могло закрыться.
        }
    }

    private void OnLinkClosed(string? reason)
    {
        TaskCompletionSource<WelcomeMessage>? tcs;
        lock (_sync)
        {
            tcs = _welcomeTcs;
            _welcomeTcs = null;
        }

        tcs?.TrySetException(new RoomClientException($"Соединение закрыто до welcome: {reason ?? "closed"}."));
        IRoomLink? link;
        lock (_sync)
        {
            link = _link;
        }

        if (link is not null)
        {
            link.FrameReceived -= OnLinkFrame;
            link.Closed -= OnLinkClosed;
        }

        RaiseDisconnected(reason ?? "closed");
    }

    private void RaiseDisconnected(string reason)
    {
        bool raise = false;
        CancellationTokenSource? autoPingCts;
        IRoomLink? link;
        lock (_sync)
        {
            if (_disconnectRaised)
            {
                return;
            }

            _disconnectRaised = true;
            _state = RoomClientState.Disconnected;
            _welcomeTcs?.TrySetException(new RoomClientException($"Соединение закрыто: {reason}."));
            _welcomeTcs = null;
            autoPingCts = _autoPingCts;
            _autoPingCts = null;
            link = _link;
            raise = true;
        }

        if (!raise)
        {
            return;
        }

        if (autoPingCts is not null)
        {
            try
            {
                autoPingCts.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // Уже освобождён.
            }
        }

        if (link is not null)
        {
            link.FrameReceived -= OnLinkFrame;
            link.Closed -= OnLinkClosed;
        }

        Disconnected?.Invoke(reason);
        StateChanged?.Invoke(RoomClientState.Disconnected);
    }

    private void RaiseStateChanged(RoomClientState state) => StateChanged?.Invoke(state);

    private void TrySendReply(NetMessage message)
    {
        try
        {
            SendRaw(message);
        }
        catch (InvalidOperationException)
        {
            // Соединение закрылось — ответ не нужен.
        }
    }

    private void SendRaw(NetMessage message)
    {
        IRoomLink? link;
        lock (_sync)
        {
            if (_state == RoomClientState.Disconnected || _state == RoomClientState.Idle)
            {
                throw new InvalidOperationException("Клиент не подключён к комнате.");
            }

            link = _link;
            if (link is null)
            {
                throw new InvalidOperationException("Клиент не подключён к комнате.");
            }
        }

        link.SendJson(NetMessageCodec.Encode(message));
    }
}
