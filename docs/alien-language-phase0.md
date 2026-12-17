# Dark Space — процедурные инопланетные языки, письменность и голоса: Phase 0

**Дата:** 2026-12-17
**Статус:** Phase 0 реализована как автономный детерминированный модуль `src/Core/Language/**`
(namespace `DarkSpace.Core.Language`). В UI/HUD, `WorldSimulation`, `SimulationSnapshot`, сейвы мира,
сеть, диалоги и аудио-движок **не интегрирована**; существующие файлы не изменялись.
**Основание:** `ROADMAP.md` («Процедурные инопланетные языки, шрифты и голоса»;
«Корабельный компьютер с TTS-озвучкой»), `AGENT.md`, `docs/planets-extra-phase0.md`,
`docs/religion-phase0.md`, `docs/player-editor.md` (палитры/процедурная графика),
`src/Core/Data/RaceData.cs`, `src/Core/Generation/RaceGenerator.cs`, `src/Core/Npc/**`.
**Область изменений:** только новые файлы `src/Core/Language/*.cs`, новые тесты
`tests/UnitTests/AlienLanguage*Tests.cs` (+ `AlienLanguageTestKit.cs`) и этот документ.

---

## 1. Назначение и границы фазы

Phase 0 даёт **один сид → согласованные язык, письменность и голос**:

- фонология: инвентарь гласных/согласных, слоговые формы CV/CVC/CCV/CCVC, допустимые кластеры,
  тональные системы, ударение, долгота;
- грамматика как данные: порядок слов, падежи и маркеры, артикли/частицы, вопрос/отрицание/время,
  порядок прилагательных, классы существительных;
- лексикон: 52 корня с русскими глоссами, 10 правил словообразования, имена рас/кораблей/станций/
  поселений/богов/предметов/языка/персонажей;
- 5 базовых фраз (приветствие, угроза, торговля, вопрос, благодарность) с русским переводом,
  подстрочником и фонемной строкой;
- письменность: 3–5 вариантов начертания (штрихи/руны/клинопись/поток/геометрия/точки/дуги),
  направление LTR/RTL/вертикально, нормализованные векторные пути, растровый атлас 8×8/12×12/16×16/24×24
  в 1-бит/альфа, транскрипция и JSON schema 1;
- голос: параметры формантного TTS (высота, скорость, «рот»/«горло», вибрато, дыхание, шум,
  рычание/шёпот/пение, паузы, интонация) и фонемная строка, совместимая с будущим `src/Core/Audio/Tts`.

**В эту фазу НЕ входит:**

- UI/HUD/хаб, экраны обучения языку, словарь в интерфейсе, субтитры;
- 3D/2D-рендер глифов, `Node`/`Resource`/`Image` в ядре, шрифтовые файлы;
- реализация синтеза речи и микширования (только контракт фонем и параметры);
- реальные диалоговые системы, озвучка NPC, бортовой компьютер;
- сеть, репликация, лобби, `WorldSimulation`/`SimulationSnapshot`/`SaveGame`;
- изменение существующих модулей `PlanetsExtra`, `Npc`, `RaceGenerator`, `Audio`, UI.

Модуль только **читает смысл** существующих данных: архетип `RaceData.RaceArchetype`, индекс расы и
принятую в `RaceGenerator` схему сида (`archetype * 131 + index`).

---

## 2. Архитектура и файлы

