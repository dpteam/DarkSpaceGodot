# Dark Space — слой карты «Аттракторы»: Phase 1 (ядро + слой карты + UI)

**Дата:** 2026-12-17
**Движок:** Godot 4.7.1 stable (.NET) / C# 12 / .NET 8, логический кадр 640×480 (PS1-постпроцесс).
**Ветка:** `zz/attractors` (от `5cb3b3d`).
**Статус:** Phase 1 реализована как автономный детерминированный модуль `src/Core/Attractors/**`
(namespace `DarkSpace.Core.Attractors`) + аддитивная интеграция слоя в `MapUx`/`UniverseMapPanel`
+ правило платиновой ачивки в `Rewards` + мост в бесшовный мир `AttractorSeamless` (`src/Core/Seamless/**`).
`WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`,
golden, `src/Core/Simulation/**`, `SaveGame`, `GalaxyData`, `UniverseMap` (пространство обычных
галактик 1…256), `MainMenu*`, `SettingsPanel*`, `Tts*`, `StationHub*`, `README.md`, `MEMORY.md`,
`ROADMAP.md`, `docs/README.md` **не изменялись**. Внешних ассетов нет — вся графика процедурная.

---

## 1. Лор и концепция

Аттракторы — это **гиперскопления гравитационных аномалий**, «инвертированные галактики»,
которые не отображаются как обычные галактики и не лежат на карте мироздания Phase 0.
Их ровно столько же, сколько обычных галактик: **256 мест с индексами от −1 до −256**,
зеркально соответствующих галактикам от 1 до 256. Чем глубже минус, тем опаснее, тем выше
требуемый уровень Архитектора и тем абсурднее физика внутри.

- Внутри — вывернутые рукава (анти-спирали), гравитационные воронки, разломы и эхо-решётки.
- Это территория **только хардкорных спидраннеров с уровнем развития Архитектора**: без
  допуска вход закрыт, а рекорды и необязательные ачивки считаются только в хардкоре.
- В **креативе/песочнице** гейт снимается, но намеренно «непонятно, что вообще там за жесть
  происходит»: детерминированные глючные описания, эффекты и предупреждения, безопасные для сейвов.
- Обычные галактики 1…256 и их карта не затронуты: слой Аттракторов — отдельный провайдер
  и отдельный фильтр, выключенный по умолчанию.

---

## 2. Инвертированные галактики −1…−256

### 2.1. Индексы и сиды

- `AttractorIndex` — знаковая модель: положительный `Ordinal` 1…256 ↔ `Signed` −1…−256,
  `Id = "attractor:-N"`, `TryParse` принимает `-37`, `37`, `attractor:-37`, `аттрактор:-37`.
  Обычные id `UniverseNodeId` (например, `u/c0/g0/x0`) не пересекаются с `attractor:-N`.
- `AttractorSeeds` — изолированные сиды: `Root(worldSeed) = Combine(worldSeed, "attractors")`,
  `Node = Combine(Root, "attractor-node", N)`, плюс `Name`, `Anomalies`, `Creative`, `Layer`.
  Они не совпадают с сидами `galaxy`/`galaxy-anchor` и не трогают порядок вызовов RNG легаси-генераторов.
- `AttractorGenerator.Generate(worldSeed, signedIndex)` детерминирован только от `(worldSeed, отрицательный индекс)`:
  - процедурное имя и лор (шаблоны с именем);
  - тип гиперскопления `AttractorHyperclusterKind` (8 типов: воронка, зеркальная спираль, разлом,
    коллапс ядра, эхо-решётка, приливный жёлоб, тёмное течение, плачущая пустота);
  - опасность 1…10 и полоса `AttractorDangerBand` (нестабильно / опасно / смертельно / бездна / сингулярно);
  - 2–5 различных типов аномалий из каталога (растёт с глубиной);
  - координаты `X/Y/Z` (св. лет), сектор `A-01…P-16` (кольца по 16 узлов);
  - палитра `#RRGGBB` (основной и акцентный цвет), число рукавов, сила воронки, тяжесть разлома;
  - `AppearsAsNormalGalaxy = false`, `RiskEstimate`, `InvertedTraits`, `MinArchitectLevel`.
