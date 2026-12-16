# Dark Space — Бедствия «Течи» Phase 0

**Дата:** 2026-12-16
**Статус:** Phase 0 реализована изолированно в `src/Core/Disasters/**` (namespace `DarkSpace.Core.Disasters`); в `WorldSimulation`, `SimulationSnapshot`, golden, сейв, сеть, UI и звук **не интегрирована**.
**Основание:** `ROADMAP.md` (волна 2 «Бедствия „Течи“»), `docs/events-disasters-story-ideas.md` (E01–E06, E13, E14), `docs/event-director-phase0.md` (образец Phase 0), `AGENT.md`.
**Область изменений:** только новые файлы `src/Core/Disasters/*.cs`, `tests/UnitTests/Disasters*Tests.cs`, `docs/disasters-phase0.md`. Существующие файлы ядра, тестов, UI, сети и документов не изменялись.

---

## 1. Что реализовано

Phase 0 — автономное детерминированное ядро корабельных бедствий «Течи» без влияния на игру:

- **каталог из 6 типов бедствий**: перегрев реактора (тепло/энергия), разгерметизация/пробоина (давление/O2), отказ гравитации, пожар, метеоритный обстрел/пробоины, радиационная вспышка; у каждого — категория, редкость, диапазон тяжести, зоны/отсеки корабля, скорость распространения/эффектов, пороги тревог/эскалации и доступные действия экипажа;
- **`ShipSystemsState`**: 6 отсеков (мостик, реактор, двигатель, шлюз, кубрик, трюм) с целостностью, давлением, кислородом, температурой, радиацией, пожаром, герметизацией и экранированием; тепло/мощность/глушение реактора; гравитация и таймер перезапуска; активные/телеграфируемые бедствия; кулдауны; общий статус корабля (включая эвакуацию fail-forward);
- **`DisasterSystem.Step(state, commands, dt, context)`**: фиксированный детерминированный шаг без `DateTime.Now` и `System.Random`; команды экипажа, распространение/затухание O2/тепла/пожара/радиации/давления, цепочки, эскалация, завершение бедствий, ремонт/восстановление, тревоги/события/уведомления как данные;
- **`DisasterDirector`**: детерминированный выбор бедствия, тяжести и отсека от `(worldSeed, runIndex, tick)` с весами редкости/тяжести, кулдаунами типов, паузой между бедствиями и лимитом одновременно активных;
- **`DisasterConfig` / `DisasterSaveState`**: JSON round-trip в camelCase с инвариантной культурой, версия схемы/контента/правил, строгая проверка структуры и клампы числовых значений;
- **43 unit-теста** `tests/UnitTests/Disasters*Tests.cs`.

### Файлы

| Файл | Основные типы |
|---|---|
| `DisasterEnums.cs` | `ShipCompartmentKind`, `ShipCompartmentMask`, `DisasterKind`, `DisasterCategory`, `DisasterSeverity`, `DisasterRarity`, `DisasterPhase`, `DisasterSource`, `DisasterAlarmLevel`, `DisasterAlarmMetric`, `DisasterEventKind`, `DisasterActionKind`, `DisasterActionFailReason`, `ShipStatus` |
| `DisasterSeeds.cs` | `DisasterSeedPurpose`, `DisasterSeeds` (SplitMix64-сиды от `(worldSeed, contentVersion, rulesetVersion, runIndex, tick, purpose, index)`) |
| `DisasterConfig.cs` | `DisasterConfig` — все пороги/скорости/веса/лимиты и `Normalize()` |
| `DisasterCatalog.cs` | `DisasterDefinition`, `DisasterActionDefinition`, `DisasterCatalog` — 6 типов, id-константы, коды/названия, `SeverityScale` |
| `ShipLayout.cs` | `ShipLayout` — линейная схема соседства отсеков |
| `ShipCompartmentState.cs` | `CompartmentState` — состояние отсека |
| `DisasterInstance.cs` | `DisasterInstance`, `DisasterRoll` |
| `ShipSystemsState.cs` | `ShipSystemsState` — состояние корабля, `Clone()`, кулдауны |
| `DisasterData.cs` | `DisasterContext`, `CrewCommand`, `DisasterCommandResult`, `DisasterEvent`, `DisasterNotification`, `DisasterAlarm`, `DisasterStepResult` |
| `DisasterSystem.cs` | `CreateState`, `Trigger`/`TryTrigger`, `Step`, выполнение команд, `FindActiveDisaster` |
| `DisasterSystem.Updates.cs` | Таймеры/телеграфы, реактор, гравитация, отсеки, метеориты, цепочки, эскалация, разрешение, статус/эвакуация |
| `DisasterSystem.Alarms.cs` | `ComputeEscalationMetric`, `BuildAlarms` |
| `DisasterSystem.Persistence.cs` | `CaptureSave`, `ToJson`/`WriteState`, `Restore`, `ReadJson`, `TryReadJson`, `SanitizeState` |
| `DisasterDirector.cs` | `DisasterDirector` — `RollAt`, `Roll`, `TrySpawn` |
| `DisasterSaveState.cs` | `DisasterSaveState` + вложенные DTO, JSON camelCase |

