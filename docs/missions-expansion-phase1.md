# Dark Space — расширенная система заданий, активностей и личных поручений NPC: Phase 1

> Движок: **Godot 4.7.1 .NET**, C# 12, `net8.0`, PS1 640×480, детерминированное ядро `DarkSpace.Core`.
> Новый слой `DarkSpace.Core.Quests` работает **отдельно** от существующих контрактов «Смены»
> (`src/Core/Simulation/Missions/**`): снимок симуляции, digest и golden-тесты не изменены.

## 1. Что сделано

- **Чистое ядро `src/Core/Quests/**`**:
  - `QuestEnums.cs` — категории и 20 типов заданий/активностей, статусы, типы целей, локации,
    культуры, веры, темы личных поручений, повторяемость, риск, сезоны.
  - `QuestModels.cs` — `QuestDefinition`, `QuestObjectiveDefinition`, `QuestChoiceDefinition`,
    `QuestRequirement`, `QuestContext`, `QuestReward`, `QuestPenalty`, `QuestConsequence`,
    `QuestMarker`, `QuestHooks`, `QuestOffer`; лимиты `QuestLimits`, форматирование `QuestText`.
  - `QuestCatalog.cs` — каталог из 40 определений: сюжет, побочные, личное поручение, фракции,
    религия/паломничество, расследования, разведка, доставка/курьер, эскорт, охота, спасение,
    ремонт/утилизация, дипломатия, крафт, кулинария/напитки, торговля, археология, исследование/
    фотоохота, гонки/спидран, сезонные/динамические активности.
  - `QuestChains.cs` — `QuestChainDefinition`, `QuestChapterDefinition`, `QuestChainBranch`,
    `QuestChainState`; стартовая сюжетная кампания «Эхо Архитектора» (4 главы, ветвления в главах
    «Приход к Разрыву», «Тёмный Разрыв», «Свет за Разрывом») и побочная цепочка «Долги станции».
  - `QuestSeeds.cs` — stateless-сиды (`Root/For/Mix/Pack`) по `(worldSeed, purpose, key, epoch, index)`.
  - `QuestGenerator.cs` — детерминированная генерация предложений и активностей.
  - `PersonalQuest.cs` — `PersonalQuestRequest`/`PersonalQuestGenerator`: личные поручения жителей.
  - `QuestState.cs` — `QuestEntry`, `QuestLog`, `QuestObjectiveProgress`, `QuestRewardApplication`,
    `QuestResult`, `QuestWaypoint`.
  - `QuestService.cs` — `Offer/Accept/Decline/Defer/Advance/AdvanceKind/Complete/Fail/Abandon/
    Track/Favorite/Tick/ReturnToNpc/StartChain/ChooseChapterBranch/GetWaypoint/GetTrackedWaypoints`,
    экспорт/импорт сейва, интеграция с песочницей.
  - `QuestSaveState.cs` — JSON schema 1 (`ToJson/FromJson/TryFromJson/Clamped/Normalize`).
- **UI/адаптер**:
  - `src/UI/Gameplay/Quests/QuestJournalPanel.cs` — PS1-журнал заданий 640×480.
  - `src/UI/Gameplay/Quests/PersonalQuestOfferPanel.cs` — панель предложения личного поручения NPC.
  - `src/UI/Gameplay/Quests/QuestDialogAdapter.cs` — не-Godot адаптер диалога/выдачи/возврата.
- **Тесты**: 100 тестовых случаев в `tests/UnitTests/Quest*Tests.cs` (каталог, генерация,
  личные поручения, сервис, цепочки/песочница, JSON/схема, запрещённые API и неизменность
  контрактов «Смены»).
- **Документ**: этот файл.

## 2. Типы заданий и активностей

