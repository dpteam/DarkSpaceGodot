# Dark Space — космическое освещение в рендере, Phase 1

**Дата:** 2026-12-16
**Статус:** Phase 1 — presentation-only интеграция Phase 0 (`src/Core/Lighting/**`) в полёт,
планетные шейдеры, `space_sky` и 3D-поверхность посадки. `SimulationSnapshot`, digest v9, golden
`7dcd9848…`, физика, команды, сеть и сохранения не изменялись.
**Основание:** `ROADMAP.md` → «Космическое освещение», «Освещение поверхности по типу планеты»;
`docs/cosmic-lighting-phase0.md` (§8, следующие фазы); `AGENT.md` §4.1 (physics-first).
**Новые файлы:** `src/Core/Lighting/RenderLightPlan.cs`, `src/Gameplay/Ship/SystemFlightView.Lighting.cs`,
`tests/UnitTests/RenderLightPlanTests.cs`, этот документ.
**Изменены минимально:** `src/Gameplay/Ship/SystemFlightView.cs` (точки подключения),
`src/Gameplay/Landing/SurfaceWorldView.cs` (только солнце/небо/ambient), планетные шейдеры
(`earthlike_ocean`, `earthlike_planet`, `gas_giant_storm`, `boiling_planet`, `barren_planet`,
`planet_atmosphere`). `orbital_storm_clouds.gdshader` **не менялся** — в него только передаются
уже существующие юниформы `sun_direction/light_color/ambient/night_bounce/sunset_color`.

---

## 1. Что подключено

| Источник / модель | Где в рендере | Эффект |
|---|---|---|
| `StarLightProfile` (температура, цвет чёрного тела, `RelativeIntensityAtAu`, `AngularDiameterDegrees`) | `RenderLightPlan.MapStars` → `_starNode` (`star_color/hot_color/energy`), `star_corona` (`corona_color`), `_starOrbitLight`, `_sunLight`, `light_color`/`light_energy` планет | Цвет и относительная яркость светила: O/B голубые и яркие, G почти белая, K оранжевая, M красная и тусклая; чёрная дыра не светит |
| Обратные квадраты + `CosmicScale` (AU ↔ км, `ScaleModelV2`) | `StarLightProfile.RelativeIntensityAtAu` в `MapStars`/`ForPlanet`; `OmniLight3D.OmniAttenuation = 1.0` у звезды | Освещённость падает как `1/d²`; относительная энергия рендера — сжатая кривая `StarEnergyFor` (кубический корень) |
| Бинарные/тройные системы | `RenderLightPlan.MapStars` (до 4 источников), `sun2_direction/sun2_strength/sun2_color`, второй `DirectionalLight3D` `SecondSunLight` | Второе солнце другого цвета/направления; тройная система сворачивает лишние источники в `AdditionalFillEnergy`/ambient |
| Терминатор, день/ночь, фазы | `RenderPlanetLighting` → `sun_direction`, `ambient`, `sunset_color`, `terminator_softness`, `night_bounce`; `AtmosphericLighting` для фазы/сумерек | Мягкий терминатор на планетах, тёмная ночная сторона, тёплый закат у терминатора, ночная подсветка отражённым светом |
| Затмения/окклюзия | `RenderLightPlan.StarVisibility` (пересечение угловых дисков через `CosmicLightingModel.DiscOverlapFraction`) для планет и наблюдателя | Планета/луна может частично или полностью закрыть звезду; бюджет `EclipsesEnabled` управляет проходом |
| Отражённый свет планет/лун/колец | `CosmicLightingModel.Sample` → `RenderLightPlan.ReflectedIntensity/Color`, `NightBounce`; `night_bounce` планет/облаков | Ночная сторона и облака не чёрные; вклад виден в `RenderLightPlan.Describe()` |
| Локальные источники (станция) | `LocalLightSource` в сцене; `_stationLocalLight` (`OmniLight3D`, тёплый, 6 км, `OmniAttenuation = 1.0`) | Прожекторы дока/окна подсвечивают корпус станции и корабль в полосе P; на LowSpec остаётся один локальный источник |
| `space_sky` / туманность | `nebula_color`, `nebula_secondary_color`, `nebula_warmth`, `star_brightness` | Оттенок неба и яркость звёзд меняются от класса звезды (тёплый/холодный баланс), не ломая процедурный рисунок |
| Атмосфера/сумерки/закат | `planet_atmosphere`: `light_tint`, `light_energy`, `sunset_color`; планетные `sunset_color`/`atmosphere_dusk_color` | Цвет каймы и заката зависит от звезды и атмосферного пропускания; синий на закате гаснет раньше красного |
| Поверхность (`SurfaceWorldView`) | `ApplyCosmicLighting(RenderPlanetLighting)` → `SurfaceSun.LightColor/Energy`, ambient, `surface_sky` (`sun_color`, `sky_horizon`, `sky_top`) | День/ночь, цвет звезды и сумерки согласованы с орбитой; направление дня, лава, грозы и поселения не переписываются |

