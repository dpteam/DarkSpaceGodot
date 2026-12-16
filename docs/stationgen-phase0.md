# Dark Space — процедурные станции: Phase 0 (детерминированное ядро планировок)

**Дата:** 2026-12-16
**Статус:** Phase 0 реализована изолированно в `src/Core/StationGen/**` (namespace `DarkSpace.Core.StationGen`).
В `StationHubView`, UI, `SimulationSnapshot`, `SnapshotDigest`, golden, сеть, сейв `SaveGame`, `GuideContent`
и существующие генераторы **не интегрирована**; существующие файлы проекта не изменялись.
**Основание:** `ROADMAP.md` (волна 2, «Процедурные станции и больше комнат — станции генерируются процедурно:
типы, планировки, этажи, десятки комнат и занятий, а не один фиксированный хаб»), `docs/station-hub-world.md`,
`docs/station-hub-fixes.md`, `docs/alife-phase1-station.md`, `docs/space-curiosities.md` (образец Phase 0),
`AGENT.md`.
**Область изменений:** только новые файлы `src/Core/StationGen/*.cs`, `tests/UnitTests/StationGen*Tests.cs`
и этот документ.

---

## 1. Назначение

Phase 0 даёт автономное детерминированное ядро планировок станций:

- каталог **9 типов/тем станций** с палитрой, стилем, населением, рисками, услугами, обязательными и
  предпочтительными комнатами;
- каталог **21 типа комнат/помещений** с категорией, классом размера/весом площади, правилом этажа,
  лимитом на станцию, ограничениями по типу станции, обязательными и опциональными слотами (NPC, терминалы,
  автоматы, койки, сундуки, рынок, доска, верстак, фабрикатор и т. д.), атмосферой (звук/свет) и шаблонами вывесок;
- stateless-генератор `StationLayoutGenerator.Generate(worldSeed, galaxyIndex, systemIndex, stationIndex, config)`
  с 8–30 комнатами, 1–4 этажами, BSP-планировкой без пересечений, графом проходов (остовное дерево + петли +
  лифты/грузовые подъёмы), дверями на общей стене, слотами и вывесками;
- валидатор `StationLayoutValidator.Validate(layout)` — метаданные, каталоги, этажи, комнаты/слоты,
  пересечения, обязательные комнаты, связи, остовное дерево, достижимость от дока и конкорса, двери, лимиты;
- JSON round-trip `StationLayoutSaveState` (версия схемы 1, кламп населения, отказ на битых/структурно
  повреждённых данных) для будущего кеша/сейва;
- модели для будущей визуализации: `StationLayout`, `StationFloor`, `RoomNode`, `RoomSlot`, `RoomConnection`,
  `DoorDef`, `RoomAtmosphere`;
- **41 unit-тест** (`StationGenCatalogTests`, `StationGenGeneratorTests`, `StationGenSaveStateTests`).

Лор — в рамках `SCENARIO.md`/`docs/station-hub-world.md`: Великий Архитектор, Орден Хранителей, Синдикат Пустоты,
«Утренняя Звезда», «Усталый штурман», «Вселенское Православие». Праздничных/пасхальных тем нет.

### 1.1. Файлы

