# Архитектура Dark Space

Логика отделена от представления: детерминированное ядро `DarkSpace.Core` не зависит от Godot и тестируется без движка, а игровой слой только вызывает команды и рисует снимки.

## Структура репозитория

```text
DarkSpaceGodot/
├── DarkSpace.csproj        # Godot .NET проект (net8.0, C# 12)
├── DarkSpace.sln           # solution: игра, Core, UnitTests, IntegrationTests
├── project.godot           # Godot 4.7.1, 640×480, nearest, autoload-ы Ps1Overlay и WarpOverlay
├── src/
│   ├── Core/               # DarkSpace.Core — чистое детерминированное ядро, без Godot
│   │   ├── Generation/     # галактики, системы, планеты, корабли, расы, города, предметы
│   │   ├── Simulation/     # WorldSimulation, команды, SimulationSnapshot, SnapshotDigest, replay
│   │   ├── Systems/        # орбиты, физика, экономика, алхимия, фракции, предметы, энергия
│   │   ├── Computers/      # «Архитектор-16»: ВМ, ассемблер, прошивки
│   │   ├── Guide/          # каталог и контент путеводителя
│   │   ├── Network/        # GameServer, GameClient, CommandCodec, LoopbackTransport
│   │   ├── Data/           # структуры данных и сохранения
│   │   └── Utils/          # DeterministicRandom (SplitMix64), SeedHelper, логирование
│   │   # плюс ядра Phase 0–1: Input, Audio, Inventory, Curiosities, ALife, Life, ... 
│   ├── Gameplay/           # GameContext, Ship (SystemFlightView, ShipHud, карта, рынок, ПК)
│   ├── Network/            # заготовки клиента, сервера и общего слоя
│   ├── Audio/              # процедурный звук и аудио-мост Godot
│   └── UI/                 # Menus, Overlays (Ps1Overlay, WarpOverlay), Guide, Widgets, HUD
├── assets/
│   ├── shaders/            # процедурные GDShader-шейдеры и lib/common.gdshaderinc
│   ├── branding/           # logo.svg
│   └── fonts/              # минимальный набор шрифтов
├── docs/                   # исследования, планы, спецификации, скриншоты; индекс — docs/README.md
├── servers/                # DarkSpace.Servers — мастер + relay (.NET 8)
├── tests/
│   ├── UnitTests/          # 5939 unit-теста (xUnit)
│   └── IntegrationTests/   # 44 интеграционных теста
└── tools/                  # open-editor.cmd, run-game.cmd, build-and-test.cmd, run-servers.cmd
```

## Поток данных

```mermaid
flowchart LR
    subgraph View["Слой представления · Godot"]
        Menu["Главное меню"]
        Flight["Полёт · SystemFlightView"]
        HUD["HUD и сканер"]
        Map["Карта системы · Tab"]
        Market["Рынок · M"]
        PC["Архитектор-16 · C"]
        Guide["Путеводитель · H / F1"]
        Client["GameClient"]
    end

    subgraph Core["Детерминированное ядро · без Godot"]
        Server["GameServer · авторитарный хост"]
        World["WorldSimulation · тик 1/60"]
        Snapshot["SimulationSnapshot"]
        Digest["SnapshotDigest · darkspace-snapshot-v9"]
    end

    Menu -->|"Новая игра / Продолжить · портал"| Flight
    Flight -->|"Esc · портал"| Menu
    Flight --> HUD
    Flight --> Map
    Flight --> Market
    Flight --> PC
    Flight --> Guide
    Flight -->|"команды"| Client
    Client -->|"LoopbackTransport"| Server
    Server --> World
    World --> Snapshot
    World --> Digest
    Snapshot -->|"снимок"| HUD
    Snapshot --> Map
    Snapshot --> Market
    Snapshot --> PC
```

- **Autoload-ы** (`project.godot`): `Ps1Overlay` (`src/UI/Overlays/Ps1Overlay.tscn`, слой 100), `WarpOverlay` (`src/UI/Overlays/WarpOverlay.tscn`, слой 90, `ProcessMode=Always`), `AudioDirector`, `Controls`, `NetSession`.
- **Поток данных:** ввод → `MoveCommand`/`RotateCommand`/… → `GameClient` → `LoopbackTransport` → `GameServer` → `WorldSimulation.Advance` → `SimulationSnapshot` → HUD, карта, рынок, ПК.
- **Формат снимка:** `SnapshotDigest.FormatVersion = "darkspace-snapshot-v9"`; изменение снимка требует ручного пересмотра golden-хеша (`7dcd9848…`, см. [`simulation-replay.md`](simulation-replay.md)).
- **Правила слоёв:** детерминированное ядро — только C#; GDScript допускается для слоя представления; UI не мутирует мир напрямую.

