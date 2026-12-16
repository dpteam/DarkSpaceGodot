# Dark Space — бесшовный мир: Phase 0 ядра

**Дата:** 2026-12-16
**Статус:** Phase 0 реализована изолированно в `src/Core/Seamless/**` (namespace `DarkSpace.Core.Seamless`).
В `SimulationSnapshot`, `SnapshotDigest`, golden, сеть, UI, сейвы и существующие сцены **не интегрирована**;
существующие файлы проекта не изменялись.
**Область изменений:** только новые файлы `src/Core/Seamless/*.cs`, `tests/UnitTests/Seamless*Tests.cs`
и этот документ.
**Проверено:** `dotnet build DarkSpace.sln` — 0 предупреждений / 0 ошибок;
`dotnet test tests/UnitTests/UnitTests.csproj` — 2098 пройдено (из них 37 новых `Seamless*`);
`dotnet test tests/IntegrationTests/IntegrationTests.csproj` — 33 пройдено.

---

## 1. Назначение и границы Phase 0

Бесшовный мир — стратегическая цель: один непрерывный масштаб от интерьера корабля (метры) до орбит
планет (0.3–40+ а.е.) без «телепортов» между сценами, без дрейфа координат и без ручной расстановки
якорей в каждой сцене. Phase 0 даёт автономное детерминированное ядро из трёх подсистем:

1. **Иерархия якорей и мировые координаты** — `WorldAnchorId`, `AnchorKind`, `WorldTransform` (double,
   а.е. + кватернион), `AnchorSystemState`, `WorldAnchorGraph` (parent/child, dock/undock,
   enter/exit interior, walk on surface, кеплерово движение и внешние состояния,
   разрешение в системные координаты).
2. **Floating origin** — `SeamlessFloatingOrigin`, `OriginShift`, `RenderVector3F`: выбор ячейки/центра
   рендера, перебазирование без дрейфа и скачков, перевод system-space ↔ render-space, проверка
   точности double/float на больших расстояниях и в интерьерах.
3. **LOD, стриминг, бюджеты и генерация** — `SeamlessLodClass`, `SeamlessLodProfile`,
   `SeamlessLodPolicy`, `SeamlessTerrainLodPolicy` (Land LOD), `SeamlessStreamingBudget`,
   `SeamlessGenerationQueue`, `SeamlessStreamingPlanner.PlanFrame(cameraAnchor, time, budget)`,
   `SeamlessQualityProfile` (LowSpec/Low/Medium/High/Ultra — только числа и бюджеты, не UI-настройки).

Ограничения модуля: никаких `DateTime`, `Random`, `Guid`, `Godot`, `Console.WriteLine`, блокирующих
API и скрытых зависимостей от движка; все координаты — `double`; порядок обхода и сортировки
детерминирован; публичные члены покрыты русской XML-документацией.

### Файлы

| Файл | Основные типы |
|---|---|
| `SeamlessUnits.cs` | `SeamlessDistanceUnit`, `SeamlessUnits` (AU/км/м, IAU 2012) |
| `WorldAnchorId.cs` | `WorldAnchorId` (64-бит, `SystemRoot`, `FromStableKey`, `Parse`, `Mix`) |
| `AnchorKind.cs` | `AnchorKind` (System…Exotic) |
| `WorldTransform.cs` | `WorldTransform` (позиция в а.е. + `Quaternion`, км/м-фабрики, `Compose`, `Inverse`) |
| `AnchorSystemState.cs` | `AnchorSystemState` (позиция/скорость/ориентация в системе) |
| `WorldAnchorGraph.cs` | `AnchorKeplerMotion`, `WorldAnchorInfo`, `WorldAnchorGraph` |
| `SeamlessFloatingOrigin.cs` | `OriginShift`, `RenderVector3F`, `SeamlessFloatingOrigin` |
| `SeamlessLod.cs` | `SeamlessLodClass`, `SeamlessLodProfile`, `SeamlessLodDecision`, `SeamlessLodPolicy` |
| `SeamlessTerrainLod.cs` | `SeamlessTerrainLodBand`, `SeamlessTerrainLodSample`, `SeamlessTerrainLodPolicy` |
| `SeamlessStreamingBudget.cs` | `SeamlessStreamingBudget` |
| `SeamlessQualityProfile.cs` | `SeamlessQualityLevel`, `SeamlessQualityProfile` (клампы + JSON) |
| `SeamlessGenerationQueue.cs` | `SeamlessGenerationTask`, `SeamlessGenerationBatch`, `SeamlessGenerationQueue` |
| `SeamlessStreamingPlanner.cs` | `SeamlessStreamTarget`, `SeamlessStreamingUpdate`, `SeamlessResidentEntry`, `SeamlessFramePlan`, `SeamlessStreamingPlanner` |