| Файл | Основные типы |
|---|---|
| `StationGenEnums.cs` | `StationSizeClass`, `RoomCategory`, `RoomFloorRule`, `SlotKind`, `RoomConnectionKind`, `DoorKind`, `EdgeSide`, `StationRisk`, `StationService` |
| `StationGenSeeds.cs` | `StationGenDomain`, `StationGenSeeds` (`Root`, `PackLocation`, `For`, `BasisPoints`, `Mix`) |
| `StationTypeDefinitions.cs` | `StationPalette`, `StationRoomWeight`, `StationTypeDefinition` |
| `RoomTypeDefinitions.cs` | `RoomAtmosphere`, `RoomSlotSpec`, `RoomTypeDefinition` |
| `StationCatalog.cs` | `StationCatalog` (`StationTypes`, `RoomTypes`, индексы, `FindStationType`, `FindRoomType`, `IsRoomAllowedOnStation`) |
| `StationLayoutModels.cs` | `StationFloor`, `RoomNode`, `RoomSlot`, `RoomConnection`, `DoorDef`, `StationLayout` |
| `StationGenConfig.cs` | `StationGenConfig` (`Default`, `Validate`, `Clamped`, лимиты) |
| `StationLayoutGenerator.cs` | `StationLayoutGenerator` (`Generate`) |
| `StationLayoutValidator.cs` | `StationLayoutValidator` (`Validate`) |
| `StationLayoutValidationResult.cs` | `StationLayoutValidationResult` (`IsValid`, `Errors`) |
| `StationLayoutGeometry.cs` | internal-помощники `Overlaps`, `TryComputeDoor`, `AreAdjacent` |
| `StationLayoutSaveState.cs` | `StationLayoutSaveState` + вложенные DTO этажей/комнат/слотов/связей/дверей |

---

## 2. Каталог типов станций (9 тем)

Веса выбора (`SelectionWeight`) задают частоту типа по сиду. Размер станции растёт от класса к классу:
Small — до 16 комнат, Medium — 12–21, Large — от 17 до 28 комнат.

| Id | Название | Класс | Комнат | Этажей | Население | Вес | Обязательные комнаты (сверх дока и конкорса) |
|---|---|---|---:|---:|---:|---:|---|
| `coriolis_trade` | Кориолис-торговая | Medium | 14–21 | 1–3 | 450–2600 | 18 | `market_row`, `contracts_office`, `buffet_bar` |
| `orbital_industrial` | Орбитальная промышленная | Large | 18–28 | 2–4 | 800–6200 | 14 | `engineering_bay`, `reactor_core`, `cargo_hold`, `crew_quarters` |
| `asteroid_mining` | Астероидная шахтёрская | Medium | 12–20 | 1–3 | 250–1900 | 14 | `cargo_hold`, `garage_rovers`, `engineering_bay` |
| `order_monastery` | Храмовая / монастырь Ордена | Small | 9–15 | 1–2 | 90–750 | 10 | `chapel`, `crew_quarters` |
| `resort_hotel` | Курорт / отель | Large | 17–26 | 2–4 | 550–4200 | 9 | `vip_lounge`, `buffet_bar` |
| `naval_police` | Военная / полицейская | Large | 18–27 | 2–4 | 650–3600 | 10 | `security_post`, `armory`, `crew_quarters` |
| `science_observatory` | Научная / обсерватория | Medium | 13–20 | 2–3 | 160–1250 | 10 | `observatory`, `medbay` |
| `free_pirate` | Вольная / пиратская | Small | 8–14 | 1–2 | 70–950 | 12 | `buffet_bar`, `cargo_hold` |
| `hydroponic_agri` | Сельскохозяйственная / гидропоника | Small | 10–16 | 1–2 | 220–1600 | 10 | `hydroponics`, `cargo_hold` |

У каждого типа также есть:

- `Palette` — 4 цвета `#RRGGBB` (корпус, отделка, акцент, свет) и 4 ASCII-тега стиля;
- `PreferredRooms` — 9–14 предпочтительных комнат с положительными весами;
- `Risks` — 3–5 рисков из `StationRisk` (пиратство, контрабанда, радиация, карантин, забастовка и т. д.);
- `Services` — 7–11 услуг из `StationService` (рынок, заправка, ремонт, контракты, медицина, бар, аркада и т. д.);
- `NamePatterns` (шаблоны названия с `{0}` — топонимом) и `Descriptions` (лорные варианты).

---

## 3. Каталог типов комнат (21 помещение)

Класс размера комнаты задаёт вес площади: Small = 1 (`MinAreaCells` 70–230), Medium = 2 (120–420),
Large = 3 (220–640). Фактическая площадь прямоугольника, выделенного BSP-разбиением, проверяется валидатором.
`MaxPerStation = 0` — без ограничения количества. Пустой `AllowedStationTypes` — комната разрешена на всех станциях.

