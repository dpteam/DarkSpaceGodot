using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using DarkSpace.Core.Arcade;
using DarkSpace.Core.Chat;
using DarkSpace.Core.Data;
using DarkSpace.Core.Minigames;
using DarkSpace.Core.Input;
using DarkSpace.Core.Network.Net;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Social.DrawingBoard;
using DarkSpace.Core.Utils.Logging;
using DarkSpace.Gameplay;
using DarkSpace.UI.Input;
using Godot;

namespace DarkSpace.UI.Net;

/// <summary>Режим сетевой сессии (autoload <c>NetSession</c>).</summary>
public enum NetSessionMode
{
    /// <summary>Сеть выключена — обычная одиночная игра.</summary>
    Off,

    /// <summary>Хост через мастер + relay (интернет, комнаты по коду).</summary>
    HostingRelay,

    /// <summary>Хост напрямую (LAN/IP, TCP 27502).</summary>
    HostingDirect,

    /// <summary>Клиент комнаты (relay по коду или прямое подключение).</summary>
    Client,
}

/// <summary>Запись ленты сетевого чата/системных сообщений.</summary>
/// <param name="From">PlayerId отправителя (0 — системное сообщение).</param>
/// <param name="FromName">Имя отправителя.</param>
/// <param name="Text">Текст.</param>
/// <param name="IsSystem">Системное сообщение (join/leave/ошибки).</param>
/// <param name="Channel">Канал сообщения (общий у старых хостов/клиентов).</param>
/// <param name="To">PlayerId получателя личного сообщения (0 — не ЛС).</param>
/// <param name="ToName">Имя получателя личного сообщения.</param>
public sealed record NetChatEntry(
    int From,
    string FromName,
    string Text,
    bool IsSystem,
    ChatChannel Channel = ChatChannel.General,
    int To = 0,
    string ToName = "");

/// <summary>
/// Autoload <c>NetSession</c>: постоянный сервис сетевой сессии поверх Core-слоя
/// <c>RoomHost</c>/<c>RoomClient</c>/<c>DirectHostListener</c>/<c>RelayHostConnector</c>
/// и мастер-сервера (<see cref="MasterApiClient"/>).
/// </summary>
/// <remarks>
/// <para>
/// Живёт вне сцен (переживает переход меню → полёт), ProcessMode = Always. Все сетевые
/// операции выполняются в фоне, а события Core маршалятся в главный поток Godot через
/// <see cref="ConcurrentQueue{T}"/> и разбираются в <c>_Process</c>.
/// </para>
/// <para>
/// Хост: <c>RoomHost</c> + <c>RelayHostConnector</c> (через мастер) или <c>DirectHostListener</c>
/// (прямой порт 27502); heartbeat мастера каждые 10 с (<c>PATCH /v1/rooms/{code}</c>),
/// <c>DELETE</c> при выходе. Клиент: <c>RoomClient.ConnectRelay</c> по коду или
/// <c>ConnectDirect</c> по адресу <c>host:port</c>.
/// </para>
/// <para>
/// Когда сеть выключена (<see cref="NetSessionMode.Off"/>), одиночная игра работает по
/// прежнему пути (<c>SystemFlightView.StartLocalHost</c>) и этот сервис не участвует.
/// </para>
/// </remarks>
public partial class NetSession : Node
{
    /// <summary>Интервал heartbeat мастера, секунды.</summary>
    public const double HeartbeatSeconds = 10.0;

    /// <summary>Максимум записей истории чата.</summary>
    public const int MaxChatHistory = 120;

    private readonly ConcurrentQueue<Action> _mainQueue = new();
    private readonly ConcurrentQueue<SimulationSnapshot> _pendingSnapshots = new();
    private readonly List<NetChatEntry> _chatHistory = new();

    private RoomHost? _host;
    private RoomClient? _client;
    private DirectHostListener? _listener;
    private RelayHostConnector? _relayConnector;
    private CelebrationLoopbackServer? _celebrationServer;
    private string _hostToken = string.Empty;
    private string _masterUrl = MultiplayerSettings.DefaultMasterUrl;
    private double _heartbeatTimer;
    private bool _leaving;
    private bool _gameStarted;
    private bool _wiredHost;
    private bool _wiredClient;
    private string _reportedMasterStatus = string.Empty;
    private int _reportedMasterPlayers = -1;
    private bool _hubPresenceErrorShown;
    private bool _arcadeUnsupportedShown;
    private bool _drawingBoardUnsupportedShown;

    /// <summary>Экземпляр autoload'а (или <see langword="null"/> вне дерева Godot).</summary>
    public static NetSession? Instance { get; private set; }

    /// <summary>Источник локального времени для праздничной проверки (может переопределяться в тестах).</summary>
    internal static Func<DateTime> CelebrationClock { get; set; } = static () => DateTime.Now;

    /// <summary>Текущий режим сессии.</summary>
    public NetSessionMode Mode { get; private set; } = NetSessionMode.Off;

    /// <summary>Активна ли сетевая сессия (хост или клиент).</summary>
    public bool IsActive => Mode != NetSessionMode.Off;

    /// <summary>Является ли локальный игрок хостом.</summary>
    public bool IsHost => Mode is NetSessionMode.HostingRelay or NetSessionMode.HostingDirect;

    /// <summary>Является ли локальный игрок клиентом.</summary>
    public bool IsClient => Mode == NetSessionMode.Client;

    /// <summary>Идёт ли уже игра (после StartGame).</summary>
    public bool IsGameStarted => _gameStarted;

    /// <summary>Хост комнаты (только в режимах хоста).</summary>
    public RoomHost? Host => _host;

    /// <summary>Клиент комнаты (только в режиме клиента).</summary>
    public RoomClient? Client => _client;

    /// <summary>Прямой слушатель хоста (режим <see cref="NetSessionMode.HostingDirect"/>).</summary>
    public DirectHostListener? Listener => _listener;

    /// <summary>Relay-коннектор хоста (режим <see cref="NetSessionMode.HostingRelay"/>).</summary>
    public RelayHostConnector? RelayConnector => _relayConnector;

    /// <summary>Последнее известное состояние лобби/комнаты.</summary>
    public LobbyState? Lobby { get; private set; }

    /// <summary>Мировой сид комнаты.</summary>
    public ulong WorldSeed { get; private set; }

    /// <summary>Стартовый номер смены комнаты.</summary>
    public int RunIndex { get; private set; }

    /// <summary>Код комнаты (для relay-комнат; пусто в direct-режиме).</summary>
    public string RoomCode { get; private set; } = string.Empty;

    /// <summary>Адрес мастера, использованный при создании/входе.</summary>
    public string MasterUrl => _masterUrl;

    /// <summary>Хост relay (для relay-комнат).</summary>
    public string RelayHost { get; private set; } = string.Empty;

    /// <summary>Порт relay.</summary>
    public int RelayPort { get; private set; } = NetDefaults.RelayPort;

    /// <summary>
    /// Включён ли «Свободный доступ» (переключатель хоста; у клиента приходит в <c>lobby</c>).
    /// По умолчанию выключен: управление разделено по ролям.
    /// </summary>
    public bool FreeAccess { get; private set; }

    /// <summary>PlayerId локального игрока (1 у хоста, 2..4 у клиента).</summary>
    public int LocalPlayerId => IsHost ? NetDefaults.HostPlayerId : _client?.LocalPlayerId ?? 0;

