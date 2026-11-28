shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

// Процедурная поверхность планеты для Dark Space (Godot Shading Language).
//
// Алгоритмическая основа: климатические зоны по широте, континенты/океаны из FBM,
// полярные шапки и полосы газовых гигантов. Подход вдохновлён процедурными
// генераторами планет SpaceEngine (`tg_terra_color.glsl`, `tg_gasgiant_color.glsl`,
// `tg_common.glh`); реализация написана заново под Godot и не является дословным портом.
//
// Всё детерминировано по seed, текстур нет.

uniform vec3 base_color : source_color = vec3(0.35, 0.45, 0.30);
uniform vec3 accent_color : source_color = vec3(0.10, 0.22, 0.45);
uniform vec3 high_color : source_color = vec3(0.70, 0.70, 0.66);
uniform vec3 atmosphere_color : source_color = vec3(0.35, 0.60, 1.0);
uniform vec3 emission_color : source_color = vec3(0.0, 0.0, 0.0);
uniform float emission_strength : hint_range(0.0, 4.0) = 0.0;

uniform float seed = 0.0;
uniform float bands : hint_range(0.0, 1.0) = 0.0;
uniform float sea_level : hint_range(0.0, 1.0) = 0.5;
uniform float has_water : hint_range(0.0, 1.0) = 0.0;
uniform float clouds_amount : hint_range(0.0, 1.0) = 0.0;

uniform vec3 sun_direction = vec3(0.0, 0.0, 1.0);
uniform float ice_latitude : hint_range(0.5, 1.0) = 0.86;

varying vec3 object_pos;

float hash13(vec3 p)
{
    p = fract(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

float noise3(vec3 p)
{
    vec3 i = floor(p);
    vec3 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float n000 = hash13(i);
    float n100 = hash13(i + vec3(1.0, 0.0, 0.0));
    float n010 = hash13(i + vec3(0.0, 1.0, 0.0));
    float n110 = hash13(i + vec3(1.0, 1.0, 0.0));
    float n001 = hash13(i + vec3(0.0, 0.0, 1.0));
    float n101 = hash13(i + vec3(1.0, 0.0, 1.0));
    float n011 = hash13(i + vec3(0.0, 1.0, 1.0));
    float n111 = hash13(i + vec3(1.0, 1.0, 1.0));
    float nx00 = mix(n000, n100, f.x);
    float nx10 = mix(n010, n110, f.x);
    float nx01 = mix(n001, n101, f.x);
    float nx11 = mix(n011, n111, f.x);
    return mix(mix(nx00, nx10, f.y), mix(nx01, nx11, f.y), f.z);
}

float fbm(vec3 p, int octaves)
{
    float value = 0.0;
    float amplitude = 0.5;
    for (int i = 0; i < 6; i++)
    {
        if (i >= octaves)
        {
            break;
        }

        value += amplitude * noise3(p);
        p = p * 2.07 + vec3(11.3, 7.1, 5.7);
        amplitude *= 0.5;
    }

    return value;
}

// Гребневый шум: даёт горные хребты и речные долины.
float ridged(vec3 p, int octaves)
{
    float value = 0.0;
    float amplitude = 0.5;
    for (int i = 0; i < 6; i++)
    {
        if (i >= octaves)
        {
            break;
        }

        float n = 1.0 - abs((noise3(p) * 2.0) - 1.0);
        value += amplitude * n * n;
        p = p * 2.13 + vec3(3.7, 13.1, 9.3);
        amplitude *= 0.5;
    }

    return value;
}

void vertex()
{
    object_pos = VERTEX;
}

void fragment()
{
    vec3 n = normalize(object_pos);
    vec3 world_normal = normalize(mat3(MODEL_MATRIX) * n);
    vec3 sun = normalize(sun_direction);

    float latitude = abs(n.y);
    float daylight = clamp(dot(world_normal, sun) * 0.5 + 0.5, 0.0, 1.0);

    // --- Газовый гигант: полосы по широте с турбулентностью и вихрями ---
    float turbulence = fbm(n * 3.4 + vec3(seed * 0.11), 4);
    float band_coord = (n.y * 26.0) + (turbulence * 6.0);
    float band_value = sin(band_coord) * 0.5 + 0.5;
    float band_sharp = smoothstep(0.25, 0.75, band_value);

    // Вихри: локальные закрутки в полосах.
    float vortex = fbm(vec3(n.x * 9.0, n.y * 40.0, n.z * 9.0) + vec3(seed * 0.31), 3);
    float vortex_mask = smoothstep(0.55, 0.85, vortex) * 0.35;

    vec3 gas_light = mix(base_color * 0.65, mix(base_color, vec3(1.0), 0.30), band_sharp);
    vec3 gas = mix(gas_light, base_color * 1.15, vortex_mask);

    // --- Каменистая/океаническая планета ---
    float continents = fbm(n * 2.4 + vec3(seed * 0.17, seed * 0.05, seed * 0.23), 5);
    float detail = fbm(n * 9.0 - vec3(seed * 0.07), 4);
    float terrain = (continents * 0.82) + (detail * 0.18);
    terrain = clamp((terrain - 0.5) * 1.55 + 0.5, 0.0, 1.0);

    float land = smoothstep(sea_level - 0.015, sea_level + 0.015, terrain);
    float depth = clamp((sea_level - terrain) / max(sea_level, 0.001), 0.0, 1.0);

    // Океан: от мелководья к глубине.
    vec3 shallow = mix(accent_color, atmosphere_color, 0.35);
    vec3 ocean = mix(shallow, accent_color * 0.35, depth);

    // Суша: низменности → высокогорья, с каменистым уклоном.
    float elevation = clamp((terrain - sea_level) / max(1.0 - sea_level, 0.001), 0.0, 1.0);
    vec3 lowland = base_color;
    vec3 highland = mix(base_color, high_color, 0.75);
    vec3 rock = mix(highland, high_color, 0.4);

    // Реки: гребни в узкой полосе у уровня моря.
    float river_noise = ridged(n * 4.2 + vec3(seed * 0.19), 4);
    float river = smoothstep(0.62, 0.70, river_noise) * (1.0 - smoothstep(0.08, 0.22, elevation));

    vec3 rocky = mix(ocean, lowland, land);
    rocky = mix(rocky, highland, land * smoothstep(0.35, 0.75, elevation));
    rocky = mix(rocky, rock, land * smoothstep(0.75, 0.98, elevation));
    rocky = mix(rocky, accent_color * 0.8, river * 0.55);

    // Полярные шапки: только у планет с атмосферой/водой.
    float ice = smoothstep(ice_latitude, ice_latitude + 0.10, latitude) * max(has_water, 0.35);
    rocky = mix(rocky, vec3(0.90, 0.94, 0.99), ice * 0.85);

    // Облака: отдельный слой поверх поверхности, без текстур.
    float cloud_noise = fbm((n * 5.5) + vec3(seed * 0.41, seed * 0.13, 0.0), 5);
    float clouds = smoothstep(0.56, 0.74, cloud_noise) * clouds_amount;
    vec3 cloud_color = vec3(0.92, 0.94, 0.97);

    vec3 surface = mix(rocky, gas, bands);
    vec3 albedo = mix(surface, cloud_color, clouds * 0.85);

    ALBEDO = albedo;
    METALLIC = 0.0;
    ROUGHNESS = mix(0.92, 0.45, (1.0 - land) * (1.0 - bands) * has_water);
    EMISSION = emission_color * emission_strength;

    // Лёгкое усиление на дневной стороне, чтобы терминатор читался без HDR.
    ALBEDO *= mix(0.82, 1.08, daylight);
}
