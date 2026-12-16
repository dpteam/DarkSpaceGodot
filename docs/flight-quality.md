# Пресеты качества мира в основном полёте (`SystemFlightView`)

**Дата:** 2026-12-16
**Ветка:** `zz/quality-main` (от `ebf8e6b`)
**Суть:** пресеты качества мира/графики (`WorldQualitySettings`, см. `docs/world-quality-settings.md`)
применяются теперь не только в прототипе `SeamlessSystemView` (`docs/quality-consumers.md`), но и в
**основном полёте** (`src/Gameplay/Ship/SystemFlightView`): масштаб 3D-буфера, лимит FPS, тени,
плотность звёзд неба и пыли, сегменты сфер планет/атмосфер и тора станции, октавы процедурных
материалов, маяки станции, энергосбережение. Пресет переключается **на ходу** (панель настроек в паузе)
без перезапуска. Все правки — только представление (узлы/шейдерные юниформы/`Engine.MaxFps`/
`Viewport.Scaling3DScale`); физика, команды, `SimulationSnapshot`, сеть и golden не меняются.

---

## 1. Файлы

| Файл | Назначение |
|---|---|
| `src/Core/Seamless/FlightRenderQualityPlan.cs` | **Новое (аддитивно).** Чистое ядро без движка: запись `FlightQualitySettings` (параметры рендера полёта, сравнение по значению, `Describe()`) и `FlightRenderQualityPlan` (`From(binding)`, `From(settings, lowSpec)`, `FromPreset`, `Legacy`, `Default`, таблицы `PlanetSphere`/`AtmosphereSphere`/`StationRing`/`StationBeacons`/`PlanetOctaves`/`OceanQuality`/`CraterQuality`/`BackgroundUpdatePeriod`/`ShadowSplits`/`ShadowMaxDistance`, разбор `--preset=` → `TryParsePreset`). |
| `src/Gameplay/Ship/SystemFlightView.Quality.cs` | **Новый partial.** Чтение плана (аргумент `--preset=`/`--quality=` → настройки → фолбэк на прежний вид), применение к сцене (`ApplyFlightViewport/Sky/Materials/ShadowCasting/Visibility/PlanetMeshes/Dust`), горячий опрос настроек раз в 0.5 с (`SyncFlightQuality`), сброс масштаба/FPS при выходе в меню (`RestoreFlightViewportQuality`), троттлинг фоновых юниформ (`SkipBackgroundUpdate`). |
| `src/Gameplay/Ship/SystemFlightView.cs` | Точки подключения: `SetupFlightQuality()` до `SetupSeamlessWorld()`/`BuildScene()`, `ApplyFlightQuality(...)` после `BuildStardust()`, `_qualityFrame++` + `SyncFlightQuality(delta)` в начале `_Process`, шейдер неба `_skyMaterial` (поле), сегменты сфер планет/атмосфер и тора станции из плана, `CastShadow = Off` для планеты/звезды/атмосферы, список маяков станции, `RestoreFlightViewportQuality()` в `LeaveToMenu()`, пропуск обновления `sun_direction` через кадр при `PowerSaving`. |
| `tests/UnitTests/FlightRenderQualityPlanTests.cs` | **Новое.** 77 тестов/кейсов (xUnit Theory): эталон High School = прежний вид полёта, Potato/Гадалка/DPT и все 7 пресетов, монотонность звёзд/сегментов, `null`/недоступные настройки → прежний вид, LowSpec-минимумы, `Auto`, `PowerSaving`, клампы, разбор пресетов, `Describe` без культуры, ручные ползунки, детерминизм/равенство записей. |
| `docs/flight-quality.md` | Этот документ. |
| `docs/quality-consumers.md` | Обновлён: раздел 7 про основной полёт. |