---

## 2. Схема отсеков

Отсеки в стабильном порядке (`ShipLayout.AllKinds` / `ShipCompartmentKind`):
`Bridge` (мостик), `Reactor` (реакторный), `Engine` (двигательный), `Airlock` (шлюз), `Quarters` (кубрик), `Hold` (трюм).

Соседство (для распространения пожара, утечки давления, запрета рекуперации у соседа пробоины):

```
Bridge — Quarters — Airlock — Hold — Reactor — Engine
```

- Перекрытый (`Sealed`) отсек не получает пожар от соседей, не теряет давление/O2 от соседней пробоины, получает радиацию с множителем `SealedRadiationFactor` (0.4); перекрытый реакторный отсек блокирует `DumpHeat` (причина `ValveClosed` — «клапан закрыт»).
- Разрушенный отсек (`Integrity <= 0`) имеет `Pressure = Oxygen = Fire = 0`; команды экипажа по нему отклоняются (`CompartmentDestroyed`); он исключается из выбора директора.

---

## 3. Каталог бедствий

Масштаб тяжести (`DisasterCatalog.SeverityScale`): `Minor = 0.6`, `Moderate = 1.0`, `Severe = 1.5`, `Critical = 2.2`.
Метрики тревог/эскалации — «чем больше, тем хуже», 0..100 (`PressureLoss = 100 − Pressure`, `OxygenLoss = 100 − O2`, `HullLoss = 100 − средняя целостность`, `GravityLoss = 100 − GravityLevel`, `PowerLoss = 100 − ReactorPower`).

| ID / тип | Категория | Редкость | Тяжесть | Отсеки | Телеграф, с | Кулдаун, с | Длительность, с | Основные параметры |
|---|---|---|---|---:|---:|---:|---|
| `reactor.overheat` / `ReactorOverheat` | `Thermal` | `Uncommon` | Minor..Critical | `Reactor` | 8 | 180 | до устранения | рост тепла `BaseRate=2.2·scale` %/с; нагрев отсека `SpreadRate=3.0·scale` °C/с; импульс `Magnitude=8·scale`; пороги `ReactorHeat` 70/90 |
| `hull.breach` / `HullBreach` | `Pressure` | `Common` | Minor..Critical | все | 10 | 150 | до устранения | утечка давления `BaseRate=6.5·scale` %/с; O2 `0.8×утечки`; урон целостности `0.4·scale`/с; соседям `BreachSpreadFraction=0.15` утечки; пороги `PressureLoss` 55/75 |
| `gravity.failure` / `GravityFailure` | `Gravity` | `Uncommon` | Minor..Severe | все | 7 | 210 | до перезапуска | гравитация → 0; перезапуск `GravityRestartSeconds=4` с; пороги `GravityLoss` 50/80 |
| `fire.compartment` / `Fire` | `Fire` | `Common` | Minor..Critical | все | 8 | 150 | до тушения | начальная интенсивность `Magnitude=18·scale`; распространение соседям `SpreadRate=2.5`/с при `Fire ≥ 35`; пороги `Fire` 20/50 |
| `meteor.barrage` / `MeteorBarrage` | `Impact` | `Rare` | Moderate..Critical | все | 12 | 300 | 12 | удар каждые `MeteorImpactIntervalSeconds=2.5` с: урон `Magnitude=6·scale`, шанс пробоины `MeteorBreachChancePermille=250`; пороги `HullLoss` 35/55 |
| `radiation.flash` / `RadiationFlash` | `Radiation` | `Rare` | Moderate..Critical | все | 15 | 360 | 18 | прирост радиации `BaseRate=7.5·scale`/с (закрытый отсек ×0.4, экран ×0.5), распад `1.5`/с; пороги `Radiation` 40/70 |

