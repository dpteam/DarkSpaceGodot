# Dark Space — «БОЕВЫЕ ПИТОМЦЫ»: Phase 0 (детерминированное ядро)

**Дата:** 2026-12-16
**Статус:** Phase 0 реализована как автономный детерминированный модуль `src/Core/Pets/**`
(namespace `DarkSpace.Core.Pets`). В `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden,
UI/HUD, сеть, `SaveGame` и `CommandType`/`CommandCodec` **не интегрирована**; существующие файлы не менялись.
**Основание:** `ROADMAP.md` (идеи из GitHub issue #3, «Боевые питомцы («БОЕВЫЕ ПИТОМЦЫ»)»), `AGENT.md`,
`docs/combat-phase0.md`, `docs/encounters-phase0.md`, `docs/factions-phase0.md` и `src/Core/Npc/**`
(образцы автономных детерминированных модулей Phase 0).
**Область изменений:** только новые файлы `src/Core/Pets/*.cs`, `tests/UnitTests/CombatPet*Tests.cs`
(+ `CombatPetTestKit.cs`), этот документ.

---

## 1. Что реализовано

Phase 0 — автономное ядро сущностей-компаньонов, без влияния на игру и golden:

- **Класс сущности-компаньона** `PetDefinition`: ключ, английское имя, русское название, описание,
  архетип/роль, редкость, размер, процедурная внешность (`PetAppearance`), статы (`PetStats`),
  базовая атака и особая способность (`PetAbilityDefinition`), 1–3 черты характера (`PetTrait`),
  теги, «фишка» (`Quirk`) и 2–4 забавные реакции, эволюция (`EvolutionKey`/`EvolutionLevel`/`EvolvesFrom`).
- **Каталог пресетов** — **13 базовых видов** (включая обязательные **Decoy Cat**, **Ducky Dino**,
  **Croco Vile**, а также Ember Ferret, Static Moth, Moss Tortoise, Void Pup, Rust Penguin, Echo Owl,
  Sugar Slime, Cargo Crab, Mimic Gecko и обычного компаньона без боевой способности Nap Capybara)
  и **3 эволюционные формы** (Ducky Rex, Void Hound, Moss Elder). Всего 16 определений каталога.
- **Характер и нюансы:** 7 черт (`Lazy`, `Skittish`, `Aggressive`, `Grumpy`, `Playful`, `Gluttonous`,
  `Jealous`) влияют на скорость/дистанцию следования, порог бегства, урон, кулдаун, агрессию,
  привязанность, настроение, голод и игру. У каждого вида есть `Quirk` и реакции.
- **Потребности и рост:** голод, усталость, настроение, привязанность; уровни 1…10 от опыта,
  формулы масштабирования здоровья/силы, эволюция по достижении уровня (для 3 цепочек).
- **Поведение** `PetAiModel.Step(state, context, dt)`: следование с дистанцией, телепорт при отставании
  (> 18 м), упрощённый обход круглых препятствий (руление + жёсткое выталкивание), команды
  `Follow`/`Stay`/`Attack`/`Defend`/`Return`/`Play`/`Feed`/`Special`, выбор цели, автоатака и автоспособность,
  отвлечение (`Decoy`/`Taunt` переключает цели врагов), кулдауны, бегство и возврат при низком здоровье,
  реакции на характер/голод/усталость/ревность, эффекты через данные
  (`Damage`, `Shield`, `Heal`, `Slow`, `Fear`, `Mark`, `Taunt`).
- **Приручение/получение:** `PetAcquisitionGenerator.Roll(request)` детерминированно выводит
  предложение из `(worldSeed, источник, место, seed)`: 5 источников (`Egg`, `StrayFind`,
  `StationPurchase`, `MissionReward`, `Rescue`), веса редкостей, выбор базового вида, имя, сид экземпляра,
  цена покупки и описание. Эволюционные формы в выдачу не попадают.
- **Коллекция/сохранение:** `PetCollectionState` — 1 активный питомец + 8 мест в питомнике (максимум 9),
  приобретение, смена/снятие активного, удаление, опыт/уровни, эволюция, создание runtime-состояния,
  синхронизация потребностей, JSON camelCase/schemaVersion=1/catalogVersion=1 с клампами и отбрасыванием
  битых данных.
- **Unit-тесты:** 64 новых теста `tests/UnitTests/CombatPet*Tests.cs` (каталог, генерация/приручение,
  команды, AI, характер/потребности, эволюция, JSON/битые данные, запрещённые API).

### 1.1. Файлы модуля

| Файл | Основные типы |
|---|---|
| `PetEnums.cs` | `PetArchetype`, `PetRarity`, `PetSize`, `PetTrait`, `PetCommand`, `PetAiMode`, `PetEffectKind`, `PetEffectTarget`, `PetSourceKind`, `PetEventType`, `PetRejectReason`, `PetAcquireOutcome`, `PetEvolutionOutcome` |
| `PetSeeds.cs` | `PetSeedPurpose`, `PetSeeds` (`Root`, `For`, `Range`, `Mix`) — stateless-сиды SplitMix64 |
| `PetDefinition.cs` | `PetAppearance`, `PetStats`, `PetAbilityEffectDefinition`, `PetAbilityDefinition`, `PetDefinition` (+`Validate`, `HasTrait`, `HasTag`, `IsSlug`) |
| `PetCatalog.cs` | `PetSourceDefinition`, `PetCatalog` — 16 определений, 5 источников, пул имён, поиск/нормализация ключей |
| `PetProgression.cs` | `PetProgression` — уровни/опыт, `PowerScale`, `MaxHealthScale`, `MaxHealth`, `CanEvolve` |
| `PetRules.cs` | `PetRules` — константы и формулы поведения (дистанции, пороги, бонусы черт) |
| `PetModels.cs` | `PetEffect`, `PetEvent`, `PetCommandResult`, `PetThreat`, `PetObstacle`, `PetContext`, `PetStepResult` |
| `PetState.cs` | `PetState` — позиция/скорость/здоровье/кулдауны/потребности/режим/цель/приманка (+`Clone`, `Clamp`) |
| `PetAiModel.cs` | `PetAiModel` — `CreateState`, `Step`, `ApplyDamage`, `Heal` и внутренние правила AI |
| `PetAcquisition.cs` | `PetAcquisitionRequest`, `PetAcquisitionOffer`, `PetAcquisitionGenerator` |
| `PetCollectionState.cs` | `OwnedPet`, `PetExperienceResult`, `PetCollectionState` (+ JSON round-trip) |

---

## 2. Публичный API (кратко)

```csharp
using DarkSpace.Core.Data;
using DarkSpace.Core.Pets;

// Каталог и создание питомца
PetDefinition catDef = PetCatalog.Get(PetCatalog.DecoyCatId); // "decoy-cat"
PetState cat = PetAiModel.CreateState(catDef, level: 2, instanceSeed: 101UL, name: "Тень",
    position: new Vector3D(0, 0, 0));

// Шаг AI: хозяин, команда, угрозы и препятствия
var hostiles = new[] { new PetThreat(Id: 1, Position: new Vector3D(4, 0, 0)) };
var obstacles = new[] { new PetObstacle(Id: 1, Center: new Vector3D(2, 0, 0), Radius: 0.8) };
var context = new PetContext
{
    OwnerId = 7,
    OwnerPosition = new Vector3D(0, 0, 0),
    OwnerHealthFraction = 0.8,
    Command = PetCommand.Special, // Follow/Stay/Attack/Defend/Return/Play/Feed/Special
    CommandTargetId = 0,
    FoodAvailable = false,
    OtherPetsNearOwner = false,
    Hostiles = hostiles,
    Obstacles = obstacles,
};
PetStepResult step = PetAiModel.Step(cat, context, dt: 0.1);
// step.CommandResult, step.Effects (PetEffect), step.Events (PetEvent),
// step.DecoyActive / step.DecoyPosition / step.DecoyRemaining, step.TargetId, step.Mode

// Урон/лечение (броня учитывается в ApplyDamage)
double dealt = PetAiModel.ApplyDamage(cat, 25.0);
double healed = PetAiModel.Heal(cat, 10.0);

// Детерминированное получение
PetAcquisitionOffer offer = PetAcquisitionGenerator.Roll(
    new PetAcquisitionRequest(worldSeed: 0xDEADBEEFUL, PetSourceKind.Egg, "planet:kepler-3", seed: 42UL));

// Коллекция, прокачка, эволюция и JSON
var collection = new PetCollectionState();
PetAcquireOutcome outcome = collection.Acquire(offer); // 1 активный + 8 в питомнике
collection.TrySetActive(offer.InstanceSeed);
collection.AddExperience(offer.InstanceSeed, 350);
PetEvolutionOutcome evolution = collection.TryEvolve(offer.InstanceSeed);
PetState? active = collection.CreateActiveState();
collection.SyncNeeds(offer.InstanceSeed, active!);
string json = collection.ToJson();
PetCollectionState restored = PetCollectionState.FromJson(json);
bool ok = PetCollectionState.TryFromJson(json, out PetCollectionState? maybe);
```

Основные типы результата:

- `PetCommandResult(Accepted, Reason, Message)` — причина отказа `PetRejectReason`: `Downed`,
  `LowAffection`, `NoTarget`, `InvalidTarget`, `OutOfRange`, `NoSpecial`, `Cooldown`, `Exhausted`,
  `NoFood`, `TooTired`, `InvalidCommand`.
- `PetEffect(Kind, Target, TargetId, Amount, Duration, AbilityId, SourcePetId)` — данные для будущего боя;
  `TargetId`: `0` для `Self`, `OwnerId` для `Owner`, id угрозы для `Hostile`.
  Областные эффекты (`AllHostiles`) раскрываются в отдельные `Hostile`-эффекты по врагам в радиусе,
  отсортированным по `Id`.
- `PetStepResult(Tick, CommandResult, Effects, Events, DecoyActive, DecoyPosition, DecoyRemaining, TargetId, Mode)`.
- `PetEvent(Tick, Type, Message, TargetId, Amount, Duration, AbilityId)` — типы: `CommandAccepted/Rejected`,
  `ModeChanged`, `Teleported`, `BasicAttack`, `SpecialUsed`, `FleeTriggered/Ended`, `Returned`, `Fed`,
  `Played`, `DecoyStarted/Ended`.

---

## 3. Каталог пресетов

Все ключи — уникальные строчные ASCII-слаги; `PetCatalog.Find` нечувствителен к регистру и пробелам,
`Get` бросает `KeyNotFoundException`. Данные ниже — стартовый баланс Phase 0.

### 3.1. Базовые виды (13)

| Ключ | Имя | Архетип | Редкость | Размер | Черты | HP | Урон | Скор. | Дист. | Броня | КД атаки | КД спец. | Агр. | Особенность |
|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| `decoy-cat` | Decoy Cat | Decoy | Uncommon | Small | Playful, Skittish, Jealous | 58 | 5 | 4.8 | 1.8 | 0.05 | 0.90 | 12 | 8 | «Фантом-двойник»: Taunt всех врагов в радиусе 7 м на 5 с |
| `ducky-dino` | Ducky Dino | Brawler | Common | Tiny | Playful, Aggressive | 62 | 7 | 4.4 | 1.6 | 0.05 | 0.85 | 8 | 7 | «Таран-кряк»: урон 15 + Slow 25 % на 2 с; эволюция → `ducky-rex` (5 ур.) |
| `croco-vile` | Croco Vile | Brawler | Rare | Medium | Aggressive, Grumpy | 120 | 11 | 3.8 | 2.0 | 0.20 | 1.05 | 11 | 9 | «Смертельная хватка»: урон 20 цели + Fear всех врагов в радиусе 4.5 м на 3 с |
| `ember-ferret` | Ember Ferret | Scout | Uncommon | Small | Playful, Aggressive | 52 | 6 | 5.4 | 1.7 | 0.04 | 0.75 | 7 | 9 | «Огненный зигзаг»: урон 11 + Mark 15 % на 6 с |
| `static-moth` | Static Moth | Support | Uncommon | Tiny | Skittish, Playful | 46 | 4 | 5.0 | 4.2 | 0.03 | 0.80 | 9 | 8 | «Статическое поле»: Slow 40 % всех врагов в радиусе 4.5 м на 3 с |
| `moss-tortoise` | Moss Tortoise | Tank | Uncommon | Medium | Lazy, Grumpy | 180 | 6 | 2.2 | 1.8 | 0.45 | 1.40 | 14 | 6 | «Мшистый панцирь»: Shield хозяину 30 на 6 с; эволюция → `moss-elder` (5 ур.) |
| `void-pup` | Void Pup | Guardian | Common | Small | Aggressive, Playful | 80 | 7 | 4.9 | 1.7 | 0.10 | 0.90 | 10 | 9 | «Вой в пустоту»: Shield хозяину 12 на 5 с + Fear в радиусе 4 м на 2 с; эволюция → `void-hound` (5 ур.) |
| `rust-penguin` | Rust Penguin | Support | Common | Small | Lazy, Grumpy | 68 | 5 | 3.6 | 1.6 | 0.18 | 1.00 | 9 | 6 | «Морозный слайд»: Slow 35 % в радиусе 4 м на 2.5 с |
| `echo-owl` | Echo Owl | Scout | Legendary | Small | Skittish, Grumpy | 70 | 6 | 5.2 | 4.0 | 0.08 | 0.95 | 10 | 12 | «Эхолокация»: Mark 20 % всех врагов в радиусе 8 м на 8 с |
| `sugar-slime` | Sugar Slime | Healer | Uncommon | Tiny | Gluttonous, Playful, Jealous | 60 | 4 | 3.4 | 2.2 | 0.02 | 1.10 | 10 | 5 | «Сладкий сироп»: Heal хозяину 18 + Heal себе 12 |
| `cargo-crab` | Cargo Crab | Guardian | Common | Medium | Grumpy, Lazy | 110 | 6 | 3.2 | 1.8 | 0.35 | 1.20 | 12 | 7 | «Грузовой щит»: Shield хозяину 22 на 5 с |
| `mimic-gecko` | Mimic Gecko | Trickster | Rare | Tiny | Playful, Skittish, Jealous | 50 | 5 | 5.6 | 1.8 | 0.04 | 0.80 | 11 | 8 | «Иллюзорный двойник»: Taunt всех врагов в радиусе 5 м на 3.5 с |
| `nap-capybara` | Nap Capybara | Support | Common | Medium | Lazy, Grumpy, Gluttonous | 95 | 2 | 2.8 | 1.6 | 0.15 | 1.50 | 0 | 3 | Обычный компаньон без особой способности (тег `noncombat`) |

Базовая атака каждого вида — один эффект `Damage` по цели `Hostile`; её урон и дальность берутся из
`PetStats.Damage`/`PetStats.AttackRange`, а `AbilityId` — из `BasicAbility.Id`.

### 3.2. Эволюционные формы (3, `EvolvesFrom` задан)

| Ключ | Имя | Из | Архетип | Редкость | Размер | HP | Урон | Скор. | Дист. | Броня | КД атаки | КД спец. | Агр. | Способность |
|---|---|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| `ducky-rex` | Ducky Rex | `ducky-dino` (5 ур.) | Brawler | Rare | Medium | 130 | 15 | 4.2 | 2.2 | 0.18 | 0.95 | 8 | 10 | «Кряк-катастрофа»: урон 26 + Slow 30 % в радиусе 4 м на 2 с |
| `void-hound` | Void Hound | `void-pup` (5 ур.) | Guardian | Rare | Medium | 150 | 14 | 5.0 | 2.0 | 0.18 | 0.85 | 10 | 11 | «Гончая бездны»: Shield хозяину 24 на 5 с + Fear в радиусе 5 м на 2.5 с |
| `moss-elder` | Moss Elder | `moss-tortoise` (5 ур.) | Tank | Rare | Large | 320 | 10 | 2.0 | 2.2 | 0.55 | 1.60 | 14 | 7 | «Лесной бастион»: Shield хозяину 48 + Shield себе 40 на 7 с |

Архетипы покрыты все 8 (`Brawler`, `Guardian`, `Support`, `Scout`, `Decoy`, `Trickster`, `Tank`,
`Healer`), редкости — все 4, черты — все 7, эффекты — все 7 (`Damage`, `Shield`, `Heal`, `Slow`,
`Fear`, `Mark`, `Taunt`). Эволюционные формы не участвуют в выдаче из яиц/находок/наград.

### 3.3. Процедурная внешность

`PetAppearance` хранит `BodyKind`, `Pattern`, габариты (высота/длина/ширина, м), три цвета `#RRGGBB`
(`PrimaryHex`, `SecondaryHex`, `AccentHex`), `EyeSize`, `LegCount`, `SpikeCount`, `HasTail`, `HasWings`,
`SoundKey`. Валидация проверяет формат цветов (`PetAppearance.IsHexColor`) и диапазоны; конкретная
низкополигональная геометрия/звук — задача следующих фаз.

### 3.4. Источники получения (данные `PetSourceDefinition`)

Веса редкостей — в порядке `Common/Uncommon/Rare/Legendary` (0…1000):

| Источник | Название | Веса | Покупка | Описание |
|---|---|---|---:|---|
| `Egg` | Яйцо/кладка | 55 / 30 / 13 / 2 | нет | Найденная кладка |
| `StrayFind` | Находка/потеряшка | 60 / 27 / 11 / 2 | нет | Потерявшийся питомец |
| `StationPurchase` | Покупка на станции | 35 / 35 / 22 / 8 | да | Станционный питомник за кредиты |
| `MissionReward` | Награда за задание | 25 / 35 / 28 / 12 | нет | Награда за контракт |
| `Rescue` | Спасение | 40 / 33 / 20 / 7 | нет | Спасённый питомец |

Базовая цена покупки: Common 120, Uncommon 260, Rare 520, Legendary 1100 кредитов.
Итоговая цена: `((basePrice · (850 + roll)) + 500) / 1000`, где `roll = hash % 301` (то есть 0.85…1.15×).

---

## 4. Формулы AI и статов

### 4.1. Детерминизм и порядок шага

`PetAiModel.Step` не использует ГПСЧ вообще: все решения — чистые функции состояния, контекста и `dt`.
`dt` клампится в `0…0.5` (неконечный → 0); `Tick` — номер обработанного шага (инкремент в конце).
Порядок:

1. Клампы состояния (`PetState.Clamp`), проверка «без сознания» (команда отклоняется `Downed`, `Tick++`).
2. Уменьшение таймеров: кулдауны атаки/способности, бегство, приманка (истечение → событие `DecoyEnded`).
3. Команда (проверки → эффекты/события) + событие `CommandAccepted`/`CommandRejected`.
4. Поведение по режиму: следование/ожидание/возврат/бегство/атака/защита.
5. Потребности: голод, усталость, привязанность, настроение.
6. Финальные клампы, `Tick++`, сборка `PetStepResult`.

### 4.2. Движение, следование, препятствия

- Дистанция следования: `BaseFollowDistance(size)` = Tiny 1.2, Small 1.6, Medium 2.2, Large 2.8 м;
  `+0.6` м для `Lazy`. Движение к хозяину начинается при `distance > FollowDistance`, останавливается
  в пределах дистанции.
- Скорость: `MoveSpeed · (Lazy ? 0.90 : 1) · (Playful ? 1.08 : 1) · (Fatigue ≥ 80 ? 0.75 : 1) ·
  (Hunger ≥ 80 ? 0.90 : 1)`; при `distance > 8` м — `×1.25`; при бегстве — `×1.25`.
- Телепорт: если в `Follow`/`Return`/`Flee` расстояние до хозяина `> 18` м — питомец переносится на
  дистанцию следования по направлению от хозяина к текущей позиции (событие `Teleported`); для
  `Return`/`Flee` добавляется `Returned`/`FleeEnded` и переход в `Follow`.
- Препятствия (`PetObstacle`, вертикальные цилиндры в плоскости XZ): руление — радиальное отталкивание
  плюс тангенциальный обход в стороне, совпадающей с желаемым направлением; радиус упреждения
  `Radius + BodyRadius(0.35) + Clearance(0.6) + Lookahead(1.2)`. После шага выполняется жёсткое
  выталкивание из препятствия, поэтому питомец не может оказаться внутри `Radius + BodyRadius`.

### 4.3. Цели, атака и способности

- `Attack` (команда): при `CommandTargetId > 0` — конкретная живая угроза (иначе `InvalidTarget`);
  при `0` — ближайшая живая угроза в радиусе агрессии `AggroRange` (ничья по расстоянию решается
  меньшим `Id`; иначе `NoTarget`). Если цель потеряна — режим `Follow`.
- `Defend`: каждый шаг выбирается ближайшая к хозяину живая угроза в радиусе
  `AggroRange + 2` м; если угроз нет — питомец следует за хозяином. Радиус агрессии:
  `AggroRange · (Aggressive ? 1.25 : 1) · (Skittish ? 0.80 : 1)`.
- Движение в бою: к цели до `0.85 · AttackRange`, затем остановка и атака.
- Базовая атака: при `distance ≤ AttackRange` и `BasicCooldownRemaining ≤ 0`.
  Урон = `Damage · M`, где
  `M = PowerScale(level) · (1 + 0.15·Affection/100) · (0.90 + 0.20·Mood/100) ·
  (Hunger ≥ 80 ? 0.75 : 1) · (Fatigue ≥ 80 ? 0.85 : 1) · (Aggressive ? 1.15 : 1)`.
  Кулдаун = `AttackCooldown · (Aggressive ? 0.85 : 1) · (Fatigue ≥ 80 ? 1.25 : 1)` (минимум 0.05 с).
  Усталость `+2`.
- Особая способность (`Special`): проверки `NoSpecial` → `LowAffection` (`Affection < 20`) →
  `Cooldown` → `Exhausted` (`Fatigue ≥ 80`) → выбор цели (`NoTarget`/`OutOfRange`). Эффекты:
  `Damage` масштабируется `PowerScale(level) · M`, `Heal`/`Shield` — `PowerScale(level)`,
  `Slow`/`Fear`/`Mark`/`Taunt` передаются как есть. Кулдаун — `SpecialCooldownSeconds`, усталость `+5`.
  Для `Hostile`-эффектов берётся текущая цель (если жива и в `Range`), иначе ближайшая живая в `Range`;
  для `AllHostiles` — все живые враги в `Radius` от питомца (сортировка по `Id`).
  Наличие `Taunt` включает приманку: `DecoySecondsRemaining = max(Duration)`, события `DecoyStarted`,
  в результате — `DecoyActive`, `DecoyPosition`, `DecoyRemaining`.
- Автоспособность: в `Defend` — если есть живая угроза в радиусе защиты (и для лечения хозяина
  `OwnerHealthFraction < 0.99`); в `Attack` — только для способностей с эффектами по врагам.
  Если автоспособность не может найти цель/дальность — она молча пропускается (кулдаун не тратится).
- Команда `Attack` и `Special` при `Affection < 20` отклоняются с `LowAffection`.

### 4.4. Бегство и возврат

- Порог бегства: `0.25` от максимума здоровья, у `Skittish` — `0.40`. В режимах `Attack`/`Defend`
  при `HealthFraction ≤ threshold` и `FleeCooldownRemaining ≤ 0` питомец переходит в `Flee`
  (события `ModeChanged`, `FleeTriggered`), сбрасывает цель и бежит к хозяину со скоростью `×1.25`.
  Кулдаун повторного бегства — 12 с. По достижении дистанции следования — `Follow` (`FleeEnded`).
- `Return` — то же движение без инстинкта бегства; по достижении хозяина — `Follow` (`Returned`).
- `Play`: отклоняется `TooTired` при `Fatigue ≥ 85` или (`Lazy` и `Fatigue ≥ 50`). Настроение
  `+12` (`Playful ×1.5`, `Grumpy ×0.75`), привязанность `+5` (`Grumpy ×0.75`), усталость `+8`.
- `Feed`: без еды (`FoodAvailable = false`) — `NoFood`; иначе голод `−45` (кламп 0), настроение
  `+6` (`Gluttonous ×1.5`, `Grumpy ×0.75`), привязанность `+4` (`Grumpy ×0.75`).

### 4.5. Потребности и настроение (за шаг `dt`)

- Голод: `+0.4/с` (`Gluttonous ×1.5`, в `Stay` `×0.6`), кламп `0…100`.
- Усталость: в движении `+1.0/с` (в `Flee` `×1.5`); в покое `−0.8/с` (`Stay` `−2.5/с`); кламп `0…100`.
- Привязанность: `+0.05/с`, если расстояние до хозяина `≤ 10` м (`Grumpy ×0.75`); кламп `0…100`.
- Желаемое настроение:
  `55 + 0.30·(Affection−50) − 0.25·(Hunger−50) − 0.12·(Fatigue−50)`,
  плюс `−5` у `Grumpy`, `+5` у `Playful`, `−12` у `Jealous` при `OtherPetsNearOwner`.
  Текущее настроение движется к желаемому не быстрее `6/с`.

### 4.6. Здоровье, броня, уровни и эволюция

- Урон: `ApplyDamage(state, amount)` уменьшает здоровье на `amount · (1 − Armor)`; при здоровье `≤ 0`
  режим `Downed`, цель/скорость/приманка сбрасываются. `Heal` возвращает здоровье (кламп по максимуму)
  и выводит из `Downed`, если здоровье стало положительным.
- Опыт: порог уровня `L`: `50·(L−1)·L` (`L2=100`, `L3=300`, …, `L10=4500`); уровень производный от опыта.
  `PowerScale(L) = 1 + 0.12·(L−1)`, `MaxHealthScale(L) = 1 + 0.10·(L−1)`.
- Эволюция: `TryEvolve` переводит `DefinitionKey` на `EvolutionKey`, если `Level ≥ EvolutionLevel`
  (5 для всех трёх цепочек); имя, опыт, потребности сохраняются.

---

## 5. Сохранение и валидация

`PetCollectionState.ToJson()` пишет camelCase JSON (инвариантная культура, русский текст без
экранирования): `schemaVersion: 1`, `catalogVersion: 1`, `activeInstanceSeed`, массив `pets`
с полями `instanceSeed`, `definitionKey`, `name`, `level`, `experience`, `affection`, `hunger`, `mood`.
Перед записью вызывается `Normalize()`, поэтому round-trip стабилен: `ToJson == ToJson(FromJson(ToJson))`.

Ограничения и нормализация:

- коллекция: до 9 питомцев (1 активный + 8 в питомнике), `Acquire` не создаёт дубликатов по
  `InstanceSeed`, первый приобретённый автоматически становится активным; активный — только один;
- при чтении: неизвестные виды, нулевые/дублирующиеся `instanceSeed`, не-объекты в массиве
  отбрасываются; `name` обрезается до 48 символов (пустое → русское название вида);
  `experience` клампится `0…4500`; уровень пересчитывается из опыта; `affection`/`hunger`/`mood`
  клампятся `0…100` (нечисловое/NaN → значение по умолчанию); лишние записи сверх 9 отбрасываются;
  несуществующий активный сид сбрасывается в 0; `schemaVersion` может быть числом или строкой;
  отсутствие `schemaVersion` считается текущей версией;
- `TryFromJson` не бросает исключений и возвращает `false` для пустых/битых данных и несовместимой
  версии схемы; `FromJson` бросает `ArgumentNullException`/`InvalidDataException`.

---

## 6. Как позже встроить (следующие фазы)

1. **Мир/тик:** создать `PetCollectionState` в профиле/сейве игрока (аддитивный блок или отдельный
   файл), держать runtime-`PetState` активного питомца рядом с игроком на поверхности/станции/корабле;
   на фиксированном тике собирать `PetContext` (позиция хозяина, команда из очереди ввода, угрозы из
   боя/A-Life, препятствия из навигации, еда из инвентаря) и вызывать `PetAiModel.Step`.
2. **Бой:** применять `PetStepResult.Effects` к боевым сущностям (урон/щит/лечение/замедление/страх/метка);
   для `Taunt`/приманки переключать `TargetId` врагов на питомца/точку приманки; для `Damaged` питомца
   вызывать `PetAiModel.ApplyDamage`, для лечения — `Heal`.
3. **Получение:** в местах лута/яиц/станционного питомника/наград вызывать
   `PetAcquisitionGenerator.Roll` от `(worldSeed, источник, ключ планеты/станции, seed события)`;
   для покупки списывать `PriceCredits` и проверять лимит питомника через `PetCollectionState.Acquire`.
4. **Прокачка:** начислять опыт за бои/выполнение приказов/кормление через `AddExperience`,
   предлагать эволюцию при `CanEvolve`; синхронизировать потребности после сессии через `SyncNeeds`.
5. **Снимок/сеть/UI:** добавить `PetSnapshot` последними полями (активный вид/уровень/режим/цель/
   здоровье/потребности/кулдауны/приманка), поднять версию снимка и пересмотреть golden вручную;
   команды питомца проводить через `IGameCommand`/`CommandCodec` хост-авторитарно; UI показывает
   карточку вида (`PetAppearance`, `Quirk`, реакции), команды и JSON коллекции.

**Визуал/3D:** процедурная low-poly геометрия по `PetAppearance`, анимации, звуки по `SoundKey`,
иконки — отдельной фазой представления (без ассетов).

---

## 7. Что НЕ входит в Phase 0

- Интеграция в `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`/golden, `SaveGame`/миграции,
  `CommandType`/`CommandCodec`, сеть/кооп-синхрон.
- UI/HUD (карточка питомца, команды, питомник), 3D-модели, low-poly геометрия, анимации, звук, VFX.
- Реальный бой: применение эффектов к врагам/хозяину, НР хозяина, переключение целей ИИ врагов,
  коллизии/навигация (обход препятствий — упрощённые круги в плоскости XZ), гравитация/поверхность.
- A-Life/фауна/фракции/экономика: цены покупки — данные предложения, списание кредитов и витрины
  питомников — интеграция; скрещивание/разведение, болезни, старение, смерть питомца, воскрешение.
- Мультиплеерная валидация команд, роли экипажа, синхронизация коллекции между игроками.
- Баланс не финальный: числа каталога и правила — стартовые для плейтеста и могут настраиваться
  без изменения API.

---

## 8. Тесты и результаты

Новые тесты (xUnit, headless, без сети/движка/системных часов):

- `tests/UnitTests/CombatPetCatalogTests.cs` — валидация всех 16 определений, уникальность ключей/имён/
  названий/фишек, слаги, обязательные пресеты (Decoy Cat/Ducky Dino/Croco Vile/Nap Capybara), покрытие
  8 архетипов, 4 редкостей, 7 черт и 7 видов эффектов, статы/внешность/цвета, эволюционные цепочки,
  источники и пул имён, отказ валидации битых данных.
- `tests/UnitTests/CombatPetAiTests.cs` — создание/клампы состояния, следование/остановка/телепорт,
  обход препятствия без проникновения, `Stay`, `Return`, `Attack` (нет цели/неверная цель/погоня/урон
  по формуле/кулдаун), `Defend` (выбор ближайшей угрозы к хозяину/игнор вне радиуса), `Special`
  (Taunt Decoy Cat с сортировкой по `Id`, кулдаун и повтор, `NoSpecial`/`NoTarget`/`OutOfRange`/
  `Exhausted`/`LowAffection`), лечение/щит/страх/метка/замедление, автоспособности в `Defend`,
  истечение приманки, бегство при низком здоровье и кулдаун, ранний порог `Skittish`, броня/`Downed`/
  лечение, голод/кормление, `Gluttonous`, усталость/скорость, настроение, игра/отказы, все черты
  характера, кламп `dt`, детерминизм 200 шагов, исключения на `null`/неизвестный вид.
- `tests/UnitTests/CombatPetAcquisitionTests.cs` — детерминизм `Roll`, влияние всех компонентов запроса,
  ненулевые уникальные сиды экземпляров, только базовые виды/совпадение редкости, достижимость всех
  источников/редкостей/базовых видов, цена покупки в диапазоне и бесплатность прочих источников,
  нормализация места/неизвестный источник, добавление в коллекцию/дубликаты/лимит 9, активный слот,
  уровни и клампы опыта, эволюция, создание состояния и `SyncNeeds`, удаление.
- `tests/UnitTests/CombatPetPersistenceTests.cs` — JSON round-trip и стабильность, camelCase/инвариантность
  культуры, битые/несовместимые данные, отсутствующие поля/строковая версия, отбрасывание мусора и
  клампы, лимит питомника, `Normalize`, глубокая копия, отсутствие запрещённых API в `src/Core/Pets/**`.

**Результаты (2026-12-16):**

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений, 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj` — **3150/3150 пройдено** (из них 64 новых `CombatPet*`).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **44/44 пройдено**.
- В `src/Core/Pets/**` нет `System.Random`, `DateTime.Now`/`UtcNow`, `Guid`, `GetHashCode`,
  `Environment.TickCount`, ссылок на движок и `Console.WriteLine`.

---

## 9. Риски и открытые вопросы

1. **Баланс** стартовый: урон/здоровье/кулдауны/цены требуют плейтеста; каталог меняется без правок API.
2. **Автоспособности** в `Attack`/`Defend` срабатывают сразу при готовности кулдауна — это осознанно
   для Phase 0, но в бою может тратить способность на слабую цель; при интеграции стоит добавить
   приоритеты/порог здоровья цели без ломки `PetStepResult`.
3. **Обход препятствий** упрощён (круги в XZ, тангенциальное руление + выталкивание): на сложной
   геометрии/узких проходах возможны застревания; полноценная навигация — при интеграции в мир.
4. **`Taunt`/приманка** отдаются эффектами (`DecoyActive`, `DecoyPosition`, `DecoyRemaining`), но
   реальное переключение целей врагов произойдёт только в боевой интеграции; сейчас это контракт данных.
5. **Потребности** меняются быстро (голод 0.4/с, настроение до 6/с): числа рассчитаны на короткие
   вылазки; для долгих сессий может понадобиться масштабирование по времени/сложности.
6. **Лимит коллекции** 9 (1 + 8) — константы; расширение питомника/слотов потребует версии схемы
   сохранения или отдельного поля.
7. **Эволюция** в Phase 0 линейная (одна следующая форма, уровень 5), без ветвлений и требований
   (предметы/привязанность/условия); при развитии — расширить `PetDefinition` и миграцию JSON.
8. **JSON** использует `UnsafeRelaxedJsonEscaping` для читаемого русского текста; это безопасно для
   локального файла сохранения, но при передаче в HTML/веб-контекст нужен обычный энкодер.
9. **Версионирование**: `schemaVersion`/`catalogVersion` сохраняются, но миграции пока нет; при смене
   каталога/формул потребуется правило совместимости. В общий сейв/снимок модуль не подключён.

---

## 10. HUD-карточка компаньона: слой, видимость, раскладка (фикс 2026-12-19)

Карточка пета рисовалась на CanvasLayer 23 — выше панели аркады и панелей хаба (20) — и висела
поверх доски дартса, обрезая строку подсказки до «F11 пит…». Исправлено без новых сцен:

- **Слои** — единая таблица `src/Core/UI/HudLayerOrder.cs`. Карточка стоит на
  `HudLayerOrder.WorldHudCard` (11): выше фонового HUD мира (10), но ниже онбординга (19) и любой
  модалки (`StationModal` 20 — аркада, диалог, рынок, карта, путеводитель; пауза 30/31; инструменты
  40 — фото, дневник, инвентарь; PS1 100). Панель питомника переехала на
  `StationModalPanel` (24) — она сама модалка поверх панелей хаба.
- **Видимость** — `PetCompanionHudPolicy.ShouldShowCard`: карточка скрывается, пока открыта любая
  модалка (стек контекстов `Controls` + флаги хаба `IsInputBlocked`/`IsDialogueOpen`/`IsGuideOpen`/
  `EmoteWheelOpen`/`IsLaunching`) или панель питомника, и возвращается после их закрытия.
- **Раскладка** — `src/Core/Pets/PetCompanionHudLayout.cs`: карточка 300×74 в свободной колонке хаба
  (8, 168) и поверхности (8, 246), строки «статус / горячие клавиши / сообщение» разведены, тексты —
  `PetCompanionHudText` (бюджет ширины проверяется тестом `CombatPetHudLayoutTests`).
- **Регрессии** — `tests/UnitTests/CombatPetHudLayoutTests.cs`: порядок слоёв, непересечение с зонами
  `HudLayoutZones`, политика видимости (модалка/панель/возврат), бюджеты строк и формат статуса.
