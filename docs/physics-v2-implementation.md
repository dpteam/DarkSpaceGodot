# Dark Space — реализация физики V2 (масштаб AU/κ, орбиты, гравитация, столкновения, посадка)

**Дата:** 2026-12-14
**Статус:** реализовано в `src/Core/**` и `tests/**`; сборка `dotnet build DarkSpace.sln` — 0 предупреждений / 0 ошибок; тесты: **588 unit + 13 integration**, все зелёные.
**Основание:** `docs/physics-fix-scale-landing.md` (проект A+), `docs/ref-physics-formulas.md` (эталонные формулы и золотая таблица), `AGENT.md` §4.1 (physics-first).
**Область изменений:** только `src/Core/**`, `tests/**`, `docs/physics-v2-implementation.md`, `docs/simulation-replay.md`. Файлы представления (`src/Gameplay/**`, `src/UI/**`, `src/Network/**` вне Core), `README.md`, `icon.svg`, `assets/**`, `MEMORY.md` не изменялись.

---

## 1. Что изменилось (кратко)

Жалоба владельца («расстояния и размеры нереальные, пролетаю сквозь планеты, физика — говно, дёргается») закрыта в ядре по физике:

1. **Реалистичный масштаб (вариант A+):** `1 SU ≡ 1 AU` (149 597 870.7 км), сжатие времени κ = 52 596 (земной год = 600 игровых секунд), μ☉ = 4π² AU³/600² = `1.0966227112321509e-4 AU³/с²`, μ★ = (M★/M☉)·μ☉ по реальным таблицам классов. Радиусы и массы планет — из реальных км и плотностей по типу (`M = ρ·4/3·π·R³`, `μ_p = μ☉·M/M☉`, `g = μ_p/R²`, `v_esc = √(2μ_p/R)`). `PlanetData.Gravity` теперь вычисляется как `g/g⊕`, а не случайный гаусс.
2. **Кеплер V2:** решатель уравнения Кеплера методом Галлея (стартер `M + e·sinM` / Данби, ≤ 20 итераций, критерий `|δ| ≤ 2e-15(1+|E|)` или `|f| ≤ 1e-14`), без `Clamp(e, 0, 0.95)`; `e ≥ 1` явно отвергается. Добавлены `VelocityAt` и `StateAt`.
3. **Орбиты V2:** реалистичная архитектура 0.3–40 AU по сиду (`OrbitGeneratorV2`), `e ∈ [0, 0.2]`, `i ∈ [−0.06, 0.06]` рад; периоды `T = 2π√(a³/μ★)` без округления. Станция — честный Кеплер вокруг планеты-хозяина (`T = 2π√(a³/μ_host)`), плоскость наклонена к орбите планеты, радиус 2 км.
4. **Гравитация и интегратор:** `GravitySolver` — звезда + все планеты, `a = −Σ μ_i·Δr_i/|Δr_i|³` (сглаживание `ε = 1e-6 AU` только как регуляризатор); в `Newtonian` — velocity Verlet (kick-drift-kick) с тягой `F/m(t)`. `GForce.StandardGravity = 0.1816013122 AU/с²` (≡ 9.82 м/с²) — HUD показывает настоящие земные g.
5. **Корабль V2:** `DryMass 50 / FuelMass 50 / Thrust 0.45 / v_e 0.54 AU/с / MaxSpeed 0.02 AU/с / SpeedAcceleration 0.0045 AU/с²`; `Δv = 0.3742994775 AU/с`, `mdot = 0.8333/с` (полный бак 60 с), `a₀ = F/m₀ = 0.0045`. `EliteAligned` ускоряется через `F/m(t)`, топливо тратится только на фактическое изменение скорости (на упоре `MaxSpeed` и при нулевой скорости не жжётся). Автосброс/лимитер не дают спайка `GForce`.
6. **Локальный фрейм без скачка скорости:** при входе в зону планеты скорость преобразуется `v_rel = |v_inertial − v_тела|`, при выходе `v_inertial = |v_rel + v_тела|`; радиус фрейма `max(2.5·a_станции, 8·R)` в AU. `GForce` в тике пересечения границы не скачет (тангенциальное ускорение считается только от тяги/лимитера).
7. **Суперкруиз V2:** 1.0 AU/с, 4.0 AU/с², 0.05 массы/с; позиция интегрируется трапецией скорости (аналитически точно для постоянного ускорения: 0.125 AU за 0.25 с, 0.375 AU за 0.5 с); автоторможение по кривой `√(MaxSpeed² + 2·a_sc·max(0, c − c_norm))`, автосброс на `c_norm = 0.044444444 AU` (0.02²/(2·0.0045)) и при пустом баке; `GForce = 0` в суперкруизе и в тике сброса.
8. **Столкновения:** `CollisionSystem` — непрерывный свип «сфера против относительного отрезка тика» для звезды, всех планет и станции; контактные радиусы `R + HullClearance` (20 м). Туннелирования нет ни в `EliteAligned`, ни в `Newtonian`, ни в суперкруизе, включая шаги `dt = 0.5–1 с`.
9. **Посадка/взлёт:** детерминированные последовательности ядра — `Descent` 8 с (Approach 0–2 с, Entry 2–4 с, Descent 4–6.5 с, Touchdown 6.5–8 с) и `Takeoff` 4 с до 40R; мягкое касание без `F` → `Landed` на `R + Elevation`; жёсткий удар → разрушение, средний → отскок; газовый гигант/звезда → разрушение; станция — guided capture в зоне 0.05 AU.
10. **Снимок/digest v5:** `FormatVersion = "darkspace-snapshot-v5"`, `DecimalPlaces = 12` (квант 1e-12 AU ≈ 0.15 м вместо 150 км), в снимок последним полем добавлен `Landing`; `CommandType.TakeOff` / `TakeOffCommand` в кодеке.