    /// <summary>Роль локального игрока (хост всегда Пилот; клиент — из ростера лобби).</summary>
    public NetRole LocalRole
    {
        get
        {
            if (IsHost)
            {
                return NetRole.Pilot;
            }

            LobbyState? lobby = Lobby;
            int playerId = LocalPlayerId;
            if (lobby is not null && playerId > 0)
            {
                LobbyPlayerDto? player = lobby.FindPlayer(playerId);
                if (player is not null && NetRoleParser.TryParse(player.Role, out NetRole parsed))
                {
                    return parsed;
                }
            }

            return NetRole.Crew;
        }
    }

    /// <summary>Является ли локальный игрок Пилотом (или хостом/соло — там штурвал у него).</summary>
    public bool IsLocalPlayerPilot => !IsActive || LocalRole == NetRole.Pilot;

    /// <summary>
    /// Может ли локальный игрок управлять штурвалом корабля сам: хост/соло, Пилот или
    /// явно включённый хостом «Свободный доступ».
    /// </summary>
    public bool IsLocalPlayerPilotOrFreeAccess
        => !IsActive || IsHost || FreeAccess || LocalRole == NetRole.Pilot;

    /// <summary>
    /// Проверяет, разрешена ли локальному игроку команда <paramref name="type"/> по ролям
    /// (хост и соло могут всё; клиент — по <see cref="RolePolicy"/> с учётом <see cref="FreeAccess"/>).
    /// </summary>
    /// <param name="type">Тип команды.</param>
    public bool CanLocalPlayerUse(CommandType type)
    {
        if (!IsActive || IsHost)
        {
            return true;
        }

        return RolePolicy.IsAllowed(LocalRole, type, FreeAccess, isHost: false);
    }

    /// <summary>Пинг клиента до хоста в мс (0 у хоста/до первого pong).</summary>
    public int PingMs => _client?.PingMs ?? 0;

    /// <summary>Имя локального игрока (хост — имя комнаты, клиент — из welcome).</summary>
    public string LocalName
    {
        get
        {
            if (IsHost)
            {
                return _host?.HostName ?? MultiplayerSettings.NormalizeName(MultiplayerSettings.PlayerName);
            }

            string name = _client?.PlayerName ?? string.Empty;
            return name.Length > 0 ? name : MultiplayerSettings.NormalizeName(MultiplayerSettings.PlayerName);
        }
    }

    /// <summary>Последняя строка статуса/ошибки для UI (русский текст).</summary>
    public string StatusMessage { get; private set; } = string.Empty;

    /// <summary>Последняя ошибка старта/подключения (для панели меню).</summary>
    public string LastError { get; private set; } = string.Empty;

    /// <summary>История сетевого чата и системных сообщений (новые в конце).</summary>
    public IReadOnlyList<NetChatEntry> ChatHistory => _chatHistory;

    /// <summary>Событие изменения лобби/комнаты (главный поток).</summary>
    public event Action? LobbyChanged;

    /// <summary>Событие старта игры хостом (главный поток).</summary>
    public event Action? GameStarted;

    /// <summary>Новое сообщение чата или системное сообщение (главный поток).</summary>
    public event Action<NetChatEntry>? ChatReceived;

    /// <summary>Пинг-маркер экипажа от хоста (главный поток; включая собственный пинг).</summary>
    public event Action<PingMarkerMessage>? PingMarkerReceived;

    /// <summary>Присутствие игрока в хабе станции от хоста (главный поток; включая <c>Left=true</c>).</summary>
    public event Action<HubPresenceEvent>? HubPresenceReceived;

    /// <summary>Игрок покинул хаб станции (главный поток; удаление аватара).</summary>
    public event Action<HubPresenceEvent>? HubPresenceLeft;

    /// <summary>Хост-авторитетное состояние аркадного стола в буфете (главный поток).</summary>
    public event Action<ArcadeStateMessage>? ArcadeStateReceived;

    /// <summary>Итог завершённого аркадного матча (главный поток).</summary>
    public event Action<ArcadeResultMessage>? ArcadeResultReceived;

    /// <summary>Хост-авторитетный снимок стенной доски буфета (главный поток, включая действия хоста).</summary>
    public event Action<DrawingBoardStateMessage>? DrawingBoardStateReceived;

    /// <summary>Соединение потеряно/комната закрыта хостом (главный поток, русский текст).</summary>
    public event Action<string>? Disconnected;

    /// <summary>Ошибка старта/подключения (главный поток, русский текст).</summary>
    public event Action<string>? ErrorOccurred;

    /// <summary>Снимок мира от хоста (только клиент, главный поток, 20 Гц).</summary>
    public event Action<SimulationSnapshot>? SnapshotReceived;

    /// <inheritdoc />
    public override void _EnterTree()
    {
        Instance = this;
        ProcessMode = ProcessModeEnum.Always;
        SetProcess(true);
        MultiplayerSettings.EnsureLoaded();
        _masterUrl = MultiplayerSettings.MasterUrl;
    }

    /// <inheritdoc />
    public override void _ExitTree()
    {
        Leave();
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <inheritdoc />
    public override void _Notification(int what)
    {
        if (what == (int)NotificationWMCloseRequest)
        {
            // Закрытие окна: синхронно рвём сокеты и пытаемся удалить комнату (best-effort).
            Leave();
        }
    }

    /// <inheritdoc />
    public override void _Process(double delta)
    {
        PumpMainQueue();
        DrainSnapshots();

        if (Mode == NetSessionMode.HostingRelay && !_leaving && _hostToken.Length > 0)
        {
            _heartbeatTimer += delta;
            if (_heartbeatTimer >= HeartbeatSeconds)
            {
                _heartbeatTimer = 0.0;
                ScheduleHeartbeat();
            }
        }
    }

    // ------------------------------------------------------------------ Публичный API для UI

    /// <summary>
    /// Создаёт комнату через мастер и регистрирует её на relay (режим <see cref="NetSessionMode.HostingRelay"/>).
    /// </summary>
    /// <returns>Задача, завершающаяся после регистрации на relay.</returns>
    public Task HostViaMasterAsync()
    {
        if (!TryBeginStart(out Task? busy))
        {
            return busy!;
        }

        string name = MultiplayerSettings.NormalizeName(MultiplayerSettings.PlayerName);
        string master = MultiplayerSettings.NormalizeMasterUrl(MultiplayerSettings.MasterUrl);
        ulong seed = NewWorldSeed();
        LastError = string.Empty;
        StatusMessage = "Создание комнаты на мастере…";
        return RunStartAsync(async () =>
        {
            MasterRoomCreated created = await MasterApiClient
                .CreateRoomAsync(master, name, $"Комната {name}", seed, NetDefaults.MaxPlayers, NetDefaults.DirectPort)
                .ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(created.RelayHost))
            {
                throw new MasterApiException("Мастер не сообщил адрес relay — проверьте --public-host на сервере.");
            }

            var host = new RoomHost(
                seed,
                runIndex: 0,
                hostName: name,
                freeAccess: false,
                maxPlayers: NetDefaults.MaxPlayers,
                roomCode: created.Code);
            var connector = new RelayHostConnector(host);
            try
            {
                await connector.ConnectAsync(created.RelayHost, created.RelayPort, created.Code, created.RelayToken)
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                try
                {
                    connector.Dispose();
                }
                catch (Exception)
                {
                    // Игнорируем ошибки закрытия при неудачном старте.
                }

                try
                {
                    host.Dispose();
                }
                catch (Exception)
                {
                    // См. выше.
                }

                if (ex is RelayException)
                {
                    throw new MasterApiException($"Relay отклонил комнату: {ex.Message}", ex);
                }

                throw new MasterApiException(
                    $"Не удалось подключиться к relay {created.RelayHost}:{created.RelayPort}. Проверьте порт 27501 и брандмауэр.",
                    ex);
            }

            return () => ApplyRelayHost(host, connector, created, name, master);
        });
    }

