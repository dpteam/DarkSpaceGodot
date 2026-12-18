# Dark Space — дельта-репликация состояния сущностей (перенос `NetSyncStates` из DarkSpaceCpp)

**Дата:** 2026-12-18
**Статус:** проект. Кода в `src/Core` ещё нет: документ фиксирует целевую спецификацию, API и порядок
переноса. Реализация — фазы R0 → R1 → R2 (§12).
**Основа:** прототип **DarkSpaceCpp** (`NetSyncStates`, `NetStepStates`, `NetReceiver`,
`NetVersionSender` и его тесты). Исходники прототипа в этом репозитории не хранятся (`refs/`
не коммитится, см. [`references.md`](references.md)); здесь описаны **идеи, формат и инварианты**
прототипа в терминах нашего ядра, а расхождения с C++ вынесены в §15.
**Связанные документы:** [`multiplayer-core-net.md`](multiplayer-core-net.md) (транспорт, JSON-кадры,
`RoomHost`/`RoomClient`), [`multiplayer-design.md`](multiplayer-design.md) (Option A «общий корабль»),
[`simulation-replay.md`](simulation-replay.md) (тик, `SnapshotDigest`, golden), [`architecture.md`](architecture.md),
[`seamless-world-architecture.md`](seamless-world-architecture.md) (якоря, LOD, стриминг).
**Область:** только этот документ. Код, сцены, `MEMORY.md`, `README.md`, `docs/README.md` и golden
`darkspace-snapshot-v9` не меняются.

---

## 0. Решение в трёх пунктах

1. **Один авторитет — хост.** Он владеет состоянием NPC, питомцев, дверей, рынка и кооп-объектов и
   рассылает не «мир целиком», а **дельту по изменившимся сущностям** с шагом 20 Гц
   (`step = tick / 3`, тот же ритм, что у текущих снимков).
2. **Бинарный payload, завёрнутый в замороженный JSON.** Новый тип сообщения `replication`
   с base64-полем: старый транспорт, relay и мастер-сервер не меняются.
3. **Представление интерполирует, ядро не трогаем.** Репликация живёт рядом с симуляцией, но **не
   входит** в `SimulationSnapshot`; детерминизм ядра, `SnapshotDigest` и golden остаются как есть.

---

## 1. Зачем

### 1.1. Проблема сегодня

| Что есть | Как работает | Чего не хватает |
|---|---|---|
| `snapshot` (20 Гц) | хост сериализует **весь** `SimulationSnapshot` корабля в JSON и шлёт всем | снимок про корабль игрока, а не про мир; NPC/питомцы/двери/рынок в нём отсутствуют |
| `hub_presence` | позиция/поворот/анимация игрока в 3D-хабе станции | только игроки, только хаб, без NPC/дверей/объектов |
| `command` | клиент → хост интент | нет обратного канала «мир изменился» помимо полного снимка |
| Локальные системы | NPC, питомцы, ALife-станции, двери считаются у каждого по сиду | совместные действия (дверь открыл один — видят все) не синхронизируются |

JSON-снимок целиком на 20 Гц — плохой носитель для десятков мелких сущностей: он аллоцирует,
кодирует всё поле `SimulationSnapshot` и растёт линейно от числа объектов. Репликация нужна там, где
состояние **разрежено** (меняется 5–30% сущностей за шаг), а сущностей много.

### 1.2. Цели

| Цель | Проверяемый критерий |
|---|---|
| Дельта-репликация сущностей | за шаг передаются только изменившиеся сущности; неизменённые — 0 байт |
| Общая картина мира у всех игроков | дверь, открытая игроком 2, у игрока 3 открывается за ≤ 1 шаг + RTT |
| Кооп-объекты (рынок, ящики, консоли, питомцы) | один авторитетный экземпляр на хосте, у клиентов — зеркало |
| Бюджет LowSpec | ≤ 20 КБ/с на клиента до base64, ≤ 0.5 мс на кодирование пакета |
| Ноль влияния на детерминизм ядра | `darkspace-snapshot-v9` (`7dcd9848…`) не меняется, golden зелёный |

### 1.3. Не-цели (в этом документе)

- Не заменяем и не переписываем `snapshot` корабля: он остаётся источником истины по полёту.
- Не делаем клиентский авторитет, P2P-меши и «догоняющую» физику — модель Option A не меняется.
- Не репликуем **спавн**: какие NPC/питомцы существуют, определяется сидом мира и системами
  (`DeterministicRandom`, `SeedHelper`), сеть передаёт только **изменения** уже известных сущностей.
- Не добавляем UDP/ENet-канал: транспорт остаётся TCP + JSON-кадр (§11).

---

## 2. Место в архитектуре

```
тик симуляции 60 Гц (NetDefaults.TickSeconds = 1/60, WorldSimulation)
        │
        ├── snapshot (каждый 3-й тик, 20 Гц) ── корабль игрока, как сейчас
        │
        └── шаг репликации = tick / 3 (20 Гц)
                 │  NetSyncStates: что изменилось у сущностей
                 │  NetStepStates: кольцо шагов для дельт от базы клиента
                 ▼
            ReplicationCodec → бинарный пакет → base64 → JSON {"type":"replication"}
                 ▼
            relay (прозрачно) → клиент → NetReceiver → зеркало сущностей
                 ▼
            ReplicationInterpolator (20 Гц → кадры) → представление (Godot-узлы, HUD)
```

| Слой | Где живёт | Зависимость от Godot | Ответственность |
|---|---|---|---|
| Ядро симуляции | `src/Core/Simulation`, `src/Core/ALife`, `src/Core/Pets` | нет | авторитетное состояние сущностей |
| Репликация (новое) | `src/Core/Network/Replication/**` | нет | дельта, пакет, digest, шаги, применение |
| Транспорт | `src/Core/Network/Net/**` | нет | JSON-кадры, relay, `RoomHost`/`RoomClient` |
| Представление | `src/Gameplay/**`, `src/UI/**` | да | интерполяция, узлы, LOD, HUD |

Правило: репликация — **чистый C#** в `src/Core`, тестируется без движка. Никаких `Node`,
`Vector3` Godot, `System.Random`, `DateTime.Now`, `Guid`, `GetHashCode()`.

---

## 3. Компоненты прототипа и их аналоги

| Прототип (C++) | Ответственность | C# (план) | Файл |
|---|---|---|---|
| `NetSyncStates` | авторитетный набор сущностей + отслеживание «грязных» полей | `NetSyncStates` | `src/Core/Network/Replication/NetSyncStates.cs` |
| `NetStepStates` | кольцевой буфер шагов: состояние на шаг N для дельт от базы | `NetStepStates` | `.../NetStepStates.cs` |
| `NetReceiver` | приём, валидация, применение дельты, запрос resync | `NetReceiver` | `.../NetReceiver.cs` |
| `NetVersionSender` | версия формата/схемы/контента, совместимость сторон | `NetVersionSender` | `.../NetVersionSender.cs` |
| (кодек пакета) | раскладка байт, VLQ, digest | `ReplicationCodec`, `ReplicationDigest` | `.../ReplicationCodec.cs`, `.../ReplicationDigest.cs` |
| (интерполяция на клиенте, было в движке) | пара шагов + alpha, углы, экстраполяция | `ReplicationInterpolator` | `.../ReplicationInterpolator.cs` |
| (правило «кого репликуем», было размазано) | интерес/радиус/LOD/фильтр видов | `ReplicationInterestPolicy` | `.../ReplicationInterestPolicy.cs` |
| (телеметрия, была `printf`) | счётчики пакетов/байт/resync | `ReplicationStats` | `.../ReplicationStats.cs` |

Общее пространство имён: **`DarkSpace.Core.Network.Replication`**. JSON-DTO сообщения — в уже
существующем `DarkSpace.Core.Network.Net` рядом с остальными `*Message` (§11).

---

