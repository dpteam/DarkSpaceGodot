# Dark Space — взаимодействие с NPC: Phase 0 (чат, голос, жесты)

**Дата:** 2026-12-17
**Статус:** Phase 0 реализована изолированно в `src/Core/Interaction/**`
(namespace `DarkSpace.Core.Interaction`). В UI, сеть, `WorldSimulation`, снимок, golden,
`SaveGame` и микрофон **не интегрирована**; существующие файлы ядра и документов не менялись.
**Основание:** `ROADMAP.md` («Чат в сингле для команд/читов и разговора с NPC»,
«NPC реагируют на чат и голос», «Голосовое взаимодействие (микрофон)», «Жесты и язык тела»),
`docs/law-npc-phase0.md`, `docs/sandbox-phase0.md`, `docs/tts-phase0.md`,
`docs/alien-language-phase0.md`, `AGENT.md`.

---

## 1. Назначение и границы фазы

Phase 0 даёт автономное детерминированное ядро разговора с NPC и команд одиночного чата:

1. **Чат с NPC** — 18 намерений, разбор русского/английского текста (ключевые слова,
   вежливость, капс, эмодзи, сленг), ответ NPC с эмоцией, тоном и эффектами
   (доверие/страх/уважение/тревога/розыск/торговля/миссия/слухи/подсказки), реакция
   свидетелей и толпы как данные.
2. **Сингл-команды** — каталог `/help /give /spawn /sandbox /mission /tp /weather /time
   /seed /achievement /clear`, разбор, права (игрок/хост/админ/разработчик из ролей
   песочницы), подтверждения, аудит и отказ с причиной. **Команды не выполняются**:
   это контракты для будущей интеграции.
3. **Голос/тон** — `VoiceTone` (громкость, высота, темп, шёпот/крик/смех/рычание/спокойно),
   `NpcHearingModel` (дистанция, окклюзия, стены, вакуум, шлем, радио, HRTF, разборчивость)
   и `NpcVoiceReaction` (крик пугает/зовёт охрану, шёпот даёт скрытность, спокойная речь —
   доверие, смех/рычание меняют эмоцию).
4. **Жесты** — 12 жестов, культурная матрица (у одной культуры жест — приветствие,
   у другой — оскорбление), контекст (торговля/бой/храм/похороны/формальность), источник
   (колесо эмоций/геймпад/тач/камера/чат), ответный жест NPC и последствия.
5. **Состояние** — `NpcInteractionResult`, `NpcInteractionState`, `NpcInteractionSaveState`
   (JSON schema 1), клампы и устойчивость к битым данным.

**В эту фазу НЕ входит:**

- экран/окно чата, HUD, колесо эмоций, ввод с клавиатуры/геймпада/тача;
- микрофон, push-to-talk, запись/индикатор, STT и распознавание речи;
- 3D-анимации, скелет, мимика, синхронизация жестов в сети;
- озвучка (TTS) и инопланетный синтез — только сиды/теги/стиль для будущих адаптеров;
- реальные сделки, миссии, цены, розыск, стража и погони в симуляции;
- снимок мира, golden, сеть, `SaveGame` и серверные сейвы;
- A-Life/фракционные войны и полноценная политика (отдельные фазы).

---

## 2. Файлы и типы

