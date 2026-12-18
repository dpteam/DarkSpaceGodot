# MEMORY.md — Долговременная память проекта Dark Space

> Этот файл — «мозг» проекта. Если ты вернулся сюда через месяц (или через 2000 лет, как обещал Великий Архитектор),
> прочитай его первым. Здесь: что уже сделано, что сломано, почему приняты те или иные решения и что мы задумали на будущее.

**Формат ведения:** новые записи — сверху внутри своей секции. Даты в формате `ГГГГ-ММ-ДД`.

## Актуальный срез проекта

- Репозиторий: https://github.com/dpteam/DarkSpaceGodot; автор: **DartPower**.
- По решению пользователя остаёмся на **Godot 4.7.1 stable .NET / net8.0**; dev-релизы не используем.
- Актуализация документации: **2026-12-18**.
- `main` — единственная ветка; main-only процесс по решению DartPower.
- **ПРАВИЛО (DartPower, 2026-12-17):** **бесшовный мир — обязательное правило** (`AGENT.md` §3.2,
  `.opencode/skills/darkspace-godot/SKILL.md`): вся игра — один непрерывный мир; планеты/станции/
  города/корабли/интерьеры — реальные объекты в космосе/на поверхности, а не отдельные сцены и
  уровни; никаких новых загрузочных экранов, подмены сцен, телепортов и кат-сцен-шторок; стриминг
  детерминированный (сиды/LOD/пулы/якоря/floating origin/бюджеты LowSpec). Каждый субагент обязан
  прочитать §3.2 и в отчёте указать, как фича ложится в бесшовный мир; временные legacy-оверлеи
  помечать как техдолг с планом вытеснения.
- **ПРАВИЛО (DartPower, 2026-12-16):** перед каждым релизом/крупной фичей обязательно самим
  прогонять E2E-плейтест (соло и кооп): меню → станция → контракт → полёт → посадка/стыковка → сдача →
  «Полётный лист» → «Ещё рейс»; пауза `Esc` в меню/хабе/полёте/сети/панелях; управление клавиатурой и
  падом; звук; читаемость UI на 640×480; реальный хост+клиент через master/relay; искать и чинить
  банальные UX-баги до релиза, а не ждать, пока их найдёт владелец.
- **ПРАВИЛО (DartPower, 2026-12-15):** мастер+relay сервер `servers/DarkSpace.Servers` (режим `all`,
  TCP 27500/27501, `--public-host play.dartpower.xyz`, публичный вход `http://play.dartpower.xyz:27500`)
  держать запущенным в фоне постоянно. Останавливать только когда нужно обновить серверный EXE/код или
  выпустить релиз, затем сразу перезапускать (`servers\restart-server.cmd` / `servers\stop-server.cmd`).
  Брандмауэр: правило «Dark Space Multiplayer (TCP 27500-27502)» добавлено. На 2026-12-15 сервер работает.
- Последняя локальная проверка: **7727 unit + 50 integration tests**, сборка без предупреждений и ошибок (Windows, Debug); golden `darkspace-snapshot-v9` (`7dcd9848…`). Версия: **0.3.0**.
- Сильная часть: процедурное главное меню с планетой и first-person Elite cockpit.
- Реализовано: детерминированная процедурка, физика/орбиты, масштаб системы, станции, рынок Elite `QQ23`,
  loopback client/server.
- Ближайший план переделки: [`ROADMAP.md`](ROADMAP.md).
- Пользовательские идеи: процедурные 3D-текстуры планет как в меню, посадка в духе No Man's Sky,
  улучшение кнопок меню, дальнейший порт космических систем Elite.

Документация проекта теперь разделена так: `README.md` — быстрый вход, `ROADMAP.md` — план работ,
`AGENT.md` — правила разработки, этот файл — исторические решения и ограничения. Старые записи
changelog ниже сохраняются как история и не считаются актуальным описанием всех текущих файлов.

---

## 1. История изменений (Changelog)

### [Unreleased]

#### Материалы Serious Engine: пресеты Detail и MultiLayer — 2026-12-18

- **Шейдеры:** `assets/shaders/materials/detail.gdshader` (база + деталь с `UV * detail_tiling`,
  цвет = `base.rgb * (detail.rgb * 2)` — аналог `DST_COLOR * SRC_COLOR`) и
  `assets/shaders/materials/multilayer.gdshader` (база `UV * base_tiling` + второй слой
  `UV * detail_tiling`, `mix(base_rgb, layer_rgb, layer_sample.a)`).
- **Один проход вместо второго blend-прохода Serious Engine:** Compatibility/ANGLE и LowSpec/H700
  получают по два `sampler2D` без `SCREEN_TEXTURE`/`DEPTH_TEXTURE`, cubemap, циклов и анимаций,
  поэтому шейдеры статичные и одинаково выглядят на 640×480.
- **Флаги без второй версии шейдера:** `render_mode cull_disabled` + `if (!FRONT_FACING && !double_sided) discard;`
  (на изнанке нормаль переворачивается), `full_bright` уводит цвет в `EMISSION` при `ALBEDO = 0`,
  `overbright` 1…2; база режется `ALPHA_SCISSOR_THRESHOLD` (0.5) с `depth_prepass_alpha`.
- **C#:** `src/UI/Rendering/MaterialPresets.Detail.cs` — `MaterialPresets.Detail(...)`,
  `MaterialPresets.MultiLayer(...)`, `ClampTiling` (0.01…64) и имена шейдеров; общий
  `MaterialPresets.cs` не менялся, поэтому семьи пресетов по-прежнему собираются параллельно.
- **Проверено:** `dotnet build DarkSpace.sln` 0/0; **7736 unit + 50 integration**; новые тесты —
  `tests/UnitTests/MaterialPresetsDetailTests.cs` (uniform'ы, кламп тайлинга, формулы слоёв,
  `cull_disabled`+`discard`, отсутствие screen/depth-текстур, детерминизм partial-методов);
  шейдеры загружаются Godot 4.7.1 (headless) без ошибок парсинга; golden `darkspace-snapshot-v9`
  (`7dcd9848…`) не затронут — в игровой логике ничего не менялось.

#### Раунд бесшовности и UX-багфиксов (wave 5) — 2026-12-18

- **13 параллельных веток:** HUD полёта/хаба/путеводителя, настройки HUD и экрана, дневник, док/отстыковка,
  карты системы и мироздания, вёрстка путеводителя, Stretch/Pixel Perfect, бесшовная посадка и бесшовный
  старт смены в доке станции.
- **HUD:** пустые карточки (журнал заданий, «Связь тиха») больше не висят; ambient скрывается сам;
  при открытии любой модалки HUD уступает; в хабе вывески-таблички больше не рисуются по букве в столбик;
  раздел «ИНТЕРФЕЙС / HUD» (минимальный HUD, авто-скрытие, трекер/станция/новости, прозрачность, масштаб).
- **Дневник:** `U` и пункт паузы работают в полёте, хабе, интерьере и доковом хабе (не был сконфигурирован
  `DiaryHost` в хабе; хост полёта перекрывался HUD-слоем).
- **Док:** посадка в корабль из хаба отправляет детерминированный `UndockStationCommand` — «Вы уже на станции»
  при обратной стыковке убрано; одинаковые уведомления схлопываются.
- **Карты:** система — мышь (hover/ЛКМ/двойной клик), колесо-зум, драг, Tab = тумблер карты, Esc/ПКМ закрывают;
  мироздание — зум под курсором, клики по кнопкам/маркерам, ESC закрывает ровно один слой (без залипших контекстов).
- **Экран:** режимы **Stretch** и **Pixel Perfect** (плюс «Вписать»/«Вручную» и ось растяжения) в настройках;
  настройки окна больше не сбрасываются при выходе в меню и переживают перезапуск.
- **Бесшовность:** старт новой смены — сразу в 3D-хабе станции внутри `SystemFlightView` (без отдельной сцены,
  карточки «СМЕНА НАЧАЛАСЬ» и «пропустить»); посадка/взлёт — без непрозрачной шторки, с непрерывными небом/светом
  и предсборкой участка.
- **Проверки:** сборка 0/0; **7727 unit + 50 integration**; golden `darkspace-snapshot-v9` (`7dcd9848…`)
  не изменился; подробности — `docs/bugfix-wave5.md`.

#### Экран: режим и размер окна больше не сбрасываются — 2026-12-18

- **display persist:** `DisplaySettings` получил `CaptureWindowedSize` (реальный размер оконного
  режима — перетаскивание рамки/maximize) и `MatchesDefaults`; новый чистый
  `DisplaySettingsMigration` терпимо читает секцию `display` (строковые enum, числа в строках,
  миграция `fullscreen`, безопасные дефолты), `GameSettings.TryFromJson` восстанавливает экран
  даже из повреждённого файла, `SettingsStore.EnsureDisplayLoaded` сверяет память с диском и не
  даёт откатиться на дефолты. Экран пишется **сразу** при изменении (`SettingsStore.SaveNow` в
  секции «ЭКРАН», переключателе полноэкранного режима и F11/Alt+Enter), `DisplayManager` применяет
  сохранённое до показа меню (`ApplyPersisted`) и flush-ит настройки при закрытии окна; 9 новых
  тестов (`DisplayPersistenceTests`), `docs/display-settings.md`. Golden v9 не тронут.

#### Настройки HUD «ИНТЕРФЕЙС / HUD» — 2026-12-18

- **Раздел HUD в настройках:** `HudSettings` (Core, JSON-секция `hud`, версия схемы 1) —
  минимальный HUD «одна строка», авто-скрытие ambient-строк (порог 3–20 с), выключатели
  трекера заданий, карточки станции и новостей/бегущей строки, непрозрачность 60–100 %,
  масштаб 75–150 %. `HudVisibilityPolicy` — чистая политика видимости для оверлеев.
- **UI — тонкий слой:** под-вкладка «HUD» в панели «ГРАФИКА И ЭФФЕКТЫ» строится из
  `VisualEffectsCatalog` (8 новых ручек), значения применяются живьём через
  `HudSettingsAccess`; «СБРОС» возвращает и эффекты, и HUD.
- **Хуки без переписывания вёрстки:** `RunHudOverlay` (минимальный режим, трекер/лента/розыск/
  компас, непрозрачность), `QuestHudPrompt` (трекер заданий), `StationHubInfoOverlay`
  (карточка станции и строка новостей), `CrewOverlay`/`HubChatOverlay` (авто-скрытие
  компактного чата), `SystemFlightView` (панель систем, карточка онбординга, подсказки).
- **Миграция:** старый `settings.json` без секции `hud` получает дефолты, а масштаб HUD из
  `visualEffects.hudScalePercent` переносится в `hud.scalePercent` (секция эффектов хранит
  зеркало, движок читает одно значение). +14 unit-тестов.

#### Старт из дока станции — 2026-12-18

- **`4426c99` — старт из хаба = отстыковка:** новая команда `UndockStationCommand`
  (`CommandType.UndockStation`, Pilot-роль, `CommandCodec`/`NetCommandHelper`) — детерминированный
  переход Undock/Launch в ядре: позиция остаётся в док-точке (без телепорта и смены сцены), нос по
  нормали дока, скорость обнуляется в локальном фрейме планеты-хозяина (EliteAligned привязывает
  фрейм), повторная стыковка `G` доступна сразу. `StationHubView.onBoardShip` →
  `SystemFlightView.OnDockedHubBoardShip` шлёт команду и закрывает оверлей; отмена хаба по-прежнему
  оставляет корабль в доке. Обходной путь контракта в системе != 0 использует `UndockStation` вместо
  микро-тяги (`UndockKickThrust` удалён). `AddNotice` больше не дублирует записи с тем же кодом и
  текстом (заменяет прошлую, свежий Id), HUD-лента (`RunHudOverlay.IngestNotices`) схлопывает строки
  с тем же текстом — «Вы уже на станции» появляется один раз и подсказывает `E`/тягу вперёд.
- **Проверки:** сборка 0/0; **7520 unit + 49 integration**; golden `darkspace-snapshot-v9`
  (`7dcd9848…`) не изменился. Новые тесты: `UndockStationTests` (док → отстыковка → повторный док,
  один notice на повторные отказы, no-op вне дока, кодек), `NetRolePolicyTests`,
  `MultiplayerLoopbackIntegrationTests.Server_UndocksFromStation_AndDocksAgain`; `NoticesTests`
  наполняет лимит ленты разными событиями (одинаковые отказы теперь схлопываются).
- **Бесшовный мир:** старт из хаба — обычный интерактив в той же сцене (`SystemFlightView`), без
  загрузочных экранов и подмены сцены; состояние дока живёт в ядре/снимке и в сети как обычно.

#### HUD хаба: модалки прячут карточки, вывески без вертикального текста — 2026-12-18

- **`4fa0af1` — модалки поверх HUD хаба:** `HubHudChromePolicy`/`HubChromeIdleTracker`
  (`src/Core/UI/HubHudChrome.cs`) — чистая политика: любая модалка хаба, пауза, экран рангов,
  путеводитель, колесо эмоций и сцена старта скрывают шапку/подсказку/промпт/тост
  (`HubHudOverlay.AmbientVisible`), карточку станции и плашку «Пока вас не было»
  (`SuppressedProvider`), трекер заданий (`QuestHudPrompt.CanShow`); после закрытия всё
  возвращается. Карточка станции сворачивается через 20 с простоя и скрывается через 60 с,
  действие игрока (`StationHubView.ActivitySequence`) возвращает полный вид.
- **`4fa0af1` — вертикальный текст вывесок:** `Label3D.Width` — в пикселях, а в вывеску отсека
  мега-хаба уходила метровая ширина, поэтому перенос шёл уже одного символа; `HubSignMetrics.
  WrapWidthPixels` переводит физическую ширину через `PixelSize` (минимум 6 кеглей, предел
  4096 px), текст снова переносится по словам. 12 тестов `HubHudChromeTests`, см.
  `docs/hub-hud-modals-and-signs.md`.

#### HUD полёта: карточки больше не висят вечно и не лезут поверх модалок — 2026-12-18

- **Причина.** `QuestHudPrompt` перестал вызывать `QueueRedraw`, когда политика запрещала показ
  (открыта панель), поэтому последняя отрисованная плашка оставалась на экране; сам трекер рисовался
  всегда, даже при «АКТИВНЫХ 0». Компактный чат (`CrewOverlay`) всегда рисовал строку-статус, а
  станционный `HubChatOverlay` — вечную плашку «ЧАТ · ОБЩИЙ / Связь тиха». Автонавигация в
  «ПРИБЫТИЕ/ОТКАЗ» и станционная подсказка «Контракта нет» оставались до следующей команды.
- **`HudAmbientPolicy` / `HudTransientCard`** (`src/Core/UI`): пустой трекер скрыт (короткий намёк
  через `HudHintSchedule` только после изменения журнала), чат живёт 8 с после последнего сообщения,
  карточка-событие конечно и уступает модалке; `QuestRuntime.ActiveCount/TrackedCount/OfferedCount`.
- **`HudTextFit.SafeWrapWidth`**: нулевая/микроскопическая ширина `DrawString` больше не даёт
  автоперенос по одной букве («буквы столбиком»); в `BaseBuilderPanel` ширина `0f` заменена на
  `NoWrap`.
- Тесты: `HudAmbientPolicyTests` (23); сборка 0/0, **7537 unit**. Панель/чат/трекер возвращаются
  после закрытия модалки, история и непрочитанные не теряются.
- **Бесшовный мир:** изменения только в представлении HUD (слой 1 и слой 20 хаба); мировые сцены,
  якоря, стриминг, снимки и golden v9 не менялись.

#### Карта мироздания: зум, мышь и слои Esc — 2026-12-18

- **Зум (`UniverseMapNavigator`):** новый `ZoomAt` с якорем под указателем — колесо больше не
  «уносит» звезду из-под курсора; панорама масштабируется вместе с видимым радиусом
  (`SetVisibleRadius`), прямые уровни 1–6 через `ZoomToLevel` сохраняют выбор. Панорама прижимается
  к ±`DefaultMaxPanPixels` в ядре (`PanBy`/`SetPan`/`ClampPan`), поэтому drag/WASD/колесо не уводят
  фокус за область карты; `MapUxCamera` использует ту же константу и масштабирует панораму на зуме.
- **Мышь:** панель читает указатель в `_Input` (локальные координаты), а не в `_GuiInput`: клики по
  «+/−/≡/?/◎/&lt;/I», строкам слоёв и маркерам больше не теряются из-за `MouseFilter`/порядка
  Control-ов (в демо-сцене кнопка «Карта мироздания» перекрывала верхний угол панели — теперь панель
  поднимается над ней). Клик использует `UniverseMapHitTest.ClickSlackPixels` (9 px): маркеры 2–3 px
  на отдалении реально прожимаются, наведение остаётся точным (3 px). Наведение кнопок считается по
  отслеженной позиции указателя, а не `GetLocalMousePosition()`. Плашки/легенда/мини-обзор не
  начинают drag и не дают ложное «ПУСТО».
- **Esc/слои (`MapUxOverlayStack`):** поиск/слои/справка — единый стек режимов; Esc/B закрывает ровно
  один слой, затем карту, и не оставляет режим включённым после серии открытий (раньше геймпад B в
  поиске вообще не закрывал слой). Tab предсказуем: слои на клавиатуре, уровни на геймпаде.
- **Контексты (`Controls.Push` → `bool`, `SystemFlightView`):** карта мироздания поднимает
  `FlightModal` только если вершина стека ниже и снимает только свой слой; `_universeMapOpen`
  проверяется до `_mapOpen`, поэтому скрытая карта системы больше не обрабатывает Esc/Tab и не
  снимает чужой контекст (раньше один Esc закрывал два слоя, и после серий открытий ввод залипал).
- **Проверено:** `dotnet build DarkSpace.sln` 0/0; `dotnet test tests/UnitTests` — 7525 (11 новых в
  `MapUxInputLayerTests`: слои Esc, парный Push/Pop на 6 циклов, зум с якорем, кламп панорамы,
  click-slack); `IntegrationTests` — 48; headless smoke главного меню и `UniverseMapPanel.tscn`
  (`--headless --quit-after`) без ошибок; golden `darkspace-snapshot-v9` не тронут.

#### Доступность «Дневника пилота» (diary-access) — 2026-12-18

- **Причина:** контроллер хаба создавал `DiaryHost`, но не вызывал `Configure(worldSeed)` —
  журнал не загружался, `Open()` молча выходил, и `U`/пункт «Дневник пилота» в хабе (доковом
  и предрейсовом) ничего не делали. Хост хаба теперь привязан к мировому сиду, а
  неконфигурированный хост пишет предупреждение в лог (`DiaryHost.IsConfigured`).
- **Контексты:** `InputAction.Diary` разрешён в `Flight`, `FlightLanding`, `StationRoam`,
  `ShipInterior` и в модальных (пауза/меню/диалоги); заблокирован в меню, интро, переходе,
  путеводителе, палитре, сводке и фоторежиме.
- **Входы:** `U` в паузе (`PauseMenuPanel`), пункт «Дневник пилота» в паузе интерьера корабля
  (раньше его там не было), `U` в интерьере (ходьба/обзор заморожены, пока панель открыта),
  повторный `U` закрывает панель.
- **Подсказки:** `PromptFormatter.DiaryHint` (+ `Controls.DiaryHint`) — «· [U] — дневник» на
  клавиатуре и пусто на геймпаде (вход через паузу); в строке-подсказке полёта, станции и
  интерьера.
- **Проверки:** сборка 0/0; **7539 unit** (25 новых в `DiaryAccessTests`); golden
  `darkspace-snapshot-v9` (`7dcd9848…`) не изменился.

#### Путеводитель: сетка 640×480, перенос по словам и прокрутка по строкам — 2026-12-18

- **Причина бага (скриншот):** `GuidePanel` считал координаты только в пикселях кадра 640×480, тело
  статьи обрезалось одной строкой с «…» (`FitText`), длинные подписи шапки/футера рисовались без
  ограничения ширины, а прокрутка считала абзацы, а не визуальные строки. При масштабе интерфейса
  (UI-scale 75–200 %, логический кадр 320×240…853×640) текст уходил за панель и под соседние блоки,
  а нижняя зона тизера наезжала на футер.
- **`src/Core/Guide/GuideTextLayout.cs`:** чистая вёрстка текста — перенос по словам, принудительный
  разрыв длинных слов/URL, `Fit` с многоточием (бинарный поиск вместо O(n²)), `ClampLines` для
  заголовков, `BuildBody` для тела статьи. Замер ширины приходит делегатом `GuideTextMeasure`:
  UI передаёт Godot-шрифт, тесты — детерминированную функцию.
- **`src/Core/Guide/GuideScrollModel.cs`:** неизменяемый `GuideScrollState` (offset/total/visible,
  зажим, `WithWindow`, `LinesAbove/Below`), `GuideScrollBar.Thumb` (ползунок индикатора) и
  `GuideListWindow` (видимые строки, page size, `EnsureVisible` для окон списка).
- **`src/Core/Guide/GuideLayout.cs`:** `GuideLayout.Compute(width, height)` — вся сетка (шапка, колонки
  разделов/статей, разделитель, тело статьи, дорожка прокрутки, нижняя зона) считается от фактического
  размера Control: масштаб `min(w/640, h/480)` в 0.6…1.5, шрифты не мельче 7 px. Нижняя зона пакуется
  снизу вверх по приоритету (подпись → сообщение → кнопка предзаказа → DlcNote → статус), поэтому тело
  и футер не пересекаются даже на 320×240.
- **`src/UI/Guide/GuidePanel.cs`:** тонкий слой — рисует сетку, кэширует перенос тела по (id статьи,
  ширина колонки, кегль), прокручивает по визуальным строкам (колесо/Up-Down/PageUp-Down/драг),
  рисует вертикальный индикатор, ограничивает все подписи через `Fit` (шапка, футер, подсказки,
  DlcNote, оговорка предзаказа). Новых сцен и глобальных состояний нет.
- **Тесты:** `tests/UnitTests/GuideLayoutTests.cs` — 31 тест: перенос/URL/`Fit`/`ClampLines`, скролл
  и ползунок, окна списка, эталонная сетка 640×480, отсутствие переполнения для всех 9 разделов и
  **70 статей** на 5 размерах кадра (320×240…1280×960).
- **Проверки:** сборка 0/0; **7545 unit + 48 integration**; golden `darkspace-snapshot-v9`
  (`7dcd9848…`) не тронут; подробности — `docs/guide-update-2026-12.md` (§7).

#### Бесшовная посадка/взлёт: без шторки, непрерывное небо и свет — 2026-12-18

- **`f82e29e` — переход «полёт ↔ поверхность» без шторки:** причина жалобы «посадка — отдельная сцена»
  была в том, что стык слоёв прятался за **полностью непрозрачной** дымкой (`HazeOpacity01 = 1`,
  `OverlayOpaque`), а свет после выхода на орбиту менялся одним кадром.
  - `LandingTransitionPolicy.MaxHazeOpacity = 0.78`: дымка — атмосферная пелена цвета палитры, а не
    заслонка; `OverlayOpaque` не выполняется никогда (инвариант на 4000 шагах × 2 фазы), ветка
    «3D-мир полностью скрыт» в `SystemFlightView.UpdateScene` удалена.
  - Небо непрерывно: `LandingTransitionFrame.SkySpaceBlend01 = 1 − AtmosphereBlend01`; на стыке
    (Descent 0.25 / Takeoff 0.625) оно ещё «космическое», и только потом набирает атмосферу
    (новый uniform `space_blend` в `assets/shaders/surface_sky.gdshader`: тёмный зенит, плотнее
    звёзды, гашение облаков). `AtmosphereBlend01` привязан к стыкам: `SmoothStep(0.25, 0.345)` на
    снижении и `1 − SmoothStep(0.50, 0.625)` на взлёте (`TakeoffAtmosphereStart`), поэтому подмена
    `Environment` ровно один раз за заход не видна по небу.
  - Свет: `LandingTransitionFrame.SunBlend01` + чистый `LandingTransitionPolicy.Step(current, target,
    delta, duration)` (`SunBlendSeconds = 1.1`); `SyncLandingFlightLight` ведёт `_sunLight` и
    `light_color` материала планеты к свету звезды плавно, `LandingLightOverridden` (= доля > 0)
    запрещает космическому освещению перебивать свет площадки.
  - Стриминг: новый чистый `LandingStreaming` (`SurfacePrebuildProgress = 0`) — участок строится с
    первого кадра `Descent`, а не под шторкой при `progress ≥ 0.85`; `Environment` переназначается
    только на стыке (сравнение по ссылке).
  - Тесты: `LandingArchitectureTests` (непрерывность неба/дымки через оба стыка, `Step`, отсутствие
    непрозрачных кадров, `LandingStreaming`) + `LandingSequenceSmokeTests` — headless-прогон полной
    последовательности через настоящее ядро (480 + 240 тиков 60 Гц, каждый тик: ровно один мир,
    непрерывные небо/дымка/камера, плавный уход света, детерминированный реплей).
- **Проверки:** сборка 0/0; **7519 unit + 48 integration**; golden `darkspace-snapshot-v9`
  (`7dcd9848…`) и `SimulationSnapshot` не менялись; headless smoke меню — exit 0; shader-check
  (`surface_sky.gdshader` c `space_blend` 0 и 1, gl_compatibility/ANGLE) — без ошибок.
- **Остаток (осознанно):** масштаб сцены по-прежнему переключается дискретно (км полёта → метры
  площадки) — совпадают небо и свет, но геометрия (сфера планеты ↔ участок ±1.6 км) меняется в одном
  кадре. План вытеснения — §14.3 `docs/landing-surface-phase1.md`: участок в иерархии якорей +
  `SeamlessTerrainLodPolicy` и LOD-переход «сфера → участок», затем свободный полёт в атмосфере.

#### Карта системы: мышь, единый Tab и синхронизация цели — 2026-12-18

- **Мышь:** `SystemMapOverlay` перехватывает мышь только пока видим (`MouseFilter` из
  `NotificationVisibilityChanged`), курсор остаётся видимым (контекст `FlightModal` → `Visible`).
  Наведение подсвечивает маркер и показывает имя, `ЛКМ` выбирает тело/станцию/диковинку,
  `2×ЛКМ` назначает цель, колесо — зум 1×–8× вокруг курсора, `ЛКМ`/`СКМ` с перетаскиванием —
  панорама, `ПКМ` — закрыть. Курсор-«рука» — через `IUiHandTarget` панели.
- **Чистая модель:** `src/Core/UI/SystemMapInteractionModel.cs` — `SystemMapViewport` (зум/пан
  с клампом и удержанием точки под курсором), `SystemMapPicker` (ближайший маркер в допуске
  клика), `SystemMapInputModel` (закрыть / слой мироздания / подтвердить цель).
- **`Tab` — единый тумблер карты:** в полёте открывает, в карте закрывает; слой карты мироздания
  переехал на `Shift+Tab` или клик по плашке «мироздание ›» в углу карты. `Esc`/`ПКМ` закрывают
  карту, `Pop(FlightModal)` возвращает захват мыши, а `MapToggle`/`UiBack`/`UiPause`/`UiConfirm`/
  `MapSetTarget` уходят в release-гейт — повторные циклы не оставляют контекстов и залипших нажатий.
- **Синхронизация с полётом:** при открытии выделяется текущая цель (`TargetBodyIndex`, включая
  станцию `-2`); `Enter`/`T`/двойной клик идут через общий `ConfirmMapTarget` → `SetTargetCommand`,
  карта каждый кадр получает `present`-снимок, поэтому кольцо цели совпадает с целью полёта.
  Фильтр диковинок `F` читается через `Controls.PressedOnce`, а не сырым `Input`.
- **Проверки:** сборка 0/0; **7535 unit + 48 integration**; golden `darkspace-snapshot-v9`
  (`7dcd9848…`) не тронут; headless smoke меню и `SystemFlightView` — exit 0; локальный
  `--map-smoke` (open → nav 0→2 → `SetTargetCommand` → `target=2` → ПКМ-close → 3 цикла) —
  `ctx=Flight`, модалок нет.

#### Бесшовный старт смены: док станции вместо интро-карточки — 2026-12-18

- **`feat(ui)` — бесшовный старт смены (`docs/seamless-station-start.md`):** «Новая игра» и одиночное
  «Продолжить» открывают сразу `SystemFlightView`; смена начинается **в доке станции** (тик 0),
  3D-хаб станции открывается оверлеем поверх того же полёта, посадка через «ШЛЮЗ 3» возвращает
  в кабину **без карточки «БОРТ … · СМЕНА НАЧАЛАСЬ», без «пропустить» и без смены сцены**.
  Удалён хостинг `StationHubView` в `MainMenu` (и его пауза/ранги); пауза и `J` хаба теперь
  обрабатываются доковым хабом в `SystemFlightView`.
- **Ядро:** `RunStartPlan`/`RunStartPhase`/`StationStartPlace` (`src/Core/Simulation/Start/`),
  `WorldSimulation.StartDockedAtStation()` (док без проверки дистанции, уведомление
  `station-start-docked`), `GameServer.StartDockedAtStation()`; `StationHubView.Begin(...,
  boardingCutscene: false)` — кат-сцена старта остаётся только автономной сцене хаба.
- **Контракт смены не менялся:** сид, стартовая система, контракт из хаба, кредиты, топливо и
  сейв/«Продолжить» работают как раньше; док не тратит топливо.
- **Проверки:** сборка 0/0; **7525 unit + 49 integration**; golden `darkspace-snapshot-v9`
  (`7dcd9848…`) не изменился; headless smoke: меню и полёт стартуют, хаб в доке играет,
  после посадки сцена остаётся `SystemFlightView`.
- **Техдолг:** `StationIntroView` помечен как legacy (TECH-006) с планом вытеснения.

#### Раунд багфиксов и UX-полировки (wave 3) — 2026-12-18

- **`0de2996` — GitHub CI/Release:** `.github/workflows/release.yml` разделён на
  `plan → windows-export → publish`; убраны дубли билдов и артефактов, мёртвый
  `darkspace-build-<sha>`; prerelease/stable определяется строгим тегом (`vX.Y.Z` — stable,
  остальное — prerelease), `--prerelease=false` снимает старый флаг, ассеты загружаются одним
  `gh release upload --clobber`, старые zip удаляются, `nightly` двигается только после проверки
  head-of-main и наличия ассетов; cron self-heal, least-privilege `contents: write` только в
  publish; `package-build.ps1 -Help`, без личных путей, LF checksums; export preset исключает
  `servers/`, `.opencode/`, `build/`, `artifacts/`.