Не менялись: `WorldQualitySettings`, `GameSettings`, `SettingsStore`, `PlatformProfile`, `SettingsPanel`,
`SeamlessQualityBinding`, `project.godot`, `SystemFlightView.Surface.cs`, `SystemFlightView.Interior.cs`,
`src/Core/Simulation/**`, `src/Gameplay/Landing/**`, `ROADMAP`/`README`/`MEMORY`/`GuideContent.cs`.

---

## 2. Как читаются настройки и как работает горячее переключение

```csharp
// SystemFlightView.Quality.cs, SetupFlightQuality() — до BuildScene():
if (TryReadQualityPresetArgument(out WorldQualityPreset preset))   // --preset=… / --quality=0..2
{
    _seamlessQuality = SeamlessQualityBinding.Get(presetSettings, PlatformProfile.LowSpec);
}
else
{
    _seamlessQuality = LoadSeamlessQuality();                      // SettingsStore.Current.WorldQuality + try/catch
}
_flightQuality = FlightRenderQualityPlan.From(_seamlessQuality);   // без второго чтения настроек
```

- Приоритет источников: аргумент `--preset=potato|anbernic|easy|gadalka|high|steamdeck|dpt|auto|<0..7>`
  (и устаревший `--quality=0|1|2`) → `SettingsStore.Current.WorldQuality` → при ошибке чтения
  `FlightRenderQualityPlan.Legacy(lowSpec)` (прежний вид полёта, `SettingsAvailable = false`).
- `FlightRenderQualityPlan` ничего не пересчитывает заново: он берёт готовый `SeamlessQualityBinding`
  (тот уже разрешил `Auto` под `PlatformProfile.LowSpec`, держит фолбэк и LowSpec-минимумы звёзд и пыли).
  Поэтому LOD/дальность/пыль/звёзды у бесшовного мира и у полёта всегда согласованы (нет второй таблицы).
- **LowSpec не ухудшается:** на слабом устройстве (Anbernic H700 / `DARKSPACE_LOW_SPEC=1`)
  плотность звёзд остаётся 0.055, пыль — 240 частиц, октавы планет/кратеров/океана — прежние
  (3 / 2 / 0), шейдер неба остаётся в `low_spec`. Из пресета на LowSpec применяются только рычаги
  реальной экономии: масштаб 3D-буфера (50%), лимит FPS (30), тени (0), сегменты сфер/тора, маяки.
- **Горячее переключение.** `SettingsStore` не имеет события `Changed`, поэтому `SyncFlightQuality(delta)`
  в начале `_Process` раз в 0.5 с перечитывает `SettingsStore.Current.WorldQuality`, строит план и
  сравнивает его с текущим **по значению записи**. Если план изменился — `ApplyFlightQuality(plan, rebuildGeometry: true, announce: true)`
  применяет его к живой сцене: viewport/`Engine.MaxFps`/тени/небо/материалы/видимость — сразу,
  сферы планет/атмосфер, тор станции и поле пыли — пересоздаются только если изменились их параметры.
  Опрос идёт и на паузе (панель настроек из паузы сохраняет в тот же `SettingsStore.Current`).
  При старте с аргументом `--preset=`/`--quality=` опрос отключён (аргумент стенда важнее настроек).
- **Выход в меню.** `LeaveToMenu()` вызывает `RestoreFlightViewportQuality()`: `Scaling3DScale = 1`,
  `Engine.MaxFps = 0` — 3D-фон главного меню не остаётся в 50% и с лимитом 30 FPS.

### 2.1. Стенд/QA

```
Godot_v4.7.1-stable_mono_win64_console.exe --path . res://src/Gameplay/Ship/SystemFlightView.tscn \
  --rendering-method gl_compatibility -- --preset=potato
DARKSPACE_LOW_SPEC=1 … (без --preset)   # Auto → Илья Anbernic
```
В журнал пишется одна строка плана:
`[FlightQuality] План качества полёта (настройки|аргумент): High School | render 100% | FPS 120 | тени 2x2 d=600 | звёзды 800 (0.0550) пыль 420 | сфера 48x24 атмосфера 48x24 | октавы 3 океан 2 кратеры 2 текстуры 2 | тор 48x12 маяки 4 | объекты 3 дальность 1.50`
и при горячей смене: `[FlightQuality] Применён план качества полёта: …`.

