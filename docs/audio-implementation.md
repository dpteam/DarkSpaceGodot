# Dark Space — реализация процедурного звука (S1 + S2 + настройки)

**Дата:** 2026-12-15
**Статус:** реализовано и проверено (сборка, 31 unit-тест аудио, 727 unit-тестов всего, headless/windowed/movie smoke).
**Опора:** `AGENT.md`, `docs/audio-architecture.md`, `docs/audio-soundscape.md`, `docs/audio-integration.md`, `project.godot`, `WarpOverlay.cs`, `MainMenu.cs`, `SettingsPanel.cs/.tscn`.
**Главный принцип:** весь звук синтезируется в C# в рантайме (16-bit PCM в памяти), внешних аудиофайлов и записей NASA нет; случайность — только `DeterministicRandom`/`SeedHelper`.

---

## 1. Что реализовано

### 1.1. Слои

| Слой | Путь | Назначение |
|---|---|---|
| Чистое DSP-ядро | `src/Core/Audio/**` (namespace `DarkSpace.Core.Audio`, без Godot) | осцилляторы, шум, огибающие, фильтры, эффекты, склейка лупов, PCM-кодер, рецепты, `GameSettings` + `AudioMixMath`; виден xUnit-тестам (`tests/UnitTests` ссылается только на `DarkSpace.Core`) |
| Godot-обёртка | `src/Audio/AudioDirector.cs`, `AudioDirector.tscn`, `AudioDiagnostics.cs` (namespace `DarkSpace.Audio`) | autoload `/root/AudioDirector`: шины, пулы плееров, банк `AudioStreamWav`, фоновый бейк, эмбиент, портал, настройки, дакинг |
| Настройки | `src/Core/Audio/GameSettings.cs`, `src/UI/Menus/SettingsStore.cs` | модель + культурно-независимый JSON, `user://settings.json`, дебаунс 0.35 с, атомарная запись |
| UI настроек | `src/UI/Menus/SettingsPanel.cs/.tscn`, `src/UI/Menus/MainMenu.cs` | панель 600×330 в две колонки («ЗВУК» / «ИНТЕРФЕЙС И ВИД»), живое применение, сохранение, звуки меню, эмбиент меню |
| Хуки перехода | `src/UI/Overlays/WarpOverlay.cs` | аддитивные C#-события фаз + флаг `aborted` у `Release` |

`project.godot`: в `[autoload]` добавлен `AudioDirector="*res://src/Audio/AudioDirector.tscn"` после `WarpOverlay`; секция `[audio]` не добавлялась (дефолт Godot 44100 Гц, `output_latency=15` мс устраивает; см. §5).

### 1.2. Файлы `src/Core/Audio/`

- `PcmBuffer.cs` — float-буфер (моно/стерео), метрики `Peak/Rms/ChannelRms/WindowRms/DcOffset/MaxStep`.
- `PcmEncoder.cs` — квантование/кодирование 16-bit signed LE (NaN→0, кламп, округление), декодер для тестов.
- `PcmWavWriter.cs` — RIFF/WAVE только для отладочных дампов/тестов.
- `Oscillators.cs` — sine/triangle/saw/square с PolyBLEP, FM, квантование частоты к целому числу циклов лупа.
- `FastMath.cs` — детерминированная таблица синуса (4096 отсчётов + линейная интерполяция) для тяжёлых рецептов.
- `NoiseGenerator.cs` — white/pink (Келлет, 3 полюса, пересчёт от 44.1 кГц)/brown/sample-and-hold на `DeterministicRandom`.
- `Envelopes.cs` — `Smooth01`, `Hann`, `ExpDecay`, `ExpGlide`, `AdsrHold`, `Adsrr`, `EdgeFade`.
- `Filters.cs` — TPT SVF (`Process`, `Prepare`/`ProcessPrecomputed` для блочной модуляции среза), one-pole LP/HP, `DcBlocker`, `PeakingBiquad` (RBJ, double — pinna-гребни HRTF и резонанс корпуса).
- `HrtfSpatializer.cs` — процедурный бинауральный HRTF (ITD 0–0.65 мс, тень головы/ILD, pinna/элевация, 1/r + воздух, лимит пика), `HrtfSettings`/`HrtfParams`; см. `docs/audio-hrtf.md`.
- `AcousticEnvironment.cs` — среды `Vacuum/Cockpit/StationInterior/PlanetAtmosphere/Underwater`, маршруты `Airborne/HullStructural/Radio/Onboard`, `AcousticTransmission`, `Apply` (ФНЧ/ФВЧ/резонанс/реверб) и вакуумный hull-фильтр 320 Гц; см. `docs/audio-hrtf.md`.
- `Effects.cs` — `tanh`-насыщение, `BitCrusher` (квантование + hold), `FeedbackDelay` с ФНЧ в петле, `SchroederReverb` (4 комба + 2 всепроходных), равномощная панорама.
- `PcmOps.cs` — усиление, нормализация peak/RMS/RMS с потолком пика, удаление DC (средним и блокером 20 Гц), LP/HP, насыщение, `SoftLimitInPlace`, биткраш, микширование/панорама/кроссфейд.
- `LoopTools.cs` — `MakeSeamless` (равномощный кроссфейд хвоста в начало), `FoldTail` (свёртка хвостов), `SeamDiscontinuity`.
- `AudioTypes.cs` — `AudioBusId`, `AudioGroup`, `UiCue`, `SfxCue`, `AudioState`.
- `AudioMixMath.cs` — `LinearToDb`/`DbToLinear` с полом −80 дБ, `EffectiveDb = Trim + LinearToDb(user) + duck`, `IsBusSilent`, `GroupOf`, `TrimDb`, дефолты громкости.
- `GameSettings.cs` — настройки + `ToJson`/`TryFromJson` (camelCase, инвариантная культура, клампы, NaN→дефолт).
- `AudioSeeds.cs` — корневые сиды (`UiRoot = 0x5549_0001`, `MenuRoot`, `PortalRoot`, `SpaceRoot`, `FlightRoot`) и соли (`SeedHelper.Combine`).
- `UiSynth.cs`, `MenuSynth.cs`, `PortalSynth.cs`, `SpaceSynth.cs`, `FlightSynth.cs`, `AudioBank.cs` — рецепты и единая точка входа.

