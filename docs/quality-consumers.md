# Потребители качества мира в бесшовной сцене (`SeamlessSystemView`)

**Дата:** 2026-12-16
**Ветка:** `zz/quality-consumers` (от `09fd22e`)
**Суть:** пресеты качества мира/графики (`WorldQualitySettings`, см. `docs/world-quality-settings.md`)
подключены к прототипу единой бесшовной сцены: настройки больше не декоративные — каждая имеет
конкретного потребителя в рендере/генерации либо явно перечислена ниже как частично
использованная/не использованная. Без сети, без внешних ассетов, без изменений
`ROADMAP`/`README`/`MEMORY`/`GuideContent`, `project.godot`, `SettingsPanel`,
`WorldQualitySettings.cs`, `GameSettings`, `SystemFlightView*`, `src/Gameplay/Landing/**`, хаба и меню.

---

## 1. Файлы

| Файл | Назначение |
|---|---|
| `src/Core/Seamless/QualityRenderPlan.cs` | **Новое (аддитивно).** Чистое ядро без Godot: `SeamlessRenderSettings` (план рендера/генерации) и `QualityRenderPlan` — таблицы и формулы «настройки качества → числа сцены» (`From`, `FromResolved`, `FromPreset`, `StarPresence`, `DustAmount`, `NebulaOctaves`, `CloudOctaves`, `PlanetSphere`, `AtmosphereSphere`, `ShadowSplits`, `ShadowMaxDistance`, `ToStreamingBudget`, `Describe`). |
| `src/Gameplay/World/SeamlessSystemView.cs` | Основная интеграция: загрузка настроек/аргументов/`PlatformProfile.LowSpec`, применение плана к `Viewport.Scaling3DScale`, `Engine.MaxFps`, свету/теням, шейдерам неба/планет/террейна, видимости камней/огней/маяков, очередью сборки мешей через `SeamlessGenerationQueue` с бюджетом пресета, ограничение активных тел, переключение пресетов клавишами/аргументом, логирование плана. |
| `assets/shaders/seamless_sky.gdshader` | **Аддитивно:** новые юниформы `star_threshold`, `bright_threshold`, `dust_amount`, `nebula_octaves`, `cloud_octaves`. Значения по умолчанию (0.972 / 0.993 / 1.0 / 2 / 3) совпадают с прежними константами шейдера, `low_spec` работает как раньше. |
| `tests/UnitTests/QualityRenderPlanTests.cs` | **Новое.** 44 теста/кейса: эталон High School, Potato/Quantum, монотонность пресетов, клампы, бюджеты стриминга, `Describe`, детерминизм и отсутствие мутации настроек. |
| `docs/quality-consumers.md` | Этот документ. |
| `docs/seamless-render-prototype.md` | Раздел 5 «Качество и LowSpec» дополнен ссылкой на пресеты и этот документ. |

`WorldQualitySettings.cs`, `GameSettings.cs`, `SettingsStore.cs`, `PlatformProfile.cs` **не менялись**
(`SettingsStore`/`PlatformProfile` только читаются).

---

## 2. Как читаются настройки

```csharp
// SeamlessSystemView.LoadRequestedPlan():
SettingsStore.EnsureLoaded();                                // user://settings.json (дефолт Auto, если файла нет)
WorldQualitySettings stored = SettingsStore.Current.WorldQuality;
SeamlessRenderSettings plan = QualityRenderPlan.From(stored, PlatformProfile.LowSpec);
```

- Приоритет источников: аргумент `--preset=…`/`--quality=0..2` → `SettingsStore.Current.WorldQuality`
  → при ошибке чтения эталон `QualityRenderPlan.Default` (`High School`).
- `Preset = Auto` разрешается через `Resolve(lowSpec)`: `High School` на обычном устройстве,
  `Илья Anbernic` при `PlatformProfile.LowSpec` (`DARKSPACE_LOW_SPEC=1` или Linux arm64).
- Ручные значения ползунков при `Preset = Auto` сохраняются (`Resolve` их не перетирает) и попадают в план.
- В headless (`--headless`) сцена строится без GPU-вывода, план считается и логируется так же;
  захват кадров пропускается (как и раньше), `--selftest` проверяет все пресеты.

