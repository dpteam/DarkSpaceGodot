# Dark Space — посадка на планеты и поверхностный геймплей: план до реализации

**Дата:** 2026-12-14
**Статус:** design-only. Этот файл — единственное изменение; код, тесты и существующие документы не менялись.
**Область:** `WorldSimulation`, `SimulationSnapshot`/`SnapshotDigest`, `StarSystemModel`/`SystemScale`,
`SystemFlightView`, `ShipHud`, `PlanetVisuals`, `assets/shaders/*`, `docs/scale-physics-plan.md`,
`docs/gameplay-audit.md`, `docs/unification-plan.md`, `docs/friendslop-plan.md`, `docs/references.md`.

**Ориентир пользователя:** как в No Man's Sky — при посадке **чувствуется смена масштаба**: планета из
маленького диска в орбитальной тьме разворачивается в заполняющий экран шар, звёзды растворяются в
атмосфере, набегает облачность/дымка, появляется горизонт и рельеф, HUD переключается с орбитальных
единиц на километры и высоту, корабль садится на площадку, а взлёт возвращает в космос.

> No Man's Sky — коммерческая игра. Из неё берутся только **идеи ощущений и структуры сценария**;
> код, ассеты, текстуры и звуки не копируются. Все визуальные элементы Dark Space остаются
> процедурными (шейдеры + низкополигональный меш, без текстур), как требует `AGENT.md`.

---

## 0. Краткое резюме (TL;DR)

1. **Сейчас посадка — это телепорт и тупик.** `DockCommand` при `distance <= DockRadius` мгновенно
   обнуляет кинематику и ставит корабль на сферу `R + 6 SU` (после P0-фиксов — не в центр, а на
   док-сферу с сохранением направления подхода и следованием за планетой). Нет снижения, атмосферы,
   топлива, площадки, поверхности, взлёта и смены масштаба; газовые гиганты тоже «садятся».
2. **Атмосферы и поверхности в 3D-полёте нет.** В `SystemFlightView` планеты — сферы `SphereMesh`
   с `planet_surface.gdshader` и (не у всех) аддитивным ореолом `planet_atmosphere.gdshader`.
   Самый сильный визуал проекта — 2D-шейдер фона меню `planet_background.gdshader` — в полёте не
   используется. Сид шейдера планеты в полёте (`WorldSeed % 7919 + i*13.37`) не совпадает с сидом
   меню (`PlanetData.Seed`).
3. **Целевой масштаб — вариант C из `docs/scale-physics-plan.md`** (документ создан параллельно и
   ещё не реализован): радиусы планет 0.012–0.24 SU, `DockingMargin = 0.01 SU`, корабль 4 SU/с,
   суперкруиз 200 SU/с, `GForce.StandardGravity = 1.0 SU/с²`. При таком масштабе планета на орбите —
   действительно маленькая (с 40R — диск 2.87°), и **без отдельной презентационной шкалы** посадка
   невозможна. План ниже задаёт три полосы масштаба (O — орбитальная, A — атмосферная, L — поверхность)
   и явные пороги/маски переходов.
4. **Рекомендуемый MVP — Phase A (M): управляемая посадка.**
   - `DockCommand` запускает детерминированную последовательность **8.0 с** (480 тиков при 1/60):
     `Approach 2.0 с → Entry 2.0 с → Descent 2.5 с → Touchdown 1.5 с`.
   - Вход в коридор — на расстоянии `40R` от центра планеты (диск 2.87°), порог атмосферы —
     **100 км** (HUD переключается с «ЕД.» на «КМ»), далее 25 км и 1.5 км.
   - Взлёт — `TakeOffCommand` (4.0 с: `Liftoff 1.0 → Ascent 1.5 → Exit 1.5`), возврат на `40R`.
   - Стоимость: посадка 1.5 топлива, взлёт 2.5; для старта посадки нужно ≥ 4.0 топлива (резерв на
     обратный взлёт — защиты от softlock).
   - Посадка на поверхность (`R + siteElevation`), а не на `DockRadius`; газовые гиганты запрещены.
   - Визуал: низкополигональный радиальный heightfield-патч в локальных **км** (≈ 20 колец × 32
     сегмента, ~1.3k треугольников), процедурное небо `planet_sky.gdshader`, оверлей входа
     `landing_overlay.gdshader` (слой 80, под `Ps1Overlay`), HUD-баннеры и альтиметр.
   - Игрок после посадки остаётся **в кокпите** на площадке/рельефе; выхода «на ноги» в MVP нет.
5. **Ядро остаётся engine-free и детерминированным.** Посадка — явное состояние ядра (фаза, тело,
   прогресс, высота, нагрев, сайт), а не анимация в представлении. Сайт и рельеф — чистые функции
   `(PlanetData.Seed, направление подхода)`. В снимок добавляется `LandingSnapshot`; версия digest
   повышается, golden пересматривается вручную (не автогенерацией).
6. **Что честно невозможно/не нужно в MVP:** полностью бесшовный полёт от 9000 SU до 2 м на
   поверхности одним перспективным рядом; планетарный стриминг quadtree-чанков; свободный полёт над
   всей планетой; выход на ноги и колобки; разрушаемый рельеф; объёмный туман/облака. Это Phase C (L).
   В Godot 4.7.2 Compatibility (RDP-обход) всё из Phase A реализуемо на существующих приёмах проекта:
   spatial/canvas_item шейдеры, `ArrayMesh` в рантайме, `hint_screen_texture` (уже используется
   `Ps1Overlay`), без compute-шейдеров.

---

## 1. Аудит текущего состояния

### 1.1. Ядро: что реально делает посадка сейчас

По текущему коду (после P0-фиксов из `MEMORY.md`; нумерация строк актуальна на дату документа):

| Место | Поведение |
|---|---|
| `src/Core/Simulation/DockCommand.cs` | `DockCommand(PlayerId, Sequence)` — единственная команда «посадки»; условия описаны как «цель выбрана и distance <= DockRadius». |
| `WorldSimulation.ApplyDock` (`src/Core/Simulation/WorldSimulation.cs:772-794`) | Проверяет только `!Destroyed`, валидность `TargetBodyIndex` и `distance <= SystemModel.DockRadius(TargetBodyIndex)` (`R + SystemScale.DockingMargin`, сейчас `R + 6`). Сбрасывает `DockedStation`, ставит `DockedBodyIndex = TargetBodyIndex`, вызывает `ResetKinematics()` (обнуляет скорость, `_speed`, тягу, вращение, угловую скорость, g, `_dockOffset`), вычисляет направление `(position - bodyPos).Normalized()`, ставит `_dockOffset = direction * DockRadius` и `_position = bodyPos + _dockOffset`. |
| `WorldSimulation.Advance` (`:349-377`) | При `DockedBodyIndex >= 0` физика не интегрируется; после инкремента `SimTime` вызывается `UpdateDockedPosition()`. |
| `UpdateDockedPosition` (`:379-395`) | `_position = BodyPosition(DockedBodyIndex, SimTime) + _dockOffset` — корабль жёстко едет вместе с планетой по орбите; скорость/`_gForce` — нули. |
| `ApplyMove` (`:740-763`) | Любая тяга > 1e-6 при `DockedBodyIndex >= 0` снимает `DockedBodyIndex` и `_dockOffset` и сразу запускает обычную физику (взлёта как последовательности нет). |
| `ApplyJump` (`:876-905`) | Прыжок запрещён при `DockedBodyIndex >= 0` и `DockedStation`. |
| `SetCurrentSystem`, `InitializeShip` | Сбрасывают `DockedBodyIndex`/`DockedStation`, но не знают никакого «посадочного» состояния. |
| `SystemFlightView` (`F`) | `Key.F` → `DockCommand`; подсказка «→ F: посадка» появляется при `distance <= DockRadius`; после посадки `TargetInfo = "ПОСАДКА: <имя>"`, остальные подсказки скрываются (ранний `return`). |

Следствия:

- **Нет масштабного перехода:** игрок нажимает `F` уже вплотную к планете (сейчас `DockRadius` — это
  `R + 6`, то есть для R = 1.4–3.0 SU диск планеты в этот момент занимает 22–37° по диаметру при
  FOV 78°) и мгновенно оказывается на сфере; ни снижения, ни атмосферы, ни горизонта.
- **Нет топливной цены и риска:** посадка и «отход» бесплатны; топливо тратится только тягой.
- **Нет площадки, координат, рельефа, ресурсов:** `PlanetData` содержит `Type`, `Gravity`, `Atmosphere`,
  `TemperatureCelsius`, `HasLife`, `HasAggressiveFauna`, `HasFlora`, `Resources`, `Description`,
  `Seed`, но в полёте из этого используется только имя/тип для цвета и текста цели.
- **Газовый гигант сажается как обычная планета.**
- **Гравитация планет не связана с `PlanetData.Gravity`:** `Newtonian` учитывает только сглаженную
  гравитацию звезды (`Astro.SoftenedGravityAcceleration(SystemModel.Mu, _position, 20.0)`), а
  `PlanetData.Gravity` — независимое случайное число (аудит `docs/physics-audit.md`, §2).
- **`DockRadius` конфликтует с идеей поверхности:** зазор 6 SU больше радиуса каменистой планеты
  (1.4 SU), поэтому «док-сфера» — это не атмосфера и не площадка, а условная орбитальная точка.

### 1.2. Представление: что есть и чего не хватает

- `SystemFlightView.BuildScene` (`src/Gameplay/Ship/SystemFlightView.cs:160-314`):
  - `WorldEnvironment` с `Sky` (`space_sky.gdshader`, у M-звёзд — `aurora_sky.gdshader`), ambient color,
    filmic tonemap; `OmniLight3D` «StarLight»; звезда `SphereMesh` + корона-билборд.
  - Планеты — `SphereMesh` радиуса `body.Radius` (48×24 сегментов) с `planet_surface.gdshader`
    (FBM-континенты/океаны/полосы/облака/лёд/эмиссия; `object_pos` нормализуется, то есть шум
    привязан к направлению на сфере). Атмосферный ореол `planet_atmosphere.gdshader` добавляется
    **только** если `palette.HasWater || palette.Clouds > 0.15` (каменистые/пустынные миры без ореола,
    хотя `PlanetData.Atmosphere` у них есть).
  - Сид шейдера планеты: `(WorldSeed % 7919) + i*13.37`; в меню (`MainMenu.ApplyPlanet`) используется
    `(planet.Seed % 1_000_000) / 1_000_000.0`. Это разные рисунки для одной и той же планеты.
  - Камера: `Fov = 78`, `Near = 0.1`, `Far = 40000`, глаз `up * 0.35 SU`; FOV-kick до +14° от скорости;
    floating origin: корабль в начале координат, тела рисуются как `ToGodot(bodyPos) - ship`.
  - Звёздная пыль: 420 инстансов `MultiMesh`, бокс ±120 SU, streak по скорости.
- `ShipHud` (`src/Gameplay/Ship/ShipHud.cs`): прицел, шкала скорости (0…MaxSpeed), предел подхода,
  тяга, G, крен, сканер-эллипс, топливо. Единицы — «СПД»/«ЕД.», без альтиметра/баннеров.
- `PlanetVisuals` (`src/UI/Widgets/PlanetVisuals.cs`): общие палитры (`Deep/Land/High/Atmosphere`,
  `HasWater/GasBands/SeaLevel/Clouds/Emissive`) и цвета/энергия звёзд. Используется меню, полётом,
  картой; числовые параметры палитры (например, `SeaLevel`) живут в UI-сборке, а не в Core.
- `StarSystemView` (`src/Gameplay/Universe/StarSystemView.cs`): отдельная 3D-карта со своими часами
  `_simTime`, простыми `StandardMaterial3D`-сферами, увеличенными в `max(R*2.5, 6)`; к полёту и
  посадке не подключена (в меню заменена оверлеем `SystemMapOverlay`).
- `planet_background.gdshader` (`assets/shaders/planet_background.gdshader`) — 2D-фон меню: аналитическая
  сфера с FBM-континентами, терминатором, спекуляром воды, облаками, эмиссией (лава/радиация/токсины),
  атмосферным ореолом, звёздным полем и туманностью; всё процедурно, без текстур. Это эталон качества
  «процедурной планеты» в проекте; посадка должна визуально наследовать те же палитры/шум/ореол.
- Постобработка: `Ps1Overlay` (autoload, `CanvasLayer` layer 100): `pixel_size = 2` (эффективное
  320×240 при базовых 640×480), `color_levels = 14`, `dither_strength = 0.35`, скан-линии 0.03,
  виньетка 0.16. `WarpOverlay` — слой 90 (ниже PS1), процедурный туннель с API `Play(duration, onComplete)`.
- Рендер: `project.godot` — базовое разрешение 640×480, `canvas_items` stretch, nearest-фильтр, без
  MSAA/SSAA. Целевой рендер — Forward+, но под RDP используется `--rendering-method gl_compatibility`
  (`tools/run-game.cmd`, `tools/open-editor.cmd`, `tools/README.md`): Vulkan/Forward+ падает в драйвере
  NVIDIA под RDP. Headless-смоук и movie-capture проверяются именно с Compatibility.

### 1.3. Связь с `docs/scale-physics-plan.md` (важно для всех чисел)

Параллельный агент уже создал `docs/scale-physics-plan.md`; рекомендуется **вариант C** (гибрид):

- `InnerOrbit = 200 SU`, `OrbitRatio = 1.4`, `GravitySoftening = 0.05`;
- `DockingMargin = 0.01 SU`, `StationRadius = 0.006`, док станции 0.014;
- радиусы планет: Gas 0.24, Ice 0.07, Oceanic 0.025, Jungle 0.022, Exotic/Toxic 0.018,
  Radioactive 0.016, Volcanic 0.015, Desert 0.014, Rocky 0.012 SU (вместо 1.4–8.0);
- корабль: `MaxSpeed = 4.0 SU/с`, `SpeedAcceleration = 0.5 SU/с²`, тяга 50, `v_e = 60`,
  полное горение 60 с, `Δv = 41.59 SU/с`; `GForce.StandardGravity = 1.0 SU/с²` (игровая g₀);
- тормозной лимитер `limit = min(MaxSpeed, sqrt(ApproachMinSpeed² + 2·ApproachDecel·clearance))`,
  `ApproachMinSpeed = 0.02`, `ApproachDecel = 0.5`, полный лимитер достигается на 16 SU;
- `EliteAligned`-локальный фрейм планеты `max(2.5·R_station_orbit, 8R)`; суперкруиз 200 SU/с с
  автосбросом на 16 SU; digest v4 и новый golden.

**Наш план посадки проектируется под вариант C**, но написан так, чтобы работать и до его внедрения:

- геометрия посадки задаётся **относительно `R`** (`40R`), а не абсолютными SU;
- высоты входа/снижения/выравнивания задаются в **километрах HUD** (100 / 25 / 1.5 км) и переводятся
  в SU через `LandingTuning.DisplayKmPerSu`;
- гравитация планеты использует **тот же g₀**, что и `GForce.StandardGravity` (после C это 1.0,
  сейчас 9.80665), а не отдельную копию.

| Параметр | Сейчас в коде (до C) | Цель — вариант C (рекомендуется) |
|---|---:|---:|
| Радиусы сажаемых планет `R`, SU | 1.4 … 3.0 | 0.012 … 0.07 (Ice 0.07; Gas 0.24 — не сажается) |
| `R` в км HUD (`DisplayKmPerSu`) | 140 … 300 (×100) | 6 000 … 35 000 (×500 000) |
| `DockRadius` | `R + 6` (7.4 … 9.0) | `R + 0.01` (0.022 … 0.035 у сажаемых) |
| `LandingApproachRadius = 40R` | 56 … 120 SU | 0.48 … 2.8 SU |
| `MaxSpeed` / суперкруиз | 220 / нет | 4 / 200 SU/с |
| `g₀` (игровая, `GForce`) | 9.80665 SU/с² | 1.0 SU/с² |
| `v_esc` у поверхности (1g, Oceanic) | ~7.4 SU/с | ~0.224 SU/с |

> Если Phase A делается **до** фазы S scale-plan, временно используются `DisplayKmPerSu = 100`,
> текущие радиусы и g₀; константы и тесты должны читать их из `SystemScale`/`LandingTuning`, а не
> хардкодить абсолютные SU. Рекомендуемый порядок: сначала Phase S scale-plan (геометрия/локальный
> фрейм/лимитер), затем Phase A посадки — иначе придётся дважды пересчитывать таблицы и golden.

### 1.4. Ориентир No Man's Sky: что именно создаёт «ощущение масштаба»

Разбор по ощущениям (без копирования реализации):

1. **Орбита:** планета — маленький цветной диск на фоне звёзд; скорость большая, HUD в орбитальных
   единицах. После импульса/сближения диск быстро растёт.
2. **Заход:** появляется подсказка посадки; корабль сам выравнивается и заходит по плавной дуге,
   камера наклоняется, планета перестаёт быть диском и становится **горизонтом** (кривизна уходит
   за нижний край кадра).
3. **Вход в атмосферу:** экран заливает цветом атмосферы (плазма/дымка/засветка), звёзды исчезают,
   небо меняет цвет от чёрного к голубому/оранжевому/зелёному (палитра планеты), набегают облака,
   появляется дымка у горизонта; HUD показывает высоту/скорость в местных единицах.
4. **Снижение:** рельеф «проявляется» из шума: сначала крупные пятна/хребты, затем горы, кратеры,
   площадка; работает параллакс и перспектива; скорость падает; камера слегка трясётся на входе и
   успокаивается на выравнивании.
5. **Касание:** пыль/струи двигателей, корабль опускается на площадку/землю, камера занимает
   положение «на месте»: виден горизонт, небо другого цвета, тени/облака; HUD — координаты/гравитация.
6. **Взлёт:** пыль, площадка уходит вниз, горизонт выгибается, небо темнеет, звёзды возвращаются,
   планета снова становится диском; переход бесшовный по ощущениям, хотя внутри движка это
   комбинация автопилота, стриминга LOD и подмены масштаба.

**Что берём:** структуру «маленький диск → заход → атмосферная засветка → горизонт → площадка →
взлёт», автоматический заход по `F`, смену единиц HUD, обязательную площадку/пыль, возврат диска
после взлёта, общую палитру планеты на всех этапах.

**Что не берём в MVP:** бесшовный полёт над всей планетой, высадку на ноги, сканирование флоры/фауны,
постройку баз, процедурные квесты на поверхности (это Phase B/C).

### 1.5. Референсы и существующие материалы

- `docs/references.md`: `Zylann/solar_system_demo` (MIT) — floating origin/origin shifting, полёт от
  поверхности до космоса, атмосферные шейдеры как идеи; `fbcosentino/godot-simplified-flightsim` (MIT) —
  нагрев; `roalyr/GDTLancer-legacy` (GPL-3.0) — только идеи UI/масштаба; SpaceEngine-шейдеры —
  только алгоритмические идеи (FBM, Rayleigh/Mie), не код.
- `docs/friendslop-plan.md`: 2–4 колобка на одном корабле; на первом этапе посадка отложена в пользу
  кооп-петли, но в перспективе «высадка колобка на планету» — естественное продолжение Phase C.
- `docs/gameplay-audit.md`: контракты `Delivery/Supply/Survey` уже завязаны на `DockCommand`; в MVP
  «Смена» посадка = стыковка у планеты; наш план сохраняет этот хук, но переводит его на момент
  касания (`LandingPhase.Landed`).
- `ROADMAP.md` P3: процедурные текстуры/атмосферы, переход орбита → атмосфера → низкий полёт,
  детерминированная spherical height function, посадка/взлёт без телепорта, первый посадочный регион,
  physics-тесты поверхности/escape velocity/топлива.

---

## 2. Опыт смены масштаба: стадии для Dark Space

### 2.1. Решение по MVP

- **MVP = посадка с видом из кокпита на процедурную площадку/рельеф** (без выхода на ноги, без
  свободного полёта над планетой, без ручного пилотирования на финальном участке). Игрок нажимает
  `F` в зоне захода, наблюдает 8-секундную последовательность, оказывается в кокпите на поверхности
  с видимым горизонтом, небом и локальной гравитацией; `F` — взлёт (4 с) обратно в орбиту.
- **Почему не on-foot:** в проекте нет персонажа, коллизий, анимаций, камеры от третьего лица и
  ввода движения; добавление «колобка» — отдельная L-фаза, и она не нужна для ощущения масштаба.
  Вид из кокпита после посадки уже даёт контраст «орбита → поверхность» и переиспользует `ShipHud`.
- **Почему автопилот, а не ручное снижение:** при `MaxSpeed = 4 SU/с` и радиусе планеты 0.012–0.025 SU
  ручной полёт до поверхности занимает доли секунды и требует коллизий/точной физики; NMS тоже
  включает посадочный автопилот. Автопилот — явная детерминированная последовательность ядра, а не
  скрытая физика; ручной финальный участок (навык/повреждения) — Phase B2.

### 2.2. Стадии

| Стадия | Где происходит | Что видит игрок | Ввод | HUD |
|---|---|---|---|---|
| **(a) Орбитальный заход** | `LandingPhase.Descent`, `Progress 0.00–0.25` (2.0 с), полоса O | Планета — маленький диск (2.87°), растёт до заполнения экрана; корабль доворачивается носом к центру планеты; пыль/звёзды ещё видны; на 100 км — вход в атмосферу. | `F` в радиусе `40R` от центра | `Цель: <планета> · <d> ед. → F: заход на посадку`; баннер `ЗАХОД НА ПОСАДКУ` / `<ПЛАНЕТА> · <d> ЕД.`; в конце `ВХОД В АТМОСФЕРУ` / `ВЫСОТА 100.0 КМ` |
| **(b) Вход в атмосферу** | `Progress 0.25–0.50` (2.0 с), O → A на `Entry u = 0.18`, затем A | Планета/орбитальная сцена сменяется локальной атмосферной; вокруг гари/плазмы оверлей, звёзды гаснут, небо окрашивается в цвет атмосферы планеты, появляется горизонт и дымка; облачный слой/засветка; камера наклонена вниз, затем выравнивается; тряска. | нет (ввод игнорируется) | `ВХОД В АТМОСФЕРУ`; альтиметр `ВЫСОТА 100.0 → 25.0 КМ`; предупреждение `ПЕРЕГРЕВ ОБШИВКИ`, если `EntryHeat > 0.7` |
| **(c) Снижение** | `Progress 0.50–0.8125` (2.5 с), полоса A | Высота 25 → 1.5 км; горизонт сходится, рельеф/хребты/кратеры/вода укрупняются из шума; площадка (огни, ровный диск) проявляется из рельефа; камера плавно опускается к кромке земли; FOV сужается 72° → 66°; туман редеет. | нет | `СНИЖЕНИЕ`; `ВЫСОТА 25.0 → 1.5 КМ`; подсказка `ПЛОЩАДКА: <КООРДИНАТЫ>` / тип сайта |
| **(d) Выравнивание и касание** | `Progress 0.8125–1.00` (1.5 с), A → L | Высота 1.5 → 0 км; пыль/струи, камера доезжает до глаза пилота (2 м), горизонт на уровне глаз, небо/солнце планеты, огни площадки; тряска затухает; в конце — `Landed`. | нет | `ВЫРАВНИВАНИЕ` / `ВЫСОТА 0.4 КМ`; при касании — `ПОСАДКА НА <ПЛАНЕТА>` / `ШИРОТА … · ДОЛГОТА … · <g> G · <T>°C`, затем подсказка `F — взлёт` |
| **(e) Взлёт** | `LandingPhase.Takeoff`, `Progress 0.00–1.00` (4.0 с): `Liftoff 1.0 → Ascent 1.5 → Exit 1.5` | Пыль, площадка уходит вниз; 1.5 → 100 км; смена A → O на `Exit` (засветка/облако маскирует), планета уменьшается с заполняющей экран до диска 2.87°; возврат к обычной кабине, пыль/звёзды снова видны. | `F` на поверхности (если `Fuel >= 2.5`) | `ВЗЛЁТ` / `ОТРЫВ ОТ ПОВЕРХНОСТИ`; `ВЫХОД НА ОРБИТУ` / `ВЫСОТА 25.0 КМ`; `КУРС НА ОРБИТУ`; после завершения тост `ВЫХОД НА ОРБИТУ` |