| Категория `QuestKind` | Назначение | Примеры типов `QuestType` |
|---|---|---|
| `Story` | сюжетные главы/цепочки | `Story` |
| `Side` | побочные задания и фракционные/религиозные цепочки | `Side`, `Faction`, `Religion`, `Investigation`, `Rescue`, `Repair`, `Diplomacy`, `Archaeology` |
| `Personal` | личные поручения конкретного NPC/жителя | `PersonalNpc` |
| `Activity` | повторяемые контракты-деятельности | `Survey`, `Delivery`, `Escort`, `Bounty`, `Craft`, `Cooking`, `Trade`, `Exploration`, `Race` |
| `Seasonal` | сезонные/динамические события | `Seasonal` |

У каждого определения есть:

- `Id`, `Title`, `Summary`, `Description`, `Lore` (лор-крючки в духе Архитектора/Прихода/
  Тёмного Разрыва, без спойлеров и реальных брендов);
- `Type`, `Kind`, `Difficulty` (0..100), `RecommendedLevel`, `Risk` (`None..Extreme`);
- `Requirements` (`QuestRequirement`): `MinLevel`, `MinReputation`, `Faction` (nullable),
  `Culture`, `Faith`, `RaceIndex` (−1 — любая), `Archetype`, `Trait` + `MinTraitValue`/`MaxTraitValue`,
  `MinRelationship`, `RequiredFlag`/`ForbiddenFlag`, `LocationKind`;
- `Objectives` (`Visit/Dock/Land/Scan/Collect/Deliver/Talk/Return/Defend/Escort/Build/Cook/Brew/
  Photo/Race/TimeTrial/Investigate/Choice/Rescue/Bounty`), опциональные цели, счётчики, таймеры целей;
- `Rewards` (`QuestReward`): кредиты, предметы-данные, репутация фракций, отношение NPC, подарок,
  достижение, титул, разблокировка;
- `Penalty` (`QuestPenalty`): кредиты, репутация, отношение, розыск, описание риска;
- `Choices` (`QuestChoiceDefinition` + `QuestConsequence`): подпись, описание, требуемый флаг,
  ветка, последствия (кредиты/репутация/отношение/религия/СМИ/дневник/флаг/разблокировка/ачивка/
  титул/следующее задание);
- `Repeat` (`Unique/Repeatable/Seasonal`), `RepeatCooldownSeconds`, `DeadlineSeconds`,
  `FailOnTimeout`, `Culture`, `Faith`, `RaceIndex`, `IssuerNpcId/Name/Location`, `Theme`, `IsRare`,
  `ReturnToNpc`, `ChainId/ChapterIndex`, `Marker`, `Hooks`, реплики `Intro/Accept/Decline/Return/Thank`, `Tags`.

`QuestCatalog.Validate()` проверяет уникальность id, наличие целей/выборов, покрытие всех типов и
ссылки глав цепочек на существующие задания/главы.

## 3. Детерминизм, сиды и условия генерации

- **Запрещённые API не используются**: нет `DateTime.Now/UtcNow`, `System.Random`, `Guid`,
  `GetHashCode`, `Godot`, `Console.WriteLine`, `Thread.Sleep`, `Stopwatch`, `Environment.TickCount`;
  проверяется тестом `QuestForbiddenApiTests`.
- **Иерархия сидов**: `QuestSeeds.Root(worldSeed, ContentVersion)` → `For(root, purpose, key, epoch, slot)`.
  `key` включает `(siteSeed, npcSeed, raceIndex, faction, culture, faith)`; `epoch` — уровень,
  репутацию, сезон (для личных — настроение, интенсивность, отношение, стадию); `slot` — номер слота.
- **Изоляция слотов**: каждый слот считает свой сид, поэтому генерация слота `k` не зависит от
  количества запрошенных слотов и от соседних предложений.
- **Генерация предложений** (`QuestGenerator.GenerateOffers(request, count)`):
  фильтрует каталог по `Requirements.IsSatisfiedBy(context)`, исключает `Story`/`PersonalNpc` и уже
  выполненные уникальные задания, выбирает тип изолированным сидом, затем определение внутри типа.
  `GenerateActivity` выбирает `Activity`/сезонные определения с учётом сезона и тегов
  (`spring/summer/autumn/winter`); `GenerateStoryOffer` выдаёт задание текущей главы цепочки.
