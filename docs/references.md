# Референсы и лицензии

Локальная папка `refs/` **не коммитится** (см. `.gitignore`) и содержит только исследовательские
материалы. Здесь фиксируется, что именно берётся из каждого источника и на каких условиях.

## Правило

- **Идеи, алгоритмы, математика, компоновка HUD** — можно изучать и переносить в собственной реализации.
- **Код, ассеты, текстуры, модели** — только если лицензия совместима с MIT и соблюдена атрибуция.
- GPL/AGPL-код **не копируется** в этот репозиторий: MIT-проект стал бы производным от GPL.
- Всё, что попадает в `assets/`, пишется заново под Godot Shading Language / C#.

## Космические референсы (клон в `refs/godot/`)

| Репозиторий | Лицензия | Что изучаем | Что не берём |
|---|---|---|---|
| `Zylann/solar_system_demo` | MIT | floating origin/origin shifting, полёт от поверхности до космоса, атмосферные шейдеры, waypoint HUD | текстуры ambientCG, звуки Sonniss, voxel-модуль |
| `fbcosentino/godot-simplified-flightsim` | MIT | модульная модель тяги/топлива, разнесение сил по точкам, g-force, нагрев | аэродинамика крыла (нам не нужна в вакууме) |
| `tiffany352/godot-starlight` | MIT | PSF-рендер звёзд, billboard в clip space, классы звёзд по температуре | готовый аддон целиком (у нас свой sky shader) |
| `RevolNoom/godot_flight_navigation_3d` | MIT | SVO-навигация в свободном 3D (пригодится для AI и посадок) | voxel-объём как основа полёта |
| `gdquest-demos/godot-2d-space-game` | MIT (код) / CC-BY-NC-SA (арт) | экономика добычи, docking-подход, поведение пиратов | любые арт-ассеты |
| `Jummit/space-ship-controller` | MIT | «самолётная» модель разворота, ощущение инерции | прямые силы RigidBody вместо детерминированного ядра |
| `UtMan88/Godot3DFlightControls` | MIT | банк/lean камеры, сглаживание ретикла | Euler-ориентация (у нас кватернионы) |
| `roalyr/GDTLancer-legacy` | **GPL-3.0** | только идеи UI/масштаба | **код и ассеты — запрещено** |

## Шейдеры SpaceEngine (`refs/Shaders0990/`)

Набор GLSL-шейдеров SpaceEngine (141 файл). Часть файлов содержит BSD-3-Clause заголовок
(Vladimir Romanyuk / Cosmographic Software), часть — без заголовка; условия использования
набора в целом неоднозначны.

Поэтому в проекте используется **собственная реализация под Godot**, а из референса берутся
только алгоритмические идеи:

| Наш шейдер | Идея из референса |
|---|---|
| `assets/shaders/star_corona.gdshader` | `corona_plane_proc.glsl`: FBM в полярных координатах, порог + `sqrt` для лучей, спад к краю |
| `assets/shaders/star_surface.gdshader` | `tg_sun_*`: грануляция и лимб-затемнение диска |
| `assets/shaders/planet_surface.gdshader` | `tg_terra_color.glsl`, `tg_gasgiant_color.glsl`: климат по широте, континенты из FBM, полосы газовых гигантов, полярные шапки |
| `assets/shaders/planet_atmosphere.gdshader` | `atmo_common.glh`, `ag_inscatter1.glsl`: фазы Rayleigh/Mie, терминатор, закатное усиление (аналитическая аппроксимация без LUT) |
| `assets/shaders/space_sky.gdshader` | `sky.glsl`, `galaxy_plane.glsl`: звёздное поле по направлению, галактическая полоса, туманность |

Ни один файл не является дословным портом: другой язык шейдеров, другие uniforms, другая
архитектура (нет предвычисленных LUT и текстур шума — только хеш-шум).

## Elite / Frontier

| Источник | Что берём |
|---|---|
| `refs/ELITE1NES` (аннотированный дизассемблер NES Elite) | `MVEIT` (движение вдоль носа), `MVS4` (тангаж/крен), `STARS` (звёздная пыль), `SCAN` (сканер), `QQ23` (рынок) |
| `refs/glfrontier-master` | матрицы/кватернионы, компоновка кокпита, ощущение масштаба |