| Файл | Основные типы |
|---|---|
| `InteractionEnums.cs` | `NpcChatIntent` (18), `ChatLanguage`, `InteractionFaithStance`, `VoiceStyle`, `GestureCulture`, `NpcGestureKind` (12), `GestureMeaning`, `GestureSource`, `GestureSituation`, `NpcInteractionSource`, `InteractionCommandKind`, `InteractionAccessLevel`, `InteractionActorFlag`, `InteractionCommandStatus`, `InteractionDenialReason` |
| `InteractionSeeds.cs` | `InteractionSeedPurpose`, `InteractionSeeds` (`Root`, `For`, `Permille`, `Range`, `Mix`) |
| `InteractionJson.cs` | `InteractionJson` (`Options`, `NormalizeText`, `Clamp`, `CurrentSchemaVersion`) |
| `NpcChatParser.cs` | `NpcChatParseResult`, `NpcChatParser` (`Parse`, `IsQuestion`, `DetectLanguage`, `IsShout`, `HasEmoji`, `IsSlang`) |
| `NpcChatInteraction.cs` | `NpcChatContext`, `NpcChatInteraction` (`Evaluate` по намерению и по результату парсера) |
| `NpcVoiceInteraction.cs` | `VoiceTone`, `NpcHearingModel`, `NpcVoiceReaction` |
| `NpcGestureInteraction.cs` | `NpcGestureDefinition`, `NpcGestureCatalog`, `NpcGestureInterpreter` (матрица, `Interpret`, `Evaluate`, `CultureForRace`, `CultureFor`) |
| `NpcInteractionCommands.cs` | `InteractionActor`, `InteractionRoles`, `InteractionCommandDefinition`, `InteractionCommandCatalog`, `InteractionCommandParseResult`, `InteractionCommandParser`, `InteractionCommandContext`, `InteractionAuditEntry`, `InteractionAuditLog`, `InteractionCommandResult`, `InteractionCommandService` |
| `NpcInteractionTypes.cs` | `NpcInteractionEffect`, `NpcCrowdReaction`, `NpcInteractionLine`, `NpcInteractionLinks`, `NpcInteractionResult`, `NpcHearingContext`, `NpcHearingResult`, `NpcVoiceReactionResult`, `GestureContext`, `GestureInterpretation` |
| `NpcInteractionState.cs` | `NpcInteractionHistoryEntry`, `NpcInteractionState`, `NpcInteractionSaveState` |

Тесты: `tests/UnitTests/NpcInteractionTestKit.cs` и пять файлов `NpcInteraction*Tests.cs`
(79 тестовых случаев).

---

## 3. Чат с NPC

### 3.1. Разбор текста (`NpcChatParser`)

Парсер культуронезависим, не использует ГПСЧ/часы и никогда не бросает исключение:

- **Нормализация:** trim, схлопывание пробелов, нижний регистр для сопоставления.
- **Намерение:** правила «ключевые слова → вес» (фраза + шаблон), берётся максимальный вес;
  при равенстве выигрывает правило, объявленное раньше. Неизвестный текст — `Unknown`.
- **Вопрос:** `?` или вопросительное слово (`как/где/что/…`, `how/what/where/…`).
- **Вежливость:** +200 за `пожалуйста/спасибо/please/thanks/…`, −300 за грубость,
  +30 за `вы/you`, −20 за `ты`, −150 за капс; кламп −1000…+1000.
- **Капс:** ≥ 4 букв и ≥ 70 % заглавных.
- **Эмодзи:** Unicode-диапазоны и текстовые смайлики (`:)`, `;)`, `:D`, `))` и т.п.).
- **Сленг:** `чувак/бро/хайп/чилл/lol/bruh/dude/…`.
- **Язык:** кириллица/латиница → `Russian`, `English`, `Mixed`, `Unknown`.

Уверенность = `clamp(200 + bestScore/2, 50, 1000)`; для вопроса без ключевых слов — 350.

### 3.2. Ответ (`NpcChatInteraction.Evaluate`)

Вход: профиль NPC (`DarkSpace.Core.Npc`), намерение (или `NpcChatParseResult`) и
`NpcChatContext`. Выход: `NpcInteractionResult`.

Контекст: имя игрока, мир/секунда, отношение, доверие, страх, розыск, отношение расы,
общая вера и ступень веры игрока, храм/похороны, свидетели/толпа/камера, оружие,
разборчивость языка, переводчик, место (станция/поселение/поверхность) и уклад поселения.

Порядок:

1. **Понимание:** `comprehension` из контекста; инопланетная раса без переводчика
   ограничивается 180, с переводчиком — не ниже 850; ксенофобия и низкая репутация
   снижают. При `< 350` NPC не понимает: ответ `Wary`, пустые эффекты, `TranslatorRequired`.
2. **Базовая реакция:** `NpcReactionRules.Resolve` (репутация, розыск, оружие, отношения рас,
   ксенофобия, юмор) даёт стартовый тип и тон.
