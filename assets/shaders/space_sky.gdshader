shader_type sky;

// Процедурное звёздное небо Dark Space: звёзды, объёмные туманности (3D domain-warped fbm
// с пылевыми складками и HII-карманами) и широкий звёздный Млечный Путь.
// Всё считается из направления взгляда EYEDIR и seed: без текстур, без TIME, детерминированно.
//
// Бюджет шума на пиксель неба (value_noise = 8 хэшей hash13):
//   варп 3 × fbm2 (16) = 48, облака fbm5 = 40, детали fbm4 = 32,
//   маска региона 1 value_noise = 8; звёзды/пыль/сгустки ≈ 3–5 (ветки по хэшам).
//   Итого ≈ 131–133 хэша (старый шейдер: 42–44).

uniform float seed = 0.0;
uniform float star_density : hint_range(0.0, 0.2) = 0.055;
uniform float star_brightness : hint_range(0.0, 4.0) = 1.35;
uniform vec3 nebula_color : source_color = vec3(0.10, 0.20, 0.32);
uniform vec3 nebula_secondary_color : source_color = vec3(0.72, 0.16, 0.30);
uniform float nebula_strength : hint_range(0.0, 1.0) = 0.32;
uniform float galaxy_strength : hint_range(0.0, 1.0) = 0.22;
uniform float nebula_scale : hint_range(0.25, 4.0) = 1.0;
uniform float nebula_dust_strength : hint_range(0.0, 1.0) = 0.62;
uniform float nebula_warmth : hint_range(0.0, 1.0) = 0.55;
uniform float nebula_knots : hint_range(0.0, 1.0) = 0.65;
// Щадящий режим для слабых GPU (Anbernic H700 / Mali-G31): 2 октавы вместо 5/4 в облаках и детали.
uniform float low_spec : hint_range(0.0, 1.0) = 0.0;

const vec3 HII_AMBER = vec3(0.82, 0.44, 0.17);
const vec3 HII_CORE = vec3(0.95, 0.52, 0.38);
const vec3 MW_COOL = vec3(0.52, 0.64, 0.94);
const vec3 MW_WARM = vec3(0.86, 0.78, 0.64);