---

## 2. Единицы и таблица констант V2

| Величина | Значение | Примечание |
|---|---:|---|
| 1 AU | 149 597 870.7 км | IAU 2012, точно |
| κ (`SecondsPerGameSecond`) | 52 596 = 365.25·86400/600 | 1 земной год = 600 игровых с |
| μ☉ (`MuSun`) | 1.0966227112321509e-4 AU³/с² | `4π²/(600 с)²`; `T(1 AU, G) = 600 с` |
| R☉ (`SolarRadiusAu`) | 0.004650467260962158 AU | 695 700 км |
| R⊕ (`EarthRadiusAu`) | 4.258750455597227e-5 AU | 6371 км |
| R_J (`JupiterRadiusAu`) | 4.7789450254521576e-4 AU | 71 492 км |
| g⊕ (`StandardGravity`) | 0.181601312229709 AU/с² | ≡ 9.82062 м/с²; `GForce.StandardGravity` |
| `GravitySoftening` | 1e-6 AU | 150 км ≪ R⊕; ошибка на 0.4 AU ~9.4e-12 |
| Планета Oceanic (Земля) | R 6371 км, ρ 5514 кг/м³, M 3.0037179e-6 M☉ (1.00008 M⊕), μ_p 3.293945e-10 AU³/с², g 0.1816151 AU/с² (1.00008 g⊕), v_esc 0.0039329 AU/с (11.1868 км/с физ.) | `PlanetData.Gravity = 1.00` |
| Планета GasGiant (Юпитер) | R 71 492 км, ρ 1240 кг/м³, M 9.5447e-4 M☉ (317.76 M⊕), μ_p 1.046697e-7 AU³/с², g 0.45815 AU/с² (2.523 g⊕), v_esc 0.02093 AU/с (59.53 км/с физ.) | `PlanetData.Gravity = 2.52` |
| Звезда G | R 0.00465047 AU, M 1 M☉, μ 1.0966227e-4, g★ 27.92 g⊕, v_esc 617.7 км/с физ. | |
| Звезда O | R 0.0465047 AU, M 20 M☉ | `MinOrbitAu = 2.012 AU` |
| Звезда M | R 0.00162766 AU, M 0.4 M☉ | `MinOrbitAu = 0.2846 AU` |
| Нейтронная звезда | R 12 км (8.022e-8 AU), M 1.4 M☉ | контактный радиус = R + 20 м |
| Чёрная дыра | R 150 км (1.0027e-6 AU, силуэт), M 10 M☉ | r_s = 29.5 км; ISCO 10 M☉ = 177 км |
| Станция | R 2 км = 1.3369e-8 AU; док-зазор 0.25 км; док-радиус 2.25 км = 1.504e-8 AU; зона захвата 0.05 AU | Coriolis ~2 км |
| `HullClearance` | 0.02 км = 1.337e-10 AU (20 м) | контактный радиус `R + HullClearance` |
| `ApproachDecel` | 0.0045 AU/с² | = `ShipPhysicsProfile.Default.SpeedAcceleration` |
| `SurfaceFloorFactor` | 0.05 с⁻¹ | `v_floor = 0.05·R` у поверхности звезды/планеты |
| `StationDockSpeedAu` | 0.05 км/с × κ / AuKm = 1.7577e-5 AU/с | физически согласованная скорость дока станции |
| `c_norm` (`BrakingEnvelopeClearance`) | 0.04444444444444445 AU | `0.02²/(2·0.0045)` |

**Корабль V2 (`ShipPhysicsProfile.Default`):** DryMass 50, FuelMass 50, Thrust 0.45, ExhaustVelocity 0.54 AU/с, MaxSpeed 0.02 AU/с, SpeedAcceleration 0.0045 AU/с², Δv = 0.37429947750237047 AU/с, mdot = 0.45/0.54 = 0.833333/с, полный бак 60 с, a₀ = 0.0045, пустой 0.009 AU/с²; полная тяга 0.0248 g, максимальный разворот на MaxSpeed при ω = 1.8 рад/с — 0.198 g. Пороги предупреждения 6 g / критический 9 g сохранены.

