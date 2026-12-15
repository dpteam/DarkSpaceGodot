# Dark Space — «Диковинки космоса»: Phase 0 (детерминированное ядро)

**Дата:** 2026-12-15
**Статус:** Phase 0 реализована изолированно в `src/Core/Curiosities/**` (namespace `DarkSpace.Core.Curiosities`).
В `SimulationSnapshot`, `SnapshotDigest`, golden, сеть, UI, сейв `SaveGame` v1 и генерацию существующих миров
**не интегрирована**; существующие файлы проекта не изменялись.
**Основание:** `ROADMAP.md` (волна 2, «Диковинки космоса»; «Процедурная жизнь и воксели»; «Космические
исследования»), `SCENARIO.md`, `AGENT.md`, `docs/alife-phase0-implementation.md` (образец автономного
детерминированного модуля Phase 0).
**Область изменений:** только новые файлы `src/Core/Curiosities/*.cs`, `tests/UnitTests/Curiosities*Tests.cs`
и этот документ.

---

## 1. Назначение

«Диковинки космоса» — редкие аномальные объекты в системах (обломки, зонды, разломы, странные сигналы,
космические «чудеса») и редкие аномальные планеты. Phase 0 даёт чистое детерминированное ядро:

- каталог **14 типов** космических аномальных объектов и **8 типов** аномальных планет-дескрипторов;
- stateless-генератор от `(worldSeed, galaxyIndex, systemIndex[, bodyIndex])` с независимыми производными
  сидами и настраиваемыми шансами/лимитами;
- неизменяемые `CuriosityInstance` и `CuriositySnapshot` с кеплеровой орбитой (позиция/скорость от времени)
  и проверкой попадания в радиус сканера;
- журнал открытий/сканирований `CuriosityDiscoveryLog` с детерминированным JSON round-trip для будущего сейва;
- 51 unit-тест (`CuriositiesCatalogTests`, `CuriositiesGeneratorTests`, `CuriositiesDiscoveryTests`).

Лор опирается на `SCENARIO.md`: Великий Архитектор и его бессрочный отпуск, Технические Мануалы,
Орден Хранителей, Синдикат Пустоты и его «заначки», Империя Зари, Тёмный Разрыв, корабль «Утренняя Звезда»,
«Приход» и «После конца света». Праздничных/пасхальных тем нет.

### Файлы

| Файл | Основные типы |
|---|---|
| `CuriosityEnums.cs` | `CuriosityKind`, `CuriosityRarity`, `CuriosityDanger`, `CuriosityRewardKind`, `CuriosityAnchor` |
| `CuriositySeeds.cs` | `CuriosityDomain`, `CuriositySeeds` (root, `For`, `PackSystem`, `BasisPoints`, `Mix`) |
| `CuriosityDefinitions.cs` | `SpaceCuriosityDefinition`, `PlanetCuriosityDefinition` |
| `CuriosityCatalog.cs` | `CuriosityCatalog` (оба каталога, индексы по id, веса редкости) |
| `CuriosityGenerationConfig.cs` | `CuriosityGenerationConfig` (шансы в базисных пунктах, лимиты) |
| `CuriosityInstance.cs` | `CuriosityInstance` (данные + `PositionAt`/`VelocityAt`/`DistanceTo`/`IsWithinScannerRadius`) |
| `CuriositySnapshot.cs` | `CuriositySnapshot` (снимок с `Discovered`, геометрия и `ToInstance`) |
| `CuriosityGenerator.cs` | `CuriosityGenerator` (`GenerateSystem`, `GenerateSpaceCuriosities`, `GeneratePlanetCuriosity`) |
| `CuriosityDiscoveryEntry.cs` | `CuriosityDiscoveryEntry` (запись журнала) |
| `CuriosityScanResult.cs` | `CuriosityScanResult` (результат сканирования) |
| `CuriosityDiscoveryLog.cs` | `CuriosityDiscoveryLog` (словарь по id, сканирование, JSON round-trip) |

---

## 2. Каталог космических объектов (14 типов)

Все объекты движутся по кеплеровой орбите вокруг звезды системы (`CuriosityAnchor.StarOrbit`),
радиус — характерный размер объекта/зоны влияния в AU.