---

## 3. Таблица «настройка → где в полёте применена → эффект/бюджет»

| Настройка `WorldQualitySettings` | Где применена (код/шейдер/узел) | Эффект и бюджет |
|---|---|---|
| `RenderScale` (50..100%) | `ApplyFlightViewport` → `GetViewport().Scaling3DMode = Bilinear`, `Scaling3DScale = RenderScale/100` | 3D-буфер полёта рисуется в 50–100% и растягивается билинейно; HUD/меню/оверлеи/PS1-постобработка остаются 640×480 (проверено кадрами). Potato/Anbernic 50% (320×240), Easy 70%, Гадалка 80%, High/Deck/Quantum 100%. В `--disable-vsync` прогоне `TIME_PROCESS` кадра в O-полосе: 14.0 / 21.9 / 22.0 / 23.8 мс (Potato/Гадалка/High/DPT) — доля эффекта от снижения разрешения неба/планет. |
| `FpsLimit` (0..240) | `ApplyFlightViewport` → `Engine.MaxFps = EffectiveFpsLimit` (0 — без лимита) | Potato/Anbernic 30, Steam Deck 40, Easy/Гадалка 60, High 120, Quantum 0. Подтверждено `max_fps` в прогонах: 30/60/120/0. Действует на всё приложение, пока сцена полёта жива; при выходе в меню сбрасывается в 0. |
| `Shadows` (0..3) | `ApplyFlightViewport` → `_sunLight.ShadowEnabled` (0 — выкл), `DirectionalShadowMode` (1 → Orthogonal, 2 → Parallel2Splits, 3 → Parallel4Splits), `DirectionalShadowMaxDistance` (0/250/600/1500 ед. полосы = км в P); `ApplyFlightShadowCasting` → `CastShadow = On/Off` для мешей станции (корпус, тор, док, маяки) и пристыкованного корабля (`_stationNode` рекурсивно) | В O-полосе направленный свет выключен (`_sunLight.Visible = orbitBand`) — карта теней не считается; в P-полосе (планета/станция) тени дают само-затенение объектов станции и корабля. Планета, атмосфера, звезда/корона, пыль и билборды диковинок **не** отбрасывают тени никогда (`CastShadow = Off`), иначе сфера планеты заняла бы весь диапазон теней и «выключила» бы свет на станции. При `Shadows = 0` кастеры выключаются полностью. |
| `StarCount` (100..2000) | `ApplyFlightSky` (и `BuildScene`) → юниформа `star_density` шейдера `space_sky` = `0.055 × StarCount / 800` (из `SeamlessQualityBinding.StarDensity`), на LowSpec — 0.055 | Порог появления звёзд в хэш-сетке направлений: 100 → 0.0069, 400 → 0.0275, 800 → 0.055 (эталон), 1500 → 0.103, 2000 → 0.1375. Меньше звёздных пикселей и сложения цвета в `sky()`; визуально на кадрах High → DPT звёзд заметно больше. |
| `DustDensity` (0..3) | `ApplyFlightDust` + `BuildStardust` → `MultiMesh.InstanceCount` и число частиц поля пыли = `DustParticleCount(lowSpec)`: 0 → 0, 1 → 300, 2 → 420 (эталон), 3 → 560; LowSpec — всегда 240 | Меньше/больше инстансов MultiMesh и итераций `UpdateStardust` (каждая частица — wrap, ориентация, запись трансформа). При 0 узел пыли скрыт (нет ощущения скорости — осознанный компромисс Potato). При смене пресета поле пересоздаётся детерминированно из сида мира. |
| `ObjectDetail` (0..3) | `FlightRenderQualityPlan.PlanetSphere` → сегменты/кольца сферы планеты: 24×12 / 32×16 / 40×20 / 48×24 (High School = прежние); `StationRing` → кольца×сегменты тора станции: 24×8 / 32×10 / 40×12 / 48×12 (High School = прежние); `ApplyFlightPlanetMeshes` пересобирает меши при смене; плюс через `SeamlessQualityBinding.ObjectDetail` → `LodDetailScale` бесшовного мира | Главный рычаг треугольников планет/станции: Potato 24×12+24×8, High 48×24+48×12. На кадрах стыковки (HUD скрыт, frame 1300): primitives 4 982 (Potato) / 18 362 (High) / 21 722 (DPT), draw calls 28 / 71 / 71. |
| `ObjectDistance` (25..200%) | Через `SeamlessQualityBinding` → `SeamlessFlightRig` (`LodDetailScale`/`ObjectDistanceScale`): LOD-видимость планет в O и станции в P, дистанция отсечения; на LowSpec множитель ≥ 1.0 | High School 150% — эталон (тела системы ≤ 40 а.е. видны); Potato 25% скрывает далёкие тела/станцию раньше (на кадре Potato станция/планета в P-полосе ещё видны, но LOD грубее); Quantum 200% держит детализацию дальше. |
| `AtmosphereQuality` (0..3) | `FlightRenderQualityPlan.AtmosphereSphere` → сегменты/кольца сферы атмосферной оболочки: 24×12 / 32×16 / 48×24 (High School = прежние) / 56×28; `ApplyFlightPlanetMeshes` пересобирает меши; плюс `LowSpecShaders` (небо `low_spec`) при качестве 0 вместе с `TextureDetail ≤ 1` | Меньше/больше вершин тонкой аддитивной оболочки (24×12 = 576 вершин против 56×28 = 3136 у Quantum); число шагов `AtmosphereSteps` (8..24) хранится в модели/описании, но шейдер `planet_atmosphere.gdshader` аналитический (Френель + Rayleigh/Mie без циклов) — см. §5. |
| `TextureDetail` (0..3) | `ApplyFlightMaterials`: `octaves` шейдеров `earthlike_planet` (джунгли) и `boiling_planet` (вулканические) = clamp(texture+1, 2, 4): 2 / 2 / 3 (High School = дефолт шейдера) / 4; `quality` `earthlike_ocean` (океанические) = 0 / 1 / 2 / 2; `crater_quality` `barren_planet` (каменистые/пустынные) = 1 / 2 / 2 (High School = дефолт) / 3; на LowSpec — прежние 3 / 0 / 2; плюс `LowSpecShaders` → `low_spec` неба при `AtmosphereQuality = 0 && TextureDetail ≤ 1` | Меньше октав FBM в шейдере планеты и меньше ветвлений в небе (Potato/Anbernic `low_spec` = 1: 1–2 октавы вместо 4–5). Газовые гиганты, лёд и базовый `planet_surface` не имеют юниформ детализации — для них настройка не действует (внешних текстур в игре нет). |
| `Particles` (0..3) | `ApplyFlightVisibility`: число видимых маяков станции 0 / 2 / 4 / 4 (строятся всегда 4, переключается только `Visible`); `ShowShipBlinkLights` (`Particles > 0`) → видимость мигающих огней пристыкованного корабля (`DockedShipModel.BlinkLights`) | Меньше мешей-источников и draw calls у станции; при 0 у станции нет маяков, у корабля в доке — огней. На кадрах стыковки без HUD: у Potato оранжевых маяков нет, у High — видны. |
| `PowerSaving` (bool) | `FlightRenderQualityPlan.BackgroundUpdatePeriod` = 2; `UpdateScene` → `SkipBackgroundUpdate()`: в нечётных кадрах пропускается запись `sun_direction` в материалы планет и атмосфер (позиции тел, камера, маркеры, HUD и пыль обновляются всегда) | Вдвое меньше записей шейдерных параметров на кадр; направление на звезду меняется медленно — на глаз незаметно. Детерминизм симуляции не затрагивается (это только юниформы). Anbernic и Steam Deck — да, остальные — нет. |
| `MaxActiveObjects` (16..2048) | **Не подключено** в полёте (значение есть в плане/привязке, но число полностью рендеримых тел не ограничивается) | В системе ≤ 10 тел, их видимость уже решают LOD/`ObjectDistance`; жёсткий лимит мог бы скрыть цель/станцию. См. §5. |
| `LandLod`, `TerrainDetail` | **Не подключено** к полёту (поверхность/посадка — `LandingOverlay`/`SurfaceWorldView`/`SystemFlightView.Surface.cs` — не менялись по ограничениям задачи); террейн берёт их в `SeamlessSystemView` | — |
| `GenerationSpeed`, `GenerationRate`, `StreamingBudget`, `ChunkBudget`, `RamBudgetMb` | Только через `SeamlessQualityBinding` → `SeamlessFlightRig`/`SeamlessStreamingPlanner` (план стриминга раз в 6 кадров и при смене полосы/дока); потоковой генерации мешей в полёте нет | Влияет на бюджет планировщика бесшовного мира; визуально в полёте не отражается. |

