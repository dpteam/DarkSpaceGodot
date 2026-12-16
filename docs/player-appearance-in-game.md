# Внешность пилота в игре — применение профиля редактора

**Дата:** 2026-12-16
**Ветка:** `zz/player-appearance-in-game`
**Статус:** сохранённый `PilotAppearance` (`PlayerProfileStore.Current`) применяется к локальному
колобку-игроку в 3D-хабе станции, интерьере корабля (`K`) и на поверхности планеты; при изменении
профиля модель обновляется. Сеть (`hub_presence`) в этой задаче не менялась — см. §5.

---

## 1. Причина бага «отредактированная модель не показывается в игре»

1. **Игровые сцены не читали профиль.** `StationHubView.Player.cs` (`BuildCrewRig(0, "PlayerRig", _player)`),
   `ShipInteriorView.BuildCrewRig` и `SurfaceWorldView.BuildPlayerRig` строили собственного колобка
   из примитивов с жёстко заданными цветами (`ColSuit`, `suit = (1.0, 0.58, 0.20)`) и фиксированными
   визором/рюкзаком/антенной. `PilotAppearance` использовался только в 3D-превью редактора.
2. **Не было события изменения профиля.** `PlayerProfileStore` умел читать/писать
   `user://player_profile.json` (ленивая загрузка с диска в `Store` работала и вне редактора —
   подтверждено headless/windowed-пробой: файл, записанный до первого обращения, читается сразу),
   но не сообщал сценам о `Replace`/`ResetToDefault`/`Reload` и не имел номера версии, поэтому даже
   подключённый хаб не узнал бы о правке без пересоздания сцены.
3. **Не было общего аппликатора.** 3D-модель редактора (`PilotAvatar3D`) — монолитная статуя без
   шарниров, а в хабе/интерьере/поверхности риг шарнирный: `PoseRig` и эмоции вращают `ArmL/ArmR/
   LegL/LegR/Torso` и масштабируют `AntennaLight`. Просто подменить узел было нельзя, не сломав
   походку, прыжок, эмоции и мигание антенны.

---

## 2. Что сделано

### 2.1. Профиль: загрузка, версия, событие (`src/UI/Menus/PlayerProfileStore.cs`)

- Добавлено событие `PlayerProfileStore.Changed` (поднимается после `Replace`, `ResetToDefault`,
  `Reload`; вызывается в главном потоке) и счётчик `Revision` — сцены сравнивают его, чтобы не
  пересобирать модель без нужды.
- `EnsureLoaded()` читает `user://player_profile.json` при первом обращении; хаб/интерьер/поверхность
  вызывают его перед применением внешности, поэтому профиль подхватывается и после запуска игры
  сразу, без захода в редактор.
- Публичный API (`Current`, `Replace`, `SaveNow`, `Tick`, `ToGodotColor`, `ResolvePath`, …) не изменен;
  `MainMenu`/`PlayerEditorPanel` не правились.

### 2.2. Общий аппликатор `PilotRigAppearance` (`src/Gameplay/Visuals/PilotRigAppearance.cs`)

- `PilotRigParts` — ссылки на шарнирные части рига (`Torso`, `ArmL`, `ArmR`, `LegL`, `LegR`).
- `PilotRigAppearance.Apply(parts, appearance, lowSpec)`:
  - копирует и нормализует `PilotAppearance` (исходный профиль не мутирует);
  - снимает прежнюю геометрию под `Torso` (кроме самих шарниров) и под конечностями;
  - строит модель по тем же формулам и примитивам, что `PilotAvatar3D`: форма (`Round/Tall/Squat/Pear`),
    `BodyScale`/`BodyThickness`/`HeadScale`, 5 цветов, одежда (`Suit/Jumpsuit/Armor/Robe`), тир 1–3
    (полоски, манжеты, эполеты), все 7 слотов косметики (6 шляп, 4 очков/визора, усы/борода, 3 антенны,
    4 рюкзака, 5 эмблем, 3 плаща), ботинки и перчатки;
  - туловище и косметика живут в масштабируемом узле `PilotLook` (`RigScale = 0.78 · BodyScale`), а
    руки/ноги — под существующими шарнирами рига, поэтому `PoseRig`, эмоции и `AntennaLight` работают
    без изменений; ноги стоят на `y = 0`, лицо смотрит в `+Z` (как у прежнего колобка и модели редактора);
  - возвращает новый узел `AntennaLight` (малый радиус зашит в `SphereMesh`, а не в `Scale`, потому что
    `PoseRig`/эмоции перезаписывают `Scale` для мигания); при `antenna_none` возвращается скрытый узел —
    контракт `AntennaLight.Scale` не ломается;
  - `lowSpec = true`: меньше сегментов сфер/цилиндров/торов, тени модели выключены (как в
    `PilotAvatar3D` и `SurfaceWorldView`).