- **`fa47850` — экран/fullscreen:** `DisplaySettings`/`DisplayLayout`/`DisplayManager` — Windowed/
  Borderless/Fullscreen/Exclusive, `F11`/`Alt+Enter`, разрешение, stretch (Keep/KeepWidth/KeepHeight/
  Expand/Ignore), pixel-perfect integer scale, VSync, UI-scale; секция «ЭКРАН» в настройках;
  миграция старого `fullscreen`; 640×480 integer canvas.
- **`2f9f253` — выход в меню:** `MenuExitHoldSeconds = 2.0`; если сохранять нечего — выход сразу
  без диалога; остальные опасные подтверждения 3 с; `MenuExitPolicy`, тесты.
- **`5ecfda4` — усы/борода:** причина — геометрия рисовалась внутри головы; общий
  `PilotFacialHairGeometry` ставит усы/бороду на поверхность головы с учётом face patch/visor;
  превью и игровой риг используют один план; 9 тестов.
- **`0ac546c` — питомцы-магазин:** старт с пустой коллекцией; `PetShop` (2–3 вида на станцию,
  цены/редкость/лимит/дубликаты), `GameContext.PetShopWallet` (HubCredits/доковый кошелёк),
  вкладка «МАГАЗИН», `F8`/`RB`/`X` — призыв/отзыв, `summoned` в JSON; 10 тестов.
- **`2a26a40` — минимальный HUD:** одна строка статуса, контекстный промпт 4–6 с,
  `HudHintSchedule` с кулдауном и без вечных подсказок, полные клавиши в путеводителе,
  компактные трекер/системы/компас/розыск; 54 HUD-теста.
- **`fb0a51b` — настройки графики/эффектов:** `VisualEffectsSettings` schema v2 (PS1: master/
  дизеринг/цвет/скан-линии/jitter/Z-depth/фильтрация; пост: CRT/виньетка/зерно/bloom/хроматика/
  motion blur; камера: тряска/вспышки/виньетка урона; FOV/AA/vsync/HUD-scale/субтитры/TTS),
  `VisualEffectsCatalog` (42 опции), панель «ГРАФИКА И ЭФФЕКТЫ», `Ps1Overlay.Apply`, миграция.
- **`82fe910` — автопилот:** `AutoNavGuidance` (braking distance/speed, collision margin, damped PD
  heading), predictive brake profile + turn-rate cap, brake-distance deny, collision guard,
  overshoot/brake-distance статусы; реверсы руля 84–178 → 0–5, подходы без контакта; 14 тестов,
  golden v9 не тронут.
- **`0dd2b2b` — Креатив:** `CreativeTransitionPlanner` + `CreativeTravel` — любые системы/ЧД/
  галактики/Аттракторы/координаты без топлива/технологий/гейта Архитектора; детерминированная
  точка прибытия, in-place `SetCurrentSystem`/`RebuildSystemInPlace`, arrival в `TravelPlan`/сейве;
  16 тестов.
- **`7a582e2` — стартовые планеты:** `PlanetHospitability`, `StarterNeighborhood`,
  `StartingSystemSelector`; хаб/полёт/«Продолжить» используют один профиль старта; ~71% Earth-like,
  ~77% medium/high, Architect ~0.5%, смертельный старт ~0.5%; экстремальные биомы района смягчены
  отдельным PRNG-потоком без сдвига golden; 14 тестов.
- **`1b22b79` — процедурный хаб:** `MegaHubDistrictBuilder` + `StationHubView.District.cs` — U-аркада,
  8 секций, 23 комнаты из `MegaStationPlan` (10 curated + 13 generated), 15 дверей, пандус 7.8 м на
  второй ярус, вывески/директории/якоря/LowSpec; legacy-зоны сосуществуют; headless smoke.
- **Проверки:** сборка 0/0; **7514 unit + 48 integration**; golden `darkspace-snapshot-v9`
  (`7dcd9848…`) не изменился; подробности — `docs/bugfix-wave3.md`.

#### Режимы экрана «Вписать/Растянуть/Пиксели/Вручную» — 2026-12-18

- **Причина:** в полноэкранном режиме кадр 640×480 с `keep` + целым масштабом оставлял чёрные
  полосы, а понятного переключателя «залить экран» не было.
- **`DisplaySettings` (схема v2):** новые `ScaleMode` (`DisplayScaleMode`: Custom/Fit/Stretch/
  PixelPerfect) и `StretchAxis` (`Auto/Width/Height/Free`); разрешение режима — чистые
  `ResolveAspect(windowWidth, windowHeight)` / `ResolveIntegerScale()`; `SetScaleMode` поднимает
  `stretchMode=Disabled` до `CanvasItems`, циклы `CycleScaleMode`/`CycleStretchAxis`.
- **Миграция:** файл без `scaleMode` выводит режим из `aspect`+`pixelPerfect`
  (`Keep+integer → PixelPerfect`, `Keep+дробный → Fit`, прочие аспекты → `Custom`), поведение
  старых настроек не меняется; `aspect`/`pixelPerfect`/`stretchMode` и все пять аспектов живы.
- **`DisplayLayout.ComputeForSettings`** — раскладка по настройкам; `DisplaySettingsApplier`
  применяет разрешённые аспект/целочисленность, `DisplayManager` логирует режим, аспект, scale и полосы.
- **UI:** секция «ЭКРАН» — новая строка `ScaleModeButton` + `AxisButton` с русскими подсказками,
  живое применение, сохранение в JSON; нажатие ручных «аспект»/«пиксели» переводит в «ВРУЧНУЮ».
- **Проверки:** сборка 0/0; **7543 unit** (+29 на режимы/ось/миграцию/JSON/раскладку);
  headless smoke (`--headless --quit-after 240`) — 0; golden `darkspace-snapshot-v9`
  (`7dcd9848…`) не тронут; подробности — `docs/display-scale-modes.md`.

#### Раунд багфиксов и интеграций (wave 4) — 2026-12-18

- **20 параллельных веток** (CI/release zip, `F1`-тоггл, торможение у планет, Archi-16 телетекст,
  глифы Аттракторов, реальные звёзды, гиперпрыжок, ачивка ЧД, креатив, категории ачивок, доска
  буфета, журнал заданий, валюты, лаборатории, дневник, знаки/ранги, чит-коды, тач-автоподхват,
  СМИ «Галнет», фоторежим вне полёта).
- **Достижения:** 6 категорий, **88 достижений** (44 основных, 28 рофлов, 10 хардкора, 6 побочных);
  платина требует только основные; JSON v1→v2; новые счётчики и вкладки.
- **Подключены к игре:** `F3` — журнал заданий, `U` — дневник, `J` — знаки и ранги, `F10` — фото
  в хабе/на поверхности/интерьере (общий альбом), `F12` — диагностика (F3 освобождён).
- **Хаб:** обменник валют, научный пост, «Галнет»-терминал, доска рисунков, личные поручения NPC —
  всё интерактивы в том же зале, без новых сцен/загрузок.
- **Космос:** масштабно-зависимый коридор подхода к планетам, настоящие звёзды/пыль, FTL-анимация
  гиперпрыжка с in-place сменой системы, креатив к любой цели.
- **Проверки:** сборка 0/0; **7514 unit + 48 integration**; golden `darkspace-snapshot-v9`
  (`7dcd9848…`) не изменился; подробности — `docs/bugfix-wave4.md`.

#### Путеводитель как единая модалка: тоггл в хабе, паузе и меню — 2026-12-18

- **`ModalContextModel` (`src/Core/UI`):** чистая модель модалки-переключателя — тоггл H/F1,
  защитная пауза закрытия (0.25 с, перекрывает портальные переходы 0.18/0.10 с) и ровно один
  `Push`/`Pop` модального контекста ввода на цикл. `Sync(panelOpen)` лечит рассинхрон
  «панель закрыта — контекст остался» и наоборот; `PanelToggleModel` остаётся её чистым
  переключателем.
- **Все четыре хоста на одной модели:** полёт (`SystemFlightView`), 3D-хаб станции
  (`StationHubView`), пауза (`PauseMenuPanel`) и главное меню (`MainMenu`). Первый H/F1
  открывает путеводитель, второй — закрывает; Esc снимает только верхний слой; нажатия внутри
  портального закрытия игнорируются; повторные циклы не оставляют застрявшего `GuideModal`,
  который «съедал» Esc. В паузе путеводитель теперь открывается и клавишей, а не только пунктом
  меню; в хабе добавлены закрытие по Esc/Start и защитная пауза.
- **Слои и HUD-политика (без дублирования правил):** путеводитель из паузы попадает в стек как
  `HudOverlayKind.Guide` над `PauseMenu` (`PauseMenuPanel.GuideOpen`), в хабе — как
  `HudOverlayKind.Guide` + `HudOverlayPolicy.AmbientHudVisible`: подсказки, промпты и тосты
  уступают модалке, а сам путеводитель поднимается верхним слоем HUD.
- **Проверки:** сборка 0/0; **7530 unit + 48 integration**; golden `darkspace-snapshot-v9`
  (`7dcd9848…`) не изменился; headless smoke меню/полёта/хаба — exit 0.

#### Волна идей issue #3 и ROADMAP: 14 модулей/интеграций — 2026-12-18

- **3D-хаб (`ec14a55`):** `MegaHubLayoutBuilder` + `StationHubView.Mega.cs` — 10 процедурных
  annex-комнат вокруг пяти коридоров, реальные дверные проёмы 2.3 м, вывески палуб/служб/тайн,
  директирия, `WorldAnchorId`/`MegaHubAnnexLink` из `MegaStationSeamlessBinding`, LowSpec-бюджет;
  хаб остаётся одной сценой, без загрузок; headless smoke + `MegaHubAnnexIntegrationTests`.
- **Боевые питомцы (`500d5bf`):** `PetRuntime`/`PetVisualPlan`/`PetNaming`/`PetNurseryModel`,
  `PetCompanionHost`/`PetCompanion`/`PetVisualFactory`, тренировочный дрон, 3D low-poly компаньон,
  команды Follow/Stay/Attack/Defend/Return/Play/Feed/Special, питомник 1+8 и HUD-карточка; хуки в
  хабе/доковом хабе/поверхности, JSON save/restore.
- **1-е/3-е лицо (`cfbdb7c`):** `src/Core/Cameras/WalkCameraModel.cs`, `WalkViewSession`,
  `WalkCameraRig` + `HubCameraRig`/`ShipInteriorCameraRig`: плавный переход 0.30 с, высота глаз/FOV/
  плечо/коллизии, `Z`/`R3`/тач, сессионная память; headless smoke хаба/интерьера.
- **Чат хаба и лобби (`b37f2a1`):** `HubChatAdapter`, `HubChatOverlay`, partial-интеграция
  `StationHubController.Chat.cs`/`MultiplayerLobbyPanel.Chat.cs`: каналы, история, команды,
  быстрые фразы, `/who`, модальная блокировка ввода, зона `StationChat`; headless startup.
- **Секретная косметика-лут (`4659b02`):** `src/Core/Secrets/CosmeticsLoot/**` — руины, дрейфующие
  корабли, пиратские тайники, аномалии/планемо, секреты поселений; осколки, дубликаты, слухи,
  прогресс, JSON; панель «Тайники и находки» и тосты.
- **Последствия событий неба (`21f78c7`):** `SkyEventConsequences` — 17 профилей, урон/радиация/
  видимость/свет/температура/электроника/щиты, защита укрытием/скафандром, data-хуки лута/торговли/
  встреч, JSON; HUD-предупреждения и зона `SurfaceSkyConsequence`.
- **Micro-interactions (`50539ac`):** 25 взаимодействий (станция/корабль/поверхность), контекст/
  близость/кулдауны/визиты/one-shot, награды-интенты, JSON; prompt/toast-оверлей.
- **Small wonders (`f97b38b`):** 20 виньеток в космосе/хабе/на поверхности, редкости, one-shot,
  журнал/кулдауны/JSON, панель и тосты.
- **Unique mechanics (`19114ba`):** гравитационный slingshot, эхо-локатор и торговая интуиция —
  детерминированные сессии/скоринг/награды/риски, JSON, панель.
- **Rover all planets (`be6f882`):** `src/Core/Rover/Planets/**` — 9 сажаемых биомов, сцепление/
  скорость/батарея/груз/бур/пыль/опасности/киты, `RoverPlanetTerrainLink` (якоря/LOD/чанки),
  JSON, панель ровера.
- **Base building (`f7127bc`):** `BasePlacement*` — сетка/повороты/коллизии/склоны/энергия/кислород/
  лимиты/стоимость, JSON schema 1, панель строителя с ghost-превью.
- **Alien media (`738cd5e`):** `MediaReaderModel` + панель — 16 изданий, фильтры/поиск/закладки/
  подписки/версии/рейтинг/координаты, alien-заголовки и read-along.
- **Photo poses/gallery (`b260b5c`):** 10 поз, рамки/стикеры/логотип, альбом 24 кадра, метаданные/
  share-текст, overlay рамки и галерея.
- **Touch controls (`7c23748`):** `TouchControlsLayout`/`TouchControlsOverlay` — два стика, кнопки,
  safe-area, мультитач, инверсия/масштаб/прозрачность/мёртвые зоны, JSON настроек.
- **Проверки:** сборка 0/0; **7037 unit + 46 integration**; golden `darkspace-snapshot-v9`
  (`7dcd9848…`) не изменился; новые модули — Phase 1 (часть панелей ещё не подключена к меню/хабу,
  награды/сеть/сейвы — следующие фазы); подробности — `docs/ideas-wave2-phase1.md`.

#### Багфиксы карты/станции/HUD/онбординга + волна ROADMAP Phase 1 — 2026-12-18

- **`1b2b501` — опасные кнопки 10 с / 3 с:** `DangerCooldown.DestructiveDurationSeconds = 10.0`,
  `StandardDurationSeconds = 3.0`; `AchievementPanel`, `PauseMenuPanel`, `SaveSlotsPanel` берут
  длительность из констант, подсказки/тесты/`docs/danger-button-cooldown.md` обновлены.
- **`f19f4a6` — «ЛЕТЕТЬ СЮДА» и Creative:** `src/Core/Navigation/NavigationContextRules.cs`
  (реальный Creative-флаг из `NewGameStartPlan`, локальные/целевые системы); проводка
  `TravelRequested`/`VisitedPlacesRequested` после создания `UniverseMapPanel` (раньше подписка
  терялась из-за порядка `_Ready`/`BuildScene`); локальные цели ставят `SetTargetCommand`/
  `SetAutoNavigateCommand`; Creative-переход между системами переключает
  `GameServer`/`RoomHost.SetCurrentSystem` и пересобирает `SystemFlightView` **на месте** без смены
  сцен (`SystemFlightView.SystemTravel.cs`: очистка/пересборка модели, визуала, света, seamless-рига,
  диковинок, HUD/якорей; клиент следует за сменой системы хоста); `NavigationContextTests` (9);
  обычный межсистемный маршрут — пошаговое ведение без фейкового телепорта.
- **`90a7708` — большая стартовая станция:** `StationMegaIntegration` детерминированно выбирает
  `Grand`/`Megastructure` для стартовой/текущей станции; кэш ключуется по overrides запроса;
  `StationHubInfoOverlay` показывает имя/тир/население/палубы/комнаты/службы/тайны/якоря и
  «КАРТА СТАНЦИИ (M)»; `StationMegaMapPanel` открывается по `M`/`MapToggle`, закрывается
  `M`/`Esc`/`B`/ПКМ и блокируется в launch/modal/Dispose; `StationMegaIntegration.ConfigFor(LowSpec)`
  урезает бюджеты; 3D-хаб остаётся legacy-оверлеем (техдолг Phase 2); `docs/mega-stations-phase1.5.md`,
  `MegaStationTests` (90).
- **`c9763c2` — видимый онбординг:** `HubOnboardingCompanion` подключён в `StationHubController`
  для предрейсового и докового хаба (слой 19), «Новичок» по умолчанию в `OnboardingState`,
  `F3`/`C`/`1–3`/`0`, легенда и подсказка профиля в карточке, короткие подсказки станции,
  «Новичок» реально включает бег-переключатель на поверхности (`MovementAssistRules`),
  `NextStepAdvisor` сводит шаг к одной основной клавише; `docs/usability-phase1.md`.
- **`bd5c999` — консолидация HUD:** `src/Core/UI/HudLayoutModel.cs` (`HudLayoutZones`: полёт,
  поверхность, хаб; 640×480, letterbox, clamp, приоритет одного главного промпта
  `Guidance > Navigation > Help`, подавление модалками/чатом); оверлеи (`ShipHud`, `RunHud`,
  `GuidanceOverlay`, `NavigationMarkerOverlay`, `OnboardingOverlay`, `SubtitleOverlay`,
  `CrewOverlay`, `AchievementToastOverlay`, `CuriosityFlightOverlay`, `PingMarkersOverlay`,
  `FlightSystemsOverlay`, `SurfaceHudOverlay`, `HubHudOverlay`, `StationHubHud`,
  `StationHubInfoOverlay` (зона `StationInfo` расширена до 112 px под мега-профиль),
  `StationLifeOverlay`) разведены по зонам; `docs/hud-layout-consolidation.md`,
  `HudLayoutModelTests`.
- **ROADMAP Phase 1 (новые детерминированные ядра + автономные PS1-панели 640×480, golden не
  затронут, бесшовный мир — только оверлеи/данные без смены сцен; подключение к хабу/меню — дальше):**
  `src/Core/Naming/**` + `StructureNamesPanel` (13 видов, 6 шаблонов, реестр/JSON);
  `src/Core/Accessibility/**` + `AccessibilityPanel` (палитры дальтонизма/контраст, масштаб
  текста, субтитры, shake/flash, JSON); `src/Core/Localization/**` + `LocalizationPreviewPanel`
  (RU/EN/LT/PL, плюрализация, форматирование, глифы, fit 640×480, pseudo/диагностика, JSON);
  `src/Core/Ranks/**` + `RankBadgesPanel` (27×5+4 знака, ранги 1–10, 41 титул, `RankService`, JSON);
  `src/Core/Language/**` + `AlienLanguagePanel` (фразбук 34/словарь 52, переводчик ClassI–V/Artifact,
  изучение слов, векторные глифы/направления, голос, JSON); `src/Core/Diary/**` + `DiaryPanel` +
  `docs/diary-phase1.md` (заметки/теги/поиск/фильтры/группировки, автособытия, 6 тонов, экспорт,
  миграции); `src/Core/Cheats/SecretCodes/**` + `SecretCodeOverlay` (10 кодов, детектор
  последовательностей/удержаний/комбо, аудит, флаг без ачивок, JSON); `src/Core/Systems/MultiStar/**`
  + `MultiStarSystemPanel` (2–5 светил, иерархии/барицентры/периоды, зоны S/P/обитаемая,
  затмения, устойчивость, мультисвет, JSON); `src/Core/Labs/**` + `LabMinigamePanel` (ускоритель,
  спектрометр, титрование, телескоп-астрометрия, сессии/реплей/JSON/`LabService`);
  `src/Core/Economy/Currencies/**` + `CurrencyExchangePanel` (базовые/локальные валюты,
  детерминированные курсы/спред/пошлины/инфляция/история, кошелёк с hash-chain журналом,
  атомарные обмен/перевод/выдача, `ArchicoinLedger` с майнингом/эмиссией/халвингом/комиссиями/
  стейком и replay-проверкой, JSON schema 1+миграция).
- **Issue #3 GitHub (проверены все посты):** секретные предметы, 1/3 лицо, звуки/красться,
  планетные события, сроки контрактов, ачивки, текстовый чат — уже реализованы; боевые питомцы —
  Phase 0 ядра; **TTS-цифры** исправлены (`TtsNumberText`: целые/дроби/ведущие нули в RU/EN,
  `SpeechSynth` разворачивает числа перед фонетизацией, субтитры остаются с цифрами); процедурный
  3D-хаб и бесшовные проходы хаб ↔ станции ↔ комнаты остаются Phase 2 (Phase 1.5 даёт план/карту/
  карточку и якоря, но legacy-геометрия хаба ещё не вытеснена).
- **Проверки:** сборка 0/0; **6584 unit + 44 integration**; golden `darkspace-snapshot-v9`
  (`7dcd9848…`) не изменился; `docs/README.md`/`ROADMAP.md` обновлены.

#### Квесты, активности и личные поручения NPC Phase 1 — 2026-12-18

- **`1e7532c`:** `src/Core/Quests/**` — 20 типов/5 категорий/40 определений заданий (Story, Side,
  PersonalNpc, Faction, Religion, Investigation, Survey, Delivery, Escort, Bounty, Rescue, Repair,
  Diplomacy, Craft, Cooking, Trade, Archaeology, Exploration, Race, Seasonal) с условиями/наградами/
  штрафами/выборами/повторами/кулдаунами/сроками; `QuestGenerator` (офферы/активности/сюжетные
  главы, изолированные сиды), `PersonalQuestGenerator` (14 тем, привязка к профессии/чертам/культуре/
  вере/расе/настроению/отношению/репутации, обязательный возврат к NPC, реплики/подарки/романтика/
  Markov/TTS/дневник/СМИ/ачивки как данные); сюжет «Эхо Архитектора» (4 главы с ветками) и
  побочная цепочка «Долги станции»; `QuestService` (Offer/Accept/Decline/Defer/Advance/Complete/
  Fail/Abandon/Track/Favorite/Tick/ReturnToNpc/StartChain/ChooseChapterBranch/GetWaypoint),
  `QuestSaveState` JSON schema 1, изоляция песочницы; `QuestMarker`/`QuestWaypoint` с `AnchorKey`/
  `StreamRadiusMeters` под бесшовный мир; UI `QuestJournalPanel` (640×480, вкладки Сюжет/Побочные/
  Личные/Активности/Завершённые, цели/прогресс/срок/награда/риск/выборы/метка), `PersonalQuestOfferPanel`
  + `QuestDialogAdapter`; 100 новых тестов (`Quest*`); `docs/missions-expansion-phase1.md`.
  Подключение панелей к хабу/диалогам и применение наград к инвентарю/репутации/СМИ — следующая фаза.

#### Навигация с карты, Креатив и метки посещённых мест Phase 1 — 2026-12-18

- **`2ae5b17`:** `src/Core/Navigation/**` — `NavigationTarget` (узел/система/планета/тело/станция/
  Аттрактор/negative index/координаты), `TravelPlanner` (мультипрыжок, промежуточные точки, топливо/
  ETA/риск, шаги «прыжок → суперкруиз → заход → посадка/стыковка/сканирование», отказы NoFuel/
  TechLocked/TooFar/Blocked/AttractorLocked), `CreativeTravel` (бесплатный/мгновенный план, контракт
  `sandbox.teleport`), `NavigationSession` (шаг/ETA/дистанция/угол/разворот/`CanJump/CanSupercruise/
  CanAutoPilot`, подсказки «жми J/X/N»), `NavigationSaveState`; `VisitedPlaceLedger`/`VisitedPlacesState`
  (автозапись систем/планет/станций/Аттракторов, история визитов, «что там осталось», заметки/иконки/
  пины/«вернуться сюда», поиск/фильтр/сортировка/группировка, закладки карты, JSON schema 1, лимиты).
  UI: в `UniverseMapPanel` блок «ПОЛЁТ» с планом/отказом/подсказкой и кнопками **«ЛЕТЕТЬ СЮДА»**/
  **«КРЕАТИВ: К ЦЕЛИ»** (`Enter`/двойной клик/пада `X`/клик/тап), событие `TravelRequested`; панель
  `VisitedPlacesPanel` (`I`, `M`, `T` — план); `NavigationMarkerOverlay` (курс/шаг/ETA/риск/угол/
  маркер); `SystemFlightView.MapNavigation.cs` (приём `NavigationIntent`, локальные цели через
  `SetTargetCommand`/`SetAutoNavigateCommand`, автозапись визитов, `user://visited_places.json`);
  `MapUxHotkeys` дополнены; 76 новых тестов (`Navigation*`/`VisitedPlaces*`);
  `docs/map-navigation-visited-phase1.md`. Межсистемный заказ Phase 1 ведёт по шагам/подсказкам без
  телепорта; реальный `TravelToNodeCommand`/sandbox-переход — следующая фаза; golden не затронут.

#### NPC разных рас в станциях/городах/поселениях Phase 1 — 2026-12-18

- **`1ae270d`:** `src/Core/Population/**` — детерминированный расовый/культурный состав населения
  от `(worldSeed, siteId, siteKind, stationType, faction, culture, religion, tech, biome, wealth,
  trade/migration)`: доли рас/культур/фракций/кварталов (сумма 1000), доминирующая раса +
  меньшинства/диаспоры, крупные станции/города ≥3 рас, столицы ≥4, малые/закрытые поселения —
  локальный монорасовый состав; анклавы (диаспора/посольство/храм/рынок/торговая контора),
  визитёры (паломники/торговцы/сезонные/редкие/криминальные), безопасные темы напряжённости;
  каталог 8 рас/14 ролей/9 кварталов/палитры PS1; `NpcPopulationMember` (раса, имя/позывной, роль,
  квартал/этаж/якорь, PS1-внешность, голос/TTS-сид, язык/перевод, Markov-контекст/стиль/тон,
  отношения к игроку/расам, смена/расписание, реплики/слухи/товары/поручения/услуги, особые роли);
  `PopulationReactionRules` (репутация/розыск/оружие/вера/переводчик); `PopulationPlanner`/LOD
  (Active/Visible/Background/Culled, кэш/вытеснение, LowSpec, детерминизм по `(siteSeed, slot)`,
  `WorldAnchorId`); `PopulationState` JSON schema 1; `HubPopulationAdapter`/`PopulationRosterModel`;
  UI `PopulationRosterPanel` (фильтры раса/квартал/роль/этаж, список, карточка с мини-портретом,
  язык/голос/отношение/реплика/расписание/слух/услуги, клавиатура/мышь/тач/геймпад) и
  `HubPopulationCompanion`; 83 новых теста (`Population*`); `docs/npc-races-population-phase1.md`.
  3D-спавн в хабе/сеть/рантайм-Markov/TTS/экономика — следующие фазы; golden/снимок не затронуты.

#### Опасные кнопки: удержание 10 с / 3 с — 2026-12-18

- `DangerCooldown`: `DestructiveDurationSeconds = 10.0` (сброс всех ачивок, будущее удаление
  сохранения), `StandardDurationSeconds = 3.0` (менее опасные подтверждения);
  `DefaultDurationSeconds = DestructiveDurationSeconds`.
- `AchievementPanel`, `PauseMenuPanel` и `SaveSlotsPanel` берут длительность из констант
  `DangerCooldown`; подсказки и тексты обновлены на **10 с** и **3 с**. Отпускание/`Esc`/«нет»
  по-прежнему мгновенно отменяют. `DangerCooldownTests` и `docs/danger-button-cooldown.md`
  обновлены; golden/снимок не затронуты.

#### Градация удержания опасных кнопок: 12 с / 5 с — 2026-12-17

- `DangerCooldown`: `DestructiveDurationSeconds = 12.0` (сброс **всех** ачивок, будущее удаление
  сохранения) и `StandardDurationSeconds = 5.0` (менее опасные подтверждения).
- `PauseMenuPanel` (выход в меню/закрытие/покидание комнаты/досрочное завершение смены/выход из
  игры) и `SaveSlotsPanel` (перезапись/загрузка сохранения) — удержание **5 с** (подсказки и
  тексты обновлены); `AchievementPanel` (сброс всех достижений) остаётся **12 с**. Отпускание/
  `Esc`/«нет» по-прежнему мгновенно отменяют. 14 тестов `DangerCooldownTests`;
  `docs/danger-button-cooldown.md` обновлён.

#### Сон и пробуждение NPC + крик в микрофон Phase 1 — 2026-12-17

- **`985df41`:** `src/Core/Npc/Sleep/**` — `NpcSleepSimulation` (роли/окна сна/усталость/джиттер,
  состояния Awake/Sleeping/Waking/Woken/Grumpy/ReturningToSleep), `WakeService` (Interactive/
  MicrophoneShout/LoudNoise/Siren/Shove/NeighborChain; исходы Woken/GrumpyWoken/Refused/Cooldown/
  TooQuiet…), недовольство (прирост 0.12–0.45 × чувствительность роли, спад 0.22/ч, отношение
  −5…−17, цены до +15%, качество сервиса до −25%, настроение Tired/Wary без агрессии), кулдауны
  25/12 с, лимит 6/сутки, цепочка соседей/охрана/питомец, социальные действия Apology/Treat/LetSleep,
  TTS/Markov/дневник/СМИ/тосты/ачивки как данные, JSON schema 1 (`NpcSleepSaveState`/`NpcSleepSettings`).
- Микрофон: `MicrophoneShoutDetector` (уровни/RMS, калибровка фона, порог+длительность, гистерезис,
  антидребезг/кулдаун, fallback) + `MicrophoneShoutInput` (Godot `AudioStreamMicrophone` +
  `AudioEffectCapture`, отдельная шина, opt-in, сырой звук не пишется, тихая деградация в headless/без
  устройства); настройки `user://npc_sleep.json` (микрофон по умолчанию выкл, fallback вкл).
- UI: `HubNpcSleepCompanion` + `HubSleepPanel` (Zzz, недовольство, реплики, сосед, микрофон,
  локальные клавиши F6/F7/F8/F3/F4/R в `StationRoam`; компаньон готов к подключению в `StationHubController`),
  70 новых тестов (`NpcSleepTests` 48 + `MicrophoneShoutTests` 22); `docs/npc-sleep-wake-phase1.md`;
  бесшовный мир: локальные сущности станции/города в иерархии якорей, LOD стриминг сна (Full/Cheap/Culled,
  LowSpec), без сцен/загрузок; golden/снимок не затронуты.

#### Мега-станции: многоэтажные процедурные станции Phase 1 — 2026-12-17