### 3.1. Сводка плана полёта по пресетам

| Пресет | Render | FPS | Тени | Звёзды: count (density) | Пыль | Сфера планеты | Атмосфера | Тор станции | Октавы / океан / кратеры | Маяки | Обновления |
|---|---:|---:|---|---:|---:|---|---|---|---|---:|---|
| Potato PC | 50% | 30 | 0 | 100 (0.0069) | 0 | 24×12 | 24×12 | 24×8 | 2 / 0 / 1 | 0 | каждый кадр |
| Илья Anbernic (LowSpec) | 50% | 30 | 0 | 150 (0.0550*) | 240* | 24×12 | 24×12 | 24×8 | 3* / 0* / 2* | 0 | через кадр |
| Easy | 70% | 60 | 1 | 250 (0.0172) | 300 | 32×16 | 32×16 | 32×10 | 2 / 1 / 2 | 2 | каждый кадр |
| Гадалка | 80% | 60 | 1 | 400 (0.0275) | 300 | 40×20 | 32×16 | 40×12 | 2 / 1 / 2 | 2 | каждый кадр |
| High School | 100% | 120 | 2 (2 каскада, 600) | 800 (0.0550) | 420 | 48×24 | 48×24 | 48×12 | 3 / 2 / 2 | 4 | каждый кадр |
| Steam Deck | 100% | 40 | 3 (4 каскада, 1500) | 1500 (0.1031) | 420 | 48×24 | 56×28 | 48×12 | 4 / 2 / 3 | 4 | через кадр |
| DPT Quantum PC2 | 100% | 0 (без лимита) | 3 (4 каскада, 1500) | 2000 (0.1375) | 560 | 48×24 | 56×28 | 48×12 | 4 / 2 / 3 | 4 | каждый кадр |
| Нет настроек / сбой (`Legacy`) | 100% | 0 | 0 | 800 (0.0550) | 420 / 240† | 48×24 | 48×24 | 48×12 | 3 / 2 / 0† | 4 | каждый кадр |

