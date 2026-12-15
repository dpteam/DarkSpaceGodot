# Dark Space — UI станционного хаба: NPC, диалоги и доска контрактов (PS1, 640×480)

**Дата:** 2026-12-15
**Статус:** реализовано в `src/UI/Gameplay/Hub/**` (новые файлы, существующие файлы не изменялись). `src/Core/**`, `tests/**`, `src/Gameplay/**`, `MainMenu`/`SystemFlightView`, `Guide`, экспортные файлы — не трогались (зоны других агентов).
**Основание:** OWNER TASK #6 (свободный хаб станции: NPC, диалоги, взятие контрактов, «в целом улучшить игру на станциях»), `SCENARIO.md` (§3 «Вселенское Православие», §2 «Архитектор», §4 фракции, §5 расы), `docs/gameplay-m0-implementation.md`, `docs/gameplay-m0-ui.md`, `docs/friendslop-runs-roles-loop.md`, `docs/station-intro-plan.md`.
**Контракт с миром E1 (`src/Gameplay/Station/StationHubView.cs`):** id интерактивных точек `npc:clerk`, `npc:monk`, `npc:confessor`, `npc:bartender`, `npc:engineer`, `npc:passenger`, `mission_terminal`, `refuel_kiosk`, `boarding_gate`; события `NpcInteracted(npcId, displayName)`, `MissionTerminalActivated`, `RefuelKioskActivated`, `BoardingRequested`, `Interacted(id)`; блокировка ввода — `hub.SetInputBlocked(true/false)`.

---

## 1. Файлы

| Файл | Назначение |
|---|---|
| `src/UI/Gameplay/Hub/StationNpcCatalog.cs` (новый) | Чистый C# без Godot: детерминированный каталог NPC станции (7 ролей), имена/должности/виды/«штуки»/акценты/процедурные портреты/приветствия/бытовые реплики + диалоговые деревья (4–6 узлов, 2–3 реплики в узле, 1–4 выбора, ветки/назад/уйти). `StationNpcRole`, `StationNpcSpecies`, `StationNpcAction`, `NpcPortrait`, `StationDialogueChoice`, `StationDialogueNode`, `StationNpc`, `StationNpcCatalog`. |
| `src/UI/Gameplay/Hub/StationHubUiTheme.cs` (новый) | Палитра и хелперы PS1-стиля хаба (совместима с `RunUiFormat`): цвета, `ToColor(0xRRGGBB)`, `FitSingleLine`/`FitMultiline`, форматирование чисел/времени, `OfferShortTitle`, `PlanetTypePhrase`, `FactionName`, `ActionColor`. |
| `src/UI/Gameplay/Hub/StationDialoguePanel.cs` (новый) | Модальная панель диалога (640×480): затемнение, нижняя рамка 604×258 в акцентном цвете NPC, процедурный пиксельный портрет 16×16 (68×68 px, без текстур), имя/должность/вид/«штука», строка статуса, печатающийся текст (3 строки), 4 строки выбора, подсказка. Ввод: `W/S`/`↑/↓`, `Enter/Space/E`, `1–4`, `Esc`, мышь. События `Closed`, `ChoiceSelected(id)`, `ChoiceActivated(id, action)`. |
| `src/UI/Gameplay/Hub/StationMissionBoardPanel.cs` (новый) | Автономная доска контрактов (640×480, 604×460): до 3 карточек (тип, название без дубля префикса, цель+тип планеты, награда, репутация, обязанность/срок/кол-во груза/«в трюме N», строка описания), брифинг с полным `Summary` и фракцией, баннер активного контракта или «ПРИНЯТО К ОФОРМЛЕНИЮ» (pending), строка уведомления, подсказки. События `OfferAccepted(MissionOffer)`, `Closed`. |
| `src/UI/Gameplay/Hub/StationHubHud.cs` (новый, опциональный) | Лёгкий HUD хаба (640×480): верхняя строка станции + правый статус, блок «ЦЕЛЬ» (до 2 строк) + бейдж «АКТИВЕН/КОНТРАКТ», нижняя подсказка управления. `MouseFilter = Ignore`, ввод не перехватывает, с промптом E1 не конфликтует. |
| `docs/station-hub-npc-ui.md` (новый) | Этот документ. |

Временный стенд `zz_hubE2_Harness.cs/.tscn` (в корне, вне репозитория после проверки удалён) использовал `gl_compatibility`/ANGLE, окно 1280×960, Movie Maker 30 fps.

---

## 2. Каталог NPC (`StationNpcCatalog`)

### 2.1. Публичный API

```csharp
namespace DarkSpace.UI.Gameplay.Hub;

public sealed class StationNpcCatalog
{
    public const string ClerkId = "clerk";          // контрактное окно / доска
    public const string MonkId = "monk";            // монах-бухгалтер, «Приём грехов»
    public const string BartenderId = "bartender";  // столовая, слухи и подсказки
    public const string EngineerId = "engineer";    // док: топливо, заправка, «Каскадёр»
    public const string PassengerId = "passenger";  // пассажир с чемоданом
    public const string TravelerAliasId = "traveler"; // алиас passenger
    public const string PreacherId = "preacher";    // проповедник / отец-настоятель
    public const string ConfessorAliasId = "confessor"; // алиас preacher (id мира E1)
    public const string StationAiId = "station_ai"; // терминал-распорядитель
    public static IReadOnlyList<string> StableIds { get; } // 7 id в порядке генерации
    public const int MaxNodeLines = 3; public const int MaxChoices = 4;
    public const int MaxLineLength = 74; public const int MaxChoiceTextLength = 42;

    public static StationNpcCatalog Generate(
        ulong worldSeed, string? stationName, PlanetType planetType,
        int systemIndex = 0, int runIndex = 0);          // бросает ArgumentOutOfRangeException при отрицательных индексах
    public StationNpc? Find(string? id);                 // + алиасы traveler, confessor; null/пусто → null
    public bool Contains(string? id);
    public static string SpeciesLabelFor(StationNpcSpecies species);   // «человек», «рептилоид», …
    public static string PlanetTypePhrase(PlanetType type);            // «пустынная планета», «газовый гигант», …
    public IReadOnlyList<string> Validate();             // проверка целостности контента (см. §2.4)

    public ulong Seed { get; } public string StationName { get; } public PlanetType PlanetType { get; }
    public int SystemIndex { get; } public int RunIndex { get; }
    public IReadOnlyList<StationNpc> Npcs { get; }
}
```

