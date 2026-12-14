# Интеграция звука: точки событий, `AudioDirector`, настройки и поэтапный план

> **Статус:** проектный документ (аудит + спецификация интеграции). Код, сцены, шейдеры, тесты и
> конфиги не изменялись. Дата аудита: 2026-12-14.
>
> **Роль документа.** Владелец хочет процедурный звук «везде»: портал/переходы, меню, UI, геймплей,
> эмбиент, планеты, посадка. Космос при этом должен быть тихим (допустим тонкий слой «научной
> сонификации» — плазменные частоты в духе NASA). Параллельные агенты готовят:
> `docs/audio-architecture.md` (движок/синтез/шины) и `docs/audio-soundscape.md` (рецепты и категории
> кью). **Этот документ — про интеграцию событий:** где именно в текущем коде должен срабатывать звук,
> API сервиса `AudioDirector`, настройки/персистентность, аудио-машина переходов, тесты и поэтапный
> rollout. На момент аудита файлов `docs/audio-architecture.md` и `docs/audio-soundscape.md` в
> `docs/` ещё нет; имена кью ниже — рабочие (интеграционные алиасы), перед реализацией их нужно
> свести с таксономией `audio-soundscape.md` (см. §2.4).

---

## 0. Краткие выводы аудита (TL;DR)

1. **Звука в коде нет вообще.** В `src/` нет ни одного `AudioStreamPlayer`, `AudioStreamGenerator`,
   `AudioServer.*` или `AudioStreamWav` (проверено поиском по `src/`). `project.godot` не содержит
   `[audio]` и аудио-autoload'ов; `[autoload]` — только `Ps1Overlay` и `WarpOverlay`
   (`project.godot:34-37`).
2. **`PsxMenuButton`** уже даёт готовую точку для hover/навигации: `FocusEntered`/`MouseEntered`
   (`PsxMenuButton.cs:94-97`) сходятся в `RefreshHighlight()` (`:165-195`), который срабатывает
   **только на смене** состояния подсветки (ранний выход `:168-171`). Клик (`Pressed`/`ButtonDown`)
   внутри кнопки не обрабатывается — сигнал навешивают хосты (`MainMenu.WireButtons`, `:89-106`;
   `SettingsPanel.WireButtons`, `:193-201`).
3. **`SettingsPanel` есть только в главном меню** (создаётся в `MainMenu._Ready`, `:65-66`). В полёте
   настроек нет: `Esc` в полёте сразу уводит в меню через портал (`SystemFlightView.cs:560-575`).
   **Персистентности настроек нет никакой:** `SpinEnabled`/`StarsEnabled` — поля в памяти
   (`SettingsPanel.cs:74-75`) со сбросом в `true`; PS1-эффект живёт в autoload'е; полноэкранный режим
   читается из `DisplayServer` (`:280-284`). Ни `ConfigFile`, ни `user://settings*` в проекте нет.
4. **`WarpOverlay` — autoload (`/root/WarpOverlay`) с явными фазами** `Absorbing → Holding → Releasing`
   (`WarpOverlay.cs:57-63`, `_Process` `:169-251`). Идеальные точки хука: `StartAbsorbPhase()`
   (`:386-404`), переход `Absorbing→Holding` с вызовом `onPeak/onOpaque` (`:183-202`),
   `BeginReleasePhase()` (`:406-413`), `ResetPlayback()` (`:465-490`). Важно: `BeginAbsorb()` +
   `SwapSceneAndRelease()`/`Release()` (Continue, `MainMenu.cs:219-246`) держит `Holding` **сколько
   угодно долго** (`_holdIndefinitely`, `WarpOverlay.cs:299`, `:214-219`), а при ошибке загрузки
   вызывается `Release(0.2f)` без смены сцены (`MainMenu.cs:244`) — это «абортивный» release без
   boom.
5. **Смена сцены на пике портала:** `ChangeSceneAbsorb` (`:309-327`) в `onPeak` вызывает
   `SwapScene` (`:453-463`), `ChangeSceneToFile` выполняется **синхронно в том же кадре**, `_Ready`
   новой сцены отрабатывает под непрозрачным порталом (подтверждено `docs/portal-transition-feasibility.md`
   §3.2). Значит: `AudioDirector` обязан быть отдельным autoload'ом (его плееры не умрут вместе со
   старой сценой), а новая сцена в `_Ready` лишь **заказывает** эмбиент, который реально проявляется
   на фазе release.
6. **Управление полётом — опрос клавиш, а не события:** `HandleCommands()` (`SystemFlightView.cs:631-833`)
   использует `PressedOnce(Key)` (`:926-942`) поверх `Input.IsKeyPressed`; события мыши идут через
   `_UnhandledInput` (`:615-629`). Все действия (рынок, карта, ПК, путеводитель, `T/F/G/X/M`) —
   в одном методе, что упрощает расстановку хуков.
7. **Ядро молча отклоняет команды.** `ApplySupercruise` (`WorldSimulation.cs:893-930`), `ApplyDock`
   (`:966-988`), `ApplyDockStation` (`:990-1008`), `ApplyBuyCommodity` (`:1010-1041`),
   `ApplySellCommodity` (`:1043-1070`) при отказе просто `return` — в `SimulationSnapshot`
   (`SimulationSnapshot.cs:46-77`) нет поля «причина отказа» и нет ленты `Notices`. Значит, для
   звуков «отказано» (`UI_Denied`) представление должно **предпроверять условие по снимку и модели**
   (как уже делает `UpdateHud`, `SystemFlightView.cs:1132-1171`), либо позже в ядре появится
   `Notice`/`LastRejectReason` (это же предлагает `docs/landing-plan.md` §2.4).
8. **Суперкруиз (`X`):** включение может быть отклонено (уничтожен, состыкован, топливо `<= 0`,
   уже активен, не `EliteAligned`, внутри 16-SU тормозного конверта — `WorldSimulation.cs:914-925`);
   автосброс при топливе 0 или входе в конверт (`:637-650`). Ручной сброс игроком и автосброс надо
   различать: вид знает, нажимал ли игрок `X` в этом кадре (`:806-810`).
9. **Стыковка/отстыковка:** `DockedStation` и `DockedBodyIndex` — поля снимка; фронты легко ловить в
   `UpdateHud` (`:1132-1142`). Отход от станции — любая тяга вперёд по `MoveCommand`
   (`WorldSimulation.cs:948-954`), отход от планеты — любая тяга (`:940-946`).
10. **Бортовой ПК «Архитектор-16»** (`SystemFlightView.cs:720-757`) уже отдаёт в снимке всё для
    звуковой обратной связи: `Archi16Snapshot` (`Halted`, `Faulted`, `Alarm`, `ChargeEnabled`,
    `JumpCharge` 0..1000, `Cycles`, `LoadedProgramName` — см. `ComputerPanel.cs:244-266`).
11. **Путеводитель** (`GuidePanel`) — чистое рисование; клавиши ему передаёт хост через `HandleKey`
    (`GuidePanel.cs:273-281`) из `MainMenu._Input` (`:148-170`) и `SystemFlightView.HandleCommands`
    (`:694-718`). Звуковые хуки логичнее ставить внутри методов `GuidePanel` (`Open`, `Close`,
    `MoveListSelection`, `SetFocus`, `OpenEntry`, `BackToList`, `TryPreorder`, `_Process` — окончание
    шуточной загрузки 1.2 с, `:142`, `:218-228`), чтобы не дублировать в двух хостах.
12. **RDP/dummy-драйвер:** по `MEMORY.md:583-584` под RDP WASAPI не инициализируется и Godot уходит
    на dummy-драйвер звука. Headless-тесты и CI тоже без аудиоустройства. `AudioDirector` обязан быть
    полностью no-op (с одной строкой в лог) при `headless`/`Dummy`-драйвере и при отсутствии
    autoload'а, не создавая генераторов и не мешая смене сцен.

---

## 1. Карта текущих сцен, переходов и autoload'ов

```
project.godot [autoload]
  Ps1Overlay  (CanvasLayer 100)  — постобработка, всегда поверх
  WarpOverlay (CanvasLayer 90)   — портал перехода, ProcessMode=Always
  [предлагается] AudioDirector (Node) — звук, ProcessMode=Always, шины, пул плееров

Сцены (main_scene = MainMenu.tscn):
  MainMenu.tscn  ──New Game / Continue──► SystemFlightView.tscn   (ChangeSceneAbsorb / BeginAbsorb+SwapSceneAndRelease)
  SystemFlightView.tscn ──Esc (нет модалок)──► MainMenu.tscn      (ChangeSceneAbsorb)
  UniverseOverview.tscn ──Кнопка «Назад»──► MainMenu.tscn         (ChangeSceneAbsorb)
  StarSystemView.tscn ──Esc──► MainMenu.tscn                      (ChangeSceneAbsorb)
  SettingsPanel.tscn, GuidePanel.tscn — инстанцируются как дети (в меню; GuidePanel также в Hud полёта)
  MarketPanel, ComputerPanel, SystemMapOverlay — узлы внутри SystemFlightView.tscn (Hud/...)
```

Все переходы уже идут через `WarpOverlay.ChangeSceneAbsorb` / `BeginAbsorb`+`SwapSceneAndRelease` /
`Release` (`MainMenu.cs:197-207, 219-246`; `SystemFlightView.cs:569-573`;
`UniverseOverview.cs:69-73`; `StarSystemView.cs:354-358`). Это единая «воронка» для звука перехода:
отдельных аудио-хуков в четырёх сценах не нужно — достаточно 4–5 вызовов внутри `WarpOverlay`.

---

## 2. Реестр событий: где и какой звук должен срабатывать

Обозначения в колонке «Параметры»: `vol` — линейная громкость 0..1 (до шины и мастера), `pitch` —
множитель высоты тона, «throttle N ms» — минимальный интервал между повторными срабатываниями.
Категории кью: **UI** (шина `UI`), **SFX** (шина `SFX`), **Portal** (шина `SFX`, с duck'ом
`Ambience`/`Music`), **Engine** (шина `Engine` — подшина `SFX` или отдельная, см. §4.1),
**Ambience** (шина `Ambience`), **Music** (шина `Music` — задел под процедурную музыку/скор).

### 2.1. Главное меню и кнопки

| Событие | Файл/класс и метод (строки) | Кью (категория) | Параметры триггера | Заметки |
|---|---|---|---|---|
| Подсветка кнопки (фокус клавиатурой или наведение мыши) | `PsxMenuButton.RefreshHighlight` (`src/UI/Widgets/PsxMenuButton.cs:165-195`), вызывается из `OnFocusEntered` (`:141-145`) и `OnMouseEntered` (`:153-157`) | `UI_Hover` (UI) | `vol 0.45`, `pitch 1.0 ± 0.02`, throttle 40 ms | Играть только при переходе `highlighted` в `true` и `animate == true`. Вызовы из `_Draw` (`:125-128`) идут с `animate:false` — иначе кнопка «пикнет» при включении под курсором. Мышь на уже сфокусированной кнопке не даёт повтора (`:168-171`). |
| Нажатие кнопки (мышь/Enter/Space) | Добавить в `PsxMenuButton._Ready` (`:83-101`): `ButtonDown += () => AudioDirector.PlayUi(UiCue.Click)` либо `Pressed` | `UI_Click` (UI) | `vol 0.8`, `pitch 1.0` | `ButtonDown` отзывчивее (срабатывает в момент нажатия); `Pressed` — по отпусканию/подтверждению. Кнопка disabled сигналов не шлёт. Покрывает все `PsxMenuButton` в меню и, при желании, в будущих панелях. |
| «Новая игра» | `MainMenu.WireButtons` (`:91`), `OnNewGame` (`:185-195`), `ChangeSceneWithWarp` (`:197-207`) → `WarpOverlay.ChangeSceneAbsorb` (`WarpOverlay.cs:309-327`) | Клик — из кнопки; далее `PORTAL_Absorb_Riser` → `PORTAL_Hold_Drone` → `PORTAL_Release_Boom` | См. §5 | Сначала генерируется сид, `GameContext.StartNew(seed)` (`:192-193`), затем портал. `_settingsPanel/_guidePanel` не должны быть открыты (`:187`). |
| «Продолжить» (успех) | `MainMenu.WireButtons` (`:92`), `OnContinue` (`:209-217`), `ContinueAsync` (`:219-246`) | Portal: `Absorb → Hold → Release_Boom` | `BeginAbsorb(0.35)` (`:222`), загрузка во время hold, `SwapSceneAndRelease` (`:236`) | Поглощение стартует **до** `await LoadAsync()` — меню «съедается» сразу. Hold длится, пока грузится сейв. |
| «Продолжить» (ошибка загрузки) | `MainMenu.ContinueAsync` (`:241-245`): `Log.Warning`, `_warp.Release(0.2f)` | `PORTAL_Release_Abort` + `UI_Denied` (мягкий) | `vol 0.7`, release 0.2 с | Boom не играть; вернуть эмбиент меню. `UpdateContinueAvailability` (`:248-252`) прячет кнопку только при отсутствии файла; битый сейв возможен. |
| «Продолжить» disabled | `UpdateContinueAvailability` (`:248-252`) | — | — | Кнопка disabled: hover/click не срабатывают (`PsxMenuButton._Draw`, `:104-129`). Отдельный звук не нужен. |
| «Путеводитель» открыть/закрыть | `MainMenu.WireButtons` (`:93`), `OnGuide` (`:126-145`) | `UI_Panel_Open` / `UI_Panel_Close` (UI) + duck `Ambience` −4 дБ | `vol 0.8` | При открытии Guide из открытых Settings панель настроек закрывается без сигнала (`:139-142`) — не играть двойной «close+open», только `Open`. |
| «Настройки» открыть/закрыть | `MainMenu.WireButtons` (`:94`), `OnSettings` (`:108-124`) | `UI_Panel_Open` / `UI_Panel_Close` + duck `Ambience` −4 дБ | `vol 0.8` | Симметрично `OnGuide` (`:121-122`). |
| Закрытие путеводителя клавишей H / F1 / Esc | `MainMenu._Input` (`:148-170`, закрытие `:159-161`) | `UI_Panel_Close` + `UI_Back` (или один `UI_Close`) | `vol 0.7` | Клавиатура при открытом Guide гасится до GUI (`SetInputAsHandled`, `:168`). |
| «Выход» | `MainMenu.WireButtons` (`:95-101`) | `UI_Back`/`UI_PowerOff`, затем `StopAll(0.15f)` | fade 0.15 с | Сейчас `GetTree().Quit()` мгновенный (`:99`). Чтобы хвост не обрезался: fade → таймер 0.12–0.15 с → `Quit()`, либо принять обрыв (не критично). Защита `!_warp.IsTransitioning` (`:97`). |
| Перегенерация фона «Другая планета» | `SettingsPanel.OnRerollPressed` (`:275-278`) → сигнал `RerollRequested` → `MainMenu.WireButtons` (`:105`) → `RefreshBackground` (`:258-275`) | `UI_Reroll` (UI) + `AMB_Menu_Planet` кроссфейд на новый сид | Кроссфейд 0.8–1.0 с; сид = `planet.Seed`, тип = `planet.Type` | `RefreshBackground` выбирает случайную систему/планету и заново применяет шейдер (`ApplyPlanet`, `:277-297`). Эмбиент меню должен пересчитаться от нового `planet.Seed`/`planet.Type` (см. §5.1). |
| Тумблер «Вращение планеты» | `SettingsPanel.OnSpinToggled` (`:243-247`) → `SpinToggled` → `MainMenu.cs:103` | `UI_Toggle_On/Off` (UI) | `vol 0.7` | На звук не влияет (визуальный параметр шейдера). |
| Тумблер «Звёзды» | `SettingsPanel.OnStarsToggled` (`:249-253`) → `MainMenu.cs:104` | `UI_Toggle_On/Off` (UI) | `vol 0.7` | — |
| Тумблер «PS1-эффект» | `SettingsPanel.OnPs1Toggled` (`:255-261`) | `UI_Toggle_On/Off` (UI) | `vol 0.7` | Состояние уходит в `Ps1Overlay.EffectEnabled` (`Ps1Overlay.cs:49-53`) — аудио не затрагивает. |
| Тумблер «Полноэкранный режим» | `SettingsPanel.OnFullscreenToggled` (`:263-273`) | `UI_Toggle_On/Off` (UI) | `vol 0.7` | Смена режима окна может перезапустить аудиоустройство/изменить задержку — звук лучше проиграть **до** `WindowSetMode` или отложенно на кадр; проверить, что шины/volume не слетели. |
| Закрытие настроек (кнопка «Закрыть» / Esc) | `SettingsPanel.WireButtons` (`:200`), `_UnhandledInput` (`:159-168`) → `Dismiss` (`:237-241`) → сигнал `Closed` | `UI_Panel_Close` (UI) | `vol 0.7` | `SettingsPanel.Close()` (`:153-156`) сигнала не шлёт — вызывается хостом при переключении панелей. |
| Открытие/закрытие `SettingsPanel` как таковое | `SettingsPanel.Open` (`:144-148`), `Close` (`:153-156`), `Dismiss` (`:237-241`) | `UI_Panel_Open` / `UI_Panel_Close` | — | Рекомендация: играть `Open` в `Open()`, `Close` — в `Dismiss()` (и в `Close()` только если он не вызван из `OnGuide/OnSettings` при переключении). Проще — в хосте. |
| Появление меню (эмбиент) | `MainMenu._Ready` (`:48-87`), `RefreshBackground` (`:258-275`) | `AMB_Menu_Planet` (Ambience) | Сид планеты/тип; fade-in 1.0 с; `vol 1.0` шины | После портала из игры/при старте приложения. Зависит от `planet.Type` (палитра/настроение) и `_backgroundSeed` (`:260`). |

