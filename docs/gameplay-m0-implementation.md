# Dark Space — M0 «Смена»: реализация игрового ядра

**Дата:** 2026-12-14
**Статус:** реализовано в `src/Core/**` и `tests/**`; сборка `dotnet build DarkSpace.sln` — 0 предупреждений / 0 ошибок; тесты: **647 unit + 14 integration**, все зелёные.
**Основание:** `docs/gameplay-audit.md` §3 (MVP «Смена»), `docs/friendslop-runs-roles-loop.md` (M0), `docs/friendslop-runs-catalog.md` («Соборная десятина»), `docs/physics-v2-implementation.md`, `docs/simulation-replay.md`.
**Область изменений:** `src/Core/**`, `tests/**`, `docs/gameplay-m0-implementation.md`, `docs/simulation-replay.md`. Файлы представления (`src/Gameplay/**`, `src/UI/**`), `README.md`, `icon.svg`, `assets/**`, `MEMORY.md` не изменялись (интеграция UI — следующий шаг).

---

## 1. Кратко: что теперь умеет ядро

Соло-рейс «Смена» стал замкнутой игровой петлёй **целиком в детерминированном Core**:

1. Новая смена (`RunIndex = 0`, `RunSeed = DeriveRunSeed(worldSeed, runIndex)`) с таймером **15:00** (900 игровых секунд) и квотой **2500 кр**.
2. На станции — детерминированная доска из **3 контрактов** (`Delivery`, `Survey`, `Supply`) с наградами, репутацией, дедлайнами, целями и брифингами.
3. `AcceptMissionCommand` (на станции, без активного контракта) ставит цель автоматически, сдвигает курсор доски за выбранный индекс и выдаёт уведомление.
4. Прогресс по типам:
   - **Доставка:** виртуальный груз; посадка на целевую планету (`DockCommand` → 8 с снижения → `Landed`) → `ReadyToReport`; `DockStationCommand` на домашней станции → выплата.
   - **Разведка:** удержание в зоне сканирования `SurveyHoldSeconds = 3 с` (или посадка на цель) → `ReadyToReport`; станция → выплата.
   - **Снабжение:** покупка `N` ед. товара на рынке станции (лимит трюма 50 ед.); посадка на цель списывает `N` ед. (если не хватает — отказ с уведомлением, контракт остаётся активным) → `ReadyToReport`; станция → выплата.
5. Каждое действие и каждый отказ пишутся в детерминированную ленту `Notices` с монотонным `Id` и стабильным `Code`.
6. Смена закрывается статусом `QuotaMet`, `TimeExpired`, `ShipDestroyed` или `Abandoned`; в снимке доступны все метрики «Полётного листа» (`RunSnapshot`).
7. `NextRunCommand` («Ещё рейс») запускает новую смену `RunIndex + 1` в том же мире с новым сидом, новыми контрактами, полным баком, стартовыми кредитами и пустым трюмом.
8. Торговый трюм ограничен 50 ед.; заправка на станции — 2 кр./ед. полного бака (с округлением вверх); торговля и заправка сообщают причины отказа.
9. Реальный автопилотный тест `RunFeasibilityTests` проходит полный рейс доставки **без телепортов** (отход от станции, суперкруиз 1 AU/с, посадка 8 с, взлёт 4 с, возврат и стыковка) и укладывается в дедлайн контракта и в 900 с смены.

---

## 2. Константы и баланс

Все константы — в `WorldSimulation` (кроме констант генератора — в `MissionGenerator`).

| Константа | Значение | Смысл |
|---|---:|---|
| `WorldSimulation.StartingCredits` | 1000 | стартовый капитал (без изменений) |
| `WorldSimulation.RunTimeLimitSeconds` | 900.0 | длительность смены (15:00), игровые секунды |
| `WorldSimulation.RunQuotaCredits` | 2500.0 | квота по заработку с контрактов |
| `WorldSimulation.TradeCargoCapacity` | 50 | лимит торгового трюма, ед. |
| `WorldSimulation.RefuelPricePerUnit` | 2.0 | кр. за единицу топлива; стоимость = `ceil((MaxFuel − Fuel) × 2)` |
| `WorldSimulation.SurveyHoldSeconds` | 3.0 | удержание в зоне сканирования |
| `WorldSimulation.SurveyRadiusFactor` | 4.0 | базовая зона = `4 × LandingApproachRadius` (4 × 40R = 160R) |
| `WorldSimulation.SurveyDriftFactor` | 3.0 | компенсация орбитального дрейфа планеты V2 (см. §4) |
| `WorldSimulation.MaxNotices` | 30 | ёмкость ленты уведомлений (старые вытесняются) |
| `WorldSimulation.MaxActiveMissions` | 1 | одновременно активен только один контракт |
| `WorldSimulation.RunTimeWarning60Seconds` / `RunTimeWarning10Seconds` | 60 / 10 | пороги предупреждений таймера |
| `WorldSimulation.LowFuelWarningFraction` | 0.2 | порог предупреждения о низком топливе |
| `WorldSimulation.MissionExpiredReputationPenalty` | 5 | штраф репутации за дедлайн/закрытие смены/гибель |
| `WorldSimulation.MissionAbandonedReputationPenalty` | 3 | штраф за отказ от контракта/смену системы |
| `MissionGenerator.OfferCount` | 3 | предложений на доске (по `gameplay-audit.md` §3.4–3.5) |
| `MissionGenerator.MaxTargetBodyIndex` | 6 | цель — планета `1..min(BodyCount−1, 6)`, иначе 0/запасной вариант |
| `DeliveryMinReward` / `DeliveryMaxReward` | 500 / 800 | награда доставки, кр. |
| `SurveyMinReward` / `SurveyMaxReward` | 400 / 650 | награда разведки, кр. |
| `SupplyMinReward` / `SupplyMaxReward` | 650 / 950 | награда снабжения, кр. |
| `DeliveryRepMin` / `DeliveryRepMax` | 6 / 10 | репутация за доставку/снабжение |
| `SurveyRepMin` / `SurveyRepMax` | 5 / 8 | репутация за разведку |
| `MissionGenerator.SupplyPurchaseBudgetCredits` | 600 | верхняя граница закупки товара для «Снабжения» (из стартовых 1000) |

