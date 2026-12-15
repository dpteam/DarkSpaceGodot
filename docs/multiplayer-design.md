# Dark Space — мультиплеер с друзьями: аудит, архитектура и план реализации MVP

**Дата:** 2026-12-15
**Статус:** design-only; этот документ — единственное изменение (код, тесты и конфиги не менялись).
**Цель:** играть с 2–4 друзьями в ближайшее время: listen-server (хост = сервер + игрок), мастер-сервер (лобби, комнаты, invite-коды), UDP-релей (обязателен для NAT/CGNAT) и клиент-серверная архитектура поверх существующего детерминированного ядра.
**Связанные документы:** `docs/friendslop-plan.md`, `docs/friendslop-runs-tech.md`, `docs/friendslop-runs-roles-loop.md`, `docs/friendslop-runs-catalog.md`, `docs/integration-m0-final.md`, `docs/controls-gamepad-implementation.md`, `docs/simulation-replay.md`, `MEMORY.md`, `ROADMAP.md` (P5.5).

> Факты о коде сверены с репозиторием на 2026-12-15. Числа размеров бинарного снапшота — расчётные оценки по полям (помечены как оценка), JSON-замер v5 — из `docs/friendslop-runs-tech.md`.

---

## 0. TL;DR

1. **Игровая модель MVP — Option A «общий корабль» (shared ship crew).** Один `WorldSimulation` на хосте, один корабль, общие кредиты/топливо/трюм/рынок/контракты. Хост — slot 0 (`PlayerId = 1`), клиенты — slots 1..3 (`PlayerId = 2..4`). Option B (свой корабль у каждого) и hybrid (несколько кораблей в системе) требуют мульти-сущностного рефакторинга ядра (`WorldSimulation` хранит скалярные поля одного корабля) — не сейчас. `ShipId`/`Slot` резервируются в протоколе на будущее.
2. **Хост авторитетен, клиенты — «тонкие» рендеры.** Клиенты не запускают `WorldSimulation` и не симулируют физику: получают бинарные снапшоты 20 Гц (каждый 3-й тик из 60 Гц), шлют команды по надёжному каналу, рендерят через новый сетевой jitter-buffer + интерполяцию. Без предсказания и без rollback в MVP.
3. **Роли — это маска команд в сетевом слое, а не в ядре.** `Pilot` (штурвал), `Navigator` (карта/цель/ПК/автопилот/«Каскадёр»), `Quartermaster` (контракты/рынок/заправка), наблюдатель; хост может передать штурвал/роль другому слоту и включить «свободный доступ». Ядро и `SnapshotDigest v7` не трогаются.
4. **Станция (хаб) в MVP — локальный оверлей у каждого клиента**, как в соло: при `DockedStation == true` игрок жмёт `E` и открывает `StationHubView`; команды хаба уходят на хост и валидируются ролью. Синхронизации аватаров/беготни по станции в MVP нет.
5. **Транспорт — ENet (UDP).** В игре — `ENetMultiplayerPeer` (Godot 4.7.2), наши пакеты — собственный бинарный конверт (`magic, version, opcode, flags, senderSlot, seq, tick, payload`) через `SceneMultiplayer.SendBytes`/`PeerPacket` на 3 канала: `Control` (Reliable), `Snapshots` (UnreliableOrdered), `Keyframes/Bulk` (Reliable). Никаких `@rpc`/`MultiplayerSpawner`.
6. **Мастер-сервер** — HTTP REST (JSON, `/v1`): создание комнаты, heartbeat, закрытие, список публичных комнат, резолв invite-кода в план подключения (`direct`/`relay`), healthz. Без аккаунтов и БД (in-memory + TTL). **Релей** — UDP-ENet сервер: аутентификация по токену комнаты, маршрутизация наших конвертов между хостом и клиентами по `connId`; полезную нагрузку не разбирает. Оба можно поднять одним .NET 8 консольным процессом (`master` + `relay`).
7. **Invite-код = код комнаты (6 символов Crockford base32, `K7M2-Q9`)**, который резолвится мастером; прямой `IP:port` — запасной режим (LAN/проброс UDP 7777). Relay — режим по умолчанию для интернета: ни хосту, ни клиентам не нужны входящие порты и проброс. Hole punching/UPnP — не в MVP.
8. **Снапшоты — отдельный `NetSnapshot` + бинарный кодек в Core.** Полный снапшот без текстов ≈ **1,1–1,3 КБ** (оценка), дельта ≈ **180–350 Б**; тексты (доска контрактов, уведомления, чат) — событийно/keyframe. Это в разы дешевле текущего JSON (`SimulationSnapshot` v5 — 3980 Б payload / 4501 Б конверт; в v7 с контрактами/лентой ещё больше), а главное — `CaptureSnapshot` и сериализация делаются **один раз за снапшот**, а не на каждого клиента каждый тик.
9. **Одиночная игра и golden v7 не меняются:** `darkspace-snapshot-v7`, `a9b15dfb…`, 780 unit + 15 integration остаются зелёными. Новый сетевой слой живёт рядом (`src/Core/Network/Net/*`, `src/Network/*`), легаси `GameServer`/`GameClient`/`LoopbackTransport`/`MessageCodec`/`CommandCodec` не ломаются. `SimulationSnapshot` в MVP не расширяется; если когда-то понадобится — только осознанный `v8` + новый golden + `docs/simulation-replay.md`.
10. **Порядок работ:** (a) Core-протокол и бинарный `NetSnapshot` + тесты; (b) master+relay серверы (параллельно, независимы); (c) игровой адаптер, сессия-автолоад, меню/лобби, crew HUD/чат/пинг, интеграция в `SystemFlightView`; (d) E2E-стенд (headless host + 2 клиента, localhost direct + relay); (e) документация. Ориентир: **~10–14 агент-дней**, при 3–4 параллельных субагентах — около недели-полутора.

---

## 1. Аудит текущего состояния

### 1.1. Что уже есть (факты по коду)

| Компонент | Файл(ы) | Фактическое состояние |
|---|---|---|
| Симуляция | `src/Core/Simulation/WorldSimulation*.cs` | Один корабль: скалярные `_position`, `_velocity`, `_orientation`, `Credits`, `Fuel`, `_tradeCargo`, `_cargo`, `_chatLog`, `_computer`; фиксированный тик через `Advance(dt)`; очередь `_pending` (`Enqueue`) применяется в порядке поступления. 24 типа команд (`CommandType`). |
| `PlayerId` в ядре | `WorldSimulation.cs` | Используется **только** для строки чата: `_chatLog.Add($"[{chat.PlayerId}] {chat.Text}")` (строка 1442). Никаких прав, ростера, сущностей игрока в мире нет. |
| Команды | `src/Core/Simulation/*Command.cs` | `IGameCommand(CommandType Type, int PlayerId, long Sequence)`. `Sequence` реально влияет на seed прыжка (`ApplyJump`), поэтому его нельзя подменять на серверный счётчик. Валидация NaN/Inf/диапазонов — частично в ядре, частично отсутствует (например, длина текста `ChatCommand` в кодеке не ограничена). |
| Сервер | `src/Core/Network/GameServer.cs` | Владеет `WorldSimulation`. `AddConnection(playerId, transport)` — кидает исключение при дубле `PlayerId`, сразу шлёт снимок. `HandleMessage`: принимает только `Command`, декодирует JSON, проверяет `command.PlayerId == playerId` и кладёт в `_simulation.Enqueue`. `Step(dt)`: `Advance` → `BroadcastSnapshot()` **каждый вызов**. `BroadcastSnapshot` на **каждого** клиента заново вызывает `_simulation.CaptureSnapshot()` и `MessageCodec.EncodePayload(...)`. Исключение в `transport.Send` рвёт цикл рассылки. `RemoveConnection` сам не вызывается. `Hello`/`Disconnect` игнорируются. Лимита игроков нет. |
| Клиент | `src/Core/Network/GameClient.cs` | `Send(command)` (JSON `CommandCodec`), `SendWithNextSequence(factory)` (счётчик с 0), `Latest` — последний `SimulationSnapshot`. Нет подтверждений, handshake, чата/пингов, реконнекта; `DecodePayload` не ловит `FormatException`. |
| Транспорт | `IMessageTransport.cs`, `LoopbackTransport.cs`, `NetworkMessage.cs`, `NetMessageType.cs` | `Send(NetworkMessage)` / `event MessageReceived`; payload — строка. `LoopbackTransport.CreatePair` — синхронная доставка в памяти, `Send` по закрытому соединению кидает `InvalidOperationException`. `NetMessageType { Hello, Command, Snapshot, Disconnect }`. |
| Кодеки | `MessageCodec.cs`, `CommandCodec.cs` | Newtonsoft.Json, `TypeNameHandling.None`; `NetworkMessage` с JSON-строкой payload (двойная сериализация). Явный дискриминатор `type` для 24 команд. |
| Снимок | `SimulationSnapshot.cs` | 42 поля: кинематика, док/посадка, рынок (17 `CommodityQuote` с `Name`/`Unit`), `TradeCargo`, `Cargo`, `Credits`, `Fuel`, `ChatLog` (до 50 строк), `Computer` (`Archi16Snapshot`: 12 строк экрана + `ScreenAttributes` + регистры), `Run`, `Mission`, `MissionOffers` (3 предложения с `Title`/`Summary`/`TargetPlanetName`), `Notices` (до 30 с текстами), `Reputation`, `SpeedMode`, `CascadeDrive`, `AutoNav`, `Landing`. |
| Дайджест | `SnapshotDigest.cs` | `FormatVersion = "darkspace-snapshot-v7"`, канонический JSON + SHA-256, округление double до 12 знаков. Любое новое поле/изменение сериализации `SimulationSnapshot` меняет hash. |
| Полёт | `src/Gameplay/Ship/SystemFlightView.cs` (2914 строки) | `StartLocalHost()`: берёт `worldSeed` из `GameContext`, ищет первую систему со станцией, создаёт `GameServer(worldSeed, runIndex: 0, initialMissionOfferIndex: ...)`, `LoopbackTransport.CreatePair`, `GameClient`, `_server.AddConnection(1, serverEnd)`. В `_Ready` и ~30 местах отправки команд захардкожен `PlayerId = 1`. В `_Process` и `ProcessDockedHub` фиксированный шаг 1/60 с (`MaxSimStepsPerFrame = 5`) с `_server.Step(FixedDelta)` и `CaptureLatestSnapshot()`. `_model` строится один раз. |
| Интерполяция | `FlightPresentationInterpolator.cs` + `SystemFlightView` | `IsDiscontinuity` считает разрывом любой `current.Tick != previous.Tick + 1`; `SystemFlightView` дополнительно требует `previousSnapshot.Tick == currentSnapshot.Tick - 1`. Для 20 Гц (Δtick = 3) интерполяция выключится и картинка будет «шагать». `ComputeAlpha`/`Interpolate` переиспользуемы, проверку непрерывности для сети нужно заменить. |
| Контекст/меню | `GameContext.cs`, `GameSession.cs`, `MainMenu.cs`, `project.godot` | Статическая одиночная сессия (`WorldSeed`, `SaveManager`, `PendingMissionOfferIndex`), сохранений мира нет. `MainMenu`: «Новая игра» → `StationHubView` → портал → `SystemFlightView`; «Продолжить» → полёт. Autoloads: `Ps1Overlay`, `WarpOverlay`, `AudioDirector`, `Controls`; сетевого autoload нет. |
| Структура сборки | `DarkSpace.sln`, `DarkSpace.csproj`, `src/Core/DarkSpace.Core.csproj`, `tests/*` | `DarkSpace.csproj` (Godot.NET.Sdk 4.7.2) ссылается на `DarkSpace.Core` и исключает `src/Core/**` и `tests/**`; значит новые файлы в `src/Network/**` попадают в основную сборку без правки csproj. Core — `Microsoft.NET.Sdk` net8.0 + Newtonsoft.Json 13.0.3, без Godot. Тесты ссылаются только на Core. `src/Network/{Client,Server,Shared}` — пока только README-заглушки. |
| Тесты | `tests/UnitTests`, `tests/IntegrationTests` | 780 unit + 15 integration (из них 8 в `MultiplayerLoopbackIntegrationTests`, 7 в `NetworkFoundationTests` — старый loopback/JSON). Golden: seed `0x51A7`, 660 тиков, `darkspace-snapshot-v7`, hash `a9b15dfb14e5fa1c3eea929a6ac37e9374a2b0fd60c234e8b2bed73589a1a34e` (`SimulationReplayTests`, `DigestV7Tests`). |