## 2. Чистый API

`src/Core/Lighting/RenderLightPlan.cs` (без зависимостей от движка; детерминирован, без ГПСЧ/дат/культуры):

- `LightingRenderBudget` — бюджет рендера: `Tier`, `MaxStarSources`, `MaxLocalLights`,
  `ReflectedLightEnabled`, `EclipsesEnabled`, `SimplifiedTerminator`, `UniformUpdatePeriod`,
  `NightBounceScale01`, `TerminatorSoftness`. Фабрики: `From(lowSpec, powerSaving, atmosphereQuality,
  textureDetail, shadows)`, `From(FlightQualitySettings)`, `From(FlightQualitySettings, OrbitalStormQuality)`,
  пресеты `LowSpec`/`Default`/`Ultra`, `Describe()`.
- `RenderStarLight` — звезда для рендера: `Direction`, `Color`, `ColorTemperatureK`, `RelativeIntensity`,
  `IlluminanceLux`, `Energy`, `Visibility01`, `DistanceAu`, `AngularDiameterDegrees`, `Activity01`, `IsPrimary`.
- `RenderPlanetLighting` — план планеты: `Primary`/`Secondary`, `AdditionalFill*`, `Ambient*`,
  `NightBounce*`, `SunsetColor/Strength`, `Twilight01`, `DayFactor01`, `Phase`, `SunElevationDegrees`,
  `EclipseVisibility01`, `TerminatorSoftness`, `Describe()`.
- `RenderLightPlan` — план точки в космосе: `Stars`, `Primary`/`Secondary`, `Ambient*`, `NightBounce*`,
  `Reflected*`, `Local*`, `Sunset*`, `Nebula*`, `StarBrightness`, `Exposure*`, `Describe()`.
- `RenderLightPlan.MapStars(...)` — геометрия/обратные квадраты/затмения/сортировка/обрезка по бюджету.
- `RenderLightPlan.ForPlanet(...)` — план планеты (главное/второе солнце, ambient, ночная подсветка, сумерки).
- `RenderLightPlan.ForObserver(...)` — полная выборка `CosmicLightingModel` для точки (звёзды + отражённый
  свет + локальные источники + затмения + атмосфера); `FromSample(...)` — маппинг готовой выборки
  (используется в кадре с одним экземпляром `CosmicLightingModel`).
- `RenderLightPlan.StarEnergyFor`, `LocalEnergyFor`, `PlanetAlbedo`, `TwilightWidthDegrees` — чистые
  кривые/таблицы, закреплённые тестами.

### 2.1. Кривые рендера

- **Энергия звезды:** `E = clamp(2.0 · rel^0.25, 0.35, 5.0)`, где `rel = 1` — солнечный полдень на 1 AU.
  G на 1 AU → 2.0 (прежняя энергия), M на 0.3 AU → ≈1.2, O-звезда упирается в 5.0. Кривая сжимает
  динамический диапазон, но сохраняет порядок и цвет; это не физические ватты.
- **Локальный источник:** `E_local = clamp(0.30 + 220 · rel_local, 0, 2.5)` — презентационная
  кривая для `OmniLight3D`, физика (`Ev = I/d²`) остаётся в `LocalLightSource`/`CosmicLightingModel`.
