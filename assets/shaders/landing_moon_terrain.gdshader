shader_type canvas_item;
render_mode blend_mix;

// Dark Space — полноэкранный процедурный «лунный/меркурианский» рельеф (облёт камеры над
// кратеристо-холмистой серой поверхностью; фон посадки/спуска, 2D-вставка, загрузочный экран).
// canvas_item; без текстур, без iChannel, без iMouse, без TAA.
//
// Источник: референс владельца проекта «Moon/Mercury-like surface» (Shadertoy raymarch flyover,
// monochrome), docs/ref-moon-terrain.glsl.txt. Перенесённые формулы:
//   EPS = 0.001; SPEED = 25;
//   hash(n)  = fract(sin(n) * 43758.5453123);
//   hash2(p) = fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453123);
//   noise(p) — value noise: 4 угла (c = vec2(0, 1): i + c.xx, c.yx, c.xy, c.yy),
//     интерполяция f = f*f*(3 - 2*f) (smoothstep), bilinear mix;
//   fbm(p) = 0.5*noise(p) + 0.25*noise(2p) + 0.125*noise(4p) + 0.0625*noise(8p);
//   dst(p) = p.y + 0.45*fbm(p.zx) + 2.55*noise(0.1*p.xz) + 0.83*noise(0.4*p.xz)
//                 + 3.33*noise(0.001*p.xz) + 3.59*noise(0.0005*(p.xz + 132.453));
//   nrm(p, d) = normalize(vec3(dst(p + EPS*ex), dst(p + EPS*ey), dst(p + EPS*ez)) - d);
//   rmarch(ro, rd): pos = ro; шаг t += d, пока d >= EPS; финальный сдвиг pos += d*rd;
//   камера: vel = SPEED*TIME; cu = vec3(2*noise(0.3t) - 1, 1, fbm(0.8t));
//     cp = vec3(0, 3.1 + noise(t)*3.1, vel);
//     ct = vec3(1.5*sin(t), -2 + cos(t) + fbm(cp.xz)*0.4, 13 + vel);
//     базис rx/ry/rz от cu/cp/ct, FOV = 60° по вертикали;
//   свет: col = 0.6 * dot(n, normalize(vec3(cp.x, cp.y + 0.5, cp.z) - p)) — монохромный серый;
//   пост: uv = fragCoord/res*2 - 1; col *= 1.75*smoothstep(length(uv)*0.35, 0.75, 0.4) (виньетка);
//     grain = hash((hash(uv.x) + uv.y) * TIME) * 0.15; col *= smoothstep(EPS, 3.5, TIME) (fade-in).
//
// Адаптация под Godot 4.7.2 Compatibility/ANGLE (RDP, PS1 640x480):
//   - шум остаётся на sin-хэшах референса, поэтому fbm 4 октавы = 16 хэшей, а dst() = fbm + 4 крупных
//     noise = 32 хэша; 1D-варианты noise1/fbm1 (для камеры: noise(t), noise(0.3t), fbm(0.8t)) —
//     value noise на скалярном hash(n);
//   - число шагов марша снижено с 64 до 16 / 24 / 32 для quality = 1 / 2 / 3 (steps_override > 0
//     задаёт ручное число, 1..64); EPS и шаг t += d — как в референсе;
//   - нормаль: 3 конечные разности (как в nrm) + один dst в точке попадания; мелкая деталь
//     рельефа уже содержится в 4-октавном fbm и его конечных разностях, отдельный bump не нужен;
//   - fast_detail = true заменяет в dst() fbm с 4 октав на 2 октавы (0.5*noise(p) + 0.25*noise(2p)):
//     dst() = 24 хэша вместо 32 (на 25% дешевле), крупные кратеры/волны (4 больших noise) сохраняются;
//   - пропуск лучей: d = dst(p) — не строгая оценка расстояния (амплитуды шума велики), поэтому при
//     малом числе шагов часть пологих/дальних лучей может не дойти до поверхности за 16–24 шага;
//   - чёрные полосы референса abs(uv.y) >= 0.7 (артефакт их кропа) НЕ переносятся: кадр рисуется на весь
//     экран (отклонение от референса; кому нужно — обрезают Control/SubViewport);
//   - fade-in по умолчанию выключен (fade_in_seconds = 0), чтобы первый кадр не был чёрным;
//     при fade_in_seconds = 3.5 поведение совпадает с smoothstep(EPS, 3.5, t) референса;
//   - seed сдвигает рельеф (трансляция координат xz в dst) и стартовую точку полёта по z;
//   - time_override >= 0 фиксирует время (детерминированные кадры/скриншоты), иначе t = TIME*speed.
//
// Бюджет хэшей на пиксель (1 dst = 32 хэша при fast_detail=false, 24 при true):
//   q1 (16 шагов): марш <= 16 dst + 4 dst (сдвиг+нормаль) = 20 dst = 640 хэшей (fast: 480);
//   q2 (24 шага):  <= 24 + 4 = 28 dst = 896 хэшей (fast: 672); при попадании шагов обычно меньше 24;
//   q3 (32 шага):  <= 32 + 4 = 36 dst = 1152 хэша (fast: 864);
//   камера: noise1(t) 2 + noise1(0.3t) 2 + fbm1(0.8t) 8 + fbm(cp.xz) 16 = 28 хэшей на пиксель.
//   Для RDP/ANGLE рекомендуется fast_detail = true и/или quality = 1, либо SubViewport 320x240
//   с растягиванием на экран; 640x480 при q2 без fast_detail — верхняя граница разумного.
//
// Использование: ColorRect на весь экран (CanvasLayer / Control) с ShaderMaterial; текстуры не нужны.
//   resolution — размер вьюпорта в пикселях (обновлять при изменении размера/SubViewport; от него
//     зависит соотношение сторон кадра);
//   quality 1..3 — 16/24/32 шага марша; steps_override — ручное число шагов (1..64, 0 = авто);
//   seed — сдвиг рельефа и точки старта; speed — множитель времени (0 — стоп-кадр);
//   fast_detail — fbm из 2 октав в dst (дешевле);
//   sun_color / surface_grey — цвет солнечного света и множитель серого (референс: 0.6);
//   exposure — экспозиция; grain_amount / use_grain — зерно/дизер (референс: 0.15);
//   vignette_strength — 1.0 = виньетка референса, 0.0 = без виньетки;
//   fade_in_seconds — 0 = без fade-in, >0 = плавное появление за N секунд.
// Цвета линейные (без source_color); на выходе экспозиция, виньетка, зерно и кламп в sRGB-выход COLOR.

