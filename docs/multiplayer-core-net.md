# Dark Space — сетевой слой Core (listen-server co-op, direct TCP и TCP relay)

**Дата:** 2026-12-15
**Статус:** реализовано в `src/Core/Network/Net/**` и покрыто тестами `tests/UnitTests/Net*Tests.cs`, `tests/IntegrationTests/Net*Tests.cs`; сборка и тесты зелёные (см. §9).
**Модель игры:** Option A «общий корабль» (shared ship crew) из `docs/multiplayer-design.md`: один авторитарный `WorldSimulation` на хосте, хост — слот 0 (`PlayerId = 1`), удалённые клиенты — слоты 1..3 (`PlayerId = 2..4`), не более 4 игроков.
**Область:** только новые файлы `src/Core/Network/Net/**`, новые тесты `Net*Tests.cs` и этот документ. Легаси `GameServer`/`GameClient`/`LoopbackTransport`/`MessageCodec`/`CommandCodec`, ядро симуляции, golden v7, `servers/**`, `DarkSpace.csproj`, workflow, UI/Gameplay/README/MEMORY не изменялись.

> Транспорт в этом слое — **TCP с JSON-кадрами** (замороженный контракт для совместимости с мастером/relay серверного агента MP1B). Бинарный `NetSnapshot`/ENet из `docs/multiplayer-design.md` сюда не входят; `SimulationSnapshot` передаётся JSON-строкой внутри сообщения `snapshot` (тот же формат, что и в легаси `MessageCodec`).

---

## 1. Порты по умолчанию (эксклюзивные для Dark Space)

Все порты — константы в `NetDefaults` (`src/Core/Network/Net/NetFrameCodec.cs`) и переопределяются параметрами конструкторов/методов:

| Назначение | Константа | Значение | Где используется |
|---|---|---:|---|
| Мастер HTTP | `NetDefaults.MasterHttpPort` | **27500** | Серверный агент MP1B и UI (в Core не реализован) |
| Relay TCP | `NetDefaults.RelayPort` | **27501** | `relayPort` в `RelayHostConnector.ConnectAsync`, `RelayClientConnector.ConnectAsync`, `RoomClient.ConnectRelay` |
| Прямой хост игры TCP | `NetDefaults.DirectPort` | **27502** | `DirectHostListener(host)` по умолчанию; `port` в `RoomClient.ConnectDirect` |

Другие константы: `NetDefaults.ProtocolVersion = 1`, `NetDefaults.MaxPlayers = 4`, `NetDefaults.HostPlayerId = 1`, `NetDefaults.HostSlot = 0`, `NetDefaults.TickSeconds = 1/60`, `NetDefaults.SnapshotEveryTicks = 3`, `NetDefaults.MaxNameLength = 24`, `NetDefaults.MaxChatLength = 200`.

---

## 2. Замороженный wire-контракт

### 2.1. Кадрирование TCP (direct и relay)

Любое TCP-соединение после handshake relay — поток кадров:

```
[4 байта big-endian uint32 — длина payload] [payload — UTF-8 JSON-объект, до 1 048 576 байт]
```

- Максимум payload: `NetFrameCodec.MaxFrameBytes = 1_048_576`; нулевая длина и превышение лимита — ошибка протокола (`InvalidDataException`), соединение закрывается.
- Кодирование/декодирование: `NetFrameCodec.EncodeFrame/DecodeJson/ReadLength/ValidateLength`; поверх сокета/потока — `FramedTcpConnection`.
- JSON — camelCase, `TypeNameHandling.None`, неизвестные поля игнорируются, имена полей и значение `type` при чтении регистронезависимы.

### 2.2. Relay-протокол (TCP 27501)

**Хост → relay, первый кадр:**

```json
{"type":"relay_register","room":"ABC123","token":"<relayToken>"}
```

Ответ relay: `{"type":"relay_registered","room":"ABC123"}` либо `{"type":"relay_error","message":"..."}` и закрытие. После успеха relay шлёт хосту:

- `{"type":"relay_peer","connId":1,"event":"joined","name":"Bob"}` / `{"type":"relay_peer","connId":1,"event":"left","name":"Bob"}`
- `{"type":"relay_from_client","connId":1,"data":"<сырой JSON-кадр клиента>"}`

Хост шлёт relay: `{"type":"relay_to_client","connId":1,"data":"<сырой JSON-кадр клиента>"}` — relay пишет `data` клиенту как один кадр.

**Клиент → relay, первый кадр:**

```json
{"type":"relay_join","room":"ABC123","name":"Bob"}
```

Ответ relay: `{"type":"relay_joined","connId":1,"room":"ABC123"}` либо `relay_error` + закрытие. Далее клиент читает сырые игровые кадры от relay и отправляет сырые игровые кадры (relay заворачивает их в `relay_from_client` хосту).

### 2.3. Игровые сообщения (после connect / relay join)

