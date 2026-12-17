# Поглощение текущего кадра порталом: исследование механизмов (Godot 4.7.1, Compatibility / ANGLE)

> Цель: переходы вида «текущий кадр (3D + HUD / меню) затягивается в синий фрактальный портал → портал
> полностью перекрывает экран → плавно раскрывается новый кадр» (ESC, New Game / Continue, загрузка и т.п.).
> Это исследование механизмов захвата кадра; сам шейдер морфинга/«натягивания» делается параллельно.
> Продакшн-код не менялся. Все тесты — временные GDScript-сцены `zz_abseng_*` (удалены после снятия результатов).

## 0. Условия стенда и краткий вывод

Стенд: Windows/RDP, Godot 4.7.1 mono console, `--rendering-method gl_compatibility`, ANGLE → D3D11
(RTX 2060 SUPER), autoload `Ps1Overlay` активен. В интерактивном запуске окно 1280×960 зажимается RDP-рабочим
столом до 1280×900, поэтому при `stretch=canvas_items`, `aspect=keep` реальный рендер идёт в **1200×900 (4:3)**,
логический `visible_rect` = **640×480** (масштаб 1.875). `--write-movie` пишет кадры 1280×960, но это апскейл
того же рендера 1200×900 (см. §1.4). Все проверки «по механике» сняты с movie-кадров, точные пиксельные
измерения — с `Viewport.GetTexture().GetImage()` без movie.

| Механизм | Результат под Compatibility/ANGLE |
|---|---|
| `uniform sampler2D screen_tex : hint_screen_texture` на `ColorRect` в `CanvasLayer 90` | **Работает.** Захватывает 3D-вьюпорт + все CanvasLayer ниже 90 (HUD, меню) в том же кадре. `BackBufferCopy` **не нужен** (движок сам вставляет копию backbuffer). |
| `BackBufferCopy` (Viewport) перед оверлеем | Работает идентично, но не требуется. `COPY_MODE_RECT` с неполным прямоугольником даёт чёрный экран вне rect — легко ошибиться при `canvas_items`. |
| Обратная связь (оверлей видит сам себя через `screen_texture`) | **Нет.** Копия делается до отрисовки оверлея; за 8 кадров затухание `×0.8` не накопилось (константа 0.8 каждый кадр). |
| Живой `GetViewport().GetTexture()` (ViewportTexture рут-вьюпорта) в `ShaderMaterial` | **Не работает: чёрный экран** (GL-feedback loop; ANGLE/D3D11 возвращает 0, ошибок в консоль нет). |
| Снимок `GetViewport().GetTexture().GetImage()` → `ImageTexture` | Работает: `RGBA8`, без flip, цвета точные. `get_image()` 3.6–4.8 мс + `create_from_image()` 0.6–0.8 мс (1200×900). Снимает **последний отрисованный** кадр (включая слои 90/100, если они были видимы). |
| Оверлей как ребёнок сменяемой сцены | Умирает вместе со сценой → на пике портала происходит жёсткий скачок на новую сцену. |
| Оверлей на `root` / `Reparent(GetTree().Root)` / autoload | **Работает:** переживает `ChangeSceneToFile`, портал скрывает своп, затем плавно раскрывает новый кадр. |
| Взаимодействие с `Ps1Overlay` (layer 100) | Оверлей на 90 обрабатывается PS1 как обычно; `screen_texture` под PS1 работает (см. §4). |

Итог: **рекомендуемый механизм — `hint_screen_texture` + постоянный (persistent) оверлей на layer 90,
переживающий смену сцены; живой ViewportTexture не использовать, снапшот не нужен.**

---

## 1. `hint_screen_texture` на полноэкранном `ColorRect` (layer 90)

### 1.1. Тестовый шейдер

```glsl
// zz_abseng_cap.gdshader (временный)
shader_type canvas_item;
uniform sampler2D screen_tex : hint_screen_texture, filter_linear, repeat_disable;
uniform int mode = 0; // 0 pass, 1 invert_r, 2 decay, 3 uv dbg, 4 fragcoord probe
uniform float gain = 0.8;

void fragment() {
    vec4 s = texture(screen_tex, SCREEN_UV);
    if (mode == 0)      COLOR = vec4(s.rgb, 1.0);
    else if (mode == 1) COLOR = vec4(1.0 - s.r, s.g, s.b, 1.0);
    else if (mode == 2) COLOR = vec4(s.rgb * gain, 1.0);
    ...
}
```

Сцена: 3D `BoxMesh` (оранжевый, unshaded) + камера; `CanvasLayer 1` — жёлтый прямоугольник HUD (0,0,60×40);
`CanvasLayer 20` — зелёная полоса справа (580..640); `CanvasLayer 50` — бирюзовый прямоугольник снизу-слева;
`CanvasLayer 90` — оверлей с шейдером выше.

