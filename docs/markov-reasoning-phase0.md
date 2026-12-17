# Dark Space — мысли NPC и разговоры: Phase 0 (MarkovReasoning)

**Дата:** 2026-12-17
**Статус:** Phase 0 реализована изолированно в `src/Core/MarkovReasoning/**`
(namespace `DarkSpace.Core.MarkovReasoning`). В `WorldSimulation`, снимок, golden, UI, сеть,
`SaveGame`, A-Life и аудиомикшер **не интегрирована**; существующие файлы ядра не менялись.
**Основание:** `ROADMAP.md` («MarkovReasoning — „мысли“ NPC на цепях Маркова»,
«Text Blobs и подслушивание разговоров NPC», «NPC реагируют на чат и голос»,
«Характеры и политика NPC»), `AGENT.md`, `docs/npc-interaction-phase0.md`,
`docs/alien-language-phase0.md`, `docs/law-npc-phase0.md`.

---

## 1. Назначение и границы фазы

Phase 0 даёт автономное детерминированное ядро «мыслей» и разговоров NPC:

1. **Корпуса** — 20 типов мыслей (быт, работа, вера, слухи, новости, страх, радость,
   агрессия, торговля, война, любовь, философия, сплетни, сны, пьяные, пропаганда,
   детские, племенные, машинные, скорбь). Корпус строится детерминированно от
   `(worldSeed, раса, фракция, культура, религия, архетип, личность, поселение, язык)`
   и **эволюционирует** от событий: новости, война, религия, рынок, бедствие, праздник,
   пропаганда, слух, сон, дорога, разговор, мутация/диалект.
2. **Цепи Маркова** — порядок 1–3, состояния/переходы/целые веса, явные стартовые и
   конечные состояния, сглаживание, откат контекста, контроль длины и повторов.
3. **Генератор мыслей** — тип по настроению/личности, тон, память, пары фраз,
   контроль качества и запасные фразы; мысль можно «подслушать» как текст.
4. **Разговоры NPC** — 2–3+ участника, тема, совместимость (раса/язык/вера/фракция/
   отношения/настроение/архетипы), очередь реплик, исходы и эффекты как данные.
5. **Планировщик** — кто с кем, когда и где говорит, с лимитами, приоритетами и кулдаунами.
6. **Text Blobs** — LOD облачков по дистанции, «…», приоритеты, лимит на экран,
   скрытие в бою/паузе/модалках, язык оригинала и перевод.
7. **Слышимость** — дистанция, стены/окклюзия, вакуум, шлем, толпа, HRTF-параметры
   (азимут/высота/дистанция/усиление/ФНЧ) и приоритеты голосов. Без реального аудио.
8. **Состояние** — `MarkovState`, JSON schema 1, клампы, устойчивость к битым данным.

**В эту фазу НЕ входит:**

- UI-облачка, 3D-позиционирование над головами, шрифты, вёрстка, анимации;
- реальный TTS/инопланетная озвучка и вызов `HrtfSpatializer` — только параметры;
- микрофон, STT, распознавание речи игрока;
- сеть, серверные сейвы, снимок мира, golden, `SaveGame`;
- фактическое изменение отношений/настроения/A-Life/СМИ/религии — только эффекты-данные;
- полноценная интеграция с переводами (`DarkSpace.Core.Language`) — только теги языков
  и перевод как строка, подготовленная вызывающим кодом;
- личные/секретные данные и «утечка» личного: корпуса строятся только из общих тем.

---

## 2. Файлы и типы

