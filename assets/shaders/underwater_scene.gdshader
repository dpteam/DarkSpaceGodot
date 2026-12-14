shader_type canvas_item;
render_mode blend_mix;

// ============================================================================
// Dark Space — процедурная подводная сцена (полноэкранный canvas_item).
//
// ИСТОЧНИК: референс владельца проекта «underwater scene» (Shadertoy-стиль,
// docs/ref-underwater.glsl.txt): каустика воды, световые столбы (god rays),
// пузырьки-«specks», реймарч подводного рельефа с fBm, туман и гамма 0.46.
// Оригинал использует три текстуры iChannel0/1/2 (шум, диффузный цвет дна,
// мерцание пузырьков) — здесь ВСЕ они заменены процедурникой, сэмплеров и
// текстур в шейдере нет вообще:
//   - iChannel0 (шум для fBm/нормалей) → 2D value-noise uw_noise() на хэшах
//     без тригонометрии (тот же хэш, что ds_hash12 из common.gdshaderinc);
//   - iChannel1 (диффузный цвет дна) → палитра terrain_dark_color..terrain_color
//     по шуму silt/grain и высоте рельефа;
//   - iChannel2 (мерцание пузырьков) → uw_noise() от времени.
//
// ЧТО СОХРАНЕНО ИЗ РЕФЕРЕНСА:
//   - caustic() — 5 итераций 1:1 по формулам референса (TAU, p=mod(uv*TAU,TAU)-250,
//     time=TIME*.5+23, i=p+vec2(cos(t-i.x)+sin(t+i.y), sin(t-i.y)+cos(t+i.x)),
//     c += 1/length(vec2(p.x/(sin(i.x+t)/inten), p.y/(cos(i.y+t)/inten))), c/=5,
//     c=1.17-pow(c,1.4), color=pow(abs(c),8), clamp(color+vec3(0,.35,.5)),
//     mix(color, 1, 0.3)); используется для диффузного света дна и бликов поверхности;
//   - causticX() — скалярный 1D-вариант (MAX_ITER/2 = 2 итерации, c=1.17-pow(c,power);
//     1D-член восстановлен по сводке референса, см. uw_caustic_x) и GodRays() с весами
//     0.05/0.2/0.4/0.1, степенями 10/9/4 и формулами от uv;
//   - рельеф: height = p.y - fBm(p.xz); шаг реймарча t += 0.5*d, tmin 0.1, tmax 20,
//     остановка d < 0.001*t; нормаль — конечные разности fBm с eps 0.025 + детальная
//     нормаль от шума в pos*8;
//   - свет дна: sun = clamp(dot(sunDir, nor), 0, 1), sky = 0.5+0.5*nor.y,
//     diffuse *= caustic(...), lightColor = sun*sunLightColor + 0.7*sky*skyLightColor,
//     fog = mix(color, horizon, 1-exp(-0.3*t));
//   - камера: eye=(0,1.25,1.5) с облётом вокруг Y, взгляд на (0.5,1,0);
//   - финал: pow(color, 0.46) (плюс экспозиция до неё).
//
// ЧТО АДАПТИРОВАНО:
//   - iTime → (TIME + time_offset) * speed; iResolution → resolution (аспект);
//     iMouse в референсе не участвует — камера сама медленно дрейфует: облёт
//     вокруг Y (как TIME*.01 в референсе), вертикальный «боб», боковое покачивание,
//     лёгкий крен и плавное смещение точки взгляда; seed детерминированно меняет
//     фазу камеры, каустик и рельеф;
//   - fBm: 4 октавы value-noise (на quality=1 — 3), аргумент p/scale + крупный
//     сдвиг от seed; высота = 0.15 + 0.70*fBm (диапазон [0.15, 0.85], среднее 0.5);
//   - шаги реймарча снижены со 110 до 20/32/48 (quality 1/2/3); луч, уходящий
//     вверх (rd.y > 0), рельеф не марширует — сразу ветка воды/поверхности;
//     если луч вниз не сошёлся за steps шагов, он всё равно считается дном в точке
//     остановки march.x: туман 1-exp(-0.3*t) сам уводит цвет в horizon, поэтому
//     «дыр» (ярких пятен воды) в рельефе не возникает;
//   - каустика на дне: аргумент референса *1.1 домножен на UW_CAUSTIC_WORLD_SCALE=2.6
//     (при нашем масштабе дна сетка иначе была бы в 1–2 клетки на весь экран);
//     на quality=3 добавляется второй слой caustic() в другом масштабе;
//   - вода/поверхность: градиент horizon → sky_color и маска caustic()-бликов
//     строятся по upn = rd.y / 0.22 (0 у линии горизонта, 1 у верхнего края кадра),
//     а не по uv.y — поэтому у горизонта вода бесшовно совпадает с туманом дна;
//     caustic()-слои идут в экранных UV (масштабы 1.25/2.0 и 1.5/0.9 тайла), GodRays
//     гаснет у горизонта (ray_fade); GodRays (3 вызова causticX) — только в ветке воды;
//   - пузырьки: 5 ячеек (4 на quality=1) поднимаются вверх с покачиванием,
//     кольцо + блик, мерцание процедурное; цвет bubble_color = (0.2, 0.7, 1.0);
//   - качество (quality):
//       1: 20 шагов, 3 октавы fBm, 1 caustic() на ветку + дешёвый синусный блик
//          поверхности, 4 пузырька;
//       2: 32 шага, 4 октавы, 1 caustic() на дне / 2 на поверхности, 5 пузырьков;
//       3: 48 шагов, 4 октавы, 2 caustic() на дне (второй слой в другом масштабе) /
//          2 на поверхности, 5 пузырьков.
//     caustic_strength = 0 отключает caustic() в ветке дна (экономия 30 sin/cos).
//
// ПРОИЗВОДИТЕЛЬНОСТЬ (Compatibility/ANGLE, RDP): caustic() — это 5 итераций ×
// 6 sin/cos ≈ 30 тригонометрических операций на вызов; causticX — 2 итерации ×
// 3 sin/cos ≈ 6 на вызов (3 вызова в GodRays ≈ 20 sin/cos вместе с sin/cos
// аргументов). На пиксель при quality=2:
//   - ветка дна: до 32 шагов × 4 октавы value-noise (4 хэша на выборку) + 3 fBm
//     нормали (12 value-noise) + 4 value-noise детали/палитры ≈ 100–4600 хэшей
//     (типично ~2000–3000, без тригонометрии) + 1 caustic() (30 sin/cos) + камера,
//     крен и 5 пузырьков (~20 sin/cos); GodRays в ветке дна не считается;
//   - ветка воды: реймарч пропущен; 2 caustic() (60 sin/cos) + GodRays (~20 sin/cos) +
//     камера, крен и 5 пузырьков (~20 sin/cos).
// Итого тригонометрии на пиксель: дно ≈ 50 sin/cos, вода ≈ 100 (quality=1: ≈ 48 / 75;
// quality=3: ≈ 80 / 100). Цель 25–35 sin/cos при обязательных 5-итерационной caustic()
// (30) и трёх causticX в GodRays (20) недостижима, поэтому для RDP рекомендуется
// quality=1 (или caustic_strength=0) и SubViewport 320×240 (в 4 раза меньше
// пикселей) с апскейлом. Ориентир по замеру (ANGLE/D3D11, RTX 2060 SUPER,
// movie-writer, 200 кадров, 1280×960): quality 1/2/3 ≈ 30/26/24 fps (~33–42 мс/кадр);
// при 640×480 пикселей в 4 раза меньше. speed=0 останавливает время (для скриншотов).
//
// ГДЕ ПРИМЕНЯТЬ: подводная сцена/фон на Oceanic-планете (вид из-под воды при
// посадке/погружении, затопленный ландшафт), фоновый слой загрузки/перехода,
// декоративный фон экрана планеты. Это НЕ фон главного меню с планетой
// (там planet_background.gdshader).
// Подключение: ColorRect на весь экран (CanvasLayer) или SubViewport 320×240.
// Цвета линейные (без source_color), как в референсе; экспозиция и гамма на
// выходе, поэтому COLOR уже sRGB.
// ============================================================================