**Орбиты G-звезды (μ☉):**

| a, AU | T, с | v = √(μ☉/a), AU/с | v физ., км/с |
|---:|---:|---:|---:|
| 0.4 | 151.7893 | 0.01655765 | 47.09 |
| 1.0 | 600.0 | 0.01047198 | 29.79 |
| 5.2 | 7114.6947 | 0.00459227 | 13.06 |
| 30 | 98 590.06 | 0.00191191 | 5.44 |
| 40 | 151 789.33 | 0.00165576 | 4.71 |

---

## 3. Разрешённые неоднозначности (в пользу физической корректности)

1. **`ScaleModelV2.Star()`** возвращает `(RadiusAu, MassSolar)`, а не `(RadiusSolar, MassSolar)`: в эскизе компактные объекты (NS/BH) смешивали радиус в км/AU с R☉. Теперь `StarRadius(BlackHole) = 150 км в AU`, `StarRadius(NeutronStar) = 12 км в AU`; `StarRadius(G) = 1 R☉`.
2. **`StationDockSpeedAu`**: 0.05 км/с — физическая скорость (как в примере «0.83 м/тик»); в ядре время — игровые секунды, поэтому скорость ×κ: `0.05/AuKm·52596 = 1.7577e-5 AU/с` (а не 3.342e-10 AU/физическую секунду).
3. **Внутренняя граница орбит:** `a_min = max(10·R★, 0.01, 0.45·√(M★/M☉))` AU — у G-звезды внутренняя планета 0.45–0.61 AU (Меркурий-подобная зона), у O-звезды 2.0–2.7 AU (вне звёздного envelopes и коридора суперкруиза), у M-звезды 0.28–0.38 AU. `MaxOrbit = 40 AU` (диапазон 0.3–40 AU; Нептун — 30, край — 40).
4. **Масштабирование шагов орбит:** эскиз умножал все `a_i` на `a_max/a_{n−1}`, что при больших шагах опускало внутреннюю планету ниже `a_min` (вплоть до звезды). Реализовано сжатие логарифмов отношений к `ln(1.25)`: `l_i' = l_min + (l_i − l_min)·s`, `s = (ln(a_max/a_0) − n·l_min)/(Σl_i − n·l_min)`. Внутренняя полуось не сдвигается, `a_i/a_{i−1} ≥ 1.25` гарантировано для всех пар, `a_{n−1} ≤ 40 AU`.
5. **Эксцентриситет:** `e = Round(U(0, a < 1.5 ? 0.12 : 0.20), 4)` — все `e ≤ 0.2` (ближние орбиты круглее); наклонение `±0.06` рад.
6. **Взаимный Хилл ≥ 8:** для газовых гигантов и ледяных планет строгий критерий ≥ 8 несовместим с 12 планетами в 0.45–40 AU (даже Юпитер–Сатурн дают ≈ 5.5). Правило `a_i/a_{i−1} ≥ 1.25` обеспечивает взаимный Хилл > 1.5 для любых типов и ≥ 8 для пар каменистых/землеподобных планет (проверяется тестом).
7. **Период станции:** `a_st = clamp(∛(T_target²·μ_host/(4π²)), 1.25·R_host, 0.5·R_Hill)`, `T_target ∈ [100, 180]` с. Для близких к звезде планет `0.5·R_Hill` может ограничить `a_st`, и фактический период становится меньше 100 с (например, 44–54 с у внутренней планеты 0.45 AU), но всегда точно следует `T = 2π√(a³/μ_host)`. Это физическое следствие клампа Хилла.
8. **`ShipSpawn`** — `(0, 0, 40·1.3) = 52 AU`: за пределами максимального апоцентра орбит (40·(1+0.2) = 48 AU) и вне тормозных конвертов. В эскизе было 46 AU при MaxOrbit 45, что могло пересекаться с апоцентром внешней планеты.
9. **Спавн у станции:** `station + outward·10·R_st` (20 км от центра станции, как в доке). При 60 Гц и `k`-масштабе первый тик тяги — 187 км, поэтому ручной подлёт к 2-км станции в AU-единицах невозможен; стыковка — guided capture `G` в зоне 0.05 AU (как в §4.4 проекта).
10. **`EliteAligned` и `F/m`:** ускорение берётся как `F/m(t)`, поэтому при одинаковой тяге 0.6 вперёд и назад торможение по Δv чуть эффективнее разгона (масса меньше), и при скорости 0 топливо не жжётся. В golden-сценарии это и выход из локального фрейма дают остаточную скорость `0.00106014 AU/с` вместо точного нуля (см. §5).
11. **`OrbitGenerator`** больше не legacy: он делегирует в `OrbitGeneratorV2`; при `mu = null` берётся `ScaleModelV2.StarMu(system.Star)` (удалена случайная константа 640 SU³/с²).
12. **Сглаживание гравитации:** `1e-6 AU` (150 км) применяется в `Astro.SoftenedGravityAcceleration` ко всем телам; на поверхности Земли ошибка поля ~0.08 %, на орбитах ≥ 0.3 AU — < 1e-11. Внутри тел корабль не оказывается из-за свип-коллизий.

