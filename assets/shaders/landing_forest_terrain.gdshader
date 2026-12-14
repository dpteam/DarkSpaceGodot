shader_type canvas_item;
render_mode blend_mix;

// Dark Space — полноэкранный процедурный лес/озёра/облака для фона посадки на Jungle/Oceanic/Terran
// (canvas_item; без текстур, iChannel, motion blur, TAA и iMouse).
//
// Источник идеи: референс владельца проекта «terrain with forest, lakes and clouds»
// (docs/ref-forest-terrain.glsl.txt):
//   - value-noise 3D fbm 4 октавы: 0.5*n(p)+0.25*n(M3*p*2.02)+0.125*n(M3*p*2.03)+0.0625*n(M3*p*2.01);
//   - envelope(p): маска озера isLake = 1-smoothstep(0.62,0.72,noise(0.001*p.zx)) + высота рельефа;
//   - raymarchTerrain: h=mapTerrain(ro+rd*t), normal — конечные разности eps=0.02; lig=(0.7,0.4,0.2);
//   - лес: слой крон над рельефом (r=h/e, den=smoothstep(r,1,noise(0.15*xz)) с затуханием к верхушке,
//     осенняя палитра mate=0.6*(0.5,0.5,0.1)+0.3*noise, sun-side BRDF, маска 1-isLake);
//   - облака: плотность fbm + подсветка со стороны солнца; отражение озера с возмущённой нормалью и
//     солнечным бликом; камера на радиусе 32 с медленным облётом, roll=0.3*cos(0.07*t), focal=1.75;
//   - пост: гамма, контраст smoothstep, лёгкая десатурация 0.2, тёплый тинт, виньетка.
//
// Упрощения под Godot 4.7.2 Compatibility (RDP/ANGLE; 640×480 или SubViewport 320×240):
//   - нет motion blur (32 тапа репроекции) и TAA-истории; звёзд/текстур/iChannel нет;
//   - шаги марша рельефа: 24 / 36 / 52 для quality = 1 / 2 / 3 (вместо 80), max_distance = 40 (вместо 50);
//   - объёмный 512-шаговый лес заменён срезом крон из 4 / 7 / 10 слоёв (по quality) с одной cluster-выборкой
//     на слой + маской озера и 2D-палитрой; для лучей в небо лес не считается;
//   - 64-шаговый raymarch облаков заменён 2.5D-слоем на высоте cloud_height: проекция луча на плоскость
//     облаков + два вызова fbm (плотность и сэмпл к солнцу для подсветки); считается только для неба;
//   - маска озера и высота рельефа используют короткий 2D value-noise (4 хэша на выборку);
//   - бюджет quality=2: луч в небо ≈ 1 шаг рельефа + 2 fbm3D (облака); луч в землю/воду ≈ 8–20 шагов
//     рельефа (до 36) × 2 noise2 + 4×2 нормали + 7×3 срезов леса ≈ 50–100 коротких noise2 (≈ 250–400 хэшей)
//     + 2 fbm3D на отражение/небо; это в разы дешевле 80 шагов + 512 шагов леса + 64 шага облаков.
//     Для RDP: quality=1 (24 шага, 4 среза), tree_height/cloud_amount при желании уменьшить.

uniform vec2 resolution = vec2(640.0, 480.0);
uniform float seed = 0.0;
uniform float speed = 1.0;
uniform int quality : hint_range(1, 3) = 2;
uniform int iterations_override = 0; // 0 — авто (24/36/52); >0 — ручное число шагов (8..80)
uniform float max_distance : hint_range(8.0, 80.0) = 40.0;
uniform float time_override = -1.0; // >=0 — фиксированное время (кадры/отладка), -1 — TIME*speed
uniform float tree_height : hint_range(0.15, 0.8) = 0.44;
uniform float cloud_height : hint_range(1.8, 6.0) = 2.9;
uniform float cloud_amount : hint_range(0.0, 1.0) = 0.85;
uniform float roll_amount : hint_range(0.0, 1.0) = 1.0;