| Направление | Сообщение (JSON) | Примечание |
|---|---|---|
| Клиент → хост (первый) | `{"type":"hello","version":1,"playerName":"Bob","roomCode":"ABC123"}` | `RoomClient` шлёт автоматически; в direct `roomCode` информационный |
| Хост → клиент | `{"type":"welcome","playerId":2,"slot":1,"worldSeed":123,"runIndex":0,"maxPlayers":4,"hostName":"Host"}` | Затем сразу `lobby` |
| Хост → клиенты | `{"type":"lobby","worldSeed":123,"runIndex":0,"status":"lobby"\|"playing","players":[{"playerId":1,"slot":0,"name":"Host","role":"pilot","ready":true,"isHost":true,"pingMs":0},...],"maxPlayers":4}` | При любом join/leave/ready/role/start/ping-изменении/смене фазы |
| Клиент → хост | `{"type":"ready","ready":true}`, `{"type":"role","role":"navigator"\|"quartermaster"\|"pilot"\|"crew"}` | `role` принимается только в фазе `lobby`, иначе `error` `role_locked` |
| Хост → клиенты | `{"type":"start","worldSeed":123,"runIndex":0,"initialMissionOfferIndex":null}` | Поле всегда присутствует (в т.ч. `null`) |
| Клиент → хост | `{"type":"command","command":"<JSON CommandCodec.Encode>"}` | Хост декодирует, проверяет роль/права, нормализует `PlayerId` к отправителю |
| Хост → клиенты | `{"type":"snapshot","snapshot":"<JSON SimulationSnapshot>"}` | Каждый 3-й тик 60 Гц (20 Гц) + начальный снимок тика 0 при `StartGame` |
| Клиент → хост | `{"type":"chat","text":"..."}` | Хост санитизирует (trim/пробелы/до 200 символов) |
| Хост → клиенты | `{"type":"chat","from":2,"fromName":"Bob","text":"..."}` | Также от хоста: `from:1`, `fromName:<hostName>` |
| Клиент ↔ хост | `{"type":"ping","t":123}` ↔ `{"type":"pong","t":123}` | Хост отвечает `pong` немедленно; также сам шлёт `ping` клиентам раз в 2 с |
| Хост → клиент | `{"type":"error","message":"..."}` | `malformed`, `expected_hello`, `already_joined`, `not_started`, `command_invalid`, `command_denied:role:<Type>`, `command_denied:host:<Type>`, `role_locked`, `invalid_role`, `unexpected:<type>` |
| Хост → клиент | `{"type":"host_closed"}` | Затем хост закрывает соединение |
| Хост → клиент (отказ hello) | `{"type":"reject","reason":"full"\|"version"\|"lobby_full"\|"name"}` | Затем хост закрывает соединение |

**Порядок проверок `hello`:** `version` (не 1 → `reject:version`) → имя (после санитизации пусто → `reject:name`) → фаза (игра уже идёт → `reject:lobby_full`, late join в MVP запрещён) → наличие свободного слота (`reject:full`).

**Роли по умолчанию при входе:** слот 1 → `navigator`, слот 2 → `quartermaster`, слот 3 → `crew`. Хост всегда `pilot`, `isHost=true`, `ready=true`, `pingMs=0`.

**Снимки:** `StartGame` рассылает `start`, `lobby(status=playing)` и снимок тика 0; далее `snapshot` отправляется после каждого тика, у которого `Tick % 3 == 0` (тики 3, 6, 9, …). Локальный `RoomHost.LatestSnapshot` обновляется каждый тик 60 Гц; удалённый JSON снимка сериализуется и кодируется в кадр **один раз** на рассылку, готовый кадр передаётся всем клиентам.

---

## 3. Роли и маска команд (`RolePolicy`)

Роль — маска `CommandType` в сетевом слое, ядро и `SnapshotDigest v7` не меняются. Проверка выполняется на хосте до `WorldSimulation.Enqueue`; клиенту при отказе уходит `error` `command_denied:<role|host>:<CommandType>`, хост поднимает событие `CommandRejected(playerId, type, reason)`.

| Роль (`NetRole`, wire) | Разрешённые `CommandType` |
|---|---|
| `Pilot` (`pilot`) | `Move`, `Rotate`, `SetSupercruise`, `SetCascadeDrive`, `SetAutoNavigate`, `Dock`, `DockStation`, `TakeOff`, `SetTarget` |
| `Navigator` (`navigator`) | `SetTarget`, `SetAutoNavigate`, `SetCascadeDrive`, `ComputerLoad`, `ComputerRun`, `ComputerStop` |
| `Quartermaster` (`quartermaster`) | `AcceptMission`, `AbandonMission`, `Refuel`, `BuyCommodity`, `SellCommodity`, `BuyItem`, `SellItem` |
| `Crew` (`crew`) | нет команд корабля (только универсальный чат) |
| Все роли | `CommandType.Chat` (универсально), а также сетевой чат/пинг/ready/role |
| Хост (`isHost=true`) | **все** команды, включая `NextRun` и `AbandonRun` |
| `freeAccess=true` | любой клиент может любые команды, **кроме** host-only `NextRun`/`AbandonRun` |

- `Jump` в обычном режиме недоступен ни одной роли клиента (только хост или `freeAccess=true`).
- `CommandType.NextRun` и `CommandType.AbandonRun` — всегда host-only для удалённых клиентов (даже при `freeAccess=true`).
- `RoomHost.SetFreeAccess(bool)` — локальный host-only переключатель (в wire-сообщение `lobby` не входит).
- `RoomHost.SetPlayerRole(playerId, NetRole)` — локальный host-only API для UI лобби (только пока фаза `Lobby`).
- При отключении клиента в фазе `Playing`, если он был `Pilot` или включён `freeAccess`, хост ставит в очередь нейтральные `MoveCommand(0,0,0)` и `RotateCommand(0,0,0)` от его `PlayerId`, чтобы корабль не «залип» с тягой/вращением; остальные продолжают игру.