| Файл | Основные типы |
|---|---|
| `MarkovEnums.cs` | `MarkovThoughtKind` (20), `MarkovCorpusStyle` (10), `MarkovTone` (9), `ConversationTopic` (16), `ConversationOutcome` (8), `ConversationEffectKind` (8), `SpeechPlaceKind` (8), `BubbleLod` (4), `BubbleSuppressionReason` (8), `MarkovOrigin` (14), `AudioClarity` (5), `SpeechVolume` (5), `MarkovTextIssue` (флаги) |
| `MarkovSeeds.cs` | `MarkovSeedPurpose` (12), `MarkovSeeds` (`Root`, `For`, `Pair`, `Permille`, `Range`, `Mix`) |
| `MarkovText.cs` | `MarkovTextQuality`, `MarkovText` (`Normalize`, `Limit`, `Shorten`, `Tokenize`, `Capitalize`, `Finish`, `Key`, `HasLetters`, `Evaluate`, `IsAcceptable`) |
| `MarkovLexicon.cs` | `MarkovWordBank`, `MarkovLexicon` (слова/шаблоны по типам, стилевые частицы, диалект, сленг, мутации, запасные фразы) |
| `MarkovSpeakerContext.cs` | `MarkovSpeakerContext` (`CorpusKey`, `Style`, `PreferredKinds`, `ToneFor`, `MoodKind`, `Normalize`, `Clone`) |
| `MarkovCorpus.cs` | `MarkovPhrase`, `MarkovCorpusLimits`, `MarkovCorpus`, `MarkovEvolutionRequest`, `MarkovCorpusLibrary` (`Build`, `Learn`, `Evolve`, `KindsFor`, `Normalize`, `Trim`, `BuildChain`) |
| `MarkovChain.cs` | `MarkovChainOptions`, `MarkovChainEdge`, `MarkovChainNode`, `MarkovChain` (`Build`, `Train`, `Generate`, `GenerateTokens`, `StartNode`, `StartWeight`, `EndWeight`) |
| `ThoughtGenerator.cs` | `MarkovMemoryEntry`, `ThoughtMemory`, `MarkovGenerationRules`, `MarkovThoughtRequest`, `MarkovThought`, `ThoughtGenerator` (`Think`) |
| `NpcConversation.cs` | `ConversationParticipant`, `CompatibilityFactor`, `CompatibilityResult`, `ConversationCompatibility`, `ConversationRules`, `ConversationRequest`, `ConversationTurn`, `ConversationEffect`, `ConversationResult`, `NpcConversation.Run` |
| `ConversationScheduler.cs` | `ConversationSchedulerConfig`, `ConversationCandidate`, `ScheduledConversation`, `ConversationCooldown`, `ConversationSchedulerState`, `ConversationScheduler` (`Plan`, `RecordCompleted`, `IsReady`) |
| `SpeechBubble.cs` | `SpeechBubbleSettings`, `SpeechBubbleSource`, `SpeechBubbleContext`, `SpeechBubble`, `SpeechBubblePlan`, `SpeechBubbleModel` (`Plan`, `ResolveLod`) |
| `ProximityAudioModel.cs` | `AudioPoint`, `ProximityAudioContext`, `ProximityVoiceSource`, `ProximityVoiceResult`, `ProximityAudioPlan`, `ProximityAudioModel` (`EvaluateVoice`, `Evaluate`, `VolumeGain`, `ResolveClarity`) |
| `MarkovState.cs` | `MarkovState` (`ToJson`, `FromJson`, `TryFromJson`, `Clone`, `Normalize`, `GetOrCreateMemory`, `ToSchedulerState`, `ApplySchedulerState`) |

Тесты: `tests/UnitTests/MarkovTestKit.cs` и девять файлов `Markov*Tests.cs` — **79 тестовых
случаев** (корпуса, цепи, мысли, разговоры, планировщик, облачка, слышимость, JSON,
запрещённые API).

---

## 3. Детерминизм и сиды

Корневой сид:

```
root = SeedHelper.Combine(worldSeed, FNV1a("markov-reasoning"), contentVersion, rulesetVersion)
```

Сиды решений — stateless-функция:

```
For(root, purpose, key, epoch, index) =
    Mix(root ^ Mix(purpose + G)) ^ ... Mix(key + G) ... Mix(epoch + G) ... Mix(index + G)
```

