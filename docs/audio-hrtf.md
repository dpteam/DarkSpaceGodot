# Dark Space — HRTF и физически достоверная физика звука в космосе

**Дата:** 2026-12-15
**Статус:** реализовано и покрыто unit-тестами (`HrtfSpatializerTests`, `AcousticEnvironmentTests`).
**Опора:** `ROADMAP.md` (волна 3: «HRTF и реалистичная физика звука в космосе»; «Следующие приоритеты» п. 4), `docs/audio-architecture.md`, `docs/audio-soundscape.md`, `docs/audio-implementation.md`, `AGENT.md` (процедурность, детерминизм, MVC).
**Файлы:**

- `src/Core/Audio/HrtfSpatializer.cs` — бинауральный HRTF-спатиализатор (чистый C#, без Godot и внешних HRTF-импульсов).
- `src/Core/Audio/AcousticEnvironment.cs` — модель среды и маршрутов распространения + применение тракта (ФНЧ/ФВЧ/резонанс/реверб).
- `src/Core/Audio/Filters.cs` — добавлен переиспользуемый `PeakingBiquad` (RBJ, double).
- `src/Audio/AudioDirector.cs` — пространственные API, кэш/пул, вакуумный микс плазменных SFX, HRTF для важных UI-сигналов и голосовых блипов.
- `tests/UnitTests/HrtfSpatializerTests.cs`, `tests/UnitTests/AcousticEnvironmentTests.cs`.

---

## 1. Зачем

В космосе **нет воздуха**: внешние механические звуки (взрывы, двигатели чужих кораблей, «рёв» плазмы) не могут дойти до пилота как звуковые волны. До кабины доходят только:

1. **структурные колебания корпуса** (двигатель, стыковка, попадания, скрипы) — они глухие, низкочастотные, с небольшим резонансом и «подводным» хвостом;
2. **радио/шина экипажа** — электромагнитный канал, вакуумом не глушится;
3. **бортовые системы и UI** (тревоги, пинги карты, захват цели, реплики в станционном хабе) — идут напрямую, должны оставаться разборчивыми.

При этом «глухота»/приглушение через обшивку — **не баг, а реалистичный эффект**, который нужно сохранять для внешних источников, но не распространять на важные бортовые сигналы, радио и внутренние источники. А внутри кабины/станции/атмосферы/под водой источники должны быть позиционированы бинаурально (HRTF), чтобы игрок слышал, откуда исходит звук (слева/справа, сверху/снизу, далеко/близко).

Всё процедурно и детерминированно: никаких внешних HRTF-файлов (SOFA/HRIR) и `System.Random`/`DateTime.Now`.

---

## 2. Физика вакуума и модель среды (`AcousticEnvironment`)

### 2.1. Типы

```csharp
public enum AcousticSpace { Vacuum, Cockpit, StationInterior, PlanetAtmosphere, Underwater }
public enum SoundRoute    { Airborne, HullStructural, Radio, Onboard }
```

`AcousticEnvironment.ForSpace(space)` возвращает неизменяемый пресет; `AcousticEnvironment.ForState(AudioState)` сопоставляет игровое состояние:

| `AudioState` | `AcousticSpace` | Комментарий |
|---|---|---|
| `Flight` / `None` | `Vacuum` | открытый космос |
| `Docked` | `StationInterior` | станция/док: воздух + реверберация |
| `Planet` | `PlanetAtmosphere` | открытая атмосфера |
| `Menu` | `PlanetAtmosphere` | «открытый воздух», меню не глушится вакуумом |
| `Underwater` | `Underwater` | вода: ФНЧ/ФВЧ, скорость 1480 м/с, гулкий реверб |

`AcousticEnvironment.Resolve(route, distanceMeters)` — чистая детерминированная функция, возвращает `AcousticTransmission`:

| Поле | Смысл |
|---|---|
| `Gain` | линейное усиление тракта (0 — звук не слышен; `IsAudible` — порог −80 дБ) |
| `LowPassHz` | срез ФНЧ (2 полюса), ≤ 0 — выключен |
| `HighPassHz` | срез ФВЧ (1 полюс), ≤ 0 — выключен |
| `ResonanceHz` / `ResonanceDb` | полосовой резонанс корпуса/среды |
| `ReverbWet` / `ReverbFeedback` / `ReverbDampingHz` | параметры реверберации Шрёдера |
| `SpeedOfSoundMps` | скорость звука (0 — мгновенно: радио, борт, структурный корпус) |

`PropagationDelaySeconds(distance)` = `distance / SpeedOfSoundMps` (0 в вакууме и для прямых маршрутов). `AcousticEnvironment.Apply(PcmBuffer, transmission)` рендерит тракт в новый буфер (то же число каналов/кадров), детерминированно, NaN-безопасно; `Gain = 0` → тишина; `Direct` → точная копия.

### 2.2. Таблица трактов

| Среда | Маршрут | Gain | LowPass | HighPass | Резонанс | Реверб (wet) | Скорость |
|---|---|---:|---|---|---|---:|---:|
| **Vacuum** | `Airborne` | **0** | — | — | — | — | 0 |
| **Vacuum** | `HullStructural` | 0.42 (−7.5 дБ) | **320 Гц** | 35 Гц | 190 Гц +3 дБ | 0.06 | 0 |
| Vacuum | `Radio` / `Onboard` | **1.0** | — | — | — | — | 0 |
| Cockpit | `Airborne` | 1.0 | — | — | — | 0.05 | 343 |
| Cockpit | `HullStructural` | 0.50 | 520 Гц | 35 Гц | 180 Гц +2.5 дБ | 0.05 | 0 |
| Cockpit | `Radio` / `Onboard` | 1.0 | — | — | — | — | 0 |
| StationInterior | `Airborne` | 1.0 | — | — | — | **0.16** | 343 |
| StationInterior | `HullStructural` | 0.35 | 380 Гц | 32 Гц | 170 Гц +3 дБ | 0.10 | 0 |
| StationInterior | `Radio` / `Onboard` | 1.0 | — | — | — | — | 0 |
| PlanetAtmosphere | `Airborne` | 1.0 | — | — | — | 0.03 | 343 |
| PlanetAtmosphere | `HullStructural` | 0.45 | 560 Гц | 35 Гц | 200 Гц +2 дБ | 0.04 | 343 |
| PlanetAtmosphere | `Radio` / `Onboard` | 1.0 | — | — | — | — | 0 |
| Underwater | `Airborne` | 0.85 | **800 Гц** | 70 Гц | — | 0.22 | **1480** |
| Underwater | `HullStructural` | 0.60 | 420 Гц | 35 Гц | 160 Гц +4 дБ | 0.15 | 1480 |
| Underwater | `Radio` / `Onboard` | 1.0 | — | — | — | — | 0 |

Ключевые инварианты (закреплены тестами):

- вакуум: `Airborne` неслышен (`Gain = 0`), `HullStructural` слышен, но лежит в диапазоне 200–600 Гц с резонансом; `Radio` и `Onboard` — `Gain = 1`, без фильтров/реверба/задержки;
- **радио и борт не глушатся вакуумом ни в одной среде/состоянии**;
- воздушные маршруты в не-вакууме — полный спектр (кроме воды: 800 Гц ФНЧ + 70 Гц ФВЧ);
- станция даёт самый заметный реверб среди «воздушных» сред.

---

## 3. HRTF-спатиализатор (`HrtfSpatializer`)

### 3.1. Соглашения

- **Азимут** `azimuthRad`: 0 — спереди, `+π/2` — справа, `−π/2` — слева, `π` — сзади; нормализуется в `[−π; π]`.
- **Элевация** `elevationRad`: 0 — горизонт, `+π/2` — сверху, `−π/2` — снизу.
- **Дистанция** `distance` в метрах, `refDistance` по умолчанию 1 м (на ней усиление 1).
- Фронт и тыл строго симметричны по L/R (`lateral = sin(az)·cos(el)`, малые значения < 1e-5 обнуляются, чтобы `sin(π)` во float не ломал симметрию).

### 3.2. Модель (всё процедурное)

1. **ITD (межушная задержка).** `lateral = sin(az)·cos(el)`;
   `delayL = 0.5·ITDmax·(1 + lateral)`, `delayR = 0.5·ITDmax·(1 − lateral)`, `ITDmax = 0.65 мс` (Вудворт-подобная оценка для головы). Дробная задержка — кубическая интерполяция Эрмита (Catmull-Rom), за пределами буфера — нули. Источник справа приходит в правое ухо раньше.
2. **Тень головы / ILD.** На затенённое ухо (`shadowL = max(0, lateral)·strength`, `shadowR = max(0, −lateral)·strength`):
   - два каскадных однополюсных ФНЧ с частотой среза, логарифмически интерполируемой от `HeadShadowMaxCutoffHz` (18 кГц / 0.49·fs) при `shadow = 0` до `HeadShadowMinCutoffHz` (1200 Гц) при `shadow = 1`;
   - гибридная полка `y = g·x + (1 − g)·LP2(x)`, `g = 0.4` при полной тени: на НЧ (150 Гц) ILD ≈ 0 дБ (физично), на ВЧ (5–6 кГц) — около −8 дБ и больше за счёт ФНЧ; при `shadow → 0` `g → 1`, фильтр плавно исчезает;
   - фазовая задержка ФНЧ добавляет к ITD на теневой стороне, не ломая знак.
3. **Pinna/элевация.** `e = sin(elevation)`:
   - пик ушной раковины: `3000 + 500·e` Гц, Q 1.6, +2 дБ·strength;
   - нижний гребень: `4300 + 1500·e` Гц, Q 2.5, глубина 2.0–4.5 дБ;
   - верхний гребень: `7000 + 2300·e` Гц, Q 3.0, глубина 3.5–6.5 дБ;
   - частоты клампятся `≤ 0.42·fs` (работает и на 22.05 кГц); при подъёме источника гребни уходят вверх — основной признак высоты. Реализовано через `PeakingBiquad` (RBJ, double, DF-II transposed).
4. **Дистанция и воздух.** `gain = clamp(ref / max(dist, ref·0.1), 0, 2)` (1/r, ближняя зона ограничена +6 дБ). При `dist > ref` включается однополюсный ФНЧ воздушного поглощения: `cutoff = 0.45·fs·exp(−0.12·scale·(dist/ref − 1))`, но не ниже 1.5 кГц (чуть утрировано для читаемости в игре).
5. **Сохранение уровня/пиков.** Если после фильтров пик превышает входной более чем на `PreservePeakTolerance` (1%), оба канала масштабируются к входному пику; затем применяется дистанционный gain и жёсткий потолок `PeakCeiling` (0.98). Нечисловые сэмплы → 0; NaN/∞ параметры → дефолты; `az/elev` нормализуются; `distance ≤ 0` → ближний предел; `refDistance ≤ 0/NaN` → 1. Вход не мутируется, буферы любой длины (0, 1, 2, …), стерео-вход микшируется в моно.

### 3.3. Настройки и пресеты

```csharp
var hrtf = new HrtfSpatializer(HrtfSettings.Headphones); // или Speakers / LowSpec / Bypass
PcmBuffer stereo = hrtf.Spatialize(mono, azimuthRad, elevationRad, distance, refDistance = 1f);
hrtf.SpatializeInto(mono, azimuthRad, elevationRad, distance, leftArray, rightArray, refDistance = 1f);
HrtfParams p = HrtfSpatializer.Compute(az, el, dist, refDist, settings, sampleRate); // чистая функция для тестов/отладки
```

`HrtfSettings` — неизменяемые `init`-свойства: `Enabled`, `Strength` (0..1), `MaxItdMs` (0.65), `HeadShadowMinCutoffHz` (1200), `HeadShadowMaxCutoffHz` (18000), `ShadowGainMin` (0.4), `PinnaStrength`, `AirAbsorptionScale`, `NearFieldMaxGain` (2), `MinDistanceFactor` (0.1), `PeakCeiling` (0.98), `PreservePeakTolerance` (0.01).

Пресеты:

- `Headphones` — полная сила HRTF (по умолчанию);
- `Speakers` — `Strength = 0.65`, `PinnaStrength = 0.6`, `MaxItdMs = 0.55` (мягче, чтобы стерео-база не разваливалась на колонках);
- `LowSpec` — `Strength = 0.75`, `PinnaStrength = 0.65`, `MaxItdMs = 0.6` (выбирается в `AudioDirector` при `PlatformProfile.LowSpec`);
- `Bypass` — dual-mono без фильтров и затухания (`Enabled = false` или `Strength = 0`).

`Compute` возвращает `HrtfParams` (az/el/lateral, ITD обоих ушей, тени, срезы, gain, air-cutoff, частоты/глубины pinna, effective strength) — детерминирован и NaN-безопасен.

---

## 4. Интеграция в `AudioDirector`

### 4.1. Новые API (статический null-safe фасад)

```csharp
// HRTF-пространственные вызовы (шина UI / Space), кэшируются по квантованным параметрам
AudioDirector.PlayUiSpatial(UiCue cue, float azimuthRad, float elevationRad, float distance, float volumeOffsetDb = 0f);
AudioDirector.PlayVoiceSpatial(VoiceBlipKind kind, int variant, float azimuthRad, float elevationRad, float distance, float volumeDb = -8f);
AudioDirector.PlaySfxSpatial(SfxCue cue, float azimuthRad, float elevationRad, float distance, float volumeDb = 0f, float pitchScale = 1f);
```

- `PlayUiSpatial` и `PlayVoiceSpatial` идут маршрутом `SoundRoute.Onboard` (шина `UI`, **не глушатся вакуумом**), `PlaySfxSpatial` — `HullStructural` в вакууме и `Airborne` в остальных средах (шина `Space`, +4 дБ как у `PlaySfx`).
- Кэш `Dictionary<SpatialCacheKey, AudioStreamWav>`: ключ — `clipId`, квантованные индексы азимута (шаг 0.2 рад, ±16), элевации (0.2 рад, ±8), дистанции (0.25 м, 0..16 м; больше 16 м клампится), среда и маршрут. При переполнении (96 потоков) кэш очищается. NaN/∞ параметры позиции трактуются как 0 (центр/спереди). Первый вызов для новых параметров декодирует уже сбакенный клип (`PcmEncoder.Decode16Le`), прогоняет через среду (если маршрут не прямой) и `HrtfSpatializer`, кодирует обратно в 16-bit stereo `AudioStreamWav`; повторные — только достают поток из кэша.
- Пул `SpatialVoice0..5` (стерео-плееры `AudioStreamPlayer`, шина по умолчанию `UI`), участвует в `StopAll` и общей диагностике. Звук встроен в стерео-буфер, поэтому движку не нужны `AudioStreamPlayer3D`/HRTF-шина.

### 4.2. Естественные точки в существующих путях

- `PlayUi`: важные бортовые сигналы автоматически идут через HRTF-пресет (`TryGetUiSpatialPreset`):
  - `MapPing` — левая консоль (`az −0.45, el −0.10, dist 1.0`);
  - `TargetLock` — правая консоль (`az +0.30, el +0.05, dist 1.0`);
  - `FuelWarning` — центр-верх (`el +0.15`);
  - `ScannerContact` — детерминированный разброс `az ∈ [−0.5; 0.5]` из `_uiRng`;
  - `DockingComplete` — стыковочный узел (`az −0.2, el −0.15, dist 1.25`).
  Остальные UI-кью остаются в обычном 6-голосом пуле (dual-mono, шина `UI`). Джиттер высоты/громкости и анти-спам сохраняются.
- `PlayVoiceBlip` (диалоги NPC в хабе): теперь проигрывается через HRTF с детерминированным разбросом `az ∈ [−0.5; 0.5]` (`_voiceRng`), центр/слева/справа — без изменения сигнатуры. `PlayVoiceSpatial` позволяет задать точную позицию.
- **Вакуумный микс `PlaySfx`/`PlayOneShot("plasma_*")`/планировщик:** `GetSpaceEventStreamForMix` в `AcousticSpace.Vacuum` возвращает hull-обработанный поток (`AcousticEnvironment.Vacuum.Resolve(HullStructural)`: ФНЧ 320 Гц, HP 35 Гц, резонанс 190 Гц +3 дБ, gain 0.42, лёгкий реверб), в `Docked`/`Planet`/`Menu`/`Underwater` — обычный (с ревербом среды). Hull-варианты кэшируются в `_hullSpaceEvents[3,5]` и считаются один раз из уже сбакенного 16-bit потока. `Space`-эмбиент-луп и кабина/двигатель не тронуты.
- `SetState`: среда вычисляется из `AudioState` через `AcousticEnvironment.ForState` (см. таблицу §2.1).

> Решение по важным сигналам: `MapPing`, `TargetLock`, тревоги (`FuelWarning`, `Error`, `Denied`), `ScannerContact` и `DockingComplete` — бортовые, поэтому **не** прогоняются через hull-ФНЧ в вакууме (иначе они стали бы неразборчивыми, что противоречит требованию). Через hull-фильтр идут внешние/космические SFX (`Plasma*`). Если понадобится отдельный «аварийный внешний» сигнал через корпус — используйте `PlaySfxSpatial` (маршрут выбирается по состоянию) или `AcousticEnvironment.Apply`.

### 4.3. Примеры вызова из геймплея

```csharp
// Пинг цели справа-спереди на 2 м:
AudioDirector.PlayUiSpatial(UiCue.MapPing, +0.6f, 0.1f, 2.0f, -3f);
// Реплика NPC слева на станции:
AudioDirector.PlayVoiceSpatial(VoiceBlipKind.Human, variant: 1, -0.4f, 0f, 1.2f);
// Внешний плазменный всплеск в вакууме: hull-фильтр + HRTF:
AudioDirector.PlaySfxSpatial(SfxCue.PlasmaChorus, 0f, 0f, 3f);
```

---

## 5. Тесты

`tests/UnitTests/HrtfSpatializerTests.cs` (13 фактов/теорий): детерминизм и неизменность входа; симметрия L/R для фронта и тыла; знак/величина ITD (`Compute` и кросс-корреляция сигнала — правый канал опережает левый для источника справа, зеркально для слева); ILD ВЧ (≥ 1.8× по разности для 4–6 кГц) при сбалансированных НЧ (150 Гц); сдвиг pinna-гребней по элевации и отличие спектра; дистанционное затухание 1/r, ближняя зона (+6 дБ), воздушный rolloff ВЧ; непрерывность при движении источника (≤ 12% относительной разницы на 0.02 рад), отсутствие кликов (`MaxStep`), нулевой старт; лимиты пика (≤ 0.98, ≤ входного пика +1%), RMS, DC < 0.005, санитизация NaN/∞; любые длины (0, 1, 2, 17, 999) и стерео-вход; Bypass/Strength=0 = dual-mono; пресеты Speakers/LowSpec детерминированы; `Compute` устойчив к NaN/∞; `SpatializeInto` переиспользует массивы и валидирует аргументы.

`tests/UnitTests/AcousticEnvironmentTests.cs` (13 фактов/теорий): физические константы и задержки распространения; вакуум — `Airborne` = 0, `Radio`/`Onboard` = 1 без фильтров, `HullStructural` в 200–600 Гц с резонансом и gain; радио/борт не глушатся ни в одной из 5 сред; не-вакуумные воздушные тракты полноспектральные, реверб станции > кабины > планеты, вода 800/70 Гц и 1480 м/с; hull-маршрут всегда ФНЧ 200–600 Гц и монотонен по срезу (вакуум < станция < кабина < планета); `ForState` (Flight/None → Vacuum, Docked → Station, Planet → PlanetAtmosphere, Underwater → Underwater, Menu — не вакуум); детерминизм `Resolve`; `Apply`: `Direct` — тождество, `Silent`/`Airborne` в вакууме — тишина, hull сохраняет НЧ и душит ВЧ (ВЧ < 15%, НЧ > 25%), под водой ВЧ < 60%, реверб станции даёт затухающий хвост после импульса; стерео/пустой буфер/NaN-сэмплы и экстремальные параметры; `ArgumentNullException` на null.

---

## 6. Ограничения и что дальше

Текущая модель — компактная геометрическая аппроксимация (ITD + тень головы + 3 pinna-фильтра + 1/r + воздух), а не измерительная HRIR-база:

- Нет явного front/back-признака (кроме элевационных гребней), возможна фронт/тыл-путаница — как и у реального слуха без поворота головы;
- один набор pinna-параметров для обоих ушей (симметричная голова), без torso/shoulder-отражений;
- стерео-входы микшируются в моно перед HRTF; реверб в `Apply` обрезается по длине буфера (без хвоста за пределами);
- `AcousticEnvironment.Resolve` пока не учитывает дистанцию (параметр оставлен для окклюзии/поглощения в будущем).

Дальше:

1. **3D-позиции источников:** прокинуть мировые координаты (корабль/камера/слушатель) в `AudioDirector` и считать `azimuth/elevation/distance` из относительного вектора (например, `PlayUiSpatial`/`PlaySfxSpatial` из `SystemFlightView`/`StationHubController` для пингов, NPC, шагов, техники, фауны, боя);
2. **Настройки «наушники/колонки» и HRTF вкл/выкл** в `GameSettings`/`SettingsPanel` (сейчас пресет выбирается по `PlatformProfile.LowSpec`, переключатель не выведен в UI);
3. **Godot-интеграция:** при необходимости — `AudioStreamPlayer3D`/`AudioListener3D` или HRTF-шина движка для настоящего 3D-микса, но с сохранением детерминированного Core-DSP как источника истины и офлайн-тестов;
4. **PTT/UDP-радио:** голосовые пакеты экипажа через `SoundRoute.Radio` (без вакуумного фильтра), с jitter-буфером/потерями и отдельной шиной `Comms`, плюс «радио-шум» для дальних NPC;
5. **Более богатая акустика:** окклюзия/поглощение по дистанции в `Resolve`, Doppler для движущихся источников, свёрточный/более длинный реверб станции/пещер, torso-фильтр, настраиваемые процедурные HRIR-таблицы для слабых устройств (LowSpec).
