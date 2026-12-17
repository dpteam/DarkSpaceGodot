# Dark Space — реализация унифицированного управления и поддержки геймпадов

**Дата:** 2026-12-15
**Статус:** выполнено; базовый план — `docs/controls-gamepad-plan.md`.
**Область:** слой представления (`src/UI/**`, `src/Gameplay/**`) и чистый модуль `src/Core/Input/**`.
Ядро симуляции, снимок v7 и golden-дайджесты не изменялись; существующие 727 unit + 15 integration
тестов остались зелёными (итог: 780 unit + 15 integration).

---

## 1. Что сделано

### 1.1. Чистое ядро ввода (`src/Core/Input/**`, без Godot)

| Файл | Содержимое |
|---|---|
| `InputAction.cs` | enum канонических действий + `InputActionNames.ToActionName()` / `TryParseActionName()` (snake_case-имена InputMap). |
| `InputContext.cs` | `InputContext` (Transition, Menu, MenuModal, Intro, StationRoam, StationModal, StationLaunch, Flight, FlightLanding, FlightModal, GuideModal, Palette, Summary), `InputDeviceKind`, `HintLayout`, `FlightStickLayout`, `PointerMode`, правила `PointerModeFor` / `Priority` / `IsModal`. |
| `Binding.cs` | `Binding` (Device, Code, Direction, AxisDeadzone, IsPhysical, Shift), `BindingDevice`, `KeyId`, `MouseButtonId`, `JoyButtonId`, `JoyAxisId`, `InputTuning` (константы мёртвых зон, автоповтора 0.35/0.09 с, удержания 0.6 с). |
| `BindingTable.cs` | дефолтные таблицы Клавиатура+Мышь и геймпад (Xbox/PS позиции), `Resolve` с override, `ActionDeadzone`, `FindConflict`, `Validate()`; зарезервирован `flight_boost`. |
| `ControlsSettings.cs` | чувствительности, мёртвая зона/экспонента, инверсия тангажа/обзора, вибрация, `holdToConfirm`, `holdToExitKeyboard`, `showHints`, `hintLayout`, `stickLayout`, `bindings` (override); `Normalize`/`Clone`/`ResetToDefaults`. |
| `ContextResolver.cs` | стек контекстов (`Push`/`Pop`/`Replace`/`Reset`/`PopTo`), `MouseModeFor`, `IsActionAllowed` (матрица действий по контекстам). |
| `FlightInputMath.cs` | оси полёта (клавиши ±1 + стик/бамперы + мышь), мёртвая зона/экспонента через `ControlCurves`, триггеры RT/LT, сглаживание тяги, ходьба/обзор станции, инверсия. |
| `HoldTracker.cs` | независимое от FPS удержание с прогрессом 0..1 и одноразовым срабатыванием. |
| `PromptFormatter.cs` | глифы/подписи под устройство: клавиатура `[E]`, Xbox `(A)`, PS `✕/○/□/△` + ASCII-fallback; шаблоны `Format("{confirm} …")`; все строки подсказок меню/полёта/станции/панелей/интро/настроек. |
| `PaletteModel.cs` | 12 пунктов палитры команд, доступность по состоянию (док/посадка/разрушен/транзит) и причина отказа; `AngleToIndex` (задел радиального колеса). |

`GameSettings` (`src/Core/Audio/GameSettings.cs`) расширен свойством `Controls` (`ControlsSettings`);
`Clone()` копирует глубоко, `Normalize()` клампит NaN/∞/диапазоны. Старый `settings.json` без
секции `controls` читается с дефолтами; `controls: null` и битые значения безопасно нормализуются.
Схема `SettingsStore` не менялась.

### 1.2. Godot-адаптер (`src/UI/Input/**`, autoload `Controls`)

