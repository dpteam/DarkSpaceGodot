# Dark Space — Праздники Phase 0: детерминированный праздничный календарь

**Дата:** 2026-12-15
**Статус:** Phase 0 реализована изолированно в `src/Core/Holidays/**`; в `WorldSimulation`, `SimulationSnapshot`, golden, UI, серверы и сохранения **не интегрирована**. Модуль выключен по умолчанию (`HolidayConfig.Enabled == false`, пустое расписание); без праздника поведение и сиды полностью совпадают с базовым контентом.
**Основание:** `ROADMAP.md` (P5.6), `docs/ref-holidays-dpt-social.md`, `docs/alife-phase0-implementation.md` (структура изолированного модуля), `docs/simulation-replay.md`, `docs/multiplayer-design.md`, `AGENT.md`.
**Область изменений:** только новые файлы `src/Core/Holidays/*.cs`, `tests/UnitTests/Holiday*Tests.cs` и этот документ. Существующие файлы ядра, снимка, golden, серверов, UI, README и `MEMORY.md` не изменялись.

---

## 1. Что реализовано

Phase 0 закладывает чистый детерминированный фундамент праздников без влияния на игру:

- инъекция даты `IHolidayDateProvider` / `FixedHolidayDateProvider` — в ядре нет чтения системных часов;
- определение праздника `HolidayDefinition` (стабильный id, RU-название, включительный диапазон месяц/день с переходом через год, сезон, тема/палитра/скин, подсказки голоса, вес контента, приоритет);
- встроенный календарь `HolidayCalendar` (New Year, Autumn, Horror), валидация определений и нормализация id (`неизвестный/выключенный → none`);
- резолвер `HolidayResolver` с поддержкой перехода через границу года, приоритетов при пересечении диапазонов, списка отключённых id и пропуска битых записей;
- контекст `HolidayContext` и конфигурация `HolidayConfig` (по умолчанию выключена);
- детерминированное наследование сидов `HolidaySeeds.DeriveSeed(worldSeed, baseKind, index, holidayId)`: для `none`/неизвестного id — точная legacy-формула, для активного праздника — отдельный производный поток;
- заглушка модификаторов `HolidayModifiers` (смещение предпочтения снежно-ледяных планет, вес подарочных коробок, веса тегов миссий, косметические id темы/палитры/скина, строки приветствия, параметры процедурного голоса) — чистые функции от `(worldSeed, holidayId)`, для `none` нейтральны;
- русскоязычные тематические фразы `HolidayPhrases` с ограничением длины и культуронезависимостью;
- DTO сохранения `HolidaySaveTag`, где неизвестный id читается как `none`;
- 74 unit-теста в `HolidayCalendarTests`, `HolidayResolverTests`, `HolidaySeedTests`.

На праздники будут свои фишки: модуль даёт для них детерминированную основу (сезонные сиды, тематические подсказки, фразы), не меняя базовую «Смену» и golden.

### Файлы

| Файл | Основные типы |
|---|---|
| `HolidayIds.cs` | `HolidayIds` (`None`/`NewYear`/`Autumn`/`Horror`), `HolidaySeason` |
| `IHolidayDateProvider.cs` | `IHolidayDateProvider`, `FixedHolidayDateProvider` |
| `HolidayDefinition.cs` | `HolidayDefinition` (диапазон, подсказки, `Contains`) |
| `HolidayCalendar.cs` | `HolidayCalendar` (`Builtin`, `Find`, `NormalizeOrNone`, `IsValidMonthDay`, `IsValidDefinition`, `CreateBuiltinSchedule`) |
| `HolidayConfig.cs` | `HolidayConfig` (`Disabled`, `BuiltinEnabled`, `Schedule`, `DisabledIds`) |
| `HolidayResolver.cs` | `HolidayResolver` (`Resolve*`, `ResolveDefinition*`) |
| `HolidayContext.cs` | `HolidayContext` (разрешённый `HolidayId`, `DeriveSeed`, `GetModifiers`) |
| `HolidaySeeds.cs` | `HolidaySeeds` (`LegacySeed`, `DeriveSeed`, `CreateRandom`) |
| `HolidayModifiers.cs` | `HolidayModifiers`, `HolidayTagWeight` |
| `HolidayPhrases.cs` | `HolidayPhrases` (`NewYear`, `Autumn`, `Horror`, `Get`, `Pick`, `MaxLineLength`) |
| `HolidaySaveTag.cs` | `HolidaySaveTag` (DTO сохранения с нормализацией) |

