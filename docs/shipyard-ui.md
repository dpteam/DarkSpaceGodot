# Dark Space — верфь и гараж кораблей (Shipyard UI, Phase 1)

**Дата:** 2026-12-16
**Статус:** Phase 1 реализована: ядро витрины/покупки `src/Core/ShipMarket/**`, PS1-панель
«Верфь · Гараж» `src/UI/Menus/ShipyardPanel.cs/.tscn` (+ `ShipyardPanel.Preview.cs`), новый терминал
`shipyard_terminal` в кубрике станции и его открытие через `StationHubController`.
**Phase 2 (общий кошелёк и сохранение гаража):** см. `docs/shipyard-wallet.md` —
панель тратит кредиты игры, гараж сохраняется в `SaveGame.Shipyard`.
**Основание:** `ROADMAP.md` (волна 3, «Редактор кораблей», «Покупка процедурных кораблей»),
`docs/shipyard-phase0.md` (ядро редактора кораблей), `AGENT.md`.
**Область изменений:**

- новые: `src/Core/ShipMarket/*.cs` (14 файлов), `src/UI/Menus/ShipyardPanel.cs`,
  `src/UI/Menus/ShipyardPanel.Preview.cs`, `src/UI/Menus/ShipyardPanel.tscn`,
  `tests/UnitTests/ShipMarket*Tests.cs` (4 файла), `docs/shipyard-ui.md`;
- минимальные правки: `src/Gameplay/Station/HubInteractable.cs` (тип `ShipyardTerminal`),
  `src/Gameplay/Station/StationHubView.cs` (событие `ShipyardTerminalActivated`),
  `src/Gameplay/Station/StationHubView.World.cs` (точка взаимодействия и регистрация),
  `src/Gameplay/Station/StationHubView.Rooms.cs` (модель терминала в кубрике),
  `src/UI/Gameplay/Hub/StationHubController.cs` (открытие/закрытие панели, guard-ы модалок).

`ROADMAP.md`, `README.md`, `MEMORY.md`, `GuideContent.cs`, `project.godot`, сеть,
`SystemFlightView*.cs`, `src/Gameplay/Landing/**`, `src/Core/Simulation/**`, `PlayerEditor*`/`PilotAvatar3D`,
`WorldQualitySettings`/`SettingsPanel`, `src/Gameplay/World/**`, golden-сценарий, `SimulationSnapshot`,
`SnapshotDigest`, `CommandType`/`CommandCodec`, `SaveGame` **не менялись**.

---

## 1. Что реализовано

### 1.1. Ядро витрины и покупки (`DarkSpace.Core.ShipMarket`)

| Файл | Назначение |
|---|---|
| `ShipMarketEnums.cs` | `ShipOfferCondition`, `ShipOfferRarity`, `ShipMarketIssueCode` |
| `ShipMarketKey.cs` | ключ витрины `(worldSeed, systemIndex, stationSeed, refreshIndex)`; `ForStation` выводит сид станции из мира, названия и системы |
| `ShipMarketCatalog.cs` | `ShipOffer` (готовая сборка + состояние/редкость/цена/ТТХ/питч) и `ShipMarketCatalog` |
| `ShipMarketGenerator.cs` | детерминированная генерация 4–6 предложений из `ShipyardCatalog` |
| `ShipMarketPricing.cs` | чистые формулы: цена предложения, зачёт за продажу, сборка, ремонт, округление |
| `ShipMarketNames.cs` | процедурные названия/бортовые номера/питчи и русские подписи состояний, редкости, классов |
| `ShipMarketResults.cs` | `ShipMarketResult`, `PurchasedShip` |
| `ShipMarketGarage.cs` | гараж: места, уникальные id, активный корабль |
| `ShipMarketLedger.cs` | счёт верфи: покупка, сборка, продажа, выбор, ремонт, обновление витрины, правка сборки |
| `ShipMarketSaveState.cs` | JSON DTO счёта и гаража (`schemaVersion = 1`, camelCase, инвариантная культура) |
| `ShipMarketLedger.Persistence.cs` | `CaptureSave`/`ToJson`/`FromSave`/`ReadJson`/`TryReadJson`/`TryFromSave` с нормализацией |
| `ShipMarketLedgerFileStore.cs` | атомарный файловый стор (`.tmp` + `File.Move(overwrite)`) без исключений наружу |
| `ShipMarketBuildHelper.cs` | операции вкладки «Собрать»: перебор модулей по кругу, смена корпуса с авто-починкой связки, палитра/цвета/эмблема, слоты навески |
| `ShipyardPreviewCamera.cs` | чистое состояние орбитальной камеры 3D-превью (yaw/наклон/дистанция/авто-вращение) |

