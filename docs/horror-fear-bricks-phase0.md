# Dark Space — «Страх и кирпичи»: Phase 0 (детерминированное ядро)

**Дата:** 2026-12-17
**Статус:** Phase 0 реализована изолированно в `src/Core/Horror/FearBrick*.cs` и `src/Core/Horror/Brick*.cs`
(namespace `DarkSpace.Core.Horror`). В `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden, сеть,
UI, сейв `SaveGame` v1 и существующий `HorrorFearModel` **не интегрирована**; существующие файлы проекта
не изменялись.
**Основание:** `ROADMAP.md` («Профессии, кукинг, романтика и хоррор» → «Хоррорные расы и элементы»),
`AGENT.md`, `docs/horror-races-phase0.md`, исходники `src/Core/Horror/**` (только чтение).
**Область изменений:** только новые файлы `src/Core/Horror/FearBrick*.cs`, `src/Core/Horror/BrickSpawnGenerator.cs`,
`tests/UnitTests/FearBricks*Tests.cs` и этот документ.

> **Жанровая рамка.** «Кирпичи» — это цензурная комедийная метафора сильного испуга: пилот буквально
> роняет обычные строительные кирпичи с физикой. Отсылка к «Футураме» используется как шутка и лор-крючок
> (`FearBrickLines.FuturamaLoreHook`): тексты оригинальные, чужие реплики и контент не копируются,
> шок-контента и грубостей нет.

---

## 1. Что реализовано

Phase 0 — автономный детерминированный модуль без влияния на игру:

- **модель страха игрока** (`FearBrickDirector`, `FearBrickRules`, `FearLevel`):
  `Calm → Uneasy → Scared → Terrified → Panic` с настраиваемыми порогами; драйверы — стадии
  `HorrorEncounterStage` (`Tracks → Whisper → Ambush → Chase → Captivity`), темнота, гроза, вспышка молнии,
  скрип/резкий звук, вид чудовища, погоня, низкий рассудок, одиночество; модификаторы — безопасная зона,
  свет, «не смотреть в глаза», успокоительное, поддержка напарника и союзники, укрытие;
- **рост/спад и безопасные зоны:** базовый спад, ускоренный спад в безопасной зоне (там же блокируются
  всплески), шаг времени из разницы игровых тиков (первый тик — `DeltaSeconds`), кулдауны эпизода и
  панических серий;
- **настройки интенсивности** (`FearBrickSettings`, `HorrorIntensity`): `Off` полностью выключает страх и
  спавн, `Soft` замедляет рост, ускоряет спад, ограничивает активные кирпичи (≤ 8), всплески (≤ 2 в эпизоде,
  ≤ 2 кирпичей за всплеск) и включает цензурные реплики, `Full` использует настройки как есть;
- **показатели испуга** (`FearBrickRules`, `FearBrickTickResult`): дрожь 0..100, частота дыхания 12..40,
  уровень шума 0..1 от дрожи/дыхания и флаг привлечения внимания (порог 0.35) — данные для будущих
  хоррор-встреч;
- **«кирпичи» с физикой** (`BrickSpawnGenerator`, `BrickSpawnSpec`): при переходе порога `Terrified`
  и `Panic` (и в панической серии) генерируются спецификации обычных кирпичей — локальная позиция у ног,
  размеры ~0.25×0.12×0.065 м, плотность/масса, начальные скорости вверх/в стороны, угловая скорость,
  единичный кватернион ориентации, трение/упругость, срок жизни/тик деспавна, теги игрока/эпизода;
- **анти-спам и производительность:** лимит активных кирпичей, лимит кирпичей за всплеск, лимит всплесков
  в эпизоде, кулдаун панической серии, кулдаун нового эпизода, деспавн по тику;
- **подбор и использование как данные** (`BrickPickup`, `BrickPickupRules`, `BrickKind`, `BrickCatalog`,
  `BrickUseKind`): подбор убирает кирпич из активных и создаёт данные для будущего инвентаря; бросок,
  разбор на материал, декоративный трофей — без реализации инвентаря;
- **реплики и шаблоны** (`FearBrickLines`, `FearBrickNarrative`): субтитры, TTS, тосты, дневник, СМИ,
  реакции питомцев и кооп-напарников, достижения, звуковые/визуальные идентификаторы — оригинальные
  цензурные шаблоны с детерминированным выбором;
- **сохранение** (`FearBrickState`, `FearBrickStateSave`): JSON schema 1 camelCase, инвариантная культура,
  `ToJson`/`FromJson`/`TryFromJson`/`Clamped`/`Normalize`, проверка структуры и клампы;
- **72 unit-теста** в `tests/UnitTests/FearBricks*Tests.cs`.

### Файлы

| Файл | Основные типы |
|---|---|
| `FearBrickEnums.cs` | `FearLevel`, `FearDriverKind`, `FearModifierKind`, `BrickKind`, `BrickSpawnCause`, `FearBrickLineKind`, `BrickUseKind` |
| `FearBrickSeeds.cs` | `FearBrickSeeds` (`Tag = "fear-bricks"`, `Root`, `For`, `ForPurpose`, `ForBrick`, `Mix`, `Permille`, `Unit01`) |
| `FearBrickSettings.cs` | `FearBrickSettings` (`Normalize`, `Clamped`, эффективные множители/лимиты) |
| `FearBrickModels.cs` | `FearBrickInput`, `BrickSpawnSpec`, `FearBrickNarrative`, `FearBrickTickResult`, `BrickPickup`, `BrickUseResult` |
| `FearBrickRules.cs` | `FearBrickRules` (`LevelFor`, `ThreatFactor`, `Threat01`, `StageGainPerSecond`, `DescribeFlags`, `TremorPercent`, `BreathPerMinute`, `AttentionNoise01`) |
| `BrickSpawnGenerator.cs` | `BrickKindDefinition`, `BrickCatalog`, `BrickSpawnRequest`, `BrickSpawnGenerator`, `BrickPickupRules` |
| `FearBrickLines.cs` | `FearBrickLineTemplate`, `FearBrickLines` (`All`, `ForKind`, `PickTemplate`, `Compose`) |
| `FearBrickState.cs` | `FearBrickState` (`Clamped`, `Normalize`) |
| `FearBrickStateSave.cs` | `FearBrickStateSave` (JSON schema 1) |
| `FearBrickDirector.cs` | `FearBrickDirector` (`Create`, `Update`, `TryPickup`, `Reset`, `Clamp`, `Snapshot`, `Restore`, `WriteState`, `ReadState`) |

---

## 2. Модель страха

### 2.1. Стадии и пороги по умолчанию

| Стадия | Значение страха | Смысл |
|---|---|---|
| `Calm` | `< 20` | Спокойствие |
| `Uneasy` | `20..44.999` | Смутное беспокойство |
| `Scared` | `45..69.999` | Испуг |
| `Terrified` | `70..89.999` | Сильный испуг: порог запуска «кирпичного» эпизода |
| `Panic` | `≥ 90` | Паника: всплеск и серия с кулдауном |

Пороги задаются в `FearBrickSettings` (`UneasyThreshold`, `ScaredThreshold`, `TerrifiedThreshold`,
`PanicThreshold`), при нормализации клампятся и выстраиваются строго по возрастанию (шаг ≥ 1).
`FearBrickRules.LevelFor` — чистая функция; нечисловое значение трактуется как 0 (`Calm`).

### 2.2. Драйверы и модификаторы (Full, единицы страха/с)

```
gainPermille  = 1000 (Full) | 500 (Soft, SoftGainPermille) | 0 (Off)
decayPermille = 1000 (Full) | 1250 (Soft, SoftDecayPermille) | 0 (Off)
при успокоительном: gainPermille = gainPermille * SedativeGainPermille(500) / 1000

positivePerSecond =
    StageGain(stage) * ThreatFactor(threat) * (1 - 0.7 * distance01 → не ниже 0.3) * eyesFactor
  + darkness01 * 1.6 * (HasLight ? 0.35 : 1.0)
  + (Storm ? 0.8 : 0)
  + (MonsterSeen ? 2.6 * (AvoidsEyeContact ? 0.65 : 1.0) : 0)
  + (InChase ? 4.5 : 0)
  + (LowSanity ? 1.8 : 0)
  + (AllyCount <= 0 ? 0.9 : 0)

spike = (LightningFlash ? 5.0 : 0) + (SharpSound ? 3.5 : 0)

reliefPerSecond =
    min(AllyCount, 3) * 0.45
  + (CoopSupport ? 1.6 : 0)
  + (HasLight ? 1.0 : 0)
  + (InCover ? 0.8 : 0)
  + (SedativeActive ? 3.0 : 0)

positive = ((positivePerSecond * delta) + spike) * gainPermille / 1000
negative = (reliefPerSecond + DecayPerSecond(1.0)) * delta * decayPermille / 1000
если InSafeZone:
    positive = 0
    negative = (SafeZoneDecayPerSecond(14.0) + reliefPerSecond) * delta * decayPermille / 1000

fear = clamp(fear + positive - negative, 0, 100)
```

`StageGain`: `Tracks 0.6`, `Whisper 1.4`, `Ambush 3.2`, `Chase 5.5`, `Captivity 7.0`.
`ThreatFactor`: `Minor 0.6`, `Serious 0.85` (и `null`), `Severe 1.0`, `Apocalyptic 1.25`.
`eyesFactor`: `0.75` при `AvoidsEyeContact` для стадии встречи (для вида чудовища — `0.65`).
`Threat01` для разлёта/количества кирпичей: `Minor 0.25`, `Serious 0.5` (и `null`), `Severe 0.75`,
`Apocalyptic 1.0`.

В `Off` страх обнуляется, стадия `Calm`, спавн и нарратив отключены; активные кирпичи продолжают
деспавниться по тику.

### 2.3. Время и кулдауны

- Первый `Update`: `delta = clamp(DeltaSeconds, 0, 10)`; далее `delta = clamp(tick - CurrentTick, 0, 10)`.
- Повторный вызов с тем же или меньшим тиком — no-op (`DeltaSeconds = 0`), состояние не меняется.
- Кулдаун нового эпизода: `EpisodeCooldownSeconds = 45` (отсчёт от `LastTerrifiedTriggerTick`).
- Кулдаун панической серии: `PanicBurstCooldownSeconds = 12` (отсчёт от `LastPanicBurstTick`).
- Эпизод закрывается автоматически, когда страх падает ниже `Terrified` (`ActiveEpisodeId = 0`).
- В безопасной зоне всплески не запускаются, страх быстро спадает.

### 2.4. Дрожь, дыхание, шум

```
TremorPercent   = round(clamp(fear/100, 0, 1) * 85 * (Soft ? 0.8 : 1) * (sedative ? 0.5 : 1))   // 0..100
BreathPerMinute = 12 + round(clamp(fear/100, 0, 1) * 28 * (Soft ? 0.8 : 1) * (sedative ? 0.5 : 1)) // 12..40
AttentionNoise01 = clamp(
    0.5 * fear01 + 0.3 * tremor01 + 0.2 * breath01,
    0, 1) * (Soft ? 0.7 : 1) * (sedative ? 0.6 : 1) * (InSafeZone ? 0.5 : 1)
AttractsAttention = AttentionNoise01 >= 0.35
```

---

## 3. «Кирпичи»: пороги, генерация и физика

### 3.1. Триггеры и количество

| Событие | Условие | Причина (`BrickSpawnCause`) |
|---|---|---|
| Первый всплеск эпизода | `Level >= Terrified`, эпизод не активен, кулдаун эпизода прошёл, есть свободные слоты | `TerrifiedThreshold` (если `Level == Terrified`) или `PanicBurst` (если `Level == Panic`) |
| Паническая серия | `Level == Panic`, эпизод активен, `EpisodeBurstCount < EffectiveBurstsPerEpisode`, кулдаун серии прошёл | `PanicSeries` |

Базовое желаемое число кирпичей (до лимитов):

```
Terrified: 1 + floor(Threat01 * 2.999)   // 1..3
Panic:     2 + floor(Threat01 * 2.999)   // 2..4
```

Затем применяются: `MaxBricksPerBurst` (по умолчанию 6, максимум 12), свободные слоты
(`EffectiveActiveBrickLimit - ActiveBricks.Count`), для `Soft` — потолок 1 (Terrified) / 2 (Panic).
При заполненном лимите активных кирпичей новый эпизод/серия не запускаются (кулдаун не расходуется).

### 3.2. Типы кирпичей (`BrickCatalog`)

| `BrickKind` | Id | Размеры, м | Плотность, кг/м³ | Масса, кг | Трение | Упругость | Материал |
|---|---|---|---:|---:|---:|---:|---|
| `Standard` | `standard` | 0.25 × 0.12 × 0.065 | 1800 ±3 % | ~3.51 | 0.72 | 0.18 | `brick` ×1 |
| `Hollow` | `hollow` | 0.25 × 0.12 × 0.065 | 1200 ±3 % | ~2.34 | 0.68 | 0.22 | `brick_hollow` ×1 |
| `Clay` | `clay` | 0.24 × 0.115 × 0.06 | 1900 ±3 % | ~3.15 | 0.78 | 0.14 | `clay` ×1 |
| `Reinforced` | `reinforced` | 0.25 × 0.125 × 0.07 | 2200 ±3 % | ~4.81 | 0.82 | 0.12 | `brick_reinforced` ×2 |

Выбор типа детерминирован по промилле: `Standard 700`, `Hollow 120`, `Clay 120`, `Reinforced 60`.

### 3.3. Параметры спавна (`BrickSpawnGenerator`)

Для каждого кирпича `i` выводится собственный сид и `DeterministicRandom`:

```
tickSeed  = FearBrickSeeds.For(worldSeed, playerId, tick, seedSalt)
burstSeed = ForPurpose(tickSeed, PurposeBurst)
brickSeed = Mix(ForBrick(burstSeed, i) ^ PurposeBrick)
```

| Параметр | Формула/диапазон |
|---|---|
| Локальная позиция | радиус `0.08 + 0.27·u·(0.6 + 0.4·Threat01)` м (`≤ 0.35`), угол `2π·u`; `Y = 0.02 + 0.16·u` (у ног/под игроком) |
| Ориентация | случайные yaw `2π·u`, pitch/roll `±0.4` рад → нормализованный кватернион |
| Скорость вверх | `(1.6 + 0.9·Fear01) · (Panic ? 1.2 : 1) · (0.85 + 0.3·u)`, кламп `0.8..4.0` м/с |
| Скорость в стороны | `(0.4 + 0.8·Fear01) · (0.75 + 0.5·Threat01) · (0.75 + 0.5·u)`, кламп `0.15..2.2` м/с |
| Угловая скорость | случайная единичная ось × `(2.5 + 7·Fear01) · (0.8 + 0.4·u)`, кламп magnitude `1..12` рад/с |
| Трение | базовое типа ±0.04, кламп `0.55..0.9` |
| Упругость | базовая типа ±0.03, кламп `0.08..0.35` |
| Масса | `объём × плотность ±3 %`, кламп `1.0..6.0` кг |
| Срок жизни | `(20 + 20·Fear01) · (Panic ? 0.85 : 1) · (0.9 + 0.2·u)`, кламп `10..45` с |
| Деспавн | `DespawnTick = SpawnTick + ceil(LifetimeSeconds)`; удаление при `tick ≥ DespawnTick` |
| Идентификатор | `Mix(brickSeed ^ const)`, ненулевой и уникальный внутри всплеска |
| Теги | `PlayerId`, `EpisodeId`, `Cause`, `Seed`, `Kind` |

Все параметры конечные; `BrickSpawnSpec.Clamped()` повторно клампит размеры, массу, координаты, скорости,
кватернион (нормализация или тождественный `(0,0,0,1)` при нулевой норме), трение/упругость и срок жизни.

### 3.4. Подбор и использование (`BrickPickupRules`)

- `FearBrickDirector.TryPickup(brickId, playerId, tick)` убирает кирпич из активных и возвращает
  `BrickPickup` (`Kind`, `MassKg`, `MaterialTag`, `MaterialUnits`, `CanThrow`, `ThrowSpeedMps`,
  `Description`); скорость броска `clamp(9.5 - масса, 3.5, 8.5)` м/с.
- `BrickPickupRules.Use(pickup, use)`:
  - `Throw` → `ThrowSpeedMps`, `ThrowUpSpeedMps = 0.35 × скорость`;
  - `Material` → `MaterialUnits`, `MaterialTag`;
  - `Decoration` → декоративный трофей;
  - неизвестный `BrickUseKind` → `Success = false`.
Инвентарь, крафт и реальная физика броска не реализованы (следующие фазы).

---

## 4. Каталог реплик и событий (`FearBrickLines`)

`FearBrickLines.All` (29 шаблонов) покрывает все `FearBrickLineKind`: `Subtitle`, `Tts`, `Toast`, `Diary`,
`Media`, `PetReaction`, `CoopReaction`, `Achievement`, `SoundCue`, `VisualCue`. У каждого вида есть
мягкие (`SoftSafe`) шаблоны; в `Soft` выбираются только они. Плейсхолдер `{count}` заменяется
культуронезависимо (`CultureInfo.InvariantCulture`). Выбор шаблона детерминирован сидом тика.

`FearBrickLines.Compose(level, cause, soft, seed, brickCount, firstEpisode, panicSeries)` возвращает
`FearBrickNarrative`:

- `Subtitle`/`TtsText`/`Toast`/`DiaryEntry`/`MediaHeadline`/`PetReaction`/`CoopReaction` — оригинальные
  цензурные тексты с фирменным юмором («пилот не выдержал: со звоном выпал строительный материал»,
  «внутренний кирпичный завод запущен», «напарник предлагает скинуться на цемент»);
- `AchievementId`/`AchievementText`:
  - `fear_bricks_first` («Первый кирпич») — первый всплеск первого эпизода;
  - `fear_bricks_panic_masonry` («Каменщик паники») — паническая серия;
- `SoundCue`/`VisualCue` — идентификаторы для будущих звука/эффектов
  (`brick_drop_clatter`, `brick_burst_clink`, `brick_burst_dust`, `brick_puff_small`);
- `LoreHook` — шутка-отсылка к «Футураме» (`FuturamaLoreHook`), без цитат и чужого контента.

---

## 5. API

### 5.1. `FearBrickSettings`

`Intensity` (`Off`/`Soft`/`Full`), `MaxActiveBricks` (0..128, по умолчанию 32), `MaxBricksPerBurst`
(1..12, 6), `MaxBurstsPerEpisode` (1..32, 6), `EpisodeCooldownSeconds` (0..3600, 45),
`PanicBurstCooldownSeconds` (1..3600, 12), пороги стадий (20/45/70/90), `DecayPerSecond` (1.0),
`SafeZoneDecayPerSecond` (14.0), `SoftGainPermille` (500), `SoftDecayPermille` (1250),
`SedativeGainPermille` (500). Методы: `Normalize()`, `Clamped()`, свойства `EffectiveGainPermille`,
`EffectiveDecayPermille`, `EffectiveActiveBrickLimit` (Soft ≤ 8), `EffectiveBurstsPerEpisode` (Soft ≤ 2).

### 5.2. `FearBrickInput`

`Tick`, `DeltaSeconds`, `PlayerId`, `SeedSalt`, `EncounterStage?`, `EncounterDistance01`, `Threat?`,
`Darkness01`, `Storm`, `LightningFlash`, `SharpSound`, `MonsterSeen`, `InChase`, `LowSanity`, `AllyCount`,
`CoopSupport`, `InSafeZone`, `HasLight`, `AvoidsEyeContact`, `SedativeActive`, `InCover`.

### 5.3. `FearBrickState` / `FearBrickDirector`

- `FearBrickDirector.Create(worldSeed, settings?)`, `Update(input) → FearBrickTickResult`,
  `TryPickup(brickId, playerId, tick) → BrickPickup?`, `Reset()`, `Clamp()`, `Snapshot()`,
  `Restore(FearBrickState)`, `WriteState()`, `ReadState(json, settings?)`.
- `FearBrickTickResult`: `Tick`, `DeltaSeconds`, `PlayerId`, `FearValue`, `Level`, `PreviousLevel`,
  `LevelChanged`, `InSafeZone`, `TremorPercent`, `BreathPerMinute`, `AttentionNoise01`, `AttractsAttention`,
  `Drivers`, `Modifiers`, `SpawnedBricks`, `DespawnedBrickIds`, `ActiveBrickCount`, `EpisodeId`,
  `EpisodeBurstCount`, `PanicSeriesActive`, `Narrative?`.
- `FearBrickState`: `WorldSeed`, `CurrentTick`, `HasProcessedTick`, `FearValue`, `Level`,
  `ActiveEpisodeId`, `EpisodeStartedTick`, `EpisodeBurstCount`, `LastTerrifiedTriggerTick`,
  `LastPanicBurstTick`, `TotalEpisodes`, `TotalPanicBursts`, `TotalBricksSpawned`, `ActiveBricks`
  (новые в конце, порядок сохраняется); `Clamped(settings?)`, `Normalize(settings?)`.

### 5.4. `FearBrickStateSave` (JSON schema 1)

```
{
  "schemaVersion": 1,
  "worldSeed": 123,
  "currentTick": 20,
  "hasProcessedTick": true,
  "fearValue": 100,
  "level": "panic",
  "activeEpisodeId": 1,
  "episodeStartedTick": 1,
  "episodeBurstCount": 2,
  "lastTerrifiedTriggerTick": 1,
  "lastPanicBurstTick": 13,
  "totalEpisodes": 1,
  "totalPanicBursts": 2,
  "totalBricksSpawned": 8,
  "activeBricks": [ { "brickId": 123, "kind": "standard", "cause": "panicBurst", ... } ]
}
```

- `ToJson()` (экземпляр) и `ToJson(FearBrickState, settings?)` — детерминированный camelCase JSON,
  System.Text.Json, инвариантные числа, строковые enum-значения (`JsonStringEnumConverter`,
  целые значения enum запрещены).
- `FromJson(string)` — строгая структурная проверка: несовместимая `schemaVersion`, отсутствие/`null`
  массива `activeBricks`, `null`-элементы, `brickId = 0`, дубли `brickId`, неизвестные enum,
  нечисловые (`NaN`/`Infinity`) значения → `InvalidDataException`; битый/пустой JSON → `InvalidDataException`.
- `TryFromJson(string?, out FearBrickStateSave?)` — без исключений.
- `Clamped(settings?)` — нормализованная копия сохранения: клампы чисел/счётчиков/сентинелов,
  согласование стадии с порогами, удаление нулевых/дублирующихся/просроченных кирпичей, обрезка
  активных кирпичей до лимита (сохраняются самые новые, порядок стабилен).
- `Normalize(settings?)` — превращает сохранение в нормализованное `FearBrickState`.
- `Capture(FearBrickState)` — снимок рантайм-состояния в DTO.

---

## 6. Детерминизм и запреты

- Сиды: `FearBrickSeeds.Root(worldSeed) = SeedHelper.Combine(worldSeed, "fear-bricks")`;
  `For(worldSeed, playerId, tick, seedSalt)` смешивает корень с `playerId`, `max(0, tick)`, `seedSalt`
  и `ContentVersion = 1` через SplitMix64-финализатор. Тег `"fear-bricks"` изолирует модуль от
  `HorrorSeeds` (`"horror"`) и других подсистем; проверяется тестом.
- `System.Random`, системные часы, `Guid`, `GetHashCode`, строковые хеши .NET, `Godot`, консоль,
  блокирующие вызовы и текущая культура не используются (проверяется `FearBricksForbiddenApiTests`).
- Культуронезависимость: System.Text.Json camelCase, `CultureInfo.InvariantCulture` в форматировании
  текстов; настройки/состояние/JSON проверены unit-тестами.
- Лимиты записей: активные кирпичи ограничены `MaxActiveBricks`; при нормализации лишние/битые записи
  отбрасываются детерминированно.

---

## 7. Что НЕ входит в Phase 0 (следующие фазы)

- 3D-спавн `RigidBody3D`, реальная физика Godot, столкновения, звук удара, частицы и анимации;
- звук/визуал/субтитры/TTS/UI-тосты/ачивки/дневник/СМИ/реакции питомцев и кооп-напарников как
  исполняемые подсистемы (сейчас — только данные и шаблоны `FearBrickNarrative`);
- интеграция в `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden-реплеи, сеть/мультиплеер,
  экран настроек и `SaveGame` v1;
- реальный инвентарь, крафт, торговля, метательные снаряды и урон кирпичом;
- изменение существующего `HorrorFearModel`, `HorrorDirector`, `HorrorState` и каталога хоррорных рас.

---

## 8. План интеграции

1. **`HorrorFearModel` / `HorrorDirector`:** передавать `FearState`/стадию и дистанцию встречи во
   `FearBrickInput` (или объединить шкалы через адаптер, не ломая golden); использовать
   `FearBrickTickResult.AttentionNoise01` как вход для реакции рас на шум (`Noise`), а `Drivers`/`Modifiers`
   — для подсказок и предупреждений.
2. **Инвентарь (`InventorySystem`):** `BrickPickup` → предмет/стак (например, `ItemDefs`-совместимый
   brick-item) с `MaterialTag` и `MaterialUnits`; `BrickUseKind.Throw` → бросок/метательный снаряд,
   `Material` → крафт/стройка, `Decoration` → трофей каюты.
3. **Питомцы (`Pets`):** `FearBrickNarrative.PetReaction` → реплика/эмоция питомца; при высоком шуме —
   беспокойство/проверка страха питомца.
4. **Кооп:** `PlayerId` уже входит в сид; `CoopSupport`/`AllyCount` — от напарников рядом; реплики
   `CoopReaction`, синхронизация эпизодов/кирпичей только как событий по сети (без расхождения сидов).
5. **TTS/дневник/СМИ/ачивки:** `TtsText` → очередь озвучки; `DiaryEntry` → запись дневника (тон/настройки
   болтливости); `MediaHeadline` → жёлтая пресса; `AchievementId` → существующая система достижений
   (однократная выдача в её сторе).
6. **Сейв:** `FearBrickStateSave` подключить к общей схеме сохранения (миграция schema 1), `ReadState`
   при загрузке и `WriteState` при автосейве.

---

## 9. Риски и производительность (LowSpec)

- **Стоимость тика:** O(активные кирпичи) на деспавн/лимиты; генерация — один `DeterministicRandom`
  и фиксированное число арифметических операций на кирпич; аллокации — только при фактическом всплеске
  (списки и шаблоны). При `MaxActiveBricks = 32` и `MaxBricksPerBurst = 6` нагрузка на тик минимальна.
- **LowSpec:** `Soft` автоматически урезает лимиты (≤ 8 активных, ≤ 2 всплесков в эпизоде, ≤ 2 кирпичей
  за всплеск); цена кирпичей (масса ~2.3–4.8 кг, количество до 4–6) подобрана так, чтобы будущий
  `RigidBody3D`-спавн не создавал пиков даже на слабых машинах; звук/частицы/реплики стоит включать
  дозированно (только на всплеск, не на каждый тик).
- **Риск расхождения сидов:** любое изменение формул/каталога требует поднять
  `FearBrickSeeds.ContentVersion`, иначе старые сейвы/реплеи дадут другие кирпичи.
- **Риск рекурсии триггеров:** паническая серия ограничена кулдауном и числом всплесков; новый эпизод —
  кулдауном и закрытием эпизода при спаде ниже `Terrified`; лимит активных кирпичей блокирует новые
  всплески без расхода кулдауна.
- **Риск переполнения счётчиков/битого сейва:** счётчики насыщаются, `Normalize`/`Clamped` прижимают
  значения, отбрасывают нулевые/дублирующиеся/просроченные кирпичи, `FromJson` отвергает структурный
  мусор.
- **Риск цензуры/тоналитета:** `Soft` использует только `SoftSafe`-шаблоны; все тексты оригинальные,
  без шок-контента и чужих цитат; отсылка к «Футураме» — только шутка/лор-крючок.
