# Шейдерные пресеты материалов: Serious Engine → Godot

Справочник по пресетам материалов Dark Space: как типы Serious Engine (Add/Base/Color/Detail/
LavaDisplace/MultiLayer/Reflection/Specular/Translucent/Invisible) ложатся на Godot 4.7.1
(Compatibility/ANGLE), что совпадает буквально, что является приближением, какие ограничения
накладывает LowSpec и как добавить новый пресет, не ломая общий контракт.

Код: `src/UI/Rendering/MaterialPresets*.cs` (namespace `DarkSpace.UI.Rendering`,
`public static partial class MaterialPresets`). Шейдеры: `assets/shaders/materials/<name>.gdshader`
(`res://assets/shaders/materials/`). Текстуры — только процедурные (`GradientTexture2D`,
`NoiseTexture2D`, генераторы), никаких файловых ассетов.

## 1. Правила, общие для всех пресетов

- **Рендер:** Compatibility (OpenGL → ANGLE → D3D11). Запрещены `SCREEN_TEXTURE`, `DEPTH_TEXTURE`,
  `hint_screen_texture`, `hint_depth_texture`, кубмапы и тяжёлые циклы в шейдере.
- **PS1-стиль:** разрешение интерфейса 640×480, пиксельные текстуры (`filter_nearest`), минимум выборок.
- **Бюджет:** не больше **4 текстурных uniform'ов** на шейдер (фактически 0–3);
  1–2 выборки текстуры на слой.
- **Детерминизм:** анимация — только через `uniform float time_seconds`, значение приходит из
  симуляции/представления. `TIME` в шейдере допустим лишь как визуальный fallback и только если
  рядом объявлен `time_seconds` (это проверяет `ShaderPresetAssetsTests`).
- **Нет `System.Random`/`DateTime.Now`/`Guid`:** пресеты ничего не рандомят, все вариации — параметры
  и процедурные текстуры по сиду.
- **Двусторонность:** `render_mode cull_disabled` + в `fragment()`:
  ```glsl
  if (!FRONT_FACING && !double_sided)
  {
      discard;
  }
  ```
  Uniform `double_sided` позволяет переключать сторону в рантайме. У семей Base/Add/Specular/
  Reflection есть парные файлы `*_ds.gdshader` (исторический компромисс этой волны): внутри тот же
  `cull_disabled`, а uniform `double_sided` выставлен по умолчанию `true`, чтобы материал не
  «схлопывался» при переключении. Второй вариант — техдолг, а не образец: новый пресет делается
  одним файлом с uniform'ом.
- **Нормаль задней грани не переворачиваем вручную.** При `cull_disabled` Godot сам разворачивает
  `NORMAL` для обратных граней. Ручной `NORMAL = -NORMAL` (и `n = -n` для расчёта блика/отражения)
  даёт двойной разворот: изнанка тора/панели получает свет «в себя» и рендерится чёрной. Это
  проверяет `ShaderPresetAssetsTests` (запрет на мануальный разворот).
- **Full bright / overbright:**
  - full bright: `ALBEDO = vec3(0.0); EMISSION = tex * color * overbright;`
  - обычный: `ALBEDO = tex * color * overbright;`
  - `overbright` зажимается в `1…2` (`MaterialPresets.SetOverbright`).
- **Имена uniform'ов общие** (константы в `MaterialPresets.cs`): шейдер и C# не должны расходиться.

## 2. Таблица соответствия Serious Engine → Dark Space

| Serious тип | Семантика Serious | Godot-реализация Dark Space | Blend | Cull | Запись глубины |
|---|---|---|---|---|---|
| Base | обычная opaque-поверхность (`BASE_*`) | `base.gdshader`, `base_transparent.gdshader`, `base_ds.gdshader`, `base_transparent_ds.gdshader` | `blend_mix` | `cull_back` / `cull_disabled` у `_ds` | да (`depth_draw_opaque`) |
| Add | аддитивное свечение поверх сцены | `add.gdshader`, `add_ds.gdshader` | `blend_add` | `cull_disabled` | нет (`depth_draw_never`) |
| Color | заливка цветом без расчёта света | `color.gdshader` | `blend_mix` | `cull_disabled` | да |
| Detail | вторая текстура с UV-тайлингом | `detail.gdshader` | `blend_mix` (+ `depth_prepass_alpha`) | `cull_disabled` | да (alpha-scissor) |
| MultiLayer | два слоя с тайлингом и alpha-mix | `multilayer.gdshader` | `blend_mix` (+ `depth_prepass_alpha`) | `cull_disabled` | да (alpha-scissor) |
| Reflection | слой отражения | `reflection.gdshader`, `reflection_ds.gdshader` — **фейковый** слой (fresnel + equirect-подобная текстура) | `blend_mix` + аддитивный вклад | `cull_disabled` | нет |
| Specular | слой блика | `specular.gdshader`, `specular_ds.gdshader` — **фейковый** блик (Блинн-Фонг по фиксированному свету) | `blend_mix` + аддитивный вклад | `cull_disabled` | нет |
| Translucent | полупрозрачность | `translucent.gdshader` | `blend_mix` | `cull_disabled` | нет (`depth_draw_never`) |
| LavaDisplace | вершинное смещение «лавы» | `lava_displace.gdshader` (`sin((y + time*freq)*ripples)*amplitude`) | `blend_mix` | `cull_disabled` | да |
| Invisible | материал не рисуется | `invisible.gdshader` (`discard` в `fragment`) | — | — | нет |

