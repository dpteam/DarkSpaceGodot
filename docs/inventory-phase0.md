# Dark Space — инвентарь и выживание: Phase 0 (ядро)

**Дата:** 2026-12-15
**Статус:** Phase 0 реализована как автономный детерминированный модуль `src/Core/Inventory/**`
(namespace `DarkSpace.Core.Inventory`). **Обновлено 2026-12-16:** модуль интегрирован в игру —
вылазка, рюкзак `I`, склад корабля, скафандр, сбор узлов, крафт, снимок/digest **v9** и сейв v2
(см. `docs/expedition-inventory.md`). Ниже сохранено исходное описание Phase 0 как ядра;
актуальное поведение в игре описано в новом документе.
**Основание:** `ROADMAP.md` (P0.7), `docs/inventory-survival-plan.md`, `AGENT.md`.
**Область изменений:** только новые файлы `src/Core/Inventory/*.cs`, `tests/UnitTests/Inventory*.cs`,
`docs/inventory-phase0.md`.

---

## 1. Что реализовано

- **Каталог предметов** `ItemDefs`: id 0–23 совместимы с базовым `ItemCatalog` (имена/вес/стоимость),
  новые id 24–63 — мультитулы, ресурсы, расходники, модули скафандра и подарочная коробка.
- **Инвентарь и контейнеры** `ItemContainer` / `PlayerInventory` / `InventorySystem`: слоты, стаки, вес,
  быстрые слоты 1–4, активный мультитул и режим, атомарные `add/remove/move/split/drop/use`, перенос
  «инвентарь ↔ трюм корабля / трюм ровера». Любой отказ — `InventoryResult` с `InventoryErrorCode` и русским
  текстом (молчаливых отказов нет).
- **Биомные ресурсы** `BiomeResourceTable`: детерминированные таблицы добычи по `PlanetType` и
  `RollNode(тип, сид, номер узла, тир)`; газовые гиганты не сажаются (пустая таблица, `null`).
- **Среда** `EnvironmentTable` / `EnvironmentProfile`: температура, давление, радиация, токсичность, пыль,
  погода, день/ночь, гравитация — чистые детерминированные функции от типа/температуры/гравитации,
  сида площадки и игрового времени.
- **Выживание** `SurvivalState` / `SurvivalSystem`: здоровье, O2, энергия скафандра, доза радиации,
  температура тела; кислородный баллон, «Конвертор воздуха» (только при `Breathable` и энергии), фильтр,
  обогреватель, охладитель, расходники/батареи/антирад; урон средой; смерть → fail-forward эвакуация
  с потерей 25–50 % ресурсов и шуткой в сообщении.
- **Подарочные коробки** `GiftRegistry` / `GiftBoxData`: упаковка (квестовые и коробки запрещены), дарение
  с проверкой места у получателя (точный текст отказа
  **«У вас чот слишком крупный подарок, почистите инвентарь»**), распаковка с возвратом содержимого,
  атомарность и отсутствие дюпа.
- **Крафт** `RecipeCatalog` / `CraftingRules.TryCraft`: кислородный картридж, батарея, аптечка, фильтр,
  подарочная коробка, мультитулы Mk-II/Mk-III. Без RNG и вероятности провала.
- **Сохранение** `InventorySaveState` + partial `InventorySystem.Persistence.cs`: JSON camelCase,
  инвариантная культура, версия схемы модуля (`schemaVersion = 1`), `FromJson/ToJson`, `FromSave/ReadJson/TryReadJson`
  с валидацией/клампами и отбрасыванием некорректных стеков/подарков.
- **Unit-тесты** `tests/UnitTests/Inventory*.cs` — 55 тестов.

### Файлы модуля

| Файл | Основные типы |
|---|---|
| `InventoryEnums.cs` | `InventoryItemKind`, `ToolTier`, `ToolMode`, `StorageKind`, `InventoryErrorCode`, `WeatherKind`, `GiftWrapKind`, `ConsumableEffectKind`, `SurvivalDeathCause`, `ResourceNodeKind` |
| `ItemDefinition.cs` | `ItemDef`, `ConsumableEffect` |
| `ItemDefs.cs` | статический каталог 64 предметов (id 0–63), константы id |
| `ItemStack.cs` | `ItemStack` (id, count, durability, energy, giftId, extraWeightKg) |
| `InventoryResult.cs` | `InventoryResult`, `InventoryMessages` |
| `ItemContainer.cs` | `ItemContainer` (слоты/вес/стаки, атомарные операции) |
| `PlayerInventory.cs` | `PlayerInventory` (личный контейнер, быстрые слоты, инструмент/режим, `UseSlot`, `DropSlot`) |
| `GiftModels.cs` | `GiftBoxData`, `GiftRegistry` |
| `InventorySystem.cs` | фасад: `Personal`, `ShipHold`, `Rover`, `Gifts`, `Survival`; `Transfer`, `WrapGift`, `UnwrapGift`, `GiveGift`, `UseSlot`, `Craft`, `TickSurvival` |
| `StarterKit.cs` | `StarterKit.CreateNewGame()`, `StarterKit.CreateForSurface(PlanetType)` |
| `BiomeResources.cs` | `BiomeHarvestEntry`, `BiomeResourceRoll`, `BiomeResourceTable` |
| `EnvironmentTable.cs` | `EnvironmentProfile`, `EnvironmentTable` |
| `SurvivalModels.cs` | `SurvivalState`, `SurvivalTickResult`, `EvacuationReport`, `EvacuatedLoss` |
| `SurvivalSystem.cs` | `Tick`, `Evacuate`, `HasModule`, константы правил |
| `Crafting.cs` | `RecipeIngredient`, `RecipeDef`, `RecipeCatalog`, `CraftingRules` |
| `InventorySaveState.cs` | DTO сохранения + JSON camelCase/invariant |
| `InventorySystem.Persistence.cs` | `CaptureSave`, `ToJson`, `FromSave`, `ReadJson`, `TryReadJson` |

