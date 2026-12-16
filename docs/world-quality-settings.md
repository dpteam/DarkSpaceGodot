# Настройки качества мира и графики (SpaceEngine-стиль)

**Дата:** 2026-12-16
**Ветка:** `zz/quality-presets` (от `1788346`)
**Суть:** модель, пресеты и UI-вкладка «МИР» для качества бесшовного мира, графики и процедурной генерации:
скорость/бюджеты генерации и стриминга, Land LOD, детализация объектов/атмосфер/террейна/текстур,
лимиты активных объектов и чанков, масштаб рендера, лимит FPS, тени, частицы, звёзды/пыль, бюджет ОЗУ
и энергосбережение. Пресеты: **«Potato PC»**, **«Илья Anbernic»**, **«Easy»**, **«Гадалка»**,
**«High School»**, **«Steam Deck»**, **«DPT Quantum PC2»** + **«Авто»**. Без сети, без внешних ассетов,
без изменений `ROADMAP`/`MEMORY`/`GuideContent`.

---

## 1. Файлы

| Файл | Назначение |
|---|---|
| `src/Core/UI/WorldQualitySettings.cs` | Чистое ядро (без Godot): `WorldQualityPreset`, `WorldQualitySettings`, `WorldQualityPresetInfo`, `WorldQualityPresets`. |
| `src/Core/Audio/GameSettings.cs` | Не менялся: секция `worldQuality` (`WorldQuality`), `Clone`/`Normalize`/`TryFromJson`/`ToJson`; старые `settings.json` без секции получают Auto-пресет. |
| `src/UI/Menus/SettingsPanel.cs/.tscn` | Вкладка «МИР»: выбор пресета, кнопка «Применить пресет», 18 ползунков в две колонки, переключатель «Энергосбережение», подсказки клавиатуры/геймпада, фокус-цепочка. |
| `tests/UnitTests/WorldQualitySettingsTests.cs` | Unit-тесты пресетов/названий, минимума Potato PC и максимума DPT, экономичности Anbernic, энерго-нюансов Steam Deck, `Auto`/LowSpec, клампов, миграции старой схемы v1, JSON round-trip, обратной совместимости `GameSettings`. |
| `docs/world-quality-settings.md` | Этот документ. |

`SettingsStore` не менялся: он уже сохраняет `GameSettings` в `user://settings.json` (дебаунс 0.35 с,
атомарная запись через `.tmp`, при закрытии панели — `SaveNowIfDirty`).

---

## 2. Модель `WorldQualitySettings`

### 2.1. Поля генерации/мира

| Поле C# | Ключ JSON | Диапазон | Дефолт (High School) | Смысл |
|---|---|---|---:|---|
| `Version` | `version` | `1..2` (текущая `2`) | `2` | Версия схемы; вне диапазона сбрасывается в `2`, `1` мигрирует. |
| `Preset` | `tier` | `0..7` | `0` (`Auto`) | `Auto=0, PotatoPc=1, Easy=2, Gadalka=3, HighSchool=4, DptQuantumPc2=5, SteamDeck=6, IlyaAnbernic=7`. |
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

### 2.2. Поля графики/памяти (новые в схеме v2)

| Поле C# | Ключ JSON | Диапазон | Дефолт (High School) | Смысл |
|---|---|---|---:|---|
| `RenderScale` | `renderScale` | `50..100` | `100` | Масштаб рендера 3D-кадра относительно окна, %. |
| `FpsLimit` | `fpsLimit` | `0..240` | `120` | Лимит FPS; `0` — без ограничения. |
| `Shadows` | `shadows` | `0..3` | `2` | Тени: 0 — выключены, 3 — максимум. |
| `Particles` | `particles` | `0..3` | `2` | Плотность частиц/эффектов: 0 — выключены. |
| `TextureDetail` | `textureDetail` | `0..3` | `2` | Детализация текстур/материалов. |
| `RamBudgetMb` | `ramBudgetMb` | `32..4096` | `512` | Бюджет ОЗУ на кэши/стриминг, МБ. |
| `StarCount` | `starCount` | `100..2000` | `800` | Число звёзд неба. |
| `DustDensity` | `dustDensity` | `0..3` | `2` | Плотность космической пыли. |
| `PowerSaving` | `powerSaving` | `false/true` | `false` | Энергосбережение для портативок/Steam Deck. |

