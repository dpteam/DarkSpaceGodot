# Dark Space — A-Life Phase 0: детерминированный каркас, экономика и новости

**Дата:** 2026-12-15
**Статус:** Phase 0 реализована изолированно в `src/Core/ALife/**`; в `WorldSimulation`, `SimulationSnapshot`, golden, UI и сеть **не интегрирована**. Флаг `ALifeConfig.Enabled` по умолчанию `false` (no-op).
**Основание:** `ROADMAP.md` (A-Life Phase 0), `docs/alife-simulation-architecture.md` (основная спецификация), `docs/alife-content-economy-ideas.md`, `AGENT.md`.
**Область изменений:** только новые файлы `src/Core/ALife/*.cs`, `tests/UnitTests/ALife*Tests.cs`, `docs/alife-phase0-implementation.md`. Существующие файлы ядра, тестов, UI и серверов не изменялись.

---

## 1. Что реализовано

Phase 0 доказывает детерминизм, целочисленные инварианты и бюджеты без влияния на игру:

- часы `ALifeClock` (целые игровые секунды; режимы `GameSeconds` и `RealTime` с инъекцией UTC-источника);
- клетки систем `SystemKey`/`SystemCellState` с ленивой материализацией из существующих генераторов и `LastEvaluatedSecond`;
- экономика станции `StationState` по 17 товарам QQ23: mean-reverting спрос, запас-к-цели, производственно-потребительские профили по типу экономики, множитель цены в пределах ±20 %, хук `RecordTrade`;
- фракции `FactionState` (4 фракции, симметричные отношения, медленный двухфазный шаг раз в `EconDay`);
- социальные скаляры клетки (безопасность, пиратство, настроение, процветание, население) и флаги-заглушки `Festival`/`Strike`/`Shortage`;
- детерминированные новости `WorldNewsItem` из состояния с причиной и `GetStationHeadline`;
- мета-снимок `WorldMetaSnapshot` / `WorldDelta` (placeholder) и отдельный `WorldMetaDigest` (SHA-256, формат `darkspace-alife-phase0-v1`);
- сохранение Phase 0 через DTO `ALifeSaveState` и `WriteState()`/`ReadState()` (round-trip, без подключения к `SaveGame` v1);
- 35 unit-тестов `ALife*Tests` (детерминизм, порядок пробуждения, границы, культура, часы, лимиты, сохранение, golden-digest).

### Файлы

| Файл | Основные типы |
|---|---|
| `ALifeConfig.cs` | `ALifeConfig` (Enabled=false по умолчанию, версии, периоды, лимиты, бюджеты, границы) |
| `ALifeClock.cs` | `ALifeClock`, `ALifeClockMode` |
| `WorldKey.cs` | `SystemKey`, `StationKey` |
| `ALifeSeeds.cs` | `ALifeSeeds`, `ALifeDomain`, числовые `Purpose*` |
| `ALifeMetrics.cs` | `ALifeMetrics`, `ALifeAdvanceResult` |
| `StationEconomyProfiles.cs` | производственно-потребительские профили по `EconomyType` |
| `EconomyModel.cs` | целочисленные формулы запаса/спроса/цены/сделок |
| `FactionState.cs` | `FactionState`, `FactionGoal` |
| `SystemCellState.cs` | `SystemCellState`, `StationState`, `StationFlags` |
| `WorldNews.cs` | `WorldNewsItem`, `NewsCategory` |
| `StationSnapshot.cs` | `StationSnapshot` (наблюдаемый снимок станции) |
| `SystemStaticInfo.cs`, `ALifeSystemStatics.cs` | ленивое статическое описание клетки из `GalaxyGenerator`/`StarSystemGenerator`/`StationGenerator` (только чтение) |
| `WorldMetaSnapshot.cs` | `WorldMetaSnapshot`, `FactionMeta`, `SystemCellMeta`, `WorldDelta` |
| `WorldMetaDigest.cs` | `WorldMetaDigest` |
| `ALifeSaveState.cs` | `ALifeSaveState` + вложенные DTO, JSON invariant |
| `ALifeTradeSide.cs` | `ALifeTradeSide` (`Buy`/`Sell`) |
| `LivingUniverse.cs` | фасад `LivingUniverse`: часы, Wake/Sleep, Advance, RecordTrade, снимки, новости, meta |
| `LivingUniverse.Simulation.cs` | материализация, шаги экономики/социума/фракций, флаги, новости, лимиты клеток |
| `LivingUniverse.Persistence.cs` | `CaptureSave`, `WriteState`, `Restore`, `ReadState`, валидация |

