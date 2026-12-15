# Dark Space Servers — мастер и релей (реализация, API, порты, проверка)

**Дата:** 2026-12-15
**Статус:** реализовано; проект `servers/DarkSpace.Servers` (net8.0, без NuGet-пакетов),
скрипты `servers/*.ps1|*.cmd`, `tools/run-servers.cmd`, тесты `--selftest` и `servers/test-servers.ps1`.
**Связанные документы:** `servers/README.md` (инструкция по запуску/деплою), `docs/multiplayer-design.md`
(общий дизайн мультиплеера), `docs/ref-master-relay-architecture.md`, `docs/ref-enet-adhoc.md`.
**Владелец:** новая папка `servers/**`; `DarkSpace.csproj` — только `<Compile Remove="servers/**/*.cs" />`;
`.github/workflows/ci.yml` и `release.yml` — только аддитивные шаги сборки/публикации серверов.

---

## 1. TL;DR

1. **Один кроссплатформенный процесс .NET 8** (`Microsoft.NET.Sdk` + `FrameworkReference Microsoft.AspNetCore.App`):
   Kestrel/minimal API для мастера и `System.Net.Sockets.TcpListener` для релея. Self-contained протокольные
   DTO внутри проекта — `src/Core` не referenced (нет зависимости от игрового ядра и его параллельных правок).
2. **Порты только Dark Space (финальные):**
   - **27500/TCP** — мастер (HTTP REST, `--master-port`, env `DARKSPACE_MASTER_PORT`);
   - **27501/TCP** — релей (TCP-туннель, `--relay-port`, env `DARKSPACE_RELAY_PORT`);
   - **27502/TCP** — прямой хост игры (`directPort` по умолчанию в `POST /v1/rooms`; слушает игра-хост, не серверы).
   Старые/черновые номера (26000, 26001, 7777, 7787, 7788) **не используются**; диапазон 27500–27502 не
   пересекается с DPTDOOM2 (25135/25136/5029), DPTDOOM2D (25145/25146/5041), AdHoc (27312/27313/44501/44502)
   и тестовыми портами AdHoc (27612/27613/44801/44802). Аргументы CLI и env переопределяют значения.
3. **Режимы:** `--mode all` (по умолчанию; мастер + релей в одном процессе, общий in-memory реестр комнат →
   релей проверяет `room`+`relayToken`), `--mode master`, `--mode relay` (отдельный релей: регистрация
   доверенная, лимит комнат, предупреждение в лог; см. §8).
4. **Мастер:** `GET /healthz`, `POST /v1/rooms`, `PATCH /v1/rooms/{code}`, `DELETE /v1/rooms/{code}`,
   `GET /v1/rooms`, `GET /v1/rooms/{code}` — JSON camelCase/UTF-8, TTL 30 с (heartbeat), коды 6 символов из
   `ABCDEFGHJKLMNPQRSTUVWXYZ23456789`, токены 32 hex (16 случайных байт crypto-RNG), без БД/аккаунтов.
5. **Релей:** TCP-кадры «4 байта big-endian длины + UTF-8 JSON», максимум 1 048 576 байт; `relay_register` /
   `relay_joined` / `relay_peer` / `relay_from_client` / `relay_to_client` / `relay_broadcast` / `relay_error`;
   `connId` на комнату монотонный без переиспользования; до 4 клиентов на комнату; до 128 комнат.
6. **Проверка:** `dotnet build servers/DarkSpace.Servers/DarkSpace.Servers.csproj -c Release` — 0 предупреждений;
   `--selftest` — **137 проверок** (конфиг, реестр, мастер HTTP, all-режим с релеем, отдельный relay, отдельный
   master с `--public-host`); `servers/test-servers.ps1` (реальные процессы на свободных loopback-портах) —
   **63 проверки**. Оба зелёные; `dotnet build DarkSpace.sln` не затронут (серверы исключены из Godot-сборки).
