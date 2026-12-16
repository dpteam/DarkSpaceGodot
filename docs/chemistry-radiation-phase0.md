# Dark Space — настоящая химия и радиация: Phase 0 (ядро)

**Дата:** 2026-12-16
**Статус:** Phase 0 реализована как автономный детерминированный модуль `src/Core/Chemistry/**`
(namespace `DarkSpace.Core.Chemistry`). В `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden,
инвентарь, выживание, генераторы предметов/оружия, сеть, сейв и UI **не интегрирована**; существующие файлы
проекта не изменялись.
**Основание:** `ROADMAP.md` («Космос — действительно настоящий», пункт «Настоящая химия и радиация в ядре
(Sandboxels-подход)», P0.7 «Защита от среды и приборы»/«Среда на всех планетах», Волна 3 «Процедурные предметы»
и «Процедурные пушки»), `docs/inventory-phase0.md`, `docs/inventory-survival-plan.md`,
`docs/atmosphere-transition-phase0.md`, `docs/cosmos-study-physics.md`, `docs/cosmos-study-life.md`, `AGENT.md`.
**Область изменений:** только новые файлы `src/Core/Chemistry/*.cs`, `tests/UnitTests/Chemistry*Tests.cs`,
`docs/chemistry-radiation-phase0.md`.

---

## 1. Назначение и границы

Phase 0 даёт чистое детерминированное ядро для будущих фаз:

1. **Периодическая таблица** всех 118 известных элементов (Z = 1..118): символ, русское название, атомная масса,
   группа/период, категория, агрегатное состояние при н.у., плотность, температуры плавления/кипения,
   радиоактивность, природные и значимые изотопы с периодом полураспада, типом распада, продуктом и энергией.
2. **Химия в духе Sandboxels:** каталог субстанций (`Substance`), состояние порции (`MaterialState`),
   правила реакций (`ReactionRule` + `ReactionConditions`), сетка ячеек (`ChemicalCell`/`ChemicalState`) и
   движок шага `ChemicalSimulation.Step(state, dt)` с тепловыделением, фазовыми переходами с теплотой,
   теплопроводностью, всплытием газов/дыма и детерминированным фиксированным порядком правил.
3. **Радиация:** источники (`RadiationSource`), поле (`RadiationField`), закон обратных квадратов, ослабление
   средами (воздух/вода/грунт/металл/свинец/скафандр), дозы/мощности доз/заражённость, пороги и стадии
   острой лучевой болезни как данные, дозиметр (`DosimeterModel`), распад (`DecayModel`), наведённая
   активность/активация материалов (`ActivationModel`) и радиационная деградация (`MaterialRadiationEffects`).
4. **Связь с предметами (только данные/API):** оценка фона предмета по происхождению
   `(radiationLevel, material/isotope, масса, расстояние)` и требования к защите; профили защиты
   скафандра/корабля (`ProtectionProfile`/`HazardResistance`) от радиации, холода, жары и токсичности
   с порогами, расходом энергии, штрафами и бонусами.
5. **JSON** (`ChemistryJson`) химического состояния, состояния облучения и радиационного источника
   (camelCase, инвариантная культура, версия схемы модуля, строгая проверка данных).

**Намеренно НЕ входит в Phase 0:**

- Интеграция в `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden-сценарии, сейв `SaveGame`,
  `WorldState`, сеть/команды.
- Интеграция в инвентарь/выживание (`SurvivalSystem`/`EnvironmentProfile`), крафт, урон, фауну, сканер,
  HUD/дозиметр на экране, звук, шейдеры/рендер химии/радиации.
- Генератор процедурных предметов/артефактов/оружия и их зарядных типов; модуль отдаёт только API оценки
  фона/защиты, которое эти генераторы смогут вызывать позже.
- Полноценная ядерная физика (цепные реакции, изотопный состав топлива, нейтронный транспорт Монте-Карло),
  детальная химическая кинетика/термодинамика (активности, растворы/электролиты, давление паров, CFD).
- Массовая база всех известных изотопов: для каждого элемента включён курируемый набор природных/значимых
  изотопов (стабильные природные + ключевые радиоактивные, включая U-235/U-238, Pu-239, Ra-226, Co-60,
  Cs-137, I-131, H-3, C-14, Am-241, Sr-90, Tc-99 и др.).

---

## 2. Файлы и типы

| Файл | Основные публичные типы |
|---|---|
| `ChemistryEnums.cs` | `ElementCategory`, `ElementStateAtStp`, `DecayMode`, `SubstanceKind`, `MaterialPhase`, `RadiationKind` (флаги), `MediumKind`, `HazardKind`, `RadiationSicknessStage` |
| `PeriodicTable.cs` | `IsotopeData`, `ElementData`, `PeriodicTable` (118 элементов, поиск по Z/символу/имени/строке, поиск изотопов) |
| `Substances.cs` | `Substance`, `MaterialState`, `SubstanceCatalog` (элементы, изотопы, `H2/O2/N2/Cl2`, 42 соединения/смеси) |
| `ChemicalLimits.cs` | лимиты сетки/состава/температуры/подшагов, `ClampTemperature/Volume/Light/Amount`, константы |
| `Reactions.cs` | `ReactionTerm`, `ReactionConditions`, `ReactionRule`, `ReactionCatalog` (38 правил в фиксированном порядке) |
| `ChemicalSimulation.cs` | `ChemicalCell`, `ChemicalState`, `ChemicalSimulationOptions`, `ChemicalStepResult`, `ChemicalSimulation` |
| `Radiation.cs` | `RadiationUnits`, `DecayModel`, `RadionuclideData`, `RadionuclideCatalog`, `ShieldingLayer`, `RadiationShielding`, `RadiationSource`, `PlacedRadiationSource`, `RadiationField`, `RadiationExposureState`, `RadiationEffects`, `RadiationTickResult`, `RadiationDoseModel`, `DosimeterReading`, `DosimeterModel` |
| `RadiationMaterials.cs` | `MaterialActivationSpec`, `ActivatedMaterial`, `ActivationModel`, `MaterialDegradation`, `MaterialRadiationEffects` |
| `Protection.cs` | `HazardResistance`, `ProtectionEffect`, `ProtectionProfile`, `ProtectionCatalog`, `ItemRadiationProfile`, `ItemRadiationEstimator` |
| `ChemistryJson.cs` | DTO (`ChemicalStateSave`, `ChemicalCellSave`, `MaterialStateSave`, `RadiationExposureSave`, `RadiationSourceSave`) и `ChemistryJson` |

Все публичные члены снабжены русской XML-документацией; nullable включён. В `src/Core/Chemistry/**` нет
`System.Random`, `DateTime`, `Guid`, `GetHashCode`, `Godot`, `Console.WriteLine`, `Thread.Sleep`, `Stopwatch`,
`Environment.TickCount`, `CultureInfo.CurrentCulture`; парсинг/сериализация — инвариантны.

---

## 3. Периодическая таблица

### 3.1. Данные

Поля `ElementData`: `AtomicNumber`, `Symbol`, `RussianName`, `AtomicMass`, `Group`, `Period`, `Category`,
`StateAtStp`, `DensityKgPerM3`, `MeltingPointK`, `BoilingPointK`, `IsRadioactive`, `Isotopes`,
`NaturalIsotopes`, `MostAbundantIsotope`, `DisplayName`.

- Группы/периоды: стандартная раскладка 1..18 / 1..7; лантаноиды (57–71) и актиноиды (89–103) отнесены к
  группе 3 (соглашение f-блока; `PeriodicTable.GroupOf`, `PeriodOf`).
- `IsRadioactive` = истина, если у элемента нет ни одного стабильного изотопа (Tc, Pm, Po, At, Rn, Fr, Ra,
  Ac и все Z ≥ 84, включая Bi-209 с периодом 2.01·10¹⁹ лет). Элементы со стабильными изотопами, но
  природными радиоактивными примесями (K-40, Rb-87, In-115, Te, La-138, Sm-147, Lu-176, Re-187) имеют
  `IsRadioactive = false`, а соответствующий изотоп помечен `IsStable = false` и имеет ненулевую
  `Abundance01`.
- `IsotopeData`: `Id` («U-238»), `MassNumber`, `Abundance01`, `IsStable`, `HalfLifeSeconds` (+∞ для
  стабильного), `DecayMode` (`None`, `Alpha`, `BetaMinus`, `BetaPlus`, `ElectronCapture`, `Gamma`,
  `SpontaneousFission`), `DecayProduct`, `DecayEnergyMeV`, `IsRadioactive`, `HalfLifeYears`.
- Плотности/температуры/массы — справочные реалистичные значения; для сверхтяжёлых элементов (Z ≥ 100)
  часть значений — разумные оценки/предсказания.

### 3.2. Поиск и API

```csharp
ElementData? fe = PeriodicTable.FindBySymbol(" fe ");      // без учёта регистра
ElementData? iron = PeriodicTable.FindByName("Железо");
ElementData? u = PeriodicTable.GetByAtomicNumber(92);      // null вне 1..118
PeriodicTable.TryGetByAtomicNumber(26, out ElementData? e);
IReadOnlyList<ElementData> found = PeriodicTable.Search("желез"); // Z, символ/префикс, вхождение в имя
bool ok = PeriodicTable.TryFindIsotope("U-235", out ElementData? el, out IsotopeData? iso);
int group = PeriodicTable.GroupOf(26); // 8
```

`Search` принимает целое число как Z, символ как точный/префикс, русское название как подстроку; результат
отсортирован по Z и не содержит дублей. Пустые/некорректные запросы дают пустой список/`null`, без исключений.

---

## 4. Химия: субстанции, реакции и движок

### 4.1. Единицы и субстанции

| Величина | Единица |
|---|---|
| Количество вещества | моль |
| Температура | К |
| Давление | кПа |
| Объём ячейки | л |
| Молярная масса | г/моль |
| Теплота реакции | кДж на 1 моль превращения по стехиометрии |
| Теплоёмкость | Дж/(кг·К) или Дж/К для ячейки |
| Теплопроводность | Дж/(К·с) |
| Мощность дозы | Зв/ч |
| Активность / заражённость | Бк (удельная — Бк/кг) |
| Доза | Зв (дозиметр показывает мкЗв/ч и мЗв) |

`Substance`: `Id`, `Name`, `Kind` (`Element`, `Compound`, `Mixture`, `Isotope`), `Formula`,
`MolarMassGPerMol`, `PhaseAtStp`, `MeltingPointK`, `BoilingPointK`, `DensityKgPerM3`,
`SpecificHeatJPerKgK`, `LatentHeatFusionKJPerMol`, `LatentHeatVaporizationKJPerMol`, `IsRadioactive`,
`ElementSymbol`, `MassNumber`, `AtomicNumber`; методы `MassKg(amountMol)`, `PhaseAt(temperatureK)`,
свойство `IsSubliming` (если `BoilingPointK ≤ MeltingPointK`, например CO₂/As).

`SubstanceCatalog` автоматически регистрирует все элементы и все их изотопы (включая `U-235`, `U-238`,
`Co-60`, `Cs-137`, `I-131`, `H-3`, `Pu-239` и т. д.), молекулярные `H2/O2/N2/Cl2` и 42 соединения/смеси:
`H2O`, `H2O2`, `CO2`, `CO`, `CH4`, `NH3`, `N2O`, `SO2`, `SO3`, `H2SO4`, `HCl` (водный раствор),
`NaOH/KOH/LiOH`, соли (`NaCl`, `KCl`, `ZnCl2`, `FeCl2/FeCl3`, `MgCl2`, `AlCl3`, `Na2SO4`, `KClO3`),
оксиды (`Na2O`, `Na2O2`, `MgO`, `CaO`, `Al2O3`, `Fe2O3`, `CuO`, `V2O5`, `MnO2`), основания/карбонаты
(`Ca(OH)2`, `Fe(OH)3` — ржавчина, `CaCO3`), кислоты (`H2CO3`, `H2SO3`), `NH4NO3`, `NaN3`, `TNT`,
`C6H12O6`, `Smoke`.

`MaterialState`: `SubstanceId`, `AmountMol`, `Phase`, `TemperatureK`, `MassKg`, `Clamped()`.

### 4.2. Каталог реакций (`ReactionCatalog`, 38 правил)

Порядок правил фиксирован и является частью детерминизма. Условия (`ReactionConditions`):
`MinTemperatureK`, `MaxTemperatureK`, `MinPressureKPa`, `CatalystId` (не расходуется), `ActivationEnergyKJPerMol`,
`MinRadiationSvPerHour`, `RequiresLight`, `BaseRatePerSecond`.

| Группа | Правила (id) |
|---|---|
| Горение/окисление | `water-formation`, `methane-combustion`, `carbon-combustion`, `magnesium-combustion`, `sulfur-combustion`, `sodium-oxidation`, `copper-oxidation`, `aluminum-oxidation` |
| Коррозия | `iron-corrosion` (4 Fe + 3 O₂ + 6 H₂O → 4 Fe(OH)₃; медленно при 273–400 К) |
| Кислота + металл | `acid-zinc`, `acid-iron`, `acid-magnesium`, `acid-aluminum` (соли + H₂) |
| Щелочной металл + вода | `sodium-water`, `potassium-water`, `lithium-water` (щёлочь + H₂ + нагрев) |
| Нейтрализация/основания | `neutralization-hcl-naoh`, `neutralization-h2so4-naoh`, `lime-slaking`, `sodium-oxide-water` |
| Оксиды/кислоты | `so2-water`, `so3-water`, `co2-water`, `so2-oxidation` (катализатор V₂O₅) |
| Синтез | `haber-bosch` (N₂ + 3 H₂ → 2 NH₃; Fe, 650–800 К, ≥ 15000 кПа), `methane-synthesis` (Ni), `hydrogen-chlorine`, `sodium-chlorine` |
| Разложение | `water-radiolysis` (радиация ≥ 0.5 Зв/ч), `water-decomposition` (≥ 2200 К), `h2o2-decomposition` (MnO₂), `caco3-decomposition`, `kclo3-decomposition` (MnO₂) |
| Взрывы | `ammonium-nitrate-decomposition`, `sodium-azide-decomposition`, `tnt-explosion` (флаг `IsExplosive`) |
| Био (упрощённо) | `photosynthesis` (свет ≥ 0.1, 273–330 К), `respiration` (280–350 К) |

Каждый катализатор/реагент/продукт проверяются при статической инициализации; дубли id запрещены.

### 4.3. Движок `ChemicalSimulation`

`ChemicalState.Create(width, height, temperatureK, volumeLiters)`: сетка 1..32 по каждой оси, не более
256 ячеек, объём по умолчанию 24.465 л (1 моль газа ≈ 101.3 кПа при 298.15 К). Ячейка `ChemicalCell`:
`TemperatureK`, `VolumeLiters`, `LightLevel01`, `RadiationLevelSvPerHour`, `Contents`.

API:

```csharp
ChemicalState s = ChemicalState.Create(1, 1, temperatureK: 1000.0, volumeLiters: 5000.0);
ChemicalSimulation.AddSubstance(s, 0, 0, "CH4", 1.0);
ChemicalSimulation.AddSubstance(s, 0, 0, "O2", 2.0);
ChemicalStepResult r = ChemicalSimulation.Step(s, dt: 1.0); // или Step(s, dt, options)
double pressure = ChemicalSimulation.GetPressureKPa(s.CellAt(0, 0));
double heatCap = ChemicalSimulation.GetHeatCapacityJPerK(s.CellAt(0, 0));
double removed = ChemicalSimulation.RemoveSubstance(s, 0, 0, "H2O", 0.5);
```

Порядок шага (каждый подшаг не более 0.25 с; не более 64 подшагов, максимум 16 с за вызов, излишек
времени помечается `ComplexityLimited = true`):

1. **Реакции:** до 4 проходов по правилам в порядке каталога, внутри правила — построчный обход ячеек.
   Проверяются температура, давление, катализатор, радиационный фон, свет. Степень превращения:
   `extent = maxExtent · (1 − exp(−k·dt_sub))`, `k = BaseRatePerSecond · exp(−Ea/R · (1/T − 1/T_ref))`,
   `T_ref = MinTemperatureK` (или 298.15 К); множитель ограничен 1000. Тепло `Q = HeatReleaseKJPerMol · extent`
   меняет температуру ячейки через её теплоёмкость (`50 Дж/К` для пустой ячейки + массы×теплоёмкости).
2. **Фазовые переходы:** `Substance.PhaseAt` + удержание фазы на границе (без дребезга); при переходе
   учитывается теплота плавления/парообразования (температура прижимается к границе фазового перехода).
   Для сублимирующих веществ (CO₂, As) — переход твёрдое ↔ газ.
3. **Теплопроводность:** обмен энергией по рёбрам сетки (вправо/вниз), коэффициент
   `min(k·dt, 0.25·min(C_a, C_b))`; суммарная энергия сохраняется.
4. **Всплытие газов/дыма:** доля `1 − exp(−rate·dt)` газовых порций поднимается на ячейку вверх
   (y−1); количество сохраняется; при переполнении лимита видов в целевой ячейке перенос пропускается.
5. **Взрывы/статистика:** считается число ячеек с давлением выше `500 кПа` (`Explosions`),
   максимальные давление/температура.

Лимиты/защита от взрыва сложности: `MaxGridCells = 256`, `MaxSpeciesPerCell = 24`, `MaxAmountMol = 10⁶`,
`MinTemperatureK = 1`, `MaxTemperatureK = 10 000`, `MaxVolumeLiters = 100 000`, `MaxSubstepsPerStep = 64`,
`MaxReactionPassesPerSubstep = 4`. Нечисловой/отрицательный `dt` игнорируется (нулевой результат, состояние
не меняется); температуры/объёмы/свет/радиационный фон и количества клампятся. Дубликаты субстанций
объединяются, состав сортируется по `SubstanceId` (Ordinal) — JSON и шаги воспроизводимы бит-в-бит.

---

## 5. Радиация

### 5.1. Распад и радионуклиды

- `DecayModel.RemainingFraction(T½, t) = 2^(−t/T½) = exp(−ln2·t/T½)`; `ActivityAfter(A₀, T½, t) = A₀·remaining`.
  Бесконечный/некорректный период — без распада; `t ≤ 0`/NaN — доля 1; огромные времена → 0.
- `RadionuclideCatalog`: курируемые `H-3`, `C-14`, `N-16`, `Na-24`, `P-32`, `Co-60`, `Cu-64`, `Sr-90`, `Y-90`,
  `Tc-99`, `I-131`, `Cs-137`, `Pb-210`, `Po-210`, `Rn-222`, `Ra-226`, `U-235`, `U-238`, `Pu-239`, `Am-241`,
  `Au-198`; для прочих радиоактивных изотопов `Resolve` строит оценку по периодической таблице.
  Удельная активность: `a = ln2 · N_A · 1000 / (M · T½)`, Бк/кг (U-235 ≈ 8.0·10⁷, U-238 ≈ 1.24·10⁷,
  Ra-226 ≈ 3.66·10¹³, Co-60 ≈ 4.18·10¹⁶, Cs-137 ≈ 3.2·10¹⁵, H-3 ≈ 3.57·10¹⁷ Бк/кг).

### 5.2. Источники, поле и экранирование

`RadiationSource(Id, Kind, ActivityBq, DoseRateAtOneMeterSvPerHour, IsotopeOrMaterialId, ObjectId, HalfLifeSeconds)`:

- `FromIsotope(isotopeId, activityBq)` — `DoseRateAtOneMeter = A · GammaDoseConstant`
  (Co-60 3.5·10⁻¹³, Cs-137 8.0·10⁻¹⁴, I-131 5.9·10⁻¹⁴, Ra-226 1.95·10⁻¹³, U-235/U-238 10⁻¹⁵
  Зв·м²/(ч·Бк); у чистых альфа/бета-излучателей внешняя доза на 1 м = 0 — их вклад идёт через заражённость).
- `FromMaterial(materialId, activityBq, kind, doseRateAtOneMeter)` — явный источник от материала/объекта.
- `DoseRateAtDistanceSvPerHour(r, layers) = D(1 м) / r² · transmit(Kind, layers)`, дистанция прижимается
  к `[0.05 м, 10¹² м]` (NaN/≤0 → 0.05 м).
- `AfterTime(t)` масштабирует активность и дозу на оставшуюся долю распада.

`RadiationField(backgroundSvPerHour, backgroundKind = Gamma, sources)`:

- `FromPlaceLevel(radiationLevel01)`: фон = `clamp(level, 0, 1) · 1.0 Зв/ч` (уровень 0.9 как в
  `EnvironmentProfile` даёт 0.9 Зв/ч; отрицательные/NaN → 0).
- `DoseRateAt(positionMeters, shielding)`: сумма фона и точечных источников (`PlacedRadiationSource`),
  слои защиты применяются и к фону, и к источникам; нечисловая позиция трактуется как ноль.

`RadiationShielding`:

| Среда | Плотность, кг/м³ | HVL α | HVL β | HVL γ | HVL нейтр. |
|---|---:|---:|---:|---:|---:|
| `Air` | 1.225 | 0.02 | 2.5 | 150 | 250 |
| `Water` | 1000 | 0.005 | 1.5 | 100 | 60 |
| `Regolith` | 1600 | 0.006 | 1.2 | 70 | 80 |
| `Metal` | 7800 | 0.005 | 0.8 | 90 | 150 |
| `Lead` | 11340 | 0.004 | 0.6 | 80 | 180 |
| `Spacesuit` | 1200 | 0.003 | 0.7 | 120 | 90 |

(массовые слои половинного ослабления в кг/м²; `Vacuum` не ослабляет.)
`AttenuationFactor(kind, medium, thickness) = exp(−ln2 · (ρ·d) / HVL)`; для битовой маски вида излучения
берётся среднее по присутствующим видам; `Transmit(kind, layers)` — произведение слоёв.
Ориентиры: 5 см свинца ослабляют гамма-излучение до ~0.7 %, 5 см воды — до ~71 %, альфа-излучение
полностью поглощается скафандром/воздухом, вода эффективнее свинца по массе для нейтронов.

### 5.3. Доза, заражённость, пороги и дозиметр

`RadiationExposureState`: `AccumulatedDoseSv` [0; 1000], `ContaminationBq` [0; 10¹⁵],
`LastDoseRateSvPerHour`, `Clamp()`.

`RadiationDoseModel`:

- Пороги (`ClassifyAcuteDose`): `< 0.1` — `None`; `≥ 0.1` — `Prodromal`; `≥ 1.0` — `Mild`;
  `≥ 2.0` — `Moderate`; `≥ 4.0` — `Severe`; `≥ 6.0` — `VerySevere`; `≥ 8.0` — `Lethal`.
- `EvaluateEffects(doseSv)` → `RadiationEffects` (стадия, риск летальности `clamp((D−2)/6, 0, 1)`,
  время начала симптомов, урон здоровью/сутки, описание).
- `Tick(state, doseRateSvPerHour, dtSeconds, contaminationRateBqPerSec)`:
  `ΔD = q · dt / 3600` (перевод из Зв/ч в дозу за секунды), `ΔC = rate · dt`; нечисловые/отрицательные
  входы обнуляются, `dt ≤ 0`/NaN — без изменений; возвращает `RadiationTickResult`.
- Заражённость: `ContaminationDoseRateSvPerHour(Bq, kind)` = `Bq · Σ factor`:
  α 2·10⁻⁶, β 3·10⁻⁸, γ 10⁻⁸, нейтроны 10⁻⁸ Зв/ч на Бк. `GetEffectiveDoseRateSvPerHour` складывает
  внешнюю мощность дозы с дозой от заражённости; `Decontaminate(state, amountBq)` снимает заражённость.

`DosimeterModel`:
- `Read(state, field, positionMeters, shielding, contaminationKind)` → `DosimeterReading`:
  внешняя/контаминационная/суммарная мощность дозы (Зв/ч), `DoseRateMicroSvPerHour` (мкЗв/ч),
  `AccumulatedDoseSv`/`AccumulatedDoseMilliSv`, `ContaminationBq`, стадия, `Effects`,
  `IsAlarm` (≥ 100 мкЗв/ч или доза ≥ 1 Зв).
- `Tick(state, field, positionMeters, shielding, contaminationKind, dtSeconds, contaminationRateBqPerSec)` —
  измеряет поле, накапливает дозу/заражённость, возвращает новые показания.

### 5.4. Эффекты на материалы

- `ActivationModel.Activate(materialId, neutronFluencePerCm2)`:
  `A₀ = A_нас · (1 − exp(−Φ/Φ_нас))`, Бк/кг; `ActivatedMaterial.ActivityBqPerKgAfter(t)` учитывает
  период полураспада наведённого изотопа. Каталог: сталь/железо/металл → Co-60, алюминий → Na-24,
  медь → Cu-64, золото → Au-198, кремний/стекло → P-32, вода → H-3, реголит/грунт/базальт/гранит → Na-24.
  Нулевой/отрицательный/NaN флюенс и неизвестный материал — `IsActivated = false`.
- `MaterialRadiationEffects.Evaluate(materialId, absorbedDoseGy)` → `MaterialDegradation`
  (целостность `1 − clamp(D/допуск, 0, 1)`, охрупчивание при `≥ 0.5·допуск`); допуски:
  электроника 10³ Гр, полимеры/вода/еда 10⁵, бетон/реголит/стекло 10⁷, металлы 10⁸, по умолчанию 10⁶ Гр.

---

## 6. Связь с предметами и защита от среды

### 6.1. Профили защиты (`ProtectionProfile` / `HazardResistance`)

`HazardResistance(Kind, Resistance01, Threshold, EnergyPerSecond, Penalty01, Bonus01)`:
эффективное сопротивление `clamp(clamp(Resistance01) + clamp(Bonus01), 0, 0.99)`.

`ProtectionProfile` (`Id`, `DisplayName`, `IsShip`, `ShieldingLayers`, `Radiation`, `Cold`, `Heat`, `Toxicity`):

- `Evaluate(kind, level, energyAvailable)`:
  - пороги: холод — `Threshold` °C (опасность ниже), жара — °C (выше), радиация — Зв/ч (выше),
    токсичность — индекс (выше);
  - сырая опасность сверх порога `raw`; при наличии энергии и сопротивления защита активна:
    `residual = raw·(1 − effResistance)`, эффективный уровень = `Threshold ± residual`
    (для холода — `Threshold − residual`, иначе `Threshold + residual`); ниже порога эффективный уровень
    равен исходному;
  - возвращает `ProtectionEffect` с `IsActive`, `RawSeverity`, `ResidualSeverity`, `EffectiveLevel`,
    `EffectiveResistance01`, `EnergyCostPerSecond`, `Penalty01`, `Bonus01`.
  - без энергии защита не активна, стоимость/штраф/бонус нулевые.
- `EffectiveDoseRate(externalSvPerHour, kind)` — только физические слои `ShieldingLayers`;
  `EvaluateRadiationDose(...)` применяет слои, затем активную защиту.
- `EvaluateAll(...)` — фиксированный порядок `[Radiation, Cold, Heat, Toxicity]`;
  `TotalEnergyCostPerSecond(...)` — сумма расходов активных систем.

`ProtectionCatalog`: `suit-basic`, `suit-cold`, `suit-heat`, `suit-radiation`, `ship-basic`,
`ship-radiation`, `ship-thermal` (русские названия; поиск без учёта регистра).

### 6.2. Оценка фона предмета (`ItemRadiationEstimator`)

`Estimate(placeRadiationLevel01, materialId, isotopeId, massKg, distanceMeters = 1.0)` → `ItemRadiationProfile`:

- `massFactor` места: `level · mass · 1000 Бк/кг · MaterialActivityFactor(materialId)`;
- доза от места на 1 м: `level · mass · 2·10⁻⁶ Зв/ч/кг · factor`;
- явный изотоп: `activity = SpecificActivityBqPerKg(isotope) · mass`, доза на 1 м =
  `activity · GammaDoseConstant` (для чистых альфа/бета-излучателей внешняя доза 1 м = 0);
- `DoseRateAtDistance = DoseRateAtOneMeter / distance²` (дистанция ≥ 0.05 м);
- предел `RecommendedDoseRateLimitSvPerHour = 10⁻⁵ Зв/ч` (10 мкЗв/ч);
  `RequiresShielding = dose > limit`; `RequiredResistance01 = clamp(1 − limit/dose, 0, 0.99)`;
- `MaterialActivityFactor`: радий 1000, уранит/уран 50, экзотика/кристаллы 20, гранит 2, стекло 1.5,
  реголит/грунт/базальт 1, металлы/сталь/свинец 0.05, неизвестный 1;
- нечисловые/отрицательные входы обнуляются/клампятся (`level` → 0..1, масса ≥ 0, расстояние ≥ 0.05 м).
- `RequiredResistanceForDoseRate(dose, limit)` — то же требование отдельно для произвольной дозы/предела.

---

## 7. JSON и версия схемы

`ChemistryJson.CurrentSchemaVersion = 1`; `System.Text.Json`, `Formatting.None`,
`PropertyNamingPolicy = CamelCase`, `PropertyNameCaseInsensitive = true`, комментарии/висячие запятые
допускаются, числа читаются из строк, культура инвариантна.

- `StateToJson(ChemicalState)` / `StateFromJson(string)` / `TryStateFromJson`:
  схема `{ schemaVersion, width, height, cells: [{ temperatureK, volumeLiters, lightLevel01,
  radiationLevelSvPerHour, contents: [{ substanceId, amountMol, phase, temperatureK }] }] }`.
  При чтении строго проверяются версия, размеры (1..32, ≤ 256 ячеек), число ячеек, конечность и диапазоны
  температуры/объёма/света/радиации/количества, известность субстанций, отсутствие дублей в ячейке,
  допустимость enum фазы, совпадение температуры порции с температурой ячейки. Любое нарушение →
  `InvalidDataException`; `null` → `ArgumentNullException`; `Try...` возвращает `false` без исключений.
- `ExposureToJson` / `ExposureFromJson` / `TryExposureFromJson`: `{ schemaVersion, accumulatedDoseSv,
  contaminationBq, lastDoseRateSvPerHour }`; при записи значения клампятся, при чтении проверяются
  конечность/диапазоны/версия.
- `SourceToJson` / `SourceFromJson` / `TrySourceFromJson`: `{ schemaVersion, id, kind, activityBq,
  doseRateAtOneMeterSvPerHour, isotopeOrMaterialId, objectId, halfLifeSeconds }` (`halfLifeSeconds: null` —
  без распада); проверяются id, маска `RadiationKind`, неотрицательность, конечность, положительный период.

---

## 8. Тесты и результаты

Новые тесты (xUnit, headless, без сети/Godot/системных часов/генераторов случайных чисел):
`tests/UnitTests/Chemistry*.cs` — **98 тест-кейсов** (59 методов `[Fact]`/`[Theory]`):

- `ChemistryPeriodicTableTests.cs` — 118 элементов, уникальность, известные символы/названия/группы/периоды,
  физические ориентиры, флаги радиоактивности (Tc, Pm, Po…U, Pu, Bi; стабильные H/O/Fe/Au/Pb/K/Rb/In),
  природные изотопы и суммы долей, 14 известных радиоактивных изотопов (U-235/U-238, Pu-239, Ra-226, Co-60,
  Cs-137, I-131, H-3, C-14, Am-241, Sr-90, Tc-99, Rb-87, Bi-209) с типом распада и периодом, стабильные
  изотопы, нормализация/поиск по Z/символу/имени/строке, отбрасывание некорректных id изотопов.
- `ChemistryReactionTests.cs` — каталог субстанций/фаз/сублимации, добавление/удаление/слияние/лимит видов,
  лимиты сетки/клампы окружения, горение метана/углерода/серы/магния и порог воспламенения, кислота+металл
  (Zn/Fe/Mg/Al с стехиометрией), щелочной металл+вода (Na/K/Li, нагрев), нейтрализация (HCl/NaOH и H₂SO₄),
  разложение H₂O₂ с катализатором MnO₂ без его расхода, эндотермическое разложение CaCO₃ и H₂O, KClO₃,
  взрывы TNT/NaN₃ (давление > 500 кПа, рост температуры, газовые продукты), NH₄NO₃, фотосинтез (свет
  обязателен, глюкоза+O₂), дыхание, условия реакций (катализатор/давление/радиация — Габер, SO₂→SO₃,
  радиолиз воды), синтез H₂SO₄/H₂SO₃/Ca(OH)₂/H₂CO₃/NaOH/HCl/NaCl, медленная коррозия и её остановка при
  нагреве, плавление/кипение/конденсация/сублимация с теплотой, теплопроводность и сохранение энергии,
  всплытие дыма/газа с сохранением количества, детерминизм JSON и результатов, нулевой/NaN/огромный `dt`
  с `ComplexityLimited`, фиксированный порядок/уникальность правил.
- `ChemistryRadiationTests.cs` — распад и период полураспада, удельная активность (U-235/U-238/Ra-226/Co-60/
  Cs-137/I-131/H-3, стабильный изотоп = 0), обратные квадраты и санитизация дистанции, источник из изотопа
  и распад во времени, ослабление альфа/бета/гамма/нейтронов разными средами, произведение слоёв,
  экранирование источника, поле от уровня планеты и точечных источников, стадии лучевой болезни и эффекты,
  накопление дозы/заражённости и клампы (NaN/∞/отрицательные), дозовые коэффициенты заражённости и
  дезактивация, дозиметр (мкЗв/ч, мЗв, заражённость, тревога, слои), активация материалов (сталь→Co-60,
  насыщение, полураспад, вода→H-3, алюминий→Na-24, отказы), радиационная деградация (допуски, охрупчивание).
- `ChemistryProtectionTests.cs` — каталог профилей скафандра/корабля, пороги/сопротивление/энергия/штраф/
  бонус/отсутствие энергии для холода, жары, радиации, токсичности; физические слои и активная защита;
  клампы/NaN/бонусы; `EvaluateAll` и суммарная энергия; оценка фона предмета от уровня места, материала,
  изотопа, массы и расстояния; требуемое сопротивление и клампы.
- `ChemistryJsonAndForbiddenTests.cs` — round-trip химического состояния (ячейки/фазы/свет/радиация),
  camelCase и культура-инвариантность (en-US/ru-RU/de-DE/fr-FR), 20+ видов битых JSON (версия, размеры,
  пустые/несовпадающие ячейки, температура/объём/свет/радиация, неизвестная/дублирующаяся субстанция,
  количество, фаза, NaN, Null), round-trip и битые данные состояния облучения и источника, скан
  `src/Core/Chemistry/*.cs` на запрещённые API (`DateTime`, `System.Random`, `Guid`, `GetHashCode`, `Godot`,
  `Console.WriteLine`, `Thread.Sleep`, `Stopwatch`, `Environment.TickCount`).

**Результаты проверки:**

- `dotnet build DarkSpace.sln -v q` — 0 предупреждений, 0 ошибок.
- `dotnet test tests/UnitTests/UnitTests.csproj` — **2427/2427** пройдено (включая 98 новых `Chemistry*`).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **33/33** пройдено.

---

## 9. Что НЕ входит в Phase 0 и план встраивания

1. **Phase 1 — интеграция в выживание/среду (без golden или с ручным ревью снимка):**
   - `EnvironmentTable.Resolve` дополнить профилем среды/фоном, `SurvivalSystem.Tick` перевести на
     `RadiationField.FromPlaceLevel`/`RadiationDoseModel`/`ProtectionCatalog` (доза за час, заражённость,
     стадии, расход энергии модулей защиты и штрафы); согласовать шкалу `radiationLevel` 0..1 с Phase 0
     (сейчас 1.0 = 1 Зв/ч).
   - Модули `ItemDefs` (фильтр/обогреватель/охладитель/антирад/дозиметр/радиометр/термометр/анализатор)
     связать с `ProtectionProfile`/`HazardResistance` и `DosimeterModel`; HUD-приборы получают готовые
     `DosimeterReading`/`ProtectionEffect` (мкЗв/ч, мЗв, Бк, стадия, тревога).
2. **Phase 2 — химия в мире/инвентаре/крафте:**
   - Состав атмосферы и грунта по биомам (`SO2/H2SO4/CH4/CO2/H2S` и т. п.) → стартовые субстанции
     `ChemicalState` и реакции коррозии/кислотных дождей/фумарол; штрафы скафандру/корпусу.
   - Крафт/фабрикатор: рецепты через `ReactionCatalog`/`ChemicalSimulation` (кислоты, соли, H₂/O₂,
     нейтрализация), ограничение по температуре/энергии/катализатору; расход реагентов из инвентаря.
   - Урон/взрывы: `ChemicalStepResult.Explosions`/`MaxPressureKPa` — источник урона и звука; ячейки
     сетки для поверхности/базы/корабля (стриминг активных ячеек, лимит 256 на регион).
3. **Phase 3 — процедурные предметы/артефакты/оружие (Волна 3):**
   - Генератор предметов берёт происхождение `(planet type, radiationLevel, biome, seam)` и вызывает
     `ItemRadiationEstimator.Estimate` + `ProtectionCatalog`/`RequiredResistanceForDoseRate` для фона,
     допуска и требуемой защиты; «заряженные»/радиоактивные артефакты — `RadiationSource.FromIsotope` и
     `ActivationModel` для наведённой активности.
   - Процедурные пушки: типы заряда/энергии могут ссылаться на субстанции/радиационные источники;
     ядро отдаёт только данные/расчёты, генератор — отдельная фаза.
4. **Phase 4 — снимок/сейв/сеть/UI:**
   - `SimulationSnapshot`/`SnapshotDigest`: новые поля последними, поднять версию digest и вручную
     пересмотреть golden; сериализация состояний через `ChemistryJson` (схема модуля уже версионирована).
   - Хост-авторитетная валидация реакций/радиации/урона, синхронизация `DosimeterReading`/`ProtectionEffect`
     в HUD, визуал газов/дыма/свечения, звук дозиметра; статьи путеводителя по химии/радиации/защите.

---

## 10. Риски и открытые вопросы

1. **Курируемые изотопы:** таблица содержит природные и ключевые радиоактивные изотопы, а не полную
   ENSDF-базу; для редких/сверхтяжёлых элементов часть масс/периодов/плотностей — справочные оценки.
   При добавлении изотопов нужно синхронно проверять суммы природных долей и каталог радионуклидов.
2. **Упрощённая кинетика/термодинамика:** скорости Аррениуса от `MinTemperatureK`, теплоёмкость и
   теплота фазовых переходов без активности/давления паров; при высоких температурах возможны каскады
   (например, разложение воды при > 2200 К и обратный синтез). Для геймплея это управляемо, но физически
   приближённо; при необходимости — отдельные температуры/лимиты и подшаги.
3. **Шкала радиации:** 1.0 уровня места = 1 Зв/ч — выбор Phase 0; при интеграции с `EnvironmentTable`
   (Radioactive 0.9) дозы могут оказаться жёсткими без защиты/антирада; требуется балансировка вместе с
   `ProtectionCatalog` и порогами `SurvivalSystem`.
4. **Дозовые постоянные/ослабление:** HVL и gamma-константы — инженерные оценки для геймплея (свинец/вода/
   сталь/грунт/скафандр), не расчёт по NIST XCOM; для альфа/бета-источников внешняя доза на 1 м = 0,
   основной вклад — заражённость (коэффициенты альфа/бета заданы как данные).
5. **Материалы/активация:** таблица активации покрывает типовые материалы (`steel`, `iron`, `aluminum`,
   `copper`, `gold`, `silicon`, `glass`, `water`, `regolith`, `soil`, `basalt`, `granite`); сопоставление
   с id предметов/биомов из `ItemDefs`/`BiomeResourceTable` — задача интеграции.
6. **Производительность:** шаг 256 ячеек × 38 правил × 4 прохода × 64 подшага — верхняя граница; для
   реального тика мира нужно уменьшать `MaxSubsteps`/размер активной сетки или использовать разреженные
   активные ячейки (API это позволяет, лимиты вынесены в `ChemicalLimits`).
7. **JSON:** строгий отказ на битые/чужие данные (как в `AtmosphereJson`); `ChemicalStateSave`/источник
   не содержат полей `DateTime`/ГПСЧ, поэтому сейв воспроизводим; при изменении каталога субстанций
   неизвестные id в сейве будут отвергнуты — понадобится миграция или `schemaVersion = 2`.
8. **Совместимость с существующим кодом:** модуль автономен и не меняет `WorldSimulation`/golden;
   риск регрессий в существующих тестах отсутствует (новые файлы подключаются сборкой автоматически).