## 4. Модель сущностей и полей

### 4.1. Виды сущностей

| `ReplicationEntityKind` | Значение | Источник состояния | Что репликуем |
|---|---:|---|---|
| `Npc` | 1 | `src/Core/Npc/**`, `src/Core/ALife/**` | позиция/поворот/анимация, режим, HP, цель, «спит» |
| `Pet` | 2 | `src/Core/Pets/PetState` | позиция/скорость, режим `PetAiMode`, HP, кулдауны, голод/усталость |
| `Door` | 3 | станции, корабельные интерьеры, поселения | состояние (закрыто/открыто/заблокировано), прогресс, владелец |
| `Market` | 4 | `StationSnapshot` (17 товаров QQ23) | запас/цены/модификаторы по товарам, ревизия |
| `CoopObject` | 5 | ящики, консоли, терминалы, аркадные/бытовые объекты | состояние, заряды/слоты, владелец, прогресс |

`kind` — байт в заголовке пакета (пакет всегда одного вида) **и** бит 0 в маске полей (для проверки
согласованности: значение в записи обязано совпадать с заголовком, иначе пакет отвергается).

### 4.2. Идентификаторы

| Поле | Формат на проводе | Правило |
|---|---|---|
| `EntityId` | 8 байт little-endian в full; для delta — VLQ-дельта от предыдущего id | строго возрастающая сортировка в пакете; `0` запрещён |
| `AnchorId` | VLQ (до 10 байт) | `WorldAnchorId.Value`; `0` = «нет якоря / системный корень» |

`EntityId` — детерминированный 64-битный ключ, **не** `Guid`. Для сущностей, чей ключ задаётся
строкой (например, `npc:station:0:crew:17`), используется `WorldAnchorId.FromStableKey`
(FNV-1a 64 + финализатор SplitMix64) — тот же приём, что уже принят в `src/Core/Seamless/WorldAnchorId.cs`.

### 4.3. Канонические поля

Маска — **2 байта (16 бит)**, бит = `ReplicationField`. Поля в записи идут **строго по возрастанию
бита**; отсутствие бита = «не изменилось» (delta) или «значение по умолчанию» (full).

| Бит | Поле | Тип на проводе | Байт | Квант / диапазон | Обязательно |
|---:|---|---|---:|---|---|
| 0 | `Kind` | `byte` | 1 | 1…5 | full, спавн |
| 1 | `Flags` | `byte` | 1 | битовая маска, см. §4.5 | всегда при изменении |
| 2 | `AnchorId` | VLQ | 1…10 | `0…2^64−1` | full; delta — при смене якоря |
| 3 | `Position` | 3 × `int32` | 12 | см. §4.4 | движение |
| 4 | `Velocity` | 3 × `int16` | 6 | см. §4.4 | движение |
| 5 | `Orientation` | 3 × `int16` | 6 | `2π/65536 ≈ 9.587e-5 рад` (0.0055°), `±π` | поворот |
| 6 | `State` | `byte` + `byte` (фаза) | 2 | 0…255 каждая | дискретные режимы |
| 7 | `Hp` | `uint16` | 2 | `0.1` ед., `0…6553.5` | бой/урон |
| 8 | `OwnerPlayer` | `byte` | 1 | `0…4` | кооп-объекты, питомцы |
| 9 | `TargetEntity` | VLQ | 1…10 | `0` = нет цели | NPC/питомцы |
| 10 | `Revision` | `uint16` | 2 | счётчик изменений сущности | всегда в full |
| 11 | `MarketBlock` | VLQ-блок | 2…N | см. §4.6 | только `Market` |
| 12 | `PresetIndex` | VLQ | 1…3 | индекс в каталоге контента | спавн |
| 13 | `Anim` | `byte` | 1 | id анимации | NPC/питомцы |
| 14 | `Progress` | `byte` | 1 | 0…255 (0…1 доля) | двери, добыча |
| 15 | `Extension` | `byte` + VLQ | 2…N | номер расширения схемы | только при `schemaVersion > 1` |

Правила:

- **Порядок полей фиксирован** и одинаков на обеих сторонах; неизвестный бит при
  `schemaVersion == formatVersion` — ошибка, при большем `schemaVersion` — пропуск через `Extension`.
- Числа с плавающей точкой на проводе **отсутствуют**: только целые с явным квантом. Это убирает
  расхождения libm между Windows/Linux (та же причина, по которой `SnapshotDigest` округляет до
  12 знаков).
- `Orientation` передаётся как yaw/pitch/roll, а не кватернион: дешевле (6 байт против 8–10 у
  smallest-three), проще интерполировать по кратчайшей дуге, а `Quaternion` собирается на клиенте.

### 4.4. Квантование позиции/скорости: два режима по близости

| Режим | Когда | Позиция: квант | Диапазон int32 | Скорость: квант | Диапазон int16 |
|---|---|---:|---|---:|---|
| `LocalMeters` | интерьер корабля, хаб/станция, поселение, поверхность | `1/32 м = 0.03125 м` | `±67 108 864 м` (≈ ±67 109 км) | `0.01 м/с` | `±327.67 м/с` |
| `SystemAu` | космос: корабли NPC, дрейфующие объекты, орбитальные станции | `1e-7 AU ≈ 14.96 м` | `±214.7 AU` | `1e-7 AU/с ≈ 14.96 м/с` | `±0.00328 AU/с ≈ ±491 км/с` |

Режим определяется интересом клиента (какой якорь ближе) и живёт в
`ReplicationInterestPolicy.PositionModeFor(entity)`; он **не** передаётся по сети как поле, а
выводится из того же правила на обеих сторонах. Если требуется переключение на лету (корабль
вошёл в атмосферу), сущность помечается `Flags.PositionModeChanged`, и клиент пересчитывает
позицию от последнего известного значения якоря, а не «прыгает» (см. §6.6).

Причина такого решения: 12 байт на позицию — это уже много; `int64` на ось (24 байта) при 20 Гц и
64 сущностях даёт +15 КБ/с на клиента без выигрыша в точности, которую глаз различит на экране.

### 4.5. `Flags` (байт)

| Бит | Имя | Смысл |
|---:|---|---|
| 0 | `Alive` | сущность существует и активна |
| 1 | `Sleeping` | спит (см. `docs/npc-sleep-wake-phase1.md`), AI не тикает |
| 2 | `Docked`/`Attached` | пристыкована/прикреплена к якорю |
| 3 | `Scripted` | участвует в сценарии/контракте |
| 4 | `Highlight` | подсветка (маркер задания), чисто представление |
| 5 | `PositionModeChanged` | сменился режим квантования позиции |
| 6 | `OwnerIsLocal` | владелец — этот клиент (для предиктивного отклика UI) |
| 7 | `Removed` | сущность удалена (в дельте = tombstone) |

Удаление передаётся **tombstone-записью** (`Flags.Removed`, маска = только `Flags` + `Revision`),
а не отдельным списком: это позволяет клиенту отличить «удалено» от «не пришло в дельте».

### 4.6. `MarketBlock`

Рынок — не точка в пространстве, а таблица; поэтому запись `Market` адресуется `EntityId` станции,
`AnchorId` — её якорь, а блок содержит **только изменившиеся товары**:

| Поле | Тип | Диапазон | Примечание |
|---|---|---:|---|
| `changedCount` | `byte` | 0…17 | сколько товаров в блоке |
| на каждый товар: `commodityIndex` | `byte` | 0…16 | порядок QQ23 (`StationSnapshot.Stock`) |
| `stock` | VLQ (zigzag) | `−2^31…2^31−1` | единицы |
| `buyPrice` | VLQ (zigzag) | кредиты | `StationSnapshot.BuyPrice` |
| `sellPrice` | VLQ (zigzag) | кредиты | `StationSnapshot.SellPrice` |
| `priceModifierPermille` | VLQ | 0…4000 | `PriceModifierPermille` |
| `revision` | `uint16` | счётчик | одна ревизия на блок |