7. **Брандмауэр Windows:** `servers/allow-firewall-ports.cmd` (UAC + русский запрос `[Д/н]` + правило
   `Dark Space Multiplayer (TCP 27500-27502)`) и `servers/remove-firewall-ports.cmd`; проверены в `-DryRun`
   без изменения брандмауэра.

---

## 2. Файлы

| Файл | Назначение |
|---|---|
| `servers/DarkSpace.Servers/DarkSpace.Servers.csproj` | net8.0 exe, `FrameworkReference Microsoft.AspNetCore.App`, nullable, warnings-as-errors, XML-doc |
| `servers/DarkSpace.Servers/Program.cs` | точка входа, режимы, баннер, graceful shutdown (Ctrl+C/SIGTERM) |
| `servers/DarkSpace.Servers/ServerConfig.cs` | разбор CLI + env, дефолты портов/лимитов (27500/27501/27502) |
| `servers/DarkSpace.Servers/RoomRegistry.cs` | in-memory реестр: коды, токены, TTL/heartbeat, лимит комнат, санитизация, событие `RoomRemoved` |
| `servers/DarkSpace.Servers/MasterApi.cs` | Kestrel minimal API: эндпоинты, JSON-ошибки, rate limit, `Host`→`relayHost` |
| `servers/DarkSpace.Servers/RelayServer.cs` | TCP-релей: фрейминг, комнаты, `connId`, очереди отправки, закрытия, idle-sweep |
| `servers/DarkSpace.Servers/WireJson.cs`, `RateLimiter.cs`, `ServerLog.cs` | общие помощники JSON, оконный rate limiter, журнал |
| `servers/DarkSpace.Servers/SelfTest.cs` | `--selftest` (in-process, loopback) |
| `servers/test-servers.ps1` | внешний E2E-тест реальных процессов (PowerShell 5.1+, ASCII) |
| `servers/README.md` | инструкция: локальный запуск, порты, брандмауэр, VPS/systemd, безопасность |
| `servers/allow-firewall-ports.cmd/.ps1` | добавление входящего правила TCP 27500–27502 (UAC, `-DryRun`, `-NoPrompt`) |
| `servers/remove-firewall-ports.cmd/.ps1` | удаление правила |
| `tools/run-servers.cmd` | запуск `--mode all` (собирает при необходимости, печатает баннер/подсказку `--public-host`) |
| `DarkSpace.csproj` | добавлена строка `<Compile Remove="servers/**/*.cs" />` (единственное изменение) |
| `.github/workflows/ci.yml` | аддитивно: job `servers` (сборка + `--selftest` на ubuntu) |
| `.github/workflows/release.yml` | аддитивно: сборка/публикация серверов win-x64 и загрузка `DarkSpace-servers-win-x64.zip` в release |

---

## 3. Конфигурация и запуск

```powershell
dotnet run --project servers/DarkSpace.Servers -c Release -- --mode all
tools\run-servers.cmd --public-host play.example.com --verbose
dotnet run --project servers/DarkSpace.Servers -c Release -- --selftest
```

Баннер печатает режим, адреса мастера/релея, публичный хост, TTL, лимиты и список эндпоинтов.

| Параметр | Дефолт | Примечание |
|---|---:|---|
| `--mode` | `all` | `all` / `master` / `relay` |
| `--bind` | `0.0.0.0` | адрес привязки Kestrel и TcpListener |
| `--master-port` / `DARKSPACE_MASTER_PORT` | **27500** | 1..65535 |
| `--relay-port` / `DARKSPACE_RELAY_PORT` | **27501** | 1..65535 |
| `--public-host` / `DARKSPACE_PUBLIC_HOST` | пусто → `Host` запроса | например `play.example.com`; нормализуется (без схемы/слэша) |
| `--room-ttl-seconds` | 30 | 1..3600; таймер очистки `min(1s, ttl/3)` |
| `--max-rooms` | 128 | 1..4096 (общий лимит мастера и релея) |
| `--max-clients-per-room` | 4 | 1..16 (клиенты релея; хост + клиенты) |
| `--handshake-timeout-seconds` | 10 | 1..120; первый кадр релея |
| `--idle-timeout-seconds` | 0 (выкл.) | 0..86400; закрытие подключений релея без трафика |
| `--master-url` | пусто | для `--mode relay` принимается, но токены не проверяет (см. §8) |
| `--verbose`, `--selftest`, `--help` | — | |

