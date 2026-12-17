# Dark Space — сон NPC и пробуждение (Phase 1)

**Дата:** 2026-12-17
**Ветка:** `zz/npc-wake`
**Движок:** Godot **4.7.1** stable (.NET), C# 12 / net8.0, PS1 640×480
**Статус:** Phase 1 реализована изолированно: чистое ядро `src/Core/Npc/Sleep/**`
(namespace `DarkSpace.Core.Npc.Sleep`), опциональный захват микрофона
`src/Gameplay/Audio/MicrophoneShoutInput.cs`, standalone-компаньон и оверлей
`HubNpcSleepCompanion`/`HubSleepPanel`, отдельное хранилище `user://npc_sleep.json`.
Существующие `StationHubView.cs`, `SettingsPanel*`, `Tts*`, `MainMenu*`, `WorldSimulation`,
`SaveGame`, golden и `README.md`/`MEMORY.md`/`ROADMAP.md` не изменялись.

**Основание:** запрос «разбудить спящих (если устали и легли поспать) NPC — тогда они чуть
более недовольны, можно даже криком в микрофон»; `AGENT.md` §3.2 «Бесшовный мир»;
`docs/npc-interaction-phase0.md`, `docs/markov-reasoning-phase0.md`,
`docs/station-hub-world.md`, `docs/station-hub-npc-ui.md`,
`docs/micro-interactions-ideas.md`, `docs/unique-mechanics-ideas.md`,
`docs/usability-phase1.md`, `docs/tts-integration.md`.

---

## 1. Лор и механика

На станциях и в городах NPC живут по сменам и устают. У каждого есть энергия (0…1),
роль, окно сна, место (койка, каюта, жилой отсек, пост, скамейка, раскладушка) и слот.
Когда подходит окно роли или энергия падает ниже порога усталости, NPC ложится спать.
Спящего можно разбудить:

- **вежливо** (интерактивное взаимодействие — `E`/выбор реплики в будущем, в компаньоне `F7`);
- **криком в микрофон** (реальный захват или fallback-кнопка «Крик», `F8`);
- **резким шумом, сиреной, толчком** (данные/хуки для мира и событий).

После пробуждения NPC **чуть более недоволен**: растёт `Grumpiness01`, падает отношение
к игроку, у NPC временно чуть хуже цены и качество сервиса, реплики становятся сонными
или ворчливыми. Недовольство **не переходит в агрессию**: настроение — `Tired`/`Wary`
(не `Angry`), максимум последствий — ворчание, надбавка к ценам до +15 % и снижение
качества сервиса до −25 %. Со временем недовольство проходит само; его можно снять
извинением (`F3`), угощением (`F4`) или просьбой «поспи дальше» (`R`).

Юмор — в репликах: сонные («М-м-м… ещё пять минуточек…»), ворчливые («Какого чёрта?!
Я почти досмотрел сон!»), громкие («ДА ЧТО Ж ТЫ ОРЁШЬ?! Я ЖЕ НЕ ГЛУХОЙ, Я СПЯЩИЙ!»),
реакции соседей, охраны и станционного питомца. Всё это — **данные** (`NpcSleepContent`),
без хардкодных ассетов; тексты не содержат оскорблений и призывов к насилию.

---

## 2. Файлы и типы