| Id | Название | Категория | Размер | Этаж | Лимит | Ограничение по типу станции |
|---|---|---|---|---:|---:|---|
| `concourse` | Конкорс / зал ожидания | Concourse | Medium | GroundOnly | 1 | все (обязательна) |
| `dock` | Док / причал | Dock | Large | GroundOnly | 1 | все (обязательна) |
| `contracts_office` | Канцелярия контрактов | Administration | Medium | Any | 1 | все |
| `market_row` | Рынок / торговый ряд | Commercial | Large | Any | 2 | все |
| `buffet_bar` | Буфет / бар | Food | Medium | Any | 2 | все |
| `chapel` | Храм / часовня | Sacred | Medium | Any | 1 | все |
| `crew_quarters` | Кубрик экипажа | Habitation | Medium | Any | 3 | все |
| `airlock_hangar` | Шлюз / ангар | Dock | Large | GroundOnly | 2 | все |
| `engineering_bay` | Инженерный отсек | Engineering | Medium | Any | 2 | все |
| `reactor_core` | Реакторная | Power | Large | Any | 1 | все |
| `medbay` | Медотсек | Medical | Medium | Any | 2 | все |
| `hydroponics` | Гидропоника / оранжерея | Agriculture | Medium | Any | 2 | все |
| `armory` | Оружейная / арсенал | Security | Medium | Any | 1 | `naval_police`, `free_pirate` |
| `security_post` | Пост охраны / полиции | Security | Medium | Any | 2 | все |
| `observatory` | Обсерватория | Science | Large | UpperOnly | 1 | `science_observatory`, `order_monastery` |
| `casino_arcade` | Казино / аркада | Leisure | Large | Any | 1 | `coriolis_trade`, `resort_hotel`, `free_pirate` |
| `garage_rovers` | Гараж / роверы | Garage | Large | GroundOnly | 1 | `asteroid_mining`, `orbital_industrial`, `resort_hotel`, `naval_police`, `hydroponic_agri`, `free_pirate`, `coriolis_trade` |
| `cargo_hold` | Склад / трюм | Cargo | Large | Any | 2 | все |
| `vip_lounge` | VIP / люкс | Luxury | Large | UpperOnly | 1 | `resort_hotel`, `coriolis_trade` |
| `maintenance_corridor` | Тех. коридор / вентиляция | Technical | Small | Any | без лимита | все |
| `quarantine_bay` | Карантин / изолятор | Quarantine | Medium | Any | 1 | `science_observatory`, `naval_police`, `orbital_industrial` |

Каждая комната содержит:

- `Slots` — 4–6 описаний слотов: обязательные (`IsRequired = true`, шанс 10000) и опциональные с шансом
  `ChanceBasisPoints` (0..10000). Типы слотов: `Terminal`, `Npc`, `VendingMachine`, `Bed`, `Locker`,
  `MarketStall`, `ContractBoard`, `Workbench`, `Fabricator`, `Crate`, `Chest`, `ArcadeCabinet`, `GameTable`,
  `ChapelAltar`, `HydroponicBed`, `ReactorConsole`, `MedicalScanner`, `ObservationWindow`, `Turret`,
  `SecurityDesk`, `Sign`, `FuelKiosk`, `VehicleBay`, `QuarantinePod`, `CargoRack`;
- `Atmosphere`: `AmbientSoundId`/`AmbientSoundLabel`, `LightPresetId`, `LightColorHex`, `LightLevelPercent`;
- `SignPatterns` — 3 шаблона вывески с `{0}` (процедурный позывной, например «Тихий причал»).

---

## 4. Сиды и детерминизм

```
root = SeedHelper.Combine(worldSeed, SeedHelper.FromString("stationgen"),
                          (ulong)ContentVersion, (ulong)RulesetVersion)
key  = ((ulong)(uint)galaxyIndex << 32) | (uint)systemIndex      // PackLocation
For(root, domain, key, purpose, index):
    h = Mix(root ^ Mix(domain + φ))
    h = Mix(h ^ Mix(key + φ))
    h = Mix(h ^ Mix(purpose + φ))
    h = Mix(h ^ Mix((uint)index + φ))
    return h
φ = 0x9E3779B97F4A7C15, Mix — финализатор SplitMix64
```

