# Референс: ENet и relay/NAT-обход в проекте AdHoc

Исследование sibling-проекта `E:\_DPT_Projects_E\_Harness\AdHoc` (DPT.PSP AdHoc Server, коммит
`207d3e4` «feat: accept the PPSSPP 2.0 UDP/ENet transport», 2026-12-13) на предмет транспорта
ENet, структуры мастер/релей-сервера, NAT-обхода и E2E-тестов. Исходники AdHoc не изменялись.

## 1. Короткие выводы

- **Готовой NuGet-библиотеки, native `enet.dll` и P/Invoke в AdHoc нет.** ENet — это собственный
  порт протокола ENet 1.3 на чистом C# (C# 4, .NET Framework 4.0, только BCL: `System`,
  `System.Core`, `System.Xml`), без NuGet/MSBuild (`build.cmd` собирает `csc.exe`).
- Порт лежит в `src/AdHocServer/Net/Enet/*.cs` (~3.8 тыс. строк, ~164 КБ) и пригоден и для
  сервера, и для клиента (`EnetTest` поднимает оба конца в одном процессе).
- AdHoc использует ENet **не для игры напрямую**, а как второй транспорт для двух уже
  существовавших протоколов PPSSPP: control-протокола `SceNetAdhocctl` (порт 27312) и релея
  `aemu_postoffice` (порт 27313). UDP/ENet слушает **тот же номер порта**, что TCP; пир ENet
  заворачивается в `EnetStream : Stream`, и существующий потоковый код сессий не меняется.
- «Мастер» в AdHoc — это бинарный control-сервер (room/group discovery, LOGIN/CONNECT/SCAN,
  heartbeat PING), а не HTTP. HTTP (44501 public / 44502 admin) — только доски статуса и
  админка. WebSocket нет.
- **STUN/ICE/punch-through в AdHoc отсутствует.** Control-сервер лишь отдаёт пирам IP, который
  видит у TCP-соединения; прямой P2P идёт напрямую UDP, а при NAT hairpin/CGNAT/strict NAT
  используется релей: **обе стороны (и игроки, и хост) подключаются наружу к релею**, поэтому
  NAT перестаёт иметь значение. Hairpin-источники (совпадение с шлюзом) детектируются по
  `NetworkInterface` и подсвечиваются в админке; смешение «кто-то в relay, кто-то в P2P» ловится
  как `hint` — такие игроки друг друга не видят.
- Протокол релея PSP-специфичен (INIT 24 байта, PDP/PTP-кадры, MAC/port rewriting, port offset
  10000). Его **нельзя переносить в Dark Space байт-в-байт**, но архитектура (outbound-only туннель,
  таблица сессий, hairpin-детект, лимиты, E2E-подход) переносится напрямую.

## 2. Что именно используется как ENet

| Вопрос | Ответ в AdHoc |
|---|---|
| Библиотека | Свой порт ENet 1.3 на C# (`namespace Dpt.AdHoc.Net.Enet`) |
| NuGet / PackageReference | нет |
| Native DLL / P/Invoke | нет; `EnetHost` использует `System.Net.Sockets.Socket` (UDP) напрямую |
| Референсы для сверки | `refs/enet` (upstream ENet 1.3.18, MIT), `refs/aemu_postoffice` (клиент PPSSPP 2.0; амальгама `ext/enet/enet.h` v2.7.0, GPLv3) — только как эталон wire-формата |
| Целевой рантайм | .NET Framework 4.0+, `LangVersion 4`, сборка `c:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` |
| Лицензия кода | Заголовок `EnetProtocol.cs`: значения протокола взяты из ENet (MIT), «The C# code below is ours»; отдельного `LICENSE` в корне AdHoc нет — перед копированием в Dark Space уточнить у владельца |

Файлы:

| Файл | Строк | Роль |
|---|---:|---|
| `src/AdHocServer/Net/Enet/EnetHost.cs` | 2206 | UDP-сокет, слоты пиров, service loop, handshake, очереди, ретрансмит, фрагментация, таймауты |
| `src/AdHocServer/Net/Enet/EnetPeer.cs` | 826 | Состояние пира, каналы, окна, RTT |
| `src/AdHocServer/Net/Enet/EnetProtocol.cs` | 570 | Константы, big-endian (де)сериализация команд/заголовков |
| `src/AdHocServer/Net/Enet/EnetPacket.cs` | 104 | Payload + флаги (`Reliable`, `Unsequenced`, …) |
| `src/AdHocServer/Net/Enet/EnetEvent.cs` | 53 | `EnetEventType`: `None/Connect/Disconnect/Receive/Timeout` |
| `src/AdHocServer/Net/Enet/EnetLog.cs` | 57 | Хук логирования `EnetLog.Sink`, без зависимостей от сервера |
| `src/AdHocServer/Net/EnetListener.cs` | 261 | Один `EnetHost` на порт, pump-поток, события `SessionOpened/SessionClosed` |
| `src/AdHocServer/Net/EnetStream.cs` | 250 | `Stream` поверх ENet-пира для переиспользования TCP-кода сессий |
| `src/EnetTest/EnetTest.cs` | 580 | Автономный loopback-тест ENet (47 проверок) |
| `src/EnetE2E/EnetE2E.cs` | 554 | E2E-клиент к реальному серверу (34 проверки) |

Сознательно **не реализовано** (отключено и в клиенте PPSSPP): сжатие, контрольные суммы,
bandwidth throttling, zero-copy `NO_ALLOCATE`. Только IPv4 (`AddressFamily.InterNetwork`).

## 3. API ENet-порта и паттерны использования

### 3.1 `EnetHost` (основной API)

```csharp
var host = new EnetHost(peerCount: 1024, channelLimit: 1, incomingBandwidth: 0, outgoingBandwidth: 0);
host.Start(new IPEndPoint(IPAddress.Any, 27313));   // сервер; клиент: host.Start(null) — сокет без bind, как enet_host_create(NULL,...)
EnetPeer peer = host.Connect(remote, channels: 1);  // клиент (нужен свободный слот)
host.Send(peer, data, offset, count, channel: 0, reliable: true);   // SEND_RELIABLE / фрагмент
host.Send(peer, data, offset, count, channel: 0, reliable: false);  // SEND_UNSEQUENCED
host.SendUnreliable(...);  // SEND_UNRELIABLE (sequenced)
host.SendPacket(peer, ..., EnetPacketFlags.Reliable | ...);
host.Service(); / host.TryPoll(out EnetEvent e); / host.Poll(); host.Flush();
host.Disconnect(peer, now: true);  // DISCONNECT / DISCONNECT|UNSEQUENCED
host.SetPeerTimeout(peer, limit, minMs, maxMs); host.SetPeerPingInterval(peer, ms);
```

- Потокобезопасность: публичные методы берут внутренний `lock (_sync)`; `EnetListener` дергает
  `TryPoll` из одного pump-потока.
- `TryPoll`/`Poll` неблокирующие (аналог `enet_host_service(host, &e, 0)`); `Flush` отправляет
  накопленное (аналог `enet_host_flush`). Очередь событий ограничена 256.
- `Start()` создаёт `Socket(InterNetwork, Dgram, Udp)`, ставит `Broadcast=true`, буферы
  приёма/передачи 256 КБ, `Blocking=false`. Приём — `ReceiveFrom` до 256 датаграмм за проход.

### 3.2 `EnetListener` и `EnetStream` (интеграция в сервер)

- `EnetListener(maxPeers)` создаёт `new EnetHost(maxPeers, 1, 0, 0)` (один канал — как PPSSPP).
- `Start(bind, port, name)` биндит UDP и запускает фоновый поток `PumpLoop`: цикл
  `while (_running) { while (_host.TryPoll(out e)) { Dispatch(e); if (++burst >= 256) break; } if (burst>0) _host.Flush(); if (!busy) Thread.Sleep(1); }`.
- События `SessionOpened` / `SessionClosed` приходят **на pump-потоке**; обработчик админа
  (баны, лимиты, `maxUsersPerIp`, `maxSessions`) зеркалит TCP-accept и при отказе вызывает
  `stream.Close("limit")`.
- `EnetStream : Stream`:
  - `Read` ждёт до `ReadWaitMs = 1000` мс, затем бросает `IOException` с внутренним
    `SocketException(SocketError.TimedOut)` — ровно та форма, которую уже понимает TCP-сессия;
    возвращает 0 только при уходе пира (EOF).
  - `Write` шлёт **один reliable ENet-пакет на канал 0** (ENet сам режет на фрагменты > MTU);
    клиент склеивает пакеты в поток, поэтому границы пакетов не значимы.
  - Очередь приёма ограничена `MaxQueuedBytes = 4 МБ` → закрытие с причиной `rx-overflow`.
  - `Close(reason)` шлёт `host.Disconnect(peer, now: true)` и снимает поток с учёта.
