# Input replay и snapshot digest

`SimulationReplay` воспроизводит расписание игровых команд в чистом Core без Godot и render FPS.
Это инструмент для регрессий управления/физики, а не запись/просмотр полёта из игрового UI.

## Контракт

- Новый мир: `worldSeed`, стандартный spawn в галактике 0 / системе 0, профиль и `FlightMode`.
- `tickSeconds` — конечный положительный фиксированный шаг; `tickCount` — число шагов.
- Индекс `ReplayCommand.Tick` начинается с 0: команда применяется **до** соответствующего `Advance`.
- Команды упорядочены по неубыванию тика. На одном тике сохраняется порядок входного списка;
  поле `Sequence` не используется для пересортировки.
- Сохраняется обычная семантика симуляции: тяга/поворот удерживаются до следующей команды.
- `Run` возвращает итоговый `SimulationSnapshot` и `SnapshotHash`.

```csharp
var commands = new[]
{
    new ReplayCommand(0, new MoveCommand(1, 0, 1.0, 0.0)),
    new ReplayCommand(60, new RotateCommand(1, 1, 0.4, 0.0, 0.25)),
    new ReplayCommand(120, new MoveCommand(1, 2, 0.0, 0.0)),
};
ReplayResult result = SimulationReplay.Run(0x51A7UL, 1.0 / 60.0, 180, commands);
```

Типы находятся в namespace `DarkSpace.Core.Simulation`.

## Канонизация v9 (история v8/v7/v6/v5/v4/v3)

`SnapshotDigest.Compute` сериализует наблюдаемый снимок с invariant culture, рекурсивно сортирует
ключи объектов JSON через ordinal comparison, сохраняет порядок массивов и считает SHA-256 UTF-8.
Перед JSON записывается версия формата и LF. Результат — 64 hex-символа в нижнем регистре.
Порядок вставки ключей Cargo/TradeCargo/OrdersByItem/TakeawayItems и текущая культура ОС не влияют
на результат.

**v9 (вылазка и инвентарь: рюкзак, склад, скафандр, прогулка и добыча):**

- `SnapshotDigest.FormatVersion = "darkspace-snapshot-v9"`, `DecimalPlaces = 12` (без изменений
  относительно v5…v8: 1e-12 AU ≈ 0.15 м).
- В `SimulationSnapshot` **последним** полем добавлен `ExpeditionSnapshot Expedition`:
  - `ContainerSnapshot Personal` — личный рюкзак: 12 слотов (`ItemStack?`, пустой — `null`), `WeightKg`,
    `MaxWeightKg = 25`;
  - `ContainerSnapshot ShipHold` — склад сырья корабля: 24 слота, лимит 200 кг (не торговый трюм `TradeCargo`);
  - `IReadOnlyList<int> QuickSlots` — 4 индекса слотов рюкзака или −1;
  - `int ActiveToolSlot` (индекс мультитула или −1), `ToolMode ActiveToolMode`;
  - `SurvivalSnapshot Survival` — `Health`, `OxygenSeconds`, `MaxOxygenSeconds`, `SuitEnergy`,
    `MaxSuitEnergy`, `RadiationDose`, `BodyTemperatureC`, `AirConverterActive`, `SuitSealed`,
    `EvacuationCount`, `LastDeathCause`;
  - `bool Outside` — идёт ли прогулка вне корабля;
  - `WalkerSnapshot Walker` — `X`, `Y`, `Z` (м), `FacingYaw` (радианы), `HorizontalSpeed`, `VelocityY`,
    `Grounded`; вне прогулки — нули;
  - `EnvironmentProfile? Environment` — среда площадки во время прогулки, иначе `null`;
  - `ulong CollectedMask` — бит `i` означает, что точка `i` текущей площадки уже добыта;
  - `long Revision` — монотонная версия снаряжения (растёт только на успешных изменениях).
- Порядок слотов внутри массивов сохраняется (индексы важны для быстрых слотов), сортировка ключей
  словарей — как в v6/v8.
- В покое (новый мир, корабль в полёте): `Personal` — стартовый набор 9.7 кг, `ShipHold` — все слоты
  `null`, `QuickSlots = [0, 1, 2, 3]`, `ActiveToolSlot = 0`, `ActiveToolMode = Mining`, скафандр полон
  (100 здоровья, 600 с O2, 100 энергии, тело 36.6 °C), `Outside = false`, `Walker` — нули,
  `Environment = null`, `CollectedMask = 0`, `Revision = 0`.
