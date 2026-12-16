# Dark Space — «Сигналы бедствия и встречи»: Phase 0 (детерминированное ядро)

**Дата:** 2026-12-16
**Статус:** Phase 0 реализована изолированно в `src/Core/Encounters/**` (namespace `DarkSpace.Core.Encounters`).
В `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden, сеть, UI и сейв `SaveGame` v1
**не интегрирована**; существующие файлы проекта не изменялись.
**Основание:** `ROADMAP.md` (волна 2, «Сигналы бедствия и встречи»), `SCENARIO.md`,
`docs/events-disasters-story-ideas.md`, `docs/event-director-phase0.md` и `docs/space-curiosities.md`
(образцы автономного детерминированного модуля Phase 0), `AGENT.md`.
**Область изменений:** только новые файлы `src/Core/Encounters/*.cs`,
`tests/UnitTests/Encounter*Tests.cs` и этот документ.

---

## 1. Что реализовано

Phase 0 — автономное детерминированное ядро сигналов бедствия и встреч без влияния на игру:

- каталог из **9 типов** встреч с лором Dark Space: корабль-призрак «Утренняя Звезда», SOS с
  повреждённого корабля, пропавший корабль/обломки, миграция фауны («косяк»), пилигримы «Прихода»,
  контрабандисты Синдиката Пустоты, патруль/инспекция Ордена Хранителей, торговый караван с буксиром
  и странный зонд;
- редкость (`Common`/`Uncommon`/`Rare`/`Legendary`), привязка в системе (`StarOrbit` — кеплерово
  движение вокруг звезды, `FixedPoint` — статичная точка, `PlanetBody` — статичное смещение от
  планеты-хозяина), радиус/сигнатура, кулдаун типа, время жизни, радиусы сигнала и взаимодействия;
- `EncounterGenerator.GenerateAt(worldSeed, galaxyIndex, systemIndex, tickSeconds, config)` —
  детерминированное порождение встреч слота от `(worldSeed, galaxyIndex, systemIndex, tick)`;
- `EncounterDirector` — состояние системы: слоты расписания, взвешенный выбор типа, кулдауны,
  лимит активных, минимальный интервал между появлениями, LOD/видимость, срок жизни;
- выбор игрока при сближении/сканировании: `EncounterChoice` (2–4 варианта типов
  `Scan`/`Investigate`/`Help`/`Retreat`/`Attack`/`Trade`) → `EncounterOutcome` как безопасные данные
  (кредиты, топливо, груз, репутация, урон корпусу, открытие/кодекс, уведомление, шутка), риск и
  награда зависят от сида экземпляра;
- `EncounterInstance`, `EncounterSnapshot` и `EncounterSaveState` с JSON round-trip, строгой
  валидацией и клампами;
- **48 unit-тестов** `tests/UnitTests/Encounter*Tests.cs`: детерминизм, достижимость всех 9 типов на
  наборе сидов, редкость, кулдауны, лимиты, выборы/исходы/клампы, геометрия и кеплерово движение,
  LOD, JSON round-trip и битые данные, культуронезависимость, запрещённые API.

### Файлы

| Файл | Основные типы |
|---|---|
| `EncounterEnums.cs` | `EncounterKind`, `EncounterRarity`, `EncounterFaction`, `EncounterAnchor`, `EncounterChoiceKind`, `EncounterEffectKind`, `EncounterLod` |
| `EncounterSeeds.cs` | `EncounterDomain`, `EncounterSeeds` (`Root`, `PackSystem`, `For`, `BasisPoints`, `Mix`) |
| `EncounterChoice.cs` | `EncounterChoice` — вариант выбора экземпляра |
| `EncounterEffect.cs` | `EncounterEffect`, `EncounterEffectLimits`, `EncounterOutcome` |
| `EncounterDefinitions.cs` | `EncounterOutcomeDef`, `EncounterChoiceDef`, `EncounterDefinition` |
| `EncounterCatalog.cs` | `EncounterCatalog` — 9 типов, стабильные id-константы, поиск по id |
| `EncounterDirectorConfig.cs` | `EncounterDirectorConfig`, `EncounterDirectorOptions` |
| `EncounterInstance.cs` | `EncounterInstance` — позиция/скорость/курс/LOD/снимок |
| `EncounterSnapshot.cs` | `EncounterSnapshot` — снимок + JSON round-trip |
| `EncounterSaveState.cs` | `EncounterSaveState` + вложенные DTO, JSON invariant |
| `EncounterGenerator.cs` | `EncounterGenerator` — stateless-порождение слота и размещение |
| `EncounterDirector.cs` | `EncounterDirector` — появление, кулдауны, выборы, таймауты, сохранение/восстановление |

---

## 2. Каталог встреч и сигналов (9 типов)

| Id | Название | Kind | Редкость | Фракция | Привязка | Вес | Кулдаун, с | Жизнь, с | Радиус, AU | Сигнал / сближение, AU | Сигнатура | Выборов |
|---|---|---|---|---|---|---:|---:|---:|---|---|---|---:|
| `morning_star_ghost` | Корабль-призрак «Утренняя Звезда» | `GhostShip` | Legendary | — | `StarOrbit` | 20 | 1800 | 240 | 0.0008…0.0025 | 5.5 / 1.6 | 72 | 4 |
| `distress_sos` | SOS с повреждённого корабля | `DistressSignal` | Common | — | `FixedPoint` | 90 | 180 | 120 | 0.0002…0.0008 | 4.0 / 1.2 | 55 | 3 |
| `missing_ship` | Пропавший корабль: обломки | `MissingShip` | Uncommon | — | `StarOrbit` | 55 | 300 | 180 | 0.0004…0.0015 | 4.5 / 1.3 | 35 | 3 |
| `fauna_migration` | Миграция фауны: косяк | `FaunaMigration` | Common | — | `StarOrbit` | 85 | 240 | 150 | 0.02…0.06 | 6.0 / 2.0 | 80 | 3 |
| `pilgrim_flotilla` | Пилигримы «Прихода» | `Pilgrims` | Uncommon | Pilgrims | `FixedPoint` | 50 | 300 | 180 | 0.0005…0.0018 | 4.0 / 1.5 | 45 | 3 |
| `syndicate_smugglers` | Контрабандисты Синдиката | `Smugglers` | Uncommon | Syndicate | `FixedPoint` | 55 | 300 | 150 | 0.0003…0.0012 | 3.5 / 1.2 | 40 | 4 |
| `order_patrol` | Патруль Ордена: инспекция | `Patrol` | Common | Order | `PlanetBody` | 80 | 240 | 150 | 0.0003…0.001 | 4.2 / 1.4 | 50 | 3 |
| `trade_caravan` | Торговый караван с буксиром | `Caravan` | Common | Syndicate | `FixedPoint` | 90 | 180 | 180 | 0.001…0.004 | 5.0 / 1.6 | 65 | 3 |
| `strange_probe` | Странный зонд | `StrangeProbe` | Rare | — | `StarOrbit` | 25 | 600 | 200 | 0.0002…0.0009 | 3.8 / 1.0 | 30 | 3 |

Все 9 типов имеют уникальные ASCII-слаги, разные `EncounterKind`, покрывают все 4 редкости,
3 привязки, 6 типов выбора и 8 видов последствий. У каждого выбора 1–3 взвешенных исхода; в каждом
исходе есть `Notice` с текстом; у части исходов есть `Joke` и `Discovery` (код открытия — ASCII-слаг).

### 2.1. Выборы, исходы и риск

Формат: `id` — «текст» (риск в базисных пунктах 0..10000) → исходы `id` вес: последствия.

- **`morning_star_ghost`** — «Лайнер „Утренняя Звезда“ дрейфует по орбите. На борту сервирован ужин, которому двести лет.»
  - `scan` «Просканировать обшивку» (1500): `clean` 85 → `Discovery morning_star_log`, `Joke`; `ghost_echo` 15 → `Fuel −3`, `Discovery morning_star_echo`.
  - `board` «Осмотреть салон» (3500): `vendomat` 65 → `Credits +120`, `Discovery morning_star_vendomat`, `Joke`; `cursed_cargo` 35 → `Cargo −2`, `Reputation Order −4`, `Joke`.
  - `help` «Помочь пассажирам» (4500): `relic` 45 → `Credits +60`, `Reputation Order +5`, `Discovery morning_star_relic`; `waiting` 55 → `Fuel −6`, `HullDamage 3`.
  - `retreat` «Уйти на соседнюю орбиту» (0): `leave` 100 → `Fuel −2`.
- **`distress_sos`** — «В эфире повторяется SOS. Голос просит топливо и обещает заплатить, когда „всё это закончится“.»
  - `help` «Ответить на SOS» (3000): `rewarded` 70 → `Credits +50`, `Reputation Order +8`, `Fuel −2`; `trap` 30 → `HullDamage 4`, `Fuel −5`, `Reputation FreeClans −3`.
  - `scan` «Сначала просканировать» (1000): `truth` 80 → `Discovery sos_transcript`, `Joke`; `static` 20 → `Fuel −2`.
  - `retreat` «Пройти мимо» (0): `pass` 100 → только `Notice`.
- **`missing_ship`** — «На орбите вращаются обломки пропавшего корабля. Чёрный ящик ещё подаёт голос.»
  - `investigate` «Осмотреть обломки» (2500): `salvage` 70 → `Cargo +2`, `Credits +30`, `Discovery missing_ship_manifest`; `hull` 30 → `HullDamage 4`, `Fuel −3`.
  - `scan` «Сканировать чёрный ящик» (1000): `record` 85 → `Discovery missing_ship_blackbox`, `Joke`; `silence` 15 → `Fuel −2`.
  - `retreat` «Отступить» (0): `leave` 100 → `Fuel −1`.
- **`fauna_migration`** — «Огромный косяк космических существ идёт по орбите. Их песня сбивает показания сканера.»
  - `investigate` «Пройти сквозь косяк» (4000): `song` 60 → `Cargo +1`, `Discovery fauna_song`, `Joke`; `collision` 40 → `HullDamage 6`, `Fuel −3`.
  - `scan` «Записать песню косяка» (1200): `echo` 80 → `Discovery fauna_migration_log`; `noise` 20 → `Fuel −2`.
  - `retreat` «Обойти стороной» (0): `detour` 100 → только `Notice`.
- **`pilgrim_flotilla`** — «Флотилия „Прихода“ просит благословения и топлива. Они уверяют, что путь недалёк.»
  - `help` «Поделиться топливом» (2000): `blessing` 60 → `Fuel −4`, `Reputation Pilgrims +12`, `Discovery pilgrim_blessing`; `siphon` 40 → `Fuel −7`, `Reputation Pilgrims −3`.
  - `trade` «Купить реликвию» (2500): `relic` 55 → `Credits −40`, `Cargo +1`, `Reputation Pilgrims +4`; `fake` 45 → `Credits −55`, `Joke`.
  - `retreat` «Попрощаться» (0): `wave` 100 → только `Notice`.
- **`syndicate_smugglers`** — «Корабль Синдиката Пустоты предлагает „логистическую сделку“ прямо на месте.»
  - `trade` «Купить контрабанду» (3500): `deal` 65 → `Credits −60`, `Cargo +3`, `Reputation Syndicate +5`; `counterfeit` 35 → `Credits −80`, `Reputation Syndicate −4`, `Joke`.
  - `scan` «Просканировать трюм» (1500): `manifest` 80 → `Discovery syndicate_manifest`; `jammed` 20 → `Fuel −3`.
  - `attack` «Потребовать пошлину» (5000): `loot` 45 → `Credits +90`, `Cargo +1`, `Reputation Syndicate −10`, `Reputation Order +6`; `return_fire` 55 → `HullDamage 9`, `Fuel −5`, `Reputation Syndicate −6`.
  - `retreat` «Уйти» (0): `leave` 100 → только `Notice`.
- **`order_patrol`** — «Патруль Ордена Хранителей требует остановиться для проверки трюма и помыслов.»
  - `investigate` «Пройти досмотр» (2000): `clean` 70 → `Credits −25`, `Reputation Order +5`; `fine` 30 → `Credits −60`, `Reputation Order −5`, `Joke`.
  - `help` «Пожертвовать на Мануалы» (1500): `seal` 60 → `Credits −40`, `Reputation Order +10`, `Discovery order_seal`; `suspicion` 40 → `Credits −40`, `Reputation Order −2`.
  - `retreat` «Уклониться от досмотра» (4500): `escape` 50 → `Fuel −4`, `Reputation Order −4`; `caught` 50 → `HullDamage 4`, `Fuel −3`, `Reputation Order −8`.
- **`trade_caravan`** — «Караван с буксиром предлагает обмен. Буксир просит не смотреть на его счётчик топлива.»
  - `trade` «Обменять груз» (1800): `bargain` 70 → `Credits −35`, `Cargo +2`, `Reputation Syndicate +4`; `overprice` 30 → `Credits −45`, `Cargo +1`.
  - `help` «Помочь буксиру» (3000): `tug_fixed` 60 → `Credits +35`, `Fuel −3`, `Reputation Syndicate +8`; `snap` 40 → `HullDamage 5`, `Fuel −3`, `Reputation Syndicate −2`.
  - `retreat` «Идти дальше» (0): `leave` 100 → только `Notice`.
- **`strange_probe`** — «Неизвестный зонд шлёт последовательность простых чисел и ждёт ответа.»
  - `scan` «Сканировать зонд» (1200): `telemetry` 80 → `Discovery probe_telemetry`; `feedback` 20 → `Fuel −3`, `HullDamage 2`.
  - `investigate` «Забрать зонд на борт» (3500): `core` 55 → `Credits +70`, `Discovery probe_core`, `Joke`; `defense` 45 → `HullDamage 8`, `Fuel −4`.
  - `retreat` «Не трогать» (0): `ignore` 100 → только `Notice`.

Тексты уведомлений/шуток и полное лорное описание каждого типа лежат в `EncounterCatalog`.

### 2.2. Последствия-данные и клампы

`EncounterEffect(EncounterEffectKind kind, int value, string? text = null, EncounterFaction faction = None)`
клампит значения:

| Вид | Код | Диапазон значения | Текст |
|---|---|---|---|
| `CreditsDelta` | `credits-delta` | −1000..+1000 | до 240 символов |
| `FuelDelta` | `fuel-delta` | −100..+100 | до 240 символов |
| `CargoDelta` | `cargo-delta` | −50..+50 | до 240 символов |
| `ReputationDelta` | `reputation-delta` | −100..+100 (фракция нормализуется) | до 240 символов |
| `HullDamage` | `hull-damage` | 0..100 (отрицательное → 0) | до 240 символов |
| `Discovery` | `discovery` | 0 | код открытия до 64 символов |
| `Notice` | `notice` | 0 | до 240 символов |
| `Joke` | `joke` | 0 | до 240 символов |

`EncounterOutcome` — неизменяемая запись: `InstanceId`, `TypeId`, `ChoiceIndex`, `ChoiceId`, `ChoiceKind`,
`ChoiceText`, `TimedOut`, `OutcomeId`, `SpawnedAtSecond`, `ResolvedAtSecond`, `Effects`, `SummaryText`
(первый `Notice`), `JokeText` (первый `Joke`), `DiscoveryCode` (первый `Discovery`), `Code`
(`"<typeId>.<choiceId>.<outcomeId>"`) и агрегаты `CreditsDelta`, `FuelDelta`, `CargoDeltaUnits`,
`ReputationDelta`, `HullDamage`, `HasDiscovery`, `HasJoke`. Мир не мутируется: результат применяет
интегратор следующей фазы со своими клампами (не уводить кредиты/топливо/груз ниже нуля и т. п.).

---

## 3. Детерминизм, формулы и геометрия

### 3.1. Сиды (`EncounterSeeds`)

```
root = SeedHelper.Combine(worldSeed, FNV1a("encounters"), max(1, contentVersion), max(1, rulesetVersion))
key  = ((ulong)(uint)galaxyIndex << 32) | (uint)systemIndex

For(root, domain, key, purpose, index):
    h = Mix(root ^ Mix(domain + φ))
    h = Mix(h ^ Mix(key + φ))
    h = Mix(h ^ Mix(purpose + φ))
    h = Mix(h ^ Mix(max(0, index) + φ))
    return h

φ = 0x9E3779B97F4A7C15, Mix — финализатор SplitMix64
```

Домены: `Schedule = 1`, `Placement = 2`, `Outcome = 3`, `Flavor = 4`. Назначения (`Purpose*`):
`SpawnRoll = 1`, `ExtraSpawn = 2`, `TypePick = 3`, `InstanceSeed = 4`, `Identity = 5`, `OutcomeRoll = 10`.
`EncounterSeeds.BasisPoints(hash) = hash % 10000`. `ContentVersion = 1`, `RulesetVersion = 1`.
Для кандидата `i` (0, 1, 2) в слоте используются назначения `Purpose* + 2*i`, поэтому слот с несколькими
кандидатами не смешивает их броски.

### 3.2. Порождение слота (`EncounterGenerator.GenerateAt`)

`slot = max(0, tickSeconds) / SpawnSlotSeconds`.

1. Бросок появления: `EncounterSeeds.For(root, Schedule, key, PurposeSpawnRoll, slot) % 10000 < SpawnChanceBasisPoints`.
   При `SpawnChanceBasisPoints = 0` или неудаче слот пуст.
2. Дополнительные кандидаты (`i = 1 .. MaxEncountersPerSlot − 1`): шанс `SpawnChance / (4·i)`,
   бросок `For(root, Schedule, key, PurposeExtraSpawn + 2·(i−1), slot)`; при неудаче цикл прерывается.
3. Выбор типа: `pickHash = For(root, Schedule, key, PurposeTypePick + 2·i, slot)`;
   вес `W(def) = def.Weight · RarityWeight(def.Rarity)`; сумма по типам, ещё не выбранным в этом слоте;
   `roll = pickHash % total`, выбирается первый тип, чей накопленный вес превышает `roll`.
   Веса редкости по умолчанию: `Common = 1000`, `Uncommon = 420`, `Rare = 140`, `Legendary = 40`.
4. `seed = For(root, Placement, key, PurposeInstanceSeed + 2·i, slot)`;
   `id = For(root, Placement, key, PurposeIdentity + 2·i, slot)` (нулевой хеш приводится к 1).
5. Экземпляр строится из `DeterministicRandom(seed)`: радиус
   `round(NextDouble(MinRadiusAu, MaxRadiusAu), 8)`, сигнатура
   `clamp(def.Signature + NextInt(−5, 6), 0, 100)`, фиксированный курс — единичный вектор из
   случайного угла в плоскости и малого z (−0.25..0.25).
6. Размещение по привязке:
   - **`StarOrbit`**: `inner = max(MinSpawnRadiusAu, MinOrbitAu(star)·1.05)`,
     `outer = min(max(inner + 0.5, MaxSpawnRadiusAu), ScaleModelV2.MaxOrbit)`;
     `a = round(inner..outer, 6)`, `e ∈ [0, 0.12)`, наклон `±0.18 рад`, `Ω`, `ω`, желаемая аномалия
     `M_desired ∈ [0, 2π)`; `T = Astro.OrbitalPeriod(μ★, a)`,
     `M0 = wrap(M_desired − 2π·tick/T)`; `OrbitData(BodyIndex: −1, a, e, i, Ω, ω, M0, T, seed)`.
     В момент появления позиция соответствует `M_desired` на орбите; далее — аналитический Кеплер
     `OrbitalMechanics.PositionAt/VelocityAt`.
   - **`FixedPoint`**: полярный радиус `D ∈ [MinSpawnRadiusAu, MaxSpawnRadiusAu]`, угол `[0, 2π)`,
     `z ∈ ±min(1.5, D·0.2)`; скорость нулевая, позиция постоянна.
   - **`PlanetBody`**: `HostBodyIndex = hash % PlanetCount`; локальное смещение в полярных
     координатах `0.4..2.6 AU`, `z ∈ ±0.3`; позиция — `hostBodyPosition + LocalOffsetAu`
     (скорость — скорость тела-хозяина).
7. `SpawnedAtSecond = tick`, `ExpiresAtSecond = tick + def.LifetimeSeconds` (с защитой от переполнения),
   `Choices` — копия выборов каталога с индексами, `TimeoutChoiceIndex` — пассивный выбор типа.

### 3.3. Директор (`EncounterDirector`)

`TrySpawn(out instance)` в текущую секунду `now` (внутренние часы или инъецированный `Clock`):

1. `ActiveEncounters.Count < MaxActiveEncounters`.
2. `now >= NextSpawnAllowedSecond` (минимальный интервал между появлениями).
3. `slot = now / SpawnSlotSeconds > LastProcessedSlot`; слот помечается обработанным, даже если встреча
   не появилась. При отказе по пунктам 1–2 слот не помечается.
4. Кандидаты слота (`EncounterGenerator.GenerateAtCore` с уже разрешёнными данными системы);
   пропускаются типы на кулдауне (`now < lastResolved[type] + def.CooldownSeconds`), уже активные типы
   и совпадающие активные `Id`. Первый подходящий кандидат добавляется в активные:
   `SpawnCount++`, `NextSpawnAllowedSecond = now + MinSpawnGapSeconds`.
5. Кулдаун типа отсчитывается от секунды разрешения (выбора или таймаута), а не от появления.

Выбор игрока и разрешение:

- `CanInteract(instance, choiceIndex, playerPositionAu)` — `false`, если встреча не активна или истекла;
  иначе проверяет дальность: для `Scan` и `Retreat` — `≤ SignalRadiusAu`, для
  `Investigate`/`Help`/`Attack`/`Trade` — `≤ InteractionRadiusAu`.
- `ResolveChoice(instance, choiceIndex, playerPositionAu)`:
  - `null` → `ArgumentNullException`; неактивная/уже разрешённая → `InvalidOperationException`;
    индекс вне `0..Choices.Count−1` или неконечная позиция → `ArgumentOutOfRangeException`;
  - `now > ExpiresAtSecond` → `InvalidOperationException` (нужен `ResolveTimeout`);
  - расстояние больше допустимого радиуса действия → `InvalidOperationException`;
  - иначе экземпляр убирается из активных, `OutcomeCount++`, `lastResolved[type] = now`,
    возвращается `EncounterOutcome`; последние 16 исходов — в `GetHistory()` (в сейв не входят).
- `ResolveTimeout(instance)` требует `now > ExpiresAtSecond`, применяет `TimeoutChoiceIndex`,
  ставит `TimedOut = true`.
- `ResolveExpired()` разрешает все активные встречи с `now > ExpiresAtSecond` пассивным выбором и
  возвращает их исходы в порядке появления.
- Окно жизни включительно: `[SpawnedAtSecond; ExpiresAtSecond]`.

Выбор исхода: `hash = For(instance.Seed, Outcome, instance.Id, PurposeOutcomeRoll, choiceIndex)`;
`roll = hash % Σ outcome.Weight`; берётся первый исход, чей накопленный вес превышает `roll`.
Исход зависит только от сида экземпляра, его id и индекса выбора — не от времени и культуры.

### 3.4. LOD и видимость

```
d = |PositionAt(now) − playerPositionAu|
d ≤ InteractionRadiusAu  → EncounterLod.Detailed  (доступны все выборы)
d ≤ SignalRadiusAu       → EncounterLod.Signal    (доступны Scan/Retreat)
иначе                    → EncounterLod.Dormant   (вне радиуса сигнала)
```

`EncounterInstance.ComputeLod(distanceAu)` — чистая функция; `EncounterDirector.GetLod` и
`DistanceTo` вычисляют позицию в текущую секунду (для `PlanetBody` — через лениво построенную
`StarSystemModel` из данных системы). `QueryVisible(playerPositionAu, scannerRadiusAu = 0)` возвращает
снимки активных неистёкших встреч в пределах `scannerRadiusAu` (0 — радиус сигнала каждой встречи).
`EncounterSnapshot` содержит вычисленные `PositionAu`, `Heading`, `DistanceAu`, `Lod`, `Expired` и
`Choices`; `EncounterLod` — уровень детализации, а не отдельная система стриминга: далёкие системы
в Phase 0 не тикаются (холодный LOD достигается stateless-вызовом `EncounterGenerator.GenerateAt`).

### 3.5. Настройки по умолчанию (`EncounterDirectorConfig.Normalize`)

| Параметр | По умолчанию | Диапазон после нормализации |
|---|---:|---|
| `ContentVersion` / `RulesetVersion` | 1 / 1 | ≥ 1 |
| `SpawnSlotSeconds` | 90 | 10..3600 |
| `SpawnChanceBasisPoints` | 3500 | 0..10000 |
| `MaxEncountersPerSlot` | 1 | 1..3 |
| `MaxActiveEncounters` | 3 | 1..8 |
| `MinSpawnGapSeconds` | 45 | 0..3600 |
| `RarityWeightCommon` | 1000 | 1..100000 |
| `RarityWeightUncommon` | 420 | 1..100000 |
| `RarityWeightRare` | 140 | 1..100000 |
| `RarityWeightLegendary` | 40 | 1..100000 |
| `MinSpawnRadiusAu` | 0.8 | 0.05..30 (нечисловое → 0.8) |
| `MaxSpawnRadiusAu` | 28.0 | 0.1..40 (нечисловое → 28); если ≤ min, поднимается до min + 0.5 |

`Normalize()` вызывается в конструкторе директора, генераторе и `Restore`. Часы: внутренние
`_nowSeconds` (`AdvanceTo`/`AdvanceSeconds`, как в `EventDirector`), либо внешний `Func<long>`.

---

## 4. Публичный API (кратко)

```csharp
using DarkSpace.Core.Encounters;

var config = new EncounterDirectorConfig
{
    SpawnSlotSeconds = 90,
    SpawnChanceBasisPoints = 3500,
    MaxActiveEncounters = 3,
    MinSpawnGapSeconds = 45,
};

// Stateless-порождение слота для любой системы (детерминировано от seed/галактики/системы/тика):
IReadOnlyList<EncounterInstance> slot = EncounterGenerator.GenerateAt(
    worldSeed: 0x51A7UL, galaxyIndex: 0, systemIndex: 1, tickSeconds: 270, config: config);

// Директор текущей системы:
EncounterDirector director = EncounterDirector.Create(
    worldSeed: 0x51A7UL, galaxyIndex: 0, systemIndex: 1,
    startTickSeconds: 0, config: config);

director.AdvanceTo(270);
if (director.TrySpawn(out EncounterInstance? instance) && instance is not null)
{
    // instance: Id, Seed, TypeId, Title, Kind, Rarity, Faction, Anchor, HostBodyIndex,
    //           Orbit/FixedPositionAu/LocalOffsetAu, RadiusAu, SignalRadiusAu, InteractionRadiusAu,
    //           Signature, TelegraphText, SpawnedAtSecond, ExpiresAtSecond, Choices
    IReadOnlyList<EncounterSnapshot> visible = director.QueryVisible(playerPositionAu: instance.PositionAt(270));
    Vector3D pos = director.Snapshot(instance, playerPositionAu: Vector3D.Zero).PositionAu;

    if (director.CanInteract(instance, choiceIndex: 0, playerPositionAu: pos))
    {
        EncounterOutcome outcome = director.ResolveChoice(instance, choiceIndex: 0, playerPositionAu: pos);
        // outcome.Effects, outcome.SummaryText, outcome.JokeText, outcome.DiscoveryCode,
        // outcome.CreditsDelta/FuelDelta/CargoDeltaUnits/ReputationDelta/HullDamage, outcome.Code
    }

    // Таймаут после истечения времени жизни (ResolveChoice тогда бросает InvalidOperationException):
    // EncounterOutcome timeout = director.ResolveTimeout(instance); // TimedOut = true
    // IReadOnlyList<EncounterOutcome> expired = director.ResolveExpired();
}

// Сохранение/восстановление (без подключения к SaveGame v1):
string json = director.WriteState(); // = EncounterSaveState.ToJson(director.CaptureSave())
EncounterDirector restored = EncounterDirector.ReadState(json, config);
// или: EncounterDirector.Restore(director.CaptureSave(), config, clock: () => now);

// Снимок экземпляра и его JSON:
EncounterSnapshot snapshot = instance.ToSnapshot(playerPositionAu: Vector3D.Zero, timeSeconds: 270, currentTick: 270);
string snapshotJson = snapshot.ToJson();
EncounterSnapshot copy = EncounterSnapshot.FromJson(snapshotJson);
```

Наблюдатели директора: `Config`, `WorldSeed`, `GalaxyIndex`, `SystemIndex`, `EncounterSeed`,
`NowSeconds`, `SpawnCount`, `OutcomeCount`, `LastProcessedSlot`, `NextSpawnAllowedSecond`,
`ActiveEncounters`, `GetHistory()`. Каталог: `EncounterCatalog.All`, `Count`, `ById`, `FindById(id)`,
`GetById(id)` и id-константы (`MorningStarGhostId`, `DistressSosId`, `MissingShipId`,
`FaunaMigrationId`, `PilgrimFlotillaId`, `SyndicateSmugglersId`, `OrderPatrolId`, `TradeCaravanId`,
`StrangeProbeId`). `EncounterInstance` умеет `PositionAt`, `VelocityAt`, `HeadingAt`, `DistanceTo`,
`ComputeLod`, `IsActiveAt`, `IsExpiredAt`, `ToSnapshot`, `ToInvariantString`.

---

## 5. Сохранение и снимки

`EncounterSaveState` (SchemaVersion = 1, JSON `Formatting.None`, `CultureInfo.InvariantCulture`,
`TypeNameHandling.None`):

- `SchemaVersion`, `ContentVersion`, `RulesetVersion`, `WorldSeed`, `GalaxyIndex`, `SystemIndex`;
- `ClockSeconds`, `LastProcessedSlot`, `NextSpawnAllowedSecond`, `SpawnCount`, `OutcomeCount`;
- `Cooldowns` (`TypeId`, `LastResolvedSecond`) — в порядке каталога;
- `ActiveEncounters` (`Id`, `Seed`, `TypeId`, `Anchor`, `HostBodyIndex`, `Orbit`, `FixedPositionX/Y/Z`,
  `LocalOffsetX/Y/Z`, `FixedHeadingX/Y/Z`, `RadiusAu`, `SignalRadiusAu`, `InteractionRadiusAu`,
  `Signature`, `SpawnedAtSecond`, `ExpiresAtSecond`).

`CaptureSave`/`WriteState`/`ReadState`/`Restore`:

- `WriteState` детерминирован: одинаковое состояние даёт одинаковую строку; активные встречи
  сохраняются в порядке появления, кулдауны — в порядке каталога.
- Round-trip сохраняет продолжение: восстановленный директор даёт те же появления, исходы и итоговый
  JSON; активная встреча после восстановления разрешается тем же выбором/таймаутом; привязки
  `StarOrbit`/`FixedPoint`/`PlanetBody` восстанавливаются полностью (включая орбиту и смещение).
- JSON `EncounterSnapshot` (плоский DTO внутри `EncounterSnapshot.cs`) хранит поля снимка и выборы,
  пишется в инвариантной культуре и проверяется при `FromJson`.
- `ReadState`/`EncounterSaveState.FromJson` бросают `ArgumentNullException` на `null` и
  `InvalidDataException` на пустой/битый JSON, `null`-корень, несовпадение схемы/версий контента/правил,
  отрицательные счётчики/время, некорректные слоты, неизвестные/повторяющиеся/null типы в кулдаунах и
  активных встречах, несовпадение привязки типу, битые орбиты (проверяются в том числе вызовом
  `OrbitalMechanics.PositionAt`), некорректные радиусы/сигнатуру/курс/временные границы, превышение
  лимитов активных, отсутствие обязательных списков, число кулдаунов больше числа исходов.
- `EncounterSnapshot.FromJson` бросает `ArgumentNullException` на `null` и `InvalidDataException` на
  пустой/битый JSON, неизвестный тип, пустые названия/телеграф, недопустимые индексы, неконечные
  координаты, некорректные радиусы/сигнатуру/расстояние/время/выборы.
- В `SaveGame` v1 Phase 0 не встраивается; миграция — следующая фаза.

---

## 6. Что НЕ входит в Phase 0

- **Интеграция в тик:** `WorldSimulation.Advance` не вызывает `EncounterDirector`; нет привязки к
  системным часам, переходам между системами, автонавигации и сканеру.
- **Мир и последствия:** `EncounterOutcome` не изменяет кредиты/топливо/груз/репутацию/корпус, не
  выдаёт предметы, не открывает кодекс и не добавляет записи в журнал/новости; маппинг в
  `SimulationNotice` и применение ресурсов — следующая фаза.
- **Снимок и golden:** `SimulationSnapshot`, `SnapshotDigest`, golden и `SaveGame` не изменялись;
  поля встреч в снимке — следующая фаза (в сценарии без встреч hash не меняется).
- **Сеть:** нет сетевых сообщений, хост-авторитарной синхронизации, late join/keyframe.
- **UI и отображение:** нет маркеров на сканере/карте, плашек, звуков, радио и журнала; наружу
  отдаются только данные (`EncounterInstance`, `EncounterSnapshot`, `EncounterChoice`, `EncounterOutcome`).
- **Сейв:** `SaveGame.CurrentVersion` не менялся; `EncounterSaveState` — готовая DTO-основа для
  будущей миграции.
- **Диковинки и другие модули:** `src/Core/Curiosities/**` не изменялся; связь «странного зонда» с
  диковинками ограничена лорным текстом и кодом открытия `probe_*`, без общих типов и зависимостей.
- **Контент следующих фаз:** фракционные ветки, повторяющиеся персонажи, цепочки встреч, кооп-выборы,
  бой и абордаж не добавлялись.

---

## 7. Тесты и проверка

`tests/UnitTests/EncounterCatalogTests.cs` (7):
- 9+ типов, уникальные ASCII-слаги, обязательные лорные типы («Утренняя Звезда», SOS, пропавший
  корабль, фауна, «Приход», Синдикат, Орден, караван, зонд);
- покрытие всех `EncounterKind`, `EncounterRarity`, `EncounterAnchor`, `EncounterChoiceKind`,
  `EncounterEffectKind`; валидность выборов/исходов/весов/риска/радиусов/времени жизни/кулдауна;
  наличие шуток и открытий; поиск по id и неизвестные id; клампы `EncounterEffect`; запрещённые API
  в `src/Core/Encounters/*.cs`.

`tests/UnitTests/EncounterGeneratorTests.cs` (18):
- `EncounterSeeds` (детерминизм и различимость), одинаковые входы → идентичные экземпляры, разные
  seed/система/тик → различия, достижимость всех 9 типов на наборе сидов, порядок редкостей на
  конфигурации по умолчанию, нулевой шанс, лимит и отсутствие дублей типов в слоте, соответствие
  метаданным каталога, отрицательный тик → 0, недопустимые индексы → исключение;
- геометрия `StarOrbit` (Кеплер, движение, радиус в пределах `a(1±e)`, курс), `FixedPoint`
  (статичность, нулевая скорость), `PlanetBody` (требуется позиция тела, смещение, скорость тела);
- LOD-границы, `ToSnapshot` (расстояние/LOD/истечение/позиция), JSON round-trip снимка и битые данные,
  требование позиции тела для снимка `PlanetBody`, нормализация конфига (включая NaN/∞).

`tests/UnitTests/EncounterDirectorTests.cs` (15):
- создание/валидация индексов, нормализация версий; часы `AdvanceTo`/`AdvanceSeconds` (дробные,
  NaN/∞, отрицательные, переполнение, внешние часы);
- детерминизм появления и разрешения, различия от seed, слот/лимит активных/минимальный интервал,
  кулдауны на длинном интервале, достижимость всех типов через директора на наборе сидов;
- соответствие выборов/исходов/агрегатов каталогу, детерминизм выбора исхода от сида;
  дальность по типу выбора (`Scan`/`Retreat` с радиуса сигнала, остальные — с радиуса взаимодействия),
  ошибки null/индекса/состояния/времени; таймаут, включительность границ окна, `ResolveExpired`;
- `QueryVisible`/`GetLod`/`DistanceTo`/`Snapshot`, чужая система, лимит истории (16), счётчики,
  культуронезависимость (ru-RU/en-US/Invariant).

`tests/UnitTests/EncounterSaveTests.cs` (8):
- round-trip с активными встречами, кулдаунами и продолжением (одинаковые появления/исходы/JSON);
- round-trip для всех трёх привязок, внешние часы, таймаут после восстановления, пользовательские
  версии контента/правил;
- битый/пустой JSON (`null`, `""`, `{not-json`, `"null"`, `"[]"`, `"{}"`);
- ~50 мутаций `EncounterSaveState` (версии, индексы, отрицательные времена/счётчики, слоты, null-списки,
  неизвестные/повторяющиеся/null кулдауны и активные встречи, привязки, орбиты, радиусы, сигнатура,
  курс, временные границы, лимит активных) и проверки правил для `StarOrbit`/`FixedPoint`/`PlanetBody`.

**Результаты (2026-12-16):**

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений, 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj --filter "FullyQualifiedName~DarkSpace.Tests.Unit.Encounter"` — **48/48 пройдено** (~0.1 с).
- `dotnet test tests/UnitTests/UnitTests.csproj` — **1647/1647 пройдено** (~8 с).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **33/33 пройдено** (~1 с).
- `SimulationSnapshot`, `SnapshotDigest`, golden, `SaveGame`, `src/Core/Curiosities`, UI и сеть не изменялись.

---

## 8. Как следующая фаза будет интегрироваться

1. **Флаг и владелец:** хост/`WorldSimulation` создаёт `EncounterDirector` для текущей системы при
   включённых встречах (по умолчанию выключено), конфиг и сид — от `(worldSeed, galaxyIndex, systemIndex)`.
2. **Тик:** на шаге симуляции `AdvanceTo(tick)` + `TrySpawn`; при истечении окна — `ResolveExpired` или
   `ResolveTimeout`; позиция игрока передаётся в `QueryVisible`/`CanInteract`/`ResolveChoice`.
3. **Применение последствий:** `EncounterOutcome` → кредиты/топливо/груз/репутация/корпус/кодекс с
   клампами интегратора; `SummaryText`/`JokeText`/`DiscoveryCode` → лента/журнал/кодекс.
4. **Снимок vNext:** data-only блок активных встреч и ближайших слотов + ручное обновление golden;
   пустой сценарий без встреч сохраняет прежний hash.
5. **Сеть:** сообщения появления/выбора/исхода (reliable), проверка активности/дальности/окна на хосте,
   keyframe для late join; `EncounterSaveState` уже покрывает активные экземпляры и кулдауны.
6. **Сейв:** миграция к `EncounterSaveState`; `WriteState`/`ReadState` готовы как DTO-основа.
7. **UI/сканер/карта:** маркеры по `EncounterSnapshot` (`PositionAu`, `Lod`, `Signature`, `SignalRadiusAu`),
   карточка встречи с 2–4 `EncounterChoice`, показ `RiskBasisPoints`, тексты телеграфа и исхода.
8. **Контент:** новые типы добавляются в `EncounterCatalog` с теми же инвариантами (2–4 выбора,
   1–3 исхода с `Notice`, безопасные эффекты в лимитах); изменение каталога требует
   `ContentVersion++`/`RulesetVersion++` и обновления тест-ожиданий.
