# Dark Space — NPC разных рас в городах, станциях и поселениях: Phase 1

**Дата:** 2026-12-18
**Движок:** Godot **4.7.1** (.NET / C# 12 / net8.0), PS1-сетка 640×480.
**Статус:** Phase 1 ядра населения + адаптер к хабу + UI-панель населения.
Новые файлы: `src/Core/Population/**` (12 файлов), `src/UI/Gameplay/Hub/PopulationRosterPanel.cs`,
`src/UI/Gameplay/Hub/HubPopulationCompanion.cs`, тесты `tests/UnitTests/Population*Tests.cs` + `PopulationTestKit.cs` (83 теста).
Существующие файлы (`WorldSimulation`, снимок, golden, `SaveGame`, `StationHubView*`, `StationNpcCatalog`,
`HubPresenceRoster`, `Npc*`, `Language/**`, `SettingsPanel*`, `Tts*`, `MainMenu*`, `Mega/**`, `README.md`,
`MEMORY.md`, `ROADMAP.md`, `docs/README.md`) **не изменялись**.

**Основание:** `ROADMAP.md` («NPC разных рас в городах, станциях и поселениях»), `AGENT.md` §3.2
«Бесшовный мир (Seamless World) — обязательное правило», `docs/npc-interaction-phase0.md`,
`docs/markov-reasoning-phase0.md`, `docs/station-hub-world.md`, `docs/station-hub-npc-ui.md`,
`docs/planets-extra-phase0.md`, `docs/settlements-surface.md`, `docs/law-npc-phase0.md`,
`docs/alien-language-phase0.md`, `docs/tts-integration.md`, `docs/professions-cooking-phase0.md`,
`docs/micro-interactions-ideas.md`, `docs/unique-mechanics-ideas.md`.

---

## 1. Концепция и лор

По станциям, городам, столицам, поселениям, аванпостам и караванам ходят **NPC разных рас и культур**.
Состав не «случайная толпа», а следствие места: типа населённого пункта, фракции, культуры, религии,
технологий, биома и атмосферы, богатства, торговли, миграции и сида. В мире остаются узнаваемые
кварталы и общины: доки, рынок, жилые палубы, храм и тихий угол, торговые конторы, промзона,
квартал диаспоры и посольский квартал.

Расы — восемь существующих архетипов `RaceArchetype`: люди, рептилоиды, насекомообразные,
энергетические сущности, киборги, синтетики, амфибии, грибоиды. Их культуры и религии — это
**быт, ремёсла, календари, обряды, торговые обычаи и политические интересы**, а не «врождённые
черты». Напряжённость в месте формулируется как спор о пошлинах, разница календарей, тихие часы
храма и ночные смены доков, вопрос о языке объявлений или ремонт общей вентиляции. «Враждебные»
группы — это криминальные или политически конфликтующие структуры (контрабандисты, рейдеры,
блокада, фронтир), а не расовая неприязнь. В каталоге и генераторе нет токсичных стереотипов:
тексты проходят отдельный тест на безопасные формулировки.

При этом сохранены привычные опоры лора: Великий Архитектор и его «бессрочный отпуск»,
Вселенское Православие, Технические Мануалы, Орден Хранителей, Империя Зари, Синдикат Пустоты,
Гильдия вольных торговцев, Свободные Кланы, «Усталый штурман» и «Приём грехов» как часть жизни станции.

---

## 2. Правила состава населения

### 2.1. Вход (`PopulationSiteRequest`) и нормализация

| Поле | Влияние |
|---|---|
| `WorldSeed` | Корневой сид мира; из него выводятся сиды населения, имён, языков и голосов |
| `SiteSeed` | Явный сид места; `0` — детерминированно выводится из параметров запроса |
| `SiteId`, `SiteName` | Стабильный ключ для сохранения/сети и название для UI; пустые получают детерминированный fallback |
| `SiteKind` | `Station / City / Settlement / Capital / Outpost / Caravan` |
| `StationType` | `None / TradeHub / Military / Religious / Mining / Research / Frontier / Industrial / Resort` |
| `FactionId` | Основная фракция/администрация (6 фракций) |
| `CultureId`, `ReligionId` | Индексы культуры/религии (0…4095, по модулю в каталоге) |
| `TechLevel` | 0…10 (клампится) |
| `Biome`, `Atmosphere` | `PlanetType` и характер среды (`Breathable / Thin / Toxic / Corrosive / Vacuum / HighPressure / Subsurface / Plasma`) |
| `Wealth`, `Trade`, `Migration` | 0…100; влияют на размер, число рас, анклавы, визитёров, доли и маски |
| `PrimaryDistrictId` | Фокусный квартал (для UI/планировщика; −1 — все) |
| `IsClosed` | Закрытое/карантинное место: меньше рас и визитёров, локальный состав |

`PopulationRules.NormalizeRequest` клампит диапазоны, чинит неизвестные перечисления и обрезает строки.
`PopulationRules.ComputeSiteSeed` смешивает `worldSeed`, `siteId`, все параметры места и `IsClosed`;
тег `population-site-v1` не пересекается с legacy-генераторами и не сдвигает существующие миры и golden.

### 2.2. Размер, слоты, этажи

| Класс | Слоты | Этажи/палубы | Гарантия рас (если не закрыто) |
|---|---:|---|---|
| `Small` | 24 | 1 (станция — 2) | локальный состав; для поселения/аванпоста с низкой миграцией и торговлей — 1 раса |
| `Medium` | 48 | станция 3, город/столица 2–3 | 2 расы |
| `Large` | 96 | станция/столица 3–4, город 2–3 | 3 расы; столица — 4 |

Крупная станция/город/столица гарантированно многорасовые. Маленькое или закрытое поселение
получает локальный монорасовый состав (`SharePermille = 1000`). Доли рас, культур, фракций и
кварталов нормализуются ровно к `1000` промилле; доминирующая раса всегда первая и имеет долю
не меньше остальных. Слоты кварталов непрерывно покрывают `SlotCount` без дыр и наложений.

### 2.3. Веса рас

Базовые веса: люди 70, рептилоиды 46, насекомообразные 40, энергосущности 18, киборги 40,
синтетики 30, амфибии 36, грибоиды 30. Далее применяются детерминированные сдвиги:

- **Биом:** пустыня/вулкан → рептилоиды; океан → амфибии; джунгли/токсик/радиация → грибоиды и
  насекомообразные; лёд → люди/киборги/синтетики; газовый гигант/экзотика → энергосущности и синтетики;
  каменистый → люди/киборги.
- **Тип места:** станция → киборги/синтетики/люди; город/столица → люди/рептилоиды.
- **Фракция:** Орден — люди/киборги/синтетики; Синдикат — люди/рептилоиды/синтетики;
  Империя — люди/киборги/рептилоиды; Приход — люди/энергосущности/грибоиды/амфибии;
  Гильдия — люди/амфибии/рептилоиды/синтетики; Ржавые — люди/рептилоиды/киборги/насекомообразные.
- **Специализация станции:** TradeHub, Military, Religious, Mining, Research, Frontier, Industrial, Resort.
- **Среда:** вакуум/токсик/коррозия/высокое давление → синтетики/киборги/грибоиды; плазма →
  энергосущности; подповерхность → амфибии; пригодная атмосфера → люди.
- **Культура/религия:** небольшие тематические сдвиги (фронтир, станционная, гильдейская, имперская,
  приходская, клановая, академическая, портовая; светская/приходская/орденская/память предков/
  созерцатели/домашний очаг).
- **Миграция ≥ 50** выравнивает веса; крупный размер добавляет по 6 к каждому весу.

Доминирующая раса выбирается взвешенно, меньшинства — без повторов по оставшимся весам.
Доля доминирующей расы: `Small 860–969`, `Medium 620–779`, `Large 480–659` (минимум 520 при
нескольких расах), с поправкой на миграцию; закрытые места сдвигаются к локальному большинству.
Присутствие меньшинств: `Minority`, `Diaspora` (миграция/торговля), `Embassy` (столица),
`Trader` (высокая торговля), `Pilgrim` (религия).

### 2.4. Кварталы, анклавы, визитёры, напряжённость

- **Кварталы** (до 9, порядок по enum, вместимость Small 4 / Medium 6 / Large 9): доки, рынок,
  жилой, храм, посольский, торговый, промзона, квартал диаспоры, транзит. Доли — из шаблонов с
  поправками на торговлю/религию/миграцию/столицу; у каждого квартала есть доминирующая раса,
  этаж, непрерывный диапазон слотов и стабильный ключ `<siteKey>:d<id>`.
- **Анклавы** (`PopulationEnclave`): квартал диаспоры, посольство, храм, рынок общины, торговая
  контора. Ключи `<siteKey>:e<n>`, влияние 30…80, описания без стереотипов.
- **Группы визитёров** (`PopulationVisitorGroup`): паломники (религия/храм/столица),
  торговые гости (торговля/караван/гильдия), сезонные мигранты (поселения/города с миграцией),
  редкие визитёры (шанс зависит от размера) и криминальная/политическая группа (`Hostile`) на
  фронтире, у Ржавых, в бедном аванпосте/караване или по броску. Причина `Hostile` явно
  сформулирована как политический конфликт или криминальная схема, «не связана с расой как таковая».
- **Темы напряжённости** (`PopulationTension`): 1–3 на место, категории `Cultural / Political /
  Religious / Economic`, безопасные формулировки (пошлины, календари, тихие часы, склады, язык
  объявлений, общая вентиляция, старые долги, перенос рынка), значимость 20…80.

---

## 3. Каталог (`PopulationCatalog`)

- **8 рас** (`PopulationRaceProfile`): подпись, поверхность (кожа/чешуя/хитин/мех/перья/кристаллы/
  синтетика/энергия/мицелий/амфибийная), уши/плавники/усики, орнамент головы, телосложение,
  диапазон роста, палитры кожи/глаз/одежды (0xRRGGBB), шаблон названия наречия, допустимые
  характеры голоса, предпочитаемый тип квартала, безопасная культурная заметка, биомная тяга.
- **14 ролевых архетипов** (`PopulationRoleProfile`, совпадают с `NpcArchetype`): профессия,
  категория, основная услуга, товары, заготовки поручений, одежда/форма, типичный якорь, часы смены.
- **9 шаблонов кварталов** (`PopulationDistrictTemplate`): название, описание, базовая доля, признак анклава.
- **Культуры (8), религии (6)**, пул аксессуаров (12), приветствия и безопасные формулы напряжённости,
  подписи присутствия/услуг/отношений/смен/темпа/LOD/якорей/особых ролей для UI.

---

## 4. Процедурный участник населения (`NpcPopulationMember`)

Генерация: `PopulationMemberGenerator.Generate(plan, slot)`; слот клампится в `0…SlotCount−1`.
Участник полностью воспроизводится по `(plan, slot)` без хранения всех NPC.

| Группа | Данные |
|---|---|
| Идентичность | `Slot`, `MemberId`, `Seed`, `Name` (для людей/киборгов/синтетиков — из `NpcNameGenerator`, для остальных — из расового пула имён), `NativeName`, `Callsign`, `Profile` (`NpcProfile`: характер, идеология, настроение, убеждения, мнение о 6 фракциях) |
| Раса/культура | `RaceArchetype`, `RaceIndex`, `RaceName`, `RaceLabel`, `Presence`, `CultureId/Name`, `FactionId/Name`, `ReligionId/Name`, `Ideology` |
| Роль | `Archetype`, `RoleTitle` (с учётом особой роли), `Profession`, `RoleCategory`, `NotableKind` (`Ambassador`, `HighPriest`, `RareVisitor`, `Smuggler`, `Veteran`, `Scholar`, `Performer`) |
| Квартал/якорь | `DistrictId/Key/Name/Kind`, `Floor`, `AnchorKind`, `AnchorKey`, `WorldAnchor` (`WorldAnchorId`), `HomeAnchorKey`, `WorkAnchorKey` |
| Внешность (PS1-описатель) | `PopulationAppearance`: `BodyBuild`, `HeightCm` 135…230, `HeadShape` 0…2, `Eyes` 0…3, `SkinRgb`, `EyeRgb`, `HairRgb`, `OutfitRgb`, `AccentRgb`, `Surface`, `Ears`, `HeadOrnament`, `Mask`, `Outfit`, 2–3 аксессуара; производные `HasHorns/HasScales/HasFeathers/HasUniform/IsRitual` |
| Язык | `LanguageId`, `LanguageTag` (`xeno-<archetype>-<raceIndex>`), `LanguageName`, `LanguageSeed`, `SpeaksCommon`, `TranslatorRequired`, `SpeechPace`, `SpeechGrammarNote` |
| Голос/TTS | `PopulationVoiceProfile`: `TtsSeed`, `Character` (`PopulationVoiceCharacter`), `PitchHz` 70…320, `Speed` 0.72…1.4, `Growl`, `Whisper`, `Breath`, `Pace`, `PacePercent` 72…140, описание тембра |
| Markov | `MarkovStyle`, `MarkovTone`, `MarkovCorpusKey`, `PreferredThoughts` (из `MarkovSpeakerContext`), `Beliefs`, `FactionOpinions` |
| Отношения | `PlayerAttitude`, `PlayerStanding` (−600…+600), `RaceOpinions` (к расам места, счёт −350…+600, безопасная причина) |
| Распорядок | `Shift`, `ShiftStartHour`, `ShiftEndHour`, 3 записи `PopulationScheduleEntry` (работа/обед/сон или прогулка; часы 0…23/24, занятие, квартал, якорь, место) |
| Диалог/сервис | `Greeting`, `Farewell`, `Lines` (3–4), `Topics`, `Rumors` (2), `TradeGoods`, `QuestHooks`, `Services`, `ServiceNote` |

Особые роли появляются детерминированно (каждый 13-й слот со смещением 7 выбирает из
`plan.NotableKinds`; редкий визитёр — каждый 29-й со смещением 11 при наличии редкой группы).
Криминальные архетипы (`Pirate`, `Smuggler`) помечаются `IsHostile` и получают безопасную
пометку «криминальная схема, не расовая неприязнь».

### 4.1. Связь с языковым модулем без нарушения изоляции

Языковой модуль `src/Core/Language` по существующему тесту изоляции не должен упоминаться вне
своей папки. Поэтому `src/Core/Population` **не ссылается на его типы в коде**, но хранит
совместимый контракт:

- `PopulationRules.LanguageSeedFor(worldSeed, archetype, raceIndex)` повторяет `AlienLanguage.SeedFor`
  (тот же множитель `archetype * 131 + raceIndex`, теги `"race"` и `"language"`);
- `LanguageTag = xeno-<archetype>-<raceIndex>` и `LanguageId = (int)archetype`;
- `LanguageName` строится из шаблона расы и процедурного имени расы (`RaceGenerator`);
- при интеграции полный `AlienLanguage` и `AlienVoiceProfile` перегенерируются по `LanguageSeed`
  и архетипу расы, а голос NPC использует собственные `PopulationVoiceProfile`/`TtsSeed`.

Тест сверяет `race.LanguageSeed == AlienLanguage.SeedFor(...)` — контракт не разъедется.

### 4.2. Реакции на игрока (`PopulationReactionRules.Resolve`)

Вход: `PopulationPlan`, `NpcPopulationMember`, `PopulationPlayerContext` (`PlayerName`, `Standing`,
`WantedLevel` 0…6, `RaceRelation`, `WeaponDrawn`, `SameFaith`, `TranslatorAvailable`).
Выход `PopulationReaction`: `Attitude`, `Score`, `PriceMultiplierPermille` 800…1250,
`RefusesService`, `TranslatorRequired`, `ReactionLine`, безопасные `Reasons`.

- Розыск 3+ и оружие в руках закрывают открытые услуги (торговля, еда, лечение, ремонт, проход,
  обряд, поручение) для законопослушных ролей; охрана при розыске 3+ переходит в `Hostile`.
- Криминальные роли на фронтире/у Ржавых не отказывают по протоколу розыска, но остаются настороженными.
- Инопланетное наречие без переводчика помечает `TranslatorRequired`, снижает счёт и даёт реплику
  про переводчик; с переводчиком барьер снимается.
- Общая вера и высокая репутация повышают счёт и снижают множитель цен; враждебное отношение — 1250.
- Формулировки отказа привязаны к розыску, оружию или языку, а не к расе.

---

## 5. Стриминг, LOD и бесшовный мир

### 5.1. Как это ложится в бесшовный мир (AGENT.md §3.2)

Население — **часть единого непрерывного мира**, а не отдельной сцены или загрузочного экрана:

- **Якоря.** Каждый квартал/этаж — `PopulationCell` с центром, радиусом, диапазоном слотов и
  3 стабильными якорями. У каждого NPC есть `AnchorKey` и `WorldAnchor` (`WorldAnchorId.FromStableKey`),
  совместимый с иерархией `src/Core/Seamless/**`. Планировщик не создаёт новых сцен и не меняет
  `WorldAnchorGraph`; интегратор будущего бесшовного мира может подвесить NPC к якорю станции/города/
  поселения или к `AnchorKind.InteriorRoom` без переписывания данных.
- **Детерминированный стриминг.** `PopulationPlanner.EvaluateFrame(view)` по камере/игроку, зоне,
  этажу, направлению взгляда, часу и бюджету выбирает `Active / Visible / Background / Culled`.
  Участник всегда воспроизводится по `(siteSeed, slot)` — генерация не зависит от порядка обхода,
  глобального ГПСЧ или истории кадров.
- **LOD и пулы/бюджеты.** Активные и видимые NPC кэшируются (ограниченный кэш, вытеснение при
  уходе из LOD), фоновые генерируются на кадр без сохранения. `PopulationLodPolicy.LowSpec`
  уменьшает радиусы, лимиты и кэш. Лимиты соблюдаются на каждом кадре.
- **Сеть.** `PopulationState` — чистая JSON-схема 1 для открытого игроком (места, кварталы, этажи,
  NPC, анклавы, редкие встречи, отношения). В коопе достаточно синхронизировать мировые сиды и
  это состояние; генерация населения и внешности у всех клиентов совпадёт. Никаких новых сетевых
  тиков полёта не добавляется.
- **Никакого влияния на симуляцию.** Модуль не ссылается на `WorldSimulation`, `SimulationSnapshot`,
  `SnapshotDigest`, `SaveGame` и golden; все решения — производные от сидов и входных данных.

### 5.2. Политика LOD и бюджеты

| Параметр | Default | LowSpec |
|---|---:|---:|
| `ActiveDistance` | 8 м | 5 м |
| `VisibleDistance` | 26 м | 16 м |
| `BackgroundDistance` | 72 м | 44 м |
| `CullDistance` | 110 м | 70 м |
| `MaxActive` | 8 | 4 |
| `MaxVisible` | 20 | 10 |
| `MaxBackground` | 40 | 18 |
| `MaxCached` | 96 | 48 |

Правила кадра: текущий квартал/этаж (`CurrentDistrictId`, `CurrentFloor`) кандидаты в `Active`;
иначе `Active` — близко и в конусе зрения; `Visible` — в пределах дистанции и в поле зрения (или
в ближней половине радиуса); `Background` — дальше до `BackgroundDistance`; остальное — `Culled`.
Кандидаты сортируются детерминированно по LOD, текущей зоне, попаданию в кадр, дистанции и слоту;
лишние активные понижаются до видимых/фоновых, лишние видимые/фоновые отбрасываются. Размещение
в ячейке детерминировано хешем `(siteSeed, slot, districtId)`: смещение в радиусе, высота этажа,
рыскание. `PopulationFrame` содержит `Active/Visible/Background`, счётчики `CulledSlots`,
`GeneratedCount`, `CacheHits`, `CacheMisses`, `EvictedCount`, `CachedCount`, `ResidentCount`, `LowSpec`.

---

## 6. API и сохранение

### 6.1. Файлы ядра (`src/Core/Population`, namespace `DarkSpace.Core.Population`)

| Файл | Основные типы |
|---|---|
| `PopulationEnums.cs` | `PopulationSiteKind`, `PopulationSizeClass`, `PopulationStationType`, `PopulationAtmosphere`, `PopulationDistrictKind`, `PopulationPresence`, `PopulationEnclaveKind`, `PopulationAttitude`, `PopulationLod`, `PopulationShift`, `PopulationVoiceCharacter`, `PopulationSpeechPace`, `PopulationBodyBuild`, `PopulationSurfaceKind`, `PopulationEarKind`, `PopulationHeadOrnament`, `PopulationMaskKind`, `PopulationOutfitKind`, `PopulationNotableKind`, `PopulationServiceKind`, `PopulationAnchorKind` |
| `PopulationSeeds.cs` | `PopulationSeedPurpose` (26 назначений), `PopulationSeeds` (`Root`, `For`, `Permille`, `BasisPoints`, `Range`, `Unit`, `Mix`, `NonZero`) |
| `PopulationModels.cs` | `PopulationSiteRequest`, `PopulationRaceShare`, `PopulationCultureShare`, `PopulationFactionShare`, `PopulationDistrict`, `PopulationEnclave`, `PopulationVisitorGroup`, `PopulationTension`, `PopulationPlan` |
| `PopulationCatalog.cs` | `PopulationRaceProfile`, `PopulationRoleProfile`, `PopulationDistrictTemplate`, `PopulationCatalog` |
| `PopulationRules.cs` | `PopulationRules` (`BuildPlan`, `ComputeSiteSeed`, `NormalizeRequest`, `PickWeighted`, `LanguageSeedFor`) |
| `PopulationMember.cs` | `PopulationAppearance`, `PopulationScheduleEntry`, `PopulationVoiceProfile`, `PopulationRaceOpinion`, `NpcPopulationMember`, `PopulationPlayerContext`, `PopulationReaction` |
| `PopulationMemberGenerator.cs` | `PopulationMemberGenerator` (`Generate`, `ResolveDistrict`, `AnchorKey`, `AttitudeFromScore`) |
| `PopulationReactionRules.cs` | `PopulationReactionRules` (`Resolve`) |
| `PopulationPlanner.cs` | `PopulationLodPolicy` (`Default`, `LowSpec`), `PopulationViewRequest`, `PopulationCell`, `PopulationPlacedMember`, `PopulationFrame`, `PopulationPlanner` (`EvaluateFrame`, `FindCell`, `TryGetCachedMember`, `ClearCache`) |
| `PopulationState.cs` | `PopulationVisitedSiteEntry`, `PopulationMemberMemoryEntry`, `PopulationEnclaveDiscoveryEntry`, `PopulationRareEncounterEntry`, `PopulationSiteStandingEntry`, `PopulationState` |
| `PopulationRosterModel.cs` | `PopulationFilterDimension`, `PopulationRosterFilterOption`, `PopulationRosterModel` |
| `HubPopulationAdapter.cs` | `HubPopulationOccupant`, `HubPopulationSyncResult`, `HubPopulationAdapter` |

### 6.2. Публичный API (кратко)

```csharp
PopulationPlan plan = PopulationRules.BuildPlan(new PopulationSiteRequest
{
    WorldSeed = worldSeed,
    SiteId = "station:pyraelmekyzel",
    SiteName = "Pyraelmekyzel-Thaeael",
    SiteKind = PopulationSiteKind.Station,
    StationType = PopulationStationType.TradeHub,
    FactionId = FactionId.FreeTradersGuild,
    CultureId = 2,
    ReligionId = 1,
    TechLevel = 7,
    Biome = PlanetType.Toxic,
    Atmosphere = PopulationAtmosphere.Toxic,
    Wealth = 55,
    Trade = 72,
    Migration = 48,
});

NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, slot: 7);
PopulationReaction reaction = PopulationReactionRules.Resolve(plan, member, new PopulationPlayerContext
{
    PlayerName = "Пилот",
    Standing = 120,
    WantedLevel = 0,
    TranslatorAvailable = true,
});

var planner = new PopulationPlanner(plan); // policy: Default или PopulationLodPolicy.LowSpec
PopulationFrame frame = planner.EvaluateFrame(new PopulationViewRequest
{
    CameraX = 0f, CameraY = 0f, CameraZ = 0f, CameraYawRadians = 0f,
    CurrentDistrictId = 0, CurrentFloor = 0, GameHour = 12, LowSpec = true,
});
```

### 6.3. `PopulationState` — JSON schema 1

Поля (camelCase, перечисления строками, инвариантная культура): `schemaVersion` (= 1), `worldSeed`,
`sites[]` (`siteKey`, `siteSeed`, `siteKind`, `visits`, `firstVisitSecond`, `lastVisitSecond`,
`visitedDistrictIds`, `visitedFloors`, `knownEnclaveKeys`), `members[]` (`siteKey`, `slot`,
`memberId`, `race`, `name`, `met`, `talks`, `standing`, `lastTalkSecond`), `enclaves[]` (`siteKey`,
`enclaveKey`, `kind`, `race`, `raceName`, `districtId`, `discoveredSecond`), `rareEncounters[]`
(`siteKey`, `slot`, `memberId`, `notableKind`, `race`, `name`, `encounterSecond`, `discovered`),
`relations[]` (`siteKey`, `faction`, `standing`, `lastUpdatedSecond`).

Методы: `ToJson` (статический и экземплярный), `FromJson`, `TryFromJson`, `Normalize`, `Clone`,
`VisitSite`, `VisitDistrict`, `DiscoverEnclave`, `MeetMember`, `RecordRareEncounter`, `AddSiteStanding`,
`FindSite`, `FindMember`, `FindRelation`. Свойство `Clamped` (не сериализуется) становится `true`,
если `Normalize` исправил null-коллекции, диапазоны, отрицательные времена, дубликаты или превышения
лимитов (`MaxSites=64`, `MaxMembers=256`, `MaxEnclaves=128`, `MaxRareEncounters=64`, `MaxRelations=128`).
`FromJson` бросает `InvalidDataException` на пустой/битый JSON и чужую версию схемы; `TryFromJson`
возвращает `false` без исключения. Коллекции нормализуются к стабильному порядку.

---

## 7. Адаптер хаба и UI-панель

### 7.1. `HubPopulationAdapter` и `HubPopulationCompanion`

- `HubPopulationAdapter(plan)` превращает кадр `PopulationPlanner` в `HubPopulationOccupant` с
  `HubPresenceSample` для существующего `HubPresenceRoster` (координаты клампятся в бокс станции,
  имя обрезается до `MaxNameLength`, рыскание нормализуется).
- Синтетические id NPC лежат в диапазоне `NpcIdBase = 1_000_000 + slot`, поэтому не пересекаются
  с сетевыми id игроков. `PopulateRoster(roster, frame, includeBackground)` обновляет только свои
  id и удаляет ушедших из LOD; `ClearFromRoster(roster)` убирает только NPC адаптера. Чужие записи
  (реальные игроки) не затрагиваются.
- `CatalogArchetype(member)` возвращает `NpcArchetypeDefinition` из существующего `NpcCatalog`
  (заголовок, реплики), `HubAnchorLabel`, `FactionLine`, `Prompt` — готовые строки для HUD/3D-хаба.
- `HubPopulationCompanion` (UI-слой) собирает `PopulationSiteRequest`/`PopulationPlan` из тех же
  параметров, что и `StationNpcCatalog` (`worldSeed`, имя станции, `PlanetType`, `systemIndex`,
  `runIndex`, фракция), переводит тип планеты в среду/специализацию станции и строит
  `PopulationRosterModel` (`BuildRoster`). Существующий хаб и его тесты не изменялись; подключение
  к 3D-хабу — отдельным минимальным хуком интегратора (создать `PopulationRosterPanel` на
  `CanvasLayer` и/или вызывать `adapter.PopulateRoster(hubPresenceRoster, frame)`).

### 7.2. `PopulationRosterPanel` (640×480, PS1)

Новый `Control` (файл в `src/UI/Gameplay/Hub`, не сцена): затемнение, панель 620×464, шапка
«НАСЕЛЕНИЕ · <место>» со счётчиками рас/кварталов/слотов, три кликабельных чипа фильтра
(раздел / значение / этаж), список до 10 строк с прокруткой (имя, раса, роль, квартал; маркеры
`◆` особый/редкий, `!` криминальный), правая карточка: процедурный мини-портрет (голова, глаза/
визор, рога/корона/антенны/ореол, маска, плечи, акцент), имя, раса/роль, квартал/этаж/фракция,
внешность и аксессуары, отношение/язык/голос, 1–2 реплики, расписание (2 записи), слух, услуги/
темы, заметка об услугах. Всё рисуется через `ThemeDB.FallbackFont`, внешних ассетов нет.

**Управление:**

| Действие | Клавиатура | Геймпад | Мышь / тач |
|---|---|---|---|
| Выбор NPC | `W/S`, `↑/↓` | D-pad/Stick вверх/вниз, `PageUp/PageDown` | клик/тап по строке, колесо |
| Значение фильтра | `A/D`, `←/→`, `G` | D-pad/Stick влево/вправо | клик/тап по чипу «ЗНАЧЕНИЕ» |
| Раздел фильтра (все/раса/квартал/роль/этаж) | `F`, `Tab`, `Shift+Tab`, `Q` | плечи `LB/RB` (`UiTabPrev/UiTabNext`) | клик/тап по чипу «РАЗДЕЛ» |
| Этаж/слой | `T` | — | клик/тап по чипу «ЭТАЖ» |
| Сброс фильтра | `V` | — | — |
| Подтвердить выбор | `Enter`, `Space`, `E` | Confirm/Interact | клик/тап по строке |
| Закрыть | `Esc` | Back/B, `UiPause` | ПКМ, долгий тап |

События: `MemberConfirmed(NpcPopulationMember)`, `SelectionChanged(NpcPopulationMember?)`, `Closed`.
Пока панель открыта, она перехватывает ввод и помечает события обработанными; интегратору
рекомендуется `hub.SetInputBlocked(true/false)` по `Open/Closed` (как у существующих панелей хаба).

> UI-панель — временный legacy-оверлей представления (в духе существующих панелей хаба), а не
> новая сцена. Данные и планировщик из ядра уже готовы к бесшовному 3D-миру: панель можно заменить
> 3D-актёрами/маркерами на якорях без переписывания ядра.

---

## 8. Что не входит в фазу и следующие шаги

- Спавн 3D-моделей/анимаций NPC в `StationHubView`/городах/поселениях и хук к 3D-хабу (требует
  изменения существующих сцен/файлов — отдельная задача интегратора).
- Сетевая репликация конкретных NPC и `PopulationState` (контракт данных готов; серверный сейв — позже).
- Полноценная генерация корпусов/реплик Маркова в рантайме (сейчас — контекст, ключ корпуса, стиль,
  тон и предпочитаемые типы мыслей), вызов TTS-сервиса и инопланетная озвучка (только `TtsSeed`,
  `PopulationVoiceProfile`, `LanguageSeed`).
- Перевод/словарь в UI, изучение языков, субтитры (контракт языка и переводчика готов).
- Реальные квесты/торговля/изменения репутации/розыска в `WorldSimulation` — только данные и реакции.
- Кварталы на поверхности планет и в караванах в 3D (данные `PopulationSiteKind` уже покрывают).
- Многоячеечная раскладка внутри одного квартала (сейчас одна ячейка на квартал/этаж; якоря
  внутри неё уже есть), доступность/крупный шрифт панели.

---

## 9. Риски и ограничения

- **Стоимость плана.** `BuildPlan` генерирует до ~8 расовых языковых совместимых записей и пулов
  имён; план стоит кэшировать на место (планировщик и UI-модель так и делают). 83 теста идут ~4 с.
- **UI-панель** при открытии строит до 96 участников; при необходимости можно передать в `Open`
  модель с меньшим `maxMembers` или построить её по кадру `PopulationPlanner`.
- **Фоновые NPC** не кэшируются и перегенерируются каждый кадр — это осознанный обмен памяти на CPU;
  при росте бюджета фона стоит добавить лёгкий кэш или `PopulationPlanner`-профиль.
- **Изоляция языкового модуля.** Ядро населения не компилируется с `DarkSpace.Core.Language`
  (существующий тест изоляции); связь держится на совпадающем `LanguageSeed`, теге и архетипе.
  При изменении формулы сида языка нужно обновить `PopulationRules.LanguageSeedFor` и тест сверки.
- **Кооп.** Детерминизм гарантирует совпадение состава и внешности по общим сидам, но синхронизация
  `PopulationState`/открытых NPC ещё не подключена к сети.
- **3D-хаб.** `HubPopulationAdapter` использует существующий `HubPresenceRoster` и синтетические id;
  подключение к рендеру хаба не сделано, чтобы не трогать `StationHubView` и его тесты.
- **Контент.** Тексты безопасны и проверяются тестом на запрещённые стереотипные фрагменты; при
  добавлении новых шаблонов нужно прогонять `PopulationRulesTests` и `PopulationMemberTests`.

---

## 10. Проверка

| Проверка | Результат |
|---|---|
| `dotnet build DarkSpace.sln -v q` | 0 предупреждений / 0 ошибок |
| `dotnet test tests/UnitTests/UnitTests.csproj` | 5520 пройдено, 0 не пройдено (из них 83 новых теста населения в `Population*Tests.cs`) |
| `dotnet test tests/IntegrationTests/IntegrationTests.csproj` | 44 пройдено, 0 не пройдено |
| Новые тесты | 83: правила/биомы/фракции/безопасные формулировки/каталог (22); участники/внешность/голос/язык/Markov/расписание/реакции (18); стриминг/LOD/LowSpec/кэш/детерминизм (13); JSON/битые данные/лимиты (13); адаптер/ростер/UI-контракты (13); запрещённые API и изоляция (4) |
| Запрещённые API в `src/Core/Population/**` | Проверяется тестом: нет `DateTime`, `System.Random`, `Guid`, `GetHashCode`, `Godot`, `Console.WriteLine`, `Thread.Sleep`, `Stopwatch`, `CurrentCulture`, ссылок на `WorldSimulation`/снимок/golden |
