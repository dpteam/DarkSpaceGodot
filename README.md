<div align="center">
  <img src="assets/branding/logo.svg" alt="Dark Space" width="720">
</div>

<p align="center">
  <em>Ретро-космический симулятор в духе PS1: пиксели, дизеринг, ограниченная палитра —<br>
  256 галактик, процедурные миры, детерминированное ядро и очень чёрный юмор.</em>
</p>

<p align="center">
  <a href="https://github.com/dpteam/DarkSpaceGodot/actions/workflows/ci.yml"><img src="https://img.shields.io/github/actions/workflow/status/dpteam/DarkSpaceGodot/ci.yml?branch=main&amp;label=CI&amp;logo=github" alt="CI"></a>
  <a href="https://github.com/dpteam/DarkSpaceGodot/actions/workflows/release.yml"><img src="https://img.shields.io/github/actions/workflow/status/dpteam/DarkSpaceGodot/release.yml?branch=main&amp;label=Release%20Build&amp;logo=github" alt="Release Build"></a>
  <a href="https://github.com/dpteam/DarkSpaceGodot/releases/tag/nightly"><img src="https://img.shields.io/badge/nightly-DarkSpace--windows--x64-2ea44f?logo=windows&amp;logoColor=white" alt="Nightly build"></a>
  <a href="https://github.com/dpteam/DarkSpaceGodot/releases/tag/v0.3.0"><img src="https://img.shields.io/badge/version-0.3.0-blue" alt="Version 0.3.0"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-3da639" alt="License: MIT"></a>
  <a href="project.godot"><img src="https://img.shields.io/badge/Godot-4.7.1%20.NET-478CBF?logo=godotengine&amp;logoColor=white" alt="Godot 4.7.1 .NET"></a>
  <a href="DarkSpace.csproj"><img src="https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&amp;logoColor=white" alt=".NET 8"></a>
  <a href="tests"><img src="https://img.shields.io/badge/tests-7883%20unit%20%2B%2050%20integration-brightgreen" alt="7883 unit + 50 integration"></a>
</p>

<p align="center">
  <a href="#about">О проекте</a> ·
  <a href="#screenshot">Скриншот</a> ·
  <a href="#what">Что это</a> ·
  <a href="#download">Скачать</a> ·
  <a href="#quickstart">Быстрый старт</a> ·
  <a href="#controls">Управление</a> ·
  <a href="#docs">Документация</a> ·
  <a href="#structure">Структура</a> ·
  <a href="#license">Лицензия</a>
</p>

---

<a id="about"></a>

## О проекте

**Dark Space** — процедурно генерируемый космический симулятор / RPG / выживание на **Godot 4.7.1 (.NET)** и **C# 12 / .NET 8**. Мир строится из сидов, а не из заранее нарисованных ассетов: 256 галактик, звёздные системы, планеты, расы, города, корабли и вещества рождаются детерминированно, а любой полёт воспроизводится тик в тик.

Ты — пилот без имени и прошлого. Авария выжгла память, спасательная капсула выбросила тебя в неизученный сектор, а единственная зацепка — обрывок сигнала с координатами **Артефакта**. Где-то далеко гремит **Тёмный Разрыв**, бывшие торговцы переквалифицировались в контрабандистов, а **Вселенское Православие** считает грехи в бухгалтерии и ждёт, когда **Великий Архитектор** вернётся из бессрочного отпуска.

> «…оосто… остав… …н до… ан и о… ева…»
>
> — обрывок сигнала, который ты слышишь даже во сне

**Вдохновение:** 0x10c (Notch), Frontier: Elite II (David Braben), No Man's Sky (Hello Games) и эстетика PlayStation 1.

- **Версия:** `0.3.0` (`v0.3.0`), политика — [`docs/versioning.md`](docs/versioning.md).
- **Движок и язык:** Godot 4.7.1 stable .NET, C# 12, .NET 8 (`net8.0`).
- **Статус:** активная разработка; ветка одна — `main`.

---

<a id="screenshot"></a>

## Скриншот

<p align="center">
  <img src="docs/screenshots/menu-cosmos-main.png" alt="Главное меню Dark Space: реальная игровая система и планета" width="640">
