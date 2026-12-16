# Dark Space — «Фракции и политика»: Phase 0 (детерминированное ядро)

**Дата:** 2026-12-16
**Статус:** Phase 0 реализована изолированно в `src/Core/Factions/**` (namespace `DarkSpace.Core.Factions`).
В `WorldSimulation`, `SimulationSnapshot`, golden-снимки, рынок/цены, контракты/миссии, сеть, UI и `SaveGame` v1
**не интегрирована**; существующие файлы ядра, тестов и документов не изменялись.
**Основание:** `ROADMAP.md` (волна 2, «Фракции и политика — кампании, репутация, забастовки/выборы, „схизма“,
товарные ниши»), `SCENARIO.md` (Вселенское Православие, Великий Архитектор, Орден Хранителей, Синдикат Пустоты,
Империя Зари, Свободные Кланы), `docs/alife-content-economy-ideas.md` (F1–F7), `docs/friendslop-runs-catalog.md`
(«Приход», Орден, Синдикат), `AGENT.md`.
**Область изменений:** только новые файлы `src/Core/Factions/*.cs`, `tests/UnitTests/Faction*Tests.cs` и этот документ.

---

## 1. Назначение и границы фазы

Phase 0 даёт **автономное детерминированное ядро политики**:

- каталог **6 фракций** с лором, идеологией, цветами, товарными нишами (любимые/запретные товары QQ23),
  рангами/титулами репутации, стартовым отношением, лидерами, типами кампаний/целей и стилем поведения
  (торговля/патрули/пиратство/миссии/паломничество);
- `FactionState`/`FactionSystem`: репутация игрока и кланов по фракциям (−1000…+1000, 6 ступеней, титулы),
  симметричные межфракционные отношения (−1000…+1000, стойки «вражда/нейтралитет/союз»), лидеры и их смена;
- товарные и миссионные модификаторы как **данные** (`FactionTradeModifiers`): множители покупки/продажи/наград,
  доступность, пошлины, запретные товары и их открытие во время схизмы — без изменения реальных цен ядра;
- детерминированный генератор **7 типов политических событий** от `(worldSeed, system, second)` с кулдаунами,
  лимитом активных событий и бюджетом событий на окно/проверок за вызов;
- выборы/смена лидера, «схизма», забастовки, пиратские налёты, блокады, пошлины и «золотая лихорадка» —
  с вариантами выбора, пассивным таймаутом и исходами-данными `FactionEventOutcome`;
- временные политические эффекты `FactionPolicyEffect` с полуинтервалом активности `[Created; Expires)`;
- `FactionSaveState` с JSON round-trip инвариантной культуры и строгой валидацией повреждённых данных;
- независимые снимки `FactionSystemSnapshot` для будущего UI (фракции, отношения, события, эффекты, исходы).

**В эту фазу НЕ входит:**

- интеграция в `WorldSimulation`/`SimulationSnapshot`/`SnapshotDigest`/golden-снимки;
- изменение `StationMarket`/`MarketSystem`/реальных цен и запасов, выдача контрактов/миссий;
- сеть (`RoomHost`/`WorldMeta`), `SaveGame` v1/v2, загрузчик профиля, офлайн-catch-up;
- UI/хаб/карта влияния, отображение событий и фракционных новостей;
- полноценные фракционные войны/влияние на системы/территории и кампании с прогрессом (пока только каталог типов
  кампаний/целей в данных);
- изменения существующих `FactionType`, `ReputationSystem`, `ALife.FactionState` и файлов Phase 0/1/2a.

---

## 2. Файлы и типы

