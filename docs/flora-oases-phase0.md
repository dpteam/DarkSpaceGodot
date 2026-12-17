# Dark Space — флора, гиперземли и оазисы: Phase 0 ядра

**Дата:** 2026-12-17
**Статус:** Phase 0 реализована автономно в `src/Core/Biosphere/**` (namespace `DarkSpace.Core.Biosphere`).
Существующие файлы (включая `WorldSimulation`, снимок мира, `SnapshotDigest`, golden-снимки, сеть, UI,
сейв мира, `SurfaceLayoutGenerator`, `SurfaceWorldView`) **не изменялись**. В мир/рендер/сеть модуль
**не интегрирован** — это чистые детерминированные данные и генераторы для следующих фаз.
**Основание:** `ROADMAP.md` («Мелкие взаимодействия, дары, флора и оазисы»: «Леса и буйная флора»,
«Гиперземли и гигантская флора/фауна», «Оазисы на дюнных планетах»), `AGENT.md` (§4.1 physics-first,
детерминизм), `docs/atmosphere-composition-phase0.md`, `docs/landing-surface-phase1.md`,
`docs/settlements-surface.md`, `docs/planets-extra-phase0.md`.
**Область изменений:** только новые файлы `src/Core/Biosphere/*.cs`, новые тесты
`tests/UnitTests/Biosphere*Tests.cs` + `BiosphereTestKit.cs` и этот документ.

---

## 1. Назначение и границы

Phase 0 даёт три связанных автономных ядра:

1. **Леса и флора** (`FloraCatalog`, `FloraGenerator`, `TreeInstance`, `FloraRegion`,
   `FloraStreamingPlanner`): генерация растительности от `(worldSeed, planetSeed, planetType, biome,
   atmosphere)` — плотность лесов по биомам и атмосфере, виды (хвойные/широколиственные/пальмы/гигантские
   папоротники/грибные/цветущие + кустарники/травы), высота/кронa/стволы, подлесок, рощи/поляны/тропы/
   опушки/островки/коридоры, сезонная палитра, бюджеты стриминга и LOD (LowSpec/High), коллизии/сбор/
   укрытие/тень/звук/запах как данные.
2. **Гиперземли** (`HyperEarthClassifier`, `HyperTreeCatalog`, `HyperTreeGenerator`,
   `GiantFaunaCatalog`, `GiantFaunaGenerator`, `HyperEarthBudgetCatalog`): детекция класса
   «суперземля/гиперземля» по радиусу, массе и гравитации (`PlanetData`, `GalacticWonders.PlanetClass`,
   `ScaleModelV2`, явные физические параметры), гипердеревья (высота, ярусы, платформы, пещеры в стволе,
   уникальные ресурсы, симбиоз) и гигантская фауна в духе динозавров (травоядные/хищники/падальщики,
   стада, миграции, размеры, агрессия/опасность, добыча, влияние на биомы и поселения) с отдельными
   правилами/рисками/бюджетами.
3. **Оазисы на дюнных планетах** (`OasisGenerator`, `OasisSite`, `OasisPlan`, `OasisConfig`):
   вероятность и размещение от температуры/давления/атмосферы/радиации, **рукотворные купольные**
   оазисы (основной тип: вода, сады, торговля, контракты, посадка, притяжение фракций/караванов) и
   **редкие природные** (источник/водоём/пальмы/тень/травы, зависят от влажности/воды/атмосферы),
   данные для карты/сканера/посадки, ресурсы/события/контракты.
4. **Сохранение** (`BiosphereState`, `BiosphereSaveState.cs`): JSON-схема 1 (camelCase, инвариантная
   культура, числовые enum, `[JsonRequired]`), строгая валидация битых данных (`BiosphereException`,
   `BiosphereErrorCode`), мягкие идемпотентные клампы, round-trip.

**Намеренно НЕ входит в Phase 0 (следующие фазы):**

- 3D-модели, меши, шейдеры, текстуры, частицы, звуковые ассеты и синтез звука — только данные
  (высота, радиус кроны/ствола, коллизия, тень, укрытие, `SoundId`, `ScentId`, `Variant01`).
- Интеграция в `SurfaceWorldView`, `SurfaceLayout`/`SurfaceLayoutGenerator`,
  `SurfaceSettlementPlanner`, `SurfacePresence`, `WorldSimulation`, `SimulationSnapshot`,
  `SnapshotDigest`, golden-сценарии, сеть, UI/карту, сейв мира и `WorldQualitySettings`.
- Реальный рельеф: регион флоры плоский (`GroundHeightMeters = 0`), привязка к `SurfaceLayout.HeightAt`
  и чанкам — следующая фаза.
- Полноценный AI гигантской фауны (поведение в реальном времени, охота, урон поселениям) — пока
  детерминированные данные о стадах, маршрутах миграции, угрозах и добыче.
- Терраформирование, сезонная симуляция во времени, рост деревьев, реальный сбор в инвентарь,
  укрытие/тень в геймплее (только значения 0..1 и флаги).
- Сканер/карта/интерфейс посадки для оазисов: данные уже содержат координаты, широту/долготу,
  радиус посадки, сигнал сканера, но UI/карта не менялись.

---

## 2. Файлы и API

