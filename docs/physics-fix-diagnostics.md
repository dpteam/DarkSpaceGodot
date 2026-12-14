# Диагностика дёрганья/рывков в полёте и проект исправления

**Дата:** 2026-12-14
**Статус:** только анализ и проект; продакшн-код, тесты, шейдеры, конфиги и чужие документы не изменялись.
**Область:** `SystemFlightView._Process`, `WorldSimulation` (чтение), `OrbitalMechanics`/`StarSystemModel`,
`GameServer`/`GameClient`/`LoopbackTransport`/`MessageCodec`, `Quaternion.Integrate`, `ShipHud`, `SystemMapOverlay`.
**Жалоба владельца (часть, относящаяся к этой задаче):** «всё дёргается когда летаю… неиграбельно».
Масштаб/орбиты/коллизии/посадка и проверка формул — у других агентов.

---

## 0. TL;DR

Дёрганье — не одна причина, а сумма четырёх независимых, и каждая подтверждена кодом и замерами:

| № | Причина | Тип | Вклад | Где |
|---:|---|---|---|---|
| 1 | **Нет интерполяции между фиксированными тиками 1/60**: каждый кадр рисуется ровно последний снимок сервера, `alpha = _accumulator / FixedDelta` вычисляется, но не используется | Симуляционный judder на любом FPS ≠ 60: на 30 — шаги по 2 тика, на 75 — 20 % кадров-дублей, на 120 — 50 % дублей, на 144 — 58 % дублей, на RDP ~31.4 fps — 2 тика/кадр с каждой ~11-й кадровой «половинкой» (1 тик) | **P0 — главная** | `SystemFlightView.cs:592-611`, `948-980`, `983-1007` |
| 2 | **Трансляционная «микродрожь» камеры** `shake = |ω|·0.006 + speedFraction·0.01` SU в `basis.X/Y` каждый кадр: до **0.0153 SU** в замере (и до ~0.029 SU на полном ходу + развороте) | Постоянное колебание ~5 Гц в 2–7 раз больше радиуса станции/планеты; при 0.06 SU от станции — ~10° болтанки | **P0 — главная** | `SystemFlightView.cs:996-1005` |
| 3 | **Ввод (мышь/тяга) сглаживается по кадровому `delta`, а потребляется тиками**: затухание `_mouseRotation *= exp(-10·delta)` и `_thrustLevel` — на кадр; команда живёт до следующего изменения; при 0 тиков/кадр затухание идёт без применения, при 2 тиках/кадр одно значение держится 2 тика; импульс мыши зависит от FPS (~8–10 % и фазовый джиттер), отклик рваный | Непостоянная чувствительность/латентность, «ступеньки» прицела | **P1** | `SystemFlightView.cs:584-588`, `622-628`, `820-832`, `888-911` |
| 4 | **Аккумулятор без ограничения догоняющих тиков**: `while (_accumulator >= FixedDelta) _server.Step(...)`; хитч 133 мс → 8 тиков в одном кадре, каждый с полным JSON-циклом снимка | Телепорт-рывок после любого хитча (старт, компиляция шейдера, GC, RDP-пауза, перетаскивание окна); риск спирали смерти | **P1** | `SystemFlightView.cs:592-597`, `GameServer.cs:142-146`, `GameClient.cs:57-68` |

Дополнительно (P2): предел скорости/локальный фрейм (`UpdateLocalFrame`) меняет смысл скорости на границе (позиция непрерывна, но абсолютная скорость скачком меняется на орбитальную скорость планеты ~1.3–2.8 SU/s — разовый «пинок» при подлёте, не покадровое дёрганье); на каждый тик в loopback выполняется полный JSON encode/decode снимка с аллокациями (60 раз/с, на RDP 2 раза за кадр); пыль движется по кадровому `delta` от ступенчатого снимка, поэтому на 0-тиковых кадрах мир заморожен, а пыль летит.

**Гипотезы, которые НЕ подтвердились:** рассинхрон «планеты на `s.SimTime`, корабль на другом времени» (в снимке всё на одном конце тика); телепорт при смене локального фрейма (позиция непрерывна); потеря точности из-за `float32` (вычитание идёт в `double` до приведения); сетевая задержка loopback (доставка синхронная, задержка 0 тиков).

---

## 1. Полный тракт кадра `SystemFlightView._Process(delta)`

Файл `src/Gameplay/Ship/SystemFlightView.cs`:

1. **`551-580`** — Esc/модалки; если открыт рынок/карта/ПК/путеводитель, `HandleCommands` всё равно выполняется (`590`), но `ReleaseFlightControls` уже отправил нули.
2. **`584-588`** — затухание мыши **на кадр**: `_mouseRotation *= Math.Exp(-10.0 * delta)`, порог 0.002. `delta` — кадровый (в Godot 4 он сглаживается движком и не равен точно `1/fps`, см. §3.4).
3. **`590` → `HandleCommands(delta)` (`631-833`)**:
   - `PressedOnce`-команды (T/F/G/X/M/C/H/Tab) — раз на кадр;
   - `ReadRotation()` (`846-886`) = клавиши (`Input.IsKeyPressed`) + `_mouseRotation`, clamp ±1; при изменении шлётся `RotateCommand` (`820-825`);
   - `ReadThrust(delta)` (`888-911`) — сглаживание `_thrustLevel += (target - level) * (1 - exp(-9·delta))` **на кадр**; при изменении шлётся `MoveCommand` (`827-832`).
   - `GameClient.Send` (`GameClient.cs:41-47`) → `CommandCodec.Encode` (JSON) → `LoopbackTransport.Send` → **синхронно** `GameServer.HandleMessage` → `_simulation.Enqueue`. То есть команда, отправленная в этом кадре, попадает в очередь **до** шагов тиков этого же кадра. Задержка — 0 тиков.
4. **`592-597`** — аккумулятор:
   ```csharp
   _accumulator += delta;
   while (_accumulator >= FixedDelta) { _server.Step(FixedDelta); _accumulator -= FixedDelta; }
   ```
   `FixedDelta = 1/60` (`40`). Ограничения на число шагов нет. `_server.Step` (`GameServer.cs:100-104`): `Advance(1/60)` → `BroadcastSnapshot()` → `CaptureSnapshot()` (`WorldSimulation.cs:701-735`, копии словарей, 24 котировки рынка, снимок ПК) → `MessageCodec.EncodePayload` (Newtonsoft JSON) → `LoopbackTransport.Deliver` → `GameClient.OnMessage` (`GameClient.cs:57-68`) → `JsonConvert.DeserializeObject<SimulationSnapshot>` → `Latest = snapshot`. Всё синхронно в главном потоке внутри `_Process`.
   - За кадр выполняется `N = floor((acc + delta) / FixedDelta)` тиков: на 144 fps — 0 или 1, на 120 — 0/1, на 75 — 0/1, на 60 — 1, на 45 — 1/2, на ~31.4 fps (RDP) — 2 (иногда 1), на 30 — 2 (в разгоне 1–3).