`StationNpc`: `Id`, `Role`, `DisplayName`, `RoleTitle`, `Species`, `SpeciesLabel`, `Shtuka`, `AccentRgb` (0xRRGGBB), `Portrait` (`NpcPortrait`: `Species`, `HeadShape` 0..2, `Eyes` 0..3, `Mouth` 0..3, `Headgear` 0..5, `SkinRgb`, `HairRgb`, `AccentRgb`, `EyeRgb`), `Greeting`, `SmallTalk` (2 реплики), `RootNodeId` (`"root"`), `Nodes`, `Root`, `FindNode(nodeId)`.

`StationDialogueNode`: `Id`, `Lines` (1–3 строки), `Choices` (1–4 `StationDialogueChoice`: `Id`, `Text`, `NextNodeId`, `Action`).
`StationNpcAction`: `None`, `Close`, `OpenMissionBoard`, `MonkBlessing`.

**Детерминизм.** Сид каталога: `SeedHelper.Combine(worldSeed, FromString("station-npc-catalog"), FromString(stationName ?? ""), (ulong)(int)planetType, (ulong)(uint)systemIndex, (ulong)(uint)runIndex)`; на каждую роль — `SeedHelper.Combine(seed, FromString("station-npc-role"), i)` → `DeterministicRandom`. Никаких `System.Random`, `DateTime`, `CurrentCulture`: все строки — инвариантные, числа в тексте (`15:00`, `2500`) — из констант `WorldSimulation.RunTimeLimitSeconds`/`RunQuotaCredits` через `CultureInfo.InvariantCulture`. Пустое/`null` имя станции → «ТИХАЯ ПРИСТАНЬ». Одинаковые аргументы → идентичные данные; разные сид/система/смена → другие имена, штуки, приветствия, слухи бармена (2 из 12 без повторов), портреты.

### 2.2. NPC: id, роли, содержание

| id (E1 `NpcId`) | Роль / должность | Вид (по сиду) | Акцент | Узлы диалога | Ключевые выборы (`Action`) |
|---|---|---|---|---|---|
| `clerk` | Клерк контрактного окна / дежурный по доске | человек, киборг, насекомоид | cyan `#00E5E5`/`#4DD0E1`/`#80DEEA` | `root` → `contracts`, `targets`, `rules` | `clerk.open_board` (`OpenMissionBoard`), `clerk.contracts`, `clerk.targets`, `clerk.rules`, `clerk.back`, `clerk.leave` (`Close`) |
| `monk` | Монах-бухгалтер · Приём грехов | человек, киборг | violet `#B388FF`/`#CE93D8`/`#FFD166` | `root` → `confess` → `offline`; `absolution` → `absolved`; `lore` | `monk.confess`, `monk.confess.log`, `monk.absolution`, `monk.blessing.accept` (`MonkBlessing`), `monk.lore`, `monk.back`, `monk.leave` (`Close`) |
| `bartender` | Бармен-кастелян / содержатель столовой | человек, рептилоид, насекомоид, киборг | orange `#FF9A3D`/`#FFB347`/`#FF7F50` | `root` → `rumors`, `drink` → `kompot` ↔ `tea`, `lore` | `bartender.rumors` (2 детерминированных слуха), `bartender.drink`, `bartender.drink.kompot`, `bartender.drink.tea`, `bartender.lore`, `bartender.back`, `bartender.leave` (`Close`) |
| `engineer` | Механик-заправщик / инженер дока | киборг, человек, насекомоид | green `#7DFF5A`/`#8BC34A`/`#00E676` | `root` → `fuel`, `ship` → `gas` | `engineer.fuel`, `engineer.ship`, `engineer.gas`, `engineer.back`, `engineer.leave` (`Close`) |
| `passenger` (алиас `traveler`) | Пассажир, ожидающий рейс / вечный ожидающий | человек, рептилоид, энергосущность | teal `#2EC4B6`/`#4DB6AC`/`#80CBC4` | `root` → `complain`, `rumor`, `advice` | `passenger.complain`, `passenger.rumor`, `passenger.advice`, `passenger.back`, `passenger.leave` (`Close`) |
| `preacher` (алиас `confessor`) | Уличный проповедник / отец-настоятель Вселенского Православия | человек, рептилоид, энергосущность | gold `#FFD166`/`#FFC857`/`#E6B800` | `root` → `dogma`, `manual`, `tithe` | `preacher.dogma`, `preacher.manual`, `preacher.tithe`, `preacher.back`, `preacher.leave` (`Close`) |
| `station_ai` | Станционный распорядитель · голосовой терминал | киборг, энергосущность | blue `#4DA3FF`/`#64B5F6`/`#9FA8DA` | `root` → `status`, `rules`, `rumor` | `station_ai.status`, `station_ai.rules`, `station_ai.rumor`, `station_ai.back`, `station_ai.leave` (`Close`) |

Имена (по 7–8 на роль) и «штуки» (по 4 на роль) выбираются сидом; в приветствия подставляются `{station}` и `{planet}` (фраза типа планеты). Примеры (сид `0x51A7`, станция `Pyraelmekyzel-Thaeael`, токсичная планета): `clerk` — «Зинаида Квитанция» / «Варвара Пятнологих»; `monk` — «Мать Амортизация»; `bartender` — «Гектор Кубик»; `engineer` — «Мастер Гайка»; `passenger` — «Марк Наскале»; `preacher` — «Проповедник Терминал»; `station_ai` — «Распорядитель «УСТАВ-12»».

### 2.3. Примеры веток и лор-голос