| Файл | Основные публичные типы/методы |
|---|---|
| `BiosphereEnums.cs` | `FloraKind`, `FloraForm`, `FloraPatchKind`, `FloraSeason`, `FloraQualityTier`, `FloraLodLevel`, `PlanetMassClass`, `HyperEarthRiskLevel`, `HyperTreeTierKind`, `HyperTreeCavityKind`, `GiantFaunaRole`, `HerdBehavior`, `MigrationPattern`, `OasisKind`, `OasisWaterSource`, `OasisFeature`, `OasisEventKind` |
| `BiosphereSeeds.cs` | `BiosphereDomain`, `BiosphereSeeds` (`Root`, `PackPlanet`, `For`, `Mix`, `BasisPoints`, `ContentVersion/RulesetVersion`, `Purpose*`) |
| `FloraModels.cs` | `FloraSpeciesDefinition`, `FloraClimate`, `TreeInstance`, `FloraPoint`, `FloraPatch`, `FloraTrail`, `FloraSeasonPalette.Resolve`, `FloraRegion` (`TreeCount`, `UnderstoryCount`, `GroveCount`, `ClearingCount`, `EdgeCount`, `SpeciesCount`, `MaxHeightMeters`, `CountByKind`, `TreesWithin`), `FloraGenerationOptions.Clamped`, `FloraStreamingBudget`, `FloraStreamEntry`, `FloraStreamingFrame` |
| `FloraCatalog.cs` | `FloraCatalog` (`All`, `Count`, `Find`, `Get`, `ForKind`, `Candidates`, `PickSpecies`, `Suitability`) — 17 видов |
| `FloraStreaming.cs` | `FloraBudgetCatalog` (`Get`, `GetForDevice`, `All`), `FloraStreamingPlanner` (`Plan`, `LodFor`) |
| `FloraGenerator.cs` | `FloraGenerator` (`EvaluateClimate`, `Generate`, `BiomeBaseDensity`, `DensityClassFor`, `SeasonFor`, `SeedSalt`) |
| `HyperEarthModels.cs` | `PlanetMassProfile`, `HyperEarthRules`, `HyperTreeSpeciesDefinition`, `HyperTreeTier`, `HyperTreeCavity`, `HyperTreeSymbiosis`, `HyperTreeInstance`, `HyperTreeGrove`, `HyperEarthBudget`, `GiantFaunaDefinition`, `GiantFaunaImpact`, `GiantFaunaWaypoint`, `GiantFaunaInstance`, `GiantFaunaPopulation`, `HyperEarthEcosystem` |
| `HyperEarthClassifier.cs` | `HyperEarthClassifier` (`Classify(PlanetData)`, `Classify(PlanetClass)`, `Classify(PlanetType, gravityG)`, `ClassifyPhysical(radiusKm, gravityG, biome)`, `RulesFor`), `HyperEarthBudgetCatalog` (`Get`, `GetForDevice`, `All`) |
| `HyperTreeCatalog.cs` | `HyperTreeCatalog` (`All`, `Count`, `Find`, `Get`, `ForBiome`) — 5 видов |
| `HyperTreeGenerator.cs` | `HyperTreeGenerator.Generate(worldSeed, planetSeed, profile, maxTrees = 6)` |
| `GiantFaunaCatalog.cs` | `GiantFaunaCatalog` (`All`, `Count`, `Find`, `Get`, `ForRoleAndBiome`, `ForBiome`) — 9 видов |
| `GiantFaunaGenerator.cs` | `GiantFaunaGenerator.Generate(worldSeed, planetSeed, profile, maxHerds = 4)` |
| `OasisModels.cs` | `OasisConfig` (`Default`, `Clamped`), `OasisClimateEvaluation`, `OasisSite` (`IsDomed`, `HasFeature`), `OasisPlan` (`DomedCount`, `NaturalCount`, `PrimaryKind`, `DomedShare01`) |
| `OasisGenerator.cs` | `OasisGenerator` (`IsDuneWorld`, `Evaluate`, `Generate`, `PlacementHalfExtentMeters`, `MinSiteSpacingMeters`) |
| `BiosphereGenerator.cs` | `BiospherePlanet`, `BiosphereGenerator` (`Generate`, `GenerateForPlanet`) |
| `BiosphereException.cs` | `BiosphereErrorCode`, `BiosphereException` (`Code`, `Field`) |
| `BiosphereSaveState.cs` | `FloraPatchSave`, `OasisSiteSave`, `HyperTreeSave`, `HyperFaunaSave`, `BiosphereState` (`CurrentSchemaVersion = 1`, `FromPlanet`, `Clamped`, `ToJson`, `FromJson`, `TryFromJson`) |

Все публичные члены имеют русскую XML-документацию; nullable включён; коллекции только для чтения/копируются;
модуль не использует `System.Random`, `DateTime*`, `Guid`, `GetHashCode`, Godot, `Console.WriteLine`,
блокирующие вызовы и не содержит приватных тем (проверяется тестами).

---

## 3. Сиды и детерминизм

`BiosphereSeeds.Root(worldSeed) = SeedHelper.Combine(worldSeed, FNV("biosphere"), ContentVersion, RulesetVersion)`.
Тег `"biosphere"` не пересекается с legacy-генераторами, поэтому существующие миры/golden не сдвигаются.

- `PackPlanet(planetSeed, planetType) = SeedHelper.Combine(planetSeed, (ulong)planetType)`.
- `For(root, domain, key, purpose, index)` — четырёхшаговое SplitMix64-перемешивание (аналог `PlanetsExtraSeeds`).
- Домены: `Flora = 1`, `HyperTree = 2`, `GiantFauna = 3`, `Oasis = 4`, `State = 5`.
- Назначения (`Purpose*`): флора — климат/патчи/деревья/сезон (1–4); гипердеревья — размещение/экземпляр/выбор
  вида (5–7); фауна — размещение/выбор/экземпляр (8–10); оазисы — броски/размещение/параметры (11–13).
- Для экземпляров используется `DeterministicRandom` (SplitMix64) от производного сида. Все расчёты —
  чистая арифметика; форматирование чисел/строк — `CultureInfo.InvariantCulture`.
- Изменение каталогов/формул требует поднять `ContentVersion` или `RulesetVersion`.

---

## 4. Флора и леса

### 4.1. Климат и плотность

`FloraGenerator.EvaluateClimate(...)` (при `atmosphere == null` вызывает `AtmosphereGenerator.Generate`)
выводит `FloraClimate`:

- `humidity = clamp(HumidityBase(planetType) + 0.22·clamp(H2O/0.03, 0, 1) + поправка_биома, 0, 1)`,
  где `HumidityBase`: Jungle 0.52, Oceanic 0.46, Exotic 0.30, Rocky 0.22, Toxic 0.18, Ice 0.14,
  Radioactive 0.10, Desert 0.06, Volcanic 0.05; поправка биома: Ocean/Jungle +0.12, Desert/Ice −0.06.
- `tempSuit = SmoothStep(−35, 0, T°C) · (1 − SmoothStep(42, 60, T°C))` — оптимум −0…42 °C, ноль ниже −35 °C
  и выше 60 °C.