---

## 4. Новые и изменённые файлы/API

### 4.1. Орбитальная подсистема

| Файл | Что сделано |
|---|---|
| `src/Core/Systems/Orbital/ScaleModelV2.cs` (новый) | Все константы и формулы масштаба V2: `AuKm`, `SecondsPerGameSecond`, `MuSun`, `StandardGravity`, `Star()`, `StarRadius`, `StarMu`, `StarSurfaceGravity`, `Planet()`, `PlanetRadiusAu`, `PlanetMassSolar`, `PlanetMu`, `PlanetSurfaceGravity`, `PlanetSurfaceGravityG`, `PlanetEscapeSpeed`, `HillRadius`, `MinOrbitAu`, `StationOrbitRadius`, `LocalFrameRadius`, `BrakingEnvelopeFor`, `PhysicalKmPerSecond`, `PhysicalMetersPerSecondSquared`, `KmToAu`, `AuToKm`. |
| `src/Core/Systems/Orbital/SystemScale.cs` | Фасад V2 (`StarRadius`, `PlanetRadius`, `GravitationalParameter`, `GravitySoftening`, `DockingMargin`, `StationRadius`, `StationDockMargin`, `ApproachDecel`, `InnerOrbit` = 0.45 AU, `LocalFrameRadius`). Совместимость с `SystemFlightView` (`SystemScale.StationRadius`). |
| `src/Core/Systems/Orbital/OrbitalMechanics.cs` | `SolveKepler` — Галлей без клампа; `PositionAt`, `RadiusAt`, `VelocityAt`, `StateAt`; поворот `Rz(Ω)Rx(i)Rz(ω)`; валидация `e ∈ [0,1)`. |
| `src/Core/Systems/Orbital/OrbitGeneratorV2.cs` (новый) | Генерация архитектуры орбит V2 (сид `"orbit-arch-v2"`, элементы, `T = 2π√(a³/μ★)`). |
| `src/Core/Systems/Orbital/OrbitGenerator.cs` | Обёртка над `OrbitGeneratorV2`; `mu` — `double?` (по умолчанию μ★ системы); `DefaultGravitationalParameter = ScaleModelV2.MuSun`. |
| `src/Core/Data/StationData.cs`, `SystemBody.cs` | `StationData`: `Inclination`, `LongitudeOfAscendingNode`, `HostMu` (init-свойства). `SystemBody`: `Mu`, `MassSolar`. |
| `src/Core/Generation/StationGenerator.cs` | V2: `GenerateStation(StarSystemData, SystemBody host, double muStar)` — Кеплер вокруг хозяина, `T_target ∈ [100,180]`, наклон/узел/фаза из сида `"station-v2"`. |
| `src/Core/Systems/Orbital/StarSystemModel.cs` | V2-модель: `Mu`, `StarRadius`, `StarMassSolar`, `BodyVelocity`, `BodyState`, `StationVelocity`, `BodyMu`, `BodyMassSolar`, `BodyDensityKgM3`, `BodySurfaceGravity`, `BodySurfaceGravityG`, `BodyEscapeSpeed`, `HillRadius`, `ContactRadius`, `LandingApproachRadius`, `StationRadius`, `StationCaptureRadius`, `SpeedLimitAt` (кривая с `v_floor`), `SupercruiseSpeedLimitAt`; прежние `BodyPosition`, `StationPosition`, `DistanceToBody`, `DistanceToStation`, `LocalFrameBodyAt`, `LocalFrameRadius`, `DockRadius` (теперь `R + HullClearance`), `NearestBody` сохранены. |
| `src/Core/Generation/PlanetGenerator.cs` | `Gravity = Round(ScaleModelV2.PlanetSurfaceGravityG(type), 2)` вместо случайного гаусса. |

### 4.2. Физика

| Файл | Что сделано |
|---|---|
| `src/Core/Systems/Physics/GravitySolver.cs` (новый) | `Acceleration(model, position, time)` — звезда + все планеты; `StarAcceleration`; `ThrustAcceleration(profile, orientation, localThrust, fuel)`. |
| `src/Core/Systems/Physics/Astro.cs` | `PointMassAcceleration`, `HillRadius`; проверка `softening ≥ 0`; комментарии единиц V2. |
| `src/Core/Systems/Physics/GForce.cs` | `StandardGravity = ScaleModelV2.StandardGravity` (0.1816013122 AU/с²); комментарии proper acceleration. |
| `src/Core/Systems/Physics/ShipPhysicsProfile.cs` | `Default` V2 (0.45 / 0.54 / 0.02 / 0.0045). |
| `src/Core/Systems/Physics/Quaternion.cs` | `Slerp` (кратчайшая дуга) для ориентаций посадки. |

### 4.3. Столкновения, посадка, симуляция

