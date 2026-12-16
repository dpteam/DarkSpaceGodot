# Dark Space — события неба на планете: Phase 0

**Дата:** 2026-12-16
**Статус:** Phase 0 готов (ядро + интеграция поверхности/полёта + HUD, тесты и визуальная проверка).
**Ветка:** `zz/sky-events` (от `dc47b45`).
**Главное правило:** события неба — **презентационный слой**. Они не входят в
`SimulationSnapshot`, не меняют `SnapshotDigest`/golden v9, не влияют на экономику,
A-Life, сеть и сохранения мира.

---

## 1. Что сделано

- **Детерминированное ядро** `src/Core/SkyEvents/**`: каталог типов, контекст планеты,
  иерархические сиды, планировщик по глобальной сетке слотов, директор окон, состояние журнала.
- **17 типов событий:** метеорный поток, болид, пролетающий астероид, торговый/патрульный/
  пиратский корабль и борт «Сектантов», спутник, станция над горизонтом, северное сияние,
  пылевая и кислотная бури, прилив, затмение, солнечная вспышка/радиация, падающие обломки,
  спускаемая капсула.
- **Окна и редкость:** глобальная сетка слотов по 120 с, шанс события в слоте 30 %,
  взвешенный выбор только совместимых с планетой типов; не более одного события на слот.
- **Интеграция `SystemFlightView`:** расписание строится от `(worldSeed, система, планета,
  simTime)`; на поверхности рисуется low-poly сцена неба (штрихи метеоров, силуэт корабля,
  полосы сияния, пелена бури, приливная пена, диск затмения, вспышка, капсула, обломки).
- **HUD и подсказки:** строка «НЕБО · …» с направлением, высотой и обратным отсчётом
  (`ShipHud` в полёте, `SurfaceHudOverlay` на поверхности), тост при начале события,
  короткие строки сканера/журнала в `SkyEventText`.
- **Состояние:** JSON-журнал наблюдений `SkyEventState` (schema v1, до 64 записей),
  устойчивая загрузка (`Ok`/`Repaired`/`Empty`/`Corrupt`), идемпотентная запись.
- **LowSpec:** меньше мешей и полос (4 метеора / 4 полосы сияния / 5 листов бури / 3 пены
  вместо 8 / 7 / 9 / 6), без частиц и постобработки.
- **Тесты:** 4 unit-файла + 1 integration-файл (см. §11).

---

## 2. Архитектура

```
DarkSpace.Core.SkyEvents                     (чистое ядро, без Godot)
├─ SkyEventEnums.cs        типы, категории, редкость, последствия, место, биомы
├─ SkyEventDefinition.cs   неизменяемое описание типа + Validate()
├─ SkyEventCatalog.cs      единственный источник весов/окон/текстов (17 типов)
├─ SkyEventSeeds.cs        домен "skyevents", SplitMix64-сиды, версии контента/правил
├─ SkyEventPlanetContext.cs контекст планеты/наблюдателя + Signature
├─ SkyEventPlanConfig.cs   слот 120 с, окно 960 с, шанс 3000 bp
├─ SkyEventWindow.cs       полуоткрытое окно [Start; End), выравнивание по сетке
├─ SkyEventPlanner.cs      Plan()/BuildSlotEvent(): расписание как чистая функция
├─ SkyEventInstance.cs     экземпляр события + SkyEventSnapshot для HUD
├─ SkyEventPlan.cs         упорядоченный план, ActiveAt/PrimaryAt/NextAfter
├─ SkyEventDirector.cs     Step(), Active, Primary, Next, пересборка окон
├─ SkyEventStepResult.cs   Started/Ended/Active/Primary/Replanned
├─ SkyEventState.cs        JSON-журнал наблюдений и счётчики
└─ SkyEventText.cs         строки HUD/сканера/журнала (InvariantCulture)

DarkSpace.Gameplay.Ship
├─ SystemFlightView.SkyEvents.cs   покадровая интеграция, HUD-строки, 3D-сцена неба
├─ SystemFlightView.Surface.cs     вызов UpdateSkyEvents(present) каждый кадр
├─ ShipHud.cs                      строка неба над приборной панелью
└─ SurfaceHudOverlay.cs            строка неба в правом верхнем углу поверхности
```

