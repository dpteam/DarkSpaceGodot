# Dark Space — редкие галактические объекты и категории планет: Phase 0 (ядро)

**Дата:** 2026-12-17
**Статус:** Phase 0 реализована как автономный детерминированный модуль `src/Core/GalacticWonders/**`
(namespace `DarkSpace.Core.GalacticWonders`). В `StarSystemModel`, `WorldSimulation`,
`SimulationSnapshot`, `SnapshotDigest`, golden-снимки, UI, сеть и `SaveGame` **не интегрирована**;
существующие файлы проекта не изменялись.
**Основание:** `ROADMAP.md` → «Секретные системы и адаптация идей Spore под лор Dark Space» →
«Редкие галактические объекты», «Категории планет в духе Spore», «Иерархические системы до 5 светил»;
`AGENT.md` §4.1 (physics-first), `docs/exotic-physics-phase0.md`, `docs/planets-extra-phase0.md`,
`docs/cosmos-study-generation.md`.
**Область изменений:** только новые файлы `src/Core/GalacticWonders/*.cs`,
`tests/UnitTests/GalacticWonder*Tests.cs`, `tests/UnitTests/GalacticWonderTestKit.cs` и этот документ.

---

## 1. Что реализовано

- **Двойные звёзды шести типов** (`MM`, `GG`, `OO`, `MG`, `MO`, `GO`) с весами редкости, цветами
  компонентов, кеплеровой относительной орбитой, позициями вокруг барицентра, периодами, затмениями,
  приливными ускорениями, пределом Роша и визуальным контрастом.
- **Редкие объекты** `WonderCatalog` (9 видов): чёрная дыра, червоточина, протопланетный диск вокруг
  звезды, диск вокруг чёрной дыры, центр галактики, комета, астероидный пояс, далёкая галактика,
  туманность. Для каждого — редкость, вес появления, лимиты, дистанции, радиус, наблюдаемость,
  опасность, флаги и награда.
- **Протопланетный диск**: стадии `GasCloud → DustDisk → Planetesimal → Protoplanet → Collapse`,
  кеплеровское вращение, профили температуры/периода, детерминированный коллапс в данные будущей
  системы (класс звезды, число планет, газовые гиганты, пояс, возраст).
- **Червоточина**: пара связанных устьев, перелёт без урона корпусу и без обязательного инструмента,
  детерминированные длительность и расход топлива.
- **Центр галактики**: особое существо, три реплики, одноразовая награда, событие «конец игры»,
  достижение «Картограф ядра»; градиент покраснения фона и плотности звёзд к центру.
- **Категории планет**: 21 категория — 8 бесплодных T0-подтипов, T1–T3, 10 особых миров
  (родная планета, кубическая, сказочная с 10 видами, без пряности, «сохранённая игра», спутник,
  газовый гигант 4 цветов, приключение, Земля, без знака этапа); маппинг на `PlanetType`, биомы,
  атмосферу, посадочные правила, лут и флаги колонизации/терраформирования.
- **Атмосферы**: нормированный состав через существующий `AtmosphereComposition` (`N2/O2/CO2/SO2/H2S/H2/He/CH4/H2O`),
  давление по типу, пригодность для дыхания.
- **JSON-сохранение** `GalacticWonderState` (схема 1): редкие объекты, категории планет, двойные звёзды,
  центр; camelCase, валидация, клампы и отбраковка повреждённых данных.
- **Тесты:** 88 тест-методов (118 кейсов с `[Theory]`) на каталоги, физику, распределение, флаги,
  JSON, клампы, битые данные, детерминизм и запрещённые API.

### Файлы модуля