### 1.3. Рецепты и форматы

| ID | Формат | Длительность | Цель / факт | Особенности |
|---|---|---:|---|---|
| `ui_hover` | 22050 mono | 0.035 с | пик −20 dBFS | 1900/2850 Гц + BP-шум → Crush(8,2) → LP 8k |
| `ui_click` | 22050 mono | 0.06 с | пик −12 | tri 620→560 + sine 1240 + HP-клик |
| `ui_confirm` | 22050 mono | 0.14 с | пик −10 | sq C5→G5, LP 3.2k, reverb 0.25 |
| `ui_back` | 22050 mono | 0.12 с | пик −13 | tri 587→392, LP 2.4k + BP-шум |
| `ui_denied` | 22050 mono | 0.22 с | пик −10 | 2 импульса saw 110+116.54 Гц, −30 центов к концу, Crush(8,2) |
| `ui_error` | 22050 mono | 0.32 с | пик −8 | 3 импульса sq 240→180 + HP-шум, Crush(8,2) |
| `ui_type` (4 варианта) | 22050 mono | 0.028 с | пик −22 | BP(2.2–4.0k) + sine {1050,1250,1480,1700} |
| `ui_panel_open/close` | 22050 mono | 0.18 / 0.16 с | пик −15 / −16 | свип BP + тон + «дегаусс»-тук |
| `ui_toggle_on/off` | 22050 mono | 0.075 с | пик −15 / −16 | sq 660↔990 |
| `ui_slider` | 22050 mono | 0.03 с | пик −20 | sine 1500 + BP-шум |
| `ui_map_ping` | 22050 mono | 0.90 с | пик −14 | FM-колокол 1175 Гц r=2, дилей 0.19 с, reverb |
| `ui_target_lock` | 22050 mono | 0.18 с | пик −11 | 2 бипа sq 1046.5 + свип 1568→1760 |
| `menu_ambience` | 44100 stereo | 48 с, луп | RMS −25.5, пик −12.0, шов 0.0033 | саб D1, 5 нот (2 расстроенные PolyBLEP-пилы + синус → SVF LP с LFO), pink-дымка (кроссфейд 2 с), 6 шиммер-партиалов, 12 FM-пингов по кругу, 3 «радио-вздоха»; все частоты/LFO кратны целому числу циклов |
| `menu_preview` | 44100 stereo | 8 с, луп | RMS −25.05, пик −12.0, шов 0.0036 | короткая версия того же рецепта для быстрого старта меню |
| `portal_absorb` | 44100 stereo | 0.35 с (масштабируется) | пик −6.0, RMS −20.3 | райзер BP 180→4500 Гц, suction brown LP 90→1400, саб 42→78 Гц, 4 пилы swirl с вращающейся панорамой, пуассоновская FM-искра, «схлопывание»; tanh 1.2 → HP → peak −6 |
| `portal_hold` | 44100 stereo | 2.0 с, луп | RMS −14.02, пик −2.5, шов 0.0578 (естественный шаг) | саб-дрон парами (биения 0.5 Гц, SVF LP 220 с прогревом), хоровой шиммер (6 синусов, вибрато/AM целыми циклами), воздух (HP 3k→LP 9k, кроссфейд 0.4 с), 16 шагов «Менгер-искры» |
| `portal_impact` | 44100 stereo | 1.0 с | пик −4.5 | саб-бум 72→42 Гц + шумовой всплеск BP 3000→400 + реверб-хвост, квадратичный fade |
| `portal_release` | 44100 stereo | 0.35 + 1.6 с хвоста | пик −5.0, RMS −21.8, последние 50 мс −132 dBFS | wash BP 4800→240, бум 60→34 + brown LP 140, хоровой спуск D5/A5/D6/F6, затухающая искра, FM-колокол «Прибытие» на u=0.55; общий реверб-посыл; квадратичный fade 0.7 с |
| `space_ambience` | 44100 stereo | 48 с, луп | RMS −44.94, пик −30.2, шов 0.0007, корреляция L/R > 0.75 | plasma wash (pink→BP 130→LP 420, corr 0.85), hiss (BP 620 Q2.5), саб 32 Гц, 4 «гелиосферных тона» 1.2 с (Ханн, 280–420 Гц); кроссфейд 3 с |
| `plasma_whistler` (5 вариантов) | 44100 stereo | 0.5–0.8 с | пик −24 | f(t)=fmax·(τ/(t+τ))², атака 4 мс, hiss BP(f(t))/0.15, reverb 0.15, Crush(10,1), pan ±0.6 |
| `plasma_chorus` (5 вариантов) | 44100 stereo | 0.5–1.4 с | пик −24 | 3–7 восходящих чирпов 45–110 мс (450–1300 Гц ×1.3–1.8), подложка BP 700–1800 −10 дБ, reverb 0.2 |
| `plasma_crackle` (5 вариантов) | 44100 stereo | 0.25–0.8 с | пик −24 | пуассоновские импульсы λ0·hann, BP 1.4–3.6 кГц Q3, 1–2 «скрипа» 2.2 кГц, Crush(8,2) |
| `ui_fuelwarning` | 22050 mono | 0.25 с | пик −15 | 2 ноты малой терции вниз 523.25→440 Гц (triangle, Crush(8,2)), пауза 0.05 с; играет на `fuel-low` |
| `ui_scannercontact` | 22050 mono | 0.09 с | пик −21 | короткий FM-колокольчик 1568 Гц, I 0.8→0; новый контакт в радиусе сканера |
| `ui_dockingcomplete` | 22050 mono | 0.37 с | пик −12 | удар корпуса 105 Гц + шумовой latch (BP 1.8 кГц), затем квинта 392 Гц (triangle+sine), ADSR; переход в док |
| `cockpit_hum` | 32000 stereo | 8 с, луп | RMS −34.0, пик −25.9, шов 0.0001 | электросеть 55/110/165/220 Гц парами (биения 0.125–0.25 Гц), вентиляция pink→LP 320 (кроссфейд 0.8 с), корпус brown→LP 60, ~3 реле-тика; `SoftLimit` по крест-фактору |
| `engine_thrust` (1.0) | 32000 stereo | 4 с, луп | якоря 0.25/0.6/1.0: RMS −30/−23/−16, пики ≤ −6, швы < 0.03 | brown→LP 92–160 Гц, тон 42+34·t, PolyBLEP-пила 38+42·t→LP(2.4f)+tanh, pink→BP 140+520·t; подключён к `AudioDirector.SetEngineState` в полёте |