---

## 2. Публичный API (кратко)

```csharp
using DarkSpace.Core.Data;
using DarkSpace.Core.Inventory;

// Стартовые наборы
InventorySystem system = StarterKit.CreateNewGame();                    // мультитул Mk-I, аптечка, батарея, баллон, конвертер
InventorySystem barren = StarterKit.CreateForSurface(PlanetType.Rocky); // + кислородный баллон (без конвертера)
InventorySystem earth = StarterKit.CreateForSurface(PlanetType.Oceanic); // + «Конвертор воздуха»

// Инвентарь и быстрые слоты
InventoryResult add = system.Personal.Add(ItemDefs.StoneId, 10);
InventoryResult quick = system.Personal.EquipQuickSlot(slot: 0, quickSlot: 0); // быстрые слоты 0..3 (клавиши 1–4)
InventoryResult mode = system.Personal.SelectToolMode(ToolMode.Scan);          // проверка тира мультитула
InventoryResult use = system.UseSlot(slot: 1);                                  // расходник → эффект на Survival
InventoryResult split = system.Personal.SplitStack(slot: 0, count: 3);
InventoryResult move = system.Personal.MoveSlot(fromSlot: 0, toSlot: 4, count: 3);
InventoryResult drop = system.Personal.DropSlot(slot: 0, count: 1);             // квестовые — отказ

// Переносы между контейнерами
InventoryResult toShip = system.MoveToShip(personalSlot: 0, count: 4);
InventoryResult fromShip = system.MoveFromShip(shipSlot: 0, count: 2);
InventoryResult toRover = system.MoveToRover(personalSlot: 0, count: 3);
InventoryResult fromRover = system.MoveFromRover(roverSlot: 0, count: 1);

// Биомы и среда
IReadOnlyList<int> rocks = BiomeResourceTable.GetResourceIds(PlanetType.Rocky);
BiomeResourceRoll? node = BiomeResourceTable.RollNode(PlanetType.Rocky, siteSeed, nodeIndex, ToolTier.MkI);
EnvironmentProfile env = EnvironmentTable.Resolve(
    PlanetType.Rocky, planetTemperatureC: -40, gravityG: 0.6, siteSeed, simSeconds: 120.0);

// Тик выживания (сам вызовет эвакуацию при Health ≤ 0)
SurvivalTickResult tick = system.TickSurvival(env, dt: 1.0, seed);

// Подарки
InventoryResult wrap = system.WrapGift(new[] { slotA, slotB }, "Записка", GiftWrapKind.NewYear);
InventoryResult give = system.GiveGift(giftSlot, recipientSystem);
InventoryResult unwrap = system.UnwrapGift(giftSlot);

// Крафт
InventoryResult craft = system.Craft(RecipeCatalog.OxygenCartridge, count: 1);

// Сохранение / загрузка (будущий сейв)
string json = system.ToJson();
InventorySystem restored = InventorySystem.ReadJson(json);
bool ok = InventorySystem.TryReadJson(json, out InventorySystem? maybeNull);
```

### Результаты операций

`InventoryResult(Success, Code, Message, ItemId, Count, GiftId)`: при успехе `Code == None`, `Message == ""`;
при отказе — конкретный `InventoryErrorCode` (`TooHeavy`, `NoFreeSlot`, `StackLimitExceeded`, `QuestItemRestricted`,
`ItemNotUsable`, `ItemNotEquippable`, `ToolModeUnavailable`, `NoToolEquipped`, `NotGiftable`, `GiftEmpty`,
`GiftNoteTooLong`, `GiftTooLarge`, `NotGiftBox`, `RecipientInventoryFull`, `CannotGiftToSelf`, `GiftContentsMissing`,
`UnknownRecipe`, `MissingIngredients`, `CraftOutputNoRoom`, `AlreadyAtMaximum`, `SlotOutOfRange`, `EmptySlot`,
`NotEnoughItems`, `IncompatibleStack`, `SameSlot`, `SameContainer`, `InvalidCount`, `InvalidParameter`,
`UnknownItem`, `QuickSlotOutOfRange`, `NotLandable` и т.д.) и русский текст причины.

---

