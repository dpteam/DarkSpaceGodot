# Dark Space — полётная модель: игровые системы, данные, управление, HUD и интеграция

**Дата:** 2026-12-14
**Статус:** design-only. Код, тесты, шейдеры и конфиги не менялись; создан только этот документ.
**Область:** game/system-слой поверх `docs/flight-model-dynamics.md`: корпуса и модули, ENG-пипсы,
кривая массы, груз/топливо/кредиты, буст, конфигурация (шасси/люк), HUD 640×480, команды, снимок,
сохранение, роадмап и тесты.

**Связанные документы:**
- `docs/flight-model-dynamics.md` — сырые уравнения 6DOF, FA ON/OFF, тензор инерции, интегратор,
  формулы сил/моментов, `RigidBodyProfile`, `ThrusterCurve`, `HullFlightTable`. **Не редактировался.**
- `docs/gameplay-audit.md` — MVP «Смена», контракты/смены, лимит трюма 50, заправка, тосты.
- `docs/unification-plan.md` — `SessionHost`, реальный сейв v2, `WorldSimulationState`, digest v5.
- `docs/landing-plan.md` — `LandingPhase`, `LandingSnapshot`, заход/касание/взлёт.
- `docs/simulation-replay.md` — golden v4 (`e8b1b987…`), правила ручного ревью hash.

---

## 0. Краткое резюме (TL;DR)

1. **Два слоя, один источник истины на слой.** Наш документ владеет *игровыми коэффициентами и
   правилами* (каталоги корпусов/модулей, лоадаут, ENG-пипсы, кривая массы, груз/топливо/кредиты,
   буст-состояние, штрафы шасси/люка, отказы, HUD). `flight-model-dynamics.md` владеет *сырой
   динамикой* (тензор инерции, силы/моменты, FA ON/OFF, интегратор, жёсткий предел скорости).
   Числа корпуса и кривой массы **берутся из `flight-model-dynamics.md` §2, §4–§6**, а не
   дублируются другими значениями.
2. **Калибровка V2:** таблица корпуса при **4 ENG-пипсах** совпадает с текущими ощущениями
   (`MaxSpeed 4.0`, `α_pitch 5.0`, `α_roll 4.5`, `α_yaw 1.75`, `MaxAngularRate 1.8`,
   `ThrustFactor 1.0`), при 0 пипсах — 60 % от номинала. Дефолт V2 — `EngPips = 4`.
   В Legacy-режиме пипсы, масса груза и буст не меняют физику (golden v4 не трогаем).
3. **Кривая тяги:** `OptMass = 100`, `MaxMass = 150` (сток); ниже `optMass` — `eff = m/opt`,
   выше — `1 − ((m−opt)/(max−opt))²`, на `maxMass` — 0. Полная масса:
   `50 (корпус/фикс. модули) + ArmorMass + ModuleMass (трюм) + 0.5 × единицы TradeCargo + Fuel`.
   Сток на старте: `100 = optMass`, `eff = 1.0`. Полный стоковый трюм (50 ед. = 25 массы):
   `m = 125`, `eff = 0.75`, `V_cap = 3.0` (4 пипса), `α_pitch = 3.0`.
4. **MVP «Смена» (сток):** один корпус `smena` (геометрия wedge 8×5×1.5, масса 50), один стоковый
   тяговый модуль `thruster_2e`, стоковая броня `armor_stock` (масса 0), трюм `rack_50` (50 ед.,
   масса 0), бак `tank_50` (50 ед. топлива). Остальные модули — каталог и Phase C (оснащение).
5. **Экономика и безопасность:** `ApplyBuyCommodity` ограничивает покупку свободным трюмом **и**
   массой: все действия, увеличивающие массу (покупка груза, заправка, установка модуля), обязаны
   оставлять `eff ≥ 0.25` (для стока это `m ≤ 143.30`). Это исключает `eff = 0` и softlock из
   нормальной игры; сам `eff = 0` в ядре трактуется как «двигатели заглушены» (по динамике), плюс
   HUD-предупреждение и план спасения в Phase C.
6. **Буст и конфигурация — по `flight-model-dynamics.md`:** `SetBoostCommand(active)` (удержание `B`),
   `V_boost = 1.6·V_cap`, `BoostThrustFactor 2.0`, длительность ≤ 2 с, кулдаун 4 с, затухание
   оверспида `0.5 SU/с²`, буст запрещён при шасси/люке/суперкруизе/доке. Базовые штрафы деплоя из
   динамики: шасси 0.85, люк 0.90 (по всем осям: скорость/тяга/манер), буст и суперкруиз/прыжок
   запрещены. Примеры владельца (0.6/0.5) — допустимый тюнинг `DeployProfile`, но **не** текущий
   baseline (см. §6.1 и §8.9).
7. **Управление:** текущие клавиши сохраняются. `G` — это **стыковка со станцией**, а не шасси;
   `F` — посадка на планету; `X` — суперкруиз. Новые свободные клавиши: `Z` — FA, `B` — буст,
   `PageUp/PageDown` (или `]`/`[`) — ENG-пипсы ±1, `L` — шасси, `K` — грузовой люк, `,`/`.` —
   стрейф, `R`/`V` — подъём/спуск, `U` — заправка (на станции), `O` — оснащение (Phase C).
8. **Снимок:** одно init-свойство `FlightSnapshot Flight` в `SimulationSnapshot` (позиционный
   конструктор не меняется), поля согласованы с `flight-model-dynamics.md` §8.1. Старый JSON без
   `Flight` читается с дефолтом `LegacyDefault`; новый JSON старым клиентом игнорируется.
   Digest повышается до **v5** только одним согласованным релизом (вместе с полями динамики и,
   если успевает, `Landing` из `landing-plan.md`). Golden пересматривается вручную.
9. **Главные пробелы сейчас:** нет каталога корпусов/модулей и лоадаута (есть только
   `ShipPhysicsProfile.Default` и декоративный `ShipData`); `TradeCargo` без лимита и массы; нет
   заправки; `ShipHud` хардкодит `FuelMass` и не показывает ENG/массу/буст/FA/шасси; отказы
   `SetSupercruiseCommand` и покупок молчаливые; сейв хранит только сид; `WorldSimulation` не умеет
   CaptureState/RestoreState. Всё это закрывается фазами A–C (§8.6).
10. **MVP cut line:** корпус `smena`, стоковые модули, ENG 0..4 + HUD, кривая массы + груз/лимит
    трюма + заправка, буст/оверспид, штрафы шасси/люка + хуки посадки, FA-бейдж и тосты отказов,
    команды/снимок v5/тесты. За скобками: SYS/WEP, щиты, тепло, оружие, броня как боевая защита,
    оснащение в UI (Phase C), cargo scoop, спасение/сброс груза, G-лимитер.

---

## 1. Аудит текущих систем (код и документы)

### 1.1. Корабль, модули, экономика

| Система | Где в коде | Фактическое состояние | Пробел для полётной модели |
|---|---|---|---|
| Профиль корабля | `src/Core/Systems/Physics/ShipPhysicsProfile.cs` (`Default`) | `readonly record struct`: `DryMass 50`, `FuelMass 50`, `Thrust 50`, `ExhaustVelocity 60`, `AngularAcceleration 5`, `MaxAngularRate 1.8`, `AngularDamping 3`, `Lateral/ReverseThrustFactor 1`, `MaxSpeed 4.0`, `SpeedAcceleration 0.5`, `TurnResponsiveness 14`, `Pitch/Yaw/RollAuthority 1.0/0.35/0.9`. `Validate()`, `TotalMass`, `DeltaVBudget`, `RemainingDeltaV`. | Единственный «корпус»; нет таблицы 0/4 пипсов, массы брони/груза, кривой тяги, boost, deploy-множителей. `DryMass` смешивает корпус и всё сухое. |
| Процедурные корабли | `src/Core/Data/ShipData.cs`, `src/Core/Generation/ShipGenerator.cs` | 8 классов (`ShipType`: Scout, Trader, Frigate, Cruiser, Battleship, Miner, Courier, Science), случайные `CargoCapacity`, `MaxSpeed`, `Maneuverability`, `Armor`, `Shields`, `PowerDraw`, `JumpRange`, строковые `Modules` (в т.ч. «Кофемашина «Вера»»). Используются только в `WorldSimulation.ApplyJump` (`_jumpShip`) для риска `BlackHoleTravel`. | Не связаны с игроком и полётом; другие единицы/смыслы (`Armor 10..800`, `CargoCapacity` тонны). Не смешивать с новым каталогом; оставить для NPC/прыжка. |
| Состояние корабля в сейве | `src/Core/Data/Save/ShipState.cs` | `Name`, `Fuel 100`, `MaxFuel 100`, `HullIntegrity 100`, `ShieldIntegrity 100`, `Ammunition`, `Modules` (строки), `Cargo` (имя→кол-во). | Нет id корпуса/тяги/брони/трюма/бака, ENG, FA, boost, gear/hatch; дефолты `100` не совпадают с боевым `MaxFuel = 50`. |
| Торговый трюм и предметы | `WorldSimulation._tradeCargo`, `_cargo`; `BuyCommodityCommand`, `SellCommodityCommand`, `BuyItemCommand`, `SellItemCommand` | `_tradeCargo`: id товара → целое, **без лимита и массы**; `_cargo`: id предмета → целое, **без лимита**, покупка/продажа без стыковки и без эффектов. `TradeCargo`/`Cargo` в снимке. | Нет `CargoCapacity`, массы груза, ограничения покупки, уведомлений об отказе. `Cargo` предметов UI не показывает; в MVP массой не считаем. |
| Топливо | `WorldSimulation.Fuel`, `MaxFuel => _profile.FuelMass` (50); расход в `EliteAligned`/`Newtonian`/суперкруизе | Топливо — масса; полная тяга `ṁ = 50/60 = 0.8333/с` (60 с), суперкруиз `0.05/с`; при `Fuel == 0` тяга 0. В V2 расход станет экспоненциальным (`83.18 с`, см. динамику). | Нет бака как модуля, заправки, `MaxFuel` в снимке (`ShipHud` берёт `ShipPhysicsProfile.Default.FuelMass`). |
| Кредиты и рынок | `WorldSimulation.Credits` (старт 1000), `StationMarket` (17 товаров), `MarketSystem` (24 предмета) | Покупка/продажа commodities только на стыковке; продажа ×0.82; запасы не восстанавливаются и сбрасываются при `SetCurrentSystem`. UI — только `MarketPanel` (B/N по 1 шт., без сообщений об отказе). | Нет трат на заправку/оснащение; нет сообщений «трюм полон/нет денег/нет запаса». |
| Бортовой ПК | `src/Core/Computers/Archi16Machine.cs`, `ComputerPanel.cs` | Детерминированная 16-битная ВМ, 4 прошивки, заряд `JUMP_CHARGE` до 1000 (~16.7 с), порты `SPEED`, `FUEL`, `DOCKED`. | Заряд ни на что не влияет; в MVP не трогаем. |
| Контракты/смены | `docs/gameplay-audit.md` (design-only) | В коде нет `MissionGenerator`, `RunState`, `Notices`, лимита трюма. | Наш слой даёт экономические хуки (кредиты, трюм, заправка, оснащение), но не реализует контракты. |
| Визуал корабля/оснащение | — | В кокпите нет модели корабля; `ShipHud` — 2D-отрисовка. Панели оснащения нет. | `OutfittingPanel` — Phase C. |

### 1.2. Как корабль представлен в ядре, сервере, клиенте, снимке

- **Ядро:** `WorldSimulation` (`src/Core/Simulation/WorldSimulation.cs`, 1145 строк) — единственный
  источник истины. Состояние полёта: `_position`, `_velocity`, `_orientation`, `_angularVelocity`,
  `_speed`, `_supercruiseSpeed`, `_thrustCommand`, `_rotationCommand`, `_flightMode` (default
  `EliteAligned`), `_flightAssistDrag`, `_angularAssistDamping`, `_frameBodyIndex/_frameOffset`
  (локальный фрейм планеты), `DockedStation`, `DockedBodyIndex`, `Destroyed`, `Fuel`, `Credits`,
  `_tradeCargo`, `_cargo`, `_computer`. Команды: `IGameCommand` → `Enqueue` → `Advance(dt)` применяет
  очередь до шага физики; UI не мутирует мир напрямую.
- **Сеть:** `GameServer` (`src/Core/Network/GameServer.cs`) принимает `NetMessageType.Command`,
  декодирует `CommandCodec.Decode`, проверяет **только** `command.PlayerId == playerId` и кладёт в
  `WorldSimulation.Enqueue`; после каждого `Step` рассылает `CaptureSnapshot()` через
  `MessageCodec.EncodePayload` (JSON). `GameClient` хранит `Latest` и отправляет команды через
  `CommandCodec.Encode`; без предсказания. `NetworkMessage`/`MessageCodec` — Newtonsoft JSON,
  `TypeNameHandling.None`.
- **Локальный хост:** `SystemFlightView.StartLocalHost()` создаёт `GameServer(worldSeed)` +
  `LoopbackTransport.CreatePair` + `GameClient`, жёстко `PlayerId = 1`, ищет первую систему
  галактики 0 со станцией, вызывает `_server.SetCurrentSystem(0, systemIndex)`. Своего
  `SessionHost`/`GameView` в коде ещё нет (есть только план `unification-plan.md`).
- **Снимок:** `SimulationSnapshot` — позиционная запись из 32 параметров (`WorldSeed`, `Tick`,
  `SimTime`, `Position`, `Velocity`, `Speed`, `Orientation`, `AngularVelocity`, `GForce`, `Thrust`,
  `Rotation`, `TargetBodyIndex`, `DockedBodyIndex`, `DockedStation`, `StationName`, `TradeCargo`,
  `Market`, `Credits`, `Fuel`, `ShipMass`, `RemainingDeltaV`, `GalaxyIndex`, `SystemIndex`,
  `SystemName`, `Economy`, `Faction`, `Destroyed`, `Cargo`, `ChatLog`, `Computer`, `Supercruise`).
  Нет `MaxFuel`, грузоподъёмности, эффективного `MaxSpeed`, ENG/boost/FA/gear/hatch, причины отказа.
- **Digest:** `SnapshotDigest.FormatVersion = "darkspace-snapshot-v4"`; канонический JSON всех
  публичных свойств, сортировка ключей ordinal, `double` округляются до 6 знаков. Любое новое
  публичное свойство снимка меняет hash. Текущий golden:
  `e8b1b987e593fae67129462f08bdd52e46760ae307a3605bd2e11ed46c7844a8` (seed `0x51A7`, 660 тиков).
- **Сохранение/«Продолжить»:** `SaveGame` v1 (`Metadata`, `Player`, `Ship`, `World`),
  `SaveMigrations` только поднимает версию. `MainMenu.ContinueAsync` читает сейв, берёт **только**
  `save.World.WorldSeed`, вызывает `GameContext.StartNew(seed)` и запускает `GameScene`
  (`SystemFlightView.tscn`) — кредиты, топливо, трюм, позиция, система и модули теряются.
  `WorldSimulation.CaptureState/RestoreState` и `SaveGameMapper` отсутствуют (см.
  `unification-plan.md` §4). `UniverseOverview` с фейковым сейвом из основного потока убран, но
  класс ещё существует.
- **Итог:** для multiplayer/loopback новые игровые поля должны быть в `WorldSimulation`, командах
  `IGameCommand` + `CommandCodec`, `SimulationSnapshot`; никаких прямых записей в мир из UI.

### 1.3. Управление в `SystemFlightView` (фактические привязки)

`SystemFlightView.HandleCommands` — поллинг `Input.IsKeyPressed` + `PressedOnce` (латч по
`_pressedLastFrame`); мышь — `InputEventMouseMotion` в `_UnhandledInput`; модалки обрабатываются
раньше полётных клавиш и возвращают управление через `return`.