| Файл | Основные типы/методы |
|---|---|
| `src/Core/GalacticWonders/GalacticWonderEnums.cs` | `BinaryStarType`, `WonderKind`, `WonderRarity`, `WonderHazardLevel`, `WonderHazardFlags`, `WonderRewardKind`, `DiscoveryBadge`, `PlanetTier`, `PlanetClassSubtype`, `FairyTaleKind`, `GasGiantPalette`, `ProtoplanetaryDiskStage`, `PlanetAtmosphereKind` |
| `src/Core/GalacticWonders/WonderColor.cs` | `WonderColor` (`ToHex`, `Lerp`, `DistanceTo`) |
| `src/Core/GalacticWonders/GalacticWonderSeeds.cs` | `GalacticWonderDomain`, `GalacticWonderSeeds` (`Root`, `PackSystem`, `PackBody`, `For`, `BasisPoints`, `Mix`) |
| `src/Core/GalacticWonders/GalacticWonderConfig.cs` | `GalacticWonderConfig` (`Validate`, `Clamped`, `Default`) |
| `src/Core/GalacticWonders/BinaryStarModel.cs` | `BinaryStarDefinition`, `BinaryStarOrbit`, `BinaryStarCatalog`, `BinaryStarGenerator` |
| `src/Core/GalacticWonders/WonderCatalog.cs` | `WonderDefinition`, `WonderCatalog`, `WonderConstants` |
| `src/Core/GalacticWonders/WonderGeometry.cs` | `WonderGeometry` (`UnitVector`, `PositionAtDistance`, `Lerp`, `Tint`) |
| `src/Core/GalacticWonders/ProtoplanetaryDisk.cs` | `ProtoplanetaryDisk`, `DiskCollapseResult`, `ProtoplanetaryDiskGenerator` |
| `src/Core/GalacticWonders/WonderInstance.cs` | `WonderInstance`, `WonderReward` |
| `src/Core/GalacticWonders/WormholeTransition.cs` | `WormholePair`, `WormholeTravel`, `WormholeTransition` |
| `src/Core/GalacticWonders/GalacticCenter.cs` | `GalacticCenter`, `GalacticCenterVisit`, `GalacticCenterGenerator`, `GalacticCenterEncounter`, `GalacticBackgroundSample`, `GalacticCenterGradient` |
| `src/Core/GalacticWonders/PlanetClassModel.cs` | `PlanetClassDefinition`, `PlanetClass`, `PlanetClassCatalog` |
| `src/Core/GalacticWonders/PlanetClassGenerator.cs` | `PlanetClassGenerator` (`Generate`, `Create`, `Classify`, `BuildAtmosphere`, `IsBreathable`, `FindAdventureReplacement`) |
| `src/Core/GalacticWonders/WonderGenerator.cs` | `WonderSystem`, `GalacticWonderGalaxy`, `WonderGenerator`, `WonderDistribution` |
| `src/Core/GalacticWonders/GalacticWonderState.cs` | `GalacticWonderState`, `WonderSaveEntry`, `PlanetClassSaveEntry`, `BinaryStarSaveEntry`, `GalacticCenterSaveEntry`, `WonderOrbitSaveData`, `ProtoplanetaryDiskSaveData` |

---

## 2. Детерминизм и сиды

`GalacticWonderSeeds.Root(worldSeed) = SeedHelper.Combine(worldSeed, FNV("galactic-wonders"), ContentVersion, RulesetVersion)`.
Тег `"galactic-wonders"` не пересекается с legacy-генераторами (`galaxy`, `system`, `planet`, `orbit`,
`planets-extra`, `exotic`), поэтому модуль не сдвигает существующие миры и golden-снимки.

Ключи:

- `PackSystem(galaxy, system) = (galaxy << 32) | (system & 0xFFFFFFFF)`;
- `PackBody(galaxy, system, body) = (galaxy << 40) | ((system & 0xFFFF) << 24) | body`.

Домены и назначения:

| Домен | Назначения |
|---|---|
| `BinaryStar` | `PurposeBinaryType=1`, `PurposeBinaryOrbit=2`, `PurposeBinaryIdentity=3` |
| `Wonder` | `Spawn=10`, `Pick=11`, `InstanceSeed=12`, `Identity=13`, `Disk=14`, `DiskCollapse=15`, `WormholeLink=16` |
| `GalacticCenter` | `Entity=20`, `Reward=21` |
| `PlanetClass` | `Tier=30`, `Subtype=31`, `InstanceSeed=32`, `Identity=33` |

`For(root, domain, key, purpose, index)` — четырёхшаговое SplitMix64-перемешивание; `BasisPoints(hash) = hash % 10000`.
Направления в пространстве — отбор в кубе и нормализация (`WonderGeometry.UnitVector`), без тригонометрии.
`DateTime`, системный ГПСЧ, `Guid`, `GetHashCode`, Godot, консоль, блокирующие вызовы и текущая
культура в модуле отсутствуют (проверяется тестом).

---

## 3. Двойные звёзды

### 3.1. Каталог и веса

| Id | Тип | Компоненты | Вес, б.п. | Редкость |
|---|---|---|---|---|
| `binary-mm` | MM | M + M | 4500 | обычная |
| `binary-gg` | GG | G + G | 2400 | нерегулярная |
| `binary-mg` | MG | M + G | 1500 | редкая |
| `binary-mo` | MO | M + O | 800 | очень редкая |
| `binary-go` | GO | G + O | 700 | очень редкая |
| `binary-oo` | OO | O + O | 100 | легендарная |

