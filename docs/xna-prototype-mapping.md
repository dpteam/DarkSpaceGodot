# Карта переноса модулей DarkSpaceXna

**Дата:** 2026-12-19
**Статус:** аудит + план. Изменён этот файл; добавлен только doc-guard тест `tests/UnitTests/XnaPrototypeMappingDocTests.cs`.
**Область:** модули старого XNA-прототипа Dark Space: `AchievementSystem`/`EarnedAchievements`, `CRC32`,
`UserString`/`StringChecker`, `Tutorial`, `Slider`/`ActivatableSlider`, `NetPlayer`, `MenuMode`/`MenuType`,
`LiquidBuffer`/`checkingLiquid`, `JoinableSession`, `ChatLine`, `ControlDesc`, `Pet` (enum),
`Location`/`Vector2i`/`Mech`, `NetMessageId`/`SendDataId`/`NetMode`, `StorageDeviceManager`,
`ToStringExtensions`, `Program`/crash log.
**Что НЕ меняется:** формат снимка `darkspace-snapshot-v9` и golden
`7dcd98483024acca53c1909444a0bf5726ab80e889b3599d93ba8b4f6b66a8ee`; `ProtocolVersion = 1`;
сцены, загрузки, шторки; `docs/README.md`, `MEMORY.md`, `README.md` (индекс обновит оркестратор).

---

## 1. Краткое резюме (TL;DR)

1. **«Переносим как есть» нет ни у одного модуля.** XNA-прототип опирался на платформенные API
   (`Microsoft.Xna.Framework.GamerServices`, `Network`, `Storage`), которых в Godot 4.7.1 .NET нет и
   которые несовместимы с текущим server-authoritative контуром. Переносим **идеи и контракты**, а не код.
2. **Большая часть уже закрыта в Dark Space Godot:** достижения (`src/Core/Rewards/**`), чат
   (`src/Core/Chat/**`), комнаты и лобби (`src/Core/Network/Net/**`, `src/UI/Net/NetSession.cs`),
   сохранения (`src/Core/Data/Save/**`), онбординг (`src/Core/Onboarding/**`), питомцы
   (`src/Core/Pets/**`), жидкости (`src/Core/Liquids/**`), диагностика (`src/Core/Diagnostics/**`).
   Второй источник истины запрещён: это либо дублирование, либо риск для golden и сейвов.
3. **`LiquidBuffer`/`checkingLiquid` — не «переносим», а «уже заменено».** 2D-очередь активных клеток
   из XNA-прототипа вытеснена детерминированным `LiquidGrid3D` + `LiquidFlowSolver`; осталась
   интеграция с поверхностью (Phase 4), а не порт 2D-автомата.
4. **Безопасность — только server-side.** `UserString`/`StringChecker` и любая модерация имён/чата
   проверяются на хосте (`RoomHost`), клиентская очистка — лишь UX. Xbox Live/XNA GamerServices,
   `SignedInGamer`, `NetworkSession`, `StorageDevice` и XNA Content Pipeline в проект не тащим.
5. **UI не портируем.** `Slider`, `ActivatableSlider`, `ControlDesc`, `MenuMode`/`MenuType` —
   Godot-контролы (`HSlider`, `Control`, `Button`), `UiCursorRouter`, `PromptFormatter` и оверлеи
   вместо собственного XNA-виджетного слоя. Новых сцен-разделителей нет.
6. **Golden — стоп-кран.** Ни один модуль из этого аудита не требует менять `SimulationSnapshot`
   или `WorldSimulation`. Всё, что касается сейвов/сети/UI, делается аддитивно и вне digest снимка.

---

## 2. Метод и границы аудита

- Исходники DarkSpaceXna в этом worktree отсутствуют. Аудит сделан по перечню модулей от заказчика,
  их типовым XNA-контрактам и фактическому состоянию Dark Space Godot; поэтому карта фиксирует
  **границы ответственности и решения**, а не построчный перенос.
- Для каждого модуля решение принимается по трём фильтрам:
  1. **Дублирование** — есть ли в `src/**` и `servers/**` рабочая реализация с тестами.
  2. **Детерминизм** — можно ли жить без `System.Random`, `DateTime.Now`, `Guid`, `GetHashCode`,
     зависимости от FPS и порядка словаря.
  3. **Бесшовность** — не требует ли модуль новой сцены, загрузки, шторки или отдельного «уровня».
- Обозначения решений:
  - **Переносим** — код/алгоритм переносится с адаптацией типов и тестом.
  - **Адаптируем** — берём идею/контракт, реализация пишется заново под текущую архитектуру.
  - **Откладываем** — делаем позже: есть предпосылки и дизайн, но нет потребителя/бюджета.
  - **Отклоняем** — не переносим: дублирует существующее, противоречит правилам или не имеет смысла
    в C#/Godot.
- Лицензия: сам прототип принадлежит проекту, но **платформенные XNA/Xbox API — нет**. Копировать
  их обёртки и таблицы в репозиторий нельзя; при фактическом переносе строк — запись в
  `docs/references.md` по `AGENT.md` §3.1. Ассеты не переносятся никогда.

### 2.1. Сводная таблица решений