---

## 2. Публичный API (кратко)

```csharp
using DarkSpace.Core.Holidays;

// По умолчанию выключено: Schedule пуст, Enabled == false.
var disabled = new HolidayConfig();                 // Resolve(...) => "none"
var enabled = HolidayConfig.BuiltinEnabled;         // встроенное расписание New Year / Autumn / Horror

// Дата приходит снаружи: параметром или через провайдер (в тестах — фиксированная).
IHolidayDateProvider clock = new FixedHolidayDateProvider(new DateOnly(2026, 12, 31));
string id = HolidayResolver.Resolve(clock, enabled);                 // "newyear"
string id2 = HolidayResolver.Resolve(new DateTime(2026, 12, 31), enabled);
string id3 = HolidayResolver.ResolveMonthDay(1, 10, enabled);        // "newyear" (граница включительна)
HolidayDefinition? def = HolidayResolver.ResolveDefinition(clock, enabled);

// Конфигурация хоста: выключение отдельных праздников.
var custom = new HolidayConfig
{
    Enabled = true,
    Schedule = HolidayCalendar.CreateBuiltinSchedule(),
    DisabledIds = new[] { HolidayIds.NewYear },
};
string none = HolidayResolver.Resolve(new DateOnly(2026, 12, 31), custom); // "none"

// Контекст праздника и производные.
HolidayContext ctx = HolidayContext.Resolve(clock, enabled);
ulong seed = ctx.DeriveSeed(worldSeed: 0x51A7UL, baseKind: "mission", index: 0);
HolidayModifiers mods = ctx.GetModifiers(0x51A7UL);
string phrase = HolidayPhrases.Pick(ctx.HolidayId, 0x51A7UL, 0);

// Сохранение: неизвестный id безопасно читается как "none".
var tag = new HolidaySaveTag("mystery-festival");    // HolidayId == "none"
```

- `Resolve`/`ResolveDefinition` возвращают `none`/`null` при `config == null`, `Enabled == false`, пустом расписании, некорректной дате, выключенном или неизвестном id.
- Все перегрузки используют только календарные поля месяца/дня; часовой пояс и `DateTimeKind` не пересчитываются.
- `HolidayContext.FromId`/`FromDefinition` нормализуют id; неизвестный id → `HolidayContext.None`.

---

## 3. Календарь и встроенные определения

Диапазоны взяты из `docs/ref-holidays-dpt-social.md`; обе границы включительны.

| id | Название (RU) | Диапазон | Сезон | Тема / палитра / скин | Голос (волна, transpose, decay, wobble) | Вес | Приоритет |
|---|---|---|---|---|---|---:|---:|
| `newyear` | Новый год | `12-20` – `01-10` (через год) | `Winter` | `newyear` / `gold-midnight-blue` / `newyear` | `sine`, `+5`, `1500`, `0` | 120 | 30 |
| `autumn` | Осень | `09-20` – `10-20` | `Autumn` | `autumn` / `burnt-ochre-parchment` / `autumn` | `triangle`, `-4`, `1250`, `0` | 100 | 10 |
| `horror` | Хоррор | `10-25` – `11-02` | `Horror` | `horror` / `blood-black-lowchroma` / `horror` | `sawtooth`, `-12`, `1600`, `180` | 100 | 20 |

Правила календаря:

- `HolidayCalendar.Builtin` — стабильный порядок `newyear`, `autumn`, `horror`; `CreateBuiltinSchedule()` возвращает независимый список для конфига хоста.
- `NormalizeOrNone` приводит id к lowercase-токену с обрезкой пробелов; `null`, пустая строка, `none` и неизвестные значения → `none`.
- `IsValidMonthDay` допускает 29 февраля (диапазон задаётся без года); 30 февраля, 31 июня, месяц вне 1..12 и день ≤ 0 отклоняются.
- `IsValidDefinition` требует канонический известный id, непустое имя, корректные даты, определённый сезон, непустые ссылки подсказок, положительный вес, неотрицательный приоритет, `VoiceDecayPermille > 0`, `VoiceWobblePermille` в `0..1000`.

---

## 4. Формулы и правила

### 4.1. Проверка диапазона и резолвер

Дата и границы сравниваются целыми ключами `month * 100 + day` (без `double` и культур-зависимого парсинга):

```
from = FromMonth·100 + FromDay
to   = ToMonth·100 + ToDay
date = month·100 + day

если from <= to:  date >= from && date <= to
иначе (переход через год): date >= from || date <= to
```

Например, для Нового года `from = 1220`, `to = 110`: 20 декабря и 10 января попадают в диапазон, 19 декабря и 11 января — нет.

Порядок работы `HolidayResolver.ResolveDefinitionMonthDay(month, day, config)`:

1. `config == null || !config.Enabled` → `none`/`null`.
2. Некорректная пара месяц/день → `none`/`null`.
3. `Schedule == null || Count == 0` → `none`/`null`.
4. Список `DisabledIds` нормализуется (регистр/пробелы не важны; `none` и неизвестные игнорируются) в `HashSet<string>`.
5. Элементы расписания перебираются по порядку; битые или неизвестные определения пропускаются; отключённые пропускаются.
6. Побеждает определение с наибольшим `Priority`; при равном приоритете — более ранний элемент `Schedule` (замена только при строго большем приоритете). Результат детерминирован и не зависит от культуры.

### 4.2. Наследование сидов

Legacy-формула базового контента (совпадает с существующими генераторами):

```
LegacySeed(worldSeed, baseKind, index) =
    SeedHelper.Combine(worldSeed, baseKind, (ulong)(uint)index)
```

Праздничный сид:

```
DeriveSeed(worldSeed, baseKind, index, holidayId):
    id = HolidayCalendar.NormalizeOrNone(holidayId)
    если id == "none":
        return LegacySeed(worldSeed, baseKind, index)          // точное совпадение с legacy
    иначе:
        return SeedHelper.Combine(
            worldSeed,
            SeedHelper.FromString(baseKind),
            (ulong)(uint)index,
            SeedHelper.FromString("holiday"),
            SeedHelper.FromString(id))
```

- Сид зависит только от кортежа `(worldSeed, baseKind, index, holidayId)`; `HolidaySeeds.CreateRandom(...)` создаёт `DeterministicRandom` от этого сида.
- Для `none`, `null`, пустой строки и неизвестного id возвращается точная legacy-формула, поэтому базовые потоки и golden не меняются.
- Тег `"holiday"` и канонический id отделяют сезонный поток от базового; изменение формулы требует версионирования/ручного обновления тест-вектора.

### 4.3. Модификаторы `HolidayModifiers`

`HolidayModifiers.For(worldSeed, holidayId)`:

- для `none`/неизвестного/`null` возвращает singleton `HolidayModifiers.Neutral`;
- для активного праздника создаёт `DeterministicRandom` с сидом `DeriveSeed(worldSeed, "holiday-modifiers", 0, id)` и выводит зависящие от сида значения в фиксированном порядке вызовов `NextInt`.

Нейтральные значения (базовое поведение без праздника):

| Поле | Нейтральное значение |
|---|---|
| `HolidayId` | `"none"` |
| `Season` | `HolidaySeason.None` |
| `ThemeId` / `PaletteId` / `SkinId` | `"base"` |
| `SnowIcePlanetBiasPermille` / `GiftBoxBiasPermille` | `0` |
| `MissionContentWeight` | `100` |
| `MissionTagWeights` / `GreetingLines` | пустые списки |
| `VoiceTranspose` | `0` |
| `VoiceDecayPermille` | `1000` |
| `VoiceWobblePermille` | `0` |