### 1.2. Результаты (movie-кадр 1280×960, PS1 выключен для чистоты цвета)

| Режим | HUD L1 (50,50) | 3D бокс (640,480) | L20 (1260,100) | L50 (10,950) | Фон (200,100) |
|---|---|---|---|---|---|
| `mode=0` pass, без BackBufferCopy | (255,255,0) жёлтый | (254,127,0) оранжевый | (0,254,1) зелёный | (0,255,255) бирюзовый | (4,4,13) |
| `mode=1` инверсия R | (0,254,1) | (0,127,0) | (255,255,0) | (255,255,255) | (248,4,13) |
| `mode=2` decay ×0.8, кадры 1..8 | (204,203,0) каждый кадр | (202,102,0) каждый кадр | (0,204,0) | (0,203,203) | (5,3,10) |

Выводы:
- `screen_texture` **без `BackBufferCopy`** захватывает и 3D-вьюпорт, и все 2D-слои ниже оверлея (layer 1, 20, 50).
  Работает уже с первого видимого кадра (в тесте `decay` значения одинаковы с кадра 1 по 8 — пустого первого кадра нет).
- `mode=2` (×0.8) не затухает со временем → оверлей **не захватывает сам себя** и не накапливает feedback.
- `BackBufferCopy.COPY_MODE_VIEWPORT` перед `ColorRect` даёт ровно те же значения (204,203,0 / 202,102,0 / …).
- `BackBufferCopy.COPY_MODE_RECT` с `rect = Rect2(0,0,640,480)` дал зелёный L20 и бирюзовый L50 = **(0,0,0)**:
  прямоугольник трактуется не так, как ожидается при `canvas_items` (масштаб 2×), и всё вне него — чёрное.
  **Вывод: `BackBufferCopy` не добавлять; если всё же нужен — только `COPY_MODE_VIEWPORT`.**
- Слои выше 90 (PS1 на 100) в `screen_tex` не попадают; PS1 обрабатывает уже результат оверлея (§4).

### 1.3. Цепочка absorb/reveal с реальным `fractal_portal.gdshader`

Временный `zz_abseng_mix.gdshader` = копия `assets/shaders/fractal_portal.gdshader`, у которой строка
`COLOR = vec4(clamp(col, 0.0, 1.0), clamp(intensity, 0.0, 1.0));` заменена на мост:

```glsl
uniform sampler2D screen_tex : hint_screen_texture, filter_linear, repeat_disable;
uniform float phase = 0.0;   // 0 = absorb, 1 = release
uniform float cover = 0.0;   // 0..1 покрытие порталом
uniform float warp = 0.0;    // 0..1 сила «натягивания» кадра
uniform vec2  portal_center = vec2(0.5, 0.5);
uniform float portal_radius = 0.0;
...
vec3 portal_rgb = clamp(col, 0.0, 1.0);
float aspect = resolution.x / max(resolution.y, 1.0);
float dist = length((SCREEN_UV - portal_center) * vec2(aspect, 1.0));
vec2 pull_uv = portal_center + (SCREEN_UV - portal_center) * (1.0 + warp * 0.6 * smoothstep(0.9, 0.0, dist));
vec3 scr = texture(screen_tex, clamp(pull_uv, vec2(0.0), vec2(1.0))).rgb;
if (phase < 0.5) {
    float radius = mix(-0.3, 1.7, cover);
    float m = 1.0 - smoothstep(radius - 0.02, radius + 0.28, dist);
    COLOR = vec4(mix(scr, portal_rgb, m), 1.0);
} else {
    float hole = smoothstep(portal_radius - 0.15, portal_radius + 0.02, dist);
    COLOR = vec4(mix(portal_rgb, scr, mix(1.0, hole, cover)), 1.0);
}
```

(В продакшн-шейдере `aspect` уже объявлен в `fragment()`; имена переменных нужно подбирать без конфликтов —
компилятор Godot падает с `SHADER ERROR: Redefinition of 'd'`. Это единственная ошибка компиляции за тесты.)

### 1.4. `stretch=canvas_items`, 640×480 → 1280×960, UV vs SCREEN_UV, пиксельность

Замеры (шейдеры-зонды `mode=3` — `SCREEN_UV.x` в R, `UV.x` в G; `mode=4` — `FRAGCOORD*SCREEN_PIXEL_SIZE`; `mode=6/7` — бинарные пороги):

