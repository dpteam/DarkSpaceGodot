# Dark Space — процедурная генерация космоса: исследование и проект (SpaceEngine-подобная модель)

**Дата:** 2026-12-14
**Статус:** design-only. Создан только этот документ; существующий код, тесты, шейдеры и другие docs не менялись.
**Область:** `src/Core/Utils`, `src/Core/Generation`, `src/Core/Data`, `src/Core/Systems/Orbital`,
`src/Core/Simulation`, `src/Gameplay/Ship/SystemFlightView.cs`, `src/UI/Widgets/PlanetVisuals.cs`,
`assets/shaders/*`, а также сверка с `docs/landing-plan.md`, `docs/scale-physics-plan.md`,
`docs/unification-plan.md`, `docs/gameplay-audit.md`, `docs/simulation-replay.md`.

**Формулировка владельца (контур GENERATION):**
> Процедурная генерация — детерминированный хаос: PRNG с уникальным seed для каждого объекта; иерархическое
> октодерево звёзд (верхние уровни — самые яркие звёзды, нижние заполняют пространство более слабыми);
> фрактальный шум рельефа и облаков — многооктавный FBM + Ridged Multifractal + Worley/crater noise с
> уникальными для каждой планеты параметрами; кубическая проекция планет (грань куба — корень квадродерева,
> узлы — участки поверхности); LOD-квадродерево с подразделением по близости камеры вплоть до 1 мм/пиксель
> без хранения всей планеты; аналитические нормали через производные функции шума, а не конечные разности.

---

## 0. Краткое резюме (TL;DR)

1. **Что уже есть:** детерминированный `DeterministicRandom` (SplitMix64) и `SeedHelper` (FNV-1a + SplitMix);
   плоская генерация галактик (`GalaxyGenerator`: 256 галактик, 40–400 систем) и систем
   (`StarSystemGenerator`, `PlanetGenerator`) с сидами-цепочкой; Кеплеровы орбиты и `SystemScale` варианта C
   (орбиты 200…8099 SU, планеты 0.012–0.24 SU, звёзды 0.6–3.0 SU); 7 процедурных планетных spatial-шейдеров,
   выбираемых в `SystemFlightView.CreatePlanetMaterial` по `PlanetType`; 9 полноэкранных 2D-шейдеров
   `landing_*` (это **canvas_item-реймарчи, а не 3D-рельеф**) и библиотека `common.gdshaderinc`.
2. **Чего нет (главные разрывы с видением):**
   - галактика — **плоский список** индексов `0..StarCount-1` без октодерева, без координатной сетки и без
     иерархии яркости; `GalaxyData.Density` генерируется, но **нигде не используется**; звёзды «размазаны»
     по индексам, локальный поиск соседей — только перебор всех систем;
   - **нет C#-шума вообще** (ни value/Perlin/fBm/ridged/Worley), нет `PlanetTerrain`, нет аналитических
     производных в ядре; `docs/landing-plan.md` — **проект, а не реализация** (`PlanetTerrain`,
     `LandingSiteGenerator`, `LandingPhase`, `LandingSceneView` в коде отсутствуют);
   - **сид планеты в полёте не совпадает с сидом планеты** (`WorldSeed % 7919 + i·13.37` против
     `PlanetData.Seed`), поэтому рисунок на орбите, в меню и на посадке разный;
   - шейдеры планет используют **3D value-noise** (`hash13` Дэйва Хоскинса + smoothstep-интерполяция) и
     `planet_surface`/`boiling`/`ice` ridged; часть (`earthlike_planet`, `earthlike_ocean`, `gas_giant_planet`)
     — широтно-долготные ячейки; **Worley/cellular нет нигде**, «кратеры» есть только в `barren_planet`
     (самописная 3×3×3 синус-сумма, нормаль — конечными разностями);
   - **аналитические производные** есть только в 2D-шейдерах `landing_barren_terrain` (`bt_noised`),
     `landing_coast_terrain` (`coast_noised`), `rover_camera_lunar` (`rc_noised`); в `common.gdshaderinc`
     их нет; `snoise` в `star_plasma` — это имя value-noise функции, а не симплекс-шум;
   - кубической сферы, квадродерева, чанков, LOD и стриминга поверхности нет;
   - «прыжок» в ядре работает на уровне **галактики** (`SetCurrentSystem(targetGalaxy, 0)`), а не системы.
3. **Рекомендуемая стратегия:** не ломать существующие генераторы и golden снимка. Добавить **параллельные
   детерминированные слои** в чистом C#: (а) `GalaxyOctree` с 64-битными ключами ячеек и ленивым
   иерархическим запросом соседей; (б) `Noise`/`PlanetTerrain` с 32-битным целочисленным хэшем и
   аналитическими градиентами; (в) `CubeSphere`-математику и `PlanetChunkSampler` в Core, рендер чанков —
   в Presentation. Старый каталог систем остаётся для сейвов/текущей системы до отдельной миграции.
4. **Порядок работ:** сначала фундамент шума и `PlanetTerrain` (нужен `landing-plan.md` Phase A), затем
   MVP-чанки вокруг площадки, затем `GalaxyOctree` (чистое ядро + тесты, без немедленной замены UI),
   и только потом полное 6-гранное квадродерево/стриминг и миграция карты/прыжков на октодерево.

---

## 1. Аудит существующего кода (факты, сверенные с репозиторием)

### 1.1. Детерминированный PRNG и сиды

| Компонент | Файл | Что реально делает |
|---|---|---|
| `DeterministicRandom` | `src/Core/Utils/DeterministicRandom.cs` | SplitMix64: `state += 0x9E3779B97F4A7C15`, затем два умножения-ксора (`Mix1/Mix2`). Методы: `NextUInt64`, `NextUInt32` (старшие 32 бита), `NextInt(min,max)` через `% range` (есть смещение по модулю, для вероятностей это допустимо, но для точных порогов нужно помнить), `NextLong`, `NextDouble()` = 53 старших бита × 2⁻⁵³, `NextFloat`, `NextBool(p)`, `Pick`, `NextGaussian` (Box—Muller с кэшем `_spareGaussian`), `Shuffle`. Конструктор `(parentSeed, salt)` → `SeedHelper.Combine(parentSeed, salt)`. Не потокобезопасен. |
| `SeedHelper` | `src/Core/Utils/SeedHelper.cs` | `Combine(a,b,params ulong[] extra)`: `hash = Mix(a)`, далее XOR с `Mix(value + φ + (hash<<6) + (hash>>2))`; `Mix` — финализатор SplitMix64. `FromString` — FNV-1a 64. `Combine(seed, tag)`, `Combine(seed, tag, seedB)`, `Derive`. |
| Запрет | `AGENT.md` §2.1, §3 | `System.Random` запрещён; генерация — только C# в `src/Core`, GDScript не дублирует логику. |

Цепочка сидов сейчас: `worldSeed → Combine(world, "galaxy", galaxyIndex) → galaxy.Seed →
Combine(galaxy.Seed, "system", systemIndex) → system.Seed → Combine(system.Seed, "planet", planetIndex) →
planet.Seed`; отдельно `"orbit"`, `"station"`, `"landing-site"` (последний — только в проекте landing-plan).

### 1.2. Галактика, системы, звёзды, планеты

| Аспект | Файл / место | Фактические значения и порядок |
|---|---|---|
| Галактики | `src/Core/Generation/GalaxyGenerator.cs` | `MaxGalaxyCount = 256`, `OdyalutaiIndex = 256` (закрытая). `GenerateGalaxy(worldSeed, galaxyIndex)`: `seed = Combine(worldSeed, "galaxy", galaxyIndex)`; тип: Spiral 34 %, Elliptical 21 %, Irregular 17 %, Dwarf 12 %, Ring 8 %, Lenticular 5 %, Peculiar 3 %; имя; `starCount` из диапазонов (Spiral 120–400, Elliptical 150–350, Irregular 60–200, Dwarf 40–90, Ring 80–220, Lenticular 100–280, Peculiar 50–180); `density = Round(NextDouble(0.2, 1.0), 3)`; `hasCentralBlackHole` (Elliptical 35 %, Ring 20 %, Peculiar 50 %, иначе 10 %). `GalaxyData(Index, Name, Type, StarCount, Density, HasCentralBlackHole, Seed)`. |
| Система | `src/Core/Generation/StarSystemGenerator.cs` | `seed = Combine(galaxy.Seed, "system", systemIndex)`. **Порядок вызовов RNG:** имя → спектральный класс → число планет (у BH 1–3, иначе 1–12) → `hasBelt` 55 % → `hasStation` 65 % → экономика (6 типов равновероятно) → фракция (4) → позиция. Класс (бросок 0..999): O<3, B<15, A<45, F<100, G<200, K<350, M<900 (55 %), NS<940 (4 %), BH<960 (2 %), иначе Binary (4 %). Позиция: `radius = NextDouble(2, 40)`; для Spiral — `arm = NextInt(3)·2π/3`, `angle = arm + radius·0.35`, `x = cos·r`, `y = NextDouble(-1.5, 1.5)`, `z = sin·r`; иначе — угол 0..2π, `jitter 0.6..1.4`, `y = Gauss(0, 2.5)`; координаты округляются до 4 знаков. **Позиция — последний потребитель RNG**, любая вставка новых бросков выше сдвинет все значения. |
| Планета | `src/Core/Generation/PlanetGenerator.cs` | `seed = Combine(system.Seed, "planet", planetIndex)`. Порядок RNG: тип → гравитация `Round(Gauss(1, 0.6) + (GasGiant ? 1.2 : 0), 2)` (мин. 0.05) → атмосфера → температура `Base + Gauss(0, 40)` (1 знак) → жизнь (Oceanic/Jungle/Rocky 35 %) → агрессивная фауна (50 % от жизни) → флора (70 % от жизни, кроме Rocky) → ресурсы (1–3 общих, редкий: Radioactive 0.7, Volcanic 0.5, Exotic 0.9, Toxic 0.4, иначе 0.15) → описание. Тип (бросок 0..99, `hotStar = O/B/A`): Rocky <22, GasGiant/Volcanic <36 (Volcanic у горячих), Ice <48, Oceanic <58, Desert/Volcanic <68, Toxic <78, Radioactive <86, Jungle <94, иначе Exotic. Температуры: Volcanic 400, Desert 80, Toxic 120, Radioactive 200, GasGiant −120, Ice −160, Oceanic 15, Jungle 30, Exotic 50, Rocky 10. В `PlanetData` **нет** параметров рельефа, кроме `Type`, `Gravity`, `Seed`, `Resources` и др. |
| Модель системы | `src/Core/Systems/Orbital/StarSystemModel.cs` | `new StarSystemModel(system)`: `Mu = SystemScale.GravitationalParameter(star)`, `StarRadius = SystemScale.StarRadius(star)`; для каждой планеты `OrbitGenerator.GenerateOrbit(system, i, Mu)` + `PlanetGenerator.GeneratePlanet(system, i)` + радиус из `SystemScale.PlanetRadius(type)`. Станция (если `HasStation`) всегда вокруг планеты 0 (`StationGenerator.GenerateStation(system, Body(0).Radius, 0)`), кинематическая (`TODO: [TECH]`), скорость 0.002–0.008 SU/с, `T = 2πR/v`. `Market = StationMarket(economy, system.Seed)`. |
| Орбиты | `src/Core/Systems/Orbital/OrbitGenerator.cs`, `OrbitalMechanics.cs` | `seed = Combine(system.Seed, "orbit", i)`; `a = SystemScale.OrbitSemiMajorAxis(i) · jitter(0.95..1.08)`; `e` 0..0.28 (i≥4 — 0..0.4), наклон ±0.16 рад, узел/перицентр/средняя аномалия 0..2π; `T = Astro.OrbitalPeriod(μ, a)` (Кеплер). Положение — `PositionAt(orbit, t)`: ньютоновское решение уравнения Кеплера **фиксированные 8 итераций**, поворот в эклиптику. |
| Станция | `src/Core/Generation/StationGenerator.cs` | `seed = Combine(system.Seed, "station")`; тип из 5, фаза, скорость, имя. |
| Данные/сейв | `src/Core/Data/Save/WorldState.cs` | `WorldSeed`, `DiscoveredPlanets` (ключи `"galaxy:system:planet"`), `DiscoveredGalaxies`, `WorldEvents`, `EconomyModifiers` — готовых полей для новых ID звёзд нет. |
| Симуляция | `src/Core/Simulation/WorldSimulation.cs` | Конструктор `WorldSimulation(worldSeed)` сразу вызывает `SetCurrentSystem(0, 0)`. `SetCurrentSystem(galaxy, system)` заново генерирует `GalaxyData` и `StarSystemModel`. `ApplyJump` → `SetCurrentSystem(targetGalaxy, 0)` (галактический прыжок). Снимок отдаёт `GalaxyIndex`, `SystemIndex`, `SystemName`, `Economy`, `Faction`; модель системы клиент восстанавливает по сиду. |

