# Dark Space — награды и достижения: Phase 0 (ядро)

**Дата:** 2026-12-16
**Статус:** Phase 0 реализована как автономный детерминированный модуль `src/Core/Rewards/**`
(namespace `DarkSpace.Core.Rewards`). В `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden,
UI, сеть и `SaveGame` **не интегрирована**; существующие файлы проекта не менялись.
**Обновление Phase 1 (2026-12-16):** ядро подключено к игре — событийные триггеры, хранение
`user://achievements.json`, экран «Достижения», тосты, unit-тесты; см. `docs/achievements.md`.
`SimulationSnapshot`/digest v9/golden, сеть, `SaveGame` и `player_profile.json` по-прежнему не менялись.
**Основание:** `ROADMAP.md` (волна 3, «Награды»: достижения, медали и титулы, награды за контракты/открытия/
события/сходки, косметика и памятные записи, доска почёта, без FOMO и pay-to-win), `docs/social-voice-meta-ideas.md`
(C-18, P-11, R-05), `docs/current-features-improvements-ideas.md` (J4, C10), `docs/weekly-gathering.md`, `AGENT.md`.
**Область изменений:** только новые файлы `src/Core/Rewards/*.cs`, `tests/UnitTests/Rewards*.cs` и этот документ.

---

## 1. Архитектура и файлы

Модуль не зависит от Godot и от `WorldSimulation`; единственные внешние типы ядра — `RunSnapshot`/`RunStatus`
(для `RunSummary.FromSnapshot`) и `CommodityCatalog.Count` (для маски товаров). Условия достижений заданы
**данными** (`AchievementClause`), а не делегатами, поэтому каталог можно валидировать и перечислять без запуска
симуляции.

| Файл | Основные типы |
|---|---|
| `RewardEnums.cs` | `AchievementTier`, `AchievementCategory`, `RewardKind`, `AchievementComparison`, `AchievementScope`, `AchievementMetric` |
| `AchievementClause.cs` | `AchievementClause` — одно условие (область, метрика, сравнение, порог) + `IsValid` |
| `AchievementDefinition.cs` | `AchievementDefinition` — id, название, описание, тир, глиф, категория, признак секретной записи, условия, награда, критерий, `Validate` |
| `AchievementReward.cs` | `AchievementReward` — косметическая награда (`Title`/`Frame`/`Record`) |
| `AchievementCatalog.cs` | 43 достижения каталога (контракты, торговля, исследования, выживание/бой, кооп/сходки, станция, сюжет) |
| `RewardCatalog.cs` | индексы по id, списки титулов/рамок/записей, `Validate()`, `TierName()`, флаги `GrantsGameplayPower = false`, `HasFomoMechanics = false` |
| `PlayerStats.cs` | накопительная статистика (40+ счётчиков), `ApplyRun`, `MergeMax`, `Normalize`, маска товаров |
| `RunSummary.cs` | итоги рейса: базовые поля из `RunSnapshot` + абстрактные счётчики активностей; `FromSnapshot` |
| `RewardsContext.cs` | вход оценки: `PlayerStats`, необязательный `RunSummary`, игровая секунда |
| `AchievementProgress.cs` | прогресс достижения (`Current`, `Target`, `Ratio`, `IsSatisfied`, `IsUnlocked`, `Remaining`) |
| `AchievementEvaluator.cs` | детерминированное чтение метрик, проверка условий и расчёт прогресса |
| `RewardsEvaluationResult.cs` | результат оценки: новые достижения, новые памятные записи, всего разблокировано; `MemoryRecord` |
| `RewardHonorBoard.cs` | `HonorBoardEntry`, `HonorBoard` — локальная доска почёта с прогрессом и записями |
| `RewardsSaveState.cs` | DTO сохранения (JSON camelCase, версия схемы, `Normalize`, `ToJson`, `TryFromJson`, `FromJson`, `CloneNormalized`) |
| `RewardsSystem.cs` | фасад: `Evaluate`, `ApplyRun`, прогресс, титулы/рамки, записи, доска почёта, `Merge`, сохранение/загрузка |