Дедлайны (с 2026-12-16 — с учётом дистанции, типа и времени на месте; подробности и замеры — `docs/contract-deadlines.md`): `clamp(round((2·a_target / 0.1 + ground(type) + jitter) · 1.2), min, max)`, где `jitter ∈ [0; 30]` с, `a_target` — большая полуось цели в AU, `ground`: доставка `45 + 120` (вылазка), разведка `45 + 30 + SurveyHoldSeconds`, снабжение `45 + 120 + 40` (рынок); границы: доставка `300..600`; разведка `240..560`; снабжение `360..660` (публичные константы `MissionGenerator.*DeadlineMinSeconds` / `*DeadlineMaxSeconds`). Публичная функция — `MissionGenerator.DeadlineFor(type, orbitAu, jitter)`.

Количество груза: доставка 4–10 ед. (виртуальный груз, в `TradeCargo` не попадает); снабжение 5–10 ед. (урезается по запасу свежего рынка и бюджету 600 кр.); разведка — 0.

---

## 3. Новые файлы и публичный API

### 3.1. Контракты и уведомления (`namespace DarkSpace.Core.Simulation.Missions`)

| Файл | Тип | Назначение |
|---|---|---|
| `src/Core/Simulation/Missions/MissionType.cs` | `enum MissionType` | `Delivery`, `Survey`, `Supply` |
| `src/Core/Simulation/Missions/MissionStatus.cs` | `enum MissionStatus` | `Offer`, `Accepted`, `InTransit`, `ReadyToReport`, `Completed`, `Failed`, `Expired`, `Abandoned` (терминальные статусы участвуют в переходах/тестах; активный контракт в снимке — `Accepted`/`InTransit`/`ReadyToReport`) |
| `src/Core/Simulation/Missions/MissionOffer.cs` | `record MissionOffer` | `OfferIndex`, `Type`, `Title`, `Summary`, `TargetBodyIndex`, `TargetPlanetName`, `CommodityId`, `Quantity`, `RewardCredits`, `RewardReputation`, `DeadlineSeconds`, `HoldSeconds`, `Faction` |
| `src/Core/Simulation/Missions/MissionState.cs` | `record MissionState` | `Offer`, `Status`, `AcceptedAtSimTime`, `DeadlineSimTime`, `ProgressSeconds` |
| `src/Core/Simulation/Missions/SimulationNotice.cs` | `enum NoticeKind { Info, Success, Warning, Danger }`, `record SimulationNotice(long Id, NoticeKind Kind, string Code, string Text)` | лента событий |
| `src/Core/Simulation/Missions/MissionGenerator.cs` | `static class MissionGenerator` | `GenerateOffers(worldSeed, galaxyIndex, systemIndex, runIndex, offerCursor, model)`, `GenerateOffer(..., offerIndex, model)`; чистая детерминированная генерация без `System.Random`/`DateTime`/культуры |

Генератор зависит только от `(worldSeed, galaxyIndex, systemIndex, runIndex, offerIndex)` и неизменяемых данных системы (планеты, орбиты, экономика, фракция). Для «Снабжения» проверка запаса/цены делается по **свежему** `StationMarket(economy, system.Seed)`, поэтому генерация не зависит от того, что игрок уже купил/продал, и предложение с тем же `OfferIndex` всегда одинаково (в том числе при перекрытии досок `cursor` и `cursor+1`).

Типы на доске: перестановка `Delivery/Survey/Supply`, зависящая от сида смены, назначается по `offerIndex % 3`, поэтому любые три подряд идущих индекса (при наличии хотя бы одной приземляемой планеты) содержат все три типа. В системе без приземляемых планет (только газовые гиганты) все предложения — `Survey`.

### 3.2. Смена и «Полётный лист» (`namespace DarkSpace.Core.Simulation.Run`)