    /// <summary>
    /// Поднимает прямой хост на TCP-порту <see cref="NetDefaults.DirectPort"/> (27502) без мастера —
    /// для LAN или проброса порта.
    /// </summary>
    /// <returns>Задача, завершающаяся после запуска слушателя.</returns>
    public Task HostDirectAsync()
    {
        if (!TryBeginStart(out Task? busy))
        {
            return busy!;
        }

        string name = MultiplayerSettings.NormalizeName(MultiplayerSettings.PlayerName);
        string master = MultiplayerSettings.NormalizeMasterUrl(MultiplayerSettings.MasterUrl);
        ulong seed = NewWorldSeed();
        LastError = string.Empty;
        StatusMessage = $"Запуск прямого хоста на порту {NetDefaults.DirectPort}…";
        return RunStartAsync(async () =>
        {
            RoomHost host = null!;
            DirectHostListener listener = null!;
            await Task.Run(() =>
            {
                host = new RoomHost(
                    seed,
                    runIndex: 0,
                    hostName: name,
                    freeAccess: false,
                    maxPlayers: NetDefaults.MaxPlayers,
                    roomCode: string.Empty);
                listener = new DirectHostListener(host, NetDefaults.DirectPort, "0.0.0.0");
                try
                {
                    listener.Start();
                }
                catch (Exception ex)
                {
                    try
                    {
                        host.Dispose();
                    }
                    catch (Exception)
                    {
                        // Игнорируем.
                    }

                    throw new MasterApiException(
                        $"Не удалось открыть порт {NetDefaults.DirectPort}: {ex.Message}. Порт занят или нет прав?",
                        ex);
                }
            }).ConfigureAwait(false);

            return () => ApplyDirectHost(host, listener, name, master);
        });
    }

    /// <summary>
    /// Присоединяется к комнате по коду через мастер (<c>GET /v1/rooms/{code}</c>) и relay.
    /// </summary>
    /// <param name="code">Код комнаты (6 символов).</param>
    public Task JoinByCodeAsync(string code)
    {
        if (!TryBeginStart(out Task? busy))
        {
            return busy!;
        }

        string clean = MasterApiClient.NormalizeCode(code);
        if (!NetRoomCode.IsValid(clean))
        {
            return FailStartTask("Введите код комнаты (6 символов, например ABC123). Проверьте раскладку клавиатуры.");
        }

        string name = MultiplayerSettings.NormalizeName(MultiplayerSettings.PlayerName);
        string master = MultiplayerSettings.NormalizeMasterUrl(MultiplayerSettings.MasterUrl);
        var client = new RoomClient();
        LastError = string.Empty;
        StatusMessage = $"Поиск комнаты {clean}…";
        return RunStartAsync(async () =>
        {
            try
            {
                MasterRoomInfo? info = await MasterApiClient.ResolveRoomAsync(master, clean).ConfigureAwait(false);
                if (info is null)
                {
                    throw new MasterApiException($"Комната {clean} не найдена или истекла. Проверьте код и адрес мастера.");
                }

                if (string.Equals(info.Status, "playing", StringComparison.OrdinalIgnoreCase))
                {
                    throw new MasterApiException("Игра в этой комнате уже началась — late join в этой версии запрещён.");
                }

                try
                {
                    await client.ConnectRelayAsync(info.RelayHost, info.RelayPort, info.Code, name).ConfigureAwait(false);
                }
                catch (RoomRejectedException ex)
                {
                    throw new MasterApiException(MultiplayerText.DisconnectReason("rejected:" + ex.Reason), ex);
                }
                catch (RelayException ex)
                {
                    throw new MasterApiException($"Relay отклонил подключение: {ex.Message}", ex);
                }

                MasterRoomInfo resolved = info;
                return () => ApplyClient(client, resolved.RelayHost, resolved.RelayPort, master, resolved.Code);
            }
            catch (Exception)
            {
                try
                {
                    client.Close();
                }
                catch (Exception)
                {
                    // Игнорируем.
                }

                throw;
            }
        });
    }

    /// <summary>
    /// Присоединяется напрямую к хосту по адресу <c>host:port</c> (LAN/IP, порт по умолчанию 27502).
    /// </summary>
    /// <param name="address">Адрес вида <c>127.0.0.1:27502</c>.</param>
    public Task JoinDirectAsync(string address)
    {
        if (!TryBeginStart(out Task? busy))
        {
            return busy!;
        }

        if (!MultiplayerSettings.TryParseDirectAddress(address, out string hostName, out int port))
        {
            return FailStartTask("Некорректный адрес. Формат: IP:порт, например 127.0.0.1:27502.");
        }

        string name = MultiplayerSettings.NormalizeName(MultiplayerSettings.PlayerName);
        string master = MultiplayerSettings.NormalizeMasterUrl(MultiplayerSettings.MasterUrl);
        var client = new RoomClient();
        LastError = string.Empty;
        StatusMessage = $"Подключение к {hostName}:{port}…";
        return RunStartAsync(async () =>
        {
            try
            {
                try
                {
                    await client.ConnectDirectAsync(hostName, port, name).ConfigureAwait(false);
                }
                catch (RoomRejectedException ex)
                {
                    throw new MasterApiException(MultiplayerText.DisconnectReason("rejected:" + ex.Reason), ex);
                }

                return () => ApplyClient(client, string.Empty, port, master, string.Empty);
            }
            catch (Exception)
            {
                try
                {
                    client.Close();
                }
                catch (Exception)
                {
                    // Игнорируем.
                }

                throw;
            }
        });
    }

    /// <summary>
    /// Запускает игру на хосте (только в лобби) и переводит симуляцию в систему со станцией.
    /// Клиенты получают <c>start</c> и событие <see cref="GameStarted"/>.
    /// </summary>
    /// <returns><see langword="true"/>, если игра запущена.</returns>
    public bool StartGame()
    {
        if (!IsHost || _host is null || _gameStarted)
        {
            return false;
        }

        bool started;
        try
        {
            _host.FlightMode = Controls.Settings.FlightProfile.ToFlightMode();
            started = _host.StartGame(initialMissionOfferIndex: null);
        }
        catch (Exception ex)
        {
            Log.Warning("NetSession", $"StartGame: {ex.Message}");
            return false;
        }

        if (!started)
        {
            return false;
        }

        try
        {
            // Как в одиночном StartLocalHost: стартуем в первой системе со станцией.
            _host.SetCurrentSystem(0, GameContext.FindFirstStationSystemIndex(WorldSeed));
        }
        catch (Exception ex)
        {
            Log.Warning("NetSession", $"SetCurrentSystem после старта: {ex.Message}");
        }

        RunIndex = _host.RunIndex;
        Lobby = _host.Lobby;
        FreeAccess = _host.FreeAccess;
        GameContext.StartNew(WorldSeed);
        _gameStarted = true;
        StatusMessage = "Игра запущена.";
        // Сразу сообщаем мастеру статус playing, чтобы список комнат не показывал устаревшее «лобби».
        if (Mode == NetSessionMode.HostingRelay)
        {
            ScheduleHeartbeat();
        }

        GameStarted?.Invoke();
        LobbyChanged?.Invoke();
        return true;
    }