`*` — LowSpec-минимум (как в прежнем полёте); `†` — значение на LowSpec-устройстве.
High School совпадает с прежним видом полёта по сферам, атмосферам, тору, звездам, пыли и октавам;
новыми для дефолта являются лимит 120 FPS и тени 2 каскада (только на станции/корабле в P-полосе).

---

## 4. Проверка

Стенд: Windows, `Godot_v4.7.1-stable_mono_win64_console.exe`, `--rendering-method gl_compatibility`
(ANGLE → D3D11), `--resolution 640x480`, PS1-постобработка включена (как у игрока). Временные
`zz_probe.gd`, `zz_qa_run.ps1`, `zz_qa/` после проверки удалены; `.local/qa` не трогался.
Сценарий полёта в стенде: автонавигация к станции (клавиша N на 40-м кадре, `--fixed-fps 60`),
стыковка авто-доводкой (G на 940-м кадре) — кадры 60 (орбитальная полоса O), 930 (подлёт, O),
1300 (стыковка, планетарная полоса P с планетой и станцией в кадре). Стенд-драйвер в коммит не входит.

| Проверка | Результат |
|---|---|
| `dotnet build DarkSpace.sln -v q` | 0 предупреждений, 0 ошибок |
| `dotnet test tests/UnitTests/UnitTests.csproj` | зелёные: 3120 пройдено (в т.ч. 77 новых кейсов `FlightRenderQualityPlanTests`) |
| `dotnet test tests/IntegrationTests/IntegrationTests.csproj` | зелёные: 42 пройдено (golden не изменился) |
| Headless smoke `--headless --path . res://src/Gameplay/Ship/SystemFlightView.tscn --quit-after 240` | exit 0, строки `[FlightQuality] План качества полёта (настройки): High School …` и `[SeamlessFlight] Phase 1A: пресет HighSchool …` |
| Headless `DARKSPACE_LOW_SPEC=1` | exit 0, `Илья Anbernic (LowSpec) | render 50% | FPS 30 | тени 0x0 | звёзды 150 (0.0550) пыль 240 | сфера 24x12 атмосфера 24x12 | … | энергосбережение (обновления 1/2)` |
| Headless `-- --preset=potato` | exit 0, `Potato PC | render 50% | FPS 30 | тени 0x0 | звёзды 100 (0.0069) пыль 0 | сфера 24x12 атмосфера 24x12 | октавы 2 океан 0 кратеры 1 | тор 24x8 маяки 0 | объекты 0 дальность 0.25` |
| Горячее переключение (стенд): пауза → Настройки → вкладка «МИР» → ползунок пресета `Auto → Potato PC` | в логе `Применён план качества полёта: Potato PC …`; на следующем кадре `scaling3d = 0.5`, `max_fps = 30` — без перезапуска; после прогона `settings.json` восстановлен из копии |
| Визуальные кадры Potato / Гадалка / High School / DPT Quantum PC2 + LowSpec (Auto → Anbernic) | 5 прогонов × 3 кадра (60/930/1300) + кадры без HUD; ошибок шейдеров/скриптов/предупреждений рендера в логах нет |