### 1.3. Масштаб (`SystemScale`, вариант C уже в коде)

`src/Core/Systems/Orbital/SystemScale.cs`:

| Константа/функция | Значение |
|---|---|
| `InnerOrbit` / `OrbitRatio` / `MaxOrbit` | 200 SU / 1.4 / 9000 SU (орбиты 200.0, 280.0, 392.0, 548.8, 768.3, 1075.6, 1505.9, 2108.3, 2951.6, 4132.2, 5785.1, 8099.1; с jitter ≤ 1.08 — до 8747) |
| `GravitySoftening` | 0.05 SU |
| `DockingMargin` | 0.01 SU (док-радиус планеты = R + 0.01) |
| `StationRadius` / `StationDockMargin` | 0.006 / 0.008 SU (док станции 0.014) |
| `StationOrbitRadius(R)` | `1.5·R + 0.05` SU |
| `StationOrbitSpeedMin/Max` | 0.002 / 0.008 SU/с |
| `ApproachMinSpeed` / `ApproachDecel` | 0.02 SU/с / 0.5 SU/с² (лимитер `min(maxSpeed, √(v_min² + 2·a·clearance))`) |
| `LocalFrameRadius(R)` | `max(2.5·StationOrbitRadius(R), 8·R)` |
| `StarRadius` | O 3.0, B 2.6, A 2.2, F 1.7, G 1.4, K 1.0, M 0.6, Binary 1.6, NS 0.05, BH 0.05, default 1.2 SU |
| `PlanetRadius` | GasGiant 0.24, Ice 0.07, Oceanic 0.025, Jungle 0.022, Exotic 0.018, Toxic 0.018, Radioactive 0.016, Volcanic 0.015, Desert 0.014, Rocky 0.012, default 0.015 SU |
| `GravitationalParameter` | O 1600, B 1350, A 1100, F 850, G 640, K 470, M 330, NS 2000, Binary 850, BH 2400, default 500 SU³/с² |
| Представление (`SystemFlightView`) | `CameraNear = 0.01`, `CameraFar = 40000`, `EyeOffset = 0.002`, `BaseFov = 78`, `DustBox = 8.0`, `DustCount = 420`; планеты — `SphereMesh` 48×24; позиции тел вычитаются из позиции корабля в `double` до приведения к `float` |

`docs/scale-physics-plan.md` и `docs/landing-plan.md` в частях «до C» описывают старое состояние (орбиты 80/1.5,
радиусы 1.4–8.0) — **это устарело**: вариант C внедрён (см. `MEMORY.md`, changelog «Реалистичный масштаб +
суперкруиз»), есть `LocalFrameRadius`, суперкруиз, digest v4, golden
`e8b1b987…`. Проектная часть landing-plan (Phase A/B/C) при этом остаётся нереализованной.

### 1.4. Шейдеры планет: выбор, сиды, шум

Выбор материала — `SystemFlightView.CreatePlanetMaterial` (`src/Gameplay/Ship/SystemFlightView.cs:318–333`):

| `PlanetType` | Шейдер | Шум внутри (по коду/комментариям) |
|---|---|---|
| GasGiant | `gas_giant_storm.gdshader` | синус-warp полос, доменный шум (не `gas_giant_planet.gdshader`, тот в полёте не используется) |
| Oceanic | `earthlike_ocean.gdshader` | `eo_fbm3` 3D value-noise, спиральные циклоны, нормали океана |
| Jungle | `earthlike_planet.gdshader` | `earth_fbm` по широтно-долготным ячейкам (периодический по долготе), 3 слоя континентов/деталей/облаков |
| Volcanic | `boiling_planet.gdshader` | `boil_fbm` + `boil_ridged` (3D value-noise) |
| Ice | `ice_planet.gdshader` | `ice_fbm`, `ice_ridge` (3D value-noise) |
| Rocky / Desert | `barren_planet.gdshader` | `barren_craters` (3×3×3 синус-кратеры) + `ds_noise3`; нормаль — **конечные разности** |
| Toxic, Radioactive, Exotic | `planet_surface.gdshader` | `noise3` (value), `fbm` (до 6 октав), `ridged` (до 6 октав); нормаль не возмущается |

Общее для планетных шейдеров:
- **все** считают шум в объектном пространстве сферы: `varying vec3 object_pos = VERTEX; n = normalize(object_pos)`
  (кроме `earthlike_planet`/`earthlike_ocean`/`gas_giant_planet`, где долгота/широта из `n` через `atan`);
- базовый шум — **value noise** с хэшем `hash13` (Dave Hoskins, `fract(p*0.1031)`), интерполяция
  `f*f*(3-2f)` (кроме `bt_noised` ниже); **Perlin (градиентного) шума нет; симплекс-шума нет**;
- `planet_background.gdshader` (фон меню, `canvas_item`) — аналитическая сфера, `vnoise3`/`fbm3` (тот же
  value-noise), палитры из `PlanetVisuals.For(type)`; считается эталоном качества;
- **сид:** `SystemFlightView.BuildScene` (`:269`): `planetSeed = (float)(WorldSeed % 7919) + i * 13.37f` —
  зависит от мирового сида и **номера планеты**, а не от `PlanetData.Seed`; в меню (`MainMenu.cs:230–232`)
  используется планета из случайной системы и `planet.Seed` (по landing-plan — `(Seed % 1_000_000)/1_000_000`);
  одинаковой планеты в меню и полёте не получается. Атмосферный ореол (`planet_atmosphere.gdshader`)
  добавляется только при `palette.HasWater || palette.Clouds > 0.15f`;
- `PlanetVisuals` (`src/UI/Widgets/PlanetVisuals.cs`) — только палитры/цвета/радиусы отображения; `ApplyTo`
  (общий сид для всех сцен) из landing-plan ещё не создан.

### 1.5. Террейн-шейдеры `landing_*` и `common.gdshaderinc`

- `landing_barren_terrain.gdshader`, `landing_coast_terrain.gdshader`, `landing_forest_terrain.gdshader`,
  `landing_moon_terrain.gdshader`, `landing_mountain_terrain.gdshader`, `landing_red_terrain.gdshader`,
  `landing_sand_terrain.gdshader`, `landing_descent.gdshader`, `water_coast_fill.gdshader` — это
  **`shader_type canvas_item`, полноэкранные 2D-реймарчи** (фон/заставка), а не 3D-меши. Они не являются
  готовым 3D-террейном для посадки, но содержат ценные алгоритмы.
- `landing_barren_terrain.gdshader` (`bt_noised` — value-noise с **аналитическими производными**, квинтическая
  интерполяция `u = f³(f(6f−15)+10)`, `du = 30f²(f(f−2)+1)`; `bt_terrain` — 5 октав с поворотом `M2` и
  «эрозионной» формой через производные; нормаль рельефа — 4 конечные разности `bt_map`, bump — аналитический
  `bt_bump_grad` 3 октавы, кривизна — 4 вызова `terrain`). Бюджет: quality 1/2/3 = 24/40/64 шага марша;
  есть `seed`, `time_override`, `use_bump`, `use_curvature`.
- `landing_coast_terrain.gdshader` (`coast_noised` — 2D value-noise с производными, `terrainIq` 6 октав),
  `rover_camera_lunar.gdshader` (`rc_noised` — 2D value-noise с производными, `HeightAtPos`/`NormalAtPos`).
- `common.gdshaderinc` (`assets/shaders/lib/common.gdshaderinc`): `ds_hash11/12/13/22/32/42` (float-хэши
  Хоскинса), `ds_noise1` (2D value), `ds_noise01`, `ds_noise3` (3D value, интерполяция smoothstep),
  `ds_fbm2`, `ds_fbm3` (фиксированные 4 октавы: 0.54/0.26/0.13/0.07 с масштабами 2.1/4.3/9.0), `ds_rot/rot2`,
  `ds_pal`, `ds_aces/tonemap/tonemap_fast`, `ds_sstep`, `ds_pulse`. **Производных и Worley/ridged в
  библиотеке нет.**
