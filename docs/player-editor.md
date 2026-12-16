# Редактор игрока (пилота-колобка) — MVP, волна 3

**Дата:** 2026-12-16
**Ветка:** `zz/player-editor` (от `fa24ba6`)
**Статус:** ядро, PS1-панель редактора, сохранение профиля и кнопка в главном меню готовы.
**Область:** новое ядро `src/Core/PlayerEditor/**`, панель `src/UI/Menus/PlayerEditorPanel.cs/.tscn`,
обёртка `src/UI/Menus/PlayerProfileStore.cs`, кнопка «Редактор пилота» в `src/UI/Menus/MainMenu.cs/.tscn`,
тесты `tests/UnitTests/PlayerEditorTests.cs`, этот документ.

**Что не менялось:** `ROADMAP.md`, `README.md`, `MEMORY.md`, `src/Core/Guide/GuideContent.cs`,
`project.godot`, хаб станции (`src/Gameplay/Station/**`, `src/UI/Gameplay/Hub/**`), полёт
(`SystemFlightView*.cs`), `SettingsPanel.cs/.tscn`, `src/Core/Audio/**`, `src/Audio/**`,
`src/Core/Simulation/**`, сеть (`src/Core/Network/**`, `src/UI/Net/**`, `src/UI/Multiplayer/**`),
снимок полёта и golden. Внешних ассетов нет.

---

## 1. Модель внешности (`DarkSpace.Core.PlayerEditor`)

| Файл | Назначение |
|---|---|
| `PilotAppearance.cs` | Модель внешности пилота `PilotAppearance` без Godot-типов: форма, пропорции, пять цветов, семь слотов косметики, одежда и тир отделки. `Normalize()` чинит `null`/NaN/∞, неизвестные enum/цвета/id косметики и зажимает числа; `Clone()`, `CopyFrom()`, `ToJson()`, `TryFromJson()`. |
| `PilotPaletteCatalog.cs` | Общая бесплатная палитра из 19 свотчей (id, русское название, `#RRGGBB`), парсинг/нормализация HEX, поиск свотча и циклический перебор цвета. |
| `PilotCosmeticCatalog.cs` | 7 слотов косметики и 35 предметов с глобально уникальными id (префикс слота), название, поиск, нормализация мусора в «пустой» предмет, перебор по кругу. |
| `PilotPresetCatalog.cs` | 6 готовых пресетов, применение/определение пресета по внешности, детерминированный `CreateRandom(ulong seed)` на `DeterministicRandom` + `SeedHelper` (без стандартного ГПСЧ). |
| `PilotEditorCatalog.cs` | Чистый каталог строк редактора: 5 разделов, 20 параметров, подписи, значения, `Adjust(appearance, parameter, direction)`, `Activate(appearance, parameter, seed)`. Числа форматируются инвариантно. |
| `PilotProfileFileStore.cs` | Файловый стор без Godot: `Load`, `Replace`, `ResetToDefault`, `Tick` (дебаунс 0.35 с), `SaveNowIfDirty`, `SaveNow` (атомарно через `.tmp` + `File.Move(overwrite: true)`), ошибки логируются и не бросаются наружу. |

### 1.1. Поля `PilotAppearance`

| Поле JSON (camelCase) | Тип | Предел / поведение |
|---|---|---|
| `schemaVersion` | `int` | сейчас `1`; версии `<1` или `>1` отвергаются `TryFromJson` |
| `shape` | `PilotBodyShape` | `Round` (Круглый), `Tall` (Вытянутый), `Squat` (Приземистый), `Pear` (Грушевидный) |
| `bodyScale` | `float` | 0.80..1.25, шаг 0.05, округление до 0.01 |
| `bodyThickness` | `float` | 0.80..1.35, шаг 0.05 |
| `headScale` | `float` | 0.80..1.30, шаг 0.05; масштабирует глаза/лицо и шляпу |
| `primaryColor` | `#RRGGBB` | основной цвет колобка/комбинезона (лицо, руки, тело в комбинезоне), по умолчанию `#FFC773` |
| `accentColor` | `#RRGGBB` | акцент: кант, эмблема, антенна, отделка, по умолчанию `#26E3FF` |
| `eyeColor` | `#RRGGBB` | глаза/визор, по умолчанию `#E8EEF2` |
| `bootColor` | `#RRGGBB` | обувь, по умолчанию `#273142` |
| `suitColor` | `#RRGGBB` | скафандр/одежда/роба/плащ, по умолчанию `#FF9433` |
| `hatId` | `string` | id из слота `Hat` |
| `glassesId` | `string` | id из слота `Glasses` |
| `mustacheId` | `string` | id из слота `Mustache` |
| `antennaId` | `string` | id из слота `Antenna` (по умолчанию `antenna_short`) |
| `backpackId` | `string` | id из слота `Backpack` (по умолчанию `backpack_pack`) |
| `emblemId` | `string` | id из слота `Emblem` |
| `cloakId` | `string` | id из слота `Cloak` |
| `outfit` | `PilotOutfitKind` | `Suit` (Скафандр), `Jumpsuit` (Комбинезон), `Armor` (Броня), `Robe` (Роба-плащ) |
| `outfitTier` | `int` | 1..3: только отделка (базовый / с кантом / парадный), без влияния на силу и без покупок |