Сумма весов — 10000. `OO` и `GO` помечены `IsRareCombination`.

### 3.2. Орбита и физика

- Массы/радиусы компонентов — из `ScaleModelV2.Star(SpectralClass)`, не случайные.
- Большая полуось относительной орбиты `a` берётся из диапазона типа и не меньше
  `2.2·(R₁ + R₂)`; эксцентриситет `0…0.85` (для OO — до 0.55, GO — до 0.70).
- Период: `T = 2π·√(a³/μ)`, `μ = μ☉·(M₁ + M₂)`, `μ☉ = ScaleModelV2.MuSun`.
- Радиусы вокруг барицентра: `r₁ = a·M₂/M`, `r₂ = a·M₁/M`; позиции —
  `OrbitalMechanics.PositionAt(RelativeOrbit, t)` со знаком минус для первого компонента.
- Взвешенная сумма `M₁·r₁ + M₂·r₂ = 0` (проверяется тестом).
- Затмения: линия наблюдения `+Z`; проекция относительного вектора на XY сравнивается с `R₁ + R₂`.
  `EclipseDepth ≈ (min(R)/max(R))²` в пределах `0.02…0.98`, `EclipseFraction = (R₁+R₂)/(π·a·(1−e))`
  с клампом `0…0.5`, `EclipseDuration = T·EclipseFraction`.
  `EclipseFactorAt(t)` линейно спадает от глубины в центре затмения до 0 на краю.
- Приливы: `a_t = 2·μ_comp·R/a³`, в единицах `g⊕` (`ScaleModelV2.StandardGravity`).
- Предел Роша: `R₁·∛(2·M₁/M₂)`; сгенерированные пары устойчивы (`RocheStable`).
- `ForSpectralClass` связывает существующую модель: `SpectralClass.Binary` → взвешенный выбор,
  `M` → MM/MG/MO, `G` → GG/GO, `O` → OO, `A/B` → OO, `F/K` → GG/GO. Это только данные,
  `StarSystemModel` не меняется.

---

## 4. Редкие объекты

### 4.1. Каталог

| Id | Вид | Редкость | Вес | Дистанция, AU | Опасность | Награда |
|---|---|---|---|---|---|---|
| `wonder-comet` | комета | Common | 1400 | 0.5–14 | Moderate (столкновение) | ScienceData 1–3 |
| `wonder-asteroid-belt` | пояс | Common | 1200 | 1.5–5 | Low (столкновение) | ScienceData 1–2 |
| `wonder-nebula` | туманность | Uncommon | 700 | 3000–20000 | Low (радиация) | ScienceData 1–2 |
| `wonder-distant-galaxy` | далёкая галактика | Uncommon | 700 | 8000–60000 | None | — |
| `wonder-black-hole` | чёрная дыра | Rare | 240 | 5–60 | Lethal (гравитация/приливы/радиация) | ScienceData 2–5 |
| `wonder-protostar-disk` | протопланетный диск | Rare | 150 | 0.5–8 | Moderate (тепло/столкновение) | ScienceData 1–4 |
| `wonder-wormhole` | червоточина | VeryRare | 90 | 10–120 | High (червоточина/гравитация) | — |
| `wonder-black-hole-disk` | диск у ЧД | VeryRare | 40 | 2–20 | Critical | ScienceData 3–6 |
| `wonder-galactic-center` | центр галактики | Unique | 0 | 0 | High | EndGame |

Чёрная дыра связана с существующим `ExoticCatalog.BlackHoleStellarId` (`bh-stellar`) строкой
`LinkedExoticId`; жёсткой зависимости от `DarkSpace.Core.Exotic` нет. Оба вида ЧД/червоточины
разрешают связь `AllowsWormholeLink`.

### 4.2. Распределение, наблюдаемость, награды

- `WonderDistribution.TotalSpawnWeight`, `Share`, `ExpectedPerSystem`, `ExpectedPerGalaxy`,
  `BinaryStarProbability` — аналитические оценки без бросков.
- Слоты системы: `MaxWondersPerSystem = 4` по умолчанию, шанс слота `3200` б.п.; лимиты
  `MaxCometsPerSystem = 3`, `MaxBeltsPerSystem = 1`; уникальный центр в системы не попадает.
- `WonderDefinition.VisibilityAt(distance, deepScan)` — спад `1/(1 + d/falloff)`; `RequiresDeepScan`
  обнуляет видимость без глубокого сканирования. `IsObservableAt` дополнительно проверяет радиус сканера.