| Файл | Что сделано |
|---|---|
| `src/Core/Systems/Orbital/CollisionSystem.cs` (новый) | `ContactKind`, `Contact`, `SweepSphere`, `FindEarliest` (относительный отрезок тика; порядок star → planets → station; при равном t побеждает раньше проверенное тело). |
| `src/Core/Systems/Planets/PlanetTerrain.cs` (новый) | Детерминированный сферический рельеф (4 октавы value/ridged noise, целочисленный хеш, без `System.Random` и тригонометрии), `Elevation01`, `ElevationKm = 0.35·Elevation01`, `HeightAu`, `SurfaceRadiusAu`. |
| `src/Core/Systems/Planets/LandingSite.cs`, `LandingSiteGenerator.cs` (новые) | Квантование lat/lon 0.5°, сид площадки, спиральный поиск суши (24 ячейки, `Elevation01 ≥ 0.62`) для Oceanic/Jungle, иначе `Pad` на 0.62; курс `(seed >> 11) % 360`. |
| `src/Core/Systems/Planets/LandingProfile.cs` (новый) | Таймлайны `SampleDescent` (8 с) и `SampleTakeoff` (4 с), стоимости 1.5 / 2.5 массы, пороги `MaxTouchdownSpeed 5e-4`, `MaxTouchdownRadialSpeed 2.5e-4`, `CrashSpeed 5e-3`. |
| `src/Core/Simulation/LandingPhase.cs`, `LandingSiteKind.cs`, `LandingSnapshot.cs`, `TakeOffCommand.cs` (новые) | Состояние/снимок посадки, команда взлёта. |
| `src/Core/Simulation/WorldSimulation.cs` | V2-константы, `SupercruiseMaxSpeed = 1.0`, `SupercruiseAcceleration = 4.0`, `ShipSpawn = 52 AU`; `Advance` с фазами посадки; `IntegratePhysics` (Newtonian Verlet, Elite F/m + лимитер, Supercruise кривая/сброс); `UpdateLocalFrame` с преобразованием скорости; `ResolveContacts` / `ResolvePlanetContact` / `ResolveStationContact` / `DestroyShip`; `ApplyDockStation` guided capture; `StepComputer` SPEED-порт 0…1000 (доля от MaxSpeed в промилле); ограничения команд в посадке/взлёте. |
| `src/Core/Simulation/WorldSimulation.Landing.cs` (новый partial) | `ApplyDock` (условия, 40R, списание 1.5), `ApplyTakeOff`, `AdvanceLanding`, `CompleteLanding`, `CompleteTakeOff`, `BeginTouchdown`, `LookRotation`, `HeadingVector`, публичные `LandingPhase`, `LandingBodyIndex`, `LandingProgress`, `LandingAltitudeKm`, `LandingEntryHeat`, `CurrentLandingSite`. |
| `src/Core/Simulation/SimulationSnapshot.cs` | Последнее поле `LandingSnapshot Landing`; комментарии единиц/активной системы отсчёта. |
| `src/Core/Simulation/SnapshotDigest.cs` | `FormatVersion = "darkspace-snapshot-v5"`, `DecimalPlaces = 12`. |
| `src/Core/Simulation/CommandType.cs`, `TakeOffCommand.cs`, `Network/CommandCodec.cs` | `CommandType.TakeOff` в конце enum; encode/decode без payload. |
| `src/Core/Network/GameServer.cs` | Добавлен `InitializeShip(position, velocity)` (делегирует в симуляцию; нужен для интеграционного теста энергии вдали от планет). |

---

## 5. Модель столкновений и посадки (ядро)

**Тик (`Advance`):**
1. Применить очередь команд (в порядке поступления).
2. Если `Destroyed` — ничего; иначе если `LandingPhase is Descent or Takeoff` — `AdvanceLanding(dt)`; иначе если не в доке/не на поверхности — `IntegratePhysics(dt)`.
3. `StepComputer()`, `SimTime += dt`, `Tick++`; если `Landed`/док — `UpdateDockedPosition()` (позиция = позиция родителя + смещение, скорость/G = 0).

**Контакты (все режимы полёта):** после интегрирования вызывается `ResolveContacts(shipStart, shipEnd, shipInertialVelocity, t0, t1)`. Свип идёт по относительному отрезку `ship − body(t)` (тела движутся по Кеплеру). Точка контакта — `bodyPos(t1) + normal·radius + normal·1e-12` (на сфере тела в конце тика; исключена ошибка кривизны орбиты при больших dt).

