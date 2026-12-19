# Статус идей GitHub issue #3 «Для идей»

Дата аудита: **2026-12-19** (обновлён по комментариям 20–24 от 2026-12-19). Область: все 24 пункта
владельца (посты и комментарии issue), сверка с кодом `git grep`/`git log`, без запуска игры и без
правки геймплея. База аудита — `33f39a9` (волна 10 с пунктами 16–19 влита в `main`).

## Как проверялось

- Пункты 1–15 взяты из перенесённого в `ROADMAP.md` списка «Идеи из GitHub issue #3 “Для идей”»
  (раздел от 2026-12-16) — это дословный перенос постов владельца, накопленный по мере работы.
- Пункты 16–19 — комментарии владельца от 2026-12-19: 3D-карта мироздания; разнообразие рас,
  меньше роботов и мягкие коллизии; позиция окна при выходе в меню; сломанный обзор мышью.
- Пункты 20–24 — комментарии владельца от 2026-12-19: много жителей и ходят только по хабу;
  мало ПК/терминалов; нельзя ходить в лифте; щели/разгерметизация лифта; boundary камеры.
- Сам issue из среды аудита **недоступен** (`gh` не установлен, GitHub API без токена отдаёт
  отказ), поэтому формулировки сверялись с `ROADMAP.md`/`MEMORY.md`, комментариями владельца и кодом.
- Для каждого пункта проверено: есть ли ядро (`src/Core`), представление (`src/UI`,
  `src/Gameplay`), тесты (`tests/UnitTests`), документ (`docs/`) и упоминание в
  `ROADMAP.md`/`MEMORY.md`. Коммиты указаны по `git log -- <путь>`.
- Для пунктов 16–24 дополнительно указаны задача/worktree, в которой ведётся работа, и связанные
  ветки-источники; пункты 20–24 проверены по коду волн 9–10, их коммиты уже в `main`.
- Геймплей и golden-снимок не менялись: аудит только читает. `darkspace-snapshot-v9` по-прежнему
  `7dcd9848…` (`7dcd98483024acca53c1909444a0bf5726ab80e889b3599d93ba8b4f6b66a8ee`,
  `src/Core/Simulation/SnapshotDigest.cs`, `tests/UnitTests/SimulationReplayTests.cs`).

## Сводка

| № | Пункт issue | Статус | Приоритет |
|---|---|---|---|
| 1 | Секретные косметические предметы | Сделано (Phase 1 + 1.5) | P2 |
| 2 | 1/3 лицо игрока | Сделано | P3 |
| 3 | Звуки/эффекты ходьбы и красться | Сделано (обнаружение — нет) | P2 |
| 4 | Активности на планете (звездопад/астероид/корабли) | Частично | P2 |
| 5 | Малые сроки контрактов | Сделано | P3 |
| 6 | Система ачивок | Сделано | P3 |
| 7 | Текстовый чат | Частично | P2 |
| 8 | Боевые питомцы | Частично | P2 |
| 9 | TTS не читает цифры | Сделано | P3 |
| 10 | Процедурный хаб и бесшовные проходы | Частично | **P1** |
| 11 | 1/3 лицо корабля | Частично | P2 |
| 12 | Сброс креатива при загрузке сейва | **Не сделано** (баг) | **P1** |
| 13 | Konami-код | Сделано | P3 |
| 14 | Больше процедурной музыки + проигрыватель в меню | Частично | P2 |
| 15 | Профили звуков + секретный TTS | Частично | P3 |
| 16 | 3D-карта мироздания | Частично | P2 |
| 17 | Разнообразие рас, меньше роботов и мягкие коллизии | Частично | P2 |
| 18 | Позиция окна при выходе в меню | Частично | P2 |
| 19 | Сломанный обзор мышью | Частично (баг) | **P1** |
| 20 | Много жителей, ходят только по хабу | Частично | P2 |
| 21 | Мало ПК и терминалов | Частично | P2 |
| 22 | Нельзя ходить в лифте | Частично (баг) | **P1** |
| 23 | Щели и разгерметизация лифта | Частично | P2 |
| 24 | Boundary камеры | Частично | P2 |

Итог: **7 сделано**, **16 частично**, **1 не сделано**. Блокеров golden нет ни в одном пункте.
Комментарии 16–19 — четыре конкретных направления/бага волны 10; комментарии 20–24 — пять
дефектов обжитости хаба: толпа живёт только в старом хабе, терминалы новых отсеков не открывают
панель, многопалубный лифт замораживает игрока и высаживает в закрытую площадку на 4·N м вместо
реальных ярусов 3.6/7.2 м, в шахте видны щели без модели давления, а камера не имеет границ зоны.

---

## 1. Секретные косметические предметы — Сделано (Phase 1 + 1.5)

- **Где:** `src/Core/Secrets/` (`SecretCosmeticsState`-часть в `src/Core/PlayerEditor/SecretCosmeticsState.cs`,
  редактор `src/Core/PlayerEditor/SecretCosmeticsEditor.cs`), лут-волна
  `src/Core/Secrets/CosmeticsLoot/` (`SecretCosmeticsLootCatalog.cs`,
  `SecretCosmeticsLootLedger.cs`, `SecretCosmeticsLootSite.cs`), рантайм
  `src/Gameplay/Ship/SecretCosmeticsRuntime.cs`, панель
  `src/UI/Gameplay/SecretCosmeticsLootPanel.cs` («ТАЙНИКИ И НАХОДКИ»).
- **Доки:** `docs/secret-cosmetics.md` (раскладка, раздел «НАХОДКИ», осколки, слухи).
- **Коммиты:** `081981b` (Phase 1), `4659b02` (лут по миру).
- **Тесты:** `tests/UnitTests/SecretCosmeticsTests.cs`, `tests/UnitTests/SecretCosmeticsLootTests.cs`.
- **Что осталось:** кооп-синхрон находок, физическое открытие контейнеров (сейчас интент/скан),
  лут в редких особых местах (сироты-планемо уже покрыты каталогом, но не все архетипы).
- **Бесшовный мир:** коллекция живёт аддитивным блоком `secretCosmetics` в профиле пилота,
  не в снимке симуляции; находки привязаны к сайтам/якорям мира, поэтому переезд в общую сцену
  не потребует переделки данных.

## 2. 1/3 лицо игрока — Сделано

- **Где:** `src/Core/Cameras/WalkCameraModel.cs` (чистая модель перехода),
  `src/Core/Cameras/WalkViewSession.cs` (память выбора на сессию),
  `src/Gameplay/Cameras/WalkCameraRig.cs`, `src/Gameplay/Station/StationHubView.View.cs`
  (хаб), `src/Gameplay/Ship/ShipInteriorView.View.cs` + `src/Gameplay/Ship/ShipInteriorCameraRig.cs`
  (интерьер корабля), поверхность — в `src/Gameplay/Ship/SystemFlightView.Surface.cs`.