| Модуль | Решение | Куда ложится | Фаза |
|---|---|---|---|
| `AchievementSystem` / `EarnedAchievements` | Адаптируем (уже есть; XNA API отклоняем) | `src/Core/Rewards/**`, `src/UI/Gameplay/Achievements.cs` | P0 |
| `CRC32` | Отклоняем | `src/Core/Simulation/SnapshotDigest.cs` (SHA-256) | P0 |
| `UserString` / `StringChecker` | Адаптируем (server-side) | `src/Core/Network/Net/NetSupport.cs`, `src/Core/Chat/ChatTextSanitizer.cs` | P1 |
| `Tutorial` | Адаптируем (онбординг, без многошагового enum) | `src/Core/Onboarding/**`, `src/UI/Onboarding/OnboardingStore.cs` | P1 |
| `Slider` / `ActivatableSlider` | Отклоняем (Godot-контролы) | `src/UI/Widgets/UiCursorRouter.cs`, `src/UI/Menus/SettingsPanel.cs` | P0 |
| `NetPlayer` | Отклоняем (уже есть, хост авторитарен) | `src/Core/Network/Net/LobbyState.cs`, `StationHubView.Presence.cs` | P0 |
| `MenuMode` / `MenuType` | Адаптируем (оверлеи, не enum-машина сцен) | `src/Core/UI/MainMenuLayout.cs`, `src/UI/Menus/MainMenu.cs` | P2 |
| `LiquidBuffer` / `checkingLiquid` | Отклоняем 2D-порт; ядро уже есть | `src/Core/Liquids/**` | P4 |
| `JoinableSession` | Адаптируем (комнаты по коду/relay) | `src/UI/Net/NetSession.cs`, `src/Core/Network/Net/RoomHost.cs` | P2 |
| `ChatLine` | Отклоняем (уже есть) | `src/Core/Chat/ChatModel.cs`, `ChatFormatter.cs` | P1 |
| `ControlDesc` | Адаптируем (подсказки ввода) | `src/Core/Input/PromptFormatter.cs`, `src/UI/Input/Controls.cs` | P2 |
| `Pet` (enum) | Отклоняем (дубль таксономии) | `src/Core/Pets/PetCatalog.cs`, `PetEnums.cs` | P0 |
| `Location` / `Vector2i` / `Mech` | Location/Vector2i отклоняем; Mech откладываем | `src/Core/Data/Vector3D.cs`, `src/Core/Rover/**` | P3 |
| `NetMessageId` / `SendDataId` / `NetMode` | Отклоняем (строковый JSON-контракт) | `src/Core/Network/Net/NetMessages.cs`, `NetSessionMode` | P0 |
| `StorageDeviceManager` | Отклоняем (уже есть, атомарные сейвы) | `src/Core/Data/Save/SaveManager.cs` | P0 |
| `ToStringExtensions` | Отклоняем (нет потребителя; профилирование) | `src/Core/Text/**` (только при доказанной нужде) | P3 |
| `Program` / `crash log` | `Program` отклоняем; crash log откладываем | `src/Gameplay/GodotLogSink.cs`, `src/Core/Diagnostics/**` | P2 |

---

## 3. Что уже есть и дублировать нельзя

| Подсистема | Фактическая реализация | Что закрывает |
|---|---|---|
| Достижения | `src/Core/Rewards/AchievementService.cs`, `RewardsSystem.cs`, `AchievementFileStore.cs`; UI — `src/UI/Gameplay/Achievements.cs`, `AchievementPanel.cs` | `AchievementSystem`, `EarnedAchievements` |
| Меню и пауза | `src/UI/Menus/MainMenu.cs`, `src/Core/UI/MainMenuLayout.cs`, `src/UI/Gameplay/PauseMenuPanel.cs`, `ModalContextModel.cs` | `MenuMode`/`MenuType` |
| Чат | `src/Core/Chat/ChatModel.cs`, `ChatTypes.cs`, `ChatFormatter.cs`, `ChatTextSanitizer.cs`; UI — `HubChatOverlay.cs` | `ChatLine`, `UserString`/`StringChecker` (частично) |
| Питомцы | `src/Core/Pets/PetCatalog.cs`, `PetDefinition.cs`, `PetEnums.cs`; хост — `src/Gameplay/Pets/PetCompanionHost.cs` | `Pet` enum |
| Онбординг | `src/Core/Onboarding/NextStepAdvisor.cs`, `QuickHelpCatalog.cs`, `AssistProfile.cs`, `GameplayHintDirector.cs`; стор — `OnboardingStore.cs` | `Tutorial` |
| Ввод и подсказки | `src/Core/Input/BindingTable.cs`, `PromptFormatter.cs`, `TouchControlsLayout.cs`; UI — `src/UI/Input/Controls.cs`, `GamepadLayouts.cs` | `ControlDesc`, `Slider` (фокус/активация) |
| Сеть и лобби | `src/Core/Network/Net/NetFrameCodec.cs`, `NetMessages.cs`, `RoomHost.cs`, `RoomClient.cs`, `LobbyState.cs`; UI — `NetSession.cs` | `NetPlayer`, `JoinableSession`, `NetMessageId`/`SendDataId`/`NetMode` |
| Сейвы | `src/Core/Data/Save/SaveManager.cs`, `SaveSerializer.cs`, `SaveMigrations.cs`, `SaveBackupManager.cs` | `StorageDeviceManager` |
| Жидкости | `src/Core/Liquids/LiquidGrid3D.cs`, `LiquidFlowSolver.cs`, `LiquidBounds.cs`, `ILiquidWorldSink.cs` | `LiquidBuffer`/`checkingLiquid` |
| Диагностика и лог | `src/Core/Utils/Logging/Log.cs`, `src/Gameplay/GodotLogSink.cs`, `src/Core/Diagnostics/DiagnosticJournal.cs`, `DiagnosticFormatter.cs` | `Program`/crash log (частично) |
| Целостность | `src/Core/Simulation/SnapshotDigest.cs` (SHA-256), `src/Core/ALife/WorldMetaDigest.cs`, `src/Core/Economy/Currencies/CurrencyHash.cs` | `CRC32` |
| Координаты и техника | `src/Core/Data/Vector3D.cs`, `Vector2D.cs`, `src/Core/Seamless/**`, `src/Core/Rover/RoverSystem.cs` | `Location`/`Vector2i`/`Mech` |
| Версии | `src/Core/Versioning/GameVersion.cs` (`SnapshotSchema = darkspace-snapshot-v9`), `NetDefaults.ProtocolVersion` | версии протокола/снимка |

**Правило:** если модуль попадает в эту таблицу, новый тип/сервис не создаётся. Допустимо только
расширение существующего API и тесты, подтверждающие отсутствие регрессий.

---

## 4. Реестр модулей

Формат каждого блока: что это, куда, решение, причина, риски, тесты, фаза.

### 4.1. Прогресс, онбординг и питомцы

#### 4.1.1. `AchievementSystem` / `EarnedAchievements`