### 1.2. Что ломается при 2–4 игроках

| # | Проблема | Последствие | Решение в MVP |
|---|---|---|---|
| 1 | Мир — один корабль, `PlayerId` нигде не участвует, кроме чата | Нет «своих» сущностей; это одновременно и ограничение, и готовая модель «один корабль — одна судьба» | Option A: общий корабль; ростер/роли — в сетевом слое (`NetCrewState`), не в `WorldSimulation` |
| 2 | `GameServer` проверяет только `command.PlayerId == playerId` | Любой подключённый слот может летать, торговать, принимать контракты, запускать `NextRun` | Маска ролей на сервере в сетевом слое + `CommandRejected(reason)` клиенту |
| 3 | `PlayerId = 1` захардкожен в `SystemFlightView` | Второй клиент с тем же id → `AddConnection` кидает; все клиенты шлют команды от имени 1-го | `slot 0..3 ↔ PlayerId 1..4`; клиент получает `slot` в `Welcome`; в `SystemFlightView` — `LocalPlayerId` и единый `SendCommand(...)` |
| 4 | `BroadcastSnapshot` на каждого клиента вызывает `CaptureSnapshot` + JSON | 3 клиента × 60 Гц × ~4–5+ КБ JSON → ~0.8–1+ МБ/с исходящих с хоста, тройные аллокации/GC | Один `CaptureSnapshot` + один бинарный `NetSnapshot` + одна сериализация на снапшот; 20 Гц |
| 5 | Рассылка каждый тик 60 Гц | Лишний трафик, клиенту не нужны все тики | Снапшот каждый 3-й тик (20 Гц), хост-игрок читает состояние локально |
| 6 | Обрыв/ошибка `Send` рвёт `foreach` по `_connections` | Один отвалившийся клиент останавливает рассылку остальным | `RoomServer` собирает исходящие пакеты в список, ошибки `Send` → очередь на отключение, итерация без мутации |
| 7 | Нет handshake/версий/лимита игроков/лобби | Нельзя проверить совместимость сборок, занять слот, кикнуть, показать список | `Hello/Welcome/JoinReject`, `protocolVersion + contentVersion`, cap 4, лобби |
| 8 | Клиентский рендер ждёт `Tick = prev.Tick + 1` | 20 Гц снапшоты → интерполяции нет, рывки | `SnapshotTimeline`/`NetworkSnapshotInterpolator` с jitter-buffer 100–150 мс; соло-путь не меняется |
| 9 | `_model` строится один раз из `GameContext` | Смена системы/seed на сервере не отражается у клиента | Клиент строит `StarSystemModel` из `(worldSeed, galaxyIndex, systemIndex)` снимка; пересборка при смене индексов (в MVP редка/не используется UI прыжка, но обработать) |
| 10 | Чат — `ChatCommand` в `WorldSimulation`, UI его не показывает | Чат раздувает снимок и влияет на digest; истории нет | Сетевой чат — отдельные reliable-сообщения `ChatMsg` (вне ядра); `ChatCommand` остаётся легаси |
| 11 | Нет реконнекта/дисконнекта/передачи штурвала | Друг вылетел — слот занят/корабль летит с зажатой тягой | Grace-период 60 с, токен реконнекта, сброс тяги/вращения при обрыве, освобождение слота |
| 12 | Нет ENet-транспорта и сети в xUnit | Тесты только loopback | Core-тесты на виртуальном транспорте + Godot headless E2E (реальный ENet) + отдельный C# стенд (если ENet-библиотека переиспользуема) |

### 1.3. Цена текущего JSON и оценка бинарного формата

**Замер v5 (из `docs/friendslop-runs-tech.md`):** `SimulationSnapshot` payload — **3980 Б**, `NetworkMessage` целиком — **4501 Б** (тик 0, система со станцией). В v7 в снимок добавлены `Run`, `Mission`, `MissionOffers` (3 предложения с русскими заголовками и описаниями), `Notices` (до 30 текстов), `Reputation`, `CascadeDrive`, `AutoNav` — полный JSON с активным контрактом и лентой на практике больше (порядок 6–10 КБ; точный замер нужно сделать при реализации). При 60 Гц даже 4,5 КБ на клиента — это ~270 КБ/с, на трёх — ~0,8 МБ/с, плюс тройная сериализация на хосте.

**Почему бинарный `NetSnapshot` (оценка по полям, little-endian, без строк):**

| Секция | Состав | Полный, байт (оценка) | Дельта (типично), байт |
|---|---|---:|---:|
| Конверт | magic/ver/opcode/flags/slot, `seq`, `tick`, `ackSeq`, длина | 20–24 | 20–24 |
| Идентичность мира | `worldSeed`, `galaxy/system`, `runIndex`, `runSeed`, флаги | ~24 | 0–4 |
| Кинематика | pos 3×f64 (24), vel 3×f64 (24), speed f32 (4), orientation 4×f32 (16), angularVel 3×f32 (12), gForce 3×f32 (12), thrust 3×f32 (12), rotation 3×f32 (12), режимы/флаги/цель/док | ~130 | ~120–130 |
| Ресурсы | credits, fuel, mass, dV (f64), target/docked, supercruise, cargo/tradeCargo (varint-словари) | ~70 | ~20–40 |
| Рынок | 17 котировок: id неявно; stock varint (17–34) + buy/sell int32 (136) | ~170 | 0–12 (при сделке) |
| ПК «Архитектор-16» | регистры 8×2, pc, флаги, cycles, programId, jumpCharge, alarm; экран 12×32 UTF-8 = 384; атрибуты 4 бита/пиксель = 192 | ~600 | ~16–40 (экран — только при изменении) |
| Посадка | phase/body + progress/altitude/heat/site/seed/gravity | ~44 | ~24–44 |
| Смена/контракт (динамика) | runStatus, таймеры, earned/quota, счётчики, offerIndex/status/progress | ~60 | ~30–60 |
| «Каскадёр»/автонавигация | фазы, прогресс, ETA, топливо, причина (enum) | ~50 | ~30–50 |
| Репутация | фракции × int16 | ~16 | 0 |
| Экипаж (сводка) | 4 слота × (connected, roleMask, ping, ready) | ~32 | ~8–16 |
| **Итого** | | **~1,1–1,3 КБ** | **~180–350 Б** |

- **20 Гц полными снапшотами:** ~22–26 КБ/с на клиента (~0,18–0,21 Мбит/с), на 3 клиентов ~66–78 КБ/с (~0,55–0,62 Мбит/с) исходящих с хоста — комфортно для домашнего интернета, релея и RDP-хоста.
- **20 Гц дельтами:** ~3,6–7 КБ/с на клиента. Дельту можно включить в Phase 2 (после замера); кодек сразу резервирует `flags.delta`, `baseSeq`, `sectionMask`, кольцевой буфер 64–128 снапшотов.
- **Тексты не в каждом снапшоте:** доска контрактов (`MissionOffers`), активный `MissionState.Offer`, `Notices`, `ChatLog` — событийно/keyframe (см. §3.7). Клиент умеет восстановить предложения и из `(worldSeed, galaxy, system, runIndex, offerCursor)` через `MissionGenerator.GenerateOffers`, но проще и надёжнее слать тексты при изменении/в keyframe.
- **Что не входит в `NetSnapshot`:** `StationName`/`SystemName`/`FactionName`/`RankTitle`/названия товаров — вычисляются клиентом из локальной модели `StarSystemModel`/каталогов; `ChatLog` — отдельный канал.

### 1.4. Golden v7 и тесты: что можно и что нельзя

- **Нельзя трогать в рамках MVP:** `SimulationSnapshot` (состав полей и сериализацию), `SnapshotDigest.FormatVersion`/`Compute`, поведение `WorldSimulation` при тех же командах, существующие `GameServer`/`GameClient`/`IMessageTransport`/`LoopbackTransport`/`MessageCodec`/`CommandCodec` (на них завязаны 7 + 8 тестов), сид/скрипт golden-сценария.
- **Можно и нужно:** добавлять новые типы в новые файлы/папки (`src/Core/Network/Net/*`, `src/Core/Sessions/*` при необходимости, `src/Network/*`, `src/UI/Net/*`, `tests/*` — новыми файлами), новые команды протокола (не `CommandType` ядра), новые команды ввода в `src/Core/Input` (аддитивно, с тестами `InputBindingTableTests`/`PromptFormatterTests`).
- **Если всё же потребуется поле в `SimulationSnapshot`** (например, для соло-режима): только отдельным изменением — `SnapshotDigest` → `darkspace-snapshot-v8`, явный пересмотр golden, обновление `docs/simulation-replay.md`, `DigestV7Tests`/`SimulationReplayTests` (или новый `DigestV8Tests`), запись в `MEMORY.md`. Для мультиплеера это **не нужно**: ростер/роли/пинг/чат живут в `NetSnapshot`/сетевых событиях.
- **Одиночный путь в `SystemFlightView`** (`StartLocalHost` + loopback + 60 Гц + `_server.Step`) остаётся без изменений поведения: сеть включается только при активной `NetSession`, иначе исполняется прежняя ветка.

---

## 2. Рекомендуемая архитектура MVP

### 2.1. Общая схема