float hash13(vec3 p)
{
    p = fract(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

float value_noise(vec3 p)
{
    vec3 i = floor(p);
    vec3 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);

    float n000 = hash13(i + vec3(0.0, 0.0, 0.0));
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
    float nxy0 = mix(nx00, nx10, f.y);
    float nxy1 = mix(nx01, nx11, f.y);
    return mix(nxy0, nxy1, f.z);
}

// 2 октавы: дешёвый низкочастотный шум для доменного искажения.
float fbm2(vec3 p)
{
    float n0 = value_noise(p);
    float n1 = value_noise(p * 2.07 + vec3(13.7, 4.3, 8.9));
    return n0 * 0.6667 + n1 * 0.3333;
}

// 4 октавы: детализация туманности, пыль, цветовые маски, зерно Млечного Пути.
float fbm4(vec3 p)
{
    float value = 0.0;
    float amplitude = 0.5;
    float norm = 0.0;
    for (int octave = 0; octave < 4; octave++)
    {
        value += amplitude * value_noise(p);
        norm += amplitude;
        p = p * 2.03 + vec3(11.3, 5.7, 9.1);
        amplitude *= 0.5;
    }
    return value / norm;
}

// 5 октав: основной объём облаков (форма + крупные сгустки + рваные края).
float fbm5(vec3 p)
{
    float value = 0.0;
    float amplitude = 0.5;
    float norm = 0.0;
    for (int octave = 0; octave < 5; octave++)
    {
        value += amplitude * value_noise(p);
        norm += amplitude;
        p = p * 2.03 + vec3(7.9, 12.4, 3.6);
        amplitude *= 0.5;
    }
    return value / norm;
}

void sky()
{
    vec3 dir = normalize(EYEDIR);

    // Сидовые смещения доменов: seed может быть большим (WorldSeed % 100000),
    // поэтому сначала заворачиваем его в дробную часть.
    float s = seed;
    vec3 seed_off = fract(vec3(s * 0.0137, s * 0.0271, s * 0.0419)) * 47.0 + vec3(3.7, 11.3, 6.1);
    vec3 seed_off2 = fract(vec3(s * 0.0511, s * 0.0733, s * 0.0197)) * 31.0 + vec3(8.2, 2.9, 14.6);

    // Базовый градиент глубокого космоса.
    float horizon = smoothstep(-0.7, 0.9, dir.y);
    vec3 color = mix(vec3(0.003, 0.004, 0.010), vec3(0.010, 0.013, 0.026), horizon);

    // ------------------------------------------------------------------
    // Туманность: 3D-облака в пространстве направлений.
    // p — низкочастотный домен (крупные комплексы), w — низкочастотный
    // векторный варп (3 × fbm2), q — варпнутый домен для fbm5/fbm4.
    // ------------------------------------------------------------------
    float scale = max(nebula_scale, 0.05);
    bool low = low_spec > 0.5;
    vec3 p = dir * (2.10 * scale) + seed_off;
    vec3 wp = p * 0.58 + seed_off2 * 0.13;
    vec3 w = vec3(
        low ? value_noise(wp + vec3(0.0, 7.3, 2.1)) : fbm2(wp + vec3(0.0, 7.3, 2.1)),
        low ? value_noise(wp + vec3(5.2, 1.4, 8.6)) : fbm2(wp + vec3(5.2, 1.4, 8.6)),
        low ? value_noise(wp + vec3(9.1, 4.8, 3.3)) : fbm2(wp + vec3(9.1, 4.8, 3.3))
    );
    vec3 q = p + (w - 0.5) * 1.85;

    // Крупная маска комплексов: часть неба остаётся тёмной, облака — островами.
    float region_base = value_noise(p * 0.47 + seed_off2);
    float region = smoothstep(0.36, 0.68, region_base);

    float cloud = low ? (value_noise(q) * 0.62 + (value_noise(q * 2.07 + vec3(7.9, 12.4, 3.6)) * 0.38)) : fbm5(q);
    float detail = low ? value_noise(q * 2.65 + seed_off2) : fbm4(q * 2.65 + seed_off2);

    // Форма облаков: fbm5 + мелкая «кочанная» детализация рваных краёв.
    float shape = cloud + (detail - 0.5) * 0.42;
    float region_soft = smoothstep(0.42, 0.70, region_base);
    float wisp = smoothstep(0.45, 0.64, shape) * region_soft;
    float core = smoothstep(0.53, 0.75, shape) * region_soft;

    // Пылевые складки/полосы: провалы и гребни detail внутри облачных комплексов.
    float dust_body = smoothstep(0.44, 0.27, detail);
    float dust_fold = smoothstep(0.070, 0.012, abs(detail - 0.55)) * 0.22;
    float dust_amt = clamp(dust_body + dust_fold, 0.0, 1.0) * region_soft * smoothstep(0.30, 0.55, shape);
    float absorb = 1.0 - dust_amt * nebula_dust_strength;

    // Палитра: холодное ядро (бирюзово-синий ↔ сине-фиолетовый) и тёплые HII-карманы.
    float hue_mix = smoothstep(0.34, 0.70, region_base + (w.y - 0.5) * 0.45);
    vec3 cool = mix(nebula_color * vec3(0.32, 1.36, 1.18), nebula_color * vec3(1.46, 0.72, 1.22), hue_mix);
    float warm_mask = smoothstep(0.53, 0.68, detail + (w.x - 0.5) * 0.30)
        * smoothstep(0.46, 0.68, shape) * region_soft;
    vec3 warm = mix(nebula_secondary_color, HII_AMBER, smoothstep(0.58, 0.78, detail) * 0.60);
    vec3 tint = mix(cool, warm * 1.25, warm_mask * nebula_warmth);

    float glow = wisp * 0.46 + core * core * 1.50 + core * wisp * 0.35;
    vec3 nebula = tint * glow;
    float hii_core = smoothstep(0.62, 0.80, detail) * core * warm_mask;
    nebula += HII_CORE * hii_core * nebula_warmth * 0.60;
    nebula *= absorb * 1.12;

    // Пыль также притеняет фон (силуэт складок на фоне свечения).
    color *= 1.0 - dust_amt * nebula_dust_strength * 0.32 * region;
    color += nebula * nebula_strength;

    // ------------------------------------------------------------------
    // Млечный Путь: широкий диффузный диагональный пояс (не лента),
    // зернистые звёздные облака, тёмные разломы пыли, низкий контраст.
    // ------------------------------------------------------------------
    vec3 mw_n = normalize(vec3(
        0.52 + (fract(s * 0.0173) - 0.5) * 0.40,
        0.70,
        0.49 + (fract(s * 0.0291) - 0.5) * 0.40
    ));
    float lat = dot(dir, mw_n);
    // Края пояса неровные: их сдвигает и расширяет уже посчитанный низкочастотный шум.
    float lat_w = lat + (w.y - 0.5) * 0.24 + (region_base - 0.5) * 0.12;
    float width = 0.25 + (w.z - 0.5) * 0.12;
    float mw_band = exp(-(lat_w * lat_w) / (width * width));
    float mw_halo = exp(-(lat_w * lat_w) / 0.50);

    float mw_clouds = smoothstep(0.36, 0.64, detail * 0.50 + cloud * 0.60 + (region_base - 0.5) * 0.18);

    // Тёмные разломы: извилистые полосы пыли, смещённые от центра пояса.
    float rift_lat = lat - 0.02 + (w.x - 0.5) * 0.20 + (detail - 0.5) * 0.15;
    float rift = exp(-(rift_lat * rift_lat) / 0.0050)
        * smoothstep(0.32, 0.60, region_base + (detail - 0.5) * 0.9);
    float rift2_lat = lat + 0.09 + (w.z - 0.5) * 0.14;
    float rift2 = exp(-(rift2_lat * rift2_lat) / 0.0030)
        * smoothstep(0.40, 0.66, region_base + (0.5 - detail) * 0.8);
    float mw_dust = clamp(rift * 0.80 + rift2 * 0.55 + dust_amt * 0.15, 0.0, 1.0);
    float mw_clear = 1.0 - mw_dust * 0.82;

    float mw = (mw_band * (0.16 + 0.84 * mw_clouds) + mw_halo * 0.14) * mw_clear;
    vec3 mw_tint = mix(MW_COOL, MW_WARM, smoothstep(0.50, 0.80, mw_clouds) * 0.28);
    color += mw_tint * mw * galaxy_strength * 1.30;

    // Звёздная пыль Млечного Пути: мелкие частые точки только в поясе и его облаках.
    vec3 sdust_grid = dir * 340.0;
    vec3 sdust_cell = floor(sdust_grid);
    vec3 sdust_local = fract(sdust_grid) - 0.5;
    float sdust_presence = hash13(sdust_cell + vec3(51.3, 9.1, 33.7) + seed);
    float sdust_point = smoothstep(0.30, 0.05, length(sdust_local));
    float sdust_gate = mw_band * mw_clear * (0.20 + 0.80 * mw_clouds) * clamp(galaxy_strength * 6.0, 0.0, 1.0);
    if (sdust_presence > 1.0 - 0.085 * sdust_gate && sdust_point > 0.0)
    {
        float smag = hash13(sdust_cell + vec3(11.0, 3.0, 7.0) + seed);
        vec3 scol = mix(vec3(0.96, 0.84, 0.70), vec3(0.74, 0.86, 1.0), smag);
        color += scol * sdust_point * (0.22 + 0.55 * smag) * clamp(galaxy_strength * 4.5, 0.0, 2.0);
    }

    // ------------------------------------------------------------------
    // Звёзды: 3D-сетка направлений, точка внутри ячейки (как в исходном шейдере).
    // ------------------------------------------------------------------
    vec3 grid = dir * 260.0;
    vec3 cell = floor(grid);
    vec3 local = fract(grid) - 0.5;
    float presence = hash13(cell + vec3(seed, seed * 0.7, seed * 1.3));
    float point = smoothstep(0.16, 0.02, length(local));

    if (presence > 1.0 - star_density && point > 0.0)
    {
        float magnitude = pow(hash13(cell + vec3(7.1, 3.7, 1.9) + seed), 5.0);
        float temperature = hash13(cell + vec3(13.0, 21.0, 5.0) + seed);
        vec3 star_color = mix(vec3(1.0, 0.82, 0.62), vec3(0.72, 0.86, 1.0), temperature);
        color += star_color * point * (0.35 + magnitude) * star_brightness;
    }

    // Очень редкие яркие звёзды с мягким ореолом.
    vec3 bright_grid = dir * 46.0;
    vec3 bright_cell = floor(bright_grid);
    vec3 bright_local = fract(bright_grid) - 0.5;
    float bright_presence = hash13(bright_cell + vec3(31.0, 17.0, 23.0) + seed);
    if (bright_presence > 0.9975)
    {
        float halo = smoothstep(0.34, 0.0, length(bright_local));
        color += vec3(0.75, 0.85, 1.0) * halo * halo * 1.6;
    }

    // ------------------------------------------------------------------
    // Встроенные яркие сгустки/звёздные ясли в плотных областях туманности.
    // ------------------------------------------------------------------
    float knot_gate = core * region_soft * nebula_knots;
    if (knot_gate > 0.06)
    {
        vec3 knot_grid = dir * 150.0;
        vec3 knot_cell = floor(knot_grid);
        vec3 knot_local = fract(knot_grid) - 0.5;
        float knot_dist = length(knot_local);
        float knot_presence = hash13(knot_cell + vec3(41.7, 19.3, 7.9) + seed_off);
        float knot_point = smoothstep(0.22, 0.03, knot_dist);
        if (knot_presence > 0.986 && knot_point > 0.0)
        {
            float kt = hash13(knot_cell + vec3(3.1, 9.7, 27.4) + seed_off);
            vec3 knot_color = mix(vec3(1.0, 0.70, 0.82), vec3(0.70, 0.86, 1.0), kt);
            float knot_halo = smoothstep(0.50, 0.0, knot_dist);
            color += knot_color * (knot_point + knot_halo * knot_halo * 0.22)
                * (0.55 + 0.55 * kt) * knot_gate * 2.6 * star_brightness * absorb;
        }
    }

    COLOR = color;
}