3. **Намерение** переопределяет тип/эмоцию и добавляет эффекты:

| Намерение | Основная логика |
|---|---|
| `Greeting` | доверие +30; дружелюбный/спокойный тон |
| `Question` | curiosity ≥ 55 или доверие ≥ 0 → подсказка; иначе настороженность |
| `Help` | при розыске ≥ 3 отказ и обрыв; иначе помощь при репутации/медик/инженер/курьер/страж/бармен |
| `Trade` | при розыске ≥ 3 отказ; иначе скидка от жадности/репутации/доверия/ксенофобии (0…350, торговец +40) |
| `Threat` | страх +200, доверие −200, уважение −150, тревога +250; агрессия ≥ 60 или страх ≥ 400 → `Hostile`, иначе `Fearful`; охрана; розыск при свидетелях |
| `Insult` | доверие −180, уважение −250, тревога +150; юмор ≥ 60 → `Mocking`, агрессия ≥ 55 → `Hostile`, иначе `Suspicious` |
| `Joke` | юмор ≥ 55 или весёлое настроение → `Friendly` (+доверие); иначе `Mocking`; на похоронах — неуважение |
| `Flirt` | общительность ≥ 55, ксенофобия < 65 и розыск < 3 → дружелюбие; иначе насмешка; при общей вере и набожности — минус уважение |
| `Compliment` | доверие +80, уважение +90; ксенофобия ≥ 65 → подозрение; общая вера +40 уважения |
| `Apology` | при розыске ≥ 3 подозрение; иначе доверие +120, уважение +60, страх −50 |
| `Introduce` | доверие +80, уважение +50; при розыске ≥ 3 настороженность |
| `AskDirections` | при розыске ≥ 3 отказ; иначе подсказка и +20 доверия |
| `News` | новость, +30 доверия, слух расходится |
| `Rumors` | при доверии/репутации ≥ 0 слух и +40 доверия; иначе отказ |
| `Offer` | при розыске ≥ 2 отказ; при доверии ≥ 150 или репутации ≥ 200 миссия и награда 500…1800 ‰ |
| `Refusal` | доверие −60, уважение −40; при розыске тревога +80 |
| `Command` | страх ≥ 450, дисциплина ≥ 60 при репутации ≥ 0 или лояльность ≥ 65 при репутации ≥ 200 → подчинение; иначе враждебность и тревога; при розыске ≥ 3 охрана |
| `Unknown` | настороженность, доверие −10 |

4. **Модификаторы контекста:** оружие (+страх, −доверие, +тревога), храм и оскорбление/
   угроза (−уважение, +тревога, розыск), общая вера и извинение/комплимент/знакомство
   (+уважение, +доверие), еретик при набожном NPC (−доверие), похороны (шутка — неуважение).
5. **Толпа:** угроза/оскорбление/команда или тревога ≥ 150 считаются активностью;
   паника — угроза или страх ≥ 100 при свидетелях, охрана — при панике/камере/флаге.
6. **Реплики:** 2–3 строки (основной ответ, последствие, подсказка/слух/новость/миссия).
   Выбор — `InteractionSeeds.For(root, ChatResponse, key, second, …)`.

`NpcInteractionResult` содержит намерение, источник, тип реакции, эмоцию, тон, реплики,
эффекты, толпу, ссылки на язык/переводчик/TTS, понимание, `Accepted`, `DecisionHash`,
ответный жест (для жестов) и машинное `Summary`.

---

## 4. Голос и слух

### 4.1. `VoiceTone`

Поля: `Volume01` 0…1, `Pitch` −1…+1, `Tempo` 0.5…2, `Style`. Пресеты: `Calm`, `Whisper`,
`Shout`, `Laugh`, `Growl`. `IsShout` — стиль «крик» или громкость ≥ 0.85;
`IsWhisper` — стиль «шёпот» или громкость ≤ 0.2.

### 4.2. `NpcHearingModel.Evaluate`

- Дальность стиля: шёпот 4 м, спокойно 18 м, рычание 12 м, смех 30 м, крик 55 м;
  масштаб `0.55 + 0.9 × volume`.