- `Controls.cs` + `Controls.tscn` — autoload после `AudioDirector` (`project.godot`, секции `[input]` нет).
  - регистрирует InputMap из `BindingTable` в рантайме (`InputBindings.RegisterAll`), все клавиши — `PhysicalKeycode` (RU-раскладка работает в полёте, хабе, панелях и Control-экранах);
  - досыпает физические WASD/стрелки и D-pad/левый стик/A/B во встроенные `ui_*` (deadzone 0.25) — `MainMenu`/`SettingsPanel` работают с D-pad/стиком; `ui_accept/ui_cancel` сохраняют стандартные события;
  - единственный владелец `Input.MouseMode` (headless-guard, alt-tab отпускает ввод, ЛКМ/кнопка геймпада возвращает захват) — в остальных файлах присваиваний `Input.MouseMode` нет;
  - стек контекстов + `RequireRelease` для `ui_confirm/ui_back/ui_pause/ui_interact/flight_context/palette_open/mission_abandon/ui_retry_next_run` на push/pop (защита от «эха» удержанной кнопки), `Consume`;
  - фронты на кадр (`PressedOnce`/`JustPressed`), автоповтор списков только на геймпаде (`RepeatPressed`: 0.35 с задержка, 0.09 с шаг), аналоговые оси (`Axis`/`Strength`);
  - последнее устройство (`LastDevice`) + `HintDevice` с учётом `HintLayout`; PS-глифы автоматически падают в ASCII `[A]/[B]/[X]/[Y]…`, если в `ThemeDB.FallbackFont` нет `✕○□△`;
  - вибрация `Vibrate()` (при `VibrationEnabled`, headless/без пада — no-op); hot-plug `Input.JoyConnectionChanged`: отключение пада сбрасывает устройство на клавиатуру и отпускает ввод;
  - подсказки: `Controls.Prompt/Glyph/Format`, `MainMenuHint`, `FlightHelp`, `StationHint`, `MissionBoardHint`, `MarketHint`, `MapHint`, `ComputerHint`, `GuideListHint/ArticleHint`, `DialogueHint`, `HubBoardHint`, `SummaryNextLabel/ExitLabel`, `PaletteHint`, `SettingsFooterHint`, `HoldAbandonLabel/HoldExitLabel`; при `ShowHints=false` HUD-строки пустые.
- `InputBindings.cs` — конвертер `Binding` → `InputEventKey(PhysicalKeycode)` / `InputEventJoypadButton` / `InputEventJoypadMotion` / `InputEventMouseButton`, регистрация и досыпание встроенных `ui_*`.
- `GamepadLayouts.cs` — определение Xbox/PS/Generic по `Input.GetJoyName` (по умолчанию Xbox) и выбор устройства подсказок.
- `PalettePanel.cs` — список-палитра команд корабля (640×480, `_Draw`, без ассетов): серые недоступные пункты с причиной, выбранный пункт подсвечен, футер из `PromptFormatter`.
- `ControlsTabView.cs` — read-only вкладка настроек: процедурная схема геймпада и таблица привязок под текущее устройство.

### 1.3. Контексты, грамматика и миграция сцен

Единая грамматика: `Enter/A = подтвердить`, `Esc/B = назад`, `E/Enter/A у промпта = взаимодействовать`
(в хабе `A` без промпта = прыжок), `Esc/B/Start = закрыть верхний слой`, на корне полёта/хаба
`B/Start` (и `Esc` при включённой опции) — выход **удержанием 0.6 с**.

