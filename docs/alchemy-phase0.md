# Dark Space — алхимия и процедурные ресурсы: Phase 0 (детерминированное ядро)

**Дата:** 2026-12-16
**Статус:** Phase 0 реализована изолированно в `src/Core/Alchemy/**` (namespace `DarkSpace.Core.Alchemy`).
В `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden-снимки, сеть, UI, `SaveGame`, экономику,
инвентарь, крафт и генераторы существующих миров **не интегрирована**; существующие файлы проекта не изменялись.
**Основание:** `ROADMAP.md` («Идеи из старого прототипа DarkSpace» → «Алхимия и процедурные ресурсы»),
`AGENT.md`, `docs/chemistry-radiation-phase0.md` (настоящая химия уже есть и остаётся источником истины),
`docs/inventory-phase0.md`, `docs/inventory-survival-plan.md`, `docs/planets-extra-phase0.md`,
`docs/curiosities-integration.md`, `src/Core/Inventory/BiomeResources.cs`, `src/Core/Utils/DeterministicRandom.cs`,
`src/Core/Utils/SeedHelper.cs`.
**Область изменений:** только новые файлы `src/Core/Alchemy/*.cs`, `tests/UnitTests/Alchemy*Tests.cs`,
`tests/UnitTests/AlchemyTestKit.cs` и этот документ.

---

## 1. Назначение и границы

Алхимия — **дополнительный игровой слой поверх настоящей химии**, а не её замена:

- `src/Core/Chemistry/**` моделирует физику и химию (элементы, изотопы, реакции, радиацию, защиту);
  это источник истины о веществе и его поведении в мире.
- `src/Core/Alchemy/**` моделирует **игровую метафизику** — «первоэлементы», правила сочетания, школы,
  эксперименты и процедурные ресурсы (эссенции, соли, сплавы, кристаллы), которые нельзя получить
  напрямую из периодической таблицы.

Связь двух слоёв закладывается через данные и множители (плотность, температура, теги, совместимость с
предметами), но модуль не вызывает химический движок и не меняет его состояние.

Phase 0 даёт чистое детерминированное ядро для будущих фаз:

1. **Первоэлементы** — каталог из 12 стихий (Air/Earth/Fire/Water/Aether + Metal/Wood/Ice/Light/Void/Time/Lightning)
   со свойствами (стихия, температура, плотность, энергия, чистота, теги, сид/имя/символ/цвет) и полная
   детерминированная таблица сочетаний (все 78 неупорядоченных пар, включая пары одинаковых стихий).
2. **Правила и рецепты** — 20 правил `A + B → C` с условиями (температура/давление/катализатор/энергия/
   чистота/школа), риском, взрывом и побочными эффектами; 10 именованных рецептов, покрывающих редукцию,
   очистку, разложение, синтез, трансмутацию и резонанс.
3. **Процедурные ресурсы** — генератор уникальных ресурсов от `(worldSeed, seed)`: состав из 2–3 стихий,
   русское имя из двух названий стихий, школа, редкость, форма, теги, эффекты, ценность, цвет,
   происхождение (планета/биом/руины/артефакт/космос/лаборатория), данные совместимости с крафтом и инвентарём.
4. **Состояние и JSON** — `AlchemyState`/`AlchemySaveState` со схемой 1, строгой проверкой данных, клампами
   и сортировкой; `AlchemyResourceSnapshot` — стабильный снимок для UI/сети/сейва.
5. **Типизированные ошибки** — `AlchemyErrorCode` в результатах и `AlchemyException` для контрактных нарушений.

**Намеренно НЕ входит в Phase 0:**

- Интеграция в `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden-сценарии, сейв `SaveGame`, сеть.
- UI/крафт/инвентарь/экономика: ресурсы не выдаются игроку, не продаются и не крафтятся.
- Изменение настоящей химии, радиации, выживания, скафандра, генераторов планет/предметов/оружия.
- Модель алхимических фракций, школ как репутации, лабораторий и NPC-алхимиков.
- Визуал и звук (свечение, дым, взрывы): ядро отдаёт только данные и результат.

---

## 2. Файлы и типы

| Файл | Основные публичные типы |
|---|---|
| `AlchemyEnums.cs` | `AlchemyElement`, `ElementTag` (флаги), `AlchemySchool`, `AlchemyOutcome`, `AlchemyForm`, `AlchemyOrigin`, `AlchemyRarity`, `AlchemyEffectKind`, `AlchemyErrorCode` |
| `AlchemyLimits.cs` | лимиты, клампы (`Clamp01/Temperature/Pressure/Value/Density`), константы единиц и строк |
| `AlchemySeeds.cs` | `AlchemyDomain`, `AlchemySeeds` (`Root`, `For`, `BasisPoints`, `Mix`, `ContentVersion`, `RulesetVersion`) |
| `AlchemyExceptions.cs` | `AlchemyException` |
| `ElementDefinitions.cs` | `ElementDef`, `ElementCombination` |
| `ElementCatalog.cs` | `ElementCatalog` (12 стихий, поиск, таблица сочетаний 78 записей) |
| `AlchemyRule.cs` | `AlchemyRule` |
| `AlchemyEnvironment.cs` | `AlchemyEnvironment` (окружение опыта, клампы, катализатор) |
| `AlchemyResult.cs` | `AlchemyResult` |
| `AlchemyRuleCatalog.cs` | `AlchemyRuleCatalog` (20 правил, `FindById`, `FindForPair`, `BySchool`) |
| `AlchemyRecipe.cs` | `AlchemyIngredient`, `AlchemyRecipe` |
| `AlchemyRecipeCatalog.cs` | `AlchemyRecipeCatalog` (10 рецептов) |
| `AlchemyEngine.cs` | `AlchemyEngine` (`CheckConditions`, `Evaluate`, `Craft`) |
| `ProceduralResource.cs` | `AlchemyEffect`, `ProceduralResource` |
| `AlchemyResourceSnapshot.cs` | `AlchemyResourceSnapshot` |
| `AlchemyGenerationOptions.cs` | `AlchemyGenerationOptions` |
| `AlchemyResourceCatalog.cs` | `AlchemyOriginProfile`, `AlchemyEffectDefinition`, `AlchemyResourceCatalog` (происхождение, биомы, редкость, эффекты, совместимость) |
| `AlchemyNameGenerator.cs` | `AlchemyNameGenerator` |
| `ProceduralResourceGenerator.cs` | `ProceduralResourceGenerator` (`Generate`, `GenerateBatch`, `CreateSlug`) |
| `AlchemyState.cs` | `AlchemyState` |
| `AlchemySaveState.cs` | `AlchemySaveState`, `AlchemyResourceSave`, `AlchemyEffectSave`, `AlchemyStackSave` |
| `AlchemyJson.cs` | `AlchemyJson` |

Все публичные члены снабжены русской XML-документацией; nullable включён. В `src/Core/Alchemy/**` нет
`System.Random`, `DateTime`, `Guid`, `GetHashCode`, `Godot`, `Console.WriteLine`, `Thread.Sleep`, `Stopwatch`,
`Environment.TickCount`, `CultureInfo.CurrentCulture`; это проверяется тестом, а парсинг/сериализация инвариантны.

---

## 3. Сиды и детерминизм

`AlchemySeeds.Root(worldSeed) = SeedHelper.Combine(worldSeed, FNV("alchemy"), ContentVersion, RulesetVersion)`.
Тег `"alchemy"` не пересекается с legacy-генераторами (`galaxy`, `system`, `planet`, `orbit`, `curiosities`,
`stationgen`, `planets-extra`), поэтому модуль не сдвигает существующие миры, golden-снимки и сейвы.

Домены: `Resource = 1`, `Naming = 2`, `Experiment = 3`, `Origin = 4`. Назначения ресурса:
`InstanceSeed = 1`, `Identity = 2`, `Name = 3`, `Effects = 4`; для опытов — `ExperimentRoll = 1`.

`For(root, domain, seed, purpose, index)` — пятикомпонентное `SeedHelper.Combine`; `BasisPoints(hash) = hash % 10000`.
Для каждого ресурса от производного сида создаётся `DeterministicRandom` (SplitMix64), и все броски идут в
фиксированном порядке. Изменение каталогов или формул требует увеличить `ContentVersion`/`RulesetVersion`.

---

## 4. Первоэлементы и сочетания

### 4.1. Каталог (12)

| Id | Имя | Символ | T, K | Плотность, кг/м³ | Энергия | Чистота | Теги | Цвет |
|---|---|---|---|---|---|---|---|---|
| `air` | Воздух | В | 293.15 | 1.225 | 0.30 | 0.80 | Volatile, Celestial | `#BFE8FF` |
| `earth` | Земля | З | 288 | 2 500 | 0.20 | 0.70 | Stable, Chthonic | `#8B6A45` |
| `fire` | Огонь | О | 1 200 | 0.3 | 0.95 | 0.60 | Volatile, Radiant | `#FF5A1F` |
| `water` | Вода | Вд | 283 | 1 000 | 0.35 | 0.85 | Stable | `#3FA9F5` |
| `aether` | Эфир | Э | 150 | 0.01 | 0.85 | 0.90 | Volatile, Celestial, Sacred | `#C9A0FF` |
| `metal` | Металл | М | 1 400 | 7 800 | 0.50 | 0.75 | Stable, Conductive | `#B8C2CC` |
| `wood` | Дерево | Д | 300 | 700 | 0.40 | 0.65 | Animate, Stable | `#5FA34A` |
| `ice` | Лёд | Л | 240 | 917 | 0.25 | 0.80 | Stable, Celestial | `#9FE8FF` |
| `light` | Свет | С | 5 800 | 0.001 | 1.00 | 0.95 | Radiant, Celestial, Sacred | `#FFF3B0` |
| `void` | Пустота | П | 2.7 | 0.0001 | 0.98 | 0.50 | Chthonic, Temporal | `#3B1F5C` |
| `time` | Время | Т | 1.0 | 0.0001 | 0.90 | 0.40 | Temporal, Sacred | `#E0C060` |
| `lightning` | Молния | Г | 9 000 | 0.01 | 0.92 | 0.55 | Volatile, Conductive, Radiant | `#9C7BFF` |

API: `AllElements`, `Find(AlchemyElement)`, `Get` (бросает `AlchemyException(UnknownElement)`), `FindById`,
`FindByName`, `TryFind`. Поиск по id — без учёта регистра и с обрезкой пробелов.

### 4.2. Таблица сочетаний (78 записей)

Полная таблица неупорядоченных пар: `AllCombinations`, `GetCombination(a, b)` (порядок не важен),
`TryGetCombination(idA, idB)`. Каждая запись — `ElementCombination(First, Second, Result, Affinity01,
IsExothermic, Note)`.

Курируемая «классика» (примеры): `Воздух + Огонь → Молния`, `Земля + Огонь → Металл`,
`Земля + Вода → Дерево`, `Огонь + Вода → Эфир`, `Свет + Пустота → Время`, `Огонь + Огонь → Свет`,
`Вода + Молния → Воздух`, `Металл + Молния → Свет`. Остальные пары выводятся детерминированно
SplitMix64-перемешиванием индексов пары (сродство 0.30–0.85), поэтому таблица полная и стабильная.

---

## 5. Правила и движок опытов

### 5.1. Каталог правил (20)

Поля правила: `Id`, `DisplayName`, `First`, `Second`, `Output`, `School`, `MinTemperatureK`, `MaxTemperatureK`
(∞ — без верхней границы), `MinPressureKPa`, `CatalystId`, `MinEnergy01`, `MinPurity01`,
`BaseSuccessChance01`, `Risk01`, `ExplosionRisk01`, `QualityBonus`, `RarityShift`, `SideEffectIds`.

| Id | Пара → результат | Школа | T, K | Катализатор | Шанс | Риск | Взрыв |
|---|---|---|---|---|---|---|---|
| `air-fire-spark` | Air + Fire → Lightning | Synthesis | 480–2 400 | `quartz-focus` | 0.72 | 0.18 | 0.02 |
| `air-water-frost` | Air + Water → Ice | Synthesis | 60–273 | — | 0.90 | 0.05 | 0 |
| `air-earth-dust` | Air + Earth → Void | Decomposition | 120–900 | — | 0.55 | 0.25 | 0.01 |
| `air-aether-halo` | Air + Aether → Light | Purification | 300–1 600 | `prism-array` | 0.60 | 0.12 | 0.02 |
| `air-metal-conduction` | Air + Metal → Lightning | Transmutation | 700–3 000 | `copper-coil` | 0.58 | 0.20 | 0.04 |
| `earth-fire-forge` | Earth + Fire → Metal | Transmutation | 900–2 600 | — | 0.70 | 0.15 | 0.03 |
| `earth-water-sprout` | Earth + Water → Wood | Synthesis | 275–340 | — | 0.85 | 0.06 | 0 |
| `earth-ice-thaw` | Earth + Ice → Water | Reduction | 273–400 | — | 0.90 | 0.04 | 0 |
| `earth-aether-geode` | Earth + Aether → Light | Purification | 500–2 000 | `prism-array` | 0.55 | 0.15 | 0.02 |
| `fire-water-aether` | Fire + Water → Aether | Reduction | 350–900 | `silver-vessel` | 0.65 | 0.10 | 0.02 |
| `fire-metal-glare` | Fire + Metal → Light | Transmutation | 1 500–4 000 | — | 0.50 | 0.25 | 0.05 |
| `fire-wood-ash` | Fire + Wood → Earth | Decomposition | 400–1 200 | — | 0.90 | 0.08 | 0 |
| `fire-ice-steam` | Fire + Ice → Water | Reduction | 273–600 | — | 0.92 | 0.03 | 0 |
| `fire-void-glimpse` | Fire + Void → Time | Resonance | 2 000–6 000 | `void-lens` | 0.35 | 0.40 | 0.10 |
| `fire-fire-star` | Fire + Fire → Light | Purification | 3 000–8 000 | — | 0.45 | 0.30 | 0.12 |
| `water-light-glow` | Water + Light → Aether | Purification | 280–900 | `prism-array` | 0.62 | 0.10 | 0.01 |
| `water-lightning-split` | Water + Lightning → Air | Decomposition | 400–1 500 | `copper-coil` | 0.60 | 0.22 | 0.06 |
| `light-void-echo` | Light + Void → Time | Resonance | 1 200–4 000 | `void-lens` | 0.40 | 0.35 | 0.08 |
| `metal-lightning-charge` | Metal + Lightning → Light | Transmutation | 800–3 500 | `copper-coil` | 0.55 | 0.20 | 0.05 |
| `time-metal-fossil` | Time + Metal → Earth | Decomposition | 200–1 200 | `hourglass` | 0.40 | 0.30 | 0 |

Каждая неупорядоченная пара встречается не более одного раза. API: `All`, `FindById`, `FindForPair(a, b)`,
`BySchool(school)`.

### 5.2. Движок `AlchemyEngine`

```csharp
AlchemyErrorCode ok = AlchemyEngine.CheckConditions(rule, environment);
AlchemyResult r = AlchemyEngine.Evaluate(rule, environment, seed);
AlchemyResult crafted = AlchemyEngine.Craft(recipe, available, environment, seed);
```

Порядок проверок фиксирован: **температура → давление → катализатор → энергия → чистота**. Отказ по условию
возвращает `AlchemyResult` с кодом и **не расходует** реагенты. Бросок всегда потребляет три значения ГПСЧ
(успех, побочный эффект, взрыв), поэтому добавление проверок не сдвигает последовательность.

Формулы Phase 0 (`temperatureFit` — близость к середине диапазона):

- `chance = clamp(Base · (0.65 + 0.20·purityFactor + 0.15·energyFactor) + 0.10·tempFit − 0.05, 0.02, 0.99)`;
- `quality = clamp(0.20 + 0.35·purity + 0.25·energy + 0.20·tempFit + QualityBonus, 0.05, 1)`.

Итог опыта (`AlchemyOutcome`): `Explosion` (давление `300 + 700·d1` кПа, эффект `blast`, выход 0),
`Success`, `PartialSuccess` (успех + побочные эффекты, качество ×0.6), `SideEffect` (провал с эффектами),
`Failure` (провал). Взрывы и провалы расходуют реагенты: опыт состоялся.

---

## 6. Рецепты

`AlchemyRecipe`: `Id`, `DisplayName`, `Description`, `School`, `RuleId`, `Ingredients` (стихии и количества),
`CatalystId`, `Min/MaxTemperatureK`, `MinPressureKPa`, `MinEnergy01`, `MinPurity01` (значения `null` —
наследуются из правила), `Difficulty01`, `OutputQuantity`, `OutputRarityShift`.

| Id | Школа | Правило | Ингредиенты | Сложность | Выход |
|---|---|---|---|---|---|
| `recipe-reduction-ember` | Reduction | `fire-ice-steam` | Fire×3, Ice×1 | 0.20 | 2 |
| `recipe-purify-halo` | Purification | `air-aether-halo` | Air×2, Aether×1 | 0.45 | 1 |
| `recipe-decompose-wood` | Decomposition | `fire-wood-ash` | Wood×3, Fire×1 | 0.15 | 3 |
| `recipe-transmute-void` | Transmutation | `light-void-echo` | Light×1, Void×2 | 0.85 | 1 |
| `recipe-synthesize-ice` | Synthesis | `air-water-frost` | Air×2, Water×2 | 0.10 | 3 |
| `recipe-transmute-metal` | Transmutation | `earth-fire-forge` | Earth×2, Fire×2 | 0.35 | 2 |
| `recipe-purify-aether` | Purification | `water-light-glow` | Water×3, Light×1 | 0.50 | 1 |
| `recipe-resonance-time` | Resonance | `fire-void-glimpse` | Fire×2, Void×2 | 0.90 | 1 |
| `recipe-decompose-air` | Decomposition | `water-lightning-split` | Water×2, Lightning×1 | 0.40 | 2 |
| `recipe-synthesis-spark` | Synthesis | `air-fire-spark` | Air×2, Fire×1 | 0.30 | 1 |

`Craft` объединяет условия правила и рецепта (берётся более строгое), снижает шанс на
`1 − 0.5·Difficulty01`, проверяет наличие ингредиентов (`MissingIngredients` без расхода), а при состоявшемся
опыте возвращает `Consumed`. `PartialSuccess` даёт половину выхода (минимум 1).

---

## 7. Процедурные ресурсы

### 7.1. Алгоритм

`ProceduralResourceGenerator.Generate(worldSeed, seed, options)` в фиксированном порядке:

1. число стихий: 2 (65 %) или 3 (35 %) — `ThreeElementChance = 0.35`;
2. взвешенный выбор стихий по происхождению и биому (предпочтительная стихия ×3, биомная ×4, обычная ×1);
3. школа (`ForcedSchool` или взвешенный выбор профиля);
4. редкость по весам профиля (`BasisPoints`), затем возможный сдвиг +1 при сродстве пары ≥ 0.80 (35 %);
5. форма по школе (`FormsForSchool`);
6. стихия-результат — `ElementCatalog.GetCombination(elements[0], elements[1])`;
7. имя (`AlchemyNameGenerator`), эффекты (`EffectsFor(школа, результат)`), теги, потенция/чистота/стабильность,
   ценность, плотность, цвет, описание;
8. `CompatibleItemId` — существующий предмет `ItemDefs` для стихии-результата, `InventoryKind = Resource`,
   `StackLimit = 50`.

`GenerateBatch(worldSeed, origin, biome, count)` (count 0..1024) и `CreateSlug(elements, id)` —
вспомогательные API; slug имеет вид `alchemy-<element>-<element>[-<element>]-<id hex 16>`.

### 7.2. Происхождение, редкость и биомы

Веса редкости (базисные пункты, сумма 10 000): Common / Uncommon / Rare / Epic / Legendary.

| Происхождение | Веса редкости | Предпочтительные стихии | Множитель ценности |
|---|---|---|---|
| `Planet` | 5000/2800/1400/600/200 | Earth, Water, Metal, Air | 1.00 |
| `Biome` | 4600/2900/1600/700/200 | Wood, Water, Earth | 1.15 |
| `Ruins` | 3200/3000/2100/1200/500 | Time, Void, Metal, Earth | 1.50 |
| `Artifact` | 1800/2700/2800/1700/1000 | Aether, Light, Time, Void | 2.00 |
| `DeepSpace` | 3800/3000/1900/900/400 | Air, Aether, Void, Light | 1.35 |
| `Laboratory` | 4200/3000/1600/800/400 | Fire, Water, Air, Metal | 1.25 |

`BiomeElements(PlanetType)` задаёт биомные предпочтения: например, `Volcanic → Fire, Earth, Metal`,
`Ice → Ice, Water, Air`, `Oceanic → Water, Wood, Earth`, `Exotic → Aether, Light, Void`,
`Radioactive → Metal, Fire, Void`. `BiomeDisplayName` даёт русское название для строки происхождения.

Формы по школам: Transmutation — Ingot/Crystal/Essence, Reduction — Liquid/Powder/Essence,
Purification — Essence/Crystal/Liquid, Decomposition — Powder/Gas/Resin, Synthesis — Resin/Crystal/Powder,
Resonance — Plasma/Essence/Gas.

### 7.3. Эффекты, ценность, цвет и совместимость

Эффекты берутся из пула школы и стихии-результата (`EffectsFor`), количество `1 + (int)rarity` (не больше 4),
сила 0..1. Виды: `EnergyRestore`, `RadiationShield`, `Healing`, `Toxicity`, `HeatResist`, `ColdResist`,
`CraftBonus`, `ValueBonus`, `Instability`, `Glow`, `TimeDilation`, `Luck`.

Формулы (документированы в коде):

- `potency = 0.50·affinity + 0.20·energy(result) + 0.30·r1`;
- `purity = avg(purity(elements)) + schoolBonus + (r2 − 0.5)·0.10`;
- `stability = 0.80 + 0.15·r3 − 0.40·instability − (Time/Void ? 0.10 : 0)`;
- `value = BaseValue(rarity) · originMultiplier · (0.60 + 0.70·potency) · (0.85 + 0.30·r4)`, обрезка до
  `[0.1; 1 000 000]` кредитов;
- `density` — смесь плотностей стихий (0.5/0.3/0.2) и результата (0.25);
- `hexColor` — взвешенная смесь цветов стихий и результата;
- `unitWeightKg = clamp(density · 0.0005, 0.05, 25)`.

Базовые ценности редкости: 14, 45, 120, 340, 950 кредитов. Теги = OR тегов всех стихий, тега школы и тегов
эффектов (свечение → Radiant, токсичность → Toxic, нестабильность → Volatile, время → Temporal).

### 7.4. Имена

`AlchemyNameGenerator.Generate(nameSeed, primary, secondary, form)` использует таблицы склонений и три шаблона:

1. прилагательное + существительное: `Водный кристалл`, `Огненный самоцвет`, `Ледяная друза`;
2. слитное сложение: `Пламекристалл`, `Криосоль`, `Пустотопыль`;
3. существительное + родительный падеж второй стихии: `Самоцвет Пустоты`, `Тинктура Огня`, `Кристалл Времени`.

Род существительного выбирает форму прилагательного; длина ограничена 64 символами; культура не влияет на
результат. Примеры для пары `Fire + Void`, форма `Crystal` (сиды 0..7): `Пламекристалл`, `Огненный самоцвет`,
`Пламенная друза`, `Огненный кристалл`, `Пламенный самоцвет`, `Самоцвет Пустоты`.

### 7.5. Примеры ресурсов

| Сид | Ресурс | Состав | Результат | Школа/редкость/форма | Ценность | Происхождение |
|---|---|---|---|---|---|---|
| `0` | `Водный кристалл` | Water, Air, Earth | Ice | Transmutation / Common / Crystal | 16 | Planet |
| `7` | `Тинктура Огня` | Earth, Fire, Time | Metal | Purification / Common / Liquid | 12.9 | Planet |
| `3` | `Землесердце` | Earth, Water | Wood | Reduction / Legendary / Essence | 1 342.6 | Ruins |

Пример JSON ресурса (`AlchemyJson.ResourceToJson`, camelCase, enum-строки, hex-id):

```json
{"id":"8f90babe5c0b891a","seed":"0000000000000000","name":"Водный кристалл",
 "slug":"alchemy-water-air-earth-8f90babe5c0b891a","elements":["water","air","earth"],
 "resultElement":"ice","school":"transmutation","rarity":"common","form":"crystal","tags":51,
 "effects":[{"kind":"coldResist","magnitude01":0.4,"text":"Защищает от холода"}],
 "unitValue":16,"densityKgPerM3":979.526,"stability01":0.918,"potency01":0.629,"purity01":0.769,
 "hexColor":"#77BAE1","origin":"planet","biome":null,
 "originDetail":"Планетарная кора и атмосфера","compatibleItemId":40,"inventoryKind":"resource",
 "unitWeightKg":0.49,"stackLimit":50,
 "description":"«Водный кристалл» — сплав, который помнит, чем был до опыта. …"}
```

---

## 8. Состояние и JSON

`AlchemyState` хранит известные ресурсы, их стеки и изученные рецепты:
`TryAddResource` (лимит `MaxStateResources = 4096`, стек до `MaxStack = 9999`, конфликт id → `DuplicateResource`),
`AddResource` (бросает `AlchemyException`), `CountOf`, `FindResource`, `TryConsume`, `TryLearnRecipe`, `Clear`,
`ToSaveState`, `FromSaveState`.

`AlchemyJson.CurrentSchemaVersion = 1`. Формат: camelCase, `System.Text.Json`, enum-строки camelCase,
hex-id (16 символов) для 64-битных значений, комментарии/висячие запятые допускаются, числа читаются из строк,
культура инвариантна.

- `ResourceToJson`/`ResourceFromJson`/`TryResourceFromJson`, `SnapshotToJson`/`SnapshotFromJson`/`TrySnapshotFromJson`.
- `StateToJson`/`StateFromJson`/`TryStateFromJson`, а также `ResourceToSave`/`ResourceFromSave` для DTO.

Схема состояния:

```json
{"schemaVersion":1,"contentVersion":1,"rulesetVersion":1,
 "resources":[/* AlchemyResourceSave … */],
 "stacks":[{"slug":"alchemy-earth-water-9573ed8d69a74e1e","count":1}],
 "knownRecipes":["recipe-transmute-metal"]}