5. **`599`** — `s = _client.Latest`. Берётся **только последний** снимок; предыдущий нигде не хранится, `alpha = _accumulator / FixedDelta` не вычисляется.
6. **`605-611`** — порядок обновления представления:
   - `_computerPanel.Snapshot = s; _mapOverlay.Snapshot = s; _mapOverlay.Model = _model;`
   - `UpdatePlanets(s)` (`944-981`): `starRelative = ToGodot(-s.Position)` (`948`); для каждой планеты `ToGodot(_model.BodyPosition(i, s.SimTime) - s.Position)` (`953`) — **вычитание в double, затем float**; `StationPosition(s.SimTime) - s.Position` (`972`); кольцо станции `Basis.Rotated(Up, 0.35·s.SimTime)` (`979`); `sun_direction` для шейдеров (`957-968`).
   - `UpdateCamera(s, delta)` (`983-1007`): `forward/up` из `s.Orientation` (`985-986`); FOV-лерп `1 - exp(-6·delta)` к цели из `s.Speed`/`s.Supercruise` (`993`); `_shakeTime += delta`; `jitter` (`996-1001`); `eye = up·0.002 + basis.X·jitter.X + basis.Y·jitter.Y`; `_camera.GlobalTransform = ...` (`1006`). Камера — прямой ребёнок корня с единичным трансформом, `GlobalTransform` == локальный, накопления нет.
   - `UpdateStardust(s, delta)` (`1022-1067`): `step = ToGodot(s.Velocity) * (float)delta` (`1035-1036`) — **кадровый delta**, скорость из ступенчатого снимка; в суперкруизе скрыт (`1025-1029`); `MultiMesh.SetInstanceTransform` 420 раз за кадр.
   - `UpdateHud(s)` (`1077-1172`): `SpeedLimitAt(s.Position, s.SimTime, ...)` (`1081`), блипы сканера по `BodyPosition(i, s.SimTime) - s.Position` и `StationPosition` (`1095-1112`), строки статуса/цели (аллокации строк каждый кадр), `_marketPanel.Snapshot = s`.
7. Вне `_Process`: `ShipHud._Process` (`ShipHud.cs:69`) и `SystemMapOverlay._Process` (`SystemMapOverlay.cs:230`) вызывают `QueueRedraw()` каждый кадр (даже скрытые); карта рисует тела на `snapshot.SimTime` (`356`) и корабль на `snapshot.Position`, точки притягиваются к пиксельной сетке (`Snap`, `366`), поэтому на карте ступеньки не так заметны.

### 1.1. Что происходит в ядре за тик (для полноты)

- `WorldSimulation.Advance` (`390-418`): применить очередь команд → `IntegratePhysics(dt)` → шаг ПК → `SimTime += dt; Tick++` → `UpdateDockedPosition` (если состыкован, `420-436`, позиция = `BodyPosition(SimTime) + _dockOffset`).
- `IntegrateRotation` (`486-525`): целевая угловая скорость `_orientation.Rotate(localCommand * MaxAngularRate)`; сглаживание `1 - exp(-TurnResponsiveness·dt)` (`514`), `TurnResponsiveness = 14`; ограничение `MaxAngularRate = 1.8` рад/с; интегрирование `_orientation.Integrate(ω, dt)` (`524`, `Quaternion.cs:104-113`: `q' = normalize(q + 0.5·(0,ω)⊗q·dt)`). То есть ориентация меняется **только на тиках**, максимум `1.8/60 = 0.03 рад = 1.719°` за тик.
- `IntegrateTranslationElite` (`532-575`): `UpdateLocalFrame(SimTime)` (`534`, `581-604`); расход топлива и разгон `_speed += throttle·SpeedAcceleration·dt` (`545`); лимитер `SpeedLimitAt` (`554-560`); `_velocity = nose·_speed`; в локальном фрейме `_frameOffset += _velocity·dt`, `_position = BodyPosition(_frameBodyIndex, SimTime + dt) + _frameOffset` (`568-569`), иначе `_position += _velocity·dt` (`573`). Позиция снимка — **на конец тика** (`SimTime + dt`), и после `SimTime += dt` (`411`) `s.SimTime` совпадает с моментом позиции. Это важно: рассинхрона внутри снимка нет.
- `IntegrateTranslationSupercruise` (`617-655`): разгон `+40·dt` до 200 (`626-631`), `_position = next` (`653`), автосброс у 16-SU конверта/нуля топлива (`637-651`).
- Тела: `StarSystemModel.BodyPosition(i, t)` = `OrbitalMechanics.PositionAt` (`24-40`: `M = M0 + 2π·t/T`, 8 итераций Ньютона `59-90`, поворот в эклиптику); `StationPosition(t)` (`124-135`) = `BodyPosition(хозяин, t) + (cos·R_орб, sin·R_orb, 0)`. Обе функции аналитически гладкие по `double` в любой момент времени — готовый источник для интерполяции без изменений ядра.

---

## 2. Подтверждённые причины с доказательствами

### 2.1. Причина №1 — рендер только последнего снимка (нет интерполяции)

Код: `SystemFlightView.cs:592-611` — остаток `_accumulator` не используется; `UpdatePlanets`/`UpdateCamera` получают `s` (последний снимок). При этом:
- позиция корабля в тике (обычный полёт 4 SU/s → **0.0667 SU/тик**; суперкруиз 200 SU/s → **3.3333 SU/тик**);
- ориентация (до **1.719°/тик**);
- тела/станция в системе корабля (на 200 SU/s — **3.333 SU/тик**, на 4 SU/s — **0.067 SU/тик**; даже «стоящий» корабль в локальном фрейме видит дрейф звезды на орбитальной скорости планеты ~1.28 SU/s = 0.021 SU/тик);
- кольцо станции (0.35 рад/с → 0.0058 рад/тик).

Всё это меняется **только в моменты тиков**, а кадры между тиками повторяют одно и то же состояние. Замеры (методика в §3) при `--fixed-fps`:

| FPS | Кадров | Тиков/кадр (гистограмма) | Паттерн тиков (начало) | Ориентация на кадр в развороте (W, установившийся режим) | Доля кадров без движения |
|---:|---:|---|---|---|---:|
| 30 | 181 | `{1:2, 2:178, 3:1}` | `1231222…` (старт), далее `2222…` | **3.4375°** каждые 60 Гц-тики склеены попарно (2×1.719°) | 0 % (но шаг 2×) |
| 45 | 271 | `{1:182, 2:89}` | `1111211211211…` | чередование **1.72° / 3.44° / 3.44°**, в начале разворота 0.87° | 0 % (неравномерно) |
| 60 | 361 | `{1:361}` | `1111…` | 1.718° ровно | 0 % |
| 75 | 451 | `{1:360, 0:91}` | `1101110111011101110111011110…` | 0° или 1.718°: ~20 % кадров-дублей | **20.2 %** |
| 120 | 721 | `{1:360, 0:361}` | `01010101…` | строго 0° / 1.718° через кадр | **50.1 %** |
| 144 | 865 | `{0:505, 1:360}` | `001010101001010100101001…` | 0° / 1.718°, 2–3 замороженных кадра подряд | **58.4 %** |

