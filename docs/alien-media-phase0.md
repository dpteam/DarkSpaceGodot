# Dark Space — «Инопланетные СМИ»: Phase 0 ядра

**Дата:** 2026-12-17
**Статус:** Phase 0 завершён (автономное детерминированное ядро + тесты + документ).
**Ветка:** `zz/alien-media` (от `58b85f5`, коммит не в `main`).
**Область:** `src/Core/Media/**`, namespace `DarkSpace.Core.Media`.
**Что НЕ менялось:** `WorldSimulation`, `SimulationSnapshot`, `SnapshotDigest`, golden-регрессия, UI,
сеть, `WorldDirector`, `LivingUniverse`, `NewsQueue`, `CosmicEventDirector`, `UniverseMap`, рынок,
орбиты, физика и существующие документы.

> Phase 0 — это **фундамент инопланетных СМИ**, а не их применение в интерфейсе. Ядро умеет
> детерминированно создавать издания, превращать космические и социальные события в новости,
> показывать разные версии одного события, хранить ленту с подписками/фильтрами и сохранять всё
> в JSON schema 1. Терминал, Галнет, озвучка, сеть и снимок мира подключаются отдельными фазами,
> не ломая golden.

---

## 1. Цель и границы

«Инопланетные СМИ» должны создавать ощущение живого информационного пространства:

- у каждой расы, фракции, религии и города — **свои издания и каналы**;
- у изданий есть название, текстовый логотип, владелец, язык, стиль, предвзятость,
  аудитория, репутация, доверие и частота выпусков;
- космические события A-Life и социальные события превращаются в **заголовки, лиды и статьи**;
- одно событие показывается **по-разному**: таблоид преувеличивает, государственный канал
  подтверждает официальную линию, оппозиция оспаривает или отзывает версию, часть изданий молчит;
- у каждой новости есть **точные координаты**: вселенная → скопление → местная группа →
  галактика → сектор → звёздная система → тело, а также дистанция, направление и дата игрового
  времени;
- лента поддерживает подписки, фильтры по региону/теме/изданию/важности, поиск, непрочитанное
  и приоритеты.

Границы Phase 0:

| Входит | Не входит (следующие фазы) |
|---|---|
| Каталог 16 архетипов изданий | Терминал, Галнет, HUD-панель, «Вестник» |
| Детерминированный генератор изданий | 3D-логотипы, иконки, звук, TTS-озвучка |
| 35 типов событий (космос + социалка) | Применение последствий к экономике/орбитам |
| Генератор заголовков/лидов/абзацев | Реальная доставка через `NewsQueue` |
| Разные версии одного события | Сетевые дельты и хост-авторитетность |
| Точные координаты и игровая дата | Маркеры на `UniverseMap` |
| Лента, подписки, фильтры, поиск | Снимок мира, digest, golden, replay |
| JSON schema 1, клампы, битые данные | `SaveGame` и миграции сейвов игры |
| 63 unit-теста | Интеграционные тесты с физикой/сетью |

---

## 2. Архитектура

```
DarkSpace.Core.Media                         (чистое ядро, без Godot)
├─ MediaEnums.cs              архетипы, предвзятость, тон, аудитория, темы, достоверность,
│                             приоритеты, языки, семейства и типы событий, статусы загрузки
├─ MediaSeeds.cs              домен "media", SplitMix64-сиды, упаковка владельца и адреса
├─ MediaOutlet.cs             издание: имя, логотип, владелец, стиль, репутация, частота
├─ MediaOutletDefinition.cs   неизменяемое описание архетипа: пулы имён/девизов и диапазоны
├─ MediaOutletCatalog.cs      каталог 16 архетипов, поиск, проверка полноты
├─ MediaOutletGenerator.cs    издание и набор изданий из (worldSeed, ownerSeed, index)
├─ MediaEventSignal.cs        событие для публикации + маппинг CosmicEventKind → MediaEventKind
├─ MediaAddressFormatter.cs   координаты, дистанция, направление, дата, канонические id
├─ MediaTemplateLibrary.cs    русские шаблоны заголовков/лидов/абзацев по стилям
├─ MediaArticle.cs            публикация: заголовок, лид, тело, цитата, мнение, достоверность
├─ MediaArticleGenerator.cs   версии события у разных изданий, задержка, свежесть, молчание
├─ MediaFeed.cs               кольцо статей, подписки, фильтры, поиск, непрочитанное
├─ MediaSaveState.cs          JSON schema 1: издания, лента, подписки, прочитанное
├─ MediaState.cs              каталог + лента + публикация + сохранение/загрузка
└─ MediaText.cs               подписи и тексты для HUD/терминала/газеты (InvariantCulture)
```

