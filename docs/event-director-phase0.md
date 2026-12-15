# Dark Space — EventDirector Phase 0: «Чернильница»

**Дата:** 2026-12-15
**Статус:** Phase 0 реализована изолированно в `src/Core/Events/**` (namespace `DarkSpace.Core.Events`); в `WorldSimulation`, `SimulationSnapshot`, golden, сеть, UI и `SaveGame` v1 **не интегрирована**.
**Основание:** `ROADMAP.md` (волна 1 «Чернильница»), `docs/events-disasters-story-ideas.md` (§5 «Режиссёр событий»), `AGENT.md`.
**Область изменений:** только новые файлы `src/Core/Events/*.cs`, `tests/UnitTests/Events*Tests.cs`, `docs/event-director-phase0.md`. Существующие файлы ядра, тестов, UI, сети и документов не изменялись.

---

## 1. Что реализовано

Phase 0 — автономный детерминированный каркас «режиссёра событий» без влияния на игру:

- каталог из **8 карт** «Чернильницы» с лором Dark Space, категориями (`Check`/`Breakdown`/`Market`/`Station`/`Weather`), редкостью, тяжестью, допустимыми локациями, окном реакции, кулдауном, весом и 3 вариантами выбора;
- безопасные последствия-данные `EventEffect` / `EventOutcome` (кредиты, топливо, сдвиг/порча груза, задержка, уведомление с текстом) — без прямых мутаций мира;
- `EventDirector`: детерминированная колода с взвешенным перемешиванием, исчерпанием и reshuffle, контекст локации/груза, кулдауны карт, тишина между событиями, лимит смены, лимит активных карт, запрет двух тяжёлых одновременно, защита от повтора подряд;
- API `EventDirector.Create` / `EventDirector.Configure`, `EventContext`, `TryDrawNext(context, out instance)`, `ResolveChoice(instance, choiceIndex)`, `ResolveTimeout(instance)`;
- состояние `EventDirectorSaveState` с JSON round-trip инвариантной культуры и строгой валидацией (для будущего сейва v2);
- **32 unit-теста** `tests/UnitTests/Events*Tests.cs`: детерминизм, достижимость всех 8 карт, редкость, кулдауны, лимит смены, reshuffle, выборы/таймаут/последствия, JSON round-trip и битые данные, культура, запрещённые API.

### Файлы

| Файл | Основные типы |
|---|---|
| `EventEnums.cs` | `EventCategory`, `EventRarity`, `EventSeverity`, `EventLocation`, `EventLocationMask`, `EventEffectKind` |
| `EventEffect.cs` | `EventEffect`, `EventEffectLimits`, `EventOutcome` |
| `EventCardDef.cs` | `EventCardDef`, `EventChoiceDef` |
| `EventCatalog.cs` | `EventCatalog` — 8 карт, стабильные id-константы, поиск по id |
| `EventContext.cs` | `EventContext` — локация, наличие груза, единицы груза |
| `EventSeeds.cs` | `EventSeeds`, `EventSeedPurpose` — stateless-сиды и SplitMix64-миксинг |
| `EventDirectorConfig.cs` | `EventDirectorConfig`, `EventDirectorOptions` |
| `EventInstance.cs` | `EventInstance` — активный экземпляр карты |
| `EventDirectorSaveState.cs` | `EventDirectorSaveState` + вложенные DTO, JSON invariant |
| `EventDirector.cs` | `EventDirector` — розыгрыш, колода, кулдауны, выборы, сохранение/восстановление |

---

## 2. Каталог карт «Чернильницы»

Локации: `Dock` — док станции, `Flight` — полёт, `Planet` — поверхность планеты, `Station` — станция вне дока.
Тяжесть: `Light` / `Medium` / `Heavy` (после `Heavy` действует `HeavySilenceSeconds`, одновременно — не более одной `Heavy`).
У каждой карты 3 варианта выбора; «пассивный» вариант (`Timeout`) применяется через `ResolveTimeout` после истечения окна.

