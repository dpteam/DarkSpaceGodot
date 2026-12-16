shader_type canvas_item;
render_mode blend_mix;

#include "res://assets/shaders/lib/common.gdshaderinc"

// Dark Space — полноэкранный прототип снижения на ледяную/океаническую планету (canvas_item).
//
// Источник идеи: референс владельца проекта «Ice planet + first-person descent/landing»
// (docs/ref-ice-landing.glsl.txt): камера стартует с высоты 2500 над планетой радиуса 300, за 26 с
// экспоненциально снижается до 2.5 (easing 1-(1-u)^3), одновременно доворачиваясь от взгляда вниз
// к горизонту (LOOK_DOWN=0.08); в кадре — атмосферное рассеяние (COL_AIR/ZENITH/HALO), облачный
// слой 10..28, океан с волнами/пеной/льдинами/SSS/френелем/бликами, снег/лёд, метель у поверхности,
// экспозиция 1.2 и гамма 0.4545.
//
// Упрощение под Compatibility/RDP (без 128^3 volume-текстуры и без 220-шагового raymarch):
//   - pass 1 референса (iChannel0 = 128^3 периодический value-noise) заменён процедурным
//     ds_noise3/ds_noise1 из common.gdshaderinc; никаких текстур, сэмплеров, sampler3D;
//   - вместо raymarch по рельефу/облакам — замкнутое аналитическое пересечение луча со сферой
//     (2–3 dot-операции), поэтому диск планеты, горизонт и наклон камеры получаются сами собой из
//     высоты/тангажа; облака, океан, льдины и снег рисуются перспективным 2D/3D fbm по точке
//     попадания; метель — экранные hash-снежинки (без 16 итераций объёма);
//   - бюджет: ~6–10 вызовов noise на пиксель (качество 2), т.е. заметно меньше 20–25;
//     quality=1 убирает часть слоёв (RDP), quality=3 добавляет октаву облаков/льдин и 3-й слой снежинок.
//
// Использование: ColorRect на весь экран (CanvasLayer) как оверлей перехода/загрузки или
// SubViewport 320×240. API: progress (0..1, уже сглаженный прогресс снижения; 0 — высота 2500,
// 1 — высота 2.5); auto_animate=true — самостоятельный цикл по TIME (26 с снижение + пауза до
// auto_loop, easing как в референсе); speed=0 останавливает волны/снег/дрейф (удобно для скриншотов);
// resolution = размер вьюпорта в пикселях (важно для base 640×480 и SubViewport 320×240).
// Цвета — линейные (как в референсе); на выходе экспозиция и гамма, поэтому COLOR уже sRGB.
// Это не spatial-материал планеты: для 3D-сферы в полёте используется ice_planet.gdshader.

uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform bool auto_animate = false;
uniform float auto_descent_time : hint_range(1.0, 60.0) = 26.0;
uniform float auto_loop : hint_range(1.0, 90.0) = 32.0;
uniform float speed = 1.0;
uniform float seed = 0.0;
uniform vec2 resolution = vec2(640.0, 480.0);
uniform int quality : hint_range(1, 3) = 2;
uniform float exposure : hint_range(0.2, 4.0) = 1.2;
uniform float gamma : hint_range(0.2, 1.0) = 0.4545;
uniform float focal : hint_range(0.5, 4.0) = 1.7;

// Линейные цвета (без source_color), как константы референса.
uniform vec3 col_air = vec3(0.50, 0.70, 0.95);
uniform vec3 col_zenith = vec3(0.05, 0.08, 0.30);
uniform vec3 col_halo = vec3(0.85, 0.92, 1.0);
uniform vec3 col_sea = vec3(0.01, 0.045, 0.08);
uniform vec3 col_sea_sss = vec3(0.05, 0.30, 0.32);
uniform vec3 col_foam = vec3(0.85, 0.90, 0.95);
uniform vec3 col_ice = vec3(0.62, 0.76, 0.86);
uniform vec3 col_snow = vec3(0.76, 0.83, 0.92);
uniform vec3 col_cloud = vec3(0.72, 0.79, 0.88);
uniform vec3 col_flake = vec3(0.95, 0.97, 1.0);
uniform vec3 col_ambient = vec3(0.22, 0.32, 0.50);