- **Подстановка текста**: `QuestText.Format` заменяет `{player}`, `{site}`, `{npc}`, `{race}`,
  `{faction}`, `{culture}`, `{faith}`. Валюта/локализация не влияют на результат.
- **Якорь/метка**: каждое выданное предложение получает детерминированные локальные координаты
  (`LocalX/LocalY/LocalZ` из сида `Anchor`), `AnchorKey`, `StreamRadiusMeters` — данные для
  waypoint/стриминга в бесшовном мире.

## 4. Личные поручения NPC/жителей

- `PersonalQuestRequest` описывает NPC: `WorldSeed`, `NpcSeed`, `NpcId`, `NpcName`, `Archetype`,
  `Settlement`, `Faction`, `Culture`, `Faith`, `RaceIndex/RaceName`, `Location*`, `Mood/MoodIntensity`,
  `Traits`, `Level`, `Reputation`, `Relationship`, `Slot`, `SimTime`, `ThemeOverride`, `CompletedIds`, `Flags`.
- `PersonalQuestRequest.FromProfile(worldSeed, profile, ...)` принимает существующий `NpcProfile`
  (модуль `DarkSpace.Core.Npc`); культура/вера/тип локации выводятся детерминированно:
  `PersonalQuestGenerator.CultureFor/FaithFor/SiteKindFor`.
- **14 тем** `PersonalQuestTheme`: `MissingPerson`, `Debt`, `Dream`, `Grudge`, `Gift`, `Romance`,
  `Faith`, `Family`, `Repair`, `Recipe`, `Rumor`, `Rescue`, `Homesick`, `Rivalry`.
  Выбор темы — взвешенный детерминированный бросок по чертам, архетипу, культуре, вере,
  настроению, отношению и репутации; `ThemeOverride` доступен для сюжетных/тестовых случаев.
  Романтика недоступна при отношении < 300; высокое доверие открывает романтические и редкие
  (`IsRare`) поручения.
- **Структура**: обязательная основная цель, опциональная вторая, обязательная цель `Return`
  «Вернуться к NPC с отчётом»; `ReturnToNpc = true`; заказчик (`IssuerNpcId/Name/Race`), локация,
  тема, реплики `Intro/Accept/Decline/Return/Thank`, награды (кредиты, отношение, подарок, предмет,
  репутация, редкие — ачивка/титул), риск/дедлайн/штраф, хуки `MarkovTag/MarkovEmotion/TtsText/
  DiaryEntry/MediaHeadline/AchievementId`.
- **Жизненный цикл**: `Offer → Accept → Advance* → ReadyToReturn → ReturnToNpc → Completed`;
  отказ — `Decline` (реплика отказа), повторное предложение — новый слот/стадия, продолжение —
  `PersonalQuestGenerator.GenerateFollowUp(request, previousTheme, stage)` (редкий следующий шаг
  с повышенной наградой и тегом `personal-chain`).
- **Привязка к миру**: `Requirements` содержат фракцию/культуру/веру/расу NPC; принятие проверяет
  контекст игрока (если он передан) и снимает проверку только при `SandboxFeature.AnyMission`.

## 5. Сюжетка, главы и активности

- `QuestChainCatalog.StoryCampaign` — «Эхо Архитектора»:
  1. `ark-echo-1` «Эхо Архитектора» — `story-echo-signal` (расследование/сканирование руин);
  2. `ark-echo-2` «Приход к Разрыву» — `story-pilgrim-road` (доставка реликвии; выбор `help`/`keep`
     с флагами `ark-helped`/`ark-kept`, репутацией Прихода, СМИ, дневником);
  3. `ark-echo-3` «Тёмный Разрыв» — `story-dark-rift` (сканирование, оборона, опциональный эскорт;
     выбор `seal`/`study`);
  4. `ark-echo-4` «Свет за Разрывом» — `story-beyond-rift` (переговоры/выбор `dawn`/`silence`,
     финальные достижения, завершение цепочки и награда `CompletionReward`).