## 3. Предметы и инвентарь

### 3.1. Каталог (`ItemDefs`, 64 предмета, id 0–63)

| id | Категория / назначение |
|---:|---|
| 0–3 | Оружие из `ItemCatalog` (тиры: 0/2 — Mk-I, 1 — Mk-II, 3 — Mk-III), стак 1 |
| 4–7 | Броня, стак 1 |
| 8–11 | Модули корабля, стак 1 |
| 12–15 | Расходники: аптечка (лечение +40), топливный гель (не используется в скафандре), рационы (+10 HP), кофе (+30 энергии); стак 10 |
| 16–19 | Квестовые: нельзя выбросить, подарить, упаковать; стак 1 |
| 20–23 | Реликвии, стак 1 |
| 24–26 | Мультитулы «Архитектор-универсал» Mk-I / Mk-II / Mk-III (энергия 100/150/200, стак 1; Mk-I: `Mining/Harvest/Scan`, Mk-II/III: +`Drill`, тир 1/2/3) |
| 27–53 | Ресурсы: камни, железная руда, никель, медь, редкоземельные металлы, кремний/кварц, дерево, волокно, растения, растительная еда (+8 HP), вода (+4 HP), песок, сырая нефть, лёд, метан, сера, базальт, обсидиан, кислотные реагенты, уранит, кристаллы, изотопы, соль, криосоли, биотоксины, редкие газы, экзотические элементы |
| 54–61 | Расходники: кислородный картридж (+120 с O2), кислородный баллон малый (+600 с O2), батарея скафандра (+50 энергии), антирад (−50 дозы), стимулятор (+20 HP); модули: фильтр, обогреватель, охладитель |
| 62 | «Конвертор воздуха» (модуль скафандра) |
| 63 | Подарочная коробка (вес упаковки 0.2 кг + вес содержимого, стак 1, не giftable) |

`ItemDef`: `Id, Name, Kind, Rarity, WeightKg, StackMax, BaseValue, Tier, ToolModes, Consumable, Giftable,
MaxEnergy, Effect, Description`. Правила стаков: ресурсы — 50 (еда/вода/нефть/лёд/уранит/изотопы и т.п. — по
каталогу), расходники — 10 (баллон — 1), инструменты/оружие/броня/квестовые/коробки — 1.

### 3.2. Контейнеры и правила

| Контейнер | Слоты (по умолчанию) | Вес (по умолчанию) |
|---|---:|---:|
| Личный инвентарь (`Personal`) | 12 (до 48 в сейве) | 25 кг |
| Трюм корабля (`ShipHold`) | 24 (до 64) | 200 кг |
| Трюм ровера (`Rover`) | 8 (до 32) | 60 кг |

- **Стаки:** при добавлении сначала добираются существующие стаки с теми же `(ItemId, durability, energy, giftId,
  extraWeight)`, затем занимаются пустые слоты; количество может занять несколько слотов. Проверка веса и
  слотов выполняется **до** мутации; при отказе предметы не теряются.
- **Вес:** `TotalWeightKg = Count * WeightKg + ExtraWeightKg` (для подарочной коробки `ExtraWeightKg` — вес
  содержимого). Превышение `MaxWeightKg` → `TooHeavy`.
- **Слоты:** нет места → `NoFreeSlot`. `Split` отделяет часть стака в первый свободный слот
  (`NoFreeSlot`/`InvalidCount`). `MoveWithin` умеет переносить в пустой слот, объединять одинаковые стаки
  (до `StackMax`, иначе `StackLimitExceeded`), менять местами разные стаки только целиком (иначе
  `IncompatibleStack`).
- **Быстрые слоты 1–4 (`QuickSlots[0..3]`):** только `Weapon`, `Multitool`, `Consumable`; иначе
  `ItemNotEquippable`. При экипировке мультитула он становится активным (`ActiveToolSlot`), режим по
  умолчанию — первый доступный (`Mining`). `ClearQuickSlot` снимает активный инструмент, если он был в слоте.
  `SelectToolMode` проверяет `ToolModes` тира (`Drill` недоступен Mk-I → `ToolModeUnavailable`; без
  мультитула → `NoToolEquipped`). После удаления/переноса/крафта быстрые слоты санитируются; при обмене/переносе
  ссылки следуют за предметом.
- **Квестовые** нельзя выбросить (`DropSlot → QuestItemRestricted`), подарить или упаковать.
- **Использование** (`UseSlot` / `UseQuickSlot`): расходник/еда списывают 1 единицу и применяют эффект; если
  показатель уже на максимуме → `AlreadyAtMaximum`; предмет без эффекта → `ItemNotUsable`.
- **Перенос** `Transfer(from, slot, count, to)`: атомарный (снимок целевого контейнера, откат при отказе);
  `from == to` → `SameContainer`; подарочная коробка переносится только целиком; при переносе из личного
  инвентаря быстрые слоты обновляются.

---

## 4. Биомные ресурсы (`BiomeResourceTable`)