- `pressureSuit = SmoothStep(4, 30, p) · (1 − SmoothStep(350, 900, p))`.
- `oxygenFactor = 0.35 + 0.65·clamp(O2/0.16, 0, 1)`.
- `co2Factor = clamp(0.85 + 0.27·clamp(log10(1 + CO2ppm/50)/4, 0, 1), 0.85, 1.15)`.
- `photoFactor = 0.4 + 0.6·PhotosynthesisScore01`; `toxicityPenalty = 1 − clamp(max(Toxicity, Corrosivity)·1.05, 0, 1)`.
- `atmosphereSuit = pressureSuit · oxygenFactor · co2Factor · photoFactor · toxicityPenalty`.
- `density = clamp(BaseBiome(planetType) · tempSuit · (0.35 + 0.65·humidity) · atmosphereSuit, 0, 1)`;
  для безвоздушных, без твёрдой поверхности и газовых гигантов — 0.

`BaseBiome`: Jungle 1.00, Oceanic 0.82, Exotic 0.22, Rocky 0.20, Toxic 0.10, Desert 0.09, Radioactive 0.06,
Ice 0.05, Volcanic 0.03, GasGiant 0.00. Классы плотности: `barren < 0.02`, `sparse < 0.15`,
`woodland < 0.35`, `forest < 0.65`, иначе `dense-forest`.

Ориентиры (тесты): сгенерированные по умолчанию Jungle/Oceanic дают `density ≈ 0.5–0.8` и десятки–сотни
деревьев; пустыня/лёд с тонкой холодной атмосферой — 0; при одной и той же землеподобной атмосфере
Jungle/Oceanic на порядок плотнее Desert/Ice; влажность/CO₂/температура/токсичность влияют на плотность.

### 4.2. Каталог видов (`FloraCatalog`, 17 видов)

| Вид | Kind | Форма | T, °C | Влажн. | Высота, м | Крона, м | Тень/укрытие | Ресурс | Звук/запах |
|---|---|---|---|---:|---|---|---|---|---|
| `pine_ferrous` | Conifer | Tree | −28…24 | 0.20… | 9–26 | 3.8–8.5 | 0.70/0.45 | wood | forest-pines / resin |
| `fir_highland` | Conifer | Tree | −32…18 | 0.25… | 12–32 | 3.5–7.5 | 0.76/0.50 | wood | forest-pines / resin |
| `oak_broadleaf` | Broadleaf | Tree | −8…34 | 0.34… | 10–24 | 5.0–11.5 | 0.78/0.55 | wood | forest-leaves / wet-leaves |
| `birch_pale` | Broadleaf | Tree | −18…26 | 0.30… | 8–20 | 3.2–7.0 | 0.55/0.35 | wood | forest-leaves / wet-leaves |
| `palm_dune` | Palm | Tree | 12…48 | 0.35… | 7–18 | 3.5–8.0 | 0.62/0.38 | fruit | forest-palms / warm-sand |
| `palm_royal` | Palm | Tree | 16…44 | 0.50… | 9–22 | 4.0–9.0 | 0.68/0.42 | fruit | forest-palms / warm-sand |
| `fern_giant` | GiantFern | Tree | 10…38 | 0.55… | 6–16 | 3.5–8.5 | 0.66/0.60 | fiber | forest-jungle / moss |
| `fern_umbra` | GiantFern | Tree | 4…30 | 0.62… | 4.5–12 | 3.0–7.0 | 0.72/0.68 | fiber | forest-jungle / moss |
| `mushroom_spire` | Fungal | Tree | −2…30 | 0.50… | 5–14 | 2.8–6.5 | 0.50/0.58 | spores | forest-fungal / spores |
| `cap_lantern` | Fungal | Tree | 0…32 | 0.58… | 3.5–9 | 2.2–5.0 | 0.42/0.50 | spores | forest-fungal / spores |
| `blossom_crown` | Flowering | Tree | 2…36 | 0.30… | 6–16 | 3.5–8.0 | 0.56/0.40 | nectar | forest-bloom / bloom |
| `orchid_tree` | Flowering | Tree | 14…42 | 0.50… | 5–13 | 3.0–6.5 | 0.52/0.42 | nectar | forest-bloom / bloom |
| `berry_shrub` | Shrub | Shrub | −14…38 | 0.25… | 0.8–2.4 | 0.8–2.2 | 0.18/0.50 | berries | forest-understory / berries |
| `thorn_bush` | Shrub | Shrub | −10…44 | 0.12… | 0.7–2.0 | 0.7–1.9 | 0.14/0.42 | fiber | forest-understory / dry-herbs |
| `meadow_grass` | Grass | Grass | −18…46 | 0.15… | 0.3–0.9 | 0.25–0.6 | 0.04/0.18 | fiber (не собирается) | forest-meadow / cut-grass |
| `forest_sedge` | Grass | Grass | −6…34 | 0.38… | 0.35–1.1 | 0.25–0.65 | 0.06/0.24 | fiber (не собирается) | forest-meadow / cut-grass |
| `glow_mushroom` | Fungal | Fungus | 0…30 | 0.55… | 0.2–0.6 | 0.2–0.5 | 0.03/0.14 | spores | forest-fungal / spores |

Выбор вида — взвешенный по `Weight × Suitability(климат, опушечность)`; строгие кандидаты — по температуре
и минимальной влажности; при отсутствии строгих используется мягкий балл (генератор не падает). Опушечные
виды — Flowering/Broadleaf/GiantFern (деревья) и Shrub/Grass (подлесок).

### 4.3. Патчи, поляны, тропы, опушки, подлесок

`FloraGenerator.Generate(..., options)` (по умолчанию участок 192×192 м, `HalfExtentMeters = 96`):

- Тропы: 1–2 при `density ≥ 0.18` (2 при `> 0.55`), ширина 1.2–2.2 м, полилиния 3–5 сегментов;
  патч `Trail` (радиус ≥ 1 м, `Path`).
- Поляны: 1–3 при `density ≥ 0.15`, радиус 7–14 м, патч `Clearing` (без деревьев); вокруг каждой —
  `ForestEdge` (кольцо радиуса `r+4 м`) с опушечными деревьями и травами/цветами.
- Рощи/островки/коридоры: при `density < 0.12` — ровно один `Island`; иначе
  `groveCount = clamp(round(1 + density·6.5), 1, MaxGrovePatches(8))` (+1 с вероятностью 0.45 до лимита),
  первые три патча гарантированно `Grove`, `Corridor`, `Island`, далее взвешенно. Коридор — полилиния
  из 3 точек, длина ≥ 35 м, ширина 8–16 м.
- Плотность деревьев: `площадь · 0.036 · density · localFactor` (Island 1.25, Corridor 0.95),
  `max 48` на островок и `110` на патч, общий лимит `MaxTreesPerRegion = 480`.