Оба используются как **источник знаний о поведении**, а не как источник кода.

## Публичные Godot-репозитории для friendslop (проверено 2026-12-14)

Кандидаты на заимствование кода/алгоритмов (не ассетов). Перед переносом — перепроверить
`LICENSE` в конкретной ревизии.

| Репозиторий | Лицензия | Что берём |
|---|---|---|
| [dragthelake/godot-psx-shader](https://github.com/dragthelake/godot-psx-shader) | MIT | PS1-рендер: vertex snapping, affine, dither, 640×480 |
| [wyvernbw/godot-psxlike](https://github.com/wyvernbw/godot-psxlike) | MIT | альтернатива: flat triangle depth, PS1-свет |
| [CodingQuests/godot-multiplayer-starter](https://github.com/CodingQuests/godot-multiplayer-starter) | MIT | архитектурный референс host/join/ready-up/интерполяция |
| [nealholt/space-shooter-3d](https://github.com/nealholt/space-shooter-3d) | MIT | оружие, ракеты, lock-on, seekers — выборочно, ассеты и спорные файлы не брать |
| [goatchurchprime/two-voip-godot-4](https://github.com/goatchurchprime/two-voip-godot-4) | MIT | VOIP: Opus, RNNoise, PTT |
| [thegatesbrowser/godot-multiplayer](https://github.com/thegatesbrowser/godot-multiplayer) | MIT | шаблон client-server + позиционный VOIP |
| [EclipsingLines/GodotSynth](https://github.com/EclipsingLines/GodotSynth) | MIT | процедурный синтез звука |
| [YuriiBishchuk/godot-procedural-synth](https://github.com/YuriiBishchuk/godot-procedural-synth) | MIT | C# DSP без зависимостей (молодой, проверить тестами) |
| [remijean/godot-3d-planet-generator](https://github.com/remijean/godot-3d-planet-generator) | MIT | шейдерные планеты/атмосферы |
| [Rogotch/PlanetConstructor](https://github.com/Rogotch/PlanetConstructor) | CC0 | пиксельные планеты (слои Deep-Fold) |
| [ninetailsrabbit/pixel-space-background-generator](https://github.com/ninetailsrabbit/pixel-space-background-generator) | MIT | seeded 2D-фон меню (4.7.1) |
| [Maaack/Godot-Input-Remapping](https://github.com/Maaack/Godot-Input-Remapping) | MIT | ремап ввода |
| [GodotSteam](https://codeberg.org/godotsteam/godotsteam) | MIT | Steam-лобби, P2P, Voice |
| [3ddelano/epic-online-services-godot](https://github.com/3ddelano/epic-online-services-godot) | MIT | EOS-лобби/P2P/голос |

**Не брать:** GDTLancer (GPL-3.0), SpaceEngine-шейдеры (смешанные/без лицензии), Nakama/WebRTC/
Noray (оверинжиниринг для 2–4 друзей), `AnalogFeelings/godot-psx` dither (NC-ND), репозитории
без `LICENSE`-файла.

## 0x10c (Mojang, отменена) — только идеи

Изучены Wikipedia (ru/en), `minecraft.wiki/w/0x10c`, `archive.org/details/0x10c`, архивы 0x10c.com
и dcpu.com, `github.com/lucaspiller/dcpu-specifications`. Код и ассеты Mojang/0x10c, слитый
прототип и Trillek (LGPL-3.0) **не берём**; спецификация DCPU-16 публична для реализации, но её
текст переписываем своими словами. Свои имена: «Архитектор-16», «Скрижаль-32», «Приход-К».
Идеи для friendslop: детерминированная 16-битная ВМ с фиксированным бюджетом тактов на тик,
memory-mapped периферия, терминал 32×12, дискеты-лут, энергобаланс/перегрев, карточные протоколы
обороны, кооп-головоломка «Аварийный ребут».

## Если добавляешь новый референс

1. Проверь лицензию (`LICENSE`, заголовки файлов) до чтения кода.
2. GPL/AGPL — только идеи, без копирования.
3. MIT/BSD/Apache — можно переносить с сохранением copyright-заголовка.
4. Добавь строку в таблицу выше и укажи, что именно взято.