`ContentVersion = 1`, `RulesetVersion = 1`. Домены: `Layout = 1`, `Interior = 2`.
Назначения (`Purpose*`): 1 — выбор типа станции, 2 — сид экземпляра станции, 3 — имя/позывной,
4 — идентификатор, 5 — слоты, 6 — имена комнат/вывески.

Независимые потоки `DeterministicRandom` создаются от `For(root, domain, key, purpose, stationIndex)`:
выбор типа, имя/код, имена комнат, слоты и основной поток планировки (комнаты, этажи, BSP, связи, население).
Тег `"stationgen"` не пересекается с legacy-тегами (`galaxy`, `system`, `planet`, `orbit`, `station-v2`).

Запрещённые API (проверяется тестом по исходникам `src/Core/StationGen`): `DateTime.Now/UtcNow/Today`,
`DateTimeOffset.Now/UtcNow`, `System.Random`, `new Random(`, `Random.Shared`, `Guid.NewGuid`, `GetHashCode`,
`Godot`, `Console.WriteLine`, `Environment.TickCount`, `Stopwatch`. Строки и числа форматируются через
`CultureInfo.InvariantCulture`; строковые сравнения — ordinal.

Закреплённые тест-векторы:

- `StationGenSeeds.Root(0x51A7) = 0x836A580DA633684F`;
- `For(root, Layout, PackLocation(0, 1), PurposeLayoutSeed, 0) = 0xCF938839303DA83C`;
- `For(root, Layout, PackLocation(0, 1), PurposeTypePick, 0) = 0x1239C267456DAC02`;
- `For(root, Interior, PackLocation(1, 0), PurposeSlots, 3) = 0x5F5169581032AE6F`.

---

## 5. Алгоритм генерации

1. **Валидация входа:** `galaxyIndex` 0..255, `systemIndex` 0..4095, `stationIndex` 0..1023,
   `StationGenConfig.Validate()` (иначе `ArgumentOutOfRangeException`).
2. **Тип станции:** взвешенный выбор по `SelectionWeight` (суммарный вес 107).
3. **Имя, код, описание, население:** топоним из фиксированного списка + шаблон типа; код `[A-Z]-[NNN]`;
   население `NextInt(PopulationMin, PopulationMax + 1)` с клампом 0..200000.
4. **Число комнат и этажей:** диапазоны типа пересекаются с `StationGenConfig` (`Clamped`); если после
   пересечения диапазон пуст — берётся диапазон конфигурации. Этажей не меньше, чем нужно для вместимости
   комнат (по 8 комнат на палубу), и не меньше 2, если у типа обязательна `UpperOnly`-комната; лишние комнаты
   сверх вместимости отбрасываются клампом. Итог — 8..30 комнат и 1..4 этажа.
5. **Набор комнат:** сначала обязательные (`dock`, `concourse`, затем `RequiredRoomTypes` типа без дублей),
   затем добор до нужного числа взвешенным выбором из `PreferredRooms` с учётом `MaxPerStation`,
   `AllowedStationTypes` и совместимости с числом этажей (`UpperOnly` пропускается при 1 этаже).
6. **Распределение по этажам:** сначала `GroundOnly` (этаж 0), затем `UpperOnly` (этажи ≥ 1), затем `Any`
   (взвешенно по числу свободных мест, до 8 комнат на палубу). Пустая палуба заполняется переносом
   одной `Any`-комнаты с более загруженной палубы.
7. **Сетка и BSP:** для каждой палубы целевая площадь = `сумма AreaWeight × 130` ячеек; ширина ≈
   `round(sqrt(площадь × 1.4))`, глубина = `ceil(площадь / ширина)`, обе в 12..128. Комнаты палубы
   детерминированно перемешиваются и рекурсивно делятся на две группы с весами, максимально близкими
   к половине; разрез идёт по длинной стороне с пропорцией весов. Листья дерева разбиения — прямоугольники
   комнат, полностью замощающие палубу без пересечений и зазоров.
