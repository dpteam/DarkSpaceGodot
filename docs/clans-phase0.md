# Dark Space — кланы: Phase 0 (ядро)

**Дата:** 2026-12-16
**Статус:** Phase 0 реализована как автономный детерминированный модуль `src/Core/Clans/**`
(namespace `DarkSpace.Core.Clans`). В `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden,
UI, сеть, лобби и `SaveGame` **не интегрирована**; существующие файлы не изменялись.
**Основание:** `ROADMAP.md` (волна 3, «Кланы»), `docs/friendslop-runs-catalog.md`,
`docs/friendslop-runs-roles-loop.md`, `AGENT.md`.
**Область изменений:** только новые файлы `src/Core/Clans/*.cs`, `tests/UnitTests/Clan*Tests.cs`,
этот документ.

---

## 1. Что реализовано

Phase 0 — самодостаточное ядро кланов/орденов/братств/синдикатов/«Приходов» без привязки к движку:

- **Модель клана** `ClanState`: id, уникальный тег (2–5 букв/цифр), название, тип (`Order`,
  `Brotherhood`, `Syndicate`, `Parish`), эмблема (глиф, два hex-цвета, девиз), описание, политика
  вступления, детерминированный код приглашения, очки, счётчики побед/целей/сходок, лидер, участники
  с ролями, приглашения, заявки, казна, склад, цели, улучшения, базы, сходки и история чата.
- **Роли и права:** `Leader` (Лидер), `Officer` (Офицер), `Master` (Мастер), `Fighter` (Боец),
  `Novice` (Послушник); матрица прав в `ClanRoleRules`.
- **Участники:** создание клана (создатель — лидер), свободное вступление, вступление по приглашению,
  по заявке (одобрение/отклонение), по коду; выход; исключение; назначение ролей; передача лидерства;
  онлайн-статус и тик последней активности; вклад кредитами/ресурсами/очками.
- **Казна:** кредиты и ресурсы (по целочисленному id предмета), взносы, снятие, расход, журнал операций
  с лимитом записей, лимиты сумм/количеств.
- **Общие цели/проекты:** накопление кредитов из казны, ресурсов со склада или очков открытий;
  автоматическое завершение с наградой кредитами в казну и очками клана; отмена незавершённых целей.
- **Улучшения/перки:** каталог из 5 улучшений по 3 уровня (`hall`, `vault`, `crane`, `trade-charter`,
  `chronicle`): слоты участников, слоты и вес склада, рыночная скидка, бонус к очкам клана; ранги
  известности по очкам.
- **Общий склад и базы:** стаки со слотами и весом, резервы под зарегистрированные базы-ссылки на
  внешние контейнеры; совместимость по смыслу с `DarkSpace.Core.Inventory.ItemContainer` без ссылки
  на инвентарь.
- **Сходки и войны как данные:** объявление/расписание/счёт/награды/статусы сходок; объявление войны,
  счёт сторон, победитель/ничья, награды, досрочное завершение и автоматическое завершение по тику.
- **Клановый чат:** история записей с автором, тиком и лимитом 100 сообщений.
- **Рейтинги:** `GetRankings()` с детерминированным порядком и рангами известности.
- **Сохранение:** `ClanSaveState` — JSON camelCase, инвариантная культура, версия схемы 1, глубокая
  копия, клампы/нормализация битых данных, восстановление инвариантов.
- **Тесты:** 66 новых unit-тестов в 5 файлах `tests/UnitTests/Clan*Tests.cs`.

### Файлы модуля

| Файл | Основные типы |
|---|---|
| `ClanEnums.cs` | `ClanRole`, `ClanKind`, `ClanJoinPolicy`, `ClanPermission`, `ClanErrorCode`, `ClanTransactionKind`, `ClanGoalKind`, `ClanUpgradeEffectKind`, `ClanBaseKind`, `ClanMeetingStatus`, `ClanWarStatus` |
| `ClanIdentity.cs` | `ClanTagRules`, `ClanColorRules`, `ClanEmblem`, `ClanRules` |
| `ClanResult.cs` | `ClanResult`, `ClanResult<T>`, `ClanMessages` |
| `ClanRoleRules.cs` | `ClanRoleRules` — названия ролей, старшинство, матрица прав |
| `ClanModels.cs` | `ClanMember`, `ClanInvite`, `ClanApplication`, `ClanResourceStock`, `ClanTreasuryEntry`, `ClanTreasury`, `ClanStorageStack`, `ClanBaseRef`, `ClanReserve`, `ClanStorage`, `ClanGoal`, `ClanUpgradeState`, `ClanMeeting`, `ClanChatEntry` |
| `ClanUpgrades.cs` | `ClanUpgradeCost`, `ClanUpgradeDef`, `ClanUpgradeCatalog`, `ClanRankTier`, `ClanRanks` |
| `ClanDiplomacy.cs` | `ClanWar`, `ClanRankingEntry`, `ClanInviteListing`, `ClanTickResult` |
| `ClanJoinCodes.cs` | `ClanJoinCodes` — детерминированная генерация/проверка кода |
| `ClanState.cs` | `ClanState` — модель клана, производные свойства, `Clone`, `Normalize` |
| `ClanRegistry.cs` | `ClanRegistry` — реестр кланов/войн и поиск по id/тегу/игроку/коду |
| `ClanSaveState.cs` | `ClanSaveState` — DTO сохранения, JSON, глубокая копия и корневая нормализация |
| `ClanSystem.cs` | `ClanSystem` — ядро фасада, общие проверки/хелперы |
| `ClanSystem.Membership.cs` | создание/роспуск, профиль/эмблема/политика/код, приглашения, заявки, вступление/выход, роли, лидерство |
| `ClanSystem.Economy.cs` | казна, журнал, цели, улучшения, склад, резервы, базы |
| `ClanSystem.Diplomacy.cs` | чат, сходки, войны, `Tick`, рейтинги |
| `ClanSystem.Persistence.cs` | `CaptureSave`, `ToJson`, `FromSave`, `ReadJson`, `TryReadJson` |

---

## 2. Модель, роли и лимиты

### 2.1. Клан (`ClanState`)

Хранимые поля (camelCase в JSON): `id`, `tag`, `name`, `kind`, `emblem`, `description`, `seed`,
`createdAtTick`, `joinPolicy`, `joinCode`, `joinCodeRotation`, `joinCodeExpiresAtTick`, `points`,
`warsWon`, `goalsCompleted`, `meetingsCompleted`, `members`, `invites`, `applications`, `treasury`,
`storage`, `goals`, `upgrades`, `bases`, `meetings`, `chat` и счётчики `next*`.

Производные свойства (не сериализуются, `[JsonIgnore]`): `Leader`, `MemberCount`, `MemberLimit`,
`StorageCapacitySlots`, `StorageMaxWeightKg`, `MarketDiscountPercent`, `ClanPointsBonusPercent`,
`Rank`, `StorageUsedSlots`, `StorageUsedWeightKg`.

### 2.2. Участник (`ClanMember`)

`playerId` (положительный int), `displayName` (1–32 символа), `role`, `joinedAtTick`, `lastSeenTick`,
`isOnline`, `contributedCredits`, `contributedItems`, `contributionPoints`. Время — только игровые
тики, переданные снаружи; системные часы не используются.

### 2.3. Роли и права

Старшинство: `Leader` (0) → `Officer` (1) → `Master` (2) → `Fighter` (3) → `Novice` (4).

| Право (`ClanPermission`) | Leader | Officer | Master | Fighter | Novice |
|---|:---:|:---:|:---:|:---:|:---:|
| Приглашать (`Invite`) | да | да | — | — | — |
| Заявки (`ManageApplications`) | да | да | — | — | — |
| Исключать младших (`KickLower`) | да | да | — | — | — |
| Профиль и эмблема (`EditProfile`) | да | да | — | — | — |
| Политика вступления (`ManageJoinPolicy`) | да | — | — | — | — |
| Снятие/расход казны (`WithdrawTreasury`) | да | да | — | — | — |
| Склад: выдача/резервы (`ManageStorage`) | да | да | да | — | — |
| Цели: создание/отмена (`ManageGoals`) | да | да | да | — | — |
| Покупка улучшений (`ManageUpgrades`) | да | да | — | — | — |
| Базы (`ManageBases`) | да | да | да | — | — |
| Назначение ролей (`SetRoles`) | да | — | — | — | — |
| Передача лидерства (`TransferLeadership`) | да | — | — | — | — |
| Роспуск (`Disband`) | да | — | — | — | — |
| Войны (`ManageDiplomacy`) | да | — | — | — | — |
| Сходки (`ManageMeetings`) | да | да | — | — | — |
| Взносы/склад (`Deposit`) | да | да | да | да | да |
| Участие в целях (`Contribute`) | да | да | да | да | да |
| Чат (`Chat`) | да | да | да | да | да |

Запреты и ограничения:

- Нельзя состоять в двух кланах одновременно; один тег — один клан (без учёта регистра).
- Нельзя исключить лидера (`CannotKickLeader`), исключить себя (`CannotKickSelf`), исключить
  участника равного или старшего ранга (`InsufficientRank`).
- Лидер не может выйти (`CannotLeaveAsLeader`) — только передать лидерство или распустить клан.
- Роль лидера нельзя изменить/назначить через `SetMemberRole` — только `TransferLeadership`;
  бывший лидер становится офицером.
- Закрытый клан (`Closed`) не принимает новых участников ни по приглашению, ни по коду, ни по заявке.
- Коды приглашения: 6 символов из `ABCDEFGHJKLMNPQRSTUVWXYZ23456789`, уникальны среди кланов,
  могут иметь срок действия; ротация детерминированная.
- Лимиты: базово 16 участников (до 28 с `hall`), 12 слотов склада (до 30 с `vault`), 300 кг
  (до 600 кг с `crane`), 8 активных целей, 8 баз, 100 резервов, 8 активных сходок, 30 приглашений,
  30 заявок, 100 сообщений чата, 200 записей журнала казны.

---

## 3. Формулы и правила

### 3.1. Тег, эмблема, код

- Тег: trim → верхний регистр инвариантной культуры; 2–5 символов; только латиница `A–Z`,
  кириллица `А–Я`, `Ё` и цифры `0–9`. Нормализация: `" wolf "` → `"WOLF"`.
- Цвета: `#RGB`, `#RRGGBB` или без `#` → `#RRGGBB` в верхнем регистре; по умолчанию
  `#C8A24A` / `#1E2430`.
- Глиф: 1–4 UTF-16 code units без пробелов/управляющих символов; девиз — до 80 символов.
- Код приглашения:
  `seed = SeedHelper.Combine(SeedHelper.Combine(worldSeed, "clan-join-code"), clanId, rotation, attempt)`,
  затем `DeterministicRandom(seed).NextInt(32)` для каждого из 6 символов. При коллизии `attempt++`.
- Сид клана: `SeedHelper.Combine(worldSeed, "clan", clanId)`.

### 3.2. Очки и ранги

- Взнос кредитов: `basePoints = amount / 100` (целочисленно); вклад ресурсов и очки открытий:
  `basePoints = amount`. Взнос ресурсов в казну сразу добавляет очки клана; кредиты — только
  `member.contributionPoints` до завершения цели; награды целей/сходок/войн добавляют очки клана.
- Бонус `chronicle`: `boosted = basePoints + basePoints / 100 * bonusPercent + (basePoints % 100) * bonusPercent / 100`,
  без переполнения `long`; итог клампится к `MaxClanPoints = 1 000 000 000`.
- Ступени известности (`ClanRanks.Resolve(points)`): 1 «Община» (0), 2 «Братство» (500),
  3 «Орден» (2000), 4 «Дом» (6000), 5 «Великий Приход» (15000).

### 3.3. Улучшения (`ClanUpgradeCatalog`)

Стоимость уровня — кредиты казны + опционально ресурс (id предметов совпадают с
`ItemDefs`: 28 — железная руда, 30 — медь, 31 — редкоземельные металлы, 32 — кварц, 33 — дерево;
жёсткой зависимости от инвентаря нет).

| Id | Название | Эффект за уровень | Ур. 1 | Ур. 2 | Ур. 3 |
|---|---|---|---|---|---|
| `hall` | Зал Прихода | +4 слота участников | 1000 кр. | 2500 кр. + 10 руды (28) | 5000 кр. + 25 руды (28) |
| `vault` | Общий склад | +6 слотов склада | 800 кр. | 2000 кр. + 10 дерева (33) | 4000 кр. + 20 дерева (33) |
| `crane` | Грузовой кран | +100 кг веса склада | 700 кр. | 1800 кр. + 10 меди (30) | 3600 кр. + 20 меди (30) |
| `trade-charter` | Торговая грамота | +3% рыночной скидки | 1200 кр. | 3000 кр. + 4 редкоземов (31) | 6000 кр. + 10 редкоземов (31) |
| `chronicle` | Летопись славы | +10% очков клана | 1500 кр. | 3500 кр. + 8 кварца (32) | 7000 кр. + 20 кварца (32) |

- `MemberLimit = clamp(16 + 4·hall, 1, 28)`.
- `StorageCapacitySlots = clamp(12 + 6·vault, 1, 120)` (в Phase 0 максимум 30).
- `StorageMaxWeightKg = 300 + 100·crane` (максимум 600).
- `MarketDiscountPercent = 3·trade-charter`; `ClanPointsBonusPercent = 10·chronicle`.
- Покупка атомарна: сначала проверяются уровень, кредиты и ресурс; при отказе состояние не меняется.
  Список улучшений хранится в порядке каталога.

### 3.4. Казна и журнал

- Кредиты: `0..1 000 000 000 000`; один ресурс в казне: `0..1 000 000 000`.
- Взносы — любой участник; снятие/расход/выдача ресурсов казны — `WithdrawTreasury` (Officer+).
- Каждая операция пишет `ClanTreasuryEntry` (`entryId`, `tick`, `actorPlayerId`, `kind`, `creditsDelta`,
  `itemId`, `resourceDelta`, `note` до 160 символов). Хранятся последние 200 записей.
- Ресурсы казны хранятся отсортированными по `itemId`.

### 3.5. Цели

- Виды: `Credits` (из казны, требует `WithdrawTreasury` у инициатора), `Resource` (со склада, требует
  `ManageStorage`; резервы не расходуются), `Discovery` (очки открытий участника, любой участник).
- Взнос `1..remaining`; превышение остатка отклоняется (`GoalAmountExceedsRemaining`). При достижении
  цели: `IsCompleted = true`, `CompletedAtTick = tick`, `goalsCompleted++`; награда кредитами
  добавляется в казну (с клампом по лимиту и записью `GoalReward`), награда очками — в очки клана
  с бонусом `chronicle`.
- Создание/отмена — `ManageGoals` (Master+); одновременно не более 8 незавершённых целей.

### 3.6. Склад, резервы и базы

- Стак: `itemId`, `count`, `reservedCount`, `unitWeightKg`; один стак на `itemId` (вес единицы должен
  совпадать, иначе `StorageStackMismatch`). Слоты — число стаков, вес — `Σ count·unitWeightKg`.
- Положить предметы может любой участник; выдать/зарезервировать/снять резерв — `ManageStorage`.
- Резерв привязан к зарегистрированной базе (`baseId`) и блокирует соответствующее количество от
  выдачи (`StorageReserved`); базу с активными резервами нельзя снять (`BaseInUse`).
- База (`ClanBaseRef`) — это ссылка: `baseId` (`base-N`), имя, тип, `containerRef` (стабильная
  строка внешнего контейнера), система, заявленные слоты/вес, тик регистрации. Дубликат
  `containerRef` запрещён; id базы детерминированный.
- Совместимость с `ItemContainer`: те же смыслы слотов, стаков и веса; модуль не использует
  `DarkSpace.Core.Inventory` и не хранит ссылок на его типы. Будущий адаптер может переносить
  стаки между `ItemContainer` и `ClanStorage` по `(itemId, count, weight)`.

### 3.7. Сходки, войны, чат, тик

- **Сходка** (`ClanMeeting`): объявление (`Officer+`), `scheduledAtTick >= now`, `duration > 0`,
  награды неотрицательны; `Scheduled` → на тике начала `Active` → на тике конца `Expired`, либо
  `CompleteMeeting` (`score`, выплата наград, `Completed`) / `CancelMeeting` (`Cancelled`).
- **Война** (`ClanWar`): объявляет только лидер атакующего клана (`ManageDiplomacy`), между парой
  кланов не может быть двух активных войн; `RecordWarScore` добавляет очки стороне участника и
  `contributionPoints` игроку; `EndWar` лидером любой стороны или автоматически по `Tick` при
  `now >= endsAtTick`. Победитель с большим счётом получает кредиты в казну (журнал `WarReward`),
  очки клана и `warsWon++`; при ничьей награды нет. Роспуск клана отменяет его активные войны.
- **Чат**: `PostChatMessage` — участник, текст после trim 1–240 символов; хранятся последние 100
  записей (старые вытесняются).
- **Тик** `Tick(gameTick)`: монотонен (раньше `CurrentTick` не откатывает), удаляет истёкшие
  приглашения/заявки, переводит сходки `Scheduled→Active→Expired`, завершает войны по сроку.
  Возвращает `ClanTickResult` со счётчиками и списком завершённых войн.
- **Рейтинг**: сортировка по `points desc`, `warsWon desc`, `goalsCompleted desc`,
  `createdAtTick asc`, `id asc`; `limit <= 0` — все кланы.

---

## 4. Публичный API (кратко)

> Ниже — фрагменты вызовов для демонстрации сигнатур, а не один линейный сценарий: часть операций
> показана для разных политик вступления/ролей и может выполняться в отдельных кланах.

```csharp
using DarkSpace.Core.Clans;

var system = new ClanSystem(worldSeed: 0x51A7UL);

// Создание (лидер — создатель) и профиль
ClanResult<ClanState> created = system.CreateClan(
    leaderPlayerId: 1,
    leaderName: "Капитан",
    tag: "wolf",
    name: "Волчья стая",
    kind: ClanKind.Order,
    emblem: new ClanEmblem("⚔", "#112233", "#445566", "Не отступать"),
    description: "Орден тихих рейсов",
    gameTick: 1000,
    joinPolicy: ClanJoinPolicy.Application);
ClanState clan = created.Value!;

system.UpdateIdentity(1, clan.Id, "Волчья стая", ClanKind.Order, "Новое описание", 1010);
system.UpdateEmblem(1, clan.Id, new ClanEmblem("★", "#abc", "123456"), 1011);
ClanResult<string> code = system.RotateJoinCode(1, clan.Id, 1020, expiresAtTick: 5000);

// Вступление (политика задаётся лидером под нужный сценарий)
system.SetJoinPolicy(1, clan.Id, ClanJoinPolicy.Open, 1050);
system.JoinOpenClan(2, "Боец", clan.Id, 1100);                    // для Open
system.SetJoinPolicy(1, clan.Id, ClanJoinPolicy.Application, 1090);
system.ApplyToClan(3, "Заявитель", clan.Id, "Хочу в клан", 1101); // для Application
system.ReviewApplication(1, clan.Id, applicationId: 1, approve: true, gameTick: 1110);
system.InvitePlayer(1, clan.Id, 4, "Гость", 1120);           // приглашение
system.AcceptInvite(4, null, clan.Id, 1130);
system.JoinByCode(5, "По коду", code.Value, 1140);           // не для Closed

// Роли, лидерство, выход
system.SetMemberRole(1, clan.Id, 2, ClanRole.Officer, 1150);
system.TransferLeadership(1, clan.Id, 2, 1160);
system.LeaveClan(1, clan.Id, 1170);
system.KickMember(2, clan.Id, 3, 1180);
system.SetMemberOnline(2, clan.Id, isOnline: true, 1190);
system.DisbandClan(2, clan.Id, 1200);

// Казна и журнал
system.DepositCredits(2, clan.Id, 5000, 1210, "взнос");
system.DepositResource(2, clan.Id, itemId: 28, amount: 50, 1211);
system.WithdrawCredits(2, clan.Id, 400, 1212, "закупка");
system.SpendCredits(2, clan.Id, 100, 1213, "штраф");
system.WithdrawResource(2, clan.Id, 28, 10, 1214);

// Цели и улучшения
ClanResult<ClanGoal> goal = system.CreateGoal(
    2, clan.Id, "Ремонт дока", null, ClanGoalKind.Credits, 1000, -1, 200, 100, 1220);
system.ContributeToGoal(2, clan.Id, goal.Value!.Id, 1000, 1221);
system.PurchaseUpgrade(2, clan.Id, ClanUpgradeCatalog.VaultId, 1230);

// Склад, базы, резервы
system.DepositToStorage(2, clan.Id, 28, 40, unitWeightKg: 0.5, 1240);
ClanResult<ClanBaseRef> baseRef = system.RegisterBase(
    2, clan.Id, "Главный док", ClanBaseKind.Station, "station-1", "Одиалют", 4, 25.5, 1241);
system.ReserveFromStorage(2, clan.Id, 28, 10, baseRef.Value!.BaseId, "ремонт", 1242);
system.WithdrawFromStorage(2, clan.Id, 28, 5, 1243);
system.ReleaseReserve(2, clan.Id, reserveId: 1, 1244);
system.UnregisterBase(2, clan.Id, baseRef.Value.BaseId, 1245);

// Чат, сходки, войны, тик, рейтинг
system.PostChatMessage(2, clan.Id, "Держим курс!", 1250);
ClanResult<ClanMeeting> meeting = system.AnnounceMeeting(
    2, clan.Id, "Сбор", "У шлюза", "Одиалют", 2000, 100, 100, 50, 1260);
system.Tick(2100);
system.CompleteMeeting(2, clan.Id, meeting.Value!.Id, 42, 2101);
system.CancelMeeting(2, clan.Id, meeting.Value.Id, 2102);

ClanResult<ClanWar> war = system.DeclareWar(2, clan.Id, enemyId, 1000, 400, 150, 1300);
system.RecordWarScore(2, war.Value!.Id, 30, 1301);
system.EndWar(2, war.Value.Id, 1302);

IReadOnlyList<ClanRankingEntry> top = system.GetRankings(limit: 10);

// Тик, сохранение, восстановление
ClanTickResult tickResult = system.Tick(3000);
string json = system.ToJson();
ClanSystem restored = ClanSystem.ReadJson(json);
bool ok = ClanSystem.TryReadJson(json, out ClanSystem? maybeNull);
```

Все операции возвращают `ClanResult`/`ClanResult<T>`: `Success`, `Code` (`ClanErrorCode`),
`Message` — русская причина отказа (пустая при успехе). Ошибочные входные данные не бросают
исключений (кроме `ArgumentNullException` для `null`-аргументов сохранения и `InvalidDataException`
в `ReadJson`/`FromJson`).

---

## 5. Сохранение (`ClanSaveState`)

Корневой DTO: `schemaVersion` (сейчас `1`), `worldSeed`, `nextClanId`, `nextWarId`, `lastTick`,
`clans[]`, `wars[]`. JSON — `System.Text.Json`: camelCase, `WriteIndented = true`, инвариантная
культура, числа-строки/комментарии/висячие запятые допускаются при чтении. Производные свойства
(лимиты, скидки, ранги, остатки) не сериализуются.

```json
{
  "schemaVersion": 1,
  "worldSeed": 123,
  "nextClanId": 2,
  "nextWarId": 1,
  "lastTick": 1000,
  "clans": [
    {
      "id": 1,
      "tag": "WOLF",
      "name": "Волчья стая",
      "kind": 0,
      "joinPolicy": 1,
      "joinCode": "AB2C3D",
      "emblem": { "glyph": "★", "primaryColor": "#C8A24A", "secondaryColor": "#1E2430", "motto": "" },
      "members": [
        { "playerId": 1, "displayName": "Лидер", "role": 0, "joinedAtTick": 1000, "isOnline": true }
      ],
      "treasury": { "credits": 0, "resources": [], "journal": [], "nextEntryId": 1 },
      "storage": { "stacks": [], "reserves": [], "nextReserveId": 1 },
      "goals": [],
      "upgrades": [],
      "bases": [],
      "meetings": [],
      "chat": []
    }
  ],
  "wars": []
}
```

Поведение:

- `CaptureSave()` возвращает отсоединённую глубокую копию; `ToJson()` сериализует её.
- `ClanSaveState.FromJson(json)` бросает `InvalidDataException` для пустого/битого JSON, `null`-корня,
  несовместимой версии схемы или неверных типов; `TryFromJson` возвращает `false` без исключения.
- `ClanSystem.ReadJson`/`FromSave` глубоко копируют и нормализуют состояние; `TryReadJson` безопасен.
- Нормализация `ClanSaveState.Normalize()` / `ClanState.Normalize()`:
  - отбрасывает `null`/невалидные записи, дубликаты id, кланов с пустым составом, невалидным тегом
    или названием; дубликаты тегов и участников между кланами разрешаются в пользу меньшего id;
  - чинит роли (ровно один лидер; лишние лидеры становятся офицерами; при отсутствии лидера он
    назначается из первого участника), имена, тики, отрицательные вклады/очки;
  - клампит кредиты, ресурсы, очки, счёт, награды, уровни улучшений (неизвестные отбрасываются,
    дубликаты сливаются по максимуму), лимит участников (лишние младшие отбрасываются), слоты и
    вес склада; пересчитывает `reservedCount` из валидных резервов, удаляет резервы без базы/стака;
  - чинит базы (генерирует `base-N`, убирает дубли `containerRef`), цели (завершённые/переполненные,
    лимит активных, fallback названия), сходки (границы тиков/статусы), чат (лимит, длина, пустые),
    журнал казны (лимит, длины, диапазоны дельт), коды приглашений (невалидные/дублируются
    перегенерируются детерминированно), счётчики `next*`;
  - чинит войны (удаляет self/неизвестные/дубли, клампит счёт/награды, активная война не имеет
    победителя, неверный победитель → ничья);
  - нормализация идемпотентна: `ReadJson(json).ToJson() == json`.

---

## 6. Детерминизм и границы

- В `src/Core/Clans/**` нет `DateTime.Now`, `DateTime.UtcNow`, `System.Random`, `Guid.NewGuid`,
  `string.GetHashCode`, `Godot`, `Console.WriteLine`, `Environment.TickCount` (проверяется тестом
  `CoreClanSources_DoNotUseForbiddenApisOrInventoryDependency`).
- Время — только переданные снаружи игровые тики (`long`); `CurrentTick` монотонен, хранится в
  сохранении. Значения по умолчанию для сроков приглашения/заявки рассчитаны на 60 тиков/с
  (сутки = 5 184 000, семь суток = 36 288 000); вызывающий может передать свой срок.
- Случайность — только детерминированные `SeedHelper`/`DeterministicRandom` для кодов приглашения;
  все остальные коллекции и рейтинги обходятся в фиксированном порядке, без хеш-кодов строк.
- Культура: `InvariantCulture` для форматирования/парсинга; тест проверяет совпадение JSON под
  `tr-TR` и `InvariantCulture`.
- Нет жёсткой зависимости от `DarkSpace.Core.Inventory`: id ресурсов — обычные int, вес и слоты —
  собственные поля склада; адаптер к `ItemContainer` появится в следующей фазе.

---

## 7. Что НЕ входит в Phase 0

- **Сеть и лобби:** нет сетевых сообщений, синхронизации в комнате/на сервере, хост-авторитарных
  проверок, keyframe/late join, серверного хранения и рейтингов онлайн; коды приглашений в Phase 0
  хранятся открыто и не заменяют серверную аутентификацию.
- **UI и хаб:** нет меню создания/вступления, панели клана, чата, казны, склада, рейтингов, экранов
  сходок/войн, процедурных эмблем/анимаций/звуков, статей путеводителя.
- **Интеграция с симуляцией:** `WorldSimulation`, команды `IGameCommand`, `CommandCodec`,
  `SimulationSnapshot`, `SnapshotDigest`/golden и `SaveGame` не изменялись; `ClanSaveState` —
  отдельный DTO для будущего сейва/сети.
- **Реальные бои/войны:** война — только данные (счёт, срок, победитель, награда); нет боевых
  действий, влияния на рынок/репутацию/A-Life и территорий.
- **Реальный общий склад/базы:** `ClanBaseRef` — ссылка-строка, а не объект мира; нет перемещения
  предметов между `ItemContainer` и `ClanStorage`, автосинхронизации веса/слотов с инвентарём.
- **Экономика вне клана:** личные кошельки игроков не моделируются; взносы/траты — внешние
  по отношению к ядру клана.
- **Модерация чата и уведомления:** нет фильтра мата, жалоб, системных сообщений о входе/выходе,
  пушей и локализации (тексты отказов — русские, как в остальных модулях Phase 0).
- **Сложные механики:** налогов/десятины, процентов на казну, голосований, дипломатии/союзов,
  участия в сходках по игрокам, истории изменений профиля, ограничения по времени суток — не
  добавлялись.

---

## 8. Тесты и проверка

Новые тесты (xUnit, headless, без сети/Godot/системных часов/ГПСЧ):

- `tests/UnitTests/ClanModelTests.cs` — тег (валидные/невалидные/нормализация), цвета, эмблема,
  создание/значения по умолчанию, валидация полей, уникальность тега/лидера, детерминизм кодов и
  одинаковый JSON при одном сиде, роспуск и освобождение тега, редактирование профиля/эмблемы,
  политика вступления.
- `tests/UnitTests/ClanMembershipTests.cs` — открытое вступление, дубликаты, политики, приглашения
  (принятие/отклонение/отзыв/повтор/истечение/лимиты/полный клан), заявки (подача/рассмотрение/
  отклонение/отмена/истечение/лимиты/полный клан), вступление по коду/ротация/истечение/closed,
  матрица ролей и прав, назначение ролей, исключение/выход/защита лидера и ранга, передача
  лидерства, онлайн-статус.
- `tests/UnitTests/ClanEconomyTests.cs` — взносы/снятие/расход/журнал, лимиты казны/ресурсов/журнала,
  цели кредитов/ресурсов/открытий (прогресс, награды, отказы, лимит, отмена), улучшения (стоимость,
  ресурсы, эффекты, порядок, максимум, атомарность), склад (стаки/вес/слоты/лимиты/выдача),
  базы и резервы (создание/дубли/лимиты/блокировка выдачи/снятие/использование), апгрейды склада и
  веса.
- `tests/UnitTests/ClanDiplomacyTests.cs` — чат (валидация/лимит 100), сходки (объявление,
  расписание, тик, завершение/награда, отмена, истечение, лимит), войны (объявление, запреты,
  счёт, завершение/награда/ничья, автотик, отмена роспуском, монотонность тика), рейтинги
  (очки/войны/цели/создание/id, лимит, ранги известности).
- `tests/UnitTests/ClanPersistenceTests.cs` — полный round-trip и отсоединённость снимка, camelCase
  и отсутствие производных полей, инвариантность к `tr-TR`, битый/несовместимый JSON и `null`,
  нормализация большого набора повреждённых данных с проверкой инвариантов и идемпотентности,
  продолжение сценария после восстановления (совпадение JSON), детерминизм при одинаковом сиде,
  отсутствие запрещённых API и `using DarkSpace.Core.Inventory`.

**Результаты (2026-12-16):**

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений, 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj` — **1665/1665 пройдено** (включая 66 новых
  `Clan*` тестов; длительность ~8 с).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **33/33 пройдено** (~1 с).
- `SimulationSnapshot`, `SnapshotDigest`, golden, `SaveGame`, `ROADMAP.md`, `README.md`, `MEMORY.md`,
  `GuideContent` и существующие файлы не изменялись.

---

## 9. Риски и открытые вопросы

1. **Тик-рейт сроков по умолчанию:** приглашение/заявка по умолчанию рассчитаны на 60 тиков/с;
   если симуляция/лобби используют другой тик, интегратору следует передавать `durationTicks` явно.
2. **Коды приглашений в сохранении:** хранятся в открытом виде (Phase 0, автономное ядро). Для
   сетевого сервера понадобится политика ротации/хеширования и серверная выдача.
3. **Нормализация «лечит» или удаляет:** битые кланы с невалидным тегом/именем/пустым составом,
   дубликаты тегов/игроков и неизвестные улучшения отбрасываются; это может привести к потере
   части данных в повреждённом сейве. Правила описаны в §5 и покрыты тестом.
4. **Цели и казна:** кредитная/ресурсная цель списывает средства казны/склада (а не личные
   кошельки игроков); при отмене цели прогресс не возвращается. Это стартовая гипотеза баланса.
5. **Рынок/скидка:** `MarketDiscountPercent` — только вычисляемая характеристика клана; интеграция
   в рынок/контракты появится в следующих фазах и не должна менять golden без отдельного сида.
6. **Награды и очки:** награды целей/сходок/войн создают кредиты «из системы» (с записью в журнал);
   при переполнении лимита казны фактически начисляется остаток. Баланс наград — стартовый.
7. **Склад и базы:** ссылки на контейнеры/базы — строки; реальная синхронизация с `ItemContainer`
   и объектами станций/баз — следующая фаза.
8. **Рейтинги:** только локальный/детерминированный срез кланов; онлайн-лидерборды, сезоны и
   античит — вне Phase 0.
