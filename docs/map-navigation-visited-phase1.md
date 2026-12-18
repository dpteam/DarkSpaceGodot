# Dark Space — навигация с карты, Креатив и посещённые места: Phase 1

**Дата:** 2026-12-18
**Версия движка:** Godot **4.7.1** stable (.NET) / C# 12 / .NET 8, логический кадр 640×480 (PS1-постпроцесс).
**Ветка:** `zz/map-nav-return` (worktree от `7cf89e8`).
**Статус:** Phase 1 реализована:
- чистое ядро `src/Core/Navigation/**` (новые файлы, namespace `DarkSpace.Core.Navigation`);
- карта мироздания: действие **«ЛЕТЕТЬ СЮДА»** / **«КРЕАТИВ: К ЦЕЛИ»**, план/отказы/топливо/ETA/риск, заказ `NavigationIntent` и возврат в полёт;
- полёт: приём `NavigationIntent`, оверлей курса/шага/ETA/угла/подсказок «жми J/X/N», маркер цели, автозапись посещённых мест;
- панель **«ПОСЕЩЁННЫЕ МЕСТА»** (`VisitedPlacesPanel`): список/поиск/фильтр/группировка/сортировка, карточка, заметка/имя/булавка/«куда вернуться»/удаление, возврат в полёт;
- **76 новых unit-тестов** (`NavigationTravelTests`, `NavigationSessionTests`, `VisitedPlacesTests`).

**Исправление (ветка `zz/map-travel`, 2026-12-18):**
- подписка `UniverseMapPanel.TravelRequested/VisitedPlacesRequested` стала идемпотентной и выполняется сразу после создания панели (порядок `SetupM0Ui`/`SetupNavigationUi` больше не ломает «ЛЕТЕТЬ СЮДА»);
- кнопки «ЛЕТЕТЬ СЮДА» и «КРЕАТИВ: К ЦЕЛИ» разведены по вертикали (раньше в креативе прямоугольники совпадали, и клик по «КРЕАТИВ» попадал в обычную кнопку); в креативном режиме карты `Enter`/двойной клик/геймпад/основная кнопка тоже ведут креативным планом;
- фактический креативный режим берётся из `GameContext.CurrentStartPlan`/`GameSession.StartPlan` (`NavigationContextRules.ResolveCreativeMode`) и передаётся в `UniverseMapPanel.Open`/`VisitedPlacesPanel.Open` + `SetCreativeMode(true)`;
- локальные цели текущей системы, включая узел/систему текущей системы, разрешаются в конкретную цель (станция, иначе первое тело) через `NavigationContextRules.ResolveLocalTarget`, выбираются `SetTargetCommand` и получают `SetAutoNavigateCommand` в ClassicElite;
- креативный межсистемный переход реально выполняется **на месте**: `GameServer.SetCurrentSystem` (локальный loopback) или `RoomHost.SetCurrentSystem` (хост) переводят симуляцию, затем `SystemFlightView.RebuildSystemInPlace` в той же сцене очищает старые узлы/материалы, строит новую детерминированную модель, обновляет бесшовный rig/якоря, освещение, грозовые слои, диковинки и журнал посещённых мест; клиент без права смены системы получает понятное сообщение, а при смене системы хостом перестраивает мир по новому снимку;
- обычный межсистемный курс по-прежнему регистрирует `NavigationSession` и ведёт по шагам/подсказкам без телепорта.

