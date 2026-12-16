# Dark Space — физика экзотических объектов: Phase 0 (ядро)

**Дата:** 2026-12-16
**Статус:** Phase 0 реализована как автономный детерминированный модуль `src/Core/Exotic/**`
(namespace `DarkSpace.Core.Exotic`). В `StarSystemModel`, `WorldSimulation`, `SimulationSnapshot`,
`SnapshotDigest`, golden, UI, сеть и шейдеры **не интегрирована**; существующие файлы не изменялись.
**Основание:** `ROADMAP.md` → «Бесшовный мир» → «Экзотические объекты и физика», `AGENT.md` §4.1 (physics-first),
`docs/physics-v2-implementation.md`, `docs/cosmos-study-physics.md`, `docs/cosmos-study-rendering.md`.
**Область изменений:** только новые файлы `src/Core/Exotic/*.cs`, `tests/UnitTests/Exotic*Tests.cs`,
`docs/exotic-physics-phase0.md`.

---

## 1. Что реализовано

- **Каталог** `ExoticCatalog` из 17 детерминированных определений `ExoticObjectDefinition`:
  4 чёрные дыры (`bh-stellar`, `bh-massive`, `bh-supermassive`, `bh-dormant`),
  2 пульсара (`pulsar-crab`, `pulsar-millisecond`), магнетар (`magnetar-prime`),
  кварковая звезда (`quark-star`), 2 газовых гиганта (`gas-giant-jupiter`, `gas-giant-hot`),
  7 активных звёзд классов O, B, A, F, G, K, M (`star-o` … `star-m`).
- **Модели-данные:** тип, масса в M☉, радиус в AU, `ExoticParameters` (светимость, температура, период/фаза
  вращения, наклон магнитной оси, конус и вклад луча, поле, аккреция/диск, ветер, вспышки, атмосфера),
  `ExoticVisualHints` (цвета/свечение/линзирование/наклон диска), редкость и базовая опасность.
- **Чистая физика** `ExoticPhysics` (статический partial-класс):
  - гравитация `GravityAt`, `GravityMagnitudeAt`;
  - приливы `TidalTensorAt`, `TidalAccelerationAt`, `TidalStretchAt`, `TidalAccelerationAcrossShip`;
  - радиация `RadiationFluxAt` (без/с модуляцией), `DoseRateAt`, `FlareIntensityAt`, звёздный ветер;
  - метрика Шварцшильда `SchwarzschildRadiusKm/Au`, `HorizonRadiusAu`, `PhotonSphereRadiusAu`,
    `IscoRadiusAu`, `ShadowRadiusAu`;
  - аккреционный диск `DiskLuminositySolar`, `DiskInnerRadiusAu`, `DiskOuterRadiusAu`,
    `AccretionDiskTemperature`, `AccretionDiskPeakTemperature`, `AccretionDiskIntensity`,
    `AccretionDiskColor`, `BlackbodyColor`, `IsInAccretionDisk`;
  - пульсары/магнетары `PulsePhase`, `BeamAxis`, `BeamVisibility`, `BeamVisibilityAt`, `MagneticFieldAt`;
  - газовые гиганты `AtmosphereDensityAt`, `AtmospherePressureAt`, `IsInsideAtmosphere`,
    `EntryHeatingWPerM2`, `EntryHeatingFromDensity`;
  - границы `SurfaceRadiusAu`, `AtmosphereTopRadiusAu`, `MinimumStableOrbitAu`,
    `SpaghettificationRadiusAu`, `RadiationDangerRadiusAu`, `MagneticDangerRadiusAu`, `DangerRadiusAu`;
  - опасности `HazardFlagsAt`, `HazardLevelAt` и сводный срез `SampleAt` → `ExoticSample`.
- **Экземпляр в мире** `ExoticObjectInstance` (фиксированная позиция или кеплерова орбита вокруг
  звезды/системы через `OrbitalMechanics`) и **JSON-сохранение** `ExoticSaveState` (camelCase,
  `System.Text.Json`, версия схемы 1, валидация и отбраковка повреждённых данных).