8. **Связи:**
   - для каждого этажа — BFS-остовное дерево по общим стенам (для этажа 0 старт — док): `Corridor`,
     `Doorway`, `ServiceDoor` (если одна из комнат техническая) или `EmergencyPassage`;
   - вертикальные связи между соседними этажами: случайная (детерминированная) комната с каждой стороны,
     `CargoLift` если участвует склад/гараж, иначе `Elevator`;
   - дополнительные петли (`IsLoop = true`) по неиспользованным общим стенам: шанс
     `LoopChanceBasisPoints`, не больше `MaxExtraLoops`.
   Итого не петлевых связей ровно `Rooms.Count − 1` (дерево, связывающее все комнаты), петли добавляются сверху.
9. **Двери:** для каждой связи: горизонтальная — `TryComputeDoor` (середина общей стены, сторона от
   комнаты A к B), вертикальная — `Side = Internal`, ячейка = центр комнаты A. Тип двери выводится из
   типа связи (`Archway`, `SlidingDoor`, `ServiceHatch`, `Elevator`, `CargoLift`, `EmergencyDoor`).
10. **Комнаты, слоты, вывески:** код секции = `<буква палубы>-<NN>`; название и вывеска = шаблон типа
    комнаты с позывным; слоты — обязательные + прошедшие шанс опциональные; ячейки слотов выбираются
    детерминированным перемешиванием ячеек комнаты (без повторов).
11. **Самопроверка:** валидатор запускается перед возвратом; при нарушении (ошибка каталога) бросается
    `InvalidOperationException`.

### 5.1. Настройки и клампы

`StationGenConfig.Default`: `MinRooms = 8`, `MaxRooms = 30`, `MinFloors = 1`, `MaxFloors = 4`,
`LoopChanceBasisPoints = 4500`, `MaxExtraLoops = 6`.

- `Validate()` бросает `ArgumentOutOfRangeException` на выход за поддерживаемые пределы
  (комнаты 8..30, `MaxRooms >= MinRooms`, этажи 1..4, шанс петель 0..10000, петли 0..16).
- `Clamped()` — идемпотентная копия, прижатая к этим пределам (используется генератором при пересечении
  диапазонов типа и конфигурации).
- Генератор дополнительно клампит: число комнат по вместимости этажей (8 на палубу), число этажей по
  глобальному лимиту 4 и обязательным `UpperOnly`-комнатам, население по 0..200000.

---

## 6. Валидатор

`StationLayoutValidator.Validate(layout)` возвращает `StationLayoutValidationResult`:
`IsValid` и `Errors` (пустой список — валидно). Проверяется:

- метаданные: известный тип станции, совпадение `SizeClass`, непустые имя/код/описание, население 0..200000;
- этажи: 1..4, индексы 0..N−1, уникальные непустые коды и названия, сетка 4..128 по каждой оси;
- комнаты: 8..30, `Id == позиция`, известный тип, `AllowedStationTypes`, `FloorRule`, площадь в
  `MinAreaCells..MaxAreaCells`, границы палубы, `MaxPerStation`, уникальные коды, непустые имя/вывеска,
  непустые слоты, `Id == позиция`, допустимый `SlotKind`, подпись, ячейка внутри комнаты, наличие всех
  обязательных слотов (с учётом количества), непересечение прямоугольников на одном этаже, 1..8 комнат на палубу;
- обязательные комнаты: `dock`, `concourse` (обе на этаже 0) и `RequiredRoomTypes` типа;
- связи: `Id == позиция`, известный `RoomConnectionKind`, корректные ссылки на комнаты, без самоссылок и
  дублей пар, этажи совпадают с комнатами; горизонтальная связь — только при общей стене и не лифт;
  вертикальная — только `Elevator`/`CargoLift` между соседними этажами;
- связность: не петлевых связей ровно `Rooms.Count − 1`, остовное дерево связывает все комнаты, все комнаты
  достижимы от дока и от конкорса (по всем связям);