- **`e091cd9`:** `src/Core/Station/Mega/**` — детерминированный генератор огромных многоэтажных
  станций (3–12+ палуб, 30–120+ комнат в зависимости от типа/тира/сида), вертикальные связи
  (лифты/шахты/лестницы/трапы), кольцевые коридоры/атриумы/ориентиры, зонирование и **гарантированный
  набор важных служб** (док/ангар, рынок, доска контрактов, бар/буфет, верфь/ремонт/топливо,
  медблок, связь/сохранение, информация/эвакуация и др.) с валидатором связности/достижимости и
  защитой от софтлоков; **тайны** (скрытые комнаты, вент-лабиринты, запертые хранилища, контрабандные
  тайники, секретные NPC/торговцы, терминалы/ключи/головоломки, редкие тех-этажи, слухи/граффити/
  подсказки), правила обнаружения/награды; `MegaStationState` JSON schema 1, стриминг/LOD-бюджеты
  LowSpec; `MegaStationSeamlessBinding` — якоря `AnchorKind.Station`/`InteriorRoom`, линки дверей/
  лифтов/переходов, `SeamlessStreamingPlanner`/бюджеты Default/LowSpec, без сцен/загрузок/телепортов;
  UI-карта станции `StationMegaMapPanel` (палубы, комнаты/коридоры/лифты, иконки служб, «вы здесь»,
  известные/скрытые комнаты, выбор комнаты и маршрут); 82 теста `MegaStationTests`;
  `docs/mega-stations-phase1.md`. Текущий 3D-хаб (`StationHubView`) — legacy-долг с планом вытеснения;
  golden/снимок не затронуты.

#### Аттракторы: инвертированные галактики −1…−256 — 2026-12-17

- **`46d871b`:** `src/Core/Attractors/**` — `AttractorIndex` (знаковая модель `1…256 ↔ −1…−256`,
  `-37`/`attractor:-37`/`аттрактор:-37`), `AttractorGenerator`/`AttractorLayer` (256 инвертированных
  галактик: имена/лор, 8 типов гиперскоплений, опасность 1–10, 2–5 аномалий, сектора A-01…P-16,
  палитра/анти-спираль/воронка/разлом; `AppearsAsNormalGalaxy=false`), `AttractorAnomalyCatalog`
  (14 типов аномалий-данных с эффектами/риском/наградами/лутом/твистами), `ArchitectProgress`/
  `ArchitectGate`/`AttractorRouteEstimator` (уровни Архитектора, допуск по глубине/стоимость/отказы,
  оценка риска), `AttractorSpeedrunRules` (рекорды только за хардкорные заходы), `AttractorCreativePolicy`
  (детерминированный креатив-хаос `SaveSafe`), `AttractorSaveState` JSON schema 1, `AttractorCardBuilder`,
  `AttractorSeamless`/`AttractorStreamingSetup`/`AttractorSeamlessBudget` (256 якорей `AnchorKind.Exotic`
  в `WorldAnchorGraph`, LOD/стриминг/бюджеты Default/LowSpec, без сцен/загрузок).
- Rewards: `AchievementDefinition.IsOptional`/`CountsTowardPlatinum` (аддитивно), `AttractorAchievementCatalog`
  (8 необязательных ачивок Аттракторов), `PlatinumCompletion` — платина «Архитектор — получить все
  основные ачивки» требует все не-optional ачивки и **не требует** ачивки Аттракторов.
- Карта: 14-я строка слоя «аттракторы» в `UniverseMapPanel`/`MapUxFilters` (`G` — слой, `V` — креатив,
  поиск по `-1…-256`/имени/типу/аномалии, инвертированный визуал/туман/глитч, карточка с допуском/
  отказом/риском/предупреждениями, блокировка входа без допуска); 90 новых тестов
  (`Attractors*`); `docs/attractors-phase1.md`; golden/снимок не затронуты. Следующие фазы: реальная
  физика/переходы/сеть/вывод необязательных ачивок в UI.

#### Опасные кнопки: удержание 12 секунд вместо автокулдауна — 2026-12-17

- Исправлен баг: опасные действия срабатывали автоматически через ~1 с после клика, а `Esc`
  не всегда успевал отменить. `DangerCooldown` переведён на **удержание**: `Advance(delta, held)`
  копит прогресс только пока кнопка удерживается, при отпускании мгновенно отменяет и сбрасывает
  прогресс; `DefaultDurationSeconds = 12.0` (в диапазоне 10–15 с).
- `AchievementPanel`: сброс достижений — удерживать `R` или кнопку «СБРОС» мышью/пальцем 12 с;
  отпускание/`Esc`/закрытие отменяют. `SaveSlotsPanel` и `PauseMenuPanel`: подтверждение «да»
  (перезапись/загрузка, выход/закрытие комнаты/завершение смены/выход из игры) удерживается
  `Enter`/`Space`/`A`/мышью/тачем 12 с; отпускание, `Esc`/`B`/«нет» отменяют; при входе в
  подтверждение включается `Controls.RequireRelease(UiConfirm)`.
- UI: подписи «ДЕРЖИ N%» / «ДЕРЖИТЕ», подсказки «УДЕРЖИВАЙТЕ … · отпустите — отмена»; 13 тестов
  `DangerCooldownTests`; `docs/danger-button-cooldown.md` обновлён; golden/снимок не затронуты.

#### Карта мироздания UX Phase 1 — 2026-12-17

- **`7e89ff9`:** `src/Core/MapUx/**` — `MapUxCamera`/`MapUxSmoothStep` (плавный зум/пан/поворот),
  `MapUxLevels` (1–6 + крошки), `MapUxHistory`/`MapUxViewState`, `MapUxBackdrop`, `MapUxFilters`
  (13 фильтров, маппинг в `UniverseMapLayer`), `MapUxSearch` (имя/id/тип), `MapUxBookmarks`/
  `MapUxPreferences` (JSON schema v1, `user://universe_map_ux.json`), `MapUxRoutePlanner`
  (до 8 точек, ETA/топливо/риск), `MapUxCardBuilder`, `MapUxLabels`/`MapUxMiniMap`/`MapUxCompass`,
  `MapUxHotkeys`/`MapUxHints`/`MapUxText`.
- UI `UniverseMapPanel` + `Render`: процедурный фон с туманностями/параллаксом/орбитами/анимированным
  маршрутом/закладками/туманом `???`; мышь (drag/колесо/ПКМ/двойной клик), клавиатура (WASD, +/−,
  1–6, Tab, Enter, R/Shift+R/C, F, Space, B/Shift+B, /, X, L, ?/H/F1, Esc/Backspace), геймпад
  (D-pad/LS, LT/RT, LB/RB, RS, A/X/Y/B, R3/L3), тач; поиск, панель фильтров/слоёв, справка-
  легенда, мини-обзор/компас, карточка объекта, маршрут; 36 тестов `MapUx*`; `docs/universe-map-ux-phase1.md`.
  Golden/снимок не затронуты; Phase 2 — команда прыжка/снимок/сеть/pinch/LowSpec-профили.

#### Тест голоса «ЗАБОЛТАЙ» / «ЗАТКНИСЬ» — 2026-12-17

- **`209992e`:** `src/Core/Audio/Tts/VoiceChatter.cs` — детерминированный поток реплик
  (`VoiceChatterStream`): фразы-заполнители, фразы Маркова (`MarkovLexicon`), случайные наборы
  игровых слов сессии; до 72 символов, паузы 0,35–0,85 с. `src/Gameplay/Audio/TtsChatterBox.cs` —
  тестовый «болтун» с собственным `TtsService` для меню/паузы: громкость 60% от настроек голоса,
  меняет голос на лету при смене режима/языка/голоса, после остановки возвращает громкость шины
  `Voice`; `TtsService.IsSpeaking`/`StopSpeech`. UI: кнопка `ChatterButton` на вкладке «ГОЛОС»
  (надпись «ЗАБОЛТАЙ» ↔ «ЗАТКНИСЬ»), подсказка «Болтаю: …», остановка при смене вкладки/закрытии/
  открытии расширенной панели; 10 тестов `VoiceChatterTests`; `docs/tts-integration.md` §4.2.

#### Юзабилити и онбординг Phase 1 — 2026-12-17

- **`ef6b1d0`:** `src/Core/Onboarding/**` — `AssistProfile` (Новичок/Стандарт/Ветеран),
  `OnboardingState` JSON schema 1 (`user://onboarding.json`), `NextStepAdvisor` (шаги меню/станции/
  полёта/поверхности), `MovementAssistRules` (сближение/посадка/наведение/бег/StuckDetector),
  `GameplayHintDirector`, `QuickHelpCatalog` (19 статей), `ContextualPromptCatalog` (16 подсказок);
  UI `OnboardingOverlay` (карточка «Что дальше?»/панель помощи `F2`), `OnboardingStore`,
  `SystemFlightView.Onboarding.cs`, `HubOnboardingCompanion` (готов к подключению в хаб),
  `InputAction.OnboardingHelp` (`F2`); 52 теста `OnboardingTests`; `docs/usability-phase1.md`.
  Подключение компаньона в хаб/меню и применение ассистов в представлении — Phase 2.

#### Создание персонажа / меню старта Phase 1 — 2026-12-17

- **`cfc6eb4`:** `src/Core/CharacterCreation/**` — `CharacterCreationCatalog` (13 профессий из
  `ProfessionCatalog` с ролями/глифами/рекомендациями/стартовыми перками/рецептами/наборами),
  `NewGameSetup`/`NewGameSummary` (ник, профессия, режим `Default`/`Creative`, `PlannedDifficulty`),
  `NicknameRules` (тримминг/лимит 20/«Пилот»; DartPower → подсказка Механик/Повар без автовыбора),
  `NewGameModeCatalog`, `DifficultyCatalog` (Story/Easy/Normal/Hard/Survival — «в планах»,
  `IsImplemented=false`), JSON schema 1/миграция schema 0, `CharacterSetupFileStore`,
  `CharacterCreationService.BuildStartPlan` (профессия + `SandboxSessionState`); UI
  `NewGameSetupPanel` (PS1 640×480, секции Профессия/Режим/Ник/Бонус/Внешность/Сложность-тизер/
  сводка/Начать), `CharacterSetupStore`; интеграция `MainMenu` («Новая игра» открывает настройку),
  `GameContext.StartNewWithSetup`, `GameSession.Setup/StartPlan`; 68 тестов; `docs/character-creation-phase1.md`.
  Реальные эффекты сложности, выдача бонусного набора в инвентарь и полная песочница — следующие фазы.

#### Расширенные настройки TTS — 2026-12-17

- **`adc2c1c`:** `TtsCategory` (10 категорий: FlightCritical/FlightImportant/FlightFlavor/Guidance/Achievements/
  Saves/Wanted/HorrorFear/DiaryMedia/NpcDialogue), `TtsVoiceMode` (Auto/System/Procedural/Alien),
  `TtsCategorySettings` (`Enabled`, `VoiceMode`, `VoiceId`), `TtsCategoryCatalog`, `TtsCategoryResolver`;
  `TtsSettings.Categories` (JSON `categories`, обратная совместимость, `ImportantOnly` как алиас флейвора),
  `Normalize`/`Clone`/`ValueEquals`; категория в `TtsAnnouncement`, фильтрация в `TtsAnnouncementQueue`,
  маппинг в `TtsNoticePolicy`, выбор эффективного режима/голоса и фолбэки в `TtsService` (выключенная
  категория не звучит и не показывает субтитр); 44 новых теста (`TtsAdvancedSettingsTests`).
- UI: кнопка «РАСШИРЕННЫЕ НАСТРОЙКИ TTS» на вкладке «ГОЛОС» и модальная PS1-панель `TtsAdvancedPanel`
  (10 строк, колонки «Озвучка / Тип голоса / Голос», описание/эффективный маршрут, клавиатура/мышь/пад/тач,
  сохранение в `settings.json`); headless smoke меню/настроек/полёта — exit 0; `docs/tts-integration.md`
  обновлён; golden/снимок не затронуты.

#### Анимированный кулдаун опасных кнопок — 2026-12-17

- **`DangerCooldown`** (`src/Core/UI/DangerCooldown.cs`) — чистая модель «загрузки в кнопке»:
  `Begin/Advance/Cancel`, прогресс/проценты/остаток, срабатывание ровно один раз, защита от
  некорректных `delta`/длительности; `DangerButtonFx` (`src/UI/Widgets/DangerButtonFx.cs`) рисует
  PS1-заполнение с бегущими полосами и подписью «…%».
- Применено: `AchievementPanel` (сброс достижений по `R`/кнопке «СБРОС» — анимированный кулдаун 1.15 с,
  отмена закрытием/`Esc`), `SaveSlotsPanel` (подтверждение перезаписи/загрузки — «да» запускает
  кулдаун, затем `SlotActivated`), `PauseMenuPanel` (выход/закрытие комнаты/завершение смены/выход из
  игры — «да» запускает кулдаун, затем действие); повторные нажатия во время кулдауна игнорируются.
  10 тестов (`DangerCooldownTests`); `docs/danger-button-cooldown.md`; golden/снимок не затронуты.

#### Страх и «кирпичи» Phase 0 — 2026-12-17

- **`d203e96`:** `src/Core/Horror/FearBrick*.cs` + `BrickSpawnGenerator.cs` — шкала/стадии страха
  (Calm → Uneasy → Scared → Terrified → Panic), триггеры (хоррор-встречи, темнота, грозы, резкие звуки, погоня,
  низкий рассудок, кооп-поддержка), настройки Off/Soft/Full; при сильном испуге/панике детерминированно спавнятся
  «кирпичи» с физическими параметрами (`BrickSpawnSpec`: размер ~0.25×0.12×0.065 м, масса/плотность, скорости,
  угловая скорость, кватернион, трение/упругость, срок жизни/деспавн, лимиты/кулдауны, серия при панике),
  подбор/бросок/материал/декор как данные, 29 цензурных шаблонов реплик/субтитров/TTS/дневника/СМИ/ачивок,
  `FearBrickStateSave` JSON schema 1; 72 теста; `docs/horror-fear-bricks-phase0.md`. 3D-спавн `RigidBody3D`/звук/UI —
  следующие фазы; golden/снимок v9 не затронуты.

#### Необычные механики: дизайн-документ — 2026-12-17

- **`c71e55f`:** `docs/unique-mechanics-ideas.md` — 144 необычные механики (`U-*`) по 11 разделам (космос/полёт,
  планеты/экосистемы, биология/гиганты, NPC/общество, экономика/профессии, кооп/асимметрия, диегетический UI,
  секреты/ARG, хоррор/страх, время/память/сейвы, необычные предметы/мемы), 14 кросс-цепочек, топ-20, 41 быстрая
  победа, 15 предложений в ROADMAP, анти-риски; «кирпичный предохранитель» (`U-HOR-01`) развит как механика.

#### Маленькие чудеса: дизайн-документ — 2026-12-17

- **`49bf5de`:** `docs/small-wonders-ideas.md` — 169 маленьких удивительных деталей по 21 разделу
  (`SW-HUB`…`SW-PHOTO`: станция, корабль, полёт, поверхность, биомы, поселения/дары, NPC/Марков, питомцы,
  готовка, инвентарь/алхимия, торговля/верфь, религия, СМИ/реклама, дневник, романтика, хоррор/страх, секреты,
  события/погода, TTS/языки, кооп, фото/настройки) + 20 микрособытий `WA-01…20`, 12 кросс-цепочек
  `SW-CHAIN-01…12`, топ-25 «сначала» и 40 быстрых побед; бюджет `WonderDirector`/«тихие часы»/кулдауны,
  golden/снимок v9 и `WorldSimulation` не затрагиваются, производные сиды `wonder-v1`/`wa-v1`.

#### Реклама, переводчик и «АдБлок»: дизайн-документ — 2026-12-17

- **`66f077e`:** `docs/ads-adblock-phase0.md` — вымышленная инопланетная реклама/вывески (11 носителей +
  `Protected`-исключения; материал Simple/Holographic/Mechanical/Ethereal, статика/анимация/аудио), процедурные
  бренды/слоганы из `AlienLanguage`, 5 вариантов перевода, переводчик уровней 0–5 + артефактный, TTS/субтитры;
  предмет «АдБлок» у Сектантов (id 71, случайный L1–L3, `/upgrade` только в песочнице, матрица «носитель × уровень»:
  L1 маска/деперевод, L2 невидимый текст/графика, L3 полное скрытие без снятия коллизии/физики), перегрев/радиусы,
  4 ачивки, кооп-хост-авторитет, JSON schema 1, фазы 0/1/2, тест-план, топ-15 и 30 быстрых побед.

#### Локальные артефакты и исправление pre-release — 2026-12-17

- `tools/package-build.ps1` + `tools/build-artifacts.cmd` — локальная сборка тех же Windows-архивов, что делает
  `Release Build`: тесты (Debug, чтобы не трогать Release-вывод серверов), C# Release + Godot export, `dotnet publish`
  серверов win-x64 self-contained, `--selftest`, упаковка `artifacts/DarkSpace-client-windows-x64.zip` и
  `artifacts/DarkSpace-servers-win-x64.zip`, `SHA256SUMS.txt`, `build-info.txt`;
  `-SkipTests/-SkipClient/-SkipServers/-VersionedCopies/-DownloadTemplates`. `artifacts/` в `.gitignore`.
  Версионированные копии (`*-<version>.zip`) создаются только с `-VersionedCopies` (по умолчанию в `artifacts/`
  ровно два архива — клиент и серверы, как в GitHub-релизе). `tools/fetch-godot-templates.py` при отсутствии
  export templates автоматически докачивает только Windows x86_64 release-шаблон (~36 МБ через HTTP Range)
  в `%APPDATA%\Godot\export_templates\4.7.1.stable.mono`; `-DownloadTemplates` — запасной полный архив (~1.2 ГБ).
- `.github/workflows/release.yml`: артефакты Actions разделены на `darkspace-client-windows-x64-<sha>` и
  `darkspace-servers-win-x64-<sha>` (раньше оба zip лежали в одном «клиентском» артефакте); при публикации релиза
  удаляются устаревшие `DarkSpace-*.zip` (например старый общий `DarkSpace-windows-x64.zip` в `nightly`); тег
  `nightly` переносится на собранный коммит (`PATCH git/refs/tags/nightly`), чтобы архив и исходники совпадали.
- Ретроактивно помечены pre-release: `v0.2.1-alpha`, `v0.2.1-alpha2`; у `nightly` удалён устаревший ассет
  `DarkSpace-windows-x64.zip`.

#### Флора, гипердеревья, гигантская фауна и оазисы Phase 0 — 2026-12-17

- **`58c41ad`:** `src/Core/Biosphere/**` — 17 видов растений/лесов (патчи Grove/Clearing/Trail/ForestEdge/Island/
  Corridor, тропы/подлесок, стриминг+LOD-бюджеты LowSpec/Medium/High), `HyperEarthClassifier` (масса/радиус/
  гравитация), гипердеревья (ярусы/платформы/пещеры/ресурсы/симбиоз) и 9 видов гигантской фауны в духе динозавров
  (стада/миграции/агрессия/добыча), оазисы на дюнах (`Natural`/`Domed`, лимиты 4/3/1, зависимость от атмосферы/
  экстремальности), `BiosphereState` JSON schema 1; 72 теста; `docs/flora-oases-phase0.md`.

#### Подарки племенам и ответные дары Phase 0 — 2026-12-17

- **`a2b13cf`:** `src/Core/Gifting/**` — 12 категорий даров, уместность/ценность/качество, 6 стилей реакции
  (племя/город/мегаполис/купол/летающий город/колония), культуры/религии/биомы, `Accepted/Delighted/Awkward/
  Refused/Offended`, журнал/щедрость/бюджет, накопление ответных даров и выдача при визите
  (`ToShip/AtEntrance/InHands`), кулдауны/забывание, генератор редких ожерелий/фруктов/поделок/тотемов/рецептов,
  `GiftSaveState` JSON schema 1; 77 тестов; `docs/tribal-gifts-phase0.md`.


#### Микро-взаимодействия: дизайн-документ — 2026-12-17

- **`e5738c0`:** `docs/micro-interactions-ideas.md` — 295 идей по 25 системам (станция, корабль, полёт,
  поверхность, флора/фауна, леса/гипердеревья, оазисы, поселения, подарки/ответные дары, NPC/Марков,
  питомцы, профессии/готовка, инвентарь/алхимия, торговля/верфи/Архикоин, религия, СМИ, дневник, романтика,
  хоррор, секреты, события, TTS/языки, кооп/чат, фото, настройки, обучение), 12 кросс-цепочек, топ-20,
  50 быстрых побед, 14 предложений в роадмап; анти-эксплойт для подарков; golden/снимок не затронуты.

#### Романтика Phase 0 — 2026-12-17

- **`2b28c99`:** `src/Core/Romance/**` — 8 шкал/стадии, `RomanceCompatibility` (8 факторов),
  `RomanceStageRules`/`RomanceDynamics` (время/конфликты/помолвка/брак/вдовство/разрыв), 12 действий
  с требованиями/кулдаунами/рисками, 10 категорий подарков, 8 мест/8 занятий, 5 видов писем, 5 «сердечных»
  квестов, реакции NPC по вере/чертам/настроению/`MarkovThoughtKind`, кооп-приглашения/согласие/приватность/
  блок/парные титулы, JSON schema 1; 73 теста; `docs/romance-phase0.md`. В роадмап добавлена пасхалка
  «ФУУРРЕ» (романсить боевого питомца → отказ + ачивка).

#### Профессии, кукинг и хоррор Phase 0 — 2026-12-17

- **`3ec1962`:** `src/Core/Professions/**` + `src/Core/Cooking/**` — 13 профессий с навыками/перками/прогрессией
  до 20 уровня/сбросом (в песочнице опыт = 0), 18 ингредиентов/14 рецептов/2 эксперимента, бросок качества
  «шедевр ≥0.80 / норма ≥0.42 / полная срань», отравление, порча/консервы/рынок/конкурсы/10 достижений/кооп,
  `NicknameEasterEgg` («DartPower» → Механик или Повар, тримминг+case-insensitive, не выбирает сам), JSON;
  80 тестов.
- **`f1a1331`:** `src/Core/Horror/**` — 10 хоррор-рас (Шёпотники, Тот-кто-сбоку, Подменыши, Иглостая стая,
  Червь-в-кишках, Красный хор, Дети пустоты, Ржавый святой, Счётчик, Пожиратель фонарей), редкость от
  `(worldSeed, SiteKey, slot)` с ночью/бурей/руинами/биомом и безопасными зонами, стадии
  Tracks→Whisper→Ambush→Chase→Captivity, плен/наблюдение/побег/выкуп/спасение/эвакуация, травмы/потери,
  `HorrorFearModel` (пульс/дрожь/паника/галлюцинации), 10 контрмер/6 наград, настройки Off/Soft/Full, JSON;
  74 теста.

#### Курсор-«рука» на кликабельном UI — 2026-12-17

- **`ce6ccde`:** `CursorPolicy` (engine-free: занятый указатель → стрелка, текст → I-beam, кликабельно → рука,
  disabled/фон → стрелка), `UiCursor`/`UiCursorRouter` (один опрос `GuiGetHoveredControl()` за кадр, авто-установка
  для Button/CheckButton/OptionButton/TextureButton/Slider/ItemList/Tree/TabBar), `IUiHandTarget` для 17
  custom-панелей (Guide/Pause/Slots/Achievements/Wanted/Shipyard/Editor/UniverseMap/Diagnostics/Inventory/
  Market/MissionBoard/Buffet/Karaoke/Dialogue/WhatsNew/Weekly); сброс при уходе/фокусе/захвате мыши/портале;
  тач не затронут; `docs/ui-cursor.md`; 12 тестов.

#### Систематическое версионирование и 0.3.0 — 2026-12-17

- Введён единый источник версии `src/Core/Versioning/GameVersion.cs` (SemVer 2.0.0): `Version=0.3.0`,
  `Tag=v0.3.0`, Major/Minor/Patch, `SnapshotSchema`, `SaveSchema`, `ProtocolVersion`, `TryParse`/`Compare`.
- `project.godot` и `WhatsNewCatalog.DefaultVersion` синхронизированы; unit-тесты `GameVersionTests`
  проверяют совпадение, SemVer-правила и `SnapshotDigest.FormatVersion`.
- Политика `docs/versioning.md`: MAJOR/MINOR/PATCH, предрелизы `-alpha.N`/`-beta.N`/`-rc.N`, независимые
  схемы (снимок/сейв/протокол/контент), теги `vX.Y.Z`, чек-лист релиза и совместимость сервера.
- В «Что нового» добавлена запись `0.3.0: голос и вселенная`; старые вольные строки версий остались только
  в истории. Текущая версия — **0.3.0**.



#### MarkovReasoning и разговоры NPC Phase 0 — 2026-12-17

- **`cdb08db`:** `src/Core/MarkovReasoning/**` — 20 типов мыслей/10 стилей, корпуса/диалекты/мутации/обучение,
  цепи Маркова 1–3 порядка (старт/конец/сглаживание/антиповтор), `ThoughtGenerator` с настроением/памятью,
  `NpcConversation`/`ConversationCompatibility`/`ConversationScheduler`, `SpeechBubbleModel` (LOD 6/14/26 м,
  лимит 6, приоритеты, скрытие в бою/паузе), `ProximityAudioModel` (дистанция/окклюзия/вакуум/шлем/толпа,
  азимут/высота/усиление/ФНЧ), JSON schema 1; 79 тестов; `docs/markov-reasoning-phase0.md`.

#### Струнная физика и математическое ядро Phase 0 — 2026-12-17

- **`c7e172d`:** `src/Core/PhysicsTheory/**` — 18 теорий с объяснениями/уровнями понимания/пререквизитами,
  дерево 25 узлов `Strings→Superstrings→M-Theory/Holography/QuantumGravity` с эффектами (частичный обман
  скорости света, «Взлом физики», щиты, стабилизация червоточин, сканеры/двигатели), 6 лабораторий
  (Калаби–Яу/резонатор/браны/E₈/суперпары/голография), JSON schema 1; 69 тестов.
- **`9a3f4d6`:** `src/Core/Math/**` (namespace `DarkSpace.Core.MathCore`) — константы/коэффициенты/допуски,
  `MathSeedMixer` (SplitMix64-совместимый), `MathRatio`/`MathPattern` (золотое деление, орбитальные радиусы,
  Фибоначчи, фазы/ритмы, спираль Фогеля, октавы), 14 головоломок и «ключи Архитектора», JSON schema 1;
  78 тестов. Namespace отклонён от `Math`, чтобы не затенять `System.Math`.

#### Редкие галактические объекты и классы планет Phase 0 — 2026-12-17

- **`1574c2f`:** `src/Core/GalacticWonders/**` — 6 типов двойных (MM/GG/OO/MG/MO/GO) с Kepler-периодом/
  барицентром/затмениями/приливами/Рошем, 9 редких объектов (ЧД, протопланетный диск со стадиями/коллапсом,
  червоточины без урона, центр галактики с одноразовым разговором/наградой и градиентом покраснения,
  кометы/пояса/туманности), 21 категория планет (T0-подтипы, T1–T3, особые: родная/кубические/сказочные 10
  видов/без пряности/«сохранённая игра»/спутники/газовые гиганты 4 палитр/планета-приключение/Земля/без знака),
  маппинг на `PlanetData`, JSON schema 1; 118 кейсов тестов; `docs/galactic-wonders-phase0.md`.

#### Секретные системы Phase 0 — 2026-12-17

- **`b957caa`:** `src/Core/Secrets/**` — «Солнечная система» (12 тел: Солнце/Земля/Луна/Меркурий…Нептун/пояс/
  Плутон, достижения «Явное предначертание»/«О человечество!», правила разрушения/терраформинга) и «Рай»
  Архитектора (Врата/Храм/Сад/Хор Стражей/Тихий Груз/Архив Переводчиков, вход квест+предмет+ранг, одноразово,
  связи с Храмом/сектантами/переводчиками), адреса скрытого сектора 255/систем 4032–4095, условия доступа/11 причин
  отказа/слухи/кулдауны, лут/награды/последствия, JSON schema 1; 68 тестов; `docs/secret-systems-phase0.md`;
  файлы добавлены через `git add -f` (в `.gitignore` есть `secrets/`).

#### Каталог читов/команд Phase 0 — 2026-12-17

- **`10bbdb1`:** `src/Core/Commands/**` — 43 команды (addCargo/listSpecies/listEmpires/solarRollover/picking/debug/
  trade/rares/flyto …/money/day/siderealDay/year/zones/setRelationship/setArchetype/setEmpireTrait/startEvent/
  rename/planet/addAllies/clearPlanet/runCinematic/forceAdventure/dump/wildlife/reach/initStarRecords/
  initPlanetRecords/allEmpires/speedUI/vtune/dumpEventTimes/listComm/forceAutoSave/enableGetOut/lateGame/
  testTravel/alex/demo/cheatHelp) с RU/EN-алиасами, типами/диапазонами, ролями, подтверждениями, аудитом,
  `CommandParser` с кавычками/автодополнением, `CommandService` Allow/Deny/NeedsConfirm, bridge в Sandbox-аудит,
  JSON schema 1; 60 тестов; `docs/cheat-commands-phase0.md`.

#### Сектанты, пираты, значки, артефакты и пряность Phase 0 — 2026-12-17

- **`43e03b4`:** `src/Core/Sectants/**` — империя Сектантов у центра галактики (отношение −70, фазы
  Ignore/Circle/Attack, штрафы −100, исходы +200 «Искоренение зла» / −200 «Игра с огнём»), пираты-остатки
  (неуничтожимы/без союза, мародёрство/респавн/чёрные рынки), 15 значков/5 степеней/ранги 1–10 «Высшее
  существо», артефакты («жёлтые радиоволны», засады, кража/цены/трофеи/инструменты поверхности), пряность
  (`spice_*`, локальные названия/цены/контрабанда), JSON schema 1; 77 тестов; `docs/sectant-empire-phase0.md`.

#### TTS в игре Phase 1 — 2026-12-17

- **`248e7e2`:** `TtsService` (системный TTS Godot RU/EN/LT/PL + процедурный `SpeechSynth` → `AudioStreamWav`
  на шине `Voice` + инопланетный режим через `AlienTtsSpeech`), `TtsAnnouncementQueue` (Critical/Important/Flavor,
  кулдауны 2/6/20 с, дедуп, «только важное», отсечение в посадке/перегрузке), `SubtitleOverlay` (2 строки RU +
  alien-оригинал, скрытие в паузе/модалках/фото/интерьере), вкладка «ГОЛОС» в настройках (режим/язык/голос/
  громкость/rate/pitch/субтитры), фолбэк на процедурный голос; `docs/tts-integration.md`; 33 теста (96 кейсов).

#### Взаимодействие с NPC Phase 0 — 2026-12-17

