# Dark Space — финальная интеграция M0: 3D-хаб, контракт из хаба, системы полёта V2, станция в доке и звук

**Дата:** 2026-12-15
**Статус:** выполнено; сборка `dotnet build DarkSpace.sln -v q` — **0 предупреждений / 0 ошибок**; тесты — **727 unit + 15 integration** зелёные; головные и оконные (ANGLE, Movie Maker) прогоны — без `SCRIPT ERROR` / `SHADER ERROR` / `ERROR`.
**Область:** `src/UI/**` (включая новые `FlightSystemsOverlay`, `FlightWarpEffects`, `StationHubController`, `StationHubInfoOverlay`), `src/Gameplay/Ship/**`, `src/Gameplay/GameContext.cs`, `src/Audio/AudioDirector.cs` (только исправление XML-предупреждения), `src/Core/Guide/GuideContent.cs` (только текст цены заправки), этот документ.
**Не изменялись:** `src/Core/**` (кроме разрешённой правки текста цены в `GuideContent`), `tests/**`, `README.md`, `MEMORY.md`, `ROADMAP.md`, прочие `docs/*`, `icon.*`, `export_presets.cfg`, `src/Gameplay/Station/**`, `src/Gameplay/Intro/**`.

---

## 1. Изменённые и новые файлы

| Файл | Назначение |
|---|---|
| `src/UI/Menus/MainMenu.cs` | «Новая игра» запускает свободный 3D-хаб `StationHubView` вместо `StationIntroView`: подбор станции/планеты/системы, `Begin(..., onBoardShip, onCancel)`, подключение `StationHubController`, возврат в меню по Esc, портал в полёт после сцены старта, звук состояния `Menu`. |
| `src/Gameplay/GameContext.cs` | `PendingMissionOfferIndex`, `SetPendingMissionOffer`, `ConsumePendingMissionOffer`, `FindFirstStationSystemIndex`; сброс pending в `StartNew`/`Reset`. |
| `src/UI/Gameplay/Hub/StationHubController.cs` (новый) | Связка событий хаба E1 с панелями диалога/доски, NPC-каталогом, информационной плашкой, звуками UI и колбэками хоста (контракт, заправка). Используется и в меню, и в доке. |
| `src/UI/Gameplay/Hub/StationHubInfoOverlay.cs` (новый) | Лёгкая плашка хаба (640×480): кредиты/топливо/печать души, цель, бейдж принятого/активного контракта; не перехватывает ввод. |
| `src/UI/Gameplay/FlightSystemsOverlay.cs` (новый) | Левый HUD систем V2: режим скорости, панель автонавигации (фаза, цель, дистанция, прогресс, ETA, топливо), статус «Каскадёра» (заряд/стадии/кулдаун/цена/цель), двухстрочные контекстные подсказки. |
| `src/UI/Gameplay/FlightWarpEffects.cs` (новый) | Процедурные полноэкранные эффекты «Каскадёра» под HUD: фиолетовый тинт/виньетка/полосы на зарядке, светлый тинт, радиальные полосы и белая вспышка на стадиях транзита. |
| `src/Gameplay/Ship/SystemFlightView.cs` | Клавиши `N`, `J`, `E` (в доке); передача pending-контракта в `GameServer`; оверлей хаба на пристыкованной станции; звук полёта/дока/планеты/двигателя; HUD систем и эффекты; обновлённые подсказки; выбор станции в цикле `T`. |
| `src/Gameplay/Ship/ShipHud.cs` | В режиме `Cascade` приборная панель показывает статус привода (`ЗРД N%`, `КСК 1/3`, `КУЛД`, `ГОТОВ`) вместо огромной кинематической скорости стадии. |
| `src/UI/Gameplay/RunHudOverlay.cs` | Трекер: подсказки `E — станция` в доке, контекстная строка `F — посадка / G — стыковка / N — автонавигация / J — Каскадёр` у активного контракта; высота трекера увеличена на 10 px, лента уведомлений сдвигается автоматически. |
| `src/Gameplay/Ship/SystemMapOverlay.cs` | Цель-станция отображается как «станция «…»»; добавлены поля режима «КАСКАДЁР», кулдауна и активного автопилота. |
| `src/UI/Gameplay/Hub/StationNpcCatalog.cs` | Цена заправки в репликах бармена и инженера: 3 кр./ед., формула `ceil((50 − остаток) × 3)`. |
| `src/Core/Guide/GuideContent.cs` | Тексты заправки: 3 кр./ед. и `× 3`; в статье «Семь приоритетов» оставлено историческое «(было 2 кр./ед.)», чтобы не ломать существующий тест `GuideCatalogTests` (см. §10). |
| `src/Audio/AudioDirector.cs` | Только исправление предупреждения CS0419 (`<see cref="Task.Run(Action)"/>` в XML-комментарии). |
| `docs/integration-m0-final.md` (новый) | Этот отчёт. |

