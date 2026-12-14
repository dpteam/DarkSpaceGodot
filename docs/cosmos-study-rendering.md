# Исследование контура «Рендеринг» космоса (SpaceEngine-like): Godot 4.7.2, Compatibility / ANGLE

> **Статус:** исследование и дизайн; продакшн-код, существующие шейдеры, сцены и тесты не изменялись.
> Временный зонд `zz_cosren_ring.*` (шейдер + GDScript-сцена) и его PNG-кадры удалены после снятия замеров.
> Единственный добавленный файл — этот документ.
>
> **Стенд замеров:** Windows / RDP, Godot 4.7.2 stable .NET, `--rendering-method gl_compatibility`,
> ANGLE → Direct3D 11 (OpenGL ES 3.0, ANGLE 2.1.1), адаптер `ANGLE (NVIDIA GeForce RTX 2060 SUPER ... D3D11)`,
> `--disable-vsync`, autoload `Ps1Overlay` активен, физический кадр подтверждён `get_image()`: 640×480 и 320×240.

---

## 0. Краткое резюме

1. **Колец планет в проекте нет вообще** — ни данных, ни меша, ни шейдера. «Ring» в коде — это только `TorusMesh`
   станции (`SystemFlightView.cs:468–483`) и тип галактики `GalaxyType.Ring`. Туманность сейчас — декоративный
   член `band * clouds` в `space_sky.gdshader` (5 октав value-noise по направлению луча), без объёма и без
   raymarching; `black_hole.gdshader` (ray marching) в полёт не подключён.
2. **Ray-marched кольца полностью осуществимы и дёшевы.** Прототип-канвас на 640×480 и 320×240 под
   Compatibility/ANGLE скомпилировался без `SHADER ERROR` и дал на RTX 2060 SUPER: **≈0,03–0,04 мс/проход (q1),
   ≈0,05–0,08 мс (q2), ≈0,15–0,16 мс (q3)** на полный экран 640×480 (метод overdraw-стопок 24–32 прохода);
   на 320×240 — ниже шума, ≤0,02–0,07 мс. Это на порядок дешевле существующих тяжёлых шейдеров
   (`clouds_water` 3,6 мс, `fractal_portal` 2,5 мс, `underwater_creature` ~11 мс). Рекомендуемая форма для
   продакшна — **spatial-квад в плоскости кольца** (аналитическое пересечение с лучом, аппаратный depth-тест
   с планетой, не нужно передавать камеру каждый кадр), а не полноэкранный canvas_item.
3. **Объёмы (туманности/пыль):** в Compatibility **нет compute-шейдеров, RenderingDevice, Volumetric Fog, TAA,
   HDR 2D** (подтверждено таблицей рендереров Godot и рантайм-проверкой: `RenderingServer.get_rendering_device() == null`).
   Туманность звёздной системы делается в `shader_type sky` как 3D-FBM луч по направлению (`EYEDIR`) за 2–6 шагов
   с настраиваемым `quality`, а локализованные объёмы (пыль, туман у станции, столбы света) — spatial-прокси-объём
   с `hint_depth_texture` (в spatial он в Compatibility поддерживается) либо Environment Fog (Depth/Height).
4. **Terrain LOD / квадродерево:** GPU-генерация чанков невозможна (нет compute/RenderingDevice), поэтому
   реалистичный путь — **CPU-квадродерево кубической сферы (6 граней-корней) + `ArrayMesh`-чанки 33×33/65×65
   со «юбками» (skirts)**, кэш мешей, бюджет построек на кадр, детерминированный шум в `src/Core`.
   Для системного масштаба (R = 0,012–0,24 SU, подход к планете на `R + 0,01 SU`) **достаточно уровней L = 3–4**
   (33×33), чтобы шаг вершины был ~1–4 логических пикселя 640×480; «1 мм/пиксель» в системном масштабе
   недостижимо и не нужно (1 px ≈ 10⁻⁴ SU ≈ десятки–сотни км), а в посадочных сценах (отдельный масштаб) реалистичная
   цель — сантиметры–метры на пиксель, остальное добирается аналитической нормалью в фрагменте.
   Полноэкранный ray-marched рельеф (`landing_*`) — только для посадочных вставок/фонов/фото, не для геймплея.
5. **Аналитические производные шума уже используются** в 7 шейдерах (`landing_barren`, `landing_coast`,
   `landing_sand`, `aurora_polar_scene`, `rover_camera_lunar`, `clouds_water_daynight`), но нормали в большинстве
   из них всё ещё считаются конечными разностями (4–6 лишних вызовов шума). Нужен общий `noise + gradient`
   хелпер и постепенная замена нормалей; в шейдерах планет (`planet_*`, `barren`, `ice`, `earthlike_*`, `gas_giant_*`)
   аналитических нормалей пока нет — нормали либо геометрические, либо конечные разности (`barren_planet`).

---

## 1. Аудит текущего состояния

### 1.1. Ограничения Compatibility (Godot 4.7.2), важные для контура

Официальная таблица «Overview of renderers» (docs.godotengine.org, раздел Feature comparison) + наша проверка
в рантайме 4.7.2 (`gl_compatibility`, ANGLE):

| Возможность | Compatibility | Следствие для космоса |
|---|---|---|
| Compute shaders | **Нет** | Генерация чанков/шумов только CPU или vertex/fragment shader |
| RenderingDevice access | **Нет** (`get_rendering_device() == null` — подтверждено) | Никаких GPU-буферов, RD-шейдеров, `SubViewport` compute |
| Volumetric Fog | **Нет** | Туман/пыль — только шейдерами или Environment Fog (Depth/Height) |
| TAA / FXAA / SMAA / MSAA 2D | **Нет** | Джиттер и мелкий шум только детерминированный (хэш пикселя), не временной |
| HDR 2D / HDR output | **Нет**, цвет RGBA8 LDR | Тонмаппинг и гамма — внутри шейдера, дизеринг обязателен |
| Depth precision | 24-bit, без reverse Z | Near = 0,01, Far = 40 000 в `SystemFlightView` — уже на пределе |
| Depth texture / screen texture | **Да** (в spatial — оба; в canvas_item — только screen) | Объёмы с глубиной сцены — в spatial; canvas_item глубину сцены не читает |
| Fog (Depth/Height) | **Да** | Дешёвый туман для посадочных 3D-сцен |
| Glow, tonemap, custom fullscreen quad | **Да** | Пост-эффекты возможны |
| Производные `dFdx/dFdy/fwidth` | **Да** (GLES 3.0) | Доступны во fragment, но для нормалей рельефа это компромисс (см. §4.5) |

Проверка 4.7.2 в рантайме (временный зонд, вывод):

```text
adapter=ANGLE (NVIDIA, NVIDIA GeForce RTX 2060 SUPER ..., Direct3D11 vs_5_0 ps_5_0, D3D11-32.0.15.9186)
api=OpenGL ES 3.0 (ANGLE 2.1.1 git hash: aaebda1c5a40)
method=gl_compatibility rd_is_null=true window=(640, 480) visible_rect=(640.0, 480.0)
```

> Важно про `stretch=canvas_items` (см. также `docs/portal-transition-feasibility.md`): логический viewport —
> 640×480, но физический рендер в интерактивном окне RDP — **1200×900** (масштаб 1.875), а при `--write-movie` —
> апскейл 1280×960. Полноэкранный `canvas_item`-реймарч считается по **физическим** пикселям, если не рендерить
> его в `SubViewport` 320×240/640×480. Это ещё один аргумент за spatial-квад колец (шейдится только площадь кольца).

### 1.2. Карта шейдеров

Все шейдеры — в `assets/shaders/`; общая библиотека — `assets/shaders/lib/common.gdshaderinc`
(хэши `ds_hash11/12/13/22/32/42`, value-noise `ds_noise1/3`, `ds_fbm2/3`, палитра `ds_pal`, тонмаппинг `ds_aces/ds_tonemap`,
`ds_sstep`, `ds_rot`). **Производных шума в `common.gdshaderinc` нет.**

Обозначения: `C` — `shader_type canvas_item` (полноэкранный, обычно ColorRect/SubViewport), `S` — `spatial`
(на `MeshInstance3D`), `Sky` — `shader_type sky`.

#### Планетные сферы (spatial)

| Шейдер | Режим | Техника | Цена/особенности | Где подключён |
|---|---|---|---|---|
| `planet_surface.gdshader` | S, lit (burley/GGX) | 3D value-noise FBM/ridged по объектной нормали, вода/облака/лёд | fallback-тип; нормаль геометрическая | `SystemFlightView` (default) |
| `barren_planet.gdshader` | S, lit | 3×3×3 кратеров (2–4 октавы, `crater_quality`), FBM; **нормаль — возмущение конечными разностями** | q2 ≈ 81 hash33 + ~243 на нормаль | Rocky / Desert |
| `ice_planet.gdshader` | S, lit | FBM/ridged по направлению, облака, трещины | ~90 value-noise/пиксель (тяжёлый) | Ice |
| `earthlike_ocean.gdshader` | S, unshaded | 3D-FBM континенты с доменным искажением, биомы, облака (Spiral), волны: градиент 2-окт. 3D-FBM по 3 выборкам, блик, rim-атмосфера | quality 0..2; q2 = 160 `ds_hash13`/пиксель | Oceanic |
| `earthlike_planet.gdshader` | S, unshaded | 2×2 континенты FBM (jungle) | 6–10 вызовов FBM | Jungle |
| `gas_giant_storm.gdshader` | S, unshaded | 9 полос-варпов + палитра, шторм | средняя | GasGiant |
| `gas_giant_planet.gdshader` | S, unshaded | 4-окт. периодический FBM + 3 итерации варпа | ~240 `ds_hash13`/пиксель (q3) | не подключён |
| `boiling_planet.gdshader` | S, unshaded | FBM + ridged (лава), 250 шагов референса свёрнуты | ~112 `ds_hash13` | Volcanic |
| `planet_atmosphere.gdshader` | S, unshaded, blend_add, depth_draw_never | оболочка 1.05R: аналитический Френель + фазы Rayleigh/Mie + терминатор/закат | **без raymarch и LUT**, 1 проход | дочерний `SphereMesh` 48×24 у планет с водой/облаками |
| `planet_background.gdshader` | C, blend_mix | фон главного меню: 2D-сфера + FBM-континенты, облака, ореол; есть «туманность» как 2D-слой | 2D-псевдо-3D, без колец | `MainMenu.tscn` |

#### Звёзды и небо

| Шейдер | Режим | Техника | Примечание |
|---|---|---|---|
| `space_sky.gdshader` | Sky | фон-градиент + галактическая полоса (`band`) × `fbm(dir*3.1+seed)` (5 окт. value-noise) + 2 хэш-сетки звёзд | **туманность — не объём, а модуляция полосы**; `ProcessMode=Realtime`, `RadianceSize=256` |
| `aurora_sky.gdshader` | Sky | полярное сияние: 20 итераций `tri_noise2d` (5 окт.) + звёзды + galaxy haze | для звёзд класса M |
| `star_surface.gdshader` | S, unshaded | лимб-затемнение + грануляция (3D noise) | звезда в полёте |
| `star_corona.gdshader` | S, unshaded, blend_add, depth_draw_never, cull_disabled | билборд-квад `coronaSize = 6R`: лучи на FBM (SpaceEngine-подобный `corona_plane_proc`) | дочерний квад звезды |
| `star_plasma.gdshader` | C | плазма: `plasma_snoise` + `star_sample` (8 `ds_noise3`: FBM + warp) | библиотечный, не подключён |
| `star_chromosphere.gdshader` | C | хромосфера: 3 слоя `noiseSphere` + 7 слоёв `noiseSpace`, кольцевые лучи | библиотечный, не подключён |

#### Полноэкранные сцены/прототипы (canvas_item)