- **Ночная подсветка:** `NightBounce = budget.NightBounceScale01 · (0.4 + 0.6·clamp(rel,0,1)) +
  0.5·clamp(reflected,0,1)`, 0…0.5; цвет — смесь звезды и отражённого света.
- **Терминатор:** `TerminatorSoftness = 1.0` (High/Ultra), `1.35` (LowSpec). Шейдеры умножают
  границы перехода на этот множитель; при 1.0 прежняя картинка сохраняется.

## 3. Качество, LowSpec и энергосбережение

| Тир | Откуда | Звёзд | Локальных | Отражение | Затмения | Терминатор | Обновление планет |
|---|---|---:|---:|---|---|---|---|
| Low (LowSpec, AtmosphereQuality 0) | `From(lowSpec:true, …)` или `AtmosphereQuality 0` | 1 | 1 | нет | нет | упрощённый, ×1.35 | каждые 10 кадров |
| Medium (AtmosphereQuality 1) | `From(false,false,1,…)` | 2 | 2 | да | да | полный, ×1.00 | каждые 6 кадров |
| High (AtmosphereQuality 2, High School) | `From`/`From(FlightQualitySettings)` | 3 | 3 | да | да | полный, ×1.00 | каждые 6 кадров |
| Ultra (AtmosphereQuality 3, DPT/Deck) | `From(false,false,3,…)` | 4 | 4 | да | да | полный, ×1.00 | каждые 6 кадров |

- **LowSpec:** один звёздный источник (без `sun2`), без отражённого света и затмений, один локальный
  источник (станция), `terminator_softness = 1.35`, `UniformUpdatePeriod = 2`, планеты обновляются раз
  в 10 кадров. Сёгменты сфер/атмосфер и `low_spec` неба остаются из `FlightRenderQualityPlan`.
- **PowerSaving:** `UniformUpdatePeriod = 2` (юниформы неба/ambient пишутся через кадр); планеты
  дополнительно обновляются только на своём периоде. Позиции тел, камера, HUD и пыль не троттлятся.
- **Совместимость:** `LightingRenderBudget.From(FlightQualitySettings)` использует тот же
  `AtmosphereQuality`, что `FlightRenderQualityPlan`; `From(…, OrbitalStormQuality)` не даёт освещению
  быть дешевле грозового слоя (тест «не ниже тира облаков»). `FromSample`/`FromPlanet` не зависят от
  настроек напрямую.

## 4. Бюджеты и грубые замеры

Стенд: Godot 4.7.1 mono console, `--rendering-method gl_compatibility` (ANGLE → D3D11), 640×480,
PS1-оверлей как в игре, временный QA-стенд `zz_*` (удалён). Замеры — грубые, окно QA могло быть
не в фокусе; важна разница «с освещением / без».

| Сцена | Draw calls | Primitives | `TimeProcess`, мс | Комментарий |
|---|---:|---:|---:|---|
| Полёт High School, орбита (QA HUD) | 111 | 9 661 | ≈30 | ≈28 мс без космического освещения → вклад ≈1–3 мс |
| Полёт LowSpec, орбита | 111 | 7 885 | ≈47 на старте | первый кадр/загрузка; дальше в бюджете Low (меньше источников) |
| Стенд планет (6 сфер, ocean shader) | 7 | 14 402 | ≈32 | 6 вызовов шейдера, без HUD/станции |
| Поверхность (океан, 60×60 террейн + пропсы) | 99 | 18 034 | ≈33–45 | доминирует сама сцена поверхности, не свет |

Постоянные затраты кадра: один `CosmicLightingModel.Sample` (10 тел-отражателей, 1–2 звезды),
`RenderLightPlan.FromSample` (без аллокации больших буферов), обновление юниформ планет раз в 6/10
кадров, пересборка контекста раз в 0.5 с (позиции тел/станции, атмосферы). На LowSpec — один источник
и упрощённый терминатор, планеты обновляются реже.

## 5. Проверки