- `AttractorLayer` — провайдер слоя карты: 256 узлов, `FindBySigned/FindByOrdinal`, `Neighbors`
  (симметричные: сосед ±1, пара в блоке из 16, зеркальный `257-N`, отсортированы), `Search` (индекс,
  id, имя, тип, аномалия; префикс `аттрактор:`/`attractor:`), `Filter` (опасность, тип, аномалия,
  диапазон ординалов, запрос).

### 2.2. Каталог аномалий и опасностей (`AttractorAnomalyCatalog`)

14 типов-**данных** (не физика симуляции): гравитационный колодец, инвертированные орбиты,
струнная буря, зеркальная физика, узел пространства-времени, тёмное течение, приливные жернова,
эхо-разлом, сингулярное гроздье, гравитационная линза-обманка, обратный горизонт, пылевой шёпот,
периодический сдвиг массы, компасная ересь.

У каждого типа: `GravityShear`, `TimeDilation`, `HullStressPerSecond`, `FuelDrainPerSecond`,
`SensorNoise`, `Risk` (0…1), диапазон награды в кредитах, `AttractorLootRarity` (обычное…аномальное),
таблица лута `AttractorLootEntry` (itemId, название, редкость, шанс, количество), креативное
предупреждение и спидраннерский твист. `RollReward(seed, def)` и `FormatRewardRange(def)` детерминированы.

### 2.3. Испытания и рекорды спидраннеров

- `AttractorRunResult` — итог захода: индекс, время, смерти, достигнутая глубина, лут, очищенные
  аномалии, режим (`Hardcore`/`Creative`), завершённость; `Clamped()` прижимает значения.
- `AttractorSpeedrunRules.Evaluate(result)` — хардкорный контур: рекорды и ачивки идут только в
  хардкоре и только за завершённые заходы; креатив принимается как безопасный, но рекордов не даёт.
  Модификаторы контура перечислены в `AttractorSpeedrunRules.Modifiers` (без автосейва внутри,
  без масштабирования сложности, смерть обнуляет заход без смертей и т.п.).
- `AttractorRecordData` — лучший время/без смертей/глубина/попытки/смерти/лут по каждому Аттрактору.

---

## 3. Доступ «уровень Архитектора» (`ArchitectGate`)

- `ArchitectProgress`: `DevelopmentLevel` 0…10, `HasArchitectLicense`, `ResearchPoints`,
  `ClearedAttractors`, `DeepestDepth`; `Clamped()` и `CopyFrom`.
- `ArchitectGate.RequiredLevel(signedIndex)`: −1…−16 → 1, −17…−64 → 3, −65…−128 → 5,
  −129…−192 → 7, −193…−256 → 10. `RequiredTech` — ранг Архитектора I…V.
- `ArchitectGate.EntryCostCredits = 100 + ordinal·10` очков Архитектора;
  `MaxDepthSigned(level)`: 0 → 0, 1–2 → −16, 3–4 → −64, 5–6 → −128, 7–9 → −192, 10 → −256.
- `ArchitectGate.Evaluate(progress, signedIndex, creativeMode)`:
  - без лицензии — `ArchitectLicenseMissing`; уровень 0 — `ArchitectLevelTooLow`;
    глубина выше уровня — `DepthLocked`; не хватает очков — `ResearchPointsInsufficient`;
    индекс вне диапазона — `InvalidIndex`;
  - с допуском — `Allowed = true`, сообщение «ДОПУСК…», предупреждение
    `ХАРДКОР · уровень Архитектора · рекорды и ачивки только без смертей`;
  - в креативе — гейт снят (`IsCreativeOverride = true`), предупреждение
    `КРЕАТИВ: гейт Архитектора снят · поведение хаотично · рекорды и ачивки не начисляются`.
- `AttractorRouteEstimator.Estimate(node, progress, creativeMode)` — оценка маршрута/риска/прыжков/ETA
  и предупреждение для карточки и футера (мир не меняется, UI только читает и показывает).

---

## 4. Креатив/песочница: намеренный хаос