| Файл | Содержимое |
|---|---|
| `src/Core/Npc/Sleep/SleepEnums.cs` | `SleepRole` (10 ролей), `SleepLocationKind`, `NpcSleepStateKind` (`Awake/Sleeping/Waking/Woken/Grumpy/ReturningToSleep`), `WakeMethod`, `WakeOutcome`, `GrumpinessBand`, `SleepSocialAction`, `SleepSeedPurpose`, `SleepLodLevel`. |
| `src/Core/Npc/Sleep/SleepSeeds.cs` | `SleepSeeds`: `Root(worldSeed)`, `NpcKey(npcId)`, `For(root, purpose, npcKey, placeSeed, slot, gameSecond)`, `Permille`, `Range`, `Mix` (SplitMix64-финализатор; без часов/ГПСЧ/идентификаторов/строковых хешей). |
| `src/Core/Npc/Sleep/NpcSleepSchedule.cs` | `SleepRoleProfile`, `SleepScheduleVerdict`, `NpcSleepSchedule`: окна ролей, усталость, джиттер ±10 мин, длительность сна, шаг энергии, полосы недовольства. |
| `src/Core/Npc/Sleep/NpcSleepState.cs` | `NpcSleepRecord` (нормализация/клонирование), `NpcSleepRegistration`, `NpcSleepSimulation`: регистрация, `AdvanceTo`, `ForceSleep`, `Wake`, `Social`, `GetSleepers`, `Snapshot`, `Restore`, цепочка соседей. |
| `src/Core/Npc/Sleep/WakeInteraction.cs` | `WakeRequest`, `WakeResult`, `SleepSocialResult`, `WakeService`: `Evaluate`/`Apply`, `EvaluateSocial`/`ApplySocial`, кулдауны, лимиты, недовольство, последствия, хуки. |
| `src/Core/Npc/Sleep/NpcSleepContent.cs` | `SleepTtsHook`, `SleepMarkovHook`, `SleepDiaryEntry`, `SleepMediaHook`, `SleepAchievementHook`, `SleepVisualState`, `SleepLodDecision`, `NpcSleepContent`: пулы реплик, соседи/охрана/питомцы, дневник/СМИ/тосты/достижения, визуал Zzz/храпа, LOD и путь якоря. |
| `src/Core/Npc/Sleep/MicrophoneShoutDetector.cs` | `ShoutThresholds`, `ShoutDetectorStatus` (`Idle/TooQuiet/Shouting/Detected`), `MicrophoneShoutDetector`, `NpcSleepSettings` (JSON schema 1 для `user://npc_sleep.json`). |
| `src/Core/Npc/Sleep/NpcSleepSaveState.cs` | `NpcSleepSaveState` (JSON schema 1, camelCase, строковые enum-ы, `ToJson`/`FromJson`/`TryFromJson`/`Clone`/`Normalize`, лимит 256 записей, сортировка по id). |
| `src/Gameplay/Audio/MicrophoneShoutInput.cs` | `MicrophoneShoutEvent`, `MicrophoneShoutInput` (Godot `Node`): опциональный захват микрофона через `AudioStreamMicrophone` + `AudioEffectCapture`, тихая деградация, fallback. |
| `src/UI/Gameplay/Hub/NpcSleepSettingsStore.cs` | `NpcSleepSettingsStore`: атомарное чтение/запись `user://npc_sleep.json` (`.tmp` + `File.Move`), безопасный откат к дефолтам. |
| `src/UI/Gameplay/Hub/HubSleepPanel.cs` | `HubSleepPanelModel`, `HubSleepPanel`: PS1-оверлей 640×480 (Zzz, полоса недовольства, реплика, сосед, статус микрофона, подсказки). |
| `src/Gameplay/Station/HubNpcSleepCompanion.cs` | `HubNpcSleepCompanion`: standalone-подключение к хабу, симуляция, ввод `F6/F7/F8/F3/F4/R`, микрофон, события-данные. |
| `tests/UnitTests/NpcSleepTests.cs` | 48 тестов ядра сна/пробуждения/JSON/детерминизма. |
| `tests/UnitTests/MicrophoneShoutTests.cs` | 22 теста детектора крика/калибровки/fallback/настроек. |

Все публичные и защищённые члены снабжены XML-документацией; формат — 4 пробела, Allman.

---

## 3. Расписание и усталость

