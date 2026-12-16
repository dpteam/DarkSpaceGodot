# Dark Space — религии, культы и верования: Phase 0 (детерминированное ядро)

**Дата:** 2026-12-16
**Статус:** Phase 0 реализована как автономный детерминированный модуль `src/Core/Religion/**`
(namespace `DarkSpace.Core.Religion`). В `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`,
golden-снимки, UI/HUD, `SaveGame`, сеть и лобби **не интегрирована**; существующие файлы не изменялись.
**Основание:** `ROADMAP.md` («Идеи из старого прототипа DarkSpace» → «Религии, культы и верования»;
«Характеры и политика NPC»; «Отношения рас и авторитет»; «Сохранения/Храм»),
`docs/law-npc-phase0.md`, `docs/clans-phase0.md`, `docs/planets-extra-phase0.md`,
`docs/station-hub-world.md` (Храм «Вселенское Православие» и «Тихий груз»), `docs/save-rituals.md`, `AGENT.md`.
**Область изменений:** только новые файлы `src/Core/Religion/*.cs`, новые тесты
`tests/UnitTests/Religion*Tests.cs` (+ `ReligionTestKit.cs`) и этот документ.

---

## 1. Назначение и границы фазы

Phase 0 даёт автономное ядро верований: религии и пантеоны, догматы, ценности и табу, праздники и обряды,
организации (храмы/соборы/святилища/монастыри/секты/миссионерские ордена), экономику и политику религии,
веру NPC/поселений, отношения религий между собой, слухи/проповеди/обращения/схизмы и JSON-состояние.

**В эту фазу НЕ входит:**