- **`clerk`** — «На доске три предложения: доставка, разведка и снабжение. В работу берётся ровно одно. Архитектор не одобряет многозадачность.» → `contracts`: «Доставка: груз виртуальный, ответственность реальная. Сел — и назад.» / «Разведка: три секунды в зоне сканирования. Планета сама всё расскажет.» / «Снабжение: купи товар на рынке (M) и отгрузи его на планету.» → `clerk.open_board` (`OpenMissionBoard`). `rules`: «Один активный контракт. Сдать или расторгнуть можно только на станции.» / «Расторг — репутация минус три. Просрочка — минус пять. Бэкап не поможет.» / «Смена — 15:00, квота — 2500 кр. Сдал контракт — вернись на станцию (G).» `targets`: «Газовый гигант — не склад. На него — только разведка, без посадки.»
- **`monk`** — `root`: «Стойка «Приём грехов». Исповедь — в двух экземплярах, заверенная. Я не сужу. Я провожу сверку и подшиваю дело в архив.» → `confess`: «Топливо на молитве? Посадка на газовый гигант? Просроченный контракт? Сходка без благословения?» → `offline`: «Пиши грехи в лог и удаляй. Считается, что Архитектор видит diff. Я тоже не читаю. Я только храню копии.» → `monk.blessing.accept` (`MonkBlessing`) → `absolved`: «Печать поставлена: «БЭКАП ДУШИ СДЕЛАН. ЖДИТЕ ВОССТАНОВЛЕНИЯ». Баланс не изменился. Благодать — категория моральная, а не кредитная.» Ветка `absolution`: «Отпущение бесплатно: баланс не трогаю, благодать в кредитах не меряю.» `lore`: «Архитектор создал всё и ушёл в бессрочный отпуск. Тикет не рассмотрен.» / «Читать Технические Мануалы — ересь. Не читать — тоже, но дешевле.» / «Инопланетяне молятся тому же богу. Называют его Планировщик Ресурсов.»
- **`bartender`** — `rumors`: «Слухи сегодня такие:» + 2 из пула 12: «Заправка — клавиша R на станции: полный бак, два кредита за единицу.», ««Каскадёр» садится сам, но трижды спрашивает, точно ли ты хочешь (F).», «Автонавигация ведёт до орбиты, а стыковку (G) жмёшь своей рукой.», «Сходка у друзей — дело добровольное. Делить добычу — дело невозможное.», «Просрочишь контракт — минус пять репутации. Бэкап совести не помогает.», «Газовый гигант — не планета для посадки, а планета для размышлений.», «Рынок (M) покупает дешевле, чем продаёт. Архитектор зовёт это кармой.», «В третьем шлюзе течёт кран. Монах говорит, это епитимья за простой.», «Кто-то видел «Каскадёра» в суперкруизе (X). Летел мимо, но красиво.», «Совет бармена: три снабжения подряд — и квота почти твоя.», «Смена идёт пятнадцать минут. Кто не смотрит на таймер, платит дважды.», «У Архитектора отпуск. Тикет до сих пор в статусе «открыт».» `drink` → `kompot`: «На вкус как тишина между галактиками. Двадцать лет выдержки в вакууме. Кредиты не списываю: за счёт заведения. Заплатишь репутацией.» / `tea`: «Тёплый. Медитация в кружке: сидишь в тишине и на что-то надеешься. Второй глоток — как молитва. Третий — как незакрытый тикет.»
- **`engineer`** — `fuel`: «Бак — 50 единиц. Заправка — R на станции: два кредита за единицу.» / «Цена — ceil((50 − остаток) × 2). Округление вверх, как и все обещания.» / «Вне станции R не сработает: сначала стыковка (G), потом топливо.» `ship`: ««Каскадёр» — народное имя автопосадки: заходит сам, но спросит трижды.» / «Автонавигация ведёт до орбиты. Стыковку (G) и посадку (F) жми сам.» / «Суперкруиз — X, до 1 AU/с. Газовый гигант — не аэродром, а крематорий.» `gas`: «На газовый гигант не садятся. Только разведка с орбиты, без посадки.»
- **`passenger`** — `complain`: «Кредитов нет, рейса нет, чемодан потеряли ещё до Разрыва. Говорят, Архитектор сделал бэкап моей души. Восстановит — и полетел бы. А вы садитесь на планету за восемь секунд.» `rumor`: «В соседнем доке «сходка»: четверо на одном корабле, один штурвал. Пока не поделили добычу — почти друзья. Потом — почти враги.» `advice`: «Спасибо. Мне бы только до шлюза доползти, а там уж как-нибудь.»
- **`preacher`** — `dogma`: «Архитектор создал всё и ушёл в бессрочный отпуск. Тикет не рассмотрен.» / «Смерть — плановое завершение сессии. Бэкап души сделан. Когда — секрет.» / «Калибровка Души — просто сидеть в тишине. Лучше не в скафандре.» `manual`: «Мануалы написаны на древнем языке. Никто не понимает. Зато свято. Орден Хранителей бережёт их от чтения. Знание — грех на максималках. Причастие Данными: загрузил больше файлов — стал святее. Их не читают.» `tithe`: «Десятина — дело добровольное. Просто все добровольно её и платят.»
- **`station_ai`** — `status`: «Шлюзы: три. Открыт один. Остальные открыты для отчётности. Док свободен. Рынок работает. Бар работает по документам. Смена пилота — 15:00, квота — 2500 кр. Удачи, единица учёта.» `rules`: «Не бегать. Не садиться на газовые гиганты. Десятину не обсуждать. Не парковать корабль в баре. Не кормить дрон. Мануалы вслух не читать.» `rumor`: «В доках «сходка»: пилоты делят один борт. Соцэксперимент одобрен.»

Портреты процедурные: 16×16 «пикселей» по 4 px, голова (3 формы), волосы/надбровья, глаза (2 / визор / 3 / прищур), рот (линия / ухмылка / борода / жвалы), головной убор (капюшон с золотой каймой, каска с лампой, антенна, шапка с помпоном, нимб), плечи в цвете роли, скан-линии. Вид NPC влияет на кожу/детали (рептилоид — чешуйки, насекомоид — усики и 3 глаза, киборг — визор и пластина, энергосущность — ядро и свечение).

### 2.4. `Validate()`

Проверяет: 7 NPC в порядке `StableIds`; непустые имя/должность/штука/приветствие/акцент; `Portrait.AccentRgb == AccentRgb`; есть бытовые реплики; ≥3 узлов и ≥8 реплик; префикс id выбора = id роли; уникальность id выборов в узле; ≤74 символов в реплике; ≤42 в подписи выбора; 1–3 реплики и 1–4 выбора; переходы ведут в существующие узлы и не зациклены сами на себя; из каждого узла достижим выход (`Action == Close`). На сидах `0, 1, 42, 0xDEADBEEFCAFE` и типах планет `Desert/GasGiant/Oceanic` — **0 ошибок**.

