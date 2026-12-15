<div align="center">
  <img src="assets/branding/logo.svg" alt="Dark Space" width="720">
</div>

<p align="center">
  <em>Ретро-космический симулятор в духе PS1: пиксели, дизеринг, ограниченная палитра —<br>
  256 галактик, процедурные миры, детерминированное ядро и очень чёрный юмор.</em>
</p>

<p align="center">
  <a href="https://github.com/dpteam/DarkSpaceGodot/actions/workflows/ci.yml"><img src="https://img.shields.io/github/actions/workflow/status/dpteam/DarkSpaceGodot/ci.yml?branch=main&amp;label=CI&amp;logo=github" alt="CI"></a>
  <a href="https://github.com/dpteam/DarkSpaceGodot/actions/workflows/release.yml"><img src="https://img.shields.io/github/actions/workflow/status/dpteam/DarkSpaceGodot/release.yml?branch=main&amp;label=Release%20Build&amp;logo=github" alt="Release Build"></a>
  <a href="https://github.com/dpteam/DarkSpaceGodot/releases/tag/nightly"><img src="https://img.shields.io/badge/nightly-DarkSpace--windows--x64-2ea44f?logo=windows&amp;logoColor=white" alt="Nightly build"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-3da639" alt="License: MIT"></a>
  <a href="project.godot"><img src="https://img.shields.io/badge/Godot-4.7.2%20.NET-478CBF?logo=godotengine&amp;logoColor=white" alt="Godot 4.7.2 .NET"></a>
  <a href="DarkSpace.csproj"><img src="https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&amp;logoColor=white" alt=".NET 8"></a>
  <a href="tests"><img src="https://img.shields.io/badge/tests-829%20unit%20%2B%2022%20integration-brightgreen" alt="829 unit + 22 integration tests"></a>
</p>

<p align="center">
  <a href="#about">О проекте</a> ·
  <a href="#screenshot">Скриншот</a> ·
  <a href="#features">Что уже в игре</a> ·
  <a href="#controls">Управление</a> ·
  <a href="#build">Сборка и запуск</a> ·
  <a href="#ps1">PS1-стиль</a> ·
  <a href="#architecture">Архитектура</a> ·
  <a href="#docs">Документация</a> ·
  <a href="#roadmap">Дорожная карта</a> ·
  <a href="#contributing">Вклад</a> ·
  <a href="#license">Лицензия</a>
</p>

---

<a id="about"></a>

## О проекте

<p align="center">
  <img src="icon.svg" alt="Иконка Dark Space" width="84" height="84">
</p>

**Dark Space** — процедурно генерируемый космический симулятор / RPG / выживание на **Godot 4.7.2 (.NET)** и **C# 12 / .NET 8**. Мир строится из сидов, а не из заранее нарисованных ассетов: 256 галактик, звёздные системы, планеты, расы, города, корабли и вещества рождаются детерминированно, а любой полёт воспроизводится тик в тик.

Ты — пилот без имени и прошлого. Авария выжгла память, спасательная капсула выбросила тебя в неизученный сектор, а единственная зацепка — обрывок сигнала с координатами **Артефакта**. Где-то далеко гремит **Тёмный Разрыв**, бывшие торговцы переквалифицировались в контрабандистов, а **Вселенское Православие** считает грехи в бухгалтерии и ждёт, когда **Великий Архитектор** вернётся из бессрочного отпуска.

> «…оосто… остав… …н до… ан и о… ева…»
>
> — обрывок сигнала, который ты слышишь даже во сне

**Вдохновение:** 0x10c (Notch), Frontier: Elite II (David Braben), No Man's Sky (Hello Games) и эстетика PlayStation 1.

| Параметр | Значение |
|---|---|
| **Жанр** | космический симулятор / RPG / выживание |
| **Движок и язык** | Godot 4.7.2 stable .NET, C# 12, .NET 8 (`net8.0`), nullable и implicit usings включены |
| **Визуал** | PS1: 640×480, nearest-фильтрация, дизеринг Байера 4×4, процедурные шейдеры без текстур |
| **Ядро** | `DarkSpace.Core` без зависимости от Godot: SplitMix64, сиды, команды, снимки, replay |
| **Проверки** | 829 unit + 22 integration тестов, сборка без предупреждений, golden-регрессия `darkspace-snapshot-v7` в CI |
| **Статус** | активная разработка; ветка одна — `main` |

---

<a id="screenshot"></a>

## Скриншот

<p align="center">
  <img src="docs/screenshots/menu-cosmos-main.png" alt="Главное меню Dark Space: реальная игровая система и планета" width="640">
</p>

<p align="center"><em>Главное меню. На фоне — настоящая игровая система из ядра: планета с тем же шейдером/атмосферой, что в полёте (через <code>ProceduralPlanetView</code>), звезда её класса и процедурное небо <code>space_sky</code>; никаких внешних текстур.</em></p>

---

<a id="features"></a>

## Что уже в игре

### Полёт и масштаб