uniform vec3 light_dir = vec3(0.742781, 0.424446, 0.212223); // normalize(vec3(0.7, 0.4, 0.2))
uniform vec3 sky_zenith_color : source_color = vec3(0.10, 0.28, 0.62);
uniform vec3 sky_horizon_color : source_color = vec3(0.80, 0.64, 0.44);
uniform vec3 sun_color : source_color = vec3(1.0, 0.86, 0.62);
uniform vec3 sun_glow_color : source_color = vec3(1.0, 0.55, 0.24);
uniform vec3 ambient_sky : source_color = vec3(0.26, 0.36, 0.52);
uniform vec3 ground_green : source_color = vec3(0.17, 0.28, 0.10);
uniform vec3 ground_dry : source_color = vec3(0.40, 0.30, 0.15);
uniform vec3 tree_green : source_color = vec3(0.08, 0.24, 0.08);
uniform vec3 tree_gold : source_color = vec3(0.90, 0.48, 0.08);
uniform vec3 water_deep : source_color = vec3(0.03, 0.10, 0.15);
uniform vec3 foam_color : source_color = vec3(0.86, 0.90, 0.88);
uniform vec3 cloud_light : source_color = vec3(1.0, 0.96, 0.88);
uniform vec3 cloud_dark : source_color = vec3(0.32, 0.40, 0.56);
uniform float exposure : hint_range(0.2, 4.0) = 1.0;
uniform float gamma = 0.4545;

const mat3 M3 = mat3(
    vec3(0.0, 0.8, 0.6),
    vec3(-0.8, 0.36, -0.48),
    vec3(-0.6, -0.48, 0.64));