Дефолт `directPort` в `POST /v1/rooms` (если поле отсутствует/вне 1..65535) — **27502**.
Коды выхода: 0 — успех/останов по сигналу, 1 — ошибка запуска/selftest, 2 — неверные аргументы.
Graceful shutdown: `WebApplication.WaitForShutdownAsync()` (SIGINT/SIGTERM) в `all`/`master`;
в `relay` — `Console.CancelKeyPress` + `PosixSignalRegistration` (SIGINT/SIGTERM). Релей рассылает
`relay_error("server_shutdown")` и закрывает сокеты.

---

## 4. Master REST API (подтверждён контрактом)

Все ответы — `application/json; charset=utf-8`, имена полей camelCase. Ошибки — `{"error":"..."}`.

### `GET /healthz`
`200 {"ok":true,"rooms":N,"uptimeSeconds":S}` (`rooms` — после очистки истёкших).

### `POST /v1/rooms`
Тело: `{"hostName":"...","roomName":"...","maxPlayers":4,"worldSeed":123,"directPort":27502,"status":"lobby"}`.
- `hostName`: trim, без управляющих символов, пробелы схлопываются, ≤ 24, пусто → `"Host"`;
- `roomName`: то же, ≤ 32, пусто → `"Room"`;
- `maxPlayers`: clamp 2..4 (дефолт 4); `worldSeed`: ulong (дефолт 0); `directPort`: 1..65535, иначе 27502;
- `status`: `lobby`|`playing` (дефолт/неизвестный → `lobby`).

Ответ `201`:
```json
{"code":"ABC123","hostToken":"<32 hex>","relayToken":"<32 hex>","relayPort":27501,"relayHost":"play.example.com","expiresInSeconds":30}
```
`relayHost` = `--public-host` или хост из заголовка `Host` запроса (без порта). Код — 6 символов из
`ABCDEFGHJKLMNPQRSTUVWXYZ23456789` (без I, O, 0, 1), уникален среди активных (до 1024 попыток).
Токены — 16 случайных байт `RandomNumberGenerator`, hex в нижнем регистре (32 символа).
Некорректный JSON / не-объект → `400 invalid_json`; лимит комнат → `503 room_limit_reached`.

### `PATCH /v1/rooms/{code}`
Тело: `{"hostToken":"...","players":2,"status":"lobby"|"playing"}`. Токен также принимается в заголовке
`X-Host-Token` (приоритетнее тела); пустое тело допустимо при токене в заголовке (чистый heartbeat).
- `players`: clamp 1..maxPlayers; `status`: только `lobby`/`playing`, иначе не меняется;
- TTL продлевается до `now + roomTtlSeconds`.
Ответ `200 {"ok":true,"code":"ABC123","expiresInSeconds":30}`.
Неизвестный/истёкший код (или код неверного формата) → `404 {"error":"room_not_found"}`;
неверный/отсутствующий токен → `403 {"error":"invalid_token"}`.

### `DELETE /v1/rooms/{code}`
Токен: заголовок `X-Host-Token`, query `?hostToken=`, или JSON-тело `{"hostToken":"..."}` (приоритет
header → query → body). Ответ `200 {"ok":true}`; `403 invalid_token` / `404 room_not_found`.
В `--mode all` удаление (и истечение TTL) поднимает событие реестра → релей закрывает комнату,
хост и клиенты получают `relay_error("room_closed")` / `relay_error("expired")`.