- **Вид от первого лица** из носа корабля в духе Elite: прицел, детерминированная звёздная пыль вытянутыми искрами, FOV-kick от скорости; рендер интерполируется между фиксированными тиками 1/60 (`alpha = accumulator / dt`) — без дёрганья и дублей кадров на любом FPS, камера без паразитной тряски.
- **Два режима полёта:** `EliteAligned` (скорость вдоль носа, тяга через `F/m(t)`, подходный лимитер у тел, локальный фрейм без скачка скорости) и `Newtonian` (свободный полёт, гравитация звезды и планет, velocity Verlet).
- **Реалистичный масштаб V2:** `1 SU = 1 AU`, κ = 52 596 (год = 600 игровых секунд); радиусы/массы/плотности/`μ`/`g` звёзд и планет из реальных значений (Земля 6371 км, Юпитер 71 492 км, Солнце 0.0046505 AU); орбиты 0.3–40 AU по Кеплеру, станция — кеплерова орбита вокруг планеты (2 км), `μ☉ = 4π² AU³/600²`.
- **Рендер в полосах масштаба:** O (1 ед. = 1 а.е., звёзды/планеты реальных размеров), P (1 ед. = 1 км у планеты/станции), L (посадка); динамические Near/Far, floating origin, позиции в `double`, настоящие сиды планет.
- **Суперкруиз (`X`):** до 1.0 а.е./с с ускорением 4.0 а.е./с², тормозной контур и безопасный автосброс у тел, без спайков перегрузки; топливо 0.01 массы/с, без топлива — нет импульса.
- **Автонавигация (`N`):** автопилот к выбранной цели (планета/станция): наведение → суперкруиз → экономичный крейсер → торможение → импульсный заход → остановка с нулевой относительной скоростью у точки стоянки (планета `min(40R, 0.5·LocalFrameRadius)`, станция `min(0.04 а.е., …)`); топливо-консервативна (резерв 2.0), обходит тела/звезду на маршруте, отменяется ручным вводом/`X`/`J`/сменой цели; HUD показывает фазу/дистанцию/прогресс/ETA.
- **Гипердвигатель «Каскадёр» (`J`):** в духе FSD — зарядка 3.5 с (отмена `J`), три каскадные стадии по 0.2 с (подъём 64 а.е. → перенос → спуск к безопасной оболочке цели), прибытие с привязкой к локальному фрейму и `Speed=0`, кулдаун 10 с; цена `0.7 + 0.05·d` массы; запрещён в доке/посадке/`Newtonian`/при масс-локе <0.05 а.е./без топлива; свип-коллизии на каждом тике; HUD-оверлей и `FlightWarpEffects` (зарядка/стадии/вспышки).
- **Режимы скорости:** `FlightSpeedMode` = `Impulse` / `Supercruise` / `Cascade`; индикатор и статус привода в HUD.
- **Топливо и Δv по-настоящему:** сухая масса 50, бак 50, `v_e = 0.54 а.е./с`, Δv ≈ 0.3743 а.е./с (Циолковский), обычная скорость до 0.02 а.е./с; ребаланс: суперкруиз 0.01 массы/с, посадка 0.75, взлёт 1.25, заправка 3 кр./ед. (полный бак 150 кр.). Типовая миссия с автонавигацией оставляет 79–82% бака.
- **Станция:** процедурный «Кориолис» — корпус, вращающийся тор, доковый коридор и огни; стыковка по `G` в 0.05 а.е. (guided capture), отход любой тягой вперёд; в доке `E` — сойти на станцию (свободный 3D-хаб поверх полёта).
- **Посадка и взлёт (`F`):** вблизи планеты (≤ 40R) — заход на посадку `Descent` 8 с → `Landed` → `TakeOff` 4 с; полноэкранная процедурная сцена снижения `landing_descent` и биомный пейзаж `landing_*_terrain`, HUD с высотой/вертикальной скоростью/`g` в м/с²; газовые гиганты не сажают; полётные команды в посадке блокируются. Коллизии — непрерывный swept-свип по относительному отрезку тика (сквозь планеты/звезду/станцию не пролететь).
- **HUD и карта:** скорость/Δv в а.е./с, дистанции в км (< 0.01 а.е.) и а.е., перегрузка, крен, лог-сканер 45 а.е., маркер вектора скорости, маркеры тел/станции/цели (станция `-2` выбирается и на карте) с прижатием к краю, подсказки стыковки/посадки/авто навигации/«Каскадёра» и тосты отказов.
- **Звук:** полностью процедурный (`src/Core/Audio/**` DSP + autoload `AudioDirector`): меню-эмбиент, UI-звуки, композит портала (riser → drone → wash по фазам `WarpOverlay`), тихий космос (RMS −44.9 дБ) с NASA-style плазменными событиями, гул кабины, двигатель (`SetEngineState` каждый кадр), реакция на уведомления `autonav-*`/`cascade-*`/`mission-*`/`refuel`; 9 шин с лимитером, дакинг, WASAPI 44100 в окне, no-op в headless.
- **Небо:** процедурный скайбокс `space_sky` с объёмными туманностями, тёмными пылевыми складками, тёплыми HII-карманами и широким Млечным Путём; у красных карликов (M) — полярное сияние `aurora_sky`; звезда — `star_surface` с короной `star_corona` и светом-ребёнком (дружит с floating origin).

### Свободная 3D-станция и «Смена» (M0)

- **Станция — свободная локация от третьего лица:** и «Новая игра», и одиночное «Продолжить» запускают low-poly 3D-хаб (`StationHubView`) — в космос ты попадаешь только после посадки на корабль в шлюзе: зал ожидания (панорамное окно с планетой/колесом станции, CRT-табло, «Приём грехов», пассажиры, дрон) и комнаты по коридорам — Канцелярия контрактов (клерк, терминал), Храм «Вселенское Православие» (иконостас, свечи, настоятель), Буфет «Усталый штурман» (бармен, столики), Шлюз «ШЛЮЗ 3» (окно с «Утренней Звездой», створки, лампа), Кубрик экипажа (инженер, терминал заправки). Ходьба `WASD`/стик, мышь/правый стик — камера, `Shift`/LB — бег, `Space`/A — прыжок (g=9.8), `E`/A — взаимодействие, `V` (удерживать) — колесо эмоций, `Esc`/B — пауза; 9 интерактивных точек, коллайдеры стен/мебели, спутники 2–4.
- **NPC и контракты в хабе:** 7 детерминированных NPC (`StationNpcCatalog`) с портретами, диалоговыми деревьями, слухами и подсказками; терминал/клерк открывают доску из 3 контрактов (`StationMissionBoardPanel`), принятый оффер передаётся в полёт как активный с тика 0 (через `GameServer(..., initialMissionOfferIndex)`); шлюз → 3D-сцена старта «Утренней Звезды» (зажигание, отход по дуге, пламя/искры) → портал → полёт. В доке `E` открывает тот же хаб поверх полёта (диалоги/доска/реальная заправка/расторжение контракта), возврат мгновенный. Планета в окне — шейдерная (`ProceduralPlanetView`: 96×48 сфера, игровые шейдеры по типу, атмосферный ореол, облака, терминатор, кольца у газового гиганта/ледяной).
- **Колесо эмоций (`V`, удерживать):** PS1-радиальное меню из 8 секторов (мышь/стрелки/WASD/цифры 1–8/D-pad/стик, подтверждение — отпустить `V` или `Enter`/A/ЛКМ, отмена — `Esc`/B/ПКМ). В 3D-хабе колобок-игрок показывает процедурные анимации: Привет, Поклон, Танец, Честь, Молитва, Смех, Указать, Фейспалм; в полёте и кооп-чате — баннер «ЭМОТА · …» и реплика `[ЭМОТА]` в чат. Подробности: [`docs/emote-wheel.md`](docs/emote-wheel.md).
- **Пауза (`Esc` в полёте и в 3D-хабе станции):** больше не выкидывает из игры/комнаты — открывает панель «ПАУЗА»: Продолжить, Настройки, Путеводитель, «В меню»/«Покинуть комнату»/«Закрыть комнату и выйти» (с подтверждением), «Выход из игры». В соло симуляция реально замирает (тики/таймер смены стоят), в хабе игрок заморожен; в сети мир продолжается (блокируется только ввод); выход из сети/удаление комнаты — только после подтверждения. В доковом хабе поверх полёта `Esc` сначала возвращает в корабль, следующий `Esc` — пауза полёта.
- **Небо и читаемость:** в полёте и меню всегда реальное `space_sky` (объёмные туманности/Млечный Путь), `aurora_sky` больше не подставляется M-звёздам в вакууме; подсказки/статус HUD увеличены и контрастнее (короткие строки, полный список — `H/F1`). Главное меню, сетевая панель и лобби показывают настоящий игровой 3D-космос (реальная система/планета из ядра, тот же `ProceduralPlanetView`/шейдеры/небо, что в полёте; в лобби — мир комнаты).
- **Рейс «Смена»:** 15:00 игрового времени, квота 2500 кр. только с контрактов (старт 1000 кр.), таймер 60/10 с, `RunIndex` и «Ещё рейс» (`NextRunCommand`) без перезагрузки, «Полётный лист» с итогами/репутацией/званием.
- **Контракты (`L` на станции/в хабе):** 3 детерминированных предложения — «Доставка» (сесть на целевую планету → вернуться на станцию), «Разведка» (удержаться 3 с в зоне планеты или сесть на неё → сдать на станции), «Снабжение» (купить товар на станции C, доставить и сесть на планету X → сдать на станции); один активный контракт, расторжение — удержанием `X` (0.6 с) удерживаемой кнопкой/клавишей.
- **Трюм и заправка:** ёмкость трюма 50 ед. (частичная покупка/отказ «трюм полон»), заправка на станции `R` по 3 кр./ед. (`RefuelCommand`), учёт торговой прибыли и расходов на топливо в сводке.
- **HUD смены:** квота и таймер, трекер контракта с целью/дистанцией/прогрессом/дедлайном/наградой, лента уведомлений (id, важность, затухание), топливо/кредиты/трюм/заряд ПК, маркер цели и контекстные подсказки `F/G/N/J/E/L/R`.