- `QuestChainCatalog.SideChain` — «Долги станции» (`side-lost-cargo` → `side-old-debt`).
- **Активности**: повторяемые `survey-rim-anomaly`, `delivery-medical-run`, `delivery-courier-loop`,
  `bounty-rust-pack`, `repair-relay-tower`, `craft-reactor-coil`, `cooking-market-stew`,
  `cooking-spiced-brew`, `trade-grain-contract`, `exploration-photo-grove`, `race-canyon-circuit`,
  `race-courier-sprint`; сезонные `seasonal-harvest-festival` (осень), `seasonal-meteor-shower`
  (лето), `seasonal-storm-watch` (зима). Провал/просрочка, кулдаун повтора и повторное предложение —
  через `QuestDefinition.Repeat/RepeatCooldownSeconds/DeadlineSeconds/FailOnTimeout`.

## 6. Журнал, состояние, ветвления, награды и провалы

- `QuestLog`: `Entries` (Offered/Active/ReadyToReturn/Completed/Failed/Expired/Abandoned/Declined/
  Deferred), `Chains`, `SimTime`, `WorldSeed`, `SandboxIsolated`, `TotalCompleted/TotalFailed`,
  `Query(status?, kind?, type?, query?)`, лимиты `MaxEntries=128`, `MaxActive=16`, `MaxTracked=3`.
- `QuestService`:
  - `Offer` — добавляет предложение, отклоняет дубликаты, завершённые уникальные и повтор на кулдауне;
  - `Accept` — проверяет статус, требования (если передан контекст), лимит активных, ставит дедлайн;
  - `Decline`/`Defer` — отказ/отложение без потери прогресса и дедлайна;
  - `Advance`/`AdvanceKind` — прогресс по id цели или типу/targetId; завершение всех обязательных
    целей переводит в `ReadyToReturn` (цель `Choice` не блокирует готовность);
  - `Complete` — выбор (`choiceId`, при отсутствии — первый доступный), применение награды и
    последствий, продвижение главы/цепочки, `NextQuestId`, флаги/СМИ/дневник/ачивки как данные;
  - `ReturnToNpc` — проверяет привязку к NPC/готовность, завершает и возвращает реплику благодарности;
  - `Fail`/`Abandon`/`Tick` — штрафы/провал/просрочка (включая `FailOnTimeout=false` → `Expired`);
  - `Track`/`Favorite` — отслеживание (лимит) и избранное;
  - `StartChain`/`ChooseChapterBranch` — старт цепочки и явный выбор ветки;
  - `GetWaypoint`/`GetTrackedWaypoints` — метка текущей цели (`ObjectiveId`, `TargetId`, якорь,
    координаты, радиус стриминга) для HUD/карты.
- **Песочница**: при `SandboxConfig.IsEnabled` журнал получает `SandboxIsolated = true`; кредиты,
  предметы, репутация, отношение, религия, розыск, подарки, ачивки, титулы и разблокировки не
  начисляются (`QuestRewardApplication.SuppressedBySandbox = true`), но прогресс/выборы/флаги/
  переходы цепочек и текстовые данные сессии сохраняются. `SandboxFeature.AnyMission` снимает
  проверку требований при принятии.

## 7. JSON-сохранение (schema 1)

`QuestSaveState`:

- поля: `schemaVersion` (1), `contentVersion`, `worldSeed`, `simTime`, `sandboxIsolated`,
  `totalCompleted`, `totalFailed`, `entries`, `chains`;
- `ToJson()`/`ToJson(state)` — camelCase, строковые перечисления (`JsonStringEnumConverter`),
  индентация, комментарии/висячие запятые при чтении;