`Tools`: zigzag-кодирование обязательно для отрицательных значений (спрос/дефицит в ALife может
уходить в минус), иначе VLQ трактует большие значения как «отрицательные» и раздувает пакет.

---

## 5. Формат пакета

### 5.1. Заголовок (16 байт)

| Смещение | Размер | Поле | Значение |
|---:|---:|---|---|
| 0 | 2 | `magic` | `0x44 0x53` (`"DS"`) |
| 2 | 1 | `formatVersion` | `1` (растёт только при несовместимом изменении) |
| 3 | 1 | `messageKind` | `0` full, `1` delta, `2` resync request, `3` ack, `4` occurrence-only |
| 4 | 1 | `entityKind` | `ReplicationEntityKind` (1…5) |
| 5 | 1 | `packetFlags` | бит 0 — есть блок occurrences; бит 1 — keyframe; бит 2 — запрошен ack; биты 3–7 резерв |
| 6 | 2 | `step` | `uint16` LE, шаг 20 Гц, переполняется через 65 536 (≈54.6 мин) |
| 8 | 2 | `baseStep` | `uint16` LE, база дельты; `0` для full |
| 10 | 1 | `entityCount` | 0…128 |
| 11 | 1 | `occurrenceCount` | 0…32 |
| 12 | 4 | `digest` | FNV-1a 32 (§5.6) |
| 16 | … | payload | записи сущностей + блок occurrences |

`payloadLength` в заголовке **нет** намеренно: длина уже есть в транспортном кадре
(`NetFrameCodec`, 4 байта big-endian) и в base64-строке JSON. Дублирование длины — лишний повод
для рассинхронизации.

### 5.2. VLQ (LEB128) и zigzag

| Что | Кодирование | Максимум байт | Замечание |
|---|---|---|---|
| `AnchorId`, `EntityId`-дельта, `TargetEntity`, `PresetIndex` | unsigned LEB128 | 10 | старший байт = 0 → значение 0 |
| `commodityIndex` | 1 байт (не VLQ) | 1 | фиксированный диапазон 0…16 |
| `stock`, `buyPrice`, `sellPrice` | zigzag → LEB128 | 5 | отрицательные значения допустимы |
| прочие счётчики | unsigned LEB128 | 5 | — |

Жёсткие правила декодера: значение длиннее 10 байт, обрезанный VLQ (продолжение за концом
буфера) и «неканоничная» запись (лишние `0x80` перед нулём) — `InvalidDataException`.

### 5.3. Запись сущности

**Full** (в пакете `messageKind = 0`):

```
[EntityId: 8 байт LE] [fieldMask: 2 байта LE] [значения в порядке битов]
```

**Delta** (`messageKind = 1`):

```
[EntityIdDelta: VLQ] [fieldMask: 2 байта LE] [значения в порядке битов]
```

`EntityIdDelta` — разность с **предыдущим** id в этом же пакете; для первой записи — с `0`.
Требование: `id` строго возрастают, дельта `> 0`. Нарушение — отвергаем пакет целиком (не
применяем частично), чтобы не получить «полумир».

### 5.4. Схематичный пример (значения условные, важна раскладка)

Дельта двери: `step = 512`, `baseStep = 511`, одна сущность, изменились `Flags` и `Progress`.

```
44 53          "DS"
01             formatVersion = 1
01             messageKind = delta
03             entityKind = Door
00             packetFlags = 0
00 02          step = 512 (LE)
FF 01          baseStep = 511 (LE)
01             entityCount = 1
00             occurrenceCount = 0
A7 3C 91 E2    digest (FNV-1a 32)
-- payload --
0C             EntityIdDelta = 12
02 40          fieldMask = 0x4002 → Flags (бит 1) + Progress (бит 14)
01             Flags = 0x01 (Alive)
FF             Progress = 0xFF (дверь открыта полностью)
```

> Числа в примере — **иллюстрация порядка байт**, а не golden-вектор. Эталонные векторы
> фиксируются тестами фазы R0 (§13) и дальше не меняются без `formatVersion++`.

### 5.5. Full vs delta

| Ситуация | Что отправляет хост | `baseStep` | Реакция клиента |
|---|---|---|---|
| Новый клиент после `start` | full по каждому виду | `0` | заменить зеркало целиком |
| Обычный шаг | delta от подтверждённой базы клиента | база | применить к зеркалу |
| Каждые 32 шага (1.6 с) | **keyframe** (full, `packetFlags.keyframe`) | `0` | полная замена + сброс дрейфа |
| Клиент сообщил `resync` | full | `0` | заменить и продолжить |
| Изменилось > 60% сущностей вида | full (дешевле дельты) | `0` | заменить |
| Ничего не изменилось | **пакет не отправляется** | — | — |

База клиента — последний **применённый** им шаг (он же уходит в `ack`). Хост хранит дельты в
`NetStepStates` в пределах окна (§6.2) и для каждого клиента помнит `ackedStep`.

### 5.6. Digest

| Что | Алгоритм | Где используется |
|---|---|---|
| `digest` пакета | FNV-1a 32 по байтам `[0..11]` + `[16..end]` (поле digest исключено) | первые 4 байта заголовка → быстрый отсев битых пакетов |
| `stateHash` вида | FNV-1a 64 по канонической сортировке `(EntityId, fieldMask, значения)` | диагностика рассинхрона, лог `desync` |
| Проверка «мир совпал» | сравнение `stateHash` в `ack`/диагностике | интеграционные тесты, ручной разбор |

Параметры — те же, что во всём проекте: offset `14695981039346656037`, prime
`1099511628211` (см. `SeedHelper.FromString`, `WorldAnchorId.FromStableKey`).
`GetHashCode()`, `string.GetHashCode`, `System.HashCode` — **запрещены**: рантайм-зависимы.

Digest — **не** криптография и не защита от подделки: он ловит порчу/рассинхрон, а не злоумышленника
(для этого есть только «хост авторитетен», см. §9). Ошибка digest = пакет отброшен + `resync`.

---

## 6. Шаги, буфер и интерполяция

### 6.1. Шаг репликации ≠ тик симуляции

| Понятие | Частота | Кто считает | Где |
|---|---:|---|---|
| Тик симуляции | 60 Гц | `WorldSimulation` | `long Tick` |
| Снимок корабля | 20 Гц (`Tick % 3 == 0`) | `RoomHost` | `NetDefaults.SnapshotEveryTicks` |
| Шаг репликации | 20 Гц (`step = Tick / 3`) | `NetSyncStates.Advance` | новое |
| Кадр представления | 60…144 Гц | движок | `ReplicationInterpolator` |

`step = (ushort)(Tick / 3)` — целочисленное деление, без накопления ошибки: на 60 Гц три тика дают
ровно один шаг. Отдельного таймера и «времени на стенке» нет — иначе репликация перестала бы быть
детерминированной и разъехалась бы с golden-тестами.

### 6.2. `NetStepStates` — кольцо шагов

| Параметр | Значение | Обоснование |
|---|---:|---|
| `WindowSteps` | 64 | 3.2 с при 20 Гц; переживает паузу/лаг и keyframe-интервал |
| `KeyframeEverySteps` | 32 | 1.6 с: восстановление после `resync` без ожидания конца окна |
| `MaxEntitiesPerKind` | 1024 | предохранитель от «утечки» сущностей |
| `AckTimeoutSteps` | 90 | 4.5 с без ack → full вместо дельты |

Хранится не «мир на шаг», а **журнал изменений**: `step → [(EntityId, mask, values)]`. Полное
состояние — в `NetSyncStates`; дельта от базы `B` до шага `N` собирается как объединение журналов
`B+1…N` с последним значением на поле (поле, изменённое дважды, уходит один раз — последним).

Это ключевая экономия прототипа: память O(изменений), а не O(сущностей × шагов).

