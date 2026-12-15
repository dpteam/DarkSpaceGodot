# Dark Space Servers — мастер и релей для игры с друзьями

Отдельный кроссплатформенный консольный процесс **.NET 8** (`servers/DarkSpace.Servers`), который
поднимает **мастер (HTTP REST)** и **релей (TCP-туннель)** для мультиплеера Dark Space.
Внешних NuGet-пакетов нет: только BCL + `Microsoft.AspNetCore.App` (Kestrel, minimal API).

- **Мастер** — каталог комнат: создание комнаты по HTTP, heartbeat/TTL, список активных комнат,
  резолв invite-кода, healthz. В памяти, без БД и аккаунтов.
- **Релей** — TCP-туннель для игры через NAT/CGNAT: хост и клиенты подключаются наружу к релею,
  релей пересылает JSON-кадры между хостом и клиентами по `connId`, не разбирая игровую нагрузку.
- Один процесс умеет `--mode all` (мастер + релей с общим in-memory реестром комнат,
  **рекомендуется**), `--mode master` (только HTTP-мастер) и `--mode relay` (только TCP-релей).

> Подробный контракт API/протокола, лимиты и результаты проверок — в `docs/multiplayer-servers.md`.

---

## 1. Порты (только Dark Space)

| Назначение | Протокол | Порт по умолчанию | Аргумент / env | Кто слушает |
|---|---|---:|---|---|
| Мастер (HTTP REST + `/healthz`) | TCP | **27500** | `--master-port`, `DARKSPACE_MASTER_PORT` | процесс серверов (`--mode all`/`master`) |
| Релей (TCP-туннель JSON-кадров) | TCP | **27501** | `--relay-port`, `DARKSPACE_RELAY_PORT` | процесс серверов (`--mode all`/`relay`) |
| Прямой хост игры (`directPort` в `POST /v1/rooms`) | TCP | **27502** | поле `directPort` в запросе | игра-хост (не серверы) |

Почему именно **27500–27502**: это свободный диапазон, закреплённый за Dark Space. Он не
пересекается с соседними проектами и старыми номерами:

| Проект / назначение | Занятые порты |
|---|---|
| DPTDOOM2 | 25135, 25136, 5029 (TCP) |
| DPTDOOM2D | 25145, 25146, 5041 (TCP) |
| AdHoc | 27312, 27313 (TCP+UDP), 44501, 44502 |
| Тестовые порты AdHoc | 27612, 27613, 44801, 44802 |
| Ранние черновики (не использовать) | 26000, 26001, 7777, 7787, 7788 |

Порты можно переопределить аргументами `--master-port` / `--relay-port` или переменными окружения
`DARKSPACE_MASTER_PORT` / `DARKSPACE_RELAY_PORT` (CLI имеет приоритет над env).
`--public-host` / `DARKSPACE_PUBLIC_HOST` задают публичный хост для `relayHost` (например,
`play.example.com`); без них `relayHost` берётся из заголовка `Host` HTTP-запроса.

---

## 2. Быстрый локальный запуск

Требуется **.NET 8 SDK** (или runtime ASP.NET Core 8 для опубликованной сборки).

```powershell
# Из корня репозитория — сборка и запуск (--mode all, порты 27500/27501):
dotnet run --project servers/DarkSpace.Servers -c Release

# Либо готовый ярлык (собирает при необходимости и запускает --mode all):
tools\run-servers.cmd

# С публичным хостом для VPS и подробным логом:
tools\run-servers.cmd --public-host play.example.com --verbose
# или:
dotnet run --project servers/DarkSpace.Servers -c Release -- --mode all --public-host play.example.com --verbose
```

После старта процесс печатает баннер с адресами, портами и лимитами. Проверка:

```powershell
curl.exe http://127.0.0.1:27500/healthz
# {"ok":true,"rooms":0,"uptimeSeconds":5}
# или: Invoke-RestMethod http://127.0.0.1:27500/healthz
```

Остановка — `Ctrl+C` (graceful shutdown: слушатели закрываются, клиентам релея уходит
`relay_error("server_shutdown")`).

### Режимы

| Режим | Что запускает | Проверка токенов релея |
|---|---|---|
| `--mode all` (по умолчанию) | мастер + релей в одном процессе | да, по общему in-memory реестру комнат |
| `--mode master` | только HTTP-мастер | — (релей поднимается отдельно) |
| `--mode relay` | только TCP-релей | **нет**: регистрация хоста доверенная (см. §7) |

### Основные параметры CLI

