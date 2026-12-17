# Dark Space — подарки племенам и ответные дары: Phase 0 (ядро)

**Дата:** 2026-12-17
**Статус:** Phase 0 реализована автономно в `src/Core/Gifting/**` (namespace `DarkSpace.Core.Gifting`).
В `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden-снимки, сеть, UI, `SaveGame` и
существующие модули **не интегрирована**; существующие файлы проекта не изменялись.
**Основание:** `ROADMAP.md` («Мелкие взаимодействия, дары, флора и оазисы» → «Подарки племенам и ответные
дары»), `AGENT.md`, `docs/planets-extra-phase0.md` (поселения/культуры/реакции), `docs/inventory-phase0.md`
(предметы/ингредиенты), `docs/npc-interaction-phase0.md` (реакции/тон/жесты), `docs/professions-cooking-phase0.md`
(рецепты), `docs/diary-phase0.md`, `docs/markov-reasoning-phase0.md`, `docs/alien-media-phase0.md`.

---

## 1. Назначение и границы фазы

Phase 0 даёт чистое детерминированное ядро для двух связанных механик:

1. **Подарки поселениям, племенам и NPC** — 12 категорий предметов (еда, фрукты, вода, ресурсы,
   инструменты, украшения, ткань, оружие, артефакты, книги/знания, игрушки, странные предметы),
   ценность/качество/свежесть/уместность, оценка и вручение с исходами
   `Accepted / Delighted / Awkward / Refused / Offended`. Уместность зависит от уровня развития
   (племя, современный город, мегаполис, купол, летающий город, орбитальная/астероидная колония),
   культуры, религии, биома, атмосферы, настроения, репутации, щедрости, истории подарков и оскорблений.
   Воинственные получатели могут счесть «милостыню» оскорблением; теократия/культ Архитектора
   может счесть странный предмет святотатством; примитивные не понимают книги и странные вещи
   (`Awkward`).
2. **Ответные дары** — получатель запоминает подарки в журнале (`GiftLedger`) и **при следующем
   визите/возвращении** отдаёт накопленные дары: редкие ожерелья/амулеты (коллекционные, с историей
   и свойствами), фрукты, травы, местные поделки, тотемы, рецепты, карты, слухи, чертежи, технологии,
   товары. Работают очередь/накопление/лимиты/кулдауны/задержка возврата, забывание при долгом
   отсутствии и ухудшении отношений, а также выбор способа вручения: к кораблю, у входа, в руки.
   Коллекция полученных даров, обменная ценность, репутация, реакции, дневник и заголовки СМИ
   выдаются **как данные**.

**В Phase 0 НЕ входит:**

- UI (панели подарков/коллекции, HUD, журнал, экраны обмена) и 3D-вручение/анимации;
- фактическое списание предметов из инвентаря и выдача награды в `PlayerInventory`/трюм/ровер;
- 3D-выкладывание даров у входа/у корабля и передача в руки (пока только поле `Delivery`);
- интеграция в `WorldSimulation`, снимок, digest, golden, `SaveGame`, сеть и A-Life;
- реальное изменение репутации в `SettlementInstance`, торговля, контракты, миссии;
- запись в дневник, публикация в СМИ и генерация Markov-реплик (ядро отдаёт готовые шаблонные
  тексты, сиды и тон);
- балансные правки и изменение существующих каталогов (`PlanetsExtra`, `Inventory`, `Interaction`).

---

## 2. Файлы и типы

| Файл | Основные типы |
|---|---|
| `GiftingEnums.cs` | `GiftCategory`, `GiftOutcome`, `GiftRefusalReason`, `GiftTechBand`, `GiftReligion`, `GiftAtmosphere`, `ReciprocalGiftKind`, `ReciprocalGiftDelivery`, `GiftLedgerEventKind`, `GiftReactionStyle` |
| `GiftingSeeds.cs` | `GiftingDomain`, `GiftingSeeds` (`Root`, `PackRecipient`, `For`, `BasisPoints`, `Permille`, `Mix`, `ContentVersion`/`RulesetVersion`) |
| `GiftItem.cs` | `GiftItem` (`FromItemDef`, `TryFromItemDef`, `Custom`, `EffectiveValueCredits`, `Clamped`) |
| `GiftRecipient.cs` | `GiftRecipient` (`FromSettlement`, `Clamped`, `TechBand`, `ReactionStyle`, `IsWarlike`) |
| `GiftCatalog.cs` | `GiftCategoryDefinition`, `ReciprocalGiftDefinition`, `GiftCatalog` (категории, виды ответных даров, реакции, шаблоны дневника/СМИ, словари имён/историй, `Validate`) |
| `GiftOffer.cs` | `GiftReactionLine`, `GiftOffer`, `GiftEvaluation`, `CollectedGift`, `GiftCollectResult`, `GiftTickResult` |
| `ReciprocalGift.cs` | `ReciprocalGift` (данные дара, `Clamped`) |
| `ReciprocalGiftPolicy.cs` | `ReciprocalGiftPolicy` (лимиты, задержки, кулдауны, забывание, бюджет, пороги, `Validate`/`Clamped`) |
| `ReciprocalGiftGenerator.cs` | `ReciprocalGiftGenerator.Roll(...)` |
| `GiftLedger.cs` | `GiftLedgerEvent`, `GiftLedgerEntry`, `GiftLedger`, `GiftCollection`, `GiftStats` |
| `GiftState.cs` | `GiftState` (`Create`, `Normalize`, `Clone`) |
| `GiftSaveState.cs` | `GiftSaveState` (JSON schema 1), DTO `GiftLedgerEntrySaveEntry`, `ReciprocalGiftSaveEntry`, `GiftLedgerEventSaveEntry`, `GiftStatsSaveEntry` |
| `GiftService.cs` | `GiftService` (`Offer`, `Give`, `Collect`, `Tick`, `Update`) |

Тесты: `tests/UnitTests/GiftingTestKit.cs` и пять файлов `Gifting*Tests.cs` — **77 тестов**
(`GiftingCatalogTests` — 16, `GiftingOfferTests` — 25, `GiftingReciprocalTests` — 25,
`GiftingSaveTests` — 10, `GiftingForbiddenTests` — 1).

---

## 3. Сиды и детерминизм

`GiftingSeeds.Root(worldSeed) = SeedHelper.Combine(worldSeed, FNV("tribal-gifts"), ContentVersion, RulesetVersion)`.
Тег `"tribal-gifts"` не пересекается с legacy-генераторами и другими модулями Phase 0, поэтому новые сиды
не сдвигают существующие миры и golden-снимки.

Ключ получателя: `PackRecipient(recipientId, slot)` (младшие 56 бит — id, старший байт — слот/секунда).
`GiftingSeeds.For(root, domain, key, purpose, index)` — четырёхшаговое SplitMix64-перемешивание.
Домены: `Offer = 1`, `Reciprocity = 2`, `Identity = 3`. Назначения (`Purpose*`):

| Домен | Назначения |
|---|---|
| Offer | `OfferEvaluate=1`, `OfferJitter=2`, `ReactionLine=3`, `DiaryLine=4`, `MediaHeadline=5`, `NarrativeSeed=6` |
| Reciprocity | `ReciprocalRoll=10`, `Kind=11`, `Rarity=12`, `Name=13`, `Description=14`, `Story=15`, `Property=16`, `Quantity=17`, `Delivery=18`, `Quality=19`, `Payload=20`, `Identity=21`, `GoodsPick=22` |

Каждое решение генератора ответного дара использует собственный `DeterministicRandom`, производный от
отдельного `For(...)`, поэтому изменение одного поля не сдвигает остальные. Системный ГПСЧ, системные
часы, `Guid`, строковые хеши .NET и движок в модуле не используются (проверяется
`GiftingForbiddenTests`). Время передаётся явно (`gameSecond`, `long`).

---

## 4. Подарки и уместность

### 4.1. Предмет-подарок (`GiftItem`)

Поля: `ItemId` (0 — процедурный предмет вне `ItemDefs`), `Name`, `Description`, `Category`, `Rarity`,
`BaseValueCredits`, `QualityPermille` 0…1000, `FreshnessPermille` 0…1000, `Quantity` 1…999.

- `GiftItem.FromItemDef(itemId, quality, freshness, quantity, customName)` / `TryFromItemDef` берут
  предмет из `ItemDefs`, если он `Giftable`, не квестовый и не подарочная коробка; категория
  определяется `GiftCatalog.CategorizeItem(itemId)`.
- `GiftItem.Custom(...)` создаёт процедурный подарок (украшения, книги, игрушки, странные вещи).
- `EffectiveValueCredits = round(BaseValue × Quantity × (0.4 + 0.6·Quality) × FreshnessFactor)`,
  где `FreshnessFactor = 0.35 + 0.65·Freshness` для скоропортящихся категорий (`Food`, `Fruit`, `Water`)
  и `1.0` для остальных. Округление — `AwayFromZero`.

Категории (базовая привлекательность 0…1000 по полосам `Primitive / Developing / Developed / Transcendent`):

| Категория | P / Dg / Dv / T | Флаги |
|---|---|---|
| `Food` | 720 / 600 / 520 / 450 | скоропортится, «милостыня» |
| `Fruit` | 760 / 650 / 560 / 500 | скоропортится, «милостыня» |
| `Water` | 780 / 620 / 500 / 380 | скоропортится, «милостыня» |
| `Resources` | 560 / 560 / 580 / 560 | — |
| `Tools` | 680 / 700 / 720 / 650 | — |
| `Jewelry` | 650 / 620 / 700 / 760 | — |
| `Fabric` | 620 / 560 / 500 / 420 | «милостыня» |
| `Weapons` | 600 / 560 / 540 / 500 | — |
| `Artifacts` | 540 / 640 / 760 / 820 | — |
| `BooksKnowledge` | 300 / 560 / 700 / 760 | знания |
| `Toys` | 720 / 560 / 500 / 450 | «милостыня» |
| `StrangeItems` | 520 / 560 / 620 / 700 | — |

### 4.2. Получатель (`GiftRecipient`)

`GiftRecipient.FromSettlement(settlement, religion?, atmosphere?, mood?, generosity?, reputation?)`
читает `SettlementInstance` (только чтение) и выводит умолчания:

- **Полоса:** Stone/Bronze → `Primitive`; Industrial/Information → `Developing`;
  Interplanetary/Stellar → `Developed`; Architect → `Transcendent`.
- **Религия:** Theocracy/Religious → `Architect`; племя или tech ≤ Bronze → `Ancestors`;
  Nomadic/Pirate → `Void`; Collective → `Sun`; Guild/Corporate/Industrial/Technocratic → `Machine`;
  иначе `None`.
- **Атмосфера:** Oceanic/Jungle → `Breathable`; Rocky/Desert/Ice → `Thin`;
  Volcanic/Toxic/Radioactive → `Toxic`; Exotic → `Dense`; GasGiant → `Supercritical`.
- **Настроение:** Friendly `+200`, Curious `+100`, Wary `−100`, Fearful `−250`, Hostile `−400`.
- **Щедрость:** база культуры (Clan 700, Guild 600, Theocracy 500, Corporate 300, Collective 650,
  Caste 350, Nomadic 550) + поправка типа (Tribal +100, Sprawl −40, …) + экономика (Agricultural/Religious +50,
  Military −60, …), кламп 0…1000.
- **Стиль реакций:** `Primitive`, `Warlike` (Military/Caste/MilitaryAlarm), `Devout`
  (Theocracy/Religious), `Nomad`, `Mercantile` (Guild/Corporate), иначе `Developed`.

### 4.3. Формула уместности (`GiftService.Offer` / `Give`)

Сначала проверяются ранние отказы (`GiftRefusalReason`): руины (`NoInhabitants`), нулевое количество или
пустое имя (`InvalidGift`), испорченный скоропортящийся подарок при свежести `< 150` (`Spoiled`),
репутация ≤ `HostileReputationThreshold` (`Hostile`), репутация ≤ `LowReputationThreshold` (`LowReputation`).

Затем считается сырой балл:

```text
балл = привлекательность категории для полосы
     + (качество − 500) / 4
     + (свежесть − 500) / 4                    (только скоропортящиеся)
     + ценность_для_полосы
     + бонус_редкости                           (Legacy +150, Epic +95, Rare +55, Uncommon +25; у Primitive /2)
     + культура + религия + биом + атмосфера
     + clamp(репутация / 4, −150…+200)
     + clamp(настроение / 5, −200…+200)
     + (щедрость − 500) / 10
     + благодарность / 10 − 80·min(2, оскорбления)
     + штрафы/бонусы уклада и табу
     + дрожание ±25 (детерминированный хеш)