Ключевой принцип: **издание и статья — производные величины**. Они полностью выводятся из
`(worldSeed, ownerSeed, index, signal)` и каталога. В сохранение попадает только снимок полей,
потому что формулы имён и шаблоны могут меняться между версиями контента.

---

## 3. Издания и каталог

### 3.1. Поля издания

| Поле | Смысл |
|---|---|
| `Id` | стабильный детерминированный идентификатор |
| `Kind` | архетип издания |
| `Name` | название для ленты и терминала |
| `Logo` | текстовый логотип без внешних ассетов |
| `Motto` | короткий девиз |
| `OwnerFaction` / `OwnerName` | фракция-владелец и её имя |
| `Language` | язык публикаций |
| `Bias` | объективность / сенсационность / пропаганда / оппозиция |
| `Tone` | нейтральный / официальный / научный / религиозный / пиратский и т.д. |
| `Audience` | локальная, региональная, галактическая, фракционная, научная, подпольная… |
| `Reach` | локальная / регион / галактика (влияет на задержку) |
| `VerificationPolicy` | как издание проверяет факты |
| `Region` | регион-якорь или `null` |
| `Reputation` / `Trust` | репутация и доверие 0..100 |
| `Sensationalism` | сенсационность 0..100 |
| `PublicationIntervalSeconds` | частота выпусков, 60 с … 30 суток |
| `MinimumImportance` | порог важности 0..1000: ниже — издание молчит |

### 3.2. Архетипы (16)

| Архетип | Стиль | Владелец по умолчанию | Особенность |
|---|---|---|---|
| `NewsAgency` | нейтральный | любая фракция | скорость и проверка |
| `Tabloid` | сенсационный | Синдикат/торговцы | преувеличение, слухи |
| `StateBroadcaster` | официальный | Империя Зари | официальная линия |
| `PirateRadio` | пиратский | Ржавые | быстрый эфир без проверки |
| `ScienceJournal` | научный | Орден/Гильдия | приборы и оговорки |
| `SocialNetwork` | светский | любая | короткие посты и перепосты |
| `ReligiousChannel` | религиозный | Приход Архитектора | знамения и проповеди |
| `CorporateWire` | корпоративный | Синдикат | пресс-релизы и рынки |
| `LocalBulletin` | нейтральный | город/станция | местные новости |
| `OppositionLeaflet` | пиратский | подполье | оспаривает и отзывает |
| `SatiricalReview` | сатирический | независимые | пародии и ирония |
| `TradeBulletin` | корпоративный | Гильдия | фрахт и тарифы |
| `MilitaryCommunique` | военный | Империя/флот | фронт и кордоны |
| `GossipColumn` | светский | элиты | сплетни и скандалы |
| `FrontierChronicle` | нейтральный | фронтир | дальние миры и пионеры |
| `DataBroker` | научный | архивы/корпорации | телеметрия и цифры |

Названия и девизы выбираются из пулов архетипа. Примеры: «Меридиан», «Тихий вопль»,
«Свободная волна», «Анналы пустоты», «Свет Архитектора», «Курс и курс», «Хроники Окраины».
Логотип — текст: `◉ МЕРИДИАН`, `▣ КРАСНЫЙ КАРЛИК`, `≈ СВОБОДНАЯ ВОЛНА`.

---

## 4. События и генерация новостей

### 4.1. Сигнал события

`MediaEventSignal` — презентационное представление события:

- `EventId`, `Kind`, `Subject`, `Address`, `EventSecond`;
- `Importance` 0..1000, `DangerLevel` 0..5;
- необязательные `Detail`, `ActorName`, `ActorFaction`, `ExpireSecond`, `ScannerCode`.

Фабрики:

- `MediaEventSignal.FromCosmic(CosmicEventInstance)` — из космического события;
- `MediaEventSignal.FromLog(CosmicEventLogEntry)` — из записи журнала;
- `MediaEventSignal.Create(...)` — войны, контракты, розыск, смена правителя, бунт, катастрофа,
  открытие и любые другие события.

`MediaEventSignalMap` переводит `CosmicEventKind` (27 типов) в `MediaEventKind` (35 типов),
определяет семейство шаблонов, тему и важность:

```
importance = rarityBase + scaleBonus + danger * 22 + round(energy * 80)
```

### 4.2. Разные версии одного события

`MediaArticleGenerator.GenerateEdition(outlets, signal, observer)` возвращает:

- `Articles` — опубликованные версии;
- `SilentOutlets` — издания, которые промолчали.

Решение о публикации:

1. `signal.Importance < outlet.MinimumImportance` → молчание;
2. иначе детерминированный бросок против `SilencePermille` архетипа;
3. иначе `Generate` создаёт версию.

Различия версий:

- **таблоид** — сенсационный заголовок, слух/неподтверждение, преувеличение;
- **государственное вещание** — официальный тон, подтверждение линии;
- **научный журнал** — «предварительный анализ», ссылки на приборы, проверка;
- **религиозный канал** — знамение и проповедь;
- **пиратское радио** — прямой эфир и недоверие к официальным сводкам;
- **оппозиция** — оспаривание или отзыв версии (Retracted/Disputed).

### 4.3. Достоверность

`MediaVerification`: `Confirmed`, `Unconfirmed`, `Rumor`, `Disputed`, `Retracted`.

`DetermineVerification` учитывает `VerificationPolicy`:

| Политика | Поведение |
|---|---|
| `VerifyFirst` | подтверждает важное/опасное, иначе «не подтверждено» |
| `PublishRumors` | часто ставит «слух» |
| `FollowLine` | подтверждает официальную линию, иногда оспаривает политику |
| `PeerReview` | подтверждает при достаточной важности |
| `DenyOpposition` | оспаривает или отзывает политические версии |
| `Sensationalize` | слух или «не подтверждено» |

`IsRumor` и `IsRetraction` согласованы со статусом; `Confidence01` — уверенность 0..1.

### 4.4. Задержка и свежесть

```
delay = reachBase + level * 600 + interval / 6 + jitter(0..900)
```

- `reachBase`: локальная 0, регион 1800, галактика 7200 секунд;
- `level`: уровень адреса (вселенная 0 … тело 6);
- `jitter` — детерминированный бросок от `(outlet, event, time)`;
- задержка ограничена 30 сутками.

`lifetime = 21 600 + interval * 2 + importance * 12`, ограничение 1 час … 30 суток.
`PublishedSecond = EventSecond + DelaySeconds`, `ExpireSecond = PublishedSecond + lifetime`.

`MediaArticle.Freshness01(now)` линейно убывает от 1 к 0; `IsFreshAt(now)` — свежа ли статья.

---

## 5. Координаты и дата

`MediaAddressFormatter` использует `CosmicEventAddress.FormatFull()` / `FormatShort()`, поэтому
уровни совпадают с космическими событиями и картой:

```csharp
CosmicEventAddress.Body(0, 0, 1, 2, 7, 3, "KX-7", "KX-7 III")

FormatFull(target, observer, 1000):
// Вселенная → Скопление 0 → Группа 0 → Галактика 1 → Сектор 2 →
// Система KX-7 → Тело KX-7 III · дистанция 0.04 св. лет ·
// направление к востоку · дата День 0, 00:16 · id u/c0/g0/x1/sec2/s7/b3
```

- `FormatCanonical` добавляет `UniverseNodeId`-совместимый id: `u/c0/g0/x1/s7`.
- `FormatDistance` возвращает «на месте» или расстояние в св. годах / а.е.
- `FormatDirection` — 8 направлений в плоскости и «вверх/вниз» по оси Z.
- `FormatDate` — «День 12, 14:05»; `FormatDateShort` — «Д12 14:05».
- Все числа — `CultureInfo.InvariantCulture`.

`MediaArticle` хранит и `CoordinatesFull` (все уровни + дистанция/направление/дата + id),
и `CoordinatesShort` (компактно для HUD).

