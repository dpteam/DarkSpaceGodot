# Dark Space — юзабилити, онбординг и помощь игроку, Phase 1

**Дата:** 2026-12-17
**Ветка:** `zz/usability` (от `2f0960a`)
**Движок:** Godot 4.7.1 stable (.NET), C# 12 / net8.0, PS1 640×480
**Статус:** Phase 1 реализована; сборка 0/0, unit/integration тесты зелёные, headless-смоук
`SystemFlightView.tscn` — exit 0 без ошибок.

---

## 1. Аудит трения: где новичок теряется

| Место | Проблема | Решение Phase 1 |
|---|---|---|
| Главное меню | Непонятно, что нажимать при первом запуске и при наличии сейва; «Продолжить» vs «Новая игра» без объяснения последствий | `NextStepAdvisor` даёт шаг `menu.continue` / `menu.new_game` с короткой подсказкой; `QuickHelpCatalog` — статья «С чего начать» и «Сохранение». Сам `MainMenu.cs/.tscn` не менялся (его ведёт другой агент); готовый оверлей подключается одной строкой. |
| Станция: хаб | Игрок не понимает цепочку «клерк → контракт → шлюз»; не видит, куда идти, если доска пуста или мало топлива | `NextStepAdvisor` (этап `StationHub`): заправка → шлюз при активном/выбранном контракте → терминал контрактов → клерк, а также рынок при грузе и верфь. Standalone-компонент `HubOnboardingCompanion` (без правки `StationHubView.cs`) создаёт свой `CanvasLayer` + `OnboardingOverlay`. |
| Станция: управление | Стена подсказок в нижней строке; бег `Shift` легко пропустить | Короткие статьи `QuickHelpCatalog` («WASD — идти, Shift — бег, Space — прыжок»), контекстные промпты «Нажмите …, чтобы …», подсказка «Зажмите Shift, чтобы бежать». |
| Полёт: что делать | Новичок не знает порядок «выбрать цель → автопилот/тяга → стыковка/посадка», путается в `N/T/G/F/X` | `NextStepAdvisor` (этап `Flight`) ведёт по шагам: выбор цели → полёт/автопилот → зона доводки → `G` стыковка / `F` посадка → выход на станцию; при готовом контракте ведёт к станции даже с другой целью. |
| Полёт: перегруженные подсказки | `FlightHelpCompact` — две длинные строки с жаргоном; новичок не успевает прочитать | `OnboardingOverlay` показывает одну компактную карточку «ЧТО ДАЛЬШЕ?» с заголовком, действием и (в профиле «Новичок») коротким пояснением. Одноразовые советы «Как лететь», «Автопилот», «Сохранение» показываются по приоритету и исчезают по таймеру. |
| Полёт: стыковка/посадка | Неочевидно, что `G` в зоне доводки запускает авто-доводку, а `F` в зоне посадки — автопосадку; при нехватке топлива нет понятного «что делать» | `MovementAssistRules.EvaluateDockAssist/EvaluateLandingAssist` дают сигналы `Far/Assisted/InRange` и `CanLand/NeedsFuel`; шаги и советы объясняют простыми словами; предупреждение «Мало топлива» с повторяемым кулдауном. |
| Поверхность: вылазка | Непонятно, как вернуться и что делать при опасности; бег и прыжок неочевидны | `NextStepAdvisor` (этап `Surface`): опасная среда → корабль → все находки собраны → исследование. Одноразовый совет про бег (`Shift`/`LB`) появляется через 1.2 с прогулки. |
| Сохранение и контракты | Игрок не знает про `F5/F9` и слоты в паузе; как сдавать контракт | Статьи «Сохранение», «Как сдать контракт», «Контракты»; совет «Сохранение» при стыковке; шаг `flight.report_docked` / `flight.report_mission`. |
| Порог входа | Помощь либо одна на всех, либо «режим СДВГ» целиком | Три профиля помощи (`Новичок` / `Стандарт` / `Ветеран`), отдельный переключатель подсказок, сворачиваемая карточка, «не показывать снова» для советов. |
| Передвижение | Нет descubrability бега/помощи, застревание не объясняется | `MovementAssistRules`: переключаемый бег для «Новичка», правило показа подсказки бега, `StuckDetector` + `StuckRecoverySuggestion`, автодоворот камеры по кнопке, мягкая наводка маркера (только данные, физика не меняется). |

---

## 2. Чистое ядро (`src/Core/Onboarding/**`, без Godot и системных часов)