Активные праздники (диапазоны значений детерминированно зависят от `worldSeed`):

- **New Year:** `SnowIcePlanetBiasPermille` = 120..160, `GiftBoxBiasPermille` = 100..130; теги `snow-ice` (150..180), `holiday-cargo` (130..150), `gift-box` (120..140).
- **Autumn:** `GiftBoxBiasPermille` = 40..60; теги `harvest` (140..170), `supply-run` (120..140).
- **Horror:** `GiftBoxBiasPermille` = 60..80; теги `derelict-signal` (150..180), `ghost-ship` (130..150).
- Косметические `ThemeId`/`PaletteId`/`SkinId`, вес контента и параметры голоса берутся из `HolidayDefinition`.
- `GreetingLines` — две различные фразы из `HolidayPhrases.Get(id)`, выбранные детерминированно (`DeterministicRandom.NextInt`).

### 4.4. Фразы

`HolidayPhrases` содержит по 5 русских фраз для каждого встроенного праздника. Все строки — константы, не используют форматирование чисел и не зависят от текущей культуры. `MaxLineLength = 120`; длина каждой строки ограничена тестом. Детерминированный выбор `Pick(holidayId, seed, index)` использует `SeedHelper.Combine(seed, FromString("holiday-phrase"), (ulong)(uint)index, FromString(id)) % count`; для `none`/неизвестного id возвращает пустую строку.

### 4.5. DTO сохранения

`HolidaySaveTag` хранит только канонический `HolidayId`. Конструктор и `init`-свойство нормализуют вход; неизвестный, пустой или `null` id читается как `"none"`. `HolidaySaveTag.None` и `IsNone` позволяют отличить базовый контент без строковых сравнений в вызывающем коде.

---

## 5. Тесты и результаты

Новые тесты (headless, без сети/движка и без системных часов):

- `tests/UnitTests/HolidayCalendarTests.cs` — встроенные определения и их поля, независимая копия расписания, нормализация id, `Find`/`IsKnownId`, `IsValidMonthDay` (включая 29 февраля и 30 февраля), `IsValidDefinition` (неизвестный id, неверный регистр, битые даты, нулевой вес, выход `wobble` за границы), `HolidaySaveTag` (валидация и фолбэк на `none`), фразы (непустота, уникальность, лимит длины, пустые для `none`, детерминизм `Pick`, культуронезависимость ru-RU/en-US/fa-IR).
- `tests/UnitTests/HolidayResolverTests.cs` — включительные границы всех трёх диапазонов и переход через год (20.12 → `newyear`, 31.12 → `newyear`, 10.01 → `newyear`, 11.01 → `none`), выключенный/null/пустой конфиг, некорректные даты, `DisabledIds` (регистр/пробелы), несколько пересекающихся диапазонов (приоритет и порядок расписания при равенстве), пропуск битых и неизвестных определений, `ResolveDefinition`/`HolidayContext`, независимость от `DateTimeKind`/времени суток, инъекция `FixedHolidayDateProvider`, культуронезависимость ru-RU/en-US/fa-IR, проверка исходников `src/Core/Holidays/*.cs` на отсутствие чтения системных часов и недетерминированных API.
- `tests/UnitTests/HolidaySeedTests.cs` — точное совпадение `DeriveSeed` с legacy-сидом для `none`/`null`/пустого/неизвестного id, явная формула активного сида, детерминизм и разделение по seed/kind/index/holiday, эквивалентность `CreateRandom`, делегирование из `HolidayContext`, нейтральность `HolidayModifiers` для `none`/неизвестного id, детерминизм и соответствие определениям для активных праздников, снежно-ледяное смещение Нового года, различие по сиду, культуронезависимость модификаторов.

**Результаты проверки (2026-12-15):**

