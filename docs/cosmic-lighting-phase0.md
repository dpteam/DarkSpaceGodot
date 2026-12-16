# Dark Space — космическое освещение: Phase 0 (ядро)

**Дата:** 2026-12-16
**Статус:** Phase 0 реализована как автономный детерминированный модуль `src/Core/Lighting/**`
(namespace `DarkSpace.Core.Lighting`). В рендер/шейдеры, `SystemFlightView`, `SeamlessSystemView`,
`SimulationSnapshot`, `SnapshotDigest`, golden, UI, сеть и сейв **не интегрирована**; существующие
файлы не изменялись (только чтение `DarkSpace.Core.Atmosphere`, `DarkSpace.Core.Exotic`,
`DarkSpace.Core.Data`).
**Основание:** `ROADMAP.md` → «Космос — действительно настоящий» → «Космическое освещение»,
«Бесшовный мир»; `AGENT.md` §4.1 (physics-first); `docs/physics-v2-implementation.md`,
`docs/cosmos-study-physics.md`, `docs/cosmos-study-rendering.md`, `docs/planet-visuals-improvement.md`.
**Область изменений:** только новые файлы `src/Core/Lighting/*.cs`,
`tests/UnitTests/CosmicLightingTests.cs`, `tests/UnitTests/CosmicLightingJsonTests.cs`,
`docs/cosmic-lighting-phase0.md`.

---

## 1. Что реализовано

- **`StarLightProfile`** — профиль звезды как источника света:
  - спектральный класс `SpectralClass` (O..M, нейтронная звезда, чёрная дыра, двойная) и класс
    светимости `StellarLuminosityClass` (главная последовательность, субгигант, гигант, яркий гигант,
    сверхгигант, белый карлик);
  - температура поверхности (= цветовая), радиус в R☉, множитель светимости; светимость выводится
    по Стефану — Больцману `L = L_scale·R²·(T/T☉)⁴` (для чёрной дыры `T = 0` → `L = 0`);
  - цвет `LightingRgb` по температуре (та же аппроксимация чёрного тела, что в
    `ExoticPhysics.BlackbodyColor`, с линеаризацией sRGB);
  - спектральные веса `SpectralPowerFractions` (доли мощности УФ/видимого/ИК из интеграла Планка) и
    световая отдача `LuminousEfficacyLmPerW`;
  - энергия/поток на расстоянии (обратный квадрат), освещённость в люксах, относительная интенсивность;
  - угловой радиус/диаметр/телесный угол диска, лимб-затемнение `I(μ) = 1 − u·(1 − μ)`;
  - `StarLightProfile.Combine(...)` — эффективный профиль бинарной/тройной пары (сумма светимостей и
    температур по Стефану — Больцману);
  - фабрики: `Sun`, `FromSpectralClass`, `WhiteDwarf`, `Giant`, `Supergiant`.
- **`StellarActivityProfile`** — детерминированное мерцание и вспышки (периодические синус + импульс
  в окне скважности), `ModulationFactor(time)`; связь с `DarkSpace.Core.Exotic` только чтение данных:
  `FromExoticKind(ExoticObjectKind.ActiveStar/Pulsar/Magnetar/QuarkStar)`.
- **`CosmicLightingModel`** — сцена из нескольких источников:
  - звёзды (`StarLightSource`) — сколько угодно, бинарные/тройные;
  - отражающие тела (`ReflectedLightSource`) — планеты, луны, кольца (аннулус), альбедо и фазы;
  - локальные источники (`LocalLightSource`) — станции, корабли, двигатели, эмиссия;
  - окклюдеры (`LightOccluder`) и сами отражающие тела как окклюдеры — затмения и горизонт;
  - `Sample(positionAu, normal, timeSeconds)` → `LightingSample`.
- **`AtmosphericLighting`** — атмосферная передача по `AtmosphereProfile` (только чтение): оптическая
  толща, закон Бугера — Ламберта — Бэра, Рэлеевское ослабление по каналам, атмосферная масса
  (Кастен — Янг), сумерки, терминатор, цвет неба, упрощённая рефракция (Беннет), фаза суток.
- **`LightingContext`**, **`LightingSample`/`LightContribution`**, **`LightingSettings`**,
  **`LightingSaveState`** — сцена, результат выборки, настройки и JSON round-trip (camelCase,
  версия схемы, строгая валидация, `Clamped()`).