- **Тесты** `tests/UnitTests/ExoticCatalogTests.cs`, `ExoticPhysicsTests.cs`, `ExoticPulsarTests.cs`,
  `ExoticPersistenceTests.cs` — 63 тест-кейса (xUnit, включая `[Theory]`): метрика Шварцшильда на
  известных массах, инварианты гравитации/приливов, `1/r²` радиации/дозы, детерминизм фазы/импульсов,
  периодичность луча, профиль и цвет диска, опасности (горизонт/спагеттификация/радиация/атмосфера),
  детерминизм `SampleAt` (2 прогона), JSON round-trip/битые данные, отсутствие запрещённых API.

### Файлы модуля

| Файл | Основные типы/методы |
|---|---|
| `src/Core/Exotic/ExoticEnums.cs` | `ExoticObjectKind`, `ExoticRarity`, `ExoticHazardLevel`, `ExoticHazardFlags` |
| `src/Core/Exotic/ExoticColor.cs` | `ExoticColor` (sRGB 0..255, `ToHex`) |
| `src/Core/Exotic/ExoticVisualHints.cs` | `ExoticVisualHints` (цвета, свечение, линзирование, наклон диска) |
| `src/Core/Exotic/ExoticParameters.cs` | `ExoticParameters` |
| `src/Core/Exotic/ExoticObjectDefinition.cs` | `ExoticObjectDefinition` |
| `src/Core/Exotic/ExoticCatalog.cs` | `ExoticCatalog` (17 объектов, `All/ById/Get/TryGet/Find`) |
| `src/Core/Exotic/ExoticTidalTensor.cs` | `ExoticTidalTensor` (`Apply`, `Trace`, `RadialStretch`) |
| `src/Core/Exotic/ExoticSample.cs` | `ExoticSample` |
| `src/Core/Exotic/ExoticPhysics.cs` | константы, радиусы ЧД, гравитация, приливы, поле, границы, опасности |
| `src/Core/Exotic/ExoticPhysics.Radiation.cs` | светимость, поток/доза, вспышки, ветер, диск, цвет чёрного тела |
| `src/Core/Exotic/ExoticPhysics.Pulsar.cs` | фаза вращения, ось луча, видимость луча |
| `src/Core/Exotic/ExoticPhysics.Atmosphere.cs` | плотность/давление атмосферы, нагрев при входе |
| `src/Core/Exotic/ExoticPhysics.Sample.cs` | `SampleAt` для определения и экземпляра |
| `src/Core/Exotic/ExoticObjectInstance.cs` | `ExoticObjectInstance` |
| `src/Core/Exotic/ExoticSaveState.cs` | `ExoticSaveState`, `ExoticInstanceSaveEntry`, `ExoticOrbitSaveData` |
| `tests/UnitTests/ExoticCatalogTests.cs` | каталог, полнота, согласованность с V2, запрещённые API |
| `tests/UnitTests/ExoticPhysicsTests.cs` | метрика, гравитация/приливы, радиация, диск, атмосфера, опасности, `SampleAt` |
| `tests/UnitTests/ExoticPulsarTests.cs` | фаза/период, луч, импульсы, магнитное поле, кварковая звезда |
| `tests/UnitTests/ExoticPersistenceTests.cs` | экземпляры, Кеплер, JSON round-trip и битые данные |

---

## 2. Единицы и κ-масштаб

Единицы ядра согласованы с физикой V2 (`ScaleModelV2`, `docs/physics-v2-implementation.md`):

