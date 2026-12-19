# Плотность населения станций и поселений (200×)

**Статус:** реализовано (2026-12-19). Golden `darkspace-snapshot-v9`
(`7dcd98483024acca53c1909444a0bf5726ab80e889b3599d93ba8b4f6b66a8ee`) не менялся:
модуль `src/Core/Population/**` не входит в `WorldSimulation`/`SimulationSnapshot`.

## Зачем

Раньше место (станция/город/столица) описывалось 24/48/96 слотами: этого хватало на
список «кто стоит в хабе», но не на населённую станцию. Теперь в плане сотни и тысячи
жителей, а в сцене по-прежнему только бюджет LOD-нод — без 200× объектов.

## Плотность

`PopulationDensity` (`src/Core/Population/PopulationDensity.cs`) считает число жителей
чистой арифметикой (без сидов, часов и `System.Random`):

```
base = 24 / 48 / 96            (Small / Medium / Large — историческая шкала)
multiplier = request.ResidentMultiplier, 0 → 200 (DefaultMultiplier), 1 → legacy
tier  = clamp(700 + (wealth*3 + trade*2 + techLevel*10 + migration)/2, 700, 1750) ‰
        (закрытое место: ×0,85)
residents = base * multiplier * tier / 1000   (legacy при multiplier = 1 — ровно base)
```

Пример: станция из `HubPopulationCompanion.CreateStationRequest` (Large, wealth 55,
trade 72/55, tech 7, migration 48/35) получает ~17 500 жителей вместо 96 — ~183×.
`PopulationPlan.ResidentCount` = `SlotCount` = число адресуемых слотов, `DensityMultiplier`
и `DensityTierPermille` показывают, откуда взялось число. `PopulationDistrict.SlotCount`
— жители квартала.

Сид места (`ComputeSiteSeed`) от плотности **не** зависит: смена множителя не ломает
сохранения и golden, меняется только объём населения.

## LOD и агрегаты

- **Полный состав около игрока.** `PopulationMemberGenerator.Generate(plan, slot)`
  детерминированно собирает жителя по `(siteSeed, slot)`: раса, квартал, роль/профессия,
  внешность, язык/голос, расписание и якоря. Ничего не хранится заранее.
- **Ячейки = комнаты.** `PopulationPlanner.Cells` — квартал+этаж (ключ
  `<site>:d<id>:f<floor>`), с центром, радиусом и якорями бесшовного мира.
- **Агрегаты вдали.** `PopulationCellAggregate` (расы, архетипы, смены/отдых, слот
  представителя) считается по весам квартала без объектов NPC; сумма агрегатов равна
  числу жителей места. Доступно через `PopulationPlanner.Aggregates`,
  `BuildAggregate(cellKey)` и `PopulationRosterModel.Aggregates`.
- **Стриминг по комнатам.** `PopulationViewRequest.OnlyCellKey` материализует только
  жителей указанной комнаты; остальные ячейки попадают в `CulledSlots` и в агрегаты.

## Бюджеты (тики/память)

`PopulationLodPolicy`:

| Параметр | Default | LowSpec |
| --- | --- | --- |
| `MaxActive` / `MaxVisible` / `MaxBackground` | 8 / 20 / 40 | 4 / 10 / 18 |
| `MaxCached` | 96 | 48 |
| `MaxCandidatesPerCell` | 96 | 28 |
| `MaxGeneratedPerFrame` | 128 | 40 |
| дистанции Active/Visible/Background/Cull | 8/26/72/110 м | 5/16/44/70 м |

- Отсечённые ячейки считаются арифметически (`CulledSlots += cell.SlotCount`), без обхода
  тысяч жителей.
- Плотная ячейка просматривается с детерминированным шагом и смещением от сида
  (`PopulationSeedPurpose.LodPick`): кадр стоит `O(ячеек × MaxCandidatesPerCell)`, а не
  `O(жителей)`.
- `MaxGeneratedPerFrame` ограничивает материализации за кадр; отложенные слоты видны в
  `PopulationFrame.SkippedByBudget`, `SampledSlots` — сколько кандидатов просмотрено.
- Память кэша оценивается `PopulationPlanner.EstimatedCacheBytes` /
  `PopulationFrame.EstimatedCacheBytes` (`NpcCacheBytes` = 2048 Б на NPC).

## Сохранение

`PopulationState` (schema 1) помнит посещённые места/кварталы, встреченных NPC, анклавы,
редкие встречи и отношения. Добавлено `PopulationVisitedSiteEntry.ResidentCount`;
предел номера слота поднят до `PopulationSlotLimits.MaxSlot` (65 535), иначе жители
плотных мест не восстанавливались бы. Лимит `MaxMembers` (256) остаётся лимитом памяти
о встреченных NPC, а не населения. Старые сохранения читаются как есть: отсутствующие
поля нормализуются.

## UI

`PopulationRosterPanel` показывает «жителей N» (план), сам список по-прежнему ограничен
96 строками; `PopulationRosterModel.CoverageText` честно пишет «96 из 18 374 жителей ·
остальное — LOD-агрегаты».

## Бесшовный мир

Данные готовы к единому миру: ячейки дают `WorldAnchorId`, LOD-бюджеты и стриминг по
комнатам не требуют смены сцены/загрузок, агрегаты позволяют держать «населённость»
дальних отсеков без нод. Полная интеграция с 3D-хабом/городом остаётся задачей
представления (сейчас `HubPopulationAdapter` подключает активных/видимых NPC к
`HubPresenceRoster`).

## Толпа по всей станции (Issue #3.20)

Видимая 3D-толпа хаба больше не ограничена залом ожидания: план строится по всем зонам
`HubAsBuiltScheme` (коридоры, комнаты, отсеки, район, галереи, лифт/лестница), а мировые
бюджеты снижены до 112/50 инстансов (Normal/LowSpec) с лимитом на зону и стримингом по
комнате. Население станции в данных при этом не уменьшается. Подробности —
`docs/station-crowd-roam.md`.

## Тесты

`tests/UnitTests/PopulationDensityTests.cs`: масштаб 200× и тиры, детерминизм плана и
кадра, покрытие слотов кварталами, уникальность `MemberId` на тысячах слотов, адресация
слотов > 4095, бюджеты/`LowSpec`/тиковый лимит, стриминг по комнате, агрегаты (сумма =
население, дальний кадр без NPC), ростер (охват/агрегаты), сохранение/восстановление
высокого слота и нормализация лимитов. Legacy-шкала (24/48/96) по-прежнему проверяется
`PopulationRulesTests`/`PopulationMemberTests`/`PopulationStreamingTests`.