```

Проверки при чтении: версии схемы/контента/правил; длины строк и отсутствие пробелов по краям; допустимость
перечислений; 2–3 уникальные стихии; совпадение `resultElement` с сочетанием первых двух стихий; slug,
пересчитанный из стихий и id; маска тегов; 1–4 уникальных эффекта; диапазоны числа/плотности/долей/веса/стека;
формат цвета `#RRGGBB`; существование `compatibleItemId` в `ItemDefs`; отсутствие дублей ресурсов и стеков,
ссылки стеков только на известные ресурсы, рецепты — из каталога. Нарушение → `InvalidDataException`
(или `AlchemyException(InvalidSaveData)` при работе с `AlchemyState`); `Try*` возвращает `false` без исключений.

---

## 9. Тесты и результаты

Новые тесты (xUnit, headless, без сети/Godot/системных часов/ГПСЧ):
`tests/UnitTests/Alchemy*Tests.cs` и `AlchemyTestKit.cs` — **104 тест-кейса** (94 метода `[Fact]`/`[Theory]`).

- `AlchemyElementTests` — 12 элементов, уникальность id/имён/символов/цветов, диапазоны свойств, известные
  ориентиры (энергия огня > воды, лёд холоднее огня, металл плотнее воды > воздух > пустоты), теги природы,
  поиск по id/имени с регистром и пробелами, типизированная ошибка неизвестного элемента, 78 сочетаний
  (покрытие, симметрия, диапазон сродства), курируемые пары, поиск по строкам, стабильность, сиды.