| Файл | Основные типы |
|---|---|
| `AlienLanguageEnums.cs` | `AlienErrorCode`, `AlienSeedPurpose`, `AlienPhonemeKind`, `AlienToneSystem`, `AlienStressSystem`, `AlienWordOrder`, `AlienCaseSystem`, `AlienQuestionStrategy`, `AlienNegationStrategy`, `AlienTenseStrategy`, `AlienAdjectiveOrder`, `AlienWordClass`, `AlienDerivationKind`, `AlienNameKind`, `AlienPhraseKind`, `AlienGlyphKind`, `AlienGlyphStyle`, `AlienPathCommandKind`, `AlienScriptDirection`, `AlienBitmapFormat`, `AlienVoiceCharacter`, `AlienVoiceArticulation` |
| `AlienLanguageErrors.cs` | `AlienLanguageException`, `AlienLanguageMessages` |
| `AlienLanguageSeeds.cs` | `AlienLanguageSeeds` (`Root`, `ForRace`, `For`, `Permille`, `Range`, `Unit`, `Select`, `Mix`), `RaceSeedStride = 131` |
| `AlienPhonemeCatalog.cs` | `AlienPhoneme`, `AlienPhonemeCatalog` (6 гласных, 20 согласных, однобуквенная транслитерация) |
| `AlienPhonology.cs` | `AlienSyllable`, `AlienPhonology` (`Generate`, `Validate`, `IsValidWord`, `Decode`, `TryDecode`, `Syllabify`, `Romanize`, `Signature`) |
| `AlienGrammar.cs` | `AlienCaseRoles`, `AlienGrammar` (`Generate`, `Validate`, `Marker`) |
| `AlienLexicon.cs` | `AlienRoot`, `AlienDerivationRule`, `AlienName`, `AlienLexicon` (`Generate`, `Root`, `Word`, `Derive`, `DeriveRussian`, `Name`, `NamesOf`) |
| `AlienPhrase.cs` | `AlienPhrase`, `AlienPhraseGenerator` |
| `AlienLanguageCatalog.cs` | `AlienArchetypeProfile` (8 рас), `AlienLanguageCatalog` (`Profile`, `PickArchetype`) |
| `AlienLanguage.cs` | `AlienLanguage` (`Generate`, `GenerateForRace`, `Generate(RaceData)`, `SeedFor`, `Phrase`, `Transcribe`, `Signature`, `Validate`) |
| `AlienGlyph.cs` | `AlienPathCommand`, `AlienGlyph`, `AlienGlyphMetrics`, `AlienScriptVariant` |
| `AlienGlyphFactory.cs` | `AlienGlyphFactory` (процедурные формы по стилю) |
| `AlienScript.cs` | `AlienTranscriptionRow`, `AlienTranscription`, `AlienScript` (`Generate`, `GlyphsFor`, `Transcribe`, `FindGlyph`, `BuildAtlas`) |
| `AlienGlyphRasterizer.cs` | `AlienGlyphBitmap`, `AlienGlyphRasterizer` |
| `AlienGlyphAtlas.cs` | `AlienAtlasOptions`, `AlienAtlasEntry`, `AlienGlyphAtlas` (`Build`, `Find`, `GetBitmap`, `Checksum`) |
| `AlienScriptSaveState.cs` | `AlienCommandSave`, `AlienGlyphSave`, `AlienVariantSave`, `AlienMetricsSave`, `AlienScriptSaveState` (schema 1) |
| `AlienVoiceProfile.cs` | `AlienPhonemeToken`, `AlienSpeakableUtterance`, `AlienVoiceProfile` (`Generate`, `Validate`, `SpeakableText`, `Speak`) |
| `AlienLanguageState.cs` | `AlienLanguageState` (кэш по сиду) |
| `AlienLanguageSaveState.cs` | `AlienLanguageSaveEntry`, `AlienLanguageSaveState` (schema 1, перегенерация и проверка подписи) |

Тесты (новые файлы, 70 кейсов): `AlienLanguageTests` (25), `AlienScriptTests` (28),
`AlienVoiceTests` (13), `AlienLanguageSourceTests` (4) + `AlienLanguageTestKit`.

---

## 3. Сид → язык, шрифт, голос

### 3.1. Иерархия сидов

```
worldSeed ──► AlienLanguageSeeds.Root(worldSeed, contentVersion=1)
              │
raceSeed = SeedHelper.Combine(worldSeed, "race", archetype*131 + raceIndex)
              │
languageSeed = SeedHelper.Combine(raceSeed, "language")
              │
              ├─ AlienPhonology.Generate(languageSeed, archetype)   // C/V, слоги, тон, ударение
              ├─ AlienGrammar.Generate(languageSeed, phonology, archetype)
              ├─ AlienLexicon.Generate(languageSeed, phonology, archetype)
              ├─ AlienScript.Generate(languageSeed)                  // стиль/направление/глифы
              └─ AlienVoiceProfile.Generate(languageSeed)            // параметры голоса
```

Все броски — `AlienLanguageSeeds.For(root, purpose, key, epoch, index)` (SplitMix64-финализатор).
Запрещены `System.Random`, `DateTime`, `Guid`, `GetHashCode`, строковые хеши платформы и текущая
культура: форматирование чисел — `CultureInfo.InvariantCulture`, транслитерация — ASCII.

