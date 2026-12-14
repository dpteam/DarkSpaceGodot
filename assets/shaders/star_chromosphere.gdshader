shader_type canvas_item;
render_mode blend_mix;

// ============================================================================
// Dark Space — хромосфера и плазменное ядро звезды (полноэкранный canvas_item).
//
// ИСТОЧНИК: второй Shadertoy-шейдер «Star» из GLSL пользователя (автор — владелец
// проекта, использование разрешено). Оригинал не использует текстуры: жёлто-белое
// шумовое ядро, красно-пурпурная хромосфера, тёмное кольцо, оранжево-белые лучи
// и красный/синий/жёлтый шум за пределами ядра считаются через 4D value-noise
// noise4q() с хэшем fract(sin(n) * 1399763.5453123).
//
// ЧТО ЗАМЕНЕНО ПРИ ПОРТЕ:
//   - iResolution → UV полного экрана + resolution (vec2, по умолчанию 640×480):
//     p = ((UV * 2.0) - 1.0) * vec2(res.x / res.y, 1.0) — аналог
//     (-iResolution.xy + 2.0 * fragCoord.xy) / iResolution.y.
//     Используется UV, а не FRAGCOORD/resolution: при stretch canvas_items
//     FRAGCOORD задан в физических пикселях окна (1280×960), а resolution —
//     в логических 640×480, и изображение уехало бы из центра;
//   - iTime → TIME * speed; iMouse → auto_rotation (vec2, рад/с):
//     yaw = seed * 0.37 + TIME * speed * auto_rotation.x,
//     pitch = -0.6 + TIME * speed * auto_rotation.y.
//     При значениях по умолчанию (0.025, 0.0) это авторский auto-режим
//     (mx = time * 0.025, my = -0.6), без зависимости от мыши;
//   - seed → сдвиг координат шума (subnoise) и начального угла поворота:
//     рисунок детерминирован и уникален для звезды;
//   - intensity → экспозиция до ограничения [0,1]; COLOR.a = 1.0 (фон непрозрачный);
//   - неиспользуемые NC0/NC1/WS/hpos/imr удалены, таблицы решётки вынесены в const;
//   - noiseSpere → noise_sphere (опечатка оригинала исправлена);
//   - добавлены guard'ы: normalize(pr) при |pr| ≈ 0, sqrt от отрицательного c,
//     pow только от неотрицательных оснований (max(..., 0.0));
//   - оригинальные 3 слоя noiseSphere и 7 выборок noiseSpace свёрнуты в quality:
//       1 — 1 слой ядра (самый крупный), 2 члена s + 1 цвет в noiseSpace, без ns у лучей;
//       2 — 2 слоя ядра, 2 члена s + 2 цвета в noiseSpace, лучи полностью (по умолчанию);
//       3 — все 3 слоя ядра, 3 члена s + 3 цвета в noiseSpace — полный оригинал.
//     Пропущенные слои компенсируются множителем, чтобы яркость не падала.
//
// Uniforms:
//   resolution         — логический размер кадра для соотношения сторон (640×480);
//   speed              — множитель времени и скорости авто-вращения (1.0 = оригинал);
//   seed               — сид рисунка шума и начального поворота (0.0 по умолчанию);
//   intensity          — общая яркость/экспозиция (0..4, по умолчанию 1.0);
//   quality            — 1..3, качество/производительность (по умолчанию 2);
//   auto_rotation      — скорость авто-вращения (yaw, pitch) в рад/с; (0.025, 0.0);
//   enable_space_noise — шумовой фон за ядром (красный/синий/жёлтый, c >= 0.81);
//   enable_ring_rays   — оранжево-белые лучи на кольце c ≈ 0.96.
//
// Цвета: ядро — жёлто-белое (s1), хромосфера — красно-пурпурная (s2), кольцо
// лучей — оранжево-белое (s3), фон за ядром — красно-сине-жёлтый (s4),
// тёмное кольцо c ≈ 1.03 вычитается аналитически (ring).
//
// ПРОИЗВОДИТЕЛЬНОСТЬ (Compatibility/ANGLE, RDP): один noise4q — это 16 вызовов
// hash4 (64 sin) на vec4. В оригинале до 16 noise4q на пиксель (до 1024 sin).
// Здесь: quality=1 — до 7 noise4q/пиксель, quality=2 — до 11, quality=3 — до 16
// (реальные средние меньше: тяжёлые ветки работают только в своих зонах c).
// НЕ рекомендуется как полноэкранный фон 640×480 каждый кадр на слабом GPU/RDP:
// рендерите в SubViewport 320×240 (или меньше) с quality=1–2 либо используйте
// как эпизодическую заставку/миниатюру; quality=3 — только для стоп-кадра.
// Отключайте enable_space_noise / enable_ring_rays, если фон или лучи не нужны.
// ============================================================================