- **`d971e55`:** `src/Core/Interaction/**` — 18 интентов чата с RU/EN-парсером (вежливость/капс/эмодзи/сленг),
  реакции по профилю/контексту с эффектами Trust/Fear/Respect/Alert/Wanted/TradeDiscount/Mission/Hint/Rumor/News
  и толпой, `VoiceTone`/`NpcHearingModel` (дистанция/окклюзия/вакуум/шлем/радио/HRTF) и реакции на крик/шёпот/
  смех/грубость, 12 жестов с культурной матрицей/контекстом/ответными жестами, каталог сингл-команд с правами/
  подтверждениями/аудитом, история 32 записей/JSON schema 1; 79 тестов; `docs/npc-interaction-phase0.md`.

#### Инопланетные СМИ Phase 0 — 2026-12-17

- **`8cdf022`:** `src/Core/Media/**` — 16 архетипов изданий (агентства/таблоиды/государственные/пиратское
  радио/научные/религиозные/соцсети) с владельцами/языком/предвзятостью/доверием; генерация статей из
  `CosmicEvents` (заголовок/лид/2–5 абзацев, стили, версии одного события, слухи/опровержения/молчание),
  `MediaAddressFormatter` (вселенная→…→тело + дистанция/направление/дата), лента 512 с подписками/фильтрами/
  поиском/непрочитанным, JSON schema 1; 63 теста; `docs/alien-media-phase0.md`.

#### Диагностический журнал — 2026-12-17

- **`381228a`:** `src/Core/Diagnostics/**` (кольцо 600 записей, категории игра/сеть/сейв/рендер/события/ошибки,
  фильтры/поиск, маскирование путей/токенов, JSON schema 1, экспорт txt+json), `DiagnosticLogSink` к `Log`,
  `DiagnosticsRuntime` с координатами/uptime/digest v9, оверлей `F3`/`F12` (CanvasLayer 92, PS1 640×480),
  хуки меню/полёта/сейвов; `docs/diagnostics-journal.md`; 64 теста.

#### Песочница и права Phase 0 — 2026-12-17

- **`e3be9a5`:** `src/Core/Sandbox/**` — `SandboxRules`/`Everything` (бесплатные цены/крафт/рецепты/миссии/
  спавн/телепорт/свободные кредиты/отключение опасностей), роли Player/Host/Admin/Developer и проверки прав,
  серверная политика (по умолчанию выкл., токен/белый список/лимиты), аудит, изоляция песочных сейвов
  (достижения/рейтинги/события не считаются), декларативные grant/spawn/teleport/unlock, JSON schema 1;
  60 тестов; `docs/sandbox-phase0.md`.

#### A-Life космические события Phase 0 — 2026-12-17

- **`8794cda`:** `src/Core/CosmicEvents/**` — каталог 27 типов (слияние ЧД, сверхновые/гиперновые, гамма-всплески,
  столкновения, захват планеты, пульсарные глитчи, блуждающие тела, разрушение станций/поселений, бунты/эпидемии,
  вспышки/радиация, аномалии/червоточины, «тишина»), адреса вселенная→скопление→группа→галактика→сектор→система→тело,
  детерминированный планировщик/директор с окнами и регионом, наблюдаемость (орбита/небо/приборы/слухи),
  контракты последствий (орбиты/массы/цены/население/репутация/лут), журнал/JSON; 112 тестов;
  `docs/cosmic-events-phase0.md`.

#### Инопланетные языки и письменность Phase 0 — 2026-12-17

- **`fbbf217`:** `src/Core/Language/**` — `AlienLanguage.Generate` (фонология/грамматика/лексикон 52 корня/
  имена 8 категорий/фразы), `AlienScript.Generate` (глифы, LTR/RTL/вертикально, атлас 8/12/16/24, растеризация),
  `AlienVoiceProfile.Generate` (параметры и фонемная строка для TTS), JSON schema 1; 70 тестов;
  `docs/alien-language-phase0.md`.

#### Процедурный TTS Phase 0 — 2026-12-17

- **`876ddb3`:** `src/Core/Audio/Tts/**` — 80+ фонем EN/RU, text→phoneme и русская транслитерация, 4-формантный
  синтез (пила+шум, смычки/фрикативы/носовые, коартикуляция, интонация, вибрато/шёпот/рычание), профили и
  8 пресетов + `CreateProcedural(seed)`, PCM 22050/WAV, лимиты (512 фонем/30 с); 60 тестов; `docs/tts-phase0.md`.

#### Религии, культы и верования Phase 0 — 2026-12-16

- **`e428b7c`:** `src/Core/Religion/**` — 12 архетипов религий, пантеоны/догматы/табу/праздники,
  `ReligionOrgGenerator` (ранги, десятина/казна/земли, влияние/союзы/конфликты, святость/коррупция,
  `WantedFaithPolicy`), `RitualSystem`/`ReligionCalendar` (11 обрядов, год 360 дней, инквизиция),
  `FaithProfile`/`FaithReactionRules` (набожность/сомнения/ересь, эффекты на рынок/миссии/розыск/укрытие),
  `ReligionRelations`/`ReligionEventGenerator` (схизмы/проповеди/слухи), `ReligionState`/JSON schema 1;
  125 тестов; `docs/religion-phase0.md`.

#### Алхимия и процедурные ресурсы Phase 0 — 2026-12-16

- **`a5b67ea`:** `src/Core/Alchemy/**` — 12 первоэлементов (78 сочетаний), 20 правил
  (Success/PartialSuccess/SideEffect/Failure/Explosion), 10 рецептов 6 школ, `AlchemyEngine`, генератор
  ресурсов и имён из двух элементов, профили происхождения, `AlchemyState`/JSON schema 1; 104 кейса тестов;
  `docs/alchemy-phase0.md`.

#### Космическое освещение в рендере — 2026-12-16

- **`46b8dfd`:** `RenderLightPlan` (цвет/энергия/направление/ambient/ночная сторона/сумерки, бинарные и
  тройные пары, затмения, альбедо), `SystemFlightView.Lighting.cs` (звёзды, второй DirectionalLight, прожектор
  станции, `space_sky`, uniforms планет/атмосфер/гроз), `SurfaceWorldView.ApplyCosmicLighting`; шейдеры
  earthlike/газовых/boiling/barren/атмосферы получили свет звёзд и `terminator_softness`; тиры LowSpec…Ultra
  (1–4 источника), PowerSaving ×0.5 обновления; `docs/cosmic-lighting-render.md`; 17 тестов.

#### Верфь: общий кошелёк и гараж в сейве — 2026-12-16

- **`70af3c2`:** `IShipyardWallet`/`ShipyardWallet` — верфь тратит кредиты игры (предрейсовый хаб — `HubCredits`,
  док — кредиты смены через аддитивный `WorldSimulation.Shipyard.cs`, 2 члена `GameServer`), атомарные
  транзакции/«Не хватает N кр.»; `SaveGame.Shipyard` (nullable, схема v2) в слотах/автосейвах/F5, legacy-импорт,
  «Новая игра» — пустой гараж; баланс/«ПОСЛЕ» в панели верфи; `docs/shipyard-wallet.md`; 18 тестов.

#### HUD/чат/сеть не перекрывают документацию — 2026-12-16

- **`02cb573`:** причина — `Hud/Guide` создаётся в `SystemFlightView.tscn` раньше рантайм-оверлеев
  (`CrewOverlay`, пинги, HUD, тосты) в том же `CanvasLayer Hud`; у `AchievementToastOverlay` был `ZIndex=90`.
  `HudOverlayPolicy`/`OverlayStackModel`: модалка подавляет HUD, чат/сеть/пинги/маркеры скрываются,
  тосты замирают, ввод чата закрыт, история/непрочитанные сохраняются; модалки подняты в конец слоя;
  `docs/ui-overlay-layers.md`, 10 тестов; кадры before/after Guide/Achievements/Wanted/Settings/Slots.

#### Главное меню: секции и просторная раскладка — 2026-12-16

- **`7384149`:** 11 пунктов разбиты на ИГРА/МИР И ТВОРЧЕСТВО/СИСТЕМА, кнопки 36 px, шрифт 15,
  зазор 6/8, широкие «Продолжить»/«Новая игра»/«Выход», focus-neighbours по сетке, первый фокус
  «Продолжить/Новая игра»; `MainMenuLayout` + 10 тестов (вместимость, пересечения с планетой/заголовком/
  подсказками, уплотнение), `docs/main-menu-layout.md`; планета 37% и портальные переходы не менялись.

#### Среда и опасности поверхности — 2026-12-16

- **`db48e48`:** `SurfaceHazardModel` — лава 16 hp/с (8 с охладителем), жар/фон вулкана 414–620 °C,
  охлаждение до 4 энергии/с, холод/переохлаждение на льду и ночью, кислоты без фильтра ×0.08,
  радиация `level×0.25×dt` (защита ×0.35), дозиметр (`DosimeterModel`, порог 100 мкЗв/ч),
  HUD-полоса ОЖОГ/ЖАРКО/ХОЛОД/ТОКСИНЫ/РАДИАЦИЯ + сирена/тосты, предметы `dosimeter`/`radiation-shield`;
  снимок/digest v9/golden не менялись (3086 unit + 44 integration); `docs/surface-hazards.md`.

#### Волна после issue #3: розыск в игре, слоты сохранений, атмосфера в небе/облаках — 2026-12-16

- **Розыск Phase 1 UI (`6475acc`):** `WantedSession` (инциденты/юрисдикция/очередь), HUD «РОЗЫСК N/M»
  с полосой/погоней/укрытием, отказ в стыковке при 3+, панель «Розыск» (что сделал/как исправить),
  аддитивный `SaveGame.Wanted`; демо-триггеры вместо оружия, `docs/wanted-ui.md`.
- **Слоты сохранений (`1231191`):** `SaveSlotCatalog`/`SaveSlotMetadata`/`SavePolicy`, 3 ручных + быстрый + 5 авто
  с ротацией/бэкапами, `F5`/`F9` (фоторежим → `F10`), меню «Сохранить/Загрузить» в паузе и главном меню,
  отказы с причиной; `docs/save-slots.md`.
- **Карта мироздания Phase 1 UI (`82044d6`):** `UniverseMapPanel` (Вселенная→Скопления→Группы→Галактики→
  Окрестности→Системы), зум/панорама/вращение, 8 слоёв, поиск, hit-test, маршрут/ETA/топливо/риск и отказы,
  вход из карты системы (`Tab`)/«Обзора вселенной»; `docs/universe-map-ui.md`.
- **Текстовый чат Phase 1 (`8953c9b`):** `src/Core/Chat/**` (6 каналов, история/непрочитанное/фильтр/антиспам,
  команды, «Вестник» в сингле), развёрнутая панель/CrewOverlay, ввод `Y`/геймпад/тач, сеть аддитивно
  (`channel`/`to`, ЛС, цензура на хосте); `docs/text-chat.md`.
- **Достижения Phase 1 (`1ac0834`):** `AchievementService`/`AchievementFileStore` (`user://achievements.json`),
  экран «Достижения» в меню и паузе, тосты, триггеры (диковинки/контракты/торговля/посадки/буфет/фото/кооп/смена),
  титул/рамка/сброс; `docs/achievements.md`.
- **Боевые питомцы Phase 0 (`b811a5e`):** `src/Core/Pets/**` — 13 видов + 3 эволюции (Decoy Cat, Ducky Dino,
  Croco Vile, …), `PetAiModel` (команды/цели/кулдауны/характер/голод/настроение/эффекты), получение от сида,
  коллекция/JSON, 64 теста; `docs/combat-pets-phase0.md`.
- **Гроза на поверхности (`85ef872`):** `storm_clouds.gdshader` + `storm_bolt.gdshader` (AABB-марш, fBm, HG,
  Бер—Ламберт, IGN-дизеринг, ACES; LowSpec — слои), `StormSkyDeck` (купол 2300 м, пул разрядов с ветвями,
  `OmniLight3D`-вспышка), `StormThunder` (процедурный гром, HRTF), `StormModel.Derive` по химии облаков,
  `LightningTimeline` (детерминизм, гром = dist/343, Danger01), HUD-строка грозы/вспышка/«удар рядом»;
  LowSpec 2.1–2.2 мс, High 3.7–4.4 мс (RTX 2060 SUPER + ANGLE); `docs/storm-clouds-surface.md`; 16 тестов.
- **Орбитальные грозовые облака (`ecad0e9`):** `orbital_storm_clouds.gdshader` + `OrbitalStormModel/Quality/Hud` —
  слоистые облака по химии атмосферы, циклоны, тени облаков, детерминированные молнии (ореол+ломаная+засветка),
  тиры LowSpec…Ultra, бейдж «гроза/пылевая буря»; `docs/storm-clouds-orbital.md`; 19 тестов.
- **Качество в основном полёте (`1ac5686`):** `FlightRenderQualityPlan`/`SystemFlightView.Quality.cs` —
  RenderScale (3D-буфер 50–100%), FpsLimit, тени/каскады/дальность, StarCount/DustDensity, сегменты сфер
  планет/атмосфер/станции, октавы текстур, маяки, PowerSaving; горячий опрос настроек раз в 0.5 с;
  `docs/flight-quality.md`; 77 новых тестов.
- **Атмосфера в визуале (`48bd60b`):** `LandingAtmosphereLook`/`LandingSurfaceLook.From(..., atmosphere)`/
  `PlanetPalettes.WithAtmosphere` — небо/горизонт/закат/дымка/облака/осадки/опасности из состава атмосферы,
  низкополигональные облака/дождь/пепел в `SurfaceWorldView`, HUD-блок среды; `docs/atmosphere-composition-phase0.md`.
- **Проверки:** build 0/0; **3012 unit + 42 integration**; headless smoke — exit 0.

#### Волна issue #3: вылазка v9, сроки контрактов, вид/шаги/красться, события неба, секретная косметика — 2026-12-16

- **Вылазка и инвентарь (`510810e`):** `Expedition`/`ExpeditionCommand`/`ExpeditionSnapshot`, `SurfaceMoveCommand`,
  `SurfaceYield`, панель `I` (`InventoryPanel`), скафандр/O₂/энергия/здоровье в HUD, локальные сейвы вылазки
  (`ExpeditionSaveState`, `SaveManager` v1→v2), сетевые команды/роль-политика; digest **`darkspace-snapshot-v9`**,
  `docs/expedition-inventory.md`.
- **Сроки контрактов (`33c2168`):** старая формула упиралась в минимум (150–280 с), стало доставка 300–600 с,
  разведка 240–560 с, снабжение 360–660 с (формула от орбиты/`V_ref` + наземный запас); `MissionDeadline`
  (мм:сс, «осталось», СРОЧНО, тосты/предупреждения); golden v9 → `7dcd9848…` (сценарий не менялся);
  `docs/contract-deadlines.md`.
- **Вид 1/3 лица и красться (`b8501b1`):** `Z`/`R3` с плавным переходом/FOV/глазами, `SurfaceCameraModel`;
  `SurfaceGroundModel`/`SurfaceFootstepTracker`/`SurfaceFootstepSynth` (8 грунтов, пул голосов, LowSpec),
  пыль/брызги/искры, head bob `B`, дыхание/выносливость; `Ctrl`/D-pad ↓ — красться 1.55 м/с, шум/радиус,
  HUD `КРАДЁШЬСЯ`; аддитивное `sneak` в кодеке; `docs/surface-camera-and-sneak.md`.
- **События неба (`81bdafa`):** 17 типов (звездопады/болид/астероид/корабли trade/patrol/pirate/cult/спутники/
  станция/сияние/пылевая и кислотная бури/прилив/затмение/вспышка/обломки/капсула), сид от мира/системы/планеты/
  слота 120 с, шанс 30 %, presentation-only; HUD/журнал/низкополигональный визуал; `docs/sky-events-phase0.md`.
- **Секретная косметика (`57d0910`):** 12 предметов (шлемы/визоры/патчи/наборы цветов), детерминированная
  раскладка 24×6 мест, раздел «НАХОДКИ», осколки, аддитивный `secretCosmetics` в профиле, награда за discovery;
  `docs/secret-cosmetics.md`.
- **Проверки:** build 0/0; **2957 unit + 42 integration**; headless smoke меню/полёта — exit 0.

#### Релиз 0.2.2 — 2026-12-16

- Версия `project.godot`/`WhatsNewCatalog` → **0.2.2**, тег `v0.2.2`; в «Что нового» добавлена запись
  «0.2.2: редактор и мир».
- В релиз входят: 3D-редактор игрока (типы крестиков/«Атеист», произвольные HEX/RGB-цвета, DPT 1/2),
  применение внешности в хабе/интерьере/на поверхности, «Режим СДВГ», мышь/тач UX, крупная планета в меню,
  пресеты качества (Potato PC…DPT Quantum PC2/Steam Deck/Илья Anbernic), посадка с прогулкой по поверхности
  и взлётом, консистентная планета при посадке, Seamless World Phase 0, HRTF/вакуумный звук, кооп-фиксы,
  караоке, аркада-мультиплеер, диковинки, сходка, живые станции, Phase 0 ядра (инвентарь/ровер/бой/события/
  фракции/кланы/награды/верфь/базы/станции/атмосфера/экзотика).
- Проверки релиза: build 0/0; **2316 unit + 33 integration**; headless smoke меню/хаба/полёта — exit 0;
  серверный Release локально не собирался из-за запущенного master/relay (EXE занят), артефакт сервера
  собирает CI release-workflow.
- Релизные артефакты: `DarkSpace-client-windows-x64.zip` и `DarkSpace-servers-win-x64.zip` (CI).

#### Волна UX/внешности: appearance в игре, крестики/цвета, СДВГ-ведение, мышь/тач, меню-планета, пресеты качества, консистентная посадка — 2026-12-16

- **Внешность игрока в игре (`9a10bb5`):** причина бага — игровые сцены не читали `player_profile.json`;
  `PilotRigAppearance` применяет `PilotAppearance` к колобку в 3D-хабе, интерьере корабля (`K`) и на поверхности;
  `PlayerProfileStore.Changed`/`Revision` для live-обновления; `docs/player-appearance-in-game.md`.
- **Редактор: крестики и свои цвета (`ace2ec6`):** `PilotCrossCatalog` (6 типов, последний «Атеист» — без креста;
  православный/старообрядческий/орденский/архитекторский/оберег), `PilotColorValue`/`PilotColorSlot` (HEX/RGB
  для всех 5 компонентов, палитра/слайдеры/HEX-ввод, флаги custom), пресеты/свотчи «Цвет DPT 1» `#0088FF`
  и «Цвет DPT 2» `#0080FF`, 3D-превью с крестиками; старые JSON/профили совместимы.
- **«Режим СДВГ» (`da94e40`):** `GameSettings.AdhdMode` (default true), тумблер на «ВИД», `GuidanceModel`/
  `GuidanceOverlay` — подсказки «куда идти/куда лететь», следующий шаг, маркер/стрелка в хабе и полёте,
  скрытие в модалках/паузе/посадке/интерьере, заготовка «Отключить ведение за ручки»; `docs/adhd-mode.md`.
- **Мышь/тач UX (`d143e07`):** клики/hover/колесо/drag/ПКМ/долгий тап в Guide/Pause/Station-панелях/Arcade/
  Karaoke/WhatsNew/Weekly/сетевых панелях/Market, тач-зоны/жесты; `PointerInteractionModel`/`PointerGestureTracker`;
  `docs/mouse-touch-ux.md`.
- **Главное меню (`c9ac05c`):** «Другая планета» удалена; планета крупная/близкая справа (~37% кадра), медленно
  вращается, атмосфера/облака/терминатор, LowSpec-троттлинг; `docs/menu-planet-view.md`.
- **Пресеты качества (`7f9e22b`):** «Авто, Potato PC, Easy, Гадалка, High School, DPT Quantum PC2, Steam Deck,
  Илья Anbernic», RenderScale/FpsLimit/Shadows/Particles/TextureDetail/RamBudgetMb/StarCount/DustDensity/
  PowerSaving, миграция settings; `docs/world-quality-settings.md`.
- **Консистентная планета при посадке (`ad717c3`):** единая палитра/identity для 3D-сферы, descent/terrain
  оверлеев и `SurfaceWorldView` (сиды/небо/сторона дня/рельеф/свет), Ice больше не «серая Луна», затемнение
  перед 3D-площадкой; `docs/landing-surface-phase1.md` §9.
- **Проверки:** сборка 0/0; **2316 unit + 33 integration**; headless smoke меню/хаба/полёта exit 0;
  визуальные прогоны агентами (внешность, редактор, СДВГ, мышь, меню, посадка, настройки).

#### Волна ядер и интеграций: бесшовный полёт 1A, освещение, планеты-сироты, карта вселенной, розыск/NPC, верфь, химия/радиация, состав атмосферы, качество, гайд, консистентная посадка — 2026-12-16

- **Seamless Phase 1A (`3627450`):** `SystemFlightView.Seamless.cs`, `SeamlessFlightRig` (якоря/док-андак/
  floating origin по полосам O/P/L/LOD/стриминг) и `SeamlessQualityBinding` (настройки→профиль качества);
  рендер тел/станции/маркеров/пыли/звёзд из адаптера; PSNR=∞ к базе на старте, LowSpec и 900-кадровом полёте;
  `docs/seamless-flight-phase1a.md`; golden v8 не тронут.
- **Космическое освещение Phase 0 (`a053156`):** `src/Core/Lighting/**` — звёзды O..M/ЧД/бинарные, обратные
  квадраты, затмения, отражённый свет/кольца, атмосфера/сумерки/рефракция, локальные источники, JSON;
  `docs/cosmic-lighting-phase0.md`.
- **Планеты-сироты/руины/поселения Phase 0 (`0908051`):** `src/Core/PlanetsExtra/**` — 9 архетипов планемо
  (12 %/7 %, 50/50 лут), 12 типов руин по биомам, 8 типов поселений/реакций с репликами, JSON, 65 тестов;
  `docs/planets-extra-phase0.md`.
- **Карта мироздания Phase 0 (`a5c3306`):** `src/Core/UniverseMap/**` — иерархия Вселенная→…→Системы, LOD/сектора,
  JumpTech Standard→PartialLightCheat→PhysicsHack, маршруты/гейты/отказы, JSON; `docs/universe-map-phase0.md`.
- **Розыск/отношения рас/NPC Phase 0 (`535a6f2`):** `src/Core/Law/**` (уровни 0–6, свидетели/камеры, план реакции,
  7 способов сброса, тюрьма) и `src/Core/Npc/**` (10 черт/настроений, 14 архетипов×4 реплики, 12 идеологий,
  матрица отношений/авторитет, JSON); `docs/law-npc-phase0.md`.
- **Верфь и рынок кораблей Phase 1 (`0d46994`):** `src/Core/ShipMarket/**` (4–6 предложений от ключа станции,
  цены/ремонт/продажа/гараж/JSON) + `ShipyardPanel` (3D-превью, вкладки Купить/Собрать/Гараж, ТТХ) + терминал
  «ВЕРФЬ · ГАРАЖ» в хабе; `docs/shipyard-ui.md`.
- **Химия и радиация Phase 0 (`4a347e7`):** `src/Core/Chemistry/**` — 118 элементов + изотопы, 38 реакций,
  `ChemicalSimulation`, радиация/дозы/экранирование/дозиметр, 7 профилей защиты, оценка фона предметов;
  `docs/chemistry-radiation-phase0.md`.
- **Состав атмосферы Phase 0 (`61e4471`):** `src/Core/Atmosphere/Composition/**` — 26 газов, оптика/облака
  (включая кислотные), осадки/бури, токсичность, парник/вход, 11 пресетов, генератор; `docs/atmosphere-composition-phase0.md`.
- **Качество → прототип единой сцены (`a0c92eb`):** `QualityRenderPlan` + `SeamlessSystemView` (RenderScale/FPS/
  тени/звёзды/пыль/облака/LOD/террейн/очередь генерации, клавиши 1–5/P/`--preset`); `docs/quality-consumers.md`.
- **Путеводитель 0.2.2 (`ee285df`):** 9 разделов, 70 статей (8 новых, 8 объединений), 166 тестов;
  `docs/guide-update-2026-12.md`.
- **Консистентная посадка/взлёт (`47a60d4`):** `LandingTransitionPolicy`/`LandingCameraRig`, один 3D-мир в кадре
  (XOR поверхность/полёт), без чёрных шторок и 2D-планет, стык под дымкой палитры; лава светится локально
  (мерцающие `OmniLight3D`, искры, тёмный пепел), Ice/Exotic свои; `docs/landing-surface-phase1.md` §10.
- **Проверки:** сборка 0/0; **2794 unit + 40 integration**; headless smoke меню/хаба/полёта/SeamlessSystemView — exit 0.

#### Посадка/поверхность Phase 1 и бесшовный мир (Seamless World) Phase 0 — 2026-12-16

- **Посадка/поверхность (`16af810` + `8d5cde5`):** убрано авто-приземление «мягким касанием» без команды
  (причина «посадки сразу же»); `Landed` только через `F` и полный 8-секундный `Descent` (Approach→Entry→
  Descent→Touchdown) с отменой повторным `F` до 2 с и возвратом топлива; HUD-стадии/нагрев/прогресс
  (`LandingHudOverlay`); выход `E` на поверхность → `SurfaceWorldView`/`SurfaceWalker`/`SurfacePoi` (3D-прогулка
  колобком, небо/рельеф/вода/лава/POI по биому, корабль на площадке) → `E` в корабль → `F` 4-с взлёт на орбиту;
  чистое ядро `src/Core/Landing/**` (`LandingPresentation`/`LandingTransition`), `src/Core/Surface/**`
  (`SurfaceLayoutGenerator`, `SurfaceWalker`, `SurfaceAnchor`, `SurfacePresence`); golden v8 не тронут;
  `docs/landing-surface-phase1.md`.
- **Seamless World архитектура (`415ddc6`):** `docs/seamless-world-architecture.md` — аудит 15 разрывов,
  `WorldRoot`/якоря/floating origin/два времени/LOD/стриминг/качество/сеть, план миграции Phase 0→1→2.
- **Seamless Core Phase 0 (`eb50507`):** `src/Core/Seamless/**` — `WorldAnchorGraph` (System→Star→Planet→
  Station→Ship→DockedShip→InteriorRoom→Player), `WorldTransform` double, dock/undock, enter/exit interior,
  `SeamlessFloatingOrigin` (Orbit/Planet/Landing/Interior, rebase без дрейфа), `SeamlessLodPolicy`/TerrainLod,
  `SeamlessGenerationQueue`/`StreamingPlanner`/`StreamingBudget`, `SeamlessQualityProfile`; `docs/seamless-world-phase0.md`.
- **Atmosphere Phase 0 (`b80cb50`):** `src/Core/Atmosphere/**` — профили 10 типов планет, непрерывные плотность/
  давление/температура, `AtmosphericEntryModel` (нагрев/напор/drag/абляция), `PlanetHazardModel` (магма burn-up,
  токсичность/радиация/холод, газовые гиганты), `LandingAdvisor`, `LandingTrajectory`/`SeamlessLandingState`
  (второй круг C¹), JSON; `docs/atmosphere-transition-phase0.md`.
- **Exotic Physics Phase 0 (`27da6b5`):** `src/Core/Exotic/**` — 17 объектов (ЧД, пульсары, магнетар, кварковая
  звезда, газовые гиганты, звёзды O..M), Шварцшильд/ISCO/тень, гравитация/приливы, радиация/доза, аккреционный
  диск, лучи пульсара, атмосфера/нагрев газовых гигантов, опасности/JSON; `docs/exotic-physics-phase0.md`.
- **Seamless Render Prototype (`358b084`):** `src/Gameplay/World/SeamlessSystemView.tscn` + `SeamlessAutopilot`/
  `SeamlessTerrain`/6 шейдеров `seamless_*` — единая 3D-сцена (звезда, 7 планет, станция, корабль, атмосфера,
  рельеф), 53-секундный цикл орбита→атмосфера→поверхность→взлёт без смен сцен, floating origin/непрерывный
  масштаб/LOD, качества 1/2/3, `--selftest`/`--capture-dir`; `docs/seamless-render-prototype.md`.
- **World Quality Settings (`55b6073`):** вкладка «МИР» в настройках (`Auto/LowSpec/Low/Medium/High/Ultra`,
  GenerationSpeed/GenerationRate/StreamingBudget/LandLod/ObjectDetail/ObjectDistance/AtmosphereQuality/
  TerrainDetail/MaxActiveObjects/ChunkBudget), `src/Core/UI/WorldQualitySettings.cs`, `worldQuality` в
  `settings.json`, JSON/клампы, `docs/world-quality-settings.md`.
- **Проверки:** сборка 0/0; **2236 unit + 33 integration**; headless smoke меню/полёта/SeamlessSystemView — exit 0;
  визуальные прогоны агентами (посадка/поверхность/взлёт, прототип бесшовного мира, вкладка «МИР»).

#### Третья волна субагентов: караоке/звук хаба, диковинки в игре, 3D-редактор, ходьба по кораблю и Phase 0 ядра — 2026-12-16

- **Путеводитель (`040ece3`):** 9 разделов, 70 статей, актуализирован под все новые фичи (профили, фото,
  пинги/роли, столы, живая станция, сходка, HRTF, редкие обёртки, планы); тесты `GuideCatalogTests`.
- **Shipyard Phase 0 (`e746a8c`):** `src/Core/Shipyard/**` — 4 корпуса/3 кабины/3 двигателя/4 крыла/8 модулей/
  палитры/эмблемы/пресеты, сборка/валидация, ТТХ (Δv/масса/тяга/трюм/манёвренность; дефолт = `ShipPhysicsProfile.Default`),
  JSON; `docs/shipyard-phase0.md`.
- **StationGen Phase 0 (`807454f`):** `src/Core/StationGen/**` — 9 типов станций, 21 тип комнат, BSP-планировки
  (палубы/комнаты/двери/лифты/слоты/вывески), валидатор связности, JSON; `docs/stationgen-phase0.md`.
- **Rewards Phase 0 (`ad9f29a`):** `src/Core/Rewards/**` — 43 достижения (титулы/рамки/памятные записи),
  оценка по статистике/итогам рейса, прогресс, доска почёта, идемпотентность, JSON; `docs/rewards-phase0.md`.
- **Encounters Phase 0 (`175eef3`):** `src/Core/Encounters/**` — 9 типов встреч/сигналов (призрак «Утренней
  Звезды», SOS, пропавший корабль, миграция фауны, пилигримы, контрабандисты, патруль, караван, зонд), LOD/кулдауны,
  выборы/исходы, JSON; `docs/encounters-phase0.md`.
- **Factions Phase 0 (`0f9a672`):** `src/Core/Factions/**` — 6 фракций, репутация/ранги/отношения, товарные ниши,
  7 типов политсобытий (забастовка/выборы/схизма/налёт/блокада/пошлины/лихорадка), JSON; `docs/factions-phase0.md`.
