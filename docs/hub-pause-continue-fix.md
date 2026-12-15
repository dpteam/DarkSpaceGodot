# Фикс одиночного старта: «Продолжить» через 3D-хаб и пауза в хабе станции

**Дата:** 2026-12-15
**Статус:** реализовано и проверено (слой представления; `src/Core` — только текст статьи путеводителя).
**Причина (баг-репорт владельца):** в одиночной игре не было меню паузы в хабе станции, а «Продолжить» стартовало сразу в космосе с корабля, минуя станцию.

---

## 1. Корневые причины

1. **«Продолжить» шло мимо хаба.** `MainMenu.ContinueAsync()` после загрузки сохранения вызывал `GameContext.StartNew(save.World.WorldSeed)` и сразу `WarpOverlay.SwapSceneAndRelease(GameScene)` → `SystemFlightView`. «Новая игра» уже использовала `ResolveHubPlace` + `StartHub`, поэтому стартовала со станции.
2. **У хаба из главного меню не было паузы.** `StationHubView.HandleRoamActions()` на `Esc`/`B`/`Start` (`UiPause`) вызывал `TriggerHubExit()`, а поскольку `MainMenu` передавал `onCancel: OnHubCancelled`, это сразу делало `Cancel()` и возвращало в главное меню. `PauseMenuPanel` жил только внутри `SystemFlightView`.

---

## 2. Что изменено

| Файл | Назначение |
|---|---|
| `src/UI/Menus/MainMenu.cs` | Одиночное «Продолжить» после загрузки сохранения запускает 3D-хаб (`GameContext.StartNew(save.World.WorldSeed)` → `ResolveHubPlace` → `StartHub(..., fromContinue: true)` → `_warp.Release`), без `PendingMissionOffer`; при активной `NetSession` — прежний путь в `SystemFlightView`. Добавлены `CanvasLayer` 30 с `PauseMenuPanel`, обработчики `PauseRequested`/`ResumeRequested`/`LeaveRequested`, подтверждённый выход в меню через `Cancel()`→`OnHubCancelled()`, выход из игры, закрытие паузы при `FreeHub()`/`_ExitTree()`. Фокус после выхода — «Новая игра» или «Продолжить» (если хаб открыт оттуда). |
| `src/UI/Gameplay/PauseMenuPanel.cs` | Новый `PauseMenuContext` (`Flight`/`StationHub`) и `OpenForStation(stationName, fromContinue)`; тексты паузы хаба: заголовок «ПАУЗА», подзаголовок «СТАНЦИЯ НА ПАУЗЕ · ИГРОК ЗАМЕР», строка станции, «Продолжить» → возврат на станцию, «В меню (отменить новую игру)» / «В меню (выйти в меню)», подтверждения «ВЫЙТИ В МЕНЮ?» и «ВЫЙТИ ИЗ ИГРЫ?». Сетевые режимы и полётный контекст не изменены. |
| `src/Gameplay/Station/StationHubView.cs` | Новое событие `PauseRequested`. Если на него есть подписчик, `Esc`/`B`/`Start` в прогулке поднимает событие (интегратор открывает паузу), а не вызывает `Cancel()`/`Skip()`. Без подписчика (доковый хаб поверх полёта, автономный запуск) поведение прежнее. |
| `src/Core/Guide/GuideContent.cs` | Тексты статей «Esc — пауза, а не выход из игры» и «Станция изнутри: ходьба, NPC, терминалы»: пауза в хабе, «Продолжить» тоже начинается со станции. Количество статей/разделов не менялось. |
| `docs/pause-menu.md`, `docs/station-hub-world.md` | Разделы про `Esc` в хабе, `PauseMenuContext.StationHub`, `ContinueAsync` и `PauseRequested`; ссылка на этот документ. |

`StationHubView.Player.cs`, `StationHubController.cs`, `SystemFlightView.cs`, `Controls.cs`, `NetSession.cs`, сцены, `project.godot`, `servers/**`, README/MEMORY не менялись. `export_presets.cfg` (`export_filter="all_resources"`) включает `StationHubView.tscn`/скрипты, debug-only кода в пути нет.

---

## 3. Потоки

### «Новая игра»
`MainMenu` → `GameContext.StartNew(seed)` → `ResolveHubPlace(seed)` → `StartHub(..., fromContinue: false)` → 3D-хаб станции (`Controls` = `StationRoam`, мышь захвачена).

### «Продолжить» (одиночная игра, `NetSession.Off`)
`MainMenu` → портал `BeginAbsorb` → `SaveManager.LoadAsync()` → `GameContext.StartNew(save.World.WorldSeed)` → `ResolveHubPlace(seed)` → `StartHub(..., fromContinue: true)` → `_warp.Release` → 3D-хаб станции. После посадки в шлюзе «ШЛЮЗ 3» — сцена старта → портал → `SystemFlightView`.

### Пауза станции (`Esc`/`B`/`Start` в хабе из главного меню)
```
хаб (StationRoam, мышь захвачена)
   │ Esc/B/Start
   ▼
StationHubView.PauseRequested → MainMenu.OnHubPauseRequested()
   SetInputBlocked(true) + PauseMenuPanel.OpenForStation(...) + Controls.Push(Pause) (мышь видна)
   ├─ «Продолжить» / Esc / B / Start → CloseHubPause(): Pop(Pause) → мышь захвачена + SetInputBlocked(false)
   ├─ «Настройки»    → SettingsPanel поверх паузы (MenuModal), закрытие → назад в паузу
   ├─ «Путеводитель» → GuidePanel поверх паузы (GuideModal), закрытие → назад в паузу
   ├─ «В меню» → подтверждение (Enter/A — да, Esc/B — нет) → CloseHubPause + hub.Cancel()
   │                                         → OnHubCancelled(): FreeHub, Reset(Menu), меню, фокус NewGame/Continue
   └─ «Выход из игры» → подтверждение → StopAll + SaveNowIfDirty + Quit через 0.16 с
```

