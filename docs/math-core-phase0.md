# Dark Space — детерминированное математическое ядро: Phase 0

**Дата:** 2026-12-17
**Статус:** Phase 0 реализована как автономный модуль `src/Core/Math/**`
(namespace `DarkSpace.Core.MathCore`). В генерацию мира, UI, сеть, снимок, golden и сейв
**не интегрирована**; существующие файлы не изменялись.
**Основание:** `ROADMAP.md` → «Струнная физика, квантовая гравитация и математическое ядро»
(«Детерминированное математическое ядро», «Константы как игровые артефакты/шифры»,
«Связь с генерацией мира»); `AGENT.md` §3 (детерминизм), §4.1 (physics-first), §6 (тесты).
**Область изменений:** только новые файлы `src/Core/Math/*.cs`,
`tests/UnitTests/MathCore*Tests.cs`, `docs/math-core-phase0.md`.

---

## 1. Что реализовано

- **Каталог констант** (`MathConstantDefinition`, `MathConstantCatalog`):
  π, e, φ, сверхзолотое сечение, пластическое число, δ/α/точка Фейгенбаума, ζ(3) Апери,
  e^π Гельфонда, √2/√3/√5, ln 2, ln 10, постоянная Каталана, скорость света, гравитационная
  постоянная, а.е., парсек, световой год, масса Солнца.
  Для каждой константы — стабильный `Id`, символ, русское имя, значение, абсолютный допуск,
  теги, происхождение и псевдонимы для поиска.
- **Производные коэффициенты** (`MathCoefficients`, `MathCoefficientDefinition`,
  `MathCoefficientCatalog`): отношения φ/π, π/e, α/φ, ζ(3)/π, e^π/e, золотой угол,
  радиальный шаг орбит √φ, атмосферный спад 1/e, облачные/ландшафтные отношения,
  музыкальные интервалы, пропорции UI. У каждого коэффициента — допустимый диапазон
  `[Min; Max]`, формула и назначение.
- **Детерминированные сиды** (`MathSeedMixer`): `(worldSeed, seed, constantId) → ulong`
  на целочисленном SplitMix64-совместимом смешивании (`SeedHelper`), без ГПСЧ и часов.
- **Пропорции и паттерны** (`MathRatio`, `MathPattern`): золотое деление, нормировки,
  геометрические шаги, орбитальные радиусы √φ, числа Фибоначчи, фазы золотого угла,
  детерминированные ритмы, модулярные решётки, спираль Фогеля, частоты октав/полутонов.
- **Головоломки** (`MathPuzzleDefinition`, `MathPuzzleCatalog`): 14 статических головоломок
  на значения констант, пропорции, бифуркации Фейгенбаума и резонанс; подсказки, допуск ответа,
  сложность, награды; детерминированная колода от `(worldSeed, streamSeed)`.
- **Резонансные ключи** (`ArchitectKeyDefinition`, `MathResonanceCatalog`): «ключи Архитектора»
  как данные — частота, связанная константа, код, лорная подсказка.
- **JSON состояния** (`MathCoreState`): схема 1, версия каталога, выбранные константы,
  открытые головоломки, найденные ключи; строгая валидация, `Clamped()`, `TryFromJson`.

## 2. Файлы

| Файл | Назначение |
|---|---|
| `src/Core/Math/MathEnums.cs` | `MathConstantTag`, `MathCoefficientDomain`, `MathPuzzleKind` |
| `src/Core/Math/MathConstants.cs` | точные значения констант (`double`) |
| `src/Core/Math/MathConstantDefinition.cs` | описание константы, допуск, поиск |
| `src/Core/Math/MathConstantCatalog.cs` | каталог констант и поиск по имени/тегу |
| `src/Core/Math/MathCoefficients.cs` | именованные производные коэффициенты |
| `src/Core/Math/MathCoefficientDefinition.cs` | описание коэффициента и диапазон |
| `src/Core/Math/MathCoefficientCatalog.cs` | каталог коэффициентов по областям |
| `src/Core/Math/MathRanges.cs` | клампы, обёртка фазы, безопасное деление |
| `src/Core/Math/MathSeedMixer.cs` | детерминированный микс сидов |
| `src/Core/Math/MathRatio.cs` | золотое деление, нормировки, смешивание |
| `src/Core/Math/MathPattern.cs` | геометрические шаги, орбиты, ритмы, спираль, октавы |
| `src/Core/Math/MathPuzzleDefinition.cs` | головоломка и награда |
| `src/Core/Math/MathPuzzleCatalog.cs` | каталог и детерминированная колода |
| `src/Core/Math/MathResonanceCatalog.cs` | резонансные ключи Архитектора |
| `src/Core/Math/MathCoreState.cs` | JSON состояния, схема 1, клампы |
| `tests/UnitTests/MathCoreConstantsTests.cs` | 28 тестов значений/допусков/коэффициентов |
| `tests/UnitTests/MathCorePatternTests.cs` | 24 теста миксера/паттернов/диапазонов |
| `tests/UnitTests/MathCorePuzzleTests.cs` | 15 тестов головоломок/наград/резонансов |
| `tests/UnitTests/MathCoreJsonTests.cs` | 11 тестов JSON/версий/битых данных |