```text
                         ┌──────────────────────────────┐
                         │  Master (HTTP REST, /v1)     │
                         │  rooms, heartbeat, TTL,      │
                         │  room list, invite resolve   │
                         └──────────────┬───────────────┘
                        create/heartbeat│join lookup
                                        │
  Хост (listen-server)                  │                     Клиенты (1–3)
  ┌──────────────────────────────┐      │      ┌──────────────────────────────┐
  │ Godot: SystemFlightView      │      │      │ Godot: SystemFlightView      │
  │  NetSession (autoload)       │      │      │  NetSession (autoload)       │
  │  RoomServer (Core)           │      │      │  RoomClient (Core)           │
  │   └─ WorldSimulation 60 Гц   │      │      │   (без симуляции)            │
  │  Local loopback клиент (slot0)│     │      │  ENet-адаптер → snapshots    │
  └───────────────┬──────────────┘      │      └───────────────┬──────────────┘
                  │ UDP ENet (direct)   │                      │ UDP ENet
                  │  или через Relay ───┼──────────────────────┤
                  ▼                     ▼                      ▼
        ┌─────────────────────────────────────────────────────────────┐
        │ Relay (UDP/ENet, отдельный порт): комнаты, connId,          │
        │ пересылка конвертов host ↔ clients, payload не разбирает    │
        └─────────────────────────────────────────────────────────────┘
```

- **Listen-server:** один из друзей (хост) запускает игру; его процесс владеет `RoomServer` + `WorldSimulation`. Локальный игрок хоста ходит в сервер через in-process loopback (как сейчас), удалённые — через ENet. Хост ушёл — сессия окончена (host migration не делаем).
- **Мастер нужен только для лобби/комнат/списка/кода**, игровой трафик через него не идёт. Мастер может быть недоступен: тогда работает только прямой `IP:port` (LAN/проброс).
- **Релей — обязательный путь по умолчанию для интернета:** хост подключается к релею как клиент ENet (не слушает входящие порты), клиенты тоже; релей маршрутизирует конверты. Прямой `IP:port` — запасной/локальный вариант.
- **ENet-реализация:** в клиенте — встроенный `ENetMultiplayerPeer` Godot 4.7.2; на серверах (master/relay) — либо управляемая ENet-реализация из `AdHoc` (`src/AdHocServer/Net/Enet/*`, `RelayServer.cs`; переиспользовать после проверки лицензии — см. риски), либо, как страховка, relay-сцена Godot headless с тем же `ENetMultiplayerPeer` (гарантированная совместимость, ноль новых зависимостей). Протокол ENet-конверта от этого не меняется.

### 2.2. Игровая модель: сравнение вариантов

| Критерий | A. Общий корабль (рекомендуется) | B. Свой корабль у каждого | Hybrid (несколько кораблей в системе) |
|---|---|---|---|
| Ядро | Без изменений: один `WorldSimulation`, один корабль | Каждому игроку свой `WorldSimulation`/`ShipState` | Флот: `Dictionary<ShipId, ...>`, общая система/время |
| Сеть | Один авторитетный мир, один поток снапшотов | N миров/снапшотов, синхронизация рынка/станции/контрактов между ними | N кораблей в одном снапшоте, interest management |
| Golden/тесты | Не затрагиваются | Требует рефакторинга `WorldSimulation`/снимка | Крупный рефакторинг ядра |
| Геймплей | «Один корабль — одна судьба», роли, крики, как в концепте «Приход» | Каждый сам за себя, мало пересечений | Сложно объяснить, зачем в MVP |
| Срок | Неделя-полторы | Месяцы | Месяцы |

**Рекомендация: A.** В протоколе резервируем `shipId` (пока всегда 0) и адресацию по слоту; позже флот можно строить как `FleetSimulation` из независимых ship-симуляций без смены транспорта/лобби.

#### Роли и права (маска команд в `RoomServer`, не в ядре)

| Роль (бит) | Что делает | Разрешённые `CommandType` |
|---|---|---|
| `Helm` (Пилот, штурвал) | Ручной полёт, док/посадка, цель (fallback) | `Move`, `Rotate`, `SetSupercruise`, `Dock`, `DockStation`, `TakeOff`, `SetTarget`, `SetAutoNavigate`, `SetCascadeDrive` |
| `Navigator` (Штурман) | Карта/цель, автопилот/«Каскадёр», бортовой ПК | `SetTarget`, `SetAutoNavigate`, `SetCascadeDrive`, `ComputerLoad`, `ComputerRun`, `ComputerStop` |
| `Quartermaster` (Квартирмейстер) | Контракты, рынок, заправка | `AcceptMission`, `AbandonMission`, `Refuel`, `BuyCommodity`, `SellCommodity`, `BuyItem`, `SellItem` |
| `Host` (только слот 0) | Завершение/перезапуск смены | `NextRun`, `AbandonRun` (+ всё, если включён «свободный доступ») |
| Все | Чат, пинги, эмоции | `ChatMsg`, `PingMarker`, `Emote` (сетевые события, не команды ядра) |
| `Observer` | Смотреть, общаться, пинговать | — (может получить роль позже) |

- `Jump` (межгалактический, без UI в M0) и `Dock` (посадка на планету) в MVP: `Dock` — `Helm`; `Jump` — запрещён/только хост (в UI не используется).
- **Пресеты лобби:** «Экипаж» (хост — `Helm`, клиенты по кругу `Navigator`/`Quartermaster`/наблюдатель), «Свободный доступ» (все роли у всех — для первого теста и доверительной компании), «Вручную» (хост кликает роль слота; можно выдать несколько ролей одному игроку, в т.ч. двум слотам сразу `Helm` — «со-пилоты»).
- **Передача штурвала в бою/полёте:** хост меняет маску ролей слотов (reliable `CrewState` всем); старый пилот мгновенно теряет права, новый получает. Простая кнопка «Передать штурвал → [слот]» в оверлее экипажа. Если у слота была зажата тяга и роль отобрана/соединение оборвалось — сервер шлёт за него `Move(0,0,0)` + `Rotate(0,0,0)`.
- **Solo (локальный хост без сети):** у локального игрока все роли — проверки пропускают все команды, как сейчас.
- **Отказ в праве:** `CommandRejected(slot, seq, type, reason="role"|"rate"|"stale"|"not_ready")` (reliable, не чаще 1/с на слот) + клиентский тост «Это не твоя вахта»; в ленте сервера — предупреждение.

### 2.3. Станция (хаб) и сцена полёта

- **Старт из лобби:** хост выбирает мир (сид; по умолчанию случайный/из сессии) и стартовую систему — первая система галактики 0 со станцией (как `SystemFlightView.StartLocalHost`/`MainMenu`). Хаб «Новой игры» (до старта полёта) в мультиплеере не используется: сервер создаётся сразу в полёте у станции; контракт берётся уже в доке через хаб. `initialMissionOfferIndex` остаётся доступен, если хост захочет предвыбрать контракт.
- **В полёте:** все клиенты рендерят одну и ту же 3D-сцену `SystemFlightView` (общий корабль; отдельный 2.5D-разрез с колобками — post-MVP). Пилот видит полный HUD, остальные — тот же вид + свой набор панелей по роли. Ограничение клавиш по роли на клиенте (скрыть/заблокировать чужие действия с подсказкой) + серверная проверка (источник истины).
- **В доке (`DockedStation == true`):** клиент по `E` открывает **локальный** `StationHubView` поверх полёта, как в соло (`OpenDockedHub`/`ProcessDockedHub`): симуляция на хосте продолжает тикать, клиент лишь не шлёт полётные команды. Диалоги/терминал контрактов/терминал заправки/доска работают от последнего снимка; `AcceptMission`/`AbandonMission`/`Refuel` уходят на хост (`Quartermaster`; хост — всегда). Если роль не позволяет — терминал показывает «Нужна вахта квартирмейстера». `OpenDockedHub` в сетевом режиме не запускает локальный сервер и не вызывает `_server.Step`.
- **Чего нет в MVP:** других игроков на станции (аватары/колобки), синхронизации позиций в хабе, 3D-интро. Это честно указать в лобби/README.
- **Смена системы:** в текущем UI M0 прыжка в другую систему нет (`SetCurrentSystem` вызывается только при старте), но клиент обязан пересобирать `StarSystemModel` при изменении `GalaxyIndex/SystemIndex` в снимке (сброс буфера интерполяции, при необходимости `WarpOverlay` + `SceneLoaded`-синхронизация — Phase 2).

### 2.4. Тик-пейсинг, снапшоты, интерполяция

**Хост:**
1. Игровой цикл хоста (`SystemFlightView._Process`) накапливает `delta`, фиксированный шаг `dt = 1/60`, не более `MaxSimStepsPerFrame = 5` шагов за кадр, лишний backlog отбрасывается (как сейчас).
2. В начале каждого серверного тика `RoomServer.BeginTick()`: забирает входящие пакеты из очереди ENet-адаптера (адаптер только складывает байты в очередь, без мутаций мира в колбэках), декодирует команды/чат/пинги, валидирует (слот, роль, `Sequence > lastAccepted[slot]`, rate limit, конечность чисел, диапазоны), сортирует команды тика по `(PlayerId, Sequence)` и кладёт в `WorldSimulation.Enqueue`. Локальные команды хоста попадают в тот же буфер (loopback → входная очередь сервера).
3. `WorldSimulation.Advance(1/60)`.
4. Если `Tick % 3 == 0` (20 Гц): **один раз** `CaptureSnapshot()` → `NetSnapshotMapper.From(snapshot)` → `NetSnapshotCodec.EncodeFull(...)` (или дельта) → одна и та же байтовая нагрузка рассылается всем удалённым клиентам (канал `Snapshots`, `UnreliableOrdered`). Локальный клиент хоста читает снимок напрямую (loopback) без ожидания сети.
5. Чат/пинги/смена ростера/доска/уведомления уходят отдельными reliable-событиями в момент возникновения (не ждут снапшота).
6. `EndTick()`: рассылка, обработка ошибок `Send`, применения отключений (не мутируя коллекцию во время итерации).

**Клиент (удалённый):**
- Не вызывает `WorldSimulation.Advance`, не шлёт позиции/тик-подсказки как истину.
- `SnapshotTimeline` (Core, тестируется в xUnit): кольцевой буфер последних 8–16 декодированных `SimulationSnapshot` (или `NetSnapshot` + mapper), оценка серверного времени по последнему `Tick`/`SimTime` + локальному времени получения, `renderSimTime = estimatedServerTime − InterpolationDelay` (100–150 мс, 2–3 интервала 20 Гц). Выбирает `prev`/`curr`, объемлющие `renderTime`, `alpha = (renderTime − prev.SimTime)/(curr.SimTime − prev.SimTime)`.
- `FlightPresentationInterpolator.Interpolate(prev, curr, alpha)` переиспользуется для кинематики/посадки; `IsDiscontinuity` для сети **не используется** — вместо него `NetworkContinuity` (новая функция): допускает `TickDiff > 1` и `dt` до 2–4 тиков, разрывом считает смену `WorldSeed/Galaxy/System`, скачок позиции больше допуска с учётом скорости и `dt`, слишком большой поворот, дискретную смену фазы посадки/системы; при разрыве — сброс буфера и мгновенный переход (как сейчас `previous = current, alpha = 1`).
- При пустом буфере (under-run): заморозка на последнем снимке (корабль не экстраполируем, чтобы не «улететь» визуально сквозь планету); если снапшотов нет > 500 мс — индикатор «связь с хостом…», > 8–10 с — экран разрыва.
- Хост при лаге: симуляция замедляется (backlog сбрасывается), клиенты видят более редкие тики — `SnapshotTimeline` работает по серверному времени и просто ждёт следующий снапшот; никаких телепортов.
- **Предсказание:** в MVP нет. Задержка пилота = RTT + 25–50 мс ожидания снапшота + 100–150 мс буфера ≈ 150–300 мс; для медленного `EliteAligned`-полёта на первом плейтесте это приемлемо. Если пилоту будет «ватно» — отдельный `HelmPredictor` только для локального штурвала (Phase 2+), не rollback.