| Роль | Окно сна (локальные секунды от полуночи) | Место по умолчанию | База сна | Чувств. | Шанс отказа |
|---|---|---|---|---|---|
| `Worker` | 22:00–06:00 | жилой отсек | 8 ч | 1.00 | 80 ‰ |
| `Clerk` | 23:00–07:00 | каюта | 8 ч | 0.95 | 70 ‰ |
| `Monk` | 21:30–04:30 | каюта | 7 ч | 0.90 | 60 ‰ |
| `Bartender` | 02:00–10:00 | жилой отсек | 8 ч | 1.15 | 100 ‰ |
| `Engineer` | 01:00–07:00 | пост | 6 ч | 1.05 | 60 ‰ |
| `Passenger` | 23:00–06:00 | скамейка | 7 ч | 1.10 | 110 ‰ |
| `Guard` | 08:00–14:00 | пост | 6 ч | 0.80 | 40 ‰ |
| `Medic` | 22:30–06:30 | каюта | 8 ч | 0.95 | 50 ‰ |
| `Pilot` | 23:30–05:30 | каюта | 6 ч | 0.90 | 60 ‰ |
| `Pet` | 20:00–08:00 | скамейка | 12 ч | 1.20 | 120 ‰ |

- **Энергия:** сон восстанавливает `1/28800` в секунду (полный сон ≈ 8 ч), бодрствование
  тратит `1/57600` в секунду (полный запас ≈ 16 ч). При `Energy01 <= 0.25` NPC ложится спать
  даже вне окна; при `Energy01 >= 0.88` по расписанию не ложится (уже отдохнул).
- **Джиттер:** границы окна смещаются детерминированно на ±600 с от
  `(root, ScheduleJitter, npcKey, placeSeed, slot, dayIndex)`; длительность сна — база ±20 мин.
- **Естественное пробуждение:** по `PlannedWakeAt`; после пробуждения NPC остаётся в
  `Waking` 3 с, затем `Woken` (20 с) или `Grumpy`, затем `Awake`. После любого пробуждения
  действует «период бодрствования» 120 с, чтобы NPC не заснул обратно в ту же секунду; потом
  расписание снова может уложить его спать (если окно ещё идёт и энергия ниже 0.88).
- **`ReturningToSleep`:** после просьбы «поспи дальше» NPC через 8 с возвращается в сон,
  недовольство снижается, план пробуждения продлевается.
- **Детерминизм:** нигде нет `DateTime.Now`, `System.Random`, `Guid`, `GetHashCode`.
  Время передаётся через `AdvanceTo(gameSecond)` и `GameSecond` запросов. Два одинаковых
  прогона дают идентичный JSON-снимок (проверяется тестом).

---

## 4. Способы пробуждения и исходы

`WakeService.Evaluate` — чистая оценка, `WakeService.Apply` — применение; `NpcSleepSimulation.Wake`
делает и то, и другое плюс цепочку соседей.

| Способ | Базовый прирост недовольства | Особенности |
|---|---|---|
| `Interactive` | +0.12 | Может получить `Refused` (шанс роли; +50 %, если NPC сильно устал); при уже имеющемся недовольстве ≥ 0.15 или результате ≥ 0.45 — `GrumpyWoken`. |
| `MicrophoneShout` | +0.32 (+до 0.08 за превышение порога) | Требует `Volume01 >= MinShoutLevel01` и `DurationSeconds >= MinShoutDurationSeconds`, иначе `TooQuiet` (сон не прерывается). |
| `LoudNoise` | +0.36 | Резкий шум; цепочка соседей. |
| `Siren` | +0.45 | Сирена; цепочка соседей + уведомление охраны. |
| `Shove` | +0.40 | Толчок; цепочка соседей + уведомление охраны. |
| `NeighborChain` | +0.22 | Будит сосед/охрана/питомец; глубина цепочки — 1 (без бесконечного каскада). |

- **Множители:** чувствительность роли (0.80…1.20), повторное пробуждение в пределах 300 с
  (+0.08), прирост клампится `0.55`.
- **Исходы:** `Woken`, `GrumpyWoken`, `Refused`, `NotSleeping`, `Cooldown`, `TooQuiet`,
  `LimitReached`, `Invalid`.
- **Кулдауны/лимиты:** после успешного пробуждения — 25 с; после отказа — 12 с; не более
  6 пробуждений одного NPC за игровые сутки.