| Сцена/панель | Контекст | Что изменено |
|---|---|---|
| `MainMenu` | `Menu` → `MenuModal` (настройки/гид) | `GuideToggle` (H/F1/Y) открывает гид; гид навигация действиями; `ui_*` фокус с D-pad/стиком/WASD; подсказка статус-бара по устройству. |
| `SettingsPanel` | `MenuModal` | Новые вкладки «ЗВУК · ВИД · УПРАВЛЕНИЕ» (клик, Tab/Shift+Tab, LB/RB); страница «Управление»: раскладка подсказок, чувствительность мыши/стика/обзора, мёртвая зона, экспонента, инверсия тангежа/обзора, вибрация, подтверждение удержанием, `Esc в меню — удержанием`, показывать подсказки, «Сбросить управление»; live-apply и сохранение в `settings.json`; read-only схема/таблица. Cохранены все прежние настройки звука/вида. |
| `SystemFlightView` | `Flight` → `FlightModal`/`GuideModal`/`Palette`/`Summary`, `StationRoam` (док-хаб) | Ввод только через `Controls`; `N`/`J`/`X`/`T`/`Shift+T` (резерв)/`F`/`G`/`E`/`L`/`M`/`R`/`C`/`H`/`F1`/`Tab`/`` ` ``; оси через `FlightInputMath` (клавиши ±1 как раньше + LS/RS/бамперы/RT/LT); мышь с `MouseSensitivity`; `A` на паде — контекстное «взлёт → посадка → стыковка → отказ»; палитра команд (`View`/`` ` ``); закрытие панелей `Esc/B/Start`; удержание `X` для расторжения контракта и удержание `Start/B` для выхода с корня; прогресс-полоски в `MissionPanel`/`FlightSystemsOverlay`/`RunSummaryPanel`. |
| `MissionPanel` | `FlightModal` | Навигация D-pad/стик/клавиши с автоповтором, `A/Enter` принять, удержание `X` (клавиатура и пад) расторгнуть с полоской, подсказки по устройству. |
| `MarketPanel` | `FlightModal` | Клавиатура `B/N` без изменений; пад `A` купить, `X` продать, `B` выйти; подсказка с `W/S` и глифами устройства. |
| `SystemMapOverlay` | `FlightModal` | В перебор добавлена **станция** (`StationTargetIndex = -2`, последний слот цикла): выбор, подсветка, информация, назначение цели (`Enter/T/A`) — работает для автонавигации/«Каскадёра»; подсказка по устройству. |
| `ComputerPanel` | `FlightModal` | Клавиатура `1–4/R/S/C/Esc`; пад `LB/RB` или `D-pad ←/→` — выбор прошивки, `A` загрузить, `X` пуск, `Y` стоп, `B` выход; подсказка по устройству. |
| `GuidePanel` | `GuideModal` | `HandleAction(InputAction)` (основной API) + прежний `HandleKey`; список: `↑↓←→/Tab/Enter`/D-pad/LB/RB/A; статья: прокрутка, `←/Backspace/B` — к списку, на паде второй `B` в списке закрывает; подсказки по устройству. |
| `RunSummaryPanel` | `Summary` | `Enter/A` — «Ещё рейс»; `Esc` — в меню сразу (легаси), `B/Start` на паде — удержание 0.6 с с полосой в кнопке; подписи кнопок по устройству. |
| `StationHubView` + `.Player` | `StationRoam` → `StationModal` (диалог/доска) / `GuideModal` / `StationLaunch` | `_keysDown`/`_mouseCaptured` удалены; движение `WASD`/стрелки/LS (аналог + нормализация диагонали), обзор мышь/RS (с `LookSensitivity`/`InvertLookY`), бег `Shift/LB`, прыжок `Space`, контекстный `A` (промпт → взаимодействие, иначе прыжок), `E/Enter` — взаимодействие, `Esc` — меню сразу, `B/Start` — удержание 0.6 с с полосой в `HubHudOverlay`; `H/F1/Y/View` — путеводитель (оверлей `GuidePanel` в хабе); промпт `[E]` → `[A]/✕` по устройству. |
| `StationDialoguePanel` | `StationModal` | `HandleAction`; `W/S/↑↓/D-pad/LS`, `A/Enter/Space/E`, `1–4`, `Esc/B`; `_Input` только мышь + поглощение клавиш/пада; подсказка по устройству. |
| `StationMissionBoardPanel` | `StationModal` | `HandleAction`; добавлено **расторжение активного контракта удержанием `X/□`** (в доке, 0.6 с, полоска) с событием `AbandonRequested` → `AbandonMissionCommand`; закрытие `Esc/L/B`. |
| `StationHubController` | `StationModal` push/pop | Синхронизирует контекст с открытием/закрытием диалога/доски; подписка на `AbandonRequested`; тексты цели/уведомлений через `Controls.Format`. |
| `StationIntroView` | `Intro` | Joypad/клавиатура переведены на `UiConfirm/UiBack/UiPause/UiRight` (A/Start/Enter/Space/D/→ — вперёд; B/Esc — пропуск/отмена), подсказки по устройству, `InputGuardSeconds` сохранён. |
| `HubHudOverlay`, `FlightSystemsOverlay`, `RunHudOverlay`, `MissionPanel`, `RunSummaryPanel` | — | Контекстные подсказки и промпты собираются `Controls.Format(...)`/`Controls.*Hint()`; добавлены поля прогресса удержания. |

