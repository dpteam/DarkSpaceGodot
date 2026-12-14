# Dark Space — динамика полёта: 6DOF твёрдое тело, Flight Assist, масса/ENG/буст

**Дата:** 2026-12-14
**Статус:** design-only. Создан только этот файл; исходники, тесты, шейдеры и конфиги не изменялись,
`dotnet build/test` не запускались.
**Область аудита:** `src/Core/Systems/Physics/{ShipPhysicsProfile,GForce,ShipAxes,Quaternion,Astro}.cs`,
`src/Core/Simulation/{WorldSimulation,SimulationSnapshot,SimulationReplay,FlightMode,MoveCommand,RotateCommand,SnapshotDigest,CommandType}.cs`,
`src/Core/Network/CommandCodec.cs`, `src/Core/Systems/Orbital/{SystemScale,StarSystemModel}.cs`,
`src/Gameplay/Ship/{SystemFlightView,ShipHud}.cs`, тесты `FlightModelTests`, `ScalePhysicsTests`,
`SimulationReplayTests`, `PhysicsLawsTests`, `PhysicsAuditTests`.
**Документы-основания:** `AGENT.md` §4.1 (physics-first), `MEMORY.md`, `docs/scale-physics-plan.md`,
`docs/simulation-replay.md`, `docs/ref-pioneer-flight.md`, `docs/cosmos-study-physics.md`, `docs/landing-plan.md`.
**Ориентир владельца:** Elite Dangerous-подобная модель: ньютоновское 6DOF-твёрдое тело (F = ma, τ = Iα)
поверх которого включён контур стабилизации Flight Assist (FA); FA ON — «куда нос — туда и движение»,
FA OFF — чистая инерция с угловым моментом; у плоского клиновидного корпуса yaw-инерция больше pitch;
ENG-пипсы 0..4 линейно интерполируют таблицу корпуса; кривая массы тяговых модулей; шасси/грузовой отсек
снижают тягу и лимит буста; сверхсвет — искривление пространства без СТО-эффектов; жёсткий предел скорости
даже без FA, буст временно превышает предел и затухает; тяга не реактивная (но у нас уже есть топливо/Δv).

> Elite Dangerous — коммерческая игра. Из описания владельца и общих знаний берутся только **идеи,
> формулы и порядки величин**; код, таблицы и данные игры не копируются. Pioneer (GPL-3.0) —
> только пересказанные идеи из `docs/ref-pioneer-flight.md` (см. §9).

---

## 0. Краткое резюме (TL;DR)

1. **Сейчас 6DOF-ядра с инерцией вращения нет.** `EliteAligned` (режим по умолчанию) — кинематическая
   аркадная модель: скалярная скорость вдоль носа, `_velocity = nose·_speed` каждый тик, боковая/вертикальная
   тяга игнорируется, разворот мгновенно поворачивает вектор скорости, масса не влияет ни на разгон, ни на
   `MaxSpeed`. `Newtonian` — единственная модель с реальным вектором скорости и `F = F/m`, но: гравитация
   только звезды, нет локального фрейма/суперкруиза, нет жёсткого предела скорости, а вращение всё равно
   использует те же «стабилизаторы» (`AngularAssistDamping = 3` по умолчанию) без тензора инерции.
2. **Вращение — не угловой момент, а либо экспоненциальный привод угловой скорости, либо постоянное угловое
   ускорение с клампингом.** Тензора инерции, моментов `r × F`, гироскопического члена `ω × (Iω)` и
   зависимости от массы нет; `PitchAuthority/YawAuthority/RollAuthority` (1.0/0.35/0.9) — просто
   множители команды. `Quaternion` интегрируется корректно (мировой ω, first-order + normalize).
3. **Что уже есть «похожего на FA»:** сам `EliteAligned` (жёсткая привязка скорости к носу + тормозной
   governor `SpeedLimitAt`), угловые стабилизаторы `AngularAssistDamping/TurnResponsiveness`, опциональный
   линейный `FlightAssistDrag` (по умолчанию 0). Переключателя FA, боковой компенсации, авто-торможения при
   нулевом вводе, буста, ENG-пипсов, кривой массы и штрафов шасси/отсека нет.
4. **Целевое ядро V2:** состояние `(x, v, q, ω_body)` + `m(t)` и диагональный тензор инерции из геометрии
   корпуса (box/wedge), полунеявный Эйлер с фиксированным `dt = 1/60`, кватернион через экспоненту
   `q ⊗ exp(ω_body dt/2)`, уравнение Эйлера `I·ω̇ = τ − ω × (Iω)`. Всё — `double`-арифметика без
   `System.Random`/`Math.Exp` в горячем контуре.
5. **Ключевая находка о «самолётном» FA ON:** при наших числах (`Thrust 50`, масса 100 → `a = 0.5 SU/с²`,
   `MaxSpeed 4`, `MaxAngularRate 1.8`) полный разворот на 4 SU/с требует центростремительного ускорения
   `v·ω = 7.2 SU/с²` — в **14.4 раза больше** тяги маневровых двигателей. Физичный FA с ограниченной тягой
   не может «приклеивать» скорость к носу на полном ходу: на 4 SU/с радиус разворота ≈ 32 SU. Это честное
   следствие размеров, а не баг; варианты — принять как «масса/импульс решают» (в духе владельца), либо
   тюнить таблицы/лимиты (см. §3.2, §8.5). Вблизи станции governor держит скорость ≤ 0.1 SU/с, где радиус
   разворота 0.01–0.02 SU — стыковке не мешает.
6. **Совместимость golden:** `darkspace-snapshot-v4`, hash
   `e8b1b987e593fae67129462f08bdd52e46760ae307a3605bd2e11ed46c7844a8` (seed `0x51A7`, 660 тиков) —
   **не трогать**. V2 вводится флагом `FlightModelKind.RigidBodyV2` (по умолчанию `Legacy`), новые поля
   снимка и `darkspace-snapshot-v5` — только при осознанном переключении default и ручном ревью golden.
7. **Кривая массы и Δv совместимы.** Берём `eff(m) = m/optMass` при `m < optMass` и
   `eff(m) = 1 − ((m − opt)/(max − opt))²` при `opt < m ≤ maxMass`; `F = F_opt·eff·u`, `ṁ = F/v_e`.
   При `m ≤ optMass` ускорение постоянно `F_opt/optMass = 0.5 SU/с²`, расход экспоненциальный
   `ṁ = −m/120 с⁻¹`, а `Δv = v_e·ln(m0/mf) = 41.5888 SU/с` сохраняется точно; время выгорания до сухой
   массы 83.18 с (не 60 с), поэтому в V2-сценарии golden топливо после 10 с на 0.6 газа будет ≈ 45.123.
   Выше `optMass` падают и ускорение, и потолок скорости; на `maxMass` тяга = 0.
8. **Роадмап:** Phase 1 — 6DOF-ядро + FA ON/OFF за флагом (без изменения default/golden); Phase 2 —
   кривая массы, ENG-пипсы, буст; Phase 3 — штрафы шасси/отсека, HUD, тюнинг, интеграция с посадкой;
   затем осознанный переход default → V2, digest v5, ручной golden.

---

## 1. Аудит текущего состояния

### 1.1. Единицы, профиль и производные величины

Ядро живёт в условных единицах: длина — SU, время — с, масса — условные единицы, сила —
масса·SU/с², углы — радианы. `GForce.StandardGravity = 1.0 SU/с²` — игровая опорная «1 g»
(не путать с `Astro.StandardGravity = 9.80665` — физической константой для связи Isp и v_e).
Всё в `double`.

`ShipPhysicsProfile.Default` (`src/Core/Systems/Physics/ShipPhysicsProfile.cs:59-74`):

| Поле | Значение | Что означает |
|---|---:|---|
| `DryMass` | 50.0 | сухая масса (без топлива); сюда же сейчас входят броня/груз (их отдельных полей нет) |
| `FuelMass` | 50.0 | стартовая масса топлива; `TotalMass = 100.0` |
| `Thrust` | 50.0 | максимальная тяга (сила) |
| `ExhaustVelocity` | 60.0 | эффективная скорость истечения v_e |
| `AngularAcceleration` | 5.0 | α для «чистого Ньютона» (`AngularAssistDamping = 0`), рад/с² |
| `MaxAngularRate` | 1.8 | глобальный предел \|ω\|, рад/с |
| `AngularDamping` | 3.0 | флаг стабилизаторов: по умолчанию `AngularAssistDamping` берётся отсюда (> 0) |
| `LateralThrustFactor` | 1.0 | доля боковой/вертикальной тяги (учитывается только в `Newtonian`) |
| `ReverseThrustFactor` | 1.0 | доля обратной тяги (только `Newtonian`) |
| `MaxSpeed` | 4.0 | жёсткий потолок скорости в `EliteAligned` и потолок суперкруиза-конверта |
| `SpeedAcceleration` | 0.5 | ускорение разгона/торможения в `EliteAligned`; **не** `F/m` в общем случае |
| `TurnResponsiveness` | 14.0 | 1/с; скорость экспоненциального выхода ω на цель в режиме стабилизаторов |
| `PitchAuthority` / `YawAuthority` / `RollAuthority` | 1.0 / 0.35 / 0.9 | доли `MaxAngularRate` и команды по осям |

Производные: `m₀ = 100`, `m_f = 50`; `ṁ = F/v_e = 50/60 = 0.8333 массы/с`; номинальное горение
`50 / 0.8333 = 60.0 с`; `Δv = 60·ln(100/50) = 60·ln2 = 41.58883083359672 SU/с` (`Δv/MaxSpeed ≈ 10.4`);
`F/m₀ = 0.5 SU/с²` (совпадает с `SpeedAcceleration`), при пустом баке `F/m_f = 1.0`; перегрузка на полной
тяге 0.5 g, максимальный разворот на 4 SU/с даёт `ω·v/g₀ = 1.8·4 = 7.2 g` (порог Warning 6 g).

### 1.2. Вращение: что именно интегрируется

`WorldSimulation.IntegrateRotation` (`WorldSimulation.cs:486-525`) вызывается каждый тик, в обоих режимах
и даже в суперкруизе:

1. Команда `RotateCommand(pitch, yaw, roll)` сохраняется в `_rotationCommand = (pitch, yaw, roll)`.
2. Локальный вектор команды:
   `local = Right·(−pitch·PitchAuthority) + Up·(yaw·YawAuthority) + Forward·(−roll·RollAuthority)`
   (оси `ShipAxes`: Right=+X, Up=+Z, Forward=−Y; знаки дают «+pitch — нос вверх», «+yaw — вправо»,
   «+roll — крен вправо» — это закреплено тестами `PositivePitch_RaisesNose`, `PositiveYaw_TurnsRight`,
   `PositiveRoll_BanksRight`). Если `|local| > 1` — нормализуется (оси конкурируют за одну «ручку»).
3. Далее два пути:
   - `AngularAssistDamping <= 0` («чистый Ньютон»): `ω += R·local · AngularAcceleration · dt`
     (мировое угловое ускорение `α = 5·|local|`, без момента инерции и без массы);
   - `AngularAssistDamping > 0` (по умолчанию): целевая скорость `ω_target = R·(local · MaxAngularRate)`;
     `ω += (ω_target − ω)·(1 − exp(−TurnResponsiveness·dt))` — экспоненциальный привод, то есть
     **мгновенная кинематическая стабилизация с запаздыванием**, а не разгон моментом.
4. `|ω|` клампится к `MaxAngularRate = 1.8` (общий модуль, не по осям).
5. `_orientation = _orientation.Integrate(_angularVelocity, dt)`: `q' = normalize(q + 0.5·(0,ω_world)⊗q·dt)`
   (`Quaternion.cs:104-113`). Угловая скорость хранится в **мировых** координатах.

Ответы на вопросы задачи:

- **Является ли ориентация интегрируемым вращательным состоянием с угловой скоростью/инерцией?**
  Состояние `(q, ω)` интегрируется, но **инерции нет**: нет `τ = Iα`, нет `I`, нет гироскопического члена,
  нет зависимости `α` от массы/распределения массы. В режиме стабилизаторов `ω` вообще не накапливает
  момент — она экспоненциально следует за командой.
- **Вращение прямое (без углового момента)?** В `EliteAligned` (и в `Newtonian` по умолчанию, т.к.
  `AngularAssistDamping = 3`) — да, прямое с демпфированием. Только если вручную выставить
  `AngularAssistDamping = 0`, `ω` сохраняется в вакууме (тест `AngularMomentum_IsConserved_WithoutStabilizers`),
  но это сохранение **мирового вектора ω**, а не `L = Iω`, и всё равно с жёстким клампом 1.8 рад/с.
- **Доступные оси:** все три (pitch/yaw/roll) с множителями 1.0/0.35/0.9; yaw слабый, как в Elite.
- **Влияние массы:** отсутствует; `AngularAcceleration`, `MaxAngularRate`, `TurnResponsiveness` — константы
  профиля.

### 1.3. Поступательное движение