Диапазоны/длительности/уровни закреплены тестами (`AudioRecipeTests`); пики всех буферов ≤ −2.5 dBFS (ни один не достигает −1 dBFS).

---

## 2. `AudioDirector` (autoload `/root/AudioDirector`)

### 2.1. Шины и громкости

Шины создаются кодом в `_Ready` (идемпотентно, без `.tres`):

```
Master (индекс 0, AudioEffectHardLimiter: CeilingDb −1.0, PreGainDb 0, Release 0.1)
 ├─ Menu, UI, Portal, Flight, Space, Biome, Fauna, Combat  (send → Master)
```

| Группа (ползунок) | Шины | Дефолт | Трим |
|---|---|---:|---:|
| Общая громкость | Master | 85% | 0 дБ |
| Музыка / меню | Menu | 65% | −1 дБ |
| Эмбиент | Space, Biome, Fauna | 70% | 0 / −1 / −2 дБ |
| Эффекты | Portal, Flight, Combat | 85% | 0 / −1 / −1 дБ |
| Интерфейс | UI | 80% | 0 дБ |

Формула: `EffectiveDb = Trim + 20·log10(user) + duck` (пол −80 дБ); при `user ≤ 0.0001` — `SetBusMute`. `Muted` глушит `Master`. UI-шина не дакается никогда.
Дакинг портала: на старте absorb `Menu/Space/Biome/Fauna` → −12 дБ, `Flight` → −10 дБ (атака 70 мс); в начале release цели возвращаются к 0 (release 800 мс); `Stop()`/cancel снимает дакинг немедленно. Проверено: Menu −4.74 → −16.74 → −4.74 дБ.

### 2.2. Банк и фоновый бейк

- **Синхронно на старте** (`_Ready`): 15 UI-клипов (11 кью + 4 варианта `Type`) — в замерах Godot 37–39 мс (< 100 мс). `ui_map_ping`/`ui_target_lock` и плазменные события бейкаются лениво при первом обращении.
- **Фоном (`Task.Run` → `ConcurrentQueue` → `_Process`)**: все 4 стема портала (запускаются сразу в `_Ready`), `menu_preview` (8 с) и `menu_ambience` (48 с), `space_ambience` (48 с), `cockpit_hum`, `engine_thrust`, 15 плазменных событий (при первом включении космоса).
- **Гарантия готовности портала:** `HandlePortalAbsorb/Peak/Release` вызывают `EnsurePortalClipsSync()`: если фоновый бейк ещё не завершён, недостающие стемы досчитываются синхронно (портал никогда не «немеет»).
- **Превью меню:** пока 48-секундный луп считается в фоне, через ~0.6 с (Debug standalone) / ~1.8 с (Godot Debug под ANGLE) запускается 8-секундный `menu_preview` того же тембра; по готовности полного лупа — равномощный кроссфейд 1.5 с. Время замеров: полный `menu_ambience` — 0.94 с Release / 3.5–3.7 с Debug standalone / до ~9 с в Godot Debug+ANGLE; `space_ambience` — 0.42 с Release / 1.58 с Debug; портал — 186 мс Release (absorb 36 + hold 63 + impact 20 + release 67), 269 мс Debug.
- Формат `AudioStreamWav`: `Format16Bits`, `MixRate` буфера, `Stereo`, `Data = PcmEncoder.Encode16Le`, для лупов `LoopMode = Forward`, `LoopBegin = 0`, `LoopEnd = Frames`.

### 2.3. Публичный статический фасад (null-safe, no-op без autoload/в headless)

```csharp
// UI / SFX
AudioDirector.PlayUi(UiCue cue, float volumeOffsetDb = 0f);
AudioDirector.PlayUiSpatial(UiCue cue, float azimuthRad, float elevationRad, float distance, float volumeOffsetDb = 0f);
AudioDirector.PlayVoiceSpatial(VoiceBlipKind kind, int variant, float azimuthRad, float elevationRad, float distance, float volumeDb = -8f);
AudioDirector.PlaySfxSpatial(SfxCue cue, float azimuthRad, float elevationRad, float distance, float volumeDb = 0f, float pitchScale = 1f);
AudioDirector.PlaySfx(SfxCue cue, float volumeDb = 0f, float pitchScale = 1f);
AudioDirector.PlayOneShot(string clipId, float volumeDb = 0f, float pitchScale = 1f);
//   clipId: "ui_*", "plasma_whistler|chorus|crackle", "portal_absorb|impact|release"
// Портал
AudioDirector.PlayPortalAbsorb(float absorbSeconds = 0.35f);
AudioDirector.PlayPortalReachPeak();
AudioDirector.PlayPortalBeginRelease(float releaseSeconds = 0.35f, bool aborted = false);
AudioDirector.PlayPortalEnd();
AudioDirector.PlayPortalCancel();
// Эмбиент / состояния
AudioDirector.SetMenuAmbience(bool enabled, ulong seed = 0, float fadeSeconds = 1f);
AudioDirector.SetSpaceAmbience(bool enabled, ulong seed = 0, float fadeSeconds = 1.5f);
AudioDirector.SetEngineState(float thrust01, float speed01, bool supercruise, bool boost = false);
AudioDirector.SetState(AudioState state, ulong seed = 0, float fadeSeconds = -1f);
// Громкость / настройки
AudioDirector.SetBusGroupVolume(AudioGroup group, float linear01, bool save = true); // синоним SetGroupVolume
AudioDirector.GetGroupVolume(AudioGroup group);
AudioDirector.SetMasterVolume(float linear01, bool save = true);
AudioDirector.SetMuted(bool muted, bool save = true);
AudioDirector.SetSpacePlasma(bool enabled, bool save = true);
AudioDirector.RefreshFromSettings();  AudioDirector.FlushSettings();  AudioDirector.StopAll(float fadeSeconds = 0f);
AudioDirector.GetCurrentDiagnostics(); // AudioDiagnostics? (driver, mix, device, latency, active players, bank bytes, bake ms, ...)
```