---

## 4. API для интеграции (UI/Godot-агент)

Пространство имён всех типов: `DarkSpace.Core.Network.Net` (файлы `src/Core/Network/Net/**`).

### 4.1. Кадры и сокеты

```csharp
public static class NetDefaults { /* порты, версия, лимиты */ }

public static class NetFrameCodec
{
    public const int LengthPrefixBytes = 4;
    public const int MaxFrameBytes = 1_048_576;
    public static byte[] EncodeFrame(string json);
    public static byte[] EncodeFrame(ReadOnlySpan<byte> payload);
    public static uint ReadLength(ReadOnlySpan<byte> prefix);
    public static int ValidateLength(uint length);
    public static string DecodeJson(ReadOnlySpan<byte> payload);
}

public sealed class FramedTcpConnection : IDisposable
{
    public FramedTcpConnection(TcpClient client);
    public FramedTcpConnection(Stream stream, bool ownsStream = true);
    public static Task<FramedTcpConnection> ConnectAsync(string host, int port, CancellationToken ct = default);
    public bool IsConnected { get; }
    public Task SendJsonAsync(string json, CancellationToken ct = default);
    public Task SendFrameAsync(ReadOnlyMemory<byte> payload, CancellationToken ct = default);
    public Task SendEncodedFrameAsync(byte[] encodedFrame, CancellationToken ct = default);
    public void SendJson(string json);
    public void SendFrame(byte[] payload);
    public void SendEncodedFrame(byte[] encodedFrame);
    public Task<string?> ReadJsonAsync(CancellationToken ct = default); // null при чистом EOF
    public Task<byte[]?> ReadFrameAsync(CancellationToken ct = default);
    public string? ReadJson();
    public byte[]? ReadFrame();
    public void Close();
}
```

`FramedTcpConnection` потокобезопасен для конкурентной записи (семафор), чтение — один читатель; поддерживает синхронные и асинхронные вызовы, отмену, лимит кадра и чистое закрытие.

### 4.2. DTO и кодек сообщений

```csharp
public static class NetMessageTypes { /* hello, welcome, lobby, ready, role, start, command, snapshot,
    chat, ping, pong, error, host_closed, reject, relay_register, relay_registered, relay_join,
    relay_joined, relay_peer, relay_from_client, relay_to_client, relay_error */ }

public abstract class NetMessage { public string Type { get; protected init; } }

// Игровые DTO (все с init-свойствами и конструкторами):
HelloMessage(int version, string playerName, string roomCode)
WelcomeMessage(int playerId, int slot, ulong worldSeed, int runIndex, int maxPlayers, string hostName)
LobbyPlayerDto { PlayerId, Slot, Name, Role, Ready, IsHost, PingMs }
LobbyMessage(ulong worldSeed, int runIndex, string status, List<LobbyPlayerDto> players, int maxPlayers)
ReadyMessage(bool ready)
RoleMessage(string role)
StartMessage(ulong worldSeed, int runIndex, int? initialMissionOfferIndex)
CommandMessage(string command)
SnapshotMessage(string snapshot)
ChatClientMessage(string text)
ChatServerMessage(int from, string fromName, string text)
PingMessage(long t) / PongMessage(long t)
ErrorMessage(string message)
HostClosedMessage()
RejectMessage(string reason) // константы ReasonFull/ReasonVersion/ReasonLobbyFull/ReasonName

// Relay DTO:
RelayRegisterMessage(string room, string token)
RelayRegisteredMessage(string room)
RelayJoinMessage(string room, string name)
RelayJoinedMessage(int connId, string room)
RelayPeerMessage(int connId, string evt, string name) // JSON: "event"
RelayFromClientMessage(int connId, string data)
RelayToClientMessage(int connId, string data)
RelayErrorMessage(string message)

public static class NetMessageCodec
{
    public static string Encode(NetMessage message);
    public static NetMessage Decode(string json);                 // FormatException при ошибке
    public static bool TryDecode(string json, out NetMessage? message);
}
```

`Chat` кодируется в два разных DTO (`ChatClientMessage` — только `text`, `ChatServerMessage` — `from/fromName/text`); `NetMessageCodec.Decode` различает их по наличию `from`/`fromName`.

### 4.3. Лобби, роли, санитизация

```csharp
public enum RoomPhase { Lobby, Playing }
public sealed record LobbyState(ulong WorldSeed, int RunIndex, RoomPhase Status,
    IReadOnlyList<LobbyPlayerDto> Players, int MaxPlayers)
{
    public bool IsPlaying { get; }
    public LobbyPlayerDto? FindPlayer(int playerId);
    public static RoomPhase ParseStatus(string? status);
    public static string StatusToWire(RoomPhase status);
    public LobbyMessage ToMessage();
    public static LobbyState FromMessage(LobbyMessage message);
}

public enum NetRole { Crew, Pilot, Navigator, Quartermaster }
public static class NetRoleParser {
    public static string ToWire(NetRole role);
    public static bool TryParse(string? value, out NetRole role);
}
public static class RolePolicy {
    public static readonly IReadOnlySet<CommandType> PilotCommands, NavigatorCommands,
        QuartermasterCommands, CrewCommands, HostOnlyCommands;
    public static IReadOnlySet<CommandType> CommandsFor(NetRole role);
    public static bool IsHostOnly(CommandType type);
    public static bool IsAllowed(NetRole role, CommandType type, bool freeAccess, bool isHost);
}
public static class NetTextSanitizer {
    public static string SanitizeName(string? raw); // до 24 символов, без control, trim/collapse
    public static string SanitizeChat(string? raw); // до 200 символов, без переводов строк, trim/collapse
}
public enum RoomClientState { Idle, Connecting, Lobby, Playing, Disconnected }
public sealed class RelayException : Exception;            // ошибка relay_register/relay_join/обрыв relay
public class RoomClientException : Exception;
public sealed class RoomRejectedException : RoomClientException { public string Reason { get; } }
```