- **Интерактивный запуск (без movie), окно 1280×900 → рендер 1200×900:**
  - `SCREEN_UV == UV` по всему кадру (в точке (600,450) оба 0.5; (1190,90) → 0.99). Оба нормированы на 0..1
    области контента 4:3 (1200×900); `get_image()` возвращает ровно 1200×900 без чёрных полос.
  - `FRAGCOORD` — в физических пикселях 1200×900 (при x=550 порог 600 не пройден, при x=1000 — пройден).
  - `SCREEN_PIXEL_SIZE = (1/1200, 1/900)` (проба `SCREEN_PIXEL_SIZE.x*1000 = 0.83` → B=212).
  - `Window.size = DisplayServer.window_get_size() = (1280, 900)`, `Viewport.GetVisibleRect().Size = (640, 480)`,
    `content_scale_factor = 1.0`.
- **`--write-movie`:** кадры AVI 1280×960 (жёлтый HUD 0..119 px = 2× от логических 60, зелёная полоса с 1160 = 2×580),
  но `SCREEN_UV`, `FRAGCOORD` и `SCREEN_PIXEL_SIZE` соответствуют рендеру **1200×900** (при movie-x=1260
  `FRAGCOORD.x < 1200`, `SCREEN_PIXEL_SIZE.x*1000 ≈ 0.83`), т.е. Movie Maker отдаёт апскейленный кадр.
  Для точных пиксельных измерений movie-кадры не использовать; для проверки механизма — удобны.
- **`ViewportTexture.get_size()` врёт при `canvas_items`:** `GetViewport().GetTexture().get_size()` вернул
  `(2250, 1688)` (логические 640×480 × 1.875²), тогда как `get_image().get_size()` = `(1200, 900)`, а
  `GetVisibleRect().Size` = `(640, 480)`. Не брать размер из `ViewportTexture.get_size()`.
- Для оверлея: `ColorRect` с `SetAnchorsPreset(FullRect)` автоматически занимает весь контент 4:3; `UV` и
  `SCREEN_UV` совпадают. Для портала/ворпа использовать `UV`/`SCREEN_UV` + `resolution = GetVisibleRect().Size`
  (640×480, аспект 4:3 сохраняется при любом окне благодаря `aspect=keep`). **Не завязываться на
  `FRAGCOORD`/`SCREEN_PIXEL_SIZE`** — они зависят от физического размера окна (и по-разному ведут себя в movie).
- `hint_screen_texture` с `filter_linear` даёт гладкую выборку при варпе; в проекте
  `textures/canvas_textures/default_texture_filter=0` (nearest), поэтому фильтр в шейдере указывать явно.

---

## 2. ViewportTexture: живой vs снапшот `ImageTexture`

### 2.1. Живой `GetViewport().GetTexture()` — НЕ РАБОТАЕТ

Тест `zz_abseng_tex.gd`: `mat.set_shader_parameter("view_tex", get_viewport().get_texture())` в `_Ready`
(или позже, на 3-м кадре), оверлей в `CanvasLayer 90`, шейдер читает `texture(view_tex, UV)`.

- Привязка в `_Ready` (до/во время добавления оверлея): кадры 1..8 — **полностью чёрные** (0,0,0) во всех
  точках (и 3D, и HUD, и фон). С PS1 поверх — тоже чёрный.
- Привязка на 3-м кадре (оверлей до этого скрыт): кадры 1–2 — нормальная сцена (оверлей скрыт), с кадра 3 —
  **чёрный экран**. Ошибок/предупреждений о feedback loop в консоли нет.
- Причина: сэмплирование рут-вьюпорта, в который в этот же момент рисует оверлей, — GL-feedback loop;
  ANGLE/D3D11 отдаёт нули. Наличие/отсутствие PS1 и задержка привязки ничего не меняют.
- До привязки uniform `sampler2D` по умолчанию содержит **белую текстуру движка** — если оверлей видим с
  непривязанным `view_tex`, он заливает экран белым (наблюдалось: «снимок» первого кадра получился белым).
  Обязательно держать оверлей скрытым до привязки текстуры.

### 2.2. Снапшот `GetImage()` → `ImageTexture` — работает, но с оговорками

```gdscript
# zz_abseng_tex.gd (временный): оверлей скрыт до кадра съёмки
var img := get_viewport().get_texture().get_image()   # 1200x900, RGBA8, верх-вниз как на экране
var tex := ImageTexture.create_from_image(img)        # 0.6-0.8 мс
mat.set_shader_parameter("view_tex", tex)
overlay.visible = true
```

- **Формат/ориентация:** `Image` 1200×900, `FORMAT_RGBA8`, без вертикального переворота (жёлтый HUD остался
  сверху-слева, бирюзовый — снизу-слева), цвета точные (255,255,0 / 50,153,255 / …), альфа 255.