| Параметр | Значение |
|---|---|
| Что это | XNA GamerServices-достижения: `SignedInGamer`, `AchievementCollection`, событие `EarnedAchievements`, очки/геймерскор, привязка к профилю Xbox. |
| Куда | `src/Core/Rewards/**` (каталог, счётчики, оценка, JSON), `src/UI/Gameplay/Achievements.cs` и `AchievementPanel.cs` (UI), `AchievementToastOverlay.cs`. |
| Решение | **Адаптируем** концепцию; сам XNA/Xbox API **отклоняем**. |
| Причина | В проекте уже десятки достижений, категории, тиры, косметические награды, файловый стор и тосты. Платформенный API недоступен вне Xbox/Windows и потянул бы лишнюю зависимость. |
| Риски | Второй каталог/счётчик разойдётся с `PlayerStats` и `RewardsSaveState`; импорт старых ID без маппинга; случайное изменение сейва достижений (не снимка). |
| Тесты | `AchievementsTests`, `AchievementsCategoriesTests`, `BlackHoleRamAchievementTests`; при импорте старых ID — новый `LegacyAchievementIdTests`. |
| Фаза | P0 (решение), P1 (только если появится реальный список старых ID). |

#### 4.1.2. `Tutorial`

| Параметр | Значение |
|---|---|
| Что это | Линейный enum туториала (десятки шагов: движение, инвентарь, крафт, дом) с принудительными подсказками и блокировками. |
| Куда | `src/Core/Onboarding/**` (`NextStepAdvisor`, `QuickHelpCatalog`, `OnboardingState`, `AssistProfile`), `src/UI/Onboarding/OnboardingStore.cs`, `src/Gameplay/Station/HubOnboardingCompanion.cs`. |
| Решение | **Адаптируем** как контекстные шаги и каталог подсказок; enum и скриптовый поток не переносим. |
| Причина | Онбординг уже профильный (новичок/стандарт/ветеран), не блокирует игру, живёт в той же сцене и сохраняется в `user://onboarding.json`. Длинный линейный туториал противоречит свободному полёту и бесшовности. |
| Риски | Принудительные модалки/шторки; дублирование с `QuickHelpCatalog` и подсказками HUD; забытые шаги при смене контекста; раздувание сейва. |
| Тесты | `OnboardingTests`; новые — на идемпотентность шагов, отсутствие блокировки ввода и сохранение/восстановление. |
| Фаза | P1 (расширение каталога), без нового экрана. |

#### 4.1.3. `Pet` (enum)

| Параметр | Значение |
|---|---|
| Что это | Маленький enum видов питомцев: несколько фиксированных видов плюс служебные `NONE`/`NUM_PETS`. |
| Куда | `src/Core/Pets/PetEnums.cs`, `PetCatalog.cs`, `PetDefinition.cs`; рантайм — `PetRuntime.cs`, `src/Gameplay/Pets/PetCompanionHost.cs`. |
| Решение | **Отклоняем** как отдельную таксономию; при необходимости старых сейвов — только таблица-алиас, не второй enum. |
| Причина | В проекте больше десятка базовых видов, эволюции, архетипы, редкость, источники получения и процедурная внешность. XNA-enum не покрывает ни одного контракта и создаст третий словарь ID. |
| Риски | Дубликаты ID, миграция сейвов, разные названия одного питомца в UI/каталоге, потеря эволюций. |
| Тесты | `CombatPetCatalogTests`, `CombatPetPersistenceTests`, `CombatPetAiTests`; при импорте — `LegacyPetIdTests` (round-trip и отказ неизвестным ID). |
| Фаза | P0 (решение), импорт — только по запросу. |

### 4.2. UI, ввод и форматирование

#### 4.2.1. `Slider` / `ActivatableSlider`

| Параметр | Значение |
|---|---|
| Что это | Самодельные XNA-виджеты ползунка с фокусом, активацией геймпадом и ручной отрисовкой; `ActivatableSlider` добавляет состояние «выбран/редактируется». |
| Куда | Godot `HSlider`/`Range` + `src/UI/Widgets/UiCursorRouter.cs`, `src/Core/UI/PointerInteractionModel.cs`, `CursorPolicy.cs`; настройки — `SettingsPanel.cs`, `VisualEffectsPanel.cs`. |
| Решение | **Отклоняем** порт виджетов; используем Godot-контролы и существующую политику курсора/фокуса. |
| Причина | Двойной виджетный слой даст два источника фокуса, конфликт с мышью/тачем/геймпадом и лишние пиксельные координаты. Godot уже даёт клавиатуру, геймпад и accessibility-хуки. |
| Риски | Фокус-трапы и «залипание» геймпада; мелкие хитбоксы на 640×480; двойной звук слайдера; расхождение с `UiCursorRouter`. |
| Тесты | `AccessibilityLayoutTests`, `AccessibilitySettingsTests`, `TouchControlsLayoutTests`; UI-смоук без движка — по возможности. |
| Фаза | P0 (решение), P2 (только точечные фиксы фокуса). |

#### 4.2.2. `ControlDesc`

| Параметр | Значение |
|---|---|
| Что это | Структура описания подписи контроля: `alignment`, `ushort X`, `ushort Y`, `string text` — экранные координаты для ручной отрисовки подсказок. |
| Куда | `src/Core/Input/PromptFormatter.cs`, `BindingTable.cs`, `TouchControlsLayout.cs`; UI — `src/UI/Input/Controls.cs`, `GamepadLayouts.cs`. |
| Решение | **Адаптируем** идею «подпись + привязка», но без пиксельного struct: форматтер отдаёт текст/глиф, раскладку решает HUD. |
| Причина | Пиксельные X/Y из XNA несовместимы с 640×480, stretch и PS1-сеткой; привязки уже централизованы и поддерживают клавиатуру/геймпад/тач. |
| Риски | Хардкод координат; отсутствие глифов PS/Xbox; рассинхрон подсказки и реальной привязки после ребинда; локализация. |
| Тесты | `FlightControlTests`, `TouchControlsLayoutTests`, `WalkCameraTests` (подсказки), `MenuPanelGlyphTests`; новые — на ребинд и fallback-глифы. |
| Фаза | P2. |

