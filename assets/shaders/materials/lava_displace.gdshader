shader_type spatial;
render_mode cull_disabled, diffuse_lambert;

// LavaDisplace — «Serious Engine»-пресет жидкой лавы: поверхность (лава в кратере,
// река, котёл на станции) «дышит» вершинами вдоль нормали, а вторая (detail)
// текстура с собственным тайлингом даёт трещины/корку поверх основы.
//
// Почему так, а не экранная рефракция: Compatibility + ANGLE + LowSpec/H700.
// Всё считается на двух выборках текстуры в вершинном/фрагментном шейдере —
// без SCREEN_TEXTURE/DEPTH_TEXTURE, без кубомап и циклов.
//
// Время: time_seconds приходит из симуляции (детерминизм/реплей), поэтому волны
// выглядят одинаково при одном и том же игровом времени. TIME — только fallback
// для редактора/меню, где игры ещё нет. amplitude = 0 (LowSpec) физически
// выключает смещение: материал остаётся статичным, но не «дёргается» между кадрами.
//
// Двусторонность без второго варианта шейдера: cull_disabled в render_mode плюс
// отсечение задних граней во фрагменте, пока материал не помечен double_sided.

uniform sampler2D base_texture : source_color, filter_nearest, repeat_enable;
uniform sampler2D detail_texture : source_color, filter_nearest, repeat_enable;

// Тинт основного слоя и второго слоя. Белый = «как в текстуре».
uniform vec4 base_color : source_color = vec4(1.0);
uniform vec4 detail_color : source_color = vec4(1.0);

// Тайлинг UV: основа (обычно 1) и деталь (трещины/корка мельче основы).
uniform vec2 base_tiling = vec2(1.0);
uniform vec2 detail_tiling = vec2(2.0);

// Волна вершины: sin((VERTEX.y + t * frequency) * ripples) * amplitude.
// amplitude ограничена 0…0.75: больше — поверхность «взрывается» и ломает коллизию.
uniform float amplitude : hint_range(0.0, 0.75) = 0.0;
uniform float ripples : hint_range(1.0, 64.0) = 8.0;
uniform float frequency : hint_range(0.0, 8.0) = 1.5;

// Детерминированное игровое время в секундах (0 — «времени ещё нет», берём TIME).
uniform float time_seconds = 0.0;

// Тёплый оттенок эмиссии для full_bright (раскалённая лава светится сама).
uniform vec4 emission_color : source_color = vec4(1.0, 0.62, 0.28, 1.0);

uniform bool double_sided = false;
uniform bool full_bright = false;
uniform float overbright : hint_range(1.0, 2.0) = 1.0;

// Жёсткие границы поведения (те же, что в MaterialPresets.MaxLavaAmplitude).
const float MAX_AMPLITUDE = 0.75;

// Alpha-scissor как в Base-пресете Serious Engine: полупрозрачных лавовых
// поверхностей нет, дырки в текстуре — это дырки, а не стекло.
const float ALPHA_SCISSOR = 0.5;

// Матовая корка с лёгким бликом — без реальных карт нормалей/шероховатости.
const float ROUGHNESS_VALUE = 0.82;
const float SPECULAR_VALUE = 0.14;

// Игровое время: uniform приоритетнее, TIME остаётся только визуальным fallback.
float lava_time()
{
    return time_seconds > 0.0 ? time_seconds : TIME;
}

void vertex()
{
    float amp = clamp(amplitude, 0.0, MAX_AMPLITUDE);

    // LowSpec / статичная лава: при amp = 0 смещение не считаем вовсе.
    // (Ранний return в vertex() Godot считает ошибкой компиляции — только guard.)
    if (amp > 0.0)
    {
        // Волна бежит вдоль оси Y модели — лава «течёт» вниз по склону кратера.
        // VERTEX/NORMAL здесь в локальном пространстве меша, как и в Base-пресетах.
        float wave = sin((VERTEX.y + lava_time() * frequency) * ripples);
        VERTEX += NORMAL * wave * amp;
    }
}

void fragment()
{
    // Runtime double-sided: задние грани отсекаем, если материал не двусторонний.
    if (!FRONT_FACING && !double_sided)
    {
        discard;
    }

    vec4 base = texture(base_texture, UV * base_tiling) * base_color;
    if (base.a < ALPHA_SCISSOR)
    {
        discard;
    }

    // Detail-слой модулирует основу (DST_COLOR * SRC_COLOR в терминах Serious):
    // трещины/корка умножаются на цвет основы, а не заменяют её.
    vec4 detail = texture(detail_texture, UV * detail_tiling) * detail_color;
    vec3 tinted = base.rgb * detail.rgb * overbright;

    ALPHA = base.a;

    if (full_bright)
    {
        // Full bright: свет не считаем, цвет уходит в эмиссию (лава светится сама).
        ALBEDO = vec3(0.0);
        EMISSION = tinted * emission_color.rgb;
        SPECULAR = 0.0;
    }
    else
    {
        ALBEDO = tinted;
        ROUGHNESS = ROUGHNESS_VALUE;
        SPECULAR = SPECULAR_VALUE;
    }
}
