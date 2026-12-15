shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled;

#include "res://assets/shaders/lib/common.gdshaderinc"

// ============================================================================
// Dark Space — компактный самодостаточный шейдер «декоративной» планеты
// (каменистой, пустынной, ледяной, токсичной, радиоактивной, экзотической)
// для MeshInstance3D со сферой: хаб станции, окна, сцена старта.
//
// ЗАЧЕМ ОТДЕЛЬНЫЙ ШЕЙДЕР. Шейдеры `barren_planet`, `ice_planet` и
// `planet_surface` — spatial-шейдеры: их ALBEDO/ROUGHNESS освещают сценовые
// источники, а `sun_direction` лишь подмешивает дневной множитель. В полёте
// рядом есть звезда (`OmniLight3D`/`DirectionalLight3D`), а в интерьере станции
// за окном источников нет — планета выходила тёмным «каменным шаром». Здесь
// освещение (ламберт + мягкий терминатор + френелевская кайма + блик воды)
// посчитано целиком в шейдере, поэтому планета читается одинаково в любой
// сцене и не зависит от света интерьера. Тот же приём — в `earthlike_ocean`,
// `boiling_planet` и `gas_giant_storm`, поэтому визуально это одна семья.
//
// ТЕКСТУР НЕТ. Поле рельефа — 3D value-noise (`ds_noise3`) по направлению на
// сфере: швов по долготе и артефактов на полюсах нет. Рисунок детерминирован
// `seed`, время влияет только на дрейф облаков.
//
// ПРОИЗВОДИТЕЛЬНОСТЬ (Compatibility/ANGLE): один вызов шума = 8 хэшей.
//   base (октавы 2/3/4) + detail (1/2) + ridges (1/2) + clouds (0..3) + veins (2)
//   quality 0 → ~9 вызовов (72 хэша), quality 1 → ~12 (96), quality 2 → ~13 (104).
// Считается только для пикселей сферы (cull_back, early-z). Для RDP хватает
// quality = 0..1.
// ============================================================================

// --- Сид и анимация ---
uniform float seed = 0.0;
uniform int quality : hint_range(0, 2) = 1;      // 0 — экономно, 1 — сбалансированно, 2 — максимум
uniform float cloud_speed : hint_range(-0.2, 0.2) = 0.008; // дрейф облаков, оборотов/с

// --- Палитра поверхности ---
uniform vec3 color_low : source_color = vec3(0.16, 0.13, 0.11);   // низины/базальт
uniform vec3 color_mid : source_color = vec3(0.45, 0.38, 0.30);   // равнины/реголит
uniform vec3 color_high : source_color = vec3(0.74, 0.71, 0.65);  // вершины/снег
uniform vec3 sea_color : source_color = vec3(0.02, 0.07, 0.14);   // вода/рассол (has_water = 1)
uniform vec3 ice_color : source_color = vec3(0.92, 0.96, 1.00);   // полярные шапки
uniform float has_water : hint_range(0.0, 1.0) = 0.0;             // 1 — есть океан/рассол
uniform float sea_level : hint_range(0.2, 0.8) = 0.5;             // порог воды по полю рельефа
uniform float ice_latitude : hint_range(0.4, 1.0) = 0.90;         // |n.y| начала шапок; 1.0 — выключить
uniform float ridge_amount : hint_range(0.0, 1.0) = 0.5;          // горные хребты/разломы
uniform float detail_strength : hint_range(0.0, 1.0) = 0.55;      // мелкая светотень рельефа

// --- Облака ---
uniform vec3 cloud_color : source_color = vec3(0.90, 0.93, 0.97);
uniform float cloud_amount : hint_range(0.0, 1.0) = 0.0;
uniform float cloud_threshold : hint_range(0.35, 0.85) = 0.58;

// --- Свечение (лава/токсичные/экзотические миазмы) ---
uniform vec3 emissive_color : source_color = vec3(0.0, 0.0, 0.0);
uniform float emissive_strength : hint_range(0.0, 2.0) = 0.0;

