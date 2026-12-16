# Dark Space — карта мироздания и технологии путешествий: Phase 0 (ядро)

**Дата:** 2026-12-16
**Статус:** Phase 0 реализована как автономный детерминированный модуль `src/Core/UniverseMap/**`
(namespace `DarkSpace.Core.UniverseMap`). В `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden,
UI, сеть, `SaveGame` и `GalaxyData` **не интегрирована**; существующие файлы не менялись.
**Основание:** `ROADMAP.md` (раздел «Карта мироздания и межзвёздные путешествия»),
`docs/cosmos-study-generation.md`, `docs/cosmos-study-physics.md`, `AGENT.md`.
**Область изменений:** только новые файлы `src/Core/UniverseMap/*.cs`, `tests/UnitTests/UniverseMap*.cs`,
`tests/UnitTests/UniverseRouteTests.cs`, `docs/universe-map-phase0.md`.

---

## 1. Что реализовано

- **Иерархия масштабов:** Вселенная → Скопления (`Clusters`) → Местные группы (`LocalGroup`) → Галактики →
  Окрестности звёзд (`LocalStars`) → Системы; для 256 существующих галактик карта хранит **производные**
  координаты/имена/сиды, не меняя `GalaxyData` и порядок вызовов RNG легаси-генераторов.
- **Детерминированная генерация:** скопления, группы и привязка галактик — от `(worldSeed, индекс)`;
  окрестности звезды — 12 соседних звёзд от `(worldSeed, galaxyIndex, systemIndex)` через производный сид;
  вложенность окрестностей ограничена 2 уровнями (`MaxNeighborhoodDepth`).
- **Навигационные запросы:** `GetNode` / `GetChildren` / `GetNeighbors` / `GetAncestors` / `GetScope` /
  `GetTravelTargets`, канонические строковые идентификаторы `UniverseNodeId` с разбором и валидацией.
- **LOD/зум/видимость/сектора:** `UniverseMapLod` (выбор уровня по видимому радиусу), `UniverseMapView`
  (уровень + радиус + бюджет узлов), `CollectVisible` (детерминированная выборка видимых узлов вокруг фокуса
  с бюджетом), `GetSectors`/`GetSector`/`UniverseSectorCluster` (кластеризация звёзд галактики по секторам
  для будущей карты и стриминга).
- **Технологии и дальность:** `TravelCapability` (технология, дальность прыжка, топливо, скорость,
  сокращение пути, зарядка, риск, резерв, бюджет времени) + пресеты `TravelCapabilityCatalog`
  (`Starter`, `LightCheat`, `PhysicsHack`); `JumpTech`: `Standard` → `PartialLightCheat`
  («частичный обман скорости света», ×2–3 без снятия предела `c`) → `PhysicsHack` («Взлом физики»,
  снятие предела скорости света и межгалактические маршруты).
- **Маршруты:** `UniverseRoutePlanner.Plan` — детерминированная Дейкстра по иерархии, расчёт стоимости,
  ETA, топлива и риска по участкам (`UniverseRouteLeg`), гейты и отказы с причиной и русским текстом
  (`RouteDenialReason`, `UniverseRoutePlan`); `UniverseRoutePlanner.Reachable` — сводка
  «куда можно, а куда пока нет» по ближайшим целям.
- **JSON:** `TravelCapability.ToJson/FromJson`, `UniverseMapSaveState.ToJson/FromJson/Normalize/Capture` —
  camelCase, инвариантная культура, версия схемы, клампы, отбрасывание некорректных/неизвестных/дублирующихся
  идентификаторов, отчёт нормализации.
- **Тесты:** `tests/UnitTests/UniverseMapHierarchyTests.cs`, `UniverseMapGenerationTests.cs`,
  `UniverseRouteTests.cs`, `UniverseMapPersistenceTests.cs` — 45 тестовых методов (53 тест-кейса с учётом
  `[Theory]`).

### Файлы модуля

| Файл | Основные типы |
|---|---|
| `UniverseMapEnums.cs` | `UniverseMapLevel`, `UniverseNodeKind`, `JumpTech`, `UniverseRouteScope`, `UniverseRouteLegKind`, `RouteDenialReason` |
| `UniverseNodeId.cs` | `UniverseNodeAddress`, `UniverseNodeId` (канонические id, `TryParse`) |
| `UniverseNode.cs` | `UniverseNode` (record: id, родитель, уровень, тип, имя, координаты, радиус, сид, индексы, `StarClass`, `IsDerived`) |
| `UniverseMapConfig.cs` | константы масштабов, радиусов, LOD-порогов, секторов, времени |
| `UniverseCosmology.cs` | `UniverseClusterDescriptor`, `UniverseLocalGroupDescriptor`, `UniverseGalaxyAnchorDescriptor`, `UniverseCosmology` |
| `LocalStarGenerator.cs` | `LocalStar`, `LocalStarGenerator` (соседние звёзды) |
| `UniverseMapLod.cs` | `UniverseMapView`, `UniverseMapLod` |
| `UniverseSector.cs` | `UniverseSector`, `UniverseSectorCluster` |
| `UniverseMap.cs` | `UniverseMap` (фасад: узлы, дети, соседи, предки, масштаб, видимость, сектора, цели) |
| `UniverseTravelMath.cs` | `UniverseTravelMath` (прыжки, топливо, ETA, риск) |
| `TravelCapability.cs` | `TravelCapability`, `TravelCapabilityCatalog` |
| `UniverseRoute.cs` | `UniverseRouteLeg`, `UniverseRoute`, `UniverseRoutePlan` |
| `UniverseRouteRules.cs` | `UniverseRouteRules` (гейты по технологии, тексты отказов) |
| `UniverseRoutePlanner.cs` | `UniverseRoutePlannerOptions`, `UniverseDestinationStatus`, `UniverseRoutePlanner` |
| `UniverseMapSaveState.cs` | `UniverseMapSaveState`, `UniverseMapSaveReport`, `UniverseRouteSaveData`, `UniverseRouteLegSaveData` |
| `UniverseMapJson.cs` | внутренние настройки JSON (camelCase, invariant, без TypeNameHandling) |

---

## 2. Уровни, иерархия и идентификаторы

| Уровень (`UniverseMapLevel`) | Тип узла (`UniverseNodeKind`) | Родитель | Дети | Пример id |
|---|---|---|---|---|
| `Universe` (0) | `Universe` | — | скопления | `u` |
| `Clusters` (1) | `Cluster` | вселенная | местные группы | `u/c0` |
| `LocalGroup` (2) | `LocalGroup` | скопление | галактики | `u/c0/g0` |
| `Galaxy` (3) | `Galaxy` | группа | системы галактики | `u/c0/g0/x0` |
| `LocalStars` (4) | `LocalStars` | звезда | сгенерированные соседи | `u/c0/g0/x0/s3/ls` |
| `System` (5) | `Star` | галактика / окрестности | окрестности (если глубина < 2) | `u/c0/g0/x0/s3`, `…/ls/n2` |

- Порядок значений выбран так, что «крупнее» = меньшее число; LOD показывает узлы с
  `node.Level >= view.Level` (мельче или равно запрошенному уровню).
- Галактика `i` приписана группе `i % GroupCount` (12 групп, 2 группы на скопление, 6 скоплений);
  галактика 0 — домашняя, в центре группы 0.
- Узел звезды хранит: `GalaxyIndex`, `SystemIndex` (для сгенерированных соседей наследуются от хоста),
  `NeighborIndex`, `NeighborDepth`, `IsDerived`, `StarClass`, `Seed`. `IsCatalogStar` = звезда из `GalaxyData`.
- Идентификаторы — ASCII, канонические, строятся `UniverseNodeId` и разбираются `TryParse` без
  `string.GetHashCode`/хеш-таблиц; парсер проверяет грамматику, порядок сегментов, ведущие нули, глубину
  окрестностей и длину, а диапазоны индексов и соответствие «группа ↔ скопление ↔ галактика» проверяет
  `UniverseMap.GetNode` (неизвестный/несогласованный id → `null`, без исключений).
- Узел из другой карты (`EnsureNode`) отвергается `ArgumentException`: `GetChildren/GetNeighbors/GetAncestors/
  GetTravelTargets/GetSectors` не смешивают карты.

### Масштабы (игровая компрессия, `UniverseMapConfig`)

| Константа | Значение | Смысл |
|---|---:|---|
| `GalacticUnitLy` | 5 св. лет | 1 юнит координат `StarSystemData` (2…40) |
| `GalaxyRadiusLy` | 300 св. лет | радиус галактики на карте (с запасом на джиттер позиций) |
| `SystemRadiusLy` | 0.8 св. лет | радиус звезды как узла |
| `LocalStarsRadiusLy` / `LocalStarCount` / `LocalStarMinDistanceLy` | 22 / 12 / 2.5 св. лет | окрестности одной звезды (равномерно по объёму шара) |
| `GroupRadiusLy` | 12 000 св. лет | радиус местной группы |
| `ClusterRadiusLy` / `ClusterSpreadLy` | 180 000 / 2 500 000 св. лет | радиус скопления / разброс центров скоплений |
| `UniverseRadiusLy` | 5 000 000 св. лет | радиус карты вселенной |
| `SectorSizeLy` | 40 св. лет | ячейка кластеризации звёзд галактики |
| `NeighborQueryRadiusLy` | 30 св. лет | радиус каталожных соседей звезды |
| `MaxNeighborhoodDepth` | 2 | максимальная вложенность сгенерированных окрестностей |

> Числа — единая точка тюнинга. Галактика диаметром ≈ 400–600 св. лет — сознательная игровая компрессия
> (в `GalaxyData` всего 40–400 систем), чтобы обычный прыжок покрывал окрестности звезды, «частичный обман» —
> всю галактику, а «взлом физики» — межгалактические расстояния.

### Производные данные и легаси

- Галактики: `GalaxyGenerator.GenerateGalaxy(worldSeed, galaxyIndex)` вызывается **только на чтение**
  (имя, `Seed`, `StarCount`); системы — `StarSystemGenerator.GenerateSystem(galaxy, systemIndex)` на чтение
  (имя, класс, `Seed`, `X/Y/Z`), координаты переводятся в св. годы: `galaxyAnchor + (X,Y,Z) · GalacticUnitLy`.
  Порядок вызовов RNG легаси-генераторов не изменяется, `GalaxyData`/`StarSystemData` не трогаются.
- Соседние звёзды и космология — собственные производные сиды:
  `RootSeed = SeedHelper.Combine(worldSeed, "universe-map")`,
  `cluster i = Combine(RootSeed, "cluster", i)`, `group g = Combine(RootSeed, "group", g)`,
  `galaxy anchor x = Combine(RootSeed, "galaxy-anchor", x)`,
  `BubbleSeed(host) = Combine(host.Seed, "universe-local-stars")`,
  `StarSeed(bubble, k) = Combine(bubble, "local-star", k)`.
  Каждая звезда/группа генерируется своим `DeterministicRandom`, поэтому результат не зависит от количества
  запрошенных соседей и порядка обращений.

---

## 3. LOD, видимость, кластеры

- `UniverseMapLod.SelectLevel(visibleRadiusLy)` (порог «≤» включителен):
  ≤ 1 → `System`; ≤ 80 → `LocalStars`; ≤ 1 500 → `Galaxy`; ≤ 60 000 → `LocalGroup`; ≤ 600 000 → `Clusters`;
  иначе `Universe`. `NaN`/отрицательные прижимаются к 0.001 (`System`), `+∞` — к радиусу вселенной.
- `UniverseMapLod.RadiusForLevel(level)` и `NodeBudgetForLevel(level)`; `UniverseMapView.FromRadius(r, maxNodes)`
  и `UniverseMapView.ForLevel(level, maxNodes)`.
- `UniverseMap.CollectVisible(view, focusId)` — BFS от фокуса (или корня) по родителям и детям; в результат
  попадают узлы с `Level >= view.Level` в пределах `VisibleRadiusLy`, служебные узлы `LocalStars` скрыты;
  порядок — по расстоянию от фокуса, затем по ordinal-id; число раскрытий ограничено (`2·MaxNodes + 16`),
  узлов — `MaxNodes`; неизвестный фокус → пустой список.
- `UniverseMap.GetSectors(galaxy, cellSizeLy)` — группировка звёзд галактики по `UniverseSector`
  (`floor(pos / cell)`), для каждого сектора: количество, центр масс, радиус, отсортированные id;
  порядок секторов — по `(X, Y, Z)`. `GetSector(node, cellSizeLy)` — сектор одного узла.
- `UniverseMap.GetNeighbors(node)` — соседи того же уровня: звезда → каталожные звёзды её галактики в радиусе
  `NeighborQueryRadiusLy`; галактика → галактики её группы; группа → группы её скопления; скопление → другие
  скопления; вселенная → скопления. Всегда отсортированы по расстоянию, затем по id.
- `UniverseMap.GetTravelTargets(node, maxCount)` — ближайшие цели для запроса «куда можно»: соседи, родитель,
  окрестные звёзды, ближайшие системы/галактики.

---

## 4. Технологии путешествий и формулы

### Пресеты (`TravelCapabilityCatalog`)

| Пресет | `JumpTech` | Прыжок, св. лет | Бак | Топливо/св. год | `PathShortening` | `SpeedC` | Зарядка, с | Риск/прыжок | `MaxRisk` |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| `Starter` | `Standard` | 12 | 120 | 1.0 | 1.0 | 1.0 | 30 | 0.004 | 0.35 |
| `LightCheat` | `PartialLightCheat` | 30 | 900 | 0.5 | 2.5 | 1.0 | 25 | 0.005 | 0.35 |
| `PhysicsHack` | `PhysicsHack` | 25 000 000 | 100 000 | 0.002 | 1.0 | 5000 | 120 | 0.02 | 0.50 |

Инвариант `TravelCapability.Normalized()`: пока не изучен `PhysicsHack`, `SpeedC ≤ 1` (предел скорости света
не снимается), `PathShortening ∈ [1; 3]`; у `PhysicsHack` сокращение пути принудительно 1.0, а `SpeedC` может
быть > 1. «Частичный обман скорости света» реализован как сокращение **эффективной длины пути** (×2…3):
локальная скорость остаётся ≤ c, а время маршрута падает в 2–3 раза.

### Формулы участка (`UniverseTravelMath`)

```
jumps = ceil(d / JumpRangeLy)                                  (0 при d ≤ 0)
eff   = d / PathShortening
eta   = jumps · JumpChargeSeconds + eff · GameSecondsPerLightYearAtC / SpeedC
fuel  = d · FuelPerLy
risk  = 1 − (1 − RiskPerJump)^jumps
risk_total = 1 − Π (1 − risk_i)
```

`GameSecondsPerLightYearAtC = 10` игровых секунд на св. год при `c` — межзвёздная компрессия времени
(отдельная от системной κ, т. к. перелёт между звёздами — абстракция карты). Все функции детерминированы,
культура-инвариантны, бросают `ArgumentOutOfRangeException` только на нефизических параметрах
(`JumpRangeLy ≤ 0`, отрицательные `jumps`, `riskPerJump ∉ [0; 1)`).

### Гейты (`UniverseRouteRules`, `UniverseRoutePlanner.Plan`)

Порядок проверок фиксирован:

1. `UnknownNode` — начальный/конечный id не найден или некорректен (в сообщении указано, какой).
2. `SameNode` — id совпадают.
3. `TechLocked` — масштаб маршрута требует более высокой технологии:
   `SameSystem`/`SameGalaxy` → `Standard`; `SameGroup`/`SameCluster`/`SameUniverse` → `PhysicsHack`
   («Взлом физики»). «Частичный обман» ускоряет и удлиняет внутригалактические маршруты, но
   межгалактику не открывает.
4. `NoPath` — путь не найден в пределах `MaxExpandedNodes` (Дейкстра, ничья по ordinal-id).
5. `RangeExceeded` — на участке `jumps > MaxJumpsPerLeg` (по умолчанию 64).
6. `FuelInsufficient` — `fuel > FuelCapacity · (1 − FuelReserveFraction)` (обязательный резерв).
7. `TimeExceeded` — `eta > MaxTravelSeconds` (если бюджет задан).
8. `RiskTooHigh` — `risk_total > MaxRisk`.

Граф маршрута: иерархические рёбра «родитель ↔ узел» (вес — евклидово расстояние в св. годах) и локальные
переходы между каталожными соседями звезды (≤ 30 св. лет). Чтобы не раскрывать все 400 систем каждой
галактики, дети галактик/звёзд/окрестностей добавляются только по иерархическим цепочкам концов `from`/`to`;
«малые» ветви (вселенная → скопления → группы → галактики) раскрываются полностью. Бюджет по умолчанию —
2048 раскрытий, `UniverseRoutePlannerOptions` управляет им и лимитом прыжков на участок.

`UniverseRoutePlan`: `IsFeasible`, `DenialReason`, `Message` (русский текст), `Route` (или `null`),
`Capability` (нормализованные характеристики), `Legs`, `IsDenied`.

`UniverseRoutePlanner.Reachable(map, fromId, capability, maxDestinations, options)` возвращает
`UniverseDestinationStatus` для ближайших целей: достижимость, причина отказа, ETA, топливо, сообщение.

Типичные сценарии (проверены тестами):
- `Starter`: переход к сгенерированному соседу своей звезды — выполним; далёкая система галактики —
  `FuelInsufficient`; другая галактика — `TechLocked`.
- `LightCheat`: маршрут через всю галактику выполним и быстрее обычного (предел `c` сохранён: `SpeedC = 1`).
- `PhysicsHack`: соседняя галактика (`SameGroup`, 4 участка) и другое скопление (`SameUniverse`, ≥ 6 участков,
  через корень вселенной) выполнимы; обратный маршрут имеет ту же дистанцию.

---

## 5. JSON-сохранение

- `TravelCapability.ToJson()/FromJson(json)`: camelCase, инвариантная культура, `schemaVersion = 1`;
  `FromJson` бросает `InvalidDataException` на пустых/повреждённых данных, `null`, неизвестной технологии
  и версии схемы новее поддерживаемой; затем нормализует/прижимает значения.
- `UniverseMapSaveState` (`schemaVersion`, `worldSeed`, `currentNodeId`, `discoveredNodeIds`, `capability`,
  `lastRoute`, `visibleRadiusLy`):
  - `Capture(map, capability, currentNodeId, lastRoute, discoveredNodeIds)`;
  - `ToJson(state)` — сериализует нормализованную копию (без карты: проверка id только синтаксическая);
  - `FromJson(json)` — `InvalidDataException` на пустых/битых данных и схемах новее текущей;
  - `Normalize(map, out report)` — возвращает безопасную копию и `UniverseMapSaveReport`:
    версия схемы прижимается к 1, текущий узел и открытые узлы проверяются (с картой — на существование,
    без карты — по синтаксису), дубликаты удаляются, число открытых узлов ограничено 4096, битые
    характеристики сбрасываются на `Starter`, некорректный `lastRoute` отбрасывается, отрицательные
    числа маршрута прижимаются к 0, риск — к [0; 1], видимый радиус — к [0.001; `UniverseRadiusLy`].
- Культура-инвариантность: десятичные числа в JSON всегда с точкой (`0.5`, `2.5`), даже при `ru-RU`.

---

## 6. Детерминизм и ограничения

- Запрещённые API отсутствуют (проверяется тестом `UniverseMapSources_DoNotUseForbiddenApis`): нет
  `DateTime.Now/UtcNow`, `DateTimeOffset.*`, `System.Random`/`new Random(`/`Random.Shared`, `Guid.NewGuid`,
  `GetHashCode`, `HashCode.Combine`, `Godot`, `Console.WriteLine`.
- Вся генерация — через `DeterministicRandom`/`SeedHelper`; все форматирование — через
  `CultureInfo.InvariantCulture`; сортировки — с ordinal-тай-брейком.
- Все публичные члены задокументированы русским XML-doc; nullable включён; `TreatWarningsAsErrors` не менялся.
- Экземпляры `UniverseMap`/кэши не потокобезопасны (документировано): для параллельной работы — своя карта
  на поток с тем же сидом; результат не зависит от порядка обращений.

---

## 7. Что НЕ входит в Phase 0 (следующие фазы)

- **UI-карта и рендер:** экраны масштабов, зум/вращение/поиск, слои объектов (звёзды, ЧД, пульсары,
  аномалии, поселения), отрисовка узлов/рёбер/секторов; `SystemMapOverlay` не изменялся.
- **Интеграция в симуляцию:** `JumpCommand`/`TravelToSystemCommand`, `WorldSimulation.SetCurrentSystem`,
  `SimulationSnapshot`, `SnapshotDigest`, golden-хэши, сетевые сообщения, `SaveGame` v2, миграции сейвов.
- **Переход на октодерево** (`GalaxyOctree`, `StarKey`) и замена плоского каталога систем — отдельная линия
  из `docs/cosmos-study-generation.md` (P4–P5); текущая карта сознательно остаётся производной над
  существующим каталогом.
- **Полная физика/экономика перелёта:** расход топлива по массе, время в пути в реальном времени, ремонт,
  износ, случайные события в прыжке (риск пока — вероятность на участок), заправка в узлах, ЧД как
  отдельный способ межгалактического перехода (в `BlackHoleTravel` пока не подключено).
- **Серверная авторитетность** и синхронизация открытых узлов/маршрутов между клиентами.

---

## 8. План встраивания (для следующих фаз)

1. **Карта (Presentation):** `UniverseMapView` + `UniverseMapLod` + `CollectVisible` → модель экрана карты
   (640×480 PS1-оверлей); `GetSectors` — для LOD/стриминга звёзд галактики; `Parse/GetNode` — выбор цели.
   UI только читает карту и шлёт команды; никаких мутаций мира из UI.
2. **Прыжки:** команда `TravelToNodeCommand(UniverseNodeId, capability)`; хост валидирует
   `UniverseRoutePlanner.Plan` и списывает топливо/время по `UniverseRoute`; экран показывает
   `Reachable`/`Plan.Message` («куда можно, а куда пока нет» и почему). Сначала — внутрисистемные/локальные
   переходы на `Starter`, затем выдача `PartialLightCheat` (прогресс/исследования), поздний анлок
   `PhysicsHack` (сюжет/исследования).
3. **Снимок/сеть:** добавить в `SimulationSnapshot` текущий узел, технологию и активный маршрут — с
   повышением версии digest и ручным ревью golden (`docs/simulation-replay.md`), не автогенерацией.
4. **Сейв:** `UniverseMapSaveState` в `SaveGame` v2+ (или отдельный файл профиля), миграция и валидация
   через `Normalize`; `WorldSeed` сверять с сейвом.
5. **ЧД и межгалактика:** связать `BlackHoleTravel` с гейтом `PhysicsHack`/особыми переходами; риск
   повышать для межгалактических прыжков и окрестностей ЧД.
6. **Тюнинг:** после плейтеста уточнить `UniverseMapConfig` (масштаб галактики, дальности, стоимость) —
   константы вынесены в один файл, тесты фиксируют соотношения, а не абсолютные числа, где возможно.

---

## 9. Проверка

- `dotnet build DarkSpace.sln -v q` — 0 предупреждений / 0 ошибок.
- `dotnet test tests/UnitTests/UnitTests.csproj` — зелёные: 2369 тестов, включая 53 новых тест-кейса
  `UniverseMap*`/`UniverseRoute*`.
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — зелёные (регрессий нет: существующие файлы
  не изменялись).
- Godot не запускался (Phase 0 — чистое ядро).
