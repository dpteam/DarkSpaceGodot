# Настройки качества мира (SpaceEngine-стиль)

**Дата:** 2026-12-16
**Ветка:** `zz/world-quality-settings` (от `11788ad`)
**Суть:** модель, пресеты и UI-вкладка «МИР» для качества бесшовного мира и процедурной генерации:
скорость/бюджеты генерации и стриминга, Land LOD, детализация объектов/атмосфер/террейна,
лимиты активных объектов и чанков. Без сети, без внешних ассетов, без изменений `ROADMAP`/`MEMORY`/`GuideContent`.

---

## 1. Файлы

| Файл | Назначение |
|---|---|
| `src/Core/UI/WorldQualitySettings.cs` | Чистое ядро (без Godot): `WorldQualityPreset`, `WorldQualitySettings`, `WorldQualityPresetInfo`, `WorldQualityPresets`. |
| `src/Core/Audio/GameSettings.cs` | Секция `worldQuality` (`WorldQuality`), `Clone`/`Normalize`/`TryFromJson`/`ToJson`; старые `settings.json` без секции получают Auto-пресет. |
| `src/UI/Menus/SettingsPanel.cs/.tscn` | Вкладка «МИР»: выбор пресета, кнопка «Применить пресет», 10 ползунков с числовыми значениями, подсказки клавиатуры/геймпада, фокус-цепочка. |
| `tests/UnitTests/WorldQualitySettingsTests.cs` | Unit-тесты пресетов, `Auto`/LowSpec, клампов, `Clone`, JSON round-trip, обратной совместимости `GameSettings`. |
| `docs/world-quality-settings.md` | Этот документ. |

`SettingsStore` не менялся: он уже сохраняет `GameSettings` в `user://settings.json` (дебаунс 0.35 с,
атомарная запись через `.tmp`, при закрытии панели — `SaveNowIfDirty`).

---

## 2. Модель `WorldQualitySettings`

| Поле C# | Ключ JSON | Диапазон | Дефолт (Auto/High) | Смысл |
|---|---|---|---:|---|
| `Version` | `version` | `1` (текущая) | `1` | Версия схемы; вне `[1; 1]` сбрасывается в `1`. |
| `Preset` | `tier` | `0..5` | `0` (`Auto`) | `Auto=0, LowSpec=1, Low=2, Medium=3, High=4, Ultra=5`. |
| `GenerationSpeed` | `generationSpeed` | `50..200` | `150` | Скорость/бюджет генерации, % — множитель к темпу и бюджету стриминга. |
| `GenerationRate` | `generationRate` | `1..32` | `10` | Базовый темп генерации, чанков/с. |
| `StreamingBudget` | `streamingBudget` | `8..256` | `96` | Бюджет стриминга на тик, условных единиц. |
| `LandLod` | `landLod` | `0..4` | `3` | Land LOD: детализация поверхности/рельефа (0 — грубо, 4 — максимум). |
| `ObjectDetail` | `objectDetail` | `0..3` | `3` | Детализация объектов. |
| `ObjectDistance` | `objectDistance` | `25..200` | `150` | Дальность отрисовки объектов, %. |
| `AtmosphereQuality` | `atmosphereQuality` | `0..3` | `2` | Качество атмосферы (число шагов/слоёв). |
| `TerrainDetail` | `terrainDetail` | `0..3` | `2` | Детализация террейна (октавы/слои рельефа). |
| `MaxActiveObjects` | `maxActiveObjects` | `16..2048` | `256` | Лимит активных объектов мира. |
| `ChunkBudget` | `chunkBudget` | `1..32` | `16` | Лимит чанков в работе/очереди. |

Поле `Preset` в JSON названо `tier` намеренно: в `settings.json` не должно быть подстроки `preset`,
чтобы не смешивать пресеты качества мира с пресетами громкости (их id в JSON не хранятся —
см. `MenuAudioPresetsTests.Presets_HaveNoSideEffectsOnJsonFormat`).

### 2.1. Клампы, нормализация, битые данные

- `Normalize()`: `Version` вне `[1; CurrentVersion]` → `1`; неизвестный `Preset` (например, `99`) → `Auto`;
  все целые поля зажимаются в свои диапазоны (`Math.Clamp`).