где `G = 0x9E3779B97F4A7C15`, `Mix` — финализатор SplitMix64. Ключ корпуса
(`MarkovSpeakerContext.CorpusKey`) смешивает сид говорящего, расу (+FNV имени), фракцию,
культуру, религию, архетип, поселение, язык (+FNV тега) и 10 черт личности.
Настроение **не** входит в ключ: оно влияет на выбор мысли, а не на словарь.

Запрещено и проверяется тестом: `DateTime`, `DateTimeOffset`, `System.Random`,
`new Random(`, `Random.Shared`, `Guid`, `GetHashCode`, `Godot`, `Console.WriteLine`,
`Thread.Sleep`, `Stopwatch`, `Environment.TickCount`, `CultureInfo.CurrentCulture`,
`CultureInfo.CurrentUICulture`. Вся текстовая арифметика — инвариантная.

---

## 4. Корпуса

### 4.1. Типы и стили

20 типов: `Everyday, Work, Faith, Rumor, News, Fear, Joy, Aggression, Trade, War, Love,
Philosophy, Gossip, Dream, Drunk, Propaganda, Children, Tribal, Machine, Grief`.

10 стилей: `Terse, Plain, Formal, Poetic, Slangy, Archaic, Technical, Prophetic,
Childish, Military`.

Стиль выводится из архетипа (`Priest → Prophetic`, `Guard/Mercenary → Military`,
`Engineer/Scientist → Technical`, `Pirate/Smuggler/Barkeep → Slangy`, `Trader → Formal`,
`Courier/Dockworker → Terse`, `Colonist → Childish`), иначе — из черт
(набожность ≥ 65 → Archaic, дисциплина ≥ 70 → Formal, любопытство ≥ 70 → Poetic,
юмор ≥ 70 → Slangy, иначе Plain). `ForcedStyle` переопределяет вывод.

Стиль меняет фразу детерминированно: короткие рубленые фразы, канцелярские префиксы,
поэтические суффиксы, сленговые вставки, архаичные/пророческие/военные/детские
частицы, техническое «по показаниям».

### 4.2. Генерация

`MarkovCorpusLibrary.Build(context, limits)`:

1. `context.Normalize()`; лимиты нормализуются.
2. `PreferredKinds()` — базовые `Everyday, Work, Rumor` плюс типы по архетипу, чертам,
   настроению, фракции, религии и поселению (без дубликатов, порядок стабилен).
3. Для каждого типа: `seed = For(root, Corpus, CorpusKey, 0, kind)`, затем
   `DeterministicRandom` выбирает шаблон и слова; фраза проходит стиль и (с шансом 34 %)
   диалект культуры.
4. Число фраз: `5 + emphasis/12 + rand(0..4)`, кламп
   `[MinPhrasesPerKind; MaxPhrasesPerKind]` (по умолчанию 4…24, но 6…16 на практике).
   `emphasis` — профильная черта (вера/агрессия/жадность/юмор/любопытство/осторожность/
   лояльность).
5. Дубликаты отбрасываются по ключу `MarkovText.Key` (нижний регистр, слова через пробел).

Лимиты по умолчанию: `MinPhrasesPerKind = 4`, `MaxPhrasesPerKind = 24`,
`MaxKinds = 12`, `MaxPhraseLength = 160`.

### 4.3. Эволюция и обучение

`MarkovEvolutionRequest` содержит `WorldSeed, Second, Source, EventTag, Intensity, TargetKind`.
`Evolve` определяет затронутые типы:

| Источник | Типы |
|---|---|
| `News` | News, Rumor |
| `War` | War, Fear, News |
| `Religion` | Faith, Propaganda, Philosophy |
| `Conversation` | Everyday, Gossip, Rumor |
| `Market` | Trade, News |
| `Disaster` | Fear, Grief, Rumor |
| `Festival` | Joy, Love, Gossip |
| `Propaganda` | Propaganda, News |
| `Rumor` | Rumor, Gossip |
| `Dream` | Dream, Philosophy |
| `Travel` | News, Work |