| Файл | Основные типы |
|---|---|
| `FactionEnums.cs` | `FactionId`, `ReputationTier`, `FactionBehaviorFlags`, `FactionRelationStance`, `FactionCampaignKind`, `FactionEventType` |
| `FactionSeeds.cs` | `FactionSeedPurpose`, `FactionSeeds` (`Root`, `PackSystem`, `For`, `Permille`, `Range`, `Mix`) |
| `FactionSystemKey.cs` | `FactionSystemKey` (галактика/система, `Pack`/`FromPack`, `IsValid`, `ToString`) |
| `FactionDefinitions.cs` | `FactionRankInfo`, `FactionCampaignDef`, `FactionDefinition`, `FactionEventChoiceDef`, `FactionEventDefinition`, `FactionTradeModifiers` |
| `FactionCatalog.cs` | `FactionCatalog` (6 фракций, ранги, кампании, базовые отношения, 7 шаблонов событий, пороги) |
| `FactionConfig.cs` | `FactionConfig` (версии, интервал/шанс проверок, лимиты, бюджеты, `Normalize`) |
| `FactionEventInstance.cs` | `FactionEventInstance` (материализованное активное событие, варианты, таймер окна) |
| `FactionPolicyEffect.cs` | `FactionPolicyEffect` (временный эффект-данные) |
| `FactionEventOutcome.cs` | `FactionEventOutcome` (исход выбора/таймаута, новый лидер, эффект) |
| `FactionState.cs` | `FactionState`, внутреннее `FactionPoliticalState`, нормализация акторов, клэмпы |
| `FactionSaveState.cs` | `FactionSaveState` + вложенные DTO, `ToJson`/`FromJson` (Newtonsoft.Json, invariant) |
| `FactionSnapshots.cs` | `FactionAdvanceResult`, `FactionRelationView`, `FactionView`, `FactionEventView`, `FactionPolicyEffectView`, `FactionSystemSnapshot` |
| `FactionSystem.cs` | `FactionSystem` — весь API, событийный генератор, исходы, снимки, сохранение/восстановление |

Тесты: `FactionCatalogTests` (5), `FactionReputationTests` (10), `FactionPoliticsTests` (13), `FactionSaveTests` (13) —
всего **45 тестов**.

---

## 3. Каталог фракций

Товары — идентификаторы QQ23 (`CommodityCatalog`: 0 Продовольствие, 1 Текстиль, 2 Радиоактивы, 3 Рабо-дроны,
4 Напитки, 5 Предметы роскоши, 6 Редкие виды, 7 Компьютеры, 8 Механизмы, 9 Сплавы, 10 Оружие, 11 Меха,
12 Минералы, 13 Золото, 14 Платина, 15 Самоцветы, 16 Ксено-артефакты).

| `FactionId` | Название | Цвета (основной/доп.) | Поведение | Старт. реп. | Пошлина | Любимые | Запретные | Схизма |
|---|---|---|---|---:|---:|---|---|---|
| `OrderOfKeepers` | Орден Хранителей | `#D9D2C0` / `#7A1F1F` | Patrol + Missions | 0 | 50‰ | 16, 5, 1 | 7, 2 | да |
| `VoidSyndicate` | Синдикат Пустоты | `#3B2F6B` / `#C0C0C0` | Trade + Missions | −100 | 100‰ | 5, 13, 14, 15 | — | нет |
| `EmpireOfDawn` | Империя Зари | `#C9A227` / `#1F3A5F` | Patrol + Missions | +50 | 150‰ | 10, 9, 8, 3 | 16 | нет |
| `GreatArchitectCult` | Приход Великого Архитектора | `#D8C8A0` / `#5E7C8C` | Missions + Pilgrimage | 0 | 30‰ | 0, 4, 1 | 7, 16 | да |
| `FreeTradersGuild` | Гильдия вольных торговцев | `#B87333` / `#2E5E4E` | Trade + Missions | +120 | 20‰ | 8, 3, 7, 12 | 10 | нет |
| `RustRaiders` | Ржавые (Свободные Кланы) | `#8B4513` / `#4A4A4A` | Piracy + Missions | −400 | 200‰ | 10, 9, 14, 13 | 5 | нет |

У каждой фракции:

- идеология и лорное описание;
- 4 кандидата в лидеры (начальный лидер выбирается детерминированно от `(worldSeed, faction)`);
- 6 титулов репутации (по ступеням `Hated`, `Hostile`, `Unfriendly`, `Neutral`, `Friendly`, `Honored`);
- 2 типа кампаний/целей (`FactionCampaignDef`: id, `Kind`, название, цель, длительность, награда, целевые товары).

### 3.1. Ранги репутации

| Ступень | Диапазон | `Order` |
|---|---|---:|
| `Hated` | −1000…−600 | 0 |
| `Hostile` | −599…−200 | 1 |
| `Unfriendly` | −199…−1 | 2 |
| `Neutral` | 0…199 | 3 |
| `Friendly` | 200…599 | 4 |
| `Honored` | 600…1000 | 5 |

Пороги совпадают с существующей `ReputationSystem.Level`; `FactionCatalog.GetRank(faction, reputation)` и
`FactionSystem.GetRank(faction, actorId)` возвращают `FactionRankInfo` (титул, ступень, границы, порядок).