- `GameSettings.Normalize()` вызывает `WorldQuality ??= new(); WorldQuality.Normalize();` — `null`-секция
  и мусорные числа не роняют загрузку.
- `WorldQualitySettings.TryFromJson` / `GameSettings.TryFromJson`: пустой/null/невалидный JSON или строка
  вместо числа → `false` + дефолтные настройки; комментарии, висячие запятые и числа строками
  (`"175"`) допускаются общими `JsonSerializerOptions` (camelCase, инвариантная культура).
  Переполнение (`1e999`) → `JsonException` → `false` + дефолты.
- `Clone()` и `CopyFrom()` копируют все поля; `GameSettings.Clone()` глубоко копирует `WorldQuality`.

---

## 3. Пресеты

| Пресет | tier | GenerationSpeed | GenerationRate | StreamingBudget | LandLod | ObjectDetail | ObjectDistance | AtmosphereQuality | TerrainDetail | MaxActiveObjects | ChunkBudget |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| LowSpec | 1 | 50 | 1 | 12 | 0 | 0 | 25 | 0 | 0 | 24 | 1 |
| Low | 2 | 75 | 3 | 24 | 1 | 1 | 50 | 1 | 1 | 48 | 4 |
| Medium | 3 | 100 | 6 | 48 | 2 | 2 | 100 | 1 | 2 | 128 | 8 |
| High | 4 | 150 | 10 | 96 | 3 | 3 | 150 | 2 | 2 | 256 | 16 |
| Ultra | 5 | 200 | 16 | 192 | 4 | 3 | 200 | 3 | 3 | 512 | 32 |
| Auto | 0 | — | — | — | — | — | — | — | — | — | — |

`Auto` — не отдельная строка значений: `ResolvePreset(Auto, lowSpec)` возвращает `LowSpec` при
`lowSpec = true` (Anbernic H700 / Mali-G31 / `DARKSPACE_LOW_SPEC=1`) и `High` иначе.
`WorldQualityPresets.DisplayTitle(Auto, lowSpec)` даёт «Авто (LowSpec)» / «Авто (Высокое)».

### 3.1. API пресетов

```csharp
WorldQualitySettings.ApplyPreset(WorldQualityPreset preset, bool lowSpec = false);
// Заполняет все числовые поля эталоном; для Auto — значениями авто-выбора, Preset остаётся Auto.

WorldQualityPreset? detected = settings.DetectPreset();
// Сравнивает только числовые поля с эталонами LowSpec..Ultra; null — значения изменены вручную.

WorldQualitySettings effective = settings.Resolve(lowSpec);
// Нормализованная копия для рендера/симуляции: Auto с каноническими значениями превращается
// в LowSpec/High (и Preset становится конкретным). Ручные значения при Preset=Auto сохраняются.

WorldQualityPresets.ResolvePreset(preset, lowSpec); // Auto -> LowSpec/High
WorldQualityPresets.NextPreset(current, step);      // цикл Auto -> LowSpec -> Low -> Medium -> High -> Ultra
WorldQualityPresets.Matches(left, right);           // равенство числовых полей
```

### 3.2. Формулы эффективных величин

| Свойство | Формула |
|---|---|
| `GenerationSpeed` | множитель `GenerationSpeed / 100` (0.5..2.0) |
| `EffectiveGenerationRate` | `GenerationRate × GenerationSpeed / 100` (чанков/с) |
| `EffectiveStreamingBudget` | `StreamingBudget × GenerationSpeed / 100` (единиц/тик) |
| `ObjectDistanceScale` | `ObjectDistance / 100` (0.25..2.0) |
| `LandLodFactor` | `LandLod: 0→0.25, 1→0.5, 2→1.0, 3→1.5, 4→2.0` |
| `TerrainOctaves` | `TerrainDetail + 2` (2..5 октав) |
| `AtmosphereSteps` | `AtmosphereQuality: 0→8, 1→12, 2→16, 3→24` шага |

