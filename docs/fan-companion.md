# «Фанат Архитектора» — редкий ИИ-компаньон на марковской цепи

**Дата:** 2026-12-15
**Статус:** готовые модули ядра, представления и UI + тесты и проверка; интеграция в `StationHubView` / `SystemFlightView` / `CrewOverlay` / `GuideContent` — за родительским агентом (существующие файлы не изменялись).
**Область:** новые файлы `src/Core/Companion/**`, `src/Gameplay/Companion/**`, `src/UI/Gameplay/Companion/**`, `tests/UnitTests/Companion*Tests.cs`, этот документ.
**Идея владельца:** «НПЦ мелкий в виде ИИ-помощника, который работает как цепь Маркова, в чат пишет всякое и говорит тоже так, типа он тупой и глупый, и постоянно ходит за игроком. Но это прикол — его ещё найти надо во вселенной. Отсылка к „Фанату“ из Oblivion/Starfield :D».

---

## 1. Концепция и оммаж

**Канонное имя:** **«Фанат Архитектора»** (внутри — «Преданный Поклонник», `FanCompanion`). Это маленький жёлто-оранжевый «колобок-фанат» в нелепой кепке с пропеллером: большие глаза, оранжевый надувной палец «№1», плакат **«АРХИТЕКТОР №1»** (продублирован на обороте — в виде от третьего лица камера чаще видит фаната со спины), флажок на рюкзаке, антенна-мигалка. Он не умный, зато громкий, восторженный и абсолютно преданный: говорит обрывками фраз из марковской цепи, путает Архитектора, десятину, компот, колобков, Каскадёр и капитана, обращается к игроку «капитан / шеф / святейший / пилот / командир», повторяется и несёт чушь с чистой искренностью.

Оммаж «Adoring Fan» из *The Elder Scrolls IV: Oblivion* / *Starfield*: навязчивый восторженный поклонник, который появляется редко, сам находит «звезду» и увязывается следом. В Dark Space это **оригинальный персонаж**: своя внешность (процедурный «колобок-фанат» без внешних ассетов), своя лор-привязка (Вселенское Православие, Архитектор, бэкап души, смена, станция, буфет «Усталый Штурман», Каскадёр, суперкруиз), собственный русскоязычный корпус и марковский генератор. Никакие имена, тексты, модели и ассеты из чужих игр не копируются.

Настроение: «тупой, но самый преданный» — реплики должны смешить абсурдом и интонацией, а не оскорблять игрока; мат отфильтрован.

---

## 2. Редкость, спавн и тайники

### 2.1. Правило редкости

- Спавн детерминирован от `(worldSeed, systemIndex)`:
  `hash = SeedHelper.Combine(worldSeed, SeedHelper.FromString("fan-companion-spawn"), (uint)systemIndex)`; спавн срабатывает при `hash % 19 == 0`.
- **Шанс 1 из 19 (≈5.26%)** на станцию (`FanCompanionState.SpawnOneIn = 19`, `SpawnProbability = 1/19`). На 10 000 систем = 514 попаданий (5.14%) для тестового сида — в пределах ожидания.
- Индексы систем — только `systemIndex >= 0` (отрицательные → `ArgumentOutOfRangeException`).
- **Проверка вручную/в тестах:** `FanCompanionState.FindSpawnSystemIndex(worldSeed, startIndex = 0, maxAttempts = 4096)` — первый индекс системы, где спавн срабатывает (гарантированный помощник); `TryCreateSpawnState(worldSeed, out state, out systemIndex)` — сразу создаёт состояние с раскрытым тайником.

### 2.2. Тайник на станции

Тайник тоже детерминирован от `(worldSeed, systemIndex)`:
`SeedHelper.Combine(worldSeed, "fan-companion-hideout", (uint)systemIndex) % 12`. Координаты — локальные метры 3D-хаба станции (пол `y = 0`, как в `docs/station-hub-world.md`).

| # | Id | Зона (`RoomId`) | Место | Позиция (X, Z) |
|---:|---|---|---|---|
| 0 | `concourse_window` | `concourse` | за колонной у панорамного окна | (-5.20, -6.15) |
| 1 | `concourse_bench` | `concourse` | за скамьёй в юго-восточном углу зала | (5.25, 4.25) |
| 2 | `corridor_west_pipes` | `corridor_west` | за трубами в конце западного коридора | (-8.95, 0.55) |
| 3 | `mission_filing` | `mission_office` | за картотекой в канцелярии | (-15.30, 2.15) |
| 4 | `corridor_chapel_poster` | `corridor_chapel` | за плакатом в коридоре храма | (-4.95, 7.80) |
| 5 | `chapel_candles` | `chapel` | за свечами в северо-западном углу храма | (-8.75, 14.05) |
| 6 | `bar_jukebox` | `bar` | за музыкальным автоматом в буфете | (9.65, 13.15) |
| 7 | `bar_barrels` | `bar` | за бочками у стены буфета | (3.05, 13.20) |
| 8 | `corridor_east_niche` | `corridor_east` | в нише восточного коридора | (8.60, -1.70) |
| 9 | `gate_info_stand` | `gate_hall` | за информационной стойкой в шлюзе | (14.60, 2.15) |
| 10 | `crew_lockers` | `crew_quarters` | за шкафчиками в кубрике экипажа | (17.65, 6.15) |
| 11 | `crew_bunks` | `crew_quarters` | в углу кубрика за койками | (11.95, 10.90) |

### 2.3. Состояние (`FanCompanionState`)

```csharp
public sealed class FanCompanionState
{
    public const int SpawnOneIn = 19;
    public static double SpawnProbability { get; }
    public static IReadOnlyList<FanHideout> Hideouts { get; }

    public bool Found { get; private set; }            // тайник раскрыт
    public bool Recruited { get; private set; }        // ходит за игроком
    public int? FoundSystemIndex { get; private set; }
    public FanHideout? Hideout { get; private set; }

    public static bool IsSpawnStation(ulong worldSeed, int systemIndex);
    public static int ResolveHideoutIndex(ulong worldSeed, int systemIndex);
    public static FanHideout ResolveHideout(ulong worldSeed, int systemIndex);
    public static int FindSpawnSystemIndex(ulong worldSeed, int startIndex = 0, int maxAttempts = 4096);
    public static bool TryCreateSpawnState(ulong worldSeed, out FanCompanionState state, out int systemIndex, ...);

    public FanHideout? TryFindAtStation(ulong worldSeed, int systemIndex);
    public bool Recruit();          // только после Found; повторно/без Found → false
    public void Reset();
    public FanCompanionSnapshot ToSnapshot();
    public static FanCompanionState FromSnapshot(FanCompanionSnapshot snapshot);
}
```