| Файл | Тип | Поля/методы |
|---|---|---|
| `src/Core/Simulation/Run/RunStatus.cs` | `enum RunStatus` | `Active`, `QuotaMet`, `TimeExpired`, `ShipDestroyed`, `Abandoned` |
| `src/Core/Simulation/Run/RunRank.cs` | `static class RunRank` | `TitleFor(completedMissions)` — звание по числу выполненных контрактов (0–1 «Пассажир до стыковки», 2–3 «Курьер на испытательном сроке», 4–5 «Штатный логист Прихода», 6+ «Любимец Великого Архитектора (по документам)») |
| `src/Core/Simulation/Run/RunSnapshot.cs` | data-only `record RunSnapshot` | `RunIndex`, `RunSeed`, `Status`, `TimeLimitSeconds`, `TimeRemainingSeconds`, `ElapsedSeconds`, `QuotaCredits`, `EarnedCredits`, `MissionRewardCredits`, `TradeProfitCredits`, `RefuelSpentCredits`, `MissionsCompleted`, `MissionsFailed`, `MissionsExpired`, `MissionsAbandoned`, `ReputationDelta`, `Faction`, `FactionName`, `RankTitle` |

`RunSnapshot` — единый источник данных для «Полётного листа» (`RunSummaryPanel`): статус, время, квота/заработано, награды, торговая прибыль, расходы на заправку, счётчики контрактов, изменение репутации за смену, фракция и звание.

### 3.3. Команды (`namespace DarkSpace.Core.Simulation`, `CommandType`, `CommandCodec`)

В `CommandType` добавлены в конец (значения старых команд не менялись): `AcceptMission`, `AbandonMission`, `Refuel`, `NextRun`, `AbandonRun`.

| Команда | Payload | Условия/эффект |
|---|---|---|
| `AcceptMissionCommand(PlayerId, Sequence, OfferIndex)` | `offerIndex` — **абсолютный** `MissionOffer.OfferIndex` с текущей доски (не слот 0..2!) | только `RunStatus.Active`, не уничтожен, `DockedStation`, нет активного контракта, индекс есть на доске. Ставит `TargetBodyIndex = offer.TargetBodyIndex`, создаёт `MissionState(Accepted, SimTime, SimTime+DeadlineSeconds, 0)`, сдвигает курсор: `offerCursor = OfferIndex + 1`, перегенерирует доску, уведомление `mission-accepted`. |
| `AbandonMissionCommand(PlayerId, Sequence)` | — | только `Active`, `DockedStation`, есть активный контракт. `MissionsFailed++`, `MissionsAbandoned++`, репутация −3, контракт снят (`Abandoned`), уведомление `mission-abandoned`. |
| `RefuelCommand(PlayerId, Sequence)` | — | только `Active`, не уничтожен, `DockedStation`. Полный бак: `ceil((MaxFuel−Fuel)×2 − 1e-9)` кр., `Fuel = MaxFuel`, `RefuelSpentCredits += стоимость`, уведомление `refuel`. Отказы: не на станции / смена закрыта / бак полон / не хватает кредитов — с уведомлением. |
| `NextRunCommand(PlayerId, Sequence)` | — | только при `RunStatus != Active` (иначе `next-run-denied`). Запускает `RunIndex + 1` (см. §6). |
| `AbandonRunCommand(PlayerId, Sequence)` | — | только `Active`: активный контракт расторгается (если есть, −3), статус `Abandoned`, уведомление `run-abandoned`; «Полётный лист» доступен, `NextRun` разрешён. |

`CommandCodec` кодирует/декодирует все пять команд; `GameServer(ulong worldSeed, int runIndex = 0)` пробрасывает `runIndex` в `WorldSimulation`.

### 3.4. Изменения `SimulationSnapshot` (схема v6)

В конец позиционного `record SimulationSnapshot` (после `Landing`) добавлены поля:

| Поле | Тип | Содержимое |
|---|---|---|
| `Run` | `RunSnapshot` | состояние смены и итоги «Полётного листа» |
| `Mission` | `MissionState?` | активный контракт или `null` |
| `MissionOffers` | `IReadOnlyList<MissionOffer>` | текущая доска (3 предложения, абсолютные `OfferIndex`) |
| `Notices` | `IReadOnlyList<SimulationNotice>` | лента уведомлений (старые → новые, ≤ `MaxNotices`) |
| `Reputation` | `IReadOnlyDictionary<FactionType, int>` | репутация по всем 4 фракциям в порядке enum (включая нули) |
| `TradeCargoCapacity` | `int` | 50 |

Все новые типы снимка — data-only records без вычисляемых свойств; строки (`Title`, `Summary`, `FactionName`, `RankTitle`, `Text`) формируются в ядре детерминированно и не зависят от текущей культуры. `SnapshotDigest.FormatVersion = "darkspace-snapshot-v6"`, `DecimalPlaces = 12` (квант 1e-12 AU ≈ 0.15 м, как в v5).

### 3.5. Публичные свойства/методы `WorldSimulation`