### Что совпадает буквально

- режимы смешивания: Add — аддитивный (`blend_add`), Translucent — альфа (`blend_mix`);
- отсутствие записи глубины у Add/Translucent/Specular/Reflection;
- отсечение задних граней и двусторонность через `FRONT_FACING` + `discard`;
- флаги `full_bright` (без расчёта света) и `overbright` (множитель текстуры) — прямая калька
  `BASE_FULL_BRIGHT`/`BASE_OVERBRIGHT`;
- Detail: UV второй текстуры масштабируются `detail_tiling`, модуляция `DST_COLOR * SRC_COLOR`
  ложится на умножение `ALBEDO`; скрытого `×2` нет (в Serious деталь центрирована около 0.5,
  у нас — около 1.0), переяркость задаёт только `overbright`, а `use_vertex_color` добавляет
  цвет плитки из `COLOR`;
- MultiLayer: два слоя с тайлингом и alpha-mix; вес слоя = альфа текстуры × альфа `detail_color`
  (у непрозрачного процедурного зерна силу слоя задаёт материал, иначе он заменял базу целиком);
- LavaDisplace: формула смещения и предел `amplitude <= 0.75`;
- alpha-scissor как в Serious Base/Detail (порог `alpha_scissor`, в Detail/MultiLayer — константа 0.5).

### Что approximated (сознательные упрощения)

- **Specular/Reflection** — не PBR и не настоящие отражения: нет cubemap и `SCREEN_TEXTURE`
  (запрещены в Compatibility/LowSpec). Блик — Блинн-Фонг по фиксированному `light_direction`,
  отражение — тайлинг процедурной текстуры с fresnel-весом (`reflection_fresnel`); это читается как
  «мокрый металл», но не как зеркало.
- **Translucent** — в Serious это двухпроходный материал; у нас один проход с альфа-смешиванием и
  сортировкой объектов движком. Пересекающиеся полупрозрачные меши могут сортироваться неверно —
  принятый компромисс (для устойчивости используйте alpha-scissor/depth-prepass).
- **MultiLayer** — ровно два слоя, смешанных по весу второй текстуры (её альфа × альфа
  `detail_color`); произвольного количества слоёв и масок Serious нет (бюджет LowSpec).
- **Invisible** — не отсутствие шейдера, а `invisible.gdshader` с безусловным `discard`:
  материал существует, но не рисуется и не пишет глубину.
- **`*_ds.gdshader`** — дубликаты вместо одного uniform-варианта (см. §1 и §8).

## 3. Каталог пресетов (18 id, 10 семей)

Каждый id — публичный фабричный метод `MaterialPresets.<id>(...)`.

| id | Serious | Шейдер | Особенности |
|---|---|---|---|
| `Base` | Base | `base.gdshader` | opaque, `cull_back`, alpha-scissor 0.5 |
| `BaseTransparent` | Base | `base_transparent.gdshader` | `blend_mix`, `depth_draw_never` (`BASE_TRANSLUCENT`) |
| `BaseDoubleSided` | Base | `base_ds.gdshader` | `cull_disabled`, `double_sided = true` |
| `BaseTransparentDoubleSided` | Base | `base_transparent_ds.gdshader` | прозрачный + двусторонний |
| `Add` | Add | `add.gdshader` | `blend_add`, `unshaded`, `depth_draw_never` |
| `AddDoubleSided` | Add | `add_ds.gdshader` | аддитивный + двусторонний |
| `Color` | Color | `color.gdshader` | unshaded заливка, текстуры нет |
| `Invisible` | Invisible | `invisible.gdshader` | безусловный `discard` |
| `Translucent` | Translucent | `translucent.gdshader` | alpha, `depth_draw_never` |
| `Detail` | Detail | `detail.gdshader` | вторая текстура × `detail_tiling` |
| `MultiLayer` | MultiLayer | `multilayer.gdshader` | два слоя: `base_tiling` + `detail_tiling` |
| `LavaDisplace` | LavaDisplace | `lava_displace.gdshader` | `amplitude`, `ripples`, `frequency`, `time_seconds` |
| `Specular` | Specular | `specular.gdshader` | фейковый блик, `specular_power`, `light_direction` |
| `SpecularDoubleSided` | Specular | `specular_ds.gdshader` | блик + двусторонний |
| `Reflection` | Reflection | `reflection.gdshader` | фейковое отражение, `reflection_fresnel` |
| `ReflectionDoubleSided` | Reflection | `reflection_ds.gdshader` | отражение + двусторонний |
| `ReflectionAndSpecular` | Specular | `reflection_specular.gdshader` | блик + отражение в одном проходе |
| `ReflectionAndSpecularDoubleSided` | Specular | `reflection_specular_ds.gdshader` | то же + двусторонний |