| Файл | Содержимое |
|---|---|
| `AssistProfile.cs` | `AssistProfileKind` (`Beginner/Standard/Veteran`), `HintDetailLevel`, `AssistProfile` (флаги: карточка, советы, движение, стыковка, посадка, предупреждения, переключаемый бег, автодоворот, длительность совета, множитель кулдауна), `AssistProfiles.Get/NormalizeKind/Cycle/StatusLine/All`. |
| `OnboardingState.cs` | Состояние схемы 1: `SchemaVersion`, `Profile`, `HintsEnabled`, `CardCollapsed`, `DismissedHints` («не показывать снова»), `CompletedSteps`, `HintSeenCounts`, `HintLastShownAt`. `Normalize()` чинит null/битые коллекции, клампит enum/счётчики/время (0…100000, 0…1e9 с), обрезает id до 64 символов, ограничивает коллекции 128 записями и сортирует их для воспроизводимого JSON. `ToJson`/`TryFromJson` (camelCase, строковый enum, комментарии/висячие запятые/числа-строки; будущая схема > 1 и битый JSON → `false` и дефолты), `Clone`, `RecordHintShown`, `DismissHint`, `ResetProgress`, `ResetToDefaults`. |
| `NextStepAdvisor.cs` | `OnboardingStage` (`MainMenu/StationHub/Flight/Surface`), `StepTargetKind`, `OnboardingStepIds`, `OnboardingSituation`, `OnboardingStep`, `NextStepAdvisor.Advise(situation)`. Учитывает контракт/заявку/предложения/топливо/груз/верфь в хабе; в полёте — разрушение, посадку/взлёт/поверхность, док, сдачу контракта, «Каскадёр», автопилот, выбор цели, станцию (далеко/доводка/захват), планету (коридор/топливо/газ), режим `ClassicElite` vs `Frontier6DOF`; на поверхности — опасность/корабль/все находки/исследование. Глифы — через `PromptFormatter`. |
| `MovementAssistRules.cs` | `EvaluateDockAssist` → `DockAssistSignal` (`Proximity`, `HintId`, `Highlight`, `PulseRateHz`, `MarkerScale`); `EvaluateLandingAssist` → `LandingAssistSignal`; `ComputeSteeringAssist` (угол, поправки, яркость маркера в конусе); `AutoCenterCamera` (плавный доворот с коротким путём через ±π и клампом тангажа); `ResolveSprint/UpdateSprintToggle/ShouldShowSprintHint`; `StuckRecoverySuggestion`; `WrapAngle`; `StuckDetector` (порог 1.6 с, копит только при попытке идти без смещения). Все функции устойчивы к NaN/∞. |
| `GameplayHintDirector.cs` | `GameplayHintKind` (`NextStep/Movement/Docking/Landing/Surface/Warning`), `GameplayHint`, `HintPresentation`, `GameplayHintDirector.IsAllowed/IsKindAllowed/Evaluate/DismissActive/Clear/ActiveHint/WasRepeat`. Выбор по приоритету (при равенстве — по id), активная подсказка удерживается пока есть в кандидатах и не истекла, одноразовость (`OneShot`), кулдаун с масштабом профиля, длительность совета, скрытые навсегда, фильтрация по профилю. Время передаётся вызывающим кодом (секунды). |
| `QuickHelpCatalog.cs` | 19 коротких статей (`QuickHelpCategory`, `QuickHelpEntry`): первые шаги, ходьба/полёт/поверхность, контракты, сдача, заправка, рынок, сохранение, цель/автопилот/быстрый полёт, стыковка/выход, посадка, вылазка/возврат/опасности, «если застряли». `ForStage`, `ForCategory`, `Find`, `KeysLine` (глифы под устройство). Ссылки только на существующие статьи путеводителя. |
| `ContextualPromptCatalog.cs` | 16 контекстных шаблонов «Нажмите …, чтобы …» (`PromptContext`), `Resolve(context, device, asciiOnly)` / `ResolveAll` с сортировкой по приоритету. Простой язык без жаргона; для клавиатуры/геймпада/PS ASCII-fallback. |

Детерминизм: нет `DateTime.Now`, `System.Random`, `Guid`, `GetHashCode`, `Console.WriteLine`, `GD.Print`, `using Godot`, `System.IO`.
Снимок мира, симуляция, физика, сеть и golden-дайджесты не изменялись.

### API для интеграции