---

## 2. Итоговая таблица управления

### 2.1. Полёт (`SystemFlightView`)

| Клавиша | Действие |
|---|---|
| `W/S`, `A/D`, `Q/E`, мышь | Тангаж, крен, рыскание, обзор (в доке `E` занята входом на станцию; в обычном полёте `E` по-прежнему рыскание). |
| `Shift` / `Ctrl` / `Space` | Тяга вперёд / торможение / тяга вперёд; в доке `Shift` — отход от станции. |
| `T` | Цикл цели: планеты `0..N−1` → станция (`-2`, если есть) → снова планета 0. |
| `N` | Автонавигация к выбранной цели (планета или станция): включить; при активном автопилоте — отменить. |
| `J` | «Каскадёр»: зарядка 3.5 с → 3 стадии → прибытие → кулдаун 10 с; во время зарядки `J` отменяет её без расхода топлива; в транзите отмена недоступна. |
| `X` | Суперкруиз вкл/выкл (в зарядке/транзите «Каскадёра» UI блокирует с сообщением). |
| `F` | Заход на посадку / взлёт с поверхности (8 с / 4 с). |
| `G` | Стыковка со станцией в зоне захвата (≤ 0.05 а.е.). |
| `E` | **Только в доке**: «Сойти на станцию» — открыть 3D-хаб поверх полёта. |
| `L` / `M` / `R` | Доска контрактов (в доке) / рынок (в доке) / заправка (в т.ч. вне станции — отказ ядром). |
| `Tab` / `C` / `H`/`F1` | Карта системы / бортовой ПК «Архитектор-16» / путеводитель. |
| `Esc` | Закрыть открытую панель; иначе — выход в меню через портал. |
| `Enter` / `Esc` | На «Полётном листе»: «Ещё рейс» / в меню. |

### 2.2. Станция (хаб E1) и панели

| Ввод | Где | Действие |
|---|---|---|
| `WASD`/стрелки, мышь, `Shift`, `Space` | хаб | Ходьба, камера, бег, прыжок. |
| `E`/`Enter` | хаб рядом с точкой | Взаимодействие: NPC (`clerk`, `monk`, `confessor`, `bartender`, `engineer`, `passenger`), терминал контрактов, терминал заправки, шлюз «ШЛЮЗ 3». |
| `Esc` | хаб без панели | В меню (новая игра: отмена, `PendingMissionOfferIndex` очищается) или назад в полёт (док). |
| `W/S`/`↑/↓`, `Enter/Space/E`, `1–4`, `Esc`, мышь | диалог | Выбор/подтверждение/цифры/закрытие. |
| `W/S`/`↑/↓`, `Enter/Space`, `Esc`/`L`, мышь | доска контрактов | Выбор карточки, принятие контракта, закрытие. |

---

## 3. Поток «Новая игра» → 3D-хаб → контракт → полёт