---

## 6. Лента, подписки и фильтры

`MediaFeed`:

- кольцо до 512 статей, дедупликация по `Id`;
- монотонные часы `AdvanceTo(target)`;
- `Subscribe(outletId, priority 0..3)`, `Unsubscribe`, `RemoveSubscription`;
- `MarkRead`, `MarkAllRead`, `UnreadCount`, `IsRead`;
- `Query(filter, asOfSecond)`, `Search(query)`, `CaptureTop(count)`, `Prune(now)`;
- счётчики `AddedTotal`, `DroppedTotal`, `ReadTotal`.

`MediaFeedFilter`:

| Поле | Смысл |
|---|---|
| `MinImportance` | минимальная важность |
| `Topic` | тема |
| `Verification` | статус достоверности |
| `OutletKind` / `OutletId` | архетип или конкретное издание |
| `GalaxyIndex` / `SectorIndex` / `SystemIndex` | фильтр региона |
| `SearchText` | поиск по заголовку, лиду, телу и изданию |
| `UnreadOnly` | только непрочитанное |
| `OnlySubscribed` | только подписки |
| `IncludeRumors` / `IncludeRetractions` | включать слухи/опровержения |
| `IncludeExpired` | показывать устаревшее |
| `MaxCount` | лимит выдачи (0 → 64) |

Сортировка: приоритет подписки, важность, время публикации, идентификатор. Это детерминированно
и не зависит от культуры.

---

## 7. Тексты и шаблоны

`MediaTemplateLibrary` содержит шаблоны по стилевым группам:

- **нейтральная** — «Событие — адрес»;
- **официальная** — «Официально: …», «Сводка: …»;
- **сенсационная** — «ШОК! …», «то, о чём молчат…»;
- **научная** — «предварительный анализ», «данные приборов»;
- **религиозная** — «Знамение…», «воля бездны…»;
- **пиратская** — «Эфир…», «без цензуры…».

Плейсхолдеры: `{subject}`, `{address}`, `{short}`, `{place}`, `{distance}`, `{direction}`,
`{date}`, `{published}`, `{outlet}`, `{owner}`, `{verification}`, `{danger}`, `{detail}`,
`{actor}` и индексы уровней.

Тело статьи — 2–5 абзацев: контекст, последствия, позиция/дистанция, подробности, актор,
цитата, мнение, статус проверки. Все шаблоны безопасны: без реальных оскорблений, политических
имён и праздничных отсылок.

`MediaText`:

- `ArticleHudLine` — короткая строка для HUD;
- `FeedLine` — строка ленты с приоритетом;
- `ArticleTerminalText` — полный текст для терминала;
- `ArticleNewspaperText` — «газета» без служебных строк;
- подписи архетипов, тем, статусов, языков, частоты и свежести.

---

## 8. API

```csharp
ulong worldSeed = 197457255UL;
ulong raceSeed = 0xA11E4UL;

// 1. Издания расы/фракции.
var outletGenerator = new MediaOutletGenerator(worldSeed);
IReadOnlyList<MediaOutlet> outlets = outletGenerator.GenerateSet(
    raceSeed,
    count: 5,
    FactionId.VoidSyndicate);

// 2. Событие из A-Life.
MediaEventSignal signal = MediaEventSignal.FromCosmic(cosmicEvent);

// 3. Версии у разных изданий.
var articleGenerator = new MediaArticleGenerator(worldSeed);
MediaEdition edition = articleGenerator.GenerateEdition(
    outlets,
    signal,
    observer: CosmicEventAddress.System(0, 0, 1, 2, 7, "KX-7"));

foreach (MediaArticle article in edition.Articles)
{
    // article.Title, article.Lead, article.Paragraphs,
    // article.CoordinatesFull, article.Verification,
    // article.PublishedSecond, article.ExpireSecond
}

// 4. Лента и подписки.
var state = new MediaState(worldSeed, startSecond: 0L);
state.AddOutlets(outlets);
state.Publish(signal, outlets, observer);
state.Feed.Subscribe(outlets[0].Id, priority: 2);
MediaArticle[] top = state.Feed.CaptureTop(10);

// 5. Сохранение.
string json = MediaState.ToJson(state);
MediaState restored = MediaState.FromJson(json);
MediaStateLoadStatus status = MediaState.TryLoad(json, worldSeed, out MediaState safe);
```

