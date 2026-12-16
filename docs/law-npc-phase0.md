# Dark Space — «Право и розыск» и «Характеры NPC»: Phase 0 (детерминированное ядро)

**Дата:** 2026-12-16
**Статус:** Phase 0 реализована изолированно в `src/Core/Law/**` (namespace `DarkSpace.Core.Law`) и
`src/Core/Npc/**` (namespace `DarkSpace.Core.Npc`, `DarkSpace.Core.Npc.Relations`).
В `WorldSimulation`, `SimulationSnapshot`, golden-снимки, UI, сеть и `SaveGame` **не интегрирована**;
существующие файлы ядра, тестов и документов не изменялись.
**Основание:** `ROADMAP.md` (волна 3: «Уровни розыска», «Отношения рас и авторитет», «Характеры и политика NPC»,
«Оружие и последствия»), `docs/factions-phase0.md`, `docs/encounters-phase0.md`,
`docs/social-voice-meta-ideas.md`, `docs/events-disasters-story-ideas.md`, `AGENT.md`.
**Область изменений:** только новые файлы `src/Core/Law/*.cs`, `src/Core/Npc/*.cs`,
`src/Core/Npc/Relations/*.cs`, новые тесты `tests/UnitTests/Law*Tests.cs`, `Npc*Tests.cs`,
`RaceRelationsTests.cs`, `tests/IntegrationTests/LawNpcInvariantsIntegrationTests.cs` и этот документ.

---

## 1. Назначение и границы фазы

Phase 0 даёт два автономных детерминированных ядра:

1. **Право и розыск (`DarkSpace.Core.Law`)** — уровни розыска 0…5+ (до 0…6 в расширенной конфигурации),
   доказательства/свидетели/камеры/фракции, накопление и затухание «жара», таймеры и активный поиск,
   план реакции (патрули/сканирование/погоня/штраф/конфискация/тюрьма/огонь на поражение), правила станций
   («выстрел → паника/штраф/охрана», «попадание в NPC → розыск»), юрисдикции, способы сброса розыска
   (время, укрытие, взятка, смена транспондера, уход во фронтир/пиратские/беззаконные системы, тюрьма, амнистия)
   с вероятностями/риском/стоимостью и JSON-сериализацией.
2. **Характеры, политика NPC и отношения рас (`DarkSpace.Core.Npc`, `DarkSpace.Core.Npc.Relations`)** —
   черты характера, настроение, предпочтения, идеологии, политический компас, взгляды на 6 фракций,
   процедурные имена/биографии/убеждения/2–4 реплики на архетип (14 архетипов), реакции на игрока и события,
   детерминированная генерация от `(worldSeed, faction/race, npcSeed)`, модель отношений игрока с расами
   (уважение/авторитет/страх/доверие) и межрасовых отношений (союз/торговля/нейтралитет/прохлада/вражда/страх)
   с производными эффектами (цены, миссии, доступ, тон диалогов, чувствительность розыска) как данные.

**В эту фазу НЕ входит:**