- **Доки:** `docs/surface-camera-and-sneak.md`, `docs/landing-surface-phase1.md` §12.
- **Коммиты:** `2cd1341` (поверхность), `cfbdb7c` (хаб и интерьер корабля).
- **Тесты:** `tests/UnitTests/WalkCameraTests.cs`, `tests/UnitTests/SurfaceCameraAndSneakTests.cs`.
- **Что осталось:** вид от первого лица в **полёте** (см. п. 11), отдельные ракурсы для
  кооп-экипажа.
- **Бесшовный мир:** один и тот же `WalkCameraModel` для хаба/интерьера/поверхности,
  переключение `Z`/`R3`/тач без смены сцен и загрузок.

## 3. Звуки и эффекты ходьбы + красться — Сделано (обнаружение — нет)

- **Где:** `src/Core/Surface/SurfaceGroundModel.cs` (8 грунтов), `src/Core/Surface/SurfaceFootstepModel.cs`,
  `src/Core/Audio/SurfaceFootsteps.cs` (процедурный синтез, пул голосов, LowSpec),
  `src/Core/Surface/SurfaceStealthModel.cs` (шум/радиус слышимости), HUD —
  `src/Gameplay/Ship/SystemFlightView.Surface.cs`.
- **Доки:** `docs/surface-camera-and-sneak.md`.
- **Коммит:** `b8501b1` (шаги, head bob `B`, красться `Ctrl`/D-pad ↓, 1.55 м/с, HUD `КРАДЁШЬСЯ`).
- **Тесты:** `tests/UnitTests/SurfaceCameraAndSneakTests.cs` (грунты, шум, красться),
  `tests/UnitTests/HubAudioTests.cs` (шаги в хабе).
- **Что осталось:** `SurfaceStealthModel.AudibleRadiusMeters` сейчас доходит только до HUD —
  фауна/NPC/розыск это значение пока не читают (данные готовы, потребителей нет).
- **Бесшовный мир:** шаги/шум считаются от грунта и скорости в текущей общей сцене,
  без отдельных «уровней поверхности».

## 4. Активности на планете (звездопад/астероид/корабли) — Частично

- **Где:** `src/Core/SkyEvents/` — 17 типов (`meteor-shower`, `bolide`, `asteroid-pass`,
  `ship-trade`/`patrol`/`pirate`/`cult`, `satellite-pass`, `station-pass`, `aurora`, `dust-storm`,
  `acid-storm`, `tide-surge`, `eclipse`, `solar-flare`, `debris-fall`, `descent-capsule`),
  `SkyEventDirector`, `SkyEventPlanner` (сид `(worldSeed, system, planet, слот 120 с)`, шанс 30 %/слот);
  последствия — `src/Core/SkyEvents/SkyEventConsequences.cs` (17 профилей: урон, радиация,
  видимость, свет, температура, электроника, щиты, укрытие/скафандр);
  представление — `src/Gameplay/Ship/SystemFlightView.SkyEvents.cs` (низкополигональные
  метеоры, сияние, корабли) и `src/UI/Gameplay/SkyConsequenceOverlay.cs`.
- **Доки:** `docs/sky-events-phase0.md`.
- **Коммиты:** `81bddaf` (события), `21f78c7` (последствия).
- **Тесты:** `tests/UnitTests/SkyEventsPlannerTests.cs`, `SkyEventsCatalogTests.cs`,
  `SkyEventsDirectorTests.cs`, `SkyEventsConsequenceTests.cs`, `SkyEventsStateTests.cs`.
- **Что осталось (почему «частично»):** последствия остаются **данными/предупреждениями**:
  реальное применение урона, дозы радиации, износа щитов/электроники, выдачи лута и записи
  журнала в сейв — следующая фаза. Суточное вращение для сияний не сделано.
- **Бесшовный мир:** события планируются в общем мире по якорю планеты и слотам времени,
  без отдельной «сцены неба»; golden не тронут (presentation-only).

## 5. Малые сроки контрактов — Сделано

- **Где:** `src/Core/Simulation/Missions/MissionDeadline.cs` (мм:сс, «осталось N мин», СРОЧНО),
  формула в `src/Core/Simulation/WorldSimulation.cs`; UI — `src/UI/Gameplay/MissionPanel.cs`,
  `src/UI/Gameplay/RunHudOverlay.cs`.
- **Доки:** `docs/contract-deadlines.md`.
- **Коммит:** `33c2168`.
- **Тесты:** `tests/UnitTests/MissionDeadlineTests.cs`, `tests/UnitTests/RareContractWrappersTests.cs`.
- **Golden:** сценарий не менялся, digest остаётся `7dcd9848…` (явно зафиксировано в
  `docs/contract-deadlines.md`).
- **Что осталось:** подстройка сроков по факту прохождения (баланс), пока не требуется.

## 6. Система ачивок — Сделано

- **Где:** `src/Core/Rewards/` (`AchievementCatalog*.cs`, `AchievementService.cs`,
  `AchievementFileStore.cs` → `user://achievements.json`, schema 1, атомарная запись,
  `PlayerStats.cs`, `PlatinumCompletion.cs`); UI — `src/UI/Gameplay/AchievementPanel.cs`
  (640×480, вкладки/прогресс/тиры/скрытые «???»/сброс), `src/UI/Gameplay/AchievementToastOverlay.cs`.
- **Доки:** `docs/achievements.md`, `docs/rewards-phase0.md`.
- **Коммиты:** `1ac0834` (Phase 1), `2fe1502` (категории/шутки/хардкор).
- **Тесты:** `tests/UnitTests/AchievementsTests.cs`, `tests/UnitTests/AchievementsCategoriesTests.cs`,
  `tests/UnitTests/BlackHoleRamAchievementTests.cs`.
- **Что осталось:** часть триггеров (бедствия, бой, караоке, путеводитель, сюжет) имеет API,
  но событий-источников пока нет; серверные/Steam-подобные ачивки — позже.
- **Бесшовный мир:** прогресс локальный (`user://`), профиль/снимок/digest не меняются.

## 7. Текстовый чат — Частично

- **Где:** `src/Core/Chat/` — каналы ОБЩИЙ/ЭКИПАЖ/РЯДОМ/ВЕСТНИК/ЛИЧКА/СИСТЕМА,
  история 120/канал + лог 500, непрочитанное, фильтр, лимиты 200 символов/0.4 с,
  антиспам 6 за 10 с, команды `/me /w /help /channel /news /ai /echo /clear /filter /who /ping`,
  «Вестник» в сингле; хаб/лобби — `src/Core/Chat/HubChatAdapter.cs`,
  `src/UI/Gameplay/Hub/HubChatOverlay.cs`, `src/UI/Gameplay/Hub/StationHubController.Chat.cs`,
  `src/UI/Multiplayer/MultiplayerLobbyPanel.Chat.cs`.