- `star_plasma.gdshader` содержит функцию `plasma_snoise` — это value-noise (хэш по решётке), а не simplex.

### 1.6. Тесты и golden, которые нельзя ломать

- `tests/UnitTests/GalaxyGeneratorTests.cs` (15 упоминаний), `StarSystemGeneratorTests.cs` (11),
  `PlanetGeneratorTests.cs` (9), `SeedHelperTests.cs` (11), `DeterministicRandomTests.cs`,
  `SystemScaleTests.cs` (28), `ScalePhysicsTests.cs`, `SimulationReplayTests.cs`,
  `tests/IntegrationTests/UniverseGenerationIntegrationTests.cs` (параллельная генерация = последовательной).
- Литеральных golden-хэшей для галактики/системы нет — тесты проверяют детерминизм равенством и диапазоны.
  **Но** `SimulationReplayTests` фиксирует литеральный SHA-256 снимка (`e8b1b987…`), а стартовая система и её
  тела получаются из `GalaxyGenerator(0)` → `StarSystemGenerator` → `PlanetGenerator` → `StarSystemModel`.
  Любое изменение порядка вызовов RNG или значений в этих генераторах изменит стартовую позицию/модель и
  сломает golden. Вывод: **legacy-генераторы рассматриваем как замороженный контракт** (можно добавить
  характеризационные тесты-«отпечатки» до любых изменений).
- `docs/unification-plan.md` (`SessionHost`, `GameView`, `SaveGameMapper`, `CaptureState/RestoreState`) и
  `docs/gameplay-audit.md` («Смена») — тоже проекты: в коде их нет (grep `SessionHost|SaveGameMapper|RestoreState`
  по `src/` пуст). Текущий поток: `MainMenu` → `SystemFlightView` с локальным `GameServer`/`GameClient`.

### 1.7. Сводка разрывов с видением владельца

| Пункт видения | Сейчас | Разрыв |
|---|---|---|
| PRNG с уникальным seed для каждого объекта | `DeterministicRandom`/`SeedHelper`; сиды систем/планет/орбит уже есть | для звёзд октодерева и чанков/POI нужны производные сиды от `(worldSeed, galaxy, cell)`; у планет в шейдере сид не тот |
| Октодерево звёзд, яркие сверху, слабые снизу | плоский список `0..StarCount-1`; `Density` не используется; координаты 2..40 | октодерева нет вообще |
| Локальный поиск соседей | `SystemRouter` — только проект (gameplay-audit) | нужен детерминированный запрос по октодереву |
| fBm + Ridged + Worley + crater noise в C# | только GLSL value-noise в шейдерах; `barren_planet` кратеры синусные | C#-шума нет; Worley нет; ridged — только в 3 шейдерах |
| Уникальные параметры планеты | из `PlanetData.Seed` не выводится ничего, кроме описания/ресурсов | нужен `PlanetTerrainParams` из сида |
| Аналитические нормали (производные шума) | только 2D `bt_noised`/`coast_noised`/`rc_noised`; планетные шейдеры — без нормалей или конечные разности | нужна библиотека производных (3D value/Perlin, ridged, Worley) |
| Кубическая проекция + квадродерево + LOD до 1 мм/px | сфера `SphereMesh` 48×24 | нет |
| Без хранения всей планеты | планетных данных поверхности нет | нужен стриминг чанков |
| Единый сид/рисунок планеты | полёт `WorldSeed % 7919 + i·13.37` ≠ `PlanetData.Seed` | рассинхрон меню/полёта/посадки |

---

## 2. Октодерево галактики

### 2.1. Цели и границы

- **Цель:** детерминированное иерархическое звёздное поле галактики, из которого можно:
  1. получить обзорную карту (только яркие звёзды верхних уровней) без генерации миллиона объектов;
  2. локально находить соседей/цели в радиусе R или K ближайших звёзд за миллисекунды;
  3. по `StarKey` детерминированно развернуть полноценную звёздную систему (`StarSystemData` →
     `StarSystemModel`) с тем же контрактом, что у legacy-систем.
- **Не цель:** заменить `GalaxyGenerator`/`StarSystemGenerator` в этом же инкременте; переписать сейвы
  и снимок; сделать «настоящую» астрофизику.

### 2.2. Адресация ячеек и стабильные ID

- **Пространство координат:** галактические единицы (г.е., условно «световые годы»), корневой куб
  `[-16384, +16384)³` (сторона `RootSize = 32768 = 2¹⁵`), максимальная глубина `MaxDepth = 14`.
  Ячейка уровня `d` имеет координаты `(cx, cy, cz) ∈ [0, 2^d)³`, размер `cellSize(d) = 2^(15−d)` г.е.
- **Morton-ключ 3D:** чередование битов `cx, cy, cz` (по 14 бит на ось → 42 бита). Функции
  `Morton3D.Encode(cx, cy, cz)` / `Decode(morton, out x, out y, out z)` — только целочисленные сдвиги.
- **Ключ узла:** `readonly record struct OctreeNodeKey(int Depth, ulong Morton)` (или упакованный `ulong`:
  биты 0..41 — Morton, биты 42..45 — глубина). Родитель: `Morton >> 3`, `Depth − 1`; дети:
  `(Morton << 3) | octant`, `Depth + 1`; октант = биты координат.
- **`StarKey` (стабильный ID звезды, 64 бита):** `galaxy (8 бит) | depth (4 бита) | morton (42 бита) |
  ordinal в узле (до 10 бит)` — итого 64 бита. Если в узле больше звёзд, ordinal расширяется за счёт
  глубины (глубина ≤ 14 → 4 бита, 8+4+42=54, остаётся 10 бит = 1024 звезды на узел — практически всегда
  с запасом; при переполнении — детерминированно создать дочерний узел или ограничить `λ` так, чтобы
  `ordinal < 1024`). `StarKey` сериализуется как `ulong` (или hex-строка) — стабилен между версиями,
  пока не меняются формулы уровней.
- **Сиды:** `nodeSeed = SeedHelper.Combine(galaxySeed, "octree-node", (ulong)key.Depth, key.Morton)`;
  `starSeed = SeedHelper.Combine(nodeSeed, "star", (ulong)ordinal)`. `starSeed` — это будущий
  `StarSystemData.Seed`, из него выводятся планеты/орбиты/станция/рынок существующими генераторами
  (новый вход `StarSystemGenerator.GenerateSystem(StarSystemData-подобный контекст)` либо
  `StarSystemModel.FromStar(star)`).

### 2.3. Иерархия яркости: «верхние уровни — яркие, нижние — слабые»

Ключевое свойство: **звезда принадлежит ровно одному узлу** (уровню эмиссии). При углублении (зуме)
звёзды верхних уровней не исчезают и не дублируются; нижние уровни только добавляют новые, более слабые.

Формализация:
1. **Плотность формы** `ρ(cell) ∈ [0,1]` — аналитическая функция от `GalaxyData.Type`, `GalaxyData.Density`
   и центра ячейки (в долях корневого куба):
   - Spiral: экспоненциальный диск `exp(−r/h)` + 2–4 логарифмические ветви `exp(−(Δθ/σ)²)` + балдж;
   - Elliptical: спад `~exp(−k·r^0.25)` (де-Вокулёр-подобный) с вытянутостью;
   - Ring: кольцо `exp(−((r−r0)/w)²)`; Lenticular: диск + балдж; Irregular/Dwarf/Peculiar: диск с
     крупными пятнами/приливами (низкочастотный value-noise 3D по ячейке);
   - умножить на `0.4 + 1.2·GalaxyData.Density` и на `(HasCentralBlackHole ? балдж : 1)`.
   - **Детерминизм:** значение плотности квантуется (например, до 1/1024) **до** использования в решениях,
     чтобы различия `exp/sin` в последнем бите между платформами не переключали пороги. Для тяжёлых
     расчётов на карте допустимы таблицы/полиномы.
2. **Уровни и доли звёзд** (стартовая настройка; все числа — константы в `GalaxyOctreeTuning`):

| Глубина d | Размер ячейки, г.е. | Доля звёзд `f_d` | Диапазон абс. величины M | Роль |
|---:|---:|---:|---|---|
| 0–3 | 32768…4096 | 2 % | −6 … 0 | маяки/сверхгиганты (видны на обзорной карте) |
| 4–6 | 2048…512 | 6 % | −3 … +3 | яркие звёзды (O/B/A/F/G/K) |
| 7–8 | 256…128 | 14 % | +1 … +7 | средние (региональная карта) |
| 9 | 64 | 22 % | +4 … +9 | массовые |
| 10 | 32 | 28 % | +6 … +11 | массовые |
| 11 | 16 | 28 % | +8 … +13 | слабые (локальный поиск) |

   Общее эффективное число звёзд `N_total = 2^20 · densityScale(type, GalaxyData.Density)` (≈ 0.25–2 млн;
   `densityScale` — из типа и `Density`, квантованный). Доля `f_d` делится равномерно между уровнями группы.
3. **Число звёзд в узле:** `λ(node) = ρ(cellCenter) · cellVolume(d) · N_total · f_d`. Детерминированная
   выборка Пуассона с λ (напр., инверсия CDF через `nodeSeed`: для λ ≤ 0.5 — один бросок
   `NextDouble() < 1−e^(−λ)`; для больших λ — цикл Кнута/нормальное приближение, но с целочисленными
   порогами; проще и надёжнее — **биномиальное/фиксированное разбиение**: `count = floor(λ) + (NextDouble() < frac(λ) ? 1 : 0)`
   для λ ≤ 64, а сверх — разбить узел). Для узлов с `λ = 0` — не эмитим ничего (и всё равно можем иметь
   детей с ненулевой λ, если плотность растёт к центру/рукаву — потомки всегда проверяются).
4. **Свойства звезды из `starSeed`** (отдельные производные сиды, не один поток, чтобы добавление поля
   не сдвигало остальные):
   - позиция внутри ячейки: `cellMin + u · cellSize`, `u` из `DeterministicRandom(Combine(starSeed, "pos"))`
     (равномерно или с лёгкой концентрацией к центру ячейки — не обязательно);
   - абсолютная величина `M` — равномерно/по степенному закону в диапазоне уровня, с привязкой к ρ (в
     рукавах чуть больше молодых ярких);
   - спектральный класс из `M` + случайного цвета (таблица: O/B → −6…−1, A → −1…+2, F → +2…+3.5,
     G → +3.5…+5.5, K → +5.5…+8, M → +8…+14; NS/BH как редкие остатки 0.5–1 % на глубоких уровнях);
   - имя — `NameGenerator` по `starSeed`; `HasStation`/`Economy`/`Faction`/`PlanetCount` — при развёртке
     системы (можно из `starSeed` теми же вероятностями, что в `StarSystemGenerator`, но **в отдельном
     пространстве сидов**, чтобы не зависеть от legacy).