---

## 2. Единицы и мировые координаты

- Каноническая единица позиций — **а.е.** (`double`). `1 а.е. = 149 597 870.7 км` (IAU 2012),
  `1 м ≈ 6.6846e-12 а.е.` — double хранит метровые и миллиметровые смещения даже на 40 а.е.
  (квант double на 40 а.е. ≈ `7.1e-15 а.е.` ≈ 1 мм).
- `WorldTransform(PositionAu, Orientation)` — позиция в а.е. и `DarkSpace.Core.Systems.Physics.Quaternion`.
  Фабрики `FromKilometers`, `FromMeters`, `FromPosition(..., unit)` и свойства `PositionKilometers`,
  `PositionMeters` дают явные км/м на границе представления.
- `Compose(parent, local)` / `operator *`: `pos = parent.TransformPoint(local.pos)`,
  `rot = normalize(parent.rot * local.rot)`. `Inverse()` переводит системный/родительский трансформ
  в локальный. `Validated()` проверяет конечность и нормализует кватернион.
- `WorldAnchorId` — 64-битное значение (`0` = `None`, `1` = `SystemRoot`), стабильные строки
  `A0000000000000001`, детерминированный `FromStableKey` (UTF-8 FNV-1a 64 + SplitMix64), без
  рантайм-хешей и `Guid`. Идентификаторы можно задавать вручную (например, из индексов
  системы/тела) или выводить из стабильных ключей.

---

## 3. Иерархия якорей (`WorldAnchorGraph`)

### 3.1. Типы якорей

`AnchorKind`: `System` (единственный корень), `Star`, `Planet`, `Moon`, `Station`, `Ship`,
`DockedShip`, `InteriorRoom`, `Player`, `Curiosity`, `Exotic`.

Типичные цепочки:

```
System
 ├─ Star
 │   └─ Planet
 │       ├─ Moon
 │       └─ Station
 │           └─ DockedShip          (DockShip / UndockShip)
 │               └─ InteriorRoom    (EnterInterior / ExitInterior)
 │                   └─ Player
 ├─ Ship                            (свободный полёт)
 │   └─ InteriorRoom
 │       └─ Player
 ├─ Curiosity / Exotic
Planet / Moon
 └─ Player                          (WalkOnSurface)
```

Допустимые родители проверяются `AddAnchor`/`Reparent`:

| Дочерний тип | Допустимые родители |
|---|---|
| `Star` | `System` |
| `Planet` | `System`, `Star` |
| `Moon` | `Planet` |
| `Station` | `System`, `Star`, `Planet`, `Moon`, `Exotic` |
| `Ship` | `System`, `Star`, `Planet`, `Moon`, `Station`, `Curiosity`, `Exotic` |
| `DockedShip` | только `Station` |
| `InteriorRoom` | `Ship`, `DockedShip`, `Station` |
| `Player` | `Ship`, `DockedShip`, `InteriorRoom`, `Station`, `Planet`, `Moon`, `Curiosity`, `Exotic` |
| `Curiosity` | `System`, `Star`, `Planet`, `Moon`, `Station`, `Curiosity`, `Exotic` |
| `Exotic` | `System`, `Star`, `Planet`, `Moon`, `Station`, `Ship`, `Curiosity`, `Exotic` |
| `System` | только корень графа |

### 3.2. Операции

- `AddAnchor(id, kind, parentId?, localTransform)` — добавление; `parentId = null` означает корень.
  Дубликат/пустой id/неконечный трансформ → `ArgumentException`; неизвестный родитель →
  `KeyNotFoundException`; недопустимый тип/попытка добавить `System` → `InvalidOperationException`.
- `RemoveAnchor(id, cascade)` — удаление листа или поддерева (возвращает число удалённых якорей);
  корень удалить нельзя.
- `Reparent(id, newParentId, newLocal)` — явная перепривязка с защитой от циклов (сам себя,
  потомок, любой предок нового родителя) и проверкой типов.
- `ReparentPreservingSystemPosition(id, newParentId, time, externalStates?)` — перепривязка с
  сохранением системного трансформа (локальный трансформ вычисляется как
  `inverse(parentSystem) * currentSystem`).
- `DockShip(ship, station, dockLocal)` и `DockShipPreservingPosition(ship, station, time, externalStates?)` —
  корабль `Ship` становится `DockedShip` под станцией; второй вариант сохраняет позицию/ориентацию.