- **`LightingRgb`**, **`SpectralPowerFractions`**, **`LightingMath`** — линейный цвет, спектральные
  доли, внутренние помощники.

## 2. Файлы

| Файл | Назначение |
|---|---|
| `src/Core/Lighting/LightingEnums.cs` | `StellarLuminosityClass`, `DayPhase`, `LocalLightKind`, `LightContributionKind` |
| `src/Core/Lighting/LightingMath.cs` | внутренние детерминированные помощники (smoothstep, clamp, нормализация) |
| `src/Core/Lighting/LightingRgb.cs` | линейный RGB, операции, sRGB-байты, цвет чёрного тела |
| `src/Core/Lighting/SpectralPowerFractions.cs` | доли мощности УФ/видимого/ИК (интеграл Планка) |
| `src/Core/Lighting/StellarActivityProfile.cs` | мерцание/вспышки, связь с `ExoticObjectKind` |
| `src/Core/Lighting/StarLightProfile.cs` | профиль звезды: цвет, спектр, поток, диск, лимб, фабрики |
| `src/Core/Lighting/StarLightSource.cs` | звезда в сцене (профиль + позиция) |
| `src/Core/Lighting/ReflectedLightSource.cs` | отражающее тело/кольцо (радиус, альбедо, аннулус) |
| `src/Core/Lighting/LocalLightSource.cs` | локальный источник (кд, цвет, радиус действия) |
| `src/Core/Lighting/LightOccluder.cs` | сферический окклюдер для затмений |
| `src/Core/Lighting/LightingSettings.cs` | настройки расчёта/переключатели/лимиты |
| `src/Core/Lighting/LightingContext.cs` | сцена освещения (списки источников, атмосфера, ambient) |
| `src/Core/Lighting/LightingSample.cs` | результат выборки и вклад `LightContribution` |
| `src/Core/Lighting/AtmosphericLighting.cs` | атмосферная передача, сумерки, рефракция, небо |
| `src/Core/Lighting/CosmicLightingModel.cs` | расчёт выборки, затмения, отражённый свет, экспозиция |
| `src/Core/Lighting/LightingSaveState.cs` | JSON состояния (версия, валидация, клампы, конвертеры) |
| `tests/UnitTests/CosmicLightingTests.cs` | 25 тестов физики/границ/детерминизма |
| `tests/UnitTests/CosmicLightingJsonTests.cs` | 9 тестов JSON/валидации/клампов/культуры |

## 3. Единицы и константы

- Длина в сцене — **AU** (как в `StarSystemModel`/`ScaleModelV2`: `AuMeters = 149 597 870 700 м`).
- Время — **игровые секунды** (как в `StarSystemModel`; светимость и поток — физические СИ, без κ-сжатия:
  освещённость не зависит от сжатия времени).
- Масса/энергия: `L☉ = 3.828·10²⁶ Вт`, `R☉ = 695 700 км`, `T☉ = 5772 К`.
- `SolarConstantWPerM2 = L☉/(4π·AU²) ≈ 1361.17 Вт/м²`.
- `LuminousEfficacySunLmPerW = 94 лм/Вт` → `SolarIlluminanceLux ≈ 127 950 лк` (опорная
  освещённость; относительная интенсивность 1.0 = солнечный полдень на 1 AU).
- Экспозиция: `EV100 = log₂(Ev / 2.5)`, ограничена [−15, 30]; солнечный полдень ≈ 15.64 EV.
- `CosmicLightingModel.MinimumLightLux = 10⁻⁶ лк` — порог «практически темно» (`HasLight`, шумовые вклады).
- По умолчанию `AmbientBaseColor = (0.081, 0.090, 0.126)` — линейный эквивалент текущего ambient проекта
  `Color(0.18, 0.20, 0.28)·0.45` (см. `docs/cosmos-study-rendering.md` §1.5).

## 4. Формулы

### 4.1. Звезда

- Светимость: `L = L_scale · R² · (T/T☉)⁴` (в L☉); `L_W = L · 3.828·10²⁶`.
- Поток на расстоянии `d` (м): `E = L_W / (4π·d²)` (обратный квадрат; `d < 1 м` зажимается к 1 м;
  `d ≤ 0`/NaN/∞ или `L = 0` → 0).
