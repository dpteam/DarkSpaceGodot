# Dark Space — архитектура бесшовного мира звёздной системы

**Дата:** 2026-12-16
**Статус:** архитектурный документ (design-only). Код, тесты, `ROADMAP.md`, `README.md`, `MEMORY.md` и существующие документы не изменяются.
**Ветка/база:** `zz/seamless-architecture` от `11788ad`.
**Область:** переход от набора сменяемых сцен и полноэкранных оверлеев к **единому бесшовному миру звёздной системы** в духе No Man's Sky / Elite / SpaceEngine.
**Связанные документы:** [`ROADMAP.md`](../ROADMAP.md) (раздел «Бесшовный мир (Seamless World) — стратегическая цель»), [`docs/landing-plan.md`](landing-plan.md), [`docs/physics-v2-implementation.md`](physics-v2-implementation.md), [`docs/coop-net-fixes.md`](coop-net-fixes.md), [`docs/station-hub-fixes.md`](station-hub-fixes.md), [`docs/ship-interior.md`](ship-interior.md), [`docs/photo-mode.md`](photo-mode.md), [`docs/curiosities-integration.md`](curiosities-integration.md), [`docs/alife-phase2a.md`](alife-phase2a.md), [`docs/combat-phase0.md`](combat-phase0.md), [`docs/inventory-survival-plan.md`](inventory-survival-plan.md), [`docs/stationgen-phase0.md`](stationgen-phase0.md), [`docs/rover-phase0.md`](rover-phase0.md), [`docs/alife-simulation-architecture.md`](alife-simulation-architecture.md), [`docs/references.md`](references.md).

> **Правило документа:** идеи No Man's Sky / Elite / SpaceEngine используются только как ориентир ощущений и архитектуры. Никакие внешние ассеты, текстуры, модели, звуки и строки кода не копируются; всё остаётся процедурным и детерминированным (см. `AGENT.md` §3.1, §4).

---

## 0. TL;DR

1. **Сейчас мир разрезан на четыре независимых представления:** полёт (`SystemFlightView`), доковый хаб (`StationHubView` поверх полёта), интерьер корабля (`ShipInteriorView`), посадочный 2D-оверлей (`LandingOverlay`). Ещё три представления живут вне игры: `MenuCosmosView`, `StarSystemView` и 2D-карта `SystemMapOverlay`. Почти каждый переход — `RemoveChild`/`AddChild`, скрытие 3D, отдельный `WorldEnvironment`, отдельная `Camera3D` и затемняющая «шторка».
2. **Целевая модель — один логический мир и одна постоянная сцена:** `WorldRoot` (`Node3D`) + `SeamlessSystemView` + `WorldRuntime`. Мир хранится в **double-координатах ядра** (AU/км/м), а рендер идёт в **локальном render space** вокруг активного якоря (floating origin). Полосы масштаба (`AU → км → м`) — это не «сцены» и не ветки `if (band == Landing) { скрыть всё }`, а непрерывные системы отсчёта с гистерезисом и кроссфейдом представлений.
3. **Иерархия якорей:** `System → Star → Planet/Moon → Station → Ship → InteriorRoom → Player`. Пристыкованный корабль — якорь-ребёнок док-порта станции; интерьер корабля — часть корабля; интерьер станции — часть станции; поверхность — часть планеты. Прогулка внутри корабля, по станции и по поверхности не меняет сцену и не пересоздаёт мир.
4. **Единственное допустимое «разделение» — межсистемный прыжок:** загрузка новой системы (`WorldEpoch`) под непрозрачным варп-эффектом; внутри системы нет телепортов, «шторок» и подмены сцен.
5. **В ядре появляются три новых чистых модуля:** `DarkSpace.Core.Seamless` (якоря, floating origin, полосы масштаба, реестр объектов, бюджеты, настройки качества мира), `DarkSpace.Core.Atmosphere` (непрерывная атмосфера, нагрев/drag, опасности magma/volcanic и газовых гигантов, ассист посадки), `DarkSpace.Core.Exotic` (чёрные дыры, нейтронные звёзды/пульсары, приливы/радиация/аккреция).
6. **Golden и `SimulationSnapshot` не ломаются:** Phase 0 не трогает снимок; Phase 1A делает бесшовный рендер без изменения digest; изменение физики посадки/атмосферы идёт только через новую версию снимка (`darkspace-snapshot-v9+`) с ручным ревью golden и отдельным флагом/режимом.
7. **Сеть:** хост-авторитет, 20 Гц снапшоты + keyframe при late join/смене эпохи, единый канал присутствия `presence_v2` (якорь + локальная поза) вместо раздельных `hub_presence`/`interior_presence`; floating origin у каждого клиента свой и никогда не передаётся по сети как мировые float-координаты.

---

## 1. Аудит текущих разделений сцен и оверлеев

### 1.1. Карта текущих сцен и переходов

```text
MainMenu.tscn
 ├─ MenuCosmosView (SubViewport 640x480, свой Node3D/WorldEnvironment/Camera3D)
 │    └─ ProceduralPlanetView (планета-герой + вторая планета, синтетические позиции)
 ├─ MainMenu.ChangeSceneWithWarp -> SystemFlightView.tscn (полёт) ИЛИ StationHubView.tscn (предрейсовый хаб)
 └─ WarpOverlay / Ps1Overlay (autoload, CanvasLayer 90/100)

SystemFlightView.tscn (Node3D, один корень на систему)
 ├─ WorldEnvironment "Environment" (space_sky)          ← при хабе/интерьере RemoveChild/AddChild
 ├─ Star, StarCorona, OmniLight, DirectionalLight
 ├─ Planet_i (SphereMesh + MaterialOverride; atmosphere 1.05R)
 ├─ Station (MeshInstance3D + DockedShipModel в полёте)
 ├─ Stardust (MultiMesh), Camera3D (одна на полёт)
 ├─ LandingOverlay (CanvasLayer 0, 2D-шейдеры, чёрная шторка)
 ├─ Hud (CanvasLayer 1: ShipHud, карта, рынок, ПК, путеводитель, пауза, фото...)
 ├─ StationHubView "DockedStationHub" (AddChild по E; свой Environment/Camera/CharacterBody3D)
 ├─ ShipInteriorView (AddChild по K; свой Environment/Camera/CharacterBody3D)
 ├─ ShipInteriorLayer (CanvasLayer 12), PhotoLayer (CanvasLayer 40), DockedHubPauseLayer (30)
 └─ WarpEffects / FlightWarpEffects

StationHubView.tscn (отдельная сцена; Begin() строит ~950 мешей сразу)
 ├─ WorldEnvironment "HubEnvironment" (space_sky, тот же seed, что в полёте)
 ├─ _hubRoot/World/... (зал, канцелярия, храм, буфет, шлюз, кубрик), _actors (NPC, игрок)
 ├─ ProceduralPlanetView за окном + декоративный спутник + отражение планеты в сцене старта
 ├─ _launchRoot/_launchCamera (отдельная сцена старта корабля)
 ├─ CRTs (SubViewport), HubHudOverlay (CanvasLayer 10), UI-контроллер (20)
 └─ DockFade (короткое затемнение при возврате в полёт)

ShipInteriorView (не .tscn, создаётся кодом, лениво)
 ├─ WorldEnvironment "InteriorEnvironment" (space_sky, свой ambient/tonemap)
 ├─ World/... (6 отсеков, коллайдеры, мебель, свет), Actors/PlayerRig + CharacterBody3D
 ├─ ProceduralPlanetView за иллюминатором (синтетическая океаническая планета)
 └─ Camera3D "InteriorCamera" (FOV 62, near 0.05, far 220)

StarSystemView.tscn (отдельная обзорная 3D-карта; в меню заменена SystemMapOverlay)
 ├─ StandardMaterial3D-сферы (радиус x2.5, маркеры), свой Environment/Camera3D
 └─ SystemMapOverlay (2D-карта поверх полёта, свой масштаб/выбор)
```

### 1.2. Таблица разрывов

