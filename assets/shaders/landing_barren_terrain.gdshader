shader_type canvas_item;
render_mode blend_mix;

// Dark Space — полноэкранный процедурный «бесплодный»/пустынный ландшафт для фона посадки,
// загрузочного экрана или 2D-вставки (canvas_item; без текстур, без iChannel, без TAA/iMouse).
//
// Источник идеи: референс владельца проекта «Improved Barren planet surface / alien desert terrain»
// (docs/ref-barren-terrain.glsl.txt): raymarch холмистого рельефа (ITR=90, FAR=400),
// terrain(p) — 5-октавный value-noise FBM с поворотом m2=(0.8,0.6,-0.6,0.8), амплитудой z*=-0.4,
// zscl*=0.8, zz от 5, d=pow(abs(n.yz),zz), d-=smoothstep(-0.5,1.5,n.yz),
// rz += z*n.x/(dot(d,d)+0.85) и финальным rz /= smoothstep(1.5,-0.5,rz)+0.75;
// map(p)=p.y - terrain(p.zx*0.07)*2.7 - 1; нормаль — 4 конечные разности; bump — 3-октавный
// градиентный шум; кривизна — 4 пробы; тёплый свет/тень/контровой свет, туман, горизонт-рассеяние,
// звёздное поле, виньетка и гамма-пост.
//
// Адаптация под Godot 4.7.2 Compatibility (RDP/ANGLE), 640×480:
//   - iChannel0 (256×256 value-noise) заменён процедурным value-noise с аналитическими производными
//     (bt_noised, квинтическая интерполяция) — 4 хэша на выборку, без сэмплеров;
//   - iChannel1 (TAA rollback) не используется: нет истории кадра, нет iMouse, звёзды — hash-сетка;
//   - ITR снижен с 90 до 24 / 40 / 64 для quality = 1 / 2 / 3 (можно переопределить iterations_override);
//     шаг марша max(t*0.02, 1.0) как в референсе; луч, ушедший выше рельефа (rd.y >= 0), выходит после
//     первой пробы, поэтому небо почти ничего не стоит;
//   - bump (3 октавы bt_noised) и curvature (4 вызова terrain) можно отключить: use_bump=false /
//     use_curvature=false; terrain_octaves = 4/5 (по умолчанию 5);
//   - бюджет: quality=2 с bump+curvature ≈ 40 шагов + 4 нормали + 4 кривизны + 3 bump = 51 вызов
//     terrain/noised (≈ 51×5 bt_noised для terrain-вызовов, ~1020 хэшей на нижний пиксель; небо ~1 вызов);
//     quality=1 ≈ 35, quality=3 ≈ 75; при use_bump=false/use_curvature=false — 44–47 (q2).
//     Для RDP рекомендуется quality=1..2, 640×480 или SubViewport 320×240.
//   - параметр camera time: time_override >= 0 задаёт время вручную (для детерминированных кадров),
//     иначе t = TIME * speed.

uniform vec2 resolution = vec2(640.0, 480.0);
uniform float seed = 0.0;
uniform float speed = 1.0;
uniform int quality : hint_range(1, 3) = 2;
uniform int iterations_override = 0; // 0 — авто (24/40/64); >0 — ручное число шагов (8..128)
uniform int terrain_octaves : hint_range(3, 5) = 5;
uniform bool use_bump = true;
uniform bool use_curvature = true;
uniform float time_override = -1.0; // >=0 — фиксированное время (кадры/отладка), -1 — TIME*speed

uniform vec3 light_dir = vec3(-0.523, 0.41, -0.747);
uniform vec3 rock_color = vec3(0.25, 0.25, 0.30);
uniform vec3 curvature_color = vec3(0.25, 0.60, 0.50);
uniform vec3 ambient_color = vec3(0.10, 0.11, 0.12);
uniform vec3 backlight_color = vec3(0.15, 0.05, 0.04);
uniform vec3 sun_color = vec3(2.07, 0.92, 0.575);      // 2.3 * (0.9, 0.4, 0.25)
uniform vec3 fog_color_a = vec3(0.60, 0.24, 0.18);     // (0.5, 0.2, 0.15) * 1.2 — тень/предгорья
uniform vec3 fog_color_b = vec3(1.43, 0.78, 0.585);    // (1.1, 0.6, 0.45) * 1.3 — свет/солнце
uniform vec3 space_color = vec3(0.010, 0.013, 0.028);
uniform vec3 star_color = vec3(0.85, 0.90, 1.0);
uniform float fog_density : hint_range(0.0, 2.0) = 0.30;
uniform float bump_strength : hint_range(0.0, 0.5) = 0.075;
uniform float exposure : hint_range(0.2, 4.0) = 1.0;