- Поток на расстоянии `r` (AU): `E(r) = E(r·AU)`.
- Световая отдача: `K(T) = 94 · clamp(VIS(T) / VIS(5772), 0.1, 4)` лм/Вт, где `VIS(T)` — доля мощности
  в 400–700 нм из интеграла Планка `B_λ(T)` (Симпсон в `ln λ`; УФ < 400 нм, ИК > 700 нм).
- Освещённость: `Ev = E · K(T)`; относительная интенсивность: `Ev / 127 950`.
- Цвет: приближение чёрного тела (логарифмические/степенные кривые sRGB → линеаризация), максимум
  компоненты = 1; `T ≤ 0` → чёрный.
- Диск: `θ = asin(R/d)` (рад), диаметр `2θ·180/π`; телесный угол
  `Ω = 2π·x/(1 + √(1−x))`, `x = (R/d)²`; внутри звезды `θ = π/2`, `Ω = 2π`.
- Лимб-затемнение: `I(μ) = 1 − u·(1 − μ)`, `μ = cos` угла от центра диска (0 — край, 1 — центр).
- Активность: `M(t) = max(0.05, 1 + a_f·sin(2π·frac(t/P_f + φ_f)) + a_fl·pulse)`, где
  `pulse = sin(π·frac(t/P_fl + φ_fl)/duty)` при `frac < duty`, иначе 0.

### 4.2. Сцена (`CosmicLightingModel.Sample`)

1. **Звёзды.** Для каждой: `d`, направление, `E`, `Ev = E·K(T)·M(t)`, видимость `V` (затмения), вклад
   `Ev·V`; цвет нормируется по максимуму; суммарная прямая облучённость `E·V·M`.
   Главное светило (для геометрии/атмосферы) — звезда с максимальной неослабленной `Ev`; её видимость
   даёт `ShadowStrength01`.
2. **Затмения/окклюзия.** Окклюдер (и сферическое отражающее тело) на луче к звезде: угловые радиусы
   `θ★ = asin(R★/d★)`, `θ_o = asin(R_o/d_o)` (или π/2 внутри), угловое расстояние центров `φ`.
   Покрытие — доля площади диска звезды, перекрытая диском окклюдера (`DiscOverlapFraction`, пересечение
   двух кругов); `V *= 1 − coverage·(1 − transparency)`. Суммируется по всем окклюдерам и телам.
   Для наблюдателя на поверхности планеты её собственное тело автоматически даёт горизонт и ночь
   (звезда ниже горизонта перекрывается её диском; на терминаторе диск светила покрывается частично).
3. **Отражённый свет.** Для тела/кольца: `Ev_тела` — суммарная освещённость от всех звёзд (без
   затмений); `Ev_отр = Ev_тела · A · Φ(α) · ΔR² · fade_surface / d²`, где
   `Φ(α) = (sin α + (π − α)·cos α)/π` (сфера Ламберта, 1 — полная фаза), `α` — угол
   «звезда — тело — наблюдатель», `ΔR² = R²` для сферы или `(R_out² − R_in²)·opacity` для кольца;
   `fade_surface = smoothstep((d/R − 1)/0.05)` плавно гасит вклад у поверхности (на грунте тела его
   отражённый свет не учитывается; `d ≤ R` — пропуск). Вклады ниже `MinimumLightLux` отбрасываются.
4. **Локальные источники.** `Ev = I / d²` (кд → лк), при `RangeAu > 0` дополнительно
   `fade = (1 − (d/r)²)²`; не ослабляются атмосферой.