### Сетевая игра (M1 MVP)

- **«Сетевая игра» в меню:** listen-server хост + 1–3 клиента на одном корабле (общий корабль/экипаж). Панель: имя, адрес мастера (по умолчанию **`http://play.dartpower.xyz:27500`**, редактируется/`DARKSPACE_MASTER_URL`), «Создать комнату (мастер + relay)», «Хост напрямую (LAN/IP, TCP 27502)», вход по 6-символьному коду комнаты, прямой `IP:порт`, «Список комнат».
- **Мастер-сервер и relay (`servers/DarkSpace.Servers`, .NET 8):** HTTP REST комнаты с TTL/heartbeat/тикетами (TCP **27500**), TCP-туннель relay (TCP **27501**, outbound-only — не нужны входящие порты у игроков), direct-хост (TCP **27502**). Скрипты: `tools\run-servers.cmd` (запуск `--mode all`), `servers\allow-firewall-ports.cmd` / `remove-firewall-ports.cmd` (правило брандмауэра Windows для 27500–27502), `--public-host` для VPS; релизный `DarkSpace-servers-win-x64.zip`.
- **Лобби:** код комнаты, игроки (цвет, имя, `★ ХОСТ`, роль, готовность, пинг), роли **Пилот / Штурман / Квартирмейстер / Экипаж** (маска команд в сетевом слое; `NextRun/AbandonRun` только хост), тумблер «Свободный доступ» (по умолчанию вкл), «Начать игру» у хоста / «Готов» у клиента; переход в общий полёт через портал.
- **В полёте:** хост — авторитетный `RoomHost` 60 Гц; клиенты — 20 Гц JSON-снимки с jitter-буфером 120 мс и интерполяцией (`NetworkSnapshotTimeline`), без предсказания (задержка ≈ RTT + ~120 мс); все команды/панели/хаб станции идут через единый `SendCommand`; `CrewOverlay` — состав экипажа, пинг, код комнаты, чат (клавиша **Y**, геймпад R3; Enter — отправить, Esc — отмена, полётный ввод блокируется); «СВЯЗЬ ПОТЕРЯНА»/«Хост закрыл комнату» → возврат в меню; Esc хоста закрывает комнату (`host_closed`, DELETE с мастера).
- **Ограничения MVP:** нет late join/реконнекта/host migration/голоса; хаб станции локальный у каждого; TCP+JSON без шифрования (для друзей, мастер за HTTPS-прокси на VPS); публичный `play.dartpower.xyz:27500` требует проброса портов 27500/27501 (+27502 для direct) и правила брандмауэра.

### Карта, станция и рынок

- **Живая 2D-карта системы (`Tab`)** — оверлей поверх полёта, без выхода из игры: настоящие кеплеровы орбиты, планеты, станция (выбирается и назначается целью), корабль с ориентацией, цель и панель сведений (тип, гравитация, радиус, температура, ресурсы, расстояние, топливо, заряд ПК, кредиты). Выбор тела `↑↓`/`WASD`/D-pad, назначение цели `Enter`/`T`/A, закрытие `Tab`/`Esc`/B. Данные — из `StarSystemModel` и `SimulationSnapshot`, без собственных часов.
- **Рынок (`M`)** — на состыкованном корабле: 17 товаров по формуле Elite `QQ23` (цена покупки зависит от экономики, продажа ×0.82), покупка и продажа по 1 шт. (`B`/`N` или A/X на паде), выбор `↑↓`/`W/S`/D-pad, трюм 50 ед.

### Бортовой ПК «Архитектор-16» (`C`)

- Детерминированная 16-битная ВМ: 4096 слов RAM, 8 регистров, 28 опкодов, фиксированные 4-словные инструкции, бюджет 1600 тактов на тик, экран 32×12 в окне RAM, порты `TICK/SPEED/FUEL/DOCKED/JUMP_CHARGE/CHARGE_ENABLE/ALARM/DEBUG`, зарядка прыжка до 1000.
- Собственный ассемблер с метками и `.org`/`.word`/`.str`; прошивки «ПРП-1 Заряд», «Тест экрана», «Сторож».
- CRT-панель с собственным битмап-шрифтом 5×7, скан-линиями и 16 цветами; `1–4` — прошивка, `R` — пуск, `S` — стоп, `C`/`Esc` — выход. Шутка для лора: «Intel 4004 inside». Спецификация — [`docs/archi16.md`](docs/archi16.md).

### Путеводитель (`H` / `F1`)

- 9 разделов, более 60 статей (включая раздел «Смена и полёт» и статью «Управление и геймпад: одна грамматика»): реальные факты из корпуса DATASETS «После конца света», лор Dark Space, физика V2, «Каскадёр», автонавигация, станция, шутки на четвёртой стене — включая 3 тизера с фейковой загрузкой до 97%, «предзаказом» за 999 кр. и 2 засекреченные статьи.
- Открывается из главного меню (кнопкой или `H`/`F1`), в полёте и на станции (`Y`/View на паде).

### Переходы «втягивание кадра в портал»

- Autoload **`WarpOverlay`** (слой 90, `ProcessMode=Always`) и шейдер `fractal_portal_transition.gdshader`: текущий кадр (3D + HUD или меню) затягивается воронкой в синий фрактальный портал, на пике под непрозрачным порталом меняется сцена, затем портал раскрывает уже новый кадр.
- Захват кадра — `hint_screen_texture` без `BackBufferCopy` и без снапшотов; оверлей живёт на слое 90 под `Ps1Overlay` (слой 100), поэтому сам переход тоже пикселизируется и дизерится.
- Переведены: «Новая игра» → полёт, «Продолжить» (поглощение идёт всё время `LoadAsync`) → полёт, `Esc` из полёта → меню, возвраты из обзора вселенной и карты системы.
- Исследование механизмов и шейдер — [`docs/portal-transition-feasibility.md`](docs/portal-transition-feasibility.md), [`docs/portal-transition-shader.md`](docs/portal-transition-shader.md).

### Главное меню

- Процедурная планета `planet_background.gdshader` (рендер не менялся): FBM-континенты, терминатор, спекуляр воды, облака, эмиссия, атмосферный ореол и звёздное поле. Каждая «Другая планета» — новая система и палитра по типу планеты.
- Пять кнопок: «Новая игра», «Продолжить», «Путеводитель», «Настройки», «Выход».
- Собственные PS1-виджеты: тема без скруглений, кнопка с курсором «▸ », заголовок со свечением и скан-линиями, статус-бар с печатной машинкой.
- **Настройки (3 вкладки, сохраняются в `user://settings.json`):** «ЗВУК» (Общая/Музыка/Эмбиент/Эффекты/Интерфейс, Mute, «Космические плазменные волны»), «ВИД» (вращение планеты, звёзды, PS1-эффект, полноэкранный режим, «Другая планета»), «УПРАВЛЕНИЕ» (раскладка подсказок, чувствительность мыши/стика/обзора, мёртвая зона, экспонента, инверсия, вибрация, hold-confirm, сброс, процедурная схема геймпада и таблица привязок).