- **Доки:** `docs/text-chat.md`, `docs/chat-activities.md`.
- **Коммиты:** `c25b479` (Phase 1), `b37f2a1` (хаб и лобби).
- **Тесты:** `tests/UnitTests/TextChatTests.cs`, `tests/UnitTests/HubChatAdapterTests.cs`,
  `tests/UnitTests/ActivityChatTests.cs`.
- **Что осталось (почему «частично»):** нет мутов/банов/жалоб (в `src/Core/Chat` нет
  соответствующих правил), история чата не пишется в сейв, разговор с NPC и голосовой чат
  (пункты issue «чат для команд/читов», «NPC реагируют на чат») не сделаны.
- **Бесшовный мир:** чат — оверлей поверх общей сцены, каналы/зоны (`StationChat`) не требуют
  отдельных сцен; сеть аддитивна к протоколу.

## 8. Боевые питомцы — Частично

- **Где:** `src/Core/Pets/` — 13 видов + 3 эволюции, `PetAiModel.cs` (следование/телепорт >18 м,
  команды Follow/Stay/Attack/Defend/Return/Play/Feed/Special, кулдауны, характер/голод/настроение),
  `PetRuntime.cs`, `PetNurseryModel.cs`, `PetShop.cs` (магазин в станционном питомнике);
  представление — `src/Gameplay/Pets/PetCompanionHost.cs`, `PetVisualFactory.cs`,
  `src/UI/Gameplay/Pets/PetNurseryPanel.cs`, `PetCompanionCard.cs`.
- **Доки:** `docs/combat-pets-phase0.md`.
- **Коммиты:** `a580ba5` (Phase 0 ядра), `500d5bf` (Phase 1), `0ac546c` (Phase 1.5 магазин/вызов).
- **Тесты:** `tests/UnitTests/CombatPetAiTests.cs`, `CombatPetCatalogTests.cs`,
  `CombatPetRuntimeTests.cs`, `CombatPetShopTests.cs`, `CombatPetPersistenceTests.cs`.
- **Что осталось (почему «частично»):** Taunt/ложная цель пока не переключает реальных врагов;
  нет обхода препятствий/террейна, инвентаря корма, кооп-синхрона; вкладка питомника и
  снимок/сеть не связаны.
- **Бесшовный мир:** компаньон — сущность общей сцены с якорем у игрока, спавнится в хабе/
  доке/поверхности без переходов; сохранение — отдельный JSON.

## 9. TTS не читает цифры — Сделано

- **Где:** `src/Core/Audio/Tts/TtsNumberText.cs` (целые 0…триллионы, ведущие нули по цифрам,
  простые дроби, RU/EN), подключено в `src/Core/Audio/Tts/TtsSynth.cs`; субтитры сохраняют
  исходные цифры (`TtsSubtitleFormatter.cs`).
- **Коммит:** `377b12f`.
- **Тесты:** `tests/UnitTests/TtsNumberTests.cs`.
- **Что осталось:** числа в инопланетных фонемах и валютных форматах — по мере надобности.

## 10. Процедурный хаб и бесшовные проходы — Частично (**P1**)

- **Где (ядро):** `src/Core/Station/Mega/` — `MegaStationGenerator.cs` (палубы/комнаты/
  коридоры/лифты/тайные проходы/стриминг/LOD), `MegaHubLayoutBuilder.cs`,
  `MegaHubDistrictBuilder.cs` (U-аркада, 8 секций, 23 комнаты, 15 дверей, пандус 7.8 м),
  `HubAsBuiltScheme.cs` (схема «как построено»: 42 зоны, 42 проёма, маршрут и проход капсулой),
  `MegaStationSeamless.cs` (якоря/LOD/стриминг), `MegaStationValidator.cs`.
- **Где (представление):** `src/Gameplay/Station/StationHubView.Mega.cs` (отсеки и схема),
  `src/Gameplay/Station/StationHubView.District.cs` (район), карта —
  `src/UI/Gameplay/Hub/StationMegaMapPanel.cs` (план палуб и режим «СХЕМА ХАБА» по `G`).
- **Доки:** `docs/mega-stations-phase1.md`, `docs/mega-stations-phase1.5.md`,
  `docs/station-hub-world.md`, `docs/hub-as-built-scheme.md`.
- **Коммиты:** `90a7708` (Grand/Megastructure + карта), `ec14a55` (10 annex-комнат),
  `1b22b79` (district-сборка), схема хаба — в коммите этой волны.
- **Тесты:** `tests/UnitTests/MegaStationTests.cs`, `MegaHubLayoutTests.cs`,
  `MegaHubDistrictTests.cs`, `HubAsBuiltSchemeTests.cs` + `tests/IntegrationTests/MegaHubAnnexIntegrationTests.cs`
  (схема стартовой станции и пеший проход капсулой в каждую комнату и галерею).
- **Что осталось:** 7–12 палуб из плана не выстроены (только два яруса district-слайса),
  реальных лифтов/шахт в 3D нет (лифты живут в данных `MegaStationGenerator`), нет
  стриминга/LOD комнат на рантайме, NPC-навигации, сейва исследованности станции и
  кооп-синхрона. Legacy-геометрия хаба (`StationHubView.Rooms.cs`, 6 зон) пока остаётся
  несущей: район и отсеки пристроены к ней, а не заменяют её.
- **Бесшовный мир:** это и есть основной путь к §3.2 — новые комнаты строятся в **той же
  сцене** с реальными проёмами 2.3 м и `WorldAnchorId`, двери проходятся пешком, без загрузок
  и шторок. Схема `HubAsBuiltScheme` связывает зал, коридоры, комнаты, отсеки, район и
  галерею в один граф реальных проёмов: карта рисует ту же геометрию, что видит игрок,
  и маршрут по ней, а не абстрактную сетку палуб. Остаток работ — масштабирование,
  а не смена архитектуры.
- **Приоритет P1:** пока хаб не процедурный, «станция» остаётся legacy-оверлеем.

## 11. 1/3 лицо корабля — Частично

- **Где:** интерьер корабля — `src/Gameplay/Ship/ShipInteriorView.View.cs`,
  `src/Gameplay/Ship/ShipInteriorCameraRig.cs` (переход `Z`/`R3`, профиль
  `WalkCameraProfile.ShipInterior` в `src/Core/Cameras/WalkCameraModel.cs`).
- **Тесты:** `tests/UnitTests/WalkCameraTests.cs`, `tests/UnitTests/SurfaceCameraAndSneakTests.cs`.
- **Что осталось:** в **полёте** переключения «кокпит / внешняя камера» нет: `InputAction.SurfaceView`
  в полётном контексте не обрабатывается (`src/Core/Input/ContextResolver.cs`), камера полёта
  одна (`src/Gameplay/Ship/SystemFlightView.cs`). Нет видимой кабины/рамки, из-за чего крен
  читается как «мир крутится» (см. `docs/flight-camera-diagnosis.md`).
- **Бесшовный мир:** интерьер уже в общей сцене (вход по `K` без загрузки); полётный кокпит
  должен быть таким же состоянием камеры, не новой сценой.

