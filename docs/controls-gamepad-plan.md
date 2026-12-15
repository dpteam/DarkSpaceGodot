# Dark Space — план унификации управления и поддержки геймпадов

**Дата:** 2026-12-15
**Статус:** план (документ; код, тесты, конфиги и существующие документы не изменялись).
**Основание:** запрос владельца: «сделать нормальное управление + поддержку геймпадов, чтобы в целом унифицировать кнопки… а то сейчас это по сложности в Dwarf Fortress чутка превратилось».
**Область:** слой представления (`src/UI/**`, `src/Gameplay/**`), будущий чистый модуль `src/Core/Input/**`, `src/Core/Audio/GameSettings.cs`, `src/Core/Guide/GuideContent.cs`, `project.godot` (только autoload), `tests/UnitTests/**`, `README.md`, `MEMORY.md`.

---

## 0. TL;DR

1. **Сейчас:** ~30 уникальных клавиш и 11 контекстов; ввод читается четырьмя несовместимыми способами (опрос `Input.IsKeyPressed` + самодельный `PressedOnce` в `SystemFlightView`, сырой `_Input` с `HashSet<Key>` в хабе станции, `HandleKey(Key)` в панелях, `Control`-фокус только в `MainMenu`/`SettingsPanel`), а `Input.MouseMode` присваивается в 12+ местах. Геймпад поддержан только в `StationIntroView` (A/Start/B).
2. **Цель:** один словарь действий (`InputAction`), один стек контекстов (`InputModeService`), один роутер (`InputRouter`), один владелец мыши, один источник подсказок (`PromptFormatter`). Клавиатура и мышь в Phase 1 сохраняют **100% привычного поведения**; геймпад получает полный паритет в Phase 2; настройки/справка — Phase 3; переназначение — Phase 4.
3. **Ядро не трогаем:** ввод — только представление. Все команды (`MoveCommand`, `RotateCommand`, `SetSupercruiseCommand`, `SetCascadeDriveCommand`, `SetAutoNavigateCommand`, `DockCommand`, `DockStationCommand`, `TakeOffCommand`, `RefuelCommand`, `AcceptMissionCommand`, `AbandonMissionCommand` и т.д.) и golden-снимок остаются прежними.
4. **Главные решения:** `Enter/A = подтвердить`, `Esc/B = назад`, `E/A = взаимодействовать` (в полёте A — контекстное «посадка/взлёт/стыковка»); левый стик — основной орган управления (в полёте тангаж/рыскание, на станции — ходьба), правый стик — крен в полёте / обзор на станции; триггеры — аналоговая тяга; второстепенные функции полёта на геймпаде — через колесо команд (`View/Back`), на клавиатуре — прежние прямые клавиши.
5. **Обязательные побочные исправления:** привязки клавиш через `PhysicalKeycode` (иначе на русской раскладке `W/A/S/D` в полёте не срабатывают, т.к. `SystemFlightView` использует `Key.W`, а не физическую клавишу); защита от «эха» удержанной клавиши при смене контекста; запрет случайного расторжения контракта/выхода в меню по удержанию; единый владелец `Input.MouseMode`; рассинхрон документации и подсказок (см. §1.4).

---

## 1. Аудит текущего управления

### 1.1. Что и как прочитано

Аудит выполнен по рабочей копии на 2026-12-15. `src/Gameplay/Ship/SystemFlightView.cs` читался **только для чтения** (его прямо сейчас редактирует другой агент); `docs/integration-m0-final.md` в репозитории отсутствует. Важное следствие параллельной правки: в прочитанной копии `SystemFlightView` ещё **нет** обработки `N` (автонавигация) и `J` («Каскадёр»), хотя команды `SetAutoNavigateCommand`/`SetCascadeDriveCommand`, снимок v7, статьи путеводителя и `docs/flight-systems-v2.md` уже существуют. В плане эти действия включены как канонические (`flight_autonav`, `flight_cascade`), чтобы фаза 1 не пришлось переделывать.

| Файл | Как читает ввод | Мышь | Особенности / защита от эха |
|---|---|---|---|
| `src/Gameplay/Ship/SystemFlightView.cs` | Опрос в `_Process`: `PressedOnce(Key)` (свой `HashSet<Key> _pressedLastFrame`) + `Input.IsKeyPressed` для осей; `_UnhandledInput` — только `InputEventMouseMotion` при `MouseMode == Captured` | `Input.MouseMode` выставляется в `_Ready`, `LeaveToMenu`, `EnterSummary`, `CloseSummaryForActiveRun`, при открытии/закрытии каждой панели (12 мест) | `Esc` в `_Process` (не в `_HandleCommands`): при `!modalOpen` — `LeaveToMenu()`; `_ignoreEscapeUntilRelease`; `_flightInputSuppressed`; `_nextRunRequested` |
| `src/UI/Menus/MainMenu.cs` | `Control`-фокус кнопок (`PsxMenuButton`, `GrabFocus`); `_Input` — только клавиатура для открытого `GuidePanel` (`H`/`F1`/`Esc` + `HandleKey(Key)`) | Видима (меню) | Путеводитель забирает только `InputEventKey`; геймпад в меню работает лишь постольку, поскольку встроенные `ui_*` в Godot содержат `Enter/Esc`/D-pad/стик |
| `src/UI/Menus/SettingsPanel.cs` | `Control`-фокус: явные `FocusNext/FocusPrevious/FocusNeighbor*`; `_UnhandledInput` — `ui_cancel` | Видима | Единственная панель, которая уже опирается на `ui_*` (теоретически должна работать с D-pad/стиком, но не проверялась) |
| `src/UI/Guide/GuidePanel.cs` | `HandleKey(Key)` (хост передаёт нажатия): `W/S/↑↓/PageUp/PageDown/←→/Tab/Enter/Space/Backspace` | Не обрабатывает | Клавиши закрытия (`H/F1/Esc`) обрабатывает хост; мыши нет |
| `src/Gameplay/Station/StationHubView.cs` + `.Player.cs` | `_Input`: `InputEventKey` → свой `_keysDown` (`HashSet<Key>`, кладёт и `Keycode`, и `PhysicalKeycode`); `InputEventMouseMotion/Button`; `Input.IsActionPressed` не используется | Собственный флаг `_mouseCaptured` + `ApplyMouseMode`; в headless не трогает | `Esc` = `Cancel()`/`Skip()`; `E`/`Enter` = `TryInteract()`; `Space` = прыжок; сцена старта (`Enter/Space/Esc/ЛКМ` = `Skip`); `SetInputBlocked(true)` полностью отключает ввод и прячет промпт; геймпада нет |
| `src/Gameplay/Intro/StationIntroView.cs` | `_Input`: клавиши, ЛКМ, **и частично геймпад** (`JoyButton.A`/`Start` — advance, `JoyButton.B` — skip/cancel); все события помечаются `SetInputAsHandled` | ЛКМ = advance | `InputGuardSeconds` от эха; `Key.D`/`Key.Right` = к шлюзу; геймпад — единственное место в игре, где он есть |
| `src/UI/Gameplay/Hub/StationDialoguePanel.cs` | `_Input`: `HandleKey(Key)` + мышь (наведение/клик); `ResolveKey` предпочитает `PhysicalKeycode`, если он в списке обрабатываемых | Видима | `_openedFrame`; пока открыта — глотает всё и вызывает `SetInputAsHandled` |
| `src/UI/Gameplay/Hub/StationMissionBoardPanel.cs` | То же: `HandleKey(Key)` + мышь | Видима | `_openedFrame`; нет расторжения контракта (`X`) в отличие от полётной доски |
| `src/UI/Gameplay/MissionPanel.cs`, `RunSummaryPanel.cs`, `RunHudOverlay.cs`, `src/Gameplay/Ship/SystemMapOverlay.cs`, `MarketPanel.cs`, `ComputerPanel.cs` | Ввод не читают — только рисуют (ввод в `SystemFlightView`); в панелях зашиты строки подсказок | — | `MarketPanel` подсказывает `↑/↓`, хотя `SystemFlightView` принимает и `W/S`; `ComputerPanel`: `1-4 · R пуск · S стоп · C/Esc выход` |
| `src/Gameplay/Station/HubHudOverlay.cs`, `src/UI/Gameplay/Hub/StationHubHud.cs` | Только рисуют `HintText` и промпт `[E] …` (`HubInteractable.Prompt`) | — | Тексты подсказок захардкожены в `StationHubView.ControlsHint` |
| `src/Gameplay/Universe/StarSystemView.cs` | `_UnhandledInput`: сырые клавиши (`Esc`, `[`/`]`, `+`/`-`, `0`, `Space`) и мышь | Видима | Легаси-сцена (обзор вселенной), в основной поток не входит; при унификации — либо через роутер, либо пометить как архив |
| `project.godot` | Секции `[input]` **нет** — используются только встроенные `ui_*` Godot | — | Autoload-ы: `Ps1Overlay`, `WarpOverlay`, `AudioDirector` |

### 1.2. Сводная таблица текущих привязок (клавиатура + мышь)

#### Полёт (`SystemFlightView`, мышь захвачена)

| Действие | Клавиши / мышь | Конфликт / перегрузка |
|---|---|---|
| Тангаж | `W`/`S` или `↑`/`↓`; мышь (импульс с затуханием) | `W/S` — выбор в меню, доске, рынке, карте, путеводителе, диалоге; ходьба на станции |
| Крен | `A`/`D` или `←`/`→` | `A/D` — влево/вправо в меню/карте/путеводителе; стрейф на станции |
| Рыскание | `Q`/`E`; мышь (импульс) | `E` — взаимодействие в хабе и диалоге, «далее» в диалоге; `Q` больше нигде |
| Тяга вперёд | `Shift` или `Space` (плавный выход на цель ±1) | `Shift` — бег на станции; `Space` — прыжок на станции, подтверждение в панелях/диалогах, пропуск интро |
| Торможение / тяга назад | `Ctrl` | Больше нигде |
| Суперкруиз | `X` | `X` на доске контрактов — **расторгнуть активный контракт** (штраф репутации 3) |
| «Каскадёр» | `J` (в прочитанной копии `SystemFlightView` ещё не подключён; есть в Core/Guide) | Ни с чем не пересекается |
| Автонавигация | `N` (ещё не подключён в прочитанной копии `SystemFlightView`) | `N` на рынке — **продать 1 шт.** |
| Цель: следующая | `T` | `T` / `Enter` / `Space` на карте — назначить цель |
| Посадка / взлёт | `F` | Ни с чем не пересекается |
| Стыковка | `G` | Ни с чем не пересекается |
| Доска контрактов | `L` (только в доке; иначе сообщение + тост) | `L` на доске — закрыть; `L` срабатывает только при `DockedStation` |
| Заправка | `R` (всегда шлёт `RefuelCommand`, ядро отвечает уведомлением) | `R` в бортовом ПК — **пуск прошивки** |
| Рынок | `M` (только в доке; на поверхности — тоже, если состыкован) | `M` на рынке — закрыть |
| Карта системы | `Tab` (не в посадке) | `Tab` в путеводителе — переключение колонки (список) |
| Бортовой ПК | `C` | `C` в ПК — закрыть |
| Путеводитель | `H` / `F1` | `H`/`F1`/`Esc` — закрыть путеводитель |
| Выход в меню | `Esc` без открытых панелей — **мгновенно** через портал | `Esc` в любой панели — закрыть панель (в каждой панели свой код) |

#### Панели полёта (модальные, мышь видима)

| Панель | Клавиши | Мышь | Замечания |
|---|---|---|---|
| Доска контрактов (`L`) | `↑/↓` или `W/S`; `Enter`/`Space` — принять; `X` — расторгнуть; `Esc`/`L` — закрыть | Нет | Подсказка: «W/S или ↑/↓ — выбор · Enter — принять · [X — расторгнуть ·] Esc/L — закрыть» |
| Рынок (`M`) | `↑/↓` или `W/S`; `B` — купить 1; `N` — продать 1; `M`/`Esc` — закрыть | Нет | Подсказка: «↑/↓ — выбор · B — купить 1 · N — продать 1 · M/Esc — выйти» (про `W/S` забыли) |
| Карта (`Tab`) | `↑/↓/←/→` или `WASD`; `Enter`/`T`/`Space` — цель; `Tab`/`Esc` — закрыть | Нет | Цель-станция (`-2`) с карты недоступна — только перебор тел; для автонавигации/«Каскадёра» к станции это дыра |
| Путеводитель (`H`/`F1`) | `↑/↓` (`W/S`), `PageUp/PageDown`, `←/→`, `Tab`, `Enter`/`Space`, `←`/`Backspace` — назад в статье; `H`/`F1`/`Esc` — закрыть | Нет | Набор `GuideKeys` в `SystemFlightView` + `MainMenu` передаёт `Key` в `GuidePanel.HandleKey` |
| Бортовой ПК (`C`) | `1–4` — прошивка; `R` — пуск; `S` — стоп; `C`/`Esc` — выход | Нет | `S` здесь — «стоп», а не тангаж/выбор |
| «Полётный лист» | `Enter` — «Ещё рейс»; `Esc` — в меню | Нет | Ввод в `_Process`/`HandleCommands` |

#### Станция (свободная прогулка, `StationHubView`; мышь захвачена)

