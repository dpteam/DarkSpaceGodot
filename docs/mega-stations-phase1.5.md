# Dark Space — мега-станции Phase 1.5: стартовая/текущая станция — крупный процедурный план в хабе

**Дата:** 2026-12-18
**Ветка:** `zz/mega-start`
**Движок:** Godot **4.7.1** stable (.NET), C# 12, `net8.0`, PS1 640×480, детерминированное ядро `DarkSpace.Core`.
**Статус:** исправлен баг «стартовая станция всё ещё не большая/процедурная»: стартовый и доковый хаб
получают детерминированный мега-план тира `Grand`/`Megastructure`, показывают его в карточке хаба и
открывают процедурную карту (`StationMegaMapPanel`) по `M` / D-pad вправо.

---

## 1. Что исправлено

- **Стартовая станция всегда крупная.** Ранее `StationHubController` вызывал
  `MegaStationPlanCache.GetOrGenerate(worldSeed, 0, systemIndex, 0)`, и сид мог выбрать `Outpost`/`Standard`.
  Теперь `StationMegaIntegration` выбирает тир `Grand` (55 %) или `Megastructure` (45 %) из
  `(worldSeed, galaxyIndex, systemIndex, stationIndex)` отдельным потоком `StartingTierPurpose = 10` в
  изолированном пространстве сидов `MegaStationSeeds` (`"megastation-v1"`). Golden-снимки симуляции не
  затронуты: новые сиды не пересекаются с `stationgen`/`galaxy`/`system`/`planet`/`orbit`/`station-v2`.
- **Воспроизводимость.** Один и тот же `(worldSeed, systemIndex, stationIndex)` даёт одинаковый план между
  запусками и повторными открытиями карты; кэш — только оптимизация.
- **Кэш учитывает переопределения.** `MegaStationPlanCache` получил перегрузку `GetOrGenerate(MegaStationRequest)`;
  ключ включает `StationId`, `StationTypeId`, `Tier`, `Faction`, `Culture`, `TechLevel`, `Wealth` и настройки.
  Старый вызов `GetOrGenerate(worldSeed, galaxyIndex, systemIndex, stationIndex, config)` сохранён.
- **Хаб показывает реальные данные плана.** В карточке хаба (`StationHubInfoOverlay`) выводятся:
  - `СТАНЦИЯ «<процедурное имя>» · <ТИР> · нас. <население>`;
  - `палуб N · комнат M · служб K · тайн S · якорей A`;
  - `КАРТА СТАНЦИИ (M)`.
  Заголовок 3D-хаба (`HubHudOverlay`) использует процедурное имя станции; legacy-имя осталось для
  детерминированных ключей NPC/«живой станции», чтобы не ломать существующие данные.
- **Карта станции.** `StationMegaMapPanel` открывается из хаба по `M` (клавиатура), `D-pad вправо`
  (геймпад, действие `MapToggle`) или программно `StationHubController.OpenMegaMap()`. Повторное `M`
  закрывает карту (как обещает шапка «M / Esc — закрыть»); `Esc`/`B`/ПКМ/долгий тап закрывают панель.
  В карте видны палубы, комнаты, службы (фильтр), тайны/слухи, маршрут, якоря хаба (метка на карте,
  строка `УЗЕЛ ХАБА: <зона>`, подписи слотов), население и число служб в шапке.
- **LowSpec-бюджеты.** `StationMegaIntegration.ConfigFor(lowSpec)` на слабом профиле выбирает
  `StationQualityProfile.LowSpec` (≤8 активных комнат, 1 палуба, ≤2 чанка, чанк ≤4 комнат); хаб и
  контроллер используют одну и ту же конфигурацию, поэтому план и сводка совпадают.
- **Безопасность модального состояния.** Шорткат карты заблокирован при `IsLaunching`, `IsInputBlocked`,
  после `Dispose` или при невалидном узле; `Dispose` закрывает открытую карту и снимает `StationModal`;
  `OnMegaMapClosed` не разблокирует ввод, если хаб уже не играет или идёт старт корабля.

---

## 2. Файлы

| Файл | Изменение |
|---|---|
| `src/Core/Station/Mega/StationMegaIntegration.cs` | **Новый:** `StationMegaIntegration` (`SelectTier`, `CreateRequest`, `CreateStartingRequest`, `ResolveCurrentPlan`, `ResolveStartingPlan`, `ConfigFor`, `BuildSummary`, `TierTitle`) и `StationMegaSummary` |
| `src/Core/Station/Mega/MegaStationCache.cs` | Перегрузка `GetOrGenerate(MegaStationRequest)`, ключ кэша с переопределениями |
| `src/Gameplay/Station/StationHubView.cs` | `MegaStation`/`HasMegaStationProfile`/`DisplayStationName`/`MegaDeckCount`/`MegaRoomCount`/`MegaServiceCount`/`MegaSecretCount`/`MegaMapPromptText`; `SetMegaStationProfile`; заголовок HUD по процедурному имени; `Begin` строит сводку стартового плана |
| `src/UI/Gameplay/Hub/StationHubController.cs` | Резолв крупного плана через `StationMegaIntegration`, `MegaPlan`/`MegaState`/`MegaHubPlan`/`MegaSummary`/`MegaStationLine`/`MegaStationDetail`/`IsMegaMapOpen`, `OpenMegaMap`/`CloseMegaMap`/`ResolveMegaPlayerRoom`, защита шортката, карточка хаба, закрытие карты в `Dispose` |
| `src/UI/Gameplay/Hub/StationHubInfoOverlay.cs` | `SetStationProfile`, строки станции и подсказка `КАРТА СТАНЦИИ (M)` в карточке |
| `src/UI/Gameplay/Hub/StationMegaMapPanel.cs` | Закрытие по `M`, геймпадный шорткат `MapToggle`, службы/население в шапке, метка и строка узла-якоря хаба, легенда «узел хаба» |
| `src/Core/Input/ContextResolver.cs` | `MapToggle` разрешён в `StationRoam` |
| `src/Core/Input/PromptFormatter.cs` | Подсказка геймпада станции дополнена «карта станции» |
| `src/UI/Menus/MainMenu.cs` | Лог параметров стартовой мега-станции при запуске хаба |
| `tests/UnitTests/MegaStationTests.cs` | +8 тестов стартовой/текущей станции (см. §4) |
| `docs/mega-stations-phase1.5.md` | Этот документ |