## 12. Сброс креатива при загрузке сейва — Не сделано (баг, **P1**)

- **Симптом:** новая игра в режиме «Креатив (песочница)» работает, но после загрузки сейва
  креатив теряется: карта больше не предлагает «КРЕАТИВ: К ЦЕЛИ», изоляция песочницы
  (ачивки/исключения) не действует.
- **Причина (код):** `GameContext.ContinueOffline` (`src/Gameplay/GameContext.cs`) вызывает
  `StartNew(save.World.WorldSeed)` — это `StartNewWithSetup(seed, setup: null)`, где
  `CurrentStartPlan = null`; `GameSession.StartPlan` тоже не восстанавливается. Флаг креатива
  читается только из планов старта: `NavigationContextRules.ResolveCreativeMode`
  (`src/Core/Navigation/NavigationContextRules.cs`, используется в
  `src/Gameplay/Ship/SystemFlightView.MapNavigation.cs`) и `GameContext.CurrentStartPlan?.IsSandbox`
  (`src/Gameplay/GameContext.Currency.cs`, `src/UI/Overlays/SecretCodeBridge.cs`).
  При этом `SaveGame` (`src/Core/Data/Save/SaveGame.cs`) вообще не содержит признака
  sandbox/creative — сохранять нечего.
- **Что осталось:** аддитивно писать в сейв namespace/флаг песочницы (или восстанавливать
  `NewGameStartPlan` из метаданных слота `savegame-sandbox-*`) и поднимать его в
  `ContinueOffline`; тест на «сейв креатива → загрузка → режим креатива».
- **Риск:** без изменений снимка (`SimulationSnapshot`) — это поля метаданных/сессии, golden
  не затрагивается. Предпочтительный безопасный путь — `SaveMetadata`/`SaveGame.Metadata`,
  а не digest.
- **Бесшовный мир:** флаг режима — часть сессии/профиля, не мира; на якоря/LOD не влияет.

## 13. Konami-код — Сделано

- **Где:** `src/Core/Cheats/SecretCodes/` — `SecretCodeCatalog.cs` (10 кодов, включая
  последовательность `konami` и слово `MISSINGNO`), `SecretCodeDetector.cs`
  (последовательности/удержания/комбо, таймауты/кулдауны), `SecretCodesRules.cs`
  (запрет в мультиплеере, флаг «без достижений»), `SecretCodeAuditLog.cs`,
  `SecretCodesJson.cs` (schema 1 + миграция), `SecretCodesIntegration.cs`;
  представление — `src/UI/Overlays/SecretCodeOverlay.cs`, `src/UI/Overlays/SecretCodeBridge.cs`.
- **Коммит:** `f807889`.
- **Тесты:** `tests/UnitTests/SecretCodeCatalogTests.cs`, `SecretCodeDetectorTests.cs`,
  `SecretCodeControllerTests.cs`, `SecretCodesStateTests.cs`, `SecretCodeForbiddenApiTests.cs`,
  `SecretCodesWiringTests.cs`.
- **Что осталось:** расширение списка кодов и явный UI «список найденных кодов»; эффекты
  применяются в полёте и хабе, но не во всех панелях.
- **Бесшовный мир:** коды — ввод и косметические эффекты поверх общей сцены, без переходов;
  аудит и флаг изоляции ачивок сохраняются в JSON.

## 14. Больше процедурной музыки + проигрыватель в меню — Частично

- **Где:** `src/Core/Audio/MenuSynth.cs` — 48-секундный бесшовный evolving-пэд меню
  (44100 Гц, стерео, RMS −24 dBFS), играется через `src/Audio/AudioDirector.cs`
  (`SetMenuAmbience`, фоновый бейк + 8-секундное превью `AudioBank.RenderMenuPreview`);
  процедурные песни — `src/Core/Audio/KaraokeSynth.cs` + `src/Core/Karaoke/KaraokeSongCatalog.cs`
  (5 песен, автомат «Хиты смены» в буфете).
- **Доки:** `docs/audio-integration.md` (шина `Music`, Phase 5), `docs/audio-soundscape.md`,
  `docs/karaoke-hub-audio.md`.
- **Тесты:** `tests/UnitTests/AudioRecipeTests.cs`, `tests/UnitTests/HubAudioTests.cs`,
  `tests/UnitTests/MenuAudioPresetsTests.cs`.
- **Что осталось (почему «частично»):** музыки фактически один меню-луп (эмбиент-пэд), нет
  набора треков/состояний (полёт, варп, финал смены), нет **проигрывателя/плейлиста в меню**
  (в `src/UI/Menus/` нет панели плеера, `jukebox` есть только в хабе как объект), нет
  переключения станций/радио.
- **Бесшовный мир:** синтез идёт по сиду сцены/планеты в шину `Music`, смена настроения —
  кроссфейдом на границах буфера, без перезагрузки сцены (архитектура уже под это готова).

## 15. Профили звуков + секретный TTS — Частично

- **Где (профили):** `src/Core/UI/MenuAudioPresets.cs` — 4 пресета громкости
  («Стандарт», «Тихий», «Наушники», «Громкий») на пять групп `AudioGroup`, вкладка «ЗВУК»
  в `src/UI/Menus/SettingsPanel.cs`; пространственные профили —
  `src/Core/Audio/HrtfSpatializer.cs` (`HrtfSettings.LowSpec`/`Headphones`, выбор в
  `src/Audio/AudioDirector.cs`); профили голосов TTS —
  `src/Core/Audio/Tts/TtsVoicePresetCatalog.cs` (8 пресетов: `neutral`, `ship_ai`,
  `dispatcher`, `old_robot`, `alien_deep`, `alien_high`, `whisper`, `singer` + процедурные).
- **Доки:** `docs/audio-integration.md`, `docs/audio-hrtf.md`, `docs/tts-phase0.md`,
  `docs/tts-integration.md`.
- **Тесты:** `tests/UnitTests/MenuAudioPresetsTests.cs`, `tests/UnitTests/AudioSettingsTests.cs`,
  `tests/UnitTests/TtsNumberTests.cs`.
- **Что осталось (почему «частично»):** «секретного TTS» в коде нет: ни в `TtsSettings.cs`,
  ни в `TtsVoicePresetCatalog.cs`, ни в `src/UI/Menus/TtsAdvancedPanel.cs` нет скрытого
  голоса/секретной фразы/условия разблокировки; «готические» секреты (например
  `galactic-core-voice` в `src/Core/Secrets/SecretSystemCatalog.cs`) — заготовка лора без
  озвучки. Профили звука — только громкость/HRTF, без профилей «ТВ/колонки/мониторы».
- **Бесшовный мир:** пресеты — обычные значения `settings.json` (без нового поля), значит
  миграций и влияния на снимок нет.

## 16. 3D-карта мироздания — Частично

- **Что просили (комментарий 16):** карта мироздания должна быть объёмной 3D-картой (галактики,
  кластеры, локальные звёзды в пространстве), а не плоской схемой.
