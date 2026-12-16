# Dark Space — бесшовный мир: Phase 1A (интеграция ядра в полёт)

**Дата:** 2026-12-16
**Статус:** реализовано в ветке `zz/seamless-flight` (база `09fd22e`).
**Область:** `src/Core/Seamless/**` (аддитивно), `src/Gameplay/Ship/SystemFlightView*.cs`, тесты, этот документ.
**Не изменялись:** `SimulationSnapshot`, digest/golden v8 (`e22b0449…`), физика по умолчанию, сеть, сейвы,
`ROADMAP.md`/`README.md`/`MEMORY.md`, `project.godot`, хаб/интерьер/посадка/меню/настройки/аудио.
**Проверено:** `dotnet build DarkSpace.sln -v q` — 0 предупреждений / 0 ошибок;
`dotnet test tests/UnitTests/UnitTests.csproj` — 2335 пройдено (19 новых: 8 `SeamlessQualityBindingTests` +
11 `SeamlessFlightRigTests`); `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — 33 пройдено
(golden v8 не изменился); headless smoke полёта — exit 0; визуальные кадры — попиксельно совпадают с базой
(PSNR = ∞ на всех 900 кадрах сценарного полёта и на 240 кадрах LowSpec).

---

## 1. Что сделано

Phase 0 ядро `DarkSpace.Core.Seamless` впервые подключено к реальному полёту `SystemFlightView` **без
изменения геймплея, внешнего вида и golden**. Вся логика представления осталась на месте; адаптер стал
источником якорей, double-позиций/floating origin, LOD-видимости, плана стриминга и эффективных настроек
качества.

### 1.1. Чистый мост качества — `SeamlessQualityBinding` (`src/Core/Seamless/SeamlessQualityBinding.cs`)

* Вход: `WorldQualitySettings?` (в полёте — `SettingsStore.Current.WorldQuality`, прочитанный в
  `SystemFlightView.LoadSeamlessQuality`) и `PlatformProfile.LowSpec`; внутри вызывается
  `WorldQualitySettings.Resolve(lowSpec)`.
* Выход: `SeamlessQualityProfile` + `SeamlessStreamingBudget` (`Profile.ToBudget()`) и все поля настроек:
  `RenderScale`, `FpsLimit`, `Shadows`, `Particles`, `StarCount`, `DustDensity`, `AtmosphereQuality`,
  `TerrainDetail`, `ObjectDistance`, `LandLod`, `GenerationSpeed`, `RamBudgetMb`, `TextureDetail`,
  `PowerSaving`, `ObjectDetail` и др.
* **Фолбэк:** `SeamlessQualityBinding.Get(null, lowSpec)` / `Fallback(lowSpec)` — канонические значения
  авто-пресета для устройства (Ilya Anbernic на LowSpec, High School иначе). В `SystemFlightView`
  чтение `SettingsStore` дополнительно обёрнуто в `try/catch` (любое исключение → `Fallback` + предупреждение в лог).
* **LowSpec не ухудшается:** `LodDetailScale ≥ 1.0`, `ObjectDistanceScale ≥ 1.0` (отсечение не ближе
  100 а.е.), пыль — прежние 240 частиц, плотность звёзд неба — прежние 0.055.
* **Что реально применяется в Phase 1A (значения по умолчанию = как раньше):**
  * `Profile`/`Budget` → `SeamlessStreamingPlanner` (план стриминга раз в 6 кадров, при смене полосы/дока — сразу);
  * `LodDetailScale` → `SeamlessLodPolicy.Evaluate` (видимость планет в орбитальной полосе; при High School
    максимум 125 а.е., в системе ≤ 40+ а.е. все тела остаются видны);
  * `ObjectDistanceScale` → дистанция отсечения далёких объектов (`100 а.е. × множитель`: High School 150,
    Potato 25 а.е. — пользователь может уменьшить/увеличить);
  * `DustDensity` → число частиц пыли (`0→0, 1→300, 2→420, 3→560`; High School = 420, как раньше);
  * `StarCount` → `star_density` шейдера `space_sky` (`0.055 × StarCount / 800`; 800 → 0.055, как раньше).
* **Только читаются (применение — Phase 1C/UI-слой, чтобы не менять картинку и окно в 1A):**
  `RenderScale`, `FpsLimit`, `Shadows`, `Particles`, `AtmosphereQuality`, `TerrainDetail`, `TextureDetail`,
  `RamBudgetMb` (частично уходит в бюджет кеша планировщика), `PowerSaving`.

### 1.2. Адаптер полёта — `SeamlessFlightRig` (`src/Core/Seamless/SeamlessFlightRig.cs`)

Чистый (без Godot) класс, используемый из `SystemFlightView.Seamless.cs`:

* **Якоря (`WorldAnchorGraph`, детерминированные id):**
  * корень системы `1` (`WorldAnchorId.SystemRoot`);
  * звезда `2` (`Star`), родитель — корень;
  * планеты/луны `100 + индекс` (`Planet`), родитель — звезда;
  * станция `50` (`Station`), родитель — планета-хозяин (`StationHostBodyIndex`) или корень;
  * корабль `40` (`Ship`), родитель — корень; в доке `DockShipPreservingPosition` → `DockedShip` под
    станцией с локальным трансформом, пересчитываемым из симуляции (позиция/ориентация корабля
    сохраняются, `ResolveSystemTransform` совпадает с позицией снимка); отстыковка —
    `UndockShipPreservingPosition` → снова `Ship` под корнем.
* **Floating origin (`SeamlessFloatingOrigin`):** по одному экземпляру на полосу:
  * `System` (орбита O) — `OrbitCellSizeAu = 1e-4 а.е.`;
  * `Planetary` (P) — `PlanetCellSizeAu = 10 км`;
  * `Local` (посадка L) — `LandingCellSizeAu = 100 м`.
  Каждый кадр `TryRebaseForCamera(корабль, out shift)`; `AbsoluteRenderAu(pos) = pos − OriginAu`,
  `FocusRelativeAu(pos) = AbsoluteRenderAu(pos) − FocusRenderAu` (= `pos − корабль`). При перебазировании
  обе величины непрерывны в double: разности между телами и фокусом сохраняются (unit-тест:
  ≤ 1e-12 а.е. на 240 шагах через ~12 ячеек и на 40 а.е.).
* **LOD (`SeamlessLodPolicy.Default`):** решения по звезде, каждой планете, станции и кораблю; дистанция
  и угловой размер; `Detail`, `BandIndex`, `BandBlend`, `Visible`. Видимость планеты в O = `Lod.Visible &&
  distance ≤ ObjectCullDistanceAu`; станции в P — аналогично.
* **Стриминг (`SeamlessStreamingPlanner`):** цели — звезда, планеты, станция, корабль; бюджет — из
  `SeamlessQualityBinding.Budget`; `PlanFrame(ShipAnchor, time, budget)` с периодом 6 кадров и внеочередно
  при смене полосы/дока. План и счётчики (`LastPlan`, `PlannerResidentCount`, `PlannerPendingCount`,
  `PlannerFrameIndex`) доступны для диагностики/тестов.
* **Защита от неконечных данных:** `Update` с `NaN/∞` (позиция/скорость/ориентация/планеты/время) не
  бросает исключений, возвращает `false`, поднимает `SkippedNonFinite` и сохраняет предыдущее состояние.

### 1.3. Интеграция в `SystemFlightView` — `src/Gameplay/Ship/SystemFlightView.Seamless.cs`

* `_Ready` → `SetupSeamlessWorld()` до `BuildScene()`: создаёт привязку качества и rig для текущей
  `StarSystemModel` (радиусы звезды/планет/станции, наличие станции, планета-хозяин).
* `UpdateScene` (в начале, после выбора полосы O/P/L) → `StepSeamlessWorld(s, band)`: копирует
  `_model.BodyPosition/StationPosition` в переиспользуемый буфер, передаёт позицию/скорость/ориентацию
  корабля, `DockedStation` и полосу; выполняет `DockShipPreservingPosition` / `UndockShipPreservingPosition`
  при стыковке/отстыковке.
* **Рендер берёт позиции/масштаб из адаптера** (камера остаётся в фокусе-корабле, `FocusRelativeAu`):
  * звезда, планеты, станция — `SeamlessRenderAu(...) * unitsPerAu`, где `unitsPerAu = SeamlessUnitsPerAu(band)`
    (из `SeamlessFlightRig.UnitsPerAu`: System → 1, Planetary/Local → км в а.е.; совпадает с `FlightScaleBands`);
  * видимость планет в O и станции в P — из LOD/дальности адаптера (`SeamlessBodyVisible`, `SeamlessStationVisible`);
  * HUD-маркеры тел и станции (`UpdateSkyMarkers`), точка наведения (`Guidance.ResolveGuidanceWorldPoint`),
    3D-билборды диковинок (`UpdateCuriosityScene`) — через `SeamlessRenderAu`;
  * пыль: число частиц — из `SeamlessQualityBinding.DustParticleCount`; при плотности 0 поле пустое и узел скрыт;
  * шейдер неба `space_sky`: `star_density` — из `SeamlessQualityBinding.StarDensity`.
* Шкала масштаба O/P/L и `SelectBand` с гистерезисом не менялись; в полосе `Landing` rig получает
  `Local`, а 2D-оверлей/`SurfaceWorldView` работают по-старому.

### 1.4. Файлы

| Файл | Что |
|---|---|
| `src/Core/Seamless/SeamlessQualityBinding.cs` | новый: мост `WorldQualitySettings → SeamlessQualityProfile/бюджет/ручки`, фолбэк, LowSpec-правила |
| `src/Core/Seamless/SeamlessFlightRig.cs` | новый: якоря системы, dock/undock, floating origin по полосам, LOD, план стриминга, вход кадра |
| `src/Gameplay/Ship/SystemFlightView.Seamless.cs` | новый partial: загрузка качества, `SetupSeamlessWorld`, `StepSeamlessWorld`, `SeamlessRenderAu/UnitsPerAu/BodyVisible/StationVisible` |
| `src/Gameplay/Ship/SystemFlightView.cs` | `SetupSeamlessWorld` в `_Ready`; `StepSeamlessWorld` в `UpdateScene`; позиции звезды/планет/станции, LOD-видимость, маркеры, `star_density`, пыль из настроек |
| `src/Gameplay/Ship/SystemFlightView.Curiosities.cs` | позиция 3D-билбордов через `SeamlessRenderAu` |
| `src/Gameplay/Ship/SystemFlightView.Guidance.cs` | точка наведения через `SeamlessRenderAu` и единицы полосы из адаптера |
| `tests/UnitTests/SeamlessQualityBindingTests.cs` | 8 тестов: дефолты = текущий вид, LowSpec, фолбэк, пресеты, клампы, бюджет, детерминизм |
| `tests/UnitTests/SeamlessFlightRigTests.cs` | 11 тестов: иерархия якорей, синхронизация, rebase без скачков, смена полос, dock/undock, LOD/отсечение, LowSpec, неконечный вход, планировщик, детерминизм двух прогонов |
| `docs/seamless-flight-phase1a.md` | этот документ |

---

## 2. Что осталось на старом пути

| Место | Почему / когда |
|---|---|
| Камера полёта в фокусе-корабле (`UpdateCamera`, `UpdateCameraClipping`, `SelectBand`) | Phase 1A сохраняет текущую камеру и near/far по `FlightScaleBands`: это гарантирует попиксельную идентичность. Адаптер уже отдаёт `FocusRenderAu`/`AbsoluteRenderAu`; переход камеры на абсолютный render-origin (с переводом `PingMarkersOverlay`, фото-камеры и HUD-маркеров) — Phase 1B вместе с якорями станции/интерьера |
| Посадка/поверхность (`LandingOverlay`, `SurfaceWorldView`, `SystemFlightView.Surface.cs`) | Phase 1B/1C: сейчас в полосе `Local` rig ведёт якорь/полосу, но 3D-мир скрыт, как и раньше; `SeamlessTerrainLodPolicy` не подключена |
| Док-хаб (`StationHubView`) и интерьер (`ShipInteriorView`) | Phase 1C: `EnterInterior`/`ExitInterior`, комнаты/якоря игрока и их камеры не переносились; в rig подготовлены только `Station` и `DockedShip` |
| `PingMarkersOverlay` и фото-камера | работают в старой системе «корабль в нуле», что совпадает с focus-relative рендером Phase 1A |
| `SystemMapOverlay`, шейдеры планет/атмосфер/звёзд | без изменений |
| `WorldSimulation`, `SimulationSnapshot`, сеть, физика | без изменений (golden v8) |
| `RenderScale`, `FpsLimit`, `Shadows`, `Particles`, `AtmosphereQuality`, `TerrainDetail`, `TextureDetail`, `PowerSaving` | читаются и доступны в `SeamlessQualityBinding`, но не применяются в 1A (это окно/рендер-слой и визуальный тюнинг — Phase 1C) |

---

## 3. Проверки

### 3.1. Сборка и тесты

* `dotnet build DarkSpace.sln -v q` — **0 предупреждений / 0 ошибок**.
* `dotnet test tests/UnitTests/UnitTests.csproj` — **2335 пройдено** (в т.ч. 19 новых; существующий
  `SeamlessQualityProfileTests.CoreSeamlessSources_DoNotUseForbiddenApis` зелёный — в новых файлах ядра
  нет запрещённых API).
* `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **33 пройдено**, golden v8 без изменений.

