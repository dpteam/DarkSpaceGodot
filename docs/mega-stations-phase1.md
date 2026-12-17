# Dark Space — мега-станции Phase 1: процедурные многоэтажные станции с обязательными службами и тайнами

**Дата:** 2026-12-17
**Ветка:** `zz/stations-mega` (HEAD `2f0960a`)
**Движок:** Godot **4.7.1** stable (.NET), C# 12, `net8.0`, PS1 640×480, детерминированное ядро `DarkSpace.Core`.
**Статус:** Phase 1 реализована: чистое детерминированное ядро `src/Core/Station/Mega/**`
(namespace `DarkSpace.Core.Station.Mega`), бесшовная привязка `MegaStationSeamlessBinding`
(якоря/LOD/цели/бюджеты для `DarkSpace.Core.Seamless`), UI-карта станции
`src/UI/Gameplay/Hub/StationMegaMapPanel.cs`, безопасная интеграция в `StationHubController`
(клавиша `M` в хабе), 82 тест-кейса `tests/UnitTests/MegaStationTests.cs` и этот документ.

> **Phase 1.5 (`docs/mega-stations-phase1.5.md`):** стартовая/текущая станция теперь всегда получает
> крупный план (`Grand`/`Megastructure`) через `StationMegaIntegration`; `StationHubView` показывает
> процедурное имя/тир/население/палубы/комнаты/службы/тайны и подсказку `КАРТА СТАНЦИИ (M)`, карта
> открывается по `M` и `D-pad вправо`. Историческое описание ниже относится к исходной Phase 1.
>
> Существующий `StationGen` (Phase 0), `StationHubView` (3D-хаб) и legacy-генераторы **не изменялись**.
> `SettingsPanel*`, `Tts*`, `UniverseMap*`, `MainMenu*`, `docs/README.md`, `README.md`, `MEMORY.md`,
> `ROADMAP.md`, `src/Core/Simulation/**`, golden-снимки — вне изменений. Golden-снимки не сдвигаются:
> тег сидов мега-станций изолирован (`"megastation-v1"`).

---

## 1. Что даёт Phase 1

- **Масштаб:** 3–12 палуб (плюс редкая скрытая палуба в пределах лимита 12) и 30–260 комнат:
  - Outpost — 3–5 палуб, от 30 обычных комнат;
  - Standard — 5–7 палуб, от 46 обычных комнат;
  - Grand — 7–10 палуб, от 78 обычных комнат;
  - Megastructure — 9–12 палуб, от 132 обычных комнат (с бонусами техов/богатства/типа — до ~236 обычных + скрытые комнаты, на практике 140–234).
- **55 типов комнат** (службы, торговля, доки, верфь, медицина, жильё, досуг, храм, гидропоника,
  обсерватория, реактор, инженерия, склады, охрана, техтоннели и 7 тайных типов).
- **Гарантированные службы** на каждой станции (10 обязательных), всегда достижимые от дока.
- **Тайны в духе «Хогвартс/данж в космосе»:** скрытые комнаты, вентиляционные лабиринты, запертые
  хранилища, контрабандные тайники, тайные торговцы, терминалы-головоломки, лорные святилища,
  «неправильные» двери/лифты, граффити-подсказки, культовые залы и редкий секретный этаж.
- **Навигация:** палубы с кодами `A..L`, комнаты с кодами `A-01`, темы палуб, указатели со стрелками,
  слухи, новости, маршрут по графу, иконки/легенда, «вы здесь», туман неизвестности (`???`).
- **Стриминг/LowSpec:** детерминированный план чанков и бюджетов (LowSpec / Balanced / High) + FIFO-кэш планов по сиду.
- **Адаптер к текущему 3D-хабу:** привязка зон (`concourse`, `gate_hall`, `mission_office`, `bar`, `chapel`,
  `crew_quarters`) и слоты-якоря интерактивов (`boarding_gate`, `mission_terminal`, `npc:clerk`, `refuel_kiosk`, …).
- **UI-карта станции:** полноэкранная PS1-панель 640×480, открывается в хабе клавишей `M`.
- **Бесшовный мир (`AGENT.md` §3.2):** станция — реальный объект космоса (`AnchorKind.Station`),
  палубы/комнаты/чанки/док — якоря `InteriorRoom` с метрами через `SeamlessUnits`, цели
  `SeamlessStreamTarget` для `SeamlessStreamingPlanner` и бюджеты `SeamlessStreamingBudget`;
  никаких новых сцен, загрузочных экранов и телепортов.

---

## 2. Архитектура и файлы

### 2.1. Ядро (`src/Core/Station/Mega/**`, namespace `DarkSpace.Core.Station.Mega`)

| Файл | Основные типы | Назначение |
|---|---|---|
| `MegaStationEnums.cs` | `MegaStationTier`, `StationServiceKind`, `MegaRoomKind`, `StationRoomCategory`, `StationConnectionKind`, `StationDeckTheme`, `StationSecretKind`, `StationSecretDetection` [Flags], `StationSecretRewardKind`, `StationQualityProfile` | Стабильные enum-ы плана и сохранений |
| `MegaStationSeeds.cs` | `MegaStationDomain`, `MegaStationSeeds` (`Root`, `PackLocation`, `For`, `BasisPoints`, `Mix`) | Изолированные stateless-сиды (`"megastation-v1"`, content/ruleset версии 1) |
| `MegaRoomDefinitions.cs` | `MegaSlotSpec`, `MegaRoomDefinition`, `MegaRequiredRoom`, `MegaRoomWeight`, `MegaStationProfile` | Модели каталога |
| `MegaStationCatalog.cs` | `MegaStationCatalog` | 55 комнат, 9 профилей типов станций, 10 обязательных служб, темы палуб, якоря хаба |
| `MegaStationModels.cs` | `StationSlot`, `StationRoom`, `StationDeck`, `StationConnection`, `StationSecret`, `StationRumor`, `StationNewsItem`, `StationSign`, `MegaStationStreamChunk`, `MegaStationStreamingPlan`, `MegaStationPlan` | Иммутабельные по смыслу модели плана + `ComputeRoute` (BFS) |
| `MegaStationConfig.cs` | `MegaStationConfig` | Лимиты 30–260 комнат, 3–12 палуб, 3–16 тайн, `Validate`/`Clamped` |
| `MegaStationText.cs` | `MegaStationText` (internal) | Топонимы, позывные, религии, названия/описания палуб, шаблоны подсказок, слухов, новостей |
| `MegaStationSecrets.cs` | `SecretDetectionContext`, `SecretDiscoveryResult`, `MegaStationSecrets` | Чистые правила обнаружения и открытия тайн |
| `MegaStationGenerator.cs` | `MegaStationRequest`, `MegaStationGenerator` (`Generate`) | Детерминированная генерация всего плана |
| `MegaStationValidator.cs` | `MegaStationValidator`, `MegaStationValidationResult` | Валидатор метаданных, геометрии, связности, служб, тайн, слухов, указателей, стриминга |
| `MegaStationState.cs` | `MegaStationState`, `MegaStationStateSaveState` | Состояние исследования + JSON schema 1 (клампы/битые данные) |
| `MegaStationStreaming.cs` | `MegaStationStreamingBuilder` (internal) | BFS-ранжирование, чанки по палубам, LOD и бюджеты |
| `MegaStationHubAdapter.cs` | `MegaHubMappingStatus`, `MegaHubRoomMapping`, `MegaHubAnchor`, `MegaStationHubPlan`, `MegaStationHubAdapter` | План адаптации к текущему 3D-хабу |
| `MegaStationCache.cs` | `MegaStationPlanCache` | Потокобезопасный FIFO-кэш планов (по сиду и настройкам) |
| `MegaStationSeamless.cs` | `MegaStationSeamlessRole`, `MegaStationSeamlessAnchor`, `MegaStationSeamlessLink`, `MegaStationSeamlessBinding` | Бесшовная привязка: якоря станции/палуб/комнат/чанков/дока, метры→а.е., цели LOD/стриминга, линки переходов, бюджеты `SeamlessStreamingBudget` |