- Конструктор: `WorldSimulation(ulong worldSeed, ShipPhysicsProfile? profile = null, int runIndex = 0)` (отрицательный `runIndex` — `ArgumentOutOfRangeException`).
- `int RunIndex`, `ulong RunSeed`, `RunStatus RunStatus`, `double RunTimeRemaining`, `double EarnedCredits`, `MissionState? ActiveMission`, `IReadOnlyList<MissionOffer> MissionOffers`, `int TradeCargoUsed`.
- `static ulong DeriveRunSeed(ulong worldSeed, int runIndex)` — `SeedHelper.Combine(worldSeed, "run-seed", (uint)runIndex)`.
- `static double SurveyRadiusFor(StarSystemModel model, int bodyIndex)` и `double SurveyRadius(int bodyIndex)` — радиус зоны сканирования (см. §4).
- Изменённые методы: `SetCurrentSystem` (сбрасывает курсор и генерирует доску под новую систему; при смене системы с активным контрактом — расторжение с −3), `Advance` (в конце тика `UpdateRunAndMission`), `CaptureSnapshot` (новые поля), `ApplyDockStation` (guided capture + поворот носом наружу + завершение контракта + уведомления), `ApplyDock` (`WorldSimulation.Landing.cs`: уведомления об отказах/старте посадки), `DestroyShip` (провал активного контракта и `ShipDestroyed`).

---

## 4. Адаптация масштаба и правил под физику V2

В V2 (`docs/physics-v2-implementation.md`): 1 AU, орбиты 0.3–40 AU, скорость корабля 0.02 AU/с, суперкруиз 1.0 AU/с (автосброс на зазоре 0.04444 AU), станция — 2 км с зоной захвата 0.05 AU, корабли садятся с коридора 40R (8 с снижение, 4 с взлёт, топливо 1.5 + 2.5), газовые гиганты и звезда при контакте уничтожают корабль. Поэтому правила из `gameplay-audit.md` адаптированы так:

1. **Зона разведки.** Старое `4 × DockRadius` в V2 дало бы ~4R ≈ 1.7e-4 AU (25 тыс. км) вокруг движущейся планеты — удержать 3 с невозможно (планета на 1 AU движется ~0.01 AU/с, за 3 с уходит ~0.03 AU, а локальный фрейм не-хозяйской планеты всего `8R`). Формула адаптации:
   `SurveyRadius = max(4 × LandingApproachRadius (4×40R=160R), SurveyDriftFactor × √(μ★/a) × SurveyHoldSeconds)`, `SurveyDriftFactor = 3`.
   Для землеподобной планеты на 1 AU это ≈ 0.094 AU, на 10 AU ≈ 0.03 AU; для газового гиганта — доминирует `160R ≈ 0.076 AU`. Зона покрывает орбитальный дрейф планеты за время удержания, при этом сканирование остаётся «держитесь в зоне 3 с»; посадка на цель по-прежнему завершает разведку сразу. Радиус доступен UI через `WorldSimulation.SurveyRadiusFor(model, bodyIndex)` / `sim.SurveyRadius(bodyIndex)`.
2. **Цели доставки/снабжения — только приземляемые планеты** (не `GasGiant`): `DockCommand` на газовый гигант в V2 отклоняется/уничтожает. Разведка может целиться в любую планету, включая газовый гигант.
3. **Дальность и дедлайны.** Дедлайны масштабируются по большой полуоси цели и типу контракта (`docs/contract-deadlines.md`): опорная скорость пилота 0.1 AU/с (вдесятеро ниже суперкруиза 1 AU/с — запас на разгон, торможение и ручное наведение), плюс время на стыковку/посадку/вылазку (доставка 45+120 с, разведка 45+30+hold с, снабжение 45+120+40 с) и множитель 1.2; границы 300–600 / 240–560 / 360–660 с. Реальный автопилотный рейс доставки занимает 34–46 с на 1.4–4.2 AU, так что новые сроки дают запас на вылазку и ручной пилотаж (тест `RunFeasibilityTests`); для 2500 кр достаточно 3–4 контрактов (максимум 2×950 < 2500).
4. **Посадка = `Landed`.** В V2 `DockCommand` запускает 8-секундное снижение; контракт переходит в `ReadyToReport` по касанию (`CompleteLanding`/`BeginTouchdown` → `OnLandedOnBody`), а не по нажатию F. `DockedStation` по-прежнему guided capture в 0.05 AU.
5. **Отход от станции.** Guided capture теперь разворачивает корабль носом по нормали дока наружу (`Quaternion.FromToRotation(Forward, outward)`): в V2 первый же тик тяги вперёд иначе врезался бы в 2-км станцию (контактная скорость мала, корабль «залипал» бы на поверхности). Тест `MissionFlowTests.Undock_AfterStationDock_ThrustForward_ClearsStationSafely` проверяет безопасный отход.
6. **Свежий рынок в генераторе.** Запас/цена для «Снабжения» считаются по свежему `StationMarket`, а не по изменяемому рынку симуляции; количество урезается до запаса и бюджета 600 кр. Это сохраняет детерминизм предложений при покупках игрока.
7. **Культурная инвариантность.** `DescriptionGenerator.DescribePlanet` теперь форматирует гравитацию через `InvariantCulture` (раньше `:0.0` зависело от культуры ОС и попадало в `MissionOffer.Summary`, меняя digest под `ru-RU`/`en-US`). Все новые тексты уведомлений/брифингов используют `InvariantCulture`/`InvariantText`.