- Награда `WonderInstance.ClaimReward()` детерминирована сидом и диапазоном `RewardMin…RewardMax`;
  после `WithRewarded()` возвращает `None`. Опасность `HazardLevelAt` даёт `Lethal` в центре зоны,
  `Low` на её краю и `None` снаружи.
- `WonderInstance.Discover(gameSecond, isFirstDiscoverer)` ставит `DiscoveryBadge.Pioneer`
  («Первооткрыватель») первому обнаружившему; для центра — `CoreCartographer`.

### 4.3. Кометы, пояса и фон

- Комета получает кеплерову орбиту вокруг звезды (эксцентриситет 0.35–0.92), хвост 0.001–0.05 AU
  и риск столкновения 1–25 % за пересечение.
- Астероидный пояс — `BeltInnerAu`, `BeltOuterAu` (ширина 0.5–3 AU), `BodyCount` 1000–500000,
  риск 0.1–8 % за пересечение. Навигация и столкновения — данные для следующих фаз.
- Далёкие галактики и туманности — фоновые объекты с большими дистанциями; далёкая галактика —
  «декорация» без награды (`IsScenery`).

---

## 5. Протопланетный диск и коллапс

- Стадии: `GasCloud` (25 %), `DustDisk` (30 %), `Planetesimal` (23 %), `Protoplanet` (17 %),
  `Collapse` (5 %) для звезды; у чёрной дыры коллапс не генерируется, стадии смещены к ранним.
- Внутренний/внешний радиус: звезда `0.05–0.8 / 2–20 AU`, ЧД `0.01–0.2 / 0.5–5 AU`.
- Массы: газ `0.001–0.12 M☉`, пыль `1–15 %` газа; возраст `0.1–10` млн лет (ЧД — до 40).
- Вращение: `v(r) = √(μ_central/r)`, `T_orb = 2πr/v`; температура `T(r) = T_inner·(r_in/r)^0.75`.
- `CanCollapse` истинно для `Planetesimal/Protoplanet/Collapse`.
- `ProtoplanetaryDiskGenerator.Collapse(disk)` возвращает `DiskCollapseResult`:
  класс звезды (для ЧД — `BlackHole`), число планет (1–12 для звезды, 0–4 для ЧД),
  газовые гиганты, наличие пояса, возраст и `FinalStage = Collapse`.
- В `WonderGenerator` диск вокруг звезды — `wonder-protostar-disk`, вокруг ЧД — `wonder-black-hole-disk`
  (реже, опаснее, с большим радиусом/температурой).

---

## 6. Червоточина

- `WormholePair.Create(worldSeed, galaxyA, systemA, galaxyB, systemB)` создаёт два устья с взаимными
  `LinkedWonderId` и детерминированными позициями/радиусами/оттенками.
- `WormholeTransition.IsLinkedPair(entry, exit)` проверяет вид `Wormhole`, разные id и взаимные ссылки.
- `WormholeTransition.Between(entry, exit, timeSeconds)` возвращает `WormholeTravel`:
  `TravelSeconds = clamp(45 + 0.5·distance, 45, 900)`, `FuelCost = 0.5 + 0.002·distance`,
  `HullDamage = 0`, `RequiresTool = false`. Несвязанная пара даёт `Invalid`.
- Прямой прыжок через горизонт ЧД в этой фазе не моделируется; червоточина — безопасный проход
  между устьями, которые в мире будут размещаться у чёрных дыр.

---

## 7. Центр галактики и фон

- `GalacticCenterGenerator.Generate(worldSeed, galaxyIndex)` — имя, существо, 3 реплики, позиция
  у центра, радиус 0.05–0.10 AU, `EndGame`, `IsOneTime`, `rednessRadius` 30 000–45 000 AU.
- `GalacticCenterEncounter.Visit(center, alreadyVisited)`: первый визит выдаёт награду
  `EndGame`/`ArchitectGiftId` и `EndsGame = true`; повторный — `Granted = false`, `IsRepeat = true`.
- `GalacticCenterGradient.Redness(d, R) = (1 − d/R)^1.5` (0…1); `Tint` линейно переходит от
  `OuterTint (10,14,28)` к `InnerTint (96,24,20)`; `StarDensityMultiplier = 1 + 2.5·redness`.
  `Sample(position, radius)` возвращает все три величины для будущего рендера фона.

---

## 8. Категории планет

### 8.1. Каталог (21)