- интеграция в `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden-снимки, `SaveGame`;
- тик мира, выдача команд и уведомлений, реальное влияние на цены/миссии/диалоги/розыск в симуляции;
- UI/HUD/хаб, 3D-храмы, сцены и озвучка проповедей;
- сеть (`RoomHost`, `WorldMeta`) и синхронизация веры в комнате;
- изменение существующих модулей: `Factions`, `Npc`, `PlanetsExtra`, `Law`, `Clans` (только чтение и
  совместимость по смыслу: `FactionId`, `SettlementCulture.Theocracy`, Храм станции и «Тихий груз»);
- изменение `StationMarket`/реальных контрактов: «десятина», цены и модификаторы возвращаются как данные.

---

## 2. Архитектура и файлы

| Файл | Основные типы |
|---|---|
| `ReligionEnums.cs` | `ReligionArchetype` (12), `DeityKind` (9), `DeityDomain` (13), `ReligionOrganizationKind` (8), `ClergyRank` (6), `RitualKind` (11), `RitualEffectKind` (9), `FaithStance` (6), `HeresyKind` (4), `ReligionRelationKind` (6), `FaithReactionKind` (9), `FaithEventKind` (9), `FaithTone` (7), `HolidayKind` (7), `ReligionEventKind` (9), `WantedFaithPolicy` (4), `ReligionErrorCode` (17) |
| `ReligionSeeds.cs` | `ReligionSeedPurpose` (32), `ReligionSeeds` (`Root`, `For`, `Permille`, `Range`, `PackPair`, `Select`, `Mix`) |
| `ReligionResult.cs` | `ReligionResult`, `ReligionResult<T>`, `ReligionMessages` |
| `ReligionDefinitions.cs` | `ReligionLimits`, `DeityRelation`, `DeityDef`, `DogmaDef`, `SacredSymbolDef`, `HolidayDef`, `RitualEffect`, `RitualDef`, `ReligionDef`, `ReligionText`, `ReligionTextRules` |
| `ReligionCatalog.cs` | `ReligionArchetypeDefinition` (12 архетипов), `RitualTemplate` (11 обрядов), `ClergyRankDefinition` (6), `ReligionOrganizationKindDefinition` (8), `ReligionCatalog` (пулы имён, эпитетов, догматов, ценностей, табу, праздников, символов и палитры) |
| `ReligionNameGenerator.cs` | `ReligionNameGenerator` (имена религий, божеств, организаций, служителей, символы), `ReligionGenerationRequest` |
| `ReligionGenerator.cs` | `ReligionGenerator` (`Generate`, `GenerateBatch`, `PickArchetype`) |
| `ReligionOrg.cs` | `ClergySlot`, `ReligionEconomy`, `ReligionPolitics`, `ReligionScandal`, `RaceFaithView`, `ReligionOrg`, `ReligionOrgRules` |
| `ReligionOrgGenerator.cs` | `ReligionOrgGenerator`, `ReligionOrgGenerationRequest` |
| `RitualSystem.cs` | `HolidayOccurrence`, `ReligionCalendar`, `RitualContext`, `RitualOutcome`, `RitualSystem` |
| `FaithProfile.cs` | `FaithProfile`, `FaithGenerationRequest`, `FaithProfileGenerator`, `SettlementFaith`, `FaithReaction`, `FaithReactionContext`, `FaithReactionRules`, `FaithEffects`, `FaithRules` |
| `ReligionRelations.cs` | `ReligionRelationEntry`, `ReligionRelationsRules`, `ReligionRelations` |
| `ReligionEvents.cs` | `ReligionEvent`, `ReligionEventGenerator` |
| `ReligionState.cs` | `ReligionSnapshot`, `ReligionState`, `ReligionStateFactory`, `ReligionSummary` |
| `ReligionSaveState.cs` | `ReligionSaveState`, `ReligionCodec`, `ReligionOrgCodec` |

Тесты (новые файлы, 125 кейсов): `ReligionCatalogTests`, `ReligionGeneratorTests`, `ReligionOrgTests`,
`ReligionRelationsTests`, `ReligionRitualTests`, `ReligionFaithTests`, `ReligionPersistenceTests`,
`ReligionEventsTests`, `ReligionSourceTests` + `ReligionTestKit`.

---

## 3. Каталоги и формулы

### 3.1. Архетипы религий (12)

`Monotheism`, `Polytheism`, `Animism`, `AncestorCult`, `ArchitectCult` (Вселенское Православие),
`MachineCult`, `VoidCult`, `ScientificAtheism`, `Syncretism`, `MysteryCult`, `HeroCult`, `PilgrimWay`.
У каждого: пантеон (виды божеств и диапазон численности), пул сфер, префиксы/суффиксы имён и эпитеты,
догматы (3–4), допустимые праздники и организации, мотивы символа, фракции-покровители и четыре оси:

- `Purity` — строгость 0…1000; `Militancy` — воинственность; `Mysticism` — мистичность;
- `Missionary` — миссионерство; `TithePermille` — базовая десятина 0…300.

Численность пантеона: монотеизм — ровно 1, научный атеизм — 0, политеизм — 3…7, синкретизм — 2…6,
остальные — 1…5 (явно заданное `DeityCount` клампится в 0…12 и уважается).

### 3.2. Догматы, ценности, табу, символы

- `DogmaDef`: заголовок из общего пула (`О начале`…), текст из пула архетипа, `Severity` — тяжесть нарушения.
- `Values` (2–5 из 12), `Taboos` (2–3 из 12 общих табу).
- `SacredSymbolDef`: глиф, мотив архетипа, толкование, два hex-цвета из палитры из 10 (основной ≠ дополнительный).

### 3.3. Праздники и календарь

Год — 360 дней (`ReligionLimits.DaysPerYear`). Праздник: тип (`HighHolyDay`, `Fast`, `Harvest`,
`Remembrance`, `Pilgrimage`, `Initiation`, `Mystery`), день года 0…359, длительность 1…5 (главный — 2).
У религии 2–6 праздников; стартовые дни уникальны (при коллизии день сдвигается на следующий свободный).
`ReligionCalendar`:

- `DayOfYear(epochDay)` — неотрицательный остаток; `YearOf` — floor-деление; `DayInEpoch(year, day)`;
- `ActiveHoliday(religion, epochDay)` — праздник с учётом длительности (в т.ч. переход через конец года);
- `BuildYear(religion, yearIndex)` — расписание года, отсортированное по дню;
- `NextHoliday(religion, epochDay)` — текущий активный или ближайший будущий.

### 3.4. Обряды (11) и их требования

`Prayer`, `Sacrifice`, `Pilgrimage`, `Fast`, `Festival`, `Initiation`, `Wedding`, `Funeral`,
`Inquisition`, `Procession`, `Tithe`. У религии 6–9 обрядов (молитва всегда включена).
Базовые требования шаблона масштабируются религией:

```
MinPiety    = clamp(template.MinPiety + (Purity − 500) / 4, 0, 1000)
MinCredits  = template.MinCredits × (1000 + TithePermille) / 1000
MinSanctity = template.MinSanctity > 0 ? clamp(template.MinSanctity + (Purity − 500) / 10, 0, 1000) : 0
эффект Piety = template.Amount + (Mysticism − 500) / 10
```

Проверки `RitualSystem.CanPerform`: соответствие веры профилю, `EffectiveDevotion ≥ MinPiety`,
участники, товары, кредиты (для десятины — `max(MinCredits, OfferingCredits)`), храм, праздничный день,
святость организации, для инквизиции — `Militancy ≥ MinInquisitionMilitancy` (300), кулдаун по
`LastRitualDay`. `Perform` применяет эффекты к верующему и организации:

- `Piety/Doubt` — к профилю; `Sanctity` — к святости организации; `Reputation` — к отношению к игроку;
- `Wanted`, `Morale`, `Health`, `Goods` — как данные итога; `Tithe` переносит десятину в казну;
- в праздник `Festival`/`Procession` положительные эффекты усиливаются на 25 %.

### 3.5. Организации, экономика и политика

`ReligionOrg`: вид (8 из каталога), имя вида «Собор Последнего Света», прихожане, послушники,
6 рангов духовенства со счётчиками и влиянием (`DistributeClergy` по долям permille каталога),
экономика, политика, святость, коррупция, миссионерская активность, политика по розыску, отношение
к игроку, отношения к 4 расам и история скандалов (до 24).

```
NetIncome           = DonationsPerMonth + TradeIncome − Upkeep
TitheAmount(c, r)   = c × clamp(r, 0, 300) / 1000
MonthlyDonations(f, r) = f × r / 100
SanctityAfter(base, corruption, scandal) = clamp(base − corruption/2 − scandal/4, 0, 1000)
скандал: открытый  → Sanctity −= sev/2, Corruption += sev/3
         замолчанный → Sanctity −= sev/4, Corruption += sev/2