5. **Оценка объёмов:** обзорная карта (уровни 0–8, только яркие) — порядка 20–60 тыс. потенциальных
   узлов, из них непустых/видимых единицы тысяч; полный обход уровней 0–11 дорог (сотни тысяч узлов),
   поэтому **никогда не генерируем всю галактику целиком**, только запрошенные регионы/уровни.
   Локальный запрос в радиусе 30–50 г.е. при плотности диска 10⁻⁵–10⁻⁴ звёзд/г.е.³ даёт единицы–десятки
   звёзд; типично 50–600 вычислений узлов (≈ 0.02–0.2 мс в Release — **оценка, требует бенчмарка**).

### 2.4. Запросы к октодереву

Все запросы — чистые функции от `(GalaxyData galaxy, параметры запроса)`; кэш узлов — только ускорение
и не влияет на результат.

```csharp
// src/Core/Generation/Octree/StarKey.cs
public readonly record struct StarKey(byte GalaxyIndex, byte Depth, ulong Morton, ushort Ordinal)
{
    public ulong Packed { get; } // 8 + 4 + 42 + 10 бит
    public static StarKey Unpack(ulong packed);
}

public readonly record struct OctreeNodeKey(byte Depth, ulong Morton);

// src/Core/Generation/Octree/StarRecord.cs
public readonly record struct StarRecord(
    StarKey Key, Vector3D Position, float AbsoluteMagnitude, SpectralClass Spectral,
    ulong Seed);

// src/Core/Generation/Octree/GalaxyOctree.cs
public sealed class GalaxyOctree
{
    public GalaxyOctree(GalaxyData galaxy, ulong worldSeed);
    public GalaxyData Galaxy { get; }

    /// Детерминированно перечисляет звёзды узла (без кэша и с кэшем — одинаково).
    public IReadOnlyList<StarRecord> ReadNode(OctreeNodeKey key);
    public bool TryReadNode(OctreeNodeKey key, out IReadOnlyList<StarRecord> stars);

    /// Точное попадание точки в ячейку и её предки (для карты/отладки).
    public OctreeNodeKey CellAt(Vector3D position, byte depth);

    /// Все звёзды в шаре радиуса radius (включая звёзды узлов-предков, чьи ячейки пересекают шар).
    public void QueryRegion(Vector3D center, double radius, List<StarRecord> results,
        byte maxDepth = MaxDepth, float magnitudeLimit = float.MaxValue);

    /// K ближайших звёзд (приоритетная очередь по расстоянию до ячейки; отсечение, когда
    /// ближайшая необработанная ячейка дальше K-й звезды).
    public int QueryNearest(Vector3D center, int count, List<StarRecord> results,
        double maxRadius = double.PositiveInfinity, byte maxDepth = MaxDepth,
        float magnitudeLimit = float.MaxValue);

    /// Обзорная выборка для карты: узлы до depthLimit, у которых |λ| >= minLambda или уже есть звёзды.
    public void EnumerateBright(byte depthLimit, float magnitudeLimit, Action<StarRecord> visit,
        CancellationToken cancellation = default);
}
```

**Алгоритм `QueryRegion(center, R)`:**
1. Найти ячейку-«носителя» на глубине `dStart = clamp(floor(log2(RootSize / max(R, 1))), 0, MaxDepth)`
   (грубая оценка, чтобы шар покрывался 1–8 узлами) или начать с корня и рекурсивно пересекать куб с шаром.
2. Для каждого пересечённого узла: (а) добавить его собственные звёзды (эмиссия этого уровня);
   (б) если `Depth < maxDepth` и узел имеет ненулевую верхнюю оценку плотности потомков (оценка
   `ρ_max` по типу/рукавам или просто проверка 8 детей), рекурсивно спуститься в пересекающиеся дети.
3. Отсечение: если `λ(node) = 0` и по типу галактики в этой области нет концентрации (проверка
   `λ(child) > 0` для 8 детей) — не спускаться. Для `magnitudeLimit` (карта) — не спускаться ниже уровня,
   чьи диапазоны M все слабее лимита.
4. Результат сортируется по расстоянию (если нужно) — сортировка детерминирована при равных
   расстояниях по `Packed`-ключу.

**Почему не «перебрать все листья»:** на глубине 11 в диске с плотностью 10⁻⁵ звёзд/г.е.³ большинство
16-г.е. ячеек пусты (λ ≈ 0.01–0.05); обход листьев в шаре радиуса 50 г.е. — это ~33³ ≈ 36 тыс. ячеек
вместо сотен при адаптивном спуске. И наоборот, для `QueryNearest` приоритетная очередь по минимальному
расстоянию до AABB ячейки гарантирует корректность K ближайших без фиксированного радиуса.

**Кэш и стриминг:**
- `Dictionary<OctreeNodeKey, StarRecord[]>` с LRU/лимитом (например, 4096 узлов); `StarRecord` — 8 (Key) +
  24 (Vector3D) + 4 (M) + 1 (Spectral) + 8 (Seed) ≈ 48 байт; при среднем 1–2 звезды на непустой узел и
  заполнении 30 % — 4096 × 0.3 × 1.5 × 48 ≈ 90 КБ + оверхед словаря; при 64 тыс. звёзд в кэше ≈ 3–4 МБ.
- Кэш **не является источником истины**: тесты сравнивают запросы с холодным и горячим кэшем; очистка кэша
  не меняет выдачу. Для сервера/клиента кэш независим — результаты совпадают благодаря чистым функциям сида.
- Потокобезопасность: `ReadNode` — чистый; кэш — `ConcurrentDictionary` или кэш только на поток; тяжёлые
  запросы карты — в `Task.Run`, результат — в главный поток.

### 2.5. Интеграция с существующим каталогом, сейвами и сетью

**Сосуществование без поломки golden:**
- Legacy `GalaxyGenerator.GenerateGalaxy` / `StarSystemGenerator.GenerateSystem` / `PlanetGenerator` не
  меняются; `GalaxyData.StarCount` остаётся для совместимости (тесты диапазонов 40..400 и `GenerateUniverse`
  сохраняются). `GalaxyOctree` — дополнительный слой с собственным `GalaxyOctreeSeed = Combine(galaxy.Seed,
  "octree")`.
- Адаптер `IStarCatalog` (или `LegacyStarCatalog` + `OctreeStarCatalog`): `Resolve(StarRef) → StarSystemData`.
  `StarRef` — размеченное объединение: `Legacy(galaxyIndex, systemIndex)` или `Octree(StarKey)`. Пока UI/полёт
  работают с legacy, октодерево доступно через новые API (карта галактики/атлас/тесты). Переход UI —
  отдельная фаза; для неё снимок должен получить `StarKey` (новое поле → новая версия digest, ручное
  ревью golden; golden-сценарий в старой системе `(0,0)` не меняет физику, добавится только поле с
  `Legacy`-значением).
- `WorldSimulation.SetCurrentSystem` получает перегрузку `SetCurrentSystem(StarKey key)` (или
  `TravelToStarCommand` в духе `docs/gameplay-audit.md` §3.9: `SystemRouter` → `GalaxyOctree.QueryNearest`
  с фильтром `HasStation`/экономики). Сервер валидирует дальность/топливо/заряд `Archi16` по тому же
  октодереву, что и клиент; клиент ничего не присылает, кроме `StarKey`/команды.
- Сейв (`WorldState`): для legacy — как сейчас `GalaxyIndex/SystemIndex`; для октодерева добавить
  `ulong CurrentStarKey` / `HashSet<ulong> DiscoveredStars` (с миграцией `DiscoveredPlanets` строковых
  ключей `"galaxy:system:planet"`, где `system` — индекс). Для новых исследований ключи planet-POI можно
  строить как `StarKey.Packed` + индекс планеты.
- **Репликация:** снимок уже передаёт `GalaxyIndex/SystemIndex` и `SimTime`, а тела клиент вычисляет из
  сида; для октодерева достаточно передавать `StarKey.Packed` (8 байт) + версию каталога. Никаких списков
  звёзд по сети: обе стороны считают их одинаково. Для мультиплеера «Приход» (friendslop) это критично:
  хост не рассылает звёздное поле.

### 2.6. Бюджеты и риски октодерева

| Сценарий | Оценка (нужно подтвердить замером) |
|---|---|
| Обзорная карта галактики (уровни 0–8, magnitude ≤ 4) | несколько тысяч звёзд; ≤ 1–3 мс на построение списка в фоне, обновление по мере зума |
| Локальный `QueryNearest(center, 64, maxRadius 60)` | типично 100–800 вычислений узлов; 0.03–0.3 мс; worst-case ограничить бюджетом посещений (например, 4096 узлов) и вернуть «дальше лимита» |
| Память кэша | 64 тыс. звёзд ≈ 3–4 МБ; словарь узлов ≈ 0.5–1 МБ |
| Полная материализация галактики | **не делаем**: 1 млн звёзд × 48 Б ≈ 48 МБ + миллионы пустых узлов; запрещено дизайном |

Риски: (1) платформенные различия `exp/sin` в плотности → квантовать ρ и решения принимать по целым
порогам; (2) переполнение `ordinal` в узле с большой λ — ограничить λ сверху (например, ≤ 0.5–2) и/или
дробить узел; (3) «дыры» при отсечении потомков — тест на полноту (все звёзды из полного обхода
подмножества региона присутствуют в адаптивном запросе); (4) разъезд legacy- и octree-каталогов в UI —
не смешивать их на одной карте без явной пометки или отдельного слоя.

---

## 3. Процедурная функция рельефа планет (C# core + общая конвенция с шейдерами)

### 3.1. Где живёт и из чего состоит

