# Объединение режимов: единая игровая сессия (полёт + карта системы)

**Дата:** 2026-12-14
**Статус:** план, код ещё не менялся
**Проблема:** в главном меню три отдельных входа — «Новая игра» (→ `UniverseOverview`),
«Карта системы» (→ `StarSystemView`), «Полёт по системе» (→ `SystemFlightView`). Они выглядят как
три разные игры: каждая сцена сама создаёт/выбирает мир, карта и полёт не знают друг о друге,
сохранение игры фактически фиктивное. Нужна одна игра: «Новая игра / Продолжить» сразу грузит
единую сессию, где 3D-полёт первичен, а карта системы — оверлей поверх него.

---

## 1. Аудит текущего потока

### 1.1. Карта сцен и переходов

```text
project.godot: run/main_scene = MainMenu.tscn
        │
        ▼
MainMenu (Control) ── _Ready():
        │   • GameContext.SaveDirectory = user://saves
        │   • RefreshBackground() → GameContext.GetOrCreate()  ← сессия с DefaultWorldSeed создаётся уже здесь
        │
        ├─ «Новая игра»  → StartNew(случайный seed) ──варп──▶ UniverseOverview.tscn
        │                                                       └─ Esc/кнопка → MainMenu.tscn
        ├─ «Продолжить»  → SaveManager.LoadAsync() → StartNew(save.World.WorldSeed) ──▶ UniverseOverview.tscn
        ├─ «Карта системы» → GetOrCreate() ──варп──▶ StarSystemView.tscn
        │                                               └─ Esc → MainMenu.tscn
        ├─ «Полёт по системе» → GetOrCreate() ──варп──▶ SystemFlightView.tscn
        │                                               └─ Esc (без модалок) → варп → MainMenu.tscn
        ├─ «Путеводитель» / «Настройки» — панели-оверлеи внутри меню
        └─ «Выход» → GetTree().Quit()
```

Все три игровые сцены — тупиковые ветки: из любой выход только в главное меню, с полной потерей
состояния (кроме того, что случайно попало в файл сохранения).

### 1.2. Что делает каждая сцена

| Сцена | Что создаёт | Состояние мира | Ввод / выход | Что теряется при уходе |
|---|---|---|---|---|
| `src/UI/Menus/MainMenu.tscn/.cs` | `WarpOverlay`, `SettingsPanel`, `GuidePanel`; через `RefreshBackground` — сессию с `DefaultWorldSeed` | `GameContext.Session` (только сид + `SaveManager`) | Кнопки; `H`/`F1`/`Esc` для путеводителя | — |
| `src/UI/Menus/UniverseOverview.tscn/.cs` | `ConduitBackdrop`, текстовый дамп | Никакой симуляции. Генерирует галактику 0 / систему 0 заново; **пишет фейковый сейв** (`SaveGame.CreateNew("Пилот без имени", seed)`, кредиты 1500, корабль «Утренняя Звезда») и тут же читает его | Кнопка «В главное меню» | Перезаписывает реальный сейв демо-данными |
| `src/Gameplay/Universe/StarSystemView.tscn/.cs` | Своя `StarSystemModel` (галактика 0, система 0), своё `WorldEnvironment`, звезда, планеты, орбиты, камера, `UI/Panel` | Локальное `_simTime += delta * _timeScale` (свои `+`/`−`/`0`/`Space` — пауза времени), **своего корабля и симуляции нет** | ЛКМ-вращение, колесо, клик/`[` `]` — выбор планеты (только визуальный), `Esc` → меню | Всё; выбор никуда не передаётся |
| `src/Gameplay/Ship/SystemFlightView.tscn/.cs` | **Свой локальный хост**: `new GameServer(worldSeed)` + `LoopbackTransport.CreatePair` + `new GameClient`; своя `StarSystemModel` (галактика 0, первая система со станцией); `WorldEnvironment`, звезда/корона, планеты/атмосферы, станция, звёздная пыль, камера, `ShipHud`, `MarketPanel`, `ComputerPanel`, `GuidePanel`, `WarpOverlay` | `GameServer`/`GameClient`, аккумулятор фиксированного шага 1/60, `_commandSequence`, `_thrustLevel`, `_mouseRotation`, `_pressedLastFrame`, флаги `_marketOpen/_computerOpen/_guideOpen` | Поллинг `Input.IsKeyPressed` в `_Process` + `InputEventMouseMotion`; `Esc` (если нет модалки) → варп → меню | **Всё**: позиция, топливо, кредиты, груз, время, состояние ПК, навигация в путеводителе; хост и транспорт уничтожаются вместе со сценой |

### 1.3. Дублирование и рассинхрон

1. **Три источника «какой сейчас мир».** `MainMenu.RefreshBackground()` вызывает
   `GameContext.GetOrCreate()` и создаёт сессию с `DefaultWorldSeed`. Поэтому:
   - «Новая игра» → случайный сид;
   - «Карта системы» / «Полёт по системе» из свежего меню → `DefaultWorldSeed`;
   - после «Новой игры» и возврата в меню (сессия статическая, живёт в процессе) → тот же случайный сид;
   - «Продолжить» → сид из сейва, но `UniverseOverview` тут же перезаписывает сейв демо-данными.
2. **Разные системы.** Карта всегда показывает систему 0. Полёт ищет первую систему галактики 0 со
   станцией (`SystemFlightView.StartLocalHost`). `UniverseOverview` печатает систему 0. Это буквально
   три разных места одной вселенной.
3. **Хост создаётся только в полёте и только на время жизни сцены.** `GameServer`/`GameClient`/
   `LoopbackTransport` — приватные поля `SystemFlightView`, создаются в `_Ready()`. Карта не имеет
   доступа к снимкам симуляции и придумывает время сама. Переключение карта↔полёт = перезагрузка
   сцены = новый хост с `t = 0`, свежими кредитами и топливом.
4. **Карта и полёт рисуют один и тот же мир двумя независимыми наборами кода**
   (`BuildStar/BuildPlanets/BuildOrbitRing/BuildEnvironment` в `StarSystemView` против
   `BuildScene/BuildStation/UpdatePlanets` в `SystemFlightView`; общий только `PlanetVisuals`).
5. **GameContext хранит только сид и `SaveManager`.** Ни хоста, ни модели, ни состояния корабля,
   ни «ожидающего загрузки сейва» там нет.
6. **`SystemFlightView` жёстко зашивает `PlayerId = 1`** и номер системы; смена системы сервером
   (через `JumpCommand`) не пересобирает `StarSystemModel` на клиенте и не сопровождается варпом.
7. **Путеводитель и рынок — дети `SystemFlightView`.** Их состояние (выбранная статья, счётчик
   «предзаказов») живёт только пока открыта сцена полёта.

### 1.4. События: что происходит сейчас и что сохраняется

