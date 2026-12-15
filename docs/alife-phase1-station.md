# Dark Space — A-Life Phase 1: «Живая станция» (станционный хаб)

**Дата:** 2026-12-15
**Статус:** Phase 1 для станционного хаба реализована поверх детерминированного ядра `src/Core/ALife/**`.
**Основание:** `ROADMAP.md` (волна 1: «A-Life, волна 1 — „дышащий“ рынок, табло-новости, слухи бармена, настроение станции, „Пока вас не было“»), `docs/alife-simulation-architecture.md`, `docs/alife-phase0-implementation.md`, `docs/alife-content-economy-ideas.md` (K1/E1/E2/E5/N4/K2/A3), `docs/station-hub-world.md`.
**Область изменений:** `src/Core/ALife/**` (новый файл `LivingStation.cs` и аддитивный член `StationLife` в `ALifeDomain`), `src/UI/Gameplay/Hub/**`, `src/Gameplay/Station/**`, новый тест `tests/UnitTests/LivingStationTests.cs`, этот документ. `ROADMAP.md`, `README.md`, `MEMORY.md`, `GuideContent.cs`, `project.godot`, меню, сеть, `SystemFlightView.cs`, `RunSummaryPanel.cs`, `SettingsPanel` и golden/снимок симуляции не изменялись.

---

## 1. Решение по флагу Phase 0 и golden

`ALifeConfig.Enabled` по-прежнему `false` по умолчанию. Phase 0 слой (`LivingUniverse`, экономика, фракции, новости, digest) **не включался глобально** и не подключался к `WorldSimulation`/`SimulationSnapshot`/сети. Golden, `SnapshotDigest` и существующие ALife/хаб-тесты остались прежними.

Для хаба сделан **явный отдельный фасад**:

- `LivingStationGenerator.Generate(LivingStationRequest)` — чистая детерминированная функция без состояния мира и без записи в ядро;
- вход полностью инъецируется: `worldSeed`, `galaxyIndex`/`systemIndex`, `stationName`, `hostPlanetType`, `runIndex`, `timeSeconds`, `visitNumber` (+ необязательные `economy`/`faction` и прошлый визит);
- используются те же примитивы, что и Phase 0: `ALifeSeeds.For`/`Mix`/`Range`/`Signed`, домен `ALifeDomain.StationLife`, `LivingStationLabels`, `StationEconomyProfiles`, `CommodityCatalog`, `NewsCategory`;
- слой возвращает только данные/текст. Он не меняет цены, запас, `StationMarket`, `StationSnapshot`, `SimulationSnapshot`, сеть и баланс — даже если играет в хабе при выключенном Phase 0.

Почему так: включение `ALifeConfig.Enabled=true` в симуляции уже сейчас означает интеграцию с рынком/снимком/сетью/сейвом (Phase 1 ядра), что затронуло бы golden и тесты других подсистем. Для пользовательской «живой станции» нужен только детерминированный контентный слой, поэтому он вынесен в явный фасад и не зависит от флага Phase 0.

Внутри `src/Core/ALife/LivingStation.cs` нет системных часов, системного генератора случайных чисел, `Guid.NewGuid`, строковых хешей .NET и зависимости от текущей культуры; время и номер визита приходят снаружи.

---

## 2. Что реализовано в ядре (`src/Core/ALife/LivingStation.cs`)

### 2.1. Модели

| Тип | Назначение |
|---|---|
| `StationMood` (`Calm`/`Uneasy`/`Bustling`/`Gloomy`) | Ось настроения: «спокойно / нервно / ажиотаж / уныние». |
| `StationTraffic` (`Quiet`/`Steady`/`Busy`) | Вторая ось: загруженность дока («тихо / обычно / многолюдно»). |
| `LivingStationNews` | Новость табло: `Code`, `Category`, `Text`, `ImportancePermille`, `CreatedSecond`. |
| `StationPriceRumor` | Ценовой слух: товар QQ23, направление, уверенность 300..699‰, текст. Только текст, цены ядра не меняются. |
| `BartenderRumor` | Реплика бармена с кодом темы (`traffic`, `shortage`, `faction`, `architect`, `prihod`) и текстом ≤ 74 символов. |
| `StationVisitChange` | Пункт «Пока вас не было» (`shift`, `mood`, `traffic`, `news`, `same`). |
| `LivingStationVisitRecord` | Итог визита для журнала: время, смена, номер визита, настроение, трафик, коды новостей. |
| `LivingStationRequest` / `LivingStationSnapshot` | Вход/выход фасада; снимок содержит 2–4 новости, 2–3 ценовых слуха, 3 реплики бармена, 1–3 пункта «Пока вас не было», настроение/трафик и их подписи. |
| `LivingStationVisitLedger` | Сессионный журнал прошлых визитов по ключу `(worldSeed, galaxy, system, stationName)`; в сейв не входит. |