Директор не хранит мир и не пишет в снимок: он лишь двигает окно расписания и отдаёт
дельту «что началось / закончилось / видно сейчас». Представление само решает, как показать
событие, и может быть потеряно без последствий для симуляции.

---

## 3. Детерминизм и формулы

### 3.1. Сиды

```
root      = Combine(worldSeed, FromString("skyevents"), ContentVersion, RulesetVersion)
systemKey = (galaxyIndex << 32) | systemIndex
hash(p)   = SplitMix64(root ^ Mix(systemKey) ^ Mix(planetSeed) ^ Mix(p) ^ Mix(slotIndex))
```

Назначения (`Purpose*`): `Spawn = 1`, `Pick = 2`, `InstanceSeed = 3`, `Identity = 4`.
Домен `"skyevents"` отдельный, поэтому генерация неба **не сдвигает существующие миры,
системы и golden-снимки**. Нет `System.Random`, `Guid`, `DateTime.Now`, строковых хешей .NET,
культуры и обращений к Godot (это проверяет unit-тест исходников ядра).

`ContentVersion = 1`, `RulesetVersion = 1`. Любое изменение порядка/весов каталога или формул
обязано увеличить соответствующую версию — иначе старые расписания перестанут совпадать.

### 3.2. Сетка слотов и редкость

- Слот `k` покрывает `[k·120; (k+1)·120)` секунд; в слоте не более одного события.
- `slotIndex = floor(simTime / 120)`.
- Событие в слоте есть, если `hash(PurposeSpawn) mod 10000 < 3000` (30 %).
- Тип выбирается взвешенно среди **совместимых** с контекстом:
  `roll = hash(PurposePick) mod totalWeight`, далее вычитаются веса по порядку каталога.
- Номинально это ≈ одно событие на 400 с; на практике средний интервал 100–1200 с
  (проверяется тестом `Frequency_IsSparseButPresent_AndRarityIsOrdered`).
- Перекрывающиеся окна согласованы: план для `[480; 5280)` совпадает с планом `[0; 4800)`
  на общем участке — расписание зависит только от номера слота, а не от истории вызовов.

### 3.3. Параметры экземпляра

```
duration   = round(U(minDuration, min(maxDuration, 120 − 2)), 3)
offset     = round(U(0, 120 − duration − 2), 3)
start      = slotStart + offset
altitude   = round(U(def.MinAltitude, def.MaxAltitude), 2)
azimuth    = round(U(0, 360), 2)
brightness = clamp(def.Brightness · U(0.85, 1.15) · nightBoost, 0.05, 1)
speed      = clamp(def.AngularSpeed · U(0.75, 1.30), 0, 90)
size       = round(def.AngularSize · U(0.80, 1.25), 2)
nightBoost = night ? 1.0 : 0.75
```

Страховочный зазор 2 с гарантирует, что событие не пересекает границу слота, поэтому
два события никогда не идут одновременно. Огибающая интенсивности:

```
p     = (t − start) / duration
rise  = smoothstep(0, 0.14, p)
fall  = smoothstep(0, 0.20, 1 − p)
intensity = clamp(rise · fall, 0, 1)
```

Текущий азимут: `startAzimuth + speed · (t − start)` по модулю 360°. Для метеоров скорость —
это скорость самих штрихов, а не дрейф всего поля (базовый азимут восстанавливается в
представлении).

### 3.4. Условия совместимости

- место наблюдения (`Ground`/`Orbit`) пересекается с `SkyEventSite` типа;
- тип планеты пересекается с `SkyBiomeMask` (каменистый, газовый, ледяной, океанический,
  вулканический, токсичный, радиоактивный, пустынный, джунглевый, экзотический);
- на газовом гиганте **с поверхности** событий нет (там не садятся);
- `RequiresNight` — только атмосферные явления (сияние), порог ночи `Daylight01 < 0.35`;
- `RequiresAtmosphere` — болид, бури, обломки, капсула (каменистые миры считаются
  почти безвоздушными);