- Затухание по дистанции `1 / (1 + (d / (range/3))²)`.
- Окклюзия `1 − 0.85 × clamp(occlusion + 0.18 × walls)`.
- Вакуум: без радио и шлема звук не доходит; радио — маршрут `Radio`;
  шлем — структурные колебания корпуса (`HullStructural`).
- Шлем говорящего/слушателя, фоновый шум, слух NPC и разборчивость языка уменьшают clarity.
- HRTF: `HrtfSpatializer.Compute` даёт `DistanceGain` и `AirCutoffHz` для будущего микшера;
  при `HrtfEnabled = false` используется обход.
- Результат: `Audible`, `Clarity01`, `EffectiveVolume01`, `RangeMeters`, `DistanceGain01`,
  `OcclusionGain01`, `Route`, `HrtfDistanceGain01`, `AirCutoffHz`, `Summary`.

### 4.3. `NpcVoiceReaction.Evaluate`

Стиль отображается в намерение: крик/рычание → `Threat`, смех → `Joke`, шёпот → `Offer`,
спокойно → `Greeting`; затем вызывается `NpcChatInteraction`. Дополнительно:

| Стиль | Эффект |
|---|---|
| `Shout` | тревога +250, страх +200, доверие −100; охрана при свидетелях; розыск при публике |
| `Growl` | тревога +150, страх +250, доверие −80 |
| `Laugh` | доверие +80, страх −50 |
| `Whisper` | скрытность `clarity × 1000`, тревога −100; при clarity ≥ 0.3 доверие +40 |
| `Calm` | доверие +50 |

Если NPC не слышит — `Heard = false`, `Chat = null`, без эффектов.

---

## 5. Жесты и культурная матрица

`NpcGestureCatalog` — 12 жестов: махнуть, указать, поклониться, большой палец, погрозить,
танец, крест, пожать плечами, сесть, лечь, отдать честь, отдать предмет.

`NpcGestureInterpreter.CultureForRace(index)` — `((index % 5) + 5) % 5`;
`CultureFor(уклад)` отображает `Clan → Nomadic`, `Guild/Corporate → Mercantile`,
`Theocracy/Collective → Devout`, `Caste → Martial`, `Nomadic → Nomadic`, иначе `Frontier`.

Примеры матрицы:

| Жест | `Frontier` | `Martial` | `Devout` | `Mercantile` | `Nomadic` |
|---|---|---|---|---|---|
| Большой палец | дружелюбие | дружелюбие | **оскорбление** | дружелюбие | дружелюбие |
| Танец | дружелюбие | насмешка | **оскорбление** | насмешка | **священный** |
| Сесть | нейтрально | нейтрально | **неуважение** | нейтрально | нейтрально |
| Лечь | нейтрально | оскорбление | оскорбление | оскорбление | нейтрально |
| Крест | священный | нейтрально | священный | нейтрально | священный |

Контекст переопределяет смысл: на похоронах махать/танцевать/большой палец — неуважение,
крест/поклон/честь — уважение; в храме танец/большой палец/сидеть/лежать — оскорбление;
в бою поклон/сидеть/лежать — слабость, большой палец — насмешка; на торге протянутый
предмет — предложение; на церемонии сидеть/лежать — неуважение.

`Interpret` возвращает смысл и дельты (`Respect/Trust/Fear/Alert/Wanted`), флаги
`IsInsult/IsRespectful` и причину. `Evaluate` добавляет ответный жест
(`Wave/Bow/ThumbsUp/Threaten/Cross/GiveItem/Shrug/Point`), реплики, эмоцию, толпу и
`NpcInteractionResult`. Публичное оскорбление/угроза при свидетелях повышают розыск.

---

## 6. Сингл-команды

### 6.1. Каталог