Тот же эффект в суперкруизе (сценарий `cruise`, участок >20 с: установившаяся скорость; относительная скорость планеты 0.58 SU/s, шаг звезды 3.3333 SU/тик, планеты 3.343 SU/тик):

| FPS | Шаг звезды относительно корабля по кадрам (после 20 с) | Замороженных кадров |
|---:|---|---:|
| 30 | `6.667, 6.667, …` (2 тика в кадре) | 0 % |
| 60 | `3.333, 3.333, …` | 0 % |
| 75 | `3.333, 0, 3.333, 3.333, 3.333, 3.333, 0, …` | 20.0 % |
| 120 | `3.333, 0, 3.333, 0, …` | 49.9 % |
| 144 | `0, 3.333, 0, 0, 3.333, 0, 3.333, 0, 0, 3.333, …` | 58.4 % |

При 200 SU/s шаг 3.333 SU на дистанции 1000 SU — это ~0.19° за тик: на 120/144 fps цель «стоит» 1–2 кадра, затем прыгает на 0.19°, на 31 fps — прыгает на 0.38°, а каждая ~11-я кадровая «половинка» — 0.19°.

**Замер в реальном окне под RDP** (`gl_compatibility`/ANGLE, без `--fixed-fps`, 360 кадров; подробности §3.3): `delta` кадров — медиана **31.94 мс**, среднее **32.42 мс** (≈**31.4 fps**, а не 60); первые два кадра — **133.3 и 134.4 мс**. После кадра 60: 274 кадра с 2 тиками и 26 кадров с 1 тиком, паттерн `222222222212222222221222…` — каждый ~11-й кадр движение вдвое короче (половинный шаг). Ввод мыши (импульс на t≈5.0 с) дал приращения курса по кадрам: `0.1189, 0.0638, 0.1187, 0.1029, 0.0853, 0.0686, 0.0540, …` — немонотонные скачки 0.064↔0.119° из-за склейки 1 и 2 тиков.

Вывод: на целевом для владельца RDP-сеансе симуляция идёт 60 Гц, а глаза видят ~31.4 Гц с нерегулярными полушагами; на 75/120/144 fps — 20–58 % кадров-дублей. Это и есть основное «всё дёргается».

### 2.2. Причина №2 — трансляционная «микродрожь» камеры

Код `SystemFlightView.cs:995-1005`:
```csharp
_shakeTime += (float)delta;
float shake = (float)((s.AngularVelocity.Length * 0.006) + (speedFraction * 0.01));
var jitter = new Vector3(Mathf.Sin(_shakeTime * 37.0f) * shake, Mathf.Cos(_shakeTime * 29.0f) * shake, 0.0f);
Vector3 eye = (up * EyeOffset) + (basis.X * jitter.X) + (basis.Y * jitter.Y);
```
- `EyeOffset = 0.002f` SU (`50`), а `jitter` — **смещение самой камеры** вбок/вверх на `shake`. При `|ω| = 1.8` рад/с: `0.0108` SU на ось; при `speedFraction = 1` (4 SU/s): `0.01` SU на ось; одновременно — `0.0208` SU на ось, суммарный вектор до **0.0294 SU**. Частоты 37 и 29 рад/с = **5.9 и 4.6 Гц**.
- Замер по логу (проекция `origin − 0.002·up` на `basis.X/basis.Y`): в развороте W — **max 0.01525 SU** (30 и 75 fps), 0.01505 SU (60), 0.01529 SU (144); на крене D — 0.0130–0.0133 SU; на тяге без вращения — 0.0007 SU (скорость в замере была ограничена лимитером ~0.2 SU/s).
- Для сравнения: `StationRadius = 0.006` SU, `StationDockRadius = 0.014` SU, радиус каменистой планеты 0.012 SU, `DockRadius` планеты ~0.022 SU. То есть дрожь — **2.5 радиуса станции** и **больше радиуса планеты**; на дистанции 0.06 SU от станции это `atan(0.0108/0.06) ≈ 10°` болтанки всего мира с частотой ~5 Гц, на 0.2 SU от планеты ~3°, на 1 SU ~0.6°. В суперкруизе `speedFraction` принудительно 0 (`989-991`), но при развороте остаётся `0.0108` SU на ось.
- Дополнительно `jitter` берёт `s.AngularVelocity` из ступенчатого снимка и `_shakeTime += delta` — на кадр; эффект не «микро», а доминирующий по ощущениям при маневрах и на полном ходу.

### 2.3. Причина №3 — ввод сглаживается по кадровому `delta`, а тик потребляет последнее значение

- Мышь: `_UnhandledInput` (`622-628`) добавляет `Relative·MouseSensitivity` в `_mouseRotation` с clamp ±1 на каждое событие; `_Process` (`584`) умножает на `exp(-10·delta)` раз в кадр; `HandleCommands` (`820-825`) шлёт `RotateCommand` при изменении; тик применяет **последнее** отправленное значение и держит его весь тик.
  - При 0 тиков в кадре (75/120/144 fps) затухание проходит, но тик значение не потребляет; при 2 тиках в кадре (30 fps, RDP ~31 fps) одно и то же значение держится 2 тика.
  - Анализ импульса `D` (модель `c(t) = D·e^{−10t}`, clamp не задействован; сумма `Σ команда·dt`): 60 fps ≈ `0.0460·D` ЕД (в одном тике); 30 fps ≈ `0.0422·D` (−8 %, зато двумя тиками сразу); на 75/144 fps значение сэмплируется в фазе кадра, ближайшего к тику, — итог зависит от фазы (≈ ±5 %), а на 120 fps (2 кадра на тик) — совпадает с 60 fps. Плюс clamp `_mouseRotation` ±1 **на событие**: на 30 fps в один кадр приходит больше событий и импульс срезается раньше, чем на 144 fps.
  - В реальном RDP-замере (§3.3) это видно как немонотонные приращения курса `0.1189 → 0.0638 → 0.1187 → 0.1029 → …` на затухающем импульсе.
- Тяга: `ReadThrust(delta)` (`888-911`) обновляет `_thrustLevel` раз в кадр по `1 - exp(-9·delta)`; тик видит последнее значение. Разница между 30 и 60 fps мала (~один тик рампа), но поведение тоже зависит от FPS; при 2 тиках/кадр значение держится 2 тика.
- Клавиши поворота: `Input.IsKeyPressed` опрашивается раз в кадр до цикла тиков; нажатие/отпускание квантуется по кадрам (на 31 fps — 32 мс), затем тик держит команду; при 2 тиках в кадре — 2 тика подряд.
- Ядро само по себе сглаживает угловую скорость (`TurnResponsiveness = 14`, `WorldSimulation.cs:514`), что маскирует мелкую ступеньку команды, но не убирает квантование ориентации по тикам и фазовую зависимость импульса.

### 2.4. Причина №4 — неограниченный догоняющий цикл и хитчи

