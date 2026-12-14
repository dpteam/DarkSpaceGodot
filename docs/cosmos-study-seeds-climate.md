# Dark Space — сиды, климат/биомы и аркадная орбитальная модель: исследование и проект

**Дата:** 2026-12-14
**Статус:** design-only. Создан только этот файл; исходники, тесты, шейдеры, конфиги и другие документы не менялись; `dotnet build/test` не запускались.
**Область аудита:** `src/Core/Utils/{SeedHelper,DeterministicRandom}.cs`, `src/Core/Generation/*`,
`src/Core/Data/{GalaxyData,StarSystemData,PlanetData,Enums}.cs`, `src/Core/Systems/Orbital/*`,
`src/Core/Systems/Physics/{Astro,ShipPhysicsProfile,GForce}.cs`, `src/Core/Simulation/{WorldSimulation,SimulationSnapshot,SnapshotDigest,SimulationReplay}.cs`,
`src/Gameplay/{GameContext,GameSession}.cs`, `src/Gameplay/Ship/{SystemFlightView,SystemMapOverlay}.cs`,
`src/Gameplay/Universe/StarSystemView.cs`, `src/UI/Menus/{MainMenu,UniverseOverview}.cs`, `src/UI/Widgets/PlanetVisuals.cs`,
`assets/shaders/*.gdshader`, тесты `tests/UnitTests/*`, `tests/IntegrationTests/*`.
**Документы-основания:** `AGENT.md`, `MEMORY.md`, `docs/scale-physics-plan.md`, `docs/landing-plan.md`,
`docs/unification-plan.md`, `docs/gameplay-audit.md`, `docs/portal-transition-feasibility.md`,
`docs/cosmos-study-generation.md`, `docs/cosmos-study-physics.md`.

**Видение владельца (контур SEEDS/CLIMATE):** вселенная — детерминированные математические функции от
64-битного зерна, а не симуляция физики; иерархия сидов «вселенная → звезда → планета → подсистемы»;
орбиты визуально разнообразны, но период у планет системы одинаковый (~30 мин реального времени);
климат — простой выбор биома по расстоянию до звезды, а не климатическая модель; вращение вокруг оси
даёт цикл дня и ночи; гравитация и поведение корабля — скриптовые параметры; атмосфера — визуальные и
LOD-параметры; переход космос→поверхность — бесшовная смена LOD и эффектов; масштаб ценой отказа от
глубокой физики. Это **дополнение и уточнение**, а не отмена реалистичного направления из
`cosmos-study-physics.md`/`cosmos-study-generation.md`; в §6.5 сформулирована единая гибридная позиция.

---

## 0. Краткое резюме (TL;DR)

1. **Что уже есть.** Детерминированная цепочка сидов `worldSeed → galaxy(SeedHelper.Combine "galaxy") →
   system("system") → planet("planet")`; `OrbitGenerator("orbit")`, `StationGenerator("station")`.
   `DeterministicRandom` — SplitMix64, `SeedHelper.Combine` — FNV-1a для строк + SplitMix-микс.
   Масштаб — вариант C из `scale-physics-plan.md` уже в коде (`InnerOrbit 200`, `OrbitRatio 1.4`,
   радиусы планет `0.012–0.24 SU`, звёзд `0.6–3.0 SU`, суперкруиз, локальный фрейм).
   Орбиты — честный эллиптический Кеплер с `e ≤ 0.28/0.4`, `|i| ≤ 0.16 рад`, периодом
   `T = 2π√(a³/μ_звезды)` (G: от **702.5 с** у планеты 0 до **181 029 с / 50.3 ч** у планеты 11).
2. **Главные разрывы с видением:**
   - **климата нет вообще:** тип планеты — случайный бросок `PlanetGenerator.PickPlanetType` (± флаг
     горячей звезды O/B/A), температура — `BaseTemperature(type) + Gauss(0,40)`; расстояние до звезды,
     светимость и радиация на тип/температуру не влияют;
   - **вращения планет и дня/ночи нет:** `SystemFlightView.UpdatePlanets` двигает сферы по орбите и
     задаёт `sun_direction`, но `Basis` планет не вращается; анимации шейдеров идут от `TIME`, а не от
     `SimTime`; в старой карте `StarSystemView` есть свой `_simTime += delta * _timeScale` и
     `RotateY(delta*0.6f)` — второй, несинхронизированный источник времени;
   - **сид планеты в полёте не равен `PlanetData.Seed`:** `SystemFlightView` задаёт
     `(WorldSeed % 7919) + i·13.37f`, меню — `(planet.Seed % 1_000_000)/1_000_000.0`; одна планета
     выглядит по-разному в меню, полёте и будущей посадке;
   - **атмосфера — только аддитивный ореол** `planet_atmosphere.gdshader` у части типов
     (`HasWater || Clouds > 0.15`); численных плотности/давления/состава/шкалы высот нет;
   - **посадки и сцены поверхности нет:** `DockCommand` при `distance ≤ R + 0.01 SU` мгновенно
     «пристыковывает» корабль к сфере и вешает на орбиту (`DockedBodyIndex`); газовые гиганты тоже
     «садятся»; `LandingPhase`/`PlanetTerrain`/`LandingSceneView`/`PlanetDynamics` из `landing-plan.md`
     — только проект; существующие `landing_*` — полноэкранные 2D `canvas_item`-прототипы;
   - **гравитация планеты не используется:** `PlanetData.Gravity` — независимое гауссово число,
     в полёте/посадке не применяется; `PlanetDynamics` пока не существует.
3. **Предлагаемая иерархия сидов — аддитивный слой, не ломающий legacy.** Сохраняем `PlanetData.Seed`
   как корень планеты (для legacy-систем это старый `Combine(system.Seed,"planet",i)`; для новых
   октодерево-звёзд — `Derive`). Подсистемы получают **числовые домены + версию**:
   `SeedDerivation.Derive(parent, SeedDomain.Terrain, 0)`, `Biome`, `Climate`, `Atmosphere`, `Rotation`,
   `Flora`, `Fauna`, `Poi`, `Name`, `ShaderSeed`, `LandingSite`. Для фиксированных `(parent, domain,
   version)` отображение `index → seed` — **биекция** (доказательство в §2.3), без строковых хэшей,
   `float` и `Math.*` в дискретных решениях; версия контента пишется в сейв.
4. **«18 квинтиллионов планет».** `2^64 = 18 446 744 073 709 551 616 ≈ 1.84·10^19` — размер пространства
   сидов, а не перечислимого контента. Legacy-каталог: `256 × ≤400 × ≤12 = 1 228 800` планет. Формальный
   максимум с `StarKey` из `cosmos-study-generation.md` (`8+4+42+10 = 64` бита) + 12 планет на звезду:
   `256 × 2^42 ячеек × 1024 звезды × 12 ≈ 1.38·10^19` слотов — почти 2^64, но это адресное
   пространство; реально населённый контент будет `256 × ~2^20 звёзд × 12 ≈ 3.2·10^9` планет, а
   хранить/генерировать всё равно можно только текущую систему и кэши.
5. **Орбиты — гибрид через `OrbitStyle`.** Одна формула
   `T_i = T_ref · (a_i/a_ref)^(1.5·γ)`: `Kepler` (`γ=1`, `T_ref=2π√(a_ref³/μ)`, текущий код — по
   умолчанию, бит-в-бит), `NormalizedKepler` (`γ=0.25`, `T_ref=1800 с` → **899–3603 с = 15–60 мин**,
   `v_ср = 1.40–14.12 SU/с`) и `Uniform` (`γ=0`, ровно **30 мин** у всех, `v_ср = 0.70–28.27 SU/с`).
   Геометрия, масштаб, локальный фрейм и стыковка не меняются; меняется только параметризация времени
   в `OrbitalMechanics`. **Важное следствие:** при `Uniform` внешние планеты движутся быстрее
   `MaxSpeed = 4 SU/с`, поэтому без «захвата» суперкруиза в локальный фрейм подойти к ним нельзя;
   `NormalizedKepler` даёт тот же эффект для планет дальше ~6-й орбиты. Поэтому `Kepler` остаётся
   дефолтом, а аркадные стили включаются опцией и требуют относительного подхода.
6. **День/ночь** — чисто визуальное вращение сферы: `PlanetRotation` из под-сида (`θ0`, видимый период
   `600–1800 с`, направление, наклон оси `0–30°`), `θ(t) = θ0 + s·2πt/T_rot`; `SystemFlightView`
   выставляет `Basis` меша, шейдеры уже считают шум в объектном пространстве и умножают нормаль на
   `MODEL_MATRIX`, поэтому терминатор сам «поедет» по поверхности. В снимок и golden это не входит.
7. **Климат простой и целочисленно-детерминированный:** `T_eq_K = 300·√(r0(star)/a_SU)`,
   `r0 = 200·√L(star)` (G: 200 SU, O: 1000, M: 63.2), парниковый сдвиг `15..70 K` из сида,
   квантование до 0.1 K; дальше пороги по температуре + радиация + давление/влажность из сида →
   `PlanetType` + `BiomeId` + `AtmosphereProfile` + `habitability 0..100`. Для G-звезды это даёт
   горячую/умеренную внутреннюю зону (слоты 0–2) и ледяную внешнюю (слоты 4+), для O/B/A — горячие
   миры внутри и умеренные в середине, для M — в основном холодные. В фазе 1 климат — **надстройка**:
   legacy `PlanetData.Type` не меняется (golden цел), биом/температура/атмосфера выводятся из
   `(PlanetData.Seed, star, a, slot)` и согласованы между картой, полётом, меню и посадкой; полная
   замена классификатора на климатический — осознанный `v5`/`ContentVersion = 2`.
8. **Скриптовая физика/атмосфера/LOD.** `g_пов = g₀·Gravity` (g₀ = 1.0 SU/с²) из типа+сида —
   только для посадки/ровера/взлёта и HUD; в орбитальном `Newtonian` гравитация планет не добавляется
   (как и в `landing-plan.md`). Корабль — `ShipPhysicsProfile` (тяга/макс. скорость/Δv) + модификаторы
   модулей; гравитационный ассист в обычном полёте не нужен. Атмосфера — `AtmosphereProfile`
   (плотность 0..1, шкала высот, цвета неба/тумана, облачность, aurora, breathable) на биом, который
   кормит `planet_atmosphere`, `atmosphere_daynight`, `clouds_water_daynight`, `clouds_ocean_scene`,
   `aurora_polar_scene`, `landing_descent` и будущие 3D `planet_sky`/`planet_terrain`. Бесшовность —
   лестница LOD (орбитальная сфера → 3D-патч/чанки в локальных км) с **одной подменой сцены на входе
   в атмосферу (~100 км) и на выходе**, спрятанной за засветкой/облачным слоем (`landing_overlay`) или
   проверенным порталом (`hint_screen_texture`, слой 90); настоящий бесшовный зум 10^9 — Phase 3 (L).
9. **Golden и тесты.** Дефолтные `Kepler` + legacy-планеты + визуальное вращение не меняют снимок:
   `darkspace-snapshot-v4` и golden `e8b1b987e593fae67129462f08bdd52e46760ae307a3605bd2e11ed46c7844a8`
   остаются. Любое изменение типа планеты 0 в системе (0,0) мира `0x51A7` меняет радиус планеты-хозяина
   станции → позицию спавна → golden. Поэтому смена дефолта на климатические типы/аркадные орбиты —
   только через `darkspace-snapshot-v5` с ручным ревью golden и обновлением
   `KeplerTable_GInnerOrbitPeriodAndSpeed` / `GeneratedOrbits_FollowKeplersThirdLaw_WithModelMu`.
10. **Порядок работ:** P0 (единство сида планеты + характеризационные seed-векторы, без снимка) →
    Phase 1 (иерархия сидов, климат/биом, вращение/день-ночь) → Phase 2 (`OrbitStyle` + захват
    суперкруиза + `PlanetDynamics`) → Phase 3 (посадка/LOD-переход по `landing-plan.md` Phase A/B/C).

---

## 1. Аудит существующего кода

### 1.1. Поток сидов и точные пути

| Шаг | Класс / файл | Сид и тег | Кто потребляет |
|---|---|---|---|
| Мир | `GameSession.WorldSeed`, `src/Gameplay/GameSession.cs`; `GameContext.DefaultWorldSeed = 0x4F4459414C555441UL` («ODYALUTA»), `src/Gameplay/GameContext.cs` | `ulong` | `GameServer`/`WorldSimulation`, меню, `MainMenu.RefreshBackground` |
| Новая игра | `MainMenu.OnNewGame`, `src/UI/Menus/MainMenu.cs:176` | `((ulong)GD.Randi() << 32) ^ GD.Randi()`; `GD.Randomize()` в `_Ready` | сид **не показывается и не задаётся вручную**; сохраняется в `WorldState.WorldSeed`; «Продолжить» вызывает `GameContext.StartNew(save.World.WorldSeed)` |
| Фон меню | `MainMenu.RefreshBackground`, `:223-240` | новый `GD.Randi()` → `DeterministicRandom` выбирает галактику `0..255`, систему, планету в **текущем** мире | `planet.Seed` → шейдер `(Seed % 1_000_000)/1_000_000.0f` |
| Галактика | `GalaxyGenerator.GenerateGalaxy(worldSeed, galaxyIndex)`, `src/Core/Generation/GalaxyGenerator.cs:43` | `SeedHelper.Combine(worldSeed, "galaxy", (ulong)galaxyIndex)` | `GalaxyData(Index, Name, Type, StarCount, Density, HasCentralBlackHole, Seed)` |
| Система | `StarSystemGenerator.GenerateSystem(galaxy, systemIndex)`, `:41` | `SeedHelper.Combine(galaxy.Seed, "system", (ulong)systemIndex)` | `StarSystemData(... Star, PlanetCount, HasAsteroidBelt, HasStation, Economy, ControllingFaction, X, Y, Z, Seed)` |
| Планета | `PlanetGenerator.GeneratePlanet(system, planetIndex)`, `src/Core/Generation/PlanetGenerator.cs:52` | `SeedHelper.Combine(system.Seed, "planet", (ulong)planetIndex)` | `PlanetData(Name, Type, Gravity, Atmosphere, TemperatureCelsius, HasLife, HasAggressiveFauna, HasFlora, Resources, Description, Seed)` |
| Орбита | `OrbitGenerator.GenerateOrbit(system, planetIndex, mu)`, `src/Core/Systems/Orbital/OrbitGenerator.cs:70` | `SeedHelper.Combine(system.Seed, "orbit", (ulong)planetIndex)` | `OrbitData(BodyIndex, SemiMajorAxis, Eccentricity, Inclination, Node, Periapsis, MeanAnomalyAtEpoch, PeriodSeconds, Seed)` |
| Станция | `StationGenerator.GenerateStation(system, R_host, 0)`, `src/Core/Generation/StationGenerator.cs:42` | `SeedHelper.Combine(system.Seed, "station")` | `StationData`; всегда вокруг планеты 0, если `HasStation` |
| Рынок | `StationMarket(economy, system.Seed)`, `src/Core/Systems/Economy/StationMarket.cs:36` | `Combine(seed, "market")` | котировки в снимке |
| Прочее | `RaceGenerator`, `CityGenerator`, `ShipGenerator`, `ItemGenerator`, `BlackHoleTravel`, `ReputationSystem`, `AlchemySystem` | `"races"`, `"race"`, `"cities"`, `"city"`, `"ship"`, `"item"`, `"blackhole"`, `"greet"`, `"alchemy"` | не входят в снимок полёта, но заморожены по тем же правилам |

**Порядок вызовов `DeterministicRandom` (важен: вставка нового броска сдвигает всё после него):**

- `GalaxyGenerator`: тип → имя → `starCount` → `density` → `hasBlackHole`. Диапазоны `starCount`:
  Spiral 120–400, Elliptical 150–350, Irregular 60–200, Dwarf 40–90, Ring 80–220, Lenticular 100–280,
  Peculiar 50–180. `Density` генерируется, но в коде нигде не используется.
- `StarSystemGenerator`: имя → спектральный класс (бросок 0..999: O<3, B<15, A<45, F<100, G<200,
  K<350, M<900, NS<940, BH<960, иначе Binary) → `planetCount` (у BH 1–3, иначе 1–12) → `hasBelt` 55 %
  → `hasStation` 65 % → экономика (6) → фракция (4) → позиция (радиус 2..40, для Spiral рукав
  `arm = NextInt(3)·2π/3`, `angle = arm + radius·0.35`, `y ∈ [-1.5,1.5]`; иначе угол 0..2π, jitter
  0.6..1.4, `y = Gauss(0, 2.5)`; координаты округляются до 4 знаков). Позиция — **последний**
  потребитель RNG.
- `PlanetGenerator`: тип → гравитация `Round(Gauss(1.0, 0.6) + (GasGiant ? 1.2 : 0), 2)` (мин 0.05) →
  строка атмосферы (случайный выбор из 8 текстовых шаблонов; у газового гиганта фиксированная) →
  температура `Round(BaseTemperature(type) + Gauss(0, 40), 1)` → `hasLife` (Oceanic/Jungle/Rocky,
  35 %) → агрессивная фауна (50 % от жизни) → флора (70 % от жизни, кроме Rocky) → ресурсы →
  описание.