Число новых фраз на тип: `1 + Intensity/400` (1–3). Режим выбирается сидом:
сленговая замена, диалектная вставка, усечение, фраза о событии с очищенным тегом
(`SanitizeTag`: буквы/цифры/пробел/дефис, до 32 символов). `Learn(text, kind, ...)`
добавляет готовую фразу (например, из разговора) с весом 90. Переполнение вытесняет
слабейшую фразу (минимальный вес, затем самая старая); `Generation++` при каждом
изменении. Повторный вызов с тем же сидом даёт тот же результат.

---

## 5. Цепи Маркова

- Порядок 1–3; состояние — контекст из `Order` предыдущих токенов, разделитель `\u001F`.
- Начало — маркер `^`, конец — `$`; стартовое состояние — контекст из маркеров начала.
- Наблюдение добавляет вес **1000**; повторное обучение увеличивает вес перехода.
- Словарь — порядок первого появления, без маркеров и дубликатов.
- Сглаживание `smoothingWeight` (0…8) добавляет виртуальную равномерную ветку с общим
  весом `smoothingWeight × |словарь|`; выбор целочисленный, без плавающей арифметики.
- Откат контекста: при отсутствии состояния контекст укорачивается справа налево
  с маркерами начала; если и это не помогло — генерация завершается.
- `AvoidImmediateRepeat` исключает повтор предыдущего токена; допускается только если
  это единственный переход (повтор лучше обрыва).
- `MarkovChainOptions`: `MinTokens` (3), `MaxTokens` (18), `SentenceCount` (1–2),
  `EndPunctuation`, `AllowBackoff`.

Выбор перехода:

```
nodeTotal = Σ весов переходов (без исключённого токена)
smoothTotal = smoothingWeight × max(1, |V|)
roll ∈ [0; nodeTotal + smoothTotal)
roll < nodeTotal → взвешенный переход; иначе → случайное слово словаря
```

`Generate` возвращает текст с заглавной буквой и завершающей пунктуацией.

---

## 6. Генератор мыслей

1. **Тип.** Если запрошен — используется он (даже если корпуса нет: сработает запасная
   фраза). Иначе: настроение (`Afraid → Fear`, `Angry → Aggression`, `Grieving → Grief`,
   `Cheerful → Joy`, `Awed → Faith`, `Suspicious → Rumor`, `Tired → Everyday`) с шансом
   `clamp(300 + MoodIntensity×5, 300, 900)`; иначе взвешенный выбор по предпочитаемым
   типам и чертам.
2. **Тон.** `ToneFor(kind, relation)`: агрессия → Aggressive, страх → Fearful, вера/
   пропаганда → Reverent, сплетни → Wry, сны/философия → Neutral, работа/торговля → Dry,
   любовь → Tender, радость → Warm; настроение и отношение к слушателю корректируют.
3. **Генерация.** Цепь строится по корпусу (порядок из запроса, сглаживание 1, если фраз
   меньше 5). До `MaxAttempts` (4) попыток; сид попытки:
   `For(root, Thought, Pair(CorpusKey, seed), Second, attempt×131 + kind)`.
4. **Контроль качества.** `MarkovText.Evaluate` (0…1000): длина, доля букв, «мусорные»
   токены без гласных, повторы соседних слов/триграмм, низкое разнообразие, завершающая
   пунктуация. Порог `MinQuality = 620`; текст не должен быть в памяти (последние 12).
5. **Пары фраз.** С шансом `PairChancePermille = 280` генерируются две фразы; вторая
   должна отличаться. `IsPaired` отражает результат.
6. **Память.** `ThoughtMemory` хранит до `Capacity` (12) фраз; дубликат переносится в
   конец с обновлением секунды. Память можно сохранить в `MarkovState`.