- **Недовольство:** `Grumpiness01` клампится 0…1; полосы: `<0.15` спокоен, `<0.35` слегка
  недоволен, `<0.65` недоволен, иначе очень недоволен. Спад — `0.22` в час бодрствования
  (во сне ×0.25), т.е. обычное недовольство после одного пробуждения проходит за 1–2 часа.
- **Последствия (данные в `WakeResult`):**
  - `RelationDelta = -max(1, round(delta × 40))` (обычно −5…−17);
  - `PricePenaltyPermille = round(Grumpiness01 × 150)` (до +15 % к ценам);
  - `ServiceQualityPenaltyPermille = round(Grumpiness01 × 250)` (до −25 % качества сервиса);
  - `Mood`: `Tired` для `Woken`, `Wary` для `GrumpyWoken` (агрессия не используется);
  - `MainLine`, `FollowUpLine`, `ToastText`, `DiaryEntry`, `Media`, `Tts`, `Markov`,
    `Achievement`, `NeighborLines`, `NeighborsWoken`, `GuardNotified`, `PetReacted`.
- **Цепочка:** при `MicrophoneShout`/`LoudNoise`/`Siren`/`Shove` спящие NPC с тем же
  `Location` (например, соседи по скамейке) будят друг друга с `NeighborChain`; охранник
  и питомец дают свои реплики (`GuardNotified`/`PetReacted`). Вложенных цепочек нет.
- **Социальные действия:** `Apology` (−до 0.25 недовольства, +4 отношения), `Treat`
  (−до 0.40, +8 отношений), `LetSleep` (−до 0.25, +3 отношения, переход в `ReturningToSleep`).
  Пока NPC спит, извинение/угощение отклоняется; `LetSleep` во время кулдауна отклоняется.

---

## 5. Микрофон

### 5.1. Чистая модель (`MicrophoneShoutDetector`)

- Вход: поток уровней 0…1 (`FeedLevel(level01, dtSeconds)`) или кадры моно-сэмплов
  (`FeedFrame(ReadOnlySpan<float>, dtSeconds)`; RMS считается `ComputeRmsLevel`).
- `ShoutThresholds` (нормализуется, клампы): `MinShoutLevel01` 0.35, `MinShoutDurationSeconds`
  0.35, `LevelAboveNoise01` 0.18, `CalibrationSeconds` 1.5, `MaxNoiseFloor01` 0.35,
  `Hysteresis01` 0.04, `TooQuietFloor01` 0.05, `CooldownSeconds` 0.75.
- Эффективный порог: `max(MinShoutLevel01, NoiseFloor01 + LevelAboveNoise01)` (0.02…0.98).
- **Калибровка:** `BeginCalibration()` копит средний уровень и пик за `CalibrationSeconds`;
  оценка фона = `0.5 × среднее + 0.5 × пик`, клампится `MaxNoiseFloor01`. Шумный фон поднимает
  порог; тихий — оставляет абсолютный минимум.
- **Статусы:** `Idle` (тишина/кулдаун/калибровка), `TooQuiet` (есть звук, но ниже порога),
  `Shouting` (громко, идёт набор длительности), `Detected` (громкость + длительность
  подтверждены; выставляется кулдаун, пик и длительность сохраняются).
- **Антидребезг:** при падении уровня прогресс крика спадает в 2 раза быстрее; кулдаун
  блокирует повторное срабатывание; шаг `dt` клампится 0.5 с; NaN/∞ и неположительный `dt`
  игнорируются.
- **Fallback без микрофона:** `FallbackShout()` возвращает пик ≥ 0.62 и длительность ≥ 0.45 с
  (гарантированно выше порогов), `TriggerFallbackShout()` выставляет `Detected` и кулдаун
  даже при выключенном детекторе.

### 5.2. Реальные API Godot 4.7.1 и ограничения (`MicrophoneShoutInput`)

Проверено по `GodotSharp.xml` (Godot 4.7.1 stable mono):

- `AudioStreamMicrophone` + `AudioEffectCapture` (буфер 0.25 с; `GetBuffer(frames)` возвращает
  stereo 32-bit float PCM, `GetFramesAvailable()`, `ClearBuffer()`).