- `OrbitGenerator`: jitter полуоси → эксцентриситет → наклон → узел → перицентр → средняя аномалия.
  Период считается от **неокруглённой** `a`, затем округляется до 4 знаков.

**Числа и хэши:** `SeedHelper.Combine(a,b,extra)` = `Mix(a)`, затем XOR с
`Mix(value + φ + (hash<<6) + (hash>>2))`, `φ = 0x9E3779B97F4A7C15`, `Mix` — финализатор SplitMix64
(два нечётных умножения и xorshift); `FromString` — FNV-1a 64 по `char` (UTF-16 code units).
`DeterministicRandom`: `NextUInt64` — SplitMix64, `NextInt` — `% range` (есть небольшое смещение по
модулю, для legacy это заморожено), `NextDouble` — 53 старших бита / 2^53, `NextGaussian` — Бокс—Мюллер
с кэшем `_spareGaussian`. Всё это чистая целочисленная/двоичная арифметика и детерминировано в C#.

### 1.2. Орбиты и масштаб (вариант C уже реализован)

`src/Core/Systems/Orbital/SystemScale.cs`:

| Параметр | Значение |
|---|---|
| `InnerOrbit`, `OrbitRatio`, `MaxOrbit` | 200 SU, 1.4, 9000 SU; `a_i = min(9000, 200·1.4^i)` |
| Big semi-axes 0…11, SU | 200.0, 280.0, 392.0, 548.8, 768.3, 1075.6, 1505.9, 2108.3, 2951.6, 4132.2, 5785.1, 8099.1 (jitter 0.95..1.08 → максимум ≈8747 < 9000) |
| `StarRadius` | O 3.0, B 2.6, A 2.2, F 1.7, G 1.4, K 1.0, M 0.6, Binary 1.6, NS/BH 0.05 SU |
| `PlanetRadius` | GasGiant 0.24, Ice 0.07, Oceanic 0.025, Jungle 0.022, Exotic/Toxic 0.018, Radioactive 0.016, Volcanic 0.015, Desert 0.014, Rocky 0.012 SU |
| `GravitationalParameter` (μ звезды) | O 1600, B 1350, A 1100, F 850, G 640, K 470, M 330, Binary 850, NS 2000, BH 2400 SU³/с² |
| `GravitySoftening` / `DockingMargin` | 0.05 / 0.01 SU |
| `StationRadius` / `StationDockMargin` / орбита станции | 0.006 / 0.008 SU; `R_orb = 1.5·R_планеты + 0.05` |
| Станция | кинематическая: `v ∈ 0.002..0.008 SU/с`, `T = 2πR_orb/v` (`TODO: [TECH]` TECH-005) |
| Локальный фрейм | `LocalFrameRadius(R) = max(2.5·R_orb, 8·R)`: Rocky 0.17 SU, GasGiant 1.92 SU |
| Лимитер | `min(maxSpeed, √(0.02² + 2·0.5·clearance))`, максимум при зазоре ≈16 SU |

`OrbitGenerator.GenerateOrbit`: `a = OrbitSemiMajorAxis(i)·jitter(0.95,1.08)` (`Round 4`);
`e = Round(NextDouble(0, 0.28),4)` (при `i ≥ 4` — `0..0.4`); `i = Round(NextDouble(-0.16,0.16),4)`
(±9.2°); `Ω, ω, M0` — `Round(NextDouble(0, 2π),4)`; `T = Round(Astro.OrbitalPeriod(mu, a),4)`.
`OrbitalMechanics.PositionAt(orbit, t)`: `M = wrap(M0 + 2πt/T)` → `SolveKepler(M, e)` (ровно 8 итераций
Ньютона) → `x = a(cosE − e)`, `y = a√(1−e²)·sinE` → `Rz(ω)·Rx(i)·Rz(Ω)`. Валидация требует
`PeriodSeconds > 0`, `0 ≤ e < 1`. `StarSystemModel` строит тела в цикле
`OrbitGenerator.GenerateOrbit(system, i, Mu)` + `PlanetGenerator.GeneratePlanet(system, i)` +
`SystemScale.PlanetRadius(planet.Type)`; станция — вокруг `_bodies[0]`, `Mu` звезды — единый для орбит
и гравитации корабля в `Newtonian`.

Периоды G-звезды (μ=640) из `docs/scale-physics-plan.md` и кода: 702.5, 1163.7, 1927.6, 3193.1, 5289.4,
8761.8, 14514, 24042.5, 39826.4, 65972.6, 109283.7, 181028.7 с (11.7 мин … 50.3 ч).

### 1.3. Планеты: типы, температура, гравитация, ресурсы

`PlanetGenerator.PickPlanetType(random, star)` — **чисто случайный выбор без учёта орбиты**:

| Бросок 0..99 | Тип |
|---|---|
| `< 22` | Rocky |
| `< 36` | `hotStar` (O/B/A) ? Volcanic : GasGiant |
| `< 48` | Ice |
| `< 58` | Oceanic |
| `< 68` | `hotStar` ? Volcanic : Desert |
| `< 78` | Toxic |
| `< 86` | Radioactive |
| `< 94` | Jungle |
| `≥ 94` | Exotic |

Следовательно, у G-звезды на внутренней орбите с равной вероятностью может оказаться Ice или
GasGiant, а на внешней — Jungle/Oceanic; «горячая звезда» лишь заменяет GasGiant/Desert на Volcanic.

`BaseTemperature(type)`, °C: Volcanic 400, Desert 80, Toxic 120, Radioactive 200, GasGiant −120,
Ice −160, Oceanic 15, Jungle 30, Exotic 50, Rocky 10; затем `+Gauss(0,40)` и округление до 0.1.
Гравитация: `Gauss(1.0, 0.6) + 1.2` для газового гиганта, минимум 0.05 (то есть «g» может быть 0.05 у
любой планеты). `Atmosphere` — только строка-описание состава («азота и метана», …), не число.
`HasLife`: только Oceanic/Jungle/Rocky и 35 %; флора/фауна — производные броски. Ресурсы: 1–3 общих
+ редкий с вероятностью по типу. Климатической логики, давления, радиации, широты, сезонов — нет.

### 1.4. Время, вращение, день/ночь

- `WorldSimulation` (`src/Core/Simulation/WorldSimulation.cs`): `SimTime` растёт на `deltaSeconds`
  фиксированного тика (1/60 в `SystemFlightView.FixedDelta`), `Tick` — счётчик. Время не ускоряется
  и не замедляется; период орбиты = реальные секунды сим-времени. `CaptureSnapshot` кладёт `SimTime`.
- `SetCurrentSystem(galaxy, system)` заново генерирует `GalaxyData` и `StarSystemModel`; конструктор
  `WorldSimulation(worldSeed, profile)` вызывает `SetCurrentSystem(0, 0)`. Поэтому golden-сценарий
  `SimulationReplayTests` (`Seed = 0x51A7`, 660 тиков) живёт в системе (0,0) галактики 0.
- `SystemFlightView.StartLocalHost` (`src/Gameplay/Ship/SystemFlightView.cs:143-169`): берёт
  `WorldSeed` из `GameContext`, ищет **первую** систему галактики 0 с `HasStation` (перебор
  `StarSystemModel.Create(galaxy, s)`), вызывает `_server.SetCurrentSystem(0, systemIndex)` и
  `_model = StarSystemModel.Create(galaxy, systemIndex)`; клиент получает снимки по loopback.
- `SystemFlightView.UpdatePlanets` (`:938-975`): `planetNode.Position = ToGodot(model.BodyPosition(i,
  s.SimTime) - s.Position)` (вычитание в `double` до `float`), `sun_direction = normalize(star −
  planet)`; **вращения планет нет**. Вращается только кольцо станции: `Basis = base.Rotated(Up,
  0.35·s.SimTime)`.
- Шейдеры планет: анимация (`speed`, `drift_speed`, `flow_speed`, `clouds_speed`, волны океана)
  использует `TIME` движка, а не `SimTime`; рисунок планеты задаётся сидом `(float)(WorldSeed % 7919)
  + i·13.37f`, который **не совпадает** с `PlanetData.Seed` и по-разному считается в меню. «День и
  ночь» на орбите — это только терминатор от `sun_direction` (свет звезды в мировых координатах);
  при движении планеты по орбите направление на звезду меняется, но собственного вращения и осевого
  наклона нет.
- `StarSystemView` (`src/Gameplay/Universe/StarSystemView.cs`) — отдельная старая 3D-карта (в главном
  потоке заменена оверлеем, см. `unification-plan.md`): собственные часы `_simTime += delta * _timeScale`
  (`:273`), `OrbitalMechanics.PositionAt(planet.Orbit, _simTime)`, визуальное `RotateY(delta*0.6f)`,
  `StandardMaterial3D`-сферы. Это второй источник времени и отдельный сид/палитра; трогать его логику
  для климата нельзя — данные должны приходить из `StarSystemModel`/снимка.

### 1.5. Представление планет и атмосфер

`SystemFlightView.BuildScene` (`:264-311`) и `CreatePlanetMaterial` (`:318-413`): сфера `SphereMesh`
радиуса `body.Radius` (48×24) с шейдером по `PlanetType`:

| `PlanetType` | Шейдер в полёте | Особенности |
|---|---|---|
| GasGiant | `gas_giant_storm.gdshader` | синус-warp полос, `seed`, `speed 0.7`, палитра; альтернативный `gas_giant_planet.gdshader` в полёте не используется |
| Oceanic | `earthlike_ocean.gdshader` | 3D value-FBM, океан/суша/облака, `sun_direction`, `seed`, `speed 1.0` |
| Jungle | `earthlike_planet.gdshader` | широтно-долготные ячейки, континенты/облака, `speed 1.0` |
| Volcanic | `boiling_planet.gdshader` | кора + магма (`boil_fbm`/`boil_ridged`), `heat 1.0` |
| Ice | `ice_planet.gdshader` | снег/лёд/океан/льдины, `diffuse_burley` (не unshaded), `speed 0.03` |
| Rocky, Desert | `barren_planet.gdshader` | кратеры + реголит, нормаль конечными разностями, `color_light/color_dark` |
| Toxic, Radioactive, Exotic (и fallback) | `planet_surface.gdshader` | value-FBM/ridged, эмиссия, `bands`, `sea_level`, `has_water`, `clouds_amount` |

Сид во всех случаях — `planetSeed` из `WorldSeed`, не `PlanetData.Seed`. У всех планетных spatial-
шейдеров шум объекта считается от `VERTEX` (`normalize(object_pos)`), а нормаль для света —
`mat3(MODEL_MATRIX) * n`; `sun_direction` — мировое направление на звезду (проверено в
`barren_planet`, `earthlike_ocean`, `planet_surface` и др.).

**Атмосфера:** `planet_atmosphere.gdshader` — `spatial`, `unshaded, blend_add, depth_draw_never,
cull_back, shadows_disabled`; униформы `atmosphere_color`, `sunset_color`, `intensity` (0.75),
`rim_power` (2.6), `density` (1.0), `sun_direction`. Добавляется дочерней сферой радиуса `R·1.05`
только если `palette.HasWater || palette.Clouds > 0.15f`, то есть для Ice, Oceanic, Toxic, Jungle,
Exotic; Rocky, GasGiant, Radioactive, Desert, Volcanic остаются без ореола, хотя `PlanetData.Atmosphere`
у них есть. `PlanetVisuals` (`src/UI/Widgets/PlanetVisuals.cs`) — только палитры `Deep/Land/High/
Atmosphere/HasWater/GasBands/SeaLevel/Clouds/Emissive/EmissiveColor` и цвета/энергия звезды; числовых
параметров атмосферы (плотность, шкала высот, туман) там нет.

**Спрайт/фон меню:** `planet_background.gdshader` (`canvas_item`, аналитическая сфера + FBM +
терминатор + облака + ореол + звёзды) — эталон визуала; сид в меню — `(planet.Seed % 1e6)/1e6`.

### 1.6. Посадка, поверхность и переход

- В коде **нет** сцены посадки: `DockCommand` (`WorldSimulation.ApplyDock`, `:966-988`) проверяет
  только `distance <= SystemModel.DockRadius(TargetBodyIndex)` (`R + 0.01`), сбрасывает кинематику,
  ставит `_dockOffset = направление_подхода·DockRadius`; далее `UpdateDockedPosition` каждый тик
  вешает корабль на орбиту планеты. Любая тяга (`ApplyMove`) сразу снимает `DockedBodyIndex`.
  Газовые гиганты не запрещены. Топливо/таймлайн/сайт/рельеф не участвуют.
- `docs/landing-plan.md` — **проект**: `LandingTuning`, `LandingPhase`, `LandingProfile`,
  `LandingSiteGenerator`, `PlanetTerrain`, `PlanetDynamics`, `LandingSnapshot`, `TakeOffCommand`,
  `LandingSceneView`, `LandingTerrainBuilder`, `planet_terrain.gdshader`, `planet_sky.gdshader`,
  `landing_overlay.gdshader` — в `src/`/`assets/shaders/` отсутствуют (проверено по каталогу).
  Целевые константы: заход с `40R` (диск 2.87°), 100 км → 25 км → 1.5 км → 0, 8.0 с спуска и 4.0 с
  взлёта, `DisplayKmPerSu = 500 000`, три полосы масштаба O (SU) / A (локальные км) / L (поверхность),
  смена сцены под маской `wash` на `Entry u = 0.18`.
- **Существующие террейн/атмосферные шейдеры** — `canvas_item`-реймарчи для 640×480, а не 3D-меши:
  `landing_descent.gdshader` (`progress`, `auto_descent_time 26 с`, `seed`, цвета льда/снега/моря),
  `landing_barren_terrain.gdshader` (`seed`, `quality` 1/2/3 = 24/40/64 шага, аналитические производные
  `bt_noised`, `fog_density`, `fog_color_a/b`), `landing_coast_terrain.gdshader`, `landing_forest_terrain.gdshader`,
  `landing_red_terrain.gdshader`, `landing_moon_terrain.gdshader`, `landing_sand_terrain.gdshader`,
  `landing_mountain_terrain.gdshader`, `water_coast_fill.gdshader`, `water_ocean.gdshader`,
  `clouds_ocean_scene.gdshader`, `aurora_polar_scene.gdshader`, `rover_camera_lunar.gdshader`.
  `atmosphere_daynight.gdshader` (`canvas_item`, `time_offset`, `use_sun_direction`, `sun_direction`,
  `ground_enabled`, `star_seed`, `sun_azimuth_speed`) — аналитическое Рэлеевское/Ми/озоновое рассеяние,
  диски солнца/луны, затмение, сумерки; `clouds_water_daynight.gdshader` (`canvas_item`, `seed`,
  `time_offset`, `sun_orbit_speed 0.08` → цикл ~78.5 с, `cloud_coverage`, `cloud_density`, волны,
  `quality` 12/20/32 шага). В игровом полёте они **не подключены** — это готовые визуальные
  заготовки для неба/океана/туманностей посадки.
- **Переход/портал:** `WarpOverlay` (слой 90, `fractal_portal.gdshader`, API `Play(duration, onComplete)`)
  и `Ps1Overlay` (слой 100) уже используются для смены сцен; `docs/portal-transition-feasibility.md`
  подтверждает под Compatibility/ANGLE, что `hint_screen_texture` на `ColorRect` в `CanvasLayer 90`
  захватывает 3D+нижние 2D-слои, не ловит сам себя, а постоянный оверлей на `root` переживает
  `ChangeSceneToFile`. Это готовый механизм «спрятать подмену кадра», если понадобится.

### 1.7. Замороженные контракты: тесты, digest, golden

- `SnapshotDigest.FormatVersion = "darkspace-snapshot-v4"`, `DecimalPlaces = 6`,
  `MidpointRounding.AwayFromZero`, `-0.0 → 0.0`, ordinal-сортировка ключей JSON, массивы без сортировки,
  `NaN/Inf` запрещены. `SimulationSnapshot` содержит `WorldSeed`, `Tick`, `SimTime`, `Position`, …,
  `SystemName`, `Economy`, `Faction`, `Computer`, `Supercruise`; **типов планет, биомов, атмосфер в
  снимке нет**.
- `SimulationReplayTests.EliteFlight_MatchesReviewedGolden`: seed `0x51A7`, 660 тиков (11 с),
  `EliteAligned`, golden `e8b1b987e593fae67129462f08bdd52e46760ae307a3605bd2e11ed46c7844a8`.
  Позиция зависит от станции (имя, `Market`, орбита вокруг планеты 0). `StationOrbitRadius` зависит от
  `SystemScale.PlanetRadius(Body(0).Type)` → **смена типа планеты 0 в системе (0,0) меняет golden**.
  Сценарий использует `StarSystemModel`/`OrbitalMechanics.PositionAt` для движущейся планеты-хозяина
  в локальном фрейме; смена периодов/позиций орбит в этой системе тоже меняет golden.