- Команды `ExpeditionCommand` (10 действий: `ExitShip`, `BoardShip`, `Collect`, `Use`, `QuickUse`,
  `BindQuick`, `Stow`, `Retrieve`, `Sell`, `Craft`; поля `action`, `index`, `amount`) и
  `SurfaceMoveCommand` (`moveX`, `moveForward`, `cameraYaw`, `sprint`, `jumpPressed`) добавлены в
  `CommandType` (`Expedition`, `SurfaceMove`, в конец), `CommandCodec` (точное имя action обязательно,
  иначе `FormatException`), `NetCommandHelper` (нормализация `PlayerId`, конечные оси) и `RolePolicy`
  (роль `Pilot`). В ядре действует политика: смена активна, не `Descent`/`Takeoff`, снаружи запрещены
  `Stow`/`Retrieve`/`Craft`/`Sell`, `Sell` — только в доке, `ExitShip` — только в `Landed`.
- Тесты `ExpeditionInventoryTests` (переносы, отказы без потери предметов, привязка быстрых слотов,
  крафт с откатом, продажа, коды `expedition-*` и `Revision`), `ExpeditionProtocolTests` (round-trip
  команд, отказ битым пакетам, поля снимка и hash, порядок команд в реплее), `SaveManagerTests`
  (продолжение вылазки, миграция v1, восстановление бэкапа), `DigestV6/V7/V8Tests` переведены на v9.

**v8 (буфет станции «здесь или с собой» — историческая схема):**

- `SnapshotDigest.FormatVersion = "darkspace-snapshot-v8"`, `DecimalPlaces = 12` (без изменений
  относительно v5/v6/v7: 1e-12 AU ≈ 0.15 м).
- В `SimulationSnapshot` **последним** полем добавлен `BuffetSnapshot Buffet`:
  - `double SpentCredits` — потрачено в буфете за смену (включая предрейсовые заказы), кр.;
  - `int OrdersHere` — заказов «здесь» за смену;
  - `int OrdersTakeaway` — заказов «с собой» за смену;
  - `IReadOnlyDictionary<int, int> OrdersByItem` — счётчик заказов по id позиции 0..4
    (0 чай, 1 компот, 2 кофе, 3 рационы, 4 борщ; все 5 ключей присутствуют, порядок ключей не важен);
  - `IReadOnlyDictionary<int, int> TakeawayItems` — личный запас «с собой» по id позиции 0..4
    (переносится между сменами `NextRun`, продажа еды обратно не предусмотрена; у борща всегда 0).
- В покое (новый мир без предрейсовых покупок): `SpentCredits = 0`, `OrdersHere = 0`,
  `OrdersTakeaway = 0`, `OrdersByItem = {0..4: 0}`, `TakeawayItems = {0..4: 0}`.
- Команда `BarOrderCommand(PlayerId, Sequence, ItemId, Takeaway)` добавлена в `CommandType`
  (`BarOrder`, в конец), `CommandCodec` (`itemId`, `takeaway`), `NetCommandHelper` (нормализация
  `PlayerId`) и `RolePolicy` (роль `Quartermaster`; хост и `freeAccess` — как обычно). В ядре
  заказ требует активной смены, стыковки со станцией и не уничтоженного корабля; проверяет меню
  (`BarMenu`), режим (борщ «Орбита» — только здесь) и кредиты; списывает цену, пишет счётчики и
  добавляет уведомления `bar-order-here` / `bar-order-takeaway` (Success), `bar-order-credits` /
  `bar-order-denied` (Warning), а после 5-й позиции «здесь» за смену — `bar-order-fifth` (Info).
- `WorldSimulation`/`GameServer` получили опциональные аддитивные параметры `startingCredits` и
  `initialBuffet` (в конце сигнатуры; по умолчанию `null` — прежнее поведение и прежние снимки).
  `ApplyNextRun` сбрасывает счётчики буфета смены, но сохраняет `TakeawayItems` и возвращает
  кредиты к `StartingCredits` (1000).
- Тесты `DigestV8Tests` проверяют изменение hash при изменении каждого нового поля, независимость от
  порядка ключей словарей и round-trip `MessageCodec`; `BuffetTests` — меню, валидацию, отказы,
  счётчики, пятый заказ, перенос «с собой» через `NextRun`, `startingCredits`/`initialBuffet`,
  `GameServer` и культуронезависимость текстов; `DigestV6Tests`, `DigestV7Tests`,
  `ScalePhysicsTests`, `SimulationReplayTests` обновлены на версию v8.

