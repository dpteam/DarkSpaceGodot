# Dark Space — системы полёта V2: автонавигация, суперкруиз, «Каскадёр», топливо и контракт из хаба

**Дата:** 2026-12-15
**Статус:** реализовано в детерминированном ядре `src/Core/**` и покрыто тестами `tests/**`; сборка и тесты зелёные (см. §8).
**Область:** `src/Core/Simulation/**`, `src/Core/Network/{GameServer,CommandCodec}.cs`, `src/Core/Systems/Orbital/ScaleModelV2.cs`, `src/Core/Systems/Planets/LandingProfile.cs`, `tests/**`, `docs/simulation-replay.md`, этот документ. Файлы `src/UI/**`, `src/Gameplay/**`, `src/Audio/**`, `README.md`, `MEMORY.md` не изменялись.

---

## 1. Кратко для игрока и UI

В ядре появились три явных режима/инструмента полёта:

| Клавиша UI | Команда (C#) | Что делает |
|---|---|---|
| `X` | `SetSupercruiseCommand(playerId, sequence, engage)` | Суперкруиз (1.0 AU/с) — как раньше, но расход топлива снижен до `0.01` массы/с. |
| `J` | `SetCascadeDriveCommand(playerId, sequence, engage)` | Внутрисистемный гиперпривод **«Каскадёр»**: `engage=true` — зарядка 3.5 с → 3 быстрые стадии (3 × 0.2 с) → прибытие на безопасную оболочку у выбранной планеты/станции с нулевой относительной скоростью → кулдаун 10 с. `engage=false` во время зарядки отменяет её без расхода топлива. |
| `N` | `SetAutoNavigateCommand(playerId, sequence, engage)` | Детерминированная **автонавигация** к выбранной цели (планета или станция): выход из тормозного конверта, автовключение суперкруиза с экономичным крейсерским ходом (газ 0 на крейсерском участке), торможение к точке выхода, импульсный заход по тормозному профилю, остановка в безопасной точке стоянки у цели с нулевой относительной скоростью. `engage=false` — отмена; любой ручной ввод также прерывает автопилот. |

Цель хранится там же, где и раньше — в `TargetBodyIndex`:
- `SetTargetCommand(playerId, sequence, bodyIndex)` — планета `0..BodyCount−1`;
- `SetTargetCommand(playerId, sequence, WorldSimulation.StationTargetIndex)` (`-2`) — **станция** текущей системы (если станции нет, цель сбрасывается в `-1`);
- `SetTargetCommand(playerId, sequence, -1)` — снять цель.

Команды кодируются/декодируются `CommandCodec` (`CommandType.SetAutoNavigate`, `CommandType.SetCascadeDrive`, поле `engage`). `SupercruiseActive` (свойство симуляции) и `Supercruise` (поле снимка) сохранены для совместимости: булево `true` только в самом суперкруизе; во время зарядки/транзита «Каскадёра» `Supercruise == false`, а `SpeedMode == Cascade`.

---

## 2. Автонавигация (N)

### 2.1. Семантика включения/отмены

`SetAutoNavigateCommand(..., Engage = true)`:
- идемпотентно, если автопилот уже активен;
- цель берётся из текущего `TargetBodyIndex` (`Body` — планета, `Station` — станция);
- отказы (снимок `AutoNav.Active == false`, `AutoNav.Phase == Denied`, `AutoNav.Reason` = код, уведомление `autonav-denied`):
  - `no-target` — цель не выбрана (или станции нет);
  - `insufficient-fuel` — `Fuel < FuelRequired + AutoNavFuelReserve` (оценка консервативна; резерв `2.0` массы достаточен для торможения с `MaxSpeed` по Циолковскому: `Δv(2.0) = 0.54·ln(52/50) = 0.0211 > 0.02`);
  - `docked` — корабль состыкован со станцией;
  - `landing` — идёт посадка/взлёт или корабль на поверхности;
  - `flight-mode` — режим не `EliteAligned`;
  - `cascade-active` — «Каскадёр» заряжается или выполняет транзит;
  - `target-too-fast` — цель движется быстрее импульсного предела корабля (`|v_цели| > 0.95·MaxSpeed`, встречается у планет массивных звёзд O/B); для таких целей остаётся «Каскадёр» (он прибывает в локальный фрейм с нулевой относительной скоростью).
  - `destroyed` — корабль уничтожен.
- `Engage = false` отменяет активную автонавигацию (`Phase = Aborted`, `Reason = cancelled`, уведомление `autonav-aborted`, `Kind = Info`); если автопилот не активен — no-op.

### 2.2. Автоматические прерывания

Автопилот прерывается (`autonav-aborted`, `Reason`):
- ненулевая команда `MoveCommand` — `manual-thrust` (нулевая команда тяги игнорируется и не затирает управление автопилота);
- ненулевая команда `RotateCommand` — `manual-rotation` (нулевая игнорируется);
- `SetSupercruiseCommand` (любая) — `manual-supercruise`;
- `SetCascadeDriveCommand` (любая) — `manual-cascade` (команда «Каскадёра» затем обрабатывается как обычно);
- `SetTargetCommand` с **другой** целью — `target-changed` (повторная команда на ту же цель не прерывает);
- `DockCommand` / `DockStationCommand` — `dock-command`, `TakeOffCommand` — `landing`, `JumpCommand` — `jump`, `AbandonRunCommand` — `run-abandoned`;
- гибель корабля — `destroyed`; принудительная установка корабля `InitializeShip` — `initialized` (без уведомления); смена системы/`NextRun` — `system-changed` (без отдельного уведомления, состояние сбрасывается);
- топливо кончилось — `fuel-empty` (аварийное торможение остатком топлива).

### 2.3. Фазы (`AutoNavPhase`)

`Idle → Align → Cruise → Approach → Brake → Arrived` (терминальные `Arrived/Aborted/Denied`, сброс в `Idle` при смене системы/новой установке корабля).

1. **`Align`** — если цель далеко (зазор до её поверхности больше `ExitClearance = c_norm + 0.02 = 0.064444… AU`):
   - если корабль внутри тормозного конверта любого тела (в т.ч. у станции на спавне/после отстыковки), автопилот разворачивается от ближайшего тела/станции и выходит из конверта на экономичной скорости `AutoNavDepartSpeed = 0.01 AU/с` (не разгоняясь в сторону тела, пока нос не развёрнут; входящую скорость гасит). Лимитер подлёта на этом участке работает;
   - вне конверта наводится на цель (или на обходную точку, см. ниже) и при `dot > 0.999` сам включает суперкруиз (`EngageSupercruiseInternal`), переходя в `Cruise`.
2. **`Cruise`** — суперкруиз с управлением тягой по тормозной кривой `v_des = min(1.0, √(v_подх² + 2·a_sc·0.5·max(0, clearance − ExitClearance)))`, `v_подх = AutoNavApproachSpeed = 0.006 AU/с`, `a_sc = 4.0 AU/с²`, `AutoNavSupercruiseBrakeMargin = 0.5`.
   - разгон до `1.0 AU/с`, затем **газ 0** на крейсерском участке (топливо не тратится);
   - торможение до `0.006 AU/с` до выхода из суперкруиза; ручное выключение суперкруиза автопилотом при `clearance ≤ ExitClearance` и скорости не выше `v_подх + 0.004`;
   - **обход препятствия:** если физика сама сбросила суперкруиз из-за конверта звезды/планеты на маршруте (например, прямой путь к внутренней планете проходит рядом со звездой), автопилот переходит в `Align`, выходит из конверта, поднимается в обходную точку на высоте `AutoNavDetourAltitude = 8 AU` над эклиптикой (выше z-размаха орбит) и снова включает суперкруиз; после достижения высоты (в пределах 0.5 AU от обходной точки) снова наводится на цель. Так работает, например, маршрут к внутренней планете за звездой.
   - Если суперкруиз сброшен у самой цели, автопилот переходит в `Approach`.
3. **`Approach` / `Brake`** — импульсный заход с отключённым на время автопилота мягким лимитером (`_autoNavLimiterBypass`): автопилот сам держит безопасный тормозной профиль и полагается на непрерывные свип-коллизии. Тормозная кривая к точке стоянки: `v_close = min(AutoNavApproachSpeed, √(2·SpeedAcceleration·0.8·remaining))`, `AutoNavBrakeMargin = 0.8`. Тяга управляется пропорционально разнице скоростей за тик (с мёртвой зоной `1e-6 AU/с`), поэтому расход близок к минимальному.
   - **Заход в локальный фрейм без «выброса»:** в `EliteAligned` скорость всегда направлена вдоль носа, а при входе в локальный фрейм планеты `UpdateLocalFrame` пересчитывает скорость относительно тела. Чтобы вход не развернул вектор скорости, автопилот приходит в **точку «в хвосте»** (`G = targetPos − vHat·gateDistance`, где `vHat` — направление скорости фрейма прибытия относительно текущего фрейма, `gateDistance = 4·LocalFrameRadius(фрейм прибытия)`) с нулевой относительной скоростью, а затем заходит к цели вдоль этой оси. Если отрезок до точки «в хвосте» пересекает сферу фрейма прибытия, используется боковая обходная точка (та же сфера, детерминированный выбор знака).
   - Внутри фрейма прибытия цель (для планеты) неподвижна, корабль тормозит до `AutoNavApproachSpeed` и останавливается в точке стоянки.
4. **`Arrived`** — когда `distance ≤ standoff·1.02` и относительная скорость в активном фрейме `≤ AutoNavArrivalTolerance = 3e-5 AU/с`. Автопилот снимает тягу/вращение (`Active=false`, `Phase=Arrived`, `Reason=arrived`, `Progress=1`, `Eta=0`, `FuelRequired=0`, уведомление `autonav-arrived`).

### 2.4. Точки стоянки

- **Планета:** `AutoNavPlanetStandoff(model, bodyIndex) = min(LandingApproachRadius(40·R), 0.5·LocalFrameRadius(bodyIndex))`.
  - планета-хозяин станции: обычно `40·R` (внутри локального фрейма и внутри коридора посадки `DockCommand`);
  - не-хозяин: `LocalFrameRadius = 8·R`, поэтому стоянка `4·R` (внутри локального фрейма; после прибытия скорость в активном фрейме равна нулю, корабль остаётся на месте; `DockCommand` работает, т.к. `4R < 40R`). Для газового гиганта стоянка также безопасна (`4R` от центра).
- **Станция:** `AutoNavStationStandoff(model) = min(0.8·StationCaptureRadius = 0.04 AU, 0.5·LocalFrameRadius(хозяин станции))`. Гарантированно внутри зоны guided capture `0.05 AU` и внутри локального фрейма планеты-хозяина. Внутри фрейма автопилот подстраивает скорость под малую орбитальную скорость станции относительно хозяина, поэтому относительная скорость у станции также обнуляется (снимок `Speed` при этом может быть равен скорости станции относительно хозяина, ~`1e-4…1e-3 AU/с`).

### 2.5. Топливная оценка автонавигации

`AutoNav.FuelRequired` на старте и в полёте:
`supercruise_fuel = SupercruiseFuelRate · 2.5` (если нужен суперкруиз; разгон/торможение + запас на доводку; крейсерский ход на газе 0 бесплатен) `+ FuelForDeltaV(autoNavDeltaV) · 1.15`, где `autoNavDeltaV = 2·AutoNavApproachSpeed + |v_цели| + 0.004` (плюс `min(текущая скорость, MaxSpeed)` для чисто импульсного подлёта), `FuelForDeltaV(Δv) = (DryMass + Fuel)·(1 − e^(−Δv/v_e))` (Циолковский). Отказ при `Fuel < FuelRequired + AutoNavFuelReserve`; в полёте `AutoNav.FuelSufficient = (Fuel ≥ FuelRequired + AutoNavFuelReserve)`. Фактический расход автонавигации в тестах ниже оценки.

---

## 3. «Каскадёр» (J) — внутрисистемный гиперпривод

### 3.1. Механика

1. **Зарядка (`Charging`, 3.5 с):** `SetCascadeDriveCommand(..., true)` при готовом приводе. Требования: не уничтожен, не в доке/на поверхности/в посадке/взлёте, `EliteAligned`, выбрана цель (планета или станция), зазор до поверхности любого тела/звезды/станции `≥ CascadeMassLockClearance = 0.05 AU` (масс-лок), топлива хватает на прыжок. Суперкруиз, если был активен, **автоматически сбрасывается** (скорость ограничивается `MaxSpeed`, `Supercruise=false`, `SpeedMode=Cascade`).
   - Штурвал на зарядке заблокирован: `MoveCommand`/`RotateCommand` игнорируются (тяга/вращение = 0), `SetSupercruiseCommand` игнорируется; корабль движется по инерции/в локальном фрейме, столкновения и свип-коллизии продолжают работать.
   - `SetCascadeDriveCommand(..., false)` (J) во время зарядки **отменяет** её: топливо не тратится, кулдауна нет, уведомление `cascade-cancelled`, `Reason=cancelled`.
   - Смена цели (`SetTargetCommand` на другую цель) во время зарядки также отменяет зарядку (`Reason=target-changed`), без топлива. Вход в масс-лок/док/посадку во время зарядки также отменяет её.
   - Стоимость фиксируется при старте зарядки: `CascadeFuelCost(distanceToArrivalShell)` (см. ниже), отображается в `CascadeDrive.FuelCost`.
2. **Каскадный транзит (3 стадии × 0.2 с = 0.6 с):** по завершении зарядки (накопленное время 3.5 с) топливо списывается, и выполняются 3 быстрые стадии (`Stage1`, `Stage2`, `Stage3`, поле `Stage` = 1/2/3, `StageProgress` 0..1):
   - `Stage1`: подъём с текущей позиции на высоту `CascadeTransitAltitude = 64 AU` над эклиптикой (выше всех орбит `40·(1+0.2) = 48 AU` и их z-размаха);
   - `Stage2`: перенос на высоте 64 AU в точку над предсказанной позицией цели в момент окончания транзита;
   - `Stage3`: спуск к безопасной оболочке прибытия у цели.
   Позиция на каждой стадии интерполируется линейно; каждый тик выполняется непрерывный свип `CollisionSystem.FindEarliest` по отрезку `старая→новая позиция` относительно движущихся тел. Если свип всё же находит контакт, транзит **не туннелирует**: корабль остаётся в последней безопасной точке (`oldPosition`), скорость обнуляется, прыжок прерывается (`Reason=blocked`, уведомление `cascade-denied`), топливо остаётся списанным (редкий случай).
   - В транзите отмена невозможна (`engage=false` → уведомление `cascade-denied`, фаза не меняется); `Move/Rotate/SetSupercruise/Dock/SetTarget` игнорируются до конца транзита.
   - В транзите перегрузка `GForce = 0`, гравитация не интегрируется (гиперпривод — игровая абстракция, как и суперкруиз).
3. **Прибытие:** в конце `Stage3` корабль ставится в точку оболочки у фактической позиции цели на момент окончания тика:
   - **планета:** `standoff = min(40·R, 0.5·LocalFrameRadius(bodyIndex))` от центра планеты; направление выбирается детерминированным перебором (`radial outward от звезды`, затем `+Z`, `−Z`, `±X`, `±Y`) с проверкой безопасности точки (зазор `≥ 1e-6 AU` до звезды, всех планет и станции). Корабль привязывается к локальному фрейму планеты-цели с `_speed = 0` (нулевая относительная скорость), позиция = `bodyPos + direction·standoff`;
   - **станция:** `standoff = min(0.8·StationCaptureRadius = 0.04 AU, 0.5·LocalFrameRadius(host))`; направление — от планеты-хозяина через станцию (с детерминированным перебором при занятости точки). Корабль привязывается к локальному фрейму планеты-хозяина с нулевой относительной скоростью (станция движется относительно хозяина медленно; точка внутри зоны захвата `0.05 AU`, `DockStationCommand` работает сразу).
   - Ориентация: нос направлен к центру цели (`LookRotation`).
   - Зарядка и транзит суммарно занимают ~`4.08 с` (3.5 + 0.6 с с точностью до перекрытия тика).
4. **Кулдаун (`Cooldown`, 10 с):** начинается сразу после прибытия (`CascadeCooldownSeconds = 10`), `CooldownRemainingSeconds` убывает каждый тик (в т.ч. в доке/посадке). В кулдауне повторный `engage=true` отклоняется (`Reason=cooldown`, уведомление `cascade-denied` с остатком времени). По истечении — `Phase=Idle`, `FuelCost=0`, `TargetKind=None`, `Reason=""`. После прибытия у цели корабль обычно находится в зоне масс-лока (`< 0.05 AU` до поверхности), поэтому для повторного прыжка нужно сначала отойти от тела (автонавигация/суперкруиз/импульс), даже когда кулдаун истёк.
5. **Цена прыжка:** `CascadeFuelCost(distanceAu) = CascadeFuelBaseCost + CascadeFuelCostPerAu·distanceAu + CascadeFuelCostPerStage·CascadeStageCount` = `0.25 + 0.05·d + 0.15·3` = `0.7 + 0.05·d` массы, где `d` — расстояние от текущей позиции до плановой точки прибытия на оболочке (цель предсказывается на момент окончания зарядки и транзита `SimTime + 3.5 + 0.6`). Топливо списывается в момент старта `Stage1`. Для расстояний 0…50 AU цена ≈ `0.7…3.2` массы (1.4–6.4 % полного бака).
6. **Запреты:** нет цели (`no-target`), уничтожен (`destroyed`), посадка/поверхность/взлёт (`landing`), док (`docked`), не `EliteAligned` (`flight-mode`), масс-лок (`mass-lock`, зазор `< 0.05 AU`), не хватает топлива (`insufficient-fuel`), не найдена безопасная оболочка (`no-safe-shell`). Звезда целью не выбирается (в `TargetBodyIndex` только планеты или станция); цель-газовой гигант разрешена (стоянка на безопасной оболочке). Кулдаун (`cooldown`).
7. **Существующий межгалактический прыжок** `JumpCommand` / `BlackHoleTravel` не изменён: это отдельный прыжок через чёрную дыру в другую галактику (цена `0.25·MaxFuel`). «Каскадёр» — **внутрисистемный** гиперпривод; при желании UI может называть его «внутрисистемный прыжок», но код и контракт `JumpCommand` остались прежними.

---

## 4. Топливный ребаланс

### 4.1. Изменённые константы

| Константа | Было | Стало | Где |
|---|---:|---:|---|
| `ScaleModelV2.SupercruiseFuelRate` / `WorldSimulation.SupercruiseFuelRate` | 0.05 массы/с | **0.01 массы/с** | `ScaleModelV2.cs`, `WorldSimulation.cs` |
| `LandingProfile.LandingFuelCost` | 1.5 | **0.75** | `LandingProfile.cs` |
| `LandingProfile.TakeoffFuelCost` | 2.5 | **1.25** | `LandingProfile.cs` |
| `WorldSimulation.RefuelPricePerUnit` | 2.0 кр./ед. | **3.0 кр./ед.** | `WorldSimulation.cs` |
| `ShipPhysicsProfile.Default` (DryMass/FuelMass/Thrust/ExhaustVelocity/MaxSpeed/SpeedAcceleration) | 50/50/0.45/0.54/0.02/0.0045 | **без изменений** | `ShipPhysicsProfile.cs` |
| `LandingProfile` требование к топливу для `DockCommand` | 4.0 (1.5+2.5) | **2.0 (0.75+1.25)** | `WorldSimulation.Landing.cs` (формула от констант) |
| Награды контрактов (`MissionGenerator`) | 500–950 | **без изменений** | `MissionGenerator.cs` |
| Стартовый бак/стартовые кредиты | 50 / 1000 | **без изменений** | `ShipPhysicsProfile.cs`, `WorldSimulation.cs` |

Импульсный профиль и уравнение Циолковского не менялись: `mdot = 0.45/0.54 = 0.8333 массы/с` (полный бак 60 с полной тяги), `Δv = 0.54·ln 2 = 0.3742994775 AU/с`, `a₀ = 0.0045 AU/с²`. Поэтому golden-сценарий (10 с тяги 0.6, без суперкруиза/посадки) сохранил `Fuel = 45.0`, `Speed`, `Position`; изменилась только схема снимка (v7).

### 4.2. Анализ расходов (замеры на тестовом мире M0 `0x571A7104`, система 0, звезда G)

| Сценарий | Время | Расход топлива | Остаток после | Примечание |
|---|---:|---:|---:|---|
| Ручной рейс `RunFeasibilityTests` (доставка, отход, разгон/торможение, суперкруиз, посадка 8 с, взлёт 4 с, возврат, стыковка) | 41.58 с | 15.65 (31.3 % бака) | **34.35 (68.7 %)** | было ~17.9 (35.8 %) при старых ценах; запас ≥ 35 % проверяется тестом |
| Автонавигация: доставка (цель — планета 3, ледяная; посадка+взлёт; возврат на станцию) | 59.70 с | 10.44 (20.9 %) | **39.56 (79.1 %)** | оценка 4.43 (туда) + 6.07 (обратно) |
| Автонавигация: разведка (цель — планета 1, каменная; удержание 3 с без посадки; возврат) | 64.60 с | 8.94 (17.9 %) | **41.06 (82.1 %)** | включает обход звезды на высоте 8 AU; оценка 5.69 + 6.17 |
| Автонавигация: снабжение (цель — планета 1; посадка+взлёт; возврат) | 69.03 с | 10.20 (20.4 %) | **39.80 (79.6 %)** | оценка 5.69 + 6.09 |
| «Каскадёр»: спавн (52 AU) → планета 3 | 4.08 с | 3.307 (6.6 %) | 46.69 (93.4 %) | цена = `0.7 + 0.05·d`, `d ≈ 52.1 AU` |
| «Каскадёр»: спавн → станция | 4.08 с | 3.300 (6.6 %) | 46.70 (93.4 %) | прибытие в зону захвата `0.05 AU`, `DockStationCommand` сразу |
| «Каскадёр» к ближней цели (1–5 AU) | 4.08 с | ~0.75–0.95 (1.5–1.9 %) | > 96 % | масштабируется линейно по расстоянию |
| Заправка полного бака | — | — | — | `ceil(50·3) = 150 кр.` = 6 % квоты 2500 кр. (было 100 кр. = 4 %) |

Вывод: после ребаланса одиночная 15-минутная «Смена» любого типа (доставка/разведка/снабжение) проходится с запасом топлива **≥ 35 %** даже ручным пилотированием с посадкой и деталями, а с автонавигацией — **≥ 79 %**; «Каскадёр» стоит 1.5–6.5 % бака и остаётся дешёвым; заправка полного бака (150 кр.) заметна относительно квоты 2500 кр., но не обескровливает игрока (старт 1000 кр., награды 500–950 кр.).

Примечание: ручной полёт с постоянным удержанием полной тяги в импульсе по-прежнему расходует `0.8333 массы/с` (полный бак за 60 с) — это физика Циолковского; экономия достигается за счёт суперкруиза (особенно с газом 0 на крейсерском участке), автонавигации и сниженных цен посадки/взлёта. В суперкруизе на полном газе бак теперь горит 5000 с (было 1000 с).

---

## 5. Контракт из 3D-хаба станции (Core API)

Чтобы контракт, принятый в 3D-хабе до старта полётной сцены, был активен с тика 0, добавлен опциональный параметр (по умолчанию `null` — поведение и golden не меняются):

```csharp
public WorldSimulation(
    ulong worldSeed,
    ShipPhysicsProfile? profile = null,
    int runIndex = 0,
    int? initialMissionOfferIndex = null);

public GameServer(
    ulong worldSeed,
    int runIndex = 0,
    int? initialMissionOfferIndex = null);
```

Поведение:
- `initialMissionOfferIndex == null` — как раньше: доска из 3 предложений, `Mission = null`, одно уведомление `run-started`; golden-снимок по умолчанию совпадает с v7-литералом.
- Индекс есть на начальной доске (`MissionGenerator.GenerateOffers(worldSeed, 0, 0, runIndex, 0, model)`): контракт сразу `Mission.Status = Accepted`, `AcceptedAtSimTime = 0`, `DeadlineSimTime = offer.DeadlineSeconds`, `TargetBodyIndex = offer.TargetBodyIndex`, курсор доски сдвигается на `OfferIndex + 1` (доска перегенерируется), добавляется уведомление `mission-accepted` (Id 2 после `run-started`). На первом же тике вне станции статус переходит в `InTransit`, как у обычного принятого контракта.
- Индекс отсутствует на доске / отрицательный / вне диапазона / в системе нет планет: безопасный отказ — контракт не активируется, доска и цель не меняются, добавляется уведомление `mission-accept-denied` («Такого контракта нет на доске.»). Исключений нет.
- `NextRunCommand` сбрасывает активный контракт и курсор, как и раньше; `initialMissionOfferIndex` повторно не применяется.

**Как UI хаба получает предложения:** ядро уже предоставляет чистую функцию
`MissionGenerator.GenerateOffers(ulong worldSeed, int galaxyIndex, int systemIndex, int runIndex, int offerCursor, StarSystemModel model)` (и `GenerateOffer(..., offerIndex, model)`). Для стартовой системы/смены:
```csharp
GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(worldSeed, 0);
StarSystemModel model = StarSystemModel.Create(galaxy, 0); // система 0
IReadOnlyList<MissionOffer> offers =
    MissionGenerator.GenerateOffers(worldSeed, 0, 0, runIndex, 0, model);
int chosenOfferIndex = offers[slot].OfferIndex; // абсолютный OfferIndex!
// затем: new GameServer(worldSeed, runIndex, chosenOfferIndex)
```
(Если хаб работает с другой системой, её сначала выбирают через `SetCurrentSystem`; `initialMissionOfferIndex` валидируется по доске системы 0 на момент конструктора. Также `MissionOffers` всегда доступны в `SimulationSnapshot`.)

---

## 6. Публичный API и снимок v7 (для UI-агента)

### 6.1. Команды

| Команда | Payload | Кодек |
|---|---|---|
| `SetAutoNavigateCommand(PlayerId, Sequence, Engage)` | `engage` (bool) | `CommandType.SetAutoNavigate`, JSON `{"type":"SetAutoNavigate","playerId":..,"sequence":..,"engage":true}` |
| `SetCascadeDriveCommand(PlayerId, Sequence, Engage)` | `engage` (bool) | `CommandType.SetCascadeDrive`, JSON `{"type":"SetCascadeDrive",...,"engage":true}` |
| `SetTargetCommand(PlayerId, Sequence, BodyIndex)` | `bodyIndex`: `0..BodyCount−1` — планета, `-1` — снять, `-2` (`WorldSimulation.StationTargetIndex`) — станция | `CommandType.SetTarget` (без изменений кодека) |

Новые значения `CommandType` добавлены **в конец** enum (`SetAutoNavigate`, `SetCascadeDrive`), старые значения не менялись.

### 6.2. Снимок (`SimulationSnapshot` v7)

В конец позиционного `record SimulationSnapshot` (после `TradeCargoCapacity`) добавлены:

1. `FlightSpeedMode SpeedMode` — `Impulse` / `Supercruise` / `Cascade`.
2. `CascadeDriveSnapshot CascadeDrive`:
   - `CascadeDrivePhase Phase` — `Idle, Charging, Stage1, Stage2, Stage3, Cooldown`;
   - `double ChargeProgress` — 0..1 на зарядке;
   - `int Stage` — 0, 1, 2, 3;
   - `double StageProgress` — 0..1 на стадии;
   - `double CooldownRemainingSeconds`, `double CooldownSeconds` (10);
   - `NavigationTargetKind TargetKind` (`None/Body/Station`), `int TargetBodyIndex` (планета или -1 для станции);
   - `double FuelCost` — зафиксированная цена прыжка (0 в `Idle`);
   - `string Reason` — `charging`, `jump`, `arrived` (в кулдауне), затем `""`; при отказах/отмене — коды из §6.5.
3. `AutoNavSnapshot AutoNav`:
   - `bool Active`;
   - `AutoNavPhase Phase` — `Idle, Align, Cruise, Approach, Brake, Arrived, Aborted, Denied`;
   - `NavigationTargetKind TargetKind` (`None/Body/Station`);
   - `int TargetBodyIndex` — индекс планеты или -1 (для станции/нет цели);
   - `double DistanceAu` — расстояние до центра цели;
   - `double Progress` — 0..1 (1 при прибытии);
   - `double EtaSeconds` — детерминированная оценка (0 в покое/прибытии/отказе);
   - `double FuelRequired` — оценка топлива на оставшийся путь (с запасом 15 %, без резерва `2.0`);
   - `bool FuelSufficient` — `Fuel ≥ FuelRequired + AutoNavFuelReserve` (на отказе `false`);
   - `string Reason` — `engaged`, `arrived`, `cancelled`, причины отказов/отмен (см. §6.5).

`Supercruise` (bool) остаётся `SupercruiseActive`; `Landing`, `Run`, `Mission`, `Notices`, `MissionOffers`, `Reputation`, `TradeCargoCapacity` без изменений. `SnapshotDigest.FormatVersion = "darkspace-snapshot-v7"`, `DecimalPlaces = 12`.

### 6.3. Свойства/константы `WorldSimulation` (дополнительно)

- `public const int StationTargetIndex = -2;`
- `public bool AutoNavActive`, `public AutoNavPhase AutoNavPhase`, `public double AutoNavFuelRequired`;
- `public const double AutoNavFuelReserve = 2.0`, `AutoNavApproachSpeed = 0.006`, `AutoNavDepartSpeed = 0.01`,
  `AutoNavBrakeMargin = 0.8`, `AutoNavSupercruiseBrakeMargin = 0.5`, `AutoNavSupercruiseExitMargin = 0.02`,
  `AutoNavArrivalTolerance = 3e-5`, `AutoNavStationStandoffFraction = 0.8`, `AutoNavFuelSafetyFactor = 1.15`,
  `AutoNavDetourAltitude = 8.0`, `AutoNavGateFrameFactor = 4.0`;
- `public static double AutoNavPlanetStandoff(StarSystemModel model, int bodyIndex)`;
- `public static double AutoNavStationStandoff(StarSystemModel model)`;
- `public CascadeDrivePhase CascadePhase`, `public double CascadeCooldownRemaining`, `public bool CascadeBusy`, `public FlightSpeedMode SpeedMode`;
- `public const double CascadeChargeSeconds = 3.5`, `CascadeStageCount = 3`, `CascadeStageDurationSeconds = 0.2`,
  `CascadeCooldownSeconds = 10.0`, `CascadeFuelBaseCost = 0.25`, `CascadeFuelCostPerAu = 0.05`,
  `CascadeFuelCostPerStage = 0.15`, `CascadeMassLockClearance = 0.05`, `CascadeTransitAltitude = 64.0`;
- `public static double CascadeFuelCost(double distanceAu)`.

### 6.4. Уведомления (`SimulationNotice.Code`, тексты — готовый русский, `InvariantCulture`)

| Код | Kind | Когда |
|---|---|---|
| `autonav-engaged` | Info | Автопилот принял цель и начал движение. |
| `autonav-arrived` | Success | Прибытие в точку стоянки (относительная скорость ~0). |
| `autonav-denied` | Warning | Отказ при включении (причина в `AutoNav.Reason` и тексте). |
| `autonav-aborted` | Warning (Info для `cancelled`) | Прерывание активного автопилота. |
| `cascade-charging` | Info | Начата зарядка «Каскадёра» (цель, цена, J — отмена). |
| `cascade-cancelled` | Info/Warning | Зарядка отменена (игроком/J, сменой цели, док-командой, масс-локом, прыжком). |
| `cascade-jump` | Info | Зарядка завершена, старт каскада 1/3 (топливо списано). |
| `cascade-arrived` | Success | Прибытие к оболочке цели, начат кулдаун 10 с. |
| `cascade-denied` | Warning | Отказ/запрет (кулдаун, масс-лок, нет цели, посадка/док, топливо, отмена в транзите, блокировка маршрута). |
| `mission-accepted` / `mission-accept-denied` | Success / Warning | Старт контракта из хаба (валидный/невалидный индекс). |

### 6.5. Коды `Reason` для UI

- `AutoNav.Reason`: `""` (Idle), `engaged`, `arrived`; отказы: `no-target`, `insufficient-fuel`, `docked`, `landing`, `flight-mode`, `cascade-active`, `target-too-fast`, `destroyed`; отмены: `cancelled`, `manual-thrust`, `manual-rotation`, `manual-supercruise`, `manual-cascade`, `target-changed`, `target-invalid`, `dock-command`, `docked`, `landing`, `destroyed`, `fuel-empty`, `jump`, `run-abandoned`, `system-changed`, `initialized`.
- `CascadeDrive.Reason`: `""` (Idle), `charging`, `jump`, `arrived` (Cooldown), `cancelled`, `target-changed`, `dock-command`, `mass-lock`, `jump`, `system-changed`, `destroyed`, `cooldown`, `landing`, `docked`, `flight-mode`, `no-target`, `insufficient-fuel`, `no-safe-shell`, `blocked`.

### 6.6. Рекомендации UI

- `X`: если `snapshot.Supercruise` или `snapshot.SpeedMode == Supercruise` → отправить `SetSupercruiseCommand(false)`, иначе `true`.
- `J`: если `snapshot.CascadeDrive.Phase == Charging` → отправить `SetCascadeDriveCommand(false)` (отмена); иначе если `Phase is Stage1/Stage2/Stage3` — ничего не слать (нельзя отменить); иначе `SetCascadeDriveCommand(true)` (отказы придут уведомлением `cascade-denied` и `CascadeDrive.Reason`).
- `N`: если `snapshot.AutoNav.Active` → `SetAutoNavigateCommand(false)`, иначе `true`. При активном автопилоте UI не должен отправлять нулевые `Move/Rotate` (они игнорируются, но лучше не спамить); любой ненулевой ввод игрока прервёт автопилот на стороне ядра.
- Цель-станция: отправить `SetTargetCommand(1, seq, WorldSimulation.StationTargetIndex)` (или `-2`); отображение цели проверять по `TargetBodyIndex >= 0 && < BodyCount` (для станции `-2`, для отсутствия `-1`); в `AutoNav`/`CascadeDrive` смотреть `TargetKind == Station` и `TargetBodyIndex == -1`.
- HUD: `SpeedMode` (Импульс/Суперкруиз/Каскад), `CascadeDrive.Phase/ChargeProgress/Stage/StageProgress/CooldownRemainingSeconds/FuelCost`, `AutoNav.Phase/Progress/DistanceAu/EtaSeconds/FuelRequired/FuelSufficient/Reason`. Во время каскадного транзита `Speed` в снимке — огромная кинематическая скорость стадии; для HUD скорости в режиме `Cascade` лучше показывать статус «КАСКАДЁР 1/3…» вместо числа.
- Не мутировать состояние мира из UI; тексты уведомлений уже готовы и культурно-инвариантны.

---

## 7. Детерминизм и golden

- Все новые системы — часть пошаговой симуляции `WorldSimulation.Advance(dt)` без `System.Random`, `DateTime`, культуры и wall-clock. Автонавигация и «Каскадёр» используют только состояние ядра и модель системы.
- Digest v7: `darkspace-snapshot-v7`, 12 знаков; новые поля входят в hash. Тесты `DigestV7Tests` проверяют чувствительность ко всем новым полям и round-trip `MessageCodec`.
- Golden `SimulationReplayTests.EliteFlight_MatchesReviewedGolden` (сид `0x51A7`, 660 тиков, сценарий не менялся):
  - **было (v6):** `933bf2c4323c60a8fdb5e5d90517b01090416c233ce562c04ea0879a156ae45e`
  - **стало (v7):** `a9b15dfb14e5fa1c3eea929a6ac37e9374a2b0fd60c234e8b2bed73589a1a34e`
  - значения сценария не изменились: `Speed = 0.0010601398425966898 AU/с`, `Fuel = 45.000000000000284`, `Position = (-0.28206732258909994, -0.1430664299396247, 0.06300142174252557)`, `Supercruise=false`, `Landing.Phase=None`, `Destroyed=false`; новые поля — дефолтные (`SpeedMode=Impulse`, `CascadeDrive.Phase=Idle`, `AutoNav.Phase=Idle`, `AutoNav.Active=false`).
- Подробности канонизации и история хешей — `docs/simulation-replay.md`.

---

## 8. Тесты и результаты

Новые/обновлённые тестовые файлы (все в `tests/UnitTests`, кроме интеграционного):

| Файл | Покрытие |
|---|---|
| `AutoNavTests.cs` | Автонавигация спавн→планета (два детерминированных прогона, оценка топлива, нулевая относительная скорость, стоянка внутри 40R, посадка сразу после прибытия); полный круг «отстыковка → планета → посадка → взлёт → станция → стыковка» с завершением контракта и запасом ≥65 %; спавн→станция (быстро, дёшево, стыковка); ручные отмены (тяга/вращение/суперкруиз/каскад/смена цели/отмена, нулевые команды не прерывают); отказы (нет цели, мало топлива без движения/расхода, Newtonian, док, поверхность, занятый «Каскадёр»). |
| `CascadeDriveTests.cs` | Зарядка/прогресс/отмена J без топлива и кулдауна/повторная зарядка; 3 стадии с фазами и прогрессом, списание топлива на старте прыжка, прибытие на оболочку планеты (дистанция стоянки, нулевая скорость, зазор > 0, без разрушения), кулдаун 10 с и запрет повторной зарядки, истечение кулдауна; прибытие к станции (внутри 0.05 AU, стыковка сразу) и интероп с автонавигацией; запуск из суперкруиза (автосброс); отказы (нет цели, масс-лок у звезды, мало топлива, уничтожен, док, посадка, Newtonian); отмена сменой цели, блокировка штурвала на зарядке, невозможность отмены в транзите; детерминизм двух прогонов + кодек; безопасность оболочки и отсутствие туннелирования на нескольких мирах/целях/станции. |
| `DigestV7Tests.cs` | Формат v7/12 знаков, зависимость hash от `SpeedMode`, `CascadeDrive` (фаза/прогресс/стадия/кулдаун/цена/причина) и `AutoNav` (все поля), round-trip `MessageCodec`. |
| `FuelBudgetTests.cs` | Автонавигационный рейс для `Delivery`/`Survey`/`Supply` (с закупкой груза) с посадкой/взлётом/удержанием 3 с: завершение, дедлайн, смена, запас ≥35 % (фактически ≥79 %), расход укладывается в оценку; цена «Каскадёра» масштабируется по расстоянию и стадиям, списывается ровно, прыжок ≤10 % бака; осмысленность цены заправки (150 кр. = 4–12 % квоты). |
| `HubMissionTests.cs` | `WorldSimulation`/`GameServer` с `initialMissionOfferIndex`: `null` сохраняет поведение и golden-совместимость; валидные слоты 0/1/2 активируют контракт с тика 0 (статус, цель, курсор, уведомления, детерминизм, `InTransit` на первом тике); невалидные индексы (-1, 3, 9999, int.MaxValue) безопасно отклоняются; `runIndex`; завершение контракта из хаба обычным полётом; loopback-рассылка снимка с активным контрактом. |
| `FlightSystemsIntegrationTests.cs` (IntegrationTests) | `GameServer` с контрактом из хаба + `SetTargetCommand` (станция) + `SetAutoNavigateCommand` + `DockStationCommand` + запрет «Каскадёра» в доке через loopback. |
| Обновлены | `RunFeasibilityTests.cs` (проверка остатка ≥35 % бака), `SimulationReplayTests.cs` (golden v7 и дефолтные поля), `DigestV6Tests.cs` (версия v7 и дефолты), `ScalePhysicsTests.cs` (новая ставка суперкруиза 0.01, версия v7), `LandingTests.cs`/`NavigationDockingTests.cs` (цены посадки/взлёта 0.75/1.25 и порог 2.0), `RefuelTests.cs` (цена 3 кр./ед., сценарий нехватки кредитов), `CommandCodecTests.cs` (+ `SetAutoNavigateCommand`, `SetCascadeDriveCommand`), `NoticesTests.cs` (порог топлива при новом расходе), `CollisionResponseTests.cs`/`V2TestKit.cs` (устранена коллизия ключа кэша `FindWorldSeed`, из-за которой порядок параллельных тестов мог выбирать неподходящий мир). |

**Результаты локального прогона (Windows, .NET 8):**
- `dotnet build DarkSpace.sln` — успешно (0 ошибок/предупреждений; см. примечание о временных файлах других агентов в конце).
- `dotnet test tests/UnitTests/UnitTests.csproj` — **727 пройдено, 0 не пройдено** (включая новые тесты и тесты, добавленные параллельно другими агентами).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **15 пройдено, 0 не пройдено**.
- Топливные и временные числа замерены в тестах/временном harness (удалён); см. §4.2.

---

## 9. Оговорки и ограничения

1. **Только `EliteAligned`:** автонавигация и «Каскадёр» работают в элитовской модели полёта; в `Newtonian` обе команды отклоняются (`flight-mode`). В `Newtonian` доступны обычные `Move/Rotate/Supercruise/Jump/Dock`.
2. **Автонавигация не садится и не стыкуется сама:** она останавливает корабль в точке стоянки; игрок/UI затем нажимает `F` (`DockCommand`) для планеты или `G` (`DockStationCommand`) для станции. Стоянка у не-хозяйской планеты — `4R` (внутри локального фрейма), у планеты-хозяина — `40R`, у станции — `min(0.04 AU, 0.5·LocalFrameRadius(host))`.
3. **Масс-лок «Каскадёра» 0.05 AU:** после прибытия к планете/станции корабль оказывается внутри зоны масс-лока; для следующего прыжка нужно сначала отойти (автонавигация/суперкруиз/импульс), даже если кулдаун 10 с уже прошёл. Это сделано намеренно, чтобы нельзя было «спамить» прыжками в гравитационном колодце.
4. **Обход в суперкруизе:** при автосбросе у препятствия автопилот уходит на высоту `8 AU` над эклиптикой (выше z-размаха орбит) и возвращается к цели; это добавляет ~10–15 с к маршруту, но не требует ручного вмешательства.
5. **Оценка топлива консервативна:** `FuelRequired` может превышать фактический расход в 1.2–1.5 раза; отказ при `Fuel < FuelRequired + 2.0` защищает от «застревания» без топлива. В аварийной ситуации при исчерпании топлива автопилот снимается и тормозит остатком.
6. **Цель со скоростью > 0.95·MaxSpeed:** автонавигация отказывает (`target-too-fast`) — у планет массивных звёзд O/B орбитальная скорость может превышать импульсный предел `0.02 AU/с`; «Каскадёр» к таким целям работает (прибытие в локальный фрейм с нулевой относительной скоростью). Автонавигация к газовым гигантам разрешена (стоянка на безопасной оболочке), но посадка на них по-прежнему запрещена.
7. **«Каскадёр» — гиперпривод-абстракция:** 3 стадии по 0.2 с двигают корабль по линейным отрезкам на высоте 64 AU без гравитации/расхода топлива в транзите и с `GForce = 0`; безопасность обеспечивается свип-коллизиями каждый тик и проверкой безопасной оболочки. Топливо списывается на старте `Stage1`; отмена возможна только на зарядке. Если маршрут всё же заблокирован телом, прыжок прерывается в последней безопасной точке (без туннелирования).
8. **Звезда не цель «Каскадёра»/автонавигации:** цель — только планета или станция (`TargetBodyIndex`). Межгалактический `JumpCommand`/`BlackHoleTravel` не тронут и работает как раньше.
9. **Снимок и golden:** схема снимка изменена осознанно (v7), golden-литерал обновлён вручную после проверки неизменности физических значений сценария; старые хеши сохранены в `docs/simulation-replay.md` и комментарии теста. Кроссплатформенный golden на Linux CI локально не перепроверялся (см. оговорки `docs/simulation-replay.md`).
10. **Не входило в задачу:** визуальные эффекты каскада/суперкруиза, звук, привязка клавиш в `SystemFlightView`/`Hub` (это зона UI-агента; Core предоставляет только команды/снимок/уведомления), сохранение новых состояний в сейвы, NPC/бой.