| Параметр | По умолчанию | Описание |
|---|---:|---|
| `--mode all\|master\|relay` | `all` | режим работы процесса |
| `--bind <addr>` | `0.0.0.0` | адрес привязки мастера и релея |
| `--master-port <port>` | `27500` (`DARKSPACE_MASTER_PORT`) | порт HTTP-мастера |
| `--relay-port <port>` | `27501` (`DARKSPACE_RELAY_PORT`) | порт TCP-релея |
| `--public-host <host>` | из `Host` запроса (`DARKSPACE_PUBLIC_HOST`) | публичный хост для `relayHost` |
| `--room-ttl-seconds <sec>` | `30` | TTL комнаты без heartbeat (1..3600) |
| `--max-rooms <n>` | `128` | максимум активных комнат (1..4096) |
| `--max-clients-per-room <n>` | `4` | максимум клиентских подключений релея на комнату (1..16) |
| `--handshake-timeout-seconds <s>` | `10` | сколько ждать первый кадр (`relay_register`/`relay_join`) |
| `--idle-timeout-seconds <s>` | `0` (выкл.) | закрывать подключения релея без трафика через N секунд |
| `--master-url <url>` | — | принимается для `--mode relay`, но **не проверяет токены** (см. §7) |
| `--verbose` | выкл. | подробный лог (DEBUG) |
| `--selftest` | — | встроенные проверки мастера и релея на loopback и выход |
| `--help` | — | справка |

---

## 3. Брандмауэр Windows — скрипты «в один клик»

В папке `servers/` лежат готовые скрипты для владельца Windows-машины:

| Файл | Назначение |
|---|---|
| `servers\allow-firewall-ports.cmd` | **Двойной клик**: запрашивает UAC (Да) → в консоли спрашивает `Разрешить входящие порты Dark Space (TCP 27500, 27501, 27502) в брандмауэре Windows? [Д/н]` → добавляет входящее правило и показывает результат. |
| `servers\remove-firewall-ports.cmd` | **Двойной клик**: UAC (Да) → подтверждение `[Д/н]` → удаляет правило. |
| `servers\allow-firewall-ports.ps1` | Логика добавления правила (самоповышение через `Start-Process -Verb RunAs`, параметры `-DryRun`, `-NoPrompt`). |
| `servers\remove-firewall-ports.ps1` | Логика удаления правила (`-DryRun`, `-NoPrompt`). |

Что делает `allow-firewall-ports.cmd`:

1. Запускает `allow-firewall-ports.ps1`; без прав администратора скрипт перезапускает себя через
   UAC (`Start-Process powershell.exe -Verb RunAs`).
2. Спрашивает подтверждение на русском (`[Д/н]`, пустой Enter = Да).
3. Удаляет старое правило с тем же именем (если было) и добавляет новое:

```bat
netsh advfirewall firewall add rule name="Dark Space Multiplayer (TCP 27500-27502)" dir=in action=allow protocol=TCP localport=27500,27501,27502 profile=any enable=yes
```

4. Печатает `Готово: входящие порты Dark Space (TCP 27500, 27501, 27502) разрешены...`, показывает
   правило и ждёт Enter, чтобы окно не закрылось.

Удаление:

```bat
netsh advfirewall firewall delete rule name="Dark Space Multiplayer (TCP 27500-27502)"
```

Проверка без изменения брандмауэра (dry-run, права администратора не нужны):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File servers\allow-firewall-ports.ps1 -DryRun -NoPrompt
powershell -NoProfile -ExecutionPolicy Bypass -File servers\remove-firewall-ports.ps1 -DryRun -NoPrompt
```

Ручные команды (если не хочется скриптов; консоль администратора):

```bat
netsh advfirewall firewall add rule name="Dark Space Multiplayer (TCP 27500-27502)" dir=in action=allow protocol=TCP localport=27500,27501,27502 profile=any enable=yes
netsh advfirewall firewall delete rule name="Dark Space Multiplayer (TCP 27500-27502)"
```

> **Важно для VPS/облака:** облачный брандмауэр (Security Group / UFW / firewalld) настраивается
> отдельно от брандмауэра Windows. Откройте входящие **TCP 27500, 27501, 27502** (или только
> 27500 и 27501, если прямой путь не нужен): `ufw allow 27500/tcp && ufw allow 27501/tcp && ufw allow 27502/tcp`.
> Для домашнего ПК за роутером проброс портов на роутере не нужен: мастер и релей работают на VPS,
> а хост и клиенты подключаются к релею исходящими соединениями.

---

## 4. VPS / systemd (Linux)

Сборка и публикация (framework-dependent, нужен `aspnetcore-runtime-8.0` на сервере):

```bash
dotnet publish servers/DarkSpace.Servers/DarkSpace.Servers.csproj -c Release -o /opt/darkspace-servers
```

Либо self-contained single-file (без установки .NET на сервере):

```bash
dotnet publish servers/DarkSpace.Servers/DarkSpace.Servers.csproj -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -o /opt/darkspace-servers
```

`/etc/systemd/system/darkspace-servers.service`:

```ini
[Unit]
Description=Dark Space Servers (master HTTP + relay TCP)
After=network-online.target
Wants=network-online.target