---

## 2. Публичный API (кратко)

```csharp
namespace DarkSpace.Core.ALife;

// По умолчанию выключен (no-op).
var config = new ALifeConfig();                 // Enabled == false
var enabled = new ALifeConfig { Enabled = true };

var world = new LivingUniverse(config, worldSeed);
ALifeAdvanceResult r1 = world.AdvanceTo(900);      // целые игровые секунды
ALifeAdvanceResult r2 = world.Advance(15.9);       // floor(15.9 + eps) = 15
bool woke = world.WakeSystem(systemKey, now: 0);   // материализация/догон + активность
bool slept = world.SleepSystem(systemKey);

// RealTime-режим: UTC приходит только снаружи (Func<DateTime> или параметр DateTime).
var rt = new LivingUniverse(enabled, worldSeed, utcNowProvider: () => fixedUtc,
                            clockMode: ALifeClockMode.RealTime);
rt.Advance();                                      // первый вызов ставит якорь, затем целые секунды

bool traded = world.RecordTrade(new StationKey(systemKey), commodityId: 4,
                                quantity: 10, ALifeTradeSide.Buy);
StationSnapshot? station = world.GetStationSnapshot(systemKey);
IReadOnlyList<WorldNewsItem> news = world.GetNews(32);
string headline = world.GetStationHeadline(systemKey);
WorldMetaSnapshot meta = world.CaptureMeta(currentSystem: systemKey);
WorldDelta delta = world.CaptureDelta(meta);
string digest = WorldMetaDigest.Compute(meta);     // или world.ComputeMetaDigest()

string json = world.WriteState();
LivingUniverse restored = LivingUniverse.ReadState(json, enabled);
```

- `Enabled == false`: `AdvanceTo/Advance/WakeSystem/SleepSystem/RecordTrade` возвращают no-op/false, клетки не создаются, новости пусты, часы не двигаются, digest стабилен.
- Все публичные члены задокументированы XML-комментариями; `double` встречается только на границе часов (`FromSimTime`, `AdvanceSeconds`), в состоянии и решениях — только `int`/`long`/`bool`/строки.

---

## 3. Модель состояния

### 3.1. Ключи и клетка

- `SystemKey(GalaxyIndex, SystemIndex)` упаковывается в `ulong`: `(galaxy << 32) | system`; `SortedDictionary<ulong, SystemCellState>` даёт стабильный порядок обхода.
- `StationKey(System, StationIndex = 0)` — задел на несколько станций; в Phase 0 поддержан индекс 0.
- `SystemCellState`: ключ, имя, `HasStation`, `Economy`, `ControllingFaction`, `StationState?`, `SecurityPermille`, `PirateHeatPermille`, `HappinessPermille`, `ProsperityPermille`, `Population`, `Flags`, базовые значения из сида, `LastEvaluatedSecond`, `LastVisitedSecond`, `Anchored`, `Active`, `SocialStepCounter`, `LocalDay`, `NewsCount`.
- `StationState` (массивы длины 17): `BaseTarget`, `BaseFluctuation`, `Stock`, `DemandPermille`, `TradeBiasPermille`, `EventBiasPermille`, `EconomyLevel`.

### 3.2. Материализация из сида

`ALifeSystemStatics.Describe(worldSeed, key)` вызывает `GalaxyGenerator.GenerateGalaxy` и
`StarSystemGenerator.GenerateSystem` (только чтение) и возвращает `SystemStaticInfo` (имя, наличие станции, экономика, фракция, `SystemSeed`).