### 4.1. Замеры стенда (кадр 1300, стыковка, P-полоса; HUD включён/выключен)

| Пресет | `scaling3d` | `max_fps` | Draw calls (вкл. HUD) | Primitives (вкл. HUD) | Draw calls (без HUD) | Primitives (без HUD) |
|---|---:|---:|---:|---:|---:|---:|
| Potato PC | 0.5 | 30 | 125 | 7 955 | 28 | 4 982 |
| LowSpec (Anbernic) | 0.5 | 30 | 126 | 10 835 | — | — |
| Гадалка | 0.8 | 60 | 164 | 17 751 | — | — |
| High School | 1.0 | 120 | 168 | 21 335 | 71 | 18 362 |
| DPT Quantum PC2 | 1.0 | 0 | 168 | 24 695 | 71 | 21 722 |

Кадр 60 (старт в O-полосе): primitives 8 431 / 9 487 / 10 207 / 10 207 (Potato/Гадалка/High/DPT) —
отличие только в числе видимых тел/маркеров неба (масштаб рендера на счёт треугольников не влияет).
Разница Potato ↔ High в P-полосе (4 982 против 18 362 примитивов, 28 против 71 draw call) — это
станция (тор 24×8 против 48×12, маяки 0 против 4), сфера планеты (24×12 против 48×24), её атмосфера
(24×12 против 48×24) и shadow pass станции/корабля при тенях.

### 4.2. Что видно на кадрах