- `RequiresSurfaceLiquid` — прилив; `RequiresStation` — станция над горизонтом;
- `RequiresAsteroidBelt` — пролетающий астероид.

Орбитальный контекст использует `Daylight01 = 0.5` (нейтральные сумерки), поэтому наземные
ночные явления (сияние) в полёте не появляются.

---

## 4. Типы событий и частоты

Каталог — стабильный список; порядок входит в выбор через веса. Суммарный вес — 178.

| id | Название | Вес | Окно, с | Высота | Условия | Редкость / опасность / последствия |
|---|---|---:|---:|---:|---|---|
| `meteor-shower` | Метеорный поток | 24 | 10–26 | 25–72° | — | нечастое / 0 / только вид |
| `bolide` | Болид | 7 | 4–8 | 12–48° | атмосфера | редкое / 1 / опасность |
| `asteroid-pass` | Пролетающий астероид | 8 | 22–48 | 15–58° | пояс астероидов | редкое / 1 / находка |
| `ship-trade` | Торговый корабль | 22 | 26–60 | 8–36° | — | обычное / 0 / помощь |
| `ship-patrol` | Патрульный корабль | 16 | 24–56 | 10–40° | — | обычное / 0 / только вид |
| `ship-pirate` | Пиратский корабль | 10 | 20–46 | 6–30° | — | нечастое / 2 / опасность |
| `ship-cult` | Корабль «Сектантов» | 5 | 30–70 | 8–34° | — | редкое / 1 / шум |
| `satellite-pass` | Спутник над головой | 12 | 34–80 | 30–78° | — | нечастое / 0 / только вид |
| `station-pass` | Станция над горизонтом | 8 | 45–96 | 5–32° | станция в системе | нечастое / 0 / только вид |
| `aurora` | Северное сияние | 12 | 50–108 | 28–76° | ночь, атмосфера, биом | нечастое / 0 / только вид |
| `dust-storm` | Пылевая буря | 12 | 46–104 | 4–18° | атмосфера, пустыня/камень/вулкан | обычное / 1 / опасность |
| `acid-storm` | Кислотная буря | 9 | 40–92 | 6–24° | атмосфера, токсичный/радиоактивный | нечастое / 2 / радиация |
| `tide-surge` | Прилив | 8 | 44–100 | 1–6° | жидкость, океан/джунгли/лёд/токсичный | нечастое / 1 / опасность |
| `eclipse` | Затмение | 4 | 32–84 | 26–74° | — | редкое / 0 / только вид |
| `solar-flare` | Солнечная вспышка | 5 | 22–62 | 18–70° | — | редкое / 2 / радиация |
| `debris-fall` | Падающие обломки | 10 | 14–34 | 20–64° | атмосфера | нечастое / 1 / находка |
| `descent-capsule` | Спускаемая капсула | 6 | 22–52 | 12–42° | атмосфера | исключительное / 0 / помощь |

Маски биомов и места наблюдения заданы в `SkyEventCatalog`; все четыре редкости и все шесть
типов последствий задействованы хотя бы одним событием (проверяется тестом).

---

## 5. API

```csharp
using DarkSpace.Core.SkyEvents;

// Контекст фиксируется на высадку/выход к планете, а не пересчитывается каждый кадр.
SkyEventPlanetContext context = SkyEventPlanetContext.Ground(
    worldSeed, galaxyIndex, systemIndex, bodyIndex, planet, starClass,
    daylight01, hasStation, hasAsteroidBelt, hasSurfaceLiquid, gravityG);
// или SkyEventPlanetContext.Orbit(worldSeed, galaxyIndex, systemIndex, bodyIndex,
//                                 planet, starClass, hasStation, hasAsteroidBelt, gravityG)

// План на окно: чистая функция (тот же контекст + окно → тот же список).
SkyEventPlan plan = SkyEventPlanner.Plan(
    context, new SkyEventWindow(0.0, 960.0), SkyEventPlanConfig.Default);
SkyEventInstance? single = SkyEventPlanner.BuildSlotEvent(context, SkyEventPlanConfig.Default, slot: 42);
int totalWeight = SkyEventPlanner.CompatibleWeight(context);
bool possible = SkyEventPlanner.IsCompatible(SkyEventCatalog.ById("aurora")!, context);

// Директор: держит текущее окно и двигает его.
var director = new SkyEventDirector(context, simTime: present.SimTime);
SkyEventStepResult step = director.Step(present.SimTime);
// step.Started / step.Ended / step.Active / step.Primary / step.Replanned
IReadOnlyList<SkyEventInstance> active = director.Active;
SkyEventInstance? primary = director.Primary;
SkyEventInstance? next = director.Next;
SkyEventSnapshot? hud = director.PrimarySnapshot(present.SimTime)
    ?? director.UpcomingSnapshot(present.SimTime);

// План: выборки без изменения состояния.
IReadOnlyList<SkyEventInstance> now = plan.ActiveAt(t);
SkyEventInstance? top = plan.PrimaryAt(t);
SkyEventInstance? future = plan.NextAfter(t);
bool covered = plan.Covers(t);
```