| Команда | Алиасы | Доступ | Песочница | Подтверждение | Аргументы |
|---|---|---|---|---|---|
| `/help` | `помощь`, `?`, `h` | игрок | — | — | `[команда]` |
| `/give` | `дать`, `выдать` | хост | да (`SpawnItems`) | да | `<предмет> [кол-во]` |
| `/spawn` | `спавн`, `заспавнить` | админ | да (`Spawn*`) | да | `<объект>` |
| `/sandbox` | `песочница` | хост | — | да | `[on/off]` |
| `/mission` | `миссия`, `контракт` | хост | да (`AnyMission`) | да | `<id>` |
| `/tp` | `телепорт`, `тп` | админ | да (`Teleport`) | да | `<цель>` |
| `/weather` | `погода` | админ | — | — | `<тип>` |
| `/time` | `время` | хост | да (`TimeAcceleration`) | — | `<час 0…23>` |
| `/seed` | `сид` | игрок | — | — | — |
| `/achievement` | `достижение`, `ачивка` | админ | — | да | `<id>` |
| `/clear` | `очистить`, `cls` | игрок | — | — | — |

В одиночной игре обычный игрок получает уровень хоста (как в песочнице), но
`/achievement` всё равно требует администратора, чтобы не ломать прогресс.

### 6.2. Проверка

`InteractionCommandService.Evaluate` выполняет по порядку: разбор → аргументы → роль →
включённая песочница → флаг функции → подтверждение. Результат:
`InteractionCommandStatus.Denied | ConfirmationRequired | Allowed` и
`InteractionDenialReason` (`NotACommand`, `UnknownCommand`, `InvalidArguments`,
`NotEnoughRights`, `SandboxDisabled`, `FeatureNotAllowed`, `ConfirmationRequired`).
Каждая проверка пишет `InteractionAuditEntry` в `InteractionAuditLog`
(до 1024 записей): время, актор, роль, команда, аргументы, флаг, причина и мировой сид.

**Команды не выполняются**: даже при `Allowed` сервис только разрешает будущую операцию.

---

## 7. Состояние и JSON

`NpcInteractionState` хранит для NPC: `Trust`, `Fear`, `Respect` (−1000…+1000),
`Alert` (0…1000), `WantedLevel` (0…6), `TradeDiscountPermille` (0…500), число ходов,
последние намерение/эмоцию/источник/хеш и историю до 32 записей.

`Apply(result, second)`:

- складывает дельты с клампами;
- скидка обновляется, если новый эффект её даёт;
- `CallsGuards` поднимает тревогу минимум до 500;
- увеличивает ходы, пишет историю, обрезает её;
- нормализует состояние.

`NpcInteractionSaveState` — JSON schema 1, camelCase, перечисления строками,
комментарии/висячие запятые допускаются при чтении. `Normalize`:

- null-коллекции → пустые;
- состояния без `NpcId` и дубликаты отбрасываются;
- клампы всех полей и истории;
- сортировка по `NpcId`, лимит 256 состояний (лишние старые отбрасываются);
- чужая версия схемы → `InvalidDataException`, `TryFromJson` возвращает `false`.

---

## 8. Примеры API

```csharp
using DarkSpace.Core.Interaction;
using DarkSpace.Core.Npc;

NpcProfile npc = NpcProfileGenerator.Generate(new NpcGenerationRequest
{
    WorldSeed = 12345UL,
    Faction = DarkSpace.Core.Factions.FactionId.FreeTradersGuild,
    NpcSeed = 42UL,
});

NpcChatParseResult parse = NpcChatParser.Parse("Здравствуйте! Помогите, пожалуйста, найти док.");
var answerContext = new NpcChatContext
{
    PlayerName = "Иван",
    WorldSeed = 12345UL,
    Second = 100,
    PlayerStanding = 250,
    PlayerTrust = 200,
    Witnesses = 2,
};
NpcInteractionResult answer = NpcChatInteraction.Evaluate(npc, parse, answerContext);

var state = NpcInteractionState.Create(npc.NpcId);
state.Apply(answer, 100);
string json = NpcInteractionSaveState.ToJson(new NpcInteractionSaveState
{
    States = { state },
});
```