- **Potato (50%, 30 FPS, тени 0, 100 звёзд, пыль 0, сфера 24×12, маяки 0):** 3D-картинка заметно
  «пиксельная» (320×240, билинейно), HUD/панели/текст остаются чёткими 640×480; звёзд почти нет;
  планета в O-полосе скрыта дальностью 25%, в P-полосе станция и планета грубее (крупные грани тора,
  нет оранжевых маяков у станции); в кадре стыковки без HUD — нет оранжевых маяков, звёзд единицы,
  туманность размыта.
- **Гадалка (80%, 60 FPS, тени 1 каскад, 400 звёзд, пыль 300, сфера 40×20, тор 40×12, 2 маяка):**
  промежуточный вариант: чётче Potato, но мягче High; 2 маяка вместо 4.
- **High School (100%, 120 FPS, тени 2 каскада, 800 звёзд, пыль 420, сфера 48×24, 4 маяка):**
  прежний вид полёта; звёзды и туманность чёткие, планета/станция/докованный корабль на месте.
- **DPT Quantum PC2 (100%, без лимита, тени 4 каскада/1500, 2000 звёзд, пыль 560, атмосфера 56×28,
  4 октавы/3 кратера):** тот же кадр, но звёзд на небе заметно больше (в тёмном участке неба без HUD
  локальных пиков ярче 0.15: Гадалка 20, High 32, DPT 52; для Potato счёт пиков не показателен из-за
  50%-апскейла), туманность чуть ярче/детальнее; +~19% примитивов к High (атмосфера 56×28).
- **LowSpec (`DARKSPACE_LOW_SPEC=1`, Auto → Илья Anbernic):** как Potato по масштабу/теням/сферам/маякам,
  но звёзды 0.055 и пыль 240 (прежние), `low_spec` неба = 1, обновления через кадр.

---

## 5. Что не подключено / используется частично (честный список)

| Пункт | Состояние и причина |
|---|---|
| `AtmosphereQuality → AtmosphereSteps` | Поле и производная есть в модели/описании, но `planet_atmosphere.gdshader` — аналитический (Френель + Rayleigh/Mie без циклов-сэмплов). Реальные потребители качества атмосферы в полёте: сегменты/кольца оболочки, `low_spec` неба, `TextureDetail ≤ 1` как условие `low_spec`. |
| `TextureDetail` для газовых гигантов, льда и базового `planet_surface` | У этих шейдеров нет юниформы октав/качества (`gas_giant_storm`, `ice_planet`, `planet_surface`), а внешних текстур и мип-уровней в игре нет. Действует на `earthlike_planet`, `boiling_planet`, `earthlike_ocean`, `barren_planet` и на `low_spec` неба. |
| `MaxActiveObjects` | В полёте не ограничивает число рендеримых тел (≤ 10 тел в системе, видимость уже режут LOD/`ObjectDistance`); план и привязка значение несут. |
| `LandLod`, `TerrainDetail` | Полёт их не использует; поверхность/посадка (`LandingOverlay`, `SurfaceWorldView`, `SystemFlightView.Surface.cs`) не менялись по ограничениям задачи. |
| `GenerationSpeed`/`GenerationRate`/`StreamingBudget`/`ChunkBudget`/`RamBudgetMb` | Только через `SeamlessQualityBinding` в планировщике бесшовного мира (стриминг мешей в полёте не потоковый). |
| Орбитальные линии | В `SystemFlightView` орбит-линий нет (орбиты рисует 2D-карта `SystemMapOverlay`); `OrbitSamples` из `QualityRenderPlan` к полёту не применяется. |
| Тени на планете/рельефе | Планеты/атмосфера не отбрасывают и не принимают тени в полёте (см. §3 и §6). Тени — только объекты станции и пристыкованный корабль в P-полосе. |
| `PowerSaving` в захвате кадров | Троттлинг юниформ через кадр детерминирован по номеру кадра, но в стенде кадры с `PowerSaving` (Anbernic, Steam Deck) не сравнивались попиксельно с не-троттлинг версией (сравнивались визуально). |
| Док-хаб, интерьер корабля, фоторежим | `Scaling3DScale`/`Engine.MaxFps` действуют на корневой вьюпорт, пока жива сцена полёта (включая 3D хаба/интерьера/фото); 2D-HUD и панели не затрагиваются. Хаб/интерьер/посадка как отдельные сцены не менялись. |