`HubInteractable.Prompt` оставлен как легаси-строка `[E] …` для совместимости; HUD хаба использует
`Controls.Glyph(UiInteract)` + `Label`.

---

## 2. Итоговые таблицы управления

### 2.1. Клавиатура + мышь

| Действие | Клавиши/мышь |
|---|---|
| Подтвердить / принять / прочитать | `Enter`, `KP Enter`, `Space` (в панелях/диалогах/интро) |
| Назад / закрыть панель | `Esc` |
| Выход в меню с корня полёта/хаба | `Esc` сразу (легаси); при «Esc в меню — удержанием» — 0.6 с |
| Списки/фокус | `W/S` или `↑/↓`, `A/D` или `←/→`; `Tab`/`Shift+Tab` — вкладки/колонки; `PageUp/PageDown` |
| Полёт: тангаж / крен / рыскание | `W/S` (или `↑/↓`) · `A/D` (или `←/→`) · `Q/E`; мышь — импульс |
| Тяга / торможение | `Shift` или `Space` / `Ctrl` |
| Суперкруиз / «Каскадёр» / автонавигация | `X` / `J` / `N` |
| Цель следующая (предыдущая — резерв) | `T` (`Shift+T` не назначена) |
| Посадка/взлёт · стыковка | `F` · `G` |
| Сойти на станцию (в доке) | `E` (или `Enter` у пристыкованного корабля) |
| Рынок · доска · заправка · ПК · путеводитель | `M` · `L` · `R` · `C` · `H`/`F1` |
| Карта системы | `Tab` |
| Палитра команд | `` ` `` (физическая клавиша у `Ё`/`~`) |
| Доска: принять / расторгнуть | `Enter` / удержание `X` 0.6 с |
| Рынок: купить / продать | `B` / `N` |
| ПК: прошивка / пуск / стоп | `1–4` / `R` / `S` |
| Станция: идти / обзор / бег / прыжок | `WASD` или стрелки / мышь / `Shift` / `Space` |
| Станция: взаимодействовать / путеводитель | `E` или `Enter` / `H` или `F1` |
| Диалог: выбор / далее / пункт | `W/S`/`↑↓` / `Enter`/`Space`/`E` / `1–4` |

### 2.2. Xbox (XInput) / PlayStation (позиции кнопок совпадают)

| Действие | Xbox | PlayStation |
|---|---|---|
| Подтвердить / взаимодействовать | `(A)` | `✕` (ASCII-fallback `[A]`) |
| Назад / закрыть | `(B)` | `○` (`[B]`) |
| Меню / пауза / выход с корня | `(Start)`, `(B)` на корне — удержание 0.6 с | `Options` / `○` — удержание |
| Полёт: тангаж/рыскание | `(LS)` | `LS` |
| Полёт: крен | `(RS ←→)` или `(LB)/(RB)` | `RS ←→` / `L1`/`R1` |
| Тяга вперёд / назад | `(RT)` / `(LT)` (аналог) | `R2` / `L2` |
| Суперкруиз / «Каскадёр» | `(X)` / `(Y)` | `□` / `△` (`[X]` / `[Y]`) |
| Автонавигация / цель / карта | `(D←)` / `(D↑)`,`(D↓)` / `(D→)` | `D←` / `D↑`,`D↓` / `D→` |
| Посадка/взлёт/стыковка (контекст) | `(A)` | `✕` |
| Палитра команд | `(View)` | `Create` |
| Списки/фокус | `D-pad` или `LS` | `D-pad` / `LS` |
| Вкладки / страницы | `LB`/`RB` / `LT`/`RT` | `L1`/`R1` / `L2`/`R2` |
| Доска: принять / расторгнуть | `(A)` / удержание `(X)` | `✕` / удержание `□` |
| Рынок: купить / продать / выйти | `(A)` / `(X)` / `(B)` | `✕` / `□` / `○` |
| ПК: выбор / загрузить / пуск / стоп / выход | `LB/RB` или `D←→` / `(A)` / `(X)` / `(Y)` / `(B)` | `L1/R1` / `✕` / `□` / `△` / `○` |
| Путеводитель: навигация / колонка / читать / назад | `D-pad`/`LS` / `LB/RB` / `(A)` / `(B)` | `D-pad`/`LS` / `L1/R1` / `✕` / `○` |
| Станция: идти / обзор / бег / прыжок | `(LS)` / `(RS)` / `(LB)` или клик `LS` / `(A)` без промпта | `LS` / `RS` / `L1` или `L3` / `✕` |
| Станция: говорить/терминал / путеводитель | `(A)` у промпта / `(Y)` или `(View)` | `✕` / `△` или `Create` |
| Диалог: выбор / далее / назад | `D-pad`/`LS` / `(A)` / `(B)` | `D-pad`/`LS` / `✕` / `○` |
| «Полётный лист»: ещё рейс / в меню | `(A)` / `(Start)`/`(B)` удержание | `✕` / `Options`/`○` удержание |
| Интро | `(A)`/`(Start)` вперёд, `(B)` пропуск/отмена | `✕`/`Options` вперёд, `○` пропуск/отмена |

**Важно про PS-глифы:** `PromptFormatter` отдаёт `✕ ○ □ △` для PlayStation; `Controls` при старте
проверяет `ThemeDB.FallbackFont.HasChar` и при отсутствии символов автоматически переключает
PS-подсказки на позиционный ASCII-fallback `[A] [B] [X] [Y] [L1] [R1] [L2] [R2] [Create] [Options]`.
В текущем шрифте Godot (Open Sans fallback) символы `✕○□△` отсутствуют, поэтому в windowed-прогоне
наблюдался ASCII-fallback; при подключении шрифта с этими глифами PS-подсказки станут символьными
без изменения кода.

### 2.3. Палитра команд корабля (`` ` `` / `View` / `Create`)