#### 4.2.3. `MenuMode` / `MenuType`

| Параметр | Значение |
|---|---|
| Что это | Enum-машина экранов XNA (`TITLE`, `OPTIONS`, `NETPLAY`, `PAUSE`, `ERROR`, …) и тип меню (`MAIN`/`PAUSE`/`NONE`), переключающие целые экраны. |
| Куда | `src/UI/Menus/MainMenu.cs` и `MainMenu.tscn` (вход в мир), `src/UI/Gameplay/PauseMenuPanel.cs` (оверлей), `src/Core/UI/MainMenuLayout.cs`, `MenuExitPolicy.cs`, `MenuContinueLabel.cs`, `ModalContextModel.cs`. |
| Решение | **Адаптируем** как состояние/оверлеи; enum-машину и подмену сцен не переносим. |
| Причина | Главное меню — единственная точка входа до мира, пауза — оверлей в той же сцене. Новые «экраны-разделители» нарушают `AGENT.md` §3.2 и правило «без загрузок/шторок». |
| Риски | Добавление новой сцены на каждое меню; потеря контекста возврата; двойные модалки; пауза в коопе должна быть согласована с хостом. |
| Тесты | `MainMenuLayoutTests`, `MenuExitPolicyTests`, `MenuContinueLabelTests`, `MenuAudioPresetsTests`, `AccessibilityDeterminismTests`. |
| Фаза | P2 (навигация/оверлеи), без новых сцен. |

#### 4.2.4. `ToStringExtensions`

| Параметр | Значение |
|---|---|
| Что это | Кеш строк для `int`/`short` (`0..255`) и суффиксов стака (`" (N)"`) ради экономии аллокаций в XNA-UI. |
| Куда | Прямого аналога нет; форматирование — `src/Core/Text/**` (`StableStringHash`, `SliceIndex`), UI — invariant-форматтеры. |
| Решение | **Отклоняем** до профилирования; при доказанной проблеме — маленький кеш только в UI-слое. |
| Причина | В C#/Godot строки в горячем HUD-пути не являются измеренным узким местом; кеш `GetHashCode`/культуры опасен для детерминизма и снимков. |
| Риски | Культуро-зависимый вывод (запятая/точка), лишняя память, расхождение UI и digest, преждевременная оптимизация. |
| Тесты | Если появится — `InvariantFormatTests` (культура, отрицательные, границы, стаки); сейчас не требуются. |
| Фаза | P3 (только по профилю). |

### 4.3. Текст, безопасность и целостность

#### 4.3.1. `UserString` / `StringChecker`

| Параметр | Значение |
|---|---|
| Что это | Обёртки пользовательского текста и проверки допустимости (имена/чат/UGC) из XNA-эпохи; часто клиентские, с привязкой к платформенным правилам. |
| Куда | `src/Core/Network/Net/NetSupport.cs` (`NetTextSanitizer`), `src/Core/Chat/ChatTextSanitizer.cs`, `ChatInputModel.cs`; сервер — `RoomHost.cs`, клиент — `NetSession.cs`. |
| Решение | **Адаптируем**: оставляем только серверную очистку и UX-предпроверку; XNA-обёртки **отклоняем**. |
| Причина | Клиентская проверка обходится правкой памяти/трафика. Хост уже повторно очищает имя (24) и чат (200), режет управляющие символы, bidi/zero-width и цензурит корни. |
| Риски | Обход клиентского фильтра; Unicode-гомоглифы и bidi; обрезка UTF-16/эмодзи; PII в логах; ложные срабатывания цензора. |
| Тесты | `TextChatTests`, `HubChatAdapterTests`, `NetRoomHostTests`; новые — на bidi/zero-width, лимиты, идемпотентность и «сервер чистит повторно». |
| Фаза | P1 (server-side hardening). |

#### 4.3.2. `ChatLine`

| Параметр | Значение |
|---|---|
| Что это | Строка чата XNA: текст, цвет/канал, время, иногда разметка и измерение ширины для отрисовки. |
| Куда | `src/Core/Chat/ChatModel.cs`, `ChatTypes.cs`, `ChatFormatter.cs`, `ChatChannelModel.cs`; UI — `src/UI/Gameplay/Hub/HubChatOverlay.cs`. |
| Решение | **Отклоняем** как тип; используем существующую модель сообщений и форматтер. |
| Причина | Модель уже поддерживает каналы, личные сообщения, цензуру, лимиты и историю; рисование — Godot Label/RichTextLabel. Второй `ChatLine` даст два формата истории. |
| Риски | BBCode/rich-text инъекции; переполнение истории; разные правила обрезки; дублирование времени/каналов. |
| Тесты | `TextChatTests`, `ActivityChatTests`, `NpcInteractionChatTests`, `HubChatAdapterTests`. |
| Фаза | P1 (только формат/цензура, без нового типа). |

#### 4.3.3. `CRC32`

| Параметр | Значение |
|---|---|
| Что это | Табличный CRC32 (полином `0xEDB88320`, 8 таблиц, потоковое обновление) для контроля целостности пакетов/файлов; не криптография. |
| Куда | Не переносим; эквивалент целостности — `src/Core/Simulation/SnapshotDigest.cs` (SHA-256), `WorldMetaDigest.cs`, `CurrencyHash.cs`; сейвы — версия + бэкапы в `SaveManager.cs`. |
| Решение | **Отклоняем**. |
| Причина | SHA-256 уже используется для golden/снимков; CRC32 не даёт защиты от подмены и не нужен для JSON-протокола с длиной кадра. Дублирование хешей создаст второй «источник правды». |
| Риски | Ложное чувство безопасности (CRC ≠ MAC); коллизии; endianness/начальное значение; статическая таблица и потоки. |
| Тесты | `SimulationReplayTests` (golden), `WorldMetaDigest`-тесты, `SaveManagerTests`; новых не требуется. |
| Фаза | P0. |

### 4.4. Сеть

#### 4.4.1. `NetPlayer`