### 2.5. Экипаж, чат, пинги (UI MVP, 640×480, PS1-стиль)

- **Crew HUD** (`CrewOverlay`, `Control` поверх полётного HUD, не перехватывает ввод): компактный список 2–4 слотов — цветная точка, ник, бейдж роли (`ПИЛОТ`, `ШТУРМАН`, `КАЗНАЧЕЙ`, `НАБЛЮДАТЕЛЬ`), индикатор хоста, пинг (мс/цвет), «готов» в лобби. Позиция — верхняя строка слева/под трекером, чтобы не пересекать `FlightSystemsOverlay` и трекер; при 640×480 — одна строка на игрока.
- **Чат:** последние 3–4 строки в HUD (ник цветом игрока, автоскрытие через ~8 с), `Enter` (свободная клавиша в полёте) открывает ввод (контекст `Controls` → модальный, чтобы полётный ввод не «залипал»), `Enter` отправляет, `Esc` закрывает; история 100 строк; серверная валидация: trim, 1–200 символов, без управляющих символов/переводов строк, rate limit 3 сообщения / 2 с (burst 5); хост эхом рассылает всем с `slot`, `nick`, `color`. Для геймпада — действие `NetChat` (лента/заготовки реплик: «Погнали!», «Стой!», «Люк!», «Горим!» — опционально, можно в Phase 2).
- **Пинги:** `PingMarker(kind, targetRef, senderSlot, tick)` — «Цель» (текущая цель игрока: `TargetBodyIndex` или станция), «Опасно», «Сюда/Нужно»; цель — индекс тела/станции/«корабль» (не произвольные координаты). Хост валидирует индекс и rate limit (≤ 2/с, ≤ 3 активных на игрока), рассылает reliably; маркер живёт 6 с, рисуется цветом игрока в HUD/на карте, без влияния на ядро. Клавиша по умолчанию — `Y` (проверить свободу в `Controls`) или пункт палитры команд; геймпад — `D-pad ↑`/`R3` (согласовать с `BindingTable`, аддитивно).
- **Меню экипажа / передача штурвала:** пункт «Экипаж» в палитре команд (`` ` ``/View) или хоткей `F4` у хоста: список слотов, выбор роли для слота (циклически), «Передать штурвал», «Кикнуть» (только лобби/по желанию), «Свободный доступ» (вкл/выкл). Клиентам — только просмотр и чат; изменения рассылаются `CrewState`.
- **Лобби-экран** (`MultiplayerLobby` поверх/вместо меню, тот же `PsxMenuTheme`): заголовок комнаты и код (`K7M2-Q9`, кнопка «Копировать»), 4 слота (ник, цвет, роль, готов, пинг, метка хоста), переключатель пресета ролей, выбор мира/сида (host, опционально), чат лобби, кнопки «Готов», «Старт» (хост; активна, когда все готовы или хост форсит), «Выйти». Клиент видит «Ожидание хоста».
- **Меню «Сетевая игра»** в `MainMenu` (новая кнопка, порядок: Новая игра / Продолжить / **Сетевая игра** / Путеводитель / Настройки / Выход): «Создать комнату» (ник, цвет, имя комнаты, публичная/приватная, режим: Релей/Прямой, порт), «Присоединиться по коду», «Прямой IP:port», «Список серверов» (публичные комнаты с мастера), настройка адреса мастера (по умолчанию из конфига/`settings.json`, например `http://127.0.0.1:8080` для локалки, в проде — HTTPS-домен). Все сетевые запросы — асинхронные (`HttpRequest`/`HttpClient`, без `.Result`/`.Wait()`), с таймаутами и понятными ошибками.

### 2.6. Что НЕ делаем в MVP

Steam/GodotSteam/EOS/аккаунты/друзья; WebRTC/hole punching/UPnP (релей + прямой IP достаточно); rollback/lockstep/предсказание; выделенный облачный сервер/оркестрацию; host migration; несколько кораблей; 2.5D-разрез и колобков; встроенный голос (внешний Discord); синхронизацию аватаров на станции; БД/регистрацию; античит сверх базовой валидации; переписывание `GameServer`/`SimulationSnapshot`; изменение `WorldSimulation` и golden v7.

---

## 3. Протокол

### 3.1. Транспорт, каналы, QoS

| Канал ENet | Режим | Что идёт | Почему |
|---|---|---|---|
| 0 `Control` | `Reliable` (ordered) | `Hello`, `Welcome`, `JoinReject`, `CrewState`/`LobbyState`, `Command` (по одному или батчем), `ChatMsg`, `PingMarker`, `Ready`, `StartGame`, `SceneLoaded`, `SceneRelease`, `KeyframeRequest`, `Pong`, `HostAborted`, `Kick` | Должно дойти и быть упорядоченным; объём мал |
| 1 `Snapshots` | `UnreliableOrdered` | `Snapshot` (20 Гц, full/delta) | Устаревший снапшот не нужен; потери не блокируют команды |
| 2 `Bulk` | `Reliable` | `Keyframe` (полный снимок + тексты/ростер/история чата/notices для late join/ресинка) | Большой keyframe (1,5–4 КБ) не режем и не шлём по unreliable |

- Все команды игрока идут **одним надёжным упорядоченным потоком** (нельзя `Move` по unreliable, а `Dock` по reliable — иначе `Move` после `Dock` снова снимет с дока).
- ENet peer id ≠ слот игрока: слот назначает хост в `Welcome`; в конверте всегда есть `senderSlot`. Через релей — см. §3.5.
- Максимальный размер одного нашего пакета: 2048 Б для снапшота, 4096 Б для keyframe/bulk; больше — отклоняется/дробится на уровне приложения (в MVP не требуется).

### 3.2. Бинарный конверт (Core, без Godot)

Little-endian, `System.Buffers.Binary.BinaryPrimitives`, `PacketWriter`/`PacketReader` с проверкой границ (как в будущем `NetSnapshotCodec`), никаких `BinaryFormatter`.

```csharp
public enum WireOpcode : byte
{
    // C → S
    Hello = 1, Command = 2, CommandBatch = 3, ChatMsg = 4, PingMarker = 5,
    Ready = 6, KeyframeRequest = 7, SceneLoaded = 8, Leave = 9, Pong = 10,
    // S → C
    Welcome = 20, JoinReject = 21, CrewState = 22, Snapshot = 23, Keyframe = 24,
    EventMsg = 25, CommandRejected = 26, StartGame = 27, SceneRelease = 28,
    HostAborted = 29, Kick = 30, Ping = 31,
}

// 20 байт заголовка; payload — сырые байты
// magic(2)='DS' | version(1) | opcode(1) | flags(1: delta/keyframe/ackReq) |
// senderSlot(1) | payloadLen(2) | sequence(4) | serverTick(4) | ackSnapshotSeq(4)
```

- `protocolVersion = 1` (константа в Core); `contentVersion` — строка сборки (версия + опционально хеш контента/генераторов) в `Hello`/`Welcome`.
- Декодер отклоняет: неверный magic/version, длину больше лимита, неизвестный opcode, обрезанный payload, невалидный UTF-8 в строках, NaN/Inf в командах; ошибки не бросают исключения наружу (логируются, счётчик отбрасываний).

### 3.3. Handshake, лобби, слоты

1. Хост создаёт комнату (см. §3.4), получает `roomCode`/`hostToken`/`relayToken`, поднимает `RoomServer` (в лобби симуляция ещё не тикает) и ENet-соединение (relay-клиент к релею или ENet-сервер на `UDP 7777` в direct-режиме).
2. Клиент резолвит код/подключается к endpoint → после ENet `Connected` шлёт `Hello { protocolVersion, contentVersion, roomCode, nickname, colorIndex, reconnectToken? }` (payload ≤ 256 Б).
3. Хост проверяет: версии совпадают (иначе `JoinReject(incompatible_version)`), `roomCode` совпадает (в direct-режиме; в relay — релей уже проверил токен), есть свободный слот (иначе `room_full`), ник/цвет валидны (`bad_nickname`/`bad_color`), фаза (`lobby` или `ingame`, если late-join разрешён; `run_finished`), rate limit попыток; если `reconnectToken` валиден и слот в grace-периоде — возвращает слот.
4. Назначает `slot = 1..3` (свободный минимальный; slot 0 — хост), `playerId = slot + 1`, генерирует `reconnectToken` (16 случайных байт crypto-RNG, base64url), шлёт `Welcome { slot, playerId, reconnectToken, worldSeed, galaxyIndex, systemIndex, runIndex, hostNick, roomCode, roster, yourRoleMask, serverTick, snapshotSeq }` + `Keyframe` (если игра уже активна; в лобби — `CrewState`).
5. Всем остальным — `CrewState` (ростер: slot, nickname, color, roleMask, ready, connected, pingMs, isHost; пресет/свободный доступ). Изменения ролей/готовности/подключений — тем же `CrewState`.
6. `Ready` (клиент→хост), `StartGame { worldSeed, galaxyIndex, systemIndex, runIndex, pendingMissionOfferIndex? , startToken }` (хост→всем reliable). Клиенты переходят на `SystemFlightView` через `WarpOverlay` (в headless — без анимации), по готовности шлют `SceneLoaded(startToken)`; хост ждёт всех (таймаут 5–8 с) → `SceneRelease(startToken)` и запускает тики; опоздавшие догоняют по `Keyframe`.
7. `Leave`/disconnect → `CrewState` остальным; в лобби слот свободен сразу, в игре — grace 60 с.

### 3.4. Мастер-сервер: REST API (JSON, `/v1`)

Один консольный проект `DarkSpace.Servers` (net8.0; режимы `--master`, `--relay`, `--all`; Kestrel для HTTP; порт HTTP по умолчанию `8080`, в проде — за TLS-прокси `https://…`). Состояние — in-memory (`ConcurrentDictionary<string, RoomRecord>`), TTL 30 с, heartbeat каждые 5–10 с; опционально периодический дамп в JSON-файл.

| Метод | Путь | Назначение | Тело/ответ (сокращённо) |
|---|---|---|---|
| `POST` | `/v1/rooms` | Создать комнату | Запрос: `{ name, hostNick, protocolVersion, contentVersion, region, maxPlayers (2..4), visibility: "public"\|"private", transport: "relay"\|"direct"\|"auto", directPort? }`. Ответ `201`: `{ roomCode: "K7M2Q9", inviteCode: "K7M2-Q9", hostToken, relay?: { endpoint: "host:7787", roomToken }, directPort?, expiresInSec: 30 }`. Комната в состоянии `starting` |
| `PATCH` | `/v1/rooms/{code}` | Heartbeat/обновление (заголовок `X-Host-Token`) | `{ state: "starting"\|"lobby"\|"ingame", players, maxPlayers }` → `200`/`204`; `404` если истекла; `403` при неверном токене |
| `DELETE` | `/v1/rooms/{code}` | Закрыть комнату (`X-Host-Token`) | `204`; рассылка не нужна — клиенты узнают через релей/хост |
| `GET` | `/v1/rooms?protocol=1&region=&content=` | Список публичных комнат | `{ rooms: [ { code, name, hostNick, players, maxPlayers, state, region, transport, directEndpoint? (только public+direct) } ] }`; показываются комнаты в `lobby` (и `ingame`, если разрешён late-join) |
| `GET` | `/v1/rooms/{code}` | Резолв invite-кода → план подключения | `{ code, name, hostNick, players, maxPlayers, state, protocolVersion, contentVersion, transport, direct?: { endpoint }, relay?: { endpoint, joinToken, expiresInSec: 60 } }`; `404 room_not_found` / `410 room_closed` / `409 incompatible_version` |
| `GET` | `/healthz` | Liveness/метрики | `{ ok: true, rooms, uptimeSec, version }` |

- **Коды комнат:** 6 символов алфавита Crockford base32 без `I/L/O/U` (32 значения), отображение `XXX-XXX`; уникальность среди активных; при коллизии — regenerate. Код — секрет приватной комнаты (проверять перебор: rate limit по IP на `GET /v1/rooms/{code}` и `POST /v1/rooms`).
- **Токены:** `hostToken` — 128 бит crypto-RNG, только у хоста; `joinToken`/`roomToken` — HMAC-SHA256(secret, `roomCode|role|exp`) усечённый, проверяется релеем **офлайн** (общий секрет master/relay из конфига/ENV); TTL join-токена 60 с (клиент может перезапросить `GET /v1/rooms/{code}`), room-токен хоста — на время жизни комнаты (обновляется heartbeat'ом/перевыпуском).
- **Rate limits/валидация мастера:** имя комнаты 1–32 символа, ник 1–16, запрет управляющих символов; ≤ 4 игроков; ≤ 10 созданий/мин на IP, ≤ 120 GET/мин на IP; тело запроса ≤ 2 КБ; `429 too_many_requests`; ошибки в едином формате `{ error: { code, message } }`.
- **Регионы/масштаб:** MVP — один мастер и один релей (или мастер + список релеев в конфиге с выбором по `region`). Никаких аккаунтов/БД.

### 3.5. Релей

**Задача:** пересылать наши ENet-конверты между хостом и клиентами одной комнаты, не требуя входящих портов у игроков и не разбирая игровую нагрузку.

- **Транспорт:** UDP/ENet, по умолчанию `7787/UDP` (настраивается; не путать с прямым игровым `7777/UDP`), 3 канала, до 1024 ENet-клиентов, потокобезопасная обработка в одном event-loop (как `EnetHost.Service`).
- **Подключение:** после ENet `Connected` peer шлёт reliably `RelayHello { roomCode, role: "host"|"client", token }` (payload ≤ 128 Б). Релей проверяет HMAC-токен (роль/комната/срок), ищет/создаёт комнату (host создаёт; client — только в существующую, не более 3 клиентов), назначает `connId: ushort` в пределах комнаты (хост получает `connId = 0`). Ответ `RelayWelcome { connId, roomCode, hostPresent }` либо `RelayReject(reason)`. Неверный/просроченный токен → закрыть peer. Клиент, пришедший раньше хоста, ждёт (таймаут 10 с).
- **Маршрутизация (opaque payload):**
  - Клиент → релей: `RelayUp { channel, mode, data }` → релей → хосту: `RelayDown { fromConnId, channel, mode, data }`.
  - Хост → релей: `RelaySend { targets: [connId...] | broadcast, channel, mode, data }` → релей → каждому адресату: `RelayDown { channel, mode, data }` (личные сообщения — только адресату, broadcast — всем клиентам комнаты).
  - `RelayPeerConnected(connId)` / `RelayPeerDisconnected(connId)` → хосту (хост сам привязывает `connId` к слоту после `Hello/Welcome`; релей слоты не знает).
  - Хост отключился/закрыл комнату (`RelayClose` или ENet disconnect) → релей шлёт клиентам `RelayRoomClosed(reason)` и закрывает peer'ы. Клиент отключился → `RelayPeerDisconnected` хосту, `connId` освобождается.
  - **Подмена отправителя:** хост обязан брать `senderSlot` из привязки `connId → slot`, а не из поля конверта; релей гарантирует, что `fromConnId` — аутентифицированный peer. Клиент не может слать пакеты «от хоста» (релей не пропускает `RelayUp` от клиента хосту как host-origin).
- **Лимиты релея:** payload ≤ 4096 Б; ≤ 128 КБ/с на peer (burst 16 КБ), ≤ 512 КБ/с на комнату; ≤ 200 комнат (конфиг); idle-таймаут peer 30 с (ENet keepalive); комната без хоста закрывается через 10 с; rate limit `RelayHello` 5/с с IP; соединение без `RelayHello` за 5 с — закрыть. Релей не хранит и не логирует содержимое payload (только метрики: комнаты, пиры, байты).
- **Выбор пути (connection plan):** мастер в `POST /v1/rooms`/`GET /v1/rooms/{code}` возвращает `relay` (если хост выбрал relay/auto) и/или `direct` (если хост выбрал direct/auto и указал публичный endpoint). Клиент в MVP: если есть `relay` — идёт через релей; иначе `direct`. Прямой IP:port вводится вручную как отдельный сценарий (LAN/проброс `7777/UDP` + firewall). **Hole punching/UPnP** — не в MVP (Phase 2+: `Upnp.Discover/AddPortMapping` best-effort, затем punch через мастер/релей).
- **Страховка по реализации:** если управляемый ENet из AdHoc не подходит по лицензии/качеству — релей пишется как Godot headless-сцена (`ENetMultiplayerPeer.CreateServer(7787, ...)` + маршрутизация по `connId`), запускаемая рядом с мастером; клиентский и relay-протоколы идентичны.

### 3.6. Команды: формат, валидация, порядок, лимиты

- **Формат в MVP:** payload `Command`/`CommandBatch` = существующий JSON `CommandCodec` (1 команда ≤ ~120 Б), поверх бинарного конверта и reliable-канала. `BinaryCommandCodec` — опционально Phase 2, если профилирование покажет нагрузку (60 Гц × 1 пилот ≈ 5–7 КБ/с — не проблема для релея). В batch: `[count:u8]` + подряд `[len:u16][json bytes]`, все команды одного слота.
- **Слот/идентификатор:** клиент шлёт `command.PlayerId = slot + 1` (из `Welcome`); сервер после декодирования проверяет `command.PlayerId == slot+1` (как сейчас `GameServer`), плюс `role`-маску.
- **`Sequence`:** монотонный на слот, начиная с 0; сервер хранит `lastAccepted[slot]`, отклоняет `Sequence <= lastAccepted` (дубли/повтор/откат) — исключение: реконнект продолжает с сохранённого сервером `lastAccepted+1` (клиент узнаёт `nextSequence` в `Welcome`/`Resync`; или сервер допускает `Sequence` из нового диапазона после реконнекта — проще: в `Welcome` при reconnect отдаём `serverNextSequence`). Сохранять `Sequence` клиента при `Enqueue` (важно для `ApplyJump`).
- **Порядок:** в начале тика команды всех слотов собираются, сортируются по `(PlayerId, Sequence)` и только потом `Enqueue`; локальные команды хоста — в том же наборе.
- **Rate limits:** ≤ 90 команд/с устойчиво и burst 30 на слот (для `Move/Rotate` при непрерывном вводе 60 Гц — хватает); сверх лимита — дроп с `CommandRejected(rate)` (не чаще 1/с). `Hello`/`Chat`/`Ping`/`KeyframeRequest` — отдельные лимиты (§3.10).
- **Валидация значений:** `Move/Rotate` — `double.IsFinite` всех компонент, кламп в `[-1, 1]` (ядро ждёт доли); `quantity` ≤ разумного предела (например, 1000), `commodityId/itemId/programId/bodyIndex/offerIndex` — диапазоны каталогов/модели (частично проверит ядро, но лучше отсечь до `Enqueue`); `Chat` — не через ядро (см. §3.8); `Jump` заблокирован для клиентов в MVP, `NextRun/AbandonRun` — только слот 0.
- **Отказы ядра** (например, «рынок только на станции») приходят как обычно через `Notices` в снимке/событии; сетевые отказы — `CommandRejected`.

### 3.7. `NetSnapshot`: состав, формат, доставка

`NetSnapshot` — отдельный DTO в `src/Core/Network/Net/` (не `SimulationSnapshot`), маппер `NetSnapshotMapper`:
- **Full (keyframe):** все секции, включая тексты текущей доски (`MissionOffers`), активного `MissionState` (Offer + статус/времена/прогресс), последние ≤ 15 `Notices`, ростер (`CrewState`), историю чата (≤ 30 последних), `offerCursor`, seed/индексы. Оценка: 1,1–1,3 КБ без текстов + 1–2,5 КБ тексты ≈ **2,5–4 КБ** (помещается в один ENet-пакет; канал `Bulk`, reliable).
- **Snapshot 20 Гц (полный лёгкий, MVP):** секции §1.3 без текстов; `Notices` — только `lastNoticeId` + новые уведомления (append-only, с момента предыдущего подтверждённого); доска/миссия — только `offerCursor` + `activeOfferIndex/status/времена/прогресс`; клиентские тексты доски берёт из последнего `Keyframe`/`EventMsg(Board)` (или регенерирует `MissionGenerator.GenerateOffers(...)` — детерминирован; проверить тестом).
- **Delta (Phase 2):** `flags.delta`, `baseSeq`, `sectionMask`; сервер держит кольцо последних 64–128 снапшотов, клиент в заголовке подтверждает `ackSnapshotSeq`; если база старше кольца/не подтверждена — шлётся full/keyframe. Секции: kin (всегда), market (при сделке), computer (регистры/экран при изменении), mission/run (таймеры), landing, cascade/autonav, crew. В MVP можно стартовать с full 20 Гц (~22–26 КБ/с на клиента) и включить дельту, если захочется меньше трафика/нагрузки на релей.
- **Отображение на клиенте:** декодированный `NetSnapshot` → `SimulationSnapshot` (маппер в Core: `NetSnapshotMapper.ToSimulationSnapshot(net, model, cachedTexts)`), чтобы весь существующий слой представления (`ShipHud`, `SystemFlightView.UpdateScene/Camera/Hud`, `SystemMapOverlay`, `RunHudOverlay`, `FlightSystemsOverlay`, `MissionPanel`, `RunSummaryPanel`, `ComputerPanel`, `MarketPanel`, `LandingOverlay`) продолжал работать без переписывания. `StarSystemModel` клиент строит сам из `(worldSeed, galaxy, system)`; `SystemName/StationName/названия товаров` — из модели; `Market` — из `NetSnapshot` (stock/prices) + каталога; `Computer` — из секции; `Run` — из секции + `RunRank`/`FactionName` по id (или строки в keyframe). Маппер покрывается тестом «`ToSimulationSnapshot` из `From(CaptureSnapshot())` даёт тот же `SnapshotDigest`» — сильный контракт без изменения golden.
- **Почему это не ломает golden:** `SnapshotDigest.Compute` применяется к `SimulationSnapshot`; сеть использует свои DTO/кодек и в golden не участвует. Тест эквивалентности гоняется на `WorldSimulation` в unit-тестах.

### 3.8. Чат, пинги, события

- **`ChatMsg` (C→S→все, reliable):** `{ text }` (≤ 200 символов, UTF-8, trim, без `\r\n` и управляющих); хост проверяет rate limit, добавляет `slot/nick/color/tick`, рассылает всем (включая отправителя) как `EventMsg{Chat}`; хранит последние 30–50 в памяти для late join. В `WorldSimulation` не попадает (никакого влияния на снимок/digest).
- **`PingMarker` (C→S→все, reliable):** `{ kind: Target|Danger|Here|Need, targetKind: Body|Station|Ship, targetIndex }`; валидация индекса по текущей системе/слоту; лимит 2/с, ≤ 3 активных; TTL 6 с; клиенты рисуют цветом слота в HUD/карте.
- **`EventMsg` (S→C, reliable):** `Chat`, `Notice` (Id/Kind/Code/Text), `Board` (новые `MissionOffers`), `Mission` (смена активного контракта), `RunStarted`/`RunFinished`, `SceneRelease`, `RoleChanged`, `Kicked`. Уведомления ядра (`SimulationNotice`) сервер отслеживает по `Id` и рассылает новые как `EventMsg(Notice)`, чтобы не тащить весь список в каждом снапшоте (в keyframe — последние 15).
- **Эмоции/реплики** — Phase 2 (можно как быстрый чат-сет из фиксированного списка).

### 3.9. Реконнект, дисконнект, таймауты, выход хоста

- **Клиент:** ENet connect timeout 5 с; ожидание `Welcome` 5 с; нет снапшотов > 500 мс → индикатор «связь с хостом…» (продолжаем ack/запрос keyframe), > 8–10 с → экран «Связь потеряна» с причиной и кнопками «В меню» / «Переподключиться» (если есть токен и комната жива).
- **Хост при обрыве:** слот → `Connected=false`, `graceRemaining = 60 с` (лобби — 0, слот свободен сразу); если у слота были права `Helm`, сервер в ближайшем тике шлёт `Move(0,0,0)`/`Rotate(0,0,0)` от его `PlayerId` (гасим залипшую тягу); остальным — `CrewState`. Чат/команды от disconnected слота отклоняются. По истечении grace слот освобождается (в игре новый игрок может занять его как late-join, если включено; по умолчанию late-join в активной смене разрешён — keyframe всё умеет).
- **Реконнект:** клиент хранит `roomCode/host endpoint/relay/joinToken/reconnectToken/slot/nick` в памяти (опционально `user://net_reconnect.json`). Новый ENet-peer шлёт `Hello` с `reconnectToken`; хост сверяет токен/слот/версию, привязывает новый `connId`/peer к слоту, шлёт `Welcome` + `Keyframe` + `CrewState`; `grace` снимается. Токен одноразовый на сессию слота (ротируется при каждом Welcome); старый peer закрывается.
- **Хост ушёл/закрыл:** `RoomServer` шлёт `HostAborted(reason="host_left"|"shutdown")` reliable, закрывает комнату (`DELETE /v1/rooms/{code}`), релей шлёт `RelayRoomClosed`; клиенты показывают «Хост закрыл комнату» → в меню. **Host migration нет.**
- **Аварийный уход хоста:** клиенты видят таймаут снапшотов (~8–10 с), мастер удаляет комнату по TTL (30 с), релей закрывает комнату без хоста (10 с).
- **Пауза:** в активной смене клиенты не могут поставить паузу; хост может остановить тики (например, при возврате в меню или подвисании) — клиенты просто перестают получать снапшоты и ждут (интерполяция замирает на последнем). Отдельный `PauseState` — не в MVP.

### 3.10. Безопасность, валидация, лимиты

- Вся клиентская нагрузка — недоверенная: лимиты размеров пакетов/строк, проверка opcode/версии, отбрасывание лишних/неизвестных полей, запрет NaN/Inf, проверка индексов, лимиты частоты (команды 90/с burst 30; чат 3/2 с burst 5; пинг 2/с; `KeyframeRequest` 1/2 с; `Hello` 5/с с IP).
- Ник: trim, 1–16 символов, без управляющих/переводов строк; цвет 0..7; имя комнаты 1–32; кодировка — валидный UTF-8.
- Токены — только cryptographic RNG (`RandomNumberGenerator` Godot / `RandomNumberGenerator.Create()` .NET), не игровой `DeterministicRandom`/`System.Random`; в репозиторий секреты не коммитить (ENV/локальный конфиг вне git).
- В проде мастер — за TLS (reverse proxy), `joinToken` короткоживущий; релей проверяет HMAC офлайн; payload не логируется.
- Античит-модель: доверие к хосту и друзьям; защищаемся от случайных ошибок/шалостей (роли, лимиты), не от читеров. Клиент не может изменить мир, кроме валидированной команды.
- Логи: `Log.Info/Warning` на хосте/мастере/релее с rate-limit, без токенов и текстов чата в проде (или по debug-флагу).

---

## 4. План реализации и разбиение по модулям/субагентам

### 4.1. Карта новых/изменяемых файлов

**A. Core: протокол и сетевой DTO (без Godot) — `src/Core/Network/Net/` (новое, xUnit-тестируемое):**
- `WireProtocol.cs` — константы (`ProtocolVersion = 1`, `MaxSnapshotBytes = 2048`, `MaxBulkBytes = 4096`, `MaxPlayers = 4`, `SnapshotIntervalTicks = 3`), `WireOpcode`, `WireFlags`, `JoinRejectReason`, `CommandRejectReason`.
- `PacketWriter.cs`, `PacketReader.cs` — little-endian, bounds-checked, varint, UTF-8 строки с лимитом длины.
- `WireEnvelope.cs` + `WireEnvelopeCodec.cs` — заголовок + payload (encode/decode, лимиты).
- `NetSnapshot.cs` (DTO секций) + `NetSnapshotDiff.cs` (section mask, дельта; можно начать с full и заготовки) + `NetSnapshotCodec.cs` + `NetSnapshotMapper.cs` (из `SimulationSnapshot` и обратно, с кэшем текстов).
- `NetMessages.cs` — DTO handshake/лобби/чат/пинг/событий + `NetControlCodec.cs` (бинарный или простой JSON в бинарном конверте — решить в задаче; рекомендуется бинарный для фиксированных полей, строки UTF-8).
- `CrewRole.cs` (`[Flags]`), `CrewMember.cs`, `NetCrewState.cs`, `RolePolicy.cs` (таблица `CommandType → role flags`, `IsAllowed(slotRoleMask, command, isHost, freeForAll)`), `RateLimiter.cs` (token bucket per slot).
- `SnapshotTimeline.cs` (jitter-buffer/`renderTime`/`alpha`, `NetworkContinuity`, без Godot) — можно в `src/Core/Network/Net/` или `src/Core/Simulation/` (не менять существующие файлы).
- `RoomServer.cs` (транспорт-независимый: соединения/слоты, handshake, лобби, приём команд/чата/пингов, pacing по тикам, keyframe/ресинк, grace/reconnect, snapshot fan-out через `INetChannel`), `RoomClient.cs` (состояния, отправка, приём, ack, LastSnapshot/Timeline, события). `INetChannel` — абстракция над ENet/релеем/виртуальным транспортом в тестах.
- Легаси `GameServer/GameClient/Loopback...` — **не менять**; `RoomServer` использует `WorldSimulation` напрямую (или композицию с `GameServer`, если удобно, без изменения его поведения).

**B. Серверы — `servers/DarkSpace.Servers/` (новый .NET 8 консольный проект, не входит в Godot-сборку и в `DarkSpace.sln` можно добавить отдельно):**
- `Program.cs` (`--master`, `--relay`, `--all`, `--config`), `Config.cs`, `Logging.cs`.
- `Master/` — `RoomRegistry.cs` (TTL, heartbeat, коды, токены HMAC, rate limits), `MasterApi.cs` (minimal API endpoints `/v1/rooms...`, `/healthz`), `StaticPage.cs` (опционально простая HTML-страница списка).
- `Relay/` — `RelayServer.cs` (ENet host, `RelayHello`, комнаты, `connId`, маршрутизация, лимиты, закрытие без хоста), `Enet/` (адаптер к управляемой ENet из AdHoc после проверки лицензии; либо вызов Godot headless relay).
- `servers/README.md`, `servers/master.example.json`, `tools/servers/run-local.cmd` (или `.ps1`), пример `Dockerfile`/systemd unit (опционально).
- Порты по умолчанию: мастер HTTP `8080`, релей UDP `7787`, прямой хост UDP `7777`, LAN-discovery UDP `7778` (опционально позже).

**C. Игровой сетевой слой — Godot-сборка (`src/Network/` — уже в `DarkSpace.csproj`):**
- `NetSession.cs/.tscn` — **autoload** (после `Controls`): режим (`Offline`/`Host`/`Client`), `LocalSlot`, `LocalPlayerId`, `RoomServer?`, `RoomClient?`, `MasterClient`, `ConnectionPlan`, `CrewState`, `LobbyState`, `Phase` (`Idle/InLobby/Starting/InGame/Disconnected`), события для UI, очистка при выходе в меню. Хранит `worldSeed`, `galaxy/system/runIndex`, `reconnectToken`.
- `Transport/GodotEnetChannel.cs` — `ENetMultiplayerPeer` (host: `CreateServer(port, 3, 3, ...)`, client: `CreateClient(addr, port, 3, ...)`), `SceneMultiplayer.SendBytes/PeerPacket`, маппинг peerId→connId/слот; неблокирующая очередь входящих; `INetChannel`.
- `Transport/RelayClientChannel.cs` — обёртка `RelayUp/RelayDown/RelaySend` поверх того же ENet-соединения с релеем; виртуальные peer'ы по `connId`.
- `Transport/VirtualChannel.cs` (если нужен для локальных тестов) — in-memory с потерями/задержкой.
- `MasterClient.cs` — async `HttpClient`/`HttpRequest` к `/v1/rooms...`, таймауты, разбор ошибок, rate-limit-баннеры; настройки адреса мастера.
- `Ui/MultiplayerMenu.cs` (панель «Сетевая игра»), `Ui/MultiplayerLobbyView.cs/.tscn` (слоты, роли, готов, чат лобби, код/копирование), `Ui/CrewOverlay.cs` (HUD экипажа + чат-лента/ввод + пинг-индикаторы + оверлей «Экипаж/передать штурвал»), `Ui/NetStatusOverlay.cs` (подключение/ожидание/разрыв/реконнект).
- `NetChat.cs`, `NetPingMarkers.cs` (хранение истории/активных маркеров, отрисовка).
- `FlightNetBridge.cs` — связка `SystemFlightView` ↔ `NetSession`: `SendCommand(IGameCommand)` (подстановка `LocalPlayerId` + `Sequence`), `BeginTick/EndTick`, `PollLatest()` → `SimulationSnapshot?`, флаг `IsRemoteClient`, `IsHost`, таймлайн, `ModelProvider` (пересборка `StarSystemModel`).

**C2. Изменения существующих Godot-файлов (минимальные, точечные):**
- `src/UI/Menus/MainMenu.cs` (+`.tscn`): кнопка «Сетевая игра», панель/сцена меню и лобби; существующие ветки «Новая игра»/«Продолжить» не меняются.
- `src/Gameplay/Ship/SystemFlightView.cs`: (1) `LocalPlayerId`/`SendCommand` вместо литерала `1` в местах отправки команд; (2) в `_Ready`: если `NetSession.IsRemoteClient/Host` — не создавать локальный `GameServer`/loopback, брать сессию из `NetSession`; иначе — текущий `StartLocalHost()` без изменений; (3) в `_Process`/`ProcessDockedHub`: вместо безусловного `_server.Step` — `_net.TickOrPump(...)` (хост: шаги сервера; клиент: пусто) и `PollLatest`; (4) выбор интерполяции: локальный хост — как сейчас (60 Гц), удалённый клиент — `SnapshotTimeline`/`FlightPresentationInterpolator` без условия `Tick == prev+1`; (5) пересборка `_model` при смене `GalaxyIndex/SystemIndex`; (6) подключение `CrewOverlay`/`NetStatusOverlay` в `SetupM0Ui`; (7) учёт роли при открытии панелей/отправке команд (или блокировка на уровне `SendCommand` + тост); (8) `OpenDockedHub` в сетевом режиме — без локального сервера, команды через `NetSession`.
  > Файл большой (2914 строк) и активный; изменения делает один агент после стабилизации контрактов `NetSession`/`FlightNetBridge`, без переформатирования.
- `src/Core/Input/InputAction.cs`, `BindingTable.cs`, `PromptFormatter.cs` (новые действия `NetChat`, `NetPing`, `NetCrew`/`NetChatSend`; аддитивно, с тестами) и `src/UI/Input/Controls.cs` при необходимости.
- `project.godot`: autoload `NetSession`.
- `src/Core/Guide/GuideContent.cs` — статья «Сетевая игра» (аддитивно; проверить `GuideCatalogTests`).
- `README.md`, `ROADMAP.md`, `MEMORY.md`, `docs/simulation-replay.md` (только если что-то меняется в golden — в MVP не меняется), `docs/README`-таблица.

**D. E2E-стенд и валидация:**
- `tests/UnitTests/Net*Tests.cs`: `WireEnvelopeCodecTests`, `PacketReaderWriterTests` (границы/переполнения/обрезка/UTF-8/NaN), `NetSnapshotCodecTests` (round-trip полного состояния; размер full ≤ 1500 Б без текстов; дельта < full; все секции; повреждённые данные), `NetSnapshotMapperTests` (эквивалентность `From/To` → тот же digest для нескольких состояний, включая активный контракт/лендинг/ПК/очереди), `RolePolicyTests` (матрица команд/ролей), `RateLimiterTests`, `SnapshotTimelineTests` (Δtick=3, пропуск снапшота, лаг, under-run, разрыв/смена системы, alpha), `RoomServerTests` (handshake/версии/полная комната/роль/sequence/дубли/лимиты/20 Гц pacing/один encode на N клиентов/grace/reconnect/late-join keyframe/хост-выход) — на `VirtualChannel`.
- `tests/IntegrationTests/NetLoopbackIntegrationTests.cs` (новый файл, старые не трогать): `RoomServer` + 3 `RoomClient` через in-memory канал с задержкой/потерями, 2–4 слота, общий корабль, роли, чат/пинг, реконнект; golden/старые 15 тестов продолжают работать.
- **Godot headless E2E** (`tools/net-e2e/` или отдельный harness, удаляется/остаётся как инструмент): запуск 3–4 процессов Godot (`--headless --path . res://...`): relay-сервер (или C# relay), хост, 2 клиента; сценарий: create → join по коду → lobby ready → start → 2–5 с полёта (хост жмёт тягу/поворот, клиенты видят движение, позиции/тики совпадают с допуском) → чат/пинг → док → контракт от клиента-Quartermaster → разрыв клиента и реконнект → выход хоста. Плюс вариант direct localhost без релея. Если управляемая ENet из AdHoc переиспользуется — можно сделать и чистый xUnit-тест на реальных UDP-сокетах localhost (relay + host + clients) без Godot.
- Ручная проверка на 2–3 машинах (LAN/интернет через релей), замер пинга/трафика/размера пакетов.

**E. Документация:** этот документ (`docs/multiplayer-design.md`), затем по факту реализации — `docs/multiplayer-implementation.md` (как запустить мастер/релей/игру, порты, настройки, известные ограничения), обновление `README.md` (раздел «Сетевая игра»), `ROADMAP.md` (P5.5 чекбоксы), `MEMORY.md` (changelog + `TODO: [TECH]`), `docs/simulation-replay.md` (пометка, что сеть не влияет на golden).

### 4.2. Порядок работ и зависимости

1. **Неделя 1 (параллельно 3–4 агента):**
   - A: `NetSnapshot`/кодек/конверт/DTO + unit-тесты (контракт заморозить в первый день, чтобы B и C не ждали).
   - B: master REST + room registry + relay (на AdHoc ENet или Godot-headless) + локальный запуск; тесты API.
   - C-подготовка: `NetSession`/UI-каркас меню/лобби на моках `MasterClient`/`RoomClient`; `GodotEnetChannel` на локальном loopback-соединении.
2. **Неделя 2:**
   - A: `RoomServer`/`RoomClient`, `RolePolicy`, `SnapshotTimeline`, тесты.
   - C: интеграция `SystemFlightView` (хост и клиент), `CrewOverlay`/чат/пинг, передача штурвала, док-хаб.
   - D: headless E2E (direct → relay), багфиксы.
3. **Финал:** ручной плейтест 2–4 человек (хост + друзья через релей), замеры, документация, коммиты по логическим частям.

### 4.3. Оценка трудозатрат (один агент, ориентир)

| Блок | Оценка | Комментарий |
|---|---|---|
| (a) Core-протокол, `NetSnapshot`, кодек, `RoomServer/Client`, тесты | 2,5–3,5 дня | Основная сложность — аккуратный бинарный кодек и тесты границ/интерполяции |
| (b) Master + relay (C# .NET 8), конфиг, локальный запуск | 2–3 дня | Зависит от пригодности ENet из AdHoc; Godot-headless relay — +1 день |
| (c) `NetSession`, ENet/relay адаптеры, меню/лобби, Crew HUD/чат/пинг, интеграция `SystemFlightView`, ввод | 5–8 дней | Самый большой и рискованный блок (UI + большой `SystemFlightView`), распараллеливается на 2 агентов |
| (d) E2E-стенд (headless 3 процесса, direct+relay) и валидация | 1,5–2,5 дня | Плюс ручной тест на реальных машинах |
| (e) Документация/README/гайд | 0,5 дня | |
| **Итого** | **~11–17 агент-дней** | При 3–4 параллельных агентах — ~1–1,5 недели календарно |

---

## 5. Тесты, golden и критерии готовности

### 5.1. Сохранность текущего

- `dotnet build DarkSpace.sln` — 0 предупреждений/ошибок.
- 780 unit + 15 integration — без изменений в существующих тестах; golden `darkspace-snapshot-v7` (`a9b15dfb…`, seed `0x51A7`, 660 тиков) совпадает; `SnapshotDigest.cs`/`SimulationSnapshot.cs`/`WorldSimulation*` не изменены.
- Headless smoke меню/полёта/станции — без ошибок; одиночная «Новая игра» → хаб → контракт → полёт работает как раньше (сеть не активна → `StartLocalHost`).

### 5.2. Новые проверки (обязательные)

- Unit: кодек конверта/пакета (все границы, обрезка, переполнение varint, неверный magic/version, лимиты размера, UTF-8, NaN/Inf); `NetSnapshotCodec` round-trip полного снимка (все секции, пустые/максимальные значения) и размер (full ≤ ~1500 Б без текстов, keyframe ≤ 4096 Б); `NetSnapshotMapper` эквивалентность digest; `RolePolicy` по каждой команде; `RateLimiter`; `SnapshotTimeline` (Δtick=3, потеря, under-run, скачок, смена системы, alpha в [0,1]); `RoomServer` (версии, слоты/лимит 4, дубли, role reject, sequence reject, чат/пинг лимиты, 20 Гц = каждый 3-й тик, один encode на N клиентов, grace/reconnect, keyframe late-join, хост-выход); `WireEnvelope` fuzz-подобные тесты на мусорных байтах (без исключений наружу).
- Integration (xUnit, виртуальный канал): 2–4 клиента, общий корабль, одинаковый `Latest.Tick/Position` у всех, роли, чат/пинг, дисконнект/реконнект, late-join.
- Master API-тесты (in-memory `WebApplicationFactory`/HttpClient): create/heartbeat/TTL/close/list/resolve, коды ошибок, rate limit, истечение join-токена.
- Relay-тесты: аутентификация по HMAC, маршрутизация host↔clients, broadcast, закрытие комнаты без хоста, лимиты/oversize, изоляция комнат (клиент комнаты A не получает комнату B).
- Godot headless E2E: host + 2 clients через реальный ENet (direct localhost и через relay): создать/войти/лобби/старт/движение/док/контракт/чат/пинг/реконнект/выход хоста; 0 `SCRIPT ERROR`/исключений.
- Ручной тест 2–4 игроков через интернет (релей): пинг/плавность/понятность UI; замер размера снапшота и трафика.

### 5.3. Чек-лист приёмки MVP

- [ ] Хост создаёт комнату, получает код; друг вводит код — попадает в лобби; публичная комната видна в списке; прямой `IP:port` работает в LAN.
- [ ] 2–4 игрока в лобби: ники, цвета, роли, готов, чат лобби; старт только хостом; все попадают в полёт у станции.
- [ ] Пилот (хост или назначенный) летает; остальные видят плавное движение (20 Гц → интерполяция), работу автопилота/«Каскадёра», док/посадку; чужие команды, не входящие в роль, отклоняются с понятным тостом.
- [ ] Quartermaster в доке открывает хаб, берёт контракт/покупает/заправляет; все видят обновление кредитов/топлива/трюма/цели/ленты.
- [ ] Чат и пинги работают у всех, отображаются с ником/цветом; сервер режет флуд/длинные сообщения.
- [ ] Передача штурвала в лобби и в полёте; при обрыве клиента тяга сбрасывается, слот в grace; реконнект возвращает в ту же смену; выход хоста корректно закрывает комнату у всех.
- [ ] Обрыв релея/мастера не вешает игру: понятные ошибки/экраны; прямой режим не зависит от мастера.
- [ ] Одиночная игра, golden v7 и все прежние тесты — без изменений; сборка 0/0.
- [ ] README/гайд: как поднять мастер+релей, как создать/войти, порты, ограничения.

---

## 6. Риски и что НЕ делать

### 6.1. Топ-рисков

| Риск | Вероятность/влияние | Митигация |
|---|---|---|
| **Лицензия/качество ENet-кода из AdHoc** (в `refs/aemu_postoffice` — GPLv3, брать только идеи; `refs/enet` — MIT). Нельзя тащить GPL-код в проект | Средняя / высокая | Проверить происхождение `AdHocServer/Net/Enet`; если не MIT-совместимо — relay на Godot headless (`ENetMultiplayerPeer`) или upstream ENet (MIT) с сохранением copyright. Не копировать код без проверки |
| **Интеграция с `SystemFlightView`** (2914 строк, ~30 мест с `PlayerId = 1`, активные правки других агентов, `IsDiscontinuity`/`Tick+1`) | Высокая / высокая | Заморозить контракт `FlightNetBridge`/`NetSession`; один агент-интегратор; механические замены `1 → LocalPlayerId` + `SendCommand`; отдельный `SnapshotTimeline`; соло-ветка не меняется; начинать с малого (хост-режим + 1 клиент) |
| **Плавность у клиентов при 20 Гц и 150–300 мс задержки пилота** | Средняя / среднее | Jitter-buffer 100–150 мс, тесты `SnapshotTimeline`; на плейтесте замерить; при необходимости 30 Гц или `HelmPredictor` (Phase 2), не раньше |
| **ENet-совместимость Godot ↔ relay** (каналы/режимы/MTU, peer id vs slot) | Средняя / высокая | Не использовать peer id как идентичность; свой конверт и `connId`; ранний E2E direct + relay на localhost; relay не разбирает payload |
| **Хостинг мастера/релея** (где живёт, доступность, TLS, UDP-порт, трафик, DDoS) | Средняя / высокая | Один небольшой VPS (или машина владельца с проброшенным UDP 7787/HTTP 8080); `--all` одним процессом; systemd/Docker; лимиты; healthz; fallback direct IP; релей не хранит данные |
| **NAT/интернет у друзей** (CGNAT, симметричный NAT, блокировка UDP) | Средняя / среднее | Релей по умолчанию; если релей недоступен/заблокирован — ошибка с инструкцией; TCP-фолбэк (WebSocket) — не в MVP, если понадобится — отдельно |
| **Расхождение контента/версий** (разные сборки → разные генераторы/названия) | Средняя / среднее | `protocolVersion` + `contentVersion` в handshake, жёсткий отказ с понятным сообщением; в README — «одинаковая сборка» |
| **Раздувание/поломка golden или соло-режима** | Низкая / высокая | Не трогать `SimulationSnapshot`/`WorldSimulation`; тест эквивалентности `NetSnapshotMapper`; CI-прогон golden; ревью каждого изменения в `SystemFlightView` |
| **Сложность ролей / скучно на «непилотских» ролях** (Navigator/Quartermaster без действий в полёте) | Средняя / среднее | В MVP есть реальные действия: карта/цель/автопилот/«Каскадёр»/ПК, контракты/рынок/заправка; «свободный доступ» по умолчанию для первого теста; роли — настраиваемые; расширение (инженер/энергия) — после подключения `PowerBudget` к ядру |
| **Merge-конфликты в `MainMenu`/`Controls`/`GuideContent`/`project.godot`** | Средняя / среднее | Минимальные точечные правки; новые файлы в `src/Network`/`src/UI/Net`; координация с другими агентами; `project.godot` — одна строка autoload |
| **Геймпад для новых действий** (чат/пинг/экипаж) | Низкая / низкое | Аддитивные действия в `BindingTable` + тесты; чат-ввод с клавиатуры/опционально; пинг — D-pad/R3; проверить матрицу контекстов `Controls` |

### 6.2. Чего не делать

- Не добавлять поля в `SimulationSnapshot`/`WorldSimulation` ради сети; не менять golden/`SnapshotDigest` в рамках MVP.
- Не переписывать `GameServer`/`GameClient`/`LoopbackTransport`/`CommandCodec`: они нужны соло-игре и существующим тестам; новый сетевой слой — рядом.
- Не запускать симуляцию/физику на клиентах, не делать lockstep/rollback/полный клиентский `WorldSimulation`.
- Не тащить Steam/EOS/WebRTC/аккаунты/БД/голос в MVP; не делать выделенный облачный сервер и host migration.
- Не делать несколько кораблей/флот/2.5D-разрез/колобков/синхронизацию аватаров на станции до подтверждённой петли «общий корабль + друзья по коду».
- Не хардкодить IP/секреты/токены в коде/репозитории; не использовать `System.Random`/игровой PRNG для токенов; не логировать токены и содержимое чата в проде.
- Не использовать `@rpc`/`MultiplayerSpawner`/`MultiplayerSynchronizer` (мир не из узлов Godot, авторитет в Core, нужны headless и смена сцен).
- Не отправлять `Move/Rotate` по unreliable-каналу вместе с reliable `Dock` (гонка «отстыковал после дока»).

---

## 7. Открытые вопросы к владельцу

1. **Модель игры в MVP:** подтверждаем «один общий корабль + роли» (Option A) или для первого теста сразу «все команды всем»? Предлагается: пресет «Экипаж» по умолчанию + тумблер «Свободный доступ» для доверительного теста.
2. **Роли:** устраивает ли матрица `Пилот / Штурман / Квартирмейстер (+ наблюдатель)`? Нужен ли отдельный «Инженер» в MVP, если в ядре ещё нет команд энергии/тепла (тогда — только как косметический бейдж/наблюдатель, без рычагов)?
3. **Станция:** достаточно ли локального 3D-хаба у каждого клиента без отображения других игроков (рекомендуется), или нужно видеть колобков/других игроков на станции уже в MVP (это отдельная большая задача)?
4. **Чат:** отдельный сетевой канал (рекомендуется; не раздувает снимок) или через существующий `ChatCommand`/`ChatLog` ядра (проще, но тексты в snapshot)?
5. **Хостинг мастера и релея:** где запускаем (VPS владельца / машина одного из друзей / локально для LAN)? Домен и TLS для мастера? Кто обновляет/следит? Нужен ли публичный список комнат или только приватные по коду (список можно скрыть конфигом)?
6. **Прямой режим/UPnP/LAN:** достаточно ли «релей по умолчанию + ручной IP:port» в MVP, или нужен UPnP/LAN-discovery сразу?
7. **Реконнект/late-join:** разрешать ли вход в активную смену (рекомендуется: да, keyframe всё умеет) и 60 с grace на реконнект?
8. **«Ещё рейс»/смена:** только хост нажимает «Ещё рейс»/«Прервать смену» (рекомендуется), или разрешить квартирмейстеру?
9. **Сид мира и старт:** кто выбирает `worldSeed` (хост случайно/вручную), стартуем всегда в первой системе со станцией? Нужен ли выбор контракта до старта из лобби?
10. **Голос:** остаётся внешний Discord/Telegram (рекомендуется), или в MVP нужен встроенный (это отдельный Opus-стек и сроки)?
11. **Платформы/сборка:** все играют на одинаковой Windows-сборке (нужно для `contentVersion`)? Нужна ли Linux-сборка клиента/серверов (master/relay — кроссплатформенные .NET 8)?

---

## 8. Приложение: сводные таблицы

### 8.1. Команды → роли (MVP)

| `CommandType` | Helm | Navigator | Quartermaster | Host (slot 0) | Примечание |
|---|:---:|:---:|:---:|:---:|---|
| `Move`, `Rotate` | ✅ | — | — | — | Только пилот (или свободный доступ) |
| `SetSupercruise` | ✅ | — | — | — | |
| `Dock`, `DockStation`, `TakeOff` | ✅ | — | — | — | `Dock` — посадка на планету |
| `SetTarget` | ✅ | ✅ | — | — | Fallback пилота + карта штурмана |
| `SetAutoNavigate` | ✅ | ✅ | — | — | Автопилот к цели |
| `SetCascadeDrive` | ✅ | ✅ | — | — | «Каскадёр» |
| `ComputerLoad/Run/Stop` | — | ✅ | — | — | Бортовой ПК/заряд |
| `AcceptMission`, `AbandonMission` | — | — | ✅ | — | Только в доке (проверяет ядро) |
| `Refuel` | — | — | ✅ | — | Только в доке (проверяет ядро) |
| `BuyCommodity`, `SellCommodity`, `BuyItem`, `SellItem` | — | — | ✅ | — | Только в доке (проверяет ядро) |
| `NextRun`, `AbandonRun` | — | — | — | ✅ | Смена/итоги — только хост |
| `Jump` | — | — | — | — | Запрещён клиентам в MVP (нет UI) |
| `Chat`, `PingMarker` | ✅ | ✅ | ✅ | ✅ | Сетевые события, не ядро |

Примечание: в «Свободном доступе» (`freeForAll = true`) все слоты получают маску `Helm|Navigator|Quartermaster`, но `NextRun/AbandonRun` остаются за хостом; в одиночной игре локальный игрок имеет полный доступ.

### 8.2. Порты и конфигурация по умолчанию

| Компонент | Протокол/порт | Настройка |
|---|---|---|
| Игровой хост (direct) | UDP 7777 | `port` в лобби (1024–65535); нужен проброс/разрешение firewall |
| Клиент (direct) | UDP ephemeral → 7777 | — |
| Релей | UDP 7787 | `--relay-port`/конфиг; общий секрет HMAC с мастером; лимиты |
| Мастер | HTTP 8080 (в проде HTTPS 443 за прокси) | `--master-port`, `--public-url`, `--relay-endpoint`, TTL/лимиты |
| LAN discovery (опц., позже) | UDP 7778 broadcast | не в MVP |
| Адрес мастера в игре | `settings.json` / дефолт в `MasterClient` | например `http://127.0.0.1:8080` локально; прод URL — в README/сборке |

### 8.3. Ключевые типы/файлы (навигация)

| Слой | Типы |
|---|---|
| Core.Network (легаси, не трогать) | `GameServer`, `GameClient`, `IMessageTransport`, `LoopbackTransport`, `NetworkMessage`, `NetMessageType`, `MessageCodec`, `CommandCodec` |
| Core.Network.Net (новое) | `WireEnvelope(Codec)`, `PacketWriter/Reader`, `NetSnapshot(Codec/Mapper/Diff)`, `NetControlCodec`, `CrewRole`/`NetCrewState`/`RolePolicy`, `RateLimiter`, `SnapshotTimeline`, `INetChannel`, `RoomServer`, `RoomClient`, `NetMessages` |
| Godot `src/Network/` | `NetSession` (autoload), `MasterClient`, `Transport/GodotEnetChannel`, `Transport/RelayClientChannel`, `FlightNetBridge`, `Ui/MultiplayerMenu`, `Ui/MultiplayerLobbyView`, `Ui/CrewOverlay`, `Ui/NetStatusOverlay`, `NetChat`, `NetPingMarkers` |
| Серверы `servers/` | `DarkSpace.Servers` (`Program`, `Config`, `Master/RoomRegistry`, `Master/MasterApi`, `Relay/RelayServer`, `Relay/Enet/*`) |
| Изменяемые существующие | `MainMenu.cs/.tscn`, `SystemFlightView.cs`, `src/Core/Input/{InputAction,BindingTable,PromptFormatter}.cs`, `project.godot` (autoload), `GuideContent.cs`, README/ROADMAP/MEMORY/docs |

---

*Документ является проектной заготовкой; после реализации MVP его следует дополнить фактическими размерами пакетов/замерами трафика и ссылками на `docs/multiplayer-implementation.md`.*