// --- Экран, время, качество ---
uniform vec2 resolution = vec2(640.0, 480.0);           // размер вьюпорта в px (аспект луча и UV)
uniform int quality : hint_range(1, 3) = 2;             // 1 — облегчённый (RDP), 2 — базовый, 3 — высокий
uniform float speed : hint_range(0.0, 4.0) = 1.0;       // множитель времени (0 — статичный кадр)
uniform float time_offset = 0.0;                        // сдвиг времени, с (для скриншотов/цикла)
uniform float seed = 0.0;                               // вариация рельефа, каустик и фазы камеры
uniform float focal : hint_range(0.6, 3.0) = 1.4;       // фокус камеры (ширина обзора)

// --- Вывод ---
uniform float exposure : hint_range(0.2, 4.0) = 1.0;    // экспозиция до гаммы
uniform float gamma : hint_range(0.2, 1.0) = 0.46;      // гамма референса (pow(color, 0.46))
uniform float caustic_strength : hint_range(0.0, 1.0) = 1.0; // доля caustic() в диффузном свете дна

// --- Цвета референса (линейные, БЕЗ source_color) ---
uniform vec3 sky_color = vec3(0.3, 1.0, 1.0);           // skyColor
uniform vec3 horizon_color = vec3(0.0, 0.05, 0.2);      // horizon (он же туман)
uniform vec3 sun_light_color = vec3(1.7, 0.65, 0.65);   // sunLightColor
uniform vec3 sky_light_color = vec3(0.8, 0.35, 0.15);   // skyLightColor (0.7 * sky * skyLightColor)
uniform vec3 bubble_color = vec3(0.2, 0.7, 1.0);        // colorBubble
// Замена текстуры диффузного цвета дна (iChannel1): палитра «ил/камень → песок».
uniform vec3 terrain_color = vec3(0.60, 0.66, 0.46);
uniform vec3 terrain_dark_color = vec3(0.16, 0.25, 0.26);