Базовый рынок станции воспроизводит конструктор `StationMarket`:

```
random = DeterministicRandom(SeedHelper.Combine(systemSeed, "market"))
для id = 0..16:
    stockJitter = random.NextInt(0, 6)
    fluctuation = random.NextInt(-2, 3)
    BaseTarget[id] = max(0, BaseQuantity + stockJitter − EconomicFactor·EconomyLevel/4)
    Stock[id] = BaseTarget[id]
    BaseFluctuation[id] = fluctuation
    Demand[id] = TradeBias[id] = EventBias[id] = 0 (Demand=1000)
```

Поэтому в момент первого пробуждения `Stock` и `BuyPrice` совпадают с legacy `StationMarket`
(проверено тестом `InitialStation_MatchesLegacyStationMarket`), а `SellPrice` следует формуле
A-Life `max(1, BuyPrice·820/1000)` (может отличаться на 1 кредит от `Math.Round` legacy).

Социальные скаляры и население материализуются детерминированно из `ALifeSeeds.For(root, Social, key, ...)`
с поправками на фракцию и тип экономики; пиратская экономика повышает `PirateHeat`, военная — безопасность и т. д.

### 3.3. Фракции

`FactionState` (4 шт., по `FactionType`): `Treasury`, `MilitaryStrength` 0..1000, `StabilityPermille`,
`AggressionPermille`, `WarWearinessPermille`, `Goal`, симметричные `Relations[4×4]` (−1000..+1000, диагональ 0),
`LastStepSecond`. Раз в `FactionStepSeconds` (300 с = 1 `EconDay`) выполняется двухфазный шаг:
сначала считаются предложения по парам отношений из предыдущего снимка, затем применяются значения фракций
и отношений в порядке `FactionType` 0..3. Базовые ориентиры и дрейфы берутся из stateless-хешей
`ALifeSeeds.For(root, Faction, faction, epoch, purpose, index)`; отношения всегда записываются симметрично в оба конца.

### 3.4. Новости

`WorldNewsItem(NewsId, CreatedSecond, Category, Code, SourceSystem, Text, Importance, ExpireSecond)`.

- `NewsId` — детерминированный хеш `ALifeSeeds.For(root, News, key, second, PurposeNewsId, cell.NewsCount)`; счётчик `NewsCount` хранится в клетке, поэтому id не зависит от порядка пробуждения клеток.
- Коды шаблонов Phase 0: `festival-start`, `festival-end`, `strike-start`, `strike-end`, `shortage-start`, `shortage-end`.
- Тексты — фиксированные русские шаблоны, числа форматируются через `string.Create(CultureInfo.InvariantCulture, ...)`; текущая культура не влияет.
- Кольцо ограничено `MaxNews` (64); при переполнении вытесняется самая старая запись по ключу `(CreatedSecond, SourceSystem.Pack(), NewsId)`.
- `GetNews` возвращает новые первыми; `CaptureMeta().News` — по возрастанию того же ключа; `GetStationHeadline` возвращает последнюю новость клетки или сводку состояния («рынок стабилен, безопасность …‰, настроение …‰»).

---

## 4. Формулы Phase 0 (целочисленные)

Все операции — `int`/`long`, округление — `EconomyModel.DivRoundAwayFromZero` (симметрично от нуля).
`StepToward(current, target, stepSeconds, durationSeconds)` двигает значение к цели с округлением и
минимальным шагом ±1 при ненулевой разнице (гарантия сходимости без «залипания» из-за целочисленного квантования).

### 4.1. Спрос и профили

```
Equilibrium(c) = 1000 + ProfileBias(economy, c) + FlagBias(flags, c)      // permille
ProfileBias: произведённый товар −80, потребляемый +80, иначе 0
FlagBias(Festival): еда +300, напитки +400, роскошь +350, редкие виды +250, ксено-артефакты +150
Noise(c) = Signed(ALifeSeeds.For(root, Market, key, stepEpoch, PurposeDemandNoise, c), ±20)
Demand'(c) = clamp(StepToward(Demand(c), Equilibrium(c), dt=15, τ=300) + Noise(c), 250, 3000)
TradeBias'(c) = clamp(round(TradeBias(c) / 10), −250, +250)
```

