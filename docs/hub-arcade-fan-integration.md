# Интеграция аркады и Фаната Архитектора в хаб (2026-12-16)

Связывает готовые модули (`ArcadePanel`, `FanCompanionEncounter/View/Overlay`) с 3D-хабом станции
в обоих сценариях: предрейсовый хаб из главного меню («Новая игра»/«Продолжить») и доковый хаб
поверх полёта (`SystemFlightView`).

## Аркада «Archi-16»

- В буфете «Усталый штурман» рядом с музыкальным автоматом появился процедурный автомат
  `Archi16Cabinet` (корпус, экран, маркиза `ARCHI-16`, джойстик и кнопки; без внешних ассетов)
  и точка взаимодействия `arcade_terminal` («Аркадный автомат «Archi-16»»).
- `HubInteractableKind.ArcadeTerminal`; `StationHubView` поднимает `InteractableActivated`.
- `StationHubController` держит `_arcade` (`ArcadePanel`) на своём `CanvasLayer` 20:
  - `OpenArcade()`: `_hub.SetInputBlocked(true)`, `Controls.Push(InputContext.StationModal)`,
    скрытие плашки, `ArcadePanel.Open(initialGame: 0, seed: SeedHelper.Combine(worldSeed, "arcade", runIndex))`.
  - `OnArcadeClosed()`: `Controls.Pop(StationModal)`, снятие блокировки, возврат плашки, `PanelClose`.
  - Прочие интерактивные точки (NPC/доска/заправка) не открываются, пока аркада активна.
- Внутри `ArcadePanel`: `Tab/E`/`Shift+Tab/Q`/`1–3`/клик — выбор игры («Змейка на Archi-16»,
  «Дартс колобка», «Очко 21»), `Esc` — меню паузы (повторный `Esc` в меню — закрыть панель),
  управление клавиатурой/мышью/геймпадом; рекорды и «фишки Аркады» — только в памяти сессии панели.

## Фанат Архитектора

- `StationHubView.Begin(..., int systemIndex = 0)` — новый необязательный параметр; `MainMenu`
  передаёт `systemIndex` станции из `ResolveHubPlace`, `SystemFlightView` (доковый хаб) — `_systemIndex`.
- `StationHubView.Fan.cs`:
  - `SetupFanCompanion(worldSeed, systemIndex)` создаёт `FanCompanionEncounter` под `_actors`,
    передаёт общее состояние `GameContext.FanCompanion` (сбрасывается в `GameContext.StartNew`/`Reset`,
    переживает переход «хаб → полёт → доковый хаб»), подписывается на `Spoke`/`Recruited`/`Discovered`;
    `FanCompanionOverlay` живёт в `HubHudLayer` (панель `x=326, y=344`, выше HUD, ниже эмодзи-колеса/гида).
  - Каждый кадр прогулки `UpdateFanCompanion(dt)` двигает фаната за игроком (1.5 м, телепорт при
    отрыве), обновляет близость/подпись и включает чат-оверлей (`Active`) только когда фанат завербован
    и нет модалок/паузы/колеса эмоций.
  - `TryGetFanInteractable` добавляет динамическую точку `npc:fan` (`HubInteractableKind.FanCompanion`)
    в выбор `UpdateInteraction`: до вербовки — «Познакомиться: фанат Архитектора» в тайнике, после —
    «Поговорить с фанатом» рядом с идущим следом фанатом. `InteractWithFan` вызывает
    `FanCompanionEncounter.Interact()`; первая реплика (`found`) и последующие (`quiz`) показываются
    в оверлее «Фанат».
  - `Cancel`/`Launch`/`Teardown` отписывают encounter и выключают оверлей; при смене станции
    `Begin` пересоздаёт encounter.
- Редкость `1/19` от `(worldSeed, systemIndex)`, 12 детерминированных тайников в комнатах станции;
  для теста используется `FanCompanionState.FindSpawnSystemIndex(seed)`.
- В `GameContext` добавлено статическое `FanCompanion`; сохранение в `SaveGame` пока не подключено
  (сессионное состояние).

## Проверка

- `dotnet build DarkSpace.sln -v q` — 0 предупреждений / 0 ошибок.
- Unit **1122** + integration **22** — все зелёные (новые тесты ядра аркады/фаната уже в репозитории).
- Headless-прогон интеграционного стенда (`zz_integ_*`, удалён):
  - `spawnSystem=1`, `fanPresent=True`, тайник `bar_barrels` в буфете;
  - телепорт к автомату → подсказка `arcade_terminal «Аркадный автомат «Archi-16»»` → `E` →
    `ArcadePanel.IsOpen=True` (игра 0), `Esc` → меню паузы, `Esc` → панель закрыта,
    `IsInputBlocked=False`, контекст вернулся в `StationRoam`;
  - телепорт в тайник → подсказка `npc:fan «Познакомиться: фанат Архитектора»` → `E` →
    `Recruited=True`, реплика видна в оверлее, фанат идёт следом (дистанция 1.49 м до и после
    перемещения игрока).
- Оконный ANGLE Movie Maker (30 fps, временный `zz_integ.avi`, удалён): кадры `ArcadePanel`
  («Аркада «Архимандрит-16»», змейка 24×16, подсказки), 3D-хаба с завербованным фанатом, его
  PS1-оверлея «Фанат: Капитан а где у корабля педаль газа.» и подсказки — читаемы; 0 `SHADER/SCRIPT/ERROR`.
- Headless smoke `StationHubView`/`SystemFlightView`/`MainMenu` — exit 0, 0 ошибок.

## Ограничения

- Фанат локальный (без сетевой синхронизации), состояние не сохраняется в файл; спавн 1/19 станций
  означает, что в большинстве новых игр его на первой станции не будет — ищите в других системах.
- Аркада — локальная соло-активность, фишки и рекорды не влияют на кредиты/снимок/сейв.
- В `GuideContent` статья/слух про фаната и автомат пока не добавлялись (текст-заготовка есть в
  `docs/fan-companion.md` §5.5).