### 2.3. Таймлайн и профиль высоты (целевые числа)

Последовательность посадки — **8.0 с = 480 тиков при 1/60** (и 240 тиков при 1/30; фазы определяются
по секундам, а не по числу кадров):

| Субфаза | Интервал, с | Длительность, с | Доля `Progress` | Высота HUD (км) | Что происходит в ядре/представлении |
|---|---:|---:|---:|---:|---|
| Approach (заход) | 0.0–2.0 | 2.0 | 0.00–0.25 | `h0` (в «ЕД.») → 100.0 | Выравнивание по радиусу сайта, сближение с планетой; O-полоса |
| Entry (вход) | 2.0–4.0 | 2.0 | 0.25–0.50 | 100.0 → 25.0 | Нагрев/засветка; O → A на `u = 0.18` (t ≈ 2.36 с); звёзды гаснут, небо/горизонт |
| Descent (снижение) | 4.0–6.5 | 2.5 | 0.50–0.8125 | 25.0 → 1.5 | Рельеф/площадка/дымка; A-полоса; в районе t ≈ 5.3 с — `ВЫСОТА 12.4 КМ` |
| Touchdown (касание) | 6.5–8.0 | 1.5 | 0.8125–1.00 | 1.5 → 0.0 | Пыль, камера к глазу 2 м, `Landed` на `Progress = 1` |
| — `Landed` | 8.0+ | — | 1.0 | 0.0 | Кокпит на поверхности; `DockedBodyIndex = тело`, корабль следует за орбитой планеты |

Взлёт — **4.0 с = 240 тиков при 1/60**:

| Субфаза | Интервал, с | Длительность, с | Доля `Progress` | Высота HUD (км) |
|---|---:|---:|---:|---:|
| Liftoff | 0.0–1.0 | 1.0 | 0.00–0.25 | 0.0 → 1.5 |
| Ascent | 1.0–2.5 | 1.5 | 0.25–0.625 | 1.5 → 100.0 |
| Exit | 2.5–4.0 | 1.5 | 0.625–1.00 | 100.0 → `39R` (центр `40R`), A → O в начале Exit |

Формула высоты внутри каждой субфазы — **кубический smoothstep** `s(u) = u²(3 − 2u)`:

```
hEntry   = min(h0, 100 км / DisplayKmPerSu)
hDescent = min(hEntry, 25 км / DisplayKmPerSu)
hFlare   = min(hDescent, 1.5 км / DisplayKmPerSu)

Approach:  h = lerp(h0,       hEntry,   smooth(u)), u = t / 2.0
Entry:     h = lerp(hEntry,   hDescent, smooth(u)), u = (t − 2.0) / 2.0
Descent:   h = lerp(hDescent, hFlare,   smooth(u)), u = (t − 4.0) / 2.5
Touchdown: h = lerp(hFlare,   0,        smooth(u)), u = (t − 6.5) / 1.5
```

Свойства: `dh/dt = 0` на стыках субфаз (нет рывков камеры), высота монотонно не возрастает, при
`t = 8.0` ровно 0. Если игрок нажал `F` уже ниже 100 км, `hEntry = h0` (фаза Approach удерживает
высоту 2 с, выравниваясь по сайту), `Entry` может быть нулевой по высоте, а `Descent`/`Touchdown`
отрабатывают от фактической высоты; это сохраняет фиксированный таймлайн и детерминизм.

Числовой пример для океанической планеты (`R = 0.025 SU`, вариант C, `DisplayKmPerSu = 500 000`,
старт с `40R`): `h0 = 39R = 0.975 SU`. Вход в атмосферу — `t = 2.0 с`, высота 100 км; переключение
полос — `t ≈ 2.36 с` (≈ 93.6 км); `ВЫСОТА 12.4 КМ` — `t ≈ 5.3 с`; касание — `t = 8.0 с`.
В орбитальной полосе (`t < 2.0 с` и `h > 100 км`) HUD показывает `ДИСТАНЦИЯ <d> ЕД.`, а не км; после
пересечения 100 км — `ВЫСОТА <h> КМ`. Это и есть требуемая смена единиц SU → км.

### 2.4. Ввод и состояние игрока

- `F` в полёте (нет активной последовательности, не на станции): отправляет `DockCommand`.
- `F` на поверхности (`Landed`): отправляет `TakeOffCommand`.
- Во время `Descent`/`Takeoff` ввод полёта игнорируется (см. §3.1); `Esc` (меню/варп), `C` (ПК),
  `H` (путеводитель) можно оставить, но `Tab`/`T`/`G`/`M`/`Shift`/`Ctrl` не должны менять состояние.
- `SystemFlightView` при отправке `DockCommand`/`TakeOffCommand` вызывает `ReleaseFlightControls()`
  (шлёт нулевые `MoveCommand`/`RotateCommand`, сбрасывает `_thrustLevel`, `_mouseRotation`), чтобы
  зажатый `Shift` не «выстрелил» тягой сразу после касания/выхода на орбиту.
- Ошибки не молчат: отклонённая команда должна давать причину в HUD (см. §7.1). В ядре отказ — это
  отсутствие смены состояния; для UI нужен либо отдельный `Notice`-хук, либо детерминированный
  `LastRejectReason` в снимке; в MVP достаточно проверять условие в представлении по снимку и
  показывать подсказку до нажатия (кнопка/подсказка неактивна, если топлива мало), а в ядре — тесты
  на отказ. Для сети/кооператива позже добавить `Notice` в снимок (Phase B).

---

## 3. Core vs Presentation

### 3.1. Детерминированное ядро

#### 3.1.1. Команды и состояние

- `DockCommand` остаётся командой «посадка на выбранную планету», но теперь **запускает**
  последовательность `LandingPhase.Descent`, а не ставит `DockedBodyIndex` мгновенно.
- Новая `TakeOffCommand(int PlayerId, long Sequence)` (+ `CommandType.TakeOff`, ветка в `CommandCodec`)
  запускает `LandingPhase.Takeoff` с `Landed`.
- `LandingPhase`: `None`, `Descent`, `Landed`, `Takeoff`.
- `DockedBodyIndex` сохраняет смысл «планета, на которой корабль стоит» и выставляется **только в момент
  касания** (`Landed`); во время `Descent`/`Takeoff` он равен `-1` (физика не интегрируется, но это не
  «стыковка»). `DockedStation` во время посадки/на поверхности всегда `false`.
- Внутренние поля `WorldSimulation.Landing.cs`: `_landingPhase`, `_landingBodyIndex`, `_landingElapsed`,
  `_landingStartClearanceSu`, `_landingStartDir`, `_landingSiteDir`, `_landingSite`,
  `_landingInitialOrientation`, `_landingNadirOrientation`, `_landingLandedOrientation`.
- `Advance(dt)`: при `Descent`/`Takeoff` вызывает `AdvanceLanding(dt)` вместо `IntegratePhysics`;
  `Landed` следует существующему `UpdateDockedPosition` (после инкремента `SimTime`). `StepComputer()`
  продолжает работать (скорость 0, `DOCKED = 0`), `Tick`/`SimTime` идут как обычно.
- Во время `Descent`/`Takeoff` команды `Move`, `Rotate`, `SetTarget`, `Dock`, `DockStation`, `Jump`,
  `TakeOff` игнорируются (кроме `Chat`/`Computer*`, не влияющих на посадку). В `Landed` игнорируются
  `Move`, `Rotate`, `Dock`, `DockStation`, `SetTarget`; `Jump` уже запрещён `DockedBodyIndex >= 0`.
  `TakeOffCommand` валиден только в `Landed` при `Fuel >= TakeoffFuelCost`.
- `SetCurrentSystem`, `InitializeShip` сбрасывают все поля посадки. `RestoreState`/сохранение (см.
  `docs/unification-plan.md`) должны сохранять и восстанавливать поля посадки, включая ориентации и
  `_landingElapsed` — иначе загрузка посреди снижения сломает детерминизм.

#### 3.1.2. Условия старта посадки (`ApplyDock`)

1. `!Destroyed`, `_landingPhase == None`, `DockedBodyIndex < 0`, `!DockedStation`.
2. `TargetBodyIndex` валиден; тело — не газовый гигант (`LandingSiteGenerator.IsLandable`).
3. Топливо: `Fuel + 1e-9 >= LandingFuelCost + TakeoffFuelCost` (= 4.0). Списывается сразу
   `LandingFuelCost = 1.5`; остаток `>= 2.5` гарантирует взлёт (в MVP на поверхности негде заправиться).
4. Расстояние до центра планеты `distance <= LandingApproachRadius(bodyIndex) = 40 · R`.
   Это шире старого `DockRadius`; подсказка `F` показывается именно в этой зоне. Скорость и угол
   подхода **не проверяются** — доступность важнее; относительная скорость не мешает, потому что
   автопилот всё равно обнуляет кинематику и ведёт по рельсу. (Если позже понадобится «сложный» режим,
   добавьте флаг/условие отдельно, не ломая MVP.)
5. Отказ при любом из пунктов: состояние не меняется, топливо не списывается.
6. Реализация старта:
   - `bodyPos = SystemModel.BodyPosition(bodyIndex, SimTime)`;
   - `approachDir = (_position - bodyPos).Normalized()` (при нулевой длине — `ShipAxes.Up`);
   - `site = LandingSiteGenerator.Resolve(body, approachDir)`;
   - `h0 = max(0, |position − bodyPos| − R − site.ElevationSu)`;
   - `ResetKinematics()`, `_landingPhase = Descent`, `_landingElapsed = 0`, `_landingBodyIndex = bodyIndex`,
     `_landingStartDir = approachDir`, `_landingSite = site`, `_landingSiteDir = site.Direction`,
     `_landingStartClearanceSu = h0`, `Fuel -= LandingFuelCost`;
   - запомнить `_landingInitialOrientation = _orientation`;
   - вычислить `_landingNadirOrientation = LookRotation(forward: −site.Direction, up: касательный
     «север/прогрейд» в плоскости сайта)` и `_landingLandedOrientation = LookRotation(forward:
     site.Heading, up: site.Direction)`.

#### 3.1.3. Ведение последовательности (`AdvanceLanding`)

- `t = _landingElapsed` после прибавления `dt` (накопление в `double`; переключение фаз по
  `t >= граница − 1e-12`).
- `sample = LandingProfile.SampleDescent(t, _landingStartClearanceSu, R, planet.Type)`:
  `AltitudeSu`, `AltitudeKm`, `EntryHeat`, `Subphase`, `Progress = t / 8.0`.
- Направление радиуса: во время Approach (0–2 с) плавно (smoothstep) поворачивается от
  `_landingStartDir` к `_landingSiteDir` в плоскости сайта; после 2 с — `_landingSiteDir`.
- `_position = bodyPos + dir · (R + site.ElevationSu + AltitudeSu)` — корабль на рельсе над сайтом;
  `_velocity = 0`, `_speed = 0`, `_angularVelocity = 0`, `_gForce = 0`, `_thrustCommand = 0`,
  `_rotationCommand = 0`.
- Ориентация (для снимка/камеры): Approach и Entry — `Slerp(initial, nadir, smooth(t / 2))`; после
  Entry — `Slerp(nadir, landed, smooth((t − 2.0) / 6.0))`. В `Landed` — `_landingLandedOrientation`.
- `EntryHeat = AtmosphereFactor(planet.Type) · bump(EntryU)`, где
  `bump(u) = smoothstep(0, 0.22, u) · (1 − smoothstep(0.55, 1.0, u))` при `hEntry > hDescent`, иначе 0.
  Значения `AtmosphereFactor`: Oceanic/Jungle 0.8, Toxic 0.9, Volcanic 0.7, Exotic 0.65, Radioactive 0.6,
  Desert 0.45, Rocky 0.35, Ice 0.25, GasGiant 1.0 (не сажается). `EntryHeat` — компонента визуала/логики
  в `[0, 1]`, не урон (урона в MVP нет).
- При `t >= 8.0` → `CompleteLanding()`:
  - `_landingElapsed = 8.0`; `_landingPhase = Landed`; `DockedBodyIndex = _landingBodyIndex`;
    `DockedStation = false`; `_dockOffset = _landingSiteDir · (R + site.ElevationSu)`;
    `_position = bodyPos + _dockOffset` (далее `UpdateDockedPosition` после инкремента `SimTime`
    продолжит движение вместе с планетой); `_orientation = _landingLandedOrientation`;
    `_velocity/_speed/_angularVelocity/_gForce/_thrustCommand/_rotationCommand = 0`.
  - Субфаза `Touchdown`, `Progress = 1`, `AltitudeKm = 0`, `EntryHeat = 0`.
- `Landed`: как раньше для стыковки с телом — физика пропускается, позиция следует за орбитой планеты.

#### 3.1.4. Взлёт (`TakeOffCommand` → `ApplyTakeOff`)

- Валиден только при `_landingPhase == Landed`, `DockedBodyIndex == _landingBodyIndex`,
  `Fuel + 1e-9 >= TakeoffFuelCost` (2.5). Иначе — отказ без изменений.
- Списать `TakeoffFuelCost`; `_landingPhase = Takeoff`; `_landingElapsed = 0`;
  `DockedBodyIndex = -1`; `_dockOffset = Zero`; кинематика обнуляется.
- `LandingProfile.SampleTakeoff(t, R, planet.Type)`:
  `t ∈ [0, 1.0)` — `Liftoff`: 0 → 1.5 км; `[1.0, 2.5)` — `Ascent`: 1.5 → 100 км;
  `[2.5, 4.0]` — `Exit`: 100 км → 39R (высота над поверхностью; центр `40R`), `Progress = t / 4.0`.
  `EntryHeat = 0`.
- Позиция: `_position = bodyPos + _landingSiteDir · (R + site.ElevationSu + AltitudeSu)`; ориентация —
  `_landingLandedOrientation` (или плавный доворот к ней); скорость/G/тяга — нули.
- При `t >= 4.0` → `CompleteTakeOff()`: `_landingPhase = None`, `_landingBodyIndex = -1`,
  `_landingSite = default`, `_landingElapsed = 0`; `_position = bodyPos + _landingSiteDir · (40R)`;
  `_orientation = _landingLandedOrientation` (нос по горизонту сайта); `_velocity = 0`, `_speed = 0`,
  `_angularVelocity = 0`, `_gForce = 0`, `_dockOffset = Zero`, `DockedBodyIndex = -1`, `DockedStation = false`.
  Со следующего тика работает обычная физика (как после спавна/отстыковки: относительная скорость
  нулевая; в `Newtonian` без гравитации планет — свободный полёт).
- Почему Exit выходит на `40R`, а не на `DockRadius`: `40R` — та же точка, где начинается заход;
  диск планеты снова 2.87°, что замыкает ощущение «маленький диск → поверхность → маленький диск».
  `DockRadius` (`R + margin`) остаётся для станции/контрактов/старых проверок и в посадке не участвует.

#### 3.1.5. Сайт посадки и поверхность

`LandingSiteGenerator.Resolve(SystemBody body, Vector3D approachDirection)` — чистая детерминированная
функция от `body.Planet.Seed` и направления подхода (не от `SimTime`, не от `WorldSeed` напрямую —
сид планеты уже включает мир/систему/индекс):

1. `lat = asin(clamp(dir.Z, −1, 1))` в градусах, `lon = atan2(dir.Y, dir.X)` в градусах;
   при `|lat| ≈ 90°` `lon = 0`.
2. Квантование на сетку `0.5°`: `latCell = clamp(Quantize(lat, 0.5), −90, 90)`,
   `lonCell = Wrap(Quantize(lon, 0.5), −180, 180)`, где `Quantize(v, g) = Floor(v / g + 0.5) · g`
   (детерминированное округление полувверх; не `Math.Round` с банковским правилом). Один и тот же
   участок поверхности всегда даёт один и тот же сайт независимо от времени/скорости подхода.
3. `siteSeed = SeedHelper.Combine(body.Planet.Seed, "landing-site", (ulong)latKey, (ulong)lonKey)`
   (ключи — целые числа ячеек, чтобы не зависеть от форматирования double).
4. Поиск сухой ячейки: если планета водная (`Oceanic`, `Jungle`, либо `HasWater`-тип), сайт не должен
   попасть в океан: проверяются детерминированные соседние ячейки (до 24 попыток, смещения по
   спирали от `siteSeed`), пока `PlanetTerrain.Elevation01 >= 0.62`; если суши нет — сайт-платформа
   над водой (`LandingSiteKind.Pad`, высота = порог 0.62). Для остальных типов берётся первая ячейка.
5. `Elevation01` → `ElevationSu = Elevation01 · (0.35 км / DisplayKmPerSu)` — рельеф 0…350 м
   (над уровнем отсчёта), `ElevationSu` входит в радиус посадки `R + ElevationSu`.
6. `HeadingDeg` — детерминированный угол из `siteSeed` (например, `(siteSeed >> 11) % 360`), задаёт
   ориентацию площадки/корабля на поверхности; `Direction` — единичный вектор из `(latCell, lonCell)`.
7. `Kind`: в MVP всегда `OpenGround` (визуальная площадка рисуется презентацией); в Phase B
   `Pad/Outpost/City/WaterPlatform` — по близости поселений/инфраструктуры.

`PlanetTerrain` (`src/Core/Systems/Planets/PlanetTerrain.cs`) — детерминированная сферическая функция
высоты, общая для ядра и презентации:

```
Elevation01(PlanetData planet, Vector3D unitDir) -> double  // 0..1, FBM 4 октавы + ridged, хеш-решётка
HeightSu(SystemBody body, Vector3D unitDir) -> double       // Elevation01 * 0.35 / DisplayKmPerSu
SurfaceRadiusSu(SystemBody body, Vector3D unitDir) -> double // R + HeightSu
```

Требования: только целочисленный хеш (uint/ulong mix) + трилинейная интерполяция/сглаживание, без
`System.Random`, без `Math.Sin`-хаков; нулевой/нефинитный `unitDir` → fallback `(0,0,1)`; результат
конечен и клампится в `[0,1]`; одинаков на всех платформах в пределах double-арифметики (тригонометрия
в `Elevation01` не используется). Презентация вызывает `HeightSu` для вершин патча — это единственный
источник рельефа, дублирования шума в GDShader нет (шейдер только красит вершины и добавляет дымку).

`PlanetDynamics` (`src/Core/Systems/Planets/PlanetDynamics.cs`) — гравитация планеты, связанная с
`PlanetData.Gravity`:

```
SurfaceGravity(body) = GForce.StandardGravity * body.Planet.Gravity   // игровая g₀, не Astro.StandardGravity
Mu(body)             = SurfaceGravity(body) * R²
CircularSpeed(body)  = sqrt(Mu / R)
EscapeSpeed(body)    = sqrt(2 Mu / R)
```

Под вариантом C (`g₀ = 1.0`): Oceanic R = 0.025, g = 1.0 → `μ = 0.000625 SU³/с²`, `v_circ = 0.158 SU/с`,
`v_esc = 0.224 SU/с`; Rocky R = 0.012 → `μ = 0.000144`, `v_esc = 0.155`; Ice R = 0.07 → `μ = 0.0049`,
`v_esc = 0.374`; Gas R = 0.24, g = 2.2 → `μ = 0.1267`, `v_esc = 1.028` (не сажается). В текущем коде
(`g₀ = 9.80665`, R = 1.4–2.8) значения на 1–2 порядка больше — формула одна, меняется только g₀ и R.
В Phase A `Mu`/`EscapeSpeed` используются для HUD/тестов/взлётной точки; в общий `Newtonian`-интегратор
гравитация планет **не добавляется** (это изменило бы golden и орбитальную физику; Phase C).

#### 3.1.6. Снимок, digest, сохранение

В `SimulationSnapshot` добавляется последним полем:

```csharp
public sealed record LandingSnapshot(
    LandingPhase Phase,          // None/Descent/Landed/Takeoff
    int BodyIndex,               // -1 в None; иначе индекс планеты
    double Progress,             // 0 в None; 0..1 в Descent/Takeoff; 1 в Landed
    double AltitudeKm,           // высота в км HUD (0 в None/Landed); 6 знаков = 1 мм
    double EntryHeat,            // 0..1
    double SiteLatitudeDeg,
    double SiteLongitudeDeg,
    double SiteHeadingDeg,
    LandingSiteKind SiteKind,
    ulong SiteSeed);
```

- `AltitudeKm` хранится в км HUD намеренно: при `SnapshotDigest.DecimalPlaces = 6` хранение высоты в SU
  под вариантом C (1.5 км = 0.000003 SU) квантовало бы её шагом 0.5 км и ломало golden/UI-точность.
  В км 6 знаков — миллиметры. `Progress` и `EntryHeat` — без потерь. В `Inactive` все поля нулевые,
  `BodyIndex = -1`.
- Инварианты: `Landed` ⇒ `DockedBodyIndex == BodyIndex >= 0`, `DockedStation == false`, `Progress == 1`,
  `AltitudeKm == 0`, `EntryHeat == 0`, скорость/G = 0; `Descent/Takeoff` ⇒ `DockedBodyIndex == -1`,
  `DockedStation == false`, `BodyIndex >= 0`, `0 <= Progress <= 1`, `AltitudeKm >= 0`, `EntryHeat ∈ [0,1]`;
  `None` ⇒ `DockedBodyIndex` может быть `-1` или станцией, `BodyIndex == -1`.
- `SnapshotDigest.FormatVersion` повышается. Если supercruise (`docs/scale-physics-plan.md`) и посадка
  входят в один релиз — одна новая версия `darkspace-snapshot-v4` с полями `Supercruise` и `Landing`;
  если supercruise уже влит с v4 — посадка даёт `v5`. В любом случае это осознанное изменение схемы:
  старый golden `b3c26…` (или уже полученный golden scale-плана) пересматривается вручную: сначала
  сравнить состояния до/после (в golden-сценарии посадка не вызывается, поэтому физика/топливо/ВМ
  должны совпасть, а измениться должен только набор полей `Landing` со значениями `None`), затем
  зафиксировать новый литеральный hash в тесте и `docs/simulation-replay.md`. Автогенерация hash при
  падении теста запрещена (`darkspace-replay` skill).
- Сохранение (`WorldSimulationState`/`SaveGameMapper` из `docs/unification-plan.md`): добавить
  `LandingPhase`, `LandingBodyIndex`, `LandingElapsed`, `LandingStartClearanceSu`, `LandingStartDir`,
  `LandingSiteDir`, `LandingSite` (lat/lon/heading/elevation/seed/kind) и три ориентации. Загрузка
  посреди `Descent`/`Takeoff` продолжает таймлайн с того же тика; загрузка в `Landed` восстанавливает
  `DockedBodyIndex`, `_dockOffset`, сайт и ориентацию.

#### 3.1.7. Контракты и будущие хуки

- В `docs/gameplay-audit.md` контракты `Delivery`/`Supply`/`Survey` реагируют на `DockCommand`.
  Теперь `DockCommand` только запускает снижение; прогресс контракта должен засчитываться при
  **касании** (`LandingPhase == Landed`, `Landing.BodyIndex == target`), а `Supply` списывает товар
  там же. `Survey` может выполняться и в зоне `DockRadius × 4`, и на поверхности (после касания).
