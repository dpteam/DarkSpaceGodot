shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

#include "res://assets/shaders/lib/common.gdshaderinc"

// Dark Space — процедурная «бесплодная» планета (кратеры + реголит) для MeshInstance3D-сферы.
//
// Источник идеи: референс владельца проекта «Barren planet surface» (Shadertoy-style GLSL,
// docs/ref-barren-surface.glsl.txt): pass 1 — многомасштабные кратеры (weighted sin(sqrt(d))) + FBM,
// замаскированный exp(-3c), с возведением суммы в куб; pass 2 — сферический рендер с нормалями по
// градиенту высоты, светом, парой цветов «светлый реголит / тёмный базальт» и опциональным жаром.
//
// Адаптация под Godot 4.7.2 / Compatibility:
//   - iChannel0 (запечённая equirect-текстура высот) заменён процедурой прямо в шейдере:
//     object_pos -> n = normalize(VERTEX) (сфера радиуса R в локальных координатах объекта);
//     экранные/equirect-UV и сэмплеры не нужны.
//   - Оригинальные 5x5x5 соседей x 5 октав = 125 хэшей на октаву слишком тяжелы для Compatibility/RDP.
//     Здесь 3x3x3 соседей (27 хэшей) и 2–4 октавы (crater_quality=1..4 => 2,3,4,4 октавы; по умолчанию 2 => 3).
//   - Нормаль возмущается конечными разностями высоты по касательным к сфере (2 доп. вызова высоты);
//     при relief_normal = 0 градиент не считается. Освещение — стандартное spatial-освещение Godot
//     (как в planet_surface.gdshader: ALBEDO/ROUGHNESS/EMISSION + scene lights, не unshaded);
//     sun_direction/light_color дают тот же мягкий дневной множитель, что и в planet_surface.
//   - Без текстур, без сэмплеров, без времени — рисунок детерминирован seed и геометрией сферы.
//   - Бюджет: q=2 по умолчанию ~81 hash33 на вызов высоты и ~243 на пиксель с градиентом;
//     для слабых GPU/RDP ставить crater_quality=1 и/или relief_normal=0. Это шейдер для 3D-сферы;
//     для локального посадочного патча ту же функцию кратеров можно вызывать в C#/вершинном шейдере.

uniform int crater_quality : hint_range(1, 4) = 2;
uniform float seed = 0.0;
uniform float crater_scale = 0.8;
uniform float crater_depth = 1.0;
uniform float detail_frequency = 18.0;
uniform float relief_normal : hint_range(0.0, 2.0) = 0.65;

uniform vec3 color_light : source_color = vec3(0.58, 0.57, 0.55);
uniform vec3 color_dark : source_color = vec3(0.15, 0.13, 0.10);
uniform vec3 glow_color : source_color = vec3(1.0, 0.15, 0.05);
uniform float glow_strength : hint_range(0.0, 10.0) = 5.0;
uniform float heat : hint_range(0.0, 1.0) = 0.0;
uniform float roughness : hint_range(0.0, 1.0) = 0.92;

// Мировое направление на звезду (как в planet_surface.gdshader: нормализуется в шейдере).
uniform vec3 sun_direction = vec3(0.0, 0.0, 1.0);
// Дополнительный оттенок дневного света (обычно совпадает с цветом звезды; по умолчанию белый).
uniform vec3 light_color : source_color = vec3(1.0, 1.0, 1.0);
// >1 — широкий терминатор для LowSpec (дневной множитель сглаживается без смены сценового света).
uniform float terminator_softness : hint_range(0.25, 3.0) = 1.0;

varying vec3 object_pos;

// Хэш 3->3 в духе Dave Hoskins (как в common.gdshaderinc/референсе) для случайного смещения кратера.
vec3 barren_hash33(vec3 p3)
{
    p3 = fract(p3 * vec3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yxz + 33.33);
    return fract((p3.xxy + p3.yxx) * p3.zyx);
}

// Один слой кратеров: 3x3x3 соседних ячеек, гауссов вес exp(-4d), кольцевая волна sin(2*pi*sqrt(d)).
// Возвращает |взвешенное среднее| в [0, 1] (как craters() из референса).
float barren_craters(vec3 x)
{
    vec3 p = floor(x);
    vec3 f = fract(x);
    float value = 0.0;
    float weight_sum = 0.0;

    for (int i = -1; i <= 1; i++)
    {
        for (int j = -1; j <= 1; j++)
        {
            for (int k = -1; k <= 1; k++)
            {
                vec3 g = vec3(float(i), float(j), float(k));
                vec3 center = 0.8 * barren_hash33(p + g);
                float d = distance(f - g, center);
                float w = exp(-4.0 * d);
                value += w * sin(DS_TAU * sqrt(d));
                weight_sum += w;
            }
        }
    }

    return abs(value / max(weight_sum, 1e-6));
}