```csharp
using DarkSpace.Core.Onboarding;

var situation = new OnboardingSituation
{
    Stage = OnboardingStage.Flight,
    Device = InputDeviceKind.KeyboardMouse,
    HasStation = true,
    HasTarget = true,
    TargetIsStation = true,
    StationDistanceAu = 0.2,
    StationDockAssistRadiusAu = 0.5,
    StationCaptureRadiusAu = 0.05,
};
OnboardingStep? step = NextStepAdvisor.Advise(situation);

OnboardingState state = OnboardingStore.Current; // user://onboarding.json
AssistProfile profile = AssistProfiles.Get(state.Profile);
var director = new GameplayHintDirector();
HintPresentation? shown = director.Evaluate(candidates, state, profile, nowSeconds);
```

---

## 3. UI и интеграция

### 3.1. `OnboardingOverlay` (`src/UI/Gameplay/OnboardingOverlay.cs`)

- PS1 640×480, процедурная отрисовка, логическая сетка масштабируется как в `GuidanceOverlay`.
- **Компактная карточка** (по умолчанию `(8, 150)` в полёте, `(8, 198)` на поверхности, ширина до 276 px):
  - строка-шапка «ЧТО ДАЛЬШЕ? / СОВЕТ / ВНИМАНИЕ · профиль · F2 — помощь»;
  - заголовок (1 строка, обрезка `RunUiFormat.FitSingleLine`), действие с глифами, пояснение (в «Новичке» и «Стандарте»; в «Ветеране» — без пояснения);
  - полоса оставшегося времени у короткого совета; крестик «×» — скрыть подсказку навсегда;
  - свёрнутый вид — вкладка `? F2`.
- **Развёрнутая панель** (F2): центр `(128, 78, 384×304)`, список 5 коротких статей для этапа, кнопки профиля `1 Новичок / 2 Стандарт / 3 Ветеран`, `0 — Подсказки: ВКЛ/ВЫКЛ`, `C — Свернуть карточку`, подсказка футера. Температурная затемняющая подложка 28 %, панель читаема поверх 3D.
- **Раскладка и безопасные зоны:** карточка не пересекает верхний статус/цель (y 8…72), трекер контракта и ленту (справа), компас (y 104…142 слева), нижнюю строку шага (y 310), `Hud/Help` (y 334…376) и приборную панель; на поверхности — левую колонку атмосферы и правый локатор. При открытии любой модалки/паузы/фото/сводки/док-хаба/интерьера/чата/колеса/диагностики/инвентаря, а также на снижении/взлёте/в кабине на поверхности оверлей скрывается.
- **Ввод:** `MouseFilter = Ignore`, клавиши обрабатывает вид/компаньон; клики/тапы по карточке, вкладке и кнопкам панели обрабатывает сам оверлей (`HandleClick`, `_Input`), когда указатель не захвачен; для экранных касаний — всегда. События: `ToggleExpandedRequested`, `ProfileSelected`, `HintsEnabledToggled`, `CardCollapsedToggled`, `DismissRequested`.

### 3.2. Полёт и поверхность (`SystemFlightView.Onboarding.cs` + минимальные хуки)

- Новый partial `src/Gameplay/Ship/SystemFlightView.Onboarding.cs`:
  - `SetupOnboardingUi` — создаёт оверлей первым ребёнком `_hudLayer` (под `GuidanceOverlay`, штампами и модалками);
  - `SyncOnboardingFrame` — часы подсказок, горячие клавиши, скрытие в занятых состояниях, сохранение `onboarding.json`;
  - `UpdateOnboarding` — собирает `OnboardingSituation` из снимка/модели/посадки/поверхности, вызывает `NextStepAdvisor` и `GameplayHintDirector`, передаёт в оверлей; вызывается после `UpdateGuidance` в полёте и после `UpdateSurfaceWalking` на поверхности;
  - одноразовые/повторяемые советы: «Как лететь» (`Shift`/`Ctrl`), «Автопилот» (`N`), «Станция в зоне доводки» (`G`), «Можно садиться» (`F`), «Мало топлива» (повтор с кулдауном 45 с × профиль), «Сохранение» в доке (`F5/F9`, слоты в паузе), «Бег на поверхности» (`Shift`/`LB`) — с учётом профиля и «не показывать снова».
- Минимальные правки `SystemFlightView.cs`: вызовы `SetupOnboardingUi`, `SyncOnboardingFrame`, обновление после guidance/поверхности, `HandleOnboardingRawEvent` в `_UnhandledInput`, защита `ApplyTickInput` от вращения/тяги, пока открыта панель помощи; в `SystemFlightView.Surface.cs` одна строка — прогулка не двигается, пока открыта панель помощи (`_onboardingExpanded` в `blocked`). `SystemFlightView.Tts.cs`, `StationHubView.cs`, `MainMenu*`, `SettingsPanel*`, `UniverseMap*`, `src/Core/Simulation/**` не изменялись.