- `UndockShip(ship, localInSystem)` и `UndockShipPreservingPosition(ship, time, externalStates?)` —
  `DockedShip` снова становится `Ship` под корнем системы.
- `EnterInterior(room, ship, roomLocal)` — создаёт/перепривязывает `InteriorRoom` под
  `Ship`/`DockedShip`/`Station`.
- `ExitInterior(room)` — удаляет пустое помещение; `ExitInterior(room, player, newParent, newLocal, removeRoomIfEmpty)` —
  выводит игрока и убирает опустевшее помещение.
- `WalkOnSurface(player, body, surfaceLocal)` — привязывает `Player` к `Planet`/`Moon`.
- `SetKeplerMotion(id, orbit, relativeToParent)` / `ClearKeplerMotion(id)` — кеплерово движение
  через `OrbitalMechanics.PositionAt/VelocityAt`.
- `SetExternalState(id, state)` / `ClearExternalState(id)` — постоянное внешнее состояние
  (позиция/скорость/ориентация).
- `ResolveSystemTransform(id, time, externalStates?)`, `ResolveSystemState(...)`,
  `ResolveLocalTransform(id, relativeToId, time, externalStates?)` — разрешение координат.
- `AnchorIds`, `ChildrenOf(id)`, `ParentOf(id)`, `IsAncestorOf(a, b)`, `TryGetAnchor/GetAnchor`
  возвращают данные в детерминированном порядке по `WorldAnchorId`.

### 3.3. Разрешение координат

Цепочка предков обходится от корня к целевому якорю. Для каждого узла действует приоритет
источников движения:

1. **Внешнее состояние из словаря `externalStates`** (передаётся на конкретный вызов) — абсолютные
   системные позиция, скорость и ориентация узла; локальный трансформ узла не применяется,
   потомки наследуют это состояние.
2. **Постоянное внешнее состояние** `SetExternalState` — то же самое, но хранится в графе.
3. **Кеплерово движение** `SetKeplerMotion`:
   - `relativeToParent = true`: `pos = parent.pos + PositionAt(orbit, t)`,
     `vel = parent.vel + VelocityAt(orbit, t)` (луна вокруг планеты, станция вокруг планеты);
   - `relativeToParent = false`: абсолютные `PositionAt/VelocityAt` в системе (планета вокруг звезды).
4. **Локальный трансформ** `node.Local`: `pos = parent.pos + parent.rot.Rotate(local.pos)`,
   `vel = parent.vel`, `rot = normalize(parent.rot * local.rot)`. Для корня `vel = 0`.

Пример (dock → interior → player + кеплерово движение станции):

```csharp
var graph = new WorldAnchorGraph();
var ship = new WorldAnchorId(40);
var station = new WorldAnchorId(30);
var planet = new WorldAnchorId(20);
var room = new WorldAnchorId(50);
var player = new WorldAnchorId(60);

graph.AddAnchor(planet, AnchorKind.Planet, null, WorldTransform.Identity);
graph.AddAnchor(station, AnchorKind.Station, planet, WorldTransform.Identity);
graph.SetKeplerMotion(station, stationOrbit, relativeToParent: true);
graph.AddAnchor(ship, AnchorKind.Ship, null, WorldTransform.FromKilometers(new Vector3D(0, 0, 20)));
graph.DockShipPreservingPosition(ship, station, timeSeconds: 0.0);
graph.EnterInterior(room, ship, WorldTransform.FromMeters(new Vector3D(0, 0, -3)));
graph.AddAnchor(player, AnchorKind.Player, room, WorldTransform.FromMeters(new Vector3D(0, 1.7, 0)));

WorldTransform playerSystem = graph.ResolveSystemTransform(player, simTime);
```

---

## 4. Floating origin

### 4.1. Математика

Пусть `S` — системная позиция (double, а.е.), `O` — текущее начало координат (`OriginAu`), `r` —
render-позиция:

```
r = S − O
S = r + O
```

Сетка ячеек имеет размер `C` (`CellSizeAu`). Ячейка точки: `c = floor(S / C)` (покомпонентно,
через `Math.Floor`, корректно для отрицательных координат). Центр ячейки:

```
O_cell = (c + 0.5) · C
```

При перебазировании (`RebaseTo`, `RebaseToCellCenter`, `TryRebaseForCamera`) новое начало `O'`
даёт сдвиг `Δ = O' − O`. Все уже отрисованные render-позиции пересчитываются без дрейфа:

```
r' = r − Δ = S − O'
```

Разности сохраняются точно: `r'_A − r'_B = (S_A − O') − (S_B − O') = S_A − S_B`.
`OriginShift.ApplyToRenderPosition(r)` выполняет `r − Δ`, `ApplyToRenderTransform` сдвигает
только позицию (ориентация не меняется), `SystemToNewRenderPosition(S)` сразу возвращает `S − O'`.

`TryRebaseForCamera(cameraSystem, out shift)`: если ячейка камеры совпадает с ячейкой текущего
начала, возвращает `false` и нулевой сдвиг; иначе переносит начало в центр ячейки камеры и
возвращает `true`. `RebaseCount` увеличивается только при фактической смене начала; повторный
`RebaseTo` в ту же точку идемпотентен.

### 4.2. Размеры ячеек и точность

| Масштаб | Константа | Размер | Зачем |
|---|---|---:|---|
| Орбита | `SeamlessFloatingOrigin.OrbitCellSizeAu` | `1e-4 а.е.` ≈ 14 960 км | радиус системы 0.3–40+ а.е., звёзды/планеты/станции |
| Планета | `PlanetCellSizeAu` | 10 км | планета-центрическая полоса, станция 2 км |
| Посадка | `LandingCellSizeAu` | 100 м | поверхность/терреин, шкала км/м |
| Интерьер | `InteriorCellSizeAu` | 2 м | отсеки корабля/станции, метры |

Проверка точности (unit-тесты):

- double на 0.3, 10 и 40.7 а.е. сохраняет метровое смещение с ошибкой ~квант double (~1 мм на 40 а.е.);
- наивный float без origin на 40 а.е. теряет сотни километров (проверяется, что ошибка > 10 км);
- после `RebaseToCellCenter` с ячейкой интерьера 2 м ошибка float < 0.1 мм;
- при перебазировании относительные расстояния и смещения от камеры сохраняются (< 5 мм на 40 а.е.),
  а render-позиция камеры остаётся внутри половины ячейки.

`RenderVector3F` — граница для GPU/движка (float X/Y/Z в а.е. относительно origin) с методом
`MaxErrorAu(exactRenderAu)` для тестов/диагностики.

---

## 5. LOD

### 5.1. Классы и профили

`SeamlessLodClass`: `Star`, `Planet`, `Moon`, `Station`, `Ship`, `Interior`, `Surface`, `Exotic`.
`SeamlessLodProfile` задаёт:

- `DistanceThresholdsAu` — строго возрастающие пороги расстояния (а.е.), `BandCount = порогов + 1`;
- `MaxDistanceAu` — максимальная дистанция видимости/стриминга;
- `MinAngularSizeRad` / `FullAngularSizeRad` — порог отсечения и угол полной угловой детализации;
- `DistanceWeight` / `AngularWeight` — веса детализации (нормируются в оценке).

Профили по умолчанию (`SeamlessLodPolicy.Default`) используют реалистичные единицы (км/м
переводятся в а.е. через `SeamlessUnits`):

| Класс | Пороги (а.е., кроме отмеченных) | Max, а.е. | Min/Ful угол, рад |
|---|---|---:|---|
| Star | 0.01, 0.1, 1, 10, 50 | 100 | 1e-12 / 0.01 |
| Planet | 0.00005, 0.0005, 0.005, 0.05, 0.5, 5 | 100 | 1e-8 / 0.05 |
| Moon | 0.00002, 0.0002, 0.002, 0.02, 0.2, 2 | 60 | 1e-8 / 0.05 |
| Station | 0.05, 0.5, 5, 50, 500, 5000 км | 0.05 | 1e-9 / 0.02 |
| Ship | 0.02, 0.1, 0.5, 2, 10, 100 км | 5000 км | 1e-8 / 0.02 |
| Interior | 0.5, 1.5, 4, 12, 40, 120 м | 220 м | 0 / 0.5 |
| Surface | 0.02, 0.1, 0.5, 2, 10, 50, 200 км | 2000 км | 0 / 0.2 |
| Exotic | 0.00008, 0.0008, 0.008, 0.08, 0.8, 8 | 100 | 1e-8 / 0.05 |

### 5.2. Непрерывность

`Evaluate(lodClass, distanceAu, radiusAu, detailScale = 1.0)` возвращает `SeamlessLodDecision`:

- `AngularSizeRad = 2·atan2(radius, distance)` (0 при нулевом радиусе, π при нулевой дистанции);
- дистанционная координата полосы непрерывна и кусочно-линейна по порогам:
  `coordinate = segment + progress ∈ [0, BandCount]`,
  `DistanceDetail = 1 − coordinate / BandCount`;