### 6.3. Окно, переполнение `ushort` и «старая база»

| Проверка | Правило |
|---|---|
| Сравнение шагов | `int32 diff = (short)(ushort)(a - b)` — знаковая разность с учётом переполнения; «новее» = `diff > 0` |
| База в окне | `0 < diff(step, baseStep) ≤ WindowSteps` |
| База «из будущего» | `diff < 0` → пакет отвергнут (регресс шага), `resync` |
| База старше окна | full (keyframe) вместо дельты |
| Дубликат шага | игнорировать, если `stateHash` совпал; иначе `resync` |

Окно 64 выбрано так, чтобы переполнение `ushort` (65 536 шагов) не влияло на логику: все сравнения
идут через знаковую разность, а «абсолютный» шаг нужен только для логов.

### 6.4. Интерполяция

| Что | Метод | Детали |
|---|---|---|
| Позиция (LocalMeters) | линейная по каждой оси | интерполируем **до** распаковки в double: `int32` → double → lerp по alpha |
| Позиция (SystemAu) | линейная по осям AU | на дистанции > 1 AU допустима интерполяция «по прямой»: кривизна орбиты за 50 мс ничтожна |
| Скорость | линейная | нужна для экстраполяции и для HUD ( relative velocity ) |
| Углы yaw/pitch/roll | lerp по **кратчайшей дуге** | `delta = wrap(a - b, −π..π)`, затем `b + delta * alpha` |
| Кватернион | собирается из углов после интерполяции | `Quaternion.FromEuler`-эквивалент ядра, `Normalized()` |
| Дискретные поля (`State`, `Flags`, `Hp`, `MarketBlock`) | **не** интерполируются | держим последнее значение; смена состояния — ступенькой |
| `Progress` двери | lerp по байту | визуально «дверь едет», состояние меняется ступенькой |

Задержка интерполяции по умолчанию **0.12 с** — та же, что у `NetworkSnapshotTimeline`
(`DefaultInterpolationDelaySeconds`), чтобы корабль и сущности не жили в разных временах.

### 6.5. Экстраполяция

| Параметр | Значение | Обоснование |
|---|---:|---|
| `MaxExtrapolationSeconds` | 0.25 | совпадает с `NetworkSnapshotTimeline.MaxExtrapolationSeconds` |
| Модель | `pos += vel * dt` (линейная, без ускорения) | ускорение неизвестно и даёт «выстрелы» |
| Ограничение скорости | кламп по `ReplicationInterestPolicy.MaxExtrapolationSpeed` | чтобы «догон» не выглядел телепортом |
| Кому нельзя | двери, рынок, кооп-объекты | у них нет непрерывной физики |
| Остановка | пришёл новый шаг → мгновенный переход к интерполяции | без «плавного подтягивания» назад |

### 6.6. Разрывы и переключение якоря

Репликатор обязан **не** интерполировать сквозь разрыв. События-разрывы:

| Событие | Действие |
|---|---|
| `WorldSeed` / `SystemIndex` / `RunIndex` изменились | сброс буфера и зеркала, ждём full |
| `AnchorId` сущности изменился | мгновенное применение, без lerp (как телепорт) |
| `PositionModeChanged` | пересчёт локальной позиции от якоря, затем обычная интерполяция |
| `Removed` (tombstone) | удалить узел сразу, без анимации «исчезновения» |
| Пакет старше окна | `resync`, зеркало не трогаем до full |
| Возраст последнего шага > 2 с | HUD «связь с хостом…» (как сейчас для снимков) |

Логика намеренно повторяет `NetworkSnapshotTimeline.IsTeleport`/`IsNewEpoch`: одна модель разрывов
на весь сетевой слой, а не две разные.

---

## 7. События (`occurrences`)

### 7.1. Зачем отдельный канал

Часть изменений — не состояние, а **факт**: «дверь открылась», «питомец выполнил команду»,
«сделка на рынке состоялась», «NPC начал диалог». Если передавать их только как разницу полей,
клиент не сможет проиграть звук/анимацию/уведомление и не отличит «дверь уже была открыта» от
«дверь открыли сейчас».

### 7.2. Формат

Блок идёт после записей сущностей, если `packetFlags.bit0 = 1`:

```
[occurrenceCount уже в заголовке]
на каждое событие:
  [occurrenceIdDelta: VLQ]   // строго возрастает, первая = от 0
  [type: byte]               // ReplicationOccurrenceType
  [entityId: 8 байт LE]
  [paramA: VLQ][paramB: VLQ] // смысл зависит от type
```

| `ReplicationOccurrenceType` | Значение | `paramA` / `paramB` |
|---|---:|---|
| `DoorOpened` / `DoorClosed` / `DoorLocked` | 1 / 2 / 3 | `PlayerId` / `0` |
| `PetCommand` | 4 | `PetAiMode` / `TargetEntityId` (0 — нет) |
| `PetLevelUp` | 5 | `Level` / `0` |
| `NpcDialogStart` | 6 | `DialogIndex` / `PlayerId` |
| `TradeCompleted` | 7 | `CommodityIndex` / `DeltaStock` |
| `CoopObjectUsed` | 8 | `PlayerId` / `ChargesLeft` |
| `EntitySpawned` / `EntityDespawned` | 9 / 10 | `PresetIndex` / `0` |

`occurrenceId` — монотонный счётчик хоста на сессию (`uint32`), стартует с 1 при `StartGame`.
Он **не** зависит от времени, `Guid` или `GetHashCode` — только от порядка событий.

### 7.3. Гарантии и дедупликация

| Свойство | Гарантия | Почему так |
|---|---|---|
| Доставка | не более одного раза по транспорту (TCP упорядочен) | повтор возможен только после `resync` (full повторяет не события, а состояние) |
| Обработка | идемпотентна по `occurrenceId` | кольцо дедупликации 256 id на вид сущности |
| Порядок | по возрастанию `occurrenceId` | нарушение → пакет отвергнут |
| Потеря события | не «догоняется» | состояние всё равно придёт дельтой/keyframe; событие — украшение, а не истина |
| Реакция | только представление (звук/анимация/уведомление) | логику мира события не меняют |

Правило: **если событие влияет на геймплей — это не событие, а состояние**. Например, «дверь
заблокирована» — поле `State`, а не `occurrence`.

---

## 8. Forwarding и relay

### 8.1. Топология

```
        ┌────────── хост (PlayerId 1, авторитет) ──────────┐
        │ NetSyncStates + NetStepStates + кодек            │
        └───────┬───────────────────────────┬──────────────┘
                │ TCP direct (27502)        │ TCP relay (27501)
                ▼                           ▼
          клиент 2 (PlayerId 2)      relay → клиент 3 / клиент 4
```

| Правило | Детали |
|---|---|
| Единственный источник | только хост формирует `replication`; клиент **никогда** не рассылает состояние сущностей |
| Клиент → хост | существующие `command` (интенты), `replication_resync`, `ack` |
| Relay прозрачен | `relay_from_client` / `relay_to_client` переносят готовый JSON-кадр как есть, без разбора base64 |
| Мастер-сервер | не участвует в репликации (только комната/токены) |
| Пересылка между клиентами | отсутствует: кооп-объект, «принадлежащий» клиенту 2, всё равно меняется через хост |

### 8.2. Кодирование один раз

`ReplicationCodec.Encode` вызывается **один раз на уникальную пару `(kind, step, baseStep)`**:

1. Хост группирует клиентов по `ackedStep`.
2. Для каждой группы собирает одну дельту.
3. Кодирует пакет → base64 → одну JSON-строку → один кадр.
4. Рассылает готовый кадр всем клиентам группы.

При типичной картине (все клиенты подтвердили один шаг) это 1 кодирование на шаг вместо N. На
4 игроках экономия ~3× CPU на кодировании — важно для LowSpec-хоста.

