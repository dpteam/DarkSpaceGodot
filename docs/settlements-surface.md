# Dark Space — руины и поселения на поверхности, Phase 1

**Дата:** 2026-12-16
**Статус:** Phase 1 реализована в ветке `zz/settlements-surface`: вокруг посадочной площадки
детерминированно появляются 1–3 руины/поселения из каталогов `PlanetsExtra`, с низкополигональным
3D-визуалом, маркерами, взаимодействием `E`, реакциями местных, локальным журналом находок и HUD.
Снимок мира, digest, golden v9, сеть и сохранения не изменялись.
**Основание:** `ROADMAP.md` («Планетные структуры и руины», «Поселения по уровню развития»,
«Реакции местных»), `docs/planets-extra-phase0.md`, `docs/landing-surface-phase1.md`,
`docs/expedition-inventory.md`, `AGENT.md`.

---

## 1. Что появилось

- **Планировщик участка** `SurfaceSettlementPlanner` (`src/Core/Surface/SurfaceSettlementPlanner.cs`)
  детерминированно от `(planetSeed, siteSeed, planetType, hasLife)` выбирает и расставляет
  1–3 крупных объекта в радиусе 42–132 м от площадки. Объекты не ставятся на корабль, точку выхода,
  жидкость, шесть базовых точек и друг на друга.
- **Руины/структуры и поселения** берутся из `PlanetsExtra` через новые локальные фабрики
  `StructureGenerator.CreateSurfaceSite` и `SettlementGenerator.CreateSurfaceSite`: те же каталоги,
  состояния, опасности, лут, культура, язык, соцсеть и заготовленные реплики, что и в Phase 0.
- **Шесть базовых точек не тронуты:** `SurfaceLayout.Points`, `PoiCount = 6`, счётчик «Находки n/5»,
  сиды `surface-pois-v1`/`surface-height-v1` и существующие тесты остались прежними. Крупные объекты
  лежат в отдельном списке `SurfaceLayout.Features`, имеют собственную коллизию и радиус взаимодействия.
- **Биомная совместимость:** на `Ice` первая руина — `frozen_ruin`, на `Volcanic` — `burnt_ruin`,
  на `Oceanic`/`Jungle` — `overgrown_ruin`; остальные типы выбираются взвешенно из совместимых
  с биомом (`mine_shaft`, `impact_crater`, `wreck_field`, `ancient_beacon`, `temple_ruin`,
  `research_laboratory`, `military_outpost`, `sealed_vault`, `abandoned_building`).
- **Поселения по уровню развития:** на живых умеренных мирах — племена (`Tribal`) или современные
  города (`ModernCity`), в экстремальных условиях (`Ice/Toxic/Radioactive/Volcanic`) — купольные
  поселения (`DomeHabitat`), на остальных — `RuinedSettlement`. Орбитальные, астероидные и летающие
  города в наземный контакт не попадают.
- **Локальное состояние** `SurfaceFeatureSession`: статусы `Unexplored / Inspected / Looted / Contacted`,
  журнал находок, репутация у местных (промилле, −1000…+1000), однократная награда/реакция.

---

## 2. Как это работает

### 2.1. Планировщик

```csharp
SurfaceLayout layout = SurfaceLayoutGenerator.Create(
    planet.Seed,
    planet.Type,
    gravityInEarthG: landing.SurfaceGravityG,
    siteSeed: landing.SiteSeed,
    siteKind: landing.SiteKind,
    hasLife: planet.HasLife);

IReadOnlyList<SurfaceFeature> features = layout.Features;
```

Порядок в `SurfaceLayoutGenerator.Create`: сначала по-старому создаются 6 точек (тот же ГПСЧ и те же
вызовы, поэтому их координаты и `SurfaceYield` не изменились), затем `SurfaceSettlementPlanner.Plan`
вызывается на «пустом» участке с уже размещёнными точками. Сиды объектов:

```text
DeterministicRandom(SeedHelper.Combine(
    planetSeed, siteSeed, FromString("surface-features-v1"), (ulong)planetType, hasLife ? 1 : 0))
```

Планировщик делает до 64 попыток на объект; при неудаче использует детерминированный луч-запасной
вариант. Валидация: границы ходьбы, зазор от площадки/корабля/точки выхода, уровень жидкости,
расстояние до базовых точек и других объектов. Высота земли фиксируется `GroundHeightMeters =
layout.HeightAt(x, z)`.

### 2.2. Биомы и типы

| Биом | Предпочтительная руина | Предпочтительное поселение |
|---|---|---|
| `Ice` | `FrozenRuin` (`frozen_ruin`) | `DomeHabitat` (или совместимое) |
| `Volcanic` | `BurntRuin` (`burnt_ruin`) | `DomeHabitat` |
| `Oceanic`, `Jungle` | `OvergrownRuin` (`overgrown_ruin`) | `Tribal` / `ModernCity` при жизни, иначе `RuinedSettlement` |
| `Rocky`, `Desert` (с жизнью) | любой совместимый (взвешенно) | `Tribal` / `ModernCity` |
| `Rocky`, `Desert` (без жизни) | любой совместимый | `RuinedSettlement` |
| `Toxic`, `Radioactive` | любой совместимый | `DomeHabitat` |
| `Exotic` | любой совместимый | `RuinedSettlement` |
| `GasGiant` | — (не сажается) | — |