- `OrbitalMechanicsTests`: `GenerateOrbits_OnePerPlanet_SemiMajorAxisIncreasing`,
  `GenerateOrbits_EccentricityWithinRange` (e ∈ [0, 0.95]), `KeplersThirdLaw_PeriodSquaredOverCubeIsConstant`,
  `PositionAt_ReturnsToStartAfterOnePeriod`, `RadiusAt_StaysWithinPeriapsisAndApoapsis`,
  `GeneratedOrbits_FollowKeplersThirdLaw_WithModelMu` (O/G/M, относительная ошибка `T²/a³` vs `4π²/μ`
  < 1e-3 и `2πa/T` vs `√(μ/a)` < 1e-3), `KeplerTable_GInnerOrbitPeriodAndSpeed`
  (**702.4–702.6 с**, **1.788–1.790 SU/с**).
- `PlanetGeneratorTests` — детерминизм, непустые имя/описание/ресурсы, `Gravity > 0`, имя содержит имя
  системы, исключения; конкретные типы/температуры не зафиксированы (свобода для v5, но не для
  legacy-порядка RNG).
- `ScalePhysicsTests` — 19 тестов (профиль, Δv, лимитер, локальный фрейм, суперкруиз, digest v4);
  `SystemScaleTests` — пропорции, геометрический рост орбит, `Orbit_IsManyPlanetRadii`, вариант C;
  `UniverseGenerationIntegrationTests` — параллельная генерация = последовательной;
  `OrbitalPipelineIntegrationTests` — все сэмплы дают валидные детерминированные орбиты.
- **Характеризационных golden-векторов для генераторов пока нет** — стоит добавить до изменений (§6.2).

### 1.8. Сводка разрывов с видением владельца

| Пункт видения | Сейчас в коде | Разрыв |
|---|---|---|
| Всё из 64-битного сида, иерархия | цепочка `world → galaxy → system → planet → orbit/station` | нет под-сидов (terrain/biome/flora/fauna/POI/name/rotation/atmosphere), нет версий/солей контента, новый октодерево-каталог не определён |
| Позиция планеты → сид характеристик | сид планеты комбинируется из сида системы и индекса | ок, но в представлении используется другой сид (`WorldSeed % 7919 + i·13.37`) |
| Одинаковый период ~30 мин | Кеплер: 11.7 мин … 50.3 ч | нет `OrbitStyle`/нормализованных периодов; `Uniform` конфликтует со скоростью корабля у внешних планет |
| Вращение вокруг оси, день/ночь | сферы не вращаются; `TIME` в шейдерах; вращается только кольцо станции | нет `PlanetRotation` (θ0, период, ось, ретроградность), нет привязки шейдеров к `SimTime` |
| Климат = биом по расстоянию до звезды | тип — случайный бросок, температура — от типа + гаусс | нет связи `a`/светимости/радиации с типом/биомом/атмосферой |
| Атмосфера — визуальные/LOD-параметры | только аддитивный ореол у части типов; строка состава | нет `AtmosphereProfile` (плотность, шкала высот, туман, облака, breathable) |
| Тонкий воксельный/процедурный слой поверхности | `landing-plan.md` — проект; `landing_*` — 2D-прототипы | нет `PlanetTerrain`/чанков/3D-сцены посадки (другой агент/фаза) |
| Безопасный переход космос→поверхность | мгновенный `DockCommand` на `R+0.01`; газовые гиганты «садятся» | нет `LandingPhase`, LOD-полос, маскировки подмены |
| Гравитация — скриптовый параметр | `PlanetData.Gravity` не используется; `g₀ = 1.0` только в `GForce` | нет `PlanetDynamics.SurfaceGravity`, взлёта/ровера/вертикальной динамики |
| Данные не на сервере, всё локально | сиды и снимки уже локальны; сейв хранит только `WorldSeed` и строковые множества | нет `SeedVersion`, стабильных ключей `StarKey`/планет, hex-кода сида для шаринга |

---

## 2. Иерархия сидов

### 2.1. Принципы

1. **Legacy заморожен.** `GalaxyGenerator`, `StarSystemGenerator`, `PlanetGenerator`, `OrbitGenerator`,
   `StationGenerator`, `StationMarket`, `RaceGenerator`, `CityGenerator`, `ShipGenerator`,
   `ItemGenerator`, `SeedHelper` (существующие методы), `DeterministicRandom` не меняют порядок
   вызовов и формулы. Любое новое поле получает **новый под-сид**, а не новый бросок в середине
   старого потока.
2. **Один корень планеты.** `PlanetData.Seed` остаётся корнем для всех подсистем планеты. В legacy-
   ветке это `Combine(system.Seed, "planet", i)`; в новой (октодерево/климатической) —
   `SeedDerivation.Derive(systemSeed, SeedDomain.Planet, (ulong)slot)`. Всё остальное выводится из
   `PlanetData.Seed` числовыми доменами, поэтому не зависит от того, как получен корень.
3. **Числовые домены + версия вместо строк в новом коде.** Строковые теги legacy (`"galaxy"`,
   `"system"`, `"planet"`, `"orbit"`, `"station"`, `"market"`, `"races"`, `"race"`, `"cities"`,
   `"city"`, `"ship"`, `"item"`, `"greet"`, `"alchemy"`, `"blackhole"`) остаются навсегда; их
   переименование = другой мир. Новые подсистемы используют `enum SeedDomain : ulong` — ноль
   аллокаций, невозможно случайно переименовать строку и изменить вселенную, явный реестр.
4. **Дискретные решения — только из целых.** Никаких `Math.Pow/Sin/Cos/Exp` в выборе биома/типа/
   количества; сравнения `double` с порогами — только после квантования в целые единицы (0.1 K,
   0.001 и т.п.). `NextDouble()` из `DeterministicRandom` детерминирован (целые → `double` делением
   степени двойки), но для классификаций предпочтительны целые броски (`roll 0..99/0..999`), чтобы
   будущее изменение точности не двигало границы.

### 2.2. Дерево сидов

```
UniverseSeed (ulong, 64 бита, из GameContext/сейва)
│
├─ GalaxySeed[g] = legacy Combine(UniverseSeed, "galaxy", g)            // 0..255, заморожено
│   │
│   ├─ LEGACY-каталог: StarSystemData = StarSystemGenerator(galaxy, systemIndex)   // 0..StarCount-1
│   │   └─ SystemSeed = Combine(GalaxySeed, "system", systemIndex)
│   │       ├─ StarProfileSeed = Derive(SystemSeed, StarProfile, 0)      // новый слой: светимость/радиация/имя звезды
│   │       ├─ PlanetSeed[i] = Combine(SystemSeed, "planet", i)         // заморожено (корень планеты)
│   │       ├─ OrbitSeed[i]  = Combine(SystemSeed, "orbit", i)          // заморожено
│   │       └─ StationSeed  = Combine(SystemSeed, "station")            // заморожено
│   │
│   └─ OCTREE-каталог (новый, §2.8): StarKey (64 бита: galaxy 8 | depth 4 | Morton 42 | ordinal 10)
│       ├─ OctreeNodeSeed = Derive(GalaxySeed, OctreeNode, (ulong)key.PackNode())   // depth+morton
│       ├─ SystemSeed = Derive(OctreeNodeSeed, Star, (ulong)ordinal)                // = StarSystemData.Seed
│       ├─ PlanetSeed[i] = Derive(SystemSeed, Planet, (ulong)i)
│       ├─ OrbitSeed[i]  = Derive(SystemSeed, Orbit, (ulong)i)
│       └─ StationSeed  = Derive(SystemSeed, Station, 0)
│
└─ PlanetSeed (ulong) — корень планеты (legacy Combine или Derive выше)
    ├─ TerrainSeed     = Derive(PlanetSeed, Terrain, 0)       // PlanetTerrainParams: частота/октавы/ridging/seed решётки
    ├─ BiomeSeed       = Derive(PlanetSeed, Biome, 0)         // под-биом, палитра, детали ландшафта
    ├─ ClimateSeed     = Derive(PlanetSeed, Climate, 0)       // климатические броски (r1..r6), greenhouse, pressure
    ├─ AtmosphereSeed  = Derive(PlanetSeed, Atmosphere, 0)    // плотность/шкала высот/цвета/облака/aurora
    ├─ RotationSeed    = Derive(PlanetSeed, Rotation, 0)      // θ0, T_rot, ось/наклон, ретроградность
    ├─ FloraSeed       = Derive(PlanetSeed, Flora, 0)         // виды/плотность/цвет (для будущего)
    ├─ FaunaSeed       = Derive(PlanetSeed, Fauna, 0)         // агрессия/виды (для будущего)
    ├─ NameSeed        = Derive(PlanetSeed, Name, 0)          // имя планеты (независимо от RNG-потока генерации)
    ├─ ShaderSeed      = Derive(PlanetSeed, ShaderSeed, 0)    // 24-битный float-сид для шейдеров
    ├─ LandingSiteSeed = Derive(PlanetSeed, LandingSite, cell) // cell = latKey·720 + lonKey (0.5° сетка)
    └─ POI[j]          = Derive(PlanetSeed, Poi, (ulong)j)    // узлы ресурсов/аутпосты; внутри — свои Name/Terrain-под-сиды
```

Примечания:

- `StarProfileSeed`/`Star` для legacy не заменяют `StarSystemData.Star` (он уже выбран RNG системы и
  заморожен); это отдельный слой для новых характеристик (светимость, радиация, спектральные цвета,
  звёздный ветер), которые не влияют на текущие тесты.
- Сид имени звезды/системы в legacy уже потребляется первым в потоке; для новых звёзд имя лучше
  выводить из `Derive(SystemSeed, Name, 0)`, передавая `DeterministicRandom` в `NameGenerator`.
- `ShaderSeed` кладётся в шейдер как `float((seed >> 40) * (1.0 / 16777216.0))` (24 бита мантиссы
  `float`): одинаков в меню, полёте, карте и посадке; это визуальный сид, не идентичность.
- `LandingSiteSeed`: `cell` — упакованные целые `latKey ∈ [-180..180]`, `lonKey ∈ [-360..360]` для
  сетки 0.5° (`latKey*720 + lonKey` или аналог), без `double` в ключе (см. `landing-plan.md` §3.1.5).

### 2.3. API и математика вывода

Добавить в `SeedHelper` (аддитивно, существующие методы не трогать) публичную обёртку финализатора:

```csharp
/// <summary>Финализатор SplitMix64 (биекция на 64-битных словах).</summary>
public static ulong Mix64(ulong value)
{
    unchecked
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }
}
```

Новый файл `src/Core/Utils/SeedDerivation.cs` (эскиз):

```csharp
namespace DarkSpace.Core.Utils;

/// <summary>Числовые домены подсистем. Значения — часть контракта: не менять и не переиспользовать.</summary>
public enum SeedDomain : ulong
{
    Galaxy = 0x0001, Star = 0x0002, Planet = 0x0003, Orbit = 0x0004, Station = 0x0005,
    OctreeNode = 0x0006, StarProfile = 0x0007,
    Terrain = 0x0101, Biome = 0x0102, Climate = 0x0103, Atmosphere = 0x0104, Rotation = 0x0105,
    Flora = 0x0106, Fauna = 0x0107, Poi = 0x0108, Name = 0x0109, ShaderSeed = 0x010A, LandingSite = 0x010B,
}

/// <summary>Версия контента: соль, позволяющая менять вывод домена без изменения старых сейвов.</summary>
public static class SeedVersion
{
    public const int Current = 1;
}

public static class SeedDerivation
{
    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;
    private const ulong DomainConstant = 0xD6E8FEB86659FD93UL;
    private const ulong VersionConstant = 0xA0761D6478BD642FUL;

    /// <summary>
    /// Выводит дочерний сид: фиксированные (parent, domain, version) дают биекцию index → seed
    /// на всём 64-битном диапазоне index.
    /// </summary>
    public static ulong Derive(ulong parent, SeedDomain domain, ulong index, int version = SeedVersion.Current)
    {
        unchecked
        {
            ulong baseKey = SeedHelper.Mix64(
                parent ^ ((ulong)domain * DomainConstant) ^ ((ulong)version * VersionConstant));
            return SeedHelper.Mix64(baseKey + (GoldenGamma * (index + 1UL)));
        }
    }
}
```

Почему это работает и что гарантирует:

- `Mix64` — композиция `x ^= x >> k` (обратимо), умножения на нечётное (обратимо по модулю 2^64) и
  снова xorshift → **биекция** на `ulong`.
- `baseKey` фиксирован для `(parent, domain, version)`. `index ↦ baseKey + φ·(index+1)` — биекция
  (φ нечётно), `Mix64` — биекция. Значит, **разные `index` при одинаковых `(parent, domain, version)`
  не сталкиваются никогда**, для всех `2^64` значений.
- **Между разными доменами/родителями** коллизия теоретически возможна (pigeonhole: пар
  `(parent, index)` больше, чем 64-битных выходов). Вероятность для `n` сидов ≈ `n²/2^65`; при
  миллиардах планет ею пренебрегают, но **идентичность объекта — это структурированный путь**
  `(UniverseSeed, galaxy, StarKey/система, slot, domain, index)`, а не один хэш. Для множеств
  открытых объектов в сейве ключ тоже структурированный (см. §2.7), поэтому коллизия хэша не
  склеивает два разных объекта.
- Смена `version` (или явное новое значение `SeedDomain`) меняет вывод только этого домена и только
  для новых расчётов; старые сейвы с `ContentVersion = 1` продолжают вызывать `Derive(..., version: 1)`.
- `Derive` не использует строки, `Math.*`, `double`, `HashCode`, `string.GetHashCode`. Одинаков на
  Windows/Linux/любом .NET 8, поскольку это только 64-битные целые операции (`unchecked`).
- Несколько индексов (например, ячейка/слот/вариант) упаковываются в один `ulong` до вызова
  (`cell = latKey*720 + lonKey`, `packed = depth | (morton << 4)`), а не смешиваются плавающими
  числами. Для пары произвольных 64-битных значений — два вызова: `Derive(Derive(p, D, a), D2, b)`
  (домен `D2` — отдельный, например `PoiSub`).
- Поток значений: `new DeterministicRandom(subSeed)`; внутри подсистемы все броски — из её потока.
  `DeterministicRandom.NextDouble()` / `NextFloat()` — только для непрерывных величин (радиусы,
  цвета); для вероятностей/порогов — целые броски. Для нового кода можно добавить
  `NextIndex(int count)` без смещения по модулю (через `((UInt128)NextUInt64() * (uint)count) >> 64`),
  но это необязательно: `%` детерминирован, смещение для 0..999 ничтожно.

**Запрещено в новых сидах и решениях:** `System.Random`, `HashCode.Combine`, `string.GetHashCode`
(рандомизированы между процессами), `DateTime`/`Guid`, `TIME`/`delta` рендера, `GD.Randi()` в Core,
`double`/`float` в качестве ключа или порога без квантования, `Math.Pow/Exp/Log/Sin/Cos` в выборе
(трансцендентные функции `libm` могут отличаться в младших битах между платформами; `Math.Sqrt` по
IEEE-754 корректен, но и его результат перед сравнением квантуется), `HashSet`/`Dictionary` порядок
обхода без сортировки (порядок может влиять на выбор при переборе — всегда фиксированный порядок
индексов).

### 2.4. Реестр доменов и версий

| Домен | Значение | Владелец | Что выводит | Замечание по версии |
|---|---|---|---|---|
| `Galaxy`…`Station` | `0x0001..0x0005` | новый октодерево-каталог | сиды для `Derive`-ветки; legacy использует строки | не менять |
| `OctreeNode`, `StarProfile` | `0x0006..0x0007` | октодерево/звезда | узел, профиль звезды | `StarProfile` можно версионировать отдельно |
| `Terrain` | `0x0101` | `PlanetTerrain` | параметры FBM/ridged/Worley, решётка | менять только с `version` |
| `Biome` | `0x0102` | `PlanetClimate` | под-биом, палитра, детали | смена порогов → `version++` |
| `Climate` | `0x0103` | `PlanetClimate` | greenhouse, pressure, radiation, wetness | смена таблиц → `version++` |
| `Atmosphere` | `0x0104` | `AtmosphereProfile` | плотность, шкала, цвета облаков/неба | отдельная версия |
| `Rotation` | `0x0105` | `PlanetRotation` | θ0, период, ось, знак | отдельная версия |
| `Flora`, `Fauna` | `0x0106..0x0107` | будущие генераторы | виды/плотность | соль на вид |
| `Poi`, `LandingSite` | `0x0108`, `0x010B` | поверхность/контент | узлы, площадки | по индексу/ячейке |
| `Name` | `0x0109` | имена новых объектов | имя | независимо от генерации |
| `ShaderSeed` | `0x010A` | `PlanetVisuals.ApplyTo` | 24-битный float-сид | смена шейдера не меняет `PlanetSeed` |

**Политика версий:** `UniverseSeed` и существующие legacy-теги не версионируются — они вечны.
Новый контент при изменении правил получает `SeedVersion.Current + 1` (или новый домен), а сейв
хранит `ContentVersion`. Если нужно поддерживать старые сейвы с новым контентом, генератор принимает
`version` и для старых объектов вызывает старую ветку; когда ветка удаляется — старые объекты
продолжают существовать из сохранённых «паспортов» (для посещённых планет) либо сейв помечается
несовместимым только для пересоздания (не рекомендуется). Практичное правило: **не менять вывод
домена в релизе; менять только с явным `version++` и сохранением старой ветки на несколько версий.**