```

`WantedPolicyFor`: `Hunt` при `Militancy ≥ 700` и святости ≥ 500; `Report` при `Militancy ≥ 500` и
святости ≥ 300; `Shelter` у мистических и «пустотных»/синкретических/паломнических вер; иначе `Neutral`.

### 3.6. Отношения религий

`ReligionRelationsRules.BaseScore(a, b)` — симметричная таблица 12×12: монотеизм против монотеизма −300
(соперничество за одного Творца), Архитектор↔Машинный культ +500, Архитектор↔Пустота −400,
монотеизм↔атеизм −450, синкретизм дружелюбен к большинству, научный атеизм конфликтен с мистериями.
`KindFromScore`: ≥600 союз, ≥300 дружелюбие, ≥−99 нейтралитет, ≥−299 прохлада, ≥−599 вражда, иначе анафема.
`ReligionRelations` хранит канонические пары, умеет `Get/GetKind/Set/Adjust/MarkSchism`, `Clone/Normalize`,
`Build` по набору религий и `RefreshDiplomacy` (союзы и конфликты организаций из матрицы).

### 3.7. Вера NPC и поселений

`FaithProfile`: набожность, сомнения, тайная/открытая/раскольничья ересь, десятины, обряды, паломничества,
терпимость.

```
EffectiveDevotion = clamp(Devotion − Doubt/2, 0, 1000)
Stance: ≥800 Zealot, ≥600 Devout, ≥350 Observant, ≥150 Lukewarm, иначе Doubting (ересь → Heretical)
DenunciationRisk: Secret = sev/2, Open = 300 + sev/2, Schismatic = 500 + sev/2
```

Генерация: `Devotion`, `Doubt`, `Tolerance` от `(worldSeed, faithSeed, religion)`; ересь — при
`Doubt ≥ 450` и броске < 380 permille (вид по броску). `FaithReactionRules.Evaluate` считает реакцию по
событию (`SharedFaith`, `PlayerTithed`, `PlayerDesecrated`, `PlayerWanted`, `PlayerHeretic`,
`PlayerPilgrim`, `PlayerHelpedClergy`, `FestivalDay`, `FirstContact`), умножает на фактор ступени веры
(Zealot 150 %, Lukewarm 70 %), учитывает терпимость, воинственность и мистичность религии, а научный
атеизм насмехается над паломниками; возвращает вид, тон, сдвиги репутации/набожности/подозрения и реплику.

`FaithRules.BuildEffects` даёт данные для экономики, миссий, розыска и диалогов:
`MarketModifierPermille`, `MissionModifierPermille`, `WantedSensitivityPermille`, `ShelterChancePermille`,
`TitheExpectationCredits`, `Tone`; политика `Shelter` организации добавляет шанс укрытия.
`SettlementFaith` описывает религиозную картину поселения: доли веры, напряжение и отношение к игроку.

### 3.8. События, слухи и схизмы

`ReligionEventGenerator` детерминированно выдаёт проповеди, обращения, слухи, паломничества, реформы,
чудеса, скандалы, инквизиции и расколы (тексты с плейсхолдерами `ReligionText`), не мутируя религию и
организацию. `EvaluateSchism` запрещает раскол «мягким и сплочённым» верам (`Purity < 500` и
`Militancy < 400`), иначе бросает порог от `Purity`, `Mysticism` и дня.

### 3.9. Детерминизм и сиды

`ReligionSeeds.Root(worldSeed, contentVersion = 1)` = `Combine(worldSeed, "religion", contentVersion)`,
`For(root, purpose, key, epoch, index)` — SplitMix64-каскад, `Select` — выбор k различных индексов без
повтора. Запрещены `DateTime.Now/UtcNow`, `System.Random`, `Guid`, `GetHashCode`, `Environment.TickCount`,
Godot-типы и строковые хеши платформы; тест `ReligionSourceTests` сканирует исходники модуля и проверяет
отсутствие этих токенов и отсутствие ссылок на модуль вне `src/Core/Religion`.

---

## 4. API (кратко)

- **Генерация религии:** `ReligionGenerator.Generate(ReligionGenerationRequest)`, `GenerateBatch(request, n)`,
  `PickArchetype(...)`; воспроизводимость по `(worldSeed, race, faction, citySeed, religionSeed)`.
- **Организация:** `ReligionOrgGenerator.Generate(ReligionOrgGenerationRequest)`.
- **Обряды:** `RitualSystem.CanPerform/Perform/RequiredCredits`, `ReligionCalendar.*`.
- **Вера:** `FaithProfileGenerator.Generate`, `GenerateSettlementFaith`, `FaithReactionRules.Evaluate`,
  `FaithRules.BuildEffects`, `ReligionOrgRules.*`.
- **Отношения:** `ReligionRelations.Build/Get/Set/Adjust/MarkSchism/Normalize`.
- **События:** `ReligionEventGenerator.Generate/GenerateEvent/EvaluateSchism`.
- **Состояние и сейв:** `ReligionState` (`AddReligion`, `RegisterOrganization`, `AttachFaith`,
  `AdvanceDays`, `RefreshDiplomacy`, `CaptureSnapshot`, `Clone`, `Normalize`),
  `ReligionStateFactory.Create(worldSeed)`, `ReligionSaveState` (схема 1, camelCase, строковые enum,
  версия контента, лимиты, `FromJson`/`ToJson`/`TryFromJson`/`FromState`/`ToState`),
  `ReligionCodec`, `ReligionOrgCodec`.
- **Ошибки:** `ReligionErrorCode` и `ReligionMessages` (русские тексты, без исключений на потоке данных).

Базовое состояние `ReligionStateFactory.Create` строит по одной религии и организации на 6 фракций,
по 2 профиля веры и матрицу из 15 пар — удобная точка входа для будущей интеграции и golden-тестов.

---

## 5. Что проверяют тесты (125 кейсов)

- каталог: полнота и порядок всех перечислений, уникальность названий/догматов/обрядов/символов, суммы долей
  духовенства, допустимые цвета и диапазоны;
- генерация: детерминизм от сида, чувствительность к миру/расе/фракции/городу, все 12 архетипов,
  границы пантеона, уникальные имена божеств и корректные связи, обряды/праздники/догматы/символы,
  пакетная генерация, фракционные предпочтения, нормализация битой религии;
- организации: детерминизм, иерархия духовенства, экономические формулы, политика, святость/коррупция,
  скандалы, отношения к расам, нормализация;
- отношения: пороги стойкостей, симметрия, ключевые пары, симметричные запросы, клампы, раскол, JSON,
  союзы/конфликты организаций;
- обряды: календарь (в т.ч. отрицательные дни и переход через год), требования, эффекты, праздничный бонус,
  кулдауны, десятина в казну, инквизиция, чужая вера, исключения на null;
- вера: ступени, ересь, риски, детерминизм генерации, реакции (общая вера/осквернение/розыск/терпимость/
  фанатизм/насмешка атеизма) и эффекты;
- JSON: round-trip состояния и снимка, несовместимые версии схемы и контента, битые данные, лимиты,
  дубликаты, кодеки одной религии/организации, отсутствие интеграции и запрещённых API.

---

## 6. План интеграции (следующие фазы)

1. **Снимок и сейв:** добавить аддитивный `SaveGame.Religion` на базе `ReligionSaveState` (схема 1) и
   `ReligionStateFactory.Create(worldSeed)` при новом мире; `ReligionSnapshot.Digest` — в общий дайджест.
2. **Тик и A-Life:** продвигать `EpochDay`, генерировать `ReligionEvent` для летописи/новостей, гонять
   `RefreshDiplomacy` и скандалы как часть A-Life Phase 3.
3. **Храм станции и «Тихий груз»:** связать `RitualSystem` и `FaithRules` с `StationHubController`/`SavePoint`
   (Храм «Вселенское Православие»), крестик пилота — как внешний фактор веры, а не часть ядра.
4. **Экономика и миссии:** применять `TitheAmount`, `MarketModifierPermille`, `MissionModifierPermille`
   на уровне `StationMarket`/контрактов; храм — источник десятин и паломнических заказов.
5. **Диалоги и NPC:** передавать `FaithProfile`/`FaithReaction` в `NpcDialogue` (тон, реплика), учитывать
   веру в реакциях на игрока, розыск и репутацию рас.
6. **UI:** панель веры, календарь праздников, статус благословения/ереси, список храмов и скандалов —
   только чтение из снимка, без мутаций мира из UI.
7. **Сеть:** синхронизировать `ReligionSaveState` и события как хост-авторитарные данные комнаты.

---

## 7. Ограничения, риски и решения

- **Только новые файлы.** Существующие ядро/тесты/документы не изменялись (проверяется diff'ом коммита).
- **Детерминизм.** Нет системных часов, `System.Random`, `Guid`, `GetHashCode`; все броски — stateless-хеши.
- **Совместимость.** Используется только `FactionId` из `DarkSpace.Core.Factions` (чтение); связь с NPC,
  поселениями и розыском — по смыслу (индексы рас, `WantedFaithPolicy`), без ссылок на их типы.
- **Риск баланса.** Оси/формулы подобраны по лору и требуют тюнинга после интеграции; тесты фиксируют
  инварианты и границы, а не конкретные числа конкретного сида.
- **Риск масштаба.** Полный контент (3D-храмы, реальные обряды в мире, UI) сознательно вынесен за Phase 0.