### 4.4. Хост комнаты (`RoomHost`) — без сокетов

```csharp
public sealed class RoomHost : IDisposable
{
    public const double FixedDeltaSeconds = 1.0 / 60.0;
    public const int MaxSimStepsPerFrame = 5;
    public const double HostPingIntervalSeconds = 2.0;

    public RoomHost(ulong worldSeed, int runIndex = 0, string hostName = "Host",
        bool freeAccess = false, int maxPlayers = NetDefaults.MaxPlayers,
        int? initialMissionOfferIndex = null);

    public ulong WorldSeed { get; }
    public int RunIndex { get; }
    public string HostName { get; }
    public int MaxPlayers { get; }
    public int HostPlayerId { get; }              // 1
    public bool FreeAccess { get; }
    public RoomPhase Status { get; }
    public bool IsRunning { get; }
    public bool IsClosed { get; }
    public SimulationSnapshot? LatestSnapshot { get; } // локально каждый тик после старта; до старта null
    public LobbyState Lobby { get; }
    public IReadOnlyList<LobbyPlayerDto> Players { get; }
    public FlightMode FlightMode { get; set; }     // по умолчанию EliteAligned

    public void AddPeer(IPeerLink link);           // подключает peer; первым кадром ожидается hello
    public void SetFreeAccess(bool enabled);
    public bool SetPlayerRole(int playerId, NetRole role); // только в Lobby, playerId 2..4
    public bool StartGame(int? initialMissionOfferIndex = null); // только хост; создаёт WorldSimulation
    public bool SubmitLocalCommand(IGameCommand command); // PlayerId принудительно = 1
    public void SendHostChat(string text);         // from=1, fromName=HostName
    public void SetCurrentSystem(int galaxyIndex, int systemIndex);
    public void InitializeShip(Vector3D position, Vector3D velocity);
    public void Step(double deltaSeconds);         // аккумулятор 1/60, максимум 5 шагов за вызов
    public void StepFixed();                       // ровно один тик 1/60 с (тесты/точный пейсинг)
    public void Close();                           // host_closed всем peer, закрытие соединений, событие Closed
    public void Dispose();

    public event Action<LobbyState>? LobbyChanged;
    public event Action<StartMessage>? GameStarted;
    public event Action<int, string>? PeerJoined;              // playerId, name
    public event Action<int, string>? PeerLeft;                // playerId, name
    public event Action<int, CommandType, string>? CommandRejected; // playerId, type, reason (role/host)
    public event Action<int, CommandType>? CommandAccepted;    // playerId, type
    public event Action<ChatServerMessage>? ChatBroadcast;
    public event Action? Closed;
}
```

- `StartGame` использует `new WorldSimulation(worldSeed, runIndex: RunIndex, initialMissionOfferIndex: effective)` — тот же конструктор, что `GameServer`; `effective = initialMissionOfferIndex ?? initialMissionOfferIndex из конструктора`. Первый успешный вызов возвращает `true`, повторный — `false`.
- `Step(delta)` копит реальное время, шагает фиксированными тиками 1/60 (не более 5 за кадр), лишний backlog сбрасывается; в лобби/до старта/после `Close` — no-op.
- Команды удалённых клиентов декодируются `CommandCodec.Decode`, проверяются `RolePolicy` и на конечность чисел (`Move/Rotate` NaN/Inf → `command_invalid`), затем `PlayerId` нормализуется к `PlayerId` отправителя и команда ставится в `WorldSimulation.Enqueue`.
- `RoomHost` потокобезопасен; события могут приходить на фоновом потоке приёма (UI маршалит в главный поток). В тестах и для pure-UI можно подключать собственные `IPeerLink` без сокетов.

### 4.5. Ссылки транспорта (`IPeerLink`, `IRoomLink`)

```csharp
public interface IPeerLink
{
    int PeerId { get; }
    bool IsConnected { get; }
    event Action<IPeerLink, string>? FrameReceived;
    event Action<IPeerLink, string?>? Closed;
    void SendFrame(string frameJson);
    void SendEncodedFrame(string frameJson, byte[] encodedFrame); // default → SendFrame
    void Close(string? reason = null);
}

public interface IRoomLink : IDisposable
{
    bool IsConnected { get; }
    event Action<string>? FrameReceived;
    event Action<string?>? Closed;
    void SendJson(string frameJson);
    void Close();
}
```