Новый namespace `DarkSpace.Core.Systems.Planets` (чистый C#, без Godot-типов) и `DarkSpace.Core.Noise`.
`docs/landing-plan.md` §3.1.5 уже требует `PlanetTerrain.Elevation01/HeightSu/SurfaceRadiusSu` и
`LandingSiteGenerator`; этот раздел уточняет и расширяет этот контракт (добавляются градиент, биомы,
параметры и шумовая библиотека).

```csharp
namespace DarkSpace.Core.Noise;

[Flags] public enum NoiseFlags { None = 0, AnalyticDerivatives = 1, Warp = 2 }

/// <summary>32-битный целочисленный хэш решётки; одинаков в C# и GLSL (uint-арифметика).</summary>
public static class NoiseHash32
{
    public const uint PrimeX = 0x9E3779B1u, PrimeY = 0x85EBCA77u, PrimeZ = 0xC2B2AE3Du;
    public const uint MixA = 0x27D4EB2Fu, MixB = 0x165667B1u;

    public static uint Hash(uint x, uint y, uint z, uint seed);      // avalanche 32-bit
    public static float Unit(uint h);                                // (h >> 8) * (1/2^24) — точно в float
}

public readonly record struct NoiseSample(double Value, Vector3D Gradient);

public static class Noise3D
{
    public static double Value(Vector3D p, uint seed);                         // value noise
    public static NoiseSample ValueD(Vector3D p, uint seed);                   // value + аналитич. градиент
    public static double Perlin(Vector3D p, uint seed);                        // градиентный (Perlin) шум
    public static NoiseSample PerlinD(Vector3D p, uint seed);
    public static double WorleyF1(Vector3D p, uint seed, out uint cellId);     // клеточный шум
    public static NoiseSample WorleyF1D(Vector3D p, uint seed, out uint cellId);
    public static NoiseSample CraterField(Vector3D p, uint seed, in CraterLayer layer); // кратеры
    public static NoiseSample Fbm(Vector3D p, in FbmParams prm);
    public static NoiseSample Ridged(Vector3D p, in RidgedParams prm);
}
```

**Формулы (для C# и GLSL одинаковые):**

- **Value noise 3D (аналитические производные).** Решётка `i = floor(p)`, `f = p − i`; квинтика
  `u = f³(f(6f−15)+10)`, `du = 30f²(f(f−2)+1)` (как `bt_noised` в `landing_barren_terrain.gdshader`);
  8 значений `a..h` из `NoiseHash32.Hash(i + (0|1)³, seed)` → `Unit(h)`. Трилинейно:
  `n = lerp(lerp(lerp(a,b,ux), lerp(c,d,ux), uy), lerp(lerp(e,f,ux), lerp(g,h,ux), uy), uz)`;
  градиент — по тем же разностям: `dn/dx = dux · lerp(lerp(b−a, d−c, uy), lerp(f−e, h−g, uy), uz)` и т.д.
- **Perlin 3D (аналитические производные).** 8 градиентов из хэша (12 рёбер куба или нормализованные
  случайные векторы из `Hash`), `n_i = g_i · f_i`, результат — трилинейное смешение с квинтикой,
  производная `dn/dp = Σ (dg_i·f_i + g_i) · веса + n · d(весов)` по правилу произведения (стандартная
  формула `PerlinD`: `d/dx = Σ w_i·g_i.x + dux·Σ ...`). Нужен для «мягких» континентов без решётчатых
  артефактов value-noise.
- **fBm.** `sum = Σ A_k · noise(R_k·p + offset_k)`, `A_k = gain^k`, `R_k = lacunarity^k` (обычно
  lacunarity 2.0–2.2, gain 0.45–0.55), между октавами — детерминированная матрица поворота 3×3 (чтобы
  скрыть осевую решётку; в 3D — поворот вокруг фиксированной оси или полная матрица из сида); производная:
  `G = Σ A_k · R_k · (M_k · G_noise)`; при domain warp `p' = p + w·W(p)`:
  `G' = G(p') · (I + w·J_W(p))` (матрица Якоби warpa; для практики — либо несмешанная сумма
  `fbm(p) + w·fbm(p + warp)`, либо явный 3×3).
- **Ridged Multifractal.** В шейдерах проекта (`planet_surface.gdshader:78–96`): `r = 1 − |2n − 1|`,
  вклад `A_k · r²` (или `A_k · r` с весом `weight = clamp(r · gain, 0, 1)`, как в Musgrave
  ridged-multifractal); производная `dr/dp = −sign(2n−1) · 2·dn/dp` (вне излома `|2n−1|=0`; в точке
  излома производная не определена — брать 0/одностороннюю, визуально это гребень). Для горных хребтов
  комбинировать `ridged(p) · ridgeMask` + `fbm` для предгорий.
- **Worley/cellular (F1, F2 и производная F1).** Для точки `p` рассмотреть 3×3×3 = 27 соседних ячеек
  (или 2×2×2 с проверкой, что ближайший центр не на границе — для надёжности 27); в каждой ячейке
  `c` — одна (или несколько) характерная точка `q_c = c + 0.5 + (hash(c) − 0.5)·jitter` (jitter ≤ 1).
  `d_c = |p − q_c|`; `F1 = min d_c`, `F2` — вторая. **Производная F1:** для ячейки-победителя
  `∇F1 = (p − q_c) / F1` (точной производной за пределами ячейки; на границе Вороного — кусочно, переход
  непрерывен по значению). Для F2 — аналогично от второй ячейки. `cellId = hash(c)` — для биомов/кратеров.
- **Crater noise (несколько слоёв, детерминированно).** Слой `k` с частотой `f_k`, seed `s_k`: ячейка
  `c = floor(p·f_k)`, в ней с вероятностью `density_k` есть кратер: центр `q_c` (jitter), радиус
  `r_c ∈ [rMin, rMax]` (из хэша), глубина `d_c`. Радиальная функция профиля `φ(t)` при `t = d/r_c`:
  - `t < 1`: чаша + вал: `φ(t) = (1 − t²)² − 1` (глубина) плюс узкий вал `rim · exp(−((t − 0.85)/0.12)²)`
    или `smoothstep(0.7, 0.95, t)·(1 − smoothstep(0.95, 1.1, t))`;
  - `t ≥ 1`: 0 (или плавный «выброс» до 1.2).
  - Высота `h = d_c · φ(t)`, градиент `∇h = d_c · φ'(t) · (p − q_c)/(r_c · d)` (при `d → 0` — 0).
  - Комбинация слоёв: `Σ w_k · h_k` (как в `barren_planet.gdshader` — 2–4 октавы с весом `w=3·0.4^k`),
    но с собственными кратерами вместо синус-суммы; для мелких кратеров (октавы 2+) допустимо
    аппроксимировать `−d_c · (1 − t²)²` без вала.
- **Композиция рельефа планеты** (пример):
  `H01 = saturate(base + wCont·(fbm(continent) − 0.5) + wRidge·ridged(mask·mountain) + wCrater·craterSum + wWarp·detail)`;
  всё в `double` в C#; для `Elevation01` — клампится в `[0,1]`, море/лёд/биомы — пороги.

### 3.2. Параметры планеты из сида

```csharp
public sealed record PlanetTerrainParams(
    ulong Seed, PlanetType Type,
    double BaseFrequency, int Octaves, double Lacunarity, double Gain,
    double WarpAmplitude, double ContinentWeight, double RidgeWeight,
    double CraterWeight, double CraterDensity, double SeaLevel,
    double IceLatitude, double ReliefKm,
    uint SeedContinent, uint SeedRidge, uint SeedCrater, uint SeedWarp,
    Vector3D RotationAxis, double RotationAngle);
```

- Вывод: `Derive(PlanetData planet)` через **отдельные производные сиды** на каждый параметр
  (`SeedHelper.Combine(planet.Seed, "terrain-freq")` и т.п.), а не один последовательный
  `DeterministicRandom` — добавление нового параметра не сдвигает старые значения.
- Диапазоны по типам (стартовые; для газовых гигантов рельефа нет — только полосы/вихри в шейдере):

| Тип | SeaLevel | Octaves | BaseFreq | Warp | RidgeWeight | CraterWeight | Примечание |
|---|---:|---:|---:|---:|---:|---:|---|
| Oceanic | 0.55–0.62 | 7–8 | 2.0–2.6 | 0.4–0.7 | 0.25–0.4 | 0–0.05 | континенты Perlin/fBm + мелкие острова |
| Jungle | 0.52–0.60 | 7–8 | 2.2–2.8 | 0.5–0.8 | 0.3–0.45 | 0–0.05 | больше влажных низин |
| Rocky | 0.40 (озёра/нет) | 6–7 | 2.0–3.0 | 0.2–0.4 | 0.15–0.3 | 0.4–0.8 | кратеры + реголит |
| Desert | 0.35 | 6–7 | 1.8–2.4 | 0.3–0.6 | 0.1–0.25 | 0.15–0.35 | дюны-рябь (ridged с малым весом) |
| Ice | 0.45 | 6–7 | 2.0–2.6 | 0.3–0.5 | 0.2–0.4 | 0.05–0.15 | трещины/льды, низкие горы |
| Volcanic | 0.48 | 7–8 | 2.4–3.2 | 0.5–0.9 | 0.5–0.75 | 0.1–0.25 | лава ниже порога, хребты |
| Toxic/Radioactive/Exotic | 0.45–0.55 | 6–8 | 2.0–3.0 | 0.4–0.8 | 0.2–0.5 | 0.1–0.4 | warp + кратеры, эмиссия по биому |
| GasGiant | — | — | — | — | — | — | посадка запрещена; только шейдер |

- `ReliefKm` (0.2–0.5 км для «низкого» рельефа в HUD-модели landing-plan или больше для гор — параметр
  биома/типа; конкретные значения — после плейтеста). `HeightSu = Elevation01 · ReliefKm / DisplayKmPerSu`
  — согласовано с `docs/landing-plan.md` §3.1.5 (там `0.35 км`).
- `PlanetTerrain.Sample(PlanetData planet, Vector3D unitDir)` возвращает:
  `Elevation01`, `Gradient` (3D-градиент H01 по `p = unitDir·freqScale`), `Slope = |G_tangent|`,
  `Biome` (вода/лёд/пляж/низменность/горы/лава), `CraterMask` (для цвета/ресурсов).
  `Normal(planet, dir) = normalize(dir + reliefScale · (G_tangent))` — **аналитическая нормаль**
  (тангенциальная проекция градиента: `G_t = G − dir·(G·dir)`; масштаб `HeightSu / R`), а не конечные
  разности. Для сравнения: в `barren_planet.gdshader` нормаль сейчас из двух доп. вызовов высоты.
- `unitDir` нормализуется; нулевой/нефинитный → fallback `(0,0,1)`; результат конечен и в `[0,1]`.

### 3.3. Совместимость CPU (C#) и GPU (шейдеры)

**Честный ответ:** побитовая идентичность между C# `double` и GLSL `float` невозможна в общем случае
(интерполяция, накопление октав, `normalize`, разные `libm` на GPU). Достижимы два уровня:

1. **Одинаковые решения и параметры (обязательно).**
   - Один и тот же 32-битный целочисленный хэш (`NoiseHash32`): в GLSL использовать `uint` (есть в
     GLES3/Compatibility desktop; 64-битных целых в шейдерах нет — не использовать `ulong`), все
     константы и порядок операций совпадают; преобразование хэша в `[0,1)` — `(h >> 8) * (1.0 / 16777216.0)`
     (точно представимо в float).
   - Параметры (`PlanetTerrainParams`) считает **только C#** и передаёт шейдеру как `uniform` (частоты,
     gain, lacunarity, веса, пороги, seed-хэши, матрица поворота); шейдер не выводит параметры из `seed`
     сам.
   - Функции в шейдере — точные зеркала C#: value/Perlin с производными, fBm, ridged, Worley F1
     (27 соседей), crater-слой. Новый include `assets/shaders/lib/terrain.gdshaderinc` (существующий
     `common.gdshaderinc` не трогаем; он остаётся для 2D/старых шейдеров с float-хэшем Хоскинса).
2. **Практическая визуальная согласованность (обязательно для посадки).**
   - **Геометрия и коллизии — только CPU:** вершины чанков, высоты площадки, `LandingSiteGenerator`,
     нормали для меша и физики берутся из `PlanetTerrain` (double); шейдер террейна получает уже
     посчитанные атрибуты (высоту/уклон/биом в color/UV) + аналитические нормали из вершин.
   - **GPU** для террейна посадки — только освещение/дымка/микродетали поверх (шум по тем же параметрам
     для цвета/деталей), и/или фрагментные нормали-детали через тот же `terrain.gdshaderinc`.
   - Для орбитальных планет шейдеры (`earthlike_planet`, `barren_planet`, …) можно позже перевести на
     `terrain.gdshaderinc` и общие uniform'ы, чтобы силуэт/биомы совпадали с посадкой; до этого — общий
     `PlanetVisuals.ApplyTo(material, planet)`: сид из `PlanetData.Seed`, палитра из типа, параметры из
     `PlanetTerrainParams` (частоты/порог моря).
   - Для CPU/GPU-сверки в тестах: C#-эталонные значения `ValueD/PerlinD/WorleyF1D/Fbm` в контрольных точках
     (golden doubles с допуском 1e-12 для double-реализации) + отдельный шейдерный smoke (компиляция и
     отсутствие ошибок в headless/movie-capture, визуальная проверка кадров), а не попытка сравнить
     float-шейдер с double-C# побитово.
   - Если в будущем нужна настоящая идентичность картинки и коллизий на уровне «каждый пиксель»: CPU
     запекает высоты/нормали в текстуру чанка (`ImageTexture`, без ассетов, генерируется в рантайме) —
     GPU только сэмплирует; для Compatibility/RDP это может быть даже быстрее, чем 27-соседний Worley
     во фрагменте.

**Что переиспользовать из существующего:**
- `bt_noised` (`landing_barren_terrain.gdshader`) — эталон value-noise с производными (квинтика, 4 хэша на
  выборку в 2D); в 3D — 8 хэшей.
- `bt_terrain`/`coast_noised`/`terrainIq` — идея комбинирования fBm с производными и эрозионной формы;
- `PlanetTerrain`-контракт из `docs/landing-plan.md` §3.1.5 (`Elevation01`, `HeightSu`,
  `SurfaceRadiusSu`, `DirectionFromLatLon`, `LatLonFromDirection`);
- `DeterministicRandom`/`SeedHelper` — для параметров планеты и POI;
- `common.gdshaderinc` — `ds_sstep`, `ds_sat`, `ds_tonemap` для нового шейдера террейна (сами шумы — из
  нового include).

---

## 4. Кубическая сфера и квадродерево поверхности планеты

### 4.1. Отображение куб → сфера

- Вход: грань `face ∈ {0..5}` (±X, ±Y, ±Z) и координаты `(u, v) ∈ [−1, 1]²`; кубическая точка
  `(x, y, z)` с одной координатой ±1; направление = нормализованная точка после **сферификации**:
  ```
  x' = x * sqrt(1 - y²/2 - z²/2 + y²z²/3)
  y' = y * sqrt(1 - z²/2 - x²/2 + z²x²/3)
  z' = z * sqrt(1 - x²/2 - y²/2 + x²y²/3)
  dir = normalize(x', y', z')
  ```
  Это убирает большую часть углового растяжения наивного куба (наивный куб даёт ~5× растяжение площади в
  углах; сферификация/равноугольное отображение `tan(u·π/4)` выравнивают масштаб). Для обратного
  направления (из `dir` в face/uv) — выбрать максимальную по модулю ось, взять две другие координаты,
  применить обратное преобразование (для сферифицированного куба обратное — численно/итеративно или
  использовать равноугольное `atan`-отображение, у которого обратное тривиально: `u = atan(x)/ (π/4)`).
  **Рекомендация:** начать с равноугольного (equal-angle, `tan`/`atan`) варианта — обратимость в обе
  стороны и равномерность важнее; для LOD-сетки это даёт почти равные по площади чанки.
- **Континуальность на рёбрах/углах куба:** точка на общем ребре двух граней должна давать **один и тот
  же** `Vector3D dir` (нормализация рёбер куба симметрична, но вычисления из разных граней могут
  отличаться последним битом). Решение: канонизация рёбер/углов в `CubeSphere.ToDirection`: если
  `|u|` или `|v|` равны 1 (с точностью до кванта сетки), вычислять направление по канонической грани
  (например, для ребра — по грани с меньшим индексом), либо квантовать `dir` до 2⁻³⁰ перед вызовом
  `PlanetTerrain`; тест на совпадение высот на общих рёбрах/углах (допуск 1e-12 в double).

### 4.2. Квадродерево граней

- Каждая грань куба — корень квадродерева (`face`, `depth`, `x`, `y`, где `x,y ∈ [0, 2^depth)`, 2D-Morton
  или упакованный ключ `(face:3 | depth:5 | x:28 | y:28)` в `ulong`).
- Размер узла на сфере: `edgeMeters(d) = (π/2 · R_m) / 2^d` (для `R = 12 500 км`, d=20 → ≈ 9.4 м;
  d=24 → ≈ 0.6 м; d=28 → ≈ 3.7 см; — для 1 мм/пиксель геометрически понадобился бы d≈33, что
  бессмысленно: функция шума имеет конечную минимальную длину волны). Реальная цель — не «1 мм/пиксель
  геометрией», а «1 мм/пиксель суммарной детализации»: геометрия до 0.1–1 м у камеры + процедурные
  нормали/цвет в шейдере на более высоких частотах. При эффективном разрешении PS1 320×240 и FOV 70°
  пиксель ≈ 0.0038·d; 1 мм/пиксель достигается только на дистанции < 0.3 м (панель кокпита/кромка
  площадки) — для ландшафта практичный минимум 2–10 см/вершину у земли.
- **Критерий подразделения (screen-space error):**
  `sse = (nodeWorldSize / distanceToCamera) / (2·tan(FOV/2) / screenHeightPx)` (в пикселях);
  подразделять, если `sse > SplitThreshold` (стартово 4–8 px при 640×480 с учётом PS1-пикселизации —
  крупные треугольники допустимы), и сливать, если `sse < MergeThreshold` (например, 0.6·Split —
  гистерезис против мигания). Дополнительно: не подразделять, если `d ≥ MaxDepthForBiome` или узел вне
  frustum; узел за горизонтом (касательная плоскость) — отсечение по расстоянию до горизонта.
- **Соседи и швы:** для узла на границе грани сосед — узел соседней грани (через `CubeSphere`); для
  проверки LOD-соседей — поиск листа той же глубины/глубины±1.
- **Chunk-сетка:** `N×N` ячеек (N = 8/16/32; стартово 16×16 квадов = 17×17 вершин) с равномерными
  `u,v`; позиции — в **локальных координатах камеры/сайта (км или м)**, не в мировых SU; `dir` →
  `PlanetTerrain.Sample` → `H = Elevation01·Relief` → радиус `R + H`, позиция в локальном базисе
  (касательный базис сайта/камеры). Нормали — из аналитического `Sample.Gradient` (сферическая нормаль
  `normalize(dir + (Relief/R)·gradTangent)`), тангенты — из производных отображения по `u`/`v`
  (аналитически или конечной разностью по `dir` — для TBN, не для нормали).
- **Skirts:** кольцо вершин по периметру чанка, сдвинутое вдоль `−normal` на `skirtDepth ≈ max(2% от
  размера чанка, макс. перепад высот на краю)`; закрывает щели между чанками разных LOD без сшивки
  индексов (в Godot `ArrayMesh` — отдельные треугольники юбки). Позже возможна geomorph-сшивка (вершины
  края подтягиваются к высотам более грубого соседа) — если юбки будут заметны.
- **Данные чанка:** генерируются лениво и детерминированно: `PlanetChunkSampler.Sample(planetSeed,
  face, depth, x, y, gridN)` → `ChunkMeshData` (массив `Vector3D`/нормалей/цветов и индексов, всё
  double/float в Core-независимом виде). Ключ кэша — `(PlanetSeed, face, depth, x, y, gridN)`; кэш —
  LRU (предел по памяти, например 400 чанков ≈ 5–8 МБ). Построение вершин — в `Task.Run` (чистый C#),
  создание `ArrayMesh`/`MeshInstance3D` — в главном потоке (Godot API не потокобезопасен для узлов).
- **LOD-переходы:** гистерезис + юбки + туман/уменьшение детализации цвета на дистанции; при
  необходимости — плавное «всплытие»/geomorphing по `lodBlend` в вершинном шейдере (позже, если поппинг
  будет заметен).

### 4.3. Бюджеты и реальность под Godot 4.7.1 Compatibility / ANGLE / RDP

- **Бюджет кадра:** 60 FPS @ 640×480, gl_compatibility (RDP): без compute-шейдеров, без тяжёлых
  фрагментных шумов на весь экран; шейдер чанка — простой unshaded/lambert с vertex color + 1–2
  `texture`-независимыми деталями; PS1-постобработка (`Ps1Overlay`) уже даёт пикселизацию 320×240.
- **Стоимость генерации чанка:** 17×17 = 289 вершин × (fBm 6–8 октав × 8 хэшей + ridged + кратеры
  3×3×3×октавы) ≈ десятки–сотни тысяч хэшей; в C# Release — порядка 0.5–2 мс на чанк (оценка; замерить).
  Бюджет: не более 1–2 новых чанков на кадр в главном потоке или пакетная загрузка в фоне с лимитом
  времени; кэш быстро делает повторные кадры бесплатными.
- **Память:** 17×17 вершин × (позиция 12 + нормаль 12 + цвет 4–8 байт ≈ 28–32 Б) ≈ 8–9 КБ + индексы
  (16×16×6 = 1536 индексов × 2–4 Б) ≈ 3–6 КБ → ≈ 12–15 КБ на чанк; 300 чанков ≈ 4–5 МБ.
- **Количество чанков на экране:** для наземного/низковысотного вида при SSE-пороге 4–8 px и N=16
  ожидаемо 50–300 видимых чанков (зависит от FOV/горизонта); при 300 draw call в Compatibility под RDP
  нужно замерить; если тяжело — увеличить N (32×32) и порог SSE, объединять чанки в `MultiMesh`/меньше
  материалов. Для MVP (2–3 чанка вокруг площадки) — заведомо дёшево.
- **MVP (реалистично в первую очередь):**
  - Этап 1 (Phase 2): низкополигональная сфера планеты в орбите (уже есть) + **2–3 LOD-чанка вокруг
    площадки**: центральный чанк (видимая зона ~ 2–8 км, сетка 17×17 или 33×33) + 4–8 соседних чанков
    следующего LOD (кольцо до ~30–100 км), с юбками и туманом к краю. Это заменяет/дополняет
    радиальный патч из `docs/landing-plan.md` §3.2.3 и использует тот же `PlanetTerrain`. Камера на
    площадке статична/ограничена, поэтому перестройка чанков почти не нужна; переиспользовать
    кубическую параметризацию участка (выбрать грань и `(u,v)` сайта, нарезать квады вокруг него).
  - Этап 2 (Phase 3): локальное квадродерево одной–двух граней (LOD по SSE при движении камеры/полёте
    над планетой), фоновые задачи, LRU-кэш, гистерезис.
  - Этап 3 (Phase 4, L): полное 6-гранное квадродерево + стриминг орбита→атмосфера (бесшовный
    переход вместо подмены полос O/A в landing-plan §3.2.4) — только после стабилизации Phase A/B
    посадки.

---

## 5. Предлагаемые структуры, API и дорожная карта

### 5.1. C#-структуры и пространства имён (эскиз)

```csharp
// ── src/Core/Utils/SeedHelper.cs — БЕЗ ИЗМЕНЕНИЙ; использовать существующие Combine/Derive.
// ── src/Core/Noise/NoiseHash32.cs, Noise3D.cs, FractalNoise.cs, CraterNoise.cs
namespace DarkSpace.Core.Noise;

// ── src/Core/Generation/Octree/
namespace DarkSpace.Core.Generation.Octree;

public static class Morton3D
{
    public static ulong Encode(uint x, uint y, uint z);            // 21 бит на ось
    public static void Decode(ulong morton, out uint x, out uint y, out uint z);
}

public static class GalaxyOctreeTuning
{
    public const int RootBits = 15;            // сторона корня 2^15 г.е.
    public const double RootSize = 32768.0;
    public const byte MaxDepth = 11;           // стартово; запас до 14
    public const int StarsPerGalaxyLog2 = 20;  // ~1 млн эффективных звёзд
    // Таблица уровней (доля f_d, диапазон M) — см. §2.3.
}

public interface IGalaxyShape
{
    /// Квантованная плотность формы [0,1] в точке (доли корня), чистая и детерминированная.
    double Density(Vector3D normalizedPosition);
    double MaxDensityInCell(OctreeNodeKey key, byte childDepth);
}

public static class GalaxyShapeFactory { public static IGalaxyShape For(GalaxyData galaxy); }

// ── src/Core/Generation/Adapters/StarCatalog.cs
public interface IStarCatalog
{
    StarSystemData ResolveSystem(GalaxyData galaxy, StarRef star);
    /// Детерминированный список соседей (для навигации/прыжков).
    void FindNeighbors(GalaxyData galaxy, StarRef origin, double maxDistance, int maxCount, List<StarRef> results);
}

// ── src/Core/Systems/Planets/
namespace DarkSpace.Core.Systems.Planets;

public readonly record struct PlanetTerrainSample(
    double Elevation01, Vector3D Gradient, double Slope, SurfaceBiome Biome, double CraterMask);

public static class PlanetTerrain
{
    public static PlanetTerrainParams Derive(PlanetData planet);
    public static PlanetTerrainSample Sample(PlanetData planet, Vector3D unitDir);
    public static double Elevation01(PlanetData planet, Vector3D unitDir);
    public static double HeightSu(SystemBody body, Vector3D unitDir);       // контракт landing-plan
    public static double SurfaceRadiusSu(SystemBody body, Vector3D unitDir);
    public static Vector3D DirectionFromLatLon(double latDeg, double lonDeg);
    public static (double LatDeg, double LonDeg) LatLonFromDirection(Vector3D dir);
}

// ── src/Core/Systems/Planets/CubeSphere.cs и PlanetChunkSampler.cs (без Godot-типов)
namespace DarkSpace.Core.Systems.Planets.Surface;

public readonly record struct CubeFaceCoord(int Face, double U, double V);
public readonly record struct PlanetChunkKey(ulong PlanetSeed, int Face, int Depth, int X, int Y, int GridN);

public static class CubeSphere
{
    public static Vector3D ToDirection(CubeFaceCoord c);     // канонизация рёбер/углов
    public static CubeFaceCoord FromDirection(Vector3D dir);
}

public sealed class PlanetChunkSampler
{
    public PlanetChunkSampler(PlanetData planet, double radiusKm);
    public ChunkMeshData Sample(in PlanetChunkKey key, double skirtFraction);
}

public sealed class ChunkMeshData   // чистые массивы; трансляция в ArrayMesh — в Presentation
{
    public float[] Positions { get; }   // локальные координаты (км/м)
    public float[] Normals { get; }
    public float[] Colors { get; }      // биом/высота/эмиссия
    public int[] Indices { get; }
    public bool HasSkirt { get; }
}
```

**Presentation (Godot-слой):**
`src/Gameplay/Planets/PlanetSurfaceView.cs` (узлы чанков, `ArrayMesh`, кэш, LOD-выбор, фоновая генерация),
`src/Gameplay/Planets/PlanetChunkMeshBuilder.cs` (ChunkMeshData → `ArrayMesh`), новый
`assets/shaders/planet_chunk.gdshader` (spatial, vertex color + нормали + туман/солнце) и
`assets/shaders/lib/terrain.gdshaderinc`. `PlanetVisuals.ApplyTo(ShaderMaterial, PlanetData, PlanetTerrainParams)`
— единый сид/параметры для меню/полёта/карты/посадки.

**Псевдокод детерминированного хэша (C# и GLSL):**
```
uint Hash(uint x, uint y, uint z, uint seed) {
    uint h = (x * 0x9E3779B1u) ^ (y * 0x85EBCA77u) ^ (z * 0xC2B2AE3Du) ^ seed;
    h ^= h >> 16; h *= 0x27D4EB2Fu;
    h ^= h >> 15; h *= 0x165667B1u;
    h ^= h >> 16;
    return h;
}
```
Проверить в C# (`unchecked`) и GLSL (`uint`, без переполнений со знаком) на контрольных векторах; все
решения (пороги, выбор биома, количество звёзд) — через `h`/целочисленные сравнения.

### 5.2. Этапность и оценка трудозатрат

Оценки — «в одном агенте», чистое ядро + тесты + минимальный визуал; S ≤ 1 день, M — 2–4 дня, L — > недели.

| Фаза | Содержание | Объём | Зависимости / golden |
|---|---|---|---|
| **P0. Фиксация контрактов** | Характеризационные тесты-отпечатки (хэши/значения) legacy-генераторов `GalaxyGenerator`/`StarSystemGenerator`/`PlanetGenerator`/`OrbitGenerator` (чтобы будущие рефакторинги не меняли golden); `PlanetVisuals.ApplyTo` + сид планет в `SystemFlightView` = `PlanetData.Seed` (визуальное изменение, снимок не меняется; проверить, что `SimulationReplayTests` не затронут) | S | нет; golden снимка не меняется |
| **P1. Шумовая библиотека C#** | `NoiseHash32`, `Noise3D` (value/Perlin + аналитические производные), `Fbm`, `Ridged`, `WorleyF1D`, `CraterField`; `assets/shaders/lib/terrain.gdshaderinc` с теми же константами; unit-тесты: производные vs центральные разности (допуск 1e-6..1e-5), границы, детерминизм, производительность | M | P0; без изменений существующих шейдеров |
| **P2. `PlanetTerrain` + `LandingSiteGenerator`** | `PlanetTerrainParams.Derive`, `PlanetTerrain.Sample/Elevation01/HeightSu`, `PlanetDynamics` (по landing-plan), `LandingSiteGenerator.Resolve` (сетка 0.5°, сухая ячейка, `siteSeed`), тесты высот/нормалей/сайтов. Подключается как ядро Phase A из `docs/landing-plan.md` | M | P1; снимок не меняется, пока не добавлен `LandingSnapshot` (тогда — ручное ревью golden) |
| **P3. MVP поверхности** | `CubeSphere`, `PlanetChunkSampler` (1 центральный чанк + кольцо соседей, юбки, локальные км), `PlanetChunkMeshBuilder`/`PlanetSurfaceView` (ленивая генерация, кэш, `Task.Run` для вершин), `planet_chunk.gdshader`, замена/дополнение радиального патча landing-plan Phase A; smoke под Compatibility + movie-capture кадры; замер FPS под RDP | M/L | P2; только Presentation + новые файлы |
| **P4. `GalaxyOctree` (ядро)** | `Morton3D`, `StarKey`, `GalaxyOctreeTuning`, `IGalaxyShape` (7 типов галактик), `GalaxyOctree.ReadNode/QueryRegion/QueryNearest/EnumerateBright`, LRU-кэш, тесты: детерминизм, отсутствие дубликатов между уровнями, полнота адаптивного запроса vs полного перебора малого региона, корректность K ближайших, производительность; `IGalaxyShape` использует квантованную плотность | M | P0; существующие генераторы/снимок не меняются |
| **P5. Интеграция октодерева в игру** | `OctreeStarCatalog` (развёртка `StarKey` → `StarSystemData` → `StarSystemModel`), `TravelToStarCommand`/`SetCurrentSystem(StarKey)` (по образцу `TravelToSystemCommand` из gameplay-audit), карта галактики (2D/3D оверлей по `EnumerateBright`/`QueryNearest`), `StarKey` в снимке (digest vN + ручное ревью golden), сейв v2 (`CurrentStarKey`, `DiscoveredStars`), перестройка сцены при смене звезды | L | P4 + unification-plan (`SessionHost`) + gameplay-audit («Смена»); аккуратно с golden |
| **P6. Полное квадродерево/стриминг** | 6-гранное квадродерево, SSE+LOD-соседи, гистерезис/geomorph, бесшовный орбита→атмосфера (опционально вместо полос landing-plan), GPU-детали через `terrain.gdshaderinc` | L | P3; после подтверждённой Phase A/B посадки |
| **P7. Геймплей на сидах** | `SurfacePoiGenerator` (узлы ресурсов, площадки, аутпосты) из `site.Seed` + `PlanetData.Resources` + биомов `PlanetTerrain`; точки интереса на октодереве (станции/аномалии по `StarKey`); `DiscoveredStars`/журнал | M | P2/P4 + landing-plan B1 |

### 5.3. Тесты (обязательный минимум)

- **Детерминизм (P0–P4):** одинаковый вход → идентичный результат (включая параллельный запуск, как в
  `UniverseGenerationIntegrationTests`); разные сиды/индексы → разные; смена версии/добавление полей не
  меняет старые параметры (раздельные производные сиды).
- **Legacy-контракт:** `GalaxyGeneratorTests`, `StarSystemGeneratorTests`, `PlanetGeneratorTests`,
  `SeedHelperTests`, `DeterministicRandomTests`, `SystemScaleTests`, `ScalePhysicsTests`,
  `SimulationReplayTests` — все зелёные без правки ожиданий; новые «отпечатки» фиксируют значения
  legacy-выборки.
- **Шум:** `Value/Perlin/Worley/Fbm/Ridged` значения в `[0,1]`/конечны; аналитический градиент совпадает
  с центральной разностью в случайных точках (допуск зависит от порядка: ~1e-5 для double-функций);
  непрерывность на границах ячеек; детерминизм при смене порядка вызовов; `CraterField` при
  `t ≥ 1.2` не даёт вклада; производительность выборки (smoke-бенчмарк, не жёсткий тайминг в CI).
- **Октодерево:** `Morton3D` round-trip; `CellAt`/родитель/дети согласованы; звезда эмитится ровно
  один раз (нет дублей между уровнями); звёзды в границах своей ячейки; `QueryRegion` содержит все
  звёзды полного перебора для маленького региона и не содержит лишних; `QueryNearest` возвращает K
  ближайших в правильном порядке (сравнение с полным перебором); кэш не влияет на результат;
  `EnumerateBright` не содержит звёзд слабее лимита; звёзды верхнего уровня присутствуют при любом
  зуме; `StarKey.Pack/Unpack` round-trip.
- **Кубическая сфера/чанки:** `ToDirection(FromDirection(d)) ≈ d`; соседние грани на общем ребре дают
  одинаковое направление/высоту; вершины чанка конечны; высоты на общем ребре двух чанков одного LOD
  совпадают; юбка ниже края; `Normal` единичный и согласован с градиентом (`dot(n, dir) > 0`);
  `ChunkMeshData` детерминирован; индексы в диапазоне; при повторном запросе из кэша — те же данные;
  визуальный smoke шейдера под `--rendering-method gl_compatibility`.
- **Снимок:** если вводятся новые поля (`StarKey`, `LandingSnapshot`), digest версии повышается, golden
  пересматривается вручную по правилам `docs/simulation-replay.md` (никакой автогенерации hash).

### 5.4. Риски и чего НЕ делать

- **Не пытаться сделать весь SpaceEngine за один спринт.** Полное 6-гранное квадродерево + бесшовный
  орбита→поверхность + октодерево на миллионы звёзд + замена сейвов/сети — это L+ и почти гарантированно
  сломает golden/стабильность. Двигаться фазами P0→P7; каждая фаза — самостоятельная ценность и тесты.
- **Не менять legacy-генераторы и порядок вызовов RNG** (`GalaxyGenerator`, `StarSystemGenerator`,
  `PlanetGenerator`, `OrbitGenerator`, `StationGenerator`): стартовая система и golden снимка завязаны
  на них. Новое — только в новых типах/пространствах имён.
- **Не использовать `System.Random`, `DateTime`, `Guid`, `HashCode.Combine`/`string.GetHashCode`**
  (рандомизированы между процессами) в генерации; только `DeterministicRandom`/`SeedHelper`/целочисленные
  хэши. В GDScript — никакого `randf()` без сида.
- **Float-точность:** в ядре — только `double` (`Vector3D`); `float` — на границе с Godot/шейдерами.
  Мировые координаты системы (до 9000 SU) в `float` имеют ulp ≈ 0.001 SU — это сравнимо с радиусом
  каменистой планеты (0.012 SU): вычитание позиций тел и корабля делать в `double` **до** `float`
  (уже так в `SystemFlightView`), для поверхности — локальный фрейм в км/м (floating origin), а не
  мировые SU. В шейдерах не использовать `double` и 64-битные целые; не полагаться на `highp`-точность
  для больших координат — передавать локальные координаты/параметры.
- **Не хранить планету целиком:** поверхность в 1 мм разрешении — это ~10²⁶ точек; хранить можно только
  параметры планеты (десятки байт) и LRU-кэш чанков; все высоты/биомы — чистые функции от
  `(PlanetSeed, unitDir)`.
- **Не считать шум в C# в горячем цикле без кэша/буфера:** переиспользовать массивы, избегать LINQ и
  аллокаций в `Sample`/запросах; генерацию чанков — в фоне (`Task.Run`), на главном потоке только
  создание `ArrayMesh`/узлов; не блокировать кадр.
- **Не запускать тяжёлые запросы октодерева каждый кадр:** `QueryNearest` — по событию (прыжок,
  открытие карты, смена цели), результат кэшировать; карта — в фоне; ограничивать бюджет посещений узлов.
- **Не смешивать legacy- и octree-каталоги без явной модели:** пока нет миграции сейвов/снимка, UI не
  должен внезапно показывать разные множества систем; переход — отдельная фаза P5 с ревью golden.
- **Не копировать код/ассеты SpaceEngine или иных референсов:** только идеи алгоритмов; всё писать
  заново под C#/Godot (см. `AGENT.md` §3.1, `docs/references.md`). Не менять существующие шейдеры в
  рамках этой работы; новый функционал — в новых файлах (`terrain.gdshaderinc`, `planet_chunk.gdshader`).
- **Не обещать бит-идентичность CPU/GPU** в float-математике; контракт — одинаковые параметры/хэш-решётка
  и CPU-авторитет для геометрии/коллизий; GPU — визуализация/детали.
- **Кросс-платформенный детерминизм:** генерация не должна зависеть от `libm` в решениях (квантовать
  плотность/пороги), помнить про квантование digest до 6 знаков и CI golden на Windows/Linux.

### 5.5. Связь с посадкой (`docs/landing-plan.md`) и геймплеем

- `PlanetTerrain`/`PlanetDynamics`/`LandingSiteGenerator` из landing-plan §3.1.5 — прямой потребитель
  P2; `LandingSiteKind`/`SurfacePoi` (Phase B1 landing-plan) выводятся из `site.Seed` и биомов
  `PlanetTerrain`; узлы ресурсов — из `PlanetData.Resources` + детерминированного
  `DeterministicRandom(SeedHelper.Combine(site.Seed, "surface-poi"))` (позиции/объёмы стабильны между
  визитами, истощение — в состоянии мира/сейве).
- MVP-чанки (P3) заменяют/дополняют радиальный heightfield-патч landing-plan §3.2.3: тот же контракт
  `PlanetTerrain`, те же локальные км, та же площадка/цвета; в отличие от кольцевого патча, кубические
  чанки сразу дают задел под квадродерево и равномерную плотность треугольников.
- Октодерево (P4–P5) закрывает «межсистемный перелёт» из `docs/gameplay-audit.md` §3.9: `SystemRouter`
  → `QueryNearest` с фильтром станции/экономики; `TravelToSystemCommand` получает `StarKey` вместо
  индекса; `DiscoveredPlanets`/исследование — по стабильным ID. Контракты «Смены» (`Delivery/Supply/
  Survey`) продолжают работать через `DockCommand`/`LandingPhase.Landed`; ресурсы/POI поверхности дают
  новые типы контрактов (добыча/заправка на аутпосте) — из landing-plan B1.
- `docs/unification-plan.md` (`SessionHost`, перестройка сцены по смене системы, сейв v2) — предпосылка
  для P5: без единого хоста и перестройки `StarSystemModel` прыжок на `StarKey` останется невидимым для
  представления.
- `PlanetVisuals.ApplyTo` (P0) устраняет рассинхрон сидов между меню, орбитой, картой и посадкой —
  обязательное условие того, чтобы «одна и та же планета» выглядела одинаково на всех этапах.

---

## 6. Итоговые рекомендации (что делать в первую очередь)

1. **P0 сейчас:** зафиксировать характеризационные тесты legacy-генераторов и унифицировать сид
   планеты (`PlanetVisuals.ApplyTo`, `PlanetData.Seed` в `SystemFlightView`) — дешёво и снимает главный
   визуальный рассинхрон.
2. **P1:** `NoiseHash32` + `Noise3D` (value/Perlin + аналитические производные, fBm, ridged, Worley,
   crater) с тестами «производная vs конечная разность» и заготовкой `terrain.gdshaderinc`.
3. **P2:** `PlanetTerrain` + `LandingSiteGenerator` + `PlanetDynamics` по контракту `docs/landing-plan.md`
   — открывает Phase A посадки.
4. **P3:** MVP-поверхность: `CubeSphere` + `PlanetChunkSampler` + `PlanetSurfaceView` на 1+8 чанков
   вокруг площадки, замер под Compatibility/RDP (60 FPS @ 640×480, PS1-пикселизация).
5. **P4:** `GalaxyOctree` в чистом ядре (Morton, `StarKey`, плотности 7 типов, `QueryRegion/QueryNearest`,
   кэш) + тесты полноты/дублей/производительности; интеграцию в карту/прыжки/сейвы (P5) планировать
   отдельным инкрементом вместе с `SessionHost` из `docs/unification-plan.md` и ручным ревью golden.