- `AttractorMode.Creative` — флаг режима в состоянии (`AttractorSaveState.SetCreativeMode`).
- `AttractorCreativeChaos.Sample(worldSeed, signedIndex, step)` детерминированно (отдельный сид
  `AttractorSeeds.Creative`) выдаёт глючные заголовок, описание, эффект, предупреждение,
  степень хаоса 0…3 и код глитча; `IsSafeForSaves` всегда `true`.
- `AttractorCreativePolicy`: `SaveSafe = true`, `CountsForRecords = false`,
  `CountsForAchievements = false`, `BypassesArchitectGate = true`, баннер
  «КРЕАТИВ · АТТРАКТОРЫ: непонятно, что за жесть происходит».
- Креативные заходы не меняют рекорды, лут, глубину, прогресс и ачивки (проверено тестом);
  состояние с `Mode = Creative` корректно сохраняется и восстанавливается.

---

## 4.1. Бесшовный мир (Seamless World, AGENT.md §3.2)

По обязательному правилу «вся игра — один непрерывный мир» Аттракторы спроектированы не как
отдельные сцены/уровни, а как **детерминированные данные + якоря + LOD + стриминг по бюджету**:

- **Якоря:** `AttractorSeamless.AnchorId(signedIndex) = WorldAnchorId.FromStableKey("attractor:-N")` —
  стабильный 64-битный якорь без `Guid`; 256 уникальных якорей, `AnchorKind.Exotic`, родитель —
  системный корень `WorldAnchorGraph`. `AttractorSeamless.Transform(node)` переводит координаты
  Аттрактора в а.е. (`AuPerLightYear = 63241.077`, IAU) для floating origin/иерархии якорей.
- **LOD:** `AttractorSeamless.CreateLodPolicy()` / `EvaluateLod(node, distanceLy, lodDetailScale)`
  используют `SeamlessLodClass.Exotic` с межзвёздными порогами в а.е. (`LodThresholdsAu`,
  `MaxLodDistanceAu = 3e10`), непрерывную детализацию и отсечение за максимумом; LowSpec передаёт
  `lodDetailScale = 0.5` (раньше упрощает/отсекает).
- **Стриминг:** `AttractorSeamless.CreateStreamingSetup(layer)` строит `WorldAnchorGraph` +
  `SeamlessStreamingPlanner`, регистрирует 256 `SeamlessStreamTarget` (класс Exotic, радиус,
  важность от опасности, 1 чанк, треугольники/память от опасности) и даёт `PlanFrame(...)` —
  детерминированный план «что сгенерировать/обновить/выгрузить» через существующий планировщик
  `src/Core/Seamless/**` (очередь, кеш резидентов, вытеснение по LOD/дистанции/бюджету).
- **Бюджеты LowSpec:** `AttractorSeamlessBudget.Default` (≤ 4 объекта/кадра, кеш 48, 4 000 треуг.,
  16 МиБ кеша) и `LowSpec` (≤ 2 объекта/кадра, кеш 16, 1 200 треуг., 4 МиБ кеша, `LodDetailScale = 0.5`);
  `Clamp(source, lowSpec)` приводит произвольный `SeamlessStreamingBudget` к безопасным пределам.
- **Без новых сцен/загрузок/телепортов:** в `src/Core/Attractors/**` нет `ChangeScene`/`Teleport`/
  `LoadingScreen`/`SceneTree` (проверяется тестом). Панель `UniverseMapPanel` — существующий
  legacy-оверлей карты (не новая сцена), она только читает данные/якоря и показывает карточку;
  выбор Аттрактора не меняет сцену и не перемещает корабль. Реальный вход/переходы в симуляции —
  следующая фаза, через команды мира и бесшовные якоря, без подмены сцен.
- **Сеть/детерминизм:** якоря, сиды, LOD и план стриминга детерминированы от `(worldSeed, индекс,
  время/кадр)` — сетевые сущности смогут синхронизироваться в этой же иерархии без отдельного тика.

---

## 5. Состояние и сохранение (`AttractorSaveState`)