- `AlchemyRuleTests` — 20 уникальных правил и уникальных пар, диапазоны полей, все шесть школ, поиск по id/паре,
  выполнимость всех правил в оптимальном окружении, отказ по температуре/давлению/катализатору/энергии/чистоте
  и порядок проверок, детерминизм по сиду, разнообразие исходов и бросков, качество от чистоты и энергии,
  взрывы (`fire-fire-star`), безопасное правило без взрывов, побочные эффекты, клампы NaN/∞, типизированные
  ошибки и `ArgumentNullException`.
- `AlchemyRecipeTests` — 10 рецептов, валидность ссылок на правила и покрытие реагентов, все школы, поиск,
  нехватка ингредиентов без расхода, неизвестное правило, отказ по условиям без расхода, успех с расходом и
  выходом, детерминизм, снижение шанса сложностью, взрыв с расходом, сообщение, типизированные ошибки.
- `AlchemyResourceTests` — детерминизм `Generate`/`GenerateBatch`, уникальность id/slug, 2–3 уникальные стихии,
  валидность всех полей для всех происхождений, профили и суммы весов, доля трёхстихийных ресурсов, тяготение
  руин/артефактов/биомов к стихиям, строка происхождения, распределение редкости, рост ценности и числа
  эффектов с редкостью, принудительные опции, некорректные опции, совместимость с `ItemDefs`, пул эффектов
  школы, теги, round-trip снимка, агрегация силы эффектов, имя (повторяемость, разнообразие, все шаблоны,
  все элементы/формы, культура, ошибки).