### 2.5. Golden-векторы сидов (эталон для тестов)

Ниже — литеральные значения, посчитанные по формулам `SeedHelper` (SplitMix64 + FNV-1a 64) и
предложенному `Derive` (version = 1). Их нужно закрепить в `tests/UnitTests/SeedGoldenVectorTests.cs`
**до** любых изменений; при рефакторингах они обязаны совпадать бит-в-бит на всех платформах.

Legacy-цепочка для `world = 0x0123456789ABCDEF` (галактика 0, система 0, планета 0, орбита 0):

| Выражение | Результат |
|---|---|
| `Combine(world, "galaxy", 0)` → `Galaxy.Seed` | `0x6BA724C76A021076` |
| `Combine(galaxy.Seed, "system", 0)` → `StarSystemData.Seed` | `0x7DF1EFA23F3C0A34` |
| `Combine(system.Seed, "planet", 0)` → `PlanetData.Seed` | `0xA469447F2A85325B` |
| `Combine(system.Seed, "orbit", 0)` → `OrbitData.Seed` | `0x0BFE3E43AB2CC4ED` |
| первый `NextUInt64()` от `PlanetSeed` | `0x2D5D2B12232C11CA` |

Для мира по умолчанию `DefaultWorldSeed = 0x4F4459414C555441` (галактика 0, система 0, планета 0):

| Выражение | Результат |
|---|---|
| `Galaxy.Seed` | `0x8A24EF8FA9BC14A9` |
| `StarSystemData.Seed` | `0xC32DC4DEEE23E05F` |
| `PlanetData.Seed` | `0x7AE21C9217DDBBF0` |

Предложенный `Derive` от `PlanetSeed = 0xA469447F2A85325B` (version = 1, index = 0):

| Домен | Сид |
|---|---|
| `Terrain` | `0x5EDF30BD4C8557F4` |
| `Biome` | `0x50786998261E688E` |
| `Climate` | `0x98A96FC2FD52A084` |
| `Atmosphere` | `0x3239F869CA3AD282` |
| `Rotation` | `0xB7EA50BB30A1DB1F` |
| `Flora` | `0xFC11FD19B3773C4C` |
| `Fauna` | `0x4D902BBC24BCE627` |
| `Poi` | `0x2138D13582F80A4D` |
| `Name` | `0xCD4FD091A74AD2EC` |
| `ShaderSeed` | `0x15F8CDD02B320026` |
| `LandingSite` | `0x58502A656578E833` |
| `Terrain`, index 1 | `0xE99787C1B48C5AF1` |
| `Terrain`, version 2, index 0 | `0x913D792FBB935247` |

### 2.6. Гарантии

- **Одинаковый сид ⇒ одинаковый объект навсегда** в пределах `ContentVersion`: все поля — чистые
  функции `(UniverseSeed, путь, ContentVersion)`. Нет времени, сети, состояния кэша, порядка обхода
  словарей. Кэш — только ускорение: попадание/промах не меняют результат.
- **Версионирование:** `ContentVersion` в сейве; `SeedVersion.Current` для новых игр; смена правил
  домена = `version++` + сохранение старой ветки. `ShaderSeed` и визуальные параметры могут меняться
  без смены `PlanetSeed` (визуальный слой не влияет на геймплей/сейв).
- **Нет коллизий внутри домена** (биекция §2.3). Между доменами — пренебрежимо малая вероятность;
  идентичность — структурированный ключ. Если когда-либо понадобится 128-битный ID для глобальной
  коллекции — хранить пару `(StructuredKey, Seed)`, а не только 64-битный хэш.
- **Портируемость:** C# 12/.NET 8, только `ulong`/`unchecked` и целочисленные решения; строки — только
  замороженные ASCII-теги legacy (FNV-1a по UTF-16 code units одинаков в .NET). JSON-сериализация
  `ulong` в `SaveSerializer`/`SnapshotDigest` уже используется (`WorldSeed`); для внешних
  JS/веб-инструментов предусмотреть hex-строку `0x…` (16 hex-цифр), а не число > 2^53.
- **Никаких данных на сервере:** сервер и клиент хранят только `WorldSeed`, `ContentVersion`,
  структурированные ключи и изменения игрока; планета/система/поверхность восстанавливаются из сида.
  Для сетевой синхронизации в снимок попадают только реально влияющие на состояние поля.

### 2.7. Сейв и replay digest

- `WorldState` (`src/Core/Data/Save/WorldState.cs`): `WorldSeed` уже есть; добавить
  `int ContentVersion { get; set; } = 1;` (или `SeedVersion`), `int GalaxyIndex`, `string? StarKey`
  (hex `StarKey` для октодерево-каталога), `long Tick`, `double SimTime` (по `unification-plan.md` §4.2).
  `DiscoveredPlanets` сейчас — `HashSet<string>` с ключом `"galaxy:system:planet"`; для новых звёзд
  ключ `"sk:{StarKeyHex}:p:{slot}"` (или бинарный/hex), старые ключи читаются как есть. Схема сейва
  v2 и `SaveMigrations` v1→v2 уже спроектированы в `unification-plan.md`; здесь добавляется только
  `ContentVersion` и стабильные ключи (миграция v1→v2 ставит `ContentVersion = 1`, `StarKey = null`).
- **Не сохранять** сгенерированные `PlanetData`/биомы/рельеф целиком; сохранять только изменения
  игрока (истощённые POI, открытые объекты, выполненные контракты, постройки) по структурированному
  ключу. Для «паспорта» посещённой планеты при смене контента достаточно 3–5 полей (`Type`, `BiomeId`,
  `ContentVersion`, `Seed`), если решено сохранять старые миры после `version++`.
- **Replay/digest:** `SimulationSnapshot` уже содержит `WorldSeed`, `GalaxyIndex`, `SystemIndex`,
  `SimTime`; `SnapshotDigest` v4 округляет `double` до 6 знаков и сериализует `ulong` точно. Новые
  под-сиды/биомы/вращение **не попадают в снимок**, пока не начинают менять физическое состояние.
  Если `OrbitStyle` или `ContentVersion` становятся частью правил мира (влияют на позиции тел) —
  они обязаны быть в снимке (иначе два разных мира с одинаковым снимком), `SnapshotDigest.FormatVersion`
  → `darkspace-snapshot-v5`, golden пересматривается вручную (правила `docs/simulation-replay.md` и
  skill `darkspace-replay`: никогда не автогенерировать hash). Для визуального слоя (вращение меша,
  биом-палитра, `TIME`→`SimTime` в шейдере) снимок не меняется.
- **Replay-команды:** любое новое игровое потребление сидов (лут POI, исход события) — чистая функция
  `(seed, index)` или явная команда; нельзя брать `_backgroundSeed`/`GD.Randi()`/`TIME`/номер кадра.

### 2.8. «18 квинтиллионов планет»: математика и реальные пределы

- `2^64 = 18 446 744 073 709 551 616` (18.446 квинтиллиона). Это число **различных 64-битных сидов**,
  а не сгенерированных планет. «18 квинтиллионов» у No Man's Sky — маркетинговое следствие 64-битного
  сида; ни один сервер не хранит и не перечисляет их.
- **Legacy-каталог:** `256 галактик × StarCount(40..400) × PlanetCount(1..12)`:
  максимум `256 × 400 × 12 = 1 228 800` планет; среднее ≈ `256 × ~220 × 6.5 ≈ 3.7·10^5`. Это
  перечислимо и уже генерируется локально.
- **Октодерево-каталог** (см. `cosmos-study-generation.md` §2.2): `StarKey` — 64 бита
  (`galaxy 8 | depth 4 | Morton 42 | ordinal 10`), до 14 уровня глубины, `2^42` ячеек на галактику,
  до 1024 звёзд в ячейке. Формальный максимум слотов планет:
  `256 × 2^42 × 1024 × 12 = 2^8 · 2^42 · 2^10 · 12 = 12 · 2^60 ≈ 1.38·10^19` — почти `2^64`, но это
  **адресное пространство** (каждая ячейка на максимальной глубине не обязана содержать 1024 звезды).
  Реально населённый каталог с `StarsPerGalaxyLog2 = 20` (≈1 млн звёзд на галактику):
  `256 × 2^20 × 12 ≈ 3.22·10^9` планет (3.2 миллиарда) — уже на 4 порядка больше, чем можно облететь
  за жизнь, и на 12 порядков меньше 10^19.
- Чтобы получить 18 квинтиллионов **населённых** планет, нужно ~`1.54·10^18` звёзд (по 12 планет),
  то есть ~`6·10^15` звёзд на галактику — это уровень «каждая ячейка максимальной глубины заполнена
  до предела»; хранить такое невозможно, но и не нужно: генерация локальна.
- **Практические пределы — рендер и генерация, а не сид:**
  - одновременно моделируется одна система: ≤12 планет + станция + звезда + рынок (микросекунды–мс
    на систему); в снимок и сеть идут только они;
  - карта галактики показывает не все звёзды, а верхние уровни октодерева / `EnumerateBright` /
    `QueryNearest` (тысячи узлов, не миллионы);
  - поверхность — не хранится: только параметры (десятки байт) и LRU-кэш чанков/патча вокруг камеры;
    в 1 мм разрешении планета — ~10^26 точек, поэтому только потоковая генерация;
  - кэши: `StarSystemModel` текущей системы (+2–3 последних), LRU узлов октодерева (например,
    4096–16384 записей), LRU чанков поверхности (бюджет по памяти), кэш `PlanetClimate` на систему;
  - стриминг: звёзды — по запросу карты/прыжка; чанки поверхности — по расстоянию/углу обзора в
    фоне (`Task.Run`), на главном потоке только `ArrayMesh`/узлы; никаких полных переборов галактики
    в игровом цикле.
- Вывод для дизайна: **64-битный сид даёт практически неисчерпаемый контент, но честная цифра для
  нашей архитектуры — миллиарды адресуемых планет при локальной генерации; «18 квинтиллионов» —
  верхняя граница адресного пространства, а не цель перечисления.**

---

## 3. Орбиты: гибрид Кеплера и одинакового периода

### 3.1. Что есть, что просит видение, что просит реалистичный контур

| Источник | Модель | Периоды | Плюсы | Минусы |
|---|---|---|---|---|
| **Сейчас (код)** | эллиптический Кеплер, `T = 2π√(a³/μ)` (μ звезды), `e ≤ 0.28/0.4`, `|i| ≤ 0.16` | G: 11.7 мин … 50.3 ч (×258) | масштаб C, локальный фрейм/стыковка/суперкруиз работают; тесты Кеплера; golden стабилен | внешние планеты почти неподвижны за сессию (за 10 мин сдвиг ~0.5–1°), «одинакового темпа» нет |
| **Видение владельца** | орбиты визуально разнообразны, **период у всех ~30 мин** | 1800 с у всех | всё в системе живёт в одном темпе; карта/полёт наглядно динамичны | скорость внешних планет `2πa/T` = до 28 SU/с > `MaxSpeed 4`; Кеплер-3 не выполняется; нужен относительный подход |
| **Реалистичный контур** (`cosmos-study-physics.md`) | Кеплер + опционально прекомпьютированные N-body/секулярные прецессии, `VelocityAt`, лун/колец | физические | честные инварианты, «физика прежде всего» | 50 ч у внешней планеты; N-body в рантайме дорого и ломает golden |

### 3.2. Гибрид: `OrbitStyle` и одна формула периода

Вводим `enum OrbitStyle { Kepler, NormalizedKepler, Uniform }` (по умолчанию — `Kepler`, существующий
путь исполняется без изменений). Для не-`Kepler` стилей геометрия орбиты та же (те же `a_i`, `e_i`, `i_i`,
`Ω_i`, `ω_i`, `M0_i`, тот же `SolveKepler`), меняется только период (угловая скорость) в
`OrbitData.PeriodSeconds`:

```
a_i      = SystemScale.OrbitSemiMajorAxis(i) · jitter_i     // как сейчас
a_ref    = sqrt(a_min · a_max)                              // по фактическим a_i системы; для 12 орбит ≈ 1272.72 SU
T_ref    = 1800 с                                           // 30 минут — целевой «такт» системы
T_i      = T_ref · (a_i / a_ref)^(1.5 · γ)                  // секунды
ω_i      = 2π / T_i                                         // рад/с
M_i(t)   = wrap(M0_i + s_i · ω_i · t)                       // s_i = +1 про-градно, −1 ретроградно
E_i(t)   = SolveKepler(M_i(t), e_i)                         // 8 итераций Ньютона, как сейчас
r_i(t)   = (a_i(cosE − e_i), a_i√(1−e_i²)·sinE, 0) → Rz(ω_i)Rx(i_i)Rz(Ω_i)
```

| Стиль | γ | `T_ref` | Что получается (G, 12 планет) | Кеплер-3 (`T²/a³ = 4π²/μ`) | Назначение |
|---|---:|---:|---|---|---|
| `Kepler` (default, legacy) | 1 | `2π√(a_ref³/μ)` (G ≈ 11 277 с) | 702.5 с … 181 029 с — **текущий код бит-в-бит** | да, μ звезды | масштаб C, реализм, golden, тесты |
| `NormalizedKepler` (аркада, рекомендуется для видения) | 0.25 | 1800 с | **899 … 3603 с (15.0 … 60.1 мин)**, `v_ср = 1.40 … 14.12 SU/с` | нет (намеренно: игровое сжатие времени) | «похожие» периоды (×4 вместо ×258), сохраняя ощущение «внешние медленнее» |
| `Uniform` (видение буквально) | 0 | 1800 с | **1800 с (30 мин) у всех**, `v_ср = 0.70 … 28.27 SU/с` | нет | один такт на систему; максимум «жизни» на карте |

Формула `T_i = T_ref·(a_i/a_ref)^(1.5γ)`: при `γ=1` и `T_ref = 2π√(a_ref³/μ)` совпадает с
`Astro.OrbitalPeriod(μ, a_i)`; при `γ=0` все периоды равны `T_ref`; `γ=0.25` даёт симметричный
разброс `T_ref/2 … 2·T_ref` (потому что `(a_max/a_ref)^(1.5·0.25) = (a_max/a_min)^0.1875 = 40.5^0.1875 ≈ 2.0`).
`T_ref`, `γ`, `a_ref` — константы/параметры стиля, считаются из целых/округлённых `a_i`; период
округляется до 4 знаков, как сейчас (для позиций это безразлично на 6 знаков digest, но сохраняет
единый формат).

**Таблица по слотам (G, μ=640, без jitter; `a` в SU):**

| i | a, SU | `T` Kepler, с | `T` Normalized, с (мин) | `v` Normalized, SU/с | `T` Uniform, с (мин) | `v` Uniform, SU/с | `T_eq` G, K |
|---:|---:|---:|---:|---:|---:|---:|---:|
| 0 | 200.0 | 702.5 | 899 (15.0) | 1.40 | 1800 (30.0) | 0.70 | 300 |
| 1 | 280.0 | 1163.7 | 1020 (17.0) | 1.72 | 1800 | 0.98 | 254 |
| 2 | 392.0 | 1927.6 | 1157 (19.3) | 2.13 | 1800 | 1.37 | 214 |
| 3 | 548.8 | 3193.1 | 1313 (21.9) | 2.63 | 1800 | 1.92 | 181 |
| 4 | 768.3 | 5289.4 | 1490 (24.8) | 3.24 | 1800 | 2.68 | 153 |
| 5 | 1075.6 | 8761.8 | 1690 (28.2) | 4.00 | 1800 | 3.75 | 129 |
| 6 | 1505.9 | 14514.0 | 1917 (32.0) | 4.94 | 1800 | 5.26 | 109 |
| 7 | 2108.3 | 24042.5 | 2175 (36.3) | 6.09 | 1800 | 7.36 | 92 |
| 8 | 2951.6 | 39826.4 | 2468 (41.1) | 7.52 | 1800 | 10.30 | 78 |
| 9 | 4132.2 | 65972.6 | 2799 (46.7) | 9.27 | 1800 | 14.42 | 66 |
| 10 | 5785.1 | 109283.7 | 3176 (52.9) | 11.45 | 1800 | 20.19 | 56 |
| 11 | 8099.1 | 181028.7 | 3603 (60.1) | 14.12 | 1800 | 28.27 | 47 |

(С jitter 1.08 максимум `a ≈ 8747`, `v_Uniform ≈ 30.5 SU/с`; `T_eq` — равновесная температура из §4.3.)

### 3.3. Элементы, наклонения, эксцентриситет, ретроградность

- `e`: как сейчас — `0..0.28` для `i < 4`, `0..0.4` для `i ≥ 4` (визуальное разнообразие; больше не надо,
  чтобы перицентр не подходил к звезде: `a_0·(1−0.4) = 120 SU ≫ StarRadius 3 SU`).