| Действие | Ввод | Замечания |
|---|---|---|
| Ходьба | `WASD` / стрелки | `Keycode` и `PhysicalKeycode` кладутся в `_keysDown` оба — на русской раскладке работает |
| Бег | `Shift` (удержание, 3.1 → 5.0 м/с) | |
| Прыжок | `Space` | В прыжке `E`/`Enter` — взаимодействие |
| Обзор | Мышь (yaw/pitch, ограничение pitch) | ЛКМ при потере захвата — вернуть захват |
| Взаимодействие | `E` или `Enter` (ближайшая точка в радиусе 2.2–2.4 м) | Промпт `[E] …` (текст `Label` из `HubInteractable`, префикс захардкожен) |
| Выход в меню | `Esc` → `Cancel()` (или `Skip()`, если `onCancel == null`) | При `SetInputBlocked(true)` хаб ввод не обрабатывает |
| Сцена старта корабля | `Enter`/`Space`/`Esc`/ЛКМ — пропустить | |
| Панели хаба (`StationDialoguePanel`, `StationMissionBoardPanel`) | Диалог: `W/S`/`↑↓`, `Enter`/`Space`/`E` — докрутить/далее, `1–4` — пункт, `Esc` — закрыть, мышь. Доска: `W/S`/`↑↓`, `Enter`/`Space` — принять, `Esc`/`L` — закрыть, мышь | `_openedFrame`; доска хаба **не умеет** расторгать контракт |

#### Меню, настройки, интро

| Контекст | Ввод | Замечания |
|---|---|---|
| Главное меню | `↑/↓` фокус, `Enter` — подтвердить, `H`/`F1` — путеводитель, `Esc` — закрыть путеводитель/настройки, мышь | Подсказка: «↑↓ выбор · Enter подтвердить · H — путеводитель» |
| Настройки | Фокус `↑/↓`/`Tab`, `←/→` — ползунки, `Enter`/`Space` — переключатели, `Esc` (`ui_cancel`) — закрыть, мышь | `Control`-фокус с явными соседями |
| Путеводитель (из меню) | Как в полёте; клавиатура обрабатывается в `MainMenu._Input` | Мыши нет |
| 3D-интро | `Enter`/`Space`/`D`/`→`/ЛКМ — к шлюзу/пропуск; `Esc` — пропуск или отмена в меню; геймпад: `A`/`Start` — advance, `B` — skip/cancel | Подсказки: «[Enter / D / клик] — к шлюзу · [Esc] — пропустить», «[Enter / Esc] — пропустить» — без геймпад-варианта |

### 1.3. Конфликты, перегрузки и предлагаемые исправления

| № | Конфликт / проблема | Где | Почему это больно | Решение в новом плане |
|---|---|---|---|---|
| 1 | `W/S` — тангаж, выбор в списках, ходьба | Полёт, все панели, станция, путеводитель | Одна клавиша в трёх ролях; ошибка контекста = не то движение | Стек контекстов: панель всегда перехватывает `ui_up/down`; в полёте `W/S` — только тангаж; на станции — ходьба. На геймпаде ролей меньше: LS — «основной орган» (тангаж/рыскание в полёте, ходьба на станции) |
| 2 | `A/D` — крен, влево/вправо в меню/карте, стрейф | Везде | Та же тройная роль | То же; в полёте `A/D` — крен; в панелях `ui_left/right`; на станции — стрейф |
| 3 | `E` — рыскание вправо / взаимодействие / «далее» в диалоге | Полёт, хаб, диалог | В полёте `E` не взаимодействует, в хабе не рыскает | Разделение по контексту; на геймпаде `A` = взаимодействие/подтверждение (в полёте — контекстное действие), `X`/`Y` — режимы; `E` остаётся только клавиатурной привязкой |
| 4 | `Space` — тяга, прыжок, подтверждение, пропуск интро | Везде | Четыре смысла | Оставить как легаси-клавиатуру, но в панелях подтверждение — `Enter` (и `Space` как алиас), в хабе `Space` — только прыжок; на геймпаде `Space`-роли разделены (`RT` — тяга, `A` — контекст/прыжок, `A` — подтверждение) |
| 5 | `Enter` — подтвердить / взаимодействовать в хабе / «Ещё рейс» / пропуск интро | Везде | Приемлемо, но нигде не описано как правило | Зафиксировать правило: `ui_confirm` = `Enter`/`KP Enter` (+`Space` в панелях) / геймпад `A`; в хабе `Enter` = `E` (как сейчас) |
| 6 | `X` — суперкруиз / расторжение контракта (штраф −3 репутации) | Полёт / доска | Случайное нажатие на доске стоит репутации; на геймпаде `X` — естественная кнопка и для суперкруиза, и для «особого» | Контексты разделены; для расторжения — **удержание 0.6 с** с индикатором (Phase 3; на геймпаде обязательно, на клавиатуре — настраиваемо или тоже по умолчанию); подпись «Удерживайте X — расторгнуть» |
| 7 | `R` — заправка / пуск прошивки ПК | Полёт / ПК | Контекст разделён, но подсказки противоречат друг другу | Контекст + контекстные подсказки из `PromptFormatter`; на геймпаде `R`-роли разведены (`колесо команд` / `X` в ПК) |
| 8 | `N` — автонавигация / продать на рынке | Полёт / рынок | Взаимоисключающие действия на одной клавише | Контекст; на геймпаде автонавигация — `D-pad ←` (и колесо), продажа — `X` в рынке |
| 9 | `M` — открыть рынок / закрыть рынок | Полёт / рынок | Привычный toggle, но требует помнить состояние | Оставить toggle на клавиатуре; на геймпаде — `B` (закрыть) и колесо (открыть) |
| 10 | `L` — открыть/закрыть доску; на доске `L` — только закрыть | Полёт / доска | Вне дока `L` даёт сообщение и тост; в доке — toggle | Оставить; в колесе команд пункт «Доска» неактивен вне дока с причиной; унифицировать доску хаба и полёта (общий обработчик действий) |
| 11 | `B` — купить на рынке / на геймпаде `B` — «назад» | Рынок | Прямое столкновение мнемоник | На геймпаде рынок: `A` — купить, `X` — продать, `B` — выйти. Клавиатурные `B`/`N` не меняются |
| 12 | `C` — открыть ПК / закрыть ПК | Полёт / ПК | Toggle | Оставить; на геймпаде `B` закрывает, `View`/колесо открывает |
| 13 | `H`/`F1` — путеводитель; `Tab` — карта и колонка в путеводителе | Полёт, меню, путеводитель | `F1` — «системная» клавиша, `H` — мнемоника; `Tab` в гиде значит другое | Оставить легаси; на геймпаде `Y` в меню — путеводитель, в полёте — колесо команд, `LB/RB` — вкладки/колонки |
| 14 | `Esc` — закрыть панель / выход в меню (мгновенно) / отмена в хабе / пропуск интро | Везде | Случайный `Esc` в полёте выкидывает в меню и сжигает рейс; в интро `Esc` и «пропуск», и «отмена» | Единое правило «`Esc/B` закрывает верхний слой»; на корневом уровне полёта/станции — **удержание 0.6 с** (Phase 3; на геймпаде по умолчанию, на клавиатуре — опция); показывать индикатор удержания. В интро сохранить текущую семантику, но провести через роутер |
| 15 | Мышь: `Captured` / `Visible` переключается в 12+ местах, у хаба свой флаг | Полёт, хаб, панели | Рассинхрон при открытии панели поверх панели/сводки/портала; alt-tab: в хабе ЛКМ возвращает захват, в полёте — нет | Единственный владелец — `InputModeService`: режим мыши выводится из вершины стека контекстов; сцены только `Push/Pop`; возврат захвата по ЛКМ/геймпаду — в роутере |
| 16 | Эхо удержанной клавиши при смене контекста | Панели (`_openedFrame`), полёт (`_ignoreEscapeUntilRelease`), хаб | Три разных костыля; с геймпадом (стик/удержание) проблема станет чаще | В роутере: `Consume(action)` на кадр перехода + «отпускание до срабатывания» (`RequireRelease(action)`) для `ui_confirm/ui_back/ui_interact` при push/pop контекста |
| 17 | Русская раскладка | `SystemFlightView` использует `Key.W/S/A/D/Q/E/...` (`Input.IsKeyPressed(Key.W)`) | На RU-раскладке `W/A/S/D` могут не срабатывать в полёте (хаб и панели уже проверяют `PhysicalKeycode`) | Все клавиатурные привязки в `InputBindings` — через `PhysicalKeycode` (независимо от раскладки); unit-тест «все буквенные действия привязаны физически»; ручная проверка на RU-раскладке |
| 18 | Подсказки и документация разъехались | `MarketPanel`, `README.md`, `GuideContent`, `docs/gameplay-m0-ui.md`, `docs/station-hub-world.md` | Игрок учится по неверным подсказкам | Единый источник подсказок — `PromptFormatter`; при реализации обновить `GuideContent` (+`GuideCatalogTests`), `README.md`, `MEMORY.md`. Уже сейчас: README/гид говорят о заправке 2 кр./ед. (`WorldSimulation.RefuelPricePerUnit = 3.0`), о 50 статьях (в каталоге 66), о `X` без `N`/`J`; `MarketPanel` не упоминает `W/S`; подсказки хаба и интро не имеют геймпад-варианта |
| 19 | Нет зарезервированных действий под будущее | — | `docs/flight-model-dynamics.md` (буст/6DOF) потребует новые кнопки | Сразу завести `flight_boost` (пустой до появления команды в Core) и `flight_look_*` (резерв под свободный обзор) |
| 20 | Геймпад есть только в интро; в остальных сценах его нет | Везде | Нет навигации в меню/панелях/полёте/хабе, нет глифов и подсказок | Полный план ниже (Phase 2) |

### 1.4. Мышь, фокус и UI-слои

| Контекст | Мышь сейчас | Кто ставит | Должно быть (цель) |
|---|---|---|---|
| Главное меню | Видима | — | Видима (`Visible`) |
| Настройки / Путеводитель (из меню) | Видима | — | Видима |
| Интро | Видима | — (ЛКМ = advance) | Видима |
| Хаб станции (прогулка) | Captured | `StationHubView.Player.CaptureMouse/ReleaseMouse` | `Captured` |
| Хаб станции (диалог/доска) | Видима | `SetInputBlocked(true)` → `ReleaseMouse` | Видима; возврат в `Captured` при `Pop(StationModal)` |
| Полёт | Captured | `SystemFlightView` (12 присваиваний) | `Captured` |
| Полёт: рынок/карта/ПК/доска/путеводитель | Видима | `SystemFlightView` | Видима; возврат в `Captured` при закрытии |
| «Полётный лист» | Видима | `EnterSummary` | Видима |
| Переход порталом (`WarpOverlay.IsTransitioning`) | Видима | `LeaveToMenu` | Видима, ввод игнорируется |

**Фокус.** Сейчас `Control`-фокус (реальные `Button`/`CheckButton`/`HSlider`) используется только в `MainMenu` и `SettingsPanel`; все игровые панели (`MissionPanel`, `MarketPanel`, `SystemMapOverlay`, `ComputerPanel`, `GuidePanel`, `RunSummaryPanel`, `StationDialoguePanel`, `StationMissionBoardPanel`, `ComputerPanel`) и HUD — процедурно нарисованные `Control` без дочерних контролов и без фокуса, с ручными `HandleKey(Key)`/`switch (Key)`. Поэтому:
- для `Control`-экранов геймпад можно включить почти бесплатно (встроенные `ui_up/down/left/right/accept/cancel` Godot 4 уже содержат D-pad/левый стик и A/B; нужно проверить цепочки фокуса и понизить deadzone `ui_*` до ~0.25);
- для саморисованных панелей нужен единый `InputRouter` с действиями `ui_*` (не `Control`-фокус, иначе придётся переписывать вёрстку 640×480).

### 1.5. Оценка когнитивной нагрузки

- ~30 уникальных клавиш/сочетаний (`W A S D Q E`, 4 стрелки, `Shift`, `Space`, `Ctrl`, `X T F G L R M C H F1 N J B Esc Tab Enter Backspace PageUp PageDown 1–4`, `+`/`-`/`[`/`]`/`0` в легаси-обзоре) + мышь с двумя режимами + `ЛКМ`.
- 11 контекстов: меню, настройки, интро, путеводитель, хаб-прогулка, диалог, доска (хаб), полёт, доска/рынок/карта/ПК/сводка (полёт), сцена старта, переход.
- 4 способа чтения ввода, 3 разных механизма защиты от эха, 2 владельца мыши, 2 несовместимые реализации доски контрактов.
- Ни одной подсказки под геймпад; ни одной страницы, где можно посмотреть все привязки.

Именно это и даёт эффект «Dwarf Fortress». Цель — не убрать клавиатурные клавиши (ломать привычки нельзя), а **дать единую грамматику, контекстные подсказки и полноценный геймпад**, а прямые клавиши оставить как быстрый путь для опытных.

---

## 2. Единая архитектура управления

### 2.1. Принципы

1. **Один словарь действий.** Сцена/панель никогда не спрашивает «нажата ли `Key.X`», а спрашивает «нажато ли `InputAction.FlightSupercruise`» (или получает действие в `HandleAction`).
2. **Контекст — это стек.** В каждый момент активен ровно один верхний контекст; он определяет доступные действия, режим мыши, набор подсказок и то, кто получает ввод.
3. **Клавиатура + мышь — без регрессий Phase 1.** Все текущие клавиши остаются привязанными к тем же действиям; меняется только внутренняя маршрутизация (плюс `PhysicalKeycode`).
4. **Ввод — представление.** Роутер формирует намерения; команды в ядро уходят из тех же мест и в те же тики, что и раньше. Никаких изменений `src/Core/Simulation/**` и golden-снимка.
5. **Чистое ядро логики ввода.** Таблица привязок, разрешение контекстов, форматирование подсказок, настройки и математика осей — чистый C# без Godot (`DarkSpace.Core.Input`) и unit-тесты. Godot-адаптер — тонкий (`InputMap`, `Input`, события).
6. **Один источник правды для привязок и подсказок.** `BindingTable` → `InputMap`; `BindingTable` + устройство → `PromptFormatter` → HUD/панели/страница настроек/путеводитель. Никаких захардкоженных `"W/S — ..."` в панелях.