`EconDay = 300 с`, `EconomyStep = 15 с`, `τ = 300 с`, шум ±20 permille. При нулевом шуме спрос
сходится к равновесию точно (тест `DemandAndStock_MeanRevertToTarget_WithoutNoise`).

### 4.2. Запас и цель

```
BaseTarget(c) = legacy QQ23 запас (см. 3.2)
Target(c) = max(0, round(BaseTarget(c) · Demand(c) / 1000))
RestockSeconds(c) = 300 + 60·(c % 7)                                       // 300..660 с
Stock'(c) = clamp(StepToward(Stock(c), Target(c), 15, RestockSeconds(c)), 0, 9999)
```

При флаге `Strike` пополнение заморожено (`StepStock(..., restockFrozen: true)` возвращает текущий запас).
При флаге `Festival` растёт равновесный спрос (через `FlagBias`), цель и цена поднимаются с задержкой запаса.

### 4.3. Цена

```
Deviation(c) = clamp(round((Target − Stock)·1000 / max(Target, 1)), −1000, +1000)
PriceModifier(c) = clamp(1000 + round(Deviation / 4) + EventBias(c) + TradeBias(c), 800, 1200)   // ±20 %
BasePriceNow(c) = max(1, BasePrice + EconomicFactor·EconomyLevel + BaseFluctuation(c))
BuyPrice(c)  = max(1, round(BasePriceNow(c) · PriceModifier(c) / 1000))
SellPrice(c) = max(1, (BuyPrice(c) · 820) / 1000)
```

Границы множителя цены настраиваемы (`ALifeConfig.MinPriceModifierPermille`/`MaxPriceModifierPermille`,
по умолчанию 800/1200 = ±20 %, что укладывается в ориентир ±15–25 % и не ломает базовую QQ23).
Инварианты: `0 ≤ Stock ≤ 9999`, `1 ≤ SellPrice ≤ BuyPrice`, `1 ≤ PriceModifier ≤ ...` в границах,
`Deviation` в [−1000; 1000]; `EventBias` зарезервирован под Phase 2 (в Phase 0 равен 0).

### 4.4. Влияние сделки игрока (`RecordTrade`)

```
Buy  (игрок покупает у станции): Stock −= min(qty, Stock), TradeBias += round(applied·1000 / max(BaseTarget, 1))
Sell (игрок продаёт станции):    Stock += min(qty, 9999 − Stock), TradeBias −= round(applied·1000 / max(BaseTarget, 1))
TradeBias клампится в [−250; +250] и затухает делением на 10 каждый шаг экономики.
```

Непосредственного изменения цены в момент сделки нет: цена пересчитывается из `Stock`/`TradeBias`
в снимке/следующих шагах. Если клетка ещё не материализована, `RecordTrade` пробуждает её на текущем времени;
для системы без станции возвращает `false`. Арбитраж на одной станции невозможен: `SellPrice ≤ BuyPrice`.

### 4.5. Флаги, социум, дефицит

- `Shortage` включается при максимальном отклонении `Deviation ≥ 400` и снимается при `≤ 300` (гистерезис);
  при включении/снятии создаётся новость `shortage-start`/`shortage-end`.
- Раз в `SocialStepEverySteps` (20 шагов = 300 с) клетка увеличивает `LocalDay` и бросает флаги событий:
  `Festival` (шанс выше у `Religious`/`Agricultural`), `Strike` (шанс выше при низких безопасности/настроении и у `Pirate`),
  либо `None`; изменение `Festival`/`Strike` порождает новость. `RollStationEvent` использует
  `ALifeSeeds.For(root, EventDeck, key, LocalDay, PurposeEventFlags, 0)`.