| Величина | Единица модуля | Пересчёт/примечание |
|---|---|---|
| Длина | AU | `1 AU = 149 597 870.7 км = 1.495978707e11 м` |
| Время | игровая секунда | `1 игровая с = κ = 52 596 физических с` (год = 600 игровых с) |
| Масса | M☉ (кг для СИ-формул) | `ScaleModelV2.SolarMassKg = 1.98847e30 кг` |
| Гравитационный параметр | AU³/с² | `μ = (M/M☉)·ScaleModelV2.MuSun`, `MuSun = 1.0966227112321509e-4` |
| Гравитация/приливы | AU/с² (и `g` = AU/с² / `StandardGravity`) | `g⊕ = ScaleModelV2.StandardGravity = 0.181601312229709 AU/с²` |
| Скорость света | м/с (СИ) | `299 792 458`; `c_игра = c·κ` при необходимости |
| Радиус Шварцшильда | км/AU из массы | `r_s = 2GM/c² = 2.95325 км·(M/M☉)`; `1 км = 1/AuKm AU` |
| Светимость | Вт (вход — L☉) | `L☉ = 3.828e26 Вт` |
| Поток радиации | Вт/м² | расстояние из AU переводится в метры |
| Доза | Зв/игровую с | `DoseRate = Flux · 1.0e-8` (игровой коэффициент поглощения × κ) |
| Температура | К | постоянная Стефана — Больцмана 5.670374419e-8 Вт·м⁻²·К⁻⁴ |
| Аккреция | M☉/игровую с | физический темп `Ṁ_СИ = Ṁ_игра / κ`; `L = η·Ṁ_СИ·c²` |
| Атмосфера | кг/м³, Па, км | высота `h = r − R` в км, шкала `H` в км, скорость входа — м/с |

Ключевые константы объявлены публично в `ExoticPhysics` (`SchwarzschildRadiusKmPerSolarMass`,
`DoseRateSvPerGameSecondPerFlux`, пороги дозы/приливов/атмосферы и т. д.), поэтому тесты и будущие
фазы используют один источник истины.

**Игровые условности (честно):**
- Периоды вращения компактных объектов заданы в **игровых секундах** (0.42–6 с) и подобраны
  наблюдаемыми при тике 1/60 с; физический период 0.033 с после κ-сжатия был бы ≈6e-7 игровой с.
  Массы, радиусы, гравитация, радиусы Шварцшильда/ISCO/фотонной сферы и температуры диска —
  физические.
- Коэффициент дозы `1.0e-8 Зв/игровую с на Вт/м²` — игровая калибровка: на 1 AU от G-звезды
  (≈1361 Вт/м²) даёт ≈1.36e-5 Зв/игровую с (уровень `Low`).
- Гравитация — ньютоновская точечная масса (`Astro.PointMassAcceleration`); ОТО-поправки
  используются только для характерных радиусов Шварцшильда (горизонт, фотонная сфера, ISCO, тень)
  и зон опасности. Метрика Керра/заряд не моделируются.

---

## 3. Объекты и формулы

### 3.1. Чёрные дыры (`ExoticObjectKind.BlackHole`)

- Радиус горизонта: `r_s = 2GM/c²`; в каталоге `RadiusAu = r_s` (10 M☉ → 29.53 км).
- Фотонная сфера: `r_ph = 1.5·r_s = 3GM/c²`.
- ISCO (Шварцшильд): `r_isco = 3·r_s = 6GM/c²` (10 M☉ → 88.60 км).
- Видимая тень для удалённого наблюдателя: `r_sh = (3√3/2)·r_s ≈ 2.598·r_s` (подсказка рендеру).
- Гравитация: `a = −μ·r/|r|³`.
- Приливный тензор: `T_ij = μ·(3·n_i·n_j − δ_ij)/r³`, след 0; растяжение вдоль радиуса `+2μ/r³`,
  сжатие поперёк `−μ/r³`. Приливное ускорение поперёк корабля длиной `L`:
  `Δa = 2μ·L/r³`; радиус спагеттификации `r_spag = ∛(2μL / (10·g⊕))` (по умолчанию `L = 50 м`).