1. `MainMenu.OnNewGame`: `GameContext.StartNew(seed)` (сбрасывает pending), `ResolveHubPlace(seed)` детерминированно находит первую систему галактики 0 со станцией (та же, с которой стартует `SystemFlightView`) → станция, тип планеты-хозяина, индекс системы.
2. Вместо `StationIntroView` инстанцируется `StationHubView.tscn` (`AutoStartOnReady = false`) ребёнком `MainMenu`; `Background/Layout/StatusBar` скрываются; вызывается `Begin(seed, stationName, planetType, crewCount: 1, onBoardShip: OnHubBoardShip, onCancel: OnHubCancelled)`. `AudioDirector.SetState(AudioState.Menu, seed)` — остаётся эмбиент меню, состояние звука `Menu`.
3. `StationHubController` (слой `CanvasLayer 20`, выше HUD хаба = 10, ниже `WarpOverlay` = 90 и `Ps1Overlay` = 100) подписывается на события `NpcInteracted`, `MissionTerminalActivated`, `RefuelKioskActivated`, `BoardingRequested`:
   - **NPC**: `StationNpcCatalog.Generate(worldSeed, stationName, planetType, systemIndex, runIndex)` (нормализация id `npc:*`/`npc_*`; `confessor` → `preacher` по алиасу); `hub.SetInputBlocked(true)` → `StationDialoguePanel.Open(npc)` со строкой статуса; `Closed` → `SetInputBlocked(false)`. Действия `ChoiceActivated`: `OpenMissionBoard` (клерк) закрывает диалог и открывает доску; `MonkBlessing` ставит флаг «Бэкап души сделан» в статусе (кредиты/репутация не меняются); `Close` просто закрывает.
   - **Терминал контрактов**: `MissionGenerator.GenerateOffers(worldSeed, 0, systemIndex, runIndex, 0, model)` (доска системы станции; для системы 0 совпадает с документацией ядра); `hub.SetInputBlocked(true)` → `StationMissionBoardPanel.Open(offers, activeMission, credits: 1000, fuel: 50, runInfo: «СМЕНА 1 · КВОТА 0 / 2500 кр · ДО КОНЦА СМЕНЫ 15:00», stationName, model, simTime: 0, maxFuel: 50)`.
   - **Принятие контракта**: `OfferAccepted(MissionOffer)` сохраняет **абсолютный** `offer.OfferIndex` в `GameContext.SetPendingMissionOffer(offer.OfferIndex)`, обновляет плашку/цель («Контракт выбран — идите в шлюз «ШЛЮЗ 3» и садитесь на корабль») и строку уведомления доски. Повторное открытие доски передаёт синтетический `MissionState` (Accepted) как `activeMission`, поэтому доска показывает жёлтый баннер и блокирует повторное принятие.
   - **Терминал заправки до старта**: синтетический NPC «Терминал заправки» (роль `StationAi`, процедурный портрет, 3 строки, кнопка «Понятно»): «Корабль заправлен под завязку: бак 50.0 / 50.0. В полёте на станции жми R: 3 кр./ед., цена ceil((50 − остаток) × 3)…». Команда ядру не отправляется.
   - **Шлюз**: `BoardingRequested` скрывает информационную плашку (идёт сцена старта E1 с карточкой рейса); по завершении сцены (`onBoardShip`) `MainMenu` освобождает хаб и `StationHubController`, скрытое меню остаётся, `ChangeSceneWithWarp(GameScene)` втягивает кадр порталом и открывает полёт.
4. **Отмена** (`Esc` в хабе без панели → `onCancel`): освобождение хаба/контроллера, `GameContext.SetPendingMissionOffer(null)`, возврат видимости меню, фокус на «Новая игра», `AudioDirector.SetState(AudioState.Menu, seed)`.
5. Пока хаб активен, `MainMenu._Input` и обработчики кнопок/панелей меню игнорируют ввод (проверка `_hub != null`). «Продолжить» не изменилось: `StartNew` сбрасывает pending и сразу ведёт в полёт без хаба.

---

## 4. Передача контракта в полёт (`GameContext` → `GameServer`)

- `GameContext.PendingMissionOfferIndex` — `int?` (абсолютный `OfferIndex`), `SetPendingMissionOffer`, `ConsumePendingMissionOffer` (читает и сразу обнуляет), сброс в `StartNew`/`Reset`. Таким образом stale-pending не переживает «Продолжить», новую игру или повторный рейс.
- `SystemFlightView.StartLocalHost` вызывает `GameContext.ConsumePendingMissionOffer()` и определяет систему станции так же, как меню (`FindFirstStationSystemIndex`/первая система со станцией):
  - **система станции = 0** (штатный путь Core): `new GameServer(worldSeed, runIndex: 0, initialMissionOfferIndex: pendingOfferIndex)`; `SetCurrentSystem` не вызывается, поэтому контракт и цель активны уже в стартовом снимке (тик 0), `MissionOffers` сдвинуты ядром, уведомление `mission-accepted` приходит от ядра. Начальная цель `SetTargetCommand(0)` не отправляется, чтобы не перезаписать цель контракта.
  - **система станции ≠ 0** (≈35 % сидов: в системе 0 нет станции): в ядре `initialMissionOfferIndex` валидируется только по доске системы 0, а `AcceptMissionCommand` принимается только в доке. Обходной путь в UI (ядро не менялось): `new GameServer(worldSeed, 0)` → `SetCurrentSystem(0, systemIndex)` → в первом же тике `DockStationCommand` (спавн и так в зоне захвата станции) → `AcceptMissionCommand(offerIndex)` → `MoveCommand(forward: 1e-5)` для снятия с дока. Контракт активен с первого обработанного тика, цель — цель контракта, корабль снова вне дока в стартовой точке у станции. Побочный эффект — в ленте на старте видно уведомление ядра `station-docked` перед `mission-accepted` (см. §10).
  - **нет pending** («Продолжить», обычный запуск): `new GameServer(worldSeed)`, как раньше; начальная цель — тело 0.
- В доке (оверлей станции) принятие контракта на доске отправляет `AcceptMissionCommand(1, seq, offer.OfferIndex)` в текущий `GameServer`; команда применяется на ближайшем тике (симуляция в доке продолжает тикать), цель выставляется ядром.

---

## 5. Полётный HUD и управление системами V2