| # | Где | Файлы/классы | Что происходит сейчас | Разрыв для бесшовного мира | Что зафиксировано в docs / TODO |
|---:|---|---|---|---|---|
| 1 | Запуск игры/меню | `src/UI/Menus/MainMenu.cs` (`ChangeSceneWithWarp`, `RequestSeamlessStart`, `ContinueAsync`), `src/Core/Simulation/Start/RunStartPlan.cs`, `src/Gameplay/Ship/SystemFlightView.Station.cs` (`ApplySeamlessStartDock`, `TryOpenSeamlessStartHub`), `src/UI/Menus/MenuCosmosView.cs` | Меню показывает `MenuCosmosView` в `SubViewport` 640×480; «Новая игра»/одиночное «Продолжить» просят план бесшовного старта и один раз грузят `SystemFlightView.tscn` через `WarpOverlay.ChangeSceneAbsorb`, где смена начинается в доке станции с 3D-хабом поверх того же полёта (`docs/seamless-station-start.md`). | Меню — отдельный мир-витрина; смена сцены осталась только на входе в игру (меню → мир), но не между станцией и космосом. | `docs/menu-cosmos-integration.md`, `docs/seamless-station-start.md`; станция в меню больше не хостится. |
| 2 | Полёт ↔ доковый хаб | `SystemFlightView.cs` (`OpenDockedHub`, `CloseDockedHubCore`, `SetFlightWorldVisible`), `SystemFlightView.Station.cs`, `src/Gameplay/Station/StationHubView.cs` | По `E` в доке создаётся и `AddChild`-ится `StationHubView` из `.tscn`; полётный HUD/3D скрываются, `SetFlightWorldVisible(false)`, `_flightEnvironment` изымается из дерева; хаб строит свой `WorldEnvironment`, `Camera3D`, `CharacterBody3D`, ~950 мешей, CRT-SubViewport'ы; закрытие — `RemoveChild` + `QueueFree` + `DockFade` 0.35 с. | Два независимых мира: полёт в AU/км (floating origin у корабля) и интерьер станции в метрах (origin в зале). Станция в полёте — примитив «Кориолис» + `DockedShipModel`; в хабе — отдельная геометрия с декоративной планетой за окном (`ProceduralPlanetView`, `WindowPlanetPosition`, `WindowPlanetSun`). Нет общего якоря, док-порта, времени и камеры. | `docs/station-hub-fixes.md` §4.2 прямо перечисляет архитектурный остаток: единый `StationWorld` в позиции станции, стриминг комнат, синхронизация доков/игроков, согласование масштабов. TODO в коде нет. |
| 3 | Полёт ↔ интерьер корабля | `src/Gameplay/Ship/SystemFlightView.Interior.cs` (`OpenShipInterior`, `CloseShipInterior`, `ProcessShipInterior`), `src/Gameplay/Ship/ShipInteriorView.cs` | По `K`/`L3` создаётся `ShipInteriorView`; полётный HUD/3D и `_flightEnvironment` скрываются/изымаются; `ShipInteriorView` имеет собственный `WorldEnvironment` (`space_sky`), собственный `Camera3D`, собственного игрока `CharacterBody3D`, синтетическую планету за окном (`worldSeed ^ 0x534849504E5431`, `PlanetType.Oceanic`). Выход — `RemoveChild`, возврат HUD, `StartDockFade`. | Интерьер не является частью корабля в мире: он не привязан к позиции/ориентации корабля, его окно показывает выдуманную планету, внешняя модель корабля (`DockedShipModel`) и интерьер не связаны по масштабу/осям. В полёте симуляция продолжается, но визуально корабль «исчезает». | `docs/ship-interior.md` §7–§8: кооп-синхрон локальный, интерьер один, не связан с `DockedShipModel`/верфью. TODO в коде нет. |
| 4 | Полёт ↔ посадка/поверхность | `src/Gameplay/Landing/LandingOverlay.cs`, `src/Gameplay/Ship/SystemFlightView.cs` (`UpdateScene`, `SelectBand`, `UpdateCamera`, `UpdateCameraClipping`, `HandleLandingKey`), `src/Core/Simulation/WorldSimulation.Landing.cs`, `src/Core/Systems/Planets/LandingProfile.cs` | При `Landing.Phase = Descent/Landed/Takeoff` 3D-мир скрывается (`overlayOpaque`), `FlightRenderBand.Landing` отключает звезду/планеты/станцию/пыль/диковинки; `LandingOverlay` (CanvasLayer 0) рисует полноэкранные 2D-шейдеры `landing_descent.gdshader` и `landing_*_terrain.gdshader`, переходы — чёрной шторкой (`FadeInStart/Switch/End`, `TerrainFadeStart/Switch/End`, `Takeoff*`). Ядро ведёт жёсткий таймлайн: `Descent` 8 с (Approach 2 с → Entry 2 с → Descent 2.5 с → Touchdown 1.5 с), `Takeoff` 4 с; `LandingProfile` константы топлива сейчас `0.75`/`1.25` (в старых docs ещё `1.5`/`2.5` — расхождение документации и кода). | Нет непрерывного снижения: 3D-планета и небо подменяются 2D-картинкой; камера не входит в атмосферу; нет реального горизонта/рельефа/облаков/нагрева как мира; взлёт — обратная шторка. По `LandingPhase` нельзя свободно летать в атмосфере, уйти на второй круг или приземлиться вне автопилота. | `docs/landing-plan.md` §1–§2 (план и MVP-таймлайн), `docs/physics-v2-implementation.md` §5, §8; `docs/photo-mode.md` §4 фиксирует, что в посадке фоторежим недоступен, потому что 3D-сцена скрыта. TODO в коде нет. |
| 5 | Атмосфера планеты | `SystemFlightView.BuildScene` (атмосферный ореол только если `palette.HasWater \|\| palette.Clouds > 0.15`), `assets/shaders/planet_atmosphere.gdshader`, `ProceduralPlanetView.cs` (`AtmosphereScale = 1.035`), `LandingOverlay` палитры | В полёте атмосфера — тонкая аддитивная оболочка 1.05R, в P-полосе скрывается при `distance >= 60R` из-за z-fighting; в посадке — другой набор 2D-шейдеров; в хабе — третий (`station_planet.gdshader` для части типов); в меню — `ProceduralPlanetView` с `Quality` 0/1. | Нет единой оптической модели атмосферы (плотность/давление/высота/состав), один и тот же мир выглядит по-разному в полёте, меню, хабе и на посадке. | `docs/planet-visuals-improvement.md`, `assets/shaders/README.md`; TODO нет. |
| 6 | Шейдеры планет и посадки | `assets/shaders/planet_*.gdshader`, `earthlike_*`, `gas_giant_*`, `ice_planet`, `barren_planet`, `boiling_planet`, `landing_*`, `planet_background`, `station_planet`, `space_sky`, `aurora_sky`, `station_intro_sky` | Дублирующиеся процедурные миры: `planet_surface` (полёт), `planet_background` (меню), `landing_*_terrain` (2D-оверлей), `station_planet` (хаб), `earthlike_ocean`/`gas_giant_storm` и т.д. (полёт и `ProceduralPlanetView`). `station_intro_sky` больше не используется хабом, но остаётся в репозитории. | Один объект (`PlanetData.Seed`) имеет несколько несовпадающих визуальных реализаций; 2D-шейдеры не могут быть частью 3D-сцены с параллаксом, коллизиями и камерой от первого лица. | `assets/shaders/README.md` (устарел относительно фактического набора), `docs/landing-plan.md` §1.2. TODO нет. |
| 7 | 3D-карта и меню | `src/Gameplay/Universe/StarSystemView.cs`, `src/Gameplay/Ship/SystemMapOverlay.cs`, `src/Gameplay/Visuals/ProceduralPlanetView.cs`, `MenuCosmosView.cs` | `StarSystemView` — отдельная сцена: строит систему `StarSystemGenerator.GenerateSystem(galaxy, 0)`, свои `StandardMaterial3D`, масштаб планет x2.5, камера `Near 0.01 / Far 60000`; `SystemMapOverlay` — 2D-карта поверх полёта; `MenuCosmosView` — отдельный SubViewport с собственной камерой/светом. | Три разных способа показать одну систему; ни карта, ни меню не используют единый `WorldRuntime`/anchors/реестр объектов. | `docs/cosmos-study-rendering.md`, `docs/menu-cosmos-integration.md`; TODO нет. |
| 8 | Камера и окружение | `SystemFlightView._camera` (`BuildScene`, `UpdateCamera`, `UpdateCameraClipping`), `StationHubView._camera`/`_launchCamera`, `ShipInteriorView._camera`, `MenuCosmosView._camera`, `StarSystemView._camera` | У каждого представления своя `Camera3D`, свой `WorldEnvironment`, свои `Near/Far`, FOV, тонмаппинг, ambient, `Current = true/false` и ручное переключение. | Нельзя бесшовно перейти из кокпита в прогулку по кораблю/станции/поверхности: камера «прыгает» между сценами, окружение меняется скачком, фоторежим/пауза/UI завязаны на конкретный корень. | `docs/photo-mode.md` §4; `docs/coop-net-fixes.md` §3 (сглаживание камеры при доке — локальный костыль). TODO нет. |
| 9 | HUD и модальные слои | `SystemFlightView.SetupM0Ui`, `ShipHud.cs`, `RunHudOverlay`, `SystemsHud`, `ShipInteriorOverlay` (CanvasLayer 12), `HubHudOverlay` (CanvasLayer 10), `PauseMenuPanel` слои 30/40, `WarpOverlay` 90, `Ps1Overlay` 100 | HUD принадлежит корню полёта; при хабе/интерьере скрывается (`_hudLayer.Visible=false`) и поднимаются чужие CanvasLayer'ы; пауза докового хаба вынесена в отдельный слой 30 (`DockedHubPauseLayer`), потому что HUD скрыт. | UI-слои дублируют состояния мира; при единой сцене нужен один `HudHost` с переключаемыми контекстными виджетами, а не скрытие/показ целых HUD-корней. | `docs/station-hub-fixes.md` §1; `docs/ship-interior.md` §1, §5; TODO нет. |
| 10 | Присутствие кооп-игроков | `SystemFlightView.HubPresence.cs` (`hub_presence`), `StationHubView.Presence.cs`, `StationHubView.World.cs`, `src/Core/Network/Net/NetHubPresence.cs`, `src/Core/Station/HubPresenceRoster.cs`; `ShipInterior` — локальный | В доке `hub_presence` передаёт метры локального пространства хаба (кламп ±50 м), хост-авторитетно; в интерьере корабля и на поверхности присутствия нет; `ShipInteriorView` показывает только локального игрока. | Присутствие привязано к конкретной сцене (хаб), а не к якорю мира. В едином мире нужен один канал `presence_v2` с `anchorId` + локальной позой для корабля/станции/поверхности/интерьера. | `docs/coop-net-fixes.md` §4, `docs/station-hub-fixes.md` §2, `docs/ship-interior.md` §7. TODO нет. |
| 11 | Кооп-доки и корабли | `SystemFlightView.Station.cs` (`BuildFlightDockedShip`, `UpdateFlightDockedShip`), `DockedShipModel.cs`, `StationHubView.Rooms.cs` (`BuildDockedShipView`) | Пристыкованный корабль игрока показывается только при `DockedStation` и только в планетарной полосе, когда видна станция (`UpdateFlightDockedShip(s, stationVisible)`), модель — общая `DockedShipModel`; чужие корабли в доке не видны, док-порт один условный. | Нет реестра доков/кораблей в мире, нет отображения экипажа и чужих кораблей у станции, модель корабля не совпадает с интерьером по масштабу. | `docs/station-hub-fixes.md` §4.1–§4.2. TODO нет. |
| 12 | Сохранение/сеть/смена системы | `src/Core/Simulation/WorldSimulation.cs` (`SetCurrentSystem`, `ApplyJump`, `ApplyDockStation`), `NetworkSnapshotTimeline.cs`, `SystemFlightView.cs` (`OnNetSnapshot`, `_netSynced`) | `SetCurrentSystem` создаёт новый `StarSystemModel`, ставит корабль у станции/в безопасной точке, сбрасывает док/посадку/каскад; `ApplyJump` меняет галактику/систему. В `SystemFlightView` `_model`/сцена строятся один раз при старте; нет обработчика смены `GalaxyIndex/SystemIndex` в рантайме, кроме начальной синхронизации клиента. | Межсистемный прыжок сейчас меняет состояние ядра, но не перестраивает 3D-мир; в едином мире это должно быть единственной явной транзакцией загрузки новой системы (`WorldEpoch`). | `docs/physics-v2-implementation.md` §5; `docs/gameplay-m0-implementation.md`; TODO нет. |
| 13 | Масштабы корабля/станции/интерьера | `scale/physics`: `ScaleModelV2.StationRadiusKm = 2.0`, `StationRadiusAu`; `SystemFlightView.Station.cs` `FlightDockedShipScale = 0.075f`; `DockedShipModel.cs` (длина ~4.5 лок. ед.); `ShipInteriorView` (`ShipFloorCollider` 12.4×17.6 м, камера near 0.05/far 220); `StationHubView` (зал ~12×12 м, весь хаб ~37×24 м) | В полёте станция — 2 км, пристыкованный корабль масштабируется `0.075` в км-полосе (≈337 м), а интерьер корабля — ~18 м; интерьер станции — десятки метров внутри 2-км корпуса, окна показывают декоративную планету на фиксированной позиции. | Три несовместимые шкалы в одном месте. Для единой сцены нужна каноническая таблица размеров и общая локальная геометрия корабля/станции/док-портов. | `docs/ship-interior.md` §3, §8.5; `docs/station-hub-fixes.md` §4.2. TODO нет. |
| 14 | Время симуляции | `WorldSimulation` (`FixedDelta = 1/60`, `ScaleModelV2.SecondsPerGameSecond = 52596`, `SimTime`), `ShipInteriorView`/`StationHubView` (`_PhysicsProcess`, м/с, 60 Гц), `SystemFlightView` (`MaxSimStepsPerFrame = 5`) | Орбитальная симуляция идёт в κ-сжатых игровых секундах (1 год = 600 с; свободное падение у поверхности Земли ≈ 1.3 тика), а ходьба/интерьеры — в реальных метрах и секундах кадров; при прогулке симуляция корабля продолжается. | При бесшовном входе в атмосферу нельзя наивно смешивать AU/с (κ) и м/с (1:1): нужен явный мост часов/систем отсчёта на границе орбита↔локальный полёт. | `docs/physics-v2-implementation.md` §2, §9; `docs/landing-plan.md` §3; `docs/ship-interior.md` §2. TODO нет. |
| 15 | Оптимизация и качество | `PlatformProfile.cs` (`LowSpec` только по env/arm64), `SettingsStore.cs`/`GameSettings.cs` (только `SpinEnabled`, `StarsEnabled`, `Ps1Enabled`, `Fullscreen`, звук, управление), `SystemFlightView` (пыль 420/240, `quality` шейдера только для Oceanic), `LandingOverlay` (`ShaderQuality 0/1`), `StationHubView` (CRT SubViewport'ы), `ProceduralPlanetView` (`Quality 0..2`) | Настройки качества мира отсутствуют: `LowSpec` — булев флаг, а не пресет; у планеты/террейна/объектов нет LOD/стриминга; все планеты/луны/станция строятся сразу; в хабе все ~950 мешей и все CRT активны; нет бюджета генерации/памяти. | Без LOD/стриминга/бюджетов единая сцена с полноценным рельефом и атмосферой не удержит кадр на десктопе и тем более на H700/Mali-G31. | `ROADMAP.md` раздел «Бесшовный мир»; `docs/cosmos-study-rendering.md`; TODO нет. |

### 1.3. Что важно понять из аудита

- **«Единая сцена» ≠ один гигантский `Node3D` с координатами 0.3–40 AU во float32.** Godot хранит `Transform3D`/`Vector3` во float32; на дистанциях AU точность float32 — сотни метров, а `Camera3D` в Compatibility/ANGLE уже ограничен отношением `far/near` (в `FlightScaleBands` стоят `OrbitFarNearRatioMax = 5e5`, `PlanetFarNearRatioMax = 2e5`, иначе light culler сыпет ошибками `create_frustum_points`). Единая сцена достигается **постоянным деревом узлов, якорями и локальным render origin**, а не отказом от floating origin.
- **Текущий floating origin — «корабль в нуле».** `SystemFlightView.UpdateScene` каждый кадр считает `(bodyPos - shipPos) * unitsPerAu` в `double`, затем переводит в `float` (`ToGodot`). Это правильная основа для будущего `RenderOriginController`, но сейчас origin жёстко привязан к кораблю, а полосы O/P/L взаимоисключающие: в L 3D скрывается полностью.
- **Состояние мира живёт не только в `SimulationSnapshot`.** В `WorldSimulation` есть аналитические кеплеровы позиции тел, `SystemModel`, посадка, док, каскад, рынок, миссии; `StationHubView`/`ShipInteriorView`/`Ai`-состояния станции (`LivingStationSnapshot`, NPC, CRT) — вне ядра; `CuriosityRuntime` — статический держатель в presentation; `WorldDirector` Phase 2a — автономный Core-слой, не интегрированный в снимок. Единый `WorldRuntime` должен явно разделить **каноническое состояние мира (Core, double, детерминированное)** и **представление/стриминг (Godot, float, кеши, LOD)**.
- **TODO-маркеры.** На HEAD `11788ad` в `src/**` нет ни одного `TODO:`/`TODO: [TECH]`/`TODO: [ЛОР]` (проверено поиском). Архитектурные долги перечислены в docs (`station-hub-fixes.md` §4.2, `landing-plan.md`, `ship-interior.md` §7–§8). При миграции каждый оставляемый разрыв должен получать `// TODO: [TECH]` с записью в `MEMORY.md` (по `AGENT.md` §2.2), а в этом документе ниже приведены **предлагаемые** TODO-метки для будущих фаз (не добавлять их в код в рамках Phase 0 без отдельного разрешения на правку файлов).

---

## 2. Целевая архитектура единой сцены

### 2.1. Базовые принципы

1. **Один мир — два пространства.**
   - **Симуляционное пространство (authoritative):** `double`-координаты в AU/км/м, без Godot-типов, детерминировано от `worldSeed/galaxyIndex/systemIndex/epoch`.
   - **Рендер-пространство (presentation):** `float32` `Vector3`/`Transform3D` в локальных единицах активной полосы вокруг `RenderOrigin`; пересчитывается каждый кадр/при смене якоря; никогда не хранится как состояние мира.
2. **Одна постоянная сцена.** `SeamlessSystemView.tscn` — корень системы на всё время пребывания в системе. Внутри — `WorldRoot` (`Node3D`), один `WorldEnvironmentController`, один `WorldCameraRig` (одна активная `Camera3D`), один `HudHost`, пулы представлений. Внутренние объекты (`StationAnchorView`, `ShipAnchorView`, `ShipInteriorAnchorView`, `SurfaceSiteView`) не создают собственных `WorldEnvironment`/`Camera3D` и не изымаются из дерева при переходе режима — меняется только активный контроллер/камера/видимость LOD-узлов.
3. **Якорь — адрес в мире.** Любой объект (звезда, планета, луна, станция, док-порт, корабль, отсек, игрок, площадка) имеет стабильный `WorldAnchorId` и родителя. Мировые координаты — композиция локальных поз якорей в `double`; рендер — композиция в локальном `RenderOrigin`.
4. **Полоса масштаба — непрерывная система отсчёта, а не сцена.** `ScaleBand` (`System`, `Planetary`, `Local`) определяет единицы/`Near`/`Far`/LOD-бюджеты и выбор `RenderOrigin`; объекты не обязаны исчезать при смене полосы — они переходят в impostor/маркер/аналитический шейдер.
5. **Единственное разделение — `WorldEpoch` (прыжок в другую систему).** Внутри эпохи нет `ChangeScene`, `RemoveChild` мира, чёрных «шторок» как замены 3D, телепортов док/посадка/интерьер.
6. **Детерминизм ядра и streaming-независимость.** LOD, кеш, потоки, пропуск кадров не влияют на симуляцию и коллизии: высоты/нормали/плотность/опасности считаются чистыми функциями ядра, а не мешами.
7. **Слабое железо — первый класс.** Все новые подсистемы имеют пресеты/бюджеты (`LowSpec`/`H700`, Low, Medium, High), а не только «включено/выключено».

### 2.2. Иерархия якорей

```text
WorldRoot (Node3D, постоянный; локальные единицы = активная полоса)
 └─ Anchors
     └─ SystemAnchor (systemId, epoch)
         ├─ StarAnchor (starId; Star, Corona, Light, ExoticAnchor для BH/NS)
         ├─ PlanetAnchor[i] (planetId; seed, radius, type, atmosphere profile)
         │   ├─ MoonAnchor[j] (план)
         │   ├─ SurfaceAnchor / SurfaceSiteAnchor (siteSeed, lat/lon, terrain LOD, площадка)
         │   │   └─ ShipAnchor (когда корабль на поверхности; local = посадка)
         │   └─ OrbitAnchor / StationAnchor (если станция системы у планеты-хозяина)
         │       ├─ StationInteriorAnchor (decks/rooms в метрах; origin в зале/шлюзе)
         │       │   ├─ RoomAnchor (concourse, mission_office, ...)
         │       │   ├─ NpcAnchor / InteractableAnchor / CrtAnchor
         │       │   └─ DockPortAnchor[p] (порт/шлюз; совпадает с внешним доком)
         │       └─ DockedShipAnchor[p] (корабль в доке; ShipAnchor родитель = DockPortAnchor)
         ├─ FreeShipAnchor[k] (другие корабли/экипаж/трафик)
         └─ CuriosityAnchor / AnomalyAnchor (диковинки, аномалии)

ShipAnchor (сам корабль «Утренняя Звезда» или чужой корабль)
 ├─ HullAnchor (внешняя модель/коллайдер; общий канон осей: нос −Z, верх +Y)
 ├─ CockpitAnchor (глаз пилота, руль, приборная панель; камера кокпита)
 ├─ InteriorAnchor (ShipInteriorAnchorView)
 │   ├─ RoomAnchor (cockpit, corridor, crew_quarters, cargo_hold, engineering, airlock)
 │   │   ├─ InteractableAnchor (pilot_seat, cargo_terminal, engineering_console, bunk, lore_crate)
 │   │   └─ AirlockAnchor (совпадает/стыкуется с DockPortAnchor при доке)
 │   └─ RemoteActorAnchor[p] (члены экипажа/пассажиры)
 └─ PlayerAnchor (в полёте — камера кокпита; в прогулке — CharacterBody3D в InteriorAnchor/станции/поверхности)
```

**Таблица якорей:**

| Якорь | Родитель | Локальные единицы | Владелец состояния | Что рендерит/обслуживает |
|---|---|---|---|---|
| `SystemAnchor` | `WorldRoot` | AU (`double`) | `WorldRuntime` | Ссылка на `WorldEpoch`, небесные тела, звёздный свет/небо |
| `StarAnchor` | `SystemAnchor` | AU/км (полоса) | Core + `Exotic` | Звезда/корона/свет; для BH/NS — `ExoticAnchorView` |
| `PlanetAnchor` | `SystemAnchor` | AU; при сближении — км/м | Core (`StarSystemModel`) | Аналитическая сфера/atmosphere shell → cube-sphere LOD/terrain chunks |
| `MoonAnchor` | `PlanetAnchor` | км/м | Core (целевое расширение) | Луны, орбитальные объекты |
| `StationAnchor` | `PlanetAnchor`/орбита | км/м | Core + `StationState` | Внешний корпус станции, док-порты, огни |
| `StationInteriorAnchor` | `StationAnchor` | метры | `StationInteriorState` | Комнаты/коллайдеры/NPC/CRT; окна — реальные проёмы в корпусе |
| `DockPortAnchor` | `StationAnchor` | метры (локально от центра станции) | `WorldRuntime`/хост | Точка швартовки, шлюз, стыковочный туннель |
| `ShipAnchor` | `DockPortAnchor` / `SurfaceAnchor` / `FreeShipAnchor` | км/м/локально | `WorldSimulation`/хост | Внешняя модель корабля, двигатель, огни, `CockpitAnchor` |
| `InteriorAnchor` | `ShipAnchor` | метры | `ShipInteriorModel`/хост | Отсеки, коллизии, двери, окна наружу |
| `PlayerAnchor` | `InteriorAnchor`/`StationInteriorAnchor`/`SurfaceAnchor` | метры | `PlayerState` (хост/локально) | `CharacterBody3D`, камера от третьего лица, аватар |
| `SurfaceSiteAnchor` | `PlanetAnchor` | км/м | Core (`LandingSiteGenerator`) | Площадка/рельеф/коллайдер, стоянка корабля |

**Правила:**
- Оси: канон корабля — нос `−Z`, верх `+Y`, как в `ShipInteriorView`/`ShipInteriorCatalog` (`docs/ship-interior.md` §3). Внешняя модель `DockedShipModel` сейчас имеет нос вдоль `−X`; при переносе в общий `HullAnchor` это преобразование должно быть **одним** фиксированным `Quaternion`/соглашением, а не локальным поворотом в каждом презентере.
- Позиция якоря в мире — `double`-композиция: `WorldPos(anchor) = WorldPos(parent) + Rotate(parent.WorldRot, anchor.LocalPos)`. Локальные метры для интерьеров/станций/кораблей хранятся в `double` или в мм-целых, чтобы не терять точность при больших родительских координатах.
- При пересадке (`ShipAnchor` под `DockPortAnchor`) сохраняется непрерывность: `LocalPos/LocalRot` вычисляются из предыдущей мировой позы; визуальный/камерный переход — часть мира, а не fade-шторка.

### 2.3. `SeamlessSystemView` и `WorldRuntime`

```text
SeamlessSystemView : Node3D (постоянный корень системы)
 ├─ WorldRoot : Node3D (постоянный; сюда добавляются пулы/якоря)
 │   ├─ AnchorsRoot (иерархия из §2.2)
 │   ├─ EnvironmentRoot/WorldEnvironment (единственный; автопереключение зон)
 │   ├─ CameraRig/Camera3D (единственная активная камера; режимы Cockpit/OnFoot/Photo/Cinematic)
 │   ├─ CelestialPool (Star/Planet/Atmosphere/Exotic view-узлы)
 │   ├─ TerrainPool (SurfaceChunkView; переиспользуемые MeshInstance3D)
 │   ├─ ObjectPool (Station/Ship/Prop/Curiosity/DockedShip views)
 │   └─ RemoteActorsPool (экипаж/чужие игроки/корабли)
 ├─ HudHost : CanvasLayer (один слой; контекстные виджеты: Flight/Interior/Station/Surface/Photo/Pause)
 ├─ TransientLayers : CanvasLayer (Warp 90, Ps1 100 — autoload остаются)
 └─ WorldRuntime (C# объект, не Node; владеет состоянием и подсистемами):
      ├─ WorldEpoch (systemId, galaxy, system, loadRevision, seedRoot)
      ├─ WorldAnchorGraph (якоря, позы, rebase)
      ├─ WorldObjectRegistry (стабильные id, kind, anchor, seed, LOD state)
      ├─ RenderOriginController (выбор origin/полосы, гистерезис)
      ├─ WorldModeMachine (Flight ↔ InteriorWalk ↔ StationWalk ↔ SurfaceWalk ↔ Dock)
      ├─ StreamingDirector (желаемые LOD/чанки/объекты → задачи генерации)
      ├─ WorldQualityRuntime (применение пресетов/настроек)
      ├─ WorldNetworkAdapter (snapshot timeline, presence_v2, keyframe, epoch)
      └─ PresentationBinder (обновление Godot-узлов из Core-состояния; main thread only)
```

**Разделение ответственности:**
- `WorldRuntime` не наследует `Node` и не ссылается на Godot-типы (кроме DTO-моста), чтобы его можно было тестировать headless и переиспользовать в сети/симуляции. Он получает `IGameCommand`/снимки от `GameServer`/`RoomHost`/`RoomClient` (как сейчас `SystemFlightView`), но хранит **мировое** состояние, а не «состояние конкретной сцены».
- `SeamlessSystemView` — тонкий Godot-хост: в `_Process` обновляет `WorldRuntime`, применяет `PresentationBinder`, обновляет камеру/UI/аудио. Никаких `BuildScene`-решений, зависящих от режима «хаб/интерьер/посадка».
- `IWorldModeController` (интерфейс в Core/Seamless): `FlightModeController`, `InteriorWalkController`, `StationWalkController`, `SurfaceWalkController`. Каждый знает, какой ввод/камера/UI активны, но все живут на одном `WorldRoot` и одном `GameServer`/сети.

**Цикл кадра (псевдокод):**

```text
each frame(delta):
  network.Pump(delta)                          // принять снимки/присутствие/события эпохи
  runtime.Step(delta)                          // фикс. шаг симуляции (1/60, ≤5 шагов), обновление WorldAnchorGraph
  focus = runtime.FocusAnchor                   // ShipAnchor / PlayerAnchor / StationAnchor / ...
  origin = RenderOriginController.Select(focus, runtime.CameraPose, quality)
  runtime.RebaseRenderOrigin(origin)            // пересчёт локальных float-трансформов всех видимых узлов
  StreamingDirector.Update(focus, camera, quality, frameBudget)
  PresentationBinder.Sync(runtime.Snapshot, delta) // синхронно, main thread; только визуал
  HudHost.SetContext(runtime.Mode)
  UpdateCameraRig(runtime.CameraPose, runtime.AtmosphereSample, delta)
```

### 2.4. Реестр объектов (`WorldObjectRegistry`)

**Идентификаторы:**
- `WorldAnchorId`: `readonly record struct(AnchorKind Kind, int PrimaryIndex, int SecondaryIndex, ulong StableHash)`; детерминированный `StableHash` от `(worldSeed, epoch, kind, path)` через `SeedHelper.Combine`.
- `WorldObjectId`: `record struct(WorldObjectKind Kind, ulong StableId)`; стабилен между кадрами, клиентами и перезагрузками системы (не зависит от порядка создания).

**`WorldObjectDescriptor`** (чистая запись):
- `Id`, `Kind` (`Star`, `Planet`, `Moon`, `Station`, `DockPort`, `Ship`, `InteriorRoom`, `SurfaceSite`, `Curiosity`, `Anomaly`, `TrafficShip`, `RemotePlayer`, ...);
- `AnchorId`, `ParentAnchorId`;
- `Seed` (производный от `worldSeed`/`Planet.Seed`/`Station.Seed`/`epoch`);
- `Bounds` (радиус в локальных единицах/км), `MaxRenderDistanceKm`, `LodPolicyId`;
- `IsPersistent` (входит в keyframe/состояние) vs `IsTransient` (декоративный трафик, эффекты, LOD-чанки);
- `StateRevision` — для сетевой синхронизации/пересборки представления без полного ребилда.

**Правила:**
- Реестр — единственный источник «что есть в мире»: `PresentationBinder` строит/переиспользует view-узлы по `WorldObjectId`, а не по индексам массивов сцены.
- `SystemBody`/`PlanetData`/`StationData` остаются источником параметров; реестр добавляет производные объекты (луны, док-порты, площадки, диковинки, чужие корабли), не ломая `StarSystemModel`.
- Удаление/выгрузка view-узла — только возврат в пул/выгрузка LOD-чанка; дескриптор остаётся в реестре, пока жива `WorldEpoch`.

### 2.5. Полосы масштаба и непрерывный floating origin

#### 2.5.1. Полосы

| Полоса | Единица рендера | Типичный диапазон от камеры | `RenderOrigin` | Near/Far (ориентир) | Что доминирует |
|---|---|---|---|---|---|
| `System` (O) | 1 ед. = 1 AU | 0.01–100+ AU | `ShipAnchor`/камера или ближайший крупный якорь | `Near` по `clearance`: `clamp(0.05·clear, 1e-4, 0.01)` AU; `Far ≤ min(100 AU, near·5e5)` | Звезда, планеты (аналитические сферы + маркеры/impostors), орбиты, диковинки |
| `Planetary` (P) | 1 ед. = 1 км | 0.05 км – 10⁶ км | `PlanetAnchor`/`StationAnchor`/`ShipAnchor` | `Near = clamp(0.02·clear_km, 0.005, 20)`; `Far = min(max(3e6, 2·r_Hill), 2e8, near·2e5)` | Планета (mesh/шейдер + атмосфера), станция, орбитальные объекты, корабль |
| `Local` (L) | 1 ед. = 1 м (или 1 км с малым near) | 0.01 м – 100 км | `SurfaceSiteAnchor`/`ShipAnchor`/`StationInteriorAnchor`/`PlayerAnchor` | `Near 0.05–0.3 м`, `Far 5–200 км` (по сцене; в помещении — near 0.05, far 220, как `ShipInteriorView`/`StationHubView`) | Рельеф/площадка, атмосферное небо, корабль/интерьер/станция/игрок |

> В `SystemFlightView` сейчас `FlightRenderBand` имеет `Orbit/Planet/Landing` (`FlightScaleBands.cs`). Целевой `ScaleBand` расширяет `Landing` до полноценной `Local` (с подрежимами `Atmosphere`/`Surface`/`Interior`/`Station`) и переносит правила в Core (`DarkSpace.Core.Seamless`), оставляя `FlightScaleBands` как совместимый фасад на время миграции.

#### 2.5.2. Алгоритм выбора полосы и origin (Core, детерминированный)

```text
SelectBand(focusPose, bodyStates, currentBand, hysteresis):
  // 1. Кандидаты по расстоянию до поверхности/станции/якоря
  if focus inside interior/station-room bounds: return Local(Interior/Station)
  d = min over bodies/stations of clearance(focus, body)
  if currentBand == Local and d < exitThreshold(Local, body) * 1.05: keep Local
  if d <= enterThreshold(Local): return Local
  if currentBand == Planetary and d < exitThreshold(Planetary, body) * 1.05: keep Planetary
  if d <= enterThreshold(Planetary): return Planetary
  return System

SelectRenderOrigin(focus, band):
  // Origin — якорь, а не «корабль всегда в нуле»:
  if band == System: origin = focus (ShipAnchor)
  if band == Planetary: origin = PlanetaryFocusAnchor (планета/станция) либо focus при стыковке/полёте у поверхности
  if band == Local: origin = PlayerAnchor/PlayerEye (интерьер/поверхность) либо ShipAnchor (кокпит)
  // Никаких разрывов: при смене origin пересчитываем локальные трансформы; позиция камеры непрерывна.
```

**Ключевые правила для непрерывности:**
- Смена origin — это **смена системы отсчёта**, а не телепорт: мировая `double`-поза камеры сохраняется; `Camera3D.GlobalTransform` пересчитывается относительно нового origin так, что экранная позиция объектов не меняется. Для этого все видимые узлы должны быть детьми `WorldRoot` (или получать `WorldMatrix` через `PresentationBinder`), а не жить в разных `Node3D`-корнях.
- **Гистерезис 5–10%** по расстоянию/высоте, как в `SelectBand` (`FlightScaleBands.BandHysteresis = 1.05`), но с плавным кроссфейдом LOD, а не мгновенным скрытием.
- **Переход «орбита → атмосфера → поверхность»** — один непрерывный проход камеры: планета из аналитической сферы в O превращается в planet LOD-сферу в P, затем в cube-sphere/quadtree чанки в L; атмосферная оболочка в O/P плавно переходит в небесный шейдер/туман в L; небо `space_sky` и `atmosphere_sky` смешиваются по оптической толщине, а не переключаются.
- **Никаких `Visible = false` для всего мира** при смене режима: скрываются только LOD-узлы вне бюджета/дальности; интерьер/станция/корабль остаются в дереве и видны через окна/двери.
- **Точность:** для `System`/`Planetary` координаты относительно origin считаются в `double` до умножения на `unitsPerAu`/`km` и только потом кастятся во `float` (как сейчас в `UpdateScene`: `ToGodot((bodyAu - shipAu) * unitsPerAu)`). В `Local` допускаются метры во float, но мировые `double`-позиции якорей хранятся отдельно. `ToGodot` (маппинг `(X,Z,Y)`) должен быть единым маппером в Core/Gameplay-мосте.

#### 2.5.3. Два времени и мост «орбита ↔ локальный полёт»

Текущая физика V2 использует κ-сжатие (`ScaleModelV2.SecondsPerGameSecond = 52 596`; 1 игровая секунда ≈ 14.6 физ. часа) и `SimTime` в игровых секундах, а ходьба/интерьеры — в реальных метрах/секундах кадров. Для бесшовного мира вводится явная модель **двух часов**:

| Домен | Часы | Единицы/скорости | Где применяется | Кто авторитет |
|---|---|---|---|---|
| `OrbitalDomain` | `SimClock` (игровые секунды, фикс. 1/60) | AU, AU/с, AU/с²; `WorldSimulation` | Орбиты, межпланетный полёт, суперкруиз, каскад, `BodyPosition(t)` | `WorldSimulation` (ядро, golden) |
| `LocalDomain` | `LocalClock` (реальные секунды кадра/фикс. шаг, синхронизируется с `SimClock` для пристыкованных тел) | м, м/с, м/с²; гравитация `g = g₀·PlanetData.Gravity`, где `g₀ = 9.82 м/с²` (эквивалент `ScaleModelV2.StandardGravity`) | Атмосферный полёт, посадка/касание, прогулка внутри корабля/станции/поверхности, ровер | `AtmosphereSolver`/`CharacterBody3D`-контроллер в Core/локальном мире; якорь корабля синхронизируется с орбитой |

**Мост (rebase) на высотной границе (например, `AtmosphereTopKm = 100 км` с гистерезисом):**
1. В `OrbitalDomain` корабль имеет `PositionAu`, `VelocityAuPerSec` (инерциальные или относительно локального фрейма планеты — см. `WorldSimulation.UpdateLocalFrame`).
2. При пересечении верхней границы атмосферы вниз создаётся/активируется `LocalFlightState` в `LocalDomain`: позиция пересчитывается в `(lat, lon, altitudeKm)`/локальные метры относительно `SurfaceSiteAnchor`/центра планеты; скорость пересчитывается в м/с в локальном фрейме планеты; `LocalTime` стартует с текущего `SimTime` как эпоха (для детерминизма фиксируется `EntrySimTime`/`EntryTick`).
3. Внутри `LocalDomain` симуляция использует фиксированный шаг реального времени 1/60 и метры; она **не меняет** орбитальную `PositionAu` планеты/других тел, а `ShipAnchor` планеты-носителя продолжает следовать за орбитой через `WorldAnchorGraph`.
4. При выходе вверх (взлёт/уход на второй круг) выполняется обратный rebase: `PositionAu = PlanetPos(SimTime) + localToAu(localPos)`, `VelocityAuPerSec = PlanetVelocity(SimTime) + localToAuPerSec(localVel)` (с коэффициентом κ, согласованным с `ScaleModelV2`), состояние снова ведёт `WorldSimulation`. Представление в этот момент не прыгает: `RenderOrigin`/камера остаются в локальной позе, меняется только владелец состояния и формула скорости.
5. **Детерминизм:** для golden-сценариев `LocalDomain` не должен влиять на орбитальный тик, пока не включён новый режим/версия снимка. В кооперативе хост авторитетно решает момент handover и рассылает `AnchorTransfer` (anchorId, new local pose, local velocity, tick) в keyframe/событии.

> Альтернатива «один общий κ-клок на всё» отвергается: при κ свободное падение у поверхности Земли занимает ~1.3 тика (`LandingProfile` комментарий), а ходьба/интерьер/ровер в метрах требуют реального времени; поэтому мост часов — обязательная часть архитектуры, а не деталь реализации.

### 2.6. Единая камера, окружение, HUD

**`WorldCameraRig`:**
- одна `Camera3D` как дочерняя `WorldRoot/CameraRig`; позиция/ориентация камеры — из `CameraPose` (`AnchorId`, локальная поза, `Mode`: `Cockpit`, `OnFootThirdPerson`, `OnFootFirstPerson`, `Photo`, `Cinematic`, `Docking`).
- В кокпите `CameraPose` привязан к `ShipAnchor/CockpitAnchor` (глаз пилота 2 м, как в `docs/landing-plan.md`); при `K`/`L3` камера **плавно переезжает** (интерполяция локальной позы и FOV 0.25–0.4 с) к `ShipAnchor/InteriorAnchor/PlayerAnchor` (третье лицо, FOV 62, дистанция 3.1 м — параметры `ShipInteriorView`). Никакого скрытия 3D/смены `WorldEnvironment`.
- В доке камера остаётся в мире; при входе в хаб игрок просто идёт от шлюза корабля по `DockPortAnchor` в `StationInteriorAnchor`; никакого `DockCameraBackoffKm = 12 км` и `_dockCameraBlend`, кроме опционального кинематографичного отъезда при стыковке в полёте (камера всё равно остаётся в `WorldRoot`).
- `Near/Far` считаются `ScaleBandRules` по зазору до ближайшей поверхности/стен; в интерьере/станции действуют локальные значения (0.05/220–300). FOV-kick/тряска/фоторежим — модификаторы `CameraPose`, а не отдельные камеры.
- Фоторежим (`docs/photo-mode.md`) получает `PhotoCameraController` поверх `WorldCameraRig`: работает в полёте, интерьере, доке и на поверхности; внешний вид корабля — реальный `HullAnchor`-меш, а не отдельный `PhotoShipHolder` с масштабом от `near`.

**`WorldEnvironmentController`:**
- один `WorldEnvironment` в `WorldRoot`; параметры (sky, ambient, fog, tonemap, glow) вычисляются из `EnvironmentZone` (`Space`, `Atmosphere(planet, altitude, density)`, `StationInterior`, `ShipInterior`, `DarkExotic`) и плавно смешиваются.
- В открытом космосе — `space_sky.gdshader` (seed мира/галактики); в атмосфере — `atmosphere_sky` (Rayleigh/Mie/оптика по `AtmosphereProfile`, день/ночь/терминатор/звёзды сквозь оптическую толщу); в помещении — локальный ambient/туман зоны, но за окнами остаётся настоящий мир (никаких синтетических `ProceduralPlanetView` за окнами хаба/интерьера).
- Локальный свет помещений (`OmniLight3D` отсеков/хаба) включается по близости/видимости комнаты; вне помещений выключен/не влияет (cull mask/layers), чтобы не светить космос.
- Постобработка `Ps1Overlay`/`PhotoFilter` остаётся на CanvasLayer 100/40; `WarpOverlay` — только для входа/выхода/прыжка/старта, не для посадки/дока/интерьера.

**`HudHost`:**
- один `CanvasLayer` (или фиксированный набор слоёв: HUD-контекст, модальные панели, пауза, фото), контекстные виджеты: `FlightHud`, `InteriorHud`, `StationHud`, `SurfaceHud`, `PhotoHud`, `PauseMenu`. `ShipHud`, `RunHudOverlay`, `SystemsHud`, `HubHudOverlay`, `ShipInteriorOverlay` переиспользуются как виджеты, но не скрывают друг друга вместе с 3D-миром.
- Единый `InputContext`-роутер (`Controls`): `Flight`, `ShipInterior`, `StationRoam`, `SurfaceRoam`, `PhotoMode`, `Pause`; переключение по `WorldMode` без «залипания» (release-gate уже есть в `Controls`).

### 2.7. Станция, корабли и интерьеры как части мира

**`StationAnchorView` (эволюция `StationHubView`):**
- Разделить `StationHubView` на три части (без изменения внешнего вида):
  1. `StationGeometryBuilder` (чистая процедурная геометрия комнат/мебели/табличек из `StationHubView.Rooms.cs`/`World.cs`);
  2. `StationInteriorAnchorView : Node3D` (монтируется под `StationAnchor/StationInteriorAnchor`, хранит комнаты в метрах, коллизии, интерактивные точки, NPC, CRT, игрока);
  3. `StationPresence/UI` (`StationHubController`, `HubHudOverlay`, панели) — остаётся UI-слоем, но работает через `WorldRuntime`, а не через собственный корень сцены.
- Убрать из `StationHubView` собственные `WorldEnvironment`, `Camera3D`, `_launchRoot/_launchCamera` и `Visible=false/RemoveChild` из полёта. Оставить fallback-путь `StationHubView` (deprecated) до завершения миграции.
- **Док-порты:** `StationAnchor` имеет массив `DockPortAnchor` (позиция/ориентация в метрах локально от центра станции; для «Кориолиса» — на ободе/стойке дока `r ≈ 2 км`), общие с внешней моделью станции и с `DockedShipModel`. Док-точка корабля в Core (`_dockOffset = outward * StationDockRadius`) должна маппиться на конкретный порт (сейчас порт условный — см. `docs/station-hub-fixes.md` §4.2).
- **Окна:** только реальные проёмы в корпусе/обшивке; за ними — настоящие звезда/планета/станция из `WorldRoot` (тот же `RenderOrigin`); «панорамное окно зала» больше не рисует `ProceduralPlanetView` на `WindowPlanetPosition`. Для станции, где интерьер не помещается в габариты внешней модели, вводится каноническая геометрия станции (деки/кольцо) и проверка пересечений; в Phase 1 допускается разместить `StationInteriorAnchor` в ободе и сделать окно/шлюз в реальной оболочке.
- **Стриминг станции:** все ~950 мешей больше не строятся сразу; комнаты/коридоры собираются по видимости/близости (room graph), CRT-SubViewport обновляются только для видимых комнат, вне видимости — `Disabled`/упрощённый режим (аналогично `SetPaused` в `MenuCosmosView`). `docs/station-hub-fixes.md` §4.2 уже сформулировал это как Phase 2-остаток.

**`ShipAnchorView` / `ShipInteriorAnchorView` (эволюция `ShipInteriorView`):**
- `ShipInteriorAnchorView` — постоянный ребёнок `ShipAnchor/InteriorAnchor`; `ShipInteriorView.Build` разделяется на `ShipInteriorGeometryBuilder` (процедурные отсеки/коллизии/свет по метрам, как сейчас) и `ShipInteriorAnchorView` (без собственных `WorldEnvironment`, `Camera3D`, `_planetView`; игрок — локальный `CharacterBody3D` под `ShipAnchor/InteriorAnchor/Actors`).
- **Окно кокпита:** за иллюминатором — реальный мир через `Camera3D`/геометрический проём; в полёте видны настоящие звёзды/планеты/станция, в доке — станция/порт, на поверхности — рельеф/небо. Синтетическая `PlanetType.Oceanic` с `worldSeed ^ 0x534849504E5431` удаляется из нового пути.
- **Масштаб:** ввести единый канон размеров (`ShipDimensions` в Core/Seamless): длина корпуса «Утренней Звезды» ≈ 18–22 м (интерьер `z ∈ [-9; 7]`, ширина ~11 м, высота 2.6 м); внешняя модель `DockedShipModel` должна быть отмасштабирована в **метрах** к этому канону, а не `FlightDockedShipScale = 0.075` в км-полосе (сейчас это ≈337 м — расхождение ~18×, см. §1.2 п.13). Станция — 2 км радиус; корабль 20 м у порта читается как мелкая деталь, поэтому для читаемости в полёте допустим LOD-«маркер/увеличенный силуэт» только на дальних планах, но стыковка/интерьер/док-порт должны совпадать в метрах.
- **Пилот ↔ прогулка:** `CameraPose` переключается `CockpitAnchor ↔ PlayerAnchor` плавным переходом; `ShipInteriorAnchorView` остаётся в дереве (не `RemoveChild` при выходе в кокпит), меняется только активный контроллер игрока/камеры и видимость LOD (например, внутренние стены можно не рисовать извне/для производительности, но окно и корпус остаются).
- **Шлюз:** в доке `AirlockAnchor` корабля совпадает с `DockPortAnchor` станции; по `E` открывается шлюз/переход (событие/анимация двери в мире), игрок переходит из `ShipInteriorAnchor` в `StationInteriorAnchor` без пересоздания сцены и без `OpenDockedHub`. В полёте шлюз заперт (сообщение и звук отказа — как сейчас).

**Пристыкованные корабли и экипаж:**
- `WorldRuntime`/хост ведёт `DockedShipsRegistry`: `stationAnchorId → [dockPortId → shipAnchorId, ownerPlayerId, shipId]`. Локальный корабль игрока при `DockedStation` прикрепляется к выбранному порту; чужие корабли — `DockedShipAnchor` с внешней моделью (пока `DockedShipModel`, затем `Shipyard`-модель по сиду). В полёте и в доке они видны в одном мире; `BuildFlightDockedShip`/`UpdateFlightDockedShip` заменяются на `DockedShipPresenter`, работающий от реестра.
- **Экипаж:** единый `RemoteActorsPool` рисует аватаров по `presence_v2` в том же `WorldRoot`: в интерьере корабля, на станции, на поверхности и (при желании) за штурвалом/в кокпите. Видимость зависит от `anchorId` и режима локального игрока: находишься в том же отсеке/комнате — видишь; в космосе — корабль-реплика.

**Поверхность и прогулка:**
- `SurfaceSiteAnchor` — ребёнок `PlanetAnchor` в точке `LandingSite.Direction`; локальные метры от площадки. Рельеф — `SurfaceChunkView` (квадратные/гексагональные heightfield-патчи вокруг игрока/корабля, высоты из `PlanetTerrain.Elevation01`/`HeightAu`), коллизия — аналитическая/heightfield-сетка вокруг игрока (не trimesh всего LOD-меша), чтобы не зависеть от LOD и потоков.
- Посадка: корабль/камера непрерывно опускаются в `LocalDomain`; при касании `ShipAnchor` становится ребёнком `SurfaceSiteAnchor`; по `E` игрок выходит из кокпита в `PlayerAnchor` (CharacterBody3D) на поверхности (в Phase 1 можно оставить «только кокпит», но камера/мир уже бесшовные; выход на ноги — Phase 1C/2 по `P0.7`).
- Взлёт: игрок возвращается в кокпит, корабль отрывается, поднимается через атмосферу; на верхней границе — rebase в `OrbitalDomain`, `ShipAnchor` снова свободен. Второй круг/уход на орбиту — просто прекращение снижения/тяга вверх, без смены состояния-«рельса».
- Гравитация на ногах: `g = ScaleModelV2.PhysicalMetersPerSecondSquared(ScaleModelV2.StandardGravity * planet.Gravity)` (для `planet.Gravity = 1` это ~9.82 м/с²; `ShipInteriorView`/`StationHubView` используют 9.8 как локальную константу — заменить на общий `SurfaceGravityMetersPerSecondSquared`).

### 2.8. Детерминизм и генерация в рантайме от сида

- **Корневые сиды:** `WorldSeed` → `GalaxyGenerator.GenerateGalaxy` → `StarSystemModel.Create(galaxy, systemIndex)` (планеты/орбиты/станция/рынок); производные потоки — только через `SeedHelper.Combine(root, tag, ...)` с фиксированными строковыми тегами (как уже делают `"orbit-arch-v2"`, `"station-v2"`, `"landing-site"`, `"combat-step"`, A-Life домены). Никаких `System.Random`, `DateTime.Now`, `Guid.NewGuid`, `string.GetHashCode`, `GetHashCode()` в Core.
- **Детерминированная генерация деталей:** `AtmosphereProfile` от `PlanetData.Seed`/`PlanetType`; `ExoticParams` от SpectralClass/seed; `Moon`/астероиды/пояса — новые производные объекты в `WorldObjectRegistry` (не ломая существующий `StarSystemModel`/golden); рельеф — `PlanetTerrain` (расширение октав/детализации должно быть версионируемо и не менять базовые `Elevation01` для существующих сайтов/тестов).
- **LOD не влияет на геймплей:** высота касания, площадка, коллизии, опасность, сканирование, дистанции — из Core-функций; визуальный меш/шейдер — только представление. Любой визуальный кеш инвалидируется по `(worldSeed, systemIndex, epoch, objectId, lod)`.
- **Порядок обхода:** все коллекции, влияющие на симуляцию/снимки/сеть, обходятся по стабильному id/индексу (как в A-Life Phase 2a, `docs/alife-phase2a.md` §3); streaming-очереди могут быть неупорядоченными, но коммит результатов — по приоритету/`WorldObjectId`.

### 2.9. Сеть и кооператив

**Инварианты:**
1. **Хост-авторитет.** `RoomHost`/`GameServer` владеет `WorldSimulation`, состоянием якорей, доков, кораблей, эпохой, игроками, интерактивными объектами станции/интерьера/поверхности. Клиенты шлют интенты (`IGameCommand`/presence/взаимодействия), не мутируют мир напрямую.
2. **Существующая база сохраняется:** 20 Гц снапшоты, `NetworkSnapshotTimeline` (сглаживание часов, монотонное время рендера, распознавание телепорта), `RoomHost`/`RoomClient`, `RolePolicy`, `NetSession` события, `hub_presence` как временно совместимый канал. `SimulationSnapshot` v8 не ломается: новые сетевые структуры идут либо отдельными сообщениями (предпочтительно на первом этапе), либо аддитивными полями только с новой версией digest и ручным ревью golden.
3. **Floating origin в коопе — у каждого клиента свой.** По сети никогда не передаются «сырые» мировые `float`-координаты `WorldRoot`: передаются `anchorId` + локальная поза в метрах/км (fixed-point/float) либо относительные AU `double` для орбитальных тел, вместе с `epoch`/`tick`. Клиент применяет их к своему `WorldAnchorGraph` и сам выбирает `RenderOrigin` от своего фокуса; интерполяция — по якорю, а не по мировому float.
4. **Keyframe + дельта.** Для late join/reconnect/смены эпохи хост отправляет `WorldKeyframe` (полное состояние на тик: `WorldEpoch` = `(worldSeed, galaxyIndex, systemIndex, loadRevision)`, `SimTime`, `Tick`, позы всех ship/station/dock/player anchors, доки/корабли, фазы посадки/атмосферы, интерактивные состояния, журналы/открытия в рамках разрешённого объёма). Далее — обычные 20 Гц снапшоты/дельты; клиент после keyframe ребазирует `NetworkSnapshotTimeline` (как `IsTeleport` при смене эпохи).
5. **Единый канал присутствия `presence_v2`:**
   ```text
   actor_presence_v2:
     playerId, slot, name, epoch, anchorId, mode (ShipPilot/Interior/StationPort/Surface/...),
     localX/Y/Z (double/float в локальных единицах якоря), yaw, pitch?, anim/emote, roomId?, left
   ```
   Хост валидирует конечность, клампит по bounds якоря (для интерьера/станции — комнаты/бокс, для поверхности — радиус вокруг площадки), троттлит 10–15 Гц, подставляет `playerId/slot/name`. Старый `hub_presence` остаётся для совместимости с текущими хостами/клиентами (как в `docs/coop-net-fixes.md` §4): новый клиент со старым хостом деградирует до `hub_presence` в доке и локального интерьера; новый хост рассылает оба/`presence_v2` по возможности. После стабилизации `hub_presence`/будущий `interior_presence` помечаются deprecated в `docs/ship-interior.md` §7.
6. **Синхронизация доков/кораблей/экипажа:** `DockedShipsRegistry` — хост-авторитетный, реплицируется в keyframe/дельте; клиент видит свой корабль в доке по своему `ShipAnchor`, чужие — по репликам; общий интерьер корабля (`ShipAnchor/InteriorAnchor`) доступен членам экипажа через `presence_v2` (anchorId = ship interior). Двери/шлюзы/лифты — хост-события (`doorStateChanged`, `airlockTransitionRequest/Result`), локальная анимация после подтверждения.
7. **Межсистемный прыжок в коопе:** хост инициирует `SystemTransition` (`fromEpoch`, `toEpoch`, `worldSeed/galaxy/system`, `transitionId`); все клиенты поднимают `WarpOverlay`/портальный переход (единственный допустимый сценовый переход), получают `WorldKeyframe` новой системы, пересобирают `WorldRuntime`/пулы (старый `WorldEpoch` выгружается), клиент не принимает дельты старой эпохи. Игроки на станции/в интерьере/на поверхности при прыжке: только пассажиры корабля (или отдельное правило телепорта/эвакуации — продуктовое решение; архитектурно — `AnchorTransfer`/`EpochArrival` в keyframe).

### 2.10. Переход между системами (единственное допустимое разделение)

```text
[в системе A: SeamlessSystemView, WorldRoot, epoch A]
  JumpCommand / CascadeJump / меню (межсистемный)
        │
        ▼
  WorldRuntime.RequestSystemTransition(targetGalaxy, targetSystem)
        │  (в сети — только хост; клиенты получают SystemTransition)
        ▼
  WarpOverlay.BeginAbsorb(портал/варп; не «шторка» посадки)
        │  соло: WorldSimulation.SetCurrentSystem(...) / ApplyJump → новый StarSystemModel
        │  сеть: RoomHost.SetCurrentSystem(...) → WorldKeyframe(epoch B)
        ▼
  UnloadEpoch(A): вернуть view-узлы в пулы, очистить кеши/задачи генерации (CancellationToken)
  CreateEpoch(B): WorldAnchorGraph(seed B), Registry, объекты крупного плана синхронно/бюджетно
        │  (время загрузки прикрыто непрозрачным порталом/варп-эффектом)
        ▼
  WarpOverlay.Release → камера/корабль в точке прибытия системы B (станция/безопасная точка)
[в системе B: тот же SeamlessSystemView, новый WorldRuntime/epoch B, никакой смены GameScene]
```

- **Что сохраняется между эпохами:** `worldSeed`, профиль/сейв, корабль (топливо/трюм/повреждения), репутация, скиллы/инвентарь, `CuriosityDiscoveryLog` (по миру), настройки качества; **сбрасывается/пересоздаётся:** `WorldAnchorGraph`, `WorldObjectRegistry`, LOD-кеши, `CuriositySession` системы (как сейчас `CuriosityRuntime.LoadSystem`), локальные NPC/комнаты/поверхность, `NetworkSnapshotTimeline` эпоха.
- **Клиенты:** тот же `SeamlessSystemView` остаётся в дереве; `WorldRuntime.ReplaceEpoch(keyframe)` пересобирает anchors/registry; `_model` (StarSystemModel) и все презентеры обновляются из `WorldEpoch` — это закрывает разрыв §1.2 п.12 (сейчас `SystemFlightView` не пересобирает `_model` при смене системы).
- **Загрузка не должна фризить main thread:** генерация орбит/планет/станции для системы мала (как `StarSystemModel.Create`), но построение мешей/шейдеров/пулов идёт с бюджетом; на время загрузки держится `WarpOverlay`/портал; LowSpec получает упрощённую сцену прибытия.

---

## 3. LOD, стриминг, генерация и оптимизация

### 3.1. Бюджеты и SLO (целевые, подлежат профилированию)

| Параметр | Desktop (Medium/High) | LowSpec / H700 (Mali-G31, ARM64, Compatibility) | Примечание |
|---|---:|---:|---|
| Целевой FPS | 60 (p95 кадра ≤ 16.7 мс) | 30 (p95 ≤ 33.3 мс), допустимо 25 в атмосфере | `project.godot` 640×480, Compatibility/ANGLE |
| Бюджет main thread на streaming | ≤ 1.5 мс/кадр | ≤ 0.8 мс/кадр | создание `ArrayMesh`/добавление в дерево — только main thread |
| Бюджет фоновой генерации | 4–6 мс/кадр суммарно (2–4 воркера) | 1.5–2 мс/кадр (1–2 воркера) | `Task.Run`/пул, без Godot API в воркерах |
| Максимум коммитов mesh/кадр | 2 | 1 | остальное — в очередь на следующие кадры |
| Бюджет памяти мира | 1.5–2.5 ГБ (процесс) | 400–700 МБ (цель; жёсткий ориентир ≤ 700 МБ) | кеши LRU + пулы, лимиты по качеству |
| Кеш чанков/мешей | 256–512 МБ / N чанков | 48–96 МБ / ≤ 64 чанка | лимиты в `WorldQualitySettings` |
| Видимые объекты (кроме чанков) | ≤ 256 | ≤ 64 | звёзды/планеты/маркеры/корабли/диковинки |
| Draw calls / треугольники в кадре | ≤ 1500 / ≤ 600k | ≤ 500 / ≤ 120k | ориентир для PS1-стиля; уточняется профилировщиком |
| Время отклика на сближение с планетой | ≤ 1–2 с до читаемого LOD | ≤ 2–4 с | «скорость генерации» регулируется настройкой |
| GC-аллокации в кадре (горячий путь) | ≤ 16 КБ/кадр | ≤ 8 КБ/кадр | переиспользовать буферы/списки, без LINQ в горячем пути |

> Бюджеты — стартовые цели из `ROADMAP.md` (SpaceEngine-подход: детерминированные бюджеты генерации/обновления) и требований LowSpec; после появления прототипа их нужно уточнить замером (`docs/seamless-world-architecture.md` → Phase 0/2 отчёты).

### 3.2. LOD по типам объектов

| Объект | Дальний LOD (орбита/система) | Средний LOD | Ближний LOD | Примечания |
|---|---|---|---|---|
| Звезда | Аналитическая сфера + шейдер `star_surface` + корона-билборд (`star_corona`); для BH/NS — `ExoticPresenter` | Та же сфера + корона; без теней | Локальный шейдер/лимб; для NS — лучи/магнитосфера | `star_surface`, `star_corona`, `star_plasma`, `star_chromosphere`, `black_hole` уже есть в `assets/shaders` |
| Планета (орбита) | Единичная сфера `SphereMesh` + `ShaderMaterial` по типу (как `CreatePlanetMaterial`/`ProceduralPlanetView`), атмосферный ореол только по оптической толщине | Сфера + атмосферная оболочка + кольца/облака (если есть) | Cube-sphere/quadtree чанки рельефа + атмосферный скай + облака | Один и тот же `PlanetData.Seed`; шейдер `quality` берётся из `WorldQualitySettings` |
| Рельеф/поверхность | Не рендерится (только аналитическая сфера/импостор планеты) | Кубические грани/крупные чанки низкого LOD (ridge/макроформа) | Quadtree-чанки вокруг камеры/корабля с высотами из `PlanetTerrain`; LOD 0–max по `LandLod`; skirts против щелей | Высоты/нормали — ядро; коллизия — аналитическая heightfield-сетка у игрока/корабля |
| Атмосфера | Тонкая оболочка/аналитический rim в шейдере планеты | Оболочка + Rayleigh/Mie-приближение, терминатор | Небесный шейдер от первого лица + туман/облака/нагрев; плавное затухание звёзд по оптической толщине | Единая `AtmosphereModel` для всех LOD; `low_spec`/`AtmosphereQuality` управляет числом октав/шагов |
| Станция | Маркер/билборд постоянного углового размера в O-полосе (как HUD-маркеры) | Упрощённая внешняя модель (`Hull` + `Ring` + док-порты, без мелких огней) | Полная внешняя модель + `StationInteriorAnchorView` (только видимые комнаты) | Внешняя модель и интерьер используют общие `DockPortAnchor`/габариты |
| Корабль (свой/чужой) | Маркер/силуэт по HUD-логике; в фото — `PhotoCamera` | Упрощённый меш/билборд | Полная модель `HullAnchor`; при посадке/доке/прогулке — интерьер | Один канон размеров/осей; LOD не влияет на стыковку |
| Интерьер корабля/станции | Не активен (только внешний корпус) | — | Комнаты по room-graph/видимости; коллизии только активных комнат | CRT только для видимых комнат; локальные источники света — по близости |
| Малые объекты/декор/диковинки | Маркер/билборд (как `CuriosityFlightOverlay`/`QuadMesh` в `SystemFlightView.Curiosities.cs`) | Low-poly меш по типу/сиду | Полный процедурный меш + детали | Пул `ObjectPool`; анимации от `SimTime` |
| Экзотика (BH/NS/пульсар) | Аналитическая сфера/линза + диск/лучи в шейдере (если включено качество) | Диск/лучи упрощённые | Полный диск/лучи/искажение/частицы | Отдельные бюджеты `ExoticEffectsQuality`; LowSpec — сфера + простой ореол/луч |

### 3.3. Стриминг, фоновые задачи, пулы и кеши

```text
StreamingDirector (main thread, лёгкий)
 ├─ строит желаемые LOD-запросы (по камере, скорости, качеству, гистерезису)
 ├─ отменяет устаревшие задачи (epoch/policy token)
 ├─ отправляет в WorldGenerationScheduler (pure C#): TerrainPatchJob / AtmosphereLutJob / ExoticParamsJob / StationRoomJob
 │        └─ worker: только Core-функции и массивы (double/float), без Node/ArrayMesh/ResourceLoader
 ├─ получает готовые JobResult через lock-free/ConcurrentQueue
 └─ CommitBudgeted(): ≤ N коммитов/кадр → ArrayMesh.CreateFromArrays / MultiMesh update / пул

WorldCache (LRU):
  key = (worldSeed, epoch, objectId, kind, lod, face/patch, qualityPolicyHash)
  value = готовый Mesh/LOD-дескриптор/материал-параметры (не Node)
```

**Правила Godot main thread:**
- В воркерах запрещены любые вызовы Godot API (`Node`, `Mesh`, `ResourceLoader`, `GD.Load`, `ShaderMaterial`, `AddChild`, `Free`), `System.Random`, `DateTime`, `Guid`. Только `System.Threading.Tasks`/`Parallel`/чистые вычисления; результат — `TerrainPatchData` (вершины/нормали/цвета/UV индексы), `AtmosphereLut`, список параметров.
- `ArrayMesh`/`MeshInstance3D`/`MultiMesh`/материалы создаются и изменяются только в `_Process` main thread, с лимитом коммитов на кадр; тяжёлые операции не блокируют кадр (`.Result`/`.Wait()`/`Thread.Sleep` запрещены — `AGENT.md` §4.3).
- **Пулы:** `MeshInstance3D`-чанки рельефа, `MultiMeshInstance3D` для мелкого декора/пыли, `QuadMesh`-билборды, `Label3D`/аватары экипажа, CRT-узлы. При выгрузке узел возвращается в пул (`Visible=false`, сброс материала/меша), а не `QueueFree` каждый раз.
- **Кеши:** шейдеры (`GD.Load<Shader>` кешировать статически, как `LandingOverlay.ShaderCache`), материалы планет по `(type, seed, quality)` (сейчас `CreatePlanetMaterial` создаёт новый `ShaderMaterial` на каждую планету — кешировать/переиспользовать), меши/патчи по ключу, LUT атмосфер. При смене качества (не world seed) инвалидировать только зависящие от quality записи.
- **LowSpec/H700:** 320×240/упрощённые шейдеры (`low_spec`), `GenerationSpeed` не выше 1×, 1 воркер, `LandLod` ниже, без теней/облаков/линзирования BH, меньше чанков и CRT, пул ≤ 64; `PlatformProfile.LowSpec` — авто-выбор пресета `LowSpec` по умолчанию (как сейчас для меню/звука/порталов), пользователь может явно выбрать пресет в настройках.

### 3.4. Настройки качества мира (`WorldQualitySettings`)

**Модель в Core (`src/Core/Seamless/WorldQualitySettings.cs`), встраивается в `GameSettings` как свойство `World` (обратно совместимо: старый JSON без поля получает дефолты):**

| Поле | Тип/диапазон | Что регулирует | Дефолт (Medium) | LowSpec/H700 |
|---|---|---|---|---|
| `Preset` | `LowSpec/Low/Medium/High/Custom` | Базовый пресет; ручные правки → `Custom` | `Medium` (или `LowSpec` при `PlatformProfile.LowSpec`) | `LowSpec` |
| `GenerationSpeed` | `0.25..2.0` | Множитель бюджета генерации/воркеров/скорости стрима (0.5× — медленнее, меньше нагрузка; 2× — быстрее) | `1.0` | `0.5` |
| `GenerationThreads` | `0..4` (0 = auto) | Число фоновых воркеров | `0` (auto, max 2–4) | `1` |
| `LandLod` | `0..4` | Глубина quadtree/детализация рельефа/`TerrainPatchResolution` | `3` | `1` |
| `TerrainDetail` | `0..3` | Октавы/детализация нормалей/декора рельефа | `2` | `0` |
| `ObjectDetail` | `0..3` | LOD-смещение объектов/мешей/декора/трафика | `2` | `0` |
| `AtmosphereQuality` | `0..3` | Качество атмосферных шейдеров (октавы/шаги/облака) | `2` | `0` |
| `PlanetShaderQuality` | `0..2` | Параметр `quality` планетных шейдеров (0 — экономно/ода, 1 — сбалансированно, 2 — максимум; как `PlanetViewOptions.Quality`) | `1` (High — 2) | `0` |
| `ExoticEffectsQuality` | `0..2` | Линзирование BH/диск/лучи/частицы | `1` | `0` |
| `CloudQuality` | `0..2` | Облачный слой/объёмность | `1` | `0` |
| `Shadows` | `Off/Low/High` | Тени (локальные/планетарные) | `Low` | `Off` |
| `MaxVisibleObjects` | `32..512` | Лимит объектов вне чанков | `256` | `64` |
| `MaxCachedChunks` | `16..1024` | Лимит кеша чанков/мешей | `512` | `64` |
| `ChunkCacheMegabytes` | `16..1024` | Бюджет памяти кеша | `256` | `64` |
| `MaxChunksPerFrame` | `0..8` (0 = по бюджету) | Жёсткий лимит коммитов | `2` | `1` |
| `StreamingRadiusKm` | `5..2000` | Радиус активного стриминга рельефа/объектов вокруг фокуса | `400` | `120` |
| `FarDetailKm` | `500..500000` | Дальность детализированных объектов/станций/кораблей (вне её — маркер/импостор) | `20000` | `3000` |
| `PhotoModeQuality` | `bool` | Разрешать повышение LOD в фоторежиме (с предупреждением) | `false` | `false` |

**Пресеты (стартовые значения):**

| Поле | LowSpec/H700 | Low | Medium | High |
|---|---:|---:|---:|---:|
| `GenerationSpeed` | 0.5 | 0.75 | 1.0 | 1.5 |
| `GenerationThreads` | 1 | 1 | 2 | 4 |
| `LandLod` | 1 | 2 | 3 | 4 |
| `TerrainDetail` | 0 | 1 | 2 | 3 |
| `ObjectDetail` | 0 | 1 | 2 | 3 |
| `AtmosphereQuality` | 0 | 1 | 2 | 3 |
| `PlanetShaderQuality` | 0 | 0 | 1 | 2 |
| `ExoticEffectsQuality` | 0 | 0 | 1 | 2 |
| `CloudQuality` | 0 | 0 | 1 | 2 |
| `Shadows` | Off | Off | Low | High |
| `MaxVisibleObjects` | 64 | 128 | 256 | 512 |
| `MaxCachedChunks` | 64 | 128 | 512 | 1024 |
| `ChunkCacheMegabytes` | 64 | 128 | 256 | 512 |
| `MaxChunksPerFrame` | 1 | 1 | 2 | 4 |
| `StreamingRadiusKm` | 120 | 200 | 400 | 800 |

**Как применяются:**
- `WorldQualityRuntime` подписан на изменение настроек (при закрытии `SettingsPanel`/`SettingsStore.SaveNow` или явном `Apply`): пересчитывает `QualityPolicy` (hash), обновляет `StreamingDirector`/`ShaderMaterial` параметры `quality`/`low_spec`, лимиты пулов/кеша, бюджеты; **не пересоздаёт** `WorldRoot`/якоря; тяжёлые пересборки (смена `LandLod`/`PlanetShaderQuality`) откладываются на следующий кадр/портал.
- Настройки UI: новая секция «МИР» в `SettingsPanel.tscn`/`SettingsPanel.cs` (пресет + слайдеры «Скорость генерации», «Детализация рельефа (Land LOD)», «Объекты», «Атмосферы», «Террейн», «Лимиты кеша/памяти», чекбокс теней/облаков); сохраняется в `user://settings.json` через существующий `SettingsStore` (дебаунс/атомарная запись).
- `GameSettings.Normalize()` клампит все поля (NaN/∞ → дефолт), `Clone()` копирует `World`, `FromJson/TryFromJson` терпимы к отсутствию поля (дефолтный пресет, с учётом `PlatformProfile.LowSpec` на уровне UI/рантайма, не в Core).

### 3.5. Бесшовный вход в атмосферу, посадка и поверхность

#### 3.5.1. Ядро: непрерывная атмосфера

Новый чистый модуль `src/Core/Atmosphere/**`:

- `AtmosphereProfile` (на планету, детерминирован от `PlanetData.Seed`/`PlanetType`/`PlanetData.Atmosphere`):
  - `ScaleHeightKm` (`H`), `SurfaceDensityKgM3` (`ρ₀`), `SurfacePressureKpa`, `SurfaceTemperatureK`, `GasConstant`/молярная масса (упрощённо), `Composition` (N2/O2/CO2/CH4/SO2/…), `GreenhouseFactor`, `HasClouds/CloudCover`, `Corona/OpticalThickness`, коэффициент поглощения для входа.
  - Барометрическая формула: `ρ(h) = ρ₀ · exp(−h/H)`, `p(h) = p₀ · exp(−h/H)` (для изотермической атмосферы; для вулканических/токсичных можно 2 слоя). Атмосфера есть у всех типов, кроме безвоздушных `Rocky`/`Ice` с `Atmosphere` пустой/нулевой плотностью (порог `ρ₀`).
- `AtmosphericsSample` (double): `AltitudeKm`, `DensityKgM3`, `PressureKpa`, `TemperatureK`, `DensityRatio = ρ/ρ₀`, `OpticalDepth` (для неба/звёзд), `Mach`/`Airspeed`, `DynamicPressureKpa`, `DragAccelMps2`, `HeatFluxWm2`, `HullTemperatureK`, `EntryHeat01` (для HUD/визуала), `TurbulenceAccel`.
- `AtmosphericFlightSolver.Step(state, controls, planet, dt)`:
  - интегрирует локальное движение в метрах/секундах (`LocalDomain`), гравитация `g = g₀·PlanetData.Gravity` с поправкой на высоту (обратный квадрат), тяга, аэродинамическое сопротивление `F_drag = 0.5·ρ·v²·C_d·A` (направлено против `v_rel`), подъёмная сила/угол атаки — упрощённо (или только drag + управляемая тяга для MVP);
  - турбулентность — детерминированный шум от `(seed, LocalTime)` и `dynamicPressure` (без `System.Random`), амплитуда в `TurbulenceAccel`;
  - нагрев: `q_dot ∝ 0.5·ρ·v³·C_h` (или упрощённая `k·ρ·v³`), `HullTemperature` интегрируется с теплоёмкостью корпуса и охлаждением (излучением + активным охлаждением/щитом); `EntryHeat01` — нормированный нагрев для HUD/визуала, урон/разрушение — по порогу `MaxHullTemperature`/`HeatShield`;
  - **ассист снижения** — часть контроллера: `LandingAssistModel` ведёт корабль к выбранной `LandingSite` по непрерывной траектории (высота/скорость/сглаживание), но не «рельс»: игрок может отключить ассист/дать тягу/уйти на второй круг; `Touchdown` определяется по фактической высоте над `PlanetTerrain.SurfaceRadiusAu` и скоростям (`MaxTouchdownSpeed`/`MaxTouchdownRadialSpeed`), жёсткий удар — отскок/разрушение (как `CollisionResponse`/`ResolvePlanetContact`, но в локальных метрах);
  - **взлёт** — обычная тяга вверх/вперёд; после превышения `ExitAltitudeKm` (100 км, гистерезис) и достаточной скорости/запаса — `HandoverToOrbital` (см. §2.5.3).
- `SurfaceSite`/`LandingSite`: существующие `LandingSiteGenerator`/`LandingSite` сохраняются (детерминированный сайт по направлению подхода/сетке 0.5°), но в бесшовном мире сайт выбирается игроком/ассистом как точка на поверхности; посадка возможна в любом допустимом месте (с ограничениями типа планеты), а не только по `DockCommand` из 40R.
- `LandingSnapshot`/`LandingPhase`: на переходный период сохраняются для HUD/старых тестов; новая `AtmosphereSnapshot` (высота, плотность, температура, нагрев, `LocalMode`, `HazardState`) добавляется в `SimulationSnapshot` **только новой версией** (`v9`) после ревью golden.

#### 3.5.2. Представление: один мир без «шторок»

- **Камера** непрерывно движется от орбиты к площадке: `CameraPose` в `LocalDomain` (кокпит/третье лицо/фото), FOV/тряска от `AtmosphericsSample`, без скрытия 3D.
- **Планета:** в O — аналитическая сфера; по мере снижения `RenderOrigin` переходит к планете, сфера заменяется cube-sphere LOD; ниже `AtmosphereTopKm` вокруг камеры появляются quadtree-чанки рельефа; `SurfaceSite`/площадка — часть рельефа/чанков; горизонт — реальная геометрия/heightfield, а не 2D-шейдер.
- **Небо:** `AtmosphereSkyPresenter` смешивает `space_sky` и атмосферный sky по `DensityRatio`/`OpticalDepth` и направлению на звезду: днём — голубое/оранжевое/зелёное/токсичное небо по `AtmosphereProfile`/палитре, терминатор, закат, ночные звёзды сквозь оптическую толщу, облака процедурным слоем (высота/плотность), дымка у горизонта. Никаких `landing_descent.gdshader`/`landing_*_terrain.gdshader`/`LandingOverlay` в новом пути.
- **Нагрев/вход:** плазменный ореол/засветка/искажение — world-space/post-эффект от `EntryHeat01` и `AtmosphereSample` (не чёрная шторка); тряска камеры от turbulence; предупреждения HUD («ПЕРЕГРЕВ ОБШИВКИ», температура, высота, вертикальная скорость).
- **Звук:** `AudioDirector` получает `AudioState`/параметры среды (`AtmosphereSample.DensityRatio`, скорость, двигатель, ветер/гром/вулкан) — плавные переходы; в вакууме внешние звуки только через корпус/радио (см. `ROADMAP.md`).

#### 3.5.3. Опасности планет

**Magma/volcanic (и другие экстремальные миры):**
- `VolcanicHazardModel`/`PlanetHazardModel` в `Core.Atmosphere`:
  - радиационный/конвективный тепловой поток у поверхности/лавовых полей `q(h, terrainMask) = q0 · exp(−h/H_hot) · LavaMask(lat, lon)` (маска — детерминированная функция `PlanetTerrain`/биома/сида; лавовые озёра/трещины);
  - `HullTemperature` растёт от внешнего потока + аэродинамического нагрева, охлаждается излучением/активным охлаждением/теплозащитой; при превышении порога — повреждение/возгорание/разрушение (`ShipDestroyed`/аварийное состояние с уведомлениями);
  - подготовка/апгрейды: теплозащита/охладитель/расходуемый хладагент (инвентарь/модули — Phase 2, связь с `src/Core/Inventory/**`/`Shipyard`), посадка разрешена, но без охлаждения корабль сгорает за детерминированное время; на безопасных каменных участках/с охлаждением — возможна;
  - визуал: lava shader/emissive, heat haze (LowSpec — упрощённо), HUD-предупреждение `ТЕМПЕРАТУРА КОРПУСА`/`ПЕРЕГРЕВ`, звук.
- **Gas giants:**
  - не имеют твёрдой поверхности; `GasGiantModel` в `Atmosphere`: плотность растёт с глубиной (продолжение барометрической формулы/политропа), гравитация `PlanetMu`/`R` уже есть в `StarSystemModel`; с глубиной растут давление/плотность/турбулентность/нагрев;
  - глубина разрушения `CrushDepthKm` зависит от прочности корпуса/модулей; при превышении `p > MaxHullPressure` или `dynamicPressure/turbulence > limit` — разрушение (детерминированное событие/уведомление), без «посадки»; вход возможен для сбора ресурсов/диковинок на верхних слоях (облачные станции/сбор газа — отдельная фаза);
  - визуал: полосы/штормы `gas_giant_storm.gdshader`, облачные слои, молнии (опционально); `LandingProfile`/`ApplyDock` по-прежнему запрещают `DockCommand` на газовый гигант (сохраняется для старых контрактов/UI), но новый атмосферный путь не имеет невидимой стены на контактном радиусе — есть риск входа/разрушения.

### 3.6. Экзотические объекты и физика

Новый чистый модуль `src/Core/Exotic/**`, интегрируемый с `StarSystemModel`/`GravitySolver`/`WorldObjectRegistry` (без изменения golden до явной фазы/версии):

| Объект | Модель (Core) | Физика/опасность | Визуал (процедурный) | LowSpec/качество |
|---|---|---|---|---|
| **Чёрная дыра** (`SpectralClass.BlackHole`, `Mu = 10 M☉`, текущий `StarRadius = 150 км` как силуэт) | `BlackHoleModel`: масса/μ, `SchwarzschildRadiusAu` (2GM/c² в игровых единицах, ≈29.5 км физически для 10 M☉), `PhotonSphereAu = 1.5 r_s`, `IscoAu = 3 r_s`, параметры аккреционного диска (внутренний/внешний радиус, температура/яркость, наклон, seed), направление/скорость вращения | Гравитация: существующий `GravitySolver`/`StarMu` вне горизонта; вблизи — регуляризация/запрет сингулярности; **приливный тензор** `T ~ 2μ/r³` (растяжение/сжатие по осям корабля), порог повреждения корпуса; **горизонт**: пересечение `r ≤ r_s` (или визуального радиуса) → детерминированное уничтожение/потеря корабля; **нагрев/радиация** диска `∝ 1/r²`/температурный профиль; предупреждения HUD и аудио | Тёмная сфера/линза, аккреционный диск (анизотропный шейдер с доплеровским усилением/температурной градацией), гравитационное линзирование фона (screen-space искажение/`hint_screen_texture` в Compatibility или упрощённое радиальное искажение), фотонное кольцо; `assets/shaders/black_hole.gdshader` уже есть как основа | `ExoticEffectsQuality 0`: тёмная сфера + тонкое кольцо/диск без линзы; 1: диск + простое искажение; 2: полный диск/линза/частицы |
| **Нейтронная звезда / пульсар** (`SpectralClass.NeutronStar`, 12 км, 1.4 M☉) | `NeutronStarModel`: радиус/μ, период вращения `P` (0.05–2 с по сиду/типу), наклон магнитной оси/оси вращения, углы луча/конуса, `BeamPhase(t) = (SimTime/P + phase0) mod 1`, ширина импульса, радиационная мощность | Огромная гравитация/приливные силы (порог разрушения по `r`), **излучение**: если корабль в конусе луча (периодические импульсы) — всплеск дозы/нагрева/экранов (детерминированно по фазе), накопление радиации/тепла; столкновение с поверхностью/в конусе — повреждение/уничтожение; щиты/радиационная защита снижают дозу | Яркая точка/сфера `star_surface`/`star_plasma` с лимбом, два противоположных луча (аддитивные конусы/цилиндры или шейдер билборда), пульсация `BeamPhase`; магнитосфера (опционально линии/кольца) | `ExoticEffectsQuality 0`: сфера + два billboard-луча без частиц; 1: конусы/пульсация; 2: детализированные лучи/искры |
| **Активные/бинарные звёзды** (`O/B/A/F/G/K/M/Binary`) | Существующие `ScaleModelV2.Star`, `PlanetVisuals.Star`; расширение `StellarActivityModel` (вспышки/корона/радиация по классу/сиду) — опционально | Вспышки/радиация как событие/доза на близких орбитах (не ломая golden; отдельный слой/фаза) | `star_surface`/`star_corona`/`star_plasma`/`aurora_sky` уже есть | Упрощённые октавы/корона |
| **Аномалии/диковинки** | `CuriosityGenerator`/`CuriositySession` (Phase 0/1) + `WorldObjectRegistry`/`ExoticAnchor`; уникальные модели по типам (`docs/curiosities-integration.md` §3) | Опасность/лут/влияние — отдельная фаза (сейчас билборды и скан `Z`); в мире — реальные объекты/шейдеры, сканирование по близости | Уникальные low-poly меши/шейдеры по типам вместо билбордов; `ModifierCode` на аномальных планетах — позже | Билборд/упрощённый меш |

**Интеграция с физикой:**
- `BlackHoleModel`/`NeutronStarModel` вычисляются из `ScaleModelV2` (масса/радиус/μ) и `SeedHelper`; `GravitySolver` должен использовать безопасную регуляризацию вблизи компактных объектов (сейчас `ScaleModelV2.GravitySoftening = 1e-6 AU ≈ 150 км`, что сравнимо с горизонтом BH 29.5 км / радиусом силуэта 150 км — нужно явное правило для `r < R_exotic` и тесты на отсутствие NaN/разрыва вне горизонта; вне `r_s` ньютоновская гравитация с `ε` много меньше `r_s` или аналитическая поправка).
- Расчёт экзотики — только в чистом Core, double, детерминированно от `(worldSeed, systemIndex, objectId, SimTime)`; визуальные эффекты читают `ExoticHazardSample`/`ExoticVisualParams` из снимка/состояния, не дублируют формулы в шейдерах (шейдер только рисует по переданным параметрам).
- `WorldSimulation`/`SimulationSnapshot`: добавление экзотических опасностей/состояний — только новой версией снимка и ручным golden-ревью; до этого — отдельный автономный модуль + presentation-прототип (как `Combat`/`ALife Phase 2a` в Phase 0).

---

## 4. План миграции по фазам, файлам и агентам

### 4.1. Phase 0 — ядро, настройки, прототип, документ (низкий риск, golden не трогаем)

**Цель:** заложить чистые Core-модули и прототип единой сцены, не меняя существующий игровой путь и golden.

| Область | Новые файлы (рекомендуется) | Содержимое/API | Тесты |
|---|---|---|---|
| Seamless Core | `src/Core/Seamless/AnchorKind.cs`, `WorldAnchorId.cs`, `WorldAnchor.cs`, `WorldAnchorGraph.cs` | Иерархия якорей, `WorldPose` (`Vector3D Position`, `Quaternion Rotation`), `ResolveWorldPose(anchorId)`, `SetLocalPose`, `Reparent`, `TransferToEpoch`, стабильные id/хеши | `WorldAnchorGraphTests` (композиция, репарент без разрыва, обратимость transform, детерминизм id) |
| Seamless Core | `ScaleBand.cs`, `ScaleBandRules.cs`, `FloatingOriginPolicy.cs` | `ScaleBand { System, Planetary, Local }`; пороги/hysteresis; `UnitsPerAu`, `Near/Far` по зазору; выбор `RenderOrigin`; `ToRenderTransform(worldPose, origin, band)` | `ScaleBandRulesTests`, `FloatingOriginTests` (инвариантность относительных позиций при rebase, точность large-double, гистерезис) |
| Seamless Core | `WorldObjectId.cs`, `WorldObjectDescriptor.cs`, `WorldObjectRegistry.cs` | Реестр объектов/якорей, стабильный порядок, производные объекты (луны/доки/сайты/диковинки) | `WorldObjectRegistryTests` (детерминизм, стабильные id, сортировка, bounds) |
| Seamless Core | `WorldEpoch.cs`, `WorldBudget.cs`, `WorldQualitySettings.cs`, `WorldQualityPresets.cs` | `(worldSeed, galaxyIndex, systemIndex, loadRevision)`, бюджеты кадра/памяти, пресеты/клампы/сериализация | `WorldQualitySettingsTests` (дефолты, clamp NaN/∞, round-trip JSON, пресеты, LowSpec) |
| Atmosphere Core | `AtmosphereProfile.cs`, `AtmosphericsSample.cs`, `AtmosphereModel.cs`, `AtmosphericFlightState.cs`, `AtmosphericFlightSolver.cs` | Барометрическая модель, drag/нагрев/турбулентность, локальный шаг, `HandoverToOrbital`, детерминизм | `AtmosphereModelTests` (монотонность/непрерывность ρ(h), p(h), drag/heat инварианты, сходимость/энергия, детерминизм) |
| Atmosphere Core | `LandingAssistModel.cs`, `PlanetHazardModel.cs`, `VolcanicHazardModel.cs`, `GasGiantModel.cs` | Непрерывный ассист/второй круг/касание; тепловой поток лавы/охлаждение/порог возгорания; плотность/давление/порог разрушения газового гиганта | `LandingAssistTests`, `PlanetHazardTests` (детерминированное время сгорания без охлаждения, охлаждение продлевает, газовый гигант разрушает на пороге) |
| Exotic Core | `ExoticKind.cs`, `BlackHoleModel.cs`, `NeutronStarModel.cs`, `ExoticHazardSample.cs`, `ExoticVisualParams.cs`, `ExoticField.cs` | r_s/фотонная сфера/ISCO, приливы `2μ/r³`, радиация/нагрев, фаза пульсара/луч, параметры для шейдеров | `ExoticModelTests` (r_s/ISCO/период/фаза, детерминизм, порог уничтожения, отсутствие NaN, закон обратных квадратов/кубов) |
| Settings | `src/Core/Audio/GameSettings.cs` (добавить `World`), `src/UI/Menus/SettingsPanel.*` (секция «МИР», Phase 0 — за флагом/после UI-задачи) | `GameSettings.World`, `Normalize`/`Clone`, сохранение в JSON; UI-панель — по возможности в Phase 2, модель — уже в Phase 0 | `AudioSettingsTests`/`WorldQualitySettingsTests` (старый JSON без `world` читается) |
| Прототип сцены | `src/Gameplay/World/SeamlessSystemView.cs`, `.tscn`, `WorldRuntime.cs`, `WorldRoot.cs`, `RenderOriginController.cs`, `WorldPresentationBinder.cs`, `WorldPrototypeHarness` (временный/отдельная сцена) | Постоянный `WorldRoot`, `WorldAnchorGraph`, одна камера/окружение, звезда+планеты+станция+корабль из `StarSystemModel`, переключение полос/сдвиг origin без `LandingOverlay`; выбор `LowSpec` | Headless-смоук + визуальные кадры (ANGLE) смены полос; `dotnet build` 0 warnings; golden не меняется |
| Документация | `docs/seamless-world-architecture.md` (этот файл) | — | `git diff --check` |

**Архитектурные TODO-метки, которые появятся в коде в Phase 0 (предложение, не добавлять сейчас):**
- `// TODO: [TECH] WorldRoot: перенести BuildScene/UpdateScene из SystemFlightView, см. docs/seamless-world-architecture.md §4.2`
- `// TODO: [TECH] Atmosphere: заменить LandingOverlay на AtmosphereSkyPresenter/TerrainStreamer, см. §4.2`
- `// TODO: [TECH] StationHubView: разделить на StationGeometryBuilder/StationInteriorAnchorView, см. §4.2`
- `// TODO: [TECH] ShipInteriorView: убрать собственные Environment/Camera3D/планету, привязать к ShipAnchor, см. §4.2`
- `// TODO: [TECH] Network: presence_v2/keyframe/epoch, см. §4.3`
- Каждая метка — с записью в `MEMORY.md` (по `AGENT.md` §2.2).

**Критерии выхода Phase 0:**
- Все новые Core-модули собраны, покрыты unit-тестами, не ссылаются на Godot/`System.Random`/`DateTime`/`Guid`.
- `dotnet test` зелёный; существующий golden хэш/`SnapshotDigest` не изменён (v8).
- Прототип `SeamlessSystemView` запускается отдельно, показывает систему и переключает полосу/якорь без чёрных кадров/шторок и без `LandingOverlay`.
- Ни один существующий gameplay-файл не изменён (кроме, при необходимости, `GameSettings`/`SettingsPanel` отдельным согласованным коммитом; в Phase 0 можно ограничиться новыми файлами и не трогать UI).

### 4.2. Phase 1 — перенос полёта в единый `WorldRoot`, замена `LandingOverlay`, интеграция станции/интерьера/поверхности

Разбить на подшаги, каждый — отдельный коммит/агент, с сохранением старого пути до паритета:

**Phase 1A — бесшовный рендер без изменения ядра/golden (средний риск, низкий для детерминизма):**
- `src/Gameplay/World/CelestialPresenter.cs` (или `PlanetViewPool`): перенос `BuildScene`/`CreatePlanetMaterial`/`UpdateScene` из `SystemFlightView`; кеш материалов/мешей; единый `WorldEnvironmentController`/`AtmosphereSkyPresenter` (пока sky-space + плавный переход к атмосферному небу по высоте/`Landing.Progress`).
- `src/Gameplay/World/RenderOriginController.cs`: обобщение `SelectBand`/`UpdateScene`/`UpdateCameraClipping`; в `Landing` больше не скрывать 3D; камера/планета/станция/пыль остаются в `WorldRoot`; для `Landed` — `SurfaceSiteAnchor` с процедурным рельефом/площадкой (vertex heights из `PlanetTerrain.HeightAu`) и небом, а не 2D-оверлей.
- `src/Gameplay/Landing/AtmospherePresenter.cs` + `assets/shaders/atmosphere_sky.gdshader` (и/или адаптация `planet_atmosphere`/`earthlike_*`/`space_sky`): непрерывное небо/дымка/облака/нагрев по `Landing.AltitudeKm/EntryHeat`; плавный кроссфейд `Space→Atmosphere→Surface` без чёрной шторки; для входного `Descent` камера идёт по тем же высотам, что даёт ядро (пока таймлайн), но 3D-мир не скрывается.
- `SystemFlightView.cs`: использовать новый presenter/root вместо `BuildScene`/`LandingOverlay` за фича-флагом (например, `WorldRuntime.SeamlessEnabled`/настройка), оставляя старый путь для отката; `LandingOverlay` остаётся в репозитории, но не вызывается новым путём (пометить `// TODO: [TECH] legacy...`).
- Тесты: существующие unit/integration/golden зелёные; headless-смоук `SystemFlightView` с флагом; визуальный прогон O→P→L→взлёт без шторок.
- Файлы: `SystemFlightView.cs`, `SystemFlightView.Photo.cs` (камера/фото в мире), `FlightScaleBands.cs` (делегировать/расширить), `LandingOverlay.cs` (не трогать логику, только пометить legacy), новые `src/Gameplay/World/*`, шейдеры, `docs/`.

**Phase 1B — непрерывная атмосфера/посадка в ядре (высокий риск для golden — только с версией снимка):**
- `WorldSimulation.Landing.cs`/новый partial `WorldSimulation.Atmosphere.cs`: режим `LocalDomain`, `AtmosphericFlightSolver`, handover, continuous descent/takeoff, `AtmosphereSnapshot`/`LandingSnapshot` расширение; `CommandType`/`Codec` — новые команды (если нужны: `SetLandingAssist`, `TakeOff` уже есть) в конец enum.
- `SimulationSnapshot` — новое поле последним, `SnapshotDigest.FormatVersion = darkspace-snapshot-v9` при явном решении; ручное ревью golden (как в `docs/physics-v2-implementation.md` §6) + новый golden-сценарий «орбита → вход → касание → взлёт»; старые тесты/сейвы мигрируют явно.
- `GameSettings`/`SettingsPanel` — переключатель/флаг нового режима на время миграции; `LandingPhase` можно оставить как совместимый HUD-слой или заменить `AtmospherePhase`.
- `AtmosphereHud`/`ShipHud`: альтиметр/температура/вертикальная скорость/предупреждения; `AudioDirector` — атмосферные состояния; `PhotoMode` — доступен в посадке/атмосфере (3D больше не скрыт).
- Тесты: `AtmosphereFlightTests` (энергия/сопротивление/нагрев/детерминизм), `LandingAssistTests`, `DigestV9Tests`, golden-ревью.

**Phase 1C — станция, интерьер корабля, поверхность в `WorldRoot` (средний/высокий риск представления, Core почти не трогаем):**
- **Станция:** `src/Gameplay/Station/StationGeometryBuilder.cs`, `StationInteriorAnchorView.cs`, `StationDockPorts.cs`; адаптация `StationHubView.*` (UI/контроллеры) к работе без собственной сцены; `SystemFlightView.Station.cs` (`OpenDockedHub`/`CloseDockedHubCore`/`BuildFlightDockedShip`/`UpdateFlightDockedShip`) → `DockAnchorBinder`/`DockedShipPresenter`; `MainMenu` предрейсовый хаб → `SeamlessSystemView` с режимом `StationWalk` (или переходный режим с тем же StationAnchorView).
- **Интерьер корабля:** разделить `ShipInteriorView.cs` на `ShipInteriorGeometryBuilder` + `ShipInteriorAnchorView` (без `WorldEnvironment`/`Camera3D`/`_planetView`); `SystemFlightView.Interior.cs` → `InteriorWalkController`/`WorldModeMachine`; `DockedShipModel`/`FlightDockedShipScale` — единый масштаб `ShipDimensions`; окно кокпита — реальный мир; шлюз корабля → `DockPortAnchor` станции; кооп-присутствие в интерьере — `presence_v2`.
- **Поверхность:** `SurfaceSiteView`/`SurfaceChunkView`, `PlayerSurfaceController` (`CharacterBody3D` под `SurfaceSiteAnchor`), выход из кокпита/возврат (по готовности инвентаря/выживания `docs/inventory-survival-plan.md`); гравитация от `PlanetData.Gravity`; коллизия по heightfield/аналитике; ровер (`docs/rover-phase0.md`) — позже как `LocalDomain`-сущность под `SurfaceSiteAnchor`.
- **UI:** `HudHost` (контекстные виджеты), `PauseMenu`/`PhotoMode`/`Guide` работают в любом режиме; убрать `DockedHubPauseLayer`/`ShipInteriorLayer`-костыли после паритета; `GuideContent` обновить отдельной задачей (вне этого документа).
- **Тесты/проверки:** headless-сценарий «полёт → док → выход через шлюз в станцию → возврат в корабль → K внутрь → кокпит → посадка → поверхность» без `ChangeScene`, без `RemoveChild(_flightEnvironment)`, без скрытия 3D; визуальные кадры станции изнутри с реальной планетой за окном, корабля изнутри с реальным миром, стыковки/расстыковки; golden/снимок не затронуты (кроме Phase 1B).

### 4.3. Phase 2 — LOD/стриминг/качество/сеть/кооп/экзотика/рендер

| Направление | Файлы (новые/изменяемые) | Содержимое |
|---|---|---|
| LOD/стриминг | `src/Gameplay/World/StreamingDirector.cs`, `WorldGenerationScheduler.cs`, `WorldCache.cs`, `WorldPools.cs`, `TerrainQuadtree.cs`, `SurfaceChunkView.cs`, `PlanetLodView.cs`, `ObjectLodPresenter.cs`; Core: `TerrainPatchBuilder`/`TerrainLodRules` в `src/Core/Seamless` или `Core/Systems/Planets` | Cube-sphere/quadtree чанки, LOD по экранному размеру/дистанции, фоновые задачи, лимиты коммитов, пулы/кеши, импосторы/маркеры, стриминг комнат станции/CRT |
| Качество мира | `WorldQualityRuntime.cs`, `SettingsPanel.*` (секция «МИР»), `SettingsStore` (уже поддержит JSON), `PlatformProfile.cs` (авто-пресет), `SystemFlightView`/`LandingOverlay`/`ProceduralPlanetView` (брать `quality`/`low_spec` из политики, а не из булева `LowSpec` напрямую) | Все поля §3.4, пресеты, горячее применение без ребилда мира, тесты/визуал LowSpec |
| Сеть/кооп | `src/Core/Network/Net/NetPresenceV2.cs`, `NetWorldKeyframe.cs`, `NetSystemTransition.cs`, `RoomHost.cs`, `RoomClient.cs`, `NetMessages.cs`, `NetSession.cs`, `NetworkSnapshotTimeline.cs` (эпоха/якорь), `WorldNetworkAdapter.cs`, `RemoteActorsPool.cs`, `DockedShipsRegistry.cs` | `presence_v2`, keyframe/дельта, `WorldEpoch`, `SystemTransition`, доки/корабли/экипаж, floating origin в коопе, обратная совместимость `hub_presence`, интеграционные тесты loopback/relay |
| Экзотика | `src/Core/Exotic/**` (расширение), `src/Gameplay/World/ExoticPresenter.cs`, шейдеры `black_hole.gdshader` (адаптация), `pulsar_beam.gdshader`/`neutron_star.gdshader`, `WorldSimulation.Exotic.cs` (после версии снимка) | Чёрные дыры/пульсары/нейтронные звёзды в мире: опасности/гравитация/радиация/прилив/визуал, HUD/аудио, качество |
| Опасности планет | `WorldSimulation.Atmosphere.cs`/`HazardState`, `AtmosphereHud`, `ShipHud`, `AudioDirector`, `src/Core/Inventory/**`/`Shipyard`-апгрейды охлаждения (интеграция позже) | Вулканические/magma (сгорает без охлаждения), газовые гиганты (гравитация/атмосфера/разрушение), предупреждения/урон/баланс |
| Рендер/визуал | `AtmosphereSkyPresenter`, `SurfaceTerrainMaterial` (новый/унификация `landing_*`→`surface_*`), `LensFlare`/облака/кольца/затмения, `Ps1Overlay` совместимость | Единые шейдеры планеты/неба/рельефа для всех режимов, без 2D-оверлея; миграция/депрекация `landing_*` и `station_intro_sky` |
| Удаление legacy | `LandingOverlay.cs`, `StationHubView`-как-сцена, `ShipInteriorView`-как-сцена, `StarSystemView` (оставить как debug/обзор) | Только после паритета и периода стабильности; фиксировать в `MEMORY.md` (AGENT §3.1.5) |
| Документация | `docs/seamless-world-architecture.md` (обновлять по мере реализации), `README.md`/`MEMORY.md`/`ROADMAP.md` — отдельными коммитами по правилам проекта | Отчёты о профилировании, пресетах, миграциях |

### 4.4. Распределение владения между субагентами

| Агент/роль | Владеет файлами (пишет) | Не трогает без согласования | Обязательные проверки |
|---|---|---|---|
| **Core Seamless** | `src/Core/Seamless/**`, `tests/UnitTests/Seamless*Tests.cs`, `WorldQualitySettingsTests.cs` | `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest` | `dotnet test` unit, запрет Godot/`System.Random`/`DateTime`/`Guid`, golden не меняется |
| **Core Atmosphere** | `src/Core/Atmosphere/**`, `tests/UnitTests/Atmosphere*Tests.cs`, `PlanetHazardTests.cs` | `WorldSimulation` (до Phase 1B), `LandingProfile` | инварианты ρ/p/drag/heat, детерминизм, производительность solver |
| **Core Exotic** | `src/Core/Exotic/**`, `tests/UnitTests/Exotic*Tests.cs` | `ScaleModelV2` (только чтение; изменения — отдельный агент), `StarSystemModel` | r_s/ISCO/фазы/детерминизм, отсутствие NaN, физические законы |
| **World Runtime/Presenter** | `src/Gameplay/World/**`, `SeamlessSystemView.tscn` | `SystemFlightView*` (согласованные хуки), `StationHubView*`, `ShipInteriorView.cs` | headless-смоук, визуальные кадры ANGLE, профилировка кадра |
| **Flight Migration** | `src/Gameplay/Ship/SystemFlightView*.cs`, `FlightScaleBands.cs`, `src/Gameplay/Landing/LandingOverlay.cs` (только deprecation/хуки) | Core-модули (через API), Photo/Hud без согласования | существующие unit/golden, headless smoke, визуальный O→L→взлёт |
| **Station Integration** | `src/Gameplay/Station/StationHubView*.cs` (разделение), новые `StationGeometryBuilder`/`StationInteriorAnchorView`/`DockPorts`, `src/UI/Gameplay/Hub/**` при необходимости | `src/UI/Menus/MainMenu.cs` (согласовать предрейсовый хаб), `ShipInteriorView` | headless-сценарий док↔станция, визуал окон/табличек, кот-присутствие |
| **Ship Interior Integration** | `src/Gameplay/Ship/ShipInteriorView.cs` (разделение), `src/Core/ShipInterior/**` (только additive), `SystemFlightView.Interior.cs` (хуки) | `src/UI/Gameplay/ShipInteriorOverlay.cs` без согласования, `DockedShipModel` | headless-прогулка, проходы дверей, визуал кокпита/иллюминатора, масштаб |
| **Network/Coop** | `src/Core/Network/Net/**`, `src/Core/Simulation/NetworkSnapshotTimeline.cs`, `src/UI/Net/NetSession.cs`, `WorldNetworkAdapter` | `WorldSimulation` тик, `SnapshotDigest` | unit/integration loopback+relay, обратная совместимость, 2-клиентский headless |
| **Quality/Settings** | `src/Core/Audio/GameSettings.cs`, `src/UI/Menus/SettingsPanel.*`, `src/UI/Menus/SettingsStore.cs` (если нужно), `WorldQualityRuntime.cs`, `PlatformProfile.cs` | шейдеры/рендер-презентеры (параметры через API) | round-trip JSON, clamp, LowSpec визуал, профилировка |
| **QA/Visual** | `tests/**` (новые тесты), временные `zz_*` стенды (удалять после проверки!), `docs/screenshots` (если принято проектом) | продовые файлы | headless smoke, ANGLE-скриншоты, `git diff --check`, удаление `zz_*` |

**Правила совместной работы:**
- Сначала фиксируются контракты Core-модулей (интерфейсы/записи) и тесты; презентеры зависят только от них.
- Каждый агент коммитит только свои файлы; общие файлы (`SystemFlightView.cs`, `GameSettings.cs`, `MainMenu.cs`, `SimulationSnapshot.cs`, `SnapshotDigest.cs`, `ROADMAP.md`, `README.md`, `MEMORY.md`) меняются отдельными согласованными коммитами.
- Никаких временных `zz_*` в коммите; после визуальных стендов удалять.
- UTF-8-правки — через `edit`/`write`/python bytes, не через PowerShell `Get-Content/Set-Content` (правило проекта).

### 4.5. Риски, метрики, тесты и производительность

**Риски и митигации:**

| Риск | Вероятность/влияние | Митигация |
|---|---|---|
| Float32-точность/z-fighting/`create_frustum_points` в Compatibility/ANGLE | Высокая/высокое | `RenderOriginController` + `ScaleBandRules`, локальные единицы, ограничение `far/near`, гистерезис, тесты на RDP/ANGLE, визуальные прогоны LowSpec |
| Main-thread фризы от генерации мешей | Высокая/высокое | Воркеры без Godot API, лимит коммитов/кадр, пулы/кеши, бюджеты из `WorldQualitySettings`, профилировка p95 |
| Сломать golden/детерминизм при переносе посадки в ядро | Средняя/критическое | Phase 0/1A не трогают снимок; Phase 1B — только `v9` + ручное ревью golden + отдельный новый golden; `SimulationSnapshot` не менять без версии |
| Расхождение масштабов корабль/станция/интерьер/док | Высокая/высокое | `ShipDimensions`/канонические оси; тесты совпадения `AirlockAnchor == DockPortAnchor`, визуальная проверка стыковки; убрать `FlightDockedShipScale=0.075` как отдельную шкалу |
| Два времени (κ vs локальные секунды) дают телепорт/скачок скорости на границе | Высокая/высокое | Явный `HandoverToOrbital`/`EnterLocalDomain` с `AnchorTransfer`, тесты непрерывности позиции/скорости, гистерезис высоты, детерминированные entry tick/seed |
| Сеть: late join/reconnect/эпоха/кооп-интерьер | Средняя/высокое | `WorldKeyframe` + epoch, anchor-local кодирование, тесты loopback/relay, обратная совместимость `hub_presence` |
| Производительность LowSpec/H700 (Mali-G31) | Высокая/высокое | Пресет `LowSpec` по умолчанию, `low_spec`/`quality` во всех шейдерах, лимиты чанков/CRT/облаков/теней, визуальный и FPS-прогон на целевом профиле/эмуляции |
| Слишком большой объём миграции | Высокая/среднее | Подшаги 1A/1B/1C, фича-флаги/старый путь до паритета, отдельные коммиты и агенты, метрики на каждом шаге |
| Документация отстаёт от кода (уже есть: fuel cost 0.75/1.25 vs 1.5/2.5 в docs) | Средняя/среднее | Обновлять этот документ и профильные docs в том же коммите/фазе; тесты читают константы из Core, а не литералы |

**Метрики (снимать в headless/профилировщике и визуальном стенде):**
- FPS/p95 кадра, время main thread на `PresentationBinder`/`CommitBudgeted`, число коммитов mesh/кадр, длина очереди генерации, отменённые задачи.
- Память процесса, размер кеша, число активных `MeshInstance3D`/`MultiMeshInstance3D`/материалов/CRT-SubViewport, draw calls/треугольники в O/P/L/интерьере/станции.
- Время загрузки системы/эпохи, время до первого читаемого LOD планеты, время отклика на смену качества.
- Точность handover: ошибка позиции/скорости при орбита→локальный→орбита (цель: непрерывность в пределах float-эпсилон рендера, симуляционные double-инварианты).
- Сетевые: размер keyframe, частота/размер `presence_v2`, задержка/интерполяция у клиента, отсутствие ребазирования origin-скачков.

**Обязательные тесты:**
1. **Unit (Core, без Godot):** `WorldAnchorGraphTests`, `FloatingOriginTests`, `ScaleBandRulesTests`, `WorldObjectRegistryTests`, `WorldQualitySettingsTests`, `AtmosphereModelTests`, `AtmosphericFlightTests`, `LandingAssistTests`, `PlanetHazardTests`, `ExoticModelTests`, `ExoticHazardTests`, `TerrainLodDeterminismTests`, `WorldPresenceRulesTests`, `WorldKeyframeTests`, `DigestV9Tests` (когда появится v9).
2. **Физические инварианты:** барометрическая формула/непрерывность, drag vs энергия/импульс, нагрев ∝ ρ·v³ (в упрощённой модели — монотонность/границы), приливы ∝ 1/r³, радиация ∝ 1/r², период пульсара/фаза, r_s/ISCO от массы, детерминизм повторов; LOD-независимость `PlanetTerrain.Elevation01`/`HeightAu`/сайта.
3. **Integration:** headless Godot-сценарий «орбита → атмосфера → поверхность → взлёт» (без смены сцены/шторок); «полёт → док → шлюз → станция → возврат → корабль → интерьер → кокпит»; 2-клиентский loopback/relay: `presence_v2`, доки/корабли, keyframe late join, смена эпохи; LowSpec-пресет.
4. **Golden/регрессия:** существующий `EliteFlight_MatchesReviewedGolden` и все digest-тесты остаются зелёными без изменений до явного `v9`; новый golden для атмосферного полёта — только после ручного ревью и с трассировкой (не автогенерацией).
5. **Визуальные проверки (обязательны, не заменяются unit-тестами):**
   - ANGLE/`gl_compatibility`, 640×480 и окно: O-полоса (звезда/планеты/станция/корабль), вход 100→25→1.5 км→касание→поверхность→взлёт: нет чёрных кадров/«шторок», горизонт/небо/облака/нагрев непрерывны, HUD единицы меняются;
   - интерьер корабля: кокпит/отсеки, за иллюминатором — реальный мир (орбита/станция/поверхность), нет синтетической планеты; проходы/двери/шлюз;
   - станция: реальные окна (планета/звезда/корабль), док-порт/пристыкованный корабль, CRT только в видимых комнатах; переход корабль↔станция без скрытия мира;
   - экзотика: BH (диск/линза/горизонт/приливы/нагрев), пульсар (лучи/фаза/радиация), газовый гигант (вход/разрушение), вулканическая планета (нагрев/сгорание без охлаждения);
   - LowSpec/H700: те же сцены в упрощённом качестве, без `SHADER ERROR`/`SCRIPT ERROR`, приемлемый FPS.
6. **Проверки перед коммитом:** `dotnet build DarkSpace.sln -v q` (0 warnings/errors), `dotnet test` unit+integration, `git diff --check`, удаление временных `zz_*`, отсутствие изменений в основном репозитории.

### 4.6. Что НЕ делать

1. **Не ломать golden и существующие digest-тесты.** `SnapshotDigest.FormatVersion = darkspace-snapshot-v8`, `DecimalPlaces = 12`; `SimulationSnapshot` не менять без явной новой версии (`v9+`), ручного ревью golden и трассировки (как в `docs/physics-v2-implementation.md` §6). Phase 0/1A не трогают ни снимок, ни golden.
2. **Не менять `SimulationSnapshot`/`SnapshotDigest`/`CommandCodec` «по пути».** Новые команды — в конец enum с тестами кодека; новые поля — последними и только в рамках версии.
3. **Не тащить Godot-типы в Core и не использовать `System.Random`/`DateTime`/`Guid`/`string.GetHashCode` в генерации/симуляции/сети.** Только `DeterministicRandom`/`SeedHelper`, детерминированные коллекции и `double`.
4. **Не добавлять внешние ассеты** (текстуры, модели, звуки, шейдеры из референсов) — всё процедурное, без исключений (`AGENT.md` §3.1, §4).
5. **Не блокировать main thread** (`.Result`, `.Wait()`, `Thread.Sleep`, синхронное чтение больших файлов) и не трогать Godot API из фоновых потоков; не создавать `ArrayMesh`/`Node` в воркерах.
6. **Не оставлять «шторки»/скрытие мира как финальное решение** для входа в атмосферу/дока/интерьера. Временный fallback допустим только за фича-флагом на время миграции с `// TODO: [TECH]`.
7. **Не удалять молча старый код/оверлеи/сцены.** Замена фиксируется в `MEMORY.md`, старая реализация остаётся в истории Git (AGENT §3.1.5). `LandingOverlay`, старые `StationHubView`/`ShipInteriorView`-пути не удаляются до паритета и отдельного решения.
8. **Не хардкодить абсолютные AU/км в презентерах** — использовать `ScaleModelV2`/`ScaleBandRules`/`PlanetDynamics` как единый источник констант; не дублировать гравитацию/μ/радиусы в шейдерах/сценах.
9. **Не дублировать расчёт физики атмосферы/опасностей/экзотики в GDShader** без передачи параметров из Core; шейдер — только отображение.
10. **Не менять `ROADMAP.md`/`README.md`/`MEMORY.md`/`project.godot`/`refs/`** в рамках этой задачи; не коммитить `zz_*`; не трогать основной репозиторий из worktree; не делать `push`.
11. **Не использовать PowerShell `Get-Content/Set-Content` для UTF-8** — только `edit`/`write`/python bytes.
12. **Не пытаться сделать «всё сразу»** — идти фазами 0 → 1A → 1B → 1C → 2, сохраняя рабочий старый путь и метрики.

---

## 5. Конкретные рекомендации будущим субагентам

### 5.1. С чего начинать (порядок работ)

1. **Core Seamless (Phase 0, первый):** `AnchorKind`, `WorldAnchorId`, `WorldAnchorGraph`, `ScaleBandRules`, `FloatingOriginPolicy`, `WorldObjectRegistry`, `WorldQualitySettings` + тесты. Зафиксировать API-комментарии XML (`/// <summary>`) для всех public/protected членов (`AGENT.md` §2.2) и детерминизм (какие параметры влияют, от какого сида зависят, исключения).
2. **Core Atmosphere + Hazard (Phase 0, параллельно):** `AtmosphereModel`/`AtmosphericFlightSolver`/`LandingAssistModel`/`VolcanicHazardModel`/`GasGiantModel` + тесты инвариантов. Не менять `LandingProfile`/`WorldSimulation` в Phase 0; API должно позволять Phase 1B подключить solver без переписывания.
3. **Core Exotic (Phase 0, параллельно):** `BlackHoleModel`, `NeutronStarModel`, `ExoticField`, `ExoticVisualParams` + тесты. Сверить единицы с `ScaleModelV2` (`AuKm`, `SecondsPerGameSecond`, `MuSun`) и не ломать `StarSystemModel`/`GravitySolver` (интеграция — Phase 2/отдельная версия снимка).
4. **Прототип `SeamlessSystemView` (Phase 0, после/параллельно с Core):** использовать только новые Core-типы + `StarSystemModel`; цель — доказать: один `WorldRoot`, одна камера/окружение, переключение полос/якорей без шторок, планета+станция+корабль в одном мире, запуск на `gl_compatibility`, headless-смоук. Не подключать к `MainMenu`/`SystemFlightView` в Phase 0.
5. **Phase 1A (Flight Migration):** перенести `BuildScene`/`UpdateScene`/`UpdateCamera`/`UpdateCameraClipping`/`SelectBand` в `src/Gameplay/World/*`, оставить `SystemFlightView` тонким контроллером; заменить `LandingOverlay` на `AtmospherePresenter` + `SurfaceSiteView` (визуально, без изменения ядра) за флагом; затем включить по умолчанию после визуального паритета.
6. **Phase 1C (Station/Ship Interior):** сначала `ShipInteriorAnchorView` (проще: один корабль, нет NPC-логики) и `DockedShipModel`/масштаб, затем `StationInteriorAnchorView` и предрейсовый хаб; в конце убрать костыли `_flightEnvironment.RemoveChild`, `SetFlightWorldVisible(false)`, `DockedHubPauseLayer`.
7. **Phase 1B (Core Atmosphere):** только после фиксации API и отдельного решения о версии снимка `v9`/golden; делать за флагом, с новым golden и ручным ревью.
8. **Phase 2:** streaming/LOD/quality → сеть/кооп → экзотика/опасности → визуальная полировка/legacy cleanup.

### 5.2. Рекомендуемые API-эскизы (для согласования до кодирования)

```csharp
namespace DarkSpace.Core.Seamless;

public enum AnchorKind { System, Star, Planet, Moon, Station, StationInterior, Room, DockPort, Ship, ShipInterior, InteriorRoom, Player, SurfaceSite, FreeShip, Curiosity }

public readonly record struct WorldAnchorId(AnchorKind Kind, int PrimaryIndex, int SecondaryIndex, ulong StableHash);

public readonly record struct WorldPose(Vector3D Position, Quaternion Rotation);

public sealed class WorldAnchorGraph
{
    public WorldAnchorId RootId { get; }
    public WorldAnchorId Add(WorldAnchorId parent, AnchorKind kind, int primary, int secondary, WorldPose local, ulong stableHash);
    public WorldPose GetWorldPose(WorldAnchorId id);           // double-композиция
    public void SetLocalPose(WorldAnchorId id, WorldPose local);
    public void Reparent(WorldAnchorId id, WorldAnchorId newParent, WorldPose local);
    public IReadOnlyList<WorldAnchorId> Children(WorldAnchorId id);
}

public enum ScaleBand { System, Planetary, Local }

public static class ScaleBandRules
{
    public static double UnitsPerAu(ScaleBand band);           // 1.0 / AuKm / ...
    public static (double Near, double Far) NearFar(ScaleBand band, double clearance, WorldQualitySettings q);
    public static ScaleBand SelectBand(ScaleBand current, double nearestClearance, bool insideInterior, ...);
}

public sealed class WorldObjectRegistry
{
    public void Register(WorldObjectDescriptor descriptor);
    public bool TryGet(WorldObjectId id, out WorldObjectDescriptor descriptor);
    public IReadOnlyList<WorldObjectDescriptor> OrderedByPriority(WorldFocus focus, WorldQualitySettings q);
}
```

```csharp
namespace DarkSpace.Core.Atmosphere;

public readonly record struct AtmosphereProfile(
    double ScaleHeightKm, double SurfaceDensityKgM3, double SurfacePressureKpa,
    double SurfaceTemperatureK, double Absorption, double HeatCapacity,
    bool HasClouds, double CloudCover, bool IsAirless);

public readonly record struct AtmosphericsSample(
    double AltitudeKm, double DensityKgM3, double DensityRatio, double PressureKpa,
    double TemperatureK, double DynamicPressureKpa, double DragAccelMps2,
    double HeatFluxWm2, double HullTemperatureK, double EntryHeat01, Vector3D TurbulenceAccel);

public static class AtmosphereModel
{
    public static AtmosphereProfile ProfileFor(PlanetData planet);
    public static AtmosphericsSample Sample(in AtmosphereProfile profile, double altitudeKm, double speedMps, double hullTemperatureK);
}

public readonly record struct VolcanicHazardSample(double HeatFluxWm2, double LavaMask01, bool IsSafe);
public readonly record struct GasGiantSample(double DepthKm, double PressureAtm, double DensityKgM3, bool CrushImminent);
```

```csharp
namespace DarkSpace.Core.Exotic;

public enum ExoticKind { BlackHole, NeutronStar, Pulsar, ActiveStar, Anomaly }

public sealed record BlackHoleModel(double MassSolar, double Mu, double SchwarzschildRadiusAu, double PhotonSphereAu, double IscoAu, double DiskInnerAu, double DiskOuterAu, ulong Seed);
public sealed record NeutronStarModel(double MassSolar, double Mu, double RotationPeriodSeconds, double MagneticObliquityRad, double BeamHalfAngleRad, double BeamPhase0, ulong Seed);

public readonly record struct ExoticHazardSample(
    double DistanceAu, Vector3D GravityAccelAuPerSec2, double TidalStretchPerSec2,
    double RadiationDosePerSec, double HeatFlux, bool InsideHorizon, bool InBeam, bool Destroyed);
```

> Все публичные типы/методы — с XML-комментариями, указывающими единицы, детерминизм и исключения. В Core не должно быть `using Godot`.

### 5.3. Обязательные визуальные и автоматические проверки для каждого агента

- **Перед началом:** `git status`, ветка/worktree, убедиться, что не затрагивается основной репозиторий; новые файлы — в своей зоне владения.
- **После изменений:** `dotnet build DarkSpace.sln -v q` (0 предупреждений/ошибок), `dotnet test tests/UnitTests/UnitTests.csproj`, `dotnet test tests/IntegrationTests/IntegrationTests.csproj` (если затронуты), `git diff --check`; golden/digest тесты — без изменений, если не было явного решения о версии.
- **Headless Godot smoke** (`--headless --fixed-fps 30 --quit-after ...`): сцена/прототип запускается без `SCRIPT ERROR`/`SHADER ERROR`, ключевые состояния логируются через `Log.Info` (не `GD.Print`).
- **Визуальный стенд** (`--rendering-method gl_compatibility`, ANGLE, окно 1280×960 или 640×480, скриншоты через `get_viewport().get_texture().get_image().save_png`): обязательные кадры из §4.5; временные `zz_*` удалить после проверки.
- **Производительность:** замер кадра/памяти/количества узлов до/после; для streaming — проверить, что генерация не блокирует main thread (пик кадра ≤ бюджета), для LowSpec — прогнать пресет `LowSpec` (или `DARKSPACE_LOW_SPEC=1`).
- **Чистота:** никаких `TODO` без записи в `MEMORY.md` (если агент имеет право менять `MEMORY.md`; иначе — перечислить в отчёте), никаких временных файлов/`zz_*`/логов в коммите.

### 5.4. Быстрая шпаргалка «куда что ляжет»

| Сейчас | Целевое место |
|---|---|
| `SystemFlightView.BuildScene/UpdateScene/UpdateCamera/UpdateCameraClipping/SelectBand` | `src/Gameplay/World/CelestialPresenter.cs`, `RenderOriginController.cs`, `WorldCameraRig.cs` |
| `SystemFlightView.OpenDockedHub/CloseDockedHubCore/BuildFlightDockedShip/UpdateFlightDockedShip` | `DockAnchorBinder.cs`, `DockedShipPresenter.cs`, `StationInteriorAnchorView.cs` |
| `SystemFlightView.OpenShipInterior/CloseShipInterior/ProcessShipInterior` | `WorldModeMachine.cs` + `InteriorWalkController.cs`; `ShipInteriorAnchorView` в `WorldRoot` |
| `LandingOverlay` + `landing_descent/landing_*_terrain` | `AtmospherePresenter.cs` + `atmosphere_sky.gdshader` + `SurfaceSiteView`/`TerrainQuadtree`; `LandingOverlay` — legacy |
| `StationHubView` (сцена+Environment+Camera) | `StationGeometryBuilder` + `StationInteriorAnchorView` + `StationHubController`/`HudHost` |
| `ShipInteriorView` (сцена+Environment+Camera+планета) | `ShipInteriorGeometryBuilder` + `ShipInteriorAnchorView` (ребёнок `ShipAnchor`) + `CockpitAnchor` |
| `MenuCosmosView`/`StarSystemView` | остаются презентациями/отладкой; меню может перейти на лёгкий `WorldPreview` в Phase 2, но не обязано |
| `hub_presence`/`interior_presence` | `presence_v2` (`anchorId` + локальная поза); `hub_presence` — совместимость до миграции |
| `SimulationSnapshot v8` | не трогать; `v9+` — только с `AtmosphereSnapshot`/экзотикой и ручным golden |

---

## 6. Карта ссылок

| Тема | Документ/код |
|---|---|
| Правила проекта, запреты, DoD | [`AGENT.md`](../AGENT.md) |
| Стратегическая цель «Бесшовный мир» | [`ROADMAP.md`](../ROADMAP.md) (раздел «Бесшовный мир (Seamless World) — стратегическая цель») |
| Посадка: аудит, полосы O/P/L, таймлайн | [`docs/landing-plan.md`](landing-plan.md) |
| Физика V2: AU/κ, орбиты, гравитация, столкновения, посадка, digest v5/golden | [`docs/physics-v2-implementation.md`](physics-v2-implementation.md) |
| Кооп: роли, снапшоты, док, `hub_presence` | [`docs/coop-net-fixes.md`](coop-net-fixes.md) |
| Станция в космосе Phase 1, остаток `StationWorld`, `hub_presence` в хабе | [`docs/station-hub-fixes.md`](station-hub-fixes.md) |
| Интерьер корабля: планировка, отсеки, ограничения, сеть | [`docs/ship-interior.md`](ship-interior.md) |
| Фоторежим и ограничения по 3D-сцене | [`docs/photo-mode.md`](photo-mode.md) |
| Диковинки: генератор, 3D-билборды, скан | [`docs/space-curiosities.md`](space-curiosities.md), [`docs/curiosities-integration.md`](curiosities-integration.md) |
| A-Life Phase 2a: детерминизм/бюджеты/LOD-подход | [`docs/alife-phase2a.md`](alife-phase2a.md) |
| Бой Phase 0: автономный Core-модуль, интеграция потом | [`docs/combat-phase0.md`](combat-phase0.md) |
| Инвентарь/выживание/роверы/станции/верфь (Phase 0) | [`docs/inventory-phase0.md`](inventory-phase0.md), [`docs/inventory-survival-plan.md`](inventory-survival-plan.md), [`docs/rover-phase0.md`](rover-phase0.md), [`docs/stationgen-phase0.md`](stationgen-phase0.md), [`docs/shipyard-phase0.md`](shipyard-phase0.md) |
| Физика/масштаб/орбиты в коде | `src/Core/Systems/Orbital/ScaleModelV2.cs`, `StarSystemModel.cs`, `src/Core/Systems/Physics/GravitySolver.cs`, `src/Core/Systems/Planets/PlanetTerrain.cs`, `LandingProfile.cs` |
| Симуляция/снимок/золото | `src/Core/Simulation/WorldSimulation*.cs`, `SimulationSnapshot.cs`, `SnapshotDigest.cs`, `NetworkSnapshotTimeline.cs` |
| Полёт/интерфейс/шейдеры | `src/Gameplay/Ship/SystemFlightView*.cs`, `FlightScaleBands.cs`, `src/Gameplay/Landing/LandingOverlay.cs`, `src/Gameplay/Station/StationHubView*.cs`, `src/Gameplay/Ship/ShipInteriorView.cs`, `src/Gameplay/Visuals/DockedShipModel.cs`, `ProceduralPlanetView.cs`, `src/Gameplay/Universe/StarSystemView.cs`, `src/UI/Menus/MenuCosmosView.cs`, `assets/shaders/*` |
| Настройки/LowSpec | `src/Core/Audio/GameSettings.cs`, `src/UI/Menus/SettingsStore.cs`, `src/UI/Menus/SettingsPanel.cs`, `src/Gameplay/PlatformProfile.cs` |

---

*Документ описывает целевую архитектуру и план миграции; конкретные числа бюджетов/LOD подлежат уточнению профилировщиком после появления прототипа Phase 0. Изменения существующих файлов и кода — только в рамках отдельных фаз/задач с соблюдением `AGENT.md`.*
