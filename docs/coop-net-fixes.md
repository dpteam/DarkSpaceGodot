# Dark Space — исправления кооп-сети (вход в комнату, раздельное управление, док/отстыковка, hub_presence)

**Дата:** 2026-12-15
**Ветка:** `zz/netfix` (worktree; HEAD на `c782a78`)
**Область:** `src/Core/Network/Net/**`, `src/Core/Simulation/NetworkSnapshotTimeline.cs`, `src/UI/Net/NetSession.cs`, `src/UI/Net/MasterApiClient.cs`, `src/UI/Multiplayer/MultiplayerMenuPanel.cs`, `src/UI/Multiplayer/MultiplayerLobbyPanel.cs`, `src/Gameplay/Ship/SystemFlightView.cs` (+ новый partial `SystemFlightView.Net.cs`), `servers/DarkSpace.Servers/RoomRegistry.cs` (+ `SelfTest.cs`), тесты.
**Не менялись:** `SimulationSnapshot`/`SnapshotDigest`/golden, `project.godot`, `SettingsPanel`, `src/Gameplay/Station/**`, `src/UI/Gameplay/Hub/**`, `ShipHud.cs`, `FlightSystemsOverlay.cs`, `ROADMAP.md`, `README.md`, `MEMORY.md`, `GuideContent.cs`, `CoopPingTests.cs`/`NetPingMarkers.cs` (пинг-маркеры сохранены без изменений).

---

## 1. «Нельзя присоединиться к игре, когда уже создана комната»