- **Где (данные и математика):** `src/Core/UniverseMap/UniverseNode.cs` хранит `PositionLy` как
  трёхмерную точку; `src/Core/UniverseMap/UniverseMapProjection.cs` — ортографическая проекция с
  `YawDegrees`/`PitchDegrees`, `Depth` и `ScreenDeltaToWorld`; `src/Core/UniverseMap/UniverseMapLod.cs`
  и `src/Core/MapUx/MapUxCamera.cs` — уровни, видимый радиус, наклон ±84°, панорама с клампом;
  `src/UI/Menus/UniverseMapPanel.cs` и `src/UI/Menus/UniverseMapPanel.Render.cs` рисуют узлы/маршруты
  через эту проекцию.
- **Доки:** `docs/universe-map-phase0.md`, `docs/universe-map-ui.md`,
  `docs/universe-map-ux-phase1.md`, `docs/cosmos-study-rendering.md`,
  `docs/seamless-world-architecture.md`.
- **Коммиты/ветки:** `a5c3306` (Phase 0), `855a415` (многоуровневая панель), `7e89ff9` (UX/UI Phase 1),
  `d5b7002` (зум/мышь/слои). Исторические ветки: `zz/universe-map-phase0`, `zz/universe-map-ui`,
  `zz/universe-map-ux`.
- **Тесты:** `tests/UnitTests/UniverseMapGenerationTests.cs`, `UniverseMapHierarchyTests.cs`,
  `UniverseMapNavigatorTests.cs`, `UniverseMapPersistenceTests.cs`, `UniverseRouteTests.cs`,
  `MapUxCameraHistoryTests.cs`, `MapUxInputLayerTests.cs`.
- **Что осталось (почему «частично»):** в `main` карта остаётся **плоской панелью 640×480**:
  3D-координаты проецируются в 2D, но нет объёмной сцены, перспективы, глубины/тумана,
  свободной 3D-камеры и 3D-пикинга; нет LOD-бюджетов LowSpec для объёмных звёзд/линий; переход
  «карта → полёт» по-прежнему 2D→3D. Отдельная задача — worktree `issue-3d-universe-map`.
- **Приоритет P2:** карта работает и покрыта тестами, но 3D-обещание issue не выполнено.
- **Бесшовный мир:** данные уже трёхмерные и адресуемые по `UniverseNodeId` (узлы детерминированы
  от сида), поэтому 3D-карта — ещё один слой той же сцены/камеры, без новых сцен, загрузок и
  шторок; обязательны LOD и бюджеты LowSpec/H700.

## 17. Разнообразие рас, меньше роботов и мягкие коллизии — Частично

- **Что просили (комментарий 17):** больше визуального разнообразия рас среди NPC, меньше
  «роботов» в толпе и мягкие коллизии (NPC/игрок не должны жёстко застревать друг в друге).
- **Где (расы и население):** `src/Core/Generation/RaceGenerator.cs` — 8 архетипов
  (`Human`, `Reptilian`, `Insectoid`, `EnergyBeing`, `Cyborg`, `Synthetic`, `Amphibious`, `Fungoid`),
  3–6 рас на галактику; `src/Core/Population/PopulationMember.cs` — `PopulationAppearance`
  (раса, телосложение, рост 135–230 см, форма головы, глаза, кожа/глаза/волосы, одежда, аксессуары);
  `src/Core/Population/PopulationMemberGenerator.cs`, `PopulationCatalog.cs`, `HubPopulationAdapter.cs`;
  UI — `src/UI/Gameplay/Hub/PopulationRosterPanel.cs`, `PopulationDialogueAdapter.cs`.
- **Где (толпа и коллизии):** `src/Core/Station/Crowd/StationCrowdPlan.cs`,
  `StationCrowdRuntime.cs`, `StationCrowdResident.cs`; представление —
  `src/Gameplay/Station/StationHubView.Crowd.cs` (MultiMesh, 4 палитры, 2 на LowSpec);
  игрок — жёсткий `CharacterBody3D` в `src/Gameplay/Station/StationHubView.Player.cs`.
- **Доки:** `docs/npc-races-population-phase1.md`, `docs/station-population-density.md`,
  `docs/station-hub-world.md`, `docs/station-hub-npc-ui.md`.
- **Коммиты/ветки:** `a9e688e` (толпа 200 жителей), `28a8ae1` (диалоги/торговля жителей),
  `502eb73` (плотность 200×), `1ae270d` (ядро населения в ветке `zz/npc-races`).
- **Тесты:** `tests/UnitTests/PopulationMemberTests.cs`, `PopulationRulesTests.cs`,
  `PopulationDensityTests.cs`, `PopulationAdapterAndRosterTests.cs`, `PopulationStreamingTests.cs`,
  `StationCrowdTests.cs`.
- **Что осталось (почему «частично»):** богатая внешность есть только в ядре населения; толпа
  рисует **один гуманоидный силуэт с палитрой** и не читает `PopulationAppearance`/расу, поэтому
  визуально читается как «роботы». Нет разнообразия мешей/пропорций/одежды по расе, нет мягких
  коллизий: MultiMesh-жители без тел, у игрока жёсткий коллайдер, NPC не расталкиваются. Нужен
  детерминированный слой избегания/расталкивания (чистые функции в Core, без физического тела на
  каждого жителя), плавное скольжение вдоль стен и бюджеты LowSpec. Отдельная задача — worktree
  `issue-npc-races`.
- **Приоритет P2:** данные готовы, но игрок видит однообразие и «роботов»; это заметный, но не
  блокирующий дефект атмосферы.
- **Бесшовный мир:** раса/внешность уже детерминированы от сида; визуальный адаптер и мягкие
  коллизии — представление в общей сцене, снимок/golden не меняются.

## 18. Позиция окна при выходе в меню — Частично

- **Симптом (комментарий 18):** после выхода в главное меню/смены режима окно оказывается не там,
  где было (центр/угол/за пределами рабочего стола), и позиция не запоминается.
- **Где:** `src/Core/UI/DisplaySettings.cs` (`CaptureWindowedSize`, `MatchesDefaults`),
  `src/Core/UI/DisplaySettingsMigration.cs` (терпимое чтение секции `display`),
  `src/UI/Display/DisplayManager.cs` (`ApplyPersisted`, `SyncFromWindow`, `_ExitTree`),
  `src/UI/Display/DisplaySettingsApplier.cs` (`WindowSetSize`, `WindowSetPosition` только для
  borderless).
- **Доки:** `docs/display-settings.md`, `docs/bugfix-wave5.md`, `docs/main-menu-layout.md`.
- **Коммиты/ветки:** `fa47850` (режимы экрана Windowed/Borderless/Fullscreen/Exclusive, F11/Alt+Enter),
  `954ff7b` (Stretch/Pixel Perfect), persist-волна wave 5 (`docs/bugfix-wave5.md`), ветки
  `zz/menu-wins`, `zz/menu-layout`.