| Id | Tier | Подтип | Биом | Атмосфера | T, °C | Обитаемость | Колония | Терраформ | Посадка | Пряность |
|---|---|---|---|---|---|---|---|---|---|---|
| `t0-ice` | T0 | Ice | Ice | Thin | −220…−40 | 5 | нет | да | да | да |
| `t0-lava` | T0 | Lava | Volcanic | Toxic | 300…900 | 1 | нет | нет | да | да |
| `t0-rocky` | T0 | Rocky | Rocky | Thin | −80…80 | 10 | нет | да | да | да |
| `t0-water` | T0 | Water | Oceanic | Thin | −10…60 | 15 | нет | да | да | да |
| `t0-plutonian` | T0 | Plutonian | Ice | None | −240…−120 | 1 | нет | нет | да | нет |
| `t0-arid` | T0 | Arid | Desert | Thin | 20…140 | 8 | нет | да | да | да |
| `t0-boiling` | T0 | Boiling | Toxic | Toxic | 150…500 | 2 | нет | нет | да | да |
| `t0-melting` | T0 | Melting | Volcanic | Steam | 600…1500 | 0 | нет | нет | да | да |
| `t1-microbial` | T1 | Microbial | Oceanic | Thin | 0…40 | 30 | да | нет | да | да |
| `t2-biosphere` | T2 | Biosphere | Jungle | Breathable | 5…45 | 65 | да | нет | да | да |
| `t3-civilized` | T3 | Civilized | Jungle | Breathable | 5…40 | 90 | да | нет | да | да |
| `special-homeworld` | Special | Homeworld | Oceanic | Breathable | 10…30 | 95 | да | нет | да | да |
| `special-cube` | Special | Cube | Exotic | Thin | −20…60 | 20 | да | нет | да | да |
| `special-fairy-tale` | Special | FairyTale | Jungle | Breathable | 0…50 | 80 | да | нет | да | да |
| `special-spiceless` | Special | Spiceless | Desert | Thin | 10…90 | 40 | да | нет | да | **нет** |
| `special-save-game-echo` | Special | SaveGameEcho | Rocky | Thin | −50…50 | 40 | нет | нет | да | да |
| `special-moon` | Special | Moon | Rocky | None | −180…40 | 5 | да | нет | да | нет |
| `special-gas-giant` | Special | GasGiant | GasGiant | Dense | −180…−20 | 0 | нет | нет | **нет** | нет |
| `special-adventure` | Special | Adventure | Desert | Thin | 0…80 | 10 | нет | нет | да | да |
| `special-earth` | Special | Earth | Oceanic | Breathable | 5…30 | 100 | да | **нет** | да | нет |
| `special-no-stage-sign` | Special | NoStageSign | Rocky | Thin | −80…80 | 12 | нет | да | да | да |

### 8.2. Генерация и редкость

- Группы: T0 60 %, T1 18 %, T2 12 %, T3 7 %, особая 3 %.
- Внутри T0 — веса подтипов (сумма 10000): ice 1800, rocky 2200, arid 1500, lava 1100,
  water 900, plutonian 900, boiling 800, melting 800; внутри особых — от homeworld (5) до
  gas giant (30), Earth/NoStageSign — редко/часто согласно каталогу.
- `Generate` выбирает группу по отдельному сиду, подтип — взвешенно, затем температуру/обитаемость/
  палитру/сказочный вид детерминированно.
- `Create(definitionId, seed, bodyIndex)` — прямой экземпляр для тестов/сейва.
- `Classify(PlanetData, worldSeed)` — только чтение: `GasGiant → special-gas-giant`,
  `Ice → t0-ice`, `Volcanic (≥600 °C) → t0-melting` иначе `t0-lava`, `Oceanic → t0-water`,
  `Desert → t0-arid`, `Toxic → t0-boiling`, `Radioactive → t0-plutonian`, `Exotic → special-cube`,
  жизнь без флоры → T2, жизнь с флорой и агрессивной фауной → T3.
- `Terraform()` разрешён только при `CanTerraformNow`; для T0 после терраформирования
  `CanColonizeNow = true`. Земля защищена (`ProtectFromTerraform`), газовый гигант не сажается
  и не колонизируется, спутник требует хозяина (`HostBodyIndex`), гибнет с ним (`DiesWithHost`)
  и имеет малую площадь (`SurfaceAreaFactor = 0.05`; у газового гиганта — 0).
- `FindAdventureReplacement` возвращает ближайшую неисследованную T0 для планеты-приключения.

