# Dark Space — A-Life Phase 2a: трафик-леджер, директор и новости с задержкой

**Дата:** 2026-12-15
**Статус:** ядро Phase 2a реализовано аддитивно в `src/Core/ALife/**`; в `WorldSimulation`, `SimulationSnapshot`, golden, рынок, контракты, сеть и UI **не интегрировано**.
**Основание:** `ROADMAP.md` (волна 2: «A-Life Phase 2a — трафик-леджер, `WorldDirector`, динамические миссии из дефицита, новости с задержкой»), `docs/alife-simulation-architecture.md` (§4.4, §4.5, §4.7, §4.8, Phase 2a), `docs/alife-phase0-implementation.md`, `docs/alife-phase1-station.md`, `docs/alife-content-economy-ideas.md` (N1/N2/E5/F2).

---

## 1. Границы фазы

Phase 2a добавляет **автономный композиционный слой** поверх Phase 0/1:

- `TrafficLedger`/`TrafficFlow` — детерминированные агрегаты товаров и абстрактных кораблей между системами;
- `NewsQueue`/`DelayedNewsItem` — новости, которые появляются в системе/на станции только через `T + delay` (по каналу и «хопам»);
- `WorldDirector` — оркестратор: двигает трафик и новости по бюджету, формирует `DeficitSignal` для будущих динамических миссий;
- `ALifePhase2Bridge` — мост только для чтения из `LivingUniverse` (сигналы дефицита и лента `WorldNewsItem`).

**В эту фазу НЕ входит:** интеграция в `WorldSimulation`/`SimulationSnapshot`/golden, `StationMarket`/цены/контракты, сеть (`RoomHost`/`WorldMeta`), UI/хаб, полноценные `EventCard`/фракционные войны, локальные корабли/бой, изменения `SaveGame` v1 и `ALifeSaveState` Phase 0. Всё это — следующие фазы. Phase 0/1 файлы и поведение по умолчанию не менялись: `ALifeConfig.Enabled` по-прежнему `false`, golden `a9b15dfb…` и ALife Phase 0 golden `ce72ac7b…` не тронуты.

---

## 2. Файлы и типы

| Файл | Основные типы |
|---|---|
| `src/Core/ALife/WorldDirectorConfig.cs` | `WorldDirectorConfig` (шаги, LOD-лимиты, бюджеты, задержки новостей, пороги сигналов) |
| `src/Core/ALife/TrafficLedger.cs` | `TrafficFlowKind`, `TrafficFlow`, `TrafficShipment`, `TrafficSystemSnapshot`, `TrafficLedgerSnapshot`, `TrafficLedgerAdvanceResult`, `TrafficLedger` |
| `src/Core/ALife/NewsQueue.cs` | `NewsDeliveryChannel`, `NewsPublishRequest`, `DelayedNewsItem`, `NewsBoardSnapshot`, `NewsQueueAdvanceResult`, `NewsQueue` |
| `src/Core/ALife/DeficitSignal.cs` | `DeficitSignal`, `DeficitSignalModel` (целочисленные формулы срочности/риска/награды) |
| `src/Core/ALife/WorldDirector.cs` | `WorldDirector`, `WorldDirectorAdvanceResult`, `WorldDirectorSnapshot` |
| `src/Core/ALife/WorldDirectorSaveState.cs` | `WorldDirectorSaveState`, `TrafficLedgerSaveData`, `NewsQueueSaveData` и вложенные DTO |
| `src/Core/ALife/ALifePhase2Bridge.cs` | `ALifePhase2Bridge` (read-only мост к `LivingUniverse`/`NewsQueue`) |
| `tests/UnitTests/TrafficLedgerTests.cs` | 7 тестов трафика: детерминизм, баланс, LOD, бюджеты, снимки, сохранение |
| `tests/UnitTests/NewsQueueTests.cs` | 7 тестов задержки/расписания, дедупа/лимитов, табло, сохранения |
| `tests/UnitTests/WorldDirectorTests.cs` | 9 тестов директора: сигналы, новости, бюджеты, JSON round-trip, мост, культура, статическая проверка |

Ключи: `SystemKey`/`StationKey` из Phase 0. Время — **целые игровые секунды**; риск/срочность/отклонение — permille; запасы/объёмы/награды — целые единицы/кредиты.

---

## 3. Детерминизм и сиды

Корень — существующий `ALifeSeeds.Root(worldSeed, contentVersion, rulesetVersion)`. Внутри Phase 2a нет системных часов, системного ГПСЧ, `Guid`, строковых хешей .NET и зависимости от текущей культуры.