**v7 (системы полёта: автонавигация и «Каскадёр» — историческая схема):**

- `SnapshotDigest.FormatVersion = "darkspace-snapshot-v7"`, `DecimalPlaces = 12` (без изменений
  относительно v5/v6: 1e-12 AU ≈ 0.15 м).
- В `SimulationSnapshot` **последними** полями добавлены (в этом порядке):
  - `FlightSpeedMode SpeedMode` — `Impulse` / `Supercruise` / `Cascade` (во время зарядки или
    каскадного транзита «Каскадёра» — `Cascade`; совместимое булево `Supercruise` остаётся
    `SupercruiseActive` и истинно только в самом суперкруизе);
  - `CascadeDriveSnapshot CascadeDrive` — `Phase` (`Idle/Charging/Stage1/Stage2/Stage3/Cooldown`),
    `ChargeProgress`, `Stage` (0..3), `StageProgress`, `CooldownRemainingSeconds`, `CooldownSeconds`,
    `TargetKind`, `TargetBodyIndex`, `FuelCost`, `Reason`;
  - `AutoNavSnapshot AutoNav` — `Active`, `Phase` (`Idle/Align/Cruise/Approach/Brake/Arrived/Aborted/Denied`),
    `TargetKind` (`None/Body/Station`), `TargetBodyIndex` (для станции -1), `DistanceAu`, `Progress`,
    `EtaSeconds`, `FuelRequired`, `FuelSufficient`, `Reason`.
- Все новые типы снимка — data-only records без вычисляемых свойств; строковые `Reason` — стабильные
  машиночитаемые коды, не зависящие от культуры; числа конечны (NaN/Infinity отклоняются digest).
- В покое значения по умолчанию: `SpeedMode = Impulse`, `CascadeDrive.Phase = Idle`,
  `CascadeDrive.CooldownSeconds = 10`, `TargetKind = None`, `TargetBodyIndex = -1`, `AutoNav.Phase = Idle`,
  `Active = false`, `FuelSufficient = true`, пустые `Reason`.
- Тесты `DigestV7Tests` проверяют изменение hash при изменении каждого нового поля и round-trip
  `MessageCodec` с активными полями `SpeedMode`/`CascadeDrive`/`AutoNav`. `DigestV6Tests` и
  `ScalePhysicsTests` обновлены на версию v7.
- Команды `SetAutoNavigateCommand` (`engage`) и `SetCascadeDriveCommand` (`engage`) добавлены в
  `CommandType` (`SetAutoNavigate`, `SetCascadeDrive`) и `CommandCodec`; round-trip — `CommandCodecTests`.

**v6 (M0 «Смена»: контракты, квота, таймер, уведомления, репутация, лимит трюма — историческая схема):**

- `SnapshotDigest.FormatVersion = "darkspace-snapshot-v6"`, `DecimalPlaces = 12` (без изменений
  относительно v5: 1e-12 AU ≈ 0.15 м).
- В `SimulationSnapshot` **последними** полями добавлены (в этом порядке):
  - `RunSnapshot Run` — `RunIndex`, `RunSeed`, `Status` (`Active/QuotaMet/TimeExpired/ShipDestroyed/Abandoned`),
    `TimeLimitSeconds`, `TimeRemainingSeconds`, `ElapsedSeconds`, `QuotaCredits`, `EarnedCredits`,
    `MissionRewardCredits`, `TradeProfitCredits`, `RefuelSpentCredits`, `MissionsCompleted`, `MissionsFailed`,
    `MissionsExpired`, `MissionsAbandoned`, `ReputationDelta`, `Faction`, `FactionName`, `RankTitle`;
  - `MissionState? Mission` — `Offer`, `Status`, `AcceptedAtSimTime`, `DeadlineSimTime`, `ProgressSeconds`
    (`null`, если активного контракта нет);
  - `IReadOnlyList<MissionOffer> MissionOffers` — 3 предложения доски (`OfferIndex`, `Type`, `Title`,
    `Summary`, `TargetBodyIndex`, `TargetPlanetName`, `CommodityId`, `Quantity`, `RewardCredits`,
    `RewardReputation`, `DeadlineSeconds`, `HoldSeconds`, `Faction`), порядок массива сохраняется;
  - `IReadOnlyList<SimulationNotice> Notices` — лента (`Id`, `Kind`, `Code`, `Text`), старые → новые,
    не более `MaxNotices = 30`;
  - `IReadOnlyDictionary<FactionType, int> Reputation` — все 4 фракции в порядке enum;
  - `int TradeCargoCapacity` — 50.