```

- **Ценность:** у Primitive стоимость > 3000 даёт −120 (слишком дорого/подозрительно), ≥ 50 даёт +20;
  у Developing/Developed/Transcendent — `min(120/180/200, value·k/(value + c))`.
- **Культура:** Clan любит еду/фрукты/оружие/украшения; Guild — инструменты/ресурсы/книги;
  Theocracy — артефакты/книги/украшения и не любит оружие/странности; Corporate — ресурсы/инструменты/
  книги/артефакты; Collective — еду/воду/книги/ткань; Caste — оружие/инструменты/украшения;
  Nomadic — еду/воду/ткань/инструменты/карты (вкусовые поправки — в `GiftService`).
- **Религия:** Ancestors — фрукты/украшения/игрушки/странности; Architect — книги/артефакты/инструменты,
  минус оружие; Sun — фрукты/воду/украшения; Void — артефакты/странности, минус еду/воду;
  Machine — инструменты/ресурсы/книги, минус еду/фрукты/воду/игрушки.
- **Биом:** пустыня/лёд/вулкан/токсичные/радиоактивные ценят воду, фрукты, еду и ткани; океан/джунгли —
  наоборот; Exotic ценит странности/артефакты; газовый гигант/орбита — технологии и припасы.
- **Атмосфера:** недышащая (Thin/Vacuum/Toxic/Dense/Supercritical) повышает ценность еды/фруктов/воды
  (+40…+50), тканей (+30), инструментов (+20); дыхаемая — −20 для еды/фруктов/воды.
- **Воинственные:** категории-«милостыня» (еда, фрукты, вода, ткань, игрушки) получают −380
  (риск `Offended`/`Refused` с причиной `WarlikeInsult`); оружие/инструменты/украшения/артефакты +100.
- **Табу:** Theocracy или религия Architect + странный предмет → −280 дополнительно и маркер `Taboo`.

Итог по сырому баллу:

| Условие | Итог | Причина |
|---|---|---|
| `< 200` | `Offended` | `WarlikeInsult` / `Taboo` / `PoorFit` |
| `200…619` и Primitive + `BooksKnowledge`/`StrangeItems` | `Awkward` | `None` |
| `< 380` | `Refused` | `WarlikeInsult` / `Taboo` / `PoorFit` |
| `≥ 720` | `Delighted` | `None` |
| иначе | `Accepted` | `None` |

`AppropriatenessPermille` клампится в 0…1000. Репутационный сдвиг: `Delighted = 20 + балл/25`,
`Accepted = 6 + балл/50`, `Awkward = 1 + балл/200`, `Refused = 0`,
`Offended = −(15 + min(55, (400 − min(балл, 400))/7))` (воинственная «милостыня» ещё −10), затем
уменьшение за повторные подарки (`max(30, 100 − 12·min(6, подарков)) %`) и кламп −100…+100.
Благодарность растёт на `120 + балл/10 + щедрость/20` (Delighted), `60 + балл/20 + щедрость/25` (Accepted),
`15 + балл/100` (Awkward), кламп 0…1000. `Offer` — чистая оценка без мутации; `Give` применяет итог.

### 4.4. Данные реакций, дневника и СМИ

`GiftEvaluation` содержит `Reaction` (`SpeakerRole`, `Tone` из `PlanetsExtra.DialogueTone`, готовый текст),
`DiaryEntry`, `MediaHeadline`, `DecisionHash`, `NarrativeSeed`, `Summary`. Шаблоны — в `GiftCatalog`:
6 речевых стилей × 5 исходов (по 2 варианта), 3 шаблона дневника и по 2 заголовка СМИ на исход.
Плейсхолдеры `{0}` — имя получателя, `{1}` — подарок, `{2}` — локальная соцсеть, `{3}` — фраза итога.
Готовые строки не содержат незаполненных плейсхолдеров (проверяется тестами).

---

## 5. Ответные дары

### 5.1. Политика (`ReciprocalGiftPolicy`)

| Параметр | По умолчанию | Смысл |
|---|---:|---|
| `DelaySeconds` | 900 (15 мин) | дар готов только при следующем визите/возвращении |
| `CooldownSeconds` | 600 (10 мин) | минимальный интервал между постановками в очередь |
| `ForgetAfterSeconds` | 2 592 000 (30 суток) | забывание при долгом отсутствии |
| `MaxPendingPerRecipient` | 4 | лимит очереди ответных даров |
| `MaxRecipients` | 64 | лимит получателей в журнале |
| `MaxHistoryPerRecipient` | 32 | лимит событий истории |
| `MaxCollectionEntries` | 128 | лимит коллекции |
| `BaseReturnPermille` | 700 | доля ценности подарка в бюджет ответных даров |
| `BaseBudgetBonusCredits` | 20 | символический бонус (важен для простых даров племенам) |
| `HostileReputationThreshold` | −600 | враждебный отказ |
| `LowReputationThreshold` | −300 | отказ из-за низкой репутации |
| `ForgetReputationThreshold` | −400 | сброс памяти при ухудшении отношений |
| `MaxBudgetCredits` | 10 000 | потолок накопленного бюджета |
| `QueueCost*` | 16 / 80 / 200 / 400 | стоимость одного ответного дара для Primitive/Developing/Developed/Transcendent |

`Validate()` отвергает некорректные значения, `Clamped()` прижимает их к поддерживаемым пределам
(включая упорядочивание порогов враждебности/низкой репутации). Формулы:
`BudgetIncrement = BaseBudgetBonus + value × (BaseReturnPermille + generosity·250/1000) / 1000`;
`ReadyAt = gameSecond + DelaySeconds` (с защитой от переполнения).

### 5.2. Журнал и накопление (`GiftLedger`)

`GiftLedger` — `SortedDictionary` по `recipientId`; запись `GiftLedgerEntry` хранит контекст получателя,
`GratitudePermille`, `GiftsGiven`, `OffenseCount`, `ReciprocalsQueued`, `LastGiftCategory`,
`TotalOfferedValue`, `ReciprocityBudgetCredits`, последнюю репутацию/настроение/щедрость, секунды
первого/последнего подарка, контакта, визита, постановки и выдачи, очередь `Pending` и историю `History`.

- Принятый/восторженный подарок добавляет бюджет; `Give` сразу пытается поставить один ответный дар в
  очередь (если есть место, бюджет ≥ стоимости и прошёл кулдаун).
- Несколько подарков без ответа накапливают бюджет и очередь (до `MaxPendingPerRecipient`); излишек
  остаётся в бюджете и реализуется в `Tick`/`Update` по кулдауну.
- `Offended` уменьшает благодарность на 150, бюджет на 100, увеличивает `OffenseCount`; при падении
  репутации ниже `ForgetReputationThreshold` память немедленно сбрасывается.
- `Collect` при визите выдаёт все `Pending` с `ReadyAtSecond ≤ gameSecond`, обновляет `LastSeenSecond`
  и `LastVisitSecond`, добавляет дары в `GiftCollection`, начисляет `ReputationBonus`, пишет события
  `Collected`. Способ вручения — `ToShip` / `AtEntrance` / `InHands` (можно переопределить при вызове).
- `Tick`/`Update` забывают получателя при отсутствии дольше `ForgetAfterSeconds` (событие `Forgotten`)
  или при репутации ниже порога (`RelationsWorsened`): очередь отбрасывается, благодарность и бюджет
  обнуляются. Забывание не повторяется, пока память пуста. `Update` дополнительно нормализует состояние.

### 5.3. Генератор (`ReciprocalGiftGenerator.Roll`)

`Roll(worldSeed, recipient, generosityPermille, giftValueCredits, rollIndex, gameSecond, triggerCategory?)`
— чистый детерминированный расчёт.

- **Вид** выбирается взвешенно по таблице каталога (веса по полосам) + поправки культуры (Clan — ожерелья/
  фрукты/поделки/тотемы; Guild — поделки/чертежи/рецепты/технологии; Theocracy — амулеты/тотемы/рецепты;
  Corporate — товары/чертежи/технологии; Collective — рецепты/травы/фрукты; Caste — ожерелья/амулеты/
  тотемы; Nomadic — карты/слухи/травы/поделки), биома/орбиты, щедрости и категории подарка-повода.
  Примитивные не получают технологии/чертежи/товары; развитые чаще дарят технологии, чертежи, товары,
  рецепты, карты и слухи.
- **Редкость:** `roll = BasisPoints(hash)`; `boost = generosity/5 + min(200, value/30) + (80 за
  артефакт/украшение)`; `effective = max(0, roll − min(450, boost))`; пороги:
  `< 150 Legendary`, `< 650 Epic`, `< 1900 Rare`, `< 4500 Uncommon`, иначе `Common`.
- **Коллекционные дары:** ожерелья и амулеты редкости Rare/Epic/Legendary получают `IsCollectible = true`,
  историю (`Story`) и свойство (`PropertyText`) из шаблонов каталога; качество ≥ 600, количество 1.
- **Имя/описание/полезная нагрузка:** словари материалов/эпитетов/предков/фруктов/трав/поделок/тотемов/
  технологий/регионов/ориентиров/слухов. `Recipe` ссылается на реальный рецепт `CookingRecipeCatalog`
  (`Payload` — id рецепта), `Map`/`Rumor`/`Blueprint`/`Technology` дают текстовый `Payload`.
  `ItemId` привязан к `ItemDefs` там, где есть подходящий предмет: фрукты — `PlantFoodId`, травы —
  `PlantsId`, поделки/тотемы — `WoodId`, товары — ресурс из набора; ожерелья/амулеты/знания/рецепты/
  карты/слухи — процедурные (`ItemId = 0`).
- **Ценность** = база вида × множитель редкости (100/130/175/260/400 %) × полоса (80/100/125/160 %) ×
  `(качество + 400)/900` × `(800 + щедрость/2)/1000` × количество.
- **Доставка:** веса по полосе (Primitive чаще `ToShip`/`AtEntrance`, развитые — `InHands`) с поправками
  культуры/класса/вида; все три способа достижимы.
- **Коллекция:** `GiftCollection` хранит полученные дары, считает суммарную ценность, `TradeInValueCredits`
  (60 % — данные для будущего обмена), `CollectibleCount`, `RareCount`, ищет по id.

---

## 6. JSON-состояние (`GiftSaveState`, schema 1)

- `GiftSaveState.ToJson(GiftState)` / `Capture(state).ToJson()` → camelCase, перечисления строками
  camelCase (числовые значения при чтении запрещены), комментарии/висячие запятые допускаются.
  Поля: `schemaVersion`, `worldSeed`, `currentSecond`, `recipients[]` (полный контекст получателя,
  счётчики, секунды, `pending[]`, `history[]`), `collection[]`, `stats`.
- `FromJson(json)` — **структурные повреждения → `InvalidDataException`**: несовместимая версия схемы,
  отсутствие/`null` массивов `recipients`/`collection` или объекта `stats`, `null`-элементы, нулевой
  идентификатор получателя или дара, дубликаты получателей/даров в очереди/коллекции, неизвестные или
  числовые перечисления, пустой/битый JSON.
- `ToState(policy?)` — **клампы и лимиты**: благодарность 0…1000, репутация/настроение ±1000, щедрость
  0…1000, бюджет 0…`MaxBudgetCredits`, счётчики ≥ 0, очереди/история/коллекция усекаются по лимитам
  политики, строки обрезаются (имя 120, описание 400, история 500, свойство 300, payload 400, текст
  события 300), невалидный `ItemId` → 0, количество дара 1…99, качество 0…1000, ценность ≥ 0,
  отрицательные секунды → 0 (служебные «никогда» → −1).
- `TryFromJson(json, out state)` не бросает исключений; `GiftSaveState.ToJson()` проверяет структуру.

---

## 7. API: короткие примеры

```csharp
using DarkSpace.Core.Gifting;
using DarkSpace.Core.Inventory;