### Принципы

- **Только косметика:** награды — титул, рамка профиля или памятная запись. Нет кредитов, предметов, урона,
  скорости, репутации и любых игровых преимуществ; `RewardKind` содержит только `Title`, `Frame`, `Record`.
- **Без FOMO и pay-to-win:** нет ежедневных серий, таймеров сгорания, сезонных пропусков, платных валют,
  лутбоксов и полей «пропущено дней». Достижения и косметика не отнимаются; понижение статистики в контексте
  не отзывает разблокировку.
- **Детерминизм:** никаких системных часов, `System.Random` или текущей культуры; время — только игровая
  секунда `GameSecond`. Одинаковый контекст даёт одинаковый результат и одинаковый JSON.
- **Идемпотентность:** повторный `Evaluate` не дублирует разблокировки и записи, не перезаписывает секунду
  первой разблокировки; повторный `ApplyRun` для того же рейса (сид + номер смены) ничего не меняет.
- **Секретные записи:** достижения с `IsSecret = true` — обычные лорные/сюжетные вехи; UI может скрывать их
  название и описание до разблокировки (флаг передаётся в `AchievementDefinition`/`HonorBoardEntry`).

---

## 2. Каталог (43 достижения)

Покрытие: **Контракты — 9**, **Торговля — 6**, **Исследования — 8**, **Выживание — 5**, **Кооп/сходки — 5**,
**Станция — 6**, **Сюжет — 4**. Тиры: Бронза — 16, Серебро — 15, Золото — 10, Легендарка — 2.
Награды: **11 титулов**, **9 рамок**, **23 памятные записи**; id достижений и наград уникальны, глифы — символьные
(без ассетов).

### Контракты «Смены» (9)

| id | Название | Тир | Условие | Награда |
|---|---|---|---|---|
| `contract_first` | Первая подпись | Бронза | 1 контракт | Титул `title_courier` |
| `contract_five` | Пять печатей | Бронза | 5 контрактов | Рамка `frame_bronze_shift` |
| `contract_fifteen` | Полная вахта | Серебро | 15 контрактов | Рамка `frame_silver_shift` |
| `contract_forty` | Вековой стаж | Золото | 40 контрактов | Рамка `frame_gold_shift` |
| `contract_hundred` | Легенда смены | Легендарка | 100 контрактов | Титул `title_legend` |
| `contract_clean_streak` | Три чистых смены | Серебро | лучшая серия 3 чистых смены | Запись `record_clean_streak` |
| `contract_rare_first` | Редкая обёртка | Бронза | 1 редкий контракт | Запись `record_rare_first` |
| `contract_rare_ten` | Знаток обёрток | Золото | 10 редких контрактов | Титул `title_raremaster` |
| `contract_flawless_run` | Безупречная смена | Серебро | рейс: 2+ контракта, 0 провалов | Запись `record_flawless_run` |

### Торговля (6)

| id | Название | Тир | Условие | Награда |
|---|---|---|---|---|
| `trade_first_profit` | Барыш на борту | Бронза | 100 кр. прибыли всего | Запись `record_first_profit` |
| `trade_profit_1000` | Казначей смены | Серебро | 1000 кр. прибыли всего | Титул `title_quartermaster` |
| `trade_profit_10000` | Золотой трюм | Золото | 10 000 кр. прибыли всего | Запись `record_golden_hold` |
| `trade_volume_25000` | Оборот трюма | Серебро | 25 000 кр. оборота | Рамка `frame_merchant` |
| `trade_commodities_8` | Восемь ящиков | Бронза | 8 разных товаров | Запись `record_eight_commodities` |
| `trade_profit_run_500` | Удачный рейс | Серебро | рейс: 500+ кр. прибыли | Запись `record_lucky_trade_run` |

### Исследования (8)

