# Курсор мыши: «рука» на кнопках

Документ фиксирует единое правило формы указателя в Dark Space. Он появился после жалобы:
на кнопках главного меню и панелей курсор оставался обычной стрелкой, приходилось угадывать,
кликабельна строка или это просто рамка.

## 1. Правило

| Что под курсором | Форма |
|---|---|
| Доступная кнопка, вкладка, строка списка, карточка, ползунок, «×»/крестик закрытия | «рука» (`PointingHand`) |
| Кликабельный по типу, но `Disabled` (нет сейва, «Продолжить» без игры, busy-слот, «с собой» для борща, действия в посадке) | стрелка |
| Не-кликабельная область: фон панели, заголовок, футер, подсказки, карта мироздания вне узла, шапка доски | стрелка |
| Текстовое поле `LineEdit`/`TextEdit` | родная I-beam, роутер её не трогает |
| Мышь захвачена (полёт, 3D-хаб, фоторежим), окно без фокуса, портал/загрузка сверху | стрелка |

Таблица решений живёт в чистом модуле `src/Core/UI/CursorPolicy.cs`
(`CursorContext` → `CursorIntent`), и на неё есть unit-тесты
`tests/UnitTests/CursorPolicyTests.cs`. Порядок проверок важен: «указатель занят» сильнее
кликабельности, поэтому закрытая панель не оставляет «руку», а текстовый ввод сильнее кнопки.

## 2. Как это устроено

| Файл | Роль |
|---|---|
| `src/Core/UI/CursorPolicy.cs` | Чистые правила: `Arrow` / `Hand` / `Native`. Без Godot, покрыто тестами. |
| `src/UI/Widgets/UiCursor.cs` | Публичный фасад: `Install`, `SetHoverOverride`, `Reset`. Ставится из autoload `Controls` (`src/UI/Input/Controls.cs`) один раз на процесс. |
| `src/UI/Widgets/UiCursorRouter.cs` | Узел-роутер: раз в кадр читает `Viewport.GuiGetHoveredControl()`, определяет тип цели и ставит `MouseDefaultCursorShape`. O(1) на кадр, дерево не сканируется. |
| `src/UI/Widgets/IUiHandTarget.cs` | Контракт для панелей, которые рисуют «кнопки» сами: панель отвечает, над кликабельным ли элементом указатель. |

Роутер сам распознаёт:

- `BaseButton` (`Button`, `PsxMenuButton`, `CheckButton`, `OptionButton`, `TextureButton`) —
  «рука», у `Disabled` — стрелка;
- `Slider`/`HSlider` — «рука» (ползунок тянется мышью), `Editable = false` — стрелка;
- `ItemList`, `Tree`, `TabBar` — «рука»;
- `LineEdit`, `TextEdit` — не трогаются (I-beam);
- `IUiHandTarget` — панель сама решает по своим `Rect2`.

Новые кнопки в `.tscn` и коде ничего настраивать не должны: `MouseDefaultCursorShape`
централизованно ставит роутер. Ручной `MouseDefaultCursorShape = PointingHand` в новом коде не
нужен; если он остался с прошлых правок (`MultiplayerLobbyPanel`), роутер всё равно перекрывает
его на hover и снимает при уходе указателя.

### Custom-панели

Панели, которые рисуют строки/карточки через `_Draw` и обрабатывают клики в `_GuiInput`,
реализуют `IUiHandTarget`:

```csharp
public partial class SomePanel : Control, IUiHandTarget
{
    /// <inheritdoc />
    public bool IsHandTarget(Vector2 localPosition)
    {
        if (!_open || !Visible)
        {
            return false;
        }

        // Тот же hit-test, что и в _GuiInput: над disabled/фоном возвращаем false.
        return HitTestRow(localPosition) >= 0;
    }
}
```

Уже подключены: `PauseMenuPanel`, `SaveSlotsPanel` (`PauseMenuSaveSlots.cs`), `GuidePanel`,
`AchievementPanel`, `WantedPanel`, `WhatsNewPanel`, `WeeklyGatheringPanel`, `ShipyardPanel`,
`PlayerEditorPanel`, `UniverseMapPanel`, `DiagnosticsOverlay`, `InventoryPanel`,
`MarketPanel`, `StationMissionBoardPanel`, `BuffetOrderPanel`, `KaraokePanel`,
`StationDialoguePanel`.

Готовые Godot-контролы (`SettingsPanel`, `MultiplayerMenuPanel`, `RoomBrowserPanel`,
`MultiplayerLobbyPanel`, `UniverseOverview`, `PsxMenuButton` в `MainMenu`) ничего не реализуют —
их кнопки и ползунки покрывает роутер.

## 3. Добавление новой кнопки