## Детерминированное ядро

- Собственный PRNG **SplitMix64** (`DeterministicRandom`) и смешивание сидов `SeedHelper` (FNV-1a + SplitMix64); `System.Random` в ядре запрещён.
- **Авторитарный хост:** `GameServer` + `GameClient` поверх `LoopbackTransport`; UI шлёт команды, мир решает, а `SimulationSnapshot` — единственный источник данных для HUD и оверлеев.
- **Input replay и golden:** фиксированный тик 1/60, команды через `CommandCodec`, канонический SHA-256 `SnapshotDigest` (формат `darkspace-snapshot-v9`, 12 знаков после запятой под AU-масштаб), golden-регрессия. Один и тот же golden проходит в CI на Linux и Windows.
- **Ввод — отдельный слой:** чистое ядро `src/Core/Input/**` (действия, раскладки KB/Xbox/PS, контексты, формулы стиков, подсказки, настройки) + autoload `Controls` (`src/UI/Input/**`) — единый `InputMap` через `PhysicalKeycode` (русская раскладка работает), стек контекстов (Menu/Flight/FlightModal/GuideModal/Palette/Summary/StationRoam/StationModal/StationIntro/Intro/Transition), единственный владелец `Input.MouseMode`, определение устройства и глифы подсказок, вибрация, палитра команд. Ядро симуляции и golden ввод не затрагивает.
- Подробнее о физике и масштабе — [`physics-v2-implementation.md`](physics-v2-implementation.md), [`presentation-v2-integration.md`](presentation-v2-integration.md), [`ref-physics-formulas.md`](ref-physics-formulas.md), [`simulation-replay.md`](simulation-replay.md).

## Визуальный конвейер PS1

Игра сознательно выглядит как проект эпохи PlayStation 1:

- **Базовое разрешение 640×480**, растягивается на окно с сохранением пропорций (`canvas_items`, `aspect = keep`).
- **Nearest-фильтрация** (`default_texture_filter = 0`), MSAA и screen-space AA отключены — сглаживание противоречит стилю.
- **Постобработка** `assets/shaders/ps1_postprocess.gdshader`: пикселизация, квантование цвета и упорядоченный дизеринг Байера 4×4. Значения по умолчанию — `pixel_size = 2` (эффективное 320×240), `color_levels = 14`, `dither_strength = 0.35`, слабые скан-линии (`0.03`) и виньетка (`0.16`).
- **Autoload `Ps1Overlay`** (слой 100) работает во всех сценах; эффект можно выключить в настройках меню. `pixel_size = 4` даёт 160×120 — для текста уже нечитаемо, поэтому по умолчанию 2.
- **Autoload `WarpOverlay`** (слой 90) намеренно лежит под PS1-слоем — переходы тоже проходят через пикселизацию и дизеринг.
- **Всё процедурно:** шейдеры, палитры, планеты, звёзды, станция, звёздная пыль и шрифт «Архитектора-16» генерируются кодом; внешних текстур нет.

Список шейдеров и правила выбора по типу планеты — в [`features-overview.md`](features-overview.md), детали архитектуры рендера/качества — в [`seamless-world-architecture.md`](seamless-world-architecture.md), [`flight-quality.md`](flight-quality.md), [`world-quality-settings.md`](world-quality-settings.md), [`cosmos-study-rendering.md`](cosmos-study-rendering.md).

## Серверный контур

- Мастер (`HTTP REST`, TCP 27500) хранит комнаты в памяти: TTL/heartbeat/тикеты, список комнат, резолв invite-кода.
- Relay (`TCP`, 27501) пересылает JSON-кадры между хостом и клиентами по `connId`; direct-хост игры слушает 27502.
- Клиент и сервер используют общий `DarkSpace.Core`; сетевой протокол версионируется отдельно (`ProtocolVersion`).
- Подробности — [`multiplayer-design.md`](multiplayer-design.md), [`multiplayer-core-net.md`](multiplayer-core-net.md), [`multiplayer-servers.md`](multiplayer-servers.md), [`../servers/README.md`](../servers/README.md).