- `TryFindAtStation`: если спавн не сработал или фанат уже завербован → `null`; иначе выставляет `Found`, запоминает систему/тайник и возвращает `FanHideout`. Повторный вызов для той же системы идемпотентен; найденный, но не завербованный фанат остаётся в своём тайнике (на другой станции `TryFindAtStation` вернёт `null`).
- `FanCompanionSnapshot(bool Found, bool Recruited, int FoundSystemIndex, int HideoutIndex)` — компактный снимок для сохранения. `FromSnapshot` безопасно нормализует битый индекс тайника (получится пустое состояние).
- **`GameContext` и `SaveGame` не изменялись.** Рекомендуется хранить состояние в сессии: либо добавить в `GameContext` статическое свойство `FanCompanionState FanCompanion` (сбрасывать в `StartNew`/`Reset`, как `HubBuffet`), либо сохранять 4 поля снимка в `SaveGame`/`PlayerState`. Пример без правки существующих файлов — в §5.

---

## 3. Марковский генератор реплик

### 3.1. Корпус (`MarkovCorpus`, `FanCompanionCorpus`)

- **Базовый корпус:** 154 фразы про лор и быт Dark Space: Архитектор и его бессрочный отпуск, Вселенское Православие, десятина, исповедь/дифф, бэкап души, Технические Мануалы, калибровка души, причастие данными; смена/квота/кредиты/контракты; станция, шлюз, кубрик, канцелярия, храм, зал ожидания; буфет «Усталый Штурман», чай, компот, борщ «Орбита», колобки, бармен, автомат «Хиты смены»; топливо, бак, заправка, суперкруиз, Каскадёр, газовый гигант, посадка, стыковка, Утренняя Звезда; фанатство («я твой самый преданный фанат», плакат, автограф, флажок, футболка, очередь за автографом) и самоирония («я не очень умный, зато громкий и преданный»).
- **11 контекстных корпусов** (по 14 фраз): `found`, `join`, `follow`, `combat`, `fuel_low`, `supercruise`, `cascade`, `landing`, `docked`, `quiz`, `random`. Для каждого тега цепь обучается на объединении «база + контекст» (по 168 фраз; всего 308 уникальных фраз в корпусе).
- Тексты — только кириллица/цифры/допустимая пунктуация, нижний регистр кроме имён собственных (Архитектор, Вселенское Православие, Каскадёр, Утренняя Звезда и т.п.). `FanCompanionCorpus.ValidateAll()` проверяет длину, число слов (≥ 3), двойные пробелы, дубликаты, недопустимые символы и запрещённые слова — **0 ошибок**.
- Пользовательский корпус: `new MarkovCorpus(IEnumerable<string>)` + `Validate()`; `new MarkovTextGenerator(corpus)` обучает одну цепь для всех контекстов (используется в тестах фильтра).

### 3.2. Цепь (`MarkovChain`)

- Порядок 2 по словам: состояние — пара предыдущих слов, переходы — следующие слова с весом по частоте. Токенизация `Tokenize`: пунктуация отбрасывается, дефисы внутри слов сохраняются («шеф-капитан»), пустые строки → пустой массив.
- `MarkovChain.Train(corpus)` — детерминированное обучение (порядок фраз фиксирован); пустой/слишком короткий корпус → `ArgumentException`; `null` → `ArgumentNullException`.
- `GenerateWords(DeterministicRandom, minWords, maxWords, List<string>)` — генерация по переданному PRNG; случайная остановка после минимума (`StopChance = 0.10`), запрет трёх одинаковых слов подряд. `System.Random`, `DateTime`, `CurrentCulture` не используются.

### 3.3. Генератор (`MarkovTextGenerator`)

```csharp
public sealed class MarkovTextGenerator
{
    public const int MinLineLength = 20;    // символов
    public const int MaxLineLength = 160;
    public const int MinWordsPerLine = 4;
    public const int MaxWordsPerLine = 24;

    public MarkovTextGenerator();                       // встроенные контекстные цепи (лениво, один раз)
    public MarkovTextGenerator(MarkovCorpus corpus);    // пользовательский корпус

    public int CallCount { get; }
    public string? LastLine { get; }
    public void Reset();

    public string GenerateLine(ulong seed, string? contextTag = null); // состояние: callIndex + анти-повтор
    public string ReactTo(string eventTag, ulong seed);                // алиасы нормализуются

    public static string GenerateLineAt(ulong seed, int callIndex, string? contextTag = null, string? previousLine = null);
    public static string ReactToAt(string eventTag, ulong seed, int callIndex, string? previousLine = null);
}
```

**Что гарантирует генератор:**

1. **Детерминизм.** Результат зависит только от `(seed, callIndex, contextTag, previousLine)`. Сид попытки: `SeedHelper.Combine(seed, FNV(contextTag), (uint)callIndex, "FANTEXT1")`; повторные попытки — с солью `"retry"`. Один и тот же вызов → одна и та же строка; последовательные вызовы экземпляра с одним сидом дают одинаковую последовательность (`CallCount` учитывается автоматически).
2. **Длина 20–160 символов.** Запрос 8–24 слов, случайная остановка, обрезка по границе слова с многоточием, короткие строки добираются хвостом-обращением; если после 8 попыток строка невалидна/совпала с предыдущей — детерминированный безопасный fallback из 6 фраз.
3. **Анти-повтор.** Кандидат сравнивается с `previousLine` (ordinal); при совпадении берётся следующая попытка/следующий fallback. Строка никогда не повторяет предыдущую.
4. **Обращение к игроку.** Если в строке нет «капитан/шеф/святейш/пилот/командир», с вероятностью 75% добавляется обращение («, капитан», «, шеф», «, святейший», …).
5. **Оформление.** Первая буква капитализируется (`char.ToUpperInvariant`), в конце `!`/`!!`/`.`/`…`/`?`; внутренние пробелы — одинарные; управляющих символов нет.
6. **Безопасность.** `FanLineSanitizer.ContainsBannedWord` отсекает грубые ругательства по основам (без учёта регистра, ordinal): `бля*` — только как префикс слова (чтобы «корабля»/«рубля» не ложно срабатывали), остальные — по вхождению. Строка с запрещённым словом отбрасывается, генератор уходит в fallback. `FanLineSanitizer.Clean(text, maxLength)` используется для ручных реплик (`OnLine`): схлопывает пробелы/управляющие символы, обрезает до 160 с «…», запрещённое слово → пустая строка (реплика игнорируется).
7. **Культурная независимость.** Только `ToLowerInvariant`/`ToUpperInvariant`, `StringComparison.Ordinal`, никакого форматирования чисел/дат. Проверено под `tr-TR`, `ru-RU`, `en-US`, `InvariantCulture`.
8. **Производительность.** Цепи строятся лениво один раз (`Lazy<Dictionary<string, MarkovChain>>`); 2000 реплик подряд — ≈31 мс в консольном замере (бюджетный тест < 3000 мс), ~1–8 КБ мусора на строку (буфер слов).