Публичные методы проверяют аргументы и бросают `ArgumentException` / `ArgumentOutOfRangeException`
на пустых строках, неверных индексах и нарушенных диапазонах.

---

## 9. Детерминизм и сиды

```
root = SeedHelper.Combine(
    worldSeed,
    SeedHelper.FromString("media"),
    (ulong)ContentVersion,   // 1
    (ulong)RulesetVersion);  // 1

hash = Mix(root ^ Mix(purpose + γ));
hash = Mix(hash ^ Mix(key + γ));
hash = Mix(hash ^ Mix(epoch + γ));
hash = Mix(hash ^ Mix(index + γ));
```

- `γ = 0x9E3779B97F4A7C15`;
- `Mix` — финализатор SplitMix64;
- `key` — упакованный владелец (`PackOwner`) или адрес (`PackAddress`);
- `epoch` — игровая секунда события;
- `index` — номер броска/слота.

Запрещены: системные часы, `System.Random`, глобальные идентификаторы, строковые хеши,
Godot, консоль, блокирующие вызовы, текущая культура. Проверяется тестом
`MediaForbiddenApiTests`.

Изменение формул имён, шаблонов или каталога требует увеличения `ContentVersion` или
`RulesetVersion`: старые сейвы перестанут совпадать по текстам.

---

## 10. JSON schema 1

`MediaSaveState`:

```json
{
  "SchemaVersion": 1,
  "ContentVersion": 1,
  "RulesetVersion": 1,
  "WorldSeed": 197457255,
  "Outlets": [
    {
      "Id": 123,
      "Kind": 1,
      "Name": "«Тихий вопль»",
      "Logo": "▣ ТИХИЙ ВОПЛЬ",
      "Motto": "Мы не врём, мы украшаем",
      "OwnerFaction": 1,
      "OwnerName": "Синдикат Пустоты",
      "Language": 2,
      "Bias": 1,
      "Tone": 1,
      "Audience": 1,
      "Reach": 1,
      "VerificationPolicy": 5,
      "Region": {
        "ClusterIndex": 0,
        "GroupIndex": 0,
        "GalaxyIndex": 1,
        "SectorIndex": 2,
        "SystemIndex": 7,
        "BodyIndex": -1,
        "X": 0.0,
        "Y": 0.0,
        "Z": 0.0,
        "SystemName": "",
        "BodyName": ""
      },
      "Reputation": 44,
      "Trust": 31,
      "Sensationalism": 82,
      "PublicationIntervalSeconds": 3600,
      "MinimumImportance": 120,
      "Seed": 123
    }
  ],
  "Feed": {
    "ClockSecond": 3600,
    "AddedTotal": 1,
    "DroppedTotal": 0,
    "ReadTotal": 0,
    "Articles": [
      {
        "Id": 456,
        "OutletId": 123,
        "OutletName": "«Тихий вопль»",
        "OutletKind": 1,
        "Bias": 1,
        "Tone": 1,
        "Topic": 0,
        "EventKind": 1,
        "EventId": 99,
        "Subject": "Сверхновая",
        "Address": { "ClusterIndex": 0, "GroupIndex": 0, "GalaxyIndex": 1, "SectorIndex": 2, "SystemIndex": 7, "BodyIndex": 3, "X": 0.0, "Y": 0.0, "Z": 0.0, "SystemName": "KX-7", "BodyName": "KX-7 III" },
        "CoordinatesFull": "Вселенная → … · id u/c0/g0/x1/sec2/s7/b3",
        "CoordinatesShort": "Скопление 0 · Галактика 1 · сектор 2 · система KX-7 · тело KX-7 III",
        "Title": "ШОК! Сверхновая в системе KX-7!",
        "Lead": "СЕНСАЦИЯ! …",
        "Paragraphs": ["…", "…", "…"],
        "SourceLine": "Источник: «Тихий вопль»; владелец — Синдикат Пустоты.",
        "Quote": "«Это только начало», — сказал источник.",
        "Opinion": "По мнению редакции, масштаб больше.",
        "Verification": 1,
        "Importance": 700,
        "DangerLevel": 5,
        "EventSecond": 1000,
        "PublishedSecond": 2500,
        "DelaySeconds": 1500,
        "ExpireSecond": 50000,
        "IsRetraction": false,
        "IsRumor": false,
        "Tags": ["Космос", "Сверхновая", "Таблоид", "Не подтверждено"],
        "Confidence01": 0.42,
        "Seed": 456
      }
    ],
    "Subscriptions": [
      { "OutletId": 123, "Enabled": true, "Priority": 2 }
    ],
    "ReadArticleIds": [456]
  }
}
```

