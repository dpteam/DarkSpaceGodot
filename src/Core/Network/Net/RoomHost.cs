using System;
using System.Collections.Generic;
using System.Diagnostics;
using DarkSpace.Core.Arcade;
using DarkSpace.Core.Chat;
using DarkSpace.Core.Data;
using DarkSpace.Core.Minigames;
using DarkSpace.Core.Simulation;
using DarkSpace.Core.Social.DrawingBoard;
using DarkSpace.Core.Utils.Logging;

namespace DarkSpace.Core.Network.Net;

/// <summary>
/// Сессионный движок listen-server комнаты (Option A «общий корабль»), не зависящий от сокетов.
/// </summary>
/// <remarks>
/// <para>
/// Хост занимает слот 0 / <c>PlayerId = 1</c> (роль <see cref="NetRole.Pilot"/>), удалённые клиенты —
/// слоты 1..3 / <c>PlayerId = 2..4</c>. Комната проходит фазы <see cref="RoomPhase.Lobby"/> →
/// <see cref="RoomPhase.Playing"/>. В лобби хост принимает <c>hello</c>, <c>ready</c>, <c>role</c>,
/// <c>chat</c>, <c>ping</c>; в игре — <c>command</c>, <c>chat</c>, <c>ping</c> и рассылает
/// <c>snapshot</c> каждый 3-й тик 60 Гц (20 Гц).
/// </para>
/// <para>
/// Класс потокобезопасен: методы можно вызывать из игрового цикла и receive-потоков коннекторов.
/// События могут приходить на фоновом потоке получателя — UI должен маршалить их в главный поток.
/// </para>
/// </remarks>
public sealed class RoomHost : IDisposable
{
    /// <summary>Длительность фиксированного тика симуляции (1/60 с).</summary>
    public const double FixedDeltaSeconds = 1.0 / 60.0;

    /// <summary>Максимум фиксированных шагов за один вызов <see cref="Step(double)"/>.</summary>
    public const int MaxSimStepsPerFrame = 5;

    /// <summary>Интервал пинга хоста клиентам в секундах.</summary>
    public const double HostPingIntervalSeconds = 2.0;

    private readonly object _sync = new();
    private readonly List<PeerSession> _sessions = new();
    private readonly Dictionary<int, PeerSession> _players = new();
    private readonly ulong _worldSeed;
    private readonly int _runIndex;
    private readonly string _hostName;
    private readonly int _maxPlayers;
    private readonly int? _configuredInitialMissionOfferIndex;
    private readonly string _roomCode;
    private readonly ArcadeTableManager _arcade;
    private readonly DrawingBoardHost _drawingBoard = new();
    private int _pendingDrawingAuthorId;
    private string _pendingDrawingActionWire = string.Empty;
    private bool _pendingDrawingState;
    private int _arcadeTickCounter;
    private WorldSimulation? _simulation;
    private SimulationSnapshot? _latestSnapshot;
    private RoomPhase _phase = RoomPhase.Lobby;
    private bool _closed;
    private bool _freeAccess;
    private FlightMode _flightMode = FlightMode.EliteAligned;
    private double _accumulator;
    private double _pingTimer;
    private long _nextPingMarkerId;
    private double _hostLastPingMarkerSimTime = double.NegativeInfinity;
    private long _nextHubPresenceId;
    private double _hostLastHubPresenceSimTime = double.NegativeInfinity;
    private bool _hostHubPresent;

    /// <summary>
    /// Создаёт комнату-хост.
    /// </summary>
    /// <param name="worldSeed">Мировой сид вселенной.</param>
    /// <param name="runIndex">Стартовый номер смены (0 — первая).</param>
    /// <param name="hostName">Имя хоста (санитизируется).</param>
    /// <param name="freeAccess">Свободный доступ: любой клиент может слать любые команды, кроме host-only.</param>
    /// <param name="maxPlayers">Максимум игроков, включая хоста (1..4, по умолчанию 4).</param>
    /// <param name="initialMissionOfferIndex">Стартовый контракт по умолчанию для <see cref="StartGame"/>.</param>
    /// <param name="roomCode">Код комнаты (входит в детерминированный сид аркадных столов; может быть пустым в direct-режиме).</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="runIndex"/> меньше 0 или <paramref name="maxPlayers"/> вне диапазона 1..4.
    /// </exception>
    public RoomHost(
        ulong worldSeed,
        int runIndex = 0,
        string hostName = "Host",
        bool freeAccess = false,
        int maxPlayers = NetDefaults.MaxPlayers,
        int? initialMissionOfferIndex = null,
        string roomCode = "")
    {
        if (runIndex < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(runIndex), runIndex, "Номер смены не может быть отрицательным.");
        }