const float FAR = 400.0;
const float TERRAIN_FREQ = 0.07;
const float TERRAIN_HEIGHT = 2.7;
const float TERRAIN_BASE = 1.0;
const float TERRAIN_CEIL = 5.8; // верхняя оценка поверхности: 1 + 2.7*~1.8

const mat2 M2 = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8));

float bt_hash12(vec2 p)
{
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

float bt_hash21(vec2 p)
{
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

float bt_sstep(float a, float b, float x)
{
    float t = clamp((x - a) / (b - a), 0.0, 1.0);
    return t * t * (3.0 - 2.0 * t);
}

// Value-noise с аналитическими производными (как noised() в референсе):
// x — значение, yz — частные производные по x и y. Квинтическая интерполяция.
vec3 bt_noised(vec2 x)
{
    vec2 i = floor(x);
    vec2 f = fract(x);
    vec2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    vec2 du = 30.0 * f * f * (f * (f - 2.0) + 1.0);

    float a = bt_hash12(i);
    float b = bt_hash12(i + vec2(1.0, 0.0));
    float c = bt_hash12(i + vec2(0.0, 1.0));
    float d = bt_hash12(i + vec2(1.0, 1.0));

    float k1 = b - a;
    float k2 = c - a;
    float k4 = a - b - c + d;
    float value = a + (k1 * u.x) + (k2 * u.y) + (k4 * u.x * u.y);
    vec2 deriv = du * vec2(k1 + (k4 * u.y), k2 + (k4 * u.x));
    return vec3(value, deriv);
}

// 5-октавный FBM референса: поворот m2, эрозионная форма через производные (d), чередование знака амплитуды.
float bt_terrain(vec2 p)
{
    vec2 seed_offset = vec2(seed * 13.7, seed * 7.3);
    vec2 q = (M2 * p * 2.95) + seed_offset;
    float rz = 0.0;
    float z = 1.0;
    float zscl = 1.0;
    float zz = 5.0;

    for (int i = 0; i < 5; i++)
    {
        if (i >= terrain_octaves)
        {
            break;
        }

        vec3 n = bt_noised(q);
        vec2 d = pow(abs(n.yz) + 1e-4, vec2(zz));
        d -= vec2(bt_sstep(-0.5, 1.5, n.y), bt_sstep(-0.5, 1.5, n.z));
        rz += z * n.x / (dot(d, d) + 0.85);

        q = (M2 * q * 2.03) + (vec2(13.7, 7.1) * zscl);
        z *= -0.4;
        zscl *= 0.8;
        zz = max(zz - 1.0, 1.0);
    }

    rz /= bt_sstep(1.5, -0.5, rz) + 0.75;
    return rz;
}

// Карта высоты сцены: y - terrain(xz * 0.07) * 2.7 - 1.
float bt_map(vec3 p)
{
    return p.y - (bt_terrain(p.zx * TERRAIN_FREQ) * TERRAIN_HEIGHT) - TERRAIN_BASE;
}

// Нормаль по 4 конечным разностям (тетраэдральная схема).
vec3 bt_normal(vec3 p, float e)
{
    const vec2 k = vec2(1.0, -1.0);
    return normalize(
        (k.xyy * bt_map(p + (k.xyy * e))) +
        (k.yyx * bt_map(p + (k.yyx * e))) +
        (k.yxy * bt_map(p + (k.yxy * e))) +
        (k.xxx * bt_map(p + (k.xxx * e))));
}

// Bump: градиент 3-октавного FBM по p.zx*3 (bt_noised сразу даёт производные).
vec2 bt_bump_grad(vec2 p)
{
    vec2 q = (p * 3.0) + vec2(seed * 5.1, seed * 2.7);
    vec2 g = vec2(0.0);
    float amp = 1.0;
    for (int i = 0; i < 3; i++)
    {
        vec3 n = bt_noised(q);
        g += amp * n.yz;
        q = (M2 * q * 2.07) + vec2(7.3, 2.9);
        amp *= 0.5;
    }

    return g;
}

// Кривизна: 4 пробы terrain вокруг точки (положительная — выпуклость/гребень).
float bt_curvature(vec2 world_xz, float e)
{
    vec2 q = world_xz * TERRAIN_FREQ;
    float e2 = e * TERRAIN_FREQ;
    float c = bt_terrain(q + vec2(e2, 0.0))
            + bt_terrain(q - vec2(e2, 0.0))
            + bt_terrain(q + vec2(0.0, e2))
            + bt_terrain(q - vec2(0.0, e2))
            - 4.0 * bt_terrain(q);
    return c;
}

// Процедурное звёздное поле по направлению луча (2 слоя hash-звёзд; без текстур).
float bt_stars(vec2 sky_uv)
{
    float s = 0.0;
    for (int i = 0; i < 2; i++)
    {
        float fi = float(i);
        vec2 gp = (sky_uv * (26.0 + (18.0 * fi))) + vec2(11.3 + (seed * 3.7), 7.9 + (fi * 19.1));
        vec2 id = floor(gp);
        vec2 fr = fract(gp) - 0.5;
        float h = bt_hash21(id + (fi * 9.7) + seed);
        float present = step(0.982 - (0.008 * fi), h);
        vec2 off = (vec2(bt_hash21(id + 3.3), bt_hash21(id + 7.9)) - 0.5) * 0.5;
        float d = length(fr - off);
        s += present * bt_sstep(0.07, 0.01, d) * (0.45 + (0.55 * fract(h * 91.7)));
    }

    return s;
}

// Небо + горизонт-рассеяние: тёмный космос со звёздами сверху, тёплый градиент/гало у горизонта.
vec3 bt_sky(vec3 rd, vec3 lgt, vec2 screen_uv)
{
    float sd = clamp((dot(lgt, rd) * 0.5) + 0.5, 0.0, 1.0);
    float elev = rd.y;

    vec3 col = mix(vec3(0.055, 0.034, 0.040), space_color, bt_sstep(-0.03, 0.32, elev));

    // Звёзды только выше горизонта и тем заметнее, чем выше луч.
    vec2 sky_uv = vec2(atan(rd.x, -rd.z) * 1.25, elev * 2.1);
    float star_vis = bt_sstep(0.015, 0.28, elev);
    col += star_color * bt_stars(sky_uv) * star_vis * 0.9;

    // Горизонт-рассеяние: узкий яркий пояс у солнца + широкое тёплое свечение.
    float hori = clamp(exp(-abs(elev) * 4.5) * (0.42 + 0.58 * sd), 0.0, 1.0);
    col += pow(hori, 200.0) * vec3(1.0, 0.7, 0.5) * 3.0;
    col += pow(hori, 25.0) * vec3(1.0, 0.5, 0.25) * 0.3;
    col += pow(hori, 7.0) * vec3(1.0, 0.4, 0.25) * 0.8;

    // Солнечный диск/блик (небольшой, чтобы не перекрывать рассеяние).
    float sun_glow = max(dot(rd, lgt), 0.0);
    col += vec3(1.0, 0.72, 0.45) * pow(sun_glow, 350.0) * 2.2;
    col += vec3(1.0, 0.5, 0.28) * pow(sun_glow, 18.0) * 0.10;
    return col;
}

void fragment()
{
    vec2 res = max(resolution, vec2(1.0));
    // FRAGCOORD в canvas_item (Godot 4.7 Compatibility) идёт сверху вниз; Y переворачиваем,
    // чтобы верх кадра был положительным uv.y (небо), низ — отрицательным (рельеф).
    vec2 uv = ((2.0 * FRAGCOORD.xy) - res) / res.y;
    uv.y = -uv.y;

    float t = (time_override >= 0.0) ? time_override : (TIME * speed);

    // Камера референса: x=650, y=10+sin(t*0.2)*0.25, z=-t; медленный панорамный доворот.
    vec3 ro = vec3(650.0, 10.0 + (sin(t * 0.2) * 0.25), -t);
    float yaw = -0.10 + (0.22 * sin(t * 0.075));
    float pitch = -0.045 + (0.012 * sin(t * 0.13));
    vec3 fwd = vec3(sin(yaw) * cos(pitch), sin(pitch), -cos(yaw) * cos(pitch));
    vec3 right = normalize(cross(fwd, vec3(0.0, 1.0, 0.0)));
    vec3 up = cross(right, fwd);
    const float FOCAL = 1.45;
    vec3 rd = normalize((right * uv.x) + (up * uv.y) + (fwd * FOCAL));

    vec3 lgt = light_dir;
    float lgt_len = length(lgt);
    lgt = lgt_len > 1e-5 ? (lgt / lgt_len) : normalize(vec3(-0.523, 0.41, -0.747));

    int iters = (quality <= 1) ? 24 : ((quality == 2) ? 40 : 64);
    if (iterations_override > 0)
    {
        iters = clamp(iterations_override, 8, 128);
    }

    // --- Марш рельефа ---
    float t_hit = -1.0;
    float t_march = 0.0;
    for (int i = 0; i < 128; i++)
    {
        if (i >= iters)
        {
            break;
        }

        vec3 p = ro + (rd * t_march);
        float h = bt_map(p);
        if (h < 0.012)
        {
            t_hit = t_march;
            break;
        }

        // Луч вышел выше потолка рельефа и идёт вверх/горизонтально — дальше попаданий не будет.
        if (p.y > TERRAIN_CEIL && rd.y >= -0.005)
        {
            break;
        }

        t_march += max(t_march * 0.02, 1.0);
        if (t_march > FAR)
        {
            break;
        }
    }

    vec3 col;
    if (t_hit > 0.0)
    {
        vec3 p = ro + (rd * t_hit);

        // Нормаль (4 tap) + опциональный bump (3 октавы bt_noised по p.zx*3).
        vec3 n = bt_normal(p, 0.22);
        if (use_bump)
        {
            vec2 bg = bt_bump_grad(p.xz);
            n = normalize(n + vec3(-bg.x, 0.0, -bg.y) * bump_strength);
        }

        // Кривизна (4 пробы terrain): выпуклости — бирюзовые/медные блики, впадины — тень.
        float curv = 0.0;
        if (use_curvature)
        {
            curv = bt_curvature(p.xz, 0.65);
        }

        float curv_hi = bt_sstep(0.015, 0.16, curv);
        float curv_lo = bt_sstep(0.015, 0.16, -curv);

        // --- BRDF референса ---
        float dif = max(dot(n, lgt), 0.0);
        float bac = max(dot(n, -lgt), 0.0);

        vec3 albedo = mix(rock_color, curvature_color, curv_hi * 0.85);
        albedo *= mix(1.0, 0.62, curv_lo * 0.75);
        // Тёплый контровой свет по кромке (низкое солнце).
        float rim = pow(1.0 - clamp(dot(n, -rd), 0.0, 1.0), 3.0);
        vec3 light = ambient_color + (sun_color * dif) + (backlight_color * (0.6 * bac + 1.1 * rim));
        col = albedo * light;

        // Тёплый туман/дымка (формула референса + усиление, чтобы читался в 640×480).
        float ry = rd.y;
        if (abs(ry) < 1e-3)
        {
            ry = (ry >= 0.0) ? 1e-3 : -1e-3;
        }

        float den = fog_density * exp(-ro.y) * (1.0 - exp(-t_hit * ry)) / ry;
        float fog_amt = 1.0 - exp(-den * 6.0);
        float sdt = clamp(t_hit / FAR, 0.0, 1.0);
        float mx = clamp(0.5 + (0.5 * rd.y), 0.0, 1.0);
        vec3 fog_col = mix(fog_color_a, fog_color_b, clamp((sdt * sdt) + (mx * 0.5), 0.0, 1.0));
        col = mix(col, fog_col, clamp(fog_amt, 0.0, 1.0));
    }
    else
    {
        col = bt_sky(rd, lgt, uv);

        // Промах ниже горизонта (дальше предела шагов/тумана): тёплая дымка, а не звёзды под ногами.
        if (rd.y < 0.0)
        {
            float haze = bt_sstep(0.0, -0.18, rd.y);
            vec3 haze_col = mix(fog_color_a, fog_color_b, 0.55 + (0.35 * max(dot(lgt, rd), 0.0)));
            col = mix(col, haze_col, haze);
        }
    }

    // --- Пост референса: экспозиция, тёплый сдвиг, мягкий smoothstep, гамма, виньетка ---
    col = 1.0 - exp(-max(col, vec3(0.0)) * exposure);
    col = pow(max(col, vec3(0.0)), vec3(0.93, 1.0, 1.0));
    col = mix(col, smoothstep(vec3(0.0), vec3(1.0), col), 0.2);
    col = pow(max(col, vec3(0.0)), vec3(1.0 / 2.2));

    vec2 q = FRAGCOORD.xy / res;
    float vig = pow(max(16.0 * q.x * q.y * (1.0 - q.x) * (1.0 - q.y), 0.0), 0.1) * 0.9 + 0.1;
    col *= vig;

    COLOR = vec4(clamp(col, 0.0, 1.0), 1.0);
}