### Процедурный шейдер-пак (без единой текстуры)

| Группа | Шейдеры | Что рисуют |
|---|---|---|
| Планеты | `gas_giant_storm`, `gas_giant_planet`, `earthlike_planet`, `earthlike_ocean`, `boiling_planet`, `ice_planet`, `barren_planet`, `planet_surface`, `planet_atmosphere` | газовые гиганты и штормы, землеподобные миры и океаны, кипящие лавовые, ледяные, каменистые и пустынные планеты, базовые поверхности и атмосферный ореол |
| Звёзды и небо | `star_surface`, `star_corona`, `star_plasma`, `star_chromosphere`, `space_sky`, `aurora_sky`, `conduit_tunnel` | грануляция и корона, плазма и хромосфера, звёздное небо и полярное сияние, гекс-туннель `ConduitBackdrop` |
| Космос и вода | `black_hole`, `water_ocean`, `underwater_scene` | искривление лучей и аккреционный диск, волны с френелем, подводные каустики и пузырьки |
| Сцены и террейны | `atmosphere_daynight`, `clouds_water_daynight`, `clouds_ocean_scene`, `aurora_polar_scene`, `landing_mountain_terrain`, `landing_barren_terrain`, `landing_coast_terrain`, `landing_forest_terrain`, `landing_red_terrain`, `landing_moon_terrain`, `landing_sand_terrain`, `landing_descent`, `water_coast_fill`, `planet_battle_prototype`, `rover_camera_lunar`, `underwater_creature` | атмосфера дня и ночи, облака с океаном, сияние, каньон, залив берегов, прототип боя, камера ровера, подводная тварь, сцена снижения |
| Интерфейс и переходы | `ps1_postprocess`, `fractal_portal`, `fractal_portal_transition`, `warp_tunnel` | PS1-постобработка, фрактальный портал, переход-поглощение и старый звёздный тоннель |

В полёте шейдер выбирается по типу планеты: `GasGiant` → `gas_giant_storm`, `Oceanic` → `earthlike_ocean`, `Jungle` → `earthlike_planet`, `Volcanic` → `boiling_planet`, `Ice` → `ice_planet`, `Rocky`/`Desert` → `barren_planet`, остальные → `planet_surface`. Общая библиотека `assets/shaders/lib/common.gdshaderinc` содержит хеши, шум, FBM, повороты, палитры и ACES-тонмаппинг.

