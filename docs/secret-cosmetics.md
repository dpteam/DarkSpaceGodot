# Секретные предметы внешности (находки)

**Дата:** 2026-12-16
**Ветка:** `zz/secret-cosmetics` (от `dc47b45`)
**Статус:** ядро каталога и раскладки, коллекция/осколки в локальном профиле, раздел «НАХОДКИ»
в редакторе пилота, процедурная геометрия секретных шлемов/визоров/патчей и наборов цветов в
3D-превью и в игре (`PilotAvatar3D`, `PilotRigAppearance`), выдача за дискавери/скан в полёте.
**Область:** новые файлы `src/Core/PlayerEditor/SecretCosmetics.cs`, `SecretCosmeticsState.cs`,
`SecretCosmeticsEditor.cs`, `PlayerProfileJson.cs`, `src/Gameplay/Ship/SecretCosmeticsRuntime.cs`,
`tests/UnitTests/SecretCosmeticsTests.cs`, этот документ; аддитивные правки
`src/Core/PlayerEditor/PilotEditorCatalog.cs`, `PilotProfileFileStore.cs`,
`src/UI/Menus/PlayerEditorPanel.cs`, `PlayerEditorPreview3D.cs`, `PlayerProfileStore.cs`,
`src/Gameplay/Visuals/PilotAvatar3D.cs`, `PilotRigAppearance.cs` и однострочные вызовы в
`src/Gameplay/Ship/SystemFlightView.Curiosities.cs`, `ShipInteriorView.cs`,
`src/Gameplay/Station/StationHubView.Player.cs`.

**Что не менялось:** `ROADMAP.md`, `README.md`, `MEMORY.md`, `src/Core/Guide/GuideContent.cs`,
`project.godot`, `src/Core/Simulation/**`, `src/Gameplay/Landing/**` (включая `SurfaceWorldView`),
`SettingsPanel`/`WorldQualitySettings`, сеть, хаб-меню и прочие меню, `SimulationSnapshot` и
golden v9, внешние ассеты и шейдеры. Формат `player_profile.json` расширен только аддитивным
полем `secretCosmetics`; `schemaVersion` внешности остался `1`.

---

## 1. Идея

Секретные предметы внешности — редкие находки, которые **не продаются и не выдаются за деньги**:
их находят в мире. У каждого предмета есть слот, редкость, источник, слух-подсказка без точных
координат и ценность в осколках за повторную находку. В конкретном мире каждый предмет лежит
ровно в одном детерминированном месте (система × тело), поэтому карта находок у всех игроков
с одним мировым сидом одинакова, а у разных миров — разная.

Косметика не влияет на характеристики, нет таймеров, сезонов и платных сундуков.

## 2. Каталог (`SecretCosmeticsCatalog`)

12 предметов в 4 слотах. Слоты `Helmet`/`Glasses`/`Patch` рисуются поверх обычной косметики
(шляпы/очков/эмблемы), `Palette` перекрашивает копию внешности для отрисовки (скафандр, акцент,
обувь), не меняя сохранённый профиль.