### 2.2. UI и интеграция

| Файл | Изменение |
|---|---|
| `src/UI/Gameplay/Hub/StationMegaMapPanel.cs` | **Новый** автономный `Control` (PS1 640×480): карта станции, палубы, комнаты, маршрут, фильтр служб, слухи/тайны, ввод клавиатуры/мыши/колеса/тапа/геймпада |
| `src/UI/Gameplay/Hub/StationHubController.cs` | Малой кровью: создаёт план (`MegaStationPlanCache.GetOrGenerate(worldSeed, 0, systemIndex, 0)`), состояние и панель; открывает её клавишей `M` при `IsPlaying && !IsInputBlocked && !IsLaunching`; на `Opened/Closed` блокирует/возвращает ввод хаба (`SetInputBlocked`, `Controls.Push/Pop(InputContext.StationModal)`), прячет `_lifeOverlay`/`_info`; отписывается в `Dispose` |

`StationHubView.cs` не изменялся. Остальные панели хаба (`StationDialoguePanel`, `StationMissionBoardPanel`,
`BuffetOrderPanel`, `KaraokePanel`, `ShipyardPanel`, `SaveSlotsPanel`) не изменялись.

### 2.3. Сиды и детерминизм

```
root      = SeedHelper.Combine(worldSeed, FromString("megastation-v1"), ContentVersion=1, RulesetVersion=1)
key       = ((ulong)(uint)galaxyIndex << 32) | (uint)systemIndex
stationSeed = For(root, Layout, key, PurposeStationSeed, stationIndex)
For(root, domain, key, purpose, index):
    h = Mix(root ^ Mix(domain + φ))
    h = Mix(h ^ Mix(key + φ))
    h = Mix(h ^ Mix(purpose + φ))
    h = Mix(h ^ Mix((uint)index + φ))
φ = 0x9E3779B97F4A7C15, Mix — финализатор SplitMix64
```

- Тег `"megastation-v1"` изолирован от `"stationgen"` и legacy-тегов (`galaxy`, `system`, `planet`, `orbit`, `station-v2`).
- `MegaStationRequest.StationId` (необязательная строка) дополнительно смешивается:
  `SeedHelper.Combine(stationSeed, "megastation-station-id", FromString(StationId))`.
- Домены: `Layout=1`, `Secrets=2`, `Naming=3`, `Feed=4`, `Streaming=5`.
- Независимые потоки `DeterministicRandom`: `identity`, `tier`, `rooms` (добор), `layout` (раскладка/темы палуб),
  `connections`, `slots`, `naming`, `secrets`, `feed`, `trait`. Порядок вызовов фиксирован, результат не зависит
  от культуры (`CultureInfo.InvariantCulture`), часов, `Guid`, `GetHashCode`, `System.Random`.
- Закреплённые векторы (тест `Seeds_TestVectorsAreStable`):
  - `Root(0x51A7) = 0x7E55AA1DDF355895`;
  - `For(root, Layout, PackLocation(0,1), PurposeStationSeed, 0) = 0xB56F692EAE7241E9`;
  - `For(root, Layout, PackLocation(0,1), PurposeTypePick, 0) = 0x9CC8186B6A615E88`;
  - `For(root, Secrets, PackLocation(1,0), 1, 3) = 0x5F120EB52B5F202F`.

---

## 3. Типы станций, тиры и масштаб

Типы станций переиспользуются из `DarkSpace.Core.StationGen.StationCatalog` (9 тем):
`coriolis_trade`, `orbital_industrial`, `asteroid_mining`, `order_monastery`, `resort_hotel`,
`naval_police`, `science_observatory`, `free_pirate`, `hydroponic_agri` — с их `NamePatterns`,
`Descriptions`, `SizeClass` и `SelectionWeight`.

Тир выбирается по `SizeClass` + тех/богатство + сид (или задаётся явно `Tier`):

| Тир | Палубы | Обычные комнаты (минимум тира, с бонусом до +18 %) | Тайны |
|---|---|---|---|
| `Outpost` | 3–5 | 30–46 (до ~54) | 3–5 |
| `Standard` | 5–7 | 46–78 (до ~92) | 4–7 |
| `Grand` | 7–10 (+1 скрытая палуба ≤12) | 78–132 (до ~155) | 6–10 |
| `Megastructure` | 9–12 | 132–200 (до ~236) | 8–14 |

Вес тира по размеру типа:
- Small (`order_monastery`, `free_pirate`, `hydroponic_agri`): Outpost 40 %, Standard 40 %, Grand 20 %.
- Medium (`coriolis_trade`, `asteroid_mining`, `science_observatory`): Standard 42 %, Grand 42 %, Megastructure 16 %.
- Large (`orbital_industrial`, `resort_hotel`, `naval_police`): Standard 12 %, Grand 46 %, Megastructure 42 %.
- Если `tech >= 8` и `wealth >= 8`, с шансом 35 % тир повышается на один (кроме Megastructure).

Число обычных комнат: `rolled = lerp(tierMin..tierMax) * (100 + sizeClass*4 + (wealth>=7?5:0) + (tech>=7?5:0)) / 100`,
затем клампится в `[cfg.MinRooms - secretCount, cfg.MaxRooms - secretCount]`.

Фракция/культура/религия/тех/богатство:
- Фракция (`FactionType`: `EmpireOfDawn`, `VoidSyndicate`, `OrderOfKeepers`, `FreeClans`) — по таблице типа станции или явно.
- Культура (`SettlementCulture`: Clan/Guild/Theocracy/Corporate/Collective/Caste/Nomadic) — по типу/фракции или явно.
- Религия (id + имя): «Вселенское Православие», «Культ Великого Архитектора», «Орден Хранителей»,
  «Культ Пустоты», «Машинный культ», «Путь Пилигримов», «Вольная вера», «Научный атеизм».
- `TechLevel` и `Wealth` — 1..10 (сид или явно); влияют на тир, комнаты, население, награды тайн.
- Население: `base(type) * (100 + tier*35 + wealth*3) / 100`, кламп `1..500000`.

---

## 4. Каталог комнат и обязательные службы

### 4.1. Обязательные службы (10, всегда есть и достижимы от дока)

| Служба (`StationServiceKind`) | Обязательная комната | Комментарий |
|---|---|---|
| `Dock` | `Dock` (палуба 0) | Точка входа, слот `boarding_gate` (якорь `gate_hall`) |
| `Market` | `MarketHall` | Торговые ряды, котировки, NPC-торговец |
| `Contracts` | `ContractOffice` | Доска и терминал контрактов (`mission_terminal`), клерк (`npc:clerk`) |
| `Food` | `Bar` | Бармен (`npc:bartender`), меню, музыкальный автомат (`jukebox`) |
| `Shipyard` | `Shipyard` (палуба 0) | Терминал верфи (`shipyard_terminal`), верстак, инженер |
| `Refuel` | `FuelDepot` (палуба 0) | Терминал заправки (`refuel_kiosk`) |
| `Medical` | `Medbay` | Сканер, койка, врач; аптека — опционально |
| `SaveNetwork` | `CommsHub` | Терминал сохранения (`save_terminal`), пульт связи, Станционный ИИ (`npc:station_ai` — каталог NPC, в 3D-хабе пока нет точки) |
| `InfoNpc` | `Concourse` | Информационное табло, пассажир (`npc:passenger`) |
| `Evacuation` | `EscapeBay` | Обязательно на палубе 0; дополнительные — на верхних палубах |

Дополнительно на **каждой** станции: `CrewQuarters` (койка `save_bunk`, инженер `npc:engineer`) и
`TransitHub` на каждой верхней палубе (узел лифтов/лестниц).