---

## 5. Поток контракта и уведомления

### 5.1. Переходы

- `AcceptMissionCommand` → `Accepted` (пока корабль на станции). Первый тик вне станции/планеты → `InTransit`.
- `OnLandedOnBody(bodyIndex)` при касании целевой планеты:
  - `Delivery` → `ReadyToReport` (уведомление «Груз доставлен. Вернитесь на станцию за расчётом: G — стыковка.»);
  - `Survey` → `ReadyToReport`, `ProgressSeconds = HoldSeconds` («Данные сняты…»);
  - `Supply` → если `TradeCargo[commodityId] ≥ Quantity`, списывается ровно `Quantity` и `ReadyToReport` («Груз сдан…»); иначе уведомление `mission-supply-short` с `have / need`, контракт остаётся активным (можно вернуться на станцию, докупить и прилететь снова).
- `UpdateRunAndMission` каждый тик (после физики/ПК и инкремента `SimTime`/`Tick`):
  1. `Accepted → InTransit` при отходе от станции.
  2. Дедлайн: строго `SimTime > DeadlineSimTime` (в том числе для `ReadyToReport`) → `MissionsFailed++`, `MissionsExpired++`, репутация −5, уведомление `mission-expired`, контракт снят. Курсор доски уже сдвинут при принятии, поэтому можно сразу брать следующий контракт.
  3. `Survey`: пока `Accepted/InTransit` и корабль в зоне (`DockedBodyIndex == цель` или расстояние ≤ `SurveyRadius`) — `ProgressSeconds += dt` (накопительно; вне зоны не растёт и не сбрасывается) до `HoldSeconds`; по достижении — `ReadyToReport` и `mission-ready`.
  4. Если `ReadyToReport` и `DockedStation` (в т.ч. разведка планеты-хозяина) — завершение контракта.
  5. Таймер смены: `Elapsed += dt`, `TimeRemaining = max(0, 900 − Elapsed)`; одноразовые уведомления `run-time-60` (Warning) и `run-time-10` (Danger) при `TimeRemaining ≤ 60/10`; при `Elapsed ≥ 900 − 1e-9` — активный контракт проваливается (`Expired`, −5, `mission-expired`), статус `TimeExpired`, уведомление `run-time-expired`.
  6. Топливо: `fuel-low` (Warning) при `Fuel ≤ 0.2·MaxFuel`, `fuel-empty` (Danger) при `Fuel ≤ 0`; флаги сбрасываются при заправке/росте топлива.
- Завершение на станции (`CompleteMissionAtStation`): выплата `RewardCredits` в `Credits`, `EarnedCredits`, `MissionRewardCredits`; `MissionsCompleted++`; репутация `+RewardReputation` (с клампом; в `Run.ReputationDelta` пишется фактическое изменение); уведомление `mission-completed`; если `EarnedCredits ≥ 2500` — `EndRun(QuotaMet)` + `run-quota-met`. Повторная стыковка/команда выплату не дублирует (контракт уже `null`).
- Закрытие смены замораживает таймер и блокирует принятие контрактов; физика мира при этом продолжает тикать (чтобы не ломать физические тесты/реплеи; UI показывает «Полётный лист» и блокирует ввод).

Провал активного контракта при закрытии смены: `TimeExpired`/`ShipDestroyed` → `Failed/Expired` с −5; `AbandonRunCommand` и смена системы (прыжок) → `Abandoned` с −3. Все счётчики и репутация отражаются в `RunSnapshot`.

### 5.2. Коды уведомлений (`SimulationNotice.Code`)

| Группа | Коды |
|---|---|
| Смена | `run-started`, `run-time-60`, `run-time-10`, `run-time-expired`, `run-quota-met`, `run-ship-destroyed`, `run-abandoned`, `next-run-denied`, `run-abandon-denied` |
| Контракты | `mission-accepted`, `mission-accept-denied`, `mission-ready`, `mission-completed`, `mission-supply-short`, `mission-expired`, `mission-failed`, `mission-abandoned`, `mission-abandon-denied` |
| Стыковка/посадка | `station-docked`, `station-dock-far`, `station-dock-denied`, `planet-dock-no-target`, `planet-dock-gas-giant`, `planet-dock-fuel`, `planet-dock-far`, `planet-dock-busy`, `planet-dock-supercruise`, `landing-started`, `landed`, `takeoff-started`, `takeoff-complete` |
| Торговля/заправка | `trade-buy`, `trade-buy-partial`, `trade-sell`, `trade-sell-partial`, `trade-denied`, `trade-cargo-full`, `trade-out-of-stock`, `trade-no-credits`, `trade-sell-none`, `item-buy`, `item-sell`, `item-denied`, `item-no-credits`, `item-not-owned`, `refuel`, `refuel-full`, `refuel-credits`, `refuel-denied` |
| Топливо | `fuel-low`, `fuel-empty` |