`SkyEventPlan.PrimaryAt` выбирает самое заметное: сначала `DangerLevel`, затем редкость,
затем интенсивность и яркость. `SkyEventStepResult` сообщает ровно один раз о начале и конце
каждого события, даже при пересборке окна.

### Тексты

- `SkyEventText.Line(snapshot, now)` — `НЕБО · <НАЗВАНИЕ> · <НАПРАВЛЕНИЕ> <ВЫСОТА> · <время>`;
- `ScannerLine(snapshot)` — `[КОД] Название · последствия`;
- `ToastText(snapshot)` — «В НЕБЕ: …» или «ОПАСНОСТЬ: …» + подсказка;
- `JournalLine(snapshot)` / `JournalLine(title, text, azimuth, altitude, start, danger)`.

Все строки — `InvariantCulture`, направление по 8 секторам, высота — «У ГОРИЗОНТА / НИЗКО /
ВЫСОКО / В ЗЕНИТЕ», время — «12 с» или «2:05».

---

## 6. Интеграция

### 6.1. Где вызывается

`SystemFlightView.HandleLandingPhaseTransitions(present)` вызывает `UpdateSkyEvents(present)`
**каждый кадр** (не только на переходах фаз). Контекст:

- поверхность: `_surfaceWalking` или фазы `Landed`/`Descent`/`Takeoff`, тело — `Landing.BodyIndex`,
  сторона дня — `_surfaceVisual.Sun.Daylight01`, жидкость — `_surfaceLayout.Liquid`,
  гравитация — `_surfaceLayout.GravityG`;
- полёт: ближайшее тело `_model.NearestBody(...)`, место `Orbit`, нейтральные сумерки.

Смена подписи контекста (`Signature`) или площадки пересоздаёт директор; журнал наблюдений
хранится отдельно по ключу «система + планета + тело» в `_skyStates`.

### 6.2. HUD

- **Полёт:** `ShipHud.SkyEventLine` + `SkyEventDanger` — строка над приборной панелью
  (циан для спокойных, золото/амбра для опасных), не перекрывает прицел и маркеры.
- **Поверхность:** `SurfaceHudOverlay.SkyLine` + `SkyDanger` — строка в правом верхнем углу
  под сменой/находками.
- **Тосты:** на поверхности — `_surfaceToast`; в полёте — только события с опасностью ≥ 1,
  помощью или радиацией (чтобы не спамить визуальными явлениями).
- Строка показывает активное событие, а если его нет — ближайшее в пределах 150 с.

### 6.3. 3D-сцена неба (только поверхность)

Узел `SkyEvents` добавляется в `SurfaceWorldView`; всё — несколько мешей без частиц:

| Группа | Что рисуется | LowSpec / полный |
|---|---|---|
| `Meteors` | вытянутые боксы-штрихи, аддитивные, с затуханием по циклу | 4 / 8 |
| `Aurora` | вертикальные билборд-полосы с пульсацией и сдвигом | 4 / 7 |
| `Storms` | билборд-листы вокруг игрока, цвет пыли/кислоты | 5 / 9 |
| `Tide` | горизонтальные листы пены у уровня жидкости | 3 / 6 |
| `PassingShip` | корпус + крылья + хвост одним `ArrayMesh` | 1 |
| `PassingRock` | низкополигональная сфера-астероид | 1 |
| `PassingPoint` | спутник/станция точкой разного масштаба | 1 |
| `DescentCapsule` | капсула с торможением | 1 |
| `EclipseDisc` | тёмный диск затмения | 1 |
| `SolarFlash` | аддитивная сфера вспышки | 1 |