- **Что попадает в снимок:** последний **полностью composited** кадр (прошлый кадр) — 3D + все CanvasLayer,
  **включая сам оверлей (layer 90) и PS1 (layer 100), если они были видимы**. В тесте с PS1 выключенным и
  скрытым оверлеем снимок чистый; при включённом PS1 снимок уже прошёл PS1 (пикселизация/квантование/дизеринг/
  виньетка/скан-линии), а затем рисование его под layer 100 **обрабатывает PS1 повторно**: жёлтый HUD в углу
  (50,50) стал (215,214,0) на живом кадре и (184,183,0) после двойной обработки (двойная виньетка/скан-линии).
  То есть чистый снапшот требует кадра со скрытыми оверлеем и PS1, иначе — двойной PS1.
- **Скорость (1200×900, ANGLE):** `GetImage()` 3.6–4.8 мс (синхронный readback GPU→CPU), `CreateFromImage()`
  0.6–0.8 мс (первый вызов в одном прогоне дал 53 мс — разовый прогрев). Память RGBA8 ≈ 4.3 МБ.
- **Задержка:** снимок берётся из прошлого кадра; в `_Ready` до первого кадра он пустой/белый.
- Для перехода «поглощение → своп → раскрытие» снапшот **не нужен**: во время absorb старая сцена ещё под
  оверлеем и даёт живой кадр через `screen_texture`, а во время release под оверлеем уже новая сцена.
  Снапшот имел бы смысл только для заморозки старого кадра после его удаления/скрытия (не требуется).

---

## 3. Смена сцены на пике портала и постоянство оверлея

### 3.1. Текущий поток (по коду, без изменений)

- `project.godot`: autoload только `Ps1Overlay` (`res://src/UI/Overlays/Ps1Overlay.tscn`), `WarpOverlay`
  в autoload **нет**. `stretch/mode="canvas_items"`, `aspect="keep"`, viewport 640×480, окно 1280×960.
- `Ps1Overlay.cs`: `Node`-autoload, в `_Ready` создаёт `CanvasLayer(Layer=100)` + `ColorRect(FullRect)` с
  `ps1_postprocess.gdshader` (`pixel_size=2`, `color_levels=14`, `dither=0.35`, `scanlines=0.03`, `vignette=0.16`).
  `hint_screen_texture` без `BackBufferCopy`.
- `WarpOverlay.cs`: `CanvasLayer` (`Layer=90`), сцена `WarpOverlay.tscn` (`visible=false`, `layer=90`, скрипт).
  В `_Ready` создаёт `ColorRect` + `ShaderMaterial(fractal_portal.gdshader)`; `Play(duration, onComplete)`:
  `progress` 0→1 линейно, `intensity` = альфа: 0..0.25 нарастание, 0.25..0.75 = 1, 0.75..1 затухание.
  В `_Process` при `timeline >= 1`: **сначала `ResetPlayback()`** (`Visible=false`, `progress=0`, `intensity=0`,
  `_playing=false`), **потом `callback?.Invoke()`**. Т.е. к моменту смены сцены портал уже скрыт и погашен,
  а затухание 0.75..1.0 раскрывает ту же старую сцену; затем `ChangeSceneToFile` делает жёсткий скачок.
  `MouseFilter = Ignore` (ввод не блокируется).
- `MainMenu.cs`: `_warp = Instantiate<WarpOverlay>()` → `AddChild(_warp)` (ребёнок корня меню, строка ~72).
  `OnNewGame` (seed → `GameContext.StartNew` → `ChangeSceneWithWarp(GameScene)`) и `OnContinue`
  (`await SaveManager.LoadAsync()` → `StartNew` → `ChangeSceneWithWarp`). `ChangeSceneWithWarp`:
  `_warp.Play(0.75f, () => GetTree().ChangeSceneToFile(scenePath))` (строки 181–189). Защита от повторного
  запуска — только `_warp.IsPlaying` в `OnNewGame`/`ChangeSceneWithWarp`; `OnGuide/OnSettings/Quit` не проверяют.
- `SystemFlightView.cs`: `_warp = Instantiate<WarpOverlay>()` → `AddChild(_warp)` (ребёнок `Node3D`-корня, ~128).
  ESC (когда нет модальных панелей и `!_leaving`): `_leaving = true`, скрывает `Help/Status/TargetInfo`,
  `Input.MouseMode = Visible`, `_warp.Play(0.65f, () => GetTree().ChangeSceneToFile("res://src/UI/Menus/MainMenu.tscn"))`
  (строки 560–569). После `_leaving` `_Process` выходит сразу → симуляция и 3D замирают, HUD остаётся на экране
  (удобно для absorb). HUD — `CanvasLayer "Hud"` (слой по умолчанию 1), ниже 90.
- Вне варпа: `UniverseOverview.cs` (`OnBackPressed` → `ChangeSceneToFile(MainMenu.tscn)`) и
  `StarSystemView.cs` (`HandleKey(Escape)` → `ChangeSceneToFile(MainMenu.tscn)`) переключают сцену напрямую.

### 3.2. Тест «поглощение → своп на пике → раскрытие»