---

## 6. Риски и совместимость

- **Дефолт (Auto → High School) в полёте:** включаются `Engine.MaxFps = 120` и тени 2 каскада на
  `_sunLight` в P-полосе (только станция и пристыкованный корабль). В O-полосе направленный свет
  выключен — теней и их стоимости нет. При выходе в меню `Engine.MaxFps` сбрасывается в 0,
  `Scaling3DScale` — в 1.
- **`Engine.MaxFps` — глобальный:** пока открыт полёт, лимит из пресета действует на всё приложение
  (CharacterBody/интерьер/хаб в той же сцене); при выходе в меню сбрасывается. `SeamlessSystemView`
  (прототип) ведёт себя так же.
- **`Scaling3DScale` — корневой вьюпорт:** при 50–80% апскейлится только 3D-буфер; HUD, меню, оверлеи
  и PS1-постобработка рисуются в 640×480 (проверено кадрами). Визуально это ближе к PS1-эстетике
  (крупнее «пиксель» 3D), но на 50% звёзды/тонкие штрихи пыли становятся мягче.
- **Тени в Compatibility/ANGLE:** `DirectionalLight3D` с 1/2/4 каскадами в `gl_compatibility` работает
  без предупреждений (проверено). Планеты/атмосфера/звезда/пыль имеют `CastShadow = Off` намеренно —
  иначе огромная сфера планеты целиком перекрыла бы карту теней (600–1500 км) и затенила бы станцию.
  Возможные артефакты: грубая карта теней на корпусе станции (2 км) при дальности 600–1500 км —
  тень мягкая/блочная, в стиле PS1.
- **Пыль Potato = 0:** при `DustDensity = 0` поле пыли пустое (нет ощущения скорости). Это осознанный
  компромисс пресета «самый минимум»; на LowSpec-устройстве пол 240 сохранён, чтобы H700 не терял
  ощущение скорости.
- **LowSpec-минимумы:** на `PlatformProfile.LowSpec` звёзды/пыль/октавы не опускаются ниже прежних
  значений (см. §2). Это значит, что явный пресет «Potato PC» на LowSpec-устройстве выглядит как
  Anbernic по этим трём параметрам, но применяет 50%, 30 FPS, тени 0, сферы 24×12, тор 24×8, маяки 0.
- **Горячее переключение:** опрос раз в 0.5 с (до 0.5 с задержки после закрытия настроек); сравнение
  по значению записи, при неизменных настройках ничего не пересобирается. С аргументом `--preset=`/
  `--quality=` опрос отключён. Ошибка чтения настроек при опросе логируется один раз и не меняет план.
- **Пересборка мешей на ходу:** сферы планет/атмосфер и тор станции пересоздаются только при смене
  соответствующих сегментов; трансформы (масштаб радиуса, позиции) каждый кадр выставляет `UpdateScene`.
  Поле пыли пересоздаётся детерминированно из сида мира (`ResetDustField`).
- **Детерминизм и golden:** изменения — только узлы/юниформы/`Engine.MaxFps`/`Scaling3DScale`; новая
  логика плана чистая и детерминированная (unit-тесты на равенство/повторяемость). `SimulationSnapshot`,
  команды, физика, сеть, сейвы и golden v9 не затрагивались (unit/integration зелёные).
- **Обратная совместимость:** `SeamlessQualityBinding` не менялся — прежние тесты и прототип
  `SeamlessSystemView` работают как раньше; новые типы аддитивны.