Радиусы: метеоры 900 м, корабли/астероиды/капсулы/диск/вспышка 1150 м, сияние 1600 м,
буря 26 м вокруг игрока. Направление — тот же локальный кадр, что у камеры прогулки:
0° по носу (−Z), 90° справа (+X).

### 6.4. Сброс

`ResetSkyEvents()` вызывается из `ResetSurfaceForEnding()`: очищает директор, журналы,
строки HUD и прячет сцену неба (выход в меню, конец смены, отключение).

---

## 7. Состояние и JSON

`SkyEventState` — **отдельный** презентационный JSON, не часть снимка мира и не часть
`SaveGame`:

```json
{
  "SchemaVersion": 1,
  "ContentVersion": 1,
  "RulesetVersion": 1,
  "WorldSeed": 5716768055481234514,
  "GalaxyIndex": 0,
  "SystemIndex": 3,
  "BodyIndex": 1,
  "PlanetSeed": 2654435769,
  "ObservedCount": 12,
  "LastObservedSecond": 2710.5,
  "LastObservedTypeId": "aurora",
  "Journal": [
    {
      "EventId": 123456789,
      "TypeId": "aurora",
      "Title": "Северное сияние",
      "Second": 2600.0,
      "AzimuthDeg": 340.0,
      "AltitudeDeg": 54.0,
      "DangerLevel": 0
    }
  ]
}
```

- `ToJson`/`FromJson` — Newtonsoft, `InvariantCulture`, без `TypeNameHandling`;
- `TryLoad` возвращает `Ok` / `Repaired` / `Empty` / `Corrupt` и **никогда** не бросает
  наружу на пустых/битых данных;
- `Record(instance)` идемпотентен по `EventId`, журнал ограничен 64 записями (старые
  вытесняются), тексты обрезаются до 160 символов;
- `Clamped()` чинит индексы, NaN/∞, азимут (0..360), высоту (0..90), опасность (0..3),
  выбрасывает пустые/дублирующиеся записи.

Сейчас состояние живёт в памяти сессии (`_skyStates`) и не пишется на диск: это осознанно
для Phase 0, чтобы не трогать формат `SaveGame`.

---

## 8. Что НЕ входит в Phase 0

- **A-Life, экономика, сеть, реплеи.** Нет реальных последствий: урон от болида/бури,
  доза радиации, лут обломков и капсул, реакция пиратов/патруля — только тексты и визуал.
- **`SimulationSnapshot`, `SnapshotDigest`, golden v9.** События не добавляют полей в снимок
  и не меняются от тика к тику симуляции.
- **Смена суток и вращение планеты.** `Daylight01` фиксируется на высадку; сияние зависит от
  статической стороны дня площадки.
- **Сохранение журнала на диск и общий журнал корабля.** JSON-формат готов, но запись/чтение
  в `SaveGame` — Phase 1 (нужно согласовать миграцию).
- **Визуал в орбитальном полёте.** В полёте работают только HUD-строка и тосты; 3D-сцена
  неба — только поверхность.
- **Звук, локализация, погодные эффекты на скафандр/видимость.**
- **Ночные наземные явления в орбите** намеренно исключены (нейтральные сумерки контекста).

---

## 9. План развития

**Phase 1 — последствия и цикл суток**

1. Привязать `Daylight01` к реальному времени системы (терминатор, вращение) и пересобирать
   контекст на границе суток, а не каждый кадр.
2. Хуки последствий: `SkyConsequenceKind` → события поверхности (урон, доза, лут, шум),
   но только через явные команды симуляции, а не из представления.