uniform vec2 resolution = vec2(640.0, 480.0);
uniform float speed : hint_range(0.0, 4.0) = 1.0;
uniform float seed = 0.0;
uniform float intensity : hint_range(0.0, 4.0) = 1.0;
uniform int quality : hint_range(1, 3) = 2;
uniform vec2 auto_rotation = vec2(0.025, 0.0);
uniform bool enable_space_noise = true;
uniform bool enable_ring_rays = true;

// Таблицы 4D-решётки из оригинала (NC0/NC1/WS/hpos не использовались и удалены).
const vec4 NOISE_N3 = vec4(0.0, 0.25, 0.5, 0.75);
const vec4 NOISE_N1 = vec4(0.0, 1.0, 157.0, 158.0);
const vec4 NOISE_N2 = vec4(113.0, 114.0, 270.0, 271.0);
const vec4 NOISE_P2_MUL = vec4(164352.0, -164352.0, 163840.0, -163840.0);
const float HASH_SCALE = 1399763.5453123;

// Сумма амплитуд трёх слоёв noise_sphere: 0.03125 + 0.125 + 0.5.
const float SPHERE_FULL_WEIGHT = 0.65625;
// Сумма весов двух первых членов s в noise_space: d * (1 + 2) при d = 0.09375;
// полная сумма d * (1 + 2 + 4); отношение 7/3 компенсирует пропуск третьего члена.
const float SPACE_TWO_TERM_SCALE = 2.3333333;

// 4D-хэш оригинала: тот же sin и масштаб, что в Shadertoy-версии.
vec4 hash4(vec4 n)
{
    return fract(sin(n) * HASH_SCALE);
}

// 4D value-noise оригинала. Четыре lane'а vec4 соответствуют четырём сдвигам
// n3 = (0, 0.25, 0.5, 0.75) по диагонали гиперкуба; 16 вызовов hash4 на vec4
// дают 4 независимых 4D-выборки, которые усредняются в конце (dot(vs1, 0.25)).
float noise4q(vec4 x)
{
    vec4 p2 = floor(x.wwww + NOISE_N3);
    vec4 b = floor(x.xxxx + NOISE_N3)
        + (floor(x.yyyy + NOISE_N3) * 157.0)
        + (floor(x.zzzz + NOISE_N3) * 113.0);
    vec4 p1 = b + (fract(p2 * 0.00390625) * NOISE_P2_MUL);
    p2 = b + (fract((p2 + 1.0) * 0.00390625) * NOISE_P2_MUL);

    vec4 f1 = fract(x.xxxx + NOISE_N3);
    vec4 f2 = fract(x.yyyy + NOISE_N3);
    f1 = f1 * f1 * (3.0 - (2.0 * f1));
    f2 = f2 * f2 * (3.0 - (2.0 * f2));

    vec4 vs1 = mix(hash4(p1), hash4(NOISE_N1.yyyy + p1), f1);
    vec4 vs2 = mix(hash4(NOISE_N1.zzzz + p1), hash4(NOISE_N1.wwww + p1), f1);
    vec4 vs3 = mix(hash4(p2), hash4(NOISE_N1.yyyy + p2), f1);
    vec4 vs4 = mix(hash4(NOISE_N1.zzzz + p2), hash4(NOISE_N1.wwww + p2), f1);
    vs1 = mix(vs1, vs2, f2);
    vs3 = mix(vs3, vs4, f2);

    vs2 = mix(hash4(NOISE_N2.xxxx + p1), hash4(NOISE_N2.yyyy + p1), f1);
    vs4 = mix(hash4(NOISE_N2.zzzz + p1), hash4(NOISE_N2.wwww + p1), f1);
    vs2 = mix(vs2, vs4, f2);
    vs4 = mix(hash4(NOISE_N2.xxxx + p2), hash4(NOISE_N2.yyyy + p2), f1);
    vec4 vs5 = mix(hash4(NOISE_N2.zzzz + p2), hash4(NOISE_N2.wwww + p2), f1);
    vs4 = mix(vs4, vs5, f2);

    f1 = fract(x.zzzz + NOISE_N3);
    f2 = fract(x.wwww + NOISE_N3);
    f1 = f1 * f1 * (3.0 - (2.0 * f1));
    f2 = f2 * f2 * (3.0 - (2.0 * f2));

    vs1 = mix(vs1, vs2, f1);
    vs3 = mix(vs3, vs4, f1);
    vs1 = mix(vs1, vs3, f2);

    float r = dot(vs1, vec4(0.25));
    return r * r * (3.0 - (2.0 * r));
}