### 8.3. Атмосфера

- `BuildAtmosphere(kind, seed)` → `(AtmosphereComposition, PressureKPa)`:
  `None` — вакуум/0; `Thin` — N₂/CO₂/Ar; `Breathable` — N₂ 78 %/O₂ 21 %/Ar 1 %;
  `Toxic` — CO₂/SO₂/H₂S/N₂; `Dense` — H₂/He/CH₄; `Steam` — H₂O/CO₂/SO₂.
- Давление: Thin ≈ 4–14.4 кПа, Breathable ≈ 81–121.6, Toxic ≈ 168–384, Dense ≈ 90000–110000,
  Steam ≈ 150–350 кПа.
- `IsBreathable(kind, pressure)` — только `Breathable` при 50–150 кПа.

---

## 9. Публичный API (кратко)

```csharp
using DarkSpace.Core.Data;
using DarkSpace.Core.GalacticWonders;

// Двойные звёзды
BinaryStarOrbit pair = BinaryStarGenerator.Generate(BinaryStarType.GO, seed: 42UL);
Vector3D primary = pair.PrimaryPositionAt(timeSeconds: 10.0);
Vector3D secondary = pair.SecondaryPositionAt(10.0);
double eclipse = pair.EclipseFactorAt(10.0);
double tideG = pair.TidalAccelerationPrimaryG;

// Редкие объекты системы и галактики
WonderSystem system = WonderGenerator.GenerateSystem(worldSeed, galaxyIndex: 0, systemIndex: 12);
GalacticWonderGalaxy galaxy = WonderGenerator.GenerateGalaxy(worldSeed, 0, systemCount: 256);
WonderInstance wonder = system.Wonders[0];
Vector3D position = wonder.PositionAt(timeSeconds: 30.0);
bool visible = wonder.IsWithinScannerRadius(shipPosition, 30.0, scannerRadiusAu: 50.0, deepScan: true);
WonderReward reward = wonder.ClaimReward();

// Червоточина
WormholePair gate = WormholePair.Create(worldSeed, 0, 1, 0, 9);
WormholeTravel travel = WormholeTransition.Between(gate.Entry, gate.Exit, 0.0); // HullDamage = 0

// Диск
ProtoplanetaryDisk disk = ProtoplanetaryDiskGenerator.Generate(seed: 7UL);
if (disk.CanCollapse)
{
    DiskCollapseResult collapsed = ProtoplanetaryDiskGenerator.Collapse(disk);
}

// Центр галактики
GalacticCenter center = GalacticCenterGenerator.Generate(worldSeed, 0);
GalacticCenterVisit visit = GalacticCenterEncounter.Visit(center, alreadyVisited: false);
GalacticBackgroundSample background = GalacticCenterGradient.Sample(new Vector3D(1000, 0, 0), 40_000.0);

// Планеты
PlanetClass generated = PlanetClassGenerator.Generate(worldSeed, 0, 12, 2);
PlanetClass mapped = PlanetClassGenerator.Classify(planetData, worldSeed);
PlanetClass earth = PlanetClassGenerator.Create(PlanetClassCatalog.EarthId, seed: 1UL);
bool canLand = earth.IsLandable;
bool canTerraform = earth.CanTerraformNow;
int replace = PlanetClassGenerator.FindAdventureReplacement(planets, adventureIndex: 3);

// Сейв
string json = GalacticWonderState.Capture(
    wonders: system.Wonders,
    planets: new[] { generated },
    binaries: system.BinaryStar is null ? null : new[] { system.BinaryStar }).ToJson();
GalacticWonderState restored = GalacticWonderState.FromJson(json);
```

---

## 10. JSON-сохранение (`GalacticWonderState`, схема 1)

```json
{
  "schemaVersion": 1,
  "wonders": [
    {
      "id": 123,
      "seed": 456,
      "definitionId": "wonder-black-hole",
      "galaxyIndex": 0,
      "systemIndex": 12,
      "positionX": 10.5,
      "positionY": 0.0,
      "positionZ": -3.0,
      "timeOffsetSeconds": 0.0,
      "visualRadiusAu": 0.0000002,
      "rotationPeriodSeconds": 1.5,
      "linkedWonderId": 0,
      "beltInnerAu": 0.0,
      "beltOuterAu": 0.0,
      "tailLengthAu": 0.0,
      "bodyCount": 0,
      "collisionRiskPerCrossing": 0.0,
      "tintR": 20,
      "tintG": 16,
      "tintB": 24,
      "discovered": true,
      "rewarded": true,
      "isFirstDiscoverer": true,
      "badge": "Pioneer",
      "firstSeenGameSecond": 100.0,
      "orbit": null,
      "disk": null
    }
  ],
  "planets": [
    {
      "id": 789,
      "seed": 1011,
      "definitionId": "t3-civilized",
      "tier": "T3",
      "subtype": "Civilized",
      "temperatureC": 22.0,
      "habitability": 90,
      "discovered": true,
      "terraformed": false,
      "hostBodyIndex": -1,
      "fairyKind": null,
      "giantPalette": null
    }
  ],
  "binaries": [
    { "seed": 1213, "type": "GO" }
  ],
  "center": { "seed": 1415, "visited": true, "rewardClaimed": true }
}
```

