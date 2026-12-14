shader_type canvas_item;

// ============================================================================
// Фрактальный портал Dark Space — ПЕРЕХОД С ВСАСЫВАНИЕМ ТЕКУЩЕГО КАДРА.
//
// Расширение assets/shaders/fractal_portal.gdshader (алгоритм владельца из
// docs/ref-fractal-portal.glsl.txt): тот же туннель Менгера со светящимся
// орбом, но поверх него появляется «всасывание» уже отрисованного экрана
// (hint_screen_texture) в синий портал.
//
// Идея перехода (absorb — единственный «сюжетный» параметр):
//   absorb = 0 → на экране ровно исходный кадр (screen_tex как есть), портал
//                не считается вовсе (отдельная ветвь без марша, 0 шагов);
//   absorb = 0..1 → кадр закручивается воронкой вокруг орба портала,
//                сжимается, растягивается в горловину, распадается
//                дизеринг-кромкой и втягивается в портал;
//   absorb = 1 → чистый портал (результат от screen_tex не зависит).
// Обратный переход (портал → новый экран) — это absorb 1→0: под оверлеем
// уже новый кадр, и он «выныривает» из портала. Пока absorb = 1, сцену под
// оверлеем можно менять незаметно: на выводе это никак не отражается.
//
// Как устроено всасывание (подробно — docs/portal-transition-shader.md):
//  1. Центр воронки: по умолчанию проецируется в экран реальный центр орба
//     (portal_center = отрицательный → авто); можно задать вручную в UV.
//  2. Полярная воронка (inverse mapping — что семплировать из screen_tex для
//     пикселя экрана):
//         r  = |uv - c| / R_угла,  th = atan(d.y, d.x)
//         s  = 1 - SHRINK_MAX * warp_strength * absorb      (сжатие картинки)
//         q  = 1 + FUNNEL_DEPTH * warp_strength * absorb    (изгиб воронки)
//         r' = (r / s)^q                                    (радиус источника)
//         th' = th - swirl * absorb * (SWIRL_CORE +
//                SWIRL_OUTER / (1 + SWIRL_FALLOFF * r))      (закрутка)
//     q > 1 даёт воронку: центр кадра сильно увеличен (горловина), а край
//     сжат в кольцо у раструба; s < 1 затягивает весь кадр в глубь портала.
//  3. Хроматическая аберрация: R и B семплятся с чуть разными s и углом
//     (3 выборки screen_tex на пиксель, G — общая).
//  4. Экран перегревается у горловины и холодеет в палитру портала.
//  5. «Пасть» портала: круглая маска радиуса g(absorb) = EDGE_START *
//     (1 - absorb)^EDGE_POW с дизеринг-кромкой (Байер 4×4 + зерно). Внутри
//     маски — искажённый экран, снаружи — портал; на кромке светится ореол.
//  6. В самом конце (absorb → 1) маска и ореол гарантированно обнуляются,
//     поэтому absorb = 1 — это вывод fractal_portal.gdshader (проверено:
//     расхождение ≤ 1/255 на ~0.02% пикселей — округление 8 бит).
//
// Альфа: COLOR.a = intensity. При absorb = 0 и intensity = 1 оверлей
// полностью заменяет собой экран (выход = screen_tex), поэтому переход
// стартует и заканчивается без щелчка (проверено: 0 отличий от кадра сцены).
//
// Производительность: при absorb > 0 — до quality шагов марша (столько же
// map(), сколько в fractal_portal.gdshader) + 3 выборки screen_tex + несколько
// трансцендентных функций на пиксель (pow/exp/atan). При absorb = 0 марш не
// выполняется совсем. На RDP/ANGLE рекомендуются quality = 1–2.
//
// Совместимость с WarpOverlay.cs: те же имена progress/intensity/resolution/
// quality/speed/exposure/portal_tint/seed; новые — absorb и опциональные.
// ============================================================================

uniform vec2 resolution = vec2(640.0, 480.0);
uniform int quality : hint_range(1, 4) = 2;
uniform float speed : hint_range(0.0, 4.0) = 1.0;
uniform float exposure : hint_range(0.0, 4.0) = 1.0;
uniform vec3 portal_tint = vec3(1.0);
uniform float seed = 0.0;
uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float intensity : hint_range(0.0, 1.0) = 1.0;
uniform float phase_offset = 0.0;
uniform float time_override = -1.0;

// Текущий кадр под оверлеем (game / menu). filter_linear нужен для гладкого
// растяжения при всасывании; repeat_disable — чтобы край экрана растягивался
// в полосы, а не зацикливался.
uniform sampler2D screen_tex : hint_screen_texture, filter_linear, repeat_disable;