Пороги тревог в конфиге по умолчанию (высокая сторона «плохо»):
температура 45/70/100 °C; потеря давления 30/55/75; потеря O2 30/50/70; радиация 20/45/70; пожар 10/35/65; потеря корпуса 30/55/80; тепло реактора 50/70/88; потеря гравитации 50/90; потеря мощности 50/95.

Статус корабля по средней целостности: `Damaged ≤ 70`, `Critical ≤ 35`, `Evacuated ≤ 15` (пороги настраиваются и нормализуются). `Evacuated` — fail-forward: новые бедствия директором не запускаются, но шаг, течение эффектов и команды экипажа продолжаются; жёсткой смерти/удаления состояния нет.

### 3.1. Действия экипажа

| Действие | Требует энергии | Условие/эффект | Причины отказа |
|---|---|---|---|
| `SealCompartment` | нет | `Sealed = true` (мгновенно) | `CompartmentDestroyed`, `AlreadySealed` |
| `DumpHeat` | да | `ReactorHeat −= HeatDumpAmount (25)`, кулдаун 3 с | `CompartmentDestroyed`, `NoPower`, `ValveClosed` (реакторный отсек перекрыт), `Cooldown` |
| `ScramReactor` | нет | `ReactorScrammed = true`, `ReactorPower = 0`, нагрев реактора прекращается | `CompartmentDestroyed`, `AlreadyScrammed` |
| `RestartReactor` | нет | запуск после глушения, если `ReactorHeat ≤ 45` | `CompartmentDestroyed`, `ReactorNotScrammed`, `ReactorTooHot` |
| `Extinguish` | нет | `Fire −= 42·dt` | `CompartmentDestroyed`, `NoFire` |
| `EmergencyOxygen` | да | `O2 += 35·dt`, `Pressure += 17.5·dt` | `CompartmentDestroyed`, `NoPower`, `NotNeeded` (O2 уже 100) |
| `WeldBreach` | да | прогресс активной пробоины `+= 25·dt` (0..1); при 1.0 пробоина заваривается | `CompartmentDestroyed`, `NoBreach`, `NoPower` |
| `RepairCompartment` | да | `Integrity += 8·dt` (до 100) | `CompartmentDestroyed`, `NoPower`, `NotNeeded` |
| `Dosimetry` | нет | читает максимум радиации по борту в `LastDosimetryReading`/`LastDosimetryTick`, даёт отсеку экранирование 20 с (×0.5 к приросту) | `CompartmentDestroyed` |
| `RestartGravity` | да | запускает таймер перезапуска 4 с (идёт только при наличии энергии), по завершении `GravityLevel = 100` и `GravityFailure` закрывается | `CompartmentDestroyed` (мостик/целевой отсек), `NoPower`, `NotNeeded`, `AlreadyInProgress` |

Неизвестное действие → `UnknownAction` (`unknown-action`); недопустимый отсек → `InvalidCompartment`; `null`-команда в списке → отклоняется как `UnknownAction`.

---

## 4. Формулы шага

Порядок `DisasterSystem.Step(state, commands, dt, context)`:

1. Санитизация состояния; уменьшение таймеров кулдауна сброса тепла и экранирования на `dt` (чтобы команда не «съедала» свой кулдаун в том же шаге).
2. **Команды экипажа** по порядку; каждая даёт `DisasterCommandResult` и событие `ActionApplied`/`ActionRejected`; отдельные действия добавляют события (`HeatDumped`, `ReactorScrammed`, `DosimetryCompleted` и т. п.) и уведомления.
3. **Таймеры/телеграфы**: при первом шаге телеграфируемого экземпляра — событие `Telegraph` + уведомление; по истечении `TelegraphSeconds` — активация (`Started`).
4. **Реактор**:
   - нагрев работающего реактора: `(ReactorBaseHeatPerSecond + EngineHeatPerSecondAtFullLoad·EngineLoad)·dt`;
   - активный `ReactorOverheat` (если не заглушен): `+ BaseRate·scale·dt`; огонь в `Reactor`/`Engine`: `+ (FireReactor + FireEngine)·FireToReactorHeatFactor·dt`;
   - охлаждение: `ReactorPassiveCoolingPerSecond` или `ReactorScramCoolingPerSecond` при глушении;
   - `ReactorHeat = clamp(0..100)`; при `≥ AutoScramThreshold (100)` и работающем реакторе — **автоматическое глушение** (fail-forward): `ReactorScrammed = true`, `ReactorPower = 0`, `ReactorHeat = AutoScramResetHeat (60)`, урон `Reactor.Integrity −= AutoScramDamage (5)`, событие `ReactorAutoScram`;
   - `ReactorPower = (ReactorScrammed || Reactor.Destroyed) ? 0 : 100`;
   - нагрев реакторного отсека от перегрева: `SpreadRate·scale·dt` + `(ReactorHeat − 50)·0.06·dt` при `ReactorHeat > 50`.
5. **Гравитация**: тик таймера перезапуска (только при `ReactorPower > 0`); по завершении `GravityLevel = 100`, событие `GravityRestored`.
6. **Отсеки**:
   - активная пробоина: `Pressure −= 6.5·scale·dt`, `O2 −= 0.8·утечки`, `Integrity −= 0.4·scale·dt`; соседние незагерметизированные отсеки теряют `0.15·утечки` давления и `0.075·утечки` O2;
   - пожар: при `Fire > 0` и `O2 > 0.5`: `O2 −= Fire·0.05·dt`, `Integrity −= Fire·0.02·dt`, `Temperature += Fire·0.30·dt`; при `O2 ≤ 0.5` очаг гаснет сам; при `Fire ≥ 35` — распространение на соседние незагерметизированные отсеки (`+2.5·dt·(0.5 + Fire/100)`), при поджиге — событие `Spread`, при наличии слота лимита — активный экземпляр `Fire` с `Source=Spread`; при лимите горение всё равно учитывается в состоянии отсека;
   - радиация: прирост от активных `RadiationFlash` `7.5·scale·dt` (×0.4 закрытый, ×0.5 при экранировании), распад `−1.5·dt`, кламп `0..100`; при `Radiation > 60` урон `Integrity −= 0.4·((Rad−60)/40)·dt`;
   - жизнеобеспечение (при энергии, без активной пробоины в отсеке и без активной пробоины у соседа): `Pressure += 3·dt`, `O2 += 2·dt` (O2 только без пожара);
   - охлаждение отсека к `TemperatureAmbient (20 °C)` со скоростью `1.0 °C/с` (×0.5 без энергии), не ниже амбиентной.
7. **Метеоритный обстрел**: таймер удара каждые `2.5 с` (начиная со следующего шага после активации); цель и бросок пробоины детерминированы от `(root, runIndex, StartedAtTick, instanceId, impactIndex)` (`MeteorImpact`, `ChainRoll`); урон `6·scale`; при успешном броске `< MeteorBreachChancePermille` и свободном слоте — `HullBreach` тяжести на ступень ниже (`Source=Chain`, событие `meteor.breach`), при лимите — событие `meteor.breach.blocked`.
8. **Цепочки**:
   - `Fire` (активная) в `Reactor`/`Engine` с `ElapsedSeconds ≥ 6` и `Fire ≥ 30` → `ReactorOverheat` (событие `fire.reactor_overheat`); при занятом лимите — `fire.reactor_overheat.blocked`; повторно не срабатывает (`ChainFired`);
   - `HullBreach` (активная) при `O2 ≤ 40` → однократное событие `hull_breach.oxygen_depletion` + критическое уведомление (кислородное голодание — следствие утечки).