- двери: `Id == позиция`, допустимые `DoorKind`/`EdgeSide`, ссылка на связь, совпадение комнат, для
  горизонтальной — сторона и координаты совпадают с серединой общей стены, для вертикальной —
  `Side = Internal`, этаж комнаты A, тип `Elevator`/`CargoLift`, ячейка внутри комнаты A; у каждой связи
  есть дверь.

`Validate(null)` возвращает невалидный результат с ошибкой, а не бросает исключение.

---

## 7. Публичный API (кратко)

```csharp
using DarkSpace.Core.StationGen;

// Каталоги
IReadOnlyList<StationTypeDefinition> types = StationCatalog.StationTypes;   // 9
IReadOnlyList<RoomTypeDefinition> rooms = StationCatalog.RoomTypes;          // 21
StationTypeDefinition? trade = StationCatalog.FindStationType("coriolis_trade");
RoomTypeDefinition? chapel = StationCatalog.FindRoomType("chapel");
bool allowed = StationCatalog.IsRoomAllowedOnStation(chapel!, "order_monastery");

// Генерация (worldSeed, galaxyIndex, systemIndex, stationIndex = 0, config = null)
StationLayout layout = StationLayoutGenerator.Generate(
    worldSeed: 0x51A7UL, galaxyIndex: 0, systemIndex: 12, stationIndex: 0);

string typeId = layout.StationTypeId;       // например, "science_observatory"
string name = layout.Name;                  // например, «Обсерватория «Кальдан»»
string code = layout.RegistryCode;          // например, "K-417"
int population = layout.Population;
foreach (StationFloor floor in layout.Floors) { /* Index, Code, Name, GridWidth, GridDepth */ }
foreach (RoomNode room in layout.Rooms)
{
    // Id, Floor, TypeId, Name, Code (например "A-01"), SignText,
    // X, Y, Width, Depth, AreaCells, CenterX, CenterY, Slots, Atmosphere
    foreach (RoomSlot slot in room.Slots)
    {
        // Id, Kind, Label, CellX, CellY, IsInteractable, IsRequired
    }
}
foreach (RoomConnection c in layout.Connections) { /* RoomAId, RoomBId, Kind, IsLoop, IsVertical */ }
foreach (DoorDef d in layout.Doors) { /* ConnectionId, Kind, Floor, Side, CellX, CellY */ }

// Валидация
StationLayoutValidationResult result = StationLayoutValidator.Validate(layout);
bool ok = result.IsValid;                  // Errors — список нарушений

// Настройки и клампы
StationGenConfig narrow = new()
{
    MinRooms = 9,
    MaxRooms = 14,
    MinFloors = 1,
    MaxFloors = 2,
    LoopChanceBasisPoints = 0,
    MaxExtraLoops = 0,
};
StationLayout small = StationLayoutGenerator.Generate(0x51A7UL, 0, 3, 0, narrow);

// JSON round-trip для кеша/сейва
StationLayoutSaveState state = StationLayoutSaveState.FromLayout(layout);
string json = state.ToJson();                      // инвариантная культура, Formatting.None
StationLayoutSaveState loaded = StationLayoutSaveState.FromJson(json);
StationLayout restored = loaded.ToLayout();        // кламп населения + полная валидация
```

Исключения:

- `ArgumentOutOfRangeException` — недопустимые `galaxyIndex`/`systemIndex`/`stationIndex`, некорректный
  `StationGenConfig` (в `Generate` и `Validate`);
- `ArgumentNullException` — `null` в `StationLayoutSaveState.FromJson`, `FromLayout`, `FindStationType`,
  `FindRoomType`, `IsRoomAllowedOnStation`;
- `InvalidDataException` — битый/неподдерживаемый JSON, отсутствующие списки, `null`-записи, структурные
  нарушения планировки при `ToLayout()`;
- `InvalidOperationException` — только при ошибке каталога (обязательная комната не найдена или
  сгенерированная планировка не прошла самопроверку).