- `while (_accumulator >= FixedDelta) _server.Step(FixedDelta);` (`592-597`) без `maxSteps`. При `delta = 133 мс` (замер на старте реального запуска) выполняется 8 тиков подряд, каждый — с `CaptureSnapshot` + JSON encode + JSON decode + аллокации. Первый отрисованный кадр сразу показывает скачок на 133 мс симуляции; сама обработка 8 тиков ещё удлиняет кадр → на слабой машине RDP эффект домино (спираль смерти при устойчиво `delta > 1/60` без ограничения).
- Каждый тик в локальном хостинге: `CaptureSnapshot` (`WorldSimulation.cs:701-735`: новые `Dictionary`, `List`, 24 `CommodityQuote`, `Archi16Snapshot`), `MessageCodec.EncodePayload` (`MessageCodec.cs:51-55`, Newtonsoft JSON), `GameClient.OnMessage` → `DecodePayload<SimulationSnapshot>` (`MessageCodec.cs:61-76`) — полный round-trip 60 раз/с на главном потоке. На RDP при 31 fps — 2 round-trip на кадр. Прямых замеров стоимости тика не делали (в headless 1440 тиков + кадры прошли быстро), но структурно это главный источник GC-давления и хитчей; `UpdateHud` вдобавок аллоцирует строки и перезаполняет `List<ScannerBlip>` каждый кадр (`1095-1121`), `ShipHud`/`SystemMapOverlay` вызывают `QueueRedraw()` каждый кадр.

### 2.5. Причина №5 (вторичная) — пыль идёт по кадровому времени, а мир — по тикам

`UpdateStardust` (`1035-1036`): `step = ToGodot(s.Velocity) * (float)delta` — пыль движется каждый кадр (плавно), а звёзды/планеты/камера — только на тиках. На 0-тиковых кадрах (75/120/144 fps) мир заморожен, а пыль летит; на 1-тиковых кадрах RDP (`delta = 31.8 мс`, но 1 тик = 16.7 мс симуляции) пыль за кадр сдвигается на `0.0318·v` вместо `0.0167·v` — рывок пыли относительно мира в 1.9 раза. После введения интерполяции мира пыль нужно считать от интерполированной скорости (см. §4).

---

## 3. Проверка гипотез: что подтвердилось, что опровергнуто

### 3.1. Опровергнуто

| Гипотеза | Вердикт | Доказательство |
|---|---|---|
| «Планеты/станция на `s.SimTime`, а корабль на другом времени» | **Опровергнуто** для снимка как целого | В локальном фрейме `_position = BodyPosition(frame, SimTime + dt) + _frameOffset` (`WorldSimulation.cs:569`), затем `SimTime += dt` (`411`). В снимке `Position` и `SimTime` — один и тот же момент (конец тика), `UpdatePlanets` использует и то и другое (`953`, `972`). Рассинхрон возник бы только при интерполяции одного без другого — поэтому в §4 интерполируются и позиция корабля, и время тел. |
| «Смена локального фрейма телепортирует корабль/тела» | **Опровергнуто** (по позиции) | `UpdateLocalFrame` (`581-604`): при входе `_frameOffset = _position − BodyPosition(body, t)`, `_position` не меняется; при выходе `_position` остаётся, `_frameOffset = 0`; в `IntegrateTranslationElite` (`564-574`) позиция в конце тика равна `BodyPosition(body, t+dt) + offset` — совпадает с предыдущим концом тика. Тестовый прогон `cruise`: при переходе в локальный фрейм и из него разрывов нет. |
| «`float32` теряет точность на 8000 SU» | **Опровергнуто** как причина дёрганья | Вычитание в `double` до приведения: `948`, `953`, `972`, `1087-1112`. Вблизи корабля относительные координаты малы → ulp `float32` ~1e-8…1e-6 SU. Звезда в `_starNode.Position = ToGodot(-s.Position)` на 8000 SU имеет ulp ~0.0005–0.001 SU, но её радиус ≥ 0.05 SU (NS/BH), а угловой размер < 0.001° — незаметно. |
| «Loopback добавляет задержку/снимок на кадр устарел» | **Опровергнуто** | `LoopbackTransport.Send` → `Deliver` синхронно (`37-47`, `62`); `GameServer.Step` вызывает `Advance` и сразу `BroadcastSnapshot` (`100-104`); `GameClient.Latest` обновляется до конца итерации `while`. Снимок в рендере — ровно последний тик этого кадра. Лаг — не сетевой, а отсутствие интерполяции (рендерится конец последнего тика, а не момент между тиками). |
| «FOV-лерп/камера накапливают ошибку/дают джиттер» | **Опровергнуто** | `Fov = Lerp(Fov, target, 1-exp(-6·delta))` (`993`) — корректная кадронезависимая форма; цель ступенчата (из `s.Speed`), но сглаживание скрывает шаги; FOV менялся плавно 78.000→78.035 в разгоне. `Basis` камеры строится заново из `s.Orientation` (`985-986`, `1012-1020`), без накопления. |
| «Станция/кольцо дёргаются из-за инкрементального вращения» | **Опровергнуто** для кольца как источника джиттера | Кольцо вращается от абсолютного `s.SimTime` (`979`), шаг 0.0058 рад/тик мал; после интерполяции времени станет полностью плавным. Позиция станции шагает вместе с миром (это часть причины №1). |

### 3.2. Подтверждено, но не является покадровым дёрганьем

- **Локальный фрейм: разрыв скорости, не позиции.** Внутри фрейма `_speed` — скорость относительно планеты (`_frameOffset += nose·_speed·dt`), снаружи — абсолютная (`_position += nose·_speed·dt`). При входе в зону (`LocalFrameRadius = max(2.5·R_орб_станции, 8·R)`, для каменистой планеты 0.17 SU, для газового гиганта 1.92 SU) абсолютная скорость скачком меняется на орбитальную скорость планеты (в стартовой системе M-звезда: `√(330/200) ≈ 1.28` SU/s; для O-класса до 2.83 SU/s). Для подлетающего корабля относительная скорость сближения может скачком измениться на ~30–80 % — разовый «пинок» на границе, а не покадровое дрожание. Позиция непрерывна, поэтому интерполяция через границу безопасна. Гистерезиса нет (`frameBody` пересчитывается каждый тик по `≤ R`), поэтому зависание ровно на границе теоретически может переключать фрейм туда-сюда. Это зона агента коллизий/посадки; в §5.6 — рекомендация.

### 3.3. Методика измерений

Временные файлы `zz_diagf_probe.gd/.tscn`, `zz_diagf_driver.gd` (удалены после замеров): сцена-обёртка создаёт реальный `SystemFlightView.tscn`, узел-драйвер с `process_priority = -1000` подаёт ввод (`InputEventKey`/`InputEventMouseMotion` через `Input.parse_input_event`), узел-логгер с `process_priority = 1000` после `SystemFlightView._Process` пишет CSV: `delta`, мировую позу камеры (origin и базис), `fov`, позиции `Star`, `Planet_0`, `Station` относительно корабля.