- JSON schema 1, camelCase, инвариантная культура (`AttractorJson`), `Newtonsoft.Json`.
- Поля: `schemaVersion`, `worldSeed`, `mode`, прогресс Архитектора
  (`architectLevel`, `hasArchitectLicense`, `researchPoints`, `clearedAttractors`, `deepestDepth`),
  `visitedIndices` (знаковые, сортировка от −1 к −256), `discoveredAnomalyIds`,
  `records[]`, `totalLootCredits`, `creativeStep`, `unlockedAchievementIds`.
- API: `ToJson()`, `FromJson(json)`, `TryFromJson(json, out state)`, `Clamped()`,
  `Normalize(worldSeed, out AttractorStateReport)`, `SubmitRun(result)`, `RefreshAchievements()`,
  `RecordVisit`, `RecordDiscoveredAnomaly`, `SetCreativeMode`, `Get/SetArchitectProgress`.
- Лимиты: 256 посещений, 512 записей рекордов, 64 аномалии, 64 ачивки; глубина [−256; 0],
  время [0; 86400] с, кредиты [0; 1e12], уровни [0; 10].
- Битые данные: пустой/битый JSON/null/схема новее 1 → `InvalidDataException` у `FromJson`,
  `false` у `TryFromJson`; `Normalize` отбрасывает неизвестные индексы/аномалии/дубликаты,
  чинит режим/счётчики/записи, привязывает `worldSeed`, возвращает отчёт `AttractorStateReport`.
- Запрещённые API в `src/Core/Attractors/**` отсутствуют (проверяется unit-тестом): нет
  `DateTime.Now/UtcNow`, `DateTimeOffset`, `System.Random`, `Guid.NewGuid`, `GetHashCode`,
  `HashCode.Combine`, `Godot`, `Console.WriteLine`.

---

## 6. Слой карты «Аттракторы» и UI

### 6.1. Фильтр и настройки

- В `MapUxFilter` добавлен бит `MapUxFilter.Attractors = 1 << 13`, входящий в `WithData`/`All`,
  но **не** в `Default` и **не** в основной каталог `MapUxFilters.Catalog` (13 строк сохранены).
  Отдельное описание — `MapUxFilters.AttractorsInfo` («аттракторы», данные, заметка про −1…−256 и хардкор).
- `MapUxFilters.Toggle/Sanitize/Find/HasData/CountEnabled` работают с новым битом; `ToLayers`
  не меняет слои `UniverseMapNavigator` (слой рисуется отдельным провайдером поверх карты).
- `MapUxPreferences` (JSON `user://universe_map_ux.json`) сохраняет фильтр Аттракторов.

### 6.2. Панель `UniverseMapPanel` (аддитивно)

- **Список слоёв:** 14-я строка «аттракторы» (`[ ] G аттракторы`) в панели `Tab`/`Y`/`≡`;
  мышь/тач/клавиатура/геймпад работают с ней как с остальными строками. `G` — быстрое включение/выключение слоя.
- **Карта:** при включённом фильтре рисуются 256 инвертированных галактик (отдельная проекция
  от собственного слоя координат): цвет из палитры узла, анти-спиральная дуга, разлом, свечение
  выбранного, туман неизвестности для неисследованных (фильтр «неизвестное»), глитч-смещение и
  розовая дуга в креативе, подпись «⊘ −N Имя» у выбранного. Обычные галактики и их маршруты не меняются.
- **Выбор:** клик/тап по маркеру Аттрактора; подсветка и карточка. `Enter` при выбранном Аттракторе
  показывает допуск/отказ/риск/предупреждение (без планирования обычного маршрута).
- **Поиск (`/`):** к обычным результатам добавляются до 4 Аттракторов по `-N`, `N`,
  `attractor:-N`, имени, типу гиперскопления или аномалии; выбор `↑/↓`/`Tab`, `Enter` включает слой
  и выбирает Аттрактор.