Все поля имеют безопасные значения по умолчанию; `new PilotAppearance()` после `Normalize()`
совпадает с пресетом «Пилот». Неизвестные поля JSON игнорируются (совместимость с будущими
версиями), сломанные значения нормализуются, а не ломают загрузку.

### 1.2. Ограничения и валидация

- Цвета: принимается `#RRGGBB` или `RRGGBB` (регистр не важен), результат — верхний регистр.
  Мусор/`null`/неполный HEX заменяется цветом по умолчанию.
- Косметика: id ищутся без учёта регистра; неизвестный id или id из чужого слота заменяется
  «пустым» предметом этого слота. Все id косметики уникальны в пределах всего каталога.
- Числа: `NaN`/`±∞` → значение по умолчанию (1.0), конечные значения зажимаются в пределы и
  округляются до 0.01; `outfitTier` зажимается в 1..3.
- JSON: `System.Text.Json`, `PropertyNamingPolicy = CamelCase`, `WriteIndented`, комментарии и
  висячие запятые допускаются, числа из строк читаются, культура не влияет на вывод.
- Все элементы косметики, цветов и тиров доступны бесплатно сразу: нет цены, редкости,
  владения, таймеров и сезонных ограничений.

### 1.3. Детерминированный случайный образ

`PilotPresetCatalog.CreateRandom(ulong seed)` создаёт `DeterministicRandom(SeedHelper.Combine(seed, "player-editor-random"))`
и последовательно выбирает форму, три размера (шаг 0.05), пять цветов из палитры, косметику
(с шансом «пусто» для каждого слота), одежду и тир. Один и тот же сид всегда даёт одинаковую
внешность; результат нормализуется. В UI строка «Случайный образ» использует
`SeedHelper.Combine(worldSeed, "player-editor-random", counter)`, где `worldSeed` — сид текущей
сессии, а `counter` растёт с каждым нажатием.

---

## 2. Каталог косметики

Все предметы бесплатны; первый предмет каждого слота — «пустой».

| Слот | id | Название |
|---|---|---|
| Шляпы (`Hat`) | `hat_none` | Без шляпы |
|  | `hat_cap` | Пилотская фуражка |
|  | `hat_hardhat` | Каска техника |
|  | `hat_wide` | Шляпа пилигрима |
|  | `hat_tophat` | Цилиндр торговца |
|  | `hat_miter` | Митра Архитектора |
|  | `hat_officer` | Фуражка Ордена |
| Очки (`Glasses`) | `glasses_none` | Без очков |
|  | `glasses_round` | Круглые очки |
|  | `glasses_monocle` | Монокль |
|  | `glasses_goggles` | Очки техника |
|  | `glasses_visor` | Визор |
| Усы (`Mustache`) | `mustache_none` | Без усов |
|  | `mustache_thin` | Тонкие усики |
|  | `mustache_handlebar` | Пышные усы |
|  | `mustache_beard` | Усы и борода |
| Антенна (`Antenna`) | `antenna_none` | Без антенны |
|  | `antenna_short` | Короткая антенна |
|  | `antenna_tall` | Длинная антенна |
|  | `antenna_twin` | Две антенны |
| Рюкзак (`Backpack`) | `backpack_none` | Без рюкзака |
|  | `backpack_pack` | Рюкзак пилота |
|  | `backpack_crate` | Грузовой короб |
|  | `backpack_tool` | Ремонтный ранец |
|  | `backpack_tank` | Кислородный бак |
| Эмблема (`Emblem`) | `emblem_none` | Без эмблемы |
|  | `emblem_arch` | Знак Архитектора |
|  | `emblem_cross` | Крест Ордена |
|  | `emblem_gear` | Шестерня техника |
|  | `emblem_coin` | Монета торговца |
|  | `emblem_star` | Звезда пилота |
| Плащ (`Cloak`) | `cloak_none` | Без плаща |
|  | `cloak_short` | Короткий плащ |
|  | `cloak_long` | Длинный плащ |
|  | `cloak_tattered` | Потрёпанный плащ |