---

## 8. JSON-сохранение (`StationLayoutSaveState`)

Схема `SchemaVersion = 1`, поля: `WorldSeed`, `GalaxyIndex`, `SystemIndex`, `StationIndex`, `StationSeed`,
`StationTypeId`, `Name`, `RegistryCode`, `Description`, `SizeClass`, `Population`, списки `Floors`, `Rooms`
(со `Slots`), `Connections`, `Doors`. Все поля документированы XML-doc; вложенные DTO:
`StationFloorSaveState`, `RoomSaveState`, `RoomSlotSaveState`, `ConnectionSaveState`, `DoorSaveState`.

- `FromLayout(layout)` → DTO; `ToJson()` → детерминированная строка без пробелов (`Formatting.None`,
  `CultureInfo.InvariantCulture`, `TypeNameHandling.None`), порядок списков сохраняется.
- `FromJson(json)` проверяет непустоту, корректность JSON, `SchemaVersion == 1`, наличие всех четырёх
  списков и отсутствие `null`-записей; иначе `InvalidDataException`.
- `ToLayout()` собирает модели, **клампит `Population`** в 0..200000, затем вызывает валидатор и при любой
  структурной ошибке (неизвестный тип/комната, пересечение, разрыв связности, смещённая дверь, неверный enum,
  дубликат кода, отсутствие дока, пустой список дверей и т. п.) бросает `InvalidDataException`.
- Повторный round-trip `FromLayout(ToLayout(FromJson(json)))` даёт ту же JSON-строку; планировка
  восстанавливается бит-в-бит по полям.

Пример JSON (фрагмент, поля идут в порядке объявления):

```json
{"SchemaVersion":1,"WorldSeed":20903,"GalaxyIndex":0,"SystemIndex":12,"StationIndex":0,"StationSeed":...,"StationTypeId":"coriolis_trade","Name":"Тор «Кальдан»","RegistryCode":"K-417","Description":"...","SizeClass":1,"Population":1200,"Floors":[{"Index":0,"Code":"A","Name":"Главная палуба","GridWidth":45,"GridDepth":20}],"Rooms":[{"Id":0,"Floor":0,"TypeId":"dock","Name":"Док «Тихий причал»","Code":"A-01","SignText":"Док «Тихий причал»","X":0,"Y":0,"Width":25,"Depth":20,"Slots":[...]}],"Connections":[...],"Doors":[...]}
```

---

## 9. Что НЕ входит в Phase 0

- Нет изменений `StationHubView`, `StationHubView.World/Rooms/Player`, `HubInteractable`, UI, `GuideContent`,
  `SimulationSnapshot`, `SnapshotDigest`, `WorldSimulation`, golden v8, `SaveGame`/миграций и сети.
- Нет 3D-геометрии, мешей, материалов, шейдеров, звуков и реального строительства комнат в Godot: Phase 0 —
  только данные и алгоритмы планировки.
- Нет стриминга/загрузки комнат, перехода между этажами в рантайме, размещения NPC по слотам и запуска
  мини-игр/контрактов в новых комнатах.
- Нет генерации планетных поселений (используется тот же будущий слой, но правила планет — в следующих фазах).
- Нет экономики/рынка/производственных профилей, привязанных к типам станций, и сохранения прогресса
  посещённых станций.
- Нет сетевой синхронизации и снапшотов станций.

---

## 10. План интеграции (следующие фазы)

1. **Кеш и снимок станции.** Хаб/полёт при подходе к станции вызывает
   `StationLayoutGenerator.Generate(worldSeed, galaxyIndex, systemIndex, stationIndex)` (сид полностью
   производный, без RNG-порядка) и кладёт `StationLayoutSaveState` в кеш/сейв v2 (`ToJson`/`FromJson`).
   Индексация станции в системе: первый шаг — `stationIndex = 0` для существующей станции системы,
   далее — по числу станций из `StarSystemData`.