- `TrafficLedger`: домен `ALifeDomain.Traffic`, назначения `PurposeBaseline=200`, `PurposeStock=201`, `PurposeSocial=202`, `PurposeRouteId=203`, `PurposeRiskNoise=204`, `PurposeShipmentId=205`.
- `NewsQueue`: домен `ALifeDomain.News`, назначения `PurposeEventId=206`, `PurposeDeliveryId=207`.
- `WorldDirector`: домен `ALifeDomain.Director` для параметров маршрутов/«хопов» (`300..302`) и `ALifeDomain.Missions` для `SignalId` (`300`).
- `ALifePhase2Bridge`: домен `ALifeDomain.Missions`, назначение `310`.

Все решения — stateless-хеши от `(root, domain, key, epoch/second, purpose, index)`; порядок регистрации не влияет на сид конкретного решения. Обход коллекций — `SortedDictionary`/сортировка по упаковке ключа, `RouteId`, `(DeliverSecond, DeliveryId)`, `(ArrivalSecond, ShipmentId)`. Бюджеты только откладывают работу, но не меняют порядок событий и итог (проверено тестом «бюджетный прогон == один большой»).

---

## 4. Трафик-леджер

### 4.1. Узлы-системы

`EnsureSystem(key)` выводит признаки из `ALifeSystemStatics.Describe` (только чтение), при недопустимом индексе — детерминированный fallback. Для каждой системы и товара QQ23:

```
baseTarget = 60 + hash(0..79)
produced:  baseTarget += baseTarget/3
consumed:  baseTarget -= baseTarget/4
target     = clamp(baseTarget, 20, 500)
stock      = clamp(target + signed(stockHash, target/4)
                   + (produced ? +target/2 : consumed ? -target/4 : 0), 0, StockCap)
```

Это создаёт стартовые избытки у производителей и дефициты у потребителей. `StockCap = 9999` по умолчанию. Социальные скаляры (`Security`, `PirateHeat`) выводятся из сида/экономики/фракции и нужны для риска маршрутов.

### 4.2. Шаг экономики узла (`TrafficStepSeconds = 15`)

```
produced:  rate = max(1, target/30); add = min(rate, ceiling − stock);
           ceiling = min(StockCap, target·3/2 + 5); stock += add; produced += add
consumed:  rate = max(1, target/25); take = min(rate, stock);
           stock -= take; consumed += take
```

### 4.3. Маршрут/поток

`RegisterRoute(from, to, commodityId, kind, capacityPerStep, transitSteps, riskPermille)`:

- `Goods`/`Courier` — груз с `commodityId 0..16`; `Patrol`/`Pirate`/`Pilgrim`/`Refugee` — только корабли (`commodityId = −1`).
- `RouteId = ALifeSeeds.For(root, Traffic, pack(from) ^ Mix(pack(to) + γ), commodityId+1, 203, kind)`.
- Лимит `MaxRoutes = 256`; при дубликате возвращается существующий id, при переполнении — `0`.

Грузовой поток на шаге:

```
effectiveRisk = clamp(baseRisk + signed(hash(route, second), ±40), 0, 1000)
surplusFrom   = max(0, stock[from] − target[from])
deviationTo   = clamp(round((target[to] − stock[to])·1000 / max(target[to],1)), −1000, 1000)
surplusPmFrom = max(0, −deviation(from))
profitSignal  = clamp((deviationTo + surplusPmFrom)/2, −500, 500)       // цена-прокси
factor        = clamp(1000 − effectiveRisk/2 + profitSignal, 0, 1500)
flow          = clamp(capacity·factor/1000, 0, capacity)
dispatch      = min(flow, surplusFrom)
lossPermille  = effectiveRisk/4          // до 25 %
lost          = round(dispatch·lossPermille/1000)
inTransit     = dispatch − lost
ships         = max(1, ceil(dispatch / UnitsPerShip))   // UnitsPerShip = 10
```

Корабли без груза используют тот же `factor` без `profitSignal`; их число — `capacity·factor/1000`.

### 4.4. Закон сохранения и клэмпы

Каждое изменение запаса проходит только через счётчики:

```
InitialStockUnits + ProducedUnits
  = StoredUnits + InTransitUnits + LostUnits + ConsumedUnits     (ConservationResidual == 0)
```

- отправление уменьшает `Stored` источника, увеличивает `InTransit` (за вычетом потерь) и `Lost`;
- прибытие переносит `InTransit` в `Stored` назначения (кламп `StockCap`) или в `Lost` при переполнении;
- производство/потребление меняют `Stored` и `Produced`/`Consumed` синхронно.

Тесты проверяют `0 ≤ Stock ≤ StockCap`, неотрицательные счётчики и нулевую невязку после длинных прогонов с риском.

