# Шейдеры

Процедурные шейдеры Godot (Godot Shading Language) для визуального стиля.

## Реализовано

- `planet_background.gdshader` — фон главного меню: звёздное поле, туманность и процедурная
  планета (FBM-континенты, терминатор, спекуляр по воде, облака, атмосферный ореол, эмиссия).
  Параметры (палитра, радиус, вода/газ, эмиссия, seed) задаются из `MainMenu.cs` по `PlanetType`.

Главное меню — текущий визуальный эталон планеты. Следующий шаг — перенести тот же seed-stable
подход на 3D-сферы планет (см. `ROADMAP.md`, P3).

## Материалы Serious Engine (`materials/`)

Пресеты-материалы (`src/UI/Rendering/MaterialPresets.*.cs`) собирают `ShaderMaterial` из этих
шейдеров; имена uniform'ов общие (`base_texture`, `base_color`, `overbright`, `full_bright`,
`double_sided`, `time_seconds`, …) и объявлены в `MaterialPresets.cs`.

- **Base** — `base.gdshader` (opaque, alpha-scissor), `base_transparent.gdshader` (alpha blend,
  без записи глубины), `base_ds.gdshader` / `base_transparent_ds.gdshader` (те же два, но
  `cull_disabled` + `FRONT_FACING`-discard: одна изнанка-плоскость, ноль дублей материала).
- Двухсторонность в рантайме — флаг `double_sided`, полная яркость — `full_bright` через
  `EMISSION`, переяркость — `overbright` (1…2). Туман Environment встроенный (`fog_disabled`
  не ставится).
- Бюджет LowSpec: ни `SCREEN_TEXTURE`/`DEPTH_TEXTURE`, ни кубмапов, ни циклов — одна выборка
  текстуры на слой; анимации (там, где они есть) идут от `time_seconds`, а не от `TIME`.

## Планируется (`SCENARIO.md`, `MEMORY.md`)

- `star.gdshader` — звёзды по спектральному классу (цвет, корона, протуберанцы).
- `nebula.gdshader` — туманности.
- `blackhole.gdshader` — аккреционный диск и гравитационная линза.
- `planet_surface.gdshader` — 3D-планета для экрана системы (реальная геометрия + дисплейс).

> Примечание: шейдеры — единственная допустимая область GDScript-подобного кода (язык шейдеров);
> вся логика — на C# (см. `AGENT.md`, п. 2.1).