**Что не изменялось:** `src/Core/Simulation/**`, `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden-сценарий, сеть,
`src/Core/Seamless/**`, `SaveGame`, `MainMenu*`, `SettingsPanel*`, `Tts*`, `StationHubView*`, `src/Core/Station/Mega/**`,
`README.md`, `MEMORY.md`, `ROADMAP.md`, `docs/README.md`.

---

## 1. Сценарий «выбрал чёрную дыру → полетел»

### 1.1. Обычный режим
1. Игрок в полёте открывает карту системы (`Tab`) → **карту мироздания** (`Shift+Tab` или плашка «мироздание ›») или экран «Обзор вселенной».
2. Находит ЧД: поиск `/` (например, `звезда:...`), слой «чёрные дыры», клик по маркеру (ЧД — кольцо с дугой) или слой «Аттракторы» (`G`, отрицательные индексы −1…−256).
3. В карточке справа внизу виден блок **«ПОЛЁТ»**:
   - `прыжков N · дистанция · ETA · топливо X ед. · риск Y%`;
   - первый шаг («Прыжок: …»), для Аттрактора — допуск/предупреждение/риск;
   - при отказе — причина и практическая подсказка (`не хватает топлива · заправьтесь…`, `нужна технология выше…`, `Аттрактор без допуска · нужен ранг Архитектора…`, `слишком далеко…`, `цель совпадает…`, `цель заблокирована`).
4. Игрок нажимает **«ЛЕТЕТЬ СЮДА»** или `Enter`, или двойной клик по узлу, или геймпад `X`/`A`, или клик/тап по кнопке.
   - Если план выполним: карта закрывается (и карта системы тоже — возврат **в полёт**), в полёте принят `NavigationIntent`, включён оверлей навигации.
   - Если отказ: карта не закрывается, в футере/статусе — причина и подсказка; план остаётся на экране.
5. В полёте оверлей показывает:
   - `КУРС: <цель> · шаг i/N`, ETA/дистанцию/риск/угол;
   - подсказку: `РАЗВЕРНИСЬ К ЦЕЛИ · ЖМИ J — ПРЫЖОК`, `ЖМИ J — ПРЫЖОК («Каскадёр»/гипердвигатель)`, `ЖМИ X — СУПЕРКРУИЗ · ЖМИ N — АВТОПИЛОТ`, `ЖМИ N — АВТОПИЛОТ · F — ПОСАДКА` / `G — СТЫКОВКА`;
   - маркер цели (кольцо/стрелка у края) для локальной планеты/станции.
6. Локальная цель (планета/тело/станция **текущей** системы) сразу получает существующие команды симуляции:
   `SetTargetCommand` (тело или `WorldSimulation.StationTargetIndex`) и, если заказ просит автопилот и режим `ClassicElite`/не в доке/не в посадке, `SetAutoNavigateCommand(engage: true)`.
   Цель в другой системе/галактике: симуляция **не мутируется**; сеанс ведёт по шагам и подсказкам, прыжок/переход — существующими средствами полёта/контрактом следующих фаз (см. §7).

### 1.2. Креатив
1. На карте нажать `V` (или включить креатив Аттракторов) — появится вторая кнопка **«КРЕАТИВ: К ЦЕЛИ (бесплатно)»** и жёлтая строка «КРЕАТИВ: бесплатно и мгновенно».
2. Для любой цели (далёкая галактика, Аттрактор без допуска, координаты, планета) строится `CreativeTravel`-план:
   - `IsCreative = true`, `IsInstant = true`, топливо/ETA/риск = 0, технология/дальность игнорируются;
   - шаги: `CreativeJump` («Креатив-прыжок») → `CreativeInstant` («Мгновенный переход по якорю»), для локальной цели — `Align` → `CreativeInstant`;
   - `SandboxCommand` — текст контракта: `/tp system G S`, `/tp planet G S B`, `/tp station G S`, `/tp attractor -N`, `/tp coords X Y Z`, `/tp node <id>`.
3. После подтверждения полёт получает `NavigationIntent` с креативным планом; оверлей показывает `КРЕАТИВ: ЖМИ N — АВТОПИЛОТ · переход по sandbox-контракту` / `КРЕАТИВ: ЖМИ J — ПРЫЖОК`, а в строке — `sandbox.teleport: /tp …`.
4. **Мгновенный переход на месте.** Ядро не создаёт новых сцен/загрузок. Для локальной цели креативного плана (`Planet/Body/Station` текущей системы) выполняются `SetTargetCommand`/`SetAutoNavigateCommand` и показывается статус перехода. Для межсистемной цели локальный `GameServer.SetCurrentSystem` или `RoomHost.SetCurrentSystem` переводит авторитарную симуляцию в целевую систему, после чего `SystemFlightView.RebuildSystemInPlace` пересобирает модель, меши, бесшовный rig, освещение, диковинки и визит в той же сцене (HUD/UI и сцена сохраняются). Клиент без права смены системы получает отказ с подсказкой, что систему меняет хост; при смене системы хостом клиент перестраивает мир по новому снимку. Контракт `sandbox.teleport` (`CreativeTravel.SandboxCommandName`) и `AnchorKey` остаются в сообщении/логе как аудит перехода.
5. При принятии креативного заказа к Аттрактору метка визита фиксируется автоматически (`VisitedPlaceLedger`, тип `Attractor`, якорь `attractor:-N`); при успешном межсистемном переходе визит в новую систему записывается сразу (`ForSystem`).

---

## 2. Ядро `src/Core/Navigation/**`

| Файл | Типы и назначение |
|---|---|
| `NavigationTarget.cs` | `NavigationTargetKind` (`None, MapNode, System, Planet, Body, Station, Attractor, NegativeIndex, Coordinates`), `NavigationDenialReason` (`NoTarget, SameLocation, UnknownTarget, NoFuel, TechLocked, TooFar, RangeExceeded, Blocked, AttractorLocked, NoPath, RiskTooHigh, TimeExceeded, InvalidTarget`), `NavigationTarget` (id, имя, узел, галактика/система/тело, индекс Аттрактора, координаты, `AnchorKey`, `IsKnown/IsLocked`, фабрики `FromMapNode/FromSystem/FromPlanet/FromBody/FromStation/FromAttractor/FromAttractorIndex/FromCoordinates/FromVisitedPlace`, `SystemNodeId`, `TryResolveMapNodeId`, `StableKey`). |
| `TravelPlan.cs` | `TravelStepKind` (`Jump, Supercruise, Align, Approach, Land, Dock, Scan, Arrive, CreativeJump, CreativeInstant`), `TravelStep`, `MapTravelOrder` (цель, точки, `TravelCapability`, Креатив, корабль/топливо/время/прогресс Архитектора/узел Аттрактора), `TravelPlan` (шаги, топливо/ETA/риск/прыжки, причина/подсказка, `IsCreative/IsInstant`, `AnchorKey`, `SandboxCommand`, `Route`), `TravelPlanner.Plan` — маршрут по карте через `MapUxRoutePlanner` (мультипрыжок/промежуточные точки), локальные шаги «суперкруиз → заход → посадка/стыковка», Аттракторы (гейт Архитектора + оценка), свободные координаты. |
| `CreativeTravel.cs` | `CreativeTravelTransition`, `CreativeTravel`: бесплатный/мгновенный план (`BuildPlan`), контракт перехода (`BuildTransition`), sandbox-команда (`BuildSandboxCommand`, `SandboxCommandName = "sandbox.teleport"`). |
| `NavigationSession.cs` | `NavigationSessionState` (`Idle, Planned, Active, Completed, Cancelled, Denied`), `NavigationMarkerKind`, `NavigationIntent` (цель, план, автопилот, источник, детерминированный `IntentId`), `NavigationReading` (снимок полёта только на чтение: система/узел/время/топливо/док/суперкруиз/автопилот/разрушен/посадка/направления/дистанция), `NavigationTelemetry` (шаг, ETA, дистанция, риск, угол, разворот, `CanJump/CanSupercruise/CanAutoPilot`, автопилот, маркер, прогресс, подсказка, sandbox-контракт), `NavigationSession` (`Update`, `AdvanceStep`, `Complete/Cancel/Deny`, порог разворота `TurnThresholdDegrees = 12°`). |
| `NavigationSaveState.cs` | JSON schema 1: `NavigationSaveState`, `NavigationSaveTarget`, `NavigationSavePlan`, `NavigationSaveStep`, `NavigationSaveReport`; `ToJson/FromJson/TryFromJson/Clamped/Normalize`; `NavigationSession.ToSaveState/Restore/TryRestore`. |
| `NavigationText.cs` | Русские подписи типов/шагов/отказов/подсказок, `PlanSummary`, инвариантное форматирование. |
| `VisitedPlace.cs` | `VisitedPlaceKind` (`System, Planet, Station, City, Settlement, Ruin, Poi, Mine, Oasis, PowerPlace, Shop, Npc, Terminal, Attractor, Coordinates, Custom`), `VisitedPlaceOfferKind` (`ActiveMission, Trader, Resource, Unfinished, Npc, Shop, Terminal, PointOfInterest`), `VisitedPlacesGroupBy`, `VisitedPlacesSort`, `VisitedPlaceOffer`, `VisitedPlace` (id/ключ, тип, имя, система/координаты/якорь, регион, счётчик визитов, первое/последнее время, история до 16, заметка до 120, иконка/цвет, булавка, записи «что есть/осталось» до 16), `PlaceVisitEvent`, `PlaceVisitRules` (лимиты, ключи, очистка, цвета/иконки, фабрики событий для систем/планет/станций/Аттракторов/координат/прочих мест). |
| `VisitedPlaceLedger.cs` | `VisitedPlacesQuery`, `VisitedPlaceGroup`, `VisitedPlacesResult`, `VisitedPlaceLedger`: `RecordVisit` (повторы/история/слияние записей/вытеснение старых при лимите 256, защита булавок и «куда вернуться»), `Find*`, `SetReturnPin`, `ReturnPlace/ReturnTarget`, `SetPinned`, `SetNote`, `Rename`, `SetStyle`, `Delete/Clear`, `AddOffer/SetOffers/CompleteOffer/RemoveOffer`, `Query` (поиск по имени/заметке/региону/типу/содержимому, фильтры, сортировки, группировка по типу/региону, лимит), `BuildReturnTarget`, связь с закладками `SyncBookmark/SyncReturnBookmark/RemoveBookmark`, `ToState/LoadState/ToJson/TryLoadJson`. |
| `VisitedPlacesState.cs` | JSON schema 1: `VisitedPlacesState`, `VisitedPlacesReport`; `ToJson/FromJson/TryFromJson/Clamped/Normalize` — схема, дубликаты, пустые/неизвестные типы, лимиты мест/записей/истории/строк, NaN/∞/отрицательные времена и координаты, некорректный цвет/иконка, висячий `ReturnPinId`. |
| `NavigationJson.cs` | Внутренние настройки JSON (camelCase, invariant, без `TypeNameHandling`). |

Детерминизм: в `src/Core/Navigation/**` нет системных часов, `System.Random`, `Guid`, `GetHashCode`, `HashCode.Combine`, `Console.WriteLine`, `Godot`
(проверяется тестом `NavigationSources_DoNotUseForbiddenApis`). Случайность не используется; координаты/ключи/JSON — инвариантная культура.
Все перечисления и строки нормализуются; `MapTravelOrder` и `VisitedPlaceLedger` — чистые данные, мир не мутируют.

### 2.1. Маршрут, шаги, отказы

- **Карта (`MapNode/System/Planet/Body/Station`)**: цель разрешается в узел карты (`SystemNodeId` для галактики/системы: `group = galaxy % 12`, `cluster = group / 2`), маршрут считается `MapUxRoutePlanner.Plan` с точками (`WaypointIds`; цель добавляется в конец, если её нет; лимит 8). Каждый участок `UniverseRouteLeg` даёт шаг `Jump` («Прыжок: A → B», прыжков N, дистанция, топливо, ETA); в конце — шаги по типу цели:
  - `Planet/Body`: `Supercruise → Approach → Land` (`X/N`, `F`);
  - `Station`: `Supercruise → Approach → Dock` (`X/N`, `G`);
  - `MapNode/System`: `Scan` («Сканирование и осмотр», `Z`).
- **Локальная планета/тело/станция текущей системы** (`targetNodeId == shipNodeId`): без прыжков, 3 шага `Supercruise/Approach/Land|Dock`, топливо/риск/ETA = 0.
- **Аттрактор/отрицательный индекс**: `ArchitectGate.Evaluate` (лицензия, уровень, очки), `AttractorRouteEstimator` (если узел передан) или детерминированная оценка; шаги `Jump` («Прыжок к Аттрактору −N») + `Scan` («Вход и сканирование аномалий»). Без допуска — `AttractorLocked` с текстом гейта. Неверный/неизвестный индекс — `UnknownTarget`/`InvalidTarget`.
- **Координаты**: расстояние от `ShipPositionLy` до `CoordinatesLy`, `UniverseTravelMath.JumpsFor/FuelFor/EtaFor/RiskFor`; шаги `Jump → Scan`. Слишком много прыжков (`> MaxJumpsPerLeg`) — `TooFar`; топливо выше бака — `NoFuel`; риск выше лимита — `RiskTooHigh`; нулевая дистанция — `SameLocation`.
- **Общие гейты**: `NoTarget` (пустая цель), `Blocked` (`IsLocked`/`LockReason`), `UnknownTarget` (`IsKnown=false`/узел не найден/корабль не определён), `SameLocation` (тот же звёздный узел), `TechLocked` (масштаб выше технологии), `NoFuel` (бак/остаток `CurrentFuel`), `RangeExceeded`, `NoPath`, `TimeExceeded`, `RiskTooHigh`.
- **Креатив**: игнорирует топливо/технологию/дальность/риск/допуск; `NoTarget` и неизвестный/некорректный узел всё ещё отклоняются; совпадение с текущим узлом/системой для `MapNode/System` — `SameLocation`.

### 2.2. Навигационный сеанс и чтение снимка

`NavigationSession.Update(reading)` — чистая функция от `NavigationReading`:
- `AngleDegrees` = угол между `Forward` и `TargetDirection` (если оба заданы), `NeedsTurn = angle > 12°`;
- `RemainingDistanceLy/EtaSeconds/Risk` — сумма шагов с текущего; при активном автопилоте прогресс/остаток масштабируются по `SimTime - IssuedAtGameTime` (без системных часов);
- `CanJump` — активный шаг `Jump/CreativeJump` (или креатив вне системы), не мгновенный, корабль жив;
- `CanSupercruise/CanAutoPilot` — локальная цель, не уничтожен, не в доке;
- `Hint`: `РАЗВЕРНИСЬ К ЦЕЛИ…`, `ЖМИ J — ПРЫЖОК…`, `ЖМИ X — СУПЕРКРУИЗ · ЖМИ N — АВТОПИЛОТ`, `ЖМИ N — АВТОПИЛОТ · F/G…`, `АВТОПИЛОТ ВЕДЁТ К ЦЕЛИ · ЖМИ N — ОТКЛЮЧИТЬ`, для Креатива — `КРЕАТИВ: … sandbox-контракт`;
- `MarkerKind` — `Body/Station/System/Attractor/Coordinates`;
- `AdvanceStep` двигает шаги, `Complete/Cancel/Deny` завершают сеанс; `State=Denied` при невыполнимом плане.

Сохранение: `NavigationSaveState` (schema 1) хранит состояние, индекс шага, интент (id/источник/время/автопилот), цель, план и шаги; `Normalize` прижимает схему/индексы/числа, отбрасывает битые шаги, исправляет активный сеанс с невыполнимым планом, `Restore/TryRestore` восстанавливает сеанс.

---

## 3. Управление

### 3.1. Карта мироздания
| Действие | Клавиатура / мышь | Геймпад / тач |
|---|---|---|
| **ЛЕТЕТЬ СЮДА** (заказ + закрытие карты) | `Enter`, двойной клик по узлу, клик по кнопке в карточке | `X`/`A`, тап по кнопке |
| **КРЕАТИВ: К ЦЕЛИ** | кнопка в карточке (при `V` — креатив) | `A` по кнопке / тап |
| Подготовить маршрут (просмотр) | `T` | `MapSetTarget` |
| Посещённые места (`I`) | `I` / кнопка **I** в верхнем ряду карты | кнопка/тап |
| Метки посещённых мест вкл/выкл | `M` | — |
| Креатив вкл/выкл | `V` | — |
| Точки/закладки/поиск/слои/зум/уровни | без изменений (`R`, `Shift+R`, `C`, `B`, `Shift+B`, `/`, `Tab`, `1–6`, `+/-`, `F`, `Space`, `Q/E`, `Esc`) | без изменений |

Подсказки в футере/справке обновлены: `Enter / X — ЛЕТЕТЬ СЮДА · T — план`, `I — посещённые места · M — метки мест`, `мышь: … 2×клик = лететь`. Двойной клик теперь **летит** к выбранному (фокус — `F`/`R3`). На геймпаде `X` назначен на полёт, закладка осталась на `B` (клавиатура) / слои `Y`.

### 3.2. Панель «Посещённые места» (`VisitedPlacesPanel`)
| Действие | Клавиатура / мышь | Геймпад / тач |
|---|---|---|
| Выбор места | `↑↓` / `W S`, ЛКМ/тап по строке, `Home/End`, `PgUp/PgDn` | D-pad/стик |
| Вернуться (заказ навигации + закрытие) | `Enter` / двойной клик / кнопка **ВЕРНУТЬСЯ** | `A`/`X` (UiConfirm) |
| Пункт назначения «куда вернуться» | `P` / кнопка **ПУНКТ** | `X` (MissionAbandon) |
| Булавка | `B` | `MapSetTarget` |
| Заметка | `N` / кнопка **ЗАМЕТКА** | — |
| Переименовать | `R` / кнопка **ИМЯ** | — |
| Удалить | `Delete` / кнопка **УДАЛИТЬ** | — |
| Поиск | `/` (ввод, `Enter` сохранить, `Esc` отмена, `Backspace` стереть) | — |
| Фильтр / сортировка / группировка | `Tab` (или `Shift+Tab`) / `T` / `G` | `Tab`/`R3` фильтр, `L3`/`Y` группа |
| Закрыть | `Esc` / кнопка/тап | `B`/`Start` |

Фильтры: все → возврат → булавки → есть/осталось → 16 типов мест. Сортировка: последний визит → число визитов → имя → тип.
Группировка: без групп → по типу → по региону. Строки: `★` булавка, `↩` пункт возврата, глиф типа, имя, тип и счётчик визитов.
Карточка: имя цветом метки, тип/регион, визиты/первое/последнее время, статус возврата/булавки, заметка, список «ЧТО ТАМ ЕСТЬ / ОСТАЛОСЬ» (`[+]` активно / `[–]` закрыто), строка плана возврата и причина отказа.

### 3.3. Полёт
- Оверлей навигации (`NavigationMarkerOverlay`): строка курса/шага/ETA/дистанции/риска/угла и подсказка «жми J/X/N», маркер цели (кольцо в кадре или стрелка у края), при завершении — `ЦЕЛЬ ДОСТИГНУТА` на 6 с; без активного курса при наличии пункта возврата — `↩ ВОЗВРАТ: <имя> · Tab → Shift+Tab → I`.
- `J` — «Каскадёр»/прыжок (существующее действие полёта), `X` — суперкруиз, `N` — автонавигация; новых клавиш полёта не добавлено, существующие тесты/снимок не менялись.
- Локальная цель из заказа автоматически получает `SetTargetCommand` и (если можно) `SetAutoNavigateCommand(true)`.
- При посещении системы/станции/планеты/тела (док, посадка, `AutoNav.Arrived`) метка пишется автоматически.

---

## 4. Посещённые места, возврат и авто-метки

- **Автозапись из полёта** (`SystemFlightView.MapNavigation.cs`): смена системы (`ForSystem`), стыковка/прибытие к станции (`ForStation`, записи «Рынок и торговцы», «Терминалы станции»), посадка/док/прибытие к телу (`ForPlanet`), креативный заказ к Аттрактору (`ForAttractorIndex`). Повторные визиты увеличивают счётчик, обновляют первое/последнее время и историю (до 16).
- **Хуки содержимого**: `VisitedPlaceOffer` / `ActiveMission, Trader, Resource, Unfinished, Npc, Shop, Terminal, PointOfInterest`; `RecordVisit(... with { Offers = ... })`, `AddOffer`, `SetOffers`, `CompleteOffer`, `RemoveOffer` — сюда подключаются задания/события/торговцы/ресурсы без изменения ядра.
- **«Куда вернуться»**: `SetReturnPin(id)` / `ReturnPlace` / `ReturnTarget` / `BuildReturnTarget(placeId)`; `NavigationTarget.FromVisitedPlace` поддерживает систему, планету, тело, станцию, Аттрактор и координаты, сохраняя `AnchorKey`.
- **Группировка/поиск**: `VisitedPlaceLedger.Query(new VisitedPlacesQuery { Search, Kind, ReturnOnly, PinnedOnly, WithOffersOnly, GroupBy, Sort, MaxResults })`.
- **Связь с картой**: `SyncBookmark(preferences, placeId, map)` / `SyncReturnBookmark` / `RemoveBookmark` -> `MapUxBookmarks` (тип закладки: шахта/оазис/место силы → `Resource`; руины/POI/Аттрактор/координаты/планета → `Interesting`; остальное → `Note`). На карте посещённые узлы/Аттракторы отмечаются голубой точкой, пункт возврата — розовым кольцом/ромбом; `M` скрывает/показывает метки.
- **Хранение**: `user://visited_places.json` (JSON schema 1, привязан к `WorldSeed`; чужой/битый файл игнорируется и заменяется пустым журналом). Настройки карты (`MapUxPreferences`) и закладки не меняются.
- **Лимиты**: 256 мест (вытесняется самый старый незащищённый визит; булавки и пункт возврата защищены; если защищены все — новая метка отклоняется), 16 записей содержимого, 16 история, заметка 120, имя 64, текст записи 80, счётчик 1 000 000, время ≤ 1e12, строки очищаются от управляющих символов.

---

## 5. JSON и API (кратко)

- `NavigationTarget` — record; `StableKey()`: `nav:node:<id>`, `nav:system:G:S`, `nav:body:G:S:B`, `nav:station:G:S`, `attractor:-N`, `nav:coord:X,Y,Z`.
- `TravelPlanner.Plan(map, MapTravelOrder, options?) -> TravelPlan`.
- `CreativeTravel.BuildPlan(map?, order) -> TravelPlan`, `BuildTransition(order) -> CreativeTravelTransition`, `BuildSandboxCommand(target) -> string`.
- `NavigationIntent.FromOrder(order, plan, source?)`, `new NavigationSession(intent)`, `session.Update(reading, capability?) -> NavigationTelemetry`, `AdvanceStep/Complete/Cancel/Deny`.
- `NavigationSaveState.ToJson/FromJson/TryFromJson/Clamped/Normalize`, `NavigationSession.ToSaveState/Restore/TryRestore`.
- `VisitedPlaceLedger` (методы выше), `VisitedPlacesState.ToJson/FromJson/TryFromJson/Clamped/Normalize`.
- JSON: camelCase, `CultureInfo.InvariantCulture`, `TypeNameHandling.None`, `DateParseHandling.None`, `FloatParseHandling.Double`.
  - `NavigationSaveState`: `schemaVersion`, `state`, `currentStepIndex`, `intentId`, `source`, `issuedAtGameTime`, `autoPilot`, `target{kind,id,name,nodeId,galaxyIndex,systemIndex,bodyIndex,attractorIndex,x,y,z,hasCoordinates,anchorKey,isKnown,isLocked,lockReason}`, `plan{...}`, `steps[...]`.
  - `VisitedPlacesState`: `schemaVersion`, `worldSeed`, `returnPinId`, `places[{id,placeKey,kind,name,systemNodeId,galaxyIndex,systemIndex,bodyIndex,attractorIndex,x,y,z,anchorKey,regionKey,visitCount,firstVisitGameTime,lastVisitGameTime,visitHistory,note,iconKey,colorHex,isPinned,offers[...]}]`.
- Ошибки JSON: пустой/null/битый/будущая схема → `InvalidDataException` (`FromJson`) / `false + error` (`TryFromJson`); нормализация никогда не бросает.

---

## 6. Бесшовный мир (обязательное правило AGENT.md §3.2)

- **Нет новых сцен-разделителей/загрузочных экранов/телепортов-сцен.** `VisitedPlacesPanel` — UI-оверлей поверх полёта (как карта), не игровая сцена; мир остаётся единой сценой.
- **Якоря.** Каждая цель/место имеют стабильный `AnchorKey`; для Аттракторов используется существующий `AttractorSeamless.AnchorStableKey` (`attractor:-N`) и `WorldAnchorId` через `AttractorSeamless.AnchorId`; для систем/узлов/тел/координат — `nav:system`, `nav:node`, `nav:body`, `nav:coord`. Это позволяет будущему стримингу/LOD/сети принимать заказ без переписывания.
- **Креатив/мгновенный переход.** Выполняется в той же сцене: авторитарная симуляция (`GameServer.SetCurrentSystem` / `RoomHost.SetCurrentSystem`) меняет систему, затем `RebuildSystemInPlace` детерминированно пересобирает модель/якоря/меши/освещение/диковинки без `LoadPack`, смены сцены или загрузочного экрана. На клиенте переход применяет хост; клиент получает новый снимок и перестраивает мир на месте; без права смены — понятный отказ.
- **LOD/стриминг.** Ядро навигации не создаёт объектов/мешей и не обходит генераторы; используются уже существующие `UniverseMap`/`MapUxRoutePlanner`/`AttractorRouteEstimator`. Планирование кэшируется по ключу цели/технологии/топлива/точек; `VisitedPlaces` — лёгкие DTO (≤256), сохранение — один JSON.
- **Детерминизм/сеть.** Нет системных часов/`Random`/`Guid`/`GetHashCode`; время визитов/заказа передаётся явно (`SimTime`/`GameTime`). Снимок симуляции/golden не менялись; `NavigationReading` строится из `SimulationSnapshot` только на чтение. В сети локальные команды идут через существующий `SendCommand`/хост-авторитет; новый сетевой протокол не вводился.
- **LowSpec.** Оверлей/панель рисуют процедурно на 640×480 без ассетов; карта/список перерисовываются только при открытии/изменении состояния; тяжёлых аллокаций в горячем цикле нет.

---

## 7. Что не входит / следующие фазы

1. **Реальный обычный (некреативный) межсистемный прыжок по карте (`TravelToNodeCommand`)**: сейчас такой заказ ведёт по шагам/подсказкам и не меняет систему. Креативный межсистемный переход уже выполняется на месте (`RebuildSystemInPlace` + `SetCurrentSystem`).
2. **Sandbox-переходы к Аттракторам/координатам и панель `/tp`**: креативный переход к планете/станции/системе уже работает на месте; Аттрактор/координаты пока показывают контракт `sandbox.teleport` без смены системы (Аттрактор не является звездной системой).
3. **Генерация записей «что там есть/осталось» из заданий/торговцев/ресурсов/событий**: хуки `VisitedPlaceOffer` готовы, нужен коннектор к `MissionState`, рынку, `ALife`/событиям.
4. **Метки планет/станций/POI как отдельных узлов карты**: карта Phase 0 хранит только звёзды/галактики; посещённые планеты/станции сейчас показываются в списке и подсвечивают узел системы.
5. **Сейв-слоты**: `visited_places.json` и `NavigationSaveState` пока отдельные файлы/состояние; перенос в `SaveGame`/слоты — после стабилизации схемы.
6. **Прокачка технологии/топлива из симуляции**: карта по-прежнему использует прогноз `X` (`TravelCapabilityCatalog`), топливо передаётся из снимка.

---

## 8. Риски и ограничения

- **Двойное нажатие/фокус:** двойной клик на карте теперь отправляет заказ (фокус — `F`/`R3`); на геймпаде `X` — полёт, закладка перенесена на `B`/клавиатуру. Подсказки обновлены.
- **Клик по Info-кнопкам:** кнопки «ЛЕТЕТЬ СЮДА»/«КРЕАТИВ: К ЦЕЛИ» рисуются в нижней части правой колонки; при большом числе секций карточки блок «ПОЛЁТ» может быть сокращён, но кнопки и причина отказа всегда видны; вёрстка 640×480 проверена по координатам, оконный визуальный smoke в этом окружении не запускался (Godot-бинарник недоступен).
- **Планировщик:** для выбранного узла/Аттрактора план пересчитывается при смене цели/технологии/топлива/точек и кэшируется; на очень больших масштабах первый расчёт может дать кадровый всплеск (бюджет `MaxExpandedNodes = 512`).
- **Локальные цели:** автопилот включается только в `ClassicElite`; в других режимах заказ ставит цель и показывает подсказки. Для межсистемных целей кнопка не телепортирует и не меняет систему — это осознанный контракт Phase 1.
- **`visited_places.json`:** файл один на профиль и привязан к `WorldSeed`; при смене мира старые метки игнорируются (перезаписываются при первом визите). Битый файл не ломает игру.
- **Автозапись визитов:** станция/тело фиксируются по событиям дока/посадки/`AutoNav.Arrived`; пролёт мимо без прибытия метку не создаёт. Счётчик растёт при повторном прибытии, а не на каждом кадре.
- **Совместимость:** `MapUxHotkeys` расширен новыми действиями (`FlyToTarget`, `VisitedPlaces`, `ToggleVisitedMarkers`), `MapUxHints` обновлены; существующие тесты `MapUx*`/`Attractors*`/`UniverseMap*` проходят.

---

## 9. Проверка

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений / 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj` — **5755 тестов**, все зелёные (включая **76 новых**):
  - `NavigationTravelTests` (23): цели/фабрики/якоря, локальные планы, прыжки/мультипрыжок, отказы (нет цели/топлива/технологии/слишком далеко/блокировка/Аттрактор без допуска), Креатив (далёкая галактика/Аттрактор/локальная цель/контракт), детерминизм/культура, тексты.
  - `NavigationSessionTests` (23): интент/сессия, шаги/завершение/отмена, локальные/удалённые цели, разворот, суперкруиз/автопилот/док, урон, маркеры, прогресс по `SimTime`, JSON round-trip/Креатив/битые/нормализация/детерминизм.
  - `VisitedPlacesTests` (30): визиты/повторы/история/лимиты/вытеснение, события/валидация, записи «есть/осталось», заметки/имя/стиль/удаление, возврат/булавки/цели, закладки карты, поиск/фильтр/сортировка/группировка, JSON/битые/нормализация, якоря Аттракторов, запрещённые API, детерминизм.
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **44 теста**, все зелёные.
- Исправление `zz/map-travel`: `dotnet test tests/UnitTests/UnitTests.csproj` — **5948 тестов**, все зелёные, включая **9 новых** `NavigationContextTests` (креативный режим по планам старта, разрешение локальных целей/узла текущей системы, целевая система, публикация снимка при `GameServer/RoomHost.SetCurrentSystem`); `dotnet build DarkSpace.sln` — 0 предупреждений / 0 ошибок; `tests/IntegrationTests` — 44 зелёных.
- Godot-бинарник в окружении этой ветки не проверялся; UI-вёрстка рассчитана по сетке 640×480 и проверена компиляцией/ревью координат.

---

## 10. Файлы

| Файл | Изменение |
|---|---|
| `src/Core/Navigation/NavigationContextRules.cs` | новый (zz/map-travel): фактический креативный режим, локальные цели/узел текущей системы, целевая система |
| `src/Core/Navigation/NavigationJson.cs` | новый: JSON-настройки |
| `src/Core/Navigation/NavigationTarget.cs` | новый: цели, причины отказа, фабрики, якоря |
| `src/Core/Navigation/NavigationText.cs` | новый: тексты/сводка плана |
| `src/Core/Navigation/TravelPlan.cs` | новый: шаги, заказ, план, `TravelPlanner` |
| `src/Core/Navigation/CreativeTravel.cs` | новый: креативный план/контракт |
| `src/Core/Navigation/NavigationSession.cs` | новый: интент, чтение, телеметрия, сеанс |
| `src/Core/Navigation/NavigationSaveState.cs` | новый: JSON schema 1 сеанса |
| `src/Core/Navigation/VisitedPlace.cs` | новый: типы/место/события/правила |
| `src/Core/Navigation/VisitedPlaceLedger.cs` | новый: журнал/запросы/возврат/закладки |
| `src/Core/Navigation/VisitedPlacesState.cs` | новый: JSON schema 1 журнала |
| `src/Core/MapUx/MapUxHotkeys.cs` | аддитивно: действия `FlyToTarget`, `VisitedPlaces`, `ToggleVisitedMarkers`, подсказки |
| `src/UI/Menus/UniverseMapPanel.cs` | «ЛЕТЕТЬ СЮДА»/«КРЕАТИВ: К ЦЕЛИ», события, `I`/`M`, кнопка мест, ввод/выбор |
| `src/UI/Menus/UniverseMapPanel.Render.cs` | блок «ПОЛЁТ», кнопки, метки посещённых/возврата, справка/подсказки |
| `src/UI/Menus/VisitedPlacesPanel.cs` | новый: панель посещённых мест (640×480) |
| `src/UI/Menus/VisitedPlacesPanel.tscn` | новая: сцена-обёртка панели |
| `src/UI/Gameplay/NavigationMarkerOverlay.cs` | новый: оверлей курса/маркера/подсказок |
| `src/Gameplay/Ship/SystemFlightView.MapNavigation.cs` | partial: приём интента, оверлей, автозапись визитов, сохранение; идемпотентная подписка карты, фактический креатив, локальные цели, креативный переход |
| `src/Gameplay/Ship/SystemFlightView.SystemTravel.cs` | новый (zz/map-travel): креативный переход на месте, `RebuildSystemInPlace`, очистка старых узлов/материалов, пересборка мира |
| `src/Gameplay/Ship/SystemFlightView.cs` | точечные хуки: `SetupNavigationUi`, обновление оверлея/визитов, модальность, возврат; `BuildSpaceEnvironment`/`BuildSystemVisuals`, перестройка клиента при смене системы хостом |
| `src/Core/Network/GameServer.cs`, `src/Core/Network/Net/RoomHost.cs` | `SetCurrentSystem` сразу публикует новый снимок (без лишнего шага симуляции) |
| `tests/UnitTests/NavigationContextTests.cs` | новый (zz/map-travel): 9 регрессионных тестов |
| `tests/UnitTests/NavigationTravelTests.cs` | новый: 23 теста |
| `tests/UnitTests/NavigationSessionTests.cs` | новый: 23 теста |
| `tests/UnitTests/VisitedPlacesTests.cs` | новый: 30 тестов |
| `docs/map-navigation-visited-phase1.md` | этот документ |