### 4.5. LOD и бюджеты

- Обновляются только активные узлы (`MaxActiveSystems = 32`), спящие не тратят шаги; при пробуждении узел ре-базируется на текущее время (без ретроспективной симуляции).
- Лимиты: `MaxSystems = 64`, `MaxRoutes = 256`, `MaxPendingShipments = 512`.
- Бюджеты за вызов: `MaxLedgerSystemStepsPerAdvance = 4096`, `MaxLedgerShipmentStepsPerAdvance = 4096`.
- Порядок событий строго хронологический: прибытия на секунду `t`, затем шаги систем на `t` (сортировка по упаковке ключа). При исчерпании бюджета `BudgetExhausted = true`, а следующий вызов (в том числе с той же целью) продолжает с места остановки.

---

## 5. Очередь новостей с задержкой

```csharp
long delay = channel switch
{
    Local     => 0,
    Regional  => NewsDelayPerHopSeconds * max(1, hopDistance),   // 120 с/хоп по умолчанию
    Galactic  => NewsGalacticBaseDelaySeconds + NewsDelayPerHopSeconds * hopDistance, // 600 + 120·hops
};
long deliverSecond = occurredSecond + delay;
```

- `EnqueueEvent(...)` создаёт событие с детерминированным `NewsId` (дедуп по `NewsId`).
- `ScheduleDelivery(newsId, destination, channel, hopDistance, stationIndex)` создаёт доставку с `DeliveryId`; повторная доставка в ту же систему/станцию/канал отклоняется.
- `Publish(NewsPublishRequest)` — удобная обёртка: событие + одна доставка.
- `AdvanceTo(now)` доставляет только записи с `DeliverSecond ≤ now`; **до этой секунды новость не видна** ни в `GetDeliveredForSystem`, ни в `CaptureBoard`.
- `stationIndex = −1` — новость всей системы; `0` — конкретная станция. Станционная лента включает и системные новости.
- Просроченная доставка (`DeliverSecond ≥ ExpireSecond`) отбрасывается и не становится видимой; валидная запись не теряется из-за отставания часов по бюджету — её доставит следующий вызов.
- Лимиты: `MaxPendingNewsDeliveries = 128` (при переполнении — `RejectedDeliveries`), `MaxDeliveredNews = 64` (кольцо, вытесняются самые старые), `MaxNewsDeliveriesPerAdvance = 1024`.
- `NewsBoardSnapshot` (`CaptureBoard`) — готовый снимок для CRT-табло/слухов: 1–4 строки по важности/свежести, обрезка до 52 символов, `PendingCount`, заголовок; `DelayedNewsItem.ToWorldNewsItem()` и `ALifePhase2Bridge.ToWorldNewsFeed` дают совместимую ленту Phase 0 **без изменения `WorldNews`**.

---

## 6. Директор дефицита

### 6.1. Сигналы

На каждой границе `DirectorStepSeconds = 60` директор читает снимки наблюдаемых станций и для каждого товара считает:

```
gap       = max(0, target − stock)
deviation = clamp(round((target − stock)·1000 / max(target,1)), −1000, 1000)
risk      = clamp(pirateHeat + (1000 − security)/2, 0, 1000)
if gap ≥ SignalMinGapUnits (4) and deviation ≥ SignalMinDeviationPermille (200):
    urgency = clamp(deviation + risk/5, 0, 1000)
    volume  = clamp(gap, 1, SignalMaxVolumeUnits=40)
    reward  = clamp(round(volume·BasePrice·(1200+urgency)·(1000+risk/2)/1_000_000), 25, 1_000_000)
```

`DeficitSignal` содержит: `SignalId`, систему/станцию, имя системы, товар (id+имя), `TargetStock`, `Stock`, `DeviationPermille`, `GapUnits`, `RequestedVolumeUnits`, `UrgencyPermille`, `RiskPermille`, `RewardCredits`, `CreatedSecond`, `UpdatedSecond`, `ExpiresSecond`. `SignalId` стабилен, пока дефицит активен; при снятии/истечении сигнал удаляется, а при новом дефиците создаётся новый.

Сигнал **не является миссией**: это причина/вход для будущего `DynamicMissionComposer`. `WorldSimulation`, снимок и golden не меняются.

### 6.2. Маршруты директора

`WireRoutes()` детерминированно связывает наблюдаемые станции: для каждого произведённого товара ищется ближайшая (по циклическому порядку ключей) потребляющая станция; дополнительно создаются абстрактные потоки `Pirate`/`Pilgrim`/`Patrol` по экономике/фракции. Ёмкость, время в пути и риск — из сида и социальных скаляров. Повторный вызов не дублирует маршруты.