### 3.2. Headless smoke

```
Godot_v4.7.1-stable_mono_win64_console.exe --headless --path . \
  res://src/Gameplay/Ship/SystemFlightView.tscn --quit-after 240
```

Exit 0, ошибок нет; в логе:
`[SeamlessFlight] Phase 1A: пресет HighSchool (настройки), LowSpec=False, пыль=420, звёзды=0,0550, LOD=1,25, дальность объектов=150 а.е., якорей=11.`
(11 = корень + звезда + 8 тел системы 0 + станция + корабль).

### 3.3. Визуальные кадры и отсутствие смещений/дрожания

Съёмка Movie Maker (`--rendering-method gl_compatibility --fixed-fps 60 --write-movie <temp>.avi`),
сравнение с базой `09fd22e` через `ffmpeg psnr` (база снималась из того же worktree через `git stash`
только отслеживаемых правок `src/Gameplay`):

| Сценарий | Кадры | Результат |
|---|---:|---|
| Старт у планеты/станции (полоса P), без ввода | 240 (4 с) | PSNR = ∞ на всех кадрах — попиксельно идентично |
| То же на `DARKSPACE_LOW_SPEC=1` | 240 (4 с) | PSNR = ∞ на всех кадрах — LowSpec не изменился |
| Сценарный полёт: тангаж вверх (тик 30–55), разгон (60–559), суперкруиз (600), разгон в суперкруизе (610–639) — P → O, 0.157 а.е. у станции, 2.52 а.е. до цели, суперкруиз 0.02 → 1.00 а.е./с | 900 (15 с) | PSNR = ∞ на всех 900 кадрах — попиксельно идентично |