[Service]
WorkingDirectory=/opt/darkspace-servers
ExecStart=/usr/bin/dotnet /opt/darkspace-servers/DarkSpace.Servers.dll --mode all --bind 0.0.0.0 --master-port 27500 --relay-port 27501 --public-host play.example.com
# Если опубликовано self-contained single-file:
# ExecStart=/opt/darkspace-servers/DarkSpace.Servers --mode all --bind 0.0.0.0 --public-host play.example.com
Restart=always
RestartSec=3
Environment=DOTNET_CLI_TELEMETRY_OPTOUT=1

[Install]
WantedBy=multi-user.target
```

```bash
sudo systemctl daemon-reload
sudo systemctl enable --now darkspace-servers
curl http://127.0.0.1:27500/healthz
```

Переменные окружения можно задать в юните (`Environment=DARKSPACE_MASTER_PORT=27500`,
`Environment=DARKSPACE_RELAY_PORT=27501`, `Environment=DARKSPACE_PUBLIC_HOST=play.example.com`).

### HTTPS и публичный хост

Мастер сам работает по HTTP. Для интернета поставьте reverse proxy с TLS (nginx/Caddy/NPM) на
`https://play.example.com` → `http://127.0.0.1:27500` и передавайте заголовок `Host`, либо просто
задайте `--public-host play.example.com`. В ответах мастера `relayHost` = `play.example.com`,
`relayPort` = `27501` — клиенты игры подключаются к релею по `play.example.com:27501`.
Релей HTTP-прокси не прячет: порт **27501/TCP** должен быть открыт напрямую.

### Настройка в игре

- Адрес мастера в клиенте: `http://127.0.0.1:27500` для локальной игры или `https://play.example.com`
  для VPS (без завершающего слэша).
- Invite-код (`ABC123`, допускается ввод `abc-123`) резолвится через `GET /v1/rooms/{code}` →
  клиент получает `relayHost:relayPort` (или прямой `directPort` 27502).
- Хост после `POST /v1/rooms` шлёт heartbeat `PATCH /v1/rooms/{code}` раз в 5–10 с (TTL 30 с),
  при выходе — `DELETE /v1/rooms/{code}`.

---

## 5. Кратко о REST API мастера (JSON camelCase, UTF-8)

| Метод | Путь | Назначение |
|---|---|---|
| `GET` | `/healthz` | `200 {"ok":true,"rooms":N,"uptimeSeconds":...}` |
| `POST` | `/v1/rooms` | Создать комнату → `201 {"code","hostToken","relayToken","relayPort","relayHost","expiresInSeconds"}` |
| `PATCH` | `/v1/rooms/{code}` | Heartbeat/обновление (`hostToken`, `players`, `status`) → `200 {"ok":true,"code","expiresInSeconds"}`; `403 invalid_token` / `404 room_not_found` |
| `DELETE` | `/v1/rooms/{code}` | Закрыть комнату (токен в `X-Host-Token`, `?hostToken=` или теле) → `200 {"ok":true}` |
| `GET` | `/v1/rooms` | Активные комнаты (без токенов) |
| `GET` | `/v1/rooms/{code}` | Резолв кода → `{"code","roomName","hostName","players","maxPlayers","status","worldSeed","relayHost","relayPort"}` или `404 {"error":"room_not_found"}` |

Тело `POST /v1/rooms`: `{"hostName","roomName","maxPlayers":2..4,"worldSeed":ulong,"directPort":27502,"status":"lobby"|"playing"}`
(строки санитизируются и обрезаются: имя хоста до 24, название комнаты до 32 символов;
`maxPlayers` клампится в 2..4; `directPort` по умолчанию/при некорректном значении — **27502**).
Ошибки — `{"error":"..."}` (`invalid_json`, `invalid_token`, `room_not_found`, `too_many_requests`,
`room_limit_reached`, `method_not_allowed`, `not_found`, `payload_too_large`, `internal_error`).

## 6. Кратко о протоколе релея (TCP 27501)

Кадр: **4 байта длины big-endian + UTF-8 JSON**, максимум **1 048 576 байт**.