- **Disasters Phase 0 (`9f82020`):** `src/Core/Disasters/**` — 6 бедствий «Течи», 6 отсеков, 10 действий экипажа,
  цепочки/распространение, fail-forward `Evacuated`, JSON; `docs/disasters-phase0.md`.
- **Bases Phase 0 (`4802e62`):** `src/Core/Bases/**` — площадки в космосе/на планетах от сида, 10 типов × 3 тира
  модулей, стройка/апгрейды/энергия/добыча/крафт/склад/док/население, JSON; `docs/bases-phase0.md`.
- **Clans Phase 0 (`1c35de1`):** `src/Core/Clans/**` — тег/эмблема, роли/приглашения/коды, казна, цели, 5 улучшений,
  склад/базы, чат/сходки/войны, рейтинги, JSON; `docs/clans-phase0.md`.
- **Curiosities Phase 1 (`3628356`):** `CuriositySession`/`CuriosityRuntime`/`CuriosityFlightOverlay` — 3D-билборды
  и маркеры в полёте, золотые блипы на сканере, карта с выбором/фильтром `F`/панелью сведений, скан `Z` (0.05 а.е.)
  с тостами и журналом; `docs/curiosities-integration.md`.
- **Karaoke + hub audio (`b20ee91`):** `src/Core/Karaoke/**`, `KaraokePanel`, точки `jukebox`; 5 песен, ритм-дорожка,
  хит-окна, ранги S–D, процедурный луп `KaraokeSynth`/`HubSynth`; `HubFootstepTracker`/`HubDoorAudioGate` шаги/двери;
  `docs/karaoke-hub-audio.md`.
- **Player editor (`efeb936`) + 3D preview (`5f3b581`):** `src/Core/PlayerEditor/**` (форма/цвета/7 слотов косметики/
  одежда/тиры/6 пресетов/JSON), `PlayerEditorPanel`, `PilotAvatar3D`/`PlayerEditorPreview3D` в `SubViewport`
  (орбита мышью/Q/E/RS, зум колесом, `R` авто-вращение), `PlayerProfileStore` (`user://player_profile.json`),
  кнопка в главном меню; `docs/player-editor.md`.
- **Ship interior Phase 1 (`1cb7cee`):** `src/Core/ShipInterior/**`, `ShipInteriorView`, `SystemFlightView.Interior.cs`,
  `ShipInteriorOverlay` — `K`/L3 прогулка по 6 отсекам (кокпит/коридор/кубрик/трюм/реакторный/шлюз), 6 интерактивных
  точек (кресло, трюм, инженерный пульт, койка, ящик, шлюз), полёт продолжается; `docs/ship-interior.md`.
- **ROADMAP-идеи:** покупка процедурных кораблей, ходьба внутри корабля, посадка с входом в атмосферу и выход на
  поверхность с прогулкой/возвратом/взлётом (в работе `zz/landing-surface`).
- **Проверки:** сборка 0/0; **2065 unit + 33 integration**; headless smoke меню/хаба/полёта — exit 0;
  визуальные прогоны агентами (караоке, 3D-редактор, интерьер корабля, диковинки).

#### Вторая волна субагентов: фото-режим, HRTF, «Чернильница», обёртки, ровер, бой, A-Life 2a, быстрые победы меню — 2026-12-16

- **EventDirector Phase 0 «Чернильница» (`c6504cd`):** `src/Core/Events/**` — 8 карт с выборами/таймаутами/
  кулдаунами, взвешенная колода/reshuffle, `EventOutcome` как данные, JSON; `docs/event-director-phase0.md`.
- **Редкие контракты-обёртки (`9a803c8`):** «Проклятый тостер», «Торт особой важности», «Товарищ по грузу»
  (производный сид, не чаще 1 на доску ≈11%, метка `РЕДКОЕ`, детерминированные бонусы/штрафы и
  уведомления; схема снимка/golden не менялись); `docs/rare-contract-wrappers.md`.
- **HRTF и вакуумная акустика (`3f5b093`):** `HrtfSpatializer` (ITD/ILD/pinna/дистанция, пресеты
  Headphones/Speakers/LowSpec/Bypass), `AcousticEnvironment` (Vacuum: воздух 0, корпус ФНЧ 320 Гц,
  радио/борт без фильтра; Cockpit/StationInterior/PlanetAtmosphere/Underwater), `AudioDirector`
  (`PlayUiSpatial/PlayVoiceSpatial/PlaySfxSpatial`, HRTF для MapPing/TargetLock/тревог/голосов,
  hull-тракт для plasma_* в вакууме); `docs/audio-hrtf.md`.
- **Combat Phase 0 (`7a617fb`):** `src/Core/Combat/**` — ENG/SYS/WEP, тепло/перегрев, щиты по дугам,
  импульсы/лучи/ракеты/ECM/lock, 4 лорных профиля, JSON; `docs/combat-phase0.md`.
- **Rover Phase 0 (`f4dfa1d`):** `src/Core/Rover/**` — движение по `PlanetTerrain` (уклон/сцепление/
  опрокидывание/границы), батарея/рекуперация, груз `ItemContainer` 8/60, апгрейды, бур по биомам, JSON;
  `docs/rover-phase0.md`.
- **Menu quick wins (`52db582`):** «Что нового»/версия в меню, пресеты громкости, «Скопировать
  диагностику», честная подпись «Продолжить», геймпад-глифы; `docs/menu-quick-wins.md`.
- **Фото-режим (`c036c8a`):** `F9` — обзор кабина/внешний вид, зум/FOV, фильтры ОБЫЧНЫЙ/PS1/Ч-Б/СЕПИЯ/CRT,
  сетка, скрытие HUD (`H`), PNG в `user://screenshots/` без HUD; `InputContext.PhotoMode`; `docs/photo-mode.md`.
- **A-Life Phase 2a (`a8e5402`):** `TrafficLedger`, `NewsQueue` с задержкой, `WorldDirector`,
  `DeficitSignal`, JSON, read-only мост к `LivingUniverse`; `docs/alife-phase2a.md`.
- **Мультиплеерные столы в буфете (`bbcfbac`):** `src/Core/Arcade/**` — host-authoritative столы
  2–4 + наблюдатели для «Змейки» (гонка), «Дартса» (поочерёдно) и «Очка 21» (общий стол), реванш/
  выход/дисконнект; сообщения `arcade_*` в `NetMessages`/`RoomHost`/`RoomClient`/`NetSession`;
  `ArcadeMatchPanel` + команда «СТОЛ» в `ArcadePanel` и `StationHubController`; соло не тронуто;
  `docs/multiplayer-arcade.md`.
- **Проверки:** сборка 0/0; **1599 unit + 33 integration**; headless smoke меню/хаба/полёта — exit 0.

#### Волна фич и багфиксов после кооп-плейтеста (пинги, A-Life станции, инвентарь Phase 0, сходка, диковинки, сеть, станция, полёт, переходы) — 2026-12-16

- **Кооп-пинги (`9ff89ac`):** колесо `P` (6 типов: Сюда/Цель/Опасность/Нужна помощь/Спасибо/Есть),
  host-authoritative `ping_marker` (валидация, троттлинг 0.5 с, broadcast), `PingWheelPanel`/
  `PingMarkersOverlay` с ником/дистанцией и затуханием 5 с; `docs/coop-ping-markers.md`.
- **A-Life Phase 1 «Живая станция» (`d8bea67`):** детерминированный `LivingStation` (настроение,
  трафик, 2–4 новости, ценовые слухи, 3 слуха бармена, «Пока вас не было», журнал визитов);
  интеграция в `HubCrtScreen` (режим `StationNews`), `StationHubController`, `StationHubInfoOverlay`,
  `StationLifeOverlay`, `StationNpcCatalog`; Phase 0 `ALifeConfig.Enabled=false` не тронут;
  `docs/alife-phase1-station.md`.
- **Инвентарь и выживание Phase 0 (`5bd800b`):** `src/Core/Inventory/**` — 64 предмета, слоты/вес/
  стаки, быстрые слоты, переносы инвентарь↔трюм↔ровер, биомные ресурсы, среды/выживание/эвакуация,
  подарки (текст отказа при полном инвентаре), крафт, JSON round-trip; без интеграции в снимок/UI;
  `docs/inventory-phase0.md`.
- **«Сходка недели» + «Печать признания» (`5c02950`):** `src/Core/Social/**` (ISO-недели без
  `DateTime.Now`, 3 темы, 4 вида печати, локальная доска почёта JSON), панель в главном меню,
  блок в `RunSummaryPanel`; `docs/weekly-gathering.md`.
- **«Диковинки космоса» Phase 0 (`05e80da`):** `src/Core/Curiosities/**` — 14 типов аномальных
  объектов, 8 типов аномальных планет, детерминированный генератор (15%/3.5%, лимиты, Кеплер),
  журнал открытий JSON; без интеграции в систему/сканер/снимок; `docs/space-curiosities.md`.
- **Сетевые фиксы коопа (`719fd03`):** нормализация кода комнаты (ЙЦУКЕН→QWERTY), сброс `busy`
  при ранних ошибках join, немедленный heartbeat при смене статуса; `freeAccess` по умолчанию
  выключен, один удалённый Пилот, гейт команд по роли в `SystemFlightView` + подсказка;
  `NetworkSnapshotTimeline` со сглаженным временем/телепортами, плавный док/камера без сброса
  аккумулятора; транспорт `hub_presence` (`SendHubPresence`/`HubPresenceReceived`/`Left`).
  Серверный код `servers/**` тоже поправлен (нужен деплой бинаря). `docs/coop-net-fixes.md`.
- **Станция и хаб (`ee64f1e` + интеграция `3b86fe1`):** пауза в доковом хабе (`Esc` не выкидывает
  в космос, слой 30, блокировка хаба, соло-заморозка/сеть), API кооп-присутствия
  (`UpsertRemotePlayer`/`RemoveRemotePlayer`/`LocalPlayerPosition/Yaw/EmoteId`) с low-poly
  колобками/никами/походкой/эмоциями и подключением к `hub_presence`; ревизия табличек/вывесок
  (прижаты к стенам, иконостас развёрнут, добавлены коллизии); станция в космосе Phase 1
  (`space_sky`/реальный сид планеты в хабе, `DockedShipModel` в окне и в полёте при доке, фейд).
  `docs/station-hub-fixes.md`.
- **Полёт и HUD (`80593f6`):** звёздная пыль по угловому размеру (без длинных линий), `G`-ассист
  стыковки с 0.5 а.е. с авто-стыковкой, ретро-тормоз 6DOF, автопилот/«Каскадёр» по движущимся
  целям (относительная скорость, пересчёт оболочки на конец тика), компактный HUD (`Status` 3 строки,
  `Help` 1–2 строки); golden v8 не тронут; `docs/flight-feel-hud-fixes.md`.
- **Портальные переходы (`d8046d5`):** `UiPortalTimeline`/`UiPortalTransition`/`WarpOverlay.PlayUi`,
  переходы на всех панелях меню/сети/лобби, сходке, путеводителе, настройках и паузе; `docs/ui-transitions.md`.
- **Идеи в `ROADMAP.md`:** диковинки космоса, процедурные станции и больше комнат, «Переходы» везде,
  редактор игроков, редактор кораблей, стройка баз в космосе и на планетах, кланы, ремесло, техника,
  битвы, награды, HRTF везде и реалистичная физика звука в вакууме.
- **Проверки:** сборка 0/0; **1368 unit + 31 integration**; headless smoke меню/хаба/полёта — exit 0;
  визуальные прогоны агентами (хаб 20 ракурсов, полёт classic/frontier, переходы).

#### Профили полёта ClassicElite/Frontier6DOF, звуки кабины и сетевая передача режима — 2026-12-16

- **Профили (ROADMAP P0):** `FlightProfile` (`ClassicElite`/`Frontier6DOF`) в `ControlsSettings`
  и переключатель в `SettingsPanel` (Настройки → УПРАВЛЕНИЕ). `ClassicElite → EliteAligned`,
  `Frontier6DOF → Newtonian`; профиль применяется к новой игре (`SystemFlightView.StartLocalHost`)
  и к сетевому хосту (`NetSession.StartGame`). `RoomHost.FlightMode` валидируется и блокируется
  после старта; `StartMessage` несёт опциональный `flightMode: "newtonian"` (для Classic поле
  опущено, неизвестные значения → EliteAligned), `RoomClient` хранит `StartMessage`, `HandleStart`
  идемпотентен, `SystemFlightView.CurrentFlightMode` учитывает режим хоста/клиента.
- **Оси:** в `Frontier6DOF` стрелки и RS задают `FlightStrafeLeft/Right` и `FlightLiftUp/Down`,
  у вращения они убраны (`BindingTable.Resolve(action, settings, mode)`); `InputAction` +8 действий,
  подсказки/глифы/палитра/HUD обновлены. `InputBindings` разделяет для полётных осей
  `<action>_buttons` и `<action>_stick` (сырой стик, deadzone InputMap = 0); `Controls.FlightButton`/
  `FlightStick` + `FlightInputMath.MixAxis` применяют настройки стика в ядре, не ослабляя клавиши
  и бамперы. Тесты: `FlightControlTests`, `FlightProfileSettingsTests`.
- **Звуки кабины:** `UiCue.FuelWarning` (две нисходящие ноты, −15 dBFS), `ScannerContact`
  (FM-колокольчик 0.09 с, −21), `DockingComplete` (удар корпуса + квинта, −12) в `AudioTypes`/
  `UiSynth`; добавлены в `StartupUiCues`. Интеграция в `SystemFlightView`: `fuel-low` →
  `FuelWarning`, новый контакт в радиусе сканера 45 а.е. (битовая маска тел/станции) →
  `ScannerContact`, переход `DockedStation → true` → `DockingComplete` (первый снимок сессии
  задаёт базу без ложных сигналов). Тесты: `CockpitAudioTests`, `AudioRecipeTests`.
- **Сеть/интеграция:** `NetDirectIntegrationTests` и `NetRelayIntegrationTests` гоняют полный
  поток для обоих режимов; исправлены гонки ожиданий событий лобби/отказов/Disconnected
  (`WaitUntilAsync` вместо мгновенных `Assert.Contains`).
- **Документы:** `docs/flight-profiles-cockpit-audio.md`, обновлены `ROADMAP.md` (P0 ✅), `README.md`,
  `docs/audio-implementation.md`, статьи путеводителя (`flight-controls`, `controls-gamepad`,
  `station-hub-future`). Проверено: сборка 0/0, 1145 unit + 24 integration.

#### Переход проекта на Godot 4.7.1 + порт Anbernic H700 (muOS/PortMaster) — 2026-12-16

- **Версия движка:** `DarkSpace.csproj` → `Godot.NET.Sdk/4.7.1`, CI/Release workflow → `4.7.1`; локально
  установлен `E:\_DPT_Projects_E\__Tools\Godot_v4.7.1-stable_mono_win64` (4.7.1.stable.mono.official.a13da4feb).
  Проверено: сборка 0/0, 1122 unit + 22 integration, headless smoke (MainMenu/Hub/Flight), Movie Maker
  кадр меню на 4.7.1 — работает. Решение: если порт на H700 (4.7.1) идёт хорошо — остаёмся на 4.7.1.
- **Устройство владельца (`192.168.1.221`, SSH `root/root`):** muOS 2606.0 ANDROMEDA, `rg35xx-h`
  (Anbernic H700, 4×Cortex-A53, 1 ГБ RAM, Mali-G31, 640×480), карта `/mnt/mmc` (`/roms` → `/mnt/mmc/ports`,
  ROMs/Ports → `/mnt/mmc/ROMS/Ports`). В PortMaster стоят libs `godot_4.7.1.mono.squashfs` (бинарь
  `godot471.mono.aarch64`), `dotnet-8.0.12.squashfs`, `weston_pkg_0.2.squashfs`.
- **Запуск mono-игры:** Godot 4.7.1 mono ищет .NET-сборки в `data_DarkSpace_linuxbsd_<arch>/` рядом с
  бинарём (или в pck `res://.godot/mono/publish/<arch>`); self-contained publish (`dotnet publish -c Release
  -r linux-arm64 --self-contained true`) с `libhostfxr.so/libcoreclr.so/libhostfxr.so` и `DOTNET_ROOT`
  работает. Headless на устройстве запустился (меню загрузилось, Controls увидел геймпад, 0 ошибок).
- **Weston/Crusty:** запуск через `/tmp/weston/westonwrap.sh headless noop kiosk crusty_x11egl <godot>
  --resolution 640x480 -f --rendering-driver opengl3_es --audio-driver ALSA --main-pack game.pck`;
  OpenGL ES 3.2 Mali-G31 определяется; на 4.7.1 в главном меню всего 3–4 FPS (фронтенд muOS при этом
  ест CPU; надо оптимизировать шейдеры/меню или остановить muxfrontend). Нашёл, что `westonwrap`
  оставляет `wp_weston`/`seatd`/Xwayland и `double free` бывает при «грязном» `/tmp/weston_runtime`.
- ВАЖНО: при тесте нельзя `pkill -STOP -f muxfrontend` (убивает SSH-сессию) — останавливать процесс по PID
  `muxlaunch` (например `kill -STOP <pid>`), затем `kill -CONT <pid>`, иначе передний план muOS замирает.
  Временные файлы `zz_*` и `/mnt/mmc/ports/zz_dstest`, `/tmp/g471` убрать (проверить при следующем заходе).

#### Колесо эмоций (V) + быстрые победы/кооп-активности/A-Life/Holiday Phase 0 — 2026-12-16

- **Колесо эмоций (`docs/emote-wheel.md`):** `InputAction.EmoteWheel` (`KeyId.V` добавлен в конец enum
  для совместимости сохранённых биндов), PS1-радиальное меню `EmoteWheelPanel` (640×480, `Control.Draw`,
  анимация открытия, мышь/стрелки/WASD/цифры 1–8/D-pad/стик, подтверждение отпусканием V/Enter/A/ЛКМ,
  отмена Esc/B/ПКМ, баннер, звуки `AudioDirector`), каталог `src/Core/Emotes/EmoteWheelMath` (8 эмоций:
  Привет, Поклон, Танец, Честь, Молитва, Смех, Указать, Фейспалм). В `StationHubView.Emotes.cs` —
  процедурные позы поверх `PoseRig` в 3D-хабе; в `SystemFlightView` — колесо в полёте, блокировка
  команд/паузы на время выбора (симуляция в сети идёт), реплика `[ЭМОТА]` в `SendChat`; пауза/сводка/док
  закрывают колесо, guard 0.18 с после Esc-отмены. Тесты `EmoteCatalogTests`; ROADMAP/README обновлены.
- **Волна 1 быстрых побед (UI, R1):** рынок x1/x10/max + сортировка/прогноз, доска→рынок/компас/дедлайны,
  пауза «Завершить смену сейчас» (`AbandonRunCommand`), HUD «Каскадёра»/автонавигации, копирование кода
  комнаты; `docs/quick-wins-wave1.md`.
- **Станция (R2):** буфет «здесь или с собой» (`BarOrderCommand`, `BuffetSnapshot`, digest v8
  `e22b0449…`), предрейсовый кошелёк `GameContext.HubCredits`/перенос в `GameServer` (подключено в
  `SystemFlightView.StartLocalHost` и доковом хабе), память NPC, исповедь-diff, голосовые блипы, штамп
  клерка; `docs/quick-wins-station.md`.
- **Кооп-активности в чате (A4, `docs/chat-activities.md`):** `/games`, `/quiz` (хост; 8 вопросов
  «Катехизис Архитектора», ответы `/1`–`/4`/цифры/клавиши 1–4, таймеры, счёт), `/score`, `/dice`, `/coin`;
  ядро `src/Core/Activities/**`, UI `ChatActivityPanel/Controller` в `CrewOverlay`.
- **A-Life Phase 0 (`src/Core/ALife/**`, `docs/alife-phase0-implementation.md`):** выключенный по
  умолчанию детерминированный скелет (`LivingUniverse`, экономика/фракции/новости/LOD-клетки, тесты
  `ALife*Tests`). **Holiday Phase 0 (`src/Core/Holidays/**`):** `HolidayCalendar/HolidayResolver`,
  `newyear/autumn/horror`, инъекция даты, нейтральный `none` без изменения старых сидов.
- **Фанат Архитектора (модули, `docs/fan-companion.md`):** `src/Core/Companion/**` (марковская цепь,
  редкость 1/19 по `worldSeed+systemIndex`, 11 контекстов), `FanCompanionView`/`FanCompanionChat`/
  `FanCompanionEncounter` — готовы к интеграции в хаб/чат (ещё не подключены).
- **Мини-игры (`src/Core/Minigames/**`, `src/UI/Gameplay/Minigames/**`):** «Змейка на Archi-16», дартс,
  карточная игра 21 — `ArcadePanel` (`docs/minigames-arcade.md`).
- **Интеграция в хаб (`docs/hub-arcade-fan-integration.md`):** в буфете процедурный автомат
  `Archi16Cabinet` + точка `arcade_terminal` (`HubInteractableKind.ArcadeTerminal`) → `StationHubController._arcade`
  (`ArcadePanel`, `StationModal`), `Esc`-пауза/выход работают; `StationHubView.Begin(..., systemIndex)` +
  `StationHubView.Fan.cs` + `GameContext.FanCompanion` — редкий фанат (1/19, тайники, `npc:fan`),
  вербовка по `E`, следование 1.5 м, PS1-оверлей «Фанат» в `HubHudLayer` (y=344), состояние переживает
  переход хаб→полёт→доковый хаб; проверено headless-стендом и кадрами (0 ошибок).

#### Фикс сингл-старта со станции и паузы в хабе — 2026-12-16

- **Одиночное «Продолжить»:** после загрузки сохранения идёт через `ResolveHubPlace` + `StartHub` (3D-хаб
  станции → шлюз → сцена старта → портал → полёт) под непрозрачным порталом, а не сразу в `SystemFlightView`.
  «Новая игра» уже так делала; прямой старт «с корабля в космосе» в сингле убран (сетевой флоу не менялся).
- **Пауза в хабе станции:** `StationHubView.PauseRequested` → `MainMenu` открывает `PauseMenuPanel`
  (`OpenForStation`, слой 30): Продолжить / Настройки / Путеводитель / «В меню (отменить новую игру / выйти в
  меню)» с подтверждением / «Выход из игры»; `SetInputBlocked(true)` + `Controls.Push(InputContext.Pause)`,
  мышь отпущена; в доковом хабе поверх полёта `Esc` по-прежнему возвращает в корабль.
- `PromptFormatter.StationHint`: «Esc — пауза»; доки `docs/hub-pause-continue-fix.md`, `docs/pause-menu.md`,
  `docs/station-hub-world.md`. Проверено: сборка 0/0, 829 unit + 22 integration, headless/оконные прогоны
  newgame/continue/quit (0 ошибок); мастер-сервер не трогался.

#### Пауза, реальные планеты/космос в меню, идеи и патч 0.2.1-Alpha2 — 2026-12-15

- **Пауза (`fe90ef1`):** `PauseMenuPanel` + `InputContext.Pause` + интеграция в `SystemFlightView`:
  `Esc` на корне полёта открывает «ПАУЗА» (Продолжить / Настройки / Путеводитель / В меню / Покинуть комнату /
  Закрыть комнату и выйти / Выход из игры), выход — только через подтверждение. Соло: симуляция/таймер стоят,
  кадр заморожен; сеть: хост/клиент продолжают обмен снимками, блокируется только ввод; `Esc` в модалках/чате/
  хабе по-прежнему закрывает их первым. `SystemFlightView`: убрано «сияние» в космосе (всегда `space_sky`,
  `aurora_sky` не подставляется M-звёздам), HUD-подсказки/статус увеличены и контрастнее. Док: `docs/pause-menu.md`.
- **Планеты станции (`289dbb2`):** `ProceduralPlanetView` (сфера 96×48, шейдер по типу, атмосфера, кольца,
  вращение) + `station_planet.gdshader` для Rocky/Desert/Ice/Toxic/Radioactive/Exotic; в зале станции/сцене
  старта — шейдерные планеты, старый гранёный шар — fallback. Док: `docs/planet-visuals-improvement.md`.
- **Космос в меню/лобби (`2fa24cf`):** `MenuCosmosView` (SubViewport 640×480) строит реальную систему/планету
  из `GameContext.WorldSeed` через `ProceduralPlanetView`/игровые шейдеры/`space_sky` (всегда без авроры);
  «Другая планета» меняет систему со шторкой; сетевая панель и лобби показывают мир комнаты (`NetSession.WorldSeed`).
  Док: `docs/menu-cosmos-integration.md`, кадры `docs/screenshots/menu-cosmos-*.png`.
- **Идеи и роадмап:** `docs/activity-ideas.md` (80), `docs/events-disasters-story-ideas.md` (85),
  `docs/social-voice-meta-ideas.md` (128), `docs/alife-simulation-architecture.md`,
  `docs/alife-content-economy-ideas.md` (70), `docs/current-features-improvements-ideas.md` (90, буфет
  «здесь или с собой»), `ROADMAP.md` (волны «Живая станция» / «Живая система» / «Живой сектор», 25 быстрых
  побед, ритм удержания без FOMO, non-goals), `docs/roadmap-idea-index.md`.
- **Релиз-имена (`42de1fe`):** клиентский архив `DarkSpace-client-windows-x64.zip`, title релизов
  «client + servers»; серверы `DarkSpace-servers-win-x64.zip`.
- **Проверки:** сборка 0/0, **829 unit + 22 integration**, headless smoke, movie/ANGLE-кадры паузы (соло/сеть),
  планет станции, меню/лобби/панели сети; 0 SHADER/SCRIPT/ERROR; golden v7 не тронут.

#### Мультиплеер M1 MVP (мастер + relay + сетевой полёт/экипаж) — 2026-12-15

- **Исследования:** `docs/multiplayer-design.md`, `docs/ref-master-relay-architecture.md` (DPTDOOM2/2D),
  `docs/ref-enet-adhoc.md` (AdHoc ENet 1.3 и relay), `docs/friendslop-runs-tech.md`.
- **Серверы (`fa3b72b`, `servers/DarkSpace.Servers`, net8.0):** мастер HTTP REST (TCP **27500**:
  `/v1/rooms` create/heartbeat/delete/list/resolve, 6-символьный код, TTL 30 с, `hostToken`/`relayToken`,
  `/healthz`), TCP relay-туннель (TCP **27501**: `relay_register`/`relay_join`/`relay_peer`/`relay_from_client`/
  `relay_to_client`/`relay_broadcast`), direct-порт **27502**; `--mode all|master|relay`, `--public-host`,
  `--selftest` 137/137, `servers/test-servers.ps1` 63 проверки; скрипты `servers/allow-firewall-ports.cmd` /
  `remove-firewall-ports.cmd` / `tools/run-servers.cmd`; CI job `servers`, релизный `DarkSpace-servers-win-x64.zip`.
  Дока: `docs/multiplayer-servers.md`, `servers/README.md`.
- **Core-слой сети (`c0b577e`):** `src/Core/Network/Net/**`: TCP JSON-фрейминг (4B BE + JSON ≤1 МБ),
  `RoomHost` (listen-server: хост slot 0/PlayerId 1, клиенты slots 1–3; `NetRole` Pilot/Navigator/Quartermaster/
  Crew, `RolePolicy`, `freeAccess`, `NextRun/AbandonRun` только хост; 60 Гц `WorldSimulation`, 20 Гц снимки
  одним кодированием на всех; чат/ping/pong/disconnect/host_closed/reject; `initialMissionOfferIndex`),
  `RoomClient`, `DirectHostListener`, `RelayHostConnector`, `RelayClientConnector`, `FramedTcpConnection`.
  Дока: `docs/multiplayer-core-net.md`.
- **UI/интеграция (`f33725f`):** autoload `NetSession` (`src/UI/Net/**`, мастер по умолчанию
  **`http://play.dartpower.xyz:27500`**, override `DARKSPACE_MASTER_URL`/поле/`user://multiplayer.cfg`,
  heartbeat 10 с, `MasterApiClient`), главное меню 6-я кнопка «Сетевая игра», `MultiplayerMenuPanel`
  (имя/мастер/создать комнату/хост напрямую/код/прямой IP/список комнат), `RoomBrowserPanel`,
  `MultiplayerLobbyPanel` (код, слоты, роли, «Свободный доступ» вкл, готовность, пинг, старт хоста),
  `CrewOverlay` (экипаж/пинг/код/чат по `Y`/R3, «СВЯЗЬ ПОТЕРЯНА»/«Хост закрыл комнату»);
  `SystemFlightView` режимы Host (`RoomHost.StepFixed` + `LatestSnapshot`) и Client (20 Гц → `NetworkSnapshotTimeline`,
  буфер 120 мс + `FlightPresentationInterpolator`), все команды через `SendCommand`, `NextRun` только хост;
  новое действие `FlightChat` (Y/R3). E2E на реальных серверах (relay и direct): хост+клиент, лобби/роли/старт/
  полёт/чат/закрытие хоста — PASS; сборка 0/0, **829 unit + 22 integration**, golden v7 не тронут.
  Дока: `docs/multiplayer-ui-integration.md`. Сетевой стек готов к праздничным фишкам (см. P5.6).
- **Планы (`dac9d8b`):** `docs/inventory-survival-plan.md` (инвентарь/выживание/роверы на всех планетах,
  добыча по биомам, «Конвертор воздуха», кислородный баллон, нефть с запахом тухлых яиц),
  `docs/ref-holidays-dpt-social.md`, `ROADMAP.md` (P0.7, P5.6). Версия поднята до **0.2.1-Alpha**.

#### Свободная станция, полётные системы V2, звук, геймпады и финальная интеграция — 2026-12-15

- **Полётные системы V2 (`d308c71`):** `SetAutoNavigateCommand` (`N`) — детерминированный автопилот к
  выбранной планете/станции (суперкруиз, экономичный крейсер, торможение, обход тел/звезды, точка стоянки
  `min(40R, 0.5·LocalFrameRadius)` / `min(0.04 а.е., …)`, топливо-консервативен, отмена ручным вводом);
  `SetCascadeDriveCommand` (`J`) — гипердвигатель «Каскадёр» (зарядка 3.5 с, 3 стадии по 0.2 с, кулдаун 10 с,
  цена `0.7 + 0.05·d` массы, свип-коллизии, запреты масс-лока/дока/посадки); `FlightSpeedMode`
  Impulse/Supercruise/Cascade; ребаланс топлива (суперкруиз 0.01 массы/с, посадка 0.75, взлёт 1.25,
  заправка 3 кр./ед.); `GameServer(..., initialMissionOfferIndex)` для контракта из хаба; digest
  `darkspace-snapshot-v7`, golden `a9b15dfb14e5fa1c3eea929a6ac37e9374a2b0fd60c234e8b2bed73589a1a34e`.
  Док: `docs/flight-systems-v2.md`.