7. **Страховка.** Если цепь не дала приемлемого текста — берётся фраза корпуса (не из
   памяти) или безопасная фраза `MarkovLexicon.Fallback(kind, index)`. `FromFallback`
   помечает такой результат; пустых/мусорных реплик модуль не возвращает.

---

## 7. Разговоры NPC

### 7.1. Совместимость

Стартовый счёт **500**; факторы складываются, итог клампится 0…1000:

| Фактор | Вклад |
|---|---|
| Общий язык | +80 |
| Разные языки, есть переводчик | −50 |
| Разные языки, переводчика нет | −300 (понимание = false) |
| Одна раса | +60 |
| Чужая раса | `−(30 + средняя ксенофобия/4)` |
| Общая вера (индекс > 0) | +70 |
| Разные веры (обе > 0) | −50 |
| Одна фракция | +100 |
| Империя Зари ↔ Ржавые | −140 |
| Личные отношения | `среднее/5` (−200…+200) |
| Настроения | −90…+60 |
| Архетипы | −160…+50 |
| Разговорчивость | −100…+100 |

Порог содержательного разговора — 420, конфликта — 300.

### 7.2. Ход разговора

1. Совместимость группы = минимум по всем парам; понимание = общий язык у всех пар;
   наличие переводчика у любого участника включает перевод реплик.
2. Тема: запрошенная или взвешенная по месту (бар → сплетни, рынок → торговля, храм →
   вера, док → корабли, улица → слухи, корабль → работа, поверхность → погода),
   участникам (вера/новости/торговля) и совместимости (низкая → политика/война,
   высокая → семья/философия).
3. Число реплик: `[MinTurns; MaxTurns]` (2…6 по умолчанию), при конфликте — короче,
   без понимания и перевода — минимум.
4. Очередь: для двух участников — строгое чередование; для 3+ — взвешенный выбор
   (разговорчивость) с запретом двух реплик подряд от одного NPC.
5. Реплики генерируются `ThoughtGenerator` по типу, соответствующему теме; отношение
   участника влияет на тон. Без общего языка/переводчика `Understood = false`,
   перевода нет; переводчик заполняет `Translation` (текст-заглушка Phase 0).
6. Исход: `Hostile < 180`, `Tense < 300`, `Neutral < 420`, `Informative / Friendly /
   TradeAgreed / Romantic` по теме и счёту, `Awkward` без понимания.

### 7.3. Эффекты (данные)

- `RelationShift` — `(compatibility − 500)/5` на участника;
- `MoodShift` — отрицательный при счёте < 300, положительный при ≥ 700;
- `RumorSpread` — для тем «слухи/сплетни»;
- `NewsShare` + `ALifeSignal` — для «новости/слухи»;
- `TradeIntent` — торговля при счёте ≥ 520;
- `ConflictRisk` — враждебный/напряжённый исход;
- `TrustShift` — вера/философия при счёте ≥ 520.

Эффекты **не применяются**: это контракт для A-Life/СМИ/религии.

---

## 8. Планировщик разговоров

`ConversationCandidate`: `NpcId, Place, SocialDrive, Urgency, LastTalkSecond, Available,
PreferredTopic`. `Plan(second, candidates)`:

1. Отбрасываются занятые, с `SocialDrive < MinSocialDrive` и на кулдауне.
2. Пары — только в одном месте (если `RequireSamePlace`); очки:
   `driveA + driveB + urgencyA + urgencyB + 150` (одинаковая предпочтительная тема).
3. Сортировка: очки по убыванию, затем `NpcId` (детерминированный полный порядок).
4. Жадный выбор с лимитами: `MaxPerTick` (4), `MaxPerPlace` (2), один разговор на NPC
   за тик. Тема — предпочтение, иначе по месту.
5. `StartSecond = second + delay` (0…`MaxStartDelaySeconds`), сид — от пары NPC и секунды,
   длительность 10…30 с.