// Получатель из поселения PlanetsExtra (только чтение)
GiftRecipient tribe = GiftRecipient.FromSettlement(settlement);
GiftItem water = GiftItem.FromItemDef(ItemDefs.WaterId, qualityPermille: 700, freshnessPermille: 950);

var service = new GiftService(worldSeed);
GiftOffer offer = GiftOffer.Create(tribe, water, gameSecond: 1000);

// Превью без изменения состояния
GiftEvaluation preview = service.Offer(offer);

// Вручение: применяет репутацию/благодарность/память и ставит ответный дар в очередь
GiftEvaluation given = service.Give(offer);
// given.Outcome, given.Reaction.Text, given.DiaryEntry, given.MediaHeadline, given.ReciprocalQueued

// Следующий визит: выдача готовых даров (к кораблю / у входа / в руки)
GiftTickResult tick = service.Update(gameSecond: 2000);
GiftCollectResult collected = service.Collect(tribe.RecipientId, gameSecond: 2000,
    preferredDelivery: ReciprocalGiftDelivery.AtEntrance);
foreach (CollectedGift item in collected.Gifts)
{
    // item.Gift (ReciprocalGift), item.Delivery, item.ReputationDelta
}

// Сейв/восстановление
string json = GiftSaveState.ToJson(service.State);
GiftState restored = GiftSaveState.FromJson(json).ToState(new ReciprocalGiftPolicy());
```

Прямой вызов генератора:

```csharp
ReciprocalGift gift = ReciprocalGiftGenerator.Roll(
    worldSeed, tribe,
    generosityPermille: 700,
    giftValueCredits: 120,
    rollIndex: 0,
    gameSecond: 2000,
    triggerCategory: GiftCategory.Water);