- `AngularDetail = smoothstep((angle − min) / (full − min)) ∈ [0,1]`;
- итоговая детализация — взвешенное произведение
  `Detail = DistanceDetail^(wD/(wD+wA)) · AngularDetail^(wA/(wD+wA))` — непрерывно убывает
  с ростом дистанции, растёт с угловым размером и плавно стремится к нулю на границах
  `MaxDistanceAu` и `MinAngularSizeRad`;
- `BandIndex` — дискретная полоса `0…BandCount−1` (0 — максимальная детализация);
  `BandBlend` — прогресс внутри полосы [0,1] для кроссфейда соседних mesh/чанков;
- `Visible = distance <= MaxDistanceAu·detailScale && angle >= MinAngularSizeRad && Detail > 0`
  (при `MinAngularSizeRad = 0` требуется ненулевой угол).

`detailScale` (из `SeamlessStreamingBudget.LodDetailScale` / `SeamlessQualityProfile`) масштабирует
дистанционные пороги: меньше 1 — упрощение раньше. `SeamlessLodPolicy.WithDistanceScale(scale)`
возвращает политику с масштабированными дистанциями. Unit-тесты проверяют монотонность
`Detail`/`Visible` по выборке из 2000 точек, непрерывность на каждом пороге и на границе
максимальной дистанции, рост детализации с угловым размером, отсечение и масштабирование.

### 5.3. Land LOD (терреин)

`SeamlessTerrainLodPolicy` — отдельная политика для поверхности/посадки:

- полоса `SeamlessTerrainLodBand(MaxDistanceKm, GridQuadsPerSide, ChunkCount)`;
- `TrianglesPerChunk = 2·GridQuadsPerSide²`, `TotalTriangles = ChunkCount·TrianglesPerChunk`;
- `Evaluate(distanceKm, distanceScale = 1.0)` возвращает `Visible`, `BandIndex`, `Detail`, `BandBlend`,
  сетку, число чанков и треугольники. `Detail = clamp(1 − (band + progress)/BandCount)` непрерывен
  на границах полос и монотонно убывает; при `distanceKm >= MaxDistanceKm·distanceScale` — `Visible = false`,
  `Detail = 0`.

Профиль по умолчанию:

| Полоса | MaxDistanceKm | GridQuadsPerSide | ChunkCount | TrianglesPerChunk | TotalTriangles |
|---:|---:|---:|---:|---:|---:|
| 0 | 1 | 64 | 1 | 8 192 | 8 192 |
| 1 | 5 | 32 | 3 | 2 048 | 6 144 |
| 2 | 25 | 16 | 5 | 512 | 2 560 |
| 3 | 100 | 8 | 8 | 128 | 1 024 |
| 4 | 500 | 4 | 12 | 32 | 384 |
| 5 | 2000 | 2 | 16 | 8 | 128 |

`SeamlessQualityProfile.TerrainLodBias` передаётся в `Evaluate(distanceKm, profile.TerrainLodBias)`.

---

## 6. Бюджеты, очередь генерации и стриминг

### 6.1. `SeamlessStreamingBudget`

Поля (все клампятся в `Clamped()`):

| Поле | По умолчанию | Диапазон |
|---|---:|---|
| `MaxObjectsPerFrame` | 4 | 0…256 |
| `MaxChunksPerFrame` | 6 | 0…1024 |
| `MaxTrianglesPerFrame` | 16 000 | 0…4 000 000 |
| `MaxMemoryBytesPerFrame` | 8 МиБ | 0…512 МиБ |
| `MaxCachedObjects` | 128 | 0…4096 |
| `MaxCachedChunks` | 128 | 0…8192 |
| `MaxCachedTriangles` | 320 000 | 0…16 000 000 |
| `MaxCachedMemoryBytes` | 128 МиБ | 0…8 ГиБ |
| `GenerationSpeedMultiplier` | 1.0 | 0…4 (NaN → 1.0) |
| `LodDetailScale` | 1.0 | 0.25…4 (NaN → 1.0) |

### 6.2. `SeamlessGenerationQueue`

- Задачи `SeamlessGenerationTask`: якорь, класс LOD, полоса, `Detail`, `Priority`, чанки, треугольники,
  память, кадр постановки. На один якорь хранится одна задача; `Enqueue` заменяет существующую
  и возвращает `false`, новая — `true`.
- Детерминированный порядок: `Priority` по убыванию → `AnchorId` по возрастанию → `LodBand`
  → `LodClass`.