Пункты (всегда видны, недоступные — серые с причиной):
1. Рынок (только в доке)
2. Доска контрактов (только в доке)
3. Заправка (кроме разрушенного корабля; ядро отвечает уведомлением)
4. Бортовой ПК
5. Путеводитель
6. Карта системы (не в посадке)
7. Автонавигация: вкл/выкл (не в посадке)
8. «Каскадёр»: запуск / отменить зарядку / транзит (не в посадке; в транзите отмена невозможна)
9. Посадка / Взлёт (не во время манёвра)
10. Стыковка (не в посадке, нужна станция)
11. Сойти на станцию (только в доке)
12. Закрыть

Навигация: `W/S`, `↑/↓`, `D-pad`, `LS` (с автоповтором на паде); подтверждение `Enter/A/✕`;
закрытие `Esc/B/○`. Выполнение идёт через те же обработчики, что и прямые клавиши/кнопки.

### 2.4. Политика удержаний (защита от случайных действий)

- **Расторжение контракта** (полётная доска, доска хаба в доке, палитра): удержание `X/□` 0.6 с
  с полоской прогресса — при `HoldToConfirm = true` (по умолчанию). При выключенном тумблере —
  одиночное нажатие (осознанное отключение защиты).
- **Выход в меню с корня полёта / «Полётного листа» / хаба:** на геймпаде `B/Start` — удержание
  0.6 с с полоской; на клавиатуре `Esc` — сразу (легаси-поведение), пока не включена опция
  «Esc в меню — удержанием» (`HoldToExitKeyboard`, по умолчанию выкл).