| Id | Название (шаблон) | Редкость | Опасность | Награда | Радиус, AU | Орбита, AU |
|---|---|---|---|---|---|---|
| `quiet_buoy` | Тихий буй | Common | Harmless | NavigationHint | 4e-6…3e-5 | 0.5…36 |
| `architect_probe` | Зонд Архитектора | Rare | Caution | ScienceData | 1.5e-5…1.2e-4 | 0.5…42 |
| `space_seam` | Шов Тёмного Разрыва | Legendary | Lethal | ScienceData | 8e-4…0.02 | 3…45 |
| `singing_comet_ice` | Поющий кометный лёд | Common | Harmless | Joke | 1e-5…1.2e-4 | 1…40 |
| `crystal_garden` | Кристаллический сад | Rare | Caution | ScienceData | 5e-5…6e-4 | 1.5…40 |
| `ghost_station` | Мёртвая станция-призрак | Rare | Dangerous | LoreFragment | 8e-5…3e-4 | 1…38 |
| `morning_star_blackbox` | Чёрная коробка «Утренней Звезды» | Legendary | Caution | LoreFragment | 8e-6…4.5e-5 | 0.8…42 |
| `gravity_mirage` | Гравитационный мираж | Rare | Dangerous | NavigationHint | 8e-4…0.008 | 1.5…40 |
| `silent_capsule` | Немая капсула | Common | Caution | LoreFragment | 1e-5…6e-5 | 0.6…38 |
| `spiral_meteor_hive` | Спиральный метеорный улей | Rare | Dangerous | ScienceData | 3e-4…0.0025 | 0.8…35 |
| `spinner_weaver` | «Пряха» | Legendary | Lethal | ScienceData | 2.5e-4…0.003 | 2…42 |
| `signal_debris_field` | Поле обломков с сигналом | Common | Caution | NavigationHint | 1e-4…8e-4 | 1…40 |
| `void_cache` | Схрон Синдиката Пустоты | Common | Caution | NavigationHint | 2e-5…1.5e-4 | 0.7…39 |
| `white_dwarf_ring` | Белый карлик с кольцом | Rare | Caution | ScienceData | 4e-5…4e-4 | 1.5…41 |

У каждого типа 2–3 шаблона имени (с подстановкой обозначения вида `К-417`), 2 лорных описания и 2 текста награды.
Типы распределены по редкости: 5 обычных, 6 редких, 3 легендарных.

---

## 3. Каталог аномальных планет (8 типов-дескрипторов)

Аномальная планета — **отдельный слой-дескриптор** поверх существующего `PlanetType`; перечисление
`DarkSpace.Core.Data.PlanetType` и `PlanetData` не изменяются. У планеты остаются её тип, гравитация,
атмосфера и прочие поля ядра, а диковинка добавляет `ModifierCode`, имя-эпитет, лор и награду. Совместимость
задаётся списком `CompatiblePlanetTypes`.

| Id | Модификатор | Редкость | Опасность | Награда | Совместимые `PlanetType` |
|---|---|---|---|---|---|
| `glass_planet` | `glass-crust` | Common | Caution | ScienceData | Rocky, Desert, Ice, Volcanic, Radioactive, Exotic |
| `gear_planet` | `machine-crust` | Rare | Dangerous | ScienceData | Rocky, Desert, Radioactive, Exotic |
| `oil_ocean` | `oil-hydrosphere` | Common | Caution | NavigationHint | Oceanic, Toxic |
| `singing_planet` | `resonant-atmosphere` | Common | Harmless | Joke | GasGiant, Ice, Oceanic, Jungle, Toxic, Exotic |
| `ring_inscription` | `inscribed-rings` | Rare | Harmless | LoreFragment | GasGiant, Rocky, Ice, Exotic, Desert |
| `starless_ghost` | `starless-veil` | Legendary | Dangerous | NavigationHint | Ice, Rocky, GasGiant, Exotic, Desert |
| `living_metal` | `living-alloy` | Rare | Dangerous | ScienceData | Rocky, Volcanic, Radioactive, Exotic, Toxic |
| `storm_eye` | `eternal-eye` | Common | Caution | NavigationHint | GasGiant, Oceanic, Jungle, Toxic |

Каждый `PlanetType` покрыт хотя бы одним типом аномалии (и хотя бы одним обычным). Имя аномалии строится из
имени планеты-хозяина: например, `Аврора II «Стеклянный саркофаг»`. Радиус в `CuriosityInstance` равен
`ScaleModelV2.PlanetRadiusAu(planet.Type)` — тот же, что у планеты в `StarSystemModel`.

---

## 4. Сиды и генерация

### 4.1. Сиды