Реализации:
- `TcpPeerLink(FramedTcpConnection, int peerId)` — direct peer хоста; `Start()` запускает фоновые чтение/запись (порт/хост вызывает `RoomHost.AddPeer` до `Start`, чтобы не потерять hello).
- `DirectRoomLink` — клиентский direct-линк: `static Task<DirectRoomLink> ConnectAsync(string host, int port, CancellationToken ct = default)`.
- `RelayClientConnector : IRoomLink` — клиентский relay-линк: `static Task<RelayClientConnector> ConnectAsync(string relayHost, int relayPort, string roomCode, string playerName, CancellationToken ct = default)`, свойства `ConnId`, `Room`, `PlayerName`.
- `RelayHostConnector : IDisposable` — мультиплексор хоста через один TCP к relay:
  ```csharp
  public RelayHostConnector(RoomHost host);
  public bool IsConnected { get; }
  public Task ConnectAsync(string relayHost, int relayPort, string roomCode, string relayToken, CancellationToken ct = default);
  public void Close(); // RoomHost.Close + закрытие relay после слива очереди
  public void Dispose();
  public event Action<string>? RelayError; // relay_error / обрыв / malformed
  public event Action<string?>? Closed;
  ```
  Внутренние виртуальные `RelayPeerLink` (по `connId`) заводятся на `relay_peer joined`, закрываются на `relay_peer left`; `relay_from_client` доставляется как кадр, `SendFrame` упаковывает `relay_to_client`. При закрытии комнаты (`RoomHost.Close`, в т.ч. через `DirectHostListener.Close` или `RelayHostConnector.Close`) `host_closed` ставится в очередь до закрытия relay-сокета и успевает уйти клиентам.

### 4.6. Прямой слушатель хоста (`DirectHostListener`)

```csharp
public sealed class DirectHostListener : IDisposable
{
    public DirectHostListener(RoomHost host, int port = NetDefaults.DirectPort, // 27502
        string bindAddress = "0.0.0.0");
    public int Port { get; }       // фактический порт после Start (для port=0 — эфемерный)
    public bool IsRunning { get; }
    public void Start();           // bind + фоновый accept; синхронный только bind
    public void Close();           // стоп accept, RoomHost.Close(), host_closed клиентам, закрытие сокетов
    public void Dispose();
}
```

`bindAddress`: `"0.0.0.0"`/`"*"`/`"any"` → `Any`, `"localhost"` → loopback, иначе IP-строка. Для тестов: `new DirectHostListener(host, port: 0, bindAddress: "127.0.0.1")`.

### 4.7. Клиент комнаты (`RoomClient`)

```csharp
public sealed class RoomClient : IDisposable
{
    public const int DefaultConnectTimeoutMs = 10_000;
    public const int DefaultAutoPingIntervalMs = 2000;
    public const int ChatHistoryLimit = 100;

    public RoomClient();

    // Подключение (возвращают Task, завершается после welcome; при reject/ошибке — исключение):
    public Task ConnectDirect(string host, int port, string playerName, CancellationToken ct = default);
    public Task ConnectDirectAsync(string host, int port, string playerName, string roomCode = "", CancellationToken ct = default);
    public Task ConnectRelay(string relayHost, int relayPort, string roomCode, string playerName, CancellationToken ct = default);
    public Task ConnectRelayAsync(string relayHost, int relayPort, string roomCode, string playerName, CancellationToken ct = default);
    public Task ConnectLinkAsync(IRoomLink link, string playerName, string roomCode = "", CancellationToken ct = default); // свой транспорт/заглушка

    // Состояние и данные:
    public RoomClientState State { get; }
    public bool IsConnected { get; }
    public int LocalPlayerId { get; }       // 2..4 после welcome
    public int Slot { get; }                // 1..3 после welcome
    public ulong WorldSeed { get; }
    public int RunIndex { get; }
    public int MaxPlayers { get; }
    public string HostName { get; }
    public string PlayerName { get; }
    public LobbyState? Lobby { get; }
    public SimulationSnapshot? LatestSnapshot { get; }
    public int? InitialMissionOfferIndex { get; }
    public int PingMs { get; }
    public double LastRttMs { get; }
    public long SnapshotsReceived { get; }
    public string? LastError { get; }
    public string? RejectReason { get; }
    public IReadOnlyList<ChatServerMessage> ChatHistory { get; } // до 100 последних
    public int ConnectTimeoutMs { get; set; }
    public int AutoPingIntervalMs { get; set; } // 0 — отключить фоновый пинг

    // Отправка:
    public long NextSequence();                              // монотонный номер с 0
    public void SubmitCommand(IGameCommand command);         // PlayerId принудительно = LocalPlayerId
    public void SubmitCommand(Func<long, IGameCommand> factory); // фабрика получает NextSequence()
    public void SendReady(bool ready);
    public void SendRole(NetRole role);
    public void SendRole(string role);
    public void SendChat(string text);
    public long SendPing();                                  // возвращает t, придёт в PongReceived
    public void Close();                                     // локальное закрытие
    public void Dispose();

    // События (см. примечание о потоках ниже):
    public event Action<LobbyState>? LobbyChanged;
    public event Action<StartMessage>? GameStarted;
    public event Action<SimulationSnapshot>? SnapshotReceived;
    public event Action<ChatServerMessage>? ChatReceived;
    public event Action<string>? Disconnected;               // причина: host_closed, rejected:<reason>, timeout, local_close, closed, ...
    public event Action<ErrorMessage>? ErrorReceived;
    public event Action<RejectMessage>? Rejected;
    public event Action<long>? PongReceived;
    public event Action? HostClosed;
    public event Action<RoomClientState>? StateChanged;
}
```