### 2.2. Детерминизм

- Корневой сид станции: `worldSeed` + `systemKey` + нормализованное имя станции + тип планеты-хоста + `runIndex` + `galaxyIndex` (через `ALifeSeeds.Mix`).
- Эпоха контента: `epoch = max(0, timeSeconds) / 300` (экономические сутки); ключ визита: `ALifeSeeds.For(root, StationLife, systemKey, epoch, PurposeCycle, visitNumber)`.
- Настроение: хеш → 0..999 с поправками на экономику/фракцию (`EconomyMoodBias`/`FactionMoodBias`), градации `<300 / <550 / <800 / ≥800`; трафик — отдельный хеш с поправкой на настроение.
- Новости: 2–4 различных темы из 11 (шаг взаимно прост с 11); сортировка по важности и коду (ordinal). Все тексты ≤ 52 символов.
- Ценовые слухи: 2–3 различных товара QQ23 (шаг взаимно прост с 17); направление смещено профилем экономики (`StationEconomyProfiles.IsProduced/IsConsumed`), но это только текст.
- Реплики бармена: 3 различные темы из 5 (`traffic`, `shortage`, `faction`, `architect`, `prihod`), по 2 варианта фразы на тему.
- «Пока вас не было»: при `PreviousVisit == null` список пуст и `WhileAwayElapsedSeconds == 0`. При повторном визите формируются 1–3 пункта: смена (`shift`), настроение (`mood`), трафик (`traffic`), новые коды новостей (`news`); если изменений нет — одна нейтральная строка `same`.
- Все числа форматируются через `CultureInfo.InvariantCulture`; строки-ключи сравниваются ordinal.

### 2.3. Публичный API (кратко)

```csharp
var request = new LivingStationRequest(
    worldSeed, systemIndex, stationName, hostPlanetType,
    runIndex, timeSeconds: 600, visitNumber: 2,
    economy: EconomyType.Agricultural, faction: FactionType.FreeClans,
    previousVisit: previousRecord);

LivingStationSnapshot snapshot = LivingStationGenerator.Generate(request);
LivingStationVisitRecord record = snapshot.ToVisitRecord();

var ledger = new LivingStationVisitLedger();
LivingStationVisitRecord? previous = ledger.GetPrevious(worldSeed, 0, systemIndex, stationName);
ledger.Record(worldSeed, 0, systemIndex, stationName, record);
```

---

## 3. Интеграция в хаб

### 3.1. CRT-табло новостей (`HubCrtScreen` + `StationHubView`)

- В `HubCrtScreen` добавлен режим `ScreenMode.StationNews` и метод `ConfigureStationNews(mood, moodLine, newsLines, tickerLines)`.
- Рисуется в том же `SubViewport` 320×180: заголовок «ТАБЛО СТАНЦИИ · <настроение>» (цвет зависит от настроения), строка настроения/трафика, 2–4 строки новостей с поочерёдной подсветкой и бегущая строка ценовых слухов внизу. Длинные строки подрезаются по ширине (`FitText`), внешние ассеты не используются.
- `StationHubView.SetLivingStation(snapshot)` обновляет CRT-табло в зале шлюза (`_crtGate`) и вызывается контроллером хаба при каждом входе/возврате. При повторном `Begin`/без снимка табло возвращается к прежнему табло рейсов.
- Существующие режимы `Departure`/`Contracts`/`BarMenu`/`Kiosk` и их вызовы не менялись.

### 3.2. Бармен

- В `StationNpcCatalog` добавлен `WithLivingStationRumors(npc, rumors)`: для бармена заменяет узел `rumors` на 2–3 реплики из `LivingStationSnapshot.BartenderRumors`; если реплик 2 — добавляется заголовок «Слухи сегодня такие:», если 3 — три строки; тексты обрезаются до `MaxLineLength`.
- `StationHubController.OnNpcInteracted` после `WithMemory` применяет `WithLivingStationRumors` для роли `Bartender`.
- Диалоги, выборы, «память NPC», исповедь монаха и их поведение не изменялись.

### 3.3. «Пока вас не было»