- Все новые типы снимка — data-only records без вычисляемых свойств; `Code`/`Text` уведомлений,
  `Title`/`Summary` предложений, `FactionName`/`RankTitle` — готовые строки, не зависящие от культуры.
- `DescriptionGenerator.DescribePlanet` теперь форматирует гравитацию через `InvariantCulture`
  (`0.0`): раньше `:0.0` зависело от культуры ОС и через `PlanetData.Description` попадало в брифинги
  контрактов, из-за чего digest под `ru-RU` и `en-US` расходился. Проверено тестами
  `NoticesTests.Notices_TextAndOffers_AreIndependentOfCurrentCulture` и `DigestV6Tests`.
- Тесты `DigestV6Tests` проверяют, что hash меняется при изменении каждого нового поля
  (`Run`, `Mission`, `MissionOffers`/порядка, `Notices`, `Reputation`, `TradeCargoCapacity`),
  и round-trip `MessageCodec` с активным контрактом, уведомлениями и репутацией.

**v5 (физика V2, реалистичный масштаб AU/κ; историческая схема):**

- `SnapshotDigest.FormatVersion = "darkspace-snapshot-v5"`.
- `SnapshotDigest.DecimalPlaces = 12` (было 6): 1e-12 AU ≈ 0.15 м. При 6 знаках шаг округления
  1e-6 AU = 150 км скрывал положение корабля относительно поверхности планеты (R⊕ = 4.26e-5 AU)
  и станцию (2 км = 1.34e-8 AU). Ошибка `BitIncrement(Fuel)` (~7e-15 на Fuel ≈ 45) по-прежнему
  не меняет hash, а `Position + 1e-11 AU` — меняет (исторический `DigestV5Tests`; в v6 это проверяет `DigestV6Tests`).
- В `SimulationSnapshot` **последним** полем добавлен `LandingSnapshot Landing`:
  `Phase` (`None/Descent/Landed/Takeoff`), `BodyIndex`, `Progress`, `AltitudeKm`, `EntryHeat`,
  `SiteLatitudeDeg`, `SiteLongitudeDeg`, `SiteHeadingDeg`, `SiteKind`, `SiteSeed`, `SurfaceGravityG`.
  В `None` — `BodyIndex = -1`, остальные поля нулевые. Поле входит в hash (смена фазы/высоты/сида
  площадки меняет digest).
- `Velocity`/`Speed` снимка относятся к **активной системе отсчёта**: инерциальные вне локального
  фрейма, относительные в локальном фрейме планеты (`EliteAligned`), нулевые в доке/на поверхности;
  `Position` всегда инерциальная в AU.
- `StepComputer`: SPEED-порт ВМ «Архитектор-16» теперь передаёт долю от `MaxSpeed` в промилле
  (0…1000; в суперкруизе насыщение 1000) вместо `Round(Speed)`.

История: в v3 добавлено поле `Computer`, в v4 — поле `Supercruise` (`bool`, последнее в v4).
Прежняя канонизация v4 округляла double до 6 знаков (`AwayFromZero`, `-0.0 → 0.0`, NaN/Inf
отклоняются). Причина квантизации — расхождение `Math.Exp`/тригонометрии libm в младших битах
double между Windows и Linux (v1: Windows `fdc59111…`, Linux `72b4a76e…`). NaN/Infinity
по-прежнему отклоняются. Снимок включает вычисляемые свойства сериализуемых типов, поэтому
изменение его схемы или сериализации требует проверки golden. Digest не включает скрытое состояние
симуляции, репутацию, отложенные команды или конфигурацию: это не save/checkpoint и не полный
state hash.

## Golden flight v9

Тест `SimulationReplayTests.EliteFlight_MatchesReviewedGolden` фиксирует:

- сид `0x51A7`, `EliteAligned`, стандартный профиль V2 (`DryMass 50, FuelMass 50,
  Thrust 0.45, ExhaustVelocity 0.54 AU/с, MaxSpeed 0.02 AU/с, SpeedAcceleration 0.0045 AU/с²`,
  `GForce g₀ = ScaleModelV2.StandardGravity = 0.1816013122 AU/с²`, масштаб 1 SU = 1 AU, κ = 52 596);