- **Карточка объекта:** `AttractorCardBuilder.Build(node, state, creativeMode)` собирает
  `MapUxCard` с секциями:
  - «АТТРАКТОР» — индекс −N, тип и вывернутые признаки, опасность N/10 и полоса, сектор/координаты,
    статус (не исследовано / посещён / посещён · рекорд есть), режим
    «ХАРДКОР · уровень Архитектора» (или «ВХОД ЗАКРЫТ», или креатив-баннер);
  - «АНОМАЛИИ» — количество, до 3 названий, лут/редкость;
  - «ДОСТУП» — допуск/ОТКАЗ с причиной, требуемый уровень и ранг, стоимость входа и глубина,
    риск/прыжки/ETA, сообщение маршрута, хаос-предупреждение в креативе;
  - «КРЕАТИВ-ХАОС» (только креатив) — глючный заголовок, что тут происходит, эффект,
    строка безопасности «сейв в порядке · рекорды и ачивки отключены»;
  - «РЕКОРДЫ» — лучшее время, без смертей, глубина, попытки/смерти, лут;
  - «НАГРАДЫ» — диапазон кредитов, редкость, спидраннерский твист, предметы лута.
- **Креатив:** клавиша `V` (или `SetCreativeMode(true)`) переключает режим; в футере/карте
  показываются хаотичные предупреждения, гейт снят.
- **Публичный API панели (новое):** `Attractors`, `SelectedAttractorIndex`, `AttractorCreativeMode`,
  `AttractorState`, `SetArchitectProgress(ArchitectProgress)`, `SetAttractorState(AttractorSaveState?)`,
  `SetCreativeMode(bool)`, `EnsureAttractorLayer()`, `SelectAttractor(int signedIndex)`.
  Прежние `Open/OpenDemo/Close/ProcessInput/RequestClose/...` сохранены.
- **Справка:** легенда и подсказки дополнены строкой про `⊘ аттрактор`, `G` и `V`.
- Ввод, закладки, маршруты, история, мини-обзор, геймпад и тач Phase 1 UX сохранены.

---

## 7. Ачивки и правило платины «Архитектор»

- В `AchievementDefinition` добавлен **опциональный** параметр `IsOptional = false` (в конец
  позиционного record, существующие 43 записи и JSON/сейвы не ломаются) и вычисляемое
  `CountsTowardPlatinum => !IsOptional`.
- Категория `AchievementCategory` **не менялась** (7 значений, все покрыты основным каталогом):
  необязательные ачивки Аттракторов используют `AchievementCategory.Exploration` и отдельный
  каталог, чтобы не ломать существующие тесты/вкладки. Основной каталог `AchievementCatalog`
  по-прежнему содержит **43** достижения, `RewardCatalog.Count == 43`,
  `AchievementText.Categories.Count == 7`.
- **Необязательные ачивки Аттракторов** — отдельный `AttractorAchievementCatalog` (8 записей,
  все `IsOptional = true`, своя `Validate()` и `Evaluate(state)`):
  `attr_first_negative` «Первый шаг в минус», `attr_depth_100` «Глубина −100»,
  `attr_depth_256` «−256: Наизнанку», `attr_no_death` «Без единой смерти»,
  `attr_speedrun` «Спидран в минус» (≤ 120 с), `attr_anomalies_10` «Коллекционер жести»,
  `attr_expedition_16` «Экспедиция в минус», `attr_loot_5000` «Лут из-под горизонта».
  Награды косметические, id с префиксами `title_attr_*`/`frame_attr_*`/`record_attr_*`.
- **Платина** — `PlatinumCompletion` (namespace `DarkSpace.Core.Rewards`):
  - `PlatinumCompletion.PlatinumTitle` = **«Архитектор — получить все основные ачивки»**,
    `PlatinumDefinition` — определение-правило (`IsOptional = false`, валидно).
  - `RequiredDefinitions(extra)` — все не-optional определения основного каталога (+ не-optional из `extra`).
  - `Evaluate(unlockedIds, extraDefinitions)` → `PlatinumProgress` (`IsUnlocked`, `RequiredCount`,
    `UnlockedRequiredCount`, `MissingIds`, `OptionalIgnoredCount`): платина получена, когда открыты
    все основные ачивки; необязательные Аттракторы **не требуются** и не мешают.
  - `IsComplete`, `IsRequired`, `WithPlatinumIfComplete` (добавляет `architect_platinum`, если все
    основные открыты).