### 2.1. Пресеты (6)

| id | Код | Название | Образ |
|---|---|---|---|
| `Pilot` | `pilot` | Пилот | Классический оранжевый колобок в скафандре, короткая антенна, рюкзак, тир 1 |
| `Pilgrim` | `pilgrim` | Пилигрим | Высокий, роба и длинный плащ, широкополая шляпа, борода, знак Архитектора, тир 2 |
| `Technician` | `technician` | Техник | Приземистый, комбинезон, каска, очки, две антенны, ремонтный ранец, шестерня, тир 2 |
| `Merchant` | `merchant` | Торговец | Круглый, цилиндр, монокль, пышные усы, грузовой короб, монета, тир 3 |
| `ArchitectFan` | `architect-fan` | Фанат Архитектора | Митра, визор, роба, короткий плащ, знак Архитектора, тир 2 |
| `OrderOfficer` | `order-officer` | Офицер Ордена | Вытянутый, броня, фуражка Ордена, крест, потрёпанный плащ, тир 3 |

`Detect(appearance)` сравнивает все поля с допуском 0.001 на размеры; при ручной правке
возвращает `null` («Вручную»). `Cycle(current, direction)` закольцовывает пресеты.

---

## 3. UI: `PlayerEditorPanel`

Модальная PS1-панель 640×480 в теме `PsxMenuTheme`, всё рисуется процедурно в `_Draw`
шрифтом `ThemeDB.FallbackFont`, без ассетов.

- **Шапка:** заголовок «РЕДАКТОР ПИЛОТА», подзаголовок, статус
  `СОХРАНЕНО` / `ЕСТЬ ИЗМЕНЕНИЯ` / временное событие (`ПРОФИЛЬ СОХРАНЁН`, `ОШИБКА ЗАПИСИ`,
  `СБРОШЕНО К ПИЛОТУ`, `СЛУЧАЙНЫЙ ОБРАЗ`) и кнопка «ЗАКРЫТЬ».
- **Слева:** прокручиваемый список из 5 разделов и 20 строк (`Форма и пропорции`, `Цвета`,
  `Косметика`, `Одежда и амуниция`, `Пресеты`) с полосой прокрутки. Выбранная строка
  подсвечивается, значение выводится между стрелками `<` и `>`.
- **Справа:** живое 2D-превью колобка (дыхание, редкое моргание): форма/масштаб/толщина/голова,
  цвета, скафандр/комбинезон/броня/роба, ботинки, перчатки-руки, визор/глаза, усы/борода,
  очки/монокль/визор, эмблема-глиф, тир-полоски, шляпы, антенны, рюкзаки, плащи. Ниже — название
  пресета, описание, выбранный параметр и его значение, кнопки «СОХРАНИТЬ» и «СБРОСИТЬ».
- **Внизу:** подсказки управления через `Controls.Format`/глифы (отдельно клавиатура и геймпад).
- **Портальные переходы:** `Open()`/`Close()` идут через `UiPortalTransition.Run`;
  `Close()` снимает фокус и сбрасывает отложенную запись (`SaveNowIfDirty`), `MainMenu` возвращает
  фокус на кнопку «Редактор пилота».

### 3.1. Управление

| Действие | Клавиатура | Геймпад |
|---|---|---|
| Выбор строки | `W`/`S`, `↑`/`↓` | D-pad вверх/вниз, левый стик |
| Изменить значение | `A`/`D`, `←`/`→` | D-pad влево/вправо, `LB`/`RB` |
| Применить / пресет / случайный образ | `Enter`, `Space` | `A`/`✕` |
| Прокрутка списка | `PgUp`/`PgDn`, колесо мыши | `LB`/`RB` (как значение), D-pad |
| Назад / закрыть | `Esc` | `B`/`○`, `Start`/`Options` |
| Мышь | клик по строке — выбор; клик по значению (или `<`/`>`) — изменить; колесо — прокрутка; кнопки «СОХРАНИТЬ»/«СБРОСИТЬ»/«ЗАКРЫТЬ»; правый клик — закрыть | — |

Строка «Пресет» при изменении значения сразу применяет следующий/предыдущий пресет (из ручного
режима — «Пилот» вперёд или «Офицер Ордена» назад). Строка «Случайный образ» при
`Enter`/`Space`/клике по значению генерирует детерминированный образ от сида мира и счётчика.
Кнопка «Сбросить» возвращает пресет «Пилот».