- `camelCase`, инвариантная культура (`System.Text.Json`).
- `FromJson` бросает `InvalidDataException` при: неверной версии схемы, отсутствии массивов,
  `null`-записях, дублях id/сидов, неизвестном `definitionId`/`type`, неверном enum, нефинитных
  числах, некорректной орбите (`a ≤ 0`, `e ∉ [0,1)`, `T ≤ 0`), некорректном диске, несоответствии
  `tier`/`subtype` каталогу, терраформировании запрещённой категории, награде без обнаружения,
  награде центра без визита, спутнике без хозяина.
- **Клампы при чтении:** визуальный радиус `0…1e12 AU`; позиция/дистанции `±1e15 AU`;
  период вращения `0…1e12`; `BodyCount 0…1e9`; риск столкновения `0…1`; температура `−1000…1000 °C`;
  обитаемость `0…100`; `HostBodyIndex −1…1e6`; возраст диска `0…1e6` млн лет;
  число планет диска `0…1000`.
- `TryFromJson` возвращает `false` без исключения для пустого/битого JSON.
- `Capture` проверяет дубли и валидность до сериализации.

---

## 11. Что НЕ входит в Phase 0

- Нет интеграции в `StarSystemModel`, `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`,
  `CommandCodec`, golden-снимки, `SaveGame`, сеть и A-Life; существующие форматы не меняются.
- Нет 3D-моделей, шейдеров, скайбокса, ЛOD, маркеров карты, UI центра/диалогов/каталога,
  звука и анимаций. `WonderColor`, `Tint`, `GalacticBackgroundSample` — только данные.
- Нет реальной посадочной геометрии планет категорий: модуль отдаёт биом, атмосферу, флаги и лут;
  `LandingSiteGenerator`/`SurfaceLayout`/`PlanetTerrain` не вызываются.
- Нет гравитационной динамики комет/поясов в тике, N-body, реальных столкновений и урона:
  комета имеет кеплерову орбиту-данные, пояс — радиусы/риск.
- Нет прямого прыжка через горизонт чёрной дыры, Керра, аккреции, релятивистских эффектов;
  червоточина — безопасный проход между двумя устьями.
- Нет изменения каталогов существующих `PlanetType`/биомов/`Atmosphere` и их правил.
- Нет редактирования существующих файлов проекта и обновления `MEMORY.md` (задача Phase 0 —
  только новые файлы, тесты и этот документ).

---

## 12. План интеграции (следующие фазы)

1. **Снимок и golden:** добавить производный раздел в `SimulationSnapshot`/`SnapshotDigest`
   (или отдельный снимок модуля) только после ручного ревью; `GalacticWonderSeeds.Root` уже отделён
   от legacy-сидов, поэтому существующие golden-поля не сдвигаются.
2. **Системы и двойные звёзды:** при `SetCurrentSystem` вызывать `WonderGenerator.GenerateSystem`
   с текущим `SpectralClass` (для `Binary` — принудительная пара), хранить `BinaryStarOrbit` как
   дополнительный слой; планеты и их орбиты не пересчитывать.
3. **Редкие объекты:** регистрировать `WonderInstance` в локальной системе, позицию брать из
   `PositionAt(simTime)`, обнаружение — через существующие журналы/события (`Discover`),
   награды — через `ClaimReward` и команды ядра.
4. **Центр:** при достижении ядра вызывать `GalacticCenterEncounter.Visit`, сохранять
   `GalacticCenterSaveEntry`; событие «конец игры» — отдельный флаг/сценарий, не мутация UI.
5. **Планеты:** использовать `Classify(PlanetData)` для отображения категории и правил колонии;
   `CanColonizeNow`/`CanTerraformNow`/`IsLandable`/`LootTier` — вход для существующих систем
   посадки, колоний и лута; `Atmosphere` — для `EnvironmentTable`/скафандра.