- Закрытие модальных панелей (`Esc/B/Start`) — всегда мгновенное; release-гейт `Controls`
  не даёт тому же нажатию выйти в меню/открыть панель повторно.

### 2.5. Контексты и мышь (сводка)

- Стек: `Flight` → `FlightModal`/`GuideModal`/`Palette`/`Summary`; `StationRoam` → `StationModal`/`GuideModal`/`StationLaunch`;
  `Menu` → `MenuModal`; `Intro`; `StationRoam` в доке заменяет стек (`Reset`), возврат в полёт — `Reset(Flight)`.
- `Input.MouseMode` пишется **только** в `Controls.cs`: `Flight/FlightLanding/StationRoam` → `Captured`;
  все модальные/меню/интро/палитра/сводка/переход → `Visible`; headless — no-op.
- Возврат захвата: ЛКМ или любая кнопка геймпада в контексте с захватом; потеря фокуса окна
  отпускает ввод и вибрацию; возврат фокуса восстанавливает захват.
- `StationIntroView`/`MainMenu`/сцены больше не пишут `Input.MouseMode`; `Input.IsKeyPressed` в
  игровых сценах не используется (остался только легаси-обзор `StarSystemView`, вне основного потока).

---

## 3. Настройки (`settings.json`, секция `controls`)

| Ключ | Тип | По умолчанию | Диапазон/значения |
|---|---|---|---|
| `hintLayout` | enum | `0` Авто | 0 Авто / 1 Клавиатура / 2 Xbox / 3 PlayStation |
| `mouseSensitivity` | float | 1.00 | 0.5…2.0 |
| `stickSensitivity` | float | 1.00 | 0.5…2.0 |
| `stickDeadzone` | float | 0.10 | 0.0…0.35 |
| `stickExponent` | float | 1.60 | 1.0…3.0 |
| `lookSensitivity` | float | 1.00 | 0.5…2.0 |
| `invertFlightY` | bool | false | — |
| `invertLookY` | bool | false | — |
| `vibration` | bool | true | — |
| `holdToConfirm` | bool | true | — |
| `holdToExitKeyboard` | bool | false | — |
| `showHints` | bool | true | — |
| `flightStickLayout` | enum | 0 Тангаж/рыскание + крен | 0 / 1 (задел Phase 4) |
| `bindings` | словарь `action → Binding[]` | пусто | override-привязки (задел Phase 4) |

Изменения на вкладке «УПРАВЛЕНИЕ» применяются вживую: `Controls.NotifySettingsChanged()` обновляет
глифы/устройство и читаемые настройки; «Сбросить управление» сбрасывает только `controls.*`
(звук/вид не затрагиваются), перерегистрирует InputMap и сохраняет файл. Закрытие панели/выход
сохраняют изменения немедленно (`SettingsStore.SaveNowIfDirty`).

---

## 4. Изменённые и новые файлы

**Новые:** `src/Core/Input/*.cs` (10 файлов), `src/UI/Input/Controls.cs`, `Controls.tscn`,
`InputBindings.cs`, `GamepadLayouts.cs`, `PalettePanel.cs`, `ControlsTabView.cs`,
`tests/UnitTests/InputCoreTests.cs`, этот документ.