### 3.2. Базовые межфракционные отношения

Симметричная матрица 6×6 (−1000…+1000, диагональ 0). Пороги стоек:
`>= +300` — `Allied`, `<= -300` — `Hostile`, иначе `Neutral`.

| | Order | Syndicate | Empire | Cult | Guild | Rust |
|---|---:|---:|---:|---:|---:|---:|
| **Order** | 0 | −450 | +250 | +400 | 0 | −700 |
| **Syndicate** | −450 | 0 | −250 | 0 | +150 | +100 |
| **Empire** | +250 | −250 | 0 | −100 | +200 | −800 |
| **Cult** | +400 | 0 | −100 | 0 | +50 | −300 |
| **Guild** | 0 | +150 | +200 | +50 | 0 | −400 |
| **Rust** | −700 | +100 | −800 | −300 | −400 | 0 |

`FactionSystem.GetRelation(f, f)` возвращает `MaxRelation` (+1000); `ApplyRelationChange(first, second, delta)`
меняет обе симметричные ячейки с клэмпом и запрещает менять отношение фракции к самой себе.

---

## 4. Репутация и акторы

- Актор — строковый идентификатор; `FactionState.PlayerActorId = "player"`, `null`/пустая строка/пробелы
  нормализуются в игрока. Кланы задаются, например, `"clan:ash"` (максимальная длина 64).
- Репутация хранится массивом из 6 значений на актора, диапазон −1000…+1000 (`int`).
- `ApplyReputation(faction, delta, actorId)` складывает `long`-сумму и клэмпит; новый актор создаётся со
  стартовыми репутациями каталога. `GetReputation` для неизвестного актора возвращает стартовую без создания.
- `GetReputation`/`ApplyReputation` не зависят от текущей культуры и порядка обхода.

---

## 5. Товарные и миссионные модификаторы (данные)

`GetTradeModifiers(faction, commodityId, actorId?, system?)` возвращает `FactionTradeModifiers`.
Все множители целочисленные, в **permille** (1000 = ×1.0):

```
buyRep     = 1000 − rep·200 / 1000            // 800…1200
sellRep    = 1000 + rep·200 / 1000            // 800…1200
missionRep = 1000 + rep·100 / 1000            // 900…1100
```

Любимый товар фракции: `buy −= 60`, `sell += 40`, `mission += 100` (миссия +10%).

Запретный товар: `Available = false`, `IsForbidden = true`; если активный эффект-схизма открывает запретные товары,
`Available = true`, `ForbiddenUnlocked = true`.

Активные эффекты (`FactionPolicyEffect`) учитываются **только** если передан `system` и совпадают фракция,
система и товар (`CommodityId == -1` — все товары); они складываются в `ActivePriceBiasPermille` (к `buy`/`sell`),
`TariffPermille` и `ActiveMissionBiasPermille` (к `MissionRewardPermille`). `BlocksTrade` делает `Available = false`.
Итоговые значения клэмпятся: цены 100…3000‰, пошлина 0…1000‰, миссии 100…3000‰.

`BaseTariffPermille` фракции — из каталога (см. §3). `GetPriceModifier(...)` возвращает `BuyPricePermille`
(есть также перегрузка без товара — только репутационный множитель), `GetSellPriceModifier` и
`GetMissionRewardModifier` — соответствующие поля. Реальные цены/запасы ядра не изменяются.

---

## 6. Политические события

### 6.1. Типы, веса, кулдауны, окно выбора

| Тип | Вес | Кулдаун, с | Окно выбора, с | Пассивный индекс | Особенности |
|---|---:|---:|---:|---:|---|
| `Strike` | 30 | 240 | 30 | 2 (`mediate`) | 3 варианта, эффект-надбавка к ценам/миссии |
| `Election` | 16 | 600 | 45 | 0 | 3 кандидата из списка фракции; меняет лидера; без эффекта |
| `Schism` | 8 | 1200 | 45 | 2 (`neutral`) | только `SchismProne`-фракции; `heretics` открывает запретные товары |
| `PirateRaid` | 24 | 300 | 25 | 0 (`repel`) | 3 варианта, подсказка кредитов, эффект |
| `Blockade` | 14 | 480 | 35 | 0 (`obey`) | `obey` блокирует торговлю (`BlocksTrade`), `smuggle`/`negotiate` — нет |
| `Tariff` | 20 | 360 | 30 | 0 (`pay`) | надбавка к пошлине и ценам |
| `GoldRush` | 18 | 720 | 35 | 2 (`ignore`) | выбирает один металл из `{12,13,14,15}`; эффект только на него |