- Социальные скаляры раз в тот же локальный `EconDay` шагают на 1/8 к целям:
  безопасность/пиратство/настроение/процветание зависят от флагов, рыночного стресса (суммарного положительного
  отклонения), базовых значений и текущей безопасности; население меняется на `round(pop·(Happiness−500)/100000)`
  с клампом `[MinPopulation; MaxPopulation]`.
- `EventBias` и `MaxActiveEvents` оставлены заглушками под полноценные события Phase 2.

---

## 5. Часы, планировщик клеток, catch-up и лимиты

### 5.1. `ALifeClock`

- Хранит только `long Seconds`; `AdvanceTo(target)` двигает вперёд (назад — 0), `AdvanceSeconds(double)` квантует `floor(s + 1e-9)`.
- `FromSimTime(double)` — `floor(SimTime + 1e-9)`, NaN/отрицательные/бесконечные → 0.
- `ComputeOfflineSeconds(savedUtc, nowUtc, maxOfflineSeconds)` — целые секунды с клампом [0; max], отрицательная разница → 0.
- `RealTime`: `AdvanceRealTime(utcNow, maxSeconds)` использует переданный UTC-момент, первый вызов ставит якорь (0 секунд), дробные секунды копятся в тиках; при превышении `maxSeconds` шаг клампится и якорь переносится на `utcNow`.
- Внутри `src/Core/ALife` нет вызовов `DateTime.Now`/`DateTime.UtcNow`, `System.Random`, `Guid.NewGuid`, `string.GetHashCode`, `Math.Exp/Sin/Cos/Pow`, `Godot`.

### 5.2. Активные/спящие клетки

- `WakeSystem(key, now)`:
  - нетронутая клетка материализуется из сида на `effectiveNow = min(max(now, 0), Clock.Seconds)` как baseline (без ретроспективной симуляции); `LastEvaluatedSecond = effectiveNow`;
  - существующая спящая клетка догоняется от `LastEvaluatedSecond` до `effectiveNow` с лимитом `MaxCellCatchUpStepsPerWake` (17280 шагов = 3 суток по 15 с); остаток догоняется последующими `AdvanceTo`, в том числе с тем же `targetSecond`;
  - клетка становится `Active = true`, `Anchored = true`; `LastVisitedSecond` обновляется.
- `SleepSystem(key)` снимает `Active`, сохраняя состояние и `LastEvaluatedSecond`.
- `AdvanceTo(target)` продвигает **только активные** клетки; спящие не тратят CPU.
- `MaxWakeCells` (32) и `MaxAnchoredCells` (64): при переполнении детерминированно усыпляется/вытесняется самая старая по `LastVisitedSecond` клетка (тай-брейк — меньший упакованный ключ); активные клетки и клетки с флагами событий не вытесняются.

### 5.3. Лимиты catch-up

| Лимит | Значение по умолчанию | Смысл |
|---|---:|---|
| `EconomyStepSeconds` | 15 | шаг экономики/социума активной клетки |
| `EconomyDaySeconds` | 300 | экономические сутки (20 шагов) |
| `FactionStepSeconds` | 300 | шаг фракций |
| `MaxAdvanceSecondsPerCall` | 259200 (3 суток) | максимальный сдвиг часов за вызов `AdvanceTo`/`Advance(DateTime)`; при превышении `Clamped = true` |
| `MaxCellStepsPerAdvance` | 300000 | детерминированный бюджет клетко-шагов на вызов |
| `MaxCellCatchUpStepsPerWake` | 17280 | максимум шагов догона спящей клетки в `WakeSystem` |
| `MaxWakeCells` / `MaxAnchoredCells` | 32 / 64 | лимиты активных/якорных клеток |
| `MaxNews` | 64 | кольцо новостей |