```
root = SeedHelper.Combine(worldSeed, SeedHelper.FromString("curiosities"),
                          (ulong)ContentVersion, (ulong)RulesetVersion)
key  = ((ulong)(uint)galaxyIndex << 32) | (uint)systemIndex
For(root, domain, key, purpose, index):
    h = Mix(root ^ Mix(domain + φ))
    h = Mix(h ^ Mix(key + φ))
    h = Mix(h ^ Mix(purpose + φ))
    h = Mix(h ^ Mix((uint)index + φ))
    return h
φ = 0x9E3779B97F4A7C15, Mix — финализатор SplitMix64
```

`ContentVersion = 1`, `RulesetVersion = 1`. Домены: `SpaceObject = 1`, `PlanetAnomaly = 2`.
Назначения (`Purpose*`): 1…4 для космических объектов (появление, выбор, сид экземпляра, id)
и 10…13 для аномальных планет. Все сиды — отдельные производные от `worldSeed` и не пересекаются
с тегами legacy-генераторов (`galaxy`, `system`, `planet`, `orbit`), поэтому порядок вызовов RNG
существующих генераторов не меняется. Формула закреплена тест-векторами:
`CuriositySeeds.Root(0x51A7) = 0xF86FD26DBE3E3DD6`,
`For(root, SpaceObject, PackSystem(0, 1), PurposeSpaceSpawn, 0) = 0xF2231F18B2B37569`.

### 4.2. Редкость и лимиты

Конфигурация по умолчанию (`CuriosityGenerationConfig.Default`), шансы — в базисных пунктах `0..10000`:

| Параметр | Значение | Смысл |
|---|---:|---|
| `SpaceObjectChanceBasisPoints` | 1500 (15 %) | шанс слота 0 в системе |
| слот `slot > 0` | `chance / (4·slot)` | слот 1 — 375 б.п. (3,75 %), слот 2 — 187 б.п. и т. д. |
| `PlanetAnomalyChanceBasisPoints` | 350 (3,5 %) | шанс для каждой отдельной планеты |
| `MaxSpaceObjectsPerSystem` | 2 | максимум космических объектов в системе |
| `MaxPlanetAnomaliesPerSystem` | 2 | максимум аномальных планет в системе |
| `MaxTotalPerSystem` | 4 | общий максимум диковинок в системе |

Проверка выпадения: `CuriositySeeds.BasisPoints(spawnHash) < chance` (то есть `hash % 10000 < chance`).
Слоты перебираются по порядку; при исчерпании `MaxTotalPerSystem` дальнейшие слоты и планеты
не рассматриваются. В одной системе не может быть двух диковинок одного типа (при выборе тип-дубликат
исключается из взвешенного набора). Аномальные планеты перебираются по возрастанию `bodyIndex`.

Выбор типа — взвешенный по редкости (`CuriosityCatalog.WeightOf`): обычная — 60, редкая — 25,
легендарная — 8 (из `hash % сумма_весов`). Для планет в наборе только типы, совместимые с фактическим
`PlanetType` тела. При пустом наборе диковинка не создаётся. Редкость не зависит от порядка вызовов:
каждая система/планета считается независимо от своего `(root, key, slot/bodyIndex)`.

**«Кулдаун по дистанции» между соседними системами** в Phase 0 намеренно не реализован: для него нужен
запрос соседей по галактике (или кэш), а генератор должен оставаться stateless и дешёвым. Вместо этого
работают шанс + лимиты + запрет дублей внутри системы; межсистемный кулдаун — кандидат в Phase 1.

### 4.3. Экземпляр

После выбора типа создаётся `seed` и `id` экземпляра (отдельные `Purpose*`), затем
`DeterministicRandom(seed)` детерминированно генерирует в фиксированном порядке:

1. **Космический объект:** буква designation из «АБВГДЕЖЗИКЛМНОПРСТУФХЦЧШЭЮЯ» и число 100..999;
   шаблон имени, описание, текст награды; радиус `Round(U(MinRadiusAu, MaxRadiusAu), 8)`;
   большая полуось `a = Round(U(max(MinOrbitAu, 1.05·MinOrbitAu(star)), Min(MaxOrbitAu, 48)), 6)`;
   эксцентриситет `Round(U(MinE, MaxE), 4)`; наклон `Round(U(−0.18, +0.18), 4)`;
   долгота узла, аргумент перицентра и средняя аномалия `Round(U(0, 2π), 4)`.
   Период — по третьему закону Кеплера: `T = 2π·√(a³/μ★)`, где `μ★ = ScaleModelV2.StarMu(star)`
   (спектральный класс звезды читается из `StarSystemGenerator` без изменения его состояния).