- `AudioServer.GetInputDeviceList()`, `AudioServer.InputDevice`, `AudioServer.SetInputDeviceActive(bool)`,
  `AudioServer.GetInputMixRate()`, `AudioServer.AddBus/SetBusName/AddBusEffect/RemoveBusEffect/RemoveBus/SetBusVolumeDb/SetBusMute`.
- Компонент создаёт отдельную шину `NpcSleepMicCapture` (громкость −80 дБ, чтобы не было
  обратной связи), добавляет на неё `AudioEffectCapture`, дочерний `AudioStreamPlayer` с
  `AudioStreamMicrophone`, запускает `SetInputDeviceActive(true)`. В `_Process` читает не более
  4096 кадров за опрос, считает RMS моно-сигнала и передаёт уровень в детектор; сырой звук
  никуда не пишется и не передаётся.
- **Обязательное условие Godot:** `ProjectSettings.audio/driver/enable_input = true`
  (по умолчанию в новых проектах выключено; при выключенном настройка не меняется из кода).
  На Windows/macOS/мобильных также нужно системное разрешение на микрофон (приватность ОС).
- **Тихая деградация:** если микрофон выключен в настройках, `OS.HasFeature("headless")`,
  `enable_input` выключен, устройств ввода нет, `SetInputDeviceActive` вернул ошибку или
  чтение буфера бросило исключение — `CaptureAvailable = false`, `DegradedReason` содержит
  короткую причину, исключений и спама в лог нет; продолжает работать fallback-кнопка «Крик».
- **Приватность:** захват — **opt-in** (`MicrophoneEnabled` по умолчанию `false` в
  `user://npc_sleep.json`), fallback включён по умолчанию. Запись/история/сеть отсутствуют.
  Включение и калибровка — через `HubNpcSleepCompanion.SetMicrophoneEnabled(true, calibrate: true)`
  / `CalibrateMicrophone()` или правкой `user://npc_sleep.json` (см. §7).

---

## 6. UI и управление

### 6.1. Standalone-компаньон (`HubNpcSleepCompanion`)

Подключается снаружи, без правок `StationHubView.cs` (как `HubOnboardingCompanion`):

```csharp
using DarkSpace.Gameplay.Station;

var sleep = new HubNpcSleepCompanion { Name = "HubNpcSleep" };
hub.AddChild(sleep);
sleep.Attach(hub, layer: 22); // слой выше онбординга (21)
sleep.WakeResolved += result => { /* result.Tts / result.Markov / result.DiaryEntry / result.Media / result.Achievement */ };
sleep.SocialResolved += result => { /* ... */ };
sleep.DiaryEntryCreated += entry => { /* ... */ };
sleep.AchievementUnlocked += hook => { /* ... */ };
// Опционально: sleep.RegisterNpc(new NpcSleepRegistration { NpcId = "cat", DisplayName = "Кот", Role = SleepRole.Pet });
// sleep.SetMicrophoneEnabled(true, calibrate: true);
```

- Создаёт `CanvasLayer` (по умолчанию 22) с `HubSleepPanel`, `MicrophoneShoutInput` и
  `NpcSleepSimulation` с сидом `(hub.WorldSeed, placeSeed станции)`; стартовое локальное
  время по умолчанию 23:20 (`StartLocalSecond`), чтобы ночная смена уже спала.
- Ростер по умолчанию: `sleeper` («Спящий пассажир», скамейка, принудительно спит),
  `passenger`, `clerk`, `monk`, `bartender`, `engineer` — роли из `StationNpcCatalog`.
  Интегратор может добавить своих NPC через `RegisterNpc`.
- Симуляция продвигается по `hub.Elapsed` (игровые секунды = реальные секунды хаба).
  В паузе/модалках/запуске (`!IsPlaying || IsInputBlocked || IsLaunching`) панель скрывается,
  настройки сохраняются.