| Событие | Где обрабатывается | Что уходит в мир | Сохраняется? |
|---|---|---|---|
| Новая игра | `MainMenu.OnNewGame` | `GameContext.StartNew(random seed)` → `UniverseOverview` (без симуляции) | Фейковый сейв из `UniverseOverview.DemonstrationSaveLoadAsync` |
| Продолжить | `MainMenu.ContinueAsync` | Читает `save.World.WorldSeed`, остальное выбрасывает; → `UniverseOverview` | — (сразу перезаписывается фейком) |
| Карта системы | `MainMenu.OnSystemMap` | Новая сцена, свой `_simTime`, ни одной команды | — |
| Полёт по системе | `MainMenu.OnFlight` | Новый `GameServer` + `GameClient`, `SetCurrentSystem(0, firstStationSystem)` | — |
| Выбор цели `T` | `SystemFlightView.CycleTarget` | `SetTargetCommand(1, seq, bodyIndex)` | Нет |
| Посадка на планету `F` | `SystemFlightView` → `DockCommand` | Стыковка в радиусе `SystemModel.DockRadius` | Нет |
| Стыковка со станцией `G` | `SystemFlightView` → `DockStationCommand` | Стыковка в радиусе `StationDockRadius` | Нет |
| Рынок `M` (только при `DockedStation`) | `SystemFlightView.HandleCommands` | `BuyCommodityCommand`/`SellCommodityCommand`; запасы станции меняются в `StationMarket` | Нет |
| Бортовой ПК `C` | `SystemFlightView.HandleCommands` | `ComputerLoad/Run/StopCommand`; ВМ крутится в `WorldSimulation.StepComputer` | Нет |
| Путеводитель `H`/`F1` | `SystemFlightView` → `GuidePanel.HandleKey` | Ничего (локальное состояние панели) | Не нужно |
| Прыжок | **UI отсутствует**; в ядре есть `JumpCommand(TargetGalaxyIndex)` | `ApplyJump`: −25% топлива, риск уничтожения, `SetCurrentSystem(clamp(galaxy), 0)` — всегда система 0, не соседняя система | Нет |
| `Esc` в полёте | `SystemFlightView._Process` (поллинг) | Ничего; сброс модалок; при отсутствии модалки — варп и выход в меню | **Нет** (выход = потеря прогресса) |
| Закрытие окна | нигде | — | Нет |

Итог: единственное «сохранение» в игре — демо-запись из `UniverseOverview`, которая не содержит ни
корабля, ни мира. Реальный маппер «состояние симуляции ↔ `SaveGame`» отсутствует (это же
зафиксировано в `docs/friendslop-plan.md` и `ROADMAP.md`).

### 1.5. Чего не хватает в сохранении (`src/Core/Data/Save/*`)

`SaveGame` (v1) содержит:
- `Metadata`: имя игрока, `SavedAtUtc`, `GalaxyIndex`, `SystemIndex`, `PlanetIndex`, `PlayTimeSeconds`;
- `PlayerState`: здоровье, кредиты, реликвии, кристаллы, репутация, инвентарь, квесты;
- `ShipState`: имя, топливо/макс, корпус, щиты, боеприпасы, модули, груз (`Dictionary<string,int>`);
- `WorldState`: сид, открытые планеты/галактики, события, модификаторы экономики.

В `WorldSimulation` при этом есть, но не сохраняется:
- позиция, скорость, **ориентация (кватернион)**, угловая скорость, скалярная скорость;
- `Tick` и `SimTime` (от них зависят положения планет/станции на орбитах);
- текущие галактика/система (в metadata есть, но не восстанавливаются);
- `TargetBodyIndex`, `DockedBodyIndex`, `DockedStation`, `Destroyed`;
- `Credits` (в `PlayerState` есть, но не синхронизирован), `Fuel` (в `ShipState` есть);
- торговый трюм `_tradeCargo` (id товара → количество) и предметный `_cargo`;
- **запасы станции** `StationMarket` (меняются при покупках/продажах, а рынок создаётся заново из сида);
- состояние бортового ПК `Archi16Machine` (прошивка, RAM, регистры, PC, флаги, заряд прыжка, тревога);
- репутация `_reputation`, чат, `_jumpShip` (кэш, генерируется детерминированно — можно не сохранять);
- режим полёта и флаги ассиста (`FlightMode`, `ApproachAssistEnabled`, `FlightAssistDrag`,
  `AngularAssistDamping`) — нужны, если продолжение должно идти с той же физикой;
- очередь команд `_pending` (при сохранении в спокойный момент она пуста; иначе либо сохранять, либо
  запрещать сохранение при непустой очереди).

`WorldSimulation.InitializeShip(position, velocity, orientation, angularVelocity)` уже умеет
восстанавливать кинематику, но не умеет восстанавливать остальное: сеттеры закрыты, `GameServer`
не имеет доступа к состоянию, `Archi16Machine` отдаёт только наблюдаемый `Archi16Snapshot`
(экран/регистры/заряд), а не полное состояние ВМ. `SaveMigrations` пока пуст (`CurrentVersion = 1`).

### 1.6. Почему это ощущается как разные режимы

- В меню три равноправные «игры», между которыми нельзя перейти внутри одного мира.
- Карта — не инструмент пилота, а отдельный демо-просмотр: она не знает, где корабль, и не может
  назначить цель.
- Полёт — тоже демо: он начинается с нуля каждый раз, а выход из него уничтожает прогресс.
- «Продолжить» не продолжает, а запускает обзор вселенной с перезаписью сейва.
- Карта и полёт показывают **разные системы** и **разное время**.

---

## 2. Целевой UX

### 2.1. Главное меню — простое

Кнопки:
1. **«Продолжить»** (primary, если сейв есть; в Phase 2 показывает сводку: система, кредиты,
   игровое время). Загружает `SaveGame` и сразу запускает единую игровую сцену.
2. **«Новая игра»** — новый случайный сид, единая игровая сцена с чистого состояния.
   (Если сейв существует — в Phase 2 достаточно простого подтверждения/пометки, что автосейв
   перезапишет старое сохранение при первом сохранении.)
3. **«Путеводитель»**, **«Настройки»**, **«Выход»** — как сейчас.

Пункты «Карта системы» и «Полёт по системе» **удаляются**. Если хочется одной кнопки «Играть», это
просто обёртка над теми же двумя действиями (choice-панель), но две кнопки понятнее и не добавляют
лишний клик.

### 2.2. Единая игровая сцена (рабочее название `GameView`)

Внутри одной сцены, без `ChangeSceneToFile` при переключении режимов:

- **3D-полёт — основное состояние.** First-person кокпит, HUD, рынок, борт-ПК, путеводитель —
  всё как сейчас в `SystemFlightView`, но поверх постоянного хоста.
- **Карта системы — полноэкранный оверлей по `Tab`** (и `M`, когда не состыкованы; см. §4.6).
  Показывает **живые** положения: звезда, планеты на кеплеровых орбитах, станция, корабль
  (позиция и направление носа), выбранная цель. Время карты = `snapshot.SimTime` из авторитетной
  симуляции; **своих часов и паузы у карты нет**. Камера карты (вращение/зум) — локальная для вида.
- **Интеракции карты (Phase 2):** клик/`[` `]` — выбор тела или станции; `Enter`/`T` — назначить
  цель (`SetTargetCommand`); панель сведений: звезда (класс), список планет, станция, экономика,
  фракция, расстояние/ETA до выбранного объекта (позже — маршрут). В полёте цель сразу видна в HUD.
- **Карта не отдельный мир:** она только рендерит `StarSystemModel` + последний `SimulationSnapshot`.
  Симуляция при открытой карте продолжает идти (в одиночке и в коопе одинаково; управление сброшено,
  поэтому корабль дрейфует по инерции/тормозит по правилам `EliteAligned`).
- **Сведения о системе в игре:** панель в оверлее карты (и краткая строка в HUD). Содержимое
  `UniverseOverview` (галактика, расы, поселения, алхимия, торговля, репутация, прыжок) переезжает
  в **«Атлас/Справочник»** — внутриигровую панель, доступную с карты (например, клавиша `A` или
  вкладка) и/или из борт-ПК; строится по живой сессии, а не по захардкоженным индексам 0/0.
- **Прыжок (Phase 3):** выбор системы на галактической карте (или списке соседей), проверка
  топлива/дальности, `JumpCommand` → `WarpOverlay` → пересборка `StarSystemModel` по новым
  `GalaxyIndex/SystemIndex` из снимка. До Phase 3 прыжок из UI не показываем.
