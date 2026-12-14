# Pioneer: архитектура и физика полёта — референс для Dark Space

**Источник:** [pioneerspacesim/pioneer](https://github.com/pioneerspacesim/pioneer) (C++/Lua).
**Лицензия:** GPL-3.0 (заголовки файлов: `Pioneer Developers`, `licenses/GPL-3.txt`).
**Снимок:** локальный shallow-клон `refs/pioneer`, коммит `f47103a` (2026-11-30). Папка `refs/`
уже в `.gitignore` (строка 59), в репозиторий не попадает и не коммитится.

> **Важно про лицензию.** В `AGENT.md` (§3.1) и `docs/references.md` зафиксировано: GPL-код
> не копируется. Ниже — только пересказ идей, алгоритмы и короткие формулы/константы; строки
> исходников Pioneer в документ не переносятся. Все ссылки на файлы даны относительно
> `refs/pioneer/` и продублированы GitHub URL вида
> `https://github.com/pioneerspacesim/pioneer/blob/master/<path>`.

> **Структура master изменилась.** Бывшие `Ship.cpp/h`, `Ship-AI.cpp`, `ShipAICmd.*`, `ShipType.*`
> сейчас лежат в корне `src/`, а в `src/ship/` остались `Propulsion`, контроллеры, камера, орудия,
> `PrecalcPath` и `ShipViewController`. Ниже используются актуальные пути.

---

## 1. Обзор архитектуры полёта

Поток одного физического тика (60 Гц, см. §2.1):

```
ввод/скрипт → ShipController (PlayerShipController или AICommand)
            → Propulsion: уровни тяги/момента (или AIMatchVel / AIFaceDirection)
            → Ship::TimeStepUpdate: AddRelForce(thrust), AddRelTorque(torque), AddTorque(atmo)
            → DynamicBody::TimeStepUpdate: полушаговый Эйлер (v, ω, q, x), пересчёт внешних сил
            → Ship::UpdateFuel (в конце тика) и UpdateMass (через UpdateFuelStats)
StaticUpdate (раз в тик): controller → StaticUpdate, нагрев/урон, посадка, отсчёт гиперпрыжка
```

| Файл (`refs/pioneer/...`) | Ответственность |
|---|---|
| `src/ship/Propulsion.{h,cpp}` | Компонент силовой установки: 6 линейных + 3 угловых уровня тяги, ограничение ускорения (`linAccelerationCap`), расход топлива и резерв, примитивы AI: `AIMatchVel`, `AIChangeVelBy`, `AIChangeVelDir`, `AIMatchAngVelObjSpace`, `AIFaceDirection`, `AIFaceUpdir`, `AIGetLeadDir`; `calc_ivel` (идеальная скорость торможения). |
| `src/ship/ShipController.{h,cpp}` | Базовый контроллер и enum `FlightControlState` (режимы управления). Для не-игрока `StaticUpdate` просто вызывает `Ship::AITimeStep`. |
| `src/ship/PlayerShipController.{h,cpp}` | Ввод игрока, режимы `MANUAL`/`FIXSPEED`/`FIXHEADING_*`/`AUTOPILOT`, `FlightAssist`, круиз-скорость (set speed), ограничитель скорости, демпфирование вращения, follow-target (позиция/ориентация), mouse-facing, триммер нуля скорости. |
| `src/ship/Propulsion.h` + `Propulsion.cpp` | (см. выше; enum `Thruster`: REVERSE, FORWARD, UP, DOWN, LEFT, RIGHT). |
| `src/ship/PrecalcPath.{h,cpp}` | Аналитические формулы пути/времени/топлива для разгона-торможения с переменной массой и ограничением ускорения (`_norm`, `_acap`, `_mixed`); вызывается из Lua (`LuaShip.cpp`, `LuaSpace.cpp`), а не из C++-AI. |
| `src/ship/CameraController.*`, `ShipViewController.*`, `Headtracker.*` | Только камера/вид/обзор — к физике отношения не имеют. |
| `src/ship/GunManager.*` | Оружие, наведение, боеприпасы (вне задачи полёта). |
| `src/Ship.{h,cpp}` | Корабль: `FlightState` (FLYING, DOCKING, UNDOCKING, DOCKED, LANDED, JUMPING, HYPERSPACE), интегрирование тяги/момента/атмосферы, топливо и масса, шасси (`wheelState`), посадка (`TestLanded`), гиперпрыжок, урон/нагрев/давление, атмосферные силы и момент. |
| `src/Ship-AI.cpp` | `Ship::AITimeStep`, `AIDock`, `AIFlyTo`, `AIOrbit`, `AIKill`, `AIKamikaze`, `AIHoldPosition`; устанавливает `fuelReserve` (0.25 или половина остатка). |
| `src/ShipAICmd.{h,cpp}` | Иерархия `AICommand`: `CMD_DOCK`, `CMD_FLYTO`, `CMD_FLYAROUND`, `CMD_KILL`, `CMD_KAMIKAZE`, `CMD_HOLDPOSITION`, `CMD_FORMATION`; дочерние команды (`ProcessChild`), `calc_ivel`, `MaxEffectRad`, `CheckCollision`, `CheckSuicide`, `GenerateTangent`. |
| `src/ShipType.{h,cpp}` | Загрузка JSON-описаний кораблей (`data/ships/*.json`): тяги, `angular_thrust` (умножается на 0.5), `linAccelerationCap`, массы, `effective_exhaust_velocity`, `fuel_tank_mass`, аэродинамика, `atmospheric_pressure_limit`, `hyperdrive_class`. |
| `src/DynamicBody.{h,cpp}` | Базовое динамическое тело: масса/инерция, силы/моменты, `CalcExternalForce` (гравитация, атмосфера, центробежная/кориолисова в ротирующих фреймах), полушаговый Эйлер, интерполяция для рендера. |
| `src/Body.cpp`, `src/Frame.{h,cpp}` | Иерархия фреймов, переходы между фреймами (`SwitchToFrame`), скорости/позиции относительно фреймов и ротирующих фреймов, орбитальные рельсы. |
| `src/Game.{h,cpp}`, `src/Pi.cpp` | Физический цикл с аккумулятором, `PHYSICS_HZ = 60`, множители времени (1×…10000×, hyperspace), авто-ограничение ускорения времени, `TimeAccelAdjust`. |
| `src/Space.cpp` | Коллизии: импульс с восстановлением 0.35 и скольжением 0.700, вызов `OnCollision` с относительной скоростью. |
| `src/HyperspaceCloud.cpp` | Облако выхода/входа гиперпрыжка (живёт 2 суток, перевозит корабль с отложенным спавном). |
| `src/Player.{h,cpp}` | Игрок: посадка/взлёт (`DoFixspeedTakeoff`), реакции на события, `GetManeuverVelocity` для планировщика. |
| `src/TransferPlanner.{h,cpp}`, `src/SystemView.cpp` | Планировщик манёвров: Δv по осям prograde/normal/radial, выбор времени старта, расчёт орбиты по `Orbit::FromBodyState` (используется картой системы). |
| `data/libs/Ship.lua`, `data/modules/Equipment/Types.lua` | Lua-обёртки гиперпрыжка: `HyperjumpTo`, `GetHyperspaceDetails`, `CheckJump`/`GetRange`/`GetDuration`, безопасные дистанции (планета ≥ 10 км, станция ≥ 1 км), предупреждение о выпущенном шасси. |
| `data/ships/*.json` | Данные кораблей (примеры: `kanara.json`, `sinonatrix.json`). |

---

## 2. Физика полёта

### 2.1. Тик, интегратор, ускорение времени

- `src/gameconsts.h:9`: `PHYSICS_HZ = 60.0`; `src/Game.h:106`: `dt = rate / 60`.
  Ряды множителей (`src/Game.cpp:701-719`): `0, 1, 10, 100, 1000, 10000, 100000` (последний —
  `TIMEACCEL_HYPERSPACE`).
- Физический цикл (`src/Pi.cpp:975-999`): аккумулятор `accumulator += realDelta * rate`,
  пока `accumulator >= dt` выполняется `Game::TimeStep(dt)` (не более 4 тиков на кадр).
  Для рендера — интерполяция `alpha = accumulator / dt`; в доке/стыковке `alpha = 1`.
- Интегратор — **полушаговый Эйлер** (`src/DynamicBody.cpp:229-263`):

  ```
  F  += F_external
  v  += dt · F / m
  ω  += dt · τ / I
  q  ←  Rotate(|ω|·dt, ω̂) · q
  x  += dt · v
  (F, τ) → (F_last, τ_last); F = τ = 0; CalcExternalForce() заново для новых x, v
  ```

  Тяга и момент добавляются в `Ship::TimeStepUpdate` (`src/Ship.cpp:1066-1100`) до вызова базового
  метода; топливо и масса обновляются **после** шага интегрирования.
- Частицы/интерполяция: `UpdateInterpTransform(alpha)` хранит `oldPos` и `oldAngDisplacement`
  (обратный поворот на `(1-alpha)` длины).
- **Коррекции при смене ускорения времени** (`src/Game.cpp:721-738`, `src/Ship.cpp:1142-1151`):
  - при увеличении ускорения времени с включённым демпфированием вращения угловая скорость,
    момент и состояние угловых двигателей обнуляются (чтобы корабль не «крутило»);
  - при уменьшении ускорения времени всем летящим кораблям добавляется полушаговая добавка
    скорости `Δv = dt·F_last/m` (для недеселерирующих — `−2·Δv`) против перелёта автопилота.
- Авто-ограничение ускорения времени (`src/Game.cpp:379-463`): 1× при стрельбе/близости < 1 км,
  далее 10×/100×/1000×/10000× по расстоянию до тел (`rad = max(R, 10000 м)`,
  пороги `rad + 0.0001/0.001/0.01/0.1 AU` и `rad*1.1/2.5/5/500`), 10× при кораблях рядом;
  при ручном управлении ограничение по угловой скорости (`|ω| > 20/rate`); при автопилоте эта
  проверка отключена. В доке/стыковке/прыжке — не выше 10×, в гиперпространстве — 100000×.
- Автопилот игрока в `CONTROL_AUTOPILOT` принудительно запрашивает 1× (`PlayerShipController.cpp:577`).
  Вращение от клавиш при ускоренном времени делится на `timeAccelRate`, чтобы визуально скорость
  разворота не менялась (`PlayerShipController.cpp:712-715`).

### 2.2. Масса, инерция, тяга, ограничение ускорения

- Масса (`Ship.cpp:481-483`, `UpdateMass`): `m = (static_mass + fuelTankMass·fuel)·1000` кг,
  где `static_mass = hullMass + loaded_mass`, `fuel ∈ [0,1]`.
- Момент инерции (`DynamicBody.cpp:156-161`): сфера `I = (2/5)·m·r²`, `r = 0.5·R_collision`
  (`SetMassDistributionFromModel`). Угловая тяга в `ShipType.cpp:176` умножается на `0.5`.
- Тяга с ограничением ускорения (`Propulsion.cpp:191-204`):

  ```
  F_i = min(linThrust[i], linAccelerationCap[i] · m)     // i ∈ {FWD, REV, UP, DOWN, LEFT, RIGHT}
  a_i = F_i / m
  ```

  `*_acceleration_cap` в JSON корабля — это предел ускорения (м/с²), а не силы: например, у
  `kanara.json` `forward_thrust = 800000`, `forward_acceleration_cap = 38.9457`. При малой массе
  тяга ограничена «номиналом», при большой — потолком ускорения (тяга растёт с массой).
- Уровни тяги `s ∈ [−1,1]`; уровень 1 соответствует `F_i` (с учётом cap). Для осей с разной
  мощностью двигателей уровень масштабируется (`ClampLinThrusterState`: `s · F_i / linThrust[i]`),
  чтобы `±1` по каждой оси давал одинаковую долю доступной тяги.
- Суммарная тяга/момент (`Propulsion.h:78-79`): `thrust = s_lin ⊙ F_uncapped(s_lin)`,
  `torque = s_ang · angThrust`; мировые векторы — через `GetOrient()`.
- Пониженная тяга (Shift): `thrustPower = 0.25` (`m_lowThrustPower`) для линейных и угловых осей.
- В `Newtonian`-режиме Dark Space аналог — `ShipPhysicsProfile.Thrust/(DryMass+Fuel)`; полезно
  перенять саму идею **потолка ускорения** (`linAccelerationCap`), чтобы масса влияла на разгон,
  но не ломала управляемость автопилота.

### 2.3. Топливо и Δv

- Секундный расход при полном вперёд (`Propulsion.cpp:232-236`):
  `rate_forward = F_fwd / (fuelTankMass · v_e · 10)` — доля бака в секунду (с учётом `·0.01`
  в `UpdateFuel`, `Propulsion.cpp:238-250`; масса бака в тоннах, `·1000` кг).
- В `UpdateFuel` расход считается по **сумме модулей уровней всех линейных двигателей**:
  `fuel -= dt · (|s_x| + |s_y| + |s_z|) · rate_forward · 0.01`. То есть стрейф/лифт жгут топливо
  с той же ставкой, что и главный двигатель (упрощение), а не по своей тяге.
- Пороги индикации (`Propulsion.h:88-95`): `FUEL_OK > 0.05`, `FUEL_WARNING > 0`, иначе `FUEL_EMPTY`.
- Резерв (`m_reserveFuel`): топливо, которое AI не имеет права тратить; `AIFlyTo`/`AIDock`/`AIOrbit`
  ставят `0.25` (или половину остатка, если топлива < 0.5), `AIDock` после подхода обнуляет резерв.
- Оценка достижимой скорости по Циолковскому (`Propulsion.cpp:253-262`):

  ```
  Δv_fuel = v_e · ln( m / (m − 1000·fuelTankMass·(fuel − reserve)) )
  ```

- При `fuel ≤ 0` линейные и угловые двигатели блокируются (`SetLinThrusterState`/`SetAngThrusterState`).
- Расход не привязан к импульсу в вакууме: тяга тратит топливо даже при противодействии
  внешней силе (компенсация гравитации/следования).

### 2.4. Вращение, угловое демпфирование, доворот

- Угловое ускорение: `α_max = angThrust / I`.
- **AI-контроллер угловой скорости** (`AIMatchAngVelObjSpace`, `Propulsion.cpp:399-419`):
  в объектных осях

  ```
  Δω_треб = (ω_target − ω_current) / (α_max·dt)
  s_ang   = clamp(Δω_треб, −powerLimit, +powerLimit)
  ```

  То есть за один тик достигается любая достижимая целевая угловая скорость (deadbeat).
  `ignoreZeroValues = true` (режим `MANUAL` с выключенным демпфированием) не трогает оси с
  нулевой целью — корабль сохраняет угловой момент по этим осям.
- **Доворот на направление** (`AIFaceDirection`, `Propulsion.cpp:459-520`):
  угол `θ = acos(−head.z)`; желаемая угловая скорость `ω* = av + calc_ivel_pos(θ, 0, α_max)`
  (по сути `0.9·sqrt(2·α_max·θ)` с поправкой на дискретность шага), направление — по проекции
  целевого направления на плоскость XY; затем `Δω = (ω* − ω_current)/(α_max·dt)`.
  `AIFaceUpdir` (`421-457`) — только крен, подводит ось «верх» к заданной.
  При 1× и включённых «последовательных» двигателях (`AI_MAJOR_TURN_ANGLE = 8°`,
  `Propulsion.h:131`) сначала выполняется тангаж/рыскание, затем крен, и линейная тяга на это
  время блокируется (`AICurrentlyTurning`); при ускоренном времени — всё одновременно.
- **Демпфирование вращения у игрока** (`PlayerShipController.cpp:502-590`, `PlayerShipController.h:154`):
  в `FIXSPEED` целевая угловая скорость по умолчанию ноль, т.е. включён «стабилизатор»
  (доворот до нуля). В `MANUAL` демпфирование переключается (клавиша `C`): при выключенном
  нулевые оси игнорируются; `killRot` (клавиша `P`/`X`) — отдельный режим
  `CONTROL_FIXHEADING_KILLROT` с выходом в `MANUAL` при `|ω| < 0.0001`.
- **Mouse-facing** (`PlayerShipController.cpp:632-720`): направление мыши хранится в
  невращающемся фрейме и обновляется относительными движениями мыши (чувствительность
  `≈ 2·10⁻⁵·FOV_vertical` рад/пиксель, ускорение по скорости мыши, ограничение ±0.2 за кадр,
  «залипание»/сброс при `cur·inp > 0` и `cur² > 0.7`). Угловая скорость на доворот —
  `NeededAngVelocityToFaceDirection` (`PlayerShipController.cpp:97-114`):

  ```
  ω* = min( 0.95·sqrt(2·α_max·θ),  θ/(2·dt) )     // направление — кросс-произведение на цель
  ```

  Мышь активна только при удерживаемой правой кнопке.
- Клавиши поворота задают целевую угловую скорость (до ~1 рад/с) и предел мощности по каждой
  оси `angPower = |wantAngVel|` (при Shift — 0.25); `AIMatchAngVelObjSpace` разгоняет/тормозит
  ось с ускорением до `powerLimit·α_max`.

### 2.5. Фреймы, относительные скорости, орбита

- Фреймы образуют иерархию `Frame` (небесные тела, вращающиеся фреймы планет/станций, корневой
  фрейм системы). Тело хранит позицию/скорость в своём фрейме; `GetPositionRelTo`,
  `GetVelocityRelTo` пересчитывают через цепочку фреймов (`Frame.cpp:340-430`, `Body.cpp:205-262`).
- `DynamicBody::CalcExternalForce` (`DynamicBody.cpp:188-227`):
  - гравитация только от тела родительского фрейма: `F_g = −G·m·M·r̂ / r²`
    (в ротирующем фрейме планеты это фактически притяжение планеты);
  - атмосфера — только в ротирующем фрейме планеты;
  - для ротирующего фрейма добавляются **центробежная** `−m·ω×(ω×r)` и **кориолисова**
    `−2m·ω×v` силы.
- `Body::SwitchToFrame` (`Body.cpp:301-322`): при смене фрейма позиция/ориентация переводятся
  матрицей старого фрейма, скорость пересчитывается относительно нового фрейма плюс
  `newFrame->GetStasisVelocity(position)`, чтобы движение осталось непрерывным.
  `Ship::SetFrame` дополнительно сбрасывает состояние факелов.
- Вращающиеся фреймы и орбиты: `ComputeOrbit` (`DynamicBody.cpp:339-355`) в ротирующем фрейме
  возвращает вырожденную орбиту (нельзя считать кеплерову орбиту относительно вращающейся
  планеты); для орбитальных расчётов берётся `GetNonRotFrame()`.
- В Dark Space аналог — `_frameBodyIndex/_frameOffset` в `WorldSimulation` (локальный фрейм
  планеты в `EliteAligned`). Идея Pioneer: при переходе фрейма сохранять **непрерывность скорости**
  (у нас при входе/выходе из зоны скорость вдоль носа просто остаётся скалярной — см. §5, идея 11).

### 2.6. Состояния полёта, шасси, посадка

- `Ship.h:137-144`: `FLYING` (включая автопилот), `DOCKING`, `UNDOCKING`, `DOCKED`, `LANDED`,
  `JUMPING`, `HYPERSPACE`.
- `Ship::SetFlightState` (`Ship.cpp:909-975`) задаёт флаги:
  - `FLYING`: `moving=true, colliding=true, static=false`; при выходе из `DOCKING/DOCKED`
    выставляется `m_launchLockTimeout = clamp(2·mass/40000, 2, 20)` с (толкатель «выпихивает»
    из станции, игрок может прервать тягой); в `DOCKED` — таймаут 0, тяга очищается;
  - `LANDED`: `moving=false, colliding=true, static=true`;
  - `DOCKING/UNDOCKING/DOCKED/HYPERSPACE`: без движения/коллизий; `JUMPING`: движется, без коллизий.
- Шасси (`Ship::SetWheelState`/`StaticUpdate`): `wheelState ∈ [0,1]`, скорость перехода `0.3/с`;
  выпущенное шасси увеличивает коэффициент сопротивления на 25% (`m_dragCoeff = 0.1·(1+0.25·wheel)`)
  и учитывается в нагреве.
- Посадка (`TestLanded`, `Ship.cpp:1008-1038`): только `FLYING`, `launchLockTimeout == 0`,
  `wheelState ≥ 1`, скорость < `MAX_LANDING_SPEED = 30 м/с` (`gameconsts.h:11`), проекция «верх»
  корабля на нормаль поверхности `> 0.95`; далее корабль привязывается к поверхности
  (`SnapLandedShipToTerrain`: позиция по рельефу, ориентация от нормали), скорость/угловая скорость
  обнуляются, состояние `LANDED`.
- Взлёт (`Blastoff`, `Ship.cpp:977-1006`): `LANDED → FLYING`, позиция +2 м, `SetThrusterState(1, 1.0)`
  (вверх), для игрока в ручной посадке — `DoFixspeedTakeoff` (`Player.cpp:363-386`): `FIXSPEED`,
  `CRUISE_UP`, целевая скорость 2 м/с, при старте с орбитальной станции — follow-target по
  ориентации, угловая скорость станции, небольшой тангенциальный + радиальный импульс.
- Коллизии (`Space.cpp:963-998`): восстановление `e = 0.35`, скольжение `0.700` (скорость
  умножается на `1 − 0.7·dt`), импульс по нормали с учётом обратной массы и обратной инерции;
  урон (`DynamicBody.cpp:312-336`): `E = 1e-5·m_другого·v_rel²` (кг), порог 1 г (для груза — всегда).
- `Ship::OnCollision`: удар о планету при `speed < MAX_LANDING_SPEED` и снятом launch-lock
  инициирует `m_testLanded` (мягкая посадка) либо стыковку с наземной станцией, если она рядом.

---

## 3. Управление, ассист полёта и автопилот

### 3.1. Режимы `FlightControlState`

`src/ship/ShipController.h:16-29`:

| Режим | Назначение |
|---|---|
| `CONTROL_MANUAL` | Прямые уровни тяги/момента; демпфирование вращения опционально (клавиша `C`), ограничитель скорости опционален. |
| `CONTROL_FIXSPEED` | «Круиз»/set-speed: полёт с заданной скоростью вдоль носа или «вверх» (при выпущенном шасси — `CRUISE_UP`); assist компенсирует внешние силы и движение цели; включён поворотный демпфер. Переключается клавишей `V`. |
| `CONTROL_FIXHEADING_*` | Автодоворот к направлению: `FORWARD` (по текущей скорости), `BACKWARD`, `NORMAL`, `ANTINORMAL`, `RADIALLY_INWARD`, `RADIALLY_OUTWARD` (относительно текущего радиуса-вектора фрейма), `KILLROT`. |
| `CONTROL_AUTOPILOT` | Управление передано `AICommand`; принудительно 1×, `m_cruiseSpeed = 0`. |

### 3.2. `FIXSPEED` (set-speed / flight assist)

`PlayerShipController::FlightAssist` (`PlayerShipController.cpp:299-479`):

1. **Желаемая скорость** `v_des` в мировых осях фрейма:
   `v_base(follow) + a_follow·dt + v_strafe + v_cruise`.
   - `v_base = v_target + [FOLLOW_ORI] ω_target × (r_ship − r_target)` — базовая скорость точки
     рядом с целью (`GetFollowBaseVelocity`, строки 48-66);
   - `a_follow = (v_target(t) − v_target(t−dt))/dt` + центростремительное `ω_t²·r_⊥`
     (для `FOLLOW_ORI`), т.е. feed-forward ускорение цели;
   - `v_cruise` — вдоль носа (`CRUISE_FWD`: `−Z·cruiseSpeed`) или вверх (`CRUISE_UP`: `+Y·cruiseSpeed`);
   - стрейф от клавиш ограничен `maxStrafeSpeed = 1000 м/с` (или лимитом ограничителя скорости).
2. **Управление круиз-скоростью** (`ChangeCruiseSpeedConstrained`, строки 69-82):
   - клавиши `speedControl` (Enter/RightShift) меняют `cruiseSpeed` на
     `input · max(0.05·|cruise|, 1.0)` м/с за тик;
   - при пересечении нуля скорость «залипает» на 0 до отпускания клавиши вперёд/вверх
     (`stickySpeedKey`); предел — скорость света `3·10⁸ м/с`;
   - клавиши вперёд/назад в `FIXSPEED` меняют **cruiseSpeed** (интеграл ускорения `a·dt`), а не
     выдают постоянную тягу; при отпущенных клавишах скорость поддерживается assist’ом;
   - ограничитель скорости (`L`/`RAlt`) клампит `cruiseSpeed` до `m_speedLimit`.
3. **Перевод в скорость → тяга** (`ApplyTotalAction` → `AIMatchVel` → `AIChangeVelBy`,
   `Propulsion.cpp:349-376`):

   ```
   Δv_obj = R^T·(v_des − v_ship) − R^T·(F_ext/m)·dt
   s_i    = clamp( Δv_obj,i / (a_max,i·dt), −powerLimit_i, +powerLimit_i )
   ```

   `F_ext` включает гравитацию, атмосферу, центробежную/кориолисову силы. Мощность `linPower`
   может быть меньше 1 (пониженная тяга/компенсация), но для компенсации внешних сил
   `FlightAssist` **поднимает предел мощности до 1.0** по осям, где внешняя сила мешает
   удерживать скорость (строки 460-478).
4. **Дрейф** (`IsShipDrifting`, строки 1011-1033): расхождение фактической скорости (за вычетом
   `v_base`) с заданной `cruiseSpeed` в диапазоне `10² < |Δv|² < 1000²` (м/с) — используется,
   чтобы при стрейфе/внешнем воздействии «подхватить» фактическую скорость как новую уставку.
5. **Ограничитель скорости** (`LimitActualSpeed`, строки 116-143, для `MANUAL`/`FIXHEADING`):
   предсказывается скорость следующего кадра с учётом тяги и внешних сил:
   `v' = v + (F_thrust + F_ext)/m·dt`; если `|v'| > v_limit`, вместо тяги запрашивается
   `AIMatchVel(v̂'·v_limit)` — тяга работает только когда разгоняет, и отпускается при торможении.
   При активном автопилоте ограничитель отключается.

Клавиши по умолчанию (`PlayerShipController.cpp:136-166`): тангаж/рыскание/крен `K/I`, `J/L`,
`Q/E`; `P`/`X` — killrot; `C` — демпфирование вращения; `W/S` — тяга вперёд/назад; `R/F` — вверх/вниз;
`A/D` — влево/вправо; `LShift` — пониженная тяга; `Enter/RightShift` — изменение скорости;
`V` — круиз (FIXSPEED); `L`/`RAlt` — ограничитель скорости; `N` — шасси.

### 3.3. Автопилот (`AICommand`)

Иерархия команд (`ShipAICmd.h:22-31`) и ключевые формулы (`ShipAICmd.cpp`):

**`calc_ivel(dist, endvel, acc)`** (`Propulsion.cpp:313-346`) — целевая скорость сближения,
которая успевает затормозить до `endvel` к точке на расстоянии `dist`:

```
v_ideal = 0.9 · sqrt(endvel² + 2·acc·dist)          // 0.9 — запас на дискретность
v_next  = v_ideal − acc·dt
если v_next ≤ 0:  v_ideal = dist / dt               // последний шаг: ровно достичь точки
иначе:            v_ideal = (v_ideal + v_next) / 2  // компенсация перелёта за тик
```

**`AICmdFlyTo`** (`1025-1265`) — полёт к телу/точке фрейма:
- дистанция «vicinity»: `VICINITY_MIN = 15000 м`; для планет/астероидов — `4·MaxEffectRad`
  (`VICINITY_MUL = 4`); для наземных станций/кораблей на поверхности — точка на 15 км над ними;
- `MaxEffectRad` (`688-697`): для станции — `ParkingDistance + 1000`; для прочих нетеррейновых —
  `R + 1000`; для тел с рельефом — `max(R, sqrt(G·M / a_up))` (радиус, где гравитация равна
  ускорению двигателей «вверх»);
- `ParentSafetyAdjust` (`815-852`): если цель за промежуточным телом, цель обрезается до
  расстояния `1.5·MaxEffectRad` от него;
- `CheckCollision` (`753-813`): проверка прохождения пути через сферу `r` вокруг тела;
  при опасности создаётся дочерняя `AICmdFlyAround` с радиусом `erad·1.05` (облёт);
- `CheckSuicide` (`854-903`): энергетический критерий опасного падения на тело:

  ```
  r = |r_ship|, r_safe = safeAlt, d = расстояние вдоль вектора скорости до сферы r_safe
  опасность: v² > 2·( a_fwd·d − G·M·(r − r_safe)/(r·r_safe) )
  ```

  При срабатывании — режим спасения: корабль разворачивается вдоль вектора скорости (или
  против, если гравитация > 0.9·a_up — тогда форсаж вниз по скорости не поможет), доводит «верх»
  на радиальную нормаль, включает полную тягу вверх и вперёд, пока вектор скорости не выйдет
  выше безопасной высоты;
- торможение (`1146-1200`):
  `maxdecel = a_brake − (гравитация вдоль направления на цель)`, где `a_brake = a_fwd` в фазе
  торможения (state 1) и `a_rev` в крейсерской (state 0); для цели-корабля добавляется его
  продольное ускорение (с коэффициентом 0.5, если цель тормозит к нам), и не менее `0.1·a_fwd`;
- боковая скорость: `tt = sqrt(2·dist/maxdecel)`, `sidefactor = v_perp/(0.5·tt)`, при нехватке
  тяги на боковое гашение сначала гасится скорость (`AIFaceDirection(relvel); AIMatchVel(targvel)`),
  иначе `maxdecel_eff = sqrt(maxdecel² − sidefactor²)`;
- **флип для торможения**: в крейсерской фазе (state 0) нос смотрит на `head ≈ rel_dir`;
  при `sdiff < −1.2·maxdecel·dt` включается фаза торможения (state 1), и нос разворачивается на
  `−rel_dir` (кормой к цели), пока `sdiff < 60·maxdecel·dt`; у планеты ниже `sqrt(2)·erad`
  дополнительно доворачивается «верх» к планете;
- **топливный предел**: `fuelspeed = GetSpeedReachedWithFuel()`; для цели-корабля вычитается
  текущая скорость относительно корневого фрейма; если `ispeed > curspeed` и
  `curspeed > 0.9·fuelspeed`, скорость не увеличивается (`1195-1198`);
- завершение: `dist < 0.5·a_min·dt²` → state 3; доворот на цель/центр тела до `±5°`
  (только при `rate ≤ 100×`), `AIMatchAngVelObjSpace(0)`, затем команда завершается.

**`AICmdDock`** (`1357-1485`) — стыковка:
- проверка: давление в атмосфере наземной станции > `atmosphericPressureLimit·max(atmo_shield,1)` →
  `AIERROR_PRESS_TOO_HIGH`; `a_up < g` в точке стыковки → `AIERROR_GRAV_TOO_HIGH`;
- если до станции > 16 км — сначала `AICmdFlyTo`; запрос стыковочного порта/разрешения
  (`GetDockingClearance`, иначе `AIERROR_REFUSED_PERM`);
- 4 состояния: `GetDataStart → FlyToStart → GetDataEnd → FlyToEnd → DockingComplete`;
  берутся точки подхода станции (`APPROACH1`, `APPROACH2`), для наземной станции — посадочная
  площадка с учётом `landingMinOffset`;
- финальный подход: `maxdecel = a_up − g(dockpos)`, `ispeed = calc_ivel(dist, 0, maxdecel)`,
  `vdiff = ispeed·rel_dir − rel_vel`, тяга через `AIChangeVelDir` (гасит боковую составляющую);
- ориентация: доворот по `dock_dir` и `dock_up_dir` с **упреждением на вращение станции**
  (`trot ← trot·Rotate(|ω|·dt, ω̂)`), `AIFaceUpdir` для крена; шасси выпускается (`SetWheelState(true)`);
  переход к следующему состоянию при ошибке направления < 0.01 рад и шасси ≥ 1.

**`AICmdFlyAround`** (`1527-1697`) — орбита/облёт тела:
- высота `alt` зажимается в `[MaxEffectRad, 0.95·R_frame]`;
- круговая скорость по умолчанию (`1546-1550`):

  ```
  v = sqrt( alt·0.8·a_min + G·M / alt )        // M = 0 для нетеррейновых тел (станции)
  ```

  т.е. гравитационная круговая скорость плюс запас на управление/поддержание высоты;
- если корабль далеко/перелетел — строится касательная точка (`GenerateTangent`, `733-751`) и
  дочерняя `FlyTo` к ней; иначе `tanvel = v·fwd_dir`, высотная поправка
  `v_rad = calc_ivel(текущий_радиус − alt, 0, a_min)`, `finalvel = tanvel + v_rad·r̂`,
  доворот по касательной и «верх» от тела; орбита считается установившейся после двух тиков с
  `|тяга|² < 0.01`; `MaxVel` (`1601-1612`) ограничивает скорость у цели
  `sqrt(2·a_rev·dist)` и `max(0.05·alt, alt − alt_target)/dt`.

**`AICmdHoldPosition`** (`1502-1507`): `AIMatchVel(0)` — удержание нулевой скорости относительно
текущего фрейма (компенсация вращения/гравитации внешними силами).
**`AICmdFormation`** (`1755-1806`): при расстоянии > 30 км — `FlyTo`, иначе удержание смещения
`posoff` в системе цели с feed-forward ускорением цели; `AICmdKamikaze` (`267-323`) — перехват с
`aimCollisionSpeed = 2·a_fwd`, торможение `a_fwd/4`, `aimRelSpeed = sqrt(v_c² + 2·d·a_fwd/4)`.
**`AICmdKill`** (`385-585`) — боевой БП: упреждение `AIGetLeadDir` (две итерации
`t = |p|/v_пр`; `lead = p + v·t + 0.5·a·t²`), уклонение/сближение с `reqdist ≈ 500 м`, случайные
ошибки через `Pi::rng` (для детерминированного ядра не годится).

### 3.4. Гиперпрыжок

- `Ship::CheckHyperjumpCapability` (`Ship.cpp:810-819`): прыжок разрешён только в состоянии
  `FLYING` или `JUMPING` (иначе `HYPERJUMP_SAFETY_LOCKOUT`); в гиперпространстве —
  `HYPERJUMP_DRIVE_ACTIVE`.
- `InitiateHyperjumpTo` (`821-837`): валидная система, состояние `FLYING`, `warmup_time ≥ 1`,
  не та же система; иначе `SAFETY_LOCKOUT` / `CURRENT_SYSTEM`.
- Проверки дальности/топлива/времени — в Lua (`data/modules/Equipment/Types.lua:131-260`):
  `CheckJump` сравнивает расстояние с текущей дальностью (`Range = (storedFuel·E)^exp`,
  E зависит от массы и резерва), считает расход топлива и длительность; при нехватке —
  `OUT_OF_RANGE` / `INSUFFICIENT_FUEL`; `warmup_time = 5 + 1.5·hyperclass` секунд.
- Безопасная дистанция (`data/libs/Ship.lua:117-147`): от планеты/звезды — высота ≥ 10 км,
  от орбитальной станции — ≥ 1 км; при `is_legal` и нарушении Lua запускает `AIEnterLowOrbit`.
  Выпущенное шасси даёт предупреждение.
- Отсчёт (`Ship.cpp:1463-1500`, `StaticUpdate`): каждый тик вызывается Lua-функция `checks`
  (может отменить прыжок); при `wheelState ≠ 0` у игрока прыжок отменяется; при завершении
  отсчёта и убранном шасси → `JUMPING`, `OnBeforeEnterHyperspace`; на следующем тике
  `EnterHyperspace` (`1769-1785`) → `HYPERSPACE`, создаётся `HyperspaceCloud` (живёт 2 суток,
  `HyperspaceCloud.cpp:23`), корабль удаляется из `Space`.
- Переход в целевую систему (`Game.cpp:566-699`): игрок ставится в точку выхода с некоторой
  скоростью и ориентацией вдоль неё; топливо гипердвигателя списывается при выходе
  (`OnLeaveHyperspace`); опоздавшие/ранние NPC-облака обрабатываются приближённой моделью
  «половину пути разгон, половину торможение». В гиперпространстве — `TIMEACCEL_HYPERSPACE`
  (100000×), рендер-время ускоряется.

---

## 4. Атмосферный полёт (кратко)

Реализован в `Ship.cpp`/`DynamicBody.cpp`; для Dark Space (PS1-скоуп, вакуум) — в основном
источник идей для визуала входа в атмосферу и предупреждений, не для переноса.

- **Сопротивление** (`Ship::CalcAtmosphericForce`, `Ship.cpp:492-550`): скорость переводится в
  локальные оси; для каждой оси
  `F_i = −sign(v_i)·(ρ/2)·v_i²·A_i·Cd_i` (площади и коэффициенты из `ShipType`:
  `top/side/front_cross_section`, `*_drag_coeff`; по умолчанию 1.0 и 0.1).
- **Подъёмная сила**: `α_y = v_local.normalized.y`; если `|α_y| < 0.61`, то
  `a = cos((|α_y| − 0.31)·5)·sign(α_y)`, `F_lift,y = −0.2·(ρ/2)·v_z²·A_top·C_L·a`
  (пик около 20°, срыв к ~35°; множитель 0.2 — эмпирический).
- **Аэродинамический момент** (`CalcAtmoTorque`, `552-570`): разворачивает корабль носом по
  потоку: `τ = F_drag·(−(v̂ × (−forward)))·((A_top+A_side)/(4·A_front))·0.3·aeroStability/rate`,
  `F_drag = (ρ/2)·|v|²·A_top·0.1`; применяется только при `|v| > 100 м/с`.
- **Сглаживание по тикам** (`DynamicBody.cpp:204-219`): приращение атмосферной силы за тик
  ограничено `+1 м/с²` (≈0.1 g) на массу — защита от взрыва на высоком ускорении времени.
- **Нагрев** (`Ship.cpp:1155-1163`): `dragGs = |F_atmo|/(m·9.81)`;
  `T = dragGs / (15·(1 + atmo_shield_cap + 2·(1 − wheelState)))`; при `T > 1` наносится урон
  (`DoDamage(T)` → `T·0.01` кг). То есть нагрев — прокси по перегрузке сопротивления, не
  физический тепловой поток.
- **Давление**: если `pressure > atmosphericPressureLimit·max(atmo_shield_cap, 1)` — урон
  `pressure − atmosphericPressureLimit` за тик (`Ship.cpp:1322-1335`).
- **Визуал входа** (`CalcReentryGlowIntensity`, `1883-1899`): `v_adj = |v|·sqrt(ρ)`; свечение
  щита от `350` до `600` (при ρ = 1 атм) (`Sfx.h:63-64`) — простая и переносимая идея для
  HUD/эффекта «жарко» без полной аэродинамики.
- **Топливный сбор** (`StaticUpdate`): при полёте в атмосфере газового гиганта с `fuel_scoop_cap > 0`,
  носом по потоку (`dot > 0.90`) и `speed·density > 30` набирается водород с темпом
  `speed·density·0.0002·fuel_scoop_cap` — пример «медленного» игрового цикла, но с реальным
  временем и плотностью атмосферы.

---

## 5. Что перенять в Dark Space

Оценка наших файлов: `src/Core/Simulation/WorldSimulation.cs` (970 строк; `EliteAligned` — скалярная
скорость вдоль носа с governor’ом `SpeedLimitAt`, `Newtonian` — сглаженная гравитация; оба режима
уже детерминированы и не используют случайность), `src/Core/Systems/Physics/ShipPhysicsProfile.cs`
(профиль: масса 50+50, тяга 50, `v_e = 60`, `MaxSpeed 4`, `SpeedAcceleration 0.5`,
`AngularAcceleration 5`, `MaxAngularRate 1.8`, `AngularDamping 3`, `TurnResponsiveness 14`,
authority pitch/yaw/roll 1.0/0.35/0.9), `GForce.cs` (перегрузка, пороги 6/9 g),
`src/Core/Systems/Orbital/SystemScale.cs` и `StarSystemModel.cs` (`SpeedLimitAt`, `DockRadius`,
`StationDockRadius`, локальный фрейм `LocalFrameBodyAt`), `src/Gameplay/Ship/SystemFlightView.cs`
(ввод: W/S — тангаж, A/D — крен, Q/E — рыскание, мышь/Shift/Ctrl — тяга, X — суперкруиз, F/G — посадка/
стыковка, T/F — цели; фиксированный тик `FixedDelta = 1/60`, `ThrustResponse = 9`) и
`ShipHud.cs` / `SystemMapOverlay.cs` (HUD: скорость, шкала лимита, g, маркер скорости, scanner).

Ниже — 12 идей в порядке приоритета. Тег **[Ядро]** означает детерминированную логику
(`WorldSimulation`/`Core`, только состояние + команды + фиксированный `dt`, без `DateTime`, `Random`,
кадрового времени и Godot-типов); **[Представление]** — только HUD/камера/ввод.

### 1. [Ядро] Set-speed / flight-assist с deadbeat-подбором тяги
**Что:** добавить в `EliteAligned` (и как общий примитив для `Newtonian`) режим «заданной
скорости»: игрок задаёт `cruiseSpeed` вдоль носа (или целиком вектор скорости), а ядро каждый тик
подбирает тягу так, чтобы выйти на неё за один шаг, компенсируя внешние силы и движение фрейма/
станции.
**Как:** чистая функция в `WorldSimulation` (или новый `Core/Systems/Physics/VelocityMatch.cs`):
`Δv_obj = R^T(v_des − v) − R^T(F_ext/m)·dt`; `s_i = clamp(Δv_obj,i/(a_max,i·dt), −power, power)`;
`a_max,i` из `ShipPhysicsProfile.Acceleration(Thrust·доля, Fuel)`. Расход топлива — по `|s_i|·Thrust`
через `MassFlowRate`. В `EliteAligned` `v_des = nose·cruiseSpeed` (+ `v_target` при follow-цели);
в `Newtonian` это даёт нормальный «assist off/on» без экспоненциального `FlightAssistDrag`.
Ограничение мощности (`low power 0.25`) и приоритет компенсации внешних сил (поднимать `power` до 1
по осям, где внешняя сила мешает) — как в Pioneer.
**Опора Pioneer:** `PlayerShipController.cpp:299-479` (`FlightAssist`), `Propulsion.cpp:357-376`
(`AIChangeVelBy`), `PlayerShipController.cpp:116-143` (`LimitActualSpeed`).
**Проверка:** unit-тест «из состояния покоя за один тик достигается скорость ≤ a_max·dt»,
«при отключённом assist скорость в вакууме сохраняется», «расход топлива за манёвр = Δv-бюджет».

### 2. [Ядро] Автопилот подхода/стыковки/орбиты (state machine поверх ядра)
**Что:** заменить «телепорт-стыковку по кнопке G/F» (сейчас `ApplyDockStation`/`ApplyDock` требуют
лишь расстояния ≤ `StationDockRadius`/`DockRadius`) на детерминированный автопилот: `FlyTo` →
`Brake` → `Align` → `Dock` и `Orbit`. Команда `EngageAutopilotCommand` (новая) + состояние в
`WorldSimulation` (или `Autopilot` как часть `SimulationSnapshot`), шаг — один вызов на тик.
**Формулы:**
- тормозная уставка `calc_ivel(d, 0, a)`: `v = 0.9·sqrt(2·a·d)` с поправкой на шаг:
  если `v − a·dt ≤ 0` → `d/dt`, иначе `(v + (v − a·dt))/2` (`Propulsion.cpp:313-346`);
- `a_brake = a_up − g_local(r)` для финального подхода к станции; для орбитального перехода
  `a_brake` = тяга вперёд/назад минус проекция гравитации на направление цели;
- торможение «кормой вперёд» (разворот на `−rel_dir`) при `v > v_ideal`, иначе нос на цель;
- финальный подход к станции: скорость относительно станции (станция движется по
  `StarSystemModel.StationPosition`), упреждение на вращение/движение станции, выравнивание по
  направлению стыковки; `Orbit`: касательная скорость
  `v = sqrt(μ/r + 0.8·a_min·(r − R))` (`ShipAICmd.cpp:1546-1550`), вход в точку касания.
**Где:** `WorldSimulation.cs`, `StarSystemModel.cs` (`SpeedLimitAt`, `DockRadius`,
`StationDockRadius`), новый `src/Core/Simulation/AutopilotCommand.cs`. Для `Dock` в `EliteAligned`
проще: автопилот управляет `_speed` и `_orientation`, а в `Newtonian` — вектором скорости.
**Опора Pioneer:** `ShipAICmd.cpp:1025-1265` (`AICmdFlyTo`), `1357-1485` (`AICmdDock`),
`1527-1697` (`AICmdFlyAround`), `Ship-AI.cpp:92-123` (резерв топлива перед автопилотом).
**Проверка:** replay-тест (одинаковые команды → одинаковый хеш), «нет перелёта: минимальная
дистанция ≥ 0 и финальная относительная скорость < ε», «время подхода конечно».

### 3. [Ядро] Контроллер доворота: killrot, «на цель», «по скорости», prograde/retrograde
**Что:** в ядро вынести решатель угловой скорости по направлению (сейчас в `WorldSimulation`
есть только экспоненциальное/инерционное вращение от `RotateCommand`, а в представлении —
сырой ввод). Дать игроку и автопилоту команды «довернуть нос на вектор» (клавиша-«killrot»,
кнопка «выровнять на цель», режимы prograde/retrograde/normal/radial как в Pioneer).
**Формулы:**
- `ω* = sign·0.95·sqrt(2·α_max·θ)`, ограничение `θ/(2·dt)`, направление — из кросс-произведения
  текущего носа и цели;
- `Δω = clamp((ω* − ω)/(α_max·dt), −P, P)`, `α_max = AngularAcceleration` (или с учётом
  `MaxAngularRate`/authority); выход из `killrot` при `|ω| < 1e-4`.
- При включённых стабилизаторах (`AngularDamping > 0`) — экспоненциальный подход к `ω*`
  (`TurnResponsiveness`), при `AngularDamping = 0` — чисто ньютоновский разгон с ограничением
  импульса; «пониженная тяга» 0.25 масштабирует и `ω*`, и предел `P`.
**Опора Pioneer:** `PlayerShipController.cpp:97-114, 555-574, 723`, `Propulsion.cpp:399-520`.
**Проверка:** угол и угловая скорость сходятся к нулю без перерегулирования; при `dt`, вдвое
меньшем, результат в пределах допуска; знак и ось соответствуют `ShipAxes`.

### 4. [Ядро] Предиктивный ограничитель скорости и «залипание» нуля
**Что:** в `EliteAligned` governor сейчас жёстко срезает `_speed` до `SpeedLimitAt` (по сути
телепорт скорости вниз на величину превышения за тик, см. `WorldSimulation.cs:554-560`), а
`SpeedLimitAt` уже даёт тормозной конверт `min(v_max, sqrt(v_min² + 2·a·clearance))`
(`StarSystemModel.cs:175-210`). Идея Pioneer: ограничитель не режет скорость, а **предсказывает**
следующий кадр и при превышении переводит управление в режим удержания скорости.
**Как:** в `EliteAligned` при `_speed > speedLimit` не присваивать `speedLimit` мгновенно, а
запрашивать `min(_speed, ...)` с темпом `SpeedAcceleration` (это уже есть в текущем коде как
`Max(speedLimit, _speed − a·dt)`), но дополнительно ограничивать **тягу**: если разгоняющая
тяга приводит к превышению лимита в следующем тике, заменить её на торможение/удержание
(`v' = v + a_thrust·dt`; если `|v'| > limit`, тормозить). Для режима set-speed — «залипание»
нуля при пересечении (не проваливаться в отрицательную скорость, пока игрок не отпустил
клавишу). В `Newtonian` — аналог `LimitActualSpeed` по вектору скорости.
**Опора Pioneer:** `PlayerShipController.cpp:69-82, 116-143`.
**Проверка:** скорость никогда не превышает лимит в тике; при снятии лимита скорость
восстанавливается плавно; нет осцилляции знака тяги (гистерезис/один переключатель в тик).

### 5. [Ядро] Топливный резерв и ограничение автопилота по Δv (Циолковский)
**Что:** в `ShipPhysicsProfile` уже есть `RemainingDeltaV(Fuel)`; добавить `FuelReserve` в
`WorldSimulation` и использовать в автопилоте/ассисте как «неприкосновенный запас»: если
оставшегося Δv (за вычетом резерва) не хватает на торможение/манёвр, автопилот ограничивает
целевую скорость или отказывается от команды (статус в снимке/чате), как `GetSpeedReachedWithFuel`
в Pioneer.
**Формулы:** `Δv_avail = profile.RemainingDeltaV(max(0, Fuel − Reserve))`; предельная скорость
`v ≤ Δv_avail` (для относительного движения — минус текущая скорость относительно фрейма);
при подлёте тормозная уставка `calc_ivel` дополнительно клампится `v ≤ max(Δv_avail, v_текущая)`;
порог резерва: `0.25` полного бака или `Fuel/2`, если топлива меньше половины (Pioneer
`Ship-AI.cpp:92-123`), в доке — 0.
**Опора Pioneer:** `Propulsion.cpp:253-262`, `ShipAICmd.cpp:1195-1198, 1419`.
**Проверка:** автопилот не может израсходовать топливо ниже резерва; Δv-бюджет манёвра
сходится с `Δv = v_e·ln(m0/mf)` в пределах шага интегратора.

### 6. [Ядро] Орбитальный assist и проверка «орбитальной достижимости»
**Что:** добавить в ядро проверку/подсказку «можно ли выйти на круговую орбиту радиусом r над
телом» и assist «circularize» (по команде): целевая скорость = касательная к текущему радиусу
величиной `sqrt(μ/r)` (или `sqrt(μ/r + 0.8·a_min·(r − R))` как в Pioneer — запас на управление),
плюс радиус `MaxEffectRad = max(R, sqrt(μ/a_up))` — минимальная высота, где двигатели «вверх»
ещё удерживают корабль (полезно для HUD «минимальная орбита»). В `EliteAligned` это
осмысленно только при переключении в `Newtonian` или как «режим орбиты» с местным фреймом.
**Опора Pioneer:** `ShipAICmd.cpp:688-697` (`MaxEffectRad`), `1527-1697` (`AICmdFlyAround::Setup`),
`data/libs/Ship.lua` (`IsHyperjumpAllowed`, `AIEnterLowOrbit`).
**Проверка:** инвариант vis-viva/энергии для получившейся орбиты; при `a_up < g` на радиусе R
`MaxEffectRad > R`.

### 7. [Ядро] Энергетический контроль торможения в гравитационном поле («CheckSuicide»)
**Что:** в `Newtonian` и в локальном фрейме планет добавить проверку: если корабль идёт к телу
и `v² > 2·(a_brake·d − (Φ(r) − Φ(r_safe)))` (в однородном приближении Pioneer:
`v² > 2·(a_fwd·d − G·M·(r − r_safe)/(r·r_safe))`), включать аварийный assist: разворот кормой/носом
вдоль скорости и полная тяга, плюс предупреждение в HUD. В `EliteAligned` — как «мягкий»
вариант: governor не даёт разгоняться быстрее, чем позволяет тормозной контур с учётом
гравитации. Это превращает «притяжение планеты» в реальную механику, а не только в цифру на HUD.
**Опора Pioneer:** `ShipAICmd.cpp:854-903` (`CheckSuicide`), `1073-1099` (режим спасения),
`ShipAICmd.cpp:688-697` (радиус безопасности).
**Проверка:** тест на энергию (свободное падение без тяги не «спасается»; при включённом assist
скорость у поверхности ≤ безопасной); детерминированный replay.

### 8. [Ядро] G-лимиты и перегрузка как игровой ресурс
**Что:** Pioneer перегрузку как ограничение не моделирует (только звук «кряхтения» корпуса при
атмосферной перегрузке > 10 м/с² и рывке > 2.5 м/с³, `Player.cpp:302-326`, и нагрев по `dragGs`).
В Dark Space уже есть `GForce.Local` и пороги 6/9 g (`GForce.cs:56-59`). Идеи:
(a) при включённом assist ограничивать угловую скорость на скорости `|v|` так, чтобы
`|ω×v|/g0 ≤ g_limit` (например, `g_limit = 3g` для обычного assist и `9g` для аварийного),
т.е. `|ω_max| = g_limit·g0/|v|`; (b) детерминированный `PilotGState` (накопление «серой/красной
пелены» по тикам при выходе за пороги, восстановление в покое) — только целочисленные/детерминированные
операции; (c) в `EliteAligned` при `|ω|` на максимальной скорости `GForce` уже показывает
`ω×v/g0 = 1.8·4/1 = 7.2g` — assist может снижать `MaxAngularRate` при разгоне или включать
«осторожный» режим.
**Опора Pioneer:** `Player.cpp:302-326`, `Ship.cpp:1155-1163`, `GForce.cs:35-59`.
**Проверка:** `|GForce.Local| ≤ g_limit` при assist-довороте; `PilotGState` воспроизводим по
тикам и не зависит от кадров.

### 9. [Ядро] Явные полётные состояния и допуски стыковки/посадки/расстыковки
**Что:** сейчас `WorldSimulation` различает только `DockedStation`, `DockedBodyIndex`,
`SupercruiseActive`, `Destroyed`. Добавить компактный `ShipFlightState` (`Flying`, `Docking`,
`Docked`, `Landing`, `Landed`, `Jumping`) + проверки допуска: стыковка/посадка возможны только
при относительной скорости ≤ порога (аналог `MAX_LANDING_SPEED = 30 м/с` в Pioneer) и
ориентации в конусе (например, `up·normal > 0.95`), а расстыковка даёт короткий `launch lock`
(2–20 с, аналог `clamp(2·m/40000, 2, 20)`) и/или импульс отталкивания; в `Docked` физика не
интегрируется, но позиция следует за станцией (у нас уже есть `UpdateDockedPosition`).
**Опора Pioneer:** `Ship.cpp:909-975, 1008-1038`, `gameconsts.h:11`, `Space.cpp:963-998`
(восстановление 0.35, скольжение 0.700, урон `1e-5·m·v²`).
**Проверка:** быстрая стыковка/посадка отклоняются; посадка на 30 м/с относительно планеты/станции
проходит; после undock корабль не «прилипает» обратно.

### 10. [Ядро] Follow-target и согласование скоростей с движущейся станцией/планетой
**Что:** в `EliteAligned` скорость — вдоль носа относительно локального фрейма, поэтому
«стоять рядом со станцией» или стыковаться с движущейся станцией (`StationOrbitSpeedMin/Max
= 0.002..0.008 SU/с`) без отдельного assist неудобно. Идея Pioneer: режим follow с базовой
скоростью `v_target + [ORI] ω_target × (r − r_target)`, feed-forward ускорением цели
`(v_target(t) − v_target(t−dt))/dt + ω_t²·r_⊥` и ограничением дистанции (1 000 000 м для позиции,
10 000 м для ориентации, `PlayerShipController.h:69-77`); «hold position» — это `AIMatchVel(0)`
в текущем фрейме (`AICmdHoldPosition`, `ShipAICmd.cpp:1502-1507`). В `Newtonian` это
естественно ложится на идею №1; в `EliteAligned` можно ввести «V-режим» для док-подхода:
удержание позиции/скорости относительно станции с коррекцией по Δv.
**Опора Pioneer:** `PlayerShipController.cpp:48-66, 326-351`; `PlayerShipController.h:69-77`.
**Проверка:** при неподвижной станции assist удерживает дистанцию с точностью до шага
интегратора; при орбитальном движении станции относительная скорость → 0.

### 11. [Ядро] Согласованность фреймов и ускорения времени (детерминизм + UX)
**Что:** (а) при входе/выходе из локального фрейма планеты (`UpdateLocalFrame`,
`WorldSimulation.cs:581-604`) сохранять непрерывность **вектора** скорости (сейчас при смене
фрейма `_speed`/`_velocity` просто продолжают указывать вдоль носа, а позиция планеты
скачком пересчитывается — на границе зоны это даёт скачок мировой скорости); (б) если
появится ускорение времени — не тащить в ядро `TimeAccelAdjust`/аккумулятор из `Pi.cpp`:
оставить фиксированный тик 1/60 (`SystemFlightView.FixedDelta`), ускорение времени — только
как множитель числа одинаковых тиков или `dt = k/60` с явной фиксацией в replay; (в) при
изменении ускорения времени/масштаба обнулять `_angularVelocity` при включённых стабилизаторах
(как `Game::SetTimeAccel`, `Game.cpp:721-729`) и ограничивать ускорение вблизи тел/станций
логикой, аналогичной `UpdateTimeAccel` (`Game.cpp:379-463`); (г) сглаживание ввода
(`ThrustResponse = 9` в `SystemFlightView.ReadThrust`) оставить в представлении — в ядро
должны приходить уже готовые значения `MoveCommand`/`RotateCommand`, иначе клиенты и replay
разойдутся.
**Опора Pioneer:** `Game.cpp:379-463, 701-738`, `Pi.cpp:975-999`, `Body.cpp:301-322`,
`PlayerShipController.cpp:710-716`.
**Проверка:** переход через границу локального фрейма — позиция и скорость непрерывны
(допуск на шаг); одинаковый набор команд при разном FPS даёт одинаковый хеш.

### 12. [Представление] HUD: упреждение, дрейф, маркеры и тормозной контур
**Что:** в `SystemFlightView.UpdateHud` / `ShipHud` / `SystemMapOverlay` (только чтение
`SimulationSnapshot`, без изменения мира):
- **маркер упреждения** для цели/оружия: две итерации `t = |p|/v_пр`;
  `lead = p + v·t + 0.5·a·t²` (`AIGetLeadDir`, `Propulsion.cpp:523-544`), отображать, только
  если цель в пределах дальности;
- **индикатор дрейфа**: разница между фактической скоростью и заданной/лимитом
  (`IsShipDrifting`: порог 10…1000 м/с, `PlayerShipController.cpp:1011-1033`) — полезно в
  `Newtonian` и при стрейфе;
- **маркеры prograde/retrograde/normal/radial** (вычисляются из `Velocity` и
  `Position - BodyPosition`), **стрелка тормозного контура** (уже есть `SpeedLimit` в HUD —
  добавить деление «безопасно/перебор» и расстояние до конверта);
- **подсказки стыковки/посадки**: «скорость мала, доверните нос» / «выпустите шасси» — по
  состоянию автопилота/допуска из ядра;
- **«жарко»/вход в атмосферу**: аналог `v_adj = v·sqrt(ρ)` (Pioneer 350…600) как чисто
  визуальный порог, если появится атмосфера.
**Опора Pioneer:** `Propulsion.cpp:523-544`, `PlayerShipController.cpp:1011-1033`,
`Ship.cpp:1883-1899`, `SystemFlightView.cs:1071-1173` (текущий `UpdateHud`), `ShipHud.cs:39-59`.

### Сводка приоритетов

| # | Идея | Слой | Эффект | Сложность |
|---|---|---|---|---|
| 1 | Set-speed / deadbeat velocity match | Ядро | Высокий: управляемость, основа для автопилота | Средняя |
| 2 | Автопилот подхода/стыковки/орбиты | Ядро | Высокий: убирает телепорт-стыковку | Высокая |
| 3 | Контроллер доворота (killrot/align/aim) | Ядро | Высокий: прицеливание, стыковка, автопилот | Средняя |
| 4 | Предиктивный ограничитель скорости + sticky 0 | Ядро | Средний: плавный подход без осцилляций | Низкая |
| 5 | Топливный резерв и Δv-лимит автопилота | Ядро | Средний: не даёт застрять без топлива | Низкая |
| 6 | Орбитальный assist / MaxEffectRad | Ядро | Средний: осмысленные орбиты | Средняя |
| 7 | Энергетический контроль торможения | Ядро | Средний: гравитация как механика | Низкая–средняя |
| 8 | G-лимиты и перегрузка пилота | Ядро | Средний: тактика на скорости | Средняя |
| 9 | Полётные состояния и допуски стыковки | Ядро | Средний: честные стыковка/посадка | Средняя |
| 10 | Follow-target / скорость относительно станции | Ядро | Средний: стыковка с орбитальной станцией | Средняя |
| 11 | Фреймы и ускорение времени без потери детерминизма | Ядро | Низкий–средний: корректность/сеть | Низкая |
| 12 | HUD: упреждение, дрейф, маркеры, контур | Представление | Средний: читаемость полёта | Низкая–средняя |

---

## 6. Что НЕ копировать

1. **GPL-код, данные и ассеты.** Нельзя переносить строки C++/Lua, JSON-описания кораблей,
   модели, текстуры, звуки или таблицы констант из `data/`. Допустимы только пересказанные
   идеи, формулы и отдельные числовые ориентиры (например, `PHYSICS_HZ = 60`,
   `MAX_LANDING_SPEED = 30 м/с`).
2. **Полную атмосферную модель.** Тензор сопротивления по осям, подъёмная сила по AoA, аэро-
   момент, нагрев/давление, топливный сбор, шейдер входа в атмосферу — вне PS1-скоупа и
   требуют рельефа, плотной атмосферы и отдельных тестов. Для Dark Space достаточно идеи
   визуального/порогового «жарко» (§5, №12) и, при необходимости, простого сопротивления
   `0.5·ρ·v²·A·Cd` без подъёмной силы и моментов.
3. **Полную иерархию вращающихся фреймов и 64-битные метры.** `Frame`-дерево Pioneer с
   `GetStasisVelocity`, кориолисовыми/центробежными силами в `DynamicBody`, переключением
   фреймов и интерполяцией `oldPos` завязано на метры/секунды и движок рендера. У нас SU-шкала
   (`SystemScale`), один локальный фрейм и детерминированный `dt` — переносить это целиком
   нельзя; достаточно идей непрерывности скорости и «не считать орбиту в ротирующем фрейме».
4. **Ускорение времени 10×…10000× и «трюки» `TimeAccelAdjust`.** Реальное время, аккумулятор
   кадров, полушаговые добавки скорости при смене множителя и `GetInvTimeAccelRate` в формулах
   вращения/аэродинамики несовместимы с фиксированным детерминированным тиком и сетевым
   снапшотом. Если warp нужен — только как детерминированное число тиков/заданный `dt` с
   тестом replay.
5. **Lua-скрипты, `Pi::rng` и боевой AI.** `data/libs/Ship.lua`, `Equipment/Types.lua`-логика
   гиперпрыжка, `AICmdKill`/`AICmdKamikaze` с `Pi::rng.Double()`, `time(nullptr)` в `DoDamage`
   и `SDL_GetRelativeMouseState` — источники недетерминизма и лишней сложности; наши правила
   должны жить в C#-ядре, а генерация случайностей — в `DeterministicRandom`.
6. **6DOF-профиль тяги в ньютонах/тоннах и «костыль» `angThrust·0.5`.** Не смешивать единицы
   Pioneer (кг, Н, м, тонны) с нашими SU-единицами и `ShipPhysicsProfile`; не переносить
   конкретные `forward_thrust`/`acceleration_cap` из `data/ships/*.json` — это чужой баланс.
7. **Сложную стыковочную анимацию, waypoint-модели станций, 3D-коллизии, кокпит/камеру/
   headtracker.** `CameraController`, `ShipViewController`, `Headtracker`, `SpaceStation`
   waypoints и коллайдеры — вне задачи и вне PS1-эстетики; в Dark Space стыковка/посадка
   должны оставаться лёгкими детерминированными правилами.

---

## 7. Ключевые файлы Pioneer (локально и URL)

| Файл (`refs/pioneer/...`) | О чём | URL |
|---|---|---|
| `src/ship/Propulsion.cpp` | Тяга, cap ускорения, топливо, AI-примитивы, `calc_ivel`, lead | https://github.com/pioneerspacesim/pioneer/blob/master/src/ship/Propulsion.cpp |
| `src/ship/Propulsion.h` | Интерфейс `Propulsion`, `Thruster`, `AI_MAJOR_TURN_ANGLE`, `FuelState` | https://github.com/pioneerspacesim/pioneer/blob/master/src/ship/Propulsion.h |
| `src/ship/PlayerShipController.cpp` | `FIXSPEED`, `FlightAssist`, стрейф, круиз-скорость, лимитер, мышь | https://github.com/pioneerspacesim/pioneer/blob/master/src/ship/PlayerShipController.cpp |
| `src/ship/PlayerShipController.h` | Режимы, follow-дистанции, поля контроллера | https://github.com/pioneerspacesim/pioneer/blob/master/src/ship/PlayerShipController.h |
| `src/ship/ShipController.h` | `FlightControlState`, базовый контроллер | https://github.com/pioneerspacesim/pioneer/blob/master/src/ship/ShipController.h |
| `src/ship/PrecalcPath.cpp` | Аналитика разгон/торможение с массой и cap ускорения | https://github.com/pioneerspacesim/pioneer/blob/master/src/ship/PrecalcPath.cpp |
| `src/ship/CameraController.cpp` | Камера (вне физики) | https://github.com/pioneerspacesim/pioneer/blob/master/src/ship/CameraController.cpp |
| `src/ship/ShipViewController.cpp` | Вид корабля/камера (вне физики) | https://github.com/pioneerspacesim/pioneer/blob/master/src/ship/ShipViewController.cpp |
| `src/Ship.cpp` | Корабль: тик, состояния, посадка, атмосфера, топливо, гиперпрыжок | https://github.com/pioneerspacesim/pioneer/blob/master/src/Ship.cpp |
| `src/Ship.h` | `FlightState`, `HyperjumpStatus`, интерфейс | https://github.com/pioneerspacesim/pioneer/blob/master/src/Ship.h |
| `src/Ship-AI.cpp` | `AITimeStep`, `AIDock/FlyTo/Orbit`, топливный резерв | https://github.com/pioneerspacesim/pioneer/blob/master/src/Ship-AI.cpp |
| `src/ShipAICmd.cpp` | `FlyTo`, `Dock`, `FlyAround`, `CheckSuicide`, `calc_ivel` | https://github.com/pioneerspacesim/pioneer/blob/master/src/ShipAICmd.cpp |
| `src/ShipAICmd.h` | Классы AI-команд | https://github.com/pioneerspacesim/pioneer/blob/master/src/ShipAICmd.h |
| `src/ShipType.cpp` | Загрузка JSON-профилей, `angThrust × 0.5`, `ve`/расход | https://github.com/pioneerspacesim/pioneer/blob/master/src/ShipType.cpp |
| `src/DynamicBody.cpp` | Интегратор, внешние силы, инерция, урон коллизий | https://github.com/pioneerspacesim/pioneer/blob/master/src/DynamicBody.cpp |
| `src/Body.cpp` | `SwitchToFrame`, относительные позиции/скорости | https://github.com/pioneerspacesim/pioneer/blob/master/src/Body.cpp |
| `src/Frame.cpp` | Фреймы, ротирующие фреймы, орбитальные рельсы | https://github.com/pioneerspacesim/pioneer/blob/master/src/Frame.cpp |
| `src/Game.cpp` | `TimeStep`, множители времени, авто-лимит, `TimeAccelAdjust` | https://github.com/pioneerspacesim/pioneer/blob/master/src/Game.cpp |
| `src/Pi.cpp` | Физический цикл с аккумулятором и интерполяцией | https://github.com/pioneerspacesim/pioneer/blob/master/src/Pi.cpp |
| `src/gameconsts.h` | `PHYSICS_HZ = 60`, `MAX_LANDING_SPEED = 30`, `LIGHT_SPEED` | https://github.com/pioneerspacesim/pioneer/blob/master/src/gameconsts.h |
| `src/Space.cpp` | Коллизии: восстановление 0.35, скольжение 0.700 | https://github.com/pioneerspacesim/pioneer/blob/master/src/Space.cpp |
| `src/HyperspaceCloud.cpp` | Облако гиперпрыжка (2 суток, отложенный спавн) | https://github.com/pioneerspacesim/pioneer/blob/master/src/HyperspaceCloud.cpp |
| `src/Player.cpp` | Взлёт `DoFixspeedTakeoff`, звук перегрузки, реакции игрока | https://github.com/pioneerspacesim/pioneer/blob/master/src/Player.cpp |
| `src/TransferPlanner.cpp` | Планировщик Δv prograde/normal/radial | https://github.com/pioneerspacesim/pioneer/blob/master/src/TransferPlanner.cpp |
| `data/libs/Ship.lua` | `IsHyperjumpAllowed`, `HyperjumpTo`, безопасные дистанции | https://github.com/pioneerspacesim/pioneer/blob/master/data/libs/Ship.lua |
| `data/modules/Equipment/Types.lua` | `CheckJump`, `GetRange`, `GetDuration`, прогрев прыжка | https://github.com/pioneerspacesim/pioneer/blob/master/data/modules/Equipment/Types.lua |
| `data/ships/kanara.json` | Пример JSON-профиля корабля | https://github.com/pioneerspacesim/pioneer/blob/master/data/ships/kanara.json |
| `data/ships/sinonatrix.json` | Пример JSON-профиля корабля | https://github.com/pioneerspacesim/pioneer/blob/master/data/ships/sinonatrix.json |

*Документ подготовлен по снимку `f47103a` (2026-11-30); номера строк могут сдвигаться при
обновлении `refs/pioneer`.*