| ID | Название | Категория | Редкость | Тяжесть | Локации | Груз | Вес | Окно, с | Кулдаун, с | Пассивный выбор |
|---|---|---|---|---|---|---:|---:|---:|---:|---|
| `S11.inspector` | Визит Инспектора | `Check` | `Uncommon` | `Medium` | `Dock`, `Station` | нет | 8 | 20 | 300 | `form` |
| `E04.fuel_sweat` | Топливная испарина | `Breakdown` | `Common` | `Light` | `Flight`, `Planet` | нет | 10 | 15 | 120 | `ignore` |
| `E09.cargo_shift` | Груз поехал | `Breakdown` | `Common` | `Light` | `Flight`, `Planet` | да | 10 | 15 | 120 | `drop` |
| `S08.bloodless_toll` | Бескровная пошлина | `Market` | `Uncommon` | `Medium` | `Flight` | нет | 8 | 15 | 240 | `call_patrol` |
| `S22.buffet_quarantine` | Карантин в буфете | `Station` | `Uncommon` | `Light` | `Dock`, `Station` | нет | 7 | 20 | 240 | `queue` |
| `E13.meteor_queue` | Метеоритная очередь | `Weather` | `Rare` | `Heavy` | `Flight`, `Planet` | нет | 6 | 18 | 300 | `wait` |
| `S03.docker_strike` | Забастовка грузчиков | `Station` | `Common` | `Light` | `Dock`, `Station` | нет | 9 | 20 | 180 | `support` |
| `R15.quiet_passenger` | Тихий пассажир | `Station` | `Rare` | `Light` | `Dock`, `Flight` | нет | 5 | 25 | 360 | `drop` |

### 2.1. Выборы и последствия

Формат: `id` — «текст выбора» → последствия (текст уведомления — в `Notice`-эффекте и `EventOutcome.SummaryText`).

- **`S11.inspector`** — «Инспектор не злой. Он просто получает удовольствие от правильных форм.»
  - `form` «Заполнить форму №3» → `Delay 15`;
  - `bribe` «Дать взятку» → `Credits −60`;
  - `confess` «Признаться во всём» → `Credits −35`, `Delay 10`.
- **`E04.fuel_sweat`** — «Бак не пуст. Он просто активно голосует за возвращение.»
  - `plug` «Заткнуть течь герметиком» → `Credits −30`, `Delay 10`;
  - `throttle` «Экономить тягу» → `Fuel −5`, `Delay 5`;
  - `ignore` «Лететь как есть» → `Fuel −9`.
- **`E09.cargo_shift`** — «Груз не летает — он падает с ускорением по вашему адресу.»
  - `secure` «Закрепить стропами» → `Delay 12`;
  - `drop` «Сбросить крайний контейнер» → `CargoShift 2`;
  - `brace` «Подставить плечо» → `Delay 6`, `Fuel −2`.
- **`S08.bloodless_toll`** — «Мы не грабим, мы собираем пожертвования на инфраструктуру.»
  - `pay` «Заплатить пошлину» → `Credits −80`;
  - `give_cargo` «Отдать часть груза» → `CargoShift 2`;
  - `call_patrol` «Вызвать патруль» → `Delay 20`, `Fuel −3`.
- **`S22.buffet_quarantine`** — «Диагноз: греховная эпидемия. Лечение: не читать Мануалы.»
  - `express_test` «Пройти экспресс-тест» → `Credits −45`;
  - `queue` «Встать в очередь» → `Delay 30`;
  - `break_quarantine` «Нарушить карантин» → `Credits −110`.
- **`E13.meteor_queue`** — «Это не дождь — это точечная проверка обшивки.»
  - `evade` «Уйти маневром» → `Fuel −4`;
  - `wait` «Переждать за планетой» → `Delay 15`;
  - `hold` «Держать курс» → `CargoShift 1`, `Fuel −2`, `Delay 5`.
- **`S03.docker_strike`** — «Доки стоят. Грузы, впрочем, тоже.»
  - `support` «Поддержать пикет» → `Delay 20`;
  - `cross` «Перейти линию» → `Credits −40`;
  - `hire_scab` «Нанять штрейкбрехера» → `Credits −30`, `Delay 5`.
- **`R15.quiet_passenger`** — «Дыхание вежливое, но с прейскурантом.»
  - `deliver` «Подвезти тихо» → `Credits +60`, `Delay 10`;
  - `handover` «Сдать охране» → `Credits +20`;
  - `drop` «Высадить в шлюз» → `Delay 5`.