- `i`: как сейчас `±0.16 рад` (±9.2°) для про-града. **Ретроградные** (только в аркада-стилях, 10 %
  планет по броску из `"orbit"`-потока — но это меняет поток! Поэтому в новом стиле сид орбиты
  выводится иначе: `Derive(systemSeed, Orbit, i)` с отдельным потоком, не совпадающим с legacy) —
  наклон `i = π − sign·δ`, `δ ∈ [0, 0.16]`: `cos i` меняется знак, `sin i` остаётся малым, и в
  эклиптике движение визуально обратное без изменения `OrbitalMechanics` (формулы `Rz(ω)Rx(i)Rz(Ω)`
  уже принимают любой `i`). В `OrbitData` можно добавить `bool Retrograde` (необязательное поле в
  конце записи, чтобы не ломать существующие конструкторы) или вычислять знак по `cos(Inclination) < 0`.
- В **legacy `Kepler`** новые поля не добавляются и поток `"orbit"` не трогается — иначе сломается
  golden. В новом стиле `OrbitSeed = Derive(systemSeed, SeedDomain.Orbit, (ulong)i)`, порядок бросков
  документируется и замораживается golden-вектором.
- `OrbitData.PeriodSeconds` остаётся положительным (`PositionAt`/`RadiusAt`/`ValidateOrbit` не
  меняются). Ретроградность — через `i`, а не через отрицательный период.
- Для `NormalizedKepler`/`Uniform` **`Mu` звезды не меняется** (нужен для `StarSystemModel.CircularSpeed/
  EscapeSpeed`, гравитации корабля в `Newtonian`, лимитера и HUD). Орбитальная скорость планеты при
  этом не равна `√(μ/a)`; тесты на Кеплер-3 запускаются для `OrbitStyle.Kepler`, а для аркадных
  стилей проверяется `T_i` по формуле, `M(t+T)−M(t)=2π`, возврат позиции через период, детерминизм,
  диапазоны `e/i`, ретроградность.
- Станция (`StationGenerator`) остаётся кинематической вокруг планеты 0 (свой период `2πR_orb/v`,
  53–1288 с) — на неё стиль орбит планет не влияет; при желании позже можно связать её с
  `PlanetRotation`/сутками, но не в этой фазе.

### 3.4. Последствия для полёта, суперкруиза, стыковки и локального фрейма

Геометрия (`a`, `R`, `StationOrbitRadius`, `LocalFrameRadius`, `SpeedLimitAt`, `Docked`-радиусы,
`ShipPhysicsProfile`, парковочные дистанции) **не меняется** — все системы продолжают читать
`SystemScale`/`StarSystemModel`. Меняется только `BodyPosition(t)` и производная по времени.

Главный подводный камень — **линейные скорости внешних планет** в аркадных стилях:

| Стиль | `v` планеты 0 | `v` планеты 5 | `v` планеты 6 | `v` планеты 11 | Кто быстрее `MaxSpeed = 4 SU/с` |
|---|---:|---:|---:|---:|---|
| Kepler G | 1.79 | 0.77 | 0.65 | 0.28 | никто (макс. 2.83 у O) |
| NormalizedKepler | 1.40 | 4.00 | 4.94 | 14.12 | слоты ≥ 6 |
| Uniform | 0.70 | 3.75 | 5.26 | 28.27 | слоты ≥ 6 (слот 5 на грани) |

Текущая механика подхода: суперкруиз (200 SU/с) автоматически сбрасывается при входе в 16-SU
тормозной конверт (`SpeedLimitAt < MaxSpeed`), после чего корабль может идти максимум 4 SU/с и
входит в локальный фрейм планеты только на `LocalFrameRadius` = `max(2.5·R_orb, 8·R)`: для Rocky
0.17 SU, для GasGiant 1.92 SU. Если планета на слоте 6+ движется со скоростью 5–28 SU/с, то после
автосброса суперкруиза **догнать её обычным ходом нельзя** (4 < 5–28), а повторный суперкруиз внутри
16 SU запрещён (`ApplySupercruise` отклоняет при `SpeedLimitAt < MaxSpeed`). Для `Uniform` внешние
планеты буквально улетают от корабля. Это не лечится одной формулой периода — нужна игровая
механика относительного подхода.

**Варианты решения (выбрать один до включения аркадного стиля в игру):**

1. **«Захват» суперкруиза (рекомендуется).** При автосбросе суперкруиза у тела (того, чей конверт
   сработал) переводить корабль в локальный фрейм этого тела: `_frameBodyIndex = bodyIndex`,
   `_frameOffset = _position − BodyPosition(bodyIndex, SimTime)`, скорость пересчитывается в
   относительную (сброс до `min(_supercruiseSpeed, MaxSpeed)` уже есть; в локальном фрейме скорость
   относительная). Тогда корабль «падает» в систему отсчёта планеты на границе 16 SU, планета
   неподвижна в этом фрейме, а 16 SU → док занимают те же ~8 с. В обычном полёте (без суперкруиза)
   поведение и golden не меняются; изменения касаются только `IntegrateTranslationSupercruise` и
   новых тестов; при включении как части нового стиля — отдельный digest v5 и ревью golden (в
   golden-сценарии суперкруиз не используется, но `SetSupercruise`/снимок могут не измениться, если
   не добавлять полей). Ограничение: локальный фрейм должен уметь включаться на 16 SU (это шире
   `LocalFrameRadius`, значит `LocalFrameBodyAt` для захвата использует отдельный радиус конверта,
   а `SpeedLimitAt`/позиция — уже относительные; нужно аккуратно проверить `UpdateLocalFrame` и
   `LocalFrameRadius`-тесты `ScalePhysicsTests`).
2. **Расширить локальный фрейм в аркадном стиле** до `max(LocalFrameRadius, 16 SU)` и переводить в
   него корабль при входе в конверт. Проще по коду, но меняет `LocalFrame_*` тесты для аркадного
   стиля; в дефолтном `Kepler` не трогать.
3. **Не включать `Uniform` в геймплей по умолчанию**; использовать `NormalizedKepler` с `γ=0.25` и
   захватом для слотов ≥ 6 (или ограничить `T_ref` так, чтобы `v_max ≤ 3.5 SU/с`: для `a=8099` это
   `T ≥ 14 540 с ≈ 4 ч`, что уже не «30 мин»).

Дополнительно проверить: `StationPosition`/`Docked`/`UpdateDockedPosition` (корабль на поверхности
следует за планетой по орбите — работает при любом стиле), `FindSafeSpawn`/`IsSpawnSafe` (t=0
позиции не зависят от периода, только от `M0`/фазы; спавн не меняется), `StarSystemView`
(отдельный `_simTime` — при включении стиля должен читать те же орбиты/время или быть удалён как
legacy-карта). В `docs/scale-physics-plan.md` §3.2 уже зафиксировано: сжатие времени только в
презентации запрещено, поэтому периоды — свойство ядра (`OrbitData.PeriodSeconds`), а не множитель
`delta` в рендере.

### 3.5. Вращение планеты и день/ночь

Новый чистый тип `PlanetRotation` (Core, `src/Core/Systems/Planets/PlanetRotation.cs`) выводится из
`RotationSeed = Derive(planetSeed, SeedDomain.Rotation, 0)`:

| Параметр | Формула / диапазон | Смысл |
|---|---|---|
| `InitialPhaseRad` `θ0` | `NextDouble(0, 2π)` (4 знака) | начальный поворот вокруг оси |
| `VisiblePeriodSeconds` `T_rot` | целочисленный бросок по таблице типа/биома: Terran/Oceanic/Jungle 720–1500 с (12–25 мин); Ice/Rocky/Desert 900–1800 с (15–30 мин); GasGiant 300–720 с (5–12 мин); | видимый цикл дня/ночи (не физические сутки; «паспортные» сутки 6–48 ч можно хранить для лора) |
| `DirectionSign` `s` | `+1` 85 %, `−1` 15 % | ретроградное вращение (Венера-подобные) |
| `AxialTiltRad` | `0..30°` (`0..0.5236 рад`), азимут наклона `0..2π` | осевой наклон, сезоны не моделируются |
| `RotationAngleAt(t)` | `wrap(θ0 + s·2π·t/T_rot)` | угол для меша |

Применение в `SystemFlightView.UpdatePlanets`:

```csharp
// Один раз при BuildScene: для каждой планеты сохранить ось наклона и базовый меш.
// В UpdatePlanets после установки Position:
float angle = (float)_model.BodyRotation(i, s.SimTime).AngleRad;
_planetNodes[i].Basis = new Basis(tiltAxisWorld, angle) * Quaternion.FromAxisAngle(tiltLocalAxis, angle)...;
```

В Godot проще: `mesh.Quaternion = new Quaternion(tiltAxis, angle)` (ось наклона уже в мировых
координатах; наклон фиксирован, вращается только угол). Так как планетные шейдеры считают шум в
объектном пространстве (`object_pos = VERTEX`) и умножают нормаль на `MODEL_MATRIX`, вращение меша
даёт «бегущий» терминатор и вращающийся рисунок без правок шейдеров. `sun_direction` остаётся
мировым направлением на звезду (уже так). `planet_atmosphere` — дочерняя сфера, вращается вместе с
планетой (ореол симметричен, это не мешает). У `ice_planet`/`barren_planet`/`planet_surface` также
используется `MODEL_MATRIX`; у `gas_giant_storm` и `earthlike_planet` проверить, что они используют
`mat3(MODEL_MATRIX)` для нормали/света — если да, работает так же.

Для сцены посадки направление на солнце в локальных координатах сайта:

```
sunDirLocal = normalize( rotate( planetToStarWorld(orbitalPosition, rotationAngle, tilt), -siteBasis ) )
```

проще в Core: `PlanetRotation.SunElevationAt(planet, orbit, t, latDeg, lonDeg)` — вектор из
`OrbitalMechanics.PositionAt` + учёт вращения/наклона; используется для `atmosphere_daynight.sun_direction`
/ `planet_sky` и флага «НОЧНАЯ СТОРОНА» в HUD (`landing-plan.md` §8.2). Пока это визуальный слой,
в снимок не входит; но если позже от дня/ночи зависит геймплей (температура/солнечные панели) —
сначала в Core, потом в снимок.

**Шейдерное время:** сейчас все планетные шейдеры анимируются `TIME` (часы движка), поэтому фазы
облаков/волн не детерминированы и не связаны с `SimTime` (пауза, реплей, снимок). Для визуальной
согласованности «одна планета — один рисунок» нужно:
1. заменить источник сида на `ShaderSeed` из `PlanetSeed` (одинаково в меню/полёте/карте/посадке);
2. по возможности передавать `sim_time` униформой (в новые/копии шейдеров; существующие шейдеры не
   ломать: `speed` можно оставить, но для дня/ночи и `clouds_*_daynight` использовать `time_offset`
   от `θ(t)`/`SimTime`). Это не влияет на digest и тесты, но даёт воспроизводимые кадры.

### 3.6. Golden и план перехода

- **Сейчас и в фазах 1–2 (дефолт):** `OrbitStyle.Kepler` (текущий код), legacy `PlanetGenerator`,
  вращение только визуальное. Golden `e8b1b987…` и `darkspace-snapshot-v4` не меняются; все
  существующие тесты Кеплера/масштаба остаются.
- **Если/когда аркадный стиль становится дефолтом (осознанный v5):**
  1. `OrbitStyle` и `ContentVersion` добавляются в состояние мира/снимок (`SimulationSnapshot` —
     последними полями), `SnapshotDigest.FormatVersion = "darkspace-snapshot-v5"`, старый golden
     не трогать до ручного ревью.
  2. Обновить/разделить тесты: `KeplerTable_GInnerOrbitPeriodAndSpeed` и
     `GeneratedOrbits_FollowKeplersThirdLaw_WithModelMu` проверяют `OrbitStyle.Kepler` (явный
     параметр `OrbitGenerator`/`SystemModel`), а для дефолта добавить новые проверки формулы
     периодов (Uniform: все `T = 1800`; Normalized: `T_0..T_11` в 899..3603, отношение ≤ 4.01).
  3. Пересчитать вручную эффект на `SimulationReplayTests`: позиции тел в локальном фрейме меняются
     за 660 тиков → новый литеральный hash после проверки физики/топлива/ВМ; обновить
     `docs/simulation-replay.md`. `ScalePhysicsTests`/`NavigationDockingTests`/`PhysicsAuditTests`
     проверить на временные допущения (подходы, стоянки у планеты) — тесты, использующие
     `new WorldSimulation` без явного стиля, получат аркадный стиль; лучше дать `WorldSimulation`
     параметр `WorldRules`/`OrbitStyle` и в чувствительных тестах явно указывать `Kepler`.
  4. `PlanetClimate` v2 (климатические типы) в том же v5-переходе: тип планеты 0 меняется →
     `StationOrbitRadius`/спавн → golden; `PlanetGeneratorTests` дополнить проверкой
     климатических свойств, а старые — оставить для legacy-ветки.
  5. Решение о дефолте принимать после Phase 2 (когда готов «захват» суперкруиза и тесты стилей),
     не в Phase 1.

---

## 4. Климат и биомы

### 4.1. Модель и место в коде

Новый чистый модуль `src/Core/Systems/Climate/` (без Godot-типов):

```csharp
public enum BiomeId : byte
{
    GasGiantHot, GasGiantStorm, GasGiantIce,
    OceanicTemperate, OceanicCold, JungleTropical,
    DesertHot, DesertDune, RockyBarren, RockyScorched, RockyMoss,
    VolcanicLava, VolcanicEmber, IceTundra, IceGlacier,
    ToxicSpore, RadioactiveAsh, ExoticCrystal,
}

public sealed record AtmosphereProfile(
    double Density01,          // 0..1 — визуальная плотность / фактор входа (согласовано с landing-plan AtmosphereFactor)
    double ScaleHeightKm,      // 6..14 км — для ореола/неба/LOD
    double PressureKPa,        // только отображение/хрупкие хуки; не симуляция газа
    Color-less: SkyZenith, SkyHorizon, FogColor, SunsetColor, CloudColor (в UI-слое — Godot Color; в Core — uint/RGB или палитра по BiomeId),
    double FogDensity,         // 0.15..0.6 для landing_overlay/planet_sky
    double CloudCoverage,      // 0..1
    double CloudDensity,
    bool Breathable,
    bool Aurora,
    double DiurnalAmplitudeK  // 5..40 K — только косметическая разница день/ночь
);

public sealed record PlanetClimate(
    PlanetType Type,             // итоговый тип (в overlay-режиме совместим с legacy Type; в v5 — первичный)
    BiomeId Biome,
    double EquilibriumK,         // T_eq до парника
    double SurfaceTemperatureC,  // T_surface в °C (квантовано 0.1)
    double GreenhouseK,          // 15..70 K
    double GravityG,             // g поверхности (0.3..2.5; для GasGiant — 2.2)
    double PressureKPa,
    int Radiation,               // 0..100
    int Habitability,            // 0..100
    bool HasLife, bool HasFlora, bool HasAggressiveFauna,
    ulong ClimateSeed,
    AtmosphereProfile Atmosphere);

public static class PlanetClimateModel
{
    // Вход: starClass, semiMajorAxis (SU, из OrbitData), planetSlot, planetSeed, optional legacyType (для overlay)
    public static PlanetClimate Derive(ulong planetSeed, SpectralClass star, double semiMajorAxis, int slot, PlanetType? legacyType = null, int version = SeedVersion.Current);
}
```

Где живёт:

- `StarSystemModel` в конструкторе для каждого тела после `OrbitData`/`PlanetData` вызывает
  `PlanetClimateModel.Derive(planet.Seed, system.Star, orbit.SemiMajorAxis, i, planet.Type)` и кладёт
  в `SystemBody` (расширить запись опциональными `Climate`/`Rotation` или отдельными свойствами,
  чтобы не ломать существующие вызовы `new SystemBody(...)` в тестах). `StarSystemModel` уже —
  единая точка для `SystemFlightView`, `SystemMapOverlay` и (после посадки) `LandingSceneView`.
- `PlanetData` **не переписывается** в фазе 1: `TemperatureCelsius`/`Type` остаются legacy; HUD/UI
  для новых полей берёт `model.Body(i).Climate`, а в v5 `ClimatePlanetGenerator` заполняет `PlanetData`
  согласованно (Type/Gravity/Temperature/HasLife/… из `PlanetClimateModel`).
- `PlanetVisuals.ApplyTo(ShaderMaterial, PlanetData, PlanetClimate)` (UI-слой) — единый маппер:
  сид `ShaderSeed`, палитра по `BiomeId`/`Type`, атмосфера по `AtmosphereProfile`.

### 4.2. Звёздная таблица (светимость, радиация)

`L` — светимость относительно G (внутренняя орбита G = эталон), `r0 = 200·√L` — расстояние (SU), на
котором равновесная температура равна температуре G на внутренней орбите (`T_inner_G = 300 K` =
27°C). `rad` — базовая радиация 0..100.