### 2.1. Переключение в рантайме

| Действие | Что делает |
|---|---|
| Клавиша `1` | Пресет `Potato PC` (быстрый уровень «LowSpec») |
| Клавиша `2` | Пресет `Гадалка` (быстрый уровень «Normal», эталон прежнего Normal) |
| Клавиша `3` | Пресет `High School` (быстрый уровень «High») |
| Клавиша `4` / `5` | Следующий / предыдущий пресет по кругу (`Auto → Potato PC → Илья Anbernic → Easy → Гадалка → High School → Steam Deck → DPT Quantum PC2`) |
| Клавиша `P` | Печать текущего плана, числа активных тел и остатка очереди сборки в журнал |
| `--preset=potato\|anbernic\|easy\|gadalka\|high\|steamdeck\|dpt\|auto\|<0..7>` | Стартовый пресет (имена русские/английские и числовой `tier` тоже принимаются: `lowspec`, `ilya`, `normal`, `medium`, `ultra`, …) |
| `--quality=0\|1\|2` | Устаревший аргумент: `0 → Potato PC`, `1 → Гадалка`, `2 → High School` |
| `DARKSPACE_LOW_SPEC=1` (без явного пресета) | `Auto` → `Илья Anbernic` |

При переключении в интерактивном режиме лёгкие параметры (viewport, FPS, тени, юниформы шейдеров,
видимость камней/огней/маяков) применяются **сразу**, а тяжёлые меши (3 LOD-сферы планет, сфера
атмосферы, патч террейна, полосы орбит) ставятся в `SeamlessGenerationQueue` и собираются **потоково**
по бюджету пресета (`ChunkBudget` задач/кадр и `EffectiveGenerationRate` задач/с; при `PowerSaving`
темп вдвое ниже; `StreamingBudget`/`RamBudgetMb` ограничивают треугольники/память на кадр).
В стенде захвата кадров и в `--selftest` очередь доводится до конца без бюджета (`FlushGeneration`),
чтобы кадры были полными и детерминированными; в `--selftest` дополнительно проверяется, что
потоковая очередь сходится за конечное число шагов (≤ 400 шагов по 0.25 с для `Гадалка`).

---

## 3. Таблица «настройка → где применена → эффект/бюджет»