5. **Атмосфера** (`AtmosphericLighting.Compute`), только для звёзд/отражённого света:
   - вертикальная толща `τ₀ = 0.10·(P/101.325)·(1 + 0.5·turb + 0.3·tox)` (Земля ≈ 0.12);
   - высота: `τ(h) = τ₀·exp(−h/H)`, H — `ScaleHeightKm`;
   - атмосферная масса `m(e)` — Кастен — Янг (1 в зените, ≈ 38 на горизонте, 40 ниже горизонта);
   - каналы Рэлея `(R, G, B) = τ(h)·m·(0.24, 0.62, 1.0)`, пропускание `T = exp(−τ_канал)`;
   - сумерки `twilight(e) = smoothstep(−18°, −1°, e)·(1 − smoothstep(−1°, 6°, e))`;
   - фаза суток: `e ≥ 0°` День, `−6°..0°` гражданские, `−12°..−6°` навигационные,
     `−18°..−12°` астрономические, ниже `−18°` ночь;
   - фактор дня `DayFactor01 = smoothstep(−w/2, +w/2, e)`, `w = TwilightWidthDegrees` (по умолчанию 6°);
   - рефракция (Беннет): `R = 1.02/tan(e + 10.3/(e + 5.11))` угл. мин, зажата в 0..0.6° (0 при `e < −1°`
     и `e ≥ 90°`); для `e ≥ 90°` → 0;
   - небо: оттенок `lerp(Дневной, Закатный, smoothstep(1.5, 12, m))`, яркость
     `smoothstep01(sunAbove·(0.35 + 0.65·(1 − потеря))) + 0.30·twilight`, `sunAbove = smoothstep(−6°, 4°, e)`;
   - экстинкция `ext = luminанс(T)` умножает звёздные и отражённые вклады и `IrradianceWPerM2`;
     локальные источники не трогает.
6. **Ambient:** `AmbientBaseColor·NightAmbientScale + SkyColor·0.20·skyDrive`, где
   `skyDrive = SkyBrightness01 · clamp(Ev_главной_звезды/127950, 0, 1) · (0.35 + 0.65·DayFactor01)`.
7. **Тени:** `ShadowStrength01 = V_главной_звезды · DayFactor01`; `ShadowDirection = −направление_на_светило`.
8. **Экспозиция:** `EV = clamp(log₂(max(Ev_total, 10⁻⁴)/2.5), −15, 30)`,
   `ExposureCompensationEv = clamp(SunNoonEV − EV + ExposureBiasEv, −20, 30)` (положительная — ярче).
9. **Вклады** сортируются по убыванию интенсивности (устойчиво, детерминированно) и обрезаются до
   `MaxContributions` (по умолчанию 16, максимум 64). `HasLight = Ev_total > 10⁻⁶ лк`.
10. **Авто-нормаль**: если нормаль нулевая/нефинитная — радиально от ближайшего отражающего тела,
    иначе от начала координат, иначе `(0, 1, 0)`.

### 4.3. JSON (`LightingSaveState`)

- `System.Text.Json`, camelCase, `NumberHandling.Strict`, без комментариев/висячих запятых; версия схемы
  `CurrentSchemaVersion = 1`; обязательные поля помечены `[JsonRequired]` (включая `StarLightSource.Profile`,
  списки, `AmbientBaseColor`, `Settings`, `SurfaceAltitudeKm`).
- Производные свойства (`Color`, `LuminositySolar`, `IsEmitting`, `Length` и т. п.) не пишутся: для
  `Vector3D` и `LightingRgb` — компактные строгие конвертеры (`{x,y,z}`, `{r,g,b}`).
- Профиль атмосферы хранится вложенной строкой `atmosphereProfileJson` в формате
  `AtmosphereJson` (только чтение/запись, без изменения профиля); `null` — вакуум.
- `FromJson` / `ToJson` вызывают строгую `Validate()`: версия, наличие полей, конечность чисел, диапазоны
  (температура 0..10⁹ К, радиус 0..10⁵ R☉, альбедо 0..1, прозрачность 0..1, радиусы > 0, сила света
  ≥ 0 и т. д.), известность перечислений, лимиты списков (звёзд ≤ 16, тел/источников/окклюдеров ≤ 256),
  длина имён ≤ 64, корректность вложенной атмосферы. Нарушения → `InvalidDataException` (битые данные
  не «лечатся» молча).
- `Clamped()` мягко нормализует: убирает `null`/невалидные элементы, клампит числа, чинит перечисления,
  обрезает списки, сбрасывает битую атмосферу в `null`.
- `FromContext(context)` нормализует контекст и возвращает заведомо сериализуемое состояние.
- Культура-инвариантно (проверено тестом под `de-DE`), без дат/ГПСЧ/`Guid`/`GetHashCode`.

## 5. Публичный API (кратко)