## 3. Константы

Значения — литералы `double` (IEEE 754 binary64). Допуск — **абсолютный**; для физических
величин с большой размерностью он больше по абсолютной величине.

| Id | Символ | Значение | Допуск | Теги |
|---|---|---:|---:|---|
| `pi` | π | 3.141592653589793 | 1e-15 | Geometry, Transcendental, Generation, Audio, Puzzle |
| `e` | e | 2.718281828459045 | 1e-15 | Transcendental, Growth, Generation |
| `phi` | φ | 1.618033988749895 | 1e-15 | Geometry, Growth, Generation, Puzzle |
| `supergolden` | ψ | 1.465571231876768 | 1e-15 | Geometry, Growth, Generation |
| `plastic` | ρ | 1.324717957244746 | 1e-15 | Geometry, Growth, Puzzle |
| `feigenbaum-delta` | δ | 4.669201609102991 | 1e-15 | Chaos, Growth, Puzzle |
| `feigenbaum-alpha` | α | 2.502907875095893 | 1e-15 | Chaos, Growth |
| `feigenbaum-point` | r∞ | 3.569945671870945 | 1e-15 | Chaos, Puzzle |
| `apery` | ζ(3) | 1.202056903159594 | 1e-15 | NumberTheory, Transcendental |
| `gelfond` | e^π | 23.140692632779269 | 1e-13 | Transcendental, NumberTheory |
| `sqrt2` | √2 | 1.414213562373095 | 1e-15 | Geometry, NumberTheory, Generation |
| `sqrt3` | √3 | 1.732050807568877 | 1e-15 | Geometry, NumberTheory, Generation |
| `sqrt5` | √5 | 2.236067977499790 | 1e-15 | Geometry, NumberTheory, Growth, Puzzle |
| `ln2` | ln 2 | 0.693147180559945 | 1e-15 | Transcendental, NumberTheory, Audio |
| `ln10` | ln 10 | 2.302585092994046 | 1e-15 | Transcendental, NumberTheory |
| `catalan` | G | 0.915965594177219 | 1e-15 | NumberTheory, Transcendental |
| `speed-of-light` | c | 299792458 | 0 | Physics, Astronomy |
| `gravitational-constant` | G | 6.67430e-11 | 1e-20 | Physics, Astronomy |
| `astronomical-unit` | а.е. | 149597870700 | 0 | Astronomy, Generation |
| `parsec` | пк | 3.0856775814913673e16 | 1e6 | Astronomy |
| `light-year` | св. год | 9.4607304725808e15 | 1e6 | Astronomy |
| `solar-mass` | M☉ | 1.98847e30 | 1e24 | Astronomy, Physics |

## 4. Коэффициенты