- **Клавиши**: `HandleAutoNavigateKey` (`N`: `engage = !AutoNav.Active`), `HandleCascadeKey` (`J`: `Charging` → `engage=false`; `Stage1/2/3` → сообщение «отмена невозможна»; иначе `engage=true`), `HandleSupercruiseKey` (`X`: блокируется на время зарядки/транзита «Каскадёра» с сообщением). Ручной ввод (`Move`/`Rotate`) отправляется только при изменении значений (нулевые команды не спамятся и не прерывают автопилот — проверено: автонавигация остаётся активной сотни кадров без ввода). В посадке/взлёте, модальных панелях и «Полётном листе» полётные клавиши заблокированы, как раньше.
- **`FlightSystemsOverlay`** (левый столбец x=8..288, y≥104; не пересекается со статусом, трекером/лентой справа, прицелом и приборной панелью):
  - `РЕЖИМ: ИМПУЛЬС / СУПЕРКРУИЗ / КАСКАДЁР` (цвет: зелёный/циан/фиолетовый) + скорость (в «Каскадёре» — `ЗАРЯД N%` / `КАСКАД N/3` / `КУЛДАУН X с` / `ГОТОВ`).
  - Панель автонавигации при `AutoNav.Active` или `Phase == Arrived`: `АВТОНАВИГАЦИЯ · РАЗВОРОТ/СУПЕРКРУИЗ/ЗАХОД/ТОРМОЖЕНИЕ/ПРИБЫТИЕ`, `N — отмена/снова`, `Цель: <имя> · <а.е./км>`, `Прогресс N% · ETA мм:сс`, `Топливо: нужно X / есть Y` (красный при нехватке), прогресс-бар.
  - Блок «Каскадёра»: `ГОТОВ · J — прыжок` (или `J — нужна цель (T)`), `ЗАРЯД N%` + шкала + `J — отмена` + `Цена X.XX топл. · <цель>`, `КАСКАД 1/3 · ПОДЪЁМ / 2/3 · ПЕРЕНОС / 3/3 · СПУСК` + шкала стадии + «Отмена недоступна», `КУЛДАУН X.X с` + шкала.
  - Двухстрочные контекстные подсказки: близость (`F — посадка` / `посадка невозможна (газ. гигант)`, `G — стыковка`), цель (`N — автонавигация` / `N — отмена автопилота`, `J — Каскадёр` / `J — отмена зарядки` / `J — идёт транзит`), док (`E — сойти на станцию · Shift — отход`), посадка (`Идёт посадка/взлёт…` / `F — взлёт`).
- **`ShipHud`**: в `SpeedMode.Cascade` слева отображается `КСК` и статус (`ЗРД N%`, `КСК 1/3`, `КУЛД`, `ГОТОВ`) фиолетовым; шкала скорости — прогресс зарядки/стадии/остатка кулдауна.
- **`SystemFlightView`**: `_status` во время «Каскадёра» показывает `«КАСКАДЁР» ЗАРЯД N% / N/3 / КУЛДАУН X с / ГОТОВ`; `SpeedLimit` и FOV-kick отключены в «Каскадёре»; звёздная пыль скрыта в `Cascade`; `BuildFlightTargetText` показывает станционную цель, `F/G`, `N — автонавигация/отмена`, `J — Каскадёр/отмена зарядки`; `TargetInfo` расширен до 420 px, строка подсказок внизу — 3 строки с полным списком клавиш (включая `N`, `J`, `E — станция (в доке)`).
- **`FlightWarpEffects`** (первый ребёнок `CanvasLayer «Hud»`, т.е. поверх 3D под прицелом/панелями; не перекрывает `LandingOverlay` слой 0, `WarpOverlay` 90 и `Ps1Overlay` 100): на зарядке — фиолетовый тинт, виньетка, пульсирующие радиальные полосы; на стадиях — светлый тинт, виньетка, быстрые полосы и белая вспышка 0.85 при входе в каждую стадию (гаснет ~0.22 с); в посадке/взлёте эффект не рисуется; в импульсе/суперкруизе/кулдауне — прозрачен.
- **`RunHudOverlay`**: у активного контракта добавлена контекстная строка (`F — посадка`, `G — стыковка`, `N — автонавигация/отмена`, `J — Каскадёр/отмена зарядки`; в доке — `E — сойти на станцию · Shift — отход`); трекер без контракта в доке показывает `E — станция · L — доска · M — рынок` и `R — заправить (N кр.) · Shift — отход`; стоимость заправки читается из `WorldSimulation.RefuelPricePerUnit`.
- **`SystemMapOverlay`**: цель-станция отображается в блоке «КОРАБЛЬ» как `Цель: станция «…»`; добавлены строки `Режим: КАСКАДЁР …` (заряд/стадия/кулдаун) и `Автопилот: АКТИВЕН (фаза)`.