| Действие | Клавиша сейчас | Команда/реализация | Замечания |
|---|---|---|---|
| Тангаж | `W`/`S` или `↑`/`↓` | `RotateCommand.Pitch ±1` | `+pitch` — нос вверх; проверено тестами. |
| Крен | `A`/`D` или `←`/`→` | `RotateCommand.Roll ∓1` | `A` — влево, `D` — вправо. |
| Рыскание | `Q`/`E` | `RotateCommand.Yaw ∓1` | В `EliteAligned` эффективность 0.35; V2 FA ON дополнительно `AssistYawFactor 0.7`. |
| Мышь | движение | `_mouseRotation` (pitch/yaw), затухание `exp(-10·dt)` | Крен мышью не задаётся. |
| Тяга вперёд/назад | `Shift` или `Space` — `+1`; `Ctrl` — `−1` | `MoveCommand.Forward` через `ReadThrust` (сглаживание `1−exp(−9·dt)`) | Стрейф/лифт из UI всегда `0`; `MoveCommand.Strafe/Lift` ядро поддерживает. |
| Цель | `T` | `CycleTarget` → `SetTargetCommand` | В карте `Tab` — выбор, `Enter`/`T`/`Space` — назначить. |
| Посадка на планету | `F` | `DockCommand` | Только в радиусе `DockRadius`; газовые гиганты пока не запрещены (в `landing-plan.md` — запрет). |
| Стыковка со станцией | `G` | `DockStationCommand` | **Не шасси!** В `DockedStation` `M` открывает рынок. |
| Суперкруиз | `X` | `SetSupercruiseCommand(1, seq, !s.Supercruise)` | Отказы молчаливые; нет тоста/причины. |
| Рынок | `M` (только при `DockedStation`) | открывает `MarketPanel`; `B` — купить 1, `N` — продать 1, `W/S`/`↑/↓` — выбор | Вне стыковки `M` ничего не делает. |
| Карта системы | `Tab` | открывает `SystemMapOverlay`; `W/S/↑/↓/←/→` — выбор, `Enter/T/Space` — цель, `Tab/Esc` — закрыть | Оверлей полноэкранный, `ReleaseFlightControls` перед открытием. |
| Бортовой ПК | `C` | `1–4` — прошивка, `R` — пуск, `S` — стоп, `C/Esc` — выход | `R`/`S` заняты только внутри модалки. |
| Путеводитель | `H` или `F1` | `GuidePanel` | |
| Выход | `Esc` | варп и `MainMenu.tscn` | **Без сохранения**; прогресс теряется. |

**Чего нет:** стрейфа/лифта в представлении, FA toggle, буста, ENG-пипсов, шасси, грузового
люка, заправки, оснащения. `G` нельзя занимать под шасси без смены привычной стыковки; `X` уже
суперкруиз; `F` — посадка; `R`/`S`/`B` свободны в полёте, но заняты в модалках ПК/рынка (модалки
обрабатываются раньше и возвращают `return`, поэтому конфликта нет). `PageUp/PageDown` уже входят
в `GuideKeys`, но только в модалке путеводителя — в полёте свободны.

### 1.4. HUD, панели, оверлеи

| Элемент | Файл | Что есть | Чего нет |
|---|---|---|---|
| `ShipHud` (`Hud/Scanner`) | `src/Gameplay/Ship/ShipHud.cs` | Процедурный `_Draw`: прицел-крест; маркер вектора скорости (`VelocityMarker`, смещение 78px, порог 0.05); шкала скорости (обычная 0..`MaxSpeed`; суперкруиз 0..200, «СВХ»); засечка локального лимита; шкала «ТЯГА»; G с цветами 6/9 g; шкала крена; сканер-эллипс с блипами и дистанцией цели; справа только «ТОПЛИВО» (доля от `ShipPhysicsProfile.Default.FuelMass` — **хардкод**). | FA ON/OFF, ENG-пипсы, масса/opt/max, буст/кулдаун/оверспид, шасси/люк, перегруз, тост отказа, тангажная лестница/горизонт (`AttitudeReadout` есть в Core, но не выведен), цвет скорости при оверспиде/бусте. |
| `Hud/Status` | `SystemFlightView.tscn`, `UpdateHud` | 4 строки: `Тяга N%`, `Скорость`/`СУПЕРКРУИЗ`, `Δv`, `Топливо`; слева сверху. | FA/режим, масса, груз, причина ограничения. |
| `Hud/TargetInfo` | там же | Справа сверху: цель/дистанция, `→ F: посадка`, `→ G: стыковка`, `СТЫКОВКА… → M: рынок`, `ПОСАДКА: …`. | Нет подсказки «U: заправка»; нет тоста отказа. |
| `Hud/Help` | там же | Одна длинная строка клавиш внизу (offset `-140..-118`, шрифт 10, autowrap). | Не влезут новые клавиши; нужна компактная 2–3-строчная версия и полный список в путеводителе. |
| `MarketPanel` (`Hud/Market`) | `MarketPanel.cs` | Таблица 17 товаров: покупка/продажа/запас/в трюме; кредиты; выбор и `B`/`N`. | Нет `ТРЮМ N/50`, причины отказа, free-mass; нет `N/50` в снимке. |
| `ComputerPanel` (`Hud/Computer`) | `ComputerPanel.cs` | CRT-экран 32×12, прошивки, заряд. | — |
| `GuidePanel` (`Hud/Guide`) | `src/UI/Guide/GuidePanel.cs` | 8 разделов, 50 статей. | Нет статьи «Полёт и энергия» с новыми клавишами (обновить контент/тесты). |
| `SystemMapOverlay` (`Hud/MapOverlay`) | `SystemMapOverlay.cs` | Живая карта по `Model` + `Snapshot`: орбиты, планеты, станция, корабль, цель; панель сведений (топливо/кредиты/заряд ПК и т.д.). | Нет ETA/`MaxSpeed` с учётом пипсов/массы (можно не добавлять в MVP). |
| Оверлеи | `Ps1Overlay` (autoload, слой 100), `WarpOverlay` (autoload/слой 90), `ConduitBackdrop` | Постобработка PS1, варп-переход. | — |

**Главный UX-пробел:** отказы `SetSupercruiseCommand`, `DockStationCommand`, `DockCommand`,
`BuyCommodityCommand`, `Refuel` и новых команд сейчас не имеют канала «почему не сработало».
Нужен детерминированный код отказа в снимке + тост в HUD (см. §7.3).

### 1.5. Сводка разрывов, которые закрывает этот документ

1. Нет данных корпуса/модулей/лоадаута и их сериализации.
2. Нет ENG-пипсов (0..4), их влияния на скорость/тягу/угловые характеристики и HUD.
3. Нет кривой массы, массы брони/груза, лимита трюма, заправки.
4. Нет буста и жёсткой семантики оверспида/предела в игровом слое (динамика описана параллельно).
5. Нет штрафов шасси/люка, их связи с посадкой и запретами суперкруиза/прыжка.
6. Нет HUD для FA/ENG/массы/буста/конфигурации и тостов отказов.
7. Нет сохранения/восстановления полётного состояния и прогресса (только сид).
8. Нет экономических хуков прогрессии (заправка, оснащение).

---

## 2. Модель данных (детерминированное ядро)

### 2.1. Принципы и размещение файлов

- Всё в `src/Core` (C# 12, без Godot-типов, `double`, без `System.Random`/`DateTime` в горячем
  контуре, публичные члены с XML-документацией). Каталоги — статические неизменяемые таблицы
  (как `CommodityCatalog`), **не** зависят от сида. Сид/состояние — только лоадаут, груз, топливо,
  ENG, флаги.
- Файлы (новые, Phase A/C):
  - `src/Core/Systems/Flight/HullDefinition.cs`, `HullCatalog.cs` — корпус, таблица 0/4 пипсов,
    геометрия, дефолтные модули.
  - `src/Core/Systems/Flight/ThrusterDefinition.cs`, `ThrusterCatalog.cs`.
  - `src/Core/Systems/Flight/Modules.cs` — `ArmorDefinition`, `CargoRackDefinition`,
    `FuelTankDefinition` + `ModuleCatalog` (единый поиск по id/слоту).
  - `src/Core/Systems/Flight/ShipLoadout.cs` — id установленных модулей, `Default`, `Validate`.
  - `src/Core/Systems/Flight/FlightTuning.cs` — именованные константы игры (буст/кулдаун/масса
    груза/цена заправки/порог эффективности/тосты и т.п.).
  - `src/Core/Systems/Flight/ShipPerformanceResolver.cs` — чистые функции: масса, `ThrusterCurve`,
    лимиты пипсов, `FlightCapabilities`/`RigidBodyProfile` для V2, Δv, грузоподъёмность, проверки
    загрузки.
  - `src/Core/Systems/Flight/FlightDenial.cs` — enum причин отказа (см. §7.3).
  - `src/Core/Simulation/FlightSnapshot.cs` — наблюдаемый снимок полётного состояния (см. §8.2).
- **Не дублировать динамику:** `HullGeometry`, `ThrusterCurve`, `HullFlightTable`, `DeployProfile`,
  `RigidBodyProfile`, `MassProperties`, `FlightAssistController`, `RigidBodyDynamics` остаются в
  `DarkSpace.Core.Systems.Physics` по `flight-model-dynamics.md`. Наш `ShipPerformanceResolver`
  **собирает** `RigidBodyProfile`/эффективные параметры из каталога и лоадаута и отдаёт их V2-шагу;
  `WorldSimulation.FlightV2.cs` использует их, а не константы профиля напрямую.
- **Совместимость с `ShipPhysicsProfile`:** позиционные поля и `Default` не меняются (тесты
  `with { ... }` и `ScalePhysicsTests.ShipProfile_NewDefaults_MatchScale` остаются зелёными). В
  `ShipPhysicsProfile` уже предусмотрено init-свойство `RigidBody` (динамика §8.2); V2-лоадаут
  обновляет активный `RigidBodyProfile`/`EffectiveMaxSpeed` при смене модулей/массы/пипсов.
  Legacy-путь продолжает читать `ShipPhysicsProfile` как раньше.

### 2.2. Корпус (`HullDefinition`)

Поля: `Id`, `DisplayName`, `BaseMass` (сухая масса корпуса с фиксированными модулями, **без**
брони/груза; для V2 `DryMass = 50`), `Geometry` (`HullGeometry` из динамики), `FlightTable`
(`HullFlightTable`: значения при 0 и 4 ENG-пипсах, включая `BoostSpeedFactor`),
`BaseSpeedAcceleration` (0.5 SU/с²), `StockF_opt` (50.0 — тяга стокового модуля при `optMass`),
`DefaultThrusterId`, `DefaultArmorId`, `DefaultRackId`, `DefaultTankId`. `HeatFactor` не
моделируется; поле не вводим до тепловой системы.

**Стоковый корпус `smena` — «Смена»** (единственный в MVP):

| Параметр | Значение | Источник/смысл |
|---|---|---|
| `BaseMass` | 50.0 | Совпадает с `ShipPhysicsProfile.DryMass`; фиксированные модули входят сюда. |
| `Geometry` | wedge `L=8.0`, `W=5.0`, `H=1.5` | Плоский клин: `I_yaw > I_pitch > I_roll` (динамика §2.2); влияет на моменты, не на скорость напрямую. |
| `MaxSpeed` | 0 пипсов **2.4**, 4 пипса **4.0** SU/с | 4 пипса = текущий `MaxSpeed`; 2 пипса = 3.2; 1/3 = 2.8/3.6. |
| `PitchAccel` | 0: **3.0**, 4: **5.0** рад/с² | 4 пипса = текущий `AngularAcceleration`; 2 пипса = 4.0. |
| `RollAccel` | 0: **2.7**, 4: **4.5** рад/с² | 2 пипса = 3.6. |
| `YawAccel` | 0: **1.05**, 4: **1.75** рад/с² | `0.35·PitchAccel`; 2 пипса = 1.4. |
| `MaxAngularRate` | 0: **1.2**, 4: **1.8** рад/с | 2 пипса = 1.5; по осям умножается на `Authority` 1.0/0.35/0.9. |
| `ThrustFactor` | 0: **0.5**, 4: **1.0** | 2 пипса = 0.75; умножает силы всех линейных двигателей и расход топлива. |
| `BoostSpeedFactor` | **1.6** | Не зависит от пипсов; `V_boost = 1.6·V_cap`. |
| Дефолтные модули | `thruster_2e`, `armor_stock`, `rack_50`, `tank_50` | Стоковый лоадаут. |

Интерполяция (динамика §4): `val(p) = val0 + (val4 − val0)·(p / 4.0)` для целого `p ∈ 0..4`.
При `p = 4`, `m = 100`, без деплоя V2 совпадает с текущими числами профиля; при `p = 0` —
60 % от номинала. В Legacy-режиме таблица не применяется: физика идёт по `ShipPhysicsProfile`.

> **Важно для примеров:** в V2 «текущие» 4.0 SU/с и `α 5.0` соответствуют **4 пипсам**, а не 2.
> Ниже (§3.2) приведены 0/2/4. Владелец может поменять дефолт на 2 пипса позже — это одна
> константа `FlightTuning.DefaultEngPips`, но тогда изменится стартовое ощущение V2.

### 2.3. Тяговые модули (`ThrusterDefinition`, `ThrusterCatalog`)

Поля: `Id`, `DisplayName`, `ModuleClass` (2/3), `Rating` (E/D/C), `OptMass`, `MaxMass`,
`ThrustScale`, `PowerDraw` (справочно, в MVP не расходуется), `Price` (кредиты).

| Id | Название | Класс/рейтинг | `OptMass` | `MaxMass` | `ThrustScale` | `PowerDraw` | Цена |
|---|---|---|---:|---:|---:|---:|---:|
| `thruster_2e` | «Смена-2E» (сток) | 2 / E | 100.0 | 150.0 | 1.00 | 2.0 | 0 |
| `thruster_2d` | «Смена-2D» | 2 / D | 120.0 | 190.0 | 1.05 | 2.5 | 2200 |
| `thruster_3c` | «Смена-3C» | 3 / C | 150.0 | 230.0 | 1.15 | 3.2 | 6500 |

- `Curve = new ThrusterCurve(OptMass, MaxMass)` (динамика §5.1).
- `F_opt = OptMass · Hull.BaseSpeedAcceleration · ThrustScale` (для стока `100·0.5·1.0 = 50 = Thrust`;
  для D `120·0.5·1.05 = 63`, для C `150·0.5·1.15 = 86.25`). При `m ≤ OptMass` номинальное
  ускорение `F_opt/OptMass = BaseSpeedAcceleration · ThrustScale` (0.5 / 0.525 / 0.575 SU/с²).
- В MVP доступен только `thruster_2e`; остальные — каталог и Phase C. `PowerDraw` в MVP не
  проверяется (нет силовой сети); это честное поле данных, а не «фальшивый бар».
- Суммарная масса модулей в MVP: масса трюма (`rack.Mass`) входит в `ModuleMass`; бак/шасси/люк
  аппаратной массы не добавляют (она уже в `BaseMass = 50`).

### 2.4. Броня, трюмы, баки, встроенные модули

**Броня** (`ArmorDefinition`: `Id`, `Name`, `ArmorMass`, `Protection` (хук будущего боя/урона),
`Price`). `ArmorMass` добавляется к массе **сверх** `BaseMass = 50` (как в динамике §5.2), поэтому
стоковая броня имеет массу 0 и не ломает тесты `with { DryMass = ... }`.

| Id | Название | `ArmorMass` | `Protection` | Цена | Комментарий |
|---|---|---:|---:|---:|---|
| `armor_stock` | «Штатная обшивка» | 0.0 | 100 | 0 | Входит в базовую массу корпуса; сток. |
| `armor_composite` | «Композитная броня» | 20.0 | 180 | 2500 | Phase C; `m +20` → `eff 0.84` при полном баке. |
| `armor_military` | «Военная броня» | 30.0 | 300 | 6000 | Phase C; `m +30` → `eff 0.64` при полном баке. |

`Protection` в MVP не влияет на полёт и не показывается как «щит» (щитов и урона нет). В
будущем бою `Protection` — множитель урона/поглощения; `ShipState.HullIntegrity` (0–100) —
отдельная целостность, требует отдельной унификации.

**Грузовые трюмы** (`CargoRackDefinition`: `Id`, `Name`, `Capacity` ед., `Mass`, `Price`):

| Id | Название | Ёмкость, ед. | Масса | Цена |
|---|---|---:|---:|---:|
| `rack_50` | «Трюм 50» (сток) | 50 | 0.0 | 0 |
| `rack_80` | «Трюм 80» | 80 | 5.0 | 1800 |
| `rack_120` | «Трюм 120» | 120 | 8.0 | 4200 |

`CargoCapacity = rack.Capacity` (в MVP одна ячейка трюма; несколько стоек — позже).
`UsedCargo = Σ TradeCargo.Values`; `CargoMass = UsedCargo · FlightTuning.TradeCargoUnitMass`
(`0.5` массы за единицу товара). Единица товара в `CommodityCatalog` имеет разные подписи
(`т`, `кг`, `г`), но для кинематики **все единицы считаются одинаковой грузовой единицей 0.5** —
осознанная абстракция; иначе баланс массы стал бы непрозрачным. `Item`-груз (`_cargo`, 24 предмета)
в MVP массу не добавляет и в трюм-лимит не входит (у него нет UI/эффектов; не ломаем
`WorldSimulationTests.Buy_ThenSell_*`).