- `FromJson(json)` — строгое чтение, `InvalidDataException` на пустой/битый JSON и чужую версию схемы;
- `TryFromJson(json, out state)` — без исключений;
- `Clamped()` — нормализованная копия без мутации исходника; `Normalize()` — чинит null-коллекции,
  неизвестные перечисления, отрицательные/NaN-таймеры, дубликаты `InstanceId`, пустые определения,
  заполняет недостающий прогресс из определения, синхронизирует `Completed`, ограничивает размеры
  (128 записей, 32 цепочки, 16 активных, 3 отслеживаемых).
- `QuestService.ExportSaveState()/ImportSaveState(state)/FromJson(worldSeed, json, sandbox)`.

Схема не входит в `SaveGame`/`SimulationSnapshot` и версионируется отдельно; подключение к общему
слоту сохранения — задача следующей фазы (см. §11).

## 8. UI и управление

### 8.1. `QuestJournalPanel` (`src/UI/Gameplay/Quests/QuestJournalPanel.cs`)

- PS1 640×480, `Control`, `IUiHandTarget`, `Controls`, `AudioDirector.PlayUi`, без внешних ассетов.
- Вкладки: **СЮЖЕТ / ПОБОЧНЫЕ / ЛИЧНЫЕ / АКТИВНОСТИ / ЗАВЕРШЁННЫЕ**. В первых четырёх —
  открытые задания соответствующей категории, в «Завершённых» — `Completed/Failed/Abandoned/Expired/Declined`.
- Слева прокручиваемый список (5 видимых строк): тип, заголовок, заказчик/место, статус, остаток
  срока, маркеры `◆` (отслеживается) и `★` (избранное).
- Справа карточка: тип/заголовок, статус, сложность, риск, заказчик (имя/раса/локация), реплика
  NPC, описание, цели с прогрессом (`✓`/`•`/`◇`, `текущее/требуется`), награда, штраф, остаток срока,
  выборы при сдаче (`1–4`), итог/причина провала, строка метки (якорь/координаты/радиус стриминга).
- Кнопки: **Принять**, **Отслеживать/Не следить**, **Вернуться к NPC**, **Отказаться**
  (отказ требует двух нажатий подряд; сброс при смене строки/вкладки).
- API: `Open(QuestLog, simTime, notice)`, `Refresh(QuestLog, simTime)`, `Close()`,
  `ChangeTab(delta)`, `SelectRow(index)`, `MoveSelection(delta)`, `Confirm()`, `SelectChoice(i)`,
  `ToggleTrack()`, `RequestReturn()`, `RequestAbandon()`, `HandleAction(InputAction)`,
  `HandleKey(Key)`, `SetNotice(text, warning)`, `IsHandTarget(pos)`.
- События: `AcceptRequested(entry)`, `TrackRequested(entry)`, `AbandonRequested(entry)`,
  `ReturnToNpcRequested(entry, choiceId)`, `Closed`. Панель не мутирует сервис: хост вызывает
  `QuestService`, затем `Refresh`.
- Управление: `W/S`/`↑/↓` — выбор; `A/D`, `Q/E`, `LB/RB`, `UiLeft/UiRight/UiTabPrev/UiTabNext` —
  вкладки; `Enter/Space/E` (`UiConfirm`/`UiInteract`) — основное действие; `T` — отслеживать;
  `R` — вернуться к NPC; `X/Delete` — отказаться (два нажатия); `1–4` — выбор при сдаче;
  `Esc`/ПКМ/долгий тап — закрыть; мышь — наведение/клик/колесо; тач — тап/долгий тап.
  Пока панель открыта, ввод перехватывается в `_Input`.

### 8.2. `PersonalQuestOfferPanel` и `QuestDialogAdapter`

