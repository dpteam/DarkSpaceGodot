# Dark Space — боевые подсистемы корабля: Phase 0 (ядро)

**Дата:** 2026-12-15
**Статус:** Phase 0 реализована как автономный детерминированный модуль `src/Core/Combat/**`
(namespace `DarkSpace.Core.Combat`). В `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden,
UI/HUD, сеть, `SaveGame` и `CommandType`/`CommandCodec` **не интегрирована**; существующие файлы не менялись.
**Основание:** `ROADMAP.md` (P0 «energy banks, heat, shields, weapon banks», P4 «лазеры/тепло/энергия/ракеты/ECM»),
`AGENT.md`, `docs/physics-v2-implementation.md`.
**Область изменений:** только новые файлы `src/Core/Combat/*.cs`, `tests/UnitTests/Combat*Tests.cs`,
`docs/combat-phase0.md`.

---

## 1. Что реализовано

- **Энергия** `EnergyBank`-модель в состоянии корабля: три шины ENG/SYS/WEP с ёмкостью, зарядом и
  регенерацией от пипсов (как в Elite). Распределение 4 пипсов проверяется по профилю; недопустимое — отказ.
- **Тепло** `Heat`: нагрев от импульсов/лучей/ракет, щитов и двигателя; охлаждение с множителем среды;
  перегрев выше порога включает блокировку оружия, лучи прерываются, после остывания блокировка снимается.
- **Щиты** `Shields`: 3 или 4 сектора (нос/корма/борт; либо левый/правый борт), запас на сектор,
  задержка после удара, регенерация из капаситора SYS, нагрев при регенерации, пробой (bleedthrough)
  и переполнение в корпус.
- **Корпус и броня** `Hull`/`Armor`: прочность, плоское снижение урона бронёй, уничтожение с очисткой
  активных систем.
- **Оружейные банки** `WeaponBanks`: импульсные лазеры (выстрел/кулдаун/энергия/тепло), лучи
  (непрерывный урон и расход в секунду), ракетные установки (захват, боезапас, время полёта, ECM-срыв),
  ECM/контрмеры (заряды, длительность, кулдаун).
- **Профили/blueprints** `ShipCombatProfile`/`ShipCombatCatalog`: четыре класса с балансом и лором
  Ордена Хранителей, Синдиката Пустоты, Свободных Кланов (пиратов) и «Архитектора-16».
- **Команды** `CombatCommand`/`CombatCommandResult`: `SetPowerDistribution`, `FireWeapon`, `LaunchMissile`,
  `ToggleEcm`, `Aim`/target. Любой отказ — причина `CombatRejectReason` и русский текст (молчаливых отказов нет).
- **Детерминированный шаг** `CombatSystem.Step(state, command, dt, context)` с потоком бросков из
  `DeterministicRandom`/`SeedHelper` от `(context.RngSeed, "combat-step", Tick)`. Без `System.Random`,
  `DateTime.Now`, `Guid.NewGuid`, `GetHashCode` и Godot.
- **Применение урона** `CombatSystem.ApplyDamage(state, DamagePacket)`: атакующий шаг возвращает пакеты урона,
  защищающийся применяет их к своим щитам/корпусу. Это позволяет позже связать несколько кораблей без
  изменения оружейной логики.
- **JSON-сохранение** `CombatSaveState` + `CombatSystem.CaptureSave/ToJson/FromSave/ReadJson/TryReadJson`:
  camelCase, инвариантная культура, `schemaVersion = 1`, клампы и отбрасывание некорректных данных.
- **Unit-тесты** `tests/UnitTests/Combat*Tests.cs` — 45 тестов (детерминизм, энергия, тепло, щиты,
  оружие, ракеты, ECM, урон/уничтожение, JSON, инварианты).

### Файлы модуля

| Файл | Основные типы |
|---|---|
| `CombatEnums.cs` | `PowerBus`, `ShieldArc`, `WeaponKind`, `DamageKind`, `CombatFaction`, `CombatCommandKind`, `CombatRejectReason`, `CombatEventType` |
| `CombatGeometry.cs` | `CombatRules`, `CombatGeometry`, `CombatContext`, `ShieldGeometry` |
| `ShipCombatProfile.cs` | `WeaponBlueprint`, `ShipCombatProfile` (+`Validate`) |
| `ShipCombatCatalog.cs` | `ShipCombatCatalog` (4 профиля, Id-константы, `Find/Get`) |
| `CombatCommand.cs` | `CombatCommand`, `CombatCommandResult`, внутренние русские сообщения |
| `CombatModels.cs` | `CombatEvent`, `DamagePacket`, `DamageResult`, `CombatStepResult` |
| `CombatState.cs` | `CombatState`, `WeaponSlotState`, `ActiveMissile` |
| `CombatSystem.cs` | `CreateState`, `EvasionOf`, `Step`, `ApplyDamage`, внутренние правила |
| `CombatSaveState.cs` | DTO сохранения + JSON camelCase/invariant |
| `CombatSystem.Persistence.cs` | `CaptureSave`, `ToJson`, `FromSave`, `ReadJson`, `TryReadJson` |

---

## 2. Публичный API (кратко)

```csharp
using DarkSpace.Core.Combat;
using DarkSpace.Core.Data;

// Профили и состояние
ShipCombatProfile profile = ShipCombatCatalog.Get(ShipCombatCatalog.OrderCenserId);
CombatState ship = CombatSystem.CreateState(profile, shipId: "player");
CombatState pirate = CombatSystem.CreateState(ShipCombatCatalog.FreeClanRustClawId, "pirate");

// Геометрия/контекст шага (позиции/ориентации в условных единицах Phase 0)
var self = CombatGeometry.FromPosition(new Vector3D(0, 0, 320), new Vector3D(0, 0, -1));
var target = CombatGeometry.FromPosition(new Vector3D(0, 0, 0), new Vector3D(0, 0, 1));
var context = new CombatContext(
    self,
    target,
    AmbientCoolingMultiplier: 1.0,
    EngineLoad: 0.0,
    TargetEvasion: CombatSystem.EvasionOf(pirate),
    TargetEcmActive: pirate.EcmActive,
    RngSeed: 0xC0BA7UL);

// Команды
CombatStepResult shot = CombatSystem.Step(
    ship,
    CombatCommand.FireWeapon(weaponIndex: 0),
    dt: 0.05,
    context);
CombatSystem.Step(ship, CombatCommand.SetPowerDistribution(eng: 1, sys: 1, wep: 2), 0.05, context);
CombatSystem.Step(ship, CombatCommand.Aim(targetId: 2), 0.05, context);
CombatSystem.Step(ship, CombatCommand.ToggleEcm(), 0.05, context);
CombatSystem.Step(ship, CombatCommand.FireWeapon(weaponIndex: 1), 0.05, context); // луч вкл/выкл
CombatSystem.Step(ship, CombatCommand.LaunchMissile(launcherIndex: -1), 0.05, context);

// Урон: пакеты атакующего применяются к защищающемуся
foreach (DamagePacket packet in shot.DamagePackets)
{
    DamageResult damage = CombatSystem.ApplyDamage(pirate, packet);
}

// HUD-чтение (только чтение)
double wep = ship.WepCharge / ship.Profile.WepCapacity;
double heat = ship.Heat / ship.Profile.MaxHeat;
double foreShield = ship.GetShield(ShieldArc.Fore);
bool overheated = ship.Overheated;
bool locked = ship.Locked;
double lockProgress = ship.LockProgress;
int missilesLeft = ship.Weapons[2].AmmoRemaining;

// Сохранение/загрузка
string json = CombatSystem.ToJson(ship);
CombatState restored = CombatSystem.ReadJson(json);
bool ok = CombatSystem.TryReadJson(json, out CombatState? maybeNull);
```

### Результат шага

`CombatStepResult`:

- `Tick` — номер обработанного шага (значение до инкремента `CombatState.Tick`);
- `CommandResult` — `CombatCommandResult?` (`Accepted`, `Reason`, `Message`) или `null`, если команды не было;
- `Events` — `CombatEvent` в порядке возникновения (для журнала/звука/HUD);
- `DamagePackets` — пакеты урона, которые нужно применить к целям через `ApplyDamage`.

`CombatRejectReason`: `InvalidCommand`, `InvalidPowerDistribution`, `InvalidWeaponIndex`, `WrongWeaponType`,
`NoTarget`, `InvalidTarget`, `ShipDestroyed`, `Overheated`, `Cooldown`, `NoEnergy`, `NoAmmo`,
`OutsideFiringArc`, `TooClose`, `OutOfRange`, `NoLock`, `TargetJammed`, `NoEcmCharges`, `EcmCooldown`.

`CombatEventType`: `Aimed`, `PowerDistributionChanged`, `WeaponFired`, `BeamStarted/Stopped`,
`WeaponHit/Missed`, `LockAcquired/Lost`, `MissileLaunched/Hit/Evaded`, `EcmActivated/Deactivated`,
`ShieldHit/Depleted/Restored`, `HullHit`, `ShipDestroyed`, `Overheated/OverheatEnded`.

---

## 3. Профили кораблей и оружие

| Id профиля | Корабль | Фракция | Класс | Корпус | Броня | Щиты | Пипсы | Особенность |
|---|---|---|---:|---:|---:|---:|---|---|
| `order-censer` | «Кадило Ордена» | Орден Хранителей | Frigate | 240 | 20 % | 3×90 | 1/1/2 | луч «Хранителя», «Анафема» |
| `syndicate-quiet` | «Тихий барыш» | Синдикат Пустоты | Trader | 170 | 12 % | 4×70 | 2/1/1 | 3 заряда ECM, «Накладная» |
| `freeclan-rustclaw` | «Ржавый коготь» | Свободные Кланы (пираты) | Scout | 120 | 8 % | 4×45 | 1/1/2 | высокая уклончивость, два импульса |
| `architect-inquisition` | «Око Архитектора» | Архитектор | Cruiser | 360 | 30 % | 4×110 | 1/1/2 | «Луч Отладки», дальний захват |

Оружие (условные единицы Phase 0; при интеграции маппер выберет км/AU):

| Корабль | Оружие | Тип | Урон | Дальность | Сектор | Кулдаун | Энергия | Тепло | Боезапас |
|---|---|---|---:|---|---:|---:|---:|---:|---:|
| Орден | Импульс «Кадило» | Pulse | 24 | 0–900 (opt. 300) | ±20° | 0.45 с | 10 | 6 | — |
| Орден | Луч Хранителя | Beam | 16/с | 0–700 (opt. 250) | ±12° | 0.5 с | 9/с | 4.5/с | — |
| Орден | Ракета «Анафема» | Missile | 95 | 100–1400 | ±35° | 3.0 с | 8 | 8 | 4 |
| Синдикат | Импульс «Комиссия» | Pulse | 18 | 0–800 (opt. 250) | ±22° | 0.40 с | 8 | 4.5 | — |
| Синдикат | Луч «Тихий груз» | Beam | 13/с | 0–650 (opt. 200) | ±15° | 0.5 с | 7.5/с | 3.5/с | — |
| Синдикат | Ракета «Накладная» | Missile | 70 | 80–1300 | ±32° | 2.5 с | 6 | 6 | 6 |
| Пираты | Импульс «Десятина» | Pulse | 20 | 0–750 (opt. 200) | ±24° | 0.38 с | 8 | 6.5 | — |
| Пираты | Импульс «Металлолом» | Pulse | 12 | 0–600 (opt. 150) | ±26° | 0.32 с | 5 | 4 | — |
| Пираты | Ракета «Абордаж» | Missile | 80 | 80–1100 | ±34° | 2.2 с | 5 | 7 | 3 |
| Архитектор | Луч Отладки | Beam | 22/с | 0–1000 (opt. 350) | ±10° | 0.6 с | 11/с | 5.5/с | — |
| Архитектор | Импульс «Автоответчик» | Pulse | 28 | 0–1100 (opt. 350) | ±16° | 0.50 с | 12 | 7 | — |
| Архитектор | Ракета «Катехизис» | Missile | 110 | 120–1600 | ±30° | 3.5 с | 10 | 9 | 3 |

`WeaponBlueprint.Validate()` проверяет положительный урон, корректные диапазоны (`MinRange ≤ OptimalRange ≤ MaxRange`),
сектор `(0;180]`, кулдаун/энергию/тепло `≥ 0`, `AmmoMax ≥ −1`, точность `(0;1]`, falloff `[0;0.95]`,
пробой `[0;1]`; у ракет — скорость и конечный боезапас; у лучей — ненулевой расход энергии.

---

## 4. Формулы

### 4.1. Энергия

- Ёмкости/базовый регенерат задаются профилем: `WepCapacity/WepRechargePerSecond`, `Sys…`, `Eng…`.
- `PipScale(p) = 0.5 + 0.5·p` для `p ∈ [0;4]` (0 пипсов — 0.5×, 4 — 2.5×).
- Регенерация шины за шаг: `Δ = BaseRecharge · PipScale(pips) · dt`, заряд клампится в `[0; Capacity]`.
- Распределение: каждый пипс `∈ [0;PowerPips]`, сумма ровно `PowerPips` (по умолчанию 4).
- Двигатель: `EngCharge -= EngineDrainPerSecond·EngineLoad·dt` (не ниже нуля).

### 4.2. Тепло и перегрев

- Добавление: `Heat = min(MaxHeat, max(0, Heat + amount))`.
- Источники: импульс/ракета — `HeatPerUse` за применение; луч — `HeatPerUse·dt`; щиты —
  `ShieldRegenHeatPerPoint` за восстановленную единицу; двигатель — `EngineHeatPerSecond·(0.5+EngineLoad)·dt`.
- Охлаждение: `Heat = max(0, Heat − CoolingPerSecond·AmbientCoolingMultiplier·dt)`, множитель среды `[0;4]`.
- Перегрев: при `Heat ≥ OverheatThreshold` включается `Overheated = true`, `OverheatLockoutRemaining = OverheatLockoutSeconds`;
  все активные лучи прерываются и получают кулдаун. Пока `Overheated`, `FireWeapon`/`LaunchMissile` отклоняются.
- Восстановление: на шагах без нового срабатывания `OverheatLockoutRemaining -= dt`; когда таймер `≤ 0`
  и `Heat < OverheatThreshold`, флаг снимается (событие `OverheatEnded`).

### 4.3. Щиты и урон

- Урон пакета `A` делится на пробой и щитовую часть: `bleed = A·bleedFraction`,
  `shieldPart = A − bleed`.
- Поглощение сектором: `absorbed = min(ShieldArc, shieldPart)`, `overflow = shieldPart − absorbed`.
- В корпус: `hullRaw = bleed + overflow`, `hullDamage = hullRaw·(1 − ArmorMitigation)`,
  `ArmorMitigation ∈ [0;0.9]`.
- Любое попадание обнуляет/перезапускает `ShieldRegenDelayRemaining = ShieldRegenDelaySeconds`.
- После задержки каждый повреждённый сектор восстанавливается:
  `desired = min(Capacity − Current, ShieldRegenPerSecond·dt)`;
  `affordable = min(desired, SysCharge / ShieldRegenEnergyPerPoint)`;
  `SysCharge -= affordable·ShieldRegenEnergyPerPoint`; щит получает `affordable`, тепло —
  `affordable·ShieldRegenHeatPerPoint`.
- Сектор определяется по направлению на атакующего в локальной системе защищающегося:
  сравниваются проекции на `Forward` и `Right = Up × Forward`; при доминировании носа/кормы — `Fore/Aft`,
  иначе `Port/Starboard`. У 3-секторного корабля `Starboard` нормируется в `Port` (объединённый борт).

### 4.4. Точность и захват

- Уклонение: `clamp(BaseEvasion + EvasionPerEngPip·ENG pips, 0, MaxEvasion=0.8)`.
- Множитель дальности `RangeFactor(d)`: `1` до `OptimalRange`, линейно убывает до `1 − RangeFalloff`
  к `MaxRange`.
- Прямой огонь (импульс/луч):
  `hitChance = BaseAccuracy · RangeFactor · (1 − 0.35·angle/FiringArcDegrees) · (1 − evasion) · ecmFactor`,
  `ecmFactor = 0.6` при `TargetEcmActive`, иначе `1`; результат клампится в `[0;1]`.
- Ракета: `hitChance = BaseAccuracy · (1 − min(0.8, evasion + (ECM ? 0.4 : 0)))`.
- Время полёта: `max(MissileMinFlightSeconds, distance / MissileSpeed)`; при попадании создаётся
  `DamagePacket` с `DamageKind.Explosive` и пробоем ракеты.
- Захват: в пределах `LockMaxRange` и `LockConeDegrees` прогресс растёт на `LockRatePerSecond·dt`,
  вне — падает на `LockDecayPerSecond·dt`. `LockProgress ≥ 1` → `Locked = true` + событие `LockAcquired`.
- ECM цели полностью блокирует набор захвата и срывает уже полученный (`LockLost`), а также даёт
  штраф к точности/ракетам. Смена цели сбрасывает захват и выключает лучи.

### 4.5. Порядок шага

1. Проверка `dt` и уничтожения; при уничтоженном корабле — только отказ команды и инкремент `Tick`.
2. Детерминированный ГСЧ шага: `DeterministicRandom(SeedHelper.Combine(RngSeed, "combat-step", Tick))`.
3. Применение команды (проверки → расход → бросок → события/пакеты).
4. Двигатель (расход ENG, нагрев), регенерация ENG/SYS/WEP.
5. Захват цели.
6. Активные лучи (расход, бросок, урон за `dt`, нагрев).
7. Ракеты в полёте (таймер, бросок, пакет/событие).
8. Регенерация щитов (задержка, SYS-энергия, нагрев).
9. Охлаждение, снятие перегрева, таймеры ECM и кулдауны оружия.
10. Клампы инвариантов, `Tick++`.

---

## 5. Сохранение и валидация

`CombatSaveState` (`schemaVersion = 1`, `catalogVersion = 1`) хранит: `shipId`, `profileId`, `tick`,
корпус/тепло/перегрев, пипсы и заряды шин, массив щитов (4 индекса), задержку регена, цель/захват,
ECM, список оружейных гнёзд и ракет в полёте. JSON — camelCase, числа/строки в инвариантной культуре.

`FromSave`:

- несовместимая `schemaVersion`, неизвестный `profileId`, `null` → `InvalidDataException`;
- `shipId` пустой → `"ship"`, длиннее 64 → обрезается; `tick < 0` → 0;
- `NaN/∞` и отрицательные значения клампятся/обнуляются; корпус — `[0;MaxHull]`, тепло — `[0;MaxHeat]`,
  заряды — `[0;Capacity]`, щиты — `[0;CapacityPerArc]` (лишние секторы — 0);
- невалидные пипсы → стартовые из профиля; невалидные цель/захват/ECM/таймеры нормализуются;
- оружейные записи восстанавливаются по индексу и `weaponId`; чужие/битые игнорируются, отсутствующие
  гнёзда берутся из профиля; боезапас клампится, `−1` — без боезапаса;
- ракеты: проверяются индекс пусковой, тип, `weaponId`, положительный урон, конечное время; список
  ограничен 32 записями; дубликаты/чужие цели отбрасываются;
- уничтоженный корабль очищает лучи, ракеты, захват, цель и ECM.

`TryReadJson`/`TryFromJson` не бросают исключений и возвращают `false` для пустых/битых данных.
Round-trip детерминирован: `ToJson(state) == ToJson(ReadJson(ToJson(state)))`, а продолжение тиков после
загрузки совпадает с непрерывным прогоном (проверено тестом `Persistence_SaveLoadEachTenTicks_MatchesUninterruptedRun`).

---

## 6. Как позже подключить (следующие фазы)

**В тик `WorldSimulation`** (отдельной фазой, без изменения golden сейчас):

1. Добавить `CombatState` (или несколько) в состояние симуляции; создать при старте рейса/встречи из
   `ShipCombatCatalog` и производного сида `(worldSeed, runSeed, encounterId)`.
2. На каждом фиксированном тике собрать `CombatContext` из позиций/ориентаций кораблей мира
   (`CombatGeometry` — после маппера единиц), `TargetEvasion = CombatSystem.EvasionOf(target)`,
   `TargetEcmActive = target.EcmActive`, `EngineLoad` из тяги/режима, `AmbientCoolingMultiplier` из среды.
3. Вызвать `CombatSystem.Step` для каждого корабля с его командой (или `null`), затем раздать
   `DamagePackets` через `CombatSystem.ApplyDamage` адресатам (детерминированный порядок по `ShipId`/индексу).
4. Очереди команд: команда боевой подсистемы → `IGameCommand` с `PlayerId/Sequence`; хост-авторитарно
   проверяет владельца/роль и применяет в тике; клиенты не мутируют боевое состояние.

**Снимок/сеть/HUD**:

- добавить `CombatSnapshot` последними полями (энергия/пипсы, тепло/перегрев, щиты по дугам, корпус,
  оружейные банки с боезапасом/кулдауном/лучом, `TargetId`/`LockProgress`/`Locked`, ECM, ракеты),
  поднять версию `darkspace-snapshot-vN` и вручную пересмотреть golden;
- HUD читает **только** `CombatState`/снимок: полосы `WepCharge/WepCapacity`, `SysCharge`, `EngCharge`,
  шкалу `Heat/MaxHeat` и `Overheated`, секторы `ShieldArcs` + `Profile.ShieldArcCount`/`ShieldCapacityPerArc`,
  `HullHp/MaxHull`, список `Weapons` с `WeaponBlueprint.Name/Kind/AmmoMax`, `CooldownRemaining`, `BeamActive`,
  `LockProgress/Locked`, `EcmActive/EcmChargesRemaining`, `ActiveMissiles.Count`, `Destroyed`;
- события `CombatEvent` — готовый источник строк/звуков (попадания, лучи, перегрев, захват, ECM, щит/корпус).

---

## 7. Что НЕ входит в Phase 0

- Интеграция в `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`/golden, снимок и сеть.
- `CommandType`/`CommandCodec` и мультиплеерная валидация боевых команд (включая роли экипажа).
- UI/HUD (energy banks/heat/shields/weapon banks/docking lights), звук, частицы, модели кораблей и оружия.
- `SaveGame`/`SaveMigrations`/`PlayerState`: модуль отдаёт только собственный DTO `CombatSaveState`.
- NPC-тактики, фракции/полиция/розыск, абордаж, PvP, урон модулям, ремонт, апгрейды, экономика трофеев.
- Настоящая ориентация оружейных гнёзд, линия видимости/окклюзия, вертикальные дуги щитов (Phase 0 — 4 дуги
  в плоскости рыскания), площадь/осколки, критические попадания, перегрев от входящего урона.
- Согласование единиц с `AU/κ` физики V2: в Phase 0 дальности — условные единицы; маппер появится при интеграции.

---

## 8. Тесты и результаты

Новые тесты (xUnit, headless, без сети/Godot/`DateTime.Now`/`System.Random`):

- `tests/UnitTests/CombatCoreTests.cs` — каталог/лор/валидация профилей, баланс классов, инициализация состояния,
  детерминизм двух прогонов (JSON/события/урон), влияние сида, распределение пипсов, регенерация шин,
  расход энергии на выстрел и отказ при пустом WEP, нагрев/охлаждение/среда, нагрузка двигателя,
  перегрев/блокировка/восстановление, перегрев луча, геометрия и нормирование секторов, поглощение/задержка/регенерация
  щитов, пробой/переполнение/броня, 3-секторная схема, лимит SYS-энергии, нагрев от щитов, уничтожение корабля,
  отказ команд после уничтожения, проверка аргументов, инварианты смешанного 400-шагового сценария.
- `tests/UnitTests/CombatWeaponsTests.cs` — индексы/типы оружия/цель, сектор/дальность/мин. дистанция без расхода,
  попадание/промах импульса, падение урона и точности от дистанции, точность от угла/уклонения/ECM,
  луч (вкл/выкл, энергия, тепло, урон за тик, кулдаун, остановка вне дальности/без энергии),
  набор/распад/срыв захвата ECM, смена цели, ракеты (захват, пуск, боезапас, время полёта, попадание/промах,
  ECM-срыв), ECM (заряды, кулдаун, автозавершение, отсутствие зарядов), применение пакета к нужному сектору.
- `tests/UnitTests/CombatPersistenceTests.cs` — JSON round-trip и продолжение тиков, camelCase/инвариантность,
  битый/неподдерживаемый JSON, клампы и отбрасывание битых записей, нечисловые значения, нормализация
  уничтоженного корабля, отсутствующие списки и лимит 32 ракет, обрезка `shipId`, сохранение/загрузка каждые 10 тиков.

**Результаты (2026-12-15):**

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений, 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj` — **1413/1413 пройдено** (из них 45 новых `Combat*`).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **31/31 пройдено**.
- В `src/Core/Combat/**` нет `System.Random`, `DateTime.Now`, `Guid.NewGuid`, `Environment.TickCount`,
  `string.GetHashCode` и ссылок на Godot; случайность только через `DeterministicRandom`/`SeedHelper`.

---

## 9. Риски и открытые вопросы

1. **Баланс** — числа профилей стартовые: TTK/расход энергии/тепла требуют игровых замеров и, возможно,
   правок `WeaponBlueprint`/`ShipCombatProfile` без изменения API.
2. **Единицы Phase 0** условные; при интеграции нужно решить, использовать км, AU или отдельный боевой масштаб,
   и пересчитать дальности/скорости ракет/уклонение согласованно с физикой V2.
3. **Щитовая энергия SYS** настроена так, чтобы при 0–1 пипсах регенерация была ограничена капаситором;
   при массовых попаданиях возможен «голод» щитов — это игровое правило, но требует плейтеста.
4. **ECM** сейчас детерминированно срывает захват и даёт фиксированные штрафы (`0.6` к точности, `+0.4`
   к уклонению от ракет); возможны варианты «шанс срыва»/разные ECM-модули — отдельной итерацией.
5. **Захват** при уходе цели из конуса теряется мгновенно (событие `LockLost`), прогресс затем распадается;
   альтернатива — «льготное окно» удержания.
6. **Ракеты** в Phase 0 летят по таймеру и разрешаются в контексте текущей цели; нет геометрии подлёта,
   обхода препятствий, перехвата и нескольких целей у одной ракеты. Активные ракеты уничтоженного корабля сбрасываются.
7. **Дуги щитов** — 4 сектора в плоскости рыскания (плюс объединённый борт для 3-секторных); вертикальные
   верх/низ не выделены. Для HUD это упрощает индикатор, но меньше «3D-защиты».
8. **Луч** включается/выключается командой `FireWeapon`; урон и расход считаются по `dt` за тик. При очень
   больших `dt` возможны крупные пакеты урона — интеграция должна использовать фиксированный малый шаг.
9. **Сообщения событий** содержат числа в инвариантной культуре; локализация/форматирование для HUD —
   задача следующей фазы (сейчас строки уже готовы для журнала).
10. **Сейв/снимок**: `schemaVersion` и `catalogVersion` сохраняются, но миграции пока нет; при изменении
    каталога/формул потребуется версия схемы и правило совместимости. В общий сейв/снимок модуль не подключён.