float f_hash12(vec2 p)
{
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

float f_hash13(vec3 p)
{
    p = fract(p * 0.1031);
    p += dot(p, p.zyx + 31.32);
    return fract((p.x + p.y) * p.z);
}

// 2D value-noise (квинтическая интерполяция, 4 хэша).
float f_noise2(vec2 x)
{
    vec2 i = floor(x);
    vec2 f = fract(x);
    vec2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    float a = f_hash12(i);
    float b = f_hash12(i + vec2(1.0, 0.0));
    float c = f_hash12(i + vec2(0.0, 1.0));
    float d = f_hash12(i + vec2(1.0, 1.0));
    return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

// 3D value-noise (8 хэшей).
float f_noise3(vec3 x)
{
    vec3 i = floor(x);
    vec3 f = fract(x);
    vec3 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    float n000 = f_hash13(i);
    float n100 = f_hash13(i + vec3(1.0, 0.0, 0.0));
    float n010 = f_hash13(i + vec3(0.0, 1.0, 0.0));
    float n110 = f_hash13(i + vec3(1.0, 1.0, 0.0));
    float n001 = f_hash13(i + vec3(0.0, 0.0, 1.0));
    float n101 = f_hash13(i + vec3(1.0, 0.0, 1.0));
    float n011 = f_hash13(i + vec3(0.0, 1.0, 1.0));
    float n111 = f_hash13(i + vec3(1.0, 1.0, 1.0));
    return mix(
        mix(mix(n000, n100, u.x), mix(n010, n110, u.x), u.y),
        mix(mix(n001, n101, u.x), mix(n011, n111, u.x), u.y),
        u.z);
}

// 4-октавный value-noise FBM референса с поворотом M3 (4 вызова f_noise3).
float f_fbm(vec3 p)
{
    vec3 s = vec3(seed * 3.1, seed * 7.3, seed * 5.7);
    float v = 0.5 * f_noise3(p + s);
    v += 0.25 * f_noise3((M3 * p * 2.02) + s + vec3(1.7, 4.1, 2.3));
    v += 0.125 * f_noise3((M3 * p * 2.03) + s + vec3(5.3, 1.9, 7.7));
    v += 0.0625 * f_noise3((M3 * p * 2.01) + s + vec3(8.1, 3.3, 6.5));
    return v;
}

// --- envelope: маска озера (низкочастотный шум) + холмы; lake=1 — озёрная котловина ---
void forest_envelope(vec2 xz, out float env, out float lake, out float hills, out float low)
{
    low = f_noise2((xz * 0.050) + vec2(seed * 13.7, seed * 7.3));
    // Озёра занимают ~25–30 % площади (low < 0.38..0.52), остальное — лесные холмы.
    lake = 1.0 - smoothstep(0.38, 0.52, low);
    float h1 = f_noise2((xz * 0.085) + vec2(seed * 5.1, seed * 17.9));
    float h2 = f_noise2((xz * 0.26) + vec2(seed * 11.3, seed * 2.7));
    hills = (0.68 * h1) + (0.32 * h2);
    float land_h = 0.12 + (0.86 * hills);
    float lake_bed = 0.06 + (0.04 * hills);
    env = mix(land_h, lake_bed, lake);
}

float forest_env(vec2 xz)
{
    float env;
    float lake;
    float hills;
    float low;
    forest_envelope(xz, env, lake, hills, low);
    return env;
}

float forest_map(vec3 p)
{
    return p.y - forest_env(p.xz);
}

// Нормаль рельефа конечными разностями (eps = 0.045).
vec3 forest_normal(vec2 xz, float eps)
{
    float ex1 = forest_env(xz + vec2(eps, 0.0));
    float ex0 = forest_env(xz - vec2(eps, 0.0));
    float ez1 = forest_env(xz + vec2(0.0, eps));
    float ez0 = forest_env(xz - vec2(0.0, eps));
    return normalize(vec3(ex1 - ex0, 2.0 * eps, ez1 - ez0));
}

// Небо: градиент зенит→горизонт + гало/диск солнца (без шума; облака накладываются отдельно).
vec3 forest_sky(vec3 rd, vec3 lig)
{
    float up = clamp(rd.y, 0.0, 1.0);
    // Голубое небо доминирует уже при подъёме на ~10–15°, тёплый горизонт — узкая полоса.
    vec3 col = mix(sky_horizon_color, sky_zenith_color, smoothstep(-0.02, 0.42, up));
    float sd = max(dot(rd, lig), 0.0);
    col += sun_glow_color * pow(sd, 9.0) * 0.55;
    col += sun_color * pow(sd, 220.0) * 1.6;
    return col;
}

// Плотность облаков в точке облачной плоскости: fbm 4 октавы + профиль по высоте (аналог mapClouds).
float forest_cloud_density(vec2 xz, float t)
{
    vec2 drift = vec2(t * 0.010, t * 0.004);
    vec3 p = vec3((xz + drift) * 0.23, seed * 2.1 + 0.7);
    float f = f_fbm(p);
    float profile = 1.0 - (0.30 * abs(2.8 - cloud_height));
    // Порог даёт отдельные кучевые пятна (0..1), а не сплошную пелену.
    return smoothstep(0.10, 0.44, profile - (1.45 * f) + 0.05);
}

// 2.5D-слой облаков: проекция луча на высоту cloud_height, fbm + сэмпл к солнцу (sun-facing glow).
vec3 forest_clouds(vec3 sky_col, vec3 ro, vec3 rd, vec3 lig, float t)
{
    if (rd.y < 0.018)
    {
        return sky_col;
    }

    float tc = (cloud_height - ro.y) / rd.y;
    if (tc < 0.0 || tc > 170.0)
    {
        return sky_col;
    }

    vec2 cpos = ro.xz + (rd.xz * tc);
    float d = forest_cloud_density(cpos, t);
    float d_sun = forest_cloud_density(cpos + (lig.xz * 2.4), t);

    // Подсветка со стороны солнца: разница плотности к солнцу + вклад направления на солнце.
    float toward_sun = clamp(dot(rd, lig), 0.0, 1.0);
    float lit = clamp(0.45 + (0.85 * (d - d_sun)) + (0.55 * toward_sun), 0.0, 1.0);
    vec3 cloud_col = mix(cloud_dark, cloud_light, lit) * (0.86 + (0.26 * d));
    cloud_col += sun_glow_color * pow(toward_sun, 6.0) * 0.55;

    // У горизонта облака сходят на нет (меньше вытянутых полос), выше — плотные кучевые пятна.
    float cover = d * cloud_amount * smoothstep(0.035, 0.22, rd.y) * (1.0 - smoothstep(110.0, 170.0, tc));
    return mix(sky_col, cloud_col, clamp(cover, 0.0, 0.94));
}

// Камера референса: медленный облёт по радиусу 32, взгляд на следующую точку пути, опциональный roll.
vec3 forest_path(float tt)
{
    return vec3(
        32.0 * cos(0.2 + (0.1125 * tt)),
        1.2,
        32.0 * sin(0.1 + (0.12375 * tt)));
}

void fragment()
{
    vec2 res = max(resolution, vec2(1.0));
    // FRAGCOORD в canvas_item (Godot 4.7 Compatibility) идёт сверху вниз; Y переворачиваем.
    vec2 q = ((2.0 * FRAGCOORD.xy) - res) / res.y;
    q.y = -q.y;

    float t_h = (time_override >= 0.0) ? time_override : (TIME * speed);

    vec3 ro = forest_path(t_h);
    vec3 ta = forest_path(t_h + 1.0);
    // В референсе ta.y *= 0.2 (взгляд сильно вниз); здесь взгляд чуть выше, чтобы в кадр входили
    // кроны на фоне неба, облака и солнце.
    ta.y = 0.90;
    vec3 fwd = normalize(ta - ro);
    vec3 right = normalize(cross(fwd, vec3(0.0, 1.0, 0.0)));
    vec3 up = cross(right, fwd);

    float roll = 0.3 * cos(0.07 * t_h) * roll_amount;
    vec3 r2 = (right * cos(roll)) + (up * sin(roll));
    vec3 u2 = (-right * sin(roll)) + (up * cos(roll));
    vec3 rd = normalize((fwd * 1.75) + (r2 * q.x) + (u2 * q.y));

    vec3 lig = light_dir;
    float lig_len = length(lig);
    lig = lig_len > 1e-5 ? (lig / lig_len) : normalize(vec3(0.7, 0.4, 0.2));

    int steps = (quality <= 1) ? 24 : ((quality == 2) ? 36 : 52);
    if (iterations_override > 0)
    {
        steps = clamp(iterations_override, 8, 80);
    }

    int tree_slices = (quality <= 1) ? 4 : ((quality == 2) ? 7 : 10);

    // --- Марш рельефа: h = p.y - envelope(p.xz) ---
    float t = 0.0;
    float t_hit = -1.0;
    for (int i = 0; i < 80; i++)
    {
        if (i >= steps)
        {
            break;
        }

        vec3 p = ro + (rd * t);
        float h = forest_map(p);
        if (h < 0.003)
        {
            t_hit = t;
            break;
        }

        // Луч вышел выше потолка рельефа и идёт вверх — попаданий дальше не будет.
        if (p.y > 1.25 && rd.y >= 0.0)
        {
            break;
        }

        t += max(h * 0.9, 0.006);
        if (t > max_distance)
        {
            break;
        }
    }

    vec3 col;

    if (t_hit > 0.0)
    {
        vec3 pos = ro + (rd * t_hit);
        float env_hit;
        float lake_hit;
        float hills_hit;
        float low_hit;
        forest_envelope(pos.xz, env_hit, lake_hit, hills_hit, low_hit);

        // --- Слой крон: срезы вдоль луча перед точкой рельефа (упрощение 512-шагового объёма) ---
        vec3 tree_col = vec3(0.0);
        float tree_trans = 1.0;
        float tree_start = max(0.0, t_hit - 4.5);
        float slice_len = (t_hit - tree_start) / float(tree_slices);
        for (int i = 0; i < 10; i++)
        {
            if (i >= tree_slices)
            {
                break;
            }

            float ts = tree_start + ((float(i) + 0.5) * slice_len);
            vec3 ps = ro + (rd * ts);
            float env_s;
            float lake_s;
            float hills_s;
            float low_s;
            forest_envelope(ps.xz, env_s, lake_s, hills_s, low_s);
            if (lake_s > 0.45)
            {
                continue;
            }

            float top = env_s + tree_height;
            if (ps.y > env_s + 0.012 && ps.y < top)
            {
                float r = clamp((ps.y - env_s) / tree_height, 0.0, 1.0);
                // Две частоты: cluster — лесные пятна, cell — отдельные кроны (дёшево, hash по ячейкам).
                float cluster = f_noise2((ps.xz * 2.15) + vec2(seed * 9.1 + 3.3, seed * 4.7 + 8.2));
                // Мелкая крона: 2D-шум по xz + лёгкий сдвиг по высоте (без квадратных ячеек hash).
                float cell = f_noise2((ps.xz * 5.4) + vec2(ps.y * 3.1, seed * 2.1 + 4.0));
                float den = smoothstep(0.30, 0.62, cluster);
                // Вертикальный профиль кроны: гуще в середине/внизу, заостряется к верхушке.
                den *= smoothstep(0.0, 0.12, r) * (1.0 - (0.88 * smoothstep(0.62, 1.0, r)));
                den *= 0.55 + 0.45 * smoothstep(0.25, 0.75, cell);

                float gold_mix = smoothstep(0.40, 0.66, (low_s * 0.55) + (cell * 0.40) + ((1.0 - cluster) * 0.25));
                vec3 mate = mix(tree_green, tree_gold, gold_mix) * (0.58 + (0.72 * cell));
                float facing = clamp(dot(normalize(ps - ro), lig), -1.0, 1.0);
                float light_t = max(0.38 + (0.22 * clamp(lig.y, 0.0, 1.0)) + (0.34 * cell) + (0.36 * facing), 0.10);
                vec3 tcol = mate * ((sun_color * light_t * 1.25) + (ambient_sky * 0.40));

                float alpha = 1.0 - exp(-den * 30.0 * slice_len);
                tree_col += tree_trans * alpha * tcol;
                tree_trans *= 1.0 - alpha;
            }
        }

        // --- Земля или озеро ---
        vec3 base_col;
        if (lake_hit > 0.5)
        {
            // Вода: рябь по 2D-шуму, френель, отражение неба, солнечный блик, пена у кромки.
            vec3 wn = forest_normal(pos.xz * 1.7 + vec2(seed * 1.3, t_h * 0.03), 0.16);
            wn = normalize(mix(vec3(0.0, 1.0, 0.0), wn, 0.55));
            vec3 refl = reflect(rd, wn);
            refl.y = abs(refl.y) + 0.05;
            refl = normalize(refl);

            float cos_v = clamp(dot(-rd, wn), 0.0, 1.0);
            float fres = 0.02 + (0.98 * pow(1.0 - cos_v, 5.0));
            vec3 sky_r = forest_sky(refl, lig);
            vec3 deep = water_deep * (0.35 + (0.35 * clamp(lig.y, 0.0, 1.0)));
            base_col = mix(deep, sky_r, clamp(0.28 + (0.62 * fres), 0.0, 0.95));

            float glint = pow(max(dot(refl, lig), 0.0), 90.0);
            base_col += sun_color * glint * 1.35;

            float shore = smoothstep(0.50, 0.57, lake_hit) * (1.0 - smoothstep(0.57, 0.67, lake_hit));
            base_col = mix(base_col, foam_color * (ambient_sky + sun_color * 0.5), clamp(shore * 0.55, 0.0, 0.65));
        }
        else
        {
            vec3 n = forest_normal(pos.xz, 0.045);
            float dif = max(dot(n, lig), 0.0);
            float tone = smoothstep(0.40, 0.70, hills_hit);
            float patch = f_noise2((pos.xz * 0.85) + vec2(seed * 2.3, seed * 6.1));
            vec3 ground = mix(ground_green, ground_dry, clamp((tone * 0.65) + (patch * 0.55), 0.0, 1.0));
            ground *= 0.72 + (0.45 * low_hit);
            // Песчаная/травянистая кромка у озера.
            float beach = smoothstep(0.26, 0.40, lake_hit) * (1.0 - smoothstep(0.40, 0.50, lake_hit));
            ground = mix(ground, ground_dry * 1.15, beach * 0.60);
            base_col = ground * ((ambient_sky * 0.70) + (sun_color * dif * 1.10));
        }

        // Дальняя дымка (как экспоненциальный туман леса в референсе 1-exp(-0.0018*t^2)).
        float fog = 1.0 - exp(-0.0014 * t_hit * t_hit);
        base_col = mix(base_col, sky_horizon_color * 0.92, clamp(fog, 0.0, 0.85));

        col = (tree_trans * base_col) + tree_col;
    }
    else
    {
        col = forest_sky(rd, lig);
        if (rd.y > 0.018)
        {
            col = forest_clouds(col, ro, rd, lig, t_h);
        }
        else
        {
            col = mix(col, sky_horizon_color * 0.9, smoothstep(0.0, -0.12, rd.y));
        }
    }

    // --- Пост: экспозиция, гамма, мягкий контраст, лёгкая десатурация 0.2, тёплый тинт, виньетка ---
    col = 1.0 - exp(-max(col, vec3(0.0)) * exposure);
    col = pow(max(col, vec3(0.0)), vec3(gamma));
    col = mix(col, smoothstep(vec3(0.0), vec3(1.0), col), 0.22);
    float lum = dot(col, vec3(0.2126, 0.7152, 0.0722));
    col = mix(vec3(lum), col, 0.80);
    col *= vec3(1.06, 1.05, 1.0);

    vec2 vq = FRAGCOORD.xy / res;
    float vig = pow(max(16.0 * vq.x * vq.y * (1.0 - vq.x) * (1.0 - vq.y), 0.0), 0.1) * 0.9 + 0.1;
    col *= vig;

    COLOR = vec4(clamp(col, 0.0, 1.0), 1.0);
}