2. **Аномальная планета:** шаблон имени с именем планеты-хозяина, описание, текст награды;
   `ModifierCode` из каталога; радиус — `ScaleModelV2.PlanetRadiusAu(planet.Type)`; `Orbit = null`,
   `Anchor = PlanetBody`, `HostBodyIndex = bodyIndex`, `BasePlanetType = planet.Type`.
   Тип планеты читается из `PlanetGenerator.GeneratePlanet` (только чтение).

Все строки форматируются через `CultureInfo.InvariantCulture`, числа — детерминированно; культура
не влияет на результат.

### 4.4. Позиция и сканер

- `CuriosityInstance.PositionAt(t)` / `VelocityAt(t)` — для `StarOrbit` вызывают
  `OrbitalMechanics.PositionAt/VelocityAt(Orbit, t)` (тот же кеплеров-решатель, что у планет и станций).
  `PositionAt(t)` у планеты-аномалии бросает `InvalidOperationException`.
- `PositionAt(t, hostBodyPosition)` — для `StarOrbit` возвращает орбитальную позицию, для `PlanetBody` —
  переданную позицию тела-хозяина (например, из `StarSystemModel.BodyPosition`).
- `DistanceTo(...)`, `IsWithinScannerRadius(position, t, scannerRadiusAu[, hostBodyPosition])` — проверка
  попадания в сферу сканера; радиус должен быть положительным и конечным, иначе `ArgumentOutOfRangeException`.
- `CuriositySnapshot` содержит те же поля + `Discovered` и повторяет геометрические методы; `ToInstance()`
  восстанавливает экземпляр.

---

## 5. Публичный API (кратко)

```csharp
using DarkSpace.Core.Curiosities;
using DarkSpace.Core.Data;

// Каталоги
IReadOnlyList<SpaceCuriosityDefinition> space = CuriosityCatalog.SpaceObjects;        // 14
IReadOnlyList<PlanetCuriosityDefinition> planets = CuriosityCatalog.PlanetAnomalies; // 8
SpaceCuriosityDefinition? probe = CuriosityCatalog.FindSpace("architect_probe");
PlanetCuriosityDefinition? glass = CuriosityCatalog.FindPlanet("glass_planet");

// Генерация (worldSeed, galaxyIndex, systemIndex[, bodyIndex])
IReadOnlyList<CuriosityInstance> items =
    CuriosityGenerator.GenerateSystem(worldSeed: 0x51A7, galaxyIndex: 0, systemIndex: 12);
IReadOnlyList<CuriosityInstance> spaceOnly =
    CuriosityGenerator.GenerateSpaceCuriosities(0x51A7, 0, 12);
CuriosityInstance? planetAnomaly =
    CuriosityGenerator.GeneratePlanetCuriosity(0x51A7, 0, 12, bodyIndex: 2);

// Настройка редкости/лимитов
var rareOnly = new CuriosityGenerationConfig
{
    SpaceObjectChanceBasisPoints = 500,
    PlanetAnomalyChanceBasisPoints = 100,
    MaxTotalPerSystem = 2,
};

// Экземпляр / снимок
CuriosityInstance item = items[0];
if (item.HasStarOrbit)
{
    Vector3D p = item.PositionAt(1234.5);                  // AU
    Vector3D v = item.VelocityAt(1234.5);                  // AU/с
    bool inScanner = item.IsWithinScannerRadius(p, 1234.5, scannerRadiusAu: 0.05);
}

CuriositySnapshot snapshot = item.ToSnapshot(discovered: false);
CuriosityInstance restored = snapshot.ToInstance();

// Журнал открытий и сканирований
var log = new CuriosityDiscoveryLog();
CuriosityScanResult scan = log.RecordScan(item, gameSecond: 420);
bool first = scan.IsNewDiscovery;          // true в первый раз, false при повторе
int scans = log.GetEntry(item.Id)!.ScanCount;
string json = log.ToJson();                // инвариантная культура, записи по возрастанию Id
CuriosityDiscoveryLog loaded = CuriosityDiscoveryLog.FromJson(json);
```

Исключения: `ArgumentOutOfRangeException` — недопустимые `galaxyIndex`/`systemIndex`/`bodyIndex`,
некорректные шансы/лимиты, неотрицательная игровая секунда, некорректный радиус сканера или
неконечное время; `InvalidDataException` — повреждённый/несовместимый JSON журнала;
`ArgumentNullException` — `null`-аргументы; `InvalidOperationException` — `PositionAt(t)`/`VelocityAt(t)`
у планеты-аномалии.