6. `RecordCompleted` ставит кулдаун (`CooldownSeconds = 240`) всем участникам;
   `IsReady` проверяет готовность. Состояние переносится в `MarkovState.Cooldowns`.

---

## 9. Text Blobs (облачка)

`SpeechBubbleModel.Plan(sources, context, settings)` — только данные.

- **LOD:** `Full ≤ 6 м`, `Dimmed ≤ 14 м`, `Ellipsis ≤ 26 м`, дальше `Hidden`.
- **Непрозрачность:** 1000 / 600 / 320 / 0 (настройки).
- **Текст:** Full — до 72 символов, Dimmed — до 34 (сокращение по границе слова и «…»),
  Ellipsis — только «…».
- **Язык:** понимание ниже порога 350 без перевода → «…»; перевод (готовый или через
  активный переводчик) выводится в `DisplayTranslation`, оригинал сохраняется в `Text`.
- **Приоритет:** `Priority + близость(0…200) + громкость/20 + 200` для важных;
  ниже `MinPriority = 60` скрывается (кроме важных).
- **Лимиты:** `MaxBubbles = 6`; один говорящий — одно облачко; лишние считаются
  `HiddenCount`; причина `ScreenLimit`.
- **Подавление:** смерть игрока → `PlayerDead`, модалка → `Modal`, пауза → `Paused`,
  бой → `Combat` (приоритет проверок именно такой).
- Угол (`BearingRad`) и дистанция считаются от слушателя; UI может использовать их для
  позиционирования, но сам UI в фазу не входит.

---

## 10. Слышимость и HRTF-параметры

`ProximityAudioModel.EvaluateVoice(source, context)`:

```
distance      = max(0.1, |listener − source|)
gain          = VolumeGain(volume) × refDistance / distance
VolumeGain    = Whisper 0.35, Quiet 0.6, Normal 1.0, Loud 1.6, Shout 2.4
стены         gain ×= 0.72^walls;          lowPass ×= 0.86^walls
окклюзия      gain ×= 1 − 0.65×occlusion;  lowPass ×= 1 − 0.55×occlusion
вакуум        gain ×= 0.002;               lowPass = min(lowPass, 280 Гц)
шлем          gain ×= 0.6;                 lowPass = min(lowPass, 2600 Гц)
радио         gain ×= 0.95;                lowPass = min(lowPass, 6000 Гц), стены/вакуум почти не влияют
шум           noise = ambientDb + 0.35 × crowdCount
речь          speechDb = 60 + 20·log10(gain)
SNR           = speechDb − noise
слышимость    = clamp((SNR + 15) × 20, 0…1000), не выше gain×1000
```

Разборчивость: `<60` или ФНЧ `<150` → Silent; `<250` → Unintelligible; `<500` или
ФНЧ `<1800` → Muffled; `<750` → Dull; иначе Clear. Приоритет:
`audibility × (300 + importance) / 1300`, затем поправка на понимание языка
`(400 + understanding) / 1400`. `Evaluate` сортирует голоса по приоритету (затем
дистанция, затем id), оставляет `MaxVoices` и считает `SuppressedCount`.

Возвращаемые HRTF-параметры: `AzimuthRad` (0 — вперёд, +π/2 — справа), `ElevationRad`,
`DistanceMeters`, `Gain`, `LowPassHz`; их можно передать в `HrtfSpatializer.Compute`
следующей фазой. Реального аудио нет.

---

## 11. JSON и сохранение

`MarkovState` (schema 1): `SchemaVersion, ContentVersion, RulesetVersion, WorldSeed,
CurrentSecond, TotalThoughts, TotalConversations, TotalMutations, Corpora, Memories,
Cooldowns`.

- JSON — camelCase, инвариантная культура, перечисления строками, комментарии/trailing
  commas допустимы, числа читаются из строк.
- `FromJson` бросает `InvalidDataException` на пустой/битый JSON, `null` и чужую версию
  схемы; `TryFromJson` возвращает `false`.