| Шейдер | Техника | Ray marching? | Примечание |
|---|---|---|---|
| `black_hole.gdshader` | аккреционный диск + тор-ореол + искривление луча (`warp_strength`), звёзды | **Да**: 12/20/32/48 шагов (q1..4); шум (`ds_noise3` 2–3 вызова) только на пересечении плоскости диска | не подключён к `SystemFlightView`; свой orbit-камера; бюджет ≤ 15 `ds_noise3`/пиксель |
| `atmosphere_daynight.gdshader` | атмосфера день/ночь: аналитическое однократное рассеяние, солнце/луна/затмение, звёзды | Нет (аналитика ~6–10 noise/пиксель) | сцена-фон, не подключён |
| `clouds_water_daynight.gdshader` | океан + объёмные облака (марш по сферической оболочке 12/20/32 шага, 2+2 световых шага); нормали волн — `noised2` с **аналитическими производными** | Да (облака) | 30–60 шумов на облачный пиксель; **замер 3,6 мс** 640×480 (q2) |
| `clouds_ocean_scene.gdshader` | облака 2/3/5 выборок + океан (`mapWater`, конечные разности) | Нет полного марша, 2–3 шага смещения | q1..3, ~33–35 вызовов шума на пиксель |
| `aurora_polar_scene.gdshader` | рельеф (fbmM 8 окт. + fbmH 12 окт.) + аврора 12/24/40 слоёв + звёзды | **Да**: 24/40/64 шага + хвост 16/10/6; **нормаль — 4× конечные разности fbmH (48 noise_d = 192 хэша)** | шум с аналитическими производными (`noise_d`), но нормаль не через них |
| `underwater_scene.gdshader` | рельеф дна (fBm 4 окт.), каустика, god rays, пузырьки | **Да**: 20/32/48 шагов, нормаль конечными разностями | ~50–100 sin/cos + до 4600 хэшей |
| `underwater_creature.gdshader` | SDF-рыбка + сетка пузырьков | **Да**: SDF 48/72/96 шагов + пузырьки 32/48/64; нормаль — тетраэдр 4 тапа; тени 8/12/16 | **замер ~11 мс** |
| `landing_*.gdshader` (8 шт.) | посадочные ландшафты: `sand`, `red`, `moon`, `mountain`, `forest`, `coast`, `barren`, `descent` | Да (кроме `descent` — аналитическая сфера): 16–72 шага, нормали конечными разностями (в `sand`/`barren`/`coast` есть шум с производными) | библиотечные, в сценах не подключены |
| `rover_camera_lunar.gdshader` | лунный ровер + HUD-миникарта | Да: 48/72/100 шагов; `noised` с аналитическими производными для высоты, но `NormalAtPos` — 3× конечные разности | библиотечный |
| `planet_battle_prototype.gdshader` | рельеф-канбон + враг + HUD | Да: 32/52/76 шагов, нормаль 4 тапа | библиотечный |
| `water_ocean.gdshader`, `water_coast_fill.gdshader` | вода/берег: марш волн, `fbm` 10 окт., тени 6–8 шагов | Да (локальный марш) | библиотечные |
| `fractal_portal*.gdshader` | фрактальный портал (Menger) | Да (Menger-марш) | `WarpOverlay`; **замер 2,5 мс** для `fractal_portal` |
| `warp_tunnel`, `conduit_tunnel` | туннели/фон | Нет | HUD-фоны |
| `ps1_postprocess.gdshader` | пикселизация (pixel_size=2), квантование 14 уровней, Bayer 4×4, скан-линии, виньетка | Нет | autoload, слой 100 |

Фактически в рантайме из `src/` и `.tscn` загружаются только: `planet_background`, `fractal_portal`, `conduit_tunnel`,
`space_sky` / `aurora_sky`, `star_surface`, `star_corona`, `planet_atmosphere`, `gas_giant_storm`, `earthlike_ocean`,
`earthlike_planet`, `boiling_planet`, `ice_planet`, `barren_planet`, `planet_surface`, `ps1_postprocess`. Остальные —
библиотека/стенды (проверено grep по `gdshader` в `src/` и `*.tscn`).

### 1.3. Где сейчас кольца и туманности

- **Кольца планет — отсутствуют.** В `src/Core` нет полей/данных о кольцах (`PlanetData` — `Name, Type, Gravity,
  Atmosphere, TemperatureCelsius, HasLife, HasAggressiveFauna, HasFlora, Resources, Description, Seed`);
  в `SystemFlightView.BuildScene()` создаются только `SphereMesh` планеты (48×24), сфера атмосферы 1.05R и станция.
  Единственное «кольцо» — полигональный `TorusMesh` (`Rings=48, RingSegments=12`) вращающейся станции
  (`SystemFlightView.cs:468–483`). Космические кольца = «нет».
- **Туманности — только 2D-декорация в `space_sky`**: `band * fbm(dir*3.1 + seed)` (5 окт. value-noise, 40 хэшей
  `ds_hash13` на пиксель неба) + `nebula_color`; в `aurora_sky` — слабая галактическая дымка (`galaxy_haze`);
  в `planet_background` — 2D-слой фона меню. Объёмного марша, поглощения/эмиссии, зависимости от положения камеры
  или звезды внутри туманности нет. `black_hole.gdshader` (единственный космический объёмный марш) — отдельный
  canvas_item со своей камерой и не подключён к полёту; звёзды класса `BlackHole` в `SystemFlightView` используют
  обычное `space_sky` и не добавляют свет (OmniLight не создаётся), т.е. визуал ЧД в полёте сейчас отсутствует.

### 1.4. Аналитические производные шума: что уже есть

| Шейдер | Функция шума с производными | Где используется | Нормаль |
|---|---|---|---|
| `landing_barren_terrain` | `bt_noised` (value-noise, квинтика, `vec3(value, d/dx, d/dy)`, 4 хэша) | эрозийный FBM (`d = pow(abs(n.yz), zz)`), bump-градиент | рельеф — 4 конечные разности; bump — аналитический градиент |
| `landing_coast_terrain` | `coast_noised` (аналитические производные) | `fbmabs`, `terrainIq` (эрозия через `d += n.yz`) | рельеф/камни — конечные разности |
| `landing_sand_terrain` | `sd_grad_noise`, `grad()` (аналитическая производная волны ряби) | bump ряби (`bump_strength`) | рельеф — 4 тапа; рябь — аналитика |
| `aurora_polar_scene` | `noise_d` (квинтика, `vec3(n, df)`) | `terrain_fbm` накапливает `df`, эрозийная форма fbmM/fbmH/fbmL | **конечные разности fbmH** (4 вызова × 12 окт. = 48 `noise_d`) — главная цена кадра |
| `rover_camera_lunar` | `rc_noised` (квинтика) | `HeightAtPos` (3 окт., эрозия) | `NormalAtPos` — 3× `HeightAtPos` (36 хэшей) |
| `clouds_water_daynight` | `noised2` (value + производные) | `wave_fbm` → нормаль волн | аналитическая (через производные) |
| `landing_red_terrain` | `noise_gradient_1` (2D gradient noise) | цвет/градиент | конечные разности |
| `common.gdshaderinc` | — | — | производных нет |

Итог: приём в проекте уже освоен, но **не унифицирован** и не применён к планетным spatial-шейдерам и к
большинству нормалей рельефа. Готовых 3D-производных (для сфер/кубической сферы) нет.

### 1.5. `SystemFlightView.cs`: как сейчас устроены планеты, свет и масштаб

- **Масштаб** (`src/Core/Systems/Orbital/SystemScale.cs`): радиусы планет 0,012 SU (Rocky) … 0,24 SU (GasGiant),
  0,07 (Ice), 0,025 (Oceanic), 0,022 (Jungle), 0,018 (Exotic/Toxic), 0,016 (Radioactive), 0,015 (Volcanic),
  0,014 (Desert); звезда 0,6 (M) … 3,0 (O), ЧД/нейтронная 0,05 SU; станция 0,006 SU; орбиты от 200 SU
  геометрически ×1.4 до 9000 SU. Радиус стыковки с планетой = `R + 0,01 SU` (`DockingMargin`).
- **Камера**: `Fov = 78°`, `Near = 0.01`, `Far = 40000` (комментарий в коде: `Near = 0.001` ломает depth-точность
  в Compatibility/ANGLE), позиция — в носу корабля с микродрожью, `GlobalTransform` пересчитывается каждый кадр.
- **Floating origin**: корабль в начале координат; `UpdatePlanets()` вычитает позицию корабля из позиций тел
  **в double** и только потом переводит в `float` (`ToGodot(Vector3D)`), ставит `Position` узлам планет/станции/звезды.
- **Свет**: отдельного `DirectionalLight3D` и теней нет. У звезды — `OmniLight3D` (`OmniRange=20000`,
  `Attenuation=0.4`) для spatial-материалов (lit-планеты, станция, пыль). Планетные unshaded-шейдеры и атмосфера
  получают `sun_direction` (мировое направление на звезду, `Normalized()`) юниформом каждый кадр
  (`UpdatePlanets`: `sun_direction = (starRelative - position).Normalized()`). Терминатор и тени планет считаются
  в шейдерах, не движком.
- **Планеты**: `SphereMesh 48×24` c `MaterialOverride`; тип → шейдер (`CreatePlanetMaterial`): GasGiant →
  `gas_giant_storm`, Oceanic → `earthlike_ocean`, Jungle → `earthlike_planet`, Volcanic → `boiling_planet`,
  Ice → `ice_planet`, Rocky/Desert → `barren_planet`, иначе `planet_surface`. `planetSeed = WorldSeed % 7919 + i*13.37`
  (при этом у `PlanetData` есть собственный `Seed` — для колец/рельефа лучше брать `SeedHelper.Derive(planet.Seed, ...)`).
- **Атмосфера**: дочерний `SphereMesh` 1.05R (48×24) с `planet_atmosphere.gdshader`, если `HasWater || Clouds > 0.15`;
  `sun_direction` обновляется в том же цикле. `CastShadow = Off`.
- **Звезда**: `SphereMesh 64×32` (`star_surface`), дочерний `QuadMesh` короны (`star_corona`, `coronaSize = 6R`),
  дочерний `OmniLight3D` (кроме `BlackHole`).
- **Небо**: `Sky` с `ShaderMaterial` (`space_sky` или `aurora_sky` для M), `RadianceSize = Size256`,
  `ProcessMode = Realtime`; `Environment`: `BGMode.Sky`, ambient = Color (0.18,0.20,0.28)×0.45, `TonemapMode.Filmic`.
  Небо фактически даёт только фон: PBR-шейдеры (barren/ice/planet_surface) используют ambient Color + OmniLight,
  unshaded — сами. Радиационная карта 256×256×6 пересчитывается в Realtime без прямой нужды (если ambient — Color).
- **Кольца**: `AddChild(mesh)` планеты; удобное место для кольца — дочерний `MeshInstance3D` в локальных
  координатах планеты (унаследует floating-origin позицию).
- **HUD**: `CanvasLayer` «Hud» (слой 1), `Ps1Overlay` — autoload на слое 100; `WarpOverlay` — на 90.

### 1.6. Выводы аудита (разрывы)

| Область | Сейчас | Нужно для видения |
|---|---|---|
| Кольца | нет | процедурные данные + ray-marched spatial-шейдер |
| Туманности | 2D-полоса в sky | 3D-объём в sky-шейдере + локализованные объёмы |
| Атмосферы | аналитическая оболочка, fastexp-Френель | оставить для дальних планет; для посадки — объём позже |
| Рельеф | `SphereMesh 48×24` + кратеры в шейдере; полноэкранные `landing_*` в запасе | cube-sphere quadtree чанки + GPU-микродеталь |
| Нормали | конечные разности (в основном) | аналитические производные шума (значение+градиент) |
| ЧД | canvas_item не в сцене | sky-версия линзирования/диска или canvas-оверлей слоя 90 |
| Производительность | часть шейдеров уже тяжёлая (creature ~11 мс) | quality-пресеты, spatial вместо fullscreen где можно, SubViewport 320×240 |

---

## 2. Ray-marched кольца планет

### 2.1. Математическая модель (тонкий диск + плита)

Локальные координаты кольца: начало — центр планеты, плоскость кольца — XZ (`y = 0`), единица длины —
радиус планеты `R` (планета — сфера радиуса 1). Кольцо — аннулус `r ∈ [R_in, R_out]` (типично 1,2–2,4 R)
толщиной `|y| ≤ h` (`h ≈ 0.005–0.02 R`; реально кольца в 10⁷ раз тоньше радиуса, но для картинки нужна
конечная плита, иначе луч с ребра не даёт перспективного утолщения).

1. **Луч**: `ro` — камера в локальных координатах кольца; `rd = normalize(...)` из `UV`, базиса камеры, `tan(fov/2)`
   и `aspect` (в spatial-шейдере — из мировых координат фрагмента, см. §2.2).
2. **Окклюзия планетой (аналитика)**: пересечение луча со сферой радиуса 1 (`b = dot(ro, rd)`,
   `c = dot(ro,ro) - 1`, `tp = -b - sqrt(b² - c)` при `b² ≥ c`, `tp > 0`). Кольцо рисуется только до `tp`.