9. **Эскалация**: метрика экземпляра сравнивается с `WarningThreshold`/`CriticalThreshold` из каталога; переходы 0→1→2 дают события `Escalated` (`<id>.warning`, `<id>.critical`) и уведомления (монотонно, без повторов).
10. **Завершение**: `ReactorOverheat` — при `ReactorHeat ≤ 45` (`cooled`) или разрушении отсека; `HullBreach` — при `ContainmentProgress ≥ 1` (`sealed`, `Integrity += 10`) или разрушении; `GravityFailure` — при `GravityLevel ≥ 100` (`restored`); `Fire` — при `Fire = 0` (`extinguished`) или разрушении; `MeteorBarrage`/`RadiationFlash` — по истечении `DurationSeconds` (`passed`).
11. **Статус/эвакуация**: пересчёт `ShipStatus` по средней целостности; смена статуса — событие `ShipStatusChanged`; переход в `Evacuated` — `EvacuationOrdered`, `EvacuationsOrdered++`.
12. Санитизация, расчёт тревог `BuildAlarms`, `Tick++`, `ElapsedSeconds += dt`; возврат `DisasterStepResult`.

### 4.1. Детерминизм и сиды

```
root = SeedHelper.Combine(worldSeed, SeedHelper.FromString("disasters"), max(1, contentVersion), max(1, rulesetVersion))
For(root, runIndex, tick, purpose, index) = SplitMix64-цепочка от root, purpose, runIndex, tick, index
Spawn(root, runIndex, tick) = For(root, runIndex, tick, Spawn, 0)
```

- `DisasterDirector.RollAt(worldSeed, runIndex, tick, config)` — чистый выбор (тип по весу `Weight × RarityWeight`, тяжесть по `SeverityWeight` в диапазоне `Min..Max`, отсек равновероятно из маски) от `(worldSeed, runIndex, tick)`.
- `DisasterDirector.Roll(state)` дополнительно исключает типы на кулдауне, разрушенные отсеки и дубли типа в отсеке; `TrySpawn` соблюдает `MaxActiveDisasters`, `MinGapBetweenDisastersSeconds` и запрет запуска в `Evacuated`. При запуске выставляются кулдаун типа (`now + CooldownSeconds`), `LastSpawnedKind`, `SpawnCount++`, `NextInstanceId++`.
- В `Step` случайность есть только у метеоритных ударов/пробоин; она зависит от `(WorldSeed, RunIndex, StartedAtTick, InstanceId, ImpactIndex)`, поэтому сохраняется в сейве и воспроизводится после восстановления.
- В `src/Core/Disasters` нет `DateTime.Now/UtcNow`, `DateTimeOffset.Now/UtcNow`, `System.Random`, `new Random(`, `Random.Shared`, `Guid.NewGuid`, `GetHashCode`, `Godot`, `Console.WriteLine`, `Thread.Sleep` (проверяется тестом).

---

## 5. Публичный API (кратко)