- Точка расширения в ядре: в `CompleteLanding()` (или сразу после смены фазы) вызываетcя
  детерминированный хук `OnLanded(bodyIndex, site)`; конкретная система контрактов/миссий появится
  по `gameplay-audit.md` и не входит в Phase A. В UI трекер контракта читает `s.Landing`.

### 3.2. Представление

#### 3.2.1. Три полосы масштаба и камера

| Полоса | Когда | Система координат | Камера | Near / Far | Что рендерится |
|---|---|---|---|---|---|
| **O — орбитальная** | Обычный полёт; `Descent` Approach и начало Entry до `Entry u = 0.18` | SU, floating origin: корабль в 0, тела — `ToGodot(bodyPos − ship)` (вычитание в `double` до `float`) | Камера кокпита; во время захода нос доворачивается к центру планеты (по `s.Orientation`), FOV 78 → 72 | В обычном полёте — по scale-плану (dynamic near); в заходе: `near = clamp(0.02·clearance, 4e-6, 0.05 SU)`, `far = clamp(centerDist + 4R + stationOrbitRadius, 0.05, 40000)`; прочие тела/звезда на 2.4 с скрываются, небо остаётся | Звезда/планеты/станция; целевая планета — `SphereMesh` R с `planet_surface.gdshader` (сид = `PlanetData.Seed`) и ореолом по `PlanetData`/типу |
| **A — атмосферная** | `Entry u >= 0.18` … конец `Touchdown`; `Takeoff` Liftoff/Ascent | Локальные **км** вокруг сайта: `x` — восток, `y` — вверх, `z` — юг (север = −Z); начало координат — точка сайта на поверхности | Камера в локальной сцене: `y = 0.002 + AltitudeKm` (0.002 км = 2 м — глаз пилота), наклон вниз 25° на входе → 8° на снижении → 4° на площадке; FOV 72 → 66; тряска ±0.15° × EntryHeat; плавное экспоненциальное сглаживание | Высоко (> 10 км): `near = 0.05`, `far = 1.2·capRadiusKm` (≈ 1500–3600 км); низко (1.5–10 км): `near = 0.002`, `far = 150`; у земли: см. L | Локальный heightfield-патч (20 колец × 32 сегмента), площадка, `planet_sky.gdshader` sky, `landing_overlay` |
| **L — поверхность** | `Touchdown` конец / `Landed` / начало `Takeoff` до отрыва | Те же локальные км, камера на месте | Глаз 0.002 км над площадкой; взгляд по горизонту (наклон −4°); FOV 70; при желании — ограниченный обзор мышью (±75° рыскание, −25°…+20° тангаж) только как презентация, без изменения `s.Orientation` | `near = 0.0005 км` (0.5 м), `far = 40 км`; туман полный к 30 км | Тот же патч/площадка/небо; HUD земли |

Почему локальные **км**, а не SU: при `DisplayKmPerSu = 500 000` (вариант C) один SU — полмиллиона
километров; сцена поверхности в SU имела бы размеры 1e-6…1e-3 и требовала бы near 1e-9, что убивает
точность float/depth. Локальные км дают обычные числа (R = 6000…35000 км, глаз 0.002 км, патч до
~3000 км), а `float` в Godot точен на дистанциях до тысяч км с запасом. Core при этом остаётся в SU;
преобразование `km = su · DisplayKmPerSu` — только на границе presentation. Floating origin: в O —
корабль в нуле; в A/L — сайт в нуле (корабль не хранит мировых координат в сцене).

#### 3.2.2. Орбитальная полоса (O)

- Целевая планета использует тот же `planet_surface.gdshader`/`planet_atmosphere.gdshader`, но:
  - сид шейдера планеты = `(PlanetData.Seed % 1_000_000) / 1_000_000.0` (как в меню), а не
    `WorldSeed % 7919 + i·13.37`; вынести общий `PlanetVisuals.ApplyTo(ShaderMaterial, PlanetData)`,
    чтобы меню/полёт/карта/посадка давали одинаковый рисунок;
  - атмосферный ореол добавлять не только по `HasWater || Clouds > 0.15`, а по наличию атмосферы у
    типа (все, кроме, возможно, безвоздушных — в `PlanetData` нет отдельного флага; использовать
    `AtmosphereFactor > 0.2` или тип), с интенсивностью от `AtmosphereFactor`.
- Во время захода `ApplyDock` корабль на рельсе; `UpdatePlanets` уже двигает планету относительно
  корабля. Камера смотрит по `s.Orientation` (в Approach/Entry ядро доворачивает нос к центру планеты).
- Ограничение дальности в заходе: чтобы не получить z-fighting/огромный near/far, на время захода
  скрываем (или не обновляем) звезду, станцию и прочие планеты за пределами `far`; небо (sky shader)
  остаётся и даёт звёзды. После выхода на орбиту всё возвращается.
- На дистанции 40R (диск 2.87°) планета выглядит как маленькая цветная точка/диск; к 8R — 14.36°;
  к 100 км над поверхностью (Entry) — 159–175° по диаметру, то есть полностью заполняет кадр 78°.
  Рост непрерывный, без LOD-подмен: одна и та же сфера с 48×24 сегментами.

#### 3.2.3. Атмосферная и поверхностная полоса (A/L)

**Локальный heightfield-патч** (`LandingTerrainBuilder.Build`):

- Центр — сайт; радиус патча `capRadiusKm = 1.15 · sqrt(2·R_km·100 + 100²)`, где `R_km = R · DisplayKmPerSu`,
  100 км — высота входа. Примеры (вариант C): Rocky R_km=6000 → горизонт на 100 км ≈ 1100 км, cap ≈ 1265 км;
  Oceanic 12 500 → 1585 / 1823 км; Ice 35 000 → 2648 / 3045 км. Ограничить cap сверху 3500 км.
- Сетка: 21 кольцо с радиусами `r_i = min(0.004 км · 2^i, capRadiusKm)` (0.004 км = 4 м, далее ×2 до
  ~2000–3000 км) × 32 угловых сегмента; центр — треугольный веер. Итого ~700 вершин / ~1.3k
  треугольников. Это сознательно низкополигонально (PS1): на 320×240 эффективного разрешения
  крупные треугольники читаются как стиль, а не как баг.
- Для каждого кольца/угла: локальное направление `s` (км) и азимут → единичный вектор на сфере через
  касательный базис сайта; `Elevation01 = PlanetTerrain.Elevation01(planet, dir)`;
  `hKm = ElevationKm − siteElevationKm` (высота относительно площадки). Точная сферическая проекция:
  `θ = s / R_km`, `y = (R_km + hKm)·cos θ − R_km`, `horiz = (R_km + hKm)·sin θ`, локальные
  `(x, z) = horiz · (cos α, −sin α)` (север = −Z). Так кривизна планеты реально входит в геометрию:
  на R_km = 12 500 горизонт на высоте 100 км — 1585 км, на 1.5 км — 194 км, на 2 м — 7.1 км.
- Площадка: в радиусе 30 м (0.03 км) высота принудительно равна `siteElevationKm` (плоский диск),
  к 80 м (0.08 км) плавный блендинг к рельефу; отдельный низкополигональный меш площадки 24×24 м
  (тонкий бокс + 4 угловых маяка/огня, emissive `StandardMaterial3D`) с поворотом на `SiteHeadingDeg`.
- Цвета вершин: из `PlanetVisuals.Palette` по `Elevation01` и уклону (низменность → `Land`, высокогорье
  → `High`, вода/лёд → `Deep`/`Atmosphere`-оттенок, эмиссия для Volcanic/Toxic/Radioactive/Exotic).
  В `UV.x` можно положить `Elevation01`, в `UV.y` — маску эмиссии; шейдер `planet_terrain.gdshader`
  добавляет дымку и (опционально) лёгкий дизеринг/бандинг, но не генерирует рельеф.
- Построение патча — один раз при старте захода (в фазе Approach, до переключения полосы), в главном
  потоке: ~700 выборок `PlanetTerrain` (4 октавы) занимают доли миллисекунды; кэшировать последний
  сайт, чтобы взлёт не пересобирал сцену. Никаких перестроений mesh в `_Process`.

**Небо и свет** (`assets/shaders/planet_sky.gdshader`, `sky`):

- Uniforms: `zenith_color`, `horizon_color` (из `palette.Atmosphere`/`High`/`Land`), `sun_color`
  (`PlanetVisuals.Star`), `sun_dir` (локальное направление на звезду в базисе сайта), `star_fade`
  (1 → 0 при входе), `cloud_amount`, `seed`, `daylight`.
- В Band O используется штатное небо (`space_sky`/`aurora_sky`). На переключении O → A
  `WorldEnvironment.Environment` заменяется на второй заранее созданный `Environment` (BGMode Sky,
  `planet_sky.gdshader`, ambient от цвета атмосферы, filmic) — без пересоздания `Sky` в кадре.
- День/ночь: `sun_dir.y` вычисляется из реального положения звезды относительно сайта в момент
  старта захода. Если сайт на ночной стороне (`sun_dir.y < 0.05`), небо тёмное, `star_fade = 1`
  (звёзды не гаснут), ambient/солнце приглушены, огни площадки включены, HUD может показать
  `НОЧНАЯ СТОРОНА`. Это честнее, чем всегда «день».
- Звёзды: в `planet_sky` — процедурное звёздное поле (2–3 слоя hash), умножаемое на `star_fade`;
  `star_fade = 1 − smoothstep(0.0, 0.55, EntryU)` — звёзды исчезают по мере входа.
- Облака: для `cloud_amount > 0` — 1–2 слоя FBM-полос у горизонта/в зените, цвет `color_cloud`,
  скорость/прозрачность растут на входе и падают при снижении; без текстур и без volumetric.

**Шейдер рельефа** (`assets/shaders/planet_terrain.gdshader`, spatial, unshaded):

- `COLOR` — альбедо вершины; `UV.x` — высота/шум, `UV.y` — эмиссия; normal — из геометрии (плоские
  грани или вершины).
- Освещение: `ambient + sun_color · max(dot(n, sun_dir), 0)` (солнце в локальном базисе; можно без
  `DirectionalLight3D` вообще, что дешевле под Compatibility).
- Дымка/горизонт: `fog = smoothstep(fog_start, fog_end, dist(camera, world_pos))`, `ALBEDO = mix(shaded,
  horizon_color, fog)`; `fog_start = 0.25·capRadiusKm`, `fog_end = 0.95·capRadiusKm` на высоте > 10 км;
  ниже 10 км — `fog_start = 0.2·farKm`, `fog_end = 0.8·farKm` (полный туман до края far). Внешнее
  кольцо патча полностью уходит в `horizon_color` — шва/обрыва не видно, даже когда камера на высоте
  100 км смотрит на горизонт.
- Эмиссия: `EMISSION`-подобная добавка (в unshaded — прямо в `ALBEDO`) `emissive_color · emissive_strength ·
  uv.y` для лавы/радиации/токсинов/экзотики.

**Оверлей перехода** (`assets/shaders/landing_overlay.gdshader` + `src/UI/Overlays/LandingOverlay.cs/.tscn`):

- `CanvasLayer` layer **80** (выше HUD layer 1, ниже `WarpOverlay` 90 и `Ps1Overlay` 100) — как и
  `WarpOverlay`, попадает под пикселизацию/дизер/скан-линии PS1.
- `canvas_item` с `hint_screen_texture` (как `ps1_postprocess.gdshader`), один полноэкранный проход.
  Uniforms: `heat` (0..1 — плазменные струи/радиальная засветка/хроматический сдвиг по краям),
  `wash` (0..1 — бело-голубая/цветная пелена, маскирующая смену полос), `dust` (0..1 — пыль/струи
  при касании/отрыве), `wash_color`, `aspect`, `resolution`.
- API по образцу `WarpOverlay`: `ApplyFrame(float heat, float wash, float dust, Color washColor)` и
  `HideOverlay()`; без собственного таймера (всё ведёт `LandingSceneView` из снимка/прогресса), чтобы
  картинка не зависела от FPS.
- Кривые (вычисляются в представлении из `Landing.Progress`/`Subphase`, не в ядре):
  - `EntryU ∈ [0,1]`: `heat = smoothstep(0, 0.22, EntryU) · (1 − smoothstep(0.6, 1, EntryU))`;
    `wash = smoothstep(0.10, 0.18, EntryU) · (1 − smoothstep(0.20, 0.34, EntryU))` — пик ровно на
    переключении O → A (`EntryU = 0.18`).
  - `Touchdown`: `dust = smoothstep(0.0, 0.4, touchdownU) · (1 − smoothstep(0.6, 1.0, touchdownU))` —
    пыль у площадки; одновременно камера опускается к глазу.
  - `Takeoff`: `dust` на Liftoff (0…0.25 Progress); `wash` на Exit (`Progress 0.625–0.70`) для маскировки
    A → O; `wash=0` к `Exit` середине, чтобы игрок видел уменьшающуюся планету.

#### 3.2.4. Бесшовность и маскировка переключений (без «попа»)

| Переключение | Момент | Что меняется | Маска |
|---|---|---|---|
| O → A | `Descent`, `Subphase == Entry`, `Entry u = 0.18` (t ≈ 2.36 с, высота ≈ 93.6 км) | Скрываются сфера планеты/звезда/станция/пыль, показывается локальный патч/небо/площадка; `WorldEnvironment` → атмосферный; камера из «взгляда вниз» в локальную с наклоном −25° | `wash ≈ 1` (плазма + дизер Байера) в течение ~0.2 с; `heat` уже высокий; переключение происходит в одном кадре под пиком |
| A → L | `Touchdown` (`Progress 0.8125 → 1.0`) | Ничего не подменяется: та же сцена/патч; камера непрерывно опускается с `hKm` до глаза 0.002 км; HUD меняет баннер на «ПОСАДКА НА …» | Пыль (`dust`) и плавная камера; `near/far` меняются динамически (fog скрывает край) |
| L → A (взлёт) | `Takeoff`, `Progress 0 → 0.625` | Та же сцена; камера поднимается 0 → 100 км; пыль на отрыве | `dust` на Liftoff; туман/небо без подмены |
| A → O (взлёт) | `Takeoff`, `Progress = 0.625` (начало Exit; высота 100 км) | Скрывается локальная сцена, возвращаются сфера планеты/звезда/станция/пыль, обычная орбитальная камера; ориентация к концу Exit — по горизонту (`_landingLandedOrientation`) | `wash` на `Exit 0.625–0.70`; затем планета видимо уменьшается с заполняющей экран до диска 2.87° к `40R` |

Дополнительно: в O-полосе во время захода `far` ограничен планетой (см. таблицу камер), поэтому
сфера и атмосферный ореол не z-fight'ят; в A/L `near/far` динамические, но край патча всегда за
`fog_end`, так что изменение `far` не даёт видимой границы.

#### 3.2.5. HUD и UI-копирайт

`ShipHud` дополняется:

- `public string BannerTitle`, `public string BannerSubtitle`, `public float BannerAlpha`;
  `DrawBanner` — по центру сверху (16 px / 11 px, моноширинный вид, тень 1 px, цвет: cyan для
  захода/снижения, amber для входа/выравнивания, green для посадки/взлёта; при `EntryHeat > 0.7`
  заголовок краснеет).
- Альтиметр: в A/L `DrawSpeed`/`DrawSystems` могут показывать `ВЫСОТА <км> КМ` и `G <LocalGravity>`;
  `_status` переключается из `SystemFlightView.UpdateHud`.
- Примеры строк (русский UI):

```
Цель: Аврора II  ·  0.74 ед.   → F: заход на посадку
Газовый гигант  ·  посадка невозможна
НУЖНО 4.0 ТОПЛИВА: ПОСАДКА 1.5 + ВЗЛЁТ 2.5
ЗАХОД НА ПОСАДКУ
АВРОРА II · 0.74 ЕД.
ВХОД В АТМОСФЕРУ
ВЫСОТА 100.0 КМ
ПЕРЕГРЕВ ОБШИВКИ
СНИЖЕНИЕ
ВЫСОТА 12.4 КМ
ВЫРАВНИВАНИЕ
ВЫСОТА 0.4 КМ
ПОСАДКА НА АВРОРА II
ШИРОТА 12.4° · ДОЛГОТА 37.8° · 1.0 G · +14°C
F — взлёт
ВЗЛЁТ
ОТРЫВ ОТ ПОВЕРХНОСТИ
ВЫХОД НА ОРБИТУ
ВЫСОТА 25.0 КМ
КУРС НА ОРБИТУ
ВЫХОД НА ОРБИТУ · АВРОРА II ПОЗАДИ
НЕДОСТАТОЧНО ТОПЛИВА ДЛЯ ВЗЛЁТА (НУЖНО 2.5)
```

- В обычном полёте `_targetInfo` показывает `→ F: заход на посадку` при
  `distance <= _model.LandingApproachRadius(TargetBodyIndex)` и `Landable`; для газового гиганта —
  `посадка невозможна`. В `Landed` — баннер посадки + подсказка `F — взлёт`; `_status` — координаты/
  гравитация/температура (можно оставить скорость/топливо, но в `Landed` `Скорость 0`).
- Подсказка `_help` внизу: обновить `F — посадка/взлёт`.
- `SystemMapOverlay` на время `Descent`/`Takeoff` не открывать по `Tab`; в `Landed` карта может
  открываться (корабль стоит на планете — карта показывает тело/сайт), но `SetTarget` в `Landed`
  игнорируется — лучше просто не менять цель до взлёта.

---

## 4. Масштаб, LOD и камера: привязка к реалистичному масштабу

### 4.1. Угловые размеры и пороги (вариант C)

| Точка траектории | Расстояние от центра | Угловой диаметр планеты (FOV 78°) | HUD |
|---|---:|---:|---|
| Старт захода (максимум) | `40R` (Oceanic 1.0 SU; Rocky 0.48; Ice 2.8) | `2·asin(1/40) = 2.87°` — маленький диск | `ДИСТАНЦИЯ 0.98 ЕД.` |
| Локальный фрейм scale-плана | `8R` (0.096…0.56 SU) | `2·asin(1/8) = 14.36°` | `ЕД.` |
| Вход в атмосферу (Entry) | `h = 100 км`: Oceanic 0.0002 SU (1.008R), Rocky 0.0167R | 159–175° — заполняет кадр | `ВЫСОТА 100.0 КМ` |
| Снижение | `h = 25 км` | — | `ВЫСОТА 25.0 КМ` |
| Выравнивание | `h = 1.5 км` | — | `ВЫСОТА 1.5 КМ` |
| Касание / `Landed` | `h = 0`, радиус `R + siteElev` | — | `ВЫСОТА 0.0 КМ` → `ПОСАДКА НА …` |
| Конец взлёта (Exit) | `40R` | снова 2.87° | `ЕД.` после завершения |

Высота горизонта на поверхности (вариант C, `R_km = R·500 000`):

| `R_km` (пример) | 100 км | 25 км | 1.5 км | 2 м (глаз) |
|---|---:|---:|---:|---:|
| Rocky 6 000 | 1 100 км | 549 км | 136 км | 4.9 км |
| Oceanic 12 500 | 1 585 км | 792 км | 194 км | 7.1 км |
| Ice 35 000 | 2 648 км | 1 324 км | 324 км | 11.8 км |

Именно это и продаёт масштаб: на 100 км виден горизонт в тысячах километров, на 1.5 км — в сотнях,
на земле — в единицах километров; одновременно HUD меняет единицы и числа.

### 4.2. Как обходим «игрушечный» масштаб без бесшовного 10⁹-диапазона

- **Орбитальная геометрия остаётся честной:** `R`, `40R`, орбиты, `SpeedLimitAt`, `Mu` — из
  `SystemScale`/`StarSystemModel`; в O-полосе никаких «нарисованных больше, чем есть» планет.
- **Автопилот сжимает время/пространство:** за 2 с Approach корабль проходит от `40R` до 100 км
  (в C — от 0.98 SU до 0.0002 SU), но это явная последовательность ядра (`LandingPhase`), а не
  скрытая телепортация: позиция/высота/прогресс в снимке, камера видит непрерывный рост диска.
- **Смена системы координат только на границе полос под маской:** O (SU) → A/L (локальные км).
  Внутри полосы всё непрерывно; маска (`wash`/пыль/дизеринг) скрывает 1 кадр смены рендерящейся
  сцены. Это тот же приём, что «вход в атмосферу» в NMS, только реализованный без стриминга.
- **LOD рельефа:** один низкополигональный патч с экспоненциальными кольцами (4 м → ~2000 км);
  детализация не «выпрыгивает» отдельными мешами, потому что вершин немного и они покрывают весь
  диапазон; разрешение вблизи даёт кольцо 4–32 м, вдали — 100–2000 км, а туман к краю уравнивает
  цвет с горизонтом. Если на 640×480 силуэт горизонта покажется слишком грубым, допустимо увеличить
  число угловых сегментов до 40 (20×40 = 800 вершин / ~1.6k треугольников) — бюджет позволяет.
- **Почему не один непрерывный zoom:** при `Near ≈ 4e-6 SU` и `Far = 40000 SU` отношение 10¹⁰;
  24-битный depth в Compatibility не переживёт z-fighting атмосферного ореола (смещение 5% R) даже
  при 48×24 сфере; плюс `float`-точность на 40 000 SU и «прыгающая» пыль. Полосы с динамическим
  near/far и локальным km-фреймом решают это без потери ощущения непрерывности.

### 4.3. Near/Far и floating origin: сводка

| Режим | Near | Far | Floating origin / точность |
|---|---|---|---|
| Обычный полёт (после scale-плана C) | dynamic `clamp(clearance·0.01, 0.0005, 0.05 SU)` (по scale-плану) | 40000 SU | `ToGodot(bodyPos − s.Position)` — вычитание в `double` до `float` |
| Заход (Descent, полоса O) | `clamp(0.02·clearance, 4e-6, 0.05 SU)` | `centerDist + 4R + stationOrbitRadius` (≈ 0.2…1.2 SU в C), clamp ≤ 40000 | Корабль в 0; дальние тела скрыты на время захода |
| Атмосфера, высоко (> 10 км) | 0.05 км | `1.2 · capRadiusKm` (≈ 1500…3600 км) | Сайт в 0, локальные км |
| Атмосфера, низко (1.5–10 км) | 0.002 км | 150 км | Сайт в 0 |
| Поверхность / Landed | 0.0005 км (0.5 м) | 40 км | Сайт в 0; `far`/fog скрывают край патча |
| Взлёт Exit (полоса O) | как заход | как заход | Возврат к кораблю в 0 |

В текущем коде до C `Near = 0.1`, `Far = 40000`, глаз `0.35 SU` — при реализации Phase A после
scale-плана эти значения уже будут заменены; в заходе всё равно используется отдельный динамический
near/far, чтобы не зависеть от финальных настроек обычного полёта.

---

## 5. Поэтапный план (S / M / L)

### 5.0. Phase A0 (S, опциональный «быстрый спасательный круг»)

Если 3D-патч/шейдеры не успевают к демо, допустим A0 **без 3D-рельефа**: в полосе A/L рисуется
2D-горизонт через `canvas_item`-шейдер (небо-градиент, солнце, 2–3 слоя силуэтов гор/кратера из FBM,
диск площадки, пыль) за HUD; O → A скрывается `WarpOverlay.Play(0.35f)` или `wash`-оверлеем.
Ядро, таймлайн, снимок, топливо, HUD и тесты — те же, что в Phase A. Это страховка; **рекомендуемый
MVP — A, а не A0**, потому что 3D-патч на ~1.3k треугольников в Compatibility реалистичен и даёт
настоящий горизонт/параллакс.

