# Dark Space — «Режим СДВГ» (ведение за ручки)

**Дата:** 2026-12-16
**Ветка:** `zz/adhd-mode` (от `1788346`)
**Статус:** реализовано; сборка 0/0, unit/integration тесты зелёные, headless smoke чистый,
визуальные кадры 640×480 сняты и проверены.

## 1. Что это

Отключаемое онбординг-ведение «куда идти / куда лететь»:

- **по умолчанию включено** (`GameSettings.AdhdMode = true`, `settings.json` → `"adhdMode": true`);
- старые `settings.json` без поля читаются как **включённый** режим;
- выключается переключателем **Настройки → ВИД → «Режим СДВГ (подсказки)»** и сохраняется через
  `SettingsStore.MarkDirty()` / `SaveNowIfDirty()`;
- при выключенном режиме оверлей полностью скрывается, штатный HUD хаба/полёта остаётся без изменений;
- **заготовка будущего сюжетного предложения** «Отключить ведение за ручки» лежит в
  `GuidanceTexts` (`StoryDisableOfferTitle`, `StoryDisableOfferBody`, `StoryKeepOfferOption`,
  `StoryConfirmDisableOption`, `StoryOfferLine(enabled)`), задокументирована и покрыта тестом.
  Её можно показать в паузе, диалоге NPC или письме, не меняя модель ведения.

## 2. Настройка и UI

| Файл | Изменение |
|---|---|
| `src/Core/Audio/GameSettings.cs` | `AdhdMode` (bool, default `true`), копируется в `Clone()`, переживает старый/частичный JSON без поля. |
| `src/UI/Menus/SettingsPanel.tscn` | На вкладке **ВИД** (`VideoPage`) после «Полноэкранный режим» добавлен `AdhdToggle` (`CheckButton`, `button_pressed = true`, подпись «Режим СДВГ (подсказки)», tooltip). Вкладка «МИР» не трогалась. |
| `src/UI/Menus/SettingsPanel.cs` | Синхронизация с `SettingsStore.Current.AdhdMode`, обработчик `OnAdhdToggled` (`MarkDirty`, звук `ToggleOn/ToggleOff`), строка добавлена в `_pageFocusables[1]` между «Полноэкранный режим» и «Другая планета» — фокус-цепочка, Tab/Shift+Tab, стрелки, LB/RB и мышь работают как раньше; панель 616×444 на 640×480 не переполняется. |

## 3. Чистая логика (`src/Core/UI/GuidanceModel.cs`)

Без Godot и без текущей культуры; все строки с числами — `CultureInfo.InvariantCulture`.

- `GuidanceTexts` — подпись/подсказка переключателя, префикс «Следующий шаг: », `FormatMeters`,
  `ModeLabel`, заготовка сюжетного предложения «Отключить ведение за ручки».
- `HubGuidance.ResolveDestinationId(goToShip, hasOffers)`:
  - есть активный контракт или принятая заявка → `boarding_gate` («Шлюз 3» / корабль);
  - иначе есть предложения → `mission_terminal` (терминал/доска контрактов);
  - иначе → `npc:clerk` (клерк контрактов).
- `HubGuidance.Evaluate(HubGuidanceInput)` → `GuidanceState`:
  - шаги `TakeContract` / `GoToShip`, `Disabled` (режим выкл, модалка, сцена старта, нет цели);
  - `BarText`: «Следующий шаг: возьмите контракт · [E] Терминал контрактов» далеко от цели и
    «Следующий шаг: нажмите [E] — Терминал контрактов» в радиусе (глифы под клавиатуру/Xbox/PS);
  - `MarkerLabel` («… · 10 м»), `DistanceText`, `HighlightInteractable`, `DestinationId`.
- `FlightGuidance.Evaluate(FlightGuidanceInput)` → `GuidanceState`:
  - `SelectTarget` — нет цели («Выберите цель» · `T` следующая цель · `Tab` карта);
  - `StationApproach` / `StationDockAssist` / `StationDock` — станция далеко / в радиусе авто-доводки
    (только ClassicElite) / в зоне захвата (`G` — стыковка / авто-доводка);
  - `PlanetApproach` / `PlanetLand` — планета далеко / в коридоре посадки (`F` — посадка; при нехватке
    топлива — подсказка заправиться);
  - `GasGiant` — посадка невозможна, `T` — другая цель;
  - `AutoNavEngaged` — автопилот ведёт к цели, `N` — отменить;
  - `DockedAtStation` — `E` — выйти на станцию, `Shift` — отход;
  - `LandedOnSurface` — `E` — выйти на поверхность, `F` — взлёт; `SurfaceWalk` — вернуться к кораблю;
  - `LandingDescent` (`F` — отменить заход или «точка невозврата»), `LandingTakeoff`;
  - `CascadeCharging` (`J` — отменить), `CascadeTransit` (отмена недоступна), `Destroyed` (`Esc` — пауза);
  - в `Frontier6DOF` (`CanAutoNav = false`) подсказка не упоминает `N`, а говорит про тягу/смещение;
  - `MissionReadyToReport` ведёт к станции даже если выбрана другая цель;
  - `DestinationKind` (`Station` / `Body` / `None`) и `DestinationBodyIndex` подсказывают виду, за какой
    точкой мира рисовать маркер.