| Настройка `WorldQualitySettings` | Где применена (код/шейдер) | Эффект и бюджет |
|---|---|---|
| `RenderScale` (50..100%) | `SeamlessSystemView.ApplyViewportSettings` → `GetViewport().Scaling3DMode = Bilinear`, `GetViewport().Scaling3DScale = RenderScale/100` | 3D-буфер рисуется в 50–100% окна и растягивается билинейно; UI/меню не затрагиваются. Potato/Anbernic = 50%, Easy 70%, Гадалка 80%, High/SteamDeck/Quantum 100%. |
| `FpsLimit` (0..240) | `ApplyViewportSettings` → `Engine.MaxFps = EffectiveFpsLimit` (0 — без ограничения) | Potato/Anbernic 30, Steam Deck 40, Easy/Гадалка 60, High 120, Quantum 0 (без лимита). |
| `Shadows` (0..3) | `ApplyViewportSettings` → `_sunLight.ShadowEnabled`, `DirectionalShadowMode` (1 → Orthogonal, 2 → Parallel2Splits, 3 → Parallel4Splits), `DirectionalShadowMaxDistance` (0/250/600/1500); `ApplyShadowCasting` → `CastShadow = On/Off` для рельефа, площадки, камней, станции, корабля | 0 — карта теней не считается; 1–3 — растёт число каскадов и дальность. Планеты/атмосфера/маркеры не отбрасывают тени (как раньше). Ограничение приёмников — см. §5. |
| `Particles` (0..3) | `ApplySceneVisibility` → число видимых огней площадки (0/4/8/8), маяков станции (0/2/4/4), мигающих огней корабля (вкл/выкл) | Меньше мешей-источников и draw calls; при 0 корабль не мигает огнями. |
| `StarCount` (100..2000) | `QualityRenderPlan.StarPresence`/`BrightStarPresence` → юниформы неба `star_threshold` / `bright_threshold` | Порог появления звёзд в хэш-сетке 230³: 800 → 0.972/0.993 (эталон), 100 → 0.9965, 2000 → 0.93. Меньше звёзд на пиксель — меньше ветвлений/сложения цвета в `sky()`. |
| `DustDensity` (0..3) | `QualityRenderPlan.DustAmount` → юниформа неба `dust_amount` (0 / 0.5 / 1.0 / 1.4) | Масштаб туманности и полосы Млечного Пути; 0 — «пустой» чёрный космос без шума. |
| `TextureDetail` (0..3) | `PlanetOctaves = clamp(TextureDetail + 2, 2, 5)` → юниформа планет `octaves`; `NebulaOctaves` (≤1 → 1, 2 → 2, 3 → 3) → юниформа неба `nebula_octaves`; при `TextureDetail ≤ 1` и `AtmosphereQuality = 0` включается `low_spec` | Меньше октав FBM в шейдере планеты и в шуме туманности/Млечного Пути; визуально грубее рисунок планет. Внешних текстур в прототипе нет — «детализация текстур» трактуется как детализация процедурных материалов. |
| `ObjectDetail` (0..3) | `QualityRenderPlan.PlanetSphere` → сегменты/кольца 3 LOD-сфер планет (дальний/средний/ближний), `RockCount` (0/8/18/26), `OrbitSamples` (48/64/80/96), `ShowRockField` | Главный рычаг треугольников: High School 40×20 / 64×32 / 96×48; Potato 24×12 / 36×18 / 48×24 без камней; орбиты рисуются 48–96 точками на тело. |
| `ObjectDistance` (25..200%) | `ObjectDistanceScale` → пороги углового LOD планет (`angular > порог × 1.5/scale`), дальность видимости маркеров/станции (`far × 1.6 × scale/1.5`), видимость ноды станции (`unitsPerAu > 200 × 1.5/scale`), `LodDetailScale` в бюджете стриминга | High School (150%) — эталон (порог ×1.0); Potato (25%) упрощает планеты и скрывает маркеры/станцию в 6 раз раньше по углу/дистанции; Quantum (200%) держит детализацию дальше. |
| `AtmosphereQuality` (0..3) | `QualityRenderPlan.AtmosphereSphere` → сегменты/кольца сферы атмосферы (24×12 / 30×15 / 40×20 / 56×28); `CloudOctaves` (1/2/3/3) → юниформа неба `cloud_octaves` (в `fbm2d` с нормировкой весов); `AtmosphereSteps` (8..24 из настроек) и индекс качества сохраняются в плане и журнале | Меньше вершин оболочки и октав облачного слоя; `AtmosphereSteps` пока не управляет циклом в шейдере (атмосфера аналитическая, см. §5). |
| `TerrainDetail` (0..3) и `LandLod` (0..4) | `QualityRenderPlan`: `TerrainRings = clamp(12 + 6·LandLod + 4·TerrainDetail, 8, 64)`, `TerrainSegments = clamp(24 + 18·LandLod + 12·TerrainDetail, 16, 256)`; `TerrainPatchScale = clamp(0.5 + 0.25·LandLod + 0.125·TerrainDetail, 0.5, 2.0)` — радиус патча и дальность дымки; `TerrainDetailStrength = clamp(0.2 + 0.18·TerrainDetail + 0.05·LandLod, 0.15, 1.0)` → юниформа террейна `detail_strength`; `TerrainOctaves` (2..5) хранятся в плане/журнале | High School 38×102, патч ×1.5 (R=184 км), сила 0.71, 4 октавы; Potato 12×24, патч ×0.5 (R=92 км), сила 0.20, 2 октавы; Quantum/Steam Deck 48×132, патч ×1.88, сила 0.94. Меньше вершин и вершинных сэмплов высоты/нормалей на сборку патча. |
| `MaxActiveObjects` (16..2048) | `MaxActiveBodies = max(1, MaxActiveObjects / 3)` — число ближайших к камере тел, у которых рендерятся сфера+атмосфера+маркер; остальные — только маркер | Potato 16 → 5 тел, Anbernic 32 → 10, Easy 48 → 16, Гадалка 128 → 42, High 256 → 85, Steam Deck 384 → 128, Quantum 2048 → 682 (в системе 7 тел: ограничение реально срабатывает у Potato/Anbernic). |
| `ChunkBudget` (1..32) | `SeamlessRenderSettings.ToStreamingBudget` → `MaxObjectsPerFrame = MaxChunksPerFrame = ChunkBudget`; `PumpGeneration` дополнительно ограничивает число применённых задач за кадр | Скорость ввода новых мешей после смены пресета/старта: Potato 1 задача/кадр, High 16, Quantum 32. |
| `GenerationRate` (1..32/с) × `GenerationSpeed` (50..200%) | `GenerationRatePerSecond = EffectiveGenerationRate`; `PumpGeneration`: кредиты `rate·dt` (при `PowerSaving` ×0.5), не более `ChunkBudget` за кадр | Potato 0.5 задачи/с (сборка 5 задач ≈ 10 с), Гадалка 6/с, High 15/с, Steam Deck 24.5/с, Quantum 64/с. |
| `StreamingBudget` (8..256) | `StreamingBudgetPerTick = EffectiveStreamingBudget` → `ToStreamingBudget`: `MaxTrianglesPerFrame = max(4096, budget × 4096)`, `MaxCachedTriangles = ×8`; `Drain` отбрасывает задачи, не влезающие в остаток бюджета кадра | Ограничивает суммарные треугольники мешей за кадр (Potato 16 384, High 589 824, Quantum 2 097 152) и размер кеша задач. |
| `RamBudgetMb` (32..4096) | `RamBudgetBytes` → `MaxMemoryBytesPerFrame = RamBudgetBytes / 64`, `MaxCachedMemoryBytes = RamBudgetBytes / 4` в бюджете стриминга; `BuildNearLod = RamBudgetMb ≥ 96`: при меньшем бюджете ближний LOD планеты переиспользует средний меш (ближняя задача не ставится) | Potato 32 МБ и Anbernic 48 МБ — без ближнего LOD-меша (меньше памяти/треугольников у планеты вблизи); Easy 64 МБ — тоже; с Гадалки (128 МБ) ближний LOD строится. |
| `PowerSaving` (bool) | `PumpGeneration` снижает темп сборки вдвое; `UpdateWorld`: в интерактивном режиме фоновые юниформы планет (`anim_time`/свет/дымка/детали), `anim_time` неба и пульсация огней корабля обновляются через кадр (нечётные кадры пропускаются) | Anbernic и Steam Deck: вдвое меньше обновлений шейдерных параметров и медленнее фоновая генерация; захват кадров и selftest throttle отключают (детерминизм). |