### 2.2. Последствия-данные и лимиты

`EventEffect(EventEffectKind kind, int value, string? text)` клампит значения:

| Вид | Код | Диапазон значения |
|---|---|---:|
| `CreditsDelta` | `credits-delta` | −1000..+1000 |
| `FuelDelta` | `fuel-delta` | −100..+100 (в каталоге — только расход ≤ 0) |
| `CargoShift` | `cargo-shift` | 0..50 единиц |
| `DelaySeconds` | `delay-seconds` | 0..300 с |
| `Notice` | `notice` | значение 0, текст до 240 символов |

`EventOutcome` — immutable-запись: `InstanceId`, `CardId`, `ChoiceIndex`, `ChoiceId`, `ChoiceText`, `TimedOut`, `DrawnAtSecond`, `ResolvedAtSecond`, `Effects`, `SummaryText`, `Code` (`"<cardId>.<choiceId>"`) и суммы `CreditsDelta`, `FuelDelta`, `CargoShiftUnits`, `DelaySeconds`. Мир не мутируется: результат применяет интегратор следующей фазы (с клампингом по своим правилам, например не уводить кредиты/топливо/груз ниже нуля).

---

## 3. Детерминизм и формулы

### 3.1. Сиды (`EventSeeds`)

```
root = SeedHelper.Combine(worldSeed, FNV1a("events"), max(1, contentVersion), max(1, rulesetVersion))

For(root, runIndex, startTick, purpose, index):
    h0 = Mix(root ^ Mix(purpose + γ))
    h1 = Mix(h0 ^ Mix(max(0, runIndex) + γ))
    h2 = Mix(h1 ^ Mix(max(0, startTick) + γ))
    h3 = Mix(h2 ^ Mix(max(0, index) + γ))
    return h3

γ = 0x9E3779B97F4A7C15
Mix — финализатор SplitMix64 (как в ALifeSeeds.Mix)
DeckShuffle(root, run, startTick, shuffleNumber) = For(root, run, startTick, DeckShuffle=1, shuffleNumber)
```

- Первичное перемешивание: `shuffleNumber = 1`, `ReshuffleCount = 0`.
- Каждое reshuffle: `ReshuffleCount++`, `shuffleNumber = ReshuffleCount + 1`.
- `runIndex` и `startTick` входят и в сид, поэтому разные смены/старты дают разные колоды при одном `worldSeed`.
- Изменение формул/каталога требует увеличить `RulesetVersion` (и при необходимости `ContentVersion`); сохранение с другими версиями отклоняется.

### 3.2. Взвешенное перемешивание колоды

Вес карты: `EffectiveWeight(card) = card.Weight * RarityWeight(card.Rarity)` (целые `long`).

Колода строится детерминированным взвешенным выбором без возвращения (`DeterministicRandom(DeckShuffle(...))`):

```
remaining = все 8 карт каталога
пока remaining не пусто:
    total = Σ EffectiveWeight(card) по remaining
    roll  = random.NextUInt64() % total
    выбрать первую карту, чей накопленный вес > roll
    убрать её из remaining и добавить в колоду
```

Так редкость влияет на порядок (частые карты в среднем выше), но за полный проход колоды каждая карта выпадает ровно один раз. Веса редкости по умолчанию: `Common = 1000`, `Uncommon = 420`, `Rare = 140`.

### 3.3. Розыгрыш (`TryDrawNext`)

Проверки по порядку (при отказе возвращается `false`, `instance = null`, состояние и колода не меняются):

1. `ActiveInstances.Count < MaxActiveEvents`.
2. `DrawCount < MaxEventsPerShift` (лимит смены; `0` — тихая смена).
3. `now >= NextDrawAllowedSecond` (тишина).
4. `EventContext.LocationMask != None`; отрицательные `CargoUnits` нормализуются к 0.

Подходящая карта (`IsCardEligible`):

```
(card.Locations & context.LocationMask) != 0
&& (!card.RequiresCargo || context.HasCargo)
&& !(card.Severity == Heavy && есть активная Heavy-карта)
&& (карта ещё не играла || now >= lastPlayed[card] + card.CooldownSeconds)
```