**Генератор предложения** (`GenerateOffer(key, offerIndex)`): собственный
`DeterministicRandom(OfferSeed)` на позицию, поэтому предложение не зависит от порядка генерации.
Выбор: корпус по весам (разведчик 34 %, торговец 30 %, фрегат 24 %, крейсер 12 %), совместимые кабина/
двигатель/крылья, палитра (3 индекса цветов) и эмблема, 0..слотов навески через
`ShipyardSystem.InstallUtility` (он сам отсекает модули, нарушающие слоты/маску/бюджеты массы и
стоимости), редкость (обычный 52 %, нечастый 28 %, редкий 15 %, экзотический 5 %), состояние по
диапазону редкости, название/бортовой номер/питч. Если случайная связка кабина/двигатель/крылья не
влезает в бюджет корпуса, берётся первая валидная комбинация совместимых модулей. Итог всегда проходит
`ShipyardSystem.Validate`, ТТХ считаются `ShipyardSystem.ComputeStats` (тот же расчёт, что в Phase 0).

**Цены** (`ShipMarketPricing`):

- `ConditionFactor = 0.55 + 0.45 · прочность/100` (0.55 для «хлама», 1.0 для «с иглы»);
- `RarityFactor`: обычный 1.0, нечастый 1.06, редкий 1.15, экзотический 1.30;
- `MarketFactor`: 0.94 … 1.10, детерминирован от сида предложения (хеш → 17 ступеней по 0.01);
- `Price = Round10(TotalCost · ConditionFactor · RarityFactor · MarketFactor)`;
- продажа: `Floor10(цена_покупки · 0.55)`, не больше цены покупки;
- сборка игрока: `Round10(TotalCost)` (стоимость модулей по каталогу);
- ремонт: `ShipDerivedStats.RepairCostForCondition(прочность)` (та же формула Phase 0, округление вверх до кредита);
- обновление витрины: `RefreshFeeCredits = 100` кр.;
- стартовый капитал автономного счёта верфи: `StartingCredits = 26 000` кр. (в игре используется
  общий кошелёк, см. `docs/shipyard-wallet.md`); гараж по умолчанию на 6 мест (максимум 24).

**Счёт и гараж** (`ShipMarketLedger`, `ShipMarketGarage`): все операции транзакционны — при отказе
кредиты, гараж и выбор не меняются. Коды отказов: `UnknownOffer`, `InsufficientCredits`, `GarageFull`,
`UnknownShip`, `AlreadyOwned`, `AlreadySelected`, `AlreadyPristine`, `InvalidArgument`, `InvalidBuild`,
`InvalidData`. Первый корабль в гараже автоматически становится активным; продажа активного передаёт
выбор первому оставшемуся; повторная покупка того же предложения запрещена, пока корабль в гараже (после
продажи предложение можно купить снова).

**Сохранение** (`ShipMarketSaveState`, `CaptureSave`/`FromSave`): сборка каждого корабля хранится
строкой JSON модуля `ShipyardSaveState`, поэтому нормализация битых сборок делегирована Phase 0
(`ShipyardSystem.TryReadJson`). `FromSave` клампит кредиты/вместимость, пропускает записи с
отсутствующей/нечитаемой сборкой, отбрасывает лишние корабли, переименовывает дубли id, неизвестную
редкость заменяет на `Common`, обрезает имена до 32 символов, сбрасывает несуществующий активный
корабль. `ShipMarketLedgerFileStore` пишет атомарно через `.tmp`; повреждённый файл заменяется чистым
счётом со стартовыми кредитами.

### 1.2. UI-панель «Верфь · Гараж» (`src/UI/Menus/ShipyardPanel.cs`, `.Preview.cs`, `.tscn`)

PS1-панель 640×480, рисуется процедурно в `_Draw` шрифтом `ThemeDB.FallbackFont` в палитре
`PsxMenuTheme` (как `PlayerEditorPanel`), без внешних ассетов; открытие/закрытие — через
`UiPortalTransition` (автолоад `WarpOverlay`), фокус освобождается `ReleaseFocusInside`.

Компоновка: шапка (заголовок, счёт, подзаголовок вкладки, статус/гараж, кнопка «Закрыть»), три вкладки
(«1 Купить», «2 Собрать», «3 Гараж»), слева — 3D-превью (266×160) и сводка (название, класс/редкость/
состояние, цена, питч, ТТХ: масса/Δv/тяга/трюм/манёвр/цена и ремонт, строка ошибки или предупреждения),
справа — прокручиваемый список строк активной вкладки, внизу — подсказки управления.