// Синхронизация с целевой планетой (задаётся LandingOverlay из LandingVisualIdentity):
uniform bool fixed_sun = false; // true — солнце задаётся sun_dir (сторона дня площадки), а не автовращением
uniform vec3 sun_dir = vec3(0.0, 0.25, -0.95); // направление НА солнце в локальном кадре поверхности (x вправо, y вверх, z назад)
uniform float water_amount : hint_range(0.0, 1.0) = 1.0; // 1 — океанический/ледяной мир, 0 — сухой/каменистый биом
uniform float cloud_amount : hint_range(0.0, 1.0) = 1.0; // плотность облачного слоя из палитры планеты
uniform vec3 emissive_color = vec3(0.0); // цвет свечения (лава/токсины/кристаллы)
uniform float emissive_amount : hint_range(0.0, 2.0) = 0.0;

const float PLANET_RADIUS = 300.0;
const float SURFACE_OFFSET = 0.8;   // средний рельеф над R=300 (RELIEF_H=1.5 в референсе)
const float ATMO_SCALE_HEIGHT = 6.0;
const float ALT_START = 2500.0;
const float ALT_END = 2.5;
const float LOOK_DOWN = 0.08;
const float ORBIT_SPEED = 0.008;
const float CLOUD_BOTTOM = 10.0;
const float CLOUD_TOP = 28.0;
const vec3 COL_SUN = vec3(1.8, 1.75, 1.65);