- `PersonalQuestOfferPanel` — PS1-панель предложения личного поручения: имя/профессия/раса/
  локация NPC, тема, просьба, описание, цели, награда, отношение, риск/штраф, предпросмотр
  возврата, кнопки **ПРИНЯТЬ / ОТКАЗАТЬСЯ**. События `Accepted(offer)`, `Declined(offer)`,
  `Closed`; API `Open(offer, relationLabel?, rewardSummary?)`, `Accept()`, `Decline()`, `Close()`,
  `SelectOption(i)`, `Confirm()`, `HandleAction`, `HandleKey`, `IsHandTarget`.
  Управление: `W/S/←/→` — выбор, `Enter/Space/E` — подтвердить, `Esc/ПКМ` — отказаться,
  мышь/тач; долгий тап закрывает без решения.
- `QuestDialogAdapter` — не-Godot адаптер: `GenerateOffer(request, slot?)`,
  `GenerateOfferFromProfile(profile, worldSeed, ...)`, `Offer`, `Accept`, `Decline`, `ReturnToNpc`,
  `DescribeReward(offer)`, `RelationTierLabel(relationship)`, демо-хуки `CreateDemoProfile`/
  `CreateDemoOffer` (для стенда/интеграции).
- **Как подключить в хабе/диалоге без правки существующих панелей**:
  1. Создать `QuestService` (рядом с сессией/сейвом) и при желании `QuestDialogAdapter`.
  2. В существующем диалоге NPC (`StationDialoguePanel`/свой узел) добавить пункт «Есть личное
     дело?»; по выбору: `profile` → `adapter.GenerateOfferFromProfile(...)` →
     `personalPanel.Open(offer, RelationTierLabel(relationship))`.
  3. На `Accepted` → `adapter.Accept(offer, simTime, context)`; на `Declined` → `adapter.Decline`.
  4. Показать журнал: `journal.Open(service.Log, simTime)`; на события панели вызывать
     `service.Accept/Track/Abandon/ReturnToNpc` и затем `journal.Refresh(service.Log, simTime)`.
  5. При возврате к NPC с готовым поручением: `adapter.ReturnToNpc(instanceId, simTime, choiceId,
     context)` и показать `result.NpcReply`/`result.Reward`.
  Существующие `MissionPanel`, `StationMissionBoardPanel` и контракты «Смены» не изменяются.

## 9. Связь с существующими системами

- **Контракты «Смены»** (`Simulation/Missions`): отдельный слой; `MissionOffer/MissionState/
  MissionGenerator` не тронуты, golden/digest не менялись (проверяется тестом
  `ExistingMissionContracts_RemainIntactAndSeparate`).
- **NPC/профили**: `PersonalQuestRequest.FromProfile` использует `NpcProfile`, `NpcTraits`,
  `NpcArchetype`, `SettlementKind`, `NpcMood`, `NpcText.FactionName/SettlementName`.
- **Отношения/романтика**: `Reward.RelationDelta`, `GiftId` (в т.ч. `romance-keepsake` для темы
  `Romance`), тема `Romance` открывается при доверии ≥ 300; интегратор применяет дельты к
  `RomanceRelationship`/отношению NPC.
- **Религия/фракции**: `Faith`, `Reputation` (дельты `FactionId`), `ReligionDelta` в последствиях;
  репутация и вера входят в условия и награды.
- **Профессии/кукинг/крафт/торговля**: типы `Craft`, `Cooking`, `Trade` с целями `Build`, `Cook`,
  `Brew`, `Collect`, `Deliver`; награды-предметы — строковые id для инвентаря/рецептов.
- **Markov/TTS/дневник/СМИ/достижения**: `QuestHooks` и `QuestConsequence` отдают готовые
  `MarkovTag`, `MarkovEmotion`, `TtsText`, `DiaryEntry`, `MediaHeadline`, `AchievementId` как
  данные; сервис не вызывает внешние системы напрямую.
- **Песочница**: см. §6; изоляция прогресса соблюдается, `AnyMission` учитывается.

## 10. Бесшовный мир (Seamless World)