```csharp
using DarkSpace.Core.Disasters;

DisasterConfig config = new DisasterConfig
{
    MaxActiveDisasters = 2,                  // одновременно активных/телеграфируемых
    MinGapBetweenDisastersSeconds = 45.0,    // пауза директора
    MeteorBreachChancePermille = 250,        // шанс пробоины от метеорита (0..1000)
};

ShipSystemsState state = DisasterSystem.CreateState(config);
DisasterContext context = DisasterContext.Create(worldSeed: 0x51A7UL, runIndex: 3, engineLoad: 0.4);

// Ручной/скриптовый запуск (соблюдает лимит активных, клампит тяжесть, ставит кулдаун):
DisasterInstance reactor = DisasterSystem.Trigger(
    state,
    DisasterKind.ReactorOverheat,
    DisasterSeverity.Moderate,
    ShipCompartmentKind.Reactor);

// Детерминированный директор:
DisasterDirector director = DisasterDirector.Create(worldSeed: 0x51A7UL, runIndex: 3);
DisasterRoll roll = DisasterDirector.RollAt(0x51A7UL, 3, tick: 100, config); // чистый выбор
if (director.TrySpawn(state, out DisasterInstance? spawned))
{
    // spawned в фазе Telegraphing
}

// Шаг с командами экипажа:
IReadOnlyList<CrewCommand> commands = new[]
{
    CrewCommand.DumpHeat(),
    CrewCommand.Seal(ShipCompartmentKind.Hold),
    CrewCommand.WeldBreach(ShipCompartmentKind.Hold),
    CrewCommand.Extinguish(ShipCompartmentKind.Hold),
    CrewCommand.EmergencyOxygen(ShipCompartmentKind.Hold),
    CrewCommand.Dosimetry(ShipCompartmentKind.Hold),
    CrewCommand.RestartGravity(),
    CrewCommand.Repair(ShipCompartmentKind.Hold),
};
DisasterStepResult result = DisasterSystem.Step(state, commands, dt: 0.5, context);
// result.Tick, result.Status, result.CommandResults, result.Events, result.Notifications, result.Alarms

// Текущие тревоги и поиск активного бедствия:
IReadOnlyList<DisasterAlarm> alarms = DisasterSystem.BuildAlarms(state);
DisasterInstance? activeFire = DisasterSystem.FindActiveDisaster(state, DisasterKind.Fire, ShipCompartmentKind.Hold);

// Сохранение/восстановление (без подключения к SaveGame):
string json = DisasterSystem.ToJson(state);            // = WriteState(state)
ShipSystemsState restored = DisasterSystem.ReadJson(json, config);
// или: DisasterSaveState save = DisasterSystem.CaptureSave(state);
//     ShipSystemsState restored2 = DisasterSystem.Restore(save, config);
```

Наблюдатели состояния: `ShipSystemsState.Config`, `Tick`, `ElapsedSeconds`, `NextInstanceId`, `SpawnCount`, `ResolvedCount`, `EvacuationsOrdered`, `Status`, `NextSpawnAllowedSecond`, `LastSpawnedKind`, `ReactorHeat`, `ReactorPower`, `ReactorScrammed`, `GravityLevel`, `GravityRestartRemainingSeconds`, `HeatDumpCooldownRemaining`, `LastDosimetryReading`, `LastDosimetryTick`, `Compartments`, `ActiveDisasters`, `OverallHullIntegrity`, `IsEvacuated`, `GetCompartment(kind)`, `CooldownUntilSecond(kind)`, `Clone()`.

Каталог: `DisasterCatalog.All`, `Count`, `Get(kind)`, `FindById(id)`, `GetById(id)`, `ToMask(kind)`, `CompartmentTitle/Code(kind)`, `SeverityScale(severity)`, `ActionCode/Title(action)`, `AlarmLevelTitle(level)`, константы `ReactorOverheatId`, `HullBreachId`, `GravityFailureId`, `FireId`, `MeteorBarrageId`, `RadiationFlashId`.

---

## 6. Сохранение Phase 0

`DisasterSaveState` (`CurrentSchemaVersion = 1`, `System.Text.Json`, `PropertyNamingPolicy = CamelCase`, `WriteIndented = false`, инвариантная культура, `NumberHandling.AllowReadingFromString`):

- версии: `schemaVersion`, `contentVersion`, `rulesetVersion`;
- время/счётчики: `tick`, `elapsedSeconds`, `nextInstanceId`, `spawnCount`, `resolvedCount`, `evacuationsOrdered`, `status`, `nextSpawnAllowedSecond`, `lastSpawnedKind`;
- системы: `reactorHeat`, `reactorPower`, `reactorScrammed`, `gravityLevel`, `gravityRestartRemainingSeconds`, `heatDumpCooldownRemaining`, `lastDosimetryReading`, `lastDosimetryTick`;
- `compartments` (ровно 6 записей: `kind`, `integrity`, `pressure`, `oxygen`, `temperature`, `radiation`, `fire`, `sealed`, `shieldingRemainingSeconds`);
- `activeDisasters` (`instanceId`, `kind`, `severity`, `compartment`, `source`, `phase`, `startedAtTick`, `startedAtSecond`, `telegraphRemainingSeconds`, `elapsedSeconds`, `containmentProgress`, `escalationStage`, `chainFired`, `announced`, `impactTimerSeconds`, `impactIndex`);
- `cooldowns` (`kind`, `cooldownUntilSecond`, в порядке каталога типов).