</p>

<p align="center"><em>Главное меню. На фоне — настоящая игровая система из ядра: планета с тем же шейдером и атмосферой, что в полёте, её звезда и процедурное небо <code>space_sky</code>; внешних текстур нет.</em></p>

---

<a id="what"></a>

## Что это

- **Процедурный космос из сидов.** 256 галактик, звёздные системы, планеты, расы, города, корабли и экономика; картинка — PS1 640×480 с nearest-фильтрацией, дизерингом Байера 4×4 и процедурными шейдерами без текстур.
- **Полёт от первого лица.** Elite-кокпит, профили `ClassicElite` и `Frontier6DOF`, суперкруиз (`X`), гипердвигатель «Каскадёр» (`J`), автонавигация (`N`), стыковка (`G`), посадка и взлёт (`F`), выход на поверхность.
- **«Смена» и живая станция.** Свободный 3D-хаб от третьего лица с NPC, контрактами, рынком, буфетом, аркадой и караоке; рейс на 15:00 игрового времени, квота, трюм, заправка и «Полётный лист».
- **Кооп на одном корабле.** 2–4 игрока, мастер + relay или прямой LAN/IP, лобби с ролями, чат, пинг-маркеры и общие столы в аркаде.
- **Детерминизм и глубина.** Ядро `DarkSpace.Core` без зависимости от Godot, орбиты Кеплера, replay и golden-снимок; бортовой ПК «Архитектор-16», путеводитель, TTS, инвентарь и вылазки, песочница, фоторежим и диагностический журнал.

Полный список механик, волн и технических деталей — в [`docs/features-overview.md`](docs/features-overview.md).

---

<a id="download"></a>

## Скачать