2. **Совместимость с `StationHubView`.** Для фиксированного хаба ввести адаптер: комнаты `concourse`,
   `contracts_office`, `chapel`, `buffet_bar`, `crew_quarters`, `airlock_hangar`/`dock` уже имеют аналоги в
   хабе; слоты `Terminal`, `Npc`, `ContractBoard`, `FuelKiosk` маппятся на существующие `HubInteractable`.
   Остальные комнаты подключаются по мере появления визуальных оболочек; флаг конфигурации позволяет
   сохранить прежний хаб по умолчанию и не менять golden.
3. **3D-строительство.** По `StationFloor.GridWidth/GridDepth`, `RoomNode.X/Y/Width/Depth` и `Code`
   строить пол/стены/проёмы; по `DoorDef` — арки/створки/лифты; по `RoomSlot` — точки взаимодействия и
   NPC; по `RoomAtmosphere` — звук/свет; по `StationPalette` — материалы. Всё процедурно, без ассетов.
4. **Этажи и лифты.** `RoomConnection` с `IsVertical` и `DoorDef` с `Side = Internal` задают пары
   лифтов/подъёмников; контроллер игрока переключает палубу по взаимодействию с дверью лифта.
5. **События/контент.** `StationRisk` и `StationService` типа станции — вход для `EventDirector`
   («Чернильница») и `LivingStationGenerator` (настроение/новости/слухи); привязка к комнатам — через
   `RoomNode.TypeId`/слоты, без изменения существующих модулей на первом шаге.
6. **Сеть.** Хост транслирует `(worldSeed, galaxyIndex, systemIndex, stationIndex)`; клиенты
   восстанавливают одинаковый `StationLayout` локально (детерминизм гарантирован тест-векторами);
   меняющиеся состояния дверей/лифтов — отдельными событиями позже.
7. **Путеводитель.** После интеграции — статьи с типами станций/комнат (тексты каталога уже готовы как
   источник лора), обновление `ROADMAP.md`/`MEMORY.md` — отдельным коммитом интегратора.

---

## 11. Тесты и проверка

- `tests/UnitTests/StationGenCatalogTests.cs` — объёмы каталогов (9 типов станций, 21 тип комнат),
  уникальность ASCII-слагов, палитры/стили, диапазоны комнат/этажей/населения, риски/услуги, шаблоны имён
  и вывесок, слоты и обязательные слоты, атмосфера, допустимость комнат по типам станций, достижимость
  каждой комнаты каталога, поиск по id и `null`-аргументы.
- `tests/UnitTests/StationGenGeneratorTests.cs` — детерминизм одинаковых входов, различие станций от
  мира/галактики/системы/индекса станции, достижимость всех 9 типов станций и всех 21 типов комнат на
  наборе из 700 сидов, рост размера станции по классам (средние и границы), валидность 192 планировок на
  разных мирах, геометрия без пересечений, достижимость от дока/конкорса, соответствие дверей стенам и
  лифтам, инварианты контента, сужение диапазонов и петель конфигурацией, `Validate`/`Clamped`,
  исключения на неверных индексах/конфигурации, культуронезависимость (`ru-RU`/`en-US`/`de-DE`/invariant),
  неизменность legacy-генерации, тест-векторы сидов, обнаружение валидатором пересечений/разрыва
  связности/неизвестных типов.
- `tests/UnitTests/StationGenSaveStateTests.cs` — JSON round-trip без потерь (включая слоты и атмосферу),
  кламп населения (сверху, снизу, граница), отказ `FromJson` на битом JSON/версии/`null`-списках и
  записях, отказ `ToLayout` на структурных повреждениях (неизвестный тип, пересечение, удалённая связь,
  смещённая дверь, неверный enum, неверный класс размера, дубликат кода, пустое имя, слот вне комнаты,
  отсутствие дока, пустые двери), статическая проверка исходников `src/Core/StationGen` на отсутствие
  запрещённых API.

Проверка на момент сдачи:

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений, 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj` — **1640/1640 пройдено** (включая 41 новый тест StationGen).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **33/33 пройдено**.
- Godot не запускался (Phase 0 не затрагивает сцены и UI).