```csharp
// Звезда
StarLightProfile sun = StarLightProfile.Sun;
StarLightProfile o = StarLightProfile.FromSpectralClass(SpectralClass.O);
StarLightProfile wd = StarLightProfile.WhiteDwarf(12000.0);
double e = sun.IrradianceAtAu(1.0);      // Вт/м²
double lux = sun.IlluminanceAtAu(1.0);   // лк
double deg = sun.AngularDiameterDegrees(StarLightProfile.AuMeters);
LightingRgb rgb = sun.Color;             // линейный цвет
double limb = sun.LimbDarkeningIntensity01(0.5);
StellarActivityProfile act = StellarActivityProfile.FromExoticKind(ExoticObjectKind.ActiveStar);
double m = act.ModulationFactor(timeSeconds);

// Сцена
var context = new LightingContext
{
    Stars = new[] { new StarLightSource { Name = "Sun", Profile = sun, PositionAu = Vector3D.Zero } },
    Reflectors = new[] { new ReflectedLightSource { Name = "Earth", PositionAu = new Vector3D(1, 0, 0),
                                                     RadiusAu = 4.2587505e-5, Albedo = 0.3 } },
    LocalLights = new[] { new LocalLightSource { Name = "Station", PositionAu = p, LuminousIntensityCandela = 2e5 } },
    Occluders = new[] { new LightOccluder { Name = "Moon", PositionAu = m, RadiusAu = 0.002 } },
    Atmosphere = AtmosphereProfile.DefaultFor(PlanetType.Oceanic),
    SurfaceAltitudeKm = 0.0,
};
var model = new CosmicLightingModel(context);           // кэширует световую отдачу звёзд
LightingSample s = model.Sample(positionAu, normal, timeSeconds);
// или разово: CosmicLightingModel.Sample(context, positionAu, normal, timeSeconds)

// Результат
s.Direction; s.Color; s.Intensity; s.IlluminanceLux; s.IrradianceWPerM2;
s.AmbientColor; s.AmbientIntensity; s.SunElevationDegrees; s.DayFactor01; s.Phase;
s.ShadowStrength01; s.ShadowDirection; s.AtmosphericTransmission; s.OpticalDepth; s.AirMass;
s.RefractionDegrees; s.SkyColor; s.SkyBrightness01; s.Twilight01;
s.RecommendedExposureEv; s.ExposureCompensationEv; s.DominantColorTemperatureK;
s.Contributions; // LightContribution { Kind, Name, Direction, Color, Intensity, IlluminanceLux, Visibility01 }

// Атмосфера напрямую
AtmosphericTransfer t = AtmosphericLighting.Compute(profile, altitudeKm, elevationDegrees);
double airMass = AtmosphericLighting.AirMass(30.0);
double refraction = AtmosphericLighting.RefractionDegrees(0.0);
DayPhase phase = AtmosphericLighting.PhaseForElevation(-8.0);

// JSON
string json = LightingSaveState.FromContext(context).ToJson();
LightingContext restored = LightingSaveState.FromJson(json).ToContext();
LightingSaveState safe = dirtyState.Clamped();
```

## 6. Тесты

`tests/UnitTests/CosmicLightingTests.cs`:
- обратный квадрат (профиль и сцена), солнечная постоянная/освещённость/EV, дисперсия и защита от
  нулевых/отрицательных/нефинитных расстояний;
- цвет звёзд по классам и температуре (O/B голубые, M/K красные, G почти белая, монотонность R/B,
  белый карлик, чёрная дыра), доли УФ/видимого/ИК, светимость по Стефану — Больцману, гиганты/
  сверхгиганты, `Combine`;
- угловой размер/телесный угол/лимб-затемнение, мерцание/вспышки (периодичность, границы, связь с
  `ExoticObjectKind`);
- несколько источников/бинарные пары, доминирующий источник, сортировка вкладов;
- затмения: `DiscOverlapFraction`, полное/частичное/полупрозрачное покрытие, отключение затмений,
  собственный горизонт планеты (день/ночь/терминатор);
- атмосфера: Бугер — Ламберт — Бэр, Рэлей (синий гаснет быстрее красного), высота, плотность,
  безвоздушные миры, атмосферная масса, сумерки, рефракция, границы фаз суток, фактор дня, цвет неба,
  ослабление и потепление света, небесный ambient;
- отражённый свет: фазовая функция Ламберта (полная/90°/новолуние), альбедо, отсутствие самопросвета
  на грунте, кольца и газовые гиганты (`R²`), экранирование поверхности;
- локальные источники: обратный квадрат, затухание по радиусу действия, тёплый оттенок двигателя,
  ночная фаза;