Шаблоны заголовка/телеграфа содержат `{0}` — название фракции; тексты вариантов и исходов материализуются
инвариантно. Все варианты описаны данными: дельта репутации, дельта отношений со второй фракцией, подсказка
кредитов, надбавки к ценам/пошлине/миссии, `BlocksTrade`, `UnlocksForbidden`, длительность эффекта, товар эффекта
(−1 — все), индекс кандидата (для выборов).

### 6.2. Сиды и детерминизм

```
root = SeedHelper.Combine(worldSeed, SeedHelper.FromString("factions"), ContentVersion, RulesetVersion)
key  = PackSystem(galaxyIndex, systemIndex) = ((ulong)(uint)galaxyIndex << 32) | (uint)systemIndex
For(root, purpose, key, epoch, index):
    h = Mix(root ^ Mix((ulong)purpose + φ))
    h = Mix(h ^ Mix(key + φ))
    h = Mix(h ^ Mix(unchecked((ulong)epoch) + φ))
    h = Mix(h ^ Mix((ulong)(uint)index + φ))
    return h
φ = 0x9E3779B97F4A7C15, Mix — финализатор SplitMix64
```

`ContentVersion = 1`, `RulesetVersion = 1`. Назначения (`FactionSeedPurpose`): `Chance = 1`, `TypePick = 2`,
`FactionPick = 3`, `RivalPick = 4`, `EventId = 5`, `Candidate = 6`, `LeaderInit = 7`, `CommodityPick = 8`,
`EffectId = 9`. `epoch` — текущая секунда, `index` — счётчик событий `EventSequence`. Идентификаторы событий/эффектов
ненулевые. В коде модуля нет системных часов, глобального ГПСЧ, `Guid` и строковых хешей платформы.

### 6.3. Генерация (`TryGenerateEvent` / `AdvanceTo`)

`TryGenerateEvent(second, system, out instance)` (секунда меньше текущей трактуется как текущая):

1. Двигает часы (истекают окна выбора и эффекты), выравнивает `NextCheckSecond`.
2. Проверяет лимит активных событий (`MaxActiveEvents`), окно бюджета (`BudgetWindowSeconds`,
   `MaxEventsPerWindow`; при `now >= WindowStart + BudgetWindowSeconds` окно сбрасывается) и шанс
   `Permille(hash(Chance)) < EventChancePermille`.
3. Строит список доступных типов (не на кулдауне, есть подходящие фракции: для `Schism` — только `SchismProne`
   без активной схизмы; фракция не должна уже иметь активное событие того же типа) и взвешенно выбирает тип.
4. Детерминированно выбирает фракцию, вторую фракцию (`RivalFaction != Faction`) и `EventId`.
5. Добавляет событие в активные, записывает кулдаун типа, увеличивает `EventSequence` и `EventsInWindow`.

`AdvanceTo(target, system?)`:

- без `system` — просто двигает часы, разрешает истёкшие окна пассивным вариантом и удаляет истёкшие эффекты;
- с `system` — на каждой границе `NextCheckSecond` (шаг `EventCheckIntervalSeconds`) двигает часы и вызывает
  генерацию; за вызов выполняется не более `MaxEventChecksPerAdvance` проверок. При исчерпании бюджета
  `BudgetExhausted = true`, `CurrentSecond` остаётся на последней обработанной проверке; повторный вызов с той же
  целью продолжает с места остановки и даёт тот же итог, что и один большой прогон (проверено тестом).
- `Tick(deltaSeconds, system?)` — целочисленный алиас; `Advance(double, system?)` / `AdvanceSeconds` — floor с
  эпсилоном; неположительные/NaN/∞ — no-op.

### 6.4. Разрешение и таймаут

- `ResolveEventChoice(instance, choiceIndex, actorId?)` находит активное событие по `EventId`, проверяет окно
  (`CurrentSecond <= ChoiceExpiresSecond`) и индекс, затем применяет:
  - дельту репутации выбранного актора (клэмп −1000…+1000);
  - симметричную дельту отношений `Faction` ↔ `RivalFaction` (клэмп −1000…+1000);
  - для `Election` — смену лидера фракции на кандидата выбранного варианта и `LastLeaderChangeSecond`;
  - для остальных типов при `EffectDurationSeconds > 0` — `FactionPolicyEffect` на `[resolvedSecond; +duration)`
    с детерминированным `EffectId`; эффект **не** меняется мир напрямую.