- **Купить:** 4–6 предложений (название, бортовой номер, класс, редкость, состояние и процент
  прочности, цена; «КУПЛЕН» для уже купленных, красная цена при нехватке кредитов) + строка
  «Обновить витрину · 100 кр.». Enter/клик — покупка; повторная покупка даёт русскую причину отказа.
- **Собрать:** строки «Корпус / Кабина / Двигатель / Крылья / Навеска 1..N / Палитра / Основной цвет /
  Вторичный цвет / Акцент / Эмблема» (значения перебираются по кругу совместимых модулей, цвета — по
  палитре со свотчем и HEX, эмблема — глиф + название; Del/Backspace/X снимает навеску) и строка
  «Принять сборку в гараж · цена». Смена корпуса автоматически подбирает совместимые и влезающие в
  бюджет узлы (см. `ShipMarketBuildHelper.TrySetHull`). Ошибки валидации красным, предупреждения
  жёлтым (перевес, дефицит тяги/манёвренности, дисбаланс компоновки) — из `ShipyardSystem.Evaluate`.
- **Гараж:** строки кораблей (название, «АКТИВЕН», состояние, класс/редкость, стоимость ремонта и
  продажи) + строки действий над выделенным кораблём: «В редактор» (копирует сборку во вкладку
  «Собрать»), «Отремонтировать · цена», «Продать · цена» (двухшаговое подтверждение: второе нажатие в
  течение 3 с). Пустой гараж показывает подсказку.

**3D-превью** (`ShipyardPreviewScene`): `SubViewportContainer` + `SubViewport` (`OwnWorld3D`, тёмный
космос, три источника света, подиум с неоновым ободом, детерминированные звёзды, камера FOV 34°) и
процедурная низкополигональная модель из примитивов по `ShipBuild`: масштаб корпуса и нос по классу,
кабина (будка/бронебудка/панорама), двигатель (сопла по типу), крылья (обрубки/стреловидные/усиленные/
векторные с законцовками и огнями), навеска (трюм, бак, сканер, щит-кольцо, орудия, буксир, буровая),
цвета из палитры (`PaintScheme`), эмблема-глиф `Label3D` на бортах. Модель пересобирается только при
изменении JSON сборки. На `PlatformProfile.LowSpec` — `StretchShrink = 2` и меньше сегментов.

**Управление:**

| Действие | Клавиатура/мышь | Геймпад |
|---|---|---|
| Выбор строки | ↑/↓, W/S, клик, колесо | D-pad ↑/↓ |
| Изменить значение (вкладка «Собрать») | ←/→, A/D, Enter/повторный клик | D-pad ←/→, A |
| Вкладка | Tab / Shift+Tab, PgDn/PgUp, 1/2/3, клик | LB/RB |
| Купить / обновить / принять / выбрать / ремонт / продать / в редактор | Enter, Space, клик | A |
| Снять навеску | Delete, Backspace | X |
| Камера превью | ЛКМ-перетаскивание, Q/E, колесо над превью | правый стик |
| Авто-вращение | R | Y |
| Закрыть | Esc, ПКМ, кнопка «Закрыть» | B |

### 1.3. Точка входа в 3D-хабе станции

- `HubInteractableKind.ShipyardTerminal`, id `shipyard_terminal`, подпись «Терминал верфи: купить или
  собрать корабль», точка `(12.86, 0, 10.35)`, радиус `DefaultInteractRange`.
- `StationHubView.ShipyardTerminalActivated` — новое событие; поднимается в `RaiseInteractable` (вместе с
  общим `InteractableActivated` / `Interacted`).
- Визуал терминала (`StationHubView.Rooms.BuildShipyardTerminal`): стойка с экраном (силуэт корабля),
  вывеска «ВЕРФЬ · ГАРАЖ» (amber `Label3D`), неоновая полоса, клавиатура, коллайдер, отдельный `OmniLight`
  — на южной стене кубрика между плакатом и койкой; существующие объекты и коллайдеры не двигались.
- `StationHubController`: создаёт `ShipyardPanel` на своём `CanvasLayer` (слой 20), подписан на
  `ShipyardTerminalActivated`; `OpenShipyard` проверяет, что не открыта другая модалка (диалог, доска,
  буфет, аркада, караоке, сама верфь), блокирует ввод хаба (`SetInputBlocked(true)`), прячет плашку и
  пушит `InputContext.StationModal`. `OnShipyardClosed` возвращает контекст/ввод/плашку и играет
  `PanelClose`. Все существующие guard-ы открытия модалок дополнены `_shipyard.IsOpen`.