### 3.4. Контексты и теги (`FanEventTags`)

| Канонический тег | Смысл | Алиасы (примеры) |
|---|---|---|
| `found` | игрок нашёл фаната | `find`, `discovery` |
| `join` | фанат присоединился и идёт следом | `recruit`, `recruited`, `together` |
| `follow` | догоняет/идёт следом | `move`, `walk`, `follow_me` |
| `combat` | тревога/пираты/опасность (задел под бой) | `battle`, `danger`, `hit`, `pirates`, `fight` |
| `fuel_low` | низкое топливо | `fuel`, `low_fuel`, `fuel-low`, `low-fuel`, `lowfuel` |
| `supercruise` | полёт в суперкруизе | `super_cruise`, `cruise` |
| `cascade` | автопосадка «Каскадёр» | `cascader`, `cascade_drive` |
| `landing` | посадка на планету | `land`, `landed`, `planet` |
| `docked` | стыковка/станция/док | `dock`, `docking`, `station` |
| `quiz` | викторина/вопросы | `question`, `riddle` |
| `random` | болтовня без повода | `chatter`, `idle`, `chat`, `smalltalk`, `bored` |

`FanEventTags.Normalize(tag)` обрезает пробелы, нечувствителен к регистру, неизвестные/пустые/`null` → `random`. `IsKnown(tag)` — распознан ли тег/алиас. `All` — канонический список в стабильном порядке.

### 3.5. Примеры сгенерированных реплик

Сид `0x51A7`, контекст `found` (последовательные вызовы `ReactTo("found", 0x51A7)`):

> Я твой самый преданный фанат святейший и немножко историк!
> Я твой самый преданный фанат и у меня руки заняты плакатом, святейший.
> Я слышал что десятина это как отпуск о нем, пилот…
> Великий Архитектор не отвечает на молитвы у него режим не беспокоить, командир.
> Очередь за автографом состоит из меня и еще одного меня, капитан?
> Я фанат это разные вещи шеф!

Сид `42`, `random` (последовательные вызовы):

> Двигатель работает на честном слове а я пахну восторгом и немного переводчик с языка Архитектора, пилот!
> Я твой самый преданный фанат а ты знал что…
> Я бы отдал за твой автограф подпиши еще десять, шеф.
> Я выучил наизусть все плакаты станции там написано про тебя, шеф!
> Я храню твой стакан компота шеф он уже?
> У причала стоит Утренняя, командир?
> Двигатель работает на честном слове и моих молитвах, пилот.

Из проверочного стенда (сид `0x51A7`):

> Капитан а где у корабля педаль газа. (`found`, первая реплика при вербовке)
> Я калибрую душу каждый день и все время попадаю мимо частоты, святейший? (`fuel_low`)
> Смена длится пятнадцать минут но рядом с тобой до края галактики номер двести пятьдесят кредитов а моя любовь к, святейший… (обрезка длинной строки)

Другие характерные примеры (ранние прогоны, сид `0x51A7`/`42`):

> Каскадёр садится сам но я все еще жду автограф!!
> Шеф бак пустой но зато ты у меня!
> Я ждал тебя на этой станции тринадцать смен и ни разу не поел, пилот?
> Калибровка души это как чаевые только богу, пилот!
> Шеф а если очень долго смотреть на компот он станет вином!

Разнообразие: 600 вызовов `GenerateLineAt(0xBEEF, call, "random")` → 585 уникальных строк; 2000 вызовов по всем контекстам → > 1500 уникальных (тест).

---

## 4. Модули и API

### 4.1. Чистое ядро `src/Core/Companion/` (без Godot, namespace `DarkSpace.Core.Companion`)

| Файл | Что содержит |
|---|---|
| `FanEventTags.cs` | Константы и нормализация тегов/алиасов событий. |
| `FanLineSanitizer.cs` | `ContainsBannedWord`, `Clean(text, maxLength=160)`, `BannedStems`, `DefaultMaxLength`. |
| `MarkovCorpus.cs` | `MarkovCorpus` (фразы + `Validate()`), `FanCompanionCorpus` (`Base`, `BasePhraseCount`, `ContextTags`, `ForContext(tag)`, `PhrasesFor(tag)`, `ValidateAll()`). |
| `MarkovChain.cs` | `Order = 2`, `Train(MarkovCorpus/IEnumerable<string>)`, `Tokenize`, `GenerateWords(...)`, `PhraseCount`, `TokenCount`, `UniqueWordCount`, `StartStateCount`, `StateCount`, `StopChance`. |
| `MarkovTextGenerator.cs` | Фасад генерации реплик (`GenerateLine`, `ReactTo`, статические `GenerateLineAt`, `ReactToAt`, `Reset`, `CallCount`, `LastLine`), константы длины/слов. |
| `FanCompanionState.cs` | `FanHideout`, `FanCompanionSnapshot`, `FanCompanionState` (редкость, тайники, `TryFindAtStation`, `Recruit`, `Reset`, `ToSnapshot`/`FromSnapshot`, помощники `FindSpawnSystemIndex`/`TryCreateSpawnState`). |
| `FanCompanionChatScheduler.cs` | `FanCompanionChatScheduler` — планировщик чата: `Pump(double delta, bool active)`, `Notify(string eventTag)`, `OnLine(string? text)`, событие `LineEmitted`, свойства `CurrentLine`, `CurrentLineAge`, `CurrentLineAlpha`, `IsLineVisible`, `QueuedCount`, `Now`, `NextChatterAt`, `LinesShownCount`, `Generator`, `Seed`, `Configure(ulong seed)`; константы `MinChatterInterval = 18`, `MaxChatterInterval = 45`, `MinGapSeconds = 8`, `LineLifeSeconds = 8`, `FadeSeconds = 2`, `FirstDelayMin = 6`, `FirstDelayMax = 14`, `MaxQueue = 3`. |

**Логика планировщика чата:**