Запуск (пример):
```
Godot_v4.7.2-stable_mono_win64_console.exe --headless --path . --fixed-fps 60 res://zz_diagf_probe.tscn
Godot_v4.7.2-stable_mono_win64_console.exe --rendering-method gl_compatibility --path . res://zz_diagf_probe.tscn   # реальный RDP
```
Сценарии: `maneuver` (6 с: 0.5–2.0 Shift; 2.0–3.5 W; 4.0–4.5 D; 5.0 импульс мыши dx=20), `cruise` (24 с: 0.3–2.2 W — разворот ~180°; 2.4–14.4 Shift; 14.6 X; 15.0+ Shift, суперкруиз с ~14.7 с). Метрики: типа `ticks[i] = floor((acc+delta)/FixedDelta)` по логу `delta`; шаг ориентации (угол между `forward` кадров, °); шаг относительной позиции тел (SU); «дрожь» = проекция `origin − 0.002·up` на `basis.X/basis.Y`; доля кадров с нулевым изменением позы.

Замечание: даже при `--fixed-fps` `delta` в `_Process` в первых кадрах не равен точно `1/fps` (сглаживание дельты движком): 30 fps — `0.025, 0.0333, 0.0417, 0.0292, 0.03, 0.0325, …`; 45 fps — `0.0167, 0.01944, 0.02222, …`; 75 fps — `0.0167, 0.0167, 0.0125, …`; 120 fps — `0.0167, 0.00833, …`; 144 fps — `0.00833, …, 0.006667`. Поэтому в разгоне аккумулятор даёт 1 и 3 тика в кадрах даже в movie-режиме; в реальном времени `delta` дрожит постоянно (на RDP: 15.6–38.7 мс при медиане 31.9 мс, плюс 133 мс на старте).

---

## 4. Точный фикс: интерполяция представления (без влияния на детерминизм)

### 4.1. Принцип

- Симуляция (`WorldSimulation`, `GameServer`, `SnapshotDigest`, golden `darkspace-snapshot-v4`) **не меняется**. Меняется только презентация в `SystemFlightView`: храним два последних снимка `_prev`, `_curr` и остаток `_accumulator`; на кадре строим **презентационный** снимок `present` на момент `t = _prev.SimTime + alpha·(curr.SimTime − prev.SimTime)`, где `alpha = clamp(_accumulator / FixedDelta, 0, 1)`.
- Это стандартная схема «fix your timestep»: `present` отстаёт от последнего тика на `(1 − alpha)·dt` (в среднем на полтика ≈ 8 мс, максимум 16.7 мс) — плата за полное устранение ступенек; ввод по-прежнему применяется на ближайшем тике без дополнительной задержки.
- Ключевое свойство: при любом FPS рендер-время `t = T_curr − (1−alpha)·dt = (суммарное реальное время) − dt` растёт **линейно с реальным временем кадра**, независимо от того, 0, 1, 2 или N тиков выполнилось в кадре. Поэтому исчезает не только ступенька 60 Гц, но и биения «2 тика / 1 тик» на 31.4 fps и «0/1 тик» на 75/120/144 fps.
- Тела и станция вычисляются **аналитически** на `present.SimTime` (`StarSystemModel.BodyPosition`/`StationPosition`, Кеплер в `double`), а не линейной интерполяцией векторов: орбитальная кривизна и вращение станции учитываются точно, вычитание относительных координат — в `double` до `float`.
- Ориентация: nlerp (или slerp) кватернионов `prev.Orientation` → `curr.Orientation` с выбором короткой дуги (за тик ≤ 1.72°, погрешность nlerp < 1e-6 рад). Можно локальным статическим методом в `SystemFlightView` (рекомендуется — ядро не трогаем) либо добавить `Quaternion.Slerp` в `Core/Systems/Physics/Quaternion.cs` (чистая математика, на digest/golden не влияет). `BodyPosition`/`StationPosition` на произвольное время уже есть (`StarSystemModel.cs:99-100`, `124-135`) — новых API ядра не требуется.

### 4.2. Псевдокод `SystemFlightView` (по функциям)

Новые поля/константы:
```csharp
private const int MaxSimStepsPerFrame = 5;   // ~83 мс; больше — дропаем задолженность
private SimulationSnapshot? _prev;           // снимок предыдущего тика
private SimulationSnapshot? _curr;           // снимок последнего тика
private Vector2 _mouseDelta;                 // накопленный Relative мыши за кадр(ы), px
```
Существующие `_accumulator`, `_mouseRotation`, `_thrustLevel` остаются.

`_UnhandledInput` (заменить `622-628`):
```csharp
if (@event is InputEventMouseMotion motion)
{
    _mouseDelta += motion.Relative;          // без затухания и clamp здесь
}
```

`_Process(delta)` (заменить `582-612`; Esc/модалки — как сейчас):
```csharp
public override void _Process(double delta)
{
    // ... Esc и модальные панели без изменений (551-580) ...
    // 1. Кадровый ввод, не привязанный к тику: T/F/G/X/M/C/H/Tab, PressedOnce — как сейчас.
    HandleDiscreteCommands();                // вынести из HandleCommands то, что не зависит от delta

    // 2. Фиксированные шаги. Затухание мыши и сглаживание тяги — ТОЛЬКО здесь, на FixedDelta.
    _accumulator += delta;
    double maxBacklog = FixedDelta * MaxSimStepsPerFrame;
    if (_accumulator > maxBacklog)
    {
        _accumulator = maxBacklog;           // не копим долг после хитча (иначе телепорт/спираль)
    }

    int steps = 0;
    while (_accumulator >= FixedDelta && steps < MaxSimStepsPerFrame)
    {
        ApplyTickInput(FixedDelta);          // шлёт Rotate/Move для ЭТОГО тика
        _server.Step(FixedDelta);
        _accumulator -= FixedDelta;
        steps++;

        SimulationSnapshot? snap = _client.Latest;
        if (snap is not null)
        {
            if (_curr is null) { _prev = snap; _curr = snap; }
            else if (snap.Tick != _curr.Tick) { _prev = _curr; _curr = snap; }
        }
    }
    if (_accumulator >= FixedDelta) _accumulator %= FixedDelta; // страховка от накопления

    if (_curr is null) return;

    // 3. Интерполяция представления.
    double alpha = Math.Clamp(_accumulator / FixedDelta, 0.0, 1.0);
    if (_prev is null || _prev.Tick != _curr.Tick - 1 || IsDiscontinuity(_prev, _curr))
    {
        _prev = _curr;                       // не смешиваем через телепорт/смену системы
        alpha = 1.0;
    }

    SimulationSnapshot present = Interpolate(_prev, _curr, alpha);

    _computerPanel.Snapshot = _curr;         // ПК — дискретное состояние, без интерполяции
    _mapOverlay.Snapshot = present;          // карта тоже плавная
    _mapOverlay.Model = _model;
    UpdatePlanets(present);                  // тела/станция/кольцо — на present.SimTime
    UpdateCamera(present, delta);            // ориентация/скорость — интерполированные
    UpdateStardust(present, delta);          // скорость — интерполированная
    UpdateHud(present);                      // блипы/дистанции/строка скорости — плавные
}
```