| Проверка | Результат |
|---|---|
| `dotnet build DarkSpace.sln -v q` | 0 предупреждений / 0 ошибок |
| `dotnet test tests/UnitTests/UnitTests.csproj` | 3306 тестов, в т.ч. 17 новых `RenderLightPlanTests` (маппинг цвета/энергии, O..M/ЧД, обратные квадраты, бинарные/тройные пары, затмения, день/ночь/терминатор, LowSpec/PowerSaving, `FlightRenderQualityPlan`/`OrbitalStormQuality`, детерминизм, NaN-защита) |
| `dotnet test tests/IntegrationTests/IntegrationTests.csproj` | golden v9/digest не менялись |
| Headless smoke `SystemFlightView.tscn --quit-after 180 --fixed-fps 30` | exit 0; строка `[CosmicLighting] Космическое освещение: звезда M, источников 1 (3200 K…), профиль High…`; без `SHADER ERROR`/`SCRIPT ERROR` |
| Headless smoke `DARKSPACE_LOW_SPEC=1` | exit 0; `профиль Low: звёзд ≤1, локальных ≤1, отражение нет, затмения нет, терминатор упрощённый x1.35` |
| Визуальные кадры (G/K/M) | три океанические планеты: G — яркая нейтральная, K — оранжевая, M — тёмная красно-коричневая; энергия/цвет из `RenderLightPlan` |
| Визуальные кадры (день/терминатор/ночь) | G-звезда: дневная сторона, мягкий терминатор, ночная сторона с атмосферной каймой и ночной подсветкой |
| Поверхность (океан, день/ночь; вулкан; LowSpec) | день — голубое небо/яркий рельеф; ночь — тёмный рельеф, подсвеченные облака/огни площадки; вулкан — багровое небо/лава; LowSpec — меньше облаков/пропсов, без ошибок шейдеров |
| Полёт M/K/G + LowSpec | exit 0; `[CosmicLighting]` с нужным классом звезды и профилем High/Low; HUD/станция/звёзды рисуются, ошибок нет |

## 6. Что осталось / ограничения

1. **Одна визуальная звезда у бинарной системы.** Для `SpectralClass.Binary` создаются два
   `StarLightSource` с малым детерминированным смещением (0.010–0.026 AU) и разными профилями
   (G/K или K/M), поэтому планеты получают второе солнце и второй цвет. Отдельного второго меша
   звезды/короны в Phase 1 нет — API и шейдеры уже поддерживают до четырёх источников.
2. **Отражённый свет планет на ночной стороне — приближение.** Для наблюдателя в космосе он считается
   точно `CosmicLightingModel` (вклады `Reflected`), для планетных шейдеров используется
   `NightBounce`/`NightBounceColor` из бюджета и звезды. Лун/колец в модели системы пока нет; API
   `ReflectedLightSource` готов.
3. **Затмения планет** считаются как глобальная видимость главного светила (пересечение угловых дисков);
   попиксельной тени затмения на диске планеты нет, кольца звезду не заслоняют (как в Phase 0).
4. **Локальные источники:** добавлен прожектор станции в полосе P. Двигатель/фары корабля не
   подключены: в виде от первого лица внешней модели корабля нет; API `LocalLightSource` готов.
5. **Тени:** `SecondSunLight` без теней; планеты/атмосферы по-прежнему не отбрасывают и не принимают
   тени в полёте (см. `docs/flight-quality.md`). Тени станции/корабля остаются на `_sunLight`.
6. **`space_sky`:** меняются только оттенок туманности и яркость звёзд; плотность/форма туманности
   остаются процедурными от сида мира. `galaxy_strength`/`nebula_strength` не пересчитываются.
7. **Троттлинг:** планеты обновляются раз в 6 кадров (LowSpec — 10), небо/ambient — раз в кадр
   (PowerSaving — через кадр). Направление на звезду на планете может отставать до ~0.1–0.17 с —
   визуально незаметно при орбитальных периодах 600 с.
8. **QA-стенд** (`ZzLightingQa.cs/.tscn`, кадры `zz_lighting_shots/`) был временным и удалён; в коммит
   не входит. Скриншоты в документе не хранятся, чтобы не добавлять бинарные ассеты.
9. **`MEMORY.md`/`ROADMAP.md` не обновлялись** (запрет задачи, чтобы не конфликтовать с параллельными
   агентами) — записи стоит добавить при мерже.