**Изменённые:** `project.godot` (autoload `Controls`), `src/Core/Audio/GameSettings.cs`,
`src/Core/Guide/GuideContent.cs` (новая статья `controls-gamepad` + обновления `flight-controls`,
`station-free-roam`, `mission-board-l`, `market-cargo-refuel`, `landing-and-takeoff` (0.75/1.25),
`fuel-delta-v-v2` (0.75/1.25), `seven-priorities` (убрано «было 2 кр./ед.»)),
`tests/UnitTests/GuideCatalogTests.cs`,
`src/UI/Menus/MainMenu.cs`, `src/UI/Menus/SettingsPanel.cs`, `src/UI/Menus/SettingsPanel.tscn`,
`src/UI/Guide/GuidePanel.cs`, `src/Gameplay/Ship/SystemFlightView.cs`,
`src/Gameplay/Ship/SystemMapOverlay.cs`, `src/Gameplay/Ship/MarketPanel.cs`,
`src/Gameplay/Ship/ComputerPanel.cs`, `src/Gameplay/Station/StationHubView.cs`,
`src/Gameplay/Station/StationHubView.Player.cs`, `src/Gameplay/Station/HubHudOverlay.cs`,
`src/Gameplay/Intro/StationIntroView.cs`, `src/Gameplay/Intro/StationIntroView.Stage.cs`,
`src/UI/Gameplay/MissionPanel.cs`, `src/UI/Gameplay/RunSummaryPanel.cs`,
`src/UI/Gameplay/RunHudOverlay.cs`, `src/UI/Gameplay/FlightSystemsOverlay.cs`,
`src/UI/Gameplay/Hub/StationDialoguePanel.cs`, `src/UI/Gameplay/Hub/StationMissionBoardPanel.cs`,
`src/UI/Gameplay/Hub/StationHubController.cs`.

`README.md`, `MEMORY.md`, `ROADMAP.md` и чужие документы не изменялись.

---

## 5. Проверки

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений, 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj` — **780/780** (727 прежних + 53 новых/параметризованных:
  `InputBindingTableTests`, `ContextResolverTests`, `FlightInputMathTests`, `HoldTrackerTests`,
  `PaletteModelTests`, `ControlsSettingsTests`, `PromptFormatterTests`; обновлён `GuideCatalogTests` — 136/136).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **15/15**.
- Headless smoke (`Godot_v4.7.1-stable_mono_win64 --headless --quit-after 90..120`):
  `MainMenu.tscn`, `SystemFlightView.tscn`, `StationHubView.tscn` — без ошибок/исключений.
- Временный harness (`ZzInpHarness`, синтетика через `Input.ParseInputEvent` + `InputEventKey/Button/Motion`,
  удалён после проверки; пользовательский `settings.json` восстановлен из резервной копии):
  - **Полёт + док-хаб, headless-сценарий — 62/62 PASS**: контексты/подсказки клавиатуры и Xbox;
    `X` (команда/отказ в зоне тяготения с сообщением), `T`, `J`, `N`, `D-pad ↓` (предыдущая цель);
    `Tab`-карта: выбор станции (`-2`), назначение цели, закрытие без выхода в меню; `C`-ПК:
    `RB`-выбор, `A`-загрузка, `B`-закрытие; `H`-гид + `B`; палитра `View`/`` ` ``: 12 пунктов,
    серый «Рынок — только в доке», disabled не выполняется, `A` открывает путеводитель, `B/View`
    закрывает; `G`-стыковка; `L`-доска: `Enter`-принятие, короткое удержание `X` не расторгает
    (прогресс 0.50), удержание 0.85 с расторгает, `Esc` закрывает без выхода; `M`-рынок: `A`-покупка,
    `D-pad`, `B`-закрытие; `E`-хаб: `W` и `LS`-движение, `Space`-прыжок, `A`-прыжок без промпта,
    `E` у монаха → диалог (`A` докрутил текст, `D-pad` выбор, `B` закрыл); терминал → доска хаба:
    `A`-принятие, `B`, повторное открытие, короткое удержание `X` с прогрессом, удержание `X` 0.85 с —
    контракт расторгнут (подтверждено после выхода в полёт); `View`-гид в хабе + `B`; `Start`
    0.25 с не выходит, 0.9 с — возвращает в полёт.
  - **Меню/настройки, headless-сценарий — 26/26 PASS**: фокус `SettingsButton` клавиатурой, `Enter`;
    `Tab` → ВИД → УПРАВЛЕНИЕ; `HintLayout` слайдер (Right → «Клавиатура»), чувствительность мыши
    1.10, стик 1.05, мёртвая зона 0.09, 6 тумблеров `Enter`; `A` на геймпаде переключает `ShowHints`;
    `D-pad ↓` → «Сбросить управление» + `A` (сброс и сохранение файла); `LB`/`RB` переключают вкладки;
    `Esc` закрывает и возвращает фокус; повторное открытие, изменение `mouseSensitivity` до 1.25,
    закрытие — `settings.json` содержит `controls` и `1.25` (проверено `GameSettings.TryFromJson`);
    гид из меню `H` + `D-pad` + `B`.
  - **Мышь/окно (ANGLE `gl_compatibility`), сценарий `mouse` — 12/12 PASS**: полёт `Captured`;
    имитация потери захвата + ЛКМ → `Captured`; рынок/палитра/диалог хаба → `Visible`; закрытие →
    `Captured`; хаб `Captured`; выход из хаба удержанием `Start` → полёт `Captured`; меню `Visible`.
  - **Визуальные кадры (окно, ANGLE, 1090×818 фактического окна при stretch 640×480)**: сняты и
    осмотрены `flight_kb`, `flight_xbox`, `flight_ps`, `palette_xbox`, `hub_kb`, `hub_xbox_prompt`,
    `settings_sound/video/controls/controls_xbox`. Подтверждено: подсказки HUD меняются по устройству
    (`[W]…` → `(LS)…` → `[LS]…` ASCII-fallback PS), палитра с серыми пунктами и причиной, промпт хаба
    `A Беседовать: …`, вкладки и страница «УПРАВЛЕНИЕ» со схемой геймпада и таблицей помещаются в
    640×480, скроллов/наложений критичных элементов нет. Ошибок `SCRIPT ERROR`/исключений в прогонах нет.