### 2.2. Путеводитель (`GuidePanel`, используется в меню и в полёте)

Хосты: `MainMenu._Input` (`MainMenu.cs:148-170`) и `SystemFlightView.HandleCommands` (`:694-718`).
`GuidePanel` не обрабатывает закрытие (H/F1/Esc) и мышь — только `HandleKey(Key)` (`:273-281`).

| Событие | Файл/класс и метод (строки) | Кью (категория) | Параметры триггера | Заметки |
|---|---|---|---|---|
| Открытие панели | `GuidePanel.Open` (`:238-248`); хосты: `MainMenu.OnGuide` (`:144`), `SystemFlightView` (`:769-776`) | `UI_Panel_Open` (UI) + лёгкий «терминальный» boot-chirp | `vol 0.8`; duck `Ambience`/`Engine` −6 дБ | В полёте `ReleaseFlightControls()` (`:771`) уже гасит тягу. |
| Закрытие | `GuidePanel.Close` (`:254-257`); хосты: `MainMenu._Input` (`:161`), `SystemFlightView` (`:701-702`) | `UI_Panel_Close` (UI) + unduck | `vol 0.7` | — |
| Перемещение выбора в списке (↑/↓/W/S/PgUp/PgDn) | `GuidePanel.MoveListSelection` (`:391-427`), вызов из `HandleListKey` (`:329-342`) | `UI_Select` (UI) | `vol 0.5`, throttle 50 ms | Метод возвращает `true` даже когда выбор упёрся в границу и не изменился (`:401-412`, `:423`) — звук только при фактической смене индекса. |
| Переключение колонки/фокуса (←/→/Tab) | `GuidePanel.SetFocus` (`:429-444`), `HandleListKey` (`:343-348`) | `UI_Tab` (UI) | `vol 0.5`, throttle 50 ms | Если фокус не изменился — не играть. |
| Enter/Space в списке: переход к статьям или открытие статьи | `GuidePanel.ActivateListSelection` (`:446-464`), `OpenEntry` (`:466-473`) | `UI_Confirm` (UI); для DLC-тизера — старт `GUIDE_Teaser_Load` | `vol 0.7` | В ветке `!_focusEntries` (`:448-455`) — просто смена фокуса, звук `UI_Tab`. |
| Возврат из статьи в список (←/Backspace) | `GuidePanel.HandleArticleKey` (`:362-365`) → `BackToList` (`:475-483`) | `UI_Back` (UI) | `vol 0.7` | — |
| Прокрутка статьи (↑/↓/W/S/Right/PgUp/PgDn) | `GuidePanel.ScrollArticle` (`:485-489`), `HandleArticleKey` (`:366-380`) | `UI_ScrollTick` (UI, опционально) | `vol 0.25`, throttle 60 ms | Только если `_scroll` реально изменился (клампится `:487`). Можно пропустить в Phase 1. |
| Шуточная «загрузка» DLC-тизера (1.2 с) | `OpenEntry` (`:466-473`) ставит `_teaserLoading`; `_Process` (`:218-228`), константа `TeaserLoadSeconds = 1.2f` (`:142`) | `GUIDE_Teaser_Modem` (SFX, loop 1.2 с) → по завершении `GUIDE_Teaser_Complete` (SFX) | Длительность ровно 1.2 с; финальный стингер — обрыв связи/«DLC» | Прогресс рисуется в `DrawTeaserLoading` (`:1167-1208`). Если панель закрыли раньше — оборвать цикл. |
| «Предзаказ» DLC (Enter/Space после загрузки) | `GuidePanel.TryPreorder` (`:491-501`) | `GUIDE_Preorder` (SFX) | `vol 0.8`; `pitch 1.0 + 0.03 * (_preorders-1)` | Пока `_teaserLoading` — ранний выход (`:493-496`), звук не играет. Счётчик `_preorders` растёт (`:498`). |
| Закрытие по H/F1/Esc в полёте | `SystemFlightView.HandleCommands` (`:695-718`) | `UI_Panel_Close` | — | Хост вызывает `_guidePanel.Close()` (`:702`) и `_ignoreEscapeUntilRelease = true` (`:699`). |

### 2.3. Полёт (`SystemFlightView`, `SystemWorldSimulation`/`WorldSimulation`, `SimulationSnapshot`)

Все действия — в `HandleCommands()` (`SystemFlightView.cs:631-833`), кроме `Esc` (в `_Process`,
`:553-575`) и мыши (`_UnhandledInput`, `:615-629`). Снимок обновляется в `_Process` (`:599-611`):
`_computerPanel.Snapshot = s; _mapOverlay.Snapshot = s; ... UpdateHud(s)` (`:605-611`). Фронты
состояний (`Supercruise`, `DockedStation`, `DockedBodyIndex`, `Destroyed`, `Computer.*`, `Fuel`)
удобнее всего обрабатывать в одном месте — в `FlightAudioTracker.Update(s, ...)`, вызываемом из
`_Process` после получения `s` (см. §4.5).

#### 2.3.1. Ввод и действия пилота