| Тип планеты | Ресурсы (редкие и требования) |
|---|---|
| `Rocky` (barren) | камни, железная руда, никель, медь, кремний/кварц; **редкоземельные металлы** — редкий, Mk-III, `Mining` |
| `Desert` (дюны) | **песок**, соль, железная руда, кварц, редкие растения; **сырая нефть** — редкая, Mk-II, `Drill`, `Liquid` (в описании — запах тухлых яиц/H₂S) |
| `Oceanic` / `Jungle` (землеподобные) | **дерево, волокно, растения, растительная еда, вода** + немного камня |
| `Ice` | **лёд**, криосоли, железная руда; **метан** — редкий, Mk-II, `Drill`, `Plume` |
| `Volcanic` | **сера** (Mk-II), базальт, железная руда; обсидиан и редкоземы — редкие, Mk-III |
| `Toxic` | **кислотные реагенты**, биотоксины, растения, железная руда; редкие газы — редкие |
| `Radioactive` | **уранит** и изотопы (Mk-II), железная руда; редкоземы — редкие, Mk-III |
| `Exotic` | **кристаллы**, экзотические элементы (Mk-II), редкоземы (Mk-III), растения, изотопы |
| `GasGiant` | таблица пуста, `CanHarvest == false`, `RollNode == null` — не сажается |

`RollNode(type, siteSeed, nodeIndex, toolTier)` использует `DeterministicRandom(SeedHelper.Combine(siteSeed,
"resource-nodes", type, nodeIndex))` с отдельным производным сидом; результат зависит только от аргументов и
содержит `ItemId, Amount, IsRare, RequiredTier, Mode, NodeKind, TierSufficient`.

---

## 5. Среда и выживание

### 5.1. Таблица типов (`EnvironmentTable.Resolve`)

| Тип | База °C | Давл., кПа | Дых. | Рад. | Токс. | Пыль | O2 расх./с | Грав. g | Колеб. день/ночь °C | Погода |
|---|---:|---:|---|---:|---:|---:|---:|---:|---:|---|
| `Rocky` | −40 | 0.3 | нет | 0.02 | 0 | 0.5 | 1.0 | 0.6 | 35 | ясно / пыльная буря |
| `Desert` | +55 | 1.2 | нет | 0.02 | 0 | 0.8 | 1.0 | 0.8 | 40 | ясно / пыльная буря |
| `Oceanic` | +18 | 101.3 | да | 0.01 | 0 | 0.1 | 0.5 | 1.0 | 10 | ясно / дождь |
| `Jungle` | +28 | 103.0 | да | 0.01 | 0.05 | 0.2 | 0.5 | 1.0 | 8 | ясно / дождь |
| `Ice` | −120 | 8.0 | нет | 0.03 | 0 | 0.3 | 1.0 | 0.65 | 25 | ясно / метель |
| `Volcanic` | +320 | 250.0 | нет | 0.08 | 0.4 | 0.6 | 1.0 | 1.3 | 25 | ясно / пепел |
| `Toxic` | +45 | 220.0 | нет | 0.06 | 0.8 | 0.4 | 1.0 | 1.1 | 15 | ясно / кислотный дождь / токсичный туман |
| `Radioactive` | −5 | 15.0 | нет | 0.9 | 0 | 0.5 | 1.0 | 1.0 | 20 | ясно / радиационная буря |
| `Exotic` | +5 | 60.0 | нет* | 0.25 | 0.25 | 0.3 | 1.0 | 0.9 | 30 | ясно / аномальная буря |
| `GasGiant` | −140 | 100000 | нет | 0.2 | 0.1 | 1.0 | 0 | 2.5 | 0 | не сажается |

\* `Resolve(..., bool? breathableOverride)` позволяет климатической модели пометить `Exotic` (и любой другой
тип) как пригодный/непригодный.

- **Погода:** цикл 90 с; выбор и интенсивность (0.35–1.0) — из `SeedHelper.Combine(siteSeed, "weather", cycle,
  type)`; погода меняет температуру, радиацию, токсичность и пыль.
- **День/ночь:** длина суток `180 + hash % 241` с (180–420 с), фаза от `siteSeed`; ночью температура ниже
  на `DayNightSwing`, днём выше на `0.35·DayNightSwing`. Чистые функции `DayCycleSeconds`/`IsNightAt`.
- **Нагрев/охлаждение:** ниже −10 °C требуется энергия `min(4, (−10 − T)·0.012)/с`, выше +45 °C —
  `min(4, (T − 45)·0.01)/с`. `Heater`/`Cooler` снижают расход энергии на 50 %.

### 5.2. Тик выживания (`SurvivalSystem.Tick`)

Константы: `ConverterEnergyPerSecond = 0.2`, `ConverterOxygenRecoveryPerSecond = 4`, `SuffocationDamagePerSecond = 5`,
`RadiationDoseDamageThreshold = 30`, `RadiationHealthDamageFactor = 0.025`, `RadiationGainFactor = 0.25`,
`ToxicityDamageFactor = 1.5`, `FilterToxicityFactor = 0.08`, `FilterDustOxygenFactor = 0.8`
(при `DustLevel ≥ 0.4`), `HeaterEnergyFactor/CoolerEnergyFactor = 0.5`.