---

## 3. Бесшовный мир (`AGENT.md` §3.2)

- **Новых сцен, загрузочных экранов, телепортов нет.** 3D-хаб (`StationHubView`) остаётся прежней
  сценой, карта — обычный `Control`-оверлей на `CanvasLayer` хаба. Стартовый план не меняет состояние
  мира и не выполняет переходов.
- **Якоря/стриминг/LowSpec.** План по-прежнему строится с `MegaStationSeamlessBinding` (станция —
  `AnchorKind.Station`, палубы/комнаты/чанки/док — `InteriorRoom` с метрами через `SeamlessUnits`,
  цели `SeamlessStreamTarget`, бюджеты `SeamlessStreamingBudget`). Для стартового плана тест проверяет
  покрытие комнат чанками, регистрацию якорей в `WorldAnchorGraph` и целей в `SeamlessStreamingPlanner`
  в профиле `LowSpec` (≤8 активных комнат, 1 палуба, ≤2 чанка, чанк ≤4 комнат).
- **Детерминизм и сеть.** План и сводка — чистые функции `(worldSeed, galaxyIndex, systemIndex,
  stationIndex)`; `MegaStationState` (JSON schema 1) сериализуется без изменений. Хосту/клиентам
  достаточно передавать индексы/сид и изменения состояния.
- **Техдолг.** Текущий 3D-хаб с фиксированными шестью зонами и подключение карты через
  `StationHubController` — по-прежнему временный legacy-оверлей (план вытеснения из
  `docs/mega-stations-phase1.md` §10.4/§11): в Phase 2 оболочки комнат строятся по мега-плану и
  стримятся чанками в постоянной сцене.

---

## 4. Тесты и проверка

Добавлено 8 тест-кейсов в `tests/UnitTests/MegaStationTests.cs`:

1. `StartingStation_IsAlwaysLargeGrandOrMegastructure_AndValid` — 48 сидов: тир ≥ `Grand`, границы палуб/комнат
   для `Grand` и `Megastructure`, валидатор, население, имя.
2. `StartingStation_TierSelectionIsDeterministic_AndCoversBothLargeTiers` — детерминизм выбора тира, оба тира
   встречаются, закреплённый вектор через `MegaStationSeeds`/`DeterministicRandom`.
3. `StartingStation_SameSeedAndLocation_AreIdentical_AndDifferAcrossSeeds` — одинаковый отпечаток, `Assert.Same`
   из кэша, совпадение с прямой генерацией, различия между сидами/системами.
4. `StartingStation_ContainsMandatoryServicesAnchorsAndSummary` — 7 вариантов типа станции: все 10 обязательных
   служб и маршруты от дока, `MegaStationHubAdapter` (`CanOpenCurrentHub`, `Mapped`/`Anchor`, известные якоря
   `mission_terminal`/`boarding_gate`/`npc:clerk`/`refuel_kiosk`), согласованность `StationMegaSummary`.
5. `StartingStation_StreamingAndSeamlessAnchorsSupportLowSpec` — LowSpec-бюджеты, покрытие комнат чанками,
   якоря/цели `SeamlessStreamingPlanner`, сводка стриминга.
6. `StartingStation_CacheSeparatesOverrideRequests_AndReturnsSameInstance` — ключ кэша разделяет стартовый план,
   дефолтный запрос, противоположный тир и `StationId`; повторный вызов возвращает тот же экземпляр.
7. `StartingStation_StateJsonRoundTrip_IsStable` — JSON schema 1 round-trip состояния исследования.
8. `StartingStation_InvalidInputsAreRejected` — `ArgumentOutOfRangeException`/`ArgumentNullException`.

**Итог локальной проверки (Windows, .NET 8):**

- `dotnet build DarkSpace.sln -v q --nologo` — **0 предупреждений, 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj` — **5947/5947** пройдено (включая 90 `MegaStationTests`).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **44/44** пройдено.
- Godot-прогон не выполнялся (в окружении не найден исполняемый файл Godot в `PATH`/`tools/godot-path.txt`);
  UI-код собран в составе `DarkSpace.csproj`.

---

## 5. Ограничения и оставшийся техдолг

- 3D-интерьер хаба остаётся фиксированной legacy-локацией из 6 зон; мега-план пока представлен данными,
  картой и карточкой, а не 3D-оболочками всех комнат (Phase 2).
- Дополнительные службы из мега-плана (рынок, медблок, храм, аркада, караоке, гидропоника и т. д.)
  доступны как данные/фильтр карты и якоря; отдельные интерактивные 3D-терминалы под них не добавлялись,
  платные/квестовые потоки не имитируются.
- Прогресс исследования (`MegaStationState`) живёт в памяти сессии хаба и пока не пишется в сейв v2.
- Legacy-имя станции из `StationGen` по-прежнему используется для ключей NPC/«живой станции» и совместимости;
  отображаемое имя и данные станции берутся из мега-плана.