### 3.1. Сводка плана по пресетам (что реально меняется)

| Пресет | Render | FPS | Тени | Звёзды (порог) | Пыль | Октавы планеты / туманность / облака | Сфера (дальн/сред/ближн) | Атмосфера | Террейн (кольца×сегм, патч, сила) | Камни / огни / маяки | Орбита | Активных тел | Generation/с, бюджет, чанки | ОЗУ | Энерго |
|---|---:|---:|---|---:|---:|---|---|---|---|---|---:|---|---|---|
| Potato PC | 50% | 30 | 0 | 100 (0.9965) | 0.0 | 2 / 1 / 1 | 24/36/48 | 24×12 | 12×24, ×0.50, 0.20 | 0/0/0 | 48 | 5 | 0.5, 4, 1 | 32 МБ (без near) | нет |
| Илья Anbernic | 50% | 30 | 0 | 150 (0.9948) | 0.0 | 2 / 1 / 1 | 24/36/48 | 24×12 | 12×24, ×0.50, 0.20 | 0/0/0 | 48 | 10 | 0.5, 8, 2 | 48 МБ (без near) | да |
| Easy | 70% | 60 | 1 | 250 (0.9913) | 0.5 | 3 / 1 / 2 | 28/40/52 | 30×15 | 22×54, ×0.88, 0.43 | 8/4/2 | 64 | 16 | 2.25, 18, 4 | 64 МБ (без near) | нет |
| Гадалка | 80% | 60 | 1 | 400 (0.9860) | 0.5 | 3 / 1 / 2 | 32/48/64 | 30×15 | 32×84, ×1.25, 0.66 | 18/4/2 | 80 | 42 | 6.0, 48, 8 | 128 МБ | нет |
| High School | 100% | 120 | 2 | 800 (0.9720) | 1.0 | 4 / 2 / 3 | 40/64/96 | 40×20 | 38×102, ×1.50, 0.71 | 26/8/4 | 96 | 85 | 15.0, 144, 16 | 512 МБ | нет |
| Steam Deck | 100% | 40 | 3 | 1500 (0.9475) | 1.0 | 5 / 3 / 3 | 40/64/96 | 56×28 | 48×132, ×1.88, 0.94 | 26/8/4 | 96 | 128 | 24.5, 280, 24 | 1024 МБ | да |
| DPT Quantum PC2 | 100% | без лимита | 3 | 2000 (0.9300) | 1.4 | 5 / 3 / 3 | 40/64/96 | 56×28 | 48×132, ×1.88, 0.94 | 26/8/4 | 96 | 682 | 64.0, 512, 32 | 4096 МБ | нет |