- **Без новых сцен/загрузок**: задания, журнал и панели — данные и оверлеи поверх единого мира;
  `QuestMarker`/`QuestWaypoint` несут `LocationId`, `LocationName`, `LocationKind`, `AnchorKey`
  (`station:*`, `system:0/ruin:*`, `npc:*` и т.п.), локальные координаты `LocalX/Y/Z` и
  `StreamRadiusMeters` — метка привязывается к иерархии якорей/floating origin, а не к отдельному
  уровню.
- **Детерминированный стриминг**: генерация предложений, темы, координаты якорей и выборки
  активностей выводятся из `(worldSeed, siteSeed/npcSeed, race/faction/culture/faith, level,
  reputation, slot)` через `QuestSeeds`; один и тот же мир/сайт/NPC дают одинаковые задания и
  метки на любом клиенте. LOD/стриминг маркеров — по `StreamRadiusMeters` и `LocationKind`.
- **NPC/жители в мире**: личные поручения привязаны к `NpcId/NpcSeed`, расе, культуре, вере,
  поселению и архетипу; NPC остаются частью того же мира (хаб/город/поселение/поверхность), а
  выдача/возврат — непрерывное взаимодействие без телепортов и кат-сцен.
- **Сеть**: `QuestOffer/QuestEntry/QuestSaveState` — сериализуемые данные; сетевой хост может
  транслировать `OfferId/InstanceId`, прогресс и выборы, а клиенты детерминированно
  восстанавливают определения/маркеры. `QuestSaveState` — отдельная схема, не ломающая сетевой
  протокол и снимок симуляции.
- **LowSpec**: панели рисуются через `ThemeDB.FallbackFont`, без внешних текстур; генератор и
  журнал — лёгкие операции над списками (лимиты 128 записей/16 активных/3 отслеживаемых).

## 11. Что не входит в Phase 1 и следующие фазы

- Подключение `QuestJournalPanel`/`PersonalQuestOfferPanel` к конкретным сценам хаба/диалога
  (кнопка/хоткей в `StationHubView`, `StationDialoguePanel`) — намеренно оставлено хост-интеграции,
  чтобы не конфликтовать с существующими UI-агентами.
- Автоматическое применение наград к инвентарю, репутации, отношениям, СМИ, дневнику, ачивкам,
  TTS и Markov — сервис отдаёт данные (`QuestRewardApplication`), применение — в следующих фазах.
- Сохранение журнала в общий `SaveGame`/слоты и синхронизация по сети (сейчас — отдельный JSON
  schema 1).
- Полный контент сюжетных кампаний (сейчас — стартовая кампания из 4 глав + побочная цепочка),
  генерация озвучки, отдельные квестовые сцены-катсцены (запрещены правилом бесшовного мира).
- Расширение каталога активностей, фракционных войн и динамических событий.

## 12. Риски и ограничения

- **Дублирование последствий выбора**: в сюжетных главах последствия заданы и в
  `QuestChoiceDefinition`, и в `QuestChapterBranch`; при завершении задания применяется выбор
  определения, а ветка цепочки отвечает за переход (последствие ветки не дублируется). Явный
  `ChooseChapterBranch` применяет последствие ветки.
- **Лимиты журнала**: при переполнении `Offer` вытесняет самую старую закрытую запись; если все
  записи открыты — возвращает `journal-full`. При загрузке битого сейва лишние активные записи
  переводятся в `Deferred`, а не теряются.
- **Песочница**: текстовые/сюжетные данные (СМИ/дневник/флаги) остаются данными сессии, но
  постоянные награды и достижения подавляются; интегратор обязан уважать `SuppressedBySandbox`.
- **Отсутствие UI-тестов**: панели проверены сборкой и ручным API-контрактом; для визуального
  прогона нужен стенд/интеграция в хаб.
- **Локализация**: тексты каталога и реплики — русские, как и остальные панели проекта; строки
  формируются в инвариантной культуре.