Экземпляр (`AudioDirector.Instance`): `IsAvailable`, `State`, `Settings`, `GetDiagnostics()`.

Особенности поведения:
- `PlayUi`: 6-голосый пул на шине `UI`, джиттер высоты (hover ±40 центов, click ±25, back ±20, toggle/slider ±15–20, panel ±10) и громкости ±1.5 дБ из `DeterministicRandom(0x5549_0001 ^ 0xA0D10)`; анти-спам hover 30 мс, type 35 мс, slider 30 мс.
- `PlaySfx`/`PlayOneShot` для плазмы идут на шину `Space` с +4 дБ (буфер −24 dBFS → эффективно ~−24.5 dBFS по пику с учётом Ambience 70% и Master 85% — тихо, но слышно в тишине).
- Планировщик космических событий: при `SetSpaceAmbience(true)` детерминированный `DeterministicRandom(Combine(seed, "audio.space.scheduler", 0))`: первое событие через 4–9 с, далее каждые 8–22 с; веса вистлер 0.40 / хор 0.25 / треск 0.35; вариант 0..4; отключается тумблером `SpacePlasma`.
- `SetEngineState` сохраняет значения и после фонового бейка кабины/двигателя управляет `EngineLoop` (`GainMultiplier = thrust`, `PitchScale = 0.85 + 0.35·thrust`), `CockpitLoop` играет на `Flight`. `SetState(Flight/Docked)` включает `SpaceLoop` + кабину + двигатель; `Planet/Underwater` — кабину/двигатель без космоса; `Menu` — только эмбиент меню; `None` — гасит всё.
- `StopAll(fade)`: останавливает UI/SFX, гасит лупы и портал (при `fade=0` — мгновенно, 20–40 мс для каналов).
- **HRTF и вакуум (см. `docs/audio-hrtf.md`):** `MapPing/TargetLock/FuelWarning/ScannerContact/DockingComplete` в `PlayUi` и голосовые блипы `PlayVoiceBlip` идут через процедурный `HrtfSpatializer` (кэш по квантованным az/el/dist + пул `SpatialVoice0..5`, шина `UI`, бортовой маршрут `Onboard` — вакуум не глушит). Космические `Plasma*` (`PlaySfx`/`PlayOneShot`/планировщик) в `AudioState.Flight`/`None` (вакуум) проходят через hull-тракт `AcousticEnvironment` (ФНЧ 320 Гц, HP 35 Гц, резонанс 190 Гц +3 дБ, gain 0.42, лёгкий реверб; кэш `_hullSpaceEvents`), в `Docked`/`Planet`/`Menu`/`Underwater` — обычный тракт среды. `PlayUiSpatial`/`PlayVoiceSpatial`/`PlaySfxSpatial` — публичные HRTF-вызовы; пресет HRTF выбирается по `PlatformProfile.LowSpec` (`LowSpec` иначе `Headphones`).

### 2.4. События `WarpOverlay` и синхронизация портала

В `WarpOverlay` добавлены аддитивные публичные C#-события (API и тайминги не изменились):

```csharp
public event Action<float, float>? TransitionStarted;   // absorbSeconds, releaseSeconds
public event Action? PeakReached;                       // до onPeak/onOpaque, даже при hold == 0
public event Action<float, bool>? ReleaseStarted;       // releaseSeconds, aborted
public event Action? TransitionCompleted;               // после ResetPlayback, до onComplete
public event Action? TransitionStopped;                 // Stop() из активной фазы
public void Release(float seconds = DefaultRelease, Action? onComplete = null, bool aborted = false);
```

Точки эмиссии: `StartAbsorbPhase` → `TransitionStarted`; переход `Absorbing → Holding` → `PeakReached` перед `onPeak/onOpaque`; `BeginReleasePhase(aborted)` → `ReleaseStarted`; завершение `Releasing` → `ResetPlayback()` → `TransitionCompleted` → `onComplete`; `Stop()` (если не Idle) → `ResetPlayback()` → `TransitionStopped`. `BeginReleasePhase` из `Holding` вызывается с `aborted = false`.

`AudioDirector` подписывается на события `/root/WarpOverlay` в `_Ready` (и отписывается в `_ExitTree`):
`TransitionStarted` → `PlayPortalAbsorb` (дакинг + absorb; `PitchScale = 0.35/A` при нестандартной длительности); `PeakReached` → `PlayPortalReachPeak` (impact + hold-луп); `ReleaseStarted` → `PlayPortalBeginRelease` (гашение hold за 40 мс, release-стем; при `aborted` — без бум-стема, мягкое гашение за 40 мс, возврат дакинга); `TransitionCompleted` → `PlayPortalEnd`; `TransitionStopped` → `PlayPortalCancel` (fade 40 мс, немедленное снятие дакинга).

`MainMenu.ContinueAsync` при ошибке загрузки вызывает `_warp.Release(0.2f, aborted: true)` и `AudioDirector.PlayUi(UiCue.Denied, -3f)`.

---

## 3. Настройки и панель

### 3.1. Файл `user://settings.json` (`%APPDATA%\Godot\app_userdata\Dark Space\settings.json`)

```json
{
  "spinEnabled": true,
  "starsEnabled": true,
  "ps1Enabled": true,
  "fullscreen": false,
  "masterVolume": 0.85,
  "musicVolume": 0.65,
  "ambienceVolume": 0.7,
  "effectsVolume": 0.85,
  "uiVolume": 0.8,
  "muted": false,
  "spacePlasma": true
}
```