| Id | Формула | Значение | Диапазон | Область |
|---|---|---:|---:|---|
| `phi-over-pi` | φ/π | 0.515036214800484 | 0..2 | Normalization |
| `pi-over-e` | π/e | 1.155727349790922 | 0..4 | Normalization |
| `feigenbaum-alpha-over-phi` | α/φ | 1.546882137519038 | 0..5 | Normalization |
| `apery-over-pi` | ζ(3)/π | 0.382626596031170 | 0..1 | Normalization |
| `gelfond-over-e` | e^π/e | 8.512985074066949 | 0..100 | Normalization |
| `golden-angle-radians` | 2π(1−1/φ) | 2.399963229728653 | 0..2π | Orbit |
| `golden-angle-turns` | 1−1/φ | 0.381966011250105 | 0..1 | Orbit |
| `sqrt2-half` | √2/2 | 0.707106781186548 | 0..1 | Normalization |
| `log10-two` | ln2/ln10 | 0.301029995663981 | 0..1 | Audio |
| `phi-squared` | φ² | 2.618033988749895 | 1..5 | Normalization |
| `plastic-squared` | ρ² | 1.754877666246693 | 1..2 | Normalization |
| `orbit-radius-step` | √φ | 1.272019649514069 | 1..2 | Orbit |
| `orbit-phase-turns` | 1−1/φ | 0.381966011250105 | 0..1 | Orbit |
| `atmosphere-scale-falloff` | 1/e | 0.367879441171442 | 0..1 | Atmosphere |
| `cloud-band-ratio` | φ/2 | 0.809016994374948 | 0..1 | Cloud |
| `cloud-octave-ratio` | 1/√2 | 0.707106781186548 | 0..1 | Cloud |
| `terrain-ridge-ratio` | 1/φ | 0.618033988749895 | 0..1 | Terrain |
| `terrain-detail-ratio` | ln2 | 0.693147180559945 | 0..1 | Terrain |
| `audio-octave-ratio` | 2 | 2.0 | 1..4 | Audio |
| `audio-semitone-ratio` | 2^(1/12) | 1.059463094359295 | 1..2 | Audio |
| `audio-fifth-ratio` | 2^(7/12) | 1.498307076876682 | 1..2 | Audio |
| `ui-spacing-ratio` | φ | 1.618033988749895 | 1..4 | Ui |
| `ui-type-scale` | 2^(1/4) | 1.189207115002721 | 1..2 | Ui |
| `ui-line-height` | 3/2 | 1.5 | 1..2 | Ui |

## 5. API и примеры

### 5.1. Генерация мира (Phase 0 — только вызовы, без интеграции)

```csharp
using DarkSpace.Core.MathCore;

ulong planetSeed = MathSeedMixer.Mix(worldSeed, planetIndex, "phi");
double[] radiiAu = MathPattern.OrbitRadiiAu(6, 0.4, MathCoefficients.OrbitRadiusStep);
double[] phases = MathPattern.WavePhases(6);
double cloudBand = MathCoefficients.CloudBandRatio;
```

Радиусы несоизмеримы (√φ), фазы берутся из золотого угла, поэтому орбиты и облачные полосы
не дают визуальных «резонансов» и повторяющихся рядов. Все значения — производные от сида
через `MathSeedMixer`, а не глобального ГПСЧ.

### 5.2. Звук

```csharp
double baseHz = 220.0;
double fifth = MathPattern.OctaveFrequency(baseHz, 7);   // ≈ 329.63 Гц
double[] scale = MathPattern.OctaveScale(8, baseHz, 2);  // целые тоны
double[] rhythm = MathPattern.RhythmSteps(32, 7, MathSeedMixer.Mix(worldSeed, 0, "audio"));
```

`OctaveFrequency` использует `Math.Pow`; результат документирован как приближённый
(последний бит может отличаться между платформами), поэтому он не применяется для ветвления
генерации. Ритмы — целочисленные и побитово стабильные.

### 5.3. Головоломки и ключи

```csharp
IReadOnlyList<MathPuzzleDefinition> deck =
    MathPuzzleCatalog.Generate(worldSeed, stationIndex, count: 3, maxDifficulty: 3);

MathPuzzleDefinition puzzle = MathPuzzleCatalog.Get("feigenbaum-delta");
bool solved = puzzle.CheckAnswer(4.6692);

ArchitectKeyDefinition key = MathResonanceCatalog.Get("key-phi");
double frequencyHz = key.FrequencyHz; // 440·(φ−1)
```

### 5.4. Сохранение

```csharp
var state = new MathCoreState
{
    SelectedConstants = new List<string> { "phi", "pi" },
    DiscoveredPuzzles = new List<string> { "phi-value" },
    ResonanceKeys = new List<string> { "key-phi" },
};

string json = MathCoreState.ToJson(state);
MathCoreState restored = MathCoreState.FromJson(json);
MathCoreState safe = restored.Clamped(); // удаляет неизвестные id и дубликаты
```

JSON — camelCase, инвариантная культура, без дат и ГПСЧ. Неизвестный id, дубликат, неверная
версия схемы/каталога или битый JSON дают `InvalidDataException`; `TryFromJson` возвращает
`false` без исключения.