3. Журнал неба в `SaveGame` (миграция схемы, `skyJournal` рядом с экспедицией).
4. UI-панель журнала/сканера: список наблюдений, фильтр по редкости, отметка на карте неба.

**Phase 2 — насыщение**

5. Больше типов и вариантов внутри типа (метеорные рои, караваны, аварийные маяки).
6. Связь с A-Life: распознавание кораблей, ответные действия фракций, контракты.
7. Звук (атмосферные слои, радиопереговоры) и погодные эффекты на видимость/скафандр.
8. Сетевой стриминг: расписание выводится из общего сида и времени, поэтому достаточно
   передавать только контекст наблюдения.

---

## 10. Файлы

**Ядро:** `src/Core/SkyEvents/SkyEventEnums.cs`, `SkyEventDefinition.cs`, `SkyEventCatalog.cs`,
`SkyEventSeeds.cs`, `SkyEventPlanetContext.cs`, `SkyEventPlanConfig.cs`, `SkyEventWindow.cs`,
`SkyEventPlanner.cs`, `SkyEventInstance.cs`, `SkyEventPlan.cs`, `SkyEventDirector.cs`,
`SkyEventStepResult.cs`, `SkyEventState.cs`, `SkyEventText.cs`.

**Интеграция:** `src/Gameplay/Ship/SystemFlightView.SkyEvents.cs`,
`src/Gameplay/Ship/SystemFlightView.Surface.cs` (вызов и сброс),
`src/Gameplay/Ship/ShipHud.cs` (строка в полёте),
`src/UI/Gameplay/Landing/SurfaceHudOverlay.cs` (строка на поверхности).

**Тесты:** `tests/UnitTests/SkyEventsCatalogTests.cs`, `SkyEventsPlannerTests.cs`,
`SkyEventsDirectorTests.cs`, `SkyEventsStateTests.cs`,
`tests/IntegrationTests/SkyEventsSystemIntegrationTests.cs`.

**Документация:** этот файл.

---

## 11. Проверки

| Проверка | Результат |
|---|---|
| `dotnet build DarkSpace.sln -v q` | 0 ошибок / 0 предупреждений |
| `dotnet test tests/UnitTests/UnitTests.csproj` | 2863 пройдено, 0 не пройдено |
| `dotnet test tests/IntegrationTests/IntegrationTests.csproj` | 42 пройдено, 0 не пройдено |
| Headless smoke главного меню (`--headless --quit-after 120`) | exit 0, меню загружено |
| Headless smoke `SystemFlightView.tscn` (`--headless --quit-after 120`) | exit 0, полёт запущен, «Небо: планета 0 (Ice), место Orbit, событий в окне 1» |
| Визуальные кадры Godot 4.7.1 console (Compatibility/ANGLE, 640×480) | exit 0; звездопад, пролёт корабля, сияние, пылевая буря и обломки отрисованы на поверхности; временные `zz_*` удалены |

Визуальная проверка выполнялась временным пробником (partial-класс `SystemFlightView` +
GDScript-сцена), который принудительно строил площадку, включал сцену поверхности и вызывал
штатные методы рисования неба. Пробник и кадры `zz_*` удалены; в коммит не входят.

---

## 12. Риски и ограничения

- **Детерминизм завязан на каталог.** Порядок и веса типов входят в выбор: вставка нового
  типа в середину или изменение веса без `ContentVersion++` сломает прежние расписания.
- **Смена ближайшего тела в полёте** пересоздаёт директор: это ожидаемо, но при быстром
  пролёте мимо планет HUD-строка может «переключаться».
- **HUD-приоритет:** при одновременно активных событиях показывается самое опасное; спокойное
  событие может быть скрыто строкой опасного.
- **Визуал метеоров на 640×480** тонкий (штрихи 46 м на 900 м), это осознанный PS1-стиль;
  на больших разрешениях читается лучше.
- **Нет вращения суток:** сияние не появится/не исчезнет само в рамках одной высадки.
- **Журнал только в памяти:** потеря сессии теряет наблюдения (мир от этого не страдает).
- **Нет реальных последствий:** тексты обещают опасность/находку, но механики урона/лута —
  Phase 1; это явно зафиксировано, чтобы не путать с A-Life.