Поведение `Restore`/`ReadJson`:

- `ArgumentNullException` на `null`; `InvalidDataException` на пустой/битый JSON, `null`-корень, несовместимую схему/версии контента/правил;
- структурные ошибки отклоняются `InvalidDataException`: `null`-списки, не 6 отсеков/дубликат/неизвестный отсек, активных больше `MaxActiveDisasters`, `null`/дублирующийся/неположительный `InstanceId`, неизвестные enum-значения, отсек вне маски бедствия, дубль `(kind, compartment)`, битые/дублирующиеся кулдауны;
- числовые выходы за диапазоны/`NaN`/`∞` клампятся/заменяются безопасными значениями (`SanitizeState`): целостность/давление/O2/радиация/пожар 0..100, температура `[ambient, 150]`, тепло 0..100, мощность 0..100 (заглушенный реактор всегда 0), гравитация 0..100, отрицательные счётчики/таймеры/прогресс/эскалация/индексы приводятся к допустимым; разрушенный отсек получает `Pressure = Oxygen = Fire = 0`; `NextInstanceId` поднимается выше максимального id активных; статус пересчитывается по средней целостности корпуса; тяжесть клампится в `Min..Max` определения;
- `WriteState`/`ToJson` детерминированы; round-trip сохраняет продолжение шагов, события, тревоги и итоговый JSON.

---

## 7. Что НЕ входит в Phase 0

- **Интеграция в тик:** `WorldSimulation.Advance` не вызывает `DisasterSystem`/`DisasterDirector`; связь с `PowerBudget`, топливом, энергией, корпусом мира и `EngineLoad` — следующая фаза.
- **Снимок и golden:** `SimulationSnapshot` (`v7`), `SnapshotDigest`, golden и `SaveGame` v1 не изменялись.
- **Сеть:** нет сообщений/команд синхронизации бедствий, хост-авторитарной симуляции и keyframe для late join.
- **UI/звук:** нет плашек, шкал отсеков, сирен, голоса Архитектора и HUD-таймеров; наружу отдаются только данные (`DisasterEvent`, `DisasterNotification`, `DisasterAlarm`, `DisasterStepResult`).
- **Роли и кооп-механики:** нет распределения ролей Пилот/Штурман/Инженер/Квартирмейстер, одновременных «двух ключей», голосований и кооп-аварий.
- **Инвентарь/выживание/груз:** нет кислородных баллонов, скафандров, расхода расходников, потери груза при zero-g и кредитов/репутации за починку.
- **Контент волн 2–3:** станционные события, редкие встречи, сюжетные арки, мутаторы и прочие бедствия сверх 6 типов не добавлялись.

---

## 8. Тесты и проверка

`tests/UnitTests/DisastersCatalogTests.cs`:
- 6+ типов, уникальные id/типы, обязательные бедствия, категории/редкости, маски/отсеки, коды/названия/масштаб тяжести;
- валидность определений (телеграф, кулдаун, длительность, пороги, действия);
- детерминизм сидов от кортежа и нормализация `DisasterConfig` (включая `NaN`/`∞`/отрицательные);
- `DisasterContext`, фабрики `CrewCommand`;
- отсутствие запрещённых API в `src/Core/Disasters/*.cs`.

`tests/UnitTests/DisastersDirectorTests.cs`:
- `RollAt` детерминирован от `(seed, runIndex, tick)` и различается при смене любого компонента;
- достижимость всех типов/тяжестей/отсеков на 4000 тиков, веса редкости и тяжести;
- `TrySpawn`: детерминизм, лимит активных, пауза, `NextInstanceId`/`SpawnCount`/кулдауны;
- кулдаун типа блокирует выбор до истечения и снимается после;
- `Roll`/`TrySpawn` возвращают `null`/`false` при эвакуации; ручной `Trigger`/`TryTrigger` валидирует аргументы, клампит тяжесть и лимит.