- первая автореплика — через 6–14 с после `Configure`/активации; далее автоматическая болтовня планируется через 18–45 с **после любой показанной реплики** (событие или ручная реплика сдвигают следующий авто-такт);
- **не чаще одной реплики раз в 8 с** (`MinGapSeconds`); `Notify` и `OnLine` при занятом зазоре встают в очередь FIFO (максимум 3; при переполнении вытесняется самая старая);
- события из очереди имеют приоритет над авто-болтовнёй; `Notify` вне зазора выдаёт реплику сразу (синхронно, если планировщик активен);
- строка живёт 8 с (`LineLifeSeconds`), последние 2 с плавно затухает (`CurrentLineAlpha` 1 → 0); по истечении `CurrentLine` очищается;
- `Pump(delta, active: false)` полностью замораживает время, таймеры, затухание и выдачу; отрицательные/`NaN`/`∞` дельты трактуются как 0;
- `Configure(seed)` полностью сбрасывает состояние и генератор; одинаковый сид + одинаковая последовательность вызовов → одинаковые тексты и тайминги;
- `OnLine` пропускает текст через `FanLineSanitizer.Clean` (пустое/пробельное/запрещённое игнорируется, длинное обрезается до 160);
- класс не потокобезопасен (главный поток); `FanCompanionChat` в UI — тонкий наследник без изменений логики.

### 4.2. 3D-представление `src/Gameplay/Companion/` (namespace `DarkSpace.Gameplay.Companion`)

#### `FanCompanionView : Node3D`

Процедурная модель (~45 примитивов + 3 `Label3D`, без внешних ассетов и коллайдеров):

- тело-«колобок» r = 0.36 (жёлто-оранжевая палитра, 3 варианта по сиду), пояс, нагрудный бейдж «№1»;
- большие глаза (белки, зрачки, блики) с детерминированным «морганием» масштабом Y, улыбка;
- кепка с пропеллером (вращается, ускоряется на ходу) и антенной-мигалкой;
- рюкзак с флажком; левая рука придерживает плакат **«АРХИТЕКТОР №1»** (лицевая и обратная стороны с читаемой надписью), правая поднята с оранжевым надувным пальцем «№1»;
- процедурная анимация: idle-bob + лёгкий подскок, при ходьбе — мах ног/рук, подпрыгивание, наклон/крен, покачивание плаката и флажка; всё детерминировано от времени и сида.

```csharp
public partial class FanCompanionView : Node3D
{
    public const string SignText = "АРХИТЕКТОР №1";
    public const float DefaultFollowDistance = 1.45f;   // клампится в [1.2; 1.8]
    public const float MinFollowDistance = 1.2f;
    public const float MaxFollowDistance = 1.8f;
    public const float FollowSideOffset = 0.35f;
    public const float SnapDistance = 8.0f;
    public const float NoticeRadius = 3.0f;

    public ulong VisualSeed { get; }
    public bool IsBuilt { get; }
    public bool IsFollowing { get; }
    public Vector3 FollowPosition { get; }
    public float FacingYaw { get; }
    public float FollowDistance { get; set; }

    public void Configure(ulong seed);                       // палитра/фаза/сброс следования
    public void PlaceAt(Vector3 position);                   // статичный idle в тайнике
    public void PlaceAt(Vector3 position, float yawRadians);
    public void SetTarget(Vector3 playerPosition);           // yaw выводится из движения цели
    public void SetTarget(Transform3D target);               // «вперёд» = -Basis.Z
    public void FollowTick(Vector3 playerPosition, double delta);
    public void FollowTick(Vector3 playerPosition, float playerFacingYaw, double delta);
    public void Tick(double delta);
    // Show()/Hide() — унаследованы от Node3D (Visible = true/false)
}
```

- Следование: целевая точка — на `FollowDistance` (1.2–1.8 м) позади и на 0.35 м левее игрока; скорость `clamp(10·d, 1.4, 5.6)` м/с, шаг не перелетает цель; при отрыве **> 8 м** — телепорт к игроку; `delta` клампится до 0.1 с; модель всегда плавно поворачивается к игроку (`LerpAngle`), на ходу наклоняется вперёд и покачивается.
- Коллайдеров нет — фанат «призрачный» и не блокирует игрока/мебель/камеру.
- Пока цель не задана (`IsFollowing == false`), `_Process` сам проигрывает idle-покачивание; при следовании анимацию двигает `FollowTick`/`Tick` (их вызывает интегратор).
- Детерминизм: `Configure(seed)` задаёт вариант палитры `seed % 3`, фазу `((seed >> 8) & 0xFF)/255 · 2π`; случайных чисел в анимации нет.
- В замерах стенда дистанция до игрока при ходьбе — 1.52–1.59 м (макс. 1.59 м), логика догона — 1.66 м.

#### `FanCompanionEncounter : Node3D`

Контроллер встречи (не изменяет хаб):

```csharp
public partial class FanCompanionEncounter : Node3D
{
    public const float InteractRadius = 2.4f;
    public const string RecruitPrompt = "Познакомиться: фанат Архитектора";
    public const string TalkPrompt = "Поговорить с фанатом";

    public event Action<string>? Spoke;        // текст реплики для чата/оверлея
    public event Action? Recruited;            // вербовка состоялась
    public event Action<FanHideout>? Discovered; // тайник раскрыт в Configure

    public FanCompanionState State { get; }
    public FanCompanionView? View { get; }
    public FanHideout? Hideout { get; }
    public bool IsPresent { get; }
    public bool IsRecruited { get; }
    public bool IsNear { get; }
    public bool CanInteract { get; }
    public string CurrentPrompt { get; }
    public string PromptText { get; }          // "[E] Познакомиться: фанат Архитектора"
    public ulong WorldSeed { get; }
    public int SystemIndex { get; }

    public void Configure(ulong worldSeed, int systemIndex, FanCompanionState? state = null);
    public void UpdatePlayer(Vector3 playerPosition, float playerFacingYaw, double delta);
    public bool Interact();
    public string React(string eventTag);      // сгенерировать реплику и поднять Spoke
    public void PlaceRecruitedAt(Vector3 playerPosition, float playerFacingYaw);
}
```

- `Configure`: создаёт `FanCompanionView` дочерним узлом, применяет сид; если `State.Recruited` — показывает фаната (позиция выставится за спиной игрока при первом `UpdatePlayer`/`PlaceRecruitedAt`); иначе вызывает `State.TryFindAtStation` и при успехе ставит view в тайник (`PlaceAt`) и поднимает `Discovered`; при неудаче прячет `View` (`IsPresent = false`). Исключение — `systemIndex < 0`.
- `UpdatePlayer`: при завербованном фанате двигает его `FollowTick` и считает близость/промпт; до вербовки — только близость к тайнику (2.4 м) и промпт «Познакомиться: фанат Архитектора».
- `Interact()` (рядом, `CanInteract == true`): до вербовки — `State.Recruit()`, ставит фаната за спиной игрока, генерирует первую реплику `ReactTo("found")`, поднимает `Spoke(line)` и `Recruited`; после вербовки — реплика `ReactTo("quiz")` через `Spoke`. Вне радиуса/без спавна → `false`.
- `React(eventTag)` — удобно для событий полёта/станции: генерирует реплику в контексте и поднимает `Spoke`.