| Ключ | Название | Слот | Редкость | Источник | Осколки | Слух |
|---|---|---|---|---|---|---|
| `secret_helm_ash_crown` | Пепельная корона | шлем | редкий | руины | 3 | В руинах под пеплом всё ещё стоит трон. Корона ждёт того, кто не побоится пыли. |
| `secret_helm_diver` | Шлем водолаза-архивариуса | шлем | необычный | пиратские тайники | 2 | Пираты не продают то, что не понимают. Шлем с иллюминатором оседает в тайниках. |
| `secret_helm_void_horn` | Рогатый шлем Пустоты | шлем | легендарный | аномалии | 5 | Аномалия отдаёт то, что в неё упало. Рогатый шлем слышно на сканере раньше, чем видно. |
| `secret_visor_ghost` | Визор призрака | визор | необычный | планеты-сироты | 2 | На планетах-сиротах остаются вещи тех, кто ушёл и не вернулся. Визор всё ещё светится. |
| `secret_visor_moth` | Визор мотылька | визор | редкий | секрет события | 3 | Линзы, которые собирают свет там, где его нет. Такое не выдают — такое случается. |
| `secret_patch_cartographer` | Патч картографа | патч | обычный | награда | 1 | Награда за аккуратные карты: компас, который врёт ровно на один градус. |
| `secret_patch_rat` | Патч космической крысы | патч | необычный | пиратские тайники | 2 | В ином тайнике, кроме крыс, ничего и не было. Патч остался — значит, был главным. |
| `secret_patch_oracle` | Патч оракула | патч | редкий | руины | 3 | Руины хранят ответы на вопросы, которые никто не задавал. Этот патч — один из них. |
| `secret_patch_null` | Патч «Ноль» | патч | обычный | награда | 1 | Пустой патч за честную вылазку. Говорят, приносит удачу тем, кто ничего не ждёт. |
| `secret_palette_rust` | Набор цветов «Ржавый рассвет» | цвета | необычный | планеты-сироты | 2 | Планета-сирота помнит рассветы цвета ржавчины — и отдаёт их тому, кто дошёл. |
| `secret_palette_toxic` | Набор цветов «Токсичный лёд» | цвета | редкий | аномалии | 3 | Аномалия светится зелёным даже в кромешной тьме. Цвет прилипает к скафандру. |
| `secret_palette_void` | Набор цветов «Абсолютная тьма» | цвета | легендарный | секрет события | 5 | Цвет, который поглощает свет прожекторов. Его не ищут — на него натыкаются. |

Цвета наборов: «Ржавый рассвет» — скафандр `#B4552B`, акцент `#FFD08A`, обувь `#4A2B1E`;
«Токсичный лёд» — `#2EE6A8` / `#C8FF3D` / `#10202A`; «Абсолютная тьма» — `#1A1D2B` / `#7C5CFF` /
`#05060A`.

## 3. Где искать: детерминированная раскладка

- Пространство мест: `SystemSpan = 24` систем × `BodySpan = 6` тел = 144 места на мир.
- `Layout(worldSeed)` строит перестановку мест внутренним `DeterministicRandom`
  (`SeedHelper.Combine(worldSeed, "secret-cosmetics-sites-v1")`) и назначает каждому предмету
  (в порядке каталога) ровно одно уникальное место. `SiteSeed` предмета —
  `SeedHelper.Combine(worldSeed, "secret-cosmetics-site-v1", FromString(key))`.
- `ItemAt(worldSeed, systemIndex, bodyIndex)` / `PlacementAt(...)` отвечают на вопрос «что можно
  найти здесь»; `PlacementOf(worldSeed, key)` / `SiteOf(...)` — «где лежит этот предмет»;
  для мусорных ключей и индексов вне диапазонов возвращается `null` (без исключений).
- `SectorHint(worldSeed, key)` даёт подсказку без прямых спойлеров: `СЕКТОР 07-Ж (средние
  орбиты) · руины` — без индекса тела, планеты и координат.

### 3.1. Точка получения в мире (минимальная)

`SecretCosmeticsRuntime` (`src/Gameplay/Ship/SecretCosmeticsRuntime.cs`) вызывается из
`SystemFlightView.Curiosities.cs` в ветке `CuriosityScanOutcomeKind.Discovered` после тоста
дискавери:

```csharp
SecretDiscoveryReward? secret = SecretCosmeticsRuntime.TryAwardFromDiscovery(_worldSeed, outcome.Instance);
```

- место берётся от `CuriosityInstance.SystemIndex` и `HostBodyIndex`; для космических диковинок
  без тела-хозяина (`HostBodyIndex < 0`) псевдо-тело считается как `Id % BodySpan` — раскладка
  остаётся стабильной для мира;
- `TryAwardFromDiscovery` вызывает `PlayerProfileStore.AcquireSecret(key)`: первый раз предмет
  попадает в коллекцию, повторно — начисляются осколки (`ShardValue`); возвращается награда или
  `null`, если в этом месте секрета нет;