Поле `Preset` в JSON названо `tier` намеренно: в `settings.json` не должно быть подстроки `preset`,
чтобы не смешивать пресеты качества мира с пресетами громкости (их id в JSON не хранятся —
см. `MenuAudioPresetsTests.Presets_HaveNoSideEffectsOnJsonFormat`).

### 2.3. Клампы, нормализация, миграция и битые данные

- `Normalize()`: `Version` вне `[1; 2]` → `2`; неизвестный `Preset` (например, `99`) → `Auto`;
  все целые поля зажимаются в свои диапазоны (`Math.Clamp`); `PowerSaving` — bool как есть.
- **Миграция схемы v1 (`version: 1`)**: старые 10 числовых полей сохраняются; новые 9 полей
  заполняются каноническими значениями пресета из `tier` (`tier 1..5` → Potato PC/Easy/Гадалка/
  High School/DPT Quantum PC2, `tier 0` → High School). Если старые поля в точности совпадали с
  каноническим пресетом v1 (`LowSpec..Ultra`), он обновляется до нового эталона
  (`LowSpec→Potato PC`, `Ultra→DPT Quantum PC2`). Ручные правки старых полей не перезаписываются.
- `GameSettings.Normalize()` вызывает `WorldQuality ??= new(); WorldQuality.Normalize();` — `null`-секция
  и мусорные числа не роняют загрузку.
- `WorldQualitySettings.TryFromJson` / `GameSettings.TryFromJson`: пустой/null/невалидный JSON или строка
  вместо числа → `false` + дефолтные настройки; комментарии, висячие запятые и числа строками
  (`"175"`) допускаются общими `JsonSerializerOptions` (camelCase, инвариантная культура).
  Переполнение (`1e999`) → `JsonException` → `false` + дефолты.
- `Clone()` и `CopyFrom()` копируют все 19 полей; `GameSettings.Clone()` глубоко копирует `WorldQuality`.

---

## 3. Пресеты

### 3.1. Генерация и мир

| Пресет | tier | GenSpeed | GenRate | Streaming | LandLod | ObjDetail | ObjDist | Atmosphere | Terrain | MaxActive | Chunk |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Potato PC | 1 | 50 | 1 | 8 | 0 | 0 | 25 | 0 | 0 | 16 | 1 |
| Илья Anbernic | 7 | 50 | 1 | 16 | 0 | 0 | 35 | 0 | 0 | 32 | 2 |
| Easy | 2 | 75 | 3 | 24 | 1 | 1 | 50 | 1 | 1 | 48 | 4 |
| Гадалка | 3 | 100 | 6 | 48 | 2 | 2 | 100 | 1 | 2 | 128 | 8 |
| High School | 4 | 150 | 10 | 96 | 3 | 3 | 150 | 2 | 2 | 256 | 16 |
| Steam Deck | 6 | 175 | 14 | 160 | 4 | 3 | 180 | 3 | 3 | 384 | 24 |
| DPT Quantum PC2 | 5 | 200 | 32 | 256 | 4 | 3 | 200 | 3 | 3 | 2048 | 32 |
| Auto | 0 | — | — | — | — | — | — | — | — | — | — |

### 3.2. Графика, память и энергосбережение

| Пресет | RenderScale | FpsLimit | Shadows | Particles | Texture | RAM, МБ | Stars | Dust | PowerSaving |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---|
| Potato PC | 50 | 30 | 0 | 0 | 0 | 32 | 100 | 0 | нет |
| Илья Anbernic | 50 | 30 | 0 | 0 | 0 | 48 | 150 | 0 | да |
| Easy | 70 | 60 | 1 | 1 | 1 | 64 | 250 | 1 | нет |
| Гадалка | 80 | 60 | 1 | 1 | 1 | 128 | 400 | 1 | нет |
| High School | 100 | 120 | 2 | 2 | 2 | 512 | 800 | 2 | нет |
| Steam Deck | 100 | 40 | 3 | 2 | 3 | 1024 | 1500 | 2 | да |
| DPT Quantum PC2 | 100 | 0 (без лимита) | 3 | 3 | 3 | 4096 | 2000 | 3 | нет |
| Auto | — | — | — | — | — | — | — | — | — |