| id | Название | Тир | Условие | Награда |
|---|---|---|---|---|
| `explore_first_curiosity` | Любопытство не порок | Бронза | 1 диковинка | Запись `record_first_curiosity` |
| `explore_curiosities_5` | Пять диковинок | Серебро | 5 диковинок | Рамка `frame_scout` |
| `explore_curiosities_15` | Картограф чудес | Золото | 15 диковинок | Титул `title_pathfinder` |
| `explore_planets_10` | Десять миров | Серебро | 10 планет | Запись `record_ten_planets` |
| `explore_longhaul_first` | Дальняя вахта | Бронза | 1 рейс 600+ с с результатом | Запись `record_first_longhaul` |
| `explore_longhaul_ten` | Ветеран дальних рейсов | Золото | 10 рейсов 600+ с с результатом | Титул `title_farhauler` |
| `explore_jumps_50` | Пятьдесят прыжков | Серебро | 50 прыжков | Запись `record_fifty_jumps` |
| `explore_landings_10` | Посадочная полоса | Серебро | 10 посадок | Запись `record_ten_landings` |

### Выживание, бедствия и бой (5)

| id | Название | Тир | Условие | Награда |
|---|---|---|---|---|
| `survival_first_disaster` | Пережил Чернильницу | Бронза | 1 бедствие/событие | Запись `record_first_disaster` |
| `survival_disasters_10` | Тихий реактор | Золото | 10 бедствий/событий | Титул `title_survivor` |
| `survival_evacuation` | Эвакуация с достоинством | Серебро | 1 эвакуация | Запись `record_evacuation` |
| `combat_first_win` | Первая победа | Бронза | 1 победа в бою | Запись `record_first_combat_win` |
| `combat_wins_10` | Гроза пиратов | Золото | 10 побед в бою | Рамка `frame_survivor` |

### Кооператив и сходки (5)

| id | Название | Тир | Условие | Награда |
|---|---|---|---|---|
| `coop_first_run` | Вместе веселее | Бронза | 1 кооп-смена (2+ игрока) | Запись `record_first_coop` |
| `coop_pings_25` | Язык без микрофона | Бронза | 25 кооп-пингов | Рамка `frame_crew` |
| `coop_assists_10` | Плечо товарища | Золото | 10 помощей экипажу | Титул `title_crewman` |
| `gathering_first` | Сходка состоялась | Бронза | 1 сыгранная сходка | Запись `record_first_gathering` |
| `gathering_seals_5` | Пять печатей | Серебро | 5 печатей признания | Запись `record_five_seals` |

### Станция, буфет и аркада (6)

| id | Название | Тир | Условие | Награда |
|---|---|---|---|---|
| `station_tips_100` | Щедрая душа | Бронза | 100 кр. чаевых | Запись `record_generous_tips` |
| `station_tips_1000` | Постоянный гость | Золото | 1000 кр. чаевых | Титул `title_friend_of_station` |
| `station_buffet_10` | Десять кружек | Бронза | 10 покупок в буфете | Рамка `frame_tavern` |
| `station_arcade_win` | Змейка на Archi-16 | Бронза | 1 победа в аркаде | Запись `record_arcade_win` |
| `station_arcade_10` | Чемпион буфета | Серебро | 10 побед в аркаде | Запись `record_arcade_champion` |
| `station_photos_5` | Кадр на память | Бронза | 5 фото | Запись `record_photos` |

### Сюжет и секретные записи (4)

| id | Название | Тир | Условие | Награда |
|---|---|---|---|---|
| `story_chapter_first` | Глава первая | Серебро | 1 сюжетная веха | Запись `record_first_chapter` |
| `story_three_chapters` | Три главы | Золото | 3 сюжетные вехи | Рамка `frame_legend` |
| `story_guide_20` | Хранитель Архива | Серебро | 20 статей путеводителя | Титул `title_archivist` |
| `story_quiet_signal` | Тишина отвечает | Легендарка | тихий сигнал (`IsSecret`) | Титул `title_keeper` |