### 3.3. Хаб станции: `HubOnboardingCompanion` подключён (`src/UI/Gameplay/Hub/StationHubController.cs`)

Компонент подключается в `StationHubController` (работает и в предрейсовом хабе из `MainMenu`, и в доковом хабе поверх полёта):

```csharp
_onboarding = new HubOnboardingCompanion { Name = "HubOnboarding" };
hub.AddChild(_onboarding);
_onboarding.Attach(hub, OnboardingCanvasLayer); // 19: выше HUD хаба (10), ниже модалок контроллера (20)
_onboarding.Configure(
    hasActiveMission: hasActiveMission,
    hasPendingOffer: _pendingOffer is not null,
    hasOffers: hasOffers,
    lowFuel: snapshot is not null && snapshot.Fuel < OnboardingLowFuelThreshold,
    hasCargoToSell: snapshot is not null && HasPositiveTradeCargo(snapshot.TradeCargo),
    shipyardAvailable: false);
```

Компонент читает `IsPlaying/IsInputBlocked/IsLaunching/EmoteWheelOpen/CurrentInteractable` и `Controls.Current == StationRoam`: карточка «Что дальше?» в левой области (x=8, y=148) скрывается в модалках, паузе, путеводителе, колесе эмоций и сцене старта; `NextStepAdvisor` при приближении к целевому терминалу/шлюзу/клерку меняет шаг на одно основное действие с клавишей взаимодействия («[E] — открыть доску контрактов»). Карточка обновляется с контрактом/топливом/грузом, сворачивается (`C` в панели), скрывается навсегда (`×`) и переключает профиль по `F3` (и `1/2/3` в развёрнутой панели); изменения пишутся в `user://onboarding.json`.
Профиль по умолчанию для нового состояния — `Новичок` (подробная карточка с дополнительной строкой-пояснением, переключаемый бег на поверхности, чаще советы). `F3` циклически меняет `Новичок → Стандарт → Ветеран` в хабе и полёте; легенда `F2 — помощь · F3 — профиль` видна в заголовке компактной карточки. `GameplayHintDirector` обновляет текст активной подсказки при смене контента с тем же id; `OnboardingOverlay` не рисует карточку, если режиссёр вернул `null` (скрытая/отключённая подсказка).

### 3.4. Хранилище и настройки помощи

- `src/UI/Onboarding/OnboardingStore.cs` — отдельный файл `user://onboarding.json` (не `settings.json`), атомарная запись через `.tmp`, чтение с безопасным откатом к дефолтам, `EnsureLoaded/Load/SaveNow/SaveNowIfDirty/MarkDirty/Replace/Changed`. Не конфликтует с настройками TTS/управления/вида (`SettingsPanel` не трогались).
- Настройки помощи меняются прямо в оверлее:
  - `F2` — открыть/закрыть панель помощи (и свернуть/развернуть карточку через `C` на клавиатуре/клик по карточке);
  - пока панель открыта: `1`/`2`/`3` — профиль `Новичок`/`Стандарт`/`Ветеран`; `0` — подсказки вкл/выкл; `C` — свернуть/показать карточку; `Esc`/`Enter`/`A` — закрыть панель;
  - на геймпаде (пока панель открыта): `D-pad ←/→` — профиль, `D-pad ↓` — подсказки вкл/выкл; в самой игре карточка рисуется автоматически, полный путеводитель — `Y/View`;
  - мышь/тап: клик по карточке/вкладке открывает помощь/разворачивает карточку, кнопки профиля/подсказок/сворачивания, «×» скрывает совет навсегда. В полёте и хабе мышь обычно захвачена (`Captured`), поэтому клики работают при свободном указателе (меню/пауза/тач); для тач-событий клики доступны всегда.
- Новое действие `InputAction.OnboardingHelp` (`onboarding_help`) добавлено в конец enum: клавиша `F2` (физическая), без геймпадной привязки (в полёте все кнопки геймпада заняты; `PromptFormatter` даёт `—` на паде, как у фоторежима/быстрого сохранения). `BindingTable.Validate()` чист, `FindConflict` для `F2` — `null`. Обновлены `KeyId.F2`, `BindingTable`, `PromptFormatter` (глиф/имя/токен `{onboarding}`), `ContextResolver` (разрешено в `Menu`, `StationRoam`, `Flight`, `ShipInterior`, `FlightLanding`), `Controls.ReleaseGateActions`, `InputBindings.ToKey`.

---