### 4.3. UI `src/UI/Gameplay/Companion/` (namespace `DarkSpace.UI.Gameplay.Companion`)

#### `FanCompanionChat : FanCompanionChatScheduler` (`FanCompanionChat.cs`)

Готовый к интеграции чат для любого HUD: те же `Pump(double delta, bool active)`, `Notify(string eventTag)`, `OnLine(string text)`, `Configure(ulong seed)`, событие `LineEmitted`, свойства `CurrentLine` / `CurrentLineAlpha` / `IsLineVisible` / `QueuedCount`. Конструкторы: `FanCompanionChat()` (сид 0) и `FanCompanionChat(ulong seed, MarkovTextGenerator? generator = null)`. Godot-зависимостей нет — можно держать в любом контроллере.

#### `FanCompanionOverlay : Control` (`FanCompanionOverlay.cs`)

Автономный PS1-оверлей (640×480, `MouseFilter = Ignore`, без ассетов, шрифт `ThemeDB.FallbackFont`):

- панель 304×54 в правой нижней части (`PanelOrigin = (326, 380)` по умолчанию), тёмный фон, оранжевая рамка 1.5 px, жёлтая полоса слева;
- пиксельная иконка-«колобок» (жёлтый шар, оранжевая кепка с пропеллером, глаза, улыбка), подпись **«Фанат»** (оранжевая, 11 px) и текст реплики (10 px) до двух строк с переносом по словам и многоточием при переполнении;
- плавное затухание по `CurrentLineAlpha`, при отсутствии реплики ничего не рисует; `QueueRedraw` только пока строка видна/менялась;
- по умолчанию `AutoPump = true` (сам вызывает `Chat.Pump(delta, Active)` в `_Process`), `Active = true`; при `AutoPump = false` интегратор вызывает `Pump(delta, active)` сам.

```csharp
public partial class FanCompanionOverlay : Control
{
    public const string SpeakerName = "Фанат";
    public FanCompanionChat Chat { get; }
    public bool AutoPump { get; set; }
    public bool Active { get; set; }
    public ulong Seed { get; }
    public string CurrentLine { get; }
    public bool IsLineVisible { get; }
    public Vector2 PanelOrigin { get; set; }
    public float PanelOpacity { get; set; }
    public event Action<string>? LineShown;

    public void Configure(ulong seed);
    public void Notify(string eventTag);
    public void OnLine(string text);
    public void Pump(double delta, bool active);
}
```

---

## 5. Интеграция (сниппеты для родителя)

Ниже — рекомендуемые точки подключения; существующие `StationHubView`, `MainMenu`, `SystemFlightView`, `CrewOverlay`, `GuideContent` в этой задаче **не менялись**.

### 5.1. Хранение состояния сессии

Вариант A (рекомендуемый, минимальная правка `GameContext`): добавить статическое свойство

```csharp
// GameContext.cs (правка родителя, сейчас файл не трогаем):
public static FanCompanionState FanCompanion { get; private set; } = new();
// в StartNew(...) и Reset(): FanCompanion = new FanCompanionState();
```

Вариант B (без правки `GameContext`/`SaveGame`): держать `FanCompanionState` в контроллере/сцене и сохранять снимок в `user://fan_companion.json`:

```csharp
using System.Text.Json;
using DarkSpace.Core.Companion;
using Godot;

static void SaveFan(FanCompanionState state)
{
    FanCompanionSnapshot s = state.ToSnapshot();
    using var f = FileAccess.Open("user://fan_companion.json", FileAccess.ModeFlags.Write);
    f?.StoreString(JsonSerializer.Serialize(s));
}

static FanCompanionState LoadFan()
{
    using var f = FileAccess.Open("user://fan_companion.json", FileAccess.ModeFlags.Read);
    if (f is null) return new FanCompanionState();
    try
    {
        FanCompanionSnapshot s = JsonSerializer.Deserialize<FanCompanionSnapshot>(f.GetAsText());
        return FanCompanionState.FromSnapshot(s);
    }
    catch (JsonException)
    {
        return new FanCompanionState();
    }
}
```

Снимок также легко добавить в `SaveGame`/`PlayerState` как 4 поля (`Found`, `Recruited`, `FoundSystemIndex`, `HideoutIndex`) — формат `FanCompanionSnapshot` стабилен.

### 5.2. 3D-хаб станции: фанат в тайнике, `E`-знакомство, следование

**Быстрый путь (рекомендуется, правка `StationHubView` после параллельных агентов).** `StationHubView` — partial-класс; внутри него:

```csharp
// 1) Поле в StationHubView (например, в Player.cs):
private FanCompanionEncounter? _fanEncounter;
private const string FanInteractableId = "npc:fan";

// 2) В Begin(...) ПОСЛЕ ResetForSpawn("start") и до SetStageVisible(...):
if (_fanEncounter is null)
{
    _fanEncounter = new FanCompanionEncounter { Name = "FanEncounter" };
    AddChild(_fanEncounter);                       // хаб в начале координат станции
    _fanEncounter.Spoke += line => NpcInteracted?.Invoke("fan", "Фанат Архитектора"); // или событие чата
}
_fanEncounter.Configure(worldSeed, systemIndex, GameContext.FanCompanion);
UpdateFanInteractable();
```

`Begin(...)` сейчас не принимает `systemIndex`: либо добавьте необязательный параметр `int systemIndex = 0` (и передайте из `MainMenu`/`StationHubController`), либо вызывайте `hub.ConfigureFan(worldSeed, systemIndex)` отдельно из родителя (метод-обёртка над `_fanEncounter.Configure`). В `Begin` при старте новой станции тайник раскрывается заново; если `GameContext.FanCompanion.Recruited == true`, фанат уже в хабе.

```csharp
// 3) В UpdateHubVisuals(dt) (Player.cs) — после цикла спутников:
if (_fanEncounter != null && _player != null)
{
    // В хабе модель игрока смотрит в +Z при yaw = CameraYaw + π (см. ResetForSpawn/поворот модели).
    _fanEncounter.UpdatePlayer(_player.Position, _cameraYaw + Mathf.Pi, dt);
}
UpdateFanInteractable();
```