## 7. Риски

- **Производительность:** основной риск — пересборка `CosmicLightingModel`/атмосфер на 10 тел каждые
  0.5 с и `RenderLightPlan.ForPlanet` на видимые тела каждые 6 кадров. На LowSpec период 10 кадров,
  один источник, без отражённого света/затмений. Профилировать после мержа на H700.
- **Цветовая калибровка:** `LightingRgb` линеен, а шейдеры display-referred; цвета звёзд поданы
  нормированными и слегка приглушены через `light_energy`. На реальных кадрах M-звезда может казаться
  темнее прежней (`PlanetVisuals.Star`), это ожидаемо; при жалобах крутить `ReferenceStarEnergy`/
  `StarEnergyExponent`, а не шейдеры.
- **Совместимость шейдеров:** новые юниформы (`sun2_color`, `light_energy`, `terminator_softness`,
  `light_tint`) имеют безопасные значения по умолчанию; старые сцены/стенды без них рисуются как
  раньше. `SetShaderParameter` для отсутствующих юниформ игнорируется.
- **Поверхность:** `SurfaceWorldView.ApplyCosmicLighting` меняет только цвет/энергию солнца, ambient и
  оттенок неба; направление дня, лава, грозовое облако/молнии, поселения и переходы не затрагиваются.
  Если `_surfaceSun`/`_environment` ещё не созданы (ранний кадр), метод тихо выходит.
- **Golden:** изменения только presentation; `SimulationSnapshot`, digest v9, golden и физика не
  затрагивались (unit/integration зелёные). На всякий случай golden перепроверен после правок шейдеров
  (шейдеры не влияют на симуляцию).

## 8. Файлы

| Файл | Назначение |
|---|---|
| `src/Core/Lighting/RenderLightPlan.cs` | **Новый.** Бюджет, `RenderStarLight`, `RenderPlanetLighting`, `RenderLightPlan`, маппинг звёзд/планет/выборки, кривые энергии/альбедо |
| `src/Gameplay/Ship/SystemFlightView.Lighting.cs` | **Новый partial.** Контекст сцены, источники, второй свет, прожектор станции, юниформы планет/атмосфер/облаков, `space_sky`, поверхность |
| `src/Gameplay/Ship/SystemFlightView.cs` | Точки подключения: `SetupCosmicLighting()` после `BuildScene`, `UpdateCosmicLighting` в конце `UpdateScene`, `UpdateSurfaceCosmicLighting` в ветке поверхности, скрытие `SecondSunLight` |
| `src/Gameplay/Landing/SurfaceWorldView.cs` | `_surfaceSun`, `ApplyCosmicLighting(RenderPlanetLighting)`, оттенок неба/ambient; без изменения лавы/гроз/поселений |
| `assets/shaders/earthlike_ocean.gdshader` | `sun2_color`, `light_energy`, `terminator_softness`; второй солнечный диффуз/блик |
| `assets/shaders/earthlike_planet.gdshader` | `sun2_direction/strength/color`, `light_energy`, `terminator_softness` |
| `assets/shaders/gas_giant_storm.gdshader` | второй диффуз, `light_energy`, `terminator_softness` |
| `assets/shaders/boiling_planet.gdshader` | второй диффуз, `light_energy`, `terminator_softness` |
| `assets/shaders/barren_planet.gdshader` | `terminator_softness` (дневной множитель, сценовый свет не меняется) |
| `assets/shaders/planet_atmosphere.gdshader` | `light_tint`, `light_energy` |
| `tests/UnitTests/RenderLightPlanTests.cs` | **Новый.** 17 тестов маппинга/тиров/детерминизма |
| `docs/cosmic-lighting-render.md` | Этот документ |

Не менялись: `ROADMAP.md`, `README.md`, `MEMORY.md`, `GuideContent.cs`, `project.godot`,
`src/Core/Simulation/**`, `PlayerEditor*`, `SettingsPanel`/`WorldQualitySettings`,
`SystemFlightView.Quality.cs`, `SystemFlightView.Storm.cs`, `orbital_storm_clouds.gdshader`,
сеть/хаб/меню/верфь.