При исчерпании `MaxCellStepsPerAdvance` вызов возвращает `BudgetExhausted = true`; часы могут уйти
вперёд, а отставшие активные клетки догоняются следующим `AdvanceTo` (даже если `target ≤ Clock.Seconds`).
Порядок обхода клеток — отсортированный по `SystemKey.Pack()`; каждый шаг клетки зависит только от её
состояния, ключа и номера шага, поэтому разбиение на вызовы/порядок пробуждения не меняет итоговый digest
(тесты `WakeOrderAndChunking_DoNotAffectDigest`, `SleepingCell_CatchesUpOnWake_SameAsContinuousAdvance`,
`BudgetCap_ExhaustsAndResumes_ToSameDigest`).

---

## 6. Детерминизм и сохранение

### 6.1. Сиды

```
root = SeedHelper.Combine(worldSeed, SeedHelper.FromString("alife"), (ulong)contentVersion, (ulong)rulesetVersion)
For(root, domain, key, epoch, purpose, index) — 5-шаговый SplitMix64-микс без аллокаций (ALifeSeeds)
```

Домены: `Market=1, Faction=2, EventDeck=3, Traffic=4, News=5, Missions=6, Director=7, CatchUp=8, Social=9, Trade=10`;
назначения (`Purpose*`) — числовые константы в `ALifeSeeds`. Изменение формулы/правил требует `RulesetVersion++`.

### 6.2. Digest и дельта

- `WorldMetaDigest.Compute(snapshot)` сериализует `WorldMetaSnapshot` в JSON инвариантной культуры,
  рекурсивно сортирует ключи объектов ordinal, сохраняет порядок массивов (фракции по enum, клетки по packed-ключу,
  новости по `(CreatedSecond, SourcePack, NewsId)`) и считает SHA-256 от `"darkspace-alife-phase0-v1\n" + json`.
- `WorldDelta` (placeholder) содержит `FromSecond`, `ToSecond`, `ChangedCells[]`, `NewNewsIds[]`; `CaptureDelta(baseline)`
  сравнивает сериализованные ячейки меты. Формат будущего 2-Гц канала `WorldMeta` в Phase 0 не реализован.

### 6.3. Сохранение Phase 0

- `CaptureSave()` → `ALifeSaveState` (SchemaVersion=1, версии, seed, Enabled, часы/режим/якорь, `LastFactionStepSecond`,
  фракции, отсортированные клетки с полными массивами станции, новости). Производные котировки не сохраняются.
- `WriteState()` → JSON (`Formatting.None`, `CultureInfo.InvariantCulture`, `TypeNameHandling.None`).
- `ReadState(json, config)` / `Restore(config, state)` валидируют схему/версии/seed/структуру массивов и бросают
  `InvalidDataException` при повреждении/несовместимости. Round-trip сохраняет digest и дальнейшее поведение
  (тесты `SaveLoad_RoundTrip_PreservesDigest_AndContinuesIdentically`, `SaveLoad_DisabledWorld_RoundTrips`).
- В `SaveGame` v1 Phase 0 **не** встраивается (миграция v1→v2 — Phase 1).

---

## 7. Бюджеты и замеры

Проектные цели из `docs/alife-simulation-architecture.md`: main-thread ≤ 0.2 мс в среднем / ≤ 1 мс пик;
фон ≤ 2 мс CPU/с; catch-up 3 суток × 16 клеток ≤ 150–250 мс; память ≤ 1–2 МБ; 0 аллокаций в горячем пути (Phase 1+).

**Фактические замеры Phase 0 (Debug/Release, один прогон, грубая оценка):**

| Сценарий | Операции | Время |
|---|---|---:|
| 32 клетки × 30 `EconDay` (9000 с, 1 вызов `AdvanceTo`) | 19 200 клетко-шагов; 204 000 commodity-steps; 30 шагов фракций; 960 соцобновлений | ~100 мс Debug / **~70 мс Release** |
| Один макро-шаг 32 активных клеток (каждые 15 с) | ~32 клетко-шага | доли миллисекунды (по линейной оценке ~0.12 мс Release) |
| Расчётная оценка catch-up 3 суток × 16 станционных клеток | 276 480 клетко-шагов, ~4.7М commodity-steps | ~1.0 с Release по линейной оценке (выше цели 150–250 мс — требует оптимизации/предрасчёта в Phase 1) |