- экспозиция EV, поправка, `ExposureBiasEv`; границы NaN/null/ноль/`Clamped`, авто-нормаль, лимиты
  настроек; детерминизм выборок; запрещённые API (без `DateTime`, `Random`, `Guid`, `Godot` и пр.).

`tests/UnitTests/CosmicLightingJsonTests.cs`:
- round-trip сцены (2 звезды, активность, планета, кольцо, 2 локальных источника, окклюдер, атмосфера,
  настройки) с совпадением выборок до/после; компактность JSON (нет производных полей); детерминизм;
- культура-инвариантность (`de-DE`); несовпадение версии, битый/обрезанный JSON, отсутствующие
  обязательные поля, `null`-элементы/списки; недопустимые значения (температура, радиусы, альбедо,
  перечисления, цвет, атмосфера, настройки и т. д.);
- `Clamped()` для битого состояния и лимиты списков; опциональная/строгая атмосфера для разных типов
  планет; отказ `ToJson` для невалидного состояния.

## 7. Что НЕ входит в Phase 0

- **Рендер и шейдеры**: `DirectionalLight3D`/`OmniLight3D`, тени GPU, тонмаппинг, тон-кривые, LUT —
  слой представления получает только числа (`Direction`, `Color`, `Intensity`, `AmbientColor`, EV и т. д.).
- **Интеграция в `SystemFlightView`, `SeamlessSystemView`, `ProceduralPlanetView`, HUD, фоторежим**:
  существующие шейдеры (`planet_atmosphere`, `star_surface`, `gas_giant_storm`, …) не изменялись.
- **`SimulationSnapshot`/`SnapshotDigest`/golden/сейв/сеть**: модуль автономен, версия JSON своя.
- **Орбитальная механика и вращение планет** (осевой наклон, суточное вращение, сезоны): позиции и
  нормали передаёт вызывающий слой; бинарные орбиты и взаимные затмения звёзд считаются только как
  геометрия в заданный момент.
- **Многократное рассеяние/ambient occlusion/отражения от грунта**: отражённый свет — однократный
  ламбертовский диск; свечение поверхности/атмосфер (эмиссия) и облака не моделируются.
- **Кольца как геометрия затмений**: кольцо отражает (через площадь аннулуса), но не заслоняет свет
  звезды (окклюдером служит только сфера планеты).
- **Рефракция как изгиб лучей**: только скалярная поправка высоты светила для горизонта.
- **Доплер/релятивистские эффекты, линзирование, чёрные дыры как источники** (аккреционный диск —
  предмет `src/Core/Exotic/**`, здесь чёрная дыра даёт `L = 0`).

## 8. Как подключать дальше (следующие фазы)

1. **Орбита/космос (`SystemFlightView`, `SeamlessSystemView`).** По `StarSystemModel` собрать
   `LightingContext`: звезда(ы) из `SpectralClass` (для `SpectralClass.Binary` — две компоненты
   `StarLightSource`), планеты/луны/кольца — `ReflectedLightSource` (радиусы из `ScaleModelV2`,
   альбедо по типу планеты, кольца — из процедурных параметров), станция/корабли/двигатели —
   `LocalLightSource` (канделы). Раз в кадр (или при смене позиции) вызывать
   `LightingSample s = model.Sample(shipPositionAu, shipForwardOrUp, worldTimeSeconds)`; передавать в
   unshaded-шейдеры `sun_direction = s.Direction`, `light_color = s.Color`, `lux/relative`,
   `ambient = s.AmbientColor`, силу тени `s.ShadowStrength01`. Затмения — `Occluders` из планет/лун
   (или автоматически из `Reflectors`). Существующий `OmniLight3D` у звезды со временем заменить
   на вычисляемые `Intensity/Color` (с оглядкой на `PlatformProfile.LowSpec`: на слабых устройствах
   достаточно одного главного источника + ambient без отражённого света и затмений).
2. **Планеты/поверхность.** Для точки на планете: `positionAu = body.PositionAu + up·(R + h)`,
   `normal = up`; `Atmosphere = AtmosphereProfile.FromPlanet(planet)`; `SurfaceAltitudeKm = h·AuKm`;
   `Reflectors` содержит саму планету (она же даёт горизонт/ночь) и её луны/кольца. Использовать
   `s.Phase`, `s.DayFactor01`, `s.SunElevationDegrees`, `s.Twilight01`, `s.SkyColor`, `s.AmbientColor`,
   `s.AtmosphericTransmission` для неба/терминатора/сумерек, `s.RecommendedExposureEv` — для
   eye adaptation/фоторежима; `s.RefractionDegrees` — для «сплюснутого» диска светила на горизонте.
   Ночное свечение (лава, огни баз) — локальные источники `LocalLightKind.Emissive`.