| Класс | L | `√L` | `r0`, SU | `rad` | Комментарий |
|---|---:|---:|---:|---:|---|
| O | 25.0 | 5.0 | 1000.0 | 90 | внутренние планеты раскалены, зона жизни на слотах ~4–7 |
| B | 12.0 | 3.464 | 692.8 | 75 | горячие внутренние, умеренные в середине |
| A | 4.5 | 2.121 | 424.3 | 55 | внутренние горячие, жизнь возможна дальше |
| F | 2.0 | 1.414 | 282.8 | 35 | теплее G |
| G | 1.0 | 1.0 | 200.0 | 20 | эталон (Солнце) |
| K | 0.45 | 0.6708 | 134.2 | 15 | холоднее, внутренние — умеренные/холодные |
| M | 0.10 | 0.3162 | 63.2 | 30 | красный карлик: почти всё холодное, редкие парниковые тёплые миры; вспышки |
| NeutronStar | 0.02 | 0.1414 | 28.3 | 100 | без света для жизни, радиация |
| Binary | 1.5 | 1.2247 | 244.9 | 40 | суммарная светимость пары |
| BlackHole | 0.0 | 0.0 | 0.0 | 80 | света нет; `T_eq → 3 K`; аккреционный диск — отдельный визуал |

Таблица — константы в `StarClimateTable`; менять их = `Climate`-домен `version++`.

### 4.3. Температура

```
T_eq_K(star, a) = 300 · sqrt( r0(star) / a_SU )              // только sqrt + квантование
greenhouseK     = 15 + (climateRoll % 56)                    // целое 15..70 K из ClimateSeed
T_surface_K     = quantize_0.1K( T_eq_K + greenhouseK )      // K, шаг 0.1
T_surface_C     = T_surface_K − 273.15
```

`a_SU` — большая полуось орбиты (не мгновенный радиус): климат стабилен, сезоны не моделируются
(при `e ≤ 0.4` колебание расстояния до ±40 % можно показать в HUD как «сезонный разброс», но не
менять биом). `Math.Sqrt` в IEEE-754 корректен; квантование до 0.1 K (`floor(T·10+0.5)/10`)
гарантирует одинаковое сравнение с порогами на всех платформах. Для отображения °C — из `T_surface_K`
с округлением до 0.1 (`Math.Round(..., 1)`).

Пример равновесных температур (до парника; K) по слотам:

| Слот | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| O (`r0=1000`) | 671 | 567 | 479 | 405 | 342 | 289 | 244 | 207 | 175 | 148 | 125 | 105 |
| G (`r0=200`) | 300 | 254 | 214 | 181 | 153 | 129 | 109 | 92 | 78 | 66 | 56 | 47 |
| M (`r0=63.2`) | 169 | 143 | 121 | 102 | 86 | 73 | 61 | 52 | 44 | 37 | 31 | 27 |

С парником `+15..70 K` у G: слот 0 → 315–370 K (42–97°C, жарко/пустыня/джунгли), слот 1 → 269–324 K
(−4…51°C, умеренный/океан/джунгли), слот 2 → 229–284 K (−44…11°C, холодный/океан/лёд), слот 3+ —
в основном лёд/камень. У M даже слот 0 → 184–239 K (−89…−34°C) — в основном лёд/камень, что честно
отличает красные карлики; при желании для геймплея можно поднять `L(M)` до 0.14 (тогда слот 0 →
205–260 K, всё ещё холодно) — параметр настройки, не меняющий структуру.

Пороги по температуре поверхности (`T_C`, уже с парником) — основа тепловых классов:

| Полоса `T_C` | Условие/бросок | Тип |
|---|---|---|
| `≥ 150°C` | `dryRoll < 55` → Volcanic; иначе Rocky ( scorched) | Volcanic / Rocky |
| `60…150°C` | `dryRoll < 45` → Desert; `< 75` → Rocky; иначе Volcanic | Desert / Rocky / Volcanic |
| `20…60°C` | `wet` (pressure ≥ 45 kPa и `wetRoll < 70`): `dryRoll < 45` → Oceanic, иначе Jungle; иначе Desert/Rocky (`dryRoll < 50`) | Oceanic / Jungle / Desert / Rocky |
| `−10…20°C` | `wet` (pressure ≥ 35 и `wetRoll < 75`): `dryRoll < 40` → Oceanic, иначе Jungle; иначе Rocky/Desert | Oceanic / Jungle / Rocky / Desert |
| `−70…−10°C` | `dryRoll < 75` → Ice; редко `pressure ≥ 90` и `wetRoll < 15` → Oceanic (холодный океан); иначе Rocky | Ice / Oceanic(cold) / Rocky |
| `< −70°C` | `dryRoll < 85` → Ice; иначе Rocky | Ice / Rocky |

Броски `dryRoll`, `wetRoll`, `wetRoll2` — независимые целые 0..99 из `DeterministicRandom(ClimateSeed)`.
Порядок потребления RNG в `Climate`-потоке фиксируется и замораживается golden-вектором; добавление
полей — только новым доменом/версией.

### 4.4. Радиация, давление, газовые гиганты, редкие типы, габитабельность

Порядок классификации (после вычисления `T_K`/`T_C`):

1. **Газовый гигант:** `giantRoll < 14` (слот ≥ 4: `< 20`) → `GasGiant` (не зависит от температуры;
   под-биом по `T_eq`: `> 500 K` — `GasGiantHot` (горячий юпитер), `150..500 K` — `GasGiantStorm`,
   `< 150 K` — `GasGiantIce`). Гравитация 2.2 g, радиус 0.24 SU, посадка запрещена.
2. **Радиация:** `radiation = clamp(rad(star) + (climateRoll2 % 26), 0, 100)`.
   - `radiation ≥ 80 && radRoll < 45` → `Radioactive` (`RadioactiveAsh`);
   - иначе `radiation ≥ 55 && radRoll < 30` → `Toxic` (`ToxicSpore`);
   - иначе `radRoll == 0` (1 %) → `Exotic` (`ExoticCrystal`);
   - иначе — тепловая таблица §4.3.
3. **Давление (для таблицы/атмосферы):**
   `pressureKPa = clamp(10 + gravityG·20 + (climateRoll3 % 160), 2, 400)` (целые/десятые; для
   `GasGiant` — условные 1000+). Порог «wet» и `Breathable` используют `pressureKPa` как целое.
4. **Гравитация поверхности:**
   `g = clamp(baseG(Type) + (gravityRoll(−25..+35))/100, 0.3, 2.5)`, где `baseG`: GasGiant 2.2,
   Ice 0.80, Oceanic 1.0, Jungle 0.95, Rocky 0.90, Desert 0.85, Volcanic 1.1, Toxic 0.95,
   Radioactive 1.05, Exotic 0.6. (В overlay-режиме фазы 1 для отображения используется
   `PlanetData.Gravity`, а климатическая `g` — для новых типов/будущего; в v5 `PlanetData.Gravity =
   g`.)
5. **Habitability 0..100:**
   ```
   tempScore  = clamp(100 − |T_C − 20|·2, 0, 100)        // 20°C → 100, −30/+70°C → 0
   radScore   = clamp(100 − radiation, 0, 100)
   pressScore = clamp(100 − |pressureKPa − 101|·0.6, 0, 100)
   habitability = (tempScore · radScore · pressScore) / 10000   // целочисленно, 0..100
   ```
   `HasLife = habitability ≥ 30 && Type ∈ {Oceanic, Jungle, Rocky}`; `HasFlora = HasLife && Type !=
   Rocky && floraRoll < 70`; `HasAggressiveFauna = HasLife && faunaRoll < 50`; `HasFlora` дополнительно
   требует `habitability ≥ 40` (чтобы редкая жизнь на Rocky не давала леса). `Breathable` (для
   скафандра, §5.4): `Type ∈ {Oceanic, Jungle} && habitability ≥ 45 && pressureKPa ∈ [60..140] &&
   radiation < 35 && T_C ∈ [0..45]`.
6. **Под-биом (`BiomeId`):** выбирается из `Type` + полосы `T_C` + `wet` + `radiation` (таблица ниже);
   палитра/шейдеры/туман берутся из `BiomeId`, а не только из `PlanetType`. Это даёт визуальное
   разнообразие (например, `OceanicCold` vs `OceanicTemperate`, `DesertHot` vs `DesertDune`) без
   роста `PlanetType` enum.

**Таблица под-биомов и визуала:**

| `BiomeId` | `PlanetType` | Орбитальный шейдер (полёт) | Посадочные/прототипные шейдеры (сейчас 2D `canvas_item`) | Атмосфера |
|---|---|---|---|---|
| `GasGiantHot` / `GasGiantStorm` / `GasGiantIce` | GasGiant | `gas_giant_storm.gdshader` (альт. `gas_giant_planet.gdshader`) | посадка запрещена; облачный слой/орбита | плотная, без поверхности; `ScaleHeight` 4–6 км, облака 0.8–0.95 |
| `OceanicTemperate` | Oceanic | `earthlike_ocean.gdshader` | `landing_coast_terrain`, `water_coast_fill`, `water_ocean`, `clouds_water_daynight`, `atmosphere_daynight` | 0.80, 8 км, облака 0.45–0.65, breathable |
| `OceanicCold` | Oceanic | `earthlike_ocean.gdshader` (холодная палитра) | `landing_descent` (ледяной берег/снижение), `landing_coast_terrain`, `water_ocean` | 0.75, 8 км, облака 0.4–0.6 |
| `JungleTropical` | Jungle | `earthlike_planet.gdshader` | `landing_forest_terrain`, `landing_mountain_terrain` (лес/озёра/облака), `clouds_ocean_scene` | 0.80, 8 км, облака 0.6–0.8, breathable |
| `DesertHot` / `DesertDune` | Desert | `barren_planet.gdshader` | `landing_sand_terrain`, `landing_red_terrain` (дюны/красный песок), `landing_barren_terrain` | 0.45, 11 км, облака 0.05–0.15, обычно «в костюме» |
| `RockyBarren` / `RockyScorched` / `RockyMoss` | Rocky | `barren_planet.gdshader` | `landing_moon_terrain`, `landing_barren_terrain`, `rover_camera_lunar` | 0.30–0.35, 12 км, облака 0.02–0.1 |
| `VolcanicLava` / `VolcanicEmber` | Volcanic | `boiling_planet.gdshader` | `landing_barren_terrain` (`heat`/эмиссия), `landing_red_terrain` | 0.70, 10 км, облака пепла 0.3–0.5, туман 0.5 |
| `IceTundra` / `IceGlacier` | Ice | `ice_planet.gdshader` | `landing_descent` (эталон 26 с), `aurora_polar_scene` (при `Aurora`), `rover_camera_lunar` (перекраска) | 0.25–0.35, 9 км, облака 0.25–0.5 |
| `ToxicSpore` | Toxic | `planet_surface.gdshader` (палитра Toxic) | `landing_barren_terrain` (кислотный туман/зелёный), `clouds_ocean_scene` (опц.) | 0.90, 7 км, облака 0.5–0.7, туман 0.6 |
| `RadioactiveAsh` | Radioactive | `planet_surface.gdshader` (эмиссия) | `landing_barren_terrain` (эмиссия/пепел) | 0.60, 9 км, облака 0.2, туман 0.45 |
| `ExoticCrystal` | Exotic | `planet_surface.gdshader` (фиолетовая палитра) | `landing_mountain_terrain`/`landing_barren_terrain` (кастомная палитра), `aurora_polar_scene` (опц.) | 0.65, 9 км, облака 0.3 |

Примечания:

- `planet_background.gdshader` (меню) получает те же палитру/`BiomeId`, что и полёт; сид — `ShaderSeed`
  (вместо `(Seed % 1e6)/1e6`), чтобы фон меню, полёт и посадка показывали один и тот же рисунок.
- `clouds_water_daynight`, `atmosphere_daynight`, `landing_descent` — `canvas_item` 2D-прототипы;
  в 3D-посадке (Phase 3) им на смену/в дополнение идут `planet_sky.gdshader` и `planet_terrain.gdshader`
  из `landing-plan.md`; униформы/цвета берутся из `AtmosphereProfile`/`BiomePalette`.
- `rover_camera_lunar`, `landing_moon_terrain` — для безвоздушных/малоатмосферных `RockyBarren`;
  `landing_red_terrain` — для `DesertDune`/`VolcanicEmber` (красные пески/эмиссия).
- Соответствие `AtmosphereProfile.Density01` значениям `landing-plan.md` §8.1 `AtmosphereFactor`:
  Oceanic/Jungle 0.8, Toxic 0.9, Volcanic 0.7, Exotic 0.65, Radioactive 0.6, Desert 0.45, Rocky 0.35,
  Ice 0.25, GasGiant 1.0 — сохранено, чтобы `EntryHeat`/`wash` из landing-plan работали без пересчёта.

### 4.5. День/ночь и температура (косметика)

Не моделируем суточный ход/сезоны. Для HUD/посадки: `T_day_C = T_surface_C + A/2`,
`T_night_C = T_surface_C − A/2`, где `A = DiurnalAmplitudeK` из `AtmosphereProfile`:
безвоздушные/тонкие (Rocky, Desert, Ice) 25–40 K; умеренные (Oceanic, Jungle) 8–15 K; плотные
(Toxic, Volcanic, GasGiant) 4–10 K. «Какая сейчас сторона» — из `PlanetRotation`/позиции сайта
(§3.5); в `LandingSnapshot`/HUD можно показывать `T_night/day`, но геймплейных штрафов в MVP нет.
Давление/радиация — тоже только отображение и флаги (скафандр/опасность), не симуляция.

### 4.6. Согласованность legacy → v5

- **Фаза 1 (overlay, рекомендуется сначала):** `PlanetData` legacy не меняется (`Type`, `Gravity`,
  `TemperatureCelsius`, `HasLife`, … те же), поэтому все существующие тесты и golden целы. Но:
  - `PlanetClimateModel.Derive(..., legacyType: planet.Type)` в overlay-режиме **не меняет**
    `PlanetType` (он уже дан), а определяет `BiomeId` внутри семейства, совместимого с legacy-типом
    (Ice → `IceTundra`/`IceGlacier`/`OceanicCold`; Oceanic → `OceanicTemperate`/`OceanicCold`;
    Jungle → `JungleTropical`; Rocky → `RockyBarren`/`RockyMoss`/`RockyScorched`; Desert →
    `DesertHot`/`DesertDune`; Volcanic → `VolcanicLava`/`VolcanicEmber`; Toxic → `ToxicSpore`;
    Radioactive → `RadioactiveAsh`; Exotic → `ExoticCrystal`; GasGiant → по `T_eq`), а температуру,
    давление, радиацию, габитабельность и `AtmosphereProfile` считает от `a`/звезды/сида.
    Тогда «лёд у горячей звезды» в legacy получит горячую температуру/сухой биом-оттенок, но останется
    ледяным типом — визуального противоречия нет, а климатические типы появятся в v5. Это компромисс
    на переходный период; в HUD можно показывать `T` из `Climate` (она честно зависит от расстояния).
  - `PlanetVisuals.ApplyTo` и `SystemFlightView` уже в фазе 1 используют `BiomeId`/`Climate` для
    палитры, атмосферы, тумана, шейдерного сида и вращения — визуально игрок видит климат и
    разнообразие биомов, не ломая контент legacy.
- **v5 (осознанный переход):** `ClimatePlanetGenerator` (или `PlanetGenerator` с
  `ContentVersion = 2`) делает `PlanetType` первичным из `PlanetClimateModel`: `PlanetData.Type =
  climate.Type`, `Gravity = climate.GravityG`, `TemperatureCelsius = climate.SurfaceTemperatureC`,
  `HasLife/HasFlora/HasAggressiveFauna` из климата, `Atmosphere`-строка по `BiomeId`/давлению.
  Legacy-мир/сейв с `ContentVersion = 1` продолжает вызывать старую ветку. Последствия: типы планет
  в системе (0,0) мира `0x51A7` могут измениться → радиус планеты-хозяина станции/спавн/golden →
  `darkspace-snapshot-v5` + ручное ревью; `PlanetGeneratorTests` дополнить, старые проверки оставить
  на legacy-ветке. В v5 же можно перейти на `OrbitStyle.NormalizedKepler` дефолтом (одним v5-пакетом,
  если владелец хочет аркадный мир по умолчанию).

---

## 5. Скриптовая физика, атмосфера и LOD-переход

### 5.1. Гравитация поверхности и скриптовый профиль корабля

- **Поверхность/посадка/ровер:** `PlanetDynamics` (из `landing-plan.md` §3.1.5, Core):
  ```
  g_пов = GForce.StandardGravity · gravityG       // GForce.StandardGravity = 1.0 SU/с² (игровая g₀)
  μ_план = g_пов · R²
  v_круг = sqrt(g_пов · R)   v_убег = sqrt(2·g_пов·R)
  ```
  Примеры (вариант C): Oceanic R=0.025, g=1.0 → v_убег 0.224 SU/с; Rocky R=0.012, g=0.9 →
  v_убег 0.147 SU/с; Ice R=0.07, g=0.8 → v_убег 0.335 SU/с; GasGiant R=0.24, g=2.2 → 1.028 SU/с (не
  сажается). Использование: вертикальная динамика автопилота/взлёта, ровер (сцепление, прыжок,
  урон при падении), HUD `g`/`T`, проверка «хватит ли тяги». В орбитальный `Newtonian` гравитация
  планет **не добавляется** до Phase C/C++ landing-plan (иначе меняется golden и физика); в
  `EliteAligned` локальный фрейм не добавляет гравитацию планет.