Совпадение с прежними уровнями: High School по сегментам сфер (40/64/96), октавам планет (4) и
звёздам/пыли (800, 0.972, 1.0, 2/3 октавы) равен прежнему «High» и дефолтным константам шейдера неба;
`Гадалка` (ObjectDetail 2) по сферам/орбитам совпадает с прежним «Normal»; `Potato PC` — с прежним
«LowSpec» по сферам (24/36/48), но дополнительно снижает всё остальное.

---

## 4. Проверка

Стенд: Windows, `Godot_v4.7.1-stable_mono_win64_console.exe`, `--rendering-method gl_compatibility`
(ANGLE → D3D11). Окно стенда 1090×818 (логическое 640×480 + PS1-постобработка). Временные кадры
`zz_shots/` и `zz_smoke/` после проверки удалены; `.local/qa` не трогался.

| Проверка | Результат |
|---|---|
| `dotnet build DarkSpace.sln -v q` | 0 предупреждений, 0 ошибок |
| `dotnet test tests/UnitTests/UnitTests.csproj` | зелёные (включая 44 кейса `QualityRenderPlanTests`) |
| `dotnet test tests/IntegrationTests/IntegrationTests.csproj` | зелёные |
| Headless smoke `--headless --quit-after 60 res://src/Gameplay/World/SeamlessSystemView.tscn` | exit 0, `Headless: захват кадров пропущен, сцена построена без ошибок.` |
| Headless `--selftest` (обычный профиль) | exit 0, `SELFTEST OK`: перебраны все 7 конкретных пресетов + `Auto`, быстрые уровни 0/1/2, потоковая очередь сборки сошлась, ручной режим; `w∈[0;1]`, разрыв цикла 0.000000 AU |
| Headless `--selftest` с `DARKSPACE_LOW_SPEC=1` | exit 0, `SELFTEST OK` (стартовый план — `Илья Anbernic`, затем все пресеты) |
| Визуальный захват `--preset=potato\|high\|steamdeck\|dpt` кадров `orbit:2.6, entry:20.5, atmo:30.5, surface:37.0` | exit 0, 16 PNG, ошибок шейдеров/скриптов 0 |
| Устаревший `--quality=2` | стартует `High School` (лог «План качества из аргументов: High School …»), кадр снят |

### 4.1. Что видно на кадрах (LowSpec/Potato → High School → DPT Quantum PC2)

- **orbit (2.6 с):** Potato — чёрный космос без туманности/Млечного Пути и редкие звёзды (порог
  0.9965); High School — туманность и полоса Млечного Пути, ~800 звёзд; DPT — заметно больше звёзд
  (порог 0.93), ярче пыль (1.4) и третья октава туманности. Тонкие кольца орбит у Potato грубее
  (48 точек на орбиту против 96).
- **entry (20.5 с):** Potato — планета с 2 октавами шума и 24-сегментной сферой (крупные пятна,
  угловатый силуэт), небо без туманности; High School — 4 октавы, 40 сегментов; DPT — 5 октав,
  яркая туманность и больше звёзд.