- Аккреционный диск (тонкий диск Шакуры — Сюняева, нулевой момент на ISCO):
  `T(r) = [3GMṀ/(8πσr³)·(1 − √(r_in/r))]^(1/4)`, `r_in = r_isco`, `r_out = DiskOuterRadiusRs·r_s`;
  максимум при `r = (49/36)·r_in`, на `r_in` температура 0; вне `[r_in, r_out]` — 0.
  `Ṁ_СИ = AccretionRateSolarPerGameSecond · M☉ / κ`, `L_диск = η·Ṁ_СИ·c²`.
  `AccretionDiskIntensity = (T/T_peak)^4` (0..1); цвет — `BlackbodyColor(T)`.
- Тонкий диск лежит в локальной плоскости XY, полутолщина `0.05·r_цил`; `IsInAccretionDisk`
  проверяет радиус и `|z|`.
- Радиация: изотропный поток `L/(4πr²)`; доза `Flux · 1e-8 Зв/игровую с`.

### 3.2. Пульсары, магнетары, кварковые звёзды

- Типы: `Pulsar` (2 шт.), `Magnetar`, `QuarkStar`; массы 1.4–1.9 M☉, радиусы 10–12 км.
- Фаза вращения: `PulsePhase(t) = frac(SpinPhaseAtEpoch + t / SpinPeriodGameSeconds)`.
- Магнитная ось наклонена на `MagneticAxisTiltRadians` от +Z и вращается с фазой:
  `axis = (sin α·cos(2πφ), sin α·sin(2πφ), cos α)`; противоположный луч — `−axis`.
- Видимость луча `BeamVisibility(dir, t)` ∈ [0,1]: максимум по двум конусам полуугла
  `BeamHalfAngleRadians`; внутри конуса линейно спадает от 1 на оси до 0 на границе, вне — 0.
  Периодична по `t` с периодом вращения, от расстояния не зависит.
- Поток с лучом: `Flux = baseFlux · (1 + BeamLuminosityFactor·BeamVisibility)`; по-прежнему `1/r²`
  при фиксированном направлении/времени.
- Магнитное поле (диполь): `B(r) = B_пов·(R/r)³`; пороги опасности 1e4 / 1e8 / 1e10 Тл.

### 3.3. Газовые гиганты

- База каталога: `gas-giant-jupiter` берёт массу и радиус из `ScaleModelV2.Planet(PlanetType.GasGiant)`
  (R = 71 492 км, M ≈ 9.5447e-4 M☉, g ≈ 2.52 g⊕); `gas-giant-hot` — раздутый и нагретый вариант.
- Атмосфера: `ρ(h) = ρ₀·exp(−h/H)` для `h = r − R ≤ R·(TopFactor − 1)`, иначе 0;
  `ρ₀` = плотность на опорном радиусе (0.16 кг/м³ у юпитерианского), `H` = 27 км (45 км у горячего).
- Давление (изотермическая гидростатика): `P ≈ ρ·g·H`; `g` переводится из AU/с² в м/с² делением на κ²
  и умножением на метры AU. Под опорным радиусом используется поверхностная `g`, чтобы сжатие
  оставалось монотонно опасным.
- Нагрев при входе (Сэттон — Грейвс): `q = 1.7415e-4·√(ρ/R_n)·v³`, Вт/м² (`v` — физические м/с,
  `R_n` — радиус носка, м); растёт как `v³`, `√ρ`, обратно `√R_n`.

### 3.4. Активные звёзды

- 7 классов O..M: масса/радиус из `ScaleModelV2.Star(SpectralClass)`, светимости 2e5…0.02 L☉,
  температуры 40 000…3 200 К, основной цвет — `BlackbodyColor(T)`.
- Вспышки: периодический синусоидальный импульс в окне `FlareDurationGameSeconds` внутри цикла
  `FlareIntervalGameSeconds` со сдвигом `FlarePhase`: `I(t) = sin(π·local/duration)` ∈ [0,1];
  поток умножается на `1 + (FlareMultiplier − 1)·I(t)`; при `I ≥ 0.5` выставляется флаг `Flare`.