**Топливные баки** (`FuelTankDefinition`: `Id`, `Name`, `Capacity` ед. массы топлива, `Price`):

| Id | Название | Ёмкость | Цена |
|---|---|---:|---:|
| `tank_50` | «Бак 50» (сток) | 50.0 | 0 |
| `tank_75` | «Бак 75» | 75.0 | 1200 |
| `tank_100` | «Бак 100» | 100.0 | 2800 |

`MaxFuel = tank.Capacity`; единица топлива = 1.0 массы. Аппаратная масса бака уже в `BaseMass`.
Замена бака на меньший запрещена, если `Fuel > newCapacity` (отказ `FuelExceedsTank`), чтобы не
«сжигать» топливо молча.

**Встроенные (несъёмные) модули:** `landing_gear` и `cargo_hatch` — всегда установлены, состояние
`LandingGearDeployed`/`CargoHatchOpen` в рантайме. Щит, оружие, heat, scoop-механика — не в MVP.

### 2.5. Лоадаут, состояние и происхождение данных

```csharp
public sealed record ShipLoadout(
    string HullId, string ThrusterId, string ArmorId, string CargoRackId, string FuelTankId)
{
    public static ShipLoadout Default => new("smena", "thruster_2e", "armor_stock", "rack_50", "tank_50");
    public void Validate(); // все id существуют и подходят к слоту, иначе ArgumentException
}
```

- **Статика (не сохраняется, не сидируется):** `HullCatalog`, `ThrusterCatalog`, `ModuleCatalog`,
  `FlightTuning` — таблицы кода. Цены, массы, таблицы 0/4, кривые — константы.
- **На сущность/сейв:** `ShipLoadout` (5 id), `EngPips` (int 0..4, default 4), `FlightAssist`
  (bool, default true), `BoostTimeRemaining`, `BoostCooldownRemaining`, `LandingGearDeployed`,
  `CargoHatchOpen`; выводимые `ArmorMass`, `ModuleMass`, `CargoMass` не хранятся, а считаются
  резолвером из id + `_tradeCargo` + `Fuel`. `Fuel`, `TradeCargo`, `Credits`, `Cargo` уже в мире.
- **Сид:** каталог от сида не зависит. Если позже понадобится «ассортимент станции», он будет
  считаться `DeterministicRandom(SeedHelper.Combine(system.Seed, "outfitting"))`, но в MVP все
  модули Phase C доступны на любой станции (проще и тестируемее).
- **Неизвестные id при загрузке/восстановлении:** `ShipLoadout.Validate()` бросает для команд;
  `RestoreState`/загрузка сейва с неизвестным id — fallback на соответствующий стоковый модуль +
  запись в лог (не роняем игру); тест на это.
- **Разрешение производительности (`ShipPerformanceResolver`)** — чистая функция без аллокаций в
  горячем цикле:
  - вход: `ShipLoadout`, `Fuel`, `cargoUnits`, `EngPips`, `gearDeployed`, `hatchOpen`, текущий
    `RigidBodyProfile`/`ShipPhysicsProfile`, `FlightModelKind`;
  - выход: `ArmorMass`, `ModuleMass`, `CargoMass`, `TotalMass`, `Curve(OptMass, MaxMass)`,
    `Efficiency`, `MaxSpeed` (`V_cap`), `BoostMaxSpeed` (`V_boost`), `ThrustFactor`/`F_opt`,
    `MaxSpeed` по пипсам, `F_opt`, `DryMass` (без топлива), `CargoCapacity`, `MaxFuel`,
    `EffectiveRigidBodyProfile` (для V2), `IsOverloaded` (`eff == 0`).

### 2.6. Сериализация: команды, снимок, сейв

- **Команды:** новые записи `IGameCommand` + значения `CommandType` **в конец** enum (не смещать
  существующие значения) + ветки `CommandCodec` (см. §8.1). Поля JSON: `pips` (int), `enabled`
  (bool), `active` (bool), `deployed` (bool), `open` (bool), `moduleId` (string); отсутствующие
  поля декодируются в безопасные значения (`-1`/`false`/`""`) и отклоняются валидацией.
- **Снимок:** `SimulationSnapshot` получает init-свойство `Flight` (см. §8.2); старый JSON без
  него даёт `FlightSnapshot.LegacyDefault`. Позиционный конструктор не меняется — меньше правок в
  тестах и внешних вызовах.
- **Сохранение:** поля добавляются в `ShipState` (см. §8.4) с дефолтами; реальное сохранение
  состояния мира реализуется в сейве v2 (`unification-plan.md`); до этого новые поля в v1 не
  восстанавливаются, но и не ломают сериализацию.

---

## 3. Power distributor / ENG-пипсы

### 3.1. Решение для MVP

- **Одна линия ENG, `EngPips ∈ {0,1,2,3,4}`**, `int`, default **4** в V2 (Legacy — команда
  игнорируется, физика не меняется). SYS/WEP не вводим: щитов и оружия нет, пустые категории
  были бы «фальшивыми барами» (позиция `ShipHud.DrawSystems`/`gameplay-audit.md`).
- **Нет расхода/регенерации/ёмкости** в MVP: пипсы — положение распределителя, меняется
  мгновенно и бесплатно. Опциональный конденсатор ENG (заряд 0..1, тратится бустом, регенерация
  `0.08 + 0.05·p`/с) — Phase C+, только если появится реальный потребитель; в снимок и тесты MVP
  не тащим.
- **Команда:** `SetEngPowerCommand(PlayerId, Sequence, int Pips)` — `CommandType.SetEngPower`,
  JSON `{"type":"SetEngPower","playerId":1,"sequence":N,"pips":2}`. В `WorldSimulation`:
  - V2: `Pips` вне 0..4 → **reject** без изменения состояния, `LastDenial = EngPipsOutOfRange`;
    валидное значение обновляет `EngPips` и пересчитывает коэффициенты на следующем шаге.
  - Legacy: команда безопасно игнорируется (снимок до v5 не меняется); в UI пипсы показываем
    только для V2/после v5.
- **Область действия:** пипсы влияют на обычный полёт (V2, `EliteAligned` + FA ON/OFF). Суперкруиз
  и `JumpCommand` их **игнорируют** (фиксированные 200/40/0.05 и 25 % топлива); менять пипсы в
  суперкруизе можно, эффект — после выхода. Автосброс суперкруиза проверяет 16-SU конверт по
  базовому `profile.MaxSpeed = 4.0`, а не по `V_cap(p)` (согласовано с динамикой §4).
- **Жизненный цикл:** новые песоны/новый корабль → 4; `SetCurrentSystem`/`JumpCommand`/`InitializeShip`
  сохраняют `EngPips` (часть лоадаута/настроек пилота), сбрасывают только транзиентные boost/gear/hatch;
  `RestoreState`/сейв восстанавливают точное значение. Визуально значение по умолчанию — 4
  заполненные клетки.
- **UI/клавиши:** `PageUp` — +1, `PageDown` — −1 (по одному шагу на нажатие, `PressedOnce`, без
  автоповтора удержанием); опциональные алиасы `]`/`[`. Числовые `1–4` не занимаем: они уже
  выбирают прошивку ПК в модалке и понадобятся для SYS/WEP. В `_help` — `PgUp/PgDn — ENG`. В
  `SystemFlightView` отправлять команду только если новое значение отличается от
  `s.Flight.EngPips`; в модалках ввод не читается. HUD — 4 клетки в правом блоке (§7.2).

### 3.2. Формула и примеры 0 / 2 / 4

Для каждого параметра `X` таблицы корпуса (`MaxSpeed`, `ThrustFactor`, `PitchAccel`, `RollAccel`,
`YawAccel`, `MaxAngularRate`):

```
X(p) = X0 + (X4 − X0) * (p / 4.0),   p = EngPips ∈ {0,1,2,3,4}
```

Стоковый корпус `smena`, `m = 100 = OptMass` (`eff = 1.0`), без шасси/люка, FA ON, без буста:

| Параметр | 0 пипсов | 2 пипса | 4 пипса (как текущий профиль) |
|---|---:|---:|---:|
| `MaxSpeed` (`V_cap`), SU/с | 2.40 | 3.20 | **4.00** |
| `ThrustFactor` (× силы и расхода) | 0.50 | 0.75 | **1.00** |
| `F_main = F_opt·eff·ThrustFactor`, ед. силы | 25.0 | 37.5 | **50.0** |
| Линейное ускорение `a = F_main/m`, SU/с² | 0.25 | 0.375 | **0.50** |
| `PitchAccel` (`α` момента RCS), рад/с² | 3.00 | 4.00 | **5.00** |
| `RollAccel`, рад/с² | 2.70 | 3.60 | **4.50** |
| `YawAccel`, рад/с² | 1.05 | 1.40 | **1.75** |
| `MaxAngularRate` (общий предел `ω`), рад/с | 1.20 | 1.50 | **1.80** |
| Предел pitch `ω·1.0`, рад/с (°/с) | 1.20 (68.8) | 1.50 (85.9) | **1.80 (103.1)** |
| Предел roll `ω·0.9`, рад/с (°/с) | 1.08 (61.9) | 1.35 (77.3) | **1.62 (92.8)** |
| Предел yaw `ω·0.35`, рад/с (°/с), FA OFF | 0.42 (24.1) | 0.525 (30.1) | **0.63 (36.1)** |
| Yaw в FA ON `× AssistYawFactor 0.7`, рад/с (°/с) | 0.294 (16.8) | 0.3675 (21.1) | **0.441 (25.3)** |
| `V_boost = 1.6·V_cap`, SU/с (если буст разрешён) | 3.84 | 5.12 | **6.40** |
| Макс. `g` на развороте `V_cap·MaxAngularRate / g₀` | 2.88 g | 4.80 g | **7.20 g** (жёлтая зона > 6 g) |

Что именно делает каждый множитель (по формулам динамики §2.3/§3/§4):
- В `SystemFlightView.ReadRotation` «скорости вращения» не задаются — представление шлёт
  нормированные оси `pitch/yaw/roll ∈ [−1,1]` (мышь/клавиши), а пределы задаёт ядро: текущий
  профиль `MaxAngularRate = 1.8` × authority `1.0/0.35/0.9` → `1.8 / 0.63 / 1.62 рад/с`
  (103.1 / 36.1 / 92.8 °/с). В V2 эти пределы интерполируются по пипсам (таблица ниже), а
  `AngularAcceleration = 5.0` рад/с² заменяется на `α_table` (3.0/4.0/5.0 и т.д.).
- `ThrustFactor(p)` умножает `F_main/F_retro/F_lat/F_vert` **и** расход `ṁ = Σ|F_i|/v_e`; топливо
  тратится быстрее на высоких пипсах.
- `PitchAccel/RollAccel/YawAccel(p)` задают `α_table(p)`, а через `τ_max = I(opt)·α_table(p)·eff·deploy`
  — моменты RCS. В FA ON тот же бюджет используют контуры стабилизации; в FA OFF — прямые моменты.
- `MaxAngularRate(p)` — поосевой `ω_cap = MaxAngularRate(p)·Authority_i·deploy` (в FA ON yaw
  дополнительно × `AssistYawFactor 0.7`); в динамике это gameplay-лимитер.
- `MaxSpeed(p)` — `V_cap` до множителей массы/деплоя; `V_boost = 1.6·V_cap`.

> Пример `G`-нагрузки: на 4 пипсах и полном ходу 4.0 SU/с разворот 1.8 рад/с даёт 7.2 g (жёлтая
> зона), на бусте 6.4 SU/с тот же разворот дал бы 11.5 g (> 9 g критической зоны). G-лимитер — не
> в MVP, но HUD обязан красить G по существующим порогам `GForce.WarningThreshold/CriticalThreshold`.

**Отказы и обратная связь:** невалидное значение → `FlightDenial.EngPipsOutOfRange`; в HUD тост
`ENG: ДОПУСТИМО 0…4`. Валидная смена пипсов не создаёт тост.

---

## 4. Масса, кривая тяги и груз

### 4.1. Формула полной массы и единицы

Согласовано с `flight-model-dynamics.md` §2.2/§5.2:

```
m_total = ShipPhysicsProfile.DryMass (Hull.BaseMass = 50, фиксированные модули)
        + ArmorMass                    (броня: 0 / 20 / 30)
        + ModuleMass                   (масса трюма: 0 / 5 / 8; бак/шасси/люк = 0)
        + CargoMass                    (0.5 × Σ TradeCargo.Values)
        + Fuel                         (0…MaxFuel; 1 ед. топлива = 1 масса)

m_dry   = m_total − Fuel               (для Δv и проверок загрузки)
```

- **`DryMass` в `ShipPhysicsProfile` остаётся 50** и означает «пустой корпус + фиксированные
  модули»; броня/груз/трюм **не** записываются в `_profile.DryMass` (чтобы `with { DryMass = ... }`
  в существующих тестах работал как раньше). В V2 `WorldSimulation` хранит `ArmorMass`,
  `ModuleMass`, `CargoMass` отдельно (как в динамике §5.2) и отдаёт `ShipMass = m_total`.
- **Снимок:** существующее поле `ShipMass` = `m_total`; в `FlightSnapshot` добавляются `DryMass`
  (без топлива) и `CargoMass`; отдельные `ModuleMass`/`ArmorMass` в снимке не нужны — они уже
  входят в `DryMass`. Этого достаточно вместе с `MaxFuel`/`OptMass`/`MaxMass`/`CargoCapacity`,
  чтобы HUD и `MarketPanel` не вычисляли массу повторно «своими» формулами.
- **Старт (сток):** `50 + 0 + 0 + 0 + 50 = 100 = OptMass`, `eff = 1.0`; `ShipMass` в снимке — 100
  (как раньше). `RemainingDeltaV = 60·ln(100/50) = 41.58883083359672` — совпадает с текущим.
- **`RemainingDeltaV`:** при `m_total < MaxMass`: `v_e·ln(m_total/m_dry)`, иначе 0 и пометка
  «перегруз»; формула Циолковского сохраняется при любой `eff(m)`, пока `ṁ = F/v_e` (динамика
  §2.4/§5.1). При 50 ед. груза (25 массы) и полном баке: `m_total = 125`, `m_dry = 75`,
  `Δv = 60·ln(125/75) = 30.65` (было 41.59).

### 4.2. Кривая эффективности (`ThrusterCurve`)

Берём функцию из `flight-model-dynamics.md` §5.1 без изменений (единственный источник):

```
Efficiency(m; opt, max) =
    m <= 0            → 0
    0 < m <  opt      → m / opt
    opt <= m <= max   → 1 − ((m − opt) / (max − opt))²
    m >  max          → 0

SpeedFactor(m) = 1.0                 при m <= opt
                 Efficiency(m)        при opt < m <= max
                 0                    при m > max
```

Свойства: непрерывна; `eff(opt) = 1`; ниже `opt` падает линейно (при `m=50` → 0.5, при `m=80` →
0.8); выше `opt` падает квадратично, с нулевой производной справа от `opt` (плавный вход), на
`maxMass` ровно 0. «Ниже optMass падает» — это осознанная цена слишком лёгкого корабля для
тяжёлого двигателя; «выше optMass падает сильнее» — квадратично, плюс растёт сама масса.
Детерминированно: только `+ − × ÷`, сравнения; никаких `Math.Pow/Exp`.

**Куда применяется (сводка из динамики §5.1, с игровыми следствиями):**

| Величина | Формула (V2) | Ниже `optMass` | Выше `optMass` |
|---|---|---|---|
| Сила линейных двигателей | `F_i = F_opt·eff(m)·PipThrustFactor(p)·DeployThrust·u_i` | `F ∝ m`, `a = F/m = F_opt/opt = SpeedAcceleration·ThrustScale` — **const**, Циолковский точен | `F` падает квадратично, `a = F/m` падает ещё и от роста `m` |
| Расход топлива | `ṁ = Σ|F_i| / v_e` | экспоненциальный; время выгорания 100→50 ≈ **83.18 с** (не 60); после 10 с на 0.6 газа топливо ≈ 45.123 | расход падает вместе с силой; топливо не тратится при `eff=0` |
| Потолок скорости | `V_cap = MaxSpeed(p)·SpeedFactor(m)·DeploySpeed` | `SpeedFactor = 1` — **потолок не режем** (выгоревший бак не снижает максималку) | `V_cap × eff`, вплоть до 0 |
| Моменты RCS | `τ_max = I(opt)·α_table(p)·eff(m)·DeployAgility` | `α = τ/I(m) = α_table(p)` — **const** (лёгкий не вертлявее) | `α = α_table(p)·eff(m)·opt/m` — падает быстрее (×0.7 при m=120) |
| Предел `ω` | `ω_cap = MaxAngularRate(p)·Authority_i·DeployAgility` (FA ON: yaw ×0.7) | не зависит от массы | не зависит от массы, но при `eff→0` моментов нет |
| Буст | `F_boost = F_opt·BoostThrustFactor·eff(m)·Deploy...`; `V_boost = 1.6·V_cap` | работает; буст ограничен длительностью/топливом | слабеет; при `m ≥ MaxMass` запрещён |
| FA ON латераль | `a_max = F_lat/m`, `s_lat = u_s·StrafeSpeedFraction·V_cap_flight` | — | снос гасится хуже, авто-выравнивание ограничено бюджетом |
| HUD/Δv | `RemainingDeltaV = v_e·ln(m/m_dry)` при `m < MaxMass` | — | 0 / «ПЕРЕГРУЗ» при `m ≥ MaxMass` |