// --- Свет и атмосфера ---
uniform vec3 sun_direction = vec3(0.0, 0.0, 1.0);                 // МИРОВОЕ направление на звезду
uniform vec3 light_color : source_color = vec3(1.00, 0.96, 0.90);
uniform float ambient : hint_range(0.0, 0.5) = 0.10;              // подсветка ночной стороны
uniform float diffuse : hint_range(0.0, 2.0) = 0.95;
uniform vec3 atmosphere_color : source_color = vec3(0.40, 0.60, 1.00);
uniform float atmosphere_strength : hint_range(0.0, 2.0) = 0.45;  // френелевская кайма по лимбу
uniform float rim_power : hint_range(1.0, 6.0) = 2.6;
uniform float specular_strength : hint_range(0.0, 4.0) = 0.0;     // блик воды (0 — без воды)

varying vec3 object_pos;

const int SP_MAX_OCTAVES = 4;

// FBM по 3D value-noise с явным числом октав; веса нормируются → результат в [0, 1].
float sp_fbm(vec3 p, int octaves)
{
    float value = 0.0;
    float amp = 0.5;
    float norm = 0.0;
    for (int i = 0; i < SP_MAX_OCTAVES; i++)
    {
        if (i >= octaves)
        {
            break;
        }

        value += amp * ds_noise3(p);
        p = (p * 2.03) + vec3(17.3, 9.1, 5.7);
        norm += amp;
        amp *= 0.5;
    }

    return value / max(norm, 1e-4);
}

// Гребневый шум: хребты/разломы (0 в долинах, 1 на гребнях).
float sp_ridged(vec3 p, int octaves)
{
    float value = 0.0;
    float amp = 0.5;
    float norm = 0.0;
    for (int i = 0; i < SP_MAX_OCTAVES; i++)
    {
        if (i >= octaves)
        {
            break;
        }

        float n = 1.0 - abs((2.0 * ds_noise3(p)) - 1.0);
        value += amp * n * n;
        p = (p * 2.11) + vec3(6.7, 13.9, 3.1);
        norm += amp;
        amp *= 0.5;
    }

    return value / max(norm, 1e-4);
}

void vertex()
{
    object_pos = VERTEX;
}