| Аспект | `FlightMode.EliteAligned` (default) | `FlightMode.Newtonian` |
|---|---|---|
| Состояние | `_speed` (скаляр) + `_velocity = nose·_speed`; `_position` в мире, но при активном локальном фрейме — `BodyPosition(i, t+dt) + _frameOffset` | `_velocity` (вектор, мир); `_position` в мире; фрейма нет |
| Тяга | только `MoveCommand.X` (throttle), `Strafe/Lift` игнорируются (тест `Elite_LateralThrust_IsIgnored`) | все три оси `Forward/Strafe/Lift`, `Strafe/Lift × LateralThrustFactor`, `Forward<0 × ReverseThrustFactor`; если `|u|>1` — нормализуется |
| Ускорение | `a = SpeedAcceleration·throttle·availability = 0.5·throttle·availability`, **не зависит от массы** | `a = Thrust/(Dry+Fuel)·availability` по направлению `R·u` (0.5 → 1.0 по мере выгорания) |
| Топливо | `requestedBurn = MassFlowRate(|throttle|·Thrust)·dt = 0.8333·|throttle|·dt`; `availability = burned/requested`, при нехватке топлива ускорение пропорционально снижается | `mdot = |u|·MassFlowRate(Thrust)·dt`; аналогичный `availability`; при `Fuel=0` тяга 0 |
| Скорость | `_speed += throttle·a·dt`, clamp `[0, MaxSpeed=4]`; отрицательный throttle только тормозит до 0 (реверса нет); **без throttle скорость сохраняется** | `v += (a_thrust + g_softened(звезда))·dt`, затем `v *= max(0, 1 − FlightAssistDrag·dt)`; `_speed = |v|`; **жёсткого предела скорости нет** (потолок — Δv/топливо) |
| Гравитация | нет; в локальном фрейме планеты корабль «едет» вместе с планетой | только сглаженная гравитация звезды `Astro.SoftenedGravityAcceleration(μ, x, 0.05)`; гравитации планет нет; в свободном падении `GForce = 0` |
| Локальный фрейм | да: внутри `LocalFrameRadius(i) = max(2.5·R_орб, 8·R)` (`SystemScale.cs:143-147`), вход/выход в `UpdateLocalFrame` (`:581-604`) | нет |
| Governor подлёта | `SpeedLimitAt(x, t, MaxSpeed)` (звезда, планеты, станция), при `_speed > limit`: `_speed = max(limit, _speed − SpeedAcceleration·dt)`; отключается `ApproachAssistEnabled=false` | не применяется (тест `Elite_ApproachGovernor_DoesNotApplyInNewtonian`) |
| Разворот | нос поворачивается — `_velocity = nose·_speed` мгновенно следует за носом, без затрат импульса | нос поворачивается независимо; `v` сохраняется (дрейф) |
| Масса | `ShipMass = DryMass + Fuel` только для HUD/Δv; на разгон/потолок не влияет | влияет на `a = F/m`; на `RemainingDeltaV`; на «потолок» не влияет (его нет) |
| `GForce` | `Local(q, v, nose·(Δspeed/dt), ω)` — тангенциальное + `ω×v` один раз | `Local(q, v, a_thrust, 0)` — только собственное ускорение тяги, без центробежного члена |

Итог: **в `EliteAligned` масса не влияет ни на ускорение, ни на `MaxSpeed`**; `SpeedAcceleration = 0.5`
численно совпадает с `Thrust/TotalMass = 0.5` только при полном баке и является отдельной константой
(её можно менять независимо, и при выгорании топлива она не растёт, в отличие от `Newtonian`).

### 1.4. Где уже есть «похожее на Flight Assist»

- `EliteAligned` целиком — это **жёсткий FA без выключателя**: скорость принудительно приклеена к носу
  (`_velocity = nose·_speed`), боковой скорости не существует, угловая скорость экспоненциально следует
  за стиком (стабилизатор). Но это не «контур, распределяющий тягу»: тяга не тратится на совмещение
  векторов, направление скорости меняется даром (нарушение 2-го закона на каждом развороте).
- `AngularAssistDamping > 0` + `TurnResponsiveness` — контур угловой стабилизации, но работающий напрямую
  по `ω`, а не через моменты/инерцию; при отпущенном стике `ω → 0` за ~0.3 с.
- `FlightAssistDrag` — простой экспоненциальный линейный «drag» в `Newtonian`, по умолчанию 0; в
  `EliteAligned` не используется. Для FA-торможения/компенсации сноса он не годится (не учитывает ось,
  массу, бюджет тяги и ограничение расхода топлива).
- `ApproachAssistEnabled` — единственное «авто-торможение»: ограничитель скорости у тел в `EliteAligned`
  (снижает `_speed` с темпом `SpeedAcceleration`, а не тягой).
- Авто-торможения при нулевом вводе нет: отпустил throttle — скорость сохраняется
  (`Elite_NoThrust_SpeedStaysConstant`). Реверса/боковой тяги в `EliteAligned` нет.
- Буста, ENG-пипсов, кривой массы, штрафов шасси/грузового отсека, переключателя FA — нет.

### 1.5. Суперкруиз и гиперпрыжок

- Константы `WorldSimulation`: `SupercruiseMaxSpeed = 200`, `SupercruiseAcceleration = 40`,
  `SupercruiseFuelRate = 0.05 массы/с` (на полном газе), `JumpFuelFraction = 0.25`.
- Состояние `SupercruiseActive` + `_supercruiseSpeed`; команда `SetSupercruiseCommand(PlayerId, Sequence, Engage)`,
  `CommandType.SetSupercruise`, кодек `{"engage": bool}`. Включение только при: `!Destroyed`, не в доке/на
  планете, `Fuel > 0`, не активен, `FlightMode == EliteAligned`, вне тормозного конверта (16 SU:
  `SpeedLimitAt(x, t, MaxSpeed) >= MaxSpeed`); выключение всегда разрешено.
- Интегрирование (`IntegrateTranslationSupercruise`, `:617-655`): throttle из `MoveCommand.X`,
  `_supercruiseSpeed = clamp(_supercruiseSpeed + throttle·40·dt·availability, 0, 200)`, расход
  `0.05·|throttle|·dt`; скорость вдоль носа `_velocity = nose·_supercruiseSpeed`; позиция интегрируется в
  мировом фрейме; вращение продолжает работать по общим правилам. Автосброс: если на следующем шаге
  `SpeedLimitAt(next, t+dt, MaxSpeed) < MaxSpeed` (вход в 16-SU конверт любого тела) или `Fuel == 0`:
  `SupercruiseActive=false`, `_speed = min(scSpeed, MaxSpeed)`, один обычный шаг. Ручное выключение:
  `_speed = min(_speed, MaxSpeed)`, `_velocity = nose·_speed` (мгновенное переориентирование вектора).
- Переход в `Newtonian` тоже сбрасывает суперкруиз с `_velocity = nose·min(_speed, MaxSpeed)` и
  `ResetLocalFrame()`.
- `JumpCommand`: прыжок через ЧД, стоимость `0.25·MaxFuel`, исход детерминированно считается
  `BlackHoleTravel.ComputeJump(seed, ship, targetGalaxy)`; успех → `SetCurrentSystem` (новая система,
  скорость ноль, ориентация на станцию/звезду, `Supercruise=false`), смерть → `Destroyed = true`,
  `ResetKinematics()`. FA/пипсы/масса в суперкруизе и прыжке сейчас не участвуют.
- В тестах `ScalePhysicsTests` зафиксированы: 0→200 за 5 с и путь 500 SU; расход пропорционален газу;
  запреты включения; автосброс у 16 SU и при нуле топлива; digests v4. Их логику при V2 нужно сохранить
  (см. §7, §8).

### 1.6. Представление: ввод, мышь, камера, HUD

`SystemFlightView` (`src/Gameplay/Ship/SystemFlightView.cs`):

- **Тик:** `FixedDelta = 1/60`; `_accumulator += delta`, `while (_accumulator >= FixedDelta) _server.Step(FixedDelta)` —
  симуляция всегда шагает фиксированным `dt`; ввод опрашивается раз в кадр в `HandleCommands(delta)`.
- **Клавиатура (`ReadRotation`, `:840-880`):** `W/S` или `Up/Down` — pitch ±1; `A/D` или `Left/Right` —
  roll ±1; `Q/E` — yaw ±1. Мышь в `_UnhandledInput`: `_mouseRotation = (clamp(X − relY·0.035, ±1),
  clamp(Y + relX·0.035, ±1), 0)`; каждый кадр `_mouseRotation *= exp(−10·delta)` и обнуляется при `< 0.002`.
  То есть мышь — короткий импульс угловой скорости, затухающий **по кадровому времени** (в представлении,
  не в ядре). Итоговая команда `RotateCommand(clamp(pitch + mouse.X), clamp(yaw + mouse.Y), clamp(roll))`.
- **Тяга (`ReadThrust`, `:882-905`):** цель `+1` при `Shift` или `Space`, `−1` при `Ctrl`; уровень
  `_thrustLevel` экспоненциально идёт к цели с `ThrustResponse = 9` (1/с) по кадровому `delta`; при
  `< 0.002` обнуляется. Отправляется `MoveCommand(thrustLevel, 0, 0)` — **боковая/вертикальная тяга из
  UI недоступна**, хотя `MoveCommand` и `Newtonian` её поддерживают. Команды уходят только при изменении
  значений.
- **Клавиши:** `X` — суперкруиз, `T` — цель, `F` — `DockCommand` (планета), `G` — `DockStationCommand`,
  `M` — рынок (в доке), `Tab` — карта, `C` — борт. ПК, `H/F1` — путеводитель, `Esc` — выход. Свободных
  клавиш для FA/буста/пипсов/шасси/стрейфа пока нет (см. §3.4).
- **Камера (`UpdateCamera`, `:977-1014`):** жёстко следует за ориентацией из снимка — `forward = ToGodot(q·Forward)`,
  `up = ToGodot(q·Up)`, `Basis = CameraBasis(forward, up)`, без сглаживания ориентации; глаз = `up·0.002 +`
  микродрожь `sin/cos` от `|ω|` и доли скорости. Сглажены только `Fov` (экспонента `exp(−6·delta)`,
  `BaseFov 78` + `14·(speed/MaxSpeed)²`, в суперкруизе без kick) и пыль. `MouseSensitivity = 0.035`,
  захват мыши в `_Ready`.
- **HUD (`UpdateHud`, `:1071-1166`, `ShipHud.cs`):** `_hud.MaxSpeed = ShipPhysicsProfile.Default.MaxSpeed`,
  `SpeedLimit` — из `SpeedLimitAt` в `EliteAligned` вне суперкруиза; маркер вектора скорости:
  `vLocal = ShipAxes.WorldToLocal(q, Velocity)` и `VelocityMarker = (strafe/|v|, lift/|v|)` при
  `|v| > 0.05`; рисуется на `ShipHud` в 78 px от прицела (в `EliteAligned` совпадает с прицелом, в
  `Newtonian` показывает снос). Шкала скорости 0…4 (в суперкруизе 0…200), топливо/Δv из снимка.
- **Сброс ввода:** `ReleaseFlightControls()` при открытии модалок шлёт нулевые `Move/Rotate`, сбрасывает
  `_lastThrust/_lastRotation/_thrustLevel/_mouseRotation` — важно сохранить при добавлении новых команд.

### 1.7. Golden, replay, digest и детерминизм

- `SimulationReplay.Run(worldSeed, tickSeconds, tickCount, commands, flightMode = EliteAligned, profile = null)`:
  создаёт `WorldSimulation`, применяет команды по тикам (порядок внутри тика значим, `Sequence` не
  сортирует), возвращает `ReplayResult(Snapshot, SnapshotHash)`. Команды проходят `CommandCodec` round-trip
  в тестах.
- `SnapshotDigest.FormatVersion = "darkspace-snapshot-v4"`; JSON канонизируется (ordinal-сортировка ключей,
  порядок массивов сохраняется), `double` округляются до 6 знаков `MidpointRounding.AwayFromZero`,
  `-0.0 → 0.0`, NaN/Inf отклоняются, SHA-256 от `"darkspace-snapshot-v4\n" + json`. Округление скрывает
  расхождения libm в младших битах `double` между Windows/Linux (история v1 → v4 в `docs/simulation-replay.md`).
- Снимок включает: `WorldSeed, Tick, SimTime, Position, Velocity, Speed, Orientation, AngularVelocity,
  GForce, Thrust, Rotation, TargetBodyIndex, DockedBodyIndex, DockedStation, StationName, TradeCargo,
  Market, Credits, Fuel, ShipMass, RemainingDeltaV, GalaxyIndex, SystemIndex, SystemName, Economy, Faction,
  Destroyed, Cargo, ChatLog, Computer, Supercruise`. **Любое новое свойство снимка меняет JSON и hash даже
  для старого сценария.**
- Golden: `SimulationReplayTests.EliteGolden = "e8b1b987e593fae67129462f08bdd52e46760ae307a3605bd2e11ed46c7844a8"`,
  сценарий: seed `0x51A7`, `EliteAligned`, 660 тиков по 1/60 с, тик 0 `Move(0.6)`, тик 60
  `Rotate(0.4, 0, 0.25)`, тик 180 `Rotate(0)`, тик 300 `Move(−0.6)`, тик 600 `Move(0)`. Финал: `Speed = 0`,
  `Fuel = 45.0` (фактически 45.000000000000284), `Supercruise = false`, позиция смещена ≈ 4.7 SU от спавна.
  Hash не обновляется автоматически — только ручное ревью.
- Golden v4 уже пересчитывался под вариант C (`docs/simulation-replay.md:75-85`): профиль 50/50/50/60,
  `SpeedAcceleration 0.5`, локальный фрейм, суперкруиз, поле `Supercruise`.
- **Арифметика:** везде `double`, не fixed-point. В ядре уже используются `Math.Sqrt`, `Math.Exp`
  (`TurnResponsiveness`, drag), `Math.Sin/Cos` (орбиты), `Math.Log` (Δv). Правило V2 — не добавлять новых
  источников платформенной нестабильности (см. §8.1).

---

## 2. Целевое ядро: 6DOF-твёрдое тело (FlightModelV2)

### 2.1. Состояние и оси

Namespace `DarkSpace.Core.Systems.Physics` (чистый C#, без Godot-типов; `Vector3D`/`Quaternion` — наши
`DarkSpace.Core.Data.Vector3D` и `DarkSpace.Core.Systems.Physics.Quaternion`).

```
RigidBodyState (внутри WorldSimulation, V2):
  Vector3D Position          // мировые координаты системы (как сейчас)
  Vector3D Velocity          // скорость относительно текущего фрейма (в локальном фрейме — относительно планеты)
  Quaternion Orientation     // q: локальные оси корабля → мировые (как сейчас)
  Vector3D AngularVelocityBody // ω в локальных осях (Right, Up, Forward), рад/с
  double Fuel                // масса топлива (уже есть)
  // + производные/сервисные поля V2:
  double CruiseSpeedTarget   // s_des для FA ON (скаляр вдоль носа), SU/с
  int EngPips                // 0..4
  bool FlightAssistEnabled
  bool BoostActive; double BoostTimeRemaining; double BoostCooldownRemaining
  bool LandingGearDeployed; bool CargoHatchOpen
  double CargoMass; double ArmorMass // из лоадаута (см. §5)
```

- Локальные оси — существующие `ShipAxes`: `Right = +X`, `Up = +Z`, `Forward = −Y` (правая тройка).
  Все векторы в теле (силы, моменты, ω) удобно хранить в компонентах `(Right, Up, Forward)`; в мир они
  переводятся `q.Rotate(local)` (для ω мира — `q.Rotate(ω_body)`).
- В `SimulationSnapshot` поле `AngularVelocity` остаётся **мировым** (`q.Rotate(ω_body)`), чтобы не ломать
  `GForce.Local`, HUD и существующую семантику. `Speed = |Velocity|` (в локальном фрейме — относительная).