### 4.2. Типовые профили (`MegaStationProfile`)

| Тип станции | Требуемые комнаты сверх обязательных служб |
|---|---|
| `coriolis_trade` | MarketHall ×2 доп., AdministrationOffice, Arcade, CargoHold |
| `orbital_industrial` | ReactorCore, EngineeringBay ×2, CargoHold ×2, Refinery, RecyclingPlant, Workshop |
| `asteroid_mining` | Refinery, CargoHold ×2, EngineeringBay, Garage |
| `order_monastery` | Chapel, MonasteryCell ×2, Shrine, HydroponicsGarden, Observatory, Archive |
| `resort_hotel` | VipLounge, ObservationDeck, HotelAtrium, VipCabin ×2, HydroponicsGarden |
| `naval_police` | SecurityPost ×2, Armory, Brig, Customs, AdministrationOffice |
| `science_observatory` | Observatory, ResearchLab ×2, Archive, Museum, QuarantineBay, HydroponicsGarden |
| `free_pirate` | SmugglerDen, CargoHold, Canteen |
| `hydroponic_agri` | HydroponicsGarden ×3, CargoHold, Refinery, EngineeringBay |

Лимиты `MaxPerStation` у повторяемых комнат подняты под мега-масштаб (например, Atrium 12, MarketHall 14,
CargoHold 16, CrewQuarters 16, MaintenanceTunnel 30); уникальные службы (`Dock`, `Concourse`, `ContractOffice`,
`Shipyard`, `FuelDepot`, `CommsHub`, `Chapel`, `Observatory`, `ReactorCore`, `Armory`) — строго 1.
Скрытые комнаты (`HiddenOnlyRooms`): `HiddenVault`, `HiddenAlcove`, `ForgottenLab`, `SecretMerchantStall`,
`HiddenLounge`, `SecretShrine`, `VentChamber` — в обычном доборе не участвуют.

### 4.3. Зонирование палуб

- Палуба 0 — `Ground` (доки, рынок, контракты, бар, верфь, заправка, эвакуация, связь).
- Верхняя палуба — `Command` (или `Sacred` у монастыря, `Science` у обсерватории, `Leisure` у курорта,
  `Commercial` у пиратов).
- Средние палубы — детерминированно перемешанный набор тем: `Commercial`, `Residential` (×2), `Industrial`,
  `Engineering`, `Medical`, `Leisure`, `Sacred`, `Science`, `Cargo`, `Hydroponics`, `Security`.
- Тайная палуба (если создана) — `Technical` («Технический ярус "Тень"», «Забытая палуба» и т. п.).

---

## 5. Алгоритм генерации

### 5.1. Набор комнат

1. Обязательные комнаты служб (по одной) + профильные требуемые + `CrewQuarters` + `TransitHub` на верхних палубах.
2. Добор до `normalTarget`: на каждом шаге выбирается палуба с минимальным
   `(count[d] + jitter*0.35) / desired[d]` (desired 1.15 для палубы 0, иначе 1.0; палубы с 32 комнатами пропускаются).
3. Тип комнаты для палубы выбирается взвешенно:
   `weight = FillWeight(тип, комната) * ThemeAffinityPercent(тема_палубы, категория_комнаты) / 100`,
   где `ThemeAffinityPercent` = 300 (профильная категория), 160 (смежная), 100 (технические/транзит/тайные),
   45 (несовместимая). Учитываются `AllowedStationTypes`, `FloorRule` (`GroundOnly`/`UpperOnly`/`Any`), `MaxPerStation`.
4. Если на выбранной палубе нет доступных комнат — перебор остальных палуб по кругу; если нет нигде — стоп.

### 5.2. Раскладка (геометрия без пересечений)

Для каждой палубы комнаты детерминированно раскладываются «полками»:
- размеры из `SizeWeight`: 1 → 7–10 × 6–7 ячеек, 2 → 11–15 × 8–10, 3 → 15–20 × 10–13;
- целевая ширина ряда `rowMax = clamp(sqrt(totalArea * 1.7), 50, 150)` ячеек;
- курсор `x` начинается с отступа 3, между комнатами 2 ячейки («улица»), перенос ряда увеличивает `y` на `rowDepth + 2`;
- сетка палубы = `maxX + 3` × `lastY + rowDepth + 3` (12..~120 ячеек, валидатор допускает до 400).
- Прямоугольники гарантированно не пересекаются и лежат внутри сетки (проверяется валидатором и тестами).

### 5.3. Связи

- **Внутри палубы (обычные комнаты):**
  - остовное дерево Прима по манхэттенскому расстоянию между центрами комнат (старт — док на палубе 0,
    `TransitHub` на верхних);
  - **кольцевые коридоры:** для каждой комнаты со степенью < 2 добавляется связь к ближайшей несвязанной
    комнате (петля, `IsLoop = true`); затем с шансом 30 % на комнату добавляются дополнительные петли;
  - тип: `ServicePassage`/`Doorway` для технических комнат, иначе `Corridor` (60 %) / `Doorway` (40 %).
- **Вертикальные связи (обычные палубы):** между каждой парой соседних палуб — `Elevator` между их узлами
  (`TransitHub`/`Concourse`), плюс с шансом 55 % дополнительная петля `CargoLift` (если участвует склад) или
  `Stairwell` между случайными обычными комнатами.
- **Тайные связи:** скрытая комната соединяется с комнатой-носителем `SecretPassage` или `VentShaft`
  (для вентиляции), `IsSecret = true`; с шансом 38 % добавляется второй тайный выход в другую комнату палубы
  (петля). Секретный этаж соединяется с верхней обычной палубой тайным `Elevator`, комнаты этажа — цепочкой
  тайных проходов + возможная петля.
- Все связи получают стабильный `Id`, запрещены самоссылки и дубликаты пар; связь со скрытой комнатой
  всегда `IsSecret = true`.

### 5.4. Комнаты, слоты, имена, якоря

- Комнаты нумеруются по палубам и порядку раскладки: `Id = 0..N-1`; код `<буква палубы>-<NN>` (`A-01`).
- Название = шаблон комнаты с позывным (`«Тихий причал»`, `«Усталый штурман»`, …), вывеска = название.
- Слоты раскрываются по `ChanceBasisPoints` (10000 — всегда); слоты с `HubInteractableId` дают якоря хаба.
- Первая комната каждого из типов `Concourse`, `Dock`, `ContractOffice`, `Bar`, `Chapel`, `CrewQuarters`
  получает `IsHubAnchor = true` и `HubRoomId` (`concourse`, `gate_hall`, `mission_office`, `bar`, `chapel`,
  `crew_quarters`).

### 5.5. Указатели, слухи, новости

- **Указатели (`Signs`):** на каждой палубе для комнат обязательных служб (и до 14 значимых комнат всего)
  создаётся указатель `«стрелка + название службы + код»`; стрелка вычисляется по смещению от узла палубы
  (`← → ↑ ↓ •`); для `TransitHub` — `«↕ ЛИФТ · ПАЛУБЫ A–G»`.
- **Слухи (`Rumors`):** по одному слуху-подсказке на каждую тайну (комната источника — бар, иначе конкорс/кубрик/док)
  + 2–3 общих слуха.
- **Новости (`News`):** 2–3 записи для табло/СМИ с заголовком, текстом и тоном (`warning`/`rumor`/`neutral`).

### 5.6. Самопроверка

После сборки плана вызывается `MegaStationValidator.Validate`; при ошибке генератор бросает
`InvalidOperationException`. Валидатор проверяет:

- метаданные (индексы, тип/класс размера, тир, фракция, культура, религия, тех/богатство, имя/код/описание, население);
- палубы: 3–12, уникальные коды, сетка 12..400, комнаты 1..32 на палубу, скрытая палуба содержит только скрытые комнаты;
- комнаты: 30–260, `Id`/коды/типы/каталог/размер/службы/слоты/цвет/иконка, скрытость только для `HiddenOnlyRooms`,
  попадание в сетку, отсутствие пересечений, корректные `HubInteractableId`;