**Машина состояний:** `Idle → Connecting → Lobby → Playing → Disconnected`. `ConnectDirect/ConnectRelay` переводят в `Connecting`, шлют `hello` и ждут `welcome`; после `welcome` — `Lobby`; после `start` — `Playing`; `reject`/`host_closed`/обрыв/таймаут/локальный `Close()` — `Disconnected`. Повторное подключение через новый `RoomClient` или после `Disconnected` (сброс состояния в `Connect*`).

- `SubmitCommand` клонирует команду с `PlayerId = LocalPlayerId` (защита от подмены), `Sequence` оставляет как в переданной команде — используйте `NextSequence()` или перегрузку с фабрикой. `GameClient.cs`-подобный счётчик начинается с 0.
- Входящий `snapshot` декодируется `MessageCodec.DecodePayload<SimulationSnapshot>` (как в `GameClient`), сохраняется в `LatestSnapshot`, счётчик `SnapshotsReceived++`, затем событие `SnapshotReceived`.
- `ping`: `RoomClient` по умолчанию раз в 2 с шлёт `ping` (для тестов можно `AutoPingIntervalMs = 0`); на `pong` с известной меткой обновляет `PingMs = max(1, ceil(RTT мс))`, `LastRttMs`. На входящий `ping` хоста отвечает `pong` с тем же `t`.
- `HandleHostClosed`: поднимает `HostClosed`, `Disconnected("host_closed")`, закрывает линк. `HandleReject`: `Rejected`, `Disconnected("rejected:<reason>")`; незавершённый `Connect*` бросает `RoomRejectedException(reason)`.
- **Потоки:** события приходят на фоновом потоке приёма (кроме локального `Close()`); UI обязан маршалить их в главный поток (например, `CallDeferred`). Свойства потокобезопасны (внутренний lock).

---

## 5. Жизненные циклы и как запускать/останавливать

### 5.1. Хост: прямой режим (LAN / проброс порта)

```csharp
var host = new RoomHost(worldSeed, runIndex: 0, hostName: "Host", freeAccess: false);
host.LobbyChanged += state => { /* обновить экран лобби */ };
host.CommandRejected += (pid, type, reason) => { /* лог/уведомление */ };
var listener = new DirectHostListener(host, port: NetDefaults.DirectPort, bindAddress: "0.0.0.0");
listener.Start(); // слушает TCP 27502 (или переданный порт); при port=0 — listener.Port

// Лобби: клиенты подключаются и шлют hello/ready/role; кнопка «Старт»:
host.StartGame(initialMissionOfferIndex: null); // запускает WorldSimulation, рассылает start/lobby/snapshot

// В _Process (или своём цикле) каждый кадр:
host.Step(deltaSeconds);
SimulationSnapshot? localView = host.LatestSnapshot; // обновляется каждый тик 60 Гц
// Локальные команды игрока-хоста (UI сам ведёт счётчик Sequence, как в соло;
// PlayerId может быть любым — RoomHost нормализует его к 1):
host.SubmitLocalCommand(new RotateCommand(1, localSequence++, 1.0, 0.0, 0.0));

// Выход/закрытие:
listener.Close(); // или host.Close(); listener подписан на Closed и остановит accept
```

> Примечание: у `RoomHost` нет `NextSequence()`; локальный UI хоста нумерует команды сам (как в одиночном `SystemFlightView`), `PlayerId` нормализуется к 1.

### 5.2. Хост: relay-режим (комната создана через мастер HTTP 27500)

```csharp
var host = new RoomHost(worldSeed, runIndex: 0, hostName: "Host");
var connector = new RelayHostConnector(host);
await connector.ConnectAsync(relayHost, relayPort: NetDefaults.RelayPort /* 27501 */,
    roomCode: roomCode, relayToken: relayToken);
// После успеха relay зарегистрировал комнату; клиенты входят по коду комнаты.
host.StartGame(initialMissionOfferIndex);
// В _Process: host.Step(deltaSeconds);
// Закрытие:
connector.Close(); // отправит host_closed клиентам (через relay) и закроет relay/комнату
```

`RelayHostConnector` сам управляет виртуальными `IPeerLink` по `connId`; ручной `AddPeer` для него не нужен. Ошибка регистрации (`relay_error`) приводит к `RelayException` с текстом relay; обрыв relay — `RelayError("relay_closed:...")`, все виртуальные peer закрываются, `RoomHost` обновляет лобби.

### 5.3. Клиент

```csharp
var client = new RoomClient();
client.LobbyChanged += state => { /* UI лобби */ };
client.GameStarted += start => { /* перейти в полёт/сцену */ };
client.SnapshotReceived += snapshot => { /* jitter-buffer/интерполяция */ };
client.ChatReceived += chat => { /* лента чата */ };
client.Disconnected += reason => { /* экран разрыва/меню */ };

// Direct:
await client.ConnectDirect(hostAddress, NetDefaults.DirectPort /* 27502 */, playerName);
// Или relay:
await client.ConnectRelay(relayHost, NetDefaults.RelayPort /* 27501 */, roomCode, playerName);

// Лобби:
client.SendRole(NetRole.Navigator);
client.SendReady(true);

// После GameStarted / State == Playing:
client.SubmitCommand(new MoveCommand(client.LocalPlayerId, client.NextSequence(), 0.8, 0.0, 0.0));
client.SendChat("Погнали!");
long t = client.SendPing();

// Выход:
client.Close();
```