- В локальном фрейме планеты `Position = BodyPosition(frameBody, SimTime+dt) + _frameOffset`, как сейчас;
  `Velocity` — производная `_frameOffset` (относительная). При входе/выходе из фрейма в V2 скорость
  пересчитывается на скорость фрейма (`v_rel = v_world − v_frame`) — в отличие от текущего `EliteAligned`,
  где скорость и так была относительной; это даёт непрерывность мировой скорости (идея Pioneer №11).

### 2.2. Массовые свойства и тензор инерции

**Масса:** `m = HullDryMass + ArmorMass + CargoMass + ModuleMass + Fuel`. В LEGACY-профиле
`DryMass = 50` играет роль `HullDryMass` (50), `ArmorMass = CargoMass = ModuleMass = 0`, `Fuel` динамический.
Броня и груз — новые поля лоадаута V2 (в snapshot/сохранении — при v5), они **не** меняют `DryMass`,
чтобы `with { DryMass = ... }` в существующих тестах работал как раньше.

**Геометрия корпуса (`HullGeometry(Length, Width, Height, Shape)`):** `Length L` вдоль Forward, `Width W`
вдоль Right, `Height H` вдоль Up. Центр масс для MVP — в геометрическом центре/центроиде корпуса; груз и
топливо считаются распределёнными в объёме пропорционально массе (тензор `I(m) = m·k`, где `k` — удельные
коэффициенты инерции корпуса, размерность длины²). Если позже понадобится смещение ЦМ `r_c` (тяжёлый груз
в корме), используется теорема Гюйгенса–Штейнера: `I_cm' = I_cm + m·((r_c·r_c)·E − r_c r_cᵀ)`; на первом
этапе `r_c = 0`, тензор диагональный в осях корабля.

**Box (прямоугольный параллелепипед), плотность однородная:**

```
I_pitch (вокруг Right)   = m/12 · (L² + H²)     // k_pitch = (L² + H²)/12
I_roll  (вокруг Forward) = m/12 · (W² + H²)     // k_roll  = (W² + H²)/12
I_yaw   (вокруг Up)      = m/12 · (L² + W²)     // k_yaw   = (L² + W²)/12
```

**Wedge (плоский клиновидный корпус):** треугольная в плане призма (широкий задний торец шириной `W`,
нос-вершина на расстоянии `L`, толщина `H`), однородная. Центроид на `L/3` от заднего торца; дисперсии
координат относительно центроида: `Var(y) = L²/18`, `Var(x) = W²/24`, `Var(z) = H²/12`. Отсюда:

```
k_pitch = L²/18 + H²/12      (ось Right: продольная + вертикальная разнесённость)
k_roll  = W²/24 + H²/12      (ось Forward: размах + толщина)
k_yaw   = L²/18 + W²/24      (ось Up: продольная + размах)
```

Почему для плоского клина `I_yaw > I_pitch`, а вращение по pitch быстрое:

- `H` мала → вклад толщины `H²/12` в pitch/roll мал, масса лежит почти в плоскости корпуса;
- клин с плавным сужением убирает массу от концов (дисперсия `L²/18` против `L²/12` у коробки) — pitch-инерция
  падает ещё на 33 % (по продольной части);
- yaw-ось добавляет к продольной дисперсии разброс по размаху `W²/24`; `k_yaw − k_pitch = W²/24 > 0` всегда;
- roll-ось не содержит `L²` вовсе — самая «лёгкая» ось у узкого длинного корпуса (если корпус шире, чем
  длиннее, roll может стать тяжелее pitch — это свойство геометрии, а не константа).

**Числовой пример для дефолтного корпуса V2:** `L = 8.0`, `W = 5.0`, `H = 1.5` (условные единицы длины
корпуса; на полёт не влияют, только на соотношение инерций), `m = 100`:

| Модель | k_pitch | k_roll | k_yaw | I_pitch | I_roll | I_yaw | I_yaw/I_pitch |
|---|---:|---:|---:|---:|---:|---:|---:|
| Box | 5.5208 | 2.2708 | 7.4167 | 552.08 | 227.08 | 741.67 | 1.343 |
| Wedge (по умолчанию) | 3.7431 | 1.2292 | 4.5972 | 374.31 | 122.92 | 459.72 | 1.228 |

Единицы `I`: масса·ед². При `m = 100` и табличных `α` из §4 (`pitch 5.0`, `roll 4.5`, `yaw 1.75` рад/с²)
максимальные моменты на 4 ENG-пипсах: `τ_pitch = I_pitch(opt)·5.0 = 1871.5`, `τ_roll = 553.1`,
`τ_yaw = 804.5`. При выгорании топлива `m → 50`, `I` падает вдвое, но и `eff` падает вдвое (см. §5),
поэтому `α = τ/I` остаётся табличным — «лёгкий» корабль не становится вертлявым.

### 2.3. Силы, моменты, уравнения движения и интегратор

**Локальная тяга.** Вход `MoveCommand(Forward, Strafe, Lift) = u ∈ [−1,1]³` (в `ApplyMove` уже
нормализуется при `|u| > 1`; в V2 можно клампить покомпонентно, без нормализации — см. ниже).

```
F_local = Forward · (u_f · (u_f ≥ 0 ? F_main : F_main·ReverseFactor))
        + Right   · (u_s · F_lateral)
        + Up      · (u_l · F_vertical)
F_main = F_opt · eff(m) · PipThrustFactor(p) · DeployThrustFactor · u_f
```

где `F_opt = optMass · SpeedAcceleration = 100 · 0.5 = 50 = profile.Thrust`, `eff(m)` — кривая массы (§5),
`ReverseFactor = profile.ReverseThrustFactor` (1.0), `LateralFactor = profile.LateralThrustFactor` (1.0),
`VerticalFactor = LateralFactor` (или отдельное поле при желании), `DeployThrustFactor` — штраф шасси/отсека
(§6). В V2 каждый маневровый двигатель имеет **свой** бюджет силы; нормализация общего вектора `u` не
нужна (можно жать вперёд и вбок одновременно с полной тягой каждого контура). В `Newtonian`-LEGACY
нормализация остаётся как есть.

**Моменты.** Команда `RotateCommand(Pitch, Yaw, Roll) = r`:

```
localTorqueUnit = Right·(−r.Pitch) + Up·(r.Yaw) + Forward·(−r.Roll)   // знаки как в §1.2
α_table(p) = (α_pitch(p), α_yaw(p), α_roll(p))  из HullFlightTable (§4)
τ_max,i = I_i(optMass) · α_table_i(p) · eff(m) · DeployAgilityFactor  // I(opt)=opt·k_i
τ_local = τ_max ⊙ localTorqueUnit                                     // покомпонентно
```

В FA OFF команда напрямую задаёт долю момента; в FA ON тот же бюджет используют контуры стабилизации (§3).

**Уравнения:**

```
Линейно:   a_thrust_world = q.Rotate(F_local / m)
           a_world = a_thrust_world + a_ext            // a_ext = 0 в Elite-фрейме V2; гравитация звезды —
                                                       // только если V2-Newtonian будет включён отдельно
Вращение:  ω_body — в локальных осях; I = diag(I_pitch, I_yaw, I_roll) (порядок осей Right, Up, Forward)
           ω̇_body = I⁻¹ · (τ_local − ω_body × (I·ω_body))
           I·ω̇ + ω × Iω = τ   — уравнение Эйлера твёрдого тела (гироскопический член сохраняем)
```

Гироскопический член `ω × Iω` при наших инерциях и ω ≤ 1.8 даёт заметную прецессию при одновременном
pitch+yaw; без него тело вело бы себя как «нефизичное» (момент инерции менялся бы при вращении).
Если захочется упрощения, допустимо отключить член флагом `IncludeGyroscopicTerm` (default `true`).

**Порядок одного шага (полунеявный Эйлер, `dt` фиксирован; всё в `double`):**

```
1. Прочитать управление (Move/Rotate, буст, пипсы, шасси, FA) и посчитать массовые свойства:
   m = HullDry + Armor + Cargo + Module + Fuel; eff = Efficiency(m); таблицы → V_cap, α_table, ω_cap.
2. Контур FA (если FA ON) или прямой ввод (FA OFF) → желаемые F_local, τ_local.
3. Клампинг по бюджетам осей: |F_i| ≤ F_max,i (с eff/pip/deploy), |τ_i| ≤ τ_max,i.
   Расход топлива: mdot = (|F_main| + |F_retro| + |F_lat| + |F_vert|) / v_e;  (моменты RCS — без топлива).
   available = min(1, Fuel / (mdot·dt)) при mdot > 0; F_local *= available; mdot *= available.
4. v += (q.Rotate(F_local/m) + a_ext)·dt
5. x += v·dt  (в локальном фрейме: _frameOffset += v·dt; x = BodyPosition(frame, t+dt) + offset)
6. ω_body += I⁻¹·(τ_local − ω_body × (I·ω_body))·dt
   ω_body_i = clamp(ω_body_i, −ω_cap_i, +ω_cap_i)          // по осям, gameplay-лимитер
7. q ← normalize(q ⊗ Exp(ω_body, dt))
   Exp(ω, dt) = (cos(|ω|dt/2), sin(|ω|dt/2)·ω/|ω|); при |ω|dt < 1e-9 — (1, 0.5·ω·dt) с normalize
8. Fuel = max(0, Fuel − mdot·dt); если Fuel < FuelCutoffMass (= 1e-4) → Fuel = 0.
   (масса для следующего тика — уже с новым Fuel)
9. _gForce = GForce.Local(q, v_rel, a_thrust_world_only, q.Rotate(ω_body)); _speed = |v|.
```

- Обновление топлива **после** интегрирования (как в Pioneer): сила импульса тика считается по массе на
  начало тика, это детерминированно и упрощает тесты Циолковского (ошибка O(dt), исчезает при dt→0).
- Полунеявный Эйлер (сначала скорость/ω, потом координаты/q) — тот же принцип, что уже используется в
  `IntegrateTranslationNewtonian`; он не «взрывается» на жёстких пружинных связях FA (см. deadbeat ниже).
- **Кватернион:** `q ⊗ Exp(ω_body, dt)` — точное вращение на вектор `ω_body·dt` за шаг (в отличие от
  first-order `Quaternion.Integrate`, даёт ошибку O((|ω|dt)³) на шаг и сохраняет норму до округления).
  `Quaternion.Integrate` (мировой ω) остаётся для LEGACY; для V2 добавить `IntegrateBody(ω_body, dt)`.
  Тест: 100 000 шагов при `|ω| = 1.8` → `|q| − 1 < 1e-12`.
- **Ограничение ω:** поосевые пределы `ω_cap = MaxAngularRate(p) · Authority_i · DeployAgilityFactor`
  (FA ON дополнительно `AssistYawFactor` к yaw, см. §3). Клампинг — gameplay-лимитер (RCS/fly-by-wire);
  в тестах чистого сохранения момента его можно отключать (`AngularRateLimitEnabled = false`).
- **Совместимость с `Quaternion`:** `Quaternion.Integrate` не трогаем; добавляем новый метод, чтобы не
  изменить ни одного бита LEGACY-пути.

### 2.4. Связь с `Thrust` / `ExhaustVelocity` / `Δv`

Ключевая идея: `F_opt = optMass · SpeedAcceleration` (= `Thrust` при `optMass = Dry + Fuel = 100`), а
фактическая тяга `F = F_opt · eff(m) · throttle`; расход считаем **от фактической силы**:
`ṁ = F / v_e`. Тогда:

- При `m ≤ optMass` `eff(m) = m/optMass` → `F = F_opt·m/optMass` → `a = F/m = F_opt/optMass = 0.5 SU/с²`
  (константа, совпадает с `SpeedAcceleration` и не растёт при выгорании), а расход
  `ṁ = −F/v_e = −(F_opt/(optMass·v_e))·m = −m/120` (1/с). Масса убывает экспоненциально:
  `m(t) = m₀·exp(−(F_opt/(optMass·v_e))·∫u dt)`.
- Интеграл ускорения до массы `m_f`: `Δv = a·t = (F_opt/optMass)·(optMass·v_e/F_opt)·ln(m₀/m_f) = v_e·ln(m₀/m_f)`
  — **уравнение Циолковского сохраняется точно** при любой форме `eff(m)`, лишь бы `ṁ = F/v_e` (сила и
  расход масштабируются одной эффективностью, `v_e` не меняется). Для дефолта: `Δv = 60·ln2 = 41.5888 SU/с`
  без изменений.
- Время выгорания полного бака (100 → 50) на полном газе: `(optMass·v_e/F_opt)·ln2 = 120·ln2 = 83.18 с`
  (раньше было 60 с линейно, потому что `EliteAligned` жёг `MassFlowRate(Thrust)` с постоянной силой 50).
  Число 60 с остаётся «номинальным» (`FuelMass / MassFlowRate(Thrust)` — статическая величина профиля),
  но реальный расход в V2 падает вместе с эффективностью. Это надо явно отразить в тестах и HUD-подсказках.
- Выше `optMass` (броня/груз): `eff < 1`, `F = F_opt·eff`, `a = F_opt·eff/m` — и ускорение, и расход
  падают; `Δv` между двумя массами по-прежнему `v_e·ln(m₀/m_f)`, пока движок работает (`m < maxMass`).
  При `m ≥ maxMass` `eff = 0` → тяга 0, топливо не расходуется, корабль не может разогнаться/повернуть,
  пока не сброшен груз/броня.
- Отрицательный throttle в `EliteAligned` V2: ретро-тяга `F_opt·ReverseFactor·eff`, тормозит до нуля и
  (если разрешить `AllowReverse = true` / в FA OFF) может дать отрицательную продольную скорость; в FA ON
  по умолчанию `s_des ≥ 0` (как сейчас).
- `RemainingDeltaV`: при `m ≤ maxMass` остаётся `v_e·ln((m)/m_dry)` (m_dry = Dry + Armor + Cargo + Module,
  без топлива), при `m ≥ maxMass` движок заглушен — показывать 0/предупреждение «перегруз». Если в
  будущем `v_e` или `eff` перестанут масштабировать расход одинаково, формулу нужно будет интегрировать
  численно; сейчас она точна.
- `MassFlowRate` в профиле (`Astro.MassFlowRate(F, v_e)`) не меняется — просто вызывается с `F_actual`.