void fragment()
{
    vec3 n = normalize(object_pos);
    vec3 world_normal = normalize(mat3(MODEL_MATRIX) * n);
    vec3 sun = normalize(sun_direction + vec3(1e-6));
    // VIEW в spatial-фрагменте — в view space; переводим в мир (как в earthlike_ocean).
    vec3 view_dir = normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz);

    float sid = mod(seed, 97.0);
    vec3 seed_offset = vec3((sid * 1.37) + 3.1, (sid * 2.11) + 11.7, (sid * 0.73) + 5.3);
    int q = clamp(quality, 0, 2);
    int oct_base = 2 + q;
    int oct_detail = (q == 0) ? 1 : 2;
    int oct_cloud = (q == 0) ? 1 : q + 1;
    int oct_ridge = (q == 0) ? 1 : 2;

    // --- Рельеф: крупные материки/бассейны + мелкая светотень ---
    float base = sp_fbm((n * 2.35) + seed_offset, oct_base);
    float detail = sp_fbm((n * 11.0) + (seed_offset * 1.7), oct_detail);
    float h = (base * 0.84) + (detail * 0.16);

    // --- Хребты/разломы: узкие светлые гребни по гребневому шуму ---
    float ridge = sp_ridged((n * 3.6) + (seed_offset * 2.3), oct_ridge);
    float ridge_mask = smoothstep(0.62, 0.90, ridge) * ridge_amount;

    // --- Цвет суши: низ → равнины → вершины, с мелкой вариацией яркости ---
    vec3 surface = mix(color_low, color_mid, smoothstep(0.24, 0.58, h));
    surface = mix(surface, color_high, smoothstep(0.58, 0.88, h));
    surface *= 0.86 + (detail_strength * (detail - 0.5) * 1.1);
    surface = mix(surface, color_high, ridge_mask * 0.35);

    // --- Вода/рассол: тёмные basin'ы с мелководьем у берегов ---
    float land = 1.0;
    if (has_water > 0.5)
    {
        land = smoothstep(sea_level - 0.02, sea_level + 0.02, h);
        float depth = clamp((sea_level - h) / 0.12, 0.0, 1.0);
        vec3 water = mix(sea_color + (atmosphere_color * 0.10), sea_color, smoothstep(0.0, 1.0, depth));
        surface = mix(water, surface, land);
    }

    // --- Полярные шапки: край «рваный» от поля рельефа ---
    float cap_edge = abs(n.y) + ((h - 0.5) * 0.10);
    float caps = smoothstep(ice_latitude, ice_latitude + 0.07, cap_edge);
    caps *= 1.0 - smoothstep(0.995, 1.0, ice_latitude);
    surface = mix(surface, ice_color, caps * 0.92);

    // --- Облака: собственный медленный дрейф вокруг оси Y (без швов) ---
    float cloud_alpha = 0.0;
    if (cloud_amount > 0.001)
    {
        float a = TIME * cloud_speed * DS_TAU;
        float ca = cos(a);
        float sa = sin(a);
        vec3 cn = vec3((ca * n.x) + (sa * n.z), n.y, (ca * n.z) - (sa * n.x));
        float cl = sp_fbm((cn * 3.4) + (seed_offset * 0.9), oct_cloud);
        cl = ((cl - 0.5) * 1.25) + 0.5;
        cloud_alpha = cloud_amount * smoothstep(cloud_threshold, cloud_threshold + 0.10, cl);
        surface = mix(surface, cloud_color, cloud_alpha * 0.92);
    }

    // --- Мягкий терминатор ---
    float ndl = dot(world_normal, sun);
    float dif = (max(ndl, 0.0) * 0.85) + (smoothstep(-0.20, 0.24, ndl) * 0.15);
    // Ночная сторона чуть синеет от рассеянного света атмосферы.
    vec3 ambient_light = (light_color * ambient)
        + (atmosphere_color * (ambient * 0.35));
    vec3 color = surface * ((light_color * diffuse * dif) + ambient_light);

    // --- Блик воды (если океан есть): полувектор, Френель и затухание у терминатора ---
    if (specular_strength > 0.001 && has_water > 0.5)
    {
        float ndv = clamp(dot(world_normal, view_dir), 0.0, 1.0);
        float fres = 1.0 - ndv;
        vec3 half_sum = sun + view_dir;
        vec3 half_dir = half_sum * inversesqrt(max(dot(half_sum, half_sum), 1e-6));
        float spe = clamp(dot(world_normal, half_dir), 0.0, 1.0);
        float water = (1.0 - land) * (1.0 - caps) * (1.0 - (cloud_alpha * 0.85));
        float glint = (pow(spe, 96.0) * (0.45 + (0.55 * pow(fres, 3.0)))) + (pow(spe, 12.0) * 0.06);
        color += light_color * (specular_strength * water * glint * smoothstep(-0.06, 0.10, ndl));
    }

    // --- Свечение: широкие пятна миазмов + горячие прожилки, сильнее на ночной стороне ---
    if (emissive_strength > 0.001)
    {
        float mottle = sp_fbm((n * 4.2) + (seed_offset * 2.7), 3);
        float veins = sp_ridged((n * 5.2) + (seed_offset * 3.1), 2);
        float mask = smoothstep(0.50, 0.78, mottle) * (0.55 + (0.45 * smoothstep(0.75, 0.95, veins)));
        float night = 0.45 + (0.55 * (1.0 - max(ndl, 0.0)));
        color += emissive_color * (emissive_strength * mask * night * 0.55);
    }

    // --- Френелевская кайма атмосферы: днём ярче, на ночной стороне тусклее ---
    float ndv_rim = clamp(dot(world_normal, view_dir), 0.0, 1.0);
    float day = smoothstep(-0.25, 0.35, ndl);
    float rim = pow(1.0 - ndv_rim, rim_power) * (0.30 + (0.70 * day));
    color += atmosphere_color * (atmosphere_strength * rim);

    // В unshaded-режиме Compatibility/ANGLE ALBEDO идёт на экран «как есть».
    ALBEDO = clamp(color, 0.0, 1.0);
}