- HUD получает тост «НАХОДКА: … · надень в редакторе пилота» или «ПОВТОР НАХОДКИ: … · +N
  осколков», в лог пишется строка `[SecretCosmetics]`.

Снимок симуляции, команды и golden не затрагиваются: выдача идёт в локальный профиль, а не в мир.

## 4. Коллекция, дубликаты и профиль

`SecretCosmeticsState` (чистый C#, без движка):

| Член | Назначение |
|---|---|
| `TryAcquire(key)` | `Acquired` — первый раз; `Duplicate` — начислены осколки; `Unknown` — мусор |
| `IsOwned(key)`, `OwnedItemsFor(slot)`, `OwnedKeys` | коллекция (порядок каталога) |
| `SetWorn(slot, key)` / `Unwear(slot)` | надеть/снять **только найденный** предмет **своего** слота |
| `WornFor(slot)`, `WornCount`, `WornSignature` | надетый набор и его подпись для UI |
| `NextWornKey(slot, direction)` | перебор «снять ↔ найденные предметы слота» по кругу |
| `Shards`, `TrySpendShards(amount)` | осколки за дубликаты и задел под обмен |
| `Normalize()` | выкидывает неизвестные/дублирующиеся ключи, снимает ненайденное, зажимает осколки |
| `ToJson()` / `TryFromJson` / `FromProfileJson` | JSON блока находок; битые данные → пустая коллекция |

Хранение — в том же `user://player_profile.json`, аддитивным корневым полем `secretCosmetics`
(склейка/извлечение — `PlayerProfileJson.Compose` / `ExtractProperty`):

```json
{
  "schemaVersion": 1,
  "...": "поля PilotAppearance без изменений",
  "secretCosmetics": {
    "schemaVersion": 1,
    "owned": ["secret_helm_ash_crown", "secret_palette_toxic"],
    "helmet": "secret_helm_ash_crown",
    "glasses": "",
    "patch": "",
    "palette": "secret_palette_toxic",
    "shards": 4
  }
}
```

- Старый профиль без `secretCosmetics` читается как раньше: внешность загружается, коллекция
  пустая, `Dirty = false`.
- Повреждённый блок находок не ломает внешность: `PilotAppearance.TryFromJson` игнорирует
  незнакомое поле, блок заменяется пустым состоянием.
- `PilotProfileFileStore` получил `Secrets`, `ReplaceSecrets`, `AcquireSecret`, `SetSecretWorn`,
  `UnwearSecret`; сохранение по-прежнему атомарное (`.tmp` + `File.Move`). `ResetToDefault`
  сбрасывает только внешность — найденная коллекция сохраняется.
- `PlayerProfileStore` (UI-обёртка) пробрасывает `Secrets`, `ReplaceSecrets`, `AcquireSecret`,
  `SetSecretWorn`, `UnwearSecret` и поднимает `Changed`/`Revision`, поэтому открытые сцены
  пересобирают модель игрока при надевании/снятии находки.

## 5. Редактор пилота: раздел «НАХОДКИ»

В `PilotEditorCatalog` добавлены раздел `НАХОДКИ` и 5 строк (`PilotEditorParameter`):
`SecretHelmet` («Секретный шлем»), `SecretGlasses` («Секретный визор»), `SecretPatch`
(«Секретный патч»), `SecretPalette` («Набор цветов»), `SecretCollection` («Коллекция находок»).
Строки идут после «ПРЕСЕТОВ», список по-прежнему прокручивается в 640×480.

- Значения строк — из `SecretCosmeticsEditor.ValueText(state, parameter)`: надетый предмет либо
  «—» / «— (N)» (сколько найдено в слоте), у «Коллекции» — `n / 12`.
- `←`/`→`, `LB`/`RB`, клик по `<`/`>` или `Enter`/`A` перебирают только **найденные** предметы
  слота и пункт «снять» (`AdjustValue` → `PlayerProfileStore.SetSecretWorn`). Ненайденные
  предметы в переборе не участвуют — их названия не показываются.
- Правая панель при выборе строки находки показывает: `НАХОДКИ n / 12 · ОСКОЛКИ k`,
  `ШЛЕМ 1 / 3` (для слота), надетое значение и строку-слух `СЛУХ: <слух> СЕКТОР … (…) · <источник>`
  для следующего ненайденного предмета слота (или «все предметы этого слота уже найдены»).
  Для строки «Коллекция находок» слух относится к первому ненайденному предмету каталога.
- `PilotEditorCatalog.ValueText(appearance, parameter)` для строк находок возвращает безопасную
  заглушку («—» / «Прогресс в профиле»), а `Adjust(appearance, …)` — `false`: внешность от строк
  находок не меняется.
- 3D-превью: `PlayerEditorPreview3D.SetAppearance(appearance, secrets)` → `PilotAvatar3D.Apply`
  с коллекцией; панель сравнивает `SecretCosmeticsState.WornSignature`, чтобы пересобирать
  модель только при реальном изменении надетого набора.

## 6. Процедурная косметика в 3D

Обе модели (`PilotAvatar3D` — превью/хаб, `PilotRigAppearance` — риг в игре) используют один и
тот же `SecretCosmeticsCatalog.Resolve(state)` + `ApplyPalette`:

| Слот | Что рисуется |
|---|---|
| `Helmet` | `secret_helm_ash_crown` — бронзовый обод с пятью золотыми зубцами и акцентным камнем; `secret_helm_diver` — стальной купол, кольцо, иллюминатор с золотой оправой и заклёпками; `secret_helm_void_horn` — тёмный купол, акцентный обод, два рога с акцентными кончиками |
| `Glasses` | `secret_visor_ghost` — широкий тёмный визор с акцентной полосой и боковыми вырезами; `secret_visor_moth` — две круглые линзы в золотых оправах с перемычкой |
| `Patch` | тёмная нашёвка на левом борту груди: компас (кольцо + стрелка), крыса (уши/морда/хвост), око оракула (кольцо + глаз), «Ноль» (рамка + точка) |
| `Palette` | перекрашивает **копию** внешности: `SuitColor`, `AccentColor`, `BootColor` (флаги «свой цвет»), профиль не меняется |

`PilotRigAppearance.Apply(parts, appearance, lowSpec, secrets)` — новый необязательный параметр
`secrets`; в `StationHubView.Player.cs` и `ShipInteriorView.cs` передаётся
`PlayerProfileStore.Secrets`. Геометрия — те же примитивы (`SphereMesh`/`CylinderMesh`/`BoxMesh`/
`TorusMesh`), без внешних ассетов; при `lowSpec` число сегментов уменьшается автоматически.
`SurfaceWorldView` (`src/Gameplay/Landing/**`) вне области задачи и вызывает прежнюю перегрузку
без секретов — на поверхности секретный слой пока не рисуется (см. §8).

## 7. API и расширение

```csharp
using DarkSpace.Core.PlayerEditor;
using DarkSpace.UI.Menus;

// Что можно найти в этом месте мира?
SecretCosmeticItem? item = SecretCosmeticsCatalog.ItemAt(worldSeed, systemIndex, bodyIndex);
// Где искать (для слухов/подсказок):
string hint = SecretCosmeticsCatalog.SectorHint(worldSeed, "secret_helm_diver");
// Выдача в мире (из игры/UI):
SecretAcquireResult result = PlayerProfileStore.AcquireSecret(item.Key);
// Надеть/снять найденное:
PlayerProfileStore.SetSecretWorn(SecretCosmeticSlot.Helmet, item.Key);
PlayerProfileStore.UnwearSecret(SecretCosmeticSlot.Helmet);
```

Чистое ядро (без движка, тестируется unit-тестами): `SecretCosmeticsCatalog`,
`SecretCosmeticsState`, `SecretCosmeticsEditor`, `PlayerProfileJson`, правки
`PilotEditorCatalog`/`PilotProfileFileStore`.

**Как добавить новый секретный предмет:**
1. Добавить запись `new(...)` в `SecretCosmeticsCatalog.ItemsInternal` с новым уникальным ключом
   `secret_*`, слотом, редкостью, источником, слухом и `ShardValue` (для набора цветов — три HEX).
   Раскладка, осколки, UI-строки и JSON подхватят запись автоматически; лимит мест 144 > числа
   предметов, поэтому уникальность мест сохранится.
2. Для нового слота: значение в `SecretCosmeticSlot`, поле в `SecretCosmeticsState` (JSON-ключ,
   `WornFor`, `SetWorn`, `Normalize`, `ToJson`/`TryFromJson`), строка в `PilotEditorCatalog`
   (`PilotEditorParameter`, раздел «НАХОДКИ», `Label`), ветка в `SecretCosmeticsEditor.TryGetSlot`.
3. Геометрия: ветка `case` в `BuildSecretHelmet`/`BuildSecretVisor`/`BuildSecretPatch` в
   `PilotAvatar3D` и `PilotRigAppearance` (по умолчанию патч рисует «Ноль»).
4. Тесты `SecretCosmeticsTests` проверяют уникальность ключей/мест, редкость, осколки и слоты
   автоматически; при необходимости добавить точечный тест на новый ключ.

## 8. Тесты и что осталось

- `tests/UnitTests/SecretCosmeticsTests.cs` (**21 тест**): каталог (≥12 уникальных ключей, 4 слота,
  4 редкости, ≥5 источников, валидные цвета наборов, монотонность осколков по редкости),
  детерминизм и уникальность раскладки, зависимость от мирового сида, `ItemAt`/`PlacementOf`/
  границы, подсказка сектора без координат, выдача/дубликаты/осколки, над/снятие и проверка
  владения/слота, циклический перебор, `Normalize` и идемпотентность, JSON round-trip в `tr-TR`,
  битый JSON/чужая версия/мусорные типы, склейка профиля без смены `schemaVersion`, старый профиль
  без блока находок, повреждённый блок не ломает внешность, `ResetToDefault` сохраняет коллекцию,
  строки редактора и подсказки, перекраска только копии внешности, запрещённые API в ядре.
- Проверки ветки: `dotnet build DarkSpace.sln -v q` — 0 предупреждений / 0 ошибок;
  `dotnet test tests/UnitTests/UnitTests.csproj` — 2852/2852; `dotnet test
  tests/IntegrationTests/IntegrationTests.csproj` — 40/40; headless smoke главного меню —
  exit 0; визуальный прогон редактора (Godot 4.7.1, Compatibility/ANGLE, 640×480) — раздел
  «НАХОДКИ», надеть/снять шлем/визор/патч, перекраска набором цветов, сохранение профиля.

**Что осталось (вне этой задачи):**
- **Сеть и кооп:** `SecretCosmeticsState` и выдача не синхронизируются между игроками; для коопа
  нужен необязательный блок в `hub_presence`/сейве лобби, валидация `TryFromJson` и применение
  `SecretCosmeticsCatalog.Resolve` к ригу удалённого игрока. Сейчас коллекция локальна.
- **Полный лут в мире:** сейчас единственная точка получения — дискавери/скан диковинки в
  полёте (`SecretCosmeticsRuntime`). Руины, аномалии на поверхности, пиратские тайники и
  планеты-сироты как физические контейнеры/точки взаимодействия и награды за контракты/вылазки
  (Inventory/Rewards) ещё не подключены — API `ItemAt`/`TryAcquire` для них готов.
- **Обмен осколков:** счётчик и `TrySpendShards` есть, витрины/рецептов обмена осколков пока нет
  (и не планируется платной косметики — только обмен на уже существующие находки/косметику).
- **Поверхность планеты:** `SurfaceWorldView` (запрещённая к правкам область `src/Gameplay/Landing/**`)
  вызывает `PilotRigAppearance.Apply` без коллекции — на поверхности секретные шлем/визор/патч
  и набор цветов не отображаются; нужно передать `PlayerProfileStore.Secrets` при следующей
  правке этого файла.
- **Локализация/озвучка слухов:** тексты слухов русские, как и весь интерфейс редактора.