### 8.3. `ack` и «подтверждённая база»

| Поле `ack` | Значение |
|---|---|
| `kind` | вид сущности |
| `step` | последний **применённый** шаг |
| `stateHash` | FNV-1a 64 зеркала после применения (диагностика) |

`ack` отправляется не на каждый шаг, а раз в 4 шага (5 Гц) и всегда после `resync`. Это снижает
трафик и не мешает дельтам: база «отстаёт» максимум на 4 шага, дельта чуть больше — но окно 64 шага
перекрывает с запасом.

### 8.4. Анти-эхо и защита от петель

| Риск | Защита |
|---|---|
| Хост применил свой же пакет | `NetReceiver` на хосте не подключён к своему же выходу; `RoomHost` пишет в `NetSyncStates`, но не читает из него |
| Клиент переслал чужой пакет | у клиента нет API рассылки состояния; `RoomClient` умеет только применять |
| Дубликат после relay-реконнекта | `step` ≤ последнего применённого и `stateHash` совпал → игнор |
| Регресс шага (старый пакет) | знаковая разность `< 0` → игнор + лог |
| «Свой» объект мигает | `OwnerIsLocal` влияет только на UI-отклик, не на авторитет |

### 8.5. Владение кооп-объектами

| Шаг | Кто | Что происходит |
|---|---|---|
| 1 | клиент 2 | шлёт `command` (например, «открыть дверь 42») |
| 2 | хост | проверяет роль/права (`RolePolicy`), меняет состояние в `NetSyncStates` |
| 3 | хост | на следующем шаге дельта `Door` + `occurrence DoorOpened` уходит всем, включая клиента 2 |
| 4 | клиент 2 | видит подтверждение (не предиктивную догадку) |

Предиктивный отклик (мгновенно открыть у себя и «откатить», если хост отказал) — **не** в R1/R2:
это отдельная задача, и при 20 Гц + LAN она не нужна. В документе зафиксировано как возможное
расширение R3.

---

## 9. Ограничения и валидация

### 9.1. Жёсткие лимиты

| Лимит | Значение | Причина |
|---|---:|---|
| `MaxEntitiesPerPacket` | 128 | 1 байт `entityCount`; больше — режем на несколько пакетов шага |
| `MaxEntitiesPerKind` | 1024 | предохранитель памяти и интереса |
| `MaxPacketBytes` | 8 192 | бюджет LowSpec; при превышении — разбиение по `EntityId` |
| `MaxOccurrencesPerPacket` | 32 | 1 байт счётчика, события редкие |
| `MaxOccurrenceId` | `2^32−1` | переполнение → новая сессия хоста |
| `MaxVlqBytes` | 10 | `ulong` |
| `StepWindow` | 64 | §6.2 |
| `KeyframeEverySteps` | 32 | §6.2 |
| `DedupRing` | 256 | §7.3 |
| `MaxExtrapolationSeconds` | 0.25 | §6.5 |
| `MaxBase64Bytes` | 262 144 | 8 КиБ × 4/3 × запас; дальше — ошибка формата |

### 9.2. Таблица отказов

| Условие | Код | Реакция |
|---|---|---|
| `magic` не `"DS"` | `bad_magic` | пакет отброшен, счётчик `Corrupt`++ |
| `formatVersion > schemaVersion` | `unsupported_format` | репликация выключена, fallback на `snapshot` |
| `entityKind` вне 1…5 | `bad_kind` | отброшен |
| `entityCount > 128` / `occurrenceCount > 32` | `too_many` | отброшен |
| `digest` не совпал | `digest_mismatch` | отброшен + `resync` |
| id не возрастает / дельта 0 | `order_violation` | отброшен + `resync` |
| бит маски вне схемы при `formatVersion == 1` | `unknown_field` | отброшен |
| VLQ длиннее 10 байт / обрезан | `malformed` | отброшен + `resync` |
| `payload` длиннее `MaxPacketBytes` | `too_large` | отброшен + `resync` |
| `baseStep` вне окна | `stale_base` | `resync`, зеркало не трогаем |
| «будущий» шаг | `future_step` | отброшен, лог `desync` |
| `stateHash` в `ack` не сошёлся | `desync` | `resync` + диагностика |

Принцип: **частичного применения нет**. Пакет либо применяется целиком, либо отбрасывается
(зеркало остаётся на предыдущем шаге). Это дороже по CPU на валидацию и сильно дешевле по багам.

### 9.3. Бюджеты (LowSpec, 4 игрока, 20 Гц)

| Метрика | Бюджет | Как проверяем |
|---|---:|---|
| Пакет на шаг (64 сущности, 40% изменений) | ≤ 700 байт | unit-тест на фикстуре |
| Трафик на клиента | ≤ 20 КБ/с до base64, ≤ 27 КБ/с в JSON | `ReplicationStats.BytesPerSecond` |
| Аплинк хоста (3 клиента) | ≤ 60 КБ/с | `ReplicationStats` |
| Кодирование пакета | ≤ 0.5 мс | бенчмарк-тест с допуском |
| Применение на клиенте | ≤ 0.3 мс | там же |
| Аллокации на шаг | 0 в горячем пути (переиспользуемые буферы) | `GC.GetAllocatedBytesForCurrentThread` в тесте |
| Дополнительный CPU хоста | ≤ 1% одного ядра | smoke-профиль |

---

## 10. Планируемое C# API

```csharp
namespace DarkSpace.Core.Network.Replication;

/// <summary>Вид реплицируемой сущности (значение уходит в заголовок пакета).</summary>
public enum ReplicationEntityKind : byte
{
    Npc = 1,
    Pet = 2,
    Door = 3,
    Market = 4,
    CoopObject = 5,
}

/// <summary>Битовая маска полей записи; порядок битов — часть wire-контракта.</summary>
[Flags]
public enum ReplicationField : ushort
{
    None = 0,
    Kind = 1 << 0,
    Flags = 1 << 1,
    AnchorId = 1 << 2,
    Position = 1 << 3,
    Velocity = 1 << 4,
    Orientation = 1 << 5,
    State = 1 << 6,
    Hp = 1 << 7,
    OwnerPlayer = 1 << 8,
    TargetEntity = 1 << 9,
    Revision = 1 << 10,
    MarketBlock = 1 << 11,
    PresetIndex = 1 << 12,
    Anim = 1 << 13,
    Progress = 1 << 14,
    Extension = 1 << 15,
}

/// <summary>Режим квантования координат (выводится из интереса, по сети не идёт).</summary>
public enum ReplicationPositionMode : byte
{
    LocalMeters = 0,
    SystemAu = 1,
}
```

```csharp
/// <summary>Авторитетное состояние сущностей на хосте с отслеживанием изменений.</summary>
public sealed class NetSyncStates
{
    public const int MaxEntitiesPerKind = 1024;

    /// <summary>Фиксирует шаг репликации и сбрасывает накопленные «грязные» поля.</summary>
    public void Advance(ushort step);

    /// <summary>Создаёт или обновляет сущность; помечает поля как изменённые.</summary>
    public void Upsert(ulong entityId, ReplicationEntityKind kind, in ReplicationFieldsChanged changed);

    /// <summary>Удаляет сущность, ставя tombstone для ближайшей дельты.</summary>
    public bool Remove(ulong entityId);

    /// <summary>Текущее состояние сущности (для отладки и для full-пакета).</summary>
    public EntityReplicationState? TryGet(ulong entityId);

    /// <summary>Снимок всех сущностей вида в детерминированном порядке (по EntityId).</summary>
    public int Snapshot(ReplicationEntityKind kind, Span<EntityReplicationState> destination);

    /// <summary>FNV-1a 64 канонического состояния вида — для ack/диагностики.</summary>
    public ulong StateHash(ReplicationEntityKind kind);
}
```

