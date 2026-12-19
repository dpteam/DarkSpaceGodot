# Документация Dark Space

Индекс документации проекта. README — короткий вход; здесь — подробности по механикам, разработке и исследованиям.
Актуальная версия — **0.3.0**; полный план — [`../ROADMAP.md`](../ROADMAP.md), история решений — [`../MEMORY.md`](../MEMORY.md), правила разработки — [`../AGENT.md`](../AGENT.md).

## Ключевые документы

| Документ | О чём |
|---|---|
| [`../README.md`](../README.md) | Короткий обзор, скачивание, быстрый старт, управление, структура |
| [`features-overview.md`](features-overview.md) | Подробный обзор механик, волн, шейдеров и PS1-стиля |
| [`controls.md`](controls.md) | Полная шпаргалка управления: клавиатура, геймпад, тач |
| [`development.md`](development.md) | Сборка, тесты, CI, серверы, релизы и вклад |
| [`architecture.md`](architecture.md) | Ядро, слои, поток данных, PS1-рендер |
| [`versioning.md`](versioning.md) | SemVer 2.0.0, теги, схемы снимка/сейва/протокола, чек-лист релиза |
| [`simulation-replay.md`](simulation-replay.md) | Input replay, канонический snapshot digest и golden-регрессия |
| [`shader-presets.md`](shader-presets.md) | Serious-пресеты материалов → Godot: 18 id, blend/cull/depth, uniform'ы, LowSpec-лимиты, как добавить пресет |
| [`multiplayer-servers.md`](multiplayer-servers.md) | Мастер, relay, порты и протокол |
| [`guide-update-2026-12.md`](guide-update-2026-12.md) | Внутриигровой путеводитель: 9 разделов, 70 статей |
| [`../tools/README.md`](../tools/README.md) | Скрипты разработки и путь к Godot |
| [`../servers/README.md`](../servers/README.md) | Запуск и настройка мастер-сервера и relay |
| [`references.md`](references.md) | Источники, лицензии и что именно заимствуется |

## Каталог документов