// --- Константы референса ---
const float UW_TAU = 6.28318530718;
const int UW_MAX_ITER = 5;
const int UW_CAUSTIC_X_ITER = 2;          // MAX_ITER / 2 (целочисленное деление, как в референсе)
const float UW_CAUSTIC_INTEN = 0.005;
const float UW_CAUSTIC_X_GAIN = 100.0;    // масштаб 1D-члена causticX (см. uw_caustic_x)
const float UW_CAUSTIC_WORLD_SCALE = 2.6; // домножает *1.1 референса: сетка каустики мельче под масштаб дна
const vec3 UW_SUN_DIR = vec3(0.624695, 0.624695, 0.468521); // normalize(vec3(0.8, 0.8, 0.6))

const float UW_TMIN = 0.1;
const float UW_TMAX = 20.0;
const float UW_HIT_EPS = 0.001;           // остановка реймарча: d < 0.001 * t
const float UW_MARCH_STEP = 0.5;          // половинный шаг t += 0.5 * d
const float UW_NORMAL_EPS = 0.025;        // eps конечных разностей нормали рельефа
const float UW_TERRAIN_SCALE = 1.5;       // p / scale для fBm (аналог p / 80 текстуры шума)
const float UW_FOG_DENSITY = 0.3;         // 1 - exp(-0.3 * t)

const float UW_ORBIT_SPEED = 0.018;       // рад/с: медленный облёт камеры вокруг Y
const float UW_ORBIT_RADIUS = 1.5;        // eye = (1.5*sin, 1.25, 1.5*cos) — как (0, 1.25, 1.5)