1. Обычная `Button`/`CheckButton`/`TextureButton`/`HSlider` — ничего не делать.
2. Новая custom-панель со своими прямоугольниками — реализовать `IUiHandTarget` и вернуть
   `false` для заголовков, футера, пустых слотов и disabled-строк.
3. 3D-объект или иной не-`Control` интерактив — `UiCursor.SetHoverOverride(this, hover)`
   при входе/выходе наведения и `UiCursor.SetHoverOverride(this, false)` при закрытии панели
   или переходе сцены.
4. Если элемент сам должен показывать I-beam или иную форму — не добавляйте его в
   `IUiHandTarget`; для текстовых полей роутер уже молчит.

## 4. Сброс и тач

- Панель закрылась, курсор ушёл с кнопки, сцена сменилась → `GuiGetHoveredControl()` больше не
  возвращает элемент, роутер возвращает стрелку. Удержанный элемент не «залипает».
- `NotificationWMWindowFocusOut` (alt-tab) сбрасывает форму сразу, следующий кадр пересчитывает.
- Портал/загрузка (`WarpOverlay`, слой 90) закрывает экран `ColorRect` с `MouseFilter = Stop`:
  под курсором оказывается он, а не кнопка под ним, поэтому «рука» гаснет и возвращается после
  перехода.
- Захват мыши (`InputContext.Flight`, `StationRoam`, `PhotoMode`, `ShipInterior`) даёт
  `PointerBlocked`, и «рука» снимается принудительно — после выхода из полёта в меню форма
  пересчитывается заново.
- Тач не затронут: роутер реагирует только на `GuiGetHoveredControl`, то есть на реальное
  наведение мыши; синтетические мышиные события из касаний его не включают, а сами тач-жесты
  панелей работают как раньше.
- Разрешение 640×480 и растяжение окна: роутер не хранит координат, а спрашивает Godot о
  наведённом контроле, поэтому масштабирование `canvas_items`/`keep` ничего не меняет;
  custom-панели получают позицию через `Control.GetLocalMousePosition()`.

## 5. Проверки

- `dotnet build DarkSpace.sln` — 0 ошибок / 0 предупреждений.
- `dotnet test tests/UnitTests/UnitTests.csproj` — правила `CursorPolicy` (12 тестов):
  пустое место, доступная кнопка, disabled, фон, I-beam, занятый указатель, приоритет
  блокировки над текстом и disabled.
- Headless smoke: `--headless --path <worktree> --quit-after 120` — меню и `StationHubView`
  стартуют без ошибок (роутер в headless не работает и ничего не пишет в лог).
- Окно 640×480: hover по кнопке меню, по disabled-кнопке («Продолжить» без сейва), по фону
  панели и по строке списка; проверяется `Input.GetCurrentCursorShape()` (в кадр скриншота
  системный курсор не попадает) плюс кадры с подсветкой строк.

## 6. Риски и ограничения

- **3D-хаб станции.** Прогулка по хабу работает с захваченной мышью, а взаимодействие —
  по близости (`CurrentInteractable`), а не по наведению. Курсора в этот момент не видно,
  поэтому «руку» там показывать нечему; API `UiCursor.SetHoverOverride` оставлен на случай
  будущего raycast-наведения. Панели хаба (диалог, доска, буфет, караоке, верфь, пауза,
  путеводитель) подключены и работают как обычные модалки.
- **HUD-оверлеи с `MouseFilter = Ignore`** (компактный чат `CrewOverlay`, колесо эмоций/пингов,
  тост достижений) не попадают в `GuiGetHoveredControl`, поэтому рука на них не появляется.
  Если понадобится — этим элементам нужен отдельный прозрачный слой с `Stop`-хит-зоной.
- **Аркада и «Полётный лист»** управляются клавишами/геймпадом и не имеют мышиных кнопок:
  мышь там обзор/огонь, «рука» была бы ложным сигналом.
- **Стоимость.** Роутер опрашивает только наведённый контрол, но `IUiHandTarget` custom-панели
  выполняет свой hit-test каждый кадр, пока указатель над панелью. Для текущих размеров списков
  (десятки строк) это доли микросекунды; при появлении огромных виртуальных списков hit-test
  стоит кэшировать.
- **Порядок слоёв.** Форму получает самый верхний `Control` под курсором. Если новая модалка
  кладёт сверху прозрачный `Control` с `Stop`, она перехватит наведение у кнопок под ней —
  это ожидаемо, но панель должна возвращать `false` из `IUiHandTarget` на пустых местах.
- **`PopupMenu`** в проекте не используется; если появится, его пункты живут в отдельном
  `Window` и потребуют такой же обработки по `PopupMenu`-наведению.