Сцена A (3D бирюзовый бокс + жёлтый HUD-стик L1) → сцена B (3D пурпурный бокс + зелёный HUD-стик L1).
Контроллер `zz_abseng_a.gd` (`CanvasLayer 90`, `zz_abseng_mix.gdshader`): absorb 0.30 с → на `elapsed >= absorb`
вызов `ChangeSceneToFile(B)` → opaque hold 0.07 с → release 0.30 с → скрыть оверлей. Варианты владения:
`persist=scene` (ребёнок A), `persist=root` (reparent на `GetTree().Root` до старта), `persist=reparent`
(reparent на 1-м кадре `_Process`).

Лог (proc_frame — `Engine.get_process_frames()`):

```
persist=root: A ready proc_frame=0 → start ctl_parent=root → swap call frame=10 proc_frame=9
              → B ready proc_frame=9 (current_scene=SceneB) → B process frame=1 proc_frame=10
              → done proc_frame=20
persist=reparent: ctl reparented -> root proc_frame=0 → далее идентично root.
persist=scene: swap call ctl_parent=SceneA → B ready proc_frame=9 → «done» НЕ наступает (контроллер умер).
```

Покадровая классификация (movie, 30 fps, PS1 выкл.):

| Кадры | `persist=root` / `reparent` | `persist=scene` |
|---|---|---|
| 1–5 | absorb: жёлтый HUD A + синий бокс A, портал растёт из центра, кадр натягивается | то же |
| 6–9 | портал закрывает всё больше; на 9 — полный портал (A уже не видно) | то же |
| 10–11 | **полный портал** (своп B произошёл под ним, кадр неподвижен) | **сразу B** (зелёный HUD, пурпурный бокс) — жёсткий скачок |
| 12–15 | раскрытие: в отверстии/по краям появляется **B** (зелёный HUD, бокс A-цвет → B-цвет через смесь с порталом) | B без перехода |
| 16–18 | B полностью проявился (HUD (0,254,1), бокс (255,49,203), фон (4,4,13)) | B |
| 20+ | оверлей скрыт, чистый B | B |

- **`persist=root` и `persist=reparent` дают идентичный результат**: оверлей на `root` переживает
  `ChangeSceneToFile`; холд 2 кадра полностью скрывает своп; release показывает **новую** сцену B (её живой кадр
  через `screen_texture`), а не старую A.
- `ChangeSceneToFile` (deferred) в тесте завершился **в том же process-frame** (proc_frame 9): `_Ready` сцены B
  выполнился сразу, первый `_Process` B — на следующем кадре. Синхронная тяжёлая часть `_Ready` новой сцены
  (например, `SystemFlightView.StartLocalHost/BuildScene`) происходит, пока портал непрозрачен.
- **`hold=0`**: своп срабатывает на первом же кадре, где `elapsed >= absorb` (важно: не привязывать своп к
  ветке «фаза hold», иначе при `hold=0` своп не произойдёт вовсе — воспроизведённый баг прототипа).
  Покадрово: 7–12 полный портал, 13 первое частичное раскрытие, 14–16 проявление B, 17+ B. Чёрных/пустых
  кадров нет; но для страховки от hitch новой сцены лучше держать opaque ≥ 1–2 кадров (0.05–0.1 с).
- Значения uniform-ов на release: `phase=1`, `cover=1-rel`, `portal_radius=1.5*(1-rel)+0.05`, `warp=0`.

---

## 4. Взаимодействие с `Ps1Overlay` (layer 100)

Тест `persist=root`, `ps1=1` (PS1-слой возвращён в исходное `visible=true`):

- Оверлей на 90 рисует композит (портал + `screen_texture`) → PS1 (100) обрабатывает его как обычно:
  на финальном B цвета квантуются: HUD (0,254,1) → (0,214,0), бокс (255,49,203) → (250,52,196);
  число уникальных цветов кадра 172 → 657 (дизеринг), пиксельные ячейки 2×2 сохранены.
- `screen_texture` на 90 стабильно захватывает 3D и HUD новой сцены под PS1: раскрытие B в `sw_root_ps1`
  идёт по тем же кадрам, что и без PS1 (f13–f18), просто через квантование/дизеринг/виньетку PS1.
- Во время absorb HUD/3D старой сцены попадают в `screen_texture` **до** PS1 (чистый кадр), а итоговый
  композит (портал + искажённый кадр) проходит PS1 сверху — то есть пикселизация/дизеринг применяются к
  переходу так же, как к игре. Это желаемое поведение («туннель под PS1-постобработкой»).
- Снапшот-подход с PS1 конфликтует (двойная обработка, см. §2.2) — ещё один аргумент за `screen_texture`.

---

## 5. Производительность и подводные камни (ANGLE)

### 5.1. Замеры