1. Газовый гигант → `Valid = false`, сообщение «Газовые гиганты не сажаются…», состояние не меняется.
2. **Кислород/конвертер:** `AirConverterActive = env.Breathable && есть предмет «Конвертор воздуха» &&
   энергия > 0`. Активный конвертер тратит 0.2 энергии/с и восстанавливает O2 на 4 с/с (до `MaxOxygenSeconds`),
   расход баллона 0. Без конвертера/энергии/на непригодной атмосфере O2 падает на `OxygenDrainPerSecond`
   (с фильтром в пыли ×0.8). При O2 = 0 — удушье 5 HP/с.
3. **Энергия:** сначала конвертер, затем обогрев/охлаждение; при нуле энергии обогрев/охлаждение выключены.
4. **Радиация:** `RadiationDose += RadiationLevel·0.25·dt` (0..100); выше 30 — урон
   `(Dose−30)·0.025·dt`. Антирад снижает дозу на 50.
5. **Токсины:** `ToxicityLevel·1.5·dt` без фильтра, `·0.08·dt` с фильтром.
6. **Температура:** без энергии при T < −10 °C урон `(0.4 + (−10−T)·0.02)·dt`; при T > +45 °C —
   `(0.5 + (T−45)·0.025)·dt`; температура тела дрейфует к 36.6 °C или к среде.
7. **Смерть:** при `Health ≤ 0` вызывается `Evacuate`: `EvacuationCount++`, детерминированный
   `DeterministicRandom(SeedHelper.Combine(seed, "evacuation", count))` выбирает 25–50 % и шаблон шутки;
   каждый стак ресурсов (`Resource`) теряет `max(1, count·percent/100)` (квестовые, инструменты, расходники,
   медикаменты сохраняются); здоровье = 100, O2 = Max, энергия = Max, доза = 0, температура тела = 36.6,
   `LastDeathCause` заполняется. Возвращается `SurvivalTickResult` с `Evacuated = true`, `Evacuation` и
   сообщением.

Компонент потери/урона за тик: `OxygenUsed`, `EnergyUsed`, `HealthDamage`, `RadiationGain`, флаги
`AirConverterActive/FilterActive/HeaterActive/CoolerActive`.

### 5.3. Стартовые наборы

- `StarterKit.CreateNewGame()` — мультитул Mk-I, 1 аптечка, 1 батарея, 1 кислородный баллон, 1 «Конвертор
  воздуха» (рекомендация плана — оба предмета сразу), скафандр: 100 HP / 600 с O2 / 100 энергии.
- `StarterKit.CreateForSurface(PlanetType)` — мультитул Mk-I, аптечка, батарея + **кислородный баллон** для
  безвоздушных/barren или **«Конвертор воздуха»** для Землеподобных (`Oceanic`/`Jungle`). Для `GasGiant` —
  `ArgumentOutOfRangeException` (не сажается).

---

## 6. Подарочные коробки

- **Упаковка** `WrapGift(slotIndices, note, wrap, emptyBoxSlot = -1)`: выбираются целые стаки личного
  инвентаря; пустой выбор → `GiftEmpty`; дубли/невалидные слоты/неизвестная обёртка → `InvalidParameter`/`SlotOutOfRange`/`EmptySlot`;
  записка > 240 символов → `GiftNoteTooLong`; квестовый → `QuestItemRestricted`; коробка/не-giftable →
  `NotGiftable`. Вес новой коробки = 0.2 кг упаковки + суммарный вес содержимого (хранится в `ExtraWeightKg`
  стака и пересчитывается при загрузке). Если коробка не влезает по весу/слотам → `GiftTooLarge`, все слоты
  и `NextGiftId` возвращаются как были. `emptyBoxSlot` позволяет использовать пустую крафтовую коробку
  (`GiftId == 0`), не создавая лишнюю упаковку.
- **Дарение** `GiveGift(senderSlot, recipientSystem)`: только подарочная коробка; себе — `CannotGiftToSelf`;
  пустая коробка → `GiftEmpty`; у получателя проверяются слоты и вес. При нехватке — отказ
  `RecipientInventoryFull` с точным текстом **«У вас чот слишком крупный подарок, почистите инвентарь»**;
  коробка остаётся у отправителя, реестры не меняются. При успехе содержимое переносится в реестр получателя
  под новым id, у отправителя запись удаляется.
- **Распаковка** `UnwrapGift(slot)`: пустая коробка → `GiftEmpty`; нет записи в реестре → `GiftContentsMissing`;
  если содержимое не влезает по слотам/весу — `GiftTooLarge`, коробка и реестр остаются нетронутыми
  (снимок слотов + быстрых слотов откатывается). При успехе возвращаются полные стаки с сохранением
  `DurabilityPercent`/`Energy`, запись подарка удаляется — дюпа нет.

---

## 7. Крафт (`RecipeCatalog`, `CraftingRules.TryCraft`)