- `AttractorSaveState.RefreshAchievements()` / `SubmitRun()` начисляют необязательные ачивки
  только за хардкорные заходы и хранят их id в `unlockedAchievementIds`.

---

## 8. Файлы

| Файл | Назначение |
|---|---|
| `src/Core/Attractors/AttractorEnums.cs` | Перечисления типов гиперскоплений, аномалий, опасности, редкости, режима, причин отказа, условий ачивок и категорий спидраннера. |
| `src/Core/Attractors/AttractorIndex.cs` | `AttractorIndex` (1…256 ↔ −1…−256, `attractor:-N`, `TryParse`) и `AttractorSeeds`. |
| `src/Core/Attractors/AttractorAnomalyCatalog.cs` | 14 типов аномалий как данных, лут, риск, награды, `RollReward`, форматирование. |
| `src/Core/Attractors/AttractorGenerator.cs` | `AttractorNode`, `AttractorGenerator`, `AttractorLayer`, `AttractorLayerFilter`, `AttractorSearchResult`. |
| `src/Core/Attractors/AttractorGameplay.cs` | `ArchitectProgress`, `ArchitectGate`, `AttractorRouteEstimator`, `AttractorRunResult`, `AttractorSpeedrunRules`. |
| `src/Core/Attractors/AttractorCreativeChaos.cs` | `AttractorCreativePolicy`, `CreativeChaosSample`, `AttractorCreativeChaos`. |
| `src/Core/Attractors/AttractorSaveState.cs` | JSON-состояние schema 1, `AttractorRecordData`, `AttractorStateReport`, `Normalize/Clamped/TryFromJson`, `SubmitRun`. |
| `src/Core/Attractors/AttractorJson.cs` | Настройки JSON (camelCase, invariant, без TypeNameHandling). |
| `src/Core/Attractors/AttractorAchievementCatalog.cs` | 8 необязательных ачивок Аттракторов, правила и оценка по состоянию. |
| `src/Core/Attractors/AttractorCard.cs` | `AttractorCardBuilder` — карточка Аттрактора `MapUxCard` (хардкор/отказ/креатив/рекорды/награды). |
| `src/Core/Attractors/AttractorSeamless.cs` | Мост в бесшовный мир: `WorldAnchorId`, `WorldTransform` в а.е., `SeamlessStreamTarget`/LOD Exotic, `AttractorSeamlessBudget` (Default/LowSpec), `AttractorStreamingSetup.PlanFrame`. |
| `src/Core/Rewards/AchievementDefinition.cs` | Аддитивно: `IsOptional = false`, `CountsTowardPlatinum`. |
| `src/Core/Rewards/RewardEnums.cs` | Не изменялся (категории основного каталога сохранены). |
| `src/Core/Rewards/AchievementText.cs` | Не изменялся (вкладки/названия основного каталога сохранены). |
| `src/Core/Rewards/PlatinumCompletion.cs` | Новый: правило платины «Архитектор — получить все основные ачивки». |
| `src/Core/MapUx/MapUxFilters.cs` | Аддитивно: `MapUxFilter.Attractors`, `AttractorsInfo`, учёт в `WithData/Find`. |
| `src/UI/Menus/UniverseMapPanel.cs` | Аддитивно: слой/состояние Аттракторов, 14-я строка слоёв, поиск, выбор, `G`/`V`, API. |
| `src/UI/Menus/UniverseMapPanel.Render.cs` | Аддитивно: отрисовка инвертированных галактик, карточка, поисковая выдача, справка. |
| `tests/UnitTests/AttractorsCoreTests.cs` | Индексы, сиды, детерминизм, генерация, каталог, слой, поиск, фильтр, запрещённые API. |
| `tests/UnitTests/AttractorsGameplayTests.cs` | Гейт/уровни/отказы, прогресс, маршрут, спидран, креатив, JSON/битые/клампы, ачивки и платина. |
| `tests/UnitTests/AttractorsMapUxTests.cs` | Фильтр слоя, настройки, карточка (отказ/допуск/креатив/рекорды/награды), хаос, координаты, раздельность с `UniverseMap`, сквозной сценарий. |
| `tests/UnitTests/AttractorsSeamlessTests.cs` | Якоря/трансформы в а.е., LOD Exotic, цели стриминга, 256 якорей в графе, детерминизм `PlanFrame` и бюджеты, LowSpec, отсутствие сцен/телепортов. |
| `docs/attractors-phase1.md` | Этот документ. |