```csharp
// 4) Динамическая точка взаимодействия: до вербовки — в тайнике, после — рядом с фанатом.
private void UpdateFanInteractable()
{
    _interactables.RemoveAll(i => i.Id == FanInteractableId);
    if (_fanEncounter is null || !_fanEncounter.IsPresent || _inputBlocked) return;
    bool recruited = _fanEncounter.IsRecruited;
    Vector3 pos = recruited && _fanEncounter.View != null
        ? _fanEncounter.View.FollowPosition
        : new Vector3((float)_fanEncounter.Hideout!.Position.X, 0f, (float)_fanEncounter.Hideout.Position.Z);
    _interactables.Add(new HubInteractable
    {
        Id = FanInteractableId,
        Kind = HubInteractableKind.Npc,
        NpcId = "fan",
        DisplayName = "Фанат Архитектора",
        Label = recruited ? "Поговорить с фанатом" : "Познакомиться: фанат Архитектора",
        Position = pos,
        Radius = FanCompanionEncounter.InteractRadius,
    });
}
```

```csharp
// 5) В HandleInteract / месте, где поднимается NpcInteracted(item.NpcId, item.DisplayName):
if (item.Id == FanInteractableId && _fanEncounter != null)
{
    _fanEncounter.Interact();     // первая реплика уйдёт в Spoke(line); State.Recruited станет true
    GameContext.FanCompanion = _fanEncounter.State;
    UpdateFanInteractable();
}
```

Если правка `StationHubView` нежелательна, можно использовать `FanCompanionEncounter` как самостоятельный дочерний узел: родитель (например, `MainMenu`/`StationHubController`) добавляет его в `hub`, вызывает `Configure(seed, systemIndex, state)`, каждый кадр — `UpdatePlayer(hub.PlayerPosition, hub.CameraYaw + Mathf.Pi, delta)`, и при `CanInteract` и нажатии действия `UiInteract` (когда `hub.CurrentInteractable == null`) — `Interact()`; промпт показывать в своём HUD. Автоматический приоритет над точками хаба при этом не гарантируется — поэтому основной путь всё же через `HubInteractable`.

**Реплики фаната в хабе:** подпишитесь на `Spoke` и передайте текст в `FanCompanionChat.OnLine(line)` (или `FanCompanionOverlay.OnLine(line)`); для «болтовни» на ходу вызывайте `chat.Notify("follow")` при отставании/каждые N секунд, `chat.Notify("docked")` при входе на станцию и т.п.:

```csharp
FanCompanionChat _fanChat = new FanCompanionChat(seed);
fanEncounter.Spoke += line => _fanChat.OnLine(line);     // первая реплика при вербовке / ответы
// в _Process хаба: _fanChat.Pump(delta, active: hub.IsPlaying && !hub.IsInputBlocked);
```

**Тексты в 3D-хабе:** `FanCompanionEncounter.Discovered` можно использовать для HUD-подсказки «В углу кто-то восторженно шепчет про Архитектора…» или для слуха бармена.

### 5.3. Полёт и чат (`SystemFlightView` / `CrewOverlay` / `FanCompanionOverlay`)

**Вариант 1 — свой оверлей (без правки `CrewOverlay`):**

```csharp
// Поле в SystemFlightView / контроллере полёта:
private FanCompanionOverlay _fanOverlay = null!;
private bool _fanFuelWarned;
private bool _fanWasSupercruise;
private bool _fanWasCascade;
private bool _fanWasDocked;

// _Ready / StartLocalHost (после создания UI-слоя; слой ≥ 20, выше HUD, ниже WarpOverlay 90 / Ps1Overlay 100):
var fanLayer = new CanvasLayer { Name = "FanCompanionLayer", Layer = 20 };
AddChild(fanLayer);
_fanOverlay = new FanCompanionOverlay { Name = "FanCompanionOverlay" };
fanLayer.AddChild(_fanOverlay);
_fanOverlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
_fanOverlay.Configure(GameContext.GetOrCreate().WorldSeed);      // или worldSeed из сцены
// при вербовке: _fanOverlay.OnLine(firstLine); иначе оверлей сам выдаёт болтовню и события

// Каждый кадр (или в том же _Process, где обновляется HUD):
// _fanOverlay.Active = !_paused && !_guideOpen && !_summaryOpen;   // AutoPump = true по умолчанию
// События по снимку (edge-trigger, чтобы не спамить; троттлинг всё равно 8 с):
// if (snap.FuelFraction < 0.25 && !_fanFuelWarned) { _fanFuelWarned = true; _fanOverlay.Notify("fuel_low"); }
// if (snap.FuelFraction > 0.4) _fanFuelWarned = false;
// if (snap.FlightSpeedMode == FlightSpeedMode.Supercruise && !_fanWasSupercruise) { _fanWasSupercruise = true; _fanOverlay.Notify("supercruise"); }
// if (snap.CascadeDrivePhase != CascadeDrivePhase.Idle && !_fanWasCascade) { _fanWasCascade = true; _fanOverlay.Notify("cascade"); }
// if (snap.Docked && !_fanWasDocked) { _fanWasDocked = true; _fanOverlay.Notify("docked"); }
// при посадке: _fanOverlay.Notify("landing"); при боевой тревоге (когда появится): Notify("combat");
// при вербовке: _fanOverlay.OnLine(firstLine);
```

> Точные имена полей снимка (`FuelFraction`, `FlightSpeedMode`, `CascadeDrivePhase`, `Docked`, `LandingPhase`) возьмите из актуального `SimulationSnapshot`/`SystemFlightView` на момент интеграции; важно вызывать `Notify` по фронту события, а не каждый кадр (очередь всё равно ограничена 3, но фронт честнее).

**Вариант 2 — через ленту `CrewOverlay` (когда A4 закончит правки):**

```csharp
// CrewOverlay уже имеет публичный PushSystem(string text) — добавляет строку в ленту (жёлтый «системный» цвет, 12 с).
private readonly FanCompanionChat _fanChat = new FanCompanionChat(seed);
_fanChat.LineEmitted += line => _crewOverlay?.PushSystem("Фанат: " + line);
// каждый кадр: _fanChat.Pump(delta, active: !chatOpen && !disconnectedModal && !paused);
// события: _fanChat.Notify("fuel_low"); _fanChat.OnLine(recruitLine);
```

Если `CrewOverlay` будет расширен отдельным цветом/префиксом для фаната — достаточно заменить `PushSystem` на новый метод; `FanCompanionChat` от этого не меняется. Для одиночной игры без сетевого оверлея (или в хабе) используйте `FanCompanionOverlay`.