`ApplyTickInput(double h)` (заменяет пер-кадровые `ReadRotation`/`ReadThrust` внутри `HandleCommands`):
```csharp
private void ApplyTickInput(double h)
{
    // Импульс мыши: применяем накопленное на ближайшем тике, затем затухаем на фиксированный шаг.
    _mouseRotation = new Vector3D(
        Math.Clamp(_mouseRotation.X - (_mouseDelta.Y * MouseSensitivity), -1.0, 1.0),
        Math.Clamp(_mouseRotation.Y + (_mouseDelta.X * MouseSensitivity), -1.0, 1.0),
        0.0);
    _mouseDelta = Vector2.Zero;
    _mouseRotation *= Math.Exp(-10.0 * h);   // h = FixedDelta — не зависит от FPS
    if (_mouseRotation.Length < 0.002) _mouseRotation = Vector3D.Zero;

    Vector3D rotation = ReadRotation();      // клавиши + _mouseRotation (как 846-886)
    if (rotation != _lastRotation) { _client.Send(new RotateCommand(1, _commandSequence++, rotation.X, rotation.Y, rotation.Z)); _lastRotation = rotation; }

    double target = 0.0;
    if (Input.IsKeyPressed(Key.Shift) || Input.IsKeyPressed(Key.Space)) target += 1.0;
    if (Input.IsKeyPressed(Key.Ctrl)) target -= 1.0;
    _thrustLevel += (target - _thrustLevel) * (1.0 - Math.Exp(-ThrustResponse * h));
    if (Math.Abs(_thrustLevel) < 0.002) _thrustLevel = 0.0;

    Vector3D thrust = new(_thrustLevel, 0.0, 0.0);
    if (thrust != _lastThrust) { _client.Send(new MoveCommand(1, _commandSequence++, thrust.X, thrust.Y, thrust.Z)); _lastThrust = thrust; }
}
```
Замечания:
- При 0 тиков в кадре `_mouseDelta` копится до следующего тика (задержка ≤ 1 тик); при 2+ тиках всё накопленное применяется на первом тике, далее идёт только затухание. Суммарный импульс от FPS больше не зависит (остаётся калибровка `MouseSensitivity`: в новой схеме импульс ~на 8 % больше нынешнего 60-fps значения — при желании умножить `MouseSensitivity` на 0.92).
- `ReleaseFlightControls` (`836-844`) дополнительно обнуляет `_mouseDelta`; при открытии/закрытии модалок — тоже.
- Дискретные команды (`PressedOnce`) можно оставить в `HandleCommands`, но вызывать его до цикла тиков; внутри него убрать `ReadRotation`/`ReadThrust`/отправку `Rotate/Move`.

`Interpolate` (новая):
```csharp
private static SimulationSnapshot Interpolate(SimulationSnapshot a, SimulationSnapshot b, double t)
{
    if (a.Tick == b.Tick || t >= 1.0) return t >= 1.0 || a.Tick == b.Tick ? b : a;
    if (t <= 0.0) return a;
    double dt = b.SimTime - a.SimTime;
    Vector3D pos = a.Position + ((b.Position - a.Position) * t);
    Vector3D vel = a.Velocity + ((b.Velocity - a.Velocity) * t);
    Quaternion q = NlerpShortest(a.Orientation, b.Orientation, t);
    return b with
    {
        SimTime = a.SimTime + (dt * t),
        Position = pos,
        Velocity = vel,
        Orientation = q,
        AngularVelocity = a.AngularVelocity + ((b.AngularVelocity - a.AngularVelocity) * t),
        Speed = a.Speed + ((b.Speed - a.Speed) * t),
        GForce = a.GForce + ((b.GForce - a.GForce) * t),
        // Supercruise/Thrust/Rotation/флаги — из b (дискретные/командные)
    };
}

private static Quaternion NlerpShortest(Quaternion a, Quaternion b, double t)
{
    double dot = (a.W * b.W) + (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);
    if (dot < 0.0) b = new Quaternion(-b.W, -b.X, -b.Y, -b.Z); // короткая дуга
    double w = a.W + ((b.W - a.W) * t), x = a.X + ((b.X - a.X) * t);
    double y = a.Y + ((b.Y - a.Y) * t), z = a.Z + ((b.Z - a.Z) * t);
    double len = Math.Sqrt((w * w) + (x * x) + (y * y) + (z * z));
    return len > 1e-12 ? new Quaternion(w / len, x / len, y / len, z / len) : a;
}
```
(Если нужен строгий slerp — заменить `NlerpShortest` на slerp с тем же выбором знака; при шаге ≤ 1.72° разница пренебрежима.)

`IsDiscontinuity(prev, curr)`:
```csharp
// Разрыв, если тик не следующий, скачок позиции больше ожидаемого хода (например, > 5 SU + 2·|v|·dt),
// или поворот больше ~60° за тик (dot кватернионов < 0.866). Для посадки/стыковки/смены системы — сброс.
```

`UpdatePlanets`, `UpdateCamera`, `UpdateStardust`, `UpdateHud` — сигнатуры не меняются (принимают `present`):
- `UpdatePlanets(present)`: тот же код `948-980`, но теперь `s.SimTime` — интерполированное время, `s.Position` — интерполированная позиция; `BodyPosition(i, present.SimTime) - present.Position` и `StationPosition(present.SimTime) - present.Position` в `double`; `_stationRing.Basis = _stationRingBaseBasis.Rotated(Up, (float)(0.35 * present.SimTime))` — кольцо теперь гладкое. `sun_direction` — от плавных позиций.
- `UpdateCamera(present, delta)`:
  - `forward/up` из `present.Orientation` (плавные);
  - `speedFraction` из `present.Speed`/`present.Supercruise` — цель FOV плавная; лерп `1 - exp(-6·delta)` оставить (он корректен);
  - **удалить трансляционный jitter** `996-1005`: `eye = up * EyeOffset`, без `basis.X/Y * jitter`. Если нужна «жизнь кабины» — только как угловая микроосцилляция basis (например, крен ±0.03–0.05° = 0.0005–0.0009 рад, только вне суперкруиза, от `present.SimTime` и `present.AngularVelocity.Length`, без трансляции); по умолчанию — выключить;
  - `_camera.GlobalTransform = new Transform3D(CameraBasis(forward, up), eye + ...)`.
- `UpdateStardust(present, delta)`: `v = ToGodot(present.Velocity)`, `step = v * (float)delta`; streak по `present.Speed`; скрытие по `present.Supercruise`. (Движение пыли по кадровому `delta` теперь согласовано с плавным миром: на 0-тиковых кадрах мир движется интерполированно, и пыль тоже; средняя скорость совпадает.)
- `UpdateHud(present)`: дистанции, блипы сканера, `SpeedLimitAt(present.Position, present.SimTime, ...)`, строка скорости — от `present`; `present.Position`/`Orientation` дают плавные блипы/маркер скорости. `_hud.Snapshot = present` (цифры скорости/перегрузки тоже плавные). `_computerPanel.Snapshot` — `_curr`.
- `_mapOverlay.Snapshot = present` — карта рисует тела на `present.SimTime` и корабль на `present.Position`; пиксельный `Snap` оставить.