- **atmo (30.5 с):** Potato — облака в 1 октаву (плоские мягкие пятна), дымка «съедает» патч
  (радиус патча ×0.5, дальность дымки меньше); High School — 3 октавы облаков, виден рельеф.
- **surface (37.0 с):** Potato — нет камней и огней площадки, 12×24 рельефа, плоская микродеталь
  (сила 0.20), теней нет; High School — 26 камней, 8 огней площадки, 38×102 рельефа, сила 0.71,
  тени 2 каскада; DPT — 48×132, сила 0.94, тени 4 каскада/1500, визуально близко к High School
  (основные отличия DPT — звёзды/пыль/октавы и бюджеты, а не форма рельефа).

---

## 5. Что осталось / используется частично (честный список)

| Пункт | Состояние и причина |
|---|---|
| `AtmosphereQuality → AtmosphereSteps` (8..24) | Поле и производная `AtmosphereSteps` есть в модели и плане (пишутся в журнал), но `seamless_atmosphere.gdshader` — аналитический Френель + Rayleigh/Mie без циклов-сэмплов. Реальные потребители качества атмосферы сейчас: сегменты оболочки, `cloud_octaves` в небе, `low_spec` при качестве 0. Для шагов нужен переход на ray-march атмосферу (отдельная задача). |
| `Shadows` на рельефе | Свет (`ShadowEnabled`, каскады, дальность) и `CastShadow` для рельефа/камней/станции/корабля включаются, но `seamless_terrain.gdshader` — `unshaded, shadows_disabled` (не принимает тени), поэтому на кадрах тени видны только как самозатенение `StandardMaterial3D`-объектов (камни, станция, площадка, корабль) и в стоимости карты теней. Для теней на рельефе нужен переход terrain-шейдера на приём теней (PBR или `LIGHT()`), что изменит его вид — не делалось. |
| `RamBudgetMb` | Используется как лимит бюджета стриминга (треугольники/память на кадр и кеш задач) и как порог отключения ближнего LOD-меша (< 96 МБ). Реального LRU-кэша/выгрузки мешей в прототипе нет: меши крошечные (патч ≤ ~250 КБ, сферы ≤ ~150 КБ), лимит 32 МБ не достигается. |
| `GenerationSpeed`/`GenerationRate`/`StreamingBudget`/`ChunkBudget` | Управляют только очередью сборки мешей сцены (6 задач: 3 LOD + атмосфера + террейн + орбиты) при старте/смене пресета. Постоянного стриминга чанков/секторов в прототипе нет (генерация процедурная и мгновенная) — полноценный потребитель появится в `SeamlessWorld`/`SystemFlightView`. |
| `Particles` | В прототипе нет `GpuParticles3D`; настройка управляет числом огней площадки/маяков станции и видимостью мигающих огней корабля. Плотность частиц/дыма в атмосфере не реализована. |
| `TextureDetail` | Внешних текстур нет: управляет октавами шейдера планеты, октавами туманности и (вместе с `AtmosphereQuality=0`) флагом `low_spec`. Разрешение процедурных «текстур»/LOD-мип не моделируется. |
| `TerrainOctaves` | Хранится в плане и журнале; `seamless_terrain.gdshader` использует фиксированные 3 октавы микродетали (или 1 при `low_spec`), поэтому фактическая «сила» микродетали задаётся `detail_strength`, а число октав рельефа — через плотность сетки (`TerrainDetail`/`LandLod`). |
| `MaxActiveObjects` | Ограничивает только число полностью рендеримых тел (сфера+атмосфера) в системе; для кораблей/астероидов/станций реестра активных объектов в прототипе нет. |
| Детерминизм захвата и `PowerSaving` | В `--capture`/`--selftest` троттлинг фоновых обновлений отключён, чтобы кадры были побитово воспроизводимы; `PowerSaving` влияет на интерактивный режим (и на темп потоковой сборки). |
| Прочие сцены игры (`SystemFlightView`, посадка, хаб, меню) | На момент ветки `zz/quality-consumers` не трогались. **Обновлено в ветке `zz/quality-main`:** основной полёт `SystemFlightView` теперь тоже применяет пресеты (RenderScale, FpsLimit, Shadows, StarCount, DustDensity, ObjectDetail/ObjectDistance, AtmosphereQuality, TextureDetail, Particles, PowerSaving) и поддерживает горячее переключение — см. §7 и `docs/flight-quality.md`. Посадка/поверхность, хаб, интерьер, меню и `SystemMapOverlay` по-прежнему не подключены. |