uniform vec2 resolution = vec2(640.0, 480.0);
uniform float seed = 0.0;
uniform float speed = 1.0;
uniform int quality : hint_range(1, 3) = 2;
uniform int steps_override = 0; // 0 — авто (16/24/32); >0 — ручное число шагов (1..64)
uniform bool fast_detail = false; // true — fbm из 2 октав вместо 4 в dst()
uniform float time_override = -1.0; // >=0 — фиксированное время, -1 — TIME*speed

uniform vec3 sun_color = vec3(0.96, 0.98, 1.0); // холодный белый свет Солнца (монохромный)
uniform vec3 sky_top_color : source_color = vec3(0.0); // зенит неба планеты (0 — чёрный космос референса)
uniform vec3 sky_horizon_color : source_color = vec3(0.0); // горизонт неба планеты (0 — чёрный космос референса)
uniform float surface_grey : hint_range(0.0, 2.0) = 0.6; // множитель серого из референса
uniform float exposure : hint_range(0.2, 4.0) = 1.0;
uniform float grain_amount : hint_range(0.0, 0.5) = 0.15;
uniform bool use_grain = true;
uniform float vignette_strength : hint_range(0.0, 1.0) = 1.0;
uniform float fade_in_seconds : hint_range(0.0, 10.0) = 0.0;

const float EPS = 0.001;
const float SPEED = 25.0;
const float FOV_DEG = 60.0;
const float CAM_BASE_Y = 3.1;
const float CAM_BOB_Y = 3.1;
const float CAM_TARGET_AHEAD = 13.0;
const int MAX_STEPS = 64;

// Сдвиг рельефа от seed (детерминированный, без randf): трансляция координат xz в dst().
const vec2 SEED_SHIFT = vec2(41.7, 17.3);
const float SEED_START_Z = 97.0;

// ---------------------------------------------------------------------------------------------
// Хэши, шум и fbm (формулы референса)
// ---------------------------------------------------------------------------------------------