- интеграция в `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden-снимки, `SaveGame` v1/v2;
- тик мира, выдача команд/уведомлений, реальные штрафы/конфискации/тюрьма в симуляции;
- UI/HUD/хаб, отображение розыска и диалогов, озвучка реплик;
- сеть (`RoomHost`, `WorldMeta`) и синхронизация;
- изменение ядра `DarkSpace.Core.Factions` — связь только через адаптер чтения `IFactionStandingSource`;
- изменение `StationMarket`/`MarketSystem`/реальных цен и контрактов;
- изменение `Combat` (оружие/урон) — станционные правила принимают факт инцидента как входные данные;
- полноценные фракционные войны, блокады и A-Life-политика (A-Life Phase 3 — отдельно).

---

## 2. Файлы и типы

### 2.1. `src/Core/Law/**`

| Файл | Основные типы |
|---|---|
| `LawEnums.cs` | `WantedReason` (15), `WantedEvidenceKind`, `WitnessKind`, `LawAreaKind`, `LawJurisdictionKind` (6), `WantedResponseFlags`, `WantedResetMethod` (7), `WantedResetStatus`, `StationIncidentKind` (7), `PrisonStatus`, `WantedIncidentStatus` |
| `LawSeeds.cs` | `LawSeedPurpose`, `LawSeeds` (`Root`, `For`, `PackSystem`, `Permille`, `Range`, `Mix`) |
| `LawCatalog.cs` | `WantedReasonProfile`, `WantedLevelRule`, `LawJurisdictionPolicy`, `StationIncidentRule`, `LawCatalog` (профили причин, правила уровней 0…6, политики юрисдикций, правила инцидентов, `LevelForHeat`, `HeatToNextLevel`) |
| `WantedConfig.cs` | `WantedConfig` (пороги, затухание, шансы/стоимости/кулдауны сброса, тюрьма, `Normalize`) |
| `WantedEvidence.cs` | `WantedEvidence` (запись доказательства: причина, тип, свидетель, камера, фракция, тяжесть `Base/RemainingMilli`, срок) |
| `WantedModels.cs` | `WantedIncident`, `WantedIncidentResult`, `StationIncidentContext`, `StationIncidentResult`, `WantedResponsePlan`, `WantedResetContext`, `WantedResetResult`, `WantedAdvanceResult`, `WantedSnapshot` |
| `WantedSystem.cs` | `WantedSystem` — весь API: `ReportIncident`, `ApplyStationIncident`, `AdvanceTo`/`Tick`/`Advance`, `GetResponsePlan`, `TryConsumeScan`, `Arrest`, `EscapePrison`, `GetResetChance`/`GetResetCost`/`TryReset`, `SetJurisdiction`, `CaptureSnapshot`, `CaptureSave`/`ToJson`/`Restore`/`ReadJson`/`TryReadJson` |
| `WantedSaveState.cs` | `WantedSaveState` (DTO, camelCase, строковые enum, `Normalize`, `FromJson`/`ToJson`/`TryFromJson`) |
| `FactionLawStanding.cs` | `IFactionStandingSource`, `NeutralFactionStandingSource`, `FactionSystemStandingSource` (адаптер только для чтения), `LawStandingRules` |

### 2.2. `src/Core/Npc/**`

| Файл | Основные типы |
|---|---|
| `NpcEnums.cs` | `NpcTrait` (10), `NpcMood` (10), `NpcArchetype` (14), `SettlementKind` (8), `NpcIdeology` (12), `PoliticalStanceKind`, `NpcReactionKind` (10), `NpcEventKind` (10), `NpcDialogueTone`, `RaceRelationKind` |
| `NpcSeeds.cs` | `NpcSeedPurpose`, `NpcSeeds` (`Root`, `For`, `Permille`, `Range`, `PackRacePair`, `Mix`) |
| `NpcTraits.cs` | `NpcTraits` (10 шкал 0…100, `Values`, индексатор, `Dominant`/`Secondary`/`Weakest`, `Volatility`, `Sociability`, `Devotion`, `Pragmatism`, `Boldness`, `Describe`) |
| `NpcCatalog.cs` | `NpcArchetypeDefinition` (14 архетипов × 4 реплики), `NpcIdeologyDefinition` (12 идеологий с позициями к 6 фракциям), `SettlementDefinition` (8), `NpcCatalog` (пулы имён, убеждений 16, предпочтений 12, антипатий 12) |
| `NpcNameGenerator.cs` | `NpcNameGenerator` (`GenerateName`, `GenerateCallsign`, `GenerateRaceName`) |
| `NpcProfile.cs` | `NpcText` (плейсхолдеры `{player}`, `{name}`, `{faction}`, `{settlement}`, `{deity}`), `NpcPoliticalCompass`, `NpcPoliticalView`, `NpcProfile`, `NpcGenerationRequest` |
| `NpcProfileGenerator.cs` | `NpcProfileGenerator` (`Generate`, `GenerateBatch`) |
| `NpcDialogue.cs` | `NpcSituation`, `NpcReaction`, `NpcReactionRules`, `NpcDialogueContext`, `NpcDialogueLine`, `NpcDialogueSelector` |
| `NpcPolitics.cs` | `NpcPoliticsModel` (`BuildCompass`, `BuildOpinions`, `StanceFromScore`, `ScoreFromStance`, `DescribeStance`, `StanceTone`) |
| `NpcProfileSaveState.cs` | `NpcProfileSaveState` (набор профилей, JSON + `Normalize`), `NpcProfileCodec` (round-trip одного профиля) |
| `Relations/RaceRelations.cs` | `RaceSeat`, `RaceRelationEntry`, `RaceStanding`, `RaceStandingEffects`, `RaceRelationRules`, `RaceRelationsSnapshot` |
| `Relations/RaceRelationsSystem.cs` | `RaceRelationsSystem` (матрица, отношения игрока, эффекты, снимок, JSON) |
| `Relations/RaceRelationsSaveState.cs` | `RaceRelationsSaveState` (DTO, `Normalize`, JSON) |

### 2.3. Тесты

| Файл | Покрытие |
|---|---|
| `tests/UnitTests/LawWantedTests.cs` (8) | каталог/пороги, тяжесть и штрафы, подавление/смягчение юрисдикций, станционные инциденты, затухание oldest-first, план реакции/сканы/док, уровни 4–6, арест/тюрьма/побег |
| `tests/UnitTests/LawResetTests.cs` (9) | шансы/стоимость/репутация, взятка (успех/провал/кулдаун/отказ), укрытие, транспондер, уход во фронтир, тюремный срок и рецидив, амнистия, детерминизм |
| `tests/UnitTests/LawPersistenceTests.cs` (6) | JSON round-trip и поведение после восстановления, культуронезависимость, клампы/битые данные, ошибки/версии, независимость копий, запрещённые API |
| `tests/UnitTests/NpcProfileTests.cs` (11) | детерминизм, все 14 архетипов и реплики, batch, взвешенный выбор архетипа, имена, черты, JSON round-trip и нормализация, ошибки, `NpcText`, запрещённые API |
| `tests/UnitTests/NpcPoliticsTests.cs` (6) | компас, пороги стоек, взгляды и детерминизм, идеологии фракций, реакции, диалоги |
| `tests/UnitTests/RaceRelationsTests.cs` (6) | детерминированная симметричная матрица, ступени/клэмпы, эффекты и границы, JSON round-trip, нормализация, ошибки/культура |
| `tests/IntegrationTests/LawNpcInvariantsIntegrationTests.cs` (7) | адаптер фракций только на чтение и влияние репутации, детерминизм полного сценария, инварианты длинной временной линии, станционные правила по юрисдикциям, согласованность диалогов/розыска/сериализации, монотонность и клэмпы эффектов рас, автономность от движка и запрещённых API |

`DateTime.Now`/`UtcNow`, `System.Random`, `new Random(`, `Random.Shared`, `Guid.NewGuid`, `GetHashCode`, `using Godot`
в `src/Core/Law/**` и `src/Core/Npc/**` отсутствуют (проверяется тестами).

---

## 3. Право и розыск: формулы и пороги

### 3.1. Модель «жара» и уровни

- Каждое доказательство имеет `BaseSeverityMilli` и `RemainingMilli` (1000 = 1 балл «жара»).
  **Жар** = сумма `RemainingMilli` всех активных записей (`WantedSystem.HeatMilli`).
- Уровень = максимальный уровень, чей порог `LevelThresholdsMilli[level] ≤ жар` (кламп в `0…MaxLevel`).
  По умолчанию `MaxLevel = 5`, каталог описывает уровни 0…6:

| Уровень | Название | Порог (баллы) | Флаги реакции | Патрули ‰ | Скан, с | Погоня | Потолок штрафа | Конфискация | Тюрьма, с | Стыковка | Поиск, с |
|---:|---|---:|---|---:|---:|---:|---:|---:|---:|---|---:|
| 0 | Чист | 0 | — | 0 | — | 0 | 0 | 0 | 0 | да | 0 |
| 1 | Замечен | 8 | `PatrolScan` | 250 | 240 | 0 | 500 | 0 | 0 | да | 900 |
| 2 | В розыске | 25 | `PatrolScan, Hail, Fine` | 450 | 180 | 1 | 1 500 | 0 | 0 | да | 1 200 |
| 3 | Преследуемый | 60 | `+ Pursuit` | 650 | 120 | 2 | 4 000 | 0 | 300 | нет | 1 800 |
| 4 | Опасный | 140 | `+ Confiscation` | 800 | 90 | 4 | 9 000 | 4 | 600 | нет | 2 400 |
| 5 | Особо опасный | 300 | `+ Arrest` | 950 | 60 | 6 | 25 000 | 8 | 900 | нет | 3 600 |
| 6 | Военный протокол | 600 | `+ LethalForce` | 1000 | 30 | 8 | 50 000 | 16 | 1 800 | нет | 7 200 |

- **Затухание**: `rate = EvidenceDecayMilliPerSecond × jurisdiction.DecayPermille / 1000` (по умолчанию 120).
  В укрытии (`IsHidden`) `rate × 2`. Затухание уменьшает **старые записи первыми** (сортировка по
  `(CreatedSecond, EvidenceId)`); запись с `RemainingMilli ≤ 0` или `ExpiresSecond ≤ second` удаляется.
  «Жар» никогда не растёт при `AdvanceTo` и очищается при `Level == 0` (штрафы обнуляются).
- **Таймеры**: `SearchWindowUntilSecond` (активный поиск), `NextScanSecond`, `DetainedUntilSecond`,
  кулдауны взятки/транспондера/амнистии, `TransponderGraceUntilSecond`. Всё время передаётся явно секундами.

### 3.2. Тяжесть, доказательства и штраф

`severity = BaseSeverityMilli × policy.SeverityPermille × evidenceStrength × recordMultiplier × sensitivity / 1000⁴`,
кламп `1000…2 000 000` (в милли-единицах):

- `evidenceStrength = clamp(1000 + min(700, witnesses×140) + min(500, cameras×120) + (scanner ? 200 : 0) + (factionReport ? 300 : 0), 1000, 2500)`;
- `recordMultiplier = 1000 + min(PrisonRecordSeverityCapPermille, PrisonRecords × PrisonRecordSeverityStepPermille)`
  (по умолчанию +100‰ за отбытый срок, максимум +500‰);
- `sensitivity = clamp(1000 + союз/вражда(власть↔потерпевший) ±250 + clamp(reputation/10, −100, 100), 500, 1500)`.

Типы доказательств: камеры → `Camera`, свидетели → `Witness`, иначе сканер → `ShipScanner`, иначе рапорт →
`FactionReport`/`StationLog`. Категория свидетеля при `WitnessKind.None` выводится сидом (`Civilian…Drone`).

Штраф по инциденту: `BaseFineCredits × jurisdiction.FinePermille × FinePermille(reputation) / 1000²`,
где `FinePermille(rep) = clamp(1000 − rep/4, 500, 1500)`. Сумма копится в `FineDueCredits` и ограничивается
потолком текущего уровня в `WantedResponsePlan.FineDueCredits`; при уровне 0 обнуляется.

### 3.3. Юрисдикции

| Юрисдикция | Строгость ‰ | Затухание ‰ | Штраф ‰ | Взятка | Транспондер | Амнистия | Скан ‰ | Нужны свидетели/камеры | Игнор «безжертвенных» |
|---|---:|---:|---:|---|---|---|---:|---|---|
| `CoreWorld` | 1250 | 800 | 1250 | нет | нет | да | 1200 | да | нет |
| `Corporate` | 1100 | 900 | 1100 | да | да | да | 1000 | да | нет |
| `Frontier` | 800 | 1100 | 900 | да | да | да | 700 | нет | нет |
| `PirateHaven` | 500 | 1400 | 600 | да | да | да | 400 | нет | да |
| `Lawless` | 400 | 1800 | 500 | да | да | нет | 200 | да | да |
| `Quarantine` | 1150 | 850 | 1200 | нет | да | да | 1400 | да | нет |

Правила подавления (`WantedIncidentStatus.Suppressed`): нет источника доказательств (свидетели/камеры/рапорт/сканер)
при `RequiresWitnessOrCamera` или станционном правонарушении; либо `IgnoresVictimlessCrimes` и не-станционное
правонарушение без потерпевшего. `Mitigated` — при `SeverityPermille < 800` (`PirateHaven`, `Lawless`).

Интервал сканирования: `max(10, rule.ScanIntervalSeconds × 1000 / policy.ScanPermille)`; после роста уровня
первый скан планируется не позже чем через 30 с. `TryConsumeScan` потребляет проверку и сдвигает таймер.
Скан не срабатывает в укрытии, в «слепой зоне» после смены транспондера и под стражей.

### 3.4. Станционные инциденты (`ApplyStationIncident`)

| Инцидент | Причина | Паника | Охрана | Штраф на месте | Свидетели | Камеры |
|---|---|---:|---:|---:|---:|---:|
| `WeaponDischarged` | `UnauthorizedFire` | да | 2 | 250 | 3 | 2 |
| `NpcHit` | `NpcAssault` | да | 3 | 600 | 4 | 2 |
| `NpcKilled` | `NpcMurder` | да | 5 | 2500 | 6 | 3 |
| `PropertyDamage` | `PropertyDamage` | да | 2 | 400 | 2 | 2 |
| `ContrabandFound` | `Contraband` | нет | 2 | 1200 | 2 | 1 |
| `GuardAssault` | `GuardAssault` | да | 6 | 4000 | 5 | 3 |
| `UnauthorizedDocking` | `Trespassing` | нет | 1 | 300 | 1 | 1 |

- Паника = `rule.Panic && policy.SeverityPermille ≥ 600` (в `PirateHaven`/`Lawless` паники нет).
- В `Lawless` свидетели/камеры обнуляются → инцидент подавляется (если нет рапорта), охрана 0, штраф 0.
- Штраф на месте = `rule.FineCredits × policy.FinePermille × FinePermille(reputation)` и добавляется к
  `FineDueCredits` только для записанного инцидента; штраф статьи учитывается отдельно.
- Попадание в NPC (`NpcHit`/`NpcKilled`) всегда повышает розыск в не-беззаконной юрисдикции.

### 3.5. Способы сброса розыска (`TryReset`)

Шанс = `clamp(base − level × penalty + bonus, 0, 1000)` permille; бросок — `LawSeeds.Permille(For(root, ResetChance,
method|level<<8, second, resetAttempts))`. Для принудительных сценариев в тестах допустимы конфигурации с базой 0/1000.
Во всех случаях `TryReset` возвращает `WantedResetResult` (статус, шанс, стоимость, жар до/после, уровни, риск).

| Способ | Условия | Стоимость | Шанс (база − уровень×штраф) | Успех | Провал (риск) |
|---|---|---|---|---|---|
| `Time` | — | 0 | 1000 при уровне 0, иначе 0 | `Applied`, если розыска нет | — |
| `Hideout` | `InHideout`, тишина ≥ `HideoutQuietSeconds` (180 с), уровень > 0 | 0 | 820 − 110×уровень | очистка, `IsHidden = true`, поиск снят | `ResistingArrest` с тяжестью `max(2000, жар×180‰)` в `DeepSpace`, `IsHidden=false`, тайшина сбрасывается |
| `Bribe` | `BribeAllowed`, нет кулдауна (1800 с), кредитов ≥ стоимости, уровень > 0 | `600 + 900×уровень + FineDue/2` (тратится всегда) | 880 − 120×уровень + `clamp(rep/8, −100, 100)` | очистка, штраф 0, кулдаун | тратит кредиты, добавляет `BriberyAttempt` (25 000 базовой тяжести), кулдаун |
| `TransponderSwap` | `HasCleanTransponder`, `TransponderSwapAllowed`, нет кулдауна (3600 с), кредитов ≥ 4200, уровень > 0 | 4200 (тратится всегда) | 940 − 130×уровень | новый `TransponderId`, очистка, «слепая зона» 900 с, кулдаун | тратит кредиты, добавляет `TransponderForgery` (30 000), кулдаун |
| `FrontierExit` | цель ∈ `{Frontier, PirateHaven, Lawless}`, уровень > 0 | 0 | 900 − 80×уровень | очистка, юрисдикция = цель, `IsHidden = true` | добавляет `ResistingArrest` (15 000) |
| `PrisonSentence` | `PrisonStatus.Detained`, кредитов ≥ `FineDue` | `FineDue` | — (детерминированно) | штраф уплачен, очистка, `Released`, `PrisonRecords++` (+100‰ к тяжести будущих правонарушений) | — |
| `Amnesty` | фракция задана, `AmnestyAllowed`, нет кулдауна (86 400 с), репутация ≥ 600, уровень > 0 | 0 | — | очистка, штраф 0, кулдаун | — |

Отказы: `Rejected` (условия не выполнены), `NotEligible` (розыск уже сброшен / нет заключения),
`Cooldown`, `NotEnoughCredits`. `Arrest()` при уровне ≥ 3 назначает срок по правилу уровня; `EscapePrison()`
переводит в `Escaped` и добавляет `PrisonEscape` (80 000).

### 3.6. Связь с фракциями (только чтение)

`IFactionStandingSource` (`GetReputation`, `GetRelationStance`) — единственная точка чтения фракционных данных.
`FactionSystemStandingSource` оборачивает `FactionSystem` и **не вызывает мутаторов**; `NeutralFactionStandingSource` —
репутация 0 и нейтралитет. Влияние репутации: множитель штрафа (`FinePermille`), бонус к шансу взятки
(`BribeChanceBonusPermille`), чувствительность розыска (`EnforcementSensitivityPermille`, где союз
фракции-закона с потерпевшей +250‰, вражда −250‰, плюс `rep/10`), амнистия. Сила патрулей:
`PatrolStrengthPermille(level, sensitivity) = clamp(1000 + level×60 + (sensitivity−1000)/2, 100, 2000)`,
плотность патрулей в плане клампится 1000‰.

---

## 4. Характеры, политика и диалоги NPC: формулы

### 4.1. Черты и производные

10 шкал `NpcTrait`: `Aggression, Curiosity, Greed, Piety, Discipline, Humor, Loyalty, Caution, Xenophobia, Ambition`
(0…100, нейтраль 50). Производные: `Volatility = (Агр + Любоп + (100−Дисц))/3`,
`Sociability = (Юмор + Любоп + (100−Ксеноф) + Лояльн)/4`, `Devotion = (Вера + Дисц + Лояльн)/3`,
`Pragmatism = (Жадн + (100−Вера) + Дисц)/3`, `Boldness = (Агр + Амб + (100−Остор))/3`.
`Dominant`/`Secondary`/`Weakest` — экстремумы с тай-брейком по порядку перечисления.

### 4.2. Генерация профиля (`NpcProfileGenerator.Generate`)

Вход: `NpcGenerationRequest { WorldSeed, Faction, NpcSeed, Archetype?, Settlement?, RaceIndex, RaceName }`.
Корень: `NpcSeeds.Root(worldSeed, contentVersion) = Combine(worldSeed, "npc", contentVersion)`; все броски —
`For(root, purpose, seed, epoch, index)`. Шаги:

1. **Архетип** (если не задан) — взвешенный выбор: базовый вес 100 + фракционный бонус (например, у `RustRaiders`
   `Pirate +250`, `Smuggler +180`, `Mercenary +150`, `Guard −100` → вес 0; у `GreatArchitectCult` `Pilgrim/Priest +250`).
2. **Идеология** — из идеологий, близких фракции (у каждой фракции есть минимум одна; `SecularPragmatist` —
   запасная без привязки), выбор по сиду.
3. **Поселение** — заданное или из предпочитаемых архетипом (`Tribe, Town, Megacity, Dome, FloatingCity,
   OrbitalStation, AsteroidColony, Ruin`).
4. **Имя/позывной/раса** — `NpcNameGenerator` (слоги из пулов, позывной `Слово-NN`, имя расы `…+и`).
5. **Черты** — `50 + bias архетипа + range(−18…+18) + смещения идеологии`, кламп 5…95.
6. **Настроение** — базовое у архетипа, скорректированное чертами (юмор → `Cheerful`, волатильность → `Angry/Wary`,
   осторожность → `Wary`, набожность → `Awed`); интенсивность 25…74.
7. **Возраст** — 20…61 + бонус архетипа, кламп 18…78.
8. **Убеждения (2)**, **предпочтения (2)**, **антипатии (2)** — из пулов каталога с подстановкой плейсхолдеров.
9. **Компас** — `Authority = (Дисц−50) + (Амб−50)/2 + AuthorityBias`, `Tradition = (50−Любоп) + (Лояльн−50)/2 +
   TraditionBias`, `Piety = (Вера−50) + PietyBias`, `Expansion = (Амб−50) + (Агр−50)/2 + ExpansionBias`.
10. **Взгляды на 6 фракций** — стойка идеологии к цели + шум `range(−60…60)` − `(Ксенофобия−50)×3`,
    для своей фракции `+200`; страх `clamp((Осторожность−20)×8 − score/6, 0, 1000)` для чужих.
    Стойка: `Fear` при `fear ≥ 600 && score < 600`; `Allied` при `score ≥ 600`; `Trade` при `≥ 200`;
    `Neutral` при `> −200`; `Cold` при `> −600`; иначе `Hostile`. Интенсивность = `|score|` (для `Fear` — `fear`), кламп 50…1000.
11. **Биография**: `«{Name} («{Callsign}») — {Title}, поселение «{Settlement}». {первое убеждение}»`.
12. `VoiceSeed`/`NpcId` — ненулевые производные сиды.

`GenerateBatch(request, count)` — `count` (кламп 1…256) профилей с производными сидами от базового `NpcSeed`.

### 4.3. Реакции и реплики

`NpcReactionRules.Resolve(profile, situation)`: счёт
`standing/6 + raceRelation/12 − wanted×70 − (weapon ? 700 : 0) − (Xenophobia−50)×6 + (Humor−50)`.
События переопределяют реакцию: `PlayerWeaponDrawn` → `Hostile` при агрессии ≥ 60, иначе `Fearful`;
`Disaster → Grieving`, `Festival → Friendly`, `Blockade → Wary/Suspicious` (по дисциплине), `Crime → Suspicious`,
`PlayerHelped → Friendly`, `PlayerCheated → Hostile` (агрессия ≥ 65) иначе `Suspicious`,
`PlayerFactionHero → Awed` (лояльность ≥ 60) иначе `Friendly`.
Розыск ≥ 3: `Hostile` при агрессии ≥ 65, иначе `Fearful`. Оружие в руках — аналогично.
Обычный счёт: `≥ 200 → Friendly`, `≥ 50 → Greeting`, `> −80 → Businesslike` (торговец/инженер/курьер/медик) или
`Greeting`, `> −250 → Wary`, `> −450 → Suspicious`, иначе `Hostile` (или `Fearful` при настроении `Afraid`).
Интенсивность `clamp(50 + |score|/4, 50, 1000)`. Тон — `ToneFor(kind, mood)`
(`Warm`, `Neutral`, `Dry`, `Aggressive`, `Fearful`, `Reverent`, `Wry`).

`NpcDialogueSelector.Select(profile, context)` возвращает **2–4** реплики (`MaxLines` клампится в 2…4):
0 — приветствие архетипа (4 варианта из каталога), 1 — реплика реакции (2 варианта на тип реакции),
2 — мнение о фракции с максимальной интенсивностью, 3 — убеждение или событийная реплика.
Все выборы детерминированы от `VoiceSeed`/`NpcId`, события и слота. Плейсхолдеры подставляет `NpcText.Format`.

---

## 5. Отношения рас (`DarkSpace.Core.Npc.Relations`)

- **Расы** (`RaceSeat`): индекс `0…31`, имя (процедурное от `(worldSeed, index)` при отсутствии),
  необязательная фракция-законодатель `LawFaction`, архетип. `EnsureRace(index, name?, lawFaction?)`.
- **Межрасовые отношения** (`RaceRelationEntry`): симметричная матрица по паре `(min, max)`; по умолчанию
  `score = range(−700…700)` и `fear = range(100…700)` при `score < −400` из сида
  `PackRacePair(a, b)`; `TradePact = score ≥ 200` (при отрицательном счёте принудительно `false`).
  Ступени (`RaceRelationRules.KindFromScore`): `Allied ≥ 600`, `Trade ≥ 200`, `Neutral > −200`,
  `Cold > −600`, иначе `Hostile`. `SetRelation` симметричен, клампы `score −1000…1000`, `fear 0…1000`.
  Самоотношение — `1000 / Allied`.
- **Отношение игрока с расой** (`RaceStanding`): `Respect`, `Authority`, `Trust` ∈ `−1000…1000`, `Fear` ∈ `0…1000`.
  `ApplyStanding` накапливает дельты с клэмпами, `SetStanding` задаёт явно. По умолчанию при создании расы —
  сидовые `Respect ∈ −120…120`, `Trust ∈ −80…80`, остальные 0.
- **Производные эффекты** (`RaceStandingEffects`, `GetEffects(raceIndex)`):

| Эффект | Формула / порог |
|---|---|
| Сводная оценка | `Respect + Trust + Authority/2 − Fear/2` |
| Титул | `Легенда ≥ 1400`, `Авторитет ≥ 800`, `Уважаемый ≥ 300`, `Знакомый ≥ 0`, `Чужак ≥ −500`, иначе `Изгой` |
| `PricePermille` | `clamp(1150 − Respect/4 − Trust/8, 700, 1600)` |
| `MissionRewardPermille` | `clamp(900 + Respect/5 + Authority/10 − Fear/10, 500, 1800)` |
| `MissionAccess` | `Respect ≥ 200 && Trust ≥ 100` |
| `DockingAccess` | `Respect ≥ −600 && Trust ≥ −400` |
| `TradeAccess` | `Trust ≥ −700` |
| `WantedSensitivityPermille` | `clamp(1000 + Fear/5 − Respect/5, 400, 1600)` |
| `DialogueTone` | `Fear ≥ 600 → Fearful`; `Respect ≥ 400 && Trust ≥ 200 → Warm`; `Trust ≤ −300 || Respect ≤ −500 → Aggressive`; `Trust ≥ 100 → Neutral`; иначе `Dry` |

Все эффекты — данные; никакие реальные цены/миссии/розыск не изменяются.

---

## 6. JSON и устойчивость к повреждённым данным

- `WantedSaveState` (`schemaVersion = 1`), `NpcProfileSaveState` (`1`), `RaceRelationsSaveState` (`1`):
  camelCase, инвариантная культура, перечисления строками (`JsonStringEnumConverter`), комментарии/висячие запятые
  допускаются при чтении; `FromJson` бросает `InvalidDataException` на пустой/битый JSON, `null` и чужую версию;
  `TryFromJson`/`TryReadJson` возвращают `false` без исключения.
- Нормализация при загрузке (`Normalize`):
  - розыск: неизвестные перечисления → безопасные значения; отрицательные таймеры → 0, таймеры не дальше
    `CurrentSecond + 31536000`; `RemainingMilli` клампится в `0…BaseSeverityMilli`; записи с нулевым id,
    дубликатом id, нулевой/просроченной тяжестью отбрасываются; метка места обрезается до 64; список
    сортируется «старые первыми» и ограничивается 64 записями; при отсутствии доказательств штраф обнуляется.
  - NPC: неизвестные перечисления → значения по умолчанию; строки обрезаются/заменяются фолбэками
    (имя 48, позывной 32, должность 48, раса 48, био 400); `Traits` null → нейтральные 50, значения 0…100;
    убеждения ≤ 3, предпочтения/антипатии ≤ 2 без дубликатов; мнения — по одному на фракцию; дубликаты
    `NpcId` в наборе отбрасываются, лимит 512 профилей.
  - отношения рас: индексы клампятся 0…31, дубликаты мест/отношений/отношений игрока отбрасываются,
    отношения сортируются и симметричны, ссылки на отсутствующие расы удаляются, каждой расе создаётся
    отсутствующее нейтральное отношение игрока.
- Версии контента/правил розыска входят в корневой сид и сверяются при `WantedSystem.Restore`/`ReadJson`;
  несовпадение → `InvalidDataException`.

---

## 7. Примеры API

```csharp
using DarkSpace.Core.Factions;
using DarkSpace.Core.Law;

FactionSystem factions = FactionSystem.Create(worldSeed);
var law = new WantedSystem(worldSeed, standings: new FactionSystemStandingSource(factions));

// Выстрел в буфете станции Фронтира: паника, штраф на месте, охрана и запись в розыск.
StationIncidentResult shot = law.ApplyStationIncident(
    StationIncidentKind.WeaponDischarged,
    new StationIncidentContext
    {
        Jurisdiction = LawJurisdictionKind.Frontier,
        AuthorityFaction = FactionId.FreeTradersGuild,
        LocationLabel = "Буфет",
        Second = 100,
    });

// Попадание в NPC на станции столичного мира.
WantedIncidentResult hit = law.ReportIncident(new WantedIncident
{
    Reason = WantedReason.NpcAssault,
    Jurisdiction = LawJurisdictionKind.CoreWorld,
    Area = LawAreaKind.StationInterior,
    Witnesses = 3,
    Cameras = 2,
    LocationLabel = "Жилой ярус",
}, 110);

WantedResponsePlan plan = law.GetResponsePlan(); // Level, Flags, FineDueCredits, ChaseShipCount, ScanDue...
if (law.TryConsumeScan()) { /* патруль сканирует */ }

