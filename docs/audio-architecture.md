# Dark Space — архитектура процедурного аудиодвижка (Godot 4.7.2 .NET)

**Дата:** 2026-12-14
**Статус:** design-only. Создан только этот файл; исходники, тесты, шейдеры, конфиги и существующие документы не менялись; `dotnet build/test` и Godot не запускались.
**Роль документа:** движок, API, шины, производительность, autoload `AudioDirector`, верификация, поэтапный план. Рецепты синтеза и уровни — `docs/audio-soundscape.md`; привязка к игровым событиям — `docs/audio-integration.md` (параллельные документы). Реализованные HRTF-спатиализация и физика вакуума/среды описаны в `docs/audio-hrtf.md` (`src/Core/Audio/HrtfSpatializer.cs`, `AcousticEnvironment.cs`).
**Опора:** `AGENT.md` (запрет внешних ассетов и `System.Random`, MVC, запрет блокирующих вызовов), `project.godot`, `src/UI/Overlays/WarpOverlay.cs`, `src/UI/Overlays/Ps1Overlay.cs`, `src/UI/Menus/MainMenu.cs`, `src/UI/Menus/SettingsPanel.cs`, `src/Gameplay/Ship/SystemFlightView.cs`, `DarkSpace.csproj`, `tests/UnitTests/UnitTests.csproj`, `MEMORY.md`, `docs/gameplay-audit.md`, `docs/audio-soundscape.md`.
**Проверка API:** имена и сигнатуры C# сверены по `GodotSharp.xml`/`GodotSharp.dll` из установленного `Godot_v4.7.2-stable_mono_win64` (Release, классы `Godot.*`, см. приложение А), поведение — по документации Godot 4.x (AudioStreamGenerator, AudioStreamWAV, ProjectSettings, Movie Maker). Версия документации на сайте — 4.8/stable; отличия 4.7.2, влияющие на план, отмечены.

---

## 0. Краткое резюме (TL;DR)