- Деревья не ставятся на поляну (зазор 1 м) и на полотно тропы (полуширина + 1 м); 10 попыток на точку.
- Высота: `Lerp(вид.min, max) · climateScale(0.8..1.15) · gravityScale(0.85..1.15)`, у подлеска без
  масштаба; крона/ствол — из диапазона вида; `CollisionRadius = trunk + 0.35` (у травы 0, у подлеска —
  `max(0.12, trunkMax)`); `Shade01` зависит от вида, влажности и размера кроны; `Cover01` — от вида и
  опушечности; `HarvestYield` — из диапазона вида (кроме трав); `Variant01`, `Seed`, `SoundId`, `ScentId`.
- Подлесок: с вероятностью `0.55·(0.4 + density)` вокруг дерева 1–2 экземпляра в радиусе 0.8–(1.8+0.25·кроны),
  плюс травы на полянах и опушках; лимит `min(280, MaxTreesPerRegion)`; отключается
  `FloraGenerationOptions.IncludeUnderstory = false`.
- `FloraGenerationOptions.Clamped()`: `HalfExtentMeters ∈ [24, 512]`, `MaxTreesPerRegion ∈ [0, 2000]`,
  `MaxGrovePatches ∈ [0, 24]`, `DensityScale ∈ [0, 2]`.
- Сезон: `SeasonFor(planetSeed, phase)` — фаза + сдвиг от сида, 4 сезона; `FloraSeasonPalette.Resolve`
  даёт цвета крон/подлеска/акцента с детерминированным оттенком, `LeafDrop01`, `Bloom01`, `SnowCover01`,
  описание (весна — цветение, осень — листопад, зима — снег/иней).

### 4.4. Стриминг и LOD (`FloraStreamingPlanner`, `FloraBudgetCatalog`)

| Тир | Активных деревьев | Подлесок | Патчей | LOD High/Medium/Low | Отсечение | Доля подлеска | Тени | Стоимость/кадр |
|---|---:|---:|---:|---|---:|---:|---|---:|
| `LowSpec` | 72 | 40 | 4 | 18 / 45 / 85 м | 110 м | 0.25 | нет | 180 |
| `Medium` | 160 | 140 | 6 | 28 / 70 / 130 м | 170 м | 0.60 | да | 420 |
| `High` | 320 | 320 | 8 | 36 / 95 / 170 м | 220 м | 1.00 | да | 800 |

`FloraStreamingPlanner.Plan(region, viewerX, viewerZ, tier)` выбирает до `MaxActivePatches` ближайших
патчей с объектами (дистанция до AABB), сортирует экземпляры по дистанции, набирает деревья/подлесок
в пределах лимитов и суммарной стоимости (`CostPerTree/CostPerUnderstory`), назначает
`High/Medium/Low/Billboard` по порогам, тени — только `High/Medium` при `ShadowsEnabled`. План всегда
`WithinBudget = true`; `CulledCount = Trees.Count − Entries.Count`; `GetForDevice(lowSpec)` даёт
LowSpec/High. Пустой/разреженный регион и NaN-наблюдатель обрабатываются безопасно.

---

## 5. Гиперземли

### 5.1. Классификация (`HyperEarthClassifier`)

Масса оценивается как `M/M⊕ = (g/g⊕)·(R/R⊕)²`, `R⊕ = 6371 км`. Классы (`PlanetMassClass`):

- `GasGiant` — тип `GasGiant` или `R ≥ 50 000 км` (нет твёрдой поверхности);
- `IceGiant` — `R ≥ 16 000 км` (нет твёрдой поверхности);
- `SubTerrestrial` — `R < 4000 км`;
- `Terrestrial` — `4000 ≤ R < 6500 км`;
- `SuperEarth` — `6500 ≤ R < 16 000 км`, но `M < 1.8 M⊕` или `g < 1.5 g`;
- `HyperEarth` — `6500 ≤ R < 16 000 км` и `M ≥ 1.8 M⊕` и `g ≥ 1.5 g`.

Перегрузки: `Classify(PlanetData)` (радиус по типу из `ScaleModelV2.Planet`, гравитация `PlanetData.Gravity`
или базовая), `Classify(PlanetClass)` (категория GalacticWonders: биом → радиус/базовая гравитация),
`Classify(PlanetType, gravityG)`, `ClassifyPhysical(radiusKm, gravityG, biome)` (нефинитные/неположительные
значения заменяются базовыми; `GravityStress01 = clamp((g − 1)/2, 0, 1)`). Например, `PlanetData(Jungle, 1.9g)`
даёт `R = 7008 км, M ≈ 2.30 M⊕` → гиперземля; `PlanetData(Jungle, 1.0g)` → суперземля (не гипер);
`Oceanic` по умолчанию имеет `R = 6371 км < 6500` и остаётся земной (для явной гиперземли используйте
`ClassifyPhysical`/`PlanetData` с подходящим радиусом/типом).

`RulesFor(profile)`: для гиперземли `excess = clamp(g − 1, 0, 3)`,
`HyperTreeHeightMultiplier = clamp(1.15 + 0.3·excess, 1.15, 2.4)`,
`FaunaSizeMultiplier = clamp(1.15 + 0.45·excess, 1.15, 2.8)`,
`MaxTiers = g ≥ 2.4 ? 6 : g ≥ 1.9 ? 5 : 4`, `MaxCavitiesPerTree = 4/3/2`,
`FallRiskMultiplier = clamp(g, 1, 4)`, `StaminaDrainMultiplier = clamp(1 + 0.35·excess, 1,2.5)`,
риск `Extreme` при `g ≥ 2.5` или Volcanic/Toxic/Radioactive, `High` при `g ≥ 1.9`, иначе `Moderate`,
`SettlementPressure01 = clamp(0.35 + 0.25·excess + (Jungle/Oceanic ? 0.1 : 0), 0, 1)`. Для остальных —
`Applies = false`, множители 1, риск `None`.

### 5.2. Гипердеревья (`HyperTreeCatalog`, 5 видов; `HyperTreeGenerator`)