---

## 3. Панель диалога (`StationDialoguePanel : Control`)

```csharp
public event Action? Closed;
public event Action<string>? ChoiceSelected;                       // id выбранного варианта
public event Action<string, StationNpcAction>? ChoiceActivated;    // id + смысловое действие (OpenMissionBoard / MonkBlessing / Close)
public bool IsOpen { get; } public StationNpc? CurrentNpc { get; } public StationDialogueNode? CurrentNode { get; }
public string CurrentNodeId { get; } public int SelectedChoice { get; } public bool IsTextFullyRevealed { get; }
public string StatusLine { get; set; }      // необязательная строка справа вверху («Кредиты: 1000 · Топливо 49.5 / 50.0»)

public void Open(StationNpc? npc, Action? onClosed = null);  // null/без узлов → Close(); повторный Open заменяет диалог без Closed
public void Close();                                         // скрывает, освобождает ссылки, ровно один раз: Closed + onClosed
public void SelectChoice(int index); public void SelectNext(); public void SelectPrevious();
public void Advance();      // докрутить текст; если докручен — подтвердить выбор
public void RevealAll();    // докрутить текст без подтверждения
public void HandleKey(Key key);
```

**Раскладка 640×480.** Затемнение `(0,0,0,0.64)`; рамка `x=18, y=208, w=604, h=258`, фон `PanelBg`, внешняя рамка 2 px цветом акцента NPC, внутренняя циановая 1 px; портрет 68×68 в `(30,216)` с двойной акцентной рамкой; имя (15 px, акцент+светлый), `Должность · вид` (11 px, cyan), «штука» (10 px, dim), `StatusLine` справа (10 px, cyan); разделитель `y=286`; текст (12 px, 3 строки, базовые линии 306/321/336); четыре строки выбора 18 px с шагом 19 px (`y=375..450`), выбранная — `Highlight` + акцентная рамка + полоса 3 px + `▸ N.`; подвал `y=458`: «W/S или ↑/↓ — выбор · Enter/Space/E — далее · 1–4 — пункт · Esc — закрыть».

**Ввод и поведение.**
- `Enter/Space/E` (и `KP Enter`) — если текст печатается, докручивает; иначе активирует выбранный пункт. `1–4` (и `KP 1–4`) — выбрать пункт; если текст не докручен, сначала докручивает (повторное нажатие активирует). `W/S`, `↑/↓` — выбор по кругу (работает и во время печати). `Esc` — `Close()`.
- Мышь: движение над строкой выбора переключает выбор (когда текст докручен); ЛКМ — первый клик докручивает текст, клик по строке активирует её.
- Активация: `ChoiceSelected(id)` → `ChoiceActivated(id, action)` (если действие не `None`) → переход на `NextNodeId` либо `Close()`. Если обработчик сам закрыл панель/открыл другой диалог, панель не трогает новое состояние (защита генерацией).
- Печать: 75 символов/с, шаг `_Process`; после докрутки текст фиксируется в 3 строки через `FitMultiline` (многоточие, если не влезло).
- Пока открыта, `_Input` забирает события клавиатуры/мыши и вызывает `Viewport.SetInputAsHandled()`; в кадре открытия события игнорируются (эхо `E`/клика не докручивает текст и не выбирает пункт). Закрытая панель ничего не обрабатывает и не рисует.
- `MouseFilter = Stop`, якорь FullRect; шрифт — `ThemeDB.FallbackFont`; внешних текстур/шрифтов нет.

**Смысловые действия (`StationNpcAction`) для интегратора:**
- `OpenMissionBoard` (`clerk.open_board` / `clerk.*` варианты «Открыть доску») — открыть `StationMissionBoardPanel` (в стенде: закрыть диалог и вызвать `board.Open(...)` с доской из снимка).
- `MonkBlessing` (`monk.blessing.accept`) — косметическая печать «Бэкап души сделан»: показать в `StatusLine`/HUD/строке станции; **баланс, кредиты и репутация не меняются** (можно хранить флаг на сессию; повторная печать безвредна).
- `Close` (`*.leave`) — закрыть диалог (перехода нет).

---

## 4. Доска контрактов (`StationMissionBoardPanel : Control`)

```csharp
public event Action<MissionOffer>? OfferAccepted;   // выбранный контракт (OfferIndex — абсолютный!)
public event Action? Closed;

public void Open(
    IReadOnlyList<MissionOffer>? offers,      // первые 3; null/пусто → «Доска пуста»
    MissionState? activeMission = null,        // активный контракт (блокирует принятие)
    double credits = 0.0, double fuel = 0.0,
    string? runInfo = null,                    // «СМЕНА 1 · КВОТА 0 / 2500 кр · ДО КОНЦА СМЕНЫ 14:31»
    string? stationName = null,                // заголовок
    string? notice = null,                     // стартовая строка уведомления
    StarSystemModel? model = null,             // тип целевой планеты на карточках (иначе «планета»)
    double simTime = 0.0,                      // остаток срока активного контракта
    double? maxFuel = null,                    // по умолчанию ShipPhysicsProfile.Default.FuelMass
    IReadOnlyDictionary<int, int>? tradeCargo = null); // «в трюме N» для «Снабжения»
public void Close();
public void SetNotice(string? text, bool warning = false);
public void Select(int index); public void SelectNext(); public void SelectPrevious();
public bool Confirm();      // принимает выбранное; false + причина в Notice, если нельзя
public void HandleKey(Key key);

public bool IsOpen { get; } public int SelectedIndex { get; } public int VisibleOfferCount { get; }
public MissionOffer? SelectedOffer { get; } public MissionState? ActiveMission { get; }
public MissionOffer? PendingOffer { get; } public MissionOffer? LastAcceptedOffer { get; }
public double Credits { get; } public double Fuel { get; } public double MaxFuel { get; }
public string RunInfo { get; } public string StationName { get; } public string Notice { get; }
public bool CanAccept { get; } // открыта && есть предложения && нет активного && нет pending
```