- `PilotAvatar3D.cs`, `src/Core/PlayerEditor/**`, `PlayerEditorPanel*` не изменялись.

### 2.3. Точки применения

| Сцена | Файл | Что сделано |
|---|---|---|
| 3D-хаб станции | `src/Gameplay/Station/StationHubView.Player.cs`, `StationHubView.cs` | После `BuildCrewRig(0, "PlayerRig", _player)` вызывается `ApplyPlayerAppearance(force: true)`; подписка на `PlayerProfileStore.Changed` (с отпиской в `_ExitTree`) пересобирает модель и повторяет `PoseRig`/эмоцию; `Begin()` обновляет модель, если версия профиля изменилась (повторный вход). NPC, спутники, фанат, аркада, караоке и удалённые игроки не затронуты. |
| Интерьер корабля (`K`) | `src/Gameplay/Ship/ShipInteriorView.cs` | То же после `BuildCrewRig(_player)`, плюс `ApplyPlayerAppearance()` в `Activate()` (повторный вход в прогулку) и обновление по `Changed`; отписка в `_ExitTree`. |
| Поверхность планеты | `src/Gameplay/Landing/SurfaceWorldView.cs` | После `BuildPlayerRig()` применяется профиль с `lowSpec` сцены; подписка на `Changed` (отписка в `_ExitTree`). Изменены только создание/обновление модели колобка; рельеф, небо, жидкость, корабль и точки не тронуты. |

Масштаб `RigScale = 0.78` подобран так, чтобы колобок редактора (радиус тела 0.44, центр 0.86) по
высоте совпадал с прежним колобком хаба (радиус ~0.34, центр ~0.67): камера от третьего лица,
высота капсулы 1.05 м и пивот камеры 1.30 м остались прежними; `BodyScale` из профиля (0.80–1.25)
дополнительно масштабирует модель вокруг ног.

---

## 3. Как проверить

1. Запустить игру, открыть «Редактор пилота», выбрать/изменить внешность (например, цвет скафандра
   `#0088FF`, шляпу и плащ), нажать «Сохранить»/закрыть редактор — профиль лежит в
   `user://player_profile.json` (`%APPDATA%\Godot\app_userdata\Dark Space\player_profile.json`).
2. «Новая игра» → хаб станции: локальный колобок должен совпадать с превью (цвета, форма, одежда,
   тир, косметика); вернуться в меню и снова войти — внешность сохраняется.
3. В полёте нажать `K` — колобок в интерьере корабля той же внешности (включая походку/прыжок).
4. Сели на планету, вышли из корабля (`E`) — колобок на поверхности той же внешности.
5. Правка профиля в рантайме (через `PlayerProfileStore.Replace`) обновляет модель в открытой сцене
   по событию `Changed` без перезапуска.

---

## 4. Проверки этой ветки

- `dotnet build DarkSpace.sln -v q` — 0 предупреждений, 0 ошибок.
- `dotnet test tests/UnitTests/UnitTests.csproj` — 2236/2236 зелёные.
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — 33/33 зелёные.
- Headless smoke Godot 4.7.1 console `--headless --path <worktree> --quit-after 120` → exit 0,
  `MainMenu` загружено, ошибок нет.