### 5.1. Phase A (M) — «Управляемая посадка» (рекомендуемый MVP)

**Цель:** `F` в зоне `40R` → 8-секундный заход с ростом планеты, атмосферной засветкой, сменой
единиц HUD, горизонтом и низкополигональным рельефом → `Landed` в кокпите на площадке; `F` → 4-секундный
взлёт обратно на `40R`. Всё детерминировано, с топливом, сайтом и тестами.

**Новые файлы Core:**

| Файл | Содержимое |
|---|---|
| `src/Core/Systems/Planets/LandingTuning.cs` | Константы: `ApproachRadiusFactor = 40.0`; `DisplayKmPerSu` (цель 500000; временно 100 до C); `EntryAltitudeKm = 100.0`; `DescentStartAltitudeKm = 25.0`; `FlareAltitudeKm = 1.5`; `ApproachSeconds = 2.0`; `EntrySeconds = 2.0`; `DescentSeconds = 2.5`; `TouchdownSeconds = 1.5`; `DescentTotalSeconds = 8.0`; `TakeoffLiftoffSeconds = 1.0`; `TakeoffAscentSeconds = 1.5`; `TakeoffExitSeconds = 1.5`; `TakeoffTotalSeconds = 4.0`; `LandingFuelCost = 1.5`; `TakeoffFuelCost = 2.5`; `SiteGridDegrees = 0.5`; `SiteDryThreshold = 0.62`; `SiteSearchAttempts = 24`; `ReliefKm = 0.35`; `PadFlattenRadiusKm = 0.03`; `PadBlendKm = 0.08`; `AtmosphereFactor(PlanetType)`. |
| `src/Core/Systems/Planets/LandingPhase.cs` | `enum LandingPhase { None, Descent, Landed, Takeoff }`; `enum LandingSubphase { None, Approach, Entry, Descent, Touchdown, Liftoff, Ascent, Exit }`; `enum LandingSiteKind { OpenGround, Pad, Outpost, City, WaterPlatform }`. |
| `src/Core/Systems/Planets/LandingProfile.cs` | `record struct LandingSample(LandingSubphase Subphase, double Progress, double AltitudeSu, double AltitudeKm, double EntryHeat)`; `SampleDescent(elapsedSeconds, startClearanceSu, radiusSu, planetType)`; `SampleTakeoff(elapsedSeconds, radiusSu, planetType)`; `Subphase(LandingPhase, progress)`; `EntryHeat`. |
| `src/Core/Systems/Planets/LandingSite.cs` | `record LandingSite(double LatitudeDeg, double LongitudeDeg, double HeadingDeg, double ElevationSu, ulong Seed, LandingSiteKind Kind, Vector3D Direction)`; `LandingSiteKind`. |
| `src/Core/Systems/Planets/LandingSiteGenerator.cs` | `bool IsLandable(PlanetData)`; `LandingSite Resolve(SystemBody, Vector3D approachDirection)`; `double ApproachRadiusSu(SystemBody) => 40·R`; квантование/сухая ячейка/поиск. |
| `src/Core/Systems/Planets/PlanetTerrain.cs` | `Elevation01(PlanetData, Vector3D unitDir)`, `HeightSu(SystemBody, Vector3D)`, `SurfaceRadiusSu`, `DirectionFromLatLon`, `LatLonFromDirection`; целочисленный FBM/ridged. |
| `src/Core/Systems/Planets/PlanetDynamics.cs` | `SurfaceGravity`, `Mu`, `CircularSpeed`, `EscapeSpeed` (через `GForce.StandardGravity·Planet.Gravity·R²`). |
| `src/Core/Simulation/LandingSnapshot.cs` | `record LandingSnapshot(...)` из §3.1.6 + `Inactive`. |
| `src/Core/Simulation/TakeOffCommand.cs` | `record TakeOffCommand(int PlayerId, long Sequence) : IGameCommand`, `CommandType.TakeOff`. |
| `src/Core/Simulation/WorldSimulation.Landing.cs` | `partial class WorldSimulation`: `LandingPhase`, `LandedBodyIndex` (удобный алиас `_landingBodyIndex`, в `Landed` равен `DockedBodyIndex`), `LandingSite? CurrentSite`; `ApplyDock`, `ApplyTakeOff`, `AdvanceLanding`, `CompleteLanding`, `CompleteTakeOff`, `ResetLanding`, `CaptureLanding`, `Slerp`-ориентации. |

**Правки существующих файлов Core:**

- `WorldSimulation.cs`: сделать `partial`; в `Advance` ветка `AdvanceLanding` вместо физики при
  `Descent/Takeoff`; `CaptureSnapshot` добавляет `Landing`; `ResetLanding` в `SetCurrentSystem` и
  `InitializeShip`; `Apply` → `case TakeOffCommand`; гварды в `ApplyMove`/`ApplySetTarget`/`ApplyDockStation`/
  `ApplyJump`/`ApplyBuy*` на время последовательности/поверхности; `DockedBodyIndex` ставится только
  в `CompleteLanding`.
- `SimulationSnapshot.cs`: последнее поле `LandingSnapshot Landing`.
- `SnapshotDigest.cs`: `FormatVersion` → `darkspace-snapshot-v4` (или v5, см. §3.1.6).
- `CommandType.cs`, `CommandCodec.cs`: `TakeOff` и сериализация `TakeOffCommand`.
- `StarSystemModel.cs`: `LandingApproachRadius(int bodyIndex) => Body(bodyIndex).Radius * 40.0`;
  (опционально) `BodyVelocity(int, double)` через `OrbitalMechanics.VelocityAt`.
- `OrbitalMechanics.cs`: аналитический `VelocityAt(OrbitData, double)` (нужен для тестов/будущего
  локального фрейма; в Phase A не обязателен, если взлёт выходит с нулевой скоростью).
- `Quaternion.cs`: `Slerp` и `LookRotation(forward, up)` (или `FromBasis`) для ориентаций рельса.
- `SystemScale.cs`: если scale-план ещё не влит — НЕ менять радиусы; вынести `LandingDisplayKmPerSu`
  и `SurfaceGravity`-константу согласованно с `GForce.StandardGravity`.

**Новые файлы Presentation:**

| Файл | Содержимое |
|---|---|
| `assets/shaders/planet_terrain.gdshader` | Spatial unshaded: vertex color, солнце в локальном базисе, distance fog → `horizon_color`, эмиссия по UV.y; без текстур. |
| `assets/shaders/planet_sky.gdshader` | Sky shader: зенит/горизонт/солнце/облака/звёзды с `star_fade`/`daylight`. |
| `assets/shaders/landing_overlay.gdshader` | Canvas-item screen-texture: `heat`, `wash`, `dust` (плазма/засветка/пыль/дизеринг). |
| `src/UI/Overlays/LandingOverlay.cs` + `.tscn` | `CanvasLayer` layer 80, API `ApplyFrame(heat, wash, dust, washColor)`, `HideOverlay()`. |
| `src/Gameplay/Ship/LandingTerrainBuilder.cs` | `ArrayMesh Build(SystemBody body, LandingSite site, PlanetVisuals.Palette palette, double siteElevationKm)`; кольца/сегменты, сферическая проекция, цвета, площадка/флэттенинг. |
| `src/Gameplay/Ship/LandingSceneView.cs` | `Node3D`: хранит патч/площадку/небо/материалы; `Prepare(SystemBody, LandingSite, PlanetVisuals.Palette, Vector3 localSunDir, bool daylight)`; `ApplyCamera(Camera3D, LandingSample, double altitudeKm, double baseFov, float delta)`; `UpdateLighting/Overlay`; `SetVisible`. |

**Правки Presentation:**

- `SystemFlightView.cs`:
  - `_Ready`: создать `LandingOverlay` и `LandingSceneView` (скрыт), сохранить `_orbitEnvironment`;
    хук на `TakeOffCommand` по `Key.F` при `s.Landing.Phase == Landed`; `ReleaseFlightControls()` перед
    `DockCommand`/`TakeOffCommand`.
  - `HandleCommands`: при `Descent`/`Takeoff` блокировать полётные клавиши/таргет/стыковку/карту;
    при `Landed` — только `Esc`/`C`/`H`/`F` (взлёт).
  - `_Process`: `UpdateLanding(s, delta)`; в активной A/L-полосе не звать `UpdateStardust` (скрыть),
    `UpdateCamera` делегировать `LandingSceneView`; скрывать орбитальные ноды (звезда, планеты, станция,
    пыль) на время A/L и на O-заходе скрывать дальние тела; на переключениях `O ↔ A` менять
    `WorldEnvironment.Environment` и видимость нод; возвращать всё при `None`.
  - `UpdatePlanets`: сид шейдера планеты = `PlanetData.Seed`; для O-захода обновлять позицию сферы
    относительно корабля как раньше.
  - `UpdateHud`: `Landing`-режим: баннеры/альтиметр/статус, подсказки `F` по `LandingApproachRadius` и
    `IsLandable`, `F — взлёт` в `Landed`; `_help` обновить.
- `ShipHud.cs`: поля баннера и `DrawBanner`; при желании `DrawAltitude`/`DrawLocalGravity`.
- `PlanetVisuals.cs`: `ApplyTo(ShaderMaterial material, PlanetData planet)` (единый сид/палитра/ореол);
  `AtmosphereDensity(PlanetType)` (или в Core `LandingTuning.AtmosphereFactor`) для ореола/неба/оверлея.
- `SystemFlightView.tscn` (опционально): если баннер рисуется `ShipHud`, менять сцену не нужно.
- `MainMenu`/`StarSystemView`: не обязательны в Phase A; `StarSystemView` вообще не участвует в
  основном потоке (New Game → `SystemFlightView`).

**Порядок работ (внутри Phase A):**

1. Core-математика без интеграции: `PlanetTerrain`, `PlanetDynamics`, `LandingSiteGenerator`,
   `LandingProfile`, `LandingTuning` + unit-тесты (детерминизм, границы, top-2 вершины).
2. `WorldSimulation.Landing.cs`, `LandingSnapshot`, `TakeOffCommand`, `CommandCodec`, digest v4/v5,
   обновление старых тестов посадки, новые `LandingTests`, ручное ревью golden.
3. Presentation: `LandingTerrainBuilder` (проверить меш в изолированной сцене/movie-capture),
   `planet_terrain`/`planet_sky`/`landing_overlay`, `LandingOverlay`, `LandingSceneView`.
4. Интеграция в `SystemFlightView`/`ShipHud`: полосы O/A/L, переключения, камера, HUD-копирайт, ввод.
5. Валидация: headless smoke, unit/integration, movie-capture кадры, замер бюджета под Compatibility.

**Критерии приёмки Phase A:**

- `F` в `40R` (не газовый гигант, топливо ≥ 4.0): через 8.0 с (±1 тик) `Landed`, позиция на
  `R + siteElev`, корабль следует за планетой, топливо −1.5; `F` → через 4.0 с `None` на `40R`,
  топливо −2.5; всё конечно, digest стабилен, повтор даёт тот же hash.
- Визуально: на старте захода планета — диск ~2.9°, к входу заполняет экран; звёзды гаснут; небо
  меняет цвет; на 100 км HUD переключается на `ВЫСОТА … КМ`; на снижении видны рельеф/горизонт/площадка;
  после касания — вид с площадки на горизонт; взлёт возвращает диск.
- Нет видимой «дырки»/попа на O→A и A→O (проверка по кадрам movie-capture); нет z-fighting; под
  `--rendering-method gl_compatibility` нет ошибок компиляции шейдеров; 30+ FPS под RDP.

### 5.2. Phase B (M/L) — поверхностный геймплей

**B1 (M): площадки, аутпосты, ресурсы, топливо/ремонт, контракты.**

- Core:
  - `src/Core/Systems/Planets/SurfacePoi.cs` + `SurfacePoiGenerator.cs`: из `site.Seed`, `PlanetData.Resources`
    и `CityGenerator.GenerateCities(system, planet)` (у `CityData` есть `Infrastructure`: `Spaceport`,
    `Market`, `RefuelStation`, `RepairDock`, `Bar`, …) детерминированно получить:
    - `SiteKind`: `City/Outpost/Pad/OpenGround/WaterPlatform` (если рядом с сайтом поселение с
      `Spaceport` — `Outpost/City`; если `WaterPlatform` — `Pad`);
    - 0–4 сервиса аутпоста (заправка/ремонт/рынок/бар) и цены;
    - 3–8 узлов ресурсов в радиусе 2 км от сайта: `int NodeIndex`, `string Resource` (из
      `PlanetData.Resources`), `double LatitudeDeg/LongitudeDeg`, `int Remaining` (5–40 ед.), `bool Salvage`.
      Позиции/количества — `DeterministicRandom(SeedHelper.Combine(site.Seed, "surface-poi"))`; узлы
      детерминированы для сайта и не меняются между визитами (истощение хранится в состоянии мира/сейве).
  - Команды: `HarvestCommand(PlayerId, Sequence, int NodeIndex, int Units)`,
    `RefuelAtSiteCommand(PlayerId, Sequence, int Units)`, `RepairAtSiteCommand(PlayerId, Sequence, int Units)`;
    `CommandType`/`CommandCodec`; `WorldSimulation.Surface.cs`.
  - `Landed` + `SiteKind` с аутпостом: заправка `2 кр./ед.` топлива, ремонт `5 кр./HP`; ввести
    `Hull` (100) и `HullDamage` (пока 0 в автопилоте) в снимок; `Refuel`/`Repair` только в `Landed` у
    аутпоста; `Harvest` только в `Landed`, в радиусе узла; товар/resources кладётся в трюм (сопоставление
    строк `Resources` с `CommodityCatalog`/`ItemCatalog` — отдельная таблица).
  - Контракты (`gameplay-audit.md`): касание засчитывает `Delivery/Supply/SiteSurvey`; `Survey` на
    поверхности даёт прогресс; `RefuelAtSite`/`Harvest` — новые типы контрактов («добыть 10 ед.
    Железа на планете X», «заправиться на аутпосте»).
  - Снимок: `SurfaceSnapshot` (site POIs/remaining/сервисы/цены/остаток узлов) или поля в `Landing`;
    digest версия + golden ревью.
- Presentation:
  - `src/UI/Panels/SurfacePanel.cs/.tscn` (по образцу `MarketPanel`): клавиша `L`/`E` — список узлов/
    сервисов, `Enter` — добыть/заправить/починить; HUD-трекер контракта; маркеры узлов на горизонте
    (простые 2D-проекции/билборды, как сканер).
  - `LandingSceneView`: пропсы аутпоста/пада по `SiteKind` (низкополигональные боксы/мачты/огни).
- Тесты: детерминизм POI; запрет действий вне `Landed`/не у аутпоста/без кредитов/без места; расход
  топлива/ремонт/трюм; контрактные переходы; digest/golden.

**B2 (M): атмосферные явления, ручное касание, урон/навык, ресурсы/погода.**

- `SurfaceWeather.cs`: детерминированное расписание по `site.Seed` и `SimTime` (цикл 180–420 с, буря
  30–60 с; `WeatherIntensity` 0..1). Влияние: визуальный туман/оверлей, `EntryHeat`/стресс +, добыча
  недоступна во время бури; HUD `БУРЯ 0:42`.
- Ручной финальный участок (опционально): в `Touchdown` игрок может отпустить/удерживать `Shift`/
  `Ctrl` для смещения точки касания в пределах ±50 м или «мягкой/жёсткой» посадки; ядро считает
  `LandingStress01` от вертикальной/боковой скорости и погоды; при `Hull` урон
  `round(stress · 25)`; автопилот по умолчанию даёт stress 0 (MVP-поведение сохраняется).
- Опасности по типу планеты: Toxic/Radioactive — предупреждение/расход топлива или фильтров; Volcanic —
  лавовые трещины в рельефе (визуал + урон при посадке вне площадки); агрессивная фауна/флора —
  текстовые события/урон колобку (Phase C). Все параметры — из `LandingTuning`/`SurfaceWeather`,
  не из `DateTime`/`Random`.
- Тесты: расписание бурь повторяемо; урон не отрицателен и не превышает `Hull`; при `Hull == 0` —
  эвакуация/гибель по правилам; автосохранение после касания/взлёта (по `unification-plan`).

### 5.3. Phase C (L) — без швов и «на ноги» (честные границы)

- **Свободный низковысотный полёт над патчем:** расширить `LandingPhase`/режим `SurfaceFlight`:
  после взлёта не уходить сразу в O, а позволить лететь в пределах ±50 км от сайта в локальных км
  (упрощённая физика: тяга/гравитация `PlanetDynamics`, рельеф — тот же `PlanetTerrain` + коллизия
  по heightfield), с отдельной процедурой посадки в новой точке. Это уже не автопилот, а мини-симулятор;
  требует коллизий, HUD-навигации, водной/высотной логики. Оценка L.
- **Планетарный стриминг/бесшовность:** кубические сферы-чанки с LOD (подход `Zylann/solar_system_demo`,
  MIT) и стриминг по мере полёта; под Compatibility реально при низком разрешении и малом числе
  треугольников, но объём работ (генерация, кэш, швы, коллизии, floating origin, PS1-вершинный
  снаппинг) — недели, а не дни. До этого наша схема «полосы + маска» даёт 90 % ощущения NMS за
  малую долю цены.
- **Он-фут «колобок»:** отдельная 2D/3D-сцена поверхности у аутпоста (третье лицо, 16-битный стиль
  или low-poly), перемещение в локальных метрах, взаимодействие с POI; в friendslop-плане колобки
  уже есть как метафора, но 3D-персонажа и анимаций нет — это отдельная задача. Выход из кокпита
  можно сделать через `WarpOverlay`/затемнение в локальную сцену без переписывания полёта.
- **Сеть/кооп:** синхронизация `LandingSnapshot` уже в снимке; для 2–4 игроков нужно решить, кто
  садится (один корабль — одна судьба) и как рассылать события касания/взлёта; сервер — единственный
  источник `Landing`, клиенты только проигрывают прогресс по снимку (интерполяция 10–20 Гц).
- **Полная физика планет:** включить `PlanetDynamics.Mu` в `Newtonian` в локальном фрейме (сфера
  влияния / patched conics), проверить golden/энергию/момент; до этого гравитация планет влияет
  только на HUD/расчёты и тесты.

---

## 6. Тесты, инварианты и golden

### 6.1. Инварианты ядра

- **Детерминизм:** одинаковые `WorldSeed`, система, `SimTime`, позиция/цель и последовательность
  команд → одинаковые `LandingSnapshot`, сайт, позиция и digest. Нет `System.Random`, `DateTime`,
  GUID, обращений к FPS. Сайт зависит только от `PlanetData.Seed` и квантованной ячейки направления;
  таймлайн — только от `elapsed` и стартовой высоты.
- **Фазы/поля:** см. §3.1.6. `Landed` ⇒ `DockedBodyIndex == BodyIndex`, `DockedStation == false`,
  `AltitudeKm == 0`, `Progress == 1`, `Velocity == 0`, `GForce == 0`, позиция на
  `R + siteElevation` в направлении `site.Direction`; `Descent/Takeoff` ⇒ `DockedBodyIndex == -1`,
  физика не интегрируется, `0 <= Progress <= 1`, `0 <= EntryHeat <= 1`, `AltitudeKm >= 0`.
- **Геометрия:** `dist(bodyCenter, ship) == R + siteElev + AltitudeSu` (в `Descent/Takeoff`), в
  `Landed` — `R + siteElev`; после `TakeOff` completion — `40R`; на всех шагах нет NaN/Inf; digest
  не бросает `ArgumentException` на нефинитных значениях (сначала проверяем `IsFinite`).
- **Топливо:** старт посадки требует `Fuel + 1e-9 >= 4.0`, списывает 1.5; `TakeOff` требует `>= 2.5`,
  списывает 2.5; `Fuel` всегда в `[0, MaxFuel]`; неудачные команды не меняют топливо.
- **Высота:** `AltitudeSu(t)` монотонно не возрастает на Descent, не убывает на Takeoff; равна 0 на
  `Landed` и в конце Takeoff Exit; `dh/dt = 0` на стыках субфаз (smoothstep); `EntryHeat = 0` вне
  Entry; `bump` симметричен/в [0,1].
- **Гравитация:** `Mu = g0·Gravity·R²`, `SurfaceGravity = g0·Gravity`, `EscapeSpeed = sqrt(2Mu/R)`,
  `CircularSpeed = sqrt(Mu/R)`; при C для 1g Oceanic `v_esc ≈ 0.2236 SU/с`; размерности сходятся;
  `GForce.StandardGravity` — единственный источник g₀ (не `Astro.StandardGravity`).
- **Сайт/рельеф:** `Elevation01 ∈ [0,1]`, конечно, детерминировано, непрерывно (соседние направления
  дают близкие значения), симметрия полюсов не даёт NaN в `LatLonFromDirection`; сайт на воде уходит
  на сухую ячейку/платформу; газовый гигант не сажается; `Resolve` не зависит от `SimTime`.
- **Совместимость golden:** в старом golden-скрипте (без `DockCommand`/`TakeOff`) физика, топливо,
  скорость, ВМ и позиция не меняются; меняется только схема digest (поля `Landing` = `None`) →
  ручное ревью и новый литеральный hash.

### 6.2. Новые и обновляемые тесты

| Файл | Что проверяет |
|---|---|
| `tests/UnitTests/LandingProfileTests.cs` (новый) | Субфазы/`Progress` на 1/60 и 1/30; 480/240 тиков; высота 100/25/1.5/0; smoothstep-стыки; `EntryHeat ∈ [0,1]` и 0 вне Entry; `AltitudeKm`/`AltitudeSu` согласованы; `Inactive`. |
| `tests/UnitTests/PlanetTerrainTests.cs` (новый) | Детерминизм по сиду/направлению; изменение сида/направления; `Elevation01 ∈ [0,1]`; непрерывность; полюса/нулевой вектор; выбор сухого сайта; `LandingSiteKind`; `Resolve` не зависит от времени; координаты/`Direction` round-trip. |
| `tests/UnitTests/PlanetDynamicsTests.cs` (новый) | Формулы `Mu`/`SurfaceGravity`/`EscapeSpeed`/`CircularSpeed`; `v_esc = √2·v_circ`; значения для 3–4 типов; `g0` совпадает с `GForce.StandardGravity`; конечность. |
| `tests/UnitTests/LandingTests.cs` (новый) | Полный сценарий: старт (списание 1.5, `Descent`, `DockedBodyIndex=-1`) → через 479 тиков ещё не `Landed`, через 480 — `Landed` (позиция `R+siteElev`, не центр и не `DockRadius`, `Velocity=0`, `GForce=0`, `Progress=1`); следование за планетой 300 тиков; `TakeOff` (списание 2.5, `DockedBodyIndex=-1`) → через 240 тиков `None`, позиция `40R`, конечность; отказы: нет цели, далеко (>40R), газовый гигант, топливо < 4.0, станция, `Destroyed`, повторный `Dock` во время `Descent`; `TakeOff` при топливе < 2.5; команды во время `Descent`/`Landed` игнорируются; `SetCurrentSystem`/`InitializeShip` сбрасывают; повторный прогон → одинаковый digest; изменение сида/направления/тика меняет digest/сайт. |
| `tests/UnitTests/SimulationReplayTests.cs` (правка) | `EliteGolden` — новый литеральный hash после ревью; проверить, что старые физические поля совпадают с эталоном до изменения схемы; `Digest_*` не ломаются; добавить `Landing`-сценарий/round-trip. |
| `tests/UnitTests/NavigationDockingTests.cs` (правка) | `Dock_WhenCloseToTarget_*`: после `DockCommand` прогнать 480 тиков (1/60) и проверить `Landed`; `ApproachBody` останавливать в зоне `LandingApproachRadius` / на `R + зазор` (а не `distance <= 3.0`, которая в новом масштабе вне зоны/внутри планеты); `Thrust_WhileDocked_Undocks` → `Thrust_WhileLanded_IsIgnored` + `TakeOff_Undocks`. |
| `tests/UnitTests/PhysicsAuditTests.cs` (правка) | `DockBody_PutsShipOnDockSphereAndFollowsOrbit` заменить на `Landing_PutsShipOnSurfaceAndFollowsOrbit` (`R + siteElev`, следование, не центр); проверить, что `DockRadius` больше не цель посадки; остальные P0-тесты не ломать. |
| `tests/UnitTests/CommandCodecTests.cs` (правка) | Round-trip `TakeOffCommand`, `DockCommand`; неизвестные значения `LandingPhase` не проходят. |
| `tests/UnitTests/SystemScaleTests.cs` / `OrbitalMechanicsTests.cs` (правка/доп.) | Если влит scale-план C — относительные инварианты (`40R`-коридор, `v_esc`, `StationRadius < PlanetRadius`); `VelocityAt`, если добавлен. |
| `tests/IntegrationTests/MultiplayerLoopbackIntegrationTests.cs` (правка) | `Server_HandlesTargetAndDockCommands`: после `DockCommand` клиент получает `Landing.Phase=Descent`, после 480 тиков — `Landed`; `TakeOffCommand` доходит до сервера и возвращает `None`. |
| `tests/IntegrationTests/MultiplayerLoopbackIntegrationTests.cs` (новый кейс) | Клиент, подключившийся в середине `Descent`, видит тот же `LandingSnapshot`/прогресс; после `Landed` — то же тело/сайт. |