- `GuidanceProjection.Project(cameraLocal, fovY, width, height, clampRect)` → `GuidanceMarker`:
  - точка впереди и в безопасном прямоугольнике → маркер в проекции, `OnScreen = true`;
  - вне прямоугольника / за кормой → стрелка прижимается к границе прямоугольника по лучу из центра,
    `AngleRadians` задаёт поворот, `Behind` — цель за камерой;
  - `NaN`/нулевые значения не бросают исключений; результат детерминирован.

## 4. Отрисовка (`src/UI/Gameplay/GuidanceOverlay.cs`)

Один оверлей `Control` (PS1, логическая сетка 640×480, ввод не перехватывает):

- маркер цели: тонкая линия ведения от прицела, пульсирующее кольцо + ромб (в радиусе — ярче),
  подпись с именем и дистанцией; если цель вне экрана/за кормой — треугольная стрелка у края
  безопасного прямоугольника и подпись, отступающая внутрь, чтобы не закрывать стрелку;
- нижняя плашка «Следующий шаг: …» с тёмным фоном, акцентной рамкой/полосой и алмазом-иконкой;
  в радиусе взаимодействия рамка и текст пульсируют;
- вызов `Present(state, marker, pulseTime)` / `Clear()`; при `Disabled` или пустом состоянии скрывается.

Оверлей добавляется **первым ребёнком** HUD-слоя: штатные подписи/панели/модалки/пауза/фото/сводка/
док-хаб/посадочный и поверхностный HUD всегда рисуются поверх него.

### 4.1. Хаб станции (`src/Gameplay/Station/StationHubView.Guidance.cs`)

- Точка ведения выбирается `HubGuidance.ResolveDestinationId` по контексту, который передаёт
  `StationHubController.Refresh` через `StationHubView.SetGuidanceContext(dockedMode, hasActiveMission,
  hasPendingOffer, hasOffers)`; без контроллера (автономная сцена) ведёт к терминалу контрактов.
- Маркер проецируется над интерактивной точкой (`_hubRoot.ToGlobal(target.Position + 1.35 м)`) через
  камеру хаба (FOV 62), стрелка у края — если точка вне безопасной зоны `(28,104,584,268)`.
- Нижняя строка — `BarY = 447`, максимальная ширина 460 (выше промпта `[E]` на y=404..440).
- Скрывается при `_inputBlocked` (диалог, доска, буфет, аркада, караоке, пауза), открытом
  путеводителе `H`, колесе эмоций `V`, сцене старта корабля, а также при выключенном `AdhdMode`.
- Управление/эмоции/пауза/диалоги/аркада/караоке не менялись — только чтение состояния и отрисовка.

### 4.2. Полёт (`src/Gameplay/Ship/SystemFlightView.Guidance.cs`)

- Вход собирается из интерполированного `present` и последнего `latest` (статус контракта):
  цель/станция/дистанции/радиусы, `DockedStation`, фаза посадки и `SurfaceWalking`, фаза «Каскадёра»,
  `AutoNav.Active`, `Supercruise`, профиль (`CanAutoNav`/`CanSupercruise`/авто-доводка только в
  `ClassicElite`), топливо, `MissionReadyToReport`, устройство подсказок.
- Целевая точка мира для маркера — станция или тело системы в масштабе текущей полосы
  (`FlightScaleBands.UnitsPerAu(_currentBand)`), проекция через `_camera.GlobalTransform` и FOV камеры
  в безопасную зону `(28,64,584,236)`; нижняя строка — `BarY = 310`, ширина до 440 (над `Hud/Help`,
  который остаётся на y=334..376 и не перекрывается).
- Скрывается в паузе, фоторежиме, сводке, док-хабе, интерьере корабля, модалках (рынок, доска, карта,
  ПК, путеводитель, палитра, чат, колесо эмоций/пингов), варп-переходе, сетевом разрыве, в фазах
  посадки/взлёта/поверхности и при выключенном `AdhdMode`. Быстрое скрытие в ранних ветках кадра
  делает `SyncGuidanceVisibility()` в начале `_Process`.