- `AlchemyJsonTests` — round-trip ресурса/снимка/состояния, camelCase и enum-строки, инвариантность культуры
  (de-DE/ru-RU/fr-FR), сортировка и детерминизм состояния, `ArgumentNullException`/`InvalidDataException`,
  8 видов мусорного JSON, ~40 видов битых полей ресурса (id/seed/имя/стихии/результат/slug/теги/эффекты/числа/
  цвет/предмет/происхождение/категория), 14 видов битого состояния (версии, null-списки, дубли, неизвестные
  стеки/рецепты, количества), лимит ресурсов, скан `src/Core/Alchemy/*.cs` на запрещённые API.

**Результаты проверки:**

- `dotnet build DarkSpace.sln -v q` — 0 предупреждений, 0 ошибок.
- `dotnet test tests/UnitTests/UnitTests.csproj` — **3435/3435** пройдено (включая 104 новых `Alchemy*`).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **44/44** пройдено.

---

## 10. Что НЕ входит в Phase 0 и план встраивания

1. **Phase 1 — данные и API для лута (без снимка/golden):**
   - Шахты/биомные узлы и диковинки получают шанс выдать процедурный ресурс от `(worldSeed, seed узла)`
     с происхождением по `PlanetType`/руинам/артефактам; ресурс уходит в инвентарь как предмет-расходник
     с `Slug` в метаданных стека. Требуется согласовать с `ItemDefs` id ≥ 66 и миграцию каталога.
   - Чертежи рецептов как предметы/награды: `TryLearnRecipe` + экран крафта.