---

## 6. Журнал открытий и JSON

`CuriosityDiscoveryLog` хранит записи в `SortedDictionary<ulong, CuriosityDiscoveryEntry>` по `Id`:

```
CuriosityDiscoveryEntry:
  Id, TypeId, Name, Kind, Rarity, GalaxyIndex, SystemIndex, HostBodyIndex,
  DiscoveredAtSecond, ScanCount, LastScanSecond
```

- `RecordDiscovery(instance/snapshot, second)` — создаёт запись, только если её ещё нет; повтор ничего
  не меняет и возвращает `false`.
- `RecordScan(instance/snapshot, second)` — первый вызов создаёт запись с `ScanCount = 1`
  (`IsNewDiscovery = true`), повторные увеличивают `ScanCount` и обновляют `LastScanSecond`
  (`IsNewDiscovery = false`), возвращая тот же текст награды.
- `ToJson()` / `FromJson(json)`: схема `SchemaVersion = 1`, `Formatting.None`, `CultureInfo.InvariantCulture`,
  `TypeNameHandling.None`. `FromJson` проверяет версию схемы, отсутствие `null`, непустые `TypeId`/`Name`,
  допустимость enum-полей, неотрицательные индексы/время, `ScanCount >= 1`, `LastScanSecond >= DiscoveredAtSecond`
  и отсутствие дубликатов `Id`; при нарушении бросает `InvalidDataException`. Порядок записей в JSON
  детерминирован (по `Id`), поэтому повторный round-trip даёт ту же строку.

Пример JSON (одна запись, поля перечислены в порядке сериализации):

```json
{"SchemaVersion":1,"Entries":[{"Id":17447823572301215081,"TypeId":"quiet_buoy","Name":"Тихий буй К-417","Kind":0,"Rarity":0,"GalaxyIndex":0,"SystemIndex":12,"HostBodyIndex":-1,"DiscoveredAtSecond":420,"ScanCount":2,"LastScanSecond":900}]}
```

---

## 7. Примеры вывода

Иллюстративные примеры (тексты выбираются детерминированно из каталога; конкретные имя/номер/орбита зависят
от `worldSeed`, галактики и системы):

```text
[SpaceObject, Common, Harmless] "Тихий буй К-417"
  id=… seed=… anchor=StarOrbit radius=0.000012 AU
  orbit: a=7.42 AU, e=0.11, i=-0.04 рад, T≈…
  "Старый буй Синдиката Пустоты. Он всё ещё передаёт координаты склада, которого нет на картах уже сто лет…"
  reward[NavigationHint]: "Подсказка: в сигнале буя спрятаны координаты пустого склада…"

[PlanetAnomaly, Rare, Dangerous] "Аврора II «Планета-шестерня»"
  id=… seed=… anchor=PlanetBody hostBodyIndex=1 basePlanetType=Rocky modifier=machine-crust
  radius=0.000023 AU
  "Кора планеты разбита на концентрические сегменты, вращающиеся друг относительно друга…"
  reward[ScienceData]: "Данные: сегменты соединены шестерёнчатым валом неизвестной прочности…"
```

---

## 8. Что НЕ входит в Phase 0

- Нет изменений `SimulationSnapshot`, `SnapshotDigest`, `WorldSimulation`, golden v8 и существующих тестов.
- Нет интеграции с `StarSystemView`, `SystemFlightView`, картой, HUD, сканером/командами, путеводителем
  (`GuideContent`), `SaveGame`/`SaveMigrations`/`WorldState`, сетью (`GameServer`/`RoomHost`) и `StarSystemModel`.
- Нет собственных ассетов, мешей, шейдеров, звуков и UI-маркеров: Phase 0 — только данные и математика.
- Нет динамического поведения (движение аномалий по некеплеровым траекториям, исчезновение/перемещение,
  добыча/лут, влияние на экономику, миссии, репутацию, бой, урон от опасности).
- Нет межсистемного кулдауна по расстоянию и глобальных лимитов на галактику (только локальные лимиты системы).
- Нет сериализации самих экземпляров: они полностью восстанавливаются из сида; в сейв пишется только журнал
  открытий (и, при необходимости, производные флаги UI).

---

## 9. Как встроить позже без ломания golden