`Id` начинается с 1 и строго возрастает в рамках экземпляра `WorldSimulation` (не сбрасывается при `NextRun`). Лента хранит последние `MaxNotices = 30`; тексты — готовый русский текст, инвариантный к `CurrentCulture`.

---

## 6. Семантика «Ещё рейс» (`NextRunCommand`)

Разрешено только при `RunStatus != Active`. При применении:

- `RunIndex += 1`, `RunSeed = DeriveRunSeed(WorldSeed, RunIndex)`.
- Смена: `Status = Active`, `TimeRemaining = 900`, `Elapsed = 0`, все счётчики/награды/`TradeProfitCredits`/`RefuelSpentCredits`/`ReputationDelta` = 0, флаги предупреждений сброшены.
- Корабль/экономика: `Credits = StartingCredits (1000)`, `Fuel = MaxFuel`, `TradeCargo` и `Cargo` очищены, `Destroyed = false`; `SetCurrentSystem(GalaxyIndex, SystemIndex)` пересоздаёт систему/рынок, сбрасывает док/посадку/суперкруиз/цель и ставит корабль к станции; `TargetBodyIndex = -1`.
- Контракты: активный контракт снят, `offerCursor = 0`, доска перегенерирована под новый `RunIndex`.
- Уведомления: список очищен, добавлен новый `run-started` («СМЕНА N ОТКРЫТА…») с очередным монотонным `Id`.
- **Сохраняется:** `WorldSeed`, `GalaxyIndex`, `SystemIndex`, `SimTime` (глобальные часы симуляции не сбрасываются; дедлайны новых контрактов отсчитываются от текущего `SimTime`), репутация фракций (`Reputation` — мировое состояние; `Run.ReputationDelta` новой смены начинается с 0), состояние бортового ПК `Archi16` (не сбрасывается).
- Тик, в котором применена `NextRunCommand`, уже выполняется как первый тик новой смены (в снимке `TimeRemaining ≈ 900 − dt`, `Elapsed = dt`). Начальный снимок до первого `Advance` имеет ровно 900/0.

---

## 7. Золотой снимок и digest v6

- `SnapshotDigest.FormatVersion = "darkspace-snapshot-v6"`, `DecimalPlaces = 12`.
- Схема снимка расширена полями `Run`, `Mission`, `MissionOffers`, `Notices`, `Reputation`, `TradeCargoCapacity` (последними, порядок фиксирован).
- Golden-сценарий `SimulationReplayTests.EliteFlight_MatchesReviewedGolden` не менялся (сид `0x51A7`, 660 тиков 1/60, `EliteAligned`); физические величины совпадают с v5: `Speed = 0.0010601398425966898 AU/s`, `Fuel = 45.0` (`45.000000000000284`), `Position = (-0.28206732258909994, -0.1430664299396247, 0.06300142174252557)`, `Supercruise = false`, `Landing.Phase = None`, `Destroyed = false`. В снимке на 660-м тике: `RunIndex = 0`, `Run.Status = Active`, `TimeRemaining = 889 c`, `Mission = null`, 3 предложения, уведомление `run-started` (Id 1), репутация 4×0, `TradeCargoCapacity = 50`.

| | v5 (до M0) | v6 (после M0) |
|---|---|---|
| Hash | `413e1644d1e697bd0806968b04cbaa3daf16f7644daac5b4ede5d49c3a23471d` | `933bf2c4323c60a8fdb5e5d90517b01090416c233ce562c04ea0879a156ae45e` |
| Формат | `darkspace-snapshot-v5` | `darkspace-snapshot-v6` |
| Отличия схемы | `Landing` | + `Run`, `Mission`, `MissionOffers`, `Notices`, `Reputation`, `TradeCargoCapacity` |

Промежуточный локальный хеш `5c5f1d0f738feb5f7584f67e5c1967be70a23daf0e7ea3160109aa3279a94436` был получен под `ru-RU` до исправления `DescriptionGenerator` на `InvariantCulture` (`гравитация 0,4g` в `PlanetData.Description` попадала в брифинги). После фикса хеш `933bf2c4…` одинаков для `ru-RU` и `en-US` (проверяется `NoticesTests.Notices_TextAndOffers_AreIndependentOfCurrentCulture` и `DigestV6Tests`). Литерал в тесте не обновлять автоматически; см. `docs/simulation-replay.md`.

---

## 8. Тесты (647 unit + 14 integration, все зелёные)

Новые файлы unit-тестов:

| Файл | Что проверяет |
|---|---|
| `tests/UnitTests/MissionGeneratorTests.cs` | детерминизм по аргументам, стабильность `OfferIndex` при перекрытии досок, зависимость от `runIndex`/курсора/сида, наличие всех 3 типов, диапазоны наград/репутации/дедлайнов/количеств, приземляемые цели, бюджет/запас «Снабжения», масштаб дедлайна от орбиты, одна планета/нет планет, валидация аргументов |
| `tests/UnitTests/MissionFlowTests.cs` | принятие (цель, курсор, статусы), отказы принятия, `Accepted → InTransit`, полный цикл `Delivery` (выплата один раз, репутация, повторная стыковка), `Supply` без товара/с товаром/сохранение прочего груза, `Survey` накопление/пауза/завершение и посадка на цель, дедлайн (включая `ReadyToReport`), отказ от контракта, отказ при закрытой смене, безопасный отход от станции |
| `tests/UnitTests/RunLifecycleTests.cs` | начальный снимок смены, `runIndex`/`RunSeed`, таймер, запрет `NextRun` в активной смене, полный сброс и новая доска в `NextRun`, восстановление после гибели корабля, детерминизм двух прогонов |
| `tests/UnitTests/QuotaAndTimerTests.cs` | достижение квоты и заморозка таймера, отказ новых контрактов, предупреждения 60/10 с и `TimeExpired`, провал активного контракта при истечении времени/гибели/отказе от смены, разные `RunIndex` |
| `tests/UnitTests/NoticesTests.cs` | монотонные `Id` и лимит 30, культурная инвариантность текстов/предложений/digest, `fuel-low`/`fuel-empty`, причины отказов стыковки, уведомления посадки/взлёта |
| `tests/UnitTests/TradeCargoCapacityTests.cs` | лимит 50 ед., частичная покупка и отказ «трюм полон», освобождение места продажей, общий лимит для нескольких товаров, убыточный спред и `TradeProfitCredits`, отказы без денег/запаса/стыковки |
| `tests/UnitTests/RefuelTests.cs` | заправка только на станции, формула `ceil((MaxFuel−Fuel)×2)`, полный бак, нехватка кредитов, закрытая смена |
| `tests/UnitTests/RunFeasibilityTests.cs` | реальный автопилотный рейс доставки по физике V2 без телепортов: отход, торможение, наведение, суперкруиз, автосброс, подход, посадка 8 с, взлёт 4 с, возврат, стыковка, выплата — в дедлайн и в 900 с |
| `tests/UnitTests/DigestV6Tests.cs` | формат v6/12 знаков, квантование, зависимость hash от `Landing`, `Run`, `Mission`, `MissionOffers`, `Notices`, `Reputation`, `TradeCargoCapacity`, round-trip `MessageCodec` с активным контрактом/уведомлениями/репутацией (заменил `DigestV5Tests.cs`) |

Миграция существующих тестов: `CommandCodecTests.AllCommands` (+`AcceptMissionCommand`, `AbandonMissionCommand`, `RefuelCommand`, `NextRunCommand`, `AbandonRunCommand`), `SimulationReplayTests` (golden v6 и проверка новых полей), `ScalePhysicsTests` (ожидание версии v6), `MultiplayerLoopbackIntegrationTests` (+`Server_MissionCommandsAndGameplaySnapshot_RoundTripOverLoopback`: приём/отказ/`Refuel`/`AbandonRun`/`NextRun` и снимок с активным контрактом через loopback). Остальные существующие тесты (включая `StationTradingTests`, `WorldSimulationTests`, `LandingTests`, физику/реплей) прошли без изменения ожиданий.