    /// <summary>Включает/выключает «Свободный доступ» на хосте (клиентам доступны любые команды, кроме host-only).</summary>
    /// <param name="enabled">Новое значение.</param>
    public void SetFreeAccess(bool enabled)
    {
        if (_host is null || !IsHost)
        {
            return;
        }

        _host.SetFreeAccess(enabled);
        FreeAccess = _host.FreeAccess;
        Lobby = _host.Lobby;
        LobbyChanged?.Invoke();
    }

    /// <summary>
    /// Отправляет присутствие локального игрока в хабе станции (host-authoritative: хост
    /// проверяет поля и троттлинг 10 Гц, затем рассылает всем). Только в фазе Playing.
    /// </summary>
    /// <param name="x">Координата X в метрах локального пространства хаба.</param>
    /// <param name="y">Координата Y в метрах.</param>
    /// <param name="z">Координата Z в метрах.</param>
    /// <param name="yaw">Поворот вокруг вертикальной оси, радианы.</param>
    /// <param name="anim">Идентификатор анимации/эмоции из белого списка.</param>
    /// <returns><see langword="true"/>, если обновление отправлено/принято.</returns>
    public bool SendHubPresence(float x, float y, float z, float yaw, string anim)
    {
        if (!IsActive)
        {
            return false;
        }

        try
        {
            if (IsHost && _host is not null)
            {
                return _host.SendHostHubPresence(x, y, z, yaw, anim);
            }

            if (_client is not null && Mode == NetSessionMode.Client)
            {
                return _client.SendHubPresence(x, y, z, yaw, anim);
            }
        }
        catch (Exception ex)
        {
            Log.Warning("NetSession", $"SendHubPresence: {ex.Message}");
        }

        return false;
    }

    /// <summary>
    /// Сообщает, что локальный игрок покинул хаб станции (хост разошлёт удаление аватара).
    /// </summary>
    /// <returns><see langword="true"/>, если сообщение отправлено/принято.</returns>
    public bool SendHubPresenceLeft()
    {
        if (!IsActive)
        {
            return false;
        }

        try
        {
            if (IsHost && _host is not null)
            {
                return _host.SendHostHubPresenceLeft();
            }

            if (_client is not null && Mode == NetSessionMode.Client)
            {
                return _client.SendHubPresenceLeft();
            }
        }
        catch (Exception ex)
        {
            Log.Warning("NetSession", $"SendHubPresenceLeft: {ex.Message}");
        }

        return false;
    }

    /// <summary>
    /// Создаёт аркадный стол в буфете: хост выполняет действие локально, клиент шлёт
    /// <c>arcade_create</c> хосту. Хост автоматически занимает место 0; остальные игроки
    /// подключаются через <see cref="JoinArcadeTable"/>. Только в фазе Playing.
    /// </summary>
    /// <param name="kind">Вид игры.</param>
    /// <param name="maxSeats">Максимум мест (2..4).</param>
    /// <param name="tableId">Желаемый идентификатор стола (пусто — хост назначит сам).</param>
    /// <returns><see langword="true"/>, если действие отправлено или выполнено хостом.</returns>
    public bool CreateArcadeTable(ArcadeGameKind kind, int maxSeats = ArcadeTableRules.MaxSeats, string tableId = "")
    {
        if (!IsActive)
        {
            return false;
        }

        try
        {
            if (IsHost && _host is not null)
            {
                string? desired = string.IsNullOrWhiteSpace(tableId) ? null : tableId;
                return _host.CreateArcadeTable(kind, maxSeats, desired).Ok;
            }

            if (_client is not null && Mode == NetSessionMode.Client)
            {
                return _client.SendArcadeCreate(kind, maxSeats, tableId ?? string.Empty);
            }
        }
        catch (Exception ex)
        {
            Log.Warning("NetSession", $"CreateArcadeTable: {ex.Message}");
        }

        return false;
    }

    /// <summary>Занимает место (или становится наблюдателем) за аркадным столом.</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <param name="observe">Только наблюдать.</param>
    /// <returns><see langword="true"/>, если действие отправлено или выполнено.</returns>
    public bool JoinArcadeTable(string tableId, bool observe = false)
    {
        if (!IsActive || string.IsNullOrWhiteSpace(tableId))
        {
            return false;
        }

        try
        {
            if (IsHost && _host is not null)
            {
                return _host.JoinArcadeTable(tableId, observe).Ok;
            }

            if (_client is not null && Mode == NetSessionMode.Client)
            {
                return _client.SendArcadeJoin(tableId, observe);
            }
        }
        catch (Exception ex)
        {
            Log.Warning("NetSession", $"JoinArcadeTable: {ex.Message}");
        }

        return false;
    }

    /// <summary>Покидает аркадный стол (во время матча место помечается отключившимся, матч не ломается).</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <returns><see langword="true"/>, если действие отправлено или выполнено.</returns>
    public bool LeaveArcadeTable(string tableId)
    {
        if (!IsActive || string.IsNullOrWhiteSpace(tableId))
        {
            return false;
        }

        try
        {
            if (IsHost && _host is not null)
            {
                return _host.LeaveArcadeTable(tableId).Ok;
            }

            if (_client is not null && Mode == NetSessionMode.Client)
            {
                return _client.SendArcadeLeave(tableId);
            }
        }
        catch (Exception ex)
        {
            Log.Warning("NetSession", $"LeaveArcadeTable: {ex.Message}");
        }

        return false;
    }

    /// <summary>Устанавливает готовность локального игрока в лобби стола.</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <param name="ready">Готовность.</param>
    /// <returns><see langword="true"/>, если действие отправлено или выполнено.</returns>
    public bool SetArcadeReady(string tableId, bool ready)
        => SendArcadeInput(tableId, ArcadeInputAction.Ready, ready ? 1.0 : 0.0);

    /// <summary>Запускает матч за аркадным столом (только хост комнаты).</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <returns><see langword="true"/>, если матч запущен хостом.</returns>
    public bool StartArcadeTable(string tableId)
    {
        if (!IsHost || _host is null || string.IsNullOrWhiteSpace(tableId))
        {
            return false;
        }

        try
        {
            return _host.StartArcadeTable(tableId).Ok;
        }
        catch (Exception ex)
        {
            Log.Warning("NetSession", $"StartArcadeTable: {ex.Message}");
            return false;
        }
    }

    /// <summary>Отправляет игровой ввод за аркадным столом (хост-авторитетно).</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <param name="action">Действие ввода.</param>
    /// <param name="value">Первый числовой аргумент.</param>
    /// <param name="value2">Второй числовой аргумент.</param>
    /// <returns><see langword="true"/>, если ввод отправлен/принят локальным хостом.</returns>
    public bool SendArcadeInput(string tableId, ArcadeInputAction action, double value = 0.0, double value2 = 0.0)
    {
        if (!IsActive || string.IsNullOrWhiteSpace(tableId))
        {
            return false;
        }

        try
        {
            if (IsHost && _host is not null)
            {
                return _host.SubmitArcadeInput(tableId, action, value, value2).Ok;
            }

            if (_client is not null && Mode == NetSessionMode.Client)
            {
                return _client.SendArcadeInput(tableId, action, value, value2);
            }
        }
        catch (Exception ex)
        {
            Log.Warning("NetSession", $"SendArcadeInput: {ex.Message}");
        }

        return false;
    }

    /// <summary>Голосует за реванш после завершённого матча.</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <returns><see langword="true"/>, если голос отправлен/принят.</returns>
    public bool RequestArcadeRematch(string tableId)
    {
        if (!IsActive || string.IsNullOrWhiteSpace(tableId))
        {
            return false;
        }

        try
        {
            if (IsHost && _host is not null)
            {
                return _host.RequestArcadeRematch(tableId).Ok;
            }

            if (_client is not null && Mode == NetSessionMode.Client)
            {
                return _client.SendArcadeRematch(tableId);
            }
        }
        catch (Exception ex)
        {
            Log.Warning("NetSession", $"RequestArcadeRematch: {ex.Message}");
        }

        return false;
    }