1. **Аудио в проекте нет вообще:** ни одного `AudioStreamPlayer`, `AudioStreamGenerator`, `AudioServer`, `AudioEffect`, аудиошины или аудиофайла в репозитории (вне `refs/`). `project.godot` не содержит секции `[audio]`, файла `default_bus_layout.tres` нет — используется одна шина `Master` по умолчанию. В `MEMORY.md` и `docs/gameplay-audit.md` звук числится «не реализовано».
2. **Настройки не сохраняются:** `SettingsPanel` — панель в памяти главного меню (вращение планеты, звёзды, PS1, полноэкранный режим, перегенерация); `ConfigFile`/`user://settings.cfg` в коде нет. `SettingsPanel` создаётся заново при каждом входе в меню. Громкость/ mute придётся завести с нуля (предлагается `user://audio.cfg` — см. §6.6).
3. **Рекомендуемая архитектура — гибрид:**
   - **чистое ядро DSP в `src/Core/Audio/`** (`DarkSpace.Core.Audio`, без Godot): детерминированный синтез PCM по сиду (`DeterministicRandom`/`SeedHelper`), огибающие, фильтры, шум, реверб, склейка лупов, кодирование в 16-bit LE. Это единственный слой, который видят xUnit-тесты (`tests/UnitTests` ссылается только на `DarkSpace.Core`);
   - **пре-бейк в `AudioStreamWav`** (класс C# — `AudioStreamWav`, не `AudioStreamWAV`) для UI, одноразовых SFX, **всего портала** и коротких лупов: играются через `AudioStreamPlayer` с `PitchScale`/`VolumeDb`/`Bus`, микшируются аудиопотоком движка (≈0 % CPU в кадре, не боятся хитчей главного потока и смены сцены под порталом);
   - **`AudioStreamGenerator` — точечно**, только для длинных непрерывно-модулируемых слоёв, где рецепт требует бесконечной эволюции: дроун меню и, в S3, «живые» слои двигателя/космической сонификации. Один генератор на слой, заполнение из `_Process` через `PushBuffer(ReadOnlySpan<Vector2>)` (перегрузка есть в 4.7.2), буфер 0.25–0.35 с, предвыделенные массивы, ноль аллокаций в кадре.
4. **Почему не всё на генераторе:** генератор заполняется из главного потока; при фризе главного потока дольше `buffer_length` (загрузка сцены на пике портала, RDP-хитч) — треск/пропуск (`GetSkips()`). Портал и UI обязаны звучать даже при 300-мс столле → только пре-бейк. Кроме того, длинные лупы каталога (48 с + 64 с + 20 с stereo 44.1 кГц ≈ 23 МБ PCM и 0.8–2.6 с CPU на синтез) блокировали бы старт меню.
5. **Шины** (в коде, в `AudioDirector._Ready`, без `.tres`): `Master` (+ `AudioEffectHardLimiter`, потолок −1 dB) ← `Menu`, `UI`, `Portal`, `Flight`, `Space`, `Biome`, `Fauna`, `Combat` (имена согласованы с `docs/audio-soundscape.md`). `UI` никогда не дакается; портал дакает эмбиент на −12 дБ; пользовательские ползунки (Master / Музыка / Эмбиент / Эффекты / Интерфейс) маппятся на группы шин.
6. **`AudioDirector`** — новый autoload `/root/AudioDirector` (в `project.godot` после `WarpOverlay`, `ProcessMode = Always`): владеет шинами, банком `AudioStreamWav`, пулом одноразовых плееров, (опционально) генераторами, настройками; API `SetState`, `PlayUi`, `PlaySfx`, `NotifyTransition*`, `SetEngineLoop`, `SetBusVolume`, `Muted`, `Duck`. Сцена может отсутствовать; все методы нулл-безопасны; в headless-smoke синтез пропускается, но при `OS.HasFeature("movie")` звук работает (иначе `--write-movie` будет немым).
7. **Синхронизация с порталом:** минимальное аддитивное расширение `WarpOverlay` — 4–5 сигналов (`TransitionStarted/Peak/ReleaseStarted/Completed/Stopped`), без изменения поведения; запасной вариант без правки `WarpOverlay` — опрос `IsPlaying`/`IsOpaque` в `_Process` (описан вместе с краевым случаем `hold == 0`).
8. **Проверка без звукового железа:** (а) xUnit-тесты чистого DSP (детерминизм, RMS/пик/DC, склейка лупов, стабильность фильтров, отсутствие `NaN`); (б) дамп PCM в WAV временными файлами `zz_auda_*` и анализ `ffprobe`/`ffmpeg` (`volumedetect`, `astats`, `ebur128`, `showspectrumpic`) и Python stdlib `wave` (шов лупа); (в) `--write-movie zz_auda_*.avi` → `ffprobe`/`astats` по звуковой дорожке; (г) headless-smoke лог без `ERROR`/`AudioStream`; (д) опционально `AudioEffectCapture` на `Master` для захвата реального микса. Всё временное удалять после проверки.
9. **Этапы:** S1 — Core DSP + `AudioDirector` + шины + UI SFX + эмбиент меню; S2 — портал (3 стема + impact) по сигналам `WarpOverlay`; S3 — двигатель/суперкруиз/космос-эмбиент + сонификация (здесь появляется генератор); S4 — планеты/биомы/посадка/подводный мир/фауна; S5 — настройки громкости/mute + персистентность + полировка.
10. **Чего не делать:** никаких внешних аудиофайлов/сэмплов (включая записи NASA) — только генерация в коде; никакого `System.Random`/`GD.Randf()` в рецептах; не синтезировать длинные буферы синхронно в `_Ready` сцены; не гонять тяжёлый DSP каждый кадр; не трогать симуляцию/снимок/реплей и не жечь RNG симуляции; не звать `AudioServer.GetOutputLatency()` каждый кадр; не использовать `PushFrame` в цикле по сэмплам.

---

## 1. Аудит текущего состояния

### 1.1. Что есть в коде и конфиге

| Область | Факт | Следствие для архитектуры |
|---|---|---|
| `src/**/*.cs` | 0 вхождений `AudioStream*`, `AudioServer`, `AudioEffect`, `AudioBus`, `AudioStreamPlayer` | пишем с нуля |
| `*.tscn`, `*.tres`, `*.gd`, `assets/` | 0 аудио-узлов, 0 ресурсов, 0 файлов `*.wav/*.ogg/*.mp3/*.flac/*.opus/*.mid` (вне `refs/`, `.godot/`, `bin/`, `obj/`) | `assets/audio/` не создаём — банк генерируется в памяти |
| `project.godot` | секции `[audio]` нет; автозагрузки: `Ps1Overlay` (`*res://src/UI/Overlays/Ps1Overlay.tscn`), `WarpOverlay` (`*res://src/UI/Overlays/WarpOverlay.tscn`); `run/main_scene="res://src/UI/Menus/MainMenu.tscn"`; 640×480, stretch `canvas_items` | действуют дефолты движка: `audio/driver/mix_rate=44100`, `audio/driver/output_latency=15` мс, `audio/buses/default_bus_layout="res://default_bus_layout.tres"`, `audio/general/default_playback_type=0` |
| `default_bus_layout.tres` | файла нет (проверено) | в рантайме только `Master`; шины создаёт `AudioDirector` через `AudioServer.AddBus/SetBusName/SetBusSend` (идемпотентно) |
| `WarpOverlay` (autoload, `CanvasLayer`) | `Layer = 90`, `ProcessMode = Always`, `Visible=false`; фазы `Idle/Absorbing/Holding/Releasing`; `DefaultAbsorb=0.35`, `DefaultHold=0.06`, `DefaultRelease=0.35`, `MinDuration=0.05`; API `PlayAbsorb`, `BeginAbsorb` (+ бесконечный hold до `Release`/`SwapSceneAndRelease`), `ChangeSceneAbsorb`, `Play`, `Stop`; свойства `IsPlaying`, `IsTransitioning`, `IsOpaque`, `Duration`; **сигналов нет** | звук портала синхронизируем по новым сигналам (аддитивно) или опросом; `IsOpaque` наблюдается извне только в `Holding` (см. §6.5) |
| `Ps1Overlay` (autoload, `Node` с `CanvasLayer` 100) | `ProcessMode` по умолчанию (`Inherit`), визуальный пост-эффект | к аудио отношения не имеет; в дереве всегда |
| `MainMenu` | `_Ready`: `GD.Randomize()` (только фон), `GameContext.SaveDirectory = user://saves`, создаёт `SettingsPanel` и `GuidePanel`, `_warp = GetNode<WarpOverlay>("/root/WarpOverlay")`, `RefreshBackground()` (сид планеты → `planet.Seed`), `ChangeSceneWithWarp` → `_warp.ChangeSceneAbsorb(...)`; «Продолжить» → `_warp.BeginAbsorb` → `LoadAsync` → `SwapSceneAndRelease` / `Release(0.2f)` | точка входа S1: `AudioDirector.SetState(Menu, planetSeed)` в `RefreshBackground()`; UI-звуки кнопок |
| `SettingsPanel` | `PanelContainer`, `360×250`, переключатели `SpinToggle`, `StarsToggle`, `Ps1Toggle`, `FullscreenToggle`, кнопки `RerollButton`, `CloseButton`; состояние в полях `_spinEnabled/_starsEnabled`; **ничего не сохраняет**; `DisplayServer.GetName() == "headless"` уже используется как проверка | S5: строки громкости/ mute; звук `ui_panel_open/close`, `ui_click/back` на `Toggled`/`Pressed` |
| `SystemFlightView` | `_Ready`: `_warp = GetNode<WarpOverlay>("/root/WarpOverlay")`, `StartLocalHost()` (поиск системы со станцией, `StarSystemModel.Create`), `BuildScene()`, `BuildStardust()`; `_Process`: `HandleCommands`, фикс-шаг 1/60, `SimulationSnapshot? s = _client.Latest`, `UpdatePlanets/UpdateCamera/UpdateStardust/UpdateHud`; Esc → `_warp.ChangeSceneAbsorb("res://src/UI/Menus/MainMenu.tscn", ...)`; поля `_thrustLevel`, `_shakeTime`, состояние в снимке: `Supercruise`, `DockedStation`, `DockedBodyIndex`, `TargetBodyIndex`, скорость; суперкруиз `Key.X` → `SetSupercruiseCommand` | сцена — только адаптер: раз в кадр (или по изменению) пушить в `AudioDirector.SetEngineLoop(thrust01, speed01, supercruise)` и `SetState(Flight/Docked/Planet, ...)`; сама сцена при выходе исчезает, звук ведёт autoload |
| Прочие сцены | `UniverseOverview`, `StarSystemView` тоже используют `WarpOverlay` (см. `MEMORY.md`, changelog 2026-12-14) | звук перехода автоматически покрывает и их |
| Проекты | `DarkSpace.csproj`: `Godot.NET.Sdk/4.7.2`, `Compile Remove="src/Core/**/*.cs"`, ссылка на `src/Core/DarkSpace.Core.csproj` (`net8.0`, Newtonsoft.Json). `tests/UnitTests` ссылается **только** на `DarkSpace.Core` | DSP обязан жить в `src/Core/Audio/`, иначе unit-тесты его не увидят; Godot-обёртки — в `src/Audio/` (основная сборка) |
| Логи | `DarkSpace.Core.Utils.Logging.Log` (`Info/Warning/Error/Debug`), `GodotLogSink` | в аудиокоде только `Log.*`, без `GD.Print`/`Console.WriteLine` |

### 1.2. Настройки звука и персистентность

- В `SettingsPanel`/`MainMenu`/`GameContext`/`Save*` **нет** ни громкости, ни mute, ни `ConfigFile`, ни `user://settings.cfg`. Единственное, что пишется в `user://`, — сохранения (`user://saves`).
- `SettingsPanel` не знает о размере под новые строки: фиксированные `PanelWidth = 360`, `PanelHeight = 250`, колонка `Center/Frame/Content` в `SettingsPanel.tscn`. Для S5 нужно либо увеличить `PanelHeight`/добавить строки в `.tscn` (правка существующего файла — только на этапе реализации S5), либо сделать компактные строки «− значение +» в существующем стиле.
- Вывод: **хранилище аудио-настроек — зона ответственности `AudioDirector`** (`user://audio.cfg`, §6.6), чтобы не заводить второй конкурирующий механизм настроек. Если позже появится общий `GameSettings` — перенести секцию `[audio]` туда без смены API.

### 1.3. Headless / smoke / `--write-movie`

- Headless-smoke в проекте: `tools/run-game.cmd --headless --path . --quit-after 120` (и запуск сцены напрямую, например `res://src/Gameplay/Ship/SystemFlightView.tscn --quit-after 120`); `run-game.cmd` добавляет `--rendering-method gl_compatibility`.
- По документации `--headless` **автоматически включает аудиодрайвер `Dummy`** (`AudioServer.GetDriverName()` → `"Dummy"`). Dummy-драйвер всё равно крутит микшер, поэтому плееры технически «играют», но синтезировать в smoke-режиме нечего и незачем: это лишнее время и потенциальный шум в логах. Решение — guard `ComputeAudioEnabled()` (§6.4), который **не отключает** звук в режиме Movie Maker (`OS.HasFeature("movie")` / тег `movie`).
- Movie Maker (`--write-movie`): пишет звук в файл вместе с видео — AVI (MJPEG-видео + **несжатый PCM-звук**), OGV (Theora + Vorbis, только editor-сборка), PNG-секвенция + **WAV рядом** (`file.wav`). Требование: Mix Rate в `Editor > Movie Writer` должен делиться на FPS (например, 48000/60 = 800), иначе рассинхрон. `--fixed-fps 60`, `--quit-after N`; выходить через `get_tree().quit()`/X, не Ctrl+C (иначе битый AVI). Во время записи звук не слышен, но в файл попадает — это и есть наш «микрофон без железа» (§7.5). В проекте `--write-movie` уже применялся для кадров перехода меню→игра (см. `MEMORY.md`, `docs/portal-transition-feasibility.md`).

---

## 2. API Godot 4.7.2 .NET: проверенные факты

Все имена ниже подтверждены метаданными `GodotSharp` 4.7.2 (Release): члены `T:/P:/M:/F:Godot.*`. Там, где документация сайта (4.8) могла разойтись с 4.7.2, приоритет у метаданных.

### 2.1. Сводная таблица классов

| Класс C# | Ключевые члены (4.7.2) | Назначение в проекте |
|---|---|---|
| `AudioStreamGenerator` : `AudioStream` | `BufferLength` (float, с; по умолч. `0.5`), `MixRate` (float, по умолч. `44100`), `MixRateMode` (enum `AudioStreamGenerator.AudioStreamGeneratorMixRate`: `Output=0`, `Input=1`, `Custom=2` (по умолч.), `Max=3`) | real-time синтез длинных модулируемых слоёв |
| `AudioStreamGeneratorPlayback` : `AudioStreamPlayback` | `PushFrame(Vector2)`, `PushBuffer(Vector2[])`, **`PushBuffer(ReadOnlySpan<Vector2>)`** (новый overload 4.7.2), `CanPushBuffer(int)`, `GetFramesAvailable()` → int, `GetSkips()` → int, `ClearBuffer()` | заполнение генератора из `_Process` |
| `AudioStreamWav` : `AudioStream` | `Data` (`byte[]`), `Format` (enum `AudioStreamWav.FormatEnum`: `Format8Bits=0`, `Format16Bits=1`, `ImaAdpcm=2`, `Qoa=3`), `MixRate` (int), `Stereo` (bool), `LoopMode` (`LoopModeEnum`: `Disabled=0`, `Forward=1`, `Pingpong=2`, `Backward=3`), `LoopBegin`, `LoopEnd` (int, сэмплы), `Tags`; `LoadFromBuffer/LoadFromFile`, `SaveToWav(string)` | пре-бейк лупов и one-shot'ов в памяти |
| `AudioStreamSample` | **отсутствует** в 4.7.2 (объединён с `AudioStreamWav`) | не использовать; в старых заметках (`gameplay-audit.md`) имя `AudioStreamWav` — уже актуальное |
| `AudioStreamPlayer` : `Node` | `Stream`, `Bus` (StringName), `VolumeDb` (float, dB), `VolumeLinear` (float, 4.7.2), `PitchScale` (float, 1.0 = норм.), `MaxPolyphony` (int), `Autoplay`, `Playing`, `StreamPaused`, `MixTarget` (`MixTargetEnum.Stereo/Center/Surround`), `PlaybackType` (`AudioServer.PlaybackType.Default/Sample/Stream`), `Play(float fromPosition = 0)`, `Stop()`, `Seek(float)`, `GetPlaybackPosition()`, `GetStreamPlayback()`, `HasStreamPlayback()` | все пре-бейк звуки и генераторы |
| `AudioStreamPlayer2D/3D` | те же + аттенюация/панорама/доплер; `AudioListener3D`/`2D` (`MakeCurrent`) | в обозримых этапах не нужны: мир — одна кабина, события «бортовые»; 3D-позиционирование отложить |
| `AudioServer` (статический) | `GetBusIndex(StringName)`, `BusCount`, `AddBus(int atPosition)`, `SetBusName(int, string)`, `SetBusSend(int, StringName)`, `SetBusVolumeDb(int, float)`, `SetBusVolumeLinear(int, float)`, `SetBusMute(int, bool)`, `SetBusSolo`, `SetBusBypassEffects`, `AddBusEffect(int, AudioEffect, int atPosition)`, `GetBusEffectCount`, `SetBusEffectEnabled`, `GetBusPeakVolumeLeftDb/RightDb(int bus, int channel)`, `GetMixRate()`, `GetDriverName()`, `GetOutputLatency()`, `GetTimeSinceLastMix()`, `GetTimeToNextMix()`, `Lock()/Unlock()`, `SetBusLayout(AudioBusLayout)`, `GenerateBusLayout()`, `PlaybackSpeedScale`, `GetSpeakerMode()`, сигналы `BusLayoutChanged`, `BusRenamed` | создание шин, громкость, диагностика |
| `AudioEffectHardLimiter` | `CeilingDb`, `PreGainDb`, `Release` | лимитер на `Master` (рекомендован документацией) |
| `AudioEffectLimiter` (старый) | `CeilingDb`, `ThresholdDb`, `SoftClipDb`, `SoftClipRatio` | не нужен, есть HardLimiter |
| `AudioEffectLowPassFilter`/`HighPassFilter`/`BandPassFilter`/`BandLimitFilter`/`NotchFilter` | наследуют `AudioEffectFilter`: `CutoffHz`, `Resonance`, `Gain`, `Db` (`FilterDB.Filter6Db…Filter24Db`) | приглушение «через обшивку»/под водой/в вакууме |
| `AudioEffectReverb` | `RoomSize`, `Damping`, `Wet`, `Dry`, `Hipass`, `PredelayMsec`, `PredelayFeedback`, `Spread` | «эхо» планеты/атмосферы (S4) |
| `AudioEffectDelay` | `Tap1DelayMs`, `Tap1LevelDb`, `Tap1Pan`, `Tap1Active`, `Tap2*`, `FeedbackDelayMs`, `FeedbackLevelDb`, `FeedbackActive`, `FeedbackLowpass`, `Dry` | редкие эхо-эффекты шины |
| `AudioEffectDistortion` | `Mode`, `Drive`, `PreGain`, `PostGain`, `KeepHfHz` | «грязь»/перегруз (осторожно) |
| `AudioEffectChorus` | `VoiceCount`, `Wet`, `Dry`, `SetVoiceDelayMs/DepthMs/RateHz/LevelDb/Pan/CutoffHz(int voice, float)` | опционально |
| `AudioEffectCompressor` | `Threshold`, `Ratio`, `Gain`, `AttackUs`, `ReleaseMs`, `Mix`, `Sidechain` | не обязателен; дакинг делаем вручную (§4.6) |
| `AudioEffectAmplify`, `AudioEffectPanner`, `AudioEffectStereoEnhance`, `AudioEffectEQ6/EQ10`, `AudioEffectPitchShift` | `VolumeDb`/`VolumeLinear`; `Pan`; `Surround`, `TimePulloutMs`, `PanPullout`; `SetBandGainDb`; `PitchScale`/`FftSize` | по потребности |
| `AudioEffectCapture` | `BufferLength`, `GetBuffer(int frames)` → `Vector2[]` (float PCM −1..1), `GetFramesAvailable()`, `ClearBuffer()` | захват реального микса для проверки (S2+) |
| `AudioEffectSpectrumAnalyzer` + `...Instance` | `GetMagnitudeForFrequencyRange(fromHz, toHz, MagnitudeMode.Average/Max)` | визуализация спектра (не приоритет) |
| `AudioStreamRandomizer` | `AddStream`, `PlaybackMode`, `RandomPitch`, `RandomPitchSemitones`, `RandomVolumeOffsetDb`, `StreamsCount` | не обязателен; джиттер проще делать в `AudioDirector` (`PitchScale`/`VolumeDb`) |
| `AudioStreamInteractive` | `ClipCount`, `AddTransition(...)`, `SetClipStream`, `SetClipAutoAdvance`, `InitialClip`, `SetClipName`, `Get/SetTransition*` | избыточен для нашего банка |
| `AudioStreamPlaylist`, `AudioStreamSynchronized` | `StreamCount`, `SetListStream`, `Shuffle`, `FadeTime`, `Loop`; `SetSyncStream`, `SetSyncStreamVolume` | не обязательны |
| `AudioStreamPolyphonic` + `AudioStreamPlaybackPolyphonic` | `Polyphony`; `PlayStream(AudioStream, float fromOffset, float volumeDb, float pitchScale, PlaybackType, StringName bus)` → long id, `StopStream(long)`, `SetStreamPitchScale`, `SetStreamVolume`, `IsStreamPlaying` | альтернатива пулу из N `AudioStreamPlayer` для one-shot'ов (один плеер — много голосов) |
| `Mathf` | `LinearToDb`, `DbToLinear`, `MoveToward`, `SmoothStep`, `Clamp` | перевод процентов громкости в dB, плавные огибающие |
| `Tween` | `TweenProperty(GodotObject, NodePath, Variant, double)`, `TweenMethod(Callable, Variant, Variant, double)`, `TweenCallback(Callable)`, `SetTrans(Tween.TransitionType)`, `SetEase(Tween.EaseType)`, `SetPauseMode(Tween.TweenPauseMode.Bound/Process/Stop)`, `SetIgnoreTimeScale(bool)`, `Kill()`, `IsRunning()`; `Node.CreateTween()` | фейды `volume_db`, плавные изменения громкости шин |

### 2.2. `AudioStreamGenerator`: как правильно

Документированный паттерн (пример из документации класса в C#):

```csharp
if (Player.Stream is AudioStreamGenerator generator) // доступ к MixRate
{
    _sampleHz = generator.MixRate;
    Player.Play();
    _playback = (AudioStreamGeneratorPlayback)Player.GetStreamPlayback();
}
int framesAvailable = _playback.GetFramesAvailable();
for (int i = 0; i < framesAvailable; i++) _playback.PushFrame(Vector2.One * ...); // медленно!
```

Что важно для нас (по документации класса и метаданным 4.7.2):

1. **`MixRateMode`.** По умолчанию `Custom` — используется `MixRate`. Генератор **не ресемплит** вход: чтобы не промахнуться с тоном/скоростью, ставим `MixRateMode = AudioStreamGenerator.AudioStreamGeneratorMixRate.Output` и синтезируем ровно в `AudioServer.GetMixRate()` (обычно 44100 при дефолтном `audio/driver/mix_rate`, но устройство может отдать 48000). Частоту берём один раз при старте слоя.
2. **`BufferLength`** — длина кольцевого буфера в секундах (дефолт 0.5 с). Меньше — меньше задержка, но выше риск треска. Компромисс для нас: **0.25–0.35 с** (11025–15435 кадров при 44.1 кГц), при 60 fps это 15–21 кадр запаса.
3. **Заполнение — пачками.** `PushFrame(Vector2)` в цикле — нативный вызов на каждый кадр (медленно). В 4.7.2 есть `PushBuffer(ReadOnlySpan<Vector2>)` — используем предвыделенный `Vector2[] _mix` и `_playback.PushBuffer(_mix.AsSpan(0, n))` (ноль аллокаций; `Vector2.x` = левый канал, `Vector2.y` = правый, значения −1..1). Перед push можно проверять `CanPushBuffer(n)`.
4. **`GetFramesAvailable()`** — сколько кадров можно долить без переполнения. В установившемся режиме при 60 fps это ≈ 735 кадров за кадр (44.1 кГц / 60). После хитча главного потока доступно до `BufferLength × MixRate` кадров — **буфер для доливки должен вмещать весь кольцевой буфер** (например, `Vector2[16384]`), иначе после хитча буфер навсегда останется неполным.
5. **`GetSkips()`** — счётчик пропусков из-за опустошения буфера (сбрасывается при старте playback). Это наш детектор underrun: опрашивать не чаще 1 раза в секунду, при росте — `Log.Warning` (с rate-limit) и, при необходимости, увеличить `BufferLength`.
6. **Заполнение идёт из главного потока** (`_Process`), не из аудиопотока: это штатный, потокобезопасный со стороны движка паттерн (кольцевой буфер защищён внутри). `AudioServer.Lock()/Unlock()` для этого не нужны и вредны.
7. **Один генератор = один `AudioStreamPlayer` = один `AudioStreamGeneratorPlayback`.** `GetStreamPlayback()` валиден только после `Play()`; после `Stop()`/смены `Stream` — пересоздать. Каждый слой на своей шине = отдельный генератор; либо один генератор с внутренним микшером (см. §3.1, вариант A2).
8. При смене аудиоустройства/частоты микшера — пересоздать слой (в `AudioDirector` достаточно перезапустить генераторы по сигналу `AudioServer.BusLayoutChanged` или вручную; редкость, не приоритет S1).

### 2.3. `AudioStreamWav` (C#: `AudioStreamWav`): как правильно

```csharp
// PcmClip — из DarkSpace.Core.Audio: SampleRate, Channels, Frames, Pcm16Le (byte[]), Loop.
public static AudioStreamWav ToStream(PcmClip clip)
{
    var wav = new AudioStreamWav
    {
        Format = AudioStreamWav.FormatEnum.Format16Bits,
        MixRate = clip.SampleRate,
        Stereo = clip.Channels == 2,
        Data = clip.Pcm16Le, // little-endian signed 16-bit; готовится в Core
    };
    if (clip.Loop)
    {
        wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        wav.LoopBegin = 0;
        wav.LoopEnd = clip.Frames; // в сэмплах/кадрах; для стерео — проверить шов тестом
    }
    return wav;
}
```

Нюансы (документация `AudioStreamWAV` + метаданные):

- `Format = Format16Bits` ожидает **signed 16-bit little-endian PCM**. `Format8Bits` — знаковый 8-битный (если конвертируете из unsigned — вычитать 128). `ImaAdpcm`/`Qoa` — сжатые форматы, `SaveToWav` их не сохраняет; нам не нужны (PS1-лоу-фай даёт частота дискретизации и биткрашер, а не ADPCM-артефакты).
- `Data` в C# — `byte[]`. **Геттер возвращает копию** (PackedByteArray маршалится копией) — никогда не читать `Data` в горячем цикле; хранить ссылку на `AudioStreamWav` (и на `byte[]`) в банке.
- `LoopBegin/LoopEnd` — в сэмплах от начала потока. Для моно сэмпл = кадр; для стерео безопаснее задавать `LoopBegin = 0`, `LoopEnd = Frames` и **проверять шов тестом** (или делать петли моно, где разночтений нет). Бесшовность готовится в Core (`LoopTools.MakeSeamless`: равномощный кроссфейд хвоста в начало), а не движком.
- `MixRate` — int (22050/32000/44100 — по каталогу `docs/audio-soundscape.md`); движок ресемплит в частоту микса. `Stereo = false` по умолчанию.
- `SaveToWav(path)` и `LoadFromBuffer(...)`/`LoadFromFile(...)` — только для отладочных дампов во временный каталог (`zz_auda_*`, удалять); в игре ресурсы с диска не грузим (правило «всё процедурно»).

### 2.4. Прочие аудио-стримы и плееры: нужны ли

- `AudioStreamPolyphonic` + `AudioStreamPlaybackPolyphonic.PlayStream(stream, fromOffset, volumeDb, pitchScale, playbackType, bus) → id`: один `AudioStreamPlayer` с генератором голосов; удобно для пула одноразовых звуков (UI-серия, искры портала). Минус: `id` живёт до конца не-лупящегося потока, управление через `StopStream/SetStreamVolume/SetStreamPitchScale`; сложнее отлаживать, чем пул из 8–12 `AudioStreamPlayer`. Решение: **S1 — пул плееров**; `AudioStreamPolyphonic` держать в резерве, если профилирование покажет, что 12 узлов дороги (не покажет).
- `AudioStreamRandomizer`: полезен только как декларативная обёртка (случайный выбор из набора + random pitch/volume). У нас случайность должна быть **воспроизводимой и с джиттером по категориям** (см. «UI: не чаще 1 раза / 30–40 мс», pan ±0.15) — проще и честнее делать в `AudioDirector` (свой `DeterministicRandom` с фиксированным сидом `0x5549_0001` для UI), без скрытого поведения движка.
- `AudioStreamInteractive` (клипы + таблица переходов с фейдами), `AudioStreamPlaylist` (плейлист с шаффлом), `AudioStreamSynchronized` (синхронный запуск под-потоков): мощные, но заточены под ресурсы, собираемые в редакторе; в коде создавать можно, но они не дают нам ничего сверх `SetState` + кроссфейдов в `AudioDirector`.
- `AudioStreamPlayer2D/3D`: для позиционных источников (планетный ветер у точки, ровер, фауна) — только S4+, и скорее через шину/`AudioStreamPlayer` с ручной панорамой, чем через 3D-спатиализацию (камера одна, «мир» условен).
- `PlaybackType`: `Sample` по документации даёт меньшую задержку, но **сейчас поддержан только на web**; на Windows/десктопе оставляем `Default` (дефолтный тип из `audio/general/default_playback_type=0`).

### 2.5. Громкость: dB vs linear, `pitch_scale`, `MaxPolyphony`

- `AudioStreamPlayer.VolumeDb` — в децибелах, `VolumeLinear` (4.7.2) — линейно (`DbToLinear(VolumeDb)`), `AudioServer.SetBusVolumeDb/SetBusVolumeLinear` — аналогично.
- `Mathf.LinearToDb(0)` даёт −∞ (или очень большое отрицательное число): **всегда** ограничивать снизу: `db = linear <= 0.0001f ? -80f : Mathf.Max(Mathf.LinearToDb(linear), -80f)` и/или ставить `SetBusMute(idx, true)` при нуле. Ползунок 0..100 % → `linear = slider / 100f` (квадратичная кривая `linear^2` для субъективно ровной громкости — допустимо, но тогда документировать).
- `PitchScale`: 1.0 — норма; для лупов двигателя/«tape»-модуляции 0.6–1.6; для UI-джиттера ±2–4 % (`0.96–1.04` — это ±70 центов, для UI по каталогу ±20–40 центов → `2^(cents/1200)`); большие значения (2–4) дают «чиптюн»-сдвиг и укорачивают one-shot.
- `MaxPolyphony`: «максимум одновременно звучащих копий на этом узле; вызов `Play()` сверх лимита обрезает самую старую». Для лупов = 1 (перезапуск обрезает старую), для пуловых плееров = 1–2, для UI-серии hover можно 2–3 (или отдельный пул).

---

## 3. Подход к синтезу: A / B / гибрид

### 3.1. Варианты

**Вариант A — real-time через `AudioStreamGenerator`.**

- **A1. Генератор на слой** (двигатель, эмбиент, дроун меню — каждый свой `AudioStreamPlayer` + `AudioStreamGenerator` + своя шина). Плюс: слои независимо маршрутизируются и обрабатываются эффектами шин движка. Минус: N циклов заполнения, N нативных `PushBuffer` за кадр, N буферов под доливку, у каждого слоя свой риск underrun; синхронизация фаз/огибающих между слоями — вручную.
- **A2. Один генератор + собственный микшер в Core** (`IMixVoice[]` → стерео-сумма → soft-clip → `PushBuffer`). Плюс: один плеер/playback, один `PushBuffer` за кадр, все голоса — предвыделенные массивы/структуры в Core, легко тестируется офлайн (тот же микшер рендерит WAV для тестов); громкости голосов, панорама, crossfade, дакинг — внутри, детерминированно. Минус: эффекты движка (реверб/фильтр) применяются только к сумме на шине, а не к отдельному голосу; весь DSP пишем сами (что мы и так делаем для пре-бейка).

**Вариант B — пре-бейк в `AudioStreamWav` + `AudioStreamPlayer`.**

- Один раз (на старте/лениво/в фоне) считаем PCM по рецептам в `byte[]` → `AudioStreamWav`; играем с `VolumeDb`, `PitchScale`, `Bus`; `Seek`, `MaxPolyphony`, твины громкости — бесплатно от движка.
- Плюс: **нулевой CPU в кадре**; звук не зависит от хитчей главного потока и смены сцены; задержка = только `output_latency` (15 мс по умолчанию + драйвер); идеально для UI, портала (включая сцену-своп на пике), коротких SFX, коротких лупов.
- Минус: память (см. таблицу) и время пре-бейка; `PitchScale` меняет и высоту, и скорость (для дрона меню/музыки нельзя менять тональность «как у двигателя»); нет бесконечной непериодической эволюции без длинного буфера; смена параметров — только на границах буфера.

**Сравнение**

| Критерий | A1 генератор/слой | A2 генератор+микшер | B пре-бейк WAV |
|---|---|---|---|
| CPU в кадре (60 fps, 44.1 кГц) | 0.05–0.3 мс на слой (оценка) | 0.08–0.3 мс суммарно на 6–10 голосов | ≈ 0 (микширует движок в аудиопотоке) |
| Реакция на хитч главного потока | underrun при столле > `BufferLength` | то же | не зависит (пока играет — играет) |
| Задержка реакции на параметр | до `BufferLength` + output latency | то же | мгновенно (`volume_db`/`pitch_scale`), но контент фиксирован |
| Память | ~0 PCM + кольцо ~0.1 МБ/слой | ~0 PCM + кольцо ~0.1 МБ | 44.1 КБ/с (22.05k mono) … 176.4 КБ/с (44.1k stereo) |
| Стоимость старта | ≈ 0 | ≈ 0 | 6–20 мс CPU на секунду аудио (оценка; замерить) |
| Бесконечная эволюция/сид | да | да | ограничена длиной буфера (луп) |
| Тестируемость офлайн | средне (нужен движок) | отлично (Core-микшер) | отлично (Core-рендер → PCM) |
| Сложность | низкая | средняя | низкая |

### 3.2. Бюджет каталога `docs/audio-soundscape.md` в цифрах

Память 16-bit PCM (без заголовков):

| Формат | Байт/с | 1 с | 4 с | 10 с | 20 с | 48 с | 64 с |
|---|---:|---:|---:|---:|---:|---:|---:|
| 22050 mono | 44 100 | 44 КБ | 176 КБ | 441 КБ | 882 КБ | 2.1 МБ | 2.8 МБ |
| 22050 stereo | 88 200 | 88 КБ | 353 КБ | 882 КБ | 1.76 МБ | 4.2 МБ | 5.6 МБ |
| 32000 mono | 64 000 | 64 КБ | 256 КБ | 640 КБ | 1.28 МБ | 3.07 МБ | 4.1 МБ |
| 32000 stereo | 128 000 | 128 КБ | 512 КБ | 1.28 МБ | 2.56 МБ | 6.14 МБ | 8.2 МБ |
| 44100 mono | 88 200 | 88 КБ | 353 КБ | 882 КБ | 1.76 МБ | 4.2 МБ | 5.6 МБ |
| 44100 stereo | 176 400 | 176 КБ | 706 КБ | 1.76 МБ | 3.53 МБ | **8.47 МБ** | **11.29 МБ** |

Что это значит для банков (по каталогу):

| Банк | Состав (каталог) | PCM в RAM | Оценка синтеза (1 ядро) | Вывод |
|---|---|---:|---:|---|
| UI (17) | ≈ 4.8 с суммарно, 22050 mono | ≈ 0.21 МБ | ≈ 30–100 мс | бейкать синхронно в `AudioDirector._Ready` |
| Портал (4 стема) | absorb 0.35 с + hold-луп 2.0 с + impact 0.45 с + release 0.35+1.6 с ≈ 4.75 с, 44100 stereo | ≈ 0.84 МБ | ≈ 30–100 мс | бейкать синхронно (критично к задержке и сцену-свопу) |
| Меню (3) | 48 с + 64 с + 20 с = 132 с, 44100 stereo | **≈ 23.3 МБ** | **≈ 0.8–2.6 с** | **не бейкать целиком на старте**: дроун меню — генератор (A2) или короткий пре-бейк; music/planet presence — лениво/в фоне/P1–P2 |
| Полёт (S3) | cockpit/engine/boost/supercruise: 6–8 коротких лупов по 2–4 с, 32000–44100 (часть stereo) | ≈ 1–2.5 МБ | ≈ 100–300 мс | пре-бейк синхронно или lazy; генератор — для «живого» слоя |
| Космос (S3) | space_ambience_loop (~30 с?) + пул событий 5–7 шт. по 0.5–3 с | 3–5 МБ + 0.5 МБ | 0.3–0.8 с | луп — в фоне/по входу в полёт; события — lazy |
| Биомы/посадка/фауна (S4) | 12 биом-лупов + посадка 26 с + 8 с + 4 с + ровер + шаги | 8–15 МБ, если все сразу | секунды | **только lazy + LRU-кэш 2–3 активных биома**; выгрузка при смене |

Оценка скорости синтеза (6–20 мс CPU на секунду аудио при 6–10 слоях с SVF-фильтрами и свёрточным ревербом; 16-bit кодирование и нормализация — доли мс) — **гипотеза для планирования**, в S1 её надо замерить `Stopwatch` на реальном рецепте `menu_ambience`/`ui_click` и зафиксировать в `MEMORY.md`.

### 3.3. Рекомендуемая гибридная схема

| Звук | Механизм | Почему |
|---|---|---|
| UI (hover/click/confirm/back/denied/error/панели/…), бортовые события, тревоги | **B**, пре-бейк 22050 mono, пул плееров | мгновенный отклик, джиттер через `PitchScale`/`VolumeDb`, копейки памяти |
| Портал: `portal_absorb`, `impact`, `portal_hold_loop` (луп), `portal_release` (+ хвост) | **B**, 44100 stereo, отдельные плееры на шине `Portal` | играет поверх сцену-свопа на пике и фризов `ChangeSceneToFile`; хвост 1.6 с звучит уже в новой сцене; стемы можно запускать/гасить по фазам независимо |
| Дроун/музыка меню (48–64 с, эволюция, реакция на сид планеты) | **A2**: один `AudioStreamGenerator` + Core-микшер голосов (или короткий пре-бейк 8–12 с в S1 как fallback) | нулевая стоимость старта, ноль МБ PCM, бесконечная непериодическая эволюция по сиду, `RefreshBackground()` → плавная смена набора нот/тембра без перезагрузки сцены |
| `menu_planet_presence`, длинные фоновые «музыкальные» лупы | **B lazy** (в фоне `Task.Run`, установка в банк на главном потоке) или генератор | не блокировать меню; 3.5–11 МБ на буфер — держать в бюджете (§5.3) |
| Космос-эмбиент/сонификация (S3) | базовый тихий «wash» — **B**-луп (или генератор), редкие события (`plasma_whistler`, `chorus`, `crackle`) — **B** из пула | события редкие и короткие; фон не должен зависеть от хитчей |
| Двигатель/суперкруиз (S3) | короткие лупы **B** + `PitchScale`/`VolumeDb` из снимка (thrust/speed); при необходимости «живой» слой — **A1/A2** генератор на шине `Flight` | параметры меняются каждый кадр, но реакция на 100–250 мс для гула не критична; `PitchScale` даёт естественный «тон RPM» |
| Биомы/посадка/подводный мир/фауна (S4) | **B lazy** + LRU; эффекты шин (`LowPassFilter`/`Reverb`) переключаются состоянием | 12 биомов не держим в RAM одновременно |
| Всё, что критично к задержке (UI, портал) | **никогда не генератор** | см. §5.4 |

**Правила для Core DSP (детерминизм и изоляция):**

- Только `DarkSpace.Core.Utils.DeterministicRandom` (SplitMix64) и `SeedHelper.Combine(parentSeed, salt)`; соли — именованные константы (`"audio.menu.ambience"`, `"audio.ui.click"`, …). **Никогда** `System.Random`, `GD.Randi()`, `RandomNumberGenerator` (без фиксированного seed), `DateTime.Now`, `Guid.NewGuid()`.
- Аудио-сиды берутся из значений мира **копированием** (`ulong planetSeed = planet.Seed`, `worldSeed`), а не через объекты RNG симуляции. Аудио не читается симуляцией, не входит в `SimulationSnapshot`, golden-хэши, `CommandCodec`, реплей и сейвы (`SaveGame`) — ноль влияния на детерминизм ядра; `SimulationReplayTests`/golden не трогаем.
- Чистые функции «рецепт → `PcmBuffer`» без глобального состояния (кроме явного `DeterministicRandom` внутри); один и тот же сид → один и тот же PCM.
- Кросс-платформенный нюанс: `MathF.Sin/Exp/Tan` могут отличаться в последнем ULP между рантаймами/архитектурами; после квантования в 16 бит это изредка даёт ±1 LSB. Поэтому в тестах — два уровня: (1) инварианты с допуском (RMS/пик/DC/частоты/шов) — обязательны везде; (2) байтовый golden-отпечаток — на фиксированном рантайме (Windows x64 .NET 8), либо синтез на табличных/целочисленных операциях там, где нужна побайтовая воспроизводимость.
- Никаких аллокаций в горячем рендере: голоса/буферы/фильтры — предвыделенные классы/структуры, переиспользуемые между вызовами `Render(Span<Vector2>)`; LINQ/лямбды/боксинг enum в циклах запрещены.

---

## 4. Шины, эффекты и микширование

### 4.1. Раскладка шин

Имена согласованы с `docs/audio-soundscape.md` (TL;DR п. 6) и покрывают категории владельца (музыка → `Menu`, эмбиент → `Space/Biome/Fauna`, SFX/UI → `UI/Flight/Combat/Portal`, двигатель → `Flight`):

```
Master (индекс 0, всегда существует)  + AudioEffectHardLimiter { CeilingDb = -1.0, PreGainDb = 0.0, Release = 0.1 }
 ├─ Menu     (пэд/музыка меню, planet presence)          → Master
 ├─ UI       (все UI-звуки; НИКОГДА не дакается)          → Master
 ├─ Portal   (стемы портала: absorb/hold/impact/release)  → Master
 ├─ Flight   (кабина, двигатель, суперкруиз, RCS, стыковка)→ Master
 ├─ Space    (космос-эмбиент, сонификация)                → Master
 ├─ Biome    (биом-эмбиенты, ветер, вода, посадка)        → Master
 ├─ Fauna    (существа, опционально)                      → Master
 └─ Combat   (бой, опционально)                           → Master
```

- **Создание — в коде** (`AudioDirector._Ready` → `AudioBusSetup.EnsureBuses()`), идемпотентно: если `AudioServer.GetBusIndex(name) != -1`, шина уже есть (например, появится `default_bus_layout.tres`) — не дублировать. Это избавляет от бинарного/текстового `.tres`-ассета и работает в любом запуске (включая сцену напрямую и movie).
- `AudioServer.AddBus(AudioServer.BusCount)` → `SetBusName(idx, name)` → `SetBusSend(idx, "Master")` (в Godot новые шины и так шлют в Master, но задаём явно). Эффекты: `AudioServer.AddBusEffect(idx, effect)` (позиция по умолчанию — в конец цепочки).
- Master-лимитер: `AudioEffectHardLimiter` (документация прямо рекомендует ставить его на Master как страховку от пиков; старый `AudioEffectLimiter` не нужен).

```csharp
// AudioBusSetup.cs (эскиз)
private static int EnsureBus(string name, int insertAt, string send)
{
    int idx = AudioServer.GetBusIndex(name);
    if (idx != -1) return idx;
    int pos = Mathf.Clamp(insertAt, 0, AudioServer.BusCount);
    AudioServer.AddBus(pos);
    AudioServer.SetBusName(pos, name);
    AudioServer.SetBusSend(pos, send);
    return pos;
}

public static void EnsureBuses()
{
    int master = AudioServer.GetBusIndex("Master");
    if (AudioServer.GetBusEffectCount(master) == 0)
    {
        AudioServer.AddBusEffect(master, new AudioEffectHardLimiter { CeilingDb = -1.0f, PreGainDb = 0.0f, Release = 0.1f });
    }
    int i = AudioServer.BusCount;
    foreach (string name in BusNames) // "Menu", "UI", "Portal", "Flight", "Space", "Biome", "Fauna", "Combat"
    {
        EnsureBus(name, i++, "Master");
        AudioServer.SetBusVolumeDb(AudioServer.GetBusIndex(name), TrimDb(name));
    }
}
```

### 4.2. Стартовые уровни (точка отсчёта, не догма)

| Шина | Trim (dB) в миксе | Назначение | Дефолт ползунка |
|---|---:|---|---:|
| Master | 0.0 | общая громкость; лимитер −1 dB | 80 % |
| Menu | −6.0 | дроун/музыка меню (RMS буфера −24…−22 dBFS по каталогу) | 70 % |
| UI | −4.0 | сухие короткие блики (пики буферов −20…−6 dBFS) | 80 % |
| Portal | −3.0 | композит портала (RMS −14 dBFS, пик до −4/−5 dBFS) | 90 % (в группе «Эффекты») |
| Flight | −5.0 | кабина/двигатель/суперкруиз | 85 % (группа «Эффекты») |
| Space | −4.0 | космос-эмбиент (RMS буфера −44 dBFS; «тишина — контент») | 80 % (группа «Эмбиент») |
| Biome | −3.0 | биомы/посадка (RMS −26…−22 dBFS) | 80 % (группа «Эмбиент») |
| Fauna | −6.0 | существа | 80 % (группа «Эмбиент») |
| Combat | −3.0 | бой | 85 % (группа «Эффекты») |

Итоговая громкость шины: `effectiveDb = TrimDb + DuckDb(t) + LinearToDbFloor(userVolume)`; при `userVolume <= 0.0001` — `SetBusMute(idx, true)`, иначе `SetBusMute(idx, false)` и `SetBusVolumeDb(idx, effectiveDb)`. Громкости буферов (RMS/пик) — из каталога; архитектура лишь гарантирует headroom (сумма пиков ≤ −1 dB на Master за счёт лимитера + разумных Trim).

Пользовательские ползунки (S5) — 5 штук, маппинг на группы:

| Ползунок UI | Шины |
|---|---|
| Общая громкость | `Master` |
| Музыка | `Menu` |
| Эмбиент | `Space`, `Biome`, `Fauna` |
| Эффекты | `Flight`, `Combat`, `Portal` |
| Интерфейс | `UI` |

### 4.3. Эффекты по состояниям

| Состояние | `Flight` (двигатель/кабина) | `Space` | `Biome` | `Portal` | `UI` |
|---|---|---|---|---|---|
| Меню | — | — | — | — | без эффектов |
| Полёт (космос) | `AudioEffectLowPassFilter` `CutoffHz ≈ 1200–2500`, `Resonance 0.3–0.5` (звук «через обшивку»); при желании `HighPass` 40–60 Гц не нужен — низкие оставляем | без эффектов (или лёгкий `Reverb`, `RoomSize 0.9`, `Wet 0.15`) | — | см. ниже | — |
| Атмосфера/планета | фильтр снять/поднять `CutoffHz` до 18–20 кГц | приглушить (`SetBusMute`/−∞) | `Reverb` (`RoomSize 0.4–0.6`, `Wet 0.1–0.25`, `Dry 1.0`) | — | — |
| Под водой | `LowPass` `CutoffHz ≈ 500–900` | — | `LowPass` 700–1200 + `HighPass` 80–120 Гц, `Reverb` `Wet 0.15` | — | — |
| Внутри станции/док | приглушить `Flight` (−10…−14 дБ), включить «интерьерный» гул (биом-луп/интерфейс) | приглушить | — | — | — |

Эффекты создаются один раз в `AudioBusSetup`, далее `AudioDirector` только меняет `CutoffHz`/`SetBusMute`/громкости (плавно твином/`MoveToward` в `_Process`, 2–3 параметра — копейки). «Bypass» не дёргать каждый кадр: `SetBusEffectEnabled(idx, 0, bool)` или плавное изменение `CutoffHz` (для LP 20 кГц ≈ «открыт»). Частоты и уровни — стартовые; финальные — по каталогу/плейтесту.

### 4.4. Фейды и твины

- Фейд плеера: `var t = CreateTween(); t.SetPauseMode(Tween.TweenPauseMode.Process); t.SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut); t.TweenProperty(player, "volume_db", targetDb, seconds);` Перед новым фейдом — `t.Kill()` (хранить текущий `Tween` на слой; не создавать твины каждый кадр).
- Фейд шины (для дакинга/смены состояния): `TweenMethod(Callable.From<float>(db => ApplyBusDb(bus, db)), fromDb, toDb, seconds)` (один делегат на фейд — редкое событие, аллокация допустима) **или** собственный линейный сглаженный доводчик в `_Process` (ноль аллокаций, детерминированно, проще тестировать): `_currentDb = Mathf.MoveToward(_currentDb, _targetDb, rateDbPerSec * (float)delta)`.
- Кроссфейд лупов/состояний: по умолчанию `Sine/InOut`, длительность 0.4–0.8 с (в каталоге: возврат эмбиента после портала — 0.8 с с задержкой 0.15 с; hold→release — 40 мс; смена планеты в меню — 0.8 с; `Stop()` портала — 40 мс).
- Не использовать `TweenProperty` на `AudioServer` (это статический класс, не GodotObject) — только `TweenMethod`/доводчик.

### 4.5. Дакинг

- Ручной, предсказуемый: `AudioDirector` хранит для каждой шины `TrimDb`, `UserLinear`, `DuckDb`, `CurrentDb`; дакинг портала (−12 дБ для `Menu/Space/Biome/Flight` на 60–80 мс, возврат с начала release за 0.8 с; `UI` и `Portal` не дакаются) — по каталогу.
- `AudioEffectCompressor.Sidechain` существует, но не нужен: побочный канал требует отдельной шины-источника, поведение менее прозрачно и не тестируется без движка.

### 4.6. Пауза и `ProcessMode`

- `AudioDirector.ProcessMode = ProcessModeEnum.Always` (как у `WarpOverlay`), все его плееры — дети с `ProcessMode = Always` (наследуют) или явно: звук портала/меню/затуханий не должен замирать при `GetTree().Paused`.
- Сейчас игра `Paused` не использует; если появится пауза — по умолчанию оставлять эмбиент/меню играть, `StreamPaused = true` ставить только игровым слоям (`Flight`/`Combat`) или просто дакать их на −12 дБ (проще и без щелчков).
- Автолоады переживают `ChangeSceneToFile` (они на `/root`, а не в текущей сцене) — все плееры, банк, твины и текущее состояние живут в `AudioDirector`; сцена только зовёт API.

---

## 5. Производительность и бюджеты (Compatibility/ANGLE/RDP)

### 5.1. Бюджет кадра

- Кадр при 60 fps = 16.67 мс. Под RDP/ANGLE рендер уже плотный; аудио не должно добавлять больше **0.3 мс/кадр в среднем** и **0 аллокаций в установившемся режиме** (проверка: `GC.GetAllocatedBytesForCurrentThread()` до/после 120 кадров в отладочном прогоне; допустимый шум — только от не-аудио кода сцены).
- Оценка стоимости генератора (A2, один микшер, 44.1 кГц, 60 fps → 735 кадров/кадр): голос с табличным синусом/пилой + огибающей + одним SVF ≈ 10–30 нс на кадр; 6–10 голосов → **≈ 45–220 мкс/кадр**; наивный `MathF.Sin` на каждый сэмпл каждого голоса добавляет ~15–25 нс × 735 × голоса (6 голосов ≈ +90 мкс). Итог: 0.1–0.4 мс/кадр — 0.6–2.4 % бюджета 60 fps. **Замерить `Stopwatch` в S1** (лог: среднее/пик за 300 кадров, раз в 10 с или по флагу).
- Пре-бейк: 6–20 мс CPU на секунду аудио (одно ядро, оценка). S1-бейк (UI + портал ≈ 9.5 с аудио) ≈ 60–190 мс → приемлемо для `AudioDirector._Ready` (один раз за процесс, до первого кадра меню), но лучше разбить: UI-банк (30–100 мс) в `_Ready`, портальные стемы — там же (нужны к первому нажатию) или лениво при первом входе в меню; главное — уложиться в **≤ 150 мс** на старте. Тяжёлое (меню-лупы, космос, биомы) — `Task.Run` (Core-синтез без Godot!) → результат кладётся в `ConcurrentQueue<PcmClip>` → `AudioDirector._Process` забирает и создаёт `AudioStreamWav` на главном потоке. Никаких `Thread.Sleep`/`.Wait()`/`.Result` (AGENT §4.3).

### 5.2. Задержка и буферы

| Компонент | Значение | Комментарий |
|---|---|---|
| `audio/driver/output_latency` (project default) | 15 мс | фактическая задержка драйвера — `AudioServer.GetOutputLatency()`; **вызывать один раз при старте** (документация: дорого) и писать в лог |
| WAV-плеер | output latency + драйвер (обычно 15–40 мс суммарно) | незаметно для UI-клика/портала |
| Генератор `BufferLength = 0.25–0.35` с | до 250–350 мс задержки параметра | для дроуна/гула/эмбиента приемлемо |
| Запас на хитч | `BufferLength` секунд | 0.25 с = выживает фриз до ~250 мс; 0.35 с = до ~350 мс |
| Кольцевой буфер генератора | `BufferLength × MixRate × 8 Б` (float stereo) | 0.30 с × 44100 × 8 ≈ 106 КБ на слой |
| Scratch-буфер доливки | `Vector2[16384]` = 131 КБ (managed) | обязан вмещать весь кольцевой буфер (после хитча доливаем целиком) |

При 60 fps в установившемся режиме `GetFramesAvailable()` ≈ 735; после хитча — до ~11–15 тыс. кадров: доливка за один `_Process` может стоить 0.5–3 мс (одноразовый пик). Если это критично — ограничивать доливку за кадр (например, ≤ 4096 кадров) и допускать кратковременное недозаполнение, но проще дать буферу «догнаться» за один кадр (пик < 3 мс) и следить за `GetSkips() == 0`.

### 5.3. Память и число одновременных плееров

- **Бюджет RAM на PCM:** S1: UI 0.21 МБ + портал 0.84 МБ + генератор меню ~0.1–0.25 МБ (кольцо + scratch) ≈ **≤ 1.5 МБ**. S3: + полёт 1–2.5 МБ + космос 3–5.5 МБ (луп + события) ≈ **≤ 9 МБ**. S4: LRU-кэш биомов 2–3 шт. (≤ 4–6 МБ) + посадка 2–3 МБ. Всё, что больше, — lazy/выгрузка.
- **Плееры (узлы-дети `AudioDirector`):**

| Пул / слой | Кол-во `AudioStreamPlayer` | `MaxPolyphony` | Примечание |
|---|---:|---:|---|
| UI | 4 | 1–2 | hover/click/панели; rate-limit в `AudioDirector` (hover/type ≥ 30–35 мс) |
| SFX/события | 8 | 1 | бортовые события, искры, предупреждения; тревоги — по одному экземпляру на тип |
| Portal | 4 | 1 | absorb, hold-loop, impact, release (хвост) |
| Menu | 1 генератор (+1 запасной плеер под одноразовые пинги, если понадобится) | 1 | `Menu` шина |
| Flight (S3) | 4 | 1 | cockpit hum, engine thrust, boost, supercruise (лупы + один переходный) |
| Space (S3) | 1–2 (+ пул событий использует SFX-пул или свой 4) | 1 | луп + сонификация |
| Biome/Landing (S4) | 4 | 1 | биом-луп, посадка, ровер, шаги |
| **Итого** | **≈ 26–30 узлов** | | idle-узлы бесплатны; одновременно реально играют 6–14 |

- На каждый активный слой — свой буфер/позиция; общий нативный микшер движка легко тянет десятки потоков (WAV-плеер — это чтение PCM и ресемплинг, доли % CPU аудиопотока).

### 5.4. Хитчи, смена сцены, RDP

- **Что боится хитча:** только генератор (заполняется из главного потока). Пре-бейк WAV-плееры микшируются аудиопотоком движка и **продолжают играть**, даже если главный поток замер на 0.5–2 с (загрузка сцены, генерация `StarSystemModel.Create`, компиляция шейдера, GC-пауза).
- **Сцена-своп под порталом:** `WarpOverlay.ChangeSceneAbsorb` вызывает `GetTree().ChangeSceneToFile(...)` в фазе `Holding` (на пике), т.е. в одном из кадров портала главный поток может встать на 100–500+ мс (создание новой сцены, `BuildScene`, `StartLocalHost` с генерацией систем). Вывод: **все 4 стема портала — только пре-бейк WAV**; генераторы на этот момент либо не работают (меню-дроун гасится/дакается на absorb), либо имеют буфер ≥ 0.35 с и терпят. После свопа `hold_loop` продолжает играть без участия главного потока; `Release` → `portal_release` стартует сразу после возврата главного потока в `_Process` (сцена уже сменилась) — задержка в один кадр не слышна на фоне лупа.
- **`BeginAbsorb` + асинхронная загрузка (`Continue`)**: hold может длиться сколько угодно (диск, `LoadAsync`) — `portal_hold_loop` (2.0 с, бесшовный) крутится, пока не придёт `Release`/`SwapSceneAndRelease`; никаких таймеров «на глаз».
- **RDP/ANGLE:** аудиоподсистема не связана с рендером; на RDP звук может идти через перенаправление аудио (WASAPI) или отсутствовать (тогда драйвер может упасть в Dummy/ошибку) — `AudioDirector` не должен падать: `AudioServer.GetDriverName()` в лог при старте; если драйвер не открылся/`Dummy` (и это не movie) — `IsAvailable = false`, все методы no-op. Проверять оба сценария: `run-game.cmd --path . --quit-after 300` (реальный драйвер, окно) и `run-game.cmd --path . --audio-driver Dummy --quit-after 300` (логика без звука).
- **Movie Maker:** при `--write-movie` главный поток не «реальное время» (fixed fps, кадры рендерятся с переменной скоростью), а микшер Movie Writer синхронизирован с FPS; генератор в movie-режиме заполняется из `_Process`, который вызывается ровно по кадрам — при `buffer_length` 0.25–0.35 с и `--fixed-fps 60` запас 15–21 кадр, underrun'ов быть не должно; после прогона проверять `GetSkips() == 0` в логе.

### 5.5. Потокобезопасность

- Главный поток: все вызовы Godot API (`AudioStreamWav`, `AudioStreamPlayer`, `AudioServer`, `WarpOverlay`-сигналы, `CreateTween`, `_Process`-доливка генератора). `AudioStreamGeneratorPlayback.GetFramesAvailable/PushBuffer` из главного потока — штатно (внутренний ring buffer потокобезопасен); **не** оборачивать в `AudioServer.Lock()/Unlock()`.
- Рабочие потоки (`Task.Run`): только чистый Core-синтез (`PcmBuffer`/`byte[]`), без обращения к Godot-объектам и без `Log`-вызовов из горячего цикла (логировать результат на главном потоке). Передача результата — через `ConcurrentQueue` + опрос в `_Process` (или `CallDeferred`, но очередь проще и без аллокаций-замыканий на каждый кадр).
- Никаких общих мутабельных статических буферов между потоками; каждый бейк-джоб — свой `DeterministicRandom` и свои массивы.

---

## 6. `AudioDirector` — постоянный autoload

### 6.1. Ответственность

1. Создаёт/проверяет шины и эффекты (`AudioBusSetup`), применяет громкости/mute/дакинг.
2. Держит банк пре-бейкнутых `AudioStreamWav` (кэш `Dictionary<id, AudioStreamWav>` + метаданные: шина, базовый dB, loop, длительность, категория), пул одноразовых плееров, лупы-плееры, (S3+) генераторы.
3. Управляет состояниями (`SetState`) и переходами (синхронизация с `WarpOverlay`): кроссфейды эмбиента, дакинг, запуск стемов портала.
4. Принимает per-frame параметры от сцены (`SetEngineLoop(...)`) — без ссылок на сцену и без её типов.
5. Хранит/применяет настройки громкости и mute (`user://audio.cfg`), предоставляет API для `SettingsPanel` (S5).
6. Диагностика: драйвер, частота, задержка, `GetSkips()`, число активных плееров, размер банка (лог один раз при старте + по запросу).
7. Безопасен без сцены, без `WarpOverlay`, без звукового устройства и в headless; в headless-smoke (не movie) — не синтезирует и не создаёт плееры.

### 6.2. Файловая структура (предложение)

```
src/Core/Audio/                      namespace DarkSpace.Core.Audio (net8.0, БЕЗ Godot; виден UnitTests)
  PcmBuffer.cs                       readonly-контейнер: float[] (interleaved или L/R), SampleRate, Channels, Frames; срезы/Span
  PcmEncoder.cs                      float → 16-bit LE byte[]: clamp, округление, (опц.) TPDF-дизер; обратно — для тестов
  PcmWavWriter.cs                    RIFF/WAVE-заголовок + данные (для дампов в тестах; без System.IO в горячем коде)
  Dsp/Wavetable.cs                   таблицы синуса/пилы/треугольника/пульса, band-limited варианты
  Dsp/Oscillator.cs                  фазовый аккумулятор, glide/вибрато, FM (carrier/modulator ratio, индекс)
  Dsp/Noise.cs                       white/pink/brown/velvet/sample&hold на DeterministicRandom
  Dsp/Envelope.cs                    ADSR, expDecay, Hann/окна, Smooth01, fadeIn/fadeOut
  Dsp/Filters.cs                     OnePole LP/HP, DCBlocker, SVF/TPT (LP/BP/HP, Q), Biquad
  Dsp/Waveshaper.cs                  tanh/softclip, Crush(bits, hold), PS1-«клей» LP
  Dsp/SimpleFx.cs                    comb/allpass реверб, дилей, хор, панорама, equal-power pan
  Dsp/LoopTools.cs                   MakeSeamless (кроссфейд хвоста в начало), NormalizePeak, NormalizeRms, RemoveDc
  Dsp/PcmOps.cs                      Mix, ApplyGain, SoftLimit, Concat, Crossfade
  Synth/AudioSeeds.cs                именованные соли/константы сидов (UI, menu, portal, …)
  Synth/UiSynth.cs                   рецепты UI → PcmBuffer
  Synth/PortalSynth.cs               absorb / hold_loop / impact / release
  Synth/MenuSynth.cs                 (если пре-бейк) menu_ambience и др.
  Synth/MixVoices.cs                 (A2) голоса реального времени: Render(Span<Vector2>) (для генератора)
  Bank/AudioClip.cs                  PcmBuffer + Loop + Bus + BaseDb + Id
  Bank/AudioBankBuilder.cs           сборка P0-банка (какие клипы, какие сиды) — чистая функция

src/Audio/                           namespace DarkSpace.Audio (основная сборка DarkSpace, Godot-слой)
  AudioDirector.cs                   autoload Node (/root/AudioDirector)
  AudioDirector.tscn                 одна нода Node + скрипт (по образцу WarpOverlay.tscn)
  AudioBusSetup.cs                   шины, эффекты, таблица Trim/групп, ApplyBusDb
  AudioDiagnostics.cs                снимок диагностики (struct) + лог при старте
  PcmStreamFactory.cs                PcmBuffer → AudioStreamWav (+ loop-поля), кэш
  OneShotPool.cs                     пул AudioStreamPlayer: Play(stream, bus, volumeDb, pitchScale) c rate-limit
  LoopChannel.cs                     обёртка плеера-лупа: fade in/out, target volume, смена потока кроссфейдом
  ProceduralLayer.cs                 (S3+) генератор: Fill() из _Process, scratch Vector2[], контроль GetSkips()
  AudioSettingsStore.cs              ConfigFile user://audio.cfg, Load/Save, clamp
  AudioState.cs                      enum AudioState, UiSoundId, SfxId, AudioBusId/группы
```

Почему так: `src/Core/Audio/**` автоматически попадает в `DarkSpace.Core.csproj` (SDK-глоб) и недоступен основной сборке напрямую как исходники (`<Compile Remove="src/Core/**/*.cs" />`), но доступен через ссылку `DarkSpace.csproj → DarkSpace.Core`; `tests/UnitTests` ссылается на `DarkSpace.Core` и получает все DSP-классы без Godot. `src/Audio/**` попадает в `DarkSpace.csproj` автоматически. Ничего в существующих `.csproj` менять не нужно.

### 6.3. Регистрация autoload

`project.godot` (правка на этапе S1; `AudioDirector` — **после** `WarpOverlay`, чтобы в `_Ready` уже существовал `/root/WarpOverlay`):

```ini
[autoload]

Ps1Overlay="*res://src/UI/Overlays/Ps1Overlay.tscn"
WarpOverlay="*res://src/UI/Overlays/WarpOverlay.tscn"
AudioDirector="*res://src/Audio/AudioDirector.tscn"
```

Секцию `[audio]` в `project.godot` **не добавляем**: дефолты (44.1 кГц, `output_latency=15`, `default_bus_layout` отсутствует → Master) нас устраивают, шины строятся кодом. `AudioDirector.tscn`:

```ini
[gd_scene load_steps=2 format=3]

[ext_resource type="Script" path="res://src/Audio/AudioDirector.cs" id="1_audio"]

[node name="AudioDirector" type="Node"]
process_mode = 3
script = ExtResource("1_audio")
```

(`process_mode = 3` = `Always`; как у `WarpOverlay` можно и в `_Ready`: `ProcessMode = ProcessModeEnum.Always`.)

### 6.4. Guard headless / movie / отсутствующего драйвера

```csharp
private static bool ComputeAudioEnabled(out string reason)
{
    // Movie Maker пишет звук в AVI/OGV/WAV — в этом режиме звук обязателен,
    // даже если рендер headless/dummy.
    if (OS.HasFeature("movie"))
    {
        reason = "movie";
        return true;
    }

    if (string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase))
    {
        reason = "headless";
        return false;
    }

    if (string.Equals(AudioServer.GetDriverName(), "Dummy", StringComparison.OrdinalIgnoreCase))
    {
        reason = "dummy-driver";
        return false;
    }

    reason = AudioServer.GetDriverName();
    return true;
}
```

- `DisplayServer.GetName() == "headless"` — тот же приём, что уже используется в `SettingsPanel.SetupFullscreenRow`; `AudioServer.GetDriverName()` возвращает `"Dummy"` при `--headless` или `--audio-driver Dummy` (по документации `--headless` сам ставит Dummy-драйвер).
- При `IsAvailable == false`: `_Ready` пишет один `Log.Info("Audio", $"Звук отключён: {reason}")`, **не** создаёт шины/банк/плееры; все публичные методы — ранний `return` (или возврат дефолта). Headless-smoke не тратит время на синтез, лог чистый.
- При `IsAvailable == true`: `Log.Info("Audio", $"driver={AudioServer.GetDriverName()} mix={AudioServer.GetMixRate()} Hz latency={AudioServer.GetOutputLatency():0.0} ms")` (один раз, не каждый кадр).

### 6.5. Синхронизация с `WarpOverlay`

**Рекомендуемый способ — аддитивные сигналы в `WarpOverlay`** (на этапе S2; поведение и тайминги не меняются, старые вызовы работают как раньше):

```csharp
// Добавить в WarpOverlay (namespace DarkSpace.UI.Overlays):
[Signal] public delegate void TransitionStartedEventHandler(float absorbSeconds, float releaseSeconds);
[Signal] public delegate void TransitionPeakEventHandler();          // портал непрозрачен; эмитится ДО onPeak/onOpaque
[Signal] public delegate void TransitionReleaseStartedEventHandler(float releaseSeconds);
[Signal] public delegate void TransitionCompletedEventHandler();    // раскрытие завершено (после сброса состояния)
[Signal] public delegate void TransitionStoppedEventHandler();      // Stop() / принудительный сброс
```

Точки эмиссии (по текущему коду `WarpOverlay.cs`): `StartAbsorbPhase` → `Started`; в `Absorbing` при `t >= 1` (ветка перехода в `Holding`) — `Peak` **до** вызова `onPeak/onOpaque` (потому что `onOpaque`/`onPeak` могут синхронно вызвать `Release`/`SwapSceneAndRelease` → `BeginReleasePhase`); `BeginReleasePhase` → `ReleaseStarted`; в `Releasing` при `t >= 1` → `ResetPlayback()`, затем `Completed` (до `onComplete`); `Stop()` → `Stopped` (если не `Idle`). `ResetPlayback` из других мест не эмитит.

`AudioDirector._Ready`:

```csharp
_warp = GetNodeOrNull<WarpOverlay>("/root/WarpOverlay");
if (_warp != null && _warp.HasSignal(WarpOverlay.SignalName.TransitionStarted))
{
    _warp.Connect(WarpOverlay.SignalName.TransitionStarted, Callable.From<float, float>(OnTransitionStarted));
    _warp.Connect(WarpOverlay.SignalName.TransitionPeak, Callable.From(OnTransitionPeak));
    _warp.Connect(WarpOverlay.SignalName.TransitionReleaseStarted, Callable.From<float>(OnTransitionReleaseStarted));
    _warp.Connect(WarpOverlay.SignalName.TransitionCompleted, Callable.From(OnTransitionCompleted));
    _warp.Connect(WarpOverlay.SignalName.TransitionStopped, Callable.From(OnTransitionStopped));
}
```

Действия звука (по `docs/audio-soundscape.md` §3.3): `OnTransitionStarted(A, R)` — дакинг эмбиента −12 дБ за 60–80 мс, старт `portal_absorb` (стем масштабируется по `A`; если `A ≠ 0.35`, либо заранее бейкать под дефолт, либо проигрывать с `PitchScale = 0.35/A` — для дефолтных 0.35/0.35/0.06 всё совпадает 1:1); `OnTransitionPeak()` — `impact` + старт/продолжение `portal_hold_loop` (луп, `MaxPolyphony=1`, `LoopMode=Forward`); `OnTransitionReleaseStarted(R)` — старт `portal_release` (хвост 1.6 с звучит уже в новой сцене), гашение hold-лупа равномощно за 40 мс; `OnTransitionCompleted()` — докат хвоста, возврат эмбиента (0.15 с задержки, 0.8 с подъём); `OnTransitionStopped()` — жёсткое затухание стемов портала за 40 мс без хвоста, немедленное снятие дакинга. `BeginAbsorb` без ограничения hold: `Started` → absorb → `Peak` → hold-луп крутится бесконечно → `SwapSceneAndRelease`/`Release` → `ReleaseStarted` → … — покрывается теми же обработчиками.

**Запасной вариант без правки `WarpOverlay`** (если сигналы добавить нельзя): `AudioDirector._Process` опрашивает `_warp.IsPlaying`, `_warp.IsOpaque`, `_warp.IsTransitioning`:
- `IsPlaying` false→true → absorb start (длительность берём из `_warp.Duration`? там сумма всех фаз, не absorb; для дефолтов 0.35/0.06/0.35 — константы; для произвольных `Play(d)` — `absorb = release = 0.35·D`, `hold = 0.30·D`, как в `WarpOverlay.Play`);
- `IsOpaque` false→true → peak;
- `IsOpaque` true→false при `IsPlaying` → release start;
- `IsPlaying` true→false (после release) → completed;
- `IsPlaying` true→false без наблюдавшегося `IsOpaque` → `Stop()`/отмена (или очень короткий hold).
- **Краевой случай:** при `holdSeconds == 0` (например, `PlayAbsorb(..., holdSeconds: 0)` или `Play(d)` с `d = MinDuration*3`?) ветка `Absorbing → t>=1` сразу вызывает `BeginReleasePhase()` в том же кадре, и `IsOpaque` (`_phase == Holding && ...`) снаружи **никогда не станет true**. Тогда peak определяется по таймеру `absorbSeconds` (дефолт 0.35 с), а не по `IsOpaque`; для `BeginAbsorb` (бесконечный hold) `IsOpaque` наблюдаем. Поэтому сигналы надёжнее; опрос — только fallback.

### 6.6. Настройки и персистентность (S5, API закладываем сразу)

`user://audio.cfg` (фактически `%APPDATA%\Godot\app_userdata\Dark Space\audio.cfg`), `ConfigFile`:

```ini
[audio]
master=0.8
music=0.7
ambience=0.8
sfx=0.9
ui=0.8
muted=false
```

- `Load`: `Error err = _cfg.Load("user://audio.cfg");` `FileNotFound`/`ParseError` → дефолты (и один `Log.Warning` при ошибке парсинга); значения `Mathf.Clamp(v, 0f, 1f)`. `Save`: `_cfg.Save("user://audio.cfg")` — по завершении изменения (или дебаунс 0.5 с / при закрытии панели), не на каждый кадр движения ползунка.
- Применение: `SetGroupVolume(AudioGroup group, float linear01)` → пересчёт `effectiveDb` для шин группы + `SetBusMute` при нуле; `Muted = true` → `AudioServer.SetBusMute(masterIdx, true)` (или отдельный `−80 дБ`, чтобы `GetBusPeakVolume*` не врал; mute достаточно).
- `SettingsPanel` (S5) вызывает только `AudioDirector` (`SetGroupVolume`, `Muted`, `PlayUi(UiSound.Click/Back)`); `AudioDirector` не знает про `SettingsPanel` — односторонняя зависимость. В тестах без БД/диска `Load` можно отключить параметром/переменной окружения (например, `AudioSettingsStore.Load(path)` — путь параметром, тестируется в Core-независимой обёртке; лучше — чистый `AudioMixMath` в `src/Core/Audio/` с формулой `effectiveDb` и таблицей групп, покрытый unit-тестами).

### 6.7. API (эскиз; XML-документация обязательна для всех public-членов)

```csharp
namespace DarkSpace.Audio;

/// <summary>Постоянный аудиодиректор (autoload <c>/root/AudioDirector</c>): шины, банк, состояния, портал, настройки.</summary>
public partial class AudioDirector : Node
{
    /// <summary>Единственный экземпляр (null до _Ready / в headless-выключенном состоянии методы всё равно безопасны).</summary>
    public static AudioDirector? Instance { get; private set; }

    /// <summary>false в headless smoke (кроме movie): синтез и плееры не создаются, все методы — no-op.</summary>
    public bool IsAvailable { get; private set; }

    /// <summary>Текущее логическое состояние звука (Menu / Flight / Planet / Underwater / Docked / None).</summary>
    public AudioState State { get; private set; }

    /// <summary>Сменить состояние: кроссфейд эмбиента/музыки, эффекты шин (LowPass/Reverb), при необходимости — новый сид.</summary>
    /// <param name="state">Целевое состояние.</param>
    /// <param name="seed">Сид мира/планеты для процедурных вариаций (0 — оставить текущий/дефолтный).</param>
    /// <param name="fadeSeconds">Длительность кроссфейда; 0 — использовать дефолт состояния.</param>
    public void SetState(AudioState state, ulong seed = 0UL, float fadeSeconds = -1f);

    /// <summary>Короткий UI-звук из банка (шина UI, джиттер высоты/панорамы, rate-limit на hover/type).</summary>
    public void PlayUi(UiSoundId id, float volumeOffsetDb = 0f);

    /// <summary>Одноразовый игровой SFX из пула (шина зависит от категории id).</summary>
    public void PlaySfx(SfxId id, float volumeDb = 0f, float pitchScale = 1f);

    /// <summary>Обновить параметры двигателя/суперкруиза (S3); вызывается сценой полёта раз в кадр или по изменению.</summary>
    /// <param name="thrust01">0..1 — текущая тяга/газ.</param>
    /// <param name="speed01">0..1 — доля максимальной скорости.</param>
    /// <param name="supercruise">Активен ли суперкруиз.</param>
    public void SetEngineLoop(float thrust01, float speed01, bool supercruise);

    /// <summary>Порционная смена параметров «живого» слоя (S3+, если используется генератор): 0..1.</summary>
    public void SetLayerControl(AudioLayerId layer, float value01);

    /// <summary>Плавно изменить громкость пользовательской группы (Master/Музыка/Эмбиент/Эффекты/Интерфейс).</summary>
    public void SetGroupVolume(AudioGroupId group, float linear01, bool save = true);

    /// <summary>Текущая пользовательская громкость группы (0..1).</summary>
    public float GetGroupVolume(AudioGroupId group);

    /// <summary>Глобальное «молчание» (Master mute), сохраняется в user://audio.cfg.</summary>
    public bool Muted { get; set; }

    /// <summary>Временно приглушить группу шин (например, эмбиент под порталом/модалкой) на offsetDb за seconds.</summary>
    public void Duck(AudioGroupId group, float offsetDb, float seconds);

    /// <summary>Запустить/остановить луп-эмбиент по id (S2–S4: меню, космос, биом).</summary>
    public void SetAmbience(AmbienceId id, ulong seed, float fadeSeconds = 0.8f);

    // Вызываются из обработчиков сигналов WarpOverlay (или fallback-опроса) — см. §6.5.
    /// <summary>Начало перехода: дакинг эмбиента и запуск absorb-стема.</summary>
    public void OnTransitionStarted(float absorbSeconds, float releaseSeconds);

    /// <summary>Пик перехода (портал непрозрачен): impact + hold-луп.</summary>
    public void OnTransitionPeak();

    /// <summary>Начало раскрытия: release-стем, гашение hold-лупа.</summary>
    public void OnTransitionReleaseStarted(float releaseSeconds);

    /// <summary>Раскрытие завершено: возврат эмбиента.</summary>
    public void OnTransitionCompleted();

    /// <summary>Переход отменён (Stop): жёсткое гашение стемов портала.</summary>
    public void OnTransitionStopped();

    /// <summary>Снимок диагностики: драйвер, частота, задержка, skips, активные плееры, размер банка (байт).</summary>
    public AudioDiagnostics GetDiagnostics();
}

public enum AudioState { None, Menu, Flight, Planet, Underwater, Docked }
public enum AudioGroupId { Master, Music, Ambience, Effects, Ui }
public enum UiSoundId { Hover, Click, Confirm, Back, Denied, Error, PanelOpen, PanelClose, Reroll, ToggleOn, ToggleOff, MapPing, TargetLock, Toast }
public enum SfxId { /* DockingClamps, SupercruiseEngage, SupercruiseDisengage, WarningLowFuel, WarningOverspeed, HullHeat, Touchdown, … — расширяется по каталогу */ }
public enum AmbienceId { None, Menu, Space, PlanetBiome /* + параметр биома сидом */, Underwater, Docked }
public enum AudioLayerId { Engine, Supercruise, SpaceBed, MenuPad, Portal }
```

Поведение и гарантии:

- Все public-методы вызываются только из главного потока; при `IsAvailable == false` — мгновенный `return` (никаких исключений, никаких `null`-разыменований); при отсутствии `WarpOverlay`/сцены — работают (состояние по умолчанию `None`, портальные обработчики можно звать напрямую).
- Повторный `SetState` в то же состояние — no-op (если сид не изменился); смена сида в меню (`RefreshBackground`) → кроссфейд вариации за 0.8 с без перезапуска сцены.
- `PlayUi`: джиттер высоты/панорамы — из `DeterministicRandom(0x5549_0001UL, counter)` (счётчик вызовов — часть звукового, не игрового состояния); rate-limit на `Hover`/`Type` (≥ 30 мс) и `MaxPolyphony`; громкость `BaseDb + volumeOffsetDb` (клип может быть нормализован).
- `_ExitTree`: `Kill()` твинов, `Stop()` плееров, отписка от сигналов `WarpOverlay`, `Instance = null`.
- Никакой сцены в полях: `AudioDirector` не хранит ссылок на `MainMenu`/`SystemFlightView`/их типы — только `WarpOverlay` (autoload) и собственные узлы.

### 6.8. Диаграмма последовательности (меню → «Новая игра» → полёт → Esc → меню)

```
MainMenu._Ready ──► AudioDirector.SetState(Menu, planet.Seed) ──► кроссфейд Menu-дроуна (генератор), режим «меню»
Кнопка/клик     ──► AudioDirector.PlayUi(Hover/Click)          ──► пул UI (шина UI, сухо)
«Новая игра»    ──► WarpOverlay.ChangeSceneAbsorb(scene, 0.35, 0.06, 0.35)
  ├─ TransitionStarted(0.35, 0.35) ──► дакинг эмбиента −12 дБ (60–80 мс) + старт portal_absorb (WAV, Portal)
  ├─ (0.35 с) TransitionPeak         ──► impact + portal_hold_loop (WAV-луп, Portal); сцена меняется под порталом
  ├─ (0.06 с) TransitionReleaseStarted(0.35) ──► portal_release (WAV + хвост 1.6 с), hold-луп гаснет за 40 мс
  └─ (0.35 с) TransitionCompleted    ──► хвост докатывается; SystemFlightView._Ready → SetState(Flight, worldSeed)
SystemFlightView._Process ──► SetEngineLoop(thrust01, speed01, supercruise) (каждый кадр/по изменению)
Esc ──► WarpOverlay.ChangeSceneAbsorb(MainMenu, …) ──► тот же цикл; новый Menu-эмбиент поднимается с 0.15 с / 0.8 с
```

---

## 7. Тестирование и верификация без звукового железа

Звук нельзя «послушать» под RDP/в CI — проверяем числами, спектром и логами. Временные файлы — только с префиксом `zz_auda_*` (в `%TEMP%` или `C:\Users\DartPower\AppData\Local\Temp\opencode`), удалять после проверки.

### 7.1. Unit-тесты чистого DSP (`tests/UnitTests`, xUnit, без движка)

Тестируется `DarkSpace.Core.Audio` (ссылка на `DarkSpace.Core` уже есть). Обязательный набор:

| Тест | Что проверяет | Критерий |
|---|---|---|
| `PcmEncoderTests` | clamp/round/LE-упаковка | +1.0 → 32767, −1.0 → −32768, 0 → 0; байты little-endian; round-trip `float→short→float` в пределах 1/32768 |
| `OscillatorTests` | частота/фаза | sine 440 Гц, 1 с, 44100: число переходов через ноль = 880 ± 2; рендер одним куском == рендер кусками по 735 кадров (побитово) |
| `NoiseDeterminismTests` | SplitMix64-шум | одинаковый сид → идентичный массив; разные сиды → отличие; mean ≈ 0, RMS в ожидаемых пределах; никакого `System.Random` (статический анализ/ревью) |
| `EnvelopeTests` | ADSR/окна | старт/конец ≤ 1e-4, нет `NaN/Inf`, монотонность атаки |
| `FilterTests` | SVF/OnePole/DCBlocker | ограниченный вход → ограниченный выход (нет взрыва при Q ≤ 10, fc в пределах 20…18000 Гц при 44100); LP 1 кГц ослабляет 8 кГц ≥ 12 дБ относительно 200 Гц; DC-блокер убирает константу за 0.5 с до < −40 дБ |
| `WaveshaperTests` | tanh/softclip/Crush | выход в пределах потолка; нечётная симметрия; Crush квантует в 2^bits уровней |
| `LoopSeamTests` | `LoopTools.MakeSeamless` | скачок на шве `|x[N−1]−x[0]|` не больше типичного межсэмплового шага в теле (×1.5); RMS окна 5 мс до/после шва отличается ≤ 3 дБ; хвост кроссфейда не пропадает |
| `MixerTests` | сумма/громкость/клип | сумма двух клипов с коэффициентами совпадает с аналитикой (допуск 1e-6); soft-limit не превышает потолок; нет аллокаций в `Render` (по возможности) |
| `GoldenFingerprintTests` | отпечатки P0-рецептов | два прогона одного сида → одинаковый FNV-1a/SHA-256 от PCM16; пины для `ui_hover`, `ui_click`, `portal_absorb`, `portal_hold_loop`, `portal_release`, `impact`. Побайтовый golden — на фиксированном рантайме (Windows x64 .NET 8); для других платформ — только инварианты с допуском (см. §3.3 о ULP `MathF`) |
| `AudioMixMathTests` | формулы громкости | `linear 0 → −80 дБ + mute`, `linear 1 → TrimDb`, `duck` складывается, clamp; таблица групп → шины |
| `NoExternalAudioAssetsTests` | правило «всё процедурно» | в `assets/`, `src/`, корне проекта нет `*.wav, *.ogg, *.mp3, *.flac, *.opus, *.mid, *.aiff` (исключены `refs`, `.godot`, `bin`, `obj`, `.git`) |

Плюс регресс: `SimulationReplayTests`, golden-снимки и `Save*`-тесты не должны меняться — аудио не входит в симуляцию/снимок/сейв.

### 7.2. Дамп PCM в WAV для анализа (вне движка)

- В Core есть `PcmWavWriter` (RIFF/WAVE 16-bit) — им пользуется тест/утилита, когда задана переменная окружения `DARKSPACE_AUDIO_DUMP=<каталог>` (в обычном CI ничего не пишется). Файлы — `zz_auda_<id>.wav`. Альтернатива в движке: `AudioStreamWav.SaveToWav(ProjectSettings.GlobalizePath("user://zz_auda_x.wav"))` для отладки (не для IMA ADPCM/QOA; расширение `.wav` дописывается само).
- Локальный инструментарий проверен: `ffmpeg`/`ffprobe` (`C:\Users\DartPower\scoop\shims\`), Python 3.11 (`C:\Python311\python.exe`).

Примеры команд (cmd/PowerShell):

```bat
ffprobe -v error -show_entries stream=codec_name,sample_rate,channels,duration,bits_per_sample -of default=nw=1 zz_auda_ui_click.wav
ffmpeg -hide_banner -nostats -i zz_auda_ui_click.wav -af volumedetect -f null -
ffmpeg -hide_banner -nostats -i zz_auda_portal_absorb.wav -af astats=metadata=0:reset=0 -f null -
ffmpeg -hide_banner -nostats -i zz_auda_menu_bed.wav -af ebur128=peak=true -f null -
ffmpeg -hide_banner -nostats -i zz_auda_menu_bed.wav -af silencedetect=noise=-50dB:d=0.2 -f null -
ffmpeg -hide_banner -y -i zz_auda_menu_bed.wav -lavfi showspectrumpic=s=1024x512:legend=1 zz_auda_menu_bed_spec.png
```

Что смотреть:
- `volumedetect`: `mean_volume`, `max_volume` — сверять с целевыми RMS/пиком рецепта (например, `ui_hover` пик −20 dBFS, `menu_ambience` RMS −24 dBFS);
- `astats`: `DC offset` (цель < 0.001), `Peak level dB` (≤ −1 dBFS на буфере; после шинного микса ≤ −1 dBFS на Master), `RMS level dB`, `Flat factor`/`Peak count`/`Number of Infs` (клиппинг/перегруз — `Flat factor` не должен быть большим; отсутствие `NaN/Inf`), `Min/Max level`;
- `ebur128`: интегрированная громкость LUFS и True peak для длинных лупов/меню; сравнивать между версиями рецепта;
- `silencedetect`: для one-shot'ов — тишина в хвосте после планового затухания; для «тихого космоса» — отсутствие неожиданных громких участков;
- `showspectrumpic`: визуальный контроль полосы/тональности (например, райзер портала — рост ВЧ к пику; космос-эмбиент — НЧ-«wash» с редкими узкополосами).

Шов лупа (Python stdlib, без numpy):

```python
# zz_auda_seam.py  — python zz_auda_seam.py zz_auda_portal_hold_loop.wav
import math, struct, sys, wave

def stats(path):
    with wave.open(path, "rb") as w:
        n, sr, ch, sw = w.getnframes(), w.getframerate(), w.getnchannels(), w.getsampwidth()
        assert sw == 2, "ожидается 16-bit PCM"
        raw = w.readframes(n)
    s = struct.unpack("<%dh" % (len(raw) // 2), raw)
    win = max(1, int(sr * 0.005) * ch)
    rms = lambda a: math.sqrt(sum(x * x for x in a) / max(1, len(a))) / 32768.0
    body = rms(s)
    head, tail = rms(s[:win]), rms(s[-win:])
    # нормированный скачок на стыке конца и начала
    jump = abs(s[0] - s[-1]) / 32768.0
    # типичный шаг внутри файла (медиана |Δ| по выборке каждые 16 сэмплов)
    steps = sorted(abs(s[i + ch] - s[i]) / 32768.0 for i in range(0, len(s) - ch, 16))
    med = steps[len(steps) // 2]
    print(f"{path}: frames={n} sr={sr} ch={ch} body_rms={body:.5f} head_rms={head:.5f} "
          f"tail_rms={tail:.5f} jump={jump:.5f} median_step={med:.5f}")

for p in sys.argv[1:]:
    stats(p)
```

Критерии шва: `jump ≤ 1.5 × median_step` (или ≤ −50 dBFS для тихих лупов), `head_rms` и `tail_rms` в пределах ±3 дБ от `body_rms` и друг от друга. Для лупов, собранных `MakeSeamless` (равномощный кроссфейд), это выполняется по построению — тест страхует регресс.

### 7.3. Проверка в движке (headless / окно / Dummy)

1. `dotnet build DarkSpace.sln` — 0 предупреждений/ошибок (на этапе реализации).
2. `dotnet test tests/UnitTests/UnitTests.csproj` и `tests/IntegrationTests` — зелёные.
3. Headless-smoke: `tools\run-game.cmd --headless --path . --quit-after 120` и `tools\run-game.cmd --headless --path . res://src/Gameplay/Ship/SystemFlightView.tscn --quit-after 120` — код возврата 0; в логе нет `ERROR`, `Exception`, `AudioStream`; ровно одна строка `[Audio] Звук отключён: headless` (или `dummy-driver`). Проверяется, что autoload не ломает сцены без звука.
4. Оконный прогон без звукового устройства: `tools\run-game.cmd --path . --audio-driver Dummy --quit-after 300` — `AudioDirector` видит `Dummy` (не movie) → отключается, лог чистый; проверяет ветку «драйвер недоступен» при живом рендере.
5. Оконный прогон с реальным драйвером (RDP): `tools\run-game.cmd --path . --quit-after 600` — в логе `driver=WASAPI mix=44100 Hz latency=… ms`, нет `ERROR`, `skips=0`. Ручная проверка «на слух» — если есть куда вывести звук; иначе п. 7.5.

### 7.4. Логи и диагностика

- При старте (если звук включён): одна строка `Log.Info("Audio", $"driver=… mix=… latency=…")`; `IsAvailable=false`: одна строка причины.
- Генераторы (S1 меню, S3): раз в секунду проверять `_playback.GetSkips()`; при первом росте — `Log.Warning("Audio", "generator underrun: skips=N, buffer=…s")` (rate-limit не чаще 1 раза в 10 с); в `GetDiagnostics()` — суммарные skips, среднее/пиковое время `Fill()` за окно, число активных плееров, байты банка. В тестах/логах ищем `skips=0`.
- Ошибки `AudioServer`/`AudioStream` движок печатает сам в stderr — grep по логу обязателен.

### 7.5. `--write-movie`: «микрофон» для реального микса

Movie Maker пишет звук в файл, минуя аудиоустройство:

```bat
tools\run-game.cmd --path . --write-movie "%TEMP%\zz_auda_transition.avi" --fixed-fps 60 --quit-after 90
ffprobe -v error -show_entries stream=codec_type,codec_name,sample_rate,channels -of compact "%TEMP%\zz_auda_transition.avi"
ffmpeg -hide_banner -nostats -i "%TEMP%\zz_auda_transition.avi" -vn -af astats=metadata=0:reset=0 -f null -
ffmpeg -hide_banner -y -i "%TEMP%\zz_auda_transition.avi" -vn -lavfi showspectrumpic=s=1024x512:legend=1 "%TEMP%\zz_auda_transition_spec.png"
```

- Проверяем: в AVI есть аудиопоток PCM (частота = Mix Rate Movie Writer, делится на FPS; каналы — stereo); `astats` — не тишина, RMS в ожидаемом диапазоне, пик ≤ −1 dBFS, DC ≈ 0; спектрограмма — райзер на 0…0.35 с, «полка» на 0.35…0.41 с, спад/хвост после 0.41 с.
- Для покадровой привязки удобнее PNG-секвенция + WAV (`--write-movie "%TEMP%\zz_auda_frames\frame.png"` → рядом `frame.wav`) — WAV анализируется теми же командами/скриптом шва; кадры/файлы удалить после проверки.
- Важно: guard `ComputeAudioEnabled()` при `OS.HasFeature("movie")` возвращает `true`, поэтому в movie-режиме звук синтезируется и пишется, даже если рендер запущен без «настоящего» аудиоустройства. Если `--write-movie` комбинируется с `--headless`, кадры будут пустыми (dummy-рендер), а звук — зависеть от сборки; для проверки звука использовать оконный `gl_compatibility`-запуск (как в существующих movie-проверках проекта).
- После прогона в логе проверяем `skips=0` (для генераторов) и отсутствие `ERROR`.

### 7.6. Захват реального выхода движка (опционально, S2+)

`AudioEffectCapture` на `Master` (перед лимитером или после — по задаче) позволяет из кода/теста получить `Vector2[] pcm = capture.GetBuffer(frames)` (float −1..1) и, например, посчитать RMS/пик/склеить в WAV. Полезно для авто-проверки «портал отыграл» без movie-режима; в продакшене эффект не держать (лишняя память/CPU).

### 7.7. Definition of Done для аудио-этапа

- [ ] `dotnet build DarkSpace.sln` — 0 предупреждений/ошибок; `dotnet test` (unit + integration) — зелёные, включая новые `*Audio*Tests`; старые golden/реплей не изменились.
- [ ] Headless-smoke меню и `SystemFlightView` — без ошибок, одна строка о статусе звука.
- [ ] Movie-прогон 60–90 кадров: аудиодорожка не пустая, уровни/пики/DC в норме, `skips=0`.
- [ ] Нет внешних аудиофайлов (`NoExternalAudioAssetsTests`), нет `System.Random`/`GD.Rand*` в рецептах, нет `GD.Print`/`Console.WriteLine`.
- [ ] Временные `zz_auda_*` удалены; `MEMORY.md`/README обновлены (на этапе реализации).

---

## 8. Дорожная карта (S1–S5)

Оценки трудоёмкости: S ≈ 0.5–1 день, M ≈ 1–2 дня, L ≈ 2–4 дня (без учёта плейтеста «на слух» и правок рецептов из `docs/audio-soundscape.md`).

### S1 — Фундамент: Core DSP + `AudioDirector` + шины + UI SFX + эмбиент меню (M/L)

**Новые файлы:** `src/Core/Audio/**` (PcmBuffer, PcmEncoder, PcmWavWriter, Dsp/*, Synth/UiSynth, Synth/MenuSynth или MixVoices, Bank/AudioClip, Bank/AudioBankBuilder), `src/Audio/**` (AudioDirector, AudioDirector.tscn, AudioBusSetup, PcmStreamFactory, OneShotPool, LoopChannel, ProceduralLayer, AudioSettingsStore-заглушка, AudioState, AudioDiagnostics), `tests/UnitTests/AudioDspTests.cs` (+ по файлу на группу из §7.1).
**Правки существующего (минимальные, на этапе реализации):** `project.godot` (autoload `AudioDirector`), `MainMenu.cs` (в `_Ready`/`RefreshBackground` — `SetState(Menu, planet.Seed)`, на кнопках/панелях — `PlayUi`), `SettingsPanel.cs`/`MainMenu.cs` — звуки клика/закрытия/перегенерации.
**Содержимое:** шины + Master-лимитер; guard headless/movie; UI-банк (hover, click, confirm, back, denied, error, panel open/close, reroll, toggle); меню-дроун: генератор A2 с Core-микшером по рецепту `menu_ambience` (упрощённый набор слоёв, эволюция по сиду планеты) с fallback на короткий пре-бейк, если генератор не укладывается в бюджет; диагностика/лог; `AudioDirector` API без портала/двигателя (no-op заглушки).
**Приёмка:** unit-тесты зелёные; старт `AudioDirector._Ready` ≤ 150 мс (замер в лог); дрожание кадра меню без изменений (сравнить FPS/время кадра с выключенным и включённым звуком под RDP); `GC.GetAllocatedBytesForCurrentThread()` за 120 кадров меню — 0/мин; headless-smoke и movie-прогон меню (WAV/Avi не пустой); `skips=0` за 5 минут в меню.

### S2 — Портал: переход «голубого фрактального портала» (M)

**Зависит от:** S1; рецепты `portal_absorb/hold_loop/impact/release` (`docs/audio-soundscape.md` §3.3).
**Правки:** `WarpOverlay.cs` — 5 сигналов (§6.5), без изменения таймингов/поведения; `AudioDirector` — обработчики переходов, 4 портальных плеера, дакинг, план `hold` для `BeginAbsorb`; (если сигналы в `WarpOverlay` неприемлемы — fallback-опрос из §6.5 с оговоркой про `hold==0`).
**Приёмка:** movie-прогон «меню → Новая игра → Esc → меню»: спектр/огибающая соответствуют таймлайну absorb→impact/hold→release→хвост; в момент свопа сцены нет щелчка/обрыва (стемы — WAV, `skips=0`); «Продолжить» с искусственно медленной загрузкой: hold-луп крутится без разрыва до `Release`; `Stop()` глушит за 40 мс; UI-звуки поверх портала не дакаются; unit-тесты швов `portal_hold_loop` и огибающих `absorb/release`.

### S3 — Полёт: двигатель, суперкруиз, космос-эмбиент и сонификация «в духе NASA» (L)

**Зависит от:** S1–S2; рецепты `docs/audio-soundscape.md` §3.4–3.5.
**Новые файлы:** `Synth/FlightSynth.cs`, `Synth/SpaceSynth.cs`, `SpaceEventScheduler` (Core, детерминированный пуассоновский/по сиду планеты — только выбор звуков, без влияния на симуляцию), в `AudioDirector` — `SetEngineLoop`, `SetAmbience(Space)`, `SetState(Flight/Docked)`, эффект LP на `Flight`, пул `Space`-событий; при необходимости `ProceduralLayer` (A1/A2) для «живого» слоя; ленивый/фоновый бейк `space_ambience_loop`.
**Правки:** `SystemFlightView.cs` — в `_Process` после получения снимка: `AudioDirector.SetEngineLoop(...)` (тяга/скорость/`s.Supercruise`), `SetState` при стыковке/отстыковке/суперкруизе; `PlaySfx` на события снимка (`Notices`, стыковка, отказ суперкруиза).
**Приёмка:** «космос тихий»: RMS `space_ambience_loop` −44 dBFS, события не чаще 1/3 с, суммарный микс в полёте не громче меню; плавность двигателя без «ступенек» (проверить огибающую `PitchScale/VolumeDb` в movie-звуке); генератор (если используется): `skips=0` за 5 минут полёта, среднее время `Fill()` ≤ 0.3 мс/кадр (замер в лог); FPS под RDP не просел относительно S2 (сравнение по логу/счётчику кадров); unit-тесты формул сонификации и швов лупов; headless-smoke полёта чистый.

### S4 — Планеты: биомы, посадка, подводный мир, фауна (L)

**Зависит от:** S1–S3 (и, вероятно, от лендинга/биомов в `SystemFlightView`/`landing-plan.md` — реализовывать по мере появления состояний в коде).
**Новые файлы:** `Synth/BiomeSynth.cs`, `Synth/LandingSynth.cs`, `Synth/FaunaSynth.cs` (рецепты §3.6–3.7), LRU-кэш `AudioClip` в `AudioDirector` (≤ 2–3 активных биома), состояние `Planet/Underwater` с эффектами шин (§4.3).
**Правки:** сцены/аудио-адаптер полёта: `SetState(Planet, planetSeed)` при входе в атмосферу/посадке, `Underwater` при погружении, `PlaySfx` посадки/шагов/ровера, `SetAmbience(biome)`; `LowPass`/`Reverb` переключение.
**Приёмка:** переключение «космос → атмосфера → посадка → под водой → взлёт» без щелчков (кроссфейды 0.5–0.8 с; эффекты — плавным изменением `CutoffHz`); память банка ≤ бюджета (§5.3), замедления старта посадки нет (бейк на входе в атмосферу в фоне/лениво, с готовым переходным слоем); headless/movie проверки; unit-тесты биом-лупов/швов.

### S5 — Настройки громкости/mute + персистентность + полировка (M)

**Правки:** `SettingsPanel.tscn/.cs` (5 строк: Общая/Музыка/Эмбиент/Эффекты/Интерфейс + Mute; клавиатура/мышь; при необходимости `PanelHeight`), `AudioDirector` (`AudioSettingsStore`: `user://audio.cfg`, дебаунс сохранения, применение без перезапуска), `AudioMixMath` в Core + тесты (clamp, 0 → mute, группы), звуки открытия/закрытия панели/переключений.
**Приёмка:** изменение ползунка слышно сразу (или проверено через `GetBusVolumeDb`/`GetDiagnostics`), после перезапуска значения сохраняются; `Muted` глушит Master и переживает смену сцен; 0 % на группе не влияет на другие группы; ручной тест «тихий космос / громкая планета» и баланс шин; финальный прогон всех проверок §7 и обновление `MEMORY.md`/README.

### Сводка по зависимостям и риску

| Этап | Зависит от | Главный риск | Митигация |
|---|---|---|---|
| S1 | — | синтез в `_Ready` тормозит старт; генератор даёт underrun в меню | бюджет ≤ 150 мс; короткий банк; буфер 0.3 с; `skips` в лог; fallback на пре-бейк |
| S2 | S1 (+ сигналы `WarpOverlay`) | щелчок/обрыв на свопе сцены; `hold` без ограничения | только WAV-плееры; hold-луп; сигналы, а не опрос; movie-проверка |
| S3 | S1, S2 | «космос слишком громкий»; CPU генератора; десинхрон с событиями снимка | уровни из каталога (−44 dBFS и т.д.); `Stopwatch`-бюджет; событaя привязка к снимку, а не к физике |
| S4 | S1–S3 (+ лендинг/биомы в коде) | память/время бейка 12 биомов; конфликт с ещё не готовыми сценами | lazy + LRU; адаптер в существующей сцене; не блокировать старт |
| S5 | S1 | UI-панель тесная (360×250); рассинхрон настроек и шин | компактные строки/увеличить высоту; единый источник — `AudioDirector`; `AudioMixMath` покрыт тестами |

---

## 9. Риски и чего НЕ делать

### 9.1. Технические риски и митигации

| Риск | Причина | Митигация |
|---|---|---|
| Треск/пропуски генератора | хитч главного потока > `BufferLength` (RDP, загрузка сцены, GC) | генератор только для некритичных слоёв; буфер 0.25–0.35 с; пре-бейк для UI/портала; `GetSkips()` в лог; scratch на весь буфер |
| Провал старта/меню | синтез 48–64 с лупов синхронно | бюджет ≤ 150 мс; длинные лупы — генератор/фон/lazy; замер и запись в `MEMORY.md` |
| GC-паузы/аллокации в кадре | замыкания, `new Vector2[]`, LINQ, боксинг enum в `_Process` | предвыделенные массивы/голоса; enum→int; `ReadOnlySpan<Vector2>`; `Tween`-делегаты только на редких событиях; проверка `GC.GetAllocatedBytesForCurrentThread()` |
| Клиппинг/перегруз | сумма слоёв/пиков портала | пики буферов ≤ −1 dBFS; `HardLimiter` −1 dB на Master; `astats` (Flat factor, DC offset) в проверке |
| Щелчки на стыках | луп без кроссфейда, резкий старт/стоп, смена `CutoffHz` скачком | `MakeSeamless` + тест шва; 5–40 мс фейды in/out в самих буферах; плавные эффекты; `impact` на пике |
| Низкая задержка UI «плывёт» | генератор/большой буфер | UI только WAV-пул; `output_latency` по умолчанию 15 мс не трогать |
| Звук в headless ломает smoke/логи | создание плееров/шин без устройства | guard `ComputeAudioEnabled()`; no-op API |
| Немой `--write-movie` | guard отключил звук в movie | `OS.HasFeature("movie")` — первый приоритет; проверка `ffprobe`/`astats` |
| Расхождение документации (4.8) и 4.7.2 | сайт документации опережает версию | сверять имена по `GodotSharp.xml` установленного 4.7.2; пример — `PushBuffer(ReadOnlySpan<Vector2>)` есть, `PlaybackType.Sample` только web |
| `LinearToDb(0)` = −∞ | математика dB | floor −80 дБ + `SetBusMute`; тест `AudioMixMathTests` |
| Случайные расхождения golden PCM | ULP-разница `MathF` между платформами | допусковые инварианты везде + байтовый golden только на фиксированном рантайме |
| Утечка состояния между запусками/сценами | статические поля, забытые подписки | состояние в экземпляре `AudioDirector`; `_ExitTree` чистит; банк — только в экземпляре |
| Зависимость от сцены | `AudioDirector` держит ссылки на `MainMenu`/`SystemFlightView` | только `WarpOverlay` (autoload) + собственные плееры; сцена зовёт API |
| Драйвер недоступен (RDP без аудио) | WASAPI/устройство | лог + `IsAvailable=false` при Dummy; никаких исключений; проверка `--audio-driver Dummy` |
| Конфликт с другими агентами/доками | параллельные `docs/audio-soundscape.md`, `docs/audio-integration.md` | имена шин/категорий согласованы с soundscape; временные файлы только `zz_auda_*` и удаляются |

### 9.2. Чего НЕ делать (жёсткие запреты)

1. **Никаких внешних аудиофайлов и сэмплов** — ни `*.wav/*.ogg/*.mp3` в репозитории/`assets/`, ни скачанных «звуков NASA», ни конвертации чужих записей, ни `res://` ресурсов с диска. Всё — синтез в C# в рантайме. `AudioStreamWav.SaveToWav`/`LoadFromFile` — только для временных отладочных дампов вне `res://` (удалять).
2. **Никакого `System.Random`, `GD.Randf/Randi`, `RandomNumberGenerator` без фиксированного seed** в рецептах/шумогенераторах/джиттере. Только `DeterministicRandom`/`SeedHelper` с именованными солями.
3. **Не тащить аудио в детерминированное ядро:** не добавлять аудио-поля в `SimulationSnapshot`, `SaveGame`, команды, golden-хэши, реплей; не расходовать RNG симуляции; сиды только копировать (`ulong`).
4. **Не синтезировать тяжёлое синхронно в `_Ready` сцен или в главном потоке:** длинные банки — фон (`Task.Run` → очередь → главный поток) или генератор; не блокировать загрузку меню/полёта; никаких `.Wait()/.Result/Thread.Sleep` (AGENT §4.3).
5. **Не гонять тяжёлый DSP каждый кадр:** не делать реверб/FFT/свёртки в `_Process`; не синтезировать one-shot'ы «на лету» генератором; генератор — только для действительно непрерывно модулируемых слоёв и с бюджетом ≤ 0.3 мс/кадр.
6. **Не использовать `PushFrame` в цикле по сэмплам** и не аллоцировать в цикле доливки; не вызывать `AudioServer.GetOutputLatency()` каждый кадр; не дёргать `AudioServer.Lock()/Unlock()` вокруг `PushBuffer`; не вызывать `AudioServer.SetBusLayout`/менять шины из рабочих потоков; не трогать Godot-объекты из `Task.Run`.
7. **Не включать «космос» громко:** вакуум — тишина + предельно тихий радио-фон (RMS −44 dBFS по каталогу) и приглушённый «через обшивку» двигатель; никаких ярких воздушных «рёвов»/взрывов в вакууме; никаких записей NASA/цитат мелодий.
8. **Не добавлять `default_bus_layout.tres`/`[audio]` в `project.godot` без нужды** и не менять `mix_rate` (44100) / `output_latency` (15 мс); шины — кодом в `AudioDirector`, идемпотентно.
9. **Не ломать существующее:** `WarpOverlay` — только аддитивные сигналы (без изменения таймингов/поведения/слоёв); `SettingsPanel` — на этапе S5, аккуратно с `PanelHeight`/сценой; не трогать `default_bus_layout`, Ps1Overlay, шейдеры, тесты и golden-эталоны.
10. **Не логировать через `GD.Print`/`Console.WriteLine`** — только `Log.*`; не оставлять в продакшене `AudioEffectCapture`/отладочные дампы и `zz_auda_*`.
11. **Не делать `UI` дакаемым и не вешать всю громкость только на `Master`:** отдельные шины/Trim/группы — иначе «выключить музыку» невозможно без потери кликов и предупреждений.
12. **Не полагаться на `AudioStreamRandomizer`/`AudioStreamInteractive`/3D-спатиализацию** как на основу — это либо лишняя сложность, либо нерелевантно нашей однокамерной сцене; базис — WAV-банк + (точечно) генератор.

---

## 10. Источники и приложение А

### 10.1. Источники

- `GodotSharp.xml` / `GodotSharp.dll` 4.7.2 (Release) из `E:\_DPT_Projects_E\__Tools\Godot_v4.7.2-stable_mono_win64\...\GodotSharp\Api\Release\` — имена классов/членов/сигнатур C# (приложение А).
- Godot Docs (stable): [AudioStreamGenerator](https://docs.godotengine.org/en/stable/classes/class_audiostreamgenerator.html), [AudioStreamWAV](https://docs.godotengine.org/en/stable/classes/class_audiostreamwav.html), [ProjectSettings](https://docs.godotengine.org/en/stable/classes/class_projectsettings.html) (дефолты `audio/*`), [Creating movies](https://docs.godotengine.org/en/stable/tutorials/animation/creating_movies.html) (AVI/OGV/PNG+WAV, Mix Rate/FPS, `movie` feature tag).
- Документы проекта: `AGENT.md`, `MEMORY.md` (ADR, changelog 2026-12-14, заметка об `AudioStreamGenerator` для меню), `docs/gameplay-audit.md` (спринт «Звук, сейв, онбординг, полировка», строка «Звук отсутствует полностью»), `docs/portal-transition-feasibility.md`, `docs/audio-soundscape.md` (рецепты, уровни, шины, портальные стемы).

### 10.2. Приложение А. Проверенные сигнатуры 4.7.2 (выдержка)

```
AudioStreamGenerator: BufferLength, MixRate, MixRateMode :
    AudioStreamGenerator.AudioStreamGeneratorMixRate { Output=0, Input=1, Custom=2, Max=3 }
AudioStreamGeneratorPlayback: PushFrame(Vector2), PushBuffer(Vector2[]),
    PushBuffer(ReadOnlySpan<Vector2>), CanPushBuffer(int), GetFramesAvailable(), GetSkips(), ClearBuffer()
AudioStreamWav: Data (byte[]), Format : AudioStreamWav.FormatEnum { Format8Bits, Format16Bits, ImaAdpcm, Qoa },
    LoopMode : AudioStreamWav.LoopModeEnum { Disabled, Forward, Pingpong, Backward },
    LoopBegin, LoopEnd, MixRate, Stereo, Tags,
    LoadFromBuffer(byte[], Dictionary), LoadFromFile(string, Dictionary), SaveToWav(string)
AudioStreamPlayer: Stream, Bus, VolumeDb, VolumeLinear, PitchScale, MaxPolyphony, Autoplay, Playing,
    StreamPaused, MixTarget : AudioStreamPlayer.MixTargetEnum { Stereo, Center, Surround },
    PlaybackType : AudioServer.PlaybackType { Default=0, Sample=1, Stream=2, Max=3 } (Sample — только web),
    Play(float), Stop(), Seek(float), GetPlaybackPosition(), GetStreamPlayback(), HasStreamPlayback()
AudioStreamPolyphonic: Polyphony
AudioStreamPlaybackPolyphonic: PlayStream(AudioStream, float fromOffset, float volumeDb, float pitchScale,
    AudioServer.PlaybackType, StringName bus) -> long; StopStream(long); SetStreamPitchScale(long, float);
    SetStreamVolume(long, float); IsStreamPlaying(long)
AudioServer (static): GetBusIndex(StringName), BusCount, AddBus(int atPosition), SetBusName(int, string),
    SetBusSend(int, StringName), SetBusVolumeDb(int, float), SetBusVolumeLinear(int, float), SetBusMute(int, bool),
    SetBusSolo(int, bool), SetBusBypassEffects(int, bool), AddBusEffect(int, AudioEffect, int atPosition),
    GetBusEffectCount(int), SetBusEffectEnabled(int, int, bool), GetBusPeakVolumeLeftDb(int, int),
    GetBusPeakVolumeRightDb(int, int), GetMixRate(), GetDriverName(), GetOutputLatency(), GetTimeSinceLastMix(),
    GetTimeToNextMix(), Lock(), Unlock(), SetBusLayout(AudioBusLayout), GenerateBusLayout(), PlaybackSpeedScale
AudioEffectHardLimiter: CeilingDb, PreGainDb, Release
AudioEffectLimiter (legacy): CeilingDb, ThresholdDb, SoftClipDb, SoftClipRatio
AudioEffectFilter (база LP/HP/BP/BandLimit/Notch): CutoffHz, Resonance, Gain, Db : AudioEffectFilter.FilterDB { Filter6Db…Filter24Db }
AudioEffectReverb: RoomSize, Damping, Wet, Dry, Hipass, PredelayMsec, PredelayFeedback, Spread
AudioEffectDelay: Dry, Tap1Active, Tap1DelayMs, Tap1LevelDb, Tap1Pan, Tap2*, FeedbackActive, FeedbackDelayMs, FeedbackLevelDb, FeedbackLowpass
AudioEffectDistortion: Mode, Drive, PreGain, PostGain, KeepHfHz
AudioEffectChorus: VoiceCount, Wet, Dry, SetVoiceDelayMs/DepthMs/RateHz/LevelDb/Pan/CutoffHz(int, float)
AudioEffectCompressor: Threshold, Ratio, Gain, AttackUs, ReleaseMs, Mix, Sidechain
AudioEffectCapture: BufferLength, GetBuffer(int frames) -> Vector2[], GetFramesAvailable(), ClearBuffer()
Tween: TweenProperty(GodotObject, NodePath, Variant, double), TweenMethod(Callable, Variant, Variant, double),
    TweenCallback(Callable), SetTrans(Tween.TransitionType), SetEase(Tween.EaseType),
    SetPauseMode(Tween.TweenPauseMode { Bound, Process, Stop }), SetIgnoreTimeScale(bool), Kill(), IsRunning()
Mathf: LinearToDb, DbToLinear, MoveToward, SmoothStep, Clamp
ProjectSettings (дефолты): audio/driver/mix_rate=44100, audio/driver/output_latency=15,
    audio/buses/default_bus_layout="res://default_bus_layout.tres", audio/buses/channel_disable_threshold_db=-60.0,
    audio/buses/channel_disable_time=2.0, audio/buses/gui_theme_bus=Master, audio/general/default_playback_type=0
```

*Конец документа.*