1. **Сиды и генерация уже изолированы.** `CuriositySeeds.Root` использует тег `"curiosities"` и не трогает
   RNG `GalaxyGenerator`/`StarSystemGenerator`/`PlanetGenerator`/`OrbitGeneratorV2`. Пока генератор вызывается
   только из новых мест, существующие миры и `SnapshotDigest` бит-в-бит прежние.
2. **Сканер и команды.** Добавить `ScanCuriosityCommand` (или режим мультитула/сканера) в `WorldSimulation`:
   хост/мир проверяет `IsWithinScannerRadius` по `(position, SimTime, scannerRadius)` и вызывает
   `CuriosityDiscoveryLog.RecordScan`. UI получает снимки/результат через `SimulationSnapshot` последними полями
   и новую версию digest (`darkspace-snapshot-v8+`/v9) с **ручным** ревью golden.
3. **Снимок и golden.** Если диковинки необязательны (флаг конфигурации выключен), путь по умолчанию можно
   оставить прежним; при включении — добавлять в снимок только видимые в текущей системе снимки
   (`CuriositySnapshot`) и id открытых, а digest версионировать. `SnapshotDigest` и golden-константы не менять
   без отдельного коммита с обновлением констант.
4. **Сеть.** Хост — единственный владелец журнала; клиенты получают `world_curiosity_found` с id/типом/временем
   либо восстанавливают статику из `(worldSeed, galaxy, system)` и применяют только флаги `Discovered`.
5. **Сейв v2.** В `WorldState` добавить `CuriositiesJson` (или DTO) с `CuriosityDiscoveryLog.ToJson()`;
   миграция v1→v2 — пустой журнал. Валидация `FromJson` уже отсекает повреждённые данные.
6. **Визуал.** В `SystemFlightView`/`StarSystemView` отрисовывать маркеры и процедурные примитивы по
   `CuriosityInstance`/`CuriositySnapshot` (радиус, орбита, тип, `ModifierCode` для планет), без ассетов;
   `OrbitData` и `OrbitalMechanics` уже дают позицию на каждом кадре без дополнительной физики.
7. **Планетные аномалии.** В `SystemFlightView`/шейдерах планет использовать `ModifierCode` и `BasePlanetType`
   как дополнительный слой поверх существующего выбора материала по `PlanetType`; `PlanetData` и `PlanetType`
   при этом не меняются.
8. **GuideContent.** Позже добавить статьи путеводителя, перечисляющие каталог и правила редкости; тексты
   каталога уже готовы как источник лора (можно ссылаться на `CuriosityCatalog` из UI-словаря).

---

## 10. Тесты и проверка

- `tests/UnitTests/CuriositiesCatalogTests.cs` — минимальные объёмы каталогов, уникальность id и кодов
  модификаторов, ASCII-слаги, непустые/разумной длины тексты и шаблоны имён, конечные диапазоны радиуса/орбит,
  покрытие всех `PlanetType`, наличие всех редкостей, поиск по id, веса редкости.
- `tests/UnitTests/CuriositiesGeneratorTests.cs` — детерминизм (два вызова), зависимость от сида мира/системы/
  галактики, редкость по умолчанию (не каждая система/планета, но примеры есть), появление всех редкостей
  и большинства типов каталога на большом прогоне, лимиты конфигурации, совпадение `GeneratePlanetCuriosity`
  с `GenerateSystem`, совместимость планет с `PlanetData.Type`, кеплеровы инварианты орбит (период, vis-viva,
  периодичность, конечность позиций/скоростей), радиус сканера, валидация индексов/конфигурации,
  непустые и разумные лорные тексты, культура-инвариантность, неизменность legacy-генерации,
  тест-векторы сидов.
- `tests/UnitTests/CuriositiesDiscoveryTests.cs` — пустой журнал, первое/повторное сканирование,
  `RecordDiscovery`, сортировка и детерминированный JSON round-trip, проверка снимка, отказ на битый JSON
  (пустой, `null`, неверная схема, дубликаты, неверные enum/время/счётчик), запрещённые API в исходниках
  `src/Core/Curiosities` (часы, системный ГПСЧ, `Guid`, `GetHashCode`, `Godot`, `Console.WriteLine`).

Проверка на момент сдачи:

- `dotnet build DarkSpace.sln -v q` — 0 предупреждений, 0 ошибок.
- `dotnet test tests/UnitTests/UnitTests.csproj` — все unit-тесты зелёные (включая 51 новый тест Curiosities).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — все интеграционные тесты зелёные.