### 6.3. Golden и ревью digest

1. До изменения схемы снять `CaptureSnapshot()` в конце golden-скрипта и сохранить дамп (временный,
   не коммитить).
2. Добавить поля `Landing` (и `Supercruise`, если он в том же релизе), поднять `FormatVersion`,
   получить новый hash.
3. Сравнить дампы: отличаться должны только новые поля (`Landing = None`, ...); `Position`, `Velocity`,
   `Speed`, `Fuel`, `Orientation`, `Computer` и т.д. — побитово/до 6 знаков совпадать (если golden-скрипт
   не задействует новые команды). Зафиксировать вывод в `docs/simulation-replay.md`, затем вручную
   вписать литеральный hash в `SimulationReplayTests`.
4. Для посадки завести отдельный сценарий (тот же `WorldSeed`, `InitializeShip` в зону `40R`, цель 0,
   `DockCommand`, 480 тиков, `TakeOffCommand`, 240 тиков) и зафиксировать его литеральный digest
   после проверки: тот же прогон дважды, другой сид/направление/тик — другой digest; изменить
   `AltitudeKm`/`Progress` вручную в копии снимка — digest меняется.
5. Никогда не перегенерировать golden автоматически при падении теста (`darkspace-replay` skill).

### 6.4. Валидация и smoke/movie-capture

- **Сборка/тесты (Windows, локально):**
  - `dotnet build DarkSpace.sln`
  - `dotnet test tests/UnitTests/UnitTests.csproj`
  - `dotnet test tests/IntegrationTests/IntegrationTests.csproj`
- **Headless smoke:** `tools\run-game.cmd --headless --path . --quit-after 120` (или `godot --headless --path . --quit-after 120` из `tools/godot-path.txt`); проверить exit code и лог на ошибки C#/шейдеров/ресурсов. Headless не проверяет визуал/ощущения — только старт и отсутствие исключений.
- **Movie-capture / скриншоты под Compatibility (RDP-безопасно):**
  - запуск через `tools\run-game.cmd` с `--rendering-method gl_compatibility` (лаунчер уже добавляет флаг);
  - для детерминированной записи использовать `--write-movie <temp>\landing.avi --fixed-fps 60 --disable-vsync` (или существующий способ movie-capture проекта) и временный dev-хук/ввод, который в сцене полёта ставит цель и позицию в зоне `40R` и отправляет `DockCommand`, затем `TakeOffCommand`; хуk не коммитить или пометить как dev-only;
  - контрольные кадры: t ≈ 0.2 с (диск 2.9°), t ≈ 2.0 с (`ВХОД В АТМОСФЕРУ`, 100 км), t ≈ 2.36 с (пик `wash`, переключение O→A — глазами/покадрово не видно «попа»), t ≈ 5.3 с (`ВЫСОТА 12.4 КМ`, рельеф/горизонт), t ≈ 7.3 с (пыль/касание), t ≈ 9.0 с (`ПОСАДКА НА …`, вид с площадки), t ≈ 11.0 с (`ВЫХОД НА ОРБИТУ`, диск 2.9°);
  - проверить лог: нет ошибок компиляции GDShader, нет `ERROR`/`WARNING` от рендера; FPS под RDP ≥ 30 (в идеале 60), отсутствие фризов > 16 мс в момент O→A (патч построен заранее в Approach); бюджет: ≤ ~2k треугольников патча+площадки, ≤ 10 draw-call'ов на локальную сцену, 3–4 активных шейдера, один полноэкранный оверлей (под PS1).
- **Кросс-платформенность:** локальный Windows-прогон не доказывает детерминизм на Linux/других CPU; в CI проверяются unit/replay на Linux и Windows (см. `docs/simulation-replay.md`). Границы квантования `0.5°` и `Math.Floor` могут разойтись на точных границах ячеек из-за libm; тесты должны избегать направлений точно на `0.25°` либо фиксировать текущее поведение.

---

## 7. Риски, ограничения и открытые вопросы

1. **Зависимость от scale-плана.** Все числа (R, g₀, `DisplayKmPerSu`, `DockRadius`, лимитер,
   локальный фрейм, digest v4) синхронизированы с вариантом C `docs/scale-physics-plan.md`. Если
   выберут другой вариант (A/B) или изменят радиусы — пересчитать только таблицу констант
   `LandingTuning`/`DisplayKmPerSu`; архитектура (40R, высоты в км, полосы, локальные км) сохраняется.
   Рекомендуется внедрять после фазы S scale-плана.
2. **Топливо и softlock:** вход требует 4.0 топлива, списывается 1.5, на взлёт остаётся ≥ 2.5.
   Если игрок сел с 4.0 и потратил топливо на поверхности не может (тяга в `Landed` игнорируется) —
   в MVP безопасно; в Phase B появятся заправка на аутпостах и/или аварийный вызов. Не делать
   бесплатный взлёт при 0 топлива — это обесценит топливо.
3. **Газовые гиганты и вода:** газовые гиганты не сажаются (HUD-сообщение); на океанических мирах
   сайт ищет сушу/платформу. Если FBM-порог 0.62 даёт слишком мало суши, подобрать порог по типам
   (Oceanic/Jungle) и покрыть тестом «на 100 сидах сайт находится или получает WaterPlatform».
4. **Ночь/освещение:** сайт может оказаться на ночной стороне; нужен тёмный вариант неба, звёзды,
   огни площадки; иначе планета будет выглядеть «выключенной». Визуал ночи — отдельная проверка
   movie-capture.
5. **Визуальное качество рельефа:** процедурный низкополигональный патч может выглядеть беднее
   `planet_background.gdshader`. Обязательные меры: та же палитра/сид, что у меню и орбитальной
   сферы; цвет по высоте/склону; дымка; облака в небе; огни площадки; эмиссия для лавы/радиации.
   Если после первого прохода рельеф «плоский» — добавить в шейдер вершинную цветовую детализацию
   по шуму (не текстуры) и/или поднять число угловых сегментов до 40.
6. **`Near/Far` и Compatibility:** в O-заходе нельзя оставлять `Far = 40000` при `near ~ 4e-6` —
   будут артефакты глубины/ореола; поэтому на 2 с захода дальние тела скрываются и `far` ограничен
   планетой. Проверить на реальном RDP/ANGLE; при артефактах увеличить near до `clearance·0.05`
   и сдвинуть переключение O→A чуть раньше (Entry u = 0.22–0.25), сохранив пик `wash`.
7. **Производительность:** патч строится в Approach один раз; не пересобирать в `_Process`; не
   использовать `ImmediateMesh` каждый кадр; шейдер неба/рельефа без тяжёлых циклов (текущие
   планетные шейдеры с 5 октавами уже проходят под Compatibility). Бюджет под RDP — проверить
   логи/замеры; при просадке уменьшить число колец/сегментов и убрать облака в sky.
8. **Сеть/кооп и сохранение:** снимок с `Landing` уже передаётся `GameServer` всем клиентам; для
   friendslop нужно решить, блокируется ли управление у не-пилотов и как выглядит посадка для
   наблюдателей (проигрывание по `Landing.Progress`). Сохранение посреди `Descent`/`Takeoff` требует
   полей из §3.1.6; без них загрузка должна либо запрещать сохранение в полёте посадки, либо
   сбрасывать в начало захода (хуже). Рекомендуется сразу включить поля в `WorldSimulationState`.
9. **Контракты:** существующие тесты/план `gameplay-audit.md` ожидают прогресс по `DockCommand`;
   после Phase A их нужно перевести на `LandingPhase.Landed`. Не забыть про `Survey` (может
   выполняться и без посадки).
10. **Совместимость с `SystemFlightView` и вторым хостом:** `SystemFlightView` строит `_model` сам и
    не пересобирает его при смене системы; посадка использует `s.Landing.BodyIndex` и `_model` —
    если модель представления разойдётся с серверной (после прыжка), сайт/планета могут не совпасть.
    В рамках Phase A достаточно запретить посадку при расхождении `SystemIndex`/номера тела или
    пересобирать модель по снимку (см. `unification-plan`); это же требование уже есть для карты.

---

## 8. Приложение: сводка констант и UI-строк

### 8.1. Константы Phase A (`LandingTuning`, целевые для варианта C)

```
ApproachRadiusFactor       40.0        // от центра планеты; диск 2.87°
DisplayKmPerSu             500000.0    // цель C; временно 100 до C
EntryAltitudeKm            100.0
DescentStartAltitudeKm     25.0
FlareAltitudeKm            1.5
ApproachSeconds            2.0
EntrySeconds               2.0
DescentSeconds             2.5
TouchdownSeconds           1.5
DescentTotalSeconds        8.0         // 480 тиков 1/60
TakeoffLiftoffSeconds      1.0
TakeoffAscentSeconds       1.5
TakeoffExitSeconds         1.5
TakeoffTotalSeconds        4.0         // 240 тиков 1/60
LandingFuelCost            1.5
TakeoffFuelCost            2.5
LandingFuelReserve         4.0         // требуется на старте
SiteGridDegrees            0.5
SiteDryThreshold           0.62
SiteSearchAttempts         24
ReliefKm                   0.35        // 0…350 м рельефа
PadFlattenRadiusKm         0.03        // 30 м
PadBlendKm                 0.08        // 80 м
TerrainRings               21          // r_i = min(0.004 км · 2^i, capRadius)
TerrainSegments            32
TerrainCapMaxRadiusKm      3500.0
OverlayLayer               80          // ниже WarpOverlay (90) и Ps1Overlay (100)
```

`AtmosphereFactor`: Oceanic 0.8, Jungle 0.8, Toxic 0.9, Volcanic 0.7, Exotic 0.65, Radioactive 0.6,
Desert 0.45, Rocky 0.35, Ice 0.25, GasGiant 1.0.

`EntryHeat` (нагрев в снимке) = `AtmosphereFactor · bump(EntryU)`; `bump(u) = smoothstep(0, 0.22, u) ·
(1 − smoothstep(0.55, 1.0, u))`. `wash` (оверлей) = `smoothstep(0.10, 0.18, u) · (1 − smoothstep(0.20,
0.34, u))` на входе; дополнительный `wash` на Exit взлёта — `smoothstep(0.625, 0.67, P) · (1 −
smoothstep(0.67, 0.72, P))`.

### 8.2. UI-строки (русский)

| Ситуация | Строка |
|---|---|
| Цель в зоне захода | `Цель: {планета}  ·  {d} ед.   → F: заход на посадку` |
| Цель — газовый гигант | `{планета}  ·  газовый гигант  ·  посадка невозможна` |
| Мало топлива | `НУЖНО 4.0 ТОПЛИВА: ПОСАДКА 1.5 + ВЗЛЁТ 2.5` |
| Заход | `ЗАХОД НА ПОСАДКУ` / `{планета} · {d} ЕД.` |
| Вход | `ВХОД В АТМОСФЕРУ` / `ВЫСОТА {h:0.0} КМ` |
| Перегрев | `ПЕРЕГРЕВ ОБШИВКИ` |
| Снижение | `СНИЖЕНИЕ` / `ВЫСОТА {h:0.0} КМ` |
| Выравнивание | `ВЫРАВНИВАНИЕ` / `ВЫСОТА {h:0.0} КМ` |
| Касание | `ПОСАДКА НА {ПЛАНЕТА}` / `ШИРОТА {lat:0.0}° · ДОЛГОТА {lon:0.0}° · {g:0.0} G · {t:+0;-0}°C` |
| На поверхности | `F — взлёт`; `НОЧНАЯ СТОРОНА` (если ночь) |
| Взлёт | `ВЗЛЁТ` / `ОТРЫВ ОТ ПОВЕРХНОСТИ` |
| Выход на орбиту | `ВЫХОД НА ОРБИТУ` / `ВЫСОТА {h:0.0} КМ` → `КУРС НА ОРБИТУ` |
| Завершение взлёта | `ВЫХОД НА ОРБИТУ · {ПЛАНЕТА} ПОЗАДИ` |
| Мало топлива на взлёт | `НЕДОСТАТОЧНО ТОПЛИВА ДЛЯ ВЗЛЁТА (НУЖНО 2.5)` |
| Слишком далеко | `ДО ЦЕЛИ {d} ЕД. · ЗАХОД НА ПОСАДКУ ≤ {40R} ЕД.` |

### 8.3. Что не делать в MVP (антискоуп)

- Не менять физику обычного полёта, гравитацию звезды, `SpeedLimitAt` и golden-сценарий полёта
  (кроме схемы digest); не добавлять гравитацию планет в `Newtonian` до Phase C.
- Не делать выход на ноги, колобка, свободный полёт над планетой, стриминг чанков, орбитальные
  станции на поверхности, рынок на планете, бой, звук (звук — отдельная задача; можно позже
  синтезировать гул двигателя/пыль процедурно).
- Не использовать `WarpOverlay` как основной переход O→A (он показывает туннель, а не атмосферу);
  он остаётся для перехода в меню/прыжков и как fallback A0.
- Не тащить Godot-типы в Core; `LandingSite`, `LandingProfile`, `PlanetTerrain` возвращают только
  `double`/`Vector3D`/records; `PlanetVisuals` (Godot Color) остаётся в UI-сборке, а числовые
  параметры, нужные ядру (порог суши, высота, атмосферный фактор), живут в `PlanetTerrain`/
  `LandingTuning` и синхронизируются тестом.

---

*Файл создан в рамках read-only проектирования; существующий код, тесты и документация не изменялись.*

---

## 9. Дополнение: «Barren planet surface» — кратеры и реголит для Rocky / Desert / Barren

**Источник:** `docs/ref-barren-surface.glsl.txt` — референс владельца проекта (Shadertoy-style GLSL,
два прохода). По нему добавлен шейдер `assets/shaders/barren_planet.gdshader` (spatial, для
`MeshInstance3D`-сферы; не canvas_item и не полноэкранный). Ниже — как встроить этот лук в общий план
посадки, чем он отличается от референса и как его использовать на локальном посадочном патче.

### 9.1. Что делает референс

| Проход | Референс | Суть |
|---|---|---|
| Pass 1 (bake) | `craters(3D)` 5×5×5 соседей (125 хэшей) × 5 октав; FBM 6 октав | Высота в каждой точке сферы: `p = 1.5·dir`; для октавы `i` берётся `craters(0.4·2.2^i·p)`; к кратеру добавляется `0.4·exp(-3c)·FBM(10p)`; вес `w = clamp(3·0.4^i, 0, 1)`; сумма возводится в куб: `height = pow(sum, 3)`. Запекается в `iChannel0` (equirect-UV `lon/360+0.5`, `lat/180+0.5`), то есть фактически в карту высот планеты. |
| Pass 2 (shade) | ray-sphere по аналитической сфере радиуса 1 | По точке попадания `q` берётся `c = height(q)`, нормаль считается по **градиенту высоты** (два конечных сдвига по касательным, `normal(p)`), свет `clamp(dot(n, normalize(vec3(-4,1,2))), 0, 1)`, альбедо `mix((0.58,0.57,0.55), (0.15,0.13,0.10), smoothstep(0, 3, c))` (светлый реголит → тёмный базальт), опциональный жар `+ 5·c·heat·(1, 0.15, 0.05)`. |

Визуальный характер: серо-бежевый пыльный реголит, покрытый кратерами разных размеров, с более
тёмными базальтовыми/лавовыми пятнами в понижениях и на крутых склонах; при `heat > 0` — оранжево-красное
свечение в трещинах (вулканическая/раскалённая планета).

### 9.2. Адаптация для Godot: `assets/shaders/barren_planet.gdshader`

Шейдер написан под тот же конвейер, что и `planet_surface.gdshader`:

- **Тип:** `shader_type spatial; render_mode cull_back, diffuse_burley, specular_schlick_ggx;`
  `planet_surface.gdshader` **не unshaded** — он выставляет `ALBEDO`, `METALLIC`, `ROUGHNESS`, `EMISSION`
  и освещается сценовым `OmniLight3D` «StarLight» (звезда), а `sun_direction` использует только для
  мягкого дневного множителя `ALBEDO *= mix(0.82, 1.08, daylight)`. Новый шейдер повторяет это
  соглашение: стандартное spatial-освещение Godot + `sun_direction`/`light_color` для того же
  дневного множителя; никакого `unshaded`.
- **Без текстур и сэмплеров:** `iChannel0` референса не нужен. Высота считается прямо в шейдере от
  `n = normalize(VERTEX)` (сфера в локальных координатах объекта; `object_pos = VERTEX` в `vertex()`).
  Equirect-UV не используются, поэтому нет шва на полюсах/меридиане и не нужен `sampler2D`.
- **3×3×3 вместо 5×5×5:** `barren_craters(x)` перебирает 27 соседних ячеек (циклы −1…1), хэш
  `barren_hash33` — собственный (в духе Dave Hoskins, как в `common.gdshaderinc`/референсе);
  `w = exp(-4d)`, `va += w·sin(2π·sqrt(d))`, `wt += w`, возврат `abs(va/wt)`.
- **Октавы:** `int octaves = clamp(crater_quality + 1, 2, 4)`; веса `w = clamp(3·pow(0.4, i), 0, 1)`;
  частота octave `i` — `crater_scale · 2.2^i`; к кратеру добавляется `0.4·exp(-3c)·ds_noise3(...)` вместо
  полного 6-октавного FBM; сумма возводится в куб (`barren_height`).
- **Нормали:** `barren_perturb_normal(n, h, steepness)` делает два дополнительных вызова
  `barren_height` в точках `normalize(n + t1·eps)` и `normalize(n + t2·eps)` (eps = 0.008), получает
  градиент `g1, g2` и возвращает `normalize(n − (t1·g1 + t2·g2)·(relief_normal·0.08))`; в `fragment()`
  нормаль переводится в view space и записывается в `NORMAL` (плюс умножается на `mat3(MODEL_MATRIX)`
  для `world_normal`/`daylight`). `steepness` из градиента дополнительно затемняет крутые склоны.
- **Альбедо:** `mix(color_light, color_dark, clamp(smoothstep(0, 3, h)·0.8 + steepness·0.35, 0, 1))`,
  затем мелкий реголит `ds_fbm3(n·detail_frequency + seed_offset·1.7)` (множитель `0.80…1.20`) и
  крупные пятна `ds_noise3(n·crater_scale·1.7 + seed_offset·2.3)` (затемнение до 0.72).
- **Эмиссия/жар:** `EMISSION = glow_color · glow_strength · h · heat` (аналог `5·c·heat·(1,0.15,0.05)`
  при `glow_strength = 5`). `heat = 0` по умолчанию — обычный холодный реголит.
- **Детерминизм:** ни `TIME`, ни случайности кадра; всё зависит от `seed` и `n`.

#### Uniform-ы `barren_planet.gdshader`

| Uniform | Тип / диапазон | По умолчанию | Назначение |
|---|---|---|---|
| `crater_quality` | `int : hint_range(1, 4)` | `2` | Октавы: 1→2, 2→3, 3→4, 4→4 (27 ячеек × октавы). Для RDP/слабого GPU — 1. |
| `seed` | `float` | `0.0` | Сид планеты (в полёте — из `PlanetData.Seed`, как в меню). |
| `crater_scale` | `float` | `0.8` | Базовая частота кратеров; октавы ×2.2. Референсный эквивалент ≈ 0.4·1.5 = 0.6; 0.8 даёт чуть более мелкие кратеры. |
| `crater_depth` | `float` | `1.0` | Глубина/контраст кратеров (множитель `c` до возведения в куб). |
| `detail_frequency` | `float` | `18.0` | Частота мелкого FBM-реголита. |
| `relief_normal` | `float : hint_range(0, 2)` | `0.65` | Сила возмущения нормали; `0` отключает два доп. вызова высоты (быстрее). |
| `color_light` | `vec3 : source_color` | `(0.58, 0.57, 0.55)` | Светлый реголит (низкая высота). |
| `color_dark` | `vec3 : source_color` | `(0.15, 0.13, 0.10)` | Тёмный базальт/пепел (высота/крутизна). |
| `glow_color` | `vec3 : source_color` | `(1.0, 0.15, 0.05)` | Цвет жара/лавы. |
| `glow_strength` | `float : hint_range(0, 10)` | `5.0` | Коэффициент эмиссии (референсное «5»). |
| `heat` | `float : hint_range(0, 1)` | `0.0` | Нагрев/лава; для холодных Rocky/Desert = 0. |
| `roughness` | `float : hint_range(0, 1)` | `0.92` | Шероховатость реголита. |
| `sun_direction` | `vec3` (world) | `(0, 0, 1)` | Направление на звезду; в `SystemFlightView` задаётся так же, как у `planet_surface` (`(starRelative − planetPosition).Normalized()`). |
| `light_color` | `vec3 : source_color` | `(1, 1, 1)` | Дополнительный оттенок света (обычно цвет звезды из `PlanetVisuals.Star`; можно оставить белым, если сценовый свет уже цветной). |

При передаче из C# цвета палитры передавать как `Color` (как в `SystemFlightView.BuildScene` для
`planet_surface`), `sun_direction` — как `Vector3`.

#### Производительность и Compatibility

- Один вызов `barren_height` на `crater_quality = 2` — это 3 октавы × 27 `hash33` = 81 хэш + 3×8
  value-noise; кадр с градиентом (3 вызова высоты) — ~243 `hash33` + `ds_fbm3` (32 value-noise) на
  пиксель планеты. Оригинал — 625 хэшей + 6-октавный FBM **на одну высоту**, то есть в 3–8 раз дороже
  на вызов и требовал запекания в текстуру.
- Эффективное разрешение PS1-режима — 320×240, планета занимает часть кадра; профиль нагрузки
  сопоставим с `planet_surface.gdshader` (там 5 октав FBM/ridged вызываются несколько раз). Для
  RDP/ANGLE и слабых GPU: `crater_quality = 1` (2 октавы) и/или `relief_normal = 0` (без градиента,
  остаётся одна высота). `crater_quality = 3–4` — для крупных планов/скриншотов, не для массового
  полёта.
