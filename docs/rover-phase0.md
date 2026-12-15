# Dark Space — ровер: Phase 0 (ядро)

**Дата:** 2026-12-15
**Статус:** Phase 0 реализована как автономный детерминированный модуль `src/Core/Rover/**`
(namespace `DarkSpace.Core.Rover`). В `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden,
UI, сеть и `SaveGame` **не интегрирована**; существующие файлы не менялись.
**Основание:** `ROADMAP.md` (P0.7, волна 2 — «Роверы на всех сажаемых планетах»), `docs/inventory-survival-plan.md`
(§7), `docs/inventory-phase0.md`, `docs/landing-plan.md` (локальные км сайта), `AGENT.md`.
**Область изменений:** только новые файлы `src/Core/Rover/*.cs`, `tests/UnitTests/Rover*.cs`,
`docs/rover-phase0.md`.

---

## 1. Что реализовано

- **Модель ровера** `RoverState`: локальные координаты `(X, Z)` в км от сайта, высота `Y`, курс `HeadingDeg`,
  скорость `SpeedKmH`, наклон `PitchDeg`/`RollDeg`, батарея (`BatteryCharge`/`BatteryCapacity`/`BatteryPercent`),
  прочность корпуса, прочность и энергия буровой навески (`ToolEnergy`/`ToolEnergyMax`), состояние/режим
  (`RoverCondition`), апгрейды (`RoverUpgrade`), грузовой отсек `ItemContainer` (8 слотов / 60 кг по умолчанию —
  как в Phase 0 инвентаря), прогресс/счётчик циклов бура, таймер застревания.
- **Детерминированное движение** `RoverSystem.Step` по фиксированному тику: газ/руль/тормоз/фары/бур,
  высота и уклон по `PlanetTerrain` в локальных км сайта, сцепление и гравитация планеты, ограничение
  скорости на склоне, предельный уклон, опрокидывание, застревание, износ корпуса, границы участка (2 км)
  и зона возврата к кораблю (50 м), точное нулевое состояние покоя.
- **Батарея:** ёмкость 100 ед. (+50 % апгрейдом), расход на тягу, движение, фары, бур, простой электроники;
  рекуперация на спуске (по уклону, скорости и гравитации) при торможении/отсутствии тяги вперёд;
  при нуле — `Unpowered`, тяга/фары/бур недоступны; зарядка `AddBatteryCharge`/`FullRecharge`.
- **Грузовой отсек:** совместим с `DarkSpace.Core.Inventory.ItemContainer`/`ItemStack`/`ItemDefs`;
  атомарные переносы «личный инвентарь ↔ ровер», «трюм корабля ↔ ровер» с `InventoryResult`
  (коды `TooHeavy`, `NoFreeSlot`, `EmptySlot`, `SlotOutOfRange`, `InvalidCount`, `SameContainer` и т.д. —
  без молчаливых отказов).
- **Апгрейды:** багажник (+8 слотов, +40 кг), шины (сцепление/проходимость/меньше износа и штрафа склона),
  фары (радиус света 30 → 65 м, расход 0.5 → 0.3 ед./с), буровая навеска (добыча, буфер энергии инструмента),
  батарея (+50 % ёмкости).
- **Прочность/износ/ремонт:** износ корпуса от пробега и шероховатости поверхности, урон при опрокидывании,
  износ бура за завершённый цикл; `Repair` ремкомплектами (по 25 % корпусу и буру), `Recover` — снятие
  опрокидывания/застревания без ремонта и телепорта; `Wrecked` блокирует движение до ремонта.
- **Добыча буром:** детерминированно от `(siteSeed, position, toolTier)` через `BiomeResourceTable.RollNode`,
  проверка тира (причина `TierTooLow`), места в грузе (`CargoFull`/`TooHeavy`) до расхода энергии, расход
  батареи и буфера инструмента, износ навески, цикл 1 с, работа только на стоянке; для газовых гигантов
  ресурсов нет.
- **Сохранение:** `RoverSaveState` (JSON camelCase, инвариантная культура, `schemaVersion = 1`) +
  `CaptureSave`/`FromSave`/`ToJson`/`ReadJson`/`TryReadJson` с валидацией, клампами и отбрасыванием
  некорректных данных.
- **Unit-тесты:** `tests/UnitTests/RoverTestKit.cs`, `RoverMovementTests.cs`, `RoverCargoDrillTests.cs`,
  `RoverPersistenceTests.cs` — 31 тест.

### Файлы модуля

| Файл | Основные типы |
|---|---|
| `RoverEnums.cs` | `RoverUpgrade`, `RoverCondition`, `RoverErrorCode` |
| `RoverConfig.cs` | `RoverConfig`, `RoverSurfaces` |
| `RoverTerrain.cs` | `RoverTerrainSample`, `RoverTerrain` |
| `RoverModels.cs` | `RoverInput`, `RoverContext`, `RoverState`, `RoverResult`, `RoverStepResult` |
| `RoverSystem.cs` | `RoverSystem`: `Step`, апгрейды, ремонт, зарядка, возврат, бур, переносы груза |
| `RoverSaveState.cs` | DTO сохранения + JSON camelCase/invariant |
| `RoverSystem.Persistence.cs` | `CaptureSave`, `FromSave`, `ToJson`, `ReadJson`, `TryReadJson` |

---

## 2. Публичный API (кратко)

```csharp
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;
using DarkSpace.Core.Rover;

RoverConfig config = RoverConfig.Default;            // можно копировать через with { ... }
RoverState rover = RoverSystem.CreateState(config);  // 8 слотов / 60 кг, батарея 100/100, корпус 100

// Контекст: планета + посадочная площадка (локальные км сайта)
var context = new RoverContext(planet, landingSite);

// Один фиксированный тик (60 Гц: RoverTestKit.Tick = 1/60; dt ∈ (0; 0.25])
var input = new RoverInput(Throttle: 1.0, Steer: 0.2, Brake: 0.0, Headlights: true, Drill: false);
RoverStepResult step = RoverSystem.Step(rover, input, 1.0 / 60.0, context, config);
// step.Valid, step.Condition, step.SpeedKmH, step.BatteryUsed/Regen, step.SlopeDeg, step.PitchDeg/RollDeg,
// step.TerrainHeightKm, step.SlopeSpeedLimitKmH, step.HeadlightsOn/Range, step.BoundaryReached,
// step.AtShip, step.RolloverTriggered, step.Stuck, step.Drill, step.Message

// Запросы/утилиты
double batteryPercent = rover.BatteryPercent;
double speedAbs = rover.AbsoluteSpeedKmH;
double dist = rover.DistanceFromShipKm;
double climbDeg = RoverSystem.GetMaxClimbableSlopeDeg(PlanetType.Rocky, rover.Upgrades, config);
double slopeLimit = RoverSystem.GetSlopeSpeedLimitKmH(15.0, rover.Upgrades, config);
RoverTerrainSample sample = RoverSystem.SampleTerrain(rover, context, config);

// Апгрейды / ремонт / зарядка / возврат
RoverResult up1 = RoverSystem.ApplyUpgrade(rover, RoverUpgrade.CargoRack, config);
RoverResult up2 = RoverSystem.ApplyUpgrade(rover, RoverUpgrade.Tires, config);
RoverResult up3 = RoverSystem.ApplyUpgrade(rover, RoverUpgrade.Headlights, config);
RoverResult up4 = RoverSystem.ApplyUpgrade(rover, RoverUpgrade.Drill, config);
RoverResult up5 = RoverSystem.ApplyUpgrade(rover, RoverUpgrade.Battery, config);
RoverResult repair = RoverSystem.Repair(rover, repairKits: 2, config);
RoverResult recover = RoverSystem.Recover(rover, config);
RoverResult charge = RoverSystem.AddBatteryCharge(rover, 25.0, config);
RoverResult full = RoverSystem.FullRecharge(rover, config);
RoverResult home = RoverSystem.ReturnToShip(rover, config);
bool atShip = RoverSystem.IsAtShip(rover, config);

// Груз: совместимость с Phase 0 инвентаря (атомарно, с причиной отказа)
InventorySystem inventory = StarterKit.CreateForSurface(planet.Type);
InventoryResult toRover = RoverSystem.LoadFromInventory(inventory, StorageKind.Personal, 0, 4, rover);
InventoryResult fromRover = RoverSystem.UnloadToInventory(inventory, 0, 2, StorageKind.ShipHold, rover);
InventoryResult direct = RoverSystem.AddCargo(rover, ItemDefs.StoneId, 3);

// Бур: детерминированный бросок от (siteSeed, position, toolTier) и номера цикла
int nodeIndex = RoverSystem.DeriveNodeIndex(siteSeed, planet.Type, rover.X, rover.Z, config.NodeCellSizeKm);
BiomeResourceRoll? roll = RoverSystem.RollDrillResource(
    planet.Type, siteSeed, rover.X, rover.Z, config.DrillTier, cycleIndex: 0, config.NodeCellSizeKm);

// Сохранение / загрузка (будущий сейв)
string json = RoverSystem.ToJson(rover, config);
RoverState restored = RoverSystem.ReadJson(json, config);
bool ok = RoverSystem.TryReadJson(json, out RoverState? maybeRestored, config);
```

### Результаты операций

- `RoverResult(Success, Code, Message, ItemId, Amount, Delta, Progress01, CycleCompleted)`:
  при успехе `Code == RoverErrorCode.None`; при отказе — конкретный код (`NoBattery`, `NoDrill`,
  `DrillBroken`, `ToolDepleted`, `TooFast`, `TierTooLow`, `CargoFull`, `TooHeavy`, `AlreadyAtMaximum`,
  `NoRepairKits`, `AlreadyInstalled`, `UnknownUpgrade`, `RolledOver`, `Wrecked`, `InvalidParameter`,
  `NotLandable`) и русский текст причины.
- `RoverStepResult` несёт итог тика и вложенный `Drill` (`RoverResult`); для газового гиганта
  `Valid = false`, состояние не меняется, `Drill.Code = NotLandable`.
- Переносы груза возвращают `InventoryResult` Phase 0 (код + русский текст).

---

## 3. Локальные км сайта и рельеф

Соглашения взяты из `docs/landing-plan.md`:

- **X** — восток, **Y** — вверх, **Z** — юг (север = −Z), начало координат — точка сайта на поверхности.
- Курс: `0°` — север (`-Z`), `90°` — восток (`+X`); направление хода
  `forward = (sin heading, −cos heading)` в плоскости `(X, Z)`.
- Базис сайта: `east = normalize(Z_планеты × siteDir)`, `north = normalize(siteDir × east)`,
  `south = −north`; на полюсе — детерминированный запасной базис.
- Для точки `(x, z)`: `s = √(x² + z²)`, `θ = s / R_км` (`R_км = ScaleModelV2.Planet(type).RadiusKm`),
  `tangent = (east·x + south·z) / s`,
  `dir = siteDir·cos θ + tangent·sin θ`.
- Высота: `E = PlanetTerrain.ElevationKm(planet, dir)`; относительная `h = (E − site.ElevationKm) · padBlend(s)`,
  где `padBlend = 0` при `s ≤ 0.03 км` (плоский диск площадки 30 м), `1` при `s ≥ 0.08 км`,
  между ними — smoothstep. Локальная высота:
  `y = (R_км + h)·cos θ − R_км`.
- **Уклон и наклон:** конечные разности с шагом `0.01 км` (10 м) по локальной высоте:
  `gx = (H(x+ε,z) − H(x−ε,z)) / 2ε`, `gz = (H(x,z+ε) − H(x,z−ε)) / 2ε`.
  `SlopeDeg = atan(√(gx²+gz²))`;
  `PitchDeg = atan(gx·sin h + gz·(−cos h))` (в гору по курсу — положителен);
  `RollDeg = atan(gx·cos h + gz·sin h)` (правый борт выше — положителен).
- `RoverTerrain.HeightKm`/`Sample` для газового гиганта бросают `ArgumentOutOfRangeException`;
  `RoverSystem.Step` проверяет `EnvironmentTable.IsLandable` заранее и возвращает недействительный тик
  без исключения и без мутации состояния.

---

## 4. Кинематическая модель движения

Все величины на тик `dt` (секунды), скорости внутри — м/с, координаты — км.

1. **Сцепление и тяга.** Поверхностный коэффициент `μ_surf = RoverSurfaces.Friction(type)`
   (Rocky 1.0, Oceanic 0.9, Desert 0.8, Jungle 0.8, Ice 0.5, Volcanic 0.9, Toxic 0.8, Radioactive 0.95,
   Exotic 0.9), шины умножают на `TireGripMultiplier = 1.25`.
   `g = GravityG · StandardGravityMps2` (9.80665), где `GravityG` — `PlanetData.Gravity`, а при
   нечисловом/неположительном значении — `ScaleModelV2.PlanetSurfaceGravityG(type)`.
   Предел трения: `a_traction = BaseGrip(0.55) · μ_surf · tireGrip · g`.
   Ускорение двигателя: `a_engine = EngineAcceleration(4.5) · (1 − 0.25 · cargoWeight/cargoMax)`.
   Тяга ограничена `±a_traction`. Если уклон впереди круче предела сцепления
   `atan(BaseGrip · μ_surf · tireGrip)` (28.8° на камне, 34.5° с шинами, 15.4° на льду), тяга в эту
   сторону не создаётся (колёса буксуют).
2. **Силы вдоль курса.** Гравитационная составляющая `a_grav = −g · sin(PitchDeg)` (в гору тормозит,
   под гору разгоняет). Тормоз: `brakeDecel = Brake · a_traction · 1.4`. Сопротивление качению:
   `rollingDecel = 0.03 · g` (действует при движении и как статическое удержание на месте).
   Интегрирование полу-неявное: при остановке знак скорости не перескакивает через ноль без внешней силы;
   при `|v| < 0.002 м/с` и нулевом газе скорость обнуляется точно.
3. **Ограничение скорости.** `maxForward = 36 км/ч`, `maxReverse = 12 км/ч`;
   множитель склона `clamp(1 − 0.025 · SlopeDeg · (шины ? 0.75 : 1), 0.35, 1)`.
   Скорость клампится к `±maxForward/Reverse · slopeFactor`.
4. **Поворот.** При `|v| > 0.05 м/с`:
   `turn = 75 °/с · Steer · (1 − 0.45·|v|/maxForward) · steerEff · sign(v)`,
   `steerEff = clamp(μ_surf · (шины ? 1.15 : 1), 0.4, 1)`. Задний ход меняет знак разворота.
   Курс нормализуется в `[0; 360)`.
5. **Перемещение и границы.** `Δs = v·dt/1000` км; при выходе за `SiteRadiusKm = 2.0 км` позиция
   клампится на окружность, радиальная скорость наружу обнуляется, `BoundaryReached = true`.
   Зона возврата к кораблю: `DistanceFromShipKm ≤ ShipReturnRadiusKm = 0.05 км` (`AtShip`, `IsAtShip`).
   `ReturnToShip` переносит в точку сайта без изменения груза/апгрейдов/заряда.
6. **Опрокидывание.** Если после перемещения `SlopeDeg > RolloverSlopeDeg(34°) + (шины ? 6° : 0)`
   и `|v| > RolloverMinSpeedKmH(4 км/ч)`, ровер переходит в `RolledOver`, скорость 0, корпус теряет
   `15 %`, дальнейшее движение и бур блокируются до `Recover`.
7. **Застревание.** Если при `|Throttle| > 0.2` и `|SpeedKmH| < 0.2` в течение `2 с` (и есть заряд/корпус)
   выставляется `Stuck`; движение/задний ход по-прежнему доступны, `Recover` сбрасывает таймер.
8. **Износ корпуса.** За пробег: `wear = |Δs_км| · 0.05 %/км · Roughness(type) · (шины ? 0.8 : 1)`.
   При `HullPercent ≤ 0` — `Wrecked`, движение и бур блокируются до ремонта.

---

## 5. Батарея, фары, энергия инструмента

- Ёмкость: `100 ед.` (`RoverConfig.GetBatteryCapacity`), апгрейд `Battery` → `×1.5 = 150 ед.`
- Расход за тик (`ед./с`, умножается на `dt`):
  - простой электроники: `0.02`;
  - тяга (при `|Throttle| > 0` и заряде > 0): `1.2 · |Throttle| · (0.3 + 0.7 · v/maxForward) · roughness`,
    где `roughness = RoverSurfaces.Roughness(type) · (шины ? 0.8 : 1)`;
  - движение: `0.8 · (v/maxForward)²`;
  - фары: `0.5 ед./с` (улучшенные — `0.3 ед./с`, радиус 30 → 65 м);
  - бур: `1.5 ед./с` (см. §7).
- **Рекуперация на спуске:** при движении под уклон (`−sign(v)·sin(PitchDeg) > 0`), торможении или
  отсутствии тяги вперёд (`Brake > 0` или тяга двигателя ≤ 0):
  `regen = 6.0 · max(0, −sign(v)·sin(PitchDeg)) · |v|/maxForward · GravityG · dt`,
  ограничивается свободной ёмкостью батареи; учитывается отдельно в `BatteryRegen`, а `BatteryUsed`
  считает только фактически израсходованное.
- При `BatteryCharge ≤ 0` — `Condition = Unpowered` (если не `Wrecked`/`RolledOver`), тяга, фары и бур
  отключаются; `AddBatteryCharge`/`FullRecharge` возвращают `Normal`.
- **Энергия инструмента:** буровая навеска имеет буфер `ToolEnergy` (0..100 ед.), расходуется буром
  `4.0 ед./с`; пустой буфер — отказ `ToolDepleted`. Буфер восстанавливается при установке навески и
  `FullRecharge` (у корабля/станции).

---

## 6. Груз, апгрейды, ремонт

| Апгрейд | Эффект |
|---|---|
| `CargoRack` | `+8` слотов и `+40 кг` к грузовому отсеку (8/60 → 16/100), слоты и стаки сохраняются один в один |
| `Tires` | `×1.25` сцепление/предел уклона, `×0.75` штраф скорости на склоне, `×0.8` износ и расход тяги, `+6°` порог опрокидывания, `×1.15` эффективность руля |
| `Headlights` | радиус света 30 → 65 м, расход 0.5 → 0.3 ед./с |
| `Drill` | буровая навеска: `ToolEnergyMax = 100`, прочность 100 %, доступна добыча |
| `Battery` | ёмкость батареи `×1.5` (100 → 150), текущий заряд не увеличивается |

- Грузовой отсек — `ItemContainer(StorageKind.Rover, slots, maxWeightKg)`; по умолчанию `8 / 60 кг`
  (`InventorySystem.DefaultRoverSlots` / `DefaultRoverWeightKg`).
- `LoadFromInventory` / `UnloadToInventory` принимают `InventorySystem` и `StorageKind.Personal`/`ShipHold`
  (для `Personal` обновляются быстрые слоты), атомарны: при отказе целевой контейнер откатывается,
  предметы остаются у источника. Подарочные коробки переносятся только целиком.
- `ApplyUpgrade` принимает ровно один флаг из `RoverUpgrade`; `None`, маска из нескольких флагов или
  неизвестные биты — `UnknownUpgrade`, повтор — `AlreadyInstalled`.
- `Repair(state, repairKits, config)`: при полном исправности — `AlreadyAtMaximum`, при 0 комплектов —
  `NoRepairKits`; каждый комплект восстанавливает по 25 % корпусу и буру (если установлен), лишние не
  расходуются. Если корпус был разрушен и восстановлен > 0 — `Wrecked` снимается (кроме `RolledOver`).
- `Recover`: снимает `RolledOver`/`Stuck`, обнуляет скорость, таймер застревания и прогресс бура;
  для разрушенного корпуса — отказ `Wrecked`.

---

## 7. Добыча буром

1. **Номер узла:** ячейка сетки `0.05 км` (50 м): `cellX = floor(x / cell)`, `cellZ = floor(z / cell)`.
   `hash = SeedHelper.Combine(siteSeed, "rover-drill-node", (uint)planetType, (ulong)cellX, (ulong)cellZ)`,
   `nodeIndex = hash & 0x7FFF_FFFF`. Для цикла `k` используется `(nodeIndex + k) & 0x7FFF_FFFF`.
2. **Бросок:** `BiomeResourceTable.RollNode(planetType, siteSeed, nodeIndex + k, toolTier)` — таблицы
   биомов Phase 0 (включая редкости и требуемые тиры); для газового гиганта/пустой таблицы — `null`.
   Публичный `RollDrillResource` зависит только от `(planetType, siteSeed, x, z, toolTier, cycleIndex, cell)`.
3. **Цикл:** `DrillCycleSeconds = 1.0 с`; прогресс копится в `DrillProgressSeconds`. В начале каждого
   тика бур проверяет условия **до** расхода энергии и только потом списывает энергию.
4. **Условия и причины отказа:** `NoDrill` (нет навески), `DrillBroken` (прочность 0), `TooFast`
   (`|SpeedKmH| > 0.5` — бур работает только на стоянке), `NoBattery` (заряд ≤ 0 или не хватает на тик),
   `ToolDepleted` (буфер инструмента пуст/не хватает), `TierTooLow` (тир бура ниже требуемого для
   выпавшего ресурса), `CargoFull`/`TooHeavy` (ресурс не помещается — проверяется до списания энергии).
   `RolledOver`/`Wrecked` также блокируют бур.
5. **Завершение цикла:** в груз добавляется `roll.ItemId × roll.Amount` через `ItemContainer.TryAdd`;
   `DrillCycleCount++`, прочность навески `−1 %`, прогресс переносится на следующий цикл.
6. **Тир:** по умолчанию `RoverConfig.DrillTier = ToolTier.MkII` (настраивается через `with`); на редких
   ресурсах, требующих Mk-III, бур вернёт `TierTooLow` без расхода энергии. Буровая навеска не выбирает
   режим мультитула: она берёт любой ресурс биома, для которого хватает тира.

---

## 8. JSON-сохранение и валидация

`RoverSystem.CaptureSave(state, config)` → `RoverSaveState`:

```json
{
  "schemaVersion": 1,
  "x": 0.012, "z": -0.034, "y": 0.0001,
  "headingDeg": 12.5, "speedKmh": 8.2, "pitchDeg": -0.01, "rollDeg": 0.02,
  "batteryCharge": 88.5, "batteryCapacity": 150,
  "hullPercent": 99.9, "drillDurabilityPercent": 97,
  "toolEnergy": 92, "toolEnergyMax": 100,
  "upgrades": 21, "condition": 0,
  "drillProgressSeconds": 0.4, "drillCycleCount": 3, "stuckTimerSeconds": 0,
  "headlightsOn": true,
  "cargo": { "capacitySlots": 16, "maxWeightKg": 100, "slots": [ { "itemId": 27, "count": 7, ... }, null ] }
}
```

- System.Text.Json, `PropertyNamingPolicy = CamelCase`, `WriteIndented = false`, инвариантная культура;
  `AllowReadingFromString`, комментарии и висячие запятые допускаются.
- `RoverSaveState.FromJson`/`RoverSystem.ReadJson` бросают `InvalidDataException` на пустой/битый JSON,
  `null`, массив, отсутствующую (`0`) или несовместимую `schemaVersion`; `TryReadJson`/`TryFromJson`
  возвращают `false` без исключений; `null`-аргумент `ReadJson` — `ArgumentNullException`.
- Валидация/клампы `FromSave`:
  - `upgrades` маскируются `RoverUpgrade.All`; ёмкость батареи и вместимость груза пересчитываются из
    конфигурации и валидных апгрейдов (не из подделанных чисел сейва), заряд клампится `0..capacity`;
  - координаты: нечисловые → 0, позиция клампится в круг `SiteRadiusKm`; `Y` нечисловой → 0;
    курс нормализуется в `[0; 360)`; скорость клампится `±2×` пределов; наклон `[−90; 90]`;
  - `HullPercent`, `DrillDurabilityPercent` клампятся `0..100`; `StuckTimerSeconds ≥ 0`;
    `DrillProgressSeconds` `0..DrillCycleSeconds`; `DrillCycleCount` `0..1e9`;
  - без апгрейда `Drill` буфер инструмента и прогресс обнуляются; с ним `ToolEnergyMax` канонический
    `DrillToolMaxEnergy`, `ToolEnergy` клампится `0..max`;
  - состояние: неизвестный `Condition` → `Normal`; `HullPercent ≤ 0` → `Wrecked` (скорость 0, фары выкл.);
    `BatteryCharge ≤ 0` → `Unpowered` (фары выкл.); `Unpowered` с зарядом > 0 → `Normal`;
  - груз: неизвестные предметы и `count ≤ 0` отбрасываются; `count` клампится в `1..StackMax`
    (коробка всегда 1 шт.), износ `0..100`, энергия `0..MaxEnergy`; у не-коробок `giftId`/`extraWeight`
    обнуляются; стаки, не помещающиеся в `MaxWeightKg`, отбрасываются в порядке слотов.

---

## 9. Тесты и результаты

Новые тесты (xUnit, headless, без сети/Godot/системного времени/недетерминированного ГПСЧ):

- `tests/UnitTests/RoverTestKit.cs` — помощники: планеты/контекст сайта, `StepMany`, сравнение с допуском.
- `tests/UnitTests/RoverMovementTests.cs` — состояние по умолчанию (8/60, батарея 100), покой и расход
  простоя, разгон/торможение/расход батареи, гравитация и шины/предел уклона, замер рельефа и плоская
  площадка, ограничение скорости на склоне, руль в дуге и задним ходом, опрокидывание и `Recover`,
  граница участка и возврат к кораблю, все типы планет (газовый гигант отклоняется без мутации),
  детерминизм двух прогонов (600 тиков сценария + совпадение JSON), застревание и `Recover`,
  невалидный `dt`/нечисловой ввод, исключение рельефа для газового гиганта.
- `tests/UnitTests/RoverCargoDrillTests.cs` — загрузка/выгрузка с личным инвентарём, лимит веса и
  атомарный отказ `TooHeavy`, лимит слотов `NoFreeSlot`, багажник (+8/+40 и повтор), все апгрейды и
  некорректные маски, детерминизм `DeriveNodeIndex`/`RollDrillResource` и проверка тира, добыча
  (ресурс, батарея, энергия инструмента, износ, два цикла), все причины отказа бура (включая
  `TooHeavy` без лишнего расхода энергии и `TierTooLow`), ремонт/`AlreadyAtMaximum`/`NoRepairKits`,
  разрушенный корпус и ремонт, разряд/`Unpowered`/зарядка, фары и апгрейд, рекуперация на спуске.
- `tests/UnitTests/RoverPersistenceTests.cs` — JSON round-trip (состояние, груз, апгрейды, инструмент),
  совпадение JSON после продолжения симуляции, битый JSON/несовместимая схема/`null`, клампы и
  отбрасывание повреждённых полей/предметов/перевеса, нормализация `Wrecked`/`Unpowered`/`RolledOver`,
  независимость сериализации от культуры (`en-US`/`ru-RU`).

**Результаты (2026-12-15):**

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений, 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj` — **1398/1398 пройдено** (из них 31 новый `Rover*`).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **31/31 пройдено**.
- В `src/Core/Rover/**` нет `System.Random`, `DateTime.Now`, `Environment.TickCount`, `Guid.NewGuid`,
  `string.GetHashCode`, `Math.Pow/Exp`, ссылок на Godot; смешивание сидов — только `SeedHelper`,
  таблицы ресурсов — `BiomeResourceTable`/`DeterministicRandom`.

---

## 10. Что НЕ входит в Phase 0

- Интеграция в `WorldSimulation`/`SimulationSnapshot`/`SnapshotDigest`/golden (`darkspace-snapshot-v8+`),
  команды `DeployRover`/`BoardRover`/`ExitRover`/`DriveRover`/`LoadRover` и сетевую валидацию.
- UI и управление на поверхности: модель/рендер ровера, камера, HUD (скорость/батарея/груз/фары),
  ввод с клавиатуры/геймпада, звук, анимации, подсветка узлов.
- Сейв `SaveGame` v2/`SaveMigrations` и подключение `RoverSaveState` к общему сейву; проверка
  подарочных коробок в грузе ровера по реестру `GiftRegistry` (сейчас `giftId`/`extraWeight`
  переносятся как непрозрачные данные).
- Генерация/истощение узлов на поверхности (`SurfaceNode`), визуальные маркеры, добыча мультитулом
  и совместная игра с пассажирами ровера.
- Влияние среды/выживания (температура, буря, радиация) на батарею/корпус/экипаж, столкновения с
  камнями/фауной, вода/лава как непроходимые зоны, дороги и сцепление с конкретными текстурами.
- Точная физика твёрдых тел/подвески/колёс: модель кинематическая, с полу-неявным интегрированием
  продольной скорости и формулами трения.

---

## 11. План встраивания без ломки golden

1. **Сначала только ядро и команды.** Добавить `WorldSimulation.Rover.cs` (partial), команды
   `DeployRoverCommand`/`BoardRoverCommand`/`ExitRoverCommand`/`DriveRoverCommand`/`LoadRoverCommand`
   в `CommandType`/`CommandCodec`; состояние ровера меняется только по команде/тику в `Landed`.
   До появления ровера в сценарии (`Deployed == false`) ветка не выполняется.
2. **Изолированные сиды.** Сид узлов бура уже производный (`siteSeed + "rover-drill-node" + ...`);
   для команд/узлов поверхности использовать отдельные теги, не затрагивая порядок бросков
   `PlanetGenerator`, `StationMarket`, `MissionGenerator` и golden-сценарий полёта.
3. **Снимок — последними полями и новой версией digest.** `RoverSnapshot` добавлять в конец
   `SimulationSnapshot` только вместе с поднятием `FormatVersion` (`darkspace-snapshot-v8+`);
   в golden-сценарии ровер не развёрнут/пуст, поэтому старые значения полей не меняются, но хэш
   снимка и digest пересчитываются и проходят **ручное ревью** (как при добавлении `Landing`).
   Никаких изменений существующих полей и порядка сериализации.
4. **Сейв.** `RoverSaveState` встраивается в `SaveGame` v2 как вложенный DTO с `schemaVersion = 1`;
   миграция v1 → v2 создаёт ровер по умолчанию, не меняя инвентарь/корабль.
5. **UI/сеть после ядра.** HUD и панель ровера читают только `RoverSnapshot`/команды; в коопе хост
   авторитетен, клиенты шлют `DriveRover`/`LoadRover`, сервер валидирует близость/тик и рассылает
   снимок. Сетевую синхронизацию координат квантовать (например, 1e-4 км / 0.1°), чтобы не зависеть
   от последних битов `Math.Sin/Cos` на разных платформах.
6. **Порядок проверок.** Сначала unit-тесты модуля + `dotnet test` обоих проектов; затем ручное
   ревью golden/снимка; затем UI/сеть отдельными коммитами.

---

## 12. Риски и открытые вопросы

1. **Локальные склоны `PlanetTerrain` очень пологие.** Шум задан на сфере планеты (R ≈ 3.4–25 тыс. км),
   поэтому на масштабе участка 2 км градиенты высоты малы (доли градуса); ограничение скорости на склоне,
   рекуперация и опрокидывание на реальном рельефе срабатывают редко (порог опрокидывания 34°). Для
   геймплея, вероятно, понадобится локальная детализация рельефа (производный локальный шум) — это
   изменение `PlanetTerrain`/визуала следующей фазы, а не этого модуля.
2. **Баланс констант** (расход батареи, скорость 36 км/ч, радиус участка 2 км, цикл бура 1 с, урон
   опрокидывания 15 %, ремонт 25 %/комплект) — стартовые значения для плейтеста; все вынесены в
   `RoverConfig` и могут меняться через `with { ... }` без ломки API/сохранений.
3. **Тир бура.** Навеска по умолчанию Mk-II; ресурсы, требующие Mk-III (редкоземы, обсидиан), дают
   `TierTooLow`. Нужно ли добавить апгрейд тира навески или выдавать Mk-III в следующей фазе — решить
   при интеграции с крафтом/контрактами.
4. **Энергия инструмента.** Буфер `ToolEnergy` (100 ед., расход 4 ед./с) — отдельный ресурс навески,
   заряжается установкой/`FullRecharge`; баланс и необходимость отдельного буфера (вместо питания
   только от батареи) стоит проверить в плейтесте.
5. **Апгрейд `Battery`** добавлен по плану (`+50 %`), хотя в кратком списке задачи перечислены четыре
   апгрейда; при необходимости его можно не выдавать, API от этого не зависит.
6. **Кросс-платформенный детерминизм.** Внутри тика используются `Math.Sin/Cos/Atan/Sqrt`; на одном
   рантайме/платформе прогоны идентичны (проверено тестом), но для сети/реплеев между Linux/Windows
   координаты и JSON стоит квантовать перед снимком/сравнением golden.
7. **Подарочные коробки в грузе ровера.** `RoverSaveState` сохраняет `giftId`/`extraWeightKg` без
   проверки по `GiftRegistry` (его нет в модуле ровера); при интеграции с `InventorySystem` валидировать
   ссылки/анти-дюп на уровне общего сейва.
8. **Совместимость инвентаря.** Базовые 8 слотов / 60 кг совпадают с `InventorySystem.DefaultRover*`;
   при апгрейде багажника используется собственный `ItemContainer` ровера, а не `InventorySystem.Rover`
   (он фиксирован 8/60). При интеграции нужно либо выдавать `InventorySystem` динамический контейнер,
   либо использовать груз ровера как единственный источник истины.