```csharp
using DarkSpace.Core.Audio;
using DarkSpace.Core.Interaction;

NpcHearingResult hearing = NpcHearingModel.Evaluate(
    VoiceTone.Shout,
    new NpcHearingContext
    {
        DistanceMeters = 6,
        Occlusion01 = 0.2,
        IsVacuum = false,
    });
NpcVoiceReactionResult voice = NpcVoiceReaction.Evaluate(npc, VoiceTone.Shout, hearing, answerContext);
```

```csharp
using DarkSpace.Core.Interaction;
using DarkSpace.Core.Sandbox;

var commands = new InteractionCommandService();
InteractionCommandResult result = commands.Evaluate(
    "/give gold 5",
    InteractionActor.Host(),
    new InteractionCommandContext
    {
        GameSecond = 500,
        SandboxEnabled = true,
        Confirmed = true,
        EnabledFeatures = SandboxFeature.All,
    });
// result.Allowed == true, result.Status == Allowed, commands.Audit.Last != null
```

---

## 9. Детерминизм и запрещённые API

- Нет `DateTime.Now/UtcNow`, `DateTimeOffset.Now/UtcNow`, `System.Random`, `new Random(`,
  `Random.Shared`, `Guid.NewGuid`, `GetHashCode`, `using Godot` в `src/Core/Interaction/**`
  (проверяется тестом).
- Время передаётся явно (`Second`/`GameSecond`), решения — `InteractionSeeds` (SplitMix64)
  от `(worldSeed, purpose, key, epoch, index)`.
- `NpcInteractionResult.DecisionHash` воспроизводим при одинаковом профиле и контексте.

---

## 10. Что дальше (следующие фазы)

1. **Чат/UI:** окно чата в сингле, каналы `Local/Crew`, автодополнение команд, история,
   подсказки, горячие клавиши; команды подключаются к существующим сервисам песочницы
   только после проверки прав и подтверждения.
2. **NPC и мир:** передача `NpcInteractionResult` в `WorldSimulation`/A-Life, реальные
   изменения доверия/розыска/цен/миссии, реакция толпы на станции, память NPC.
3. **Микрофон:** push-to-talk, индикатор, локальная энергия/интонация без облака,
   затем опциональный STT; `NpcHearingModel` уже даёт дистанцию/окклюзию/вакуум/HRTF.
4. **TTS:** `NpcInteractionLinks.TtsVoiceSeed` и `SuggestedVoiceStyle` передаются в
   `src/Core/Audio/Tts` (`SpeechRequest`/`VoiceProfile`), озвучка реплик и эмоций.
5. **Языки:** `NpcInteractionLinks.LanguageTag`/`TranslatorRequired`/`TranslationPermille`
   связываются с `src/Core/AlienLanguage` и переводчиком; инопланетные NPC говорят на
   своём языке, понимание зависит от переводчика и репутации.
6. **Жесты:** колесо эмоций/геймпад/тач/камера, 3D-анимации, ответные жесты NPC,
   синхронизация в коопе; культурная матрица расширяется по расам.
7. **Розыск/право:** `WantedDelta`/`AlertDelta`/`CallsGuards` подключаются к
   `src/Core/Law/WantedSystem` и станционным инцидентам; свидетели/камеры/юрисдикции
   берутся из существующего ядра.
8. **Снимок/сейв/сеть:** `NpcInteractionSaveState` входит в `SaveGame` отдельной аддитивной
   секцией; снимок — новыми полями последними, golden ревьюится вручную.

---

## 11. Риски

- Числа Phase 0 (скидки, пороги доверия, дальность голоса, штрафы розыска) — стартовые;
  баланс проверяется в реальной петле «Смена → рейс».
- Матрица жестов и культурная привязка рас — упрощение; при добавлении рас потребуется
  явная таблица культур, а не `raceIndex % 5`.
- Религия представлена флагами (`SharesFaith`, `InteractionFaithStance`) без жёсткой
  зависимости от `DarkSpace.Core.Religion`; интеграция с реальными профилями веры — дальше.
- Команды намеренно не выполняются: до подключения к песочнице нельзя считать их
  готовыми читами; аудит — только данные в памяти.
- Шёпот/крик пока не связаны с реальным микрофоном и микшером; HRTF-параметры — контракт
  для будущего аудиослоя.