- **Корабль:** `ShipPhysicsProfile` (`src/Core/Systems/Physics/ShipPhysicsProfile.cs`) уже задаёт
  скриптовые параметры: `DryMass 50`, `FuelMass 50`, `Thrust 50`, `ExhaustVelocity 60`,
  `MaxSpeed 4.0`, `SpeedAcceleration 0.5`, `TurnResponsiveness 14`, authority 1.0/0.35/0.9,
  `GForce.StandardGravity = 1.0`. Это и есть «скриптовая физика» видения в той части, где она не
  ломает уже принятый вариант C/тесты: корабль не взаимодействует с массами планет, ведёт себя по
  параметрам профиля. Для будущих модулей: `ShipModuleProfile`/модификаторы к `ShipPhysicsProfile`
  (аддитивные детерминированные дельты: двигатель `+Thrust +MaxSpeed -Δv?`, бак `+FuelMass`, и т.п.),
  собираемые в `ShipPhysicsProfile EffectiveProfile`; проверка `Validate()` после применения. Никаких
  gravity assist расчётов в обычном полёте: в `EliteAligned` это было бы несовместимо с текущей
  моделью, в `Newtonian` звезда уже даёт гравитацию по `Astro.SoftenedGravityAcceleration`.
  «Гравитационный ассист» допустим только как скриптовый помощник в посадочной сцене (hover/снижение
  с `g_пов`), не как симуляция притяжения планет.

### 5.2. Атмосфера как визуальные и LOD-параметры

`AtmosphereProfile` (§4.1) — чистые данные из `AtmosphereSeed` (не из `SimTime`), таблица по
биом-семействам:

| Семейство | `Density01` | `ScaleHeightKm` | `PressureKPa` | `CloudCoverage` | `FogDensity` | Небо (зенит / горизонт) | Туман | Aurora | Breathable |
|---|---:|---:|---|---:|---:|---|---|---|---|
| OceanicTemperate | 0.80 | 8 | 80–120 | 0.45–0.65 | 0.25 | синий / бледно-голубой | голубой | нет | да при hab ≥ 45 |
| OceanicCold | 0.75 | 8 | 60–110 | 0.4–0.6 | 0.25 | серо-синий / белый | белёсый | иногда | нет (холодно) |
| JungleTropical | 0.80 | 8 | 90–130 | 0.6–0.8 | 0.30 | бирюзовый / зелёно-жёлтый | влажный | нет | да при hab ≥ 35 |
| DesertHot/Dune | 0.45 | 11 | 20–80 | 0.05–0.15 | 0.35 | оранжево-бурый / песочный | пыльный | нет | обычно нет |
| Rocky* | 0.30–0.35 | 12 | 2–30 | 0.02–0.10 | 0.15 | почти чёрный / серо-голубой | слабый | нет | нет (костюм) |
| Volcanic* | 0.70 | 10 | 60–200 | 0.3–0.5 (пепел) | 0.50 | тёмно-красный / оранжевый | пепел/дым | нет | нет |
| Ice* | 0.25–0.35 | 9 | 20–90 | 0.25–0.5 | 0.30 | бледно-голубой / белый | снежный | при `Aurora` | нет |
| ToxicSpore | 0.90 | 7 | 150–300 | 0.5–0.7 | 0.60 | желто-зелёный / кислота | зелёный | нет | нет |
| RadioactiveAsh | 0.60 | 9 | 50–160 | 0.2 | 0.45 | тёмный / зелёный | зеленоватый | нет | нет |
| ExoticCrystal | 0.65 | 9 | 40–200 | 0.3 | 0.40 | фиолетовый / розовый | сиреневый | опц. | нет |
| GasGiant* | 1.0 | 4–6 | >1000 (условно) | 0.8–0.95 | — | по палитре полос | — | нет | нет (нет поверхности) |

Применение:

- **Орбита:** `planet_atmosphere.gdshader`: `intensity = 0.45 + 0.6·Density01` (вместо фикс. 0.75),
  `density = 0.5 + Density01`, `atmosphere_color = SkyHorizon`, `sunset_color = SunsetColor`;
  добавлять ореол по `Density01 > 0.05` (а не только по `HasWater || Clouds > 0.15`), чтобы тонкие
  атмосферы тоже читались; `rim_power` 2.6–3.2. Планетный шейдер получает палитру `BiomeId` и
  `ShaderSeed`.
- **Посадка/2D-прототипы:** `atmosphere_daynight.gdshader`: `use_sun_direction = true`, `sun_direction`
  из `PlanetRotation`/сайта, `star_seed = ShaderSeed`, цвета неба/горизонта/тумана из
  `AtmosphereProfile`, `ground_enabled`; `clouds_water_daynight.gdshader`: `seed = ShaderSeed`,
  `cloud_coverage`, `cloud_density`, `water_deep/shallow`, `time_offset` из `SimTime`/угла вращения
  (вместо `TIME`), `sun_orbit_speed` можно оставить для демо, но в игре — `time_offset = f(θ(t))`;
  `clouds_ocean_scene` для лесных/океанических сцен; `aurora_polar_scene` при `Aurora`;
  `landing_descent.gdshader` — прототип ледяного снижения: `progress` из `LandingProfile`, `seed =
  ShaderSeed`, цвета из `Ice`-палитры.
- **LOD-параметры:** `ScaleHeightKm` задаёт толщину ореола/дымки и скорость роста непрозрачности при
  снижении: `haze = exp(-altitudeKm / ScaleHeightKm)` (визуальная дымка в `planet_sky`/оверлее);
  `Density01` — множитель `EntryHeat`/`wash` (как `AtmosphereFactor` в landing-plan); `FogDensity` —
  плотность тумана на поверхности; `CloudCoverage` — когда включать облачный слой при снижении
  (например, облака на высоте `3–6·ScaleHeightKm`).

### 5.3. Бесшовный переход космос → поверхность: концепция LOD и маскировки подмены

Полностью непрерывный зум от 9000 SU до метров невозможен в одном перспективном ряду: `Near ≈ 4e-6 SU`
при `Far = 40000 SU` даёт отношение 10^10, 24-битный depth в Compatibility не переживёт z-fighting
ореола, `float` теряет точность (см. `landing-plan.md` §4.2). Поэтому «бесшовность» — это **лестница
LOD + смена системы координат под маской**, где игрок видит непрерывное изменение, а движок делает
1–2 подмены:

| Полоса / этап | Дистанция | Что рендерится | Сиды/параметры | Маска/подмена |
|---|---|---|---|---|
| O1 — орбитальная сфера (далеко) | `> 40R` | `SphereMesh` 48×24, биом-шейдер, ореол `planet_atmosphere`, вращение `PlanetRotation` | `PlanetData.Seed`, `BiomePalette`, `AtmosphereProfile` | — |
| O2 — заход (`40R → 8R → 100 км`) | `40R` триггер `Descent` (8 с автопилот); `near/far` динамические, прочие тела скрываются | та же сфера (можно поднять сегменты до 96×48 на 8R без смены сида; визуально тот же рисунок) | те же + `sun_direction` | на 100 км (`Entry u=0.18`) — **единственная подмена O → A** под засветкой/облаком |
| A — атмосфера/снижение (`100 → 25 → 1.5 км`) | локальные **км** вокруг сайта; `near/far` 0.05/1500–3500 км → 0.002/150 км | `LandingSceneView`: 3D-патч/чанки `PlanetTerrain` + `planet_sky` (или 2D `atmosphere_daynight`/`clouds_water_daynight` как fallback A0) + облачный слой | `TerrainSeed`, `LandingSiteSeed`, `BiomeId`, `AtmosphereProfile`, `PlanetRotation` | `landing_overlay` (`wash`/`dust`/`heat`, слой 80) или портал-оверлей слоя 90; облачный слой/белая засветка цвета `SkyHorizon` |
| L — поверхность (`1.5 → 0 км`, `Landed`) | сайт в 0, `near 0.0005 км`, `far 40 км` | тот же патч/чанки, площадка, HUD `g`/`T`/координаты; ровер/кокпит | те же; `PlanetDynamics.SurfaceGravity` | — |
| Взлёт (`L → A → O`) | обратный таймлайн 4 с; на `Exit` (100 км) — **подмена A → O** | снова орбитальная сфера на `40R` | те же | обратный `wash`/облако; `WarpOverlay`/портал — только fallback |

Ключевые моменты реализации:

1. **Один источник сида на всех полосах.** `PlanetSeed` → `BiomeSeed`/`TerrainSeed`/`AtmosphereSeed`/
   `RotationSeed`; `PlanetVisuals.ApplyTo` и `LandingTuning`/`PlanetTerrain` читают одни и те же
   `BiomePalette`/`AtmosphereProfile`. Игрок узнаёт планету: тот же рисунок континентов/полос, та же
   палитра неба/тумана/моря, тот же сид шейдера.
2. **Маскировка подмены.** В `Entry` (100 км, `u ≈ 0.18`) экран уже заполнен планетой; в этот момент
   `landing_overlay` даёт всплеск `wash` (цвет `SkyHorizon` с `Density01`) + `heat` (если `Density01`
   велика) + облачный слой `clouds_water_daynight`/`clouds_ocean_scene`, скрывающий один кадр
   переключения orbital-нод на локальную сцену. Альтернатива/fallback — проверенный портал
   (`hint_screen_texture` на постоянном оверлее слоя 90, см. `portal-transition-feasibility.md`):
   он переживает смену сцены/узлов и гарантированно скрывает своп, но выглядит как синий тоннель, а
   не как атмосфера; для «космос→поверхность» предпочтительна диегетическая засветка/облако, портал —
   для телепорта/аварийного перехода (и для `WarpOverlay` между меню/игрой).
3. **Никаких подмен каждый кадр.** Смена `WorldEnvironment`/видимости нод — только на границах полос
   (O↔A), в одном кадре, под маской; камера и позиция непрерывны (в O — корабль в 0, тела вокруг; в
   A/L — сайт в 0, локальные км).
4. **Перспектива «тонкого воксельного слоя».** Сейчас в коде поверхности нет; Phase 3 идёт по
   `landing-plan.md` Phase A (радиальный heightfield-патч 21×32, ~1.3k треугольников), затем Phase B
   (POI/аутпосты/погода) и Phase C (кубическая сфера/квадродерево/стриминг `PlanetSurfaceView`, свободный
   низковысотный полёт, «на ноги»). Воксельный слой (другой агент) должен использовать те же
   `TerrainSeed`/`BiomeSeed`/`PlanetTerrain.HeightSu` как единственный источник высот и биом-палитру,
   чтобы не было расхождения «шейдер says лес — воксели says океан».
5. **Когда переход станет по-настоящему бесшовным:** постепенное увеличение детализации орбитальной
   сферы (displacement/parallax в шейдере по `PlanetTerrain` на подлёте), LOD-сфера → предварительный
   «орбитальный чанк» над сайтом, затем тот же quadtree-стриминг без смены сцены — это Phase 3+ (L),
   не раньше, чем landing-plan Phase A/B подтвердят ощущения и бюджет Compatibility/RDP.

### 5.4. Минимальные хуки скафандра/кислорода (scope small)

Не делать симуляцию выживания/газового состава. Достаточно данных и 2–3 флагов:

- `AtmosphereProfile.Breathable` (см. §4.4) и `PressureKPa`, `Radiation`, `DiurnalAmplitudeK` —
  уже в `PlanetClimate`; HUD посадки показывает `ДЫХАНИЕ: OK` или `В КОСТЮМЕ`, `g`, `T`, «НОЧНАЯ
  СТОРОНА».
- Если/когда появится выход из кокпита (Phase B/C landing-plan): `SuitState { O2Seconds }` в ядре
  (старт 600 с, расход 1/с только вне корабля на не-`Breathable` планете; пополнение в корабле/аутпосте;
  при 0 — штраф/эвакуация, без сложной медицины). В `LandingSnapshot` добавляется `bool Breathable`
  или `O2Seconds` (только при реализации — отдельный digest vN).
- Газовые гиганты — посадка запрещена (`LandingSiteGenerator.IsLandable`/`LandingTuning`), только
  орбита/облачный слой; Toxic/Radioactive/Volcanic — предупреждение/расход фильтров (как в
  `landing-plan.md` B2), не полноценная система.
- Никаких новых ресурсов/крафта на этом этапе; поля `HasFlora`/`HasAggressiveFauna`/`Radiation`
  дают только текстовые события/маркеры POI.

---

## 6. Дорожная карта, тесты, риски и единая позиция

### 6.1. Этапы

| Этап | Содержимое | Новые/изменяемые файлы (проект) | Golden / снимок | Оценка |
|---|---|---|---|---|
| **P0. Контракты и единство сида** | характеризационные golden-векторы legacy-генераторов (`SeedGoldenVectorTests`: цепочка `world→galaxy→system→planet/orbit`, первые броски); `PlanetVisuals.ApplyTo` + `PlanetData.Seed`→`ShaderSeed` в `SystemFlightView`/`MainMenu` (визуальное изменение, снимок не трогается); `StarSystemView` не трогать или пометить legacy | `tests/UnitTests/SeedGoldenVectorTests.cs`, `PlanetVisuals.cs`, `SystemFlightView.cs`, `MainMenu.cs` | снимок golden не меняется | S |
| **Phase 1. Сиды + климат/биом + вращение** | `SeedDerivation`/`SeedDomain`/`SeedVersion`; `StarClimateTable`, `PlanetClimateModel`, `BiomeId`, `AtmosphereProfile`; `PlanetRotation`; `SystemBody` + `SystemModel` отдают `Climate`/`Rotation`; `PlanetVisuals.ApplyTo` использует `BiomeId`/`AtmosphereProfile`; вращение мешей в `SystemFlightView.UpdatePlanets` (углы от `SimTime`); ореол по `Density01`; `MainMenu`/`SystemMapOverlay` берут те же данные; `ContentVersion = 1` в `WorldState` (сейв v2) | новые `src/Core/Utils/SeedDerivation.cs`, `src/Core/Systems/Climate/*.cs`, `src/Core/Systems/Planets/{PlanetRotation,PlanetDynamics}.cs`; правки `SeedHelper.cs` (только `Mix64`), `SystemBody.cs`, `StarSystemModel.cs`, `PlanetVisuals.cs`, `SystemFlightView.cs`, `MainMenu.cs`, `SystemMapOverlay.cs`, `WorldState.cs`/`SaveMigrations.cs` | **без изменений** `v4`/`e8b1b987…`; климат — overlay (Type legacy) | M |
| **Phase 2. `OrbitStyle` + `PlanetDynamics`** | `OrbitStyle`/`OrbitTimeModel` (`Kepler` default бит-в-бит; `NormalizedKepler`, `Uniform` с формулой §3.2, ретроградность, `Derive`-поток орбит); «захват» суперкруиза в локальный фрейм для аркадных стилей; `PlanetDynamics` (g_пов, μ, v_круг/v_убег) для посадки/ровера/HUD; `ShipPhysicsProfile` + модификаторы модулей (задел); HUD `g/T` | `OrbitGenerator.cs`/`OrbitData.cs`/`OrbitalMechanics.cs` (аддитивные перегрузки/поля; дефолт не менять), `StarSystemModel.cs` (опции), `WorldSimulation` (захват, `WorldRules`/`OrbitStyle`), `PlanetDynamics.cs`, тесты | дефолт `v4`/`e8b1b987…` цел; аркадные стили — отдельные тесты/реплеи; если включаются в снимок — `v5` | M/L |
| **Phase 3. Бесшовный переход/LOD** | landing-plan Phase A: `LandingTuning/Phase/Profile/Site/SiteGenerator/PlanetTerrain`, `LandingSnapshot`, `TakeOffCommand`, `LandingSceneView`, `LandingTerrainBuilder`, `planet_sky`/`planet_terrain`/`landing_overlay`; переход O↔A под `wash`/облаком; данные из `BiomeId`/`AtmosphereProfile`/`PlanetDynamics`; газовые гиганты не сажаются; затем Phase B (POI/аутпосты/погода) и Phase C (кубическая сфера/квадродерево/стриминг, воксельный слой, «на ноги», O2-хук) | `src/Core/Systems/Planets/*`, `src/Core/Simulation/*Landing*`, `TakeOffCommand`, `CommandCodec`, Presentation-файлы landing-plan, шейдеры | LandingSnapshot → `darkspace-snapshot-v5` + ручное ревью golden (в golden-сценарии посадка не вызывается — проверить, что изменились только новые поля) | L |

Порядок и зависимости: P0 → Phase 1 (не зависит от посадки; климат/вращение можно проверять в полёте
и меню) → Phase 2 (захват суперкруиза — до включения аркадных стилей в игру) → Phase 3 (требует
`PlanetTerrain`, `PlanetDynamics`, `BiomeId`; воксельный слой другого агента подключается к тем же
сидам/высотам). Если ресурс ограничен, минимально ценный срез для видения — P0 + Phase 1 + §3.5
(вращение), с `OrbitStyle` за флагом.