- `Cancel(anchorId)` убирает все задачи якоря и возвращает число отменённых; `Contains`,
  `TryGetPending`, `Pending`, `Clear`.
- `Drain(budget, frame)`:
  - эффективные лимиты: `floor(limit · GenerationSpeedMultiplier)`, минимум 1, если `limit > 0`
    и множитель > 0; при множителе 0 или лимите 0 — 0;
  - задачи просматриваются в порядке приоритета; задача, не влезающая в остаток любого из
    четырёх лимитов, пропускается и остаётся в очереди, а следующие компактные задачи могут
    стартовать в этом же кадре;
  - возвращает `SeamlessGenerationBatch` (`Started`, `UsedObjects/Chunks/Triangles/MemoryBytes`,
    `RemainingCount`).

### 6.3. `SeamlessStreamingPlanner.PlanFrame(cameraAnchor, time, budget)`

Планировщик хранит `WorldAnchorGraph`, `SeamlessLodPolicy`, зарегистрированные цели
`SeamlessStreamTarget` (`AnchorId`, `LodClass`, `RadiusAu`, `Importance`, `Visible`, `ChunkCount`,
`Triangles`, `MemoryBytes`) и внутренний кеш резидентов + очередь.

Алгоритм кадра:

1. Разрешить системный трансформ камеры и каждой цели через граф; вычислить расстояние.
2. Оценить LOD через `Evaluate(target.LodClass, distance, radius, budget.LodDetailScale)`.
3. Приоритет: `visibilityFactor · (0.65·Detail + 0.35·Importance)`, где `visibilityFactor = 1`
   для `target.Visible` и `0.25` для невидимой цели. Важность клампится в [0,1].
4. Неактивные цели (`!Visible || Detail == 0`) выгружают резидентную запись и отменяют
   ожидающую задачу (`ToUnload`, `CancelledAnchors`).
5. Для активной цели:
   - резидентная запись с той же полосой/классом → попадание кеша (`CacheHits`), обновление
     `LastUsedFrame/Detail/Priority`;
   - смена полосы/класса → старая запись выгружается (`ToUnload`), ожидающая задача отменяется,
     ставится новая (промах кеша);
   - нет резидента → обновление/постановка pending-задачи (промах только при новой задаче/смене полосы).
6. `Queue.Drain(clampedBudget, frame)` ограничивает генерацию кадра; стартовавшие задачи становятся
   резидентными записями (`ToGenerate`).
7. Кеш подрезается под суммарные лимиты (`MaxCachedObjects/Chunks/Triangles/MemoryBytes`):
   вытесняются записи с наименьшим `LastUsedFrame`, затем с наименьшим `Priority`, затем
   с меньшим `AnchorId` (детерминированно).
8. `ToUpdate` — все активные резидентные записи, совпавшие с текущей полосой, в порядке
   убывания приоритета (затем по `AnchorId`): `LodBand`, `Detail`, `BandBlend`, `Priority`,
   `Visible`, `SystemTransform`.
9. `Pending` — оставшиеся в очереди задачи в порядке приоритета; `ToUnload` и `CancelledAnchors`
   отсортированы по `AnchorId`.

`SeamlessFramePlan` возвращает `FrameIndex` (с 1), `CameraAnchor`, `TimeSeconds`, применённый
`Budget`, списки `ToGenerate/ToUpdate/ToUnload/CancelledAnchors/Pending`, расход за кадр
`UsedObjects/Chunks/Triangles/MemoryBytes` и `CacheHits/CacheMisses` за кадр. Планировщик также
хранит накопленные `CacheHits/CacheMisses/TotalEvictions/TotalCancelledTasks`, `ResidentEntries`,
`ResidentCount`, `PendingCount`, `Queue`.

Пример:

```csharp
var planner = new SeamlessStreamingPlanner(graph, SeamlessLodPolicy.Default);
planner.RegisterTarget(new SeamlessStreamTarget(
    stationAnchor,
    SeamlessLodClass.Station,
    RadiusAu: SeamlessUnits.KilometersToAu(2.0),
    Importance: 0.8,
    ChunkCount: 1,
    Triangles: 4_000,
    MemoryBytes: 128 * 1024));

SeamlessStreamingBudget budget = SeamlessQualityProfile
    .ForLevel(SeamlessQualityLevel.Medium)
    .ToBudget();

SeamlessFramePlan plan = planner.PlanFrame(cameraAnchor, simTime, budget);
foreach (SeamlessGenerationTask task in plan.ToGenerate) { /* запустить генерацию */ }
foreach (SeamlessStreamingUpdate update in plan.ToUpdate) { /* обновить ноду/меш */ }
foreach (SeamlessResidentEntry evicted in plan.ToUnload) { /* выгрузить */ }
```