- Звёздный ветер: `ρ_v(r) = ρ₁AU / r²`, динамическое давление `P_v = ρ_v·v_v²`;
  при `P_v ≥ 1e-5 Па` выставляется флаг `StellarWind`.

### 3.5. Опасности и границы

`HazardLevelAt(definition, position, time)` объединяет (максимум уровней):
- `BlackHole`: `r ≤ r_s` → `Lethal` + `Horizon`;
- поверхность не-газового объекта (`r ≤ R`) → `Lethal` + `Thermal`;
- прилив поперёк корабля: `≥10 g` → `Critical` + `Spaghettification`, `≥1 g` → `High`,
  `≥0.1 g` → `Moderate`, `≥0.01 g` → `Low`;
- доза: `≥1e-1 / 1e-2 / 1e-3 / 1e-4 / 1e-5` Зв/игровую с → `Lethal / Critical / High / Moderate / Low`;
- гравитация `≥6 g` → не выше `High` + `HighGravity` (в свободном падении не убивает сама по себе);
- магнитное поле: `≥1e10 / 1e8 / 1e4 Тл` → `Lethal / Critical / High` + `Magnetic`;
- газовый гигант: внутри атмосферы — `Atmosphere`; давление `≥1e9 Па` → `Lethal`,
  `≥1e7 Па` → `Critical`, плотность `≥0.1 кг/м³` → `High`, `≥0.01` → `Moderate`, `>0` → `Low`;
- ветер с давлением `≥1e-5 Па` → не выше `Low`.

Границы: `SurfaceRadiusAu` (для ЧД — горизонт), `AtmosphereTopRadiusAu`, `MinimumStableOrbitAu`
(ЧД — ISCO; компактные — 2R; газовый гигант — верх атмосферы; звезда — 2R),
`SpaghettificationRadiusAu`, `RadiationDangerRadiusAu` (по порогу `Low` без вспышки),
`MagneticDangerRadiusAu`, `DangerRadiusAu` (максимум характерных зон).

---

## 4. Публичный API (кратко)