`AlienScript.Seed == AlienLanguage.Seed` и `AlienVoiceProfile.Seed == AlienLanguage.Seed`;
`AlienScript.Generate(seed)` и числовые параметры `AlienVoiceProfile.Generate(seed)` совпадают
с языком, чтобы UI мог перегенерировать шрифт/голос без хранения полного языка.

### 3.2. Фонология

| Параметр | Диапазон/значения |
|---|---|
| Согласные | 8–18 из 20 мастер-фонем |
| Гласные | 3–6 из 6 мастер-фонем |
| Слоговые формы | `CV` всегда; `CVC`, `CCV`, `VC`, `CCVC`, `CVCC` вероятностно |
| Кластеры | 1–4 пары «шумный/взрывной + плавный/носовой» при разрешённых кластерах |
| Тон | `None`, `Register`, `Contour`, `Chant` |
| Ударение | `None`, `Initial`, `Penultimate`, `Final`, `WeightBased`, `PitchAccent` |
| Долгота | флаг `HasVowelLength`; на письме — удвоение гласной (`aa`) |
| Число слогов в корне | 1–3 (из профиля расы) |

Инвентарь выбирается взвешенно: предпочитаемые классы архетипа получают 3 копии в пуле, избегаемые
исключаются, если остаётся достаточно альтернатив. Формула числа согласных:
`count = NextInt(min, max+1)`, затем выбор без повторов с guard-лимитом.

Проверка слова (`IsValidWord`):
1. декодирование романизации по инвентарю;
2. разбиение на слоги (одиночная согласная между гласными → onset следующего слога,
   кластер из 2 → первая в coda, вторая в onset);
3. форма каждого слога входит в `SyllableShapes`;
4. кластеры onsets/codas длиной 2 входят в `AllowedClusters`.

### 3.3. Грамматика

Порядок слов — одно из 6 (`SVO`, `SOV`, `VSO`, `VOS`, `OSV`, `OVS`) с профильным пулом.
Падежи: `None` (0 маркеров), `NominativeAccusative` (2), `ErgativeAbsolutive` (3),
`ActiveStative` (3), `SuffixChain` (5). Маркеры — короткие CV-суффиксы, уникальные в языке.
Частицы (артикли, множественное число, вопрос, отрицание, прошлое/будущее, копула) генерируются
из инвентаря и проверяются фонологией. Вопрос/отрицание/время — данные (`Question`, `Negation`,
`Tense`), а не захардкоженный синтаксис.

### 3.4. Лексикон и имена

- 52 значения (`sun`, `ship`, `void`, `peace`, `debt`, `machine`, …), у каждого — часть речи и русский глосс;
- корень собирается из слоговых форм с проверкой `IsValidWord` и уникальности;
- 10 правил словообразования (`Agent`, `Place`, `Tool`, `Abstract`, `Diminutive`, `Augmentative`,
  `Plural`, `Adjective`, `Collective`, `Negative`) — суффикс + русский шаблон `{0}`;
- имена: 4 расы, 4 языка, 8 персонажей, 4 корабля, 6 станций, 6 поселений, 5 богов, 8 предметов.
  Alien-форма — корни из лексикона, русская — по глоссам (`Корабль «тьма звезда»`).

### 3.5. Фразы

Пять фраз строятся из реальных корней и частиц:

| Вид | Alien (пример структуры) | Русский |
|---|---|---|
| `Greeting` | `[мир] [ты]` | «Мир тебе.» |
| `Threat` | `[смерть] [ты] (будущее)` | «Смерть придёт к тебе.» |
| `Trade` | `[цена] [хорошая] (вопрос)` | «Хорошая цена?» |
| `Question` | `[ты] [идти] [где] (вопрос)` | «Куда ты идёшь?» |
| `Thanks` | `[честь] [ты]` | «Честь тебе.» |

Порядок прилагательного учитывает `AlienAdjectiveOrder`; вопросительная частица добавляется
только для стратегий `Particle`/`ParticleAndInversion`. Поле `Phonemes` заполняется голосовым
профилем после генерации.

---

## 4. Письменность

### 4.1. Модель глифа