Пример: `Medium` даёт `EffectiveGenerationRate = 6 × 100/100 = 6` чанков/с и
`EffectiveStreamingBudget = 48`; при `GenerationSpeed = 200` те же поля дают 12 чанков/с и 96 единиц.
`LowSpec` даёт 0.5 чанка/с (1 × 0.5) и 6 единиц/тик — намеренно щадящий режим для H700.

---

## 4. Как читать настройки в рендере/симуляции

### 4.1. Точка входа

```csharp
using DarkSpace.Core.UI;
using DarkSpace.Gameplay;
using DarkSpace.UI.Menus;

// UI/Godot-слой (MainMenu, SystemFlightView, StationHubView, atmosphere/terrain views):
WorldQualitySettings q = SettingsStore.Current.WorldQuality.Resolve(PlatformProfile.LowSpec);

// Чистое ядро без Godot (симуляция/генерация): lowSpec передаёт вызывающий слой
// (в Core нельзя ссылаться на PlatformProfile из src/Gameplay).
WorldQualitySettings q = worldQuality.Resolve(lowSpec);
```

`Resolve` возвращает копию, поэтому кэшируйте её на старте сцены/мира или перечитывайте при
`Controls.NotifySettingsChanged()` / по событию открытия-закрытия настроек; живые изменения из
панели уже сохранены в `SettingsStore.Current` и помечены `SettingsStore.MarkDirty()`.

### 4.2. Куда подключать поля

| Поле | Потребитель (рекомендация) | Как использовать |
|---|---|---|
| `GenerationSpeed` | Планировщик генерации чанков/секторов в бесшовном мире (`src/Core/Seamless/**`) | Масштаб бюджета на тик: `EffectiveGenerationRate`, `EffectiveStreamingBudget`. |
| `GenerationRate` | Очередь генерации | Максимум новых чанков в секунду = `EffectiveGenerationRate` (не блокируя главный поток). |
| `StreamingBudget` | Стриминг/загрузка LOD-данных | Сколько условных единиц работы можно потратить за тик = `EffectiveStreamingBudget`. |
| `ChunkBudget` | Пул задач генерации | Не более `ChunkBudget` чанков одновременно в работе/очереди. |
| `MaxActiveObjects` | Реестр активных объектов системы | Верхняя граница числа активных кораблей/астероидов/объектов; лишние — в спящий/упрощённый LOD. |
| `LandLod` | Рельеф/поверхность планеты, `LandingOverlay`, терраин-меши | Шаг сетки/уровень квадродерева: `LandLodFactor` (0.25..2.0) или прямой индекс 0..4. |
| `ObjectDistance` | Дальность отрисовки/LOD объектов | Умножать базовую дальность на `ObjectDistanceScale`. |
| `ObjectDetail` | Модели/декали/детализация объектов | Индекс 0..3: 0 — силуэт/биллборд, 3 — полная детализация. |
| `AtmosphereQuality` | Атмосфера (`src/Core/Atmosphere/**`, шейдеры) | Число шагов `AtmosphereSteps` (8..24) или индекс 0..3 для качества шейдера. |
| `TerrainDetail` | Террейн/октавы шума | Число октав `TerrainOctaves` (2..5) или индекс 0..3. |

### 4.3. LowSpec и Auto

- На слабых устройствах `PlatformProfile.LowSpec == true` (Linux arm64 или `DARKSPACE_LOW_SPEC=1`).
- Новый `GameSettings` и старый `settings.json` без `worldQuality` дают `Preset = Auto` +
  эталон `High`. `Resolve(lowSpec)` на слабом устройстве вернёт значения `LowSpec` (ползунки UI
  показывают «Авто (LowSpec)»), на обычном ПК — `High` («Авто (Высокое)»).
- Явный пресет (`LowSpec`/`Low`/`Medium`/`High`/`Ultra`) всегда перекрывает авто-выбор.
- Если пользователь двигает ползунок при `Preset = Auto`, UI материализует текущий авто-эталон в
  конкретный пресет (`LowSpec` или `High`), затем применяет правку — статус показывает «Пресет: вручную»
  (или имя пресета, если значения снова совпали с эталоном). `Auto` с ручными значениями `Resolve`
  не перетирает.
- Кнопка «Применить пресет» повторно применяет выбранный пресет к ползункам (удобно после ручных правок).

