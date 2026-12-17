# Референс: мастер-сервер и relay из DPTDOOM2 / DPTDOOM2D — архитектура и перенос в Dark Space

**Дата:** 2026-12-15
**Статус:** research/design-only; sibling-проекты (`DPTDOOM2`, `DPTDOOM2D`, `AdHoc`) только читались, их файлы не менялись. Этот документ — единственный созданный файл.
**Задача:** разобрать мультиплеерную архитектуру соседних проектов (мастер-сервер, relay, клиент-серверный неткод), оценить переиспользуемость и предложить конкретный blueprint для Dark Space (Godot 4.7.1 .NET / C# 12 / net8.0, listen-server + детерминированный `Core`, ENet/UDP, 2–4 друга, один общий корабль, Windows, без платных сервисов).

**Связанные документы Dark Space:** `docs/friendslop-runs-tech.md` (основной план ENet listen-server, `NetSnapshot`, каналы, фазы), `docs/friendslop-runs-catalog.md`, `docs/friendslop-runs-roles-loop.md`, `docs/simulation-replay.md`, `AGENT.md`, `MEMORY.md`.

---

## 0. TL;DR — главное

1. **В обоих проектах мастер и relay — это один исполняемый файл** (`dptdoom-master.exe` / `dptdoom2d-master.exe`), написанный на C# (net40 + net9.0), без сторонних библиотек. Мастер — это **каталог сессий**: фиксированные бинарные записи, TCP «один запрос — одно соединение», lease 60 с + heartbeat, rate-limit, бан/allow-листы. Relay включается флагом `--relay` и слушает отдельный порт (`port + 1`).
2. **Relay в DPTDOOM2/2D — это «тупой» TCP-прокси между хостом и одним гостем.** Обе стороны подключаются *наружу* к мастеру (хост — с lease-токеном, гость — с 16-байтовым id сессии), relay после `OK` больше не смотрит в байты. Симуляция остаётся на хосте; relay не может рассинхронизировать игру. Это работает потому, что игровой протокол DPTDOOM/DPTDOOM2D — **TCP-поток**.
3. **У Dark Space игровой транспорт — ENet (UDP), а не TCP-поток.** Поэтому TCP-прокси из DPTDOOM2/2D **нельзя** просто вставить между хостом и гостем: ENet-клиент должен говорить с ENet-хостом, а не с байтовой трубой. Для Dark Space нужен **UDP-релей, не разбирающий ENet**: хост держит исходящий TCP-туннель к relay и локальный UDP-мост к своему `ENetMultiplayerPeer.CreateServer`, relay выдаёт гостям отдельный UDP-порт сессии и пересылает датаграммы как есть (ENet остаётся end-to-end). Детали — в §11.3–11.4.
4. **Лучший референс для порта — `DPTDOOM2D.Master` + `DPTDOOM2D.Shared`** (новее, чище: `OpManifest`, проверка `Players 1..4`, redirect на relay, fallback конфига, тесты в CI), а по части игрового UX/надёжности — **`DPTDOOM2`** (до 4 игроков, reconnect с resume-токенами, relay-host loop для нескольких гостей, input-delay policy, сервер-браузер с пингами). Сам игровой lockstep-неткод обоих проектов для Dark Space **не переиспользуется**: у нас host-authoritative снапшоты 20 Гц (§ `friendslop-runs-tech.md`), а не lockstep по вводам.
5. **Лицензии:** Dark Space — MIT. DPTDOOM2 — GPL-2.0+ (`licenses/LICENSE_DPTDOOM.txt`, заголовки «Copyright (C) 2026 DartPower Team … GPL v2 or later»), DPTDOOM2D — GPLv2 (`LICENSE`, порт Doom2D:Rembo). Код мастеров/Shared — авторский (DartPower Team), но распространяется под GPLv2+. **Копировать файлы дословно в MIT-проект нельзя** без решения владельца о перелицензировании; безопасный путь — переносить идеи, протокол и структуры, писать свой C#-код (или выделить новые GPL-файлы отдельно, если владелец так решит). AdHoc: корневой лицензии нет; `Net/Enet/*.cs` — «C#-код наш», константы из ENet (MIT), а `refs/aemu_postoffice` — GPLv3 (оттуда не копировать).
6. **Что стоит взять у DPTDOOM2D/DPTDOOM2 почти без изменений (идеи и структура):** 16-байтовый заголовок запроса/ответа с magic/версией/op/длиной/статусом; фиксированные валидируемые записи; модель lease (`id16 + secret24`, привязка к IP источника, heartbeat = lease/3, снятие по `Remove`); каталог как массив из ≤128 слотов с `Prune`; bounded rate-limit по IP; redirect с порта каталога на порт relay; привязка ожидающего relay-канала к lease; ограничение частоты relay через паузу в pump (backpressure, без потерь); allow-лист с подъёмом relay-квот; `Presence` с heartbeat и `Remove` при выходе; сервер-браузер с проверкой совместимости данных до подключения; resume-токены и «direct first → relay fallback» из DPTDOOM2.
7. **Порты для Dark Space надо брать свои**, чтобы не конфликтовать с DPTDOOM (25135/25136/5029 TCP) и Doom2D (25145/25146/5041 TCP): предлагается **26000/TCP — каталог, 26001/TCP — хост-туннель relay, 26100–26107/UDP — гостевые порты relay (по одному на сессию), 7777/UDP — прямой ENet-хост, 7778/UDP — LAN-discovery**. Всё настраивается.

---

## 1. Карта проектов, файлов, сборки и лицензий

### 1.1. DPTDOOM2 (`E:\_DPT_Projects_E\_Harness\DPTDOOM2`)

| Компонент | Файлы | Назначение |
|---|---|---|
| Мастер | `DPTDOOM.Master/{Program.cs, MasterConfig.cs, MasterServer.cs, SessionDirectory.cs, RelayService.cs, MasterLog.cs}` | Каталог сессий + TCP-relay (тот же exe, `--relay`) |
| Общий протокол | `DPTDOOM.Shared/{MasterProtocol.cs, MasterSessionInfo.cs, MasterClient.cs, Branding.cs, PortablePaths.cs}` | DTO, клиент мастера/relay, константы |
| Игра, сеть | `DPTDOOM/src/Net/{NetProtocol.cs, NetSession.cs, NetStartup.cs, Presence.cs, DelayPolicy.cs, BanList.cs, ConnectionLog.cs, ServerPassword.cs, HostGuard.cs, UpnpPortMapper.cs, UpnpProtocol.cs, NetDriver.cs, NetChatMessage.cs}` | Lockstep 35 тиков/с, TCP, до 4 игроков, reconnect, relay-host loop |
| Dedicated | `DPTDOOM/src/Headless/{DedicatedServer.cs, ServerConsole.cs, HeadlessDoom.cs}` | Headless-хост, который ждёт игроков бесконечно |
| Лаунчер | `DPTDOOM.Launcher/{LauncherForm.cs, LauncherSettings.cs, Assets/app.js, Assets/ui.html}` | Сервер-браузер (HTML/MSHTML), пинги TCP-подключением, запуск игры |
| Скрипты | `tools/{test-master.ps1, test-relay.ps1, test-master-allow.ps1, test-master-config.ps1, test-net-latency.ps1, test-reconnect.ps1, test-net-leave.ps1, test-dedicated.ps1, latency-proxy.ps1, firewall.ps1, ...}` | E2E-проверки и прокси задержки |
| CI | `.github/workflows/ci.yml` | Windows+Linux тесты; запуск мастера + `test-master.ps1`, `test-relay.ps1`, reconnect/latency-тесты |
| Лицензия | `licenses/LICENSE_DPTDOOM.txt`, заголовки файлов | GPL-2.0-or-later, Copyright (C) 2026 DartPower Team |

Сборка: `DPTDOOM.csproj`, `DPTDOOM.Master.csproj`, `DPTDOOM.Shared.csproj` — `<TargetFrameworks>net40;net9.0</TargetFrameworks>`, `LangVersion latest`, единственный NuGet — `Microsoft.NETFramework.ReferenceAssemblies` (для net40). Игра и мастер **компилируют исходники `DPTDOOM.Shared` в себя** через `<Compile Include="..\DPTDOOM.Shared\...">`, чтобы не тащить DLL рядом с exe (комментарий в csproj: «one copy of the code, no extra file next to dptdoom.exe»; в DPTDOOM2D.Launcher описан реальный баг с потерянной `DPTDOOM2D.Shared.dll`).

### 1.2. DPTDOOM2D (`E:\_DPT_Projects_E\_Harness\DPTDOOM2D`)

| Компонент | Файлы | Назначение |
|---|---|---|
| Мастер | `DPTDOOM2D.Master/{Program.cs, MasterConfig.cs, MasterServer.cs, SessionDirectory.cs, RelayService.cs, MasterLog.cs}` | Почти копия DPTDOOM2-мастера + `OpManifest`; порт 25145, relay 25146 |
| Общий протокол | `DPTDOOM2D.Shared/{MasterProtocol.cs, MasterSessionInfo.cs, MasterClient.cs, DataManifest.cs, DataSets.cs, Branding.cs, PortablePaths.cs}` | `GameProtocol = 3`, `DefaultPort = 25145`, `OpManifest = 7` |
| Игра, сеть | `DPTDOOM2D/Net/{NetProtocol.cs, NetSession.cs, NetInput.cs}` | Lockstep 20 тиков/с, TCP, **2 игрока**, manifest в handshake, без reconnect |
| Лаунчер | `DPTDOOM2D.Launcher/{LauncherForm.cs, LauncherSettings.cs, Assets/app.js}` | Сервер-браузер; мастер по умолчанию `play.dartpower.xyz:25145`; проверка manifest до клика; запуск с `-master … -relay-session <id>` |
| Скрипты | `DPTDOOM2D/tools/{run-master.ps1, net-test.ps1, relay-test.ps1, firewall.ps1, bat/Master-server.bat, bat/Open-ports-as-admin.bat}` | Запуск мастера на `0.0.0.0`, E2E direct/relay, правила firewall |
| CI | `.github/workflows/build.yml` | Сборка, headless-проверки, `net-test.ps1`, `relay-test.ps1`, упаковка |
| Лицензия | `LICENSE` (GPLv2), заголовки `Copyright (C) 2026 DartPower Team … GPL` | GPLv2 |

Сборка: `net40;net9.0` у Shared/Master; `net40` у игры; `DPTDOOM2D.Shared` также компилируется в игру/мастер/лаунчер через `<Compile Include>`. NuGet — только `Microsoft.NETFramework.ReferenceAssemblies`. Внешних сетевых библиотек (ENet/LiteNetLib) **нет**: только `System.Net.Sockets` (BCL).

### 1.3. AdHoc (`E:\_DPT_Projects_E\_Harness\AdHoc`) — при чём тут ENet

- `refs/enet` — upstream ENet 1.3.18 (C, MIT).
- `src/AdHocServer/Net/Enet/{EnetHost.cs, EnetPeer.cs, EnetProtocol.cs, EnetPacket.cs, EnetEvent.cs, EnetLog.cs}` — **полноценный чистый C#-хост ENet 1.3**, wire-совместимый (CONNECT/VERIFY_CONNECT, reliable/unreliable/fragments, ACK, ping, throttle), без compression/checksum, ~140 КБ исходников, `net40`, C# 4-стиля.
- `src/AdHocServer/Net/{EnetListener.cs, EnetStream.cs}` — превращают ENet-пира в `System.IO.Stream`; `RelayServer.cs` — relay для PPSSPP `aemu_postoffice` поверх TCP 27313 и UDP/ENet 27313 (`docs/RELAY-UDP.md` — подробный разбор wire-формата ENet).
- Для Dark Space это **не обязательная зависимость** (у нас ENet уже встроен в Godot), но полезный референс/вариант: если понадобится ENet-сервер на C# (например, dedicated-хост без Godot) или relay, терминирующий ENet. Лицензию AdHoc нужно уточнить у владельца; из `refs/aemu_postoffice` (GPLv3) код не брать.

---

## 2. Архитектура DPTDOOM2 (эталон по надёжности и UX)

### 2.1. Роли

```text
Лаунчер (WinForms+HTML) ── LIST/REGISTER-мастер ──┐
                                                   ▼
Игра-хост ── Register/Heartbeat/Remove ──▶ dptdoom-master.exe :25135/TCP (каталог, 128 записей)
   │  │                                         │
   │  └─ RelayHost(auth40) ──▶ :25136/TCP ◀── RelayJoin(id16) ── Игра-гость
   │                              (тупой TCP-прокси, пары host↔guest)
   └─ прямой TCP :5029 ◀──────────── прямое подключение гостя (LAN/port-forward)
```

- **Мастер** — только каталог (плюс отдельный listener relay). Не держит мир, не симулирует, не проксирует на порту каталога (на `OpRelayHost/Join`, пришедший на порт каталога, отвечает `StatusRedirect` с 2-байтовым портом relay).
- **Relay** — TCP-прокси между одним хостом и одним гостем. Хост после регистрации и получения lease открывает исходящее соединение к relay и держит его; гость подключается по 32-символьному hex-id сессии. Пейринг → `OK` обеим сторонам → два потока копируют байты в обе стороны.
- **Хост игры** одновременно слушает локальный TCP-порт 5029 — LAN/прямые гости могут заходить параллельно с relay-гостями.
- **`Presence`** в игре-хосте: `Register` → фоновый поток шлёт `Heartbeat` каждые `max(lease/3, 3)` с; при `Dispose` шлёт `Remove` (это же закрывает ожидающий relay-канал, т.к. он привязан к lease). Ошибка heartbeat не фатальна.
- **`StartRelayHost`** в `NetSession`: цикл `MasterClient.RelayHost(...)` → `AcceptGuestStream(link.Stream)` → если сессия заполнена, ждёт; при потере гостя, который может вернуться (`awaitingResume`), снова открывает канал, несмотря на «полную» сессию, — иначе reconnect через relay невозможен.

### 2.2. Игровой уровень DPTDOOM2 (для сравнения, не для прямого порта)

- **Модель:** lockstep по TCP, 35 тиков/с (Doom), до 4 игроков (хост — тоже игрок), только вводы (`TicCmd`), состояние мира не передаётся. Хост ретранслирует тики всех участников.
- **Протокол `DPTN` v1:** заголовок 12 байт `"DPTN" | version u16 | type u16 | payloadLen u32`, payload ≤ 4096. Типы: 1 `Hello`, 2 `Welcome`, 3 `Reject`, 4 `Tic`, 5 `Bye`, 6/7 `Ping`/`Pong`, 8 `Chat`, 9 `Delay` (хост→гости: изменить размер input-буфера), 10 `Leave` (слот инертен), 11 `Hold` (сессия ждёт пира). Хвост `Hello` — flags-байт: `HelloResume = 1`, `HelloPassword = 2`; порядок блоков важен для обратной совместимости (resume-блок раньше пароля).
- **Input delay / пейсинг:** измерение RTT 7-ю ping/pong до `Welcome`, берётся медиана; `Delay = ceil(RTT / 28.5 мс) + запас по джиттеру (MAD, 0..2)`, clamp 0..10, 0 на LAN. Хост раз в 2 с пересматривает буфер: если ≥5 % тиков окна ждали дольше тика — рост до измеренной нужды (не выше «нужда + 2»), снижение — только после 60 с тишины и не ниже измеренной нужды; изменение ≤1 тик за окно. Гость применяет решение хоста из `TypeDelay`.
- **Детерминизм/desync:** хеш мира (позиции/состояния игроков, монстры, RNG, digest WAD) сравнивается с задержкой в 4 тика; при расхождении — `DESYNC` с тиком и обоими хешами.
- **Пароль:** опциональный хвост `Hello`, сравнение по двум хешам фиксированной длины без раннего выхода; в `SessionSettings` и мастер-каталог пароль не попадает; в логах — только `PASSWORD ON`.
- **Банлист/лог:** CIDR IPv4/IPv6, `until`, `name`/маски; проверка до выдачи слота; лог соединений с причиной ухода; при relay хост видит IP мастера (`address=-`) — бан по IP не работает, остаются пароль и ник.
- **Обрыв и reconnect:** тишина 8 с при ping каждые 2 с — соединение мертво; сессия замирает на общем тике; гость помнит последние 256 команд, хост — свои и пересланные; при возврате повторяют потерянное, приёмник игнорирует уже виденные номера; слот не перевыдаётся, delay не пересчитывается, мир не откатывается; окно ожидания 30 с. Возврат: `Hello` с `HelloResume` + 64-битный resume-токен слота + номер игрока; токен выдаётся в `Welcome` (`slotTokens[playerIndex]`, генерируется из счётчика и `Environment.TickCount`, ненулевой). Для relay-гостя reconnect-диалер заново вызывает `MasterClient.RelayJoin(...)`, для прямого — `NetSession.DialDirect(...)`. Отказ хоста (`NetRefusalException`, напр. «slot given up») прекращает попытки сразу.
- **Ушедший навсегда:** слот остаётся, хост шлёт за него пустые команды, остальным — `TypeLeave`; игра продолжается. Late join нет (в lockstep без снимка мира невозможно).

### 2.3. Клиентский master/relay-флоу DPTDOOM2

- Хост: `-master host[:port]` (по умолчанию порт 25135) → `Presence.Register` (6 с таймаут); без `-relay` ошибка мастера не фатальна («listing was merely a convenience»), с `-relay` — фатальна (другого пути к хосту нет); `-relay` требует `-master`, т.к. credential relay = lease.
- Гость: `-address host[:port]` и/или `-relay-session <hex32>` + `-relay-master host[:port]`. **Сначала прямой коннект** (`NetSession.Join`, 8 с); при ошибке и наличии relay-session — `MasterClient.RelayJoin(..., 12000)` → `NetSession.JoinRelay(link, …)`. После подключения выбирается reconnect-диалер (прямой адрес или снова `RelayJoin`).
- Лаунчер: `MasterClient.List(host, port, 4000)`, параллельный TCP-пробник каждого игрового порта (таймаут 1 с, RTT = время TCP handshake), ID сессии, флаг relay; UI экранирует имена (недоверенные строки).

---

## 3. Архитектура DPTDOOM2D (эталон по чистоте мастера/протокола)

Мастер и relay — тот же код, что в DPTDOOM2 (отличия перечислены ниже), но игра проще и специализированнее:

- **2 игрока** (хост + один гость), lockstep 20 тиков/с (DELAY 50), TCP, протокол `"D2"` v2: кадр `"D2" | type u8 | length u16 | payload` (5 байт заголовка, max 4096).
- Типы: 1 `Hello`, 2 `Welcome`, 3 `Refuse`, 4 `Tic` (payload 4 байта = `tick u16 + inputBits u16`, либо 6 байт = `tick u16 + checksum u32` — различаются по длине), 5 `Chat`, 6 `Bye`, 7/8 `Ping`/`Pong`.
- Коды отказа: 1 версия, 2 мест нет, 3 пароль, 4 бан, 5 занято, 6 данные. `Hello` = version u16 + password(32 ASCII) + manifest с offset 34. `Welcome` = version u16, player u8, seed u32, map u8, dm u8, delay u8, tag `"DPT2D"` (8), manifest с offset 18.
- **Data manifest** (проверка до первого тика): строки «имя, размер, первые 64 бита SHA-256» для WAD/модов + строка `actors` (дайджест собранных таблиц). Бинарный формат: `count`, затем записи по 24 байта (`name[12] + size u32 + hash u64`), `MaxSize = 1024`. Дайджест manifest подмешивается в тиковую чексумму (FNV-1a). Хост сравнивает manifest гостя и шлёт `Refuse(RefuseData, текст с именем файла)`; manifest хоста едет обратно в `Welcome`. Хост публикует manifest мастеру (`OpManifest`), лаунчер запрашивает его по id и помечает сессии «нет файлов: …» до подключения.
- **Фиксированный input delay = 2 тика**, `TimeoutMs = 15 000` (по тишине в `ReadLoop`), `Hello` ждётся 30 с, `Welcome` — 15 с. Reconnect/resume-токенов, `Hold`/`Leave`, адаптивного буфера и dedicated-режима нет. Ввод и чексумма идут одним TCP-потоком, чексуммы сверяются с лагом 4 тика.
- **Relay-флоу DPTDOOM2D** (`NetInput.cs`): хост при `-relay` сначала `RegisterOnMaster` (5 с); при неудаче — «hosting directly» (локальный `TcpListener :5041`), при успехе — `HostThroughRelay`: `MasterClient.RelayHost(..., timeoutMs: 0)` → `Session.StartHostOnStream(link.Stream)`. Lease-поток шлёт `Heartbeat` каждые `max(HeartbeatSeconds, 5) × 1000` мс; если мастер вернул 0 — «lease dropped». **Гость при заданном `-relay-session` сначала открывает relay** (до 6 попыток с паузой 400 мс, потому что хост публикуется раньше, чем открывает relay-канал), и только если relay не открылся — пробует прямой адрес. Это инверсия порядка DPTDOOM2 («direct first, relay fallback»); для Dark Space правильнее вариант DPTDOOM2.
- **Ограничение DPTDOOM2D:** хост открывает **один** relay-канал (`RelayHost` вызывается один раз) — этого хватает для 2 игроков; для 3 гостей нужен цикл из DPTDOOM2.
- Лаунчер по умолчанию: `play.dartpower.xyz:25145`; кнопка «Обновить список» → `MasterClient.List(..., 4000)` → для каждой сессии `FetchManifest(..., 3000)` и сравнение с локальным manifest → TSV-строки в HTML-UI; выбор relay-сессии подставляет `relaySession` и запускает игру с `-master … -relay-session …`.
- Порты: 25145/TCP каталог, 25146/TCP relay, 5041/TCP прямой хост. `tools/run-master.ps1` стартует `--bind 0.0.0.0 --port 25145 --relay-port 25146`, `Master-server.bat` делает то же; `firewall.ps1` создаёт правила для 25145/25146/5041.

---

## 4. Сравнение DPTDOOM2 и DPTDOOM2D

| Критерий | DPTDOOM2 | DPTDOOM2D |
|---|---|---|
| Игроков | 2–4 (хост — слот) | 2 |
| Игровой транспорт | TCP `DPTN` v1 (12-байтовый заголовок) | TCP `D2` v2 (5-байтовый заголовок) |
| Модель | Lockstep, 35 тиков/с, input delay адаптивный | Lockstep, 20 тиков/с, input delay 2 фикс. |
| Мастер-порт / relay / игра | 25135 / 25136 / 5029 TCP | 25145 / 25146 / 5041 TCP |
| `GameProtocol` / `DefaultPort` в `MasterProtocol` | 2 / 25135 | 3 / 25145 |
| Поле 126 в `MasterSessionInfo` | `Skill` 1..5 | `Players` 1..4 |
| `OpManifest` | нет (только `ResourceDigest` 20 байт в записи) | есть (`OpManifest = 7`, publish/fetch, `MaxSize=1024`) |
| Relay host | Цикл: новый `RelayHost` на каждого гостя; ждёт при заполненной сессии, кроме `awaitingResume` | Один канал на сессию (2 игрока) |
| Reconnect | Да: resume-токен, 30 с, повтор 256 команд, `Hold`/`Leave`, relay-reconnect через `RelayJoin` | Нет |
| Порядок join | Direct first → relay fallback | Relay first (6 попыток) → direct fallback |
| Heartbeat | `Presence`: интервал `max(lease/3, 3)` с, `Remove` при выходе | Поток в `NetInput`: `max(lease/3, 5)` с |
| Мастер | `SessionDirectory` 128 слотов, lease 60 с, rate-limit, allow/ban, redirect, лифты квот | То же + `OpManifest` + проверка `Players` |
| Лаунчер | Пинги TCP-пробой, relay-флаг, список | Плюс проверка manifest («нет файлов») |
| Тесты/CI | Богатые: `test-master`, `test-master-allow`, `test-master-config`, `test-relay`, reconnect, latency, leave, dedicated | `net-test`, `relay-test`, headless-проверки |
| Лицензия | GPL-2.0+ | GPLv2 |

**Вывод:** для Dark Space берём **`DPTDOOM2D.Master` + `DPTDOOM2D.Shared`** как основу протокола/каталога (новее, чище, есть manifest и redirect), а из **`DPTDOOM2`** — паттерны `Presence`, relay-host loop, direct-first fallback, resume-токены/reconnect, сервер-браузер с пингами, обработку 4 игроков и тестовые сценарии. Игровой lockstep-код обоих проектов не копируем.

---

## 5. Протокол каталога `DPTM` v1 — детально (что именно переносить)

### 5.1. Заголовок и операции

Все числа little-endian. Одно TCP-соединение = один запрос/ответ (клиент шлёт header+body, сервер читает body целиком, отвечает header+body, закрывает). Таймаут на соединение 3000 мс; backlog 64; пул потоков на соединение.

```text
header (16 байт):
 0..3   magic "DPTM"
 4..5   version u16 = 1
 6..7   operation u16
 8..11  body length u32
 12..13 status u16 (в запросе 0)
 14..15 reserved u16 = 0
```

| Op | Имя | Тело запроса | Успешный ответ |
|---:|---|---|---|
| 1 | `LIST` | 0 байт | `count u32` + `count × row 160 байт` |
| 2 | `REGISTER` | `info` 132 байта | `lease` 48 байт |
| 3 | `HEARTBEAT` | `auth` 40 байт | `leaseSeconds u32` (4 байта) |
| 4 | `REMOVE` | `auth` 40 байт | `leaseSeconds u32` (4 байта; `Renew(remove:true)`) |
| 5 | `RELAY_HOST` | `auth` 40 байт | на порту каталога: `StatusRedirect` + `relayPort u16`; на порту relay: `StatusOk` → дальше сырой поток |
| 6 | `RELAY_JOIN` | `sessionId` 16 байт | на порту каталога: `StatusRedirect` + `relayPort u16`; на порту relay: `StatusOk` → дальше сырой поток |
| 7 | `MANIFEST` (только 2D) | 16 байт = fetch; ≥40 байт = `auth40 + manifest` (publish; ≤ 40+1024) | fetch: байты manifest (пусто = нет/неизвестно); publish: пусто |

Статусы: `0 OK`, `1 BAD_REQUEST`, `2 UNAUTHORIZED`, `3 CONFLICT`, `4 CAPACITY`, `5 REDIRECT`. `HeaderError` возвращает причину: `magic-not-DPTM`, `directory-version-mismatch`, `nonzero-request-status`, `unknown-operation`, `invalid-body-length`.

### 5.2. `MasterSessionInfo` (132 байта) — вариант DPTDOOM2D

| Смещение | Размер | Поле | Валидация |
|---:|---:|---|---|
| 0 | 64 | `Name` (ASCII printable, null-padded) | не пусто, все байты 0x20..0x7E |
| 64 | 20 | `BuildFingerprint` (SHA-1 версии, для показа/совместимости) | — |
| 84 | 20 | `ResourceDigest` (отпечаток WAD/данных) | — |
| 104 | 12 | reserved | нули |
| 116 | 8 | `MapText` (`MAP01`..`MAP99`) | `MAP` + 2 цифры, 1..99 |
| 124 | 2 | `Port` u16 | ≠ 0 |
| 126 | 1 | `Players` (2D) / `Skill` (DPTDOOM2, 1..5) | 1..4 |
| 127 | 1 | `RuleBits` | ≤ 31 |
| 128 | 1 | `GameProtocol` (`3` / `2`) | равен `MasterProtocol.GameProtocol` |
| 129 | 3 | reserved | нули |

> Для Dark Space поля надо переопределить под свои нужды (см. §11.2): имя комнаты, код приглашения, версия протокола, digest контента, порт, флаги relay, игроки/макс, фаза lobby/run, seed.

### 5.3. Строка `LIST` (160 байт) и lease (48 байт)

```text
row (160):
 0..15   session id (16 байт; он же публичный id для relay и ключ ожидающего канала)
 16..19  IPv4 хоста (байты из RemoteEndPoint регистрации)
 20..23  leaseSecondsLeft u32
 24..155 MasterSessionInfo (132)
 156..159 flags u32: bit0 = RelayAvailable (свойство мастера, не хоста)

lease (48):
 0..15   id (16)
 16..39  token (24, секрет; выдаётся RNG)
 40..43  leaseSeconds u32 (по умолчанию 60)
 44..47  heartbeatSeconds u32 (= leaseSeconds / 3 = 20)
```

`auth` = первые 40 байт lease (id16 + token24). Ключевые свойства: привязка к **IP источника** (чужой IP с перехваченным lease → `Unauthorized`), id — 32 hex-символа в UI (`IdToHex`/`IdFromHex`, регистр не важен, строго 32 символа), один и тот же lease — credential для heartbeat/remove/relay-host/manifest.

### 5.4. Логика `SessionDirectory` (мастер)

- Фиксированный массив `SessionEntry[128]`, без аллокаций на запись; `Prune(now)` очищает истёкшие (`Expires <= now`).
- `Register(host, info, entropy40, now)`: валидация info → `Prune` → ищет свободный слот; конфликт (`409`-аналог, `StatusConflict`), если активная запись с тем же id или тот же `(host IP, port)`; `sameHost >= 4` (`MaxServersPerIp`) или нет слота → `StatusCapacity`. Заполняет `Host`, `Advertised` (в этой версии = host), `Info`, `Id = entropy[0..16]`, `Token = entropy[16..40]`, `Expires = now + lease×1000`, возвращает lease.
- `Renew(host, auth, remove, now)`: ищет по id; проверяет host IP и token; `remove` — очищает запись, иначе продлевает `Expires`; иначе `Unauthorized`.
- `AuthorizeRelay(host, auth, out id)`: та же проверка по живой записи; по ней relay пускает хоста.
- `PublishManifest`/`GetManifest`: manifest хранится в записи (буфер 1024 Б), в строку LIST не входит (экономия: 128×1 КБ на каждый LIST — расточительно); запрашивается по id только для интересующей сессии. Пустой manifest = «хост не публиковал», не ошибка.
- `List(now, relayAvailable)`: сериализует активные строки, в flags ставит `RelayAvailable = 1`, если relay включён.

### 5.5. `MasterServer` и `MasterConfig`

- `TcpListener(bind, port)` + фоновый accept; каждый `TcpClient` → `ThreadPool` → `HandleClient`; таймауты `ReceiveTimeout`/`SendTimeout` = 3000 мс, `NoDelay = true`.
- **Важная деталь:** тело запроса дочитывается **до** любого ответа, иначе закрытие сокета с непрочитанными байтами даёт RST на Windows и клиент теряет ответ (в коде это отдельно прокомментировано).
- Проверки по порядку: заголовок → длина тела по op → бан/allow по IP → для `OpRelayHost/Join` redirect (rate-limit не тратится) → rate-limit → обработчик.
- Rate-limit: окно `rate-limit-window-seconds` (10 с), `rate-limit-requests` (60) на IPv4, таблица ограничена `rate-limit-addresses` (512) — при переполнении новые IP отклоняются (`StatusCapacity`); maintenance раз в секунду чистит stale-бакеты (старше 6 окон) и вызывает `Prune`.
- Allow/ban-правила: CIDR IPv4 `a.b.c.d[/n]`, опционально `until 2026-12-31T23:59:59Z`, `scope both|control|relay`; бан сильнее allow; `access-mode=allowlist` требует непустой allow-лист (иначе отказ стартовать); по умолчанию `open`.
- **Квоты для своих:** правило allow-листа может нести `guests-per-session N`, `sessions-per-source N`, `links-per-source N`, `sessions-total N`; подъём — только повышение (меньшее число ничего не ужесточает), при пересечении правил берётся максимум, гостевая квота поднимается правилом **хоста**, а не гостя; `sessions-total` даёт адресу собственный потолок сверх общего, не расширяя общий для чужих. Пример: `127.0.0.1/32 sessions-per-source 4 guests-per-session 4 links-per-source 16`.
- Конфиг — текстовый `key=value` (`#`/`;` комментарии), CLI перекрывает конфиг, значения валидируются диапазонами, неизвестный ключ → warning, неверное значение → отказ старта. Полный набор ключей и дефолтов — в таблице §5.6.
- `MasterLog`: строки `info`/`warn`/`event`; `log-events=off` убирает пер-запросные `event`, оставляя старт и предупреждения.
- Лимиты по умолчанию: 128 записей, 4 на IP, тело LIST ≤ `4 + 160×128 = 20 484`, дедлайн 3 с, rate 60/10 с, 512 адресов. **Регистрация без аутентификации** — любой может объявить сессию; лаунчер помечает такие строки как непроверенные.

### 5.6. Дефолты `MasterConfig` (DPTDOOM2/2D)

| Ключ | Дефолт | Диапазон | Смысл |
|---|---:|---|---|
| `bind` | `127.0.0.1` | IPv4 | безопасный дефолт; для внешнего доступа `0.0.0.0` |
| `port` | 25135 (2D: 25145) | 1..65535 | порт каталога |
| `lease-seconds` | 60 | 3..300 | TTL записи; heartbeat = lease/3 |
| `max-clients` | 24 | 1..128 | (поле конфига; backlog фактически 64) |
| `log` / `log-events` | файл в data-dir / `on` | on/off | лог |
| `rate-limit-requests` / `-window-seconds` / `-addresses` | 60 / 10 / 512 | 1..100000 / 1..3600 / 16..1048576 | rate-limit |
| `banlist` / `allowlist` / `access-mode` | нет / нет / `open` | `open|allowlist` | правила доступа |
| `relay` | `off` | on/off | включить relay (или задать `relay-port`) |
| `relay-port` | `port + 1` (25136 / 25146) | 1..65535 | TCP-listener relay; сам включает relay |
| `relay-sessions` | 8 | 1..64 | одновременных relay-сессий (пар) глобально |
| `relay-guests-per-session` | 3 | 1..16 | гостевых туннелей на сессию (хост + 3 гостя = 4 игрока) |
| `relay-sessions-per-source` | 2 | 1..16 | relay-сессий с одного IP (две машины за одним роутером) |
| `relay-per-source` | 4 | 1..16 | ожидающих/спаренных каналов с одного IP |
| `relay-rate` | 65536 Б/с | 4096..1048576 | грубый лимит на пару (суммарно оба направления, окно 1 с → `Thread.Sleep` в pump) |
| `relay-buffer` | 4096 | 512..65536 | буфер копирования |
| `relay-idle-seconds` | 120 | 10..3600 | тишина до закрытия направления (`ReadTimeout`) |
| `relay-lifetime-seconds` | 21600 (6 ч) | 60..86400 | жёсткий предел жизни пары |

CLI мастера зеркалит ключи: `--config --bind --port --lease-seconds --log --relay --relay-port --relay-sessions --relay-per-source --relay-sessions-per-source --relay-guests-per-session --relay-rate --relay-buffer --relay-idle-seconds --relay-lifetime-seconds --version --help`.

---

## 6. Relay в DPTDOOM2/2D — детально

### 6.1. Роль и свойства

- Отдельный `TcpListener` на `relay-port` (по умолчанию `port + 1`). Отдельный порт — потому что у каталога короткие запросы с дедлайном 3 с, а у relay — соединения на часы и мегабайты; общий accept-loop позволил бы медленному читателю тормозить `LIST`.
- **Не игровой сервер:** не знает про тики, не симулирует, не шифрует, не аутентифицирует гостей (публичный id — приглашение, не пароль), не поддерживает сохранения/host migration.
- **Зачем:** хосты за NAT/CGNAT без проброса порта и без UPnP; NAT hairpin (двое за одним роутером); обе стороны подключаются наружу.
- **Прозрачность:** после `OK` заголовки `DPTM` исчезают, идёт сырой игровой поток; `NetSession` не отличает relay-поток от прямого (в DPTDOOM2D `StartHostOnStream`/`StartGuest(stream)` — тот же код).

### 6.2. Последовательность relay

```text
host  -> relay: DPTM header(op=RELAY_HOST) + auth40
                 relay: directory.AuthorizeRelay(hostIP, auth) → id
                        caps: глобальные сессии, каналы с IP, сессии с IP, гости на сессию
                        waiting[key] = {client, stream, id, source}
                 relay -> host: header(op=RELAY_HOST, status=OK, len=0)   [до начала пайпа!]

guest -> relay: DPTM header(op=RELAY_JOIN) + id16
                 relay: waiting.TryGetValue(key) → hosts cap по правилу хоста → удалить из waiting
                 relay -> guest: header(op=RELAY_JOIN, status=OK, len=0)
                 relay: pairs.Add(pair); два потока Pump(h2g) и Pump(g2h) копируют байты
```

- Ошибки: `Unauthorized` (плохой lease / не тот IP / бан), `Conflict` (нет ожидающего хоста или хост уже ждёт), `Capacity` (лимиты), `BadRequest` (relay выключен; или на порт relay пришла операция каталога).
- Повторный `AttachHost`, пока старый сокет ещё числится, но уже мёртв (`IsDisconnected` через `Poll(0)`), просто занимает слот (без `Conflict`); если живой — `Conflict`.
- Полузакрытие: при EOF в одном направлении `Shutdown(Send)` на противоположном сокете; пара закрывается, когда завершились оба направления (`Directions` 2 → 0).
- Ожидающий канал живёт ровно столько, сколько его запись в каталоге: maintenance раз в секунду проверяет `directory.IsActive(id)` и `IsDisconnected(socket)` (умерший хост освобождает слот сразу, не ждёт lease). `Remove`/истечение lease закрывают канал.
- `AccountBytes`: окно 1 с, при превышении `relay-rate` — `Thread.Sleep` до конца окна, сброс счётчика; это backpressure, пакеты не теряются.
- Замер DPTDOOM2: сессия 700 тиков ≈ 31 КБ (≈1,5 КБ/с на двоих) — `relay-rate` 64 КБ/с срабатывает только при злоупотреблении.

### 6.3. Ограничения как референса для Dark Space

- **Только TCP-поток.** Для ENet/UDP не подходит без переделки (см. §11.3). 
- **Один гость на один ожидающий канал:** после пейринга `waiting[key]` удаляется; для второго гостя хост должен снова вызвать `RelayHost` (DPTDOOM2 делает это в цикле, DPTDOOM2D — нет).
- **Нет шифрования и аутентификации гостя** кроме id; при relay хост не видит IP гостя (баны по IP не работают).
- **Гость узнаёт о пейринге только по `OK`** и сразу шлёт игровые байты; хост получает `OK` раньше, чем гостя спарят, и ждёт в `Read` рукопожатия.
- **Rate-limit общий на пару (оба направления)** — при двунаправленном трафике Dark Space (снапшоты вниз, команды вверх) лимит считать по худшему направлению или разделить.

---

## 7. Диаграммы последовательностей

### 7.1. Создание комнаты → приглашение → вход (direct/relay) → старт → игра

```mermaid
sequenceDiagram
    autonumber
    participant H as Хост (игра)
    participant M as Мастер :25145/TCP
    participant R as Relay :25146/TCP
    participant G as Гость (игра)

    H->>H: StartHost: слушает TCP :5041 (прямой путь)
    H->>M: REGISTER(info132) [TCP, один запрос]
    M-->>H: OK lease48 (id16 + secret24; lease 60s, hb 20s)
    H->>M: MANIFEST(auth40 + manifest) [best-effort]
    M-->>H: OK
    H->>R: RELAY_HOST(auth40) [отдельный TCP-канал]
    R->>R: AuthorizeRelay(IP, auth) → id; waiting[id] = host
    R-->>H: OK (заголовок), дальше сырые байты
    H-->>G: вне сети: 32-hex session id (голос/чат/лаунчер)
    Note over H,M: фоновый поток: HEARTBEAT(auth40) каждые 20 с → leaseSeconds; Remove при выходе

    alt Прямое подключение (LAN / проброшенный порт)
        G->>H: TCP connect host:5041 (таймаут 8 с)
    else Через relay (DPTDOOM2: fallback после неудачи direct; DPTDOOM2D: сначала relay)
        G->>M: RELAY_JOIN(id16)
        M-->>G: REDIRECT(relayPort u16)
        G->>R: RELAY_JOIN(id16) на relayPort
        R->>R: waiting[id] → host; pairs.Add
        R-->>G: OK; R-->>H: (тот же сокет) OK, затем байты
        Note over H,G: R копирует байты h2g и g2h, в протокол не вмешивается
    end

    G->>H: Hello (version, password?, manifest)
    H->>H: проверить версию, пароль, manifest
    alt отказ
        H-->>G: Refuse(code, текст с именем файла)
    else принят
        H-->>G: Welcome (version, player/seed/delay/правила, manifest хоста)
        H-->>G: (DPTDOOM2) первый Tic / Ping; (2D) Tic с вводом
        loop каждый тик
            G->>H: Tic(ввод)
            H-->>G: Tic(вводы всех / чексумма)
        end
    end
```

### 7.2. Сервер-браузер (лаунчер / будущий UI Dark Space)

```mermaid
sequenceDiagram
    autonumber
    participant U as UI/Лаунчер
    participant M as Мастер :25145/TCP
    participant G as Игровой порт сессии (TCP :5041 или relay)

    U->>M: LIST (connect+send+recv в одном дедлайне 4000 мс)
    M-->>U: count u32 + count × row160 (id, IPv4, leaseLeft, info132, flags[relay])
    par для каждой сессии (DPTDOOM2D)
        U->>M: MANIFEST(id16) → fetch
        M-->>U: manifest хоста (или пусто = «неизвестно»)
        U->>U: сравнить с локальным manifest → ok / missing("mod.pk3") / unknown
    and пинги (DPTDOOM2)
        U->>G: TCP connect (таймаут 1 с, параллельно)
        G-->>U: accept → закрыть (хост видит «прислал не рукопожатие» и закрывает)
        U->>U: RTT = время TCP handshake → колонка ping (или «--»)
    end
    U->>U: отфильтровать/показать: имя, карта, игроки, адрес:порт, relay-флаг, id, совместимость
```

### 7.3. DPTDOOM2: direct fail → relay fallback и reconnect

```mermaid
sequenceDiagram
    autonumber
    participant G as Гость
    participant H as Хост :5029/TCP
    participant M as Мастер :25135
    participant R as Relay :25136

    G->>G: есть address и relay-session
    G->>H: Join(address, 8000 мс)
    alt прямой не удался
        H--xG: timeout / refused
        Note over G: «direct connection failed, trying the relay»
        G->>M: RELAY_JOIN(id16, 12000 мс)
        M-->>G: REDIRECT(relayPort)
        G->>R: RELAY_JOIN(id16)
        R-->>G: OK (соединён с ожидающим хостом)
        G->>R: Hello + resume-токен? (обычно 0)
        R->>H: байты Hello
        H-->>G: Welcome (слот, seed, delay, resumeToken u64)
    end

    Note over G,H: обрыв: тишина 8 с → сокет мёртв; хост держит тик (Hold), ждёт до 30 с
    loop попытки reconnect (30 с)
        alt был прямой адрес
            G->>H: DialDirect(address, 8000)
        else был relay
            G->>M: RELAY_JOIN(id16, 12000)
            M-->>G: REDIRECT
            G->>R: RELAY_JOIN(id16) (хост заранее открыл новый канал, т.к. awaitingResume)
            R-->>G: OK
        end
        G->>H: Hello(HelloResume, token, playerIndex)
        H->>H: сверить token со slotTokens; слот не перевыдавать
        H-->>G: Welcome(тот же слот/delay/seed) + повтор потерянных тиков (256)
        Note over H: если 30 с истекло — слот инертен, остальным TypeLeave; сессия продолжается
    end
```

### 7.4. Relay внутри мастера: состояния (DPTDOOM2/2D)

```text
                 AttachHost(auth)                   AttachGuest(id)
   [нет канала] ───────────────▶ waiting[id] ─────────────────────▶ pair(h2g,g2h)
        ▲                         │  │                                   │
        │ lease expired/Remove    │  │ guest cap / no id → Conflict     │ EOF обоих направлений
        │ / host socket died      ▼  ▼                                   │ / idle 120s / lifetime 6h
        └────────────────────── закрыт ◀─────────────────────────────────┘
```

---

## 8. Игровой уровень DPTDOOM2/2D и его отличие от Dark Space

| Аспект | DPTDOOM2 / DPTDOOM2D | Dark Space (план `friendslop-runs-tech.md`) |
|---|---|---|
| Авторитет | Lockstep: все симулируют одинаково | Listen-server: хост авторитетен, клиенты — «тонкие» рендереры |
| Что по проводу | Вводы (`TicCmd`/input bits) + чексуммы | Команды вверх, снапшоты 20 Гц вниз (full/дельта) |
| Транспорт | TCP-поток (надёжный, упорядоченный) | ENet/UDP: канал 0 reliable (команды/лобби), канал 1 unreliable-ordered (снапшоты), канал 2 reliable (keyframes) |
| Частота | 35 / 20 тиков/с | Симуляция 60 Гц, снапшоты 20 Гц |
| Старт | Хост ждёт заполнения слотов, затем тикает | Нужны lobby/ready/start (в референсе этого нет — берём из нашего плана) |
| Late join | Невозможен (нет снимка мира) | Возможен по keyframe (снапшот мира) |
| Reconnect | Токен слота + повтор 256 вводов (сложно, хрупко) | Токен слота + keyframe `NetSnapshot` (проще: состояние у хоста) |
| Обрыв гостя | DPTDOOM2: слот инертен, игра идёт; 2D: конец игры | Хост исключает слот/помечает «нет связи», шлёт `LobbyState`/`PlayerLeft`, игра идёт |
| Хост ушёл | Конец игры | Конец игры (без host migration) |
| Синхронизация времени/пинг | Ping/Pong; DPTDOOM2 — медиана 7 замеров + MAD для delay | Ping/Pong на контрольном канале; RTT (EMA/медиана) + оценка тика сервера для интерполяции |
| Проверка данных | WAD manifest до старта (2D), digest WAD в `Welcome` (DPTDOOM2) | `protocolVersion` + `contentVersion`/digest контента в `RoomInfo` и handshake |

**Практический вывод:** из игрового слоя референсов для Dark Space полезны только идеи handshake/version/data-check, resume-токен, ping/pong, обработка отключений; саму симуляцию и протокол в игре строим по `docs/friendslop-runs-tech.md`.

---

## 9. Что конкретно переиспользовать

| Источник (DPTDOOM2 / 2D) | Что взять | Как адаптировать под Dark Space |
|---|---|---|
| `Shared/MasterProtocol.cs` | 16-байтовый header, little-endian хелперы `Get16/Put16/Get32/Put32`, `IdToHex/IdFromHex`, фиксированные длины, валидация `RequestLength`/`HeaderError` | Новый `DSMP v1`: magic `"DSMP"`, свои op-коды/статусы/размеры, новые поля `RoomInfo`; код написать свой (лицензия) |
| `Shared/MasterSessionInfo.cs` | Идея фиксированной записи с `Validate`, печать/разбор ASCII/UTF-8, резервные нули | `RoomInfo` под Dark Space (см. §11.2): имя, код комнаты, хост, версии, digest, порт, флаги, игроки/макс, фаза, seed |
| `Shared/MasterClient.cs` | Один общий дедлайн на connect+write+read; `RelayLink` как «открытый поток»; follow redirect один раз; таймаут 4 с; ошибки как `MasterException(status)` | Сделать `async Task`-версию (или оставить блокирующие вызовы в `Task.Run`), чтобы не блокировать главный поток Godot; добавить `RelayJoin` → возврат `{tcpPort, udpPort}` |
| `Master/MasterServer.cs` | Accept-loop + ThreadPool/задача на соединение; дочитывание body до ответа (против RST); порядок проверок; bounded rate-limit с очисткой stale | Порт на .NET 8 (`AcceptTcpClientAsync`, `CancellationToken`), те же принципы; лог событий с `log-events` |
| `Master/SessionDirectory.cs` | Массив слотов, `Prune`, `Register/Renew/AuthorizeRelay`, конфликт по `(IP, port)`, лимит на IP, lease = id16+token24 | Добавить индекс по `RoomCode` и `OpUpdate` (игроки/фаза/флаги без перерегистрации) |
| `Master/RelayService.cs` | Ожидающий хост-слот на сессию, привязка к lease, `Poll(0)` для мёртвого хоста, проверка квот, redirect, редирект-порт, pump с half-close, rate-shaping сном | Хост-сторона остаётся TCP-туннелем с фреймингом датаграмм; гостевая сторона — UDP-сокет на сессию (см. §11.3); для UDP-слотов таймауты/квоты те же |
| `Master/MasterConfig.cs` | Парсер `key=value`, диапазоны, CLI поверх конфига, `AddressRule` (CIDR, `until`, `scope`, лифты квот) | Свои дефолты/диапазоны/порты; `RelayLimits` и правила allow-листа можно взять как есть по смыслу |
| `DPTDOOM/src/Net/Presence.cs` | Heartbeat-поток `lease/3` (не фатален при сбое), `Remove` при `Dispose`, `IdHex` | Встроить в жизненный цикл хоста/комнаты; heartbeat можно расширить состоянием (или `OpUpdate`) |
| `DPTDOOM/src/Net/NetStartup.cs` | Direct first → relay fallback; reconnect-диалеры; классификация ошибок (refused vs timeout) | Использовать для гостя Dark Space: direct ENet → relay UDP; для reconnect — заново `RelayJoin` |
| `DPTDOOM/src/Net/NetSession.cs` (часть) | `slotTokens` (resume-токен), `StartRelayHost`-цикл, `JoinRelay`, `AcceptGuestStream` | Взять идею токена и relay-host loop; в Dark Space хост-мост держит один TCP-туннель и принимает до 3 гостевых слотов |
| `DPTDOOM.Launcher/LauncherForm.cs` | Сервер-браузер: `List`, параллельные TCP-пинги, relay/id, экранирование недоверенных строк | Перенести в Godot UI (без WinForms); TSV-подобный обмен заменить на прямые DTO |
| `DPTDOOM2D.Shared/DataManifest.cs` | Идея manifest (имя+размер+64-bit SHA-256), публикация/получение через мастер, сравнение до подключения | Для Dark Space достаточно `protocolVersion` + `contentVersion`/`contentDigest`; manifest пригодится, если появятся моды/ассеты |
| `DPTDOOM/tools/*.ps1`, `DPTDOOM2D/tools/*.ps1` | Сценарии E2E: master+relay+host+guest, выбор свободных портов, polling логов, `latency-proxy.ps1` | Переписать под процессы Dark Space/мастер; алгоритмы ожидания и проверки взять как образец |
| `AdHoc/src/AdHocServer/Net/Enet/*.cs`, `EnetListener.cs`, `EnetStream.cs` | Полный C#-хост ENet, ENet-как-Stream, wire-формат CONNECT/VERIFY_CONNECT | Только если понадобится ENet-native сервер/relay или dedicated без Godot; сейчас не обязателен |

**Чего в референсах нет и что придётся сделать самим:** ENet/UDP relay, lobby/ready/start, keyframe/late join, resume через keyframe, `NetSnapshot` (см. `friendslop-runs-tech.md`), интеграция с Godot `ENetMultiplayerPeer`/`SceneMultiplayer`.

---

## 10. Что не переносить

- Lockstep-цикл, `DelayPolicy`, повторы 256 команд, `Hold`/`Leave`, `TypeDelay` — это решения для lockstep без состояния мира; Dark Space они не нужны.
- WinForms/MSHTML-лаунчер, `PortablePaths`/`Branding` в текущем виде, `.bat`-файлы, Привязку к `net40`.
- Сетевую логику внутри `SystemFlightView`/`GameServer.Step`: в Dark Space мастер/relay и ENet-адаптер живут вне `Core`-симуляции и не меняют `SimulationSnapshot`/`SnapshotDigest`/golden v5.
- Пароль в командной строке (DPTDOOM2 сам отмечает, что он виден через WMI) — в Dark Space пароль комнаты вводится в UI и не хранится в аргументах/логах.

---

## 11. Рекомендуемая архитектура для Dark Space

### 11.1. Целевая топология

```text
                 ┌──────────────────────────── VPS / домашний сервер ───────────────────────────┐
                 │  darkspace-master (C# .NET 8 console, один exe: каталог + relay)               │
                 │   :26000/TCP  каталог (LIST/REGISTER/HEARTBEAT/REMOVE/RELAY_*/MANIFEST)        │
                 │   :26001/TCP  relay host-туннель (хост подключается наружу; lease-auth)        │
                 │   :26100-26107/UDP  relay: по одному UDP-сокету на активную relay-сессию      │
                 └────────────────────────────────────────────────────────────────────────────────┘
                    ▲  ▲                                   ▲
   LIST/heartbeat/  │  │ RelayHost (TCP, lease)            │  RelayJoin (TCP) → udpPort
   RelayJoin (TCP)  │  │                                    │
        ┌───────────┴──┴──────────────┐          ┌──────────┴──────────────┐
        │  Хост: Godot + Core          │          │  Гость: Godot + Core     │
        │  EnetMultiplayerPeer :7777   │          │  EnetMultiplayerPeer     │
        │  + RelayHostBridge (UDP↔TCP) │          │  CreateClient(relay,udp) │
        │  + RunServer/GameServer      │          │  + RunClient/GameClient  │
        └──────────────────────────────┘          └──────────────────────────┘
             ▲ прямое ENet/UDP :7777 (LAN/проброс/UPnP) — если сработало, relay не используется
```

- Мастер/relay **не симулируют игру** и не видят её состояния: relay переносит непрозрачные UDP-датаграммы ENet.
- Хост — обычный listen-server: локальный игрок ходит в `GameServer` через `LoopbackTransport`, удалённые — через ENet-адаптер (см. `friendslop-runs-tech.md`).
- Прямой путь (LAN/проброс/UPnP) остаётся основным; relay — гарантированный путь для NAT/CGNAT/hairpin.

### 11.2. Структура проектов и файлов

```text
src/Net/DarkSpace.Net.Protocol/        net8.0 classlib, только BCL (BinaryPrimitives, System.Net.Sockets)
    MasterProtocol.cs                  DSMP v1: Header, ops, статусы, размеры, IdToHex/IdFromHex, RoomCode
    RoomInfo.cs                        фиксированная запись 128 Б + Validate/Encode/Decode
    MasterClient.cs                    list/register/heartbeat/update/remove/relayJoin (+relayHost для тестов)
    RelayWire.cs                       фрейминг хост-туннеля: [type u8][slot u8][len u16][payload]
    MasterConfig.cs?                   (лучше в сервере, но общие диапазоны/дефолты можно здесь)
src/Server/DarkSpace.Master/           net8.0 Exe, <AssemblyName>darkspace-master</AssemblyName>
    Program.cs, MasterServer.cs, SessionDirectory.cs, RelayService.cs, MasterConfig.cs, AddressRule.cs, MasterLog.cs
src/Core/Network/                      существующий Core; добавить только транспорт-независимые вещи:
    RelayHostBridge.cs                 UDP-сокеты на гостевые слоты + TCP-туннель (BCL, тестируется в xUnit)
    MasterDtos/… или ссылка на DarkSpace.Net.Protocol из DarkSpace.Core.csproj
    (существующие GameServer/GameClient/LoopbackTransport/IMessageTransport — развивать по friendslop-runs-tech)
src/Network/… (Godot-слой)             GodotEnetServer/Client, EnetTransportAdapter, OnlineSession/RunSession autoload, UI
tests/UnitTests, tests/IntegrationTests  + protocol/server/relay тесты (xUnit, без Godot)
tools/                                 darkspace-master.cmd / run-master.ps1 / firewall.ps1 / net-e2e.ps1
```

- `DarkSpace.Net.Protocol` подключается `ProjectReference` из `DarkSpace.Core` (Core уже net8.0 и без Godot) — так Godot-игра получает DTO через Core, а сервер компилирует те же исходники. Как в референсе, можно и `<Compile Include>` — но проектная ссылка для net8-решения проще и безопаснее; Godot грузит обычные .NET-библиотеки.
- Никаких NuGet для сервера: `TcpListener/TcpClient/UdpClient/NetworkStream`, `System.Security.Cryptography.RandomNumberGenerator`, `System.Buffers.Binary.BinaryPrimitives`. Newtonsoft не нужен (бинарный протокол).
- Один exe `darkspace-master` (каталог + relay), как в DPTDOOM2D; отдельный `darkspace-relay` позже, если захочется разнести нагрузку/порты.

### 11.3. Протокол каталога `DSMP` v1 (предложение)

Заголовок — тот же принцип, что `DPTM`:

```text
 0..3   magic "DSMP"
 4..5   version u16 = 1
 6..7   op u16
 8..11  bodyLen u32
 12..13 status u16 (запрос: 0)
 14..15 reserved u16 = 0
```

| Op | Имя | Тело запроса | Ответ OK |
|---:|---|---|---|
| 1 | `LIST` | — | `count u32` + `count × row 156 Б` |
| 2 | `REGISTER` | `RoomInfo` 128 Б | `lease` 48 Б + `roomCode` 8 ASCII = 56 Б |
| 3 | `HEARTBEAT` | `auth` 40 Б | `leaseSeconds u32` (4 Б) |
| 4 | `REMOVE` | `auth` 40 Б | `leaseSeconds u32` (4 Б) |
| 5 | `RELAY_HOST` | `auth` 40 Б | на :26000 → `StatusRedirect` + `relayPort u16`; на :26001 → `OK` + сырой хост-туннель (фреймы `RelayWire`) |
| 6 | `RELAY_JOIN` | `id16` | на :26000 → `StatusRedirect` + `relayPort u16`; на :26001 → `OK` + `udpPort u16` (порт сессии для ENet-клиента) |
| 7 | `MANIFEST` | 16 Б (fetch) / `auth40 + manifest` (publish) | байты manifest / пусто (опционально, если появятся моды/ассеты) |
| 8 | `UPDATE` | `auth40 + state8` | пусто (обновить `players`, `phase`, `flags` без перерегистрации) |

`state8` = `players u8 | maxPlayers u8 | phase u8 | reserved u8 | flags u16 | reserved u16`. Статусы те же: `0 OK, 1 BAD_REQUEST, 2 UNAUTHORIZED, 3 CONFLICT (в т.ч. нет сессии для relay join), 4 CAPACITY, 5 REDIRECT`. Все запросы — один TCP-обмен с общим дедлайном 3–4 с, `NoDelay`, тело дочитывается до ответа.

**`RoomInfo` (128 байт):**

| Смещение | Размер | Поле | Примечание |
|---:|---:|---|---|
| 0 | 48 | `Name` (UTF-8, null-padded) | имя забега/комнаты; в UI экранировать |
| 48 | 8 | `RoomCode` (ASCII, Crockford base32 без `0/O/1/I/L/U`) | назначает мастер при `REGISTER`; уникален среди активных |
| 56 | 32 | `HostName` (UTF-8) | ник хоста |
| 88 | 4 | `ProtocolVersion` u32 | версия игрового протокола Dark Space; несовпадение → `StatusConflict`/не показывать |
| 92 | 4 | `ContentVersion` u32 | версия контента/сборки (вместо `BuildFingerprint` и `ResourceDigest` из референса) |
| 96 | 16 | `ContentDigest` (16 Б, усечённый SHA-256) | для точной сверки данных до входа |
| 112 | 2 | `GameUdpPort` u16 | прямой ENet-порт хоста (7777) |
| 114 | 2 | `Flags` u16 | bit0 relay enabled, bit1 in-run, bit2 password required, bit3 dedicated/host-only |
| 116 | 1 | `Players` u8 | 1..4 (включая хоста) |
| 117 | 1 | `MaxPlayers` u8 | 1..4 |
| 118 | 1 | `Phase` u8 | 0 = lobby, 1 = run, 2 = results |
| 119 | 1 | reserved | 0 |
| 120 | 8 | `RunSeed` u64 | seed забега (для отображения/совместимости; не секрет) |

**Строка `LIST` (156 байт):** `id16` (0..15) + `IPv4` (16..19) + `leaseSecondsLeft u32` (20..23) + `RoomInfo` 128 Б (24..151) + `flags u32` (152..155; bit0 = relay available). Константы: `MaxRooms = 64`, `MaxRoomsPerIp = 4`, `MaxBody = 4 + 156×64 ≈ 10 КБ`, `LeaseSize = 48` (id16+secret24+leaseSeconds u32+heartbeatSeconds u32), `AuthSize = 40`, `MaxManifestSize = 1024`.

**Правила/лимиты (как в DPTDOOM2D, с поправкой на Dark Space):**

| Параметр | Значение по умолчанию | Комментарий |
|---|---:|---|
| `bind` | `127.0.0.1` | для VPS — `0.0.0.0` явно |
| `port` | 26000 | каталог |
| `lease-seconds` | 60 | heartbeat 20 с; `Remove` при чистом выходе |
| `max-rooms` / на IP | 64 / 4 | запись 156 Б, LIST ≤ ~10 КБ |
| rate-limit | 60 запросов / 10 с / IP, 512 адресов | bounded-таблица, чистка stale |
| дедлайн запроса | 3000 мс | один общий дедлайн |
| `relay-port` | 26001 | `--relay-port` включает relay |
| `relay-udp-base` / `relay-udp-slots` | 26100 / 8 | по UDP-сокету на активную relay-сессию (26100..26107) |
| `relay-sessions` | 8 | одновременных relay-сессий |
| `relay-guests-per-session` | 3 | хост + 3 гостя = 4 |
| `relay-sessions-per-source` / `relay-per-source` | 2 / 4 | как в референсе |
| `relay-rate` | **262144 Б/с** на сессию (направление) | см. расчёт §11.6; 64 КБ/с из референса мало для 3 гостей |
| `relay-idle-seconds` / `relay-lifetime-seconds` | 120 / 21600 | + отдельный таймаут гостевого UDP-слота (см. §11.4) |
| `guest-slot-idle-seconds` | 15 | сколько relay помнит молчащего гостя до освобождения UDP-слота |
| `host-tunnel-idle-seconds` | 30 | нет фреймов/keepalive от хоста → закрыть туннель и все слоты сессии |

- **Код комнаты** (8 символов base32, 32^8 ≈ 2^40 вариантов) — человекочитаемое приглашение; мастер выдаёт уникальный при регистрации; гость может ввести код, и клиент ищет его в `LIST` (или отдельный `OpResolve` позже). 16-байтовый `id` (32 hex) остаётся машинным ключом relay; в UI можно показывать короткий код + «копировать приглашение» (текст с кодом и адресом мастера). Код действует не дольше lease (60 с без heartbeat).
- **Версия/совместимость:** `Register` отклоняет `ProtocolVersion`/`ContentVersion`, не совпадающие с версией сервера (или сервер принимает любой `ProtocolVersion` от своего диапазона и помечает строку; проще — константа `GameProtocol = 1` для Dark Space, `ContentVersion` сверяет клиент/хост в handshake и показывает в браузере). Хост в handshake всё равно проверяет версию и digest (как `RefuseData` в DPTDOOM2D).

### 11.4. Relay для ENet/UDP — «DS-Relay v1»

#### Почему нельзя просто повторить TCP-прокси

`ENetMultiplayerPeer` — это UDP + собственный протокол ENet (CONNECT/VERIFY_CONNECT, peer index в заголовке, каналы, ACK/retransmit). Если гость подключит `ENetMultiplayerPeer.CreateClient` к TCP-порту relay, он ничего не получит: ENet шлёт UDP-датаграммы. Если relay будет терминировать ENet с обеих сторон, он должен сам играть роль ENet-хоста/клиента и переупаковывать каналы/надёжность — это уже не «тупой прокси» и требует C#-ENet (как в AdHoc) + мост. Наш выбор — **не трогать ENet end-to-end**: relay пересылает UDP-датаграммы как непрозрачные пакеты, а хост-сторона подключается к relay исходящим TCP-туннелем через локальный UDP-мост.

#### Поток данных

```text
Гость (ENet client)                Relay (VPS)                     Хост (Godot)
  ENet-сокет ──UDP──▶ relay :261xx/UDP (порт сессии) ──▶ слот гостя 1..3
                                                    │
   хост-туннель (TCP :26001) ◀── кадры [type=DATA, slot, len, datagram] ── RelayHostBridge
                                                    │
                             RelayHostBridge: локальный UDP-сокет слота → 127.0.0.1:7777
                                                    ▼
                                          ENetMultiplayerPeer.CreateServer (хост)
   обратно: ENet-сервер → UDP-сокет моста → кадр в TCP-туннель → relay → UDP гостю
```

1. Хост стартует игру: `ENetMultiplayerPeer.CreateServer(7777, maxClients: 3, maxChannels: 3, …)`, `SetBindIP("127.0.0.1")` в relay-only режиме (нет запроса firewall) или `*` для прямого+relay.
2. Хост регистрируется на мастере → lease. Если relay включён: TCP к `relay:26001`, `RELAY_HOST(auth40)` → `OK`; после этого по TCP идут только кадры `RelayWire`, **не сырые байты ENet**.
3. Relay держит `waiting[id]`; для каждого гостя, вызвавшего `RELAY_JOIN(id)` (TCP :26001), проверяет `cap guests`, выделяет гостевой **UDP-слот**: отдельный сокет на публичном адресе relay, порт из диапазона `26100 + slotIndex` (фиксированный, заранее открытый в firewall) или из пула `relay-udp-base .. +slots`. Отвечает гостю `OK + udpPort u16`, хосту шлёт кадр `GUEST_JOINED(slot)`.
4. Гость: `ENetMultiplayerPeer.CreateClient(relayHost, udpPort, channelCount: 3, …)`. Первая UDP-датаграмма гостя на этот порт (ENet CONNECT) фиксирует его endpoint за слотом; relay пересылает все последующие датаграммы этого endpoint в туннель кадром `DATA(slot, payload)`. Ответные кадры `DATA(slot, payload)` relay отправляет `SendTo(guestEndpoint)`.
5. Хост-мост: на каждый слот — один локальный UDP-сокет (`UdpClient`, `Connect(127.0.0.1, 7777)`), который шлёт датаграммы локальному ENet-серверу и принимает его ответы. ENet-сервер видит три разных локальных endpoint'а — три полноценных ENet-пира со своими peer index, каналами и надёжностью. `RelayHostBridge` кадрирует датаграммы в туннель и обратно.
6. Таймауты: гостевой слот без датаграмм `guest-slot-idle-seconds` (15 с) → `GUEST_LEFT(slot)` хосту, слот освобождается; ENet сам делает retransmit CONNECT, поэтому 15 с с запасом. Хост-туннель без кадров/keepalive 30 с → relay закрывает сессию и слоты. `Remove`/истечение lease → закрываются туннель, UDP-слоты, ожидающие каналы.
7. Прямой путь остаётся: локальный ENet-сервер слушает `*:7777`; если у хоста проброшен порт/UPnP, гости могут подключаться напрямую и не занимать relay-слоты. Гость пробует прямой адрес (из `LIST`) 3–5 с, затем relay.

#### Формат кадров хост-туннеля (`RelayWire`)

```text
[type u8][slot u8][len u16 LE][payload len байт]   // max payload 1500 (ENet MTU 1392)
type 1 = DATA (datagram в направлении host<->guest)
type 2 = GUEST_JOINED (slot; payload пусто)
type 3 = GUEST_LEFT   (slot; payload: причина u8)
type 4 = PING/PONG    (keepalive; раз в 5 с)
```

- TCP-туннель надёжен и упорядочен, датаграммы ENet маленькие (≤ ~1400 Б); `NoDelay = true`. Возможный head-of-line на участке хост↔relay при потерях TCP: это компромисс, приемлемый при 20–32 КБ/с на гостя; если измерения покажут лаг — заменить хост-туннель на UDP с keepalive/подтверждениями (тот же формат кадров).
- Гостевые UDP-порты: **фиксированный диапазон** (например, 26100–26107 на 8 сессий) → в firewall VPS одно правило на диапазон; если сессий больше `slots`, `REGISTER`/`RelayHost` получает `Capacity` (как `relay-sessions`).

#### Почему не одноранговый «UDP hole punching» как основной путь

Резервирование/проброс через relay гарантирует связь при symmetric NAT/CGNAT; hole punching можно добавить позже как оптимизацию (relay сообщает публичные endpoint'ы обеих сторон, обе шлют ENet-датаграммы друг другу; если NAT позволяет — ENet соединится напрямую). В MVP не усложнять.

### 11.5. Интеграция с существующим кодом Dark Space

**Что остаётся как есть:**
- `LoopbackTransport` + `IMessageTransport` + `GameServer` + `GameClient` + `MessageCodec`/`CommandCodec` — локальный хост и unit/integration-тесты (`MultiplayerLoopbackIntegrationTests`). Локальный игрок хоста по-прежнему подключается через loopback-пару и получает тот же authoritative-поток.
- `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden v5 — не трогаем. Сетевой `NetSnapshot` — отдельный DTO (см. `friendslop-runs-tech.md` §3.3).

**Что добавляется:**
1. **Core (`src/Core/Network`):**
   - ссылка на `DarkSpace.Net.Protocol` (DSMP DTO/клиент) — или исходники в `src/Core/Network/Master` (как удобнее по структуре решения);
   - `RelayHostBridge` (BCL): TCP-туннель к relay + до 3 локальных UDP-сокетов; события `GuestJoined(slot)`, `GuestLeft(slot)`, `DatagramReceived(slot, bytes)` не нужны наружу — мост сам гоняет датаграммы между туннелем и `127.0.0.1:7777`;
   - `OnlineSession`/`RunConnectionPlan`: состояние, таймауты, выбор direct/relay, хранение lease/roomCode/id; без Godot-типов, чтобы тестировать в xUnit;
   - тонкий ENet-адаптер живёт в Godot-слое (`GodotEnetServer`/`GodotEnetClient` + `EnetTransportAdapter`), превращающий `ENetMultiplayerPeer` + `SceneMultiplayer.SendBytes`/`PeerPacket` в `WirePacket`/команды/снапшоты (план из `friendslop-runs-tech.md` §3).
2. **Godot-слой (`src/Network/...`, autoload `RunSession`):**
   - `HostOnlineAsync(roomName, maxPlayers)`: `GameServer` + `RunSimulation` → `ENetMultiplayerPeer.CreateServer` → `MasterClient.Register` (в `Task.Run`, результат через `CallDeferred`/потокобезопасную очередь) → `RelayHostBridge.Start(lease, relayHost, relayPort)` (если relay доступен; не блокирует игру при ошибке мастера — direct остаётся) → UI показывает код комнаты и статус (`DIRECT/RELAY`, `1/4`);
   - фоновый heartbeat (`Task`/таймер каждые 20 с: `Heartbeat`, при смене состава/фазы — `Update`; при выходе — `Remove` и `RelayHostBridge.Stop`);
   - `JoinByCodeAsync(code)`: `MasterClient.List` → найти комнату → сохранить `id`, `direct endpoint`, `relayAvailable`; (1) `ENetMultiplayerPeer.CreateClient(hostIP, GameUdpPort)` с таймаутом 3–5 с; (2) при неудаче и `relayAvailable` → `MasterClient.RelayJoin(host, port, masterPort, id)` → `{udpPort}` → `CreateClient(relayHost, udpPort)`; (3) handshake/лобби;
   - `JoinDirectAsync(ip, port)` — LAN/ручной ввод, без мастера;
   - `ReconnectAsync()`: при обрыве ENet — тот же план (direct или заново `RelayJoin` по сохранённому `id`), в handshake `ResumeToken`; 30–60 с; при неудаче — выход в меню.
3. **`GameServer`/протокол игры** (по `friendslop-runs-tech.md`, здесь только точки стыковки):
   - `GameServer` должен принимать `AddConnection(playerId, transport)` для удалённых слотов 2..4 (сейчас `AddConnection` шлёт снимок сразу; при handshake/лобби это надо отложить до старта рейса); `BroadcastSnapshot` — один раз захватить и закодировать `NetSnapshot`, разослать всем; итерация по копии словаря, ошибки `Send` → удаление соединения через очередь;
   - handshake по ENet-каналу 0 (reliable): `JoinRequest{ProtocolVersion u16, ContentVersion u32, ContentDigest16, nick, password?, ResumeToken u64?}` → `JoinAccept{slot u8, RunSeed u64, RunIndex u16, SnapshotHz u8, Players[]}` / `JoinReject{code u8, reasonUtf8}`; коды отказа как в DPTDOOM2D: 1 версия, 2 мест нет, 3 пароль, 4 бан, 5 занято, 6 данные/контент;
   - лобби: `LobbyState`, `Ready`, `StartRun` (хост), `Pause`, `Results`; в референсах лобби нет — берём из нашего плана;
   - в игре: канал 0 `Reliable` — команды (`CommandBatch`), чат, ping/pong, события; канал 1 `UnreliableOrdered` — `NetSnapshot` 20 Гц (full → позже дельта); канал 2 `Reliable` — keyframes (join/reconnect/смена системы);
   - time sync/ping: `Ping{nonce u32, clientSendMs u32}` → `Pong{nonce, clientSendMs, serverTick u32, serverTimeMs}` раз в 1–2 с; RTT = `now - clientSendMs`; для интерполяции — оценка `serverTick` по `Pong` + смещение (медиана/EMA последних 5–7 замеров);
   - reconnect: у хоста `slotTokens[slot]` (64-битный токен в `JoinAccept`, как в DPTDOOM2), слот резервируется 30–60 с; вернувшийся шлёт `ResumeToken` → хост принимает тот же слот и сразу шлёт keyframe `NetSnapshot` на канал 2; для relay-гостя клиент заново вызывает `RelayJoin(id)` и подключается к тому же UDP-порту сессии (relay-слот мог освободиться по idle 15 с — тогда это новый слот, но тот же `id` сессии; хост всё равно сопоставляет игрока по `ResumeToken`); если не вернулся — слот освобождается/помечается «нет связи» в lobby state, для общего корабля игрок просто исчезает/становится неактивным (решение геймдизайна, не сети).

**Важно про потоки Godot:** все вызовы `ENetMultiplayerPeer`/`SceneMultiplayer` — только в главном потоке (`_Process`, `CallDeferred`). `MasterClient`, `RelayHostBridge` (TCP/UDP + фоновые потоки/`Task`) — вне главного потока; результаты передачи в UI/игровой цикл через потокобезопасную очередь, опрашиваемую в `_Process`. `LoopbackTransport` не потокобезопасен — не вызывать из фоновых потоков.

### 11.6. Бюджет трафика и лимиты relay для Dark Space

- По `friendslop-runs-tech.md`: полный бинарный `NetSnapshot` ~1,0–1,6 КБ при 20 Гц → **20–32 КБ/с на гостя**; три гостя → **60–96 КБ/с** от хоста вниз + команды/чат ~1–3 КБ/с вверх. Дельта позже: 150–400 Б → 3–8 КБ/с на гостя.
- `relay-rate` по умолчанию 64 КБ/с из DPTDOOM2/2D **мал** для хоста с тремя гостями (суммарно в одном направлении туннеля). Ставить **262144 Б/с на сессию** (2 Мбит/с, с запасом на ключевые кадры/всплески) и считать лимит на сессию (а не на пару) или отдельно для хост-туннеля.
- 8 relay-сессий × 2 Мбит/с ≈ 16 Мбит/с — обычный VPS справится; на слабом канале уменьшить `relay-sessions`.

### 11.7. Безопасность и ограничения (осознанно)

- **Нет шифрования.** ENet в Godot не шифрует; relay видит открытые UDP-датаграммы (как мастер DPTDOOM видит TCP-поток). Пароль комнаты идёт в handshake открытым текстом; это защита от случайных людей, не от прослушивания. В UI/доках не называть это шифрованием. Позже: DTLS/`ENet`-шифрование или Noise/Curve25519-обёртка на уровне `WirePacket`, либо туннель через VPN/ZeroTier.
- **Relay не аутентифицирует гостя** кроме 128-битного `id` сессии (приглашение = capability); `RelayJoin` по id выдаёт UDP-порт сессии. Кто узнал id — может занять гостевой слот (до 3). Пароль комнаты проверяет хост в handshake до выдачи слота. Не публиковать id/код в открытых местах.
- **Хост-туннель** аутентифицируется lease (id16 + secret24) и привязкой к IP регистрации; `RelayHost` переподключается только с тем же IP.
- **Bans/allowlist** — по TCP source IP на каталоге и relay-host; для гостей relay реальный IP гостя виден relay (UDP endpoint), но не хосту. Мастер может банить/лимитировать по IP гостевых UDP-пакетов.
- **DoS-поверхность:** bounded rate-limit каталога (60/10 с, 512 адресов), лимит записей (64, 4 на IP), лимит relay-сессий/слотов/каналов, ограничение размера кадра (≤ 1600 Б на DATA-кадр, иначе закрыть туннель), таймауты на handshake (3 с), `guest-slot-idle` (15 с), `lifetime` (6 ч).
- **Single point of failure:** мастер недоступен → хост всё равно может хостить напрямую (LAN/IP) и не должен падать; relay недоступен → direct path; при relay--only без мастера — понятная ошибка.
- **IPv4-only** в дизайне референса (IP в 4 байтах, правила CIDR IPv4). Для Dark Space в MVP оставить IPv4; при необходимости IPv6 — расширить строку (флаг семейства + 16 байт) или отдельный `LIST`-формат версии 2.
- **Хост ушёл — игры нет** (host migration не делаем); 2–4 друга, один корабль.

### 11.8. Конфиг и запуск (локально и на VPS)

**Дефолтные порты Dark Space:**

| Что | Порт | Протокол | Открывать снаружи |
|---|---|---|---|
| Каталог (мастер) | 26000 | TCP | на машине мастера/relay (VPS) |
| Relay host-туннель (и `RELAY_JOIN` после redirect) | 26001 | TCP | на VPS |
| Relay гостевые UDP-порты сессий | 26100–26107 (по одному на активную сессию) | UDP | на VPS |
| Прямой ENet-хост | 7777 | UDP | только у хоста без relay (LAN/проброс/UPnP) |
| LAN-discovery (позже) | 7778 | UDP broadcast | только LAN |
| Порты DPTDOOM / DPTDOOM2D (не пересекаются) | 25135/25136/5029, 25145/25146/5041 | TCP | — |

**Пример `master.cfg`:**

```ini
bind=0.0.0.0
port=26000
lease-seconds=60
log=darkspace-master.log
log-events=on
rate-limit-requests=60
rate-limit-window-seconds=10
rate-limit-addresses=512
# allowlist=allow.txt
# banlist=bans.txt
# access-mode=open
relay=on
relay-port=26001
relay-udp-base=26100
relay-udp-slots=8
relay-sessions=8
relay-guests-per-session=3
relay-sessions-per-source=2
relay-per-source=4
relay-rate=262144
relay-idle-seconds=120
relay-lifetime-seconds=21600
guest-slot-idle-seconds=15
host-tunnel-idle-seconds=30
```

**Локальная разработка:**

```powershell
# 1. Сервер (без прав администратора, только loopback)
dotnet run --project src/Server/DarkSpace.Master -c Debug -- --bind 127.0.0.1 --port 26000 --relay --relay-port 26001 --relay-udp-base 26100 --log master.log
# или опубликованный exe:
#   darkspace-master.exe --bind 127.0.0.1 --port 26000 --relay --log master.log

# 2. Игра: хост (в редакторе/через tools/run-game.cmd) с параметрами
#    --online --host --master 127.0.0.1:26000 --room "Тестовый забег"
# 3. Второй экземпляр: --online --join-code <КОД> --master 127.0.0.1:26000
#    (или --join-direct 127.0.0.1:7777)
```

**VPS / публичный сервер (Linux):**

```bash
dotnet publish src/Server/DarkSpace.Master -c Release -r linux-x64 --self-contained true -p:PublishSingleFile=true -o /opt/darkspace
# /opt/darkspace/master.cfg с bind=0.0.0.0
# firewall: TCP 26000, TCP 26001, UDP 26100:26107
```

```ini
# /etc/systemd/system/darkspace-master.service
[Unit]
Description=Dark Space master + relay
After=network-online.target

[Service]
ExecStart=/opt/darkspace/darkspace-master --config /opt/darkspace/master.cfg
Restart=always
RestartSec=3
User=darkspace
WorkingDirectory=/opt/darkspace
LimitNOFILE=4096

[Install]
WantedBy=multi-user.target
```

- Windows-хостинг: `New-NetFirewallRule` (TCP 26000, 26001; UDP 26100–26107) или скрипт `tools/firewall.ps1` по образцу DPTDOOM2D; запуск через `darkspace-master.exe --bind 0.0.0.0 …` / NSSM как служба. Если сервер дома за роутером — проброс на роутере TCP 26000, 26001 и UDP 26100–26107 на машину с мастером; DNS `play.dartpower.xyz` → внешний IP.
- Клиент по умолчанию: `play.dartpower.xyz:26000` (в настройках можно сменить на `127.0.0.1:26000`).
- Обратный прокси (nginx) не нужен: raw TCP/UDP; TLS на уровне приложения нет (см. §11.7).
- Логи: `master.log` (старт, регистрации, relay-события, предупреждения); `log-events=off` для публичного продакшена, если LIST-строки шумят.

### 11.9. Стратегия локального E2E-тестирования

1. **Unit (xUnit, без Godot):**
   - `MasterProtocol`: round-trip id ↔ hex (32 символа, регистр, мусор), `RequestLength`/`HeaderError` для всех op, границы размеров (как `RelayProtocolTest` в DPTDOOM2);
   - `RoomInfo.Validate`: имя/код/порт/игроки/фаза/версия/резервные нули;
   - `SessionDirectory`: register → conflict по (IP,port) → capacity при 4/IP и 64 всего → renew/remove/unauthorized (чужой IP/токен) → prune по времени → manifest publish/fetch → `RoomCode` уникален;
   - `MasterConfig`: дефолты, диапазоны, CLI-перекрытие, `AddressRule` (CIDR, until, lifts);
   - rate limiter: 60/10 с, bounded-таблица;
   - `RelayWire`: encode/decode, лимит длины, неизвестный type;
   - `RelayHostBridge` против фейкового UDP-эха (без Godot): датаграммы slot 1..3 ходят байт-в-байт в обе стороны, переживают перестановку/потерю TCP нет (TCP надёжен), корректно закрываются при `GUEST_LEFT`/стопе.
2. **Integration (in-process, реальные сокеты, свободные порты):**
   - поднять `MasterServer` + `RelayService` на свободных портах (поддержать `--port 0` или брать свободный порт как `relay-test.ps1`), клиентом `MasterClient` зарегистрировать комнату, получить lease/code, список, heartbeat, remove;
   - `RelayHost` (тестовый клиент) + `RelayJoin` (второй клиент) → получить `udpPort`; UDP-клиент шлёт «датаграммы» → хост-туннель получает кадры `DATA` с тем же slot и payload; обратно — байт-в-байт; проверить `guest-slot-idle`, `lifetime`, `relay-sessions`, лимит гостей, `RelayJoin` без хоста → `Conflict`, `Remove` → закрытие слота.
3. **Headless Godot E2E (скрипт `tools/net-e2e.ps1` по образцу `DPTDOOM2D/tools/relay-test.ps1`):**
   - master (реальный exe) → headless-хост (`--headless --online --host --master 127.0.0.1:<p> --relay`) → дождаться в логе `session id`/`room code` → headless-гость (`--headless --online --join-code … --force-relay` или без прямого адреса) → дождаться `connected as player 2` → оба играют N секунд → сверить хеш/тик (`State@N` или digest `NetSnapshot`) у обоих; в логе гостя — `VIA RELAY`; без `DESYNC`/ошибок;
   - вариант «direct»: хост без `--relay`/с прямым портом, гость `--join-direct 127.0.0.1:7777` (этот же путь в LAN);
   - fallback: хост с relay, гостю дать заведомо недоступный прямой адрес + `relay-session` → убедиться, что после таймаута direct он уходит в relay и подключается;
   - отказ мастера на старте хоста: без relay-режима хост всё равно поднимает прямой сервер; с relay — внятная ошибка;
   - убить процесс хоста без `Remove` → в течение ≤ lease (60 с) строка исчезает из `LIST`, UDP-слоты/туннель закрыты, гостя уведомляет ENet-disconnect; повторить с коротким `--lease-seconds 3` для быстрого теста;
   - reconnect: разорвать гостевой UDP-поток (или закрыть relay) → хост держит слот, гость переподключается по `id`/токену, получает keyframe и продолжает; проверить, что хост не выдал слот второму.
4. **Задержка/джиттер:** прокси с задержкой на TCP-туннеле (адаптировать `DPTDOOM2/tools/latency-proxy.ps1`) → проверить, что 20 Гц интерполяция и таймауты (15 с слот, 30 с туннель) не срабатывают ложно; замерить трафик (должен укладываться в §11.6).
5. **CI:** в `build-and-test` добавить шаги: `dotnet test` для новых unit/integration-тестов; старт мастера на временных портах; headless E2E (Windows-раннер, Godot из `tools/godot-path.txt`); загрузка логов при падении. Не использовать фиксированные `sleep` — только polling логов/сокетов с дедлайном (как в тестах DPTDOOM2D).

### 11.10. Этапы внедрения (соответствуют `friendslop-runs-tech.md`, но с master/relay внутри)

| Этап | Содержимое | Зависимости |
|---|---|---|
| 0 | `DarkSpace.Net.Protocol` (DSMP DTO/кодеки) + unit-тесты | нет |
| 1 | `darkspace-master`: каталог + `RoomInfo` + lease/heartbeat/update/remove + `MasterClient` + конфиг/логи; unit+integration тесты | 0 |
| 2 | ENet-транспорт в игре + handshake/лобби/ready/start + `RunServer`/`RunClient` 20 Гц (см. `friendslop-runs-tech.md` Phase 0–1) | существующий Core |
| 3 | Relay: `RelayService` (UDP-слоты + TCP host-туннель) + `RelayHostBridge` + клиентский failover direct→relay; headless E2E через relay | 1, 2 |
| 4 | UI комнаты/браузер в Godot: создать, код приглашения, список, ping, статус relay/direct, ошибки; `Presence`-heartbeat и `Update` состава/фазы | 1–3 |
| 5 | Reconnect с resume-токеном и keyframe; late-join/keyframe по необходимости; полировка лимитов/логов/деплой | 3, 4 |

---

## 12. Риски и как их закрывать

| Риск | Вероятность/эффект | Митигация |
|---|---|---|
| TCP host-туннель даёт head-of-line задержку при потерях на участке хост↔relay | средняя/средний | `NoDelay`, малый объём (≤ 100 КБ/с), замеры через latency-proxy; при жалобах — UDP-туннель с keepalive (формат кадров тот же) |
| `relay-rate` 64 КБ/с из референса душит хост с 3 гостями | высокая/средний | дефолт 256 КБ/с на сессию; лимит по направлению/сессии; замер реального `NetSnapshot` |
| GPLv2+ код DPTDOOM2/2D и MIT Dark Space | высокая/юридический | не копировать файлы дословно; писать свой код по мотивам; либо владелец явно перелицензирует свои файлы / оформит совместимость; AdHoc-код не тащить без ясной лицензии |
| Godot ENet API нельзя вызывать из фоновых потоков | высокая/высокий | все ENet-вызовы в `_Process`/`CallDeferred`; master/relay-клиент и мост — в потоках/`Task`, обмен через потокобезопасную очередь |
| Гости relay не аутентифицированы на UDP-слоте (кто первый занял слот) | средняя/средний | id 128 бит как capability, лимит 3 гостя, пароль комнаты в handshake, лог relay; позже — короткоживущий UDP-тикет |
| Нет шифрования трафика | высокая/средний | явно писать в UI/доках; не передавать секреты; опционально VPN/будущий DTLS |
| Мастер — SPOF | средняя/низкий | heartbeat не фатален; direct-режим без мастера; lease 60 с; `Remove` при выходе |
| Windows firewall у хоста/на VPS | высокая/низкий | relay-only хост слушает 127.0.0.1 (нет запроса); скрипт firewall для VPS/direct; диапазон UDP-портов фиксирован |
| Свободные порты/ TIME_WAIT в тестах | средняя/низкий | выбирать свободные порты, как в `relay-test.ps1`; не переиспользовать порт сразу после падения |
| IPv6 / несколько сетевых интерфейсов | низкая/низкий | MVP IPv4; явный `--bind`, документировать |
| Расхождение версий/контента | средняя/средний | `ProtocolVersion`/`ContentVersion`/`ContentDigest` в `RoomInfo` + проверка в handshake (коды отказа как в DPTDOOM2D) |
| Хост «завис»/ушёл | средняя/низкий | ENet timeout + relay idle (15/30 с); хост при выходе шлёт `Remove`/закрывает туннель; клиент показывает понятную ошибку |

---

## 13. Быстрая шпаргалка по референсу (для реализации)

- **DPTDOOM2D Master/Shared** — копировать *структуру идей*: `MasterProtocol` (16-байтовый header, ops 1..7, статусы 0..5, `IdToHex/IdFromHex`), `MasterSessionInfo` (фикс. запись + `Validate`), `MasterClient` (общий дедлайн, redirect once, `RelayLink`), `SessionDirectory` (128 слотов, lease id16+token24, prune, manifest), `MasterServer` (drain-before-reply, rate-limit, ban/allow), `RelayService` (waiting map, lease-bound, `Poll(0)`, квоты, pump с half-close, rate-shaping, redirect), `MasterConfig` (key=value + CLI + `AddressRule` с лифтами).
- **DPTDOOM2** — брать *флоу и UX*: `Presence` (heartbeat/Remove), `StartRelayHost` (цикл + `awaitingResume`), direct-first→relay fallback, reconnect-диалеры и resume-токены, сервер-браузер с TCP-пингами, тестовые скрипты (`test-master.ps1`, `test-relay.ps1`, `test-master-allow.ps1`, `latency-proxy.ps1`).
- **AdHoc** — держать в уме как готовый C#-ENet (`Net/Enet/*`, `EnetListener`, `EnetStream`) и `docs/RELAY-UDP.md`, если понадобится ENet-терминирующий сервер; для текущего плана не обязателен.
- **Ключевое отличие Dark Space:** relay должен переносить **UDP-датаграммы ENet**, а не TCP-байты: хост-туннель TCP (`RelayWire`) + локальный UDP-мост на хосте + отдельный публичный UDP-порт relay на сессию для гостей. Всё остальное (каталог, lease, redirect, квоты, лимиты, allow/ban, Presence) переносится из DPTDOOM2D/DPTDOOM2 почти один в один — своим кодом и под MIT/решением владельца по лицензии.