- **Горячие клавиши только в контексте `InputContext.StationRoam`** (локальные для компаньона,
  новые `InputAction`/`BindingTable`/`PromptFormatter`/`Controls` не добавлялись и не менялись):
  - `F6` — выбрать следующего NPC;
  - `F7` — разбудить интерактивно (`WakeMethod.Interactive`);
  - `F8` — **«Крик»** (fallback-кнопка: синтетический крик через `WakeMethod.MicrophoneShout`;
    работает без микрофона; при включённом микрофоне крик в него срабатывает автоматически);
  - `F3` — извиниться; `F4` — угостить; `R` — дать поспать (`ReturningToSleep`).
  Клавиши `F3/F4/F6/F7/F8/R` не заняты в `BindingTable` для `StationRoam` и обрабатываются
  только когда хаб активен и ввод не заблокирован; события помечаются обработанными.
- **Оверлей `HubSleepPanel`:** прозрачный `Control` (`MouseFilter = Ignore`), рисуется кодом
  в логической сетке 640×480, позиция по умолчанию `(404, 74)`, ширина 228 (`PanelX/PanelY/PanelWidth`
  настраиваются). Показывает: `СПЯЩИЕ · N/M`, имя выбранного (с `Zzz`, если спит), состояние
  и место, полосу недовольства, последнюю реплику/тост, реплику соседа, статус микрофона
  с индикатором уровня и подсказки клавиш. На LowSpec — только прямоугольники и шрифт
  `ThemeDB.FallbackFont`, без шейдеров/ассетов.
- **Хуки как данные:** `WakeResult` содержит `Tts` (`SleepTtsHook`: текст, спикер, высота/темп,
  категория `npc_sleep`), `Markov` (`SleepMarkovHook`: контекст `npc_sleep_wake`, тег, тон, сид),
  `DiaryEntry`, `Media`, `Achievement`, `ToastText`. Компаньон только поднимает события,
  не вызывая `TtsService`, дневник, СМИ или достижения напрямую.

### 6.2. Настройки микрофона (`user://npc_sleep.json`)

Отдельный от `settings.json` файл (как `onboarding.json`), `SettingsPanel` не трогали:

```json
{
  "schemaVersion": 1,
  "microphoneEnabled": false,
  "fallbackShoutEnabled": true,
  "microphoneDevice": "Default",
  "shout": {
    "minShoutLevel01": 0.35,
    "minShoutDurationSeconds": 0.35,
    "levelAboveNoise01": 0.18,
    "calibrationSeconds": 1.5,
    "maxNoiseFloor01": 0.35,
    "hysteresis01": 0.04,
    "tooQuietFloor01": 0.05,
    "cooldownSeconds": 0.75
  }
}
```

`NpcSleepSettingsStore` пишет атомарно (`.tmp` → `File.Move`), при битом JSON/чужой схеме
безопасно откатывается к дефолтам. Компаньон опрашивает настройки раз в 0.5 с и применяет
изменения на лету. В будущем вкладка «Звук/Мик» в `SettingsPanel` сможет работать с этим же
`NpcSleepSettingsStore` без правок ядра.

---

## 7. API ядра (кратко)

```csharp
using DarkSpace.Core.Npc.Sleep;

NpcSleepSimulation sim = new(worldSeed, placeSeed: stationSeed, placeName: "Тихая Пристань", startGameSecond: 23 * 3600 + 20 * 60);
NpcSleepRecord npc = sim.Register("sleeper", "Спящий пассажир", SleepRole.Passenger, slot: 0, energy01: 0.35f, location: SleepLocationKind.Bench);
sim.ForceSleep("sleeper", 3 * 3600);
sim.AdvanceTo(sim.GameSecond + 60); // расписание/энергия/фазы/недовольство

WakeResult result = sim.Wake(new WakeRequest
{
    NpcId = "sleeper",
    Method = WakeMethod.MicrophoneShout, // или Interactive/LoudNoise/Siren/Shove
    GameSecond = sim.GameSecond,
    Volume01 = 0.7f,          // проверяется порогами
    DurationSeconds = 0.5f,
});
// result.Outcome, GrumpinessDelta01/After01, Band, Mood, RelationDelta,
// PricePenaltyPermille, ServiceQualityPenaltyPermille, MainLine, FollowUpLine,
// ToastText, DiaryEntry, Media, Tts, Markov, Achievement, NeighborLines, NeighborsWoken

SleepSocialResult social = sim.Social("sleeper", SleepSocialAction.Apology, sim.GameSecond); // Treat / LetSleep

NpcSleepSaveState snapshot = sim.Snapshot();
string json = NpcSleepSaveState.ToJson(snapshot); // schema 1
NpcSleepSaveState loaded = NpcSleepSaveState.FromJson(json);

var detector = new MicrophoneShoutDetector(new ShoutThresholds(), enabled: true);
detector.BeginCalibration();
detector.FeedLevel(0.1, 0.05);                 // фон
ShoutDetectorStatus status = detector.FeedLevel(0.8, 0.05); // Idle/TooQuiet/Shouting/Detected
var (peak, duration) = MicrophoneShoutDetector.FallbackShout(); // кнопка «Крик»
```