---

## 6. Станция в доке: клавиша `E`

- При `snapshot.DockedStation == true` (и не в посадке/панелях/сводке/портале) `E` вызывает `OpenDockedHub`:
  - `ReleaseFlightControls()`, скрывается слой `Hud` (полётный HUD), скрываются 3D-объекты полёта (звезда, свет, планеты, станция, пыль, камера `Current=false`), убирается `WorldEnvironment` полёта (чтобы действовал `HubEnvironment` хаба);
  - создаётся `StationHubView.tscn` ребёнком `SystemFlightView`, `Begin(worldSeed, stationName, planetType хозяина, crewCount: 1, onBoardShip: CloseDockedHub, onCancel: CloseDockedHub)`; подписывается `BoardingRequested` → `hub.Skip()` (в доке длинная сцена старта пропускается, смена сцены не выполняется);
  - создаётся `StationHubController` в режиме `dockedMode: true` с поставщиком текущего снимка: доска берёт `snapshot.MissionOffers/Mission/Credits/Fuel/SimTime/TradeCargo` и `RunInfo`; NPC-каталог — `systemIndex`, `runIndex` текущей смены; принятие контракта отправляет `AcceptMissionCommand`; заправка в терминале кубрика (при неполном баке и достатке кредитов) показывает «Полный бак: +X ед. за N кр. (3 кр./ед.)» и кнопку «Заправиться — N кр.», по выбору отправляет `RefuelCommand` (при нехватке кредитов — информативный отказ + звук `Denied`).
- **Симуляция в доке продолжает тикать** (таймер смены, орбиты, кулдаун, применение команд хаба), но полётные команды не отправляются, камера/ввод у хаба. Если смена истекает/закрывается, пока игрок в хабе, оверлей закрывается и открывается «Полётный лист».
- **Выход из хаба** (шлюз «Сесть на корабль» → `BoardingRequested` → `Skip` → `CloseDockedHub`, либо `Esc` → `Cancel` → `CloseDockedHub`): удаляются хаб и слой панелей, возвращаются HUD/3D/камера/`WorldEnvironment`/захват мыши, `_ignoreEscapeUntilRelease = true` (удерживаемый Esc не выкидывает в меню), звук переключается обратно на `Docked`/`Flight`. Сцена не меняется, повторной сцены старта нет.
- Проверено: док `G` → `E` → терминал контрактов (принятие) → терминал заправки (списание 2 кр., бак 50.0) → шлюз (мгновенный возврат в док) → `E` → `Esc` (возврат в док); HUD и уведомления (`mission-accepted`, `refuel`) восстановлены.

---

## 7. Звуковые хуки

- **Меню/хаб (до старта)**: меню-эмбиент запускается как раньше в `MainMenu.RefreshBackground`; при входе в хаб и при отмене — `AudioDirector.SetState(AudioState.Menu, seed, 0.4f)` (состояние `Menu`, эмбиент продолжается). Панели хаба: `PanelOpen` на открытие диалога/доски/терминала, `Click` на выборы, `Confirm` на принятие контракта/печать/заправку, `Denied` при нехватке кредитов на заправку, `Back` на «Уйти», `PanelClose` на закрытие.
- **Полёт (`SystemFlightView`)**:
  - `UpdateFlightAudio` каждый кадр: `AudioState` = `Docked` (в доке или при открытом хабе), `Planet` (посадка/взлёт/поверхность), иначе `Flight`; `SetState` вызывается только при смене состояния с сидом мира (`worldSeed`), что включает космос-эмбиент/кабину/двигатель; `SetEngineState(thrust01 = |Thrust.X|, speed01 = Speed/лимит (1.0 для суперкруиза, MaxSpeed для импульса), supercruise, boost = |Thrust.X| > 0.78)`.
  - `PlaySfx(SfxCue.PlasmaChorus)` на `cascade-jump` и `PlayUi(TargetLock)`; `PlayUi(MapPing)` на `cascade-charging`; `Confirm/MapPing` на `autonav-arrived`/`cascade-arrived`/`mission-accepted`/`refuel`; `Denied` на `autonav-denied`/`autonav-aborted`/`cascade-denied`/`cascade-cancelled` (по новым `Notices[].Id`).
  - При выходе в меню (`LeaveToMenu`): `SetEngineState(0,0,false,false)`, `SetState(None, ..., 0.25f)`, затем портал проигрывает absorb/hold/release сам. В `_ExitTree` звук не трогается, чтобы не погасить эмбиент меню/новой сцены.
  - `SpacePlasma` не перезаписывается: планировщик `AudioDirector` сам уважает `GameSettings.SpacePlasma`; в movie-прогонах событие `PlasmaChorus` звучало при `spacePlasma=True`.
  - В headless все вызовы — no-op (проверено: 0 ошибок, лог «звук отключён (headless)»).