---

## 4. Хранение профиля (`user://player_profile.json`)

- **Ядро:** `PilotProfileFileStore` — не зависит от Godot, путь передаёт UI.
- **UI-обёртка:** `PlayerProfileStore` (`src/UI/Menus/PlayerProfileStore.cs`) — путь
  `user://player_profile.json`, ленивая загрузка, дебаунс 0.35 с (`Tick` в `_Process` панели),
  немедленная запись при закрытии/выходе (`SaveNowIfDirty` в `Close`, `MainMenu._ExitTree`,
  `PlayerEditorPanel._ExitTree`), кнопка «Сохранить» (`SaveNow`).
- **Атомарность:** запись во временный `player_profile.json.tmp` и `File.Move(..., overwrite: true)`;
  при ошибке `.tmp` удаляется, метод возвращает `false`, в лог пишется предупреждение, игра
  продолжает работать; при повреждённом/нечитаемом файле загружается пресет «Пилот».
- **Headless-safe:** `ResolvePath` использует `ProjectSettings.GlobalizePath`, файловые операции
  работают в headless; обращений к окну/рендереру нет.
- **Чтение другими сценами:**

```csharp
using DarkSpace.Core.PlayerEditor;
using DarkSpace.UI.Menus;

PlayerProfileStore.EnsureLoaded();
PilotAppearance profile = PlayerProfileStore.Current;
Color suit = PlayerProfileStore.ToGodotColor(profile.SuitColor, new Color(1f, 0.58f, 0.2f));
// или без Godot: PilotPaletteCatalog.TryParseHex(profile.PrimaryColor, out byte r, out byte g, out byte b);
```

Изменять профиль следует через `PlayerProfileStore.Replace(appearance)` (нормализует копию и
помечает изменённым) и `SaveNow()`/`SaveNowIfDirty()`; `PlayerProfileStore.Current` — живой
объект для чтения. `PilotAppearance.TryFromJson` валидирует данные профиля, пришедшие извне
(например, по сети или из будущего сейва), `ToJson` даёт camelCase JSON.

Пример файла:

```json
{
  "schemaVersion": 1,
  "shape": 0,
  "bodyScale": 1,
  "bodyThickness": 1,
  "headScale": 1,
  "primaryColor": "#FFC773",
  "accentColor": "#26E3FF",
  "eyeColor": "#E8EEF2",
  "bootColor": "#273142",
  "suitColor": "#FF9433",
  "hatId": "hat_none",
  "glassesId": "glasses_none",
  "mustacheId": "mustache_none",
  "antennaId": "antenna_short",
  "backpackId": "backpack_pack",
  "emblemId": "emblem_none",
  "cloakId": "cloak_none",
  "outfit": 0,
  "outfitTier": 1
}
```

---

## 5. Главное меню

- В `MainMenu.tscn` добавлена кнопка `PlayerEditorButton` «Редактор пилота» между «Сетевая игра» и
  «Сходка недели» (тот же `PsxMenuButton`, 9 кнопок по-прежнему помещаются в 640×480).
- `MainMenu.cs` грузит `PlayerEditorPanel.tscn`, подписывается на `CloseRequested`, открывает
  панель с портальным переходом `UiPortalTransition.Run` (как «Что нового»/«Сходка недели»),
  закрывает конкурирующие панели при открытии, блокирует остальные пункты меню, маршрутизирует
  `W`/`S`/`↑`/`↓`, `A`/`D`/`←`/`→`, `LB`/`RB`, `PgUp`/`PgDn`, `Enter`/`Space`, `Esc`/`B`/`Start`
  в `HandleMenuPlayerEditorActions`, гасит клавиатуру/геймпад в `_Input` (мышь доходит до
  `_GuiInput` панели), возвращает фокус на кнопку после закрытия и сбрасывает профиль на диск в
  `_ExitTree`.

---

## 6. Что осталось (интеграция в сцены)

Хаб станции, лобби, сеть и фоторежим в этой задаче **не изменялись** (по ограничениям задачи).
Точки подключения:

1. **3D-хаб станции (локальный игрок).** `StationHubView.Player.cs` создаёт риг игрока через
   `BuildCrewRig(0, "PlayerRig", _player)`; `BuildCrewRig` в `StationHubView.World.cs` берёт цвета
   из `CrewLooks[lookIndex]`. Достаточно передать в построение рига `PlayerProfileStore.Current`
   (или конвертировать `PrimaryColor`/`SuitColor`/`AccentColor`/`BootColor` через
   `PlayerProfileStore.ToGodotColor`) и дорисовывать/включать меши по `HatId`, `GlassesId`,
   `MustacheId`, `AntennaId`, `BackpackId`, `EmblemId`, `CloakId`, `Outfit`, `OutfitTier`;
   `BodyScale`/`BodyThickness`/`HeadScale` — в масштаб/пропорции рига. При правке профиля в меню
   риг пересобирается при следующем старте хаба (или по сигналу/событию смены профиля).
2. **Удалённые игроки и кооп.** Сейчас `StationHubView.Presence.UpsertRemotePlayer` принимает
   только `playerId`, `name`, позицию, `yaw`, `anim`, а окрас берётся из
   `HubPresenceRoster.ColorSlot(playerId)`. Для отображения чужого профиля нужно добавить
   `appearance` (camelCase JSON `PilotAppearance.ToJson()` или DTO) в `hello`/`lobby`/`hub_presence`
   или отдельным сообщением; на приёме валидировать `PilotAppearance.TryFromJson` и хранить в
   записи присутствия. Это изменение протокола/сети — отдельная задача; снимок полёта и golden
   оно не затрагивает, если не менять `SimulationSnapshot`.
3. **Лобби/сетевая панель.** `MultiplayerLobbyPanel` может показывать мини-превью или цвета из
   профиля в строках игроков (`PilotAppearance` + тот же процедурный рендер, вынесенный в
   переиспользуемый виджет/контрол, сейчас он внутри `PlayerEditorPanel`).
4. **Фоторежим/скриншоты.** Профиль доступен через `PlayerProfileStore.Current`; для скриншотов
   можно добавить рамку/подпись с именем пресета или использовать цвета/косметику для
   HUD/перчаток/виньетки. Требуется только чтение store, изменения в `SystemFlightView` не нужны.
5. **Сейв смены.** Профиль намеренно хранится отдельно (`user://player_profile.json`), а не в
   сейве мира, чтобы переживать «Новую игру», смену сцен и кооп; если потребуется переносить
   профиль в облачный сейв — достаточно сериализовать `PilotAppearance.ToJson()` отдельным полем
   и валидировать `TryFromJson` (версия схемы уже есть).
6. **Дополнительные пресеты/косметика.** Каталог расширяется добавлением записей в
   `PilotCosmeticCatalog`/`PilotPresetCatalog` и веток отрисовки в `PlayerEditorPanel`; тесты
   уникальности id, пресетов и round-trip автоматически подхватят новые элементы.

---

## 7. Тесты и проверки

- `tests/UnitTests/PlayerEditorTests.cs` (**15 тестов**): уникальность id косметики и «пустой»
  первый элемент каждого слота, циклический перебор, HEX-палитра, идемпотентность `Normalize`,
  клампы битых данных (`null`, NaN/∞, чужие id, неверные enum), JSON round-trip полной внешности
  в культуре `tr-TR` с camelCase, битый JSON/неподдерживаемая схема, неизвестные поля, 6 пресетов
  (уникальность, `Detect`/`Apply`/`Cycle`, ручной режим), детерминизм `CreateRandom` от сида,
  строки редактора и пределы `Adjust`, а также файловый стор: загрузка дефолта, дебаунс, атомарная
  запись без `.tmp`, повреждённый файл, ошибка записи без исключения.
- `dotnet build DarkSpace.sln -v q` — 0 предупреждений, 0 ошибок.
- `dotnet test tests/UnitTests/UnitTests.csproj` — зелёные.
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — зелёные.
- Headless smoke: Godot 4.7.1 console `--headless --path <worktree> --quit-after 120` → exit 0,
  `MainMenu` загружено, `PlayerEditorPanel` создаётся без ошибок.
- Оконный прогон (Compatibility/ANGLE → D3D11, `--fixed-fps 30`, 640×480 логических): временный
  `zz_editor_probe.gd` проверял кнопку «Редактор пилота», открытие/закрытие с порталом, возврат
  фокуса на `PlayerEditorButton`, выбор строк и изменение значений клавиатурой (`W`/`S`/`A`/`D`,
  `Enter`, `Esc`), применение пресетов («Пилигрим», «Техник»), строку «Случайный образ»,
  сохранение в `user://player_profile.json` (camelCase, `schemaVersion`), мышь (клик по строке,
  клик по значению, колесо, кнопки «Сохранить»/«Сбросить», правый клик). Кадры редактора сняты,
  временные `zz_*` и тестовый профиль удалены.