### `GET /v1/rooms`
`200 {"rooms":[...]}` — только активные комнаты, сортировка по `createdAt`:
`{"code","roomName","hostName","players","maxPlayers","status","worldSeed","createdAt"}`.
`createdAt` — ISO-8601 UTC (`o`). Токены не отдаются никогда.

### `GET /v1/rooms/{code}`
`200 {"code","roomName","hostName","players","maxPlayers","status","worldSeed","relayHost","relayPort"}` —
ровно эти поля, без `hostToken`/`relayToken`. Код нормализуется (регистр, дефисы: `abc-123` → `ABC123`).
Нет комнаты/неверный формат → `404 {"error":"room_not_found"}`.

### Прочее
- Rate limit по IP (окно 60 с): создание — 60/мин, чтение (`GET`) — 600/мин, `PATCH`/`DELETE` — 300/мин;
  превышение → `429 {"error":"too_many_requests"}` (щедро, тесты не блокирует).
- Неизвестный маршрут → `404 {"error":"not_found"}`; неверный метод на существующем → `405
  {"error":"method_not_allowed"}` (JSON через `UseStatusCodePages`); тело > 8192 байт → `413 payload_too_large`.
- Внутренняя ошибка → `500 {"error":"internal_error"}` (процесс не падает).

---

## 5. Протокол релея (TCP 27501)

### 5.1. Фрейминг
`[uint32 big-endian длина][payload: UTF-8 JSON]`, длина ≤ **1 048 576** байт. Длина > лимита → в
handshake отправляется `relay_error("frame_too_large")` и подключение закрывается; после handshake —
`relay_error("frame_too_large")` + закрытие только этого подключения. Битый JSON/неизвестный тип
закрывает только нарушившее подключение (хост — вместе со своей комнатой). Сервер не падает на
мусорных данных. Записи в сокет каждой connection сериализуются одной writer-очередью (`Channel`,
512 кадров, один writer-цикл): кадры не перемешиваются; переполнение очереди/закрытие → подключение
принудительно закрывается. Первый кадр должен прийти за `--handshake-timeout-seconds` (10 с).

### 5.2. Сообщения

| Направление | Сообщение | Ответ/эффект |
|---|---|---|
| хост → relay | `{"type":"relay_register","room":"ABC123","token":"<relayToken>"}` | `{"type":"relay_registered","room":"ABC123"}` или `relay_error` + close |
| клиент → relay | `{"type":"relay_join","room":"ABC123","name":"Bob"}` | `{"type":"relay_joined","connId":1,"room":"ABC123"}` или `relay_error` + close |
| relay → хост | `{"type":"relay_peer","connId":1,"event":"joined","name":"Bob"}` | после `relay_joined` |
| клиент → relay | любой валидный JSON-кадр (после join) | хост: `{"type":"relay_from_client","connId":1,"data":"<raw JSON>"}` |
| хост → relay | `{"type":"relay_to_client","connId":1,"data":"<raw JSON>"}` | клиенту #1: `<raw JSON>` одним кадром |
| хост → relay | `{"type":"relay_broadcast","data":"<raw JSON>"}` | всем клиентам комнаты: `<raw JSON>` одним кадром |
| relay → хост | `{"type":"relay_peer","connId":1,"event":"left","name":"Bob"}` | при отключении клиента |
| relay → клиенты | `{"type":"relay_error","message":"host_disconnected"}` + close | при отключении хоста |
| relay → все | `{"type":"relay_error","message":"room_closed"|"expired"|"server_shutdown"}` + close | `DELETE`/TTL в `--mode all` или остановка сервера |

Сообщения `relay_error` в handshake: `invalid_room`, `invalid_token`, `room_not_found`,
`room_already_registered`, `server_full`, `room_full`, `invalid_json`, `expected_register_or_join`,
`frame_too_large`. Коды комнат нормализуются (регистр/дефисы). Имя клиента санитизируется (≤ 24,
пусто → `Player`).