Для каждой руины/поселения сохраняются полные данные Phase 0: `StructureInstance` или
`SettlementInstance` (включая `ReactionKind`, `Disposition`, `ReputationDeltaHint`, `ReactionLines`,
`SocialNetworkName`, `LootText`, `ResearchValue`, `Story`). В `SurfaceFeature` также лежат
`Id`, `X/Z`, `GroundHeightMeters`, `FootprintMeters`, `CollisionRadius`, `InteractRadius`,
`MarkerHeightMeters`, `VisualVariant`, `Seed`.

### 2.3. Взаимодействие `E`

`SurfaceInteraction.FindCandidate` теперь возвращает и крупные объекты (`SurfaceInteractKind.Feature`).
В прогулке `SystemFlightView.HandleSurfaceFeature` передаёт объект в `SurfaceFeatureSession.Interact`:

1. **Руина, первый `E`** — осмотр: описание, локальная история, ценность исследования; статус
   `Inspected`, запись в журнал. Если лут есть, подсказка предлагает обыскать ещё раз.
2. **Руина, второй `E`** — лут: статус `Looted`, текст лута из каталога, запись в журнал.
   Третий `E` сообщает, что руины уже разграблены; награда не повторяется.
3. **Поселение, первый `E`** — первый контакт: показываются реплики местных (роль, тон, текст),
   описание, локальная соцсеть; репутация меняется на `ReputationDeltaHint` один раз; статус
   `Contacted`. Повторный `E` не начисляет репутацию и не дублирует реплики.
4. **Сброс** — `SurfaceFeatureSession.Reset()` при новой площадке/новой смене/входе в снижение.

Репутация, журнал и статусы — локальные данные представления вылазки; они не пишутся в
`SimulationSnapshot`, `Expedition`, `CommandCodec` и golden v9. Награда показывается в тосте и
журнале (предметы/количество уже рассчитаны `PlanetsExtra`), без изменения инвентаря симуляции.

### 2.4. HUD и сканер

`SurfaceHudOverlay` (`640×480`, PS1) получил:

- строку ближайшего объекта: `РУИНЫ: Заледеневшая руина · 62 м · не осмотрено` /
  `ПОСЕЛЕНИЕ: Племя · 48 м · осмотрено` / `… · разграблено` (слева от локатора, чтобы не перекрывать его);
- последнюю запись журнала находок/контактов над нижней подсказкой;
- ромбы руин (янтарные) и поселений (циан) на локаторе 80 м;
- подсказки `[E] — …` формируются существующим `SurfaceHudFormatter.Prompt` из `feature.Prompt`;
- тосты с описанием, историей, лутом и репликами местных.

Формат строки вынесен в чистый `SurfaceHudFormatter.FeatureLine`.

### 2.5. 3D-визуал (`SurfaceWorldView`)

Низкополигональные процедурные модели без внешних ассетов, Compatibility/ANGLE, LowSpec-совместимые:

- **Руины:** общая оболочка (стены с проёмом, колонны, капители, арка) + биомные детали:
  - `FrozenRuin` — ледяные блоки, кристаллические шпили, голубая гамма;
  - `BurntRuin` — обугленные балки, тлеющие угли, локальное оранжевое свечение;
  - `OvergrownRuin` — мох, лианы, кусты;
  - `Mine` — копёр, ствол шахты, вагонетка, рельсы; `Crater` — кольцо глыб и воронка;
  - `Wreckage` — панели и обломки; `Beacon` — мачта с мигающим маяком;
  - `Temple` — ступени, колонны, крыша, реликвия; `Laboratory` — модули, бак, антенна;
  - `Outpost` — бункер, вышка, антенна; `Vault` — корпус, дверь, рама, лампа;
  - `AbandonedBuilding` — оболочка руины.
- **Поселения:**
  - `Tribal` — три хижины, тотем, костёр с локальным светом;
  - `ModernCity` / `SpacerMegacity` — башни с полосами окон, антенна, площадка;
  - `DomeHabitat` — купола с полупрозрачным стеклом, основания, переходы, солнечные панели;
  - `RuinedSettlement` — наклонённые башни-призраки, окна, обломки;
  - `FloatingCity` — платформа на энергетической колонне (для полноты каталога).
- **Маркеры и подписи:** кольцо на земле, вертикальный луч, пульсирующий маркер, `Label3D`
  с именем и типом; после разграбления/контакта подпись тускнеет, маркер лута скрывается.
  Коллизии — окружности в `SurfaceLayout.ResolveWalkCollision` (остаются и после обыска).
- **LowSpec:** меньше/без локальных источников света у объектов, число примитивов умеренное;
  облака/осадки/рельеф не менялись.

---

## 3. Файлы