| Документ | Статус | О чём |
|---|---|---|
| [`ROADMAP.md`](../ROADMAP.md) | план | приоритеты переделки и критерии качества |
| [`MEMORY.md`](../MEMORY.md) | память | changelog, принятые решения, известные проблемы, ссылки |
| [`AGENT.md`](../AGENT.md) | правила | стиль кода, архитектура, Git, тесты, запреты, Definition of Done |
| [`SCENARIO.md`](../SCENARIO.md) | лор | сюжет, фракции, «Вселенское Православие», заготовки |
| [`PROMPT.md`](../PROMPT.md) | ТЗ | исходное техническое задание |
| [`simulation-replay.md`](simulation-replay.md) | реализовано | input replay, канонический snapshot digest и golden-регрессия |
| [`archi16.md`](archi16.md) | реализовано | спецификация «Архитектора-16»: ISA, порты, прошивки, команды |
| [`physics-v2-implementation.md`](physics-v2-implementation.md) | реализовано | физика V2: AU-масштаб, Кеплер/гравитация, swept-коллизии, посадка, digest v5 |
| [`presentation-v2-integration.md`](presentation-v2-integration.md) | реализовано | полосы масштаба O/P/L, HUD/карта в AU/км, оверлей посадки |
| [`gameplay-m0-implementation.md`](gameplay-m0-implementation.md) | реализовано | ядро M0 «Смена»: контракты, квота/таймер, трюм, заправка, уведомления, сводка |
| [`gameplay-m0-ui.md`](gameplay-m0-ui.md) | реализовано | UI «Смены»: доска, HUD, уведомления, «Полётный лист», связка с 3D-интро |
| [`station-intro-plan.md`](station-intro-plan.md) | реализовано | 3D-интро станции: зал, «колобки», шлюз, старт корабля; API и таймлайн |
| [`seamless-station-start.md`](seamless-station-start.md) | реализовано | Бесшовный старт смены: док станции и 3D-хаб в одной сцене, без интро-карточки и шторки |
| [`ref-physics-formulas.md`](ref-physics-formulas.md) | референс | формулы с Википедии/NASA, золотая таблица, аудит физики |
| [`physics-fix-diagnostics.md`](physics-fix-diagnostics.md) | диагностика | причины дёрганья полёта и план фикса интерполяции/ввода |
| [`physics-fix-scale-landing.md`](physics-fix-scale-landing.md) | исследование | реальные масштабы, орбиты, коллизии и посадка (дизайн V2) |
| [`scale-physics-plan.md`](scale-physics-plan.md) | история | предыдущий вариант C масштаба (заменён физикой V2) |
| [`physics-audit.md`](physics-audit.md) | аудит | аудит физики полёта и космической симуляции |
| [`unification-plan.md`](unification-plan.md) | план | объединение режимов в единую сессию (Phase 1 уже в игре) |
| [`gameplay-audit.md`](gameplay-audit.md) | аудит и план | почему игра ощущается демо и MVP «Смена» на 10–20 минут |
| [`landing-plan.md`](landing-plan.md) | исследование | посадка на планеты в духе No Man's Sky: фазы, высоты, HUD, снимок |
| [`friendslop-plan.md`](friendslop-plan.md) | концепт | кооп «Приход»: 2–4 колобка, один корабль, квота-«десятина» |
| [`friendslop-runs-catalog.md`](friendslop-runs-catalog.md) | исследование | 14 архетипов кооп-забегов, стартовая тройка, матрица приоритетов |
| [`friendslop-runs-roles-loop.md`](friendslop-runs-roles-loop.md) | исследование | роли экипажа, петля сессии, вертикальный срез «Десятина» |
| [`friendslop-runs-tech.md`](friendslop-runs-tech.md) | исследование | listen-server ENet, снапшоты, лобби, дорожная карта сети |
| [`space-sky-nebula.md`](space-sky-nebula.md) | реализовано | новая туманность и Млечный Путь в `space_sky.gdshader` |
| [`portal-transition-feasibility.md`](portal-transition-feasibility.md) | исследование | захват кадра для портала: `hint_screen_texture`, ANGLE, замеры |
| [`portal-transition-shader.md`](portal-transition-shader.md) | реализовано | шейдер перехода-поглощения `fractal_portal_transition.gdshader` |
| [`flight-camera-diagnosis.md`](flight-camera-diagnosis.md) | диагностика | разбор камеры, шейдеров и `star_surface` в полёте |
| [`cosmos-study-generation.md`](cosmos-study-generation.md) | исследование | процедурная генерация космоса: октодеревья, шум, миры |
| [`cosmos-study-physics.md`](cosmos-study-physics.md) | исследование | физика космоса: от Кеплера и N-body до ОТО |
| [`cosmos-study-rendering.md`](cosmos-study-rendering.md) | исследование | SpaceEngine-подобный рендеринг в Godot 4.7.1 / Compatibility |
| [`cosmos-study-seeds-climate.md`](cosmos-study-seeds-climate.md) | исследование | сиды, климат, биомы и орбитальная модель |
| [`cosmos-study-voxel-planets.md`](cosmos-study-voxel-planets.md) | исследование | воксельные планеты, «Uber noise» и cube-sphere |
| [`cosmos-study-life.md`](cosmos-study-life.md) | исследование | процедурная жизнь: L-системы, суперформула, мутации |
| [`flight-model-dynamics.md`](flight-model-dynamics.md) | исследование | 6DOF твёрдое тело, Flight Assist, масса, ENG, буст |
| [`flight-model-gameplay-ui.md`](flight-model-gameplay-ui.md) | исследование | полётная модель: игровые системы, HUD 640×480, интеграция |
| [`audio-architecture.md`](audio-architecture.md) | исследование | аудио-движок: `AudioStreamWav`/`AudioStreamGenerator`, шины, `AudioDirector` |
| [`audio-soundscape.md`](audio-soundscape.md) | исследование | процедурный саунд-дизайн: эстетика, рецепты синтеза, сведение |
| [`audio-integration.md`](audio-integration.md) | исследование | карта звуковых событий, настройки громкости, этапы внедрения |
| [`audio-implementation.md`](audio-implementation.md) | реализовано | DSP-движок, `AudioDirector`, рецепты, меню настроек звука, драйвер WASAPI |
| [`flight-systems-v2.md`](flight-systems-v2.md) | реализовано | автонавигация `N`, «Каскадёр» `J`, режимы скорости, ребаланс топлива, API снимка v7 |
| [`flight-profiles-cockpit-audio.md`](flight-profiles-cockpit-audio.md) | реализовано | профили `ClassicElite`/`Frontier6DOF`, раздельные оси кнопок/стика, сетевой `flightMode`, звуки кабины (топливо/сканер/стыковка) |
| [`flight-feel-hud-fixes.md`](flight-feel-hud-fixes.md) | реализовано | линии пыли, G-ассист стыковки, ретро-тормоз 6DOF, автопилот/«Каскадёр» по движущимся целям, компактный HUD |
| [`coop-ping-markers.md`](coop-ping-markers.md) | реализовано | кооп-пинги `P`: колесо 6 типов, host-authoritative `ping_marker`, оверлей маркеров |
| [`coop-net-fixes.md`](coop-net-fixes.md) | реализовано | вход по коду (ЙЦУКЕН), роли/свободный доступ, сглаживание дока, транспорт `hub_presence` |
| [`station-hub-fixes.md`](station-hub-fixes.md) | реализовано | пауза в доковом хабе, кооп-аватары, таблички/коллизии, станция в космосе Phase 1 |
| [`alife-phase1-station.md`](alife-phase1-station.md) | реализовано | A-Life Phase 1 «Живая станция»: CRT-новости, настроение, слухи, «Пока вас не было» |
| [`inventory-phase0.md`](inventory-phase0.md) | Phase 0 | детерминированное ядро инвентаря/выживания: предметы, слоты/вес, биомы, подарки, крафт, JSON |
| [`universe-map-ui.md`](universe-map-ui.md) | Phase 1 UI | многоуровневая карта мироздания: зум/слои/поиск/маршруты/отказы, вход из карты системы (`Tab`) |
| [`universe-map-ux-phase1.md`](universe-map-ux-phase1.md) | Phase 1 UX | карта мироздания: плавный зум/пан, поиск/фильтры (13), закладки, маршрут до 8 точек, легенда/справка, мини-обзор/компас, мышь/клавиатура/геймпад/тач, эпичный фон |
| [`attractors-phase1.md`](attractors-phase1.md) | Phase 1 | слой «Аттракторы»: 256 инвертированных галактик −1…−256, 14 типов аномалий, гейт Архитектора, спидран-рекорды, креатив-хаос, опциональные ачивки вне платины, бесшовные якоря/LOD |
| [`mega-stations-phase1.md`](mega-stations-phase1.md) | Phase 1 | мега-станции: 3–12+ палуб, 30–120+ комнат, гарантированные службы, тайны/секреты, валидатор связности, стриминг/бесшовные якоря, карта станции |
| [`mega-stations-phase1.5.md`](mega-stations-phase1.5.md) | Phase 1.5 | стартовая/текущая станция всегда `Grand`/`Megastructure`: данные плана в карточке хаба, карта станции по `M`/паду, LowSpec-бюджеты, бесшовные якоря |
| [`npc-sleep-wake-phase1.md`](npc-sleep-wake-phase1.md) | Phase 1 | сон/усталость NPC, пробуждение (взаимодействие/микрофон/шум), недовольство/извинения, микрофон-детектор + fallback, бесшовный LOD |
| [`npc-races-population-phase1.md`](npc-races-population-phase1.md) | Phase 1 | расовое население станций/городов/поселений: доли/диаспоры/анклавы/визитёры, процедурные NPC (внешность/язык/голос/роль/реплики), стриминг/LOD, UI-ростер |
| [`map-navigation-visited-phase1.md`](map-navigation-visited-phase1.md) | Phase 1 | «ЛЕТЕТЬ СЮДА»/«КРЕАТИВ: К ЦЕЛИ» с карты, маршрут/шаги/ETA/отказы, навигационный сеанс и маркер в полёте, автометки посещённых мест/«вернуться сюда» |
| [`missions-expansion-phase1.md`](missions-expansion-phase1.md) | Phase 1 | 20 типов заданий/активностей, сюжетные главы «Эхо Архитектора», личные поручения NPC/жителей, журнал/трекер/ветвления/награды, JSON |
| [`save-rituals.md`](save-rituals.md) | Phase 1 | Храм/«Тихий угол»/терминал/койка, крестик vs «Атеист», «Спонтанный» сейв (Архитектор спас) |
| [`save-slots.md`](save-slots.md) | реализовано | ручные слоты, автосейвы с ротацией, `F5`/`F9`, меню сохранения/загрузки, политика отказов |
| [`wanted-ui.md`](wanted-ui.md) | Phase 1 UI | уровни розыска в HUD, отказ в стыковке при 3+, панель причин и сброса, `SaveGame.Wanted` |
| [`contract-deadlines.md`](contract-deadlines.md) | исправлено | реалистичные сроки контрактов (300–660 с), единый формат дедлайна, предупреждения/тосты |
| [`surface-camera-and-sneak.md`](surface-camera-and-sneak.md) | реализовано | вид 1-е/3-е лицо, процедурные шаги/пыль/дыхание, красться и шум |
| [`secret-cosmetics.md`](secret-cosmetics.md) | Phase 1 | 12 секретных предметов внешности, детерминированная раскладка по миру, раздел «НАХОДКИ» |
| [`surface-hazards.md`](surface-hazards.md) | Phase 1 | жара/лава, холод, токсины и радиация реально действуют; дозиметр, защита, HUD-тревоги |
| [`settlements-surface.md`](settlements-surface.md) | Phase 1 | руины и поселения на площадке: биомные префабы, low-poly, осмотр/журнал, реплики местных |
| [`sky-events-phase0.md`](sky-events-phase0.md) | Phase 0 | 17 типов событий неба на планете (звездопады, пролёты, сияния, бури), HUD/журнал |
| [`expedition-inventory.md`](expedition-inventory.md) | Phase 1 | вылазка и инвентарь `I`: рюкзак/трюм/фабрикатор, быстрые слоты, скафандр, сбор узлов, продажа, digest v9 и сейв v2 |
| [`space-curiosities.md`](space-curiosities.md) | Phase 0 | «Диковинки космоса»: 14 аномальных объектов, 8 типов аномальных планет, генератор, журнал открытий |
| [`weekly-gathering.md`](weekly-gathering.md) | реализовано | «Сходка недели», локальная доска почёта, «Печать признания» в «Полётном листе» |
| [`ui-transitions.md`](ui-transitions.md) | реализовано | портальные переходы в меню, сетевых панелях/лобби и паузе |
| [`photo-mode.md`](photo-mode.md) | реализовано | фото-режим `F9`: камера/зум/фильтры/сетка, скриншоты в `user://screenshots/` |
| [`menu-quick-wins.md`](menu-quick-wins.md) | реализовано | «Что нового»/версия, пресеты громкости, диагностика, честное «Продолжить», глифы |
| [`audio-hrtf.md`](audio-hrtf.md) | реализовано | HRTF-спатиализатор, `AcousticEnvironment`, реалистичный вакуумный микс (корпус/радио/борт) |
| [`event-director-phase0.md`](event-director-phase0.md) | Phase 0 | «Чернильница»/`EventDirector`: 8 карт, колода, кулдауны, выборы, JSON |
| [`rare-contract-wrappers.md`](rare-contract-wrappers.md) | реализовано | редкие контракты-обёртки: тостер, торт, товарищ по грузу |
| [`combat-phase0.md`](combat-phase0.md) | Phase 0 | боевые подсистемы: energy banks, тепло, щиты по дугам, оружие/ракеты/ECM, JSON |
| [`rover-phase0.md`](rover-phase0.md) | Phase 0 | ровер: движение по `PlanetTerrain`, батарея, груз, апгрейды, бур, JSON |
| [`alife-phase2a.md`](alife-phase2a.md) | Phase 2a | `TrafficLedger`, `NewsQueue` с задержкой, `WorldDirector`, `DeficitSignal`, JSON |
| [`multiplayer-arcade.md`](multiplayer-arcade.md) | реализовано | мультиплеерные столы в буфете: «Змейка»/«Дартс»/«Очко 21», столы 2–4 + наблюдатели, реванш, `arcade_*` |
| [`curiosities-integration.md`](curiosities-integration.md) | реализовано | «Диковинки космоса» в полёте/карте/сканере (`Z`), маркеры/фильтры/журнал открытий |
| [`karaoke-hub-audio.md`](karaoke-hub-audio.md) | реализовано | караоке «Хиты смены» в буфете, процедурный луп/отклики, шаги и двери хаба |
| [`ship-interior.md`](ship-interior.md) | Phase 1 | ходьба внутри корабля (`K`): 6 отсеков, терминалы/койка/шлюз, полёт продолжается |
| [`player-editor.md`](player-editor.md) | реализовано | редактор игрока с 3D-превью и орбитальной камерой, косметика/пресеты/JSON |
| [`shipyard-phase0.md`](shipyard-phase0.md) | Phase 0 | редактор кораблей: модули/корпуса/палитры, сборка/ТТХ (Δv/масса/трюм), JSON |
| [`stationgen-phase0.md`](stationgen-phase0.md) | Phase 0 | процедурные станции: 9 типов, 21 комната, BSP-планировки/валидатор, JSON |
| [`rewards-phase0.md`](rewards-phase0.md) | Phase 0 | 43 достижения/титула/рамки, прогресс, доска почёта, JSON |
| [`encounters-phase0.md`](encounters-phase0.md) | Phase 0 | 9 типов встреч/сигналов (призрак, SOS, караван, патруль…), выборы/исходы, JSON |
| [`factions-phase0.md`](factions-phase0.md) | Phase 0 | 6 фракций, репутация/ранги/отношения, товарные ниши, политсобытия, JSON |
| [`disasters-phase0.md`](disasters-phase0.md) | Phase 0 | бедствия «Течь»: реактор/тепло, разгерметизация, гравитация, пожар, метеориты, радиация |
| [`bases-phase0.md`](bases-phase0.md) | Phase 0 | стройка баз в космосе/на планетах: площадки, 30 модулей, энергия, добыча/крафт, JSON |
| [`clans-phase0.md`](clans-phase0.md) | Phase 0 | кланы: тег/эмблема, роли, приглашения, казна, цели, улучшения, чат/сходки/войны, JSON |
| [`landing-surface-phase1.md`](landing-surface-phase1.md) | Phase 1 | явная посадка 8 с с отменой/стадиями, выход `E`, 3D-прогулка по поверхности, вход, взлёт 4 с |
| [`seamless-world-architecture.md`](seamless-world-architecture.md) | архитектура | план единого бесшовного мира (WorldRoot, якоря, floating origin, LOD/стриминг, миграция) |
| [`seamless-world-phase0.md`](seamless-world-phase0.md) | Phase 0 | ядро Seamless: иерархия якорей, floating origin, LOD/террейн-LOD, очередь/бюджеты, профили качества |
| [`seamless-render-prototype.md`](seamless-render-prototype.md) | прототип | единая 3D-сцена системы: орбита → атмосфера → поверхность → взлёт без смен сцен, LOD/качество |
| [`atmosphere-transition-phase0.md`](atmosphere-transition-phase0.md) | Phase 0 | непрерывная атмосфера/вход/нагрев, magma burn-up, газовые гиганты, траектория/второй круг |
| [`exotic-physics-phase0.md`](exotic-physics-phase0.md) | Phase 0 | физика ЧД/пульсаров/магнетаров/газовых гигантов/активных звёзд, приливы/радиация/диск/лучи |
| [`seamless-flight-phase1a.md`](seamless-flight-phase1a.md) | Phase 1A | якоря/floating origin/LOD/стриминг/качество в `SystemFlightView` (`SeamlessFlightRig`, `SeamlessQualityBinding`) |
| [`text-chat.md`](text-chat.md) | Phase 1 | текстовый чат: каналы, история/прокрутка, команды, «Вестник» в сингле, ЛС и цензура в сети |
| [`achievements.md`](achievements.md) | Phase 1 | достижения: экран/вкладки/скрытые/титулы, тосты, триггеры событий, `user://achievements.json` |
| [`combat-pets-phase0.md`](combat-pets-phase0.md) | Phase 0 | «БОЕВЫЕ ПИТОМЦЫ»: Decoy Cat/Ducky Dino/Croco Vile и др., AI следования/боя/характера, коллекция, JSON |
| [`storm-clouds-surface.md`](storm-clouds-surface.md) | Phase 1 | грозовые объёмные облака и молнии на поверхности: купол-марш, разряды/ветви, гром, HUD-тревоги |
| [`storm-clouds-orbital.md`](storm-clouds-orbital.md) | Phase 1 | облака на сфере по химии атмосферы, циклоны, тени облаков, молнии на ночной стороне, тиры Low/Spec…Ultra |
| [`versioning.md`](versioning.md) | процесс | SemVer 2.0, единый `GameVersion`, схемы снимка/сейва/протокола, чек-лист релиза |
| [`professions-cooking-phase0.md`](professions-cooking-phase0.md) | Phase 0 | профессии (13), прогрессия/сброс, кукинг (шедевр/норма/срань), порча/консервы/рынок/достижения |
| [`romance-phase0.md`](romance-phase0.md) | Phase 0 | романтика NPC/игроков: стадии/совместимость, действия/подарки/свидания/письма/квесты, ревность/разрыв, кооп-согласие и приватность |
| [`horror-races-phase0.md`](horror-races-phase0.md) | Phase 0 | хоррор-расы (10), редкость/биомы/ночь, эскалация встреч, плен/побег/выкуп, страх, контрмеры/награды |
| [`tribal-gifts-phase0.md`](tribal-gifts-phase0.md) | Phase 0 | подарки племенам/поселениям и ответные дары: категории/уместность, уровни развития, очередь/выдача/забывание, редкие ожерелья/фрукты/поделки, JSON |
| [`flora-oases-phase0.md`](flora-oases-phase0.md) | Phase 0 | леса/флора по биомам и атмосфере, гипердеревья и гигантская фауна гиперземель, оазисы на дюнах (купола и редкие природные), LOD-бюджеты, JSON |
| [`flight-quality.md`](flight-quality.md) | реализовано | пресеты качества в основном полёте: RenderScale/FPS/тени/звёзды/пыль/сферы/текстуры/маяки + горячее переключение |
| [`quality-consumers.md`](quality-consumers.md) | реализовано | пресеты качества → рендер прототипа единой сцены (`QualityRenderPlan`, `SeamlessSystemView`) |
| [`cosmic-lighting-render.md`](cosmic-lighting-render.md) | Phase 1 | космическое освещение в полёте/поверхности: цвет/энергия звёзд, бинарные пары, терминатор/ночь, ambient, LowSpec-тиры |
| [`cosmic-lighting-phase0.md`](cosmic-lighting-phase0.md) | Phase 0 | космическое освещение: звёзды O..M/ЧД/бинарные, затмения, отражённый свет, атмосфера/сумерки, JSON |
| [`planets-extra-phase0.md`](planets-extra-phase0.md) | Phase 0 | планеты-сироты (50/50 лут), руины по биомам, поселения и реакции местных, JSON |
| [`universe-map-phase0.md`](universe-map-phase0.md) | Phase 0 | многоуровневая карта Вселенная→…→Системы, LOD/сектора, JumpTech (частичный обман/Взлом физики), маршруты |
| [`law-npc-phase0.md`](law-npc-phase0.md) | Phase 0 | уровни розыска 0–6, сброс/тюрьма, отношения рас/авторитет, характеры/политика NPC, JSON |
| [`shipyard-wallet.md`](shipyard-wallet.md) | Phase 2 | общий кошелёк верфи с кредитами игры, гараж/активный корабль в сейв-слотах, отказы/баланс в панели |
| [`shipyard-ui.md`](shipyard-ui.md) | Phase 1 | верфь/гараж: 3D-панель, покупка процедурных кораблей, сборка/ремонт/продажа, терминал в хабе |
| [`string-physics-phase0.md`](string-physics-phase0.md) | Phase 0 | кодекс 18 теорий (струны/М-теория/браны/Калаби–Яу/E₈/суперсимметрия), дерево 25 узлов, лаборатории, эффекты/риски |
| [`markov-reasoning-phase0.md`](markov-reasoning-phase0.md) | Phase 0 | MarkovReasoning: корпуса/цепи 1–3, мысли NPC, разговоры/планировщик, SpeechBubble LOD и proximity HRTF-аудио |
| [`math-core-phase0.md`](math-core-phase0.md) | Phase 0 | детерминированное ядро: константы/коэффициенты/сиды/паттерны, головоломки и «ключи Архитектора», JSON |
| [`galactic-wonders-phase0.md`](galactic-wonders-phase0.md) | Phase 0 | редкие объекты: двойные MM/GG/OO/MG/MO/GO, протопланетный диск, центр галактики, червоточины; 21 категория планет Spore-стиля |
| [`secret-systems-phase0.md`](secret-systems-phase0.md) | Phase 0 | секретные «Солнечная система» и «Рай» Архитектора: каталог тел/лута/наград, условия входа/одноразовость, адреса/слухи |
| [`cheat-commands-phase0.md`](cheat-commands-phase0.md) | Phase 0 | 43 Spore-подобные команды (адаптированы): парсер/алиасы/типы/диапазоны, роли/подтверждения/аудит, без выполнения |
| [`sectant-empire-phase0.md`](sectant-empire-phase0.md) | Phase 0 | Сектанты (Гроксы): эскалация/−70/−100, уничтожение/союз, пираты-остатки, 15 значков и ранги до «Высшего существа», артефакты/радар, пряность |
| [`npc-interaction-phase0.md`](npc-interaction-phase0.md) | Phase 0 | взаимодействие с NPC: чат-интенты RU/EN, эффекты, команды с правами, тон/громкость, жесты и культурная матрица |
| [`alien-media-phase0.md`](alien-media-phase0.md) | Phase 0 | инопланетные СМИ: 16 архетипов изданий, новости из A-Life событий, координаты всех уровней, версии/слухи/фильтры |
| [`micro-interactions-ideas.md`](micro-interactions-ideas.md) | идеи | 295 микро-взаимодействий по 25 системам, 12 кросс-цепочек, топ-20 и 50 быстрых побед |
| [`ads-adblock-phase0.md`](ads-adblock-phase0.md) | дизайн | инопланетная реклама/вывески (11 носителей), процедурные бренды/переводчик, «АдБлок» у Сектантов (L1–L3, невидимая коллизия), `/upgrade`, фазы и тест-план |
| [`small-wonders-ideas.md`](small-wonders-ideas.md) | идеи | 169 маленьких чудес по 21 системе, 20 микрособытий «а что если», 12 кросс-цепочек, топ-25 и 40 быстрых побед |
| [`unique-mechanics-ideas.md`](unique-mechanics-ideas.md) | идеи | 144 необычные механики по 11 разделам, 14 кросс-цепочек, топ-20, 41 быстрая победа и 15 предложений в ROADMAP |
| [`horror-fear-bricks-phase0.md`](horror-fear-bricks-phase0.md) | Phase 0 | страх/паника и «кирпичи» с физикой: триггеры, стадии, спаун-спеки, лимиты/кулдауны, реплики, JSON schema 1 |
| [`danger-button-cooldown.md`](danger-button-cooldown.md) | реализовано | удержание опасных кнопок 10 с (сброс ачивок) / 3 с (перезапись/загрузка сохранения, опасные подтверждения паузы); отпустил — отмена |
| [`character-creation-phase1.md`](character-creation-phase1.md) | Phase 1 | меню старта: создание персонажа (13 профессий, ник, режим Дефолт/Креатив, сложность-заглушка), интеграция в `MainMenu`/`GameContext`, JSON |
| [`usability-phase1.md`](usability-phase1.md) | Phase 1 | юзабилити и онбординг: «Что дальше?» в хабе и полёте, профили помощи (`F3`), бег-переключатель «Новичка», F2-панель, `onboarding.json` |
| [`hud-layout-consolidation.md`](hud-layout-consolidation.md) | Phase 1 | единые safe-зоны HUD 640×480, непересекающиеся полосы, один главный промпт, подавление в модалках |
| [`diary-phase1.md`](diary-phase1.md) | Phase 1 | дневник пилота: ручные заметки, автособытия, поиск/фильтры/группировки, тона и экспорт, миграции JSON, панель |
| [`ideas-wave2-phase1.md`](ideas-wave2-phase1.md) | Phase 1 | волна идей issue #3/ROADMAP: 3D-хаб, питомцы, 1/3 лицо, чат, лут косметики, последствия неба, микро-взаимодействия, чудеса, уникальные механики, ровер, базы, СМИ, фото, тач |
| [`bugfix-wave3.md`](bugfix-wave3.md) | исправления | CI/release, fullscreen/stretch, выход в меню 2 с, усы/борода, питомцы-магазин, минимальный HUD, настройки эффектов, автопилот, Креатив, стартовые планеты, двухъярусный хаб |
| [`display-scale-modes.md`](display-scale-modes.md) | реализовано | режимы экрана «Вписать/Растянуть/Пиксель-перфект/Вручную» + ось растяжения, миграция схемы v2, полосы/масштаб без Godot |
| [`bugfix-wave4.md`](bugfix-wave4.md) | исправления | 20 веток: CI/zip, `F1`-тоггл, торможение у планет, Archi-16, глифы Аттракторов, звёзды, гиперпрыжок, ачивка ЧД, креатив, 88 достижений/6 категорий, доска буфета, журнал заданий, валюты, лаборатории, дневник, ранги, чит-коды, тач, СМИ, фото вне полёта |
| [`bugfix-wave5.md`](bugfix-wave5.md) | исправления | 13 веток: HUD (полёт/хаб/пауза) и настройки HUD, дневник, док/отстыковка, карты системы и мироздания, вёрстка путеводителя, Stretch/Pixel Perfect и сохранение окна, бесшовная посадка и бесшовный старт в доке |
| [`shader-presets-wave6.md`](shader-presets-wave6.md) | реализовано | 9 веток: 18 Serious-пресетов, Base/Add/Detail/MultiLayer/Specular/Reflection/LavaDisplace/Translucent, интеграция в хаб и полёт, QA-доки |
| [`replication-state-sync.md`](replication-state-sync.md) | план | дельта-репликация сущностей: поля/диапазоны, full/delta-пакеты, digest, шаги и интерполяция, forwarding, формат и фазы R0–R3 |
| [`replication-core.md`](replication-core.md) | реализовано | чистое ядро репликации: поля/клампы, VLQ/fixed codec, digest, full/delta, StepStream-интерполяция, Forwarding, группы элементов |
| [`liquid-flow-3d.md`](liquid-flow-3d.md) | план | перенос 2D FlowingLiquidAgent в 3D: формулы, вода/лава/кислота, dirty set и бюджет, стриминг чанков, снимки/сеть |
| [`animation-core.md`](animation-core.md) | реализовано | детерминированное ядро анимаций: кадры/правила/переходы, JSON schema 1, server/client драйвер, события для репликации |
| [`text-utils.md`](text-utils.md) | реализовано | StringList/StringMap-утилиты: Python-срезы, case-insensitive карта, стабильный FNV-1a хэш |
| [`prototype-mapping.md`](prototype-mapping.md) | аудит | карта переноса модулей DarkSpaceCpp: что адаптируем, откладываем или отклоняем |
| [`hashing-crc32.md`](hashing-crc32.md) | реализовано | детерминированный CRC-32 slicing-by-8: инкрементально, UTF-8, известные векторы, hex |
| [`text-cache.md`](text-cache.md) | реализовано | кэш строк чисел 0..255 и stack-строк, инвариантная культура, без GC на попадании |
| [`user-text-moderation.md`](user-text-moderation.md) | реализовано | пользовательский текст с verified/censored, флаги сериализации, интерфейс модерации |
| [`achievement-platform-bridge.md`](achievement-platform-bridge.md) | реализовано | платформенный мост достижений: стабильный маппинг id→бит, маска, очередь 10 заявок |
| [`save-start-mode.md`](save-start-mode.md) | реализовано | сохранение режима старта (креатив/песочница) в сейве и восстановление в «Продолжить» |
| [`liquid-check-buffer.md`](liquid-check-buffer.md) | реализовано | checkingLiquid-буфер 3D: кулдаун 64 тика, dedupe, бюджет, переполнение drop-oldest |
| [`issue-3-status.md`](issue-3-status.md) | аудит | статусы 15 пунктов issue #3: сделано/частично/не сделано, приоритеты и файлы |
| [`music-player.md`](music-player.md) | реализовано | процедурный музыкальный проигрыватель: 4 трека, панель в настройках, кроссфейд, авто-режим |
| [`audio-sound-profiles.md`](audio-sound-profiles.md) | реализовано | профили звука и секретный режим «всё TTS-буквами» |
| [`quest-deadlines.md`](quest-deadlines.md) | реализовано | единая политика сроков заданий: масштаб, клампы, форматирование, HUD/журнал |
| [`xna-prototype-mapping.md`](xna-prototype-mapping.md) | аудит | карта переноса модулей DarkSpaceXna: адаптируем/откладываем/отклоняем |
| [`liquid3d-core.md`](liquid3d-core.md) | реализовано | детерминированное 3D-ядро жидкости: уровни/давление, dirty set, бюджет, block interactions |
| [`bugfix-wave7.md`](bugfix-wave7.md) | исправления | 31 ветка: баг-хант 16 подсистем, освещение хаба/полёта, stretch, HUD, Issue #3 и переносы прототипов |
| [`hub-as-built-scheme.md`](hub-as-built-scheme.md) | реализовано | реальная схема хаба: 42 зоны/42 проёма/28 комнат, маршрут и «ВЫ» по геометрии, проход капсулой |
| [`sky-activities.md`](sky-activities.md) | реализовано | активности неба: кулдауны, антиспам-анонсер, визуальные каналы и low-poly объекты в полёте |
| [`bugfix-wave8.md`](bugfix-wave8.md) | реализовано | Issue #3: бесшовный хаб, 1/3 лицо корабля, активности на планете/в полёте |
| [`station-population-density.md`](station-population-density.md) | реализовано | ~200× жителей станции: плотность, LOD-агрегаты, бюджеты, слоты до 65 535 |
| [`station-navigation.md`](station-navigation.md) | реализовано | навигация по станции: маршруты/поиск/лифт/waypoint/карта палуб |
| [`alife-phase3-wars.md`](alife-phase3-wars.md) | реализовано | опциональные войны A-Life: фронты/блокады/захват/беженцы/заказы/новости |
| [`cosmic-events-alife-layer.md`](cosmic-events-alife-layer.md) | реализовано | космические события A-Life с задержкой света и новостями |
| [`travel-capability-phase1.md`](travel-capability-phase1.md) | реализовано | TravelCapability: прогресс Standard→PhysicsHack, гейты/топливо/ETA, сейв/UI |
| [`alien-media-phase1.md`](alien-media-phase1.md) | реализовано | фракционные сети СМИ: издания, предвзятость, версии, розыск, языки |
| [`planemo-integration.md`](planemo-integration.md) | реализовано | планеты-сироты: скан/заявка, 50/50 награда, маршрут/карта |
| [`orbits-rotation.md`](orbits-rotation.md) | реализовано | вращение/терминатор/сезоны и опциональные реалистичные орбиты |
| [`atmosphere-visuals.md`](atmosphere-visuals.md) | реализовано | состав атмосферы → небо/облака/осадки/ореол, архетипы и LowSpec |
| [`chemistry-survival-phase1.md`](chemistry-survival-phase1.md) | реализовано | радиация/токсичность/коррозия/заражённость в выживании и HUD |
| [`cosmic-lighting-interiors.md`](cosmic-lighting-interiors.md) | реализовано | единое освещение интерьеров/дока/станции из космической модели |
| [`surface-world-quality.md`](surface-world-quality.md) | реализовано | пресеты качества мира управляют поверхностью (LOD/облака/тени) |
| [`seamless-atmo-flight-phase1b.md`](seamless-atmo-flight-phase1b.md) | Phase 1B | реальный полёт/посадка/второй круг/взлёт в одной сцене (опция) |
| [`roadmap-wave9.md`](roadmap-wave9.md) | реализовано | 20 веток: станции-мегаполисы, лифт, 200× жителей и 13 задач ROADMAP |
| [`station-crowd-races-collision.md`](station-crowd-races-collision.md) | реализовано | 8 рас толпы, синтетики меньшинство, мягкие коллизии NPC с игроком/мебелью |
| [`bugfix-wave10.md`](bugfix-wave10.md) | исправления | диалог/HUD, растянутый полётный HUD, обзор мышью, позиция окна, расы NPC, 3D-карта, Issue #3 16–19 |
| [`station-crowd-roam.md`](station-crowd-roam.md) | реализовано | толпа по всей станции: 51 зона/3 яруса, маршруты через лифт/лестницу, LOD/стриминг |
| [`elevator-interior-fix.md`](elevator-interior-fix.md) | реализовано | лифт: ходьба в движущейся кабине, герметичная обшивка, створки/пороги |
| [`bugfix-wave11.md`](bugfix-wave11.md) | исправления | пет-HUD, терминалы, толпа по станции, лифт без щелей, границы камеры, Issue #3 20–24 |
| [`diagnostics-journal.md`](diagnostics-journal.md) | реализовано | диагностический журнал `F3`: категории/фильтры/поиск, координаты, копирование/экспорт txt+json, системная информация |
| [`sandbox-phase0.md`](sandbox-phase0.md) | Phase 0 | песочница: бесплатные покупки/крафт/рецепты/миссии/спавн/телепорт, роли и права, изоляция сейвов, аудит |
| [`cosmic-events-phase0.md`](cosmic-events-phase0.md) | Phase 0 | A-Life космические события: 27 типов, адреса вселенная→тело, планировщик/директор, наблюдаемость/последствия, журнал/JSON |
| [`alien-language-phase0.md`](alien-language-phase0.md) | Phase 0 | инопланетные языки/письменность/голос от сида: фонология, лексикон, глифы/атлас, профиль голоса, JSON |
| [`tts-integration.md`](tts-integration.md) | Phase 1 | TTS в игре: системный RU/EN/LT/PL + процедурный/инопланетный голос, субтитры, вкладка «ГОЛОС», очередь/приоритеты, расширенные настройки категорий и голосов (`TtsAdvancedPanel`), тест голоса «ЗАБОЛТАЙ»/«ЗАТКНИСЬ» |
| [`tts-phase0.md`](tts-phase0.md) | Phase 0 | процедурный TTS: фонемы EN/RU, формантный синтез 22050 Гц, профили/пресеты, WAV, детерминизм |
| [`religion-phase0.md`](religion-phase0.md) | Phase 0 | религии и культы: 12 архетипов, пантеоны/догматы/праздники, храмы/секты/ордена, ритуалы, вера NPC, отношения/схизмы |
| [`alchemy-phase0.md`](alchemy-phase0.md) | Phase 0 | алхимия: 12 первоэлементов, правила/рецепты/школы, процедурные ресурсы и имена из двух элементов, JSON |
| [`chemistry-radiation-phase0.md`](chemistry-radiation-phase0.md) | Phase 0 | таблица 118 элементов + изотопы, реакции/симуляция, радиация/дозы/экранирование/дозиметр, защита |
| [`atmosphere-composition-phase0.md`](atmosphere-composition-phase0.md) | Phase 0 | состав атмосферы: 26 газов, оптика/облака (кислотные и др.), осадки, токсичность, парник, 11 пресетов |
| [`world-quality-settings.md`](world-quality-settings.md) | реализовано | вкладка «МИР»: пресеты Авто/Potato PC/Easy/Гадалка/High School/DPT Quantum PC2/Steam Deck/Илья Anbernic, скорость генерации, Land LOD, детализация, RAM-бюджет |
| [`player-appearance-in-game.md`](player-appearance-in-game.md) | реализовано | сохранённая внешность игрока в хабе, интерьере корабля и на поверхности (live-обновление) |
| [`adhd-mode.md`](adhd-mode.md) | реализовано | «Режим СДВГ»: подсказки/маркеры «куда идти/куда лететь», тумблер в настройках |
| [`ui-cursor.md`](ui-cursor.md) | реализовано | курсор-«рука» на всех кнопках/кликабельных элементах, правило `CursorPolicy`, disabled/фон/сброс, 17 custom-панелей |
| [`mouse-touch-ux.md`](mouse-touch-ux.md) | реализовано | мышь/тач: клики, hover, колесо, drag, ПКМ/долгий тап, тач-зоны; задел под Android |
| [`ui-overlay-layers.md`](ui-overlay-layers.md) | исправлено | HUD/чат/сеть/тосты не рисуются поверх модальных панелей; правила слоёв и подавления |
| [`main-menu-layout.md`](main-menu-layout.md) | реализовано | главное меню: секции ИГРА/МИР/СИСТЕМА, крупные кнопки, сетка фокуса, планета 37%, модель `MainMenuLayout` |
| [`menu-planet-view.md`](menu-planet-view.md) | реализовано | крупная планета сбоку в главном меню, вращение, удалён reroll |
| [`station-hub-world.md`](station-hub-world.md) | реализовано | свободная 3D-станция: комнаты, контроллер, взаимодействия, старт корабля |
| [`station-hub-npc-ui.md`](station-hub-npc-ui.md) | реализовано | NPC-каталог, диалоги, доска контрактов хаба, HUD |
| [`integration-m0-final.md`](integration-m0-final.md) | реализовано | связка «меню → станция → контракт → полёт», `N`/`J` HUD, станция из дока, звук полёта |
| [`controls-gamepad-plan.md`](controls-gamepad-plan.md) | исследование | аудит конфликтов управления, единая грамматика, раскладки KB/Xbox/PS |
| [`controls-gamepad-implementation.md`](controls-gamepad-implementation.md) | реализовано | `Controls` autoload, контексты, палитра команд, геймпад, вкладка «Управление» |
| [`exe-icon-fix.md`](exe-icon-fix.md) | исправлено | иконка Windows EXE: `icon.ico`, `modify_resources`, `windows_native_icon` |
| [`multiplayer-design.md`](multiplayer-design.md) | дизайн | аудит и MVP сетевого режима «общий корабль/экипаж» |
| [`multiplayer-core-net.md`](multiplayer-core-net.md) | реализовано | Core-слой сети: `RoomHost`/`RoomClient`, роли, 20 Гц снимки, direct/relay TCP |
| [`multiplayer-servers.md`](multiplayer-servers.md) | реализовано | мастер HTTP REST (27500) и TCP relay (27501), порты 27500–27502, скрипты брандмауэра |
| [`multiplayer-ui-integration.md`](multiplayer-ui-integration.md) | реализовано | меню «Сетевая игра», лобби, сетевой полёт, `CrewOverlay`/чат, «как поиграть с другом» |
| [`ref-master-relay-architecture.md`](ref-master-relay-architecture.md) | референс | разбор мастера/релея/клиент-сервера DPTDOOM2/DPTDOOM2D |
| [`ref-enet-adhoc.md`](ref-enet-adhoc.md) | референс | ENet 1.3 на C# и relay-протокол из AdHoc |
| [`inventory-survival-plan.md`](inventory-survival-plan.md) | исследование | инвентарь, инструменты, добыча по биомам, выживание и роверы на всех планетах |
| [`pause-menu.md`](pause-menu.md) | реализовано | пауза `Esc`: пункты, соло/сеть, подтверждения, заморозка симуляции |
| [`planet-visuals-improvement.md`](planet-visuals-improvement.md) | реализовано | шейдерные планеты станции (`ProceduralPlanetView`, `station_planet`) |
| [`menu-cosmos-integration.md`](menu-cosmos-integration.md) | реализовано | реальный игровой 3D-космос в меню и сетевом лобби |
| [`activity-ideas.md`](activity-ideas.md) | идеи | 80 активностей и мини-игр (соло/кооп) |
| [`events-disasters-story-ideas.md`](events-disasters-story-ideas.md) | идеи | 85 бедствий, событий, редких встреч и сюжетных линий |
| [`social-voice-meta-ideas.md`](social-voice-meta-ideas.md) | идеи | 128 идей соц-UX, войсчата, сообщества и удержания |
| [`alife-simulation-architecture.md`](alife-simulation-architecture.md) | дизайн | детерминированная A-Life архитектура, LOD-клетки, бюджеты |
| [`alife-content-economy-ideas.md`](alife-content-economy-ideas.md) | идеи | 70 идей живой экономики, фракций, событий и «мир помнит» |
| [`current-features-improvements-ideas.md`](current-features-improvements-ideas.md) | идеи | 90 улучшений текущих фич + буфет «здесь или с собой» |
| [`roadmap-idea-index.md`](roadmap-idea-index.md) | навигация | индекс идейных каталогов, волны, правило попадания в спринт |
| [`guide-update-2026-12.md`](guide-update-2026-12.md) | реализовано | обновление внутриигрового путеводителя (9 разделов, 70 статей) |
| [`ref-pioneer-flight.md`](ref-pioneer-flight.md) | референс | разбор архитектуры и физики полёта Pioneer (только идеи) |
| [`references.md`](references.md) | реестр | источники, лицензии и что именно заимствуется |
| [`tools/README.md`](../tools/README.md) | скрипты | `open-editor.cmd`, `run-game.cmd`, `build-and-test.cmd`, путь к Godot |
| [`alife-phase0-implementation.md`](alife-phase0-implementation.md) | Phase 0 | A-Life: планировщик, население и экономика (`src/Core/ALife/**`) |
| [`chat-activities.md`](chat-activities.md) | Phase 1 | чат-активности: настроение, реплики и паттерны NPC |
| [`cosmic-scale-audit.md`](cosmic-scale-audit.md) | аудит | масштабы планет/звёзд/корабля, `CosmicScale` и исправления рендера |
| [`diary-phase0.md`](diary-phase0.md) | Phase 0 | дневник пилота: генерация записей, сюжет и тексты |
| [`emote-wheel.md`](emote-wheel.md) | реализовано | колесо эмоций `V`, анимации колобка и баннеры в коопе |
| [`fan-companion.md`](fan-companion.md) | реализовано | редкий компаньон «Фанат Архитектора» в хабе |
| [`hub-arcade-fan-integration.md`](hub-arcade-fan-integration.md) | реализовано | интеграция аркады и Фаната в 3D-хаб станции |
| [`hub-pause-continue-fix.md`](hub-pause-continue-fix.md) | исправлено | пауза и «Продолжить» в 3D-хабе станции |
| [`minigames-arcade.md`](minigames-arcade.md) | реализовано | аркада «Archi-16»: «Змейка», «Дартс», «Очко 21» |
| [`quick-wins-station.md`](quick-wins-station.md) | реализовано | быстрые победы станции: переходы, NPC, diff, диалоги |
| [`quick-wins-wave1.md`](quick-wins-wave1.md) | реализовано | быстрые победы волны 1: UI/UX полёта и сети |