// 0 — исходный кадр как есть, 1 — чистый портал, между — всасывание.
uniform float absorb : hint_range(0.0, 1.0) = 0.0;
// Сила искажения (сжатие + воронка). 0 — экран не искажается, только
// растворяется круглой «пастью» (graceful degradation).
uniform float warp_strength : hint_range(0.0, 1.5) = 1.0;
// Закрутка кадра вокруг центра воронки (радианы при absorb = 1 у центра).
uniform float swirl : hint_range(-6.0, 6.0) = 1.8;
// Центр воронки в UV (0..1). Отрицательная любая компонента → авто: проекция
// светящегося орба портала на экран (следует за ним по мере полёта).
uniform vec2 portal_center = vec2(-1.0, -1.0);
// Яркость всасываемого кадра (1 — как в сцене).
uniform float feed_brightness : hint_range(0.0, 2.0) = 1.0;
// Сила дизеринг-растворения кромки «пасти» (0 — гладкая, 1 — рваная).
uniform float dissolve_edges : hint_range(0.0, 1.0) = 0.5;

// ---- Константы портала (как в fractal_portal.gdshader) --------------------
const int MARCH_STEPS_Q1 = 20;
const int MARCH_STEPS_Q2 = 32;
const int MARCH_STEPS_Q3 = 44;
const int MARCH_STEPS_Q4 = 50;
const int MARCH_STEPS_MAX = 50;
const float MARCH_MAX_DIST = 50.0;
const float ORB_RADIUS = 0.01;

// ---- Константы всасывания -------------------------------------------------
const float SHRINK_MAX = 0.94;     // сжатие кадра к absorb=1 (при warp_strength=1)
const float SHRINK_FLOOR = 0.04;   // предел сжатия (защита от деления на ~0)
const float FUNNEL_DEPTH = 1.0;    // прирост показателя воронки q к absorb=1
const float SWIRL_CORE = 0.22;     // закрутка, общая для всего кадра
const float SWIRL_OUTER = 1.28;    // добавка закрутки у центра (спадает к краю)
const float SWIRL_FALLOFF = 2.4;   // скорость спада закрутки к краю
const float CHROMA_SPLIT = 0.032;  // расхождение масштаба R/B при absorb=1
const float CHROMA_TWIST = 0.05;   // расхождение угла R/B при absorb=1
const float EDGE_START = 1.16;     // стартовый радиус «пасти» (> угла экрана = 1)
const float EDGE_POW = 1.5;        // скорость схлопывания «пасти»
const float EDGE_SOFT = 0.055;     // полуширина размытия кромки
const float DISSOLVE_AMOUNT = 0.09; // амплитуда шумового смещения кромки
const float RIM_FALLOFF = 16.0;    // скорость спада ореола от кромки
const float RIM_STRENGTH = 0.85;   // яркость ореола на кромке
const float CORE_FALLOFF = 4.2;    // компактность перегрева у горловины
const float CORE_BOOST = 1.05;     // добавка яркости в горловине
const float CORE_BLEACH = 0.55;    // выбеливание в цвет портала в горловине
const float TINT_AMOUNT = 0.5;     // холодный оттенок экрана к absorb=1

// Таблица Байера 4×4 (как в ps1_postprocess.gdshader) — упорядоченный дизеринг.
const float bayer[16] = float[16](
     0.0 / 16.0,  8.0 / 16.0,  2.0 / 16.0, 10.0 / 16.0,
    12.0 / 16.0,  4.0 / 16.0, 14.0 / 16.0,  6.0 / 16.0,
     3.0 / 16.0, 11.0 / 16.0,  1.0 / 16.0,  9.0 / 16.0,
    15.0 / 16.0,  7.0 / 16.0, 13.0 / 16.0,  5.0 / 16.0);

// ---- Портальные функции (1:1 с fractal_portal.gdshader) --------------------

vec3 path_P(float z)
{
    return vec3(cos(z * 0.05) * 16.0, cos(z * 0.1) * 8.0, z);
}

mat2 rot_R(float a)
{
    return mat2(vec2(cos(a), cos(a + 33.0)), vec2(cos(a + 11.0), cos(a)));
}

float orb(vec3 p, float T)
{
    vec3 q = path_P(p.z);
    vec3 center = vec3(
        q.x + sin(p.z * 0.4) * 0.4,
        q.y + sin(sin(p.z * 0.3) + T) * 0.5,
        5.0 + T + tan(cos(T * 0.2) * 0.5) * 3.2);
    return length(p - center);
}

float menger_layer(vec3 q, float s, float hole)
{
    vec3 p = abs(fract(q / s) * s - s * 0.5);
    float cross_d = min(max(p.x, p.y), min(max(p.y, p.z), max(p.x, p.z)));
    return cross_d - s / hole;
}

float fractal(vec3 q)
{
    float s = 4.0;
    float d = 9.0e9;
    s /= 1.0;
    d = min(d, menger_layer(q, s, 6.0));
    s /= 4.0;
    d = max(d, menger_layer(q, s, 3.5));
    return d;
}