**Раскладка 640×480.** Затемнение; панель `x=18, y=10, w=604, h=460` (рамка как у полётной доски: зелёная 2 px + циановая 1 px + внутренняя `DimBorder`). Заголовок «ДОСКА КОНТРАКТОВ · СТАНЦИЯ «…»» (15 px), строка «[RunInfo ·] КРЕДИТЫ N кр · ТОПЛИВО X / Y» (11 px, cyan), разделитель `y=62`.

- **Баннер (если есть активный или pending, `y=68..126`, 58 px):**
  - активный: жёлтая рамка/полоса, `АКТИВЕН · ТИП · короткое название`, справа `Срок мм:сс` (жёлтый при ≤30 с), строка `Статус: <…> · Цель: … · N кр` (или «готово к сдаче»), подсказка «Новые контракты — после закрытия текущего · Esc/L — закрыть»;
  - pending (принят в этой сессии доски): зелёная рамка, `ПРИНЯТО К ОФОРМЛЕНИЮ · ТИП · короткое название`, справа `№ OfferIndex`, строка цели/награды/репутации, «Контракт выбран. Закройте доску (Esc) и следуйте к кораблю.»
- **Карточки:** без баннера — 3 × 74 px (`y=68,146,224`), с баннером — 3 × 66 px (`y=130,200,270`), скруглённых отступов нет, ширина 576 px. Строки карточки: `▸ ТИП · короткое название` (12 px) + награда `N кр` справа; `Цель: <планета> (<фраза типа>)` + `Реп. +N`; обязанность: доставка — «Доставить: N ед. «Товар» · срок мм:сс», разведка — «Сканирование: H с у планеты · срок мм:сс», снабжение — «Купить: N ед. «Товар» · в трюме M · срок мм:сс»; четвёртая строка — начало `Summary` (1 строка с многоточием). Выбранная — `Highlight`, зелёная рамка 1.5 px, полоса 3 px, зелёный заголовок.
- **Брифинг** (под карточками до `y=428`): `БРИФИНГ · <Title>`, полный `Summary` (11 px, многострочно с обрезкой по высоте), нижняя строка `Награда: N кр · Репутация: +R (<фракция>) · Срок: мм:сс · Заказ №OfferIndex`.
- **Строка уведомления** (`y=444`): `▸ <Notice>` (cyan или жёлтый при `warning`); **подсказки** (`y=460`): «W/S или ↑/↓ — выбор · Enter/Space — принять · Esc/L — закрыть» (или «Доска пуста · Esc/L — закрыть»).
- Пустая доска: «Доска пуста: новых контрактов нет. / Загляните позже или начните новую смену.», брифинг «Брифингов нет: доска пуста.», `Confirm()` → `false`, уведомление «Доска пуста: принимать нечего.»

**Ввод и принятие.** `W/S`/`↑/↓` — выбор по кругу; `Enter`/`KP Enter`/`Space` — `Confirm()`; `Esc`/`L` — `Close()`; мышь — наведение выбирает карточку, клик по невыбранной выбирает, клик по выбранной принимает; в кадре открытия события игнорируются. `Confirm()` при активном контракте → `false` + Notice «Контракт уже активен — сначала сдайте или расторгните текущий.»; при pending → `false` + «Контракт уже выбран. Закройте доску и следуйте к кораблю.»; успех → `PendingOffer = offer`, `LastAcceptedOffer = offer`, `OfferAccepted(offer)` один раз (повторное нажатие блокируется). Если обработчик в `OfferAccepted` закрыл/переоткрыл панель — панель не перетирает его состояние (проверка `IsOpen` и `ReferenceEquals(PendingOffer, offer)`).

> **Важно:** `OfferAccepted` отдаёт `MissionOffer`; в `AcceptMissionCommand` передаётся **`offer.OfferIndex`** (абсолютный индекс с доски), а не индекс слота 0..2. Панель сама ничего не отправляет и снимок не мутирует — это делает интегратор после ответа ядра.

---

## 5. HUD хаба (`StationHubHud : Control`, опционально)

```csharp
public void Configure(string stationName, string objective, string? controlsHint = null,
    MissionState? activeMission = null, MissionOffer? pendingOffer = null, string? statusLine = null);
public void SetObjective(string? objective); public void SetContract(MissionState? activeMission, MissionOffer? pendingOffer);
public void SetStatusLine(string? statusLine); public void SetHudVisible(bool visible);
public bool HudVisible { get; } public string StationName { get; } public string Objective { get; }
```

Раскладка: верхняя полоса 26 px — «СТАНЦИЯ «…»» слева (12 px, зелёный), справа строка статуса (10 px, cyan), нижняя линия зелёная 1.5 px; блок «ЦЕЛЬ» справа `x=400, y=34, w=232` (заголовок 9 px dim, цель 11 px до 2 строк, при контракте — нижняя строка «АКТИВЕН: …» жёлтым или «КОНТРАКТ: … · №N» зелёным; высота растёт по числу строк цели); нижняя полоса 22 px с подсказкой управления (10 px, dim). `MouseFilter = Ignore` — хаб и промпт E1 не блокируются. Строки задаёт интегратор (например: «Подойдите к терминалу контрактов» → «Контракт принят. Найдите шлюз и садитесь в корабль»).

---

## 6. Интеграция (сниппет для UI-агента)

Все три панели кладутся на `CanvasLayer` (например, слой 20 — выше 3D и HUD мира E1, ниже `WarpOverlay 90` и `Ps1Overlay 100`), якорятся на FullRect (640×480 stretch проекта). `StationHubView` уже имеет `SetInputBlocked(bool)`, `IsInputBlocked`, `Begin(...)`, `Cancel()`, `RequestBoardShip()`/`PlayLaunchSequence()`.