**JSON сохранения (`NpcSleepSaveState`):** `schemaVersion` (1), `gameSecond`, `records[]`
с полями `npcId`, `displayName`, `role`, `location`, `slot`, `state`, `energy01`,
`grumpiness01`, `sleepStartedAt`, `plannedWakeAt`, `lastUpdatedSecond`, `lastWokenAt`,
`wokenUntilSecond`, `cooldownUntilSecond`, `returningUntilSecond`, `lastWakeSecond`,
`wakeCount`, `wakesToday`, `wakeDayIndex`, `refusalCount`, `lastMethod`, `lastLine`.
Загрузка нормализует NaN/∞, клампит enum-ы и числа, отбрасывает пустые id и дубликаты,
сортирует по `npcId`, ограничивает 256 записями. `TryFromJson` не бросает исключений.

---

## 8. Бесшовный мир (AGENT.md §3.2)

Фича спроектирована как часть единого непрерывного мира, без новых сцен, загрузочных
экранов, телепортов и «шторок»:

- **Якоря:** у каждого спящего NPC есть стабильный путь якоря
  `station/{stationOrCityId}/npc/{npcId}/sleep` (`NpcSleepContent.AnchorPath`). В общей
  иерархии якорей (`WorldAnchorGraph`: система → станция/планета → комната/якорь) спящий —
  локальный якорь станции/города; его позиция берётся из якоря, а не из отдельной сцены.
- **Детерминизм и стриминг:** состояние сна выводится из `(worldSeed, npcId, placeSeed
  станции/города, slot, gameSecond)`. Далеко от игрока NPC не тикают и не грузятся: при
  загрузке станции/города их записи восстанавливаются из `NpcSleepSaveState`/снимка мира
  и детерминированно досчитываются до текущей игровой секунды (или остаются в сне).
  Генерация и стриминг — по тем же сидам и бюджетам, что и остальные сущности станции.
- **LOD (`NpcSleepContent.EvaluateLod`):** обычный режим — полный LOD до 10 м (поза, храп,
  Zzz, реплики), 10…26 м — `Full` с уменьшенной иконкой Zzz, 26…42 м — `Cheap` (только
  метка/Zzz), дальше 42 м — `Culled` (представление выгружено); LowSpec — пороги 5/14/24 м.
  Симуляция расписания/энергии при этом не зависит от рендера и остаётся дешёвой
  (несколько float на NPC).
- **LowSpec:** оверлей — несколько прямоугольников и строк шрифтом; захват микрофона
  опционален и по умолчанию выключен; LOD-пороги для LowSpec жёстче; аллокаций в горячем
  цикле панели нет (модель — один небольшой объект на кадр).
- **Сеть (задел):** `NpcSleepRecord` и `WakeRequest`/`WakeResult` — POCO без Godot; для
  мультиплеера состояние сна синхронизируется как часть сущностей станции в иерархии якорей
  (события пробуждения — командами/снимками без отдельного тика полёта сверх протокола).
  Сейчас сетевой транспорт не подключён (см. §9).