Координаты нормированы в квадрат `0…1`, **Y направлен вниз**, базовая линия — `Metrics.Baseline`
(0.74–0.82). Команда пути:

| Kind | Поля |
|---|---|
| `MoveTo` | X1, Y1 |
| `LineTo` | X1, Y1 (конец) |
| `QuadTo` | X1,Y1 (контроль), X2,Y2 (конец) |
| `CubicTo` | X1,Y1 и X2,Y2 (контроли), X3,Y3 (конец) |
| `Dot` | X1,Y1 (центр), Radius |
| `Close` | — |

Глиф: `Key`, `Kind`, `Style`, `PhonemeCode`, `Path`, `Advance`, `StrokeWidth`, `SideBearing`,
`IsConnected`. Ключи: `p:CODE` (согласный), `v:CODE`/`v:CODE:` (гласный/долгий),
`s:cv` (слог), `l:a` (латинская буква), `x:.` (пунктуация).

Формы по стилям:

- `Strokes` — 2–4 минимальных отрезка; `Runic` — ломаная с ответвлениями;
- `Cuneiform` — короткие клинья + точки; `Flowing` — кубические кривые;
- `Geometric` — прямоугольник/треугольник; `DotMatrix` — точки по сетке 3×3;
- `ArcWire` — квадратичная дуга + перекладина.

Стиль, направление и параметры вариантов зависят **только от сида**; набор фонемных глифов
покрывает весь мастер-каталог, поэтому транскрипция не зависит от архетипа расы.

### 4.2. Транскрипция

`GlyphsFor(word)` декодирует романизацию по мастер-каталогу: гласный + удвоение → долгий глиф,
неизвестная латинская буква → `l:<буква>`, прочий символ → `UnsupportedCharacter`.
`Transcribe(text)` режет текст на строки/слова и возвращает `AlienTranscription`:

- `Rows[i].GlyphKeys` — логический порядок;
- `LogicalGlyphKeys` — строка за строкой;
- `VisualGlyphKeys` — визуальный порядок: LTR без изменений, RTL разворачивает каждую строку,
  вертикальное письмо идёт столбцами справа налево (`VisualLineIndex = rows-1-i`).

### 4.3. Растеризация и атлас

`AlienGlyphRasterizer.Rasterize(glyph, size, format)`:

- `size ∈ {8, 12, 16, 24}` (иначе — ближайший);
- линии сэмплируются с шагом `max(2, ceil(length*2))`, кривые — 14 шагов;
- кисть — круг радиуса `max(0.7, StrokeWidth*size*0.55)`;
- альфа: линейное сглаживание `coverage = 1 - (d-inner)/edge`, `inner = r*0.45`, `edge = max(0.35, r*0.55)`;
- `Binary` — порог 0.5 → 0/255;
- никакой тригонометрии и платформенных хешей.

`AlienGlyphAtlas.Build(script, options, variant)` упаковывает глифы построчно:
`rows = ceil(count/columns)`, `width = columns*cell`, `height = rows*cell`, предел высоты 4096 px
(`AtlasOverflow`). Запись содержит `X/Y/Width/Height`, `AdvancePx`, `BearingXPx`, `BearingYPx`,
`IsEmpty`; атлас хранит `Pixels`, `Bitmaps`, `LineHeightPx`, `AscentPx`, `DescentPx` и `Checksum()`.

### 4.4. JSON schema 1

`AlienScriptSaveState` сохраняет seed, стиль, направление, метрики, 3–5 вариантов и все глифы
всех вариантов. Загрузка:

- schema != 1 → `InvalidSchema`;
- неизвестные enum/пустые ключи/дубли `(variant,key)`/пустой путь/NaN → `CorruptData`;
- координаты клампятся в `0…1`, `Advance` в `0.15…2`, `StrokeWidth` в `0.02…0.3`,
  `SideBearing` в `0…0.4`, `Slant` в `-0.2…0.3`, метрики — в осмысленные диапазоны;
- `ToScript()` заново прогоняет `AlienScript.Validate()`.

`AlienLanguageSaveState` (schema 1) хранит мировой сид и записи `(seed, archetype, raceIndex,
name, russianName, consonants, vowels, wordOrder, cases, roots, phrases)`. Загрузка перегенерации
языка по сиду и проверяет подпись; несовпадение (смена версии контента) → `CorruptData`.
Так сейв остаётся маленьким, но битые/устаревшие данные не проходят молча.