### 4.3. Примеры для стока (4 ENG-пипса, FA ON/OFF не влияет на таблицу массы)

`F_opt = 50`, `SpeedAcceleration = 0.5`, `OptMass = 100`, `MaxMass = 150`, без деплоя. `α_pitch` и
`α_yaw` — эффективные угловые ускорения `α_table·eff·opt/m`.

| `m_total`, состав | `eff` | `F_main` | `a = F/m` | `V_cap`, SU/с | `V_boost`, SU/с | `α_pitch` / `α_yaw`, рад/с² | `ṁ` полн. газа | `Δv` |
|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 50 (сухой, топливо 0) | 0.500 | 25.0 | 0.500 | 4.00 | 6.40 | 5.00 / 1.75 | 0.417 | 0 |
| 80 (топливо 30) | 0.800 | 40.0 | 0.500 | 4.00 | 6.40 | 5.00 / 1.75 | 0.667 | 28.20 |
| **100 (полный бак, сток)** | **1.000** | **50.0** | **0.500** | **4.00** | **6.40** | **5.00 / 1.75** | **0.833** | **41.59** |
| 110 (+20 ед. груза = 10 массы) | 0.960 | 48.0 | 0.436 | 3.84 | 6.14 | 4.36 / 1.53 | 0.800 | 36.37 |
| 125 (+50 ед. груза = 25 массы) | 0.750 | 37.5 | 0.300 | 3.00 | 4.80 | 3.00 / 1.05 | 0.625 | 30.65 |
| 120 (+композитная броня 20) | 0.840 | 42.0 | 0.350 | 3.36 | 5.38 | 3.50 / 1.225 | 0.700 | 32.34 |
| 140 (броня 20 + трюм 5 + груз 15 массы) | 0.360 | 18.0 | 0.129 | 1.44 | 2.30 | 1.29 / 0.45 | 0.300 | 26.51 |
| **150 (`MaxMass`)** | **0.000** | **0.0** | **0.0** | **0.00** | **0.00** | **0 / 0** | **0** | **0 / перегруз** |

- На 4 пипсах полный стоковый трюм (50 ед.) снижает скорость 4.0 → 3.0 (−25 %), ускорение
  0.50 → 0.30 (−40 %), `α_pitch` 5.0 → 3.0 (−40 %), `Δv` 41.59 → 30.65 (−26 %). Это ощутимо, но
  не убивает корабль; на 2 пипсах с тем же грузом `V_cap = 2.4`, `a = 0.225`.
- На 4 пипсах `140` массы — уже «ползучий» режим (`1.44 SU/с`); загрузка до такого состояния
  должна отсекаться правилами ниже, а не быть ловушкой.
- При `m ≤ optMass` ускорение постоянно 0.5, но **потолок** не падает — выгорание топлива не
  замедляет максималку, только снижает запас Δv/расход. Это поведение зафиксировано в динамике.

### 4.4. Покупка/продажа, лимит трюма и заправка в реальном времени

- **Лимит трюма:** `freeCapacity = max(0, CargoCapacity − UsedCargo)`. `ApplyBuyCommodity` уже
  умеет урезать количество по запасу и кредитам; добавляем лимит ёмкости и массы (см. ниже).
  `ApplySellCommodity` всегда разрешён (уменьшает массу), в т.ч. при перегрузе.
- **Правило загрузки (защита от softlock):** все действия, увеличивающие массу (покупка груза,
  заправка, установка более тяжёлого модуля/трюма/бака), проверяют:

```
MinOperatingEfficiency = 0.25
MassLoadLimit(opt, max) = opt + (max − opt) · sqrt(1 − MinOperatingEfficiency)
                        = 143.301… для стока (opt=100, max=150)

После действия: m_total ≤ MassLoadLimit(opt, max), иначе:
  - покупка груза урезается до максимального целого числа единиц;
  - заправка/установка модуля отклоняется (LastDenial = RefuelOverweight / EquipOverweight).
```

  - Сток, полный бак 50: `m_dry = 50`, доступно по массе `143.301 − 100 = 43.301` массы =
    86 ед., но ёмкость трюма 50 → покупается 50 (масса 125, `eff = 0.75`). Поведение стока не
    меняется по сравнению с лимитом 50.
  - Трюм 80 + полный бак: `m_dry = 55`, доступно `38.301` массы = 76 ед. (76·0.5=38), итог
    `m = 143`, `eff = 0.260 > 0.25`; 77-я единица не покупается. HUD/рынок показывают
    `ТРЮМ 76/80` и причину `ПЕРЕГРУЗ: ПРЕДЕЛ МАССЫ`.
  - Трюм 120 + полный бак со стоковым тяговым: `m_dry = 58` (корпус 50 + трюм 8), доступно
    `35.301` массы = 70 ед.; остальная ёмкость раскрывается на `thruster_3c`
    (`opt 150, max 230, MassLoadLimit ≈ 219.28` — доступны все 120 ед.).
  - Заправка на полный бак при грузе, не проходящем по `MassLoadLimit`, отклоняется
    (`RefuelOverweight`): сначала продайте груз или смените тяговый модуль. Частичная заправка в
    MVP не поддерживается (только «полный бак», как в `gameplay-audit.md`).
  - Установка модулей (Phase C) проверяет итоговую массу при текущих `Fuel` и грузе; если
    текущий груз не влезает в новый трюм — `CargoExceedsRack`; если топливо не влезает в новый бак
    — `FuelExceedsTank`; если масса выше лимита — `EquipOverweight`.
- **`ApplyBuyCommodity` (изменение поведения):** `quantity = min(request, stock, floor(Credits/BuyPrice),
  freeCapacity, massCapacity)`. Если `quantity <= 0` — без изменения кредитов/трюма, записать
  причину (`CargoFull`, `CargoMassLimit`, `TradeNoCredits`, `TradeNoStock`). Существующий тест
  `StationTradingTests.Trade_CannotBuyMoreThanStock` (товар id 0, запас 9–14 < 50) остаётся
  зелёным; `Trade_AfterDocking_BuysAndSells` (2 ед. «Сплавов») — тоже.
- **`ApplySellCommodity`:** без изменений по логике, но после продажи масса/эффективность/Δv
  пересчитываются на следующем тике; `CargoMass` мгновенно уменьшается.
- **Заправка (`RefuelCommand`):** новая команда (см. §8.1), `U` в полёте при `DockedStation`.
  Условия: `!Destroyed && DockedStation`; `Fuel < MaxFuel − 1e-9`; `Credits ≥ cost`, где
  `cost = ceil((MaxFuel − Fuel) · RefuelPricePerUnit)`, `RefuelPricePerUnit = 2.0` кр./ед.
  (пустой бак 50 ед. → 100 кр.); `m_after = m_total + (MaxFuel − Fuel) ≤ MassLoadLimit(opt,max)`.
  Эффект: `Credits −= cost; Fuel = MaxFuel`; на следующем тике масса/эффективность/Δv/HUD
  обновляются; сообщений об успехе нет (цифры меняются) или короткий тихий тик в ленте.
  Отказы: `RefuelNotDocked`, `RefuelFull`, `RefuelNoCredits`, `RefuelOverweight`.
  Заправка **не** меняет `TradeCargo`/`Cargo`. После заправки под полный бак можно отстыковаться
  и лететь (масса учтена в следующем же тике).
- **Реальное время массы:** топливо уменьшается каждый тик при тяге/суперкруизе → `m_total`
  падает → `eff` (ниже/выше opt) и `Δv` меняются; при покупке/продаже груза на станции меняется
  `CargoMass`; после `JumpCommand` топливо падает на `0.25·MaxFuel`. Никаких кэшей: резолвер
  вызывается на каждом тике из текущих `ShipLoadout`, `Fuel`, `_tradeCargo`, `EngPips`, флагов.
- **Безопасность при `eff = 0` (перегруз):** по динамике при `m ≥ MaxMass` `F = 0`, `τ = 0`,
  топливо не расходуется, буст/суперкруиз/прыжок запрещены; HUD — красный `ПЕРЕГРУЗ: ДВИГАТЕЛИ
  ЗАГЛУШЕНЫ`. Нормальная игра не может довести до этого: покупка/заправка/оснащение не проходят
  порог `eff ≥ 0.25`; топливо/прыжок только уменьшают массу; cargo scoop в MVP отсутствует. Если
  состояние `eff = 0` получено из тестов/`InitializeShip`/будущего события: на станции — продать
  груз/сменить модуль; в полёте — **аварийный буксир** (`RequestRescueCommand`, Phase C,
  телепорт на станцию за плату/штраф) или загрузка последнего сейва. Отдельную «limp RCS» (25 %
  маневрирования) в MVP не вводим, чтобы не противоречить динамике (`τ = 0`) и не плодить
  состояния; это осознанный выбор в пользу профилактики.

### 4.5. HUD массы

Справа в приборной панели (см. §7.2): полоса массы в шкале `max(MaxMass·1.1, ShipMass)`, метка
`OptMass` (зелёная) и `MaxMass` (красная); заливка зелёная при `m ≤ opt`, жёлтая при
`opt < m < max`, красная при `m ≥ max`; подпись `МАССА 125 · КПД 75%` (или `ПЕРЕГРУЗ`). На
2–4 ENG-пипсах и деплое эффективность не меняется — меняются только потолки/тяга/моменты, поэтому
«КПД» на HUD — именно `ThrusterCurve.Efficiency(m)`.

---

## 5. Буст и предел скорости

### 5.1. Параметры и команда (из `flight-model-dynamics.md` §5.3)

| Параметр | Значение | Смысл |
|---|---:|---|
| `BoostSpeedFactor` | 1.6 | `V_boost = 1.6·V_cap`; `V_boost` зависит от пипсов/массы/деплоя через `V_cap`. |
| `BoostThrustFactor` | 2.0 | Доп. сила вдоль носа `F_boost = F_opt·2.0·eff(m)·Deploy...`; при 4 пипсах, m=100 — `a_boost = 1.0 SU/с²` поверх обычной тяги. Расход `ṁ += F_boost/v_e`. |
| `BoostDurationMax` | 2.0 с | Максимум подряд, пока держится `B`/активна команда. |
| `BoostCooldown` | 4.0 с | После отпускания/исчерпания/выключения буста; отсчитывается вниз. |
| `OverspeedDecel` | 0.5 SU/с² | Постоянное замедление оверспида после окончания буста (с 6.4 до 4.0 — 4.8 с). |
| Тепло/энергия | не моделируются | Тепловой системы нет; не рисуем «перегрев». Кулдаун — единственный таймер. |

**Команда:** `SetBoostCommand(PlayerId, Sequence, bool Active)` — `CommandType.SetBoost`, JSON
`{"active": bool}`. Представление: `B` **удерживается** (`true` на переходе «нажата», `false` на
«отпущена»; если `B` была зажата при открытии модалки — `ReleaseFlightControls` шлёт `false`).
Ядро ограничивает длительность 2 с; после авто-выключения по таймеру удержание `B` не
перезапускает буст — нужно отпустить и нажать снова (новый фронт `false→true` в представлении;
ядро также может игнорировать `Active=true` при уже идущем кулдауне).

**Условия активации (V2):** `!Destroyed`, не `DockedStation`, не `DockedBodyIndex >= 0`, не
`LandingPhase` Descent/Landed/Takeoff (когда появится), `!SupercruiseActive`, `Fuel > 0`,
`m_total < MaxMass` (`eff > 0`), `!LandingGearDeployed`, `!CargoHatchOpen`,
`BoostCooldownRemaining <= 0`, `!BoostActive`. В Legacy команда — no-op.
Отказ: без изменения состояния/топлива, `LastDenial` = `BoostSupercruise` / `BoostCooldown` /
`BoostNoFuel` / `BoostGearOrHatch` / `BoostDocked` / `BoostOverweight` / `BoostUnavailable`.
**Повторный `Active = true`, пока буст уже активен, — no-op: таймер `BoostTimeRemaining` не
продлевается** (иначе удержание/спам `B` давали бы бесконечный буст). `Active = false` всегда
выключает активный буст (если он был) и запускает кулдаун, если он ещё не идёт; когда буст не
активен, `false` — no-op.

### 5.2. Семантика предела и затухания (детерминированное правило)

Единая функция `EnforceSpeedCap` применяется в V2 после интеграции для **FA ON и FA OFF** (и
описана в динамике §3.3 п.4):

1. `V_limit = BoostActive ? V_boost : V_cap` (в суперкруизе — отдельный режим: 200 SU/с, буст
   запрещён, `EnforceSpeedCap` не применяется).
2. **До интегрирования:** если тяга/импульс увели бы `|v|` выше `V_limit`, радиальная
   составляющая ускорения вдоль `v̂` срезается так, чтобы `|v'| ≤ V_limit`; боковая/тормозящая
   составляющая сохраняется. Это не даёт бесконечно разгоняться и жечь топливо «в упор», даже в
   FA OFF. В FA ON дополнительно `v_des` клампится к `V_cap_flight ≤ V_cap` (вне буста).
3. **После интегрирования:** если `|v| > V_limit` (оверспид после буста/окончания буста), модуль
   скорости уменьшается с постоянным `OverspeedDecel = 0.5 SU/с²`:
   `|v|' = max(V_limit, |v| − 0.5·dt)`, направление `v̂` сохраняется. Это не телепорт: с 6.4 до
   4.0 — ровно 4.8 с; при 60 Гц шаг 0.00833 SU/с.
4. **Жёсткий предел даже в FA OFF:** ниже `V_limit` импульс и угловой момент сохраняются
   (ныотоновская инерция), но выше `V_limit` игра применяет «ассист-контроль» (срез разгона +
   затухание). Это намеренное отступление от чистой ньютоновской механики (владелец: «жёсткий
   предел скорости даже с FA off; после boost скорость затухает к пределу»). В Legacy
   `Newtonian` жёсткого предела нет — тесты законов Кеплера/энергии не трогаем.
5. **Суперкруиз:** `SetSupercruiseCommand(true)` требует `!BoostActive` (наше дополнение к
   условиям динамики §7; иначе отказ `SupercruiseBoostActive`), `FlightAssist == true` в V2,
   `!LandingGearDeployed`,
   `!CargoHatchOpen`, `m < MaxMass`, `Fuel > 0`, вне 16-SU конверта, не в доке/посадке. В
   суперкруизе `B`/`SetBoostCommand(true)` → отказ `BoostSupercruise`; при входе в суперкруиз
   буст уже не активен. Автосброс/выход из суперкруиза клампит скорость к `V_cap` (или
   `profile.MaxSpeed` для Legacy-совместимости), поэтому оверспида после суперкруиза нет.
6. **FA OFF и буст:** `SetBoostCommand(true)` в FA OFF работает так же: добавляет силу вдоль носа
   и поднимает `V_limit` до `V_boost`; после окончания буста `V_limit` возвращается к `V_cap`, и
   затухание выше п.3. Ниже `V_cap` FA OFF не трогает вектор скорости.

**Кулдаун:** стартует в момент, когда буст перестаёт быть активным (отпустили `B`, истекли 2.0 с
или кончилось топливо), и равен 4.0 с; пока `BoostCooldownRemaining > 0`, `SetBoostCommand(true)`
отклоняется с `BoostCooldown` (остаток не сбрасывается). Досрочное отпускание `B` не сокращает
кулдаун. Повторный буст после истечения кулдауна разрешён, даже если оверспид ещё не догас.

**Пример таймлайна** (сток, 4 пипса, m=100, без деплоя, FA OFF или ON):
- `V_cap = 4.0`, `V_boost = 6.4`; `a_main = 0.5`, `a_boost = 1.0` (при `B` без `Shift`) или
  `1.5` (при `B` + `Shift`).