- Загрузка: `SettingsStore.EnsureLoaded()` вызывается в `AudioDirector._Ready` (раньше любой сцены); отсутствие файла/ошибка парсинга → дефолты + предупреждение в лог; значения клампятся в [0; 1], NaN/∞ → дефолт.
- Сохранение: изменение помечает `Dirty`; `SettingsStore.Tick(delta)` (из `AudioDirector._Process`) сохраняет через 0.35 с после последнего изменения; при закрытии панели (`SettingsPanel.Close/Dismiss`) и в `_ExitTree`/`FlushSettings` — немедленно. Запись атомарная: `settings.json.tmp` → `File.Move(..., overwrite: true)`.
- Ранее существовавшего файла настроек в проекте не было (проверено аудитом); файл создаётся при первом изменении или закрытии панели.

### 3.2. Панель настроек (`SettingsPanel`)

- Размер рамки: **600×330** при базовом разрешении 640×480 (было 360×250); подложка-затемнение на весь экран, прямые углы, PS1-стиль; ползунки получили собственные плоские stylebox-ы (тёмная дорожка с рамкой, циановая/зелёная заливка, прямоугольный бегунок).
- Левая колонка **«ЗВУК»**: `Общая громкость`, `Музыка / меню`, `Эмбиент`, `Эффекты`, `Интерфейс` (HSlider 0–100%, шаг 1, значение `NN%` справа), `Без звука (Mute)` (CheckButton), `Космические плазменные волны` (CheckButton), подсказка.
- Правая колонка **«ИНТЕРФЕЙС И ВИД»**: `Вращение планеты`, `Звёзды`, `PS1-эффект`, `Полноэкранный режим`, `Другая планета`, подсказка.
- Футер: подсказка `Tab — между колонками · Esc — закрыть · изменения сохраняются автоматически` и кнопка `Закрыть`.
- Живое применение: `ValueChanged` → `AudioDirector.SetBusGroupVolume(...)` + тестовый блип `UiCue.Slider` (троттлинг 30 мс), `DragEnded` → `UiCue.Click`; переключатели → `ToggleOn/ToggleOff`; Mute при включении сначала играет звук, затем глушит Master; при выключении — наоборот.
- Клавиатура: при `Open()` фокус на `MasterSlider`; `←/→` меняют значение ползунка, `↑/↓` — фокус (явные `FocusNeighborTop/Bottom/Left/Right`), `Tab/Shift+Tab` — порядок (`FocusNext/FocusPrevious`), `Enter/Space` — переключатель, `Esc` — закрыть. Фокус не «проваливается» на кнопки меню под панелью.
- Мышь: ползунки (перетаскивание/клик), CheckButton, Button, `Dim` перехватывает клики вне рамки; корневой `MouseFilter = Stop`.
- `SyncFromSettings()` при открытии подтягивает значения из `SettingsStore.Current`, синхронизирует `Ps1Overlay.EffectEnabled` и фактический полноэкранный режим.
- Публичный API сохранён: сигналы `SpinToggled`, `StarsToggled`, `RerollRequested`, `Closed`; добавлен `Ps1Toggled`; свойства `SpinEnabled`, `StarsEnabled`, `IsOpen`; методы `Open()`, `Close()`; пути узлов существующих контролов сохранены (`.../SpinToggle`, `.../StarsToggle`, `.../Ps1Toggle`, `.../FullscreenToggle`, `.../RerollButton`, `.../CloseButton`).

### 3.3. `MainMenu` (только аудио/настройки)