Для террейна/поверхности число чанков и треугольников цели берётся из `SeamlessTerrainLodPolicy`
(например, `sample.ChunkCount`, `sample.TotalTriangles`), после чего бюджет кадра сам решает,
влезает ли чанк в текущий кадр или остаётся в `Pending` до следующего.

---

## 7. Профили качества (`SeamlessQualityProfile`)

Профиль — **набор числовых параметров и бюджетов**, а не UI-настройка; выбор/сохранение и
отображение выполняет другой слой. Уровни: `LowSpec`, `Low`, `Medium`, `High`, `Ultra`.
`ForLevel(level)` возвращает пресет; `AllPresets` — все пять; `Clamped()` нормализует значения;
`ToBudget()` возвращает `SeamlessStreamingBudget`.

| Поле | LowSpec | Low | Medium | High | Ultra | Диапазон клампа |
|---|---:|---:|---:|---:|---:|---|
| `LodDetailScale` | 0.5 | 0.7 | 1.0 | 1.25 | 1.5 | 0.25…4 |
| `DrawDistanceScale` | 0.5 | 0.7 | 1.0 | 1.25 | 1.6 | 0.25…4 |
| `GenerationSpeedMultiplier` | 0.5 | 0.75 | 1.0 | 1.5 | 2.0 | 0…4 |
| `TerrainLodBias` | 0.5 | 0.75 | 1.0 | 1.25 | 1.5 | 0.25…4 |
| `MaxObjectsPerFrame` | 2 | 3 | 4 | 6 | 8 | 0…256 |
| `MaxChunksPerFrame` | 2 | 4 | 6 | 8 | 12 | 0…1024 |
| `MaxTrianglesPerFrame` | 4 000 | 8 000 | 16 000 | 32 000 | 64 000 | 0…4 000 000 |
| `MaxMemoryBytesPerFrame` | 2 МиБ | 4 МиБ | 8 МиБ | 16 МиБ | 32 МиБ | 0…512 МиБ |
| `MaxCachedObjects` | 32 | 64 | 128 | 256 | 512 | 0…4096 |
| `MaxCachedChunks` | 32 | 64 | 128 | 256 | 512 | 0…8192 |
| `MaxCachedTriangles` | 80 000 | 160 000 | 320 000 | 640 000 | 1 280 000 | 0…16 000 000 |
| `MaxCachedMemoryBytes` | 32 МиБ | 64 МиБ | 128 МиБ | 256 МиБ | 512 МиБ | 0…8 ГиБ |
| `MaxConcurrentGenerations` | 1 | 2 | 2 | 4 | 4 | 1…8 |

JSON:

- `ToJson()` сериализует `Clamped()` без отступов, с инвариантной культурой, фиксированным порядком
  полей, `TypeNameHandling.None`; `FromJson()` возвращает равный профиль (round-trip проверяется
  тестом на всех пяти пресетах).
- `FromJson()` требует все поля (`Required.Always`), проверяет `SchemaVersion == 1`, известный
  `Level`, конечность чисел; malformed/пустой/`null`/неполный/неверный тип/неизвестная версия
  или уровень/non-finite → `InvalidDataException`. Корректные, но выходящие за диапазоны числа
  приводятся к допустимым границам (кламп). `TryFromJson(json, out profile)` не выбрасывает
  исключений и возвращает `false` для битых данных. Лишние неизвестные поля игнорируются.

---

## 8. Как позже встроить в сцены без ломки golden