    /// <summary>
    /// Отправляет действие над стенной доской буфета: хост применяет локально (и рассылает снимок),
    /// клиент шлёт <c>drawing_board_submit</c> хосту. В одиночной игре возвращает
    /// <see langword="false"/> — панель доски работает на локальном хост-слое.
    /// </summary>
    /// <param name="actionWire">Строка действия <see cref="DrawingBoardActionCodec"/>.</param>
    /// <param name="revision">Ревизия доски на стороне игрока (диагностика).</param>
    /// <returns><see langword="true"/>, если действие отправлено или выполнено хостом.</returns>
    public bool SubmitDrawingBoardAction(string actionWire, int revision = 0)
    {
        if (!IsActive || string.IsNullOrWhiteSpace(actionWire))
        {
            return false;
        }

        try
        {
            if (IsHost && _host is not null)
            {
                return _host.SubmitDrawingBoardAction(actionWire, revision).Applied;
            }

            if (_client is not null && Mode == NetSessionMode.Client)
            {
                return _client.SendDrawingBoardAction(actionWire, revision);
            }
        }
        catch (Exception ex)
        {
            Log.Warning("NetSession", $"SubmitDrawingBoardAction: {ex.Message}");
        }

        return false;
    }

    /// <summary>
    /// Просит актуальный снимок стенной доски буфета: хост публикует свой снимок всем
    /// (и получает его сам), клиент шлёт <c>drawing_board_request</c> хосту.
    /// </summary>
    /// <returns><see langword="true"/>, если запрос выполнен/отправлен.</returns>
    public bool RequestDrawingBoardSnapshot()
    {
        if (!IsActive)
        {
            return false;
        }

        try
        {
            if (IsHost && _host is not null)
            {
                return _host.PublishDrawingBoard();
            }

            if (_client is not null && Mode == NetSessionMode.Client)
            {
                return _client.SendDrawingBoardRequest();
            }
        }
        catch (Exception ex)
        {
            Log.Warning("NetSession", $"RequestDrawingBoardSnapshot: {ex.Message}");
        }

        return false;
    }

    /// <summary>Меняет роль удалённого игрока (только хост, фаза лобби).</summary>
    /// <param name="playerId">PlayerId слота (2..4).</param>
    /// <param name="role">Новая роль.</param>
    /// <returns><see langword="true"/>, если роль изменена.</returns>
    public bool SetPlayerRole(int playerId, NetRole role)
    {
        if (_host is null || !IsHost)
        {
            return false;
        }

        bool ok = _host.SetPlayerRole(playerId, role);
        if (ok)
        {
            Lobby = _host.Lobby;
            LobbyChanged?.Invoke();
        }

        return ok;
    }

    /// <summary>Циклически меняет роль удалённого игрока (хост, лобби).</summary>
    /// <param name="playerId">PlayerId слота (2..4).</param>
    /// <returns>Новая роль или <see langword="null"/>, если изменить не удалось.</returns>
    public NetRole? CyclePlayerRole(int playerId)
    {
        if (Lobby is null)
        {
            return null;
        }

        LobbyPlayerDto? player = Lobby.FindPlayer(playerId);
        if (player is null || player.IsHost)
        {
            return null;
        }

        NetRole next = MultiplayerText.NextRole(MultiplayerText.ParseRole(player.Role));
        return SetPlayerRole(playerId, next) ? next : null;
    }

    /// <summary>Клиент: отправляет выбранную роль хосту.</summary>
    /// <param name="role">Роль.</param>
    public void SendRole(NetRole role)
    {
        if (_client is { } client && Mode == NetSessionMode.Client)
        {
            try
            {
                client.SendRole(role);
            }
            catch (Exception ex)
            {
                Log.Warning("NetSession", $"SendRole: {ex.Message}");
            }
        }
    }

    /// <summary>Клиент: отправляет готовность в лобби.</summary>
    /// <param name="ready">Готовность.</param>
    public void SendReady(bool ready)
    {
        if (_client is { } client && Mode == NetSessionMode.Client)
        {
            try
            {
                client.SendReady(ready);
            }
            catch (Exception ex)
            {
                Log.Warning("NetSession", $"SendReady: {ex.Message}");
            }
        }
    }

    /// <summary>Отправляет сообщение сетевого чата в общий канал (хост — от своего имени, клиент — хосту).</summary>
    /// <param name="text">Текст сообщения (санитизируется).</param>
    public void SendChat(string text) => SendChat(text, ChatChannel.General, null);