// Шумовое ядро/хромосфера (оригинальная noiseSpere): 3 слоя сгущаются к
// поверхности сферы. Координаты (r, ar, d, d2) меняются так же, как в оригинале;
// quality отбрасывает самые мелкие слои (i < 3 - quality), сохраняя крупные.
float noise_sphere(
    vec3 ray,
    vec3 pos,
    float radius,
    mat3 mr,
    float zoom,
    vec3 subnoise,
    float anim)
{
    float b = dot(ray, pos);
    float c = dot(pos, pos) - (b * b);
    vec3 r1 = vec3(0.0);
    float s = 0.0;
    float d = 0.03125;
    float d2 = zoom / (d * d);
    float ar = 5.0;
    float cur_r = radius;
    int first_layer = 3 - clamp(quality, 1, 3);

    for (int i = 0; i < 3; i++)
    {
        float rq = cur_r * cur_r;
        if (c < rq)
        {
            if (i >= first_layer)
            {
                float l1 = sqrt(max(rq - c, 0.0));
                r1 = ((ray * (b - l1)) - pos) * mr;
                s += abs(noise4q(vec4((r1 * d2) + (subnoise * ar), anim * ar))) * d;
            }
        }
        ar -= 2.0;
        d *= 4.0;
        d2 *= 0.0625;
        cur_r -= cur_r * 0.02;
    }

    float used = (quality >= 3) ? SPHERE_FULL_WEIGHT
        : ((quality == 2) ? 0.625 : 0.5);
    return s * (SPHERE_FULL_WEIGHT / used);
}

// Узкое тёмное кольцо вокруг звезды (оригинальная ring).
float ring(vec3 ray, vec3 pos, float r, float size)
{
    float b = dot(ray, pos);
    float c = dot(pos, pos) - (b * b);
    float s = max(0.0, 1.0 - (size * abs(r - sqrt(max(c, 0.0)))));
    return s;
}

// Оранжево-белые лучи на кольце c ≈ r (оригинальная ringRayNoise).
// При s <= 0 возвращаем 0 сразу, не тратя 1–3 вызова noise4q впустую.
float ring_ray_noise(
    vec3 ray,
    vec3 pos,
    float r,
    float size,
    mat3 mr,
    float anim,
    vec3 subnoise)
{
    float b = dot(ray, pos);
    vec3 pr = (ray * b) - pos;
    float c = length(pr);
    pr *= mr;
    float pr_len = length(pr);
    pr = (pr_len > 1e-5) ? (pr / pr_len) : vec3(0.0, 0.0, 1.0);

    float s = max(0.0, 1.0 - (size * abs(r - c)));
    if (s <= 0.0)
    {
        return 0.0;
    }

    float nd = noise4q(vec4(pr + subnoise, -anim + c)) * 2.0;
    nd = nd * nd;

    float n = 0.4;
    float ns = 1.0;
    if (c > r)
    {
        n = noise4q(vec4((pr * 10.0) + subnoise, -anim + c));
        // На quality=1 мелкомасштабная модуляция лучей отключена (экономия 1 вызова).
        if (quality >= 2)
        {
            ns = noise4q(vec4(
                (pr * 50.0) + subnoise, (-anim * 2.5) + (c * 2.0))) * 2.0;
        }
    }

    n = n * n * nd * ns;
    return pow(max(s, 0.0), 4.0) + (s * s * n);
}

// Цветной шум за пределами ядра (оригинальная noiseSpace): r=100, zoom=0.05.
// quality=1: 2 члена s + 1 цвет; quality=2: 2 члена s + 2 цвета;
// quality=3: 3 члена s + 3 цвета (полный оригинал, 7 вызовов noise4q).
vec4 noise_space(
    vec3 ray,
    vec3 pos,
    float r,
    mat3 mr,
    float zoom,
    vec3 subnoise,
    float anim)
{
    float b = dot(ray, pos);
    float c = dot(pos, pos) - (b * b);
    float d = 0.0625 * 1.5;
    float d2 = zoom / d;
    float rq = r * r;
    float l1 = sqrt(abs(rq - c));
    vec3 r1 = ((ray * (b - l1)) - pos) * mr;
    r1 *= d2;

    float s = 0.0;
    s += abs(noise4q(vec4(r1 + subnoise, anim))) * d;
    s += abs(noise4q(vec4((r1 * 0.5) + subnoise, anim))) * d * 2.0;
    if (quality >= 3)
    {
        s += abs(noise4q(vec4((r1 * 0.25) + subnoise, anim))) * d * 4.0;
    }
    else
    {
        s *= SPACE_TWO_TERM_SCALE;
    }

    vec3 q1 = r1 * 0.1;
    float c0 = abs(noise4q(vec4(q1 + subnoise, anim)));
    float c1 = c0;
    float c2 = c0;
    if (quality >= 2)
    {
        c1 = abs(noise4q(vec4(q1 + (subnoise * 6.0), anim)));
        c2 = mix(c0, c1, 0.5);
    }
    if (quality >= 3)
    {
        c2 = abs(noise4q(vec4(q1 + (subnoise * 13.0), anim)));
    }

    return vec4(s * 2.0, c0, c1, c2);
}