### 5.3. Семантика и лимиты
- `connId` — целое, начиная с 1, монотонно растёт в пределах комнаты и **не переиспользуется**
  (после ухода клиента #2 новый клиент получает #3). Новая комната после удаления/отключения хоста
  начинает счёт заново с 1.
- Регистрация хоста в `--mode all`: комната должна существовать в реестре и не быть истёкшей,
  `token` должен совпадать с `relayToken` (сравнение constant-time). Повторная регистрация занятой
  комнаты → `room_already_registered`. После отключения хоста комната релея освобождается сразу
  (реестр мастера живёт до TTL/DELETE).
- Лимиты: `--max-rooms` (128) на релее; `--max-clients-per-room` (4: хост + 3 клиента; лишний
  получает `room_full`); размер кадра 1 МиБ; `relay_to_client`/`relay_broadcast` с `data` длиннее
  лимита отбрасываются с предупреждением; `relay_to_client` на неизвестный `connId` игнорируется.
- Хост шлёт только `relay_to_client` / `relay_broadcast` (иное → закрытие подключения хоста и
  уведомление клиентов `host_disconnected`); клиент шлёт любые валидные JSON-кадры.
- Idle-таймаут (`--idle-timeout-seconds`, по умолчанию выкл.) периодически закрывает подключения
  без входящих кадров; handshake-таймаут действует всегда.

---

## 6. Порты, брандмауэр, деплой

| Назначение | Порт | Кто слушает | Firewall (Windows-скрипты) |
|---|---:|---|---|
| Мастер HTTP | TCP 27500 | `DarkSpace.Servers` (`all`/`master`) | правило `Dark Space Multiplayer (TCP 27500-27502)` |
| Релей TCP | TCP 27501 | `DarkSpace.Servers` (`all`/`relay`) | то же правило |
| Прямой хост игры | TCP 27502 | игра-хост (`directPort`) | то же правило |

- `servers\allow-firewall-ports.cmd` — двойной клик → UAC (Да) → запрос
  `Разрешить входящие порты Dark Space (TCP 27500, 27501, 27502) в брандмауэре Windows? [Д/н]` →
  `netsh advfirewall firewall delete rule name="Dark Space Multiplayer (TCP 27500-27502)"` (если было)
  → `netsh advfirewall firewall add rule name="Dark Space Multiplayer (TCP 27500-27502)" dir=in action=allow
  protocol=TCP localport=27500,27501,27502 profile=any enable=yes` → вывод результата → пауза.
- `servers\remove-firewall-ports.cmd` — UAC → подтверждение → `netsh ... delete rule name="..."`.
- `-DryRun` (у `.ps1`, в т.ч. через `.cmd -DryRun -NoPrompt`) печатает команды без изменения
  брандмауэра и не требует прав администратора. Проверено: синтаксис .ps1 — 0 ошибок парсером,
  `-DryRun -NoPrompt` у allow/remove — код 0 и корректные команды, `.cmd`-обёртки передают аргументы.
- VPS/облако: открыть входящие TCP 27500, 27501 (и 27502 при прямом пути) в security group/UFW;
  для мастера желателен TLS reverse proxy (`https://play.example.com` → `127.0.0.1:27500`);
  релей — напрямую `play.example.com:27501`. Пример systemd-юнита — в `servers/README.md`.
- В игре: адрес мастера `http://127.0.0.1:27500` (локально) или `https://play.example.com` (VPS);
  `--public-host play.example.com` задаёт `relayHost` в ответах мастера.

---

## 7. Проверка (фактические прогоны)

```powershell
dotnet build servers/DarkSpace.Servers/DarkSpace.Servers.csproj -c Release
dotnet servers/DarkSpace.Servers/bin/Release/net8.0/DarkSpace.Servers.dll --selftest
powershell -NoProfile -ExecutionPolicy Bypass -File servers\test-servers.ps1
```

**`--selftest` (in-process):** 137 проверок, 0 провалов.
- Config: дефолты (27500/27501/27502, TTL 30, 128 комнат, 4 клиента, bind 0.0.0.0), env-override,
  CLI-override, ошибка неверного значения, `--help`.
- RoomRegistry: алфавит/нормализация кода, санитизация (trim/control/whitespace/суррогаты/лимиты),
  создание (код, токены, клампы, TTL), лимит комнат, уникальность кодов, PATCH (чужой токен → Forbidden,
  кламп players, статус, продление TTL), ValidateRelay (Ok/InvalidToken/NotFound), DELETE (Forbidden/Ok/
  повторно NotFound), TTL (жив за 1 мс до истечения, удалён на границе, событие `expired`), событие
  `room_closed`, rate limiter.
- Master HTTP (TTL 1 с, реальный Kestrel на loopback): healthz; 400 на битый/не-объектный JSON;
  создание; поля и отсутствие токенов в `GET /v1/rooms` и `GET /v1/rooms/{code}`; резолв
  `abc-123`; 404; клампы и санитизация; PATCH без/с неверным/с верным токеном (body и
  `X-Host-Token`), кламп players; DELETE (без/неверный/header/query/body, повторный 404);
  heartbeat удерживает комнату дольше TTL; истечение TTL → 404 и отсутствие в списке; 405 JSON;
  404 JSON на неизвестный маршрут.
- All-режим (master+relay, общий реестр): создание через HTTP → `relayHost/relayPort`;
  негативные `relay_register` (`invalid_room`, `invalid_token` при hostToken, `room_not_found`,
  дубликат `room_already_registered`); `invalid_json`/`expected_register_or_join`/`frame_too_large`
  в handshake; валидная регистрация (код в нижнем регистре); join Bob(#1), Carol(#2) + `relay_peer
  joined`; клиент→хост `relay_from_client` (включая кириллицу, `data == raw`); точечный
  `relay_to_client` (получает только адресат, второй клиент — тишина по таймауту); `relay_broadcast`
  обоим; неизвестный `connId` игнорируется; уход Carol → `left`; новый клиент Dave получает #3;
  заполнение до 4 клиентов (#4, #5) и отказ 5-го клиента (`room_full`); битый JSON от Frank →
  закрывается только он + `left` #5, сервер жив; oversize от Eve → `frame_too_large` + закрытие
  только её + `left` #4; уход хоста → обоим клиентам `host_disconnected` + close; join после этого
  → `room_not_found`; повторная регистрация комнаты работает и начинает connId с 1; `DELETE` через
  мастер → `relay_error("room_closed")` хосту и клиенту, `RoomCount == 0`; счётчики релея > 0.
- Отдельный `--mode relay`: доверенная регистрация, лимит комнат (`server_full`), лимит 1 клиента
  (`room_full`), join неизвестной комнаты, forward/broadcast, отключение хоста → `host_disconnected`,
  освобождение комнаты после ухода хоста.
- Отдельный `--mode master` с `--public-host play.example.com`: healthz, `relayHost=play.example.com`,
  `relayPort=27501` в create и resolve.

**`servers/test-servers.ps1` (реальные процессы, свободные loopback-порты):** 63 проверки, 0 провалов.
- All-режим с `--room-ttl-seconds 3`: healthz, 400 на битый JSON, создание (код/токены/relayHost/
  relayPort/expiresInSeconds), уникальность кодов, список и резолв без токенов, клампы (99→4, 1→2),
  PATCH (403/200, players/status), heartbeat каждые 1.3 с удерживает комнату дольше 3 с TTL, TTL-
  истечение (404 + нет в списке), DELETE (403, 200, 404).
- Релей в том же процессе: неверный `relayToken`, неизвестная комната, регистрация хоста, 2 клиента
  (Bob #1, Carol #2, `relay_peer joined`), forward raw-кадра, точечная доставка, broadcast (и
  проверка, что точечный кадр не утёк второму клиенту), уход Carol (`left`), Dave #3, битый JSON от
  Rogue #4 (закрыт только он, `left` #4, сервер жив), отключение хоста (`host_disconnected` обоим),
  повторный join → `room_not_found`, повторная регистрация комнаты, `DELETE` через мастер →
  `room_closed` хосту и клиенту.
- Отдельный `--mode master --public-host play.example.com`: `relayHost=play.example.com`,
  `relayPort=27501` (дефолт), резолв.
- Отдельный `--mode relay` (`--max-rooms 2 --max-clients-per-room 1`): доверенная регистрация,
  join, forward, broadcast, `room_full`.
- Процессы завершаются в `finally`, временные логи `%TEMP%\zz_mpB_servers_test` удаляются.

**Проверка скриптов брандмауэра:** `Parser::ParseFile` — 0 ошибок для `allow-firewall-ports.ps1`,
`remove-firewall-ports.ps1`, `test-servers.ps1`; `allow-firewall-ports.ps1 -DryRun -NoPrompt` и
`remove-firewall-ports.ps1 -DryRun -NoPrompt` (напрямую и через `.cmd`) — код 0, печатают ожидаемые
команды netsh; реальное правило брандмауэра при проверке **не добавлялось**. `tools\run-servers.cmd`
проверен запуском на свободных портах (собирает, печатает баннер, `/healthz` отвечает).

**Сборка:** `dotnet build servers/DarkSpace.Servers/DarkSpace.Servers.csproj -c Release` — успешно,
0 предупреждений, 0 ошибок. `DarkSpace.Servers.dll` ~190 КБ (framework-dependent); публикация
`win-x64` self-contained single-file (`DarkSpace.Servers.exe`) — ~96,5 МБ (проверено локально,
`--selftest` опубликованного exe — 137/137); в release прикладывается zip `DarkSpace-servers-win-x64.zip`.

---

## 8. Ограничения и предостережения

1. **Нет TLS/аккаунтов/БД** — мастер открыт для создания комнат (rate limit по IP); для интернета
   мастер за HTTPS reverse proxy. Токены не логируются; релей не разбирает и не логирует payload.
2. **Отдельный релей (`--mode relay`) не проверяет токены.** Контракт `GET /v1/rooms/{code}` не
   отдаёт `relayToken`, поэтому без общего in-memory реестра проверить токен невозможно. Такой
   релей доверяет `relay_register` (проверяются формат кода и лимит комнат) и пишет предупреждение;
   `--master-url` только логируется. Безопасный вариант — `--mode all` или изолированная сеть.
   (Если позже понадобится раздельный запуск с проверкой — потребуется общий секрет/HMAC или
   служебный эндпоинт проверки, это изменение замороженного контракта.)
3. **`--mode master` + отдельный релей:** мастер не уведомляет релей об `DELETE`/истечении TTL;
   комната релея живёт до отключения хоста. В `--mode all` синхронизация есть.
4. **`directPort` (27502)** только сохраняется в реестре и не участвует в `GET /v1/rooms/{code}`
   (контракт резолва его не содержит); прямое подключение обсуждается отдельно на стороне игры.
5. **Idle-таймаут релея** по умолчанию выключен; heartbeat мастера идёт по HTTP и не является
   трафиком релея.
6. **Bandwidth-лимитов нет** — только лимит размера кадра, очередей отправки и числа комнат/клиентов;
   при необходимости ограничивайте полосу на уровне VPS/сети.
7. **`dotnet build DarkSpace.sln`** не собирает `servers/DarkSpace.Servers` (проект намеренно не
   добавлен в решение и исключён из Godot-csproj); серверы собираются отдельной командой/CI-job'ом.
8. **Release-артефакт серверов** — `DarkSpace-servers-win-x64.zip` (self-contained single-file
   `DarkSpace.Servers.exe` + `README.md`); на Linux/macOS используйте `dotnet publish` из
   `servers/README.md` (или framework-dependent `dotnet DarkSpace.Servers.dll`).