3. **Плита**: если `|rd.y| > ε`, `t_a = (-h - ro.y)/rd.y`, `t_b = (h - ro.y)/rd.y`;
   отрезок `[max(min(t_a,t_b),0), min(max(t_a,t_b), tp)]`. Для луча, параллельного плоскости (`|rd.y| ≤ ε`),
   кольцо либо пропускается, либо трактуется как оптически тонкая линия (при `|ro.y| ≤ h`).
   При `|rd.y| → 0` длина пути сквозь плиту растёт как `2h/|rd.y|` → **перспективное утолщение и рост
   непрозрачности к ребру кольца возникают автоматически** (физически верно).
4. **Плотность** `ρ(p.xz)` (`p` — точка в плоскости кольца):
   - радиальный профиль `ρ_r(u)`, `u = (r - R_in)/(R_out - R_in) ∈ [0,1]`: плавные края
     (`smoothstep(0,0.05,u) * (1 - smoothstep(0.92,1,u))`), полосы-ринглеты (`1 + a·sin(u·k1)·sin(u·k2)`),
     **щели** — вырезы `1 - depth·(1 - smoothstep(0, w, |u - u_gap|))` (щели Кассини/Энке и т.п.
     3–5 штук с разной шириной/глубиной);
   - **сгустки/неоднородность**: 3D value-noise `ds_noise3(vec3(p.x·f1, seed·a, p.y·f1))` (2-я октава на
     `quality ≥ 2`), множитель `clamp(0.42 + 0.90·n1 + 0.30·(n2-0.5), 0, 2)`; `seed` входит в свободную
     координату 3D-шума — детерминированно и без затрат на 2D-поворот;
   - опционально спиральные волны плотности: модуляция аргумента шума азимутом/радиусом (несколько октав
     синусов — дёшево).
5. **Оптическая толщина**: интегрируем вдоль отрезка `[t0, t1]` `N` шагами (или 1 шагом для дальнего LOD):
   `dτ = ρ·τ_v·dt/(2h)`, где `τ_v` — вертикальная оптическая толщина (юниформ, 0,2–1,0);
   `α = 1 - exp(-dτ)`, `T *= (1-α)`; фронт-то-бэк, ранний выход при `T < 0.02`. Джиттер шага —
   детерминированный хэш пикселя (не `TIME`): без TAA временной джиттер «кипит».
6. **Освещение (однорассеяние + приближение многократного)**:
   - `μ = dot(rd, sunN)`; фаза — смесь Хеньи-Гринштейна: вперёд `g ≈ 0.6–0.75` (мелкая пыль, сильное
     forward-scatter при взгляде на звезду сквозь кольцо), назад `g ≈ -0.3…-0.4` (крупные глыбы,
     opposition surge), плюс изотропный член `~0.35` как замена многократного рассеяния в плотных полосах;
     нормировка на `4π` (в прототипе `phase_mix`).
   - **тень планеты**: точка `P` в тени, если луч `P + s·sunN` пересекает сферу радиуса 1: `b = dot(P, sunN) > 0`,
     `closest = |P - sunN·b|`; мягкая полутень `smoothstep(1 - pen, 1 + pen, closest)` радиуса
     `pen = 0.012·b` (угловой радиус звезды; для PS1 можно слегка преувеличить до 0.015–0.02 — читаемее).
   - **самозатенение кольца**: вертикальная оптическая толщина в направлении солнца
     `τ_sun = τ_v · (Σ ρ(P.xz + s_i·sun_xz)·Δs) / max(|sunN.y|, 0.05)`; `s_i` — 1/2/4 отсчёта в плоскости
     (шаг ~0.24 R); `sh_ring = exp(-τ_sun)`. Даёт тёмную полосу за плотными частями и «просвет» с ночной
     стороны — главный признак настоящего кольца. Тап самозатенения берёт только 1-ю октаву (дешевле).
   - цвет колец: `mix(ring_color_b, ring_color_a, clamp(u + 0.15·(ρ-0.7),0,1))`; можно 3 тона (лёд/пыль/порода).
   - (опционально, позже) тень кольца на планете: в планетный шейдер добавить 2–3 тапа плотности по
     направлению на солнце в плоскости кольца; сейчас в объём работ не входит.
7. **Композит**: для spatial-квада — `COLOR = vec4(rgb_premult, alpha)` или `ALBEDO/EMISSION/ALPHA`:
   `rgb_acc = Σ T·α·light`, `alpha_acc = 1 - T`; `COLOR = vec4(rgb_acc, alpha_acc)` при `blend_mix`
   не-premultiplied — нужно делить `rgb_acc/alpha_acc` либо использовать `blend_premul_alpha`
   (в Godot canvas_item есть `render_mode blend_premul_alpha`; для spatial проще `ALBEDO = rgb_acc,
   ALPHA = alpha_acc` с `blend_mix` — тогда цвет умножается на альфу ещё раз; корректный вариант:
   `ALBEDO = rgb_acc / max(alpha_acc, 1e-4)`, `ALPHA = alpha_acc`, либо `render_mode blend_premul_alpha`).
   Для полноэкранного варианта — `col = rgb_acc + bg·T`.

### 2.2. Техника A (рекомендуется): spatial-квад в плоскости кольца

**Как устроено.** `MeshInstance3D` с `QuadMesh` размером `2·R_out` (в локальных единицах кольца) — это
геометрический носитель, лежащий ровно в плоскости кольца; вся визуальная часть рисуется во фрагменте:

- `shader_type spatial; render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;`
  (или `blend_premul_alpha` — см. выше).
