# Dark Space — секретные системы: Phase 0 ядра

**Дата:** 2026-12-17
**Статус:** Phase 0 завершён (автономное детерминированное ядро + тесты + документ).
**Ветка:** `zz/secret-systems` (от `ed9ef75`, коммит не в `main`).
**Область:** `src/Core/Secrets/**`, namespace `DarkSpace.Core.Secrets`.
**Что НЕ менялось:** `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden-регрессия, UI,
сеть, `WorldDirector`, `LivingUniverse`, карта, миссии, `Rewards`, `Religion`, `CosmicEvents`, рынок,
орбиты, физика и существующие документы.

> Phase 0 — это **фундамент скрытых миров**, а не их присутствие в игре. Ядро умеет детерминированно
> описывать секретные системы, выдавать их адрес в иерархии мира, проверять условия входа,
> считать причины отказа, бросать лут и награды, оценивать последствия разрушения/терраформирования
> и сохранять прогресс в JSON. Карта, 3D, UI, миссии, снимок мира и сеть подключаются отдельными
> фазами, не ломая golden.

---

## 1. Цель и границы

Скрытые системы должны ощущаться как находка, а не как пункт меню:

- **«Солнечная система»** — Солнце, Земля, Луна, Меркурий…Нептун, Плутон и пояс астероидов;
  особые правила (что нельзя разрушать и терраформировать), уникальные ресурсы, артефакты,
  достижения «Явное предначертание» и «О человечество!», отношение рас и Храма.
- **«Рай» Архитектора** — храм, сады, врата, стражи-испытания входа, покой как механика,
  особые награды и лор, правила «не осквернять без последствий», связь с Храмом, «Тихим грузом»,
  сектантами и переводчиками.
- **Заготовки** будущих секретов: «Голос в центре галактики», «Кузня Архитектора»,
  «Хранилище семян», «Флот-призрак».

Границы Phase 0:

| Входит | Не входит (следующие фазы) |
|---|---|
| Каталог 6 секретных систем (2 полных + 4 заготовки) | 3D-сцены, шейдеры, звук, кинематика |
| Резервный адрес в иерархии мира (`CosmicEventAddress`, `UniverseNodeId`) | Материализация узлов в `UniverseMap` |
| Условия входа, отказы, одноразовость, кулдаун, читерский флаг | Реальная выдача предметов/лута в трюм |
| Скрытость по каналам (карта/сканер/таблицы/реестр) | Маркеры на карте и строка сканера в HUD |
| Слухи, направление, полоса дистанции | Новости, «инопланетные СМИ», доставка слухов |
| Детерминированный лут, награды, достижения | Регистрация достижений в `Rewards` |
| Правила разрушения/терраформинга и контракты последствий | Применение репутации, розыска и гнева религий в мире |
| JSON-состояние schema 1, клампы, битые данные | Снимок мира, golden, сеть, сейв `SaveGame` |
| 68 unit-тестов | Интеграционные и визуальные тесты |

---

## 2. Архитектура

```
DarkSpace.Core.Secrets                      (чистое ядро, без Godot)
├─ SecretEnums.cs            виды систем, условий, отказов, скрытости, тел, последствий,
│                            лута, событий, связей, доступности, статусы загрузки
├─ SecretSystemSeeds.cs      домен "secrets", SplitMix64-сиды, упаковка строк
├─ SecretSystemLocation.cs   резервный адрес в иерархии, слот 0..63, разбор NodeId
├─ SecretBodyDefinition.cs   тело: индекс, вид, защита, орбита, опасность, лор
├─ SecretLootDefinition.cs   находка: вид, цена, уникальность, тело-источник
├─ SecretRewardDefinition.cs награда: кредиты, предмет, достижение, координаты, лор
├─ SecretAchievementDefinition.cs достижение: id, название, описание, критерий
├─ SecretEventDefinition.cs  событие и миссия (одноразовость, тело, награда)
├─ SecretTieDefinition.cs    связь с миром и правило последствия
├─ SecretAccessRule.cs       условия входа (слухи/координаты/квест/предмет/ранг/чит)
├─ SecretAccessContext.cs    контекст игрока и решение о входе
├─ SecretAccessState.cs      прогресс по секрету: слухи, визиты, события, тела
├─ SecretAccessEvaluator.cs  stateless Evaluate()/IsOpen() с фиксированным порядком проверок
├─ SecretRewardResolver.cs   лут/награды + разрушение/терраформинг/осквернение
├─ SecretHints.cs            направление, полоса дистанции, слухи, раскрытие адреса
├─ SecretSystemText.cs       русские подписи и формат (InvariantCulture)
├─ SecretSystemDefinition.cs полное описание системы + Validate()
├─ SecretSystemCatalog.cs    каталог: solar-system, architect-paradise, 4 заготовки
└─ SecretSystemState.cs      JSON-состояние schema 1, DTO, клампы, TryLoad
```

Ключевые принципы:

- **Определение — данные.** Каталог неизменяем, порядок списков стабилен и влияет на лут.
- **Координаты — производная.** Слот секрета и мировой сид дают адрес; ничего не хранится.
- **Состояние — только прогресс.** Слухи, визиты, события, изменённые тела и достижения.
- **Ничего не применяется к миру.** Розыск, репутация и гнев религий — контракты, не эффекты.

---

## 3. Адрес в иерархии мира

```
Вселенная → Скопление → Местная группа → Галактика → Скрытый сектор 255 → Система 4032..4095
```

- `SecretSystemLocation.SecretSectorIndex = 255`, `SecretSystemIndexMin = 4032`,
  `MaxSystemIndex = 4095` — 64 слота, не пересекающиеся с обычной генерацией.
- `SecretSystemLocation.Resolve(root, slot)` детерминированно выбирает скопление, группу и
  галактику из хеша, а систему — из резерва `4032 + slot`.
- `ToAddress()` возвращает `CosmicEventAddress`, `SystemNodeId` совместим с `UniverseNodeId`
  (`u/c0/g0/x1/s4032`), `CanonicalId` добавляет `/sec255` и тело (`/b3`).
- `IsSecretAddress(address)` отличает секретный адрес от обычного.
- `TryFromNodeId(nodeId, out location)` собирает локацию из узла карты; вне резерва — отказ.
- `DistanceLyTo` и `DirectionFrom` считаются по позициям уровней: этого достаточно для слухов,
  сортировки и будущей карты. После интеграции координаты заменяются реальными позициями
  `UniverseNode.PositionLy` без изменения API.

---

## 4. Каталог

### 4.1. «Солнечная система» (`solar-system`, слот 0)

12 тел: Солнце (звезда), Меркурий, Венера, **Земля** (ключевое, священное), Луна, Марс,
пояс астероидов, Юпитер, Сатурн, Уран, Нептун, Плутон.

| Тело | Защита | Что значит |
|---|---|---|
| Солнце | нельзя разрушать, священно | разрушение = конец системы |
| Земля | нельзя разрушать/терраформировать, священно | ключевое тело достижений |
| Луна | нельзя разрушать | стоянки и плита с именами |
| Меркурий | нельзя терраформировать, последствия | древние ретрансляторы |
| Венера, Марс | последствия обоих видов | можно менять, но не бесплатно |
| Пояс астероидов | нельзя разрушать | контрабанда и наблюдатель |
| Юпитер, Сатурн | нельзя терраформировать, последствия | газовые гиганты |
| Уран, Нептун, Плутон | последствия / без защиты | дальние миры |

Лут: `solar-crown` (реликвия), `earth-seed` (артефакт), `lunar-salt`, `venus-glass`,
`martian-blueprint`, `belt-iron`. Награды: достижения, предметы, координаты «нити к Раю»,
кредиты и лор. События: «Возвращение домой», «Затмение над колыбелью», «Эхо в поясе».
Миссии: ступить на Землю, терраформировать Марс, разведка пояса.

Достижения:

| id | Название | Критерий |
|---|---|---|
| `secret-sol-manifest-destiny` | Явное предначертание | ступить на Землю |
| `secret-sol-oh-humanity` | О человечество! | терраформировать Марс |
| `secret-sol-keepers-oath` | Клятва хранителя | посетить все тела, ничего не разрушив |

### 4.2. «Рай» Архитектора (`architect-paradise`, слот 1)

7 тел: звезда «Тихий Свет», «Врата Покоя», «Храм Последнего Чертёжа», «Сад Первого Утра»,
«Хор Стражей», «Тихий Груз», «Архив Переводчиков». Вход: квест `quiet-cargo-pilgrimage`,
предмет `quiet-candle`, ранг 3; вход **одноразовый**, читерский флаг разрешён.
Лут: `quiet-cargo-relic`, `grace-tool`, `first-morning-seed`, `translator-key`, `guardian-lens`.
События: «Откровение Архитектора», «Испытание стражей», «Суд Храма», «Цветение сада».
Связи: Храм, «Тихий груз», сектанты, переводчики, религия, закон, Архитектор.

### 4.3. Заготовки

| id | Слот | Условие входа | Одноразовость |
|---|---|---|---|
| `galactic-core-voice` | 2 | координаты | да |
| `architect-forge` | 3 | предмет `forge-key` + ранг 5 | нет, кулдаун 1 сутки |
| `seed-vault` | 4 | 5 слухов + координаты | нет |
| `ghost-fleet` | 5 | 2 слуха | нет |

Заготовки проходят ту же валидацию: тела, лут, награды, события, миссии, связи и правила
разрушения/терраформирования должны существовать.

---

## 5. Доступ: условия, отказы, скрытость

### 5.1. Условия (`SecretAccessGateKind`)

| Условие | Данные | Где живёт |
|---|---|---|
| `Rumors` | `RequiredRumors` 1..9 | `SecretAccessState.RumorsHeard` |
| `Coordinates` | — | `SecretAccessState.CoordinatesKnown` |
| `Quest` | `RequiredQuestId` | состояние **или** `SecretAccessContext.CompletedQuests` |
| `Item` | `RequiredItemId` | `SecretAccessContext.InventoryItems` |
| `Rank` | `RequiredRank` 1..10 | `SecretAccessContext.Rank` |
| `CheatFlag` | `AllowCheatFlag` | `SecretAccessContext.CheatFlagEnabled` |

Все выставленные условия выполняются одновременно. Читерский флаг, если правило его разрешает,
открывает вход целиком и помечает решение `IsSandbox = true` — достижения при этом не выдаются
(это ответственность интеграции).

### 5.2. Порядок проверок и причины отказа

`SecretAccessEvaluator.Evaluate(definition, context, progress, clockSecond)`:

1. `InvalidRequest` — нет определения;
2. `SystemVanished` — система исчезла (даже песочница не спасает);
3. `AlreadyConsumed` — одноразовый вход израсходован (кроме песочницы);
4. `CooldownActive` — `clock − LastVisitSecond < CooldownSeconds`;
5. песочница → `Allow(..., isSandbox: true)`;
6. `CoordinatesUnknown` → `RumorsInsufficient` → `QuestIncomplete` → `ItemMissing` → `RankTooLow`;
7. иначе `Allow`.

Метод не бросает исключений на пустых данных и не меняет состояние: визит записывает мир через
`SecretAccessState.RecordVisit`.

### 5.3. Скрытость и одноразовость

- `SecretConcealment` (флаги `Map`/`Scanner`/`Charts`/`Registry`) — какие каналы не видят систему;
  у «Солнечной системы» и «Рая» скрыто всё.
- `SecretAvailability`: `Available → Altered` (изменённые тела) `→ Consumed` (одноразовый вход)
  или `Vanished` (навсегда).
- `SecretAccessState.TryConsumeEvent` гарантирует одноразовость событий; лимит 32 события.

---

## 6. Лут, награды, последствия

### 6.1. Сиды

```
root = SeedHelper.Combine(worldSeed, FNV("secrets"), ContentVersion, RulesetVersion)
hash = Mix(root ^ Mix(key + γ));  hash = Mix(hash ^ Mix(purpose + γ));
hash = Mix(hash ^ Mix(index + γ));  γ = 0x9E3779B97F4A7C15
```

`key = FNV(secretId)` для лута и слухов; `index` — комбинация тела и номера визита.
Домен отдельный, существующие миры и golden не сдвигаются.

### 6.2. Бросок лута

- Пул: находки тела + системные (`SourceBodyId == ""`).
- `picks = 1 + (rollHash >> 8) % 2`, ограничено размером пула.
- Порядок выбора — сортировка вставками по `(hash, index)`: стабильно и без ГПСЧ.
- Награды: все с `BodyIndex == bodyIndex` или `BodyIndex == -1`; достижения собираются в
  `AchievementIds`.
- `Credits = Σ(loot.MaxCount × loot.ValueCredits) + Σ(reward.Credits)`.

### 6.3. Правила вмешательства

`SecretConsequenceResolver.Destroy | Terraform | Desecrate`:

- `CannotDestroy` / `CannotTerraform` → `Allowed = false`, правила не применяются;
- `DestructionConsequence` / `TerraformConsequence` / `Sacred` → действие разрешено, применяются
  правила последствий (гнев Храма, розыск, враждебность рас, потеря лута, война, разрушение);
- нет флагов → действие разрешено без последствий.

`Magnitude` — условная сила 0..1000; суммарная сила в итоге клампится 0..10 000.

---

## 7. Состояние и JSON

`SecretSystemState` (schema 1) хранит версии, мировой сид, часы и прогресс по секретам:

```json
{
  "SchemaVersion": 1,
  "ContentVersion": 1,
  "RulesetVersion": 1,
  "WorldSeed": 197457255,
  "ClockSecond": 3700,
  "Secrets": [
    {
      "SecretId": "solar-system",
      "RumorsHeard": 3,
      "CoordinatesKnown": true,
      "QuestCompleted": false,
      "VisitCount": 2,
      "FirstVisitSecond": 1200,
      "LastVisitSecond": 3600,
      "Availability": 2,
      "ConsumedEventIds": ["solar-homecoming"],
      "AlteredBodyIndices": [],
      "DestroyedBodyIndices": [5],
      "AchievementIds": ["secret-sol-oh-humanity"]
    }
  ]
}
```

- `TryLoad` возвращает `Ok / Repaired / Empty / Corrupt`.
- `Clamped()` отбрасывает пустые id, дубликаты, битые записи и лишние элементы списков,
  клампит слухи (0..9), визиты, время и суммы, согласует `FirstVisitSecond ≤ LastVisitSecond`.
- Максимум 32 записи о секретах; 32 события, 16 тел и 16 достижений на секрет.
- Всё форматирование — `InvariantCulture`; `DateTime`, `Random`, `Guid`, `GetHashCode`,
  `Godot`, консоль, блокирующие вызовы и текущая культура запрещены (проверяется тестом).

---

## 8. API

```csharp
SecretSystemDefinition solar = SecretSystemCatalog.SolarSystem;
SecretSystemLocation where = solar.Location(worldSeed);
// u/c0/g0/x7/sec255/s4032, узел u/c0/g0/x7/s4032