---

## 3. Формулы и правила

### 3.1. Условия

Достижение выполнено, если выполнены **все** его `AchievementClause`:
`value >= threshold` (`AtLeast`), `value <= threshold` (`AtMost`) или `value == threshold` (`Equal`).
Область `Lifetime` читает `PlayerStats`, область `Run` — `RunSummary`. Рейсовые условия **никогда** не
выполняются для `null`-рейса или `RunStatus.Active`, даже если сравнение `AtMost 0` формально истинно.
Метрики `RunClosed`, `RunQuotaMet`, `RunClean` (`completed > 0 && failed == 0`), `RunLongHaul`
(`elapsed >= 600 && (completed > 0 || earned > 0)`) и `RunZeroRefuel` — производные флаги 0/1.

### 3.2. Прогресс многошаговых достижений

- Основная цель `Target` — порог первого `AtLeast`-условия (в каталоге оно всегда есть).
- Для одного `AtLeast`-условия `Current = clamp(value, 0, Target)`.
- Для нескольких `AtLeast`-условий `Current` — минимум масштабированных значений
  `floor(clamp(value, 0, threshold) * Target / threshold)`; при выполнении всех условий `Current = Target`.
- `Ratio = Current / Target` в `[0, 1]`; `Remaining = max(0, Target - Current)` (0 для разблокированного).
- Если достижение уже разблокировано, `Evaluate`/`GetProgress` показывают завершённый прогресс независимо от
  переданного контекста; повторная оценка никогда не отзывает и не дублирует награду.

### 3.3. Учёт рейса (`ApplyRun`) и статистика

`RunSummary` — надмножество полей `RunSnapshot` плюс абстрактные счётчики активностей; `FromSnapshot`
заполняет доступные поля снимка, остальные остаются нулевыми. Активный рейс игнорируется. Для закрытого рейса
(ключ идентичности — `(RunSeed, RunIndex)`, повторный вызов игнорируется) `PlayerStats.ApplyRun`:

- `RunsPlayed += 1`; `RunsQuotaMet += 1` при `Status == QuotaMet`; `MissionsCompleted/Failed` — суммы;
- чистая смена (`completed > 0 && failed == 0`): `CleanRuns += 1`, `CleanRunStreak += 1`,
  `CleanRunStreakBest = max(best, streak)`; иначе `CleanRunStreak = 0` (лучшая серия сохраняется);
- суммы `TotalEarnedCredits`, `TotalMissionRewardCredits`, `TotalTradeProfitCredits`,
  `TotalTradeVolumeCredits`, `TradeDeals`, `TotalReputationDelta` (знаковая) и счётчики активностей;
- лучшие за смену: `BestRunEarnedCredits`, `BestRunTradeProfitCredits`, `BestRunMissionRewardCredits`;
- `LongestRunSeconds = max`; `LongHaulRuns += 1` для закрытой смены `elapsed >= 600` с результатом
  (`completed > 0 || earned > 0`);
- `TradedCommodityMask |= run.TradedCommodityMask & mask(CommodityCatalog.Count)`; `DistinctCommoditiesTraded`
  = число установленных битов (17 товаров);
- `CoopRuns += 1` при `CoopPlayers >= 2`; `GatheringsPlayed += 1` при `GatheringPlayed`.

Числа с плавающей точкой преобразуются в `long` отбрасыванием дробной части; `NaN`/`∞`/отрицательные
значения дают 0; верхний предел любого счётчика — `PlayerStats.MaxCounter = 1_000_000_000_000` (насыщение).
`MergeMax` сливает статистику поэлементно по максимуму (идемпотентно, без двойного счёта).

### 3.4. Слияние и сохранение