Выбор из колоды:

1. Ищется первая подходящая карта в текущем порядке колоды; неподходящие карты (чужая локация, нет груза, кулдаун, тяжёлая при активной тяжёлой) остаются в колоде.
2. Если подходящих в колоде нет, но в каталоге есть хотя бы одна подходящая карта (`AnyCatalogCardEligible`) — выполняется reshuffle (все 8 карт возвращаются в колоду) и поиск повторяется. Если подходящих нет во всём каталоге (например, все на кулдауне/не тот контекст) — `false` без изменения колоды и `ReshuffleCount`.
3. Защита от повтора подряд: если выбранная карта совпадает с `LastDrawnCardId`, берётся следующая подходящая карта из колоды (если она есть).
4. Карта удаляется из колоды; `DrawCount++`; `LastDrawnCardId = card.Id`; `lastPlayed[card.Id] = now`; `PlayedCardIds.Add(card.Id)`.
5. `NextDrawAllowedSecond = now + max(MinGapSeconds, card.Severity == Heavy ? HeavySilenceSeconds : 0)`.
6. Создаётся `EventInstance` с `InstanceId = DrawCount`, `DrawnAtSecond = now`, `ExpiresAtSecond = now + card.DurationSeconds`, `Location = context.Location`; добавляется в `ActiveInstances`.

Кулдаун карты отсчитывается от момента розыгрыша. Окно выбора включительно: `[DrawnAtSecond; ExpiresAtSecond]`.

### 3.4. Выбор и таймаут (`ResolveChoice` / `ResolveTimeout`)

- `ResolveChoice(instance, choiceIndex)`:
  - `instance == null` → `ArgumentNullException`;
  - экземпляр не активен/уже разрешён → `InvalidOperationException`;
  - `choiceIndex` вне `0..Choices.Count-1` → `ArgumentOutOfRangeException`;
  - `now > ExpiresAtSecond` → `InvalidOperationException` (нужен `ResolveTimeout`);
  - иначе экземпляр убирается из активных, `OutcomeCount++`, возвращается `EventOutcome` с эффектами выбранного варианта; последние 8 исходов хранятся в `GetHistory()` (в сейв не входят).
- `ResolveTimeout(instance)`:
  - требует `now > ExpiresAtSecond` (иначе `InvalidOperationException`);
  - применяет `card.TimeoutChoiceIndex`, в исходе `TimedOut = true`;
  - повторное разрешение невозможно.

### 3.5. Настройки по умолчанию (`EventDirectorConfig`)

| Параметр | По умолчанию | Допустимый диапазон после `Normalize()` |
|---|---:|---|
| `ContentVersion` / `RulesetVersion` | 1 / 1 | ≥ 1 |
| `MaxEventsPerShift` | 6 | 0..256 |
| `MaxActiveEvents` | 1 | 1..4 |
| `MinGapSeconds` | 45 | 0..3600 |
| `HeavySilenceSeconds` | 90 | 0..3600 |
| `RarityWeightCommon` | 1000 | 1..100000 |
| `RarityWeightUncommon` | 420 | 1..100000 |
| `RarityWeightRare` | 140 | 1..100000 |

`Normalize()` вызывается в конструкторе и `Restore`; отрицательные/запредельные значения конфига клампятся, `runIndex < 0` и `startTick < 0` приводятся к 0.

### 3.6. Часы и защита от NaN/отрицательных значений

- Внутренние часы: `long _nowSeconds` (стартует с `startTickSeconds`); `AdvanceTo(target)` двигает только вперёд, `AdvanceSeconds(double)` квантует `floor(s + 1e-9)` и игнорирует `NaN`, `±Infinity`, `≤ 0` и значения `< 1`; переполнение клампится к `long.MaxValue`.
- Внешние часы: необязательный `Func<long> clock`; результат `< 0` приводится к 0; при заданных внешних часах `NowSeconds` читает их, а внутренние часы остаются сохраняемым значением (`CaptureSave().ClockSeconds = NowSeconds`).
- Внутри `src/Core/Events` нет `DateTime.Now`/`DateTime.UtcNow`, `System.Random`, `Guid.NewGuid`, `string.GetHashCode`, `Godot`, `Console.WriteLine` (проверяется тестом).
- `EventContext` нормализует отрицательные `CargoUnits`; `EventEffect` клампит значения; неопределённая локация даёт `LocationMask.None` и отказ розыгрыша.