| Параметр | Значение |
|---|---|
| Что это | Сетевой игрок XNA `NetworkSession`: удалённый аватар, слот, имя, готовность, позиция/состояние. |
| Куда | `src/Core/Network/Net/LobbyState.cs` (`LobbyPlayerDto`), `NetMessages.cs` (`hub_presence`), `RoomHost.cs`/`RoomClient.cs`; UI — `src/UI/Net/NetSession.cs`, `src/Gameplay/Station/StationHubView.Presence.cs`. |
| Решение | **Отклоняем** отдельный тип; используем `LobbyPlayerDto` + снимок/присутствие. |
| Причина | Уже есть PlayerId/слот/роль/готовность, хост-авторитарные снимки и интерполяция; `RemotePlayerAvatar` — только представление. Второй NetPlayer разойдётся с `Sequence` и ролями. |
| Риски | Клиентская авторитарность; рассинхрон позиции; спам presence; имена без повторной очистки; выход из комнаты. |
| Тесты | `NetRoomHostTests`, `CoopNetFixesTests` (hub presence), `MultiplayerLoopbackIntegrationTests`, `NetworkSnapshotTimelineTests`. |
| Фаза | P0 (решение), P2 (только полировка presence). |

#### 4.4.2. `JoinableSession`

| Параметр | Значение |
|---|---|
| Что это | XNA `NetworkSession` с флагами `Joinable`/приватными слотами, поиском и подключением к онлайн-сессии платформы. |
| Куда | `src/UI/Net/NetSession.cs` (`JoinByCodeAsync`, `JoinDirectAsync`, `RoomCode`), `src/UI/Net/MasterApiClient.cs` (список комнат), `src/Core/Network/Net/RoomHost.cs`/`RoomClient.cs`; relay — `servers/DarkSpace.Servers/**`. |
| Решение | **Адаптируем** семантику «комната открыта/закрыта»; XNA session API **отклоняем**. |
| Причина | В проекте есть код комнаты, прямой адрес, relay и мастер-список; публичный/приватный доступ выражается флагами комнаты, а не платформенной сессией. |
| Риски | NAT/relay-задержки; перебор кодов; утечка хост-токена; отсутствие host migration; закрытый порт; лимит 4 игроков. |
| Тесты | `NetRoomHostTests`, `NetDirectIntegrationTests`, `NetRelayIntegrationTests`, `MultiplayerLoopbackIntegrationTests`, self-test мастер-сервера. |
| Фаза | P2 (только публичный список/приватность, без XNA). |

#### 4.4.3. `NetMessageId` / `SendDataId` / `NetMode`

| Параметр | Значение |
|---|---|
| Что это | Числовые ID пакетов в двух направлениях и режим `LOCAL`/`CLIENT`/`SERVER` из XNA-прототипа. |
| Куда | `src/Core/Network/Net/NetMessages.cs` (строковые `hello`/`welcome`/`lobby`/`snapshot`/`chat`/`hub_presence`/…), `NetMessageType.cs` (верхнеуровневый enum), `NetSessionMode` в `src/UI/Net/NetSession.cs`. |
| Решение | **Отклоняем** числовые ID как контракт; используем замороженные строковые `type` и существующий enum режима. |
| Причина | Wire-контракт уже зафиксирован (`ProtocolVersion = 1`, JSON, неизвестные поля игнорируются). Вставка старых номеров сломает совместимость и реплеи. |
| Риски | Смена `type`/порядка → отказ клиентов; дублирование режимов; проверка ролей в обход `RolePolicy`; рассинхрон снимков. |
| Тесты | `NetMessageCodecTests`, `NetFrameCodecTests`, `NetRoomHostTests`, `NetRolePolicyTests`, `CoopNetFixesTests`. |
| Фаза | P0 (контракт заморожен). |

### 4.5. Мир, координаты и жидкости

#### 4.5.1. `LiquidBuffer` / `checkingLiquid`

| Параметр | Значение |
|---|---|
| Что это | 2D-буфер активных клеток жидкости и флаг «клетку надо проверить»: очередь сканирования, перетоки по 2D-сетке. |
| Куда | `src/Core/Liquids/LiquidGrid3D.cs`, `LiquidFlowSolver.cs`, `LiquidBounds.cs`, `ILiquidWorldSink.cs`; документы — `docs/liquid3d-core.md`, `docs/liquid-flow-3d.md`. |
| Решение | **Отклоняем** 2D-код; модель уже перенесена в 3D-ядро (Phase 0 done), интеграция — **откладываем** до P4. |
| Причина | 3D-ядро уже имеет dirty-set, фиксированный порядок фаз, бюджет 4096 клеток/тик, снимок/восстановление и детерминизм от сида. 2D-очередь несовместима с воксельной поверхностью и стримингом. |
| Риски | Дрейф объёма; границы чанков; стоимость на LowSpec; жидкости и golden (сейчас вне снимка); несохранённые курсоры фаз. |
| Тесты | `LiquidFlow3DTests`, `LiquidFlow3DDocsTests`; будущие — `LiquidSurfaceAdapterTests` (объём, границы, бюджет, детерминизм). |
| Фаза | P0 (ядро готово), P4 (адаптер к `SurfaceWorldView`). |

#### 4.5.2. `Location` / `Vector2i` / `Mech`

| Параметр | Значение |
|---|---|
| Что это | `Location`/`Vector2i` — короткие (`short`) 2D-координаты тайлов; `Mech` — структура `X`, `Y`, `Time` для меха/сущности на сетке. |
| Куда | Координаты — целые индексы в `src/Core/Liquids/LiquidBounds.cs`, метры/`double` в `src/Core/Surface/SurfaceLayout.cs` и `src/Core/Data/Vector3D.cs`; техника — `src/Core/Rover/RoverSystem.cs`; `Godot.Vector2i/Vector3` — только на границе UI/рендера. |
| Решение | **Отклоняем** `Location`/`Vector2i` как типы; `Mech` **Откладываем** до дизайна (ровер/NPC/шагоход) без второго entity-типа. |
| Причина | 16-битные координаты переполняются на больших мирах; Y-вниз и экранные пиксели несовместимы с 3D. В ядре уже есть `double`/`Vector3D`, целые индексы для сеток и floating origin. |
| Риски | Переполнение `short`; путаница Y-up/Y-down; мех как «второй игрок» без команд/сети; сейв-схема и golden. |
| Тесты | `LiquidFlow3DTests` (границы), `RoverPlanetRulesTests`, `RoverPlanetSaveTests`; будущие — `CoordinateConversionTests`, `MechEntityTests` (если дизайн утвердит). |
| Фаза | P2 (координаты), P3 (Mech только после решения). |