### Доковый хаб (`SystemFlightView._dockedHub`)
Обновлено в [`docs/station-hub-fixes.md`](station-hub-fixes.md): `SystemFlightView` подписан на `PauseRequested` и открывает `PauseMenuPanel` на `CanvasLayer` 30 поверх хаба. `Esc`/`B`/`Start` в доковом хабе теперь открывает паузу (хаб блокируется; в соло смена замирает, в сети продолжается), «Продолжить» возвращает в хаб, а не в полёт; выход в меню/комнату работает по текущему сетевому режиму.

### Сеть
`OnNetGameStarted` и сетевое лобби не менялись; `ContinueAsync` при `NetSession.IsActive` идёт прежним путём `SwapSceneAndRelease(GameScene)`. `PauseMenuPanel` в режимах `Host`/`Client` использует контекст `Flight`.

---

## 4. Проверка

| Проверка | Результат |
|---|---|
| `dotnet build DarkSpace.sln -v q` | 0 предупреждений / 0 ошибок |
| `dotnet test DarkSpace.sln --no-build -v q` | 829 unit + 22 integration, все зелёные |
| Headless-стенд `zz_spfix_harness.gd` (удалён), `--mode=newgame` | Меню → хаб (мышь/ввод), `Esc` → пауза (`blocked=true`, игрок не двигается), `Esc` → возврат (игрок снова ходит), «Настройки»/«Путеводитель» поверх паузы открываются и закрываются в паузу, «В меню» → подтверждение → отмена по `Esc` (пауза жива) → подтверждение → меню (хаб освобождён), повторная «Новая игра» → `E` у шлюза (`Teleport("airlock")`) → сцена старта → `SystemFlightView` → `Esc` пауза полёта → `Esc` возврат → «В меню» с подтверждением → `MainMenu` |
| Headless `--mode=continue` | Существующий `savegame.json` загружается, «Продолжить» (клавиатурный `Enter` на кнопке) открывает 3D-хаб, «Выход из игры» показывает подтверждение и отменяется по `Esc`, «В меню» → подтверждение → `MainMenu`, фокус на «Продолжить» |
| Headless `--mode=quitconfirm` / `--mode=quityes` | Подтверждение выхода из игры показывается/отменяется; подтверждение «да» завершает процесс через таймер без ошибок |
| Оконный Movie Maker (ANGLE, `gl_compatibility`, 1280×960, 30 fps) `--mode=newgame` | 707 кадров (23.57 с), 0 `SHADER/SCRIPT/ERROR`; в логе `mouse=2` в хабе, `mouse=0` в паузе, `mouse=2` после «Продолжить»; кадры: меню, 3D-зал станции, «ПАУЗА / СТАНЦИЯ НА ПАУЗЕ · ИГРОК ЗАМЕР», выбор «В меню (отменить новую игру)», «ВЫЙТИ В МЕНЮ?» с `Enter — да` / `Esc — нет`, «Настройки» и «Путеводитель» из паузы, возврат в меню, сцена старта «Утренняя Звезда», полёт, полётная «ПАУЗА / СИМУЛЯЦИЯ НА ПАУЗЕ · СМЕНА ОСТАНОВЛЕНА» с подтверждением «ВЫЙТИ В МЕНЮ?», возврат в `MainMenu` |
| Оконный Movie Maker `--mode=continue` | 265 кадров (8.83 с), 0 `SHADER/SCRIPT/ERROR`; кадры: меню, портал, 3D-хаб (тот же сид сохранения), пауза «В меню (выйти в меню)», подтверждение «ВЫЙТИ ИЗ ИГРЫ?», подтверждение «ВЫЙТИ В МЕНЮ? / Текущая смена не сохраняется.», `MainMenu` с фокусом на «Продолжить» |

Медиа-артефакты и временные файлы `zz_spfix_*` удалены после проверки. Рабочий мастер-сервер на 27500/27501 не трогался.

---

## 5. Оговорки

1. Подсказка HUD хаба (`PromptFormatter.StationHint` в `src/Core/Input`) по-прежнему содержит «Esc — меню»; на время задачи `src/Core/Input` не менялся (менять на «Esc — пауза» — отдельная мелкая правка ядра/подсказок).
2. Доковый хаб (`E` в полёте) осознанно сохраняет `Esc` = «закрыть станцию в полёт»; пауза полёта открывается следующим `Esc`. Если понадобится пауза и в доковом хабе, достаточно подписать `SystemFlightView` на `PauseRequested` (сейчас не подписан).
3. Сетевой оконный регресс не перезапускался: `SystemFlightView`/`NetSession`/сетевые ветки `PauseMenuPanel` не менялись, интеграционные тесты сети зелёные.
4. В оконных прогонах Movie Maker при выходе стенда через `SceneTree.quit()` Godot пишет предупреждение `ObjectDB instances were leaked at exit`; в headless-прогонах и штатном выходе из игры (`quityes`) его нет — это артефакт аварийного завершения стенда, не ошибка сцены.