### 5.4. Мультиплеер (честные ограничения)

- Компаньон — **локальный косметический спутник**: сетевых сообщений, новых типов пакетов и синхронизации аватаров/перемещения по станции нет (хаб в MVP локальный у каждого игрока, см. `docs/multiplayer-ui-integration.md` §4).
- Спавн и реплики детерминированы от `(worldSeed, systemIndex)` / `seed`, поэтому при одинаковых сидах у клиентов совпадут тайник и последовательности текстов, но тайминги чата зависят от локального `Pump` и событий.
- Реплики фаната **не отправляются** в сетевой чат автоматически (иначе спам у всех). Если нужно — хост может сам транслировать выбранные строки как системное сообщение комнаты (например, через существующий механизм системных сообщений), но это отдельное решение и протокол не меняется.
- В кооп-хабе у каждого игрока свой локальный фанат: один и тот же `worldSeed` + `systemIndex` может дать «одинакового» фаната разным игрокам; проблема владения (один на команду или у каждого свой) — открытый вопрос (§8).

### 5.5. Подсказка/слух в путеводителе (позже, `GuideContent` не редактировался)

Когда родитель будет добавлять контент в `GuideContent.cs` (раздел «Станция изнутри» / «Легенды и слухи»), можно добавить статью или врезку:

> **Фанат Архитектора**
> Говорят, на редких станциях (один шанс из девятнадцати) в самом дальнем углу — за бочками в буфете, за свечами в храме или за шкафчиками в кубрике — прячется самый преданный фанат Архитектора. Он ждёт капитана, чтобы идти за ним следом и без умолку рассказывать про десятину, компот и бэкап души. Ищите глазастого колобка с плакатом «АРХИТЕКТОР №1»: он не опасен, но отстать от него невозможно.

И строка-слух для бармена (`StationNpcCatalog`/`GuideContent`): «Говорят, на редких станциях прячется самый преданный фанат Архитектора. Один шанс из девятнадцати, зато на всю смену». Сейчас это только заметка — `GuideContent.cs` и каталог NPC не изменялись.

---

## 6. Тесты

Новые файлы (namespace `DarkSpace.Tests.Unit`, xUnit):

- `tests/UnitTests/CompanionMarkovTests.cs` — 15 тестов: валидация корпуса (0 ошибок, 154 базовые фразы, ≥ 10 фраз на каждый из 11 контекстов, ключевые лор-слова), детерминизм `GenerateLineAt`/`ReactToAt`/экземпляра (последовательность экземпляра совпадает со статической с учётом `previousLine` и `CallCount`), разнообразие по сидам/вызовам, чистота и границы 20–160 символов на 5 сидах × 11 контекстов × 24 вызова, доля обращений к игроку, различимость контекстов и их лексика (Каскадёр/топливо/суперкруиз/посадка/док/бой/викторина), нормализация тегов и алиасов, культурная независимость (`tr-TR`, `ru-RU`, `en-US`, invariant), фильтр запрещённых слов из пользовательского корпуса, `Clean` (пробелы/управляющие/длина/запрещённое/«корабля» не ложно-срабатывание), `Tokenize`/`Train`/`GenerateWords` (пустой корпус, `null`, неверные диапазоны, отсутствие трёх одинаковых слов подряд), ошибки валидации корпуса, бюджет производительности (2000 реплик < 3000 мс, ≥ 1500 уникальных).
- `tests/UnitTests/CompanionStateTests.cs` — 8 тестов: распределение редкости на 10 000 систем (≈5%, допуск 400–660), детерминизм и зависимость от сида/системы, исключения при отрицательных индексах, валидность 12 тайников и их распределение, `TryFindAtStation` (не-спавн → `null`; спавн → `Found`, идемпотентность, «привязка» к первой станции), `Recruit` (только после `Found`, повторно → `false`, после вербовки `TryFindAtStation` → `null`), `Reset`, round-trip `FanCompanionSnapshot` и нормализация битого снимка, помощники `FindSpawnSystemIndex`/`TryCreateSpawnState`.
- `tests/UnitTests/CompanionChatSchedulerTests.cs` — 11 тестов: одинаковый сид → одинаковые тексты и тайминги; первая задержка 6–14 с и интервалы 18–45 с; `active=false` замораживает время/затухание/выдачу; `Notify` сразу и затем зазор ≥ 8 с; очередь ≤ 3 и слив по одной реплике за зазор; `OnLine` чистит пробелы, игнорирует пустое/запрещённое, режет длинное до ≤ 160 с «…»; затухание в последние 2 с и исчезновение через 8 с; тяжёлый `Notify` каждую секунду 150 с — зазоры ≥ 8 с, ≤ 19 реплик, очередь ≤ 3; `Configure` сбрасывает состояние и совпадает со свежим планировщиком; `NaN`/отрицательные/`∞` дельты и неизвестный тег безопасны и детерминированы; конструктор по умолчанию и пользовательский генератор.

Итог прогона: **32/32 новых теста зелёные** (`dotnet test tests/UnitTests/UnitTests.csproj --filter "FullyQualifiedName~Companion"` → 32 passed, 0 failed, ~300 мс). Полный прогон существующих тестов — см. §7.

---

## 7. Проверка и результаты

### 7.1. Сборка и тесты

| Проверка | Результат |
|---|---|
| `dotnet build DarkSpace.sln -v q` | **0 предупреждений / 0 ошибок** (финальная сборка после стабилизации параллельных агентов; `DarkSpace.Core.csproj` и `DarkSpace.csproj` по отдельности — тоже 0/0, включая временный стенд). |
| `dotnet test tests/UnitTests/UnitTests.csproj --filter "FullyQualifiedName~Companion"` | 32 passed / 0 failed / 0 skipped. |
| `dotnet test tests/UnitTests/UnitTests.csproj` (полный) | **1122 passed / 0 failed / 0 skipped** (существующие + 32 новых `Companion*` + тесты параллельных агентов; в процессе работы сборка кратковременно падала из-за незавершённых чужих `Minigames*/ArcadePanel/StationHubView.Emotes` — после их стабилизации всё зелёное). |
| `dotnet test tests/IntegrationTests/IntegrationTests.csproj` | 22 passed / 0 failed. |

### 7.2. Оконный стенд (`zz_fan_harness.cs/.tscn`, временные, удалены)