- В тесте `Budget_32Cells_30EconDays_OperationCounts` проверяются **операционные** счётчики
  (`CellSteps == 19200`, `CommoditySteps == stationCells·steps·17`, `FactionSteps == 30`, `SocialUpdates == 960`),
  а не время раннера; `Stopwatch` печатается в вывод только как отчёт.
- Память: одна `StationState` ≈ 6 массивов × 17 × 4 Б ≈ 408 Б + поля; клетка с метой/новостями ~1–2 КБ;
  64 якоря ≈ десятки–сотня КБ. Строки новостей создаются только при событии.
- Аллокации в горячем пути Phase 0 не оптимизировались (LINQ нет, но есть аллокации `foreach` по `SortedDictionary`
  и вызовы `string.Create` только при новостях); `GC.GetAllocatedBytesForCurrentThread` в Phase 0 не проверяется.

---

## 8. Тесты и результаты

Новые тесты (все headless, без `DateTime.Now`, без сети/БД/Godot):

- `tests/UnitTests/ALifePhase0Tests.cs` — выключенный флаг (no-op, digest стабилен), два одинаковых прогона,
  разные сиды, изменение мира за 90 `EconDay`, культуронезависимость новостей (ru-RU/en-US/Invariant),
  уникальность/сортировка новостей, заголовки, дефицит/восстановление, медленные симметричные фракции,
  round-trip `WriteState`/`ReadState` и ошибки совместимости, `WorldDelta`.
- `tests/UnitTests/ALifeEconomyTests.cs` — совпадение старта с legacy `StationMarket`, округление,
  mean reversion без шума, границы запаса/спроса/модификатора/цен за 60 `EconDay` со сделками, профили экономик,
  дрейф равновесия у аграрной станции, `RecordTrade` (запас, давление, затухание, клампы, отсутствие станции/товара),
  seed-стабильность.
- `tests/UnitTests/ALifeSchedulerTests.cs` — `ALifeClock` (границы, `FromSimTime`, offline-кламп, RealTime с
  инъецированным UTC и клампом), ограничение горизонта за вызов, квантование `Advance(double)`,
  независимость от порядка пробуждения и разбиения шагов, догон спящей клетки, материализация без ретроспективы,
  исчерпание/возобновление бюджета с тем же digest, лимиты `Wake/Anchored`, инъекция UTC-провайдера в `LivingUniverse`,
  операционные счётчики бюджета 32×30.
- `tests/UnitTests/ALifeGoldenTests.cs` — ALife-golden digest фиксированного сценария:
  `ce72ac7bb7a529b95919f5305c04d4d1ba3060ffee9d68009ca16c9bd1f84b89` (seed `0x51A7`, 2 станционные клетки,
  30 `EconDay`, сделка, ещё 2 `EconDay`). При изменении формул/сидов константа обновляется вручную.

**Результаты (2026-12-15):**

- `dotnet build src/Core/DarkSpace.Core.csproj` — **0 предупреждений, 0 ошибок**.
- `dotnet test tests/UnitTests --filter FullyQualifiedName~ALife` — **35/35 пройдено** (~0.27 с).
- `dotnet test tests/UnitTests` — **959/959 пройдено** (~6 с; включая существующие golden/тесты других агентов).
- `dotnet test tests/IntegrationTests` — **22/22 пройдено** (~1 с).
- `dotnet build DarkSpace.sln` — на момент проверки в основном проекте `DarkSpace.csproj` остаются 5 предупреждений
  в параллельно изменяемом чуждом файле `src/Gameplay/Companion/FanCompanionView.cs` (CS0108/CS0419);
  файлы `Core`/`UnitTests`/`IntegrationTests` и все новые файлы A-Life собираются без предупреждений.
- `SimulationSnapshot`, `SnapshotDigest`, golden и существующие файлы не изменялись.

---

## 9. Как Phase 1 будет интегрироваться

Phase 0 намеренно не трогает игру; далее по архитектуре:

1. **Флаг и владелец:** `WorldSimulation`/`GameServer`/`RoomHost` создают `LivingUniverse` только при `ALifeEnabled=true`.
   При `false` путь и `SimulationSnapshot` бит-в-бит прежние (golden `v8+` не меняется).
2. **Рынок:** `StationMarket` получает опциональную привязку к `StationState` (адаптер `StationMarketState`):
   `Stock/BuyPrice/SellPrice/RemoveStock/AddStock` читают/пишут A-Life-состояние и `EconomyModel`; `StarSystemModel`
   и `SetCurrentSystem` привязывают рынок; `NextRun` не сбрасывает `LivingUniverse`. `GetStationSnapshot` уже
   отдаёт те же 17 котировок, что понадобятся `WorldMetaSnapshot.CurrentStation`.
3. **Влияние игрока:** `IWorldEffectSink? = null` в `WorldSimulation`; `OnTrade` вызывает `RecordTrade`
   (без двойного изменения запаса), `OnMissionCompleted/Failed`, `OnSystemEntered` → `WakeSystem(key, simSecond)`;
   `InfluenceLedger` и новости о крупных сделках добавляются в Phase 1.
4. **WorldMeta 2 Гц и кооп:** хост — единственный владелец `LivingUniverse`; `AdvanceTo(floor(SimTime))` после
   `WorldSimulation.Advance`; каждый 30-й тик (2 Гц) `CaptureMeta`/`CaptureDelta` → `world_meta`/`world_keyframe`,
   значимые новости — надёжным `world_event`; клиенты только применяют мету. `WorldDelta` Phase 0 — заготовка,
   формат сообщений/сеть в Phase 0 не добавлялись.
5. **Сейв v2 и офлайн:** `SaveGame.CurrentVersion = 2`, `WorldState.ALife` (`ALifeSaveState`), миграция v1→v2
   (`ALife = null`/disabled baseline); `CaptureSave/WriteState/ReadState` уже готовы как DTO-основа.
   На загрузке — инъецированный `Func<DateTime>` → `ALifeClock.ComputeOfflineSeconds` (кламп 3 суток / 16 клеток)
   → детерминированный catch-up якорных клеток и `OfflineDigest`; таймер смены офлайн не догоняется.
6. **UI новостей:** лента станции/HUD читает `GetNews`/`GetStationHeadline`/`CaptureMeta` (без прямых мутаций мира);
   шаблоны новостей и коды уже стабильны для передачи `Code + Args/Text`.
7. **Оптимизация catch-up:** перед включением офлайн-догона вынести шум спроса/профили в предрасчёт на шаг
   (локальный `DeterministicRandom`/кэш таблиц) и замерить 3 суток × 16 клеток в Release, чтобы уложиться
   в целевые 150–250 мс; при необходимости — фоновая задача/загрузочный экран.

---

## 10. Ограничения и оговорки Phase 0

- Нет интеграции с `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, UI, `GameServer`/`RoomHost`, `SaveGame`:
  слой полностью автономен и выключен по умолчанию.
- Нет полноценных событий/директора/колоды карточек, трафика/маршрутов, динамических миссий, войн и смены контроля
  систем: `StationFlags` и новости — детерминированные заглушки; `EventBias` и `MaxActiveEvents` зарезервированы.
- Новости не распространяются с задержкой по хопам (все локальны для клетки-источника); слухи и `OfflineDigest` — Phase 1–2.
- Фракции не создают войн и событий; меняются медленно и симметрично, новостей о фракциях в Phase 0 нет.
- `Advance(DateTime)`/`Advance()` в RealTime-режиме квантуют реальные секунды 1:1 в игровые; при клампе
  `MaxAdvanceSecondsPerCall` якорь переносится на переданный `utcNow`.
- Первый вызов `WakeSystem(key, now)` для новой клетки материализует baseline на `min(now, Clock.Seconds)`:
  история системы до первого контакта не симулируется (ленивость по архитектуре).
- Оценка catch-up 3 суток превышает проектный бюджет Phase 1 — требуется оптимизация горячего пути (см. §9.7).