**Про «тяга не реактивная» из описания владельца.** В Elite тяга не выбрасывает рабочее тело, топливо —
отдельный ресурс. У нас уже есть честный ракетный контур (`Thrust`, `v_e`, `Δv`, топливо) и тесты
Циолковского; ломать его не нужно. Компромисс V2: **главный/маневровые двигатели** тратят топливо по
`ṁ = F/v_e` (как сейчас в `Newtonian`, но с кривой массы), а **RCS-моменты и контуры FA** считаются
электрическими/мощностными (ENG-пипсы/будущий конденсатор), топливо не жгут; выброс рабочего тела и его
импульс нигде не моделируются (нет частиц/реакции в мире). Если владелец захочет совсем без топлива на
манёвры — достаточно заменить `mdot` на 0 для выбранных осей (параметр `FuelBurnsOnManeuverThrusters`,
default `true` для main/retro/lateral/vertical).

---

## 3. Слой Flight Assist

### 3.1. Режимы, переключение и матрица совместимости

- В V2 FA — независимый флаг `FlightAssistEnabled` (default `true`, как текущий `EliteAligned`).
  Команда `SetFlightAssistCommand(PlayerId, Sequence, bool Enabled)` (`CommandType.SetFlightAssist`,
  кодек `{"enabled": bool}`); в LEGACY-модели команда игнорируется (или не меняет поведение).
- **FA ON** — «Elite-подобный» assist: контур скорости + контур ориентации + гашение сноса + авто-выравнивание
  носа на вектор скорости (опционально) + ограничение yaw + авто-торможение по желанию; cruise-скорость
  `s_des` сохраняется при отпускании throttle.
- **FA OFF** — чистый Ньютон: тяга и моменты идут напрямую из стиков, нет демпфирования, `ω` и `v`
  сохраняются (кроме жёсткого глобального предела скорости и затухания оверспида после буста).
- **Переключение** (в любой момент, если не в доке/посадке/суперкруизе):
  - FA ON → OFF: `s_des` отбрасывается, `v` и `ω` сохраняются без скачка; throttle-стик теперь даёт
    прямой импульс, `Strafe/Lift` — прямой боковой импульс; авто-выравнивание и демпфирование выключаются.
  - FA OFF → ON: `s_des = clamp(dot(v, nose), 0, V_cap)` (если `v` смотрит назад — 0); `v` и `ω` сохраняются;
    контур начинает гасить снос/вращение в пределах бюджета тяги (без телепорта скорости).
- **Суперкруиз/прыжок:** в суперкруизе FA-контур не работает (режим искривления, §7); включение
  суперкруиза разрешено только при `FlightAssistEnabled == true` (иначе отказ), на выходе FA остаётся ON,
  `s_des = min(scSpeed, V_cap)`, `v = nose·s_des`, `ω` сохраняется. Прыжок не зависит от FA (только док/топливо).
- **Матрица V2 (при `WorldSimulation.FlightModel == FlightModelKind.RigidBodyV2`):**

| `FlightMode` | FA | Фрейм | Гравитация | Суперкруиз | Примечание |
|---|---|---|---|---|---|
| `EliteAligned` | ON | локальный фрейм планеты внутри `LocalFrameRadius`, иначе системный | нет | да | основной режим V2 |
| `EliteAligned` | OFF | тот же локальный/системный фрейм | нет | нет (отказ) | 6DOF-инерция + жёсткий `V_cap` |
| `Newtonian` | — | пока LEGACY-путь без изменений (мир, звезда, гравитация) | звезда | нет | законы Кеплера/Energy тесты не трогаем; V2-Newtonian — опция Phase 3 |

Локальный фрейм в V2 использует тот же `UpdateLocalFrame`/`LocalFrameBodyAt`; при входе в зону скорость
пересчитывается относительно планеты (см. §2.1). Ускорение самого фрейма (планета на орбите,
`μ/r² ≈ 0.016–0.04 SU/с²` на внутренней орбите) в Phase 1 не учитывается как фиктивная сила — это
документированное приближение; при желании Phase 3 добавляет `a_frame = dV_frame/dt` в `a_ext` и
feed-forward в FA.

### 3.2. FA ON: детерминированные формулы

Обозначения: `p` — ENG-пипсы (0..4); `m, eff, I` — текущие; `V_cap` — эффективный потолок скорости (§4–§6);
`a_rated = F_opt·PipThrustFactor(p)·DeployThrustFactor / optMass` (при `m ≤ optMass` это ровно ускорение
на полной тяге; при `m > optMass` умножается на `eff·optMass/m`). `k_v = 1/dt`, `k_ω = 1/dt` (deadbeat)
или `TurnResponsiveness` (сглаженный вариант) — выбрать одно и зафиксировать в коде как константу.

**A. Контур скорости (поступательный).**

0. Эффективный потолок в текущем тике: `V_cap_flight = V_cap`; если `ApproachAssistEnabled`, то
   `V_cap_flight = min(V_cap, SpeedLimitAt(x, t, V_cap))` (вне 16-SU конверта `SpeedLimitAt` возвращает `V_cap`).
1. Продольная уставка `s_des` (состояние, живёт между тиками):
   `a_des = F_opt · eff(m) · PipThrustFactor(p) · DeployThrustFactor / m` (при `m ≤ optMass` это ровно
   `F_opt/optMass = 0.5·pip·deploy`, при `m > optMass` — меньше);
   `s_des = clamp(s_des + u_f · a_des · dt, 0, V_cap_flight)`. При отпущенном throttle `s_des` **не меняется**
   (сохраняем текущее поведение «отпустил газ — скорость держится»). Если включён `FlightAssistAutoBrake`
   (default `false`), при `u_f == 0` и `|r| < 0.05` хотя бы один тик: `s_des = max(0, s_des − a_des·dt)`.
2. Боковые/вертикальные уставки в теле: `s_lat = clamp(u_s,−1,1)·StrafeMaxSpeed`,
   `s_lift = clamp(u_l,−1,1)·LiftMaxSpeed`, где `StrafeMaxSpeed = LiftMaxSpeed = StrafeSpeedFraction·V_cap_flight`
   (рекомендуется `0.5`; при 4 SU/с это 2 SU/с). Ключ отпущен → уставка 0 → FA сам тормозит боковую скорость.
3. Вектор желаемой скорости в теле: `v_des_body = Right·s_lat + Up·s_lift + Forward·s_des`. Если
   `|v_des_body| > V_cap_flight`, масштабировать целиком к `V_cap_flight` (не даём «диагонали» превысить
   потолок). В мире: `v_des_world = q.Rotate(v_des_body)` (в локальном фрейме это относительная скорость).
4. Ошибка: `Δv_body = q⁻¹.Rotate(v_des_world − v_rel) − q⁻¹.Rotate(a_ext)·dt`
   (`a_ext = 0` в Phase 1; член вычитания — feed-forward на будущее).
5. Желаемое ускорение с насыщением по осям (deadbeat, идея Pioneer `AIChangeVelBy`):
   `a_req_i = clamp(k_v·Δv_body_i, −a_max,i, +a_max,i)`, `k_v = 1/dt` (или `k_v = 20` 1/с для мягкости).
   `a_max,Forward = F_main,max/m` (вперёд — main, назад — retro), `a_max,Right = F_lat,max/m`,
   `a_max,Up = F_vert,max/m` — с учётом `eff(m)`, `PipThrustFactor(p)`, `DeployThrustFactor`.
6. Сила: `F_local_i = a_req_i·m`; расход `mdot = Σ|F_i|/v_e` (с `availability` по топливу); при `Fuel == 0`
   контур скорости не имеет тяги (корабль дрейфует, FA остаётся только по угловым осям).
7. **Авто-торможение у тел (approach governor):** если `|v_rel| > V_cap_flight` (например, вошли в конверт
   на скорости или после буста), уставка `v_des` направлена вдоль `v_rel`, но ограничена по модулю
   `V_cap_flight`; избыток скорости гасится тормозной тягой в пределах бюджетов осей (а не телепортом
   `_speed = limit`). При нехватке тяги скорость снижается максимум на `a_max·dt` за тик.
8. Жёсткий предел: даже в FA ON после буста `|v_rel|` может быть > `V_cap`; см. §3.3 п.4 (единая функция
   `EnforceSpeedCap` для обоих режимов). В FA ON она дополнительно не даёт `v_des` тянуть вверх за предел.

**B. Угловой контур.**

1. Целевая угловая скорость из стика (знаки — как у `localTorqueUnit`, чтобы `+pitch` поднимал нос,
   `+yaw` вёл вправо, `+roll` кренил вправо):
   `ω_des_body = Right·(−r_pitch·ω_cap_pitch) + Up·(r_yaw·ω_cap_yaw·AssistYawFactor) +
   Forward·(−r_roll·ω_cap_roll)` (компоненты в осях Right, Up, Forward). `AssistYawFactor` —
   рекомендация `0.7`: при FA ON контур дополнительно ограничивает yaw-тягу (владелец: «при FA контур
   ограничивает yaw-тягу для устойчивости»); FA OFF использует полный `ω_cap_yaw`.
2. Если `|r| < 0.05` и `AutoAlignToVelocity` (default `true`) и `|v_rel| > 0.05` и `s_des ≥ 0`:
   - `nose = q.Rotate(Forward)`, `dir = v_rel / |v_rel|`;
   - `cross = nose × dir`; `θ = atan2(|cross|, clamp(nose·dir, −1, 1))`;
   - если `θ > 0.01` рад: ось в теле `axis_body = q⁻¹.Rotate(cross / |cross|)` (при `|cross| < 1e-6` и
     `nose·dir < 0` — детерминированный fallback `Right` или `Up`, чтобы развернуться через 180°);
     `ω_align = axis_body · min(0.9·sqrt(2·α_avail,eff·θ), θ/(2·dt), ω_cap_eff)` (формула Pioneer
     `AIFaceDirection`/`NeededAngVelocityToFaceDirection`, коэффициент 0.9 — запас на шаг);
     `ω_des_body = ω_align` (только pitch/yaw-плоскость, крен не навязывается).
   - Это и есть «контур считывает вектор скорости и совмещает нос с вектором полёта»: после отпускания
     стика и при недоборе тяги на высокоскорстном развороте нос сам доворачивается к фактическому `v`.
3. Момент (deadbeat, идея Pioneer `AIMatchAngVelObjSpace`):
   `α_cmd_i = clamp(k_ω·(ω_des_i − ω_body_i), −α_avail,i, +α_avail,i)`,
   `α_avail,i = α_table_i(p)·eff(m)·(opt/m)·DeployAgilityFactor`, `k_ω = 1/dt` (или `TurnResponsiveness = 14`).
   `τ_local = I_body ⊙ α_cmd` (покомпонентно по осям Right, Up, Forward). Момент RCS топливо не тратит.
   При `r = 0` и выключенном авто-выравнивании `ω_des = 0` → контур гасит вращение (аналог текущих
   стабилизаторов, но через реальный момент и инерцию).
4. Проверка устойчивости deadbeat при полунеявном Эйлере: `ω_{n+1} = ω_n + clamp((ω_des − ω_n)/dt, ±α_avail)·dt`
   — при достаточном моменте `ω_{n+1} = ω_des` за один тик; при недостаточном — шаг ровно `α_avail·dt`.
   Перерегулирования нет, oscillation невозможна (монотонный подход). Если `k_ω = 14` — линейная
   дискретная система `ω_{n+1} = (1 − 14/60)ω_n + (14/60)ω_des`, фактор 0.767, устойчива.

**C. Честное ограничение «самолётности» (важно для тюнинга).**

FA ON не создаёт импульс из воздуха: чтобы вектор скорости следовал за носом при угловой скорости `ω`,
нужно центростремительное ускорение `a_ц = v·ω`. При `a_max = F_opt/optMass = 0.5 SU/с²`:

| Скорость v, SU/с | Макс. ω удержания носа на скорости (a=0.5), рад/с | Что это значит |
|---:|---:|---|
| 4.0 (MaxSpeed) | 0.125 | на полном ходу форсированный разворот 1.8 рад/с даёт сильный снос; радиус `v²/a = 32 SU` |
| 2.0 | 0.25 | радиус 8 SU |
| 1.0 | 0.50 | радиус 2 SU |
| 0.5 | 1.0 | радиус 0.5 SU |
| 0.278 | 1.8 (полный pitch) | порог полного совпадения; радиус 0.154 SU |
| 0.092 (лимит у станции) | 1.8 | радиус 0.017 SU ≈ док-радиус станции 0.014 SU |

Вывод: в обычном полёте в открытом космосе на 4 SU/с машина будет ощущаться «тяжёлой» (как и должно
по F=ma); у станции/планет governor снижает скорость до 0.02–0.5 SU/с, и FA ON практически совпадает с
текущим ощущением «куда нос — туда и движение». Если для геймплея нужны более тугие развороты на полном
ходу — это **тюнинг**, а не нарушение физики: (а) поднять `StrafeSpeedFraction`/бюджет латеральной тяги
(например, `F_lateral` отдельным множителем ×2–3, но тогда маневровые двигатели мощнее главного — это
осознанное допущение); (б) снизить `MaxSpeed` или `MaxAngularRate` в таблице; (в) ввести G-лимитер
(ограничивать `ω` так, чтобы `v·ω ≤ g_limit` — тогда assist сам не разгоняет снос); (г) оставить как есть
и продавать как «ньютоновскую тяжесть». Рекомендация: начать с (г)+(в) и поиграть с числами таблицы до
переключения default.

### 3.3. FA OFF: чистая инерция + жёсткий предел скорости

1. **Тяга:** `F_local` из стиков напрямую (формулы §2.3): `u_f > 0` — main, `u_f < 0` — retro (`ReverseFactor`),
   `u_s/u_l` — lateral/vertical; каждый со своим бюджетом `F_opt·eff·pipThrust·deploy`. Нет уставки
   скорости, нет авто-выравнивания, нет компенсации сноса. Топливо: `mdot = Σ|F_i|/v_e` (с availability).
2. **Моменты:** `τ_local = τ_max ⊙ localTorqueUnit` напрямую из `RotateCommand`; `ω` сохраняется при
   отпущенных стиках (с точностью до гироскопического члена при анизотропной инерции и клампа `ω_cap`).
   Угловой момент `L_world = q.Rotate(I·ω_body)` сохраняется при `τ = 0` (в пределах ошибки интегратора).
   Никакого углового демпфирования.