### Что проверено
- Живой мастер `http://play.dartpower.xyz:27500` (`/healthz`, `/v1/rooms`) и локальный `127.0.0.1:27500` (не перезапускались): `POST /v1/rooms`, `GET /v1/rooms/{code}`, `PATCH` heartbeat, `DELETE` работают; `relayHost=play.dartpower.xyz:27501`.
- Полный тракт Core против живого relay (Python-пробой и временный C#-пробник на `RoomHost`/`RelayHostConnector`/`RoomClient`): `relay_register` → `relay_joined` → `relay_peer` → `hello`/`welcome` → `lobby` — доставка есть.
- UI-поток в headless Godot (два процесса, реальные `MainMenu` → `MultiplayerMenuPanel` → `MultiplayerLobbyPanel`, кнопки `Создать комнату` и `Присоединиться по коду`): при латинском коде комната создаётся и клиент входит в лобби, heartbeat держит комнату живой > 40 с.
- Значит, базовый happy-path исправен; реальные причины «нельзя присоединиться» — краевые баги в нормализации/валидации/статусе:

### Причины и исправления
1. **Русская раскладка при вводе кода.** `MasterApiClient.NormalizeCode` использовал `char.IsLetterOrDigit`, поэтому кириллица («АУСЧО7» вместо `FECXJ7`, набранные теми же физическими клавишами в ЙЦУКЕН) уходила на мастер как есть → `404 room_not_found` → «Комната не найдена». Серверный `RoomRegistry.NormalizeCode` тоже не понимал кириллицу.
   - Добавлен `NetRoomCode.Normalize/IsValid` (`src/Core/Network/Net/NetRoomCode.cs`): раскладка ЙЦУКЕН → физические клавиши QWERTY, верхний регистр, только алфавит кода `ABCDEFGHJKLMNPQRSTUVWXYZ23456789` (без I, O, 0, 1), дефисы/пробелы отбрасываются.
   - `MasterApiClient.NormalizeCode` делегирует в `NetRoomCode.Normalize`; `MultiplayerMenuPanel.OnJoinByCode` и `NetSession.JoinByCodeAsync` проверяют `NetRoomCode.IsValid` и показывают понятную ошибку с подсказкой про раскладку.
   - `servers/DarkSpace.Servers/RoomRegistry.NormalizeCode` синхронно получил ту же таблицу ЙЦУКЕН → QWERTY (нужно для старых/сырых HTTP-клиентов; **для работы исправленного клиента с уже запущенным мастером перезапуск сервера не требуется** — клиент нормализует код сам; серверную правку нужно задеплоить при следующем обновлении бинаря; живой сервер не перезапускался).
2. **Зависший `busy` в меню при ранних ошибках.** `NetSession.JoinByCodeAsync`/`JoinDirectAsync`/`TryBeginStart` возвращали `Task.FromException` до `RunStartAsync`, не вызывая `ErrorOccurred`/`FailStart`: `MultiplayerMenuPanel` оставался `_busy=true` с заблокированными кнопками и без текста ошибки. Теперь используется `FailStartTask(message)` — ошибка показывается в панели, `busy` сбрасывается.
3. **Устаревший статус комнаты на мастере.** После `StartGame` мастер узнавал `playing` только на следующем heartbeat (до 10 с): «Список комнат» показывал комнату как «лобби», а вход затем отклонялся хостом (`lobby_full`). `NetSession` теперь сразу отправляет heartbeat при смене статуса/числа игроков (`ReportMasterLobbyChangeIfNeeded` + `ScheduleHeartbeat` в `StartGame`). Late join по-прежнему запрещён контрактом (после старта — `reject:lobby_full`), но список комнат и статус синхронны.
4. **Совместимость/сервер:** `MasterApi`/`RoomRegistry` ответы (`relayHost`, `relayPort`, `hostToken`, `relayToken`, `worldSeed` ulong, `status`) проверены, формат не менялся.

---

## 2. Раздельное управление кораблём (по умолчанию, без «общего руля»)

### Причина
`NetSession.HostViaMasterAsync` и `HostDirectAsync` создавали `RoomHost(..., freeAccess: true)`, а `NetSession.FreeAccess` и UI-лобби по умолчанию были включены. Клиент без проверки роли отправлял `Move/Rotate` каждый тик, хост применял команды всех игроков к одному кораблю — управление становилось общим; отказы роли спамили чат системными сообщениями.

### Как теперь устроено
- **По умолчанию `freeAccess = false`**: в `RoomHost` (уже было false по конструктору), в `NetSession` (`HostViaMasterAsync`/`HostDirectAsync` передают `freeAccess: false`, свойство `FreeAccess` по умолчанию `false`, сбрасывается в `Leave()`), в UI лобби переключатель «Свободный доступ (общее управление)» выключен и явно отражает состояние сессии.
- **Хост — Пилот** (`LocalRole == Pilot`, `IsLocalPlayerPilot == true`), ему доступны все команды.
- **Клиент** может отправлять команду только если `RolePolicy.IsAllowed(LocalRole, type, FreeAccess, isHost: false)`:
  - Пилот: `Move`, `Rotate`, `SetSupercruise`, `SetCascadeDrive`, `SetAutoNavigate`, `Dock`, `DockStation`, `TakeOff`, `SetTarget`;
  - Штурман: `SetTarget`, `SetAutoNavigate`, `SetCascadeDrive`, `ComputerLoad/Run/Stop`;
  - Квартирмейстер: `AcceptMission`, `AbandonMission`, `Refuel`, `Buy/SellCommodity`, `Buy/SellItem`, `BarOrder`;
  - Экипаж: только чат;
  - `NextRun`/`AbandonRun` — всегда только хост (даже при `freeAccess=true`).
- **`freeAccess` передаётся клиентам** в сообщении `lobby` (новое необязательное поле `freeAccess`, старые хосты его не шлют → у нового клиента `false`; старые клиенты поле игнорируют). `LobbyState`/`LobbyMessage`/`RoomClient.FreeAccess`/`NetSession.FreeAccess` обновляются синхронно; `RoomHost.SetFreeAccess` рассылает обновлённый `lobby` при изменении.
- **Один удалённый Пилот:** `RoomHost.SetPlayerRole` и `RoleMessage("pilot")` назначают Пилота только одному удалённому клиенту: при назначении нового Пилота прежний удалённый Пилот переводится на роль по умолчанию своего слота (Навигатор/Квартирмейстер/Экипаж). Хост остаётся Пилотом-владельцем. Если `freeAccess=true`, общее управление разрешено явно.
- **Гейт в `SystemFlightView`:** `SendCommand` проверяет `AllowNetworkCommand(command)` (partial `SystemFlightView.Net.cs`); запрещённые роли команды **не отправляются** хосту (без спама отказов). При попытке управления/команды вне роли один раз на состояние показывается подсказка: `УПРАВЛЯЕТ ПИЛОТ · ВАША РОЛЬ: <роль>` (или `КОМАНДА НЕДОСТУПНА ВАШЕЙ РОЛИ: <роль>`). При входе в полёт не-Пилоту без freeAccess подсказка показывается один раз автоматически. Нейтральные `Move(0,0,0)/Rotate(0,0,0)` при открытии панелей/чата подсказку не вызывают. Панели по ролям (рынок/контракты/ПК/карта/чат) продолжают работать через тот же `SendCommand` и `RolePolicy`.
- **Публичные helper-ы `NetSession`** для UI/гейта:
  ```csharp
  public NetRole LocalRole { get; }                  // хост = Pilot; клиент — из ростера лобби
  public bool IsLocalPlayerPilot { get; }            // соло/хост или роль Pilot
  public bool IsLocalPlayerPilotOrFreeAccess { get; } // соло/хост/freeAccess/роль Pilot
  public bool CanLocalPlayerUse(CommandType type);   // полная проверка RolePolicy с учётом FreeAccess
  ```
- Роли в лобби: хост циклически меняет роль слота кнопкой/`Q`/`E` (цикл Пилот → Штурман → Квартирмейстер → Экипаж → Пилот), клиент видит свою роль и статус freeAccess в лобби.

---

## 3. Дёрганье у станции в сети (вход/выход из дока, отстыковка)

### Причины
1. **Сброс аккумулятора при закрытии хаба.** `CloseDockedHub` делал `_accumulator = 0.0` даже в сети: у хоста (и в соло) терялся остаток фиксированного тика, `alpha` презентации прыгал; у клиента ломался локальный ритм ввода/сглаживания.
2. **Скачки времени рендера из-за джиттера прихода снимков.** `NetworkSnapshotTimeline.TrySample` считал `renderTime = last.SimTime + (now − last.Arrival) − delay`: если очередной 20 Гц снимок опаздывал/приходил пачкой, время рендера откатывалось назад или прыгало вперёд на каждом снимке → рывки корабля/камеры (у станции заметнее всего).
3. **Интерполяция сквозь телепорт стыковки.** `ApplyDockStation` за один тик ставит корабль в док-точку (сдвиг до 0.05 а.е.) и меняет ориентацию. Таймлайн интерполировал старый и новый снимки 50 мс, а `DockedStation` (дискретное поле берётся из `current`) переключался сразу в начале интервала — камера/позиция дёргались.
4. **Резкий разворот камеры.** В доке `UpdateCamera` подменял `forward` на направление к станции, а при отстыковке (`DockedStation=false`) мгновенно возвращал `forward` корабля (почти 180°); `_dockCameraBlend` сглаживал только отход камеры на 12 км, но не направление взгляда.

### Исправления
- `NetworkSnapshotTimeline`:
  - Сглаженное смещение часов `SimTime − Arrival` (`ClockResyncRate = 4/с`, переброс при ошибке > 0.5 с) и монотонное не убывающее время рендера внутри эпохи → джиттер прихода больше не откатывает/не прыгает время рендера.
  - Распознавание телепорта `IsTeleport`: смена эпохи, переход `DockedStation false → true`, либо скачок позиции больше `TeleportPositionAllowance + TeleportVelocityFactor * maxSpeed * dt` — буфер и часы перебазируются на новый снимок (мгновенный чистый переход без «смазывания» 50 мс). Обычная отстыковка (`true → false` без телепорта) буфер **не** сбрасывает.
  - Старые тесты сохранены; добавлены тесты на джиттер прихода, стыковку/отстыковку и большой скачок.
- `SystemFlightView`:
  - `CloseDockedHub` больше не сбрасывает `_accumulator` (и не трогает `_netTimeline`/`_netClock`); таймлайн и часы продолжают идти через открытый хаб.
  - `UpdateCamera`: направление взгляда плавно смешивается `SlerpDirection(shipForward, stationDirection, smoothstep(_dockCameraBlend))`; `_dockCameraBlend` управляет и разворотом, и отходом на 12 км; при стыковке камера плавно доворачивается к станции, при отстыковке — плавно возвращается к курсу корабля (0.35 с), без разворота на 180°.
  - `SmoothDockTeleport` (partial `SystemFlightView.Net.cs`): при телепорте стыковки визуальная позиция плавно подтягивается из предыдущей в док-точку за ~0.18 с (smoothstep) — работает одинаково у хоста и клиента; `present` сглаживается до `UpdateScene/UpdateCamera/Stardust/HUD`.
  - Презентация хоста по-прежнему использует 60 Гц интерполяцию тиков; после закрытия хаба остаток аккумулятора сохраняется — скачка нет.

---

## 4. Транспорт кооп-присутствия на станции (`hub_presence`)

Транспорт и хост-авторитетная валидация готовы; **в `StationHubView`/`StationHubController` пока не встроены** (по условию — интеграцию делает другой агент). Сигнатуры для интегратора:

### Wire-формат (JSON, тип `hub_presence`)
Клиент → хост (`HubPresenceClientMessage`):
```json
{"type":"hub_presence","x":1.5,"y":0.0,"z":-3.25,"yaw":0.75,"anim":"emote:wave","id":77,"left":false}
```
Хост → все joined-сессии, включая отправителя (`HubPresenceMessage`):
```json
{"type":"hub_presence","playerId":2,"slot":1,"name":"Bob","x":1.5,"y":0.0,"z":-3.25,"yaw":0.75,"anim":"emote:wave","id":77,"left":false}
```
- Позиция — метры локального пространства 3D-хаба; хост проверяет конечность (`hub_presence_invalid` при NaN/Inf) и клампит `x/y/z` в `±50 м` (`HubPresenceRules.MaxCoordinateMeters`), `yaw` нормализует в `(−π, π]`, `anim` — из белого списка `""`, `"idle"`, `"walk"`, `"run"`, `"sit"`, `"emote:wave"`, `"emote:nod"`, `"emote:dance"`, `"emote:laugh"`, `"emote:point"`, `"emote:shrug"` (неизвестное → `"idle"`, длина ≤ 32).
- `playerId`/`slot`/`name` всегда подставляет хост из сессии; клиентские поля с такими именами в клиентском сообщении не используются.
- Только фаза `RoomPhase.Playing` (до старта клиент получает `error:"not_started"` / `RoomClient.SendHubPresence` возвращает `false`).
- Троттлинг: не чаще **0.1 с модельного времени на игрока** (`HubPresenceRules.MinIntervalSeconds`, ~10 Гц), у хоста отдельный троттлинг; лишние обновления молча отбрасываются. `left:true` троттлингом не блокируется и сбрасывает таймер.
- Выход из хаба: `left:true` (явный вызов `SendHubPresenceLeft` или дисконнект — `RoomHost.OnPeerClosed` сам рассылает `left:true`, если игрок был в хабе; хост — `SendHostHubPresenceLeft`).

### Публичные сигнатуры
```csharp
// Core: DarkSpace.Core.Network.Net
public static class NetMessageTypes { public const string HubPresence = "hub_presence"; }
public sealed class HubPresenceClientMessage : NetMessage
{
    public HubPresenceClientMessage(double x, double y, double z, double yaw, string anim, long id = 0, bool left = false);
    public double X { get; init; } public double Y { get; init; } public double Z { get; init; }
    public double Yaw { get; init; } public string Anim { get; init; } public long Id { get; init; } public bool Left { get; init; }
}
public sealed class HubPresenceMessage : NetMessage
{
    public HubPresenceMessage(int playerId, int slot, string name, double x, double y, double z, double yaw, string anim, long id, bool left = false);
    // PlayerId, Slot, Name, X, Y, Z, Yaw, Anim, Id, Left
}
public static class HubPresenceRules { /* MaxCoordinateMeters=50, MinIntervalSeconds=0.1, MaxAnimLength=32,
    DefaultAnim="idle", AllowedAnims, AreFinite, ClampCoordinate, NormalizeYaw, NormalizeAnim, IsThrottleElapsed */ }
public sealed record HubPresenceEvent(int PlayerId, int Slot, string Name, double X, double Y, double Z, double Yaw, string Anim, long Id, bool Left);

// RoomHost
public bool SendHostHubPresence(float x, float y, float z, float yaw, string anim, long id = 0);
public bool SendHostHubPresenceLeft();
public event Action<HubPresenceMessage>? HubPresenceBroadcast; // включает и присутствие хоста

// RoomClient
public bool SendHubPresence(float x, float y, float z, float yaw, string anim, long id = 0);
public bool SendHubPresenceLeft();
public bool HubPresenceUnsupported { get; } // старый хост отверг тип — отправка отключена
public event Action<HubPresenceEvent>? HubPresenceReceived; // включая Left=true
public event Action<HubPresenceEvent>? HubPresenceLeft;

// Autoload NetSession (события уже маршалятся в главный поток)
public bool SendHubPresence(float x, float y, float z, float yaw, string anim);
public bool SendHubPresenceLeft();
public event Action<HubPresenceEvent>? HubPresenceReceived;
public event Action<HubPresenceEvent>? HubPresenceLeft;
```
Интегратору `StationHubView`: при движении локального аватара/смене анимации вызывать `NetSession.Instance?.SendHubPresence(x, y, z, yaw, anim)` (не чаще 10 Гц; транспорт сам дополнительно троттлит на хосте) и `SendHubPresenceLeft()` при выходе из хаба; подписаться на `HubPresenceReceived` (рисовать/обновлять аватары по `PlayerId`, удалять при `Left`) и `HubPresenceLeft`.

### Обратная совместимость
- Старый клиент получает `hub_presence` → `NetMessageCodec.Decode` бросает `FormatException`, `RoomClient.OnLinkFrame` молча игнорирует кадр — сессия не рвётся.
- Новый клиент со старым хостом: старый `RoomHost` не знает тип и отвечает `error:"malformed"`; `RoomClient` распознаёт это после своей отправки, выставляет `HubPresenceUnsupported=true`, перестаёт слать `hub_presence` (нет флуда), а `NetSession` один раз показывает системное сообщение «Хост не поддерживает присутствие игроков на станции (старая версия игры).». Сессия продолжает работать.

---

## 5. Файлы

| Файл | Изменение |
|---|---|
| `src/Core/Network/Net/NetRoomCode.cs` | **новый**: нормализация кода комнаты (ЙЦУКЕН→QWERTY, алфавит, `IsValid`) |
| `src/Core/Network/Net/NetHubPresence.cs` | **новый**: `HubPresenceRules`, `HubPresenceEvent` |
| `src/Core/Network/Net/NetMessages.cs` | тип `hub_presence`, DTO клиента/широковещания, `DecodeHubPresence`, `LobbyMessage.FreeAccess` |
| `src/Core/Network/Net/LobbyState.cs` | `FreeAccess` (опционально, по умолчанию false) в `LobbyState`/`ToMessage`/`FromMessage` |
| `src/Core/Network/Net/RolePolicy.cs` | без изменений API (используется новый гейт) |
| `src/Core/Network/Net/RoomHost.cs` | `SetFreeAccess` рассылает lobby; единственный удалённый Пилот; `hub_presence` (валидация/троттлинг/left/дисконнект/события/хост-методы) |
| `src/Core/Network/Net/RoomClient.cs` | `FreeAccess`, `SendHubPresence/Left`, события присутствия, `HubPresenceUnsupported`, защита от старого хоста |
| `src/Core/Simulation/NetworkSnapshotTimeline.cs` | сглаженное смещение часов, монотонное время рендера, телепорт стыковки/скачок позиции |
| `src/UI/Net/NetSession.cs` | `freeAccess=false` по умолчанию, `LocalRole`/`IsLocalPlayerPilot`/`IsLocalPlayerPilotOrFreeAccess`/`CanLocalPlayerUse`, `SendHubPresence/Left` + события, немедленный heartbeat статуса/игроков, `FailStartTask`, нормализация кода, ошибки старого хоста |
| `src/UI/Net/MasterApiClient.cs` | `NormalizeCode` через `NetRoomCode` |
| `src/UI/Multiplayer/MultiplayerMenuPanel.cs` | проверка кода через `NetRoomCode.IsValid` + подсказка про раскладку |
| `src/UI/Multiplayer/MultiplayerLobbyPanel.cs` | тексты раздельного управления/ролей, freeAccess по умолчанию выкл. |
| `src/Gameplay/Ship/SystemFlightView.cs` | минимально: гейт `AllowNetworkCommand` в `SendCommand`, `SmoothDockTeleport`/подсказка роли в `_Process`, отсутствие сброса аккумулятора в `CloseDockedHub`, плавный разворот камеры в `UpdateCamera` |
| `src/Gameplay/Ship/SystemFlightView.Net.cs` | **новый partial**: гейт ролей/подсказка, сглаживание телепорта стыковки, `SlerpDirection` |
| `servers/DarkSpace.Servers/RoomRegistry.cs` | нормализация кода с ЙЦУКЕН→QWERTY |
| `servers/DarkSpace.Servers/SelfTest.cs` | +1 проверка нормализации раскладки (selftest 138) |
| `tests/UnitTests/CoopNetFixesTests.cs` | **новый**: код комнаты, `LobbyMessage.FreeAccess`, codec/rules/host/leave/disconnect `hub_presence`, старый хост, клиентская валидация |
| `tests/UnitTests/NetRolePolicyTests.cs` | +1 тест раздельного управления/freeAccess |
| `tests/UnitTests/NetRoomHostTests.cs` | +2 теста: freeAccess off/явный, один удалённый Пилот |
| `tests/UnitTests/NetworkSnapshotTimelineTests.cs` | +4 теста: джиттер, стыковка/телепорт, отстыковка, скачок позиции |
| `tests/IntegrationTests/NetDirectIntegrationTests.cs` | +3 теста: роли без freeAccess, Пилот/не-Пилот + digest, hub_presence (direct) |
| `tests/IntegrationTests/NetRelayIntegrationTests.cs` | +2 теста: раздельное управление/freeAccess, hub_presence (relay) |

---

## 6. Проверка

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений / 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj` — зелёный (1247 тестов; было 1227, +20).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — зелёный (31 тест; было 26, +5).
- `dotnet build servers/DarkSpace.Servers/DarkSpace.Servers.csproj -c Release -v q` — 0 предупреждений/0 ошибок; `--selftest` — **138 passed, 0 failed**.
- Живой мастер `play.dartpower.xyz:27500` и локальный `127.0.0.1:27500` не останавливались/не перезапускались; проверены `/healthz`, `/v1/rooms`, create/resolve/heartbeat/delete; временные комнаты удалены.
- Headless Godot UI-пробник (два процесса) использовался для воспроизведения/проверки входа в комнату; временные файлы `zz_*` и пробный скрипт удалены.

## 7. Риски и что осталось

1. **Серверный бинарь:** живой процесс `DarkSpace.Servers` запущен из старого Release-бинаря без нормализации ЙЦУКЕН; исправленный клиент всё равно работает (нормализует код до запроса). Для приёма сырых кириллических кодов от сторонних HTTP-клиентов нужно пересобрать/задеплоить `servers/**` (не делалось по условию).
2. **Late join** после `StartGame` по-прежнему запрещён (`reject:lobby_full`) — это дизайн MVP; статус `playing` теперь сразу уходит мастеру.
3. **Один удалённый Пилот:** хост остаётся Пилотом-владельцем и может управлять одновременно с назначенным клиентом-Пилотом; это осознанно (хост — авторитет и «капитан»), но если нужен строгий «только один штурвал», потребуется отдельный флаг передачи штурвала хосту.
4. **`hub_presence` не встроен в `StationHubView`** — транспорт/валидация/события готовы, интеграция за агентом хаба (сигнатуры выше).
5. **Сглаживание стыковки** — визуальное (позиция 0.18 с, камера 0.35 с); симуляция/снимок/детерминизм не менялись. В соло/хосте/клиенте используется один и тот же код сглаживания.
6. **Сетевой джиттер:** время рендера теперь монотонно и сглажено; при долгом голоде буфера (>120 мс задержки + 0.25 с экстраполяции) сохраняется прежнее поведение удержания последнего снимка и индикатор «СВЯЗЬ С ХОСТОМ…».
