# Dark Space — профили полёта `ClassicElite` / `Frontier6DOF`, настройка осей и звуки кабины

**Дата:** 2026-12-16
**Статус:** реализовано; сборка 0/0, unit/integration тесты зелёные, golden v8 не тронут.
**Область:** `src/Core/Input/**`, `src/UI/Input/**`, `src/UI/Menus/SettingsPanel.cs/.tscn`, `src/Core/Audio/AudioTypes.cs`, `src/Core/Audio/UiSynth.cs`, `src/Audio/AudioDirector.cs`, `src/Core/Network/Net/NetMessages.cs`, `RoomHost.cs`, `RoomClient.cs`, `src/UI/Net/NetSession.cs`, `src/Gameplay/Ship/SystemFlightView.cs`, `src/Core/Guide/GuideContent.cs`.

---

## 1. Профиль полёта

В настройках управления появился явный переключатель «Профиль полёта» (`Settings → УПРАВЛЕНИЕ`):

| `FlightProfile` | `FlightMode` ядра | Поведение |
|---|---|---|
| `ClassicElite` (по умолчанию) | `EliteAligned` | скорость направлена вдоль носа, тангаж/крен, стрелки и правый стик — обычные оси вращения; `N` автонавигация и `J` «Каскадёр» доступны; суперкруиз `X` доступен. |
| `Frontier6DOF` | `Newtonian` | инерционный полёт; стрелки (`←→↑↓`) и правый стик (RS) задают **боковую и вертикальную тягу** (`FlightStrafeLeft/Right`, `FlightLiftUp/Down`), крен остаётся на `A/D` и `LB/RB`; `N`, `J` и `X` недоступны (палитра команд и суперкруиз объясняют причину: «только в ClassicElite»). |

- Выбор сохраняется в `user://settings.json` (`controls.flightProfile`); старые настройки и неизвестные значения трактуются как `ClassicElite` (`ControlsSettings.Normalize`, `ResetToDefaults`, `Clone`).
- Профиль применяется к **новой игре** из меню и к локальному/сетевому хосту. В сетевой игре профиль выбирает хост: он передаётся в `StartMessage` (`flightMode: "newtonian"` только для `Frontier6DOF`, для `ClassicElite` поле не пишется — старые хосты/клиенты совместимы) и в `RoomHost.FlightMode` блокируется после старта (`InvalidOperationException`).
- Клиент `RoomClient` хранит полученный `StartMessage` (идемпотентный `HandleStart`, ранний выход при повторе/дисконнекте) и отдаёт `FlightMode`/`InitialMissionOfferIndex`; `SystemFlightView.CurrentFlightMode` учитывает режим хоста/клиента, `Controls.SetFlightMode` перерегистрирует биндинги под сессию (не меняя настройки следующей игры).
- HUD/подсказки: `PromptFormatter.FlightHelp` для `Newtonian` показывает смещение/вертикальную тягу и не упоминает «Каскадёр»/авто; `ControlsTabView` рисует схему геймпада и легенду под выбранный профиль; `PaletteModel` блокирует `AutoNav`/`Cascade` с причиной «только в ClassicElite»; `ShipHud.ThrustLevel` в 6DOF считает длину вектора тяги.

## 2. Оси: кнопки и стик отдельно

- Для полётных осей (`BindingTable.IsFlightAxis`) InputMap получает два служебных действия: `<action>_buttons` (клавиатура/бамперы/кнопки) и `<action>_stick` (аналоговые оси с нулевой мёртвой зоной InputMap).
- `Controls.FlightButton` читает цифровую часть, `Controls.FlightStick` — сырое значение стика. `FlightInputMath.MixAxis(negative, positive, stick, settings, invert)` смешивает их так, что **настройки стика (чувствительность, мёртвая зона, экспонента, инверсия) не ослабляют клавиши и бамперы**, а мёртвая зона стика применяется в ядре один раз.
- В `Frontier6DOF` `BindingTable.Resolve(action, settings, mode)` убирает стрелки и `RightX/RightY` из вращения (тангаж/крен), а действия смещения/вертикальной тяги получают стрелки (клавиатура) и `RightX/RightY` (геймпад). В `ClassicElite` действия смещения пусты.
- Тесты: `FlightControlTests` (роль стрелок/RS по профилям, цифровой ввод игнорирует настройки стика, палитра/подсказки), `FlightProfileSettingsTests` (JSON round-trip, старые/неизвестные значения, сброс/копия).

## 3. Процедурные звуки кабины

В `UiCue` добавлены три коротких синтезированных сигнала (`UiSynth`, 22050 Гц mono, детерминированы, с нулём на краях):

| `UiCue` | Рецепт | Пик | Когда играет |
|---|---|---:|---|
| `FuelWarning` | две ноты малой терции вниз (523.25 → 440 Гц, triangle + биткраш), пауза между импульсами | −15 dBFS | уведомление ядра `fuel-low` (переход топлива через `LowFuelWarningFraction = 0.2`), в `PlayNoticeAudioCues` |
| `ScannerContact` | короткий FM-колокольчик 1568 Гц, 0.09 с | −21 dBFS | новый контакт (планета/станция) вошёл в радиус сканера `FlightScaleBands.ScannerRangeAu = 45 а.е.` (`UpdateCockpitCues`, маска контактов) |
| `DockingComplete` | глухой удар по корпусу 105 Гц + шумовой «замок», затем квинтовый треугольник/синус 392 Гц | −12 dBFS | переход `DockedStation` false → true |

- Сигналы входят в `StartupUiCues` (`AudioDirector`), поэтому бэкаются на старте без задержки в полёте; `PlayUi`/`PlayOneShot("ui_…")` работают через общий UI-пул.
- Первый снимок сессии задаёт базу (не пищим при входе в игру/возврате из хаба); при смене модели системы маска контактов сбрасывается без ложного сигнала.
- Тесты: `CockpitAudioTests` (детерминизм/края, два импульса тревоги и пауза, одиночный контакт, удар+квинта стыковки), `AudioRecipeTests` (пики новых рецептов).

## 4. Проверка

- `dotnet build DarkSpace.sln` — 0 предупреждений / 0 ошибок.
- `dotnet test tests/UnitTests` — 1145 пройдено; `tests/IntegrationTests` — 24 пройдено (включая `Direct`/`Relay` полный поток для `EliteAligned` и `Newtonian`).
- Golden-регрессия `darkspace-snapshot-v8` (`e22b044975092f42910b974caf54bef9d3a665074022e46d7114488a0fda2492`) не изменялась: профиль по умолчанию — `ClassicElite`, новые поля в снимок не добавлялись.