| Контакт | Условие | Результат |
|---|---|---|
| Звезда | любая скорость | `Destroyed = true`, позиция на `R★ + HullClearance` |
| Газовый гигант | любая скорость | `Destroyed = true` |
| Планета (твёрдая) | `RelativeSpeed ≤ 5e-4` и `ClosingSpeed ≤ 2.5e-4` | `BeginTouchdown` → `Landed` на `R + Elevation` (без 8-с таймлайна) |
| Планета | `5e-4 < RelativeSpeed ≤ 5e-3` | Отскок: касательная ×0.5, нормаль ×0.25 (в EliteAligned скорость вдоль носа = `0.25·ClosingSpeed`) |
| Планета | `RelativeSpeed > 5e-3` | `Destroyed = true` |
| Станция | `RelativeSpeed > 5e-4` | `Destroyed = true` |
| Станция | `RelativeSpeed ≤ 5e-4` | Отскок (Newtonian: касательная ×0.5, нормаль ×0.25; EliteAligned: скорость 0) |

**Посадка (`DockCommand`):** отклоняется, если `Destroyed`, идёт посадка/взлёт, уже в доке/на поверхности, активен суперкруиз, нет цели, цель — газовый гигант, `Fuel < 1.5 + 2.5 = 4.0`, дистанция > `40·R` (коридор). При старте: `approachDir = normalize(pos − bodyPos)`, площадка `LandingSiteGenerator.Resolve`, `h0 = max(0, dist − R − Elevation)`, `ResetKinematics`, `Fuel −= 1.5`, `LandingPhase = Descent`, `elapsed = 0`, ориентации `initial → nadir → landed`. `DockedBodyIndex` выставляется только в `CompleteLanding` (по завершении 8 с, 480 тиков при 1/60). `Landed`: `DockedBodyIndex = BodyIndex`, позиция = `BodyPos + siteDir·(R + Elevation)`, скорость/G = 0, `Landed`-снимок с `Progress = 1`, `AltitudeKm = 0`, `EntryHeat = 0`, `SurfaceGravityG = PlanetData.Gravity`; `Move/Rotate/SetTarget/Dock/DockStation/Jump/Supercruise` игнорируются.

**Взлёт (`TakeOffCommand`):** только в `Landed`, требует `Fuel ≥ 2.5`, списывает 2.5, `LandingPhase = Takeoff`, `DockedBodyIndex = −1`; по завершении 4 с (240 тиков) — позиция на `40R` по направлению площадки, `LandingPhase = None`, скорость 0; если точка `40R` лежит в локальном фрейме планеты (хозяин станции: `max(2.5·a_st, 8R) ≫ 40R`), корабль сразу привязывается к фрейму с нулевой относительной скоростью, чтобы не получить скачок скорости планеты на следующем тике. `InitializeShip`/`SetCurrentSystem` сбрасывают посадку и док.

**Автосброс и лимитер:**
- `SpeedLimitAt`: `min(maxSpeed, √(v_floor² + 2·ApproachDecel·max(0, clearance)))` по звезде (`v_floor = 0.05·R★`), планетам (`0.05·R`) и станции (`1.7577e-5 AU/с`); при `clearance ≥ 0.04444 AU` — `maxSpeed`.
- `SupercruiseSpeedLimitAt`: `min(1.0, √(MaxSpeed² + 2·4.0·max(0, c_min − 0.04444)))`; при `c_min ≤ c_norm` возвращает `MaxSpeed`.
- В суперкруизе скорость клампится к кривой (до 3 итераций предиктора), позиция — трапецией; если после шага `SpeedLimitAt < MaxSpeed` или `Fuel == 0` — автосброс: `_speed = min(speed, SpeedLimitAt)`, позиция доигрывается шагом `nose·_speed·dt`, затем свип-контакты. `GForce = 0` на всех тиках суперкруиза, включая тик сброса.

---

## 6. Снимок, digest v5, golden

- `SnapshotDigest.FormatVersion = "darkspace-snapshot-v5"`, `DecimalPlaces = 12` (1e-12 AU ≈ 0.15 м; прежние 6 знаков = 150 км скрывали и поверхность планет, и станцию 2 км).
- В `SimulationSnapshot` последним параметром добавлен `LandingSnapshot Landing` (в `None`: `Phase = None`, `BodyIndex = -1`, остальные поля нулевые). JSON-схема снимка изменилась → digest зависит от `Landing`.
- `SimulationSnapshot.Speed/Velocity` — в активной системе отсчёта (инерциальная вне локального фрейма; относительная в `EliteAligned`-фрейме планеты; ноль в доке/на поверхности). `Position` всегда инерциальная (AU).
- `StepComputer`: SPEED-порт ВМ — `Round(clamp(speed / MaxSpeed, 0, 1) · 1000)` (0…1000; в суперкруизе насыщение 1000).

**Golden flight (`SimulationReplayTests.EliteFlight_MatchesReviewedGolden`, seed `0x51A7`, 660 тиков 1/60, `EliteAligned`, сценарий: 0.6 тяга 0–5 с, pitch 0.4/roll 0.25 на 1–3 с, −0.6 на 5–10 с, coast 1 с):**