        if (maxPlayers is < 1 or > NetDefaults.MaxPlayers)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxPlayers),
                maxPlayers,
                $"Максимум игроков должен быть в диапазоне 1..{NetDefaults.MaxPlayers}.");
        }

        _worldSeed = worldSeed;
        _runIndex = runIndex;
        _hostName = NetTextSanitizer.SanitizeName(hostName);
        if (_hostName.Length == 0)
        {
            _hostName = "Host";
        }

        _freeAccess = freeAccess;
        _maxPlayers = maxPlayers;
        _configuredInitialMissionOfferIndex = initialMissionOfferIndex;
        _roomCode = string.IsNullOrWhiteSpace(roomCode) ? string.Empty : roomCode.Trim().ToUpperInvariant();
        _arcade = new ArcadeTableManager(_worldSeed, _roomCode, NetDefaults.HostPlayerId);
        _arcade.StateProduced += OnArcadeStateProduced;
        _arcade.ResultProduced += OnArcadeResultProduced;
    }

    /// <summary>Код комнаты, используемый в сидах аркадных столов (пусто в direct-режиме).</summary>
    public string RoomCode => _roomCode;

    /// <summary>Мировой сид комнаты.</summary>
    public ulong WorldSeed => _worldSeed;

    /// <summary>Стартовый номер смены.</summary>
    public int RunIndex => _runIndex;

    /// <summary>Санитизированное имя хоста.</summary>
    public string HostName => _hostName;

    /// <summary>Максимум игроков в комнате (включая хоста).</summary>
    public int MaxPlayers => _maxPlayers;

    /// <summary>PlayerId хоста (всегда 1).</summary>
    public int HostPlayerId => NetDefaults.HostPlayerId;

    /// <summary>Включён ли свободный доступ (любые команды клиентов, кроме host-only).</summary>
    public bool FreeAccess
    {
        get
        {
            lock (_sync)
            {
                return _freeAccess;
            }
        }
    }

    /// <summary>Текущая фаза комнаты.</summary>
    public RoomPhase Status
    {
        get
        {
            lock (_sync)
            {
                return _phase;
            }
        }
    }

    /// <summary>Идёт ли игра (симуляция создана и тикает).</summary>
    public bool IsRunning
    {
        get
        {
            lock (_sync)
            {
                return _phase == RoomPhase.Playing && _simulation is not null && !_closed;
            }
        }
    }

    /// <summary>Закрыта ли комната.</summary>
    public bool IsClosed
    {
        get
        {
            lock (_sync)
            {
                return _closed;
            }
        }
    }

    /// <summary>
    /// Последний снимок мира для локального UI хоста (обновляется каждый тик 60 Гц после старта;
    /// до старта — <see langword="null"/>).
    /// </summary>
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

    /// <summary>Текущее состояние лобби/ростера (свежая копия).</summary>
    public LobbyState Lobby
    {
        get
        {
            lock (_sync)
            {
                return BuildLobbyStateLocked();
            }
        }
    }

    /// <summary>Игроки комнаты (хост первым, затем по слоту).</summary>
    public IReadOnlyList<LobbyPlayerDto> Players => Lobby.Players;

    /// <summary>
    /// Счётчик попыток тарана чёрной дыры на полной скорости у авторитарной симуляции хоста
    /// (для достижения «Бонус за безумный трюк»); до старта игры — ноль.
    /// </summary>
    public int BlackHoleRamAttempts
    {
        get
        {
            lock (_sync)
            {
                return _simulation?.BlackHoleRamAttempts ?? 0;
            }
        }
    }

    /// <summary>Режим полёта общего корабля. Выбирается в лобби, по умолчанию EliteAligned.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Неизвестный режим полёта.</exception>
    /// <exception cref="InvalidOperationException">Попытка сменить режим после старта.</exception>
    public FlightMode FlightMode
    {
        get
        {
            lock (_sync)
            {
                return _flightMode;
            }
        }
        set
        {
            lock (_sync)
            {
                if (!Enum.IsDefined(value))
                {
                    throw new ArgumentOutOfRangeException(nameof(value), value, "Неизвестный режим полёта.");
                }

                if (_simulation is not null && value != _flightMode)
                {
                    throw new InvalidOperationException("Режим полёта уже передан экипажу.");
                }

                _flightMode = value;
            }
        }
    }

    /// <summary>Событие изменения лобби/ростера/фазы (в том числе при join/leave/ready/role/start).</summary>
    public event Action<LobbyState>? LobbyChanged;

    /// <summary>Событие старта игры хостом (передаётся сообщение <c>start</c>).</summary>
    public event Action<StartMessage>? GameStarted;

    /// <summary>Событие подключения игрока в лобби (PlayerId, имя).</summary>
    public event Action<int, string>? PeerJoined;

    /// <summary>Событие отключения игрока (PlayerId, имя).</summary>
    public event Action<int, string>? PeerLeft;

    /// <summary>Событие отклонения удалённой команды (PlayerId, тип, причина: role/host).</summary>
    public event Action<int, CommandType, string>? CommandRejected;

    /// <summary>Событие принятия команды в очередь симуляции (PlayerId, тип).</summary>
    public event Action<int, CommandType>? CommandAccepted;

    /// <summary>Событие широковещательного чата (включая сообщения хоста).</summary>
    public event Action<ChatServerMessage>? ChatBroadcast;

    /// <summary>Событие широковещательного пинг-маркера (включая пинг хоста).</summary>
    public event Action<PingMarkerMessage>? PingMarkerBroadcast;

    /// <summary>Событие широковещательного присутствия в хабе станции (включая присутствие хоста).</summary>
    public event Action<HubPresenceMessage>? HubPresenceBroadcast;

    /// <summary>Событие широковещательного состояния аркадного стола в буфете (включая локальные действия хоста).</summary>
    public event Action<ArcadeStateMessage>? ArcadeStateBroadcast;

    /// <summary>Событие широковещательного результата аркадного матча в буфете.</summary>
    public event Action<ArcadeResultMessage>? ArcadeResultBroadcast;

    /// <summary>Событие широковещательного снимка стенной доски буфета (включая действия хоста).</summary>
    public event Action<DrawingBoardStateMessage>? DrawingBoardStateBroadcast;

    /// <summary>Событие закрытия комнаты.</summary>
    public event Action? Closed;

    /// <summary>
    /// Регистрирует новое peer-соединение (например, от <see cref="DirectHostListener"/> или
    /// <see cref="RelayHostConnector"/>). Первым кадром ожидается <c>hello</c>.
    /// </summary>
    /// <param name="link">Ссылка на удалённого peer.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="link"/> равен <see langword="null"/>.</exception>
    public void AddPeer(IPeerLink link)
    {
        ArgumentNullException.ThrowIfNull(link);
        string? closeReason = null;
        IPeerLink? evicted = null;
        lock (_sync)
        {
            if (_closed)
            {
                closeReason = "host_closed";
            }
            else if (FindSessionLocked(link) is not null)
            {
                // Та же ссылка уже зарегистрирована: вторая сессия осталась бы «сиротой»
                // (её нельзя найти по ссылке), а кадры обрабатывались бы дважды.
                Log.Warning("RoomHost", $"Peer {link.PeerId} уже зарегистрирован — повторная регистрация проигнорирована.");
            }
            else
            {
                // Молчащее соединение (не прислало hello) не занимает слот, но занимает сокет
                // и задачу чтения. Без лимита поток «пустых» подключений копил бы сессии вечно,
                // а уперевшись в лимит — навсегда закрыл бы вход живым игрокам. Поэтому
                // вытесняем самое старое молчащее соединение: новый игрок входит всегда.
                if (CountPendingPeersLocked() >= NetDefaults.MaxPendingPeers)
                {
                    evicted = EvictOldestPendingLocked();
                }

                var session = new PeerSession(link);
                _sessions.Add(session);
                link.FrameReceived += OnPeerFrame;
                link.Closed += OnPeerClosed;
            }
        }

        if (evicted is not null)
        {
            try
            {
                evicted.Close("pending_evicted");
            }
            catch (Exception ex)
            {
                Log.Warning("RoomHost", $"Не удалось закрыть вытесненный peer: {ex.Message}");
            }
        }

        if (closeReason is not null)
        {
            try
            {
                link.Close(closeReason);
            }
            catch (Exception ex)
            {
                Log.Warning("RoomHost", $"Не удалось закрыть peer ({closeReason}): {ex.Message}");
            }
        }
    }

    /// <summary>Считает соединения, которые ещё не прошли <c>hello</c> (не занимают слот).</summary>
    private int CountPendingPeersLocked()
    {
        int pending = 0;
        for (int i = 0; i < _sessions.Count; i++)
        {
            PeerSession session = _sessions[i];
            if (!session.Joined && !session.IsClosed)
            {
                pending++;
            }
        }

        return pending;
    }

    /// <summary>Убирает из комнаты самое старое соединение без <c>hello</c> и возвращает его ссылку.</summary>
    private IPeerLink? EvictOldestPendingLocked()
    {
        for (int i = 0; i < _sessions.Count; i++)
        {
            PeerSession session = _sessions[i];
            if (session.Joined || session.IsClosed)
            {
                continue;
            }

            _sessions.RemoveAt(i);
            session.Link.FrameReceived -= OnPeerFrame;
            session.Link.Closed -= OnPeerClosed;
            session.IsClosed = true;
            Log.Warning(
                "RoomHost",
                $"Peer {session.Link.PeerId} вытеснен: превышен лимит соединений без hello ({NetDefaults.MaxPendingPeers}).");
            return session.Link;
        }

        return null;
    }

    /// <summary>
    /// Включает/выключает свободный доступ клиентов к любым командам, кроме host-only.
    /// Изменение рассылается клиентам в сообщении <c>lobby</c> (поле <c>freeAccess</c>).
    /// </summary>
    /// <param name="enabled">Новое значение.</param>
    public void SetFreeAccess(bool enabled)
    {
        lock (_sync)
        {
            if (_closed || _freeAccess == enabled)
            {
                return;
            }

            _freeAccess = enabled;
            BroadcastLobbyLocked();
        }
    }

    /// <summary>
    /// Меняет роль удалённого игрока (host-only локальный API для UI лобби).
    /// Пилот среди удалённых клиентов может быть только один: при назначении нового Пилота
    /// прежний удалённый Пилот переводится на роль по умолчанию своего слота.
    /// </summary>
    /// <param name="playerId">PlayerId клиента (2..4).</param>
    /// <param name="role">Новая роль.</param>
    /// <returns><see langword="true"/>, если игрок найден и роль изменена.</returns>
    public bool SetPlayerRole(int playerId, NetRole role)
    {
        lock (_sync)
        {
            if (_closed || _phase != RoomPhase.Lobby || !_players.TryGetValue(playerId, out PeerSession? session))
            {
                return false;
            }

            AssignRemoteRoleLocked(session, role);
            BroadcastLobbyLocked();
            return true;
        }
    }

    private void AssignRemoteRoleLocked(PeerSession target, NetRole role)
    {
        if (role == NetRole.Pilot)
        {
            foreach (PeerSession other in _players.Values)
            {
                if (!ReferenceEquals(other, target) && other.Role == NetRole.Pilot)
                {
                    other.Role = DefaultRoleForSlot(other.Slot ?? (other.PlayerId ?? 2) - 1);
                }
            }
        }

        target.Role = role;
    }

    /// <summary>
    /// Запускает игру: создаёт <see cref="WorldSimulation"/> с тем же конструктором, что и
    /// <see cref="GameServer"/>, рассылает <c>start</c>, <c>lobby</c> (<c>playing</c>) и первый снимок.
    /// </summary>
    /// <param name="initialMissionOfferIndex">
    /// Абсолютный индекс стартового контракта; <see langword="null"/> — использовать значение из
    /// конструктора (если оно не задано, контракт не активируется).
    /// </param>
    /// <returns><see langword="true"/>, если игра запущена; <see langword="false"/>, если уже идёт.</returns>
    /// <exception cref="InvalidOperationException">Комната закрыта.</exception>
    public bool StartGame(int? initialMissionOfferIndex = null)
    {
        lock (_sync)
        {
            if (_closed)
            {
                throw new InvalidOperationException("Комната закрыта.");
            }

            if (_phase != RoomPhase.Lobby || _simulation is not null)
            {
                return false;
            }

            int? effectiveOfferIndex = initialMissionOfferIndex ?? _configuredInitialMissionOfferIndex;
            var simulation = new WorldSimulation(
                _worldSeed,
                runIndex: _runIndex,
                initialMissionOfferIndex: effectiveOfferIndex);
            simulation.FlightMode = _flightMode;
            _simulation = simulation;
            _phase = RoomPhase.Playing;
            _accumulator = 0;
            _pingTimer = 0;
            _nextHubPresenceId = 0;
            _hostLastHubPresenceSimTime = double.NegativeInfinity;
            _hostHubPresent = false;
            foreach (PeerSession session in _players.Values)
            {
                session.LastHubPresenceSimTime = double.NegativeInfinity;
                session.HubPresent = false;
            }

            _latestSnapshot = simulation.CaptureSnapshot();

            var start = new StartMessage(_worldSeed, _runIndex, effectiveOfferIndex, simulation.FlightMode);
            string startJson = NetMessageCodec.Encode(start);
            byte[] startFrame = NetFrameCodec.EncodeFrame(startJson);
            List<PeerSession> targets = JoinedSessionsLocked();
            for (int i = 0; i < targets.Count; i++)
            {
                SendRawLocked(targets[i], startJson, startFrame);
            }

            BroadcastLobbyLocked();
            BroadcastSnapshotLocked(_latestSnapshot);

            // Доска буфета живёт в комнате: новый экипаж сразу получает текущий рисунок.
            _drawingBoard.ResetAuthority();
            BroadcastDrawingBoardStateLocked(0, string.Empty);
            GameStarted?.Invoke(start);
            return true;
        }
    }

    /// <summary>
    /// Ставит локальную команду хоста (PlayerId принудительно = 1) в очередь симуляции.
    /// </summary>
    /// <param name="command">Команда.</param>
    /// <returns><see langword="true"/>, если команда принята; <see langword="false"/>, если игра не идёт.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="command"/> равен <see langword="null"/>.</exception>
    public bool SubmitLocalCommand(IGameCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        lock (_sync)
        {
            if (_closed || _phase != RoomPhase.Playing || _simulation is null)
            {
                return false;
            }

            if (!NetCommandHelper.HasFiniteNumbers(command))
            {
                return false;
            }

            IGameCommand normalized = NetCommandHelper.WithPlayerId(command, NetDefaults.HostPlayerId);
            _simulation.Enqueue(normalized);
            CommandAccepted?.Invoke(NetDefaults.HostPlayerId, command.Type);
            return true;
        }
    }

    /// <summary>Отправляет сообщение чата от имени хоста (PlayerId 1) всем подключённым игрокам.</summary>
    /// <param name="text">Текст сообщения (санитизируется, до 200 символов).</param>
    public void SendHostChat(string text) => SendHostChat(text, ChatChannel.General, null);

    /// <summary>
    /// Отправляет сообщение чата от имени хоста в выбранный канал (личное — только адресату,
    /// системное/общее/экипаж/локальное — всем; фильтр мата применяется на хосте).
    /// </summary>
    /// <param name="text">Текст сообщения (санитизируется и цензурируется).</param>
    /// <param name="channel">Канал назначения.</param>
    /// <param name="toName">Имя получателя для <see cref="ChatChannel.Direct"/>.</param>
    public void SendHostChat(string text, ChatChannel channel, string? toName = null)
    {
        string clean = NetTextSanitizer.SanitizeChat(text);
        if (clean.Length == 0)
        {
            return;
        }

        clean = ChatTextSanitizer.Censor(clean, out _);
        lock (_sync)
        {
            if (_closed)
            {
                return;
            }

            if (channel == ChatChannel.Direct)
            {
                SendHostDirectChatLocked(clean, toName);
                return;
            }

            string? wire = channel == ChatChannel.General ? null : ChatChannels.ToWire(channel);
            BroadcastChatLocked(new ChatServerMessage(NetDefaults.HostPlayerId, _hostName, clean, wire));
        }
    }

    /// <summary>
    /// Отправляет пинг-маркер от имени хоста (PlayerId 1) всем подключённым игрокам.
    /// Доступно только в фазе <see cref="RoomPhase.Playing"/> и не чаще
    /// <see cref="PingMarkerRules.CooldownSeconds"/> по модельному времени.
    /// </summary>
    /// <param name="kind">Тип пинга.</param>
    /// <param name="position">Позиция в AU (должна быть конечной и в пределах лимита).</param>
    /// <param name="targetBodyIndex">Индекс цели-тела (<c>-2</c> — станция, <c>-1</c> — нет).</param>
    /// <param name="id">Необязательный номер пинга (если ≤ 0, хост назначит свой).</param>
    /// <returns><see langword="true"/>, если пинг принят и разослан.</returns>
    public bool SendHostPingMarker(PingMarkerKind kind, Vector3D position, int targetBodyIndex = -1, long id = 0)
    {
        lock (_sync)
        {
            if (_closed || _phase != RoomPhase.Playing || _simulation is null)
            {
                return false;
            }

            if (!PingMarkerRules.IsValidPosition(position))
            {
                return false;
            }

            double simTime = _simulation.SimTime;
            if (!PingMarkerRules.IsCooldownElapsed(_hostLastPingMarkerSimTime, simTime))
            {
                return false;
            }

            _hostLastPingMarkerSimTime = simTime;
            long markerId = id > 0 ? id : ++_nextPingMarkerId;
            var message = new PingMarkerMessage(
                NetDefaults.HostPlayerId,
                NetDefaults.HostSlot,
                _hostName,
                PingMarkerCatalog.ToWire(kind),
                position.X,
                position.Y,
                position.Z,
                PingMarkerRules.NormalizeTargetIndex(targetBodyIndex),
                simTime,
                markerId);
            BroadcastPingMarkerLocked(message);
            return true;
        }
    }

    /// <summary>
    /// Отправляет присутствие хоста в хабе станции (PlayerId 1, слот 0) всем подключённым игрокам.
    /// Доступно только в фазе <see cref="RoomPhase.Playing"/> и не чаще 10 Гц (0.1 с модельного
    /// времени). Координаты клампятся в <see cref="HubPresenceRules.MaxCoordinateMeters"/>.
    /// </summary>
    /// <param name="x">Координата X, метры.</param>
    /// <param name="y">Координата Y, метры.</param>
    /// <param name="z">Координата Z, метры.</param>
    /// <param name="yaw">Поворот вокруг вертикальной оси, радианы.</param>
    /// <param name="anim">Идентификатор анимации/эмоции из белого списка.</param>
    /// <param name="id">Необязательный номер обновления (≤ 0 — хост назначит свой).</param>
    /// <returns><see langword="true"/>, если присутствие принято и разослано.</returns>
    public bool SendHostHubPresence(float x, float y, float z, float yaw, string anim, long id = 0)
    {
        lock (_sync)
        {
            if (_closed || _phase != RoomPhase.Playing || _simulation is null)
            {
                return false;
            }

            if (!HubPresenceRules.AreFinite(x, y, z, yaw))
            {
                return false;
            }

            double simTime = _simulation.SimTime;
            if (!HubPresenceRules.IsThrottleElapsed(_hostLastHubPresenceSimTime, simTime))
            {
                return false;
            }

            _hostLastHubPresenceSimTime = simTime;
            _hostHubPresent = true;
            long presenceId = id > 0 ? id : ++_nextHubPresenceId;
            var message = new HubPresenceMessage(
                NetDefaults.HostPlayerId,
                NetDefaults.HostSlot,
                _hostName,
                HubPresenceRules.ClampCoordinate(x),
                HubPresenceRules.ClampCoordinate(y),
                HubPresenceRules.ClampCoordinate(z),
                HubPresenceRules.NormalizeYaw(yaw),
                HubPresenceRules.NormalizeAnim(anim),
                presenceId,
                left: false);
            BroadcastHubPresenceLocked(message);
            return true;
        }
    }

    /// <summary>Сообщает клиентам, что хост покинул хаб станции (удаление его аватара).</summary>
    /// <returns><see langword="true"/>, если сообщение разослано.</returns>
    public bool SendHostHubPresenceLeft()
    {
        lock (_sync)
        {
            if (_closed || _phase != RoomPhase.Playing || _simulation is null || !_hostHubPresent)
            {
                return false;
            }

            _hostHubPresent = false;
            _hostLastHubPresenceSimTime = double.NegativeInfinity;
            var message = new HubPresenceMessage(
                NetDefaults.HostPlayerId,
                NetDefaults.HostSlot,
                _hostName,
                0.0,
                0.0,
                0.0,
                0.0,
                string.Empty,
                ++_nextHubPresenceId,
                left: true);
            BroadcastHubPresenceLocked(message);
            return true;
        }
    }

    /// <summary>Хост-авторитетный снимок стенной доски буфета (текущее состояние комнаты).</summary>
    public DrawingBoardSnapshot DrawingBoardSnapshot
    {
        get
        {
            lock (_sync)
            {
                return _drawingBoard.Snapshot();
            }
        }
    }

    /// <summary>
    /// Применяет действие хоста над стенной доской буфета (PlayerId принудительно = 1) и рассылает
    /// снимок экипажу (не чаще 10 Гц; порядок гарантирует хост).
    /// </summary>
    /// <param name="action">Строка действия <see cref="DrawingBoardActionCodec"/> (<c>s|…</c>, <c>c</c>, <c>u</c>).</param>
    /// <param name="revision">Ревизия доски, которую видел хост (диагностика).</param>
    /// <returns>Итог применения действия.</returns>
    public DrawingBoardActionResult SubmitDrawingBoardAction(string action, int revision = 0)
        => SubmitDrawingBoardAction(NetDefaults.HostPlayerId, action, revision);

    /// <summary>
    /// Применяет действие игрока над стенной доской буфета и рассылает снимок экипажу.
    /// Доступно только в фазе <see cref="RoomPhase.Playing"/>; для клиентов вызывается из
    /// <c>drawing_board_submit</c>.
    /// </summary>
    /// <param name="playerId">PlayerId автора (1 — хост).</param>
    /// <param name="action">Строка действия <see cref="DrawingBoardActionCodec"/>.</param>
    /// <param name="revision">Ревизия доски на стороне автора (диагностика, не блокирует применение).</param>
    /// <returns>Итог применения действия.</returns>
    public DrawingBoardActionResult SubmitDrawingBoardAction(int playerId, string action, int revision = 0)
    {
        lock (_sync)
        {
            if (_closed || _phase != RoomPhase.Playing || _simulation is null)
            {
                return new DrawingBoardActionResult(
                    false,
                    "not_started",
                    false,
                    _drawingBoard.Revision,
                    Math.Max(0, playerId));
            }

            return ApplyDrawingBoardActionLocked(playerId, action, revision);
        }
    }

    /// <summary>Отправляет текущий снимок доски всем подключённым игрокам (принудительно, без троттлинга).</summary>
    /// <returns><see langword="true"/>, если снимок разослан (фаза Playing).</returns>
    public bool PublishDrawingBoard()
    {
        lock (_sync)
        {
            if (_closed || _phase != RoomPhase.Playing || _simulation is null)
            {
                return false;
            }

            BroadcastDrawingBoardStateLocked(0, string.Empty);
            return true;
        }
    }

    /// <summary>
    /// Создаёт аркадный стол в буфете от имени локального хоста (хост автоматически садится
    /// на место 0). Доступно только в фазе <see cref="RoomPhase.Playing"/>.
    /// </summary>
    /// <param name="kind">Вид игры.</param>
    /// <param name="maxSeats">Максимум мест (2..4).</param>
    /// <param name="tableId">Желаемый идентификатор стола или <see langword="null"/> для автогенерации.</param>
    /// <returns>Результат операции с идентификатором стола.</returns>
    public ArcadeActionResult CreateArcadeTable(
        ArcadeGameKind kind,
        int maxSeats = ArcadeTableRules.MaxSeats,
        string? tableId = null)
    {
        lock (_sync)
        {
            ArcadeActionResult gate = CheckArcadePlayingLocked();
            return gate.Ok ? _arcade.CreateTable(NetDefaults.HostPlayerId, _hostName, kind, maxSeats, tableId) : gate;
        }
    }

    /// <summary>Занимает место (или становится наблюдателем) за аркадным столом от имени локального хоста.</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <param name="observe">Только наблюдать.</param>
    /// <returns>Результат операции.</returns>
    public ArcadeActionResult JoinArcadeTable(string tableId, bool observe = false)
    {
        lock (_sync)
        {
            ArcadeActionResult gate = CheckArcadePlayingLocked();
            return gate.Ok ? _arcade.Join(NetDefaults.HostPlayerId, _hostName, tableId, observe) : gate;
        }
    }

    /// <summary>Локальный хост покидает аркадный стол (выход хоста закрывает стол для всех).</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <returns>Результат операции.</returns>
    public ArcadeActionResult LeaveArcadeTable(string tableId)
    {
        lock (_sync)
        {
            ArcadeActionResult gate = CheckArcadePlayingLocked();
            return gate.Ok ? _arcade.Leave(NetDefaults.HostPlayerId, tableId) : gate;
        }
    }

    /// <summary>Устанавливает готовность локального хоста за аркадным столом (в лобби стола).</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <param name="ready">Готовность.</param>
    /// <returns>Результат операции.</returns>
    public ArcadeActionResult SetArcadeReady(string tableId, bool ready)
    {
        lock (_sync)
        {
            ArcadeActionResult gate = CheckArcadePlayingLocked();
            return gate.Ok ? _arcade.SetReady(NetDefaults.HostPlayerId, tableId, ready) : gate;
        }
    }

    /// <summary>Запускает матч за аркадным столом (только хост комнаты, все готовы, мест ≥ 2).</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <returns>Результат операции.</returns>
    public ArcadeActionResult StartArcadeTable(string tableId)
    {
        lock (_sync)
        {
            ArcadeActionResult gate = CheckArcadePlayingLocked();
            return gate.Ok ? _arcade.Start(NetDefaults.HostPlayerId, tableId) : gate;
        }
    }

    /// <summary>Отправляет игровой ввод локального хоста за аркадным столом.</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <param name="action">Действие ввода.</param>
    /// <param name="value">Первый числовой аргумент.</param>
    /// <param name="value2">Второй числовой аргумент.</param>
    /// <returns>Результат операции.</returns>
    public ArcadeActionResult SubmitArcadeInput(
        string tableId,
        ArcadeInputAction action,
        double value = 0.0,
        double value2 = 0.0)
    {
        lock (_sync)
        {
            ArcadeActionResult gate = CheckArcadePlayingLocked();
            return gate.Ok ? _arcade.Input(NetDefaults.HostPlayerId, tableId, action, value, value2) : gate;
        }
    }

    /// <summary>Голосует за реванш от имени локального хоста после завершённого матча.</summary>
    /// <param name="tableId">Идентификатор стола.</param>
    /// <returns>Результат операции.</returns>
    public ArcadeActionResult RequestArcadeRematch(string tableId)
    {
        lock (_sync)
        {
            ArcadeActionResult gate = CheckArcadePlayingLocked();
            return gate.Ok ? _arcade.Rematch(NetDefaults.HostPlayerId, tableId) : gate;
        }
    }

    /// <summary>
    /// Перемещает симуляцию хоста в систему (доступно после старта), сразу обновляет последний
    /// снимок хоста и рассылает его клиентам без дополнительного шага симуляции.
    /// </summary>
    /// <param name="galaxyIndex">Индекс галактики.</param>
    /// <param name="systemIndex">Индекс системы.</param>
    /// <exception cref="InvalidOperationException">Игра ещё не запущена.</exception>
    public void SetCurrentSystem(int galaxyIndex, int systemIndex)
    {
        lock (_sync)
        {
            if (_simulation is null)
            {
                throw new InvalidOperationException("Игра ещё не запущена.");
            }

            _simulation.SetCurrentSystem(galaxyIndex, systemIndex);
            _latestSnapshot = _simulation.CaptureSnapshot();
            BroadcastSnapshotLocked(_latestSnapshot);
        }
    }

    /// <summary>Административно переставляет корабль (доступно после старта, для тестов/загрузки).</summary>
    /// <param name="position">Позиция в AU.</param>
    /// <param name="velocity">Скорость в AU/с.</param>
    /// <exception cref="InvalidOperationException">Игра ещё не запущена.</exception>
    public void InitializeShip(Vector3D position, Vector3D velocity)
    {
        lock (_sync)
        {
            if (_simulation is null)
            {
                throw new InvalidOperationException("Игра ещё не запущена.");
            }

            _simulation.InitializeShip(position, velocity);
        }
    }

    /// <summary>
    /// Продвигает симуляцию хоста с фиксированным шагом 1/60 с через аккумулятор
    /// (не более <see cref="MaxSimStepsPerFrame"/> шагов за вызов, лишний backlog отбрасывается).
    /// </summary>
    /// <param name="deltaSeconds">Прошедшее реальное время.</param>
    /// <exception cref="ArgumentOutOfRangeException">Время отрицательно или не конечно.</exception>
    public void Step(double deltaSeconds)
    {
        if (!double.IsFinite(deltaSeconds) || deltaSeconds < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(deltaSeconds), deltaSeconds, "Дельта должна быть конечной и неотрицательной.");
        }

        lock (_sync)
        {
            if (_closed || _phase != RoomPhase.Playing || _simulation is null)
            {
                return;
            }

            _accumulator += deltaSeconds;
            int steps = 0;
            while (_accumulator >= FixedDeltaSeconds && steps < MaxSimStepsPerFrame)
            {
                StepFixedLocked();
                _accumulator -= FixedDeltaSeconds;
                steps++;
            }

            if (_accumulator >= FixedDeltaSeconds)
            {
                _accumulator = 0;
            }
        }
    }

    /// <summary>Продвигает симуляцию ровно на один фиксированный тик 1/60 с (для тестов и точного пейсинга).</summary>
    public void StepFixed()
    {
        lock (_sync)
        {
            if (_closed || _phase != RoomPhase.Playing || _simulation is null)
            {
                return;
            }

            StepFixedLocked();
        }
    }

    /// <summary>
    /// Закрывает комнату: рассылает <c>host_closed</c> всем peer, закрывает их соединения и
    /// поднимает событие <see cref="Closed"/>. Повторные вызовы безопасны.
    /// </summary>
    public void Close()
    {
        List<PeerSession> targets;
        lock (_sync)
        {
            if (_closed)
            {
                return;
            }

            _closed = true;
            targets = new List<PeerSession>(_sessions);
            _sessions.Clear();
            _players.Clear();
            string closeJson = NetMessageCodec.Encode(new HostClosedMessage());
            byte[] closeFrame = NetFrameCodec.EncodeFrame(closeJson);
            for (int i = 0; i < targets.Count; i++)
            {
                PeerSession session = targets[i];
                session.IsClosed = true;
                session.Link.FrameReceived -= OnPeerFrame;
                session.Link.Closed -= OnPeerClosed;
                try
                {
                    session.Link.SendEncodedFrame(closeJson, closeFrame);
                }
                catch (Exception ex)
                {
                    Log.Warning("RoomHost", $"Не удалось отправить host_closed: {ex.Message}");
                }

                try
                {
                    session.Link.Close("host_closed");
                }
                catch (Exception ex)
                {
                    Log.Warning("RoomHost", $"Не удалось закрыть peer: {ex.Message}");
                }
            }
        }

        Closed?.Invoke();
    }

    /// <inheritdoc />
    public void Dispose() => Close();

    private void StepFixedLocked()
    {
        WorldSimulation simulation = _simulation!;
        simulation.Advance(FixedDeltaSeconds);
        SimulationSnapshot snapshot = simulation.CaptureSnapshot();
        _latestSnapshot = snapshot;

        _pingTimer += FixedDeltaSeconds;
        if (_pingTimer >= HostPingIntervalSeconds)
        {
            _pingTimer = 0;
            SendHostPingsLocked();
        }

        // Аркадные столы в буфете тикают детерминированно: один аркадный тик (50 мс) на 3 фиксированных тика 60 Гц.
        _arcadeTickCounter++;
        if (_arcadeTickCounter >= ArcadeTableRules.HostTicksPerArcadeTick)
        {
            _arcadeTickCounter = 0;
            _arcade.Advance(ArcadeTableRules.ArcadeTickMs);
        }

        if (snapshot.Tick % NetDefaults.SnapshotEveryTicks == 0)
        {
            BroadcastSnapshotLocked(snapshot);
        }

        // Доска буфета: отложенный снимок уходит, как только истечёт окно троттлинга (10 Гц).
        TryBroadcastDrawingBoardLocked(simulation.SimTime);
    }

    private void OnPeerFrame(IPeerLink link, string json)
    {
        try
        {
            HandlePeerFrame(link, json);
        }
        catch (Exception ex)
        {
            Log.Warning("RoomHost", $"Ошибка обработки кадра peer {link.PeerId}: {ex.Message}");
        }
    }

    private void HandlePeerFrame(IPeerLink link, string json)
    {
        lock (_sync)
        {
            PeerSession? session = FindSessionLocked(link);
            if (session is null || session.IsClosed)
            {
                return;
            }

            NetMessage? message;
            try
            {
                message = NetMessageCodec.Decode(json);
            }
            catch (FormatException)
            {
                SendErrorLocked(session, "malformed");
                return;
            }

            HandleMessageLocked(session, message);
        }
    }

    private void HandleMessageLocked(PeerSession session, NetMessage message)
    {
        if (message is HelloMessage hello)
        {
            if (session.HasHello)
            {
                SendErrorLocked(session, "already_joined");
                return;
            }

            HandleHelloLocked(session, hello);
            return;
        }

        if (!session.Joined)
        {
            SendErrorLocked(session, "expected_hello");
            session.IsClosed = true;
            try
            {
                session.Link.Close("expected_hello");
            }
            catch (Exception ex)
            {
                Log.Warning("RoomHost", $"Не удалось закрыть соединение без hello: {ex.Message}");
            }

            return;
        }

        switch (message)
        {
            case ReadyMessage ready:
                if (_phase == RoomPhase.Lobby)
                {
                    session.Ready = ready.Ready;
                    BroadcastLobbyLocked();
                }

                break;

            case RoleMessage role:
                if (_phase != RoomPhase.Lobby)
                {
                    SendErrorLocked(session, "role_locked");
                }
                else if (!NetRoleParser.TryParse(role.Role, out NetRole parsed))
                {
                    SendErrorLocked(session, "invalid_role");
                }
                else
                {
                    AssignRemoteRoleLocked(session, parsed);
                    BroadcastLobbyLocked();
                }

                break;

            case CommandMessage command:
                HandleRemoteCommandLocked(session, command.Command);
                break;

            case ChatClientMessage chat:
                HandleClientChatLocked(session, chat.Text, chat.Channel, chat.ToName);
                break;

            case PingMarkerClientMessage marker:
                HandleClientPingMarkerLocked(session, marker);
                break;

            case HubPresenceClientMessage presence:
                HandleClientHubPresenceLocked(session, presence);
                break;

            case ArcadeCreateClientMessage arcadeCreate:
                HandleClientArcadeCreateLocked(session, arcadeCreate);
                break;

            case ArcadeJoinClientMessage arcadeJoin:
                HandleClientArcadeJoinLocked(session, arcadeJoin);
                break;

            case ArcadeLeaveClientMessage arcadeLeave:
                HandleClientArcadeLeaveLocked(session, arcadeLeave);
                break;

            case ArcadeInputClientMessage arcadeInput:
                HandleClientArcadeInputLocked(session, arcadeInput);
                break;

            case ArcadeRematchClientMessage arcadeRematch:
                HandleClientArcadeRematchLocked(session, arcadeRematch);
                break;

            case DrawingBoardSubmitClientMessage drawingBoardSubmit:
                HandleClientDrawingBoardSubmitLocked(session, drawingBoardSubmit);
                break;

            case DrawingBoardRequestClientMessage:
                HandleClientDrawingBoardRequestLocked(session);
                break;

            case PingMessage ping:
                SendRawLocked(session, NetMessageCodec.Encode(new PongMessage(ping.T)));
                break;

            case PongMessage pong:
                HandlePongLocked(session, pong);
                break;

            default:
                SendErrorLocked(session, $"unexpected:{message.Type}");
                break;
        }
    }

    private void HandleHelloLocked(PeerSession session, HelloMessage hello)
    {
        if (hello.Version != NetDefaults.ProtocolVersion)
        {
            SendRejectLocked(session, RejectMessage.ReasonVersion);
            return;
        }

        string name = NetTextSanitizer.SanitizeName(hello.PlayerName);
        if (name.Length == 0)
        {
            SendRejectLocked(session, RejectMessage.ReasonName);
            return;
        }

        if (_phase == RoomPhase.Playing)
        {
            SendRejectLocked(session, RejectMessage.ReasonLobbyFull);
            return;
        }

        int slot = FindFreeSlotLocked();
        if (slot < 0)
        {
            SendRejectLocked(session, RejectMessage.ReasonFull);
            return;
        }

        int playerId = slot + 1;
        session.PlayerId = playerId;
        session.Slot = slot;
        session.Name = name;
        session.Role = DefaultRoleForSlot(slot);
        session.Ready = false;
        session.PingMs = 0;
        session.HasHello = true;
        session.Joined = true;
        _players[playerId] = session;

        var welcome = new WelcomeMessage(playerId, slot, _worldSeed, _runIndex, _maxPlayers, _hostName);
        SendRawLocked(session, NetMessageCodec.Encode(welcome));
        BroadcastLobbyLocked();
        Log.Info("RoomHost", $"Игрок {playerId} ({name}) вошёл в комнату (слот {slot}).");
        PeerJoined?.Invoke(playerId, name);
    }

    private void SendRejectLocked(PeerSession session, string reason)
    {
        SendRawLocked(session, NetMessageCodec.Encode(new RejectMessage(reason)));
        session.IsClosed = true;
        try
        {
            session.Link.Close("rejected:" + reason);
        }
        catch (Exception ex)
        {
            Log.Warning("RoomHost", $"Не удалось закрыть отклонённое соединение: {ex.Message}");
        }
    }

    private void HandleRemoteCommandLocked(PeerSession session, string commandJson)
    {
        int playerId = session.PlayerId!.Value;
        if (_phase != RoomPhase.Playing || _simulation is null)
        {
            SendErrorLocked(session, "not_started");
            return;
        }

        IGameCommand command;
        try
        {
            command = CommandCodec.Decode(commandJson);
        }
        catch (Exception ex) when (ex is FormatException or ArgumentException)
        {
            SendErrorLocked(session, "command_invalid");
            return;
        }

        if (!NetCommandHelper.HasFiniteNumbers(command))
        {
            SendErrorLocked(session, "command_invalid");
            return;
        }

        if (!RolePolicy.IsAllowed(session.Role, command.Type, _freeAccess, isHost: false))
        {
            string reason = RolePolicy.IsHostOnly(command.Type) ? "host" : "role";
            SendErrorLocked(session, $"command_denied:{reason}:{command.Type}");
            CommandRejected?.Invoke(playerId, command.Type, reason);
            return;
        }

        IGameCommand normalized = NetCommandHelper.WithPlayerId(command, playerId);
        _simulation.Enqueue(normalized);
        CommandAccepted?.Invoke(playerId, command.Type);
    }

    private void HandleClientChatLocked(PeerSession session, string text)
        => HandleClientChatLocked(session, text, null, null);

    private void HandleClientChatLocked(PeerSession session, string text, string? channelWire, string? toName)
    {
        string clean = NetTextSanitizer.SanitizeChat(text);
        if (clean.Length == 0)
        {
            return;
        }

        clean = ChatTextSanitizer.Censor(clean, out _);
        ChatChannel channel = ChatChannels.FromWire(channelWire);
        if (channel is not (ChatChannel.General or ChatChannel.Crew or ChatChannel.Local or ChatChannel.Direct))
        {
            // Клиент не может подделывать системные/бортовые сообщения через обычный чат.
            channel = ChatChannel.General;
        }

        int from = session.PlayerId!.Value;
        if (channel == ChatChannel.Direct)
        {
            HandleClientDirectChatLocked(session, clean, toName);
            return;
        }

        string? wire = channel == ChatChannel.General ? null : ChatChannels.ToWire(channel);
        BroadcastChatLocked(new ChatServerMessage(from, session.Name, clean, wire));
    }

    private void SendHostDirectChatLocked(string clean, string? toName)
    {
        string cleanTarget = NetTextSanitizer.SanitizeName(toName);
        if (cleanTarget.Length == 0)
        {
            ChatBroadcast?.Invoke(new ChatServerMessage(0, string.Empty, "Укажите имя получателя: /w имя текст.", ChatChannels.ToWire(ChatChannel.System)));
            return;
        }

        PeerSession? target = FindSessionByNameLocked(cleanTarget);
        if (target is null)
        {
            ChatBroadcast?.Invoke(new ChatServerMessage(0, string.Empty, $"Получатель не найден: {cleanTarget}", ChatChannels.ToWire(ChatChannel.System)));
            return;
        }

        var message = new ChatServerMessage(
            NetDefaults.HostPlayerId,
            _hostName,
            clean,
            ChatChannels.ToWire(ChatChannel.Direct),
            target.PlayerId ?? 0,
            target.Name);
        string json = NetMessageCodec.Encode(message);
        SendRawLocked(target, json, NetFrameCodec.EncodeFrame(json));
        ChatBroadcast?.Invoke(message);
    }

    private void HandleClientDirectChatLocked(PeerSession session, string clean, string? toName)
    {
        string cleanTarget = NetTextSanitizer.SanitizeName(toName);
        int from = session.PlayerId!.Value;
        if (cleanTarget.Length == 0)
        {
            SendChatSystemToLocked(session, "Укажите имя получателя: /w имя текст.");
            return;
        }

        if (string.Equals(cleanTarget, session.Name, StringComparison.OrdinalIgnoreCase))
        {
            SendChatSystemToLocked(session, "Нельзя отправить личное сообщение самому себе.");
            return;
        }

        if (string.Equals(cleanTarget, _hostName, StringComparison.OrdinalIgnoreCase))
        {
            var toHost = new ChatServerMessage(
                from,
                session.Name,
                clean,
                ChatChannels.ToWire(ChatChannel.Direct),
                NetDefaults.HostPlayerId,
                _hostName);
            string json = NetMessageCodec.Encode(toHost);
            SendRawLocked(session, json, NetFrameCodec.EncodeFrame(json));
            ChatBroadcast?.Invoke(toHost);
            return;
        }

        PeerSession? target = FindSessionByNameLocked(cleanTarget);
        if (target is null)
        {
            SendChatSystemToLocked(session, $"Получатель не найден: {cleanTarget}");
            return;
        }

        var message = new ChatServerMessage(
            from,
            session.Name,
            clean,
            ChatChannels.ToWire(ChatChannel.Direct),
            target.PlayerId ?? 0,
            target.Name);
        string messageJson = NetMessageCodec.Encode(message);
        byte[] frame = NetFrameCodec.EncodeFrame(messageJson);
        SendRawLocked(session, messageJson, frame);
        if (!ReferenceEquals(target, session))
        {
            SendRawLocked(target, messageJson, frame);
        }
    }

    private void SendChatSystemToLocked(PeerSession session, string text)
    {
        var message = new ChatServerMessage(0, string.Empty, text, ChatChannels.ToWire(ChatChannel.System));
        string json = NetMessageCodec.Encode(message);
        SendRawLocked(session, json, NetFrameCodec.EncodeFrame(json));
    }

    private PeerSession? FindSessionByNameLocked(string sanitizedName)
    {
        foreach (PeerSession session in _players.Values)
        {
            if (session.Joined && !session.IsClosed && session.PlayerId.HasValue
                && string.Equals(session.Name, sanitizedName, StringComparison.OrdinalIgnoreCase))
            {
                return session;
            }
        }

        return null;
    }

    private void BroadcastChatLocked(ChatServerMessage message)
    {
        string json = NetMessageCodec.Encode(message);
        byte[] frame = NetFrameCodec.EncodeFrame(json);
        List<PeerSession> targets = JoinedSessionsLocked();
        for (int i = 0; i < targets.Count; i++)
        {
            SendRawLocked(targets[i], json, frame);
        }

        ChatBroadcast?.Invoke(message);
    }

    private void HandleClientPingMarkerLocked(PeerSession session, PingMarkerClientMessage marker)
    {
        if (_phase != RoomPhase.Playing || _simulation is null)
        {
            SendErrorLocked(session, "not_started");
            return;
        }

        if (!PingMarkerCatalog.TryParseWire(marker.Kind, out PingMarkerKind kind)
            || !PingMarkerRules.IsValidPosition(marker.X, marker.Y, marker.Z))
        {
            SendErrorLocked(session, "ping_invalid");
            return;
        }

        double simTime = _simulation.SimTime;
        if (!PingMarkerRules.IsCooldownElapsed(session.LastPingMarkerSimTime, simTime))
        {
            SendErrorLocked(session, "ping_throttled");
            return;
        }

        session.LastPingMarkerSimTime = simTime;
        int playerId = session.PlayerId!.Value;
        long markerId = marker.Id > 0 ? marker.Id : ++_nextPingMarkerId;
        var message = new PingMarkerMessage(
            playerId,
            session.Slot ?? (playerId - 1),
            session.Name,
            PingMarkerCatalog.ToWire(kind),
            marker.X,
            marker.Y,
            marker.Z,
            PingMarkerRules.NormalizeTargetIndex(marker.TargetBodyIndex),
            simTime,
            markerId);
        BroadcastPingMarkerLocked(message);
    }

    private void BroadcastPingMarkerLocked(PingMarkerMessage message)
    {
        string json = NetMessageCodec.Encode(message);
        byte[] frame = NetFrameCodec.EncodeFrame(json);
        List<PeerSession> targets = JoinedSessionsLocked();
        for (int i = 0; i < targets.Count; i++)
        {
            SendRawLocked(targets[i], json, frame);
        }

        PingMarkerBroadcast?.Invoke(message);
    }

    private void HandleClientHubPresenceLocked(PeerSession session, HubPresenceClientMessage presence)
    {
        if (_phase != RoomPhase.Playing || _simulation is null)
        {
            SendErrorLocked(session, "not_started");
            return;
        }

        int playerId = session.PlayerId!.Value;
        int slot = session.Slot ?? (playerId - 1);
        if (presence.Left)
        {
            if (!session.HubPresent)
            {
                return;
            }

            session.HubPresent = false;
            session.LastHubPresenceSimTime = double.NegativeInfinity;
            long leftId = presence.Id > 0 ? presence.Id : ++_nextHubPresenceId;
            var left = new HubPresenceMessage(
                playerId,
                slot,
                session.Name,
                0.0,
                0.0,
                0.0,
                0.0,
                string.Empty,
                leftId,
                left: true);
            BroadcastHubPresenceLocked(left);
            return;
        }

        if (!HubPresenceRules.AreFinite(presence.X, presence.Y, presence.Z, presence.Yaw))
        {
            SendErrorLocked(session, "hub_presence_invalid");
            return;
        }

        double simTime = _simulation.SimTime;
        if (!HubPresenceRules.IsThrottleElapsed(session.LastHubPresenceSimTime, simTime))
        {
            // Троттлинг 10 Гц: лишние обновления тихо отбрасываются, чтобы не заливать чат ошибками.
            return;
        }

        session.LastHubPresenceSimTime = simTime;
        session.HubPresent = true;
        long presenceId = presence.Id > 0 ? presence.Id : ++_nextHubPresenceId;
        var message = new HubPresenceMessage(
            playerId,
            slot,
            session.Name,
            HubPresenceRules.ClampCoordinate(presence.X),
            HubPresenceRules.ClampCoordinate(presence.Y),
            HubPresenceRules.ClampCoordinate(presence.Z),
            HubPresenceRules.NormalizeYaw(presence.Yaw),
            HubPresenceRules.NormalizeAnim(presence.Anim),
            presenceId,
            left: false);
        BroadcastHubPresenceLocked(message);
    }

    private void BroadcastHubPresenceLocked(HubPresenceMessage message)
    {
        string json = NetMessageCodec.Encode(message);
        byte[] frame = NetFrameCodec.EncodeFrame(json);
        List<PeerSession> targets = JoinedSessionsLocked();
        for (int i = 0; i < targets.Count; i++)
        {
            SendRawLocked(targets[i], json, frame);
        }

        HubPresenceBroadcast?.Invoke(message);
    }

    private DrawingBoardActionResult ApplyDrawingBoardActionLocked(int playerId, string actionWire, int revision)
    {
        WorldSimulation simulation = _simulation!;
        DrawingBoard board = _drawingBoard.Board;
        if (!DrawingBoardActionCodec.TryDecode(actionWire, board.Width, board.Height, out DrawingBoardAction? action, out string? decodeError)
            || action is null)
        {
            return new DrawingBoardActionResult(
                false,
                decodeError ?? "action_invalid",
                false,
                _drawingBoard.Revision,
                Math.Max(0, playerId));
        }

        // Revision из сообщения — только диагностика: доска append-only/sticky, конфликтующих
        // мазков не бывает, а порядок задаёт хост (последние действия применяются поверх).
        _ = revision;
        DrawingBoardActionResult result = _drawingBoard.Apply(playerId, action, simulation.SimTime);
        if (!result.Applied)
        {
            return result;
        }

        _pendingDrawingState = true;
        _pendingDrawingAuthorId = playerId;
        _pendingDrawingActionWire = actionWire;
        TryBroadcastDrawingBoardLocked(simulation.SimTime);
        return result;
    }

    private void HandleClientDrawingBoardSubmitLocked(PeerSession session, DrawingBoardSubmitClientMessage message)
    {
        if (_closed || _phase != RoomPhase.Playing || _simulation is null)
        {
            SendErrorLocked(session, "not_started");
            return;
        }

        int playerId = session.PlayerId!.Value;
        DrawingBoardActionResult result = ApplyDrawingBoardActionLocked(playerId, message.Action, message.Revision);
        if (!result.Applied && !result.Throttled && result.Error is not null)
        {
            SendErrorLocked(session, result.Error);
        }
    }

    private void HandleClientDrawingBoardRequestLocked(PeerSession session)
    {
        if (_closed || _phase != RoomPhase.Playing || _simulation is null)
        {
            SendErrorLocked(session, "not_started");
            return;
        }

        // Личный ответ без широковещания: панель клиента догоняет текущий рисунок стены.
        SendRawLocked(session, NetMessageCodec.Encode(
            new DrawingBoardStateMessage(0, string.Empty, _drawingBoard.Snapshot())));
    }

    private void TryBroadcastDrawingBoardLocked(double simTime)
    {
        if (!_pendingDrawingState || !_drawingBoard.ShouldBroadcast(simTime))
        {
            return;
        }

        BroadcastDrawingBoardStateLocked(_pendingDrawingAuthorId, _pendingDrawingActionWire);
    }

    private void BroadcastDrawingBoardStateLocked(int playerId, string actionWire)
    {
        var message = new DrawingBoardStateMessage(playerId, actionWire, _drawingBoard.Snapshot());
        string json = NetMessageCodec.Encode(message);
        byte[] frame = NetFrameCodec.EncodeFrame(json);
        List<PeerSession> targets = JoinedSessionsLocked();
        for (int i = 0; i < targets.Count; i++)
        {
            SendRawLocked(targets[i], json, frame);
        }

        _pendingDrawingState = false;
        _pendingDrawingAuthorId = 0;
        _pendingDrawingActionWire = string.Empty;
        _drawingBoard.MarkBroadcast(_simulation?.SimTime ?? 0.0);
        DrawingBoardStateBroadcast?.Invoke(message);
    }

    private ArcadeActionResult CheckArcadePlayingLocked()
    {
        if (_closed || _phase != RoomPhase.Playing || _simulation is null)
        {
            return ArcadeActionResult.Fail("not_started");
        }

        return ArcadeActionResult.Success();
    }

    private void HandleClientArcadeCreateLocked(PeerSession session, ArcadeCreateClientMessage message)
    {
        if (CheckArcadePlayingLocked() is { Ok: false } gate)
        {
            SendErrorLocked(session, gate.Error);
            return;
        }

        if (!ArcadeTableRules.TryParseKind(message.Kind, out ArcadeGameKind kind))
        {
            SendErrorLocked(session, ArcadeErrors.Invalid);
            return;
        }

        int playerId = session.PlayerId!.Value;
        ArcadeActionResult result = _arcade.CreateTable(
            playerId,
            session.Name,
            kind,
            message.MaxSeats,
            message.TableId);
        if (!result.Ok)
        {
            SendErrorLocked(session, result.Error);
        }
    }

    private void HandleClientArcadeJoinLocked(PeerSession session, ArcadeJoinClientMessage message)
    {
        if (CheckArcadePlayingLocked() is { Ok: false } gate)
        {
            SendErrorLocked(session, gate.Error);
            return;
        }

        int playerId = session.PlayerId!.Value;
        ArcadeActionResult result = _arcade.Join(playerId, session.Name, message.TableId, message.Observe);
        if (!result.Ok)
        {
            SendErrorLocked(session, result.Error);
        }
    }

    private void HandleClientArcadeLeaveLocked(PeerSession session, ArcadeLeaveClientMessage message)
    {
        if (CheckArcadePlayingLocked() is { Ok: false } gate)
        {
            SendErrorLocked(session, gate.Error);
            return;
        }

        int playerId = session.PlayerId!.Value;
        ArcadeActionResult result = _arcade.Leave(playerId, message.TableId);
        if (!result.Ok)
        {
            SendErrorLocked(session, result.Error);
        }
    }

    private void HandleClientArcadeInputLocked(PeerSession session, ArcadeInputClientMessage message)
    {
        if (CheckArcadePlayingLocked() is { Ok: false } gate)
        {
            SendErrorLocked(session, gate.Error);
            return;
        }

        int playerId = session.PlayerId!.Value;
        ArcadeActionResult result = _arcade.Input(
            playerId,
            message.TableId,
            (ArcadeInputAction)message.Action,
            message.Value,
            message.Value2);
        if (!result.Ok)
        {
            SendErrorLocked(session, result.Error);
        }
    }

    private void HandleClientArcadeRematchLocked(PeerSession session, ArcadeRematchClientMessage message)
    {
        if (CheckArcadePlayingLocked() is { Ok: false } gate)
        {
            SendErrorLocked(session, gate.Error);
            return;
        }

        int playerId = session.PlayerId!.Value;
        ArcadeActionResult result = _arcade.Rematch(playerId, message.TableId);
        if (!result.Ok)
        {
            SendErrorLocked(session, result.Error);
        }
    }

    private void OnArcadeStateProduced(ArcadeTableView view)
    {
        lock (_sync)
        {
            if (_closed)
            {
                return;
            }

            var message = new ArcadeStateMessage(
                view.TableId,
                view.Kind,
                view.Phase,
                view.Revision,
                view);
            string json = NetMessageCodec.Encode(message);
            byte[] frame = NetFrameCodec.EncodeFrame(json);
            List<PeerSession> targets = JoinedSessionsLocked();
            for (int i = 0; i < targets.Count; i++)
            {
                SendRawLocked(targets[i], json, frame);
            }

            ArcadeStateBroadcast?.Invoke(message);
        }
    }

    private void OnArcadeResultProduced(ArcadeResultView result)
    {
        lock (_sync)
        {
            if (_closed)
            {
                return;
            }

            var message = new ArcadeResultMessage(
                result.TableId,
                result.Kind,
                result.MatchIndex,
                result.Revision,
                result);
            string json = NetMessageCodec.Encode(message);
            byte[] frame = NetFrameCodec.EncodeFrame(json);
            List<PeerSession> targets = JoinedSessionsLocked();
            for (int i = 0; i < targets.Count; i++)
            {
                SendRawLocked(targets[i], json, frame);
            }

            ArcadeResultBroadcast?.Invoke(message);
        }
    }

    private void HandlePongLocked(PeerSession session, PongMessage pong)
    {
        if (session.PendingPingT is not long sentT || sentT != pong.T)
        {
            return;
        }

        double elapsedTicks = Stopwatch.GetTimestamp() - session.PendingPingTimestamp;
        double elapsedMs = elapsedTicks * 1000.0 / Stopwatch.Frequency;
        int pingMs = Math.Clamp((int)Math.Ceiling(elapsedMs), 1, 9999);
        session.PendingPingT = null;
        if (pingMs != session.PingMs)
        {
            session.PingMs = pingMs;
            BroadcastLobbyLocked();
        }
    }

    private void SendHostPingsLocked()
    {
        List<PeerSession> targets = JoinedSessionsLocked();
        for (int i = 0; i < targets.Count; i++)
        {
            PeerSession session = targets[i];
            long t = Environment.TickCount64;
            session.PendingPingT = t;
            session.PendingPingTimestamp = Stopwatch.GetTimestamp();
            SendRawLocked(session, NetMessageCodec.Encode(new PingMessage(t)));
        }
    }

    private void OnPeerClosed(IPeerLink link, string? reason)
    {
        bool notify = false;
        int leftPlayerId = 0;
        string leftName = string.Empty;
        lock (_sync)
        {
            PeerSession? session = FindSessionLocked(link);
            if (session is null)
            {
                return;
            }

            _sessions.Remove(session);
            link.FrameReceived -= OnPeerFrame;
            link.Closed -= OnPeerClosed;
            session.IsClosed = true;
            if (!session.Joined || session.PlayerId is not int playerId)
            {
                return;
            }

            bool wasInHub = session.HubPresent;
            int slot = session.Slot ?? (playerId - 1);
            session.HubPresent = false;
            _players.Remove(playerId);
            leftPlayerId = playerId;
            leftName = session.Name;
            if (_closed)
            {
                return;
            }

            if (wasInHub && _phase == RoomPhase.Playing)
            {
                // Дисконнект в хабе: убираем аватар игрока у остальных.
                var leftPresence = new HubPresenceMessage(
                    playerId,
                    slot,
                    leftName,
                    0.0,
                    0.0,
                    0.0,
                    0.0,
                    string.Empty,
                    ++_nextHubPresenceId,
                    left: true);
                BroadcastHubPresenceLocked(leftPresence);
            }

            if (_phase == RoomPhase.Playing && _simulation is not null && (session.Role == NetRole.Pilot || _freeAccess))
            {
                // Ушедший пилот не должен оставлять корабль под тягой или персонажа в беге.
                _simulation.Enqueue(new MoveCommand(playerId, 0, 0.0, 0.0, 0.0));
                _simulation.Enqueue(new RotateCommand(playerId, 0, 0.0, 0.0, 0.0));
                _simulation.Enqueue(new SurfaceMoveCommand(playerId, 0, default));
            }

            _arcade.Disconnect(playerId);
            Log.Info("RoomHost", $"Игрок {playerId} ({leftName}) отключён: {reason ?? "closed"}.");
            BroadcastLobbyLocked();
            notify = true;
        }

        if (notify)
        {
            PeerLeft?.Invoke(leftPlayerId, leftName);
        }
    }

    private void BroadcastLobbyLocked()
    {
        LobbyState state = BuildLobbyStateLocked();
        LobbyMessage message = state.ToMessage();
        string json = NetMessageCodec.Encode(message);
        byte[] frame = NetFrameCodec.EncodeFrame(json);
        List<PeerSession> targets = JoinedSessionsLocked();
        for (int i = 0; i < targets.Count; i++)
        {
            SendRawLocked(targets[i], json, frame);
        }

        LobbyChanged?.Invoke(state);
    }

    private void BroadcastSnapshotLocked(SimulationSnapshot snapshot)
    {
        List<PeerSession> targets = JoinedSessionsLocked();
        if (targets.Count == 0)
        {
            return;
        }

        // Снимок сериализуется один раз, кадр кодируется один раз и переиспользуется для всех клиентов.
        string snapshotJson = MessageCodec.EncodePayload(snapshot);
        string frameJson = NetMessageCodec.Encode(new SnapshotMessage(snapshotJson));
        byte[] encodedFrame = NetFrameCodec.EncodeFrame(frameJson);
        for (int i = 0; i < targets.Count; i++)
        {
            SendRawLocked(targets[i], frameJson, encodedFrame);
        }
    }

    private void SendErrorLocked(PeerSession session, string message)
    {
        SendRawLocked(session, NetMessageCodec.Encode(new ErrorMessage(message)));
    }

    private void SendRawLocked(PeerSession session, string frameJson, byte[]? encodedFrame = null)
    {
        try
        {
            if (encodedFrame is not null)
            {
                session.Link.SendEncodedFrame(frameJson, encodedFrame);
            }
            else
            {
                session.Link.SendFrame(frameJson);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or ObjectDisposedException or System.IO.IOException)
        {
            Log.Warning("RoomHost", $"Не удалось отправить кадр peer {session.Link.PeerId}: {ex.Message}");
        }
    }

    private LobbyState BuildLobbyStateLocked()
    {
        var players = new List<LobbyPlayerDto>(_players.Count + 1)
        {
            new LobbyPlayerDto
            {
                PlayerId = NetDefaults.HostPlayerId,
                Slot = NetDefaults.HostSlot,
                Name = _hostName,
                Role = NetRoleParser.ToWire(NetRole.Pilot),
                Ready = true,
                IsHost = true,
                PingMs = 0,
            },
        };

        var remote = new List<PeerSession>(_players.Values);
        remote.Sort((a, b) => a.Slot!.Value.CompareTo(b.Slot!.Value));
        for (int i = 0; i < remote.Count; i++)
        {
            PeerSession p = remote[i];
            players.Add(new LobbyPlayerDto
            {
                PlayerId = p.PlayerId!.Value,
                Slot = p.Slot!.Value,
                Name = p.Name,
                Role = NetRoleParser.ToWire(p.Role),
                Ready = p.Ready,
                IsHost = false,
                PingMs = p.PingMs,
            });
        }

        return new LobbyState(_worldSeed, _runIndex, _phase, players, _maxPlayers, _freeAccess);
    }

    private List<PeerSession> JoinedSessionsLocked()
    {
        var result = new List<PeerSession>(_players.Count);
        foreach (PeerSession session in _players.Values)
        {
            if (session.Joined && !session.IsClosed)
            {
                result.Add(session);
            }
        }

        result.Sort((a, b) => a.Slot!.Value.CompareTo(b.Slot!.Value));
        return result;
    }

    private int FindFreeSlotLocked()
    {
        for (int slot = 1; slot < _maxPlayers; slot++)
        {
            int playerId = slot + 1;
            if (!_players.ContainsKey(playerId))
            {
                return slot;
            }
        }

        return -1;
    }

    private PeerSession? FindSessionLocked(IPeerLink link)
    {
        for (int i = 0; i < _sessions.Count; i++)
        {
            if (ReferenceEquals(_sessions[i].Link, link))
            {
                return _sessions[i];
            }
        }

        return null;
    }

    private static NetRole DefaultRoleForSlot(int slot)
    {
        return slot switch
        {
            1 => NetRole.Navigator,
            2 => NetRole.Quartermaster,
            _ => NetRole.Crew,
        };
    }

    private sealed class PeerSession
    {
        public PeerSession(IPeerLink link)
        {
            Link = link;
        }

        public IPeerLink Link { get; }

        public int? PlayerId { get; set; }

        public int? Slot { get; set; }

        public string Name { get; set; } = string.Empty;

        public NetRole Role { get; set; } = NetRole.Crew;

        public bool Ready { get; set; }

        public int PingMs { get; set; }

        public bool HasHello { get; set; }

        public bool Joined { get; set; }

        public bool IsClosed { get; set; }

        public long? PendingPingT { get; set; }

        public long PendingPingTimestamp { get; set; }

        public double LastPingMarkerSimTime { get; set; } = double.NegativeInfinity;

        public double LastHubPresenceSimTime { get; set; } = double.NegativeInfinity;

        public bool HubPresent { get; set; }
    }
}