- Штатные `Hud/Status`, `Hud/TargetInfo`, `Hud/Help`, `ShipHud`, `RunHudOverlay`,
  `FlightSystemsOverlay`, `PingMarkersOverlay`, `CuriosityFlightOverlay`, `LandingHudOverlay`,
  `SurfaceHudOverlay` не изменялись.

## 5. Проверки

- `dotnet build DarkSpace.sln -v q` — 0 предупреждений / 0 ошибок.
- `dotnet test tests/UnitTests/UnitTests.csproj` — 2264/2264 (включая `GuidanceModelTests`: настройки,
  хаб, полёт, все состояния, проекция углов/краёв/детерминизм, заготовка сюжетного предложения).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — 33/33.
- Headless smoke (Godot 4.7.1 mono console, `--headless --quit-after 120`):
  `MainMenu.tscn` (главная сцена), `res://src/Gameplay/Ship/SystemFlightView.tscn`,
  `res://src/Gameplay/Station/StationHubView.tscn` — exit 0, без `ERROR`/`SCRIPT ERROR`.
- Визуальные кадры 640×480 (ANGLE/gl_compatibility, `--resolution 640x480`):
  - `docs/screenshots/adhd-hub.png` — хаб: стрелка у края к терминалу контрактов, подпись
    «Терминал контрактов · 10 м», нижняя строка «Следующий шаг: возьмите контракт · [E] Терминал
    контрактов»;
  - `docs/screenshots/adhd-flight.png` — полёт: маркер цели и строка следующего шага над `Hud/Help`
    и над приборной панелью;
  - `docs/screenshots/adhd-hub-off.png`, `docs/screenshots/adhd-flight-off.png` — `adhdMode: false`,
    оверлей скрыт, штатный HUD на месте;
  - `docs/screenshots/adhd-settings.png` — вкладка «ВИД» настроек с переключателем «Режим СДВГ
    (подсказки)» на 640×480 (панель 616×444 не переполнена).
- Старые `settings.json` без `adhdMode` реально запускались (кадры `adhd-*` сняты до/после ручной
  правки `adhdMode: false`; исходный файл настроек восстановлен).

## 6. Файлы

- `src/Core/Audio/GameSettings.cs` — поле `AdhdMode`.
- `src/Core/UI/GuidanceModel.cs` — новый: тексты, модель шагов хаба/полёта, проекция маркера.
- `src/UI/Gameplay/GuidanceOverlay.cs` — новый: отрисовка маркера/стрелки и нижней строки.
- `src/Gameplay/Ship/SystemFlightView.Guidance.cs` — новый partial: сборка входа, проекция, скрытие.
- `src/Gameplay/Ship/SystemFlightView.cs` — 3 локальные строки-хука (`SetupGuidanceUi` в `_Ready`,
  `SyncGuidanceVisibility` в начале `_Process`, `UpdateGuidance` после `UpdateCuriosities`).
- `src/Gameplay/Station/StationHubView.Guidance.cs` — новый partial: контекст, маркер, строка шага.
- `src/Gameplay/Station/StationHubView.cs` — 3 локальные строки-хука (`SetupGuidanceUi` в `_Ready`,
  `SyncGuidanceVisibility` в `_Process`, `UpdateGuidance` в ветке `HubPhase.Roam`).
- `src/UI/Gameplay/Hub/StationHubController.cs` — передача контекста в `Refresh` (контракт/заявка/доска).
- `src/UI/Menus/SettingsPanel.tscn/.cs` — переключатель на вкладке «ВИД».
- `tests/UnitTests/GuidanceModelTests.cs` — новый: unit-тесты модели, проекции и настроек.
- `docs/adhd-mode.md`, `docs/screenshots/adhd-*.png` — документация и кадры.

## 7. Риски и заметки

- Сетевой протокол, снимок, golden и симуляция не изменялись; `AdhdMode` — чисто клиентская настройка
  представления.
- В фазах посадки/взлёта и на поверхности оверлей ведения скрывается, чтобы не конфликтовать с
  `LandingHudOverlay`/`SurfaceHudOverlay`; модель при этом возвращает шаги `LandingDescent`,
  `LandingTakeoff`, `LandedOnSurface`, `SurfaceWalk` (готово для будущей интеграции).
- В `Frontier6DOF` подсказка ведения не предлагает `N`/`X`/авто-доводку и упоминает смещение.
- В `SystemFlightView.cs` и `StationHubView.cs` правки минимальны и локальны, чтобы не конфликтовать
  с параллельными изменениями посадки/внешности; новые файлы — отдельные partial/overlay.