## 6. Детерминизм и точность

- **Целочисленный слой** (`MathSeedMixer`, `RhythmSteps`, `Fibonacci`) побитово одинаков
  на всех платформах .NET 8: SplitMix64, FNV-1a, `ulong`-арифметика.
- **Базовые операции** `double` (+, −, ×, ÷, √) правильно округлены по IEEE 754 и стабильны;
  на них построены `MathRatio` и большинство коэффициентов.
- **`Math.Pow`** в `OctaveFrequency` может отличаться в последнем бите; это документировано и
  не используется для сидов/ветвления.
- **Тригонометрия** (`Math.Sin`/`Math.Cos`) в модуле отсутствует: фазы возвращаются числами,
  а представление само решает, как их рисовать/озвучивать.
- **Никаких** `System.Random`, `RNGCryptoServiceProvider`, `DateTime.Now`, `Guid`,
  `GetHashCode`, чтения `config.*.txt` во время игры. Тест `Sources_DoNotUseForbiddenApis`
  проверяет исходники модуля.

## 7. Чем отличается от старого `ZMath`

`ZMath` из исследовательских материалов использовался только как источник идей и значений.
В ядро **не перенесены**:

- `System.Random`/`RNGCryptoServiceProvider` и любые недетерминированные генераторы;
- `DateTime.Now` и зависимость результата от времени запуска;
- чтение `config.ZMath.txt` во время игры (все данные — в сборке);
- неявные глобальные состояния и платформенно-зависимые ветвления.

Перенесены **только математические значения** (π, e, φ, постоянные Фейгенбаума, ζ(3),
пластическое/сверхзолотое, Гельфонд, √2/√3/√5, ln2 и комбинации) и идея «константы как
игровые артефакты». Все значения перепроверены и оформлены как данные с допусками.

## 8. Что НЕ входит в Phase 0

- Интеграция в генератор миров, орбиты, атмосферы, облака, ландшафт, аудио-рецепты и UI.
- Изменение `SimulationSnapshot`, `SnapshotDigest`, golden-тестов, сейва игры и сети.
- Локализация головоломок, интерфейс выбора констант, коллекции артефактов.
- Алгоритмы решения головоломок и автоподсказки в UI (сейчас — только данные + проверка ответа).
- Миграции сохранений между версиями каталога (есть только версия и отказ при несовпадении).

## 9. Риски и ограничения

1. **Пространство имён.** Требуемое `DarkSpace.Core.Math` в C# затеняет `System.Math` во всех
   файлах внутри `DarkSpace.Core.*` (даже в обычных выражениях, не только в `const`), потому что
   поиск простого имени сначала видит вложенное пространство имён. Проверка на этом репозитории
   дала ~2 890 ошибок компиляции; менять десятки существующих файлов запрещено. Поэтому модуль
   объявлен в `DarkSpace.Core.MathCore`, а папка оставлена `src/Core/Math/**`. Если нужен именно
   `DarkSpace.Core.Math`, придётся добавить `using Math = System.Math;` во все затронутые файлы
   (или использовать псевдоним на уровне проекта) — это отдельное решение и отдельная фаза.
2. **Версия каталога.** Изменение набора констант/коэффициентов меняет производные сиды и
   колоды головоломок. `CatalogVersion` входит в `MathCoreState`; при изменении нужна миграция
   или сброс выбранных элементов.
3. **`Math.Pow`.** Частоты звука могут отличаться в последнем бите между платформами; для
   геймплейных решений используйте целочисленный миксер.
4. **Абсолютные допуски.** Для больших физических величин (парсек, масса Солнца) допуск задан
   в абсолютных единицах и выглядит большим; сравнения относительных величин нужно делать после
   нормировки.
5. **Статические головоломки.** Ответы и награды — данные; баланс/цены не проверялись
   экономикой. Локализация и доступность (без обязательного знания математики) — следующие фазы.
6. **Нет интеграции.** Модуль не влияет на текущий мир, golden и сейв; это осознанно, чтобы
   не ломать существующее поведение.

## 10. Проверка

- `dotnet build DarkSpace.sln -v q` — 0 ошибок / 0 предупреждений.
- `dotnet test tests/UnitTests/UnitTests.csproj` — все тесты зелёные (включая 78 тестов
  `MathCore*`).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — все тесты зелёные.
- Godot не запускался: модуль не зависит от движка.