- При истечении окна (`second > ChoiceExpiresSecond`, момент `ChoiceExpiresSecond + 1`) `AdvanceTo`/`TryGenerateEvent`
  автоматически разрешает событие пассивным вариантом `DefaultChoiceIndex` с `TimedOut = true`; исход попадает в
  `RecentOutcomes` (кольцо до 8) и в `FactionAdvanceResult.ResolvedOutcomes`.
- `FactionEventOutcome` содержит фактические дельты после клэмпа, новые значения, подсказку кредитов, актора,
  нового лидера (или `null`/`-1`), `PolicyEffectId`/`PolicyEffectExpiresSecond`.

---

## 7. Публичный API (кратко)

```csharp
// Каталог
FactionDefinition def = FactionCatalog.GetById(FactionId.OrderOfKeepers);
FactionRankInfo rank = FactionCatalog.GetRank(FactionId.OrderOfKeepers, 650);
int baseline = FactionCatalog.GetRelationBaseline(FactionId.OrderOfKeepers, FactionId.VoidSyndicate);
FactionEventDefinition strike = FactionCatalog.GetEventDefinition(FactionEventType.Strike);

// Создание/состояние
FactionState state = FactionSystem.CreateState(worldSeed, startSecond: 0);
FactionSystem system = FactionSystem.Create(worldSeed, new FactionConfig(), startSecond: 0);
FactionSystem wrapped = FactionSystem.FromState(state);

// Репутация/ранги/отношения
int rep = system.ApplyReputation(FactionId.OrderOfKeepers, 120, actorId: "clan:ash");
FactionRankInfo current = system.GetRank(FactionId.OrderOfKeepers, "clan:ash");
int relation = system.ApplyRelationChange(FactionId.OrderOfKeepers, FactionId.VoidSyndicate, 100);
FactionRelationStance stance = system.GetRelationStance(FactionId.OrderOfKeepers, FactionId.VoidSyndicate);

// Товарные/миссионные модификаторы-данные
FactionTradeModifiers mods = system.GetTradeModifiers(
    FactionId.OrderOfKeepers, commodityId: 16, actorId: "player", system: new FactionSystemKey(0, 12));
int buyPermille = system.GetPriceModifier(FactionId.OrderOfKeepers, 16, "player", new FactionSystemKey(0, 12));
int sellPermille = system.GetSellPriceModifier(FactionId.OrderOfKeepers, 16);
int missionPermille = system.GetMissionRewardModifier(FactionId.OrderOfKeepers, 16);

// События и время
bool created = system.TryGenerateEvent(60, new FactionSystemKey(0, 12), out FactionEventInstance? ev);
FactionAdvanceResult advanced = system.AdvanceTo(900, new FactionSystemKey(0, 12)); // или Tick(60, key)
if (ev is not null)
{
    FactionEventOutcome outcome = system.ResolveEventChoice(ev, choiceIndex: 0, actorId: "player");
}

// Снимок для UI
FactionSystemSnapshot snapshot = system.CaptureSnapshot(actorId: "player");

// Сохранение/восстановление
FactionSaveState save = system.CaptureSave();
string json = system.ToJson();          // == FactionSaveState.ToJson(save), == WriteState()
FactionSystem restored = FactionSystem.Restore(save, new FactionConfig());
FactionSystem fromJson = FactionSystem.ReadJson(json, new FactionConfig());
```

`FactionSystemSnapshot` содержит: `WorldSeed`, `CurrentSecond`, `ActorId`, счётчики (`EventSequence`,
`EventsInWindow`, `WindowStartSecond`, `NextCheckSecond`, `ActiveEventCount`, `ActiveEffectCount`), списки
`Factions` (`FactionView`: лор, цвета, лидер, репутация/титул, ниши, кампании, флаг схизмы), `Relations`
(15 пар `Faction < Other` со значением и стойкой), `ActiveEvents` (`RemainingSeconds`, варианты), `ActiveEffects`
(`RemainingSeconds`, модификаторы) и `RecentOutcomes`. Все коллекции — независимые копии/только чтение.

---

## 8. Сохранение JSON