`RewardsSystem.Merge(RewardsSaveState)` объединяет разблокировки (берётся минимальная игровая секунда),
учтённые рейсы и статистику по максимуму, сохраняет доступные активный титул/рамку; операция идемпотентна.
`CaptureSaveState`/`ToJson` сериализуют `schemaVersion = 1`, `stats`, `unlocked[]` (в порядке каталога),
`activeTitleId`, `activeFrameId`, `recordedRuns[]` (до 256 идентичностей) в camelCase с инвариантной культурой.
`TryFromJson` отвергает пустой/битый JSON и версии схемы вне `[1, CurrentSchemaVersion]`, возвращая пустое
состояние; успешная загрузка нормализует: отрицательные/огромные числа зажимаются, неизвестные достижения и
рейсы отбрасываются, дубликаты схлопываются, `null`-списки заменяются пустыми, недоступные активные
титул/рамка сбрасываются, отрицательный номер смены зажимается к 0. `FromJson` бросает `InvalidDataException`
на битых данных, `ArgumentNullException` — на `null`.

---

## 4. Публичный API (кратко)

```csharp
using DarkSpace.Core.Rewards;

var system = new RewardsSystem();

// Оценка по накопленной статистике
var stats = new PlayerStats { MissionsCompleted = 5, TipsLeft = 100 };
RewardsEvaluationResult result = system.Evaluate(new RewardsContext(stats, gameSecond: 120));
foreach (AchievementDefinition unlocked in result.NewlyUnlocked)
{
    // unlocked.Id, unlocked.Title, unlocked.Glyph, unlocked.Tier, unlocked.Reward
}
foreach (MemoryRecord record in result.NewRecords)
{
    // record.RecordId, record.Title, record.Text, record.UnlockedAtSecond
}

// Учёт закрытого рейса (идемпотентно по паре RunSeed + RunIndex)
var run = new RunSummary
{
    RunIndex = 0,
    RunSeed = 0x51A7UL,
    Status = RunStatus.QuotaMet,
    ElapsedSeconds = 650.0,
    EarnedCredits = 1200.0,
    MissionsCompleted = 2,
    MissionsFailed = 0,
    TradeProfitCredits = 600.0,
    TipsLeft = 100.0,
    CoopPlayers = 2,
    CoopAssists = 1,
    GatheringPlayed = true,
    RecognitionSeals = 1,
};
system.ApplyRun(run, gameSecond: 900);

// Из существующего снимка смены (без изменения RunSnapshot)
RunSummary fromSnapshot = RunSummary.FromSnapshot(runSnapshot);
system.ApplyRun(fromSnapshot, gameSecond: 900);

// Прогресс и доска почёта
RewardsContext context = RewardsContext.ForStats(stats, gameSecond: 120);
AchievementProgress progress = system.GetProgress("contract_fifteen", context);
// progress.Current, progress.Target, progress.Ratio, progress.IsCompleted, progress.Remaining
HonorBoard board = system.BuildHonorBoard(context);
IReadOnlyList<MemoryRecord> records = system.MemoryRecords;

// Косметика: только среди разблокированных
bool titleOk = system.TrySetActiveTitle("title_courier");
bool frameOk = system.TrySetActiveFrame("frame_bronze_shift");
system.TrySetActiveTitle(null);   // снять титул
system.TrySetActiveFrame("");     // снять рамку

// Сохранение / загрузка / слияние
string json = system.ToJson();
if (RewardsSystem.TryFromJson(json, out RewardsSystem restored))
{
    RewardsEvaluationResult none = restored.Evaluate(context); // повторно — без дублей
}
system.Merge(restored.CaptureSaveState()); // идемпотентно
```

---

## 4.1. Phase 1 (интеграция, 2026-12-16)

Реализовано в `docs/achievements.md`: `AchievementService` (события→статистика→открытие/тосты),
`AchievementText` (скрытые «???», прогресс, сортировка), `AchievementFileStore` (`user://achievements.json`,
атомарная запись, версия/битые данные/сброс), `RewardsSystem.EvaluateClosedRun` (рейсовые условия и история
смен без двойного счёта), экран «Достижения» из главного меню и паузы, тосты в полёте/хабе/меню,
подключённые триггеры и 13 unit-тестов. Ограничения Phase 1 и неподключённые хуки перечислены в
`docs/achievements.md` §3.2, §7, §8.