- 660 тиков по 1/60 с (11 модельных секунд);
- тик 0: тяга 0.6;
- тик 60: pitch 0.4 / roll 0.25;
- тик 180: отпустить вращение;
- тик 300: торможение -0.6;
- тик 600: отпустить тягу, далее coast 1 с;
- итог физики/полёта **не изменился относительно v5/v6**: `Speed = 0.0010601398425966898 AU/с`,
  `Fuel = 45.0` (фактически `45.000000000000284`), `Supercruise = false`, `Landing.Phase = None`,
  `Destroyed = false`, `Position = (-0.28206732258909994, -0.1430664299396247, 0.06300142174252557)`,
  единичная норма ориентации;
- поля M0 на 660-м тике (без изменений): `Run.RunIndex = 0`, `Run.RunSeed = DeriveRunSeed(0x51A7, 0)`,
  `Run.Status = Active`, `Run.TimeLimitSeconds = 900`, `Run.TimeRemainingSeconds = 889`
  (11 с прошло), `Run.QuotaCredits = 2500`, `EarnedCredits = 0`, счётчики 0, `Mission = null`,
  `MissionOffers` — 3 детерминированных предложения для системы 0, `Notices` — одно уведомление
  `run-started` (Id 1, Info), `Reputation` — 4 фракции по 0, `TradeCargoCapacity = 50`;
- новые поля v7 на 660-м тике (без изменений в v8/v9): `SpeedMode = Impulse`, `CascadeDrive` — `Phase = Idle`, `ChargeProgress = 0`,
  `Stage = 0`, `StageProgress = 0`, `CooldownRemainingSeconds = 0`, `CooldownSeconds = 10`,
  `TargetKind = None`, `TargetBodyIndex = -1`, `FuelCost = 0`, `Reason = ""`; `AutoNav` — `Active = false`,
  `Phase = Idle`, `TargetKind = None`, `TargetBodyIndex = -1`, `DistanceAu = 0`, `Progress = 0`,
  `EtaSeconds = 0`, `FuelRequired = 0`, `FuelSufficient = true`, `Reason = ""`;
- новые поля v8 на 660-м тике (сценарий не заказывает в буфете; в v9 без изменений): `Buffet` —
  `SpentCredits = 0`, `OrdersHere = 0`, `OrdersTakeaway = 0`, `OrdersByItem = {0:0, 1:0, 2:0, 3:0, 4:0}`,
  `TakeawayItems = {0:0, 1:0, 2:0, 3:0, 4:0}`;
- новое поле v9 на 660-м тике (сценарий не садится и не выходит из корабля): `Expedition` — стартовый
  набор 9.7 кг в `Personal`, `ShipHold` из 24 `null`-слотов, `QuickSlots = [0, 1, 2, 3]`,
  `ActiveToolSlot = 0`, `ActiveToolMode = Mining`, `Survival` — 100 здоровья / 600 с O2 / 100 энергии /
  доза 0 / тело 36.6 °C / `AirConverterActive = false` / `SuitSealed = true` / `EvacuationCount = 0` /
  `LastDeathCause = None`, `Outside = false`, `Walker` — нули, `Environment = null`, `CollectedMask = 0`,
  `Revision = 0`.

Hash v9:

```text
7dcd98483024acca53c1909444a0bf5726ab80e889b3599d93ba8b4f6b66a8ee
```