- **Свободная 3D-станция (`3fac9b2`, `d308c71`):** `src/Gameplay/Station/StationHubView.*` — 6 зон
  (зал, канцелярия, храм, буфет, шлюз «ШЛЮЗ 3», кубрик), `CharacterBody3D`-контроллер от третьего лица
  (WASD/мышь/Shift/Space/E), 9 интерактивных точек, коллайдеры, сцена старта «Утренней Звезды»;
  `src/UI/Gameplay/Hub/*` — `StationNpcCatalog` (7 NPC, диалоговые деревья, слухи), `StationDialoguePanel`,
  `StationMissionBoardPanel`, `StationHubHud`. Доки: `docs/station-hub-world.md`, `docs/station-hub-npc-ui.md`.
- **Звук и настройки (`c0bc116`):** `src/Core/Audio/**` DSP + autoload `AudioDirector` (`/root/AudioDirector`,
  9 шин, `AudioStreamWav`, пулы, дакинг, WASAPI 44100); рецепты UI/меню/портала/тихого космоса/кабины/
  двигателя; `WarpOverlay` события фаз; `SettingsPanel` 3 вкладки (Звук/Вид/Управление) и
  `SettingsStore` (`user://settings.json`). Док: `docs/audio-implementation.md`.
- **Финальная интеграция M0 (`8a0ffbc`):** «Новая игра» → `StationHubView` → диалоги/доска/контракт →
  запуск корабля → портал → полёт с активным контрактом; в доке `E` открывает хаб поверх полёта;
  `FlightSystemsOverlay` + `FlightWarpEffects` (режим скорости, автонавигация, зарядка/стадии/кулдаун
  «Каскадёра»); звук полёта (`SetState`/`SetEngineState`, плазма, события уведомлений); цена заправки
  3 кр./ед. в UI/NPC/гайде. Док: `docs/integration-m0-final.md`.