- **Выход `Esc`:** если открыта модалка/карта — закрыть её (возврат в полёт). Если открыт полёт —
  автосохранение (Phase 2) + варп + главное меню.

### 2.3. Один хост на сессию

`SessionHost` (обычный C#-класс слоя `Gameplay`, не `Node`) создаётся один раз при входе в
`GameView` и живёт до выхода в меню. Он владеет:
- `GameServer` (`WorldSimulation` — единственный источник истины);
- `LoopbackTransport` парой + `GameClient` (локальный игрок `PlayerId = 1`);
- `StarSystemModel` текущей системы (та же, что у сервера: `(worldSeed, GalaxyIndex, SystemIndex)`);
- аккумулятором фиксированного шага `1/60`, номером последовательности команд;
- состоянием «последний снимок» и подпиской на смену системы.

Карта, HUD, рынок, ПК, путеводитель — только представления и отправители команд. Ни одна панель не
создаёт второй `GameServer`/`GameClient` и не мутирует мир.

---

## 3. Архитектура сцены и состояний

### 3.1. Дерево узлов `GameView.tscn`

```text
GameView (Node3D)                               [GameView.cs — владелец SessionHost и конечного автомата]
├─ FlightWorld (Node3D)                         [FlightWorld.cs — 3D-мир полёта, бывший рендер SystemFlightView]
│  ├─ Environment (WorldEnvironment)            — sky/aurora, создаётся кодом
│  ├─ Star, StarCorona, StarLight
│  ├─ Planet_0..N (+ Atmosphere)                — обновляются из snapshot + Model
│  ├─ Station                                   — если Model.HasStation
│  ├─ Stardust (MultiMeshInstance3D)
│  └─ Camera (Camera3D, Current)
├─ HudLayer (CanvasLayer, layer = 5)
│  ├─ Scanner (ShipHud)                         — mouse_filter = Ignore
│  ├─ Status, TargetInfo, Help (Label)
│  ├─ Market (MarketPanel)                      — visible только в состоянии Market
│  ├─ Computer (ComputerPanel)                  — visible только в состоянии Computer
│  └─ Guide (GuidePanel)                        — visible только в состоянии Guide
├─ MapLayer (CanvasLayer, layer = 10)
│  └─ SystemMapOverlay (Control)                [SystemMapOverlay.cs] — visible только в состоянии Map
│     ├─ MapViewportContainer (SubViewportContainer, stretch = true, mouse_filter = Stop)
│     │  └─ SubViewport (own_world_3d = true, handle_input_locally = true, transparent_bg = false)
│     │     └─ SystemMapView (Node3D)           [SystemMapView.cs — рефакторинг StarSystemView]
│     │        ├─ Environment, Star, StarLight, Planet_i, Orbit_i, SelectionRing, ShipMarker
│     │        └─ Camera (своя орбитальная камера)
│     ├─ InfoPanel (PanelContainer + RichTextLabel) — звезда/планеты/станция/экономика/фракция/цель
│     └─ Title, Help (Label)
├─ AtlasPanel (Control)                         — Phase 2+: «Атлас/Справочник» (бывший UniverseOverview)
└─ Warp (WarpOverlay)                           — layer 90 (как сейчас; Ps1Overlay = 100 сверху)
```

Почему `SubViewport` для карты:
- у карты своя камера, свой `WorldEnvironment` и свой масштаб сцены; она не конфликтует с камерой
  кокпита и floating origin полёта;
- `SubViewportContainer` изолирует ввод карты (мышь/колесо/клик) от GUI под ним;
- `FlightWorld` на время карты можно скрыть (`Visible = false`), чтобы не рендерить два 3D-мира;
- PS1-постобработка (`Ps1Overlay`, autoload, layer 100) применяется к итоговому кадру корневого
  вьюпорта, поэтому карта получает тот же эффект бесплатно.
- Симуляция и `Snapshot` при этом не прерываются: `SystemMapOverlay` каждый кадр получает
  `snapshot` и `Model` (через `SystemMapView.SetState(model, snapshot)`) и сам только читает их.

Альтернатива (не рекомендуется сейчас): рисовать карту 2D-примитивами в `Control._Draw`. Быстрее по
весу, но выбрасывает готовый 3D-рендер орбит/планет и hover/пикинг из `StarSystemView`.

### 3.2. Конечный автомат состояний

`Docked` — **не** состояние UI: это флаг мира (`snapshot.DockedStation` / `DockedBodyIndex`),
который влияет на доступность рынка и контекст клавиши `M`. Состояния UI:

```mermaid
stateDiagram-v2
    [*] --> Flight : GameView._Ready (New или Continue)
    Flight --> Map : Tab; или M (если не DockedStation)
    Map --> Flight : Tab / M / Esc
    Flight --> Market : M (если snapshot.DockedStation)
    Market --> Flight : M / Esc
    Flight --> Computer : C
    Computer --> Flight : C / Esc
    Flight --> Guide : H / F1
    Guide --> Flight : H / F1 / Esc
    Flight --> Leaving : Esc (в полёте)
    Leaving --> [*] : сохранение + варп → MainMenu
```

Правила переходов:
- Любой переход **из `Flight`** в `Map`/`Market`/`Computer`/`Guide` вызывает
  `host.ReleaseControls()` (нулевые `MoveCommand`/`RotateCommand`), чтобы тяга/вращение не «залипли»;
  `Input.MouseMode = Visible`; соответствующая панель/слой включается; HUD-подсказки меняются.
- Любой переход **в `Flight`** (закрытие модалки): сбросить `_pressedLastFrame`/латчи клавиш
  активного состояния, `Input.MouseMode = Captured`, при необходимости пропустить первый кадр
  движения мыши. Клавиша закрытия (`Esc`/`Tab`/`M`/`H`/`C`) не должна в том же кадре вызвать
  следующее действие (сохраняем смысл `_ignoreEscapeUntilRelease`, но лучше — событийная обработка
  нажатий).
- Пока открыт `Map`/`Market`/`Guide`/`Computer`, `FlightWorld` и симуляция продолжают идти
  (`host.Step(delta)` вызывается всегда в `_Process`, кроме `Leaving`), но ввод полёта не читается.
- В `Map`: `FlightWorld.Visible = false`, `HudLayer.Visible = false` (карта непрозрачная и
  полноэкранная). В `Market`/`Computer`/`Guide`: 3D-мир и HUD остаются видны под полупрозрачной
  панелью, как сейчас.
- `Market` автоматически закрывается, если `snapshot.DockedStation` стал `false` (как сейчас).
- Если `snapshot.Destroyed` — показать сообщение/оверлей (Phase 3), ввод полёта не читать.

### 3.3. Владение вводом по состояниям

| Состояние | Кто читает ввод | Мышь | Клавиши | Что с симуляцией |
|---|---|---|---|---|
| `Flight` | `GameView` (оси/команды) + `GameView` (переходы) | `Captured` (`InputEventMouseMotion` → `_mouseRotation`) | W/S/A/D/Q/E, Shift/Ctrl/Space — полёт; `Tab` → карта; `M` → рынок при доке, иначе карта; `C` → ПК; `H`/`F1` → путеводитель; `T`, `F`, `G` — команды; `Esc` → `Leaving` | `host.Step(delta)` |
| `Map` | `SystemMapView` (камера/пикинг) + `SystemMapOverlay` (панель) + `GameView` (закрытие) | `Visible`; ЛКМ-драг — вращение, колесо — зум, клик — выбор | `Tab`/`M`/`Esc` — закрыть; `[`/`]`/стрелки — перебор тел; `Enter`/`T` — назначить цель; (`+`/`−`/`0`/`Space` **не** управляют временем — убрать) | `host.Step(delta)` продолжает идти |
| `Market` | `GameView` (как сейчас `HandleCommands`) → `MarketPanel` | `Visible` | Up/Down/W/S — выбор, `B` — купить, `N` — продать, `M`/`Esc` — закрыть | идёт (физика на стыковке не интегрируется) |
| `Computer` | `GameView` → `ComputerPanel` | `Visible` | `1–4` — прошивка, `R` — пуск, `S` — стоп, `C`/`Esc` — закрыть | идёт |
| `Guide` | `GameView` → `GuidePanel.HandleKey` | `Visible` | `GuideKeys`, `H`/`F1`/`Esc` — закрыть | идёт |
| `Leaving` | никто | `Visible` | игнорируются | шаг останавливается, идёт сохранение/варп |

Важные детали:
- `Tab` в Godot по умолчанию переключает фокус GUI. В `Flight` фокус не должен быть на `Control` с
  `FocusMode = All`; перехват `Tab` в `_UnhandledInput` с `GetViewport().SetInputAsHandled()`.
- `Esc` обрабатывать **в одном месте** (`GameView`), событием `InputEventKey { Pressed: true, Echo: false }`
  (или единым `PressedOnce`), а не одновременно поллингом в `_Process` и в `HandleCommands`, как
  сейчас в `SystemFlightView`. Иначе закрытие карты и выход в меню могут сработать в одном кадре.
- При потере фокуса окна (`NOTIFICATION_APPLICATION_FOCUS_OUT`) вызывать `host.ReleaseControls()`.
- Панели-модалки должны иметь `MouseFilter = Stop` (или перехватывать ввод до карты), чтобы клики
  не проваливались в `MapViewportContainer`.

### 3.4. `SessionHost` — эскиз API

```csharp
namespace DarkSpace.Gameplay.Session;

/// <summary>Локальный хост сессии: один мир, один сервер, один клиент на процесс.</summary>
public sealed class SessionHost : IDisposable
{
    public const int LocalPlayerId = 1;
    private const double FixedDelta = 1.0 / 60.0;

    private readonly GameServer _server;
    private readonly GameClient _client;
    private readonly LoopbackTransport _clientEnd;
    private double _accumulator;
    private long _sequence;
    private int _lastGalaxy = -1;
    private int _lastSystem = -1;

    public ulong WorldSeed { get; }
    public StarSystemModel Model { get; private set; } = null!;
    public SimulationSnapshot Snapshot { get; private set; } = null!;
    /// <summary>Система сменилась (прыжок/загрузка) — нужно пересобрать 3D-мир и модель карты.</summary>
    public event Action<StarSystemModel>? SystemChanged;

    /// <summary>Новая игра: spawn в указанной системе (по умолчанию — первая со станцией, как раньше).</summary>
    public static SessionHost StartNew(ulong worldSeed, int galaxyIndex = 0, int systemIndex = -1) { ... }

    /// <summary>Продолжение: восстановить состояние мира из сейва до подключения клиента.</summary>
    public static SessionHost FromSave(SaveGame save) { ... }

    public void Send(IGameCommand command);              // клиент → loopback → сервер → очередь команд
    public long NextSequence() => _sequence++;
    public void ReleaseControls();                       // Move(0,0,0) + Rotate(0,0,0)
    public void Step(double delta);                      // фиксированный шаг + чтение _client.Latest + SystemChanged
    public WorldSimulationState CaptureState();          // для автосохранения (чистое ядро, без I/O)
    public Task SaveAsync(string playerName);            // SaveManager.SaveAsync(SaveGameMapper.ToSave(...))
    public void Dispose();                               // отписки, Disconnect, освобождение
}
```

Создание в `FromSave` (важен порядок): `new GameServer(seed)` → `server.RestoreState(state)` →
`LoopbackTransport.CreatePair` → `new GameClient(clientEnd)` → `server.AddConnection(1, serverEnd)`.
Тогда первый же снимок, отправленный `AddConnection`, уже содержит восстановленное состояние.

`GameServer` (добавить, поведение по умолчанию не меняется):

```csharp
public WorldSimulationState CaptureState() => _simulation.CaptureState();
public void RestoreState(WorldSimulationState state) => _simulation.RestoreState(state);
public StarSystemModel SystemModel => _simulation.SystemModel; // или отдавать через событие смены системы
```

### 3.5. `GameView` — эскиз

```csharp
public partial class GameView : Node3D
{
    private enum ViewState { Flight, Map, Market, Computer, Guide, Leaving }

    private SessionHost _host = null!;
    private FlightWorld _world = null!;
    private SystemMapOverlay _map = null!;
    private ShipHud _hud = null!;
    private MarketPanel _market = null!;
    private ComputerPanel _computer = null!;
    private GuidePanel _guide = null!;
    private CanvasLayer _hudLayer = null!;
    private WarpOverlay _warp = null!;
    private ViewState _state = ViewState.Flight;

    public override void _Ready()
    {
        // Выбор запуска: Continue (GameContext.PendingSave) или New (GameContext.Session.WorldSeed).
        _host = GameContext.ConsumePendingSave() is { } save
            ? SessionHost.FromSave(save)
            : SessionHost.StartNew(GameContext.GetOrCreate().WorldSeed);
        _host.SystemChanged += OnSystemChanged;            // пересборка FlightWorld + Model для карты
        _world.Bind(_host);                                // рендер читает Model и Snapshot
        _map.Bind(_host);                                  // карта читает те же Model и Snapshot
        _map.TargetSelected += bodyIndex => _host.Send(new SetTargetCommand(SessionHost.LocalPlayerId, _host.NextSequence(), bodyIndex));
        _map.CloseRequested += () => SetState(ViewState.Flight);
        EnterState(ViewState.Flight);
    }

    public override void _Process(double delta)
    {
        if (_state == ViewState.Leaving) return;
        if (_state == ViewState.Flight)
        {
            // поллинг осей полёта + PressedOnce для T/F/G; переходы по Tab/M/C/H/Enter
        }
        else
        {
            HandleModalKeys();                             // только клавиши активного состояния
        }

        _host.Step(delta);
        SimulationSnapshot s = _host.Snapshot;
        _world.Render(s, _host.Model, delta);               // камера, планеты, станция, пыль
        UpdateHud(s);                                       // Scanner/Status/TargetInfo/Help/Market/Computer
        _computer.Snapshot = s;
        _map.SetState(_host.Model, s);                      // читает снимок; ничего не двигает
    }

    private void EnterState(ViewState next) { /* выпуск управления, MouseMode, Visible слоёв, сброс латчей */ }
    private async void LeaveToMenuAsync() { /* Leaving → CaptureState → SaveAsync + Warp → ChangeSceneToFile(MainMenu) */ }
    private void OnSystemChanged(StarSystemModel model) { /* _world.Rebuild(model); _map.SetModel(model); _warp.Play(...) */ }
}
```

### 3.6. Рефакторинг существующего кода с минимальной поломкой

**`SystemFlightView.cs` (989 строк) делится на три части:**

1. `SessionHost` — поля `_server`, `_client`, `_accumulator`, `_commandSequence`, `StartLocalHost()`,
   цикл `_server.Step(FixedDelta)` из `_Process`, `Send`-обёртки. Никаких `Node`/`Input`.
2. `FlightWorld : Node3D` — `BuildScene()`, `BuildStation()`, `BuildStardust()`, `UpdatePlanets()`,
   `UpdateCamera()`, `UpdateStardust()`, `CameraBasis`, `Wrap`, `ToGodot`. Методы `Build*` получают
   `StarSystemModel` и `worldSeed` параметрами (сейчас читают `GameContext.GetOrCreate().WorldSeed`
   внутри каждого шейдера — заменить на поле хоста). Добавить `Rebuild(StarSystemModel model)`
   (удалить и пересоздать процедурные узлы) и `SetActive(bool)`.
3. `GameView` — ввод, конечный автомат, модалки, HUD-лейблы, `LeaveToMenuAsync`.

**`StarSystemView.cs` (524 строки) → `SystemMapView : Node3D`:**

- убрать `GameContext.GetOrCreate()`, `GetGalaxy(0)`, `StarSystemGenerator.GenerateSystem(galaxy, 0)`,
  собственный `_simTime`, `_timeScale`, `HandleKey` с `Esc → MainMenu` и управлением временем;
- `SetModel(StarSystemModel model)` / `SetState(StarSystemModel model, SimulationSnapshot snapshot)`;
  позиции планет — `model.BodyPosition(i, snapshot.SimTime)`, станция — `model.StationPosition(snapshot.SimTime)`
  (при наличии), корабль — маркер по `snapshot.Position`/`snapshot.Orientation`
  (с тем же `ToGodot`, что и в полёте), цель — `snapshot.TargetBodyIndex`;
- выбор: клик/`[` `]` меняет только локальный `_selected` и подсветку; `Enter`/`T` поднимает
  `event Action<int> TargetSelected` (индекс тела) — наружу, в `GameView`, который шлёт
  `SetTargetCommand`; для станции — отдельное событие или индекс `-2` (позже);
- `UpdateInfo()` остаётся, но получает данные из `Model`/`SystemData` и дополняется сведениями о
  системе (класс звезды, экономика, фракция, станция, расстояние от корабля);
- визуал карты (сферы, орбитальные кольца, `SelectionRing`, hover) переиспользуется как есть.

**`SystemFlightView.tscn` / `StarSystemView.tscn`:** после переноса кода сцены-режимы больше не
нужны (см. §7).

---

## 4. Сохранение и продолжение

### 4.1. Что должно сохраняться, чтобы продолжить сессию

| Группа | Поля | Зачем |
|---|---|---|
| Мир | `WorldSeed`, `GalaxyIndex`, `SystemIndex`, `Tick`, `SimTime` | Восстановить систему и фазы орбит |
| Корабль | `Position`, `Velocity`, `Speed` (выводится), `Orientation` (кватернион), `AngularVelocity`, `Fuel`, `DockedStation`, `DockedBodyIndex`, `TargetBodyIndex`, `Destroyed` | Точное продолжение полёта/стыковки |
| Управление/физика | `ThrustCommand`, `RotationCommand`, `FlightMode`, `ApproachAssistEnabled`, `FlightAssistDrag`, `AngularAssistDamping` | Поведение после загрузки = до сохранения |
| Экономика | `Credits`, `TradeCargo`, `StationStock` текущей системы | Рынок не «сбрасывался» после загрузки |
| Предметы/репутация | `ItemCargo`, `Reputation`, `ChatLog` | Полнота состояния |
| Борт-ПК | полное состояние `Archi16Machine` (прошивка, RAM, регистры, PC, флаги, заряд, тревога) | Продолжить программу с того же места |
| Метаданные | имя игрока, `SavedAtUtc`, `PlayTimeSeconds` | Заголовок «Продолжить» |

Не сохраняются (транзиентные): состояние UI (`ViewState`, открытая статья путеводителя, камера
карты, наведение мыши, `IsOpen` панелей, счётчик «предзаказов»). После загрузки всегда `Flight`,
карта закрыта, мышь захвачена.

### 4.2. Схема сохранения v2

`SaveGame.CurrentVersion = 2`; `SaveMigrations.Migrate`: `v1 → v2` — просто поднять версию
(новые поля получают значения по умолчанию; старый сейв даёт спавн по умолчанию в системе из
`Metadata`, без корабля — это лучше, чем падать). Совместимость JSON обеспечивает `Newtonsoft.Json`
(отсутствующие поля = дефолты); неизвестные новые поля в старой сборке не ломают чтение, но
версия > текущей по-прежнему отклоняется.

Новые/расширенные типы (все — простые DTO, без Godot-типов):

```csharp
// src/Core/Data/Save/SavePrimitives.cs
public sealed class SaveVector3 { public double X { get; set; } public double Y { get; set; } public double Z { get; set; } }
public sealed class SaveQuaternion { public double X { get; set; } public double Y { get; set; } public double Z { get; set; } public double W { get; set; } = 1.0; }

// ShipState (дополнить)
public SaveVector3 Position { get; set; } = new();
public SaveVector3 Velocity { get; set; } = new();
public SaveQuaternion Orientation { get; set; } = new();
public SaveVector3 AngularVelocity { get; set; } = new();
public bool DockedStation { get; set; }
public int DockedBodyIndex { get; set; } = -1;
public int TargetBodyIndex { get; set; } = -1;
public bool Destroyed { get; set; }
public Dictionary<int, int> TradeCargo { get; set; } = new();
public Archi16SavedState? Computer { get; set; }        // прошивка, RAM, регистры, PC, флаги, заряд, тревога

// WorldState (дополнить)
public long Tick { get; set; }
public double SimTime { get; set; }
public Dictionary<int, int> StationStock { get; set; } = new(); // запасы рынка текущей системы
// PlayerState: Credits, Reputation, Inventory уже есть — маппить их.
// Metadata: GalaxyIndex/SystemIndex/PlayTimeSeconds уже есть — заполнять реально.
```

`Archi16SavedState` — сериализуемая копия полного состояния ВМ; для этого в `Archi16Machine`
добавить `ExportState()` / `ImportState(...)` (не меняя `CaptureSnapshot()`/`Archi16Snapshot`, чтобы
не трогать digest).

### 4.3. API ядра

```csharp
// src/Core/Simulation/WorldSimulationState.cs — переносимый DTO полного состояния мира
public sealed record WorldSimulationState(
    ulong WorldSeed, long Tick, double SimTime, int GalaxyIndex, int SystemIndex,
    Vector3D Position, Vector3D Velocity, double Speed, Quaternion Orientation, Vector3D AngularVelocity,
    Vector3D ThrustCommand, Vector3D RotationCommand,
    int TargetBodyIndex, int DockedBodyIndex, bool DockedStation, bool Destroyed,
    double Credits, double Fuel,
    FlightMode FlightMode, bool ApproachAssistEnabled, double FlightAssistDrag, double AngularAssistDamping,
    IReadOnlyDictionary<int, int> TradeCargo, IReadOnlyDictionary<int, int> ItemCargo,
    IReadOnlyDictionary<FactionType, int> Reputation, IReadOnlyDictionary<int, int> StationStock,
    Archi16State Computer, IReadOnlyList<string> ChatLog);

// WorldSimulation (добавить; существующее поведение и golden не меняются)
public WorldSimulationState CaptureState();
public void RestoreState(WorldSimulationState state);
//   проверки: WorldSeed совпадает; Galaxy/System в диапазоне; все double конечны;
//   Orientation нормализуется; Fuel в [0, MaxFuel]; _pending очищается; _jumpShip = null.
//   StationMarket: CaptureStock()/RestoreStock() (добавить в StationMarket).

// src/Core/Data/Save/SaveGameMapper.cs (чистое ядро)
public static class SaveGameMapper
{
    public static SaveGame ToSave(WorldSimulationState state, string playerName, long playTimeSeconds);
    public static WorldSimulationState ToSimulationState(SaveGame save); // для v1 — state по умолчанию в системе из Metadata
}
```

`GameServer`: `CaptureState()`, `RestoreState(state)` (см. §3.4). `SessionHost`: `CaptureState()` /
`SaveAsync()` / `FromSave(save)`.

### 4.4. Триггеры автосохранения

- **Выход в меню по `Esc` из полёта** — обязательно: `Leaving` → `CaptureState()` → `SaveAsync()` +
  `WarpOverlay.Play(0.65f)` → `ChangeSceneToFile(MainMenu)` (дождаться и сохранения, и варпа;
  ошибку записи логировать, но выпускать в меню).
- **Стыковка/отстыковка станции, посадка/взлёт, завершение прыжка** — сохранять после смены
  состояния (событие в `GameView` при изменении `DockedStation`/`SystemIndex` относительно прошлого
  кадра), с дебаунсом.
- **После крупных сделок** (опционально, с дебаунсом 1–2 с) или по клавише ручного сохранения (если
  появится).
- **Закрытие окна** (`NOTIFICATION_WM_CLOSE_REQUEST`): запросить сохранение и только потом
  `GetTree().Quit()`; в Phase 2 можно ограничиться `Esc`-выходом и задокументировать, что закрытие
  окна крестиком не сохраняет (или включить `AutoAcceptQuit = false` и обработать).
- Файл пишется атомарно (`SaveManager.SaveAsync`), бэкапы уже есть. Пока идёт запись, повторное
  сохранение не запускается (флаг `_saving`/очередь из одного последнего запроса).

### 4.5. Загрузка («Продолжить»)

```csharp
// MainMenu.ContinueAsync (Phase 2)
SaveLoadResult result = await session.SaveManager.LoadAsync();
if (result.Status is SaveLoadStatus.Loaded or SaveLoadStatus.Recovered && result.Save is { } save)
{
    GameContext.SetPendingSave(save);                 // GameSession.PendingSave
    ChangeSceneWithWarp(GameViewScene);               // GameView сам заберёт сейв через ConsumePendingSave()
}
else { /* статус в строке меню; не запускать игру с потерей прогресса */ }
```

`GameSession.PendingSave` (или `GameContext.PendingSave` + `ConsumePendingSave()`): одноразовая
передача загруженного `SaveGame` из меню в `GameView`. После `ConsumePendingSave()` ссылка
обнуляется, чтобы повторный вход в сцену не «продолжил» старый сейв неожиданно.
Кнопка «Продолжить» активна, если существует основной файл **или** бэкапы; в Phase 2 можно показать
метаданные из сейва (система/кредиты/время).

---

## 5. `SimulationSnapshot` и детерминизм

### 5.1. Достаточно ли снимка для единого UI?

Да, для Phase 1–2 **менять `SimulationSnapshot` не нужно**:

- В снимке уже есть: `Tick`, `SimTime`, `Position`, `Velocity`, `Speed`, `Orientation`,
  `AngularVelocity`, `GForce`, `TargetBodyIndex`, `DockedBodyIndex`, `DockedStation`,
  `StationName`, `TradeCargo`, `Market`, `Credits`, `Fuel`, `ShipMass`, `RemainingDeltaV`,
  `GalaxyIndex`, `SystemIndex`, `SystemName`, `Economy`, `Faction`, `Destroyed`, `Cargo`,
  `ChatLog`, `Computer` (`Archi16Snapshot`), `Thrust`, `Rotation`.
- Звезда, планеты, орбиты, станция, их радиусы и `StationDockRadius` **не** передаются в снимке,
  потому что детерминированно вычисляются из `(WorldSeed, GalaxyIndex, SystemIndex)`:
  `StarSystemGenerator.GenerateSystem(galaxy, idx)` → `new StarSystemModel(system)` (или
  `StarSystemModel.Create(galaxy, idx)`). Клиент уже имеет доступ к сиду через `SessionHost`/
  `GameSession`/`GameContext`. Позиции тел — `model.BodyPosition(i, snapshot.SimTime)`,
  станции — `model.StationPosition(snapshot.SimTime)`. То же самое делает `SystemFlightView`
  (`UpdatePlanets`), и так же должна делать карта.
- При смене системы (прыжок) снимок сам приносит новые `GalaxyIndex/SystemIndex`; `SessionHost`
  сравнивает их с прошлыми и пересобирает `StarSystemModel`, поднимая `SystemChanged`.
  **Клиент никогда не должен использовать свой `SystemIndex` для чего-то, кроме проверки
  расхождения со снимком.**

Чего в снимке нет и что понадобится только позже:
- для галактической карты/прыжка — списка соседних систем и дальности (считается на клиенте из
  `GalaxyGenerator` по сиду; серверная валидация — в ядре при `JumpCommand`);
- для кооператива — массива игроков/шариков, позиций нескольких кораблей (отдельная задача
  friendslop, снимок v2);
- для «Атласа» — данные о расах/городах/предметах генерируются по сиду на клиенте.

Если всё же добавлять поля в `SimulationSnapshot` (например, `DockedStationRadius` или `Scan`):
`SnapshotDigest` сериализует **все** публичные свойства записи, поэтому любое новое поле меняет
схему digest и golden hash `600cd6a6…` (см. `docs/simulation-replay.md`). Это допустимо только
осознанно: обновить схему digest/документацию/константу в `SimulationReplayTests` и проверить, что
физика не изменилась. В Phase 1–2 таких полей не требуется.

### 5.2. Детерминизм и влияние на golden replay

- `WorldSimulation` по умолчанию (новый мир, стандартный профиль, `EliteAligned`, старт в
  галактике 0/системе 0) **не должен менять поведение**: спавн, порядок тика, физика, ВМ остаются
  прежними → `EliteGolden` и все physics/replay тесты остаются зелёными без пересчёта.
- `RestoreState`/`CaptureState` — новые методы; они не вызываются в обычном конструкторе и в
  `SimulationReplay`, поэтому на golden не влияют. Обязательный тест: состояние после
  `RestoreState` побитово совпадает (по `SnapshotDigest`) с исходным, и продолжение симуляции из
  восстановленного состояния с теми же командами даёт тот же digest, что и непрерывный прогон.
- `InitializeShip` уже есть и используется тестами — `RestoreState` может опираться на него, но
  должен также восстанавливать `DockedBodyIndex`/`DockedStation` (осторожно: `InitializeShip`
  сбрасывает `DockedBodyIndex = -1`).
- Карта не имеет собственного времени: удаление `_simTime += delta * _timeScale` из
  `StarSystemView` устраняет единственный источник расхождения «карта живёт по своим часам».
- UI не мутирует мир: выбор на карте → `SetTargetCommand`; всё остальное — команды через
  `GameClient`. Это сохраняет детерминизм и сразу пригодно для кооператива (клиент-наблюдатель).
- Новые команды (Phase 3: прыжок в конкретную систему) добавляют значение в `CommandType` и ветку
  `CommandCodec` — golden не затрагивают, но требуют тестов кодека и `WorldSimulation`.

---

## 6. Фазы внедрения

### Phase 1 (S/M) — «Играть → единый полёт, карта как оверлей, сведения о системе»

**Цель:** убрать три режима из меню; новая игра и «Продолжить» (пока по сиду) попадают в
`GameView`; полёт первичен; `Tab`/`M` открывает живую карту-оверлей; HUD и модалки работают как
раньше. Сохранения — как сейчас (сид), без реального восстановления прогресса.

Задачи:
1. `SessionHost`: вынести создание `GameServer`/`LoopbackTransport`/`GameClient`, выбор стартовой
   системы (первая со станцией в галактике 0 — сохранить текущее поведение), фиксированный шаг,
   `Send`, `ReleaseControls`, `NextSequence`, событие `SystemChanged`.
2. `FlightWorld`: вынести из `SystemFlightView` построение и обновление 3D-сцены полёта; убрать
   чтения `GameContext` из `BuildScene` (передавать `WorldSeed`/`Model`).
3. `SystemMapView`: рефакторинг `StarSystemView` — без `GameContext`, без собственного времени,
   `SetState(model, snapshot)`, маркер корабля, выбор → событие `TargetSelected`, без `Esc`/паузы.
4. `SystemMapOverlay` + сцена: `SubViewportContainer/SubViewport/SystemMapView`, панель сведений
   (звезда, планеты, станция, экономика, фракция, расстояние до выбранной цели), подсказки,
   `CloseRequested`/`TargetSelected`.
5. `GameView.tscn/.cs`: конечный автомат `Flight/Map/Market/Computer/Guide/Leaving`; HUD-узлы
   перенести из `SystemFlightView.tscn`; `Tab`/`M` (контекстно), `Esc`, захват мыши, сброс
   управления при открытии модалок, `T`/`F`/`G`/`C`/`H`/`F1`/рынок как раньше; карта в Phase 1
   показывает цель, `Enter`/`T` в карте — назначить цель (если успеваем — это уже полезная
   интеракция; иначе переносится в Phase 2 без изменения архитектуры).
6. `MainMenu.tscn/.cs`: удалить кнопки и обработчики «Карта системы»/«Полёт по системе»; «Новая
   игра» → `GameView.tscn`; «Продолжить» → загрузить сейв, `StartNew(save.World.WorldSeed)` →
   `GameView.tscn` (в Phase 1 без полного восстановления; ошибки показывать в статус-строке);
   обновить подсказки. `UniverseOverview.tscn` из меню больше не вызывается.
7. Старые сцены: `SystemFlightView.tscn` и `StarSystemView.tscn` вывести из потока (см. §7).

Файлы Phase 1:
- **новые:** `src/Gameplay/Session/SessionHost.cs`, `src/Gameplay/Ship/FlightWorld.cs`,
  `src/Gameplay/GameView.cs`, `src/Gameplay/GameView.tscn`,
  `src/Gameplay/Universe/SystemMapView.cs`, `src/Gameplay/Universe/SystemMapOverlay.cs`,
  `src/Gameplay/Universe/SystemMapOverlay.tscn`;
- **изменяемые:** `src/UI/Menus/MainMenu.cs`, `src/UI/Menus/MainMenu.tscn`;
- **удаляемые/заменяемые после переноса:** `src/Gameplay/Universe/StarSystemView.cs/.tscn`,
  `src/Gameplay/Ship/SystemFlightView.cs/.tscn` (или оставить `.tscn` как тонкую обёртку над
  `GameView` на один релиз; `.cs`-логику не дублировать).

Тесты:
- Core: изменений нет → `dotnet test tests/UnitTests` (453) и `tests/IntegrationTests` (13) должны
  пройти без правок; сборка `dotnet build DarkSpace.sln` без предупреждений.
- UI smoke: `--headless --path . --quit-after 120` для `MainMenu.tscn`; запуск `GameView.tscn`
  напрямую (headless) на 120+ кадров — в логе нет ошибок C#/шейдеров/нод; проверить, что
  `SystemMapOverlay` не падает без GUI.
- Визуальная проверка (gl_compatibility, movie-capture/скриншоты): меню без двух кнопок; новая
  игра → полёт; `Tab` → карта с живыми планетами/кораблём/целью; закрытие карты → полёт без
  залипшей тяги; `Esc` → меню; повторный вход из меню → новый полёт с `t=0`.

Риски: регрессии при разрезании `SystemFlightView` (держать перенос 1:1, затем чистить);
`Tab` перехватывается GUI-фокусом; двойная обработка `Esc`; залипание управления/мыши при смене
состояний; два 3D-мира (скрывать `FlightWorld` на карте); `SubViewport` и `Ps1Overlay` (проверить
визуально); шейдеры/окружение карты в `SubViewport` (свой `World3D`, камера `Current` внутри
вьюпорта).

### Phase 2 (M/L) — интеракции карты + реальное сохранение/продолжение

**Цель:** карта — полноценный навигационный инструмент; игра сохраняется и продолжается с того же
места; «Атлас» заменяет `UniverseOverview`.

Задачи:
1. Карта: выбор тел/станции, `Enter`/`T` → `SetTargetCommand`, подсветка текущей цели из снимка,
   панель сведений с расстоянием/ETA (простая оценка по `MaxSpeed`/текущей скорости, без влияния на
   мир), маршрут/линия до выбранной цели (визуально), зум на корабль/цель. Опционально: `2D`-сетка
   орбит/подписи.
2. Сохранение v2: `SaveVector3`/`SaveQuaternion`/`Archi16SavedState`, расширение `ShipState`/
   `WorldState`, `SaveMigrations` v1→v2, `StationMarket.CaptureStock/RestoreStock`,
   `Archi16Machine.ExportState/ImportState`, `WorldSimulation.CaptureState/RestoreState`
   (с проверками и нормализацией), `GameServer.CaptureState/RestoreState`, `SaveGameMapper`.
3. `SessionHost.FromSave`, `CaptureState/SaveAsync`; `GameContext`/`GameSession.PendingSave` +
   `ConsumePendingSave`; `MainMenu.ContinueAsync` → `GameView` с восстановлением; кнопка
   «Продолжить» с проверкой основного файла/бэкапов и статусом ошибок; сводка в меню (опционально).
4. Автосейв: выход по `Esc` (сохранение + варп), стыковка/отстыковка, посадка/взлёт, прыжок,
   обработка закрытия окна; защита от параллельных записей; лог результата.
5. «Атлас/Справочник»: `AtlasPanel` (Control, прокручиваемый RichText) с разделами «Галактика»,
   «Система», «Расы», «Поселения», «Алхимия», «Торговля/Репутация» по живой сессии; открывается с
   карты (например, `A`) или из борт-ПК; `UniverseOverview.cs/.tscn` удалить, `ConduitBackdrop`
   переиспользовать как фон атласа/меню при желании.
6. Убрать `SystemFlightView`/`StarSystemView` файлы (если не удалены в Phase 1), обновить
   `MEMORY.md`/`ROADMAP.md`.

Тесты:
- Unit (Core): `SaveMigrations` v1→v2; round-trip `WorldSimulation → CaptureState → SaveGameMapper →
  SaveSerializer/SaveManager → Load → RestoreState → CaptureSnapshot` (digest совпадает); продолжение
  из восстановленного состояния = непрерывный прогон (digest после N тиков с одинаковыми
  командами); сохраняются `DockedStation`, цель, топливо/кредиты, трюм, запасы рынка, состояние
  ВМ; `SaveManager` пишет/читает v2, бэкапы; golden `EliteGolden` не изменился; `CommandCodec`
  не затронут.
- Интеграционные: loopback `GameServer.RestoreState` → `AddConnection` отдаёт восстановленный
  снимок; клиент видит то же, что до сохранения.
- UI smoke/визуально: новая игра → стыковка → покупка → `Esc` в меню → «Продолжить» → тот же
  корабль/кредиты/трюм/система/время; `Esc` в полёте больше не теряет прогресс; карта назначает
  цель, HUD её показывает; «Атлас» открывается и закрывается, ввод не залипает.

Риски: сериализация структур (`Vector3D`/`Quaternion`, enum-ключи `Dictionary<FactionType,int>`) —
использовать явные DTO и тесты; async-сохранение при выходе (не менять сцену до завершения записи
или гарантировать, что запись идёт в отдельный файл и переживёт смену сцены); забытые поля
состояния (проверять по списку приватных полей `WorldSimulation`/`Archi16Machine`); изменение
`Archi16Snapshot`/`SimulationSnapshot` случайно меняет digest — не трогать их.

### Phase 3 (L) — галактическая карта, прыжки, готовность к кооперативу

**Цель:** торговый цикл «купил → прыгнул в другую систему → продал»; один и тот же `GameView`
готов к нескольким игрокам.

Задачи:
1. Ядро: команда прыжка в выбранную систему в галактике (расширить `JumpCommand` или новый
   `JumpToSystemCommand(GalaxyIndex, SystemIndex)`): проверка топлива/дальности, расход топлива,
   `SetCurrentSystem(targetGalaxy, targetSystem)`, детерминированный риск; `CommandCodec`/тесты.
   Сейчас `ApplyJump` всегда уводит в систему 0 и тратит 25% топлива — для исследования галактики
   этого мало.
2. `GalaxyMapOverlay` (или вкладка карты): системы галактики из `GalaxyGenerator` по сиду,
   расстояния/дальность прыжка, выбор цели, прогноз топлива/риска, `JumpCommand`; `WarpOverlay` на
   время перехода; `SessionHost.SystemChanged` → `FlightWorld.Rebuild`, `SystemMapView.SetModel`,
   сброс выбора/камеры карты.
3. Обработка `Destroyed` (гибель при прыжке): экран/оверлей результата, возврат в меню,
   сохранение/удаление сейва по правилам.
4. Кооп-подготовка: `SessionHost` разделить на «хост (шагает сервер)» и «клиент (только шлёт
   команды и читает снимки)»; `PlayerId` из handshake/Welcome вместо константы 1;

   `IMessageTransport` — ENet-адаптер по `docs/friendslop-plan.md`; карта/панели/конечный автомат
   не зависят от того, локальный это хост или сеть; в мультиплеере карта не ставит симуляцию на
   паузу и ничего не двигает локально; сохранение делает только хост.
5. По желанию: `SessionHost` не создаёт `GameServer`, если передан внешний сервер/транспорт
   (constructor injection), чтобы `GameView` был одним и тем же для одиночки и кооператива.

Тесты:
- Unit: `JumpToSystemCommand` (валидация, топливо, смена системы, детерминизм, codec round-trip),
  риск/уничтожение, дальность прыжка; сохранение после прыжка (новая система, рынок новой системы,
  старые запасы не теряются, если решим хранить по системам).
- Integration: два клиента на loopback-сервере видят одну систему/позиции; прыжок, инициированный
  одним, доходит до обоих; `CaptureSnapshot` один на тик (при рефакторинге рассылки).
- UI smoke: карта галактики → выбор системы → прыжок → варп → новая система в полёте и на карте;
  повторный прыжок; выход/продолжение в новой системе.

Риски: рост объёма сети (снимок JSON каждый тик), рассинхрон модели системы при прыжке, хранение
рынков нескольких систем, детерминизм при смене системы посреди симуляции (орбитальное время
общее, `SetCurrentSystem` не сбрасывает `SimTime` — сохранить это поведение), golden не должен
меняться от добавления новых команд.

---

## 7. Что делать с `UniverseOverview` и `StarSystemView`

**`UniverseOverview` (`src/UI/Menus/UniverseOverview.cs/.tscn`) — убрать как режим и как сцену.**
- В Phase 1: исключить из меню и потока (кнопки «Новая игра»/«Продолжить» ведут в `GameView`);
  перестать вызывать `DemonstrationSaveLoadAsync` (фейковый сейв — прямой баг, портящий
  «Продолжить»).
- Содержимое не выбрасывать, а перенести:
  - живая информация о текущей системе (звезда, планеты, станция, экономика, фракция, поселения) →
    панель сведений `SystemMapOverlay` (Phase 1) и `AtlasPanel` (Phase 2);
  - галактика/расы/алхимия/репутация/прыжок → разделы `AtlasPanel` («Атлас/Справочник»),
    доступного из игры (карта/борт-ПК/путеводитель), с данными из `SessionHost`/`GameSession`, а не
    из захардкоженных `GetGalaxy(0)`/системы 0;
  - `ConduitBackdrop` — оставить как визуальный ресурс (фон атласа/карты/меню), не удалять.
- После переноса контента (Phase 2) удалить `UniverseOverview.cs/.tscn`; в `MainMenu.cs` убрать
  константу `UniverseOverviewScene`.

**`StarSystemView` (`src/Gameplay/Universe/StarSystemView.cs/.tscn`) — переиспользовать как
компонент, а не как сцену-режим.**
- Код перерабатывается в `SystemMapView : Node3D` (без `GameContext`, без собственных часов, без
  перехода в меню по `Esc`) и встраивается в `SystemMapOverlay` через `SubViewport`.
- `StarSystemView.tscn` после этого не нужен в меню и потоке; удалить его вместе с
  `StarSystemView.cs` (история остаётся в Git). Если нужен «стенд» для отладки карты — тонкая
  сцена `SystemMapOverlay`/`GameView` уже его заменяет.

**`SystemFlightView` (`src/Gameplay/Ship/SystemFlightView.cs/.tscn`) — растворить в `GameView` +
`SessionHost` + `FlightWorld`.** После Phase 1 (или Phase 2) удалить `.cs`; `.tscn` либо удалить,
либо на один переходный релиз оставить пустую сцену-редирект на `GameView.tscn`, чтобы старые
внешние запуски/скрипты не падали.

---

## 8. Открытые вопросы (решить до/во время реализации)

1. **`M` на карте vs рынок.** Рекомендация: `Tab` — карта всегда; `M` — рынок при стыковке, карта
   вне стыковки; в подсказках показывать контекст (`M — рынок` / `M — карта`). Альтернатива —
   оставить `M` только за рынком и открывать карту только `Tab` (меньше конфликтов, но нужно
   переучить подсказки).
2. **Идёт ли симуляция при открытой карте.** Рекомендация: да, идёт (одинаково для одиночки и
   кооператива, без клиентской паузы). Если в одиночке нужна пауза — отдельная серверная команда
   паузы (Phase 3), а не локальные часы карты.
3. **Карта в `SubViewport` vs 2D.** Рекомендация: `SubViewport` + переработанный `StarSystemView`:
   максимум переиспользования и живые орбиты. 2D-вариант — только если визуально/по
   производительности не устроит.
4. **Хранить ли запасы рынка по всем посещённым системам** или только текущей. Для Phase 2
   достаточно текущей системы; для полноценного торгового цикла (Phase 3) — словарь
   `"galaxy:system" → stock`.
5. **Судьба `Speed`/`ThrustCommand`/`RotationCommand` в сохранении.** Для точного продолжения
   сохранять все; это дёшево и снимает расхождение после загрузки.
6. **Закрытие окна крестиком** в Phase 2: либо обрабатывать `NOTIFICATION_WM_CLOSE_REQUEST` с
   сохранением, либо явно задокументировать, что сохраняет только выход по `Esc`/автосейв-события.

---

*Связанные документы: `AGENT.md` (правила), `MEMORY.md` (состояние и известные проблемы),
`ROADMAP.md` (P5.5, P6), `docs/simulation-replay.md` (golden digest), `docs/friendslop-plan.md`
(кооператив и снимок v2).*