```csharp
/// <summary>Кольцо шагов: журнал изменений для дельт от произвольной базы в окне.</summary>
public sealed class NetStepStates
{
    public const int WindowSteps = 64;
    public const int KeyframeEverySteps = 32;

    /// <summary>Последний зафиксированный шаг.</summary>
    public ushort LatestStep { get; }

    /// <summary>Самый старый шаг, для которого ещё можно собрать дельту.</summary>
    public ushort OldestStep { get; }

    /// <summary>Добавляет изменения шага (вызывается из <see cref="NetSyncStates.Advance"/>).</summary>
    public void Push(ushort step, ReplicationEntityKind kind, ReadOnlySpan<EntityChange> changes);

    /// <summary>Проверяет, что база пригодна для дельты до <paramref name="step"/>.</summary>
    public bool IsBaseUsable(ushort baseStep, ushort step);

    /// <summary>Собирает дельту от базы (последнее значение каждого поля).</summary>
    public int CollectDelta(ReplicationEntityKind kind, ushort baseStep, ushort step, ref ReplicationBuffer buffer);

    /// <summary>Нужен ли keyframe на этом шаге.</summary>
    public bool ShouldKeyframe(ushort step);

    /// <summary>Сбрасывает историю (новый мир/смена/старт).</summary>
    public void Reset();
}
```

```csharp
/// <summary>Приём и применение пакетов на клиенте; владеет зеркалом сущностей.</summary>
public sealed class NetReceiver
{
    /// <summary>Применяет пакет целиком или отвергает его целиком.</summary>
    public ReplicationApplyResult Apply(ReadOnlySpan<byte> packet, double receivedAtSeconds);

    /// <summary>Пара состояний для интерполяции представления.</summary>
    public bool TrySample(ulong entityId, double nowSeconds, out EntityReplicationState previous,
        out EntityReplicationState current, out double alpha);

    /// <summary>Событие-факт (дверь, диалог, сделка) для представления.</summary>
    public event Action<ReplicationOccurrence>? Occurrence;

    /// <summary>Нужен ли полный resync (после отказа/потери окна).</summary>
    public bool NeedsResync { get; }

    /// <summary>Формирует запрос resync для отправки хостy.</summary>
    public ReplicationResyncRequest BuildResyncRequest(ReplicationEntityKind kind);

    /// <summary>Счётчики для HUD/диагностики.</summary>
    public ReplicationStats Stats { get; }
}
```

```csharp
/// <summary>Версия формата/схемы/контента: совместимость сторон до первого пакета.</summary>
public sealed class NetVersionSender
{
    /// <summary>Текущая версия формата пакета.</summary>
    public const int FormatVersion = 1;

    /// <summary>Версия схемы полей (растёт при добавлении полей без смены формата).</summary>
    public const int SchemaVersion = 1;

    /// <summary>Собирает hello-блок репликации для handshake.</summary>
    public ReplicationHello Build(int contentVersion, IReadOnlyList<ReplicationEntityKind> kinds);

    /// <summary>Проверяет совместимость с удалённой стороной (формат/схема/контент).</summary>
    public bool IsCompatible(ReplicationHello remote, out string reason);
}
```

```csharp
/// <summary>Кодек пакета: единственное место, где известна раскладка байт.</summary>
public static class ReplicationCodec
{
    public const int HeaderBytes = 16;
    public const int MaxEntitiesPerPacket = 128;
    public const int MaxOccurrencesPerPacket = 32;
    public const int MaxPacketBytes = 8_192;

    /// <summary>Кодирует full-пакет вида (порядок сущностей — по возрастанию id).</summary>
    public static int EncodeFull(ReplicationEntityKind kind, ushort step, ReadOnlySpan<EntityReplicationState> entities,
        ReadOnlySpan<ReplicationOccurrence> occurrences, Span<byte> destination);

    /// <summary>Кодирует дельту от базы.</summary>
    public static int EncodeDelta(ReplicationEntityKind kind, ushort step, ushort baseStep,
        ReadOnlySpan<EntityChange> changes, ReadOnlySpan<ReplicationOccurrence> occurrences, Span<byte> destination);

    /// <summary>Разбирает и валидирует пакет (digest, порядок, лимиты).</summary>
    public static bool TryDecode(ReadOnlySpan<byte> packet, out ReplicationPacketView view, out ReplicationError error);
}

/// <summary>FNV-1a: пакет (32) и состояние (64). Никаких GetHashCode/System.HashCode.</summary>
public static class ReplicationDigest
{
    public const ulong OffsetBasis = 14695981039346656037UL;
    public const ulong Prime = 1099511628211UL;

    public static uint PacketDigest(ReadOnlySpan<byte> packetWithoutDigest);
    public static ulong StateHash(ReadOnlySpan<EntityReplicationState> canonicalStates);
}
```

```csharp
/// <summary>Интерполяция/экстраполяция представления (без Godot-типов).</summary>
public sealed class ReplicationInterpolator
{
    public const double InterpolationDelaySeconds = 0.12;
    public const double MaxExtrapolationSeconds = 0.25;

    /// <summary>Позиция на момент nowSeconds (local meters или AU по режиму записи).</summary>
    public bool TryPosition(ulong entityId, double nowSeconds, out Vector3D position);

    /// <summary>Углы Эйлера с интерполяцией по кратчайшей дуге.</summary>
    public bool TryOrientation(ulong entityId, double nowSeconds, out double yaw, out double pitch, out double roll);

    /// <summary>Готовая ориентация для представления.</summary>
    public bool TryQuaternion(ulong entityId, double nowSeconds, out Quaternion orientation);
}
```

> Все публичные члены в реализации получат `/// <summary>` (правило AGENT.md §2.2). Типы
> `Vector3D`/`Quaternion` — из `DarkSpace.Core.Systems.Physics`, не из Godot.

---

## 11. Интеграция с текущим JSON-протоколом

### 11.1. Вариант A — новый тип сообщения с base64 (выбран)

```json
{"type":"replication","format":1,"kind":"door","step":512,"base":511,"payload":"<base64 пакета из §5.4>"}
```

| Поле | Тип | Обязательно | Примечание |
|---|---|---|---|
| `type` | string | да | `"replication"` — новое значение в `NetMessageTypes` |
| `format` | int | да | `1`; несовпадение → репликация выключена |
| `kind` | string | да | `npc` / `pet` / `door` / `market` / `coop` (camelCase wire-имена) |
| `step` | int | да | `0…65535` (в JSON — обычный int, не ushort) |
| `base` | int | да | `0` для full |
| `payload` | string | да | base64 стандартного алфавита с padding, UTF-8 JSON-строка |

Почему base64, а не отдельный бинарный кадр:

| Критерий | base64 в JSON | Отдельный бинарный тип кадра |
|---|---|---|
| Совместимость с relay/мастером | полная, они видят обычный JSON | требует правок relay и агента |
| Отладка (лог/`tcpdump`) | читаемо, счётчики видны | нужен декодер |
| Оверхед | +33% размера | 0% |
| Риск сломать замороженный контракт | нулевой (новый `type`) | высокий |

Оверхед 33% при бюджете 20 КБ/с даёт 27 КБ/с — приемлемо; при переходе на ENet (отдельная задача)
base64 убирается без изменения формата пакета.

### 11.2. Handshake и версия контента

| Шаг | Сообщение | Направление | Содержимое |
|---|---|---|---|
| 1 | `hello` | клиент → хост | аддитивное поле `caps: ["replication"]` (старые хосты игнорируют неизвестное поле) |
| 2 | `welcome` | хост → клиент | аддитивное поле `caps: ["replication"]` |
| 3 | `replication_hello` | обе стороны | `{format, schema, content, kinds}` |
| 4 | `replication` | хост → клиент | пакеты |
| 5 | `replication_ack` | клиент → хост | `{kind, step, hash}` |
| 6 | `replication_resync` | клиент → хост | `{kind, step}` |