2. **Phase 2 — крафт и экономика:** рецепты `AlchemyRecipeCatalog` подключаются к `CraftingRules`
   (расход стихий-реагентов из инвентаря), цена ресурса — `UnitValue` с множителем рынка; контракты на поставку
   редких эссенций.
3. **Phase 3 — эксперименты в мире:** лаборатория/верстак вызывает `AlchemyEngine.Evaluate`/`Craft`
   с реальным окружением (`AlchemyEnvironment` из среды базы/корабля), взрывы дают урон через существующий
   источник урона, побочные эффекты — статусы. Хост-авторитетная валидация опытов в сети.
4. **Phase 4 — снимок/сейв/UI/сеть:** поля `AlchemySaveState` (схема 1) кладутся в `SaveGame`; ресурсы и
   изученные рецепты — в `SimulationSnapshot`/digest последним полем с ручным ревью golden; UI-каталог
   ресурсов и эксперимент-панель 640×480, статьи путеводителя, звук/визуал свечения и взрывов.
   Изменение каталогов требует повышения `ContentVersion`/`RulesetVersion`.

---

## 11. Риски и открытые вопросы

1. **Каталоги — курируемые данные:** 12 стихий, 20 правил, 10 рецептов и профили происхождения подобраны
   для геймплея, а не выведены из химии. Их изменение сдвигает ресурсы: нужен `ContentVersion`.