| Файл | Что внутри |
|---|---|
| `src/Core/Surface/SurfaceFeature.cs` | `SurfaceFeatureKind`, `SurfaceFeatureStatus`, `SurfaceFeature` (данные + ссылки на `StructureInstance`/`SettlementInstance`) |
| `src/Core/Surface/SurfaceFeatureSession.cs` | локальные статусы, журнал, репутация, `Interact`, `Reset` |
| `src/Core/Surface/SurfaceSettlementPlanner.cs` | детерминированное планирование и размещение 1–3 объектов |
| `src/Core/Surface/SurfaceLayout.cs` | аддитивное `Features`, коллизии крупных объектов |
| `src/Core/Surface/SurfaceLayoutGenerator.cs` | `hasLife`, вызов планировщика после базовых 6 точек |
| `src/Core/Surface/SurfaceInteraction.cs` | `SurfaceInteractKind.Feature`, поиск/осмотр объекта |
| `src/Core/Surface/SurfaceHudFormatter.cs` | `FeatureLine` |
| `src/Core/PlanetsExtra/StructureGenerator.cs` | аддитивный `CreateSurfaceSite` |
| `src/Core/PlanetsExtra/SettlementGenerator.cs` | аддитивный `CreateSurfaceSite` |
| `src/Gameplay/Landing/SurfaceWorldView.cs` | `BuildFeatures`, модели руин/поселений, маркеры, `SetFeatureStatus` |
| `src/Gameplay/Ship/SystemFlightView.Surface.cs` | сброс/синхронизация сессии, `E`-взаимодействие, строки HUD |
| `src/UI/Gameplay/Landing/SurfaceHudOverlay.cs` | строка объекта, журнал, ромбы на локаторе |
| `tests/UnitTests/SurfaceSettlementTests.cs` | 10 unit-тестов |
| `tests/IntegrationTests/SurfaceSettlementIntegrationTests.cs` | 2 интеграционных теста |

---

## 4. Проверка

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений / 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj` — **3053/3053** (из них 10 новых
  `SurfaceSettlementTests`: детерминизм и сохранность 6 точек, биомная совместимость руин и поселений,
  реакции/репутация, лут и повторный визит, коллизия/кандидат `Feature`, формат HUD, несажаемые
  биомы/невалидные аргументы, JSON round-trip и битые данные, запрещённые API).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **44/44** (2 новых сквозных теста:
  участок → `PlanetsExtraSaveState` → контакт/лут; биомы Ice/Volcanic/Oceanic и реакции).
- Headless smoke: `Godot_v4.7.1-stable_mono_win64_console.exe --headless --path . res://src/Gameplay/Ship/SystemFlightView.tscn --quit-after 150` — **exit 0**, без ошибок/исключений.
- Визуальные кадры Godot 4.7.1 mono, Compatibility/ANGLE, 640×480, временный QA-стенд (удалён):
  - `docs/screenshots/settlements-ice-frozen-ruin.png` — лёд: заледеневшая руина (колонны, арка, лёд, маркер);
  - `docs/screenshots/settlements-volcanic-burnt-ruin.png` — вулкан: сгоревшая руина (обугленные балки, угли, свет);
  - `docs/screenshots/settlements-oceanic-overgrown-ruin.png` — океан: заросшая руина (мох, лианы, кусты);
  - `docs/screenshots/settlements-oceanic-city.png` — поселение: современный город (башни, окна, маркер);
  - дополнительно проверено купольное поселение на льду (`DomeHabitat`) — купола и маркер видны.
  Все прогоны завершились с кодом 0, без ошибок шейдеров/движка.

---

## 5. Риски и границы

- **Локальность состояния:** статусы руин/поселений, журнал и репутация не сохраняются в сейв и не
  синхронизируются по сети — это presentation-слой вылазки (как и исследование точек участка до
  подключения к сейву). При новой посадке/смене сессия сбрасывается.
- **Награда без инвентаря:** лут и реплики используют данные `PlanetsExtra`, но не кладут предметы в
  `PlayerInventory`, чтобы не менять `SimulationSnapshot`/digest/golden v9 и не трогать `Core/Simulation`.
  Подключение к инвентарю — следующий шаг после согласования аддитивного действия симуляции.
- **Масштаб моделей:** радиусы застройки в каталоге (до 220 м) сжаты до 3.2–8 м на локальном участке
  150×150 м; отображаемая высота ограничена 12 м. Это художественная PS1-стилизация, а не
  полноразмерный мегаполис.
- **Газовые гиганты:** летающие города остаются только в данных каталога; на посадочном участке их
  нет, так как газовые гиганты не сажаются.
- **Опасности структур** (`StructureHazard`) отображаются в данных/тексте, но не наносят урон и не
  меняют выживание скафандра: среда и урон — отдельная подсистема.
- **Совместимость с общими файлами:** правки в `SurfaceLayoutGenerator.Create` аддитивны (необязательный
  `hasLife`), существующие вызовы без него получают руины/поселения с `hasLife = false`; базовые
  шесть точек, их сиды, `SurfaceYield`, снимок и golden не менялись.