`NetVersionSender` отвечает за шаги 3 и сравнение. **Контент-версия важна:** `PresetIndex`,
`Anim`, `commodityIndex` — индексы в каталогах; если у клиента другой каталог (другая сборка
контента), индексы означают другое. При расхождении `content` репликация **выключается** и
остаётся `snapshot` — лучше без NPC в коопе, чем NPC-мутанты.

### 11.3. Совместимость со старыми хостами и клиентами

| Комбинация | Поведение |
|---|---|
| новый клиент + старый хост | `caps` не пришёл в `welcome` → репликация выключена, всё как сегодня |
| старый клиент + новый хост | `caps` не пришёл в `hello` → хост не шлёт `replication` |
| новый + новый, `format`/`schema`/`content` совпали | репликация включена |
| новый + новый, версии разошлись | `replication_hello` отклонён, `error` `replication_incompatible:<reason>`, fallback |

Старый хост сейчас отвечает `error` `unexpected:<type>` на неизвестный `type` — поэтому **новые
сообщения не отправляются до подтверждения capability**. Это не «вежливость», а условие
совместимости.

### 11.4. Что происходит с `snapshot`

| Данные | Носитель после R2 |
|---|---|
| Корабль игрока, полёт, докинг, рынок **своего** дока, HUD | `snapshot` (как сейчас) |
| NPC, питомцы, двери, рынок станции как объект мира, кооп-объекты | `replication` |
| Присутствие игроков в хабе | `hub_presence` (не трогаем) |

`snapshot` **не** переводится на 1 Гц и не выпиливается: он остаётся быстрым и полным для корабля.
Дублирования нет: `snapshot.Market` — рынок текущего дока игрока, `Market`-реплика — состояние
станции в мире (может отличаться, если игрок не в доке).

---

## 12. План фаз

| Фаза | Содержание | Файлы | Критерий готовности |
|---|---|---|---|
| **R0 — core** | типы, `ReplicationCodec`, `ReplicationDigest`, `NetSyncStates`, `NetStepStates`, `NetVersionSender`, `ReplicationInterpolator`, тесты | `src/Core/Network/Replication/**`, `tests/UnitTests/Replication*Tests.cs` | сборка 0/0; ~120 unit-тестов; golden-векторы пакетов зафиксированы; golden `darkspace-snapshot-v9` не тронут |
| **R1 — bridge** | JSON-DTO `ReplicationMessage`/`Ack`/`Resync`/`Hello`, `NetReceiver`, feature-flag `NetDefaults.ReplicationEnabled = false`, интеграция в `RoomHost`/`RoomClient` | `src/Core/Network/Net/**`, `tests/IntegrationTests/NetReplication*Tests.cs` | loopback-тест: 1 хост + 3 клиента, 600 шагов, зеркала совпадают (`stateHash`), 0 resync при стабильной сети |
| **R2 — мир** | подключение источников: NPC, питомцы, двери, рынок, кооп-объекты; `ReplicationInterestPolicy` (радиус/LOD); представление через интерполятор в хабе/полёте/поверхности | `src/Core/*`, `src/Gameplay/**`, `src/UI/**` | NPC/дверь/питомец видны всем игрокам; бюджет ≤ 20 КБ/с на клиента; LowSpec-профиль без просадок; `ReplicationEnabled = true` |
| **R3 — позже** | предиктивный отклик владельца, UDP/ENet-носитель, сжатие (RLE по маскам), репликация транспорта/станций | — | отдельный документ |

Флаг включения: `NetDefaults.ReplicationEnabled` (по умолчанию `false` до R2). Это позволяет
мержить R0/R1 в `main`, не меняя поведение игры.

---

## 13. Тест-матрица

### 13.1. Unit-тесты (R0)

| Файл | Что проверяет | Ключевые кейсы |
|---|---|---|
| `ReplicationVlqTests` | LEB128/zigzag | 0, 1, 127, 128, `ulong.MaxValue`, отрицательные zigzag, обрезанный VLQ, 11-байтовое значение → ошибка |
| `ReplicationCodecTests` | раскладка байт | full одной сущности → точная длина; delta одной сущности; пустой пакет запрещён; `entityCount` 128/129 |
| `ReplicationCodecGoldenTests` | golden-векторы | 3–5 фиксированных пакетов (дверь, питомец, рынок, кооп-объект, события) → байт-в-байт; изменение схемы ломает тест осознанно |
| `ReplicationDigestTests` | FNV-1a | известные векторы (`""`, `"a"`, `"foobar"`), независимость от порядка вставки, `stateHash` двух зеркал совпадает |
| `ReplicationDeltaTests` | дельта vs full | delta-результат == full-результат после применения; повторное изменение поля уходит один раз; tombstone удаляет |
| `ReplicationStepWindowTests` | шаги | база в окне / на границе / старше; переполнение `ushort` (65 535 → 0); регресс шага; дубликат |
| `ReplicationMarketTests` | рынок | 17 товаров, только изменённые, отрицательный `stock`, ревизия, порядок `commodityIndex` |
| `ReplicationOccurrenceTests` | события | порядок id, дедуп 256, событие без изменения состояния, переполнение `uint32` |
| `ReplicationInterpolationTests` | интерполяция | alpha 0/0.5/1; кратчайшая дуга через ±π; отсутствие lerp для `State`; экстраполяция ≤ 0.25 с; разрыв якоря |
| `ReplicationRobustnessTests` | мусор на входе | фаззинг: 1 000 случайных буферов → только `false`, без исключений; битый digest; неизвестный бит; NaN-попытка через double |
| `ReplicationVersionTests` | версии | `format`/`schema`/`content` совпали/разошлись; понятные `reason` |
| `ReplicationDeterminismTests` | детерминизм | два прогона одного набора изменений → одинаковые байты и `stateHash`; ноль `DateTime.Now`/`Guid` в коде (рефлексия по сборке) |
| `ReplicationBudgetTests` | бюджеты | фикстура 64 сущностей → ≤ 700 байт; ≤ 0.5 мс на кодирование; 0 аллокаций в горячем пути |

### 13.2. Интеграционные тесты (R1)

| Файл | Сценарий | Критерий |
|---|---|---|
| `NetReplicationLoopbackTests` | 1 хост + 3 клиента через `LoopbackTransport`, 600 шагов | все `stateHash` равны; 0 resync; 0 отброшенных пакетов |
| `NetReplicationDirectTcpTests` | то же через `DirectHostListener` (TCP 27502) | то же + корректное закрытие |
| `NetReplicationRelayTests` | хост через relay (27501), 2 клиента | base64 проходит relay без изменений; счётчики байт совпадают |
| `NetReplicationLateJoinTests` | клиент входит после 300 шагов | получает keyframe, догоняет за ≤ 3 шага, дальше дельты |
| `NetReplicationResyncTests` | искусственный дроп пакета/подмена digest | клиент запрашивает resync, зеркало восстанавливается, событие не дублируется |
| `NetReplicationCompatTests` | старый клиент (без `caps`) + новый хост | `replication` не отправляется, `snapshot` работает |
| `NetReplicationMixedKindsTests` | 5 видов одновременно | лимиты на вид независимы, порядок пакетов не влияет на итог |

### 13.3. Инварианты (проверяются явно)

1. Применение full-пакета дважды подряд даёт то же зеркало (идемпотентность).
2. `stateHash` зеркала клиента == `stateHash` хоста после каждого ack (в тестах — каждый шаг).
3. Сумма дельт от базы `B` до `N` == full на шаге `N` при любом `B` в окне.
4. Ни один тест репликации не читает и не пишет `SimulationSnapshot`/`SnapshotDigest`.
5. Golden `darkspace-snapshot-v9` (`7dcd9848…`) не меняется ни в одной фазе.

---

## 14. Бесшовный мир: как это ложится