3. **Скорость сохраняется:** без тяги `v_rel` постоянна (в локальном фрейме — относительно планеты;
   при выходе из фрейма пересчёт на скорость фрейма). Нос можно крутить как угодно быстро (в пределах
   `ω_cap`) — вектор скорости не меняется; чтобы повернуть траекторию, нужна тяга/импульс.
4. **Жёсткий предел скорости (общий для FA ON/OFF):**
   - `V_cap = HullFlightTable.MaxSpeed(p) · MassSpeedFactor(m) · DeploySpeedFactor` (см. §4–§6);
   - при активном бусте `V_boost = V_cap · BoostSpeedFactor` (default 1.6), иначе `V_limit = V_cap`;
   - **подавление разгона за предел:** при сборке тяги (до интегрирования) если `|v| ≥ V_limit` (без буста)
     или `|v + a_thrust·dt| > V_limit`, из `a_thrust` вычитается/клампится радиальная составляющая вдоль
     `v̂ = v/|v|` так, чтобы продольная скорость не превысила `V_limit` (боковая/тормозящая тяга остаётся).
     Это не даёт бесконечно разгоняться даже в FA OFF и не жжёт топливо впустую на «упор в предел».
   - **затухание оверспида:** после интегрирования, если `|v| > V_limit` (например, после буста или
     окончания буста), скорость уменьшается по модулю с постоянным замедлением `OverspeedDecel` (default
     `SpeedAcceleration·PipThrustFactor?` — проще `0.5 SU/с²`, константа `OverspeedDecel = 0.5`) *:
     `|v|' = max(V_limit, |v| − OverspeedDecel·dt)`, направление `v̂` сохраняется. С 6.4 до 4.0 SU/с —
     4.8 с плавного затухания, без телепорта. При активном бусте `V_limit = V_boost`, поэтому разгон
     до 6.4 идёт штатно; отпустил буст — `V_limit` снова `V_cap` и оверспид тает.
   - В FA ON тот же `EnforceSpeedCap` применяется после контура; `v_des` дополнительно ограничен `V_cap`.
   - В LEGACY `Newtonian` жёсткого предела нет (тесты законов должны видеть `F=ma`/Циолковского без
     искусственного трения) — это ещё одна причина держать V2 за флагом.

### 3.4. Управление, камера, HUD

Рекомендуемая раскладка (сохраняет текущие клавиши, добавляет свободные; проверить, что не конфликтуют
с модалками — в модалках `HandleCommands` возвращается раньше, так что `1–4`, `R`, `S`, `B` в полёте
свободны):

| Действие | Клавиша (черновик) | Примечание |
|---|---|---|
| Pitch / Roll / Yaw | `W/S`, `A/D`, `Q/E` (стрелки дублируют) | как сейчас; мышь — pitch/yaw импульс |
| Тяга вперёд/назад | `Shift`/`Space` (+), `Ctrl` (−) | как сейчас; аналоговое сглаживание в представлении |
| Стрейф влево/вправо | `,` / `.` (или `Numpad4/6`, стик) | новый `MoveCommand.Strafe` |
| Подъём/спуск (lift) | `R` / `V` (или `Numpad8/2`) | новый `MoveCommand.Lift`; `F` не занимать — он уже `DockCommand` |
| Flight Assist ON/OFF | `Z` | `SetFlightAssistCommand`; статус в HUD |
| Boost | `B` (hold) | `SetBoostCommand(active)` |
| ENG pips −/+ | `PageDown` / `PageUp` (или `[` / `]`) | `SetEngPowerCommand(0..4)` |
| Шасси | `L` (toggle) | `SetLandingGearCommand`; не конфликтует с `G` (стыковка) |
| Грузовой отсек / scoop | `K` (toggle) | `SetCargoHatchCommand` |
| Суперкруиз / цель / посадка / станция / карта / рынок / ПК / гид | `X / T / F / G / Tab / M / C / H` | без изменений |

> Примечание по конфликтам: `F` в полёте уже занят посадкой (`DockCommand`), `G` — станцией; `R`/`S`/`B`
> используются только в модальных панелях (ПК/рынок), поэтому в полёте свободны. Для стрейфа можно взять
> `,`/`.` или `Numpad4/6`. Итоговый выбор клавиш — за представлением, ядро принимает лишь `MoveCommand`
> и дискретные команды из §8.2.

- **Геймпад/джойстик:** левый стик — pitch/yaw (как в авиасимах/Elite), правый стик — lateral/vertical
  (стрейф/лифт), курки/бамперы — throttle ± и roll, `A`/`X` — FA toggle/boost; мёртвые зоны и сглаживание
  — в представлении; в ядро уходят уже нормализованные `Move/Rotate` и дискретные команды.
- **Камера:** оставить жёстко привязанной к ориентации из снимка (как сейчас), без изменения физики;
  `_mouseRotation` затухание — презентационное. В V2 при желании добавить лёгкий «лаг» камеры только
  визуально (не влиять на прицел/ядро).
- **HUD (представление, читает только снимок):**
  - перекрестие + маркер вектора скорости (уже есть `VelocityMarker` в `ShipHud`; в V2 FA OFF он и есть
    главный прицел — «prograde», куда реально летим; в FA ON при совпадении почти в центре);
  - дополнительно retrograde-маркер (противоположная точка), угол сноса `θ = acos(dot(nose, v̂))`;
  - индикатор `FA ON / FA OFF`, полоска `ENG ●●●●` (4 пипса), `BOOST` и таймер/перегрев-кулдаун,
    `ШАССИ`/`ОТСЕК` предупреждения, цвет шкалы скорости при оверспиде (выше `V_cap` — жёлтый/красный,
    метка `V_cap` и `V_boost`), `Δv`, топливо, масса;
  - все новые величины — из снимка (поля появятся при v5, §8); до v5 HUD может читать их из
    `WorldSimulation`/отдельного DTO в локальном хосте, но чище сразу планировать поля снимка.

---

## 4. ENG-пипсы / распределитель энергии

**Минимум Phase 2:** только ENG-пипсы `EngPips ∈ {0,1,2,3,4}` (0..4), без SYS/WEP и без расхода/регенерации
энергии. Это детерминированное целое состояние, командой `SetEngPowerCommand(PlayerId, Sequence, int Pips)`
(некорректные значения вне 0..4 игнорируются, как нефинитные команды; clamp или reject — reject безопаснее
для сети и тестируется). Позже SYS/ENG/WEP могут делить те же 4 пипса (сумма ≤ 4), но вводить пустые
категории без щитов/оружия — «фальшивые бары», проект этого избегает (`ShipHud.DrawSystems` явно не рисует
несмоделированные бары). Поэтому в MVP — только ENG и честный HUD из 4 клеток.

**Таблица корпуса (HullFlightTable).** Для каждого корпуса задаются значения при 0 и 4 ENG-пипсах;
текущее — линейная интерполяция `val(p) = val0 + (val4 − val0)·(p/4)`. Дефолтный корпус V2 (`wedge`,
`L=8, W=5, H=1.5`) калиброван так, чтобы при `p=4`, `m=100`, без штрафов получить **ровно текущие
величины профиля** (совместимость ощущений и чисел):

| Параметр таблицы | 0 пипсов | 4 пипса | Формула/смысл |
|---|---:|---:|---|
| `MaxSpeed` (SU/с) | 2.4 | 4.0 | потолок `V_cap` (до множителей массы/деплоя) |
| `ThrustFactor` | 0.5 | 1.0 | множитель `F_main/F_retro/F_lat/F_vert` (и расхода) |
| `PitchAccel` (рад/с²) | 3.0 | 5.0 | α_max тангажа (в таблице `α_table`) |
| `RollAccel` (рад/с²) | 2.7 | 4.5 | α_max крена |
| `YawAccel` (рад/с²) | 1.05 | 1.75 | α_max рыскания (= 0.35·5.0 при 4) |
| `MaxAngularRate` (рад/с) | 1.2 | 1.8 | общий предел ω; по осям `× Authority` (1.0/0.35/0.9) |
| `BoostSpeedFactor` | 1.6 | 1.6 | множитель `V_cap` на время буста (не зависит от пипсов) |

Промежуточные значения (линейно): `p=1`: speed 2.8, thrust 0.625, pitch 3.5, roll 3.15, yaw 1.225,
rate 1.35; `p=2`: 3.2, 0.75, 4.0, 3.6, 1.4, 1.5; `p=3`: 3.6, 0.875, 4.5, 4.05, 1.575, 1.65.
Дефолт V2: `EngPips = 4` (как текущий полный ENG; при появлении SYS/WEP стартовое распределение можно
сменить на 2/2/0, но это отдельное решение). При `p=0`: `a = 0.25 SU/с²` при m=100, `V_cap=2.4`,
α и ω-потолки на 60 % от номинала — осмысленный «экономный» режим.

**Как влияет на полёт:** `PipThrustFactor(p) = ThrustFactor(p)` умножает силы всех линейных двигателей
(и `ṁ`, т.к. `F` умножается); `α_table(p)` умножает моменты RCS (`τ_max = I(opt)·α_table(p)·eff·deploy`);
`MaxAngularRate(p)` — предел `ω`; `MaxSpeed(p)` — потолок `V_cap` (вместе с `MassSpeedFactor` и
`DeploySpeedFactor`). Всё целочисленно-детерминированно, без `Math.Exp`.

**Энергия/регенерация:** в MVP не моделируем (нет энергосистемы щитов/оружия); пипсы — просто «положение
распределителя», меняется мгновенно командой. Опционально Phase 3: конденсатор ENG (заряд 0..1, тратится
бустом/форсажем, восстанавливается с темпом `0.08 + 0.05·p` в секунду — детерминированная линейная
рекуперация) и/или тепло — но только если появится реальный потребитель, иначе это лишняя сложность.

**Связь с суперкруизом/прыжком:** суперкруиз и прыжок **игнорируют** пипсы (используют фиксированные
`SupercruiseMaxSpeed/Acceleration/FuelRate`, `JumpFuelFraction`), чтобы не ломать `ScalePhysicsTests` и
семантику «искривление пространства не зависит от тяговых модулей». Пипсы можно менять в суперкруизе —
эффект проявится после выхода. Автосброс суперкруиза проверяет конверт по базовому `profile.MaxSpeed = 4.0`,
а не по `V_cap(p)` (иначе при `p=0` конверт стал бы 2.4 и автосброс срабатывал бы иначе).

**UI/управление:** `PageUp/PageDown` (или `[`/`]`), HUD — 4 клетки «ENG ●●●○»; в меню/README подсказка.
В `SystemFlightView` отправлять `SetEngPowerCommand` только при изменении целого значения.

---

## 5. Кривая массы тяговых модулей, броня/груз/топливо, буст

### 5.1. Функция эффективности

Параметры модуля (на корпус): `OptMass = 100.0` (дефолт: `DryMass + FuelMass`), `MaxMass = 150.0`
(1.5×optMass; предел перегруза). `m` — текущая полная масса.

```
Efficiency(m) =
    m <= 0          → 0
    m <  OptMass    → m / OptMass                              // линейно падает ниже optMass
    m <= MaxMass    → 1 − ((m − OptMass)/(MaxMass − OptMass))² // плавно (нулевая производная на optMass), 0 на maxMass
    m >  MaxMass    → 0
```

Свойства: непрерывна; `eff(opt)=1`; ниже `opt` eff падает линейно (при 50 → 0.5); выше `opt` — квадратично
(сильнее), на `maxMass` ровно 0. `0.5`, `1.0`, `0.0` — точные узлы, удобные для тестов.

**Куда применяется:**

| Величина | Формула | Поведение ниже opt | Поведение выше opt |
|---|---|---|---|
| Сила линейных двигателей | `F_i = F_opt·eff(m)·PipThrustFactor(p)·DeployThrust·u_i` | `F ∝ m`, ускорение `F/m = F_opt/opt = 0.5` const | `F` падает квадратично, `a = F/m` падает ещё и от роста `m` |
| Расход топлива | `ṁ = Σ|F_i|/v_e` | экспоненциальный, `Δv = v_e ln(m0/mf)` точен | падает вместе с силой; `Δv` тот же, пока `m<maxMass` |
| Потолок скорости | `V_cap = MaxSpeed(p) · MassSpeedFactor(m) · DeploySpeedFactor` | `MassSpeedFactor = 1` (лёгкий не теряет V_max; тяга сама ограничивает) | `MassSpeedFactor = eff(m)` → 3.36 при m=120, 0 при maxMass |
| Моменты RCS | `τ_max = I(opt)·α_table(p)·eff(m)·DeployAgility` | `α = τ/I(m) = α_table` const (лёгкий не вертлявее) | `α = α_table·eff(m)·opt/m` → падает быстрее (×0.7 при m=120) |
| Предел ω | `ω_cap = MaxAngularRate(p)·Authority_i·DeployAgility` | без изменений | (задаётся отдельно пипсами/деплоем; при `eff→0` моментов всё равно нет) |
| Буст | `F_boost = F_opt·BoostThrustFactor·eff(m)·Deploy...`; `V_boost = V_cap·BoostFactor` | — | падает/запрещается при перегрузе |

Здесь `MassSpeedFactor(m) = 1` при `m ≤ OptMass`, `eff(m)` при `OptMass < m ≤ MaxMass`, `0` при `m > MaxMass`.
Важно: ниже `optMass` **потолок** не режем (иначе выгоревший бак снижал бы максималку, чего в Elite нет),
режем только силу/эффективность; выше — режем и потолок, и ускорение, и моменты.

**Числовой пример (4 пипса, дефолтная таблица, без деплоя):**

| m (состав) | eff | F_main | a = F/m | V_cap | α_pitch | α_yaw | ṁ на полном газе |
|---:|---:|---:|---:|---:|---:|---:|---:|
| 50 (сухой) | 0.500 | 25.0 | 0.500 | 4.00 | 5.00 | 1.750 | 0.417 |
| 80 (топливо 30) | 0.800 | 40.0 | 0.500 | 4.00 | 5.00 | 1.750 | 0.667 |
| 100 (полный бак) | 1.000 | 50.0 | 0.500 | 4.00 | 5.00 | 1.750 | 0.833 |
| 115 (+15 груз) | 0.910 | 45.5 | 0.396 | 3.64 | 3.96 | 1.384 | 0.758 |
| 120 (+20 броня) | 0.840 | 42.0 | 0.350 | 3.36 | 3.50 | 1.225 | 0.700 |
| 140 (+40 броня/груз) | 0.360 | 18.0 | 0.129 | 1.44 | 1.29 | 0.450 | 0.300 |
| 150 (maxMass) | 0.000 | 0.0 | 0.000 | 0.00 | 0.00 | 0.000 | 0.000 (двигатель заглушен) |