- Работает одинаково в предрейсовом хабе (`MainMenu`) и доковом (`SystemFlightView`): контроллер один,
  панель получает `(worldSeed, systemIndex, stationName)`.

---

## 2. Публичный API (кратко)

```csharp
using DarkSpace.Core.ShipMarket;
using DarkSpace.Core.Shipyard;

// Витрина
ShipMarketKey key = ShipMarketKey.ForStation(worldSeed, systemIndex, stationName, refreshIndex: 0);
ShipMarketCatalog catalog = ShipMarketGenerator.Generate(key);   // 4–6 предложений, детерминировано
ShipOffer offer = catalog.Offers[0];
ShipBuild build = offer.ToBuild();                               // независимая копия для редактора

// Счёт и гараж
var ledger = new ShipMarketLedger();                  // автономно: 26 000 кр., гараж 6 мест
var shared = new ShipMarketLedger(wallet);            // общий кошелёк игры (IShipyardWallet)
ShipMarketResult buy = ledger.TryPurchase(catalog, offer.OfferIndex, stationName);
ShipMarketResult made = ledger.TryCommission(build, stationName);
ShipMarketResult active = ledger.TrySelect(shipId);
ShipMarketResult repaired = ledger.TryRepair(shipId);
ShipMarketResult sold = ledger.TrySell(shipId);
ShipMarketResult updated = ledger.TryUpdateBuild(shipId, modifiedBuild);
ShipMarketResult fee = ledger.TryPayRefreshFee();

// Сохранение
string json = ledger.ToJson();
ShipMarketLedger restored = ShipMarketLedger.ReadJson(json);
var store = new ShipMarketLedgerFileStore(path);      // путь задаёт UI-граница
store.Load(); store.Replace(ledger); store.SaveNow();

// Вкладка «Собрать»
ShipBuild scratch = ShipMarketBuildHelper.CreateScratchBuild();
ShipMarketBuildHelper.TryCycleHull(scratch, +1);      // с авто-заменой несовместимых узлов
ShipMarketBuildHelper.TryCycleCabin/Engine/Wings(scratch, ±1);
ShipMarketBuildHelper.TryCycleUtility(scratch, slot, ±1);
ShipMarketBuildHelper.TryCyclePalette/Color/Emblem(...);

// Камера превью (чистая)
var camera = ShipyardPreviewCamera.CreateDefault();
camera.OrbitBy(dYaw, dPitch); camera.ZoomBy(steps); camera.Advance(dt);
```

Панель (`ShipyardPanel`): `Open(worldSeed, systemIndex, stationName)`, `Close()`, `IsOpen`, `ActiveTab`,
`SetTab`, `MoveSelection`, `AdjustValue`, `ActivateSelected`, `RemoveUtilityFromSelectedSlot`,
`RefreshOffers`, `PreviewOrbitBy/ZoomBy/TogglePreviewAutoRotate/ResetCamera`, `SaveNow`, `Ledger`,
`Catalog`, `ScratchBuild`, `SelectedOffer`, `GarageTargetShip`, `StatusText`, событие `Closed`,
`LedgerProvider`/`LedgerChanged` (общий счёт игры; Phase 2), `FilePathProvider` (legacy-файл,
по умолчанию `user://saves/shipyard-garage.json`), `UiSoundsEnabled`.

---

## 3. Тесты и проверки

Новые unit-тесты (`tests/UnitTests/ShipMarket*Tests.cs`, 50 тестов, xUnit, без движка/сети/часов):

- `ShipMarketGeneratorTests` — детерминизм каталога при одинаковом ключе, различие ключей (refresh/
  system/worldSeed), 4–6 предложений, валидность и совместимость всех модулей/палитр/эмблем/навески,
  совпадение ТТХ с `ShipyardSystem`, независимость позиции от порядка, диапазон индексов, формула цены
  и ремонта, границы и монотонность множителей, продажа, русские подписи, инвариантность к культуре,
  скан исходников `src/Core/ShipMarket` на запрещённые API (как в `ShipyardDeterminismTests`).
- `ShipMarketLedgerTests` — покупка (списание, гараж, автовыбор, поля `PurchasedShip`), отказы
  (нехватка кредитов, неизвестное предложение, дубликат, полный гараж) без изменения состояния, выбор,
  продажа (возврат 55 %, перевод выбора, повторная покупка после продажи), ремонт (цена, 100 %,
  повторный отказ, нехватка кредитов), сборка (цена, уникальные `custom-N`, отказы), `TryUpdateBuild`,
  `TryPayRefreshFee`, инварианты `ShipMarketGarage`.