- Шейдер проверен в Godot 4.7.2 .NET (`gl_compatibility`, ANGLE/D3D11): компилируется без ошибок и
  рендерит сферу; см. §9.6.

### 9.3. Как встроить в классификацию планет и `SystemFlightView`

1. Добавить в `PlanetVisuals` (или `PlanetSurfaceStyle` в UI-слое) выбор стиля поверхности:
   - `Barren`: `PlanetType.Rocky`, `PlanetType.Desert` (и будущий явный `Barren`, если появится в
     `PlanetType`); для `Rocky` — референсные цвета `color_light/color_dark`, `heat = 0`;
   - `Desert`: те же кратеры, но палитра теплее: `color_light ≈ (0.72, 0.55, 0.30)`,
     `color_dark ≈ (0.20, 0.14, 0.08)`, `heat = 0`;
   - `Volcanic`: кратерный рельеф + тёмный базальт (`color_light ≈ (0.30, 0.20, 0.16)`,
     `color_dark ≈ (0.08, 0.05, 0.05)`), `heat = 0.2…0.5` для холодной коры или `0.5…0.8` для активной,
     `glow_strength = 2…5`; нагрев можно привязать к `PlanetData.TemperatureCelsius`/`Landing.EntryHeat`;
   - `Ice`, `Oceanic`, `Jungle`, `Toxic`, `Radioactive`, `Exotic`, `GasGiant` — остаются на
     `planet_surface.gdshader` (для газовых гигантов позже отдельный шейдер по `ref-gas-giant`).
2. В `SystemFlightView.BuildScene` (цикл по `_model.Body(i)`) выбирать шейдер по стилю. Для
   `barren_planet.gdshader` задавать:
   - `seed = (planet.Seed % 1_000_000) / 1_000_000.0` (единый сид с меню/посадкой — см. §3.2.2);
   - `sun_direction` обновлять каждый кадр в `UpdatePlanets` тем же вектором `(starRelative − position).Normalized()`,
     что и для `planet_surface`;
   - `crater_quality` из настройки качества (по умолчанию 2; при `gl_compatibility`/RDP допустимо 1);
   - `light_color` = цвет звезды (`PlanetVisuals.Star(starClass).Color`) или белый, если сценовый
     `OmniLight3D` уже даёт цвет.
3. Атмосферный ореол (`planet_atmosphere.gdshader`) для каменистых/пустынных планет включать по
   наличию атмосферы, как описано в §3.2.2 (сейчас он включается только по `HasWater || Clouds > 0.15`).
4. В `SystemMapOverlay`/`StarSystemView` (карта) можно оставить простые цвета или позже подключить
   тот же шейдер для превью — вне MVP.

### 9.4. Связь с локальным посадочным рельефом (`PlanetTerrain` + `LandingTerrainBuilder`)

- **Единая функция кратеров в Core.** Для `Rocky`/`Desert`/`Barren` (и опционально `Volcanic`)
  `PlanetTerrain.Elevation01(planet, dir)` должен использовать тот же характер рельефа: `craters`
  (3×3×3 ячеек, `exp(-4d)·sin(2π√d)`, `abs(va/wt)`) × 2–3 октавы с весами `clamp(3·0.4^i, 0, 1)`,
  FBM-маска `exp(-3c)` и `pow(sum, 3)`; затем нормализация в `[0, 1]` (например, `clamp(height / 3, 0, 1)`)
  и масштаб в `ReliefKm = 0.35 км`. Параметры `crater_scale`, `crater_depth`, `seed` — из
  `LandingTuning`/`PlanetData.Seed`; октав в Core 2–3 (вершин ~700, это доли миллисекунды; можно
  добавить одну высокочастотную октаву для ближних колец патча).
- **Та же сфера, та же формула.** `LandingTerrainBuilder` для каждой вершины кольца уже получает
  единичное направление `dir` на сфере (через касательный базис сайта). Он вызывает
  `PlanetTerrain.Elevation01(planet, dir)` и получает ту же высоту, что шейдер орбитальной сферы
  считает по `n = normalize(VERTEX)`; поэтому при переходе O → A кратеры/базальтовые пятна
  «продолжаются» на локальном патче, а не заменяются другим шумом.
- **Цвета и крутизна на патче.** Цвет вершины: `mix(color_light, color_dark, ...)` по высоте и
  уклону (уклон — из соседних вершин кольца/конечных разностей `HeightSu`), плюс FBM-реголит и
  пятна; для `Volcanic` — `glow_color`/`heat` в `UV.y` для эмиссии. `planet_terrain.gdshader` в этом
  случае получает готовый цвет/эмиссию; дополнительно можно использовать вершинную высоту для
  усиления контраста кратера.
- **Площадка.** В радиусе 30 м (0.03 км) высота принудительно равна `siteElevationKm` (плоский диск),
  к 80 м — блендинг: кратеры и базальт вокруг площадки остаются, но сама площадка не «висит» на
  склоне. `LandingSiteGenerator` в Phase B может предпочитать ячейки с малой локальной крутизной
  (проверка градиента `Elevation01` в 4 соседних направлениях), чтобы площадка естественно ложилась
  в рельеф.
- **Что даёт для ощущения масштаба:** на орбите `barren_planet` даёт крупные кратеры и тёмные
  базальтовые моря; при снижении 25 → 1.5 км те же структуры укрупняются, вблизи видны валы кратеров
  и пыль реголита, на горизонте — тёмные гряды; при `heat > 0` в трещинах появляется красно-оранжевое
  свечение, которое можно связать с `Landing.EntryHeat` (вход в атмосферу) или `TemperatureCelsius`.

### 9.5. Запекание в equirect-текстуру: когда и зачем

- Референс делает pass 1 в `iChannel0` (equirect-UV, `lon = atan(x,z)`, `lat = asin(y)`), потому что
  фрагментный шейдер не может позволить себе 125 хэшей × 5 октав на пиксель. В нашем шейдере
  `barren_planet.gdshader` **сэмплера нет вообще** — это принципиально для MVP: никаких ассетов,
  никаких `ImageTexture`, шейдер самодостаточен и компилируется в Compatibility.