- **Единое управление и геймпады (`d78538a`):** `src/Core/Input/**` (действия, раскладки KB/Xbox/PS,
  контексты, `FlightInputMath`, `PromptFormatter`, `ControlsSettings`), autoload `Controls`
  (`src/UI/Input/**`): `InputMap` через `PhysicalKeycode` (фикс русской раскладки), стек контекстов,
  единый владелец `MouseMode`, определение устройства/глифы, вибрация, палитра команд (`View`/`Create`/`` ` ``),
  удержание 0.6 с для опасных действий; миграция меню/полёта/станции/панелей/диалогов/карты; станция `-2`
  выбирается на карте; вкладка «Управление» в настройках (слайдеры чувствительности/мёртвой зоны/инверсия/
  вибрация/подсказки/сброс + схема геймпада и таблица). Доки: `docs/controls-gamepad-plan.md`,
  `docs/controls-gamepad-implementation.md`.
- **Гайд (`e71492a` + controls):** 9 разделов, 60+ статей, обновлены управление/топливо/«Каскадёр»/
  автонавигация/станция; `ROADMAP.md` дополнен планетными поселениями (переиспользование хаба).
- **Иконка EXE (`460b962`):** `icon.ico` 16–256, `application/modify_resources=true`, `application/icon`,
  `config/windows_native_icon`; док `docs/exe-icon-fix.md`.
- **Проверки:** сборка 0/0, **780 unit + 15 integration**, headless smoke (меню/полёт/станция), movie-прогоны
  ANGLE цепочки «меню → станция → контракт → старт → портал → полёт», дока→хаб→контракт/заправка, `N`/`J`/`X`/`F`,
  синтетика клавиатуры/геймпада 62/62+26/26+12/12, звуковые дорожки непустые, 0 ошибок шейдеров/скриптов.
  Обновлены README (780+15, v7, геймпад, станция, звук) и `docs/` таблица.

#### M0 «Смена», 3D-интро станции и UI-интеграция — 2026-12-15

- **Ядро M0 (`183c561`):** `RunStatus`/`RunSnapshot`, `RunIndex`/`RunSeed`, таймер 900 с, квота 2500 кр.
  только с контрактов (старт 1000 кр.), `MissionGenerator` (3 предложения, Доставка/Разведка/Снабжение),
  `AcceptMissionCommand`/`AbandonMissionCommand`/`RefuelCommand`/`NextRunCommand`/`AbandonRunCommand`,
  `TradeCargoCapacity = 50`, `Notices` с монотонным Id, сводка для «Полётного листа»; зона разведки
  учитывает дрейф планеты, guided capture станции разворачивает нос наружу; `RunFeasibilityTests`
  подтверждает прохождение рейса автопилотом. Digest `darkspace-snapshot-v6`, golden
  `933bf2c4323c60a8fdb5e5d90517b01090416c233ce562c04ea0879a156ae45e` (v5 `413e1644…` — история).
  Док: `docs/gameplay-m0-implementation.md`, обновлён `docs/simulation-replay.md`.
- **3D-интро станции (`4a71fa8`):** `src/Gameplay/Intro/StationIntroView.*` + `IntroHudOverlay`/`IntroCrtBoard`
  + `assets/shaders/station_intro_sky.gdshader` — low-poly 3D-конкорс (окно с планетой/колесом станции,
  CRT-табло, «Приём грехов», пассажиры), 3D-«колобки» с walk-cycle (2–4 через `crewCount`), шлюз «ШЛЮЗ 3»,
  сцена старта корабля «Утренняя Звезда» с отходом по дуге; API `Begin(...)`, `Skip()`, `Cancel()`,
  `Finished`/`Cancelled`; ~11.85 с; проверено movie-прогоном 360 кадров, 0 ошибок. Док:
  `docs/station-intro-plan.md`.
- **UI M0 и связка (`74942cb`):** `MainMenu` «Новая игра» → 3D-интро → портал → полёт, Esc в интро
  возвращает меню, «Продолжить» без интро; `src/UI/Gameplay/{RunHudOverlay,MissionPanel,RunSummaryPanel,RunUiFormat}.cs`,
  `MarketPanel` под 640×480 (17 товаров, трюм 50), `ShipHud` (топливо/кредиты/трюм/заряд ПК),
  `FlightPresentationInterpolator` сохраняет M0-поля; клавиши `L` — доска контрактов (W/S, Enter, X),
  `R` — заправка, `M` — рынок; «Полётный лист» на `QuotaMet/TimeExpired/ShipDestroyed/Abandoned`,
  Enter — «Ещё рейс» (`NextRunCommand` без перезагрузки), Esc — портал в меню. Проверено: сборка 0/0,
  **647 unit + 14 integration**, headless smoke, movie-кадры меню→интро→портал→полёт, доски/рынка/заправки/сводки.
  Док: `docs/gameplay-m0-ui.md`.

#### Физика V2, реальный масштаб, коллизии/посадка и фикс дёрганья — 2026-12-14

- **Физика V2 (ядро, `cbf634a`):** `1 SU = 1 AU`, κ = 52 596 (год = 600 игровых с);
  `ScaleModelV2`/`SystemScale` — реальные радиусы/массы/плотности/`μ`/`g` (Земля 6371 км, Юпитер
  71 492 км, Солнце 0.0046505 AU, μ☉ = 4π² AU³/600²); `OrbitalMechanics` — Галлей/Ньютон ≤ 20 итераций
  с критерием невязки, без клампа 0.95, `VelocityAt`/`StateAt`; `OrbitGeneratorV2` — орбиты 0.3–40 AU;
  станция — кеплерова орбита вокруг планеты (2 км); `GravitySolver` (звезда + планеты), velocity Verlet;
  `EliteAligned` через `F/m(t)` без топлива на упоре; суперкруиз 1.0 AU/с, 4.0 AU/с² с тормозным контуром
  без спайка G; непрерывность скорости на границе локального фрейма; `CollisionSystem` (swept-сфера по
  относительному отрезку тика) + `ResolveContacts`; `LandingPhase`/`LandingSnapshot`/`TakeOffCommand`
  (Descent 8 с → Landed → TakeOff 4 с, 40R), `WorldSimulation.Landing.cs`, `PlanetTerrain`/`LandingSite`;
  digest `darkspace-snapshot-v5` (12 знаков), новый golden `413e1644d1e697bd0806968b04cbaa3daf16f7644daac5b4ede5d49c3a23471d`
  (v4 `e8b1b987…` — история). Доки: `docs/physics-v2-implementation.md`, `docs/ref-physics-formulas.md`,
  `docs/physics-fix-scale-landing.md`, обновлён `docs/simulation-replay.md`.
- **Фикс дёрганья (`732628e`):** `FlightPresentationInterpolator` + `SystemFlightView` — интерполяция
  `prev/curr` снапшотов через `alpha = accumulator / FixedDelta` (позиция/скорость/кватернион),
  тела/станция на интерполированном `SimTime` в `double`, удалён трансляционный shake камеры,
  затухание мыши и сглаживание тяги внутри тика, `MaxSimStepsPerFrame = 5`. Замеры: 0% дублей кадров
  на 30/45/60/75/120/144 fps (было 20–58%), равномерные шаги, дрожь ≤ 8.5e-10. Док:
  `docs/physics-fix-diagnostics.md`.
- **Интеграция V2 в представление (`9025a7b`):** `FlightScaleBands` — полосы O (AU) / P (км у
  планеты/станции) / L (посадка), динамические Near/Far, реальные радиусы и сиды планет, станция 2 км,
  `DirectionalLight` в P; `SystemFlightView` — `F` заход/взлёт, `G` стыковка 0.05 а.е., блокировка
  полёта в посадке, `LandingOverlay` (полноэкранные `landing_descent` → биомный `landing_*_terrain`);
  `ShipHud`/`SystemMapOverlay`/`StarSystemView` в AU/км/м/с²; сборка 0/0, **588 unit + 13 integration**,
  headless smoke, movie-кадры старта, посадки (лёд/Oceanic), взлёта, стыковки, суперкруиза.
  Док: `docs/presentation-v2-integration.md`.
- **Брендинг и README (`9649c25`):** новая иконка `icon.svg` («фрактальные врата»), `assets/branding/logo.svg`,
  переписан `README.md` (hero-лого, бейджи, один скриншот, таблицы, Mermaid, документация, планы).
- **Небо (`0115926`):** `space_sky.gdshader` — вместо ленты-«сияния» объёмные туманности (domain-warp
  fbm, пылевые складки, HII-карманы) и широкий Млечный Путь; док `docs/space-sky-nebula.md`.
- **Френдслоп-исследования:** `docs/friendslop-runs-catalog.md` (14 архетипов, стартовая тройка),
  `docs/friendslop-runs-roles-loop.md` (роли, петля сессии, срез «Десятина»), `docs/friendslop-runs-tech.md`
  (listen-server ENet, 20 Гц бинарные снапшоты, лобби, фазы 0–5).

#### Переходы «втягивание кадра в портал» (WarpOverlay autoload) — 2026-12-14

- `WarpOverlay` переведён на `assets/shaders/fractal_portal_transition.gdshader` и стал **autoload**
  (`project.godot`: `WarpOverlay="*res://src/UI/Overlays/WarpOverlay.tscn"`, слой 90, `ProcessMode=Always`):
  текущий кадр (3D + HUD или меню) затягивается воронкой в портал (`absorb 0→1`), на пике под
  непрозрачным порталом меняется сцена, затем портал раскрывает новый кадр (`absorb 1→0`).
  Захват — `hint_screen_texture` без `BackBufferCopy` (отчёт `docs/portal-transition-feasibility.md`,
  шейдер — `docs/portal-transition-shader.md`).
- API: `PlayAbsorb`, `ChangeSceneAbsorb`, `BeginAbsorb` + `SwapSceneAndRelease`/`Release`, `Play`
  (совместимость), `IsTransitioning`/`IsOpaque`; на время перехода `ColorRect` перехватывает мышь,
  сцены дополнительно проверяют `IsTransitioning`. `MainMenu` (New Game, Continue с поглощением до
  `LoadAsync`), `SystemFlightView` (Esc), `UniverseOverview`, `StarSystemView` (Esc) переведены на
  новый переход; старые per-scene инстансы `WarpOverlay` удалены.
- Проверено: сборка 0/0, 500 unit + 13 integration, headless smoke; movie-кадры перехода
  «меню → Новая игра» (меню → воронка → чистый портал → раскрытие игры с HUD), 0 ошибок шейдера/скриптов.

#### Шейдеры атмосфер, сцен, боя, ровера, существа и портала (партия 2) — 2026-12-14

- **Атмосфера и дни/ночи (порт референсов владельца, без текстур):** `atmosphere_daynight.gdshader`
  (аналитическое Рэлеевское/Ми/озоновое рассеяние, диск солнца и луны, затмение, звёзды, сумерки,
  ACES+гамма, `ground_enabled`; `time_offset` для полдня/заката/ночи), `clouds_water_daynight.gdshader`
  (кучевые облака `CloudShape` + марш 12/20/32 шагов, океан с волновыми нормалями/френелем/бликом,
  авто-цикл солнца ~78.5 с), `clouds_ocean_scene.gdshader` (облака и волнистый океан с GGX/пеной,
  Ми-ореол, `quality 1..3`), `aurora_polar_scene.gdshader` (занавеси 12/24/40 слоёв, звёзды,
  заснеженные холмы с маршем 24/40/64).
- **Сцены/прототипы:** `landing_mountain_terrain.gdshader` (каньон, пласты, зелень, облака, туман),
  `water_coast_fill.gdshader` (карта высот + залив низин, мелководье/глубина, пена, искры, `water_level`),
  `planet_battle_prototype.gdshader` (низкополигональный рельеф, вражеский октаэдр, прицеливание,
  лазеры/вспышка, HUD с псевдотекстом и CRT-вобблом, шаги 32/52/76), `rover_camera_lunar.gdshader`
  (лунный рельеф с аналитическими производными, звёзды, миникарта с целью), `underwater_creature.gdshader`
  (SDF-рыбка: тело/плавники/глаз с миганием, пузырьковая сетка, тени, каустика), `fractal_portal.gdshader`
  (туннель Менгера со светящимся орбом, совместим с `WarpOverlay`: `progress`/`intensity`/`resolution`).
- **Интеграция:** `WarpOverlay` теперь использует `fractal_portal.gdshader` вместо `warp_tunnel`
  (слой 90 под `Ps1Overlay`, параметры `quality=2`, `speed=1`, `exposure=1`); проверено вживую
  на переходе «Новая игра» из меню. Старый `warp_tunnel.gdshader` оставлен в репозитории.
- **Документы:** `docs/ref-pioneer-flight.md` — разбор полётного кода Pioneer (`refs/pioneer`, клон
  в `.gitignore`): физика, ассисты, автопилот, посадка/атмосфера, 12 идей для Dark Space; `docs/ref-*.glsl.txt`
  для авроры, портала, подводной твари и др.

#### Шейдеры планет, звёзд и террейнов (партия 1) — 2026-12-14

- **Планетные шейдеры (порт референсов владельца, без текстур):**
  `gas_giant_planet.gdshader` (доменный FBM/вихри), `gas_giant_storm.gdshader` (синус-warp полос),
  `earthlike_planet.gdshader` (океан/материки/облака/шапки), `earthlike_ocean.gdshader` (спиральные циклоны,
  шумовые нормали океана, блик/закат, второе солнце), `boiling_planet.gdshader` (кора+магма),
  `barren_planet.gdshader` (кратеры+реголит), `ice_planet.gdshader` (снег/лёд/океан/льдины).
  В `SystemFlightView.CreatePlanetMaterial` шейдер выбирается по типу: GasGiant → storm,
  Oceanic → earthlike_ocean, Jungle → earthlike_planet, Volcanic → boiling, Ice → ice,
  Rocky/Desert → barren, остальные — `planet_surface`.
- **Звёзды:** `star_plasma.gdshader` (snoise-плазма/корона, quality 1..7) и `star_chromosphere.gdshader`
  (4D-шум по сфере, хромосфера, фотонное кольцо, quality 1..3). Исправлен `star_surface.gdshader`:
  грануляция считается в пространстве объекта, а не по view-space NORMAL (звезда больше не «прилипает» к камере);
  `OmniLight3D` звезды стал её ребёнком (floating origin).
- **Космос/вода/посадки:** `black_hole.gdshader` (искривление лучей, аккреционный диск, фотонное кольцо),
  `water_ocean.gdshader` (волны getwaves, реймарч, френель, ACES), `underwater_scene.gdshader`
  (каустика, GodRays, пузырьки), `landing_descent.gdshader` (снижение 2500→2.5 за 26 с),
  `landing_barren_terrain.gdshader`, `landing_coast_terrain.gdshader`, `landing_forest_terrain.gdshader`,
  `landing_red_terrain.gdshader`, `landing_moon_terrain.gdshader`, `landing_sand_terrain.gdshader`.
- **Документы:** `docs/landing-plan.md` (NMS-подход к посадке, §0–§13), `docs/ref-*.glsl.txt` — референсы
  владельца; `docs/flight-camera-diagnosis.md`, `docs/scale-physics-plan.md`.
- **Исправление камеры:** `CameraNear` в `SystemFlightView` поднят с `0.001` до `0.01` — при `Far=40000`
  и `Near=0.001` Compatibility/ANGLE терял всю геометрию (станция/планета не рисовались). С `0.01` полёт
  снова всё отображает, ошибок `create_frustum_points` нет.
- Проверено: сборка 0/0, 500 unit + 13 integration, headless smoke; кадры полёта с новым ледяным
  шейдером и картой; каждый шейдер компилировался и снимался отдельно (тестовые сцены удалены).

#### Реалистичный масштаб + суперкруиз (вариант C, фазы S + M) — 2026-12-14

- **Геометрия (`SystemScale`, `StationGenerator`):** `InnerOrbit 200`, `OrbitRatio 1.4`,
  `MaxOrbit 9000`, `GravitySoftening 0.05`, `DockingMargin 0.01`, `StationRadius 0.006`,
  `StationDockMargin 0.008` (док станции 0.014), `StationOrbitScale 1.5`,
  `StationOrbitClearance 0.05`, `StationOrbitRadius(R)=1.5R+0.05`, скорость станции
  0.002..0.008 SU/с (`T=2πR/v`), `LocalFrameRadius(R)=max(2.5·R_орб, 8·R)`.
  Новые таблицы: звёзды O 3.0, B 2.6, A 2.2, F 1.7, G 1.4, K 1.0, M 0.6, Binary 1.6,
  NS/BH 0.05, default 1.2; планеты GasGiant 0.24, Ice 0.07, Oceanic 0.025, Jungle 0.022,
  Exotic/Toxic 0.018, Radioactive 0.016, Volcanic 0.015, Desert 0.014, Rocky 0.012,
  default 0.015; μ не менялись. Орбиты 200…8099.1 SU (jitter ≤1.08 → <9000).
- **Профиль корабля (`ShipPhysicsProfile.Default`, `GForce`):** `DryMass 50`, `FuelMass 50`,
  `Thrust 50`, `ExhaustVelocity 60`, `MaxSpeed 4.0`, `SpeedAcceleration 0.5`; вращение прежнее.
  `mdot = 50/60 = 0.8333/с`, полное горение **60 с**, `Δv = 60·ln2 = 41.58883083359672 SU/с`
  (10.4× MaxSpeed, 16.4× escape внутренней орбиты G). `GForce.StandardGravity = 1.0` (игровая g₀,
  не путать с `Astro.StandardGravity = 9.80665`), пороги Warning/Critical = 6/9 g:
  полная тяга 0.5 g, максимальный разворот на 4 SU/с — 7.2 g (жёлтая зона).
- **Лимитер подлёта (`StarSystemModel.SpeedLimitAt`):** учитывает звезду (`|p|−StarRadius`),
  планеты и станцию; тормозная формула `min(maxSpeed, √(ApproachMinSpeed² + 2·ApproachDecel·max(0,clearance)))`
  с `ApproachMinSpeed 0.02`, `ApproachDecel 0.5`; конверт 16 SU; док станции 0.008 → лимит 0.092 SU/с.
  Линейный `ApproachSpeedFactor` удалён.
- **Локальный фрейм (`WorldSimulation`, только `EliteAligned`):** планета-хозяин с
  `LocalFrameRadius = max(2.5·R_орб_станции, 8·R)`; позиция/скорость корабля считаются
  относительно планеты (`_frameBodyIndex`, `_frameOffset`), позиция в снимке — на конце тика
  (`body(SimTime+dt)+offset`), поэтому `DistanceToBody` точен; сброс в `ResetKinematics`,
  `SetCurrentSystem`, `InitializeShip`, `ApplyDock*`, `ApplyMove` (отстыковка), при переходе
  в `Newtonian` фрейма нет.
- **Суперкруиз (фаза M):** `SetSupercruiseCommand(PlayerId, Sequence, Engage)`,
  `CommandType.SetSupercruise`, `CommandCodec` (`engage`), `WorldSimulation.SupercruiseActive`,
  константы `SupercruiseMaxSpeed 200`, `SupercruiseAcceleration 40`, `SupercruiseFuelRate 0.05`.
  Включение только при `!Destroyed`, не в доке/на планете, `Fuel > 0`, не активно, в
  `EliteAligned` и вне 16-SU конверта (`SpeedLimitAt >= MaxSpeed`); выключение всегда.
  Интегрирование: throttle clamp, расход пропорционален газу, скорость вдоль носа, без
  гравитации/governor; автосброс на границе конверта (`SpeedLimitAt(next, SimTime+dt) < MaxSpeed`)
  и при `Fuel == 0` с переходом на `min(speed, MaxSpeed)` и один обычный шаг. В снимок добавлено
  поле `Supercruise`, `SnapshotDigest.FormatVersion = "darkspace-snapshot-v4"`.
- **Представление:** `SystemFlightView` — `Near 0.001`, eye `0.002`, `DustBox 8`, shard
  `0.0015×0.0015×0.35`, streak `clamp(speed·0.5, 0.1, 4)`, пыль скрыта в суперкруизе, FOV без
  kick в суперкруизе, вычитание позиций в `double`, сканер 9000 (лог-шкала `d0=50`), клавиша
  `X` (вкл/выкл суперкруиз) через `SetSupercruiseCommand`, статус «СУПЕРКРУИЗ N SU/с»,
  адаптивные дистанции, порог маркера скорости 0.05. `ShipHud` — скорость `0.00`/`0`,
  шкала 200 в суперкруизе, топливо/макс. скорость из профиля. `SystemMapOverlay` — радиус
  `0.000`, адаптивная дистанция, скорость `0.00`/`0`, строка режима «СУПЕРКРУИЗ».
  `StarSystemView` — `MinDistance 0.05`, `MaxDistance 30000`, `Near 0.01`, `Far 60000`,
  визуальный радиус планет `max(R·2.5, 0.02)`, маркер постоянного углового размера, защита
  масштаба звезды/кольца выделения.
- **Тесты:** обновлены `FlightModelTests` (смещение 0.5 SU, допуск ±0.05, Newtonian `>0.1`,
  отпускать тягу перед разворотом), `NavigationDockingTests` (контроллер с тормозной кривой
  `v=min(4,√(2·a·0.5·d))`, break `DockRadius·0.5`), `PhysicsAuditTests` (guard 6000,
  смещение станции `> StationRadius`, посадка `R+margin/2`, разгон 60 тиков),
  `SimulationReplayTests` (новый сценарий 660 тиков, `Fuel 45`, `Speed 0`,
  `Supercruise=false`, литеральный golden
  `e8b1b987e593fae67129462f08bdd52e46760ae307a3605bd2e11ed46c7844a8`; проверено вручную:
  старт (77.30597486814072, 232.3699171085504, −4.59565714754075), финал
  (73.92621905412611, 234.80777636355376, −1.7468959097322223), масса 95, Δv 38.511,
  ПК 660 тиков/заряд 660/экран `FUEL: 90% SPEED: 0`). Добавлены `ScalePhysicsTests` (19 тестов:
  профиль/Δv/сгорание, лимитер и монотонность, звезда, 7.96 с подхода, локальный фрейм
  Elite/Newtonian/станция, суперкруиз 200 за 5 с/500 SU, расход, все запреты, выключение,
  автосброс у 16 SU и при нуле топлива, replay+codec, digest v4, чувствительность hash).
  Также +2 в `SystemScaleTests`, +4 (3 класса + таблица) в `OrbitalMechanicsTests`,
  +2 round-trip в `CommandCodecTests`. Итого **500 unit + 13 integration**, сборка 0/0.
  `WorldComputerTests` не менялись и проходят (SPEED-порт теперь 0..4 в обычном полёте).
- **Проверки:** `dotnet build DarkSpace.sln` (0 предупреждений/ошибок), `dotnet test` обоих
  проектов, Godot headless smoke `--headless --path . --quit-after 120` и
  `--headless --path . res://src/Gameplay/Ship/SystemFlightView.tscn --quit-after 120` —
  без ошибок. Кроссплатформенный golden через CI ещё не перепроверялся.
- **Ограничения/долг:** станция остаётся кинематической (`TODO: [TECH]` → TECH-005);
  в `Newtonian` нет проверки относительной скорости при стыковке; `EliteAligned` использует
  `SpeedAcceleration` из профиля (не `F/m`); суперкруиз — игровая абстракция только
  `EliteAligned`; локальный фрейм не включает гравитацию планет. План —
  `docs/scale-physics-plan.md`, канонизация и golden — `docs/simulation-replay.md`.

#### Единый режим: «Новая игра» → полёт, карта как оверлей (Phase 1) — 2026-12-14

- Главное меню упрощено: `Новая игра`, `Продолжить`, `Путеводитель`, `Настройки`, `Выход`.
  Кнопки «Карта системы»/«Полёт по системе» удалены; `Новая игра` и `Продолжить` ведут напрямую
  в `SystemFlightView` (варп-переход), `UniverseOverview` больше не вызывается из меню (оставлен до «Атласа»).
- `SystemMapOverlay` (`src/Gameplay/Ship/SystemMapOverlay.cs`): 2D-оверлей живой карты системы
  (клавиша `Tab` в полёте) — реальные кеплеровы орбиты, планеты, станция, корабль с ориентацией,
  цель, панель сведений (тип/гравитация/радиус/температура/ресурсы/расстояние/топливо/заряд ПК/кредиты),
  выбор тела `↑↓`/`WASD`, назначение цели `Enter`/`T`, закрытие `Tab`/`Esc`. Данные — из
  `StarSystemModel` и `SimulationSnapshot`, без собственных часов и второго хоста.
- Подсказки в полёте обновлены (`Tab — карта`), меню и release-README тоже.
- Проверено: сборка 0/0, 473 unit + 13 integration, headless smoke; movie-capture меню (5 кнопок),
  полёта и оверлея карты (выбор и смена цели работают).

#### P0-аудит физики + отчёты по объединению режимов и геймплею — 2026-12-14

- Добавлены отчёты субагентов: `docs/physics-audit.md`, `docs/unification-plan.md`, `docs/gameplay-audit.md`.
- `WorldSimulation` P0-фиксы:
  - топливо реально ограничивает тягу в `EliteAligned` и `Newtonian` (нет топлива — нет импульса;
    ускорение масштабируется долей фактически сожжённого топлива, `Fuel >= 0`);
  - `ResetKinematics()` и обнуление `_speed`/`_gForce` при стыковке, посадке, гибели; флаги
    `DockedStation`/`DockedBodyIndex` взаимоисключающие; `InitializeShip` сбрасывает `DockedStation`;
  - состыкованный корабль следует за движущимся родителем (`_dockOffset` + `UpdateDockedPosition`),
    посадка ставит корабль на док-сферу (`DockRadius`) вместо центра планеты;
  - безопасный спавн: `StationPosition(SimTime)`, отход от планеты-хозяина, проверка зазоров до
    звезды/планет/станции (`FindSafeSpawn`/`IsSpawnSafe`);
  - `ApplyJump`: цена `MaxFuel * 0.25` обязательна, запрет из стыковки/дока и при `Destroyed`,
    валидация галактики 0..255, очистка кинематики при разрушении; торговля/покупки запрещены при `Destroyed`;
  - валидация NaN/Inf в `Move/Rotate/InitializeShip`, `ShipPhysicsProfile.Validate()` в конструкторе,
    сеттеры `FlightMode`/`FlightAssistDrag`/`AngularAssistDamping`, проверки `OrbitalMechanics`;
  - `GForce`: в `EliteAligned` центробежная составляющая считается один раз, в `Newtonian` —
    только собственная тяга (свободное падение = 0 g); пороги 12 g / 18 g под полную тягу Elite (~11.2 g).
- UI P0: кольцо станции вращается абсолютным углом от `SimTime` (без квадратичного разгона);
  убраны фальшивые бары «ЭНЕРГИЯ»/«ЩИТЫ»; лимит скорости показывается только в `EliteAligned`;
  исправлены подсказки стыковки («Shift — отход», «подойдите ближе»).
- Новый golden: `b3c26ae0f3d4ffea49caa52a47fd2618294cb6d1a20b9e48f357fd1bf1826330` (изменилась
  стартовая позиция из-за спавна от планеты-хозяина; скорость 0, топливо 34).
- Тесты: `tests/UnitTests/PhysicsAuditTests.cs` (+20 кейсов), `FlightModelTests.Elite_SpeedIsCappedAtMax`
  теперь отключает approach assist; всего **473 unit + 13 integration**.

#### Бортовой ПК «Архитектор-16», Путеводитель, релизные сборки — 2026-12-14

- **«Архитектор-16»** (`src/Core/Computers/`): детерминированная 16-битная ВМ (4096 слов RAM,
  8 регистров, 28 опкодов, фиксированные 4-словные инструкции, бюджет 1600 тактов/тик, экран
  32×12 в окне RAM `0x0E00..0x0F7F`, порты `TICK/SPEED/FUEL/DOCKED/JUMP_CHARGE/CHARGE_ENABLE/ALARM/DEBUG`,
  зарядка прыжка +1/тик до 1000). Ассемблер `Archi16Assembler` с метками и `.org/.word/.str`;
  прошивки `Archi16Programs`: «ПРП-1 Заряд», «Тест экрана», «Сторож». Шутка лора: «Intel 4004 inside».
  Спецификация — `docs/archi16.md`, 33 unit-теста (`Archi16Tests`).
- Интеграция в `WorldSimulation`: `Archi16Machine Computer`, команды `ComputerLoad/Run/Stop`
  (`CommandType`, `CommandCodec`), шаг ВМ после физики, `SimulationSnapshot.Computer`.
  `SnapshotDigest` v3 (schema + `Computer`), новый golden
  `600cd6a6de3d0814b7c0da7ccea66b824213f5da8bfa4114c4979ab876c4f945`, `WorldComputerTests`.
- **CRT-терминал** `ComputerPanel` + собственный 5×7 битмап-шрифт `Archi16Font` (16 цветов, Image 256×144
  → 512×288, nearest, скан-линии). Клавиша `C` в полёте: `1–4` прошивка, `R` пуск, `S` стоп, `C/Esc` выход.
- **Путеводитель** (`src/Core/Guide/` + `src/UI/Guide/GuidePanel.cs/.tscn`): 8 разделов, 50 статей
  (45 Article, 3 Teaser с фейковой загрузкой до 97% и «предзаказом» за 999 кр., 2 Redacted).
  Факты курированы из корпуса DATASETS «После конца света» (269 файлов, 180 132 строки), смешаны
  с лором и четвёртой стеной. Кнопка «Путеводитель» в главном меню, клавиши `H`/`F1` в меню и полёте.
  В полёте при открытии модалок сбрасывается «залипшая» тяга и чинится закрытие по Esc
  (`_ignoreEscapeUntilRelease`). 18 тестовых методов `GuideCatalogTests`.
- **Релизные сборки:** `.github/workflows/release.yml` экспортирует Windows x64 (Godot 4.7.1 .NET +
  export templates), пакует `DarkSpace-windows-x64.zip` и обновляет GitHub Release `nightly`
  (теги `v*` — версионированные релизы), плюс artifact `darkspace-windows-x64-<sha>`.
  Добавлены `export_presets.cfg`, `tools/RELEASE-README.txt`; `export_presets.cfg` больше не в `.gitignore`.
- Проверено: 453 unit + 13 integration, сборка 0/0, headless smoke, movie-capture меню/путеводителя/
  терминала в полёте.

#### Шейдеры DEMOMEME: варп, кондуит, сияние + кросс-платформенный digest — 2026-12-14

- `assets/shaders/warp_tunnel.gdshader` + `src/UI/Overlays/WarpOverlay.cs/.tscn` — процедурный
  звёздный тоннель (порт идей червоточины из `PROMPT.md` 22771–22957) со слоем 90 под `Ps1Overlay`.
  API: `Play(duration, onComplete)`, `Stop()`, `IsPlaying`, `Duration`. Подключён к переходам
  главного меню (новая игра / продолжение / карта / полёт) и выходу из полёта по Esc.
- `assets/shaders/conduit_tunnel.gdshader` + `src/UI/Overlays/ConduitBackdrop.cs/.tscn` — порт
  `conduit.hlsl` (гекс-туннель, 32 кольца, шоквейв от бита, гиперпрыжок на progress 0.505–0.665).
  API: `Speed`, `Progress`/`SetProgress`, `Beat`/`PulseBeat`, `Paused`, `SetActive`. Фон в `UniverseOverview`
  (слой -1 под затемняющим `Background`).
- `assets/shaders/aurora_sky.gdshader` — `shader_type sky`, порт aurora из `PROMPT.md` 24909–25018.
  В `SystemFlightView` выбирается у красных карликов (M) вместо `space_sky.gdshader`.
- `SnapshotDigest` v2: double округляются до 6 знаков (`MidpointRounding.AwayFromZero`, `-0.0 → 0.0`),
  чтобы Windows/Linux libm не давали разный golden. Golden обновлён на
  `80aa52ce9bf238ddf0eb44e3d7e2a4e5285109a893c1ab1d4b2cdee6ee1d698e`, тест переименован в
  `Digest_PreservesArrayOrderAndQuantizesDoubles`.
- Исправления компиляции GDShader: `mat2(...)` только из двух `vec2`-столбцов, убрана
  expression-bodied функция `ds_noise01`, `TAU` в `warp_tunnel` переименован в `WARP_TAU`.
- Проверено: 294/294 unit, шейдеры скомпилированы в gl_compatibility (movie-capture варпа, кондуита, сияния).
- 0x10c-ресёрч (оба досье): идеи для friendslop — «Архитектор-16» (детерминированная 16-битная ВМ
  с бюджетом тактов на тик, 32×12 терминал, дискеты-лут), энергобаланс/перегрев, «Протоколы обороны»
  карточками, прыжок через ЧД, кооп-головоломка «Аварийный ребут». Имена и код Mojang/0x10c не берём.

#### Шейдеры DEMOMEME: библиотека и постобработка — 2026-12-14

- Добавлена общая библиотека `assets/shaders/lib/common.gdshaderinc` (адаптация `common.hlsl`
  владельца проекта, разрешено): `ds_hash11/12/13/22/32/42`, `ds_noise1/01/3`, `ds_fbm2/3`,
  `ds_rot/rot2`, `ds_pal`, `ds_aces/tonemap/tonemap_fast`, `ds_sstep`, `ds_pulse`.
- `ps1_postprocess.gdshader`: добавлены слабые скан-линии по эффективным строкам
  (`scanline_strength = 0.03`) и виньетка (`vignette_strength = 0.16`) по мотивам `post.hlsl`.
  `Ps1Overlay` задаёт их явно.
- Проверено: сборка 0/0, movie-capture меню без ошибок шейдеров.
- Отобраны кандидаты из `\\DPT1\f$\DPT\DEMOMEME3` (свои шейдеры): `conduit.hlsl` (варп-туннель),
  `polar.hlsl` (сияние), `sea.hlsl` (океан), `satellite.hlsl` (орбитальный вид), `land.hlsl`
  (low-poly ландшафт), `relic.hlsl`, а также из `PROMPT.md`: чёрные дыры (29227–29403),
  2D-червоточина (22771–22957), кольцевой газовый гигант (16191–17284), aurora (24909–25018).

#### Улучшение главного меню — 2026-12-14

- Рендер планеты (`planet_background.gdshader`, `ApplyPlanet`) **не тронут**.
- Новые виджеты:
  - `PsxMenuTheme` — процедурная PS1-тема (Button/CheckButton/PanelContainer/Label, 1px рамки, без скруглений);
  - `PsxMenuButton` — кнопка с акцентом, курсором «▸ » при фокусе/наведении, твином яркости и disabled-состоянием;
  - `MenuTitle` — заголовок с процедурным свечением, сканлайнами и подзаголовком;
  - `MenuStatusBar` — нижняя строка: статус системы с печатной машинкой + подсказка по клавишам.
- `SettingsPanel` вынесена в отдельную сцену `SettingsPanel.tscn`: вращение планеты, звёзды,
  PS1-эффект, полноэкранный режим, «Другая планета», закрытие по Esc.
- `MainMenu.tscn` пересобран под 640×480: новые виджеты, кнопки 210×30, тема на корне, фокус на «Новая игра».
- Исправлен `Ps1Overlay`: параметры шейдера задаются явно, иначе переключатель «PS1-эффект» видел `false`.
- Обновлён скриншот `docs/screenshots/main-menu-planet.png`.
- Проверки: сборка 0/0, 294 unit + 13 integration, movie-capture меню и панели настроек без ошибок.

#### Friendslop: дизайн и план — 2026-12-14

- Четыре субагента: аудит кода, Godot-мультиплеер, публичные примеры, дизайн friendslop.
- Концепт **«DARK SPACE: ПРИХОД»**: один корабль на 2–4 игроков, 20–30-минутный рейс с
  квотой-«десятиной», финальный «Полётный лист». Роли-станции: штурвал, иконостас, энергия,
  прилавок, шлюз. Пилот видит 3D-кокпит, остальные — разрез корабля.
- Идея пользователя: игроки — круглые существа. Принято как **«колобки»** (public domain),
  не «смешарики» (чужая IP). Аксессуары читают станцию.
- Решение: **станции физические**, команда валидируется по расстоянию шарика до станции в
  детерминированном ядре, а не скрытыми «роль → permission».
- Сетевой стек: `ENetMultiplayerPeer` + `SceneMultiplayer.SendBytes()`/`PeerPacket` (не `@rpc`/
  `MultiplayerSpawner`); свой конверт с `protocolVersion/tick/ack`; снапшоты 10–20 Гц; голос —
  отдельный канал, никогда через `GameServer.Step`; хост-миграция и lockstep не делаются.
- Позже: Steam (GodotSteam 4.24 + `SteamMultiplayerPeer`) или EOSG 3.0.0 для «без портов».
- Публичные репозитории проверены: MIT/CC0 — `godot-psx-shader`, `godot-multiplayer-starter`,
  `space-shooter-3d`, `two-voip`, `GodotSynth`, `godot-3d-planet-generator`, `PlanetConstructor`
  (CC0) и др. GPL/без лицензии/NC-ND — не берём.
- План и шортлист: `docs/friendslop-plan.md`, `docs/references.md`, `ROADMAP.md` P5.5.
- Код в этом заходе не менялся: только документация.

#### PS1-стиль и порт приборных моделей — 2026-11-29

- **Арт-направление PS1**: базовое разрешение 640×480, nearest-фильтр, отключены MSAA и SSA.
- `assets/shaders/ps1_postprocess.gdshader` — пикселизация + квантование цвета + дизеринг Байера 4×4.
  Параметры: `pixel_size = 2` (320×240), `color_levels = 14`, `dither_strength = 0.35`.
- `Ps1Overlay` (autoload, `src/UI/Overlays/`) — эффект поверх всех сцен; настраивается из кода.
- Меню и HUD переверстаны под 480p: кнопки 210×30, шрифты 9–14, сканер 250×56,
  приборная панель 104 px, подсказки в две строки.
- Перенесены из `refs/godot/simplified-flightsim` (MIT, © fbcosentino) **идеи**, реализация своя:
  `ControlCurves` (deadzone/expo/кубическая тяга/сглаживание), `GForce` (тангенциальная +
  центробежная перегрузка `ω×v`), `AttitudeReadout` (крен/тангаж/курс), `PowerBudget`
  (мульти-контейнеры энергии, пропорциональный дренаж, заявки на тик).
- `GForce` добавлен в `SimulationSnapshot` и HUD (цвет по порогам 6g/9g).
- Golden hash обновлён: `fdc59111...` — изменился снимок (новое поле GForce).
- Проверки: 294 unit + 13 integration, сборка 0/0; menu и flight записаны в movie-capture без ошибок шейдеров.
- Ограничения: `PowerBudget` пока не подключён к `WorldSimulation` (топливо всё ещё считается
  напрямую); `AttitudeReadout` не выведен в HUD; порт steering/thermal/thruster layout — впереди.

#### Полёт: знаки управления, отклик и ощущение — 2026-11-29

- **Решение по GDScript**: при портировании из `refs/` разрешено оставлять GDScript для слоя
  представления (HUD, эффекты, камера, звук, `@tool`), но ядро (симуляция, физика, генерация,
  экономика, реплей) остаётся только C#. Правила и требования — `AGENT.md` §2.1 и §3.1.
- Порядок портирования зафиксирован в `AGENT.md` §3.1: лицензия → запись в `docs/references.md`
  → адаптация под наши типы → тест → запись в `MEMORY.md`; ассеты не переносим, только процедурка.
- Изучение `refs/godot/*`, `refs/Shaders0990`, `refs/ELITE1NES`, `refs/glfrontier-master`
  поручено четырём субагентам; результаты оформляются как досье «что брать / лицензия / зависимости / C# или GDScript».

- **Исправлен баг знаков**: `+pitch` опускал нос, `+roll` кренил влево, хотя контракт
  `RotateCommand` и подсказки обещают обратное. Сначала написаны падающие тесты, затем фикс.
- Вращение переведено на целевую угловую скорость с экспоненциальным откликом
  (`TurnResponsiveness`): разворот предсказуемый, без вялого разгона и выбега.
- Добавлена разная эффективность осей `PitchAuthority`/`YawAuthority`/`RollAuthority`:
  тангаж сильный, рыскание слабое (как в Classic Elite).
- `WorldSimulation.ApproachAssistEnabled`: мягкий ограничитель скорости у станций и планет
  в `EliteAligned`; в `Newtonian` не применяется. Тормозит с ускорением, а не телепортом.
- Старт перенесён к станции (нос на станцию) вместо висения у звезды; `Quaternion.FromToRotation`.
- Управление: мышь как короткий импульс угловой скорости с затуханием, аналоговая тяга
  с экспоненциальным выходом на цель, FOV-kick и микродрожь кабины.
- Stardust: детерминированный (SeedHelper вместо `RandomNumberGenerator.Randomize`), вытянутые
  искры вдоль экранной проекции скорости вместо квадратов.
- HUD: вертикальная шкала тяги (была горизонтальная), кольца сканера, высотные штрихи,
  маркер вектора скорости, отметка локального предела скорости, вынесенная подпись дистанции.
- Визуал: процедурные шейдеры `space_sky`, `star_surface`, `star_corona`, `planet_surface`,
  `planet_atmosphere`; станция собрана как Coriolis-подобный тор с доком и огнями.
- Документация источников и лицензий: `docs/references.md`.
- Проверки: 273 unit + 13 integration, сборка 0/0; headless и movie-capture прогон полёта.
- Ограничения: ощущение проверено по кадрам, не «руками» игрока; HUD ещё не переработан
  по референсам целиком; посадка/атмосферный вход не реализованы.

#### Input replay и защита тика — 2026-10-15

- Добавлены `SimulationReplay`, `ReplayCommand`, `ReplayResult`: фиксированные тики от нового seed/config,
  нулевые индексы тиков, порядок enqueue внутри тика без сортировки по Sequence.
- `SnapshotDigest` — SHA-256 канонического JSON: ordinal-порядок ключей, invariant culture,
  сохранение порядка массивов и точных double; NaN/Infinity отклоняются. Схема `darkspace-snapshot-v1`.
- Golden flight v1: сид `0x51A7`, 480 шагов по 1/60, разгон/pitch+roll/торможение/coast.
  Проверены скорость 0, топливо 34 ±1e-9 и изменившаяся позиция; hash зафиксирован в тесте и документации.
- Воспроизведение сверяется с ручным исполнением после `CommandCodec` round-trip для EliteAligned и Newtonian.
  Дополнительно проверены изменения input/seed/profile/mode, очередь, границы тиков, культура и словари.
- Исправлен баг `WorldSimulation.Advance`: NaN/+Infinity раньше принимались и отравляли состояние.
  Сначала воспроизведено двумя падающими тестовыми случаями; теперь ошибка возникает до dequeue команд.
- Локально Debug/Release: 262 unit + 13 integration, сборка 0 warnings/errors; Godot import и menu smoke без ошибок.
  Windows replay job добавлен к Linux unit suite в CI; кроссплатформенное совпадение ещё требует запуска GitHub Actions.
- **Подтверждено в CI** на ревизии `c00483e`: job `build-and-test` (ubuntu) и `replay-windows` (windows-latest)
  дали один и тот же golden hash. Это два конкретных runner'а, не все платформы.
- Ограничения: replay пока без runtime-рекордера/плеера UI; snapshot hash не включает скрытое состояние/репутацию/очередь.
  Побитовая повторяемость на всех CPU/runtime не объявляется доказанной.
- Документация: `docs/simulation-replay.md`; `docs/.gdignore` исключает скриншоты документации из игровых импортов.

#### Main-only и проектные skills — 2026-10-15

- `feature/ci-builds-project-links` объединена в `main` merge-коммитом без переписывания истории.
- Удалены 12 локальных feature-веток: перед каждой проверена достижимость её tip из `main`.
  `git ls-remote --heads origin` подтвердил, что на GitHub была только `main`; удалять удалённые ветки не потребовалось.
- Правила AGENT/README переведены на main-only: не создавать новые ветки/worktree без запроса.
- Добавлены `.opencode/skills/darkspace-godot/SKILL.md` и `darkspace-replay/SKILL.md`.
  OpenCode обнаружил оба skill, оба загружены инструментом skill в этой сессии.
- Внешние MCP/зависимости не устанавливались; глобальная конфигурация пользователя не менялась.

#### CI и документация — 2026-10-15

- README: ссылка на репозиторий, автор DartPower, Issues, CI badge; удалены дубли разделов.
- GitHub Actions: Release build, TRX-отчёты, C#-артефакт, отдельный Godot .NET headless smoke job,
  ручной запуск и таймауты. C#-артефакт не является самостоятельным экспортом игры.
- Учтён фактический путь игровой DLL в Godot SDK и предварительная C#-сборка на новом runner.
- Локально: Release build — 0 ошибок/предупреждений; 237 unit + 13 integration тестов пройдены.
  Godot 4.7.1 .NET headless smoke главного меню — без ошибок (Windows, compatibility).
  Linux job и загрузку artifacts подтвердит только запуск в GitHub Actions.

#### Добавлено
- **2026-10-09** — Создан базовый комплект документации проекта:
  - `AGENT.md` — правила работы harness/агента (стиль, архитектура, Git, тесты, запреты).
  - `MEMORY.md` — этот файл.
  - `README.md` — описание проекта, сборка, структура.
  - `PROMPT.md` — исходное ТЗ harness (продублировано без изменений).
  - `SCENARIO.md` — сюжет, лор, фракции, религия, заготовки для расширения.
- Инициализирован Git-репозиторий.

- **2026-10-09** — **Этап 1 (Фундамент)** выполнен:
  - Настроен проект Godot 4.7.1 (.NET) со сборкой C# (`project.godot`, `DarkSpace.csproj`, `icon.svg`).
  - Выделено чистое ядро в отдельную библиотеку **`DarkSpace.Core`** (`net8.0`, без зависимости от Godot).
  - Базовые структуры данных: `GalaxyData`, `StarSystemData`, `PlanetData`, `ShipData`, перечисления (`Enums.cs`).
  - Детерминированный PRNG `DeterministicRandom` (SplitMix64) и утилита смешивания сидов `SeedHelper` (FNV-1a + SplitMix64).
  - Процедурные генераторы: `GalaxyGenerator`, `StarSystemGenerator`, `PlanetGenerator`, `ShipGenerator`, `NameGenerator`, `DescriptionGenerator`.
  - Алхимическая система ресурсов: 16 элементов (`ElementCatalog`), `AlchemySystem` (коммутативные комбинации, специальные и родовые рецепты).
  - Система сохранений с бэкапами: `SaveGame` (+ схема, `Version`), `SaveManager` (атомарная запись), `SaveBackupManager` (ротация последних N), `SaveMigrations`, восстановление из бэкапа при повреждении.
  - Логирование: `Log` + `ILogSink` (в ядре) и `GodotLogSink` (в слое движка, через `GD.PrintRich`).
  - Минимальный Godot-слой: `GameSession`, стартовая сцена `BootScene` с диагностикой генерации и save/load.
  - Тесты: **71 unit-тест** и **3 интеграционных теста** — все проходят.
  - Инфраструктура: `.editorconfig`, `.gitattributes`, `.gitignore`, `LICENSE` (MIT), PR-шаблон, CI-workflow (GitHub Actions).

- **2026-10-09** — Добавлены вспомогательные скрипты для разработки по RDP:
  - `tools/open-editor.cmd` — запуск редактора с compatibility-рендером.
  - `tools/run-game.cmd` — запуск игры с compatibility-рендером.
  - `tools/build-and-test.cmd` — headless-сборка и тесты.
  - `tools/README.md`, `tools/godot-path.txt.example`.
  - Зафиксирована проблема **ENV-001** (краш Vulkan/Forward+ под RDP), см. раздел «Известные проблемы».

- **2026-10-09** — **Этап 2 (Процедурная генерация)** выполнен (ветка `feature/stage2-procgen`):
  - Расширены перечисления: `RaceArchetype`, `CityType`, `InfrastructureType`, `ItemRarity`, `ReputationLevel`, `JumpOutcome`.
  - Новые структуры данных: `RaceData`, `CityData`, `Item`.
  - **Расы:** `RaceGenerator` — 8 архетипов (люди, рептилоиды, насекомообразные, энергетические сущности, киборги, синтетики, амфибии, грибоиды); 3–6 рас на галактику без повторов.
  - **Города:** `CityGenerator` — 8 типов поселений, население, инфраструктура (космопорт, рынок, храм, бар, тюрьма и т.д.), привязка к фракции/экономике системы.
  - **Предметы:** `ItemCatalog` (24 базовых предмета во всех 6 категориях) + `ItemGenerator` (улучшения с префиксами, редкость, варианты).
  - **Экономика:** `MarketSystem` (цены покупки/продажи с учётом экономики, спроса и репутации), `CurrencySystem` (кредиты/реликвии/тёмные кристаллы, плавающий курс).
  - **Фракции:** `ReputationSystem` — уровни отношения, влияние на цены, реплики NPC с чёрным юмором по фракциям.
  - **Путешествия:** `BlackHoleTravel` — прыжок через чёрную дыру с риском уничтожения корабля.
  - Демо-сцена `BootScene` показывает контент обоих этапов (снят визуальный кадр, всё рендерится корректно).
  - Placeholder-папки структуры из ТЗ (`src/Gameplay/*`, `src/Network/*`, `src/UI/HUD|Widgets`).
  - Тесты: **134 unit** (+63) и **5 интеграционных** (+2) — все проходят; добавлен сквозной тест конвейера Этапа 2.

- **2026-10-09** — Реализовано **главное меню с процедурным фоном** в стиле SpaceEngine (ветка `feature/main-menu`):
  - `MainMenu.cs` + `MainMenu.tscn` — главное меню (Новая игра / Продолжить / Настройки / Выход).
  - Процедурный шейдер `assets/shaders/planet_background.gdshader`: аналитическая сфера с FBM-континентами, терминатором, спекуляром по воде, облаками, атмосферным ореолом, эмиссией (лава/радиация/токсины), звёздным полем и лёгкой туманностью. Полностью процедурно, без единой текстуры.
  - Каждый запуск/«Другая планета» выбирает случайную звёздную систему текущей вселенной, генерирует планету и подбирает палитру по её типу (`PlanetType`) — 10 палитр.
  - Настройки прямо в меню: вращение планеты, звёзды, «другая планета».
  - `GameContext` — статический контекст сессии между сценами; `UniverseOverview` (бывший `BootScene`) — экран обзора вселенной после «Новой игры/Продолжить».
  - `Log.AddSink` теперь идемпотентен (без дублирования приёмников при смене сцен).

- **2026-10-09** — **Фундамент симуляции и мультиплеера** (ветка `feature/net-sim-foundation`, старт Этапа 3):
  - **Детерминированная тик-симуляция** `WorldSimulation` (чистое ядро): команды → тик с фиксированным `deltaSeconds`; физика движения (тяга + сопротивление), прыжок, торговля, чат, репутация; снимки `SimulationSnapshot`. См. ADR-006.
  - **Командная модель:** `IGameCommand` + `MoveCommand`, `JumpCommand`, `BuyItemCommand`, `SellItemCommand`, `ChatCommand`. UI/клиент не мутируют мир напрямую.
  - **Сеть:** `IMessageTransport`, `LoopbackTransport`, `NetworkMessage`, `MessageCodec` (JSON), `CommandCodec` (полиморфные команды с дискриминатором). `GameServer` — авторитарный (проверка `PlayerId`, рассылка снимков), `GameClient` — отправка команд и приём снимков. См. ADR-007.
  - **Лётный тренажёр** `FlightSandbox` (Godot): в одном процессе запущены `GameServer` + `GameClient` через loopback («одиночная игра = локальный хост»). Управление WASD, покупка/продажа/прыжок, HUD из серверных снимков. Кнопка «Лётный тренажёр» в главном меню.
  - Введён `Vector2D` (чистое ядро, без Godot).
  - Тесты: **162 unit** (+28) и **9 интеграционных** (+4); интеграционные проверяют сходимость клиент↔сервер и детерминизм между инстансами сервера.

- **2026-10-09** — **3D-карта звёздной системы с орбитами** (ветка `feature/system-orbits`, продолжение Этапа 3):
  - **Орбитальная механика** (чистое ядро): `Vector3D`, `OrbitData`, `OrbitGenerator` (большие полуоси по «слотам», эксцентриситет/наклон/фазы), `OrbitalMechanics` (решение уравнения Кеплера методом Ньютона, положение и радиус в заданный момент). Третий закон Кеплера соблюдён.
  - **`StarSystemView`** (Godot, `Node3D`) — карта системы в духе SpaceEngine: звезда в центре (цвет/эмиссия по спектральному классу), планеты обращаются по реальным кеплеровым орбитам в реальном времени, орбиты нарисованы линиями, панель сведений о выбранной планете, `WorldEnvironment`.
  - Управление: вращение камеры (ЛКМ), зум (колесо), выбор планеты (клик/`[` `]`), управление временем (`+`/`−`/`0`), Esc — меню. Кнопка **«Карта системы»** в главном меню.
  - Общие процедурные визуалы `PlanetVisuals` (палитры планет и звёзд) вынесены в `src/UI/Widgets` и переиспользуются меню и 3D-картой (DRY).
  - Тесты: **172 unit** (+10) и **10 интеграционных** (+1). Орбитальный генератор детерминирован и физически корректен (радиус в границах пери/апоцентра).

- **2026-10-09** — **3D-полёт по системе: гравитация, наведение, стыковка** (ветка `feature/system-flight`):
  - `WorldSimulation` переведена на **3D**: `Vector3D` для позиции/скорости/тяги, тяга по трём осям, **сглаженная гравитация звезды** (`GravitySoftening`, без сингулярности в ядре), точка появления корабля (`ShipSpawn`).
  - Новые команды: `SetTargetCommand` (выбор планеты-цели) и `DockCommand` (стыковка в радиусе `DockRange`). `MoveCommand` расширен осью Z. Обновлены снимок (`SimTime`, `Thrust`, цель/стыковка) и `CommandCodec`.
  - Ядро: `SystemBody`, `StarSystemModel` (единая модель системы для симуляции и отрисовки).
  - **`SystemFlightView`** (Godot, `Node3D`): 3D-полёт по системе через тот же локальный хост (server+client/loopback); обращающиеся по орбитам планеты, наведение (T), стыковка (F), HUD-цели, камера «позади корабля».
  - Баланс: гравитационный параметр орбит снижен (250), чтобы **орбитальная скорость внутренних планет не превышала тягу корабля** — иначе стыковка была бы физически невозможной (поймано тестом).
  - Тесты: **184 unit** (+12) и **12 интеграционных** (+2); добавлены проверки гравитации, наведения, стыковки/расстыковки, 3D-синхронизации по сети.

- **2026-10-09** — **Физика прежде всего: реальная динамика и тесты-законы** (ветка `feature/physics`):
  - Новый модуль `src/Core/Systems/Physics`: `Astro` (круговая скорость, убегание, vis-viva, Кеплер III, удельная энергия/момент, сглаженная гравитация, ракетное уравнение Циолковского, расход массы) и `ShipPhysicsProfile` (сухая масса, топливо, тяга, v_e, бюджет Δv).
  - `WorldSimulation` переведена на **второй закон Ньютона**: a = F/m (масса = сухая + топливо, растёт по мере выгорания), смоделированное **сопротивление** заменено на опциональный «ассистент полёта» (по умолчанию 0 — чистый вакуум). Топливо расходуется по `mdot = F/v_e`. Добавлены `ShipMass`, `RemainingDeltaV`, `InitializeShip`, `FlightAssistDrag`.
  - **Единый μ**: гравитационный параметр звезды задаётся по спектральному классу в `StarSystemModel` и используется и для орбит планет (`OrbitGenerator`/`Astro.OrbitalPeriod`), и для гравитации корабля — «всё сходится».
  - `StarSystemView` переведена на `StarSystemModel` (один источник физики для вида и логики). HUD полёта/тренажёра показывает массу и остаток Δv.
  - **Тесты-законы** (`PhysicsLawsTests`, 15 тестов): круговая/убегание, vis-viva, Кеплер III, Циолковский (в т.ч. численное интегрирование vs. формула), сохранение удельной энергии (<1%) и углового момента (<0.1%) в центральном поле, устойчивость круговой орбиты (<2%), связанные/убегающие орбиты, обратные квадраты. Плюс интеграционный тест сохранения энергии сквозь сетевой слой.
  - В `AGENT.md` добавлен раздел **«Физика прежде всего»** (проверять по инвариантам, а не по скриншотам). Тесты: **199 unit** (+15) и **13 интеграционных** (+1).

- **2026-10-09** — **6-степенная модель полёта (Frontier-style)** — исправление ощущений от управления (ветка `feature/flight-model`):
  - **Ключевая ошибка, которую это чинит:** тяга была по мировым осям, а корабль «смотрел» по вектору скорости — из-за этого при попытке лететь «вперёд» корабль/«НЛО» уносило вбок. Теперь всё как в Frontier.
  - **Ориентация** корабля — кватернион (`Quaternion`, без gimbal lock) + угловая скорость. Новая команда `RotateCommand` (тангаж/рыскание/крен) задаёт **локальное** угловое ускорение.
  - **Тяга вдоль носа** (`MoveCommand` теперь forward/strafe/lift в локальной системе; `ShipAxes` right/up/forward). Скорость сохраняется (инерция) — чтобы затормозить, нужно развернуться.
  - **Стабилизаторы** (угловое демпфирование) по умолчанию; 0 — чистое ньютоновское вращение (угловой момент сохраняется). `ShipPhysicsProfile` получил вращательные параметры.
  - Вид полёта: камера **за носом** корабля (chase), маркер вектора скорости (показывает снос), HUD массы/Δv. Управление W/S — тангаж, A/D — рыскание, Q/E — крен, Shift — тяга, Ctrl — назад, Space/C — вертикаль.
  - Удалён сбивающий с толку 2D-«Лётный тренажёр» (заменён настоящим 3D-полётом). `refs/` (исходники glFrontier/Elite II) добавлены в `.gitignore`.
  - Тесты: **210 unit** (+11, `FlightModelTests`: кватернионы, тяга вдоль носа, сохранение углового момента, стабилизаторы) и **13 интеграционных**.

- **2026-10-09** — **Элитовская модель полёта (порт логики из Elite)** (ветка `feature/elite-flight`):
  - Два референса в `refs/`: `glfrontier-master` (Frontier: Elite II — рекомпиляция) и `ELITE1NES` (полностью аннотированный исходник NES Elite от Mark Moxon, с комментариями).
  - Изучены ключевые процедуры NES Elite: `MVEIT` («Move current ship»), `MVS4` (pitch/roll через малые углы + Minsky), `TACTICS` (ИИ), `PLUT` (оси видов), главный цикл. **Вывод:** в оригинале корабль движется **вдоль носа** (`(x,y,z) += nosev·speed/64`), скорость — **скаляр с максимумом**, управление — **тангаж + крен** (без yaw), ориентация — из трёх векторов с периодическим «выпрямлением», гравитация на корабль **не действует**.
  - Введён `FlightMode` и переписана физика: по умолчанию **`EliteAligned`** — скорость всегда вдоль носа, скаляр с максимумом, тангаж/крен для разворота, отсутствие дрейфа (в отличие от ньютоновской модели). `Newtonian` остаётся опцией (инерция + гравитация) и используется тестами законов.
  - `ShipPhysicsProfile` дополнен параметрами `MaxSpeed`, `SpeedAcceleration`, `TurnResponsiveness`; снимок получил `Speed`.
  - Управление полётом: W/S — тангаж, A/D — крен, Q/E — рыскание, Shift — разгон, Ctrl — торможение. Камера за носом, HUD показывает скалярную скорость.
  - Улучшен **выбор объектов на 3D-карте**: вместо попадания луча в маленькую сферу — экранная проекция с радиусом захвата, подсветка объекта под курсором, различение клика и перетаскивания камеры.
  - Тесты: **215 unit** (+5: элитовская модель — предел скорости, сохранение скорости без тяги, выравнивание скорости по носу, поворот меняет направление, латеральная тяга игнорируется) и **13 интеграционных**.
  - План: **портировать из Elite всё, что связано с космосом** (торговля, станции, сканер, бой, гиперпрыжок, процедурные имена/планеты) — см. ADR-010 и раздел идей.

- **2026-10-09** — **Реалистичный масштаб системы** (ветка `feature/system-scale`):
  - Проблема: система выглядела «плюшево» — игрушечные шарики рядом. Изучён подход Elite «A sense of scale» (процедура `PLANET`: видимый радиус = 24576 / расстояние, планета/солнце видны как диски).
  - Новый модуль `SystemScale` — единый источник размеров: радиус звезды и планет по типу/спектру, геометрический шаг орбит (`InnerOrbit × 1.5ⁿ`), μ и длина сглаживания, зазор стыковки. Звезда заметно крупнее планет; компактные объекты (нейтронная звезда, чёрная дыра) физически малы.
  - `StarSystemModel` отдаёт `StarRadius`, радиусы тел и `DockRadius` (поверхность + зазор). Стыковка — по радиусу планеты.
  - Вид полёта переведён на **floating origin**: корабль в начале координат, тела и звёздная пыль рисуются относительно него (точность рендера на дистанциях до десятков тысяч единиц). Пыль летит навстречу (−скорость), заворачиваясь по боксу.
  - Скорость корабля увеличена (MaxSpeed 220, ускорение 110) под новый масштаб; стыковка — к поверхности StarSystemModel.DockRadius.
  - Карта системы: дальние зум-дистанции (до 24 000), большие орбиты, масштаб звезды/планет из модели.
  - Тесты: **222 unit** (+7, `SystemScaleTests`: пропорции звезда/планета, орбита ≫ радиус, геометрический шаг, стыковка) и **13 интеграционных**.

- **2026-10-09** — **Станции и торговля** (ветка `feature/stations-trading`):
  - Изучен рынок Elite (`QQ23`): цена = база + экономический фактор × уровень экономики (0 — индустриальная … 7 — аграрная).
  - **Товары:** `Commodity`/`CommodityCatalog` — 17 коммодити с базовой ценой, экономическим фактором, единицей и базовым запасом (порт таблицы Elite).
  - **Рынок:** `StationMarket` — цены покупки/продажи по формуле Elite + воспроизводимая флуктуация, запас на станции (пополняется при продаже).
  - **Станции:** `StationGenerator`/`StationData` — процедурные станции (типы Кориолис/Додо/Тор/Икосаэдр/Оцеллус), обращаются вокруг планеты-хозяина; есть не во всех системах (`HasStation`). Размеры — из `SystemScale`.
  - **Симуляция:** команды `DockStationCommand` (стыковка в радиусе станции), `BuyCommodityCommand`/`SellCommodityCommand` (только при стыковке). Снимок получил `DockedStation`, `StationName`, `TradeCargo`, `Market` (котировки).
  - **UI полёта:** станция рисуется в системе; экран рынка (`MarketPanel`) — таблица товаров с ценами/запасом/трюмом. Управление: G — стыковка со станцией, M — рынок (при стыковке), B/N — купить/продать, тангаж — отход.
  - Тесты: **237 unit** (+15, `StationMarketTests` + `StationTradingTests`) и **13 интеграционных**.

- **2026-10-09** — **Кокпит Elite: вид от первого лица, звёздная пыль, сканер, прицел** (ветка `feature/elite-cockpit`):
  - Изучены процедуры NES Elite: `STARS`/`STARS1` (звёздная пыль — движется к нам пропорционально скорости, заворачивается при уходе за экран), `SCAN` (сканер: блипы объектов относительно корабля), дашборд, прицел.
  - Полёт переведён в **вид от первого лица**: камера стоит в носу корабля и смотрит вперёд (корабль не виден, как в Elite). Раньше был вид «сбоку» — отсюда и неверное ощущение.
  - **Звёздная пыль** (`MultiMesh`, ~420 частиц вокруг корабля с wrap по боксу) — главный источник ощущения скорости; при манёвре вращается вместе с видом.
  - **Кокпит-HUD** (`ShipHud`, 2D): прицел по центру, приборная панель снизу со **сканером** (блипы планет: вправо/вперёд, цель — зелёным), шкалы скорости/топлива/энергии/щитов.
  - Управление как в Elite: **W/S — тангаж, A/D — крен, Q/E — рыскание, Shift — разгон, Ctrl — торможение**.
  - Тесты: **215 unit** и **13 интеграционных** — без изменений (логика та же), но проверены сцены и рендер (первое лицо, пыль, сканер).

#### Изменено
- **2026-10-09** — Скачана и подключена официальная сборка **Godot 4.7.1 (.NET/Mono)** (`__Tools/Godot_v4.7.1-stable_mono_win64`). Стандартная Steam-сборка 4.7.1 не поддерживает C# и не используется для разработки.
- **2026-10-09** — `GodotSharp` 4.7.1 нацелен на **net8.0**, поэтому требование ТЗ (.NET 8) соблюдено. Локально установлен .NET SDK 9.0.311 (собирает `net8.0` при наличии рантайма / roll-forward).

#### Удалено
- _(пока пусто)_

---

## 2. Известные проблемы (баги, ограничения, техдолг)

> Каждый маркер `// TODO: [TECH]` в коде обязан иметь запись здесь.

| ID | Тип | Описание | Где | Приоритет | Статус |
|---|---|---|---|---|---|
| ENV-001 | Окружение | Падение редактора/игры при рендере Forward+ (Vulkan) в RDP-сессии: краш внутри драйвера NVIDIA. | Окружение (RDP + NVIDIA + OBS) | Высокий (блокирует GUI-разработку по RDP) | Обход есть |
| UI-001 | Идея (UI) | Улучшить кнопки меню: состояния/иконки/звук/анимации/раскладка. | `src/UI/Menus/MainMenu.*` | Низкий | Запланировано |
| TECH-001 | Техдолг | Динамический спрос/предложение: `demandFactor` — входной параметр, ещё не пересчитывается от событий мира. | `src/Core/Systems/Economy/MarketSystem.cs` | Средний | Открыт |
| TECH-002 | Техдолг | Процедурные 3D-меши кораблей/планет (в духе Frontier: Elite II) ещё не генерируются — только данные. | `src/Gameplay/Universe`, `src/Gameplay/Ship` | Средний | Открыт |
| TECH-003 | Техдолг | Мультиплеер: нет реального сокет-транспорта (ENet/WebSocket), нет предсказания и лаг-компенсации. | `src/Core/Network` | Средний | Открыт (Этап 4) |
| TECH-004 | Техдолг | Физика симуляции переведена на 3D (тяга/гравитация/стыковка); нет столкновений, посадки на поверхность и топливной экономики полёта. | `src/Core/Simulation/WorldSimulation.cs` | Средний | Открыт (Этап 3) |
| TECH-005 | Техдолг | Станция обращается вокруг планеты кинематически (`T = 2πR/v`, скорость 0.002..0.008 SU/с), а не по Кеплеру от μ планеты; в будущем — `μ_host = v²·R_орб` или гравитация планеты. | `src/Core/Generation/StationGenerator.cs` | Низкий | Открыт |
| UI-002 | Техдолг | VSync настраивается дважды: `display.vsync` (секция «ЭКРАН») и `visualEffects.vsyncEnabled` (панель «Графика и эффекты»); выигрывает последняя применённая панель. Нужен один выключатель в модели. | `src/Core/UI/DisplaySettings.cs`, `src/Core/UI/VisualEffectsSettings.cs`, `src/UI/Video/VisualEffectsApplier.cs` | Низкий | Открыт |
| TECH-006 | Техдолг | `StationIntroView` (линейное 3D-интро с подсказкой «пропустить») вне основного потока: остаётся автономной демонстрацией/«Прологом». План вытеснения: перенести зал/шлюз/старт как необязательный пролог-эпизод в доковый хаб (те же узлы, без отдельной сцены и перехвата ввода), затем удалить `StationIntroView.tscn` и совместимый с меню API. | `src/Gameplay/Intro/**`, `src/UI/Menus/MainMenu.cs` | Низкий | Открыт |

### ENV-001 — Краш Forward+ (Vulkan) под RDP

**Симптом:** Godot 4.7.1 (.NET) падает при запуске редактора/игры с дефолтным рендером
Forward+ (Vulkan). В журнале Windows — `Application Error`, faulting module `nvcuda64.dll`
(драйвер NVIDIA), код `0xc0000005` (access violation). Остаются crash-дампы в
`%LOCALAPPDATA%\CrashDumps`.

**Диагностика (2026-10-09):**
- Рабочая сессия — **RDP**: `qwinsta` показывает `rdp-tcp#0`, активная сессия ID 1;
  локальная консоль (сессия 2) отключена. Используется виртуальный
  «Microsoft Remote Display Adapter».
- Стек краша: `vulkan-1.dll` → `nvoglv64.dll` (NVIDIA) → `graphics-hook64.dll` → `nvcuda64.dll` → 💥.
- Воспроизведение: Forward+ → краш (`-1073741819` = `0xC0000005`); **gl_compatibility
  (OpenGL→ANGLE→D3D11) → успех (exit 0)**; редактор с `--rendering-method gl_compatibility`
  стабильно живёт.
- Дополнительный фактор: в системе **глобально прописан хук OBS** как Vulkan-слой —
  `HKLM\SOFTWARE\Khronos\Vulkan\ImplicitLayers` → `C:\ProgramData\obs-studio-hook\obs-vulkan64.json`
  (layer `VK_LAYER_OBS_HOOK`, DLL `graphics-hook64.dll`). Грузится во все Vulkan-приложения
  даже без запущенного OBS. Присутствует в стеке краша.

**Первопричина:** комбинация *Vulkan-NVIDIA + RDP*. RDP подсовывает виртуальный дисплей, и
Vulkan-путь драйвера NVIDIA не работает; глобальный хук OBS усугубляет. **Логика игры ни при чём**
(ядро и тесты проходят, headless-запуск стабилен).

**Обход (применён):** запускать редактор/игру с `--rendering-method gl_compatibility`.
Скрипты: `tools/open-editor.cmd`, `tools/run-game.cmd` (см. `tools/README.md`).

**Варианты полного устранения (требуют прав администратора/настройки окружения):**
1. Убрать глобальный OBS-Vulkan-слой (`obs-vulkan64.json` из `ImplicitLayers`) или отключить
   Game Capture в OBS.
2. Обновить/переустановить драйвер NVIDIA.
3. Включить GPU-ускорение для RDP (Group Policy: «Use hardware graphics adapters for all
   Remote Desktop Services sessions»).
4. Не использовать GUI-редактор по RDP (разработка headless + локальный запуск редактора).

**Побочный симптом RDP:** WASAPI не инициализируется (нет аудиоустройства в сессии),
Godot падает на dummy-драйвер звука — не критично.

---

## 3. Принятые архитектурные решения (ADR-lite)

> Каждая запись: **Решение**, **Почему**, **Альтернативы**, **Последствия**.

### ADR-001: Godot 4.4+ (.NET) + C# 12 / .NET 8
- **Решение:** движок Godot 4.4+ с поддержкой .NET, основной язык C# (GDScript — только по необходимости).
- **Почему:** бесплатный движок с открытым кодом, первоклассная поддержка C#, быстрый прототипинг 3D и UI.
- **Альтернативы:** Unity (тяжелее, лицензирование), Unreal (оверкилл для скоуп-проекта), собственный движок (слишком долго).
- **Последствия:** зависим от версии .NET, поддерживаемой текущей сборкой Godot .NET.

### ADR-002: Разделение «чистое ядро» и «слой движка»
- **Решение:** вся игровая логика (генерация, экономика, алхимия, сохранения) живёт в чистом C# без зависимости от `Node`/`Vector3`.
- **Почему:** тестируемость без движка, детерминизм, переносимость, возможность headless-сервера.
- **Альтернативы:** писать всё сразу на `Node` (быстрее старт, но неподъёмное тестирование).
- **Последствия:** нужны DTO/мапперы на границе ядро↔движок; дисциплина обязательна.

### ADR-003: Детерминированный PRNG вместо `System.Random`
- **Решение:** собственный детерминированный генератор (`SplitMix64`/`Xoshiro`) для всех процедурных систем.
- **Почему:** воспроизводимость по сиду независимо от рантайма, .NET-версии и порядка вызовов; основа для мультиплеера и тестов.
- **Альтернативы:** `System.Random` (не гарантирует стабильность между версиями), `RandomNumberGenerator` (крипто, не нужен).
- **Последствия:** нужно самим реализовать и покрыть тестами; нельзя «дёшево» использовать `System.Random` в ленивых местах.

### ADR-004: 256 галактик с 8-битным индексом
- **Решение:** каждая галактика имеет уникальный 8-битный индекс (0–255), генерация — от (worldSeed, galaxyIndex).
- **Почему:** фиксированный масштаб вселенной, простые адреса/сохранения/синхронизация, галактика #256 (Odyalutai) как «пасхалка».
- **Последствия:** номер галактики — часть ключа генерации; миграция сидов должна это учитывать.

### ADR-005: Формат сохранений с обязательным `version`
- **Решение:** сохранения содержат поле `version`; сериализация — JSON (человекочитаемый) с возможностью бинарного режима.
- **Почему:** миграция старых сохранений, отладка, отказоустойчивость.
- **Последствия:** при каждом изменении схемы — миграция вверх + тест на совместимость.

### ADR-006: Детерминированная тик-симуляция и командная модель
- **Решение:** геймплейное состояние мира живёт в `WorldSimulation` (чистое ядро). UI/клиент **не мутируют** мир напрямую, а отправляют `IGameCommand` (Move/Jump/Buy/Sell/Chat). Мир применяет команды в порядке поступления, затем выполняет шаг физики на фиксированный `deltaSeconds`.
- **Почему:** (1) единый источник истины для одиночной игры и кооператива; (2) детерминизм — одинаковый сид + одинаковые команды дают одинаковый результат; (3) закладывает авторитарную серверную модель и, в перспективе, клиентское предсказание.
- **Альтернативы:** мутировать состояние прямо в сценах Godot (быстро, но несовместимо с нетворком и тяжело тестируется).
- **Последствия:** вся новая геймплейная логика должна проходить через команды; фиксированный шаг тика у всех участников.

### ADR-007: Абстракция транспорта и авторитарный сервер
- **Решение:** сеть строится на интерфейсе `IMessageTransport` и JSON-сообщениях (`NetworkMessage` + `CommandCodec`/`MessageCodec`). `GameServer` — авторитарен (проверяет `PlayerId`, применяет команды, рассылает снимки). В ядре есть `LoopbackTransport` для тестов и режима «одиночная игра = локальный хост». Реальный сокет-транспорт (ENet/WebSocket) подключается позже в слое движка.
- **Почему:** разработка и тестирование нетворка без сокетов; единый код для кооператива и сингла; позже меняется только реализация транспорта.
- **Альтернативы:** сразу привязаться к `ENetMultiplayerPeer` (быстрее, но непроверяемо в unit-тестах и связывает ядро с Godot).
- **Последствия:** сериализация через JSON (на Этапе 4 можно заменить на сжатый бинарный формат без смены архитектуры). Предсказание/лаг-компенсация — TODO.

### ADR-008: 3D-пространство системы и аркадная гравитация

- **Решение:** игровое пространство системы — трёхмерное (`Vector3D`). Корабль движется под действием тяги (по трём осям) и **сглаженной** гравитации звезды; планеты обращаются по кеплеровым орбитам, стыковка — в радиусе `DockRange`. Орбитальная модель (`StarSystemModel`, `OrbitalMechanics`) переиспользуется и симуляцией, и отрисовкой (единый источник данных).
- **Почему:** нужно для 3D-карты и полёта (SpaceEngine-стиль); сглаживание убирает сингулярность в ядре; общий модуль исключает рассинхрон вида и логики.
- **Грабли (зафиксировано тестом):** если орбитальная скорость внутренних планет превышает максимальную скорость корабля, стыковка физически невозможна. Поэтому гравитационный параметр орбит подобран ниже тяговых возможностей корабля.
- **Последствия:** столкновения, посадка на поверхность и топливная экономика полёта — TODO (TECH-004).

### ADR-009: 6-степенная модель полёта в духе Frontier
- **Решение:** корабль описывается положением, ориентацией (кватернион) и угловой скоростью. Тяга прикладывается **вдоль носа** в локальной системе (`ShipAxes`: right/up/forward); органы управления (`RotateCommand`) задают **локальное** угловое ускорение (тангаж/рыскание/крен). По умолчанию работают стабилизаторы (угловое демпфирование); при 0 — чистое ньютоновское вращение с сохранением углового момента. Скорость сохраняется (инерция): торможение — разворотом и обратной тягой.
- **Почему:** именно так устроен полёт в Frontier: Elite II (см. `refs/glfrontier`). Прежняя модель (тяга по мировым осям + «нос по вектору скорости») давала абсурдные ощущения. Кватернионы исключают gimbal lock.
- **Альтернативы:** углы Эйлера (проще, но gimbal lock и нестабильная интеграция), аркадная модель «нос всегда по скорости» (не Frontier).
- **Последствия:** управление требует навыка (инерция вращения). Вид — камера за носом + маркер вектора скорости. `refs/` (сторонние исходники) — в `.gitignore`, используется только как референс.

### ADR-010: Порт космической логики из Elite (референсы) и модель полёта
- **Решение:** эталоном игрового «ощущения» космоса считаем Elite (BBC/NES) и Frontier: Elite II. Логику полёта портируем **из аннотированного исходника NES Elite** (`refs/ELITE1NES`): корабль летит вдоль носа, скорость — скаляр с максимумом, управление — тангаж/крен (без yaw), ориентация — базис векторов с периодической нормализацией, без гравитации на корабль. В проекте это `FlightMode.EliteAligned` (режим по умолчанию); `FlightMode.Newtonian` — «физический» режим для тестов законов и особых случаев.
- **Почему:** прежняя ньютоновская модель «тяга + дрейф» ощущалась плохо и не соответствовала духу жанра. Элитовская модель проста, предсказуема и привычна.
- **Альтернативы:** оставить только Ньютон (реалистично, но неудобно для аркады); гибриды.
- **Последствия:** `refs/` — только референс (не коммитится, чужие лицензии). В дальнейшем из Elite портируем торговлю/станции/сканер/бой/гиперпрыжок (см. раздел идей). Ньютоновская физика сохранена и покрыта тестами.

### ADR-011: Масштаб системы — «A sense of scale» и floating origin
- **Решение:** размеры тел и расстояния задаются в одном модуле `SystemScale` (радиусы звезды/планет, геометрический шаг орбит, μ, сглаживание, зазор стыковки). Перспективное соотношение сохраняется (видимый размер ∝ радиус / расстояние), но масштаб подобран для игры (условные единицы), а не в километрах. На больших дистанциях рендер работает по **floating origin**: корабль-камера стоит в начале координат, а тела/пыль рисуются относительно него.
- **Почему:** реальные пропорции делают планеты невидимыми, а «игрушечные» шарики рядом — неправдоподобными. Подход Elite (видимый радиус = k / расстояние; крупная звезда, мелкие далёкие планеты) даёт ощущение настоящей системы. Floating origin убирает дрожание/потерю точности float на больших координатах.
- **Альтернативы:** абсолютные координаты (ошибки точности), «сплющенные» игрушечные системы (неправдоподобно).
- **Последствия:** порядок величин — звезда ~20–46 SU, планеты ~1.4–8 SU, орбиты 80…9000 SU. Компактные объекты (нейтронные звёзды, чёрные дыры) малы — правило «звезда больше планеты» для них не действует (это физически верно и закреплено тестом).

### ADR-012: Рынок станции по формуле Elite
- **Решение:** торговля опирается на таблицу товаров Elite (`QQ23`) и формулу цены `цена = max(1, база + экономический_фактор × уровень_экономики)` + воспроизводимая флуктуация по сиду. Уровень экономики сопоставляется с типами экономики проекта (0 — индустриальная … 7 — аграрная). Станция обращается вокруг планеты; стыковка открывает рынок; запас товара меняется при сделках.
- **Почему:** это проверенная и «правильно ощущающаяся» экономика из Elite; даёт естественные торговые маршруты (купи дешевле в производящей системе — продай дороже).
- **Последствия:** товары отделены от предметов (`Item`); рынок — часть детерминированного состояния мира (по сиду системы). Уровень экономики влияет и на запасы.

---

## 4. Заметки о дизайне (не реализовано, но важно)
- **Процедурный звук:** генерация музыки/эффектов из паттернов по сиду (WebAudio-подобный синтез на стороне Godot `AudioStreamGenerator`).
- **Процедурные шейдеры:** планеты, звёзды, туманности, чёрные дыры — на `ShaderMaterial` + шум `FastNoiseLite`.
- **Чёрный юмор как система:** генератор описаний/реплик с шаблонами и «тоном» (сарказм, цинизм, бюрократия, религия, жадность), зависящим от фракции/контекста.
- **Алхимия:** 12–16 базовых элементов → комбинаторика; имена вида «Гидро-Железо», «Экто-Плазма»; опасные/абсурдные рецепты. *(Реализовано в Этапе 1–2.)*
- **Экзотика:** нейтронные звёзды, чёрные дыры с «прыжком» в другую галактику, двойные системы. *(Прыжок реализован в Этапе 2.)*
- **Кооп («френдслоп»):** общий/личный прогресс (деньги, репутация, ресурсы) — настраиваемо на старте сессии. *(Фундамент: авторитарная тик-симуляция + командная модель реализованы; реальный сокет-транспорт и предсказание — Этап 4.)*
- **Закрытая галактика #256 (Odyalutai)** — доступ через порталы/чит-коды; не входит в обычный поток навигации.
- **Динамическая экономика:** спрос/предложение меняются от событий; сейчас `demandFactor` — входной параметр `MarketSystem`, автопересчёт событий — TODO.
- **Процедурные 3D-модели кораблей и планет** — генерация мешей в духе Frontier: Elite II (полигоны низкой детализации).

### Идеи (не реализовано)
- **[Планеты] Процедурные текстуры как в меню.** Раскрасить планеты в 3D теми же палитрами/шейдером, что и процедурный фон главного меню (`planet_background.gdshader`): континенты (FBM), океаны, облака, атмосферный ореол, эмиссия. Сейчас планеты в 3D — однотонные сферы. Отмечено пользователем 2026-10-09.
- **[Геймплей] Посадка на планеты в духе No Man's Sky.** Вход в атмосферу, полёт над поверхностью, подъём/спуск, высадка на процедурный ландшафт. Отмечено пользователем 2026-10-09.
- **[Тех] Детерминизм — непреложно.** Все процедурные системы (планеты, текстуры, ландшафт, экономика) обязаны воспроизводиться по сиду (никакого `System.Random`). Подтверждено пользователем 2026-10-09.
- **[UI] Улучшить кнопки меню.** Дизайн/поведение кнопок главного меню (состояния, иконки, звук, анимации, размеры, расположение). Отмечено пользователем 2026-10-09.
- **[UI] Карта системы — доработки.** Аккуратный захват объекта мышью (уже улучшен: экранный радиус + подсветка), вращение/зум по инерции, луны и станции, орбитальные «хвосты», переход в полёт к выбранной планете одним кликом. Отмечено пользователем 2026-10-09.
- **[Мир] Портировать из Elite всё космическое** (`refs/ELITE1NES`, `refs/glfrontier`): экономика станций и торговля, стыковка со станцией, 3D-сканер, бой и оружие, гиперпрыжок/«witchspace», процедурные имена и описания планет, корабли и их блюпринты. См. ADR-010.
- **[Философия] «Физика прежде всего».** Проверять качество игры не по скриншотам, а по математическим инвариантам: законы сохранения (энергия, импульс, угловой момент), Кеплер, vis-viva, ракетное уравнение Циолковского. Если модель повторяет законы нашей вселенной — она «идеальна», и это можно доказать тестами. См. раздел «Физика прежде всего» в `AGENT.md`.

- **[UI] SpaceEngine-подобное меню и экран системы (3D).** Сейчас фон меню — процедурная планета, нарисованная в 2D-шейдере (псевдо-3D). На будущее: полноценная **вращающаяся 3D-планета** в `SubViewport` с реальной геометрией (сфера + шумовая нормаль/дисплейс), кольцами, работающим светом звезды, атмосферным рассеянием и вращением камеры по орбите. Плюс — **экран звёздной системы** с настоящими орбитами планет (как в SpaceEngine): планеты вращаются вокруг звезды в реальном времени, можно выбирать и приближать объекты. Кандидаты: процедурные меши через `ArrayMesh`/`SurfaceTool`, шейдеры `assets/shaders/*`, камера орбитального обзора. Отмечено пользователем как желаемое направление.
- **[UI] Музыка/эмбиент меню** — процедурный дроун-эмбиент через `AudioStreamGenerator` (по сиду планеты: разные типы — разные тембры).
- **[Мир] Реальные орбитальные механики** систем и планет (Кеплеровы орбиты, периоды, взаимные затмения) — основа для 3D-экрана системы и полётов. *(Орбиты и 3D-карта системы реализованы; затмения и сезоны — TODO.)*

---

## 5. Ссылки на внешние ресурсы

### Godot
- Официальная документация: https://docs.godotengine.org/
- Godot + C# (GDScript vs C#): https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/
- `FastNoiseLite`: https://docs.godotengine.org/en/stable/classes/class_fastnoiselite.html
- `ENetMultiplayerPeer` / high-level multiplayer: https://docs.godotengine.org/en/stable/tutorials/networking/high_level_multiplayer.html

### Процедурная генерация
- Red Blob Games — procedural generation / noise / maps: https://www.redblobgames.com/
- Sebastian Lague — galaxy/procedural генерация (референс логики): https://github.com/SebLague
- «Elite» / galaxy generation references (Frontier: Elite II): https://en.wikipedia.org/wiki/Frontier:_Elite_II

### Вдохновение
- 0x10c (Notch) — концепты кораблей и программирования.
- Frontier: Elite II — процедурная галактика и полёты.
- No Man's Sky — процедурная генерация планет.

### Инструменты/библиотеки (кандидаты)
- Klotho — детерминированный нетворкинг для Godot .NET: https://github.com/klotho-net
- Monke-Net — клиент-серверный авторитарный аддон.
- EasySave / Saveable — сохранения с бэкапами.
- FastNoiseLite (встроен), PGodot (кандидат для шума).

---

## 6. Журнал решений и сессий

- **2026-10-09** — Старт проекта. Прочитано `PROMPT.md`, развёрнут комплект документации, подготовлена структура репозитория. Пилот на связи. 🚀
- **2026-10-09** — Реализован Этап 1 (фундамент). Все тесты зелёные.
- **2026-10-09** — Разобран краш редактора: причина — окружение (RDP + Vulkan + NVIDIA + глобальный хук OBS), не код. Заведена проблема ENV-001, добавлены RDP-лаунчеры.
- **2026-10-09** — Реализован Этап 2 (процедурная генерация): расы, города, предметы, экономика, валюта, репутация, прыжки через чёрные дыры. Все тесты зелёные (134 unit + 5 integration).
- **2026-10-09** — Реализовано главное меню с процедурным фоном (планета в стиле SpaceEngine). В `MEMORY.md` занесена идея полноценного 3D-экрана системы с орбитами.
- **2026-10-09** — Заложен фундамент симуляции и мультиплеера (детерминированная тик-модель, командная шина, авторитарный сервер, loopback-транспорт) и лётный тренажёр. Начало Этапа 3.
- **2026-10-09** — Реализована 3D-карта звёздной системы с реальными кеплеровыми орбитами (`StarSystemView`), орбитальная механика в ядре, общие `PlanetVisuals`.
- **2026-10-09** — Симуляция переведена на 3D: гравитация звезды, наведение на планеты, стыковка; добавлен 3D-полёт по системе (`SystemFlightView`) через локальный хост.
- **2026-10-09** — Физика переведена на реальные законы (Ньютон, Кеплер, Циолковский) с единым μ; добавлен модуль `Physics` и тесты-инварианты (энергия, момент, Кеплер, Δv). Введён принцип «Физика прежде всего».
- **2026-10-09** — Добавлен референс `refs/ELITE1NES` (аннотированный исходник NES Elite). Полёт переведён на элитовскую модель (`FlightMode.EliteAligned`) — скорость вдоль носа, тангаж/крен. Улучшен выбор объектов на карте системы.
- **2026-10-09** — Полёт переведён в **вид от первого лица** с звёздной пылью, прицелом и сканером на дашборде (`ShipHud`) — по образцу кокпита Elite.
- **2026-10-09** — Масштаб системы приведён к реалистичному («A sense of scale»): `SystemScale` (звезда ≫ планеты, геометрические орбиты), floating origin в рендере, стыковка по радиусу планеты.
- **2026-10-09** — Добавлены станции и торговля (порт рынка Elite `QQ23`): процедурные станции, стыковка, экран рынка с ценами/запасом. Записаны идеи: текстуры планет, посадка в духе NMS.