| Id | Биомы | Базовая высота, м | Ствол, м | Крона, м | Ярусы | Уникальные ресурсы |
|---|---|---|---:|---:|---|---|
| `colossus_crown` | Jungle, Oceanic | 70–140 | 5–10 | 20–36 | 4–5 | hyperwood, sky-resin, amber-heart |
| `tiered_titan` | Jungle, Oceanic, Exotic | 85–160 | 6–12 | 18–32 | 4–6 | hyperwood, titan-sap, crystal-pollen |
| `resin_bastion` | Desert, Rocky, Exotic | 55–110 | 5–9 | 14–26 | 3–5 | hyperwood, amber-resin, deep-roots |
| `frost_spire` | Ice, Rocky | 60–120 | 4–8 | 12–22 | 3–5 | frost-heartwood, clear-ice-sap, hyper-resin |
| `spore_umbrella` | Toxic, Exotic, Volcanic | 50–95 | 4–8 | 15–28 | 3–5 | glow-spores, hyper-chitin, fungal-resin |

Генератор для не-гиперземли возвращает пустую рощу. Для гиперземли: 3–5 деревьев (лимит `maxTrees` 1..12),
координаты ±140 м с зазором 34 м; виды — из `ForBiome` без повтора, пока есть альтернативы.
`height = Lerp(вид) · heightMultiplier`, `trunkDiameter = Lerp(вид) · clamp(√mult, 1, 1.6)`,
`crownRadius = Lerp(вид) · √mult`; `collisionRadius = trunk/2 + 0.6`, `rootSpread = collision·(2.1…2.8)`,
`shadowRadius = crown·(1.0…1.15)`.

- **Ярусы** (`HyperTreeTier`): первый — `RootButtress` (0…8 % высоты), последний — `UpperCanopy`;
  средние — `LowerCanopy / Platform / MidCanopy / HangingGarden`, при этом **гарантируется** хотя бы одна
  ходовая `Platform`; платформы имеют `PlatformRadiusMeters = crown·PlatformRadiusFactor·band`,
  `IsWalkablePlatform`, `MicroBiome`, `ResourceId`.
- **Пещеры** (`HyperTreeCavity`): 1…`MaxCavitiesPerTree`, типы `Hollow/Nest/Cistern/Grotto/Hive`,
  высота 18–80 % ствола, радиус от радиуса ствола, глубина 1.2–2.5 радиуса, `IsShelter` (гарантируется
  хотя бы одна), `HasWater` (цистерна/грот), `OccupantFaunaId` для гнёзд/ульев, `Hazard01`.
- **Симбиоз** (`HyperTreeSymbiosis`): 2–3 вида фауны-партнёра, эпифиты, гриб-партнёр, сервисы
  `Pollination/SeedDispersal/SoilEnrichment/ShelterForFauna` 0..1.
- **Уникальные ресурсы**: ресурсы вида + бонусный (`amber-heart`/`crystal-pollen`/`deep-nectar`/`titan-amber`).
- `CanSupportSettlement = height ≥ 100 м && platformCount ≥ 2`, `SettlementInfluenceRadiusMeters = crown·1.5`,
  `BiomeImpact01`, `SoundId`, `ScentId`, `EcosystemId = "hyper-grove-0"`.

### 5.3. Гигантская фауна (`GiantFaunaCatalog`, 9 видов; `GiantFaunaGenerator`)

| Id | Роль | Биомы | Длина, м | Масса, кг | Стадо | Поведение/миграция | Угроза поселениям | Добыча |
|---|---|---|---:|---:|---|---|---:|---|
| `titan_grazer` «Титанотрав» | Herbivore | Jungle/Oceanic/Rocky/Exotic | 14–28 | 9–32 т | 8–30 | MigratoryHerd / Seasonal | 0.30 | titan-meat |
| `armored_browser` «Панцирный листоед» | Herbivore | Jungle/Oceanic/Desert | 9–18 | 3.5–12 т | 4–12 | Herd / RoundTrip | 0.20 | armored-hide |
| `marsh_colossus` «Болотный колосс» | Herbivore | Oceanic/Jungle | 12–22 | 7–22 т | 1–4 | Family / Nomadic | 0.25 | marsh-meat |
| `dune_colossus` «Дюнный колосс» | Herbivore | Desert/Rocky/Exotic | 10–19 | 5–16 т | 3–8 | Herd / Nomadic | 0.35 | dune-hide |
| `frost_strider` «Морозный шагоход» | Herbivore | Ice/Rocky | 8–16 | 3–9 т | 6–20 | MigratoryHerd / Seasonal | 0.20 | frost-marrow |
| `ridge_stalker` «Гребнеспинный охотник» | Predator | 6 биомов | 8–15 | 2.2–6.5 т | 2–6 | Pack / Nomadic | 0.60 | predator-fang |
| `apex_tyrant` «Коронованный тиран» | Predator | Jungle/Oceanic/Rocky/Exotic | 11–20 | 6–15 т | 1–2 | Solitary / RoundTrip | 0.80 | tyrant-claw |
| `carrion_ripper` «Падальщик-разрушитель» | Scavenger | 5 биомов | 6–11 | 1.2–3.6 т | 2–5 | Pack / Nomadic | 0.40 | ripper-gland |
| `canopy_creeper` «Кроновый древолаз» | Predator | Jungle/Oceanic/Exotic | 5–9 | 0.7–2.2 т | 2–4 | Pack / Sedentary | 0.35 | creeper-silk |

Для гиперземли генерируется 2–4 стада (`maxHerds` 1..8): первое — травоядное, второе — хищник,
остальные — взвешенно из совместимых с биомом без повторов. Размеры: `length/height = Lerp(вид) · FaunaSizeMultiplier`
(ограничены 140/70 м), `mass = Lerp(вид) · multiplier^1.5` (≤ 500 т), агрессия/опасность масштабируются
гравитацией, размер стада и поведение согласованы (например, одиночное стадо из 1 особи становится
`Solitary`). Миграции — 3 путевые точки по кольцу 90–220 м, период 270/360 дней; оседлые виды без пути.
`GiantFaunaImpact`: выпас, вытаптывание, хищничество, распространение семян, угроза поселениям (все 0..1),
`BiomeModification01`, `AffectsSettlements` (порог 0.45), `AttractsHunters01`, текстовое резюме.
`GiantFaunaPopulation` даёт суммарные особи/биомассу, число стад по ролям, максимальную угрозу и уникальные
предметы охоты. Для не-гиперземли — пустая популяция.

### 5.4. Бюджеты гиперэкосистем (`HyperEarthBudgetCatalog`)

| Тир | Деревьев | Ярусов | Пещеры | Стад | Особей | Тени | Стоимость/кадр |
|---|---:|---:|---|---:|---:|---|---:|
| `LowSpec` | 2 | 2 | нет | 1 | 12 | нет | 24 |
| `Medium` | 4 | 4 | да | 2 | 30 | да | 60 |
| `High` | 8 | 8 | да | 4 | 80 | да | 160 |