- Ошибка bind UDP не фатальна: лог `WARN` и сервер продолжает работать по TCP.

### 3.3 Константы и тайминги (совпадают с ENet 1.3)

| Параметр | Значение | Константа |
|---|---|---|
| MTU по умолчанию / min / max | 1392 / 576 / 4096 | `HostDefaultMtu`, `MinimumMtu`, `MaximumMtu` |
| Макс. payload без фрагментации | 1364 = MTU − 4 − 24 | — |
| Окно надёжности | 65536 (min 4096) | `MaximumWindowSize`, `MinimumWindowSize` |
| Каналы | 1..255 (в listener — 1) | `MinimumChannelCount` / `MaximumChannelCount` |
| Слотов пиров | 1..4095 (`0xFFF` — «нет пира») | `MaximumPeerID` |
| Макс. размер пакета / waiting data | 32 МиБ / 32 МиБ | `HostDefaultMaximumPacketSize` |
| Команд в датаграмме | до 32 | `MaximumPacketCommands` |
| Фрагментов в блоке | до 1 048 576 | `MaximumFragmentCount` |
| Начальный RTT / RTO | 500 мс / 500 мс, `RTO *= 2` на ретрансмит | `PeerDefaultRoundTripTime` |
| Таймаут пира | `limit=32` (`2^(attempts-1) >= 32`), `min=5000`, `max=30000` мс | `PeerTimeoutLimit/Minimum/Maximum` |
| Ping-интервал | 500 мс | `PeerPingInterval` |
| Throttle | interval 5000, accel 2, decel 2 (эхо в handshake) | `PeerPacketThrottle*` |
| Буферы сокета | 256 КБ | `HostReceiveBufferSize` / `HostSendBufferSize` |

Формат на проводе (подробная спецификация — `AdHoc/docs/RELAY-UDP.md`): заголовок пакета
2 или 4 байта big-endian (`peerID | SENT_TIME | sessionID`), команды `ACK(1) CONNECT(2)
VERIFY_CONNECT(3) DISCONNECT(4) PING(5) SEND_RELIABLE(6) SEND_UNRELIABLE(7) SEND_FRAGMENT(8)
SEND_UNSEQUENCED(9)`, флаги `0x80 ACK`, `0x40 UNSEQUENCED`. Первый пакет CONNECT от клиента:
`8F FF 82 FF 00 01 ...` (проверяется в Wireshark). Клиент PPSSPP ждёт handshake жёстко 5 с.

## 4. Как устроены «мастер», control и релей в AdHoc

Один процесс `AdHocServer.exe`, порты и потоки:

| Порт / протокол | Назначение | Настройки `config.ini` |
|---|---|---|
| 27312 TCP + 27312/UDP (ENet) | Control `SceNetAdhocctl`: LOGIN(144 B), CONNECT(9), DISCONNECT, SCAN, CHAT, PING | `server.adhocPort`, `server.adhocPortFallbacks=27313,27314`, `server.udpEnabled=true` |
| 27313 TCP + 27313/UDP (ENet) | Релей `aemu_postoffice` (пересылка байт) | `relay.enabled`, `relay.port`, `relay.udpEnabled`, `relay.udpMaxPeers=1024` |
| 44501 TCP (HTTP) | Публичная read-only доска: `/api/status`, `/api/games`, `/api/history`, `/api/health`, `/status.xml`, `/data.json` (фид для PPSSPP), `/api/visit`, `/api/chat*` | `web.publicPort`, `web.publicPortFallbacks`, `web.publicBind=0.0.0.0` |
| 44502 TCP (HTTP) | Админка LAN-only: `/api/auth` (salt), далее подпись HMAC + шифрованный конверт; `/api/logs`, `/api/bans`, `/api/kick`, `/api/reload` | `web.adminPort`, `web.adminBind=0.0.0.0`, `web.adminPrivateOnly=true`, `web.adminToken` |

- Control-протокол: бинарный, packed, без шифрования/сжатия; пакеты без framing-заголовка
  (длина по опкоду). Группа = 8-символьное имя комнаты внутри product code (игры); при
  CONNECT сервер рассылает пирам ник/MAC/IP, новичку — `CONNECT` по каждому пиру и последним
  `CONNECT_BSSID` (MAC основателя). SCAN отдаёт список групп игры. Сервер не отвечает на LOGIN.