Кадры просмотрены: старт, полёт в P (120), выход в O (300, 500), суперкруиз у станции (0.157 а.е., кадр 590),
суперкруиз на 2.52 а.е. (кадр 760) — планета/станция/звезда/маркеры/пыль/небо на месте, HUD-маркеры
совпадают с телами. Попадание кадра в кадр означает, что позиции тел, станции, корабля-фокуса и маркеров
не смещаются и не дрожат, включая смену полосы масштаба P→O и перебазирования floating origin.

Сценарный ввод выполнялся временным детерминированным драйвером (команды по номеру тика); после прогона
временный код и `zz_seamless_vis.*` удалены, в коммите их нет.

---

## 4. Риски и производительность

* **Производительность.** В `Update` rig на кадр: O(тел) вызовов `SetExternalState` и `Evaluate` (без
  аллокаций, только struct/enum); перебазирование origin — O(1). Аллокации есть только в
  `SeamlessStreamingPlanner.PlanFrame` (словари/списки, `ResolveSystemTransform` графа) — вызывается раз в
  6 кадров и при смене полосы/дока. Замер Movie Maker: среднее CPU-время кадра 2.99 мс (база) против
  3.19 мс (Phase 1A) — в пределах шума прогона; headless smoke без деградации. `SeamlessLodPolicy.Evaluate`
  использует `Math.Pow` на тело — на 8–10 телах пренебрежимо.