| id рецепта | Ингредиенты | Результат |
|---|---|---|
| `oxygen-cartridge` | 1 лёд + 1 вода + 1 батарея скафандра | 1 кислородный картридж |
| `suit-battery` | 1 медь + 1 никель + 1 кислотные реагенты | 1 батарея скафандра |
| `medkit` | 2 волокно + 2 растения + 1 кислотные реагенты | 1 аптечка (id 12) |
| `filter` | 2 железная руда + 1 редкоземельные металлы + 1 волокно | 1 фильтр скафандра |
| `gift-box` | 2 волокно + 1 дерево + 1 растения | 1 пустая подарочная коробка (`GiftId = 0`) |
| `multitool-mk2` | 1 Mk-I + 2 железная руда + 1 редкоземельные металлы | 1 мультитул Mk-II |
| `multitool-mk3` | 1 Mk-II + 2 редкоземельные металлы + 1 кристаллы | 1 мультитул Mk-III |

`count` умножает и ингредиенты, и результат. Отказы: `UnknownRecipe`, `MissingIngredients` (с перечнем
недостающих), `InvalidCount` (в том числе переполнение), `CraftOutputNoRoom` (с откатом слотов и быстрых
слотов). Крафт детерминирован, без RNG; при улучшении мультитула быстрый слот/активный инструмент, указывавший
на освободившийся слот, подхватывает новый инструмент.

---

## 8. JSON-сохранение и валидация

`InventorySystem.CaptureSave()` → `InventorySaveState`:

```json
{
  "schemaVersion": 1,
  "catalogVersion": 1,
  "personal": { "capacitySlots": 12, "maxWeightKg": 25, "slots": [ null, { "itemId": 27, "count": 10, ... } ] },
  "shipHold": { ... },
  "rover": { ... },
  "quickSlots": [ 0, 1, -1, -1 ],
  "activeToolSlot": 0,
  "activeToolMode": 2,
  "gifts": [ { "giftId": 1, "wrap": 1, "note": "...", "contents": [ ... ] } ],
  "nextGiftId": 2,
  "survival": { "health": 100, "oxygenSeconds": 600, "maxOxygenSeconds": 600, ... }
}
```

- System.Text.Json, `PropertyNamingPolicy = CamelCase`, `WriteIndented = false`, числа/строки — инвариантная
  культура; `NumberHandling.AllowReadingFromString`, комментарии/висячие запятые допускаются.
- `FromJson`/`ReadJson` бросают `InvalidDataException` на пустой/битый JSON, `null`, массив, отсутствующую или
  несовместимую `schemaVersion`. `TryFromJson`/`TryReadJson` возвращают `false` без исключений.
- Валидация/клампы при `FromSave`:
  - слоты контейнера: capacity клампится (личный 1–48, корабль 1–64, ровер 1–32; `≤ 0` → дефолт), вес —
    в [1; 2000] кг (нечисловой/`≤ 0` → дефолт), список слотов дополняется/обрезается до capacity;
  - неизвестный `itemId`, `count ≤ 0` — стак отбрасывается; `count` клампится в `1..StackMax`; подарочная
    коробка всегда 1 шт.; `durability` 0..100; `energy` 0..`MaxEnergy`; `giftId`/`extraWeight` у не-коробок
    обнуляются;
  - вес: стаки, не помещающиеся в `MaxWeightKg` (в порядке слотов), отбрасываются — инвариант веса сохраняется;
  - подарки: дубли `giftId` и `giftId ≤ 0` игнорируются, `note` обрезается до 240 символов, неизвестный
    `wrap` → `Neutral`, содержимое валидируется теми же клампами; вложенные коробки в содержимом запрещены;
  - коробка с `giftId > 0` без записи в реестре или повторной ссылкой на уже использованный `giftId`
    (анти-дюп) отбрасывается; `extraWeightKg` пересчитывается из реестра;
  - `nextGiftId` поднимается минимум до `max(giftId) + 1`;
  - быстрые слоты: длина/индексы проверяются, невалидные/неподходящие предметы → −1; `activeToolSlot` только
    на мультитул; недоступный режим → режим по умолчанию; `activeToolMode` санитизируется;
  - `SurvivalState.Clamp()`: `MaxOxygenSeconds` (60–3600, дефолт 600), `MaxSuitEnergy` (1–500, дефолт 100),
    `Health` 0–100, `OxygenSeconds` 0..Max, `SuitEnergy` 0..Max, `RadiationDose` 0–100, `BodyTemperatureC`
    [−50; 80], `EvacuationCount` ≥ 0, неизвестный `LastDeathCause` → `None`.

---

## 9. Тесты и результаты

Новые тесты (xUnit, headless, без сети/Godot/`DateTime.Now`/`System.Random`):

- `tests/UnitTests/InventoryTests.cs` — каталог (совместимость id 0–23, тиры/режимы/стаки/квестовые),
  стаки/вес/слоты, атомарные отказы с причинами, `Split`/`MoveWithin`/обмен/слияние, быстрые слоты и режимы
  мультитула, `UseSlot`/`UseQuickSlot`/отказы, `DropSlot` и запрет квестовых, обновление быстрых слотов,
  переносы «инвентарь ↔ корабль/ровер», перенос коробки только целиком.
