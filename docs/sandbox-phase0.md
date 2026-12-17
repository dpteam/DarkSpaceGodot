# Dark Space — песочница и права: Phase 0 ядра

**Дата:** 2026-12-17
**Статус:** Phase 0 готов: автономный детерминированный модуль `src/Core/Sandbox/**`
(режим, правила, роли/права, журнал аудита, изоляция прогресса/сейвов, серверная политика,
декларативные отладочные запросы) + 60 unit-тестов.
**Основание:** `ROADMAP.md` («Режим песочницы (Sandbox)», «Права и роли для читерских/админских
функций»), `AGENT.md`, `docs/save-slots.md`, `docs/shipyard-wallet.md`, `docs/achievements.md`,
`docs/multiplayer-core-net.md`, `docs/multiplayer-servers.md`.
**Что не менялось:** `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden-сценарий,
`src/Core/Simulation/**`, `src/Core/Network/**`, `src/Core/Data/Save/**`, `src/Gameplay/**`,
UI, проект Godot, сетевой протокол. Добавлены только новые файлы модуля, тестов и этот документ.

---

## 1. Что сделано

1. **Режим и правила.** `SandboxMode` (Off/On), `SandboxRules` с 17 подфлагами и числовыми
   лимитами, `SandboxConfig` для сессии/сейва. Есть пресеты «ничего», «по умолчанию» и
   «разрешить всё», клампы и валидация.
2. **Права.** `PlayerRole` (Player/Host/Admin/Developer), `SandboxPermission`,
   `SandboxAuthority`, проверки `CanEnable/CanUse/CanSpawn/CanTeleport` с причиной отказа.
   В сингле игрок включает песочницу сам с предупреждением; на сервере — только хост или
   администратор с токеном/белым списком. Клиент по умолчанию не может включить песочницу сам.
3. **Аудит.** `SandboxAuditDraft`/`SandboxAuditEntry`/`SandboxAuditLog`: кто, когда (игровое
   время), что включил/сделал, роль, мировой сид, причина, разрешено/отклонено. JSON schema 1,
   ротация старых записей, секреты не пишутся.
4. **Изоляция прогресса.** `SandboxSaveFlag`, `SandboxSaveSpace`, `SandboxProgressIsolation`,
   `SandboxSaveRules`: песочные сейвы живут в отдельном пространстве имён, достижения/рейтинги/
   события/награды/недельные сходки/таблицы лидеров/сюжетные вехи не учитываются, смешивание
   обычного и песочного сейвов запрещено с причиной.
5. **Серверная модель.** `SandboxServerPolicy`: по умолчанию песочница выключена, задаются
   допустимые роли, токен/белый список, отдельные песочные комнаты и лимиты. Политика — данные,
   сетевой протокол не менялся.
6. **QA/дебаг API.** `SandboxGrant`, `SandboxSpawn`, `SandboxTeleport`, `SandboxChangeSystem`,
   `SandboxUnlock`, `SandboxMissionSelection` — чистые декларативные запросы с причиной и
   лимитами. `SandboxSystem` связывает права, правила, сессию и аудит; мир он не меняет.
7. **Данные и миграции.** `SandboxSessionState` (активна, кем/когда включена, конфиг, метка
   сейва) и `SandboxSaveFlag` с JSON schema 1; схема 0 читается как legacy и мигрирует; битые
   данные/будущие версии отвергаются.

---

## 2. Архитектура

| Файл | Назначение |
|---|---|
| `SandboxEnums.cs` | `SandboxMode`, `PlayerRole`, `SandboxFeature`, виды выдач/спавна/телепорта/открытия, `SandboxProgressKind`, `SandboxDenialReason`, `SandboxOperationKind`. |
| `SandboxJson.cs` | Общие границы (`SandboxLimits`), длины строк, camelCase JSON, клампы, hex-идентификаторы. |
| `SandboxRules.cs` | `SandboxRules` (флаги + лимиты, пресеты, `Sanitized`/`Validate`) и `SandboxConfig`. |
| `SandboxPermissions.cs` | Права ролей, `SandboxDecision`, `SandboxAuthority` (`CheckEnable/CheckPermission/CheckFeature/CheckSpawn/CheckTeleport`). |
| `SandboxServerPolicy.cs` | Серверная политика: выключатель, роли, токен, белый список, лимиты комнат, JSON без секрета по умолчанию. |
| `SandboxAuditLog.cs` | Журнал аудита и его JSON schema 1, ротация, нормализация. |
| `SandboxSaveIsolation.cs` | Метка сейва, песочное пространство имён/слоты, изоляция прогресса, совместимость сейвов. |
| `SandboxSessionState.cs` | Состояние песочной сессии, детерминированные `SessionId`, JSON schema 1 и миграция 0→1. |
| `SandboxEconomy.cs` | Применение правил к ценам, крафту, контенту, опасностям и ускорению времени. |
| `SandboxRequests.cs` | Декларативные запросы, их валидация и `SandboxRequestValidator` (права + функция). |
| `SandboxSystem.cs` | Координатор: включение/выключение, запросы, изменение флагов, аудит, экспорт JSON. |

Модуль не зависит от Godot, сети, файловой системы и системных часов. Все операции —
чистые функции или данные; игровое время передаётся явно. Запрещённые API
(`DateTime`, `System.Random`, `Guid`, `GetHashCode`, `Stopwatch`, `Environment.TickCount`)
не используются, это проверяет отдельный тест.

---

## 3. Режим и правила

### 3.1. Подфлаги

| Флаг | Что разрешает |
|---|---|
| `FreePurchases` | Цена 0 в верфи, рынке, технологиях, ремонте и услугах. |
| `FreeCrafting` | Крафт без ресурсов и ингредиентов. |
| `AllRecipes` / `AllBlueprints` | Все рецепты/чертежи открыты с начала сессии. |
| `AllShipsAndModules` | Любые корабли, модули и улучшения без прогресса. |
| `AnyMission` | Любая сюжетная миссия/контракт доступны для выбора. |
| `SpawnItems` / `SpawnShips` / `SpawnNpc` | Спавн предметов, кораблей, NPC. |
| `Teleport` | Телепорт и смена системы. |
| `FreeCredits` / `FreeArchiCoin` | Свободные кредиты/Архикоин в пределах лимита выдачи. |
| `DisableHazards` / `DisableWanted` / `DisableHunger` | Отключение опасностей среды, розыска, голода. |
| `TimeAcceleration` | Ускорение времени до `MaxTimeScale`. |
| `DebugOverlays` | Отладочные оверлеи и служебные подсказки. |

`SandboxRules.Everything` включает все флаги и максимальные лимиты.
`SandboxRules.CreateDefault()` включает всё, кроме `DebugOverlays`, с более скромными лимитами.
`SandboxRules.None` не разрешает ничего.

### 3.2. Лимиты и валидация

| Поле | По умолчанию | Границы |
|---|---|---|
| `MaxCreditsPerGrant` | 100 000 | 0 … 1 000 000 000 000 |
| `MaxGrantQuantity` | 1 000 | 1 … 100 000 |
| `MaxSpawnCount` | 32 | 1 … 256 |
| `MaxTimeScale` | 4 | 1 … 64 |

`SandboxRules.Validate()` возвращает список проблем и не бросает исключений. `Sanitized()`
возвращает нормализованную копию: неизвестные биты флагов отбрасываются, числа клампятся.
`SandboxConfig.Validate()` дополнительно требует причину для включённой песочницы.

---

## 4. Роли и права

| Роль | Права |
|---|---|
| `Player` | В сети прав песочницы нет. В одиночной игре может включить песочницу с предупреждением. |
| `Host` | Включение/выключение, использование функций, спавн, телепорт, ресурсы, открытие контента, выбор миссии, просмотр аудита. Настройка серверной политики — только у Admin/Developer. |
| `Admin` | Все права, включая настройку серверной политики. |
| `Developer` | Все права для отладки/QA. |

Проверки:

- `CheckEnable(policy)` / `CanEnable(policy)` — можно ли включить песочницу в данном окружении.
- `CheckPermission(permission, policy)` / `CanUse(permission, policy)` — есть ли право у роли с учётом хоста/клиента/токена.
- `CheckFeature(feature, rules, policy)` / `CanUse(feature, rules, policy)` — включён ли флаг и есть ли право использования.
- `CheckSpawn(policy, rules)` / `CanSpawn(policy, rules)` и `CheckTeleport(policy, rules)` / `CanTeleport(policy, rules)` — частные случаи с понятной причиной.

Порядок для сервера:

1. политика `Enabled = false` → `ServerPolicyDisabled`;
2. `AllowSandboxRooms = false` → `ServerPolicyNoSandboxRooms`;
3. хост — доверенный, если `RequireTokenForHost = false`;
4. удалённый администратор — нужен токен или белый список (`RequireAdminToken`);
5. удалённый клиент без прав → `RoleNotAllowed` / `ClientSelfEnableForbidden`;
6. `AllowClientSelfEnable = true` — явное разрешение сервера, по умолчанию выключено.

В сингле возвращается предупреждение: «прогресс, достижения и рейтинги этого сейва не
учитываются». Отказ всегда содержит `SandboxDenialReason` и готовую русскую фразу.

---

## 5. Изоляция прогресса и сейвов

### 5.1. Изоляция прогресса

`SandboxProgressIsolation.Sandbox` выключает учёт:

- достижений (`Achievements`);
- рейтингов и рекордов (`Ratings`);
- событий мира и A-Life (`Events`);
- наград и печатей (`Rewards`);
- недельных сходок (`WeeklyGatherings`);
- досок почёта/таблиц лидеров (`Leaderboards`);
- сюжетных вех (`StoryMilestones`).

`SandboxProgressIsolation.Normal` включает всё. В активной песочной сессии
`SandboxSessionState.Normalize()` принудительно ставит полную изоляцию, даже если JSON пытались
подменить. Будущие системы достижений/рейтингов должны спрашивать `Counts(kind)` перед записью.

### 5.2. Пространство имён и слоты

Песочные сейвы не смешиваются с обычными:

| Что | Значение |
|---|---|
| Пространство имён | `sandbox` |
| Префикс файла | `savegame-sandbox-` |
| Слоты | 3 (`savegame-sandbox-1.json` … `-3.json`) |
| Отображение | «ПЕСОЧНИЦА 1…3» |

`SandboxSaveSpace` разбирает/нормализует имена файлов, `SandboxSaveFlag` хранит
`isSandbox`, `sessionId`, `worldSeed`, `activatedAtSecond`, `space`.

### 5.3. Совместимость

`SandboxSaveRules.Evaluate(storedFlag, requestedMode, worldSeed, sessionId)`:

| Ситуация | Результат |
|---|---|
| обычный → обычный | загрузка разрешена |
| обычный/без метки → песочница | запрещено, нужен отдельный песочный слот |
| песочный → обычная игра | запрещено, прогресс изолирован |
| песочный → песочный, другой мировой сид | запрещено |
| песочный → песочный, другая сессия | загрузка разрешена, прогресс остаётся изолированным |
| песочный → песочный, та же сессия | загрузка разрешена |

---

## 6. Серверная модель

`SandboxServerPolicy` — данные, которые сервер/хост читает из конфига:

| Поле | По умолчанию | Смысл |
|---|---|---|
| `Enabled` | `false` | Главный выключатель песочницы на сервере. |
| `AllowSinglePlayer` | `true` | Разрешить песочницу в одиночной игре. |
| `AllowSandboxRooms` | `true` | Разрешить отдельные песочные комнаты. |
| `AllowClientSelfEnable` | `false` | Явно разрешить клиентам включать песочницу. |
| `RequireReason` | `true` | Требовать причину включения/операции. |
| `RequireTokenForHost` | `false` | Требовать токен даже от хоста. |
| `RequireAdminToken` | `true` | Требовать токен/белый список от удалённого администратора. |
| `MaxSandboxRooms` | 4 | Лимит песочных комнат (1…64). |
| `MaxPlayersPerSandboxRoom` | 4 | Лимит игроков в комнате (1…16). |
| `MinimumServerRole` | `Host` | Минимальная роль для удалённого включения. |
| `AdminToken` | пусто | Секрет; не выгружается в JSON без `includeSecret: true`. |
| `AdminPlayerIds` / `AdminNames` | пусто | Белый список администраторов. |
| `DefaultRules` | пресет песочницы | Правила новых сессий. |

`MatchesToken` сравнивает токен без раннего выхода по символам. `Normalize()` чистит списки,
обрезает токен, клампит лимиты и чинит минимальную роль. `Validate()` сообщает, если включённая
политика осталась без токена и без белого списка.

Применение к лобби — данные, без изменения протокола: `EvaluateRoom(kind, currentSandboxRooms)`
возвращает `SandboxRoomDecision` (можно ли открыть обычную/песочную комнату, лимит игроков и
причину отказа). Обычная комната разрешена всегда, песочная — только при `Enabled`,
`AllowSandboxRooms` и свободном лимите `MaxSandboxRooms`; при переполнении —
`ServerLimitReached`.

Политика не меняет `LobbyState`, `RoomHost`, `CommandCodec` или снимок: будущая фаза добавит
применение к комнате/лобби отдельным слоем.

---

## 7. Отладочные запросы (QA)

Все запросы — декларативные: они описывают намерение и проходят проверку, но не мутируют мир.
Применение к `WorldSimulation`/UI — следующая фаза, через команды и панель.

| Тип | Поля | Операция |
|---|---|---|
| `SandboxGrant` | `Kind`, `TargetId`, `Amount`, `Reason` | выдача предмета/корабля/модуля/улучшения/кредитов/Архикоина |
| `SandboxSpawn` | `Kind`, `TargetId`, `Count`, `Reason` | спавн предмета/корабля/NPC |
| `SandboxTeleport` | `Kind`, `GalaxyIndex`, `SystemIndex`, `PlanetIndex`, `Reason` | телепорт в систему/на станцию/планету |
| `SandboxChangeSystem` | `GalaxyIndex`, `SystemIndex`, `Reason` | смена системы |
| `SandboxUnlock` | `Kind`, `TargetId`, `Reason` | рецепт/чертёж/весь контент |
| `SandboxMissionSelection` | `MissionId`, `OfferIndex`, `Reason` | выбор любой миссии/контракта |

`SandboxGrant.Validate(rules)` клампит сумму/количество и возвращает `Clamped = true`.
`SandboxRequestValidator.Validate(request, rules, authority, policy)` сначала проверяет структуру
и лимиты, затем право и флаг песочницы. `SandboxSystem.TryApply(request, gameSecond)` пишет
результат в аудит и возвращает `SandboxRequestResult`.

Пример для консоли/QA (C#):

```csharp
var system = new SandboxSystem(
    worldSeed: 123456UL,
    authority: SandboxAuthority.SinglePlayer("qa", "Тестер"),
    policy: SandboxServerPolicy.CreateDefault());

SandboxDecision enabled = system.TryEnable(
    SandboxRules.CreateDefault(),
    "проверка прогрессии",
    gameSecond: 0);

if (enabled.Allowed)
{
    SandboxRequestResult credits = system.TryApply(
        new SandboxGrant(SandboxGrantKind.Credits, string.Empty, 50_000.0, "QA: тест верфи"),
        gameSecond: 10);

    SandboxRequestResult teleport = system.TryApply(
        new SandboxTeleport(SandboxTeleportKind.Planet, 0, 1, 2, "QA: проверка планеты"),
        gameSecond: 20);

    string auditJson = system.ExportAuditJson();
}
```

Для сервера:

```csharp
var policy = SandboxServerPolicy.CreateSandboxServer("admin-token");
var admin = SandboxAuthority.RemoteClient(
    PlayerRole.Admin,
    hasValidToken: policy.MatchesToken("admin-token"),
    actorId: "admin-7",
    actorName: "Админ");

var serverSystem = new SandboxSystem(
    worldSeed: 777UL,
    authority: admin,
    policy: policy,
    roomCode: "AB12");

serverSystem.TryEnable(SandboxRules.CreateDefault(), "QA песочной комнаты", 0);
```

---

## 8. Аудит

`SandboxAuditLog.Record(SandboxAuditDraft)` добавляет запись и возвращает её. Поля:

- `Sequence` — порядковый номер;
- `GameSecond` — игровое время (детерминированное «когда»);
- `ActorId`/`ActorName`/`Role` — кто;
- `Operation`/`Feature`/`Detail` — что;
- `Allowed`/`Reason`/`ReasonText` — результат и причина;
- `WorldSeed`, `SessionId`, `RoomCode` — контекст мира/сессии/комнаты.

Журнал хранит последние 1024 записи, старые вытесняются. JSON schema 1 (camelCase,
инвариантная культура) не содержит токенов и секретов. При загрузке невалидные записи
отбрасываются, последовательность перенумеровывается.

---

## 9. Проверки

| Проверка | Результат |
|---|---|
| `dotnet build DarkSpace.sln -v q` | 0 предупреждений / 0 ошибок |
| `dotnet test tests/UnitTests/UnitTests.csproj` | 3637 зелёных (60 новых `Sandbox*`) |
| `dotnet test tests/IntegrationTests/IntegrationTests.csproj` | 44 зелёных |
| Golden/digest/`SimulationSnapshot` | не менялись |
| Запрещённые API в `src/Core/Sandbox/**` | отдельный тест, нарушений нет |

Покрытие новых тестов:

- `SandboxRulesTests` — пресеты, маски флагов, клампы, валидация, конфиг;
- `SandboxPermissionsTests` — роли, сингл/хост/админ/клиент, токен, белый список, флаги;
- `SandboxServerPolicyTests` — безопасные значения по умолчанию, токен, нормализация, JSON;
- `SandboxAuditTests` — запись, ротация, JSON, нормализация, культура, копия;
- `SandboxSaveIsolationTests` — слоты, метка, изоляция прогресса, все правила совместимости;
- `SandboxSessionTests` — выключенная/включённая сессия, детерминированный id, ремонт, JSON и миграция 0→1;
- `SandboxRequestsTests` — лимиты/клампы, причины, индексы, права, функции;
- `SandboxSystemTests` — включение/выключение, серверные сценарии, запросы, аудит, экспорт;
- `SandboxForbiddenTests` — отсутствие запрещённых API.

---

## 10. Что НЕ входит в Phase 0

1. **UI-панель песочницы** и экран отладки — следующая фаза; сейчас есть только данные и API.
2. **Команды симуляции** (`IGameCommand`) и реальное бесплатное применение цен/крафта/контента —
   нужна интеграция в `WorldSimulation`/магазины/инвентарь с проверкой golden.
3. **Сеть и лобби** — `SandboxServerPolicy` пока не подключена к `RoomHost`/`LobbyState`,
   сетевой протокол и снимок не менялись.
4. **Серверные сейвы песочницы** — описаны пространство имён и совместимость, но запись/чтение
   слотов и серверный `CaptureSave/ApplySave` — отдельная волна.
5. **Достижения/рейтинги** — изоляция описана флагами; сами системы должны начать спрашивать
   `SandboxProgressIsolation.Counts(...)` при интеграции.
6. **Горячая клавиша/консоль** — появятся вместе с UI и проверкой прав в реальном вводе.
7. **Отдельные «песочные комнаты»** — политика и лимиты готовы, создание комнат в сети — дальше.

---

## 11. Риски и ограничения

1. **Дублирование правил с будущей симуляцией.** `SandboxEconomy` — чистые проверки; при
   интеграции нельзя дублировать формулы цен: источником истины останутся магазины/крафт,
   а песочница будет только подменять итоговую цену/доступность.
2. **Токен в конфиге.** `AdminToken` хранится строкой; JSON по умолчанию его не выгружает.
   Серверный конфиг должен ограничивать доступ к файлу, как и любой другой секрет.
3. **Аудит — данные, не гарантия.** Журнал можно потерять при аварии; для юридически значимого
   аудита нужна серверная запись в защищённое хранилище (следующая фаза).
4. **Изоляция прогресса требует дисциплины.** Пока достижения/рейтинги не вызывают
   `Counts(...)`, песочный прогресс технически может попасть в обычные счётчики. Это
   осознанно вынесено в интеграционную фазу, чтобы не менять существующие системы в Phase 0.
5. **Одиночный игрок с ролью `Player`.** В сингле права обходятся намеренно: игрок — владелец
   своего мира. На сервере та же роль прав не даёт; это разделение закреплено тестами.
6. **Идентификатор сессии не является криптографическим.** Это детерминированный hex от сида,
   актора и времени; он нужен для изоляции/аудита, а не для аутентификации. Аутентификация —
   токен/белый список/серверная политика.