- связи: типы, палубы, вертикальные только между соседними палубами и только `Elevator`/`CargoLift`/`Stairwell`,
  отсутствие дублей/самоссылок, тайность связей со скрытыми комнатами;
- достижимость: все обычные комнаты достижимы от дока по обычным связям, каждая обязательная служба присутствует
  и достижима, между обычными палубами есть лифт, на каждой палубе с 3+ комнатами есть петля, изолированных комнат нет;
- тайны: 1–16, ссылки на комнаты/связи, флаги/навык/сложность/награда/опасность, скрытые комнаты привязаны
  к тайнам и тайным связям; для каждой тайны есть слух;
- указатели покрывают комнаты обязательных служб; новости корректны;
- стриминг-чанки покрывают все комнаты ровно по одному разу, размер ≤ `ChunkSize`, LOD 0..3, флаг скрытых комнат.

---

## 6. Тайны: виды, обнаружение, награды, состояние

### 6.1. Виды (`StationSecretKind`)

`HiddenRoom`, `VentMaze`, `LockedVault`, `SmugglerCache`, `SecretMerchant`, `RiddleTerminal`, `LoreShrine`,
`WrongDoor`, `SecretDeck`, `GraffitiClue`, `CultRoom`, `HiddenLift`. Веса зависят от типа/фракции/культуры:
религиозные станции чаще получают `CultRoom`/`LoreShrine`, пиратские/Синдикат — `SmugglerCache`/`SecretMerchant`,
научные — `RiddleTerminal`, торговая — `LockedVault`.

Число тайн: по тиру (Outpost 3–5, Standard 4–7, Grand 6–10, Megastructure 8–14) + бонусы (`free_pirate` +2,
`order_monastery`/`science_observatory`/`resort_hotel` +1), кламп 3..`cfg.MaxSecrets` (по умолчанию 16).
Часть тайн создаёт скрытую комнату (тайная комната в конце списка палубы), часть — «на месте» (сейф, терминал,
граффити, неправильная дверь в обычной комнате). `SecretDeck` (редкий, только Grand/Megastructure, не больше
одного, если `normalDecks < MaxDecks` и `< 12`) добавляет скрытую палубу из 1–2 комнат (`HiddenLounge` + случайная
скрытая) с отдельным `Transport`-лифтом.

### 6.2. Правила обнаружения (`MegaStationSecrets.EvaluateDetection`)

`StationSecretDetection` — флаги: `Perception`, `Profession`, `Item`, `Rumor`, `RandomFind`, `HiddenPassage`, `Puzzle`.
Проверка чистая, способы перебираются в фиксированном порядке; первый сработавший задаёт метод:

| Флаг | Условие |
|---|---|
| `Perception` | `context.PerceptionSkill >= max(1, secret.RequiredSkill)` |
| `Profession` | `context.ProfessionId == secret.RequiredProfessionId` |
| `Item` | в `context.Items` есть `secret.RequiredItemId` |
| `Rumor` | в `context.KnownRumors` есть `secret.Id` |
| `RandomFind` | `context.LuckBasisPoints < secret.RandomFindChanceBasisPoints` (шанс 500–2000 б.п. = 5–20 %) |
| `HiddenPassage` | `context.SearchingHiddenPassages && PerceptionSkill >= max(1, RequiredSkill)` |
| `Puzzle` | `context.LockpickSkill >= max(1, LockDifficulty)` |

`MegaStationSecrets.CanOpen(secret, context)`: тайна без замка/ключа открыта всегда; иначе нужен ключ
(`KeyId` в предметах), либо `LockpickSkill >= LockDifficulty`, либо совпадение профессии, либо требуемый предмет.

Генерация: у каждой тайны 2–5 флагов (базовые по виду + 35 % `RandomFind` + 30 % `Rumor`), `RequiredSkill` 0..6,
`LockDifficulty` 0..5, `KeyId` (`master_key`/`cipher_key`) с шансом 40 % у `LockedVault`/`SecretDeck`,
`RequiredProfessionId` (`engineer`, `smuggler`, `priest`, `medic`, `scientist`, `pilot`) и `RequiredItemId`
(`multitool`, `master_key`, `architect_seal`, `scanner`, `crowbar`, `cipher_key`).

### 6.3. Награды

`StationSecretRewardKind`: `Credits`, `ItemCache`, `LoreEntry`, `Blueprint`, `Coordinates`, `Reputation`, `Key`.
Вид награды зависит от вида тайны, кредиты `100 + tier*250 + rng(200 + tier*150)` (всегда > 0), подпись содержит
название и `(+N кр.)`; `DangerLevel` 1..5 (у `SecretDeck`/`CultRoom` +1). Для каждой тайны генерируются `Hint`
(шаблон с комнатой-носителем и объектом поиска) и `RumorText` (открывающая фраза + подсказка).

### 6.4. Состояние и JSON (`MegaStationState`, `MegaStationStateSaveState`)

`MegaStationState.Create(plan)` помечает вход посещённым/известным и открывает известность соседей входа по обычным связям.
Методы: `DiscoverRoom`, `MarkRoomVisited`, `DiscoverSecret`, `OpenSecret`, `CollectReward`, `HearRumor` (идемпотентны,
отрицательные id → `ArgumentOutOfRangeException`), запросы `IsRoomKnown/IsRoomVisited/IsSecretDiscovered/IsSecretOpened/IsRewardCollected/IsRumorHeard`.

JSON schema 1: `SchemaVersion`, `WorldSeed`, `GalaxyIndex`, `SystemIndex`, `StationIndex`, `StationSeed`,
списки `KnownRoomIds`, `VisitedRoomIds`, `DiscoveredSecretIds`, `OpenedSecretIds`, `CollectedRewardIds`,
`HeardRumorSecretIds` (`Formatting.None`, инвариантная культура, `TypeNameHandling.None`).
- `FromJson` бросает `InvalidDataException` на пустой/битый JSON, `SchemaVersion != 1`, `null`-списки/записи,
  отрицательные id; `ArgumentNullException` на `null`.
- `ToState(plan)` — клампы: неизвестные/отрицательные id отбрасываются, дубликаты удаляются, списки сортируются.
- `FromState` нормализует списки (сортировка + уникальность).

---

## 7. Стриминг, LowSpec-бюджеты, кэш

`MegaStationStreamingPlan` строится по BFS-ранжированию комнат от входа (обычные связи идут раньше тайных).

| Профиль (`StationQualityProfile`) | ActiveRoomBudget | ActiveDeckBudget | MaxLoadedChunks | ChunkSize | Lod0RoomLimit |
|---|---:|---:|---:|---:|---:|
| `LowSpec` | 8 | 1 | 2 | 4 | 3 |
| `Balanced` (по умолчанию) | 18 | 2 | 5 | 6 | 8 |
| `High` | 40 | 4 | 10 | 8 | 16 |

- Чанки: комнаты группируются по палубам (в порядке палуб), внутри палубы сортируются по BFS-рангу; размер ≤ `ChunkSize`;
  `EstimatedMeshUnits = Σ(SizeWeight*80 + Slots*10 + secret?40:0)`; `LodLevel`: 0 — первый чанк палубы 0,
  1 — остальные чанки палуб 0–1, 2 — палубы 2–3, 3 — глубже; `ContainsSecretRoom` — есть ли скрытые комнаты.
- Кэш `MegaStationPlanCache`: FIFO на 8 планов по ключу `(worldSeed, galaxyIndex, systemIndex, stationIndex,
  MinRooms, MaxRooms, MinDecks, MaxDecks, MaxSecrets, Quality)`, потокобезопасен, `Clear()`/`Count`.