Итого новых тест-кейсов: **90** (с учётом `[Theory]`; `dotnet test --filter Attractors`).

---

## 9. Что НЕ входит в Phase 1 (следующие фазы)

- **Реальная физика и переходы в симуляции:** `WorldSimulation`, команды прыжка/входа в Аттрактор,
  `SimulationSnapshot`, `SnapshotDigest`, golden-хэши, сейвы `SaveGame`, сеть — не менялись.
  Эффекты аномалий пока данные/оценки для карточки и маршрута, не тики мира.
- **Интеграция с основным экраном достижений:** необязательные ачивки доступны через
  `AttractorAchievementCatalog`/`AttractorSaveState`, но вкладка «Аттракторы» в `AchievementPanel`
  и `AchievementService` не добавлялась (чтобы не менять 43-записный каталог и его UI/тесты).
- **Сохранение `AttractorSaveState` в `SaveGame`/профиль:** API `ToJson/FromJson/TryFromJson/Normalize`
  готово; файловый стор и миграции — отдельная фаза.
- **Точные координаты и связи на общей карте:** слой рисуется собственной проекцией; общий
  пространственный индекс с `UniverseMap` и маршруты между слоями не строились.
- **Подключение Аттракторов к бесшовному рантайму:** мост `AttractorSeamless` (якоря/LOD/стриминг)
  готов и покрыт тестами, но `SeamlessFlightRig`/`SeamlessStreamingPlanner` в игре ещё не вызывает
  его автоматически; подключение стриминга и визуала экзотических объектов — следующая фаза.
- **Закладки Аттракторов:** `MapUxPreferences` по-прежнему валидирует только id `UniverseNodeId`.
- **Визуальный прогон Godot:** бинарник движка в окружении не запускался; вёрстка проверена
  компиляцией и юнит-тестами ядра.

---

## 10. Риски и LowSpec

- **Производительность отрисовки:** при включённом слое каждый кадр рисуются до 256 маркеров
  (круги/дуги/разломы), плюс существующие узлы/рёбра/фон. Всё процедурное, без ассетов; на слабых
  машинах слой по умолчанию выключен, `G`/фильтр мгновенно снимают нагрузку. Для LowSpec-пресета
  в следующих фазах можно уменьшить детализацию дуг/разлома и частоту анимации; для стриминга уже
  предусмотрены `AttractorSeamlessBudget.LowSpec` (≤ 2 объекта/кадра, кеш 16, `LodDetailScale = 0.5`).
- **Карточка:** секции идут в порядке «АТТРАКТОР → АНОМАЛИИ → ДОСТУП → КРЕАТИВ-ХАОС → РЕКОРДЫ →
  НАГРАДЫ»; при нехватке высоты 372 px нижние секции обрезаются по `bottom` (ключевые допуск и
  опасность всегда видны сверху).
- **UI не мутирует мир:** `UniverseMapPanel` только читает `AttractorLayer`/состояние и показывает
  статусы; `SetArchitectProgress/SetAttractorState` — точки интеграции для будущего хоста.
- **Детерминизм и golden:** `src/Core/Simulation/**`, снимок, digest и golden не затронуты;
  ядро Аттракторов детерминировано (без времени/`System.Random`/`Guid`/`GetHashCode`), креатив-хаос
  зависит только от `(worldSeed, signedIndex, step)` и помечен безопасным для сейвов.
- **Платина:** `AchievementDefinition` расширен опциональным параметром в конец record; JSON
  достижений не сериализует определения, существующие 43 записи и тесты (счётчики 43/7) не изменены.
- **Случайность имён:** процедурные имена могут повторяться у разных узлов; идентификация — всегда
  по знаковому индексу/id `attractor:-N`.