- **Тесты:** `tests/UnitTests/DisplayPersistenceTests.cs`, `DisplaySettingsTests.cs`,
  `DisplayLayoutTests.cs`.
- **Что осталось (почему «частично»):** сохраняются режим, размер, VSync, stretch и масштаб UI, но
  **не координаты окна**: `WindowSetPosition` вызывается только для borderless (левый верхний угол
  монитора), в оконном режиме позиция не читается и не пишется; при выходе в меню/смене режима
  Godot может вернуть окно в другое место. Нужно добавить `WindowX/WindowY` (nullable, миграция,
  кламп к `ScreenGetUsableRect`, пересчёт при смене монитора), снимать позицию при закрытии/возврате
  в меню и восстанавливать в `ApplyPersisted`; тесты на валидацию/кламп/миграцию. Отдельная задача —
  worktree `issue-window-position`.
- **Приоритет P2:** играбельно, но раздражает и ломает «сохранить окно как было».
- **Бесшовный мир:** только настройки окна; снимок мира и golden не затрагиваются.

## 19. Сломанный обзор мышью — Частично (баг, **P1**)

- **Симптом (комментарий 19):** обзор мышью ощущается сломанным/непредсказуемым: в полёте мышь не
  «смотрит», а даёт короткий импульс вращения корабля; в ходьбе/интерьере/поверхности обзор зависит
  от захвата и контекста, после панелей/alt-tab может не вернуться.
- **Где:** `src/Gameplay/Ship/SystemFlightView.cs` (`_UnhandledInput` копит `_mouseDelta`,
  `ApplyTickInput` применяет `MouseSensitivity` и затухание `exp(-10·dt)`),
  `src/Core/Input/FlightInputMath.cs` (`ComputeRotation`/`ComputeRotationFromAxes` — мышь как импульс),
  `src/UI/Input/Controls.cs` (единая точка `Input.MouseMode`, возврат захвата по ЛКМ/тапу/паду),
  `src/Gameplay/Station/StationHubView.cs` (`_Input` → `WalkCameraRig.ApplyMouseLook`),
  `src/Gameplay/Cameras/WalkCameraRig.cs`, `src/Gameplay/Ship/ShipInteriorView.cs` (`AddLook`),
  `src/Gameplay/Ship/SystemFlightView.Surface.cs` (`AccumulateSurfaceLook`),
  `src/Core/Input/ContextResolver.cs`.
- **Доки:** `docs/controls.md`, `docs/mouse-touch-ux.md`,
  `docs/controls-gamepad-implementation.md`, `docs/flight-model-gameplay-ui.md`,
  `docs/flight-camera-diagnosis.md`.
- **Тесты:** `tests/UnitTests/InputCoreTests.cs` (сумма клавиш/стика/мыши, инверсия, режимы мыши по
  контексту), `WalkCameraTests.cs` (обзор ходьбы/интерьера), `FlightViewCameraTests.cs` (вид и
  привязки). Сквозного теста «контекст → `MouseMode` → `InputEventMouseMotion` → камера» нет.
- **Что осталось (почему «частично»):** без живого прогона точная причина не локализована; кандидаты:
  (1) импульсная модель полёта — после движения обзор/курс возвращается, удержания нет;
  (2) потеря захвата после alt-tab/панели и возврат только по ЛКМ;
  (3) конфликт `Z` (вид корабля) с обзором и контекстами ввода;
  (4) отсутствие регрессионного теста на сквозной путь. Нужен воспроизводимый кейс
  (полёт/хаб/поверхность/интерьер), фикс и тест. Отдельная задача — worktree `issue-mouse-look`.
- **Приоритет P1:** управление — базовый цикл; сломанный обзор блокирует полёт и ходьбу.
- **Бесшовный мир:** модель ввода общая для полёта/хаба/поверхности/интерьера; фикс не должен
  вводить отдельные режимы, сцены или загрузки.

## 20. Много жителей, ходят только по хабу — Частично

- **Что просили (комментарий 20):** жителей на станции много, но они видны и ходят только в
  старом хабе; новые отсеки, район, верхние палубы и лифтовые холлы пустые.
- **Где (толпа):** `src/Core/Station/Crowd/StationCrowdCatalog.cs` — 11 комнат старого хаба,
  лимит `MaxResidents = 200`, маршруты/точки/запретные зоны; `StationCrowdPlan.cs`,
  `StationCrowdRuntime.cs`, `StationCrowdAvoidance.cs`, `StationCrowdRaceCatalog.cs`
  (8 рас, 4 силуэта, мягкие капсулы); представление — `src/Gameplay/Station/StationHubView.Crowd.cs`
  (13 MultiMesh-узлов, LowSpec — 2 палитры).
- **Где (население):** `src/Core/Population/PopulationCatalog.cs`, `PopulationPlanner.cs`,
  `PopulationDensity.cs`, `PopulationAggregates.cs`, `HubPopulationAdapter.cs` — детерминированные
  жители станции (до 17 529 слотов, LOD-агрегаты), но в 3D одновременно живут только 200.
- **Доки:** `docs/station-crowd-races-collision.md`, `docs/station-population-density.md`,
  `docs/npc-races-population-phase1.md`, `docs/station-hub-world.md`.
- **Коммиты/ветки:** `a9e688e` (толпа 200 в MultiMesh), `502eb73` (плотность и LOD-агрегаты),
  `28a8ae1` (диалоги/торговля жителей), `1b33a61` (расы и мягкие коллизии); ветки
  `zz/npc-races`, `zz/stations-mega`, `zz/hub-proc-full`.
- **Тесты:** `tests/UnitTests/StationCrowdTests.cs`, `StationCrowdRacesAndCollisionTests.cs`,
  `PopulationDensityTests.cs`, `PopulationStreamingTests.cs`.
- **Что осталось (почему «частично»):** каталог комнат/маршрутов описывает только 11 зон
  legacy-хаба. Отсеки `MegaHubLayout`, кольцевые коридоры района, комнаты `sky_1…sky_4`
  третьего яруса, лифтовые холлы и шахта в `StationCrowdCatalog` отсутствуют, поэтому толпа
  туда не заходит и не ездит. Нет бюджетов «жителей на палубу/зону», стриминга толпы по
  дистанции, переходов между зонами и посадки в лифт. 17 529 жителей существуют только
  агрегатами/ростером, а не агентами. Нужно расширить каталог из
  `MegaHubDistrictPlan`/`MegaStationPlan`, добавить детерминированные маршруты через проёмы и
  лифт, LOD/стриминг по палубам (LowSpec/H700) и тест «жители есть на верхней палубе и в отсеке».
- **Приоритет P2:** обжитость и атмосфера, но базовый цикл не блокируется.
- **Бесшовный мир:** толпа — представление в общей сцене по зонам/якорям; расширение каталога
  не требует новых сцен, загрузок или шторок, а бюджеты/LOD уже заложены.

## 21. Мало ПК и терминалов — Частично