- Только `B` (без тяги), удерживаем 2.0 с: скорость 4.0 → 6.0 (+2.0), топливо: доп. расход
  `F_boost/v_e = 100/60 = 1.667/с` → ≈ 3.33 массы за 2 с при `m ≈ 100` (с выгоранием массы
  сила и расход чуть падают; плюс расход основной тяги, если жать `Shift`). Отпустили `B` →
  `BoostActive=false`, `BoostCooldownRemaining=4.0`; `V_limit=4.0`; оверспид 2.0 тает 4.0 с,
  затем скорость 4.0.
- `B` + `Shift` с 4.0: ускорение 1.5; до 6.4 — 1.6 с, остаток 0.4 с на пределе; после отпускания
  оверспид 2.4 тает 4.8 с. Кулдаун 4.0 с заканчивается раньше затухания, поэтому повторный буст
  после 4.0 с разрешён, даже если оверспид ещё 0.4–0.8 SU/с: новый буст снова поднимает
  `V_limit` до 6.4. Это детерминированное допустимое поведение.
- Если топливо кончилось во время буста: `Fuel == 0` → буст выключается (как и тяга), кулдаун
  стартует, скорость выше `V_cap` затухает по п.3; на нуле топлива `SetBoostCommand(true)` →
  `BoostNoFuel`.
- `eff = 0`/`m ≥ MaxMass`: буст запрещён (`BoostOverweight`); при уже активном бусте и переходе
  массы через `MaxMass` (например, будущий сброс груза/событие) буст выключается.

### 5.3. HUD буста

Справа в панели — шкала «БУСТ» (108×6 px): «ГОТОВ» (полная зелёная), «АКТИВЕН» (заливка
`BoostTimeRemaining / 2.0`, жёлтая/зелёная), «КУЛДАУН 2.4с» (пустая, тусклая, обратный отсчёт),
«Н/Д» (серым — суперкруиз/шасси/люк/перегруз). На шкале скорости — метки `V_cap` (зелёная) и
`V_boost` (жёлтая, если > `V_cap`); при `Speed > V_cap` число скорости и заливка выше метки `V_cap`
жёлтые (оверспид/буст), при `Supercruise` — циановые, иначе зелёные. Порог 0.05 SU/с для маркера
скорости сохраняется.

---

## 6. Штрафы конфигурации и интеграция с посадкой

### 6.1. Базовые множители (согласовано с `flight-model-dynamics.md` §6)

В динамике уже зафиксирован `DeployProfile` (перемножается по осям и состояниям):

| Состояние | `DeploySpeedFactor` (V_cap) | `DeployThrustFactor` (сила и расход) | `DeployAgilityFactor` (моменты RCS и `ω_cap`) | Буст | Суперкруиз / прыжок |
|---|---:|---:|---:|---|---|
| Норма | 1.00 | 1.00 | 1.00 | разрешён (если готов) | разрешены |
| Шасси выпущено (`L`) | 0.85 | 0.85 | 0.85 | **запрещён** | **запрещены** |
| Грузовой люк открыт (`K`) | 0.90 | 0.90 | 0.90 | **запрещён** | **запрещены** |
| Оба | 0.765 | 0.765 | 0.765 | запрещён | запрещены |

- Множители действуют на `V_cap`, `F_i` (и расход `ṁ`), `τ_max`/`α`, `ω_cap`; на суперкруиз не
  действуют (но включить его с выпущенными шасси/люком нельзя); на «чистую физику» Legacy — не
  действуют.
- **Расхождение с примером из ТЗ:** в постановке задачи приведены ориентиры «шасси: 0.6 тяги,
  boost cap 0.5; люк: 0.85». В параллельном документе выбраны более мягкие 0.85/0.90 и полный
  запрет буста. Чтобы документы не противоречили друг другу, **baseline этого документа =
  значения динамики** (0.85/0.90, буст запрещён). Если владелец хочет жёсткий вариант, меняются
  только два `DeployProfile` и политика буста; структура данных, команды и UI не меняются:

  | Вариант | `Deploy` (speed/thrust/agility) | Буст | Формула `V_boost` |
  |---|---|---|---|
  | **Базовый (принят, = динамика)** | шасси 0.85, люк 0.90, оба 0.765 | запрещён при деплое | `1.6·V_cap` (когда разрешён) |
  | Жёсткий (из примера ТЗ) | шасси **0.60**, люк **0.85**, оба **0.51** | разрешён с `BoostCapFactor`: шасси **0.50**, люк **0.85**, оба **0.425** | `V_cap·(1 + (1.6 − 1)·BoostCapFactor)`: шасси `2.4 → 3.12`, люк `3.4 → 5.13`, оба `2.04 → 2.56` |

  То есть при жёстком варианте буст не запрещён, а его потолок над `V_cap` урезан (0.50/0.85);
  при базовом — буст при деплое запрещён полностью, как в динамике. Решение фиксируется в §8.9
  (вопрос №1) до реализации Phase B.

**Пример для стока (4 пипса, m=100):** `α_pitch`/`α_yaw` = `α_table × Deploy`; в FA ON yaw
дополнительно ×0.7 (в таблице — без FA-фактора, чтобы видеть влияние деплоя):

| Состояние | `V_cap`, SU/с | `F_main` | `a`, SU/с² | `α_pitch` | `α_yaw` | `ω_cap` (общий) | Буст |
|---|---:|---:|---:|---:|---:|---:|---|
| Норма | 4.00 | 50.0 | 0.500 | 5.00 | 1.750 | 1.80 | 6.40 / разрешён |
| Шасси | 3.40 | 42.5 | 0.425 | 4.25 | 1.488 | 1.53 | запрещён |
| Люк | 3.60 | 45.0 | 0.450 | 4.50 | 1.575 | 1.62 | запрещён |
| Оба | 3.06 | 38.25 | 0.383 | 3.825 | 1.339 | 1.377 | запрещён |

### 6.2. Команды и блокировки

- `SetLandingGearCommand(PlayerId, Sequence, bool Deployed)` — `CommandType.SetLandingGear`,
  JSON `{"deployed": bool}`; клавиша `L` (toggle по `s.Flight.LandingGearDeployed`; в модалках
  не читается). `SetCargoHatchCommand(PlayerId, Sequence, bool Open)` — `CommandType.SetCargoHatch`,
  JSON `{"open": bool}`; клавиша `K` (toggle). В Legacy — no-op.
- **Разрешено менять в обычном полёте** (V2, `!Destroyed`, не в суперкруизе, не в доке/на
  посадке, не при активном бусте). Иначе — отказ без изменения состояния и `LastDenial`:
  - `GearLocked` / `HatchLocked`: `SupercruiseActive`, `BoostActive`, `DockedStation`,
    `DockedBodyIndex >= 0`, `LandingPhase != None`.
  - Включение буста при выпущенном шасси/открытом люке — `BoostGearOrHatch`.
  - Включение суперкруиза/прыжка при выпущенном шасси/открытом люке — `SupercruiseGearOrHatch` /
    `JumpGearOrHatch`.
- **Сбросы:** `SetCurrentSystem`/`JumpCommand`/`InitializeShip`/`ResetKinematics` (кроме явных
  хуков посадки) обнуляют `LandingGearDeployed=false`, `CargoHatchOpen=false`, `BoostActive=false`,
  `BoostTimeRemaining=0`, `BoostCooldownRemaining=0`; `EngPips` и `FlightAssist` сохраняются.
  `InitializeShip` в существующих тестах вызывается для позиционирования — сброс транзиентных
  флагов не ломает ожидания (они и так по умолчанию false/0).

### 6.3. Интеграция с `landing-plan.md`

`LandingPhase`/`LandingSnapshot` в коде ещё не реализованы (design-only), поэтому хуки
проектируем как отдельные методы `WorldSimulation.Landing.cs`, которые вызываются, когда посадка
появится; до неё используем эквиваленты по `DockedBodyIndex`/`DockedStation`.

| Событие посадки | Состояние `gear`/`hatch`/`boost` | Поведение и запреты |
|---|---|---|
| `DockStationCommand` успешна (`DockedStation=true`) | `gear=false`, `hatch=false`, `boost=0`, буст/SC запрещены | Корабль на станции; `L`/`K` в доке не меняют флаги (`GearLocked` при попытке toggle); `M`/`U`/`O` доступны. |
| Первая тяга вперёд из дока (отстыковка) | флаги те же (убрано/закрыто) | Можно сразу включать буст/SC после выхода из конверта; никакого «залипания» шасси. |
| `DockCommand` принят → `LandingPhase.Descent` (Approach/Entry/Descent/Touchdown) | `gear=true` (ставится хуком в начале `Descent`), `hatch=false` (если был открыт — закрыть), `boost=0`, таймеры сброшены, `gear`/`hatch` locked | Полётная физика не интегрируется (рельс `LandingProfile`), поэтому множители деплоя на рельс не влияют; флаг виден в HUD `ШАССИ`. `F`/`G`/`X`/`B`/`L`/`K` в Descent игнорируются/отклоняются (`LandingLocked`). |
| `LandingPhase.Landed` (`DockedBodyIndex = body`) | `gear=true`, `hatch=false`, locked; `DockedStation=false` | HUD `ПОСАДКА: … · ШАССИ`; `F` → `TakeOffCommand` (по плану посадки). |
| `TakeOffCommand` → `LandingPhase.Takeoff` | `gear=true` (locked), `hatch=false`, `boost=0` | Рельс взлёта; в конце `Exit` (`CompleteTakeOff`, `40R`, `LandingPhase.None`) хук ставит `gear=false`, снимает блокировку; `hatch` остаётся закрыт. Игроку не нужно помнить про `L`. |
| После `CompleteTakeOff` | `gear=false`, `hatch=false`, `DockedBodyIndex=-1`, скорость 0 | Обычная физика V2; можно убирать/выпускать шасси и открывать люк. |
| Ручной финальный участок (Phase B плана посадки, если появится) | `gear` уже выпущен | Проверка касания требует `LandingGearDeployed && !CargoHatchOpen`; множители деплоя автоматически снижают тягу/предел (0.85) — удобно для аккуратного снижения. |
| `JumpCommand` | `gear`/`hatch` должны быть false; `LandingPhase.None`; не в доке/на планете | Иначе отказ `JumpGearOrHatch`; после прыжка `SetCurrentSystem` сбрасывает всё транзиентное, `EngPips`/`FlightAssist` сохраняются. |
| `SetSupercruiseCommand(true)` | требует `FlightAssist==true`, `!gear`, `!hatch`, `!BoostActive`, `eff>0`, вне конверта, не в доке/посадке | Иначе `LastDenial` (см. §7.3); выключение `false` всегда разрешено. |

- **Грузовой люк/scoop:** в MVP `CargoHatchOpen` — только флаг и штрафы; сбора плавающего груза
  нет. В Phase C+ при открытом люке рядом с контейнерами/обломками можно добавить детерминированный
  сбор (отдельная задача; не в этом MVP). Люк автоматически закрывается при старте посадки,
  `SetCurrentSystem`, `JumpCommand`, `InitializeShip`.
- **Отображение:** HUD-предупреждения `ШАССИ ВЫПУЩЕНО`, `ЛЮК ОТКРЫТ` (жёлтые), `ПЕРЕГРУЗ`
  (красный), `БУСТ НЕДОСТУПЕН: ШАССИ/ЛЮК` (в тосте при отказе). В `Status`/`TargetInfo` — строка
  `U — заправка` при стыковке, `L — шасси`, `K — люк` в подсказках.

---

## 7. HUD и UX (PS1 640×480, процедурно, без текстур)

### 7.1. Компоновка (базовое разрешение 640×480, `canvas_items`, nearest, `Ps1Overlay` сверху)

Приборная панель снизу занимает 104 px (`top = 480 − 104 = 376`). Всё новое рисуется процедурно
средствами `Control._Draw` (`DrawRect`, `DrawLine`, `DrawArc`, `DrawString`), шрифт
`ThemeDB.FallbackFont` (11–15 px), палитра: зелёный `(0.49, 0.99, 0.0)`, циан `(0.0, 0.9, 0.9)`,
жёлтый `(1.0, 0.8, 0.3)`, красный `(1.0, 0.35, 0.3)`, тускло-зелёный `(0.2, 0.5, 0.2)`, фон
панели `(0.015, 0.02, 0.035, 0.94)`.

```
┌──────────────────────────────────────────────────────────────────────────────┐ 0
│ Status (слева, 5 строк, 11px)             TargetInfo (справа, 11px)          │
│ Тяга 60% · FA ВКЛ · рыск огр.             Цель: … · 12.3 ед. → F: посадка    │
│ Скорость 4.00 / Δv 41.59 / Топливо 50.0                                      │
│                        [тост отказа, 3 с, по центру y≈86]                     │
│                                                                              │
│                         прицел + маркер V + (лестница тангажа)               │
│                                                                              │
│                    FA ВКЛ (маленький бейдж слева от шкалы крена)              │
│ [ШАССИ ВЫПУЩЕНО] [ЛЮК ОТКРЫТ] (y=top−16, только если активно)                │
├──────────────────────────────────────────────────────────────────────────────┤ 376
│ СПД 4.00  ТЯГА  G   крен ─────●─────   СКАНЕР   [ENG ■■■■] ТОПЛИВО ▓▓▓▓░     │
│ ▓▓▓▓▓▌     ▓▓▓    0.5                  250      МАССА 125 · КПД 75% ▓▓▓▓░    │
│ 4.0/6.4    ▓▓▓                         БУСТ ГОТОВ ▓▓▓▓▓                        │
└──────────────────────────────────────────────────────────────────────────────┘ 480
```

### 7.2. Виджеты и источники данных

| Виджет | Где | Данные (только `SimulationSnapshot`) | Отрисовка/цвета |
|---|---|---|---|
| Скорость | слева, `x=18`, шкала 18×52 | `Speed`, `Supercruise`, `Flight.MaxSpeed` (`V_cap`), `Flight.BoostMaxSpeed` (`V_boost`), `Flight.SpeedLimit`/`SpeedLimit` prop | Шкала: суперкруиз 0..200; иначе `scale = max(V_boost, Speed, 0.01)`. Метка `V_cap` — зелёная/циан, `V_boost` — жёлтая (если `V_boost > V_cap`); заливка выше `V_cap` — жёлтая (оверспид/буст). Текст: `0.00` (обычно), `0` (суперкруиз); цвет зелёный ≤ `V_cap`, жёлтый > `V_cap`, циан в суперкруизе. Подпись `СПД`/`СВХ`; мелко `4.0 / 6.4` (cap/boost). |
| Локальный лимитер | шкала скорости | `SpeedLimit` (prop, вид вычисляет `_model.SpeedLimitAt(pos, time, s.Flight.MaxSpeed)`) | Циановая засечка, как сейчас; в суперкруизе скрыта. `SpeedLimitAt` возвращает `min(approachLimit, maxSpeed)`: у тел лимит ниже, вне 16-SU конверта равен переданному `s.Flight.MaxSpeed` (`V_cap`). |
| Тяга | `x=50`, 10×52 | `ThrustLevel` (prop = `|s.Thrust.X|`) | циановая заливка; без изменений. |
| G | `x=66` | `GForce.Length` | цвет по порогам 6/9 g; без изменений. |
| Крен | центр `x=320`, `top+14` | `Orientation` | без изменений; рядом слева бейдж `FA ВКЛ`/`FA ВЫКЛ`. |
| Прицел + маркер вектора скорости | центр | `Orientation`, `Velocity` (через prop `VelocityMarker`), `FlightAssist` | Крест как сейчас. Маркер prograde: круг 4 px + риски, смещение `clamp(localRight/speed, ±1)*78`; если угол между носом и `v̂` > 5° — линия от прицела к маркеру (цвет cyan; в FA OFF — жёлтый). Дополнительно retrograde-маркер (противоположная точка, пунктир) при `speed > 0.05` и drift > 5°. В суперкруизе маркер в центре/скрыт. |
| Тангажная лестница/горизонт (опционально, Phase B) | центр, за прицелом | `Orientation` + `AttitudeReadout.FromOrientation(q, down, north)` | 3–5 линий тангажа ±30° с шагом 10°, линия горизонта; тускло-зелёный 1 px, без заливки; не перекрывает текст; чисто косметика (в космосе опора — плоскость системы/мир `Up`). `AttitudeReadout` уже есть в Core, второй источник ориентации не создаём. |
| ENG-пипсы | справа, `x=514`, `y=top+4..14` | `Flight.EngPips` | Надпись `ENG`, 4 клетки 8×8 с шагом 11 px: заполнено `EngPips` — зелёный, пусто — тусклая рамка. Подпись `4/4` (или только клетки). В Legacy/до v5 — не рисовать (или рисовать только если `FlightModel == RigidBodyV2`). |
| Топливо | справа, `y=top+28..37` | `Fuel`, `Flight.MaxFuel` (исправить хардкод `Default.FuelMass`!) | Полоса 108×6: зелёная, < 25 % — жёлтая, < 10 % — красная; подпись `ТОПЛИВО 90%`. |
| Масса | справа, `y=top+48..59` | `ShipMass`, `Flight.OptMass`, `Flight.MaxMass`, `Flight.ThrusterEfficiency` | Полоса 108×6, шкала `max(MaxMass·1.1, ShipMass)`; метки `opt` (зелёная) и `max` (красная); заливка зелёная ≤ opt, жёлтая opt..max, красная ≥ max. Подпись `МАССА 125 · КПД 75%`; при `eff==0` — `ПЕРЕГРУЗ` красным. |
| Буст | справа, `y=top+70..82` | `Flight.BoostActive`, `Flight.BoostTimeRemaining`, `Flight.BoostCooldownRemaining`, `Flight.LandingGearDeployed`, `Flight.CargoHatchOpen`, `Flight.EngPips`/`V_cap`, `Speed` | Полоса 108×6: готов — полная зелёная; активен — `BoostTimeRemaining/2.0` жёлтая; кулдаун — пустая + `2.4с`; недоступен (суперкруиз/шасси/люк/перегруз) — тусклая `Н/Д`. Текст `БУСТ` слева. |
| FA-бейдж | `Status` строка + слева от крена | `Flight.FlightAssist` | `FA ВКЛ` зелёный (в V2 yaw ограничен `AssistYawFactor 0.7`); `FA ВЫКЛ` жёлтый (инерция, полный yaw); в суперкруизе FA-контур не работает — `FA ВКЛ (СВХ)`. |
| Предупреждения конфигурации | `y=top−16`, слева/по центру | `LandingGearDeployed`, `CargoHatchOpen`, `ShipMass ≥ MaxMass` | `ШАССИ ВЫПУЩЕНО` / `ЛЮК ОТКРЫТ` жёлтым; `ПЕРЕГРУЗ` красным; мигание не нужно (детерминизм кадров не важен, но PS1-стиль — статично). |
| Тост отказа | центр `y≈86` (под `TargetInfo`/над прицелом), 11–12 px, 3 с `SimTime` | `Flight.LastDenial`, `Flight.LastDenialSimTime`, `SimTime` | Показывать, если `LastDenial != None && SimTime − LastDenialSimTime ≤ 3.0`; текст по таблице §7.3; цвет жёлтый (предупреждение) / красный (перегруз/гибель). |
| `Status` | слева сверху, до 5 строк (увеличить высоту label до ~88 px) | `Thrust`, `Speed`, `RemainingDeltaV`, `Fuel`, `Flight.FlightAssist` | `Тяга N%`, `Скорость`/`СУПЕРКРУИЗ`, `Δv`, `Топливо`, `FA ВКЛ (рыск огр.)`/`FA ВЫКЛ`; при перегрузе `Δv — (ПЕРЕГРУЗ)`. |
| `Help` | низ, над панелью | статичный текст | См. §7.4; полный список — в `GuidePanel`/`F1`. |