- Heartbeat/таймауты: PING `0x00` раз в ~2 с, `server.userTimeoutSec=25`, `sessionMaxHours=12`,
  `emptyGameTtlMin=15`, `maxUsers=256`, `maxUsersPerIp=16`, `maxFailedLoginsPerIp=20` → бан 120 с.
- NAT: прямой P2P — пиры сами шлют UDP друг другу по IP из лобби. Релей — **исходящие TCP/UDP
  соединения обеих сторон к 27313** (`A → relay ← B`), «как в DPTDOOM2 relay». Релей не знает
  игру: байты кадров непрозрачны. Hairpin-детект: источник входа совпал со шлюзом машины →
  предупреждение + чип `hairpin` + подсказка включить релей. Mixed relay/P2P ловится через
  10 с после создания группы (не чаще раза в 2 мин) → событие `hint`.
- `tools/firewall.cmd|ps1` добавляет правила отдельно для TCP и UDP (27312/udp, 27313/udp):
  правило TCP не покрывает ENet-клиентов.

## 5. Протокол релея `aemu_postoffice` (27313)

Little endian, `#pragma pack(1)`. Один postoffice-сокет = одна сессия (у игрока 5–10 сессий с
разных UDP-портов одного IP; ключ пира — IP+порт). По ENet поток байт идентичен TCP.

```
INIT (24 B): int32 type | src[8] | u16 sport | dst[8] | u16 dport
  type: 0 PDP, 1 PTP_LISTEN, 2 PTP_CONNECT, 3 PTP_ACCEPT, 4 PDP_UNRELIABLE
PDP (обе стороны):    dstMac[8] | u16 dport | u32 size | payload[size]   (14 + size)
PTP_LISTEN  S->C:     srcMac[8] | u16 sport            (10 B, уведомление о входящем)
PTP_CONNECT/ACCEPT S->C: peerMac[8] | u16 peerPort      (10 B)
PTP данные:           u32 size | payload[size]
```

| Параметр | Значение |
|---|---|
| Транспорт | TCP 27313 и/или ENet/UDP 27313, одна общая таблица сессий |
| Надёжность | ENet: reliable для PDP/PTP_LISTEN/CONNECT/ACCEPT; `PDP_UNRELIABLE` → SEND_UNSEQUENCED; сервер шлёт один блок = один ENet-пакет канала 0 |
| Лимиты | `maxSessions=512`, `maxPerIp=128`, `idleSeconds=600` (только не связанные сессии), `lifetimeSeconds=43200`, `maxPdpBytes=16384` |
| Таймауты | связанная сессия — не менее 30 мин простоя; `PTP_LISTEN` не закрывается по простою никогда; соединитель ждёт listener до 2 с, accept — до 20 с |
| Port offset | ключи нормализуются по модулю 10000; при доставке порт отправителя сдвигается на `delta = порт получателя − порт назначения` (`relay.portTranslation=true`) |
| Аутентификация / шифрование | нет (открытый поток, как у оригинального postoffice) |
| Прочее | запись E2E-тестов и Wireshark-подсказки — `AdHoc/docs/RELAY-UDP.md` §7 |

## 6. Тесты и верификация в AdHoc

| Инструмент | Что делает |
|---|---|
| `tools/test-enet.ps1` + `src/EnetTest/EnetTest.cs` | Компилирует `Net/Enet/*.cs` + тест в `bin/EnetTest.exe`, гоняет host+client в одном процессе на `127.0.0.1:0` (зарезервированные порты 27312/27313/44501/44502 не трогает). 47 проверок: handshake и MTU, 100 reliable в каждую сторону, ретрансмит без дублей, 20 unsequenced, фрагментация 40 КБ туда-обратно, 2.5 с тишины на ping, graceful disconnect (ждёт ACK), reconnect + `disconnect_now`, timeout «замороженного» пира, счётчики и `Stop()`. |
| `tools/test-enet-relay.ps1` + `src/EnetE2E/EnetE2E.cs` | Компилирует `EnetE2E.exe`, копирует `bin/*` в temp-песочницу, пишет `config.ini` со свободными портами (по умолчанию 27612/27613/44801/44802), поднимает настоящий сервер и играет роль PPSSPP 2.0: LOGIN+CONNECT по ENet → `CONNECT_BSSID`; PDP-over-ENet с переписыванием MAC/порта; PTP handshake listen/connect/accept и блоки; **смешанная пара TCP+UDP в одной таблице релея**. 34 проверки. |
| `tools/ci-test.ps1` | Прогоняет `test-client`, `test-relay`, `test-relay-idle`, `test-enet`, `test-enet-relay`, `test-web`; GitHub Actions `windows-latest`. |
| Ручная проверка | Wireshark `udp.port == 27313`; негативные кейсы: подмена `connectID` в VERIFY, 30 % потерь (сессия живёт 5–6 с тишины), мусорные датаграммы. |