law.AdvanceTo(130); // затухание oldest-first, истечение доказательств, снятие заключения
WantedResetResult bribe = law.TryReset(WantedResetMethod.Bribe, new WantedResetContext
{
    Credits = 5000,
    Faction = FactionId.FreeTradersGuild,
    Second = 130,
});

string saved = law.ToJson();
WantedSystem restored = WantedSystem.ReadJson(saved);
```

```csharp
using DarkSpace.Core.Factions;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Npc.Relations;

NpcProfile npc = NpcProfileGenerator.Generate(new NpcGenerationRequest
{
    WorldSeed = worldSeed,
    Faction = FactionId.GreatArchitectCult,
    NpcSeed = 42UL,
    RaceIndex = 2,
    RaceName = "Аркани",
});

IReadOnlyList<NpcDialogueLine> lines = NpcDialogueSelector.Select(npc, new NpcDialogueContext
{
    PlayerName = "Иван",
    PlayerStanding = 150,
    PlayerWantedLevel = 2,
    Event = NpcEventKind.FirstMeeting,
    MaxLines = 4,
});

string npcJson = NpcProfileCodec.ToJson(npc);
NpcProfile sameNpc = NpcProfileCodec.FromJson(npcJson);

var relations = new RaceRelationsSystem(worldSeed);
relations.EnsureRace(0, "Люди", FactionId.EmpireOfDawn);
relations.SetRelation(0, 1, 450, fear: 120);
relations.ApplyStanding(0, respect: 250, authority: 100, trust: 200);
RaceStandingEffects effects = relations.GetEffects(0); // PricePermille, MissionAccess, WantedSensitivityPermille...
```

---

## 8. Риски и что дальше (следующие фазы)

- Интеграция в тик мира, `SimulationSnapshot` (новые поля последними, версия снимка), golden-ревизия и сейв v2 —
  отдельными задачами с ручным ревью golden.
- Баланс чисел (тяжесть, затухание, штрафы, шансы сброса, цены/доступы рас) — стартовые значения Phase 0,
  требуют проверки в реальной петле «Смена → рейс».
- Сиды и пороги зафиксированы версиями (`ContentVersion`/`RulesetVersion`); изменение формул требует их инкремента.
- Реакции NPC и эффекты рас пока не связаны с реальными ценами, миссиями, диалогами и полицией — это данные для
  будущих адаптеров; ядро `Factions` намеренно не изменялось.
- Побег из тюрьмы не создаёт отдельного ордера/срока давности сверх общего `PrisonEscape`-доказательства.