> `landing_descent` и биомные `landing_*_terrain` уже подключены к режиму посадки/взлёта (полноэкранный процедурный фон); `station_intro_sky` — небо 3D-станции. Бой, ровер, подводная тварь, подводный мир, жизнь и воксели — пока процедурные прототипы и планы (см. [Дорожную карту](#roadmap)).

### Детерминированное ядро

- Собственный PRNG **SplitMix64** (`DeterministicRandom`) и смешивание сидов `SeedHelper` (FNV-1a + SplitMix64); `System.Random` в ядре запрещён.
- **256 галактик** (спиральные, эллиптические, неправильные и др.), звёздные системы, планеты, корабли, расы, города, предметы, алхимия из 16 элементов, экономика и репутация — всё воспроизводимо по сиду.
- **Физика прежде всего:** орбиты Кеплера, vis-viva, третий закон Кеплера, сохранение энергии и момента, ракетное уравнение Циолковского, Δv и скорость убегания проверяются тестами-инвариантами, а не скриншотами.
- **Input replay и golden:** фиксированный тик 1/60, команды через `CommandCodec`, канонический SHA-256 `SnapshotDigest` (формат `darkspace-snapshot-v7`, 12 знаков после запятой под AU-масштаб; golden `a9b15dfb…`), golden-регрессия. Один и тот же golden проходит в CI на Linux и Windows.
- **Тесты:** 829 unit + 22 integration (xUnit), сборка без предупреждений. В CI — Release-сборка solution, TRX-отчёты, отдельный replay-job на Windows, Godot headless import и smoke-запуск главной сцены.
- **Авторитарный хост:** `GameServer` + `GameClient` поверх `LoopbackTransport`; UI шлёт команды, мир решает, а `SimulationSnapshot` — единственный источник данных для HUD и оверлеев.
- **Ввод — отдельный слой:** чистое ядро `src/Core/Input/**` (действия, раскладки KB/Xbox/PS, контексты, формулы стиков, подсказки, настройки) + autoload `Controls` (`src/UI/Input/**`) — единый `InputMap` через `PhysicalKeycode` (русская раскладка работает), стек контекстов (Menu/Flight/FlightModal/GuideModal/Palette/Summary/StationRoam/StationModal/StationIntro/Intro/Transition), единственный владелец `Input.MouseMode`, определение устройства и глифы подсказок, вибрация, палитра команд. Ядро симуляции и golden ввод не затрагивает.
- **Иконка EXE:** многоразмерный `icon.ico` (16–256), `application/modify_resources=true` и `application/icon` в `export_presets.cfg`, `config/windows_native_icon` в `project.godot`.

---

<a id="controls"></a>

## Управление

Единая грамматика: `Enter`/`A` — подтвердить/взаимодействовать, `Esc`/`B` — назад/закрыть, `Start` — меню/пауза. Ввод идёт через контексты и `Controls` (см. [`docs/controls-gamepad-implementation.md`](docs/controls-gamepad-implementation.md)); глифы подсказок на HUD подстраиваются под последнее устройство (клавиатура/Xbox/PlayStation).

### Клавиатура и мышь

| Контекст | Клавиши | Действие |
|---|---|---|
| Полёт | `W/S` (`↑/↓`), `A/D` (`←/→`), `Q/E`, мышь | Тангаж, крен, рыскание, обзор (импульс) |
| Полёт | `Shift`/`Space` / `Ctrl` | Тяга вперёд / торможение (плавно) |
| Полёт | `X` / `J` / `N` | Суперкруиз / «Каскадёр» (отмена зарядки) / автонавигация вкл-выкл |
| Полёт | `T` / `Tab` / `` ` `` | Цель (планеты + станция) / карта / палитра команд |
| Полёт | `F` / `G` / `E` (в доке) | Посадка-взлёт (8 с / 4 с) / стыковка (0.05 а.е.) / сойти на станцию |
| Полёт | `L` / `M` / `R` | Доска контрактов (в доке) / рынок (в доке) / заправка (3 кр./ед.) |
| Полёт | `C` / `H`,`F1` / `Esc` | «Архитектор-16» / путеводитель / пауза (на корне; выход в меню — через подтверждение в паузе) |
| Доска/рынок/ПК | `Enter`, `X` (удержание — расторгнуть), `B/N`, `1–4`, `R`, `S` | Принять/расторгнуть, купить/продать, прошивка/пуск/стоп |
| Станция | `WASD`/стрелки, мышь, `Shift`, `Space` | Ходьба, обзор, бег, прыжок |
| Станция | `E`/`Enter` | Взаимодействие (NPC, терминал контрактов, заправка, шлюз) |
| Меню/панели | `W/S`/`↑↓`/`←→`, `Tab`/`Shift+Tab`, `Enter`/`Space`, `Esc` | Навигация, вкладки настроек, подтвердить, назад |
| Сетевая игра | `Y` (геймпад `R3`) — чат в полёте; `Enter` — отправить, `Esc` — отмена | Ввод и отправка сообщений, блокировка полётных клавиш на время набора |
| Числа | `1`–`4` в диалогах, `1`–`4` в ПК, `B`/`N` на рынке | Выбор реплики, прошивка, купить/продать |

### Геймпад (Xbox / PlayStation)

| Действие | Xbox | PlayStation |
|---|---|---|
| Подтвердить / взаимодействовать / контекст (взлёт→посадка→стыковка) | `A` | `✕` (fallback `[A]` при шрифте без глифов) |
| Назад / меню (выход с корня — удержание) | `B` / `Start` | `○` / `Options` |
| Штурвал: тангаж/рыскание, крен | `LS`, `RS` или `LB`/`RB` | `LS`, `RS` или `L1`/`R1` |
| Тяга вперёд / назад | `RT` / `LT` (аналог) | `R2` / `L2` |
| Суперкруиз / «Каскадёр» | `X` / `Y` | `□` / `△` |
| Авто / цель / карта | `D←` / `D↑,D↓` / `D→` | `D←` / `D↑,D↓` / `D→` |
| Палитра команд | `View` | `Create` |
| Станция: идти/обзор/бег/прыжок/гид | `LS` / `RS` / `LB` / `A` / `Y` или `View` | `LS` / `RS` / `L1` / `✕` / `△` или `Create` |
| Панели/списки | D-pad/LS, `LB/RB`, `LT/RT`, `A`, `X`, `Y`, `B` | D-pad/LS, `L1/R1`, `L2/R2`, `✕`, `□`, `△`, `○` |

**Палитра команд** (`View`/`Create` или `` ` ``): Рынок, Доска контрактов (в доке), Заправка, Бортовой ПК, Путеводитель, Карта, Автонавигация вкл/выкл, «Каскадёр», Посадка/Взлёт, Стыковка, Сойти на станцию (в доке), Закрыть; недоступные пункты серые с причиной. Опасные действия (расторжение контракта, выход из полёта на паде) — с удержанием 0.6 с и полоской прогресса. Все настройки чувствительности/зон/инверсии/вибрации — вкладка «УПРАВЛЕНИЕ».

---

<a id="build"></a>

## Сборка и запуск

### Требования

- **Godot 4.7.2 stable .NET / Mono** — обязательно `.NET`-сборка, обычная не подойдёт.
- **.NET 8 SDK** — для сборки C#-проекта и тестов. Более новый SDK (например, .NET 9) тоже соберёт `net8.0` при наличии рантайма или roll-forward.
- ОС: Windows / Linux / macOS (разработка ведётся на Windows).

### Клонирование и сборка

```bash
git clone https://github.com/dpteam/DarkSpaceGodot.git
cd DarkSpaceGodot
dotnet build DarkSpace.sln
```

### Запуск

1. Открой **Godot 4.7.2 stable (.NET)** → `Project → Open` → выбери `project.godot` в корне репозитория.
2. Дождись сборки C# (Godot вызовет `dotnet build` автоматически) и нажми **F5**.

Или из командной строки:

```bash
# Открыть редактор
godot --path . -e

# Запустить игру
godot --path .
```

> **Если работаешь по RDP:** редактор может падать при рендере Forward+ (Vulkan) — это проблема окружения (RDP + драйвер NVIDIA), а не проекта. Запускай редактор с `--rendering-method gl_compatibility`, например через `tools/open-editor.cmd` или `tools/run-game.cmd`. Подробности — `MEMORY.md` → «Известные проблемы» (ENV-001) и [`tools/README.md`](tools/README.md). Целевой рендер игры — Forward+, Compatibility используется только как обход.

### Тесты

```bash
dotnet test tests/UnitTests/UnitTests.csproj
dotnet test tests/IntegrationTests/IntegrationTests.csproj
```

Или одной командой (сборка + все тесты, headless-friendly): `tools\build-and-test.cmd`.

### Готовые сборки (Windows x64)

> **[Скачать nightly →](https://github.com/dpteam/DarkSpaceGodot/releases/tag/nightly)** — свежая сборка с `main`: скачайте `DarkSpace-client-windows-x64.zip`, распакуйте в отдельную папку и запустите `DarkSpace.exe`; серверы для игры с друзьями — `DarkSpace-servers-win-x64.zip`. Если игра не стартует или видны артефакты рендера: `DarkSpace.exe --rendering-method gl_compatibility`. Теги `v*` создают отдельный версионированный релиз с теми же архивами (`client` и `servers`).

### GitHub Actions

| Workflow | Когда запускается | Что делает |
|---|---|---|
| [`CI`](.github/workflows/ci.yml) | push и pull request в `main`, вручную | Release-сборка solution, unit- и integration-тесты с TRX-отчётами, replay-регрессия на Windows, Godot 4.7.2 .NET headless import и smoke главной сцены; артефакты `darkspace-build-<sha>`, `test-reports-<sha>`, `replay-windows-<sha>`, `godot-logs-<sha>` (хранятся 14 дней) |
| [`Release Build`](.github/workflows/release.yml) | push в `main`, теги `v*`, вручную | Экспорт Windows x64 через Godot 4.7.2 .NET и export templates, упаковка `DarkSpace-client-windows-x64.zip` + `DarkSpace-servers-win-x64.zip`, обновление релиза `nightly` (или релиза тега) и артефакт `darkspace-client-windows-x64-<sha>` (хранится 30 дней) |

Артефакты доступны во вкладке **Actions → нужный workflow run → Artifacts**. `darkspace-build-<sha>` содержит сборки C# и метаданные; готовый к запуску EXE — в релизе `nightly` (архив `client`) или в артефакте `darkspace-client-windows-x64-<sha>`; серверы — `DarkSpace-servers-win-x64.zip` / `darkspace-servers-win-x64-<sha>`.

---

<a id="ps1"></a>

## Визуальный стиль PS1

Игра сознательно выглядит как проект эпохи PlayStation 1:

- **Базовое разрешение 640×480**, растягивается на окно с сохранением пропорций (`canvas_items`, `aspect = keep`).
- **Nearest-фильтрация** (`default_texture_filter = 0`), MSAA и screen-space AA отключены — сглаживание противоречит стилю.
- **Постобработка** `assets/shaders/ps1_postprocess.gdshader`: пикселизация, квантование цвета и упорядоченный дизеринг Байера 4×4. Значения по умолчанию — `pixel_size = 2` (эффективное 320×240), `color_levels = 14`, `dither_strength = 0.35`, слабые скан-линии (`0.03`) и виньетка (`0.16`).
- **Autoload `Ps1Overlay`** (слой 100) работает во всех сценах; эффект можно выключить в настройках меню. `pixel_size = 4` даёт 160×120 — для текста уже нечитаемо, поэтому по умолчанию 2.
- **Autoload `WarpOverlay`** (слой 90) намеренно лежит под PS1-слоем — переходы тоже проходят через пикселизацию и дизеринг.
- **Всё процедурно:** шейдеры, палитры, планеты, звёзды, станция, звёздная пыль и шрифт «Архитектора-16» генерируются кодом; внешних текстур нет.

---

<a id="architecture"></a>

## Архитектура

Логика отделена от представления: детерминированное ядро `DarkSpace.Core` не зависит от Godot и тестируется без движка, а игровой слой только вызывает команды и рисует снимки.

```text
DarkSpaceGodot/
├── DarkSpace.csproj        # Godot .NET проект (net8.0, C# 12)
├── DarkSpace.sln           # solution: игра, Core, UnitTests, IntegrationTests
├── project.godot           # Godot 4.7.2, 640×480, nearest, autoload-ы Ps1Overlay и WarpOverlay
├── src/
│   ├── Core/               # DarkSpace.Core — чистое детерминированное ядро, без Godot
│   │   ├── Generation/     # галактики, системы, планеты, корабли, расы, города, предметы
│   │   ├── Simulation/     # WorldSimulation, команды, SimulationSnapshot, SnapshotDigest, replay
│   │   ├── Systems/        # орбиты, физика, экономика, алхимия, фракции, предметы, энергия
│   │   ├── Computers/      # «Архитектор-16»: ВМ, ассемблер, прошивки
│   │   ├── Guide/          # каталог и контент путеводителя
│   │   ├── Network/        # GameServer, GameClient, CommandCodec, LoopbackTransport
│   │   ├── Data/           # структуры данных и сохранения
│   │   └── Utils/          # DeterministicRandom (SplitMix64), SeedHelper, логирование
│   ├── Gameplay/           # GameContext, Ship (SystemFlightView, ShipHud, карта, рынок, ПК)
│   ├── Network/            # заготовки клиента, сервера и общего слоя
│   └── UI/                 # Menus, Overlays (Ps1Overlay, WarpOverlay), Guide, Widgets, HUD
├── assets/
│   ├── shaders/            # процедурные GDShader-шейдеры и lib/common.gdshaderinc
│   ├── branding/           # logo.svg
│   └── fonts/              # минимальный набор шрифтов
├── docs/                   # исследования, планы, спецификации, скриншот
├── tests/
│   ├── UnitTests/          # 500 unit-тестов (xUnit)
│   └── IntegrationTests/   # 13 интеграционных тестов
└── tools/                  # open-editor.cmd, run-game.cmd, build-and-test.cmd
```

```mermaid
flowchart LR
    subgraph View["Слой представления · Godot"]
        Menu["Главное меню"]
        Flight["Полёт · SystemFlightView"]
        HUD["HUD и сканер"]
        Map["Карта системы · Tab"]
        Market["Рынок · M"]
        PC["Архитектор-16 · C"]
        Guide["Путеводитель · H / F1"]
        Client["GameClient"]
    end

    subgraph Core["Детерминированное ядро · без Godot"]
        Server["GameServer · авторитарный хост"]
        World["WorldSimulation · тик 1/60"]
        Snapshot["SimulationSnapshot"]
        Digest["SnapshotDigest · darkspace-snapshot-v4"]
    end

    Menu -->|"Новая игра / Продолжить · портал"| Flight
    Flight -->|"Esc · портал"| Menu
    Flight --> HUD
    Flight --> Map
    Flight --> Market
    Flight --> PC
    Flight --> Guide
    Flight -->|"команды"| Client
    Client -->|"LoopbackTransport"| Server
    Server --> World
    World --> Snapshot
    World --> Digest
    Snapshot -->|"снимок"| HUD
    Snapshot --> Map
    Snapshot --> Market
    Snapshot --> PC
```

- **Autoload-ы** (`project.godot`): `Ps1Overlay` (`src/UI/Overlays/Ps1Overlay.tscn`, слой 100) и `WarpOverlay` (`src/UI/Overlays/WarpOverlay.tscn`, слой 90, `ProcessMode=Always`).
- **Поток данных:** ввод → `MoveCommand`/`RotateCommand`/… → `GameClient` → `LoopbackTransport` → `GameServer` → `WorldSimulation.Advance` → `SimulationSnapshot` → HUD, карта, рынок, ПК.
- **Формат снимка:** `SnapshotDigest.FormatVersion = "darkspace-snapshot-v4"`; изменение снимка требует ручного пересмотра golden-хеша.
- **Правила слоёв:** детерминированное ядро — только C#; GDScript допускается для слоя представления; UI не мутирует мир напрямую.

---

<a id="docs"></a>

## Документация

| Документ | Статус | О чём |
|---|---|---|
| [`ROADMAP.md`](ROADMAP.md) | план | приоритеты переделки и критерии качества |
| [`MEMORY.md`](MEMORY.md) | память | changelog, принятые решения, известные проблемы, ссылки |
| [`AGENT.md`](AGENT.md) | правила | стиль кода, архитектура, Git, тесты, запреты, Definition of Done |
| [`SCENARIO.md`](SCENARIO.md) | лор | сюжет, фракции, «Вселенское Православие», заготовки |
| [`PROMPT.md`](PROMPT.md) | ТЗ | исходное техническое задание |
| [`docs/simulation-replay.md`](docs/simulation-replay.md) | реализовано | input replay, канонический snapshot digest и golden-регрессия |
| [`docs/archi16.md`](docs/archi16.md) | реализовано | спецификация «Архитектора-16»: ISA, порты, прошивки, команды |
| [`docs/physics-v2-implementation.md`](docs/physics-v2-implementation.md) | реализовано | физика V2: AU-масштаб, Кеплер/гравитация, swept-коллизии, посадка, digest v5 |
| [`docs/presentation-v2-integration.md`](docs/presentation-v2-integration.md) | реализовано | полосы масштаба O/P/L, HUD/карта в AU/км, оверлей посадки |
| [`docs/gameplay-m0-implementation.md`](docs/gameplay-m0-implementation.md) | реализовано | ядро M0 «Смена»: контракты, квота/таймер, трюм, заправка, уведомления, сводка |
| [`docs/gameplay-m0-ui.md`](docs/gameplay-m0-ui.md) | реализовано | UI «Смены»: доска, HUD, уведомления, «Полётный лист», связка с 3D-интро |
| [`docs/station-intro-plan.md`](docs/station-intro-plan.md) | реализовано | 3D-интро станции: зал, «колобки», шлюз, старт корабля; API и таймлайн |
| [`docs/ref-physics-formulas.md`](docs/ref-physics-formulas.md) | референс | формулы с Википедии/NASA, золотая таблица, аудит физики |
| [`docs/physics-fix-diagnostics.md`](docs/physics-fix-diagnostics.md) | диагностика | причины дёрганья полёта и план фикса интерполяции/ввода |
| [`docs/physics-fix-scale-landing.md`](docs/physics-fix-scale-landing.md) | исследование | реальные масштабы, орбиты, коллизии и посадка (дизайн V2) |
| [`docs/scale-physics-plan.md`](docs/scale-physics-plan.md) | история | предыдущий вариант C масштаба (заменён физикой V2) |
| [`docs/physics-audit.md`](docs/physics-audit.md) | аудит | аудит физики полёта и космической симуляции |
| [`docs/unification-plan.md`](docs/unification-plan.md) | план | объединение режимов в единую сессию (Phase 1 уже в игре) |
| [`docs/gameplay-audit.md`](docs/gameplay-audit.md) | аудит и план | почему игра ощущается демо и MVP «Смена» на 10–20 минут |
| [`docs/landing-plan.md`](docs/landing-plan.md) | исследование | посадка на планеты в духе No Man's Sky: фазы, высоты, HUD, снимок |
| [`docs/friendslop-plan.md`](docs/friendslop-plan.md) | концепт | кооп «Приход»: 2–4 колобка, один корабль, квота-«десятина» |
| [`docs/friendslop-runs-catalog.md`](docs/friendslop-runs-catalog.md) | исследование | 14 архетипов кооп-забегов, стартовая тройка, матрица приоритетов |
| [`docs/friendslop-runs-roles-loop.md`](docs/friendslop-runs-roles-loop.md) | исследование | роли экипажа, петля сессии, вертикальный срез «Десятина» |
| [`docs/friendslop-runs-tech.md`](docs/friendslop-runs-tech.md) | исследование | listen-server ENet, снапшоты, лобби, дорожная карта сети |
| [`docs/space-sky-nebula.md`](docs/space-sky-nebula.md) | реализовано | новая туманность и Млечный Путь в `space_sky.gdshader` |
| [`docs/portal-transition-feasibility.md`](docs/portal-transition-feasibility.md) | исследование | захват кадра для портала: `hint_screen_texture`, ANGLE, замеры |
| [`docs/portal-transition-shader.md`](docs/portal-transition-shader.md) | реализовано | шейдер перехода-поглощения `fractal_portal_transition.gdshader` |
| [`docs/flight-camera-diagnosis.md`](docs/flight-camera-diagnosis.md) | диагностика | разбор камеры, шейдеров и `star_surface` в полёте |
| [`docs/cosmos-study-generation.md`](docs/cosmos-study-generation.md) | исследование | процедурная генерация космоса: октодеревья, шум, миры |
| [`docs/cosmos-study-physics.md`](docs/cosmos-study-physics.md) | исследование | физика космоса: от Кеплера и N-body до ОТО |
| [`docs/cosmos-study-rendering.md`](docs/cosmos-study-rendering.md) | исследование | SpaceEngine-подобный рендеринг в Godot 4.7.2 / Compatibility |
| [`docs/cosmos-study-seeds-climate.md`](docs/cosmos-study-seeds-climate.md) | исследование | сиды, климат, биомы и орбитальная модель |
| [`docs/cosmos-study-voxel-planets.md`](docs/cosmos-study-voxel-planets.md) | исследование | воксельные планеты, «Uber noise» и cube-sphere |
| [`docs/cosmos-study-life.md`](docs/cosmos-study-life.md) | исследование | процедурная жизнь: L-системы, суперформула, мутации |
| [`docs/flight-model-dynamics.md`](docs/flight-model-dynamics.md) | исследование | 6DOF твёрдое тело, Flight Assist, масса, ENG, буст |
| [`docs/flight-model-gameplay-ui.md`](docs/flight-model-gameplay-ui.md) | исследование | полётная модель: игровые системы, HUD 640×480, интеграция |
| [`docs/audio-architecture.md`](docs/audio-architecture.md) | исследование | аудио-движок: `AudioStreamWav`/`AudioStreamGenerator`, шины, `AudioDirector` |
| [`docs/audio-soundscape.md`](docs/audio-soundscape.md) | исследование | процедурный саунд-дизайн: эстетика, рецепты синтеза, сведение |
| [`docs/audio-integration.md`](docs/audio-integration.md) | исследование | карта звуковых событий, настройки громкости, этапы внедрения |
| [`docs/audio-implementation.md`](docs/audio-implementation.md) | реализовано | DSP-движок, `AudioDirector`, рецепты, меню настроек звука, драйвер WASAPI |
| [`docs/flight-systems-v2.md`](docs/flight-systems-v2.md) | реализовано | автонавигация `N`, «Каскадёр» `J`, режимы скорости, ребаланс топлива, API снимка v7 |
| [`docs/station-hub-world.md`](docs/station-hub-world.md) | реализовано | свободная 3D-станция: комнаты, контроллер, взаимодействия, старт корабля |
| [`docs/station-hub-npc-ui.md`](docs/station-hub-npc-ui.md) | реализовано | NPC-каталог, диалоги, доска контрактов хаба, HUD |
| [`docs/integration-m0-final.md`](docs/integration-m0-final.md) | реализовано | связка «меню → станция → контракт → полёт», `N`/`J` HUD, станция из дока, звук полёта |
| [`docs/controls-gamepad-plan.md`](docs/controls-gamepad-plan.md) | исследование | аудит конфликтов управления, единая грамматика, раскладки KB/Xbox/PS |
| [`docs/controls-gamepad-implementation.md`](docs/controls-gamepad-implementation.md) | реализовано | `Controls` autoload, контексты, палитра команд, геймпад, вкладка «Управление» |
| [`docs/exe-icon-fix.md`](docs/exe-icon-fix.md) | исправлено | иконка Windows EXE: `icon.ico`, `modify_resources`, `windows_native_icon` |
| [`docs/multiplayer-design.md`](docs/multiplayer-design.md) | дизайн | аудит и MVP сетевого режима «общий корабль/экипаж» |
| [`docs/multiplayer-core-net.md`](docs/multiplayer-core-net.md) | реализовано | Core-слой сети: `RoomHost`/`RoomClient`, роли, 20 Гц снимки, direct/relay TCP |
| [`docs/multiplayer-servers.md`](docs/multiplayer-servers.md) | реализовано | мастер HTTP REST (27500) и TCP relay (27501), порты 27500–27502, скрипты брандмауэра |
| [`docs/multiplayer-ui-integration.md`](docs/multiplayer-ui-integration.md) | реализовано | меню «Сетевая игра», лобби, сетевой полёт, `CrewOverlay`/чат, «как поиграть с другом» |
| [`docs/ref-master-relay-architecture.md`](docs/ref-master-relay-architecture.md) | референс | разбор мастера/релея/клиент-сервера DPTDOOM2/DPTDOOM2D |
| [`docs/ref-enet-adhoc.md`](docs/ref-enet-adhoc.md) | референс | ENet 1.3 на C# и relay-протокол из AdHoc |
| [`docs/inventory-survival-plan.md`](docs/inventory-survival-plan.md) | исследование | инвентарь, инструменты, добыча по биомам, выживание и роверы на всех планетах |
| [`docs/ref-holidays-dpt-social.md`](docs/ref-holidays-dpt-social.md) | референс | праздничные темы и механики DPT_Social/NeoMinis |
| [`docs/pause-menu.md`](docs/pause-menu.md) | реализовано | пауза `Esc`: пункты, соло/сеть, подтверждения, заморозка симуляции |
| [`docs/planet-visuals-improvement.md`](docs/planet-visuals-improvement.md) | реализовано | шейдерные планеты станции (`ProceduralPlanetView`, `station_planet`) |
| [`docs/menu-cosmos-integration.md`](docs/menu-cosmos-integration.md) | реализовано | реальный игровой 3D-космос в меню и сетевом лобби |
| [`docs/activity-ideas.md`](docs/activity-ideas.md) | идеи | 80 активностей и мини-игр (соло/кооп) |
| [`docs/events-disasters-story-ideas.md`](docs/events-disasters-story-ideas.md) | идеи | 85 бедствий, событий, редких встреч и сюжетных линий |
| [`docs/social-voice-meta-ideas.md`](docs/social-voice-meta-ideas.md) | идеи | 128 идей соц-UX, войсчата, сообщества и удержания |
| [`docs/alife-simulation-architecture.md`](docs/alife-simulation-architecture.md) | дизайн | детерминированная A-Life архитектура, LOD-клетки, бюджеты |
| [`docs/alife-content-economy-ideas.md`](docs/alife-content-economy-ideas.md) | идеи | 70 идей живой экономики, фракций, событий и «мир помнит» |
| [`docs/current-features-improvements-ideas.md`](docs/current-features-improvements-ideas.md) | идеи | 90 улучшений текущих фич + буфет «здесь или с собой» |
| [`docs/roadmap-idea-index.md`](docs/roadmap-idea-index.md) | навигация | индекс идейных каталогов, волны, правило попадания в спринт |
| [`docs/space-sky-nebula.md`](docs/space-sky-nebula.md) | реализовано | объёмные туманности и Млечный Путь в `space_sky.gdshader` |
| [`docs/guide-update-2026-12.md`](docs/guide-update-2026-12.md) | реализовано | обновление внутриигрового путеводителя (9 разделов, 60+ статей) |
| [`docs/ref-pioneer-flight.md`](docs/ref-pioneer-flight.md) | референс | разбор архитектуры и физики полёта Pioneer (только идеи) |
| [`docs/references.md`](docs/references.md) | реестр | источники, лицензии и что именно заимствуется |
| [`tools/README.md`](tools/README.md) | скрипты | `open-editor.cmd`, `run-game.cmd`, `build-and-test.cmd`, путь к Godot |

---

<a id="roadmap"></a>

## Дорожная карта

- **Сетевой MVP уже в игре:** общий корабль/экипаж 2–4, мастер+relay, лобби и чат; дальше — кооп-сходки («Соборная десятина», «Тихий груз», «Аварийный ребут», «Восемь секунд до тверди»), late join/реконнект, шифрование — [`docs/multiplayer-design.md`](docs/multiplayer-design.md), [`docs/multiplayer-ui-integration.md`](docs/multiplayer-ui-integration.md), [`docs/friendslop-runs-catalog.md`](docs/friendslop-runs-catalog.md), [`docs/friendslop-runs-roles-loop.md`](docs/friendslop-runs-roles-loop.md), [`docs/friendslop-runs-tech.md`](docs/friendslop-runs-tech.md).
- **Инвентарь и выживание на всех планетах:** слоты/вес/стаки, оружие, мультитулы и добыча ресурсов по биомам (barren — камни/редкоземы + кислородный баллон; землеподобные — дерево/растения + «Конвертор воздуха»; дюны — песок и редкая нефть с отсылкой на запах тухлых яиц в гайде), роверы на всех планетах, крафт и подарочные коробки — [`docs/inventory-survival-plan.md`](docs/inventory-survival-plan.md), [`ROADMAP.md`](ROADMAP.md).
- **Праздничные события:** сезонные фишки (календарь с инъекцией даты), новогодние снежные планеты/тематические контракты/подарки, «У вас чот слишком крупный подарок, почистите инвентарь» — [`ROADMAP.md`](ROADMAP.md), [`docs/ref-holidays-dpt-social.md`](docs/ref-holidays-dpt-social.md).
- **Станции на планетах и поселения:** переиспользовать свободный 3D-хаб (`StationHubView`) для планетных станций/поселений/баз — та же схема «комнаты + NPC + терминалы + выход к кораблю», плюс 3D-поверхность/ровер — [`ROADMAP.md`](ROADMAP.md), [`docs/station-hub-world.md`](docs/station-hub-world.md).
- **Посадка глубже (No Man's Sky-style):** 3D-рельеф/чанки и вылазка на поверхности вместо полноэкранного фона, ровер, POI — [`docs/landing-plan.md`](docs/landing-plan.md).
- **Космические исследования:** октодеревья и quadtree, воксельные планеты и cube-sphere, L-системы и суперформула для жизни, Kepler/N-body/ОТО, климат и сиды, SpaceEngine-подобный рендеринг — [`docs/cosmos-study-generation.md`](docs/cosmos-study-generation.md), [`docs/cosmos-study-physics.md`](docs/cosmos-study-physics.md), [`docs/cosmos-study-rendering.md`](docs/cosmos-study-rendering.md), [`docs/cosmos-study-seeds-climate.md`](docs/cosmos-study-seeds-climate.md), [`docs/cosmos-study-voxel-planets.md`](docs/cosmos-study-voxel-planets.md), [`docs/cosmos-study-life.md`](docs/cosmos-study-life.md).
- **Полётная модель V2:** 6DOF твёрдое тело, Flight Assist ON/OFF, масса, ENG и буст, профили `ClassicElite` и `Frontier6DOF` — [`docs/flight-model-dynamics.md`](docs/flight-model-dynamics.md), [`docs/flight-model-gameplay-ui.md`](docs/flight-model-gameplay-ui.md).
- **Звук дальше:** биомы/посадка/подводный мир/фауна, несколько якорей двигателя, суперкруиз — [`docs/audio-implementation.md`](docs/audio-implementation.md), [`docs/audio-soundscape.md`](docs/audio-soundscape.md).
- **Управление дальше:** экран переназначения клавиш/геймпада (Phase 4) — [`docs/controls-gamepad-plan.md`](docs/controls-gamepad-plan.md).
- **Атлас, гиперпрыжки между системами, торговый цикл между системами**, бой, дальний сканер, честные сохранения прогресса.
- Полный чек-лист и критерии готовности — в [`ROADMAP.md`](ROADMAP.md).

---

<a id="contributing"></a>

## Вклад в проект

- В репозитории одна ветка — **`main`**; работаем небольшими логическими коммитами по **Conventional Commits** (`feat:`, `fix:`, `docs:`, ...).
- Перед коммитом: `dotnet build DarkSpace.sln` без предупреждений, `dotnet test` зелёный, `git diff --check` чистый.
- В итогах изменений указываем, **что** сделано, **зачем** и **как проверено**.
- Стиль кода, архитектурные принципы, запреты и Definition of Done — в [`AGENT.md`](AGENT.md).
- Баги и предложения — [GitHub Issues](https://github.com/dpteam/DarkSpaceGodot/issues).

Проектные OpenCode skills лежат в `.opencode/skills/` и подхватываются без установки внешних серверов: `darkspace-godot` (сцены, cockpit/HUD, процедурные визуалы, безопасный запуск по RDP) и `darkspace-replay` (детерминизм, physics-first, replay и проверки снапшотов).

---

<a id="license"></a>

## Лицензия

**MIT** — см. [`LICENSE`](LICENSE). Автор проекта — **DartPower**.

<div align="center">
  <br>
  <sub>«Великий Архитектор сделает бэкап твоей души. Когда-нибудь. Возможно.»</sub>
  <br><br>
  <a href="https://github.com/dpteam/DarkSpaceGodot">Репозиторий</a> ·
  <a href="https://github.com/dpteam/DarkSpaceGodot/releases/tag/nightly">Nightly</a> ·
  <a href="https://github.com/dpteam/DarkSpaceGodot/issues">Issues</a> ·
  <a href="LICENSE">MIT License</a>
</div>