| Событие | Файл/класс и метод (строки) | Кью (категория) | Параметры триггера | Заметки |
|---|---|---|---|---|
| Тяга (Shift/Space +1, Ctrl −1) | `ReadThrust` (`:888-911`), отправка `MoveCommand` (`:827-832`); `s.Thrust.X` / `_thrustLevel` | `ENGINE_Loop` (Engine/Ambience-слой) — непрерывно | Каждый кадр `SetEngineState(thrust01 = abs(s.Thrust.X), speed01, supercruise, boost:false, fa:true)`; сглаживание внутри `AudioDirector` (τ тяги ≈ 0.12 с) | `_thrustLevel` уже сглажен (`ThrustResponse = 9.0`, `:56`, `:903-908`). Дискретный звук не нужен; опционально `ENGINE_Ignite_Puff` при выходе тяги из нуля после простоя > 0.3 с (тихо, `vol 0.3`). |
| Вращение (W/S/A/D/Q/E/стрелки, мышь) | `ReadRotation` (`:846-886`), `_UnhandledInput` (`:615-629`, импульс `_mouseRotation` гаснет `:584-588`), `RotateCommand` (`:820-825`) | RCS-шипение/скрип кабины (Engine, опционально) | `angular01 = clamp(|s.AngularVelocity| / ω_ref)` в том же `SetEngineState` (или отдельный параметр) | Необязательный тонкий слой; камера уже трясётся от угловой скорости и перегрузки (`UpdateCamera`, `:995-1001`). |
| `T` — циклический выбор цели | `PressedOnce(Key.T)` (`:791-794`) → `CycleTarget` (`:913-924`) → `SetTargetCommand` | `SFX_Target_Cycle` (SFX) | `vol 0.6`, `pitch 1.0 + 0.02 * (next)` (сонар-подобный тик), throttle 60 ms | `SetTargetCommand` ядро применяет всегда, если индекс валиден (`WorldSimulation.cs:959-964`). |
| `F` — посадка на планету (запрос) | `PressedOnce(Key.F)` (`:796-799`) → `DockCommand` (`WorldSimulation.cs:966-988`) | Успех: `SFX_Dock_Planet` (SFX); отказ: `UI_Denied` (UI) | Успех/отказ определять по следующему снимку (`s.DockedBodyIndex` стал `== TargetBodyIndex`) или предпроверкой: `TargetBodyIndex >= 0 && _model.DistanceToBody(TargetBodyIndex, s.Position, s.SimTime) <= _model.DockRadius(TargetBodyIndex)` | Условие успеха в ядре: `TargetBodyIndex` валиден и дистанция `<= DockRadius` (`:968-974`). В `UpdateHud` уже показывается подсказка «→ F: посадка» при том же условии (`:1163-1166`). При отказе сейчас **нет тоста** — звук `UI_Denied` (throttle 250 ms) остаётся единственной обратной связью. |
| Посадка на планету совершена | Фронт `s.DockedBodyIndex`: `−1 → i`; `UpdateHud` (`:1138-1142`) | `SFX_Dock_Planet` (SFX) + смена эмбиента (Phase 4: `AMB_Landed_<biome>`; Phase 3: `AMB_ShipInterior`/заглушка) | `vol 0.9`; кроссфейд эмбиента 0.8 с | В ядре корабль «садится» на поверхность с зазором `DockRadius` (`:979-986`). Сейчас после посадки вид показывает `ПОСАДКА: <планета>` (`:1140`). |
| `G` — стыковка со станцией (запрос) | `PressedOnce(Key.G)` (`:801-804`) → `DockStationCommand` (`WorldSimulation.cs:990-1008`) | Успех: `SFX_Dock_Station`; отказ: `UI_Denied` | Предпроверка: `_model.HasStation && !s.DockedStation && _model.DistanceToStation(s.Position, s.SimTime) <= _model.StationDockRadius` | Условие ядра: `!Destroyed && !DockedStation && HasStation && distance <= StationDockRadius` (`:992-998`). Подсказка «→ G: стыковка» уже использует `DistanceToStation <= StationDockRadius` (`:1145-1152`). |
| Стыковка со станцией совершена | Фронт `s.DockedStation`: `false → true`; `UpdateHud` (`:1132-1136`) | `SFX_Dock_Station` (SFX: зажим+шипение наддува) + `AMB_Station_Docked` (Ambience: гул станции/жизнеобеспечение), `ENGINE_Loop` → idle/off | Кроссфейд 0.8 с; `vol 0.9` | С этого момента доступен рынок (`:812`). |
| Отстыковка от станции (тяга вперёд) | `WorldSimulation.ApplyMove` (`:948-954`); фронт `s.DockedStation`: `true → false` | `SFX_Undock_Station` (SFX) + возврат `AMB_Space_Plasma` + `ENGINE_Loop` | `vol 0.8`, кроссфейд 0.6 с | Игрок жмёт Shift/Ctrl — `MoveCommand` уходит из `HandleCommands` (`:827-832`). |
| Отстыковка/взлёт с планеты (любая тяга) | `WorldSimulation.ApplyMove` (`:940-946`); фронт `s.DockedBodyIndex`: `i → −1` | `SFX_Undock_Planet` (Phase 4: `LANDING_Liftoff`/`Ascent`); в Phase 3 — обобщённый `SFX_Undock_Station` | `vol 0.8` | После отстыковки `ResetLocalFrame` (`:945`) — позиция остаётся на поверхности. |
| `X` — включить суперкруиз | `PressedOnce(Key.X)` (`:806-810`) → `SetSupercruiseCommand(engage:true)` → `WorldSimulation.ApplySupercruise` (`:893-930`) | Успех (фронт `s.Supercruise: false→true`): `ENGINE_Supercruise_Engage` (SFX/Engine whoosh) + переход `ENGINE_Loop` → `ENGINE_Supercruise_Loop`; отказ: `UI_Denied` + `WARN_Supercruise_Denied` | Успех: `vol 0.9`, morph 0.35 с; отказ: `vol 0.7`, throttle 250 ms | **Отказ** в ядре: `Destroyed \|\| DockedBodyIndex>=0 \|\| DockedStation \|\| Fuel<=0 \|\| Supercruise \|\| FlightMode != EliteAligned \|\| SpeedLimitAt(...) < MaxSpeed` (`:914-925`). Предпроверка в виде: `_client.Latest?.Supercruise == false`, `_model.SpeedLimitAt(s.Position, s.SimTime, ShipPhysicsProfile.Default.MaxSpeed) >= MaxSpeed` (как в `UpdateHud`, `:1080-1082`), `s.Fuel > 0`, `s.DockedBodyIndex < 0`, `!s.DockedStation`, `_server.FlightMode == FlightMode.EliteAligned`. Либо проще: запомнить намерение `engage=true` и на следующем снапшоте проверить `s.Supercruise`; если остался `false` — отказ. |
| `X` — выключить суперкруиз вручную | `PressedOnce(Key.X)` (`:806-810`) при `s.Supercruise == true` → `SetSupercruiseCommand(engage:false)` (`:895-911`) | `ENGINE_Supercruise_Disengage` (SFX, мягкий сброс) | `vol 0.7` | Различать с автосбросом: вид знает, что в этом кадре был `PressedOnce(Key.X)`. |
| Автосброс суперкруиза (топливо 0 или вход в 16-SU конверт) | `WorldSimulation.IntegrateTranslationSupercruise` (`:637-650`) | `ENGINE_Supercruise_AutoDrop` (SFX, резкий) + `WARN_FuelEmpty` (если `s.Fuel <= 0`) или `WARN_GravityWell` | `vol 0.9`; throttle 500 ms | Фронт `s.Supercruise: true→false` **без** нажатия `X` в этом кадре. Причина: `s.Fuel <= 0` → топливо; иначе — тормозной конверт тела (`SpeedLimitAt < MaxSpeed`). Тоста в HUD нет — звук обязателен. |
| `M` — открыть рынок (только при `DockedStation`) | `PressedOnce(Key.M)` (`:812-818`) | `UI_Panel_Open` + duck `Engine`/`Ambience` −6 дБ | `vol 0.8` | Если не состыкован — ветка не выполняется, звука нет (можно тихий `UI_Denied`, но `M` вне станции сейчас просто игнорируется). |
| Рынок: закрыть (`M`/Esc) | `HandleCommands` (`:634-642`) | `UI_Panel_Close` + unduck | `vol 0.7` | `_ignoreEscapeUntilRelease` (`:639`). |
| Рынок: авто­закрытие при отстыковке | `UpdateHud` (`:1124-1127`): `if (!s.DockedStation) _marketOpen = false;` | `UI_Panel_Close` (если был открыт) | — | Флаг сбрасывается молча — фронт `_marketOpen && !s.DockedStation` → звук закрытия. |
| Рынок: выбор товара (↑/W, ↓/S) | `HandleCommands` (`:643-651`) | `UI_Select` (UI) | `vol 0.5`, throttle 50 ms | Индекс клампится (`Max/Min`) — звук только при фактическом изменении `Selected`. |
| Рынок: купить 1 (`B`) | `HandleCommands` (`:652-655`) → `BuyCommodityCommand` → `ApplyBuyCommodity` (`WorldSimulation.cs:1010-1041`) | Успех: `SFX_Trade_Buy`; отказ: `UI_Denied` | Предпроверка: `quote = s.Market[Selected]`, `quote.Stock > 0 && s.Credits >= quote.BuyPrice`; `vol 0.8`, throttle 80 ms | Ядро списывает кредиты, уменьшает запас, увеличивает `TradeCargo` (`:1038-1040`). Отказ молчаливый (`:1012-1023`, `:1027-1033`). Можно подтверждать по дельте `Credits`/`TradeCargo` между снимками. |
| Рынок: продать 1 (`N`) | `HandleCommands` (`:656-659`) → `SellCommodityCommand` → `ApplySellCommodity` (`WorldSimulation.cs:1043-1070`) | Успех: `SFX_Trade_Sell`; отказ: `UI_Denied` | Предпроверка: `s.TradeCargo.GetValueOrDefault(Selected) > 0`; `vol 0.8`, throttle 80 ms | Симметрично покупке. |
| `Tab` — открыть карту системы | `PressedOnce(Key.Tab)` (`:778-789`) | `UI_Panel_Open` + опционально `UI_Map_Holo` (лёгкий синт-всход); duck −6 дБ | `vol 0.8` | `ReleaseFlightControls()` (`:780`). |
| Карта: выбор тела (↑/↓/←/→/W/S) | `HandleCommands` (`:675-682`) → `SystemMapOverlay.SelectNext` (`SystemMapOverlay.cs:234-245`) | `UI_Select` (UI) | `vol 0.5`, throttle 50 ms | Сравнивать `SelectedBody` до/после. |
| Карта: назначить цель (Enter/T/Space) | `HandleCommands` (`:683-689`) → `SetTargetCommand` при `SelectedBody >= 0` | `SFX_Target_Set` (SFX, подтверждение) | `vol 0.75` | Панель карты **не закрывается** после подтверждения (остаётся открытой) — отдельного close-звука нет. При `SelectedBody < 0` — `UI_Denied` (клампится в `:785`). |
| Карта: закрыть (`Tab`/Esc) | `HandleCommands` (`:668-674`) | `UI_Panel_Close` + unduck | `vol 0.7` | — |
| `C` — открыть борт. ПК «Архитектор-16» | `PressedOnce(Key.C)` (`:759-767`) | `SFX_CRT_PowerOn` (SFX) + `UI_Panel_Open`; duck −4 дБ | `vol 0.8` | `ReleaseFlightControls()` (`:761`). |
| ПК: закрыть (`C`/Esc) | `HandleCommands` (`:723-730`) | `SFX_CRT_PowerOff` (SFX) + `UI_Panel_Close`; unduck | `vol 0.7` | — |
| ПК: загрузка прошивки (1–4) | `HandleCommands` (`:731-746`) → `ComputerLoadCommand` → `_computer.TryLoadBuiltIn(id)` (`WorldSimulation.cs:875-877`) | `SFX_Computer_Key` + `SFX_Computer_Load` (SFX) | `vol 0.7`, pitch 1.0; для `Key4` (id 3) — `UI_Denied`, т.к. встроенных прошивок 3 (см. `docs/gameplay-audit.md` §10 п.2) | Подтверждение — по смене `s.Computer.LoadedProgramName`. |
| ПК: пуск (`R`) | `HandleCommands` (`:747-750`) → `ComputerRunCommand` (`:879-881`) | `SFX_Computer_Run` (SFX: реле + нарастающий тон) | `vol 0.75` | Если ВМ уже запущена/сбой — `UI_Denied`/`SFX_Computer_Fault`. |
| ПК: стоп (`S`) | `HandleCommands` (`:751-754`) → `ComputerStopCommand` (`:883-885`) | `SFX_Computer_Stop` (SFX) | `vol 0.7` | — |
| ПК: сбой / останов / тревога / заряд | Состояние в `s.Computer` (`Archi16Snapshot`): `Faulted`, `Halted`, `Alarm`, `ChargeEnabled`, `JumpCharge` (0..1000), `Cycles` — см. `ComputerPanel.cs:244-266`, `WorldSimulation.cs:441-449` | `SFX_Computer_Fault` (фронт `Faulted`), `WARN_Computer_Alarm` (фронт `Alarm == true`), `ENGINE_JumpCharge_Loop` (пока `ChargeEnabled`, pitch растёт с `JumpCharge/1000`), `COMP_Charge_Ready` (переход через 1000) | `vol 0.8`; цикл заряда тихий `vol 0.35` | Звук работает и при закрытом экране ПК (пилот слышит спикер). Состояние `Cycles` для тика не использовать (слишком часто). |
| `H`/`F1` — путеводитель в полёте | `PressedOnce(Key.H) || PressedOnce(Key.F1)` (`:769-776`) | `UI_Panel_Open` + duck −6 дБ + далее см. §2.2 | `vol 0.8` | Закрытие — `:698-704`. |
| `Esc` при открытой модалке | `_Process` (`:559-560`): `modalOpen` блокирует выход; каждая ветка (`:636-642`, `:667-674`, `:697-704`, `:723-730`) закрывает свою панель | Соответствующий `UI_Panel_Close` | — | `_ignoreEscapeUntilRelease` (`:553-556`) — не даёт повторно сработать Esc после закрытия панели. Отдельного «_menu denied» звука не нужно. |
| `Esc` без модалок — выход в меню | `_Process` (`:553-575`): `_leaving = true`, скрытие HUD (`:563-566`), `ChangeSceneAbsorb(MainMenu)` (`:569-573`) | Portal: `Absorb_Riser` → `Hold_Drone` → `Release_Boom` → `AMB_Menu_Planet` | См. §5.2 | `_Process` после `_leaving` выходит сразу (`:577-580`) — симуляция и 3D замирают. `AudioDirector` должен сам (по watchdog'у) погасить `ENGINE_Loop`, т.к. `SetEngineState` больше не вызывается. |
| Предупреждение: низкое топливо | `UpdateHud`: `s.Fuel` (`:1121`), шкала в `ShipHud.cs:283-286`; порог `20%` от `ShipPhysicsProfile.Default.FuelMass` (=10) | `WARN_LowFuel` (UI/SFX, периодический бип) | Порог `< 20%`: бип каждые 2.0 с, `vol 0.5`; `< 5%`: каждые 0.8 с, `vol 0.7`, pitch +0.05; гистерезис 2% | Фронт входа/выхода в зону; в суперкруизе топливо тает (`SupercruiseFuelRate = 0.05`, `WorldSimulation.cs:56`). |
| Предупреждение: предел скорости у тела / перегрузка | `UpdateHud`: `_hud.SpeedLimit` (`:1080-1082`), `ShipHud.cs:141-145`; `s.GForce` (`ShipHud.cs:157` — порог `GForce.WarningThreshold`) | `WARN_SpeedLimit` (тихий тик), `WARN_GForce` (скрип/треск) | `vol 0.4`/`0.6`, throttle 500–800 ms; гистерезис | Speed limit: когда `finite(SpeedLimit) && SpeedLimit < MaxSpeed && s.Speed > 0.95 * SpeedLimit`. G-force: `|GForce| > предупреждающего порога`. |
| Уничтожение корабля | `s.Destroyed` (`SimulationSnapshot.cs:73`); сейчас возможно только при `JumpCommand` (`WorldSimulation.cs`, вне UI) | `SFX_Destroyed` (SFX: взрыв/помехи) + `StopAll(0.8f)` кроме UI | `vol 1.0` | В текущем полёте `Destroyed` не наступает (прыжка в UI нет), но фронт стоит заложить в трекер. Экрана смерти/рестарта нет (`docs/gameplay-audit.md:132`). |
| Сохранение | В полёте явного сохранения нет; `UniverseOverview.DemonstrationSaveLoadAsync` (`UniverseOverview.cs:171-191`) — демо-сейв | `UI_Save` (UI, мягкий) | `vol 0.5` | Добавить при появлении автосейва/ручного сейва. |

#### 2.3.2. Панели и оверлеи полёта — общий ducking

| Состояние | Где определяется | Поведение |
|---|---|---|
| Открыта любая из `_marketOpen`, `_computerOpen`, `_guideOpen`, `_mapOpen` | `SystemFlightView.cs:74-77`, флаги ставятся в `:759-818`, снимаются в `:634-757`, `:1124-1127` | `Ambience` и `Engine` −6 дБ (attack 0.2 с, release 0.3 с); `UI`/`SFX` не трогать. Реализовать одним вызовом `AudioDirector.SetModalDuck(bool open, float db = -6)` при каждом изменении флагов (удобно — в `FlightAudioTracker` или по фронту `modalOpen` в `_Process`). |
| `_leaving == true` | `:562`, `:577-580` | Engine fade-out 0.4 с (watchdog в `AudioDirector`), ambience уходит в duck портала. |
| Переход (портал) | `WarpOverlay` | См. §5. |

### 2.4. Прочие сцены и будущее (Phase 4)

| Событие | Файл/класс и метод (строки) | Кью (категория) | Параметры триггера | Заметки |
|---|---|---|---|---|
| `StarSystemView`: вход в сцену | `StarSystemView._Ready` (`src/Gameplay/Universe/StarSystemView.cs:80-95`) | `AMB_Space_Orbit` (лёгкий плазменный фон + «радио» звезды) | fade-in 1.0 с | Это экран-витрина 3D-карты; из меню сейчас не открывается, но имеет свой `Esc`-переход. |
| `StarSystemView`: выбор планеты (`[`/`]`, клик мышью) | `HandleKey` (`:360-365`), `HandleMouseButton` (`:379+`), `SelectRelative` | `UI_Select` + опционально `PLANET_Radio_<Type>` (короткий научный тон по типу планеты) | `vol 0.5`, throttle 60 ms | См. `docs/audio-soundscape.md` — сонификация по типам планет. |
| `StarSystemView`: скорость времени (`+`/`-`/`0`/Space) | `HandleKey` (`:366-375`) | `UI_Tick_Rate` (UI) | `pitch = 0.8 + 0.08 * log2(_timeScale)`; для паузы — `pitch 0.7` | Чисто UI-отклик. |
| `StarSystemView`: `Esc` | `HandleKey` (`:347-359`) → `ChangeSceneAbsorb(MainMenu)` | Portal + `AMB_Menu_Planet` | См. §5 | — |
| `UniverseOverview`: вход | `UniverseOverview._Ready` (`src/UI/Menus/UniverseOverview.cs:33-59`), фон `ConduitBackdrop` speed 0.8 (`:42-48`) | `AMB_Conduit` (Ambience, туннель) | fade-in 0.8 с | Сцена сейчас не вызывается из меню (оставлена «до Атласа»). |
| `UniverseOverview`: «Назад» | `OnBackPressed` (`:61-74`) → `ChangeSceneAbsorb(MainMenu)` | Portal + `AMB_Menu_Planet` | См. §5 | — |
| Посадка (Phase 4): заход → вход в атмосферу → снижение → касание → `Landed` → взлёт | План `docs/landing-plan.md` §2.2–2.3: субфазы 2.0 / 2.0 / 2.5 / 1.5 с (итого 8.0 с), взлёт 1.0 / 1.5 / 1.5 с (4.0 с) | `LANDING_Approach` (лёгкий восход), `LANDING_AtmoEntry` (рёв плазмы/нагрев), `LANDING_Descent` (ветер + двигатель), `SFX_Touchdown` (пыль/толчок), `AMB_Landed_<biome>`, `LANDING_Liftoff`/`Ascent`/`Exit` | Триггеры — по фронтам `LandingPhase`/`Progress` в снимке (Phase A добавит поля); `EntryHeat > 0.7` → `WARN_HullOverheat` | В ядре сейчас посадка мгновенная (`DockCommand`), звук появится вместе с реализацией плана посадки. До этого — заглушка `SFX_Dock_Planet` + `AMB_ShipInterior`. |
| Атмосфера/биомы (Phase 4): ветер/погода/фауна по `PlanetType` | Будущие сцены планеты; типы: `Rocky, GasGiant, Ice, Oceanic, Volcanic, Toxic, Radioactive, Desert, Jungle, Exotic` (`src/Core/Data/Enums.cs:63-94`) | `AMB_Atmosphere` / `AMB_Landed` профили по биому | `SetSceneAmbience(owner, AmbienceState.Landed/Atmosphere, seed: planet.Seed, biome: planet.Type, density01)` | Газовый гигант — только орбитальный штормовой гул (посадки нет). Вулканические — низкий рокот/гейзеры; океанические — волны/прибой; джунгли — фауна; лёд — вой ветра; пустыня — песок; токсичные/радиоактивные — шипение/счётчик Гейгера. |
| Подводный режим (Phase 4) | Будущий `underwater_scene`/`underwater_creature` | `AMB_Underwater` (lowpass, пузыри, зов существ) | `SetSceneAmbience(..., AmbienceState.Underwater, seed, biome)` | Отдельное состояние; при выходе из воды — кроссфейд назад. |
| Ровер/пешком/существа (Phase 4) | Будущие `rover_*`, `planet_battle_prototype` | `ENGINE_Rover_Loop`, шаги, крики существ, выстрелы | По событиям будущих контроллеров | — |
| Межсистемный прыжок / `JumpCommand` в UI (Phase 3+/будущее) | `JumpCommand` (`WorldSimulation.cs:1072+`), `BlackHoleTravel`; в UI пока нет | `ENGINE_JumpCharge_Loop` (Archi16) → Portal-переход с вариантом `PORTAL_Witchspace` | Переиспользовать `ChangeSceneAbsorb`/`BeginAbsorb+Release` | Когда появится `TravelToSystemCommand`/`NavPanel` (`docs/gameplay-audit.md` §3.9), звук прыжка = портал + отдельный тембр. |

---

## 3. Сводная таблица «интеграционный алиас → категория»

| Алиас в этом документе | Категория/шина | Примеры |
|---|---|---|
| `UI_*` | UI → `UI` | `UI_Hover`, `UI_Select`, `UI_Tab`, `UI_Click`, `UI_Confirm`, `UI_Back`, `UI_Open`, `UI_Close`, `UI_Panel_Open`, `UI_Panel_Close`, `UI_Toggle_On`, `UI_Toggle_Off`, `UI_Slider`, `UI_Denied`, `UI_Reroll`, `UI_ScrollTick`, `UI_Save` |
| `PORTAL_*` | Portal → `SFX` (с duck'ом `Ambience`/`Music`) | `PORTAL_Absorb_Riser`, `PORTAL_Hold_Drone`, `PORTAL_Release_Boom`, `PORTAL_Release_Abort`, `PORTAL_Cancel` |
| `ENGINE_*` | Engine → подшина `Engine` (ребёнок `SFX`) | `ENGINE_Loop`, `ENGINE_Supercruise_Loop`, `ENGINE_Supercruise_Engage/Disengage/AutoDrop`, `ENGINE_JumpCharge_Loop`, `ENGINE_Ignite_Puff` |
| `SFX_*` | SFX → `SFX` | `SFX_Target_Cycle/Set`, `SFX_Dock_Station/Dock_Planet`, `SFX_Undock_*`, `SFX_Trade_Buy/Sell`, `SFX_Computer_*`, `SFX_CRT_PowerOn/Off`, `SFX_Touchdown`, `SFX_Destroyed` |
| `GUIDE_*` | SFX/UI | `GUIDE_Teaser_Modem`, `GUIDE_Teaser_Complete`, `GUIDE_Preorder` |
| `WARN_*` | UI/SFX | `WARN_LowFuel`, `WARN_FuelEmpty`, `WARN_SpeedLimit`, `WARN_GForce`, `WARN_Computer_Alarm`, `WARN_GravityWell`, `WARN_HullOverheat` |
| `AMB_*` | Ambience → `Ambience` | `AMB_Menu_Planet`, `AMB_Overview`, `AMB_Space_Orbit`, `AMB_Space_Plasma`, `AMB_ShipInterior`, `AMB_Station_Docked`, `AMB_Landed_*`, `AMB_Atmosphere`, `AMB_Underwater` |
| `MUSIC_*` | Music → `Music` | Задел: процедурная музыка/скор (меню, варп-пик, финал смены) |
| `PLANET_Radio_*` | Ambience (NASA-слой) | Тонкая сонификация планет/звёзд; отключаема тумблером `spacePlasma` |

Перед реализацией сверить алиасы с enum'ами из `docs/audio-soundscape.md` (если там имена другие —
менять только этот слой соответствия, не трогая таблицы §2).

---

## 4. `AudioDirector`: autoload-сервис и API

### 4.1. Размещение, жизненный цикл, шины

- **Autoload** `/root/AudioDirector` в `project.godot` рядом с существующими:
  ```ini
  [autoload]
  Ps1Overlay="*res://src/UI/Overlays/Ps1Overlay.tscn"
  WarpOverlay="*res://src/UI/Overlays/WarpOverlay.tscn"
  AudioDirector="*res://src/Audio/AudioDirector.tscn"
  ```
  Сцена `AudioDirector.tscn` — корневой `Node` со скриптом `AudioDirector.cs` (как `Ps1Overlay.tscn`),
  либо (если архитектурный документ разрешит) прямая ссылка на `.cs`. Node-обёртка в `.tscn`
  единообразна с уже принятым стилем.
- В `_Ready`: `ProcessMode = ProcessModeEnum.Always` (переживает паузу и смену сцены), `Layer` не нужен.
  `_EnterTree`: `Instance = this`. `_ExitTree`: `if (ReferenceEquals(Instance, this)) Instance = null;`
- **Плееры — только дети `AudioDirector`** (пул `AudioStreamPlayer`/`AudioStreamGeneratorPlayer`),
  никогда не дети сцен: сцена исчезает в `ChangeSceneToFile` на пике портала, звук перехода и
  эмбиент новой сцены должны выжить.
- **Шины** создаются/проверяются в `_Ready` кодом (без нового ассета `default_bus_layout.tres`):
  `Master` (индекс 0) → `Music`, `Ambience`, `UI`, `SFX` (→ подшина `Engine`). Если шины уже есть
  по имени — не дублировать. Для каждой шины `AudioServer.SetBusSend(busIdx, "Master")` (кроме Master).
- **Headless/dummy**: `IsAudioAvailable = OS.HasFeature("headless") == false && DisplayServer.GetName() != "headless" && AudioServer.GetDriverName() != "Dummy"`. При `false`:
  - одно сообщение в лог: `AudioDirector: звук отключён (headless/dummy-драйвер: <имя>).`;
  - `_Ready` не создаёт генераторов/плееров и не поднимает `_Process`; все методы — no-op;
  - счётчики кью всё равно инкрементируются (для тестов/диагностики, см. §8).
  Это покрывает CI/headless-смоук и RDP-сессию без аудиоустройства (`MEMORY.md:583-584`).
- **Громкость/мастер:** `AudioServer.SetBusVolumeDb(idx, LinearToDb(v))`, где
  `LinearToDb(v) = v <= 0.0001f ? -80f : Mathf.LinearToDb(v)`. Mute — `AudioServer.SetBusMute(masterIdx, muted)`
  (индивидуальные громкости сохраняются). При старте `AudioDirector._Ready` сам загружает
  `GameSettings` (см. §6) и применяет значения — до `_Ready` любой сцены.

### 4.2. Публичный API (эскиз C#, имена рабочих алиасов)

Все публичные члены — с XML-документацией (`AGENT.md` §2.2). Пространство имён `DarkSpace.Audio`.

```csharp
namespace DarkSpace.Audio;

/// <summary>Шины микшера. Engine — подшина SFX (можно вынести в отдельную шину при необходимости).</summary>
public enum AudioBusId { Master, Music, Ambience, Ui, Sfx, Engine }

public enum UiCue
{
    Hover, Select, Tab, Click, Confirm, Back, Open, Close, PanelOpen, PanelClose,
    ToggleOn, ToggleOff, Slider, Denied, Reroll, ScrollTick, Save,
}

public enum SfxCue
{
    TargetCycle, TargetSet, DockPlanet, DockStation, UndockPlanet, UndockStation,
    TradeBuy, TradeSell, TradeDenied, CrtPowerOn, CrtPowerOff,
    ComputerKey, ComputerLoad, ComputerRun, ComputerStop, ComputerFault, ComputerChargeReady,
    SupercruiseEngage, SupercruiseDisengage, SupercruiseAutoDrop, SupercruiseDenied,
    GuideTeaserStart, GuideTeaserDone, GuidePreorder,
    WarnLowFuel, WarnFuelEmpty, WarnSpeedLimit, WarnGForce, WarnGravityWell, WarnComputerAlarm,
    Touchdown, Destroyed, Save,
}

public enum AmbienceState
{
    Silence, MainMenu, Overview, FlightOrbit, StationDocked, Atmosphere, Landed, Underwater,
}

/// <summary>Параметры процедурного эмбиента (передаётся по значению, без аллокаций).</summary>
public readonly record struct AmbienceParams(
    ulong Seed = 0,
    DarkSpace.Core.Data.PlanetType Biome = DarkSpace.Core.Data.PlanetType.Rocky,
    float Intensity01 = 1.0f,
    float AtmosphereDensity01 = 0.0f);
```

**Статический фасад (удобство и null-safety).** Сцены/виджеты вызывают статические методы; если
autoload'а нет (юнит-тесты, другой бутстрап, редактор) или звук отключён — тихий no-op:

```csharp
public partial class AudioDirector : Node
{
    /// <summary>Текущий экземпляр autoload'а или null. Выставляется в _EnterTree.</summary>
    public static AudioDirector? Instance { get; private set; }

    /// <summary>Звук реально доступен (не headless/dummy) и сервис готов.</summary>
    public static bool IsReady => Instance is { _ready: true, IsEnabled: true };

    // --- UI ---
    public static void PlayUi(UiCue cue, float volume = 1f, float pitch = 1f)
        => Instance?.PlayUiInternal(cue, volume, pitch);

    // --- Разовые эффекты ---
    public static void PlayOneShot(SfxCue cue, float volume = 1f, float pitch = 1f)
        => Instance?.PlayOneShotInternal(cue, volume, pitch);

    // --- Портал (фазы; вызываются из WarpOverlay, см. §5) ---
    public static void PortalBeginAbsorb(float absorbSeconds) => Instance?.PortalBeginAbsorbInternal(absorbSeconds);
    public static void PortalReachPeak(float holdSeconds, bool holdIndefinitely) => Instance?.PortalReachPeakInternal(holdSeconds, holdIndefinitely);
    public static void PortalBeginRelease(float releaseSeconds, bool aborted = false) => Instance?.PortalBeginReleaseInternal(releaseSeconds, aborted);
    public static void PortalEnd() => Instance?.PortalEndInternal();
    public static void PortalCancel(float fadeSeconds = 0.08f) => Instance?.PortalCancelInternal(fadeSeconds);

    // --- Эмбиент сцены (владелец-токен защищает от гонки при смене сцены) ---
    public static void SetSceneAmbience(object owner, AmbienceState state, in AmbienceParams p, float fadeSeconds = 0.8f)
        => Instance?.SetSceneAmbienceInternal(owner, state, p, fadeSeconds);
    public static void ClearSceneAmbience(object owner)
        => Instance?.ClearSceneAmbienceInternal(owner);

    // --- Полёт (вызывается каждый кадр из SystemFlightView._Process; внутри сглаживание) ---
    public static void SetEngineState(float thrust01, float speed01, bool supercruise, bool boost = false, bool faOn = true, float angular01 = 0f)
        => Instance?.SetEngineStateInternal(thrust01, speed01, supercruise, boost, faOn, angular01);

    // --- Микшер/состояние ---
    public static void SetModalDuck(bool open, float db = -6f) => Instance?.SetModalDuckInternal(open, db);
    public static void SetBusVolume(AudioBusId bus, float linear01) => Instance?.SetBusVolumeInternal(bus, linear01);
    public static void SetMasterVolume(float linear01) => SetBusVolume(AudioBusId.Master, linear01);
    public static void SetMuted(bool muted) => Instance?.SetMutedInternal(muted);
    public static bool IsMuted => Instance?.Muted ?? false;
    public static void StopAll(float fadeSeconds = 0.2f) => Instance?.StopAllInternal(fadeSeconds);
}
```

Сигнатуры и поведение по группам:

| Метод | Кто зовёт | Поведение |
|---|---|---|
| `PlayUi(cue, vol, pitch)` | `PsxMenuButton`, `SettingsPanel`, `GuidePanel`, `SystemFlightView`, `SystemMapOverlay` через хост | Берёт голос из пула UI-плееров; внутри throttle по семействам (таблица §4.4) и детерминированная вариация pitch ±2% от счётчика (не `System.Random` — `DeterministicRandom`/счётчик). Возвращает `void` (не бросает). |
| `PlayOneShot(cue, vol, pitch)` | `SystemFlightView`, `FlightAudioTracker`, `GuidePanel` | Пул SFX-плееров (8–12 голосов, round-robin с вытеснением самого старого). Для «отказано» — throttle. |
| `PortalBeginAbsorb(absorbSeconds)` | `WarpOverlay.StartAbsorbPhase` | Duck `Ambience`/`Music`/`Engine` (−12 дБ за 0.10 с), запуск riser длительностью `absorbSeconds`. |
| `PortalReachPeak(holdSeconds, holdIndefinitely)` | `WarpOverlay` (absorb→holding, после `onPeak/onOpaque`) | Пик-хит + fade-in hold-drone; при `holdSeconds <= 0 && !holdIndefinitely` — без зацикливания; при `holdIndefinitely` — бессрочный loop до release. |
| `PortalBeginRelease(releaseSeconds, aborted)` | `WarpOverlay.BeginReleasePhase` | `aborted=false`: drone fade-out 0.06 с + boom/wash длительностью `releaseSeconds`; `aborted=true`: мягкий обратный whoosh без boom. Эмбиент новой сцены (заказанный во время hold) поднимается из −12 дБ в течение release. |
| `PortalEnd()` | `WarpOverlay.ResetPlayback` (и успешный, и `Stop`) | Завершает хвосты портала; снимает portal-duck, если не было release. |
| `PortalCancel(fade)` | `WarpOverlay.Stop` (через `PortalEnd`/явно) | Быстрый abort без boom. |
| `SetSceneAmbience(owner, state, p, fade)` | `_Ready`/`_ExitTree` сцен, `RefreshBackground` | Токен владельца: запрос применяется только если `owner` — текущий/новый владелец; `ClearSceneAmbience(staleOwner)` от старой сцены игнорируется. Смена `state` или `seed`/`biome` при том же state → кроссфейд `fade`. |
| `ClearSceneAmbience(owner)` | `_ExitTree` сцены | Если `owner` текущий — эмбиент плавно в `Silence` (0.5 с) или ждёт нового владельца (см. §5.3). |
| `SetEngineState(...)` | `SystemFlightView._Process` (после получения `s`, `:599-611`) | Только записывает целевые значения (struct-поля), без аллокаций. Сглаживание в `_Process` `AudioDirector`: тяга τ≈0.12 с, скорость τ≈0.25 с, morph в суперкруиз 0.35 с. Watchdog: если вызовов нет > 0.5 с — цель тяги/скорости → 0 за 0.4 с (нужно при `_leaving`, см. §2.3.1). |
| `SetModalDuck(open, db)` | `SystemFlightView` / `FlightAudioTracker` | Плавно −6 дБ на `Ambience`/`Engine` (attack 0.2 с, release 0.3 с). Не влияет на `UI`. |
| `SetBusVolume/SetMasterVolume/SetMuted` | `SettingsPanel`, `AudioDirector._Ready`, hotkey | Меняет `AudioServer` dB/мьют соответствующей шины; не трогает сохранённые значения (это делает `SettingsService`). |
| `StopAll(fade)` | выход из игры, `Destroyed`, отладка | Плавно глушит все шины/плееры за `fade` с; после — восстанавливает состояние из настроек (кроме `Destroyed`, где нужен только UI). |

### 4.3. Как `WarpOverlay` уведомляет `AudioDirector`

**Рекомендуемый вариант — прямые статические вызовы в 4 точках `WarpOverlay.cs`** (связность
минимальна: `WarpOverlay` не знает о синтезе, только о фазах; при отсутствии autoload'а вызовы
no-op). Альтернатива — событие `event Action<PortalPhaseArgs> PhaseChanged` у `WarpOverlay`, на
которое `AudioDirector` подписывается в `_Ready` (тогда `WarpOverlay` вообще не ссылается на
`DarkSpace.Audio`, но появляется порядок инициализации autoload'ов и риск потерять подписку при
пересоздании). Для малого проекта прямой вызов проще и надёжнее.

```csharp
// WarpOverlay.cs — эскиз правок (не применён в рамках аудита).

// 1) StartAbsorbPhase() (:386-404), после _phase = TransitionPhase.Absorbing; ...:
AudioDirector.PortalBeginAbsorb(_absorbDuration);

// 2) _Process, ветка Absorbing -> Holding (:183-202): после _phase = Holding, _elapsed = 0,
//    ApplyTransitionFrame() и ДО вызова peak/opaque-callback'ов (чтобы новая сцена,
//    заказывающая эмбиент в _Ready, попала в режим «hold, вход приглушён»):
AudioDirector.PortalReachPeak(_holdDuration, _holdIndefinitely);

// 3) BeginReleasePhase() (:406-413), после _releaseStartAbsorb = _currentAbsorb:
AudioDirector.PortalBeginRelease(_releaseDuration, aborted: _releaseAborted);

// 4) ResetPlayback() (:465-490), в начале метода (до сброса _phase):
AudioDirector.PortalEnd();
```

Нюансы, которые нужно учесть при правке:

- **Порядок на пике.** Сначала `PortalReachPeak`, потом `onPeak` (`SwapScene` → `ChangeSceneToFile` →
  `_Ready` новой сцены), потом `onOpaque`. Если новая сцена в `_Ready` зовёт
  `SetSceneAmbience(this, ...)`, `AudioDirector` видит, что портал в `Hold`, и заводит новый эмбиент
  в предстартовом состоянии (гейн 0 / −12 дБ) — он «проснётся» в `PortalBeginRelease`.
- **Авто-release при `hold <= 0`.** В `WarpOverlay.cs:199-202` после callback'ов сразу вызывается
  `BeginReleasePhase()` → `PortalReachPeak(0, false)` и `PortalBeginRelease(...)` в одном кадре:
  `AudioDirector` должен корректно обработать пару «peak → release» без паузы (короткий пик-хит,
  без зацикливания drone).
- **`BeginAbsorb` + `SwapSceneAndRelease`.** `Holding` может длиться секунды (загрузка сейва,
  будущие асинхронные загрузки). `_holdIndefinitely` (`:299`, `:214-219`) → `PortalReachPeak(0, true)`:
  hold-drone зацикливается с постоянной громкостью, пока не придёт `PortalBeginRelease`.
- **Абортивный release.** Сейчас `Release(seconds, onComplete)` (`:350-362`) не отличает
  «раскрыть новую сцену» от «вернуться в ту же при ошибке» (`MainMenu.cs:244`). Предложение:
  добавить в `WarpOverlay` поле `private bool _releaseAborted;` и опциональный параметр
  `bool aborted = false` у `Release` (обратно совместимо); в `SwapSceneAndRelease` при `SwapScene() == false`
  вызывать `Release(releaseSeconds, onComplete, aborted: true)`; в `ChangeSceneAbsorb` в `onPeak`:
  `bool ok = SwapScene(scenePath); if (!ok) _releaseAborted = true;` (плюс в `BeginReleasePhase`
  сбросить флаг после передачи). Для `ContinueAsync`-фейла: `_warp.Release(0.2f, aborted: true)`.
- **`Play(duration, onComplete)`** (`:369-376`, совместимость) автоматически проходит те же 4 точки
  (35/30/35 %) — отдельный хук не нужен.
- **`Stop()`** (`:381-384`) → `ResetPlayback` → `PortalEnd`; если нужно отдельно отличить аварийный
  stop от нормального завершения — в `Stop()` дополнительно `AudioDirector.PortalCancel(0.08f)`.

### 4.4. Троттлинг, дебаунс, вариация

| Семейство | Мин. интервал | Причина |
|---|---|---|
| `UI_Hover` | 40 мс | Быстрое движение мыши по меню |
| `UI_Select`, `UI_Tab`, `UI_ScrollTick` | 50–60 мс | Удержание стрелок/повтор |
| `UI_Denied` (суперкруиз, стыковка, торговля, ПК) | 250 мс | Серия отказов подряд |
| `SFX_Target_Cycle` / `SFX_Target_Set` | 60 мс | Быстрый перебор `T` |
| `SFX_Trade_Buy` / `SFX_Trade_Sell` | 80 мс | Удержание/дребезг `B`/`N` |
| `UI_Panel_Open` / `UI_Panel_Close` | 100 мс | Переключение панелей (закрыл Guide — открыл Settings) |
| `WARN_SpeedLimit` / `WARN_GForce` / `WARN_GravityWell` | 500–800 мс | Постоянные условия |
| `ENGINE_Supercruise_*` | 250 мс | Дребезг `X` |

Внутри `AudioDirector`: `Dictionary<Enum, double> _lastPlayedAt` (время из монотонного счётчика
`Time.GetTicksMsec()/1000.0` или накопленного `_time += delta` в `_Process`, чтобы юнит-тесты
могли подменять время). Вариация высоты тона — `pitch * (1 + ((hash(cue, _playCounter++) % 5) - 2) * 0.01f)`
(±2%), счётчик инкрементируется только при реально проигранном кью. `System.Random` не использовать.

Для `UI`/`SFX` сюда же добавляется **анти-дребезг состояния**: `PlayOneShot(Cue, ...)` с
опциональным `debounceKey` не нужен — состояния (фронты) обрабатывает `FlightAudioTracker` (§4.5).

### 4.5. `FlightAudioTracker`: чистый маппер «снимок → события звука»

Чтобы не размазывать логику фронтов по `SystemFlightView`, ввести **чистый C# класс без Godot-типов**
(например, `src/Core/Audio/FlightAudioTracker.cs`, namespace `DarkSpace.Core.Audio`) — тестируется
обычными xUnit-тестами без движка:

```csharp
public enum FlightAudioEvent
{
    SupercruiseEngaged, SupercruiseDisengaged, SupercruiseAutoDropped, SupercruiseDenied,
    DockedStation, UndockedStation, LandedPlanet, UndockedPlanet,
    LowFuelEntered, LowFuelCleared, FuelEmpty, SpeedLimitWarning, GForceWarning,
    ComputerFault, ComputerAlarm, JumpChargeReady, Destroyed,
}

public sealed class FlightAudioTracker
{
    /// <summary>Обновить трекер новым снимком и намерением ввода; вернуть события для озвучки.</summary>
    public IReadOnlyList<FlightAudioEvent> Update(
        SimulationSnapshot s, double simTime, bool supercruiseTogglePressed, double maxSpeed,
        double speedLimit, double fuelMass, double gWarningThreshold, double supercruiseMaxSpeed);
}
```

Что отслеживает трекер (фронты и гистерезис):

- `s.Supercruise` false→true → `SupercruiseEngaged`; true→false: если в этом кадре было нажатие `X`
  (намерение выключить) → `SupercruiseDisengaged`, иначе `SupercruiseAutoDropped` (+ `FuelEmpty`,
  если `s.Fuel <= 0`; иначе `WARN_GravityWell`).
- «Отказ суперкруиза»: `SystemFlightView` при нажатии `X` с намерением `engage=true` может либо
  сразу предпроверить условия (см. §2.3.1), либо выставить трекеру `pendingEngageUntil = simTime + 0.15`;
  если по снимку `Supercruise` так и не стал `true` — `SupercruiseDenied`.
- `s.DockedStation` фронты → `DockedStation` / `UndockedStation`.
- `s.DockedBodyIndex` фронты → `LandedPlanet` / `UndockedPlanet`.
- `s.Destroyed` false→true → `Destroyed`.
- `s.Fuel / fuelMass`: вход < 0.20 (с гистерезисом 0.22) → `LowFuelEntered`; > 0.22 → `LowFuelCleared`;
  `s.Supercruise` и `s.Fuel <= 0` → `FuelEmpty` (совпадает с автосбросом).
- `speedLimit` (уже вычисляется в `UpdateHud`, `:1080-1082`): `finite && < maxSpeed && s.Speed > 0.95*limit` → `SpeedLimitWarning` (с гистерезисом 0.90).
- `|s.GForce| > gThreshold` → `GForceWarning` (гистерезис 90%).
- `s.Computer.Faulted`, `s.Computer.Alarm`, `s.Computer.ChargeEnabled`/`JumpCharge` (ready при `>= 1000`).

`SystemFlightView._Process` после `SimulationSnapshot? s = _client.Latest` (`:599-611`):

```csharp
if (s is not null)
{
    double limit = _server.FlightMode == FlightMode.EliteAligned && !s.Supercruise
        ? _model.SpeedLimitAt(s.Position, s.SimTime, ShipPhysicsProfile.Default.MaxSpeed)
        : double.PositiveInfinity;
    // open/closed/denied-события трекера (только при изменении флагов, до _leaving)
    foreach (FlightAudioEvent ev in _audioTracker.Update(s, s.SimTime, _supercruisePressedThisFrame,
                 ShipPhysicsProfile.Default.MaxSpeed, limit, ShipPhysicsProfile.Default.FuelMass,
                 GForce.WarningThreshold, WorldSimulation.SupercruiseMaxSpeed))
    {
        AudioDirector.PlayOneShot(MapFlightEvent(ev), ...);
    }

    float thrust01 = (float)Math.Abs(s.Thrust.X);
    float speed01 = s.Supercruise
        ? (float)Math.Clamp(s.Speed / WorldSimulation.SupercruiseMaxSpeed, 0.0, 1.0)
        : (float)Math.Clamp(s.Speed / ShipPhysicsProfile.Default.MaxSpeed, 0.0, 1.0);
    AudioDirector.SetEngineState(thrust01, speed01, s.Supercruise, boost: false, faOn: true);
    AudioDirector.SetModalDuck(_marketOpen || _computerOpen || _guideOpen || _mapOpen);
}
```

(В реальном коде `s.SimTime` уже есть в снимке; `simTime`-параметр трекера можно убрать или
использовать как часы для «pending engage». `GForce.WarningThreshold` — публичная константа, см.
`ShipHud.cs:157`; при необходимости экспортировать/продублировать в трекере.)

«Отказ» для `F/G/B/N/1-4/R/S` (команды, которые ядро молча отклоняет) — предпроверки в
`SystemFlightView` прямо в ветках `HandleCommands` (см. таблицу §2.3.1): если условие не выполнено,
вместо отправки команды (или вместе с ней) — `AudioDirector.PlayUi(UiCue.Denied)`; если выполнено —
`PlayOneShot(...)`. Позже, когда в снимке появится `Notice`/`LastRejectReason`, предпроверки можно
заменить на реакцию по снимку (для сетевого коопа это обязательный шаг).

---

## 5. Аудио-машина переходов: меню → портал → игра → меню

### 5.1. Главное меню

1. **Старт приложения** (`MainMenu._Ready`, `:48-87`): `RefreshBackground()` (`:83`, `:258-275`)
   выбирает систему/планету; после `ApplyPlanet` (`:277-297`) —
   `AudioDirector.SetSceneAmbience(this, AmbienceState.MainMenu, new AmbienceParams(planet.Seed, planet.Type), fadeSeconds: 1.0f)`.
   Тонкий слой `spacePlasma` (если включён) + «планетный дрон» по `planet.Type`.
2. **Reroll** (`RefreshBackground`, `:258-275`): тот же вызов с новым `planet.Seed`/`planet.Type` →
   `AudioDirector` делает кроссфейд меню-эмбиента за 0.8–1.0 с; плюс `UI_Reroll`.
3. **Открытие Guide/Settings** (`OnGuide`/`OnSettings`, `:108-145`): `UI_Panel_Open`, duck
   `Ambience` −4 дБ; закрытие — `UI_Panel_Close`, unduck.
4. **«Новая игра»/«Продолжить»**: `ChangeSceneAbsorb` / `BeginAbsorb` — поглощение меню (duck) уходит
   в портал; на пике `SystemFlightView._Ready` заказывает `AmbienceState.FlightOrbit`; на release
   menu-эмбиент уже выключен, звучит boom и поднимается эмбиент полёта.
5. `_ExitTree` меню — `AudioDirector.ClearSceneAmbience(this)` (после того как новая сцена уже
   заказала свой эмбиент: токен старого владельца не должен сбросить новый).

### 5.2. Таймлайн портала (хук в `WarpOverlay`)

Default-тайминги: `DefaultAbsorb = 0.35`, `DefaultHold = 0.06`, `DefaultRelease = 0.35`
(`WarpOverlay.cs:38-44`), итого **0.76 с** (`Duration`, `:84`).

| Фаза / переход | Где в `WarpOverlay.cs` | Вызов `AudioDirector` | Что звучит |
|---|---|---|---|
| Idle → Absorbing | `StartAbsorbPhase` (`:386-404`), вызывается из `PlayAbsorb` (`:281`), `BeginAbsorb` (`:302`) | `PortalBeginAbsorb(_absorbDuration)` | Duck `Ambience`/`Music`/`Engine` −12 дБ за 0.10 с. Riser: нарастающий whoosh/тон, длительность = absorb (0.35 с). Для `BeginAbsorb` (загрузка может идти долго) — тот же riser. |
| Absorbing (тик) | `_Process` (`:180-208`): `t = _elapsed/_absorbDuration`, `_currentAbsorb = Smooth01(t)` | (опционально `PortalSetAbsorb(absorb01)`) | Кривая riser'а синхронна `Smooth01`; при одном генераторе — фильтр/pitch от `_currentAbsorb`. |
| Absorbing → Holding (пик) | `:183-202`: `_phase = Holding`, `_elapsed = 0`, `ApplyTransitionFrame()`, затем `onPeak`/`onOpaque` (`:192-197`); авто-release при `hold <= 0` (`:199-202`) | `PortalReachPeak(_holdDuration, _holdIndefinitely)` **до** callback'ов | Пик-хит (1–2 кадра), fade-in hold-drone 0.02 с. При `holdIndefinitely` (`BeginAbsorb`) — loop до release; при `hold <= 0` — без loop. |
| Holding (тик) | `:212-232` | — | Drone тянется; `holdIndefinitely` — сколько угодно долго (загрузка сейва). |
| Holding → Releasing | `BeginReleasePhase` (`:406-413`): из `_Process` (`:201`, `:223`), `Release` (`:361`), `SwapSceneAndRelease` (`:342`) | `PortalBeginRelease(_releaseDuration, aborted)` | Drone fade-out 0.06 с; при `aborted=false` — boom/wash в t=0 release, длительность = release (0.35 с); новая сцена уже под порталом. При `aborted=true` — мягкий обратный whoosh, без boom. |
| Releasing → Idle | `_Process` (`:236-243`): `callback = _onComplete; ResetPlayback(); callback?.Invoke()` | `PortalEnd()` внутри `ResetPlayback` (`:465-490`) | Boom-хвост затухает; снимается portal-duck; новый эмбиент, заказанный в `_Ready` под порталом, поднимается из −12 дБ в течение release (последние ~0.25 с) и выходит на рабочий уровень к концу. |
| `Stop()` / аварийный сброс | `Stop` (`:381-384`) → `ResetPlayback` | `PortalEnd()` / `PortalCancel(0.08f)` | Мгновенный abort без boom. |
| Ошибка `SwapScene` | `SwapScene` (`:453-463`) возвращает `false` (лог `GD.PushError`, `:458`) | `_releaseAborted = true` → `PortalBeginRelease(..., aborted: true)` | Как при ошибке загрузки: без boom. |

**Диаграмма «Новая игра» (0.76 с):**

```
t=0.00        t=0.35   t=0.41        t=0.76
|-- absorb --|--hold--|-- release --|--> Idle
riser 0→1     peak     boom + wash
menu amb −12дБ (duck)  hold drone  →  game amb fade-in (−12→0 дБ), engine idle
                       [swap: SystemFlightView._Ready → SetSceneAmbience(FlightOrbit)]
```

**Диаграмма «Продолжить» (hold = загрузка сейва, переменная длительность):**

```
t=0     t=0.35                t=0.35+L        t=0.35+L+0.35
|absorb|---- hold (loading) ----------------|-- release --|
riser  →  peak → hold-drone (loop)            boom + game amb fade-in
                                    [SwapSceneAndRelease: swap → Release]
ошибка загрузки:  absorb → hold → Release(0.2, aborted) → «вдох» без boom → menu amb возвращается
```

**Диаграмма «Esc из полёта в меню» (зеркально):**

```
t=0      t=0.35    t=0.41        t=0.76
|absorb |--hold---|-- release --|--> меню
engine loop (вызовы SetEngineState прекращаются) → watchdog fade-out 0.4 с / portal duck
                       [swap: MainMenu._Ready → RefreshBackground + SetSceneAmbience(MainMenu)]
                       boom + menu amb fade-in
```

### 5.3. Эмбиент игры и гонка при смене сцены

| Состояние | Когда заказывается | Звуковой профиль (рабочее описание) |
|---|---|---|
| `MainMenu` | `MainMenu.RefreshBackground` (и при reroll) | Дрон планеты по типу + очень тихий плазменный слой; «медленно и просторно». |
| `FlightOrbit` | `SystemFlightView._Ready` (`:108-141`, под непрозрачным порталом) | `AMB_ShipInterior` (низкий гул кабины/вентиляции, ~40–90 Гц + шум) + `ENGINE_Loop` (idle) + **очень тихий** `AMB_Space_Plasma` (NASA-слой: тонкие тона/радиовсплески, −24…−30 дБ в шине `Ambience`). Никаких «взрывов в вакууме»: внешние события (стыковка, торговля, портал) слышны как «через корпус/радио» (lowpass, тише). |
| `StationDocked` | Фронт `s.DockedStation` (`FlightAudioTracker`) | `ENGINE_Loop` → idle/off; кроссфейд 0.8 с в `AMB_Station_Docked`: гул станции, вентиляция/жизнеобеспечение, далёкие металлические скрипы; `AMB_Space_Plasma` приглушается. |
| `FlightOrbit` (обратно) | Фронт `s.DockedStation true→false` | `SFX_Undock_Station` + кроссфейд 0.6 с в орбитальный профиль + `ENGINE_Loop`. |
| `Landed` / `Atmosphere` | Phase 4 (посадка/планеты) | По биому и плотности атмосферы; пока — `SFX_Dock_Planet` + `AMB_ShipInterior` (заглушка). |
| Planet proximity (Phase 3+) | `SystemFlightView._Process`/`FlightAudioTracker`: дистанция до ближайшей планеты/звезды → `SetPlanetProximity(proximity01, biome, seed)` | Тонкий «научный» слой: магнитосфера/ионосфера/радио-всплески планеты нарастают при приближении (не громче −18 дБ); при `spacePlasma=false` — выключено. |
| `Silence` | `_ExitTree` сцены, если новый владелец не заказан | Плавное затухание 0.5 с. |

**Токен владельца.** `SetSceneAmbience(owner, ...)` запоминает `_ambienceOwner = owner` и
`_ambienceState`. `ClearSceneAmbience(owner)` срабатывает только если `ReferenceEquals(_ambienceOwner, owner)`.
При смене сцены через `ChangeSceneToFile` на пике: `_ExitTree` старой сцены отрабатывает до
`_Ready` новой (порядок Godot), но даже если порядок изменится/будет отложенным — токен не даст
старому `_ExitTree` сбросить эмбиент новой сцены. Если новая сцена не заказала эмбиент (например,
`UniverseOverview`) — сработает fallback `Silence`/`Menu`.

**Порядок в `WarpOverlay` при пике:** `PortalReachPeak` → `onPeak` (swap + `_Ready` новой сцены,
которая зовёт `SetSceneAmbience`) → `onOpaque` → (при `hold<=0`) `PortalBeginRelease`. В
`AudioDirector.SetSceneAmbienceInternal`: если `_portalPhase == Hold` — новый профиль создаётся
«под порталом» с гейном −12 дБ и запускается в `PortalBeginReleaseInternal` (fade-in к 0 за
`releaseSeconds`). Если портал не активен — обычный кроссфейд `fadeSeconds`.

**Почему `AudioDirector` не умирает при `ChangeSceneToFile`:** он — autoload, ребёнок
`/root`, как `Ps1Overlay`/`WarpOverlay` (`project.godot:34-37`; см. `WarpOverlay.cs:12-16`).
`ChangeSceneToFile` освобождает только `current_scene` и инстанцирует новую; `AudioDirector` и
его плееры/генераторы остаются. `ProcessMode = Always` гарантирует, что `_Process`/фидер
генераторов продолжает работать, даже если сцена ставит паузу.

---

## 6. Настройки и персистентность

### 6.1. Что есть сейчас (и чего нет)

- `SettingsPanel` (`src/UI/Menus/SettingsPanel.cs`) — модальная панель главного меню: тумблеры
  «Вращение планеты», «Звёзды», «PS1-эффект», «Полноэкранный режим», кнопки «Другая планета» и
  «Закрыть» (`SettingsPanel.tscn:40-73`). Рамка `Center/Frame` — 360×250 (`SettingsPanel.cs:37-38`,
  `SettingsPanel.tscn:26`), контент — `VBoxContainer` с `separation = 6`.
- Состояния **нигде не сохраняются**: `_spinEnabled = true`, `_starsEnabled = true`
  (`SettingsPanel.cs:74-75`) — сброс при каждом запуске; PS1-состояние живёт в `Ps1Overlay`
  (сбрасывается в `_Ready`, `Ps1Overlay.cs:66-71`); полноэкранный режим берётся из ОС
  (`SettingsPanel.cs:280-284`). Сохранение игры (`SaveManager`, `user://saves/savegame.json`,
  `SaveManager.cs:21-56`) хранит только игровой мир и к настройкам не относится.
- В полёте панели настроек нет (см. §0 п.3).
- Привязки к аудио в `SettingsPanel` нет.

### 6.2. Новая модель настроек (чистое ядро + тонкая обёртка)

Чтобы настройки были тестируемы без движка (`AGENT.md` §3), делим на:

1. **`src/Core/Settings/AudioSettings.cs`** — POCO с дефолтами и `Clamp()`/`Normalize()`.
2. **`src/Core/Settings/VideoSettings.cs`** — заодно `Spin`, `Stars`, `Ps1` (существующие тумблеры
   сейчас не сохраняются; добавить их в тот же файл — дёшево и убирает давнюю недоработку;
   можно сделать в Phase 1 или отдельным шагом).
3. **`src/Core/Settings/GameSettings.cs`** + `SettingsSerializer` — JSON (как `SaveSerializer`),
   `CurrentVersion = 1`, миграции по `Version`, атомарная запись (tmp + `File.Move(..., overwrite: true)`),
   устойчивость к битому файлу.
4. **`src/Settings/SettingsService.cs`** (статический, по образцу `GameContext.cs`) —
   `EnsureLoaded()`, `Current`, `Save()`, `SettingsPath`; на движковой стороне —
   `ProjectSettings.GlobalizePath("user://settings.json")`. Вызывается из `AudioDirector._Ready`
   (autoload раньше сцен) и из `SettingsPanel`.

**Формат файла `user://settings.json`:**

```json
{
  "version": 1,
  "audio": {
    "master": 0.80,
    "music": 0.60,
    "ambience": 0.70,
    "ui": 0.80,
    "sfx": 0.80,
    "muted": false,
    "spacePlasma": true
  },
  "video": {
    "spin": true,
    "stars": true,
    "ps1": true
  }
}
```

| Ключ JSON | Тип | Диапазон | По умолчанию | UI | Шина / эффект |
|---|---|---|---|---|---|
| `audio.master` | float | 0..1 | **0.80** (80%) | `MasterSlider` | `Master` |
| `audio.music` | float | 0..1 | **0.60** (60%) | `MusicSlider` | `Music` (задел под музыку/скор) |
| `audio.ambience` | float | 0..1 | **0.70** (70%) | `AmbienceSlider` | `Ambience` (эмбиент сцен, включая плазменный слой) |
| `audio.ui` | float | 0..1 | **0.80** (80%) | `UiSlider` | `UI` |
| `audio.sfx` | float | 0..1 | **0.80** (80%) | `SfxSlider` | `SFX` (+ подшина `Engine`) |
| `audio.muted` | bool | — | `false` | `MuteToggle` | `AudioServer.SetBusMute(Master, muted)` |
| `audio.spacePlasma` | bool | — | `true` | `SpacePlasmaToggle` | Только «научный» космический слой (плазма/сонификация/радио): при `false` он не подмешивается в `Ambience`; гул кабины/станции/планет остаётся |
| `video.spin` | bool | — | `true` | `SpinToggle` | `MainMenu.cs:103` |
| `video.stars` | bool | — | `true` | `StarsToggle` | `MainMenu.cs:104` |
| `video.ps1` | bool | — | `true` | `Ps1Toggle` | `Ps1Overlay.EffectEnabled` |

**Маппинг громкости в dB:** `v <= 0.0001 ? -80f : Mathf.LinearToDb(v)`; для «перцептивной»
кривой можно `Mathf.Pow(v, 1.5f)` — зафиксировать одно правило в `AudioDirector` и покрыть тестом
(0% → −80 дБ, 100% → 0 дБ, монотонность).

**Миграция/устойчивость:**

- Файла нет → дефолты (файл не создавать до первого изменения/`Save`).
- Поле отсутствует → остаётся дефолт из инициализатора класса (System.Text.Json не трогает
  отсутствующие свойства) — это бесплатная миграция вперёд для новых полей.
- `NaN`/`Infinity`/вне диапазона → `Normalize()` клампит в `[0,1]`, нечисловое/`null` → дефолт.
- Битый JSON / не тот тип → переименовать в `settings.corrupt.json` (перезаписать), залогировать
  `Log.Warning`, использовать дефолты; не падать.
- `version > CurrentVersion` → прочитать известные поля, файл не перезаписывать до явного изменения
  (или сохранить копию `settings.v<N>.json` перед перезаписью) — по аналогии с `SaveMigrations`.
- Запись атомарная: `settings.tmp.json` → `File.Move(tmp, path, overwrite: true)`; сериализация
  синхронная (файл < 1 КБ), но по правилу «никаких блокирующих вызовов в основном потоке» — можно
  через `Task.Run`/`File.WriteAllTextAsync` с очередью «последнее состояние побеждает» (как в
  `SaveManager`, `:63-83`), с защитой от параллельных записей.
- Настройки **глобальные**, отдельно от `savegame.json`: применяются в меню до выбора сейва и
  переживают «Новую игру».

### 6.3. Секция «Звук» в `SettingsPanel`

**Проблема компоновки:** текущая рамка 360×250 (`SettingsPanel.tscn:26`) не вместит 5 слайдеров +
2 тумблера + существующие 4 тумблера + 2 кнопки. Варианты: (а) увеличить рамку до ~420×470 и/или
обернуть `Content` в `ScrollContainer`; (б) вкладки «Звук / Видео»; (в) две колонки. Для Phase 1
проще всего (а): `PanelWidth = 420`, `PanelHeight = 460` (константы `SettingsPanel.cs:37-38`), либо
сделать высоту по содержимому (`CustomMinimumSize = new Vector2(420, 0)` + `VBoxContainer` сам
растянет `PanelContainer`). Проверить на 640×480 логического разрешения: 460 px влезает с запасом
(480 − 2×14 полей). Если расти дальше — `ScrollContainer`.

**Структура узлов (добавить в `SettingsPanel.tscn` внутрь `Center/Frame/Content`):**

```
AudioHeader       Label          "ЗВУК" (цвет как у Header "НАСТРОЙКИ")
MasterRow         HBoxContainer  Label "Общая громкость" + HSlider MasterSlider (0..100, step 5, value 80) + Label "80%"
MusicRow          HBoxContainer  Label "Музыка"          + HSlider MusicSlider   (0..100, step 5, value 60) + Label "60%"
AmbienceRow       HBoxContainer  Label "Эмбиент"         + HSlider AmbienceSlider(0..100, step 5, value 70) + Label "70%"
UiRow             HBoxContainer  Label "Интерфейс"       + HSlider UiSlider      (0..100, step 5, value 80) + Label "80%"
SfxRow            HBoxContainer  Label "Эффекты"         + HSlider SfxSlider     (0..100, step 5, value 80) + Label "80%"
MuteToggle        CheckButton    "Без звука"
SpacePlasmaToggle CheckButton    "Космическая плазма (научный слой)"
--- (существующие SpinToggle, StarsToggle, Ps1Toggle, FullscreenToggle, RerollButton, CloseButton) ---
```

Требования к виджетам (в духе PS1-стиля, без новых ассетов): `HSlider` с `custom_minimum_size.X ≈ 150–170`,
`size_flags_horizontal = ExpandFill`, `focus_mode = All` (клавиатура: ←/→ меняют значение), `Label`
процента фиксированной ширины (~44 px) с выравниванием вправо, чтобы строки не «прыгали». Слайдеры
и тумблеры должны быть достижимы с клавиатуры (`Tab`/стрелки) — `VBoxContainer` уже даёт
focus-neighbors по порядку; проверить, что `_UnhandledInput` панели (`:159-168`) не съедает `ui_cancel`
раньше времени (он реагирует только на `ui_cancel`).

**Поведение (в `SettingsPanel.cs`):**

- `_Ready` (`:119-138`): получить слайдеры/тумблеры, `SetupAudioRows()` по образцу
  `SetupPs1Row()`/`SetupFullscreenRow()` (`:203-219`): если `AudioDirector`/`SettingsService`
  недоступны — скрыть/задизейблить аудио-строки (как PS1/Fullscreen в headless).
- `SyncTogglesFromSources()` (`:221-235`): дополнительно выставить слайдеры/тумблеры из
  `GameSettings.Current.Audio` через `SetValueNoSignal`/`SetPressedNoSignal`.
- `Slider.ValueChanged` (живое применение): `value/100f` → `GameSettings.Current.Audio.<bus> = v` →
  `AudioDirector.SetBusVolume(bus, v)`; обновить подпись `%`; проиграть короткий `UI_Slider`-тик
  (throttle 60 мс) на шине **этого** слайдера (для Master — на UI, но с учётом Master, он и так
  применяется). Если `muted == true` — слайдеры всё равно применяются к шинам (mute — отдельный
  флаг Master), но тик не слышен; подпись обновляется.
- `Slider.DragEnded` (или отложенный таймер 200 мс после последнего `ValueChanged`, чтобы покрыть
  клавиатурные изменения, где `DragEnded` может не прийти): предпросмотр `UI_Confirm` на
  соответствующей шине + `SettingsService.Save()`. Для `AmbienceSlider` предпросмотр — короткий
  фрагмент текущего эмбиента/`Ambience`-тест-тон, для `SfxSlider` — `SFX_Target_Cycle`, для
  `MusicSlider` — `MUSIC_Preview` (если музыки ещё нет — тихий `UI_Confirm`), для `UiSlider` —
  `UI_Click`.
- `MuteToggle.Toggled`: `AudioDirector.SetMuted(pressed)`; при **выключении** mute — `UI_Click`
  (первый слышимый звук); при включении — сначала `UI_Toggle_Off`, затем `SetMuted(true)` (или
  просто mute без звука); `Save()`.
- `SpacePlasmaToggle.Toggled`: `AudioDirector.SetSpacePlasmaEnabled(pressed)` (или поле в
  `AudioDirector`), `UI_Toggle_On/Off`, `Save()`.
- Новые сигналы панели (по образцу `[Signal] SpinToggled` / `StarsToggled`, `:46-58`):
  `MuteChanged(bool)`, `MasterVolumeChanged(float)` и т.п. — не обязательны, если панель сама зовёт
  `AudioDirector`/`SettingsService` (предпочтительно: аудио — не забота `MainMenu`). Существующие
  `SpinToggled`/`StarsToggled` можно оставить как есть, а сохранять `video.spin/stars` в
  `GameSettings` либо в панели, либо в `MainMenu` (в `MainMenu.cs:103-104` добавить запись +
  `Save()`).
- `MainMenu._Ready` (`:48-87`): после создания панели применить сохранённые `video.ps1` к
  `Ps1Overlay.EffectEnabled` и `video.spin/stars` — к панели; `SettingsPanel._Ready` может делать
  это сам в `SyncTogglesFromSources`. Аудио применяет `AudioDirector._Ready` — до сцены.
- «Закрыть»/Esc (`Dismiss`, `:237-241`): `Save()` (если были несохранённые изменения) + звук.

**Доступ к настройкам из полёта (Phase 3, минимально — можно и в Phase 1):**

- Вариант A (минимальный): в `SystemFlightView.tscn` под `Hud` добавить инстанс `SettingsPanel.tscn`
  (как `GuidePanel`), открывать по клавише `O` (или `F10`? — `F10` предложен под mute, см. §7) из
  `HandleCommands` с `ReleaseFlightControls()`, `MouseMode = Visible`, duck; для полёта скрыть
  `SpinToggle/StarsToggle/RerollButton` (новое свойство `SettingsPanel.VisualOptionsVisible = false`)
  и `FullscreenToggle` оставить. `Esc` закрывает панель (её `_UnhandledInput`, `:159-168`),
  `_ignoreEscapeUntilRelease` — как у других модалок.
- Вариант B (полноценный, позже): `Esc` в полёте открывает компактное меню паузы «Продолжить /
  Настройки / Выйти в главное меню», и уже оттуда — настройки и портальный выход. Это меняет
  текущее поведение `Esc` (`SystemFlightView.cs:560-575`) и требует решения владельца; в Phase 1–2
  не трогаем.

---

## 7. Горячие клавиши mute / громкости

- **Занятые клавиши в полёте:** `W S A D Q E`, `↑↓←→`, `Shift`, `Ctrl`, `Space`, `T`, `F`, `G`, `X`,
  `M` (рынок/закрыть рынок — `:637`, `:812`), `Tab`, `C`, `H`/`F1`, `Esc`, `1–4`, `R`, `S`, `B`, `N`
  (в панелях), `–`/`=`/`0` (в `StarSystemView`, `:366-375`). В меню: `↑↓`, `Enter`, `H`/`F1`, `Esc`.
- **`M` нельзя делать глобальным mute** — конфликт с рынком. `ScrollLock` ненадёжен на ноутбуках
  (часто отсутствует/перехватывается Fn). `-`/`=` конфликтуют с `StarSystemView` и `Ctrl`-торможением.
- **Предложение:** в Phase 1 — **только настройки** (слайдеры + тумблер `MuteToggle`), без горячих
  клавиш. В Phase 5 (опционально, по желанию владельца) — глобальный **`F10` = mute/unmute**:
  - свободен во всех сценах (проверено по списку выше);
  - обработка в `AudioDirector._UnhandledKeyInput` (autoload в дереве; включить
    `SetProcessUnhandledKeyInput(true)` в `_Ready`), чтобы не воровать клавишу у GUI/слайдеров:
    ```csharp
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F10 } && IsEnabled)
        {
            SetMuted(!Muted); // + Save() через SettingsService (или событие MuteChanged → панель)
            GetViewport().SetInputAsHandled();
            Log.Info("AudioDirector", Muted ? "Звук выключен (F10)." : "Звук включён (F10).");
        }
    }
    ```
  - при снятии mute — короткий `UI_Click` (подтверждение);
  - если в этот момент открыт `SettingsPanel`, его `MuteToggle` должен синхронизироваться:
    `AudioDirector` шлёт C#-событие `MutedChanged`, панель подписывается в `_Ready` и делает
    `SetPressedNoSignal` (или панель синхронизируется в `_Process`, пока видима);
  - в `MainMenu` строка подсказок (`StatusHints`, `:31`) и `SystemFlightView` `_help` (`:121`) +
    `README.md` дополняются «F10 — звук вкл/выкл» (если функция включена).
- Горячие клавиши громкости (например, `F11`/`F12` или `PgUp/PgDn`) не рекомендуются: `PgUp/PgDn`
  используются в `GuidePanel` (`:339-342`, `:370-378`), а глобальные F-клавиши легко конфликтуют с
  ОС/оверлеями. Достаточно слайдеров в настройках.

---

## 8. Тестирование и верификация

### 8.1. Юнит-тестируемая логика (чистое ядро, xUnit, без движка)

| Компонент | Где | Что проверять |
|---|---|---|
| `AudioSettings` / `GameSettings` / `SettingsSerializer` | `src/Core/Settings/` | Дефолты (Master 0.80, Music 0.60, Ambience 0.70, UI 0.80, SFX 0.80, muted false, plasma true); кламп `<0`, `>1`, `NaN`, `Infinity`; round-trip JSON; отсутствующие поля → дефолты; лишние/неизвестные поля игнорируются; битый JSON → `null`/дефолты (без исключения); `version > CurrentVersion`; будущая миграция; отсутствие файла; атомарная запись (tmp → move) во временном каталоге. |
| `CueThrottle` | `src/Core/Audio/` | Минимальный интервал на кью: повтор раньше интервала отбрасывается, позже — проходит; независимость кью; монотонность при одинаковых метках времени; сброс. |
| `PortalAudioTimeline` (маленькая чистая state-machine: `Idle/Absorbing/Holding/Releasing`, принимает `BeginAbsorb(d)`, `ReachPeak(hold, indefinite)`, `BeginRelease(d, aborted)`, `End`, `Cancel` и выдаёт список команд `StartRiser(d)`, `StopRiser`, `StartHoldLoop`, `StopHoldLoop`, `PlayPeak`, `PlayBoom(d)`, `PlayAbortWhoosh(d)`, `DuckPortal`, `ReleaseDuck`) | `src/Core/Audio/` | Полный `ChangeSceneAbsorb`-таймлайн (absorb→peak→release→end); `BeginAbsorb`+`SwapSceneAndRelease` (indefinite hold); `hold=0` (peak и release в одном кадре); абортивный release (нет `PlayBoom`); `Stop`/`Cancel`; защита от повторного `Peak`/`Release`; `Play(d)` (35/30/35). `AudioDirector` использует этот же класс (или тестируемую таблицу команд), поэтому тесты покрывают реальное поведение. |
| `FlightAudioTracker` | `src/Core/Audio/` | Прогон снимков (можно через `GameServer`/loopback, как в `WorldSimulationTests`, или вручную собранные `SimulationSnapshot`): включение суперкруиза; отказ (нет топлива / станция / тело в 16 SU / уже активен); ручное выключение vs автосброс при `Fuel <= 0` и при входе в конверт; фронты `DockedStation`/`DockedBodyIndex`; порог низкого топлива и гистерезис; `Destroyed`; `Computer.Faulted/Alarm/ChargeReady`; отсутствие повторных событий на неизменных снимках (идемпотентность). |
| `AmbienceResolver` (тип планеты/состояние → id профиля) | `src/Core/Audio/` | Детерминированное сопоставление `PlanetType → profileId` (в т.ч. `GasGiant` без посадки); `spacePlasma=false` → слой исключён. |
| `LinearToDb` | `AudioDirector` / утилита | 0 → −80 дБ; 1 → 0 дБ; монотонность; отсутствие `-Infinity`/`NaN`. |

Тестовые файлы (предложение): `tests/UnitTests/AudioSettingsTests.cs`, `CueThrottleTests.cs`,
`PortalAudioTimelineTests.cs`, `FlightAudioTrackerTests.cs`, `AmbienceResolverTests.cs`.

### 8.2. Headless / dummy-драйвер

- `AudioDirector.IsEnabled == false` при `OS.HasFeature("headless")`, `DisplayServer.GetName() == "headless"`,
  `AudioServer.GetDriverName() == "Dummy"` (RDP-синдром, `MEMORY.md:583-584`).
- В этом режиме: одна строка `Log.Info("AudioDirector", "звук отключён (...")` при старте; никаких
  `AudioStreamGenerator`/плееров; все статические вызовы — no-op; смена сцен, портал и настройки
  работают без ошибок в логе.
- Счётчики/журнал кью (`CueCounters`, кольцевой буфер последних 64 событий) работают и в
  выключенном режиме — по ним автотест/смоук может убедиться, что события дошли (например,
  «Новая игра» → зафиксированы `UI_Click`, `PORTAL_Absorb_Riser`, `PORTAL_ReachPeak`,
  `PORTAL_BeginRelease`, `ENGINE_Loop`).
- Смоук-команда (запускает другой агент/CI, здесь не выполнялась):
  `godot --headless --path . --quit-after 120` (или существующий headless-смоук проекта) — в логе
  ровно одна строка об отключённом звуке, ноль `ERROR`/`SCRIPT ERROR`.

### 8.3. Проверка срабатывания событий без слышимого вывода

- **Журнал кью:** опциональный флаг (пользовательский аргумент после `--`, например `-- --audio-log`,
  или переменная окружения) включает `Log.Info("AudioDirector.Cue", "<cue> bus=<bus> vol=<v> pitch=<p> src=<...>")`.
  Прогон сценария + grep по логу — быстрый способ проверить порядок и параметры без аудиокарты.
- **Счётчики:** `AudioDirector.GetCueCount(string cueId)` / `ResetCounters()` — для отладочных
  оверлеев/автотестов.
- **Оффлайн-WAV:** синтез каждого кью в `float[]`/WAV в unit-тесте (или утилитой из
  `audio-soundscape.md`): проверять конечность сэмплов (нет `NaN`/`Infinity`), пик ≤ −1 dBFS (нет
  клиппинга), отсутствие DC-смещения, плавные начало/конец (fade-in/out ≥ 2 мс), для лупов —
  непрерывность на стыке (разница последнего и первого сэмпла мала). Временные файлы — только с
  префиксом `zz_audc_*` и удалять после проверки.

### 8.4. Ручная матрица проверки

| # | Сценарий | Ожидаемо |
|---|---|---|
| 1 | Меню: стрелки ↑↓, мышь по кнопкам, Enter, клик | Hover на каждую смену подсветки (не на повтор), Click на нажатие; disabled «Продолжить» молчит |
| 2 | Меню: «Путеводитель» → навигация, вход в статью, DLC-тизер (1.2 с), «предзаказ», закрытие H/Esc | Open/Select/Confirm/модем→стингер/Preorder/Back/Close; эмбиент приглушён, после закрытия восстановлен |
| 3 | Меню: «Настройки» → все 5 слайдеров, mute, plasma, тумблеры, «Другая планета», закрытие | Громкость меняется вживую; тик/предпросмотр на релизе; Reroll кроссфейдит эмбиент; после перезапуска значения сохранены |
| 4 | Настройки: битый/отсутствующий `settings.json`, значения −5/150/NaN | Нет падения; кламп/дефолты; предупреждение в логе |
| 5 | «Новая игра» | Клик → absorb-riser (0.35 с) → пик/дрон (0.06 с) → boom (0.35 с) → эмбиент полёта (гул кабины + тихая плазма); без щелчков/паузы на свопе |
| 6 | «Продолжить» (валидный сейв; искусственно медленная загрузка) | Riser сразу; hold-дрон тянется всю загрузку; boom + эмбиент полёта |
| 7 | «Продолжить» (битый сейв: удалить/испортить `savegame.json` и бэкапы) | Абортивный release без boom, мягкий возврат эмбиента меню, `UI_Denied`/предупреждение |
| 8 | Полёт: Shift/Ctrl (тяга), W/S/A/D/Q/E (вращение) | Плавный рост тона/громкости двигателя, спад при сбросе; без кликов/дребезга |
| 9 | Полёт: `X` в открытом космосе (вне 16 SU) | Whoosh включения + морф в суперкруиз-луп; `X` снова — мягкий сброс |
| 10 | Полёт: `X` у планеты/станции (в конверте), при 0 топлива, на станции | `UI_Denied` (+`WARN_Supercruise_Denied`), без whoosh; throttle при спаме |
| 11 | Полёт: суперкруиз до 0 топлива / до входа в конверт | `AutoDrop` + предупреждение (топливо/гравитационная яма), отличное от ручного сброса |
| 12 | Полёт: `G` далеко от станции / `G` в радиусе / отход тягой | Denied / док-зажим + гул станции / отстыковка + возврат орбитального эмбиента |
| 13 | Полёт: `F` без цели / далеко / в радиусе | Denied / Denied / `SFX_Dock_Planet` + смена эмбиента (заглушка/биом) |
| 14 | Полёт: `M` (стыкован) → ↑↓, `B`, `N` (успех/нет денег/нет товара), `M`/Esc, авто-закрытие при отстыковке | Open/Select/Buy/Sell/Denied/Close; duck −6 дБ на время панели |
| 15 | Полёт: `Tab` → выбор, Enter/T, Tab/Esc | Open/Select/TargetSet/Close |
| 16 | Полёт: `C` → `1–4`, `R`, `S`, `Esc`/`C`; сбой/тревога/заряд Archi16 | CRT on/off, клавиши, реле, сбой/тревога, тихий цикл заряда и «готово» на 1000 |
| 17 | Полёт: `H`/F1 → навигация, закрытие | Как в меню; двигатель/эмбиент приглушены, после закрытия восстановлены |
| 18 | Полёт: `Esc` при открытой модалке vs без модалок | Модалка закрывается со звуком; без модалок — портал в меню, двигатель гаснет, boom, эмбиент меню |
| 19 | Полёт: топливо < 20% / < 5%, предел скорости у тела, перегрузка | Предупреждения с гистерезисом, без бесконечного дребезга |
| 20 | `StarSystemView`, `UniverseOverview`: вход, выбор, `Esc`/«Назад» | Эмбиент сцены, Select, портал в меню + эмбиент меню |
| 21 | RDP-сессия без аудиоустройства / `--headless` | Одна строка «звук отключён», 0 ошибок, все переходы работают |
| 22 | F10 (если включён) в меню, в полёте, при открытых настройках | Mute/unmute, синхронизация тумблера, сохранение в `settings.json` |
| 23 | Быстрое переключение сцен/повторные вызовы портала | Нет наложения двух порталов/боёв, `PortalEnd` всегда снимает duck |

### 8.5. Производительность

- Бюджет `AudioDirector._Process`: среднее ≤ 0.2 мс/кадр, без всплесков > 1 мс на кадре 60 fps
  (генерация сэмплов на главном потоке/в отдельном потоке — по `audio-architecture.md`; пул
  генераторов ограничить: двигатель 1, суперкруиз 1 (кроссфейд), эмбиент 2–3, портал 2, one-shot
  пул 8–12).
- Тяжёлые буферы (лупы двигателя/эмбиента/портала) синтезировать **заранее** (при старте
  autoload'а/в меню/лениво с pre-warm), а не в кадр пика портала или первого включения тяги —
  иначе микрофриз на свопе/старте полёта.
- `SetEngineState` — без аллокаций (struct-параметры, кэшированные поля, никаких `string.Format`/
  LINQ/создания словарей в кадре).
- Замеры: Godot-профайлер (Monitor → Process Time / Physics Time) или логирование времени кадра в
  30-секундном полёте со всеми слоями (эмбиент + двигатель + суперкруиз + UI-клики + портал);
  сравнить с базовой линией без звука; отдельно — пик портала (absorb/hold/release) и момент
  первого включения двигателя.

---

## 9. Поэтапный план внедрения

Оценки: **S** — до ~1 дня, **M** — 2–4 дня, **L** — больше недели (один агент, с тестами и
ручной проверкой). Каждая фаза заканчивается сборкой без предупреждений, зелёными тестами,
обновлением `MEMORY.md` и ручной проверкой по матрице §8.4 (соответствующие строки).

### Phase 1 — «Каркас: AudioDirector + UI-звук + меню + настройки» (M)

**Цель:** звук появляется в меню и UI, настройки сохраняются, сервис безопасен в headless.

- **Новые файлы:**
  - `src/Audio/AudioDirector.cs` + `src/Audio/AudioDirector.tscn` — autoload: шины, пул плееров,
    статический фасад, no-op при headless/dummy, `_Process` (сглаживание/watchdog/фидер), журнал
    кью/счётчики; для синтеза — использовать `PcmSynth`/рецепты из `audio-architecture.md` и
    `audio-soundscape.md` (если их ещё нет — временные простые тональные заглушки с тем же API).
  - `src/Audio/AudioCues.cs` (enum'ы `UiCue`, `SfxCue`, `AmbienceState`, `AudioBusId`, `AmbienceParams`).
  - `src/Core/Audio/CueThrottle.cs`, `src/Core/Audio/LinearGain.cs` (или в `AudioDirector`).
  - `src/Core/Settings/AudioSettings.cs`, `VideoSettings.cs`, `GameSettings.cs`, `SettingsSerializer.cs`;
    `src/Settings/SettingsService.cs`; `default`-путь `user://settings.json`.
  - `tests/UnitTests/AudioSettingsTests.cs`, `CueThrottleTests.cs`.
- **Изменяемые файлы:**
  - `project.godot` — autoload `AudioDirector`.
  - `src/UI/Widgets/PsxMenuButton.cs` — hover в `RefreshHighlight` (при `animate && highlighted`),
    `ButtonDown`/`Pressed` → `UI_Click`.
  - `src/UI/Menus/SettingsPanel.cs` + `SettingsPanel.tscn` — секция «Звук» (5 слайдеров, mute,
    plasma), `SetupAudioRows`, `SyncTogglesFromSources`, live-apply + сохранение; увеличить рамку/
    скролл; применить сохранённые `video.spin/stars/ps1` при старте.
  - `src/UI/Menus/MainMenu.cs` — `SetSceneAmbience(MainMenu, planet.Seed, planet.Type)` в
    `RefreshBackground`, reroll-звук/кроссфейд, `UI_Panel_Open/Close` в `OnGuide/OnSettings`,
    quit fade, сохранение `video`-тумблеров.
  - `src/UI/Guide/GuidePanel.cs` — хуки `Open/Close/MoveListSelection/SetFocus/ActivateListSelection/
    OpenEntry/BackToList/ScrollArticle/TryPreorder/_Process` (UI/Guide кью).
  - `src/UI/Menus/UniverseOverview.cs` (опционально: звук «Назад» — portal появится в Phase 2).
- **Риски:** размер панели настроек на 640×480; отсутствие синтезатора к моменту старта (заглушки);
  порядок autoload'ов; случайный двойной звук при переключении панелей; конфликт фокуса слайдеров
  с клавиатурной навигацией.
- **Критерии приёмки:** в меню слышны hover/click/панели/reroll/эмбиент; все 7 аудио-полей
  меняются вживую, сохраняются в `user://settings.json` и восстанавливаются после перезапуска;
  битый/отсутствующий файл не роняет игру; headless/RDP — одна строка в лог, 0 ошибок; юнит-тесты
  настроек/троттлинга зелёные; в `README.md`/`MEMORY.md` — запись.

### Phase 2 — «Портал: звук перехода, привязанный к фазам `WarpOverlay`» (S–M)

**Цель:** портал звучит синхронно с фазами absorb/hold/release во всех переходах, меню и игра
передают эмбиент без разрывов.

- **Новые файлы:** `src/Core/Audio/PortalAudioTimeline.cs`; `tests/UnitTests/PortalAudioTimelineTests.cs`.
- **Изменяемые файлы:**
  - `src/UI/Overlays/WarpOverlay.cs` — 4 вызова `AudioDirector.Portal*` (см. §4.3) + опциональный
    флаг `aborted` у `Release`/`SwapSceneAndRelease`/`ChangeSceneAbsorb` при ошибке `SwapScene`.
  - `src/Audio/AudioDirector.cs` — реализация `PortalBeginAbsorb/ReachPeak/BeginRelease/End/Cancel`,
    portal-duck, отложенный запуск эмбиента, заказанного во время hold.
  - `src/Gameplay/Ship/SystemFlightView.cs` — `SetSceneAmbience(this, FlightOrbit, ...)` в `_Ready`
    и `ClearSceneAmbience(this)` в `_ExitTree`; погасить двигатель при `_leaving` (или watchdog).
  - `src/UI/Menus/MainMenu.cs` — `ClearSceneAmbience(this)` в `_ExitTree`; проверка абортивного
    release в `ContinueAsync` (`Release(0.2f, aborted: true)`).
  - `src/Gameplay/Universe/StarSystemView.cs`, `src/UI/Menus/UniverseOverview.cs` — эмбиент сцены и
    `ClearSceneAmbience` в `_ExitTree`.
- **Риски:** рассинхрон звука и шейдера при смене `DefaultAbsorb/Hold/Release`/`Play(d)`; зависание
  hold-дрона при `holdIndefinitely` (забыли `Release`) — нужен предохранитель/`PortalCancel`;
  щелчок при свопе сцены (новая сцена стартует громко) — лечится запуском «под порталом» с −12 дБ;
  ошибка `ChangeSceneToFile` оставляющая портал навсегда — обработать abort.
- **Критерии приёмки:** «Новая игра», «Продолжить» (успех и ошибка), `Esc` из полёта, `Esc` из
  `StarSystemView`, «Назад» из `UniverseOverview` звучат по таймлайну §5.2; длительность riser =
  absorb, boom стартует в момент release; после release эмбиент новой сцены выходит на уровень;
  нет двойных/зависших звуков при быстрых переходах; тесты `PortalAudioTimelineTests` зелёные;
  headless-смоук без ошибок.

### Phase 3 — «Полёт: двигатель, суперкруиз, стыковка, панели, предупреждения» (M)

**Цель:** каждый значимый пилотский ввод и состояние имеют звуковую обратную связь; космос тихий.

- **Новые файлы:** `src/Core/Audio/FlightAudioTracker.cs`, `AmbienceResolver.cs`;
  `tests/UnitTests/FlightAudioTrackerTests.cs`, `AmbienceResolverTests.cs`.
- **Изменяемые файлы:**
  - `src/Gameplay/Ship/SystemFlightView.cs` — `_audioTracker` + `SetEngineState` в `_Process`
    (`:599-611`), `SetModalDuck`; `UI_*`/`SFX_*`/`UI_Denied` в ветках `HandleCommands`
    (`:631-833`), предпроверки `X`/`F`/`G`/`B`/`N`/`1–4`; звук `UI_Panel_Open/Close` при
    открытии/закрытии рынка/карты/ПК/путеводителя (включая авто-закрытие рынка `:1124-1127`);
    опционально доступ к настройкам из полёта (`O` или пункт паузы — по решению владельца).
  - `src/Gameplay/Ship/SystemMapOverlay.cs` — при желании сигнал/хук смены выбора (или сравнение
    `SelectedBody` в хосте, чтобы не менять виджет).
  - `src/Audio/AudioDirector.cs` — реализация `SetEngineState` (сглаживание, морф в суперкруиз,
    watchdog), `SetModalDuck`, звуки `ENGINE_*`, `SFX_*`, `WARN_*`, `COMP_*`.
  - `src/UI/Guide/GuidePanel.cs` — если в полёте нужны те же звуки, что в меню (уже из Phase 1).
  - `src/Core/Data/Enums.cs`/`AmbienceResolver` — таблица `PlanetType → профиль` (без изменения
    самой enum, только маппинг в аудио-слое).
- **Риски:** ложные «отказы» из-за расхождения предпроверки с ядром (условия в
  `WorldSimulation.cs:914-925, 968-974, 992-998, 1012-1033, 1045-1055`) — держать предпроверки
  максимально близкими к ядру и покрыть тестами `FlightAudioTracker`; громкий/навязчивый двигатель
  (космос должен быть тихим — двигатель слышен «через корпус», не как реактивный рёв); конфликт
  `SetEngineState` с панелями (duck); пропуск фронтов при низком FPS (трекер по снимкам, а не по
  кадрам ввода — фронты не теряются, т.к. снимки приходят каждый тик; если состояние успело
  измениться и вернуться между снимками — маловероятно на 60 Гц, но `Supercruise` живёт ≥ тика).
  Позже — заменить предпроверки на `Notice`/`LastRejectReason` из ядра.
- **Критерии приёмки:** строки матрицы §8.4 №8–19, 23 проходят; в орбите фон тихий (только гул
  кабины + тонкий плазменный слой, уровень согласован); «отказ» слышен для `X/F/G/B/N/1–4`, но не
  при успехе; стыковка/отстыковка меняют эмбиент; портал из полёта гасит двигатель; тесты
  трекера зелёные.

### Phase 4 — «Планеты, биомы, посадка, подводный мир, ровер/существа» (L, после/вместе с посадкой)

**Цель:** процедурный звук мира за пределами орбиты — по типам планет и фазам посадки.

- **Зависимости:** реализация посадки по `docs/landing-plan.md` (Phase A — управляемая посадка с
  субфазами Approach/Entry/Descent/Touchdown/Takeoff), сцены поверхности/атмосферы, подводные и
  роверные прототипы. Аудио-интеграция идёт параллельно/следом: нужны поля фазы/прогресса
  посадки и биома в снимке/сцене.
- **Новые файлы (ориентир):**
  - `src/Core/Audio/LandingAudioTracker.cs` (фронты `LandingPhase`/`Progress`/`EntryHeat` → события),
    `src/Core/Audio/BiomeAmbienceCatalog.cs` (детерминированное сопоставление `PlanetType`/биом →
    профиль эмбиента и параметры ветра/погоды/фауны).
  - `src/Audio/Ambience/…` профили (или данные в `AudioDirector`).
  - `tests/UnitTests/LandingAudioTrackerTests.cs`, `BiomeAmbienceCatalogTests.cs`.
- **Изменяемые файлы:** будущие сцены/контроллеры посадки и поверхности (`LandingController`,
  поверхностные сцены, `underwater_*`, `rover_*`), `AudioDirector` (состояния `Atmosphere`,
  `Landed`, `Underwater`; параметры `density01`/`intensity01`; кроссфейды), `SystemFlightView`
  (заглушка `SFX_Dock_Planet`/`AMB_Landed` до появления полноценной посадки), `docs/landing-plan.md`
  (ссылки на звуковые хуки — по согласованию с владельцем).
- **Риски:** объём и сложность синтеза разнообразных биомов (L); производительность при нескольких
  слоях (ветер + фауна + двигатель + музыка); зависимость от ещё не реализованных сцен; риск
  «шумного хаоса» — нужен общий микс-бюджет и приоритеты (интерфейс > предупреждения > двигатель >
  эмбиент > музыка).
- **Критерии приёмки:** для каждого типа планеты (кроме GasGiant — только орбита) есть отличимый
  эмбиент при посадке/в атмосфере; таймлайн посадки 8 с и взлёта 4 с озвучен по субфазам;
  переход «орбита → вход в атмосферу → снижение → касание → поверхность → взлёт» без разрывов;
  подводный режим переключает эмбиент; всё воспроизводимо по сиду планеты; headless/RDP — no-op;
  ручная матрица дополнена строками по посадке/биомам.

### Phase 5 — «Полировка: NASA-слой, вариации, ducking, музыка, удобство» (M)

**Цель:** звук становится цельным и «дорогим» без новых ассетов.

- **Работы:**
  - Тонкий научный слой (NASA-сонификация): плазменные частоты, магнитосферные тона у планет,
    радио-всплески у звёзд/чёрных дыр; всегда очень тихо, отключаем тумблером `spacePlasma`;
    обновление параметров из `SystemFlightView` по близости тел (`SetPlanetProximity`).
  - Вариативность: ±2% pitch на UI/SFX, несколько вариантов семплов/тембров на кью (детерминированно
    от счётчика/сида), лёгкая стохастика в ветре/фауне.
  - Ducking-политика: панели −6 дБ, портал −12 дБ, предупреждения/важные SFX (приоритетная шина
    или sidechain-подобное приглушение эмбиента), плавные переходы без щелчков; лимитер/нормализация
    на `Master`.
  - Процедурная музыка/скор (шина `Music`): меню-тема по сиду планеты, смена настроения в полёте/
    портале, стингеры (смена, финал) — по `audio-soundscape.md`.
  - Опционально: глобальный `F10` mute (§7), подсказки в `MainMenu.StatusHints`/`_help`/`README`.
  - Аудит микса на реальных колонках/наушниках (громкость, утомляемость, баланс шин).
- **Риски:** перегруз/утомляемость от обилия слоёв; расхождение громкостей между кью; сложность
  балансировки без «золотого» референса; лишние генераторы (производительность).
- **Критерии приёмки:** все шины сбалансированы (нет клиппинга на Master при максимальных
  настройках и одновременном портале+эмбиенте+предупреждении); `spacePlasma` отключает только
  научный слой; нет «щелчков» на старте/стопе/смене слоёв; F10 (если включён) работает и
  синхронизируется с настройками; бюджет `AudioDirector._Process` в рамках §8.5; обновлены
  `MEMORY.md`, `README.md` (управление и настройки звука), при необходимости `ROADMAP.md`.

### Сводка по фазам

| Фаза | Содержание | Оценка | Ключевые файлы |
|---|---|---|---|
| 1 | `AudioDirector` autoload + UI SFX + меню + настройки/персистентность | **M** | `project.godot`, `src/Audio/*`, `src/Core/Settings/*`, `src/Settings/*`, `PsxMenuButton.cs`, `SettingsPanel.*`, `MainMenu.cs`, `GuidePanel.cs` |
| 2 | Портал: звук фаз `WarpOverlay`, эмбиент сцен, абортивный release | **S–M** | `WarpOverlay.cs`, `src/Core/Audio/PortalAudioTimeline.cs`, `AudioDirector.cs`, `MainMenu.cs`, `SystemFlightView.cs` (ambience hook), `UniverseOverview.cs`, `StarSystemView.cs` |
| 3 | Полёт: двигатель/суперкруиз/стыковка/панели/предупреждения | **M** | `src/Core/Audio/FlightAudioTracker.cs`, `AmbienceResolver.cs`, `SystemFlightView.cs`, `AudioDirector.cs` |
| 4 | Планеты/биомы/посадка/подводный мир/ровер | **L** | будущие сцены посадки/поверхности, `LandingAudioTracker.cs`, `BiomeAmbienceCatalog.cs`, `AudioDirector.cs` |
| 5 | Полировка: NASA-слой, вариации, ducking, музыка, F10 | **M** | `AudioDirector.cs`, `audio-soundscape.md`, `README.md`, `MEMORY.md` |

### Документация (обновлять по мере фаз)

- `MEMORY.md` — changelog каждой фазы (что добавлено, где, как проверено), известные ограничения
  (`// TODO: [TECH]` дублировать в «Известные проблемы»), при необходимости ADR по `AudioDirector`
  (autoload, шины, настройки в `user://settings.json`).
- `README.md` — раздел «Звук и настройки»: где менять громкость (меню → Настройки → Звук; в полёте —
  после Phase 3), что такое «Космическая плазма», опциональный `F10`; обновить список управления,
  если появятся новые клавиши (`O` для настроек в полёте, `F10`).
- `docs/audio-architecture.md`, `docs/audio-soundscape.md` — сверить enum'ы кью и имена шин с §3–4
  этого документа; ссылку на `docs/audio-integration.md` добавить в оба.
- `docs/landing-plan.md` (Phase 4) — по согласованию с владельцем дополнить §2 звуковыми хуками
  (сейчас там только упоминание «звук — отдельная задача», §8.3).

---

*Документ подготовлен по результатам read-only аудита исходников на 2026-12-14. Существующие файлы
не изменялись; временные файлы не создавались.*