- Замер: 300 сидов (включая Megastructure) генерируются и валидируются ~0.7–1.0 с; 45 крупных станций в тесте
  укладываются в лимит 15 с с запасом.

---

## 8. Публичный API (кратко)

```csharp
using DarkSpace.Core.Station.Mega;

// Генерация по сиду/индексам (как StationGen)
MegaStationPlan plan = MegaStationGenerator.Generate(
    worldSeed: 0x51A7UL, galaxyIndex: 0, systemIndex: 1, stationIndex: 0);

// Полный запрос с переопределениями
MegaStationPlan custom = MegaStationGenerator.Generate(new MegaStationRequest
{
    WorldSeed = 0x51A7UL, GalaxyIndex = 0, SystemIndex = 3, StationIndex = 1,
    StationTypeId = "order_monastery", Tier = MegaStationTier.Grand,
    Faction = FactionType.OrderOfKeepers, Culture = SettlementCulture.Theocracy,
    TechLevel = 4, Wealth = 6,
    Config = new MegaStationConfig { MinRooms = 30, MaxRooms = 120, MinDecks = 3, MaxDecks = 8,
                                     MaxSecrets = 10, Quality = StationQualityProfile.LowSpec },
});

// План
string name = plan.Name;                 // «Верфь «Глубокий»»
MegaStationTier tier = plan.Tier;
foreach (StationDeck deck in plan.Decks) { /* Index, Code, Name, Theme, GridWidth/Depth, IsSecret, RoomIds */ }
foreach (StationRoom room in plan.Rooms)
{
    // Id, Kind, TypeId, DeckIndex, Name, Code, X/Y/Width/Depth, Service, Services, Slots,
    // IsSecret, IsHubAnchor, HubRoomId, IconKey, AmbientSoundId, LightColorHex, LightLevelPercent
    // room.CenterX/CenterY, room.ContainsCell(x, y), room.HasService(...)
}
foreach (StationConnection c in plan.Connections) { /* RoomAId, RoomBId, Kind, IsLoop, IsVertical, IsSecret, DeckA/B, Label */ }
foreach (StationSecret s in plan.Secrets) { /* Kind, RoomId, EntryRoomId, DeckIndex, Name, Hint, RumorText, Detection, RequiredSkill, RequiredProfessionId, RequiredItemId, RandomFindChanceBasisPoints, RewardKind, RewardLabel, RewardCredits, DangerLevel, LockDifficulty, KeyId, IsHiddenRoom, ConnectionId */ }
foreach (StationSign sign in plan.Signs) { /* DeckIndex, RoomId, Text, Direction, IconKey */ }
foreach (StationRumor rumor in plan.Rumors) { /* RoomId, SecretId, Text, Source */ }
foreach (StationNewsItem news in plan.News) { /* Headline, Text, Tone */ }
int entry = plan.EntryRoomId;
List<int> route = plan.ComputeRoute(plan.EntryRoomId, targetRoomId, allowSecrets: false);
List<int> marketRooms = plan.GetServiceRooms(StationServiceKind.Market);
bool hasMedical = plan.HasService(StationServiceKind.Medical);
MegaStationStreamingPlan streaming = plan.Streaming; // Chunks, бюджеты, ChunkSize, Lod0RoomLimit

// Валидация
MegaStationValidationResult check = MegaStationValidator.Validate(plan); // IsValid, Errors

// Тайны
var ctx = new SecretDetectionContext
{
    PerceptionSkill = 3, ProfessionId = "engineer", Items = new[] { "multitool" },
    KnownRumors = new[] { 0 }, LuckBasisPoints = 1500, LockpickSkill = 2, SearchingHiddenPassages = true,
};
SecretDiscoveryResult found = MegaStationSecrets.EvaluateDetection(plan.Secrets[0], ctx); // CanDiscover, Method, Reason
bool opened = MegaStationSecrets.CanOpen(plan.Secrets[0], ctx);

// Состояние и JSON
MegaStationState state = MegaStationState.Create(plan);
state.MarkRoomVisited(roomId);
state.CollectReward(secretId);
string json = MegaStationStateSaveState.FromState(state).ToJson();
MegaStationState restored = MegaStationStateSaveState.FromJson(json).ToState(plan);

// Стриминг-кэш
MegaStationPlan cached = MegaStationPlanCache.GetOrGenerate(0x51A7UL, 0, 1, 0);

// Адаптер к текущему хабу
MegaStationHubPlan hubPlan = MegaStationHubAdapter.Build(plan);
// hubPlan.CanOpenCurrentHub, CentralHubRoomId, Rooms (Mapped/Anchor/Secret), Anchors (HubInteractableId, IsKnownInCurrentHub)

// Бесшовный мир: якоря, метры→а.е., цели стриминга, бюджеты
MegaStationSeamlessBinding binding = MegaStationSeamlessBinding.Create(plan);
var graph = new WorldAnchorGraph();
binding.RegisterAnchors(graph, parentAnchorId: null, stationLocalTransform: null);
var planner = new SeamlessStreamingPlanner(graph);
binding.RegisterStreamTargets(planner, includeExterior: true);
SeamlessStreamingBudget budget = MegaStationSeamlessBinding.CreateBudget(StationQualityProfile.LowSpec);
SeamlessFramePlan frame = planner.PlanFrame(cameraAnchorId, timeSeconds, budget);
// binding.StationAnchorId / InteriorRootAnchorId / DockAnchorId / RoomAnchorId(id) / DeckAnchorId(d) / ChunkAnchorId(c)
// binding.RoomAnchors, DeckAnchors, ChunkAnchors, Anchors, Links, ChunkTargets, CreateExteriorTarget()
// binding.RoomLocalTransform(room), ChunkLocalTransform(c), ChunkRadiusAu(c), StationExteriorRadiusAu
```

Исключения: `ArgumentNullException` (`request == null`, `plan == null`, `FromJson(null)`, `FromState(null)`),
`ArgumentOutOfRangeException` (индексы/переопределения/настройки вне диапазона, отрицательные id состояния),
`ArgumentException` (неизвестный `StationTypeId`), `InvalidDataException` (битый JSON состояния / неверная схема /
null-списки / отрицательные id), `InvalidOperationException` (самопроверка генератора).

---

## 9. UI-карта станции (`StationMegaMapPanel`)

**Файл:** `src/UI/Gameplay/Hub/StationMegaMapPanel.cs` — `public partial class StationMegaMapPanel : Control, IUiHandTarget`.
Логическая сетка 640×480, рисование полностью процедурное (`_Draw`, `DrawRect`/`DrawLine`/`DrawString`/`DrawMultilineString`,
шрифт `ThemeDB.FallbackFont`, палитра `StationHubUiTheme`), без внешних ассетов.

### 9.1. Компоновка

- Шапка: `КАРТА СТАНЦИИ · <название>`, строка типа/тира/числа палуб/комнат/тайн/религии, подсказка `M / Esc — закрыть`.
- Вкладки палуб (A..L): по 1 на раскрытую палубу; скрытая палуба показывается как `? <код>` только после раскрытия тайны.
- Карта (404×340): сетка палубы, линии связей (обычные/петли/тайные/маршрут), прямоугольники комнат:
  - известные — цвет службы/категории, код `A-07`, глиф иконки, маркер `ЛФ` при наличии лифта;
  - игрок — жёлтая рамка + точка + `ВЫ`;
  - выбранная — зелёная рамка; комнаты маршрута — оранжевая рамка и оранжевые линии;
  - неизвестные/нераскрытые скрытые — тёмный прямоугольник `???`;
  - несоответствующие фильтру — приглушённые.
- Правая панель (196×340): название выбранной комнаты (2 строки), код/палуба/бейдж `ТАЙНА`, служба,
  описание (3 строки), точки/слоты (до 4), раскрытые тайны (название + награда + подсказка), услышанные слухи
  и слухи комнаты (2 строки), строка «ВЫ ЗДЕСЬ» / `МАРШРУТ: N переходов · палуб M`.