- `Normalize`: счётчики ≥ 0; корпуса нормализуются и ограничиваются
  `MaxCorpora = 64`, `MaxPhrasesPerCorpus = 96`; дубликаты типов и пустые корпуса
  отбрасываются; память — `MaxMemories = 64`, до `MaxMemoryEntries = 32` записей;
  кулдауны — до `MaxCooldowns = 4096`, дубликаты и отрицательные секунды чистятся.
- `GetOrCreateMemory` переиспользует память по `OwnerId`;
  `ToSchedulerState`/`ApplySchedulerState` переносят кулдауны и счётчик разговоров.

---

## 12. API (кратко)

```csharp
var context = new MarkovSpeakerContext
{
    WorldSeed = worldSeed,
    SpeakerSeed = npcSeed,
    RaceIndex = raceIndex,
    Faction = faction,
    CultureId = cultureId,
    ReligionId = religionId,
    Archetype = archetype,
    Traits = traits,
    Mood = mood,
    Settlement = settlement,
    LanguageId = languageId,
    LanguageTag = languageTag,
};

MarkovCorpusLibrary corpora = MarkovCorpusLibrary.Build(context);
corpora.Evolve(new MarkovEvolutionRequest
{
    WorldSeed = worldSeed,
    Second = second,
    Source = MarkovOrigin.News,
    EventTag = "блокада",
    Intensity = 700,
});

var thoughts = new ThoughtGenerator(corpora, memory);
MarkovThought thought = thoughts.Think(new MarkovThoughtRequest
{
    Speaker = context,
    Second = second,
    RelationToListener = relation,
    ChainOrder = 2,
});

CompatibilityResult compatibility = ConversationCompatibility.Compute(participantA, participantB);
ConversationResult conversation = NpcConversation.Run(request, libraries);

var scheduler = new ConversationScheduler(config, state);
IReadOnlyList<ScheduledConversation> plan = scheduler.Plan(second, candidates);
scheduler.RecordCompleted(plan[0], second + plan[0].DurationSeconds);

SpeechBubblePlan bubbles = SpeechBubbleModel.Plan(sources, viewContext, bubbleSettings);
ProximityAudioPlan voices = ProximityAudioModel.Evaluate(voiceSources, audioContext);

string json = MarkovState.ToJson(state);
MarkovState restored = MarkovState.FromJson(json);
```

---

## 13. Тесты

79 тестовых случаев, все зелёные:

- `MarkovCorpusTests` (12): детерминизм, влияние расы/культуры/личности, качество и
  уникальность фраз, лимиты, стили/архетипы, `ForcedStyle`, предпочитаемые типы,
  настроение, эволюция/детерминизм/тег, обучение, `Trim`/`Normalize`, карта источников.
- `MarkovChainTests` (12): порядки 1–3 и клампы, старт/конец, детерминизм, лимит токенов,
  стартовые переходы, точное воспроизведение обученной фразы, сглаживание, антиповтор,
  пустая цепь, откат, рост весов, игнор пустого текста, уникальность словаря/состояний.
- `MarkovThoughtTests` (11): детерминизм, разброс сидов, тип/качество/пунктуация, лимит
  слов, память и антиповтор, запасная фраза, влияние настроения, пары фраз, тон от
  отношения, память (дубликаты/ёмкость), клампы правил.
- `MarkovConversationTests` (13): совместимость (фракция/раса/язык/переводчик/клампы/
  настроения), детерминизм разговора, лимиты/чередование/антиповтор, темы и эффекты,
  торговля, язык/переводчик, запрет конфликта, три участника, ошибки входа.
- `MarkovSchedulerTests` (4): детерминизм и лимиты, приоритет срочности, кулдаун после
  завершения, место/занятость.
- `MarkovBubbleTests` (8): LOD, полный текст, сокращение, подавление (бой/пауза/модалка/
  смерть), лимит/дубликаты/приоритет, язык без перевода, перевод, угол.