```csharp
using DarkSpace.Core.Data;
using DarkSpace.Core.Exotic;

// Каталог
ExoticObjectDefinition bh = ExoticCatalog.Get(ExoticCatalog.BlackHoleStellarId);
ExoticObjectDefinition pulsar = ExoticCatalog.Get(ExoticCatalog.PulsarCrabId);
ExoticObjectDefinition jupiter = ExoticCatalog.Get(ExoticCatalog.GasGiantJupiterId);
ExoticObjectDefinition sun = ExoticCatalog.Get(ExoticCatalog.StarGId);

// Метрика и границы
double rsKm = ExoticPhysics.SchwarzschildRadiusKm(bh.MassSolar);       // 29.53 км для 10 M☉
double iscoAu = ExoticPhysics.IscoRadiusAu(bh);                        // 3·r_s
double spagAu = ExoticPhysics.SpaghettificationRadiusAu(bh);          // ∛(2μL/10g), L = 50 м
double dangerAu = ExoticPhysics.DangerRadiusAu(bh);

// Чистые поля в точке относительно центра
Vector3D point = new(0.02, 0.0, 0.0);
Vector3D gravity = ExoticPhysics.GravityAt(pulsar, point);            // AU/с²
ExoticTidalTensor tide = ExoticPhysics.TidalTensorAt(pulsar, point);
double flux = ExoticPhysics.RadiationFluxAt(sun, point, timeSeconds: 90.0);
double dose = ExoticPhysics.DoseRateAt(sun, point, 90.0);             // Зв/игровую с

// Диск, луч, атмосфера
double tDisk = ExoticPhysics.AccretionDiskTemperature(bh, ExoticPhysics.IscoRadiusAu(bh) * 1.36);
ExoticColor diskColor = ExoticPhysics.AccretionDiskColor(bh, ExoticPhysics.IscoRadiusAu(bh) * 2.0);
double phase = ExoticPhysics.PulsePhase(pulsar, 1.25);                // 0..1
double beam = ExoticPhysics.BeamVisibilityAt(pulsar, point, 1.25);    // 0..1
double density = ExoticPhysics.AtmosphereDensityAt(jupiter, new Vector3D(jupiter.RadiusAu, 0.0, 0.0));
double heat = ExoticPhysics.EntryHeatingWPerM2(jupiter, new Vector3D(jupiter.RadiusAu, 0.0, 0.0), 4000.0);

// Полный срез и опасность
ExoticSample sample = ExoticPhysics.SampleAt(bh, point, timeSeconds: 0.0);
ExoticHazardLevel hazard = ExoticPhysics.HazardLevelAt(jupiter, new Vector3D(jupiter.RadiusAu, 0.0, 0.0));
ExoticHazardFlags flags = ExoticPhysics.HazardFlagsAt(bh, point);

// Экземпляр на орбите вокруг звезды и сохранение
var orbit = new OrbitData(0, 1.5, 0.2, 0.05, 0.1, 0.2, 0.3, periodSeconds: 1000.0, seed: 1UL);
var instance = new ExoticObjectInstance
{
    Id = 1,
    Seed = 1,
    DefinitionId = ExoticCatalog.PulsarCrabId,
    GalaxyIndex = 0,
    SystemIndex = 0,
    Orbit = orbit,
    TimeOffsetSeconds = 0.0,
};
Vector3D center = instance.PositionAt(50.0);                          // Кеплер V2
ExoticSample local = ExoticPhysics.SampleAt(instance, center + point, 50.0);

ExoticSaveState save = ExoticSaveState.FromInstances(new[] { instance });
string json = save.ToJson();
ExoticSaveState parsed = ExoticSaveState.FromJson(json);
IReadOnlyList<ExoticObjectInstance> restored = parsed.ToInstances();
```

`ExoticSample` — `sealed record` с value equality: содержит относительную позицию/дистанцию/высоту,
радиус поверхности, гравитацию (вектор/модуль/`g`), приливный тензор и прилив в `g`, поток/дозу,
фазу/видимость луча, вспышку, магнитное поле, локальную/пиковую температуру и цвет диска, плотность/
давление атмосферы, плотность/давление ветра, флаги `InsideHorizon/InsideAtmosphere`, `HazardFlags`
и `HazardLevel`. `SampleAt` детерминирован и не использует состояние/время процесса.

`ExoticSaveState` (JSON camelCase, `schemaVersion = 1`) хранит массив `instances` с полями
`id`, `seed`, `definitionId`, `galaxyIndex`, `systemIndex`, `positionX/Y/Z`, `timeOffsetSeconds` и
опциональным `orbit` (`bodyIndex`, `semiMajorAxisAu`, `eccentricity`, `inclination`,
`longitudeOfAscendingNode`, `argumentOfPeriapsis`, `meanAnomalyAtEpoch`, `periodSeconds`, `seed`).
`FromJson` отвергает неверную версию, пустой/битый JSON, отсутствующий список, null-записи,
id = 0, неизвестный `definitionId`, дубли id, отрицательные индексы, неконечные числа и
некорректные элементы орбиты (`a ≤ 0`, `e ∉ [0,1)`, `T ≤ 0`, `bodyIndex < −1`).

---

## 5. Тесты и проверка

Покрытие новых тестов:
- **Каталог:** валидность/уникальность 17 определений, наличие всех типов и классов O..M,
  `Get/TryGet/Find`, радиусы ЧД из массы, согласование газового гиганта и звёзд с `ScaleModelV2`,
  компактные вращатели, запрещённые API (скан `src/Core/Exotic/*.cs`).