- Легенда и кнопка фильтра `ФИЛЬТР: … [F]` (кликабельна), нижние подсказки управления и сид станции.

### 9.2. Управление

| Ввод | Действие |
|---|---|
| `W/A/S/D` / стрелки / D-pad | Выбор ближайшей комнаты палубы в направлении (с учётом фильтра) |
| `Q/E`, `Tab`, `Shift+Tab` (через действия), `PgUp/PgDn`, `LB/RB`, колесо мыши, клик/тап по вкладке | Смена раскрытой палубы |
| `F` / клик по кнопке фильтра | Циклический фильтр служб (все → присутствующие службы по порядку → все); при активном фильтре выбор перескакивает на подходящую комнату |
| `Enter/Space/A` (геймпад) | Перейти к комнате игрока |
| `ЛКМ`/тап по комнате, наведение | Выбор комнаты / подсветка |
| `Esc`, `B`, ПКМ, долгий тап | Закрыть панель |
| `M` (когда панель закрыта и `HandleShortcut=true`) | Открыть карту (если `CanOpenShortcut()` истинно) |

### 9.3. Интеграция в хаб

`StationHubController` (существующий контроллер UI хаба, не `StationHubView`) в конструкторе:
1. Генерирует план по сиду локации: `MegaStationPlanCache.GetOrGenerate(_worldSeed, 0, _systemIndex, 0)`,
   создаёт `MegaStationState.Create(_megaPlan)`.
2. Добавляет `StationMegaMapPanel` на `_uiLayer` (слой 20) с `ShortcutPlan`, `ShortcutState`, `HandleShortcut = true`,
   `PlayerRoomProvider => ResolveMegaPlayerRoom()` (по `_hub.CurrentRoomId` ищет комнату с `IsHubAnchor && HubRoomId == roomId`,
   иначе вход), `CanOpenShortcut => _hub.IsPlaying && !_hub.IsInputBlocked && !_hub.IsLaunching`.
3. `Opened`: `_hub.SetInputBlocked(true)`, `Controls.Push(InputContext.StationModal)`, скрывает `_lifeOverlay` и `_info`.
4. `Closed`: `Controls.Pop(InputContext.StationModal)`, `SetInputBlocked(false)` если хаб ещё играет.
5. `Dispose`: отписывается от `Opened/Closed`.

Открытие карты не меняет состояние мира/симуляции и не трогает `StationHubView`; при желании карту можно
открыть программно (`panel.Open(plan, state, playerRoomId)`), повесив на `Opened/Closed` свою блокировку ввода.
Подключение через `StationHubController` — временный legacy-оверлей (техдолг по `AGENT.md` §3.2, план
вытеснения — §10.4): новых сцен, загрузочных экранов или телепортов оно не добавляет.

### 9.4. Проверка UI

- `dotnet build DarkSpace.sln -v q` — 0 предупреждений, 0 ошибок (включая новый `StationMegaMapPanel` и правку контроллера).
- Временный C#-пробник `zz_map_probe.cs/.tscn` (удалены после проверки): Godot 4.7.1 headless (`--headless --fixed-fps 30`)
  и окно `gl_compatibility`/ANGLE — панель открывается, переключает палубу (`SelectRoom` на палубе 1 → `route=3`),
  фильтр (`Dock` → `Contracts`), закрывается по `Esc`, ошибок `_Draw`/скриптов нет.
- Кадр 640×480 (окно 1200×900, ANGLE) проверен визуально: шапка, 7 вкладок палуб, карта с коридорами/петлями/лифтами,
  `???` у неизвестных комнат, рамка «ВЫ» у дока, правая карточка комнаты, легенда и кнопка фильтра читаемы.

---

## 10. Бесшовный мир (Seamless World): как станции живут в едином мире

Согласно `AGENT.md` §3.2 («вся игра — один непрерывный мир»), мега-станция не является сценой,
уровнем или загрузочным экраном. Её данные спроектированы как часть общего мира:

### 10.1. Якоря и шкала

`MegaStationSeamlessBinding.Create(plan)` (файл `MegaStationSeamless.cs`) детерминированно строит:

| Якорь | `AnchorKind` | Роль (`MegaStationSeamlessRole`) | Родитель в `WorldAnchorGraph` | Локальные координаты |
|---|---|---|---|---|
| `StationAnchorId` | `Station` | `Station` | системный корень, планета, луна или звезда (передаётся в `RegisterAnchors`) | км/а.е. от родителя (задаёт вызывающий) |
| `InteriorRootAnchorId` | `InteriorRoom` | `InteriorRoot` | `StationAnchorId` | ноль/пол главной палубы |
| `DeckAnchorId(d)` | `InteriorRoom` | `Deck` | `StationAnchorId` | `(0, d * 4 м, 0)` |
| `RoomAnchorId(id)` | `InteriorRoom` | `Room` | `StationAnchorId` | центр комнаты в метрах от центра станции |
| `ChunkAnchorId(c)` | `InteriorRoom` | `Chunk` | `StationAnchorId` | центроид комнат чанка в метрах |
| `DockAnchorId` | `InteriorRoom` | `Dock` | `StationAnchorId` | совпадает с комнатой входа/дока (док-порт) |

- **Масштаб:** 1 ячейка плана = `CellSizeMeters = 2 м`, высота палубы `DeckHeightMeters = 4 м`;
  оси: X — восток, Y — вверх, Z — юг (как в 3D-хабе). Локальный ноль станции — центр описанного
  прямоугольника всех палуб на уровне пола главной палубы, поэтому координаты комнат малы и пригодны
  для floating origin.
- **Единицы:** локальные метры переводятся в а.е. через `SeamlessUnits.MetersToAu` и `WorldTransform.FromMeters`
  (`double`), поэтому станция композируется с орбитальными якорями без потери точности; для прогулки
  внутри станции совместимо с `SeamlessFloatingOrigin.InteriorCellSizeAu` (2 м).
- **Идентификаторы:** `WorldAnchorId.FromStableKey("megastation:<stationSeed:x16>:<role>:<code>")` —
  стабильны между запусками, хостом и клиентами, не зависят от культуры/платформы; `StableKey` сохраняется
  в `MegaStationSeamlessAnchor` для сети и отладки.
- **Совместимость с иерархией `docs/seamless-world-architecture.md`:** `StationAnchor` → `StationInteriorAnchor`
  (у нас `InteriorRootAnchorId` + палубы/комнаты) → `RoomAnchor`/`DockPortAnchor`. В текущем
  `WorldAnchorGraph` (`AnchorKind`) нет отдельных типов `StationInteriorAnchor`/`DockPortAnchor`, поэтому
  они представлены как `InteriorRoom` под `Station`; при появлении отдельных типов маппинг меняется
  в одном месте (`MegaStationSeamlessBinding`).
- **Переходы без телепортов:** `Links` (по одному на `StationConnection`) связывают якоря комнат и
  описывают двери, коридоры, лифты, грузовые подъёмники, лестницы и тайные проходы; вертикальные линки
  соединяют палубы с разницей локальной высоты `Δd * 4 м`. Двери/лифты — непрерывные управляемые
  состояния в общей сцене, а не загрузка новой сцены.

### 10.2. Стриминг, LOD и пулы (LowSpec)

- `ChunkTargets` — цели `SeamlessStreamTarget` для каждого `MegaStationStreamChunk`:
  `LodClass = SeamlessLodClass.Interior`, якорь — `ChunkAnchorId(c)`, `RadiusAu` — радиус чанка
  (метры→а.е., не меньше 4 м), `ChunkCount = числу комнат чанка`, `Triangles = max(64, EstimatedMeshUnits)`,
  `MemoryBytes = 32 КиБ + 64 КиБ * комнат`, `Importance` — 1.0 у первого чанка, 0.9/0.65 у палуб 0–1,
  0.35–0.45 у дальних/тайных.