`Auto` — не отдельная строка значений: `ResolvePreset(Auto, lowSpec)` возвращает `IlyaAnbernic` при
`lowSpec = true` (Anbernic H700 / Mali-G31 / `DARKSPACE_LOW_SPEC=1`) и `HighSchool` иначе.
`WorldQualityPresets.DisplayTitle(Auto, lowSpec)` даёт «Авто (Илья Anbernic)» / «Авто (High School)».

### 3.3. Рекомендации по устройствам

- **Potato PC** — «самые низкие, какие возможно»: все поля на нижних границах диапазонов
  (LOD 0, генерация 50%/1/с, 1 чанк, 16 объектов, 32 МБ ОЗУ, без теней/частиц/пыли/атмосферы/текстур,
  render scale 50%, лимит 30 FPS). Эффективная генерация 0.5 чанка/с, стриминг 4 ед/тик.
- **Илья Anbernic** — сбалансированный handheld-профиль под Anbernic H700 / Mali-G31:
  render scale 50% (низкое разрешение), 30 FPS, энергосбережение, малый бюджет ОЗУ 48 МБ,
  LOD 0, генерация 50%/1/с, 2 чанка, 32 объекта, без теней/частиц/пыли/текстур;
  `PlatformProfile.LowSpec` продолжает включать щадящий 320×240 UI и короткие порталы.
- **Easy / Гадалка / High School** — низкие / средние / высокие для слабых ПК, средних машин и обычного ПК.
- **Steam Deck** — ультра-качество (LandLod 4, объекты/атмосфера/террейн/текстуры/тени 3, render 100%)
  с нюансами энергопотребления Linux/портативки: лимит 40 FPS, `PowerSaving = true`, чуть ниже фоновая
  генерация (175%/14 чанков/с/160 стриминг/24 чанка) и меньший лимит активных объектов (384),
  бюджет ОЗУ 1 ГБ (из общих 16 ГБ), частицы/пыль 2.
- **DPT Quantum PC2** — ультра/максимум: все поля на верхних границах (200%/32/с/256/2048 объектов,
  LOD 4, 100% render scale, тени/частицы/текстуры/пыль 3, звёзд 2000, ОЗУ 4096 МБ, без лимита FPS).

### 3.4. API пресетов

```csharp
WorldQualitySettings.ApplyPreset(WorldQualityPreset preset, bool lowSpec = false);
// Заполняет все поля эталоном; для Auto — значениями авто-выбора, Preset остаётся Auto.

WorldQualityPreset? detected = settings.DetectPreset();
// Сравнивает все поля с эталонами Potato PC..DPT Quantum PC2; null — значения изменены вручную.

WorldQualitySettings effective = settings.Resolve(lowSpec);
// Нормализованная копия для рендера/симуляции: Auto с каноническими значениями превращается
// в IlyaAnbernic/HighSchool (и Preset становится конкретным). Ручные значения при Preset=Auto сохраняются.

WorldQualityPresets.ResolvePreset(preset, lowSpec); // Auto -> IlyaAnbernic/HighSchool
WorldQualityPresets.NextPreset(current, step);      // цикл Auto -> Potato PC -> Илья Anbernic -> Easy ->
                                                    // Гадалка -> High School -> Steam Deck -> DPT Quantum PC2
WorldQualityPresets.Matches(left, right);           // равенство всех полей (18 int + PowerSaving)
WorldQualityPresets.MaxTier;                        // 7 — максимум числового tier для UI-ползунка
```

### 3.5. Формулы эффективных величин

| Свойство | Формула |
|---|---|
| `GenerationSpeed` | множитель `GenerationSpeed / 100` (0.5..2.0) |
| `EffectiveGenerationRate` | `GenerationRate × GenerationSpeed / 100` (чанков/с) |
| `EffectiveStreamingBudget` | `StreamingBudget × GenerationSpeed / 100` (единиц/тик) |
| `ObjectDistanceScale` | `ObjectDistance / 100` (0.25..2.0) |
| `LandLodFactor` | `LandLod: 0→0.25, 1→0.5, 2→1.0, 3→1.5, 4→2.0` |
| `TerrainOctaves` | `TerrainDetail + 2` (2..5 октав) |
| `AtmosphereSteps` | `AtmosphereQuality: 0→8, 1→12, 2→16, 3→24` шага |
| `RenderScaleFactor` | `RenderScale / 100` (0.5..1.0) |
| `ParticleDensity` | `Particles / 3.0` (0..1) |
| `HasFpsLimit` / `EffectiveFpsLimit` | `FpsLimit > 0`; зажатое `0..240` (0 — без ограничения) |