A) Интерактивный запуск без movie, `--disable-vsync`, 151 интервал между `_Process` (кадры 30..180),
Window 1200×900, ANGLE/D3D11, RTX 2060S:

| Конфигурация (стационарно, портал + screen_texture) | avg, мс/кадр | p50 | p95 |
|---|---|---|---|
| без оверлея, PS1 off | 1.62 | 1.38 | 2.10 |
| без оверлея, PS1 on | 1.56 | 1.47 | 2.06 |
| оверлей: только pass-through `screen_texture`, PS1 off | 1.52 | 1.49 | 1.74 |
| портал+screen mix, quality=1, PS1 off | 2.02 | 1.94 | 2.40 |
| портал+screen mix, quality=2, PS1 off | 2.39 | 2.42 | 2.81 |
| портал+screen mix, quality=3, PS1 off | 2.32 | 2.20 | 2.91 |
| портал+screen mix, quality=4, PS1 off | 2.36 | 2.35 | 2.55 |
| портал+screen mix, quality=2, PS1 on | 2.04 | 2.03 | 2.19 |

Вывод: захват `screen_texture` сам по себе бесплатен в пределах шума; фрактальный портал добавляет
≈0.5–0.9 мс/кадр (≈+50% к пустой сцене, но абсолютно мало; 60 fps = 16.7 мс). Разница quality 1..4 в шум
измерения (GPU быстрый, узкое место — CPU/ANGLE). Синхронный снапшот (`get_image`+`create`) стоит ~4–5.5 мс
на кадр съёмки — ещё одна причина не использовать его в переходе.

B) `--write-movie`: стеновые средние 52–62 мс/кадр у всех конфигураций (доминирует MJPEG-энкодер), а
«CPU render time» 0.6–1.2 мс/кадр — для сравнения шейдеров непригодно (кодирование маскирует разницу).

### 5.2. Подводные камни

- **Живой ViewportTexture рут-вьюпорта** → чёрный экран под ANGLE без ошибок (feedback loop). Не использовать.
- **Незаданный `sampler2D` uniform** = белая текстура движка → белый экран, если оверлей видим до привязки.
- **`ViewportTexture.get_size()`** под `canvas_items` возвращает `(2250,1688)` вместо `(1200,900)` — брать
  размер из `GetVisibleRect().Size` (логический 640×480) или из `get_image().get_size()`.
- **`SCREEN_PIXEL_SIZE`/`FRAGCOORD`** зависят от физического размера (1200×900 под RDP-окном 1280×900,
  1280×960 на нормальном окне; movie-режим пишет 1280×960 из рендера 1200×900). Координаты/маски перехода
  строить на `UV`/`SCREEN_UV` и `resolution`; не хардкодить пиксельные пороги.
- **`smoothstep(edge0, edge1, x)` с `edge0 > edge1`** (как `smoothstep(0.9, 0.0, dist)`) — UB в GLSL; в тесте
  «сработало», но правильнее `1.0 - smoothstep(lo, hi, x)`.
- **`filter_linear`** на `hint_screen_texture` указывать явно (в проекте глобально nearest).
- **Рекурсия/имена:** при сборке комбинированного шейдера из `fractal_portal.gdshader` не переопределять `d`,
  `p`, `col`, `aspect`, `T` и т.п. — Godot валит компиляцию (`Redefinition of 'd'`).
- **`--headless`**: dummy-renderer; `get_viewport().get_texture().get_image()` возвращает `null`
  (`ERROR: Parameter "t" is null`, `Cannot call method 'get_size' on a null value`), текстур нет. Переходы
  headless не проверить/не валидировать — только окно/ANGLE.
- `hint_screen_texture` внутри `SubViewport` (не тестировалось) захватит содержимое этого SubViewport, а не
  рут-вьюпорта; архитектура этого не требует.
- sRGB/premultiply: `get_image()` дал обычные RGBA8 без премультипликации и без flip; `screen_texture` в
  тестах совпадал с исходными цветами 1:1 (255,255,0 и т.д.).

---

## 6. Рекомендуемая архитектура

### 6.1. Постоянный оверлей-контроллер

`WarpOverlay` должен быть **постоянным узлом вне сменяемых сцен** (варианты по возрастанию инвазивности):

1. **Autoload `WarpOverlay`** (лучше, симметрично `Ps1Overlay`): добавить `WarpOverlay="*res://src/UI/Overlays/WarpOverlay.tscn"`
   в `[autoload]` (правка `project.godot` — не в этом исследовании). Убрать `Instantiate`/`AddChild(_warp)` из
   `MainMenu` и `SystemFlightView`; сцены вызывают `WarpOverlay.PlayAbsorb(...)`/сервис перехода.