`tests/UnitTests/DisastersSimulationTests.cs`:
- детерминизм двух прогонов с командами (события, уведомления, тревоги, JSON) и различие при смене сида;
- валидация аргументов `Step`, нормализация контекста, `null`-команда;
- пошаговые эффекты всех 6 типов: перегрев (телеграф/эскалация/сброс/глушение/перезапуск/автоглушение), пробоина (давление/O2/соседи/герметизация/заварка/рекуперация/цепочка O2), гравитация (отключение/перезапуск), пожар (горение/O2/тепло/тушение/распространение/лимит), метеориты (удары, детерминизм, пробоина, лимит), радиация (закрытые отсеки, дозиметрия, экранирование, спад);
- отказы действий: нет энергии, клапан закрыт (перекрытый реактор), отсек разрушен, кулдаун, «не требуется», нет пожара/пробоины, неизвестное действие/отсек;
- цепочки «пожар → перегрев» (реактор/двигатель, блокировка лимитом), «пробоина → O2», «метеорит → пробоина», одновременные бедствия;
- эвакуация fail-forward и инварианты состояния под стресс-прогоном (нет `NaN`/отрицательных значений, клампы диапазонов).

`tests/UnitTests/DisastersSaveTests.cs`:
- JSON round-trip с активными/телеграфируемыми бедствиями, кулдаунами, состоянием отсеков и продолжением шагов;
- camelCase и инвариантность к `ru-RU`/`en-US`/`InvariantCulture`;
- битый/пустой JSON, `null`/массивы/`{}`/`NaN`, `TryReadJson`/`TryFromJson`;
- несовпадение версий схемы/контента/правил и успешный round-trip с кастомными версиями;
- ~30 структурных мутаций DTO → `InvalidDataException`;
- клампы выходов за диапазоны и `NaN`/`∞` (отсеки, системы, активные экземпляры, счётчики, кулдауны), пересчёт статуса и клампинг тяжести.

**Результаты (2026-12-16):**

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений, 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj --filter "FullyQualifiedName~DarkSpace.Tests.Unit.Disasters"` — **43/43 пройдено** (~0.25 с).
- `dotnet test tests/UnitTests/UnitTests.csproj` — **1642/1642 пройдено** (~9 с).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **33/33 пройдено** (~1 с).
- `WorldSimulation`, `SimulationSnapshot`, golden, `SaveGame` и существующие файлы не изменялись.

---

## 9. Как следующая фаза будет интегрироваться

1. **Флаг и владелец:** `WorldSimulation`/хост создаёт `ShipSystemsState` при включённых бедствиях (по умолчанию выключено); `DisasterDirector` — от `(worldSeed, runIndex)`; клиенты получают только события/состояние.
2. **Тик:** хост вызывает `DisasterSystem.Step(state, commands, dt, context)` с `EngineLoad` из полёта и фиксированным `dt`; `TrySpawn` — на подходящих шагах; порядок вызовов одинаков на хосте/реплее.
3. **Связь с миром:** `ShipStatus.Evacuated`/урон корпуса/потеря энергии/топлива/груза маппятся интегратором с собственными клампами и правилами fail-forward; `DisasterEvent`/`DisasterNotification`/`DisasterAlarm` → лента и HUD.
4. **Снимок v8+:** data-only `DisasterState` в `SimulationSnapshot` + ручное обновление golden; пустой сценарий без бедствий сохраняет прежний hash.
5. **Сеть:** команды экипажа как reliable-команды с проверкой на хосте; keyframe активных бедствий для late join.
6. **Сейв v2:** `WorldState.Disasters = DisasterSaveState`; миграция v1→v2 с `null` (выключено/номинальное состояние); `CaptureSave`/`Restore` уже готовы как DTO-основа.
7. **UI/звук:** шкалы отсеков, уровни тревог, сирены и тексты уведомлений поверх данных `DisasterStepResult`; роли и кооп-действия — отдельной фазой.