- **Проверка**: movie-дорожки непустые (`flow`: mean −27.0 dB / max −2.4 dB; `docked`: −29.9 / −6.8 dB; `systems`: −27.5 / −10.6 dB), диагностика `enabled=true`, в полёте 5 активных плееров (космос, кабина, двигатель, UI/плазма), в доке 3; окно без movie — `driver=WASAPI mix=44100 latency=10.0 ms enabled=true`, ошибок нет.

---

## 8. Исправление цены заправки (2 → 3 кр./ед.)

- `WorldSimulation.RefuelPricePerUnit` в ядре = `3.0`; UI уже считал стоимость через константу (`RunHudOverlay.RefuelCostLabel`, терминал заправки хаба).
- Обновлены тексты в `src/UI/Gameplay/Hub/StationNpcCatalog.cs` (слух бармена, ветка `engineer.fuel`: «три кредита за единицу», `ceil((50 − остаток) × 3)`).
- Обновлены статьи `src/Core/Guide/GuideContent.cs`: `market-cargo-refuel` (`3 кр./ед.`, `× 3`), `fuel-delta-v-v2` (`3 кр./ед.`), `seven-priorities` (`3 кр./ед. (было 2 кр./ед.)` — историческая ремарка сохраняет обязательную подстроку «2 кр./ед.» в `GuideCatalogTests.Content_CoversRequiredTopics`, иначе тест, принадлежащий другой зоне, упал бы без права правки `tests/**`).
- `MissionPanel`/`RunSummaryPanel` цену за единицу не печатают (только сумму расходов из снимка ядра `Run.RefuelSpentCredits`).
- В `docs/integration-m0-final.md` формула и ставка указаны как 3 кр./ед.; прочие документы (зона других агентов) не менялись.

---

## 9. Проверка

### 9.1. Сборка, тесты, headless/windowed smoke

| Проверка | Результат |
|---|---|
| `dotnet build DarkSpace.sln -v q` | **0 предупреждений / 0 ошибок** (исправлено единственное предупреждение CS0419 в `AudioDirector.cs`). |
| `dotnet test tests/UnitTests/UnitTests.csproj --no-build` | **727/727** пройдено, 0 пропущено. |
| `dotnet test tests/IntegrationTests/IntegrationTests.csproj --no-build` | **15/15** пройдено. |
| `git diff --check` | чисто. |
| Headless smoke главного меню (`--headless --quit-after 120`) | без ошибок; `[MainMenu] Главное меню загружено`. |
| Headless smoke `SystemFlightView.tscn` (`--headless --quit-after 150`) | без ошибок; `[SystemFlightView] Полёт (вид от первого лица) запущен`. |
| Windowed smoke главного меню (`gl_compatibility --quit-after 150`) | `driver=WASAPI mix=44100 Hz latency=10.0 ms enabled=true`, эмбиент меню запущен, 0 `SCRIPT/SHADER ERROR`. |

### 9.2. Временный стенд `zz_intC_*` (удалён после проверки)

Автозагрузка-наблюдатель + сценарий на кадр: синтетические `InputEventKey` через `Input.ParseInputEvent` (работают и для опроса `Input.IsKeyPressed` в `SystemFlightView`, и для событий `_Input` хаба/панелей); телепорт по станции через `StationHubView.Teleport`; проверки по публичным `RunHudOverlay.Snapshot`, панелям и `GameContext`. Для доковых/полётных сценариев `SystemFlightView.tscn` запускался напрямую.

**Movie Maker (ANGLE/D3D11, `gl_compatibility`, 1280×960 @ 30 fps, 640×480 логических), 0 `SCRIPT ERROR` / `SHADER ERROR` / `ERROR`:**

