# Dark Space — «Инопланетные СМИ»: расширение (media-expansion)

**Дата:** 2026-12-19
**Статус:** ядро и UI-адаптер расширены, тесты добавлены.
**Область:** `src/Core/Media/**`, `src/Core/Media/Reader/**`, `src/UI/Gameplay/Media/AlienMediaPanel.cs`,
`tests/UnitTests/Media*Tests.cs`.
**Что НЕ менялось:** симуляция, `SimulationSnapshot`, golden-снимок, физика, экономика, сеть,
`SaveGame`, схема JSON СМИ (schema 1), существующие формулы названий/шаблонов.

> Расширение остаётся **презентационным слоем**: ни один новый тип не входит в снимок мира и не
> меняет golden-хэш `7dcd9848…`. Схема сохранения СМИ не менялась: уточнения и розыскные новости
> используют те же `MediaArticle`, что и обычные публикации.

---

## 1. Что добавлено

### 1.1. Медиасети фракций — `MediaNetwork.cs`

- `FactionMediaProfile` / `FactionMediaCatalog` — для каждой из 6 фракций заданы свои каналы
  (агентство, вещание, соцсеть, таблоид, бюллетень, наука/торговля/флот), языки, флагман и девиз.
- `MediaNetworkGenerator.Build()` — детерминированно строит полную сеть (36 изданий) по мировому
  сиду через существующий `MediaOutletGenerator`; язык изданий берётся из профиля фракции.
- `MediaNetwork` — неизменяемый каталог с поиском по фракции, архетипу, флагману и id.
- `MediaState.AddNetwork(network)` — добавляет сеть в состояние.

### 1.2. Редакционная линия — `MediaEditorialLine.cs`

- `MediaStance` (поддержка → враждебность), `MediaEditorialView` и `MediaEditorialLine.Describe`.
- Позиция выводится из предвзятости, архетипа, темы и таблицы отношений фракций; не меняет текст
  статьи, не хранится в сейве.
- Используется в карточке статьи читателя строкой «Линия: …».

### 1.3. Версии, слухи, опровержения — `MediaCorrection.cs`

- `MediaCorrectionKind`: `Correction`, `Retraction`, `Denial`, `RumorConfirmed`, `RumorDebunked`.
- `MediaCorrectionGenerator.TryGenerate` / `Build` / `ToArticle` превращают уточнение в обычную
  статью с тем же `EventId`, новым `Id`, более поздним временем и согласованными флагами
  `IsRetraction`/`IsRumor`. `MediaState.PublishCorrection` добавляет её в ленту.
- Читатель показывает строку «Версии: опровержение — …, слух — …» по другим версиям события.

### 1.4. Розыск с координатами и миссией — `MediaWanted.cs`

- `MediaWantedBulletin` — цель, заказчик, преступление, точные координаты (`FormatFull`/`FormatShort`),
  награда, опасность, срок, `MissionId`.
- `MediaWantedBuilder.Create` детерминированно считает id, награду и миссию; `ToSignal()` отдаёт
  событие `PlayerWanted` в СМИ; `MediaState.PublishWanted` публикует его.
- `MediaStationDesk.PublishSignal` принимает готовые события (войны, розыск, контракты) и
  игнорирует повторы; для `EventId == 0` выводит стабильный id.

### 1.5. Карта, миссии, Галнет — `MediaIntegration.cs`

- `BuildMapMarkers` / `BuildMarker` — метки карты с адресом, координатами, приоритетом и подписью.
- `BuildMissionLeads` / `TryBuildMissionLead` — наводки на миссии (поимка, конвой, поставка,
  разведка, спасение, следствие) с наградой, сроком и координатами; дубликаты событий схлопываются.
- `BuildDigest` — утренняя сводка Галнета: главная новость, секции по темам, подписки, непрочитанное.
- `MediaStationDesk.CaptureDigest`, `CaptureMapMarkers`, `CaptureMissionLeads` — готовые вызовы для
  терминала/хаба.

### 1.6. Репутация, подписка и доступ — `MediaReputation.cs`

- `MediaOutletStanding` / `MediaReputation.Compute` — наблюдаемая надёжность издания по ленте
  (подтверждено/не подтверждено/слух/оспорено/опровергнуто) с учётом доверия издания.
- `MediaAccessPolicy.Evaluate` — свободный доступ, подписка (цена из доверия/репутации/дальности)
  или допуск по репутации у фракции (`CredentialStanding = 200`). Статьи не скрываются: UI
  показывает условие доступа.