### 4.6. Платформа, хранение и сбои

#### 4.6.1. `StorageDeviceManager`

| Параметр | Значение |
|---|---|
| Что это | XNA `StorageDevice`/`StorageContainer`: выбор устройства, асинхронные `OpenContainer`, сохранение/загрузка на платформенном хранилище. |
| Куда | `src/Core/Data/Save/SaveManager.cs` (атомарная запись, бэкапы, откат), `SaveSerializer.cs`, `SaveMigrations.cs`, `SaveBackupManager.cs`; отдельные сторы — `AchievementFileStore.cs`, `SettingsStore.cs`, `PetCompanionHost.cs`. |
| Решение | **Отклоняем** XNA API; используем существующие пути `user://` и атомарные сейвы. |
| Причина | Платформенное хранилище Xbox недоступно; текущая схема уже даёт `.tmp` + `File.Move`, ротацию бэкапов, миграции и восстановление после повреждения. |
| Риски | Частичная запись при сбое; потеря бэкапов; path traversal; отсутствие облачной синхронизации; конкурентная запись из UI/дебаунса. |
| Тесты | `SaveManagerTests`, `SaveSlotsTests`, `SaveSerializerTests`, `DisastersSaveTests`, `SandboxSaveIsolationTests`. |
| Фаза | P0 (решение), P2 (только hardening/аудит путей). |

#### 4.6.2. `Program` / crash log

| Параметр | Значение |
|---|---|
| Что это | Точка входа XNA (`Program.Main`, WinForms-цикл) и обработчик падений с записью лога/диалогом. |
| Куда | Вход — `project.godot` (`run/main_scene = res://src/UI/Menus/MainMenu.tscn`), лог — `src/Core/Utils/Logging/Log.cs` + `src/Gameplay/GodotLogSink.cs`; события/ошибки — `src/Core/Diagnostics/DiagnosticJournal.cs`, `DiagnosticFormatter.cs`. |
| Решение | **Отклоняем** `Program`; crash log **Откладываем** до отдельного дизайна (хук необработанных исключений Godot + санитизация). |
| Причина | В Godot нет пользовательского `Main`; лог уже идёт в Godot-консоль/файл, диагностический журнал пишет `user://diagnostics-*.txt`. Ловить исключения движка вслепую и писать синхронно в главном потоке нельзя. |
| Риски | Проглатывание исключений; PII/пути в логах; рост файла; блокирующий I/O; дублирование Godot-логов; crash-хук не видит нативные падения. |
| Тесты | `DiagnosticJournalTests`, `DiagnosticJournalJsonTests`, `DiagnosticFormatterTests`, `DiagnosticsReportTests`; будущие — `CrashLogSanitizerTests`. |
| Фаза | P2 (только при реальной потребности в crash-дампе). |

---

## 5. 2D → 3D: координаты и жидкости

### 5.1. Правила конверсии

| XNA / 2D-прототип | Dark Space (3D) | Правило |
|---|---|---|
| `short X, Y` тайла | `int` индексы клеток/чанков, `double` метры | 16-битные координаты не тащим: на больших мирах переполнение. |
| Экранные пиксели | Метры/AU через `SeamlessUnits` | В симуляции нет пикселей; масштаб задаётся один раз. |
| Y вниз (экран) | Y вверх, «вперёд» −Z (Godot) | Явная конверсия на входе; обратно — только в рендере. |
| Центр экрана = мир | Floating origin (`src/Core/Seamless/**`) | Абсолютные координаты — в ядре, локальные — в рендере. |
| `dt` кадра | Фиксированный тик 1/60 (`SimTime`) | Никакой зависимости от FPS и `DateTime.Now`. |
| `Vector2i` как тип | `int`-пара в ядре, `Godot.Vector2i` на границе UI | Не протаскивать Godot-типы в `src/Core`. |
| `Mech { X, Y, Time }` | Пока нет сущности; ровер/NPC/шагоход — отдельный дизайн | Не вводить параллельный entity-тип до утверждения геймплея. |

### 5.2. Жидкости: что заменяет `LiquidBuffer`

1. **Сетка 3D, а не 2D-буфер.** `LiquidGrid3D` хранит `LiquidCell` (X/Z — горизонталь, Y — вверх),
   ревизию и dirty-set; `LiquidBounds` задаёт регион/чанк, а не экран.
2. **Фиксированный порядок фаз.** Вниз → вверх → в стороны → источники → старение; соседи обходятся
   по фиксированному кругу. Это заменяет «очередь проверки» `checkingLiquid`.
3. **Бюджет LowSpec.** Только грязные клетки, `CellBudgetPerTick` (4096), курсоры фаз; кадр не блокируется.
4. **Стриминг.** `LiquidBounds` + `ILiquidWorldSink.VisitRegion` позволяют перестраивать только
   затронутые чанки; при выгрузке региона сетка снимается.
5. **Сохранение.** Сейчас жидкость **не входит** в `darkspace-snapshot-v9`. Интеграция должна либо
   остаться вне digest, либо получить отдельные аддитивные поля и осознанный пересмотр версии снимка
   (решение оркестратора, не этого документа).
6. **Запрещено:** покадровый 2D-автомат, частицы как авторитарное состояние, полный проход сетки
   каждый кадр, жидкости «для красоты» в космосе.

### 5.3. Приёмка жидкости (Phase 4)