### 2.2. Слои и файлы

```
src/Core/Input/                     (чистый C#, без Godot; тестируется xUnit)
  InputAction.cs                    enum канонических действий
  InputContext.cs                   enum контекстов
  InputDeviceKind.cs                KeyboardMouse / GamepadXbox / GamepadPlayStation / GamepadGeneric
  Binding.cs                        Device + код (int) + направление/знак + подпись; без Godot-типов
  BindingTable.cs                   дефолтные привязки для KB+M / Xbox / PS + разрешение override'ов
  ContextResolver.cs                стек контекстов → активный контекст, разрешённые действия, режим мыши
  FlightInputMath.cs                смешивание клавиш (±1) и аналога, мёртвые зоны, кривые, цель тяги
  HoldTracker.cs                    удержание для подтверждения (расторжение/выход/перемотка)
  PromptFormatter.cs                действие + контекст + устройство/раскладка → глиф/строка подсказки
  PaletteModel.cs                   пункты колеса команд для контекста (доступность + причина отказа)
  ControlsSettings.cs               настройки управления (чувствительность, мёртвые зоны, инверсия, вибрация, hold/toggle, overrides)

src/UI/Input/                       (Godot-адаптер)
  ControlsAutoload.cs (+ .tscn)     autoload "Controls": регистрация InputMap, слежение за устройством, ввод-события
  InputBindings.cs                  BindingTable → InputEventKey (PhysicalKeycode) / InputEventJoypad* / InputEventMouse*
  InputModeService.cs               стек контекстов, режим мыши (в т.ч. headless-guard), события смены контекста
  InputRouter.cs                    PressedOnce/Consume/RequireRelease/оси/повтор для стика/гейт «эха», LastDevice, Prompts
  GamepadLayouts.cs                 определение раскладки по имени устройства (Xbox/PS/Generic) и глифы
  PalettePanel.cs                   (Phase 2) колесо/список команд поверх полёта и станции
  ControlsTab.cs                    (Phase 3) вкладка «Управление» в настройках + просмотр привязок
```

Autoload `Controls` добавляется в `project.godot` (`[autoload] Controls="*res://src/UI/Input/ControlsAutoload.tscn"`). Секцию `[input]` в `project.godot` **не пишем вручную**: единственный источник — `BindingTable` (см. §2.4).

### 2.3. Канонические действия

Имена — строки `InputMap` и enum `InputAction` (совпадают). Группы: `ui_*` (навигация/интерфейс), `move_*` (станция), `flight_*` (полёт), `panel_*`/семантические (панели).

#### Интерфейс и общие

| Действие | Назначение |
|---|---|
| `ui_up` / `ui_down` | Навигация по спискам/фокусу (с автоповтором для D-pad/стика) |
| `ui_left` / `ui_right` | Горизонтальная навигация/значение ползунка/колонка |
| `ui_page_up` / `ui_page_down` | Прокрутка страницы (путеводитель, длинные списки) |
| `ui_tab_prev` / `ui_tab_next` | Предыдущая/следующая вкладка/колонка/фокус (Guide, настройки, ПК) |
| `ui_confirm` | Подтвердить/активировать (в панелях и диалогах) |
| `ui_back` | Назад/закрыть верхний слой |
| `ui_pause` | То же, что `ui_back` на корневом уровне полёта/станции (на клавиатуре — тот же `Esc`) |
| `ui_interact` | Взаимодействие (хаб: промпт; полёт: контекстное действие при отпущенном `ui_confirm`-конфликте) |
| `ui_retry_next_run` | «Ещё рейс» на «Полётном листе» |
| `ui_recapture_mouse` | Вернуть захват мыши (ЛКМ, если ожидается `Captured`) |
| `palette_open` | Колесо/палитра команд (удержание/нажатие) |
| `guide_toggle` | Путеводитель (в меню/хабе; в полёте — через колесо или hold-жест) |

#### Полёт

| Действие | Назначение |
|---|---|
| `flight_pitch_up` / `flight_pitch_down` | Тангаж |
| `flight_yaw_left` / `flight_yaw_right` | Рыскание |
| `flight_roll_left` / `flight_roll_right` | Крен |
| `flight_thrust_forward` / `flight_thrust_back` | Тяга (клавиши: цель ±1; триггеры: аналог −1..1) |
| `flight_boost` | Резерв под `docs/flight-model-dynamics.md` (пока не привязано к команде) |
| `flight_supercruise` | `SetSupercruiseCommand` (toggle) |
| `flight_cascade` | `SetCascadeDriveCommand` (toggle/отмена зарядки) |
| `flight_autonav` | `SetAutoNavigateCommand` (toggle) |
| `flight_target_next` / `flight_target_prev` | Цикл цели (`SetTargetCommand`) |
| `flight_land` | Посадка/взлёт (`DockCommand`/`TakeOffCommand`) |
| `flight_dock` | Стыковка (`DockStationCommand`) |
| `flight_context` | Геймпадный `A` в полёте: приоритетно «взлёт (если `Landed`) → посадка (если цель/коридор) → стыковка (если в зоне)»; иначе ничего/подсказка |
| `map_toggle` | Карта системы |
| `flight_market` / `flight_board` / `flight_refuel` / `flight_computer` / `flight_guide` | Второстепенные экраны полёта (клавиатура — прямые клавиши; геймпад — колесо команд) |

#### Станция (прогулка)

| Действие | Назначение |
|---|---|
| `move_forward` / `move_back` / `move_left` / `move_right` | Ходьба относительно камеры (клавиши и `Input.GetVector` стика) |
| `jump` | Прыжок (клавиатура `Space`; геймпад `A`, если нет промпта взаимодействия) |
| `sprint` | Бег (удержание) |
| `look_left` / `look_right` / `look_up` / `look_down` | Оси обзора (мышь — относительное движение; правый стик — оси) |

#### Панели (семантические, только для верхнего модального контекста)

| Действие | Где | Назначение |
|---|---|---|
| `mission_abandon` | Доска контрактов (полёт и хаб) | `AbandonMissionCommand` (удержание 0.6 с) |
| `market_buy` / `market_sell` | Рынок | `BuyCommodityCommand` / `SellCommodityCommand` (по 1 шт.) |
| `dialogue_choice_1..4` | Диалог | Прямой выбор пункта (клавиатура `1–4`) |
| `computer_load_1..4` | Бортовой ПК | Загрузка прошивки 0–3 (клавиатура `1–4`); на геймпаде — выбор + `ui_confirm` |
| `computer_run` / `computer_stop` | Бортовой ПК | `ComputerRunCommand` / `ComputerStopCommand` |
| `guide_back_to_list` | Путеводитель (статья) | Назад к списку (клавиатура `←`/`Backspace`; геймпад `B`) |

> `ui_confirm`, `ui_back`, `ui_up/down/left/right` покрывают 90% панелей; семантические действия нужны только там, где клавиша означает не «подтвердить», а конкретную операцию (`X` на доске, `B`/`N` на рынке, `R`/`S` в ПК).

### 2.4. InputMap: runtime-регистрация вместо `[input]` в `project.godot`

**Решение:** регистрировать действия в рантайме из `BindingTable` в `ControlsAutoload._EnterTree()`.

```csharp
// src/UI/Input/InputBindings.cs — эскиз
foreach (InputAction action in Enum.GetValues<InputAction>())
{
    string name = action.ToActionName();                 // "flight_supercruise"
    if (!InputMap.HasAction(name)) InputMap.AddAction(name, BindingTable.ActionDeadzone(action));
    else InputMap.ActionEraseEvents(name);

    foreach (Binding b in BindingTable.Resolve(action, settings))   // дефолт + overrides
        InputMap.ActionAddEvent(name, ToGodotEvent(b));              // Key→PhysicalKeycode, MouseButton, JoyButton, JoyAxis(±1)
    InputMap.ActionSetDeadzone(name, BindingTable.ActionDeadzone(action)); // стик 0.15, триггеры 0.25
}
```

**Почему не `[input]` в `project.godot`:**
- `[input]` хранит громоздкие `Object(InputEventKey, …)`-сериализации, нечитаемые в diff и не тестируемые unit-тестами;
- одна таблица нужна и для геймпада, и для подсказок, и для будущего переназначения (Phase 4) — дублировать её в `project.godot` и C# = гарантированный рассинхрон;
- `PhysicalKeycode` для буквенных клавиш (независимость от RU-раскладки) проще и надёжнее задать кодом (`new InputEventKey { PhysicalKeycode = Key.W }`);
- регистрация в `_EnterTree` autoload'а происходит до `_Ready` основной сцены, т.е. к моменту первого ввода действия уже есть.

**Встроенные `ui_*`:** не дублируем и не ломаем (на них висят `Control`-фокус `MainMenu`/`SettingsPanel`). В `ControlsAutoload` при старте:
- проверяем, что встроенные `ui_up/down/left/right/accept/cancel` существуют, и (при необходимости, проверив на 4.7.2) досыпаем в них D-pad/левый стик/A/B; понижаем deadzone стика у `ui_*` до 0.25 (`InputMap.ActionSetDeadzone("ui_up", 0.25f)` и т.д.);
- синхронизируем наши `ui_confirm`/`ui_back` с теми же физическими событиями, что `ui_accept`/`ui_cancel`, чтобы `Control`-экраны и саморисованные панели вели себя одинаково.

**Формат `Binding` (Core):**

| Поле | Тип | Смысл |
|---|---|---|
| `Device` | `BindingDevice` | `Keyboard`, `MouseButton`, `MouseMotionAxis`, `JoyButton`, `JoyAxis` |
| `Code` | `int` | Код клавиши/кнопки/оси (в Core — свои константы, маппятся адаптером в `Key`/`MouseButton`/`JoyButton`/`JoyAxis`) |
| `Direction` | `sbyte` | Для осей: `+1`/`-1` (стик вверх = `-1` по Y, триггер = `+1`) |
| `AxisDeadzone` | `float` | Локальный порог оси (0 для цифровых) |

### 2.5. Стек контекстов и `InputModeService`

```
[Transition]                         (WarpOverlay.IsTransitioning — ввод игнорируется, мышь видима)
  └─ Menu                            (MainMenu; мышь видима; Control-фокус)
       └─ GuideModal / SettingsModal (мышь видима)
  └─ Intro                           (StationIntroView; мышь видима; геймпад A/B/Start)
  └─ StationRoam                     (StationHubView; мышь Captured; WASD + мышь / стик)
       └─ StationModal               (Dialogue / MissionBoard; мышь видима; хаб.SetInputBlocked(true))
       └─ StationLaunch              (сцена старта; ввод = Skip)
  └─ Flight                          (SystemFlightView; мышь Captured)
       ├─ FlightLanding              (Descent/Landed/TakeOff — полётные оси заблокированы, доступны F/M/панели)
       ├─ FlightModal                (Market / Map / Computer / Board; мышь видима)
       │    └─ GuideModal            (путеводитель поверх полёта)
       └─ Summary                    (RunSummaryPanel; мышь видима)
```

| Контекст | Мышь | Доступные действия | Кто владеет |
|---|---|---|---|
| `Transition` | Visible | нет (только крестик закрытия портала = отмена, если есть) | `WarpOverlay` / роутер |
| `Menu` | Visible | `ui_*`, `guide_toggle`, `ui_recapture_mouse` не нужен | `MainMenu` + `Control`-фокус |
| `MenuModal` (`Settings`, `Guide`) | Visible | `ui_*` (фокус/ползунки), `ui_back`, навигация гида | `SettingsPanel`, `GuidePanel` |
| `Intro` | Visible | `ui_confirm`/`ui_back` (advance/skip/cancel) | `StationIntroView` |
| `StationRoam` | Captured | `move_*`, `jump`, `sprint`, `look_*`, `ui_interact`, `ui_back`, `guide_toggle` | `StationHubView` |
| `StationModal` | Visible | `ui_*`, панельные семантические действия | `StationDialoguePanel` / `StationMissionBoardPanel` |
| `StationLaunch` | Visible | `ui_confirm`/`ui_back` = `Skip()` | `StationHubView` |
| `Flight` | Captured | `flight_*`, `map_toggle`, `flight_market/board/refuel/computer/guide`, `palette_open`, `ui_pause` | `SystemFlightView` |
| `FlightLanding` | Captured | `flight_land` (взлёт), `flight_market` (если состыкован), `map_toggle` запрещён, оси — нет; `ui_pause` | `SystemFlightView` |
| `FlightModal` | Visible | `ui_*` + семантические действия панели | соответствующая панель |
| `GuideModal` | Visible | навигация гида (`ui_up/down/left/right`, `ui_page_*`, `ui_tab_*`, `ui_confirm`, `guide_back_to_list`, `guide_toggle`/`ui_back`) | `GuidePanel` |
| `Summary` | Visible | `ui_retry_next_run` (=`ui_confirm`), `ui_back` | `SystemFlightView` + `RunSummaryPanel` |