## 5. Что НЕ входит в Phase 0 (следующие фазы)

- Интеграция в `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden-реплеи (снимок не менялся).
- UI: панель достижений/доски почёта, уведомления о разблокировке, отображение рамок/титулов в профиле и
  «Полётном листе», звук/анимации — только чистые данные и флаги `IsSecret`.
- Заполнение абстрактных счётчиков `RunSummary` из реальных систем игры: торговля/объём/товары, открытия
  диковинок и планет, прыжки/посадки, бой/бедствия/эвакуация, кооп-пинги/помощь, сходки, чаевые/буфет/аркада,
  фото, статьи путеводителя, сюжетные вехи и тихие сигналы.
- Награды за контракты/открытия/события/сходки в момент события (сейчас — оценка по статистике и итогам рейса).
- Репутация и ранги фракций, клановые/сезонные награды, редактор косметики, платформенные достижения.
- Сетевые признания/синхронизация доски почёта (локальная только).
- `SaveGame` v2 и миграции: `RewardsSaveState` — отдельный JSON-модуль схемы `1` для будущего сейва.
- Готовая файловая обвязка `user://...`: стор/атомарная запись остаются на следующий этап.

---

## 6. Проверка и тесты

- `dotnet build DarkSpace.sln -v q` — 0 предупреждений / 0 ошибок.
- `dotnet test tests/UnitTests/UnitTests.csproj` — все тесты зелёные, включая:
  - `RewardsCatalogTests` — валидность каталога (43 достижения, отсутствие дублей id/наград/глифов), покрытие
    категорий и тиров, косметичность наград, выполнимость каждого условия и отказ на пустом контексте,
    валидация `AchievementClause` (плохие область/метрика/порог/сравнение);
  - `RewardsSystemTests` — точные границы порогов, многошаговый прогресс, рейсовые условия и запрет активной
    смены, `NaN`/`∞`/отрицательные значения, детерминизм и идемпотентность, `ApplyRun` (статистика, маска
    товаров, чистая серия, дальний рейс, дубликаты), `FromSnapshot`, выбор титула/рамки, памятные записи и
    доска почёта, идемпотентное слияние, исключения на неверных аргументах;
  - `RewardsPersistenceTests` — JSON round-trip в `tr-TR`, camelCase-ключи, битый/пустой/будущий JSON,
    `null`-коллекции, клампы/дубликаты/неизвестные id/недоступная косметика/рейсы, лимит 256 рейсов,
    идемпотентность после перезагрузки, отсутствие системных часов/`System.Random`/`Console.WriteLine` в
    `src/Core/Rewards/**`, отсутствие FOMO/ежедневных/платёжных полей в публичных DTO.
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — зелёные (модуль не затрагивает сеть/снимок).

## 7. Риски и ограничения

- Каталог и абстрактные счётчики — контракт для будущей интеграции: при заполнении `RunSummary` реальными
  системами нужно согласовать семантику (например, считать ли повторное открытие диковинки, объём торговли
  как покупки+продажи, кооп — `CoopPlayers >= 2`).
- Секретные записи не скрывают название в ядре: UI обязан проверять `IsSecret`/`IsUnlocked` и не показывать
  текст заблокированной секретной записи.
- `Merge` для конфликтующих активных титула/рамки сохраняет текущий выбор вызывающей стороны (детерминированно,
  но не коммутативно по выбору косметики); статистика и разблокировки объединяются идемпотентно.
- Лимит `MaxRecordedRuns = 256`: после вытеснения очень старого рейса его повторное применение гипотетически
  может быть учтено снова; в обычной игре рейсы не переигрываются с тем же `(RunSeed, RunIndex)`.
- Числа с плавающей точкой в счётчиках переводятся в целые с отбрасыванием дробной части — это осознанный
  компромисс ради целочисленного детерминированного JSON.