| | Было (v4, вариант C, SU) | Стало (v5, V2, AU/κ) |
|---|---|---|
| Hash | `e8b1b987e593fae67129462f08bdd52e46760ae307a3605bd2e11ed46c7844a8` | `413e1644d1e697bd0806968b04cbaa3daf16f7644daac5b4ede5d49c3a23471d` |
| Формат | `darkspace-snapshot-v4`, 6 знаков | `darkspace-snapshot-v5`, 12 знаков, поле `Landing` |
| Speed | 0 | `0.0010601398425966898 AU/с` (≈ 3.0 км/с физ.) |
| Fuel | 45.0 | `45.000000000000284` (5.0 массы израсходовано: 10 с · 0.6 · 0.45/0.54) |
| Supercruise / Landing | false / — | false / `None` |
| Destroyed | false | false |
| Position | ≈ 4.7 SU от спавна | `(-0.28206732258909994, -0.1430664299396247, 0.06300142174252557)` AU |

Почему Speed не ноль: корабль стартует в 20 км от станции в локальном фрейме планеты-хозяина; на ~55-м тике он выходит из зоны фрейма, и скорость преобразуется `v_inertial = v_rel + v_планеты` (скорость планеты ~0.0148 AU/с добавляется физически непрерывно — без «кикa», но и без потери импульса); лимитер у планеты держит скорость около 0.015 AU/с; за 5 с торможения −0.6 тягой `F/m(t)` гасится ~0.0136 AU/с (масса падает, торможение чуть эффективнее разгона), остаётся `0.00106014 AU/с`; при этом двигатель работает все 10 с и расходует ровно 5.0 массы. Hash проверен вручную по трассировке сценария и зафиксирован литералом; автообновление запрещено.

---

## 7. Тесты и результаты

- Новые файлы тестов (число тест-кейсов в прогоне): `ScaleModelV2Tests` (7), `OrbitGeneratorV2Tests` (13, включая 8 параметризованных классов/планов), `StationOrbitV2Tests` (5), `GravityV2Tests` (9), `CollisionSystemTests` (8), `CollisionResponseTests` (9), `LandingTests` (10), `DigestV5Tests` (7), `V2TestKit` (хелперы).
- Миграция существующих: `SystemScaleTests`, `OrbitalMechanicsTests`, `ScalePhysicsTests`, `PhysicsLawsTests`, `PhysicsAuditTests`, `FlightModelTests`, `NavigationDockingTests`, `SimulationReplayTests`, `WorldSimulationTests`, `StationTradingTests`, `CommandCodecTests` (+`TakeOffCommand`/`DockStationCommand`), `tests/IntegrationTests/MultiplayerLoopbackIntegrationTests` (спавн/питч/энергия в Newtonian вдали от планет).
- Проверяемые инварианты: золотая таблица Кеплера (`e=0.3, M=1 → E=1.28809131321184`, `r=0.916313709295495`, `vx=−1.04800830504994`, `vy=0.290408668684657`), сетка Галлея до `e=0.999`, `VelocityAt` vs vis-viva/момент/энергия/конечная разность, `T²/a³ = 4π²/μ★` (rel err < 1e-11), `g = μ/R²` и `v_esc` для всех типов, Кеплер станции, сохранение энергии/момента/радиуса velocity Verlet (star-only < 1e-8, WorldSimulation с планетами < 1% / 1e-3 / ±2 %), `Δv` Циолковского через `WorldSimulation.Advance`, отсутствие туннелирования при `dt = 0.5–1 с`, локальный фрейм (вход/выход без кикa, GForce без спайка), суперкруиз (0.125/0.375 AU, автоторможение и сброс на `c_norm`, `GForce = 0`, отказы), посадка/взлёт (480/240 тиков, топливо 1.5/2.5, инварианты снимка, детерминизм площадки, вода → `Pad`), digest v5 (12 знаков: `Position + 1e-11` меняет hash, `BitIncrement(Fuel)` нет; `Landing` влияет), детерминизм повторов.

**Результаты проверок (локально, Windows, .NET 8):**
- `dotnet build DarkSpace.sln` — успешно, **0 предупреждений, 0 ошибок**.
- `dotnet test DarkSpace.sln` — **UnitTests: 588 пройдено, 0 не пройдено; IntegrationTests: 13 пройдено, 0 не пройдено**.
- Кроссплатформенный golden (Windows + Linux CI) локально не проверялся; при расхождениях libm на 12 знаках допустимо снизить `DecimalPlaces` до 11 (1e-11 AU = 1.5 м), но не до 6.

---

## 8. Что осталось сделать представлению (не входило в зону ядра)

Ядро теперь отдаёт корректные AU/секунды/радиусы, но `SystemFlightView`, `ShipHud`, `SystemMapOverlay`, `StarSystemView` ещё используют старые константы и форматы, рассчитанные на SU (вариант C). Необходимо:

1. **Полосы масштаба O / P / L** (подробно §2.10 и §4.5 `docs/physics-fix-scale-landing.md`):
   - O (орбита, 1 ед. = 1 AU, origin — корабль/камера, near `clamp(0.05·d_clear, 1e-4, 0.01)` AU, far 100 AU): звезда `R★` AU, планеты `R` AU (субпиксель — нужны маркеры), станция 2 км — маркер; пыль/сканер в AU (`ScannerRange = 45 AU`, лог-шкала).
   - P (планета-центрическая, 1 ед. = 1 км, внутри `2.5·a_st` или `LocalFrameRadius`): позиция `(bodyPos − shipPos)·AuKm` в double → float; радиус планеты в км (единичный `SphereMesh` + `Scale`), станция 2 км; near/far по таблице §2.10 (near `clamp(0.02·clearance_km, 0.005, 20)`, far `max(3e6, 2·r_H_km)`).
   - L (посадка, 1 ед. = 1 км, origin — площадка): fallback-оверлей `landing_descent.gdshader`/биомный `landing_*_terrain.gdshader` с `progress` из `Landing.Progress`, `seed = PlanetData.Seed % 100000`; HUD-альтиметр/координаты/`g` из `LandingSnapshot`.
2. **Камера и тряска:** `Near/Far` и `EyeOffset` (O — 0/1e-8 AU, P/L — ~0.02 км), FOV-kick по `Speed/MaxSpeed` (в суперкруизе 0), дрожание в единицах полосы; убрать старые `Near=0.01`, `Far=40000`, `EyeOffset=0.002` как AU-константы.
3. **Пыль/шейдеры:** в O — бокс ~0.5 AU, шарды `1e-4×1e-4×0.02 AU`, скрывать в суперкруизе и при `Landing.Phase != None`; сид планетных шейдеров — `PlanetData.Seed` (а не `WorldSeed % 7919`); проверить `star_corona` (6·R★ теперь 0.028 AU для G, 0.28 AU для O) и атмосферные оболочки 1.05R.
4. **HUD/оверлеи:** `ShipHud` — шкала 0…0.02 AU/с (в суперкруизе 0…1.0), формат скоростей `0.0000 AU/с` (или км/с физ.), дистанции: `< 0.01 AU → км`, иначе AU; `RemainingDeltaV` — AU/с; в посадке вместо скорости — высота/вертикальная скорость. `SystemMapOverlay` — радиусы в км, гравитация `g`, дистанции км/AU, скорость `0.0000`/`0.00 AU/с`.
5. **Команды/подсказки:** `F` — если `s.Landing.Phase == Landed` → `TakeOffCommand`, иначе `DockCommand`; `G` — `DockStationCommand`; в `Descent/Takeoff` блокировать Move/Rotate/SetTarget/Dock/G/Jump/Supercruise (слать нулевые Move/Rotate один раз); в `Landed` игнорировать полётные команды, `F` — взлёт. Заменить в `_targetInfo` проверку `distance <= _model.DockRadius(i)` (это контактный радиус `R + 20 м`) на `LandingApproachRadius(i) = 40·R` и текст «F: заход на посадку» (для газового гиганта — «посадка невозможна»); для станции — `StationCaptureRadius = 0.05 AU` («G: стыковка»).
6. **Спавн/карта:** `SystemFlightView` использует `SystemScale.StationRadius` — теперь 1.337e-8 AU, поэтому любые старые множители/пороги в представлении нужно пересмотреть; `StarSystemView` (обзорная карта) — маркеры постоянного пиксельного размера, орбиты в AU, не смешивать с физическим рендером.
7. **Проверка визуала:** movie-capture полос O/P/L в Compatibility/ANGLE (RDP), отсутствие z-fighting и «проваливания» камеры; headless smoke.

---

## 9. Ограничения и честные оговорки

- κ-сжатие (1 игровая секунда = 14.61 физических часа) — игровая условность, но все законы в игровых единицах точны; поверхностная гравитация `g⊕ = 0.1816 AU/с²` означает свободное падение с высоты R⊕ за ~1.3 тика, поэтому заход на посадку — автопилот ядра, а не ручной ньютоновский полёт.
- Станция — далёкая кеплерова орбита в пределах 0.5 R_Hill (для Земли на 1 AU — 0.00493 AU ≈ 0.5 R_Hill, T ≈ 120 с = 73 физ. суток в эквивалентности), а не низкая орбита; для близких к звезде планет период станции может быть 40–60 с из-за клампа Хилла.
- Стыковка со станцией — guided capture в зоне 0.05 AU (без ручного подлёта на км-скоростях при 60 Гц); столкновение со станцией без команды — отскок (≤ 5e-4 AU/с) или разрушение.
- Модель — двухтельная (patched conics): планеты и станция движутся по аналитическому Кеплеру, взаимные возмущения планет не моделируются; корабль в `Newtonian` чувствует гравитацию звезды и всех планет, но не станции (её масса не задана).
- `Newtonian` не имеет локального фрейма и лимитера подлёта; безопасность обеспечивается свип-коллизиями (мягкое касание → посадка, среднее → отскок, быстрое → разрушение).
- Golden v5 — baseline новой физики, а не эталон «идеального ощущения»; при любых изменениях физики hash пересматривается вручную с трассировкой сценария.