- `_Ready`: `SettingsStore.EnsureLoaded()`; `ApplyEarlySettings()` (PS1 из настроек, полноэкранный режим, `AudioDirector.RefreshFromSettings()`); навешивает звуки на все `PsxMenuButton` (`FocusEntered`/`MouseEntered` → `Hover`, `ButtonDown` → `Click`).
- Кнопки/панели: открытие настроек/путеводителя → `PanelOpen`, закрытие → `PanelClose`; `SettingsPanel.Closed` → `PanelClose` + возврат фокуса на `SettingsButton`; закрытие путеводителя клавишами H/F1/Esc → `PanelClose`.
- «Другая планета»: `OnRerollRequested` обновляет эмбиент (без перезапуска, луп уже в кэше) и вызывает `RefreshBackground()`.
- `RefreshBackground()` (в т.ч. при старте): после выбора планеты — `AudioDirector.SetMenuAmbience(true, planet.Seed, 1.0f)`. Первый запуск запускает фоновый бейк превью и полного лупа.
- «Выход»: `UiCue.Back`, `AudioDirector.StopAll(0.15f)`, `SettingsStore.SaveNowIfDirty()`, выход через 0.16 с.
- «Новая игра»: `UiCue.Confirm`; «Продолжить» (ошибка) — абортивный portal release + `UiCue.Denied`.
- `_ExitTree`: `AudioDirector.SetMenuAmbience(false, 0, 0.4f)` (плееры живут в autoload'е, поэтому эмбиент нужно гасить при смене сцены) и `SettingsStore.SaveNowIfDirty()`.
- Меню-эмбиент при портале: дакается `AudioDirector` автоматически; при свопе сцены на пике `MainMenu._ExitTree` гасит его; новая сцена (когда подключит `SetState/Flight`) поднимет свой эмбиент после release.

---

## 4. Почему «звука не было»: диагностика и исправление

**Факт аудита (до изменений):** в `src/` не было ни одного `AudioStreamPlayer`/`AudioServer`/`AudioStreamWav`/`AudioEffect`, в `project.godot` не было `[audio]` и аудио-autoload'ов, `default_bus_layout.tres` отсутствовал (только дефолтная шина Master), в `MainMenu`/`SettingsPanel`/`WarpOverlay` не было ни одного звукового вызова. То есть звука не было **потому, что его не существовало в коде** — независимо от драйвера.

**Проверка драйвера в текущей среде (RDP-сессия `RDP-Tcp#1`):**

| Режим | Драйвер | Mix rate | Устройство вывода | Доступные устройства | enabled |
|---|---|---:|---|---|---|
| windowed `--rendering-method gl_compatibility` | **WASAPI** | 44100 Гц (latency 10.0 мс) | `Default` | `Default`, `Удалённое аудио` | true |
| movie `--write-movie` | Dummy (внутренний movie-драйвер) | 48000 Гц | `Default` | `Default` | **true** (guard `OS.HasFeature("movie")`) |
| `--headless` | Dummy | 44100 Гц | `Default` | `Default` | false (no-op, без синтеза) |

Дополнительно: активное render-устройство Windows в сессии — `NVIDIA High Definition Audio` (DeviceState=1), службы `Audiosrv`/`AudioEndpointBuilder` запущены. В отличие от старой заметки `MEMORY.md` (ENV-001, 2026-10-09), в этой RDP-сессии WASAPI инициализируется и реально микширует: замеры `AudioServer.GetBusPeakVolumeLeft/RightDb` во время воспроизведения дали UI −21.05 дБ, меню −19.54 дБ (не тишина). Movie-дорожки также непустые (см. §6).

**Исправление/страховки:**
1. Реализован весь аудиотракт (DSP → банк → шины → autoload → хуки меню/портала/настроек).
2. `AudioDirector` логирует при старте `driver`, `mix`, `latency`, `device`, `devices`, `movie`, `headless`, `enabled`, список шин, время бейка UI и итоговые настройки — причина отсутствия звука сразу видна в логе.
3. Guard: `enabled = movie || (!headless && driver != "Dummy")`. В headless — один лог и no-op (ни синтеза, ни плееров, ни изменения шин). В movie-режиме звук включён даже при Dummy-драйвере (иначе `--write-movie` был бы немым). В windowed при внезапном Dummy (например, если в другой RDP-сессии нет аудиоустройства) — no-op с записью причины `dummy-driver` в лог, без ошибок и падений.
4. Секция `[audio]` в `project.godot` не добавлялась: дефолтный драйвер WASAPI, mix 44100 Гц и `output_latency=15` мс подходят; movie-writer сам использует 48000 Гц.
5. Дефолтные громкости подобраны так, чтобы меню/UI были отчётливо слышны: Master 85%, Music 65%, Ambience 70%, Effects 85%, UI 80%; тримы шин 0…−2 дБ; мастер-лимитер −1 дБ.

**Если у пользователя по-прежнему тишина:** проверить в логе строку `[Audio] driver=… device=… enabled=true`; если там `Dummy`/`enabled=false`, причина — отсутствие активного аудиоустройства в сессии (RDP без перенаправления звука / `--audio-driver Dummy`), а не код; если `enabled=true`, проверить системный микшер/громкость устройства и `Muted` в настройках (файл `user://settings.json`).

---

## 5. Верификация

### 5.1. Сборка и тесты

- `dotnet build DarkSpace.sln -v q`: **0 ошибок**; в коде аудио/настроек/меню/оверлея **0 предупреждений** (на момент финальной проверки сборка показывала 10 XML-предупреждений в `src/Gameplay/Station/StationHubView.cs` — файл параллельного агента, вне зоны аудио).
- `dotnet test tests/UnitTests --filter FullyQualifiedName~Audio`: **31/31 пройдено** (6 с) — `AudioDspTests` (12), `AudioRecipeTests` (10), `AudioSettingsTests` (8), `AudioDumpTests` (1, пишет WAV только при заданной `DARKSPACE_AUDIO_DUMP_DIR`).
- Полный `tests/UnitTests`: **727/727 пройдено**, 0 пропущено (7 с).
- Что проверяют тесты: детерминизм синтеза (побайтное равенство PCM), диапазоны/частота/скважность осцилляторов, PolyBLEP, шум (детерминизм, ненулевая вариативность, гладкость brown), огибающие/окна, SVF (АЧХ LP/HP/BP, устойчивость при модуляции среза, конечность), one-pole/DC-блокер, биткраш/насыщение/soft-limit/дилей/реверб, кодер 16-bit LE (клампы, NaN, little-endian, round-trip, WAV-заголовок), `LoopTools` (кроссфейд, свёртка хвоста, шов), нормализация/DC/панорама/кроссфейд; для каждого рецепта — пик/ RMS /DC/шов/границы/затухание хвоста/детерминизм/различие вариантов; `GameSettings` (дефолты, клампы, NaN, JSON round-trip под `ru-RU`, битый/частичный JSON) и `AudioMixMath` (dB-формулы, группы/шины, тримы, дакинг).

### 5.2. Офлайн-анализ WAV (ffprobe/ffmpeg `volumedetect`)

WAV сгенерированы `AudioDumpTests` (временный каталог, удалён после проверки):

| Файл | Формат | mean_volume | max_volume |
|---|---|---:|---:|
| `ui_hover` | 22050 mono 0.035 с | −32.8 дБ | −20.0 дБ |
| `ui_click` | 22050 mono 0.060 с | −24.1 | −12.0 |
| `ui_confirm` | 22050 mono 0.140 с | −18.8 | −10.0 |
| `ui_denied` / `ui_error` | 22050 mono 0.22/0.32 с | −22.3 / −13.4 | −10.0 / −8.0 |
| `ui_panel_open` / `ui_panel_close` | 22050 mono | −30.6 / −30.1 | −15.0 / −16.0 |
| `menu_ambience` | 44100 stereo 48.0 с | −25.5 | −12.0 |
| `space_ambience` | 44100 stereo 48.0 с | −44.9 | −30.2 |
| `portal_absorb` / `hold` / `impact` / `release` | 44100 stereo 0.35 / 2.0 / 1.0 / 1.95 с | −20.3 / −14.0 / −19.0 / −21.8 | −6.0 / −2.5 / −4.5 / −5.0 |
| `cockpit_hum` | 32000 stereo 8.0 с | −34.0 | −25.9 |
| `engine_thrust_025/060/100` | 32000 stereo 4.0 с | −30.0 / −23.0 / −16.0 | −26.6 / −19.7 / −12.8 |
| `plasma_whistler/chorus/crackle` | 44100 stereo 0.74/0.56/0.46 с | −35.1 / −38.2 / −45.3 | −24.0 |

Все пики ниже −2.5 dBFS (клиппинга нет), DC < 0.0011 (кроме release/impact — < 0.003), хвост `portal_release`: последние 50 мс −132 dBFS; швы лупов: menu 0.0033 (локальный шаг 0.021), space 0.0007 (шаг 0.0023), hold 0.0578 (шаг 0.272), cockpit 0.0001, engine ≤ 0.0225 (шаги 0.003–0.068).

### 5.3. Runtime-проверка (windowed, WASAPI)

Временная сцена-проверка (удалена) выполнила сценарий и напечатала `VERIFY ...`; итог: **`failures=0`** (29 проверок PASS, 0 FAIL):
- `driver=WASAPI mix=44100 latency=10.0 ms device="Default" devices=[Default, Удалённое аудио] enabled=true`; `bakeUiMs=38.0`; шины 0..8 созданы, у Master 1 эффект (HardLimiter).
- Громкости шин по умолчанию: master −1.41, menu −4.74, ui −1.94, portal −1.41, space −3.10, flight −2.41 дБ; `muteMaster=false`.
- UI: `PlayOneShot("ui_mapPing")` → активный плеер 1, пик на шине UI −21.05 дБ.
- Настройки: `Muted=true` → `IsBusMute(master)=true`; `SetVolume(Music, 0.33)`, `Master 0.77`, `SaveNow()` → JSON 266 байт, `Load()` вернул все поля (включая `spinEnabled=false`, `spacePlasma=false`), восстановление исходных настроек вернуло шину Master к −1.41 дБ.
- Меню: превью-луп запущен через **1.80 с**, полный 48-с луп — через 9.40 с (Godot Debug+ANGLE, при конкурентной нагрузке); после кроссфейда `MenuPreviewLoop` остановлен, `MenuLoop` играет с `VolumeDb 0`, длина потока 48.0 с, пик на шине Menu −19.54 дБ; выключение гасит оба лупа.
- Портал (прямой API): absorb → hold+impact → release→tail (хвост 1.95 с доигрывает, hold гаснет за 40 мс), дакинг Menu −4.74 → −16.74 → −4.74; `aborted=true` не запускает release-стем и гасит absorb/impact/hold; `Cancel` гасит всё за 40 мс.
- События `WarpOverlay.PlayAbsorb(0.35,0.35,0.06)`: `started=1 peak=1 release=1 completed=1 stopped=0 cb=1`, звук портала следует фазам; `BeginAbsorb` + `Stop()` → `stopped=1`, hold/absorb остановлены.
- Полёт: `SetState(Flight, 777)` → через 1.75 с играют `SpaceLoop`, `CockpitLoop`, `EngineLoop` (питч 1.13 при тяге 0.8); `PlaySfx` всех трёх плазм → 6 активных плееров; планировщик выдал события `PlasmaChorus вариант 2` (в логе Debug); `SetState(None)` гасит все лупы; итог `active=0`, банк 40 потоков / 22.68 МБ.

### 5.4. Movie Maker и UI настроек

- **AVI-смоук основного меню** (`--write-movie …zz_audioA_menu.avi --fixed-fps 60 --quit-after 90`, `gl_compatibility`): лог `driver=Dummy mix=48000 movie=True headless=False enabled=true`, UI-банк 38.0 мс, превью меню запущено; `ffprobe`: 2 потока — `mjpeg 1280×960 @ 60` + `pcm_s16le 48000 Hz stereo`; `volumedetect`: mean −36.0 дБ, max −20.9 дБ (меню звучит в movie-дорожке). `SCRIPT ERROR`/`SHADER ERROR` — 0.
- **PNG-секвенция с панелью настроек** (временная сцена, управление через `Input.ParseInputEvent`: клавиатура + мышь): 170 кадров 1280×960 @ 60; фокус `NewGameButton → (↓↓↓) SettingsButton → Enter → MasterSlider`; `→×3` меняет Master 85→88% (подпись `88%`, `SettingsStore.Current.MasterVolume=0.88`); `↓` переводит фокус на `MusicSlider` (исправлены focus-neighbors, иначе фокус уходил на `ContinueButton`), `←×2` ведёт к 63% (затем `→` на ползунке меняет значение до 64%, т.к. стрелки у HSlider регулируют значение); клик мышью по `MuteToggle` → `pressed=true`, `Muted=true`, `IsBusMute(Master)=true`; повторный клик → снято. Программные изменения (Master 88, Music 55, Ambience 40, Effects 90, UI 75%, plasma off, spin on) применились вживую; закрытие по Esc сохранило файл (`dirty=false`; в JSON записаны изменённые значения `masterVolume:0.88, musicVolume:0.55, effectsVolume:0.9, uiVolume:0.75, spacePlasma:false, spinEnabled:true` + прочие поля), фокус вернулся на `SettingsButton`; повторное открытие показало значения с диска. Аудио-дорожка PNG-movie: mean −30.5 дБ / max −14.1 дБ (2.83 с), т.е. UI-клики и звук меню попали в запись.
- **Мышь по ползункам (отдельная быстрая windowed-проверка, удалена):** при корректном преобразовании координат окна (в этой RDP-сессии окно 1280×818, `canvas_items/keep` даёт factor 1.704 и боковые поля 94.7 px) клики по дорожке `AmbienceSlider` дали 20% (25% ширины), 49% (середина), 79% (75%), перетаскивание бегунка 75%→25% дало 21% — мышиное управление ползунками работает.
- Кадры (после масштабирования 1280×960 → 640×480) проверены визуально: панель 600×330 целиком помещается в 640×480, обе колонки и футер читаемы, значения `85%…` меняются на `88% / 55% / 40% / 90% / 75%`, переключатели и ползунки в PS1-стиле, фокус-переключатели подсвечиваются зелёным; после `Open()` фокус на первом ползунке.
- **Headless-смоук** (`--headless --quit-after 120`): лог `звук отключён (headless): driver=Dummy mix=44100 movie=False headless=True; синтез и плееры не создаются`, `UI-банк` не бейкается, ошибок/предупреждений нет.
- **Windowed-смоук основного меню** (`--rendering-method gl_compatibility --quit-after 700`): `driver=WASAPI … enabled=true`, `UI-банк готов: 15 клипов за 38.5 мс`, затем `меню: превью-луп запущен…` и `эмбиент меню готов и запущен…`; ошибок/SCRIPT нет.

Все временные файлы (`zz_audioA_*` в репозитории и `%TEMP%`) удалены; `settings.json` возвращён к дефолтам.

---

## 6. Как подключается полёт / посадка / планета (следующий этап)

`AudioDirector` уже предоставляет всё необходимое; сценам остаётся только звать фасад (autoload переживает смену сцены и хитчи):

1. **`SystemFlightView` (или `FlightAudioTracker`):**
   - в `_Ready`/при входе в сцену: `AudioDirector.SetState(AudioState.Flight, worldSeed)` — включит космический эмбиент (тихий, RMS −44 dBFS), `cockpit_hum` и `engine_thrust`;
   - каждый кадр после получения `SimulationSnapshot s`: `AudioDirector.SetEngineState(thrust01: (float)Math.Abs(s.Thrust.X), speed01: (float)Math.Clamp(s.Speed / 200.0, 0, 1), supercruise: s.Supercruise, boost: Math.Abs(s.Thrust.X) > 0.78)` — сцена не держит плееров; при `s.DockedStation` → `SetState(AudioState.Docked, seed)`, при `s.DockedBodyIndex >= 0` → `SetState(AudioState.Planet, planetSeed)`;
   - при открытии модалок (рынок/карта/ПК/путеводитель) — `PlayUi(UiCue.PanelOpen)` + при желании `Duck(AudioGroup.Ambience, -6, 0.2)` (метод дакинга в S1 не выносился в публичный API; портальный дакинг уже встроен);
   - `Esc` → портал (`ChangeSceneAbsorb`) сам проиграет absorb/hold/release, дакинг и хвост;
   - события: суперкруиз `PlaySfx`/`PlayUi`, отказы `UiCue.Denied`, предупреждения (новые `SfxCue` добавляются в `AudioTypes.cs` + `AudioBank.Render...` без изменения API).
2. **Суперкруиз/форсаж:** в `FlightSynth` уже есть `EngineThrustLoop(t)` (якоря 0.25/0.6/1.0); на следующем этапе добавить `SupercruiseLoop(v)`/`EngineBoostLoop()` и в `AudioDirector.UpdateEngineGain` микшировать якоря по сглаженной тяге (равномощно между [0.25;0.6] и [0.6;1.0]) + `PitchScale`/`GainMultiplier`; `SetEngineState` уже хранит `supercruise/boost`.
3. **Планета/посадка:** `SetState(Planet, planet.Seed)` выключает космос и оставляет кабину/двигатель; для биомов добавить новые лупы в `src/Core/Audio/` (рецепты `docs/audio-soundscape.md` §3.6: `landing_descent_26s`, `landing_sequence_8s`, `biome_*` + `Wind(...)`) и ленивый LRU-бейк в `AudioDirector` (по ключу `biome_<type>_<seed>`, кроссфейд 1.5 с на шинах `Biome`/`Flight`); посадка/взлёт — последовательность `PlayOneShot`/`SetState` + `AudioEffectLowPassFilter` на шине Flight при заходе в атмосферу (эффекты шин включаются в `InitBuses`, сейчас там только HardLimiter на Master).
4. **Станция/док:** `SetState(AudioState.Docked, seed)` + будущий `station_ambience`; `Docked` уже включает космос-луп, кабину и двигатель (позже заменить на гул станции и приглушить Flight через дакинг).
5. **Гайд/терминал:** `GuidePanel` (зона другого агента) может звать `AudioDirector.PlayUi(UiCue.Type/Hover/Confirm/Back/MapPing)` из своих методов без доступа к плеерам.

Новые рецепты добавляются только в `src/Core/Audio/**` (чистый C#, deterministic), регистрируются в `AudioBank`/`AudioDirector.EnqueueBake` и покрываются unit-тестами по образцу `AudioRecipeTests`.

---

## 7. Ограничения и заметки

- В Godot Debug-сборке под ANGLE фоновая генерация 48-с лупа меню занимает до ~9 с (в Release — ~0.9 с); поэтому меню стартует с 8-секундного превью-лупа (запускается через ~0.6–1.8 с), а полный луп подключается кроссфейдом 1.5 с. Превью добавляет ~1.06 МБ PCM в банк.
- Сид планеты влияет на `menu_ambience` только при первом бейке (луп один на процесс; «Другая планета» не пересчитывает 48 с — кроссфейд на новый сид не делается). При необходимости можно добавить второй фоновый бейк и кроссфейд.
- `engine_thrust` в `AudioDirector` использует один якорь (thrust=1.0) с регулировкой усиления/питча; три якоря и суперкруиз — задел следующего этапа.
- `SetEngineState`/`SetState(Flight)` пока не вызываются из `SystemFlightView` (файл вне зоны этой задачи); до интеграции полёт остаётся «тихим» после портала, как и было (меню-эмбиент гасится при уходе сцены).
- `PlayOneShot`/`PlaySfx` поддерживают UI-клипы, 3 плазменных события и портальные стемы; новые SFX-кью расширяются в `AudioTypes.cs`.
- `ui_map_ping`, `ui_target_lock`, плазменные события и фоновые лупы бейкаются лениво/в фоне; первый вызов `PlayUi(MapPing/TargetLock)` может добавить ~5–8 мс.
- Секция `[audio]` в `project.godot` не добавлялась; при необходимости жёстко зафиксировать драйвер/частоту это делается там (`audio/driver/mix_rate=44100`, `audio/driver/driver="WASAPI"`), но дефолт уже даёт WASAPI/44100 в windowed-режиме.
- Movie Maker в этой среде пишет 1280×960 (window override) и использует внутренний Dummy-драйвер на 48000 Гц — это штатно; guard включает звук по `OS.HasFeature("movie")`. Предупреждение `2 ObjectDB instances were leaked at exit` в movie-режиме наблюдалось и не связано с аудиообъектами (при `--verbose` аудио-утечек не видно).
- В логах Godot числа форматируются локализованно (запятая), но `settings.json` всегда использует точку (инвариантный `System.Text.Json`), проверено тестом под `ru-RU` и movie-прогоном.