Правила:
- `Push(ctx)` / `Pop(ctx)` / `Replace(top)`; повторный `Push` уже активного контекста — no-op; `Pop` не той вершины — ошибка в лог (в debug) и игнор.
- Смена сцены/портала → `Reset(Transition)`, после раскрытия — `Replace(...)`. `WarpOverlay.IsTransitioning` — глобальный гейт: роутер не отдаёт действия, пока идёт переход.
- **Режим мыши** — производная от вершины стека (`ContextResolver.MouseMode(ctx)`); присваивание `Input.MouseMode` только внутри `InputModeService` (+ guard `DisplayServer.GetName() == "headless"`). Ни один игровой файл больше не трогает `Input.MouseMode`.
- При `Push` модального контекста роутер вызывает `RequireRelease` для `ui_confirm`, `ui_back`, `ui_interact`, `flight_context` (чтобы клавиша/кнопка, открывшая панель, не сработала внутри неё), и наоборот при `Pop` (отпустили `Esc`, чтобы закрыть панель, — не вылететь в меню). Это заменяет `_openedFrame`, `_ignoreEscapeUntilRelease`, `_ignoreEscapeUntilRelease` в хабе и ручные проверки.
- `EnterSummary` / `Run.Status != Active`: `Replace(Summary)`; закрытие панелей — `Pop` до `Flight`.

### 2.6. Роутер ввода (`InputRouter`)

```csharp
public static class Controls  // доступ к autoload'у
{
    public static InputContext Current { get; }
    public static InputDeviceKind LastDevice { get; }
    public static bool In(InputContext ctx);                 // вершина == ctx
    public static void Push(InputContext ctx); public static void Pop(InputContext ctx); public static void Replace(InputContext ctx);
    public static bool Pressed(InputAction a);               // Input.IsActionPressed
    public static bool PressedOnce(InputAction a);           // фронт на кадр (кэш обновляется раз в _Process)
    public static bool Consume(InputAction a);               // «съесть» фронт, чтобы не сработал ниже
    public static bool HeldFor(InputAction a, float seconds); // через HoldTracker
    public static float Axis(InputAction negative, InputAction positive);
    public static float JoyAxis(InputAction negative, InputAction positive, float deadzone, float exponent);
    public static Vector2 MoveVector();                      // Input.GetVector(move_left, move_right, move_forward, move_back)
    public static string Prompt(InputAction a);              // глиф под текущее устройство/контекст
    public static string HintLine(InputContext ctx);         // короткая строка подсказки
}
```

Ключевые детали:
- **`PressedOnce` для полёта.** `SystemFlightView` сейчас использует `PressedOnce(Key)` в `_Process` (фронт на кадр), чтобы нажатие не терялось между фиксированными тиками; команды уходят только в тиках. Сохраняем эту модель: `InputRouter` обновляет кэш фронтов один раз за кадр в `_Process` (до `HandleCommands`), `SystemFlightView` вызывает `Controls.PressedOnce(InputAction.FlightSupercruise)` и т.д. Для `ui_*` в панелях можно использовать `Input.IsActionJustPressed` в `_Input`/`_UnhandledInput`; но чтобы не смешивать два механизма, саморисованные панели получают действия через `HandleAction(InputAction)` от роутера (роутер вызывает зарегистрированный обработчик верхнего контекста в `_Input` после GUI-слоя).
- **Автоповтор для списков (геймпад).** `ui_up/down/left/right` при удержании D-pad/стика: задержка 0.35 с, шаг 0.09 с (константы `RepeatDelaySeconds`, `RepeatRateSeconds`); клавиатурные стрелки — как сейчас (1 нажатие = 1 шаг).
- **Оси полёта.** `FlightInputMath` (чистый):
  - `pitch = clamp(KeyboardAxis(pitch_down, pitch_up) + StickAxis(LS Y, −1, deadzone, exponent), −1, 1)` (плюс импульс мыши, как сейчас);
  - `yaw = clamp(KeyboardAxis(yaw_right, yaw_left) + StickAxis(LS X, ±1, …), −1, 1)`;
  - `roll = clamp(KeyboardAxis(roll_right, roll_left) + StickAxis(RS X, …) + Digital(LB/RB), −1, 1)`;
  - `thrustTarget = clamp( (Shift/Space ? +1 : 0) − (Ctrl ? 1 : 0) + RT − LT, −1, 1)` — клавиатура даёт ±1 (как сейчас), триггеры — аналог; далее то же сглаживание `_thrustLevel` с `ThrustResponse`, что и сейчас (поведение клавиатуры не меняется).
  - Во время `AutoNavActive` ядро само прерывает автопилот при ненулевой `Move/Rotate`; ноль-команды не шлём (как и сейчас).
- **Удержание/подтверждение.** `HoldTracker` копит время удержания действия; для `mission_abandon` и корневого `ui_pause` (выход в меню) рисуем прогресс-полоску; по умолчанию: геймпад — 0.6 с, клавиатура — опция `Controls.HoldToConfirm` (по умолчанию `true` для расторжения контракта и `false` для `Esc` в root, чтобы Phase 1 сохранила паритет; см. открытые вопросы).
- **События устройства.** Autoload слушает все `InputEvent` (в `_Input` с `SetInputAsHandled` не трогая, только наблюдение): `InputEventKey`/`InputEventMouseButton`/`InputEventMouseMotion` → `LastDevice = KeyboardMouse`; `InputEventJoypadButton`/`InputEventJoypadMotion` (|value| > 0.5) → `LastDevice = Gamepad(layout, device)`. Смена устройства поднимает `DeviceChanged`; HUD/панели перерисовывают подсказки. `Input.JoyConnectionChanged` — при отключении: если это активный пад — `LastDevice = KeyboardMouse`, `ReleaseFlightControls()`, `ReleaseMove()`, снять удержания; при подключении — показать короткий тост «Геймпад подключён: Xbox» (по желанию).
- **Совместимость.** Публичные `HandleKey(Key)` у `GuidePanel`, `StationDialoguePanel`, `StationMissionBoardPanel` сохраняются как тонкие обёртки: `HandleKey(key)` → `UiKeyMap.ToAction(key, mode)` → `HandleAction(action)` (нужно для существующих тестов/стендов и синтетических клавиатурных прогонов). Внутри — только `HandleAction`.
- **Совместимость с `SystemFlightView`, который сейчас правит другой агент.** Миграцию `SystemFlightView` делать после стабилизации его правок; до этого Phase 1 можно начать с Core-модуля, автозагрузки и панелей/хаба, не конфликтуя по файлам. Перенос `SystemFlightView` — отдельный шаг с ручной проверкой полётных сценариев.

### 2.7. Переназначаемость (задел)

- `ControlsSettings.Bindings` — словарь `action → список Binding` (override поверх дефолтов), пустой по умолчанию; JSON уже сериализуется в `settings.json`.
- В Phase 1–3 UI переназначения нет: показываем **только чтение** (таблица привязок в настройках/путеводителе).
- В Phase 4 — экран переназначения: выбор действия → «нажмите новую клавишу/кнопку» → запись override → проверка конфликтов в пределах контекста/устройства (`BindingTable.FindConflict`) → перестройка `InputMap` без перезапуска. Дефолты всегда восстановимы кнопкой «Сбросить».

---

## 3. Поддержка геймпада

### 3.1. Модель ввода Godot 4.7.2 (.NET)