2. Либо оставить per-scene инстанс, но в начале перехода делать `Reparent(GetTree().Root)` (в тесте
   `persist=reparent` идентичен `root`). Autoload проще и исключает дубли/забытые инстансы.

Слой 90 и `ColorRect(FullRect, MouseFilter=Stop на время перехода)` сохранить; шейдер — производный от
`fractal_portal.gdshader` с `screen_tex`-мостом (§1.3). `ProcessMode = Always` (переход работает при паузе).

### 6.2. API (эскиз C#)

```csharp
public partial class WarpOverlay : CanvasLayer
{
    // Совместимость: старый Play(duration, onComplete) можно оставить как «портал без поглощения».
    public bool IsTransitioning { get; }

    /// Полный переход: absorb (поглощение текущего кадра) -> пик (портал opaque, своп сцены) -> release (раскрытие нового кадра).
    public void PlayAbsorb(float absorbSeconds, float releaseSeconds, float holdSeconds = 0.05f,
                           Action? onPeak = null, Action? onComplete = null);

    /// Только поглощение с удержанием портала (для Continue/загрузки: ждём окончания загрузки).
    public void BeginAbsorb(float seconds, Action? onOpaque = null);
    /// Раскрытие нового/того же кадра после удержания.
    public void Release(float seconds, Action? onComplete = null);
    public void Stop();
}
```

Сервис сцены (в `WarpOverlay` или отдельный `PortalTransition`):

```csharp
public void ChangeSceneAbsorb(string scenePath, float absorb = 0.35f, float hold = 0.06f, float release = 0.35f)
{
    if (IsTransitioning) return;
    PlayAbsorb(absorb, release, hold, onPeak: () =>
    {
        Error err = GetTree().ChangeSceneToFile(scenePath); // выполняется, пока cover==1
        if (err != Error.Ok) { /* лог; не оставлять вечный портал: Release() поверх текущей сцены */ }
    });
}
```

Таймлайн в `_Process` (delta):

1. **Absorb** `t = elapsed / absorb` (0→1): `phase=0`, `cover=t`, `warp=t`, `progress=t`, `intensity=1`.
   Оверлей видим с первого кадра (`cover=0` = чистый `screen_texture` без искажений — визуально старый кадр).
2. **Peak / Hold** (`elapsed >= absorb`, один раз): `cover=1`, `warp=1`, `progress=1`; вызвать `onPeak`
   (смена сцены). Держать opaque `hold` (≥1–2 кадра; при `hold=0` тоже обязательно вызвать `onPeak`).
3. **Release** `rel = (elapsed - absorb - hold) / release` (0→1): `phase=1`, `cover=1-rel`,
   `portal_radius = 1.5*(1-rel)+0.05`, `progress=1`, `intensity=1`. Под оверлеем уже новая сцена —
   `screen_tex` в реальном времени отдаёт её кадр; портал «выплёвывает»/раскрывает его.
4. Конец (`rel >= 1`): скрыть оверлей, `intensity=0`, `progress=0`, снять блокировку ввода, `onComplete`.

Контракт uniform-ов для шейдера (предложение другому субагенту): `screen_tex` (`hint_screen_texture,
filter_linear, repeat_disable`), `progress` (0..1, уже есть), `absorb`/`cover` (0..1 покрытие), `warp`/`tension`
(0..1 сила натягивания), `reveal`/`phase` (0/1 или 0..1 для раскрытия), `portal_center` (vec2, по умолчанию
0.5,0.5), `resolution` (логический 640×480, уже есть). `intensity` в новом режиме = 1.0 на всём активном
переходе (смешение делает шейдер, а не альфа ColorRect); старый режим `Play` не ломать. Во время release
можно переиспользовать те же `progress`/`warp` с обратным знаком или отдельный `reveal` — на усмотрение
шейдера; важно, чтобы при `cover=1` портал был полностью непрозрачен (alpha=1), а при `cover=0` в release
экран был ровно `texture(screen_tex, SCREEN_UV)`.

### 6.3. Сценарии

- **ESC в игре (game→menu):** `SystemFlightView` уже замораживает себя (`_leaving=true`, скрывает подсказки,
  `MouseMode=Visible`) → `WarpOverlay.ChangeSceneAbsorb("res://src/UI/Menus/MainMenu.tscn", 0.35f, 0.06f, 0.35f)`.
  Absorb тянет замороженный кадр (3D + HUD) в портал → на пике `ChangeSceneToFile(MainMenu)` → `MainMenu._Ready`
  (включая `RefreshBackground()` и `GrabFocus`) выполняется под непрозрачным порталом → release раскрывает
  новый кадр меню. Старый код с `_warp.Play(0.65f, ...)` заменить.
- **New Game (menu→game):** в `MainMenu.OnNewGame` вместо `ChangeSceneWithWarp` — `ChangeSceneAbsorb(GameScene)`.
  Меню (фон-планета + кнопки) тянется в портал, на пике своп, release раскрывает игру (3D + HUD).