// 1.0 снаружи сферы r (c >= r²), 0.0 внутри (оригинальная sphereZero).
float sphere_zero(vec3 ray, vec3 pos, float r)
{
    float b = dot(ray, pos);
    float c = dot(pos, pos) - (b * b);
    return (c < (r * r)) ? 0.0 : 1.0;
}

void fragment()
{
    // Полноэкранные координаты: y ∈ [-1, 1], x масштабирован аспектом.
    vec2 res = max(resolution, vec2(1.0));
    float aspect = res.x / res.y;
    vec2 p = ((UV * 2.0) - 1.0) * vec2(aspect, 1.0);

    float t = TIME * speed;
    vec3 seed_shift = vec3(seed * 0.37, seed * 0.73, seed * 1.19);

    // Авто-вращение вместо iMouse: yaw как time*0.025, наклон -0.6 как в оригинале.
    vec2 rotate = vec2(
        (seed * 0.37) + (t * auto_rotation.x),
        -0.6 + (t * auto_rotation.y));
    vec2 sins = sin(rotate);
    vec2 coss = cos(rotate);

    // Матрица поворота — один в один с оригиналом.
    mat3 mr = mat3(
        vec3(coss.x, 0.0, sins.x),
        vec3(0.0, 1.0, 0.0),
        vec3(-sins.x, 0.0, coss.x));
    mr = mat3(
        vec3(1.0, 0.0, 0.0),
        vec3(0.0, coss.y, sins.y),
        vec3(0.0, -sins.y, coss.y)) * mr;

    // imr из оригинала не используется (noise_space получает mr) — удалён.

    vec3 ray = normalize(vec3(p, 2.0));
    vec3 pos = vec3(0.0, 0.0, 3.0);

    // --- Слой 1: жёлто-белое шумовое ядро (s1) ---
    float s1 = noise_sphere(
        ray, pos, 1.0, mr, 0.5, seed_shift * 0.15, t);
    s1 = pow(min(1.0, max(s1 * 2.4, 0.0)), 2.0);

    // --- Слой 2: красно-пурпурная хромосфера (s2) ---
    float s2 = noise_sphere(
        ray, pos, 1.0, mr, 4.0,
        vec3(83.23, 34.34, 67.453) + (seed_shift * 0.15), t);
    s2 = min(1.0, max(s2 * 2.2, 0.0));

    // Ядро: жёлтый → белый при s1 → 1. Хромосфера: красный → пурпурный → белый.
    vec3 col = mix(vec3(1.0, 1.0, 0.0), vec3(1.0), pow(max(s1, 0.0), 60.0)) * s1;
    col += mix(
        mix(vec3(1.0, 0.0, 0.0), vec3(1.0, 0.0, 1.0), pow(max(s2, 0.0), 2.0)),
        vec3(1.0),
        pow(max(s2, 0.0), 10.0)) * s2;

    // Тёмное кольцо c ≈ 1.03: вычитаем 2 * ring и ограничиваем снизу нулём.
    col -= vec3(ring(ray, pos, 1.03, 11.0) * 2.0);
    col = max(col, vec3(0.0));

    // --- Слой 3: оранжево-белые лучи на кольце c ≈ 0.96 (s3) ---
    if (enable_ring_rays)
    {
        float s3 = ring_ray_noise(
            ray, pos, 0.96, 1.0, mr, t, seed_shift * 0.11);
        col += mix(
            vec3(1.0, 0.6, 0.1),
            vec3(1.0, 0.95, 1.0),
            pow(max(s3, 0.0), 3.0)) * s3;
    }

    // --- Слой 4: цветной шум за ядром (c >= 0.81, s4) ---
    // Как и в оригинале: та же матрица mr и статичный anim=0.
    float zero = sphere_zero(ray, pos, 0.9);
    if (enable_space_noise && (zero > 0.0))
    {
        vec4 s4 = noise_space(
            ray, pos, 100.0, mr, 0.05,
            vec3(1.0, 2.0, 4.0) + seed_shift, 0.0);
        s4.x = pow(max(s4.x, 0.0), 3.0);
        vec3 space_tint = mix(
            mix(vec3(1.0, 0.0, 0.0), vec3(0.0, 0.0, 1.0), s4.y * 1.9),
            vec3(0.9, 1.0, 0.1),
            s4.w * 0.75);
        col += space_tint * s4.x * pow(max(s4.z * 2.5, 0.0), 3.0) * 0.2 * zero;
    }

    col = max(col, vec3(0.0)) * intensity;
    COLOR = vec4(clamp(col, 0.0, 1.0), 1.0);
}