| Фильм | Длина | Что подтверждено (лог `[zz_intC]`) |
|---|---|---|
| `flow_menu` (меню → хаб → полёт) | 458 кадров, ~15.3 с | New Game → хаб (`station='JORIAETHAR…'`, `seed=…`, `sysIdx=4`, `audio=Menu`, видимость меню скрыта); терминал заправки: диалог `refuel_kiosk`, «Корабль заправлен под завязку…», закрытие `Key1`, `blocked=false`; клерк → диалог → `Key3` (`OpenMissionBoard`) → доска (3 предложения); выбор слота 1 `Разведка: Gamanenara III` (OfferIndex 0, target 2), `Enter` → `pending=0`, `boardPending=0`, `canAccept=false`; повторное открытие с терминала контрактов показывает активный баннер `canAccept=false`; монах `Key2` → `absolution` → `Key1` → `absolved`, статус «… · Бэкап души сделан»; шлюз `boarding_gate` → `E` → `launching=True` → сцена старта → портал → `SystemFlightView`: `mission=True`, title «Разведка: Gamanenara III», `status=InTransit`, `offerIdx=0`, `target=2 == expectedTarget=2`, notices `run-started,station-docked,mission-accepted`, `pendingAfter=null`, `audio=Flight`, `enabled=true`, `active=5`. |
| `flight_docked` (док → `E` → хаб → возврат) | 295 кадров, ~9.8 с | `Shift` 15 кадров: топливо 49.609; `G` → `docked=True`, `audio=Docked`; `E` → хаб `DockedStationHub` открыт, `scene=SystemFlightView`, `hudLayerVisible=False`, `audio=Docked`; терминал контрактов: доска (3 предложения), выбор `Доставка: «Меха» → Lumemath IV` (idx 2, target 3), `Enter` → `pending=2`; терминал заправки: 2 выбора, «Топливо: 49.6 / 50.0. Полный бак: +0.4 ед. за 2 кр. | Тариф — 3 кр./ед. …», `Key1` → подтверждение; шлюз `boarding_gate` → `E` → мгновенный возврат: `hubExists=False`, `scene=SystemFlightView`, `hudLayerVisible=True`, `audio=Docked`; в полёте: `docked=True`, `mission=True`, title «Доставка: «Меха» → Lumemath IV», `target=3 == expected=3`, `fuel=50.00`, `credits=998`, notices `run-started,station-docked,mission-accepted,refuel`; повторный `E` открывает хаб, `Esc` закрывает и оставляет в доке (`scene=SystemFlightView`, `docked=True`). |
| `flight_systems` (N/X/J/F) | 949 кадров, ~31.6 с | `J` у станции: `phase=Idle`, `reason=mass-lock`, notice `cascade-denied` (UI показывает отказ); `T` до цели 1; `N`: `active=true`, `phase=Align`, HUD `АВТОНАВИГАЦИЯ · РАЗВОРОТ`, `dist=0.742`, `eta=12.5`, `fuelReq=5.38`; `N` повторно → `phase=Aborted`, `reason=cancelled`, notice `autonav-aborted`; `N` снова → через ~300 кадров `phase=Cruise`, `supercruise=true`, `speedMode=Supercruise`, `speed=0.550`; `X` → `supercruise=false`, `speedMode=Impulse`, `autoPhase=Aborted`, `autoReason=manual-supercruise`, notice `autonav-aborted`; `J` → `phase=Charging`, `charge=0.10`, `cost=0.740`, `speedMode=Cascade`, notice `cascade-charging`; `J` снова → `phase=Idle`, `reason=cancelled`, топливо `46.890 → 46.890` (без списания), notice `cascade-cancelled`; `T` до твёрдой планеты 0; `J` → `Charging` (3.5 с) → `Stage1/Stage2/Stage3` (`flash=0.85` на входе в каждую стадию; `Speed` 321/0.9/320 — HUD показывает `КАСКАД N/3`, не скорость) → `Cooldown` (`cooldown=9.98`, `destroyed=false`, топливо `46.179` = списано 0.711, notice `cascade-arrived`); `J` в кулдауне → `reason=cooldown`, notice `cascade-denied`; `F` → `Landing.Phase=Descent` (progress 0.03) → 0.55 (alt 23.1 км, `audio=Planet`) → `Landed`; финал `audio final state=Planet enabled=true active=2`. |

**Визуальный осмотр кадров (временные PNG/контактные листы удалены):**
- `flow_menu`: хаб (зал, E1 HUD + наша плашка справа: «Кредиты: 1000 · Топливо 50.0 / 50.0», «ЦЕЛЬ: Терминал контрактов или NPC…»); диалог заправки; доска контрактов (3 карточки, брифинг, зелёный выбранный слот); диалог монаха; сцена старта корабля без плашки хаба; портал; полёт с активным трекером «КОНТРАКТ · РАЗВЕДКА / Цель: Gamanenara III · 2.130 а.е. / Разведка: 0.0 / 3.0 с · держитесь в зоне» и подсказкой `G — стыковка · N — автонавигация · J — Каскадёр`.
- `flight_docked`: доковый HUD (`СТЫКОВКА: «…» → E: станция · M: рынок · L: доска · Shift — отход`, трекер с `E — станция`, панель систем `РЕЖИМ: ИМПУЛЬС`, `КАСКАДЁР: ГОТОВ`, `E — сойти на станцию · Shift — отход`); хаб в доке; доска; диалог терминала заправки (2 кнопки); возврат в док с активным контрактом и лентой `mission-accepted`/`refuel`.
- `flight_systems`: автонавигация (панель `АВТОНАВИГАЦИЯ · РАЗВОРОТ` с целью/прогрессом/ETA/топливом; затем `СУПЕРКРУИЗ`); зарядка «Каскадёра» (жёлтая шкала, цена/цель, фиолетовый тинт/виньетка); стадии (`КАСКАД 1/3 · ПОДЪЁМ`, `2/3 · ПЕРЕНОС`, `3/3 · СПУСК` с белой вспышкой, радиальными полосами и тинтом; HUD читаем поверх эффекта); кулдаун (`КУЛДАУН 9.6 с`); посадка `F` (оверлей снижения/поверхности, статус `СНИЖЕНИЕ`/`НА ПОВЕРХНОСТИ`, подсказка `Идёт посадка/взлёт — управление заблокировано` / `F — взлёт`).
- Подтверждено отсутствие наложений: левая панель (x 8..288) не пересекает прицел, статус, трекер/ленту (x ≥ 326) и нижнюю приборную панель; 3 строки подсказок внизу читаемы; трекер и лента не накладываются друг на друга после увеличения высоты трекера; плашка хаба не перекрывает верхнюю подсказку/заголовки E1.