    /// <summary>
    /// Отправляет сообщение сетевого чата в выбранный канал (личное — только адресату через хост).
    /// Санитизация/цензура выполняются локально и повторно на хосте.
    /// </summary>
    /// <param name="text">Текст сообщения.</param>
    /// <param name="channel">Канал назначения.</param>
    /// <param name="toName">Имя получателя для <see cref="ChatChannel.Direct"/>.</param>
    public void SendChat(string text, ChatChannel channel, string? toName = null)
    {
        string clean = NetTextSanitizer.SanitizeChat(text);
        if (clean.Length == 0)
        {
            return;
        }

        clean = ChatTextSanitizer.Censor(clean, out _);
        if (channel == ChatChannel.System)
        {
            return;
        }

        try
        {
            if (IsHost && _host is not null)
            {
                _host.SendHostChat(clean, channel, toName);
            }
            else if (_client is not null)
            {
                string? wire = channel == ChatChannel.General ? null : ChatChannels.ToWire(channel);
                if (wire is null && string.IsNullOrEmpty(toName))
                {
                    _client.SendChat(clean);
                }
                else
                {
                    _client.SendChat(clean, wire, toName);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning("NetSession", $"SendChat: {ex.Message}");
        }
    }

    /// <summary>
    /// Отправляет пинг-маркер экипажа через host-authoritative слой: хост валидирует и
    /// рассылает его всем участникам (клиент шлёт запрос хосту, хост — сразу broadcast).
    /// </summary>
    /// <param name="kind">Тип пинга.</param>
    /// <param name="position">Позиция корабля/точки в AU из текущего снимка.</param>
    /// <param name="targetBodyIndex">Индекс текущей цели-тела (<c>-2</c> — станция, <c>-1</c> — нет).</param>
    /// <param name="simTime">Модельное время снимка отправителя, секунды.</param>
    /// <param name="id">Необязательный номер пинга.</param>
    /// <returns><see langword="true"/>, если запрос отправлен/принят локальным хостом.</returns>
    public bool SendPingMarker(PingMarkerKind kind, Vector3D position, int targetBodyIndex, double simTime, long id = 0)
    {
        if (!IsActive)
        {
            return false;
        }

        try
        {
            if (IsHost && _host is not null)
            {
                return _host.SendHostPingMarker(kind, position, targetBodyIndex, id);
            }

            if (_client is not null && Mode == NetSessionMode.Client)
            {
                _client.SendPingMarker(kind, position, targetBodyIndex, simTime, id);
                return true;
            }
        }
        catch (Exception ex)
        {
            Log.Warning("NetSession", $"SendPingMarker: {ex.Message}");
        }

        return false;
    }

    /// <summary>
    /// Завершает сетевую сессию: закрывает комнату/соединение, останавливает heartbeat,
    /// удаляет relay-комнату на мастере (best-effort) и сбрасывает состояние в <see cref="NetSessionMode.Off"/>.
    /// </summary>
    public void Leave()
    {
        StopCelebrationServer();
        if (Mode == NetSessionMode.Off && _host is null && _client is null && _listener is null && _relayConnector is null)
        {
            return;
        }

        _leaving = true;
        NetSessionMode previousMode = Mode;
        string code = RoomCode;
        string token = _hostToken;
        string master = _masterUrl;

        DetachEvents();
        try
        {
            _relayConnector?.Close();
        }
        catch (Exception ex)
        {
            Log.Warning("NetSession", $"Закрытие relay: {ex.Message}");
        }

        try
        {
            _listener?.Close();
        }
        catch (Exception ex)
        {
            Log.Warning("NetSession", $"Закрытие слушателя: {ex.Message}");
        }

        try
        {
            _host?.Close();
        }
        catch (Exception ex)
        {
            Log.Warning("NetSession", $"Закрытие комнаты: {ex.Message}");
        }

        try
        {
            _client?.Close();
        }
        catch (Exception ex)
        {
            Log.Warning("NetSession", $"Закрытие клиента: {ex.Message}");
        }

        _relayConnector = null;
        _listener = null;
        _host = null;
        _client = null;
        _wiredHost = false;
        _wiredClient = false;
        _hostToken = string.Empty;
        _gameStarted = false;
        Mode = NetSessionMode.Off;
        Lobby = null;
        RoomCode = string.Empty;
        RelayHost = string.Empty;
        RelayPort = NetDefaults.RelayPort;
        WorldSeed = 0UL;
        RunIndex = 0;
        FreeAccess = false;
        _reportedMasterStatus = string.Empty;
        _reportedMasterPlayers = -1;
        _hubPresenceErrorShown = false;
        _arcadeUnsupportedShown = false;
        _drawingBoardUnsupportedShown = false;
        _chatHistory.Clear();
        while (_pendingSnapshots.TryDequeue(out _))
        {
            // Очищаем очередь снимков от прошлой сессии.
        }

        while (_mainQueue.TryDequeue(out _))
        {
            // Отбрасываем отложенные события прошлой сессии.
        }

        StatusMessage = string.Empty;
        _heartbeatTimer = 0.0;
        _leaving = false;

        if (previousMode == NetSessionMode.HostingRelay && code.Length > 0 && token.Length > 0)
        {
            _ = DeleteRoomBestEffortAsync(master, code, token);
        }
    }

    /// <summary>Сбрасывает сообщение об ошибке (после показа пользователю).</summary>
    public void ClearError() => LastError = string.Empty;

    // ------------------------------------------------------------------ Запуск (фон → главный поток)

    private bool TryBeginStart(out Task? busy)
    {
        busy = null;
        if (IsActive)
        {
            busy = FailStartTask("Сетевая сессия уже активна. Сначала выйдите из комнаты.");
            return false;
        }

        return true;
    }

    private Task FailStartTask(string message)
    {
        var exception = new MasterApiException(message);
        Post(() => FailStart(exception));
        return Task.FromException(exception);
    }

    private Task RunStartAsync(Func<Task<Action>> work)
    {
        var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _ = Task.Run(async () =>
        {
            try
            {
                Action apply = await work().ConfigureAwait(false);
                Post(() =>
                {
                    try
                    {
                        apply();
                        tcs.TrySetResult();
                    }
                    catch (Exception ex)
                    {
                        FailStart(ex);
                        tcs.TrySetException(ex);
                    }
                });
            }
            catch (Exception ex)
            {
                Post(() =>
                {
                    FailStart(ex);
                    tcs.TrySetException(ex);
                });
            }
        });
        return tcs.Task;
    }

    private void FailStart(Exception ex)
    {
        string message = ex is MasterApiException ? ex.Message : $"Ошибка сети: {ex.Message}";
        LastError = message;
        StatusMessage = message;
        Mode = NetSessionMode.Off;
        Log.Warning("NetSession", "Ошибка запуска сессии: " + message);
        ErrorOccurred?.Invoke(message);
    }

    private void ApplyRelayHost(RoomHost host, RelayHostConnector connector, MasterRoomCreated created, string hostName, string master)
    {
        _host = host;
        _relayConnector = connector;
        _masterUrl = master;
        _hostToken = created.HostToken;
        SetRoomInfo(created.Code, created.RelayHost, created.RelayPort);
        WorldSeed = host.WorldSeed;
        RunIndex = host.RunIndex;
        FreeAccess = host.FreeAccess;
        Mode = NetSessionMode.HostingRelay;
        _gameStarted = false;
        _heartbeatTimer = 0.0;
        WireHost(host, connector);
        Lobby = host.Lobby;
        _reportedMasterStatus = "lobby";
        _reportedMasterPlayers = Lobby?.Players.Count ?? 1;
        StatusMessage = "Комната создана.";
        Log.Info("NetSession", $"Хост через relay: код {created.Code}, relay {created.RelayHost}:{created.RelayPort}, сид 0x{host.WorldSeed:X16}.");
        LobbyChanged?.Invoke();
        StartCelebrationServer();
    }

    private void ApplyDirectHost(RoomHost host, DirectHostListener listener, string name, string master)
    {
        _host = host;
        _listener = listener;
        _masterUrl = master;
        _hostToken = string.Empty;
        RoomCode = string.Empty;
        RelayHost = string.Empty;
        RelayPort = NetDefaults.DirectPort;
        WorldSeed = host.WorldSeed;
        RunIndex = host.RunIndex;
        FreeAccess = host.FreeAccess;
        Mode = NetSessionMode.HostingDirect;
        _gameStarted = false;
        _arcadeUnsupportedShown = false;
        _drawingBoardUnsupportedShown = false;
        WireHost(host, null);
        Lobby = host.Lobby;
        StatusMessage = $"Прямой хост запущен на порту {NetDefaults.DirectPort}.";
        Log.Info("NetSession", $"Прямой хост: порт {listener.Port}, сид 0x{host.WorldSeed:X16}.");
        LobbyChanged?.Invoke();
        StartCelebrationServer();
    }

    private void ApplyClient(RoomClient client, string relayHost, int relayPort, string master, string roomCode)
    {
        _client = client;
        _masterUrl = master;
        _hostToken = string.Empty;
        SetRoomInfo(roomCode, relayHost, relayPort);
        WorldSeed = client.WorldSeed;
        RunIndex = client.RunIndex;
        Mode = NetSessionMode.Client;
        _gameStarted = false;
        _hubPresenceErrorShown = false;
        _arcadeUnsupportedShown = false;
        _drawingBoardUnsupportedShown = false;
        WireClient(client);
        Lobby = client.Lobby;
        FreeAccess = client.FreeAccess;
        if (relayHost.Length == 0)
        {
            StatusMessage = "Подключено напрямую.";
        }
        else
        {
            StatusMessage = "Подключено через relay.";
        }

        Log.Info("NetSession", $"Клиент подключён: PlayerId {client.LocalPlayerId}, слот {client.Slot}, хост «{client.HostName}».");
        LobbyChanged?.Invoke();
    }

    private void SetRoomInfo(string code, string relayHost, int relayPort)
    {
        RoomCode = code;
        RelayHost = relayHost;
        RelayPort = relayPort;
    }

    // ------------------------------------------------------------------ Подписка на события Core

    private void WireHost(RoomHost host, RelayHostConnector? connector)
    {
        _wiredHost = true;
        host.LobbyChanged += state => Post(() =>
        {
            if (!ReferenceEquals(_host, host))
            {
                return;
            }

            Lobby = state;
            FreeAccess = state.FreeAccess;
            ReportMasterLobbyChangeIfNeeded();
            LobbyChanged?.Invoke();
        });
        host.GameStarted += start => Post(() =>
        {
            if (!ReferenceEquals(_host, host))
            {
                return;
            }

            Lobby = host.Lobby;
            FreeAccess = host.FreeAccess;
            ReportMasterLobbyChangeIfNeeded();
            LobbyChanged?.Invoke();
        });
        host.ChatBroadcast += chat => Post(() =>
        {
            if (ReferenceEquals(_host, host))
            {
                AddNetworkChat(chat);
            }
        });
        host.PingMarkerBroadcast += marker => Post(() =>
        {
            if (ReferenceEquals(_host, host))
            {
                PingMarkerReceived?.Invoke(marker);
            }
        });
        host.HubPresenceBroadcast += message => Post(() =>
        {
            if (!ReferenceEquals(_host, host))
            {
                return;
            }

            HubPresenceEvent presence = ToHubPresenceEvent(message);
            HubPresenceReceived?.Invoke(presence);
            if (presence.Left)
            {
                HubPresenceLeft?.Invoke(presence);
            }
        });
        host.ArcadeStateBroadcast += message => Post(() =>
        {
            if (ReferenceEquals(_host, host))
            {
                ArcadeStateReceived?.Invoke(message);
            }
        });
        host.ArcadeResultBroadcast += message => Post(() =>
        {
            if (ReferenceEquals(_host, host))
            {
                ArcadeResultReceived?.Invoke(message);
            }
        });
        host.DrawingBoardStateBroadcast += message => Post(() =>
        {
            if (ReferenceEquals(_host, host))
            {
                DrawingBoardStateReceived?.Invoke(message);
            }
        });
        host.PeerJoined += (id, name) => Post(() =>
        {
            if (ReferenceEquals(_host, host))
            {
                AddChat(0, string.Empty, $"{name} (слот {id}) подключился к комнате.", isSystem: true);
            }
        });
        host.PeerLeft += (id, name) => Post(() =>
        {
            if (ReferenceEquals(_host, host))
            {
                AddChat(0, string.Empty, $"{name} (слот {id}) покинул комнату.", isSystem: true);
            }
        });
        host.CommandRejected += (id, type, reason) => Post(() =>
        {
            if (!ReferenceEquals(_host, host))
            {
                return;
            }

            string text = reason == "host"
                ? $"Игрок {id}: команда «{type}» доступна только хосту."
                : $"Игрок {id}: команда «{type}» не входит в его роль.";
            AddChat(0, string.Empty, text, isSystem: true);
        });

        if (connector is not null)
        {
            connector.RelayError += error => Post(() =>
            {
                if (_leaving || !ReferenceEquals(_relayConnector, connector) || !ReferenceEquals(_host, host))
                {
                    return;
                }

                string message = error switch
                {
                    "room_closed" => "Комната закрыта на сервере (relay).",
                    "expired" => "Время жизни комнаты истекло (нет heartbeat).",
                    "server_shutdown" => "Relay-сервер остановлен.",
                    _ => $"Связь с relay потеряна: {error}",
                };
                HandleLost(message);
            });
            connector.Closed += _ => Post(() =>
            {
                if (_leaving || !ReferenceEquals(_relayConnector, connector) || !ReferenceEquals(_host, host))
                {
                    return;
                }

                HandleLost("Соединение с relay закрыто.");
            });
        }
    }

    private void WireClient(RoomClient client)
    {
        _wiredClient = true;
        client.LobbyChanged += state => Post(() =>
        {
            if (!ReferenceEquals(_client, client))
            {
                return;
            }

            Lobby = state;
            FreeAccess = state.FreeAccess;
            LobbyChanged?.Invoke();
        });
        client.GameStarted += start => Post(() =>
        {
            if (!ReferenceEquals(_client, client))
            {
                return;
            }

            WorldSeed = start.WorldSeed;
            RunIndex = start.RunIndex;
            Lobby = client.Lobby;
            FreeAccess = client.FreeAccess;
            GameContext.StartNew(WorldSeed);
            _gameStarted = true;
            StatusMessage = "Игра запущена хостом.";
            GameStarted?.Invoke();
            LobbyChanged?.Invoke();
        });
        client.ChatReceived += chat => Post(() =>
        {
            if (ReferenceEquals(_client, client))
            {
                AddNetworkChat(chat);
            }
        });
        client.PingMarkerReceived += marker => Post(() =>
        {
            if (ReferenceEquals(_client, client))
            {
                PingMarkerReceived?.Invoke(marker);
            }
        });
        client.HubPresenceReceived += presence => Post(() =>
        {
            if (!ReferenceEquals(_client, client))
            {
                return;
            }

            HubPresenceReceived?.Invoke(presence);
            if (presence.Left)
            {
                HubPresenceLeft?.Invoke(presence);
            }
        });
        client.ArcadeStateReceived += message => Post(() =>
        {
            if (ReferenceEquals(_client, client))
            {
                ArcadeStateReceived?.Invoke(message);
            }
        });
        client.ArcadeResultReceived += message => Post(() =>
        {
            if (ReferenceEquals(_client, client))
            {
                ArcadeResultReceived?.Invoke(message);
            }
        });
        client.DrawingBoardStateReceived += message => Post(() =>
        {
            if (ReferenceEquals(_client, client))
            {
                DrawingBoardStateReceived?.Invoke(message);
            }
        });
        client.ErrorReceived += error => Post(() =>
        {
            if (!ReferenceEquals(_client, client))
            {
                return;
            }

            if (error.Message.StartsWith("unexpected:arcade_", StringComparison.Ordinal))
            {
                if (!_arcadeUnsupportedShown)
                {
                    _arcadeUnsupportedShown = true;
                    const string unsupported = "Хост не поддерживает сетевые столы (старая версия игры).";
                    AddChat(0, string.Empty, unsupported, isSystem: true);
                    ErrorOccurred?.Invoke(unsupported);
                }

                return;
            }

            if (error.Message.StartsWith("unexpected:" + NetMessageTypes.DrawingBoardSubmit, StringComparison.Ordinal))
            {
                if (!_drawingBoardUnsupportedShown)
                {
                    _drawingBoardUnsupportedShown = true;
                    const string unsupported = "Хост не поддерживает общую доску буфета (старая версия игры).";
                    AddChat(0, string.Empty, unsupported, isSystem: true);
                    ErrorOccurred?.Invoke(unsupported);
                }

                return;
            }

            string text = DescribeClientError(error.Message);
            if (error.Message == "malformed" && client.HubPresenceUnsupported)
            {
                if (_hubPresenceErrorShown)
                {
                    return;
                }

                _hubPresenceErrorShown = true;
                text = "Хост не поддерживает присутствие игроков на станции (старая версия игры).";
            }

            if (text.Length > 0)
            {
                AddChat(0, string.Empty, text, isSystem: true);
                ErrorOccurred?.Invoke(text);
            }
        });
        client.Disconnected += reason => Post(() =>
        {
            if (_leaving || !ReferenceEquals(_client, client) || Mode != NetSessionMode.Client)
            {
                return;
            }

            HandleLost(MultiplayerText.DisconnectReason(reason));
        });
        client.SnapshotReceived += snapshot =>
        {
            if (ReferenceEquals(_client, client))
            {
                _pendingSnapshots.Enqueue(snapshot);
            }
        };
    }

    private void DetachEvents()
    {
        // Core-объекты закрываются в Leave(); обработчики проверяют ReferenceEquals и флаг _leaving.
        _wiredHost = false;
        _wiredClient = false;
    }

    private static string DescribeClientError(string message)
    {
        if (message.StartsWith("command_denied:role:", StringComparison.Ordinal))
        {
            string type = message["command_denied:role:".Length..];
            return $"Это не ваша вахта: команда «{type}» недоступна вашей роли.";
        }

        if (message.StartsWith("command_denied:host:", StringComparison.Ordinal))
        {
            return "Эта команда доступна только хосту.";
        }

        if (message == "role_locked")
        {
            return "Роль уже зафиксирована: смена ролей доступна только в лобби.";
        }

        return message switch
        {
            "command_invalid" => "Хост отклонил команду (некорректные параметры).",
            "invalid_role" => "Хост отклонил роль.",
            "not_started" => "Игра ещё не начата.",
            "ping_throttled" => "Пинг слишком частый: подождите полсекунды.",
            "ping_invalid" => "Хост отклонил пинг-маркер (некорректные данные).",
            "hub_presence_invalid" => "Хост отклонил присутствие в хабе (некорректные данные).",
            "unexpected:ping_marker" => "Хост не поддерживает пинг-маркеры (старая версия).",
            "unexpected:hub_presence" => "Хост не поддерживает присутствие игроков на станции (старая версия).",
            "arcade_not_found" => "Стол не найден — возможно, хост его закрыл.",
            "arcade_full" => "Все места за столом заняты — можно наблюдать.",
            "arcade_forbidden" => "Это действие за столом недоступно.",
            "arcade_wrong_phase" => "Действие сейчас недоступно (не та фаза стола).",
            "arcade_not_ready" => "Не все игроки готовы — старт отложен.",
            "arcade_not_your_turn" => "Сейчас ход другого игрока.",
            "arcade_throttled" => "Слишком частый ввод — чуть медленнее.",
            "arcade_invalid" => "Хост отклонил ввод за столом (некорректные данные).",
            "arcade_limit" => "Достигнут лимит одновременных столов.",
            "arcade_busy" => "Вы уже за другим столом — сначала выйдите.",
            "arcade_not_enough_players" => "Нужно минимум два игрока за столом.",
            "arcade_exists" => "Стол с таким именем уже есть.",
            _ => string.Empty,
        };
    }

    private void HandleLost(string message)
    {
        if (_leaving || Mode == NetSessionMode.Off)
        {
            return;
        }

        StopCelebrationServer();
        Mode = NetSessionMode.Off;
        StatusMessage = message;
        AddChat(0, string.Empty, message, isSystem: true);
        Disconnected?.Invoke(message);
    }

    // ------------------------------------------------------------------ Главный поток: события и чат

    private void Post(Action action) => _mainQueue.Enqueue(action);

    private void PumpMainQueue()
    {
        for (int i = 0; i < 256 && _mainQueue.TryDequeue(out Action? action); i++)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Log.Warning("NetSession", $"Ошибка обработчика сетевого события: {ex.Message}");
            }
        }
    }