```text
Хост  -> relay: {"type":"relay_register","room":"ABC123","token":"<relayToken>"}
relay -> хост:  {"type":"relay_registered","room":"ABC123"}   | {"type":"relay_error","message":"..."} + close
Клиент-> relay: {"type":"relay_join","room":"ABC123","name":"Bob"}
relay -> клиент:{"type":"relay_joined","connId":1,"room":"ABC123"}
relay -> хост:  {"type":"relay_peer","connId":1,"event":"joined","name":"Bob"}
Клиент-> relay: <любой валидный JSON-кадр>  -> хост: {"type":"relay_from_client","connId":1,"data":"<raw JSON>"}
Хост  -> relay: {"type":"relay_to_client","connId":1,"data":"<raw JSON>"} -> клиенту: <raw JSON> одним кадром
Хост  -> relay: {"type":"relay_broadcast","data":"<raw JSON>"}            -> всем клиентам комнаты: <raw JSON>
Клиент ушёл:    relay -> хост: {"type":"relay_peer","connId":1,"event":"left","name":"Bob"}
Хост ушёл:      relay -> клиентам: {"type":"relay_error","message":"host_disconnected"} + close
```

`connId` назначается на комнату монотонно (1, 2, 3, …) и не переиспользуется, пока комната жива.
Лимиты: 128 комнат (`--max-rooms`), 4 клиента на комнату (`--max-clients-per-room`), кадр ≤ 1 МиБ,
таймаут handshake 10 с. Битый JSON/oversize закрывает только нарушившее подключение.
Подробности — `docs/multiplayer-servers.md`.

---

## 7. Безопасность, лимиты, ограничения

- **Нет TLS и аккаунтов.** Мастер — открытый HTTP REST без аутентификации; кто угодно может создать
  комнату (rate limit: 60 созданий/мин, 600 чтений/мин, 300 PATCH/DELETE в минуту на IP). Для
  интернета ставьте мастер за HTTPS reverse proxy. Токены (`hostToken`, `relayToken`) — 16 случайных
  байт crypto-RNG (32 hex); `GET /v1/rooms` и `GET /v1/rooms/{code}` их **не возвращают**.
- **Релей не шифрует трафик** и не проверяет клиентов: invite-код — приглашение, не пароль.
  Защита рассчитана на игру с друзьями, а не на защиту от читеров/целенаправленных атак.
- **Отдельный режим `--mode relay` доверяет регистрации**: в нём нет доступа к in-memory реестру
  мастера, а HTTP API мастера по контракту не отдаёт `relayToken`, поэтому проверить токен нельзя.
  Любой может зарегистрировать комнату с валидным по формату кодом (лимит 128 комнат). Используйте
  `--mode all` (общий реестр, полная проверка `room`+`relayToken`) либо держите отдельный релей за
  доверенной сетью. `--master-url` принимается для совместимости CLI, но не проверяет токены и
  только пишет предупреждение в лог.
- **TTL 30 с**: без `PATCH`-heartbeat (рекомендуемый интервал 5–10 с) комната удаляется; в
  `--mode all` истечение TTL или `DELETE` также закрывает комнату релея с
  `relay_error("expired"|"room_closed")` хендшейку и клиентам. В `--mode master` релей об этом не
  узнаёт (он в другом процессе).
- **Трафик**: релей пересылает кадры как есть, без разбора игры; при 20 Гц бинарных снапшотов
  (~1–4 КБ) и 3 клиентах это десятки КБ/с на комнату. Счётчики (`connections`, `frames`,
  `forwardedBytes`) пишутся в лог при остановке. Отдельного bandwidth-лимита нет; при
  необходимости ограничьте полосу на VPS/сете.
- **Idle-таймаут** по умолчанию выключен (игроки могут долго сидеть в лобби без кадров);
  `--idle-timeout-seconds N` закрывает подключения без трафика (учитывайте, что heartbeat мастера
  идёт по HTTP и не обновляет активность релея).
- **Один экземпляр на порты**: при занятом порте процесс завершится с ошибкой и кодом 1.

---

## 8. Проверка

```powershell
# Сборка:
dotnet build servers/DarkSpace.Servers/DarkSpace.Servers.csproj -c Release

# Встроенный selftest (реестр, мастер HTTP, релей в all/relay/master на loopback):
dotnet run --project servers/DarkSpace.Servers -c Release -- --selftest

# Внешний E2E-тест: поднимает реальные процессы на свободных loopback-портах,
# проверяет REST, TTL, релей (2 клиента, forward, broadcast, disconnect, ошибки),
# отдельные --mode master и --mode relay; процессы и временные файлы zz_mpB_* убираются:
powershell -NoProfile -ExecutionPolicy Bypass -File servers\test-servers.ps1
```

Оба теста не занимают игровые порты 27500–27502 (используются свободные эфемерные порты loopback).