---

## 6. Риски и совместимость

- **Дефолт без `settings.json`** — `Auto` → `High School` на ПК (ранее демо стартовало с «Normal»):
  сферы 40/64/96 вместо 32/48/64, планеты 4 октавы вместо 3, тени включены (2 каскада), патч 38×102
  вместо 36×96. На `PlatformProfile.LowSpec` дефолт — `Илья Anbernic` (как прежний LowSpec по сферам,
  но с render scale 50%, 30 FPS, без камней/огней и тенью 0). Клавиша `2` возвращает «Normal»-уровень
  (`Гадалка`), `--preset=`/`1`/`3` дают остальные уровни.
- **Шейдер неба:** новые юниформы имеют значения по умолчанию, совпадающие с прежними константами,
  поэтому другие сцены (если используют `seamless_sky.gdshader` без установки новых параметров)
  визуально не меняются.
- **Тени в Compatibility:** `DirectionalLight3D` с тенями в `gl_compatibility` (ANGLE/D3D11)
  работает; на слабых портативках `Shadows = 0` у Potato/Anbernic отключает карту теней полностью.
- **Потоковая сборка мешей:** при переключении пресета в интерактивном режиме старые меши остаются
  на экране до применения новых задач (нет «дыр»); при очень низких `GenerationRate`
  (Potato 0.5/с) полный переход занимает ~10 с. В захвате/селфтесте сцена собирается сразу.
- **Логи:** каждая смена пресета пишет одну строку плана (`Применён High School | render 100% | …`)
  и при захвате кадров — компактные поля пресета в строке кадра; формат стабилен и не зависит от культуры.
- **Изменённые файлы вне `src/Gameplay/World`:** только аддитивный `src/Core/Seamless/QualityRenderPlan.cs`,
  аддитивные юниформы `assets/shaders/seamless_sky.gdshader`, тесты и документация.

---

## 7. Основной полёт (`SystemFlightView`) — ветка `zz/quality-main`

Подробности, таблица «настройка → где применена → эффект/бюджет», замеры и риски —
в `docs/flight-quality.md`. Кратко:

| Что | Где |
|---|---|
| Чистый маппинг настроек в параметры полёта | `src/Core/Seamless/FlightRenderQualityPlan.cs`: `FlightQualitySettings` (record, сравнение по значению) + `FlightRenderQualityPlan` (`From(binding)`, `From(settings, lowSpec)`, `FromPreset`, `Legacy`, `TryParsePreset`, таблицы сфер/октав/маяков/теней/энергосбережения). Вход — тот же `SeamlessQualityBinding` (разрешение `Auto`, LowSpec-минимумы звёзд 0.055/пыли 240, фолбэк), поэтому LOD/дальность/пыль/звёзды у бесшовного мира и полёта не расходятся. |
| Применение в полёте | `src/Gameplay/Ship/SystemFlightView.Quality.cs` (partial) + точки подключения в `SystemFlightView.cs`: `SetupFlightQuality` до `BuildScene`, `ApplyFlightQuality` после `BuildStardust`, `SyncFlightQuality` в начале `_Process`, `RestoreFlightViewportQuality` в `LeaveToMenu`. |
| Что применяется в полёте | `RenderScale` → `Viewport.Scaling3DScale` (HUD 640×480 не затрагивается); `FpsLimit` → `Engine.MaxFps`; `Shadows` → `_sunLight.ShadowEnabled/DirectionalShadowMode/DirectionalShadowMaxDistance` + `CastShadow` станции/докованного корабля; `StarCount` → `star_density` `space_sky`; `DustDensity` → `MultiMesh` пыли (0/300/420/560, LowSpec 240); `ObjectDetail` → сегменты сферы планеты (24×12…48×24) и тора станции (24×8…48×12) — пересборка меша на ходу; `ObjectDistance` → LOD/отсечение бесшовного мира; `AtmosphereQuality` → сегменты/кольца оболочки атмосферы (24×12…56×28); `TextureDetail` → `octaves`/`quality`/`crater_quality` шейдеров планет + `low_spec` неба; `Particles` → маяки станции (0/2/4) и мигающие огни корабля в доке; `PowerSaving` → `sun_direction` планет/атмосфер обновляется через кадр. |
| Горячее переключение | Панель настроек в паузе меняет `SettingsStore.Current.WorldQuality`; `SyncFlightQuality` раз в 0.5 с сравнивает план по значению и применяет новый без перезапуска (проверено на стенде: `Auto → Potato PC` в паузе → `Применён план качества полёта: Potato PC …`, `scaling3d = 0.5`, `Engine.MaxFps = 30`). Аргумент `--preset=`/`--quality=` в полёте перекрывает настройки и отключает опрос (стенд кадров). |
| LowSpec | Звёзды 0.055, пыль 240, октавы 3/0/2 и `low_spec` неба — как раньше (не ухудшается); из пресета применяются 50% буфера, 30 FPS, тени 0, сферы/тор 24×12/24×8, маяки 0. |
| Не подключено в полёте | `MaxActiveObjects`, `LandLod`/`TerrainDetail` (посадка/surface не менялись), `AtmosphereSteps` (шейдер аналитический), `OrbitSamples` (орбит-линий в полёте нет), `TextureDetail` для газовых гигантов/льда/базового `planet_surface` (нет юниформ), генерационные бюджеты — только через `SeamlessFlightRig`. |
| Тесты | `tests/UnitTests/FlightRenderQualityPlanTests.cs` — 77 кейсов: пресеты → числа, High School = прежний вид, Potato/Quantum, монотонность, `null`/ошибка → `Legacy`, LowSpec-минимумы, `Auto`, `PowerSaving`, клампы, разбор `--preset`, `Describe`, ручные ползунки, детерминизм. |
| Проверка | `dotnet build` 0/0; unit 3120, integration 42 зелёные; headless smoke полёта (обычный / `DARKSPACE_LOW_SPEC=1` / `-- --preset=potato`) exit 0; стенд gl_compatibility/ANGLE 640×480: кадры Potato/Гадалка/High/DPT/LowSpec в O- и P-полосах, замеры draw calls/primitives/process_ms и звёзд; горячее переключение; временные `zz_*` удалены, `.local/qa` не тронут. |

---

## 8. Поверхность планеты (`SurfaceWorldView`) — world-quality, 2026-12-19

Раньше поверхность не читала настройки: участок всегда строился с 60/34 сегментами рельефа,
26/11 облаками, 96/30 частицами осадков и включёнными тенями 140 м. Теперь при сборке участка
`SystemFlightView.Surface.cs` передаёт `SurfaceQualityPlan.From(SeamlessQuality)`:

| Настройка | Что меняет на поверхности |
|---|---|
| `LandLod` + `TerrainDetail` | Число сегментов сетки рельефа (High School 60, Potato 32, Quantum 71; LowSpec-пол 34). |
| `Particles` + `AtmosphereQuality` | Целевое число облачных блобов (26 / 12 / 32; LowSpec-пол 11) и базовое число частиц осадков (96 / 64 / 96; LowSpec-пол 30). Погода по-прежнему уменьшает их по покрытию/интенсивности. |
| `Shadows` | Включение карты теней и дальность (0 / 70 / 140 / 210 м) для ортогонального каскада солнца поверхности. |
| `PowerSaving` | Облака и осадки обновляются через кадр (чистая визуальная анимация, симуляция не затрагивается). |

Горячая смена пресета в паузе обновляет тени/`low_spec`/троттлинг сразу (`ApplyQuality`), а сетка
рельефа и число облаков — при следующей посадке/пересборке площадки (иначе пришлось бы ломать
прогулку игрока). High School = прежние константы, golden-снимок симуляции не меняется. Подробности
и формулы — `docs/surface-world-quality.md`, тесты — `tests/UnitTests/SurfaceQualityPlanTests.cs`.