- `MarkovProximityAudioTests` (7): разборчивость, дистанция/громкость, вакуум и радио,
  стены/шлем, толпа, азимут/высота, приоритеты и лимит голосов.
- `MarkovStateTests` (9): JSON round-trip, культурная независимость, чужая схема,
  битые данные, `TryFromJson`, дубликаты/пустые корпуса, клампы/лимиты/null-коллекции,
  память, кулдауны.
- `MarkovForbiddenApiTests` (3): запрещённые API, инвариантная культура, сиды.

---

## 14. План интеграции (следующие фазы)

1. **A-Life/фракции.** `ConversationEffect` → очередь событий мира: слухи, новости,
   сдвиги отношений/настроения, сигналы «здесь неспокойно»; войны/блокады пополняют
   корпуса через `Evolve`.
2. **СМИ (`src/Core/Media`).** Новости издания → `MarkovOrigin.News/Propaganda`;
   обратный поток: слухи из разговоров → черновики статей; темы и теги совместимы.
3. **Религия (`src/Core/Religion`).** `ReligionId` уже входит в ключ корпуса; обряды,
   праздники и расколы → `Evolve(Religion/Festival)`; проповеди — `Faith/Propaganda`.
4. **Языки (`src/Core/Language`).** `LanguageId/LanguageTag` — точки подключения:
   оригинал реплики генерируется в языке NPC, переводчик даёт `Translation`;
   инопланетные глифы могут отображаться в облачке как оригинал.
5. **Взаимодействие (`src/Core/Interaction`).** Текущий чат с игроком может вызывать
   `ThoughtGenerator` для ответа NPC; `SpeechBubble`/`ProximityAudioModel` дают данные
   для UI и HRTF; намерения игрока (угроза/шутка/торговля) меняют тон и эффекты.
6. **A-Life планировщик.** `ConversationScheduler` подключается к тику поселения/станции:
   кандидаты — NPC в местах, `Plan` → очередь разговоров, `RecordCompleted` → кулдауны.
7. **Снимок/golden/сеть.** `MarkovState` аддитивно добавляется в `SaveGame`/снимок;
   для сети — только эффекты и тексты реплик, без внутренних цепей (или с версией схемы).
8. **UI/3D/озвучка.** Облачка, шрифты, позиционирование, TTS и HRTF-микшер — отдельные
   фазы; ядро уже отдаёт LOD, приоритеты, азимут/высоту/ФНЧ/усиление.

---

## 15. Риски и ограничения

- **Качество языка.** Фразы строятся по шаблонам и цепи; возможны стилистически
  «рваные» фразы (порядок 1–2, короткие корпуса). Порог качества и запасные фразы
  снижают риск, но не заменяют ручную вычитку лора.
- **Размер состояния.** Корпуса и память ограничены; при большом числе NPC нужен
  бюджет на сохранение (сейчас `MaxCorpora=64`, `MaxPhrasesPerCorpus=96` на состояние).
- **Совместимость.** Формула совместимости — эвристика Phase 0; после интеграции с
  матрицей отношений рас/фракций вклады нужно пересмотреть.
- **Перевод.** `Translation` — заглушка (тот же текст); реальный перевод появится
  вместе с `DarkSpace.Core.Language`/переводчиками.
- **Аудио.** Модель не учитывает реверберацию помещения и доплер; параметры ФНЧ/усиления
  приближённые, требуют калибровки на слух после подключения `HrtfSpatializer`.
- **Производительность.** Цепь строится при каждой мысли; на больших корпусах нужен
  кэш по `(kind, order, revision)` — отмечено как будущая оптимизация, не входит в Phase 0.
- **Дублирование с существующим модулем.** В `src/Core/Companion/**` есть отдельный
  генератор фраз для companion-сценария; он не переиспользован и не изменён. При
  интеграции стоит решить, объединять ли цепи или оставить два независимых словаря.