---

## 4. Публичный API (кратко)

```csharp
using DarkSpace.Core.Events;

var config = new EventDirectorConfig
{
    MaxEventsPerShift = 6,      // лимит событий за смену
    MaxActiveEvents = 1,        // один кризис за раз
    MinGapSeconds = 45,         // тишина между событиями
    HeavySilenceSeconds = 90,   // тишина после тяжёлой карты
    RarityWeightCommon = 1000,
    RarityWeightUncommon = 420,
    RarityWeightRare = 140,
};

// Создание (внутренние часы) или через Configure с внешними часами/сидом.
EventDirector director = EventDirector.Create(
    worldSeed: 0x51A7UL,
    runIndex: 3,
    startTickSeconds: 0,
    config: config);

long now = 100;
EventDirector withClock = EventDirector.Configure(new EventDirectorOptions
{
    WorldSeed = 0x51A7UL,
    RunIndex = 3,
    StartTickSeconds = 0,
    Config = config,
    Clock = () => now,
});

EventContext context = EventContext.At(EventLocation.Flight, hasCargo: true, cargoUnits: 12);
director.AdvanceTo(100);
if (director.TryDrawNext(context, out EventInstance? instance) && instance is not null)
{
    // instance: CardId, Title, Category, Rarity, Severity, Location,
    //           DrawnAtSecond, ExpiresAtSecond, TelegraphText, Choices
    EventOutcome outcome = director.ResolveChoice(instance, choiceIndex: 0);
    // outcome.Effects, outcome.SummaryText, outcome.CreditsDelta/FuelDelta/CargoShiftUnits/DelaySeconds,
    // outcome.Code, outcome.TimedOut — данные для интегратора, мир не мутируется.
}

// Если окно истекло (now > instance.ExpiresAtSecond):
// EventOutcome timeoutOutcome = director.ResolveTimeout(instance); // TimedOut = true, пассивный выбор

// Сохранение/восстановление (без подключения к SaveGame v1):
string json = director.WriteState();                    // = EventDirectorSaveState.ToJson(director.CaptureSave())
EventDirector restored = EventDirector.ReadState(json, config);
// или:
EventDirectorSaveState state = director.CaptureSave();
EventDirector restored2 = EventDirector.Restore(state, config, clock: () => now);
```

Свойства-наблюдатели: `Config`, `WorldSeed`, `RunIndex`, `StartTickSeconds`, `EventSeed`, `NowSeconds`, `DeckRemaining`, `DrawCount`, `OutcomeCount`, `ReshuffleCount`, `LastDrawnCardId`, `NextDrawAllowedSecond`, `ActiveInstances`, `GetDeck()`, `GetPlayedCardIds()`, `GetHistory()`.

Каталог: `EventCatalog.All`, `EventCatalog.Count`, `EventCatalog.GetById(id)`, `EventCatalog.FindById(id)`, константы `InspectorId`, `FuelSweatId`, `CargoShiftId`, `BloodlessTollId`, `BuffetQuarantineId`, `MeteorQueueId`, `DockerStrikeId`, `QuietPassengerId`.

---

## 5. Сохранение Phase 0

`EventDirectorSaveState` (SchemaVersion = 1, JSON `Formatting.None`, `CultureInfo.InvariantCulture`, `TypeNameHandling.None`):

- `SchemaVersion`, `ContentVersion`, `RulesetVersion`, `WorldSeed`, `RunIndex`, `StartTickSeconds`, `ClockSeconds`;
- `ReshuffleCount`, `DrawCount`, `OutcomeCount`, `LastDrawnCardId`, `NextDrawAllowedSecond`;
- `Deck` — оставшиеся карты в порядке очереди; `PlayedCardIds` — разыгранные карты по порядку; `Cooldowns` (`CardId`, `LastPlayedSecond`); `ActiveEvents` (`InstanceId`, `CardId`, `Location`, `DrawnAtSecond`, `ExpiresAtSecond`).

`CaptureSave`/`WriteState`/`ReadState`/`Restore`:

- `WriteState` детерминирован: одинаковое состояние даёт одинаковую строку (кулдауны сериализуются в порядке каталога).
- Round-trip сохраняет продолжение: следующие розыгрыши, исходы, таймауты и итоговый JSON совпадают; активное событие после восстановления разрешается тем же выбором/таймаутом.
- `ReadState`/`Restore` бросают `ArgumentNullException` на `null` и `InvalidDataException` на пустой/битый JSON, `null`-корень, несовпадение схемы/версий контента/правил, отрицательные счётчики/время, несоответствие `DrawCount`/`PlayedCardIds`/`LastDrawnCardId`, неизвестные/повторяющиеся карты в колоде/журнале/кулдаунах, отсутствие кулдауна у разыгранной/активной карты, недопустимую локацию/границы/кулдаун активного события, двух активных тяжёлых карт, превышение лимитов конфигурации, неполную нетронутую колоду.
- В `SaveGame` v1 Phase 0 не встраивается; миграция v1→v2 — следующая фаза.

---

## 6. Что НЕ входит в Phase 0

- **Интеграция в тик:** `WorldSimulation.Advance` не вызывает `EventDirector`; таймер смены/тики, акты и бюджеты актов, роли, кооп-голосование и «телеграф → окно» сверх `DrawnAtSecond`/`ExpiresAtSecond` не реализованы.
- **Уведомления:** `EventOutcome.SummaryText`/`EventEffect.Notice` не превращаются в `SimulationNotice`; маппинг в ленту — следующая фаза.
- **Снимок и golden:** `SimulationSnapshot` (`v7`) и `SnapshotDigest` не изменялись; поля `EventState`/`ActiveEvent` в снимке `v8+` и ручное обновление golden — следующая фаза (в сценарии без событий hash не меняется).
- **Сеть:** нет `EventMsg`/`ResolveEventCommand`, хост-авторитарной синхронизации и late join/keyframe.
- **UI:** нет плашки 640×480, карточек, анимаций/звуков и журнала; наружу отдаются только данные (`EventInstance`, `EventOutcome`, `EventInstance.TelegraphText`).
- **Сейв v2:** `SaveGame.CurrentVersion` не менялся, миграция и подключение `EventDirectorSaveState` — следующая фаза.
- **Ресурсы мира:** директор не читает и не меняет кредиты/топливо/груз/корпус; нет проверок «нет топлива → не ставить утечку», «корпус > 50%» и т. п. — это ответственность интегратора/следующих фаз.
- **Контент волн 2–3:** бедствия «Течи» (реактор, кислород, гравитация, пожар, радиация), станционные события сверх 8 карт, редкие встречи, сюжетные арки, мутаторы/уставы и кооп-специфика не добавлялись.

---

## 7. Тесты и проверка

`tests/UnitTests/EventsCatalogTests.cs`:
- 8+ карт, уникальные id, обязательные карты («Инспектор», «Топливная испарина», «Груз поехал», «Бескровная пошлина») и 4 дополнительные;
- покрытие всех категорий/редкостей/тяжести/локаций, поиск по id и неизвестные id;
- валидность выборов, таймаутов, окна/кулдауна/веса и безопасных границ эффектов;
- клампинг `EventEffect` (кредиты/топливо/груз/задержка/текст);
- отсутствие запрещённых API в `src/Core/Events/*.cs` (`DateTime.Now`, `DateTime.UtcNow`, `System.Random`, `Guid.NewGuid`, `GetHashCode`, `Godot`, `Console.WriteLine` и др.).