- **Луч из камеры через фрагмент** (без юнифоров камеры!):
  ```glsl
  // fragment(): VERTEX — позиция фрагмента во view-space (spatial built-in);
  // INV_VIEW_MATRIX — view→world. Камера в мировых координатах = INV_VIEW_MATRIX[3].xyz.
  vec3 world_pos = (INV_VIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
  vec3 world_ray = normalize(world_pos - INV_VIEW_MATRIX[3].xyz);
  // Переход в локальные координаты кольца (планета радиуса 1 в начале, плоскость XZ):
  mat4 inv_model = inverse(MODEL_MATRIX);
  vec3 ro = (inv_model * vec4(INV_VIEW_MATRIX[3].xyz, 1.0)).xyz;
  vec3 rd = normalize((inv_model * vec4(world_ray, 0.0)).xyz);
  ```
  `MODEL_MATRIX` можно передать как varying из `vertex()` (в fragment он недоступен как varying —
  `mat4` varying допустим в Godot 4, либо использовать `inverse(MODEL_MATRIX)` в `vertex()` и передать `inv_model`
  как `varying mat4`). Вариант без `inverse()`: считать в мировых координатах и передать плоскость/центр/радиус
  юниформами (`ring_center` = позиция планеты относительно камеры, `ring_normal` = ось кольца, `ring_right`,
  `ring_radius = R`, обновляются из C# раз в кадр — их всего 3–4, дешевле, чем `inverse(mat4)` на пиксель).
- **Почему spatial, а не canvas:**
  1. **Аппаратный depth-тест**: там, где планета ближе плоскости кольца, фрагменты квада за планетой отсекаются
     глубиной (планета — непрозрачный `SphereMesh` в том же проходе, кольцо рисуется после непрозрачных).
     Где кольцо ближе планеты — квад проходит depth-тест и альфа-блендится поверх. Это даёт корректное
     перекрытие «кольцо за планетой / перед планетой» без чтения глубины в canvas_item (в canvas_item
     `hint_depth_texture` недоступен). Аналитическая сфера в шейдере всё равно нужна: луч может пересечь
     аннулус за планетой, хотя сам квад в точке пересечения луча с плоскостью окажется перед планетой?
     Нет — точка пересечения луча с плоскостью и есть точка квада; если она за планетой, depth-тест её
     отсечёт. Аналитическая сфера нужна для отсечения кольца, когда луч сначала попадает в планету, а
     плоскость кольца пересекает уже за ней (квад за планетой — depth-тест отсекает), и для границы
     «за квадом» (лучи, пересекающие плоскость вне квадрата, кольца не содержат). Т.е. в spatial-варианте
     аналитическая сфера — страховка на случай квада, выступающего за силуэт, и для самозатенения.
  2. **Не нужно передавать камеру** каждый кадр (луч берётся из встроенных матриц) — работает в любом
     `Camera3D`, включая экран карты/`SubViewport`.
  3. **Шейдятся только пиксели кольца** (квад проецируется в область кольца), а не весь экран.
  4. Меньше проблем с порядком отрисовки canvas-слоёв и HUD: кольцо — обычный 3D-объект под HUD.
- **Геометрия/иерархия в `SystemFlightView`:** кольцо — дочерний `MeshInstance3D` планеты (`mesh.AddChild(ring)`),
  `Position = Vector3.Zero`, `Basis` = наклон оси (например, `Basis.FromEuler(new Vector3(tiltX, 0, tiltZ))`),
  `Scale = Vector3.One * R` (R — радиус планеты в SU, чтобы шейдер работал в единицах «радиус планеты = 1»),
  либо `QuadMesh.Size = new Vector2(2*rOut, 2*rOut)` и `Scale = R`. `CastShadow = Off`, `ExtraCullMargin`
  не нужен (`custom_aabb` можно не задавать — квад не больше 4.8R). Планета остаётся `SphereMesh 48×24`
  с текущим шейдером; кольцо наследует floating-origin позицию планеты автоматически.
- **Юниформы spatial-кольца** (минимум):
  `seed`, `inner_radius` (в R), `outer_radius` (в R), `tau_vertical`, `ring_color_a/b`, `sun_direction`
  (мировое направление на звезду — как у планет, `Vector3`), `sun_color` (цвет звезды), `planet_radius = 1`
  (если квад не масштабируется), `ring_plane_normal`/`ring_axis` (если считать в мировых координатах),
  `ring_rotation` (медленный доворот/дифференциальное вращение от `SimTime` — детерминированно),
  `quality : hint_range(1,3) = 2`, `density_scale`, `planet_occlusion` (вкл/выкл, по умолчанию вкл).
- **Освещение**: `sun_direction` уже обновляется для планет в `UpdatePlanets`; для кольца обновлять там же
  (`ringMaterial.SetShaderParameter("sun_direction", (starRelative - position).Normalized())`).
  Тень планеты и самозатенение считаются в шейдере; `planet_radius` в модели = 1, поэтому ничего больше не нужно.
- **Противопоказания/нюансы spatial:** прозрачный объект рисуется после непрозрачных; станция/корабль,
  прозрачные/непрозрачные объекты между камерой и кольцом: непрозрачные (станция) перекроют кольцо по depth
  корректно, если их глубина ближе; другие прозрачные объекты (корона звезды, пыль) могут сортироваться
  по центру AABB — для колец это редко заметно (кольцо одно на планету), при необходимости
  `SortingOffset`. При полёте сквозь плоскость кольца камера пересекает квад — `cull_disabled`, `depth_draw_never`,
  и шейдер должен корректно работать при `ro.y ≈ 0` (см. §2.7).

### 2.3. Техника B: полноэкранный canvas_item (проверено прототипом)

- `ColorRect` на весь экран в `CanvasLayer` (слой ниже HUD, например 2, или 90 как у `WarpOverlay`).
- Камера передаётся юниформами (в локальных координатах кольца): `cam_pos`, `cam_right`, `cam_up`, `cam_fwd`,
  `tan_half_fov`, `aspect`; C# каждый кадр считает `invRingBasis * (cam.global_position - planetPos)`,
  `invRingBasis * cam.basis.{x,y,z}`, `tan(deg_to_rad(cam.fov)/2)`, аспект. Или пробрасывать `inv_view`/`proj`
  матрицы. В прототипе использовались именно векторы — 7 `SetShaderParameter` в кадр.
- Луч: `ndc = vec2(UV.x*2-1, 1-UV.y*2)` (UV идёт сверху вниз!); `rd = normalize(cam_right·ndc.x·aspect·tan +
  cam_up·ndc.y·tan + cam_fwd)`.
- Фон: если нужен «самодостаточный кадр» (фон меню/сцена/фото) — рисуем звёзды и планету-сферу в шейдере
  (как в прототипе). Если нужен оверлей поверх 3D-сцены — вывод `vec4(rgb_premul, alpha)` только для кольца
  и аналитическое отсечение по сфере планеты (кольцо за планетой → alpha 0), чтобы планета осталась видна
  из 3D-прохода. Но без чтения глубины canvas_item не перекроет кольцом станцию/другой корабль, и при
  физическом рендере 1200×900 (см. §1.1) считает весь экран, а не только кольцо.
- Плюсы canvas: полный контроль над композитом (можно совместить кольцо, туманность, планету в одном проходе,
  как в `black_hole`/`planet_background`); идеально для фона меню, экрана системы в `SubViewport` 320×240,
  посадочных/сюжетных вставок, «фоторежима» с одной планетой. Минусы для полёта: ручная передача камеры,
  нет глубины сцены, полная стоимость экрана (×1.875 физических пикселей под RDP), порядок слоёв с HUD.

### 2.4. Сравнение техник

| Критерий | A: spatial-квад (рекомендуется) | B: canvas_item fullscreen |
|---|---|---|
| Передача камеры из C# | не нужна (матрицы движка) | 7+ юнифоров каждый кадр |
| Перекрытие планетой (3D) | аппаратный depth + аналитика | только аналитика сферы в шейдере |
| Перекрытие станцией/др. 3D | аппаратный depth | нет (нет depth в canvas_item) |
| Стоимость | только пиксели квада (≈10–40% экрана) | весь физический экран (1200×900 под RDP) |
| Слои/HUD | обычный 3D под HUD | нужно выбирать слой (2..90) |
| Совместимость | проверена экосистема spatial (уже есть `planet_atmosphere`, `star_corona`) | проверена прототипом |
| Когда выбирать | полёт, карта, любой 3D-вид | фон меню, посадочная вставка, `SubViewport`-сцена, фото |
| Риски | прозрачная сортировка, `inverse(mat4)`/матрицы в fragment | нет глубины, физическое разрешение, порядок слоёв |

### 2.5. Прототип: что именно проверено (и удалено)

Временные файлы: `zz_cosren_ring.gdshader` (canvas_item, 250 строк: профиль с 4 щелями, 1–2 окт. шума,
самозатенение 1/2/4 тапа, тень планеты с полутенью, фаза HG-смесь, сфера-планета + звёзды-заглушка) и
`zz_cosren_ring.gd/.tscn` (камера `Fov=78°`, орбита вокруг наклонённого кольца `R_in=1.22`, `R_out=2.35`,
`slab_half=0.012`, `vertical_tau=0.55`, `seed=3`; 10 конфигураций + 2 кадра `get_image()`). Удалены.

Результаты (Compatibility / ANGLE D3D11, RTX 2060 SUPER, `--disable-vsync`, тёплые 12 кадров, p50/p95):

| Конфигурация (640×480, физический кадр 640×480) | avg, мс | p50 | p95 |
|---|---|---|---|
| выключено (фон, 0 квадов) | 0.70 | 0.68 | 0.91 |
| q1, 1 проход | 0.85 | 0.85 | 0.96 |
| q2, 1 проход | 0.91 | 0.89 | 1.11 |
| q3, 1 проход | 1.03 | 0.93 | 1.61 |
| q2 × 8 проходов (overdraw-стопка) | 1.45 | 1.42 | 1.82 |
| q2 × 24 | 2.19 | 2.21 | 2.40 |
| q1 × 24 | 1.73 | 1.70 | 2.06 |
| q3 × 24 | 4.60 | 4.57 | 4.76 |
| q2 × 32 | 3.24 | 3.07 | 4.91 |
| выключено повторно | 1.09 | 1.05 | 1.89 |

| Конфигурация (320×240, физический кадр 320×240) | avg, мс | p50 | p95 |
|---|---|---|---|
| выключено | 0.72 | 0.72 | 0.78 |
| q1 / q2 / q3, 1 проход | 0.98 / 0.94 / 0.98 | — | — |
| q2 × 24 / × 32 | 1.12 / 1.41 | 1.12 / 1.30 | 1.26 / 1.54 |
| q1 × 24 | 0.95 | 0.95 | 1.08 |
| q3 × 24 | 2.31 | 2.32 | 2.49 |

Оценка стоимости прохода по наклону (overdraw-стопки, вычитая фон): **640×480: q1 ≈ 0.03–0.04 мс,
q2 ≈ 0.05–0.08 мс, q3 ≈ 0.15–0.16 мс на полный экран**; **320×240: q1/q2 ≤ 0.01–0.02 мс (в шуме),
q3 ≈ 0.065 мс**. Разброс между прогонами ±30–50% (на машине параллельно шли другие агенты; фон 0.70 против 1.09).
Одиночный проход q2 добавляет к фону ~0.1–0.2 мс (в пределах шума). Для сравнения: `clouds_water` 3.6 мс,
`fractal_portal` 2.5 мс, `creature` ~11 мс.

Визуально (кадры `get_image()` 640×480, вид сверху и с ребра): кольцо с читаемой щелью, ринглетами и
сгустками; планета загораживает кольцо; кольцо в тени планеты даёт резкую тень с полутенью; при взгляде
с ребра кольцо становится ярче/плотнее (перспективное утолщение), внутренние полосы темнеют от
самозатенения. Шейдер скомпилировался под ANGLE/GLES3 без ошибок (единственная ошибка первой итерации —
`return` в `fragment()` запрещён в Godot Shading Language; исправлено ветвлением `if/else`).

Вывод: **бюджет колец на RTX 2060 SUPER/ANGLE — доли миллисекунды; узкое место не шейдер, а корректная
интеграция (spatial-квад, наклон, seeded-данные, качество).**

### 2.6. Интеграция в проект (дизайн, без изменений кода)

**Core (детерминированно, engine-free):**
```csharp
// src/Core/Data/PlanetRingData.cs — новый файл (позже)
public sealed record PlanetRingData(
    bool HasRing, double InnerRadius, double OuterRadius, // в радиусах планеты
    double VerticalTau, ulong Seed, RingPalette Palette, double TiltRadians, double AxialRotation);
// src/Core/Generation/RingGenerator.cs
public static PlanetRingData Generate(PlanetData planet)
{
    // вероятность и параметры зависят от PlanetType и SeedHelper.Derive(planet.Seed, "ring"):
    // GasGiant — часто (0.6), Ice — иногда (0.25), Rocky/Desert — редко (0.05–0.1), остальные — нет;
    // внутренний/внешний радиус, tau, seed, палитра (лёд/пыль/порода), наклон оси — из PRNG.
}
```
- Тесты xUnit: детерминизм (`Generate` дважды → одинаковый объект), диапазоны (`1.15 ≤ R_in < R_out ≤ 3.0`),
  `VerticalTau > 0`, распределение по типам. `PlanetData` не ломать: кольцо — отдельная функция от `PlanetData`.
- В `StarSystemModel`/`StarSystemData` кольцо можно не хранить: рендер вызывает `RingGenerator.Generate(planet)`
  или кэширует в `SystemBody`.

**Рендер (позже):**
- Новый `assets/shaders/planet_rings.gdshader` (spatial-квад) с `quality : hint_range(1,3) = 2`,
  `seed`, `inner_radius`, `outer_radius`, `vertical_tau`, `ring_color_a/b`, `sun_direction`, `sun_color`,
  `rotation` (рад, от `SimTime`), `ring_axis`/`ring_center` (если в мировых координатах).
- В `SystemFlightView.BuildScene()` после создания планеты:
  ```csharp
  PlanetRingData? ring = RingGenerator.Generate(_model.Body(i).Planet); // или кэш
  if (ring is { HasRing: true })
  {
      var ringMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://assets/shaders/planet_rings.gdshader") };
      // seed, радиусы, tau, цвета, quality из настроек
      var ringMesh = new MeshInstance3D
      {
          Name = "Ring",
          Mesh = new QuadMesh { Size = new Vector2((float)(2 * ring.OuterRadius), (float)(2 * ring.OuterRadius)) },
          MaterialOverride = ringMaterial,
          CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
      };
      ringMesh.Scale = Vector3.One * radius;
      ringMesh.Basis = Basis.FromEuler(new Vector3((float)ring.TiltRadians, 0, 0)); // наклон кольца
      mesh.AddChild(ringMesh);
      _ringMaterials.Add((i, ringMaterial));
  }
  ```
- В `UpdatePlanets()` — обновлять `sun_direction` (мировое, как у планет) и `rotation` (например,
  `angle = base_angle + 0.02 * SimTime` или дифференциальное вращение: внутренние полосы быстрее —
  в шейдере `u' = u + rot_speed·dt / (0.4 + r)`, детерминированно).
- `quality` брать из общего переключателя качества (1 — RDP/слабый GPU: 4 шага, 1 окт., 1 тап самозатенения;
  2 — база: 8 шагов, 2 окт., 2 тапа; 3 — фото/стоп-кадр: 12 шагов, 2 окт., 4 тапа).
- При полёте сквозь плоскость кольца: `cull_disabled`, `depth_draw_never`; при `|rd.y| < 1e-4` — плавное
  затухание кольца (alpha *= smoothstep(0.0, 0.02, abs(rd.y))) или рендер тонкой полосы (в прототипе
  луч с `|rd.y| ≤ 1e-4` просто пропускается).
- Не забыть `ring_center`/`ring_axis` в мировых координатах, если не используются `MODEL_MATRIX`/`INV_VIEW_MATRIX`
  (см. §2.2): с `QuadMesh`, повёрнутым `Basis`, `MODEL_MATRIX` уже содержит наклон и масштаб, поэтому
  `inverse(MODEL_MATRIX)` даёт готовые локальные координаты кольца (нормаль — локальный Y).
- Когда появится quadtree-рельеф (§4), кольцо остаётся дочерним узлом планеты без изменений.

### 2.7. Краевые случаи и подводные камни

- **`return` в `fragment()`** в GDShader запрещён — только `if/else`.
- **`UV.y` в Godot идёт сверху вниз** — при построении NDC из UV переворачивать (`1 - 2*UV.y`).
- **Не завязываться на `FRAGCOORD`/`SCREEN_PIXEL_SIZE`** при `stretch=canvas_items`: они в физических пикселях
  (1200×900 под RDP), логика — на `UV`/`SCREEN_UV` и `resolution` (см. `docs/portal-transition-feasibility.md`).
- **`smoothstep(edge0, edge1, x)` с `edge0 > edge1`** — UB в GLSL; использовать `1.0 - smoothstep(lo, hi, x)`.
- **Джиттер шага** — детерминированный хэш от `UV`/пикселя и `seed`, не от `TIME` (нет TAA → мерцание).
- **Точность на масштабе**: планета R = 0.012 SU, камера на расстоянии ~0.022 SU; в spatial-шейдере всё в
  локальных единицах кольца (R = 1), мировые float-координаты не участвуют в плотности — проблемы точности нет.
- **Квад и near-plane**: при полёте сквозь кольцо камера пересекает квад; `Near = 0.01`, квад может быть
  отсечён near-плоскостью на части экрана — визуально допустимо (кольцо в этот момент «вокруг» камеры),
  но проверить кадрами; при необходимости — второй квад-«нижняя сторона» не нужен (`cull_disabled`).
- **Порядок прозрачности**: квад кольца прозрачный; корона звезды (`blend_add`) и HUD не конфликтуют
  (HUD — canvas выше). Если кольцо перекрывает атмосферный ореол планеты (additive, `depth_draw_never`) —
  проверить визуально; при артефактах — `render_priority`/`SortingOffset` или отказаться от additive-оболочки
  для планет с кольцами в пользу rim в самом шейдере планеты.
- **ANGLE/GLES3**: динамический `break`/`continue` в циклах работает (проверено прототипом); вложенные циклы
  с переменными границами лучше не плодить — фиксированный максимум шагов (12) + `if (i >= steps) break;`.
- **`get_shader_parameter` не возвращает дефолты** — задавать все параметры явно из C# (как в `Ps1Overlay`).

---

## 3. Ray-marched объёмы: туманности, атмосферы, пыль

### 3.1. Что доступно в Compatibility

- **Нет**: compute, RenderingDevice, Volumetric Fog, TAA, HDR 2D (RGBA8 LDR), 2D MSAA, `hint_depth_texture`
  в `canvas_item`.
- **Есть**: `hint_screen_texture` в canvas_item (без BackBufferCopy, слой ниже 90 захватывает 3D+нижние слои —
  проверено в `portal-transition-feasibility.md`), `hint_depth_texture`/`hint_screen_texture` в spatial,
  Environment Fog (Depth/Height), Glow, 3D-шейдеры (sky/spatial), 24-bit depth (без reverse Z).
- **Следствие**: объёмный рендер — только фрагментным лучом (ray marching) в sky/spatial/canvas шейдере,
  без хранения 3D-текстур (только процедурный шум), без временного накопления (детерминированный шум,
  дизеринг, качество-пресеты). Тонмаппинг/гамма — вручную в шейдере (LDR-таргет).

### 3.2. Варианты и когда что применять

| Вариант | Где | Плюсы | Минусы | Применение |
|---|---|---|---|---|
| **Sky shader** (`shader_type sky`) | фон звёздной системы | луч бесплатно из `EYEDIR`; рисуется движком как небо (за звёздами/планетами по глубине); нет юнифоров камеры | нет параллакса/локальных объектов; шейдер вызывается и для radiance-карты (если Realtime); нельзя перекрыть 3D-объекты «туманом» | туманность/галактическая дымка/пыль в системе |
| **Canvas backdrop** (fullscreen canvas_item, `hint_screen_texture` опционально) | сцена-вставка, фон меню/посадки, warp/ЧД | полный контроль, можно смешать с 3D через `screen_texture` на слое 80–90 | нет глубины; весь экран; камеру передавать юнифорами; конфликт с HUD по слоям | `black_hole`, `atmosphere_daynight`, `clouds_water_daynight`, фото/меню |
| **Spatial-объём** (box/sphere-прокси, `hint_depth_texture`, `depth_draw_never`, `blend_mix`) | локализованная пыль/туман у станции, облака на посадке, столбы света | аппаратный depth-тест и мягкое пересечение с геометрией по глубине сцены (без soft particles); шейдятся только пиксели объёма | прозрачная сортировка; `hint_depth_texture` требует, чтобы в кадре был непрозрачный проход; ограничивать AABB | объёмный туман/пыль в 3D-сценах, облака/атмосфера планеты вблизи |
| **Environment Fog (Depth/Height)** | 3D-сцены посадки, локации | встроено, дёшево, поддерживается в Compatibility | не ray marching, без световых лучей/шума; в космосе бесполезно | посадочные 3D-сцены, базовая дымка |
| **Пост-лучи** (canvas_item + `screen_texture`, радиальный blur от источника) | god rays в 3D-сцене/посадке | дёшево, без объёма | приближение; не работает для произвольных объёмов | столбы света от звезды/ламп, атмосферные лучи |

### 3.3. Туманность звёздной системы: дизайн sky-шейдера

Рекомендация: **новый режим/шейдер неба** (например, `space_sky_nebula.gdshader` или развитие `space_sky`)
для систем с туманностью (детерминированно из сида системы), `aurora_sky` для M-звёзд оставить как есть
(или добавить туманность отдельным дешёвым слоем).

**Модель (эмиссия + поглощение, однорассеяние):**
1. Направление `dir = normalize(EYEDIR)`. Камера считается в центре/внутри сферы туманности радиуса
   `R_neb` (параллакс в системе несущественен; при желании — передать `cam_pos_neb` глобальным юниформом
   или через `Sky` unable — проще параметризовать сдвигом точки входа).
2. Луч проходит подобласть вдоль `dir` (например, отрезок `s ∈ [s0, s1]` внутри сферы/слоя туманности
   или просто 3–6 выборок на расстояниях `s_i = c_i·S`, `S` — характерный масштаб туманности в единицах
   шума). `N = 2/4/6` для `quality = 1/2/3`; шаг можно геометрический (как в `clouds_water`).
3. Плотность: `ρ(P) = max(0, fbm3(P·f + seed_off) - threshold) · envelope(P)`; `fbm3` — 2–4 октавы
   `ds_noise3` (8 хэшей/вызов) с доменным искажением (1 доп. выборка на октаву или искажение только 1-й октавы);
   `envelope` — сфероид/слой (например, `exp(-dot(q,q))` или полоса `exp(-pow((dir.y - band)/(w),2))`) —
   дёшево и без шума.
4. Цвет/свет: базовый цвет туманности (ионизированный Hα/отражённая пыль — 2 палитры) + подсветка от
   звезды: либо аналитически (`pow(max(dot(dir, to_star),0), k)` как яркость центра системы внутри
   туманности), либо однорассеяние на каждом шаге: `light = density_near_star?` — но это +1 выборка/шаг;
   для 2–6 шагов проще: эмиссия `em_color = mix(color_cold, color_warm, n) * brightness`, поглощение
   `T *= exp(-ρ·σ·ds)`; для «свечения у звезды» — добавить `glow = exp(-|P - star_pos|/scale)` без шума
   (аналитика, 0 хэшей) — дёшево и даёт подсветку ядра туманности.
5. Композит: сначала считаем существующий фон (звёзды, галактическая полоса), затем
   `color = background * T + emission_acc`; звёзды за плотной туманностью тускнеют — реалистично.
6. Детерминизм: `seed` системы (`WorldSeed + systemIndex` → равномерный сдвиг домена и палитры);
   анимация — медленный дрейф `P += vec3(0.0, 0.0, t·drift)` (без TAA — только крупные октавы, мелкие
   не анимировать, чтобы не мерцали).
7. Настройки `Sky`: сейчас `ProcessMode = Realtime`, `RadianceSize = 256`. Небо с туманностью в `Realtime`
   будет пересчитывать и радиационную карту 256×256×6 каждый кадр (в `SystemFlightView` ambient = Color,
   PBR-шейдеры планет unshaded; радиационная карта скорее всего не нужна). Проверить замером варианты
   `RadianceSize = 64/128` и `ProcessMode = Quality`/`Incremental`; если sky-фон рисуется напрямую каждый
   кадр, стоимость самой туманности = `N · oct · 8` хэшей на пиксель неба (таблица ниже).

**Бюджет туманности (на пиксель неба):**

| quality | шагов | октав fbm3 | `ds_noise3`/пиксель | хэшей/пиксель | Оценка на RTX 2060 SUPER/ANGLE (класс) |
|---|---|---|---|---|---|
| 1 (RDP/слабый) | 2 | 2 | 4–5 (с варпом) | 32–40 | ~0.05–0.15 мс полный экран 640×480 (как `space_sky` сейчас) |
| 2 (база) | 4 | 3 | 12–16 | 96–128 | ~0.2–0.4 мс 640×480 |
| 3 (фото/стоп-кадр) | 6 | 4 | 24–30 | 192–240 | ~0.4–0.8 мс 640×480 |

Это оценочные величины «по классу» (3D value-noise 8 хэшей/вызов; для сравнения измеренный прототип колец
делал 256–576 хэшей/пиксель в области кольца за ≈0.05–0.16 мс полный экран). Обязательно подтвердить замером
после реализации; на 320×240 — в 4 раза дешевле. Главный риск — не ALU, а вызов sky-шейдера на радиационную
карту и на основной кадр: не включать `Realtime` для тяжёлой туманности без необходимости.

### 3.4. Взаимодействие с существующими шейдерами

- `atmosphere_daynight`, `clouds_water_daynight`, `clouds_ocean_scene` — **самодостаточные полноэкранные
  сцены** (своя камера, своё небо, свой тонмаппинг). В полёте они не используются; их нишу (фон/посадка/меню)
  не трогать. Для будущей 3D-посадки полезны их формулы фаз (Rayleigh/Mie/HG) и приём «облака — марш по
  оболочке с ростом шага 1.05»; переносить в spatial-объём придётся вручную (другой конвейер).
- `planet_atmosphere` — дешёвая аналитическая оболочка (additive, `depth_draw_never`). Для дальних планет
  оставить; для планет вблизи (посадка/низкая орбита) она не даёт объёмного рассеяния — кандидат на замену
  spatial-shell маршем 4–8 шагов (позже, после колец/туманности), с сохранением контракта юнифоров
  (`atmosphere_color`, `intensity`, `rim_power`, `sun_direction`).
- `black_hole`: сейчас — canvas_item со своим orbit-камерой; для полёта рекомендуется **sky-версия**
  (перенести марш диска/искривление луча в `shader_type sky`: `dir = EYEDIR`, камера — внешние юнифоры
  `cam_yaw/cam_pitch/cam_distance`, фон-звёзды уже по искривлённому направлению; параметры
  `quality`, `seed`, `disc_inner/outer`, `disc_tilt`, `warp_strength` сохранить). Альтернатива для
  сюжетных вставок — оставить canvas-версию как оверлей на слое 90 с `screen_texture` (как `WarpOverlay`),
  но для постоянного неба ЧД в системе нужен sky-вариант (иначе canvas закроет 3D/HUD или потребует
  ручного композита). В `SystemFlightView` для `SpectralClass.BlackHole` сейчас нет ни света, ни особого
  неба — это отдельный баг/пробел визуала, не смешивать с туманностью.
- `space_sky` уже рисует галактическую полосу FBM по `dir` — это готовый «бесплатный» нижний слой:
  объёмную туманность лучше добавлять поверх него, не убирая полосу (или заменить её туманностью только
  для систем с `nebula_strength > 0`).
- `aurora_sky` (M-звёзды): 20 итераций × 5 окт. — уже на верхней границе; объёмную туманность туда
  добавлять только на `quality ≥ 2` или не добавлять.

### 3.5. Объёмный туман/пыль в локации (3D)

- **Spatial-объём**: `BoxMesh`/`SphereMesh` (или `QuadMesh`-билборд для «карточки» дыма) с
  `render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;` и
  `uniform sampler2D depth_tex : hint_depth_texture, filter_nearest;`
  (в spatial шейдере — `DEPTH_TEXTURE` доступен в Compatibility по таблице depth texture ✔; проверить
  компиляцию под ANGLE отдельным зондом при реализации). Во фрагменте:
  - луч из камеры через фрагмент (как в §2.2); пересечение с AABB/сферой объёма → `[t0, t1]`;
  - `scene_depth = texture(depth_tex, SCREEN_UV).r` (линейная глубина восстанавливается через
    `INV_PROJECTION_MATRIX`; в Compatibility без reverse Z — стандартная формула), `t_scene` из глубины;
    `t1 = min(t1, t_scene)` — объём обрезается геометрией без soft particles;
  - `N = 4/8/12` шагов; плотность — 2–4 окт. 3D-FBM (`ds_noise3`, варп); свет — 1–2 тапа к источнику
    (функция плотности без шума) или аналитический градиент; фронт-то-бэк; вывод `ALBEDO = rgb/alpha`,
    `ALPHA = alpha`.
  - Цена: `N·oct·8` хэшей на пиксель объёма + восстановление глубины; 12 шагов × 3 окт. = 288 хэшей/пиксель
    (в пределах бюджета колец q2–q3). Для PS1/RDP: `N=4–6`, 2 окт., объём занимает часть экрана.
- **Environment Fog (Depth/Height)** — для посадочных 3D-сцен: включить `fog_enabled`, `fog_depth_begin/end`,
  `fog_density` (и height-fog при необходимости), не ждать volumetric-эффектов; хорошо сочетается с
  spatial-объёмами у земли.
- **God rays / столбы света**: canvas_item на слое 90 с `hint_screen_texture, filter_linear` (радиальная
  выборка 8–16 тапов к экранной позиции источника; маска по яркости/глубине невозможна в canvas — только по
  цвету) либо spatial-объём как выше; не путать с `underwater_scene` (там свои caustic/god rays).
- **Пыль/астероиды**: уже есть `MultiMesh` пыли (420 боксов, `SystemFlightView.BuildStardust`) — это
  геометрия, не объём; для «миллиардов частиц без геометрии» в космосе достаточно шейдерного объёма
  (звёздная пыль/туманность) — считать в sky/объёме, а не частицами.

---

## 4. Terrain LOD / квадродерево в Godot 4.7.2 Compatibility

### 4.1. Compute / RenderingDevice: подтверждение

- Официальная таблица рендереров (docs.godotengine.org, «Overview of renderers» → Feature comparison):
  **Compute shaders: Compatibility ❌ Not supported; RenderingDevice access: ❌ Not supported**
  (Forward+/Mobile — да, с оговорками по производительности), Volumetric Fog ❌, TAA ❌.
- Наш рантайм-тест 4.7.2 (`gl_compatibility`, ANGLE): `RenderingServer.get_rendering_device() == null` → `true`.
- Следствие: **никаких compute-шейдеров и `RenderingDevice`-буферов в Compatibility**. Генерация рельефа —
  CPU (C#) + `ArrayMesh`/`MultiMesh`, GPU-дисплейсмент — только в `vertex()` spatial-шейдера, микродетали — в
  `fragment()`.

### 4.2. Три варианта

| Вариант | Суть | Плюсы | Минусы | Когда |
|---|---|---|---|---|
| **1. CPU cube-sphere quadtree + `ArrayMesh` чанки** (рекомендуется) | 6 граней куба — корни; узлы дробятся по расстоянию/экрану; листья — сетки 33×33/65×65, высота из детерминированного шума C#, нормали CPU/аналитические, юбки; кэш мешей; бюджет построек на кадр | реальная геометрия: коллизии, физика посадки, тени, окклюзия; LOD без хранения всей планеты; работает во всех рендерерах; детерминизм в Core | CPU-стоимость генерации (тайм-слайсинг/кэш); швы (лечатся юбками); нужен код стриминга | полёт у планеты, посадка/ровер, карта |
| **2. Полноэкранный ray-marched рельеф** (как `landing_*`) | в fragment: луч → heightfield fbm, шаг `t += d`, нормаль производными | 0 геометрии/памяти; идеальный силуэт на 640×480; нет LOD-попов; дёшево по коду | 100–2500 хэшей/пиксель (десятки–сотни мс на слабом GPU); нет коллизий/физики; ограниченная дальность (FAR 7–80 ед.); нет теней/объектов; не масштабируется на 3D-сцену | посадочные вставки/фоны/загрузка/фоторежим, «небо+горизонт» |
| **3. Гибрид** (рекомендуется как цель) | CPU-чанки дают макрорельеф (LOD L≤4 в системе, L≤6–8 у поверхности в посадочном масштабе); spatial vertex shader добавляет субвершинную деталь (2–4 окт. шума, дёшево на вершину); fragment — микродеталь/аналитическая нормаль (до пикселя) | детализация выше сетки без роста треугольников; когезия с CPU-физикой; можно PS1-стиль | нужно согласовать нормали (база + аналитический градиент микрошума), не переусердствовать с vertex-шумом на дальних LOD | после MVP чанков |

Вариант 2 не отменять: он уже реализован в `landing_*` и остаётся для вставок/фонов/`SubViewport`-сцен.
Для геймплейного рельефа — вариант 1 → 3.

### 4.3. Рекомендуемая архитектура (разделение Core / представление)

**Core (`src/Core`, без Godot-типов, детерминированно, double):**
```csharp
// Высота и градиент — чистые функции (юнит-дирекшен на сфере, сид планеты, тип):
public static class PlanetTerrainNoise
{
    public static double Height(ulong planetSeed, PlanetType type, Vector3D unitDir);      // 0..1 (нормированная)
    public static Vector3D Gradient(ulong planetSeed, PlanetType type, Vector3D unitDir); // аналитический градиент (для нормали)
}
// Кубическая сфера:
public static class CubeSphere
{
    public static Vector3D FacePoint(int face, double u, double v); // u,v ∈ [-1,1] → единичный вектор
    public static (int face, double u, double v) Parent(int face, int level, int x, int y); // адресация узлов
}
// Квадродерево (чистая логика выбора листьев):
public sealed class TerrainLodSelector
{
    public IReadOnlyList<ChunkKey> Select(in LodView view); // view: camPosPlanetLocal, R, fovY, screenH, thresholdPx, maxLevel, budget
}
public readonly record struct ChunkKey(int Face, int Level, int X, int Y);
public readonly record struct ChunkMeshData(ChunkKey Key, Vector3[] Vertices, Vector3[] Normals, int[] Indices, float ErrorWorld);
public static class TerrainChunkBuilder
{
    public static ChunkMeshData Build(ulong planetSeed, PlanetType type, double radius, ChunkKey key, int grid, double skirtDepth);
}
```
- Шум в Core — собственный детерминированный value/gradient noise на целочисленном хэше (SplitMix64/Wang)
  с октавами, ridged/billow и кратерами; тот же шум использует физика/коллизии/посадка (единый источник истины,
  как `SystemScale`/`PlanetGenerator`).
- Тесты xUnit (без движка): детерминизм `Height`/`Gradient` (повтор → равенство), непрерывность на границах
  граней куба (одна и та же точка соседних граней даёт одинаковую высоту), `Gradient` ≈ конечная разность
  (допуск), детерминизм `Build` (хэш вершин/нормалей), инварианты LOD (`Select` не превышает maxLevel/бюджет,
  покрытие без дыр, соседние листья отличаются по уровню ≤1), параметры `RingGenerator`.

**Представление (Godot C#, `src/Gameplay/...`):**
```csharp
public partial class PlanetTerrainRenderer : Node3D
{
    // Держит: Dictionary<ChunkKey, MeshInstance3D> _active; LRU-кэш ArrayMesh; очередь _pending;
    // per-frame budget: MaxBuildsPerFrame (1–2), MaxBuildMs (0.5–1.0), MaxActiveChunks (30–60), MaxTris (~40–60k).
    // Update(camera, planetLocalPos, radius, simTime): LOD-выбор → запрос/постройка/выгрузка чанков.
    // Позиционирование: планета в floating-origin координатах (позиция относительно корабля, double→float),
    // вершины чанка — в локальном фрейме планеты (радиус R, без double-оверкилла).
}
```
- **Интеграция в `SystemFlightView`:** для планет, к которым корабль ближе `~6–8 R` (или всегда для Rocky/Desert/
  Ice/Oceanic, кроме газовых гигантов), добавить `PlanetTerrainRenderer` как ребёнка планеты (или заменить
  `SphereMesh` на чанки по мере приближения); вдали оставить `SphereMesh 48×24` с текущим шейдером. Кольца —
  дочерний узел планеты (см. §2.6), не конфликтуют. `UpdatePlanets()` уже даёт позицию планеты относительно
  корабля (double-вычитание) — передавать её в рендерер.
- **Посадочные сцены** — отдельный масштаб (например, `landing_descent`: R=300, камера 2.5 над поверхностью;
  или посадочная площадка в единицах ~1 unit = 1 м): тот же `PlanetTerrainRenderer` с другим `radius`,
  `maxLevel`, `grid`, порогом в пикселях и шумом; для ровера/пешего режима — коллизии по `PlanetTerrainNoise.Height`.
- **Детерминизм и стриминг:** содержимое чанка = чистая функция `(planetSeed, type, radius, face, level, x, y,
  grid, skirt)`; кэш-ключ включает всё это (плюс версию алгоритма). Порядок построек/выгрузок не влияет на
  результат. Память: 33×33 (1089 вершин × (12+12) байт + индексы 6144×2–4) ≈ 35–50 КБ/чанк; 65×65 ≈ 150–200 КБ;
  256–512 чанков в LRU ≈ 10–100 МБ — контролировать `MaxCachedChunks`. Переиспользовать массивы (`ArrayPool`/
  буферы) — без аллокаций в кадре.

### 4.4. Кубическая сфера и квадродерево: конкретика

- **Грани**: 6 корней (−X,+X,−Y,+Y,−Z,+Z). Точка грани: `(face, u, v)`, `u,v ∈ [-1,1]` → куб → сфера.
  Отображение: `normalize(cube)` (дёшево, искажение площадей до ~1.3×) или «spherified cube»/тангенциальное
  (`tan`/`atan` — ровнее, дороже). Для 33×33 и PS1-стиля `normalize(cube)` достаточно; при желании — точное
  равноугольное отображение (как в Godot `SphereMesh`/SpaceEngine).
- **Узлы**: `(face, level, x, y)`, `x,y ∈ [0, 2^level-1]`; дети `(2x+dx, 2y+dy)`. Уровень 0 — вся грань (90°).
- **Выбор LOD** (простая и надёжная формула на узел, а не на вершину):
  - проекция характерного размера узла на экран: `arc = (π/2)·R / 2^level` (дуга стороны узла);
    `px = arc / dist_to_node · (H / (2·tan(fovY/2)))`, где `dist` — расстояние от камеры до ближайшей точки
    узла/центра (для узлов у горизонта — до центра, с поправкой на радиус планеты);
  - **дробить, если `px > SplitPx`** (по умолчанию 96–128 логических пикселей), **сливать, если `px < MergePx`**
    (гистерезис 0.6–0.75 от `SplitPx`), и `level < maxLevel`, и узел в пределах горизонта/фрустума;
  - горизонт-куллинг: узел виден, если `dot(normalize(nodeCenter - planetCenter), normalize(camPos - planetCenter))`
    больше порога (например, `-0.25` с запасом на высоту камеры) — отсекает обратную сторону;
    фрустум-куллинг — стандартный `MeshInstance3D` (Godot сам отсекает по AABB) или вручную;
  - лимит: `MaxLevel` (в системе 4–5, на посадке 6–8), `MaxActiveChunks` (например, 40–64).
- **Пороги для 640×480 PS1 (почему такие):**
  - 1 логический пиксель 640×480 при `Fov=78°`: `2·tan(39°)/480 = 0.003375 рад`;
    PS1-оверлей (`pixel_size=2`) даёт эффективные 320×240 → 1 PS1-пиксель = `0.00675 рад`.
  - При `SplitPx = 128` лист с сеткой 33×33 (32 ячейки) имеет ячейку `128/32 = 4` логических пикселя
    (= 2 PS1-пикселя) — шаг вершины на экране 4 px; для 65×65 — 2 логических px (= 1 PS1-пиксель).
    Это и есть практический предел полезной геометрии при 640×480: мельче 1 PS1-пикселя сетка не нужна,
    остальное — микродеталь в fragment-шейдере.
  - **Системный масштаб**: `R = 0.012–0.24 SU`, подход на `d = R + 0.01 SU`. Шаг вершин на уровне L:
    `s(L) = (π/2 · R)/(32 · 2^L)` (33×33). Для `R=0.012`: L=4 → `s = 3.7·10⁻⁵ SU`; footprint пикселя
    `d·0.003375 = 0.022·0.003375 = 7.4·10⁻⁵ SU` → шаг ≈ 0.5 логического px (≈1 PS1-px). Для `R=0.24`:
    L=4 → `s = 7.4·10⁻⁴ SU`; footprint `0.25·0.003375 = 8.4·10⁻⁴ SU` → ≈0.9 px. **L=3–4 достаточно для
    орбиты/стыковки**; L=4 — только для ближайших к камере листьев (дальние — L=2–3). Проверка: при `R=0.012`
    1 SU ≈ 5·10⁵ км (если R = 6000 км), значит 1 логический px у поверхности при стыковке ≈ 37 км — «1 мм/px»
    в системном масштабе недостижимо и не нужно; важно, чтобы геометрия не была крупнее 1–4 px.
  - **Посадочный масштаб** (отдельные сцены; например, R=300 ед., камера в 2.5 ед. над поверхностью, FOV ~60–70°):
    footprint ≈ `2.5·0.0034 ≈ 0.0085 ед.`/px (≈8.5 мм/px при 1 ед. = 1 м на 640×480; PS1 320×240 → ~17 мм/px).
    «1 мм/px» получается только при высоте камеры ~0.3 ед. или большем разрешении; реалистичная цель —
    **сантиметры на PS1-пиксель у земли**, что закрывается сеткой (L≈6–8 / 65×65 у ближних листьев) +
    процедурная микродеталь (аналитическая нормаль) в фрагменте.
- **Сетка чанка**: `N×N` вершин, `(N-1)²·2` треугольников; `N = 33` (база, 2048 тр.) или `N = 65`
  (ближние/фото, 8192 тр.). Индексы `uint16` (33×33 = 1089 < 65536). Атрибуты: позиция (float3, локальный
  фрейм планеты), нормаль (float3), опционально цвет/высотность (для палитры без лишних вычислений) —
  но шейдер может считать биомы по нормали/высоте/шуму; лучше передавать `height01` в `COLOR.r` или `CUSTOM0`,
  чтобы fragment не повторял шум высоты.
- **Швы (cracks)**: **юбки** — по периметру листа добавляется кольцо вершин, сдвинутых вниз (к центру планеты)
  на `skirt = k · s_world`, где `s_world` — шаг сетки, `k ≈ 2–4` (должно перекрывать максимальную разницу
  высот между соседними LOD; при амплитуде рельефа `A ≤ 0.5·s_world` хватает `k=2–3`; проверить на
  максимуме градиента). Вершины юбки имеют те же xz/направление, что и крайние, нормаль — крайняя.
  Альтернатива без юбок — сосед-зависимая стыковка (снап вершин на границе к более грубому уровню или
  transition-ячейки); сложнее, для PS1 не обязательно. **Нормали** считать по функции высоты (или
  аналитическому градиенту), не зависящей от LOD → на стыках не будет светового шва.
- **Нормали чанка**: аналитический градиент `PlanetTerrainNoise.Gradient` на сфере (точный, без конечных
  разностей, одинаков на всех LOD) → `n = normalize(unitDir - grad_tangent·scale)`; либо конечные разности
  по 2 касательным (4 доп. вызова `Height` на вершину). Аналитический градиент предпочтителен (быстрее и
  без швов), особенно если шум в Core уже умеет градиент.
- **Бюджет обновления**: не более 1–2 новых чанков за кадр (33×33: ~0.1–0.3 мс C# на чанк; 65×65 — 0.5–1.5 мс),
  тайм-слайсинг по `MaxBuildMs` (0.5–1.0 мс); очередь приоритетна по близости/видимости; постройка тяжёлых
  чанков — в `Task.Run` (чистые данные), `ArrayMesh`/`AddChild` — в главном потоке через очередь; при
  перемещении камеры на большой шаг (суперкруиз) — сброс/перестройка без «ковра» из дальних листьев
  (сначала грубые LOD, потом уточнение). `MeshInstance3D` на чанк — приемлемо (≤ 30–60 draw call'ов);
  при желании позже — `MultiMesh`/`RenderingServer` батчинг, но для 40–60 чанков не критично.
- **Floating origin**: планета позиционируется в мировых координатах относительно корабля (double→float,
  как сейчас `ToGodot`); вершины чанков — в локальном фрейме планеты (единицы SU при R ≤ 0.24; float32 даёт
  ~1e-7 относительной точности — с запасом). В посадочном масштабе (R=300, координаты ~300) точно так же;
  при «1 мм» на больших координатах использовать локальный фрейм чанка (origin в центре чанка) — но это
  понадобится только для сверхблизких камер; заложить `ChunkKey` → локальный origin в API.

### 4.5. Аналитические нормали (производные шума)

**Математика.** Высота `h(p) = Σ_i A_i · n_i(f_i·p)` (value/градиентный шум). Если шум возвращает
`(n, ∂n/∂p)`, то `∇h(p) = Σ_i A_i · f_i · ∇n_i(f_i·p)` — одна выборка шума даёт и значение, и обе/три
производные (для value-noise на 2D: 4 угла, 4 хэша; на 3D: 8 углов, 8 хэшей — как `ds_noise3`).
Квинтическая интерполяция `u(f) = f³(f(6f-15)+10)`, `u'(f) = 30 f²(f(f-2)+1)` (уже есть в `bt_noised` и
`noise_d`) даёт непрерывный градиент (C²). Для нелинейных форм — правило цепочки:
`ridged = 1 - |2n - 1|` → `∇ridged = -2·sign(2n-1)·2∇n`; `billow = |2n-1|` → `+2·sign(...)·∇n`;
`pow(n, k)` → `k·n^(k-1)·∇n`; пороги `smoothstep(a,b,n)` → `smoothstep'(n)·∇n`.
Доменный варп: если `p' = p + w(p)`, то `∇h = J_w^T ∇h(p')`, где `J_w = I + ∂w/∂p` (2×2/3×3) — хранить
производные варпа (если варп тоже derivative-noise) или пренебречь `J_w` для мелкой детали (визуально ок).

**Нормаль из градиента:**
- 2D-карта (плоскость/грань куба, tangent-space): `n_tangent = normalize(vec3(-∂h/∂u, -∂h/∂v, 1.0))`,
  затем в мировую через `TBN` (касательные — из параметризации грани/сферы) или сразу в объектном
  пространстве сферы: `n_world = normalize(n_geom - grad_tangent_scaled)`.
- 3D-шум на сфере: `h(dir)`, градиент по 3D-координате `g = ∇h|_p`, проекция на касательную плоскость
  `g_t = g - dir·dot(g, dir)`; `n = normalize(dir - g_t·strength)`. 3D value-noise с производными (8 хэшей)
  бесшовно на сфере/границах куба — рекомендуется для микродетали планет.

**Сравнение с `dFdx/dFdy`:**
- `dFdx/dFdy/fwidth` в Compatibility/GLES3 доступны во `fragment()` (не в `vertex()`), но:
  - считаются на квад 2×2 пикселей → ступеньки/блочность, особенно заметные при PS1 320×240 и на силуэтах;
  - зависят от разрешения/масштаба (нельзя получить нормаль «мельче пикселя» без алиасинга; при движении
    камеры без TAA мелкая нормаль мерцает);
  - на швах сетки (края треугольника/чанка, разрывы высоты) `dFdx` даёт скачок → видимые линии;
  - `dFdx` по высоте в fragment даёт цену только 1 текстуры/вычисления, но точность и стабильность хуже;
  - годятся для дешёвых приближений: нормаль грани из мировых координат (`normalize(cross(dFdx(worldPos),
    dFdy(worldPos)))`), сглаживание `fwidth` для антиалиасинга полос/щелей, оценка экранного размера LOD.
- **Вывод:** основные нормали рельефа — аналитические производные (детерминированно, без швов, дешевле
  конечных разностей: 1 вызов вместо 3–4); `dFdx/dFdy` — только вспомогательно.

**Что улучшить в существующих шейдерах (не в этой задаче):**
- `aurora_polar_scene`: `fbmM/fbmH/fbmL` уже возвращают `df` — заменить `normal()` (4×fbmH = 48 `noise_d`)
  на накопленный `df` из одного вызова `fbmH` (экономия ~36 `noise_d` ≈ 144 хэша на пиксель попадания).
- `rover_camera_lunar`: `NormalAtPos` (3× `HeightAtPos`) → аналитический градиент из `rc_noised` (1 вызов).
- `landing_moon_terrain`, `landing_red_terrain`, `landing_forest_terrain`, `landing_mountain_terrain`,
  `water_ocean`, `water_coast_fill`, `underwater_scene`, `planet_battle_prototype`, `clouds_ocean_scene`:
  конечные разности → derivative-noise (если ещё не переведены), начиная с самых тяжёлых.
- `barren_planet` (spatial): `barren_perturb_normal` конечными разностями → аналитический градиент кратеров.
- `earthlike_ocean`: нормаль волн уже из градиента 3D-FBM (3 выборки) — можно перейти на 1 derivative-noise
  выборку (если добавить 3D derivative noise).
- Вынести derivative-noise в общий include (например, `assets/shaders/lib/noise_deriv.gdshaderinc` или
  расширение `common.gdshaderinc` — менять общий файл осторожно, с регрессией всех потребителей).

### 4.6. Гибрид: GPU-микродеталь поверх чанков

- **Vertex shader** spatial-материала чанка: `vertex()` вычисляет `obj_pos = normalize(VERTEX)` (единичное
  направление), `h = planet_noise(obj_pos + seed_offset)` (2–3 окт.) и `VERTEX = obj_pos * (R + h·amp)`.
  Дёшево (на вершину, не на пиксель), скрывает грубость LOD вблизи; **нормаль** после смещения: либо
  пересчитать в fragment из `NORMAL` (интерполированная CPU-нормаль) + аналитический градиент микрoshума
  (в tangent-плоскости), либо в vertex передать возмущённую нормаль (TBN от CPU-нормали и касательной).
  Важно: vertex-смещение должно затухать к краям чанка/на юбках, чтобы не рвать стыки (или одинаково
  вычисляться от глобальной позиции — тогда юбки всё равно перекрывают разницу LOD).
- **Fragment shader**: нормаль = CPU/интерполированная `NORMAL` + аналитическая производная 3D-шума
  (2–4 окт.) с затуханием по расстоянию (LOD-фейд `smoothstep` по `length(VERTEX)`/`VIEW`), цвет — биомы/полосы
  от высоты/нормали; стоимость 1 derivative-вызов = 8 хэшей/окт. на пиксель — как у `planet_surface`.
- Шум CPU-чанков и GPU-микродетали не обязан совпадать побитово (микродеталь — только визуальная добавка
  поверх макрорельефа); физика/коллизии используют `PlanetTerrainNoise.Height` из Core.

### 4.7. Риски раздела

- Хитчи от CPU-построек (лечится лимитом мс/кадр, кэшем, фоновыми задачами, предзагрузкой при подходе).
- Швы LOD (юбки + одинаковые нормали; проверять кадрами на границах уровней, при виде сбоку/сверху).
- Неравномерность cube-sphere (`normalize` даёт ~1.3× разницу шага на гранях) — допустимо для PS1 или
  заменить на равноугольное отображение.
- Float-точность при R=0.24 и больших координатах — локальный фрейм планеты/чанка, double→float при
  позиционировании (как сейчас).
- Слишком мелкие пороги LOD → десятки тысяч треугольников и просадка CPU/ANGLE (следить за счётчиками
  чанков/треугольников, жёсткий лимит).
- `ArrayMesh` каждый кадр с нуля = мусор/GC; только кэш + переиспользование.

---

## 5. Бюджеты производительности (Compatibility / ANGLE, RDP)

### 5.1. Измеренные ориентиры проекта (640×480, RTX 2060 SUPER, ANGLE D3D11)

| Что | Время | Источник |
|---|---|---|
| Пустая сцена / фон (без тяжёлых шейдеров) | ~0.7–1.6 мс/кадр (CPU-связано, без vsync) | прототип колец; `portal-transition-feasibility.md` |
| `fractal_portal` (переход) | ~2.5 мс | замеры параллельных задач |
| `clouds_water_daynight` q2 (облака+океан) | **3.6 мс** (q1 3.0, q3 4.7; без облаков 2.3) | шапка шейдера / замеры |
| `underwater_creature` | **~11 мс** | замеры |
| `underwater_scene` (movie 1280×960) | ~24–42 мс/кадр (q1..3) | шапка шейдера |
| `aurora_polar_scene` (10 кадров movie, 1280×960) | ~1.7–2.4 с на запуск+10 кадров+кодирование | шапка шейдера |
| Кольца (прототип, полный экран): q1 / q2 / q3 | **0.03–0.04 / 0.05–0.08 / 0.15–0.16 мс на проход** | замер §2.5 |

Оговорки: (1) все цифры — на аппаратном ANGLE D3D11 (RTX 2060 SUPER), RDP-сессия не делает растеризацию
программной; если GPU-ускорение в RDP отключено/недоступно и ANGLE уходит в программный растеризатор —
ray marching дорожает в 10–100×, тогда обязательны 320×240 и q1; (2) в интерактивном окне RDP физический
рендер — 1200×900 (в 3.5 раза больше пикселей, чем 640×480), если шейдер не в `SubViewport`; (3) на машине
параллельно шли другие замеры — разброс ±30–50%.

### 5.2. Оценка стоимости на пиксель (хэши/шумовые выборки)

| Шейдер/режим | `ds_noise3`-экв. на пиксель | Хэшей/пиксель | Замечание |
|---|---|---|---|
| `space_sky` сейчас | 5 value-noise3 | 40 | + 2 хэш-сетки звёзд |
| Туманность sky q1/q2/q3 (проект) | 4–5 / 12–16 / 24–30 | 32–40 / 96–128 / 192–240 | только пиксели неба; 2/4/6 шагов |
| Кольца q1/q2/q3 (прототип, пиксели кольца) | 8 / 32 / 72 | 64 / 256 / 576 | + аналитика; вне кольца ~0 |
| `earthlike_ocean` q2 | 20 | 160 | spatial, только пиксели сферы |
| `gas_giant_planet` q3 | 30 | 240 | spatial |
| `barren_planet` q2 | ~10 + кратеры | ~81 + норма | spatial |
| `clouds_water` q2 | — | 30–60 шумов на облачный пиксель | измерено 3.6 мс |
| `underwater_creature` | — | SDF-марш 48–96 шагов | измерено ~11 мс |
| Terrain-чанк 33×33 | — | 0 хэшей в fragment (если без микродетали) | CPU: ~0.1–0.3 мс/чанк |
| Terrain fragment-микродеталь | 2–4 derivative-noise | 32–64 | spatial, пиксели планеты |

### 5.3. Рекомендации по бюджетам

- **Цель**: 60 fps (16.7 мс) на RTX 2060 SUPER/ANGLE при 640×480 с PS1-оверлеем; под RDP-окном (1200×900)
  и на слабом GPU — 30+ fps. Тяжёлые полноэкранные шейдеры (туманность/облака/вода/посадка) — в `SubViewport`
  320×240 с `UPDATE_WHEN_VISIBLE` и nearest-апскейлом (PS1 всё равно квантует ×2; стоимость падает в 4 раза;
  проверено в доках: `clouds_water`, `black_hole`, `landing_*` уже рекомендуют этот приём).
- **Кольца**: spatial-квад q2 по умолчанию (≈<0.3 мс даже на полный экран, на квад — меньше), q1 для
  слабых/RDP; q3 только для стоп-кадра/фото. Никакого SubViewport для колец не нужно.
- **Туманность**: q1 (2 шага, 2 окт.) для слабых/RDP; q2 (4 шага, 3 окт.) база; q3 (6 шагов, 4 окт.) фото.
  Не запускать тяжёлый sky в `Realtime` радиационной карты без нужды; крупные октавы, без анимации мелких.
- **Terrain**: ≤ 40–60k треугольников активных чанков (640×480 PS1), ≤ 30–60 draw call'ов; ≤ 1–2 чанка
  (33×33) или 1 чанк (65×65) на кадр, бюджет main-thread ≤ 1–1.5 мс; LRU-кэш ≤ 256–512 мешей (≤ 64 МБ).
- **Общий принцип**: новые тяжёлые эффекты не добавлять одновременно с существующими в одном кадре без
  замера; `quality` из настроек (1/2/3) мапить на все новые шейдеры; на `gl_compatibility` по умолчанию
  quality 1–2 для полноэкранных сцен.
- **Методика замера** (как в §2.5): отдельный запуск Godot Console (`--rendering-method gl_compatibility
  --audio-driver Dummy --disable-vsync -- --zz_res=WxH`, `get_window().size = (W,H)`, проверить
  `get_image().get_size()`), 12 прогревочных кадров, 60–80 замеров `_Process` интервалов, медиана/p95;
  для шейдеров с малой стоимостью — overdraw-стопка (8/24/32 квадов) и наклон; `--write-movie` для
  визуальных кадров, но не для миллисекунд (MJPEG-энкодер доминирует); headless не рендерит — только
  смоук логики/сцены.

---

## 6. Поэтапная дорожная карта

### Этап 0. Исследование (выполнено)
- Аудит, дизайн, прототип колец (удалён), замеры, этот документ.

### Этап 1. MVP колец (первый продакшн-шаг)
**Что:**
1. Core: `PlanetRingData` + `RingGenerator.Generate(PlanetData)` (детерминированно от `planet.Seed`
   через `SeedHelper.Derive`), xUnit-тесты (детерминизм, диапазоны, распределение по типам).
2. Шейдер `assets/shaders/planet_rings.gdshader` (spatial-квад; профиль с 4–5 щелями, 1–2 окт. шума,
   самозатенение, тень планеты с полутенью, фаза HG-смесь, `quality 1..3`, `seed`, `rotation`, `sun_direction`).
3. `SystemFlightView`: создание дочернего `MeshInstance3D` кольца у планеты с `HasRing`, масштаб `R`,
   наклон, обновление `sun_direction`/`rotation` в `UpdatePlanets`; `quality` из настроек.
**Проверка:** movie-кадры (вид сверху, с ребра, кольцо за планетой, кольцо в тени, полёт сквозь плоскость) —
нет `SHADER ERROR`, визуально читаемые щели/тень/самозатенение; замер FPS под `gl_compatibility` (640×480 и
по возможности 1200×900), оверлей-стопка для стоимости; headless-смоук сцены; unit-тесты Core.
**Критерии приёмки:** кольцо корректно перекрывается планетой (depth), не мигает, детерминировано по сиду,
добавка ≤ ~1 мс на RTX 2060 SUPER; без изменений существующих шейдеров.

### Этап 2. Туманность звёздной системы в sky-шейдере
**Что:** новый sky-шейдер (или режим `space_sky`) с 3D-FBM туманностью вдоль `EYEDIR`: 2/4/6 шагов ×
2/3/4 окт., эмиссия+поглощение, аналитическая подсветка у звезды, seed системы (WorldSeed + systemIndex),
`quality`; интеграция в `SystemFlightView` (выбор шейдера неба по наличию туманности/типу системы);
настройка `ProcessMode`/`RadianceSize` неба (проверить, что радиационная карта не пересчитывается зря).
**Проверка:** кадры q1/q2/q3 (640×480 и SubViewport 320×240), отсутствие `SHADER ERROR`, сравнение времени
кадра до/после на одном стенде; визуально — звёзды просвечивают сквозь разреженные участки, туманность
детерминирована, не «плавает» на мелких октавах; headless-смоук.

### Этап 3. Cube-sphere quadtree чанки рельефа
**Что:**
1. Core: `CubeSphere`, `PlanetTerrainNoise` (Height + аналитический Gradient, кратеры/хребты по типу),
   `TerrainLodSelector`, `TerrainChunkBuilder` (33×33, юбки), тесты (детерминизм, границы граней, LOD-инварианты).
2. Представление: `PlanetTerrainRenderer` (ArrayMesh, LRU-кэш, бюджет 1–2 чанка/кадр, лимиты треугольников,
   горизонт-куллинг, фоновые задачи для данных), spatial-материал чанка (нормали из CPU-градиента или в
   fragment; albedo/палитра по высоте/склону; без текстур).
3. `SystemFlightView`: подключение рендерера к планете при приближении (`dist < 6–8 R`), подмена `SphereMesh`;
   floating-origin позиционирование как у планет.
**Проверка:** кадры орбиты/подхода (уровни L0..L4), швы (вид сбоку на границе LOD), детерминизм (одинаковый
сид → одинаковые меши), профилирование CPU-времени постройки/кадра, счётчики чанков/треугольников/памяти;
headless + unit-тесты. Критерий: ≤ 60k треугольников, ≤ 1–2 чанка/кадр, без дыр/трещин, 30+ fps под RDP.

### Этап 4. Аналитические нормали и микродеталь рельефа
**Что:**
1. Общий derivative-noise (2D и 3D value-noise с градиентом; квинтика; при желании ridged/billow-производные)
   — новый include или аккуратное расширение `common.gdshaderinc`.
2. Перевод нормалей существующих шейдеров: `barren_planet`, `aurora_polar_scene`, `rover_camera_lunar`,
   `landing_sand/moon/red/forest/mountain/barren/coast`, `underwater_scene`, `water_*` — по одному за раз,
   с контрольными кадрами «до/после» и замером времени.
3. Гибрид чанков: spatial vertex-дисплейсмент 2–3 окт. + fragment-микродеталь (3D derivative-noise на
   направлении, затухание по расстоянию); нормали — CPU-градиент + аналитический градиент микродетали.
**Проверка:** численный тест в C# (аналитический градиент vs центральная разность, допуск 1e-4),
кадры до/после, отсутствие `SHADER ERROR`, рост FPS на `aurora_polar_scene`/`rover_camera_lunar` (ожидаемо
существенный: минус 36–48 вызовов шума на пиксель попадания).

### Этап 5. Опционально: тень колец на планете, объёмный туман/пыль, GR/Doppler
- Тень кольца на планете: 2–3 тапа плотности кольца в планетном шейдере (в плоскости кольца, направление
  на звезду) — по желанию после MVP колец.
- Spatial-объёмы с `hint_depth_texture` (пыль у станции, туман в посадочных 3D-сценах, облака вблизи);
  Environment Fog (Depth/Height) для посадок; canvas god-rays по `screen_texture`.
- GR/Doppler: sky-версия `black_hole` (искривление луча, диск, доплеровское усиление/смещение цвета диска
  по скорости вращения: `g = 1 / (γ(1 - β·cosθ))`, `Iν ∝ g³` или `g⁴` для интегральной яркости — упрощённо),
  только как небо системы с ЧД/нейтронной звездой; не в ущерб бюджету (quality 1–2).
- Автовыбор качества по `RenderingServer.get_current_rendering_method()` и настройкам.

### Тесты и верификация (общий подход)
- **Core**: xUnit — детерминизм, диапазоны, градиенты, LOD-инварианты, хэши мешей; сборка/тесты запускаются
  вне этого исследования (в задаче запрещены `dotnet build/test`).
- **Шейдеры**: запуск Godot Console `--rendering-method gl_compatibility` с временной сценой `zz_*`;
  в логе grep `SHADER ERROR`/`ERROR`; визуальные кадры — `--write-movie` (AVI/PNG) или `get_image().save_png`
  в temp; никаких временных файлов в репозитории после проверки (префикс `zz_cosren_*`/аналог, удалять).
- **Производительность**: методика §5.3 (отдельный запуск, warmup, p50/p95, overdraw-стопки, 640×480 и
  320×240, сравнение с базой в том же прогоне).
- **Headless**: `tools/run-game.cmd --headless --quit-after 120` — только смоук логики/сцены, не картинка.
- **Регрессия существующих шейдеров**: при изменении `common.gdshaderinc` — контрольные кадры всех
  потребителей (space_sky, earthlike_ocean, boiling, clouds_*, aurora_sky, black_hole, landing_*).

### Риски (сводно)
1. **Ограничения Compatibility**: нет compute/Volumetric Fog/TAA/HDR 2D → всё через CPU + fragment/sky;
   RGBA8 LDR → дизеринг; отсутствие TAA → только детерминированный шум и крупные октавы.
2. **Стоимость full-screen на слабом GPU/RDP-софт-рендере**: держать 320×240/SubViewport и q1–q2; spatial-квад
   для колец; не тащить тяжёлые sky каждый кадр радиационной карты.
3. **Точность/швы terrain**: юбки, одинаковые нормали, кубическая сфера, floating origin; тесты на границах.
4. **CPU-хитчи чанков**: тайм-слайсинг, кэш, фоновые задачи, лимиты.
5. **Порядок прозрачности**: кольцо (spatial, `depth_draw_never`) vs атмосфера (`blend_add`) vs корона;
   проверить кадрами; при необходимости `render_priority`/`SortingOffset` или отказ от additive-оболочки.
6. **Нестыковка масштабов**: системный (R 0.012–0.24 SU, near 0.01) и посадочный (R=300, камера 2.5) —
   разные экземпляры рендерера/параметры, не смешивать; «1 мм/px» — только для посадочного масштаба и
   только как микродеталь/нормаль, не как геометрия.

### Чего НЕ делать
- Не пытаться использовать compute-шейдеры/`RenderingDevice` в Compatibility (не поддерживаются; проверено).
- Не строить весь рельеф планеты одной сеткой/хранить в памяти/текстурах (нет хардкод-ассетов; планета
  бесконечна по детализации — только квадродерево/LOD и процедурный шум).
- Не использовать полноэкранный ray-marched рельеф (`landing_*`) как основной способ рендера планет в
  полёте/геймплее: нет коллизий/физики, дорого по пикселям, ограниченная дальность; это вставки/фоны.
- Не анимировать мелкий шум джиттером/временем без TAA (мерцание); не использовать `rand()`/`TIME` в
  процедурных параметрах, влияющих на геометрию/плотность (детерминизм).
- Не завязываться на `FRAGCOORD`/`SCREEN_PIXEL_SIZE` при `canvas_items` (физические пиксели ≠ логические);
  не использовать `return` в `fragment()`; не писать `smoothstep(edge0>edge1)`.
- Не менять существующие шейдеры/`common.gdshaderinc` без контрольных кадров и без необходимости; новые
  эффекты — отдельными файлами/юниформами.
- Не запускать тяжёлые шейдеры в `SubViewport` с `UPDATE_ALWAYS`, если они не видны; не плодить
  `SubViewport`/`ViewportTexture` в canvas без нужды (feedback loop под ANGLE → чёрный экран).
- Не тащить `dotnet build/test`/тяжёлые прогоны в исследовательские задачи без нужды и не оставлять
  временные файлы (`zz_*`) в репозитории.

---

## 7. Источники и следы проверки

- Godot Engine docs, «Overview of renderers» → Feature comparison (Compatibility: compute shaders ❌,
  RenderingDevice access ❌, Volumetric Fog ❌, TAA ❌, HDR 2D ❌, Fog Depth/Height ✔, Depth/Screen texture ✔,
  Glow ✔, MSAA 2D ❌, RGBA8 LDR, 24-bit depth без reverse Z):
  https://docs.godotengine.org/en/stable/tutorials/rendering/renderers.html
- Godot Engine docs, CanvasItem shaders (built-ins fragment; нет depth-сэмплера; `UV` сверху вниз):
  https://docs.godotengine.org/en/stable/tutorials/shaders/shader_reference/canvas_item_shader.html
- `docs/portal-transition-feasibility.md` — `canvas_items`/физический рендер 1200×900, `hint_screen_texture`
  без BackBufferCopy, ViewportTexture feedback loop, замеры пустой сцены/портала.
- `docs/landing-plan.md`, `assets/shaders/README.md`, шапки шейдеров (бюджеты, замеры, источники формул).
- Рантайм-проверка 4.7.2 (временный зонд `zz_cosren_ring`, удалён): `RenderingServer.get_rendering_device() == null`,
  ANGLE/D3D11 RTX 2060 SUPER, компиляция и стоимость ray-marched колец на 640×480 и 320×240 (таблицы §2.5).
- `src/Gameplay/Ship/SystemFlightView.cs`, `src/Core/Systems/Orbital/SystemScale.cs`, `src/Core/Data/PlanetData.cs`,
  `src/UI/Overlays/Ps1Overlay.cs`, `src/UI/Overlays/WarpOverlay.cs`.