`MediaSaveState.TryLoad` возвращает `Ok / Repaired / Empty / Corrupt`:

- пустой JSON → `Empty` и пустое состояние;
- повреждённый JSON → `Corrupt` и пустое состояние;
- отрицательные часы/счётчики, неверные приоритеты и диапазоны → `Repaired` после клампов;
- битые адреса, пустые названия, статьи с неверной задержкой → запись отбрасывается;
- дубликаты изданий/статей/подписок/прочитанного → схлопываются;
- лента обрезается до 512 статей, каталог — до 64 изданий.

`MediaState.TryLoad(json, worldSeed, out state)` дополнительно проверяет мировой сид и версии
контента/правил; при несовпадении возвращает `Corrupt` и пустое состояние.

---

## 11. Лимиты

| Параметр | Значение |
|---|---|
| Архетипов изданий | 16 |
| Типов событий | 35 (27 космических + 8 социальных) |
| Изданий в состоянии | 64 |
| Статей в ленте | 512 |
| Абзацев в статье | 2 … 5 |
| Длина заголовка | 120 символов |
| Длина лида | 700 символов |
| Длина абзаца | 600 символов |
| Название / логотип / девиз издания | 96 / 32 / 160 символов |
| Частота выпусков | 60 с … 30 суток |
| Задержка публикации | 0 … 30 суток |
| Срок жизни статьи | 1 час … 30 суток |
| Важность | 0 … 1000 |
| Опасность | 0 … 5 |
| Приоритет подписки | 0 … 3 |

---

## 12. Тесты

63 unit-теста в `tests/UnitTests/Media*Tests.cs`:

- `MediaOutletTests` — каталог, обязательные архетипы, детерминизм, язык фракций, диапазоны,
  уникальность набора изданий.
- `MediaArticleGeneratorTests` — детерминизм, 2–5 абзацев, все уровни координат, лид с датой,
  разные стили, слухи/опровержения, официальная и научная проверка, задержка, свежесть,
  выпуск с молчанием, разные версии события, `FromCosmic`, 35 типов событий, пустая тема.
- `MediaAddressFormatterTests` — полный/короткий адрес, вселенная/галактика, канонические id,
  дистанция, 8 направлений и Z, даты, штамп.
- `MediaFeedTests` — дедупликация, кольцо 512, подписки, фильтры темы/издания/важности/региона,
  непрочитанное, поиск, будущее/устаревшее, `Prune`, приоритет подписки, слухи/опровержения.
- `MediaPersistenceTests` — JSON round-trip, `Empty/Corrupt/Repaired`, битые издания/статьи,
  дубликаты, приоритеты, прочитанное без статьи, неверная схема и мировой сид.
- `MediaForbiddenApiTests` — запрещённые API, `InvariantCulture`, отсутствие строковых хешей.
- `MediaTextTests` — подписи всех перечислений, полный текст терминала, частота и свежесть,
  строка издания.

Проверка:

```
dotnet build DarkSpace.sln -v q                              # 0 предупреждений / 0 ошибок
dotnet test tests/UnitTests/UnitTests.csproj                 # 3882 passed
dotnet test tests/IntegrationTests/IntegrationTests.csproj   # 44 passed
```

---

## 13. Что НЕ входит в Phase 0