Проверки: `dotnet build DarkSpace.sln` — 0 warning / 0 error; `dotnet test tests/UnitTests/UnitTests.csproj` — 647/647; `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — 14/14. Локальная ОС — `ru-RU`; golden теперь культурно-инвариантен.

---

## 9. Что нужно UI (следующий субагент)

Всё состояние — в `SimulationSnapshot`; UI только читает снимок и отправляет команды через `GameClient.Send(...)`/`GameServer`. Новые типы лежат в `DarkSpace.Core.Simulation.Missions` и `DarkSpace.Core.Simulation.Run`, команды — в `DarkSpace.Core.Simulation`.

- **Доска (`MissionPanel`, клавиша `L` на станции):** `snapshot.MissionOffers` (3 карточки; в `AcceptMissionCommand` передавать **`offer.OfferIndex`**, а не индекс массива); `offer.Type`, `Title`, `Summary`, `TargetPlanetName`, `CommodityId`/`Quantity`, `RewardCredits`, `RewardReputation`, `DeadlineSeconds`, `Faction`, `snapshot.Run.QuotaCredits/EarnedCredits/TimeRemainingSeconds`. При активном контракте `snapshot.Mission != null` — показывать сообщение «Контракт уже активен…» или кнопку `AbandonMissionCommand` (только при `snapshot.DockedStation`).
- **Трекер контракта:** `snapshot.Mission.Status` (`Accepted`/`InTransit`/`ReadyToReport`), `Mission.Offer` (цель/тип/награда), `Mission.ProgressSeconds` / `Offer.HoldSeconds` для разведки, `Mission.DeadlineSimTime - snapshot.SimTime` — остаток срока, `snapshot.TargetBodyIndex` уже выставлен при принятии.
- **Зона разведки:** радиус в AU — `WorldSimulation.SurveyRadiusFor(model, targetBodyIndex)` (или `sim.SurveyRadius(...)`), если нужно рисовать/сравнивать дистанцию; `SystemFlightView` уже имеет `model`.
- **HUD-строка смены:** `snapshot.Run.RunIndex + 1`, `EarnedCredits / QuotaCredits`, `TimeRemainingSeconds` (краснеть < 60 с); кредиты `snapshot.Credits`; трюм — `sum(snapshot.TradeCargo.Values)` / `snapshot.TradeCargoCapacity`; топливо `snapshot.Fuel` / `ShipPhysicsProfile.Default.FuelMass`; статус `snapshot.Run.Status`.
- **Тосты:** отслеживать `snapshot.Notices` по возрастанию `Id` (показывать новые относительно последнего показанного; `Id` не сбрасывается между сменами; `Kind` — цвет/тон, `Code` — для звука/логики, `Text` — готовый текст). Лента может содержать до 30 записей.
- **Рынок:** `TradeCargoCapacity` (50), `TradeCargo` (словарь id→кол-во), `TradeCargoUsed` в снимке нет — суммировать значения `TradeCargo`; команды `BuyCommodityCommand`/`SellCommodityCommand` уже возвращают причины отказа в `Notices` (включая частичную покупку).
- **Заправка (клавиша `R` на станции):** `RefuelCommand`; показывать `Fuel`, стоимость можно оценить как `ceil((MaxFuel−Fuel)×2)`.
- **«Полётный лист» (`RunSummaryPanel`):** показывать при `snapshot.Run.Status != RunStatus.Active`. Все поля в `snapshot.Run`: `Status`, `EarnedCredits/QuotaCredits`, `MissionsCompleted`, `MissionsFailed` (+ `MissionsExpired`, `MissionsAbandoned`), `MissionRewardCredits`, `TradeProfitCredits`, `RefuelSpentCredits`, `ElapsedSeconds`/`TimeRemainingSeconds`, `Fuel`, `ReputationDelta`, `FactionName`, `RankTitle`. Кнопки: `Enter` → `NextRunCommand` (разрешено только при закрытой смене), `Esc` → меню / при желании `AbandonRunCommand` для досрочного выхода.
- **Момент завершения контракта:** выплата происходит в тике `DockStationCommand` (или автоматически, если `ReadyToReport` и корабль уже на станции); `snapshot.Mission` становится `null`, `Run.EarnedCredits` растёт; при `EarnedCredits ≥ QuotaCredits` в том же тике `Run.Status = QuotaMet`.
- **Важно:** не мутировать состояние мира из UI; не использовать `CurrentCulture` для отображения чисел контрактов (строки уже готовы в ядре).

---

## 10. Оговорки и отличия от буквы промпта/документа

1. **Предложений на доске — 3, а не 4–6:** взято из `gameplay-audit.md` §3.4–3.5 (3 предложения на курсор, пример доски); доска обновляется при принятии (курсор = выбранный `OfferIndex + 1`), при смене системы и в `NextRun`. Отдельного истечения срока у невыбранных предложений нет — они живут до принятия/смены/нового рейса.
2. **Репутация фракций сохраняется между сменами** (мировое состояние); в `RunSnapshot` для «Полётного листа» есть `ReputationDelta` — изменение именно за текущую смену. Если продукт решит сбрасывать репутацию в `NextRun`, это одна строка в `ApplyNextRun`.
3. **`NextRun` сбрасывает** кредиты, топливо, `TradeCargo` и `Cargo`, рынок/систему, док/посадку, активный контракт, доску, уведомления; **не сбрасывает** `SimTime`, репутацию и состояние `Archi16`.
4. **Таймер смены** идёт по тикам `Advance` (`deltaSeconds`), а не по `SimTime`-разнице, поэтому переживает `NextRun` с непрерывным `SimTime`; первый тик после `NextRunCommand` уже расходует `dt`.
5. **Поведение после закрытия смены:** ядро не замораживает физику/полёт (нужно для физических тестов и реплеев), но блокирует приём контрактов, заправку (после закрытия — `refuel-denied`) и замораживает таймер/итоги; UI должен блокировать ввод на «Полётном листе».
6. **Дополнительные штрафы:** провал активного контракта при `TimeExpired`/`ShipDestroyed` — репутация −5; при `AbandonRun`/смене системы — −3 (как отказ). Все они видны в `Notices` и `RunSnapshot`.
7. **`AbandonRunCommand`** добавлена как явная команда досрочного выхода из смены (в документе упомянута опционально/выход в меню); `AbandonMissionCommand` требует стыковки со станцией.
8. **Газовая планета/звезда:** контакт по-прежнему уничтожает корабль (V2), это переводит смену в `ShipDestroyed` и проваливает активный контракт.
9. **Golden:** `933bf2c4…` — окончательный v6; история v5 `413e1644…`, промежуточный локальный `5c5f1d0f…` (до фикса культуры `DescriptionGenerator`) и v4 `e8b1b987…` сохранены в комментарии теста и `docs/simulation-replay.md`.
10. Не реализовано в этом заходе (следующие шаги): UI-панели/трекер/тосты/«Полётный лист», межсистемные прыжки/торговый цикл, реальный сейв смены, процедурный звук, бой/угрозы, `WorldEventScheduler`, апгрейды, статья Путеводителя. `UniverseOverview`/файлы представления не трогались.