// ---------------------------------------------------------------------------
// Хэш и 2D value-noise (замена iChannel0). Без тригонометрии: 4 хэша на выборку.
// ---------------------------------------------------------------------------
float uw_hash12(vec2 p)
{
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

float uw_noise(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - (2.0 * f));
    float a = uw_hash12(i);
    float b = uw_hash12(i + vec2(1.0, 0.0));
    float c = uw_hash12(i + vec2(0.0, 1.0));
    float d = uw_hash12(i + vec2(1.0, 1.0));
    return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

// ---------------------------------------------------------------------------
// fBm референса: 4 октавы (на quality=1 — 3), амплитуды 0.5/0.25/0.125/0.0625,
// нормировка на сумму амплитуд → [0, 1], затем 0.15 + 0.70*v (среднее 0.5).
// q = p / UW_TERRAIN_SCALE + крупный сдвиг offset (от seed).
// ---------------------------------------------------------------------------
float uw_fbm(vec2 p, int octaves, vec2 offset)
{
    vec2 q = (p / UW_TERRAIN_SCALE) + offset;
    float sum = 0.0;
    float norm = 0.0;
    float amp = 0.5;
    for (int i = 0; i < 4; i++)
    {
        if (i >= octaves)
        {
            break;
        }

        sum += amp * uw_noise(q);
        norm += amp;
        q = (q * 2.03) + vec2(17.3, 9.1);
        amp *= 0.5;
    }

    return 0.15 + (0.70 * (sum / norm));
}

// ---------------------------------------------------------------------------
// caustic() референса — 5 итераций, формулы и константы 1:1.
// uv: тайл 1.0; gtime: время (с учётом speed/seed).
// ---------------------------------------------------------------------------
vec3 uw_caustic(vec2 uv, float gtime)
{
    vec2 p = mod(uv * UW_TAU, UW_TAU) - 250.0;
    float time = (gtime * 0.5) + 23.0;
    vec2 i = p;
    float c = 1.0;
    float inten = UW_CAUSTIC_INTEN;
    for (int n = 0; n < UW_MAX_ITER; n++)
    {
        float t = time * (1.0 - (3.5 / float(n + 1)));
        i = p + vec2(cos(t - i.x) + sin(t + i.y), sin(t - i.y) + cos(t + i.x));
        c += 1.0 / length(vec2(p.x / (sin(i.x + t) / inten), p.y / (cos(i.y + t) / inten)));
    }

    c /= float(UW_MAX_ITER);
    c = 1.17 - pow(c, 1.4);
    vec3 color = vec3(pow(abs(c), 8.0));
    color = clamp(color + vec3(0.0, 0.35, 0.5), 0.0, 1.0);
    return mix(color, vec3(1.0), 0.3);
}

// ---------------------------------------------------------------------------
// causticX() референса — скалярный 1D-вариант caustic(): MAX_ITER/2 = 2 итерации,
// фаза i = p + cos(t - i) + sin(t + i), c = 1.17 - pow(c, power).
// В сводке референса тело свёрнуто до одной строки, поэтому 1D-член восстановлен
// по аналогии с caustic(): на каждой итерации c *= inten * gain * |sin(i + t)|
// (в 2D это 1/length от двух компонент sin/cos). Произведение двух вкладов даёт
// c ∈ [0, 0.25]: у нулей синуса c → 0, и 1.17 - pow(c, power) поднимается к 1.17 —
// ровно тот диапазон, на который рассчитаны pow(..., 10/9/4) в GodRays (иначе
// causticX не превышал бы ~0.52 и лучи гасли бы в ноль). Возврат ограничен нулём
// снизу (max(..., 0.0)), т.к. pow от отрицательного в GLSL ES не определён.
// ---------------------------------------------------------------------------
float uw_caustic_x(float x, float power, float gtime)
{
    float p = x + 0.0001;                  // страховка от нуля на краю экрана
    float time = (gtime * 0.5) + 23.0;
    float i = p;
    float c = 1.0;
    for (int n = 0; n < UW_CAUSTIC_X_ITER; n++)
    {
        float t = time * (1.0 - (3.5 / float(n + 1)));
        i = p + cos(t - i) + sin(t + i);
        c *= UW_CAUSTIC_INTEN * UW_CAUSTIC_X_GAIN * abs(sin(i + t));
    }

    return max(1.17 - pow(c, power), 0.0);
}

// ---------------------------------------------------------------------------
// GodRays() референса: световые столбы в экранных координатах uv ∈ [0, 1]²
// (y вверх, как в Shadertoy). Считается только для ветки воды/поверхности.
// ---------------------------------------------------------------------------
float uw_god_rays(vec2 uv, float gtime)
{
    float light = pow(uw_caustic_x(((uv.x + (0.08 * uv.y)) / 1.7) + 0.5, 1.8, gtime * 0.65), 10.0) * 0.05;
    light -= pow((1.0 - uv.y) * 0.3, 2.0) * 0.2;
    light += pow(uw_caustic_x(sin(uv.x), 0.3, gtime * 0.7), 9.0) * 0.4;
    light += pow(uw_caustic_x(cos(uv.x * 2.3), 0.3, gtime * 1.3), 4.0) * 0.1;
    light -= pow((1.0 - uv.y) * 0.3, 3.0);
    return clamp(light, 0.0, 1.0);
}

// ---------------------------------------------------------------------------
// Реймарч подводного рельефа (порт raymarchTerrain): height = p.y - fBm(p.xz),
// шаг t += 0.5 * d, tmin 0.1, tmax 20, остановка d < 0.001 * t.
// Шагов: 20 / 32 / 48 вместо 110. Возврат: x — t, y — 1.0 при попадании.
// ---------------------------------------------------------------------------
vec2 uw_raymarch_terrain(vec3 ro, vec3 rd, int steps, int octaves, vec2 offset)
{
    float t = UW_TMIN;
    float hit = 0.0;
    for (int i = 0; i < 48; i++)
    {
        if (i >= steps)
        {
            break;
        }

        vec3 p = ro + (rd * t);
        float d = p.y - uw_fbm(p.xz, octaves, offset);
        if (d < UW_HIT_EPS * t)
        {
            hit = 1.0;
            break;
        }

        t += UW_MARCH_STEP * d;
        if (t > UW_TMAX)
        {
            break;
        }
    }

    return vec2(t, hit);
}

// ---------------------------------------------------------------------------
// Нормаль рельефа (порт getTerrainNormal): конечные разности fBm с eps 0.025,
// N ∝ (-dh/dx, 1, -dh/dz) → (h - hx, eps, h - hz). 3 вызова fBm.
// ---------------------------------------------------------------------------
vec3 uw_terrain_normal(vec2 xz, int octaves, vec2 offset)
{
    float e = UW_NORMAL_EPS;
    float h = uw_fbm(xz, octaves, offset);
    float hx = uw_fbm(xz + vec2(e, 0.0), octaves, offset);
    float hz = uw_fbm(xz + vec2(0.0, e), octaves, offset);
    return normalize(vec3(h - hx, e, h - hz));
}

// ---------------------------------------------------------------------------
// Пузырьки (порт speck()): count ячеек (4–5) поднимаются снизу вверх с разной
// скоростью, покачиваются по синусу, мерцают процедурным шумом uw_noise (замена
// текстуры), рисуются как кольцо-ободок + полупрозрачное тело + блик сверху-слева.
// p — центрированные координаты кадра (как для луча), y вверх.
// ---------------------------------------------------------------------------
vec3 uw_bubbles(vec2 p, float t, float aspect, int count)
{
    vec3 acc = vec3(0.0);
    for (int i = 0; i < 5; i++)
    {
        if (i >= count)
        {
            break;
        }

        float fi = float(i);
        float r0 = uw_hash12(vec2((fi * 3.1) + 1.7, (seed * 5.3) + 2.1));
        float r1 = uw_hash12(vec2((fi * 5.7) + 4.3, (seed * 2.9) + 8.7));
        float r2 = uw_hash12(vec2((fi * 9.3) + 0.7, (seed * 6.1) + 1.3));

        float rise = 0.10 + (0.10 * r0);                         // скорость подъёма, экранов/с
        float yb = fract(((r1 * 0.85) + (t * rise) + (fi * 0.19)));
        float sway = 0.055 * sin((t * (0.6 + (0.7 * r0))) + (fi * 2.3));
        float xb = ((r2 - 0.5) * aspect * 0.92) + sway;
        vec2 c = vec2(xb, (yb - 0.5) * 0.98);

        float rad = (0.022 + (0.046 * r2 * r2)) * (0.8 + (0.2 * sin((t * 1.3) + (fi * 2.0))));
        vec2 dv = p - c;
        float d = length(dv);
        float ring = smoothstep(rad, rad * 0.72, d) * smoothstep(rad * 0.40, rad * 0.80, d);
        float body = smoothstep(rad * 0.88, 0.0, d) * 0.16;
        float hi = smoothstep(rad * 0.34, 0.0, length(dv - (vec2(-0.34, 0.34) * rad)));
        float fade = smoothstep(0.0, 0.10, yb) * (1.0 - smoothstep(0.86, 1.0, yb));
        float flick = 0.55 + (0.45 * uw_noise(vec2((t * (1.6 + (2.2 * r0))) + (fi * 11.3), (fi * 7.1) + (seed * 3.0))));

        float a = ((ring * 0.85) + body + (hi * 1.1)) * flick * fade;
        vec3 tint = bubble_color * (0.65 + (0.5 * r1));
        acc += tint * a;
    }

    return acc;
}

// ---------------------------------------------------------------------------
// Ветка воды/поверхности (луч не попал в рельеф): градиент horizon → skyColor,
// caustic()-блики поверхности и GodRays. uv — [0, 1]², y вверх.
// ---------------------------------------------------------------------------
vec3 uw_water_surface(vec2 uv, float gtime, float aspect, int q, float upn)
{
    // upn: 0 у линии горизонта (rd.y = 0), 1 у верхнего края кадра — поэтому градиент
    // не зависит от крена/наклона камеры и у горизонта бесшовно совпадает с туманом дна.
    float depth_t = smoothstep(0.0, 1.0, upn);
    vec3 col = mix(horizon_color, sky_color * 0.40, depth_t * depth_t);

    float surf = smoothstep(0.08, 1.0, upn);
    vec2 tile = uv * vec2(aspect, 1.0);

    // Слой 1 (всегда): caustic() — основной сетчатый рисунок поверхности.
    vec2 c1 = vec2(tile.x * 1.25, uv.y * 2.0) + vec2(gtime * 0.020, -gtime * 0.026);
    vec3 cs1 = uw_caustic(c1, gtime);
    col += (cs1 - vec3(0.17)) * mix(sky_color, vec3(1.0), 0.30) * (0.04 + (1.45 * surf * surf));

    if (q >= 2)
    {
        // Слой 2 (quality 2–3): второй caustic() в другом масштабе и повёрнут на 90°.
        vec2 c2 = vec2(uv.y * 1.5, tile.x * 0.9) + vec2(0.37 - (gtime * 0.022), 0.11 + (gtime * 0.015));
        vec3 cs2 = uw_caustic(c2, (gtime * 1.13) + 7.0);
        col += (cs2 - vec3(0.17)) * sky_color * (0.58 * surf);
    }
    else
    {
        // Дешёвая аппроксимация второго слоя для quality=1: интерференция двух синусов.
        float sh = sin((uv.x * 23.0) + (2.4 * sin((uv.y * 11.0) - (gtime * 0.7))));
        sh *= sin((uv.y * 17.0) - (2.0 * sin((uv.x * 13.0) + (gtime * 0.5))));
        col += vec3(0.55, 0.85, 0.90) * (max(sh, 0.0) * 0.24 * surf);
    }

    return col;
}

void fragment()
{
    vec2 res = max(resolution, vec2(1.0));
    float aspect = res.x / res.y;

    // uv: Shadertoy-подобные [0, 1]² с y вверх (для поверхности, GodRays, пузырьков).
    vec2 uv = vec2(FRAGCOORD.x / res.x, 1.0 - (FRAGCOORD.y / res.y));
    // p: центрированные координаты с y вверх (как в референсе: x ∈ ±aspect/2, y ∈ ±0.5).
    vec2 p = ((2.0 * FRAGCOORD.xy) - res) / res.y;
    p.y = -p.y;

    float t = (TIME + time_offset) * speed;
    float tt = t + (seed * 17.0);          // фаза анимации каустик/пузырьков от seed

    int q = clamp(quality, 1, 3);
    int steps = (q == 1) ? 20 : ((q == 2) ? 32 : 48);
    int octaves = (q == 1) ? 3 : 4;
    int bubble_count = (q == 1) ? 4 : 5;

    // --- Камера референса: eye=(0,1.25,1.5), target=(0.5,1.0,0), облёт вокруг Y ---
    // (в референсе TIME*0.01; iMouse не используется — добавлен авто-дрейф/боб).
    float orbit = (t * UW_ORBIT_SPEED) + (seed * 2.39996);
    vec3 eye = vec3(UW_ORBIT_RADIUS * sin(orbit), 1.25, UW_ORBIT_RADIUS * cos(orbit));
    eye.y += (0.055 * sin((t * 0.80) + (seed * 3.1))) + (0.025 * sin((t * 1.63) + 1.7));
    eye.x += 0.06 * sin((t * 0.31) + (seed * 1.3));
    eye.z += 0.06 * cos((t * 0.27) + (seed * 2.1));
    vec3 target = vec3(0.5, 1.0, 0.0) + vec3(
        0.08 * sin((t * 0.23) + (seed * 4.7)),
        0.05 * sin((t * 0.37) + 0.6),
        0.06 * sin((t * 0.19) + 2.2));
    vec3 ww = normalize(target - eye);
    vec3 uu = normalize(cross(ww, vec3(0.0, 1.0, 0.0)));
    vec3 vv = cross(uu, ww);

    // Лёгкий крен камеры (подводное покачивание).
    float roll = 0.035 * sin((t * 0.42) + (seed * 2.7));
    float cr = cos(roll);
    float sr = sin(roll);
    vec2 pr = vec2((p.x * cr) - (p.y * sr), (p.x * sr) + (p.y * cr));
    vec3 rd = normalize((pr.x * uu) + (pr.y * vv) + (focal * ww));

    // Крупный сдвиг шума рельефа от seed (детерминированный «свой» участок дна).
    vec2 offset = vec2((seed * 13.7) + 3.1, (seed * 7.3) + 5.7);

    // Реймарч только для лучей вниз/вбок: луч вверх (rd.y > 0) гарантированно выше
    // рельефа (max fBm = 0.85 < eye.y ≥ 1.17), поэтому сразу ветка воды.
    bool look_down = rd.y <= 0.0;
    vec2 march = vec2(UW_TMAX, 0.0);
    if (look_down)
    {
        march = uw_raymarch_terrain(eye, rd, steps, octaves, offset);
    }

    vec3 col;
    if (look_down)
    {
        // --- Дно: точка попадания, нормаль, палитра (замена iChannel1) ---
        // Если луч вниз не сошёлся за steps шагов (пологий склон / нехватка шагов),
        // он всё равно считается дном в точке остановки march.x: туман 1-exp(-0.3*t)
        // при больших t сам уводит цвет в horizon, поэтому «дыр» в рельефе не видно.
        float dist = march.x;
        vec3 pos = eye + (rd * dist);
        vec3 nor = uw_terrain_normal(pos.xz, octaves, offset);

        // Детальная нормаль от шума в pos*8 + зернистость палитры (3 быстрых value-noise).
        vec2 dq = (pos.xz * 8.0) + (offset * 1.7) + vec2(2.3, 6.1);
        float grain = uw_noise(dq);
        float gx = uw_noise(dq + vec2(0.08, 0.0));
        float gz = uw_noise(dq + vec2(0.0, 0.08));
        nor = normalize(nor + vec3(grain - gx, 0.0, grain - gz) * 5.0);

        float silt = uw_noise((pos.xz * 2.3) + (offset * 0.6) + vec2(4.1, 9.2));
        float tone = (0.28 + (0.50 * silt) + (0.35 * (grain - 0.5)) + (0.45 * (pos.y - 0.45)))
            - (0.40 * (1.0 - nor.y));
        tone = clamp(tone, 0.0, 1.0);
        vec3 diffuse = mix(terrain_dark_color, terrain_color, tone);

        // Каустика на дне: caustic(vec2(mix(pos.x,pos.y,.2), mix(pos.z,pos.y,.2)) * 1.1),
        // как в референсе; * UW_CAUSTIC_WORLD_SCALE — сетка мельче под наш масштаб дна.
        // При caustic_strength = 0 вызов пропускается целиком (экономия 30 sin/cos).
        float strength = clamp(caustic_strength, 0.0, 1.0);
        if (strength > 0.001)
        {
            float cs = 1.1 * UW_CAUSTIC_WORLD_SCALE;
            vec3 caus = uw_caustic(vec2(mix(pos.x, pos.y, 0.2), mix(pos.z, pos.y, 0.2)) * cs, tt);
            if (q >= 3)
            {
                // Второй, более мелкий слой каустики (только quality=3) — гуще сетка вблизи.
                vec2 uv2 = (vec2(pos.z, pos.x) * 1.9) + vec2(0.37, 0.61) + (pos.y * 0.35);
                vec3 caus2 = uw_caustic(uv2, (tt * 1.21) + 5.0);
                caus = caus * mix(vec3(1.0), caus2, 0.45);
            }

            diffuse *= mix(vec3(1.0), caus, strength);
        }

        float sun = clamp(dot(UW_SUN_DIR, nor), 0.0, 1.0);
        float sky = 0.5 + (0.5 * nor.y);
        vec3 light_color = (sun * sun_light_color) + (0.7 * sky * sky_light_color);
        col = diffuse * light_color;

        // Туман/горизонт референса: mix(color, horizon, 1 - exp(-0.3 * t)).
        col = mix(col, horizon_color, 1.0 - exp(-UW_FOG_DENSITY * dist));
    }
    else
    {
        // --- Вода / поверхность + световые столбы ---
        // upn переводит rd.y ∈ [0, ~0.22] (видимая полоса воды над горизонтом) в [0, 1].
        float upn = clamp(rd.y / 0.22, 0.0, 1.0);
        col = uw_water_surface(uv, tt, aspect, q, upn);
        float rays = uw_god_rays(uv, tt);
        // Лучи гаснут у самой линии горизонта, чтобы не было шва с туманом дна.
        float ray_fade = smoothstep(0.0, 0.45, upn);
        col += mix(sky_color, vec3(1.0), 0.55) * (rays * 1.05 * ray_fade);
    }

    // Пузырьки-«specks» поверх обеих веток (синий оттенок, аддитивно).
    col += uw_bubbles(p, tt, aspect, bubble_count) * 1.0;

    // Экспозиция и гамма референса.
    col = max(col * exposure, vec3(0.0));
    col = pow(col, vec3(gamma));
    COLOR = vec4(clamp(col, 0.0, 1.0), 1.0);
}