- **Не дублировать вычисления в HUD:** `ShipHud` берёт из снимка `Flight` готовые `MaxSpeed`,
  `BoostMaxSpeed`, `MaxFuel`, `OptMass`, `MaxMass`, `ThrusterEfficiency`, `EngPips`, `Boost*`,
  `FlightAssist`, флаги; единственные prop-поля представления — `ThrustLevel`, `SpeedLimit`,
  `VelocityMarker`, `Blips` (они уже зависят от `StarSystemModel`, которого нет в Core-снимке).
- **Цвета PS1:** без прозрачных градиентов, без скруглений, 1–2 px рамки, отдельные `DrawRect`;
  никаких внешних текстур/иконок.
- **Переполнение 640×480:** правый блок 108 px вмещает 3 полосы + ENG; подписи 11 px; при
  локализации длинные строки сокращать (`ТОПЛ`, `МАССА`, `БУСТ`), полные — в тостах/панелях.
- **`SystemMapOverlay`:** в панель сведений можно добавить `Масса/ENG/FA`, но не обязательно для
  MVP; он уже читает `Snapshot`, так что после v5 поля доступны без второго источника.

### 7.3. Отказы и тосты (детерминированно, без культуры в ядре)

- `FlightDenial` — enum в Core; в `FlightSnapshot` — `LastDenial` и `LastDenialSimTime`.
  Ядро не формирует русские строки (детерминизм и invariant culture); UI-словарь в
  `SystemFlightView`/`ShipHud` переводит код в текст. Повторный отказ обновляет время и код.
- Отказы записываются в `Apply*` при отклонении команды **до** любых изменений состояния.
  Успешная команда не обязана сбрасывать `LastDenial` (тост сам истекает по времени); для
  чистоты можно сбрасывать `LastDenial = None` при следующей успешной полётной команде — решить
  на реализации, зафиксировать тестом.

| Код | Когда | Текст тоста (рус.) |
|---|---|---|
| `None` | — | — |
| `SupercruiseDestroyed` | `SetSupercruise(true)` при `Destroyed` | `СУПЕРКРУИЗ НЕДОСТУПЕН: КОРАБЛЬ УНИЧТОЖЕН` |
| `SupercruiseDocked` | в доке/на планете/в посадке | `СУПЕРКРУИЗ НЕДОСТУПЕН: СНАЧАЛА ОТСТЫКУЙТЕСЬ` |
| `SupercruiseNoFuel` | `Fuel <= 0` | `СУПЕРКРУИЗ: НЕТ ТОПЛИВА` |
| `SupercruiseAlreadyActive` | уже активен | — (не показывать) |
| `SupercruiseWrongMode` | не `EliteAligned` / Legacy | `СУПЕРКРУИЗ ДОСТУПЕН ТОЛЬКО В ОСНОВНОМ РЕЖИМЕ` |
| `SupercruiseInsideEnvelope` | `SpeedLimitAt < MaxSpeed` (16-SU конверт) | `СУПЕРКРУИЗ: ВНУТРИ 16 ЕД. ОТ ТЕЛА` |
| `SupercruiseAssistOff` | V2 `FlightAssist == false` | `ВКЛЮЧИТЕ FA ДЛЯ СУПЕРКРУИЗА (Z)` |
| `SupercruiseGearOrHatch` | шасси/люк | `УБЕРИТЕ ШАССИ (L) / ЗАКРОЙТЕ ЛЮК (K)` |
| `SupercruiseBoostActive` | активен буст | `ДОЖДИТЕСЬ ОКОНЧАНИЯ БУСТА` |
| `SupercruiseOverloaded` | `eff == 0` | `ПЕРЕГРУЗ: ДВИГАТЕЛИ ЗАГЛУШЕНЫ` |
| `BoostCooldown` | `BoostCooldownRemaining > 0` | `БУСТ ОХЛАЖДАЕТСЯ: 2.4с` |
| `BoostNoFuel` | `Fuel <= 0` | `БУСТ: НЕТ ТОПЛИВА` |
| `BoostGearOrHatch` | шасси/люк | `БУСТ НЕДОСТУПЕН: ШАССИ ИЛИ ЛЮК` |
| `BoostSupercruise` | суперкруиз | `БУСТ НЕДОСТУПЕН В СУПЕРКРУИЗЕ` |
| `BoostDocked` | док/посадка | `БУСТ НЕДОСТУПЕН НА СТОЯНКЕ` |
| `BoostOverweight` | `eff == 0` | `ПЕРЕГРУЗ: БУСТ НЕДОСТУПЕН` |
| `EngPipsOutOfRange` | пипсы вне 0..4 | `ENG: ДОПУСТИМО 0…4` |
| `FlightAssistLocked` | попытка FA в суперкруизе/доке | `FA НЕДОСТУПЕН В ЭТОМ РЕЖИМЕ` |
| `GearLocked` / `HatchLocked` | суперкруиз/буст/док/посадка | `ШАССИ/ЛЮК ЗАБЛОКИРОВАНЫ` |
| `CargoFull` / `CargoMassLimit` | покупка не влезла | `ТРЮМ ПОЛОН` / `ПРЕДЕЛ МАССЫ: ПРОДАЙТЕ ГРУЗ` |
| `TradeNoCredits` / `TradeNoStock` | рынок | `НЕДОСТАТОЧНО КРЕДИТОВ` / `НЕТ ЗАПАСА` |
| `RefuelNotDocked` / `RefuelFull` / `RefuelNoCredits` / `RefuelOverweight` | заправка | `ЗАПРАВКА ТОЛЬКО НА СТАНЦИИ` / `БАК ПОЛОН` / `НЕДОСТАТОЧНО КРЕДИТОВ` / `ПЕРЕГРУЗ: СНАЧАЛА ПРОДАЙТЕ ГРУЗ` |
| `EquipNotDocked` / `EquipUnknown` / `EquipNoCredits` / `CargoExceedsRack` / `FuelExceedsTank` / `EquipOverweight` | оснащение (Phase C) | `ОСНАЩЕНИЕ ТОЛЬКО НА СТАНЦИИ` / `НЕИЗВЕСТНЫЙ МОДУЛЬ` / `НЕДОСТАТОЧНО КРЕДИТОВ` / `ГРУЗ НЕ ВЛЕЗАЕТ В ТРЮМ` / `ТОПЛИВО НЕ ВЛЕЗАЕТ В БАК` / `ПЕРЕГРУЗ` |
| `JumpGearOrHatch` | прыжок с шасси/люком | `УБЕРИТЕ ШАССИ / ЗАКРОЙТЕ ЛЮК` |

`BoostCooldown`-тост показывает актуальный остаток (`BoostCooldownRemaining:0.0`), строка
формируется в UI.

### 7.4. Подсказки, панели и звук

- **`Help`:** заменить одну строку на 2–3 компактные (autowrap, шрифт 10, поднять верх до
  `offset_top=-154`, `offset_bottom=-108`):
  - `W/S тангаж · A/D крен · Q/E рыск · ,/. стрейф · R/V подъём/спуск · мышь прицел · Shift/Ctrl тяга`
  - `Z FA · B буст · PgUp/PgDn ENG · L шасси · K люк · X СВХ · T цель · F посадка · G станция`
  - `M рынок · U заправка · O оснащение · Tab карта · C ПК · H путеводитель · Esc меню`
  Полный список с пояснениями — в `GuidePanel` (добавить статью/раздел, обновить
  `GuideCatalogTests`, если тесты проверяют количество/состав статей — проверить перед правкой).
- **`TargetInfo`:** при `DockedStation` — `СТЫКОВКА: «…» → M: рынок · U: заправка · O: оснащение ·
  Shift — отход` (если Phase C ещё нет — без `O`); в зоне станции — `G: стыковка`; в зоне планеты
  (по `landing-plan` — `40R`, до него `DockRadius`) — `F: посадка`; при выпущенном шасси/люке
  добавить причину, если `X`/`B` отклонены (тост).
- **`MarketPanel`:** в заголовке/подвале `ТРЮМ 12/50 · СВОБОДНО ПО МАССЕ: 43 ед.`, показывать
  `BuyPrice`/`SellPrice`/`Stock`/`В трюме` как сейчас; при отказе покупки (0 ед.) ядро ставит
  `LastDenial`, панель/тост показывают причину. `B`/`N` по 1 шт. сохраняем (массовая покупка —
  отдельная задача).
- **`OutfittingPanel` (Phase C):** по образцу `MarketPanel`: слева список модулей по слотам
  (Корпус/Тяга/Броня/Трюм/Бак), справа — сравнение текущего и выбранного модуля: масса, `V_cap`
  при 4 пипсах, `α_pitch/yaw`, `OptMass`/`MaxMass`, `Δv`, цена; внизу `ТРЮМ N/Cap`, `МАССА m ·
  КПД eff%`, `КРЕДИТЫ`; `↑/↓` выбор, `Enter` — `EquipModuleCommand`, `O/Esc` — закрыть. Закрытие
  панели вызывает `ReleaseFlightControls` (как рынок). Данные для превью — статические каталоги +
  текущий `FlightSnapshot`; мир не мутируется до команды.
- **Звук:** сейчас в проекте аудио нет. В MVP обязательны текстовые/цветовые сигналы; позже
  (вне этого MVP) — процедурные короткие сигналы (щелчок пипсов, гул буста, «клац» шасси/люка,
  отказ). Не блокируют приёмку.

### 7.5. Архитектура представления

- `ShipHud` остаётся одним `Control` на весь экран (слой `Hud/Scanner`, `mouse_filter=Ignore`):
  новые методы `DrawEng`, `DrawMass`, `DrawBoost`, `DrawModeBadge`, `DrawWarnings`, `DrawToast`,
  `DrawPitchLadder` (опционально), `DrawVelocityMarkers`; данные — только `Snapshot.Flight` +
  существующие prop-поля. Никаких обращений к `WorldSimulation`/`StarSystemModel` из `ShipHud`.
- `SystemFlightView.HandleCommands`: после модальных `if (...) return` и перед `ReadRotation/
  ReadThrust` добавить обработку новых клавиш (`PressedOnce` для `PageUp/PageDown/L/K/Z`, фронт
  `B` для буста; проверка `_client.Latest?.Flight` на наличие). При открытии модалки/`Esc` —
  `ReleaseFlightControls()` дополнительно шлёт `SetBoostCommand(false)` (если буст был активен) и не
  трогает `EngPips`/`FA`. `_lastThrust/_lastRotation/_thrustLevel/_mouseRotation` не ломать.
- `UpdateHud`: `_hud.MaxSpeed = s.Flight.MaxSpeed` (вместо `ShipPhysicsProfile.Default.MaxSpeed`);
  `SpeedLimit = _model.SpeedLimitAt(s.Position, s.SimTime, s.Flight.MaxSpeed)`; FOV-kick и
  `UpdateCamera` — нормировать на `s.Flight.MaxSpeed` (при 0 избегать деления); `UpdateStardust` —
  без изменений; `_status`/`_help`/`_targetInfo` — по §7.2/7.4. В суперкруизе скорость/шкала/цвет
  как раньше (200, cyan), без меток `V_boost`.
- **`UpdatePlanets`/`UpdateCamera`:** без изменений, кроме FOV-нормировки; `CameraNear 0.01` не
  трогать (RDP/ANGLE).
- **Совместимость с `unification-plan.md`:** если `SystemFlightView` будет растворён в
  `GameView`/`SessionHost`, ввод и HUD переносятся 1:1; `FlightSnapshot` в снимке делает HUD
  независимым от того, локальный хост или сеть.

---

## 8. Команды, снимок, digest, роадмап, тесты, риски

### 8.1. Команды и серверная валидация

Все новые команды — `IGameCommand` + `CommandType` **в конец enum** (существующие значения
`Move=0 … SetSupercruise=14` не смещать) + `CommandCodec` + `CommandCodecTests`.

| Команда | `CommandType` | JSON-поля | Условия/эффект | Отказы (`LastDenial`) | Источник |
|---|---|---|---|---|---|
| `SetFlightAssistCommand(PlayerId, Sequence, bool Enabled)` | `SetFlightAssist` | `enabled` | V2: переключает `FlightAssist` в обычном полёте (не в доке/посадке/суперкруизе); Legacy — no-op. | `FlightAssistLocked` | динамика §3.1/§8.2 |
| `SetEngPowerCommand(PlayerId, Sequence, int Pips)` | `SetEngPower` | `pips` | V2: `0..4`, мгновенно; Legacy no-op. | `EngPipsOutOfRange` | §3, динамика §4 |
| `SetBoostCommand(PlayerId, Sequence, bool Active)` | `SetBoost` | `active` | V2: удержание; активация по §5.1; `false` всегда выключает активный буст (кулдаун стартует). | `BoostCooldown`, `BoostNoFuel`, `BoostGearOrHatch`, `BoostSupercruise`, `BoostDocked`, `BoostOverweight` | §5, динамика §5.3 |
| `SetLandingGearCommand(PlayerId, Sequence, bool Deployed)` | `SetLandingGear` | `deployed` | V2: toggle в полёте; блокировки §6.2. | `GearLocked` | §6, динамика §6 |
| `SetCargoHatchCommand(PlayerId, Sequence, bool Open)` | `SetCargoHatch` | `open` | V2: toggle в полёте; блокировки §6.2. | `HatchLocked` | §6, динамика §6 |
| `RefuelCommand(PlayerId, Sequence)` | `Refuel` | — | Только `DockedStation`, не `Destroyed`, не полный бак, хватает кредитов, `m_after ≤ MassLoadLimit`. Списывает `ceil((MaxFuel−Fuel)·2)` кр., `Fuel = MaxFuel`. | `RefuelNotDocked`, `RefuelFull`, `RefuelNoCredits`, `RefuelOverweight` | §4.4, `gameplay-audit.md` |
| `EquipModuleCommand(PlayerId, Sequence, string ModuleId)` | `EquipModule` | `moduleId` | Phase C: только `DockedStation`, модуль существует, слот совпадает, кредитов хватает (цена модуля; старый сдаётся без выкупа), груз влезает в новый трюм, топливо — в новый бак, `m_after ≤ MassLoadLimit`; списывает кредиты, меняет id в лоадауте. | `EquipNotDocked`, `EquipUnknown`, `EquipNoCredits`, `CargoExceedsRack`, `FuelExceedsTank`, `EquipOverweight` | §2, Phase C |