- Объём до/после шага совпадает в явном допуске (кроме реакций-стоков).
- Один сид + одинаковые правки мира → одинаковый снимок сетки.
- Нет `NaN`/`Inf` при `dt = 0`, максимальном `dt`, пустой сетке.
- На LowSpec шаг укладывается в бюджет; дальние чанки заморожены.
- Границы чанков не «текут» без явного переноса; меш перестраивается только в `ChangedBounds`.

---

## 6. Безопасность: `UserString`, модерация и платформенные API

### 6.1. Жёсткие правила

- **Модерация — только на сервере.** `RoomHost` повторно очищает имя и чат, даже если клиент уже
  почистил. Клиентская проверка — UX, а не защита.
- **Лимиты:** имя — `NetDefaults.MaxNameLength = 24`, чат — `MaxChatLength = 200`; управляющие
  символы, переводы строк, bidi/zero-width вырезаются/схлопываются.
- **Никакого доверия клиенту:** чат, имена, presence и команды проверяются на хосте; роли — через
  `RolePolicy` (deny-by-default).
- **Логи без PII:** не писать сырые имена/текст/токены; диагностика маскирует секреты
  (`src/Core/Diagnostics/DiagnosticMasking.cs`).
- **Xbox/XNA API не тащим:** `GamerServices`, `SignedInGamer`, `AchievementCollection`,
  `NetworkSession`, `StorageDevice`, XNA Content Pipeline/XACT несовместимы с Godot и внешним
  server-authoritative контуром. Используем собственные достижения, комнаты, `user://` и процедурный
  контент.

### 6.2. Конвейер текста

| Шаг | Где | Что делает |
|---|---|---|
| Ввод | `ChatInputModel.cs` | Обрезка, запрет пустого, UX-подсказка |
| Клиентская очистка | `ChatTextSanitizer.cs` | Управляющие/bidi/zero-width, лимит, цензура |
| Отправка | `NetSession.cs` | `NetTextSanitizer.SanitizeChat`, затем `Censor` |
| Серверная повторная очистка | `RoomHost.cs` | Те же лимиты + `Censor`; отказ/обрезка |
| Раздача | `NetMessages.Chat` | Только очищенный текст; без BBCode-инъекций |
| Отображение | `ChatModel.cs`, `ChatFormatter.cs` | Экранирование/plain-text, каналы, история |

### 6.3. Что нельзя переносить в клиент

| Нельзя | Почему |
|---|---|
| Платформенные правила Xbox/UGC | Нет API; ложное чувство защиты; зависимость от закрытого SDK. |
| Списки запрещённых слов как единственная защита | Обходится клиентом; сервер обязан повторять. |
| Сырой пользовательский текст в логах/сейвах | PII, инъекции, раздувание файлов. |
| `NetworkSession`/`StorageDevice` обёртки | Дублируют комнаты и сейвы, ломают детерминизм и пути `user://`. |
| Клиентские «админ-флаги» | Обходятся правкой памяти/трафика. |

### 6.4. Тесты безопасности

`TextChatTests`, `HubChatAdapterTests`, `NetRoomHostTests`, `NetRolePolicyTests`, `CoopNetFixesTests`;
новые (при доработке) — bidi/zero-width, гомоглифы, двойная очистка, лимиты UTF-8, отсутствие
сырых имён в логе.

---

## 7. Как это ложится в бесшовный мир

| Модуль | Якоря/LOD/стриминг | Детерминизм | Сеть |
|---|---|---|---|
| `AchievementSystem`/`EarnedAchievements` | Не влияет на мир | Счётчики из событий/снимка | Хост/локально, без платформы |
| `Tutorial` | Подсказки в той же сцене, без шторок | Шаги от состояния, не от кадров | Не синхронизируется |
| `Pet` | Питомец — сущность мира у игрока | `PetRuntime` от тика/сида | Хост авторитарен |
| `Slider`/`ActivatableSlider` | Только UI-оверлей | — | — |
| `MenuMode`/`MenuType` | Меню — вход до мира, пауза — оверлей | — | Пауза согласуется с хостом |
| `NetPlayer`/`JoinableSession` | Присутствие привязано к якорю/комнате | Снимок из тика | 20 Гц, `ProtocolVersion = 1` |
| `LiquidBuffer`/`checkingLiquid` | Локальная сетка чанка, LOD-заморозка | Фиксированный шаг, dirty-set | Хост считает, клиент рисует |
| `Location`/`Vector2i`/`Mech` | Целые индексы + floating origin | Без `short` и пикселей | Позиции из снимка |
| `ControlDesc` | HUD-подсказки, без мировых объектов | — | — |
| `StorageDeviceManager` | Сейвы вне мира, без загрузочных сцен | JSON + версии + бэкапы | Не синхронизируется |
| `Program`/crash log | Вне мира, после сбоя | — | — |

Ни один модуль не требует новой сцены, загрузочного экрана, телепорта или кат-сцены. Всё, что
претендует на «переход», оформляется как непрерывное состояние в общей сцене (`AGENT.md` §3.2).
Главное меню — единственная точка входа **до** мира; пауза, настройки, достижения, чат и подсказки —
оверлеи поверх той же сцены, а не отдельные уровни.

---

## 8. Детерминизм и golden

1. **Запреты в игровой логике:** `System.Random`, `DateTime.Now/UtcNow`, `Guid.NewGuid`,
   `string.GetHashCode`, `Environment.TickCount`, порядок `Dictionary`/`HashSet` как источник
   поведения. Только `DeterministicRandom`, `SeedHelper`, явные счётчики тиков.
2. **Строки и ключи:** `StringComparer.Ordinal`; при сохранении/хешировании — сортировка по ordinal;
   никакой зависимости от культуры (`ToLowerInvariant`, `CultureInfo.InvariantCulture`).
3. **Время:** игровые переходы/анимации — по `SimTime`, а не по кадровому `Tween`; `Tween` — только
   визуал.