**Главное правило:** симуляция (`WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden,
сеть) остаётся единственным источником игрового состояния. Якоря, floating origin, LOD и стриминг
живут в слое представления/планирования; в снимок и сетевые пакеты они не попадают, поэтому
golden hash и формат `darkspace-snapshot-v5` не меняются. Если позже понадобится сериализация
якорей/кеша в сейв — это отдельная версия схемы и отдельное ревью golden.

1. **`SystemFlightView`** (полёт, полосы O/P/L):
   - создать `WorldAnchorGraph` с корнем системы, `Star`, `Planet` (достаточно привязки через
     `SetKeplerMotion` или `SetExternalState` из `StarSystemModel.BodyState(time)`), `Station`
     (`StarSystemModel.StationPosition/StationVelocity` → `SetExternalState`), `Ship`;
   - камера/корабль: `SeamlessFloatingOrigin` с `OrbitCellSizeAu` в полосе O, `PlanetCellSizeAu`
     в полосе P, `LandingCellSizeAu` в полосе L; на каждом кадре
     `origin.TryRebaseForCamera(shipSystemPosition, out OriginShift shift)` и сдвиг корневых нод
     через `shift.ApplyToRenderTransform` / `origin.SystemToRenderTransform`;
   - мировые позиции объектов (`SystemFlightView` уже считает их в double) переводятся в
     `SystemToRenderFloat` только перед записью в `Node3D.Position`;
   - `DockShipPreservingPosition` / `UndockShipPreservingPosition` при стыковке/отстыковке;
   - существующие `FlightScaleBands`, шейдеры, HUD и golden-сценарий не меняются.
2. **`StationHubView`** (3D-хаб станции):
   - `Station` anchor — ребёнок планеты/системы (кеплерово или внешнее состояние);
   - геометрия хаба остаётся в локальных метрах/сценах (`_hubRoot`, комнаты, NPC); на границе
     добавляется `InteriorRoom`/`Station` anchor с локальным трансформом в км/м → а.е.;
   - `SeamlessFloatingOrigin` с `InteriorCellSizeAu`/`LandingCellSizeAu` вокруг игрока;
     `StationHubView` не начинает зависеть от `WorldSimulation`-снимка сверх текущих сигналов.
3. **`ShipInteriorView`** (прогулка по кораблю, `ShipInteriorCatalog` в метрах):
   - корабельный `InteriorRoom`/`Ship`/`DockedShip` anchor; координаты каталога остаются
     локальными метрами, родительский трансформ берётся из графа
     (`graph.ResolveSystemTransform(room, time)`), интерьерные позиции — через
     `SeamlessFloatingOrigin` с `InteriorCellSizeAu` (2 м);
   - вход/выход из интерьера — `EnterInterior` / `ExitInterior`; при отстыковке корабля
     помещение остаётся дочерним к `Ship` (меняется только тип/родитель корабля), никаких
     изменений в `K`-командах, снимке или golden;
   - LOD-класс `Interior` и бюджет стриминга — только для визуальных деталей, не для логики.
4. **`LandingOverlay`** (посадка/поверхность):
   - `Surface` anchor — ребёнок планеты в точке площадки (локальный трансформ в км → а.е.);
   - `SeamlessTerrainLodPolicy.Evaluate(distanceKm, profile.TerrainLodBias)` выбирает полосу,
     сетку, чанки и треугольники; `BandBlend`/`Detail` дают плавный переход между полосами
     без скачков при снижении/взлёте;
   - `SeamlessFloatingOrigin` с `LandingCellSizeAu` (100 м) вокруг камеры/площадки; `WalkOnSurface`
     привязывает игрока/ровер к планете; локальная геометрия площадки и шейдеры не меняются.
5. **`SeamlessSystemView`** (новая будущая композиционная сцена/оверлей):
   - владеет `WorldAnchorGraph`, `SeamlessFloatingOrigin`, `SeamlessStreamingPlanner`;
   - каждый кадр: синхронизировать внешние состояния/кеплеровы якоря → `TryRebaseForCamera` →
     `PlanFrame(cameraAnchor, gameTime, profile.ToBudget())` → применить
     `ToGenerate/ToUpdate/ToUnload`, пересчитать transforms через `origin`;
   - профиль качества приходит из настроек (числовой `SeamlessQualityProfile`), UI-настройки
     остаются за отдельным слоем;
   - `SeamlessLodClass`/`SeamlessStreamingUpdate` используются для выбора mesh/чанков и
     кроссфейда по `Detail`/`BandBlend`.

Тесты Phase 0: `SeamlessAnchorGraphTests` (иерархия, attach/detach/reparent, циклы, dock/undock,
enter/exit interior, walk on surface, кеплерово движение + внешние состояния, детерминизм),
`SeamlessFloatingOriginTests` (ячейки, rebase без дрейфа/скачков, точность double/float на
0.3–40.7 а.е. и метровых смещениях), `SeamlessLodTests` (профили, непрерывность/монотонность,
угловой размер, отсечение, Land LOD), `SeamlessStreamingTests` (бюджеты, приоритеты, два
прогона очереди, скорость, пропуск крупных задач, отмена/вытеснение/кеш, `PlanFrame`,
Land LOD→бюджет), `SeamlessQualityProfileTests` (пресеты, клампы, JSON round-trip, битые данные,
отсутствие запрещённых API в `src/Core/Seamless/**`).