---

## 6. Оазисы на дюнных планетах

### 6.1. Условия (`OasisGenerator.Evaluate`)

Дюнной считается только `PlanetType.Desert` (`IsDuneWorld`). Оценка условий:

- `temperatureStress = max(clamp((−30 − T°C)/80, 0, 1), clamp((T°C − 55)/250, 0, 1))`;
- `pressureStress = max(clamp((12 − p)/12, 0, 1), clamp((p − 320)/300, 0, 1))`;
- `toxicityStress = clamp(max(ToxicityIndex, Corrosivity, 0.5·RespiratoryBurn), 0, 1)`;
- `radiationStress = clamp(SurfaceRadiationTransmission01, 0, 1)`;
- `habitabilityGap = clamp(1 − HabitabilityScore01, 0, 1)`;
- `extremity = clamp(0.34·temp + 0.22·pressure + 0.26·toxicity + 0.08·radiation + 0.10·habGap, 0, 1)`,
  `suitability = 1 − extremity`, `humidity = clamp(H2O/0.012, 0, 1)`.

Атмосфера допускается, если планета дюнная, есть твёрдая поверхность и атмосфера, класс токсичности
не выше `Irritant` и `toxicityStress < 0.5`. Природная вода дополнительно требует `T ∈ [−5, 60] °C`,
`p ≥ 25 кПа`, `toxicityStress ≤ 0.25`, `Corrosivity ≤ 0.2`, `H2O ≥ 0.001`, `suitability > 0.25`.

- `domedChance = clamp(BaseDomed(0.46) · scale · suitability^1.35, 0, 0.95)` (если не слишком экстремально:
  `extremity ≤ ExtremityCutoff01 = 0.62`);
- `naturalChance = clamp(BaseNatural(0.085) · scale · suitability · (0.35 + 0.65·humidity), 0, 0.5)` при
  выполнении условий природной воды; иначе 0.
- Смертельные/токсичные атмосферы, вакуум, газовые гиганты и экстремальные условия дают 0 (Венера,
  вулканическая, хлорная, металлосиликатная, безвоздушная). Тонкая марсианская пустыня — редкие купольные
  оазисы (шанс в слоте ≈ 0.15, природных нет); землеподобная влажная пустыня — в среднем ≈ 1.5 оазиса на
  планету, из них ~84 % купольных и ~16 % природных.

### 6.2. Размещение и лимиты (`OasisConfig`, `OasisGenerator.Generate`)

- Лимиты по умолчанию: `MaxSites = 4`, `MaxDomed = 3`, `MaxNatural = 1`; `Clamped()` приводит лимиты,
  множители шансов (0..2), порог экстремальности (0..1), затухание слотов (0.1..1), базовые шансы (0..1),
  радиус площадки (4..30 м) и идемпотентен.
- Для слота `0…MaxSites−1`: `slotChance = clamp((domedChance + naturalChance) · SlotDecay^slot, 0, 0.98)`;
  при срабатывании тип выбирается по доле `naturalChance / (domedChance + naturalChance)` с учётом
  оставшихся ёмкостей `MaxDomed`/`MaxNatural`.
- Координаты на карте: ±480 м, зазор от существующих оазисов `65 м + радиусы`; широта/долгота выводятся
  из локальных метров и радиуса планеты (`ScaleModelV2.Planet`), ограничены ±90°/±180°.
- **Купольный** (`OasisKind.Domed`, основной тип): радиус 38–75 м, имя «Купол «…»», источник —
  `Condenser` или `ArtesianWell`, `HasOpenWater = false`, функции `Water|Garden|Shade|Trade|Contracts|
  Shelter|LandingPad|FactionHub|CaravanStop` (+`Clinic`), ресурсы `water/food/garden-produce/spare-parts`
  (+`fuel`/`medicine`), события `WaterTrade`, `CaravanRest`, `ResearchContract` + 1 из `HarvestFestival/
  Pilgrimage/DroughtRationing/RaidRisk`, товары (вода/еда/садовые продукты + 1–2 из medicine/fuel/spare-parts),
  контракты `water-delivery`, `garden-survey` (+`caravan-escort`/`dome-repair`), флора `palm_dune`,
  `blossom_crown`, `meadow_grass` (+`berry_shrub`), притяжение фракций 0.65–0.95, караванов 0.70–0.95,
  опасность 0.05–0.25, население 40–600, посадочная площадка 8–14 м, сигнал сканера 0.75–0.95.
- **Природный** (`OasisKind.Natural`, редкий): радиус 16–34 м, имя «Оазис «…»», источник `Spring`/`Aquifer`,
  `HasOpenWater = true`, функции `Water|Garden|Shade` (+`CaravanStop`/`Shelter`), ресурсы `water/dates/herbs`
  (+`fruit`), события `CaravanRest`, `Pilgrimage` (+`HarvestFestival`), товары `water/dates/herbs`, без
  контрактов и посадочной площадки (`LandingPadRadiusMeters = 0`), флора `palm_dune/meadow_grass/thorn_bush`
  (+`berry_shrub`), притяжение фракций 0.25–0.50, караванов 0.50–0.75, опасность 0.15–0.40, население 0–40,
  сигнал сканера 0.45–0.70. Данные пригодны для карты/сканера/посадки и притяжения фракций/караванов.

---

## 7. JSON сохранения (`BiosphereState`, схема 1)

Поля состояния: `schemaVersion = 1`, `worldSeed`, `planetSeed`, `planetType`, `biome`, `season`,
`floraDensity01`, `floraDensityClass`, `floraPatchCount`, `floraTreeCount`, `floraUnderstoryCount`,
`radiusKm`, `massEarth`, `gravityG`, `isSuperEarth`, `isHyperEarth`, `oasisIsDuneWorld`,
`oasisExtremity01`, `oasisSuitability01`, `floraPatches[]`, `oasisSites[]`, `hyperTrees[]`, `hyperFauna[]`.
DTO-записи: `FloraPatchSave`, `OasisSiteSave` (включая ресурсы/события/товары/контракты/флору/координаты/
сид), `HyperTreeSave` (ярусы/пещеры/симбиоз/уникальные ресурсы), `HyperFaunaSave` (роль/стадо/размеры/
агрессия/опасность/влияние/добыча).