```

---

## 8. План интеграции (следующие фазы)

1. **PlanetsExtra:** в точке контакта/осмотра поселения создавать `GiftRecipient.FromSettlement`
   (с учётом локальной репутации из `SettlementInstance.WithReputation`), применять
   `GiftEvaluation.ReputationDelta` к репутации поселения; `ReactionKind`/`Disposition` уже влияют на
   стиль и настроение. Очередь `Pending` и `GiftCollection` сериализовать в `PlanetsExtraSaveState` или
   в общую секцию сейва.
2. **Inventory:** при вручении списывать `GiftItem.ItemId`/`Quantity` из `PlayerInventory`/трюма
   (проверка веса/слотов — на стороне инвентаря), при `Collect` выдавать физические `ItemId` в
   инвентарь/трюм, а коллекционные и информационные дары (`Recipe`, `Map`, `Rumor`, `Blueprint`,
   `Technology`) класть в коллекцию/дневник/карту. Подарочные коробки `GiftBoxData` могут
   разворачиваться в `GiftOffer`.
3. **Interaction:** связать `GiftEvaluation.Reaction` с `NpcChatInteraction`/`NpcInteractionState`
   (доверие/уважение/тревога), использовать `GiftReactionStyle` вместо обобщённых реплик, а
   `GiftOffer.InPerson` — с жестом «отдать предмет» (`NpcGestureKind.GiveItem`).
4. **Markov:** `GiftEvaluation.NarrativeSeed`, `Reaction.SpeakerRole/Tone` и `DiaryEntry` — вход для
   `MarkovReasoning`/`DiaryMarkovModel`, чтобы перефразировать реакции и записи дневника без потери тона.
5. **Diary:** `DiaryEntry` и `GiftLedgerEvent` — готовые записи для `Diary` (подарок, отказ, оскорбление,
   полученный ответный дар, забывание). Сейчас ничего не записывается автоматически.
6. **Media:** `MediaHeadline` + `GiftRecipient.SocialNetworkName` — готовый заголовок для локального
   СМИ/ленты; при интеграции добавить координаты, дату игрового времени и фильтр по региону.
7. **Снимок/сеть/сейв:** `GiftSaveState` (schema 1) добавляется отдельной секцией `SaveGame` без
   изменения существующих golden-полей; сервер в коопе авторитетно применяет `Give`/`Collect`/`Tick`.
8. **3D/UI:** выдача дара у входа/у корабля/в руки, панель коллекции и обмена, подсказка `E` у
   поселения, показ реакции и заголовка СМИ — presentation-слой поверх готовых данных.

---

## 9. Проверка

| Проверка | Результат |
|---|---|
| `dotnet build DarkSpace.sln -v q` | 0 предупреждений / 0 ошибок |
| `dotnet test tests/UnitTests/UnitTests.csproj` | 5070 зелёных (из них 77 новых `Gifting*`) |
| `dotnet test tests/IntegrationTests/IntegrationTests.csproj` | 44 зелёных |
| Golden/digest/`SimulationSnapshot`/существующие файлы | не менялись |
| Запрещённые API в `src/Core/Gifting/**` | отдельный тест, нарушений нет |

Покрытие новых тестов: каталоги и их валидация, категории/привлекательность, реакции/дневник/СМИ без
плейсхолдеров, религии/биомы/атмосферы, классификация предметов и `GiftItem`, `GiftRecipient.FromSettlement`
и клампы, сиды; уместность для племени/города/мегаполиса/купола/летающего города/орбитальной и
астероидной колонии, культур/религий/биомов/атмосфер, качества/свежести, редкости/ценности, репутации/
настроения, благодарности/оскорблений, воинственных и теократических табу, отказов (руины, порча,
враждебность, низкая репутация, невалидный дар), ослабления репутации за повторы; детерминизм и
достижимость видов/редкостей/коллекционных ожерелий/способов доставки/полезных нагрузок, политика и
клампы, очередь/накопление/кулдауны/лимиты, забывание по отсутствию и репутации, выдача при визите,
предпочтительная доставка, бонус репутации и оценка коллекции, идемпотентность `Update`, сквозной
сценарий с `SettlementGenerator`, одинаковый JSON для одинаковой последовательности; JSON round-trip,
camelCase/строковые enum, клампы/усечения, отклонение битых структур, `TryFromJson`, восстановление
очереди после загрузки.

---

## 10. Риски и ограничения

- **Баланс — стартовый.** Пороги исходов (200/380/720), штрафы (воинственная «милостыня» −380,
  табу −280), стоимость ответных даров (16/80/200/400) и базовая привлекательность подобраны для
  Phase 0; менять формулы следует вместе с тестами и повышением `RulesetVersion`/`ContentVersion`.
- **Часть категорий без предметов инвентаря.** Украшения, книги/знания, игрушки и странные предметы
  пока процедурные (`ItemId = 0`); для выдачи в инвентарь понадобится расширение `ItemDefs` или
  отдельный реестр процедурных подарков.
- **Репутация внешняя.** `GiftService` хранит последнюю известную репутацию и считает дельты, но не
  мутирует `SettlementInstance` и не знает о розыске/фракциях — это задача интеграции.
- **Доставка — данные.** `ToShip/AtEntrance/InHands` не создают объектов в мире; 3D-вручение и
  взаимодействие у входа/корабля — следующая фаза.
- **Забывание и кулдауны привязаны к вызовам `Tick`/`Update`.** Если мир не тикает сервис, память не
  стареет; интеграция должна вызывать `Update(gameSecond)` на игровом тике или при визитах.
- **Строгий JSON.** Неизвестные enum/id и дубликаты отвергаются; новые виды/категории требуют
  обновления каталога и, при изменении семантики, версии схемы.
- **Кросс-платформенная воспроизводимость.** Сиды и арифметика целочисленные/детерминированные; тесты
  проверяют повторяемость на одном хосте, побитовая стабильность между платформами отдельно не
  измерялась (тригонометрия в модуле не используется).