- `dotnet build src/Core/DarkSpace.Core.csproj -v q` — **0 предупреждений, 0 ошибок**.
- `dotnet build tests/UnitTests/UnitTests.csproj -v q` — **0 предупреждений, 0 ошибок**.
- `dotnet test tests/UnitTests --filter "FullyQualifiedName~Holiday"` — **74/74 пройдено**.
- `dotnet test tests/UnitTests` — **1066/1066 пройдено** (включая параллельные изменения других агентов).
- `dotnet test tests/IntegrationTests` — **22/22 пройдено**.
- `SimulationSnapshot`, `SnapshotDigest`, golden-hash и существующие файлы проекта не изменялись; новые файлы не влияют на digest.

---

## 6. План подключения (Phase 1)

Phase 0 намеренно не трогает игру. Дальнейшая интеграция по `ROADMAP.md` P5.6 и `docs/ref-holidays-dpt-social.md`:

1. **Один резолв на старте рейса/смены:** хост (соло или `GameServer`/`RoomHost`) читает свои локальные часы один раз до `new WorldSimulation` (например, через `Func<DateTime>` → `HolidayContext.Resolve(utcDate, config)`), результат `HolidayId` кладётся в состояние сессии. Внутри тика симуляции часы и праздничный резолвер не вызываются.
2. **Снимок и сейв:** `HolidayId` (или `HolidayContentId`) добавляется в `SimulationSnapshot` отдельным осознанным изменением схемы (`darkspace-snapshot-v9` + новый golden + обновление `docs/simulation-replay.md`), а в сохранение — через `HolidaySaveTag`/миграцию; неизвестный id при загрузке → `none` без падения. До этого момента снимок не меняется.
3. **Мультиплеер:** хост — единственный источник `HolidayId`; клиенты получают id в снимке/событии и не спорят с хостом. Смена даты посреди рейса не меняет активный контент до следующего рейса; настройки праздников (вкл/выкл, расписание, `DisabledIds`) задаются только хостом.
4. **Сезонные контракты и генерация:** `MissionGenerator` и генераторы планет/контента используют `HolidaySeeds.DeriveSeed(worldSeed, baseKind, index, holidayId)` для отдельного производного потока (подбор снежно-ледяных планет для Нового года, тематические теги/награды). Базовый RNG-поток не трогается; при `none` формула совпадает с текущей.
5. **Косметика и звук:** `HolidayModifiers.ThemeId`/`PaletteId`/`SkinId`/`Voice*` используются как независимые оси оформления HUD/меню/хаба и параметров процедурного синтезатора (без аудиофайлов и хардкодных ассетов). `HolidayPhrases` и `GreetingLines` — для приветствий станции, `SimulationNotice` и подписей. Визуальные эффекты (снег/листва и т. п.) — процедурные, с уважением к отключению анимаций.
6. **Подарочные коробки:** отдельная система инвентаря/обмена (см. `docs/inventory-survival-plan.md`) может использовать `HolidayModifiers.GiftBoxBiasPermille` для сезонного веса подарков; логика коробок в Phase 0 не реализуется.

---

## 7. Ограничения и оговорки Phase 0

- Нет интеграции с `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden, UI, `GameServer`/`RoomHost`, `SaveGame`: модуль полностью автономен и выключен по умолчанию.
- В ядре нет реализации провайдера реальных часов: `IHolidayDateProvider` намеренно предоставляет только `FixedHolidayDateProvider`; системное время подключается на границе хоста в Phase 1.
- `HolidayModifiers` — детерминированная заглушка-профиль; она не меняет генерацию миссий/планет и не влияет на физику или баланс.
- Встроенный календарь содержит только три праздника (`newyear`, `autumn`, `horror`); расширение требует явного добавления определения и id в календарь с обновлением тестов.
- `DisabledIds` и `NormalizeOrNone` не различают регистр, но канонический id в расписании должен быть строго lowercase-токеном (иначе определение считается битым и пропускается).
- Формулы сидов и модификаторов зафиксированы порядком вызовов `DeterministicRandom`; при их изменении нужно обновить тесты и предусмотреть версионирование сезонного контента.