- **UI:** терминал, Галнет, HUD-панель, экран «Вестник», карта, фильтры в интерфейсе.
- **Озвучка:** TTS, радио-эфир, музыкальные джинглы, голосовые профили.
- **Сеть:** хост-авторитетные новости, дельты, кооп, синхронизация подписок.
- **Снимок мира:** `SimulationSnapshot`, digest, golden, replay.
- **Сохранение игры:** `SaveGame` не содержит `MediaState`; есть отдельный JSON.
- **Доставка:** `NewsQueue` не вызывается; задержка описана в статье, но не отправляет новости.
- **Последствия:** цены, население, репутация, орбиты и границы не меняются.
- **Карта:** реальные позиции `UniverseMap` пока не подставляются; адрес совместим по id.
- **Миссии и контракты:** новости не создают задания и не меняют розыск.

---

## 14. План интеграции

### 14.1. CosmicEvents и A-Life

1. Хост создаёт `MediaArticleGenerator` рядом с `CosmicEventDirector`.
2. На `Started` события вызывается `MediaEventSignal.FromCosmic(activeEvent)`.
3. `GenerateEdition` получает издания региона/фракции и наблюдателя текущей системы.
4. Статьи добавляются в `MediaFeed`; `SilentOutlets` можно логировать для диагностики.
5. `MediaState` сохраняется в `ALifeSaveState` (не в `SimulationSnapshot`).

### 14.2. `NewsQueue`

1. `MediaArticle.SourceLine`/`Title` дают готовую строку для `NewsQueue.Publish`.
2. `NewsDeliveryChannel` выбирается по `MediaOutlet.Reach`.
3. Задержка `MediaArticle.DelaySeconds` может уточняться `NewsQueue.ComputeDelaySeconds`.
4. Слухи (`IsRumor`) идут каналом `Rumors`, подтверждённые — локально/регионально.

### 14.3. Карта и координаты

1. Заменить `ApproximatePosition` на реальные `UniverseNode.PositionLy`.
2. Использовать `MediaAddressFormatter.FormatFull` в карточке события и маршруте.
3. Добавить слои «издания», «новости региона», «молчание» на `UniverseMap`.
4. Синхронизировать `SectorIndex`/`BodyIndex` с расширенным адресом карты.

### 14.4. Диагностический журнал

1. Записывать `eventId`, `outletId`, `articleId`, адрес, время, задержку и статус.
2. Фильтры по изданию/теме/важности/региону.
3. Отдельно показывать `SilentOutlets` — кто промолчал и почему.
4. Экспорт JSON через `MediaSaveState` без влияния на симуляцию.

### 14.5. UI

1. `MediaFeed.Query` → список ленты; `MediaText.ArticleHudLine` → HUD.
2. `MediaText.ArticleTerminalText` → терминал/Галнет.
3. `MediaText.ArticleNewspaperText` → экран «Вестник».
4. Подписки и приоритеты — через команды/интенты, без прямой мутации мира.

---

## 15. Риски и ограничения

- **Приближённые координаты.** До интеграции с картой дистанции условны; направление и задержка
  пересчитываются после подключения реальных позиций.
- **Нет физического применения.** Важность, опасность и последствия — тексты и числа; экономика,
  население, орбиты и репутация пока не меняются.
- **Молчание вероятностно.** `SilencePermille` и порог важности дают детерминированный, но не
  «ручной» список изданий; игровой слой должен решать, показывать ли молчание.
- **Задержка не доставка.** `DelaySeconds` — свойство статьи; `NewsQueue` подключается отдельно.
- **Тексты — русские шаблоны.** Это не локализация: язык издания — лор-поле, а не полноценный
  перевод. Инопланетные языки подключаются через `Language`/переводчики.
- **Версии контента.** Изменение каталога или шаблонов меняет тексты; для совместимости сейвов
  нужно увеличивать `ContentVersion`/`RulesetVersion`.
- **Культура.** Все числа и даты — `InvariantCulture`; русские строки предназначены для UI.

---

## 16. Следующие шаги

1. `AlienMediaPhase1`: `NewsQueue` + `MediaFeed` + задержки доставки.
2. `AlienMediaUi`: терминал/Галнет/«Вестник», подписки, фильтры, непрочитанное.
3. `AlienMediaMap`: реальные координаты `UniverseMap`, слои изданий и новостей.
4. `AlienMediaLanguage`: переводы, инопланетные названия, TTS-озвучка.
5. `AlienMediaA-Life`: влияние новостей на розыск, репутацию, контракты и миссии.
6. `AlienMediaNet`: хост-авторитетные подписки и дельты ленты.