### 6.2. Тесты

1. **Seed golden vectors (обязательно, до изменений):** таблица §2.5 — точные `ulong`; проверка
   `SeedHelper.Combine` (legacy), `FromString`, `DeterministicRandom` первые значения,
   `SeedDerivation.Derive` для всех доменов, `version = 2`; тест не зависит от платформы (только
   целые).
2. **Детерминизм и доменная изоляция:** `Derive(parent, domain, i) == Derive(parent, domain, i)`
   дважды/в параллель; `Derive(parent, D, 0) != Derive(parent, D, 1)`; разные домены дают разные
   значения на выборке; `Derive(parent, D, 0, v1) != Derive(parent, D, 0, v2)`; вывод домена не
   меняется при изменении других доменов (например, сид имени не влияет на климат); `PlanetClimate/
   Rotation` из `StarSystemModel` совпадают с прямым вызовом `Derive(planet.Seed, …)` (единый
   источник для карты/полёта/меню/посадки).
3. **Кросс-платформенность:** unit-тесты на Windows/Linux CI (job `replay-windows` уже есть);
   любые новые `double`-поля снимка — через `SnapshotDigest` (6 знаков); классификации — только
   целые/квантованные; в шейдерах сид — 24-битный `float`, одинаковый в сценах.
4. **Климат — санити распределений (не жёсткие проценты, широкие коридоры):** на детерминированной
   выборке (например, 200 систем из фиксированных сидов, по 12 слотов):
   - для G-звёзд слот 0 почти никогда не Ice/GasGiant? (газ может быть 14 %; допускаем 0–25 % Ice на
     слоте 0 и ≥ 70 % Ice+Rocky на слотах ≥ 6); для O/B/A слот 0 — преимущественно Volcanic/Desert/
     Rocky (≥ 70 %), Ice — редкость; для M — Ice+Rocky ≥ 70 % на всех слотах;
   - `GasGiant` в целом 12–18 % (с учётом слота ≥ 4 — до 22 %);
   - `Breathable` встречается только у Oceanic/Jungle/Temperate с hab ≥ 45 и не у газовых гигантов;
   - все поля конечны, `0 ≤ Habitability ≤ 100`, `0.3 ≤ GravityG ≤ 2.5`, `0 ≤ Density01 ≤ 1`;
   - после заморозки — характеристическая гистограмма (точные counts по фиксированной выборке) как
     регрессия, обновляется только при `version++`.
5. **Орбиты (`OrbitStyle`):** `Kepler` — все существующие тесты без изменений (Кеплер-3, 702.5 с,
   golden); `Uniform` — `PeriodSeconds == 1800 ± 1e-3` у всех тел, `PositionAt(T) ≈ PositionAt(0)`,
   угловая скорость одинакова, `e/i` в диапазонах; `NormalizedKepler` — `T` в 899..3603 с, отношение
   `T_max/T_min ≤ 4.01`, `T(a_ref) ≈ 1800`; ретроградность — `cos(i) < 0`, обратный обход по
   времени; `Derive`-поток орбит детерминирован; захват суперкруиза — после автосброса у внешней
   планеты корабль в локальном фрейме и может дойти до `DockRadius`; дефолтный `Kepler` не задет.
6. **Вращение:** `RotationAngleAt(0) == θ0`, `AngleAt(T_rot) ≈ θ0 (mod 2π)`, ретроградный знак,
   период в диапазоне, наклон в `[0, π/6]`; одинаковые вызовы в разном порядке времени (чистая
   функция); визуальный smoke: меш вращается, терминатор движется, `sun_direction` корректен.
7. **Снимок/replay:** дефолт — `ScalePhysicsTests.Digest_V4…`, `SimulationReplayTests` без
   изменений; при `v5` — сначала проверить, что изменились только новые поля/позиции планет,
   затем новый литеральный hash вручную (skill `darkspace-replay`), обновить
   `docs/simulation-replay.md`; тест чувствительности digest к `OrbitStyle`/`ContentVersion`.
8. **Совместимость сейвов:** `ContentVersion = 1` читает старые сейвы; `WorldSeed`/hex-ключи
   round-trip; `DiscoveredPlanets` старые ключи `"g:s:p"` читаются; новые ключи `"sk:…:p:n"` не
   конфликтуют.
9. **Визуальная проверка:** headless smoke + movie-capture под `--rendering-method gl_compatibility`:
   меню/полёт с новыми биом-палитрами и вращением; шейдеры компилируются; позже — кадры посадки до/после
   подмены (нет «дырки»/z-fighting).

### 6.3. Риски и меры

| Риск | Последствие | Мера |
|---|---|---|
| Случайное изменение legacy-генератора/порядка RNG | ломаются golden и старые сейвы | P0 golden-векторы; legacy-функции не трогать; новое — только новые домены/файлы; `version++` для изменений вывода |
| `Uniform`/`NormalizedKepler` делают внешние планеты быстрее корабля | невозможно догнать/состыковаться, «планета улетела» | `Kepler` по умолчанию; «захват» суперкруиза/расширенный локальный фрейм до включения; тест подхода к планете 11 |
| Смена типа планеты 0 меняет радиус планеты-хозяина станции | другой спавн → golden | Phase 1 overlay не меняет `PlanetType`; v5 — только с ручным ревью golden |
| `TIME` в шейдерах vs `SimTime` | фазы/анимации не воспроизводятся в реплее/паузе | визуальный слой: `ShaderSeed` одинаков; `time_offset`/`sim_time` в новые/копии шейдеров; никогда не использовать `TIME` в геймплейных решениях |
| `double`/`libm` на разных платформах | границы биомов/позиции расходятся в младших битах | целые пороги, квантование 0.1 K/0.1°, `Sqrt`+floor; digest 6 знаков; CI Windows+Linux |
| Шейдерный `float`-сид (24 бита) | разные планеты могут получить одинаковый визуальный сид | это только визуал; идентичность — 64-битный `PlanetSeed`; 24-битный derived seed достаточен для разнообразия |
| `ContentVersion` и старые сейвы | после смены правил старые планеты «меняются» | хранить версию в сейве, держать старую ветку генератора; «паспорт» посещённой планеты при необходимости |
| Разрастание сейвов/данных | не хранить сгенерированное | хранить только seed/version/изменения игрока; LRU-кэши в памяти |
| Гонки/порядок при параллельной генерации | разный результат | каждый поток — свой `DeterministicRandom` от под-сида; никаких общих списков; интеграционный тест parallel==sequential |
| Слишком много биомов/шейдеров сразу | бюджет Compatibility/RDP | переиспользовать существующие шейдеры/палитры; новые 3D-шейдеры — только в Phase 3; quality 1..3 |

### 6.4. Чего НЕ делать

- Не делать полную климатическую модель (энергобаланс, циркуляцию, давление/ветра, сезоны, тектонику,
  эволюцию): только формула `T_eq + greenhouse` и пороги.
- Не запускать N-body/ОТО/гравитацию планет в реальном времени для всех тел/в `WorldSimulation` по
  умолчанию; N-body/прецессии — только как опциональный прекомпьютированный слой (§6.5).
- Не менять `SystemScale` (вариант C), `ShipPhysicsProfile.Default`, `SnapshotDigest` v4, legacy-
  генераторы и порядок их RNG «заодно»; не переписывать `PlanetData.Seed` для legacy.
- Не использовать `System.Random`, `HashCode.Combine`, `string.GetHashCode`, `DateTime`, `Guid`,
  `GD.Randi()` в Core-генерации; не хэшировать `float`/`double`/строки в новых сидах; не использовать
  `Math.Pow/Sin/Cos` в порогах классификации.
- Не включать `Uniform`/`NormalizedKepler`/климатические типы дефолтом без «захвата» суперкруиза,
  v5-снимка и ручного ревью golden.
- Не пытаться сделать бесшовный зум 10^9 одним рядом/без полос; не подменять сцену каждый кадр; не
  использовать `WarpOverlay` как основной переход в атмосферу (только fallback/портальный своп).
- Не хранить планету/галактику целиком, не перечислять миллиарды планет, не строить UI по всем
  звёздам; не обещать «18 квинтиллионов сгенерированных планет» — только адресное пространство.
- Не дублировать логику климата/сида в шейдерах или `StarSystemView`: единственный источник —
  `StarSystemModel`/Core, представление только читает.
- Не смешивать в одном изменении Phase 1/2/3: каждая фаза — самостоятельный инкремент с тестами.

### 6.5. Конфликты с параллельными исследованиями и единая позиция

| Документ | Что предлагает | Конфликт/пересечение | Как объединяем |
|---|---|---|---|
| `docs/cosmos-study-generation.md` | SpaceEngine-подобная генерация: `GalaxyOctree`, `Morton3D`, `StarKey` (64 бита: galaxy 8 + depth 4 + Morton 42 + ordinal 10), октодерево яркости, `Noise3D`/fBm/Worley/crater, `PlanetTerrain`, `CubeSphere`/quadtree/LOD, `PlanetVisuals.ApplyTo`, «legacy заморозить» | согласны в главном (аддитивные слои, legacy frozen, `StarKey`, единый сид планеты); расходимся в деталях сидов (там строковые теги `"octree-node"`/`"star"` + `Combine`, у нас числовые домены/версия) и в объёме (там нет климата/орбитального стиля) | Принимаем `StarKey` как структурированный ID и `StarRef`; для новых сидов используем `SeedDerivation.Derive` с числовыми доменами (`OctreeNode`, `Star`, `Planet`, `Orbit`, `Station`), а не новые строки; `StarKey` упаковывается в `ulong` для `index`; «18 квинтиллионов» считаем как в §2.8; октодерево — отдельная фаза после/параллельно Phase 1, не блокирует климат/вращение; `PlanetTerrain`/воксели потребляют `TerrainSeed`/`BiomeSeed` из этой иерархии |
| `docs/cosmos-study-physics.md` | Kepler-ядро (Halley/universal, `VelocityAt`, эфемеридный кэш), опционально секулярные прецессии/прекомпьютированный N-body, ОТО-визуал ЧД/НЗ, слоистое дифференциальное вращение газовых гигантов; «не менять `PositionAt`/орбиты по умолчанию без v5» | видение владельца хочет одинаковый ~30-мин период (не физический Кеплер); физика-док хочет честный Кеплер и N-body | `OrbitStyle.Kepler` (default) — это и есть физический контур: геометрия/солвер общие, `PositionAt` для него бит-в-бит; `NormalizedKepler`/`Uniform` — явные игровые режимы времени (γ-параметр), не выдаваемые за закон Кеплера; N-body/прецессии — только как опциональный `EphemerisV2`/прекомпьютированный слой поверх `Kepler` (для «хаотических» систем/карты), не рантайм-симуляция всех планет; визуальные эффекты ЧД/газовых гигантов (ray-march, `sim_time`, дифференциальное вращение) — «где визуальный выигрыш высок», делят с нами `PlanetRotation`/`sim_time` и не конфликтуют с сидами |
| `docs/landing-plan.md` | Phase A: управляемая посадка 8 с, полосы O/A/L, `LandingTuning/Phase/Profile/Site/Terrain/Dynamics`, `LandingSnapshot`, `TakeOffCommand`, 3D `planet_sky`/`planet_terrain`/`landing_overlay`; Phase B/C — поверхность/стриминг/«на ноги» | landing-plan использует `AtmosphereFactor(type)` и `PlanetData.Gravity`/`Seed`; у нас — `BiomeId`, `AtmosphereProfile`, `PlanetDynamics` из климата | Phase 3 = landing-plan Phase A, но палитра/туман/небо/облака/`EntryHeat`/`wash`/гравитация берутся из `PlanetClimate`/`AtmosphereProfile`/`PlanetDynamics` (совместимо с `AtmosphereFactor` §8.1); `LandingSiteSeed` — из `LandingSite`-домена; воксельный слой — тот же `PlanetTerrain`/`TerrainSeed`; O2/скафандр — минимальные хуки §5.4 |
| `docs/portal-transition-feasibility.md` | `hint_screen_texture` на постоянном оверлее слоя 90 переживает смену сцены, скрывает своп; портал как переход | для O↔A лучше диегетическая засветка/облако, чем синий портал | Используем `landing_overlay` (`wash`/`dust`/`heat`, слой 80) как основной маскировщик подмены O↔A; портальный оверлей — fallback/телепорт/смена меню; оба проверены под Compatibility |
| `docs/unification-plan.md`, `docs/gameplay-audit.md` | единый `SessionHost`/`GameView`, сейв v2, `CaptureState/RestoreState`, один хост/часы; «Смена» с контрактами и межсистемными перелётами | добавление `ContentVersion`/`StarKey`/`OrbitStyle` в состояние, второй `_simTime` в `StarSystemView`, изменение таймингов перелётов при аркадных орбитах | Сейв v2 дополняется `ContentVersion`/`StarKey`; единый `SimTime` снимка — единственное время геймплея (старая карта либо удаляется, либо читает `SimTime`); при включении аркадных орбит пересчитать тайминги контрактов/суперкруиза и обновить golden осознанно |

**Единая позиция («прагматичный гибрид»):**

| Слой | Решение | Почему |
|---|---|---|
| Идентичность, сиды, имена, POI, климат/биом, вращение, день/ночь | **детерминированная процедурная генерация** от 64-битного сида; простые формулы/пороги; `ContentVersion` | масштаб, воспроизводимость, локальность, ноль серверного хранилища |
| Орбитальная геометрия, масштаб, стыковка, локальный фрейм, суперкруиз | **вариант C** (`SystemScale`) без изменений; геометрия орбит — эллипс Кеплера | уже работает, тесты и golden; пропорции реалистичны |
| Параметризация времени орбит | `OrbitStyle.Kepler` по умолчанию; `NormalizedKepler`/`Uniform` + «захват» суперкруиза — опция для аркадного мира | уважает и физику/golden, и видение владельца; переключение осознанное (v5) |
| Корабль/поверхность | `ShipPhysicsProfile` (скриптовые параметры, ракетное Δv сохранено); `g_пов` из типа+сида — только посадка/ровер/взлёт | «поведение скриптовое, а не взаимодействие масс», но не ломает вариант C |
| N-body/ОТО/прецессии | только опциональный прекомпьютированный/аналитический слой для hero-сцен и «хаотических» систем; не рантайм для всех | дорого, ломает golden, низкая отдача в 10–20-мин рейсе |
| Где реализм/ray-march реально окупается | ЧД (линзирование/аккреционный диск), газовые гиганты (слои/полосы), кольца (когда появятся), рельеф/атмосфера около посадки (3D-шейдеры/чанки) | визуальный выигрыш высок, а геймплейной цены почти нет |
| Где аркада/упрощение | климат (биом по расстоянию), LOD-переход (полосы + маска), атмосфера как параметры, `TIME`→`SimTime` только визуально | сложность симуляции не видна игроку и не нужна для масштаба |

### 6.6. Top-5 рекомендуемых следующих шагов

1. **P0 (сейчас, S):** добавить `SeedGoldenVectorTests` (векторы §2.5) и унифицировать сид планеты в
   представлении (`PlanetVisuals.ApplyTo` по `PlanetData.Seed`/`ShaderSeed` в меню, полёте, карте),
   не трогая снимок и golden.
2. **Phase 1 (M):** реализовать `SeedDerivation`/`SeedDomain`/`SeedVersion`, `PlanetClimateModel` +
   `AtmosphereProfile` + `BiomeId` (overlay-режим, без смены `PlanetType`), `PlanetRotation` с
   вращением мешей от `SimTime` и единой палитрой/ореолом; тесты seed-векторов, климата и вращения.
3. **Phase 2a (M):** `OrbitStyle` (`Kepler` default, `NormalizedKepler` γ=0.25, `Uniform` γ=0) через
   формулу `T_i = T_ref·(a_i/a_ref)^(1.5γ)` + ретроградность + тесты; **до** включения аркадных
   стилей в игру — «захват» суперкруиза в локальный фрейм (иначе внешние планеты не догнать).
4. **Phase 2b (M):** `PlanetDynamics` (`g_пов`, `μ`, `v_убег`) из `BiomeId`/`Gravity`, модификаторы
   `ShipPhysicsProfile` для модулей, HUD `g/T/дыхание`; решение владельца о `v5`-дефолте
   (климатические типы + `NormalizedKepler`) с планом ручного ревью golden.
5. **Phase 3 (L):** landing-plan Phase A (8-секундный спуск, полосы O/A/L, 3D-патч + `planet_sky`/
   `planet_terrain`, подмена под `landing_overlay`/облаком, данные из `BiomeId`/`AtmosphereProfile`/
   `PlanetDynamics`), затем Phase B/C (POI/аутпосты/погода, cube-sphere чанки/воксели, «на ноги» и
   O2-хук); портал-оверлей — fallback.

---

*Файл создан в рамках design-only исследования; существующий код, тесты, шейдеры и другие документы не изменялись.
Все числа формул проверены арифметически; golden-векторы сидов вычислены по точным формулам `SeedHelper`/`SeedDerivation`.*