- Если в Phase C понадобится планета с очень высокой детализацией кратеров или слабый GPU:
  - сгенерировать в рантайме (один раз на планету, кэш по `PlanetData.Seed`) equirect-карту высот,
    например 256×128 или 512×256, тем же `PlanetTerrain`/`craters()` (CPU, C#/GDScript, не ассет);
  - передать её как `sampler2D` во второй вариант шейдера/режим и в pass 2 брать высоту и градиент
    по карте (как в референсе), сохранив те же `color_light`/`color_dark`/`glow_*`/`heat`;
  - это **не** заменяет текущий `barren_planet.gdshader` по умолчанию: текстура добавляет сэмплер,
  шов на полюсах/меридиане и шаг генерации; включать только по измерению производительности.
- Для локального патча запекать ничего не нужно: вершин ~700, аналитический вызов `craters` в C#
  дешевле и точнее (можно поднять октавы/частоту вблизи).

### 9.6. Проверка компиляции и кадра

Проверено локально в **Godot 4.7.2 stable .NET** (`Godot_v4.7.2-stable_mono_win64_console.exe`,
`--rendering-method gl_compatibility` — OpenGL→ANGLE→D3D11, как в `tools/README.md`):

- временная сцена `_tmp_barren_probe.tscn` + скрипт `_tmp_barren_probe.gd` (удалены после проверки):
  `SphereMesh` 96×48 с `ShaderMaterial` `barren_planet.gdshader`, `seed = 3`, `crater_quality = 2`,
  `DirectionalLight3D` + `WorldEnvironment` (filmic), камера 640×480, два кадра: `heat = 0` и `heat = 0.8`;
- лог: `PROBE shader loaded`, `PROBE shot heat=0 err=0`, `PROBE shot heat=0.8 err=0`, `PROBE_OK`,
  **exit code 0**; ошибок компиляции GDShader в логе нет;
- визуально: при `heat = 0` — серо-бежевый кратерный реголит с тёмными базальтовыми пятнами и
  читаемым рельефом от возмущённых нормалей; при `heat = 0.8` эмиссия `5·h·heat` сильно
  высветляет планету до жёлто-белого (ожидаемо: для мягкого свечения в трещинах использовать
  `heat = 0.1…0.3`, для активной лавы — `0.4…0.6` и/или `glow_strength = 1…2`).

### 9.7. Итог по дополнению

- **Добавлено в план:** этот раздел (§9) — адаптация референса, таблица uniform-ов, правила выбора
  шейдера по типам планет, связь с `PlanetTerrain`/локальным патчем, заметки по производительности
  и проверке.
- **Добавлен файл:** `assets/shaders/barren_planet.gdshader` — процедурная сфера с кратерами,
  реголитом/базальтом, возмущёнными нормалями и опциональным жаром; без текстур/сэмплеров,
  `shader_type spatial` (как `planet_surface.gdshader`), 3×3×3 соседей, 2–4 октавы, `crater_quality`
  1…4 (по умолчанию 2).

---

## 10. Дополнение: «Ice planet + descent/landing» — целевой NMS-лук снижения

**Источник:** `docs/ref-ice-landing.glsl.txt` — референс владельца проекта (Shadertoy-style GLSL,
два прохода). По нему добавлены:

- `assets/shaders/ice_planet.gdshader` — spatial-шейдер 3D-сферы ледяной планеты для полёта (как
  `planet_surface.gdshader`, стандартное освещение, без текстур/сэмплеров);
- `assets/shaders/landing_descent.gdshader` — полноэкранный `canvas_item`-прототип снижения
  (оверлей перехода/загрузки или `SubViewport 320×240`), процедурная замена `iChannel0` и raymarch.

Этот раздел фиксирует разбор референса как **эталона ощущения масштаба** и правила переноса в наш
масштаб/Compatibility.

### 10.1. Что делает референс

| Компонент | Константы/формулы референса | Роль в ощущении |
|---|---|---|
| Планета | `PLANET_R = 300`, `ATMO_H = 6`, `RELIEF_H = 1.5`, `FLIGHT_CLEAR = 1.5`, камера сверху на высоте `alt` | Локальная сцена вокруг планеты; рельеф/волны малы относительно R, но критичны вблизи. |
| Снижение | `ALT_START = 2500`, `ALT_END = 2.5`, `DESCENT_TIME = 26 с`, `s = 1 − (1 − min(t/26, 1))³` (кубическое easing), `alt = exp(mix(log(2500), log(2.5), s))` | Сначала высота падает быстро (масштаб «схлопывается»), затем медленно у земли; 26 с — созерцательное NMS-снижение. |
| Орбита/камера | `ORBIT_SPEED = 0.008` рад/с, `LOOK_DOWN = 0.08`, `FOCAL = 1.7`, `uv = (2·fragCoord − res)/res.y` | Камера медленно облетает точку входа; вектор взгляда `normalize(mix(−g, f − LOOK_DOWN·g, smoothstep(0.35, 0.85, s)))`: от взгляда вниз на диск (`−g`) к горизонту (`f − 0.08·g`). |
| Атмосфера | `COL_AIR = (0.5, 0.7, 0.95)`, `COL_ZENITH = (0.05, 0.08, 0.3)`, `COL_HALO = (0.85, 0.92, 1.0)`, `airMass(a,b) = L·H·(e^{−h0/H} − e^{−h1/H})/(h1 − h0)` | Аналитическая оптическая масса вдоль луча; `sky()` даёт градиент «воздух → зенит», гало солнца `pow(s,12)·0.8`, солнечный диск `smoothstep(0.9993, 0.9996, s)·(6,5.4,4.6)`; вдали от планеты — тёмный космос. |
| Облака | `CLOUD_BOT = 10`, `CLOUD_TOP = 28`, `COVER_FAR = (0.42,0.62)`, `COVER_NEAR = (0.38,0.62)`, `DENSITY = 1.2`, `BANK = 0.12`, `BANK_TH = (0.06,0.14)`, `BANK_WIDTH = 0.05`, `CLEAR = (0.1,16.0)`, шаги 32/64/32 | Профиль `smoothstep(0,0.3,h)·smoothstep(1,0.55,h)`; банк облаков по долготе с гауссовым спадом; вдали — `far = 0.6·smoothstep(cover_far, c0 + 0.25·(vol(n·9)−0.5))`, вблизи — `d = smoothstep(0.85−0.5c, 0.95, m)`; плавное «очищение» у самой камеры `mix(0.1, 1, smoothstep(0,16,t))`. |
| Океан | `COL_SEA = (0.01,0.045,0.08)`, `COL_SEA_SSS = (0.05,0.3,0.32)`, `COL_FOAM = (0.85,0.9,0.95)`, `SWELL = 0.3`, `SWELL_SPEED = 1.0`, `CHOP = 0.12`, `FOAM = (0.38,0.55)`, `FLOES = (0.7,0.73)`, `FLOE_H = 0.25`, `GLITTER = 200`, `DETAIL_FADE = (10,60)`, `DETAIL_NEAR = 25`, `DETAIL_FAR = 160`, `SEA_FOG = 0.006` | Волны — сумма 3 синусов по `s = n·R` с разными частотами/фазами + chop-шум; гребень `cr = pow(0.5+0.5·wh,3)` даёт SSS; френель `F = 0.02 + 0.98·(1−μ)^5` подмешивает `sky(p, reflect)`; блик `pow(max(dot(rr, SUN),0), 200)`; пена `smoothstep(0.38,0.55, 0.5+0.5wh + 0.25(vol−0.5))`; амплитуда волн уходит в 0.06 на высоте (`gAmp = mix(1, 0.06, smoothstep(25,160,alt))`), чтобы не алиасить на орбите. |
| Льдины/снег | `floe(n) = smoothstep(0.7, 0.73, vol(n·5) + 0.3·vol(n·12) + 0.12·vol(n·60))`; `COL_SNOW = (0.76,0.83,0.92)`, `COL_ICE = (0.62,0.76,0.86)`; `ic = mix(COL_SNOW, COL_ICE, rim + 0.3·vol(p·0.3))·(COL_SUN·dif + COL_AMB·day)` | Ледяной панцирь/льдины с яркой кромкой `rim = smoothstep(0,0.5,fl)·(1−smoothstep(0.5,1,fl))`; снег светлее льда; освещение `day = smoothstep(−0.1,0.25,dot(up,SUN))`; вклад облаков в тень `sh = exp(−1.5·cloud(ps))`. |
| Метель | `FLAKE_AMOUNT = 0.2`, `DENSITY = 3`, `SIZE = (0.008, 0.0035)`, `STRETCH = 0.55`, `RANGE = (5,9)`, `GUSTS = (0.12,0.3)`, `WIND = (3,−0.8,−1)`, 16 сэмплов; `bz = 1 − smoothstep(CLOUD_BOT−3, CLOUD_BOT, alt)` | Только у земли (ниже ~10 ед.): 3D-сетка hash-ячеек, снежинки вытянуты вдоль `wind − vcam`, порывы `mix(0.12, 1, smoothstep(0.4,0.7, noise))`; `col = mix(col, COL_FLAKE·0.85, pw)`. |
| Пост | `EXPOSURE = 1.2`, `col = 1 − exp(−col·EXPOSURE)`, `pow(col, 0.4545)` | Мягкое киношное экспонирование и гамма; в нашем прототипе применяется явно. |
| Pass 1 | Запекание 128³ периодического value-noise (5 октав, 4…64 ячейки) в `iChannel0` (`hashI`/`noisePer`, маркер 0.4371337) | Дешёвый `vol(p)` в pass 2; для нас не обязателен. |

Ключ к «NMS-ощущению»: **одновременно** меняются четыре вещи — угловой размер планеты/горизонта,
направление взгляда (вниз → горизонт), состав кадра (космос → атмосфера/облака → океан/льды → снег) и
детализация (волны/пена/снежинки включаются только вблизи, `near`/`gAmp`). Высота при этом падает
экспоненциально, поэтому последние 14 единиц занимают почти половину времени (с 9.6 до 26 с).

### 10.2. Таймлайн референса (26 с) и соответствие нашим фазам (8 с)

| `s` (progress) | Время реф., с | Высота `alt` | `pitch_blend` | Облака (`cloud detail`) | Метель `bz` | Что видно |
|---:|---:|---:|---:|---:|---:|---|
| 0.00 | 0.0 | 2500 | 0.00 | 0 | 0 | Маленький диск планеты (≈12° по диаметру) в звёздном небе, камера смотрит вниз |
| 0.20 | 1.9 | 849 | 0.00 | 0 | 0 | Диск вырос (≈2.9×), всё ещё орбитальный вид |
| 0.35 | 3.5 | 223 | 0.00 | 0 | 0 | Диск занимает пол-экрана; начинается доворот камеры |
| 0.40 | 4.1 | 158 | 0.03 | 0 | 0 | Диск почти заполняет кадр; планета/облака/льдины вблизи |
| 0.50 | 5.4 | 79 | 0.22 | ~0.65 | 0 | Камера интенсивно доворачивается к горизонту; облака проявляются |
| 0.60 | 6.8 | 39.6 | 0.50 | ~0.92 | 0 | Горизонт входит в кадр; океан/льдины/облака |
| 0.75 | 9.6 | 14.05 | 0.90 | 1.0 | 0 | Низкий полёт над океаном/льдинами, горизонт и облачный слой |
| 0.85 | 12.2 | 7.05 | 1.00 | 1.0 | ~0.01 | Камера у горизонта; начинается зона метели |
| 0.90 | 13.9 | 4.99 | 1.00 | 1.0 | 1.0 | Снежно-ледяная поверхность + метель |
| 1.00 | 26.0 | 2.5 | 1.00 | 1.0 | 1.0 | Парение у поверхности (2.5 ед. над R=300), метель, `FLIGHT_CLEAR=1.5` |

Соответствие нашим фазам Phase A (§2.3): наш `Landing.Progress` 0…1 сжимает эти 26 с в 8 с:
- `0.00–0.25` Approach (наша высота `h0 → 100 км`) ≈ референсные `s 0.00–0.42` (маленький диск → диск
  заполняет экран; в 3D-сцене — орбитальная полоса O, `R_vis=300` не нужен);
- `0.25–0.50` Entry (100 → 25 км) ≈ `s 0.42–0.56` (вход в облачный слой/атмосферу, засветка, смена
  неба/тумана; у нас O → A на `Entry u = 0.18`);
- `0.50–0.8125` Descent (25 → 1.5 км) ≈ `s 0.56–0.81` (облака 10–28 км, горизонт, океан/льдины,
  солнце у горизонта);
- `0.8125–1.00` Touchdown (1.5 → 0 км) ≈ `s 0.81–1.00` (метель ниже ~10 км, снег/лёд, пыль/снег,
  камера у глаза пилота 2 м).
- Взлёт (`Takeoff`, 4 с) — обратная последовательность: снег/метель → океан/льдины → облака → диск
  планеты 2.87° на `40R`; `landing_descent.gdshader` можно использовать и как оверлей взлёта,
  проигрывая `progress` от 1 к 0 (или как отдельный loading/transition).

### 10.3. Привязка к нашему масштабу и локальному кадру

**Два разных масштаба, не путать:**

1. **Ядро (SU, вариант C `docs/scale-physics-plan.md`):** `R_su = 0.012…0.07` (Ice 0.07),
   `DisplayKmPerSu = 500 000` → `R_km = 6 000…35 000 км`; HUD-высоты 100/25/1.5/0 км; `LandingApproachRadius = 40R`.
2. **Локальный рендер-кадр вокруг планеты (референс):** `PLANET_R = 300` локальных единиц, `ATMO_H = 6`,
   `RELIEF_H = 1.5`, облака `10…28`, старт `2500`, конец `2.5`, `FLIGHT_CLEAR = 1.5`. Это **не** SU и
   **не** км HUD; это нормированная «сцена ощущений», где отношения (`clouds/planet ≈ 0.03…0.09 R`,
   `relief/R = 0.005`, `atmo_h/R = 0.02`) дают нужный вид. В `landing_descent.gdshader` она
   воспроизводится 1:1 (с `progress`), в 3D-сцене `LandingSceneView` (локальные км, §3.2.1) числа
   референса отображаются на километровые слои:

| Слой референса | Референс (лок. ед.) | В нашей 3D A/L-сцене (км) | Где в наших фазах |
|---|---|---|---|
| Высота старта | 2500 | Entry 100 км (выше облаков) | Entry start (0.25) |
| Облачный слой | 10…28 | 10…28 км над поверхностью | Entry (25–100 км) → Descent (25→1.5 км), `cloud_vis = smoothstep(5,20,alt_km)` в прототипе |
| Волны/пена/льдины | `detail near 25`, `far 160` | 1.5–25 км (детализация вблизи), `R_km = 6000…35000` для кривизны горизонта | Descent → Touchdown |
| Метель | ниже 10 (`bz = 1 − smoothstep(7,10,alt)`) | ниже 7…10 км | конец Descent → Touchdown |
| Конец снижения | 2.5 (парение) | 0.002 км (2 м — глаз пилота) | Touchdown → Landed |
| Рельеф | 1.5 (0.5 % R) | 0.35 км (константа `LandingTuning.ReliefKm`) | 3D-патч |

- **Почему не тащим 300/2500 в Core:** ядро уже имеет детерминированную высоту в SU и HUD в км
  (100/25/1.5/0). Локальный кадр референса — это **presentation-слой**: в `landing_descent.gdshader`
  он самодостаточен (оверлей/SubViewport), а в 3D-полосе A/L те же пропорции/рецепты (облака 10–28 км,
  метель <10 км, волны/пена только у земли) реализуются в `LandingSceneView` в локальных км вокруг
  сайта (сайт в начале координат, планета — сферическая кривизна `R_km`, `far/near` из §4.3).
- **Что даёт масштаб:** на 100 км — диск/планета и облака сверху; на 25 км — облачный слой и
  горизонт; на 1.5 км — океан/льдины/снег и солнце у горизонта; на 2 м — снежинки/позёмка, снег и лёд.
  Угловой размер горизонта меняется с `sqrt(2·R_km·h)` (см. §4.1), а HUD параллельно меняет единицы
  `ЕД.` → `КМ` — то же ощущение, что в референсе, но в нашей детерминированной шкале.

### 10.4. Атмосфера, облака, океан, снег и метель: что и как упрощено

| Эффект референса | Референс | Наша замена (Compatibility) |
|---|---|---|
| `iChannel0` 128³ volume noise | Pass 1: 128³ тексела, 5 октав, 4…64 ячейки, `hashI`/`noisePer`, `textureLod(iChannel0, fract(p))` | Процедурный `ds_noise3`/`ds_noise1` из `common.gdshaderinc` (2–4 октавы) прямо в шейдерах; **без сэмплеров и sampler3D**. Запекание в `Texture3D` 32³/64³ — только как опция Phase C для Forward+ (в рантайме по `seed`, не ассет), не для Compatibility и не для `landing_descent.gdshader`. |
| `sky()` + `airMass(a,b)` | Аналитическая оптическая масса, `COL_AIR/ZENITH/HALO`, гало `pow(s,12)`, диск солнца | В `landing_descent`: градиент `col_air → col_zenith` по `rd.y`, холодная дымка у горизонта, гало `pow(max(dot(rd,sun),0),12)`, диск `smoothstep(0.9993,0.9996,sd)`, звёзды-хаш на большой высоте, `atmo_vis = 1 − smoothstep(35, 280, alt)`. В `LandingSceneView`: `planet_sky.gdshader` (§3.2.3) + `EMISSION`-rim на сфере; `airMass`-формула остаётся для расчёта тумана/плотности по высоте. |
| Облака 32/64 шагов | 2 сегмента луча, 30–60 сэмплов, `cloud(p)` с банком и двумя октавами | В `landing_descent`: 1–2 value-noise3 по точке поверхности (`cover = smoothstep(0.52, 0.65, cn)`), без шагов; в 3D A/L: `cloud_vis` × fbm-покрытие/вельвет плюс экранный/билборд-слой у горизонта (Phase B — 2–3 слоя, если нужно). |
| Океан: волны/SSS/френель/блик/пена | 3 синуса + chop-`vol`, `cr = pow(0.5+0.5wh,3)`, `F`, `pow(dot(rr,SUN),200)`, `foam` | В `landing_descent`: волны включаются только при `near_foam = smoothstep(90,15,alt)`; `wave` = 2 синуса, `crest = near_wave³`, `F = 0.02+0.98(1−cos_view)^5`, блик `pow(max(dot(reflect(rd,n),sun),0),120)`, пена по `wave + noise`; на большой высоте волны выключены (нет алиасинга). В `ice_planet`: волновой SSS-оттенок по нормали сферы, без геометрии. |
| Льдины | `floe(n)` 3 октавы `vol(n·5/12/60)`, порог `0.7…0.73`, `FLOE_H`, rim | В `ice_planet`: `cover` 4 октавы + `floe_field` 3 октавы, `snow_mix`, ridge-трещины 2 масштабов, `floe_rim`. В `landing_descent`: глобальное поле `n_large + 0.30·n_mid + 0.12·n_fine` на высоте и перспективное 2D-поле по `p.xz` вблизи (`field = mix(far, near, near_blend)`), порог `0.665…0.745`, `floe_rim`. |
| Снег/лёд альбедо+rim | `mix(COL_SNOW, COL_ICE, rim + 0.3·vol)`, `(COL_SUN·dif + COL_AMB·day)` | `ice_planet`: `mix(ice_color, snow_color, snow_mix)`, трещины `crack_color`, холодный `EMISSION`-rim `pow(1−dot(N,V),3)` + `ambient_color·ambient`. `landing_descent`: `ice_col` с `snow_mix`, `crack`, `ice_light`, rim льдин. |
| Метель | 16 сэмплов по `gDepth`, 3D-ячейки, `FLAKE_STRETCH`, `WIND`, `GUSTS`, `RANGE 5…9` | В `landing_descent`: 1–3 слоя экранных hash-ячеек (вытягивание `uv.x + 0.5·uv.y`, `uv.y·2.4`), `step(0.65, h)`, размер `0.095+0.035i`, порыв — одна `ds_noise1`; `amount = 1 − smoothstep(7, 10.5, alt)`. Без проверки глубины (снежинки поверх всего кадра — приемлемо для прототипа/оверлея). В 3D A/L: экранный слой `landing_overlay`/`LandingSceneView` + мировые частицы-билборды (Phase B). |
| Bloom/glow и экспозиция | `col = 1 − exp(−col·1.2)`, `pow(col, 0.4545)` | `landing_descent`: те же `exposure=1.2`, `gamma=0.4545`. `ice_planet` — стандартный spatial-пайплайн Godot (tonemap сцены), как `planet_surface`. |

**Бюджет вызовов шума** (`landing_descent`, на пиксель):
- `quality = 1`: ~5–6 `noise` (2×noise3 поля + 2×noise1 ближних + 1×noise3 облака + 1×noise1 порыв) + 1 слой hash-снежинок;
- `quality = 2` (по умолчанию): ~9–10 `noise` (3×noise3 поля + 3×noise1 ближних + 2×noise3 облака + 1×noise1 пены + 1×noise1 порыв) + 2 слоя снежинок;
- `quality = 3`: ~11–12 `noise` + 3 слоя снежинок.
Это в 2–3 раза меньше цели «≤ 20–25 noise evals/pixel»; `noise3` = 8 хэшей, `noise1` = 4 хэша, хэш-снежинки — по 3 `hash21` на слой. Оригинальный референс: 220 шагов raymarch + 32–64 шага облаков + 16 сэмплов метели, каждый с `vol()`/несколькими октавами — на порядки тяжелее.

### 10.5. `assets/shaders/ice_planet.gdshader` — ледяная планета в полёте

Назначение: замена/дополнение `planet_surface.gdshader` для `PlanetType.Ice` (и, при желании, снежных
вариантов других типов) на `SphereMesh`. Использует `#include "res://assets/shaders/lib/common.gdshaderinc"`
(`ds_noise3`), `TIME` только для медленного дрейфа облаков, никаких текстур/сэмплеров/sampler3D.

| Uniform | По умолчанию | Смысл |
|---|---|---|
| `seed` | `0.0` | Сид планеты (`PlanetData.Seed`); сдвигает покров, льдины, трещины, облака. |
| `speed` | `0.03` | Скорость дрейфа облачных вихрей и волновой фазы (`0` — статично). |
| `ice_threshold` | `0.50` | Порог льда: меньше — больше снежно-ледяного панциря, больше — больше открытого океана. |
| `snow_color` | `(0.76, 0.83, 0.92)` | Снег. |
| `ice_color` | `(0.62, 0.76, 0.86)` | Лёд/фирн. |
| `sea_color` | `(0.01, 0.045, 0.08)` | Тёмная холодная вода. |
| `atmosphere_color` | `(0.50, 0.70, 0.95)` | Холодный ореол/дымка/SSS-оттенок. |
| `crack_color` | `(0.88, 0.95, 1.0)` | Трещины/торосы и кромка льдин (снежура). |
| `cloud_color` | `(0.90, 0.94, 0.98)` | Тонкие облачные вихри. |
| `ambient_color` | `(0.22, 0.32, 0.50)` | Цвет холодной заполняющей подсветки. |
| `ambient` | `0.35` | Сила заполняющей подсветки (0…1), не заменяет ambient сцены. |
| `cloud_amount` | `0.22` | Плотность облачных вихрей (0 — выключить). |
| `rim_strength` | `0.55` | Яркость холодного френелевского ореола (эмиссия по кромке). |
| `roughness_ice` / `roughness_sea` | `0.62` / `0.16` | Шероховатость льда/снега и открытой воды. |
| `sun_direction` | `(0, 0, 1)` | Мировое направление на звезду (как в `planet_surface`); для дневного множителя. |

Реализация: `cover = ice_fbm(n·2.35 + seed, 4)` → `sea_mask`; `floe_field = ice_fbm(n·7.5 + seed·1.7 + drift, 3)`
→ `floe_mask`/`floe_rim` в открытой воде; `snow_field = ice_fbm(n·4.6 + seed·0.73, 3)` → `snow_mix`;
`ridge = max(ice_ridge(n·5.4), 0.65·ice_ridge(n·11.7 + offset))` → `crack`; океан — тёмная вода с
волновым SSS `crest`; облака — `smoothstep(0.56, 0.76, ice_fbm(n·3.15 + drift, 3) + 0.14·cover)`;
`NORMAL`/`VIEW` дают холодный rim в `EMISSION`, `ROUGHNESS` смешивается по `ice_mask` и облакам.
Освещение — стандартное spatial (как `planet_surface`), `sun_direction` даёт `daylight`-множитель
`0.84…1.08`. Ориентировочная стоимость: ~90 value-noise (≈700 хэшей) на пиксель — сопоставимо с
`planet_surface`; при необходимости `cloud_amount = 0` и 3 октавы в `cover`/`floe` удешевляют шейдер.

В `SystemFlightView.BuildScene`: для `PlanetType.Ice` (и снежных миров) выбирать
`ice_planet.gdshader`, передавать `seed = (planet.Seed % 1_000_000) / 1_000_000.0`, цвета из
`PlanetVisuals.Palette` (Ice: `Land` → `snow_color`, `High` → `ice_color`, `Deep` → `sea_color`,
`Atmosphere` → `atmosphere_color`), `sun_direction` обновлять в `UpdatePlanets`; `atmosphere`-ореол
оставить по наличию атмосферы (`planet_atmosphere.gdshader`).

### 10.6. `assets/shaders/landing_descent.gdshader` — полноэкранный прототип снижения

Назначение: `canvas_item`, `ColorRect` на весь экран (слой 80/85 под `Ps1Overlay` 100) или
`SubViewport 320×240`; прототип/оверлей перехода/загрузки/fallback A0. Не заменяет 3D-сцену
`LandingSceneView`, но даёт готовый визуальный референс ощущения и может использоваться как
полноэкранная вставка, пока 3D-патч не готов.

| Uniform | По умолчанию | Смысл |
|---|---|---|
| `progress` | `0.0`, `0…1` | Сглаженный прогресс снижения: `alt = exp(mix(log(2500), log(2.5), progress))`. `0` — высота 2500 (маленький диск), `1` — 2.5 (снег/метель у поверхности). Родитель анимирует сам (например, `Landing.Progress`). |
| `auto_animate` | `false` | Если `true`, шейдер сам считает цикл по `TIME`: `raw = mod(TIME·speed, auto_loop)`, `u = clamp(raw/auto_descent_time, 0, 1)`, `progress = 1 − (1−u)^3` (26 с снижение + пауза до 32 с). |
| `auto_descent_time` / `auto_loop` | `26.0` / `32.0` | Длительность снижения и период цикла в авторежиме. |
| `speed` | `1.0` | Общий множитель времени анимации (волны, снег, дрейф); `0` — статичный кадр для скриншотов. |
| `seed` | `0.0` | Сдвиг всех шумов/снежинок/звёзд. |
| `resolution` | `(640, 480)` | **Фактический размер кадра** в пикселях `FRAGCOORD` (SubViewport 320×240 → `(320,240)`; полноэкранный ColorRect → размер viewport-текстуры). |
| `quality` | `2`, `1…3` | 1 — минимум слоёв (RDP), 2 — по умолчанию, 3 — +октава облаков/льдин и 3-й слой снежинок. |
| `exposure` / `gamma` | `1.2` / `0.4545` | Как в референсе: `col = 1 − exp(−col·exposure)`, `pow(col, gamma)`. |
| `focal` | `1.7` | Фокусное (масштаб картинки/скорость роста диска). |
| `col_air`, `col_zenith`, `col_halo` | `(0.50,0.70,0.95)`, `(0.05,0.08,0.30)`, `(0.85,0.92,1.0)` | Линейные цвета атмосферы (без `source_color`, как константы референса). |
| `col_sea`, `col_sea_sss`, `col_foam` | `(0.01,0.045,0.08)`, `(0.05,0.30,0.32)`, `(0.85,0.90,0.95)` | Океан, SSS-гребень, пена. |
| `col_ice`, `col_snow`, `col_cloud`, `col_flake`, `col_ambient` | `(0.62,0.76,0.86)`, `(0.76,0.83,0.92)`, `(0.72,0.79,0.88)`, `(0.95,0.97,1.0)`, `(0.22,0.32,0.50)` | Лёд, снег, облака, снежинки, холодный ambient. |

Алгоритм (аналитический, без raymarch):
1. `uv = (2·FRAGCOORD.xy − resolution)/resolution.y`, `uv.y = −uv.y` (в Godot 4.7 Compatibility
   `FRAGCOORD` в `canvas_item` приходит с Y вниз; проверено пробой — см. §10.7).
2. Ортонормированный локальный кадр: `up = (0,1,0)`, `fwd = (0,0,−1)`, `side = up × fwd`; камера
   `ww = normalize(mix(−up, fwd − LOOK_DOWN·up, smoothstep(0.35, 0.85, progress)))`,
   `uu = normalize(cross(normalize(mix(fwd, up, pitch_blend)), ww))`, `vv = cross(ww, uu)`, луч
   `rd = normalize(uv.x·uu + uv.y·vv + focal·ww)`, `ro = up·(PLANET_RADIUS + alt)`.
3. Замкнутое пересечение луча со сферой радиуса `PLANET_RADIUS + 0.8` (2–3 dot-операции): даёт
   точный рост диска (от ~18 % высоты кадра при `progress=0` до заполнения при `0.4–0.5`), горизонт
   и наклон камеры без raymarch.
4. При попадании: глобальное поле льда/океана 2–3 `ds_noise3` по `n = normalize(p)`; вблизи
   (`near_blend = smoothstep(45, 12, alt)`) — перспективное 2D-поле по `p.xz`; `ice_mask`, `floe_rim`,
   `crack`; океан с волнами/SSS/френелем/бликом/пеной (только при `near_foam = smoothstep(90, 15, alt)`);
   облачный слой 1–2 `ds_noise3` с порогом `0.52…0.65` и `cloud_vis = smoothstep(5, 20, alt)`;
   дымка `1 − exp(−0.006·t)`; всё умножается на экспозицию/гамму.
5. При промахе: `descent_sky` — звёзды (2 hash-решётки) в космосе, градиент `col_air → col_zenith`
   с гало/диском солнца в атмосфере (`atmo_vis = 1 − smoothstep(35, 280, alt)`), плюс холодный
   ореол вокруг диска (лучи внутри сферы `R + 22`).
6. Метель при `alt < 10.5`: 1–3 слоя экранных hash-снежинок, вытянутых по ветру, и один
   `ds_noise1`-порыв; `amount = 1 − smoothstep(7, 10.5, alt)`.

Использование в коде (эскиз):

```csharp
// ColorRect на весь экран (CanvasLayer layer 80/85) или SubViewport 320×240:
var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/landing_descent.gdshader") };
material.SetShaderParameter("resolution", new Vector2(320, 240)); // фактический размер кадра!
material.SetShaderParameter("auto_animate", true);                // или progress из Landing.Progress
```

### 10.7. Проверка компиляции, кадры и наблюдаемое поведение

Проверено локально в **Godot 4.7.2 stable .NET** (`Godot_v4.7.2-stable_mono_win64_console.exe`,
`--rendering-method gl_compatibility`, OpenGL→ANGLE→D3D11) временной сценой `_tmp_ice_probe.tscn` +
скриптом (удалены после проверки; окно 1200×900, `resolution` = фактический размер viewport-текстуры):

- лог: `PROBE ice_planet loaded` (код 6610 симв.), `PROBE landing_descent loaded` (код 16888 симв.),
  `PROBE frame_size=(1200.0, 900.0)`, `PROBE_OK`, **exit code 0**; ошибок компиляции/выполнения
  GDShader в логе нет;
- сняты кадры `landing_descent` при `progress = 0.0, 0.4, 0.75, 1.0` (`seed = 3`, `quality = 2`,
  `speed = 0`) и кадр `ice_planet.gdshader` на `SphereMesh 96×48` (`seed = 3`, `speed = 0.03`).

| Кадр | Что видно |
|---|---|
| `progress = 0.0` | Тёмный звёздный космос, в центре — маленький ледяной диск (~18 % высоты кадра) с голубым ореолом, тёмным океаном и белыми льдами/облаками. Камера смотрит вниз на планету. |
| `progress = 0.4` (alt ≈ 158) | Диск разросся почти на весь кадр; видны крупные снежно-ледяные массивы, тёмная вода/разводья, облачные пятна; по углам ещё пробивается космос. Камера начинает доворот к горизонту. |
| `progress = 0.75` (alt ≈ 14) | Горизонт с кривизной в верхней половине кадра, голубое небо с солнцем и гало, на поверхности — океан с тёмными разводьями и светлыми льдинами/снегом; метели ещё нет. |
| `progress = 1.0` (alt = 2.5) | Горизонт чуть выше центра, снежно-ледяная поверхность с тёмными трещинами/разводьями, голубое небо с солнцем и гало, по всему кадру — вытянутые снежинки и снежная дымка (метель). |
| `ice_planet.gdshader` | Сфера: белые снежные массивы, тёмно-синий океан с отдельными льдинами, голубые трещины, тонкие облачные вихри, холодный френелевский ореол по кромке; освещение сценовым DirectionalLight + `sun_direction`. |

Замечания по интеграции:
- `resolution` должен совпадать с реальным размером кадра. При `ColorRect` в проекте с `window/stretch/mode =
  canvas_items` (база 640×480, окно 1280×960) `FRAGCOORD` в `canvas_item` приходит в физических
  пикселях окна, поэтому либо используйте `SubViewport` 320×240 / 640×480 (рекомендуется для PS1 и
  предсказуемости), либо выставляйте `resolution` из размера viewport-текстуры. В пробе на 1200×900
  без этого диск уезжал в четверть экрана — это не ошибка шейдера, а несовпадение `resolution`.
- В `canvas_item` Godot 4.7 Compatibility `FRAGCOORD.y` растёт вниз (проверено отладочным кадром:
  верх → `uv.y < 0`); в шейдере стоит `uv.y = −uv.y`. При переносе на другую версию/рендер проверьте
  ориентацию по кадру `progress = 1.0` (горизонт должен быть выше центра, небо — сверху).
- В `landing_descent` снежинки рисуются поверх всего кадра без проверки глубины (как дешёвый
  screen-space слой); для 3D A/L-полосы `LandingSceneView` стоит добавлять мировые частицы/оверлей
  только у земли (`alt < 10 км`), а `landing_descent` использовать как оверлей/прототип/fallback.

### 10.8. Что перенять в 3D-полосу A/L (следующие шаги)

1. **`LandingSceneView` (Phase A, §5.1):** заменить/дополнить текущий `planet_terrain` для ледяных
   миров рецептами `ice_planet`/`landing_descent`: океан/льдины/трещины по `HeightSu` + `Elevation01`
   (или отдельной `IceCover01(dir)` в `PlanetTerrain`), облачный слой 10–28 км (2–3 экранных/билборд-
   слоя или fbm-проекция на небо/горизонт), метель ниже 10 км (частицы + экранный gust-оверлей),
   солнце у горизонта + `exposure/gamma`-тон для локальной сцены (или filmic tonemap Godot).
2. **`PlanetVisuals`/`SystemFlightView`:** `PlanetType.Ice` → `ice_planet.gdshader`; для
   `Oceanic/Jungle` можно переиспользовать океан/облака/льдины с другой палитрой; `Rocky/Desert/
   Barren` → `barren_planet.gdshader`; `Volcanic` — `barren_planet` с `heat`.
3. **Оверлей перехода:** `landing_descent.gdshader` можно подключить уже в Phase A0 как полноэкранный
   переход (8 с, `progress` из `Landing.Progress`) под `Ps1Overlay`; при переходе на 3D A/L-сцену —
   оставить как fallback/загрузочный экран.
4. **Сеть/сохранение:** визуал не влияет на `LandingSnapshot`/golden; `progress` — presentation-only
   (вычисляется из `Landing.Progress`), в снимок не добавляется.
5. **Performance-бюджет под RDP:** для `landing_descent` — `quality = 1`, `resolution` 320×240/640×480,
   `SubViewport` с `render_target_update_mode = UPDATE_WHEN_VISIBLE`; для `ice_planet` — 3 октавы
   `cover`/`floe` и `cloud_amount = 0` при просадке; для 3D A/L — без raymarch/128³, только
   вершинный патч + fbm-шейдеры + экранный слой, как в §4.2–4.3.

---

## 11. Дополнение: улучшенный Barren terrain — рейтрейсинг холмов для фона посадки

**Источник:** `docs/ref-barren-terrain.glsl.txt` — референс владельца проекта (Shadertoy-style
raymarch «improved Barren planet surface / alien desert landscape»). По нему добавлен
`assets/shaders/landing_barren_terrain.gdshader` — полноэкранная `canvas_item`-сцена рельефа для
фона посадки/снижения, загрузочного экрана или 2D-вставки (без текстур, `iChannel`, TAA-истории и
`iMouse`).

### 11.1. Что берём из референса

- **Рельеф:** `terrain(p)` — 5-октавный value-noise FBM с поворотом
  `m2 = mat2(0.8, 0.6, -0.6, 0.8)`, `p = m2·p·2.95`, амплитудой `z *= -0.4`, `zscl *= 0.8`,
  `zz` от 5; на октаве `d = pow(abs(n.yz), zz)`, `d -= smoothstep(-0.5, 1.5, n.yz)`,
  `rz += z·n.x / (dot(d, d) + 0.85)`; в конце `rz /= smoothstep(1.5, -0.5, rz) + 0.75`.
  Производные `n.yz` дают эрозионную «слоистость» хребтов.
- **Сцена:** `map(p) = p.y − terrain(p.zx·0.07)·2.7 − 1`, `FAR = 400`; камера
  `ro = (650, 10 + sin(t·0.2)·0.25, −t)`, медленный панорамный доворот; `ITR = 90`.
- **Шейдинг:** нормаль — 4 конечные разности (`map` в тетраэдральных смещениях); bump — 3-октавный
  градиентный шум по `p·3`; кривизна — 4 пробы `map`; BRDF: `amb = (0.10, 0.11, 0.12)`,
  `backlight = (0.15, 0.05, 0.04)`, диффуз `2.3·(0.9, 0.4, 0.25)`; базовый камень `(0.25, 0.25, 0.3)`
  + бирюзовые блики кривизны `(0.25, 0.6, 0.5)` + тёплый контровой свет.
- **Атмосфера:** тёплый туман `den = 0.3·exp(−ro.y)·(1 − exp(−ds·rd.y))/rd.y`, цвет
  `mix((0.5,0.2,0.15)·1.2, (1.1,0.6,0.45)·1.3, pow(sdt,2) + mx·0.5)`; горизонт-рассеяние
  `sd = max(dot(lgt, rd)·0.5 + 0.5, 0)` с тремя степенями (`pow(hori,200)·(1,0.7,0.5)·3`,
  `pow(hori,25)·(1,0.5,0.25)·0.3`, `pow(hori,7)·(1,0.4,0.25)·0.8`); звёздное поле (hash);
  `lgt = (-0.523, 0.41, -0.747)`; пост: `pow(col, (0.93,1,1))`, 20 % `smoothstep`, виньетка
  `pow(16·qx·qy·(1−qx)·(1−qy), 0.1)·0.9 + 0.1`.

### 11.2. Как это дополняет `barren_planet.gdshader`

| Слой | Шейдер | Задача |
|---|---|---|
| Орбита/диск планеты | `barren_planet.gdshader` (spatial, сфера) | Крупный план планеты с орбиты/в O-полосе: кратеры, реголит/базальт, жар, нормали по градиенту. |
| Фон посадки/снижения, горизонт | `landing_barren_terrain.gdshader` (canvas_item, полный экран) | Ландшафт «от первого лица»: слоистые эродированные хребты, тёплый свет/дымка, контровой свет, бирюзовая кривизна, звёзды; используется как A0/фон/загрузка или как визуальный эталон для 3D A/L-сцены. |
| 3D A/L-полоса (Phase A/B) | `LandingSceneView` + `PlanetTerrain` | Ту же формулу `terrain`/кривизны/дымки можно портировать в вершинный heightfield-патч (локальные км) и в `planet_terrain.gdshader`: цвет камня + бирюзовые гребни по кривизне + тёплый туман/рассеяние у горизонта. |

Палитра согласована: `rock_color`, `curvature_color`, `ambient_color`, `backlight_color`, `sun_color`,
`fog_color_a/b` — общие для фона и 3D-патча; при посадке на Rocky/Desert фон и поверхность читаются
как одна планета.

### 11.3. `assets/shaders/landing_barren_terrain.gdshader`: устройство и uniform-ы

- `shader_type canvas_item; render_mode blend_mix;` — один полноэкранный проход; `FRAGCOORD.y`
  переворачивается (`uv.y = -uv.y`), как в `landing_descent.gdshader` (§10.7).
- `bt_noised(vec2)` — value-noise с **аналитическими производными** (квинтическая интерполяция,
  4 `bt_hash12` на выборку); `bt_terrain` — 5 октав (или `terrain_octaves`) по формуле референса;
  `bt_map`; `bt_normal` (4 tap, eps 0.22); `bt_bump_grad` (3 октавы `bt_noised`, опционально);
  `bt_curvature` (4 вызова `bt_terrain`, опционально); `bt_sky` (градиент, звёзды по направлению
  луча, гало/диск солнца, горизонт-рассеяние); марш с ранним выходом для лучей выше `TERRAIN_CEIL`.

| Uniform | По умолчанию | Назначение |
|---|---|---|
| `resolution` | `(640, 480)` | Фактический размер кадра (SubViewport 320×240 → `(320,240)`; для полноэкранного ColorRect — размер viewport-текстуры). |
| `seed` | `0.0` | Сдвиг рельефа, bump, звёзд (не меняет композицию камеры кардинально). |
| `speed` | `1.0` | Скорость движения камеры/панорамы: `t = TIME·speed` (0 — статичный кадр). |
| `quality` | `2` (1…3) | Число шагов марша: **24 / 40 / 64** (вместо 90 у референса). |
| `iterations_override` | `0` | `0` — авто по `quality`; `>0` — ручное число шагов (клампится в 8…128) для профилирования/арта. |
| `terrain_octaves` | `5` (3…5) | Октавы `bt_terrain`; 4 удешевляет каждый вызов на 20 %. |
| `use_bump` | `true` | 3-октавный bump по `p.zx·3` (3 вызова `bt_noised`); `false` — экономия на RDP. |
| `use_curvature` | `true` | 4 пробы `bt_terrain` для бирюзовых гребней/теней впадин; `false` — экономия. |
| `time_override` | `-1.0` | `>= 0` — фиксированное время (детерминированные кадры/прогресс от родителя); `-1` — `TIME·speed`. |
| `light_dir` | `(-0.523, 0.41, -0.747)` | Направление на солнце (нормализуется в шейдере). |
| `rock_color` | `(0.25, 0.25, 0.30)` | Базовый камень. |
| `curvature_color` | `(0.25, 0.60, 0.50)` | Бирюзовые блики выпуклостей/гребней. |
| `ambient_color` | `(0.10, 0.11, 0.12)` | Заполняющий свет. |
| `backlight_color` | `(0.15, 0.05, 0.04)` | Тёплый контровой/отражённый свет. |
| `sun_color` | `(2.07, 0.92, 0.575)` | Диффузный свет солнца `2.3·(0.9, 0.4, 0.25)`. |
| `fog_color_a` / `fog_color_b` | `(0.60, 0.24, 0.18)` / `(1.43, 0.78, 0.585)` | Тёплый туман: тень/предгорья → свет/солнце. |
| `space_color` / `star_color` | `(0.010, 0.013, 0.028)` / `(0.85, 0.90, 1.0)` | Космос и звёзды. |
| `fog_density` | `0.30` | Плотность тумана (в шейдере `den` дополнительно ×6 для читаемости на 640×480). |
| `bump_strength` | `0.075` | Сила возмущения нормали от bump-градиента. |
| `exposure` | `1.0` | Экспозиция до гамма-поста. |

Пост: `1 − exp(−col·exposure)` → `pow(col, (0.93, 1, 1))` → `mix(col, smoothstep(col), 0.2)` →
`pow(col, 1/2.2)` → виньетка `pow(16·qx·qy·(1−qx)·(1−qy), 0.1)·0.9 + 0.1`. Временного сглаживания
(TAA rollback) нет: при быстром движении камеры дальние гребни могут слегка «мерцать» — для фона
использовать медленный `speed` (0.2–1.0) или статичный кадр.

### 11.4. Стоимость и рекомендации для Godot Compatibility

- Один вызов `bt_terrain` (5 октав) = 5 `bt_noised` = 20 `bt_hash12`; `bt_noised` в bump — 4 хэша.
- Оценка на **пиксель рельефа** (лучи неба выходят после 1 пробы `bt_map` + hash-звёзд):
  - `quality = 1`: марш 24 + нормаль 4 + кривизна 4 = 32 `terrain` + 3 bump ≈ **163 `noised` ≈ 652 хэша**;
  - `quality = 2` (по умолчанию): 40 + 4 + 4 = 48 `terrain` + 3 bump ≈ **243 `noised` ≈ 972 хэша**;
  - `quality = 3`: 64 + 4 + 4 = 72 `terrain` + 3 bump ≈ **363 `noised` ≈ 1452 хэша**;
  - `use_curvature = false`: −4 `terrain` (−20 `noised`); `use_bump = false`: −3 `noised`;
    `terrain_octaves = 4`: −20 % на каждый `terrain`. По числу FBM-вызовов: q1 ≈ 35, q2 ≈ 51, q3 ≈ 75
    на пиксель рельефа (цель ~30–50 для q1/q2; q3 — для скриншотов/мощного GPU).
- Для RDP/ANGLE: рисовать сцену в **`SubViewport 320×240`** (или 640×480) с `quality = 1..2`,
  `use_curvature = false` при необходимости, `speed` небольшой; либо использовать её как
  **загрузочный/переходный оверлей** на 1–2 с, а не постоянный фон полёта. Один полноэкранный
  `ColorRect` под `Ps1Overlay` (слой 100) автоматически получает пикселизацию/дизер PS1.
- Так как `iChannel`/TAA-истории нет, шейдер детерминирован по `seed`/`time_override` и не зависит
  от предыдущих кадров; для скриншотов удобно `speed = 0`, `time_override = 0/6/12`.

### 11.5. Проверка

Проверено локально в **Godot 4.7.2 stable .NET**, `--rendering-method gl_compatibility`
(OpenGL→ANGLE→D3D11), временная сцена `zz_bt_probe.tscn` + `zz_bt_probe.gd` (удалены; окно 1200×900,
`resolution` = фактический размер viewport-текстуры, `seed = 3`, `quality = 2`):
- лог: `ZZ_BT shader loaded` (13415 симв.), кадры `zz_bt_t00.png`, `zz_bt_t06.png`, `zz_bt_t12.png`,
  `zz_bt_q1.png`, `ZZ_BT_OK`, **exit code 0**; ошибок компиляции/выполнения GDShader нет;
- визуально: слоистые эродированные хребты и скалы на переднем плане, уходящие к горизонту гряды,
  тёплый персиково-оранжевый туман и контровой свет, бирюзовые блики на выпуклых гребнях,
  тёмное звёздное небо с крупным гало солнца слева-сверху, виньетка; при `time_override = 6` и `12`
  камера смещается вдоль `−z` и панорамирует, открывая новые хребты; `quality = 1` (24 шага) даёт
  более близкий горизонт с дымкой (меньше дальних гребней), но сохраняет характер картинки.
- Применение: фон/оверлей посадки в `LandingOverlay`/`LandingSceneView` (A0/fallback), загрузочный
  экран перехода, либо эталон для переноса формулы `terrain`/кривизны/дымки в 3D-патч Phase A/B.

---

## 12. Дополнение: coast/shoreline — биом берега и прибоя

**Источник:** `docs/ref-coast-terrain.glsl.txt` — референс владельца проекта «coast/shores terrain»
(raymarch скал, моря и светящейся кромки прибоя). По нему добавлен
`assets/shaders/landing_coast_terrain.gdshader` — полноэкранная `canvas_item`-сцена побережья без
текстур и `iChannel`.

### 12.1. Как устроен берег в референсе

- **Шум:** `noise(p)` — 3 октавы `sin(p.x + sin(2·p.y))` с поворотом
  `m2 = mat2(0.8, 0.6, -0.6, 0.8)`, `p = m2·p·f + 0.6`, `f *= 1.2`, `res/3`;
  `noised(p)` добавляет аналитическую производную `dres += cos(a)·(1, 2cos(2p.y))·J`, где `J`
  накапливает `m2·f`; `fbmabs(p)` — октавы `abs(noise(p·f)+0.5)/f`, `f *= 2`, поворот `im2`.
- **Скалы:** `terrainIq(p)` — 6 октав iq-эрозии: `n = noised(p)`, `d += n.yz`,
  `a += b·n.x / (1 + dot(d,d))`, `b *= 0.5`, `p = m2·p·2`; результат `0.3·a + 0.5`.
  Альтернативы для другого характера рельефа: **swiss turbulence** (многослойная «альпийская»
  турбулентность с весами по высоте) и **jordan turbulence** (гребневая турбулентность с затуханием
  от высоты) — в референсе они даны как замена `terrainIq` для более зубчатых скал; в нашем шейдере
  оставлен `terrainIq`, альтернативы — задел для Phase B (биом «утесы/фьорды»).
- **Море:** `sea(p)` — 8 октав `(1 − abs(noise(p·f + 0.9·time)))/f` с доменным сдвигом
  `p -= vec2(-0.01, 0.04)·(r − 0.2·time/(0.1 − f))`; результат `r/4 + 0.5`.
- **Единая карта:** `d1 = p.y − 0.1·p.z + 0.2 − rocks(p.xz)`, `d2 = p.y − 0.4·sea(p.xz)`,
  **`dh = d2 − d1`**, `map = min(d1, d2)`. `dh < 0` — ближе море (вода), `dh > 0` — ближе скала;
  узкая полоса `dh ∈ (−0.02, 0)` — линия прибоя.
- **Шейдинг:** `k = rocks(pos.xz)·2`; `r = max(dot(normal_rocks, li), 0.05)/2`; на кромке
  `r += 0.5·exp(20·dh)` при `dh < 0 && dh > -0.02`; цвет скалы `vec3(r·k², r·k, r·0.8)` (зелёный →
  бурый/красный от `k` и света). При `dh < 0.02` (вода): нормаль `normal_sea` (eps 0.002, вертикаль
  0.004), `nor = reflect(rd, nor)`, тёплое свечение берега `vec3(0.9, 0.2, 0.05)·dh·0.4`, блик
  `pow(max(dot(li, nor), 0), 5)·vec3(0.8)`, отражение неба `0.2·sky(nor.xz/(0.5+nor.y))`.
  База `col = 0.1 + col1`; при промахе — `sky(rd.xz·(0.1 + rd.y))`; шаг `t += h`, `precis = 0.001`,
  `maxd = 35`, 128 шагов; свет `li = normalize(-2, 2, -4)`; камера `ro = (0, 2, -2 + 0.2·time)`.
- **Где применять:** берега океанических/ледяных планет (`Oceanic`, `Ice`, влажные `Jungle`), а также
  озёрные/высохшие берега пустынных миров (`Desert`/`Rocky` с палитрой сухих скал и «озером» из
  соли/грязи) — как фон снижения на финальных 1.5–25 км, загрузочный экран или 2D-вставку перед
  `LandingSceneView`.

### 12.2. `assets/shaders/landing_coast_terrain.gdshader`: адаптация и uniform-ы

- **Сохранено:** `coast_noise`/`coast_noised` (3 sin-октавы, `M2`, `f *= 1.2`), `coast_fbmabs` +
  `coast_sky` (sin-палитра), `coast_sea` (октавы и доменный сдвиг), `coast_rocks = terrainIq`,
  `coast_map` с `min(d1,d2)` и `dh`, нормали конечными разностями, ветка воды с отражением/бликом/
  свечением/небом, база `0.1`, `t += h`, `precis = 0.001`.
- **Адаптации:** `time = -t_anim` (как `time = -iTime` в референсе); в `coast_map` знак z-слагаемого
  скалы инвертирован (`+0.1·p.z` вместо `−0.1·p.z`) — это эквивалент «z-x swap with −z» трансформа
  камеры референса, чтобы берег поднимался впереди по курсу; камера стартует над водой
  (`ro ≈ (0.35·sin(0.10·t), 2.2, 7.5 − 0.12·t)`) и медленно идёт к линии прибоя. В воде знаменатель
  неба ограничен `max(0.5 + refl.y, 0.1)`. Добавлены экспозиция, гамма и лёгкая виньетка.
- **Октавы/шаги/стоимость:** `rock_octaves` 1…6 (по умолчанию **4** вместо 6), `sea_octaves` 1…8
  (по умолчанию **4** вместо 8), `sky_octaves` 2…6 (по умолчанию **4** вместо 8), шаги марша
  **36 / 56 / 80** для `quality = 1 / 2 / 3` (вместо 128), `max_distance` 28 (вместо 35).
  Один `coast_map` = `rock_octaves` вызовов `coast_noised` + `sea_octaves` вызовов `coast_noise`
  (по 3 sin-октавы каждый): q2 ≈ 24 sin-октавы на шаг; типичный пиксель земли/воды — 8–25 шагов +
  нормаль (4+4 вызова) ≈ 250–600 sin-октав; небо/даль — до 56 шагов, но без нормалей. Для RDP:
  `quality = 1`, `rock_octaves = 3`, `sea_octaves = 3`, `sky_octaves = 3`, рисовать в
  `SubViewport 320×240`; `tree/cloud`-слоёв здесь нет.
- **Uniform-ы:** `resolution` (фактический размер кадра), `seed`, `speed`, `quality` (1..3, по
  умолчанию 2), `iterations_override` (0 — авто, 8..128), `rock_octaves` (4), `sea_octaves` (4),
  `sky_octaves` (4), `max_distance` (28), `time_override` (−1 — `TIME·speed`, `>=0` — фиксированный
  кадр), `light_dir` (`normalize(-2,2,-4)`), `shore_glow_color (0.9,0.2,0.05)`, `specular_color (0.8)`,
  `base_color (0.1)`, `sky_tint (1,1,1)`, `exposure (1.0)`, `gamma (0.4545)`.

### 12.3. Проверка

Godot 4.7.2 .NET, `--rendering-method gl_compatibility` (ANGLE→D3D11), временная сцена
`zz_coast_probe.tscn/.gd` (удалена; окно 1200×900, `resolution` = размер viewport-текстуры,
`seed = 3`, `quality = 2`): `ZZ_COAST shader loaded`, `ZZ_COAST_OK`, **exit code 0**, ошибок
GDShader нет. Кадры при `time_override = 0, 4, 8` и `quality = 1`: на переднем плане — волнистая
поверхность моря с бликами/отражением неба, за ней — поднимающийся каменистый берег с бугристыми
скалами и светлой кромкой прибоя, на горизонте — голубое небо с sin-палитрой; при `t = 4, 8` камера
приближается к берегу. `quality = 1` (36 шагов, 3+3+3 октавы) сохраняет композицию, но берег и
дальние скалы грубее.

---

## 13. Дополнение: forest/lakes/clouds — лесной и озёрный биом

**Источник:** `docs/ref-forest-terrain.glsl.txt` — референс владельца проекта «terrain with forest,
lakes, clouds» (multi-pass: сцена + motion blur репроекцией). По нему добавлен
`assets/shaders/landing_forest_terrain.gdshader` — полноэкранная `canvas_item`-сцена леса, озёр,
облаков и солнца (без текстур, `iChannel`, TAA и motion blur).

### 13.1. Как устроен референс и что упрощено

- **FBM:** `0.5·noise(p) + 0.25·noise(M3·p·2.02) + 0.125·noise(M3·p·2.03) + 0.0625·noise(M3·p·2.01)`
  с матрицей `M3 = mat3(0,0.8,0.6; −0.8,0.36,−0.48; −0.6,−0.48,0.64)`; в шейдере — 3D value-noise
  `f_noise3` (8 хэшей) и `f_fbm` (4 вызова).
- **Envelope + lake mask:** в референсе `isLake = 1 − smoothstep(0.62, 0.72, noise(0.001·p.zx))`,
  `envelope = 0.1 + isLake·0.9·noise(0.01·p.xz)`; `mapTerrain = p.y − envelope`. В нашей адаптации
  `lake` — маска озёрной котловины (низкочастотный 2D-шум, порог `0.38…0.52`), а высота
  `env = mix(landH, lakeBed, lake)`, где `landH = 0.12 + 0.86·hills` (два октавных 2D-шума),
  `lakeBed = 0.06 + 0.04·hills`; `lake` одновременно гасит лес (`1 − lake`) и включает воду.
- **Рельеф:** `raymarchTerrain` — `h = p.y − env(p.xz)`, шаг `t += h`, нормаль конечными разностями
  (eps 0.045). Шаги **24 / 36 / 52** для `quality = 1 / 2 / 3` (вместо 80), `max_distance = 40`
  (вместо 50); лучи выше потолка рельефа выходят после первой пробы.
- **Лес (вместо 512-шагового объёма):** слой крон из **4 / 7 / 10 срезов** вдоль луча перед точкой
  рельефа (билборд-fbm подмена объёма). На срезе: `r = (p.y − env)/tree_height` (0…1), маска
  `cluster = noise2(p.xz·2.15)` и мелкая крона `cell = noise2(p.xz·5.4 + p.y·3.1)`;
  `den = smoothstep(0.30, 0.62, cluster) · verticalProfile(r) · (0.55 + 0.45·cell)`, где
  `verticalProfile = smoothstep(0,0.12,r)·(1 − 0.88·smoothstep(0.62,1,r))`; осенняя палитра
  `mix(tree_green, tree_gold, gold_mix)`, `gold_mix` от `low` (озёрной маски), `cell` и `cluster`;
  sun-side освещение `(0.38 + 0.22·lig.y + 0.34·cell + 0.36·facing)`; альфа
  `1 − exp(−den·30·slice_len)` с фронт-to-back композитингом. При необходимости объём можно поднять
  до 16–24 срезов (quality 4/настройка) или заменить на 2D-билборды крон — стоимость линейна по срезам.
- **Вода/озеро:** при `lake > 0.5` — рябь по 2D-шуму, френель, отражение `forest_sky(refl)`, тёплый
  солнечный блик `pow(dot(refl, lig), 90)`, пена/светлая кромка у берега; при озере деревья в срезе
  пропускаются (`lake_s > 0.45`).
- **Облака (вместо 64-шагового raymarch):** 2.5D-слой на высоте `cloud_height = 2.9`: проекция луча
  на плоскость облаков, `d = smoothstep(0.10, 0.44, profile − 1.45·fbm(p·0.23))`, второй сэмпл
  `d_sun` в стороне солнца даёт «sun-facing glow» (`lit = 0.45 + 0.85·(d − d_sun) + 0.55·dot(rd,lig)`),
  цвет `mix(cloud_dark, cloud_light, lit)`, у горизонта покров сходит на нет. Считается только для
  лучей в небо (1–2 вызова `f_fbm`, т.е. 4–8 `f_noise3`). При желании 10–16 шагов слоёного марша
  облаков можно добавить как `quality = 3`-ветку, но для RDP оставлен дешёвый 2.5D-вариант.
- **Камера и пост:** путь референса `ro = (32·cos(0.2 + 0.1125·t), 1.2, 32·sin(0.1 + 0.12375·t))`,
  взгляд на следующую точку пути, `roll = 0.3·cos(0.07·t)` (регулируется `roll_amount`), `focal = 1.75`;
  цель по высоте поднята до `0.90` (вместо `y·0.2`), чтобы в кадр входили кроны на фоне неба, облака
  и солнце. Пост: `1 − exp(−col·exposure)`, гамма, мягкий `smoothstep`-контраст (0.22), десатурация
  0.2, тинт `(1.06, 1.05, 1.0)`, виньетка. Motion blur (32 тапа репроекции) и TAA-история удалены.

### 13.2. `assets/shaders/landing_forest_terrain.gdshader`: uniform-ы

| Uniform | По умолчанию | Назначение |
|---|---|---|
| `resolution` | `(640, 480)` | Фактический размер кадра (SubViewport 320×240 → `(320,240)`). |
| `seed` | `0.0` | Сдвиг рельефа, озёр, крон, облаков. |
| `speed` | `1.0` | Скорость облёта/дрейфа (`TIME·speed`); 0 — статичный кадр. |
| `quality` | `2` (1…3) | Шаги рельефа 24/36/52 и срезы леса 4/7/10. |
| `iterations_override` | `0` | 0 — авто; 8…80 — ручное число шагов рельефа. |
| `max_distance` | `40.0` | Дальность марша рельефа (вместо 50). |
| `time_override` | `−1.0` | `>= 0` — фиксированное время (кадры/отладка); −1 — `TIME·speed`. |
| `tree_height` | `0.44` | Высота слоя крон над рельефом. |
| `cloud_height` | `2.9` | Высота 2.5D-слоя облаков. |
| `cloud_amount` | `0.85` | Плотность облаков (0 — выключить). |
| `roll_amount` | `1.0` | Множитель крена камеры. |
| `light_dir` | `normalize(0.7, 0.4, 0.2)` | Направление на солнце. |
| `sky_zenith_color` / `sky_horizon_color` | `(0.10,0.28,0.62)` / `(0.80,0.64,0.44)` | Градиент неба. |
| `sun_color` / `sun_glow_color` | `(1.0,0.86,0.62)` / `(1.0,0.55,0.24)` | Солнце и гало. |
| `ambient_sky` | `(0.26,0.36,0.52)` | Холодный заполняющий свет. |
| `ground_green` / `ground_dry` | `(0.17,0.28,0.10)` / `(0.40,0.30,0.15)` | Трава/лесная подстилка и сухая земля/пляж. |
| `tree_green` / `tree_gold` | `(0.08,0.24,0.08)` / `(0.90,0.48,0.08)` | Осенняя палитра крон (зелень → золото). |
| `water_deep` / `foam_color` | `(0.03,0.10,0.15)` / `(0.86,0.90,0.88)` | Глубина озера и пена/кромка. |
| `cloud_light` / `cloud_dark` | `(1.0,0.96,0.88)` / `(0.32,0.40,0.56)` | Освещённые и теневые облака. |
| `exposure` / `gamma` | `1.0` / `0.4545` | Экспозиция и гамма-пост. |

### 13.3. Стоимость и проверка

- **Оценка (quality = 2):** луч в небо — 1 шаг рельефа (2 коротких 2D-шума) + 2 вызова `f_fbm`
  (8 `f_noise3` = 64 хэша) на облака; луч в землю/воду — 8–20 (до 36) шагов × 2 2D-шума + нормаль
  (4×2 2D-шума) + 7 срезов леса × 3 2D-шума (≈ 50–100 коротких 2D-noise, 200–400 хэшей) + при
  попадании в воду нормаль воды (4×2 2D-шума). Это в разы дешевле 80 шагов рельефа + 512 шагов
  объёма леса + 64 шага облаков + 32 тапа motion blur референса. Для RDP: `quality = 1` (24 шага,
  4 среза), `SubViewport 320×240`, при необходимости `tree_height`/`cloud_amount` меньше.
- **Проверка:** Godot 4.7.2 .NET, `--rendering-method gl_compatibility` (ANGLE→D3D11), временная
  сцена `zz_forest_probe.tscn/.gd` (удалена; окно 1200×900, `resolution` = размер viewport-текстуры,
  `seed = 3`, `quality = 2`): `ZZ_FOREST shader loaded`, `ZZ_FOREST_OK`, **exit code 0**, ошибок
  GDShader нет. Кадры `time_override = 0, 14, 28, 42` и `quality = 1`: холмистый рельеф с
  осенними зелёно-золотыми кронами (срезы леса), тёмно-синие озёра с отражением/бликами (кадр 42 —
  крупный водоём с солнечным гало), кучевые облака в голубом небе, тёплый горизонт; на `quality = 1`
  меньше срезов крон и грубее облака. Шейдер дополняет `barren_planet`/`landing_barren_terrain`
  (Rocky/Desert) и `ice_planet`/`landing_descent` (Ice/Oceanic): для `Jungle` и влажных `Oceanic`
  он даёт зелёно-озёрный вариант фона посадки.