// Сумма октав: вес w_i = clamp(3*0.4^i, 0, 1); к кратеру добавляется FBM-шум, замаскированный exp(-3c);
// результат возводится в куб, как в pass 1 референса (диапазон примерно 0..4, рабочий срез 0..3).
float barren_height(vec3 n)
{
    int octaves = clamp(crater_quality + 1, 2, 4);
    vec3 seed_offset = vec3(seed * 3.17, seed * 7.31, seed * 1.93);
    float sum = 0.0;
    float frequency = 1.0;

    for (int i = 0; i < 4; i++)
    {
        if (i >= octaves)
        {
            break;
        }

        vec3 q = (n * crater_scale * frequency) + (seed_offset * (0.37 + 0.61 * float(i)));
        float c = barren_craters(q);
        float detail = ds_noise3((n * detail_frequency) + seed_offset + vec3(float(i) * 13.7));
        float noise = 0.4 * exp(-3.0 * c) * detail;
        float w = clamp(3.0 * pow(0.4, float(i)), 0.0, 1.0);
        sum += w * ((c * crater_depth) + noise);
        frequency *= 2.2;
    }

    return pow(max(sum, 0.0), 3.0);
}

// Возмущение нормали по градиенту высоты на единичной сфере (аналог normal() из pass 2 референса).
// h — уже посчитанная высота в точке n, чтобы не вызывать barren_height лишний раз.
vec3 barren_perturb_normal(vec3 n, float h, out float steepness)
{
    vec3 axis = vec3(0.0, 1.0, 0.0);
    if (abs(n.y) > 0.99)
    {
        axis = vec3(1.0, 0.0, 0.0);
    }

    vec3 t1 = normalize(cross(axis, n));
    vec3 t2 = cross(n, t1);
    const float eps = 0.008;

    if (relief_normal > 0.001)
    {
        float h1 = barren_height(normalize(n + (t1 * eps)));
        float h2 = barren_height(normalize(n + (t2 * eps)));
        float g1 = (h1 - h) / eps;
        float g2 = (h2 - h) / eps;
        steepness = clamp(length(vec2(g1, g2)) * 0.08, 0.0, 1.0);
        // Масштаб 0.08 подобран так, чтобы при relief_normal ~0.65 валы кратеров читались,
        // но нормаль не опрокидывалась на крутых склонах.
        return normalize(n - ((t1 * g1) + (t2 * g2)) * (relief_normal * 0.08));
    }

    steepness = 0.0;
    return n;
}

void vertex()
{
    object_pos = VERTEX;
}

void fragment()
{
    vec3 n = normalize(object_pos);
    vec3 seed_offset = vec3(seed * 3.17, seed * 7.31, seed * 1.93);

    float h = barren_height(n);
    float steepness = 0.0;
    vec3 n_local = barren_perturb_normal(n, h, steepness);

    // Пара цветов референса: светлый реголит -> тёмный базальт по высоте и крутизне.
    float height_mask = smoothstep(0.0, 3.0, h);
    float dark_mask = clamp((height_mask * 0.8) + (steepness * 0.35), 0.0, 1.0);
    vec3 base_color = mix(color_light, color_dark, dark_mask);

    // Мелкий FBM-реголит и крупные пятна пыли/базальта (без текстур).
    float fine = ds_fbm3((n * detail_frequency) + (seed_offset * 1.7));
    float patches = ds_noise3((n * max(crater_scale * 1.7, 0.1)) + (seed_offset * 2.3));
    base_color *= 0.80 + (0.40 * fine);
    base_color = mix(base_color, base_color * 0.72, smoothstep(0.55, 0.85, patches));

    // Мировые нормали: возмущённая нормаль для света и геометрическая — для дневного множителя.
    mat3 model_basis = mat3(MODEL_MATRIX);
    vec3 world_normal = normalize(model_basis * n_local);
    vec3 world_geo = normalize(model_basis * n);
    vec3 sun = normalize(sun_direction + vec3(1e-6));
    float soft = max(terminator_softness, 0.25);
    float sun_dot = dot(world_geo, sun);
    float daylight = clamp(sun_dot * 0.5 + 0.5, 0.0, 1.0);
    daylight = mix(daylight, smoothstep(-0.30 * soft, 0.30 * soft, sun_dot), clamp(soft - 1.0, 0.0, 1.0));

    ALBEDO = base_color * light_color * mix(0.82, 1.08, daylight);
    METALLIC = 0.0;
    ROUGHNESS = roughness;
    EMISSION = glow_color * (glow_strength * h * heat);

    // NORMAL в spatial-фрагменте задаётся в пространстве камеры (view space).
    NORMAL = normalize((VIEW_MATRIX * vec4(world_normal, 0.0)).xyz);
}