- **Метрика:** `r_s` для 1/10 M☉ и 4.3e6 M☉, соотношения `r_ph = 1.5 r_s`, `r_isco = 3 r_s`,
  `r_sh = (3√3/2)r_s`, отклонение невалидных масс.
- **Гравитация/приливы:** обратный квадрат, линейность по массе, след тензора 0, `T_xx = 2μ/r³`,
  `T_yy = T_zz = −μ/r³`, `1/r³`, монотонность, `T·s = TidalAccelerationAt`, масштаб с длиной корабля.
- **Радиация:** точная формула `L/(4πr²)`, `1/r²` потока и дозы, изотропность, вспышка (пик, период,
  множитель потока, флаг `Flare`), ветер `1/r²` и `ρv²`.
- **Диск:** профиль Шакуры — Сюняева, ноль на ISCO, пик при `49/36·r_in`, монотонное падение,
  светимость `η·(Ṁ/κ)·c²`, относительная яркость, цвет по температуре (`BlackbodyColor`), локальный
  сэмпл в плоскости диска и вне её, сверхмассивная ЧД холоднее звёздной, «спящая» ЧД без диска.
- **Газовый гигант:** экспонента плотности, нулевание выше атмосферы, гидростатическое давление,
  `q ∝ v³`, `v` и `1/√R_n`, монотонность, уровни опасности (верх/поверхность/глубина/центр).
- **Опасности:** зоны ЧД (горизонт `Lethal` + `Horizon`, спагеттификация `Critical` + флаг,
  вдали `None`), уровни радиации G-звезды от `None` до `Lethal`, поверхность звезды/компактных
  `Lethal`, магнитное поле диполя и зона магнета́ра.
- **Пульсары:** фаза (период, отрицательное время, `[0,1)`), ось луча (наклон/вращение/единичная
  длина), видимость луча (пик на оси, ноль вне конуса, периодичность, независимость от расстояния),
  периодические импульсы каталога (2 прогона совпадают), модуляция потока/дозы лучом с сохранением
  `1/r²`, диполь `1/r³`, кварковая звезда.
- **Экземпляры/JSON:** фиксированная позиция и кеплерова орбита, `SampleAt` со сдвигом времени,
  round-trip (включая `ulong.MaxValue`), пустой список, отказ на null/дублях/неизвестном id,
  18 вариантов повреждённого JSON, `TryFromJson`, прямая `Validate`.
- **Детерминизм:** повторные вызовы `PulsePhase`, `BeamVisibility`, `SampleAt` дают идентичные
  значения/записи; нет внешнего RNG/времени/`Guid`/`GetHashCode`.

Проверки (Windows, .NET 8, Godot не запускался):

```text
dotnet build DarkSpace.sln -v q                                   # 0 предупреждений, 0 ошибок
dotnet test tests/UnitTests/UnitTests.csproj                      # 2126 пройдено, 0 падений
dotnet test tests/IntegrationTests/IntegrationTests.csproj        # 33 пройдено, 0 падений
dotnet test tests/UnitTests/UnitTests.csproj --filter "FullyQualifiedName~Exotic"
                                                                  # 63 тест-кейса Exotic, 0 падений
```

---

## 6. Что НЕ входит в Phase 0

- Нет интеграции в `StarSystemModel`, `SystemModel`/генерацию систем, `WorldSimulation`,
  `SimulationSnapshot`, `SnapshotDigest`, `CommandCodec`, сеть и `SaveGame`;
  golden-hash и формат снимка не меняются.
- Нет рендера/шейдеров/линзирования/лучей/диска в `src/Gameplay/**` и `assets/shaders/**`;
  `ExoticVisualHints` — только данные-подсказки для будущего слоя представления.
- Нет генерации размещения экзотических объектов по галактике/системам (каталог и экземпляр
  создаются явно; сид экземпляра зарезервирован).