`FactionSaveState` (`CurrentSchemaVersion = 1`) содержит: версии контента/правил, `WorldSeed`, `CurrentSecond`,
`NextCheckSecond`, `WindowStartSecond`, `EventsInWindow`, `EventSequence`, `Relations` (36 int, симметричная
матрица), `Actors` (`ActorId` + 6 репутаций), `Politics` (6 записей: фракция, лидер, `LastLeaderChangeSecond`),
`Cooldowns`, `ActiveEvents` (ядро события без текстов/вариантов), `ActiveEffects`. Тексты событий и эффектов в JSON
не хранятся: при восстановлении они детерминированно пересобираются из каталога и сида.

Сериализация — `Newtonsoft.Json`, `Formatting.None`, `CultureInfo.InvariantCulture`, `NullValueHandling.Include`,
`TypeNameHandling.None`. `CaptureSave` сортирует акторов по ordinal, фракции/кулдауны — в порядке enum, поэтому
JSON байт-в-байт воспроизводим.

`FactionSystem.Restore(state, config?)` / `ReadJson(json, config?)`:

- проверяют схему, совпадение версий контента/правил с конфигурацией, неотрицательность времени/счётчиков,
  `EventsInWindow <= MaxEventsPerWindow` и `<= EventSequence`, `WindowStartSecond <= CurrentSecond`,
  `NextCheckSecond >= CurrentSecond`;
- валидируют размер/диапазон/симметрию/диагональ матрицы отношений; акторов (наличие `player`, уникальность,
  длина id, 6 значений в диапазоне, лимит 128); политику (6 уникальных фракций, лидер из кандидатов, имя совпадает,
  время смены в диапазоне); кулдауны (известный тип, уникальность, время не в будущем); активные события
  (лимит конфигурации, ненулевой уникальный id, валидные фракции/система, границы окна по каталогу,
  не истекло, `Schism` только для склонной фракции); активные эффекты (лимит 256, уникальный id, источник,
  не `Election`, товар −1…16, не истёк, границы permille, подпись);
- битый JSON/`null`/неизвестная версия/нарушение любого инварианта → `InvalidDataException` (или
  `ArgumentNullException` для `null`-аргумента) **до** создания состояния, без частичного применения;
- round-trip сохраняет байт-в-байт JSON и дальнейшее поведение (`save → load → advance`).

---

## 9. Примеры

### 9.1. Репутация, титул и ниша

```csharp
var system = FactionSystem.Create(0x51A7UL);
system.ApplyReputation(FactionId.OrderOfKeepers, 1000);
FactionRankInfo rank = system.GetRank(FactionId.OrderOfKeepers);
// rank.Tier == Honored, rank.Title == "Хранитель Печати"

FactionTradeModifiers relics = system.GetTradeModifiers(FactionId.OrderOfKeepers, commodityId: 16);
// relics.IsFavorite == true, Available == true,
// BuyPricePermille == 740 (1000 − 200 − 60), SellPricePermille == 1240, MissionRewardPermille == 1200

system.ApplyReputation(FactionId.OrderOfKeepers, -2000);
FactionTradeModifiers bannedPc = system.GetTradeModifiers(FactionId.OrderOfKeepers, commodityId: 7);
// bannedPc.Available == false, IsForbidden == true
```

### 9.2. Событие «схизма» открывает запретные товары

```csharp
var system = FactionSystem.Create(worldSeed);
var key = new FactionSystemKey(0, 12);
if (system.TryGenerateEvent(0, key, out FactionEventInstance? ev)
    && ev is { Type: FactionEventType.Schism })
{
    int hereticIndex = 0;
    for (int i = 0; i < ev.Choices.Count; i++)
    {
        if (ev.Choices[i].Id == "heretics") hereticIndex = i;
    }

    FactionEventOutcome outcome = system.ResolveEventChoice(ev, hereticIndex);
    FactionTradeModifiers pc = system.GetTradeModifiers(ev.Faction, commodityId: 7, system: key);
    // pc.Available == true, pc.IsForbidden == true, pc.ForbiddenUnlocked == true
    system.AdvanceTo(outcome.PolicyEffectExpiresSecond); // без system: эффект истекает без новых событий
    FactionTradeModifiers after = system.GetTradeModifiers(ev.Faction, commodityId: 7, system: key);
    // after.Available == false
}
```

### 9.3. Бюджетный прогон