3. **Интерьеры/станции.** Внутри корабля/станции ambient задаётся `AmbientBaseColor` и локальными
   источниками интерьера; окна/иллюминаторы могут использовать `LightingSample` снаружи (направление
   и цвет главного светила) для засветки/бликов. Для кают с окнами на планету — отражённый свет
   `Reflected` как отдельный источник.
4. **Атмосферный шейдер.** `AtmosphericTransmission` (RGB), `AirMass`, `SkyColor`, `SkyBrightness01`,
   `Twilight01` — готовые юниформы для `planet_atmosphere.gdshader`/`atmosphere_daynight` вместо
   ручных констант.
5. **Сохранение.** Когда сцена станет частью мира — `LightingSaveState` подключается как отдельная
   секция сейва (своя версия схемы), без изменения существующих `SaveGame`/`SimulationSnapshot` до
   отдельного решения по миграции.
6. **Экзотические объекты.** Пульсары/активные звёзды/магнетары — через
   `StellarActivityProfile.FromExoticKind(...)`; параметры вспышек/светимости можно брать из
   `ExoticParameters` (чтение), не меняя `src/Core/Exotic/**`.

## 9. Риски и ограничения

- **Производительность.** `StarLightProfile.LuminousEfficacyLmPerW` и `SpectralPower` считают интеграл
  Планка (≈ 1600 вычислений `exp`); модель кэширует отдачу звёзд в конструкторе, но создавать
  `CosmicLightingModel` каждый кадр нельзя — держите один экземпляр на сцену (смена сцены — новый
  экземпляр). `Sample` не аллоцирует ничего, кроме списка вкладов.
- **Упрощения физики.** Отражённый свет — ламбертовский диск/аннулус (без Ломмеля — Зелигера и
  многократного рассеяния); атмосфера — плоско-параллельная экспонента с рэлеевскими коэффициентами
  без LUT; спектральные доли — для чёрного тела (реальные звёзды с линиями/полосами не учитываются).
  Световая отдача горячих O/B-звёзд ограничена снизу (0.1 от солнечной доли видимого), поэтому их
  видимая освещённость в люксах — оценочная (по энергии они всё равно доминируют).
- **Порог `MinimumLightLux = 10⁻⁶ лк`.** Отражённый свет/локальные источники ниже порога исчезают из
  `Contributions` и `HasLight`; для научных сценариев (ночное небо) порог можно пересмотреть.
- **Собственное тело и поверхность.** Отражённый свет тела плавно гасится в первых 5 % радиуса над
  поверхностью и отсутствует на грунте — на низкой орбите вклад тела — это оценка «сверху» (диск
  Ламберта), а на поверхности вместо него работает `AmbientColor`.
- **Затмения без колец и атмосферного преломления лучей.** Кольцо не заслоняет звезду; рефракция не
  влияет на видимость светила у горизонта (только справочная поправка).
- **`SpectralClass.Binary` в проекте — один класс без параметров пары.** `FromSpectralClass(Binary)`
  даёт усреднённый профиль (5500 К, 1.2 R☉) только для одиночных оценок; в сцене бинарную систему
  нужно задавать двумя `StarLightSource`.
- **JSON-строгость.** Любое расширение схемы требует поднять `CurrentSchemaVersion`; старые состояния
  будут отвергнуты (миграций в Phase 0 нет). Вложенная строка атмосферы зависит от формата
  `AtmosphereJson` (его версия `CurrentSchemaVersion = 1`).
- **Связь с модулями только чтением.** Модуль ссылается на `DarkSpace.Core.Atmosphere`
  (`AtmosphereProfile`, `AtmosphereJson`), `DarkSpace.Core.Exotic` (`ExoticObjectKind`) и
  `DarkSpace.Core.Data` (`Vector3D`, `SpectralClass`); их изменения могут потребовать обновления
  `src/Core/Lighting/**`, но сам модуль ничего в них не меняет.