- `tests/UnitTests/InventorySurvivalTests.cs` — биомные таблицы всех типов (barren/дюны/землеподобные/лёд/
  вулкан/токсичные/радиоактивные/экзотика/газовые гиганты), детерминизм `RollNode` и проверка тира, среда
  всех типов, день/ночь и погода, экстремальные профили, стартовые наборы, O2 600 с на barren и удушье,
  конвертер воздуха (энергия/пригодная атмосфера/отключение), фильтр (токсины/пыль), радиация и антирад,
  обогрев/охлаждение и обморожение/перегрев, смерть → эвакуация с потерей 25–50 % ресурсов и сохранением
  снаряжения/квестовых, отказ на газовом гиганте, детерминизм серии тиков.
- `tests/UnitTests/InventoryGiftCraftTests.cs` — упаковка/распаковка с сохранением свойств и веса без дюпа,
  запреты (квестовые, коробка, длинная записка, пустой/дублирующийся выбор), откат при нехватке веса/слотов,
  точный текст отказа получателю при полном инвентаре/перевесе и сохранение коробки у отправителя, дарение
  себе/не-коробки/пустой коробки, успешное дарение и распаковка получателем, крафтовая пустая коробка,
  отсутствующая запись реестра, детерминизм и все рецепты, отсутствие мутаций при нехватке/неизвестном
  рецепте/некорректном количестве, сохранение быстрого слота при улучшении мультитула.
- `tests/UnitTests/InventoryPersistenceTests.cs` — round-trip JSON (предметы, подарки, быстрые слоты,
  активный инструмент, выживание), camelCase и независимость от ru-RU/Invariant, битый JSON/несовместимая
  схема, клампы количеств/статов/износа/энергии/длины записки/обёртки, отбрасывание неизвестных предметов,
  битых ссылок и дублей подарков, соблюдение лимита веса, детерминизм смешанного сценария с крафтом,
  подарком, переносом, тиками и эвакуацией.

