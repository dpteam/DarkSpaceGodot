# Dark Space — «Планетные диковины»: Phase 0 (детерминированное ядро)

**Дата:** 2026-12-16
**Статус:** Phase 0 реализована изолированно в `src/Core/PlanetsExtra/**` (namespace `DarkSpace.Core.PlanetsExtra`).
В `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden-снимки, сеть, UI, `SaveGame` и генерацию
существующих миров **не интегрирована**; существующие файлы проекта не изменялись.
**Основание:** `ROADMAP.md` («Космос — действительно настоящий» → «Планемо (планеты-сироты)»; волна 2 →
«Планетные структуры и руины», «Поселения по уровню развития», «Реакции местных»), `AGENT.md`,
`docs/space-curiosities.md`, `docs/stationgen-phase0.md` (образцы автономных модулей Phase 0),
`src/Core/Data/PlanetData.cs`, `src/Core/Inventory/BiomeResources.cs`, `src/Core/Systems/Planets/PlanetTerrain.cs`.
**Область изменений:** только новые файлы `src/Core/PlanetsExtra/*.cs`, `tests/UnitTests/PlanetsExtra*Tests.cs`,
`tests/UnitTests/PlanetsExtraTestKit.cs` и этот документ.

---

## 1. Назначение

Phase 0 даёт чистое детерминированное ядро для трёх связанных сущностей:

1. **Планемо (планеты-сироты)** — редкие свободные тела без звезды: на окраине системы или в межзвёздном
   дрейфе; с остаточным теплом, геотермальными зонами, биомом, атмосферой, опасностями, 50/50-механикой
   «богатая находка или пустышка/ловушка».
2. **Структуры и руины** — процедурные префабы по типу и биому (заброшенные здания, заледеневшие руины на
   `Ice`, обугленные на `Volcanic`, заросшие на `Oceanic`/`Jungle`, шахты, кратеры, обломки, маяки, храмы,
   лаборатории, аванпосты, хранилища) с координатами на посадочной сетке, лутом, исследованием и историей.
3. **Поселения по уровню развития и реакции местных** — племена, современные города, мегаполисы космического
   уровня, купольные поселения, летающие города на газовых гигантах, орбитальные и астероидные колонии, руины;
   культура, язык, технологии, население, экономика, локальная соцсеть и заготовленные реплики/тона/отношение.

Лор опирается на `SCENARIO.md`: Великий Архитектор и его молчание, Технические Мануалы, Империя Зари,
Синдикат Пустоты, Свободные Кланы, станции и колонии сектора.

### Файлы

| Файл | Основные типы |
|---|---|
| `PlanetsExtraEnums.cs` | `PlanemoAnchor`, `PlanemoAtmosphereKind`, `PlanemoHazard`, `PlanemoOutcome`, `PlanemoRarity`, `PlanemoRewardKind`, `StructureKind`, `StructureCondition`, `StructureLootKind`, `StructureHazard`, `SettlementKind`, `SettlementTechLevel`, `SettlementCulture`, `SettlementReactionKind`, `SettlementDisposition`, `DialogueTone` |
| `PlanetsExtraSeeds.cs` | `PlanetsExtraDomain`, `PlanetsExtraSeeds` (`Root`, `PackSystem`, `PackBody`, `For`, `BasisPoints`, `Mix`, `ContentVersion/RulesetVersion`) |
| `PlanetsExtraConfig.cs` | `PlanetsExtraConfig` (шансы в базисных пунктах, лимиты, `Validate`, `Clamped`) |
| `PlanemoDefinitions.cs` | `PlanemoDefinition`, `PlanemoRewardDefinition` |
| `PlanemoCatalog.cs` | `PlanemoCatalog` (архетипы, таблицы находок и пустышек, `WeightOf`, `FindPlanemo`, `FindReward`) |
| `PlanemoInstance.cs` | `PlanemoInstance` (данные + `PositionAt`/`VelocityAt`/`DistanceTo`/`IsWithinScannerRadius`/`ToSnapshot`) |
| `PlanemoSnapshot.cs` | `PlanemoSnapshot` (обёртка с `Discovered`/`Claimed`/`FirstSeenGameSecond`, `WithDiscovered`/`WithClaimed`, `ToInstance`) |
| `PlanemoGenerator.cs` | `PlanemoGenerator` (`GenerateSystem`, `GenerateOutskirts`, `GenerateInterstellar`) |
| `StructureDefinitions.cs` | `StructureDefinition` |
| `StructureCatalog.cs` | `StructureCatalog` (структуры, `Find`, `SupportsBiome`, `GetLootTexts`) |
| `StructureInstance.cs` | `StructureInstance` (данные + `SurfaceElevationKm`/`SurfacePositionAu` через `PlanetTerrain`, `WithState`) |
| `StructureGenerator.cs` | `StructureGenerator` (`GenerateForPlanet`, `GenerateForBody`, `DirectionFrom`) |
| `SettlementDefinitions.cs` | `SettlementKindDefinition`, `SettlementReactionLine`, `SettlementReactionDefinition` |
| `SettlementCatalog.cs` | `SettlementCatalog` (типы, реакции, культуры, слоги языка, основы соцсетей) |
| `SettlementInstance.cs` | `SettlementInstance` (`WithState`, `WithReputation`) |
| `SettlementGenerator.cs` | `SettlementGenerator` (`GenerateForPlanet`, `GenerateForBody`, `IsCompatible`, `PopulationBand`) |
| `PlanetsExtraSaveState.cs` | `PlanetsExtraSaveState`, `PlanemoSaveEntry`, `StructureSaveEntry`, `SettlementSaveEntry`, `SettlementReactionLineSaveEntry` |

---

## 2. Сиды и детерминизм

`PlanetsExtraSeeds.Root(worldSeed) = SeedHelper.Combine(worldSeed, FNV("planets-extra"), ContentVersion, RulesetVersion)`.
Тег `"planets-extra"` не пересекается с legacy-генераторами (`galaxy`, `system`, `planet`, `orbit`, `curiosities`,
`stationgen`), поэтому модуль не сдвигает существующие миры и golden-снимки.

Ключи: `PackSystem(galaxyIndex, systemIndex) = (galaxy << 32) | system`, `PackBody(galaxy, system, body) = (galaxy << 40) | ((system & 0xFFFF) << 24) | body`.

Домены: `Planemo = 1`, `Structure = 2`, `Settlement = 3`. Назначения (`Purpose*`):

| Домен | Назначения |
|---|---|
| Planemo | `Spawn=1`, `Pick=2`, `InstanceSeed=3`, `Identity=4`, `LootRoll=5`, `LootPick=6` |
| Structure | `Spawn=10`, `Pick=11`, `InstanceSeed=12`, `Identity=13` |
| Settlement | `Spawn=20`, `KindPick=21`, `InstanceSeed=22`, `Identity=23`, `Reaction=24` |

`For(root, domain, key, purpose, index)` — четырёхшаговое SplitMix64-перемешивание; `BasisPoints(hash) = hash % 10000`.
Для каждого экземпляра от `InstanceSeed` создаётся `DeterministicRandom` (SplitMix64). Направления в
пространстве получаются отбором в кубе (без тригонометрии), координаты на поверхности — той же `sin/cos`-формулой,
что и в `LandingSiteGenerator` (сетка 0.5°). Системный ГПСЧ, часы, `Guid`, `GetHashCode`, `Godot`, `Console.WriteLine`
в модуле запрещены и проверяются тестом.

Изменение каталогов или формул требует увеличить `ContentVersion` или `RulesetVersion` в `PlanetsExtraSeeds`.

---

## 3. Планемо

### 3.1. Каталог архетипов (9)

| Id | Биом | Атмосфера | Опасности | Радиус, км | T, K | g | Тепло | Сажаемая |
|---|---|---|---|---|---|---|---|---|
| `ice_wanderer` (Common) | Ice | Thin | ExtremeCold, Cryovolcanism | 2800–9200 | 22–78 | 0.18–0.95 | нет | да |
| `subsurface_ocean` (Rare) | Oceanic | SubsurfaceOcean | ExtremeCold, Geothermal | 5200–11400 | 61–184 | 0.35–1.35 | да | да |
| `lava_remnant` (Rare) | Volcanic | Lava | Geothermal, UnstableCrust, ExtremeCold | 2400–8100 | 720–1640 | 0.14–1.10 | да | да |
| `toxic_shroud` (Rare) | Toxic | Toxic | ToxicAtmosphere, Radiation | 4100–9300 | 204–412 | 0.30–1.20 | да | да |
| `dead_core` (Common) | Rocky | None | ExtremeCold, CrateredSurface | 1150–4600 | 8–44 | 0.04–0.36 | нет | да |
| `crystal_exotic` (Legendary) | Exotic | Thin | Radiation, UnstableCrust | 2100–7400 | 88–302 | 0.12–0.88 | да | да |
| `subbrown_dwarf` (Rare) | GasGiant | HydrogenHelium | Radiation, DebrisField | 39000–79000 | 410–1180 | 2.4–9.5 | да | нет |
| `steam_ghost` (Common) | Desert | Steam | Geothermal, UnstableCrust | 4000–8800 | 318–528 | 0.28–1.15 | да | да |
| `radioactive_cinder` (Rare) | Radioactive | None | Radiation, CrateredSurface, UnstableCrust | 1900–6200 | 31–121 | 0.08–0.55 | да | да |

Веса редкости: Common 60, Rare 25, Legendary 8. Биом — обычный `PlanetType`, поэтому посадка, атмосфера и
биомные ресурсы используют существующие таблицы.

### 3.2. Генерация и редкость

- `GenerateSystem(worldSeed, galaxyIndex, systemIndex, config?)` → сначала объекты окраины (слоты `0..MaxPlanemosOnOutskirts−1`),
  затем межзвёздный дрейф (слоты `0..MaxPlanemosInterstellar−1`).
- `GenerateOutskirts(...)` и `GenerateInterstellar(...)` — только соответствующий якорь.
- Шанс слота: `slot == 0 || chanceBase >= 10000 ? chanceBase : chanceBase / (4 * slot)`; при `BasisPoints(spawnHash) >= chance` слот пропускается.
- Лимиты: `MaxPlanemosOnOutskirts = 2`, `MaxPlanemosInterstellar = 1`, `MaxPlanemosTotalPerSystem = 3`.
- Шансы по умолчанию: окраина 12 % (`1200` б.п.), дрейф 7 % (`700` б.п.).
- Тип выбирается взвешенно среди архетипов, допустимых для якоря (`AllowsOutskirts`/`AllowsInterstellar`), повтор архетипа
  в одной системе исключается (`ContainsType`).
- Индекс слота для дрейфа сдвинут на `InterstellarSlotOffset = 1000`, чтобы решения не пересекались с окраиной.

### 3.3. Физика и геометрия

- Позиция и скорость — относительно барицентра звезды системы (AU и AU/игровую секунду) на эпоху `t = 0`.
- Окраина: расстояние `40.5…90 AU` (за `ScaleModelV2.MaxOrbit = 40 AU`), скорость дрейфа `0.2…3.0 км/с`.
- Межзвёздный дрейф: `180…520 AU` от барицентра (вне сферы Хилла), скорость `1.0…8.0 км/с`.
- Перевод скорости: `v_AU/с = v_км/с / ScaleModelV2.AuKm * ScaleModelV2.SecondsPerGameSecond` (физическая эквивалентность,
  согласована с остальной физикой мира). Опорные значения вынесены в публичные константы `PlanemoGenerator`.
- Свободный дрейф: `PositionAt(t) = PositionAu + VelocityAuPerSecond * t`, `VelocityAt(t) = VelocityAuPerSecond`;
  `DistanceTo` и `IsWithinScannerRadius` проверяют конечность времени и положительность радиуса сканера.
- `PlanemoInstance` хранит: `RadiusKm` (и `RadiusAu`), `SurfaceGravityG`, `SurfaceTemperatureKelvin` (`Celsius`),
  `RadiationMillisievertsPerHour`, `GeothermalFluxWattsPerSquareMeter`, `HasResidualHeat`, `HasGeothermalZones`
  (флаг `PlanemoHazard.Geothermal`), `Hazards`, `Atmosphere`, `Biome`, `IsLandable`, `Outcome`.

### 3.4. 50/50 — находка или пустышка

Итог определяется независимым хешем `PurposePlanemoLootRoll`:
`Outcome = BasisPoints(lootRoll) < PayloadChanceBasisPoints (5000) ? Payload : Empty`.
Выбор записи — взвешенный по `PurposePlanemoLootPick` с фильтром `MinRarity <= редкость архетипа`.

Таблица находок (`PlanemoCatalog.PayloadRewards`, 7 записей):

| Id | Вид | Вес | Кол-во | Предмет | Мин. редкость |
|---|---|---|---|---|---|
| `rich_ore_veins` | Minerals | 30 | 40–130 | `ItemDefs.RareEarthMetalsId` | Common |
| `frozen_gas_pockets` | Minerals | 22 | 60–190 | `ItemDefs.MethaneId` | Common |
| `architect_cache` | Artifacts | 6 | 1–4 | — | Rare |
| `derelict_salvage` | Salvage | 20 | 30–95 | `ItemDefs.IronOreId` | Common |
| `science_bonus` | ScienceData | 18 | 1–3 | — | Common |
| `fuel_depot` | FuelDepot | 10 | 110–420 | `ItemDefs.MethaneId` | Common |
| `contract_lead` | ContractLead | 8 | 1 | — | Rare |

Таблица пустышек (`PlanemoCatalog.EmptyRewards`, 4 записи): `sterile_husk` (вес 40, без последствий),
`unstable_crust_trap` (24, добавляет `UnstableCrust | CrateredSurface`), `radiation_belt` (20, добавляет `Radiation`),
`dead_beacon` (16, добавляет `DebrisField`). Итоговые опасности экземпляра = `Hazards(архетип) | AddedHazards(запись)`.
У пустышки `RewardKind = None`, `RewardQuantity = 0`, `RewardItemId = 0`.

---

## 4. Структуры и руины

### 4.1. Каталог (12 типов)

| Id | Вид | Биомы | Состояния | Опасности | Лут | Размер (радиус/высота), м | Исследование | Вес |
|---|---|---|---|---|---|---|---|---|
| `abandoned_building` | AbandonedBuilding | Rocky, Desert, Ice, Toxic, Radioactive, Oceanic, Jungle | Intact, Damaged, Ruined, Collapsed | Collapse | Scrap | 12–55 / 4–18 | 10–35 | 28 |
| `frozen_ruin` | FrozenRuin | Ice | Intact, Damaged, Ruined, Buried | ExtremeCold, Collapse | ScienceData | 30–140 / 6–40 | 25–70 | 18 |
| `burnt_ruin` | BurntRuin | Volcanic | Ruined, Collapsed, Buried | ExtremeHeat, Collapse | Scrap | 25–110 / 5–30 | 15–50 | 16 |
| `overgrown_ruin` | OvergrownRuin | Oceanic, Jungle | Damaged, Ruined, Buried, Intact | ToxicSpores, Predators | Artifacts | 30–130 / 8–45 | 20–65 | 16 |
| `mine_shaft` | Mine | Rocky, Desert, Volcanic, Radioactive, Ice | Damaged, Ruined, Collapsed | Collapse, UnstableGround | Minerals | 12–60 / 3–12 | 5–30 | 22 |
| `impact_crater` | Crater | все сажаемые | Intact, Damaged, Buried | UnstableGround | Minerals | 40–220 / 2–25 | 10–45 | 18 |
| `wreck_field` | Wreckage | все сажаемые | Damaged, Ruined, Buried | UnstableGround, AutomatedDefense | Scrap | 20–120 / 3–16 | 15–45 | 18 |
| `ancient_beacon` | Beacon | Rocky, Desert, Ice, Exotic | Intact, Damaged, Buried | Radiation | ScienceData | 4–18 / 8–35 | 30–80 | 9 |
| `temple_ruin` | Temple | Desert, Jungle, Oceanic, Exotic, Rocky | Intact, Damaged, Ruined, Buried | Predators, Collapse | Artifacts | 35–150 / 10–55 | 30–85 | 10 |
| `research_laboratory` | Laboratory | Ice, Rocky, Toxic, Exotic, Radioactive | Intact, Damaged, Ruined | Radiation, ToxicSpores | ScienceData | 18–70 / 5–20 | 35–90 | 9 |
| `military_outpost` | Outpost | Rocky, Desert, Ice, Toxic, Radioactive, Volcanic | Intact, Damaged, Ruined | AutomatedDefense, Collapse | Supplies | 25–95 / 6–24 | 15–55 | 11 |
| `sealed_vault` | Vault | Rocky, Exotic, Radioactive, Ice | Intact, Buried, Collapsed | AutomatedDefense, Radiation, Collapse | Artifacts | 20–85 / 6–28 | 40–95 | 6 |

### 4.2. Генерация

- `GenerateForPlanet(worldSeed, galaxyIndex, systemIndex, bodyIndex, config?)` — читает `PlanetData` через
  `GalaxyGenerator`/`StarSystemGenerator`/`PlanetGenerator` (только чтение) и делегирует в `GenerateForBody(...)`.
- `GenerateForBody(worldSeed, galaxyIndex, systemIndex, bodyIndex, biome, config?)` — низкоуровневый вход;
  для `PlanetType.GasGiant` (и любого несажаемого биома по `EnvironmentTable.IsLandable`) возвращает пустой список.
- Шанс слота: как у планемо (`6000` б.п. по умолчанию, `MaxStructuresPerBody = 4`; при 100 % слоты заполняются полностью).
- Тип выбирается взвешенно по `Weight` среди совместимых с биомом; повтор типа на одном теле исключён.
- Координаты: `latKey = NextInt(-180, 181)`, `lonKey = NextInt(-360, 361)`, `lat = latKey * 0.5°`, `lon = lonKey * 0.5°`,
  `Direction = DirectionFrom(lat, lon)` (единичный вектор от центра планеты).
- Высота рельефа не хранится: `SurfaceElevationKm(planet)` = `PlanetTerrain.ElevationKm(planet, Direction)`,
  `SurfacePositionAu(planet, bodyRadiusAu)` = `Direction * PlanetTerrain.SurfaceRadiusAu(bodyRadiusAu, planet, Direction)`.
  Так структура совместима и с `PlanetTerrain`, и с посадочной сеткой `LandingSiteGenerator`/`SurfaceLayout`.
- Лут: `Scrap` → `IronOreId` 8–40; `Minerals` → `BiomeResourceTable.RollNode(biome, seed, slot)` × множитель 2–5
  (фолбэк `IronOreId` 5–15); `ScienceData` → без предмета, 1–3; `Artifacts` → без предмета, 1–2;
  `Supplies` → вода/пайки/кислородный картридж 4–20. `LootText` формируется по шаблону каталога.
- `StructureInstance` хранит `Name`, `Description`, `Story`, `Condition`, `Hazards`, `LootKind/ItemId/Quantity/Text`,
  `ResearchValue` (0–100), `RadiusMeters`, `HeightMeters`, `SiteIndex`, а также рантайм-флаги `Discovered`/`Looted` (`WithState`).

---

## 5. Поселения и реакции местных

### 5.1. Типы поселений (8)

| Id | Вид | Условия | Тех. уровни | Население | Экономика (по культуре) | Вес |
|---|---|---|---|---|---|---|
| `tribal_camp` | Tribal | Oceanic/Jungle/Desert/Rocky + жизнь | Stone–Bronze | 80–20 000 | Agricultural | 22 |
| `modern_city` | ModernCity | те же + жизнь | Industrial–Information | 250 000–32 000 000 | Industrial/Religious/Agricultural/Technocratic | 18 |
| `spacer_megacity` | SpacerMegacity | любая сажаемая | Interplanetary–Stellar | 60 000 000–45 000 000 000 | Industrial/Military/Technocratic | 11 |
| `dome_habitat` | DomeHabitat | Ice/Toxic/Radioactive/Volcanic/Desert/Rocky | Information–Interplanetary | 4 000–6 000 000 | Industrial/Agricultural/Technocratic | 15 |
| `floating_city` | FloatingCity | только газовый гигант | Stellar–Architect | 1 000 000–800 000 000 | Military/Religious/Industrial/Technocratic | 5 |
| `orbital_colony` | OrbitalColony | любое тело (орбита) | Interplanetary–Architect | 12 000–2 500 000 000 | Industrial/Military/Technocratic | 12 |
| `asteroid_colony` | AsteroidColony | нужен пояс астероидов | Information–Interplanetary | 400–25 000 000 | Pirate (Nomadic) / Industrial | 9 |
| `ruined_settlement` | RuinedSettlement | любая сажаемая | Industrial–Stellar | 0 | Military/Industrial/Religious/Pirate/Technocratic | 8 |

Культуры: `Clan`, `Guild`, `Theocracy`, `Corporate`, `Collective`, `Caste`, `Nomadic` (набор ограничен типом).
Технологические уровни: `Stone → Bronze → Industrial → Information → Interplanetary → Stellar → Architect`.

### 5.2. Генерация

- `GenerateForPlanet(...)` читает `PlanetData` (`Type`, `HasLife`) и `StarSystemData.HasAsteroidBelt`, затем вызывает
  `GenerateForBody(worldSeed, galaxyIndex, systemIndex, bodyIndex, biome, hasLife, hasAsteroidBelt, config?)`.
- Совместимость (`IsCompatible`): газовый гигант — только `FloatingCity` и орбитальные; астероидные — только при поясе;
  орбитальные — для любого тела; наземные — только для сажаемых биомов из списка типа и с учётом `RequiresLife`.
- Шанс слота: `3000` б.п. по умолчанию, `MaxSettlementsPerBody = 2`, при 100 % — полное заполнение слотов.
- Полосы населения по уровню (`PopulationBand`): Stone 50–50 000; Bronze 1 000–200 000; Industrial 20 000–10 000 000;
  Information 100 000–500 000 000; Interplanetary 5 000 000–5 000 000 000; Stellar 100 000 000–100 000 000 000;
  Architect 500 000 000–2 000 000 000 000. Население = детерминированное значение из пересечения полосы и диапазона типа.
- Название: шаблон типа + обозначение «буква-номер» (`АБВ…-123`). Язык: 2–3 слога «согласная+гласная» + окончание,
  приветствие и приблизительный перевод. Соцсеть: основа + суффикс по шаблону (`Нить-нет`, `«Рой-лайн»`, `Сотывеб`…)
  и назначение из списка («доска сплетен», «лента новостей»…). Всё — детерминированные комбинации словарей каталога.
- Координаты: наземные и летающие — сетка 0.5° и единичный `Direction` (у летающих — проекция на облачный слой);
  орбитальные/астероидные — `IsOrbital = true`, `OrbitRadiusKm = 4000…85000`, `Direction = Zero`, `LatitudeDeg = LongitudeDeg = 0`.

### 5.3. Реакции местных (8 типов)

| Реакция | Отношение | Δ репутации | Реплик в каталоге | Когда выбирается |
|---|---|---|---|---|
| `Primitives` («что вы за демоны?!») | Fearful | −10 | 3 | тех. уровень ≤ Bronze (только племена) |
| `AwedNatives` («инопланетяне! сфоткать в {соцсеть}») | Curious | +5 | 4 | тех. уровень ≥ Information |
| `MilitaryAlarm` («нас атакуют — в бой!») | Hostile | −35 | 3 | экономика Military или культура Caste |
| `Traders` | Friendly | +10 | 3 | экономика Industrial/Agricultural/Technocratic |
| `Scientists` | Curious | +15 | 3 | тех. уровень ≥ Information и культура Guild/Corporate/Collective |
| `Pilgrims` | Wary | 0 | 3 | культура Theocracy |
| `Smugglers` | Wary | −5 | 3 | экономика Pirate или культура Nomadic |
| `Bureaucrats` | Wary | −5 | 3 | прочие развитые (экономика ≠ Pirate) |

Каталог хранит 3–4 варианта реплик на тип (роль говорящего, тон `DialogueTone`, текст с плейсхолдерами
`{0}` — соцсеть, `{1}` — имя поселения). Экземпляр получает 2–4 реплики: `count = min(доступно, 2 + hash%3)`,
циклическая выборка с позиции `hash%доступно` по хешу `PurposeSettlementReaction`; плейсхолдеры подставляются
через `string.Format(InvariantCulture, ...)`. Пустых плейсхолдеров в готовых репликах не остаётся.

---

## 6. JSON-состояние (`PlanetsExtraSaveState`)

- `Capture(planemos?, structures?, settlements?)` → `ToJson()` (camelCase, `SchemaVersion = 1`, массивы
  `planemos`/`structures`/`settlements` всегда присутствуют) → `FromJson(json)` / `TryFromJson(json, out state)`.
- `ToPlanemos()` → `PlanemoSnapshot[]` (включая `Discovered`, `Claimed`, `FirstSeenGameSecond`);
  `ToStructures()` → `StructureInstance[]`; `ToSettlements()` → `SettlementInstance[]` (включая реплики, `Visited`,
  `ReputationPermille`).
- **Структурные повреждения → `InvalidDataException`**: несовместимая версия схемы, отсутствие массивов,
  `null`-элементы, дубли id планемо / дубли слотов `(galaxy, system, body, siteIndex)` структур и поселений,
  неизвестный `typeId`/`rewardId`, несовпадение `kind` каталогу, битый или числовой enum в строковом поле,
  недопустимые биты опасностей, `NaN`/`Infinity` в числах, нулевой вектор направления у наземного объекта,
  `null` вместо списка реплик, > 16 реплик, пустой/невалидный JSON.
- **Числовые клампы при чтении**: население → `0…2 000 000 000 000`; репутация и подсказка репутации → `−1000…+1000`;
  широта → `−90…90`; долгота → `−180…180`; `ResearchValue` → `0…100`; количество лута → `0…1 000 000`;
  `SiteIndex` → `≥ 0`; радиус структуры → `0.1…1 000 000 м`; высота → `0…1 000 000 м`; радиус планеты → `1…1 000 000 км`;
  температура/радиация/геотермальный поток → `0…1 000 000`; `OrbitRadiusKm` → `0…10 000 000`; `RewardItemId`/`LootItemId`,
  отсутствующие в `ItemDefs`, нормализуются в `0`; единичные направления не пересчитываются (побитовый round-trip),
  неединичные — нормализуются.
- `PlanetsExtraConfig.Clamped()` прижимает шансы к `0…10000`, лимиты — к `0…32`; метод идемпотентен.

---

## 7. API для будущей интеграции (кратко)

```csharp
using DarkSpace.Core.PlanetsExtra;

// Планемо системы (окраина + дрейф)
IReadOnlyList<PlanemoInstance> planemos =
    PlanemoGenerator.GenerateSystem(worldSeed, galaxyIndex: 0, systemIndex: 12);
IReadOnlyList<PlanemoInstance> outskirts = PlanemoGenerator.GenerateOutskirts(worldSeed, 0, 12);
IReadOnlyList<PlanemoInstance> drift = PlanemoGenerator.GenerateInterstellar(worldSeed, 0, 12);

PlanemoInstance p = planemos[0];
Vector3D pos = p.PositionAt(timeSeconds);
bool inScan = p.IsWithinScannerRadius(shipPosition, timeSeconds, scannerRadiusAu);
PlanemoSnapshot snapshot = p.ToSnapshot(discovered: false);

// Структуры планеты и совместимость с рельефом
IReadOnlyList<StructureInstance> ruins =
    StructureGenerator.GenerateForPlanet(worldSeed, galaxyIndex: 0, systemIndex: 12, bodyIndex: 2);
Vector3D ruinPos = ruins[0].SurfacePositionAu(planetData, ScaleModelV2.PlanetRadiusAu(planetData.Type));

// Поселения и реакции
IReadOnlyList<SettlementInstance> cities =
    SettlementGenerator.GenerateForPlanet(worldSeed, galaxyIndex: 0, systemIndex: 12, bodyIndex: 2);
SettlementInstance city = cities[0];
string net = city.SocialNetworkName;             // локальный аналог Reddit
var lines = city.ReactionLines;                  // 2–4 реплики: роль, тон, текст

// Сейв/сеть
string json = PlanetsExtraSaveState.Capture(
    planemos.Select(x => x.ToSnapshot()),
    ruins,
    cities).ToJson();
PlanetsExtraSaveState restored = PlanetsExtraSaveState.FromJson(json);
```

Конфигурация: `new PlanetsExtraConfig { ... }.Validate()` / `.Clamped()`; по умолчанию `PlanetsExtraConfig.Default`.

---

## 8. Что НЕ входит в Phase 0

- 3D-визуал (меши, шейдеры, облака, атмосфера, иконки, билборды) и любые материалы/сцены Godot.
- UI (маркеры на карте, выбор, панели, журнал, диалоговое окно, экраны поселений).
- Посадка/полёт/интеграция с `SurfaceLayout`/`LandingProfile` (модуль даёт только совместимые координаты и сиды).
- Интеграция в `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden-снимки, сейв `SaveGame`, сеть,
  A-Life и генерацию существующих миров.
- Динамика (движение планемо в тике, гравитация звезды, взаимодействие с орбитами), реальные NPC/диалоги,
  торговля/репутация/розыск, контракты и сюжет.
- Изменение существующих файлов проекта (модуль автономен).

---

## 9. План интеграции в единый мир (следующие фазы)

1. **Снимок и golden:** добавить в `SimulationSnapshot`/`SnapshotDigest` производный раздел (или отдельный снимок
   модуля), не меняя существующих golden-полей; `PlanetsExtraSeeds.Root` уже отделён от legacy-сидов.
2. **Мир/тик:** регистрировать планемо в системе при `SetCurrentSystem` (или по мере приближения), обновлять
   `PositionAt(simTime)`; структуры и поселения — лениво по `(bodyIndex)` при подходе к планете; всё stateless.
3. **Скан/открытия:** связать `PlanemoSnapshot.WithDiscovered`/`WithClaimed`, флаги `StructureInstance.WithState`,
   `SettlementInstance.WithState/WithReputation` с существующими журналами открытий и событиями (`CuriosityDiscoveryLog`,
   уведомления), сохранять через `PlanetsExtraSaveState` в сейв v2+.
4. **Посадка и поверхность:** структуры уже на сетке `LandingSiteGenerator` — сопоставлять по `(lat, lon)` с
   посадочной площадкой и превращать в `SurfacePointOfInterest`/`SurfaceLayout` при попадании в радиус участка;
   для планемо использовать `Biome`, `Atmosphere`, `Hazards`, `RadiationMillisievertsPerHour`,
   `GeothermalFluxWattsPerSquareMeter` в модели опасностей посадки.
5. **Поселения:** использовать `SettlementInstance.ReactionKind/ReactionLines` для первого контакта, а
   `ReputationDeltaHint` — для стартовой репутации; `SocialNetworkName/Purpose` — в новостях/слухах и UI;
   `Economy`, `TechLevel`, `Population` — для рынка/контрактов; летающие города — для газовых гигантов,
   орбитальные/астероидные колонии — для орбитального хаба.
6. **3D/UI:** модели/билборды по `StructureKind`, `PlanemoAtmosphereKind`, `PlanetType`; маркеры и фильтры по
   `PlanemoAnchor`, `Rarity`, `Outcome`, `Kind`.
7. **Сеть:** `PlanetsExtraSaveState` и производные id уже детерминированы — достаточно синхронизировать рантайм-флаги
   и (при необходимости) выбранный `PlanetsExtraConfig`.

---

## 10. Проверка

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений / 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj` — **2381/2381** (из них **65** новых тестов модуля:
  `PlanetsExtraPlanemoTests` — 20, `PlanetsExtraStructureTests` — 16, `PlanetsExtraSettlementTests` — 18,
  `PlanetsExtraSaveTests` — 11).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **33/33**.
- Покрыто: детерминизм (повтор, чувствительность к сиду/системе/телу), редкость по умолчанию и лимиты/достижимость
  при форсированных настройках, статистика 50/50 (44–56 % на ≥ 600 объектах) и переопределения `PayloadChanceBasisPoints`,
  диапазоны физических величин, линейный дрейф и проверка сканера, биомные руины (`frozen_ruin` на Ice, `burnt_ruin` на
  Volcanic, `overgrown_ruin` на Oceanic/Jungle), совместимость с `PlanetTerrain`/`BiomeResourceTable`/`ItemDefs`,
  типы поселений по условиям (племена только на живых умеренных мирах, купола в экстремальных, летающие города на
  газовых гигантах, орбитальные/астероидные колонии, руины), все 8 реакций и их реплики/тона/репутация, JSON round-trip
  всех состояний и каждой записи каталогов, клампы, битые данные и запрещённые API.
- Тесты детерминизма проверяют повторяемость на одном хосте; кросс-платформенная воспроизводимость не проверялась
  (тригонометрия используется только для координат на поверхности, в соответствии с `LandingSiteGenerator`).

## 11. Риски и ограничения

- **Объём каталогов:** 9 архетипов планемо, 12 структур, 8 типов поселений и 8 реакций — стартовый набор Phase 0;
  расширение каталогов требует поднять `ContentVersion` (сиды изменятся) и обновить тесты достижимости.
- **Тригонометрия координат:** `StructureGenerator.DirectionFrom` и `SettlementGenerator` используют `Math.Sin/Cos`
  (как существующий `LandingSiteGenerator`); побитовая кросс-платформенная стабильность не гарантируется, в отличие от
  направлений планемо (отбор в кубе без тригонометрии).
- **Астероидные колонии:** привязаны к `hasAsteroidBelt` системы и ключу `bodyIndex`; интеграции следует генерировать
  их один раз на систему (например, `bodyIndex = 0`), иначе колонии продублируются по разным телам.
- **Физика дрейфа:** линейная (`P₀ + V₀·t`) без гравитации звезды — для окраины это приближение; при интеграции в
  орбитальную модель потребуется либо кеплерово/ньютоново движение, либо явное разделение «далёкий дрейф»/«связанная орбита».
- **`DateTime`/`Guid`/`System.Random`/`GetHashCode`** в модуле отсутствуют (тест `CorePlanetsExtraSources_…`).