Броня и груз «системно снижают скорость и угловые ускорения»: при `m=120` ускорение −30 %, потолок −16 %,
pitch-α −30 %, yaw-α −30 %; при `m=140` — в разы. `MaxMass = 150` значит, что броня +40 при полном баке
уже на пределе; если хочется больше запаса — поднять `MaxMass` (например, 180) или `OptMass` (но тогда
`F_opt = optMass·SpeedAcceleration` надо пересчитывать, чтобы `Thrust = 50` остался; проще считать
`OptMass` и `F_opt` независимыми: в профиле `Thrust=50` — это `F_opt`, а `OptMass` — масса, на которой
`eff=1`; дефолт `OptMass = 100` даёт `a_nom = Thrust/OptMass = 0.5 = SpeedAcceleration`).

### 5.2. Броня, груз, топливо — лоадаут

- `ShipPhysicsProfile` не меняет позиционные параметры (чтобы `with { ... }` и тесты не ломались); новые
  данные — в `RigidBodyProfile` (init-only свойство `RigidBody` профиля или отдельный параметр
  `WorldSimulation`), поля: `HullGeometry`, `ThrusterCurve(OptMass, MaxMass)`, `HullFlightTable`,
  `StrafeSpeedFraction`, `Boost...`, `DeployPenalties`.
- `WorldSimulation` V2 хранит `ArmorMass` (default 0), `CargoMass` (default 0), `ModuleMass` (default 0).
  Команды/API установки: `SetShipLoadout` (или свойства для тестов/сейва; в мультиплеере — команда
  `SetLoadoutCommand` или покупка брони через рынок позже). `DryMass` профиля = масса пустого корпуса +
  фиксированные модули (50), `ArmorMass` и `CargoMass` добавляются сверху.
- **Топливо:** `Fuel` уже есть, входит в `m` и `I` пропорционально; при `JumpCommand` списывается
  `0.25·MaxFuel` (масса падает на 12.5 при полном баке → после прыжка корабль легче, но топлива меньше;
  `RemainingDeltaV` пересчитывается).
- **Груз:** в мире есть `_cargo` (предметы `Item.Weight` в кг) и `_tradeCargo` (единицы товара без массы).
  Для V2 вводим масштаб `CargoMassPerWeightUnit`/`TradeCargoUnitMass` (например, 1 единица товара = 0.1
  массы, 1 кг предмета = 0.01 массы — конкретные числа зафиксировать в `RigidBodyProfile`), либо просто
  свойство `CargoMass` для тестов/лоадаута. В Phase 2 достаточно `CargoMass` как входа (грузовые команды
  и экономика подключаются отдельно); важно, что формула массы и кривой уже готовы.
- **Проверка перегруза:** если `m > MaxMass` — в HUD предупреждение «ПЕРЕГРУЗ: двигатели заглушены»,
  `F=0`, `τ=0`; `RemainingDeltaV` показывать как 0/«—». Сбросить груз/броню (или сжечь топливо нельзя —
  движок заглушен) — единственный выход; поэтому `ApplyBuy`/лоадаут должны не давать загрузить больше
  `MaxMass` (иначе softlock: корабль не может даже повернуться). Это важный геймплейный инвариант.

### 5.3. Буст (если добавлять — Phase 2, опционально)

Буст делает жёсткий предел скорости не таким «стеклянным» и даёт тактический ресурс; без него V2 тоже
полноценна. Рекомендуемая минимальная механика (без тепла — тепловой системы в проекте нет):

- Состояние: `BoostActive` (булев флаг из команды `SetBoostCommand(PlayerId, Sequence, bool Active)` —
  «удержание» на стороне представления или toggle), `BoostTimeRemaining`, `BoostCooldownRemaining`.
- Условия: `Fuel > 0`, `!LandingGearDeployed`, `!CargoHatchOpen`, `m < MaxMass`, `CooldownRemaining <= 0`,
  не в суперкруизе/доке; в FA OFF и FA ON работает одинаково (в FA ON поднимает `V_cap` до `V_boost` и
  добавляет ускорение вдоль носа к `s_des`/тяге, в FA OFF — силу/импульс вдоль носа).
- Параметры: `BoostSpeedFactor = 1.6` (`V_boost = 1.6·V_cap`: 6.4 SU/с при 4 пипсах/100 массы);
  `BoostThrustFactor = 2.0` (доп. сила `F_boost = F_opt·BoostThrustFactor·eff(m)·Deploy...` вдоль носа,
  расход `ṁ += F_boost/v_e`; при 4 пипсах и m=100 это `a_boost = 1.0 SU/с²` поверх обычной тяги);
  `BoostDurationMax = 2.0 с` (пока держишь — тратится, не более 2 с подряд); `BoostCooldown = 4.0 с`
  после отпускания/исчерпания. Альтернатива «импульс»: мгновенный прирост скорости `Δv_boost = 2.0 SU/с`
  вдоль носа за 2 с (то же самое по сути, но без отдельного поля силы).
- После окончания буста `V_limit` возвращается к `V_cap`, и `EnforceSpeedCap` (§3.3 п.4) плавно гасит
  оверспид с `OverspeedDecel = 0.5 SU/с²` — с 6.4 до 4.0 за 4.8 с; вектор сохраняет направление.
- Топливо: буст жжёт топливо как тяга (доп. расход), поэтому после буста `m` падает, `eff`/`RemainingDeltaV`
  пересчитываются; если топливо кончилось — буст выключается.
- Тепло/энергия: не добавлять в MVP; при желании позже — `Heat` 0..1 растёт на бусте, остывает линейно,
  при 1 буст блокируется (чисто детерминированная линейная модель), но это отдельная система.

---

## 6. Внешние конфигурации: шасси, грузовой отсек/scoop

**Флаги состояния V2:** `LandingGearDeployed` (bool, default false), `CargoHatchOpen` (bool, default false;
он же «scoop deployed» — в проекте нет отдельной механики сбора груза, поэтому один флаг). Команды:
`SetLandingGearCommand(PlayerId, Sequence, bool Deployed)`,
`SetCargoHatchCommand(PlayerId, Sequence, bool Open)`; в LEGACY — no-op. Свойства читаются в `CaptureSnapshot`
при v5.

**Множители (перемножаются, применяются в формулах §2.3/§4/§5):**

| Состояние | `DeploySpeedFactor` | `DeployThrustFactor` | `DeployAgilityFactor` | Буст | Суперкруиз/прыжок |
|---|---:|---:|---:|---|---|
| Шасси выпущено | 0.85 | 0.85 | 0.85 | запрещён | запрещены (или авто-уборка — см. ниже) |
| Грузовой отсек открыт | 0.90 | 0.90 | 0.90 | запрещён | запрещены |
| Оба | 0.765 | 0.765 | 0.765 | запрещён | запрещены |

Числа подобраны как умеренный штраф (в духе «−15 % / −10 %»), действуют на `V_cap`, силы/расход, моменты RCS
и `ω_cap`. Они **не** действуют на суперкруиз (в нём эти множители не используются, но включить его с
выпущенными шасси нельзя) и не действуют на «чистую физику» — это осознанные gameplay-множители тяговых
модулей (владелец: «выпущенные шасси или открытый грузовой отсек напрямую снижают доступную тягу и предел
boost-скорости»).

**Хуки в `WorldSimulation`:**
- `Apply(SetLandingGearCommand)`, `Apply(SetCargoHatchCommand)` — меняют флаги; в доке/на посадке можно
  разрешать/запрещать (например, в `DockedStation` шасси убрано принудительно, `DockedBodyIndex >= 0` —
  выпущено; при отстыковке/взлёте — по умолчанию убрано/убрано после отрыва).
- `ApplySupercruise`: добавить условие `!LandingGearDeployed && !CargoHatchOpen` (как отказ, по аналогии с
  существующими проверками; тест на отказ).
- `ApplyJump`: то же условие (или шасси должно быть убрано); в `landing-plan.md` прыжок и так запрещён в
  доке/на планете.
- `ApplyMove` (отстыковка от станции/планеты): при старте с планеты шасси выпущено; после отрыва игрок
  убирает его клавишей `L` (или автоматически через `TakeOffCommand` — см. ниже).
- **Связь с `landing-plan.md` (design-only):** в плане посадки `DockCommand` запускает `AdvanceLanding`
  (Descent 2.0 с → Entry 2.0 → Descent 2.5 → Touchdown 1.5); в V2-хуках:
  - в начале `Descent` (или при первом тике `ApplyDock` landing) ставить `LandingGearDeployed = true`;
  - на протяжении `Descent`/`Landed`/`Takeoff` физика V2 не интегрируется (идёт рельс посадки), штрафы не
    важны, но флаг виден в HUD/снимке;
  - в `CompleteTakeOff` (выход на `40R`) ставить `LandingGearDeployed = false` (или оставлять true до
    первого `SetLandingGearCommand(false)` — лучше автоматически убирать в конце `Exit`, чтобы не
    заставлять игрока помнить о клавише; в `Landed` флаг true);
  - если позже появится ручной финальный участок посадки — при выпущенных шасси V2-штрафы применяются
    автоматически (тяга/предел скорости ниже, что и нужно для аккуратного снижения);
  - `TakeOffCommand` требует `Landed` (флаг шасси уже true) — без изменений.
  - `DockCommand` в `landing-plan` не проверяет скорость/угол; если появится «сложный режим», проверка
    `!CargoHatchOpen` и `LandingGearDeployed` для касания — естественный хук.
- **Грузовой отсек/scoop:** открытие запрещает буст/суперкруиз/прыжок, снижает тягу/скорость на 10 %;
  в будущем при открытом отсеке рядом с грузом/обломками можно добавить детерминированный сбор (не в этой
  задаче). При `SetCurrentSystem`/`ResetKinematics` флаги сбрасывать: `LandingGearDeployed = false`,
  `CargoHatchOpen = false`.

---

## 7. Семантика суперкруиза и гиперпрыжка

**Суперкруиз — искривление пространства, не СТО.** В нашей шкале (даже в условной SU) 200 SU/с — это
сверхсветовая эффективная скорость: при варианте B `1 SU = 1 млн км`, `c = 0.3 SU/с`, то есть 200 SU/с
≈ 667 c. Формулы СТО (лоренц-фактор `γ = 1/√(1 − v²/c²)`, замедление времени, релятивистское сокращение,
«релятивистский рост массы») к `v > c` неприменимы (γ мнимое), а «релятивистская масса» — устаревшая
концепция; инвариантная масса корабля не меняется. В модели искривления (варп-пузырь/Алькубьерре-подобная
абстракция) корабль покоится в собственном пузыре, а пространство перед ним сжимается/расширяется:
- **Нет замедления времени:** `SimTime` идёт 1:1, тики 1/60, бортовой ПК/топливо/рынок видят обычное
  время; для пилота и внешнего наблюдателя в игре время одно (у нас нет второго «внешнего» наблюдателя).
- **Нет роста массы/замедления реакций:** `mass` в суперкруизе не используется; ускорение/торможение —
  эффективные `SupercruiseAcceleration = 40 SU/с²`, `SupercruiseMaxSpeed = 200`; топливо —
  `SupercruiseFuelRate = 0.05 массы/с`. Это уже реализовано и покрыто `ScalePhysicsTests` — **не менять**.
- **Нет гравитации/инерции/6DOF-сил:** суперкруиз переопределяет поступательное движение (скорость вдоль
  носа, локальный фрейм сброшен, governor/лимитер не действуют, кроме автосброса на 16-SU конверте/нуле
  топлива); вращение продолжает интегрироваться (можно осматриваться/доворачивать нос — скорость следует
  за носом). Тяга V2/FA/пипсы/масса/деплой в суперкруизе не применяются.
- **Доплер:** физически релятивистский Доплер для варп-пузыря не определён; в игре допустим только
  **косметический** эффект в шейдерах/HUD (например, лёгкий синий сдвиг звёзд впереди и «растяжение» пыли
  при `Supercruise = true`); на симуляцию/детерминизм не влияет, `SimTime`-независимые визуальные
  параметры — в представлении. В `black_hole.gdshader` Доплера сейчас нет (`docs/cosmos-study-physics.md`).
- **Взаимодействие с V2:** включение суперкруиза — только при `FlightAssistEnabled == true` (иначе отказ),
  `!LandingGearDeployed`, `!CargoHatchOpen`, `Fuel > 0`, не в доке/посадке, вне 16-SU конверта
  (`SpeedLimitAt(x, t, profile.MaxSpeed) >= profile.MaxSpeed`, где `profile.MaxSpeed = 4.0` — базовый, не
  `V_cap(p)`); при входе `_supercruiseSpeed = |v_rel|`? Сейчас `_supercruiseSpeed = _speed` (скаляр вдоль
  носа). В V2 при входе брать проекцию `max(0, dot(v_rel, nose))`, но для совместимости с текущими тестами
  можно оставить `_speed` (в FA ON v_rel ≈ nose·_speed). При выходе/автосбросе: `SupercruiseActive = false`,
  `_speed = min(_supercruiseSpeed, V_cap)` (или `min(..., profile.MaxSpeed)` — см. ниже), `v_rel = nose·_speed`,
  `s_des = _speed`, `Velocity` = относительная скорость фрейма; локальный фрейм сбрасывается как сейчас.
  **Важно для golden/тестов:** существующие `ScalePhysicsTests` проверяют `min(scSpeed, MaxSpeed=4.0)` на
  выходе из суперкруиза; в V2 при `p=4, m≤opt, без деплоя V_cap = 4.0` — совпадает; при иных пипсах
  использовать `min(scSpeed, V_cap)` (или всегда `profile.MaxSpeed` — проще и предсказуемее, зафиксировать
  в тесте V2).
- **Гиперпрыжок:** `JumpCommand` — «прокол»/сворачивание пространства через ЧД: мгновенный переход в
  другую систему, стоимость `0.25·MaxFuel`, исход `BlackHoleTravel.ComputeJump` детерминирован. Никаких
  релятивистских эффектов/замедления времени; топливо списывается один раз, масса после прыжка меньше на
  стоимость (в V2 это влияет на следующий полёт: `m` падает → `eff`/`RemainingDeltaV` пересчитываются).
  После прыжка `SetCurrentSystem` сбрасывает скорость/ориентацию/суперкруиз/флаги деплоя/локальный фрейм;
  `s_des = 0`, `Boost* = 0`, `EngPips` можно сохранить (или сбросить в 4 — зафиксировать; рекомендация:
  сохранять пипсы между системами, они часть лоадаута). Прыжок доступен в FA ON и OFF (если не в доке/на
  планете, `Fuel >= cost`, `!LandingGearDeployed`, `!CargoHatchOpen`).