    private void DrainSnapshots()
    {
        for (int i = 0; i < 32 && _pendingSnapshots.TryDequeue(out SimulationSnapshot? snapshot); i++)
        {
            SnapshotReceived?.Invoke(snapshot);
        }
    }

    private void AddNetworkChat(ChatServerMessage chat)
    {
        ChatChannel channel = ChatChannels.FromWire(chat.Channel);
        bool isSystem = chat.From <= 0 || channel == ChatChannel.System;
        if (isSystem)
        {
            channel = ChatChannel.System;
        }

        AddChat(chat.From, chat.FromName, chat.Text, isSystem, channel, chat.To, chat.ToName ?? string.Empty);
    }

    private void AddChat(
        int from,
        string fromName,
        string text,
        bool isSystem,
        ChatChannel channel = ChatChannel.System,
        int to = 0,
        string toName = "")
    {
        if (isSystem)
        {
            channel = ChatChannel.System;
        }

        var entry = new NetChatEntry(from, fromName ?? string.Empty, text ?? string.Empty, isSystem, channel, to, toName ?? string.Empty);
        _chatHistory.Add(entry);
        while (_chatHistory.Count > MaxChatHistory)
        {
            _chatHistory.RemoveAt(0);
        }

        ChatReceived?.Invoke(entry);
    }