- `StationLivingSession` держит `LivingStationVisitLedger` текущей игровой сессии и привязывается к объекту `GameContext.Session` (новая игра/сброс сессии очищают журнал). Журнал переживает «хаб → полёт → доковый хаб» и «Ещё рейс» (новый контроллер в доке видит прошлую запись), в сейв не пишется.
- `StationHubController` при создании строит снимок: время берётся из `SimulationSnapshot.SimTime` (в доке через `ALifeClock.FromSimTime`) или из прошлого визита + 300 с (предрейсовый хаб), `visitNumber = previous + 1`, экономика/фракция — из снимка/модели. После `Refresh` вызывается `_hub.SetLivingStation(...)`.
- Новый оверлей `StationLifeOverlay` (слой `UiCanvasLayer`, `MouseFilter=Ignore`) показывает карточку «ПОКА ВАС НЕ БЫЛО · N мин» с 1–3 пунктами в левом нижнем углу (640×480, строки подрезаются `StationHubUiTheme.FitSingleLine`), сама гаснет через 12 с. На первом визите карточка не показывается. При открытии модальных панелей/посадке карточка скрывается, чтобы не мешать управлению.

### 3.4. Рынок/настроение в хабе

- `StationHubInfoOverlay` получил строку `SetLivingStationLine`: настроение/трафик + первый ценовой слух (или первая новость), отображается в правой инфо-плашке и обновляется в `Refresh`. Это выполняет п. «рынок (MarketPanel или хаб): отображение слуха/настроения» без правки `MarketPanel`/`SystemFlightView` и без влияния на торговлю/цены ядра.
- Ценовые слухи также идут бегущей строкой на CRT-табло станции.

---

## 4. Тесты и проверки

Новый файл `tests/UnitTests/LivingStationTests.cs` (14 тестов, только Core, без Godot/сети/системного времени):

- детерминизм одинакового входа;
- разные сиды и разное время дают разные новости/слухи/снимок;
- влияние имени станции и номера визита;
- границы коллекций и текстов (2–4 новости, 2–3 слуха, 2–3 реплики, лимиты длины, уникальность кодов/товаров);
- покрытие тем бармена по сидам (`traffic`/`shortage`/`faction`/`architect`/`prihod`, «Приход», «Архитектор»);
- первый визит — «Пока вас не было» пусто; повторный — 1–3 непустых пункта, включая `shift`;
- журнал визитов и сквозной сценарий первого/второго визита;
- культуронезависимость (`ru-RU` vs `en-US`);
- вывод экономики/фракции из `ALifeSystemStatics.Describe` при незаданных явно;
- валидация аргументов;
- неизменность `StationMarket` и выключенность `ALifeConfig.Enabled` по умолчанию после генерации;
- статическая проверка исходников `src/Core/ALife/LivingStation*.cs` на отсутствие системных часов/ГПСЧ/Guid.

Команды и результаты на момент коммита:

- `dotnet build DarkSpace.sln -v q` — **0 предупреждений, 0 ошибок**.
- `dotnet test tests/UnitTests/UnitTests.csproj` — **1159/1159 пройдено** (включая существующие ALife/Holliday/хаб-тесты и 14 новых).
- `dotnet test tests/IntegrationTests/IntegrationTests.csproj` — **24/24 пройдено**.

---

## 5. Ограничения, риски и что осталось

1. **Ручной визуальный smoke на 640×480 обязателен:** в этом окружении Godot не запускался. Нужно глазами проверить в хабе: табло `ScreenMode.StationNews` в зале шлюза (2–4 строки + бегущая строка), плашку «Пока вас не было» в левом нижнем углу (не перекрывает промпт `[E]`/удержание выхода, гаснет), строку настроения/слуха в правой инфо-плашке (не расползается при длинном названии станции/товара), диалог бармена (ветка «Какие слышны слухи?»).
2. **Живой пересчёт в одном открытом хабе не делается:** снимок строится при входе/возврате в хаб (новый контроллер/новый `Begin`). Если игрок долго стоит в одном хабе, табло не меняется до следующего входа — осознанно, чтобы не тратить кадры и не менять детерминизм.
3. **Журнал визитов не сохраняется:** «Пока вас не было» живёт в рамках процесса/сессии (`GameContext.Session`) и переживает рейс/«Ещё рейс», но после перезапуска игры первый визит снова пуст. Для сохранения нужен сейв v2 / `ALifeSaveState` (отдельная задача Phase 1 ядра).
4. **Слухи — только текст:** цены, запас, торговля и доска контрактов не читают `LivingStationSnapshot`; интеграция «дышащего рынка» (E1/E2/E3/E5) в `StationMarket`/`WorldSimulation` остаётся отдельной задачей ядра и не входила в этот слой, чтобы не затронуть golden.
5. **Темы/тексты:** контент статичен (11 тем новостей, 5 тем бармена, 2 фразы на тему); для расширения достаточно добавить шаблоны и поднять версию/сид фасада, не трогая Phase 0.
6. **Проверка компиляции UI без Godot:** сборка `DarkSpace.sln` проходит, но поведение `Control.Draw`/`SubViewport` проверяется только в движке — см. п. 1.