- Нет ОТО-геодезической трассировки, Керра — Ньюмана, вращения ЧД, релятивистского Доплера/beaming,
  гравитационного красного смещения, аккреционных джетов, магнитосферной плазмы, теней/затмений
  в диске и N-body/прецессий.
- Нет учёта тепловой нагрузки/охлаждения корпуса и влияния дозы на экипаж в `WorldSimulation`:
  модуль отдаёт физические величины (`RadiationFluxWPerM2`, `DoseRateSvPerGameSecond`, `EntryHeatingWPerM2`,
  `HazardLevel`), а правила урона/защиты — задача следующих фаз.
- Нет отдельного «игрового» масштабирования периода вращения относительно физического (см. §2).

---

## 7. Как позже отрисовывать без ломки golden

Рекомендуемая последовательность фаз:

1. **Слой данных/представления (без ядра симуляции):** подключить `ExoticCatalog`/`ExoticPhysics` в
   отдельном контроллере/представлении (например, `ExoticObjectView`) в обход `WorldSimulation`:
   позиция из `ExoticObjectInstance.PositionAt(t)`, параметры для шейдеров из `ExoticVisualHints`
   и `ExoticSample` на тик/кадр. Это не меняет `SimulationSnapshot`/digest/golden.
2. **Аккреционный диск:** spatial-аннулус/квад в плоскости локального XY с наклоном
   `Visual.DiskTiltDegrees`; радиусы `DiskInnerRadiusAu`/`DiskOuterRadiusAu`, профиль яркости —
   `AccretionDiskIntensity(r)` (или предрасчёт `AccretionDiskTemperature(r)` в LUT/вершинные цвета),
   цвет — `BlackbodyColor(T(r))`, шум по `Seed`; `DiskColor` уже доступен для HUD/маркеров.
   Без полноэкранного реймарчинга на первом шаге (Compatibility/ANGLE).
3. **Лучи пульсаров/магнетаров:** два противоположных конуса/билборда вдоль `BeamAxis(t, opposite)` с
   полууглом `BeamHalfAngleRadians`, прозрачностью по `BeamVisibility`; фазу брать из `PulsePhase(t)`
   (в shader передавать уже вычисленную `SimTime`-фазу, а не `TIME`, чтобы детерминизм сохранялся).
   Яркость/цвет — `Visual.BeamColor`, `BeamLuminosityFactor`.
4. **Газовые гиганты:** атмосферные оболочки/полосы по `RadiusAu`, `AtmosphereTopRadiusAu`, `TemperatureKelvin`
   и цветам `Visual`; для входа — визуальный нагрев по `EntryHeatingWPerM2`/`Density` (эффект на
   представлении, урон — позже в ядре).
5. **Чёрные дыры/линзирование:** на первом этапе — тёмный силуэт радиуса `ShadowRadiusAu` с
   ореолом `Visual.GlowScale` и диском; затем hero-шейдер (по образцу
   `docs/cosmos-study-physics.md`/`docs/cosmos-study-rendering.md`): псевдоньютоновское отклонение
   луча с `Visual.LensingStrength`, аналитический захват по `ShadowRadiusAu`/`PhotonSphereRadiusAu`,
   `DiskTiltDegrees`, без изменения существующего `black_hole.gdshader` на первом шаге.
6. **Интеграция в бесшовный мир (следующие фазы):** когда экзотические объекты появятся в системе,
   добавить их в `StarSystemModel` как отдельный слой/список (не меняя орбиты и позиции планет),
   при необходимости — поля в `SimulationSnapshot` с осознанным повышением версии digest
   (`darkspace-snapshot-vN`) и ручным ревью golden; геймплейные последствия (доза, приливы, нагрев,
   запрет входа в атмосферу/горизонт) — через команды/события ядра, а не из UI.

Такой план сохраняет инвариант «ядро — чистое и детерминированное, представление — тонкое»:
физика уже доступна без движка и без изменения существующих файлов, а визуал можно наращивать
постепенно, не пересчитывая golden до момента явной интеграции в снимок.