- **Continue (menu→game):** сейчас `ContinueAsync` сначала ждёт `LoadAsync`, потом запускает варп. Чтобы
  «съесть» меню сразу: `BeginAbsorb(0.35f)` до `await LoadAsync()`; по завершении загрузки дождаться
  `onOpaque` (портал держится opaque, сколько нужно) → `ChangeSceneToFile` → `Release(0.35f)`. При ошибке
  загрузки — `Release(0.2f)` обратно в меню без свопа. (Либо проще: absorb после загрузки, как сейчас, но
  через новый API.)
- **Загрузка внутри той же сцены:** `BeginAbsorb(t)` → удерживать opaque, пока идёт загрузка/генерация →
  `Release(t)`; `screen_tex` на release автоматически покажет обновлённый кадр той же сцены. Если загрузка
  асинхронная/долгая — держать портал (анимация портала продолжается за счёт `TIME`/`progress`), ввод заблокирован.
- **Прочие переходы:** `UniverseOverview.OnBackPressed`, `StarSystemView.HandleKey(Esc)` — перевести на
  `ChangeSceneAbsorb` (сейчас прямой `ChangeSceneToFile`). `Quit` — без перехода.

### 6.4. Краевые случаи

- **Старт приложения / первого кадра ещё нет:** `screen_texture` работает с первого же отрисованного кадра
  (проверено); при absorb на самом старте под оверлеем уже есть текущая сцена. Для снапшота (если бы
  использовался) первый кадр пустой — ещё минус снапшоту.
- **Resize/окно:** `ColorRect` FullRect и `UV/SCREEN_UV` адаптируются сами; `aspect=keep` держит 4:3
  (логический `visible_rect` 640×480 не меняется, `resolution` остаётся валидным). Под RDP окно 1280×900 →
  рендер 1200×900; на обычном мониторе 1280×960. Не использовать `SCREEN_PIXEL_SIZE` для логики перехода.
- **Пауза:** `ProcessMode = Always` у оверлея-контроллера; `GetTree().Paused` не должен останавливать таймлайн.
- **Блокировка ввода:** на время перехода оверлей должен перехватывать мышь (`MouseFilter = Stop` у
  ColorRect/Control) и клавиатуру (флаг `IsTransitioning` в сценах + при необходимости `_Input`→
  `SetInputAsHandled`). Текущий `WarpOverlay` использует `Ignore` и не блокирует ввод — в `MainMenu` кнопки
  Guide/Settings/Quit не защищены от нажатия во время варпа. Повторный вызов `Play*` игнорировать.
- **PS1:** оверлей остаётся на 90 (ниже 100); не поднимать выше PS1; при выключенном пользователем PS1
  композит всё равно корректен.
- **Меню/старая сцена при absorb:** специально скрывать не нужно — на пике портал opaque. `MainMenu`
  продолжает анимировать фон (TIME) во время absorb — допустимо (или ставить `GetTree().Paused`/скрывать
  анимацию, если нужен полностью статичный кадр); `SystemFlightView` уже замирает.
- **Ошибка `ChangeSceneToFile` / отсутствие сцены:** проверить `Error`; при ошибке не оставлять портал
  навсегда — перейти к `Release()` над текущей сценой (сцена не сменилась — раскроется она же).
- **Opaque hold:** `hold=0` работает (своп в том же process-frame, что и вызов; новая сцена готова к
  следующему кадру), но 1–2 кадра hold (0.03–0.07 с) страхуют от hitch при тяжёлом `_Ready` и дают порталу
  «дышать» на пике.
- **`Reparent` во время `_Process`:** в тесте `reparent(get_tree().root)` на 1-м кадре из `_Process`
  сработал; в C# безопаснее `CallDeferred`/делать в `_EnterTree`/`_Ready` до старта таймлайна. Autoload
  вообще снимает вопрос.

---

## 7. Блокеры и границы исследования

- Блокеров для реализации нет: все нужные механизмы (`hint_screen_texture` на layer 90 без BackBufferCopy,
  persistent-оверлей на root/autoload, PS1 сверху) проверены в реальном запуске Godot 4.7.1 Compatibility/ANGLE.
- Не проверялось напрямую: добавление `WarpOverlay` в `[autoload]` (запрещена правка `project.godot`;
  эквивалент — `persist=root`/`reparent`, т.к. autoload тоже ребёнок `root`), C#-реализация контроллера
  (сборка не запускалась), финальный шейдер морфинга (параллельная задача), `SubViewport`.
- Временные файлы `zz_abseng_*` и каталоги `zz_abseng_frames/` после тестов удалить; продакшн-код, сцены и
  конфиги не изменялись.