```csharp
using DarkSpace.Core.Data;
using DarkSpace.Core.Simulation.Missions;
using DarkSpace.Core.Systems.Orbital;
using DarkSpace.Gameplay.Station;
using DarkSpace.UI.Gameplay.Hub;

// Поля интегратора (UI-агент):
StationHubView _hub;
StationNpcCatalog _npcCatalog;
StationDialoguePanel _dialogue;
StationMissionBoardPanel _board;
StationHubHud _hubHud;
StarSystemModel _model;              // текущая система (как в SystemFlightView)
int _galaxyIndex, _systemIndex, _runIndex = 0;
int _offerCursor;                    // из снимка/ядра: cursor для MissionGenerator.GenerateOffers
MissionState? _activeMission;        // snapshot.Mission
int _acceptedOfferIndex = -1;        // сохранить для AcceptMissionCommand при старте полёта
bool _monkBlessed;

void SetupHubUi(CanvasLayer layer, StationHubView hub, StarSystemModel model, PlanetType hostPlanet)
{
    _hub = hub; _model = model;
    _npcCatalog = StationNpcCatalog.Generate(hub.WorldSeed, hub.StationName, hostPlanet, _systemIndex, _runIndex);

    _hubHud = new StationHubHud();
    _dialogue = new StationDialoguePanel();
    _board = new StationMissionBoardPanel();
    layer.AddChild(_hubHud); layer.AddChild(_dialogue); layer.AddChild(_board);

    _hubHud.Configure(hub.StationName, "Подойдите к терминалу контрактов или поговорите с NPC",
        StationHubView.ControlsHint, statusLine: "1000 кр · Топливо 49.5 / 50.0");

    hub.NpcInteracted += OnNpcInteracted;                 // (npcId, displayName)
    hub.MissionTerminalActivated += OnMissionTerminal;    // терминал контрактов
    hub.RefuelKioskActivated += OnRefuelKiosk;            // терминал заправки (см. ниже)
    hub.BoardingRequested += OnBoardingRequested;         // шлюз: старт полёта с _acceptedOfferIndex

    _dialogue.Closed += () => { _hub.SetInputBlocked(false); _hubHud.SetHudVisible(true); };
    _dialogue.ChoiceActivated += OnDialogueAction;
    _board.Closed += () => { _hub.SetInputBlocked(false); _hubHud.SetHudVisible(true); };
    _board.OfferAccepted += OnOfferAccepted;
}

void OnNpcInteracted(string npcId, string displayName)
{
    if (_dialogue.IsOpen || _board.IsOpen) return;
    StationNpc? npc = _npcCatalog.Find(npcId);   // понимает id E1: clerk, monk, confessor→preacher, bartender, engineer, passenger, traveler→passenger
    if (npc is null) return;
    _hub.SetInputBlocked(true);
    _hubHud.SetHudVisible(false);
    _dialogue.StatusLine = "Кредиты: 1000 · Топливо 49.5 / 50.0" + (_monkBlessed ? " · Бэкап души сделан" : "");
    _dialogue.Open(npc);
}

void OnDialogueAction(string choiceId, StationNpcAction action)
{
    switch (action)
    {
        case StationNpcAction.OpenMissionBoard:
            _dialogue.Close();          // Closed вернёт ввод/HUD, затем откроем доску
            OpenMissionBoardFromSnapshot();
            break;
        case StationNpcAction.MonkBlessing:
            _monkBlessed = true;        // только косметика; баланс/репутация не меняются
            _hubHud.SetStatusLine("1000 кр · Топливо 49.5 / 50.0" + " · Бэкап души сделан");
            break;
    }
}

void OnMissionTerminal()
{
    if (_dialogue.IsOpen || _board.IsOpen) return;
    OpenMissionBoardFromSnapshot();
}

void OpenMissionBoardFromSnapshot()
{
    // Доска ядра для текущей системы/смены (тот же cursor, что у WorldSimulation).
    IReadOnlyList<MissionOffer> offers = MissionGenerator.GenerateOffers(
        _hub.WorldSeed, _galaxyIndex, _systemIndex, _runIndex, _offerCursor, _model);

    _hub.SetInputBlocked(true);
    _hubHud.SetHudVisible(false);
    _board.Open(
        offers,
        activeMission: _activeMission,
        credits: _credits,
        fuel: _fuel,
        runInfo: $"СМЕНА {_runIndex + 1} · КВОТА {_earned:0} / {_quota:0} кр · ДО КОНЦА СМЕНЫ {FormatTime(_timeRemaining)}",
        stationName: _hub.StationName,
        model: _model,
        simTime: _simTime,
        tradeCargo: _tradeCargo);
}

void OnOfferAccepted(MissionOffer offer)
{
    _acceptedOfferIndex = offer.OfferIndex;    // АБСОЛЮТНЫЙ индекс для AcceptMissionCommand!
    _hubHud.SetContract(_activeMission, offer);
    _hubHud.SetObjective("Контракт выбран — идите в шлюз и садитесь в корабль");
    // Ядро: AcceptMissionCommand(PlayerId, Sequence, _acceptedOfferIndex) при старте полёта / в хабе.
    // Отказ ядра (например, mission-accept-denied) → _board.SetNotice(text, warning: true).
}

void OnRefuelKiosk()
{
    // Терминал заправки E1: либо RefuelCommand из ядра (если снимок доступен в хабе),
    // либо информационная плашка: «Заправка — R на станции: полный бак за ceil((50 − топливо) × 2) кр.»
}

void OnBoardingRequested()
{
    // Старт полёта: передать _acceptedOfferIndex в AcceptMissionCommand / SystemFlightView,
    // затем _hub.PlayLaunchSequence() и переход сцены (WarpOverlay) — существующий поток.
}
```

**Что важно не перепутать:**
- `hub.SetInputBlocked(true)` на всё время `IsOpen` диалога/доски; `Closed` возвращает `false`. Панели сами глотают ввод (`SetInputAsHandled`), но `SetInputBlocked` нужен, чтобы 3D-контроллер E1 не двигал колобка и не показывал промпт.
- `_dialogue.Close()` внутри `ChoiceActivated` безопасен: панель видит смену состояния и не прыгает в следующий узел; `Closed` вызывается один раз.
- `MissionGenerator.GenerateOffers` детерминирован от `(worldSeed, galaxy, system, runIndex, offerCursor, model)`; в хабе `offerCursor` = курсор ядра (0 для новой смены; после принятия ядро сдвигает его на `OfferIndex + 1` и перегенерирует доску — при повторном открытии берите свежий снимок/курсор). `MissionOffer.OfferIndex` с доски хаба совпадает с абсолютным индексом для `AcceptMissionCommand`.
- При активном контракте (`snapshot.Mission != null`) на доске показывается жёлтый баннер и принятие заблокировано; расторжение (`X`) — ответственность полётной доски/`AbandonMissionCommand`, в хабе можно не дублировать.
- `preacher`/`station_ai` в мире E1 сейчас без интерактивных точек (`confessor` в E1 мапится на `preacher` по алиасу); если E1 добавит `npc:preacher`/`npc:station_ai` — `_npcCatalog.Find(id)` уже вернёт нужного NPC.
- Кооп/роли/планеты-поселения: каталог и панели не знают о сети и мире — в коопе каждый клиент строит одинаковый `StationNpcCatalog` из общего `worldSeed` + названия станции + `planetType` (детерминизм гарантирует одинаковые имена/диалоги); для будущих планет-поселений достаточно передать другое `stationName`/`planetType`/`systemIndex`. Реплики про «сходки» уже в `bartender`, `passenger`, `station_ai`, `monk`.