// hash(n) = fract(sin(n) * 43758.5453123)
float mh_hash(float n)
{
    return fract(sin(n) * 43758.5453123);
}

// hash2(p) = fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453123)
float mh_hash2(vec2 p)
{
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453123);
}

// value noise референса: 4 угла (c = (0,1): c.xx=(0,0), c.yx=(1,0), c.xy=(0,1), c.yy=(1,1)),
// smoothstep-интерполяция f = f*f*(3 - 2*f), билинейный mix.
float mh_noise(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - (2.0 * f));
    const vec2 c = vec2(0.0, 1.0);
    float a = mh_hash2(i + c.xx);
    float b = mh_hash2(i + c.yx);
    float cc = mh_hash2(i + c.xy);
    float d = mh_hash2(i + c.yy);
    return mix(mix(a, b, f.x), mix(cc, d, f.x), f.y);
}

// 1D value noise на скалярном hash(n): используется камерой (noise(t), noise(0.3t), fbm(0.8t)).
float mh_noise1(float x)
{
    float i = floor(x);
    float f = fract(x);
    f = f * f * (3.0 - (2.0 * f));
    return mix(mh_hash(i), mh_hash(i + 1.0), f);
}

// fbm(p) = 0.5*noise(p) + 0.25*noise(2p) + 0.125*noise(4p) + 0.0625*noise(8p); octaves = 4 или 2.
float mh_fbm(vec2 p, int octaves)
{
    float v = 0.0;
    float amp = 0.5;
    for (int i = 0; i < 4; i++)
    {
        if (i >= octaves)
        {
            break;
        }

        v += amp * mh_noise(p);
        p *= 2.0;
        amp *= 0.5;
    }

    return v;
}

// 1D fbm для вектора взгляда камеры (cu.z = fbm(0.8t)).
float mh_fbm1(float x)
{
    return (0.5 * mh_noise1(x))
            + (0.25 * mh_noise1(x * 2.0))
            + (0.125 * mh_noise1(x * 4.0))
            + (0.0625 * mh_noise1(x * 8.0));
}

// ---------------------------------------------------------------------------------------------
// Карта рельефа
// ---------------------------------------------------------------------------------------------

// dst(p) = p.y + 0.45*fbm(p.zx) + 2.55*noise(0.1*p.xz) + 0.83*noise(0.4*p.xz)
//              + 3.33*noise(0.001*p.xz) + 3.59*noise(0.0005*(p.xz + 132.453)).
// seed_shift транслирует рельеф по xz (при seed = 0 смещение нулевое).
float mh_dst(vec3 p, vec2 seed_shift, int octaves)
{
    vec2 q = p.xz + seed_shift;
    float h = (0.45 * mh_fbm(q.yx, octaves))
            + (2.55 * mh_noise(0.1 * q))
            + (0.83 * mh_noise(0.4 * q))
            + (3.33 * mh_noise(0.001 * q))
            + (3.59 * mh_noise(0.0005 * (q + 132.453)));
    return p.y + h;
}

// Нормаль референса: normalize(vec3(dst(p+EPS*ex), dst(p+EPS*ey), dst(p+EPS*ez)) - d).
vec3 mh_normal(vec3 p, float d, vec2 seed_shift, int octaves)
{
    vec3 sn = vec3(
        mh_dst(p + vec3(EPS, 0.0, 0.0), seed_shift, octaves) - d,
        mh_dst(p + vec3(0.0, EPS, 0.0), seed_shift, octaves) - d,
        mh_dst(p + vec3(0.0, 0.0, EPS), seed_shift, octaves) - d);
    return normalize(sn);
}

// ---------------------------------------------------------------------------------------------
// Основной проход
// ---------------------------------------------------------------------------------------------