- **Что просили (комментарий 21):** на станции мало компьютеров/терминалов, особенно в новых
  отсеках; часть экранов — декорация без функции.
- **Где:** типы `HubInteractableKind` (`MissionTerminal`, `RefuelKiosk`, `CurrencyTerminal`,
  `ArcadeTerminal`, `ShipyardTerminal`, `MediaTerminal`, `ScienceTerminal`, `MegaTerminal`,
  `ElevatorPanel`, `ElevatorCall`, `SavePoint`) в `src/Gameplay/Station/HubInteractable.cs`;
  регистрация — `src/Gameplay/Station/StationHubView.World.cs` (7 терминалов и 3 точки
  сохранения), `StationHubView.Mega.cs` (консоль в каждом отсеке + справочник),
  `StationHubView.District.cs`, `StationHubView.Labs.cs`; панели —
  `src/UI/Gameplay/Hub/StationHubController.cs` (контракты, заправка, обмен, аркада, верфь,
  СМИ, лаборатории, слоты), CRT — `src/Gameplay/Station/HubCrtScreen.cs`.
- **Доки:** `docs/station-hub-world.md`, `docs/station-hub-npc-ui.md`,
  `docs/hub-hud-modals-and-signs.md`, `docs/shipyard-phase0.md`, `docs/minigames-arcade.md`,
  `docs/alien-media-phase1.md`, `docs/text-chat.md`.
- **Коммиты/ветки:** `b236a53` (обмен), `2b27856` (СМИ), `cac392f` (лаборатории), `a3fc137`
  (доска буфета), `26ef5dc`, `af0809c`, `1e41f48`; ветки `zz/currency-exchange`,
  `zz/alien-media`, `zz/scientific-labs`, `zz/shipyard-ui`, `zz/arcade-mp`, `zz/stationhub`.
- **Тесты:** `tests/UnitTests/CurrencyForbiddenApiTests.cs`,
  `MediaReaderHubWiringTests.cs`, `HubMultideckTests.cs`, `HubAsBuiltSchemeTests.cs`.
- **Что осталось (почему «частично»):** у `MegaTerminal` нет ни одного подписчика:
  `StationHubView.Mega.cs` поднимает `MegaTerminalActivated`, но контроллер хаба его не
  слушает, поэтому терминалы отсеков/района показывают `[E]` и ничего не открывают. Базовые
  терминалы функциональны, но их семь на весь хаб; нет единого «ПК станции» (почта, новости,
  гид, карта, журнал, чат, настройки), нет терминалов на верхних палубах и в лифтовых холлах,
  нет общего реестра «какой терминал какую панель открывает» и кооп-синхрона. Нужно
  подключить `MegaTerminalActivated` к UI, добавить универсальный станционный ПК и тест
  «каждый отсек открывает панель».
- **Приоритет P2:** терминалы есть, но новые отсеки ощущаются пустыми.
- **Бесшовный мир:** терминалы — интерактивные точки общей сцены с якорями; панели — UI
  поверх мира, без загрузок и новых сцен.

## 22. Нельзя ходить в лифте — Частично (**P1**)

- **Симптом (комментарий 22):** в лифте нельзя ходить: на время поездки управление и тело
  игрока замораживаются, а после выбора палубы выше первой кабина высаживает в закрытую
  площадку, из которой нет выхода на реальную палубу.
- **Где:** `src/Core/Station/Elevator/StationElevatorPlanner.cs` (`FloorY = deck.Index *
  DeckHeightMeters`, по умолчанию 4.0 м), `StationElevatorModels.cs`;
  `src/Gameplay/Station/StationHubView.Elevator.cs` (`BeginElevatorRide`,
  `FollowElevatorCar`, `TickElevator`, `_elevatorRiding`); панель —
  `src/UI/Gameplay/Hub/StationElevatorPanel.cs`. В
  `src/Gameplay/Station/StationHubView.Player.cs` при `_elevatorRiding` физика движения
  пропускается целиком (обновляется только камера), позиция игрока каждый кадр выставляется в
  кабину. Второй, двухстоповый лифт района — `src/Gameplay/Station/StationHubView.Transit.cs` и
  `src/Core/Station/Mega/MegaHubTransit.cs` (`MegaHubLiftMotion`, `AnimatableBody3D`): в нём
  игрок едет стоя и может ходить.
- **Доки:** `docs/station-navigation.md`, `docs/station-hub-world.md`,
  `docs/hub-as-built-scheme.md`, `docs/mega-stations-phase1.5.md`.
- **Коммиты/ветки:** `d9e9b72` (многопалубный лифт), `05d807e` (три палубы, лифт и лестница),
  `b7ae947` (вызов лифта и навигация), `ce17df7`, `e6b21fd`; ветки `station-nav`,
  `zz/stations-mega`, `zz/hub-proc-full`.
- **Тесты:** `tests/UnitTests/StationElevatorTests.cs` (остановки на всех палубах, маршруты,
  детерминизм), `HubMultideckTests.cs` (`MegaHubLiftMotion`, вызов/двери, кабина), интеграция
  `tests/IntegrationTests/MegaHubAnnexIntegrationTests.cs` (третья палуба лифтом и лестницей).
- **Что осталось (почему «частично»):** многопалубный лифт — не платформа, а `Node3D` с
  коллайдерами; чтобы игрок не отставал, движение заморожено, поэтому ходить и смотреть телом
  внутри кабины нельзя. Шаг палуб в его плане — 4.0 м (`StationElevatorOptions` по умолчанию),
  а реальные ярусы хаба — 3.6 м (`MegaHubDistrictBuilder.LevelHeightMeters`): площадки 1+
  строятся закрытыми коробками на 4.0/8.0/… м и не соединяются с районом; панель при этом
  предлагает все палубы мега-плана. Две реализации лифта в одной сцене (Transit и Elevator)
  расходятся по правилам. Нужно: одна кабина на `AnimatableBody3D` с переносом скорости, снять
  фриз `_elevatorRiding`, синхронизировать `DeckHeightMeters` с реальными ярусами, прорубить
  проёмы площадок в район и добавить тест «игрок прошёл ≥1 м внутри кабины во время движения и
  вышел на палубу».
- **Приоритет P1:** поездка на любую палубу — обещанная навигация; сейчас выше первой палубы
  она высаживает в тупик, а не в мир.
- **Бесшовный мир:** обе кабины уже в общей сцене, без загрузок и шторок; правильная платформа
  и проёмы — исправление геометрии, а не новая сцена.

## 23. Щели и разгерметизация лифта — Частично

- **Симптом (комментарий 23):** в лифте/шахте видны щели, из-за которых площадка читается как
  разгерметизированная: между ярусами просвечивает пустота, кабина открыта с восточной стороны,
  герметичность/давление нигде не моделируются.