- **HUD-косметика (опционально):** отдельная шкала/индикатор «СУПЕРКРУИЗ», варп-оверлей на входе/выходе
  (существующий `WarpOverlay`), в шейдерах — растяжение звёзд/пыли; всё это представление, не ядро.

---

## 8. Golden/replay, API, тесты, роадмап, бюджеты, риски

### 8.1. Как внедрить, не сломав golden v4 (и когда осознанно перейти на v5)

**Факты:** golden `e8b1b987…` фиксирует `darkspace-snapshot-v4` и все поля снимка; любое новое свойство
`SimulationSnapshot` меняет JSON → hash даже для старого сценария. `SnapshotDigest` округляет до 6 знаков;
ядро — `double` c `Math.Sqrt/Exp/Sin/Cos/Log`. `ScalePhysicsTests.Digest_V4_DependsOnSupercruiseField`
проверяет `FormatVersion == "darkspace-snapshot-v4"` — при v5 этот тест нужно осознанно обновить.

**Стратегия (двухдорожечная, как в `docs/cosmos-study-physics.md` §2.7):**

1. **Legacy-путь по умолчанию (Phase 1–2):**
   - `public FlightModelKind FlightModel { get; set; } = FlightModelKind.Legacy` в `WorldSimulation`
     (`Legacy` = весь текущий код без изменений; `RigidBodyV2` = новый интегратор/контроллеры).
   - `SimulationSnapshot` **не менять** до переключения default. V2 хранит FA/пипсы/девплой/буст в
     `WorldSimulation` и отдаёт наружу свойствами (для тестов/UI локального хоста); существующие поля снимка
     (`Position, Velocity, Speed, Orientation, AngularVelocity, GForce, Thrust, Rotation, Fuel, ShipMass,
     RemainingDeltaV, Supercruise`) в V2 заполняются из нового состояния корректно, поэтому V2 можно
     тестировать через `CaptureSnapshot()` и `SnapshotDigest.Compute` без смены схемы.
   - `SimulationReplay.Run` получает опциональный параметр `FlightModelKind flightModel = Legacy` (в конец
     сигнатуры, с default) — старые вызовы и golden-тест не меняются. V2-реплеи вызывают с явным флагом.
   - Команды `SetFlightAssist/SetEngPower/SetBoost/SetLandingGear/SetCargoHatch` добавляются в
     `CommandType` (в конец enum) и `CommandCodec` (новые `case`, старые JSON без изменений); в Legacy они
     безопасно игнорируются.
   - `ShipPhysicsProfile`: новые данные — init-only свойство `RigidBody` (или поля в `RigidBodyProfile`),
     позиционные параметры и `Default` не трогаем; `Validate()` проверяет новые поля, только если они есть.
   - LEGACY-тесты (`FlightModelTests`, `ScalePhysicsTests`, `PhysicsLawsTests`, golden, `CommandCodecTests`)
     должны остаться зелёными без правок ожиданий.
2. **Осознанный переход default → V2 (после тюнинга/плейтеста):**
   - `SnapshotDigest.FormatVersion = "darkspace-snapshot-v5"`; в конец `SimulationSnapshot` добавить поля
     (порядок не важен для digest — ключи сортируются, но порядок важен для позиционного конструктора и
     `with`; добавлять в конец с дефолтами нельзя в positional record без изменения сигнатуры — поэтому
     либо добавить в конец и обновить все конструкторы (их мало: `CaptureSnapshot` и тесты через `with`),
     либо перейти на init-свойства; рекомендую добавить в конец позиционно и поправить `CaptureSnapshot`):
     `FlightModelKind FlightModel`, `bool FlightAssist`, `int EngPips`, `bool BoostActive`,
     `double BoostCooldownRemaining`, `bool LandingGearDeployed`, `bool CargoHatchOpen`
     (при желании `double Overspeed`/`double DriftAngle` — вычисляемые, лучше не дублировать).
   - `SimulationReplayTests`: сохранить старый legacy-сценарий как `LegacyFlight_MatchesV4Golden` (явно
     `FlightModel = Legacy`), новый `V2`-сценарий (те же или новые команды + FA toggle/пипсы/буст) с
     **новым литеральным hash**, посчитанным вручную и проверенным по состояниям (позиция/скорость/
     топливо/масса/угол/ПК), а не «подогнанным» под вывод. Если default V2 меняет смысл
     `EliteFlight_MatchesReviewedGolden` — обновить его имя/комментарий/документ `simulation-replay.md`,
     `MEMORY.md`.
   - `ScalePhysicsTests`: тесты суперкруиза/лимитера/локального фрейма перевести на V2-ожидания только
     там, где меняется поведение (например, расход/топливо при V2; сам суперкруиз не меняется).
   - Старый golden v4 остаётся в тестах как регрессия Legacy-пути, пока Legacy-код существует.

**Правила детерминированной арифметики V2:**
- Только `double` и операции `+ − × ÷`, сравнения, `Math.Sqrt`, `Math.Abs`, `Math.Min/Max`, `Math.Clamp`;
  без `System.Random`, `DateTime`, `Stopwatch`, `Guid`, `Dictionary` итерации в горячем контуре, LINQ.
- Квадраты писать `x * x`, а не `Math.Pow(x, 2)`; избегать `Math.Pow` с дробными/переменными степенями;
  `Math.Exp` в V2 не нужен (deadbeat-контроллеры и линейные формулы); если понадобится — только как в
  существующем коде (digest округляет до 1e-6).
- `Quaternion` exp-интеграция использует `Math.Sin/Cos` (уже используются в ядре); при желании можно
  заменить на полиномиальную аппроксимацию 4-й степени для полной независимости от libm — но это меняет
  биты; проще оставить `Sin/Cos` и полагаться на допуск digest, как сейчас с орбитами.
- Никаких `float`/`MathF` в ядре; не использовать `Vector3` Godot; `FusedMultiplyAdd` не вызывать.
- Порядок операций в контроллерах фиксирован (не менять без пересмотра golden); все ветвления —
  детерминированные (без зависимости от культуры/хэш-кодов).
- Fixed-point/`decimal` не вводим: существующее ядро и тесты на `double`, переход сломал бы всё и не дал бы
  выигрыша при текущем digest-подходе.

### 8.2. API / структуры (эскиз C# 12, namespace `DarkSpace.Core.Systems.Physics`)

```csharp
// ---- Перечисления/простые структуры ----
public enum FlightModelKind { Legacy = 0, RigidBodyV2 = 1 }
public enum HullShapeKind { Box = 0, Wedge = 1 }

/// <summary>Геометрия корпуса для удельных моментов инерции (ед. длины).</summary>
public readonly record struct HullGeometry(double Length, double Width, double Height, HullShapeKind Shape = HullShapeKind.Wedge)
{
    /// <summary>Удельные моменты инерции (pitch/roll/yaw) на единицу массы, ед².</summary>
    public (double Pitch, double Roll, double Yaw) UnitInertia()
    {
        double l2 = Length * Length, w2 = Width * Width, h2 = Height * Height;
        return Shape == HullShapeKind.Box
            ? ((l2 + h2) / 12.0, (w2 + h2) / 12.0, (l2 + w2) / 12.0)
            : ((l2 / 18.0) + (h2 / 12.0), (w2 / 24.0) + (h2 / 12.0), (l2 / 18.0) + (w2 / 24.0));
    }
}

/// <summary>Тензор инерции (диагональ в осях корпуса) и полная масса.</summary>
public readonly record struct MassProperties(double Mass, double InertiaPitch, double InertiaYaw, double InertiaRoll)
{
    public static MassProperties From(double mass, in HullGeometry geometry) { ... }
    public Vector3D WorldInertia(in Vector3D omegaBody) => ...; // I·ω_body (в осях Right, Up, Forward)
}

/// <summary>Кривая эффективности тяговых модулей по массе.</summary>
public readonly record struct ThrusterCurve(double OptMass = 100.0, double MaxMass = 150.0)
{
    public double Efficiency(double mass) =>
        mass <= 0.0 || mass > MaxMass ? 0.0
        : mass < OptMass ? mass / OptMass
        : 1.0 - Square((mass - OptMass) / (MaxMass - OptMass));
    public double SpeedFactor(double mass) => mass <= OptMass ? 1.0 : Efficiency(mass);
    private static double Square(double x) => x * x;
}

/// <summary>Базовые характеристики корпуса при 0 и 4 ENG-пипсах.</summary>
public readonly record struct HullFlightTable(
    double MaxSpeed0, double MaxSpeed4,
    double PitchAccel0, double PitchAccel4,
    double RollAccel0, double RollAccel4,
    double YawAccel0, double YawAccel4,
    double MaxAngularRate0, double MaxAngularRate4,
    double ThrustFactor0, double ThrustFactor4,
    double BoostSpeedFactor = 1.6)
{
    public double MaxSpeed(int pips) => Lerp(MaxSpeed0, MaxSpeed4, pips);
    public double PitchAccel(int pips) => Lerp(PitchAccel0, PitchAccel4, pips);
    // ... RollAccel, YawAccel, MaxAngularRate, ThrustFactor аналогично
    private static double Lerp(double a, double b, int pips) => a + (b - a) * (pips / 4.0);
}

/// <summary>Производные/штрафы деплоя.</summary>
public readonly record struct DeployProfile(double SpeedFactor = 0.85, double ThrustFactor = 0.85, double AgilityFactor = 0.85);

/// <summary>Все параметры V2 для корпуса.</summary>
public sealed record RigidBodyProfile(
    HullGeometry Geometry,
    ThrusterCurve Curve,
    HullFlightTable Table,
    DeployProfile LandingGear,
    DeployProfile CargoHatch,
    double StrafeSpeedFraction = 0.5,
    double AssistYawFactor = 0.7,
    double OverspeedDecel = 0.5,
    double BoostThrustFactor = 2.0,
    double BoostDurationMax = 2.0,
    double BoostCooldown = 4.0)
{
    public static RigidBodyProfile Default => new(
        new HullGeometry(8.0, 5.0, 1.5, HullShapeKind.Wedge),
        new ThrusterCurve(100.0, 150.0),
        new HullFlightTable(
            MaxSpeed0: 2.4, MaxSpeed4: 4.0,
            PitchAccel0: 3.0, PitchAccel4: 5.0,
            RollAccel0: 2.7, RollAccel4: 4.5,
            YawAccel0: 1.05, YawAccel4: 1.75,
            MaxAngularRate0: 1.2, MaxAngularRate4: 1.8,
            ThrustFactor0: 0.5, ThrustFactor4: 1.0),
        LandingGear: new DeployProfile(0.85, 0.85, 0.85),
        CargoHatch: new DeployProfile(0.90, 0.90, 0.90));
}
```

В `ShipPhysicsProfile` добавить init-only свойство `public RigidBodyProfile? RigidBody { get; init; }`
(предпочтительно не позиционный параметр), `Default` его заполняет `RigidBodyProfile.Default`; `Validate()`
вызывает `RigidBody.Validate()` (положительные размеры, `OptMass > 0`, `MaxMass > OptMass`, таблицы
неотрицательны, доли 0..1 и т.п.).

**Новые файлы ядра (Phase 1–2):**
- `src/Core/Systems/Physics/RigidBodyProfile.cs` (+ `HullGeometry`, `ThrusterCurve`, `HullFlightTable`,
  `DeployProfile`, `MassProperties`) — чистые формулы.
- `src/Core/Systems/Physics/RigidBodyDynamics.cs` — `RigidBodyState`, шаг интегратора, `IntegrateOrientationBody`,
  `EnforceSpeedCap`, `ApplyAngularRateLimit`.
- `src/Core/Systems/Physics/FlightAssistController.cs` — `ComputeAssistedThrust`, `ComputeAssistedTorque`,
  `ComputeDirectThrust`, `ComputeDirectTorque`, `ComputeAutoAlign`.
- `src/Core/Simulation/SetFlightAssistCommand.cs`, `SetEngPowerCommand.cs`, `SetBoostCommand.cs`,
  `SetLandingGearCommand.cs`, `SetCargoHatchCommand.cs` (как `SetSupercruiseCommand.cs`), ветки в
  `CommandType`/`CommandCodec`.
- `WorldSimulation`: сделать `partial` (без изменения поведения), V2-поля и `IntegratePhysicsV2` вынести в
  `WorldSimulation.FlightV2.cs`; в `Advance`/`Apply` — ветвление по `FlightModel == RigidBodyV2`.
  Публичные свойства V2: `FlightAssistEnabled`, `EngPips`, `BoostActive`, `LandingGearDeployed`,
  `CargoHatchOpen`, `ArmorMass`, `CargoMass`, `ShipInertia`, `EffectiveMaxSpeed`, `ThrustEfficiency`.
- `SystemFlightView`/`ShipHud` (Phase 3): новые клавиши/команды, HUD-поля, сброс в `ReleaseFlightControls`.
- `SimulationReplay`: опциональный `FlightModelKind flightModel = Legacy` и `bool flightAssist = true` в
  конце сигнатуры (или `ReplayOptions`), чтобы не ломать вызовы.

### 8.3. Тесты (unit, xUnit; без запуска движка)

Ориентир: сейчас в проекте 500 unit + 13 integration (по `MEMORY.md`); V2 добавляет ~45–60 unit-тестов и
2–4 интеграционных/replay-теста. Группы:

1. **Инерция/масса:** box-формулы (сравнение с ручным расчётом), wedge-формулы, `I_yaw > I_pitch` для
   плоского клина, `I_roll` минимальна, масштабирование с массой, `eff` в узлах 50/100/150, непрерывность
   в `optMass`, монотонность выше `optMass`, нулевая производная справа в `optMass` (численно), `eff=0`
   при `m>maxMass`, `Validate()` бросает на `MaxMass <= OptMass`.