- **Действия и события.** `InputMap.AddAction`, `InputMap.ActionAddEvent`, `InputMap.ActionSetDeadzone`; `Input.IsActionPressed/Pressed/JustPressed`, `Input.GetVector`, `Input.GetAxis`, `Input.GetJoyAxis(device, JoyAxis)`. Для полёта/станции используем действия (не сырые оси), чтобы переназначение и подсказки работали автоматически; `Input.GetJoyAxis` — только для отладки/калибровки.
- **Кнопки (`JoyButton`, C#):** `A=0`, `B=1`, `X=2`, `Y=3`, `Back=4`, `Guide=5`, `Start=6`, `LeftStick=7`, `RightStick=8`, `LeftShoulder=9`, `RightShoulder=10`, `DpadUp=11`, `DpadDown=12`, `DpadLeft=13`, `DpadRight=14`.
- **Оси (`JoyAxis`, C#):** `LeftX=0`, `LeftY=1`, `RightX=2`, `RightY=3`, `TriggerLeft=4`, `TriggerRight=5`.
- **Триггеры.** В Godot 4 значение `TriggerLeft/TriggerRight` зависит от платформы/драйвера (обычно 0…1, встречается −1…1). В `Binding` триггер — ось с `Direction=+1` и `AxisDeadzone=0.25`; адаптер приводит значение к `max(0, v)` (после проверки на целевом билде) и не использует «магические» пороги — только константы `BindingTable.TriggerDeadzone`, `TriggerReleasedEpsilon`.
- **Стики.** `InputEventJoypadMotion` с `Axis` и `AxisValue`; действие-ось задаётся двумя событиями (`Direction=+1` и `−1` с `AxisValue=±1`). Для векторного движения — `Input.GetVector("move_left","move_right","move_forward","move_back")` (круглая мёртвая зона внутри Godot) либо ручное смешивание в `FlightInputMath` для полёта.
- **Встроенные `ui_*`.** В Godot 4 включают `Enter/KP Enter/Space/A` и `Esc/B`, D-pad и левый стик; на 4.7.2 проверить фактический состав (`InputMap.ActionGetEvents("ui_up")`) и при необходимости досыпать; deadzone понизить до 0.25.
- **SDL-маппинг.** Godot 4 использует встроенную базу SDL `gamecontrollerdb`; отдельных проектных настроек маппинга нет. Для стандартных Xbox/XInput, DualShock 4/DualSense, Nintendo Pro раскладка определяется автоматически; для экзотики — либо `SDL_GAMECONTROLLERCONFIG` в окружении (вне игры), либо будущий экран калибровки (Phase 4), либо `InputEventJoypadButton`-fallback. В план не закладываем зависимость от Steam Input.
- **Headless/CI.** В headless физического пада нет: `Input.GetConnectedJoypads()` пуст, но `Input.ParseInputEvent(new InputEventJoypadButton { … })` и `InputEventJoypadMotion { … }` обновляют состояние действий. Нюанс: обновляет ли `ParseInputEvent` именно `Input.GetJoyAxis`/`GetVector` без устройства — проверить маленьким headless-пробником в начале Phase 2; если нет — `InputRouter` для синтетики отслеживает оси из событий `_Input` (и это всё равно полезно для будущей калибровки). В `Control`-экранах для синтетики использовать `ui_accept`/`ui_cancel`-события.

### 3.2. Стики, кривые, чувствительность

- Уже есть `DarkSpace.Core.Systems.Control.ControlCurves` (`Apply(value, deadZone, exponent)`, `Throttle`, `Approach`) — переиспользуем, не пишем вторую математику.
- **Композиция мёртвых зон:** действие `InputMap` — «шумовой пол» 0.15 (стики) / 0.25 (триггеры); поверх — пользовательская мёртвая зона `Controls.StickDeadzone` (0…0.35, по умолчанию 0.10) и экспонента `Controls.StickExponent` (1.0…3.0, по умолчанию 1.6) через `ControlCurves.Apply`. Умолчания подобраны так, чтобы эффективная зона была ≈0.23 и не «съедала» мелкие движения. Значения — именованные константы в `ControlsSettings`.
- **Полёт:** стик — непрерывная угловая скорость (как удержание клавиш), без импульсного затухания; мышь сохраняет текущую импульсную модель (`Exp(-10·dt)`). Чувствительность мыши `Controls.MouseSensitivity` (0.5…2.0) масштабирует `MouseSensitivity` (текущее значение 0.0018 в `SystemFlightView`); чувствительность стика `Controls.StickSensitivity` (0.5…2.0). Инверсия тангажа — `Controls.InvertFlightY` (по умолчанию `false`), отдельно инверсия обзора на станции `Controls.InvertLookY`.
- **Тяга:** RT/LT — аналоговая цель −1…+1, сглаживается тем же `_thrustLevel` (`ThrustResponse`), что и клавиатура; клавиши дают ±1. При отпущенных триггерах и клавишах цель 0 — корабль плавно сбрасывает тягу (как сейчас при отпускании Shift/Ctrl).
- **Станция:** левый стик — ходьба (аналог → `wishDir`), правый стик — обзор (yaw/pitch) с `Controls.LookSensitivity` (0.5…2.0), ограничение pitch как у мыши; мышь не меняется.
- **UI-списки:** `ui_up/down` с автоповтором (0.35 с задержка, 0.09 с шаг); аналоговый стик в меню работает через действие `ui_*` (порог 0.25), чтобы не «проскакивать» строки.

### 3.3. UI-фокус и панели

| Экран | Тип | Что сделать |
|---|---|---|
| `MainMenu` | `Control`-кнопки | Проверить цепочки `FocusNeighbor`/`FocusNext` (включая `Continue` disabled), убедиться, что D-pad/стик двигают фокус, `A` нажимает, `B` закрывает панели; `Y` (или `guide_toggle`) открывает путеводитель; после закрытия панелей фокус возвращается на кнопку (уже есть `GrabFocus`) |
| `SettingsPanel` | `Control`-фокус | Работает через `ui_*`; добавить переключение вкладок `LB/RB` (Phase 3), проверить `HSlider` (влево/вправо), `CheckButton` (`A`/`ui_accept`), `B` = `ui_cancel`; при открытии фокус на первый элемент вкладки |
| `GuidePanel` | Саморисованный | `HandleAction(InputAction)`: `ui_up/down` — выбор/прокрутка, `ui_left/right`/`ui_tab_*` — колонка/раздел, `ui_page_*` — страница, `ui_confirm` — читать/предзаказ, `guide_back_to_list` — назад в статье, `ui_back`/`ui_pause`/`guide_toggle` — закрыть из списка. В статье `B`: первый раз — к списку, второй — закрыть |
| `StationDialoguePanel` | Саморисованный | `HandleAction`: `ui_up/down` — выбор, `ui_confirm`/`ui_interact` — докрутить/активировать, `dialogue_choice_1..4` — пункт (клавиатура), `ui_back` — закрыть; мышь как сейчас |
| `StationMissionBoardPanel` | Саморисованный | `HandleAction`: `ui_up/down`, `ui_confirm` — принять, `mission_abandon` (удержание) — расторгнуть (если решим включить в хабе), `ui_back` — закрыть; мышь как сейчас |
| `MissionPanel` (полёт) | Саморисованный (ввод в `SystemFlightView`) | Те же действия; `X`/геймпад `X` — расторгнуть с удержанием; `ui_back`/`L` — закрыть |
| `MarketPanel` | Саморисованный | `ui_up/down`, `market_buy` (клавиатура `B`, геймпад `A`), `market_sell` (`N` / `X`), `ui_back`/`M` — закрыть; мышь — по желанию (Phase 3: hover + клик по строке/кнопкам) |
| `SystemMapOverlay` | Саморисованный | `ui_up/down/left/right` — выбор тела (добавить станцию в список выбора), `ui_confirm`/`map_set_target` — цель, `map_toggle`/`ui_back` — закрыть |
| `ComputerPanel` | Саморисованный | `computer_load_1..4` — загрузка прошивки (клавиатура), `ui_tab_prev/next` (геймпад `LB/RB`) + `ui_confirm` — выбор/загрузка прошивки на геймпаде, `computer_run` (`R` / `X`), `computer_stop` (`S` / `Y`), `ui_back`/`C` — выход; на панели отображать подсказки под текущее устройство |
| `RunSummaryPanel` | Саморисованный (ввод в `SystemFlightView`) | `ui_retry_next_run`/`ui_confirm` (`Enter`/`A`) — «Ещё рейс»; `ui_back`/`ui_pause` (`Esc`/`B`/`Start`, удержание) — в меню |
| `StationHubView` | 3D + свой HUD | Контекстный `A`: при промпте — `ui_interact`, иначе `jump`; `LB` — бег; `B`/`Start` — назад (удержание на корне); `RS` — обзор; `View` — путеводитель; промпт `[E]` → `[A]` по последнему устройству |
| `StationIntroView` | 3D + свой HUD | Перевести существующие joypad-ветки на общие действия (`ui_confirm`/`ui_back`/`ui_pause`), сохранить семантику: `A`/`Start` — advance, `B` — skip/cancel; подсказки по устройству |

### 3.4. Устройство, глифы, hot-plug, вибрация

- **Автоопределение последнего устройства.** `LastDevice` (KeyboardMouse / GamepadXbox / GamepadPlayStation / GamepadGeneric) + `DeviceChanged`. Все подсказки строятся `PromptFormatter` по `LastDevice` и текущему контексту; при смене устройства HUD/панель перерисовывает строку подсказки (или перерисовывает раз в кадр при изменении флага — дёшево).
- **Раскладка геймпада** определяется по `Input.GetJoyName(device)` (подстроки `Xbox`, `XInput`, `DualSense`, `DualShock`, `PlayStation`, `Wireless Controller`, `Nintendo`); по умолчанию `Xbox`-глифы; PS-раскладка — `✕ ○ □ △`, `L1/R1/L2/R2`, `Create/Options`. В `ThemeDB.FallbackFont` может не быть символов `✕○□△` — `PromptFormatter` проверяет наличие глифа (или использует ASCII-токены `[A] [B] [X] [Y] [LB] [RB] [RT] [LT] [D↑] [D↓] [D←] [D→] [Start] [View]`), с автоматическим fallback на `[A]/[B]/[X]/[Y]`. Никаких внешних шрифтов/иконок не добавляем.
- **Формат подсказок.** Токены-глифы: `[E]`, `[F]`, `[A]`, `[B]`, `[X]`, `[Y]`, `[RT]`, `[LT]`, `[LB]`, `[RB]`, `[D↑]`…, `[View]`, `[Start]`. Строки-шаблоны в `PromptFormatter`: например, полёт — `"{map} — карта · {palette} — команды · {target} — цель · {pause} — меню"`; на геймпаде — `"[D→] — карта · [View] — команды · [D↑] — цель · [Start] — меню"`.
- **Hot-plug.** `Input.JoyConnectionChanged += (device, connected) => …`: отключение активного пада → `LastDevice = KeyboardMouse`, `ReleaseFlightControls()`/обнуление движения, сброс `HoldTracker`, тост; подключение → определить раскладку, тост «Геймпад подключён» (не переключать `LastDevice`, пока игрок не нажмёт кнопку на паде).
- **Вибрация (опционально, Phase 3):** `Input.StartJoyVibration(device, weak, strong, duration)` / `Input.StopJoyVibration(device)`; события: касание/посадка, стыковка, старт зарядки «Каскадёра», прибытие, отказ команд (короткий слабый), удержание подтверждения (тик каждые 0.15 с). Выключатель `Controls.VibrationEnabled`. Геймплей не зависит от вибрации.
- **Фокус окна:** при потере фокуса приложения (`NOTIFICATION_APPLICATION_FOCUS_OUT`) — отпустить полётные оси/движение (нулевые команды), как при открытии панели, чтобы корабль/колобок не «уезжал».

### 3.5. Таблицы привязок по умолчанию

Обозначения: `LS` — левый стик, `RS` — правый стик, `D↑↓←→` — крестовина, `LB/RB` — бамперы, `LT/RT` — триггеры, `View/Back` — кнопка 4 (Xbox View / PS Create-Shape), `Start` — кнопка 6 (Xbox Menu / PS Options).

#### Клавиатура + мышь (легаси-совместимость 100%)

| Действие | Привязка | Примечание |
|---|---|---|
| `ui_up` / `ui_down` | `↑`/`W` и `↓`/`S` (в списках/меню) | `W/S` действуют только в панелях/меню; в полёте — тангаж, на станции — ходьба |
| `ui_left` / `ui_right` | `←`/`A` и `→`/`D` (в списках/меню/карте/гиде) | |
| `ui_page_up` / `ui_page_down` | `PageUp` / `PageDown` | Путеводитель, длинные списки |
| `ui_tab_prev` / `ui_tab_next` | `Shift+Tab` / `Tab` | Путеводитель, настройки; в полёте `Tab` = `map_toggle` (контекст!) |
| `ui_confirm` | `Enter`, `KP Enter`, `Space` (в панелях/диалогах/интро) | В хабе `Enter` = `ui_interact` (как сейчас) |
| `ui_back` | `Esc` | Закрыть верхний слой; в корне полёта/станции — выход (Phase 3: опционально удержание) |
| `ui_pause` | `Esc` | То же действие на клавиатуре |
| `ui_interact` | `E` (хаб/диалог), `Enter` (хаб), в полёте контекст = `F`/`G` | В полёте `E` — рыскание вправо, не взаимодействие |
| `flight_pitch_up/down` | `W`/`S`, `↑`/`↓` | + мышь (импульс тангажа) |
| `flight_yaw_left/right` | `Q`/`E` | + мышь (импульс рыскания) |
| `flight_roll_left/right` | `A`/`D`, `←`/`→` | |
| `flight_thrust_forward/back` | `Shift` или `Space` / `Ctrl` | Плавный выход на ±1 |
| `flight_supercruise` | `X` | Toggle |
| `flight_cascade` | `J` | Toggle/отмена зарядки (подключить в `SystemFlightView`, если ещё нет) |
| `flight_autonav` | `N` | Toggle (подключить в `SystemFlightView`, если ещё нет) |
| `flight_target_next` | `T` | `flight_target_prev` — резерв (например, `Shift+T`), по умолчанию не назначен |
| `flight_land` | `F` | |
| `flight_dock` | `G` | |
| `flight_market` | `M` | Только в доке (или на поверхности в доке) |
| `flight_board` | `L` | Только в доке |
| `flight_refuel` | `R` | Всегда шлёт команду, ядро отвечает уведомлением |
| `map_toggle` | `Tab` | Вне посадки |
| `flight_computer` | `C` | |
| `flight_guide` / `guide_toggle` | `H`, `F1` | В полёте и меню |
| `palette_open` | `` ` ``/`Ё` (нажать) или удержание `Tab` 0.35 с | Новое; не конфликтует с картой (tap `Tab`) |
| `mission_abandon` | `X` | На доске контрактов (Phase 3: удержание 0.6 с) |
| `market_buy` / `market_sell` | `B` / `N` | На рынке |
| `dialogue_choice_1..4` | `1–4`, `KP 1–4` | В диалоге |
| `computer_load_1..4` | `1–4` | В ПК |
| `computer_run` / `computer_stop` | `R` / `S` | В ПК |
| `guide_back_to_list` | `←`, `Backspace` | В статье путеводителя |
| `move_forward/back/left/right` | `W/S/A/D`, `↑/↓/←/→` | На станции |
| `jump` | `Space` | На станции |
| `sprint` | `Shift` (удержание) | На станции |
| `look_*` | Мышь | На станции (захват) и в полёте (импульс) |
| `ui_recapture_mouse` | ЛКМ | Когда ожидается захват, а мышь свободна |
| `ui_pause` в интро | `Esc` = skip/cancel; `Enter/Space/D/→/ЛКМ` = advance | Семантика интро сохраняется |

#### Xbox (XInput / Xbox Series / Xbox One)

| Действие | Привязка | Примечание |
|---|---|---|
| `flight_pitch_up/down` | `LS` вверх/вниз | С мёртвой зоной и экспонентой |
| `flight_yaw_left/right` | `LS` влево/вправо | |
| `flight_roll_left/right` | `RS` влево/вправо; дубль: `LB`/`RB` | Цифровой дубль для любителей бамперов |
| `flight_thrust_forward/back` | `RT` / `LT` | Аналоговая цель −1…+1 |
| `flight_supercruise` | `X` (запад) | Toggle |
| `flight_cascade` | `Y` (север) | Toggle/отмена зарядки |
| `flight_autonav` | `D←` | Toggle |
| `flight_target_next/prev` | `D↑` / `D↓` | Цикл цели вперёд/назад |
| `map_toggle` | `D→` (или `View` короткое нажатие) | |
| `palette_open` | `View/Back` (кнопка 4) | Колесо команд: рынок, доска, заправка, ПК, путеводитель, карта, автонавигация, «Каскадёр» (недоступные пункты серые с причиной) |
| `flight_land` / `flight_dock` | `A` — контекстное (`flight_context`) | Приоритет: взлёт (если `Landed`) → посадка (если цель/коридор) → стыковка (если в зоне); если ничего не доступно — ничего/подсказка; `F`/`G` на клавиатуре остаются раздельными |
| `ui_back` / `ui_pause` | `B` / `Start` | В панелях — закрыть; на корне полёта/станции — выход в меню (Phase 3: удержание 0.6 с) |
| `ui_confirm` / `ui_interact` | `A` | В панелях — подтвердить; в хабе — взаимодействовать при промпте, иначе прыжок (`jump`) |
| `move_*` (станция) | `LS` | `Input.GetVector` |
| `look_*` (станция) | `RS` | Yaw/pitch |
| `jump` | `A` (если нет промпта взаимодействия) | |
| `sprint` | `LB` (удержание) или клик `LS` | Альтернатива |
| `guide_toggle` (меню/хаб) | `Y` (в меню/хабе) / `View` (в хабе) | В полёте `Y` = «Каскадёр»; путеводитель — через колесо |
| Панели: списки | `D↑↓←→` или `LS` | С автоповтором |
| `ui_page_up/down` | `LT` / `RT` | Путеводитель, длинные списки |
| `ui_tab_prev/next` | `LB` / `RB` | Колонки гида, прошивки ПК, вкладки настроек |
| Диалог: выбор/далее/назад | `D↑↓` + `A` / `B` | |
| Доска: принять / расторгнуть / закрыть | `A` / удержание `X` / `B` | Подпись «Удерживайте X — расторгнуть» |
| Рынок: купить / продать / выйти | `A` / `X` / `B` | |
| Карта: выбор / цель / закрыть | `D`/`LS` / `A` / `B` | |
| ПК: прошивка / загрузить / пуск / стоп / выход | `LB/RB` (или `D←→`) / `A` / `X` / `Y` / `B` | На экране — подсказки под геймпад |
| Путеводитель: навигация / открыть / назад / закрыть | `D`/`LS`, `LB/RB`, `LT/RT` / `A` / `B` (в статье — к списку) / `B` (в списке) | |
| «Полётный лист»: ещё рейс / в меню | `A` / `B` (удержание) | |
| Интро | `A`/`Start` — advance; `B` — skip/cancel | Как сейчас |
| Настройки | `D`/`LS` — фокус, `←→` — значение, `A` — переключить, `B` — закрыть, `LB/RB` — вкладки | Phase 3 |
| Главное меню | `D`/`LS` — фокус, `A` — выбрать, `B` — назад, `Y` — путеводитель | |

#### PlayStation (DualShock 4 / DualSense; позиции кнопок = Xbox A/B/X/Y)

| Действие | Привязка (PS-глифы) | Соответствие Xbox |
|---|---|---|
| `ui_confirm` / `ui_interact` | `✕` (Cross) | `A` |
| `ui_back` / `ui_pause` | `○` (Circle) / `Options` | `B` / `Start` |
| `flight_supercruise` | `□` (Square) | `X` |
| `flight_cascade` | `△` (Triangle) | `Y` |
| `flight_roll_left/right` | `RS` + дубль `L1`/`R1` | `RS` + `LB`/`RB` |
| `flight_thrust_forward/back` | `R2` / `L2` | `RT` / `LT` |
| `palette_open` | `Create/Share` (кнопка 4) или касание тачпада | `View/Back` |
| `map_toggle` | `D→` (или `Create` коротко) | `D→` / `View` |
| `flight_autonav` | `D←` | `D←` |
| `flight_target_next/prev` | `D↑` / `D↓` | `D↑` / `D↓` |
| `sprint` | `L1` (удержание) или `L3` | `LB` / `LS click` |
| `ui_tab_prev/next`, `ui_page_*` | `L1/R1`, `L2/R2` | `LB/RB`, `LT/RT` |
| Доска/рынок/карта/ПК/гид/сводка/меню | те же позиции: `✕` — подтвердить/принять/купить/загрузить, `□` — расторгнуть (удержание)/продать/пуск, `△` — стоп, `○` — назад, `Options` — пауза/меню, `Create` — колесо/путеводитель | |
| Глифы | `✕ ○ □ △ L1 R1 L2 R2 L3 R3 Create Options D-pad`; если в шрифте нет символов — автоматический ASCII-fallback `[A] [B] [X] [Y] [L1] [R1] …` (позиционная мнемоника) | |

---

## 4. UX-упрощение и обучаемость

### 4.1. Единая грамматика

| Смысл | Клавиатура | Геймпад |
|---|---|---|
| Подтвердить / взаимодействовать | `Enter` (`E` в хабе/диалоге; `F`/`G` в полёте) | `A` |
| Назад / закрыть / отмена | `Esc` | `B` |
| Пауза / выход на корне | `Esc` | `Start` (удержание) |
| Основное управление | `WASD` (полёт: тангаж/крен; станция: ходьба) | `LS` (полёт: тангаж/рыскание; станция: ходьба) |
| Второе управление | Мышь (полёт — импульс, станция — обзор) | `RS` (полёт: крен; станция: обзор) |
| «Газ» | `Shift`/`Ctrl` | `RT`/`LT` |
| Второстепенные экраны (рынок/доска/ПК/заправка/гид) | Прямые клавиши `M/L/C/R/H` | Колесо команд (`View`/`Create`) |
| Списки | `↑↓←→` / `WASD` | `D-pad` / `LS` |

Правило: **на геймпаде нет «буквенных» действий** — только позиционные кнопки и контекстные подписи; на клавиатуре прямые клавиши остаются как быстрый путь.

### 4.2. Контекстный промпт и подсказки по контекстам (два уровня)

- **Уровень 1 (всегда на экране, коротко):** одна строка `HintLine` под текущий контекст и последнее устройство. Примеры:
  - Полёт (KB): «`W/S` `A/D` `Q/E` · `Shift/Ctrl` тяга · `X` суперкруиз · `T` цель · `F/G` посадка/стыковка · `Tab` карта · `H` путеводитель · `Esc` меню» — сократить до 2 строк, второстепенное — в колесо/подсказку по ситуации.
  - Полёт (Xbox): «`[LS]` штурвал · `[RT]/[LT]` тяга · `[X]` суперкруиз · `[Y]` Каскадёр · `[A]` посадка/стыковка · `[D→]` карта · `[View]` команды».
  - Станция (Xbox): «`[LS]` идти · `[RS]` смотреть · `[A]` взаимодействовать/прыжок · `[LB]` бег · `[B]` меню».
  - Панель: своя строка в футере, строится из действий панели (`ui_confirm`, `ui_back`, семантика).
- **Уровень 2 (по запросу):** Путеводитель (статья «Управление и геймпад», обновлённые статьи по полёту/станции/панелям) и вкладка «Управление» в настройках (полные таблицы + схема раскладки).
- **Контекстные промпты у цели:** в полёте HUD уже показывает подсказки (`F — посадка`, `G — стыковка`, `L — доска`, `M — рынок`, `R — заправить`); привести их к `PromptFormatter` и добавить геймпад-эквиваленты (`[A] посадка`, `[View] рынок` и т.п.). На станции промпт `[E] …` → `[A] …` (геймпад) / `[E] …` (клавиатура).
- **Интро/хаб/меню:** подсказки тоже через форматтер (`[Enter / D / клик]` → `[A]` на геймпаде).

### 4.3. Колесо/палитра команд

- **Зачем:** разгрузить геймпад (и клавиатуру) от 5–8 прямых клавиш второстепенных экранов, не убирая их.
- **Вызов:** геймпад — `View/Back` (Xbox) / `Create` (PS) в полёте; клавиатура — `` ` ``/`Ё` или удержание `Tab` 0.35 с (tap `Tab` по-прежнему открывает карту). В меню/хабе `View`/`Y` — путеводитель (без колеса).
- **Формат:** при 640×480 радиальное колесо из 8 секторов читается плохо; рекомендуется **список-палитра** (вертикальный/сетка 2×4) с заголовком «КОМАНДЫ КОРАБЛЯ», навигация `D-pad/LS`, `A` — выполнить, `B` — закрыть. Если владелец хочет именно радиал — `PaletteModel.AngleToIndex` уже чистый и тестируемый; отрисовка секторов — `_Draw` (без ассетов).
- **Пункты (полёт):** Карта системы (`Tab`), Бортовой ПК (`C`), Рынок (`M`, только в доке/на поверхности в доке), Доска контрактов (`L`, только в доке), Заправка (`R`, всегда — ядро ответит уведомлением), Путеводитель (`H/F1`), Автонавигация (`N`, вкл/выкл), «Каскадёр» (`J`, вкл/отмена), Посадка/взлёт (`F`), Стыковка (`G`). Недоступные пункты показываются серым с причиной («только в доке», «в посадке недоступно»), но не скрываются — так игрок учит систему.
- **Станция (опционально):** Путеводитель, «В меню» — если решим не вешать на `View`.

### 4.4. Настройки и страница «Управление»

В `SettingsPanel` (сейчас две колонки «ЗВУК» и «ИНТЕРФЕЙС И ВИД», 600×330) добавить вкладку/секцию **«УПРАВЛЕНИЕ»** (Phase 3): переключатель вкладок `LB/RB` на геймпаде, `Tab/Shift+Tab`/клик — на клавиатуре; вкладка рисуется существующими `Control`-элементами (ползунки/переключатели) + read-only таблица привязок (процедурный `_Draw`, без внешних ассетов).

| Настройка | Тип | По умолчанию | Диапазон / значения | Ключ JSON (`controls.*`) |
|---|---|---|---|---|
| Раскладка подсказок | выбор | Авто | Авто / Клавиатура / Xbox / PlayStation | `hintLayout` |
| Чувствительность мыши (полёт) | ползунок | 1.00 | 0.5…2.0 | `mouseSensitivity` |
| Чувствительность стика (полёт) | ползунок | 1.00 | 0.5…2.0 | `stickSensitivity` |
| Мёртвая зона стика | ползунок | 0.10 | 0.00…0.35 | `stickDeadzone` |
| Экспонента стика | ползунок | 1.60 | 1.0…3.0 | `stickExponent` |
| Чувствительность обзора (станция) | ползунок | 1.00 | 0.5…2.0 | `lookSensitivity` |
| Инверсия тангажа (полёт) | переключатель | выкл | — | `invertFlightY` |
| Инверсия обзора (станция) | переключатель | выкл | — | `invertLookY` |
| Вибрация геймпада | переключатель | вкл | — | `vibration` |
| Подтверждение удержанием (расторжение/выход) | переключатель | вкл (геймпад) / опция для клавиатуры | — | `holdToConfirm` |
| Показывать строку подсказок | переключатель | вкл | — | `showHints` |
| Схема стиков полёта | выбор | Тангаж/рыскание + крен на RS | Тангаж/рыскание / Тангаж/крен (Phase 4) | `flightStickLayout` |
| Переопределения привязок | словарь | пусто | Phase 4 UI | `bindings` |

- **Персистентность.** `ControlsSettings` — вложенное свойство `GameSettings.Controls` (`src/Core/Audio/GameSettings.cs`): `Clone()` копирует, `Normalize()` клампит NaN/∞ и диапазоны; `ToJson/TryFromJson` уже дают camelCase и обратную совместимость (старый `settings.json` без `controls` → дефолты). `SettingsStore` менять не нужно (он уже сохраняет `GameSettings` с дебаунсом 0.35 с и атомарной записью). Изменения применяются вживую через `ControlsAutoload` (читает `SettingsStore.Current.Controls`).
- **Таблица привязок и схема.** Read-only список действий по группам для текущего устройства + компактная текстовая схема геймпада (нарисованная `_Draw`: контур пада, подписи кнопок) + кнопка «Сбросить управление к значениям по умолчанию» (сбрасывает только `controls.*`, не звук/видео).
- **Путеводитель.** Новая статья «Управление и геймпад: одна грамматика» в разделе «Смена и полёт» + обновить `flight-controls`, `station-free-roam`, `mission-board-l`, `market-cargo-refuel` (добавить геймпад-колонки и исправить устаревшие числа); `GuideCatalogTests` обновить вместе с контентом.

### 4.5. Шпаргалка игрока (для README / печатной страницы)

#### Полёт

| Действие | Клавиатура + мышь | Xbox | PlayStation |
|---|---|---|---|
| Тангаж / рыскание | `W/S`, `Q/E` или мышь | `LS` | `LS` |
| Крен | `A/D` или `←/→` | `RS ←→` / `LB RB` | `RS ←→` / `L1 R1` |
| Тяга вперёд / назад | `Shift`/`Space` · `Ctrl` | `RT` · `LT` | `R2` · `L2` |
| Суперкруиз | `X` | `X` | `□` |
| «Каскадёр» | `J` | `Y` | `△` |
| Автонавигация | `N` | `D←` | `D←` |
| Цель: следующая / предыдущая | `T` | `D↑` / `D↓` | `D↑` / `D↓` |
| Посадка / взлёт, стыковка | `F`, `G` | `A` (контекст) | `✕` (контекст) |
| Карта системы | `Tab` | `D→` | `D→` |
| Рынок / доска / заправка / ПК / путеводитель | `M` / `L` / `R` / `C` / `H`·`F1` | `View` — колесо команд | `Create` — колесо команд |
| Меню / назад | `Esc` | `B` / `Start` (удержание) | `○` / `Options` (удержание) |

#### Станция

| Действие | Клавиатура + мышь | Xbox | PlayStation |
|---|---|---|---|
| Идти / смотреть | `WASD` / мышь | `LS` / `RS` | `LS` / `RS` |
| Бег | `Shift` | `LB` (удержание) | `L1` (удержание) |
| Прыжок | `Space` | `A` (вне промпта) | `✕` (вне промпта) |
| Взаимодействовать | `E` / `Enter` | `A` (у промпта) | `✕` (у промпта) |
| Назад / меню | `Esc` | `B` / `Start` (удержание) | `○` / `Options` (удержание) |
| Путеводитель | `H` / `F1` | `View` | `Create` |

#### Панели

| Панель | Клавиатура | Xbox | PlayStation |
|---|---|---|---|
| Диалог | `W/S`/`↑↓`, `Enter`/`Space`/`E`, `1–4`, `Esc` | `D`/`LS`, `A`, `B` | `D`/`LS`, `✕`, `○` |
| Доска контрактов | `W/S`/`↑↓`, `Enter` — принять, `X` — расторгнуть, `Esc`/`L` | `D`/`LS`, `A`, удержание `X`, `B` | `D`/`LS`, `✕`, удержание `□`, `○` |
| Рынок | `W/S`/`↑↓`, `B` — купить, `N` — продать, `M`/`Esc` | `D`/`LS`, `A` — купить, `X` — продать, `B` | `D`/`LS`, `✕`, `□`, `○` |
| Карта | `WASD`/`↑↓←→`, `Enter`/`T`/`Space` — цель, `Tab`/`Esc` | `D`/`LS`, `A`, `B` | `D`/`LS`, `✕`, `○` |
| ПК | `1–4`, `R` — пуск, `S` — стоп, `C`/`Esc` | `LB/RB`, `A` — загрузить, `X` — пуск, `Y` — стоп, `B` | `L1/R1`, `✕`, `□`, `△`, `○` |
| Путеводитель | `↑↓←→`/`WASD`, `Tab`, `PageUp/PageDown`, `Enter`, `←`/`Backspace`, `H`/`F1`/`Esc` | `D`/`LS`, `LB/RB`, `LT/RT`, `A`, `B` | `D`/`LS`, `L1/R1`, `L2/R2`, `✕`, `○` |
| «Полётный лист» | `Enter` — ещё рейс, `Esc` — в меню | `A`, `B` (удержание) | `✕`, `○` (удержание) |
| Меню / настройки | `↑↓`/`Tab`, `Enter`, `←→`, `Esc` | `D`/`LS`, `A`, `B`, `LB/RB` — вкладки | `D`/`LS`, `✕`, `○`, `L1/R1` |

---

## 5. План внедрения

### 5.1. Новые файлы

| Файл | Назначение | Фаза |
|---|---|---|
| `src/Core/Input/InputAction.cs` | Enum канонических действий + `ToActionName()` (snake_case). | 1 |
| `src/Core/Input/InputContext.cs` | Enum контекстов (`Transition, Menu, MenuModal, Intro, StationRoam, StationModal, StationLaunch, Flight, FlightLanding, FlightModal, Summary`) + `InputDeviceKind`. | 1 |
| `src/Core/Input/Binding.cs` | `Binding` (Device, Code, Direction, AxisDeadzone, Label), `BindingDevice`. | 1 |
| `src/Core/Input/BindingTable.cs` | Дефолтные таблицы KB+M / Xbox / PS; `Resolve(action, settings)`; `ActionDeadzone`; `FindConflict`; `Validate()` (полнота/дубли/зарезервированные действия). | 1 (KB), 2 (pad) |
| `src/Core/Input/ContextResolver.cs` | Стек контекстов (push/pop/replace, защита от неверного pop), `AllowedActions(ctx)`, `MouseModeFor(ctx)` (свой enum `PointerMode { Visible, Captured }`, без Godot), правила «эхо-гейта». | 1 |
| `src/Core/Input/FlightInputMath.cs` | Смешивание клавиш/осей, мёртвые зоны/экспонента через `ControlCurves`, `ThrustTarget`, `Combine`, `ApplyDeadzone`; чистая математика. | 1 (keyboard), 2 (pad) |
| `src/Core/Input/HoldTracker.cs` | Учёт удержания (`Advance(delta, pressed) → 0..1`, сброс). | 1 (ядро), 3 (UI) |
| `src/Core/Input/PromptFormatter.cs` | Глифы/подписи действий под устройство/раскладку/контекст; строки подсказок; fallback ASCII. | 1 (KB), 2 (pad) |
| `src/Core/Input/PaletteModel.cs` | Пункты колеса команд по контексту/снимку (доступность + причина). | 2 |
| `src/Core/Input/ControlsSettings.cs` | Настройки управления (таблица §4.4), `Normalize`, `Clone`, `Reset`. | 1 |
| `src/UI/Input/ControlsAutoload.cs` + `ControlsAutoload.tscn` | Autoload `Controls`: регистрация `InputMap`, наблюдение за устройством/подключением, доступ к `InputRouter`/`InputModeService`. | 1 |
| `src/UI/Input/InputBindings.cs` | Конвертер `Binding` → `InputEvent*` (Key через `PhysicalKeycode`), регистрация/перерегистрация действий. | 1 |
| `src/UI/Input/InputModeService.cs` | Стек контекстов на Godot-стороне + единственный владелец `Input.MouseMode` (headless-safe), `Push/Pop/Replace`, события. | 1 |
| `src/UI/Input/InputRouter.cs` | `Pressed/PressedOnce/Consume/RequireRelease/HeldFor/Axis/MoveVector`, автоповтор списков, кэш фронтов, `LastDevice`, `Prompt/HintLine`, обработчики действий верхнего контекста. | 1 |
| `src/UI/Input/GamepadLayouts.cs` | Определение раскладки по `Input.GetJoyName`, таблицы глифов, вибрация (Phase 3). | 2 |
| `src/UI/Input/PalettePanel.cs` | Колесо/список команд (`_Draw`, без ассетов), навигация действиями. | 2 |
| `src/UI/Input/ControlsTab.cs` | Вкладка «Управление» в `SettingsPanel` (ползунки/переключатели, read-only таблица, схема). | 3 |
| `src/Core/Input/RebindService.cs` (или в `BindingTable`) | Поиск конфликтов и применение override'ов (чистая часть будущего UI). | 4 |
| `tests/UnitTests/InputControlsTests.cs` (+ при желании `InputPromptTests.cs`, `ControlsSettingsTests.cs`) | Unit-тесты чистых частей (см. §5.4). | 1–4 |
| `docs/controls-gamepad-plan.md` | Этот документ. | — |

### 5.2. Изменяемые файлы

| Файл | Изменения | Фаза |
|---|---|---|
| `project.godot` | Autoload `Controls` (+ при необходимости `input_devices/...`/окружение не требуется). Секция `[input]` не добавляется. | 1 |
| `src/Core/Audio/GameSettings.cs` | Свойство `ControlsSettings Controls { get; set; } = new();`; `Clone()`, `Normalize()`; обратная совместимость JSON. | 1 |
| `src/UI/Menus/SettingsPanel.cs` | Вкладка «Управление» (`ControlsTab`), переключение вкладок `LB/RB`/`Tab`, применение настроек, сброс; `ui_cancel` оставить. | 3 |
| `src/UI/Menus/MainMenu.cs` | `guide_toggle` через роутер (клавиатура + геймпад `Y`), обработка `GuidePanel` действиями, проверка фокуса с D-pad/стиком. | 1–2 |
| `src/UI/Guide/GuidePanel.cs` | `HandleAction(InputAction)` (основной API); `HandleKey(Key)` — обёртка через `UiKeyMap`; подсказки через `PromptFormatter`. | 1–2 |
| `src/Gameplay/Ship/SystemFlightView.cs` | **После стабилизации правок другого агента.** Замена `PressedOnce(Key)`/`Input.IsKeyPressed`/`Input.MouseMode` на `Controls.*` и `InputModeService.Push/Pop`; полётные оси через `FlightInputMath`; `N`/`J` (если ещё не подключены); действия панелей через `HandleAction`; единая строка подсказки `HintLine`; удержание для `mission_abandon`/выхода (Phase 3); колесо команд (Phase 2). | 1–3 |
| `src/Gameplay/Ship/MarketPanel.cs`, `MissionPanel.cs`, `SystemMapOverlay.cs`, `ComputerPanel.cs`, `src/UI/Gameplay/RunSummaryPanel.cs`, `RunHudOverlay.cs` | Убрать зашитые строки подсказок → `PromptFormatter`/`Controls.Prompt`; у `SystemMapOverlay` добавить выбор станции (`-2`); у `MarketPanel` — «W/S» в подсказке; в `ComputerPanel` — подсказки под устройство. | 1–2 |
| `src/Gameplay/Station/StationHubView.cs` + `.Player.cs` | `_Input`/`_keysDown` → действия роутера (`move_*`, `jump`, `sprint`, `look_*`, `ui_interact`, `ui_back`, `guide_toggle`); контекстный `A`; свой `_mouseCaptured`/`ApplyMouseMode` убрать → `InputModeService`; `ControlsHint` → `HintLine`; промпт `[E]` → `PromptFormatter` (`HubInteractable.Prompt` получает глиф). | 1–2 |
| `src/UI/Gameplay/Hub/StationDialoguePanel.cs`, `StationMissionBoardPanel.cs` | `HandleAction(InputAction)`; `HandleKey(Key)` как обёртка; меню-повтор для геймпада; расторжение контракта в хабе (если решено — `mission_abandon` с удержанием). | 1–2 |
| `src/Gameplay/Intro/StationIntroView.cs` | Joypad-ветки и клавиатуру провести через `ui_confirm/ui_back/ui_pause`; подсказки — `PromptFormatter`; сохранить `InputGuardSeconds`/поглощение ввода. | 1–2 |
| `src/Gameplay/Universe/StarSystemView.cs` | Либо перевести легаси-ввод на роутер (действия `ui_back`, `ui_prev/next`, `ui_zoom_*`, `ui_time_*`), либо явно пометить `// TODO: [TECH]` и не трогать в фазах 1–3 (согласовать). | 1/4 |
| `src/Core/Guide/GuideContent.cs` | Новая статья «Управление и геймпад…»; обновить статьи с клавишами и устаревшими числами (заправка 3 кр./ед., 66 статей и т.д. — согласовать с владельцем, чтобы не дублировать чужие правки). | 3 |
| `tests/UnitTests/GuideCatalogTests.cs`, `AudioSettingsTests.cs` (при изменении `GameSettings`) | Обновить ожидания под новые статьи/поля; новые тесты `ControlsSettings`. | 3 |
| `README.md`, `MEMORY.md` | Таблица управления (KB + геймпад), шпаргалка, changelog, известные проблемы/решения. | 3 |
| `docs/station-hub-world.md`, `docs/gameplay-m0-ui.md`, `docs/station-hud-npc-ui.md` (по желанию) | Синхронизировать подсказки/привязки (или сослаться на этот план и `README.md`). | 3 |

> `src/Core/Simulation/**`, `src/Core/Network/**`, `tests/**` (кроме новых тестов ввода/гида) и golden-регрессия не изменяются.

### 5.3. Фазы

#### Phase 1 — «Единый словарь и роутер» (клавиатура/мышь, нулевая регрессия поведения)

1. `src/Core/Input/**`: `InputAction`, `InputContext`, `BindingTable` (KB+M), `ContextResolver`, `FlightInputMath` (клавиатурная часть), `HoldTracker`, `PromptFormatter` (KB), `ControlsSettings`; тесты.
2. `src/UI/Input/**`: autoload `Controls` + `InputBindings` + `InputModeService` + `InputRouter`; зарегистрировать действия при старте; проверить, что `InputMap.ActionGetEvents` содержит `PhysicalKeycode` для букв.
3. `GameSettings.Controls` + `ControlsSettings` (JSON-совместимость, тесты).
4. Миграция по файлам (порядок — от простых к сложным, чтобы не конфликтовать с параллельным агентом): `GuidePanel` (+`MainMenu`), `StationDialoguePanel`, `StationMissionBoardPanel`, `StationHubView(.Player)`, `StationIntroView`, `SettingsPanel` (только `ui_*`/роутер), затем `SystemFlightView` (после того как его правки стабилизируются; сюда же `N`/`J`, если их ещё нет).
5. Убрать прямые `Input.MouseMode`, `Input.IsKeyPressed`, `_pressedLastFrame`, `_ignoreEscapeUntilRelease`, `_openedFrame` (заменить роутером); `HandleKey(Key)` оставить обёртками.
6. Проверки: `dotnet build DarkSpace.sln` (0 предупреждений), `dotnet test` (unit/integration зелёные), синтетические Movie Maker-сценарии на клавиатуре (меню → интро → полёт → все панели → доска/рынок/карта/ПК/гид → сводка), RU-раскладка, матрица мыши (таблица §1.4), grep-гейт: вне `src/UI/Input/**` нет `Input.MouseMode`, `Input.IsKeyPressed`, `InputEventKey` (кроме `StationIntroView`/легаси-обзора до их миграции).

**Критерий готовности Phase 1:** все прежние клавиши работают как раньше (включая удержания, toggle, `Esc`-закрытия, `Enter`-подтверждения, `E/Enter` в хабе, `W/S` в панелях, `X` на доске, `B/N` на рынке); ни одного изменения в Core/снимке/golden; сборка и тесты зелёные; подсказки на экране строятся через `PromptFormatter` и совпадают с реальными привязками; русская раскладка работает в полёте.

#### Phase 2 — «Геймпад: полёт, станция, панели»

1. `BindingTable`: Xbox-дефолты + PS-раскладка (глифы), триггеры/стики; `GamepadLayouts` (определение по имени, `DeviceChanged`).
2. `FlightInputMath`: аналоговые оси и триггеры; `InputRouter`: `Input.GetVector`, `JoyAxis` с `ControlCurves`, автоповтор `ui_*`, `HoldTracker` для удержаний.
3. `SystemFlightView`: `A`-контекст (`flight_context`), `LS/RS/LB/RB/RT/LT`, `D-pad`, `View` — колесо, `Start` — пауза; `PalettePanel` (+`PaletteModel`) с фильтрацией по снимку (док/посадка/посадочный коридор).
4. `StationHubView(.Player)`: `LS` ходьба, `RS` обзор, `A` контекст (промпт → взаимодействие, иначе прыжок), `LB` бег, `B`/`Start` назад, `View` путеводитель; `StationIntroView` — общие действия.
5. Панели: `MainMenu`/`SettingsPanel` — проверить `Control`-фокус с D-pad/стиком (при необходимости досыпать `ui_*`-события и `FocusNeighbor`); саморисованные панели — `HandleAction` + автоповтор + подсказки под геймпад; `ComputerPanel` — выбор прошивки `LB/RB`/`D←→` + `A`; `MarketPanel` — `A` купить / `X` продать; `GuidePanel` — `B` назад/закрыть, `LB/RB`, `LT/RT`.
6. Hot-plug: отключение пада → сброс ввода/нулевые команды/возврат подсказок клавиатуры; потеря фокуса окна → то же.
7. Проверки: headless-прогон с `Input.ParseInputEvent` (синтетические `JoypadButton`/`JoypadMotion`) по всему маршруту (меню → новая игра/интро → станция → взаимодействие/диалог/доска → полёт: оси/триггеры/суперкруиз/«Каскадёр»/автонавигация/цель/посадка/стыковка → все панели → сводка); Movie Maker-кадры с глифами Xbox/PS; ручная проверка на физическом паде (если есть у владельца).

**Критерий готовности Phase 2:** с одним геймпадом без клавиатуры проходится полный цикл «меню → интро/хаб → полёт → посадка/стыковка → рынок/доска → сводка»; клавиатурные сценарии Phase 1 не сломаны; на экране всегда видны подсказки под последнее устройство.

#### Phase 3 — «Настройки, подсказки, справка, защита от ошибок»

1. Вкладка «Управление» в `SettingsPanel` (`ControlsTab`): все настройки из §4.4, live-apply, сброс, read-only таблица привязок и схема геймпада; `SettingsStore`/`GameSettings` персистентность; unit-тесты round-trip/клампов/старых файлов.
2. Удержание подтверждения: `mission_abandon` (0.6 с, полоска прогресса), выход в меню с корня полёта/станции (геймпад `B`/`Start` — по умолчанию, клавиатура `Esc` — опция `HoldToConfirm`); визуальный индикатор.
3. Двухуровневые подсказки: короткая строка `HintLine` по контексту/устройству во всех сценах, контекстные промпты у целей; `showHints`; обновление `HubInteractable.Prompt` под глифы.
4. `GuideContent`: новая статья + правка старых (геймпад, колесо команд, исправление устаревших чисел); `GuideCatalogTests`; README/MEMORY.
5. Вибрация (опционально): события из §3.4, переключатель.
6. Проверки: unit-тесты настроек/подсказок/удержаний; Movie Maker-прогоны с разными настройками (чувствительность/мёртвая зона/инверсия/раскладка подсказок); ручной чек-лист на RDP с клавиатурой и (при наличии) физическим падом.

**Критерий готовности Phase 3:** любая привязка и глиф видны игроку в настройках и путеводителе; настройки сохраняются и применяются без перезапуска; случайно расторгнуть контракт/выйти в меню с геймпада нельзя; подсказки на 100% совпадают с фактическими привязками.

#### Phase 4 — «Переназначение и тонкая настройка» (nice-to-have)

1. UI переназначения: выбор действия → захват события → override в `ControlsSettings.Bindings` → проверка конфликтов (`BindingTable.FindConflict` в рамках контекста/устройства) → перестройка `InputMap`; сброс к дефолтам; несколько привязок на действие.
2. Альтернативные схемы стиков (`PitchYaw` / `PitchRoll`), калибровка мёртвых зон (тестовый экран с осями), ручной выбор раскладки глифов.
3. Матрица контроллеров: Xbox (XInput), DualSense, DualShock 4, Nintendo Pro, generic XInput; заметки по SDL-маппингу; проверка триггеров на каждой платформе.
4. Проверки: unit-тесты конфликтов/override'ов/сериализации; ручной прогон переназначения и полного цикла на каждом контроллере.

### 5.4. Что тестируется unit-тестами (чистые части)

| Модуль | Проверки |
|---|---|
| `BindingTable` | Для каждого `InputAction` есть привязка KB+M (и Xbox/PS для pad-действий); нет дублей внутри одного контекста/устройства; все буквенные клавиши привязаны с физическим кодом (флаг `IsPhysical`); зарезервированные действия (`flight_boost`) помечены; `Validate()` чист; `Resolve` применяет override и не ломает дефолты |
| `ContextResolver` | Push/Pop/Replace, вершина, `AllowedActions`, `MouseModeFor`: полёт/станция → Captured; все модальные/меню/сводка → Visible; неверный Pop игнорируется/логируется; `Transition` блокирует всё |
| `PromptFormatter` | Для каждого действия/устройства/раскладки — непустая подпись; Xbox/PS-токены; fallback ASCII; строки подсказок собираются из действий и не содержат «чужих» клавиш (например, в геймпад-строке нет `W/S`); длина строки ≤ лимита HUD (проверка по константе) |
| `FlightInputMath` | Клавиши дают ровно ±1 как раньше; триггеры дают аналог; сумма клампится; мёртвая зона/экспонента через `ControlCurves` (0 в зоне, ±1 на краю, монотонность); цель тяги клампится; инверсия Y; `ThrottleTarget` с клавиатурой не изменился |
| `HoldTracker` | Накопление/сброс/порог, независимость от FPS (по `delta`), повтор после срабатывания |
| `ControlsSettings` | Дефолты; клампы NaN/∞/вне диапазона; JSON round-trip (camelCase, инвариантная культура); старый JSON без `controls` → дефолты; битый JSON → `false` + дефолты; `Clone`/`Reset` |
| `PaletteModel` | Состав пунктов по контексту; доступность по снимку (док/посадка/корабль уничтожен); причина отказа; `AngleToIndex` (если радиал) |
| `UiKeyMap` | Каждая легаси-клавиша из старого кода (`W,S,A,D,Q,E,↑↓←→,Shift,Space,Ctrl,X,J,N,T,F,G,L,R,M,C,H,F1,Tab,Enter,1-4,B,Esc,Backspace,PageUp,PageDown`) маппится в ожидаемое действие в своём контексте — гарантия нулевой регрессии Phase 1 |
| `GameSettings` (расширение) | Старые тесты `AudioSettingsTests` проходят; новые поля не ломают равенство/round-trip |

### 5.5. Проверка на RDP/headless (без физического пада)

- **Сборка/тесты:** `dotnet build DarkSpace.sln` — 0 предупреждений; `dotnet test tests/UnitTests/UnitTests.csproj` и `IntegrationTests` — зелёные; `git diff --check`.
- **Headless-синтетика:** временный стенд (вне репозитория/удаляется после проверки) с `Input.ParseInputEvent`:
  - клавиатура: `InputEventKey { PhysicalKeycode = Key.W, Pressed = true }` (и вариант с `Keycode = Key.Cyrillic…` для проверки RU-раскладки);
  - геймпад: `InputEventJoypadButton { ButtonIndex = JoyButton.A/B/X/Y, Pressed = true, Device = 0 }`, `InputEventJoypadMotion { Axis = JoyAxis.LeftX, AxisValue = 0.8f, Device = 0 }`, `TriggerRight`, `DpadRight`, `Start`, `Back`;
  - экранные проверки: смена контекстов/мыши, отсутствие двойных срабатываний (эхо), синтетический маршрут Phase 2.
  - Caveat: если `Input.ParseInputEvent` не обновляет `Input.GetJoyAxis`/`GetVector` для синтетики без устройства — использовать событийный трекинг осей в `InputRouter` (он и так полезен) и зафиксировать это в тесте.
- **Movie Maker (RDP, `gl_compatibility`/ANGLE, 640×480/1280×960, `--fixed-fps 30`):** сценарии Phase 1 (регрессия клавиатуры), Phase 2 (глифы Xbox/PS в подсказках, колесо команд, панели), Phase 3 (вкладка «Управление», удержание с полоской). Осмотр ключевых кадров (контактный лист) — как в существующих отчётах.
- **Ручной чек-лист (RDP, клавиатура):** меню (стрелки/Enter/H/Esc/мышь), настройки (все контролы, Esc), интро (Enter/D/клик/Esc), полёт (все оси, мышь, Shift/Ctrl, X/J/N/T/F/G/L/R/M/Tab/C/H/Esc), все панели (включая `X` на доске, `B/N` на рынке, `1-4/R/S` в ПК), хаб (WASD/Shift/Space/E/Enter/Esc/ЛКМ-перезахват, диалог, доска), RU-раскладка, alt-tab (фокус).
- **Физический геймпад:** в текущем окружении (RDP) может отсутствовать; проверить на машине владельца (Xbox/PS) по чек-листу Phase 2–3; в CI — только headless-синтетика.

### 5.6. Риски и что НЕ делать

| Риск | Митигация |
|---|---|
| Регрессия клавиатуры при переписывании ввода | Phase 1 — только маршрутизация; `UiKeyMap`-тест на все легаси-клавиши; `HandleKey(Key)`-обёртки; Movie Maker-прогоны до/после; переносить `SystemFlightView` после правок другого агента |
| Двойная обработка (GUI + роутер): `Enter`/`Esc` нажимают кнопку под панелью или закрывают два слоя | `SetInputAsHandled` при потреблении; `Consume`/`RequireRelease` на границах контекста; `Control`-экраны и роутер используют одни и те же `ui_confirm`/`ui_back`; панели поверх меню только при закрытых нижних слоях |
| Эхо удержанной клавиши/кнопки при открытии панели | `RequireRelease` для `ui_confirm/ui_back/ui_interact/flight_context` при Push/Pop; убрать локальные костыли только после покрытия тестами |
| Мышь мигает/теряет захват | Единственный владелец — `InputModeService`; режим выводится из стека; headless-guard; alt-tab: перезахват по ЛКМ/кнопке; при потере фокуса — отпустить управление |
| Триггеры на разных драйверах | Привязка к оси с `Direction=+1`, нормализация `max(0, v)`, порог-константа, тест на реальном паде; fallback — `RB/LB` как тяга (переназначаемо в Phase 4) |
| Радиальное колесо нечитаемо на 640×480 | По умолчанию — список/сетка-палитра; радиал — опция/после визуальной проверки |
| Случайное расторжение контракта/выход в меню | Удержание 0.6 с с полоской; `Start`/`B` на корне — только удержание (геймпад); `Esc` на клавиатуре — опция |
| Устаревшие тесты/доки после изменения привязок | Обновлять `GuideContent` + `GuideCatalogTests` + README + MEMORY в той же фазе; подсказки — только из `PromptFormatter` |
| Scope creep (переназначение, вибрация, калибровка) | Строгие фазы: Phase 1–2 — минимум; Phase 4 — nice-to-have; не начинать с UI переназначения |

**Чего НЕ делать:**
- Не начинать с полноценного UI переназначения (Phase 4) — сначала словарь, роутер и паритет.
- Не вводить зависимость от Steam Input / внешних драйверов/утилит; только Godot `Input`/SDL-база.
- Не менять `Core`-команды, тики, снимок и golden ради удобства ввода; ввод — представление.
- Не переписывать саморисованные панели 640×480 на `Control`-деревья ради фокуса — это большой риск вёрстки без выгоды; хватит действий роутера.
- Не удалять легаси-клавиши и не менять их смысл в Phase 1 (включая `W/S` в панелях, `E/Enter` в хабе, `Esc`-toggle).
- Не оставлять `Input.MouseMode`, `Input.IsKeyPressed`, `InputEventKey`-разборы в игровых сценах после Phase 2 — только в `src/UI/Input/**` (и до миграции — в легаси-обзоре).
- Не хардкодить строки подсказок с буквами клавиш в панелях/HUD — только `PromptFormatter`.
- Не привязывать буквенные клавиши через `Keycode` (ломается на RU-раскладке) — только `PhysicalKeycode`.
- Не делать «магических» чисел: мёртвые зоны, экспоненты, тайминги удержания/повтора — именованные константы в `ControlsSettings`/`BindingTable`/`InputRouter`.
- Не использовать `Console.WriteLine` в продакшн-коде (только `Log.Info/Warning`).
- Не тащить Godot-типы в `src/Core/Input/**` (никаких `Key`, `JoyButton`, `Vector2` Godot — только свои enum/числа/структуры; `Vector2D` из `Core.Data` при необходимости).

---

## 6. Открытые вопросы владельцу

1. **Стики в полёте.** Рекомендуется: `LS` — тангаж/рыскание, `RS ←→` — крен, `LB/RB` — дубль крена. Альтернатива (Elite-стиль): `LS` — тангаж/крен, `RS ←→` — рыскание (тогда `RS` вверх/вниз свободен под обзор/тягу). Какой вариант ставим по умолчанию?
2. **Триггеры тяги.** `RT` — вперёд, `LT` — назад/торможение, аналоговая цель (клавиатура остаётся ±1). Ок? Или нужна отдельная кнопка «сброс тяги в 0»?
3. **Колесо команд.** Устраивает «`View`/`Create` — список-палитра команд» на геймпаде и «`` ` ``/`Ё` или удержание `Tab` 0.35 с» на клавиатуре? Или хотим именно радиальное колесо (риск нечитаемости на 640×480)? Какие пункты обязательны (рынок, доска, заправка, ПК, путеводитель, карта, автонавигация, «Каскадёр», посадка, стыковка)?
4. **Защита от случайного выхода/расторжения.** Вводим удержание 0.6 с: для расторжения контракта — везде; для выхода в меню с корня — на геймпаде по умолчанию, на клавиатуре `Esc` — как опция (по умолчанию вкл или выкл)? Сейчас `Esc` в полёте выкидывает в меню мгновенно.
5. **`A` в полёте.** Одно контекстное действие (взлёт → посадка → стыковка по приоритету) или `A` только посадка/взлёт, а стыковка — в колесе? `B` в корне полёта — выход в меню (удержание) или открытие колеса?
6. **Станция.** `A` = взаимодействие при промпте, иначе прыжок — ок? Или `X` = прыжок, `A` — только взаимодействие? Бег — `LB` (удержание) или клик `LS`?
7. **Карта системы и станция.** Добавить станцию (`-2`) в перебор тел на карте, чтобы можно было назначить её целью для автонавигации/«Каскадёра»? Сейчас с карты доступны только планеты.
8. **Легаси-клавиши.** Все текущие клавиши сохраняем без изменений? Добавить ли `Shift+T` (предыдущая цель) и `` ` `` (колесо команд) или ограничиться удержанием `Tab`?
9. **Настройки.** Отдельная вкладка «Управление» в `SettingsPanel` (переключение `LB/RB`/`Tab`) — ок? Нужны ли ползунки чувствительности/мёртвой зоны уже в Phase 3 или достаточно раскладки подсказок, инверсии, вибрации и «показывать подсказки»?
10. **Геймпад для проверки.** Какой контроллер есть у тебя (Xbox / DualSense / DualShock 4 / другой) и какие глифы предпочитаешь для PS (`✕○□△` или позиционные `[A][B][X][Y]`)?
11. **Интро.** Оставляем текущую семантику `B` (skip, а при `onCancel` — отмена в меню) и `A/Start` (advance/skip), просто проводим через роутер? Или `B` в интро должен всегда означать «назад в меню»?
12. **Вибрация.** Включать ли (события: посадка/стыковка/«Каскадёр»/отказ/удержание) и включена ли она по умолчанию?
13. **Доска контрактов в хабе.** Добавить расторжение активного контракта (`X`/удержание) в `StationMissionBoardPanel`, как в полётной доске, или в хабе оно не нужно?
14. **Актуализация документации.** Можно ли в Phase 3 заодно поправить устаревшие числа/клавиши в `README.md`, `GuideContent.cs` и `docs/gameplay-m0-ui.md` (заправка 3 кр./ед. вместо 2, 66 статей вместо 50, `N`/`J` в таблицах), или это делается отдельной задачей?