6. **Рендер:** фон — `GalacticCenterGradient.Sample`; кометы — орбита + `TailLengthAu`; пояса —
   радиусы/`BodyCount`; диски — `CanCollapse`/`Stage`/цвет; двойные звёзды — два источника света
   по `PrimaryColor`/`SecondaryColor`, затмения — `EclipseFactorAt`.
7. **Сеть:** синхронизировать только рантайм-флаги (`Discovered`, `Rewarded`, `Badge`, `Terraformed`,
   `Center`) и `GalacticWonderConfig`; каталоги и позиции детерминированы.

---

## 13. Проверка

Windows, .NET 8, Godot не запускался:

```text
dotnet build DarkSpace.sln -v q                                   # 0 предупреждений, 0 ошибок
dotnet test tests/UnitTests/UnitTests.csproj                      # 4194/4194
dotnet test tests/IntegrationTests/IntegrationTests.csproj        # 44/44
dotnet test tests/UnitTests/UnitTests.csproj --filter "FullyQualifiedName~GalacticWonder"
                                                                  # 118 кейсов, 0 падений
```

Покрытие:

- **Двойные звёзды:** каталог/веса/редкие комбинации, все 6 типов, третий закон Кеплера,
  барицентр, затмения (согласованность, периодичность, границы), Рош, приливы, маппинг
  `SpectralClass`, `TryGetType`, контраст, совместимость с `OrbitalMechanics`.
- **Редкие объекты:** каталог/виды/фоны, редкость/веса, наблюдаемость/глубокое сканирование,
  распределение, детерминизм, лимиты, статистика 200 систем, связь с `Exotic`/червоточиной,
  позиция/орбита, обнаружение/«Первооткрыватель», награды, зоны опасности, диски/коллапс,
  червоточина/урон 0, центр/повторный визит, градиент, пояс/комета.
- **Планеты:** 21 категория, T0/T1–T3/особые, 10 сказочных видов, 4 палитры, генерация/детерминизм,
  достижимость всех групп, терраформирование/запреты, газовый гигант, спутник, родная планета,
  Земля, пряность, знак этапа, куб/сохранённая игра/приключение, атмосферы/дыхание,
  `Classify` и `FindAdventureReplacement`.
- **JSON:** round-trip объектов/планет/двоек/центра, пустое состояние, версия, отсутствующие массивы,
  неизвестные id, дубли, битые enum/орбита/диск/tier, награда без открытия, клампы, `TryFromJson`,
  детерминизм JSON и запрещённые API.

---

## 14. Риски и ограничения

- **Игровые условности:** массы/радиусы и кеплеровы формулы физические, но периоды двоек и
  дисков выражены в игровых секундах; для наглядности на тике 1/60 с возможны очень короткие
  периоды у тесных пар — представление может замедлять/масштабировать анимацию.
- **Затмения — геометрия:** модель не учитывает потемнение к краю, вращение звёзд, перенос массы,
  несферичность и релятивистские эффекты; глубина/длительность — аппроксимация для геймплея.
- **Распределение:** веса — стартовый баланс Phase 0; статистические тесты фиксируют лишь порядок
  частот, а не точные проценты. Изменение каталогов требует поднять `ContentVersion`/`RulesetVersion`.
- **Категории планет:** `Classify` намеренно консервативен и не заменяет существующую генерацию
  `PlanetType`; новые флаги (куб, сказка, Земля) — данные для будущих правил, а не готовый геймплей.
- **Спутники:** `HostBodyIndex` — индекс в порядке орбит; при интеграции нужно валидировать,
  что хозяин существует и сам не является спутником.
- **Диски:** профили температуры/плотности — согласованные формулы, а не численное решение
  уравнений аккреции; `Collapse` возвращает данные системы, но не создаёт её.
- **Червоточина:** безопасный проход гарантирован только для корректно связанной пары;
  размещение устьев у чёрных дыр и визуализация — задача следующих фаз.
- **Кросс-платформенность:** направления получаются отбором в кубе (без тригонометрии), но
  `Math`-операции с плавающей точкой в физике двоек, как и в остальном ядре, предполагают
  повторяемость на одном рантайме; побитовая стабильность между архитектурами не гарантируется.
- **Запрещённые API:** `DateTime`, `System.Random`, `Guid`, `GetHashCode`, Godot, консоль,
  блокирующие вызовы и текущая культура в `src/Core/GalacticWonders/**` отсутствуют (тест).