- `git diff --check` — чисто (проверено после финальной сборки).

---

## 6. Честные ограничения и открытые пункты

- **Физический геймпад не проверялся** — в окружении (RDP) его нет. Проверена только синтетика
  `Input.ParseInputEvent` (`InputEventJoypadButton`/`InputEventJoypadMotion`, device 0) в headless и
  windowed-режимах; реальные драйверы/раскладки (Xbox/DS4/DualSense/Generic) и вибрация требуют
  ручной проверки на машине с контроллером.
- **PS-глифы `✕○□△`** в текущем `ThemeDB.FallbackFont` отсутствуют, поэтому автоматически
  используется ASCII-fallback `[A] [B] [X] [Y]…`; выбор PS-раскладки в настройках влияет на
  подписи (Create/Options/L1/R1) и на символьные глифы при наличии шрифта.
- **Не проверялись отдельными живыми сценариями:** 3D-интро (`StationIntroView`) и сцена старта
  корабля (`StationHubView.PlayLaunchSequence`) — мигрированы на действия и подсказки, компилируются;
  «Полётный лист» в момент реального завершения смены — логика `Summary`/удержания выхода и подписи
  кнопок покрыты кодом и юнит-тестами, но живой прогон 15-минутной смены не выполнялся.
- **HoldToConfirm = false** отключает удержание и для расторжения контракта (осознанный выбор
  пользователя); при `true` расторжение всегда с удержанием, а выход с корня на клавиатуре остаётся
  мгновенным, пока не включён `HoldToExitKeyboard`.
- **Удержание `Tab` 0.35 с** для палитры не реализовано: `Tab` на клавиатуре сразу открывает карту
  (легаси без задержки), палитра вызывается `` ` `` (или `View/Create` на паде).
- **`flight_boost`** остаётся зарезервированным действием без привязок (под будущую механику).
- **`StarSystemView`** (легаси-обзор вселенной вне основного потока) не мигрирован.
- **Phase 4** (UI переназначения привязок, альтернативные схемы стиков, калибровка) не входила
  в объём; `Bindings`/`StickLayout` в `ControlsSettings` и `BindingTable.FindConflict`/`Resolve`
  готовы как задел.