---

## 6. Обработка ошибок и устойчивость

- **Малформленный JSON** от клиента до `hello`/после: `error` `malformed`; хост не падает, остальные клиенты обслуживаются.
- **Кадр до `hello`** (не `hello`): `error` `expected_hello`, соединение закрывается.
- **Повторный `hello`**: `error` `already_joined`.
- **Кадр с длиной > `MaxFrameBytes` или некорректным UTF-8**: `FramedTcpConnection` бросает `InvalidDataException`, `FramedDuplex` закрывает только это соединение с причиной `invalid_frame`; хост удаляет peer.
- **Мусорная/неизвестная/NaN команда**: `error` `command_invalid`; хост продолжает тикать.
- **Обрыв клиента**: `RoomHost` удаляет его из лобби, рассылает обновлённый `lobby` (в т.ч. в фазе `playing`), при необходимости ставит нейтральные команды, поднимает `PeerLeft`; остальные клиенты продолжают получать снимки. Отправка в уже закрытый peer ловится и не рвёт цикл рассылки.
- **`relay_register`/`relay_join` с ошибкой**: relay шлёт `relay_error` и закрывает; `RelayHostConnector.ConnectAsync`/`RelayClientConnector.ConnectAsync` бросают `RelayException` с текстом `message`.
- **Таймаут `welcome`**: `RoomClient.ConnectTimeoutMs` (по умолчанию 10 000 мс), затем `TimeoutException` и состояние `Disconnected`.
- **`host_closed`**: клиенты получают событие `HostClosed` и `Disconnected("host_closed")`, линк закрывается; `RoomHost.Close()` рассылает `host_closed` до закрытия сокетов (writer-очередь `FramedDuplex` сливается перед закрытием).

---

## 7. Отличия и ограничения (важно для интеграции)

1. **Только TCP + JSON** (замороженный контракт MP1B); нет ENet/UDP, бинарного `NetSnapshot`, дельт и unreliable-канала. `SimulationSnapshot` сериализуется через `MessageCodec.EncodePayload` на 20 Гц и один раз на рассылку.
2. **Late join запрещён:** после `StartGame` новые `hello` получают `reject: lobby_full`. Реконнекта/resume-токенов и grace-периода нет; при обрыве слот освобождается, а клиент должен подключаться заново (в новую комнату/лобби).
3. **`roomCode` в direct-режиме** не проверяется хостом (в контракте нет отдельного reason для неверного кода); relay проверяет комнату сам. В `hello` поле передаётся для совместимости.
4. **`RoomHost.Close()` без слушателя/коннектора**: если UI закрывает только `RoomHost` (не `DirectHostListener`/`RelayHostConnector`), `DirectHostListener` сам остановит accept по событию `Closed`, а `RelayHostConnector` закроет relay-соединение после слива очереди. Предпочтительно закрывать владеющий коннектор/листенер.
5. **События на фоновых потоках:** `RoomHost` и `RoomClient` вызывают обработчики из потоков приёма сокетов/менеджера relay; не блокировать их и маршалить в главный поток Godot.
6. **Порядок команд:** команды разных клиентов применяются в порядке поступления на хост (очередь `WorldSimulation.Enqueue`); монотонность `Sequence` хост не проверяет (ядро использует `Sequence` только для seed прыжка), поэтому клиентский `NextSequence()` и нормализация `PlayerId` — ответственность клиента/слоя.
7. **`pingMs` хоста** в лобби обновляется после ответа клиента на host-`ping` (раз в 2 с в `Playing`), поэтому в лобби до старта у клиентов отображается 0; `PingMs` клиента обновляется его собственным `ping`/`pong` (идёт сразу после `welcome`, по умолчанию раз в 2 с). Каждое изменение `pingMs` хоста рассылает обновлённый `lobby`.
8. **`Chat` как `CommandType`** (легаси `ChatCommand`) разрешён всем ролям и пишет в `ChatLog` снимка; сетевой чат — отдельные сообщения `chat` (в `ChatLog` не попадает, хранится в `RoomClient.ChatHistory`).
9. **`CommandType.Jump`** в обычном режиме запрещён всем клиентским ролям (только хост или `freeAccess=true`).
10. **Мастер HTTP 27500** в этом слое не реализован: регистрация комнаты/выдача `relayToken` — зона серверного агента MP1B; Core принимает готовые `roomCode`/`relayToken`/`relayHost`/`relayPort` в параметрах.

---

## 8. Состав файлов