void fragment()
{
    vec2 res = max(resolution, vec2(1.0));
    // uv как в референсе: fragCoord/res*2 - 1, +Y вверх (в canvas_item FRAGCOORD идёт сверху вниз,
    // поэтому UV переворачиваем по Y). Виньетка референса считается по некорректированному uv.
    vec2 uv = (UV * 2.0) - 1.0;
    uv.y = -uv.y;
    float aspect = res.x / res.y;
    vec2 uvn = uv * vec2(aspect, 1.0);

    float t = (time_override >= 0.0) ? time_override : (TIME * speed);

    // --- Камера референса ---
    // vel = SPEED*TIME; cu = vec3(2*noise(0.3t) - 1, 1, fbm(0.8t));
    // cp = vec3(0, 3.1 + noise(t)*3.1, vel);
    // ct = vec3(1.5*sin(t), -2 + cos(t) + fbm(cp.xz)*0.4, 13 + vel).
    float vel = (SPEED * t) + (seed * SEED_START_Z);
    vec3 cu = vec3((2.0 * mh_noise1(0.3 * t)) - 1.0, 1.0, mh_fbm1(0.8 * t));
    vec3 cp = vec3(0.0, CAM_BASE_Y + (mh_noise1(t) * CAM_BOB_Y), vel);
    vec3 ct = vec3(
        1.5 * sin(t),
        -2.0 + cos(t) + (mh_fbm(cp.xz, 4) * 0.4),
        CAM_TARGET_AHEAD + vel);

    vec3 rz = normalize(ct - cp);
    vec3 rx = normalize(cross(cu, rz));
    vec3 ry = normalize(cross(rz, rx));

    // FOV = 60° по вертикали: focal = 1 / tan(30°); rd = normalize(uvn.x*rx + uvn.y*ry + focal*rz).
    float focal = 1.0 / tan(radians(FOV_DEG) * 0.5);
    vec3 rd = normalize((uvn.x * rx) + (uvn.y * ry) + (focal * rz));

    vec2 seed_shift = vec2(seed * SEED_SHIFT.x, seed * SEED_SHIFT.y);
    int octaves = fast_detail ? 2 : 4;

    // --- Число шагов марша ---
    int steps = (quality <= 1) ? 16 : ((quality == 2) ? 24 : 32);
    if (steps_override > 0)
    {
        steps = clamp(steps_override, 1, MAX_STEPS);
    }

    // --- Реймарч рельефа (как rmarch референса: t += d, пока d >= EPS) ---
    vec3 ro = cp;
    vec3 p = ro;
    float d = 1.0;
    float t_march = 0.0;
    bool hit = false;
    for (int i = 0; i < MAX_STEPS; i++)
    {
        if (i >= steps)
        {
            break;
        }

        p = ro + (rd * t_march);
        d = mh_dst(p, seed_shift, octaves);
        if (d < EPS)
        {
            hit = true;
            break;
        }

        t_march += d;
    }

    vec3 col = vec3(0.0);
    if (hit)
    {
        // Финальный сдвиг pos += d*rd (как в референсе) и нормаль в точке попадания.
        p = ro + (rd * (t_march + d));
        float dh = mh_dst(p, seed_shift, octaves);
        vec3 sn = mh_normal(p, dh, seed_shift, octaves);

        // Монохромный свет референса: col = 0.6 * dot(n, normalize(cp + (0, 0.5, 0) - p)).
        vec3 ldir = normalize(cp + vec3(0.0, 0.5, 0.0) - p);
        float dif = max(dot(sn, ldir), 0.0);
        col = sun_color * (surface_grey * dif);
    }
    else
    {
        // Небо планеты: для ледяного мира — градиент его палитры; при нулевых цветах — чёрный космос.
        float sky_t = smoothstep(-0.15, 0.65, uv.y);
        col = mix(sky_horizon_color, sky_top_color, sky_t);
    }

    // --- Пост референса ---
    col *= exposure;

    // Виньетка: col *= 1.75 * smoothstep(length(uv)*0.35, 0.75, 0.4); strength = 1 — как в референсе.
    float vig = 1.75 * smoothstep(length(uv) * 0.35, 0.75, 0.4);
    col *= mix(1.0, vig, vignette_strength);

    // Зерно/дизер: hash((hash(uv.x) + uv.y) * t) * grain_amount (в референсе — 0.15 от TIME).
    if (use_grain && (grain_amount > 0.0))
    {
        float g = mh_hash((mh_hash(uv.x) + uv.y) * t) * grain_amount;
        col += vec3(g);
    }

    // Fade-in референса (smoothstep(EPS, 3.5, t)); по умолчанию выключен (fade_in_seconds = 0).
    if (fade_in_seconds > 0.0)
    {
        col *= smoothstep(EPS, fade_in_seconds, t);
    }

    COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), 1.0);
}