- `ShipMarketPersistenceTests` — JSON round-trip (кредиты, гараж, выбор, кастомная сборка, ТТХ),
  camelCase и метаданные схемы, отказ на пустых/битых/неподдерживаемых данных, нормализация битых
  записей, восстановление выбора и отбрасывание лишних кораблей, файловый стор (загрузка, запись,
  `.tmp` не остаётся, восстановление после повреждения), некорректные пути.
- `ShipMarketBuildHelperTests` — `CreateScratchBuild`, полнота совместимых списков, смена корпуса с
  починкой узлов/сбросом навески, отказ на неизвестном корпусе, перебор корпусов/кабин/двигателей/
  крыльев, палитра (сброс индексов), цвета по слотам, эмблема, навеска (установка/замена/лимит/снятие),
  камера превью (yaw/наклон/зум/авто-вращение/смещение).

**Результаты (2026-12-16, локально Windows, .NET SDK 10.0.114, цель net8.0):**

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений, 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj` — **2366/2366** (включая 50 новых `ShipMarket*`).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **33/33**.
- Godot 4.7.1 mono console, `--headless --path . --quit-after 150` (главное меню) — без ошибок;
  `--headless --path . res://src/Gameplay/Station/StationHubView.tscn --quit-after 200` — хаб стартует,
  ошибок нет.
- Визуальный прогон Godot 4.7.1 console (`--rendering-method gl_compatibility`, драйвер ANGLE,
  временные `zz_*`-сцены, удалены после проверки): вкладки «Купить»/«Собрать»/«Гараж», 3D-превью
  (корпус/кабина/двигатель/крылья/навеска/палитра/эмблема, поворот и зум), сборка навески и крыльев,
  принятие сборки (списание 10 100 кр.), покупка «Сонного Чижика» (4 580 кр.), повторная покупка —
  отказ, выбор активного, «В редактор» (загрузка сборки во вкладку «Собрать»), ремонт (816 кр., 39.7 % →
  100 %), продажа с подтверждением (2 510 кр.), обновление витрины (100 кр., refreshIndex 0 → 1),
  сохранение и повторное чтение JSON (кредиты/гараж/выбор совпали), портал открытия/закрытия.
  В хабе: подход к терминалу в кубрике, подсказка «Терминал верфи: купить или собрать корабль», `E`
  открывает панель поверх хаба, `Esc`/закрытие возвращают ввод и HUD хаба.

---

## 4. Ограничения и риски (Phase 1 → Phase 2)

1. **Кошелёк верфи общий с игрой (Phase 2).** Покупка/сборка/ремонт/продажа/обновление витрины
   тратят кредиты предрейсового хаба (`GameContext.HubCredits` → стартовый баланс полёта) или
   текущей смены в доке (`GameServer.Credits`); отдельный стартовый капитал 26 000 кр. остался
   только у автономного режима панели/legacy-файла. Подробности и транзакции — `docs/shipyard-wallet.md`.
2. **Активный корабль пока не влияет на полёт/бой.** `PurchasedShip.ToBuild()` и
   `ShipyardSystem.ToCombatProfile/ToPhysicsProfile` готовы для маппинга, но `WorldSimulation`,
   golden-сценарий и HUD полёта не менялись намеренно (фаза 3 в `docs/shipyard-wallet.md`).
3. **Нет сетевой синхронизации** витрины/гаража/выбора в коопе: витрина детерминирована по ключу станции
   (её можно восстановить у любого клиента), а гараж — локальный (`SaveGame.Shipyard`).
4. **Баланс** (стартовые 26 000 кр., зачёт 55 %, сбор 100 кр., множители редкости/состояния, 6 мест
   гаража) стартовый и вынесен в константы `ShipMarketLedger`/`ShipMarketPricing`/`ShipMarketGarage`.
5. **Витрина обновляется платно и неограниченно** — при желании можно перебирать refreshIndex за 100 кр.;
   при появлении серверной экономики стоит ограничить число обновлений за визит.
6. **3D-модель превью — стилизованная низкополигональная аппроксимация** модулей (примитивы), а не
   точная геометрия полётной модели; цвета палитры слегка подняты по яркости для читаемости на тёмном
   фоне превью.
7. **Терминал в кубрике** стоит на южной стене между плакатом и койкой; при взгляде вплотную из-за
   стойки койки часть экрана может перекрываться камерой (на подсказку и взаимодействие не влияет).
8. **Файл гаража остаётся legacy-путём** `user://saves/shipyard-garage.json`: в игре он больше не
   пишется (гараж живёт в `SaveGame.Shipyard`), но читается как фолбэк для сохранений старой версии.
   Автономный запуск панели без `LedgerProvider` использует его как раньше.