### 4.3. Граничные случаи

- **Первый кадр/нет предыдущего снимка:** `_prev = _curr`, `alpha = 1` — без смешивания.
- **Смена системы/`InitializeShip`/`SetCurrentSystem`/телепорт:** `IsDiscontinuity` → `_prev = _curr`, `alpha = 1`; плюс после смены сцены `_prev/_curr` сбрасываются в `null` в `_Ready`/`StartLocalHost`.
- **Стыковка (`F`/`G`):** `ApplyDock` ставит корабль точно на `DockRadius` (сдвиг ≤ 0.01 SU) — `IsDiscontinuity` не сработает (порог больше), один тик плавного «прилипания» не мешает; при желании порог можно снизить. `DockedStation`/`DockedBodyIndex` — из `curr` (в `with`-копии `present` наследуются).
- **Суперкруиз X (вкл/выкл):** включение без скачка скорости (`_supercruiseSpeed = _speed`); выключение/автосброс: `_speed = min(scSpeed, MaxSpeed)` — скорость в `present.Speed` линейно сходит 200→4 за один тик, `present.Supercruise = false` (из `curr`), FOV-лерп сглаживает, пыль появляется сразу — визуально один короткий переход; при желании при смене флага брать `Speed`/`Velocity` из `curr`, не интерполируя.
- **Ограничение догоняющих тиков:** при `delta > 83 мс` теряется «долг» симуляции (симуляция чуть замедляется вместо телепорта) — для локальной игры это правильный компромисс; визуально после хитча `t` прыгает на остаток ≤ 1 тика + отброшенное время, но без 8-тикового телепорта и без спирали. Альтернатива — `MaxSimStepsPerFrame = 8` и аккумулятор без clamp; рекомендуется 5.
- **Детерминизм:** `present` нигде не сохраняется и не отправляется; `WorldSimulation`/`SimulationSnapshot`/`SnapshotDigest` не меняются; golden `e8b1b987…` обязан остаться прежним. Replay-тесты, дергающие `WorldSimulation` напрямую, не затрагиваются. Единственное изменение live-ввода — команды теперь отправляются на каждом тике, а не на кадре: на состояние влияет только фактическая последовательность команд; на детерминизм replay это не влияет.

### 4.4. Что можно добавить в ядро (необязательно, для агента коллизий/посадки)

1. **Непрерывность скорости на границе локального фрейма** (`WorldSimulation.UpdateLocalFrame`/`IntegrateTranslationElite`): при входе/выходе пересчитывать `_speed`/`_velocity` так, чтобы абсолютная скорость была непрерывной (или сглаживать `_frameBodyIndex`-переход/вводить гистерезис `enter R, exit 1.05·R`). Это уберёт разовый «пинок» подлёта, не связано с рендер-дёрганьем.
2. **Опционально `Quaternion.Slerp`/`Negate`/`Lerp`** в `Core/Systems/Physics/Quaternion.cs` с XML-документацией и unit-тестом (если хочется не держать математику в `SystemFlightView`). На digest не влияет.
3. **Событие/буфер снимков в `GameClient`** (`SnapshotReceived` или хранение последних двух снимков с `SimTime`) — полезно для будущего реального транспорта, где снимки могут приходить не синхронно с `Step`; для loopback сейчас достаточно `_client.Latest` после каждого `Step`.

---

## 5. Приоритеты внедрения

| Приоритет | Изменение | Файлы | Эффект | Риск | Объём |
|---|---|---|---|---|---|
| **P0-1** | Интерполяция `prev/curr` + `alpha`; `present`-снимок; тела/станция/кольцо на `present.SimTime`; камера/пыль/HUD/карта от `present` | `SystemFlightView.cs` (`_Process`, `Update*`, новые `Interpolate`, `NlerpShortest`, `IsDiscontinuity`, `_prev/_curr`) | Убирает ступеньки 60 Гц на всех FPS (30/45/60/75/120/144 и RDP ~31.4): движение становится равномерным, исчезают кадры-дубли и биения «2/1 тик»; плавные блипы/карта/кольцо станции | Низкий: ядро/digest не трогаются; добавляется ≤1 тик задержки отображения (~16.7 мс max) | ~100–150 строк в одном файле |
| **P0-2** | Убрать трансляционный `jitter` камеры (`996-1005`), `eye = up * EyeOffset`; при желании — угловая микродрожь ≤0.05° | `SystemFlightView.cs` (`UpdateCamera`) | Убирает ~5-Гц болтанку мира амплитудой до 0.015–0.029 SU (2.5 радиуса станции); резко снижает «укачивание» и ощущение дёрганья при маневрах/полном ходе | Очень низкий (косметика) | ~10 строк |
| **P1-1** | Мышь/тяга: копить `_mouseDelta`, затухание `exp(-10·FixedDelta)` и сглаживание тяги `ThrustResponse` — внутри тикового цикла (`ApplyTickInput`) | `SystemFlightView.cs` (`_UnhandledInput`, `HandleCommands`, `ReadThrust`, `ReleaseFlightControls`) | Импульс мыши и рампа тяги перестают зависеть от FPS; прицел реагирует ровно, без фазовых ступенек | Средний: меняется тайминг live-команд (не replay/ядро); проверить ощущения и калибровку чувствительности (~−8 %) | ~60 строк |
| **P1-2** | Ограничить догоняющие тики (`MaxSimStepsPerFrame = 5`, clamp аккумулятора, сброс остатка) | `SystemFlightView.cs` (`_Process`) | Убирает телепорт-рывок и спираль после хитчей (старт 133 мс, RDP-паузы, GC) | Низкий: при затяжном хитче симуляция слегка замедляется (дроп времени) | ~8 строк |
| **P2-1** | Согласовать пыль с интерполированной скоростью (`present.Velocity/Speed`) | `SystemFlightView.cs` (`UpdateStardust`) | Пыль и мир движутся синхронно на 0/2/3-тиковых кадрах | Низкий | 3 строки (входит в P0-1) |
| **P2-2** | Локальный фрейм: непрерывность скорости/гистерезис на границе | `WorldSimulation.cs` (`UpdateLocalFrame`, `IntegrateTranslationElite`) | Убирает разовый «пинок» скорости при входе в зону планеты/выходе | Средний: трогает ядро → перепроверить `ScalePhysicsTests`, golden | ~20–40 строк, отдельным агентом |
| **P2-3** | Производительность: не гонять JSON encode/decode снимка на каждый тик в локальном loopback (или снизить аллокации `CaptureSnapshot`/`UpdateHud`, не перерисовывать скрытые HUD/карту) | `GameServer`/`GameClient`/`MessageCodec` или `SystemFlightView` | Снижает хитчи/GC на RDP, помогает поднять FPS выше 31 | Средний: сетевой слой/тесты сериализации | Отдельная задача |
| **P2-4** | Тюнинг FPS под RDP (разрешение/нагрузка рендера, vsync) | `project.godot`/настройки | Поднимает частоту кадров с ~31 до 60; после P0-1 не обязателен для равномерности, но улучшает плавность | Не в этой задаче | — |