**Расширения существующих команд (без смены JSON-формата):**
- `SetSupercruiseCommand`: сохраняет поля; добавляет проверки/отказы `SupercruiseAssistOff` (V2 FA
  OFF), `SupercruiseGearOrHatch`, `SupercruiseBoostActive`, `SupercruiseOverloaded`, `SupercruiseDocked`
  (+ посадка), `SupercruiseNoFuel`, `SupercruiseWrongMode`, `SupercruiseInsideEnvelope`,
  `SupercruiseDestroyed`; выключение `false` всегда разрешено. Legacy-условия и golden-сценарий
  (default-флаги) не меняются.
- `JumpCommand`: дополнительные условия `!LandingGearDeployed && !CargoHatchOpen` и
  `LandingPhase.None` (когда появится); отказ `JumpGearOrHatch`. Списание топлива/риск/`SetCurrentSystem`
  без изменений; существующие тесты (default-флаги false) зелёные.
- `BuyCommodityCommand`: ограничение ёмкостью трюма и `MassLoadLimit`, причина в `LastDenial`
  (`CargoFull`/`CargoMassLimit`/`TradeNoCredits`/`TradeNoStock`); `SellCommodityCommand` — без
  изменений. `BuyItemCommand`/`SellItemCommand` не трогаем (предметы без массы/лимита).
- `DockStationCommand`: при успехе — сброс `gear=false, hatch=false, boost=0`; `DockCommand`/
  landing-хуки — по §6.3 (только когда появятся классы посадки).

**Валидация:** `GameServer` по-прежнему проверяет только `PlayerId` и декодирование; все правила —
в `WorldSimulation.Apply*` (единый детерминированный источник для одиночки и сети). Отказ не
меняет физику/кредиты/топливо, но пишет `LastDenial`/`LastDenialSimTime` (это наблюдаемое поле
снимка; тест на детерминизм повторов). Валидные команды в Legacy: `SetEngPower/SetFlightAssist/
SetBoost/SetLandingGear/SetCargoHatch/EquipModule/Refuel` — `Refuel` и `EquipModule` можно
поддержать в Legacy-ядре (они не меняют физический golden, только кредиты/топливо/лоадаут; но
`BuyCommodity` меняет `TradeCargo`, что уже в снимке; refuel меняет `Fuel` — golden-сценарий его
не вызывает). Для простоты: `Refuel` и ограничение покупки — в общем ядре (доступны и в Legacy,
golden не затрагивают), V2-команды — только V2/после v5.

### 8.2. Снимок: `FlightSnapshot` (init-свойство, без изменения позиционного конструктора)

```csharp
// src/Core/Simulation/FlightSnapshot.cs
public sealed record FlightSnapshot(
    // состояние (имена согласованы с flight-model-dynamics.md §8.1)
    FlightModelKind FlightModel,
    bool FlightAssist,
    int EngPips,
    bool BoostActive,
    double BoostTimeRemaining,
    double BoostCooldownRemaining,
    bool LandingGearDeployed,
    bool CargoHatchOpen,
    // лоадаут (id для UI/сейва/оснащения)
    string HullId,
    string ThrusterId,
    string ArmorId,
    string CargoRackId,
    string FuelTankId,
    // производные эффективные величины (для HUD/Outfitting, без повторного счёта в UI)
    double MaxSpeed,          // V_cap (с пипсами, массой, деплоем)
    double BoostMaxSpeed,     // V_boost (1.6 * V_cap); для HUD-метки
    double PitchRate,         // рад/с, эффективный предел оси (без FA-yaw-фактора)
    double YawRate,
    double RollRate,
    double ThrusterEfficiency,// eff(m) 0..1
    double OptMass,
    double MaxMass,
    double DryMass,           // m_total - Fuel (включая броню/трюм/груз)
    double CargoMass,
    double CargoCapacity,
    double MaxFuel,
    // обратная связь
    FlightDenial LastDenial,
    double LastDenialSimTime)
{
    public static FlightSnapshot LegacyDefault { get; } = new(
        FlightModelKind.Legacy, true, 4, false, 0.0, 0.0, false, false,
        "smena", "thruster_2e", "armor_stock", "rack_50", "tank_50",
        4.0, 6.4, 1.8, 0.63, 1.62, 1.0, 100.0, 150.0, 50.0, 0.0, 50.0, 50.0,
        FlightDenial.None, 0.0);
}

// SimulationSnapshot: позиционный конструктор НЕ меняется; в теле записи:
public FlightSnapshot Flight { get; init; } = FlightSnapshot.LegacyDefault;
```

- **Почему так:** `SimulationSnapshot` — позиционная запись с 32 параметрами и `with`-копиями в
  тестах; добавление 20+ позиционных параметров сломало бы вызовы и десериализацию. Init-свойство
  сериализуется Newtonsoft как обычное свойство, участвует в `with` и в `SnapshotDigest`.
- **Обратная совместимость JSON:** старый JSON без `flight` десериализуется с `LegacyDefault`
  (значения совпадают с текущим поведением Legacy: 4.0/1.0/1.8/0.63/1.62); новый JSON со старым
  клиентом — лишнее свойство игнорируется (`MissingMemberHandling` по умолчанию Ignore). Это
  проверяется тестом `MessageCodec.DecodePayload<SimulationSnapshot>(oldJsonWithoutFlight)`.
- **Поля динамики:** `FlightModel`, `FlightAssist`, `EngPips`, `BoostActive`,
  `BoostCooldownRemaining`, `LandingGearDeployed`, `CargoHatchOpen` — те же имена, что в
  `flight-model-dynamics.md` §8.1; добавлены `BoostTimeRemaining` (для HUD-шкалы), id лоадаута и
  производные для HUD/оснащения. Если команда выберет плоские поля в `SimulationSnapshot`, набор
  переносится 1:1 без изменения смысла.
- **Что не дублируем:** `Speed`, `Velocity`, `Fuel`, `ShipMass`, `RemainingDeltaV`, `GForce`,
  `Supercruise` уже есть в `SimulationSnapshot`; `Overspeed = max(0, Speed − Flight.MaxSpeed)` и
  угол сноса HUD вычисляет сам из `Speed`/`Velocity`/`Orientation` (не хранить в снимке).
- **Легаси-заполнение:** `WorldSimulation.CaptureSnapshot()` в Legacy заполняет `Flight`:
  `FlightModel=Legacy`, `EngPips=4`, `MaxSpeed=profile.MaxSpeed`, `BoostMaxSpeed=1.6·MaxSpeed`,
  `PitchRate=MaxAngularRate·PitchAuthority`, `YawRate=MaxAngularRate·YawAuthority`,
  `RollRate=MaxAngularRate·RollAuthority`, `ThrusterEfficiency=1` (или расчёт по грузу? в Legacy
  массы груза нет → 1), `OptMass=100`, `MaxMass=150`, `DryMass=DryMass+Fuel`? — **осторожно:**
  в Legacy `ShipMass = DryMass + Fuel`, `DryMass` в снимке = `ShipPhysicsProfile.DryMass` (50),
  `CargoMass=0`, `CargoCapacity=50`, `MaxFuel=profile.FuelMass` (может быть 0.5 в тестах с
  `with { FuelMass=0.5 }` — `MaxFuel` должен быть реальным `MaxFuel`, не хардкод 50). В V2
  заполняется из резолвера. Это гарантирует, что HUD использует `MaxFuel` и в Legacy-тестах.
- **Digest:** `SnapshotDigest.FormatVersion = "darkspace-snapshot-v5"`; `JToken.FromObject`
  включит `Flight` (все свойства) → hash изменится. `ScalePhysicsTests.Digest_V4_DependsOnSupercruiseField`
  обновить на v5 (или переименовать `Digest_V5_*`); `SimulationReplayTests.EliteGolden` —
  только в рамках согласованного v5-релиза и ручного ревью (см. §8.3).
- **Порядок v5:** рекомендуется **один** v5-релиз, включающий `FlightSnapshot`, `LandingSnapshot`
  (если `landing-plan.md` готов) и переключение default на V2 (или Legacy остаётся default, но
  снимок всё равно v5 — тогда Legacy golden пересматривается один раз). До этого снимок и
  `FormatVersion` не трогать: V2-поля доступны через публичные свойства `WorldSimulation` для
  тестов; HUD-поля в локальном хосте можно временно брать из `WorldSimulation`/DTO (не в digest).
  Если `Landing` уже влит с v5 первым, наш снимок становится **v6**; лучше синхронизировать релиз,
  чтобы не гонять golden дважды.

### 8.3. Golden и детерминизм

- **Legacy (до v5):** `SimulationSnapshot`/`SnapshotDigest`/`SimulationReplay` не меняются; новые
  команды в Legacy — no-op; `Refuel`/лимит трюма не вызываются в golden-сценарии; все старые
  500 unit + 13 integration зелёные без правок ожиданий. Это главный «страж» двухдорожечной схемы.
- **V2 (за флагом `FlightModel = RigidBodyV2`):** свои тесты/свой replay hash (не golden до
  тюнинга); после стабилизации — литеральный hash вручную, сравнение состояний (позиция,
  скорость, топливо, масса, угол, ПК), не автогенерация. Напоминание из динамики: V2-расход
  экспоненциальный, после 10 с на 0.6 газа топливо ≈ 45.123, а не 45.0; это ожидаемо.
- **v5:** `FlightSnapshot`/`LandingSnapshot` меняют схему digest → новый hash; до/после сравнить
  дампы (должны отличаться только новые поля/`LegacyDefault`-значения; физика Legacy не должна
  измениться). Обновить `docs/simulation-replay.md`, `MEMORY.md`, литеральные hash в тестах.
- **Кроссплатформенность:** только `double`, `+ − × ÷`, `Math.Sqrt/Min/Max/Clamp`, без `Math.Pow/
  Exp` в новых формулах (квадрат — `x*x`); `Sin/Cos` остаются в кватернионе; digest округляет
  до 1e-6; CI Linux/Windows обязателен для V2/v5.
- **Отказы меняют снимок:** `LastDenial`/`LastDenialSimTime` входят в digest; отклонённая команда
  меняет наблюдаемое состояние (но не физику/баланс). Это детерминированно и полезно для тестов;
  в golden-сценарии отказов нет → поля `None/0.0`.

### 8.4. Сохранение и восстановление

- **`ShipState` (SaveGame v2, вместе с `unification-plan.md`):**
  - `HullId = "smena"`, `ThrusterId = "thruster_2e"`, `ArmorId = "armor_stock"`,
    `CargoRackId = "rack_50"`, `FuelTankId = "tank_50"`;
  - `EngPips = 4`, `FlightAssist = true`, `BoostTimeRemaining = 0`, `BoostCooldownRemaining = 0`,
    `LandingGearDeployed = false`, `CargoHatchOpen = false`;
  - существующие `Fuel`, `MaxFuel` (заполнять из бака), `Name`, `HullIntegrity`; `Cargo` (item)
    оставить как есть; `TradeCargo` — в `WorldSimulationState`/`WorldState` по плану унификации.
- **JSON-совместимость:** старый сейв без новых полей получает дефолты инициализаторов;
  `SaveMigrations` v1→v2 — no-op для новых полей + существующие шаги унификации. `CurrentVersion`
  поднимается в том же изменении, что и реальный маппер (не раньше), чтобы не плодить версии.
- **`WorldSimulationState`:** добавить `ShipLoadout Loadout`, `EngPips`, `FlightAssist`,
  `BoostTimeRemaining`, `BoostCooldownRemaining`, `LandingGearDeployed`, `CargoHatchOpen`,
  `ArmorMass`/`ModuleMass`/`CargoMass` (или вычислять из лоадаута/трюма/топлива) + существующие
  поля из `unification-plan.md`. `RestoreState` проверяет: id существуют, `EngPips 0..4`, таймеры
  конечны и ≥ 0, груз влезает в трюм, `Fuel <= MaxFuel`, масса конечна; `LastDenial` не обязан
  сохраняться (сбросить в `None`/0).
- **Тест round-trip:** `WorldSimulation (V2) → CaptureState → SaveGameMapper → SaveSerializer →
  FromJson → RestoreState → CaptureSnapshot` даёт тот же digest; продолжение симуляции из
  восстановленного состояния с теми же командами совпадает с непрерывным прогоном. Загрузка
  посреди буста/с включённым шасси/люком/на другой системе сохраняет таймеры/флаги/пипсы.
  Сейчас сейв v1 хранит только сид — до реализации v2 прогресс по-прежнему теряется; это
  ограничение этапа, а не MVP-полёта.

### 8.5. Экономика и прогрессия (хуки)

- **Кредиты:** старт 1000; источники — продажа товаров/предметов, будущие контракты «Смены»
  (500–950 кр. за контракт в `gameplay-audit.md`); траты — закупка товаров, заправка (2 кр./ед.,
  полный бак с пустого 100 кр.), Phase C оснащение (2200–6500 кр. за тягу, 2500–6000 за броню,
  1800–4200 за трюм, 1200–2800 за бак).
- **Точки прогрессии:** `thruster_2d` (mass 120/190, `ThrustScale 1.05`) позволяет комфортно
  возить полный трюм 80/120; `thruster_3c` (150/230, 1.15) — тяжёлые сборки; `rack_80/120` —
  больше груза (и больше массы); `tank_75/100` — дальность/меньше заправок; броня — задел под
  бой (в MVP только масса). Всё покупается на станции через `EquipModuleCommand` (Phase C).
- **Связь с «Сменой»:** лимит трюма `50` совпадает с `TradeCargoCapacity` из `gameplay-audit.md`;
  `RefuelCommand` — из того же плана; `Notices`/тосты — общий механизм с `LastDenial` (если
  `Notices` появится раньше, `LastDenial` можно оставить как быстрый канал HUD или отображать
  оба; главное — не дублировать тексты в ядре).
- **Баланс:** цифры модулей — стартовое предложение; после плейтеста меняются только каталоги и
  `FlightTuning`, тесты — по инвариантам, а не по «магическим» значениям (кроме явных узлов
  `eff(opt)=1`, `eff(max)=0`, `eff(50)=0.5`, 4 пипса = текущий профиль).

### 8.6. Фазы внедрения (game-системы)

| Фаза | Содержание | Ядро/UI | Golden / тесты | Критерий готовности |
|---|---|---|---|---|
| **Game A (S/M): данные, масса, пипсы, HUD-данные** | `HullCatalog`/`ThrusterCatalog`/`ModuleCatalog`/`ShipLoadout`/`FlightTuning`/`ShipPerformanceResolver`/`FlightDenial`; лимит трюма и `MassLoadLimit`; `RefuelCommand`; хранение лоадаута/ENG/массы в `WorldSimulation` (V2-ветка, Legacy default); UI-виджеты HUD (ENG/масса/топливо от `MaxFuel`/FA-бейдж/тосты) — после появления `FlightSnapshot` или временно через локальный DTO. | Новые файлы `Systems/Flight/*`, правки `WorldSimulation` (частично `partial`), `ShipHud`/`SystemFlightView`/`MarketPanel`; `CommandType`/`CommandCodec` для `SetEngPower`, `Refuel`. | Legacy v4 не меняется; unit: каталоги, кривая, пипсы, лимит трюма/массы, заправка, резолвер; V2-тесты; v5 — в согласованном релизе. | Стоковый сток-лоадаут даёт `m=100, eff=1, V_cap 4.0/3.2/2.4` на 4/2/0 пипсах; полный трюм 50 → `m=125, eff=.75, V_cap 3.0`; покупка не превышает 50 ед. и `MassLoadLimit`; HUD показывает ENG/массу/топливо; старые тесты зелёные. |
| **Game B (M): буст, конфигурация, FA-UI, посадка** | `SetBoostCommand`/`SetLandingGear`/`SetCargoHatch`/`SetFlightAssist` (вместе с динамикой V2 Phase 2–3), проверки/отказы, кулдаун/оверспид/жёсткий предел (в динамике), хуки посадки `Descent/Landed/Takeoff`, HUD буст/оверспид/шасси/люк/FA/лестница, тосты, подсказки. | `WorldSimulation.FlightV2.cs`/`Landing`-хуки, `ShipHud`/`SystemFlightView`, `CommandCodec`. | V2-тесты буста/деплоя/FA/затухания/отказов; Legacy не затронут; v5-снимок — в согласованном релизе. | 4 пипса/100 массы: буст 6.4, затухание 0.5, кулдаун 4 с; шасси 0.85/люк 0.90, буст/SC/прыжок запрещены; посадка ставит/убирает шасси автоматически; отказы видны тостом; headless smoke. |
| **Game C (M/L): оснащение, экономика, сейв** | `EquipModuleCommand`, каталог брони/трюмов/баков/тяги, `OutfittingPanel`, цены/прогрессия, реальный сейв v2 (`SaveGameMapper` + `ShipState` поля), восстановление `WorldSimulationState`, опционально аварийный буксир. | `OutfittingPanel`, `MarketPanel`, `Save/*`, `WorldSimulationState`; UI — `O` на станции. | Round-trip сейва v2, миграция v1→v2, оснащение (цены/отказы/масса/трюм/бак), UI smoke; v5/v6 golden. | Игрок покупает/ставит модуль на станции, видит массу/КПД/Δv до покупки; «Продолжить» возвращает лоадаут/пипсы/флаги/груз/топливо; `EquipModule` не создаёт перегруз. |

