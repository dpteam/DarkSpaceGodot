# Dark Space — читы и команды в духе Spore: Phase 0

**Дата:** 2026-12-17
**Статус:** Phase 0 готов: автономный детерминированный модуль `src/Core/Commands/**`
(namespace `DarkSpace.Core.Commands`) — каталог из 43 команд, типизированный разбор,
права/подтверждения/аудит, состояние каталога JSON schema 1 и 60 unit-тестов.
**Основание:** `ROADMAP.md` («Читы/команды в духе Spore (адаптированные)», «Режим песочницы»,
«Права и роли для читерских/админских функций»), `AGENT.md`, `docs/sandbox-phase0.md`,
`docs/npc-interaction-phase0.md`, `docs/text-chat.md`.
**Что не менялось:** `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden-сценарий,
`src/Core/Sandbox/**`, `src/Core/Interaction/NpcInteractionCommands.cs`, `src/Core/Chat/**`,
`src/Core/Data/Save/**`, UI, проект Godot, сетевой протокол. Добавлены только новые файлы
модуля команд, тестов и этот документ.

---

## 1. Что сделано

1. **Каталог 43 команд** с ключом, русскими/английскими алиасами, аргументами и диапазонами,
   описанием, примером, минимальной ролью, правом и функцией песочницы, подтверждением,
   опасностью, меткой аудита и категорией (`Spawn/Travel/Debug/World/Economy/Meta`).
2. **Разбор.** `CommandParser`/`CommandRegistry`: токенизация с кавычками и экранированием,
   типы `Text/Identifier/Choice/Integer/Decimal/Boolean`, обязательные и необязательные
   аргументы, значения по умолчанию, диапазоны, русские и английские варианты значений,
   ошибки с причиной, подсказки и автодополнение.
3. **Проверка без выполнения.** `CommandInvocation`, `CommandDecision` (`Allow/Deny/NeedsConfirm`),
   `CommandService`: роль → песочница → право → функция → подтверждение. Команды **не меняют мир**
   и не вызывают `WorldSimulation`.
4. **Связь с песочницей.** Используются существующие `PlayerRole`, `SandboxPermission`,
   `SandboxFeature`, `SandboxRules`, `SandboxAuthority`, `SandboxServerPolicy`,
   `SandboxOperationKind`, `SandboxAuditDraft`. `CommandSandboxBridge` превращает проверенную
   команду в черновик записи аудита песочницы.
5. **Безопасность прогресса.** Команды, меняющие мир, помечены `SandboxOnly`, `NoAchievements`
   и `ChangesWorld`; отладочные — `Debug`; сохранение — `ChangesSave`. Это контракт для будущих
   достижений, рейтингов, снимка и сейвов.
6. **Состояние и JSON.** `CommandCatalogState` (schema 1): отключённые/закреплённые/недавние
   команды, счётчики проверок, мировой сид. Нормализация отбрасывает неизвестные ключи и
   дубликаты, клампит счётчики, чинит битые списки.
7. **Аудит.** `CommandAuditLog` хранит до 1024 проверок: кто, когда (игровое время), команда,
   аргументы, статус, причина, роль, мировой сид. Секретов в журнале нет.

---

## 2. Файлы и типы

| Файл | Основные типы |
|---|---|
| `CommandEnums.cs` | `CommandCategory`, `CommandArgumentKind`, `CommandSafety`, `CommandDanger`, `CommandDecisionStatus`, `CommandDenialReason`, `CommandAuditKind`. |
| `CommandJson.cs` | `CommandLimits`, `CommandJson` (границы, camelCase JSON, клампы, проверка ключей). |
| `CommandArguments.cs` | `CommandChoice`, `CommandArgumentDefinition`, `CommandArgumentValue`, `CommandParseError`, `CommandSuggestion`. |
| `CommandDefinition.cs` | `CommandRule`, `CommandDefinition` (ключ, алиасы, аргументы, права, опасность, аудит, `Usage`). |
| `CommandCatalog.cs` | 43 определения и фасад `CommandCatalog` (`All`, `Find`, `Contains`, `Complete`, `CompleteArguments`, `FormatHelp`). |
| `CommandRegistry.cs` | `CommandRegistry`: уникальность имён, поиск, автодополнение, справка. |
| `CommandParser.cs` | `CommandParseResult`, `CommandRules`, `CommandParser` (`Parse`, `Tokenize`). |
| `CommandInvocation.cs` | `CommandContext`, `CommandDecision`, `CommandInvocation`, `CommandSandboxBridge`, `CommandAuditEntry`, `CommandAuditLog`, `CommandService`. |
| `CommandCatalogState.cs` | `CommandCatalogState` (schema 1, нормализация, `ToJson/FromJson/TryFromJson`). |

Тесты: `tests/UnitTests/CommandTestKit.cs` и пять файлов `Command*Tests.cs` (60 тестовых случаев).

---

## 3. Каталог команд

### 3.1. Обозначения

- **Роль** — минимальная роль: `Player` (игрок), `Host` (хост), `Admin` (администратор),
  `Developer` (разработчик). В одиночной игре обычный игрок получает уровень хоста, но не
  администратора/разработчика — так же, как в `InteractionCommandService`.
- **Песочница** — нужна ли включённая песочница и какая функция/право.
- **Подтв.** — требуется подтверждение перед выполнением.
- **Риск** — `None/Low/Medium/High/Critical` для UI и защиты от случайного ввода.
- **Аудит** — метка `Query/Spawn/Travel/WorldMutation/Economy/Debug/Cinematic/Save/Meta`.

### 3.2. Спавн

| Команда | Алиасы | Аргументы | Роль | Песочница | Подтв. | Риск |
|---|---|---|---|---|---|---|
| `/addCargo` | `addcargo`, `добавитьгруз`, `груз` | `<kind: animal\|plant\|rare\|slot> [count 1…100000]` | Host | `SpawnItems`, `Spawn` | да | Medium |

```text
/addCargo rare 10
/addCargo plant
```

### 3.3. Перелёт

| Команда | Алиасы | Аргументы | Роль | Песочница | Подтв. | Риск |
|---|---|---|---|---|---|---|
| `/flyto` | `flyto`, `лететь`, `флайту` | `<target: bh\|pp\|gc\|oo\|og\|om\|gg\|gm\|mm\|civ\|tribe\|empire\|archi\|sol\|star\|home> [name]` | Host | `Teleport`, `Teleport` | да | High |
| `/ourSystem` | `oursystem`, `нашасистема`, `домой` | — | Host | `Teleport`, `Teleport` | да | Medium |
| `/testTravel` | `testtravel`, `тестпутешествие` | `<distance> <here\|core>` | Developer | `Teleport`, `Teleport` | да | Medium |

Для `star` имя обязательно: `/flyto star "Солнце"`. Цели `bh/pp/gc/oo/og/om/gg/gm/mm/civ/tribe/empire/archi/sol/star/home`
адаптированы под наши чёрные дыры, протопланетный диск, центр галактики, двойные звёзды,
цивилизации/племена/империи, систему Архитектора, Солнечную систему, именованную звезду и дом.

### 3.4. Мир

| Команда | Аргументы | Роль | Песочница | Подтв. | Риск |
|---|---|---|---|---|---|
| `/solarRollover` | — | Host | `TimeAcceleration` | да | Medium |
| `/day` | `<seconds 1…10000000>` | Host | `TimeAcceleration` | да | Medium |
| `/siderealDay` | `<seconds 1…10000000>` | Host | `TimeAcceleration` | да | Medium |
| `/year` | `<seconds 1…1000000000>` | Host | `TimeAcceleration` | да | Medium |
| `/setRelationship` | `<value −1000…1000>` | Admin | `UseFeatures` | да | High |
| `/setArchetype` | `<personality>` | Admin | `UseFeatures` | да | Medium |
| `/setEmpireTrait` | `<trait>` | Admin | `UseFeatures` | да | Medium |
| `/startEvent` | `<name>` | Admin | `UseFeatures` | да | High |
| `/rename` | `<star\|planet> <name>` | Admin | `UseFeatures` | да | Medium |
| `/planet` | `<script>` | Developer | `UseFeatures` | да | Critical |
| `/addAllies` | `<count 1…64>` | Admin | `UseFeatures` | да | Medium |
| `/clearPlanet` | — | Admin | `UseFeatures` | да | Critical |
| `/forceAdventure` | `<on\|off>` | Developer | `UseFeatures` | да | High |
| `/initStarRecords` | `<radius 0…100000>` | Developer | `UseFeatures` | да | High |
| `/initPlanetRecords` | `<radius 0…100000>` | Developer | `UseFeatures` | да | High |
| `/lateGame` | `<on\|off>` | Developer | `UseFeatures` | да | High |

Архетипы: `warrior/trader/scientist/shaman/zealot/diplomat/explorer/artist` (русские варианты
`воин/торговец/учёный/шаман/фанатик/дипломат/исследователь/художник`).
Черты империи: `aggressive/peaceful/scientific/mercantile/spiritual/expansionist/isolationist`.

### 3.5. Экономика

| Команда | Аргументы | Роль | Песочница | Подтв. | Риск |
|---|---|---|---|---|---|
| `/trade` | — | Player | — | — | None |
| `/rares` | — | Player | — | — | None |
| `/money` | `<value 0…1000000000000>` | Host | `FreeCredits`, `GrantResources` | да | High |

```text
/money 50000
/money 1500.5
```

### 3.6. Отладка

| Команда | Аргументы | Роль | Песочница | Подтв. | Риск |
|---|---|---|---|---|---|
| `/listSpecies` | — | Player | — | — | None |
| `/listEmpires` | — | Player | — | — | None |
| `/picking` | `[on\|off]` | Developer | `DebugOverlays` | — | Low |
| `/debugUI` | `[on\|off]` | Developer | `DebugOverlays` | — | Low |
| `/debug` | `<counts\|relationship\|planet>` | Developer | — | — | Low |
| `/zones` | — | Player | — | — | None |
| `/dump` | `<planets\|rel>` | Developer | — | — | Low |
| `/wildlife` | `<radius 0…100000>` | Developer | — | — | Low |
| `/reach` | `<radius 0…100000> <jumpsize 1…1000>` | Developer | — | — | Low |
| `/allEmpires` | — | Player | — | — | None |
| `/speedUI` | — | Developer | — | — | Low |
| `/vtune` | — | Developer | — | — | Low |
| `/dumpEventTimes` | — | Developer | — | — | Low |
| `/listComm` | — | Player | — | — | None |

### 3.7. Служебные

| Команда | Аргументы | Роль | Песочница | Подтв. | Риск |
|---|---|---|---|---|---|
| `/cheatHelp` | `[command]` | Player | — | — | None |
| `/runCinematic` | `<name>` | Developer | `UseFeatures` | — | Medium |
| `/forceAutoSave` | — | Developer | `UseFeatures` | да | High |
| `/enableGetOut` | — | Developer | `UseFeatures` | — | Low |
| `/alex` | `[on\|off]` | Developer | `UseFeatures` | — | Low |
| `/demo` | — | Developer | `UseFeatures` | — | Low |

`/cheatHelp` показывает категории и строки использования; `/cheatHelp Travel` фильтрует по
категории. Автодополнение работает по префиксу ключа, алиаса и значений аргументов.

---

## 4. Разбор и проверка

### 4.1. Парсер

`CommandParser.Parse(raw)`:

1. Пустая строка или текст без `/` → `IsCommand = false`.
2. Имя команды ищется в `CommandRegistry` без учёта регистра; неизвестная команда получает
   `UnknownCommand` и подсказки.
3. Аргументы токенизируются: пробелы разделяют, `"..."` сохраняет пробелы, `\"` и `\\`
   экранируются; незакрытая кавычка — ошибка.
4. Каждый аргумент проверяется по типу: `Text`, `Identifier`, `Choice`, `Integer`, `Decimal`,
   `Boolean`. Для чисел проверяется диапазон, для выбора — каноническое значение.
5. Необязательные аргументы получают значение по умолчанию (`addCargo count = 1`,
   `debugUI state = on`), лишние значения отклоняются.
6. Специальные правила (`flyto star <name>`) проверяются после типов.

`CommandParseResult` содержит: `Raw`, `IsCommand`, `Key`, `Definition`, `Arguments`, `Errors`,
`Suggestions`, `Usage`, `Error`, `IsValid`, `GetArgument`, `TryGetInteger/TryGetDecimal/TryGetBoolean`.

### 4.2. Решение

`CommandService.Evaluate(raw, context)` проходит по порядку:

| Шаг | Проверка | Причина отказа |
|---|---|---|
| 1 | Строка является командой | `NotACommand` |
| 2 | Команда известна | `UnknownCommand` |
| 3 | Аргументы валидны | `MissingArgument`, `UnexpectedArgument`, `InvalidArgument`, `ArgumentOutOfRange` |
| 4 | Команда включена в состоянии каталога | `CommandDisabled` |
| 5 | Роль не ниже минимальной | `RoleNotAllowed` |
| 6 | Песочница включена, если нужна | `SandboxDisabled` |
| 7 | Право песочницы | `RoleNotAllowed`, `TokenRequired`, `ServerPolicyDenied` |
| 8 | Функция песочницы включена | `FeatureNotAllowed` |
| 9 | Подтверждение получено | `ConfirmationRequired` → `NeedsConfirm` |

`CommandDecision` содержит `Status`, `Reason`, `SandboxReason`, `Message`, `EffectiveRole`,
`Danger`, `Safety`, `AuditKind`, `CommandKey`. Даже `Allow` означает только разрешение:
мир не меняется, снимок и сейв не трогаются.

### 4.3. Роли и подтверждения

- В одиночной игре `Player` поднимается до `Host`; `Admin` и `Developer` остаются как есть.
- На сервере роль берётся из `SandboxAuthority`; удалённому администратору нужен токен или
  белый список (`SandboxServerPolicy.RequireAdminToken`).
- Подтверждение требуется для денег, телепорта, спавна, отношений, событий, переименований,
  планетных скриптов, союзников, очистки планеты, поздней игры, автосохранения и `testTravel`.
- `NeedsConfirm` не является выполнением: повторный вызов с `Confirmed = true` даёт `Allow`.
- Все проверки пишутся в `CommandAuditLog` и учитываются в `CommandCatalogState`.

---

## 5. Отличия от Spore и наша адаптация

| Spore-идея | Адаптация Dark Space |
|---|---|
| `addCargo`/`listspecies`/`listempires` | Груз, виды и империи привязаны к нашим товарам, расам, фракциям и A-Life, а не к клеточной/космической шкале Spore. |
| `solarRollover`, `day`, `siderealDay`, `year` | Работают с длительностью суток/года и освещением наших систем, а не с «ходом солнца» Spore. |
| `flyto bh/pp/gc/...` | Цели — наши чёрные дыры, протопланетный диск, центр галактики, двойные звёзды, Архитектор, Солнце и дом; `star` требует имя. |
| `money`, `setRelationship`, `setEmpireTrait` | Кредиты, отношения и черты империй используют наши экономику/фракции/репутацию. |
| `startEvent`, `runCinematic`, `forceAdventure` | События и катсцены — наши директора событий и сюжетные сцены, а не сценарий Spore. |
| `planet`, `clearPlanet`, `init*Records`, `wildlife`, `reach` | Отладка наших планет, поселений, записей и достижимости; мир не меняется в Phase 0. |
| `debugUI`, `picking`, `vtune`, `speedUI`, `dump*` | Наши отладочные оверлеи и QA-инструменты, доступные только разработчику. |
| `alex`, `demo`, `enableGetOut`, `forceAutoSave`, `lateGame` | Служебные QA-переключатели и сценарии; без скрытых пасхалок и без влияния на обычный прогресс. |

Ключевое отличие: **каталог не является консолью выполнения**. Он описывает команду и проверяет
права, но не вызывает симуляцию, не меняет снимок, не пишет сейв и не трогает сеть.

---

## 6. Детерминизм, JSON и безопасность

- Нет обращений к системным часам, генераторам случайных чисел, `Guid`, `GetHashCode`,
  `Console.WriteLine`, `Thread.Sleep`, `Stopwatch`, `Environment.TickCount`; это проверяет
  `CommandForbiddenTests`.
- Время (`GameSecond`) и мировой сид передаются вызывающим слоем.
- JSON — camelCase, инвариантная культура, комментарии и висячие запятые читаются.
- `CommandCatalogState` schema 1: `SchemaVersion`, `WorldSeed`, `DisabledKeys`, `PinnedKeys`,
  `RecentKeys`, `LastCommandKey`, `TotalEvaluations`, `AllowedCount`, `DeniedCount`,
  `ConfirmationCount`.
- `Normalize` отбрасывает неизвестные/битые ключи, удаляет дубликаты, сортирует отключённые и
  закреплённые команды, сохраняет порядок недавних, клампит счётчики и чинит `LastCommandKey`.
- `FromJson` отвергает пустой, повреждённый JSON и чужую версию схемы; `TryFromJson` возвращает
  `false` без исключения.
- Секретов в состоянии и журнале аудита нет. Токен администратора остаётся в
  `SandboxServerPolicy` и в JSON команд не попадает.

---

## 7. Связь с песочницей, чатом и сохранением

| Система | Связь в Phase 0 |
|---|---|
| `src/Core/Sandbox` | Роли, права, функции, правила, политика и `SandboxAuditDraft` используются как есть; файлы песочницы не менялись. |
| `src/Core/Interaction` | Формат команд и ролей совместим: `/give`, `/spawn`, `/tp` остаются в старом каталоге; новый каталог не меняет `NpcInteractionCommands.cs`. |
| `src/Core/Chat` | Команды можно распознавать до `ChatCommands`/`ChatActivityController`; формат аргументов и русские алиасы совместимы, файлы чата не менялись. |
| Сохранение | `CommandCatalogState` — отдельная аддитивная секция будущего `SaveGame`; схема 1, без изменения `SaveGame.cs`. |
| Снимок/golden | Не менялись: команды не отправляют `IGameCommand` и не влияют на `SimulationSnapshot`. |
| UI/сеть | Не менялись: каталог и решения — данные для будущей консоли/панели/чата. |

`CommandSandboxBridge.CreateAuditDraft(invocation)` заполняет `SandboxAuditDraft`:
игровое время, роль, операция, актор, разрешено/отклонено, причина, детали, мировой сид,
сессия, функция и код комнаты. Это позволяет писать команды в существующий
`SandboxAuditLog` без дублирования формата.

---

## 8. Примеры API

```csharp
using DarkSpace.Core.Commands;
using DarkSpace.Core.Sandbox;

var service = new CommandService();
CommandContext context = CommandContext.SinglePlayer(
    worldSeed: 12345UL,
    second: 500L,
    sandbox: true,
    confirmed: true,
    rules: SandboxRules.CreateDefault());

CommandInvocation money = service.Evaluate("/money 50000", context);
// money.Allowed == true, money.EffectiveRole == Host

CommandInvocation confirm = service.Evaluate(
    "/setRelationship 500",
    CommandContext.SinglePlayer(worldSeed: 12345UL, second: 600L, confirmed: false));
// confirm.NeedsConfirmation == true, причина ConfirmationRequired

SandboxAuditDraft draft = money.ToSandboxAuditDraft();
string stateJson = CommandCatalogState.ToJson(service.Catalog);
string help = CommandCatalog.FormatHelp(CommandCategory.Travel);
```

```csharp
CommandParseResult parse = CommandParser.Parse("/flyto star \"Солнце\"");
if (parse.IsValid)
{
    string target = parse.GetArgument("target")!.Normalized; // "star"
    string name = parse.GetArgument("name")!.Raw;             // "Солнце"
}
```

---

## 9. Проверки

| Проверка | Результат |
|---|---|
| `dotnet build DarkSpace.sln -v q` | 0 предупреждений / 0 ошибок |
| `dotnet test tests/UnitTests/UnitTests.csproj` | зелёные, включая 60 новых `Command*` |
| `dotnet test tests/IntegrationTests/IntegrationTests.csproj` | зелёные |
| Запрещённые API в `src/Core/Commands/**` | отдельный тест, нарушений нет |
| Golden/digest/`SimulationSnapshot` | не менялись |

Покрытие новых тестов:

- `CommandParserTests` — кавычки, экранирование, типы, диапазоны, значения по умолчанию,
  русские алиасы, `flyto star`, ошибки и подсказки;
- `CommandCatalogTests` — уникальность, категории, роли, флаги безопасности, права,
  `SandboxOperation`, автодополнение и справка;
- `CommandEvaluatorTests` — сингл/сервер, роли, права, функции песочницы, подтверждения,
  отключённые команды, аудит и `SandboxAuditDraft`;
- `CommandCatalogStateTests` — счётчики, отключение/закрепление, недавние команды, JSON schema 1,
  битые данные, клампы и детерминизм;
- `CommandForbiddenTests` — отсутствие недетерминированных и запрещённых API.

---

## 10. Что НЕ входит в Phase 0

1. **Выполнение команд**: нет вызовов `WorldSimulation`, `IGameCommand`, магазинов, инвентаря,
   A-Life, событий и телепорта. `Allow` — только разрешение.
2. **UI/консоль/чат-интеграция**: нет окна, горячих клавиш, истории ввода и панели; данные готовы.
3. **Сеть**: команды не отправляются по сети и не меняют протокол; серверная политика только
   читается.
4. **Снимок/golden/сейв**: `CommandCatalogState` не подключён к `SaveGame`; снимок не менялся.
5. **Достижения/рейтинги**: флаги `NoAchievements`/`SandboxOnly` — контракт, а не автоматическая
   изоляция; существующие системы должны начать их спрашивать при интеграции.
6. **Скрытые пасхалки и секретные комбинации**: в эту фазу не входят; каталог описывает только
   явные читы/отладку.
7. **Баланс**: числа (радиусы, лимиты, длительности) — стартовые и проверяются в реальной петле.

---

## 11. План интеграции

1. **Чат/консоль:** распознавать `/`-команды новым `CommandParser` до `ChatCommands`, показывать
   `CommandDecision.Message`, подсказки и автодополнение; при `NeedsConfirm` просить повтор.
2. **Песочница:** на `Allow` строить `SandboxAuditDraft` и писать в `SandboxAuditLog`; для
   поддерживаемых команд создавать `SandboxGrant`/`SandboxSpawn`/`SandboxTeleport` и применять
   через `SandboxSystem`.
3. **Симуляция:** команды, меняющие мир, становятся отдельными `IGameCommand` с теми же правами
   и аудитом; golden и снимок ревьюятся вручную.
4. **UI:** панель читов по категориям, индикатор роли, подтверждение, список отключённых команд,
   закреплённые и недавние команды из `CommandCatalogState`.
5. **Сохранение:** добавить `CommandCatalogState` аддитивной секцией `SaveGame` со схемой 1 и
   миграцией; песочные сейвы не смешивать с обычными.
6. **Сеть:** хост-авторитетная проверка и рассылка разрешённых команд; клиент не выполняет
   команды самовольно.

---

## 12. Риски и ограничения

1. **Каталог — не гарантия баланса.** Числа и список целей стартовые; после интеграции их нужно
   проверить в реальной игре и, возможно, сузить.
2. **Дублирование проверок.** `CommandService` проверяет роль и песочницу; при подключении к
   `SandboxSystem` нельзя дублировать формулы/лимиты — источником истины остаётся песочница.
3. **Состояние каталога глобально.** `CommandCatalogState` хранит отключённые/закреплённые
   команды без привязки к профилю; при мультипрофильности понадобится ключ профиля.
4. **Локализация.** Сейчас локализованы алиасы и сообщения; полноценные строки UI/описания на
   английском — отдельная задача.
5. **Аудит в памяти.** `CommandAuditLog` не пишется на диск; для серверного аудита нужен
   защищённый журнал (следующая фаза).
6. **Опасные команды.** `planet`, `clearPlanet`, `testTravel` и `forceAutoSave` требуют
   подтверждения и роли разработчика; при интеграции нельзя ослаблять эти проверки.
7. **Секреты.** Токен администратора не попадает в JSON команд, но серверный конфиг всё равно
   должен ограничивать доступ к файлу.