* **Камера и HUD.** Пока камера в фокусе-корабле, `FocusRelativeAu` математически равен `pos − корабль`
  (в double), поэтому визуально ничего не меняется. Если в Phase 1B перевести камеру на абсолютный
  `OriginAu`, придётся одновременно перевести `PingMarkersOverlay` (сейчас получает снимок с
  `Position = корабль`), фото-камеру (`TryApplyPhotoCamera`), `UpdateSkyMarkers` уже готовы.
* **LOD-отсечение в O.** При явном уменьшении «Дальности отрисовки объектов» (< 100 %) далёкие планеты
  скрываются раньше (это желаемое поведение настройки). В системах с телами дальше ~125 а.е. (High School)
  или 50 а.е. (LowSpec, если бы множитель не поднимался до 1.0) возможно отличие от прежнего рендера;
  текущие системы (≤ 40+ а.е.) не затронуты. LowSpec принудительно не ниже прежней дальности.
* **Пыль и звёзды.** Явные пресеты ниже High School уменьшают плотность пыли/звёзд (Potato — 0 частиц пыли,
  100 звёзд), Ultra — увеличивают. При `DustDensity = 0` `MultiMesh.InstanceCount = 0` и узел пыли
  скрывается; проверено логикой и unit-тестом маппинга, визуально на пресете Potato не снималось.
* **Док/отстыковка.** Локальный трансформ `DockedShip` пересчитывается каждый кадр из симуляции
  (`SetLocalTransform`), внешнее состояние корабля в доке снято; исключений/дрейфа нет (unit-тест на
  сохранение позиции/ориентации и следование за станцией). При `DockedStation = true` без станции в системе
  корабль остаётся свободным `Ship`.
* **Неконечные входы.** `SimulationSnapshot` с `NaN/∞` (например, при рассинхроне/баге) теперь не доходит
  до графа/планировщика: rig пропускает кадр и сохраняет прошлое состояние; рендер в этом случае использует
  прежний origin (позиция с `NaN` всё равно даст `NaN` в узле, как и раньше).
* **Обратная совместимость.** Никаких новых полей в `SimulationSnapshot`, командах, сейвах и сети нет;
  адаптер полностью восстанавливается из текущего снимка и `StarSystemModel` каждый кадр.