var progress = new SecretAccessState(solar.Id);
progress.RevealCoordinates();
progress.RecordRumor(); progress.RecordRumor(); progress.RecordRumor();

SecretAccessDecision decision = SecretAccessEvaluator.Evaluate(
    solar, SecretAccessContext.Empty, progress, clockSecond);
// decision.Granted, decision.Refusal, decision.SatisfiedGates, decision.IsSandbox, decision.Reason

SecretRewardRoll roll = SecretRewardResolver.Roll(solar, bodyIndex: 3, worldSeed, visitIndex: 0);
// roll.Loot, roll.Rewards, roll.AchievementIds, roll.Credits, roll.RollHash

SecretConsequenceOutcome terraform = SecretConsequenceResolver.Terraform(solar, bodyIndex: 5);
// terraform.Allowed, terraform.Kinds, terraform.Rules, terraform.TotalMagnitude

IReadOnlyList<string> rumors = SecretHints.Rumors(solar, worldSeed, observerAddress, count: 5);
string? exact = SecretHints.RevealedAddress(solar, worldSeed, progress.CoordinatesKnown);

string json = SecretSystemState.ToJson(
    SecretSystemState.Create(worldSeed, clockSecond, new[] { progress }));
SecretSystemStateLoadStatus status = SecretSystemState.TryLoad(json, out SecretSystemState restored);
```

---

## 9. Тесты

68 unit-тестов в `tests/UnitTests/SecretSystem*Tests.cs`:

| Файл | Кейсов | Что проверяет |
|---|---:|---|
| `SecretSystemCatalogTests` | 10 | полнота, уникальность id/вида/слота, состав Солнечной системы и «Рая», достижения, доступ, заготовки |
| `SecretSystemAccessTests` | 15 | отказы по координатам/слухам/квесту/предмету/рангу, песочница, исчезновение, одноразовость, кулдаун, отсутствие мутаций |
| `SecretSystemLocationTests` | 9 | детерминизм, резервный диапазон, совместимость с `UniverseNodeId`, разбор узла, дистанция/направление |
| `SecretSystemRewardTests` | 11 | детерминизм, фильтр по телу, достижения, кредиты, разрушение/терраформинг/осквернение |
| `SecretSystemHintsTests` | 7 | направление по оси, полосы дистанции, стабильность слухов, скрытие адреса |
| `SecretSystemPersistenceTests` | 8 | round-trip, статусы загрузки, клампы, битые данные, переполнение, культура |
| `SecretSystemDeterminismTests` | 5 | сиды, проценты, стабильность координат/слухов/лута, формат |
| `SecretSystemForbiddenApiTests` | 3 | запрещённые API, InvariantCulture, изоляция от снимка мира |

Проверка:

```
dotnet build DarkSpace.sln -v q                              # 0 предупреждений / 0 ошибок
dotnet test tests/UnitTests/UnitTests.csproj                 # все тесты зелёные
dotnet test tests/IntegrationTests/IntegrationTests.csproj   # все тесты зелёные
```

---

## 10. Что НЕ входит в Phase 0

- **3D и визуал:** сцены систем, текстуры, шейдеры, небесные тела, стражи.
- **Карта:** реальные узлы `UniverseMap`, маркеры, фильтры, автопрокладка.
- **UI:** HUD, экран входа, журнал, сканер, строки отказов.
- **Миссии:** квестовые цепочки, триггеры, награды в мире.
- **Снимок мира:** `SimulationSnapshot`, digest, golden, replay.
- **Сеть:** `WorldMeta`, дельты, хост-авторитетность.
- **Мир:** репутация, розыск, гнев религий, население, экономика — только контракты.
- **Сохранения игры:** `SaveGame` не содержит `SecretSystemState`; есть только собственный JSON.
- **Награды:** достижения не зарегистрированы в `Rewards` и не выдаются автоматически.

---

## 11. План интеграции

1. **Карта (`UniverseMap`).** Материализовать узлы систем 4032..4095 при известных координатах;
   `SecretConcealment` управляет видимостью слоёв.
2. **Сканер и HUD.** `SecretSystemText` и `SecretHints` дают строки; `ApproachHint` — то, что
   видит пилот до раскрытия адреса.
3. **Слухи и новости.** `SecretHints.Rumor` → `NewsQueue`/слухи в баре; `RecordRumor` при
   доставке.
4. **Мир (`WorldDirector`).** `SecretAccessEvaluator` перед прыжком; `RecordVisit` при входе;
   `SecretConsequenceOutcome` → `IWorldEffectSink` (репутация, розыск, религия).
5. **Лут и награды.** `SecretRewardRoll` → выдача в трюм; уникальные находки учитываются в
   `SecretAccessState` и `Inventory`.
6. **Достижения.** `SecretAchievementDefinition` → `AchievementCatalog` с `IsSecret = true`,
   выдача через `RewardsSystem`; песочница достижений не даёт.
7. **Сеть.** Хост — владелец `SecretSystemState`; клиентам уходят дельты прогресса, а не каталог.
8. **Сейв.** `SecretSystemState` включается в отдельную секцию сейва приключения (не в
   `SimulationSnapshot`).

---

## 12. Риски и ограничения

- **Приближённые координаты.** До интеграции с картой дистанции условны: скопление/группа
  выводятся из хеша, а не из реальных позиций. Слухи и полосы дистанции стоит пересчитать после
  подключения `UniverseNode.PositionLy`.
- **Резервный диапазон.** Секреты занимают 64 системных индекса (4032..4095) и сектор 255; если
  генерация когда-нибудь начнёт использовать эти номера, потребуется новый резерв и сдвиг
  `ContentVersion`.
- **Каталог — правило мира.** Сейв хранит только прогресс; при несовпадении версий контента и
  правил прогресс может ссылаться на несуществующие тела. Интеграция должна проверять версии.
- **Уникальность лута не enforced.** `SecretRewardResolver` не помнит, что уже забрано; повторную
  выдачу отсекает `SecretAccessState.TryConsumeEvent`/`TryAlterBody` и слой мира.
- **Песочница и достижения.** Читерский флаг открывает вход, но не должен выдавать достижения;
  это ответственность интеграции, ядро лишь помечает `IsSandbox`.
- **Лор без локализации.** Русские строки каталога — контент для UI, не ресурсы локализации.
- **Нет физики.** Разрушение и терраформинг — контракты последствий; орбиты, атмосферы и
  население Phase 0 не меняются.

---

## 13. Лор-адаптация

- «Солнечная система» — не музей и не святыня в одном лице: Храм зовёт её реликвией, сектанты —
  ложью, пилоты — домом. Колыбель нельзя разрушить, но можно переделать соседний Марс и получить
  «О человечество!» — достижение, которое звучит как упрёк.
- «Рай» Архитектора — покой с правилами: вход по паломничеству, свече и рангу, стражи спрашивают
  не «кто ты», а «что ты оставишь». Осквернение храма и сада даёт анафему, охоту сектантов и
  войну — цена, которая делает награду осмысленной.
- Заготовки связаны с уже существующим лором: ядро галактики и сектанты, кузня и Архитектор,
  хранилище семян и переводчики, флот-призрак и потерянные экспедиции.