Пример: `Гадалка` даёт `EffectiveGenerationRate = 6 × 100/100 = 6` чанков/с и
`EffectiveStreamingBudget = 48`; при `GenerationSpeed = 200` те же поля дают 12 чанков/с и 96 единиц.
`Potato PC` — 0.5 чанка/с (1 × 0.5) и 4 единицы/тик. `Steam Deck` — 24.5 чанка/с и 280 единиц/тик
против 32 чанков/с и 384 единиц/тик у `DPT Quantum PC2`.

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
| `RenderScale` | Корневой `SubViewport`/3D-вьюпорт, `GetViewport().Scaling3DScale` (если доступно) | Множитель `RenderScaleFactor` (0.5..1.0); UI/меню рисуются в 640×480 отдельно. |
| `FpsLimit` | `Engine.MaxFps` / ограничитель кадра | `EffectiveFpsLimit` (0 — не трогать `Engine.MaxFps`); особенно 30/40 для портативок. |
| `Shadows` | Направленный свет/шейдеры теней | 0 — тени выключены; 1..3 — размер карты/дальность/каскады. |
| `Particles` / `DustDensity` | `GpuParticles3D` пыли/эффектов, звёздная пыль кокпита | `ParticleDensity` (0..1), `DustDensity` 0..3 как кратность плотности. |
| `TextureDetail` | Процедурные материалы/шейдеры планет и объектов | 0..3 — октавы/размер процедурных текстур, включать/выключать детальные слои. |
| `StarCount` | Небо/звёздный фон | Число звёзд в `MultiMesh`/шейдере (100..2000). |
| `RamBudgetMb` | `WorldCache`/пулы/стриминг | Верхняя граница байтов кэшей (`RamBudgetMb * 1024L * 1024L`); при превышении — LRU-выгрузка. |
| `PowerSaving` | Фоновые генераторы/обновления, портативки | Снижать фоновую частоту генерации/обновлений, откладывать тяжёлые задачи при бездействии. |

### 4.3. LowSpec и Auto

- На слабых устройствах `PlatformProfile.LowSpec == true` (Linux arm64 или `DARKSPACE_LOW_SPEC=1`).
- Новый `GameSettings` и старый `settings.json` без `worldQuality` дают `Preset = Auto` +
  эталон `High School`. `Resolve(lowSpec)` на слабом устройстве вернёт значения `Илья Anbernic`
  (ползунки UI показывают «Авто (Илья Anbernic)»), на обычном ПК — `High School`
  («Авто (High School)»).
- Явный пресет (`Potato PC`/`Илья Anbernic`/`Easy`/`Гадалка`/`High School`/`Steam Deck`/`DPT Quantum PC2`)
  всегда перекрывает авто-выбор.
- Если пользователь двигает ползунок или переключатель при `Preset = Auto`, UI материализует текущий
  авто-эталон в конкретный пресет (`IlyaAnbernic` или `HighSchool`), затем применяет правку — статус
  показывает «Пресет: вручную» (или имя пресета, если значения снова совпали с эталоном). `Auto` с
  ручными значениями `Resolve` не перетирает.
- Кнопка «Применить пресет» повторно применяет выбранный пресет к ползункам (удобно после ручных правок).

---

## 5. UI: вкладка «МИР»

Панель `SettingsPanel` 616×444 при базовых 640×480; `TabCount = 4`: «ЗВУК» (0), «ВИД» (1),
«МИР» (2), «УПРАВЛЕНИЕ» (3). Вкладки переключаются кликом, `Tab`/`Shift+Tab`, `LB`/`RB`.
Существующие вкладки, `Esc`, портальные переходы и фокус не менялись.

Содержимое `WorldPage` (компактные две колонки `WorldLeft`/`WorldRight`, шрифт 10–11, помещается
в 312 px области страниц):

- заголовок «КАЧЕСТВО МИРА И ГРАФИКИ»;
- строка пресета: подпись «Пресет качества», `PresetSlider` (0..7, шаг 1, значение — `tier`),
  подпись `PresetValue` («Авто (High School)», «Steam Deck», «Илья Anbernic», …); смена ползунка сразу
  применяет эталон;