- Формат: `System.Text.Json`, camelCase, `WriteIndented = false`, без комментариев/висячих запятых, строгий
  разбор чисел, числовые enum, инвариантная культура (проверено `en-US`/`ru-RU`/`de-DE`), все поля
  `[JsonRequired]`. `FromPlanet(planet)` строит состояние из `BiospherePlanet`.
- `FromJson` строго отвергает пустой/битый/неполный JSON, неверную версию, неизвестные enum/классы
  плотности, нефинитные/вне диапазонов числа, null/битые списки, дублирующиеся id, несоответствие
  `floraPatchCount` списку, флаги гиперземли без суперземли/порогов/списков, гипердеревья/фауну вне
  гиперземли, оазисы вне дюнного мира/неверный `oasisIsDuneWorld`, природный оазис без открытой воды или
  с посадочной площадкой, купольный без воды/площадки, неизвестные виды/роли, слишком большие списки
  (>8 оазисов, >64 патчей/деревьев/стад, >5000 счётчиков). Ошибки типизированы `BiosphereException`
  (`BiosphereErrorCode`, `Field`); `TryFromJson` не бросает исключений.
- `Clamped()` мягко нормализует внешние данные: чинит enum/числа/классы, отбрасывает нулевые/битые/дубли
  записи, синхронизирует `floraPatchCount`, чинит природные/купольные признаки, пересчитывает флаги
  гиперземли (сбрасывает несовместимые списки), дюнность; идемпотентен, а на корректных сгенерированных
  состояниях является тождественным (`ToJson(Clamped()) == ToJson(state)`).
- Round-trip точен; производные свойства (плотность, координаты и т. д.) восстанавливаются из сохранённых
  полей, а генераторы детерминированно воспроизводят регион/оазисы/гиперэкосистему по сидам.

---

## 8. Сводный генератор (`BiosphereGenerator`)

- `Generate(worldSeed, planetSeed, planetType, biome = Auto, atmosphere = null, gravityG = null,
  season = null, oasisConfig = null, floraOptions = null)` — генерирует/принимает атмосферу, классифицирует
  массу (гравитация из колонки или `gravityG`), строит флору, гипердеревья/фауну (только для гиперземли)
  и оазисы (только для дюнной планеты).
- `GenerateForPlanet(PlanetData planet, worldSeed, ...)` — использует `planet.Seed`, `planet.Type`,
  `planet.Gravity` (например, `PlanetData(Jungle, 1.9g)` → гиперземля с гипердеревьями и гигантской фауной).
- `BiospherePlanet` содержит `Atmosphere`, `MassProfile`, `HyperRules`, `Flora`, `HyperTrees`, `GiantFauna`,
  `Oases`, `IsHyperEarth`, `HyperEcosystem` (правила + бюджеты LowSpec/High).

---

## 9. Проверка

Новые тесты (72 тест-кейса, 6 файлов + `BiosphereTestKit.cs`):

- `tests/UnitTests/BiosphereFloraTests.cs` (15): каталог/виды/формы/валидность, кандидаты по климату и
  опушкам, плотность лесов по биомам/атмосферам (Землеподобные ≫ пустыни/льда), рождаемость деревьев/
  патчей/подлеска, поляны/тропы/опушки/коридоры/островки, зависимости от влажности/CO₂/температуры/
  токсичности, отсутствие флоры на газовых гигантах/безвоздушных/вулканических/ледяных мирах,
  детерминизм/сиды/сезоны, сезонные палитры и wrap-around, данные стволов/крон/коллизий/сбора/тени/укрытия/
  звука/запаха, подлесок и счётчики патчей, опции/лимиты/ошибки, помощники региона.
- `tests/UnitTests/BiosphereStreamingTests.cs` (12 кейсов: 10 методов, один `[Theory]` на 3 тира): порядок
  бюджетов LowSpec < Medium < High, строгое соблюдение бюджета/стоимости/LOD/отсечения для каждого тира,
  LowSpec ≤ High, `LodFor`, полное отсечение дальнего наблюдателя, выбор ближайшего патча, доля подлеска,
  пустой регион/NaN/ошибки, детерминизм, разреженный регион.
- `tests/UnitTests/BiosphereHyperEarthTests.cs` (15): классификация по `PlanetData`/`PlanetClass`/физическим
  границам, fallback/ошибки, правила/риски по гравитации, пустые гипердеревья/фауна для не-гиперземли,
  гипердеревья (высота, ярусы, платформы, пещеры, убежища, ресурсы, симбиоз), детерминизм/лимиты/биомы,
  каталог гипердеревьев, фауна (травоядные+хищники, валидность, миграции, поведение стад, влияние на
  биомы/поселения, масштаб по гравитации, лимиты, биомная фильтрация), каталог фауны, бюджеты.
- `tests/UnitTests/BiosphereOasisTests.cs` (12): отсутствие оазисов вне дюнных планет, блокировка
  экстремальных атмосфер, доля купольных/природных на землеподобной пустыне, зависимость природного шанса
  от влажности/воды/токсичности/холода/давления, зависимость купольного шанса от экстремальности/
  давления/радиации/жары (включая марсианскую редкость), полнота данных купольного и природного оазисов,
  лимиты конфигурации, клампы конфигурации, детерминизм/сиды, границы/зазоры/валидность площадок, ошибки.
- `tests/UnitTests/BiosphereStateTests.cs` (12): JSON round-trip обычной/дюнной/гиперземельной планеты,
  тождественность `Clamped` валидным состояниям, ремонт битых полей/enum/списков/оазисов/гиперэкосистемы,
  отказ от пустого/битого/неполного JSON и неверной версии, неизвестные enum/классы, диапазоны/счётчики/
  списки/дубли, несогласованность гиперземли и оазисов, культура-инвариантность, аргументы.
- `tests/UnitTests/BiosphereDeterminismTests.cs` (8): детерминизм сводного генератора и зависимость от сидов/
  сезонов, `GenerateForPlanet` (гравитация/сид/ошибки), отдельные правила/бюджеты/риски гиперземли без
  регрессии флоры, валидная строгая сериализация для всех типов планет, сиды/домены, запрещённые API,
  отсутствие приватных тем, полнота каталогов/enum/бюджетов.

Проверка на момент сдачи:

- `dotnet build DarkSpace.sln -v q` — 0 предупреждений, 0 ошибок.
- `dotnet test tests/UnitTests/UnitTests.csproj` — все unit-тесты зелёные (включая 72 новых кейса
  `Biosphere*`).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — все интеграционные тесты зелёные.
- Существующие файлы не изменялись; golden/снимок/сеть/UI не затронуты.

---

## 10. План интеграции (следующие фазы)

1. **Поверхность и стриминг (Phase 1):**
   - В `SurfaceLayoutGenerator`/`SurfaceLayout` добавить аддитивный `BiosphereRegion`/`FloraRegion` для
     площадки (сид = `siteSeed` или производный от `planetSeed`), `GroundHeightMeters` брать из
     `SurfaceLayout.HeightAt(x, z)` вместо 0; деревья не ставить на площадку/корабль/жидкость/точки/крупные
     объекты (использовать валидаторы `SurfaceLayout`/`SurfaceSettlementPlanner`).
   - В `SurfaceWorldView` инстанцировать деревья/подлесок через `MultiMesh`/пулы по
     `FloraStreamingPlanner.Plan(..., tier)`; LowSpec — `FloraQualityTier.LowSpec`, High — `High`;
     `WorldQualitySettings`/`PlatformProfile.LowSpec` → `FloraBudgetCatalog.GetForDevice`.
   - Коллизии деревьев добавить в `SurfaceLayout.ResolveWalkCollision` (окружности `CollisionRadiusMeters`);
     сбор — в `SurfaceInteraction` (`HarvestResourceId`/`HarvestYield`), укрытие/тень/звук — в стелс/освещение/
     аудио-слои.
2. **Гиперземли (Phase 2):**
   - В `SystemFlightView`/`SurfaceWorldView` — упрощённые многоярусные модели гипердеревьев (ярусы/платформы/
     пещеры) по `HyperEarthBudgetCatalog.Get(tier)`; LowSpec — без пещер, меньше ярусов/деревьев.
   - Поведение гигантской фауны (стада/миграции/агрессия/охота/влияние на поселения) реализовать поверх
     `GiantFaunaGeneration` данных в отдельной системе AI; контракты охоты — в существующих контрактах/экономике;
     риски падения/выносливости — в `SurfaceWalker`/`SurvivalSystem`.
   - Классификатор подключить к `PlanetClassGenerator.Classify`/`PlanetData` при формировании планеты
     (без изменения существующих сидов — производный тег `"biosphere"`).
3. **Оазисы (Phase 3):**
   - `OasisPlan` подать в карту/сканер (`UniverseMap`/`Curiosity`/сканер поверхности) как POI с
     `ScannerSignal01`, `LatitudeDegrees/LongitudeDegrees`, `LandingPadRadiusMeters`.
   - В `SurfaceSettlementPlanner`/`LandingSiteGenerator` купольные оазисы — предпочтительные площадки для
     `DomeHabitat`/торговых узлов; природные — зона пальм/травы и воды на участке; контракты/события — в
     `EventDirector`/контракты; притяжение фракций/караванов — в `FactionSystem`.
4. **Снимок/сеть/сейв (отдельный коммит с ручным ревью golden):**
   - Добавить `BiosphereState` (или производный сид + сводку) в сейв мира и `SimulationSnapshot` последним
     полем, поднять версию `SnapshotDigest`, пересмотреть golden; клиенты получают готовые данные без
     пересчёта генерации. При загрузке — `FromJson`/`Clamped`, миграции по `SchemaVersion`.
5. **Рендер/аудио/погода (Phase 4):** шейдеры листвы/сезонов, процедурные звуки (`SoundId`), частицы
   пыльцы/листопада, привязка к `AtmosphereWeather` (дождь/ветер/бури), LOD-биллборды; без внешних ассетов.

---

## 11. Риски и ограничения

1. **Эмпирические калибровки.** Веса плотности, пороги температуры/влажности, экстремальности оазисов
   (0.62), шансы слотов и масштабы гиперземель подобраны для выразительных тестовых соотношений, а не
   строгой экологии; при интеграции возможна подстройка констант без изменения API (с подъёмом
   `ContentVersion`/`RulesetVersion`, если затрагиваются сиды/каталоги).
2. **Класс гиперземли зависит от радиуса.** По `PlanetData`/`PlanetType` радиус берётся из `ScaleModelV2`:
   `Oceanic` (R = 6371 км) и `Desert` (5097 км) остаются земными даже при высокой гравитации; гиперземлю
   для них можно получить только через явный радиус (`ClassifyPhysical`) или другой тип (Jungle/Exotic,
   R > 6500 км). Это согласовано с `CosmicScale`, но требует внимания при интеграции.
3. **Плоский регион.** `GroundHeightMeters` = 0; без привязки к `SurfaceLayout.HeightAt` деревья/оазисы
   будут висеть/уходить под рельеф, пока Phase 1 не подключит рельеф.
4. **Производительность генерации.** Один регион — до 480 деревьев + подлесок (~280), до 8 рощ/коридоров,
   до 3 полян/ополок/2 троп; генерация ~1–30 мс на регион в тестах, память — десятки КБ на регион. Ленивая
   генерация по чанкам/патчам и кэширование — в следующих фазах; стриминг-план уже ограничивает рендер.
5. **Сохранение списков ограничено.** В `BiosphereState` пишутся сводки патчей (без отдельных деревьев),
   оазисы, гипердеревья и стада (лимиты 64/64/8); полный регион деревьев не сохраняется, а воспроизводится
   детерминированно по сидам/настройкам. При изменении формулы/каталогов старые состояния могут не
   совпасть с перегенерированным регионом — нужен `ContentVersion/RulesetVersion` и миграции.
6. **Валидация JSON и NaN.** Строгий JSON не принимает NaN/Infinity (ошибка разбора); `Clamped()` умеет
   чинить нефинитные значения в памяти. Для сейвов с внешними/битыми числами используется `TryFromJson`
   + `Clamped()` по политике вызывающего кода.
7. **Фауна — данные, не AI.** Маршруты миграций, агрессия, угрозы и добыча не влияют на мир/поселения до
   подключения к `WorldSimulation`/AI/экономике; это осознанно, чтобы не менять golden и снимок.
8. **Не интегрировано.** `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden, сеть, UI/карта,
   сейв мира, `SurfaceLayout*`, `SurfaceWorldView`, `WorldQualitySettings` не затронуты; любые будущие
   изменения снимка требуют ручного ревью golden и повышения версии дайджеста.