**Результаты (2026-12-15):**

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений, 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj` — **1200/1200 пройдено** (из них 55 новых `Inventory*`).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **24/24 пройдено**.
- В `src/Core/Inventory/**` нет `System.Random`, `DateTime.Now`, `Environment.TickCount`, `Guid.NewGuid`,
  `string.GetHashCode`, `Math.Pow/Exp/Sin/Cos` и ссылок на Godot; случайность только через
  `DeterministicRandom`/`SeedHelper` (эвакуация, узлы ресурсов, погода/фаза суток).

---

## 10. Что НЕ входит в Phase 0

> **Обновление 2026-12-16 (Phase 1).** Пункты 1–4 ниже уже сделаны: модуль подключён к
> `WorldSimulation`/`SimulationSnapshot`/`SnapshotDigest` (схема **v9**, golden
> `8d9780d7b5e11d4e5312a2181fbc1734671879741fbf15a3bcb49fc511e139ff`), появились команды
> `ExpeditionCommand`/`SurfaceMoveCommand` с кодеком и политикой ролей, панель рюкзака `I`
> с быстрыми слотами и HUD скафандра, а `ExpeditionSaveState` вошёл в `SaveGame` v2 с миграцией.
> Что осталось — роверы, оружие/броня, боевые правила, климатическая модель, экран смерти:
> смотрите `docs/expedition-inventory.md`, раздел «Ограничения и риски».

- Интеграция в `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`/golden (`darkspace-snapshot-v8+`) —
  снимок не менялся.
- Команды `CommandType`/`CommandCodec` (`MoveInventoryItemCommand`, `UseItemCommand`, `EquipQuickSlotCommand`,
  `DropItemCommand`, `WrapGiftCommand`, `UnwrapGiftCommand`, `GiveGiftCommand`, `CraftItemCommand` и т.п.) и
  мультиплеерная валидация/хост-авторитетность.
- UI: панель инвентаря (`I`), быстрые слоты HUD, HUD выживания, диалоги подарков/крафта, процедурные иконки,
  звук, новые статьи путеводителя (включая статью про нефть/запах тухлых яиц).
- Сейв `SaveGame` v2/`SaveMigrations`/`PlayerState.Inventory`: модуль отдаёт только собственный DTO
  `InventorySaveState`; миграция и подключение к общему сейву — следующие фазы.
- Генерация/истощение узлов на поверхности (`SurfaceNode`/`ResourceNodeGenerator`), цикл добычи с удержанием,
  износ инструмента за цикл и ремонт, энергия на лазер/скан, твёрдость как время добычи.
- Реальная климатическая модель `AtmosphereProfile` (пока `breathableOverride` — ручной флаг), орбитальное
  вращение планеты (сутки/погода — упрощённые циклы от `siteSeed` и `SimTime`).
- Ровер (движение, батарея, апгрейды), аутпосты/фабрикаторы как объекты мира, продажа ресурсов, контракты
  «Добыча/Снабжение крафтом», праздничный календарь/сезонные обёртки, «почтомат» и подарки НПС.
- Оружие/фауна/урон в бою, навески мультитула, охота и агрессивная фауна.

---

## 11. Риски и открытые вопросы

1. **Стартовый набор:** `CreateNewGame` выдаёт и баллон, и конвертер (рекомендация плана);
   `CreateForSurface` — либо баллон (barren), либо конвертер (землеподобные). Нужен ли выбор набора на шлюзе
   и/или выдача конвертера только при первой высадке на землеподобную — решает владелец.
2. **Потеря при эвакуации:** сейчас теряется доля каждого стака ресурсов `max(1, count·percent/100)`
   (25–50 %), поэтому стак из 1 единицы теряется целиком. Альтернатива — случайные 1–2 стака или потеря
   только «сырья» с сохранением еды/воды; также нужен ли «хардкорный» режим полного провала.
3. **Вес подарочной коробки:** упаковка 0.2 кг + вес содержимого; содержимое хранится в реестре, а вес
   дублируется в `ExtraWeightKg` стака для быстрых проверок и пересчитывается при загрузке. При переносе
   коробки между игроками `giftId` перевыделяется в реестре получателя (анти-коллизии/анти-дюп).
4. **Крафт кислородного картриджа:** рецепт `лёд + вода + батарея` — компромисс плана («лёд/вода + батарея»);
   возможна балансировка (например, электролиз из льда/воды за энергию без батареи).
5. **Пустая подарочная коробка:** крафт создаёт коробку с `GiftId = 0`; упаковка в неё поддерживается через
   `emptyBoxSlot`, распаковка пустой коробки — отказ `GiftEmpty`. Нужно ли разрешать «переупаковку» или
   продажу пустых коробок — открыто.
6. **Фильтр и пыль:** порог `DustLevel >= 0.4` и множитель 0.8 — стартовая эвристика; на `Toxic`/`Volcanic`
   фильтр в основном снижает токсины, а на `Desert`/`Rocky` — расход O2 в бурю.
7. **Погода/день-ночь:** циклы 90 с и 180–420 с — временные константы Phase 0; при появлении климатической
   модели и вращения планеты их следует заменить на производные от `PlanetData`/сайта без изменения API.
8. **Сейв и совместимость:** `CatalogVersion` сохраняется, но пока не используется для миграций; при
   изменении каталога/формул потребуется версия схемы/каталога и миграция. Неизвестные предметы в сейве
   сейчас отбрасываются (а не превращаются в заглушку).
9. **Дублирование `ItemCatalog`:** id 0–23 берутся из базового `ItemCatalog` при статической инициализации
   `ItemDefs` (имя/вес/стоимость/описание); при изменении базового каталога нужно синхронно проверить
   `InventoryTests.ItemDefs_BaseIdsPreserved_NewIdsAndKindsValid`.
10. **Интеграция:** при добавлении полей в `SimulationSnapshot` потребуется новая версия digest и ручное
    ревью golden; Phase 0 специально ничего не меняла в снимке/сети/UI.

---

## 12. Phase 1: статус после интеграции (2026-12-16)

Полная документация фичи — [`expedition-inventory.md`](expedition-inventory.md). Кратко, что изменилось
относительно Phase 0:

- `ExpeditionSnapshot` (рюкзак, склад, быстрые слоты, инструмент, скафандр, прогулка, среда, маска
  добычи, `Revision`) стало полем `SimulationSnapshot.Expedition`; digest — **v9**
  (`darkspace-snapshot-v9`, 12 знаков), reviewed golden
  `8d9780d7b5e11d4e5312a2181fbc1734671879741fbf15a3bcb49fc511e139ff`.
- Команды `ExpeditionCommand` (10 действий) и `SurfaceMoveCommand` проходят через `CommandCodec`,
  `NetCommandHelper` и `RolePolicy` (роль Пилот), UI шлёт только намерения.
- Сбор узлов (`SurfaceYield`): биомный бросок по `(тип, siteSeed, index)`, тир инструмента и режим,
  стоимость энергии 6/12/18, ящик — гарантированный редкозем без инструмента; маска добытого
  хранится по сиду площадки и в сейве.
- Ядро выживания работает в тике прогулки: конвертер (+4 с O2 за 0.2 энергии/с), фильтр, обогрев/охлаждение,
  урон средой, смерть → fail-forward эвакуация с потерей 25–50 % ресурсов и полным восстановлением.
- Сейв: `SaveGame.CurrentVersion = 2`, `ExpeditionSaveState` (`InventorySaveState` + `DepletedSites`),
  миграция v1 → v2, автосейв при возврате на борт и при выходе из игры (только соло).
- UI: панель `I` (РЮКЗАК/ТРЮМ/ФАБРИКАТОР, 4 быстрых слота, продажа, крафт) и приборы скафандра
  в HUD прогулки; `I`/`E` добавлены в статьи путеводителя.
- Что осталось: ровер в снимке/UI, оружие и броня, боевые правила, экран смерти, контрольные точки
  чаще одного раза за вылазку, сетевая проверка дистанции до узла.