### 1.7. Перевод и инопланетный язык — `MediaLanguageCatalog.cs`, `MediaReaderTranslation.cs`

- `MediaLanguageProfile` — письменность, самоназвание, уровень переводчика 1..3, образец фразы.
- `MediaReaderTranslation.Translate` — словарь известных слов по языку, транслитерация неизвестных
  тем же движком, что и режим оригинала, подстрочник, словарь (до 12 пар) и уверенность 0..1.
- `MediaReaderAlienText` сохранён как низкоуровневый рендер; читатель использует переводчик и
  показывает `SummaryLine` (язык, письменность, переводчик, уверенность).

### 1.8. Читатель и UI

- `MediaReaderFilter`: новые фильтры `Language`, `OwnerFaction`, `Bias`, а также
  `HasOutletProfileFilter`; `MediaReaderModel` получил `SetLanguage`/`CycleLanguage`,
  `SetOwnerFaction`/`CycleOwnerFaction`, `SetBias`/`CycleBias`.
- `MediaReaderDetail`: `Translation`, `EditorialLine`, `StandingLine`, `AccessLine`,
  `CorrectionLine`, `MissionLine`.
- `MediaReaderOutletRow`: `Accuracy01`, `AccuracyLabel`, `AccessLabel`.
- `AlienMediaPanel`: клавиши `L` (язык), `N` (владелец), `C` (предвзятость), строка фильтра
  показывает выбранные значения; карточка статьи дописывает линию, надёжность, доступ,
  версии, наводку и словарь переводчика.

---

## 2. Детерминизм и совместимость

- Новые ветки сидов: `MediaSeedPurpose` 18..23 (`ArticleCorrection`, `CorrectionId`, `WantedNotice`,
  `WantedReward`, `MissionLead`, `MissionReward`). Существующие значения 1..17 не менялись,
  `ContentVersion`/`RulesetVersion` остались 1, поэтому старые сейвы и тексты статей совместимы.
- Запрещённые API отсутствуют: без `System.Random`, `DateTime`, `Guid`, `GetHashCode`, Godot,
  консоли и текущей культуры. Проверяется `MediaForbiddenApiTests`.
- `MediaPublisher`/`MediaState` по-прежнему не входят в `SimulationSnapshot` и `SaveGame`;
  golden-снимок `7dcd9848…` не изменяется.

## 3. Бесшовный мир

- Все новые сущности — чистые ядра/presentation-контракты: сети, метки карты, наводки и сводка
  строятся из уже живущей ленты в общей сцене, без новых сцен, загрузочных экранов, телепортов
  и шторок.
- Панель СМИ остаётся оверлеем поверх хаба/терминала; метки и наводки можно рисовать на
  `UniverseMap` и доске контрактов по каноническому адресу (`CosmicEventAddress.CanonicalId`).
- Стриминг/LOD не затрагиваются: объёмы ограничены (сеть 36 изданий, метки 32, наводки 8,
  сводка 64 статьи), вычисления детерминированы и не требуют тика симуляции.

## 4. Тесты

Добавлены:
- `MediaNetworkTests` — сеть фракций, уникальность, флагманы, соцсети, языки, `AddNetwork`.
- `MediaEditorialLineTests` — позиции, рамки, симметрия отношений фракций.
- `MediaCorrectionTests` — уточнения/опровержения, валидность статей, лента, детерминизм.
- `MediaWantedTests` — координаты, награда, миссия, сигнал, публикация.
- `MediaIntegrationTests` — метки карты, наводки, сводка Галнета.
- `MediaReputationTests` — наблюдаемая репутация и доступ.
- `MediaTranslationTests` — словарь, транслитерация, уверенность, лимит глоссария.
- `MediaReaderExpansionTests` — новые фильтры, строки карточки, режим оригинала.
- `MediaStationDeskExpansionTests` — `PublishSignal`, `CaptureDigest`, метки и наводки станции.

Проверка: `dotnet build DarkSpace.sln` — 0/0; `tests/UnitTests` — 8593 passed;
`tests/IntegrationTests` — 51 passed.

## 5. Ограничения

- Перевод — игровой словарь + транслитерация, а не полноценная лингвистика; уверенность
  оценочная.
- `MediaIntegration` готовит контракты для карты/миссий, но не создаёт контракт в игровой
  экономике и не меняет розыск игрока: это делает вызывающий слой через команды.
- `MediaAccessPolicy` не скрывает контент, а только сообщает условие доступа.
- Сети фракций — дополнительный каталог; `MediaStationDesk` по-прежнему генерирует 16 изданий
  станции, чтобы не менять существующий демо-мир и его тесты.