> **[Nightly (pre-release) →](https://github.com/dpteam/DarkSpaceGodot/releases/tag/nightly)** — свежая сборка с `main`, обновляется на каждый push.

| Сборка | Прямая ссылка | Через nightly.link |
|---|---|---|
| Клиент Windows x64 | [DarkSpace-client-windows-x64.zip](https://github.com/dpteam/DarkSpaceGodot/releases/download/nightly/DarkSpace-client-windows-x64.zip) | [nightly.link](https://nightly.link/dpteam/DarkSpaceGodot/workflows/release.yml/main/DarkSpace-client-windows-x64.zip) |
| Серверы (мастер + relay) | [DarkSpace-servers-win-x64.zip](https://github.com/dpteam/DarkSpaceGodot/releases/download/nightly/DarkSpace-servers-win-x64.zip) | [nightly.link](https://nightly.link/dpteam/DarkSpaceGodot/workflows/release.yml/main/DarkSpace-servers-win-x64.zip) |

- Скачай zip, распакуй **целиком** в отдельную папку и запусти `DarkSpace.exe`.
- Если игра не стартует или видны артефакты рендера: `DarkSpace.exe --rendering-method gl_compatibility`.
- Серверы запускаются из `DarkSpace-servers-win-x64.zip` (`DarkSpace.Servers.exe`, режим `--mode all`).
- Теги `vX.Y.Z` (например, [`v0.3.0`](https://github.com/dpteam/DarkSpaceGodot/releases/tag/v0.3.0)) создают отдельный версионированный релиз с теми же архивами; теги с `-alpha`/`-beta`/`-rc` публикуются как pre-release. Подробнее — [`docs/versioning.md`](docs/versioning.md).

---

<a id="quickstart"></a>

## Быстрый старт

**Требования:** Windows (основная среда разработки), [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) и **Godot 4.7.1 stable .NET/Mono** — обычная сборка движка не подойдёт. Скрипты ищут Godot в `tools\godot-path.txt` (см. `tools\godot-path.txt.example`), переменной `DARKSPACE_GODOT` или `godot.exe` в `PATH`.

```bat
git clone https://github.com/dpteam/DarkSpaceGodot.git
cd DarkSpaceGodot
dotnet build DarkSpace.sln

tools\run-game.cmd          :: запуск игры (compatibility-рендер — обход RDP-крашей)
tools\open-editor.cmd       :: редактор Godot
tools\build-and-test.cmd    :: сборка + unit- и integration-тесты
tools\build-artifacts.cmd    :: локальные релизные архивы клиента и серверов в artifacts\ (в .gitignore)
```

Можно и напрямую: `godot --path .` для запуска, `godot --path . -e` для редактора, `dotnet test tests/UnitTests/UnitTests.csproj` и `dotnet test tests/IntegrationTests/IntegrationTests.csproj` для тестов. Целевой рендер — Forward+; `gl_compatibility` нужен только как обход проблем RDP/Vulkan. Подробности — [`docs/development.md`](docs/development.md) и [`tools/README.md`](tools/README.md).

**Серверы для игры с друзьями:**

```powershell
tools\run-servers.cmd                        # локально: мастер (HTTP 27500) + relay (TCP 27501)
servers\restart-server.ps1                   # сборка и перезапуск в фоне для play.dartpower.xyz
```

- Порты: **27500** — мастер, **27501** — relay, **27502** — прямой хост/LAN.
- Публичный сервер: `http://play.dartpower.xyz:27500` (указан в меню по умолчанию; меняется в панели или через `DARKSPACE_MASTER_URL`).
- Брандмауэр Windows: `servers\allow-firewall-ports.cmd` / `servers\remove-firewall-ports.cmd`.
- VPS, systemd, REST API и ограничения — [`servers/README.md`](servers/README.md) и [`docs/multiplayer-servers.md`](docs/multiplayer-servers.md).

---

<a id="controls"></a>

## Управление

Единая грамматика: `Enter`/`A` — подтвердить или взаимодействовать, `Esc`/`B` — назад или пауза, `Start` — меню. Глифы подсказок подстраиваются под последнее устройство (клавиатура / Xbox / PlayStation).

| Где | Основные клавиши и кнопки |
|---|---|
| Полёт | `W/S` (`↑/↓`) — тангаж, `A/D` (`←/→`) — крен, `Q/E` — рыскание, мышь — обзор; `Shift`/`Space` — тяга, `Ctrl` — торможение |
| Полёт | `X` — суперкруиз, `J` — «Каскадёр», `N` — автонавигация, `T` — цель, `Tab` — карта системы |
| Полёт | `F` — посадка/взлёт, `G` — стыковка, `E` — сойти на станцию (в доке), `K` — интерьер корабля, `I` — инвентарь |
| Полёт | `M` — рынок, `L` — доска контрактов, `R` — заправка, `C` — «Архитектор-16», `Z` — скан диковинок, `H`/`F1` — путеводитель |
| Станция/хаб | `WASD`, мышь, `Shift`, `Space`, `E`/`Enter` — взаимодействие; `V` (удерживать) — эмоции; `Esc` — пауза |
| Общее | `Enter`/`A` — подтвердить, `Esc`/`B` — назад/пауза, `` ` `` / `View` — палитра команд |
| Сеть и сервис | `Y` (R3) — чат, `P` (Guide) — пинги, `F5`/`F9` — быстрое сохранение/загрузка, `F10` — фоторежим, `F12` — диагностика |
| Дневник и журналы | `U` — дневник пилота, `F3` — журнал заданий, `J` — знаки и ранги (полёт, хаб, пауза) |

**Геймпад:** `LS`/`RS` — штурвал, `RT`/`LT` — тяга, `X`/`Y` — суперкруиз/«Каскадёр», `D-pad` — авто/цель/карта, `A` — взаимодействие, `B` — назад. **Тач:** в панелях работают тап, перетаскивание и долгий тап («назад»); тач-оверлей подхватывается автоматически на тач-устройствах и включается тумблером в настройках на ПК.

Полные таблицы и палитра команд — [`docs/controls.md`](docs/controls.md) и статья путеводителя в игре (`H`/`F1`); детали реализации — [`docs/controls-gamepad-implementation.md`](docs/controls-gamepad-implementation.md), [`docs/mouse-touch-ux.md`](docs/mouse-touch-ux.md).

---

<a id="docs"></a>

## Документация

- **[docs/README.md](docs/README.md)** — полный индекс документации по разделам.
- **[docs/features-overview.md](docs/features-overview.md)** — подробный обзор механик, волн, шейдеров и PS1-стиля.
- **[docs/controls.md](docs/controls.md)** — полная шпаргалка по управлению (клавиатура, геймпад, тач).
- **[docs/development.md](docs/development.md)** — сборка, тесты, CI, серверы и скрипты разработки.
- **[docs/architecture.md](docs/architecture.md)** — ядро, слои, поток данных и рендер.
- **[ROADMAP.md](ROADMAP.md)** — план развития и критерии готовности; **[docs/roadmap-idea-index.md](docs/roadmap-idea-index.md)** — индекс каталогов идей.
- **[MEMORY.md](MEMORY.md)** — история изменений, решения и известные проблемы; **[AGENT.md](AGENT.md)** — правила разработки.
- **[SCENARIO.md](SCENARIO.md)** и **[PROMPT.md](PROMPT.md)** — лор и исходное техническое задание.
- **[docs/versioning.md](docs/versioning.md)** — SemVer, теги и независимые схемы снимка/сейва/протокола.
- **[docs/simulation-replay.md](docs/simulation-replay.md)**, **[docs/multiplayer-servers.md](docs/multiplayer-servers.md)**, **[docs/guide-update-2026-12.md](docs/guide-update-2026-12.md)** — replay/golden, серверы, внутриигровой путеводитель.
- **[tools/README.md](tools/README.md)**, **[servers/README.md](servers/README.md)**, **[docs/references.md](docs/references.md)** — скрипты, серверы, источники и лицензии.

---

<a id="structure"></a>

## Структура проекта

```text
DarkSpaceGodot/
├── DarkSpace.csproj / DarkSpace.sln  # Godot .NET проект (net8.0, C# 12)
├── project.godot                     # Godot 4.7.1, 640×480, autoload-ы Ps1Overlay и WarpOverlay
├── src/
│   ├── Core/       # DarkSpace.Core — детерминированное ядро без Godot (генерация, симуляция, сеть, …)
│   ├── Gameplay/   # полёт, HUD, карта, рынок, станция, поверхность
│   ├── Network/    # сетевой слой и заготовки
│   ├── Audio/      # процедурный звук
│   └── UI/         # меню, оверлеи, путеводитель, виджеты
├── assets/         # процедурные шейдеры, шрифты, брендинг
├── docs/           # документация; индекс — docs/README.md
├── servers/        # мастер + relay DarkSpace.Servers (.NET 8)
├── tests/          # UnitTests и IntegrationTests (xUnit)
└── tools/          # run-game, open-editor, build-and-test, run-servers
```

Подробное дерево и поток данных — в [`docs/architecture.md`](docs/architecture.md).

---

<a id="contributing"></a>

## Вклад и обратная связь

- В репозитории одна ветка — **`main`**; работаем небольшими коммитами по **Conventional Commits** (`feat:`, `fix:`, `docs:`, …).
- Перед коммитом: `dotnet build DarkSpace.sln` без предупреждений, тесты зелёные, `git diff --check` чистый.
- Стиль кода, архитектурные принципы, запреты и Definition of Done — в [`AGENT.md`](AGENT.md).
- Баги и предложения — [GitHub Issues](https://github.com/dpteam/DarkSpaceGodot/issues).
- Проектные OpenCode skills лежат в `.opencode/skills/`: `darkspace-godot` (сцены, cockpit/HUD, безопасный запуск по RDP) и `darkspace-replay` (детерминизм, replay, проверки снапшотов).

---

<a id="license"></a>

## Лицензия

**MIT** — см. [`LICENSE`](LICENSE). Автор проекта — **DartPower**.

<div align="center">
  <br>
  <sub>«Великий Архитектор сделает бэкап твоей души. Когда-нибудь. Возможно.»</sub>
  <br><br>
  <a href="https://github.com/dpteam/DarkSpaceGodot">Репозиторий</a> ·
  <a href="https://github.com/dpteam/DarkSpaceGodot/releases/tag/nightly">Nightly</a> ·
  <a href="https://github.com/dpteam/DarkSpaceGodot/issues">Issues</a> ·
  <a href="LICENSE">MIT License</a>
</div>