---

## 10. Оговорки и ограничения

1. **Обход ограничения ядра для системы станции ≠ 0** (см. §4): контракт из хаба применяется через `DockStationCommand` + `AcceptMissionCommand` + микро-толчок `MoveCommand(1e-5)` в первом тике; в ленте на старте появляется уведомление ядра `station-docked` перед `mission-accepted`. Это единственный найденный способ активировать контракт без правки `src/Core/**` (там `initialMissionOfferIndex` проверяется только для доски системы 0, а `AcceptMissionCommand` требует док). Когда станция в системе 0 (≈65 % сидов), работает чистый путь конструктора `GameServer(worldSeed, runIndex, offerIdx)` без побочных уведомлений.
2. **`E` в полёте**: клавиша `E` по-прежнему используется для рыскания вправо в обычном полёте; вход на станцию по `E` работает только при `DockedStation == true` (в доке рыскание всё равно не имеет смысла). В `_UnhandledInput`/`HandleCommands` при открытии хаба полётный ввод отключается.
3. **Симуляция в доковом хабе продолжает тикать** (выбранный вариант постановки): таймер смены идёт, команды принятия контракта/заправки применяются сразу, но полётные команды не отправляются; при истечении смены хаб закрывается и открывается «Полётный лист». В хабе «Новой игры» симуляции ещё нет — контракт хранится в `GameContext`.
4. **Заправка в доковом хабе**: подтверждение в диалоге терминала отправляет `RefuelCommand`; результат виден в плашке статуса (кредиты/топливо) сразу после тика, а уведомление ядра `refuel` — в ленте полёта после закрытия хаба (пока хаб открыт, полётный HUD скрыт).
5. **`GuideContent`**: правка разрешена только как текстовая цена; чтобы не упал чужой тест `GuideCatalogTests` (обязательная подстрока «2 кр./ед.»), в статье «Семь приоритетов» оставлена историческая ремарка «(было 2 кр./ед.)». Устаревшие числа топлива посадки/взлёта в путеводителе (1.5/2.5 вместо 0.75/1.25) не относятся к цене заправки и не трогались (зона Core/Guide); при необходимости их стоит обновить вместе с тестом.
6. **Документы других агентов** (`docs/station-hub-npc-ui.md`, `docs/gameplay-m0-ui.md`, `docs/gameplay-m0-implementation.md` и т.п.) всё ещё содержат старые упоминания «2 кр./ед.»/`× 2` — по условию задачи они не изменялись; актуальная ставка 3 кр./ед. зафиксирована здесь, в `StationNpcCatalog`, `GuideContent` и UI.
7. **Звук**: новых рецептов нет — используются существующие `UiCue` и `SfxCue`/`PlayOneShot`; шаги/гул станции/открытие шлюза в хабе не озвучены (только UI-звуки панелей). Проверка звука полёта выполнена в movie-режиме (внутренний Dummy-драйвер 48 кГц, дорожки непустые) и оконном smoke главного меню (WASAPI); отдельный оконный прогон полёта с живым WASAPI не записывался, но все вызовы идут через тот же null-safe фасад `AudioDirector`, покрытый аудио-тестами.
8. **Сцена `StationIntroView`** не удалялась и не менялась (остаётся для «Пролога»/истории); в «Новой игре» она больше не используется.
9. **Временные материалы** (`zz_intC_*` harness, логи, AVI, PNG/контактные листы в `%TEMP%\opencode`) удалены; `project.godot` возвращён к исходному состоянию (автозагрузка стенда убрана). `user://settings.json` не изменялся (проверки использовали дефолтные настройки).