Восемь файлов имеют `_ds`-пару; `invisible` реализован шейдером с `discard`, engine-only id в
каталоге нет.

## 4. Единые имена uniform'ов

| uniform | Тип | Зачем |
|---|---|---|
| `base_texture` | `sampler2D` | основной цвет/альбедо |
| `detail_texture` | `sampler2D` | второй слой (Detail/MultiLayer/LavaDisplace) |
| `reflection_texture` | `sampler2D` | фейковое отражение |
| `specular_texture` | `sampler2D` | фейковый блик |
| `base_color` | `vec4` | тинт основного слоя |
| `detail_color` | `vec4` | тинт второго слоя |
| `detail_tiling` | `vec2`/`float` | тайлинг UV второго слоя |
| `base_tiling` | `vec2`/`float` | тайлинг UV основного слоя |
| `reflection_color` | `vec4` | цвет/сила отражения |
| `specular_color` | `vec4` | цвет/сила блика |
| `emission_color` | `vec4` | цвет свечения/эмиссии (Add, full bright, лава) |
| `amplitude` | `float` | амплитуда вершинного смещения, `0…0.75` |
| `ripples` | `float` | плотность волн |
| `frequency` | `float` | скорость волн |
| `time_seconds` | `float` | игровое время для анимации (детерминизм) |
| `double_sided` | `bool` | рисовать обе стороны (`FRONT_FACING` + `discard`) |
| `full_bright` | `bool` | без расчёта света (`EMISSION` вместо `ALBEDO`) |
| `overbright` | `float` | множитель текстуры `1…2` |
| `ambient_fill` | `float` | ambient-пол читаемости `0…0.35`: доля тинта в `EMISSION`, чтобы ночная сторона не была чёрной |

Имена — константы `MaterialPresets.*Param`; C# ставит их через `SetShaderParameter`. Хелперы:
`MaterialPresets.LoadShaderMaterial("name")`, `SetDoubleSided(material, bool)`,
`SetFullBright(material, bool)`, `SetOverbright(material, float)`.

Семейные добавки (не входят в общий контракт, живут в своих partial-файлах):
`alpha_scissor` (Base/Detail), `specular_power`, `light_direction`, `reflection_fresnel`,
`reflection_quality`, `low_spec` (Specular/Reflection).

## 5. LowSpec-ограничения

- Никаких `hint_screen_texture`, `hint_depth_texture`, `SCREEN_TEXTURE`, `DEPTH_TEXTURE`, кубмапов и
  `textureLod` в циклах: на H700/ANGLE это просадка в кадр и артефакты.
- Не больше **4** текстурных uniform на шейдер (сейчас 0–3) и 1–2 выборок на слой.
- Все анимации — `time_seconds`; при `time_seconds <= 0` (пауза/меню/тесты) шейдер обязан выглядеть
  корректно в статике.
- `LavaDisplace` смещает вершины: `amplitude <= 0.75` (`hint_range(0.0, 0.75)`), иначе силуэт
  «рвётся» и ломается восприятие масштаба в бесшовном мире.
- Прозрачные пресеты (Add/Translucent/Specular/Reflection) не пишут глубину и не должны закрывать
  HUD: сортировка остаётся за движком.
- `full_bright`/`overbright` не заменяют освещение сцены — днём на поверхности они не «спасают»
  тёмную текстуру, а только убирают затенение.
- `low_spec` в Specular/Reflection отключает дорогие ветки (второй слой/уточнение), не меняя силуэт.

## 6. Как добавить новый пресет

1. **Шейдер:** `assets/shaders/materials/<name>.gdshader`, `shader_type spatial;`, объявить только
   нужные uniform'ы из таблицы §4, соблюсти бюджет текстур и запреты LowSpec.
   Двусторонность — `render_mode cull_disabled;` + `if (!FRONT_FACING && !double_sided) discard;`
   (новый пресет не получает `_ds`-пару).
