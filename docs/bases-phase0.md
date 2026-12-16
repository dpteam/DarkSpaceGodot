# Dark Space — стройка своих баз: Phase 0 (ядро)

**Дата:** 2026-12-16
**Статус:** Phase 0 реализована как автономный детерминированный модуль `src/Core/Bases/**`
(namespace `DarkSpace.Core.Bases`). В `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden,
UI, сеть и `SaveGame` **не интегрирована**; существующие файлы не менялись.
**Основание:** `ROADMAP.md` (волна 3 — «Стройка своих баз»), `docs/inventory-phase0.md`
(`ItemDefs`, `RecipeCatalog`, `CraftingRules`, `BiomeResourceTable`, `ItemContainer`), `AGENT.md`.
**Область изменений:** только новые файлы `src/Core/Bases/*.cs`, `tests/UnitTests/Base*Tests.cs`,
`docs/bases-phase0.md`.

---

## 1. Что реализовано

- **Площадки** `BaseSite` / `BaseSiteGenerator`: детерминированные от
  `(worldSeed, galaxyIndex, systemIndex, bodyIndex, anchor)` и (для планетарных) `PlanetType`:
  - космические: орбита (`Orbital`), астероид (`Asteroid`), точка Лагранжа (`Lagrange`);
  - планетарные: `Planetary` для всех сажаемых типов планет;
  - запрещённые: газовые гиганты (`GasGiant`) и звёзды (`Star`) — `CanBuild = false` с русской причиной;
  - тип/класс/размер участка (форпост/станция/цитадель), сетка слотов (2×2, 2×3, 3×3 — 4/6/9 слотов),
    ресурсные жилы, опасности с серьёзностью, ограничения площадки (скорость стройки, КПД энергии, бонус защиты),
    координаты/орбита как чистые данные (кеплеровы элементы, привязка к астероиду, точка Лагранжа, широта/долгота).
- **Каталог модулей** `BaseCatalog`: 10 типов × 3 тира = 30 определений с русскими названиями/описаниями,
  стоимостью в ресурсах `ItemDefs`, энергией, прочностью, временем постройки в тиках, лимитом на базу,
  совместимостью с типами площадок и статами (склад, экипаж, комфорт, защита, щит, сенсор, добыча,
  производство, док, бак, топливо из льда).
- **Переработка** `BaseRefiningCatalog`: 4 детерминированных рецепта переработки сырья на фабрикаторе.
- **Состояние и система** `BaseState` / `BaseSystem`:
  - постройка/апгрейд через последовательную очередь (до 4 заданий), прогресс по тикам;
  - снос (без возврата ресурсов), ремонт (железная руда), разрушение модулей;
  - энергобаланс: выработка с КПД площадки, приоритеты потребителей, отключение низкоприоритетных при дефиците;
  - добыча буровой из жил площадки (производный сид от площадки/слота/цикла/тира), оранжерея (еда),
    ангар (топливо из льда, док, заправка корабля), склад (расширение/сжатие склада без потери предметов);
  - крафт на фабрикаторе по рецептам `RecipeCatalog`/`CraftingRules` и переработка `BaseRefiningCatalog`
    (атомарно, с откатом при нехватке места);
  - экипаж/жители: расход еды и воды за цикл, мораль, комфорт, перенаселение, рост населения;
  - защита/урон: защитный рейтинг срезает часть урона, щит поглощает остаток и заряжается по тикам,
    остаток делится поровну между работоспособными модулями; разрушенные модули не работают до ремонта;
  - совместная стройка (абстрактно, без сети): вклад ресурсов `Contribute`, перенос из личного инвентаря
    `DepositFromInventory`, учёт вклада участников (id, предметы, зачётная стоимость);
  - все отказы — `BaseResult` с `BaseErrorCode` и русским текстом (молчаливых отказов нет).
- **Сохранение** `BaseSaveState` + partial `BaseSystem.Persistence.cs`: JSON camelCase, инвариантная культура,
  версия схемы модуля `schemaVersion = 1`, `CaptureSave`/`FromSave`/`ToJson`/`ReadJson`/`TryReadJson`,
  `BaseSaveState.ToJson/FromJson/TryFromJson`; валидация, клампы и отбрасывание повреждённых данных.
- **Реестр** `BaseRegistry`: регистрация баз по `SiteKey`, поиск, удаление, детерминированный список и
  `CaptureSaves()`.
- **Unit-тесты** `tests/UnitTests/Base*Tests.cs` — 63 теста (5 файлов + общий `BaseTestKit` внутри
  `BaseConstructionTests.cs`).

### Файлы модуля

| Файл | Основные типы |
|---|---|
| `BaseEnums.cs` | `BaseSiteKind`, `BaseSiteKindFlags`, `BaseSiteSize`, `BaseSiteClass`, `BaseModuleType`, `BaseModuleStatus`, `BaseHazardKind`, `BaseOrbitMode`, `BaseWorkOrderKind`, `BaseErrorCode` |
| `BaseSiteModels.cs` | `BaseResourceVein`, `BaseHazard`, `BaseSlot`, `BaseSiteRestrictions`, `BaseSiteOrbit`, `BaseSite` |
| `BaseSiteGenerator.cs` | `BaseSiteGenerator`: `GenerateOrbital`, `GeneratePlanetary`, `GenerateStar`, `Generate`, `DeriveSiteSeed`, `KeplerPeriodSeconds`, `GetSlotCount` |
| `BaseCatalog.cs` | `BaseResourceCost`, `BaseModuleDefinition`, `BaseCatalog`, `BaseRefineRecipe`, `BaseRefiningCatalog` |
| `BaseModels.cs` | `BaseResult`, `BaseMessages`, `BaseContributor`, `BaseModuleState`, `BaseWorkOrder`, `BaseState`, `BasePowerReport`, `BaseItemFlow`, `BaseTickResult`, `BaseDamageResult`, `BaseRefuelResult`, `BaseDockInfo`, `BaseStatsSummary` |
| `BaseSystem.cs` | `BaseSystem`: `ValidateSite`, `TryCreateState`, `CreateState`, `SetPopulation`, `StartConstruction`, `StartUpgrade`, `Demolish`, `RepairModule`, `Contribute`, `DepositFromInventory`, `Craft`, `Refine`, `RecalculatePower`, `Tick`, `GetStats`, `ApplyDamage`, `GetDockInfo`, `AddFuel`, `RefuelShip` |
| `BaseSystem.Persistence.cs` | `CaptureSave`, `FromSave`, `ToJson`, `ReadJson`, `TryReadJson` |
| `BaseSaveState.cs` | `BaseSaveState`, `BaseModuleSaveData`, `BaseOrderSaveData`, `BaseContributorSaveData` |
| `BaseRegistry.cs` | `BaseRegistry` |

---

## 2. Публичный API (кратко)

```csharp
using DarkSpace.Core.Bases;
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;

// 1. Детерминированные площадки
BaseSite orbital = BaseSiteGenerator.GenerateOrbital(worldSeed: 42, galaxyIndex: 0, systemIndex: 1, bodyIndex: 2, anchor: 3);
BaseSite planet  = BaseSiteGenerator.GeneratePlanetary(worldSeed: 42, galaxyIndex: 0, systemIndex: 1, bodyIndex: 4,
    planetType: PlanetType.Rocky, anchor: 0);
BaseSite gas     = BaseSiteGenerator.GeneratePlanetary(42, 0, 1, 5, PlanetType.GasGiant); // CanBuild == false
BaseSite star    = BaseSiteGenerator.GenerateStar(42, 0, 1, 0);                           // CanBuild == false

// 2. Основание базы (газовый гигант/звезда — отказ без исключения)
if (BaseSystem.TryCreateState(planet, out BaseState? state, out BaseResult founded, name: "Форпост «Камчатка»"))
{
    // 3. Совместный вклад ресурсов (абстрактно, без сети)
    BaseResult c1 = BaseSystem.Contribute(state!, contributorId: 1, ItemDefs.IronOreId, 8);
    BaseResult c2 = BaseSystem.Contribute(state!, contributorId: 2, ItemDefs.CopperId, 5);
    BaseResult c3 = BaseSystem.Contribute(state!, contributorId: 2, ItemDefs.QuartzId, 3);
    BaseResult c4 = BaseSystem.Contribute(state!, contributorId: 1, ItemDefs.NickelId, 2);

    // 4. Постройка: стоимость списывается со склада сразу, модуль строится в очереди
    BaseResult start = BaseSystem.StartConstruction(state!, slotIndex: 0, BaseModuleType.Generator, tier: 1);
    BaseTickResult tick = BaseSystem.Tick(state!, ticks: state!.GetModule(0)!.BuildTicksRequired);

    // 5. Апгрейд, снос, ремонт
    BaseSystem.Contribute(state, 1, ItemDefs.IronOreId, 8);
    // ... внести остальные ресурсы tier-2 ...
    BaseResult upgrade = BaseSystem.StartUpgrade(state, slotIndex: 0);
    BaseSystem.Tick(state, state.GetModule(0)!.UpgradeTicksRequired);
    BaseResult demolish = BaseSystem.Demolish(state, slotIndex: 2);
    BaseResult repair = BaseSystem.RepairModule(state, slotIndex: 0);

    // 6. Энергобаланс и сводка
    BasePowerReport power = BaseSystem.RecalculatePower(state);
    BaseStatsSummary stats = BaseSystem.GetStats(state);

    // 7. Крафт/переработка на фабрикаторе (нужен работающий фабрикатор с питанием)
    BaseResult craft = BaseSystem.Craft(state, RecipeCatalog.OxygenCartridge, count: 1);
    BaseResult refine = BaseSystem.Refine(state, BaseRefiningCatalog.Silica, count: 1);

    // 8. Ангар: топливо из льда, заправка корабля
    BaseDockInfo dock = BaseSystem.GetDockInfo(state);
    BaseSystem.AddFuel(state, 30.0);
    BaseRefuelResult refuel = BaseSystem.RefuelShip(state, shipFuel: 10.0, shipMaxFuel: 50.0);

    // 9. Урон и ремонт
    BaseDamageResult damage = BaseSystem.ApplyDamage(state, 25.0);

    // 10. Сохранение/загрузка (JSON camelCase, schemaVersion = 1)
    string json = BaseSystem.ToJson(state);
    BaseState restored = BaseSystem.ReadJson(json);
    bool ok = BaseSystem.TryReadJson(json, out BaseState? maybeRestored);

    // 11. Реестр баз
    var registry = new BaseRegistry();
    registry.Register(restored);
    bool found = registry.TryGet(restored.Site.SiteKey, out BaseState? byKey);
    var saves = registry.CaptureSaves();
}

// Вклад из личного инвентаря (атомарно; при отказе инвентарь и склад не меняются)
InventorySystem inventory = StarterKit.CreateNewGame();
inventory.Personal.Add(ItemDefs.StoneId, 10);
int slot = inventory.Personal.Container.FindSlot(ItemDefs.StoneId);
BaseResult deposit = BaseSystem.DepositFromInventory(inventory, state!, slot, count: 4, contributorId: 1);

// Свободный режим населения
BaseSystem.SetPopulation(state!, 2);
```

### Результаты операций

- `BaseResult(Success, Code, Message, SlotIndex, ItemId, Count)`: при успехе `Code == BaseErrorCode.None`,
  `Message == ""`; при отказе — конкретный код (`SiteNotAllowed`, `InvalidParameter`, `SlotOutOfRange`,
  `SlotOccupied`, `SlotEmpty`, `UnknownModule`, `ModuleIncompatible`, `ModuleLimitReached`, `QueueFull`,
  `InsufficientResources`, `StorageFull`, `UnknownItem`, `InvalidCount`, `NotEnoughItems`, `ModuleBusy`,
  `ModuleUnderConstruction`, `ModuleDestroyed`, `MaxTierReached`, `NotDamaged`, `HangarUnavailable`,
  `FabricatorUnavailable`, `UnknownRecipe`, `MissingIngredients`, `CraftOutputNoRoom`, `AlreadyAtMaximum`,
  `BaseExists`, `BaseNotFound`, `InvalidSaveData`) и русский текст причины.
- `BaseTickResult(Valid, Message, TicksProcessed, TickNumber, Power, Mined, Produced, Consumed, CompletedSlots,
  ConstructionsCompleted, UpgradesCompleted, OverflowItemsLost, RationShortages, Population, Morale, MaxCrew, Comfort)`.
- `BaseDamageResult`, `BaseRefuelResult`, `BaseDockInfo`, `BaseStatsSummary`, `BasePowerReport` — чистые data-записи.
- `TryCreateState`, `TryReadJson` не бросают исключений на игровых отказах; `CreateState`/`ReadJson` бросают
  `ArgumentException`/`InvalidDataException` с русским текстом.

---

## 3. Площадки (`BaseSiteGenerator`)

### 3.1. Детерминизм и подсиды

- `SiteSeed = SeedHelper.Combine(worldSeed, "base-site", (uint)galaxyIndex, (uint)systemIndex, (uint)bodyIndex, anchor)`
  (перегрузка `SeedHelper.Combine(seedA, seedB, params extra)`), `SiteKey = SeedHelper.Combine(SiteSeed, "base-key")`.
- Внутренние подсиды: `base-variant` (выбор Orbital/Asteroid/Lagrange: <45 — орбита, <80 — астероид,
  иначе Лагранжа), `base-layout` (размер: <45 малый, <85 средний, иначе большой), `base-restrictions`,
  `base-orbit`, `base-veins`, `base-hazards`.
- Отдельные теги не пересекаются с сидами `PlanetGenerator`, `StationMarket`, `MissionGenerator`,
  `BiomeResourceTable` (`resource-nodes`), `rover-drill-node` и golden-сценарием; базовые 17 товаров не затрагиваются.
- Все индексы (`galaxyIndex`, `systemIndex`, `bodyIndex`/`starIndex`) должны быть ≥ 0, иначе
  `ArgumentOutOfRangeException`; неизвестный `PlanetType` — `ArgumentOutOfRangeException`.

### 3.2. Типы, размеры, слоты

| Размер | Секции × колонки | Слотов | Класс |
|---|---|---:|---|
| `Small` | 2 × 2 | 4 | `Outpost` (форпост) |
| `Medium` | 2 × 3 | 6 | `Station` (станция) |
| `Large` | 3 × 3 | 9 | `Fortress` (цитадель) |

- `BaseSlot(Index, Section, Column, GridX, GridY, IsPrimary)`: `Index = Section * columns + Column`,
  `GridX = Column`, `GridY = Section`, главный слот — `(0,0)`.
- Ограничения площадки: скорость стройки 50..150 %, КПД энергии 50..150 %, бонус защиты 0..50 %,
  `MaxModules = SlotCount`. Астероид: −10 % к стройке, +5 % к защите; Лагранж: +5 % к стройке и КПД;
  планета: −5 % к стройке.

### 3.3. Координаты/орбита как данные (`BaseSiteOrbit`)

- `Orbital` — `Mode = Kepler`: `SemiMajorAxisAu ∈ [0.4; 35]`, `Eccentricity ∈ [0; 0.35]`,
  `InclinationDeg ∈ [0; 25]`, долгота узла/аргумент перицентра/средняя аномалия `0..360°`,
  `OrbitalPeriodSeconds = 31558149.76 · a · √a` (третий закон Кеплера для солнечной массы; `KeplerPeriodSeconds`).
- `Lagrange` — `Mode = LagrangePoint`, метка `L1..L5`, `SemiMajorAxisAu ∈ [0.5; 10.5]`.
- `Asteroid` — `Mode = AsteroidFixed`, метка `asteroid-{bodyIndex}-{anchor}`, локальные широта/долгота.
- `Planetary` — `Mode = PlanetarySurface`, широта `[-70; 70]`, долгота `[-180; 180]`,
  метка `lat=…;lon=…` (инвариантная культура).
- `Star` — `Mode = Kepler`, пустые слоты/жилы/опасности, `CanBuild = false`.

### 3.4. Жилы, опасности, запреты

- **Астероид** — 2–4 уникальные жилы из таблицы (железо, никель, медь, кварц, лёд — Mk-I; кристаллы — Mk-II;
  редкоземы — Mk-III), богатство 30..95.
- **Планета** — 2–4 уникальные жилы из `BiomeResourceTable.GetEntries(type)` (те же ресурсы, редкости и
  требуемые тиры, что в Phase 0 инвентаря); богатство 45..95 для обычных и 30..60 для редких. Для `GasGiant`
  жил и опасностей нет.
- **Орбита/Лагранж/звезда** — жил нет (буровая туда несовместима).
- **Опасности** — 1–2 уникальные из набора площадки/биома (метеоритный поток, радиационный пояс, обломки,
  пиратские рейды, солнечная буря, ионный шторм, сейсмика, токсичная атмосфера, холод, жара), серьёзность 15..65.
- **Газовый гигант**: `CanBuild = false`, `RestrictionReason = "Газовые гиганты не подходят для баз: строить не
  на чем, а атмосфера сжимает всё до состояния сожаления."`
- **Звезда**: `CanBuild = false`, `RestrictionReason = "Звёзды не подходят для баз: слишком жарко даже для
  отчётности."`
- `BaseSystem.ValidateSite(site)` → отказ `SiteNotAllowed` с этой причиной; `TryCreateState` возвращает `false`,
  `CreateState` бросает `ArgumentException`.

---

## 4. Каталог модулей (`BaseCatalog`, 10 типов × 3 тира)

Каждый модуль: `Id` (`тип-mkN`), `Type`, `Tier` 1..3, `Name`, `Description`, `BuildTicks`, `MaxDurability`,
`MaxPerBase`, `AllowedKinds`, `Cost` (id/кол-во из `ItemDefs`). Время постройки на площадке:
`ceil(BuildTicks · 100 / clamp(BuildSpeedPercent, 25, 200))`.

| Тип | Тир 1 → 2 → 3 (ключевые статы) | Потребление/выработка | Лимит | Совместимость |
|---|---|---|---:|---|
| `Generator` | энергия 40 / 100 / 240; прочность 100/160/240; тики 60/120/200 | +40 / +100 / +240 | 4 | все |
| `Storage` | +12/24/48 слотов, +200/600/1500 кг; тики 40/80/140 | 0 | 4 | все |
| `Fabricator` | крафт/переработка; тики 80/140/220 | 15 / 28 / 45 | 2 | все |
| `Hangar` | док 1/2/4; бак 100/250/600; топливо из льда 5/10/20 за цикл; ремонт корабля 2/4/8 за тик | 20 / 35 / 55 | 1 | все |
| `Habitat` | экипаж 4/10/24; комфорт 20/35/55 | 12 / 24 / 42 | 3 | все |
| `Drill` | добыча 1/2/3 ед. за цикл (15 тиков); тики 70/130/210 | 18 / 32 / 52 | 3 | астероид, планета |
| `Defense` | рейтинг 10/25/50; щит 40/110/260; тики 70/130/210 | 15 / 26 / 40 | 4 | все |
| `Sensor` | дальность 200/600/1500 км | 8 / 15 / 25 | 2 | все |
| `Medbay` | комфорт 8/15/25 | 12 / 22 / 36 | 1 | все |
| `Greenhouse` | растительная еда 1/2/3 за цикл (20 тиков); комфорт 5/10/18 | 14 / 24 / 38 | 2 | только планета |

Стоимость (ресурсы `ItemDefs`):

- `Generator`: Mk-I железо 4 + медь 2 + камни 4; Mk-II железо 8 + медь 5 + кварц 3 + никель 2;
  Mk-III железо 14 + медь 8 + редкоземы 3 + кристаллы 2.
- `Storage`: Mk-I железо 3 + камни 4 + никель 1; Mk-II железо 6 + никель 3 + кварц 2;
  Mk-III железо 10 + редкоземы 2 + кварц 4 + медь 4.
- `Fabricator`: Mk-I железо 5 + медь 3 + кварц 2; Mk-II железо 8 + медь 5 + редкоземы 1 + кварц 3;
  Mk-III железо 12 + редкоземы 3 + кристаллы 2 + медь 8.
- `Hangar`: Mk-I железо 8 + никель 4 + медь 4 + кварц 2; Mk-II железо 12 + никель 6 + редкоземы 2 + медь 6;
  Mk-III железо 18 + никель 10 + редкоземы 4 + кристаллы 3 + медь 10.
- `Habitat`: Mk-I железо 4 + никель 2 + волокно 2 + растения 1; Mk-II железо 8 + никель 4 + волокно 4 +
  кварц 2 + вода 2; Mk-III железо 14 + редкоземы 3 + волокно 8 + кварц 4 + вода 4.
- `Drill`: Mk-I железо 6 + никель 3 + камни 4; Mk-II железо 9 + никель 5 + редкоземы 1 + медь 4;
  Mk-III железо 14 + редкоземы 3 + кристаллы 2 + медь 8.
- `Defense`: Mk-I железо 6 + никель 3 + медь 3; Mk-II железо 10 + никель 5 + редкоземы 1 + медь 6;
  Mk-III железо 16 + редкоземы 3 + кристаллы 3 + медь 10.
- `Sensor`: Mk-I железо 3 + медь 3 + кварц 2; Mk-II железо 5 + медь 5 + кварц 4 + редкоземы 1;
  Mk-III железо 7 + медь 8 + кварц 6 + редкоземы 2 + кристаллы 2.
- `Medbay`: Mk-I железо 4 + растения 3 + волокно 2 + вода 2; Mk-II железо 7 + растения 5 + волокно 4 + вода 4 +
  кварц 2; Mk-III железо 10 + редкоземы 2 + растения 8 + волокно 6 + вода 6 + кристаллы 2.
- `Greenhouse`: Mk-I железо 4 + волокно 4 + растения 2 + вода 3; Mk-II железо 6 + волокно 6 + растения 4 +
  вода 6 + кварц 2; Mk-III железо 9 + волокно 10 + растения 6 + вода 10 + редкоземы 2.

**Переработка (`BaseRefiningCatalog`)**: `refine-silica` (песок 2 → кварц 1), `refine-water` (лёд 2 → вода 2),
`refine-ore` (камни 3 → железная руда 1), `refine-nickel` (железная руда 2 + камни 1 → никель 1).

**Приоритет питания** (`BaseCatalog.GetPowerPriority`): жильё 100 → защита 90 → медотсек 80 → сенсор 70 →
оранжерея 60 → ангар 50 → фабрикатор 40 → буровая 30 → склад 20 → генератор 10.

---

## 5. Правила и формулы

### 5.1. Склад и очередь

- Базовый склад: `8` слотов / `200` кг; каждый построенный включённый `Storage` добавляет свои слоты/вес
  (клампы: до 512 слотов и 100 000 кг). При росте/сжатии склада предметы сохраняются; при сносе/разрушении
  склада вместимость не опускается ниже занятых слотов и текущего веса (предметы не теряются).
- `StartConstruction` проверяет слот, совместимость, лимит типа, очередь (`MaxQueueLength = 4`), стоимость;
  при отказе состояние не меняется. Стоимость списывается сразу; в слоте появляется `UnderConstruction`,
  в очередь добавляется `Construct`.
- `StartUpgrade` требует `Operational` модуль (не `Destroyed`/`UnderConstruction`), тир < 3, отсутствие
  активного апгрейда/задания в слоте, стоимость целевого тира. Модуль продолжает работать на старом тире;
  в очередь добавляется `Upgrade`.
- `Tick` продвигает **только голову очереди** на 1 тик; при завершении `Construct` модуль становится
  `Operational` (прочность восстанавливается до максимума, если была 0), `Upgrade` повышает тир и прочность
  до максимума нового тира. Новый модуль/тир учитывается в производстве с того же тика.
- `Demolish` запрещён при активном задании слота (`ModuleBusy`), ресурсы не возвращаются.
- `RepairModule`: 25 % максимальной прочности (минимум 1 ед., `ceil`) за 1 железную руду со склада;
  разрушенный модуль возвращается в `Operational`; ремонт не требует ангара.

### 5.2. Энергобаланс (`RecalculatePower`)

- `generated = Σ PowerOutput · clamp(PowerEfficiencyPercent, 25, 200) / 100` по включённым `Operational`
  генераторам; `Demand = Σ PowerConsumption` включённых `Operational` потребителей.
- Если `Demand > generated`, потребители отключаются от **наименее важных** к важным (при равном приоритете —
  с большим индексом слота), пока оставшаяся нагрузка не поместится в выработку. Отключённые получают
  `Powered = false`; `Deficit = max(0, Demand − generated)`, `Consumed` — питаемая нагрузка,
  `Surplus = generated − Consumed`. Выключенный вручную модуль (`Enabled = false`) не потребляет и не работает.
- `Tick` пересчитывает баланс каждый тик; `GetStats`/`GetDockInfo`/`Craft`/`Refine`/`ApplyDamage`/`RefuelShip`/
  `AddFuel` используют актуальный пересчёт.

### 5.3. Добыча, производство, топливо

- **Буровая**: `WorkTicks++` каждый активный тик; за цикл (`MiningPeriodTicks = 15`) выбирается жила площадки
  с `RequiredTier ≤ Tier` производным `DeterministicRandom` от
  `Combine(SiteSeed, "base-mining", slot, cycleIndex, tier)`; выход
  `max(1, Richness · MiningUnitsPerCycle / 30)` (целочисленное деление). Если жилы нужного тира нет — выхода нет,
  `CycleCount` растёт. Не поместившаяся на склад добыча не добавляется и считается в `OverflowItemsLost`.
- **Оранжерея**: каждые `ProductionPeriodTicks = 20` активных тиков даёт `ProductionUnitsPerCycle` (1/2/3)
  растительной еды (`ItemDefs.PlantFoodId`); при переполнении склада — `OverflowItemsLost`.
- **Ангар**: каждые `HangarFuelPeriodTicks = 20` активных тиков при наличии 1 льда на складе и свободного
  места в баке расходует 1 лёд и добавляет `FuelPerCycle` (5/10/20) топлива. Ёмкость бака —
  сумма `FuelCapacity` всех `Operational` включённых ангаров (до 600); топливо клампится к ёмкости.
- **Крафт** `Craft(state, recipeId, count)`: нужен активный фабрикатор; ингредиенты и результат умножаются
  на `count`; проверка масштабирования (переполнение → `InvalidCount`), нехватка → `MissingIngredients`
  с перечнем (`«Имя» ×N`), удаление ингредиентов и добавление результата атомарны (снимок слотов склада и
  откат при `CraftOutputNoRoom`). Используются `RecipeCatalog`/`RecipeDef` инвентаря; правила повторяют
  `CraftingRules.TryCraft`, но применяются к складу базы.
- **Переработка** `Refine(state, recipeId, count)`: то же для `BaseRefiningCatalog` (несколько выходов
  поддерживается, откат общий).

### 5.4. Экипаж и жители

- Комфорт: `clamp(10 + Σ Comfort активных модулей, 0, 100)`. Вместимость экипажа: `Σ CrewCapacity`
  активных жилых блоков. Медицинский бонус — есть ли активный медотсек.
- Каждые `RationPeriodTicks = 20` тиков при населении `P > 0`: требуется `P` растительной еды и `P` воды;
  при достатке они списываются, иначе цикл считается недокормленным (`RationShortages++`, ничего не списывается).
- Мораль за цикл: нехватка −5; перенаселение (`P > MaxCrew`) −3; если сыто и не переполнено: при комфорте
  ≥ 30 — +1 (+1 при активном медотсеке), иначе −1. Кламп 0..100; старт 60.
- Рост: если цикл сытый, `P < MaxCrew`, комфорт ≥ 30, мораль ≥ 60, `P < MaxPopulation` (1000), то
  `GrowthProgressTicks += 20`; при достижении `GrowthPeriodTicks = 100` население +1, прогресс сбрасывается;
  иначе прогресс сбрасывается в 0. `SetPopulation` задаёт население (кламп 0..1000) и сбрасывает прогресс.

### 5.5. Урон, щит, защита

- `BaseSystem.ApplyDamage(state, amount)` (только по `Operational` модулям; `UnderConstruction`/`Destroyed` не цели):
  - `DefenseRating = (Σ DefenseRating активных модулей защиты) · (1 + clamp(DefenseBonusPercent, 0, 50)/100)`;
  - снижение урона `clamp(DefenseRating · 0.01, 0, 0.75)`; `afterDefense = amount · (1 − снижение)`;
  - щит (`ShieldCharge`, ёмкость `Σ ShieldCapacity` активных модулей защиты) поглощает `min(щит, afterDefense)`;
  - остаток делится **поровну** между всеми `Operational` модулями (по слотам); прочность ≤ 0 → `Destroyed`
    (`Durability = 0`, `Powered = false`), склад/питание/экипаж пересчитываются.
- Щит заряжается `ShieldRechargePerTick = 0.5` за тик (до ёмкости; без активной защиты — 0).
- Некорректный урон (`≤ 0`, `NaN`, бесконечность) → `Valid = false` с русским сообщением; без целей —
  `Valid = false`, сообщение «На базе нет построенных модулей…».

### 5.6. Ангар, док, заправка

- `GetDockInfo`: `HasDock` и док-вместимость/ремонт корабля/выработка топлива считаются по **активным**
  ангарам; `FuelCapacity`/`FuelStored` — по всем `Operational` включённым ангарам.
- `AddFuel(state, amount)`: нужен активный ангар; клампится к ёмкости; полный бак → `AlreadyAtMaximum`.
- `RefuelShip(state, shipFuel, shipMaxFuel)`: нужен активный ангар; переливает `min(нехватка корабля, запас бака)`,
  возвращает `BaseRefuelResult`; полный бак корабля/пустой бак базы/некорректные числа — отказ с русской причиной.

### 5.7. Совместная стройка

- `Contribute(state, contributorId, itemId, count)`: добавляет предметы на склад (правила веса/слотов
  `ItemContainer`), при успехе обновляет запись участника (`ContributorId`, `ItemsContributed`,
  `ValueCredited += BaseValue · count`); записи хранятся отсортированными по id, до 64 участников.
- `DepositFromInventory(inventory, state, personalSlot, count, contributorId)`: снимок склада и личного
  контейнера/быстрых слотов; добавление на склад → `Personal.Remove`; при любом отказе откат без потери
  предметов; при успехе — учёт вклада. Сеть/хост-авторитарность не входят в Phase 0.

---

## 6. JSON-сохранение и валидация

`BaseSystem.CaptureSave(state)` → `BaseSaveState`:

```json
{
  "schemaVersion": 1,
  "name": "Форпост «Камчатка»",
  "worldSeed": 42, "galaxyIndex": 0, "systemIndex": 1, "bodyIndex": 4, "anchor": 0,
  "kind": 3, "planetType": 0,
  "tickCount": 123, "population": 2, "morale": 63.0,
  "fuel": 15.0, "shieldCharge": 0.0,
  "growthProgressTicks": 60, "rationTimerTicks": 3,
  "modules": [
    { "slotIndex": 0, "type": 0, "tier": 2, "status": 1, "enabled": true, "durability": 158.0,
      "buildProgressTicks": 100, "buildTicksRequired": 100, "upgradeTier": 0,
      "upgradeProgressTicks": 0, "workTicks": 0, "cycleCount": 0 }
  ],
  "queue": [
    { "kind": 0, "slotIndex": 7, "type": 7, "targetTier": 1, "progressTicks": 25, "requiredTicks": 50 }
  ],
  "stockpile": { "capacitySlots": 20, "maxWeightKg": 400, "slots": [ { "itemId": 36, "count": 50, ... }, null ] },
  "contributors": [ { "contributorId": 1, "itemsContributed": 12, "valueCredited": 216.0 } ]
}
```

- System.Text.Json, `CamelCase`, без отступов, инвариантная культура; `AllowReadingFromString`, комментарии и
  висячие запятые допускаются; перечисления — числа.
- `BaseSaveState.FromJson`/`BaseSystem.ReadJson` бросают `InvalidDataException` на пустой/битый JSON, `null`,
  массив, отсутствующую/несовместимую `schemaVersion`; `TryFromJson`/`TryReadJson` возвращают `false` без
  исключений; `null`-аргумент `ReadJson`/`FromJson` — `ArgumentNullException`.
- **Площадка** не хранится целиком: она перегенерируется детерминированно из `(worldSeed, galaxyIndex,
  systemIndex, bodyIndex, anchor, planetType)`; `Kind`/`PlanetType` проверяются на согласованность
  (`Star`/`GasGiant`/неизвестный тип/несовпадение `Kind`/отрицательные индексы → `InvalidDataException`).
- **Клампы/валидация `FromSave`:**
  - `TickCount 0..1e9`; `Population 0..1000`; `Morale 0..100` (нечисловое → 60); `Fuel 0..ёмкость бака`;
    `ShieldCharge 0..ёмкость щита`; `GrowthProgressTicks 0..100`; `RationTimerTicks 0..20`; имя пустое/пробельное →
    детерминированное `База XXXXXX`, длина ≤ 64;
  - модули: неверный слот/неизвестный тип/тир вне 1..3/несовместимый с площадкой/дубликат слота отбрасываются;
    `Durability` клампится `0..MaxDurability` (нечисловое → максимум); `Operational` с прочностью 0 → `Destroyed`;
    `UnderConstruction` без задания постройки в очереди отбрасывается; `UpgradeTier` валиден только как
    `Tier + 1 ≤ 3` для `Operational` и при наличии задания апгрейда, иначе сбрасывается; `WorkTicks 0..100000`,
    `CycleCount 0..1e9`; `BuildTicksRequired`/`UpgradeTicksRequired` пересчитываются канонически;
  - очередь: неверный вид/слот/тип/тир/несоответствие модулю/дубликат слота отбрасываются; прогресс клампится
    `0..RequiredTicks`; длина ≤ 4; `RequiredTicks` пересчитывается;
  - склад: вместимость и вес — канонические по восстановленным модулям (подделанные `capacitySlots`/`maxWeightKg`
    игнорируются); неизвестные предметы и `count ≤ 0` отбрасываются; `count` клампится `1..StackMax` (коробка — 1);
    `durability 0..100`, `energy 0..MaxEnergy`; `giftId`/`extraWeightKg` у не-коробок обнуляются; стаки, не
    помещающиеся по весу, отбрасываются в порядке слотов;
  - участники: отрицательные id и дубликаты отбрасываются, `ItemsContributed ≥ 0`, `ValueCredited` конечное ≥ 0
    (нечисловое → 0), не более 64, сортировка по возрастанию id.

---

## 7. Тесты и результаты

Новые тесты (xUnit, headless, без сети/движка/системного времени/`System.Random`):

- `tests/UnitTests/BaseSiteTests.cs` (11) — детерминизм площадок (космос/планета/звезда), зависимость сида от
  всех параметров, покрытие Orbital/Asteroid/Lagrange, сетка/класс/ограничения, орбиты (Кеплер, Лагранж, астероид,
  поверхность), жилы по биомам, опасности, газовый гигант и звезда (русские причины, отказ `ValidateSite`/
  `TryCreateState`/`CreateState`), `Generate`, третий закон Кеплера, исключения на неверных аргументах.
- `tests/UnitTests/BaseCatalogTests.cs` (7) — 10×3 определений, уникальные id, стоимость только из `ItemDefs`,
  рост статов по тирам, потребление/выработка, совместимость (буровая/оранжерея/звезда), приоритеты питания,
  `Get`/`TryGet`, каталог переработки.
- `tests/UnitTests/BaseConstructionTests.cs` (13) — создание базы/имя/склад, постройка и списание стоимости,
  последовательная очередь, все отказы с русскими причинами и атомарностью, лимит модулей и длина очереди,
  влияние скорости площадки, апгрейд (прогресс/тир/максимум/нехватка/недострой), снос, расширение/сжатие склада
  без потери предметов, вклад участников и отказы, перенос из инвентаря (успех/отказы/откат), реестр.
- `tests/UnitTests/BaseProductionTests.cs` (13) — энергобаланс и отключение по приоритетам, КПД площадки,
  детерминированная добыча из жил и два цикла, проверка тира буровой и переполнение склада, оранжерея,
  крафт `RecipeCatalog` (включая `count = 2`), переработка, отказы фабрикатора и откат `CraftOutputNoRoom`,
  питание/мораль/рост/нехватка/перенаселение/медотсек, ангар (топливо из льда, док, заправка, сброс бака при
  сносе), урон/защита/щит/разрушение/ремонт, бонус защиты и заряд щита, детерминизм смешанного сценария и
  некорректные тики.
- `tests/UnitTests/BasePersistenceTests.cs` (19: 13 фактов + 6 случаев `Theory`) — JSON round-trip всего состояния, продолжение симуляции после
  загрузки, независимость от культуры, битый JSON/`null`/схема, подделанные площадка/тип/индексы, клампы
  скалярных полей и имени, отбрасывание/нормализация модулей и очереди, лимит очереди, каноническая
  вместимость склада и клампы стаков, валидация участников, запрет недетерминированных API и запрещённых ссылок
  в `src/Core/Bases/**`.

**Результаты (2026-12-16):**

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений, 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj` — **1662/1662 пройдено** (из них 63 новых `Base*`).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **33/33 пройдено**.
- В `src/Core/Bases/**` нет `System.Random`, `DateTime.Now/UtcNow`, `DateTimeOffset.Now/UtcNow`,
  `Environment.TickCount`, `Guid.NewGuid`, `GetHashCode`, `Math.Pow`, `Math.Exp`, `Godot`, `Console.WriteLine`,
  ссылок на `WorldSimulation`/`SimulationSnapshot`/`SnapshotDigest`; случайность — только
  `DeterministicRandom`/`SeedHelper` с производными тегами `base-*`.

---

## 8. Что НЕ входит в Phase 0

- Интеграция в `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`/golden (`darkspace-snapshot-v8+`),
  команды `CommandType`/`CommandCodec`, хост-авторитарная валидация и сеть (вклад участников — только
  абстрактный локальный API).
- UI и 3D-стройка: режим стройки, превью модулей, курсор/камера, панель базы, HUD энергии/экипажа,
  процедурные иконки и звук, статьи путеводителя.
- Сейв `SaveGame` v2/`SaveMigrations`/`PlayerState`: модуль отдаёт только `BaseSaveState`; подключение к
  общему сейву — следующая фаза.
- Реальный рендер орбит и движение по кеплеровым элементам, взаимодействие с `PlanetTerrain`/`LandingSite`
  (координаты площадки — чистые данные), визуальное истощение жил, реальные столкновения/метеориты и
  пассивные события опасностей (опасности хранятся как данные; урон применяется явно через `ApplyDamage`).
- Фактическое применение `ShipRepairPerTick` к корпусу корабля и стыковка корабля в доке (ангар отдаёт
  `BaseDockInfo` и заправляет топливо; корпус корабля/док-слоты — вне модуля).
- Дроны/автоматизация, чертежи как отдельные предметы (тиры открыты всем, кто заплатил стоимость),
  контракты «Стройка/Снабжение», фракционные/клановые базы, налоги и репутация.
- Производство предметов вне `RecipeCatalog`/`BaseRefiningCatalog`, износ модулей от работы, расход
  энергии на цикл добычи отдельно от тикового потребления, температура/радиация для экипажа.

---

## 9. План встраивания без ломки golden

1. **Только ядро и команды.** Добавить `WorldSimulation.Bases.cs` (partial), команды
   `FoundBase`/`StartBaseModule`/`UpgradeBaseModule`/`DemolishBaseModule`/`ContributeBase`/`TickBase` в
   `CommandType`/`CommandCodec`; состояние баз менять только в тике/командах. Пока в сценарии нет баз, ветка
   не выполняется и старые поля не меняются.
2. **Изолированные сиды.** Все сиды площадок/добычи уже производные (`base-site`, `base-layout`, `base-veins`,
   `base-hazards`, `base-orbit`, `base-restrictions`, `base-mining`); не трогать порядок бросков
   `PlanetGenerator`/`StationMarket`/`MissionGenerator` и базовые 17 товаров.
3. **Снимок — последними полями и новой версией digest.** `BaseSnapshot` добавлять в конец
   `SimulationSnapshot` только с поднятием версии (`darkspace-snapshot-v8+`); пустой список баз в golden
   не меняет старые значения, но хэш/digest пересчитываются и проходят ручное ревью.
4. **Сейв.** `BaseSaveState` встраивается в `SaveGame` v2 вложенным DTO (`schemaVersion = 1`); миграция
   создаёт пустой реестр. В сеть передавать только действия/события, а состояние — через снимок; координаты
   площадок квантовать (широта/долгота/орбита уже округлены до 2 знаков).
5. **UI/сеть после ядра.** Панель базы и 3D-стройка читают только `BaseSnapshot`/`BaseStatsSummary` и шлют
   команды; хост авторитетен, клиенты видят отказы с русскими причинами из `BaseResult`.
6. **Порядок проверок.** Сначала unit-тесты модуля + `dotnet test` обоих проектов; затем ручное ревью
   golden/снимка; затем UI/сеть отдельными коммитами.

---

## 10. Риски и открытые вопросы

1. **Баланс стоимости и времени.** Цены/тики/выработка подобраны как стартовые для плейтеста и собраны в
   одном каталоге `BaseCatalog.BuildDefinitions()`; при изменении каталога нужно обновлять тесты каталога и
   учитывать `schemaVersion` при миграциях.
2. **Нормализация площадок в тестах.** `BaseSite` — запись; тесты могут подменять `Restrictions` через `with`,
   но сохранение перегенерирует площадку из параметров и не хранит подменённые ограничения. Для интеграции
   площадка всегда должна быть результатом `BaseSiteGenerator` (или потребуется сохранять ограничения явно).
3. **Площадка vs планета.** `BaseSiteGenerator` не читает `PlanetData`/`PlanetTerrain`: тип планеты и
   координаты — входные данные; при интеграции нужно связать `bodyIndex` с реальными телами системы и
   проверить, что для газовых гигантов/звёзд вызывается запрет.
4. **Очередь последовательная.** Выполняется только первое задание; при длинной очереди постройка может
   занимать много тиков. Возможны параллельные слоты/ускорение от экипажа в следующих фазах.
5. **Энергия и приоритеты.** Отключение «снизу вверх» с учётом равного приоритета по большему слоту —
   детерминированная эвристика; при плейтесте стоит проверить, не удобнее ли отключать всех потребителей
   ниже порога или вводить батареи/аварийные режимы.
6. **Добыча и истощение.** Жилы статичны и не истощаются; выход зависит от богатства, тира и счётчика цикла
   (сид), но не от запаса. Истощение/визуальные узлы — следующая фаза.
7. **Крафт на складе vs `CraftingRules.TryCraft`.** Крафт базы повторяет правила `CraftingRules` для
   `ItemContainer` склада (личный инвентарь не используется); при изменении рецептов/правил инвентаря нужно
   синхронно проверять тесты баз.
8. **Гарантия «без потери предметов» при сжатии склада.** Вместимость не опускается ниже занятых слотов и
   текущего веса; это может оставлять склад больше номинала после сноса/разрушения склада — компромисс ради
   сохранности ресурсов.
9. **Ремонт модулей без ангара.** Ремонт за железо доступен всегда (чтобы не возникал тупик при разрушенном
   единственном ангаре); ангар отвечает за док/заправку/ремонт корабля (`BaseDockInfo.ShipRepairPerTick`).
   Если нужен ремонт только через ангар — потребуется резервный ангар или иная развязка.
10. **Кросс-платформенный детерминизм.** Используются `Math.Sqrt`/`Math.Round`/`Math.Ceiling`; на одном
    рантайме прогоны идентичны (проверено тестами), для сетевых снимков значения округлять/квантовать.
11. **Стартовое население.** `CreateState` по умолчанию создаёт базу без жителей (`initialPopulation = 0`),
    чтобы пустой форпост не терял мораль до постройки жилья; заселение — через `SetPopulation` или параметр
    `initialPopulation`. Решение о стартовом экипаже при основании базы — за владельцем.