## 4. Тесты и проверки

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений / 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj` — **5276/5276** (включая 52 новых теста в `tests/UnitTests/OnboardingTests.cs`: профили, JSON schema 1/round-trip/битые данные/клампы/детерминизм/культура, шаги и приоритеты всех этапов, стыковка/посадка/наведение/автодоворот/бег/застревание, директор подсказок (приоритеты, одноразовость, кулдаун, длительность, профили, скрытие), каталоги помощи и промптов, биндинг F2 без конфликтов, запрещённые API/Godot/IO в ядре).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **44/44**.
- Headless smoke Godot 4.7.1 .NET: `SystemFlightView.tscn` (`--headless --quit-after 120`) — exit 0, `SCRIPT ERROR`/`ERROR` нет; в логе видно создание онбординг-оверлея без исключений.
- Визуальные кадры в окне не снимались (проверка в headless); координаты карточки/панели рассчитаны под 640×480 и безопасные зоны существующих HUD.

---

## 5. Риски и ограничения

- **Шум HUD:** карточка компактная и скрывается в модалках/паузе/чате; профиль «Ветеран» отключает короткие советы, `0` в панели помощи выключает подсказки полностью, «×» скрывает конкретный совет навсегда. Карточка может перекрывать часть 3D-обзора слева в середине экрана (x 8…284, y 150…212) — это осознанный компромисс для 640×480; позиция вынесена в свойства `PanelX/PanelY`.
- **Геймпад:** отдельной свободной кнопки для `F2` в полёте нет, поэтому на паде карточка показывается автоматически, а развёрнутая панель/профиль доступны после открытия с клавиатуры или клика/тапа; полный список клавиш всегда доступен по `Y/View` (путеводитель). Внутри открытой панели работают `D-pad ←/→/↓`.
- **Мышь в захваченном режиме:** клики по оверлею в полёте/хабе недоступны, пока указатель захвачен; тач-события и свободный указатель работают.
- **Хаб:** `HubOnboardingCompanion` подключён в `StationHubController`; «режим СДВГ» (`GuidanceOverlay` с маркером и нижней строкой) остаётся отдельным по настройке `AdhdMode`. Контекст верфи в `Configure` пока `false` (нет сигнала «на верфи есть предложение»), чтобы пустая доска вела к клерку; после появления такого сигнала его нужно передать в `shipyardAvailable`.
- **MainMenu:** шаг меню и помощь готовы в ядре/оверлее, но сам экран меню не менялся по условиям параллельной работы.
- **LowSpec:** оверлей рисует только несколько прямоугольников и строк шрифтом, без шейдеров/ассетов/аллокаций в горячем цикле; на LowSpec влияния нет.
- **Golden/симуляция:** не затронуты; `OnboardingState`/`AssistProfile` — клиентское представление. `AdhdMode`/`GuidanceModel` не менялись, оба оверлея могут работать одновременно (карточка выше по y, строка шага на y=310).
- **Сохранение прогресса онбординга:** `user://onboarding.json` пишется атомарно; при будущей схеме > 1 или битом файле используются дефолты без перезаписи повреждённого файла до следующего изменения.

---

## 6. Что осталось на Phase 2

1. ~~Подключить `HubOnboardingCompanion` в `MainMenu`/`StationHubController`~~ — сделано в ветке `zz/usability-visible`; осталось передавать реальный сигнал верфи в `shipyardAvailable` и при желании объединить с `GuidanceOverlay` (не дублировать нижнюю строку шага).
2. Добавить `NextStepCard`-подсказку в главное меню (после стабилизации `MainMenu`) и в `PauseMenuPanel` (короткая строка «Сохраниться: F5 / слоты»).
3. Настройки помощи в `SettingsPanel` (вкладка «УПРАВЛЕНИЕ» или «ВИД») — сейчас профиль/вкл-выкл живут в `user://onboarding.json` и переключаются в оверлее.
4. Применить `MovementAssistRules.AutoCenterCamera` в хабе/интерьере/поверхности по выделенной кнопке (чистая функция готова; нужна свободная кнопка/осевая привязка в каждом контексте).
5. Применить `ComputeSteeringAssist`/`DockAssistSignal`/`LandingAssistSignal` в маркерах `GuidanceOverlay`/`ShipHud` (масштаб/пульсация/подсветка) — сейчас сигналы используются для выбора шагов/советов.
6. Задействовать `StuckDetector` в `SystemFlightView.Surface`/хабе и показывать `StuckRecoverySuggestion` при длительном отсутствии смещения.
7. Полные визуальные прогоны в окне 640×480 (обычный/LowSpec/клавиатура/Xbox/PS) и проверка на реальном геймпаде.
8. Опционально: экранная кнопка «?» на тач-устройствах и расширение `QuickHelpCatalog` ссылками на добавленные позже статьи путеводителя (сейчас используются только существующие id).
