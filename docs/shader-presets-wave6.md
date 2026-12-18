# Шейдерные пресеты Serious Engine в Dark Space — 2026-12-19 (wave 6)

Источник: набор шейдеров Serious Engine (`Base`, `Base_Transparent`, `Add`, `Color`,
`Detail`, `MultiLayer`, `Specular`, `Reflection`, `ReflectionAndSpecular`, `LavaDisplace`,
`Translucent`, `Invisible`). Реализовано 9 параллельными ветками под Godot 4.7.1
(Compatibility/ANGLE, PS1 640×480, LowSpec/H700).

## Что сделано

| Часть | Коммит | Содержимое |
|---|---|---|
| Ядро каталога | `b4c6480` | `src/Core/Rendering/ShaderPresets/**`: 18 пресетов, флаги (double sided/full bright/overbright), alpha/depth/cull, слоты текстур/цветов/float, JSON schema 1 + терпимый импорт, валидация |
| Base | `c72d111` | `base`, `base_transparent`, `base_ds`, `base_transparent_ds`: opaque/alpha-scissor, depth write, DS через `FRONT_FACING` discard + разворот нормали; `MaterialPresets.Base/BaseTransparent/...` |
| Add/Color/Invisible/Translucent | `165097a` | `add`, `add_ds`, `color`, `invisible`, `translucent`: additive без записи глубины, unshaded color, discard, alpha-блендинг; `MaterialPresets.Add/Color/Invisible/Translucent` |
| Detail/MultiLayer | `ccc3f78` | `detail`, `multilayer`: вторая текстура + `detail_tiling`, модуляция; два слоя с тайлингом и alpha-mix; `MaterialPresets.Detail/MultiLayer` |
| Specular/Reflection | `be88c27` | `specular`, `reflection`, `reflection_specular` + DS: фейковый Blinn-Phong блик и equirect-отражение без cubemap, общий `.gdshaderinc`, LowSpec-гейт `low_spec`/`reflection_quality` |
| LavaDisplace | `c357903` | `lava_displace`: вершинные волны `sin((y + time·freq)·ripples)·amplitude` (≤0.75), детерминированный `time_seconds`, detail-слой |
| Хаб | `9e611e8` | `HubMaterialThemeMap` + `HubMaterialTheme`: CRT-контент/свечение, неон, стекло пробирок, пол Detail, стены MultiLayer, невидимые якоря; fallback на `StandardMaterial3D` |
| Полёт | `4d93223` | `FlightMaterialCatalog` + `FlightMaterialTheme`: корпус Base+Specular, панели/док Detail, кольцо MultiLayer+Reflection, маяки Add, лава LavaDisplace, интерьер/экраны; LowSpec переприменяет без пересборки |
| QA/доки | `a6e3adc` | `docs/shader-presets.md` (таблица Serious → Godot), тесты наличия шейдеров/uniform'ов, запрет SCREEN/DEPTH-текстур/cubemap, бюджет текстурных выборок, нейминг partial-методов |

Общий контракт: `src/UI/Rendering/MaterialPresets.cs` — единые имена uniform'ов
(`base_texture`, `detail_texture`, `base_color`, `detail_color`, `detail_tiling`, `base_tiling`,
`reflection_texture/color`, `specular_texture/color`, `amplitude`, `ripples`, `frequency`,
`time_seconds`, `emission_color`, `double_sided`, `full_bright`, `overbright`), загрузчик
`LoadShaderMaterial`, хелперы `SetDoubleSided/SetFullBright/SetOverbright`.

## Проверки

- Сборка: **0 предупреждений / 0 ошибок**.
- Тесты: **7883 unit + 50 integration**, все зелёные.
- Golden `darkspace-snapshot-v9` (`7dcd9848…`) не изменился.
- Шейдеры проверены загрузкой в Godot 4.7.1 на стенде (ANGLE/Compatibility): без `SHADER ERROR`,
  корпус/панель/кольцо/лава/аддитивное свечение/полупрозрачный портал/невидимый маркер — как задумано.

## Бесшовный мир

Материалы — представление существующих мешей в одной сцене: хаб, корабль, интерьер и поверхность
получают один каталог; нет новых сцен, загрузок, шторок и телепортов. Текстуры процедурные от сида,
анимация — через `time_seconds` из симуляции (пауза = статика, реплей совпадает), снимки/golden не
затронуты. LowSpec управляется существующим профилем качества (без reflection/specular-слоёв и
вершинного смещения).

## Ограничения

- Specular/Reflection — фейковые: без cubemap и реальных источников света (Serious-семантика);
  направление блика задаётся uniform'ом.
- Translucent — однопроходное приближение (без второго прохода Serious), нормаль изнанки разворачивается.
- Detail/MultiLayer — умножение/микс в одном draw call, а не отдельные blend-проходы.
- `*_ds`-файлы отличаются от базовых дефолтом `double_sided`; рантайм-двусторонность — через discard.
- Визуальная тонкость (яркость лавы/экранов, «мягкость» блика) подстраивается константами каталога;
  живой прогон на 640×480 стоит проверить глазами на машине с Godot.