---

## 5. UI: вкладка «МИР»

Панель `SettingsPanel` 616×444 при базовых 640×480; `TabCount = 4`: «ЗВУК» (0), «ВИД» (1),
«МИР» (2), «УПРАВЛЕНИЕ» (3). Вкладки переключаются кликом, `Tab`/`Shift+Tab`, `LB`/`RB`.
Существующие вкладки, `Esc`, портальные переходы и фокус не менялись.

Содержимое `WorldPage` (компактные строки, шрифт 10–11, помещается в 312 px области страниц):

- заголовок «КАЧЕСТВО МИРА»;
- строка пресета: подпись «Пресет качества», `PresetSlider` (0..5, шаг 1, значение — `tier`),
  подпись `PresetValue` («Авто (LowSpec)», «Среднее», …); смена ползунка сразу применяет эталон;
- строка действий: кнопка «Применить пресет» (повторное применение эталона) и статус
  («Активно: Авто → Высокое» / «Пресет: Высокое» / «Пресет: вручную» / «Авто: ручные значения»);
- 10 ползунков с числовыми значениями: «Скорость генерации» (50–200%, шаг 5),
  «Темп генерации» (1–32/с), «Бюджет стриминга» (8–256, шаг 8), «Land LOD (рельеф)» (0–4),
  «Детализация объектов» (0–3), «Дальность объектов» (25–200%, шаг 5),
  «Детализация атмосферы» (0–3), «Детализация террейна» (0–3),
  «Лимит активных объектов» (16–2048, шаг 16), «Лимит чанков» (1–32);
- подсказка `WorldHint` пересобирается в `_Process` через `Controls.Format`:
  `{up}/{down} — выбор · {left}/{right} — значение · {confirm} — применить`
  (клавиатура/геймпад/PlayStation-глифы, как в остальных вкладках).

Любое изменение вызывает `SettingsStore.MarkDirty()` и `Controls.NotifySettingsChanged()`, звук
`UiCue.Slider`/`Click`/`Confirm`; сохранение — через `SettingsStore` (дебаунс / при закрытии панели).
Фокус-цепочка вкладки: `PresetSlider` → `ApplyPresetButton` → 10 ползунков → кнопка «Закрыть»
(сосед слева/справа — сам контрол, чтобы стрелки меняли значение, а не уводили фокус).

---

## 6. Проверка

- `dotnet build DarkSpace.sln -v q` — 0 предупреждений, 0 ошибок.
- `dotnet test tests/UnitTests/UnitTests.csproj` — зелёные (включая `WorldQualitySettingsTests`,
  `AudioSettingsTests`, `MenuAudioPresetsTests`, `MenuPanelGlyphTests`, `DiagnosticsReportTests`).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — зелёные.
- Headless smoke главного меню (Godot 4.7.1 mono console, `--headless --path <worktree> --quit-after …`) — exit 0.
- Визуальная проверка вкладки «МИР» при 640×480 (временные `zz_*` пробы удалены, `.local/qa` не тронут):
  все 10 строк и кнопка влезают в панель, пресет/слайдеры меняются и сохраняются в `settings.json`.

---

## 7. Ограничения и риски

- Реальные потребители (генерация бесшовного мира, атмосфера, террейн, объекты) подключают поля
  отдельными задачами: в этой ветке изменены только ядро настроек, `GameSettings`, UI и тесты/док.
- `src/Core/Seamless/**`, `src/Core/Atmosphere/**`, `src/Core/Exotic/**`, `src/Core/Simulation/**`,
  `SystemFlightView*.cs`, `project.godot`, сеть, хаб, `ROADMAP/README/MEMORY/GuideContent` не трогались.
- `WorldQuality` хранит целые значения; дробных слайдеров нет, поэтому JSON и тесты детерминированы
  и не зависят от культуры. Неизвестные поля JSON игнорируются (прямая совместимость вперёд).
- `Auto` с ручными значениями сохраняет ручные значения при `Resolve`; чтобы вернуться к
  платформенному авто-выбору, достаточно выбрать «Авто» в ползунке пресета или нажать «Применить пресет».
