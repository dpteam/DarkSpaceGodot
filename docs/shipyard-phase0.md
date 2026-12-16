# Dark Space — редактор кораблей (Shipyard): Phase 0 (ядро)

**Дата:** 2026-12-16
**Статус:** Phase 0 реализована как автономный детерминированный модуль `src/Core/Shipyard/**`
(namespace `DarkSpace.Core.Shipyard`). В `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden,
UI/HUD, сеть, `SaveGame`, `CommandType`/`CommandCodec` **не интегрирована**; существующие файлы не менялись.
**Основание:** `ROADMAP.md` (волна 3, «Редактор кораблей — сборка и покраска из детерминированных модулей»),
`AGENT.md`, `docs/physics-v2-implementation.md`, `docs/combat-phase0.md`.
**Область изменений:** только новые файлы `src/Core/Shipyard/*.cs`, `tests/UnitTests/Shipyard*Tests.cs`,
`docs/shipyard-phase0.md`.

---

## 1. Что реализовано

- **Каталог модулей** `ShipyardCatalog`: 4 корпуса-шасси, 3 кабины, 3 двигателя, 4 варианта крыльев,
  8 навесных модулей (трюм, бак, сканер, щит, два оружия, буксир, буровая), 4 палитры и 4 эмблемы-глифа.
  Никаких внешних ассетов: цвета — числа `0xRRGGBB`, эмблемы — символы-глифы.
- **Совместимость и слоты:** корпус задаёт число универсальных слотов, допустимые типы навески
  (`UtilityKindMask`), список совместимых кабин/двигателей/крыльев, бюджеты сухой массы и стоимости.
- **Сборка** `ShipBuild` + `ShipyardSystem`: создание дефолтной/предустановленной сборки, замена
  корпуса/кабины/двигателя/крыльев, установка/замена/снятие навески, покраска (палитра, три индекса
  цветов, эмблема), переименование, прочность корпуса. Операции транзакционны: при отказе сборка
  не меняется, причина — русским текстом.
- **Валидация** `Validate`/`Evaluate`: слоты, совместимость, масса, стоимость, палитра/индексы/эмблема,
  прочность; предупреждения о перевесе, недостатке тяги, дисбалансе манёвренности и перекосе компоновки.
- **Производные ТТХ** `ShipDerivedStats`: сухая/снаряжённая масса, масса и Δv с грузом (Циолковский),
  тяга, расход, время горения, ускорение, скорость и манёвренность, трюм, слоты, стоимость и ремонт,
  а также щиты/энергия/тепло/захват, совместимые с `DarkSpace.Core.Combat`.
- **Маппинг в физику/бой:** `ShipDerivedStats.ToPhysicsProfile()` → `ShipPhysicsProfile`;
  `ShipyardSystem.ToCombatProfile(build, ...)` → валидный `ShipCombatProfile` (базовый профиль корпуса
  из `ShipCombatCatalog` + добавки модулей + оружейные модули).
- **Дефолтная сборка = эталон:** сухая масса 50, топливо 50, тяга 0.45, `v_e` 0.54, MaxSpeed 0.02,
  `a₀ = F/m₀ = 0.0045`, угловые 5 / 1.8 / 3 / 14, полномочия осей 1.0 / 0.35 / 0.9, трюм 50
  (`WorldSimulation.TradeCargoCapacity`). `ShipPhysicsProfile.Default` и golden-сценарий не менялись.
- **Сохранение** `ShipyardSaveState` + `ShipyardSystem.CaptureSave/ToJson/FromSave/ReadJson/TryReadJson`:
  camelCase, инвариантная культура, `schemaVersion = 1`, `catalogVersion = 1`, клампы и нормализация
  битых данных; результат восстановления всегда валиден.
- **Unit-тесты** `tests/UnitTests/Shipyard*Tests.cs` — 30 тестов.

### Файлы модуля

| Файл | Основные типы |
|---|---|
| `ShipyardEnums.cs` | `ShipModuleCategory`, `UtilityKind`, `UtilityKindMask`, `ShipyardIssueCode` |
| `ShipyardRules.cs` | `ShipyardRules` — эталонные константы, пороги предупреждений, `MaskOf` |
| `ShipModules.cs` | `ShipModule`, `HullModule`, `CabinModule`, `EngineModule`, `WingsModule`, `UtilityModule`, `PaintPalette`, `EmblemGlyph`, `PaintScheme` |
| `ShipyardCatalog.cs` | `ShipyardCatalog` — модули, палитры, эмблемы, индексы, `IsCompatibleWithHull` |
| `ShipyardPresets.cs` | `ShipPresetDefinition`, `ShipyardPresets` |
| `ShipBuild.cs` | `ShipBuild` |
| `ShipyardResults.cs` | `ShipyardValidationIssue`, `ShipyardValidationResult`, `ShipyardOperationResult`, `ShipyardEvaluation` |
| `ShipDerivedStats.cs` | `ShipDerivedStats` (+ `ToPhysicsProfile`, формулы с грузом, ремонт) |
| `ShipyardSystem.cs` | `ShipyardSystem`: сборка, операции, валидация, ТТХ, предупреждения, `ToCombatProfile` |
| `ShipyardSaveState.cs` | DTO сохранения + JSON camelCase/invariant |
| `ShipyardSystem.Persistence.cs` | `CaptureSave`, `ToJson`, `FromSave`, `ReadJson`, `TryReadJson`, `TryFromSave` |

---

## 2. Каталог модулей

### 2.1. Корпуса (4 класса)

| Id | Название | Класс | Двигатель/база | Слоты | Бюджет массы | Бюджет стоимости | Трюм | Бак | Скорость / манёвр / устойчивость | Боевой профиль |
|---|---|---|---:|---:|---:|---:|---:|---:|---|---|
| `hull-sparrow` | «Воробей» | Scout (разведчик) | лёгкий/средний | 2 | 40 | 12 000 | 18 | 30 | 1.15 / 1.20 / 0.95 | `freeclan-rustclaw` |
| `hull-shuttle` | «Смена» (по умолчанию) | Trader (торговец) | лёгкий/средний | 4 | 72 | 14 000 | 50 | 50 | 1.00 / 1.00 / 1.00 | `syndicate-quiet` |
| `hull-frigate` | «Кадило» | Frigate (фрегат) | средний/тяжёлый | 4 | 110 | 24 000 | 25 | 60 | 0.92 / 0.88 / 1.15 | `order-censer` |
| `hull-cruiser` | «Око» | Cruiser (крейсер) | тяжёлый | 5 | 170 | 40 000 | 30 | 80 | 0.82 / 0.72 / 1.30 | `architect-inquisition` |

Допустимая навеска: «Воробей» — трюм/бак/сканер/щит/оружие; «Смена» — трюм/бак/сканер/щит/буксир/буровая;
«Кадило» — как у «Воробья»; «Око» — все типы.

### 2.2. Кабины, двигатели, крылья

| Id | Категория | Масса | Цена | Совместимость | Эффект |
|---|---|---:|---:|---|---|
| `cabin-basic` «Будка» | Кабина | 6 | 900 | все корпуса | без бонусов (дефолт) |
| `cabin-armored` «Бронебудка» | Кабина | 11 | 2 100 | все корпуса | +0.08 брони, +30 прочности |
| `cabin-panoramic` «Панорама» | Кабина | 5 | 1 700 | «Воробей», «Смена», «Кадило» | +0.02 уклонения, +150 захвата, +0.05 скорости захвата |
| `engine-sipper` «Комар» | Двигатель | 7 | 1 800 | «Воробей», «Смена» | тяга 0.28, `v_e` 0.56, MaxSpeed 0.026 |
| `engine-kite` «Змей» | Двигатель | 12 | 3 200 | «Воробей», «Смена», «Кадило» | тяга 0.45, `v_e` 0.54, MaxSpeed 0.02 (дефолт) |
| `engine-hearth` «Горнило» | Двигатель | 22 | 7 600 | «Кадило», «Око» | тяга 0.95, `v_e` 0.50, MaxSpeed 0.018 |
| `wings-stub` «Обрубки» | Крылья | 6 | 700 | все корпуса | 1.00 / 1.00 / 1.00 (дефолт) |
| `wings-swept` «Стреловидные» | Крылья | 9 | 1 400 | «Воробей», «Смена», «Кадило» | манёвр 1.15, скорость 1.05, устойчивость 0.90 |
| `wings-braced` «Усиленные» | Крылья | 14 | 1 900 | «Смена», «Кадило», «Око» | манёвр 0.92, скорость 0.95, устойчивость 1.25 |
| `wings-vector` «Векторные» | Крылья | 8 | 2 600 | «Воробей», «Кадило», «Око» | манёвр 1.25, скорость 1.00, устойчивость 1.10 |

### 2.3. Навесное оборудование

| Id | Тип | Масса | Цена | Эффект | Смещение компоновки |
|---|---|---|---:|---:|---|---:|
| `util-cargo-pod` | Трюм | 4 | 600 | +15 трюма | −1 (корма) |
| `util-fuel-tank` | Бак | 3 | 500 | +20 топлива | 0 |
| `util-scanner` | Сканер | 2 | 900 | +400 дальности захвата, +0.15 скорости захвата | 0 |
| `util-shield` | Щит | 6 | 1 800 | +25 ёмкости щита на сектор, +1.5 регенерации | 0 |
| `util-pulse-laser` | Оружие | 4 | 1 500 | добавляет импульсный лазер «Плазма» (20 урона, 250/800) | +1 (нос) |
| `util-beam-cutter` | Оружие | 5 | 2 200 | добавляет луч «Резец» (14/с, 220/700, пробой 0.10) | +1 (нос) |
| `util-tug-clamp` | Буксир | 5 | 1 400 | буксирный захват (`HasTug`) | −1 (корма) |
| `util-drill-rig` | Буровая | 7 | 1 900 | буровая навеска (`HasDrill`) | −1 (корма) |

### 2.4. Окраска и эмблемы (без ассетов)

Палитры (`PaintPalette.Colors` — `0xRRGGBB`, 4 цвета): `palette-ash` «Пепел» (дефолт), `palette-rust`
«Ржавчина», `palette-ice` «Лёд», `palette-ember` «Угли». Схема `PaintScheme` хранит `PaletteId`,
`PrimaryColorIndex`, `SecondaryColorIndex`, `AccentColorIndex`, `EmblemId`.

Эмблемы-глифы: `emblem-arch` «Печать Архитектора» (`◈`, дефолт), `emblem-order` «Знак Ордена» (`☩`),
`emblem-syndicate` «Узел Синдиката» (`∞`), `emblem-clans` «Коготь Кланов» (`▲`).

### 2.5. Предустановки (`ShipyardPresets`)

| Id | Название | Корпус | Модули | Примечание |
|---|---|---|---|---|
| `preset-reference` | «Эталон» | `hull-shuttle` | `cabin-basic`, `engine-kite`, `wings-stub`, без навески | точно совпадает с `ShipPhysicsProfile.Default` |
| `preset-courier` | «Курьер» | `hull-sparrow` | `cabin-basic`, `engine-sipper`, `wings-vector`, трюм + сканер | быстрый, 33 трюма |
| `preset-miner` | «Шахтёр» | `hull-shuttle` | `cabin-basic`, `engine-kite`, `wings-braced`, трюм + буровая | 65 трюма, `HasDrill` |
| `preset-frigate` | «Канонир» | `hull-frigate` | `cabin-armored`, `engine-hearth`, `wings-braced`, щит + импульс | 4 оружейных гнезда в боевом профиле |
| `preset-cruiser` | «Око» | `hull-cruiser` | `cabin-armored`, `engine-hearth`, `wings-braced`, луч + щит + сканер + импульс + буксир | 5 слотов, `HasTug` |

Все предустановки проходят валидацию; часть из них намеренно получает предупреждения (например,
«Канонир» — `ManeuverDeficit`, «Шахтёр» — `Overweight`), что не мешает использовать их как стартовые.

---

## 3. Формулы

Единицы — как в физике V2 (`docs/physics-v2-implementation.md`): масса условная, длина AU, время —
игровые секунды, тяга — масса·AU/с², `v_e` — AU/с. Константы — в `ShipyardRules`; ссылочные значения
совпадают с `ShipPhysicsProfile.Default`.

- **Сухая масса:** `m_сух = m_корпус + m_кабина + m_двигатель + m_крылья + Σ m_навеска`.
- **Топливо:** `m_топл = бак_корпуса + Σ бак_навески`.
- **Снаряжённая масса без груза:** `m₀ = m_сух + m_топл`.
- **Масса с грузом:** `m(m_гр) = m₀ + max(0, m_гр)` (отрицательный/нечисловой груз считается нулём).
- **Трюм:** `трюм = трюм_корпуса + Σ трюм_навески` (целое, единицы груза).
- **Тяга и истечение:** `F = тяга_двигателя`, `v_e = v_e_двигателя`.
- **Δv (Циолковский):** `Δv = v_e·ln(m₀/m_сух)`; с грузом:
  `Δv(m_гр) = v_e·ln((m_сух + m_гр + m_топл)/(m_сух + m_гр))` (через `Astro.RocketDeltaV`).
- **Расход и время горения:** `mdot = F/v_e` (`Astro.MassFlowRate`), `t_гор = m_топл/mdot` (эталон ≈ 60 с).
- **Ускорение:** `a₀ = F/m₀` (`SpeedAcceleration` в профиле равен `a₀`); с грузом `F/(m₀ + m_гр)`.
- **Предельная скорость:** `MaxSpeed = MaxSpeed_двигателя · скорость_корпуса · скорость_крыльев`.
- **Манёвренность:** `k_масс = (50 / m_сух)^0.5`,
  `k_манёвр = манёвр_корпуса · манёвр_крыльев · k_масс`,
  `MaxAngularRate = 1.8·k_манёвр`, `AngularAcceleration = 5.0·k_манёвр`,
  `TurnResponsiveness = 14.0·k_манёвр`,
  `AngularDamping = 3.0·устойчивость_корпуса·устойчивость_крыльев`.
  Полномочия осей и доли латеральной/обратной тяги — эталонные константы `1.0 / 0.35 / 0.9`, `1.0`, `1.0`.
- **Стоимость:** `Σ цены` корпуса, кабины, двигателя, крыльев и навески.
- **Ремонт:** `ceil(стоимость · (1 − прочность/100) · 0.35)` (прочность клампится в 0..100; при 100 — 0).
- **Бой (совместимость с `DarkSpace.Core.Combat`):** берётся базовый `ShipCombatProfile` корпуса из
  `ShipCombatCatalog`; кабина добавляет броню (кламп ≤ 0.9), прочность, уклонение (кламп ≤ 0.8), дальность
  и скорость захвата; щитовые модули — ёмкость на сектор и регенерацию; сканер — дальность/скорость
  захвата; оружейные модули добавляют `WeaponBlueprint` с уникальным Id `{moduleId}-{индекс}`.
  `ToCombatProfile` возвращает валидный профиль (`Validate()`).

### 3.1. Эталонная сборка (сверка с `ShipPhysicsProfile.Default`)

| Параметр | Значение |
|---|---:|
| `DryMass` / `FuelMass` / `TotalMass` | 50 / 50 / 100 |
| `Thrust` / `ExhaustVelocity` | 0.45 / 0.54 |
| `DeltaV` | `0.54·ln 2 = 0.37429947750237047` AU/с |
| `MassFlowRate` / время горения | `0.45/0.54 = 0.8333…` / ≈ 60 с |
| `InitialAcceleration` = `SpeedAcceleration` | `0.45/100 = 0.0045` AU/с² |
| `MaxSpeed` | 0.02 AU/с |
| `AngularAcceleration` / `MaxAngularRate` | 5.0 / 1.8 |
| `AngularDamping` / `TurnResponsiveness` | 3.0 / 14.0 |
| `PitchAuthority` / `YawAuthority` / `RollAuthority` | 1.0 / 0.35 / 0.9 |
| `CargoCapacity` | 50 (`WorldSimulation.TradeCargoCapacity`) |

`ToPhysicsProfile()` для дефолтной сборки проходит `Validate()` и совпадает с эталоном (допуск 1e-12;
`F/m₀` отличается от литерала `0.0045` на 1 ulp, что проверяется тестом с явным допуском).

---

## 4. Публичный API (кратко)

```csharp
using DarkSpace.Core.Shipyard;
using DarkSpace.Core.Combat;

// Сборка по умолчанию / предустановка
ShipBuild build = ShipyardSystem.CreateDefault();
ShipBuild courier = ShipyardSystem.CreatePreset(ShipyardPresets.CourierId);
bool ok = ShipyardSystem.TryCreatePreset("preset-frigate", out ShipBuild? frigate);

// Замена/установка/снятие (при отказе build не меняется)
ShipyardOperationResult r = ShipyardSystem.SetEngine(build, ShipyardCatalog.HeavyEngineId);
if (!r.Accepted)
{
    // r.Code == ShipyardIssueCode.IncompatibleWithHull, r.Message — русская причина
}
ShipyardSystem.InstallUtility(build, ShipyardCatalog.CargoPodId);
ShipyardSystem.ReplaceUtility(build, 0, ShipyardCatalog.FuelTankId);
ShipyardSystem.RemoveUtility(build, 0);
ShipyardSystem.SetPaint(build, ShipyardCatalog.RustPaletteId, 0, 1, 3, ShipyardCatalog.SyndicateEmblemId);
ShipyardSystem.SetCondition(build, 42.5);
ShipyardSystem.Rename(build, "Пыльный змей");

// Валидация, предупреждения и ТТХ
ShipyardEvaluation evaluation = ShipyardSystem.Evaluate(build);
bool valid = evaluation.Validation.IsValid;
IReadOnlyList<ShipyardValidationIssue> errors = evaluation.Validation.Errors;
IReadOnlyList<ShipyardValidationIssue> warnings = evaluation.Validation.Warnings;
ShipDerivedStats? stats = evaluation.Stats;          // null при ошибках
ShipDerivedStats exact = ShipyardSystem.ComputeStats(build); // бросает InvalidOperationException при ошибках

// Формулы с грузом и ремонт
double mass = exact.MassWithCargo(50.0);
double dv = exact.DeltaVWithCargo(50.0);
double accel = exact.InitialAccelerationWithCargo(50.0);
double repair = exact.RepairCost;
double repairAtHalf = exact.RepairCostForCondition(50.0);

// Маппинг в физику и бой (без изменения golden)
var physics = exact.ToPhysicsProfile(); // ShipPhysicsProfile
ShipCombatProfile combat = ShipyardSystem.ToCombatProfile(build, "my-ship", "Пыльный змей");

// Сохранение/загрузка
ShipyardSaveState save = ShipyardSystem.CaptureSave(build);
string json = ShipyardSystem.ToJson(build);
ShipBuild restored = ShipyardSystem.ReadJson(json);
bool parsed = ShipyardSystem.TryReadJson(json, out ShipBuild? maybe);
```

### 4.1. Коды отказов и предупреждений (`ShipyardIssueCode`)

Отказы: `UnknownModule`, `MissingModule`, `WrongModuleCategory`, `IncompatibleWithHull`,
`UtilityNotAllowed`, `UtilitySlotLimitExceeded`, `DryMassBudgetExceeded`, `CostBudgetExceeded`,
`UnknownPalette`, `PaletteIndexOutOfRange`, `UnknownEmblem`, `InvalidCondition`, `InvalidUtilityIndex`,
`InvalidArgument`.
Предупреждения: `Overweight` (сухая масса > 85 % бюджета корпуса), `ThrustDeficit` (`a₀ < 0.75·0.0045`),
`ManeuverDeficit` (`MaxAngularRate < 0.75·1.8`), `LayoutImbalance` (`|Σ смещений| ≥ 3`).
Сообщения — русские, числа в инвариантной культуре.

### 4.2. `ShipyardSaveState`

Поля: `schemaVersion`, `catalogVersion`, `name`, `hullId`, `cabinId`, `engineId`, `wingsId`, `utilityIds[]`,
`paletteId`, `primaryColorIndex`, `secondaryColorIndex`, `accentColorIndex`, `emblemId`,
`hullConditionPercent`. `FromSave`:

- `null` → `ArgumentNullException`; несовместимая `schemaVersion` → `InvalidDataException`;
- неизвестные/несовместимые корпус/кабина/двигатель/крылья заменяются дефолтными для выбранного корпуса
  (`CreateDefault`-совместимыми);
- навеска: неизвестные, не-навесные и несовместимые по маске записи отбрасываются, лишние слоты
  обрезаются, при превышении бюджета массы/стоимости модули снимаются с конца;
- неизвестная палитра/эмблема → дефолтные; индексы цветов клампятся в `0..Colors.Count−1`;
- пустое имя → «Сборка», длина обрезается до 32 символов; нечисловая/вне-диапазона прочность
  нормализуется/клампится в `0..100`;
- результат всегда проходит `Validate()` (при неисправимой ошибке возвращается дефолтная сборка).

---

## 5. Тесты и результаты

Новые тесты (xUnit, headless, без сети/Godot/системных часов/случайности):

- `tests/UnitTests/ShipyardCatalogTests.cs` — уникальность Id и валидность всех модулей, наличие всех типов
  навески, ссылки совместимости на существующие корпуса, палитры/эмблемы без ассетов, уникальность и
  валидность предустановок, совпадение дефолтной сборки с эталонной предустановкой.
- `tests/UnitTests/ShipyardBuildTests.cs` — сборка по умолчанию, замена кабин/двигателей/корпусов,
  отказы по категории/неизвестности/совместимости с русскими причинами и неизменностью сборки,
  установка/замена/снятие навески, лимит слотов, запрет типов навески для корпуса, раздельные бюджеты
  массы и стоимости, покраска и её отказы, прочность/название, невалидные сборки.
- `tests/UnitTests/ShipyardDerivedStatsTests.cs` — сверка дефолтной сборки с `ShipPhysicsProfile.Default`
  и `WorldSimulation.TradeCargoCapacity`, `ToPhysicsProfile`, формулы Циолковского с грузом и клампы,
  влияние трюма/бака/крыльев/корпусов, боевые ТТХ из `ShipCombatCatalog` и `ToCombatProfile`, роли
  предустановок, предупреждения `Overweight`/`ThrustDeficit`/`ManeuverDeficit`/`LayoutImbalance`.
- `tests/UnitTests/ShipyardPersistenceTests.cs` — JSON round-trip и сохранение ТТХ, camelCase и
  инвариантная культура, отказ на пустых/битых/неподдерживаемых данных, нормализация неизвестных
  модулей/окраски/эмблем/прочности/имени, отбрасывание сверхбюджетной навески, клампы.
- `tests/UnitTests/ShipyardDeterminismTests.cs` — два одинаковых прогона дают идентичные JSON/ТТХ/предупреждения,
  сообщения не зависят от текущей культуры, скан исходников `src/Core/Shipyard` на запрещённые API
  (`System.Random`, `DateTime`, `Guid`, `GetHashCode`, `Environment.TickCount`, `Godot`, `Console.WriteLine`).

**Результаты (2026-12-16, локально Windows, .NET SDK 10.0.114, цель net8.0):**

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений, 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj` — **1629/1629 пройдено** (из них 30 новых `Shipyard*`).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **33/33 пройдено**.
- Godot не запускался; существующие файлы и golden-сценарий не менялись.

---

## 6. Что НЕ входит в Phase 0 (следующие фазы)

- UI-гараж станции (экран сборки, слоты, превью, покупка/продажа модулей, ремонт за кредиты).
- 3D-модель/процедурная геометрия корабля по модулям, отрисовка палитр и эмблем на модели/в HUD.
- Интеграция в `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden-сценарий, `CommandType`/
  `CommandCodec`, тик и HUD (включая влияние массы/Δv на полёт — это отдельная фаза с ручным ревью golden).
- Сетевая синхронизация сборок в коопе, роли экипажа и права на переоборудование.
- Сейв v2 / `SaveGame` / миграции: модуль отдаёт только собственный DTO `ShipyardSaveState` с
  `schemaVersion = 1`.
- Экономика модулей (цены рынка, износ, разборка, чертежи, крафт), тюнинг/апгрейды внутри класса,
  реактор как отдельный модуль (в Phase 0 двигатель совмещает тягу и энергетику).
- Балансовая доводка чисел каталога по плейтесту и точная привязка к мапперу единиц боя/физики.

---

## 7. Риски и открытые вопросы

1. **Баланс** — массы/цены/множители стартовые; при плейтесте возможны правки данных каталога без
   изменения API (версия каталога и схемы позволят мигрировать сейвы).
2. **1 ulp у `F/m₀`** — `0.45/100` не совпадает бит-в-бит с литералом `0.0045`; тесты используют явный
   допуск 1e-12. При маппинге в `WorldSimulation` это не влияет на golden, пока golden использует
   `ShipPhysicsProfile.Default`, а не пересобранный профиль.
3. **Единицы боя** — боевые ТТХ наследуют условные единицы `DarkSpace.Core.Combat` Phase 0; при
   интеграции потребуется согласование с AU/км (как отмечено в `docs/combat-phase0.md`).
4. **Совместимость** — списки корпусов и маски навески захардкожены в каталоге; расширение каталога
   требует обновления тестов совместимости и, возможно, `CatalogVersion`.
5. **Нормализация сейва** — `FromSave` молча чинит битые данные (замена модулей/отбрасывание навески);
   если в будущем нужен строгий режим для античита/сети, стоит добавить отдельный метод с ошибками.
6. **Предупреждения** — пороги (85 % массы, 75 % тяги/манёвренности, смещение ≥ 3) подобраны по
   каталогу Phase 0 и могут быть уточнены после появления UI-гаража.