| Требование AGENT.md §3.2 | Как выполняется |
|---|---|
| Один непрерывный мир, без сцен-разделителей | репликация работает **в текущей сцене**: интерьер, хаб, поверхность, космос — одни и те же сущности с разными `AnchorId` |
| Планеты/станции — реальные объекты, а не уровни | дверь станции и питомец на поверхности — записи с якорем; переход «орбита → поверхность» не создаёт новых сущностей |
| Детерминированный стриминг, LOD, бюджеты | `ReplicationInterestPolicy` отбирает сущности по расстоянию до якоря игрока и LOD-уровню; бюджет пакета — часть LowSpec-профиля |
| Floating origin — только рендер | на проводе `AnchorId` + локальные метры/AU; floating-origin сдвиг применяется в представлении, авторитетные координаты не меняются |
| Сетевые сущности синхронизируются в этой иерархии | `AnchorId` — это `WorldAnchorId` из `src/Core/Seamless`, а не отдельная «сетевая» система координат |
| Никаких новых загрузок/шторок | новых сцен нет; репликация подключается к уже открытому миру, диагностика — в существующий HUD/лог |
| PS1 640×480 | никаких новых панелей: счётчики репликации идут в существующую диагностику, интерполяция не требует UI |

Стриминг и репликация — **разные** вещи и не дублируют друг друга: стриминг решает «что
сгенерировать и показать», репликация — «что уже изменено другими игроками». Сгенерированное по
сиду совпадает у всех, поэтому по сети идут только изменения.

---

## 15. Риски и что НЕ переносим

### 15.1. Риски

| Риск | Вероятность | Влияние | Смягчение |
|---|---|---|---|
| Рассинхрон из-за разных каталогов контента | средняя | NPC с чужим пресетом | `contentVersion` в handshake, fallback на `snapshot` |
| Дельта «дороже» полного пакета на мелких наборах | средняя | лишний трафик | эвристика «> 60% изменений → full» |
| Дублирование логики с `NetworkSnapshotTimeline` | высокая | два разных поведения интерполяции | общие константы задержки/экстраполяции, единая модель разрывов (§6.6) |
| TCP-голова очереди (head-of-line) при потере | низкая в LAN, средняя в интернете | «залипание» на 100–300 мс | keyframe 1.6 с, `resync`; переход на ENet — R3 |
| Рост числа сущностей (станция + город + питомцы) | высокая | пакеты > 8 КиБ, разбиение | интерес по якорю/LOD, лимит 1024 на вид, разбиение по `EntityId` |
| Соблазн положить сущности в `SimulationSnapshot` | средняя | смена golden v9 → v10 | явный запрет в §1.3/§13.3; ревью при касании `SnapshotDigest` |
| Ошибки в `ushort`-арифметике шагов | средняя | «вечная дельта»/регресс | тесты на переполнение + знаковая разность в одном месте |
| Утечка сущностей (tombstone потерян) | низкая | рост памяти/трафика | периодический full, `MaxEntitiesPerKind`, диагностика `Orphans` |
| LowSpec-хост не тянет кодирование | низкая | просадка тика | одна кодировка на группу клиентов, бюджеты §9.3, бенчмарк-тест |

### 15.2. Что НЕ переносим из прототипа

| В C++ | Почему не переносим | Замена |
|---|---|---|
| `char*`-буферы, ручные `memcpy`/`realloc` | небезопасно, утечки, UB | `Span<byte>`, переиспользуемые `ReplicationBuffer` |
| Собственные аллокаторы/пулы | в .NET другой GC и другой профиль | `ArrayPool<byte>` только там, где замер покажет пользу |
| `std::map`/`unordered_map` для порядка обхода | порядок итерации недетерминирован | сортировка по `EntityId` (массив + `List.Sort` с явным компаратором) |
| `float` для мировых координат | 1e-7 AU не влезает во float | `double` в ядре, `int32` с квантом на проводе |
| `timeGetTime`/QPC/`std::chrono` для шагов | недетерминизм, зависимость от ОС | `step = Tick / 3` от тика симуляции |
| UDP-фрагментация и сборка пакетов | транспорт сейчас TCP+JSON | лимит 8 КиБ, разбиение на несколько пакетов шага |
| `printf`-логирование в горячем пути | запрещено AGENT.md §4 | `ILogger` + `ReplicationStats` (только счётчики) |
| Клиентский спавн NPC из пакета | мир должен быть воспроизводим по сиду | спавн только из `SeedHelper`/`DeterministicRandom`, сеть передаёт изменения |
| Полная пересылка состояния каждый шаг | это и есть проблема, которую решаем | дельта + keyframe 1.6 с |
| Хеш от `std::hash`/`GetHashCode` | нестабилен между платформами | FNV-1a 32/64 с фиксированными константами |
| Клиентский авторитет и «доверие к пиру» | ломает Option A и античит-модель | только хост меняет `NetSyncStates` |
| Готовый C++-код как есть | лицензия/стиль/архитектура (AGENT.md §3.1) | переписывание под наши типы + тесты |

---

## 16. Открытые вопросы (решаются в R0/R1)

| Вопрос | Варианты | Предварительное решение |
|---|---|---|
| Кто владеет `Market`-репликой: ALife-станция или отдельный «рынок дока»? | 1) одна запись на станцию; 2) запись на док | 1) одна на станцию; док читает ту же запись |
| Нужен ли отдельный шаг для «дальних» сущностей (5 Гц)? | 1) единый 20 Гц; 2) LOD-шаг | 2) как расширение R2, интерфейс `stepHz` в `ReplicationInterestPolicy` |
| Хранить ли историю шагов для всех видов в одном кольце? | 1) общее; 2) по виду | 2) по виду: окна и лимиты независимы |
| Репликовать ли NPC-корабли в космосе тем же пакетом, что интерьерных NPC? | 1) да, режим координат разный; 2) отдельный вид | 1) да, `PositionMode` выводится из интереса |
| Включать ли `replication` по умолчанию в R2 для всех комнат? | 1) да; 2) только для новых хостов | 1) да, при совпадении `contentVersion` |

---

## 17. Ссылки

| Документ/код | Что берём |
|---|---|
| [`multiplayer-core-net.md`](multiplayer-core-net.md) | транспорт, JSON-кадр 4+payload, `NetDefaults`, `RoomHost`/`RoomClient`, relay |
| [`multiplayer-design.md`](multiplayer-design.md) | Option A, роли, границы авторитета |
| [`simulation-replay.md`](simulation-replay.md) | тик 1/60, `SnapshotDigest`, golden, запрет недетерминизма |
| [`architecture.md`](architecture.md) | слои, `SnapshotDigest.FormatVersion` |
| [`seamless-world-architecture.md`](seamless-world-architecture.md) | якоря, floating origin, LOD, стриминг |
| [`npc-sleep-wake-phase1.md`](npc-sleep-wake-phase1.md) | флаг `Sleeping` |
| `src/Core/Seamless/WorldAnchorId.cs` | FNV-1a 64 + SplitMix64 для `EntityId`/`AnchorId` |
| `src/Core/Simulation/NetworkSnapshotTimeline.cs` | задержка интерполяции 0.12 с, экстраполяция 0.25 с, модель разрывов |
| `src/Core/Simulation/SnapshotDigest.cs` | канонизация, округление, golden-правила |
| `src/Core/Network/Net/NetFrameCodec.cs` | `MaxFrameBytes`, `NetDefaults` |
| `src/Core/ALife/StationSnapshot.cs` | 17 товаров QQ23, `Stock`/`BuyPrice`/`SellPrice`/permille |
| `src/Core/Pets/PetState.cs` | поля питомца для `Pet`-записи |
| `src/Core/Utils/SeedHelper.cs` | константы FNV-1a, детерминированный микс |

---

*Документ описывает проект; после реализации R0 в §10 появятся фактические сигнатуры, а §13 —
номера тестов. Изменения wire-формата требуют `formatVersion++` и записи в `MEMORY.md`.*