### 6.3. Новости дефицита

- Новый сигнал → локальная новость `deficit-signal` (задержка 0) + до `MaxNewsRecipientsPerEvent = 4` региональных копий с `hopDistance 1..3` (задержка 120–360 с).
- Снятие сигнала → локальная `deficit-cleared`.
- Текст формируется через `string.Create(CultureInfo.InvariantCulture, …)`, поэтому культура не влияет.
- Публикация использует `NewsQueue`; дедуп/лимиты/просрочка — общие.

### 6.4. Снимок и бюджеты

`CaptureSnapshot(currentSystem?)` возвращает `WorldDirectorSnapshot`: часы директора, `LedgerSecond`, `LastDirectorStepSecond`, наблюдаемые системы, полный снимок трафика, отсортированные сигналы, необязательную ленту станции и счётчики. Снимок — копия, не даёт мутировать состояние.

Бюджеты: `MaxDirectorStepsPerAdvance = 1024`, трафик/новости — см. выше. При исчерпании `BudgetExhausted = true`; внешние часы директора могут уйти вперёд (как в Phase 0), а подсистемы догоняются повторными вызовами. Тест «маленькие бюджеты, много вызовов» доказывает совпадение итогового `WriteState` с одним большим прогоном.

---

## 7. Публичный API (кратко)

```csharp
var director = new WorldDirector(ALifeConfig.Phase0Enabled, worldSeed);

director.RegisterSystem(new SystemKey(0, 12), EconomyType.Industrial, FactionType.EmpireOfDawn, true, "Станция X");
director.RegisterSystem(new SystemKey(0, 31)); // вывод признаков из генераторов/сида
director.WireRoutes();

WorldDirectorAdvanceResult r = director.AdvanceTo(900);
IReadOnlyList<DeficitSignal> signals = director.GetDeficitSignals();
DeficitSignal? foodGap = director.GetDeficitSignal(new SystemKey(0, 12), commodityId: 0);

NewsBoardSnapshot board = director.CaptureNewsBoard(new SystemKey(0, 12), stationIndex: 0, maxCount: 4);
WorldDirectorSnapshot snapshot = director.CaptureSnapshot(new SystemKey(0, 12));
TrafficLedgerSnapshot traffic = director.Ledger.CaptureSnapshot();

string json = director.WriteState();
WorldDirector restored = WorldDirector.ReadState(json, ALifeConfig.Phase0Enabled);

// Read-only мост к Phase 0:
IReadOnlyList<DeficitSignal> fromUniverse = ALifePhase2Bridge.CollectDeficitSignals(universe);
IReadOnlyList<WorldNewsItem> feed = ALifePhase2Bridge.ToWorldNewsFeed(director.News, new StationKey(system, 0));
```

Прямой доступ к `TrafficLedger`/`NewsQueue` тоже публичен (снимки/тесты); мутировать их в обход директора из UI не следует. `WorldDirector` при `ALifeConfig.Enabled = false` — полный no-op: регистрация/продвижение не выполняются, снимок пуст, `WriteState`/`ReadState` валидны.

---

## 8. Сохранение JSON

`WorldDirectorSaveState` (SchemaVersion 1) содержит версии/сид/`Enabled`, часы директора, `LastDirectorStepSecond`, `RoutesPending`, `TrafficLedgerSaveData` (узлы/маршруты/отправления/счётчики), `NewsQueueSaveData` (события/ожидающие/доставленные/счётчики), наблюдаемые системы и активные сигналы. Настройки — `Formatting.None`, `CultureInfo.InvariantCulture`, `NullValueHandling.Include`.

`WriteState()`/`ReadState(json, config)` и `WorldDirector.Restore`:

- проверяют схему, версии контента/правил, мировой сид и лимиты;
- валидируют размеры массивов (17 товаров), диапазоны `Stock`/`Target`, дубликаты ключей/маршрутов/отправлений/доставок, ссылки отправлений на маршруты и узлы, баланс сохранения (`ConservationResidual == 0`), поля сигналов;
- битый JSON/`null`/неизвестная версия → `InvalidDataException`, fail-safe без частичного применения (сначала валидируется всё, затем заменяется состояние).

Round-trip сохраняет байт-в-байт JSON и дальнейшее поведение (тест «save → load → advance»). В `SaveGame` v1 состояние Phase 2a не встраивается: это отдельный DTO для будущей миграции профиля.

---

## 9. Связь с Phase 0 и `LivingStation`