- `CreateExteriorTarget()` — внешний корпус станции: `LodClass = SeamlessLodClass.Station`, якорь
  `StationAnchorId`, радиус `StationExteriorRadiusAu` (габарит всех палуб в метрах→а.е.).
- `RegisterAnchors(graph, parentAnchorId, stationLocalTransform)` добавляет станцию и все её якоря
  (идемпотентно), `RegisterStreamTargets(planner, includeExterior)` регистрирует цели в
  `SeamlessStreamingPlanner` (например, вместе с планетами/кораблями/поверхностью в одном планировщике).
- `CreateBudget(StationQualityProfile)` отображает профили станции в `SeamlessStreamingBudget`
  (все значения уже проходят `Clamped()`):

| Профиль | Objects/frame | Chunks/frame | Triangles/frame | Memory/frame | CachedObjects | CachedChunks | CachedTriangles | CachedMemory | Speed | LodDetailScale |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| `LowSpec` | 2 | 8 | 4 000 | 2 МиБ | 2 | 8 | 64 000 | 32 МиБ | 0.5 | 0.5 |
| `Balanced` | 4 | 18 | 16 000 | 8 МиБ | 5 | 18 |256 000 | 128 МиБ | 1.0 | 1.0 |
| `High` | 8 | 40 | 64 000 | 16 МиБ | 10 | 40 | 1 024 000 | 512 МиБ | 1.5 | 1.5 |

  `CachedChunks` соответствует `MegaStationStreamingPlan.ActiveRoomBudget`, `CachedObjects` —
  `MaxLoadedChunks` (каждый чанк-цель расходует `ChunkCount = комнат` и один объект). Оценки треугольников
  и памяти подобраны так, чтобы даже один чанк LowSpec гарантированно помещался в эффективный
  per-frame бюджет (скорость 0.5) и очередь не голодала. `ToSeamlessQualityLevel` переводит профиль
  станции в `SeamlessQualityLevel` (`LowSpec`/`Medium`/`High`) для общих настроек качества мира.
- **Пулы/LOD представления:** `MegaStationSeamlessBinding` задаёт данные для пулов (комната/чанк — единица
  резидентности); представление обязано переиспользовать узлы/меши по чанкам, а не строить все 30–260
  комнат сразу. Детерминизм симуляции не зависит от LOD/кеша: план, якоря и линки — чистые функции сида.

### 10.3. Детерминизм, сеть и сохранение

- Хост/клиенты выводят одинаковые `MegaStationPlan` и `MegaStationSeamlessBinding` из
  `(worldSeed, galaxyIndex, systemIndex, stationIndex)` (или `StationId`); по сети достаточно передавать
  сид/индекс и изменения состояния (`MegaStationState`), а не мировые float-координаты.
- `presence_v2`/сетевые сущности используют `WorldAnchorId` комнаты/станции + локальную позу в метрах;
  floating origin у каждого клиента свой.
- `MegaStationState` (schema 1) хранит только прогресс исследования (комнаты/тайны/награды) и не
  дублирует геометрию/якоря.

### 10.4. Временный legacy-оверлей и план вытеснения

Текущий 3D-хаб `StationHubView` (отдельная сцена, скрытие полёта, `DockFade`) и подключение карты через
`StationHubController` — **временный legacy-оверлей**, а не целевая архитектура (техдолг по `AGENT.md` §3.2,
план вытеснения — в §11 и §13). Новых сцен-разделителей, загрузочных экранов, шторок или телепортов
мега-станции не добавляют: UI-карта — обычный `Control`-оверлей поверх активного мира, а якоря/линки/цели
готовы к переносу в постоянную сцену `SeamlessSystemView` (`StationAnchorView` + пулы комнат по чанкам).

---

## 11. Адаптер к текущему 3D-хабу (`MegaStationHubAdapter`)

`MegaStationHubAdapter.Build(plan)` возвращает `MegaStationHubPlan`:
- `CanOpenCurrentHub` — найдены обязательные зоны текущего хаба (`concourse`, `gate_hall`, `mission_office`, `bar`, `crew_quarters`);
- `CentralHubRoomId` — комната `Concourse` (центральный зал);
- `Rooms` — `MegaHubRoomMapping` для каждой комнаты: `Mapped` (первая комната типа отображается в зону
  `concourse` / `gate_hall` / `mission_office` / `bar` / `chapel` / `crew_quarters`), `Anchor` (служба без
  визуальной оболочки в текущем хабе — будущая комната/терминал), `Secret` (скрытая комната);
- `Anchors` — все слоты с `HubInteractableId`: `boarding_gate`, `mission_terminal`, `npc:clerk`, `npc:confessor`,
  `npc:monk`, `npc:bartender`, `npc:engineer`, `npc:passenger`, `refuel_kiosk`, `shipyard_terminal`,
  `arcade_terminal`, `jukebox`, `save_altar`, `save_terminal`, `save_bunk`, `npc:station_ai` (последний есть в
  каталоге NPC, но в текущем 3D-хабе точки ещё нет → `IsKnownInCurrentHub = false`).

### План превращения мега-плана в текущие комнаты/терминалы (что дальше)

1. **Сейчас (Phase 1):** текущий 3D-хаб остаётся фиксированной локацией (6 комнат + коридоры). UI-карта
   показывает весь мега-план по сиду станции; `ResolveMegaPlayerRoom` подсвечивает «вы здесь» по `CurrentRoomId`.
   Якоря слотов уже совпадают с id интерактивов `StationHubView`, поэтому при будущем переходе на процедурные
   комнаты не потребуется менять контракты событий (`MissionTerminalActivated`, `RefuelKioskActivated`,
   `NpcInteracted`, `BoardingRequested`, `SavePointActivated`, `ShipyardTerminalActivated`, `JukeboxActivated`).
2. **Phase 2 (3D-комнаты по мега-плану):** для каждой комнаты строить оболочку по `X/Y/Width/Depth` ячеек палубы
   (масштаб ячейки → метры), проёмы по `StationConnection` (коридоры/арки/лифты/лестницы/тайные панели),
   свет/звук по `LightColorHex`/`LightLevelPercent`/`AmbientSoundId`, мебель/станции по `Slots`; для комнат со
   статусом `Mapped` использовать уже существующие строители зон `StationHubView.World/Rooms`, для остальных —
   процедурные оболочки по категориям. Стримить чанки по `plan.Streaming` (LowSpec: 8 активных комнат, 1 палуба, 2 чанка).
3. **Phase 3 (навигация и этажи):** игрок ходит между комнатами по коридорам/лифтам; `StationMegaMapPanel`
   синхронизирует `PlayerRoomId` с текущей комнатой, открывает известность при входе (`state.MarkRoomVisited`),
   раскрывает тайны при обнаружении и открывает награды.
4. **Phase 4 (контент и экономика):** привязать к комнатам/слотам существующие сервисы (рынок, контракты, буфет,
   верфь, заправка, медблок, сохранение, храм, аркада, караоке, гидропоника, обсерватория), разместить NPC по
   слотам и слухи/новости — в табло и СМИ.
5. **Phase 5 (сеть и сейв):** сериализовать `MegaStationState` в сейв v2; хост транслирует сид станции, клиенты
   восстанавливают одинаковый план и состояние.

---

## 12. Тесты и проверка

**Файл:** `tests/UnitTests/MegaStationTests.cs` — **82 тест-кейса** (`dotnet test --filter FullyQualifiedName~MegaStationTests`):

- Каталог (6): 55 комнат/уникальные id/типы, веса/слоты/цвета, 10 обязательных служб, скрытые комнаты и якоря,
  9 профилей и допустимость требуемых комнат, темы/совместимость палуб.