> Hash v9 пересчитан и проверен вручную после добавления поля вылазки `Expedition` (схема
> `darkspace-snapshot-v9`, 12 знаков). Физика V2, профиль корабля и сценарий не менялись, поэтому
> Speed/Fuel/Position и поля M0/v7/v8 совпадают с v8: корабль стартует в 20 км от станции в локальном
> фрейме планеты-хозяина; примерно на 55-м тике выходит из зоны фрейма, скорость преобразуется
> `v_inertial = v_rel + v_планеты` (добавляется орбитальная скорость планеты ≈ 0.0148 AU/с —
> физически непрерывный выход без искусственного скачка, но с сохранением импульса); лимитер у
> планеты удерживает скорость около 0.015 AU/с; за 5 с торможения тягой −0.6 при `F/m(t)` гасится
> ≈ 0.0136 AU/с, остаётся `0.00106014 AU/с`. Топливо расходуется ровно
> 10 с · 0.6 · (0.45/0.54) = 5.0 массы → `Fuel = 45.0`.
> Прежние хеши: v8 (буфет, без поля `Expedition`) —
> `e22b044975092f42910b974caf54bef9d3a665074022e46d7114488a0fda2492`; v7 (системы полёта, без поля `Buffet`) —
> `a9b15dfb14e5fa1c3eea929a6ac37e9374a2b0fd60c234e8b2bed73589a1a34e`; v6 (M0 «Смена», без полей систем полёта) —
> `933bf2c4323c60a8fdb5e5d90517b01090416c233ce562c04ea0879a156ae45e`; промежуточный локальный
> v6 под `ru-RU` до фикса культуры `DescriptionGenerator` —
> `5c5f1d0f738feb5f7584f67e5c1967be70a23daf0e7ea3160109aa3279a94436`; v5 (схема с `Landing`, без
> M0-полей) — `413e1644d1e697bd0806968b04cbaa3daf16f7644daac5b4ede5d49c3a23471d`; v4 (вариант C, SU) —
> `e8b1b987e593fae67129462f08bdd52e46760ae307a3605bd2e11ed46c7844a8`.
> Сценарий 0.8/−1 на профиле V2 не подходит под ожидания «остановился»; литерал не обновлять
> автоматически при падении теста — сначала сверить трассировку и физику.

Это явный baseline текущей модели, не эталон «идеального ощущения» полёта.
Не обновлять hash автоматически при падении теста: сначала проверить изменения состояния и формул.

## v9 и пересчёт дедлайнов (2026-12-16)

Схема `darkspace-snapshot-v9` (плюс `Expedition`) и сценарий полёта не менялись. Единственное отличие
текущего golden от исходного v9 — `MissionOffers[].DeadlineSeconds` трёх начальных предложений
(150/180/240 → 300/240/360 с): `MissionGenerator.DeadlineFor` стал учитывать орбиту цели и тип контракта
(`docs/contract-deadlines.md`). Проверено отдельным пробником: если вернуть только `DeadlineSeconds`
к старой формуле, digest снова равен прежнему v9; скорость, топливо, позиция, посадка, таймер смены,
уведомления и вылазка байт-в-байт совпадают.

```text
v9 (пересчёт дедлайнов): 7dcd98483024acca53c1909444a0bf5726ab80e889b3599d93ba8b4f6b66a8ee
v9 (исходный):          8d9780d7b5e11d4e5312a2181fbc1734671879741fbf15a3bcb49fc511e139ff
```

## Проверки и ограничения

- Повторные прогоны и прогон после CommandCodec round-trip совпадают для EliteAligned/Newtonian
  (включая `TakeOffCommand`, `AcceptMissionCommand`, `AbandonMissionCommand`, `RefuelCommand`,
  `NextRunCommand`, `AbandonRunCommand`, `SetAutoNavigateCommand`, `SetCascadeDriveCommand`,
  `BarOrderCommand`, `ExpeditionCommand`, `SurfaceMoveCommand`; см. `CommandCodecTests`,
  `ExpeditionProtocolTests`, `DigestV6Tests`, `DigestV7Tests`, `DigestV8Tests`, `BuffetTests`,
  `AutoNavTests`, `CascadeDriveTests`).
- Проверяются изменение input/seed/profile/mode, порядок команд, границы тиков и ошибочные аргументы.
- GitHub Actions запускает общий unit suite на Linux и replay suite отдельно на Windows.
- Локальный результат Windows не доказывает кроссплатформенный детерминизм. Отличия libm/CPU/runtime
  могут менять младшие биты double; CI выявляет такие расхождения на проверяемых runners, но не на всех
  платформах. При расхождениях golden на 12 знаках допустимо снизить `DecimalPlaces` до 11
  (1e-11 AU ≈ 1.5 м), но не до 6.
- Нет runtime-рекордера, replay-плеера в UI и восстановления из произвольного snapshot.
- Подробности реализации физики V2: `docs/physics-v2-implementation.md`.
- Подробности M0 «Смена» (контракты, квота, таймер, уведомления, `NextRun`): `docs/gameplay-m0-implementation.md`.
- Подробности систем полёта v7 (автонавигация, «Каскадёр», топливный ребаланс, контракт из хаба):
  `docs/flight-systems-v2.md`.
- Подробности вылазки, инвентаря и выживания (поле `Expedition`, команды, сейв v2):
  `docs/expedition-inventory.md`.