- Временная windowed-проба (Compatibility/ANGLE, 640×480, D3D11) с изолированным `APPDATA`:
  - записала `player_profile.json` с профилем A (`#0088FF` скафандр, `#FFD34D` основной,
    `#E04747` акцент, `hat_tophat`, `glasses_round`, `mustache_handlebar`, `antenna_tall`,
    `backpack_crate`, `emblem_star`, `cloak_long`, `shape=Tall`, `bodyScale/thickness/head=1.1`,
    `outfit=Suit`, `outfitTier=3`) **до** первого обращения к `PlayerProfileStore`;
  - хаб: `PlayerProfileStore.Loaded == true`, `Current.SuitColor == "#0088FF"`, `hat_tophat`;
    под `Player/PlayerRig/Torso/PilotLook` найдены материалы цветов #0088FF/#FFD34D/#E04747 и узлы
    `Hat` (TopCrown/TopBrim/TopRim), `Cloak`, `Crate`, `AntennaLight`, `StarHub`; снят кадр спереди;
  - live-обновление: `PlayerProfileStore.Replace(профиль B: #3FA65C, hat_cap, monocle, beard,
    jumpsuit, tier 2)` → `Changed` сработал один раз, в хабе появились зелёный скафандр, жёлтый
    акцент, `CapCrown`, `Beard`, `Monocle`; снят второй кадр; возврат профиля A снова даёт синий;
  - интерьер: `Actors/InteriorPlayer/PlayerRig/Torso/PilotLook` с тем же набором узлов/цветов, кадр;
  - поверхность: `SurfaceScenery/Kolobok/Torso/PilotLook` с теми же узлами/цветами, кадр на фоне
    пустыни; визуально проверено, что колобок узнаваем и совпадает с редактором;
  - повторный прогон с `DARKSPACE_LOW_SPEC=1` — те же проверки PASS, ошибок нет.
  - Временные `zz_*` (проба, `.tscn`, изолированный `%APPDATA%`) удалены; реальный
    `%APPDATA%\Godot\app_userdata\Dark Space` не изменялся.

---

## 5. Сеть (`hub_presence`) — что осталось и как подключить

В этой задаче протокол не менялся (приоритет — локальный игрок; сеть и `SystemFlightView*.cs` не
трогались). Точка расширения уже есть: `StationHubView.LocalPlayerAppearance` отдаёт текущий
`PilotAppearance`, а `PilotRigAppearance.Apply` умеет применять его к любому `CrewRig`.

Чтобы удалённые игроки видели внешность друг друга:

1. В `HubPresenceClientMessage`/`HubPresenceMessage` (`src/Core/Network/Net/NetMessages.cs`) добавить
   необязательное строковое поле `Appearance` (camelCase JSON `PilotAppearance.ToJson()`) с лимитом
   длины (например, 1024 символа); в `DecodeHubPresence` старые пиры без поля получают `null`.
2. В `HubPresenceRules`/`RoomHost`/`RoomClient` валидировать строку через
   `PilotAppearance.TryFromJson` (при ошибке/превышении — `null`/дефолт), пробрасывать в
   `HubPresenceEvent` и `NetSession.SendHubPresence(..., appearanceJson)` из
   `SystemFlightView.HubPresence.cs` (`hub.LocalPlayerAppearance.ToJson()`).
3. В `StationHubView.Presence.cs` добавить в `UpsertRemotePlayer` необязательный параметр
   `PilotAppearance? appearance`: при создании/смене внешности удалённого игрока вызывать
   `PilotRigAppearance.Apply` для его `CrewRig` (иначе — прежний `HubPresenceRoster.ColorSlot`);
   `SystemFlightView.HubPresence.cs` передаёт разобранную внешность.
4. Обновить `CoopNetFixesTests`/`NetMessageCodecTests` (обратная совместимость: сообщение без поля
   декодируется, неизвестный пир игнорирует лишнее поле, битый JSON не ломает приём) и
   `docs/coop-net-fixes.md`.

---

## 6. Риски и ограничения

- Модель редактора и риг используют одинаковые формулы, но `PilotAvatar3D` и `PilotRigAppearance`
  — два независимых файла: при добавлении новой косметики/одежды в редактор нужно продублировать
  ветку отрисовки в `PilotRigAppearance` (API `PilotAppearance` при этом менять не требуется).
- На LowSpec число материалов/мешей то же (~60–70 мешей на игрока); для одного локального игрока
  это дёшево, но при массовом применении к удалённым игрокам стоит кэшировать материалы/меши.
- `PilotRigAppearance.Apply` пересобирает геометрию целиком; вызывается только при смене профиля
  (`Revision`) или входе в сцену, не в кадре.
- Цвета и масштаб модели теперь зависят от профиля: при `BodyScale = 1.25` и высокой шляпе колобок
  выше прежнего (~1.5 м), капсула коллизии остаётся 1.05 м — визуальный верх может выступать над
  коллайдером, как и в редакторе; на геймплей не влияет.