### 5.1. Что тестировать в movie-режиме, а что — под RDP

- **Movie (`--write-movie`, `--fixed-fps 30/45/60/75/120/144`)**: детерминированно воспроизводит паттерны тиков/кадров; идеален для проверки P0-1, P1-1, P1-2, P2-1: метрики по логу (нулевые дубли, равномерные шаги) и покадровый визуальный контроль. Помнить о нестандартных `delta` первых кадров (сглаживание дельты движка) — прогревать прогон 10–15 кадрами.
- **RDP (реальное окно, `gl_compatibility`/ANGLE)**: обязателен для проверки реального темпа кадров (~31.4 fps, дрожание `delta` 15–39 мс, стартовые 133 мс), ощущений от мыши/тяги, отсутствия укачивания от бывшей дрожи камеры, поведения после хитчей. Ожидаемо после P0-1: при ~31 fps каждый кадр сдвигает мир на `delta` (например, в суперкруизе 200·0.0318 = 6.36 SU ровно каждый кадр, без «половинок»), 0 замороженных кадров, дрожь камеры ~0.

---

## 6. План верификации

1. **Сборка/тесты/детерминизм:** `dotnet build DarkSpace.sln` (0 предупреждений/ошибок), `dotnet test` — 500 unit + 13 integration; golden `e8b1b987e593fae67129462f08bdd52e46760ae307a3605bd2e11ed46c7844a8` (`darkspace-snapshot-v4`) не меняется; `git diff` не затрагивает `src/Core` (если P2-2 не в этой задаче).
2. **Временный зонд `zz_diagf_*` (после проверки удалить):** повторить матрицу `maneuver`/`cruise` на 30/45/60/75/120/144 fps и реальный RDP-прогон. Критерии после фикса:
   - доля кадров с нулевым изменением ориентации/относительных позиций тел на 75/120/144 fps: **0 %** (кроме кадров до второго снимка);
   - в установившемся развороте W шаг ориентации за кадр постоянен и равен `ω·delta` (на 144 fps ~0.716°/кадр каждый кадр, а не 0/1.72°; на 60 — 1.72°; на 31.4 fps — `ω·0.0318 с`);
   - в суперкруизе (>20 с) шаг относительной позиции звезды/планеты за кадр постоянен: 30 fps — 6.667 SU, 60 — 3.333, 75 — 2.667, 120 — 1.667, 144 — 1.389, RDP 31.8 мс — 6.36 SU каждый кадр; нулевых кадров 0 %;
   - «дрожь» камеры `|origin − 0.002·up|` ≤ 1e-4 SU (или 0 при полном удалении jitter);
   - RDP: `ticks/frame` может оставаться 2/1 (это реальное время), но шаги представления равномерны; после искусственного хитча (>100 мс) число тиков ≤ 5, скачка на 8 тиков нет.
3. **Movie-кадры (`--write-movie`)**: сценарий «разгон → разворот W → крен D → импульс мыши → подход к станции → X-суперкруиз»; визуально/по оптическому потоку (смещение центроида планеты/станции между кадрами) проверить равномерность; сравнить до/после на 60 и 144 fps.
4. **Ручной RDP-плейтест:** нажать Shift до 4 SU/s — мир не дрожит на 5 Гц; разворот W на полной скорости — нет болтанки; импульс мыши на 30 и 60 fps даёт одинаковый угол; суперкруиз 16→200 — цель едет плавно, без «замер-прыжок»; подлёт к станции/планете — без ступенек; стыковка F/G и открытие модалок (Tab/C/H/M) не дают залипшего ввода/рывка; смена локального фрейма на 0.17 SU — без визуального скачка (возможен разовый «пинок» скорости — P2-2).
5. **Юнит-тесты (если интерполяция выносится в helper):** `Interpolate(prev, curr, 0/0.5/1)` — позиция/время/кватернион (короткая дуга, единичная норма); `IsDiscontinuity` на смене тика/телепорте; для `NlerpShortest` — 180°-флип знака; тесты не трогают ядро/golden.

---

## 7. Краткие ответы по пунктам задания

- **Сколько тиков на кадр:** `N = floor((acc + delta)/1/60)`; замеры: 30 fps — 2 (старт 1–3), 45 — 1/2, 60 — 1, 75 — 0/1, 120 — 0/1, 144 — 0/1, RDP ~31.4 fps — 2 с каждой ~11-й «1».
- **Порядок и латентность loopback:** `HandleCommands` → `Client.Send` → JSON `CommandCodec` → синхронно `Enqueue` → шаги тиков → `Advance` → `CaptureSnapshot` → JSON `EncodePayload` → синхронно `DecodePayload` → `Latest`. Латентность 0 тиков; задержка восприятия — только отсутствие интерполяции (+ до 1 кадра/тика на ввод).
- **Что использует представление:** последний снимок `s` для всего; `UpdatePlanets` — `s.SimTime`/`s.Position` (согласовано), `UpdateCamera` — `s.Orientation`/`s.Speed` + пер-кадровые FOV-лерп и jitter, `UpdateStardust` — `s.Velocity` × кадровый `delta`, HUD/карта — `s`.
- **`Mathf.Lerp`/exp с кадровой зависимостью:** FOV `1-exp(-6δ)` и `_shakeTime += delta` — кадровые (FOV корректен, shake — источник дрожи); `_mouseRotation *= exp(-10δ)` и `_thrustLevel` `1-exp(-9δ)` — кадровые, но потребляются тиками (P1-1).
- **`GlobalPosition` vs `Position`:** `_camera.GlobalTransform` при единичном родителе эквивалентен локальному; накопления нет.
- **`UpdateBodies`/`SimTime` vs `Position`:** внутри снимка согласовано; после фикса — `present` с интерполированными `SimTime`/`Position` + аналитические `BodyPosition`/`StationPosition`.
- **Локальный фрейм:** позиция непрерывна (не телепорт); разрыв скорости на границе и отсутствие гистерезиса — отдельный P2-2.
- **Суперкруиз 200 SU/s:** 3.3333 SU/тик (замерено 3.3333–3.3334 у звезды, 3.343 у планеты); без интерполяции — 0.19°-ступеньки на 1000 SU и 20–58 % замороженных кадров; с интерполяцией шаг равномерный `200·delta`.
- **Транспорт/аккумулятор:** цикл без ограничения (P1-2); JSON-round-trip каждый тик в главном потоке — риск хитчей/GC (P2-3).
- **Floating origin:** вычитание в `double` до `float` — корректно; `float32` не причина.
- **Детерминизм:** интерполяция — только презентационный снимок; ядро, digest и golden не меняются.
