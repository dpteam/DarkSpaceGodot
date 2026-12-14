shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

#include "res://assets/shaders/lib/common.gdshaderinc"

// Dark Space — процедурная ледяная/снежная планета с океаном и льдинами для MeshInstance3D-сферы.
//
// Источник идеи: референс владельца проекта «Ice planet + first-person descent/landing» (Shadertoy-style GLSL,
// docs/ref-ice-landing.glsl.txt): pass 2 рисует сферу R=300 с океаном (волны/пена/льдины/SSS/френель/блики),
// снежно-ледяной поверхностью, тонким слоем облаков и холодным ореолом. Pass 1 референса (запекание 128^3
// периодического value-noise в iChannel0) здесь не используется: шум procedural (ds_noise3 из common.gdshaderinc),
// без текстур, сэмплеров, sampler3D и raymarch.
//
// Соглашение по освещению — как у planet_surface.gdshader: spatial НЕ unshaded; ALBEDO/ROUGHNESS/METALLIC/
// EMISSION + сценовые источники (OmniLight «StarLight»), а sun_direction/ambient дают мягкий дневной/холодный
// заполняющий множитель. Сид — тот же PlanetData.Seed, что в меню/полёте/посадке.
//
// Бюджет: ~4 октавы FBM (32 value-noise) на крупный покров + 3 октавы на льдины + 2 ridged-вызова на трещины +
// 3 октавы на облачные вихри (~90 value-noise/пиксель); для Compatibility/RDP допустимо уменьшить cloud_amount
// или заменить ice_fbm(...,4) на 3 октавы.

uniform float seed = 0.0;
// Скорость медленного дрейфа облачных вихрей (0 — статично; 0.02–0.06 — «живая» планета).
uniform float speed = 0.03;
// Порог льда: больше — больше открытого океана; меньше — больше снежно-ледяного панциря.
uniform float ice_threshold : hint_range(0.20, 0.80) = 0.50;

uniform vec3 snow_color : source_color = vec3(0.76, 0.83, 0.92);
uniform vec3 ice_color : source_color = vec3(0.62, 0.76, 0.86);
uniform vec3 sea_color : source_color = vec3(0.01, 0.045, 0.08);
uniform vec3 atmosphere_color : source_color = vec3(0.50, 0.70, 0.95);
uniform vec3 crack_color : source_color = vec3(0.88, 0.95, 1.0);
uniform vec3 cloud_color : source_color = vec3(0.90, 0.94, 0.98);
uniform vec3 ambient_color : source_color = vec3(0.22, 0.32, 0.50);

// Дополнительный холодный заполняющий свет (0..1); не заменяет ambient сцены.
uniform float ambient : hint_range(0.0, 1.0) = 0.35;
// Тонкие облачные вихри поверх планеты (0 — выключить).
uniform float cloud_amount : hint_range(0.0, 1.0) = 0.22;
// Холодный френелевский ореол (эмиссия по кромке).
uniform float rim_strength : hint_range(0.0, 2.0) = 0.55;
uniform float roughness_ice : hint_range(0.0, 1.0) = 0.62;
uniform float roughness_sea : hint_range(0.0, 1.0) = 0.16;

// Мировое направление на звезду (как в planet_surface.gdshader: нормализуется в шейдере).
uniform vec3 sun_direction = vec3(0.0, 0.0, 1.0);

varying vec3 object_pos;

// FBM с явным числом октав (1..4), нормированный в 0..1.
float ice_fbm(vec3 p, int octaves)
{
    float value = 0.0;
    float amplitude = 0.5;
    for (int i = 0; i < 4; i++)
    {
        if (i >= octaves)
        {
            break;
        }

        value += amplitude * ds_noise3(p);
        p = (p * 2.03) + vec3(11.3, 7.1, 5.7);
        amplitude *= 0.5;
    }

    return value * 1.0667;
}

// Гребневый шум для трещин и торосов (0..1, максимум на гребнях).
float ice_ridge(vec3 p)
{
    float n = 1.0 - abs((2.0 * ds_noise3(p)) - 1.0);
    return n * n;
}

void vertex()
{
    object_pos = VERTEX;
}