**Согласование с роадмапом динамики:** динамика Phase 1 (6DOF+FA) → Phase 2 (масса/ENG/буст) →
Phase 3 (деплой/HUD/посадка) → Phase 4 (default V2 + v5). Наши A/B лучше **вести параллельно с
Phase 2–3** (ядро/каталоги можно писать сразу, UI — после v5), а **v5/golden — один раз** в
Phase 4. Если v5 нужен раньше (например, для демо HUD), это осознанное решение: тогда Legacy v4
golden заменяется на v5 один раз, а динамика продолжает V2 за флагом; не делаем два-три
пересчёта hash.

### 8.7. MVP cut line и отложенное

**В MVP (Game A + B, минимум):**
- Корпус `smena`, стоковые `thruster_2e`/`armor_stock`/`rack_50`/`tank_50`; каталоги содержат
  Phase C модули, но купить их нельзя (или только через команду в тестах).
- ENG 0..4 (`SetEngPowerCommand`, `PgUp/PgDn`), HUD-клетки, интерполяция, отказы.
- Кривая массы `opt=100/max=150`, груз 0.5 массы/ед., лимит трюма 50, `MassLoadLimit` 0.25,
  `RefuelCommand`, HUD-масса/КПД/топливо от `MaxFuel`, `MarketPanel` `ТРЮМ N/50`.
- Буст (`B`, удержание): 1.6×, 2.0× тяга, 2 с, 4 с кулдаун, 0.5 затухание, запреты; HUD-шкала.
- Шасси/люк (`L`/`K`): 0.85/0.90, запреты буста/SC/прыжка, хуки посадки, HUD-предупреждения.
- FA (`Z`): флаг, команда, HUD-бейдж; yaw-фактор и вся физика FA — из динамики.
- `FlightSnapshot` в снимке (v5), `FlightDenial` + тосты; тесты; обновление путеводителя/подсказок.
- Сохранение: поля в `ShipState` и `WorldSimulationState` (реальный сейв v2 — по мере готовности
  unification; без него прогресс теряется, как сейчас).

**Отложено (не в MVP):**
- SYS/WEP-пипсы, конденсатор/энергосеть, `PowerDraw` как расход, тепло/перегрев буста.
- Щиты, оружие, урон, броня `Protection` как боевая механика, `ShipData`-интеграция.
- Покупка/оснащение в UI (`EquipModuleCommand`, `OutfittingPanel`) — Phase C; каталог готов.
- Cargo scoop / сбор плавающего груза; сброс груза в космосе; аварийный буксир.
- G-лимитер/потеря сознания; авто-торможение FA (`AutoBrake`), killrot, autopilot.
- Несколько корпусов/классов, несколько трюмных стоек, броня «легче стока».
- Полный редизайн HUD/кокпита, процедурный звук, анимации шасси.
- Перебалансировка `EliteAligned`/Legacy под новые числа (Legacy остаётся как есть).

### 8.8. Тесты (unit xUnit + integration + smoke)

1. **Каталоги/валидация:** уникальные id; дефолтные id существуют; `OptMass < MaxMass`; цены ≥ 0;
   массы ≥ 0; `ShipLoadout.Default.Validate()`; неизвестный id → исключение/fallback при загрузке.
2. **Пипсы (`HullFlightTable`/`SetEngPower`):** интерполяция в узлах 0,1,2,3,4 (p=4 = текущий
   профиль: 4.0/5.0/4.5/1.75/1.8/1.0; p=2: 3.2/4.0/3.6/1.4/1.5/0.75; p=0: 2.4/3.0/2.7/1.05/1.2/0.5);
   монотонность; `SetEngPower(-1/5)` не меняет состояние и ставит `EngPipsOutOfRange`; codec
   round-trip; суперкруиз не зависит от пипсов; Legacy no-op; смена пипсов меняет V2-hash, но не
   Legacy-физику.
3. **Кривая массы (`ThrusterCurve`/резолвер):** `eff(50)=0.5`, `eff(100)=1`, `eff(125)=0.75`,
   `eff(140)=0.36`, `eff(150)=0`, `eff(>150)=0`; непрерывность в opt; `SpeedFactor=1` ниже opt;
   `Validate` бросает при `max<=opt`; `F_opt`/`Δv` для стока; ниже opt `a` постоянна, выше —
   падает; `RemainingDeltaV` = `v_e ln(m/m_dry)`; при `m≥max` 0/overload; масса груза/брони/трюма
   входит в `ShipMass`.
4. **Груз/рынок/заправка:** `CargoCapacity` 50 сток; покупка >50 урезается; `MassLoadLimit`
   урезает покупку при трюме 80/полном баке до 76 ед.; `Sell` всегда; `Buy` без денег/запаса/
   места → `LastDenial`; `Refuel`: только док, цена `ceil((MaxFuel−Fuel)·2)`, полный бак, нет
   денег, перегруз; масса/`ShipMass`/`eff`/`Δv` меняются на следующем тике; существующие
   `WorldSimulationTests`/`StationTradingTests` зелёные.
5. **Буст (V2):** активация при условиях; отказы (кулдаун, нет топлива, суперкруиз, док, шасси/
   люк, перегруз); `V_boost=1.6 V_cap`; `F_boost=2.0 F_opt eff`; расход растёт; длительность ≤2 с;
   кулдаун 4 с; после отпускания/2 с оверспид `|v|` убывает линейно 0.5 SU/с² до `V_cap`
   (6.4→4.0 за 4.8 с ± тик), направление `v̂` сохраняется; в FA OFF ниже `V_cap` импульс
   сохраняется, выше — режется; при нуле топлива буст выключается; `SetBoost(false)` всегда
   выключает; повторный `true` на кулдауне отклоняется.
6. **Конфигурация/посадка:** множители 0.85/0.90/0.765 на V_cap/F/α/ω; буст/SC/прыжок запрещены;
   `L/K` блокируются в SC/бусте/доке/посадке; сбросы в `SetCurrentSystem`/`InitializeShip`;
   хуки `Descent`→gear true, `Landed` true, `TakeOff`→false после `CompleteTakeOff`; `ApplyDock`
   закрывает люк; (после реализации landing) `DockCommand` с открытым люком/шасси не ломает рельс.
7. **Суперкруиз/отказы:** все ветки `ApplySupercruise` ставят ожидаемый `LastDenial` и не меняют
   состояние/топливо; FA OFF/gear/hatch/boost/перегруз блокируют вход; `false` всегда выключает;
   существующие `ScalePhysicsTests` (200/40/0.05, конверт, автосброс) зелёные на V2 при
   `FlightAssist=true, gear=false, hatch=false, pips=4, m=100` (или с явными ожиданиями V2).
8. **Снимок/кодек/сеть:** `MessageCodec` round-trip V2-снимка; старый JSON без `flight` даёт
   `LegacyDefault`; digest чувствителен к `EngPips`, `BoostActive`, `BoostCooldownRemaining`,
   `LandingGearDeployed`, `CargoHatchOpen`, `LastDenial`; `CommandCodec` round-trip новых команд;
   `GameServer`/loopback: клиент шлёт `SetEngPower/SetBoost/SetLandingGear/SetCargoHatch/Refuel`,
   видит изменения в `Latest`; чужой `PlayerId` отклоняется; два сервера с одним сценарием дают
   одинаковый снимок.
9. **Replay/golden:** Legacy v4 не меняется до v5 (страж); V2 replay дважды + через codec
   совпадает, отличается от Legacy; после v5 — новый литеральный hash (вручную), `LegacyDefault`
   в старом JSON; `docs/simulation-replay.md` обновлён.
10. **Сохранение:** `ShipState` round-trip новых полей; `SaveMigrations` v1→v2; `WorldSimulationState`
    Capture/Restore (V2, с грузом/пипсами/таймерами/флагами) → одинаковый digest и продолжение;
    fallback неизвестных id; загрузка на станции/в полёте/на посадке (после landing).
11. **UI smoke/визуал (headless + Compatibility/RDP):** `SystemFlightView` без ошибок; скриншоты
    640×480: ENG 0/2/4, скорость в норме/оверспиде/супере, буст готов/активен/кулдаун, масса
    норма/жёлтая/перегруз, шасси/люк, FA ON/OFF, тост «СУПЕРКРУИЗ: ВНУТРИ 16 ЕД. ОТ ТЕЛА»,
    `ТРЮМ 12/50`, `U — заправка`; проверить, что новые подписи не перекрывают сканер/крен/`Help`.

### 8.9. Риски, расхождения и открытые вопросы

| # | Риск/вопрос | Почему важно | Мера/решение |
|---|---|---|---|
| 1 | **Золотые хеши и три параллельных документа** (динамика, посадка, наш снимок) | Любое поле снимка меняет digest; несколько бампов v5/v6 → лишние пересчёты и конфликты | Один согласованный v5-релиз: `FlightSnapshot` + `LandingSnapshot` (если готов) + переключение default; до него снимок не трогать; Legacy golden v4 — страж; hash только вручную. |
| 2 | **Расхождение чисел деплоя:** ТЗ-пример 0.6/0.5 vs динамика 0.85/0.90 + запрет буста | Документы разойдутся, если не зафиксировать | Baseline = динамика (0.85/0.90, boost запрещён); 0.6/0.5 — тюнинг `DeployProfile` + `BoostCapFactor` (нужно решение владельца). |
| 3 | **Дефолт пипсов 4 vs 2** | При 4 пипсах V2 = текущие ощущения; при 2 — медленнее (3.2 SU/с), но больше «запаса» | Оставить 4 в V2 (как динамика §4); `FlightTuning.DefaultEngPips` — одна константа; в UI явно `ENG 4/4`. |
| 4 | **Масса единицы товара 0.5** | В `CommodityCatalog` единицы «т/кг/г»; 1 ед. = 0.5 массы — абстракция | Зафиксировать в `FlightTuning.TradeCargoUnitMass = 0.5` и в подсказке рынка; при желании — таблица масс по товарам позже (изменит баланс/тесты). |
| 5 | **`eff=0` / softlock** | По динамике при `m≥maxMass` `F=τ=0`; игрок может застрять | Экономика/лоадаут не пускают ниже `eff 0.25`; `RefuelOverweight`; Phase C — аварийный буксир; limp RCS не вводим (противоречит `τ=0`). |
| 6 | **Ощущение FA ON на полном ходу** (7.2 g, радиус 32 SU) | Вкусовой риск; плейтест до v5 | Не блокирует game-слой; динамика §8.5: принять/тюнить таблицу, G-лимитер, `StrafeSpeedFraction`. HUD показывает G/оверспид. |
| 7 | **HUD 640×480 перегружен** | Правый блок 108 px, новые индикаторы, `Help` длинный | Компактные подписи 11 px, 3 полосы + ENG; полный список клавиш — в Guide; проверить скриншотами; при необходимости вынести массу в `Status`. |
| 8 | **Клавиши `R`/`V` (лифт) vs `R` (заправка в gameplay-audit), `L` (шасси) vs будущая доска контрактов `L`** | Конфликт контекстов | `R`/`V` — лифт в полёте; заправка — `U` (на станции); `L` в полёте — шасси, на станции (позже) — доска контрактов (шасси там заблокировано). Зафиксировать в `_help`/Guide. |
| 9 | **Сеть/кооп: отказы и пипсы** | В friendslop несколько игроков на одном корабле; кто меняет пипсы/шасси | В MVP — один `PlayerId=1`; в коопе команды идут через сервер, `WorldSimulation` валидирует; роли/разрешения — отдельная задача (`friendslop-plan.md`). `LastDenial` — общий для всех клиентов (ласточка), позже per-player notices. |
| 10 | **Сейв v1 не восстанавливает прогресс** | Новые поля не спасут «Продолжить» без `SaveGameMapper` | Включить поля в `ShipState`/`WorldSimulationState` заранее; реальный round-trip — в Phase C вместе с `unification-plan.md` v2. |
| 11 | **Старые потребители `ShipPhysicsProfile.Default.MaxSpeed/FuelMass`** | `ShipHud`, `SystemFlightView`, `SystemMapOverlay` | Перевести на `s.Flight.MaxSpeed/MaxFuel`; `SystemMapOverlay` — опционально; поиск по `Default.` перед реализацией. |
| 12 | **Кроссплатформенный hash V2** | `Sin/Cos`, `Math.Sqrt`; digest 1e-6 | Только разрешённые операции в новых формулах; CI Linux/Windows; ручное ревью golden; не использовать `Math.Pow/Exp`. |

**Открытые вопросы владельцу (до реализации Phase B/C):**
1. Принять ли baseline деплоя 0.85/0.90 + запрет буста (как в динамике) или жёсткий вариант
   0.60/0.85 и `BoostCapFactor` 0.5/0.85 (как в примере ТЗ)?
2. Оставить ли `EngPips = 4` по умолчанию в V2 или 2 (текущее ощущение vs запас)?
3. Масса единицы товара `0.5` или `0.1` (компромисс между «груз ощутим» и «полный трюм не душит»)?
4. Нужна ли заправка `U` уже в Game A или вместе с `OutfittingPanel` в Phase C?
5. Нужен ли аварийный буксир/сброс груза в MVP или достаточно профилактики `eff ≥ 0.25`?
6. Порядок v5: объединять ли `FlightSnapshot` + `LandingSnapshot` + переключение default в один
   релиз (рекомендуется) или выпускать отдельными версиями?

---

## 9. Итоговая сверка с `docs/flight-model-dynamics.md`

- **Используются как есть (не дублируются):** `HullGeometry`/`HullFlightTable`/`ThrusterCurve`/
  `DeployProfile`/`RigidBodyProfile`/`MassProperties`, формулы сил/моментов, FA ON/OFF,
  `EnforceSpeedCap`, `AssistYawFactor 0.7`, `OverspeedDecel 0.5`, `BoostSpeedFactor 1.6`,
  `BoostThrustFactor 2.0`, `BoostDurationMax 2.0`, `BoostCooldown 4.0`, `OptMass 100/MaxMass 150`,
  значения деплоя 0.85/0.90, имена команд `SetFlightAssistCommand`/`SetEngPowerCommand`/
  `SetBoostCommand`/`SetLandingGearCommand`/`SetCargoHatchCommand` и поля снимка
  `FlightModel/FlightAssist/EngPips/BoostActive/BoostCooldownRemaining/LandingGearDeployed/CargoHatchOpen`.
- **Добавляет наш документ:** каталоги корпусов/тяги/брони/трюмов/баков и цены; `ShipLoadout` и
  сериализацию; `RefuelCommand`/`EquipModuleCommand`; лимит трюма и `MassLoadLimit` (0.25);
  `TradeCargoUnitMass 0.5`; `LastDenial`/тосты; `FlightSnapshot` как init-свойство (вместо
  плоских позиционных полей — для обратной совместимости JSON/конструктора); HUD-детали и
  клавиши; сейв-поля и тесты.
- **Расхождения, вынесенные на решение:** значения деплоя/запрет буста (п. 8.9 №2), дефолт
  пипсов (№3), масса единицы груза (№4), формат полей снимка (вложенное `Flight` vs плоские —
  при желании команды переносится 1:1), срок v5 (№1). Всё остальное совместимо: динамика может
  внедряться за флагом `FlightModel = RigidBodyV2`, а этот слой — поверх неё без изменения
  Legacy-поведения и golden v4 до согласованного v5.