## 7. Оценка вариантов ENet для Dark Space

Условия Dark Space: Godot 4.7.2 .NET (C# 12, `net8.0`), Core без Godot, в `src/Core/Network`
уже есть `IMessageTransport`, `NetworkMessage`, `GameClient/GameServer`, `LoopbackTransport`;
план (`docs/friendslop-plan.md`) — `ENetMultiplayerPeer` + `SceneMultiplayer.SendBytes()` /
`PeerPacket`, адаптер `MultiplayerPeer ↔ IMessageTransport`.

| Вариант | Плюсы | Минусы |
|---|---|---|
| **A. Godot `ENetMultiplayerPeer` / `ENetPacketPeer`** (GodotSharp) | Встроен, ноль зависимостей; каналы и режимы надёжности (`RELIABLE`, `UNRELIABLE`, `UNRELIABLE_ORDERED`); работает в headless-Godot; экспорт-шаблоны уже несут ENet | Только внутри Godot-процесса (нельзя в чистом `net8.0` Core/консольном сервере/юнит-тестах без движка); bind только wildcard; ограниченная настройка таймаутов; нет шифрования; нет готового «сервер-релей» |
| **B. Порт ENet из AdHoc** (скопировать `Net/Enet/*.cs` в отдельный `net8.0` проект) | Чистый C#, BCL-only, без NuGet и native DLL; сервер и клиент; один UDP-сокет на много пиров; уже проверен 47+34 тестами; запускается на Windows/Linux как обычная консоль/сервис; код компактный и понятный | Только IPv4; нет сжатия/checksum/throttle/шифрования; pump с `Thread.Sleep(1)`; стиль C# 4 (нужна адаптация под nullable/C# 12); нет встроенных rate-limit/антифлуда; лицензию/происхождение кода зафиксировать |
| **C. NuGet-обёртка ENet** (нативные `enet`-библиотеки) | Полный API C-ENet, IPv6, мультиканальность | Нативный бинарник под каждую платформу/арх; риск конфликта имён/версий с ENet внутри Godot в одном процессе; лишняя зависимость и цепочка поставки |

## 8. Рекомендация для Dark Space

### (a) Игровой клиент/хост — Godot `ENetMultiplayerPeer`

- Клиент и listen-server хост: `ENetMultiplayerPeer` + `SceneMultiplayer`, но общение только
  через адаптер `ENetTransport : IMessageTransport` в `src/Network/Client` (и `src/Network/Server`
  для хоста). Core по-прежнему видит лишь `NetworkMessage` и детерминированные команды.
- Каналы ENet: `0` — reliable-ordered (handshake `Hello/Welcome`, лобби, чат, критичные события);
  `1` — reliable для игровых команд; `2+` — unreliable/unreliable-ordered для снапшотов
  состояния. Не смешивать потоки в одном канале.
- Хост-игрок создаёт `create_server(port, maxClients, maxChannels)`; выделенный сервер без
  рендера — либо `godot --headless` (быстрый путь), либо (предпочтительно для продакшена)
  консольный `net8.0`-процесс на порту ENet из AdHoc (вариант B) с тем же кодеком сообщений
  из `DarkSpace.Core.Network` — тогда не нужен Godot-рантайм на VPS.

### (b) Отдельные master + relay серверы — один `net8.0` солюшен/процесс (или два)

- **Master** — ASP.NET Core minimal API (Kestrel) + JSON/SQLite. Не тащить бинарный
  control-протокол AdHoc: для Dark Space естественнее HTTP/REST.
  - `POST /api/rooms` — регистрация комнаты/хоста (имя, версия, регион, max игроков, режим
    `direct|relay`), возврат `roomId`, `relayToken`, `relayEndpoints`.
  - `GET /api/rooms` — список комнат (аналог `/api/games` + SCAN), `GET /api/health`.
  - `POST /api/rooms/{id}/heartbeat` — heartbeat, TTL «мёртвой» комнаты (по аналогии с
    `emptyGameTtlMin`/`userTimeoutSec`, но 15–30 с).
  - `POST /api/rooms/{id}/join` — выдача клиенту краткоживущего `sessionTicket` (HMAC) для
    релея и списка кандидатов (прямой адрес хоста + relay).
  - TLS терминировать на reverse proxy (как NPM в AdHoc).
- **Relay** — отдельный UDP-сервис на базе ENet-ядра из AdHoc (`EnetHost`/`EnetListener`-паттерн).
  Модель — как в AdHoc postoffice: **и хост, и игроки подключаются наружу к релею**, релей
  сводит их по `roomId` и пересылает кадры; входящие соединения из интернета не нужны никому,
  кроме самого релея (открыт один UDP-порт).
  - Клиент/хост аутентифицируются первым reliable-сообщением (ticket из master, nonce, версия
    протокола); до аутентификации — жёсткий лимит 5 с как у PPSSPP-клиента.
  - Предлагаемый конверт прикладного уровня (не PSP-формат): `ver:u8 | type:u8 | flags:u8 |
    roomId:u32 | fromPeer:u16 | seq:u32 | size:u16 | payload`. Типы: `Join/Leave/Hello`,
    `DataReliable`, `DataUnreliable`, `Ping/Pong`, `Kick`.
  - Лимиты (по образцу AdHoc): max сессий и max на IP, max размер кадра ~1200–1364 Б (иначе
    фрагментация), idle-таймаут для несвязанных сессий, жёсткий lifetime, rate-limit на
    peer/room, счётчики bytes in/out.
  - Важно: раз клиент Godot ENet подключается к релею как к ENet-серверу, релей обязан
    говорить на ENet wire-протоколе. Здесь и нужен C#-порт из AdHoc (вариант B); **перед
    реализацией обязателен interop-тест: Godot `ENetMultiplayerPeer`-клиент ↔ `EnetHost` из
    AdHoc** (handshake, надёжная/ненадёжная доставка, фрагмент > MTU, disconnect, таймаут).
  - Альтернатива для минимального MVP: если клиенты и хост используют один и тот же
    `EnetMultiplayerPeer`, релей может быть «шлюзом» — терминирует ENet-соединение клиента и
    держит одно ENet-соединение к хосту (хост тоже клиент релея), перекладывая байты между
    ними по room-таблице. Это тот же принцип «все наружу к релею».

### (c) Локальное E2E-тестирование — по образцу AdHoc

1. **Юнит-тесты Core** (xUnit/NUnit, без Godot и сокетов): кодеки, `GameClient/GameServer` на
   `LoopbackTransport`, детерминизм.
2. **Loopback-тест ENet-ядра** (аналог `tools/test-enet.ps1`): host+client в одном процессе на
   `127.0.0.1:0`, проверить те же сценарии, что EnetTest (handshake, reliable, фрагментация
   40 КБ, ping-выживание, disconnect/ACK, timeout, `disconnect_now`), плюс interop с Godot-клиентом.
3. **E2E-сценарий** (аналог `tools/test-enet-relay.ps1`): собрать сервер в temp-песочницу,
   сгенерировать `config` со **свободными портами** (не занимать боевые; в AdHoc тесты берут
   27612/27613/44801/44802), поднять master+relay, запустить N headless-клиентов
   (`godot --headless --path . -- --test-connect ...`): direct-подключение, подключение через
   релей, fallback direct→relay, reconnect после разрыва, таймаут, смешанная пара (один peer
   direct, другой через relay — если direct вообще поддерживается), потеря 20–30 % пакетов
   (UDP-прокси/`clumsy`).
4. Тесты не должны трогать живой сервер: в AdHoc `test-enet.ps1` проверяет занятость
   зарезервированных портов и работает на эфемерных/альтернативных.

## 9. Порты, конфиг, деплой — практические заметки

- TCP и UDP на одном номере не конфликтуют, но firewall-правила раздельные: открывать
  `UDP <relayPort>` (и TCP, если есть TCP-транспорт) явно.
- Не занимать порты AdHoc (27312, 27313, 44501, 44502), если сервисы работают на одной машине.
  Для Dark Space завести отдельные: например master HTTP 8080 (или 8443 за прокси), relay
  UDP 27015, game ENet UDP 27016 — всё через конфиг/env.
- Master за reverse proxy (nginx/NPM) с TLS; доверять `X-Forwarded-For` только от
  перечисленных прокси (как `web.trustedProxies` в AdHoc). Relay за HTTP-прокси не спрячешь —
  нужен публичный UDP-порт.
- Bandwidth: релей гонит весь трафик комнаты; для 4–8 игроков это единицы–десятки КБ/с, но
  тарифицируется сервер. Ставьте лимиты на комнату/IP и предпочитайте unreliable для
  снапшотов (меньше ретрансмитов и head-of-line).
- NAT: outbound-only релей снимает CGNAT, strict NAT и hairpin. Direct-путь — только
  опционально (port-forward/UPnP), и в одной комнате **все игроки должны быть в одном режиме**
  (все через relay или все direct), иначе часть игроков не увидит друг друга (урок AdHoc).
  IPv6 мог бы обойти CGNAT, но C#-порт AdHoc — только IPv4; DNS релея держать A-only или
  расширить порт на dual-stack.
- Держите один UDP-сокет релея на порт (как `EnetListener`), не сокет-на-игрока; пиров
  ограничивать (`udpMaxPeers`-аналог), мусорные датаграммы молча отбрасывать, длины из сети
  валидировать до копирования.

## 10. Риски и подводные камни

1. **Interop Godot ENet ↔ C#-порт AdHoc не проверялся.** AdHoc тестировал порт против самого
   себя и C-ENet из PPSSPP. До начала стройки релея — smoke-тест Godot-клиента против
   `EnetHost` (и наоборот). Следить за версией ENet в Godot 4.7.2 и параметрами handshake.
2. **IPv4-only и отсутствие IPv6** в C#-порте; при DNS с AAAA-записью клиент может уйти в
   недоступный IPv6. Держать A-only или дописать dual-stack.
3. **Безопасность.** ENet не шифрует и не аутентифицирует; порт AdHoc не имеет rate-limit и
   антифлуда внутри. Обязательны session ticket от master, лимиты на IP/пиров, короткие
   connect-таймауты, валидация длин, и по возможности AEAD на прикладном уровне (AES-GCM/
   ChaCha20-Poly1305 из .NET) для игровых сообщений.
4. **Single point of failure и стоимость релея.** Нужны health-check, супервизор/автоперезапуск
   (в AdHoc — `AppSupervisor` с backoff 1,2,4,8,16,30 с), метрики и fallback-эндпоинты.
5. **Лицензия/стиль кода AdHoc.** C#-порт написан «с нуля по wire-фактам», но в репо нет
   корневого LICENSE, а `refs/aemu_postoffice` — GPLv3: не копировать код из `refs/`, только
   идеи/константы протокола; адаптировать C# 4 → C# 12 (nullable, namespaces, тесты).
6. **HTTP API AdHoc — не мастер лобби.** Не переносить `/api/status` как «API комнат»:
   в AdHoc комнаты живут в бинарном control-протоколе; для Dark Space нужен свой явный REST
   контракт (создание/листинг/join/heartbeat/тикеты).
7. **Детерминизм.** Сетевые тайминги и ретрансмиты не должны влиять на `Advance`/`SnapshotHash`;
   unreliable-снапшоты — только подсказки, критичные команды — через надёжный упорядоченный канал.
8. **Headless Godot.** `ENetMultiplayerPeer` доступен в `--headless` (нужен runtime с C#/экспорт
   шаблоном .NET); для серверов без Godot использовать вариант B, но тогда один общий проект
   протокола/кодека должен собираться и в Godot-сборке, и в консольном сервере.

## 11. Что перенять из AdHoc, а что нет

| Перенять | Не переносить |
|---|---|
| Идея «релей терминирует транспорт, обе стороны звонят наружу» | PSP-формат INIT/PDP/PTP и port offset 10000 |
| C#-ядро ENet (после interop-теста и адаптации под net8.0) | .NET 4.0 / C# 4 ограничения и стиль |
| Модель `EnetListener` (один сокет на порт, pump-поток) + `EnetStream`-мост | Бинарный `SceNetAdhocctl` как master-протокол |
| Подход к E2E: песочница, свободные порты, отдельный probe-бинарник, CI-прогон | GPL-код из `refs/aemu_postoffice` |
| Лимиты/idle/lifetime, firewall-правила TCP+UDP, hairpin/смешанный режим как диагностика | «Прямой P2P по умолчанию» без явного выбора режима |