2. **Твёрдое тело:** свободное вращение с `τ=0`, диагональный тензор, асимметричный корпус — сохранение
   `|L_world|` (допуск, напр. < 1 % за 600 тиков при умеренном ω, и уменьшение дрейфа при `dt/2`);
   гироскопический член даёт ожидаемую прецессию (знак/частота для малого возмущения); постоянный момент
   `τ` → `ω = (τ/I)t` (сравнение с аналитикой, допуск на полунеявный Эйлер); кламп `ω_cap` по осям;
   `Quaternion.IntegrateBody` — норма 100 000 шагов < 1e-12, поворот на 90° вокруг оси; детерминизм
   (два прогона совпадают бит-в-бит).
3. **Тяга/Циолковский V2:** `m ≤ optMass` — `a = F_opt/opt` const, экспоненциальный расход, численное
   интегрирование до сухой массы даёт `Δv = 41.5888 ± 1e-3` (сравнение с `Astro.RocketDeltaV`); наклон
   выше `optMass` (−30 % при m=120); `m ≥ maxMass` — `F=0`, топливо не тратится; `RemainingDeltaV`;
   `Elite_Velocity...` V2-аналоги.
4. **FA ON:** из состояния покоя `s_des` за один тик даёт скорость `≤ a_max·dt`; при достаточном бюджете
   скорость за тик достигает уставки (deadbeat, сравнение с `Δv/dt`); отпущенный throttle держит `s_des`;
   `AutoBrake` гасит до нуля; боковой снос гасится за `O(|v_lat|/(a_lat)·...)` (аналитика/предел); при
   перегрузке по латеральной оси насыщение и остаточный снос; авто-выравнивание носа: без стика угол
   `θ→0` без перерегулирования, при 180° — детерминированный разворот, при `|v|<0.05` не вращает; yaw-фактор
   0.7 в FA ON; переключение FA ON↔OFF без скачка `v`/`ω`, `s_des` инициализируется проекцией скорости.
5. **FA OFF:** без тяги/моментов `v` и `L` сохраняются; вращение не меняет `v`; тяга вбок создаёт снос,
   который сохраняется после отпускания; жёсткий предел: разгон тягой не превышает `V_cap`; после
   искусственного оверспида (или буста) `|v|` убывает линейно с `OverspeedDecel` до `V_cap` (проверить
   промежуточные значения и время 4.8 с для 6.4→4.0), направление не меняется; топливо жжётся по
   `Σ|F|/v_e`.
6. **Пипсы:** `HullFlightTable` интерполяция 0..4 (точные значения в узлах и середине), `p=0..4` монотонно
   влияют на `V_cap`, `a`, `α`, `ω_cap`; `SetEngPowerCommand` вне диапазона игнорируется; пипсы не меняют
   суперкруиз; смена пипсов в V2 меняет hash/состояние, в Legacy — нет.
7. **Деплой/лоадаут:** шасси/отсек множители на `V_cap/тягу/α/буст`; запрет суперкруиза/прыжка/буста;
   `DockCommand`-хук (когда landing-plan будет реализован) ставит/снимает шасси; перегруз > maxMass блокирует
   тягу/моменты и `ApplyBuy` не даёт перегрузить; `JumpCommand` уменьшает массу на 0.25·MaxFuel.
8. **Буст:** включает `V_boost`, длится не более `BoostDurationMax`, затем кулдаун; расход топлива растёт;
   после отпускания оверспид тает; при нуле топлива/шасси/отсеке недоступен.
9. **Команды/кодек:** round-trip JSON для 5 новых команд; старые команды байт-в-байт как раньше;
   `CommandType` значения не смещены; `CommandCodecTests` дополнить.
10. **Golden/детерминизм:** `LegacyFlight_MatchesReviewedGolden` (старый hash) зелёный без изменений;
    V2 replay дважды + через `CommandCodec` совпадает; V2 vs Legacy hash различаются; `Digest` чувствителен
    к `FlightAssist/EngPips/BoostActive/LandingGearDeployed/CargoHatchOpen` (после v5); `SnapshotDigest`
    по-прежнему отклоняет NaN/Inf; `MessageCodec` round-trip.
11. **Регрессии реализации:** локальный фрейм V2 (вход/выход без скачка скорости), суперкруиз V2
    (включение/выход/автосброс/топливо как в `ScalePhysicsTests`), `GForce` V2 (центробежный член с мировым
    ω, thrust-only собственное ускорение), `InitializeShip`/`SetCurrentSystem` сбрасывают V2-состояние.

### 8.4. Поэтапный роадмап

| Фаза | Содержание | Файлы | Критерий готовности |
|---|---|---|---|
| **Phase 0 (этот док)** | Аудит + дизайн; код не трогается | только `docs/flight-model-dynamics.md` | согласование с владельцем чисел/ощущений (особенно §3.2 C) |
| **Phase 1 (M): 6DOF-ядро + FA toggle за флагом** | `RigidBodyProfile`/`MassProperties`/`ThrusterCurve`/`HullFlightTable` (таблица 0/4 без пипсов-команд пока можно зафиксировать p=4); `RigidBodyDynamics`; `FlightAssistController` (FA ON/OFF); `WorldSimulation.FlightV2` для `EliteAligned` + `SetFlightAssistCommand`; локальный фрейм/суперкруиз/док-хуки без изменений семантики; LEGACY default; тесты 1–5, 9 (FA), 10 (Legacy golden), 11 | новые файлы + `WorldSimulation` (partial) + enum/property + команда | сборка 0/0; все старые 500+13 тестов зелёные; V2-тесты зелёные; golden v4 не изменён; новый V2 replay детерминирован (свой hash ещё не «золотой») |
| **Phase 2 (M): масса, ENG-пипсы, буст** | `SetEngPowerCommand` + интерполяция таблицы; лоадаут `ArmorMass/CargoMass`, кривая массы во всех формулах; `SetBoostCommand` + оверспид/кулдаун; тесты 2–8; опционально авто-торможение | + команды/лоадаут, `WorldSimulation.FlightV2` | V2-тесты массы/пипсов/буста; `Legacy` не затронут; балансные числа проверены replays |
| **Phase 3 (M–L): деплой, HUD, посадка, тюнинг** | `SetLandingGear/SetCargoHatch` + штрафы + запреты SC/jump; HUD: FA/ENG/boost/шасси/overspeed/prograde-retrograde (нужны поля снимка); клавиши/геймпад в `SystemFlightView`; интеграция с `landing-plan.md` (хуки `AdvanceLanding`/`CompleteTakeOff`/`DockCommand`); тюнинг таблиц/FA по плейтесту; при желании G-лимитер | UI/представление, `WorldSimulation.Apply*`, будущие landing-файлы | headless smoke/полёт без ошибок; ручной плейтест ощущений; тесты 7, 11 |
| **Phase 4 (S–M): переключение default + v5** | `FlightModel` default = `RigidBodyV2`; `SnapshotDigest.FormatVersion = v5`; поля снимка; новые golden (Legacy v4 + V2 v5) вручную; обновить `docs/simulation-replay.md`, `MEMORY.md`, README/подсказки | `SimulationSnapshot`, `SnapshotDigest`, тесты, документы | все тесты зелёные на Windows/Linux CI; golden проверен вручную; Legacy-путь при желании сохранён как опция/удалён отдельным решением |

Оценка объёма: Phase 1 — ~600–900 строк Core + ~25–35 тестов; Phase 2 — ~300–500 строк + ~15–20 тестов;
Phase 3 — представление + ~10–15 тестов; Phase 4 — правки снимка/тестов/доков. Производительность: V2-шаг
добавляет ~150–250 арифметических операций и `sqrt/sin/cos` на тик на корабль — пренебрежимо на фоне
существующих многократных `OrbitalMechanics.PositionAt` с тригонометрией в `SpeedLimitAt`/`UpdatePlanets`;
аллокаций в горячем цикле нет (structs, без LINQ/словарей).

### 8.5. Риски и меры

| Риск | Почему | Мера |
|---|---|---|
| Ощущение «тяжести» в FA ON на полном ходу | физика: `a_max = 0.5`, `v·ω` до 7.2 | принять/тюнить таблицу, G-лимитер, `StrafeSpeedFraction`/латеральная тяга; governor у станции уже снижает скорость; плейтест до Phase 4 |
| Расхождение с ожиданием «FA ON = текущий EliteAligned» | текущий EliteAligned телепортирует вектор скорости | явно зафиксировать в задаче владельцу: V2 FA ON — физичный assist; если нужен прежний аркадный feel — оставить Legacy или дать настройку `AssistBlend` (не рекомендую смешивать) |
| Топливо в V2 тает экспоненциально, 83 с до сухой вместо 60 | `eff = m/opt` ниже opt + `ṁ = F/v_e` | документировать; golden V2 пересчитать вручную (45.123 вместо 45.0); `FuelCutoffMass=1e-4`; тесты на Циолковского |
| Случайное изменение golden v4 | любое поле снимка/бит в Legacy | V2 только за флагом; снимок не менять до Phase 4; `LegacyGolden` тест-страж; ручное ревью |
| Численная неустойчивость/дрейф | полунеявный Эйлер, гироскопический член, deadbeat-контроллеры | тесты сохранения L/нормы q; deadbeat монотонен; при необходимости `k_ω=14` вместо `1/dt`; фиксированный `dt` |
| Перегруз > maxMass → softlock | движок заглушен, корабль не управляется | запрет загрузки больше `MaxMass` в лоадауте/покупке; предупреждение; сброс груза |
| Зависимость от ещё не реализованного `landing-plan.md` | он design-only | хуки оформить как отдельные методы/флаги; в Phase 3 подключать по мере реализации; тесты на флаги без landing-классов |
| Кроссплатформенный hash V2 | `Sin/Cos` в exp-интеграции | digest v5 с округлением 1e-6; запрет `Math.Pow`/`Exp` в V2; CI Linux/Windows |
| Разрастание объёма | соблазн сделать «полный Elite» | см. §8.6; фазы и бюджеты |

### 8.6. Чего НЕ делать

- Не воспроизводить полный Elite Dangerous: детальные модули силовой установки/распределителя, тепло,
  щиты, оружие, лимпеты, инженерию, полные таблицы массы/пипсов всех корпусов — только минимальные
  механики из этой задачи.
- Не моделировать реалистичные струи/выхлоп/частицы тяги и не считать импульс выброшенного рабочего тела
  (нет физики газов/коллизий); наша «нереактивность» — в том, что выхлоп не взаимодействует с миром, а
  топливо/Δv — игровая бухгалтерия главного двигателя.
- Не вводить СТО/ОТО для полёта (замедление времени, рост массы, Доплер как механику): суперкруиз — варп-
  абстракция; Доплер — только косметика шейдеров, если вообще нужен.
- Не делать полноценные 3D-коллизии/посадку на рельеф/атмосферу в рамках V2 (это `landing-plan.md`, Phase C).
- Не считать силы по каждой точке крепления двигателя, не вводить недиагональный тензор инерции/смещение ЦМ
  в MVP (только диагональ в осях корпуса; Гюйгенс–Штейнер — задел).
- Не переводить ядро на fixed-point/`decimal`/float и не тащить `Math.Exp`/`Math.Pow`/LINQ/словари в
  горячий контур; не использовать `System.Random`.
- Не менять LEGACY-код/снимок/golden «заодно»; не обновлять литеральный hash автоматически; не смешивать
  старую кинематику `EliteAligned` с новым интегратором в одном режиме (два явных пути: Legacy / V2).
- Не переносить сглаживание ввода (`ThrustResponse=9`, затухание `_mouseRotation`) в ядро — это
  представление; в ядро идут готовые команды/тики.

---

## 9. Согласование с Pioneer и нашим Δv/топливом

| Идея Pioneer (`docs/ref-pioneer-flight.md`) | Как используем в V2 |
|---|---|
| `AIMatchVel`/`AIChangeVelBy`, deadbeat-подбор тяги под целевую скорость | FA ON, §3.2 A: `a_req = clamp(k_v·Δv_body, −a_max, +a_max)`; `k_v=1/dt` — за один тик при достаточной тяге; насыщение по осям; feed-forward `a_ext` задел |
| `AIMatchAngVelObjSpace` (deadbeat по ω) | FA ON, §3.2 B: `α_cmd = clamp(k_ω·(ω_des − ω_body), ±α_avail)` |
| `AIFaceDirection` (`ω* = min(0.95√(2αθ), θ/(2dt))`) | FA ON авто-выравнивание носа на `v` при отпущенном стике (коэффициент 0.9) |
| `FIXSPEED`/`FlightAssist` (желаемая скорость + компенсация внешних сил) | FA ON уставка `v_des_body` + feed-forward; без follow-target в MVP |
| `LimitActualSpeed` (предиктивный лимитер, тяга не разгоняет за предел) | `EnforceSpeedCap` §3.3 п.4: подавление радиальной тяги за `V_limit` |
| `linAccelerationCap` (потолок ускорения) | роль потолка играет кривая массы `eff(m)` выше `optMass` (и `MaxMass`, где тяга 0) |
| `killrot`, торможение нулевой скорости, `calc_ivel` | задел Phase 3: клавиша/команда killrot = FA ON c `ω_des=0`; авто-торможение `AutoBrake`; `calc_ivel` — для будущего автопилота/подхода |
| Топливо/резерв/Циолковский Pioneer (`Δv_fuel`, `FuelReserve`) | у нас свой точный `Δv = v_e·ln(m0/mf)`, `ṁ = F/v_e`; V2 сохраняет его при кривой массы; резерв топлива для автопилота — отдельная будущая задача |
| Масса/инерция (сфера `2/5 m r²` у Pioneer) | заменяем на box/wedge-диагональ из геометрии корпуса (pitch/yaw/roll разные, yaw > pitch) |
| Атмосфера/шейдеры/фреймы/ускорение времени | не переносим (см. `docs/ref-pioneer-flight.md` §6); локальный фрейм — наш существующий |

Наш Δv/топливо: `Thrust 50`, `v_e 60`, `m₀ 100 → Δv 41.5888`, номинальный расход 0.8333/с; V2 меняет
только **темп** расхода (экспоненциальный ниже `optMass`, замедленный выше) и сохраняет интегральный
`Δv`; `SupercruiseFuelRate 0.05` и `JumpFuelFraction 0.25` не меняются. GPL-код Pioneer не копируется —
формулы переписаны своими словами/в наших типах.

---

*Документ создан как единственное изменение (design-only). Следующий шаг — согласование с владельцем
ключевых чисел §3.2 C (ощущение FA ON на полном ходу) и §5 (кривая массы/optMass/maxMass), затем Phase 1
за флагом `RigidBodyV2` без изменения default и golden v4.*