4. **Целостность:** SHA-256 (`SnapshotDigest`, `WorldMetaDigest`, `CurrencyHash`); CRC32 не добавляем.
5. **Golden — стоп-кран:** `darkspace-snapshot-v9` и хеш
   `7dcd98483024acca53c1909444a0bf5726ab80e889b3599d93ba8b4f6b66a8ee` не меняются. Любой модуль,
   задевающий `WorldSimulation`/`SimulationSnapshot`, сначала доказывает, что digest не изменился,
   либо получает отдельное решение о v10 (пересмотр golden, `MEMORY.md`, `docs/simulation-replay.md` —
   оркестратор).
6. **Новые тесты детерминизма:** двойной прогон с одним сидом, сравнение канонического JSON/хеша;
   запрет `GetHashCode` в путях сохранения/дампа.

---

## 9. Фазы

| Фаза | Что делаем | Что не делаем | Выход |
|---|---|---|---|
| **P0** | Эта карта, фиксация «не дублировать», стоп-правила golden/протокола, doc-guard тест | Не пишем порты XNA-модулей | Единый источник решений |
| **P1** | Server-side модерация имён/чата, расширение онбординга, формат чата | Клиентская «защита», Xbox/UGC API, принудительный туториал | Тесты очистки, нет обхода клиентом |
| **P2** | Публичность/приватность комнат, hardening сейвов, crash-хук (если нужен), подсказки ввода, оверлеи меню | Новые сцены/загрузки, второй сетевой контракт, XNA Storage/Network | Нет регрессий сети/сейвов |
| **P3** | Дизайн `Mech` (ровер/NPC/шагоход), при доказанной нужде — кеш форматирования | Параллельный entity-тип, преждевременный кеш | Решение по Mech + профиль |
| **P4** | Адаптер жидкости к `SurfaceWorldView`, стриминг/LOD, сохранение жидкости | 2D-автомат, жидкость в golden без ревью | Тесты объёма/границ/детерминизма |

Зависимости: P1 не блокирует P2–P4 технически, но идёт первой как риск. P4 требует P2 (чанки/ключи)
и P3 (представление поверхности). P0 обязателен для всех.

---

## 10. План тестов

| Фаза | Файл (новый/существующий) | Что проверяет |
|---|---|---|
| P0 | `tests/UnitTests/XnaPrototypeMappingDocTests.cs` (новый) | Полнота карты, словарь решений, guard'ы golden/безопасности/бесшовности, существование путей |
| P0 | `SimulationReplayTests` | Golden v9 не изменился |
| P1 | `TextChatTests`, `HubChatAdapterTests`, `NetRoomHostTests` | Санитизация, лимиты, серверная повторная очистка |
| P1 | `OnboardingTests` | Шаги, идемпотентность, отсутствие блокировки |
| P2 | `NetRoomHostTests`, `NetDirectIntegrationTests`, `NetRelayIntegrationTests` | Комнаты, join, роли, версия протокола |
| P2 | `SaveManagerTests`, `SaveSlotsTests`, `SaveSerializerTests` | Атомарность, бэкапы, миграции, повреждения |
| P2 | `DiagnosticJournalTests`, `DiagnosticFormatterTests` | Лог/журнал без секретов |
| P3 | `RoverPlanetRulesTests`, `RoverPlanetSaveTests`; будущий `MechEntityTests` | Мех/ровер и координаты (если утверждено) |
| P4 | `LiquidFlow3DTests`, `LiquidFlow3DDocsTests`; будущий `LiquidSurfaceAdapterTests` | Объём, границы, бюджет, детерминизм |
| Регресс | `AchievementsTests`, `CombatPetCatalogTests`, `CombatPetPersistenceTests` | Нет дублей достижений/питомцев |

Правило: любой баг переноса сначала получает падающий тест; тесты не поднимают движок (кроме
smoke/интеграционных). В этой фазе код игры не меняется, поэтому добавляется только doc-guard тест.

---

## 11. Ограничения и открытые вопросы

1. **Нет исходников DarkSpaceXna в worktree** — карта основана на именах/типовых контрактах; при
   появлении кода нужна ревизия: точные поля, формат, использование времени/случайности.
2. **`Mech` неоднозначен** — ровер, шагоход, NPC или боевая единица? От ответа зависит, нужен ли
   новый entity-контракт или достаточно `RoverSystem`.
3. **`UserString`/`StringChecker`** могли быть платформенными UGC-обёртками; если в них есть
   нетривиальные правила (например, Xbox-политики), переносим только идею, не строки.
4. **Crash log** требует хука необработанных исключений Godot; без дизайна санитизации и лимита
   размера его нельзя включать в главный поток.
5. **Облачные сейвы** не планируются: текущий контур — `user://` + бэкапы; XNA Storage Device
   не является заменой.
6. **LowSpec** — все новые подсистемы обязаны иметь дешёвый/выключенный режим; 640×480 и PS1-эстетика
   не меняются.
7. **`docs/README.md`** сознательно не обновлялся — ссылку на этот файл добавит оркестратор.

---

## 12. Ссылки

- [`architecture.md`](architecture.md) — слои, поток данных, golden.
- [`simulation-replay.md`](simulation-replay.md) — формат `darkspace-snapshot-v9` и golden.
- [`multiplayer-core-net.md`](multiplayer-core-net.md) — wire-контракт комнаты, роли, реджекты.
- [`seamless-world-architecture.md`](seamless-world-architecture.md) — якоря, LOD, стриминг, бюджеты.
- [`world-quality-settings.md`](world-quality-settings.md) — LowSpec и профили качества.
- [`ui-overlay-layers.md`](ui-overlay-layers.md) — слои UI без новых сцен.
- [`liquid3d-core.md`](liquid3d-core.md) — 3D-ядро жидкости.
- [`liquid-flow-3d.md`](liquid-flow-3d.md) — перенос 2D-прототипа в 3D.
- [`text-chat.md`](text-chat.md) — чат, каналы, санитизация.
- [`achievements.md`](achievements.md) — достижения и их хуки.
- [`combat-pets-phase0.md`](combat-pets-phase0.md) — питомцы.
- [`controls.md`](controls.md) — управление и подсказки.
- [`guide-update-2026-12.md`](guide-update-2026-12.md) — гайд/онбординг.
- [`references.md`](references.md) — фиксация источников при фактическом переносе кода.