- строка действий: кнопка «Применить пресет» и статус
  («Активно: Авто → High School» / «Пресет: Steam Deck» / «Пресет: вручную» / «Авто: ручные значения»);
- левая колонка (9 ползунков): «Масштаб рендера» (50–100%, шаг 5), «Лимит FPS» (0–240, шаг 10;
  0 — «Без лимита»), «Тени» (0–3), «Частицы» (0–3), «Текстуры» (0–3), «Скорость генерации» (50–200%, шаг 5),
  «Темп генерации» (1–32/с), «Бюджет стриминга» (8–256, шаг 4), «Land LOD (рельеф)» (0–4);
- правая колонка (9 ползунков + переключатель): «Детализация объектов» (0–3),
  «Дальность объектов» (25–200%, шаг 5), «Детализация атмосферы» (0–3), «Детализация террейна» (0–3),
  «Лимит объектов» (16–2048, шаг 8), «Лимит чанков» (1–32), «Бюджет ОЗУ» (32–4096 МБ, шаг 16),
  «Звёзды неба» (100–2000, шаг 50), «Плотность пыли» (0–3), `CheckButton` «Энергосбережение»;
- подсказка `WorldHint` пересобирается в `_Process` через `Controls.Format`:
  `{up}/{down} — выбор · {left}/{right} — значение · {confirm} — применить`
  (клавиатура/геймпад/PlayStation-глифы, как в остальных вкладках).

Любое изменение вызывает `SettingsStore.MarkDirty()` и `Controls.NotifySettingsChanged()`, звук
`UiCue.Slider`/`Click`/`Confirm`/`ToggleOn`/`ToggleOff`; сохранение — через `SettingsStore`
(дебаунс / при закрытии панели). Фокус-цепочка вкладки: `PresetSlider` → `ApplyPresetButton` →
18 ползунков (левая колонка, затем правая) → `PowerSavingToggle` → кнопка «Закрыть»
(сосед слева/справа — сам контрол, чтобы стрелки меняли значение, а не уводили фокус).

---

## 6. Проверка

- `dotnet build DarkSpace.sln -v q` — 0 предупреждений, 0 ошибок.
- `dotnet test tests/UnitTests/UnitTests.csproj` — зелёные (включая `WorldQualitySettingsTests`
  — 30 тестов/30 кейсов с Theory, `AudioSettingsTests`, `MenuAudioPresetsTests`, `MenuPanelGlyphTests`,
  `DiagnosticsReportTests`).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — зелёные.
- Headless smoke главного меню (Godot 4.7.1 mono console, `--headless --path <worktree> --quit-after …`) — exit 0.
- Визуальная проверка вкладки «МИР» при 640×480 (временные `zz_*` пробы удалены, `.local/qa` не тронут):
  все 18 ползунков, переключатель и кнопка влезают в панель, пресеты/слайдеры меняются и сохраняются
  в `settings.json`.

---

## 7. Ограничения и риски

- Реальные потребители (генерация бесшовного мира, атмосфера, террейн, объекты, рендер-скейл, тени,
  частицы, звёзды, лимит FPS, бюджеты ОЗУ/пулы) подключают поля отдельными задачами: в этой ветке
  изменены только ядро настроек, UI и тесты/док.
- `src/Core/Seamless/**`, `src/Core/Atmosphere/**`, `src/Core/Exotic/**`, `src/Core/Simulation/**`,
  `src/Core/Audio/**`, `SystemFlightView*.cs`, `project.godot`, сеть, хаб, `ROADMAP/README/MEMORY/GuideContent`,
  `MenuCosmosView`/`MainMenu`, `PlayerEditor*` и `VideoPage`/кнопка «Другая планета» не трогались.
- `WorldQuality` хранит целые значения и bool; дробных слайдеров нет, поэтому JSON и тесты детерминированы
  и не зависят от культуры. Неизвестные поля JSON игнорируются (прямая совместимость вперёд).
- `Auto` с ручными значениями сохраняет ручные значения при `Resolve`; чтобы вернуться к
  платформенному авто-выбору, достаточно выбрать «Авто» в ползунке пресета или нажать «Применить пресет».
- Миграция v1 обновляет только канонические старые пресеты; если в старом файле значения были
  изменены вручную, старые 10 полей сохраняются как есть, а новые поля берутся из пресета tier.