2. **Таблица сочетаний частично выведена:** кроме курируемых пар результат считается хешем пары.
   При расширении «классики» следует переносить пары в курируемый список и фиксировать в тестах.
3. **Статистические тесты:** распределение редкости, тяготение к стихиям и разнообразие имён проверяются на
   выборках; пороги подобраны с запасом, но при смене формул их нужно пересматривать.
4. **Имена:** таблицы склонений конечны (3 шаблона, 2 прилагательных, 3 существительных на форму); возможны
   повторы имён у разных ресурсов. Уникальность обеспечивает `Slug`, а не имя.
5. **Совместимость с инвентарём только данными:** `CompatibleItemId` указывает на существующий ресурс
   (`ItemDefs`), но процедурный ресурс пока не заводится в инвентаре; при интеграции потребуется id-пространство
   и сейв-миграция.
6. **Баланс ценности/редкости:** множители и базовые цены — черновые; настраивать вместе с экономикой и
   контрактами, не ломая golden.
7. **JSON-схема:** строгий отказ при смене каталогов (иначе slug/версии не совпадут); при изменении каталогов
   понадобится миграция или `schemaVersion = 2`. Ресурсы не содержат полей даты/ГПСЧ, поэтому сейв воспроизводим.
8. **Совместимость с существующим кодом:** модуль автономен и не меняет `WorldSimulation`/golden; регрессий в
   существующих тестах нет (новые файлы подключаются сборкой автоматически).