- **Временный legacy-оверлей:** `HubSleepPanel` — HUD-панель поверх 3D-хаба, подключена
  снаружи (как `HubOnboardingCompanion`), пока `StationHubView` ведёт другой агент. План
  вытеснения: заменить оверлей на world-space компонент у якоря NPC (поза/храп/Zzz над
  скамейкой/койкой), сохранив тот же `NpcSleepSimulation` и события.

---

## 9. Что не входит в Phase 1 и следующие фазы

- Подключение `HubNpcSleepCompanion` в `StationHubController`/хаб по умолчанию (сейчас —
  готовый standalone-компонент); замена статичной позы спящего и NPC на скамейках/койках
  на сонные позы и индивидуальные Zzz в 3D (требует правок `StationHubView`).
- Реальные последствия в экономике/диалогах/сервисе (цены/качество/отношения сейчас —
  данные в `WakeResult`; торговля и диалоги ещё не читают их).
- Адаптеры TTS, Markov, дневника, СМИ, тостов и достижений (хуки-данные готовы).
- Синхронизация сна и пробуждений в сети/коопе, сохранение в `SaveGame`/`WorldState`
  (сейчас — отдельный снимок `NpcSleepSaveState` и `user://npc_sleep.json` для настроек).
- Вкладка настроек микрофона в `SettingsPanel`; явный запрос разрешения ОС и выбор
  устройства в UI; визуализация калибровки (сейчас — через API/JSON).
- Дополнительные роли/города/питомцы как реальные сущности, храп как звук (сейчас —
  визуальные данные `SnoreAmplitude01`/`SnorePhase01` и TTS-хуки без аудиоассетов).
- Интеграция с A-Life/расписанием смен станции (сейчас — автономное расписание ролей).

---

## 10. Риски и ограничения

- **Микрофон и приватность:** захват выключен по умолчанию, требует
  `audio/driver/enable_input=true` и разрешения ОС; на шумных станциях/вентиляторах
  возможны ложные срабатывания — калибровка и пороги снижают риск, fallback-кнопка всегда
  доступна. Сырой звук не сохраняется и не передаётся.
- **Headless/без микрофона:** `MicrophoneShoutInput` тихо деградирует; никакие тесты и
  headless-запуски не зависят от аудиоустройств.
- **Компаньон не подключён к хабу по умолчанию:** без строки `Attach` в интеграторе
  панель и клавиши не активны; существующий `StationHubView` не изменён.
- **Визуальное несоответствие:** логически спящие NPC (клерк, монах и др.) в 3D-хабе пока
  стоят на своих местах; до Phase 2 они отображаются только в панели, а «Спящий пассажир»
  на скамейке уже имеет Zzz в мире. Это осознанный компромисс, чтобы не ломать параллельный
  `StationHubView`.
- **Клавиши `F3/F4/F6/F7/F8/R`:** локальны для компаньона в `StationRoam`; если другой
  агент займёт их в хабе, потребуется переназначение (константы собраны в одном `switch`).
- **Плавающая точка:** энергия/недовольство хранятся как `float`; на одной платформе/рантайме
  детерминизм подтверждён тестами, для кросс-платформенной сети в будущем стоит перейти на
  целочисленные ‰ или квантование при сериализации.
- **Лимиты/кулдауны:** 6 пробуждений в сутки и кулдауны 25/12 с могут потребовать баланса
  после плейтеста; константы вынесены в `WakeService`.

---

## 11. Проверка

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений / 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj` — все тесты зелёные, включая **70 новых**
  (`NpcSleepTests` — 48, `MicrophoneShoutTests` — 22): сиды/детерминизм, расписание/усталость,
  состояния и фазы, отказ/кулдаун/лимит, недовольство/последствия/спад, цепочка соседей,
  охрана/питомцы, социальные действия, контент/визуал/LOD/якоря, JSON schema 1/битые
  данные/клампы/лимиты, детектор крика/калибровка/антидребезг/fallback/настройки.
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — все тесты зелёные.
- Временные файлы не создавались; изменения закоммичены в ветку `zz/npc-wake`.