float hash21(vec2 p)
{
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

// 2D FBM с явным числом октав (1..4).
float descent_fbm2(vec2 p, int octaves)
{
    float value = 0.0;
    float amplitude = 0.5;
    for (int i = 0; i < 4; i++)
    {
        if (i >= octaves)
        {
            break;
        }

        value += amplitude * ds_noise1(p);
        p = (p * 2.03) + vec2(17.3, 5.1);
        amplitude *= 0.5;
    }

    return value * 1.0667;
}

// Замкнутое пересечение луча со сферой: x — ближнее, y — дальнее; x < 0 — промах.
vec2 descent_sphere(vec3 ro, vec3 rd, float radius)
{
    float b = dot(ro, rd);
    float c = dot(ro, ro) - (radius * radius);
    float h = (b * b) - c;
    if (h < 0.0)
    {
        return vec2(-1.0);
    }

    h = sqrt(h);
    return vec2(-b - h, -b + h);
}

// Звёздное поле: две решётки hash-«звёзд» в экранных координатах (без шума).
float descent_stars(vec2 uv)
{
    float stars = 0.0;
    for (int i = 0; i < 2; i++)
    {
        float fi = float(i);
        vec2 gp = (uv * (34.0 + (21.0 * fi))) + vec2(17.3 + (seed * 3.1), 9.1 + (fi * 31.7));
        vec2 id = floor(gp);
        vec2 fr = fract(gp) - 0.5;
        float h = hash21(id + (fi * 13.7));
        float present = step(0.984 - (0.008 * fi), h);
        float d = length(fr - ((vec2(hash21(id + 3.3), hash21(id + 7.9)) - 0.5) * 0.45));
        stars += present * smoothstep(0.07, 0.01, d) * (0.45 + (0.55 * fract(h * 91.7)));
    }

    return stars;
}

// Экранный фон: космос со звёздами на большой высоте, атмосферный градиент с гало солнца — в атмосфере.
vec3 descent_sky(vec2 uv, vec3 rd, vec3 sun, float alt)
{
    float atmo_vis = 1.0 - smoothstep(35.0, 280.0, alt);
    float day = smoothstep(-0.15, 0.35, sun.y);
    float sd = max(dot(rd, sun), 0.0);

    vec3 space_col = vec3(0.004, 0.007, 0.020) + (vec3(0.80, 0.88, 1.0) * descent_stars(uv) * (1.0 - 0.85 * atmo_vis));

    float elev = rd.y;
    vec3 atmo = mix(col_air, col_zenith, smoothstep(-0.05, 0.75, elev));
    atmo = (atmo * (0.35 + 0.65 * day)) + (col_halo * pow(sd, 12.0) * 0.8 * day);
    // У горизонта — светлая холодная дымка.
    atmo = mix(atmo, col_air * (0.45 + 0.55 * day), (1.0 - smoothstep(-0.02, 0.16, elev)) * 0.35);

    vec3 col = mix(space_col, atmo, atmo_vis);
    col += col_halo * pow(sd, 12.0) * 0.55 * day * (1.0 - atmo_vis);
    col += vec3(6.0, 5.4, 4.6) * smoothstep(0.9993, 0.9996, sd) * (1.0 - 0.80 * atmo_vis);
    return col;
}

// Снежинки/метель: hash-ячейки в экранных координатах, вытянутые по ветру (без объёмного raymarch).
vec3 descent_blizzard(vec3 col, vec2 uv, float anim_time, float amount)
{
    // Ветер: вытягиваем снежинки по диагонали (вправо-вниз), как штрихи метели.
    vec2 wind_uv = vec2(uv.x + (uv.y * 0.50), uv.y * 2.4);
    int layers = 1;
    if (quality >= 2)
    {
        layers = 2;
    }

    if (quality >= 3)
    {
        layers = 3;
    }

    float flakes = 0.0;
    for (int i = 0; i < 3; i++)
    {
        if (i >= layers)
        {
            break;
        }

        float fi = float(i);
        float scale = 4.6 + (3.4 * fi);
        vec2 fp = (wind_uv * scale) + vec2(anim_time * (3.0 - (0.5 * fi)), anim_time * (0.45 - (0.10 * fi)));
        fp += vec2(seed * 7.1 + (fi * 13.7), seed * 3.3 + (fi * 7.9));
        vec2 id = floor(fp);
        vec2 fr = fract(fp) - 0.5;
        float h = hash21(id + (fi * 17.0) + seed);
        float present = step(0.65, h);
        vec2 off = (vec2(hash21(id + 3.1), hash21(id + 7.7)) - 0.5) * 0.55;
        float d = length(fr - off);
        float size = 0.095 + (0.035 * fi);
        float fl = smoothstep(size, size * 0.25, d) * present * (0.55 + (0.45 * fract(h * 7.1)));
        flakes += fl * (1.0 - (0.16 * fi));
    }

    // Порывы ветра: одна fbm-выборка, как GUSTS в референсе; слабее и голубее, чтобы не «съедать» небо и горизонт.
    float gust_n = ds_noise1((uv * vec2(2.6, 2.2)) + vec2(anim_time * 0.28, anim_time * 0.09) + seed);
    float gust = (0.06 + (0.18 * smoothstep(0.46, 0.74, gust_n))) * amount;

    col = mix(col, col_flake * 1.12, clamp(flakes, 0.0, 1.0) * 0.92 * amount);
    col = mix(col, mix(col_flake * 0.85, col_air * 0.9, 0.35), gust);
    return col;
}

void fragment()
{
    vec2 res = max(resolution, vec2(1.0));
    // FRAGCOORD в canvas_item (Godot 4.7, Compatibility) приходит с началом координат вверху слева:
    // переворачиваем Y, чтобы верх экрана был положительным uv.y (небо), а низ — отрицательным (поверхность).
    vec2 uv = ((2.0 * FRAGCOORD.xy) - res) / res.y;
    uv.y = -uv.y;

    float anim_time = TIME * speed;
    float descent = progress;
    if (auto_animate)
    {
        float loop_len = max(auto_loop, auto_descent_time);
        float raw_t = mod(anim_time, loop_len);
        float u = clamp(raw_t / auto_descent_time, 0.0, 1.0);
        descent = 1.0 - pow(1.0 - u, 3.0);
    }

    descent = clamp(descent, 0.0, 1.0);
    float alt = exp(mix(log(ALT_START), log(ALT_END), descent));

    // Локальный кадр камеры (как в референсе): g — радиус планеты в точке входа, f — касательная
    // «вперёд»; камера доворачивается от -g (вниз, к планете) к горизонту f - LOOK_DOWN*g.
    vec3 up = vec3(0.0, 1.0, 0.0);
    vec3 fwd = vec3(0.0, 0.0, -1.0);
    vec3 side = cross(up, fwd);

    float pitch_blend = smoothstep(0.35, 0.85, descent);
    vec3 ww = normalize(mix(-up, normalize(fwd - (LOOK_DOWN * up)), pitch_blend));
    vec3 uu = normalize(cross(normalize(mix(fwd, up, pitch_blend)), ww));
    vec3 vv = cross(ww, uu);
    vec3 rd = normalize((uv.x * uu) + (uv.y * vv) + (focal * ww));
    vec3 ro = up * (PLANET_RADIUS + alt);

    // Солнце: в локальном кадре — впереди и примерно на 14.5° выше горизонта (как SUN_DIR из референса
    // при t=0: f*0.95 + g*0.25 + side*0.14), поэтому гало/блики видны на снижении. Медленный ORBIT_SPEED
    // вращает только азимут солнца (кадр камеры остаётся ортонормированным).
    float orbit_phase = ORBIT_SPEED * anim_time;
    vec3 sun_planar = (fwd * cos(orbit_phase)) + (side * sin(orbit_phase));
    vec3 sun = normalize((sun_planar * 0.95) + (up * 0.25) + (side * 0.14));
    if (fixed_sun)
    {
        // Локальный кадр поверхности: (+X вправо, +Y вверх, +Z назад) — тот же базис, что у
        // SurfaceAnchor/неба/света 3D-поверхности, поэтому сторона дня совпадает с 3D-сферой.
        sun = normalize(sun_dir);
    }

    float day_sky = smoothstep(-0.15, 0.35, sun.y);
    float atmo_vis = 1.0 - smoothstep(35.0, 280.0, alt);

    vec3 col;
    float hit_t = -1.0;
    float surface_radius = PLANET_RADIUS + SURFACE_OFFSET;
    vec2 hit = descent_sphere(ro, rd, surface_radius);
    if (hit.x > 0.0)
    {
        hit_t = hit.x;
    }

    if (hit_t > 0.0)
    {
        // --- Точка попадания в сферу и базовые величины ---
        vec3 p = ro + (rd * hit_t);
        vec3 n = normalize(p);
        float day = smoothstep(-0.15, 0.30, dot(n, sun));
        float dif = max(dot(n, sun), 0.0);
        float near_blend = smoothstep(45.0, 12.0, alt);
        float near_foam = smoothstep(90.0, 15.0, alt);
        vec3 seed_off = vec3(seed * 3.17, seed * 7.31, seed * 1.93);

        // --- Глобальный рисунок льда/океана (2–3 value-noise3) ---
        float n_large = ds_noise3((n * 5.0) + seed_off);
        float n_mid = ds_noise3((n * 12.0) + (seed_off * 1.7) + vec3(anim_time * 0.01, 0.0, 0.0));
        float n_fine = 0.5;
        if (quality >= 2)
        {
            n_fine = ds_noise3((n * 60.0) + (seed_off * 2.3));
        }

        float field_far = n_large + (0.30 * n_mid) + (0.12 * n_fine);

        // --- Ближний рисунок: перспективные 2D-координаты точки попадания (льдины/снег у поверхности) ---
        float field = field_far;
        float near_a = 0.5;
        float near_b = 0.5;
        float near_c = 0.5;
        if (near_blend > 0.01)
        {
            // Частоты подобраны так, чтобы на высоте 10–20 ед. были видны отдельные льдины/разводья,
            // а у земли (2.5 ед.) — снежно-ледяная фактура с тёмными трещинами.
            near_a = ds_noise1((p.xz * 0.12) + vec2(seed * 11.3 + (anim_time * 0.010), 0.0));
            near_b = ds_noise1((p.xz * 0.45) + vec2(seed * 5.7, anim_time * 0.013));
            if (quality >= 2)
            {
                near_c = ds_noise1((p.xz * 1.35) + vec2(seed * 2.1, seed * 4.3));
            }

            float field_near = near_a + (0.32 * near_b) + (0.14 * near_c);
            field = mix(field_far, field_near, near_blend);
        }

        // Для сухих/каменистых биомов (water_amount = 0) маски «льда/суши» шире, а океанические
        // эффекты (пена, блики, льдины) ослаблены; цвета при этом всегда из палитры планеты.
        float ice_mask = mix(smoothstep(0.50, 0.72, field), smoothstep(0.665, 0.745, field), water_amount);
        float floe_rim = smoothstep(0.635, 0.680, field) * (1.0 - smoothstep(0.680, 0.765, field));

        // --- Снег/лёд и трещины/торосы ---
        float crack_src = n_mid;
        if (near_blend > 0.5)
        {
            crack_src = ds_noise1((p.xz * 0.55) + (seed_off.xy * 1.3) + vec2(0.0, anim_time * 0.02));
        }

        float ridge = 1.0 - abs((2.0 * crack_src) - 1.0);
        float crack = smoothstep(0.68, 0.92, ridge) * ice_mask * (0.25 + (0.75 * near_blend));
        float snow_mix = mix(0.35 + (0.45 * n_large), 0.25 + (0.55 * near_b), near_blend);
        vec3 ice_col = mix(col_ice, col_snow, clamp(snow_mix, 0.0, 1.0));
        ice_col = mix(ice_col, col_foam, crack * 0.42);
        // Низкое солнце: добавляем мягкий «дневной» минимум, чтобы снег читался ярче океана.
        float ice_light = 0.35 + (0.65 * dif);
        ice_col *= (COL_SUN * ice_light * 0.66) + (col_ambient * (0.35 + (0.35 * day)));

        // --- Океан: волны, SSS, френель, блики, пена (всё — только вблизи, чтобы не алиасить) ---
        float wave = 0.0;
        float sea_detail = 0.5;
        if (near_foam > 0.001)
        {
            float ph1 = (dot(p.xz, vec2(0.62, 0.78)) * 1.15) + (anim_time * 1.6);
            float ph2 = (dot(p.xz, vec2(-0.35, 1.35)) * 1.70) + (anim_time * 2.1);
            wave = (0.60 * sin(ph1)) + (0.40 * sin(ph2));
            if (quality >= 2)
            {
                sea_detail = ds_noise1((p.xz * 0.9) + vec2(anim_time * 0.17, anim_time * 0.05) + (seed * 3.7));
            }
        }

        float near_wave = mix(0.5, 0.5 + (0.5 * wave), near_foam);
        float crest = near_wave * near_wave * near_wave;

        vec3 ocean = col_sea * ((col_ambient * (0.35 + (0.65 * day))) + (COL_SUN * dif * 0.22));
        ocean += col_sea_sss * crest * (0.30 + (0.70 * dif)) * day * near_foam;

        float cos_view = clamp(dot(-rd, n), 0.0, 1.0);
        float fres = 0.02 + (0.98 * pow(1.0 - cos_view, 5.0));
        ocean = mix(ocean, col_air * (0.35 + (0.65 * day)), fres * 0.62 * (0.25 + (0.75 * day)));

        vec3 ref_dir = reflect(rd, n);
        float spec = pow(max(dot(ref_dir, sun), 0.0), 120.0);
        ocean += COL_SUN * spec * 0.85 * near_foam * (0.3 + (0.7 * (1.0 - fres)));

        float foam = smoothstep(0.34, 0.56, (0.5 * (1.0 + wave)) + (0.28 * (sea_detail - 0.5)) + (0.12 * (near_b - 0.5))) * near_foam * water_amount;
        ocean = mix(ocean, col_foam * ((COL_SUN * (0.3 + 0.55 * dif)) + (col_ambient * (0.35 + (0.35 * day)))), foam * 0.85);

        vec3 base = mix(ocean, ice_col, ice_mask);
        base = mix(base, col_foam * ((COL_SUN * (0.3 + 0.6 * dif)) + (col_ambient * (0.35 + (0.35 * day)))), floe_rim * 0.35 * water_amount);
        // Собственное свечение биома (лава/токсины/кристаллы) в трещинах и на возвышенностях.
        base += emissive_color * emissive_amount * (0.18 + (0.82 * crack * ice_mask));

        // --- Облачный слой (упрощённый deck(): 1–2 value-noise3 + порог, без 32–64 шагов) ---
        float cloud_vis = smoothstep(5.0, 20.0, alt);
        if (cloud_vis > 0.01)
        {
            vec3 cp = (n * 2.6) + (seed_off * 0.9) + vec3(anim_time * 0.018, 0.0, anim_time * 0.011);
            float cn = ds_noise3(cp);
            if (quality >= 2)
            {
                // Две октавы с нормировкой: среднее ~0.5, поэтому порог даёт отдельные облачные пятна,
                // а не сплошную белёсую пелену поверх всей планеты.
                cn = (cn + (0.45 * ds_noise3((cp * 2.1) + vec3(5.2, 1.3, 8.7)))) * 0.69;
            }

            float cover = smoothstep(0.52, 0.65, cn + (0.10 * (n_large - 0.5)));
            float cloud_a = clamp(cover * cloud_vis * 0.62 * (0.35 + (1.25 * cloud_amount)), 0.0, 0.85);
            vec3 cloud_lit = col_cloud * (0.42 + (0.42 * dif) + (0.22 * day)) + (col_air * 0.10 * day);
            base = mix(base, cloud_lit, cloud_a);
        }

        // Дымка/туман у горизонта (как SEA_FOG референса, но слабее на большой высоте).
        float fog = (1.0 - exp(-0.006 * hit_t)) * (0.25 + (0.75 * (1.0 - smoothstep(60.0, 240.0, alt))));
        base = mix(base, col_air * (0.35 + (0.65 * day)), fog * 0.85);

        col = base;
    }
    else
    {
        col = descent_sky(uv, rd, sun, alt);

        // Холодный ореол вокруг диска планеты (лучи мимо сферы, но внутри расширенной атмосферы).
        float t_halo = descent_sphere(ro, rd, PLANET_RADIUS + 22.0).x;
        if (t_halo > 0.0)
        {
            float halo = 1.0 - smoothstep(PLANET_RADIUS + 4.0, PLANET_RADIUS + 22.0, length(ro + (rd * t_halo)));
            col += col_halo * col_air * 0.55 * (0.35 + (0.65 * day_sky)) * (0.45 + (0.55 * halo));
        }
    }

    // --- Метель/снежинки у поверхности (ниже ~10 единиц, как bz в референсе) ---
    float blizzard = 1.0 - smoothstep(7.0, 10.5, alt);
    if (blizzard > 0.001)
    {
        // Метель — только в светлое время суток площадки (на ночной стороне не светится сама по себе).
        float surface_day = smoothstep(-0.15, 0.35, sun.y);
        col = descent_blizzard(col, uv, anim_time, blizzard * (0.15 + (0.85 * surface_day)));
    }

    // Экспозиция и гамма как в референсе.
    col = 1.0 - exp(-col * exposure);
    col = pow(max(col, vec3(0.0)), vec3(gamma));
    COLOR = vec4(clamp(col, 0.0, 1.0), 1.0);
}