---

## 5. Голос и контракт фонем для TTS

`AlienVoiceProfile` — чистые данные для будущего `src/Core/Audio/Tts` (сам синтез здесь не реализован):

| Параметр | Диапазон |
|---|---|
| `PitchHz` | 70…320 Гц |
| `PitchRangeSemitones` | 2…12 |
| `Speed` | 0.72…1.4 |
| `Mouth`, `Throat` | 0…1 |
| `VibratoHz` / `VibratoDepth` | 3…8.5 Гц / 0…1 |
| `Breath`, `Noise`, `Intonation` | 0…1 |
| `PauseMs` / `ShortPauseMs` | 90…320 / 25…90 мс |
| `Growl`, `Whisper`, `Singing` | 0…1 (доминирует характер голоса) |
| `SampleRate` | 22050 или 44100 Гц |

`Character` (`Growl`, `Whisper`, `Chant`, `Buzz`, `Warble`, `Click`, `Resonant`, `Neutral`)
поднимает соответствующие параметры; `Articulation` (`Humanlike`, `Wide`, `Narrow`, `Beak`,
`Mandible`, `Synthetic`, `Membrane`, `Dual`) задаётся архетипом расы.

### 5.1. Коды фонем

Гласные: `AA` (ɑ), `EH` (ɛ), `IH` (ɪ), `AO` (ɔ), `UH` (ʊ), `IY` (i).
Согласные: `P B T D K G M N NG L R S Z F V HH SH CH JH Q`.
Транслитерация однобуквенная: `a e i o u y` и `p b t d k g m n w l r s z f v h x c j q`.

`AlienPhonemeToken` (для TTS):

| Поле | Смысл |
|---|---|
| `Code` | код фонемы, у гласных с цифрой ударения: `AA0`, `AA1`; долгота — `AA1:` |
| `Kind` | `Vowel`, `Plosive`, … `Click`, `Pause` |
| `Stress` | 0 — нет, 1 — основное |
| `IsLong` | долгота гласного |
| `PauseAfterMs` | пауза после токена |
| `Tone` | `H`/`L`/`R`/`F`/`D` или пусто |
| `PitchSemitones` | сдвиг интонации |

`SpeakableText(text)` → строка вида `K AA1 T | M UH0 ||`; паузы: `|` — между словами/запятая,
`||` — конец фразы. `Speak(text)` возвращает токены, строку, оценку длительности
(гласный ≈120/190 мс, согласный ≈80 мс, клик 55 мс, паузы) и флаг вопроса.
Будущий TTS должен принимать `AlienSpeakableUtterance` как есть: коды, ударение, долготу,
тон, паузы, `PitchHz`, `Speed`, `Mouth`, `Throat`, `Vibrato`, `Breath`, `Noise`.

---

## 6. API (кратко)

```csharp
AlienLanguage language = AlienLanguage.GenerateForRace(worldSeed, RaceArchetype.Reptilian, 2);
AlienLanguage other = AlienLanguage.Generate(worldSeed, languageSeed);       // архетип из сида
AlienLanguage fromRace = AlienLanguage.Generate(worldSeed, raceData);       // из RaceData

AlienPhonology phonology = language.Phonology;
bool valid = phonology.IsValidWord("kata");
IReadOnlyList<AlienSyllable> syllables = phonology.Syllabify("kata");

AlienPhrase greeting = language.Phrase(AlienPhraseKind.Greeting);
string speech = language.Voice.SpeakableText(greeting.Alien);
AlienSpeakableUtterance utterance = language.Voice.Speak(greeting.Alien);

AlienTranscription caption = language.Script.Transcribe(greeting.Alien);
AlienGlyphAtlas atlas = language.Script.BuildAtlas(new AlienAtlasOptions(16, 16));
string json = AlienScriptSaveState.ToJson(language.Script);
AlienScript restored = AlienScriptSaveState.FromJson(json).ToScript();

var state = new AlienLanguageState(worldSeed);
AlienLanguage cached = state.ForRace(RaceArchetype.Human, 1);
string save = state.Capture().ToJson();
```