Стенд: процедурная комната «буфет-тест» (пол, стены, ящики, бочки, вывеска), простой оранжевый «колобок-игрок», идущий по дуге ~6 м за 18 с, `FanCompanionEncounter` с завербованным состоянием (реальная `FanCompanionView` следует за игроком), `FanCompanionOverlay` на `CanvasLayer` 20; отдельный логический `FanCompanionEncounter` (скрытый) проверяет спавн → подход → `Interact` → вербовку → следование; подписи `LineShown` фиксируют выдачу реплик. Запуск: `tools\run-game.cmd res://zz_fan_harness.tscn --write-movie <avi> --fixed-fps 30 --quit-after 700` (ANGLE/D3D11, `gl_compatibility`, 1280×960, 540 кадров = 18 с).

| Проверка | Результат |
|---|---|
| Логика стенда | `spawn=1 nonSpawn=0 hideout=bar_barrels room=bar spot=за бочками у стены буфета`; промпт до вербовки `[E] Познакомиться: фанат Архитектора`; `interacted=True recruited=True followDist=1.662 failures=0`; в конце `maxFollowDist=1.59 logicFailures=0`. |
| Детерминизм/реплики | 12 пар `GenerateLine` двух экземпляров совпали, длины 20–160; первая реплика вербовки (36 символов): «Капитан а где у корабля педаль газа.»; длинная строка (123 символа) обрезана/перенесена. |
| Чат-оверлей | Реплика 1 выдана в t=0.13 с (сразу по `OnLine`); `Notify("fuel_low")` в t=4.5 встал в очередь и выдан в t=8.12 с (зазор 8 с); длинная ручная реплика в t=8.6 встала в очередь и выдана в t=16.13 с (зазор 8 с); затухание заметно к 7 с. |
| Следование | Дистанция до игрока на ходу 1.49–1.58 м (макс. 1.59 м), плавное следование за 18 с без рывков/телепортов. |
| Movie Maker | Полный прогон: AVI 1280×960, 30 fps, **540 кадров**, 18.0 с, ≈55 МБ; в логе **0 `SHADER ERROR` / `SCRIPT ERROR` / `ERROR` / исключений** (только штатное предупреждение RDP о переходе на ANGLE). После финальной правки плаката (увеличен и продублирован надписью на обороте) выполнен контрольный прогон того же стенда на 120 кадров (`--quit-after 120`): 0 ошибок, кадр `t=2.5` осмотрен — надпись «АРХИТЕКТОР №1» читается с оборота. |
| Визуальный осмотр кадров | `t=0.5/2.5/7.0/8.4/16.4`: жёлто-оранжевый «колобок-фанат» (палитра варианта 2: жёлтое тело, фиолетовая кепка с пропеллером) с антенной, рюкзаком и флажком, поднятой рукой с оранжевым надувным пальцем и плакатом «АРХИТЕКТОР №1» (надпись видна и с оборота — камера от третьего лица видит спину); фанат идёт позади игрока, ноги/руки анимированы; PS1-оверлей: иконка-колобок в кепке, «Фанат», текст в 1–2 строки, оранжевая рамка, затухание к концу жизни; длинная реплика переносится на 2 строки с «…»; в кадре 8.4 видна вторая реплика (событие из очереди). |

Временные файлы `zz_fan_harness.cs`, `zz_fan_harness.tscn`, `zz_fan_*` (лог, AVI, кадры, консольный пробник в `%TEMP%\opencode`) удалены после проверки.

### 7.3. Производительность

- Генерация: 2000 реплик по всем контекстам — 31 мс в консольном замере (≈0.016 мс/реплика); первичное ленивое построение 11 цепей — единицы миллисекунд при первом обращении.
- Планировщик чата: O(1) на `Pump` (пара ветвлений; при активной строке — только сложение/сравнение), генерация текста только в момент выдачи (не чаще 1 раза в 8 с), очередь ограничена 3 элементами.
- `FanCompanionOverlay`: перерисовка только при видимой/меняющейся строке, `_Draw` — рамка, иконка (кружки/прямоугольники) и 2–3 строки текста; ввод не перехватывает.
- `FanCompanionView`: ~45 примитивов и 3 `Label3D`, без коллайдеров, света, шейдеров и `SubViewport`; в `_Process`/`Tick` — только тригонометрия и присваивание трансформов, без аллокаций; `FanCompanionEncounter` добавляет O(1) вычислений дистанции на кадр.
- Ядро не использует `System.Random`, `DateTime`, `CurrentCulture`; новые файлы не меняют существующие системы и снимок мира.

---

## 8. Открытые вопросы

1. **Персистентность:** добавить `FanCompanionState` в `GameContext`/`SaveGame` (4 поля снимка) или оставить `user://fan_companion.json`? Нужно решить до релиза, чтобы вербовка переживала «Продолжить».
2. **Точка спавна в хабе:** 12 тайников заданы по координатам из `docs/station-hub-world.md`; после финальной расстановки мебели в `StationHubView.Rooms.cs` стоит визуально проверить, что фанат не торчит из бочки/шкафчика/скамьи (координаты легко поправить в таблице `Hideouts`).
3. **Интеграция `E`:** динамический `HubInteractable` `npc:fan` (рекомендуется) vs отдельный ввод в родителе; при добавлении в хаб нужно не забыть `GameContext.FanCompanion = encounter.State` после `Interact` и `UpdateFanInteractable()` после вербовки.
4. **Мультиплеер:** один фанат на команду (общий для всех, системные сообщения в чат) или у каждого игрока свой локальный? Сейчас — локальный и без сети; при желании хостовой синхронизации нужны новые системные сообщения/события (вне MVP).
5. **Голос/звук:** `AudioDirector.PlayVoiceBlip` (писк-«бульканье») можно привязать к появлению строки в `CrewOverlay`/оверлее; сейчас звука нет.
6. **Геймпад/подсказка:** промпт `npc:fan` использует общий `HubInteractable.Prompt` (`[E] …`) и глиф `Controls.Glyph(UiInteract)` хаба автоматически; отдельная подсказка не требуется.
7. **Контент:** расширить корпус (диалог-викторина с вопросами и ответами, реакция на конкретных NPC/буфет/рынок/миссию), добавить редкие «особые» реплики-пасхалки, не ломая детерминизм (отдельные ручные пулы с приоритетом).
8. **Гайд:** добавить статью/слух в `GuideContent.cs` (текст в §5.5) и, при желании, строку в слухи бармена (`StationNpcCatalog`), когда родитель будет править эти файлы.
9. **Локализация:** корпус и реплики сейчас русскоязычные (как и весь остальной UI игры); при появлении других языков потребуется отдельный корпус на язык и выбор по настройке.
10. **Баланс навязчивости:** текущие 18–45 с болтовни и 8 с зазор — стартовые; при желании добавить пользовательскую настройку «болтливость фаната» или отключение авточата в настройках.