`tests/UnitTests/EventsDirectorTests.cs`:
- `Create`/`Configure`, нормализация отрицательных параметров и конфига, `EventSeeds.Root`;
- одинаковый `(seed, runIndex, startTick)` + одинаковый контекст/время → одинаковые розыгрыши, исходы и JSON; разные seed/runIndex/startTick → разные колоды/сценарии;
- внутренние часы: `AdvanceTo`/`AdvanceSeconds`, NaN/±Infinity/отрицательные значения, детерминизм `AdvanceTo` vs `AdvanceSeconds`; инъецированные часы;
- контекст: фильтр по локации и грузу, недостижимость `E09.cargo_shift` без груза, достижимость всех 8 карт на наборе сидов, безопасность неизвестной локации/отрицательного контекста;
- колода: 5 подходящих Flight-карт без повторов, затем детерминированный reshuffle без немедленного повтора;
- кулдауны: блокировка до секунды кулдауна и разблокировка ровно на ней; инвариант кулдаунов на 16 сидах × 48 шагов с reshuffle;
- лимит смены (`MaxEventsPerShift`), лимит активных карт, тишина `MinGapSeconds`, тяжёлая карта (`HeavySilenceSeconds`, запрет второй тяжёлой при активной);
- веса редкости: на 128 сидах `Common > Uncommon > Rare` по первому месту, усиление веса редкости меняет порядок колоды;
- выборы: возврат эффектов из каталога, агрегаты, запрет неверного индекса/повторного выбора/null; `ResolveTimeout` для всех 8 карт (пассивный выбор, границы окна, `TimedOut`);
- культуронезависимость сценария/JSON (ru-RU/en-US/Invariant), ограничение истории 8 записями.

`tests/UnitTests/EventsSaveTests.cs`:
- round-trip с активным событием и продолжением: одинаковые розыгрыши/исходы/JSON, воспроизводимость с нуля;
- таймаут после восстановления, инъецированные часы, тихая смена с `MaxEventsPerShift = 0`, конфиг по умолчанию без явной передачи;
- битый/пустой JSON (`null`, `""`, `{not-json`, `"null"`, `"[]"`, `"{}"`);
- ~30 мутаций `EventDirectorSaveState` (версии, отрицательные времена/счётчики, null-списки, неизвестные/повторяющиеся карты, битые активные события, лишние активные события, отсутствующие кулдауны, неполная нетронутая колода);
- несовпадение версий контента/правил и успешное восстановление с совпадающими кастомными версиями.

**Результаты (2026-12-15):**

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений, 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj --filter "FullyQualifiedName~DarkSpace.Tests.Unit.Events"` — **32/32 пройдено** (~0.12 с).
- `dotnet test tests/UnitTests/UnitTests.csproj` — **1400/1400 пройдено** (~7 с).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **31/31 пройдено** (~1 с).
- `SimulationSnapshot`, `SnapshotDigest`, golden, `SaveGame` и существующие файлы не изменялись.

---

## 8. Как следующая фаза будет интегрироваться

1. **Флаг и владелец:** `WorldSimulation`/хост создаёт `EventDirector` при включённых событиях (по умолчанию выключено), сид — `EventSeed` от `(worldSeed, runIndex, startTick)`; клиенты только отображают и шлют выборы.
2. **Тик:** на подходящем шаге `WorldSimulation.Advance` формирует `EventContext` из состояния (локация, наличие груза) и вызывает `TryDrawNext`; при истечении окна — `ResolveTimeout`. Порядок вызовов одинаков на хосте/реплее → одинаковый `EventLog`/digest.
3. **Применение последствий:** `EventOutcome` → `WorldSimulation` (кредиты/топливо/груз/задержка) с собственными клампами и запретом отнимать заработанное/последние ресурсы; `SummaryText`/`Notice` → `SimulationNotice` (`Code = EventOutcome.Code`) и лента UI.
4. **Снимок v8+:** data-only `EventState` (активный `EventInstance`, бюджет/лимит, последние исходы) + ручное обновление golden; пустой сценарий без событий сохраняет прежний hash.
5. **Сеть:** `EventMsg`/`ResolveEventCommand` (reliable), проверка активности/индекса/окна на хосте, keyframe для late join с активной картой.
6. **Сейв v2:** `WorldState.Events = EventDirectorSaveState`; миграция v1→v2 с `Events = null` (выключено/чистая колода); `WriteState`/`ReadState` уже готовы как DTO-основа.
7. **UI:** плашка 640×480 «СОБЫТИЕ · Категория · таймер», 2 строки телеги и 2–3 кнопки выбора поверх `EventInstance`; полный текст и история — в журнале.
8. **Контент волны 2:** новые карты добавляются в каталог с теми же инвариантами (2–3 выбора, Notice, безопасные эффекты в лимитах); расширение каталога требует `ContentVersion++`/`RulesetVersion++` и обновления тест-ожиданий.