    private void ReportMasterLobbyChangeIfNeeded()
    {
        if (Mode != NetSessionMode.HostingRelay || _host is null || _hostToken.Length == 0)
        {
            return;
        }

        string status = _host.Status == RoomPhase.Playing ? "playing" : "lobby";
        int players = Lobby?.Players.Count ?? 1;
        if (status != _reportedMasterStatus || players != _reportedMasterPlayers)
        {
            ScheduleHeartbeat();
        }
    }

    private static HubPresenceEvent ToHubPresenceEvent(HubPresenceMessage message)
        => new(
            message.PlayerId,
            message.Slot,
            message.Name,
            message.X,
            message.Y,
            message.Z,
            message.Yaw,
            message.Anim,
            message.Id,
            message.Left);

    private void ScheduleHeartbeat()
    {
        string master = _masterUrl;
        string code = RoomCode;
        string token = _hostToken;
        int players = Lobby?.Players.Count ?? 1;
        string status = _host is not null && _host.Status == RoomPhase.Playing ? "playing" : "lobby";
        _reportedMasterStatus = status;
        _reportedMasterPlayers = players;
        _heartbeatTimer = 0.0;
        if (code.Length == 0 || token.Length == 0)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await MasterApiClient.HeartbeatAsync(master, code, token, players, status).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Log.Warning("NetSession", $"Heartbeat мастера не прошёл: {ex.Message}");
                Post(() =>
                {
                    if (Mode == NetSessionMode.HostingRelay)
                    {
                        StatusMessage = "Мастер не отвечает на heartbeat (комната может истечь).";
                    }
                });
            }
        });
    }

    private static async Task DeleteRoomBestEffortAsync(string master, string code, string token)
    {
        try
        {
            await MasterApiClient.DeleteRoomAsync(master, code, token).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Log.Warning("NetSession", $"Не удалось удалить комнату на мастере: {ex.Message}");
        }
    }

    private void StartCelebrationServer()
    {
        StopCelebrationServer();
        DateTime now = CelebrationClock();
        if (!CelebrationLoopbackServer.IsCelebrationDay(now))
        {
            return;
        }

        RoomHost? host = _host;
        if (host is null || !IsHost)
        {
            return;
        }

        string roomCode = RoomCode;
        var server = new CelebrationLoopbackServer(CelebrationLoopbackServer.DefaultPort, CelebrationClock);
        bool started = server.Start(() =>
        {
            return CelebrationStatsFactory.Build(
                host.HostName,
                roomCode,
                host.Lobby,
                host.LatestSnapshot,
                host.WorldSeed,
                host.RunIndex,
                now,
                CelebrationClock());
        });
        if (!started)
        {
            server.Dispose();
            return;
        }

        _celebrationServer = server;
    }

    private void StopCelebrationServer()
    {
        CelebrationLoopbackServer? server = _celebrationServer;
        _celebrationServer = null;
        if (server is null)
        {
            return;
        }

        try
        {
            server.Dispose();
        }
        catch (Exception ex)
        {
            Log.Debug("NetSession", $"Остановка локального сервера: {ex.Message}");
        }
    }

    private static ulong NewWorldSeed() => ((ulong)GD.Randi() << 32) ^ GD.Randi();
}