- Phase 0 (`LivingUniverse`, `WorldNews`, `WorldMetaSnapshot`, `ALifeSaveState`) не изменялся; новые классы живут рядом и используют общие `SystemKey`, `ALifeSeeds`, `EconomyModel`, `CommodityCatalog`, `StationEconomyProfiles`, `NewsCategory`.
- `ALifePhase2Bridge.CollectDeficitSignals` читает `GetCellKeys`/`GetStationSnapshot`/`Clock` и **не** вызывает `AdvanceTo`/`WakeSystem`/`RecordTrade`; тест подтверждает неизменность digest и запасов.
- `LivingStation` Phase 1 (настроение/табло/слухи) остаётся текстовым фасадом; `NewsQueue` может питать CRT-табло через `NewsBoardSnapshot`/`ToWorldNewsItem`, но текущий хаб не менялся.
- Будущая интеграция: хост (`GameServer`/`RoomHost`) владеет `WorldDirector`, вызывает `AdvanceTo(floor(SimTime))` после `WorldSimulation.Advance`, публикует мету/события; `DynamicMissionComposer` читает `DeficitSignal`; `StationMarket`/снимок получают живые котировки — **следующие фазы**, с отдельным флагом/снимком/golden.

---

## 10. Тесты и проверки

Новые тесты (headless, без Godot/сети/системного времени):

- `TrafficLedgerTests`: два одинаковых прогона → одинаковый снимок; разные сиды → разные baseline/RouteId; поток товаров сохраняет баланс и клэмпы; бюджеты ограничивают шаги и дают тот же итог, что один большой вызов; лимит активных систем/LOD, сон и пробуждение; снимок — независимая копия; сохранение/восстановление и ошибка повреждённого массива; валидация аргументов маршрута.
- `NewsQueueTests`: формула задержки; новость не видна до `T+delay` и появляется ровно в срок (локально/регион/галактика); детерминизм двух прогонов; дедуп событий/доставок, лимиты очереди/кольца, отклонение сверх лимита; просрочка не становится видимой; табло сортирует по важности, обрезает строки, конвертируется в `WorldNewsItem`; JSON round-trip и повреждённые данные.
- `WorldDirectorTests`: выключенный слой — no-op и round-trip; детерминизм двух прогонов; сигналы содержат товар/систему/объём/награду/срочность и стабильный `SignalId`; новость дефицита локально сразу, в удалённую систему — с задержкой; бюджеты ограничивают шаги/новости/директора и дают тот же итог; JSON round-trip продолжает идентично; битые версии/баланс/сигналы/новости отклоняются; мост к `LivingUniverse` только читает; культуронезависимость; статическая проверка новых исходников на отсутствие системных часов/ГПСЧ/Guid.

**Результаты на момент коммита:**

- `dotnet build DarkSpace.sln -v q` — 0 предупреждений, 0 ошибок.
- `dotnet test tests/UnitTests/UnitTests.csproj` — 1391/1391 пройдено (включая существующие ALife/LivingStation/golden и 23 новых Phase 2a).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — 31/31 пройдено.

---

## 11. Ограничения, риски и что осталось

1. **Нет интеграции с игрой.** `WorldSimulation`, рынок, контракты, снимок, сеть, сейв v2 и UI не используют Phase 2a; это осознанно, чтобы не менять golden и поведение по умолчанию.
2. **Динамические миссии ещё не создаются.** `DeficitSignal` — только вход/причина; `DynamicMissionComposer` и адаптер принятия контрактов — следующая фаза.
3. **Трафик — агрегаты, не корабли.** Нет локальных встреч/боя/патрулей в сцене; потоки влияют на запасы/сигналы/новости, но не на физику.
4. **Маршрутная топология упрощена.** Директор связывает наблюдаемые системы циклическим детерминированным порядком, а не реальным графом прыжков; для Phase 2a этого достаточно, полноценная карта — позже.
5. **Офлайн-catch-up Phase 2a не реализован.** `MaxAdvanceSecondsPerCall`/бюджеты позволяют догонять состояние повторными вызовами, но загрузчик профиля и `OfflineDigest` — отдельная фаза.
6. **Рынок/цены не читают трафик и новости.** Ценовые слухи/дефицит остаются сигналами для будущих миссий и UI; изменение `StationMarket` не входило в задачу.
7. **Баланс.** Ставки производства/потребления и награды подобраны для демонстрации причинно-следственных связей, а не для финальной экономики; параметры вынесены в `WorldDirectorConfig` и покрыты инвариантами.
8. **Производительность.** Основные аллокации — снимки/строки новостей (по событию), не горячий путь; целевые замеры Phase 2a в Release и профилирование кооператива — следующие шаги.