2. **C#:** новый файл `src/UI/Rendering/MaterialPresets.<Семья>.cs` с
   `public static partial class MaterialPresets` (namespace `DarkSpace.UI.Rendering`).
   Файл `MaterialPresets.cs` **не трогать** — он общий для параллельных работ.
3. **Метод пресета:** публичный `public static ShaderMaterial <Семья>(...)`; имя шейдера — в
   `const string ...ShaderName`, путь — только через `MaterialPresets.ShaderDirectory` /
   `LoadShaderMaterial`, без литералов `res://`.
4. **Документация:** добавить id в таблицу §3 и, если появились новые uniform'ы, в §4 и в константы
   `MaterialPresets.cs` (общий контракт — согласовать, а не переписать молча).
5. **Тесты:** `tests/UnitTests/ShaderPresetAssetsTests.cs` (каталог, наличие файла, required
   uniform'ы, бюджет, запреты, `FRONT_FACING`, `time_seconds`, `amplitude`) и
   `tests/UnitTests/ShaderPresetNamingTests.cs` (методы, пути, совпадение доков с каталогом).
   Каталог в тестах — единственное место, где перечислены 18 id: добавление пресета = обновить
   каталог и доки.
6. **Проверки:** `dotnet build DarkSpace.sln`, `dotnet test tests/UnitTests/UnitTests.csproj`,
   затем смоук ниже.

## 7. Смоук: headless Godot + витрина без новых сцен

Новых игровых сцен/загрузок/шторок для пресетов **не добавляем** (AGENT.md §3.2). Витрина —
существующие `MainMenu` (планета), 3D-хаб станции и полёт: там пресеты видны на корпусе, стекле,
лавовых вентах и вывесках.

```bat
rem 1) сборка и юнит-тесты (шпаргалка: tools\build-and-test.cmd)
dotnet build DarkSpace.sln
dotnet test tests\UnitTests\UnitTests.csproj

rem 2) импорт шейдеров и старт без окна: ошибки компиляции шейдеров попадут в лог
tools\run-game.cmd --headless --quit-after 120

rem 3) витрина на Compatibility/ANGLE (RDP-safe)
tools\open-editor.cmd --headless --quit
tools\run-game.cmd --rendering-method gl_compatibility
```

Что смотреть в витрине:

- меню: планета не «пересвечена» без причины (`overbright` только там, где задумано);
- хаб станции: вывески/экраны светятся аддитивно и не пишут глубину (не «съедают» HUD);
- полёт: корпус с `Detail`/`Specular` читается, лава/плазма смещается по `time_seconds`;
- пауза (`time_seconds` не растёт) — картинка статична, без дрожания и «дыхания»;
- LowSpec: кадр не проваливается, в логе нет предупреждений про `SCREEN_TEXTURE`/кубмапы.

Headless-успех подтверждает только запуск и импорт, не визуальное качество; визуал проверяется
глазами на Compatibility, без переключения на Vulkan.

## 8. Ограничения и техдолг

- Serious-материалы с произвольным числом слоёв, масками и двухпроходной прозрачностью не
  воспроизводятся один-в-один: это приближение в бюджете LowSpec.
- Фейковые блик/отражение не зависят от источников света сцены: `light_direction` фиксирован,
  при смене освещения слой не пересчитывается.
- **`*_ds`-пары** (Base/Add/Specular/Reflection) расходятся с контрактом «один шейдер + uniform»:
  поддержка двух веток стоит времени на правки в двух файлах. План вытеснения — свести `_ds` к
  `double_sided` в одном файле; это отдельная задача, сейчас тесты фиксируют фактическое поведение.
- Пресеты пока применяются точечно (хаб/полёт); единый реестр материалов для стриминга бесшовного
  мира — следующий шаг, отдельная задача.

## 9. Проверки в CI

| Тест | Что гарантирует |
|---|---|
| `ShaderPresetAssetsTests` | все 18 id каталога резолвятся в `.gdshader`, required uniform'ы объявлены, нет `SCREEN_TEXTURE`/`DEPTH_TEXTURE`/`hint_screen_texture`/кубмапов, ≤4 текстурных uniform, `double_sided` реализован через `FRONT_FACING`+`discard` без ручного разворота `NORMAL`, `ambient_fill` уходит в `EMISSION`, `time_seconds` для анимаций, `amplitude <= 0.75`, blend/depth Add и Translucent |
| `ShaderPresetNamingTests` | partial-файлы держат общий namespace/класс, каждый id каталога — публичный метод, имена шейдеров из C# есть в каталоге и на диске, нет хардкода `res://` вне общего файла, таблицы этого документа совпадают с каталогом |

Оба набора читают исходники и шейдеры как текст, поэтому не тянут движок в unit-тесты; файловые
проверки включаются, когда в репозитории появляется первый `.gdshader` материалов.