float map(vec3 q, float T, inout float light)
{
    vec3 p = q;
    p.xy -= path_P(p.z).xy;
    p.y += 0.1;
    float s = max(1.0 - abs(p.x), 1.0 - abs(p.y));
    s = min(s, fractal(p));
    float o = orb(q, T) - ORB_RADIUS;
    s = min(s, o);
    light += 1.0 / max(o, 0.001);
    return min(o, max(-q.y - 5.35, s));
}

int march_steps()
{
    if (quality <= 1)
    {
        return MARCH_STEPS_Q1;
    }
    if (quality == 2)
    {
        return MARCH_STEPS_Q2;
    }
    if (quality == 3)
    {
        return MARCH_STEPS_Q3;
    }
    return MARCH_STEPS_Q4;
}

// ---- Вспомогательные функции всасывания -----------------------------------

// Хеш 2D → 0..1 (детерминированный «шумок» для зерна кромки).
float hash12(vec2 p)
{
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

// Упорядоченный дизеринг Байера 4×4 в координатах пикселя (0..~0.94).
float bayer4(vec2 px)
{
    int bx = int(mod(floor(px.x), 4.0));
    int by = int(mod(floor(px.y), 4.0));
    return bayer[by * 4 + bx];
}

// Экранная UV-позиция центра орба портала: та же камера и базис, что в
// fragment() портала; орб проецируется через перспективу и обратную матрицу
// R(a) (a = sin(T*0.2)*0.3, |a| <= 0.3 — матрица обратима, det ~ cos^2(a)).
vec2 orb_screen_uv(float T, float aspect)
{
    float cz = 5.0 + T + tan(cos(T * 0.2) * 0.5) * 3.2;
    vec3 q = path_P(cz);
    vec3 c = vec3(
        q.x + sin(cz * 0.4) * 0.4,
        q.y + sin(sin(cz * 0.3) + T) * 0.5,
        cz);
    vec3 ro = path_P(T);
    vec3 Z = normalize(path_P(T + 3.0) - ro);
    vec3 X = normalize(vec3(Z.z, 0.0, -Z.x));
    vec3 Y = cross(X, Z);
    vec3 d = c - ro;
    float dz = dot(d, Z);
    if (abs(dz) < 0.001)
    {
        return vec2(0.5);
    }
    // Координаты луча rc = (x, y) в базисе камеры: d/dist = Z - X*rc.x + Y*rc.y.
    vec2 rc = vec2(-dot(d, X) / dz, dot(d, Y) / dz);
    float a = sin(T * 0.2) * 0.3;
    mat2 Rm = rot_R(a);
    float det = (Rm[0][0] * Rm[1][1]) - (Rm[1][0] * Rm[0][1]);
    vec2 coord = vec2(
        Rm[1][1] * rc.x - Rm[0][1] * rc.y,
        Rm[0][0] * rc.y - Rm[1][0] * rc.x) / det;
    // coord = (UV - .5) * vec2(aspect, 1).
    return clamp(coord / vec2(aspect, 1.0) + 0.5, vec2(0.08), vec2(0.92));
}

void fragment()
{
    float a = clamp(absorb, 0.0, 1.0);
    float out_alpha = clamp(intensity, 0.0, 1.0);
    vec3 col;

    // Godot не разрешает return в fragment(), поэтому две ветви:
    //  - absorb = 0: кадр как есть, без марша и без искажений (дешёвый путь);
    //  - absorb > 0: портал + всасывание.
    if (a <= 0.0005)
    {
        col = texture(screen_tex, SCREEN_UV).rgb * feed_brightness;
    }
    else
    {
        float aspect = resolution.x / max(resolution.y, 1.0);
        float time = (time_override >= 0.0) ? time_override : (TIME + phase_offset);
        float T = (time * speed * 6.0) + (progress * 18.0) + (seed * 37.0);

        // ---- Портал (как в fractal_portal.gdshader) -------------------------
        vec3 ro = path_P(T);
        vec3 Z = normalize(path_P(T + 3.0) - ro);
        vec3 X = normalize(vec3(Z.z, 0.0, -Z.x));
        vec2 coord = (UV - 0.5) * vec2(aspect, 1.0);
        vec2 rc = rot_R(sin(T * 0.2) * 0.3) * coord;
        vec3 D = vec3(rc, 1.0) * mat3(-X, cross(X, Z), Z);

        int steps = march_steps();
        float d = 0.0;
        float light = 0.0;
        vec4 o = vec4(0.0);
        for (int i = 0; i < MARCH_STEPS_MAX; i++)
        {
            if (i >= steps || d >= MARCH_MAX_DIST)
            {
                break;
            }
            vec3 p = ro + D * d;
            float s = 0.01 + (0.65 * abs(map(p, T, light)));
            d += s;
            o += (vec4(2.0, 10.0, 4.0, 0.0) / s) + (60.0 * vec4(2.0, 1.0, 8.0, 0.0) * (light / d));
        }
        vec3 portal = tanh(o.rgb * o.rgb / 4.0e8);
        portal *= exposure * portal_tint * (1.0 + (0.35 * progress * progress));
        vec3 portal_col = clamp(portal, 0.0, 1.0);

        // ---- Геометрия воронки ----------------------------------------------
        // Центр: авто = проекция орба, иначе явный portal_center (UV).
        vec2 center = portal_center;
        if (center.x < 0.0 || center.y < 0.0)
        {
            center = orb_screen_uv(T, aspect);
        }

        vec2 half_ext = vec2(aspect * 0.5, 0.5);
        float r_corner = length(half_ext);          // радиус угла экрана в coord-единицах
        vec2 inv_aspect = vec2(1.0 / aspect, 1.0);
        vec2 diff = (UV - center) * vec2(aspect, 1.0);
        float r = length(diff) / r_corner;          // 0 в центре, 1 в углах кадра
        float th = atan(diff.y, diff.x);
        float th_base = th - (swirl * a * (SWIRL_CORE + SWIRL_OUTER / (1.0 + SWIRL_FALLOFF * r)));

        // Сжатие кадра и показатель воронки (при a=0 оба = 1 — тождество).
        float warp = max(warp_strength, 0.0);
        float s_scale = max(1.0 - SHRINK_MAX * warp * a, SHRINK_FLOOR);
        float q_pow = 1.0 + FUNNEL_DEPTH * warp * a;

        // Хроматическая аберрация: R и B — с разным масштабом и углом.
        float ca_scale = CHROMA_SPLIT * a;
        float ca_twist = CHROMA_TWIST * a;

        float rr_r = pow(r / (s_scale * (1.0 - ca_scale)), q_pow);
        float rr_g = pow(r / s_scale, q_pow);
        float rr_b = pow(r / (s_scale * (1.0 + ca_scale)), q_pow);

        float th_r = th_base + ca_twist;
        float th_b = th_base - ca_twist;

        vec2 uv_g = center + vec2(cos(th_base), sin(th_base)) * (rr_g * r_corner) * inv_aspect;
        vec2 uv_r = center + vec2(cos(th_r), sin(th_r)) * (rr_r * r_corner) * inv_aspect;
        vec2 uv_b = center + vec2(cos(th_b), sin(th_b)) * (rr_b * r_corner) * inv_aspect;

        vec3 scr = vec3(
            texture(screen_tex, uv_r).r,
            texture(screen_tex, uv_g).g,
            texture(screen_tex, uv_b).b) * feed_brightness;

        // ---- Перегрев горловины и холодный оттенок портала ------------------
        float core = a * exp(-r * r * CORE_FALLOFF / (0.25 + 0.75 * a));
        scr = mix(scr, vec3(0.72, 0.90, 1.0), clamp(core * CORE_BLEACH, 0.0, 1.0));
        scr *= 1.0 + core * CORE_BOOST;
        scr *= mix(vec3(1.0), vec3(0.66, 0.80, 1.05), a * TINT_AMOUNT);

        // ---- «Пасть» портала: маска экрана с дизеринг-кромкой ---------------
        float g = EDGE_START * pow(1.0 - a, EDGE_POW);
        float soft = EDGE_SOFT * (1.0 - 0.35 * dissolve_edges);
        float b = bayer4(FRAGCOORD.xy) - 0.5;
        float grain = hash12(floor(FRAGCOORD.xy * 0.5) + vec2(seed * 91.0, floor(time * 15.0) * 13.0)) - 0.5;
        float n = ((b * 0.75) + (grain * 0.5)) * dissolve_edges * DISSOLVE_AMOUNT * (0.3 + a);
        float mask = 1.0 - smoothstep(g - soft, g + soft, r + n);

        // В самом конце гарантированно чистый портал (mask = 0, ореол = 0).
        float pure = smoothstep(0.95, 1.0, a);
        mask = clamp(mask, 0.0, 1.0) * (1.0 - pure);

        col = mix(portal_col, scr, mask);

        // ---- Ореол на кромке: свет портала «протекает» на экран и обратно ---
        float rim = exp(-abs(r - g) * RIM_FALLOFF) * smoothstep(0.02, 0.22, a) * (1.0 - pure);
        vec3 rim_tint = (portal_col * 0.7) + (vec3(0.45, 0.75, 1.0) * 0.55);
        col += rim_tint * rim * (0.35 + 0.65 * a) * RIM_STRENGTH;
    }

    COLOR = vec4(clamp(col, 0.0, 1.0), out_alpha);
}