```csharp
var bounded = new FactionConfig { MaxEventChecksPerAdvance = 1, EventChancePermille = 1000 };
var system = FactionSystem.Create(worldSeed, bounded);
FactionAdvanceResult r = system.AdvanceTo(1800, new FactionSystemKey(0, 12));
while (r.BudgetExhausted || r.CurrentSecond < 1800)
{
    r = system.AdvanceTo(1800, new FactionSystemKey(0, 12));
}
// Итог совпадает с одним вызовом с большим бюджетом проверок.
```

---

## 10. Тесты и проверки

Новые unit-тесты (headless, xUnit, без Godot/сети/системных часов):

- `FactionCatalogTests`: 6 фракций с лором/цветами/нишами/рангами/кампаниями/поведением; симметрия и пороги
  отношений; ступени/титулы/клэмпы рангов; валидность 7 шаблонов событий; детерминизм и независимость сидов.
- `FactionReputationTests`: стартовые значения и детерминированные лидеры; нормализация конфигурации; клэмпы
  репутации, разделение акторов игрок/кланы, создание нового актора; ранги/титулы; симметричные отношения и
  валидация; формулы покупки/продажи/миссии/ниши/пошлины/доступности; активные эффекты (блокада, схизма,
  золотая лихорадка) и их истечение; ошибки аргументов/неактивных событий.
- `FactionPoliticsTests`: два одинаковых прогона дают идентичные логи событий/исходов/модификаторов/JSON (и
  различаются при другом сиде/системе); достижимость всех 7 типов событий; кулдауны типов; бюджет проверок за
  вызов с тем же итогом, что один большой прогон; окно бюджета событий и сброс; лимит активных событий и
  автотаймаут; применение репутации/отношений/эффекта при выборе и таймауте; выборы (лидер, исход-данные,
  пассивный кандидат); снимок — независимая копия; краевые случаи `Advance/Tick`.
- `FactionSaveTests`: байт-идентичный JSON round-trip (CaptureSave/Restore/ToJson/ReadJson) и полное восстановление
  состояния; продолжение `save → load → advance` идентично; битый JSON/null/пустые строки; десятки вариантов
  повреждённых данных (версии, счётчики, матрица отношений, акторы, политика, кулдауны, активные события и
  эффекты, лимиты) отклоняются `InvalidDataException`; культуронезависимость JSON (ru-RU/en-US/invariant);
  статическая проверка новых исходников на отсутствие системных часов/ГПСЧ/`Guid`/строковых хешей.

Проверки на момент коммита:

- `dotnet build DarkSpace.sln -v q` — 0 предупреждений, 0 ошибок.
- `dotnet test tests/UnitTests/UnitTests.csproj` — все тесты пройдены (включая 45 новых `Faction*`).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — все тесты пройдены.

---

## 11. Ограничения, риски и следующие фазы

1. **Нет интеграции в игру.** `WorldSimulation`, `SimulationSnapshot`, golden, рынок, контракты, сеть, сейв v2 и UI
   не используют модуль; изменения ядра не затронуты.
2. **Кампании — каталог.** Типы/цели кампаний (`FactionCampaignDef`) пока только данные; прогресс, награды и
   мировые эффекты кампаний — следующая фаза.
3. **События привязаны к системе-ключу.** Генератор вызывается для переданного `FactionSystemKey`; связывание с
   реальными системами/станциями, картой влияния и новостями — следующая фаза.
4. **Модификаторы — данные.** `GetTradeModifiers`/`GetPriceModifier` не меняют `StationMarket`/цены; подключение к
   рынку/миссиям/снимку потребует отдельного флага и обновления golden.
5. **Таймаут применяется к игроку.** Автоматический пассивный исход при истечении окна меняет репутацию игрока
   (`"player"`) и отношения; для клановых/серверных акторов потребуется явная политика в интеграционной фазе.
6. **Лимиты сохранения.** Верхние границы акторов (128) и активных эффектов (256) защищают от повреждённых
   сохранений; при длинных сессиях интеграции лимиты стоит пересмотреть.
7. **Баланс.** Веса, шанс 350‰, длительности и надбавки подобраны для демонстрации причинно-следственных связей,
   а не для финальной экономики; параметры вынесены в каталог/`FactionConfig` и покрыты инвариантами.
8. **Производительность.** Основные аллокации — снимки и списки-копии; горячие циклы (`GetTradeModifiers`,
   генератор) используют массивы/списки без LINQ. Профилирование на больших мирах — после интеграции.