Ошибки — `AlienLanguageException` с `Code` (`InvalidPhonology`, `InvalidWord`,
`UnsupportedCharacter`, `InvalidGlyph`, `AtlasOverflow`, `InvalidSchema`, `CorruptData`,
`UnknownGlyph`, `EmptyText`, `NotSpeakable`). `TryFromJson` не бросает исключений.

Детерминизм: `Generate` дважды с тем же сидом/архетипом → одинаковый `Signature()`;
`AlienScript.Generate(seed)` дважды → одинаковый `Signature()`; `AlienVoiceProfile.Generate(seed)`
дважды → одинаковые параметры; `AlienGlyphAtlas.Checksum()` стабилен.

---

## 7. Как рисовать глифы в Godot (следующие фазы)

Данные уже без Godot, поэтому интеграция — тонкий слой:

1. **Атлас.** `atlas.Pixels` (альфа/1-бит) → `Image.CreateFromData(width, height, false,
   Image.Format.L8)` (альфа) или `Image.Format.L8` с порогом; `ImageTexture.CreateFromImage`.
   Координаты ячейки — `AlienAtlasEntry.X/Y/Width/Height`.
2. **Полилинии.** `AlienGlyph.Path` → `Line2D`/`CanvasItem.DrawPolyline` или
   `ImmediateMesh`/`MeshInstance3D` для вывесок; `CubicTo`/`QuadTo` предварительно
   сэмплировать тем же алгоритмом (14 шагов).
3. **Направление.** Для RTL/вертикали брать `AlienTranscription.VisualGlyphKeys` и
   `Rows[i].VisualLineIndex`; не разворачивать глифы вручную.
4. **PS1-стиль.** Nearest-фильтр, палитра 3–5 цветов на язык (по аналогии с
   `docs/player-editor.md`), атлас 8×8/16×16, без сглаживания текстуры.
5. **Субтитры.** Русский перевод (`AlienPhrase.Russian`) — обычным шрифтом; alien-строка —
   атласом; фонемы/TTS — из `AlienSpeakableUtterance`.

---

## 8. Тесты и проверки

- `AlienLanguageTests` — 25: детерминизм языка/расы/`RaceData`, совместимость сида с
  `RaceGenerator`, валидность инвентаря/слогов/кластеров/корней, уникальность, грамматика,
  фразы, состояние, каталог.
- `AlienScriptTests` — 28: детерминизм, 3–5 вариантов, уникальность/непустота/конечность глифов,
  транскрипция LTR/RTL/вертикально, атлас (ячейки, метрики, бинарный формат, checksum, клампы),
  растеризация, JSON round-trip/битые данные/схема/дубли/NaN/клампы.
- `AlienVoiceTests` — 13: детерминизм, диапазоны, характеры, коды фонем, стресс/паузы/вопрос,
  длительность, согласованность с языком.
- `AlienLanguageSourceTests` — 4: запрещённые API, отсутствие интеграции вне папки,
  пространства имён, наличие документа.

Проверка: `dotnet build DarkSpace.sln -v q` (0 предупреждений / 0 ошибок),
`dotnet test tests/UnitTests/UnitTests.csproj` и
`dotnet test tests/IntegrationTests/IntegrationTests.csproj` — зелёные. Godot не запускался.

---

## 9. Риски и ограничения Phase 0

- Фразы упрощены (2–4 слова) и не покрывают всю грамматику; полноценный синтаксис — Phase 1.
- Романизация однобуквенная и ASCII-only: диакритика/тоны на письме не отображаются (тоны — данные TTS).
- Атлас растеризуется в рантайме; для больших шрифтов понадобится кэш/упаковка в текстуру.
- Скорость генерации языка включает ~240–400 глифов (3–5 вариантов); для UI нужен кэш
  `AlienLanguageState` (уже есть) или предгенерация.
- `AlienLanguageSaveState` перегенерирует контент: при изменении каталога/версии контента
  старые сейвы осознанно отклоняются как `CorruptData` (нужна миграция в следующих фазах).
- Голосовой профиль — только параметры; качество формантного синтеза определит `src/Core/Audio/Tts`.

---

## 10. Коммит

Ветка `zz/alien-language` (от `86b97a8`). Коммит содержит только новые файлы модуля, тестов и
этот документ; существующие файлы не изменялись.