# Статус идей GitHub issue #3 «Для идей»

Дата аудита: **2026-12-19**. Область: все 15 пунктов владельца (посты issue), сверка с кодом
`git grep`/`git log`, без запуска игры и без правки геймплея.

## Как проверялось

- Пункты взяты из перенесённого в `ROADMAP.md` списка «Идеи из GitHub issue #3 “Для идей”»
  (раздел от 2026-12-16) — это дословный перенос постов владельца, накопленный по мере работы.
- Сам issue из среды аудита **недоступен** (`gh` не установлен, GitHub API без токена отдаёт
  отказ), поэтому формулировки сверялись с `ROADMAP.md`/`MEMORY.md` и с кодом.
- Для каждого пункта проверено: есть ли ядро (`src/Core`), представление (`src/UI`,
  `src/Gameplay`), тесты (`tests/UnitTests`), документ (`docs/`) и упоминание в
  `ROADMAP.md`/`MEMORY.md`. Коммиты указаны по `git log -- <путь>`.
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

Итог: **7 сделано**, **7 частично**, **1 не сделано**. Блокеров golden нет ни в одном пункте.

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

---

## Ограничения аудита

- GitHub issue #3 не читался напрямую (нет `gh`/токена в среде): формулировки восстановлены по
  переносу в `ROADMAP.md` и подтверждены кодом. Если в issue были нюансы, не попавшие в перенос,
  они здесь не отражены.
- Визуальное/звуковое качество вживую не проверялось (аудит только по коду/тестам/докам):
  статус «Сделано» означает «есть реализация + тесты», а не «отполировано».
- Приоритеты: **P1** — issue ломает обещанный режим или является главным техдолгом §3.2
  (пункты 10 и 12); **P2** — фича есть, но не доведена до игрового цикла; **P3** — готово/
  косметика.