| Файл | Содержимое |
|---|---|
| `src/Core/Network/Net/NetFrameCodec.cs` | `NetDefaults`, `NetFrameCodec` |
| `src/Core/Network/Net/FramedTcpConnection.cs` | `FramedTcpConnection` (async/sync R/W, лимит, отмена, close) |
| `src/Core/Network/Net/NetMessages.cs` | `NetMessageTypes`, DTO сообщений, `NetMessageCodec` |
| `src/Core/Network/Net/RolePolicy.cs` | `NetRole`, `NetRoleParser`, `RolePolicy` |
| `src/Core/Network/Net/LobbyState.cs` | `RoomPhase`, `LobbyState` (+ конвертация `LobbyMessage`) |
| `src/Core/Network/Net/NetSupport.cs` | `RelayException`, `RoomClientException`, `RoomRejectedException`, `NetTextSanitizer` |
| `src/Core/Network/Net/NetCommandHelper.cs` | нормализация `PlayerId` команды, проверка конечности чисел |
| `src/Core/Network/Net/IPeerLink.cs` | `IPeerLink`, `IRoomLink`, `FramedDuplex`, `TcpPeerLink`, `DirectRoomLink` |
| `src/Core/Network/Net/RoomHost.cs` | `RoomHost` (сессионный движок, лобби, роли, 20 Гц снимки, чат, ping, дисконнекты, `Close`) |
| `src/Core/Network/Net/RoomClient.cs` | `RoomClient`, `RoomClientState` |
| `src/Core/Network/Net/DirectHostListener.cs` | `DirectHostListener` |
| `src/Core/Network/Net/RelayConnectors.cs` | `RelayHostConnector`, `RelayPeerLink`, `RelayClientConnector` |
| `tests/UnitTests/NetFrameCodecTests.cs` | кадрирование/лимиты/UTF-8/`FramedTcpConnection` на потоках |
| `tests/UnitTests/NetMessageCodecTests.cs` | DTO roundtrip, точные camelCase-имена, nullable `initialMissionOfferIndex`, толерантность, ошибки |
| `tests/UnitTests/NetRolePolicyTests.cs` | матрица ролей, host-only, freeAccess, парсер, санитайзер |
| `tests/UnitTests/NetRoomHostTests.cs` | `RoomHost` на in-memory peer: hello/reject/лобби/роли/ready/start/снимки 3 тика/аккумулятор/команды/роли/freeAccess/NextRun/чат/ping/отключение/`host_closed`/малформ/детерминизм против `GameServer` |
| `tests/IntegrationTests/NetDirectIntegrationTests.cs` | direct TCP localhost: 2 клиента, лобби, старт с контрактом, 20 Гц снимки и digest, чат, ping, роли/freeAccess/NextRun, отключение, `host_closed`, 4-й клиент `full`, raw-отказы/малформ/oversized, сброс ввода пилота |
| `tests/IntegrationTests/NetRelayIntegrationTests.cs` | in-test TCP fake relay по замороженному протоколу + `RelayHostConnector`/`RelayClientConnector`/`RoomClient`: 2 клиента end-to-end, digest снимков, чат, ping, роли, дисконнект, `host_closed`; ошибки `relay_error` (неверный токен/неизвестная комната) |

---

## 9. Тесты и результаты

Проверено локально (Windows, .NET 8, `dotnet build DarkSpace.sln`):

- Сборка солюшена: **0 ошибок, 0 предупреждений**.
- `dotnet test tests/UnitTests/UnitTests.csproj`: **812 пройдено, 0 не пройдено, 0 пропущено** (было 780; добавлено **32** юнит-теста в 4 новых файлах `Net*Tests.cs`).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj`: **22 пройдено, 0 не пройдено, 0 пропущено** (было 15; добавлено **7** интеграционных тестов в 2 новых файлах `Net*Tests.cs`).
- Интеграционные `Net*`-тесты прогнаны 5 раз подряд — все прогоны зелёные (эфемерные порты `port: 0` на `127.0.0.1`, ожидание условий через polling с таймаутом, без фиксированных sleep в ассертах).

Команды выборочного запуска:

```powershell
dotnet test tests/UnitTests/UnitTests.csproj --filter "FullyQualifiedName~Net"
dotnet test tests/IntegrationTests/IntegrationTests.csproj --filter "FullyQualifiedName~Net"
```

Имена новых тестовых классов: `NetFrameCodecTests`, `NetMessageCodecTests`, `NetRolePolicyTests`, `NetRoomHostTests` (unit); `NetDirectIntegrationTests`, `NetRelayIntegrationTests` (integration).

---

## 10. Резюме для Godot-агента

1. Используйте `NetDefaults.DirectPort` (**27502**), `NetDefaults.RelayPort` (**27501**); мастер HTTP — **27500** (за серверным агентом).
2. Хост: `new RoomHost(...)` → `new DirectHostListener(host, NetDefaults.DirectPort).Start()` **или** `new RelayHostConnector(host)` + `await connector.ConnectAsync(relayHost, NetDefaults.RelayPort, roomCode, relayToken)`. В `_Process`: `host.Step(delta)`; локальный UI читает `host.LatestSnapshot`, шлёт `host.SubmitLocalCommand(...)`, `host.SendHostChat(...)`, лобби-изменения — `host.SetPlayerRole(...)`/`host.SetFreeAccess(...)`; старт — `host.StartGame(initialOfferIndex)`. Выход — `listener.Close()` / `connector.Close()`.
3. Клиент: `new RoomClient()` → `await client.ConnectDirect(host, NetDefaults.DirectPort, name)` **или** `await client.ConnectRelay(relayHost, NetDefaults.RelayPort, roomCode, name)`; в лобби `SendRole/ SendReady`; после `GameStarted` — `SubmitCommand(...)` с `client.NextSequence()`, `SendChat`, `SendPing`, рендер по `SnapshotReceived`/`LatestSnapshot`; все события маршалить в главный поток; выход — `client.Close()`.
4. При отказе `Connect*` ловит `RoomRejectedException.Reason` (`full`/`version`/`lobby_full`/`name`) или `RelayException`; при разрыве — `Disconnected(reason)`.