---

## 7. Проверка

### 7.1. Сборка и чистая проверка каталога

| Проверка | Результат |
|---|---|
| `dotnet build DarkSpace.sln -v q` | **0 предупреждений / 0 ошибок** (после того как параллельные агенты стабилизировали `src/Core` и `tests`; в процессе работы сборка решения временно падала из-за чужих незавершённых правок `src/Core/Simulation/WorldSimulation.AutoNav.cs`, `src/Core/Network/GameServer.cs`, `tests/UnitTests/zz_fsB_ProbeTests.cs` и временной папки `zz_audioA_core/` в корне — к моим файлам отношения не имеет). |
| Автономная сборка `src/UI/Gameplay/Hub/*.cs` + `RunUiFormat.cs` против `GodotSharp 4.7.2` и `DarkSpace.Core.dll` | 0 предупреждений / 0 ошибок. |
| Консольная проверка `StationNpcCatalog.Validate()` (сиды `0, 1, 42, 0xDEADBEEFCAFE` × `Desert/GasGiant/Oceanic`, `systemIndex=1, runIndex=2`) | 0 ошибок на всех 12 комбинациях; 7 NPC; 4–6 узлов; все ветки достижимы, выход есть из каждого узла. |
| Детерминизм (тот же сид дважды) | Имена, узлы, слухи и портреты совпадают; разные сиды дают разные имена/слухи (`У Архитектора отпуск…` vs `«Каскадёр» садится сам…`). |
| Алиасы `Find("traveler") → passenger`, `Find("confessor") → preacher`, `Find(null) → null` | Подтверждено. |

### 7.2. Оконный прогон стенда (ANGLE/D3D11, `gl_compatibility`, Movie Maker 1280×960 @ 30 fps, 640×480 логических)

Временный стенд `zz_hubE2_Harness.cs/.tscn` (удалён после проверки): процедурный фон «зала станции» (окно с планетой, стойка «Приём грехов», терминал, шкафчик, неон), `StationHubHud`, `StationDialoguePanel`, `StationMissionBoardPanel`; станция взята из первой системы со станцией для `worldSeed = 0x51A7` (`Pyraelmekyzel-Thaeael`, токсичная планета), доска — `MissionGenerator.GenerateOffers(0x51A7, 0, 0, 0, 0, model)`: `0: Delivery «Платина» → Thaeael V (511 кр)`, `1: Survey Thaeael II (515 кр)`, `2: Supply «Механизмы» → Thaeael V (809 кр)`. Ввод — синтетические `InputEventKey`/`InputEventMouseButton` через `Input.ParseInputEvent` (координаты мыши переведены в оконные через `Viewport.GetScreenTransform()`).

| Сценарий (лог `[hubE2]`) | Результат |
|---|---|
| HUD | Кадр 20: «СТАНЦИЯ «Pyraelmekyzel-Thaeael»», справа «1000 кр · Топливо 49.5 / 50.0», блок «ЦЕЛЬ / Подойдите к терминалу контрактов», нижняя подсказка. |

> Примечание: в логе стенда часть кириллицы выглядит «кракозябрами» из-за кодовой страницы консоли Windows (`cp866`/`cp1251`); в кадрах Movie Maker весь текст отображается корректно (см. кадры 20, 48, 70, 138, 158, 206, 238, 266, 288, 304, 330, 352, 372, 400).