void fragment()
{
    vec3 n = normalize(object_pos);
    vec3 seed_offset = vec3(seed * 3.17, seed * 7.31, seed * 1.93);
    float drift = TIME * speed;

    // --- Крупный ледяной панцирь и открытый океан ---
    float cover = ice_fbm((n * 2.35) + seed_offset, 4);
    float sea_mask = 1.0 - smoothstep(ice_threshold - 0.055, ice_threshold + 0.055, cover);

    // --- Льдины в открытой воде: отдельный высокочастотный рисунок ---
    float floe_field = ice_fbm((n * 7.5) + (seed_offset * 1.7) + vec3(drift * 0.015, 0.0, drift * 0.01), 3);
    float floe_signal = floe_field + (0.12 * (cover - 0.5));
    float floe_mask = smoothstep(0.53, 0.64, floe_signal) * sea_mask;
    float floe_rim = smoothstep(0.50, 0.55, floe_signal) * (1.0 - smoothstep(0.56, 0.66, floe_signal)) * sea_mask;

    float ice_mask = max(1.0 - sea_mask, floe_mask);

    // --- Снег поверх льда ---
    float snow_field = ice_fbm((n * 4.6) + (seed_offset * 0.73), 3);
    float snow_mix = smoothstep(0.42, 0.64, snow_field + (0.15 * cover)) * ice_mask;
    vec3 ice_base = mix(ice_color, snow_color, snow_mix);
    ice_base = mix(ice_base, snow_color * 1.04, 0.25 * ice_mask);

    // --- Трещины/торосы: гребни двух масштабов, чуть холоднее и светлее ---
    float ridge = max(ice_ridge((n * 5.4) + (seed_offset * 2.3)),
                      0.65 * ice_ridge((n * 11.7) + (seed_offset * 3.1) + vec3(7.3, 1.9, 4.1)));
    float crack = smoothstep(0.60, 0.86, ridge) * ice_mask;
    ice_base = mix(ice_base, crack_color, crack * 0.45);
    // Тёмно-синие тени в понижениях между торосами.
    ice_base = mix(ice_base, sea_color + (atmosphere_color * 0.10), (1.0 - smoothstep(0.0, 0.35, ridge)) * 0.18 * ice_mask);

    // Кромка льдин — ярче (снежура/налёт).
    ice_base = mix(ice_base, crack_color, floe_rim * 0.35);

    // --- Океан: тёмная холодная вода с лёгкой волной и холодным SSS-оттенком ---
    float wave = sin(dot(n, vec3(11.0, 7.0, 5.0)) + (drift * 0.5) + (seed * 3.0))
               * sin(dot(n, vec3(-5.0, 9.0, 13.0)) - (drift * 0.35));
    float crest = pow(clamp(0.5 + (0.5 * wave), 0.0, 1.0), 3.0);
    vec3 sea_base = sea_color + (atmosphere_color * 0.035 * (0.5 + 0.5 * wave));
    sea_base += vec3(0.05, 0.30, 0.32) * crest * 0.22;

    // --- Тонкие облачные вихри (аналог cloud() из референса, но без raymarch) ---
    float wisp_noise = ice_fbm((n * 3.15) + vec3(drift * 0.02, 0.0, drift * 0.013) + (seed_offset * 0.31), 3);
    float wisp = smoothstep(0.56, 0.76, wisp_noise + (0.14 * cover)) * cloud_amount;

    vec3 base = mix(sea_base, ice_base, ice_mask);
    base = mix(base, cloud_color, wisp * 0.82);

    // --- Дневной множитель и холодный rim (как в planet_surface + атмосферный ореол) ---
    vec3 sun = normalize(sun_direction + vec3(1e-6));
    vec3 world_normal = normalize(mat3(MODEL_MATRIX) * n);
    float daylight = clamp((dot(world_normal, sun) * 0.5) + 0.5, 0.0, 1.0);
    float rim = pow(1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), 3.0);

    ALBEDO = base * mix(0.84, 1.08, daylight);
    METALLIC = 0.0;
    ROUGHNESS = mix(mix(roughness_sea, roughness_ice, ice_mask), 0.90, wisp * 0.75);
    EMISSION = (atmosphere_color * rim * rim_strength * (0.35 + (0.65 * daylight)))
             + (base * ambient_color * ambient * 0.22);
}