- **Где:** `src/Gameplay/Station/StationHubView.Elevator.cs` — стены площадок строятся высотой
  `ElevatorLandingHeight = 3.0` м, шаг палуб плана — 4.0 м (`StationElevatorPlanner`), реальный
  шаг района — 3.6 м (`MegaHubDistrictBuilder.LevelHeightMeters`); восточная сторона шахты
  собрана из стен площадок, а не сплошной обшивки; у кабины нет восточной стены (только
  перемычка над проёмом). Второй лифт — `src/Gameplay/Station/StationHubView.Transit.cs`: у него
  есть глухие полосы `LiftShaftBandMid`/`BandTop` и коллайдер закрытых створок `LiftGate`.
  Модели давления/кислорода в хабе нет: `docs/disasters-phase0.md` описывает разгерметизацию
  только как бедствие корабля, а `src/Core/Atmosphere/Composition/AtmosphereHazards.cs` не
  подключён к станции.
- **Доки:** `docs/station-hub-world.md`, `docs/hub-as-built-scheme.md`,
  `docs/mega-stations-phase1.md`, `docs/stationgen-phase0.md`, `docs/disasters-phase0.md`.
- **Коммиты/ветки:** `d9e9b72`, `05d807e`, `1b22b79` (район), `2cc71bd` (дубли стен у ворот);
  ветки `zz/stations-mega`, `zz/seamless-architecture`, `zz/transitions`.
- **Тесты:** `tests/UnitTests/HubMultideckTests.cs` (проёмы в стенах секций, отсутствие дублей),
  `MegaStationTests.cs` (лифтовые связи), `StationElevatorTests.cs`; теста на «нет щели/нет
  выхода в пустоту» нет.
- **Что осталось (почему «частично»):** сплошная обшивка шахты есть только с севера, юга и
  запада; на востоке между 3.0-метровыми стенами площадок и следующим ярусом остаются полосы
  0.6–1.0 м, а у кабины восточная сторона открыта. Верхние площадки стоят на 4.0/8.0/… м и не
  совпадают с реальными 3.6/7.2 м, поэтому стык «кабина — палуба» тоже не герметичен. Давление,
  кислород, вакуум и событие разгерметизации в хабе не моделируются. Нужно: непрерывная обшивка
  шахты на всю высоту, перекрытие полос между ярусами, дверная рама кабины, единый шаг палуб,
  объём давления/атмосферы станции и детерминированное событие разгерметизации с ремонтом;
  визуальный тест 640×480.
- **Приоритет P2:** пока это визуальная щель и отсутствие модели давления, а не урон; если щель
  позволит выпасть из станции или увидеть космос в упор — поднять до P1.
- **Бесшовный мир:** герметичность — состояние того же мира (зоны/объёмы/якоря), а не отдельная
  сцена; детерминированные события и ремонт вписываются в общий тик.

## 24. Boundary камеры — Частично

- **Симптом (комментарий 24):** у камеры нет границ: в тесных местах (лифт, шахта, стык ярусов)
  она выходит за стену/потолок, показывает пустоту или проваливается в геометрию; «boundary»
  зоны/кабины не задан.
- **Где:** `src/Gameplay/Cameras/WalkCameraRig.cs` (`ApplyCamera`: один луч
  `target → desiredPosition` по слою 1, `ResolveCollisionDistance`, `SmoothDistance`, кламп
  только по полу `FloorClearanceMeters`), `src/Core/Cameras/WalkCameraModel.cs`
  (`WalkCameraProfile.StationHub`: 3.3 м, минимум 0.65 м, зазор 0.18 м), профиль хаба —
  `src/Gameplay/Station/HubCameraRig.cs`, вызов — `src/Gameplay/Station/StationHubView.Player.cs`
  (`UpdateHubCamera`); те же правила для интерьера корабля и поверхности.
- **Доки:** `docs/surface-camera-and-sneak.md`, `docs/controls.md`, `docs/mouse-touch-ux.md`,
  `docs/flight-camera-diagnosis.md`.
- **Коммиты/ветки:** `cfbdb7c` (камера ходьбы/интерьера), `2c829d5` (обзор мышью); ветки
  `zz/view-sneak`, `zz/mouse-touch-ux`, `zz/stationhub`, `station-nav`.
- **Тесты:** `tests/UnitTests/WalkCameraTests.cs` (дистанция/зазор/минимум, наклон, переключение
  вида), `SurfaceCameraAndSneakTests.cs`, `FlightViewCameraTests.cs`; теста «камера остаётся
  внутри зоны/кабины» нет.
- **Что осталось (почему «частично»):** луч проверяет только слой 1 и только от пивота к
  желаемой точке; нет объёма-границы комнаты/шахты/кабины и клампа к проходимой зоне. В лифте
  камера использует общий профиль `StationHub` без объёма кабины, поэтому может уйти в
  стену/полосу между ярусами и увидеть пустоту. Нет клампа по потолку, проверки визуальной
  геометрии без коллайдеров (LOD-таблички, створки, CRT) и near-plane для тонких стен. Нужно:
  границы зон из `HubAsBuiltScheme`/`MegaHubDistrictPlan`, объём кабины, проверка камеры по всем
  твёрдым мешам, кламп по потолку и тест «позиция камеры внутри AABB зоны» + headless/скриншот
  640×480.
- **Приоритет P2:** камера работает в обычных комнатах, но в лифте и на стыках ярусов ломает
  погружение и может показать пустоту.
- **Бесшовный мир:** камера — представление; границы берутся из схемы зон и якорей, без новых
  сцен, порталов и загрузок.

---

## Ограничения аудита

- GitHub issue #3 не читался напрямую (нет `gh`/токена в среде): формулировки 1–15 восстановлены по
  переносу в `ROADMAP.md`, формулировки 16–19 — по комментариям владельца от 2026-12-19, и
  подтверждены кодом. Если в issue были нюансы, не попавшие в перенос, они здесь не отражены.
- Визуальное/звуковое качество вживую не проверялось (аудит только по коду/тестам/докам):
  статус «Сделано» означает «есть реализация + тесты», а не «отполировано».
- Пункты 16–19 влиты в `main` волной 10 (`2eb8b82`, `1b33a61`, `ff71f80`, `2c829d5`,
  `docs/bugfix-wave10.md`); их статусы в этом проходе не пересматривались — задача касалась только
  комментариев 20–24, а worktree-имена 16–19 остаются историческими ссылками.
- Пункты 20–24 проверены только по коду/докам/тестам, живого прогона лифта, толпы и камеры не
  было. Вывод «лифт высаживает в закрытую площадку» следует из кода
  (`FloorY = deckIndex * 4.0`, стены площадок 3.0 м, `WallEast` без проёма) и требует
  подтверждения плейтестом.
- `docs/README.md` в этой задаче не правился: строка про «15 пунктов» issue #3 остаётся
  устаревшей и будет обновлена отдельно.
- Приоритеты: **P1** — issue ломает обещанный режим/базовое управление, навигацию или является
  главным техдолгом §3.2 (пункты 10, 12, 19 и 22); **P2** — фича есть, но не доведена до игрового
  цикла; **P3** — готово/косметика.