| `clerk`: `E` → диалог → `Enter` (докрутка) → `Down` → `Enter` (`clerk.rules`) → `Enter` (докрутка) → `1` (`clerk.open_board`) | f030 `opened npc=clerk root=root`; f048 `partial reveal=False` (текст печатается); f070 `full=True`; f086 `selected=1`; f094 `ChoiceSelected(clerk.rules)`; f106 `node=rules full=True selected=0`; f118 `ChoiceSelected(clerk.open_board)` → `ChoiceActivated(…, OpenMissionBoard)` → `dialogue Closed event (count=1)` → `onClosed callback` → `board opened offers=3`; f124 `dialogueOpen=False boardOpen=True`. Кадр 48 — печать «Окно контрактов открыто. Не стойте под лам…», кадр 70 — все 3 строки, кадр 114 — ветка `rules`. |
| Доска: `Down` (слот 1), `Enter` | f130 `selected=0 offer=0:Delivery`; f144 `selected=1 title=Разведка: Thaeael II`; f152 `OfferAccepted(index=1, type=Survey, reward=515)`; f158 `pending=1 acceptedIndex=1 acceptedEvents=1 canAccept=False`. Кадр 138 — 3 карточки + брифинг (полный текст с планетой), кадр 158 — зелёный баннер «ПРИНЯТО К ОФОРМЛЕНИЮ · РАЗВЕДКА · Thaeael II / № 1». |
| Повторный `Enter` при pending | f174 `canAccept=False acceptedEvents=1`, Notice «Контракт уже выбран. Закройте доску и следуйте к кораблю.» (жёлтая строка над подсказкой). |
| `Esc` → HUD с бейджем контракта | f184 `board Closed event (count=1)`, f190 `boardOpen=False hudVisible=True`; кадр 190: «Контракт выбран — идите в док и займите штурвал», «КОНТРАКТ: РАЗВЕДКА · Thaeael II · №1». |
| Доска с активным контрактом (`MissionState` InTransit, `simTime=30`) | f206 `canAccept=False active=1`; кадр 206 — жёлтый баннер «АКТИВЕН · РАЗВЕДКА · Thaeael II / Срок 03:40 / Статус: в пути · Цель: Thaeael II · 515 кр»; `Enter` → f220 Notice «Контракт уже активен — сначала сдайте или расторгните текущий.», событие не отправлено; `L` → f226 `board Closed event (count=2)`, f232 `boardOpen=False hudVisible=True`. |
| Пустая доска | f232 `offers=0`; кадр 238: «Доска пуста: новых контрактов нет. / Загляните позже или начните новую смену.», «Брифингов нет: доска пуста.», подсказка «Доска пуста · Esc/L — закрыть»; `Enter` → f242 Notice «Доска пуста: принимать нечего.»; `Esc` → f248 `Closed (count=3)`. |
| `bartender`: мышь | f256 `opened npc=bartender root=root`; f272 `full=True`; клик по строке 2 (`320,394`) → `ChoiceSelected(bartender.drink)` → f278 `node=drink`; `Enter` (докрутка) → f288 `full=True`; клик по строке 1 (`320,375`) → `ChoiceSelected(bartender.drink.kompot)` → f294 `node=kompot`; `Enter` (докрутка) → f304 `full=True`; `Esc` → f310 `dialogueOpen=False closed=2 choices=4`. Кадры 266/288/304 — портрет-насекомоид в оранжевой рамке, выбор мышью работает; слух «Сходка у друзей — дело добровольное. Делить добычу — дело невозможное.» + ««Каскадёр» садится сам…» виден на кадре 304. |
| Мышь: координаты | `Input.ParseInputEvent` кормит событие в оконных пикселях (окно 1280×960 при холсте 640×480); точка переводится через `Viewport.GetScreenTransform() * (x,y)`. В реальной игре мышь приходит от движка уже в логических координатах — панели сравнивают `Position` события с логическими прямоугольниками. |
| `monk`: `2` (`monk.absolution`) → `Enter` → `1` (`monk.blessing.accept`) | f310 `opened npc=monk root=root`; f330 `full=True`; f338 `ChoiceSelected(monk.absolution)`; f352 `node=absolution`; f356 `ChoiceSelected(monk.blessing.accept)` + `ChoiceActivated(…, MonkBlessing)`; f364 `node=absolved blessed=True`; `Enter` (докрутка); `Esc` → f384 `Closed (count=3)`; f390 `dialogueOpen=False closed=3 blessed=True`. Кадры 330/352/372 — фиолетовая рамка, куколь с золотой каймой, борода; в тексте «Печать поставлена: «БЭКАП ДУШИ СДЕЛАН. ЖДИТЕ ВОССТАНОВЛЕНИЯ». Баланс не изменился…». |
| HUD после монаха | Кадр 400: справа «1000 кр · Топливо 49.5 / 50.0 · Бэкап души сделан», цель «Контракт принят. Найдите шлюз и садитесь в корабль», бейдж «КОНТРАКТ: РАЗВЕДКА · Thaeael II · №1» — блок цели не перекрывает заголовок и строки читаются. |
| Ошибки рендера/скриптов | `stdout`/`stderr`: **0 `SCRIPT ERROR`, 0 `SHADER ERROR`**; единственный `ERROR` — `Cannot open file with icon 'res://icon.ico'` (оконная иконка Windows от движка, не связана с UI; есть и на других сценах). Всего 404 кадра, стенд завершился по `--quit-after`/`GetTree().Quit()`. |

**Визуальные правки по итогам осмотра кадров:** (1) подняты базовые линии многострочного текста в диалоге (+12 px) и брифинге доски (+11 px) — `DrawMultilineString` трактует Y как базовую линию, и первая строка касалась заголовка; (2) блок «ЦЕЛЬ» HUD пересчитан по числу строк цели — «Контракт выбран…» больше не перекрывает «ЦЕЛЬ»; (3) заголовки с типом контракта используют `OfferShortTitle` (без дубля «РАЗВЕДКА · Разведка: …»); (4) диалог поднят на 208/258 px, чтобы нижняя подсказка не прилипала к рамке.

---

## 8. Оговорки и дальнейшие шаги

1. **Интеграция в `StationHubView`/`MainMenu` не выполнялась** (зона UI-агента/E1): сниппет §6 — рекомендуемая схема; панели самостоятельны и не требуют изменений E1, кроме подписки на существующие события и `SetInputBlocked`.
2. **Реальные данные ядра в хабе:** `MissionGenerator.GenerateOffers` требует `StarSystemModel` (он есть в `SystemFlightView`/`MainMenu.ResolveIntroPlace`); `_offerCursor` в хабе нужно брать из ядра/снимка. `WorldSimulation.MissionOffers` уже содержит готовую доску — если интегратор передаст её напрямую в `board.Open(snapshot.MissionOffers, snapshot.Mission, …)`, `OfferIndex` будет тот же. Стоимость заправки для `RefuelKioskActivated` в хабе — формула `ceil((MaxFuel − Fuel) × 2)` (`WorldSimulation.RefuelPricePerUnit`, `ShipPhysicsProfile.Default.FuelMass`); сама команда `RefuelCommand`/`AcceptMissionCommand` остаётся за ядром.
3. **Печать монаха** — только косметика (флаг сессии + строка статуса/HUD); кредиты, репутация и квота не меняются. При желании интегратор может сбрасывать флаг в новой смене или сохранять в профиле.
4. **`preacher`/`station_ai`** в мире E1 пока без точек взаимодействия (`npc:confessor` мапится на `preacher`); NPC готовы к подключению без изменений каталога.
5. **Слухи бармена** берутся из пула 12 детерминированным шаффлом (2 без повторов); при расширении пула тексты должны оставаться ≤74 символов и влезать в 3 строки узла (проверяется `Validate()`).
6. **Кооп и поселения:** каталог не хранит состояния мира и детерминирован от общих аргументов; для сетевого коопа достаточно одинакового `worldSeed`/`stationName`/`planetType`; для планет-поселений — передать их название/тип. Возможные расширения: отдельные флаги «уже слышал слух», одноразовые реплики при повторном визите, озвучка радио-бипом (крючки в `ChoiceActivated`/`Closed`).
7. **Шрифт:** используется `ThemeDB.FallbackFont` (как в `MissionPanel`/`RunHudOverlay`/`GuidePanel`); после PS1-пикселизации мелкие подписи 9–10 px читаемы на 1280×960 (скриншоты стенда), на 640×480 окне возможна потеря тонких штрихов — проверено на 1280×960 (штатный window override проекта).