- Сиды и детерминизм (6): `Root/For` и разделение доменов, тест-векторы, одинаковые входы → одинаковый отпечаток,
  разные сиды → разные станции, `StationId`, культуронезависимость (`ru-RU`/`en-US`/`de-DE`/invariant).
- Масштаб/тиры/конфиг (9): достижимость всех 4 тиров и 9 типов на 160 сидах, 220 сидов валидны и в границах
  30–260 комнат/3–12 палуб, 14 сидов на каждый тир (палубы/минимум комнат), рост среднего размера по тирам,
  мегаструктура ≥140 комнат и ≥9 палуб, малые типы всё равно ≥3 палуб/30 комнат, узкий конфиг (30–42 комнаты, 3–4 палубы),
  `Validate`/`Clamped`, явные переопределения, исключения на неверных аргументах.
- Обязательные службы (14: 10 theory-кейсов + 4): каждая служба присутствует и достижима на 60 сидах, док на палубе 0,
  `TransitHub`/`Concourse`, типовые требуемые комнаты, `CrewQuarters`/`EscapeBay`/`CommsHub` на 50 сидах.
- Связность/геометрия/валидатор (11): достижимость всех обычных комнат и наличие связей, петли и лифты,
  правила связей, отсутствие пересечений, негативные тесты валидатора (null, разрыв связности, пересечение/выход за границы,
  пропавшая служба/метаданные, нарушения тайн, дыра в стриминге/указателях).
- Тайны (10): лимиты и минимумы по тирам, описания/награды/слухи, скрытые комнаты и тайные связи, разнообразие видов и
  методов (7 флагов), пустой контекст ничего не находит / максимальный находит всё, отдельные проверки Perception/Profession/Item/
  Rumor/RandomFind/HiddenPassage/Puzzle, `CanOpen` (замок/ключ/профессия/предмет).
- Состояние и JSON (5): `Create`, идемпотентность и отрицательные id, round-trip и детерминированный JSON,
  отказ на битом JSON/схеме/null/отрицательных id, клампы неизвестных/дублей/отрицательных id.
- Стриминг/кэш/производительность (5): покрытие всех комнат, бюджеты LowSpec/Balanced/High, LOD входа,
  FIFO-кэш (тот же экземпляр/вытеснение/очистка), генерация 45 крупных станций < 15 с.
- Тексты/навигация/адаптер/запреты (9): имена/коды/цвета, разнообразие имён/религий/культур/фракций,
  указатели и лифтовые табло, слухи/новости, типовые комнаты-фишки, маршруты BFS и секретные связи,
  адаптер (зоны/якоря/секреты/детерминизм/null), исходники `src/Core/Station/Mega` без запрещённых API.
- Бесшовный мир (6): детерминизм/уникальность якорей станции/дока/палуб/комнат/чанков и маппинг
  комната→чанк; регистрация в `WorldAnchorGraph` (родитель-система и родитель-планета, составной
  трансформ в а.е., идемпотентность, совместимость `CellSizeMeters` с `InteriorCellSizeAu`); линки
  переходов и геометрия чанков/радиусов/внешней цели/LOD; клампы и масштабирование бюджетов
  LowSpec/Balanced/High + `ToSeamlessQualityLevel`; прогон `SeamlessStreamingPlanner` на целях станции
  в бюджете LowSpec (лимиты per-frame, кеш, генерация чанков); культуронезависимость ключей/якорей.

**Итог проверки:**

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений, 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj` — **5306/5306** пройдено (включая 82 MegaStation).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **44/44** пройдено.
- Godot 4.7.1: headless- и оконный (`gl_compatibility`/ANGLE) прогон временного пробника панели прошёл без ошибок;
  временные файлы `zz_map_probe.*`, `zz_probe/` удалены.

---

## 13. Что не входит в Phase 1 и следующие фазы

- **Нет замены текущего 3D-хаба:** `StationHubView` и его комнаты не изменялись; хаб остаётся временным
  фиксированным legacy-оверлеем, мега-план используется как данные для карты и адаптера.
- **Нет 3D-геометрии/стриминга комнат мега-плана в Godot:** есть план чанков/LOD/бюджетов и бесшовная
  привязка (якоря/цели/линки/бюджеты), но представление `StationAnchorView`/пулы комнат в постоянной
  сцене `SeamlessSystemView` и подгрузка чанков через `SeamlessStreamingPlanner` — Phase 2 (следующий шаг
  после подключения `WorldRuntime`/`RenderOriginController`).
- **Нет интеграции с `WorldSimulation`, `SimulationSnapshot`/`SnapshotDigest`, golden, `SaveGame`/миграциями и сетью:**
  состояние мега-станции имеет собственную JSON-схему 1 и в сейв v2 пока не подключено; якоря и
  `StableKey` уже готовы для `presence_v2` и сетевой синхронизации без float-координат.
- **Нет экономики/контента по комнатам:** рынки/контракты/буфет/верфь/медблок/аркада/караоке/храм уже имеют
  сервисы в игре; комнаты-якоря без оболочки (большинство типов вне текущих 6 зон хаба)
  описаны как `Anchor` и подключаются по мере появления визуальных оболочек. Слухи/новости/дневник/СМИ —
  данные в плане; их вывод в существующие панели — следующий шаг.
- **Нет генерации планетных поселений** (общий слой поселений — отдельная задача).
- **Нет финального баланса секретов/наград** (значения подобраны детерминированно и покрыты тестами; тюнинг — по мере
  появления мета-прогрессии).

---

## 14. Риски и ограничения

| Риск | Митигация |
|---|---|
| Размер плана (до 260 комнат, ~300+ связей, ~16 тайн) и скорость | Генерация O(N²) только внутри палубы (≤32 комнат), на практике 300 сидов < 1 с; чанки и бюджеты LowSpec ограничивают активную геометрию |
| Скрытые комнаты/секретная палуба могут усложнить карту и навигацию | Скрытые комнаты не участвуют в обычной достижимости; валидатор требует тайную связь и запрещает изолированные комнаты; скрытая палуба показывается только после раскрытия тайны |
| Статический кэш `MegaStationPlanCache` | Потокобезопасный FIFO на 8 записей с `Clear()`, план детерминирован — промах кэша не влияет на результат |
| UI-панель на 640×480 при большом числе палуб (12) | Вкладки автоматически сужаются до 48 px; карта масштабируется под сетку палубы; длинные тексты обрезаются `FitSingleLine`/`FitMultiline` |
| Интеграция в `StationHubController` | Изменения точечные: создание панели, `M`, `Opened/Closed`, `Dispose`; `StationHubView` и остальные панели не тронуты; при желании интеграцию можно отключить, не меняя ядро |
| Несовпадение текущего 3D-хаба и мега-плана | `MegaStationHubAdapter` явно разделяет `Mapped`/`Anchor`/`Secret`; `ResolveMegaPlayerRoom` безопасно откатывается на док, если зона не найдена |
| Культурные/строковые различия | Все строки формируются через `CultureInfo.InvariantCulture`, сравнения ordinal; тест культуронезависимости и скан запрещённых API |
| Бесшовный мир: несоответствие типов якорей (`StationInteriorAnchor`/`DockPortAnchor` в архитектуре vs `InteriorRoom` в текущем `WorldAnchorGraph`) | Маппинг изолирован в `MegaStationSeamlessBinding`; при появлении новых `AnchorKind` меняется только он; тесты проверяют иерархию и композицию трансформов |
| Бесшовный мир: бюджеты/LOD представления ещё не подключены к `SeamlessStreamingPlanner` в рантайме | Цели/бюджеты/якоря уже проходят прогон планировщика в unit-тесте (LowSpec-лимиты), представление подключается в Phase 2 без переписывания ядра |
| Бесшовный мир: `StationHubView` — legacy-оверлей с отдельной сценой | Не добавляем новых сцен/загрузочных экранов; карта — `Control`-оверлей; план вытеснения описан в §10.4/§13 |
