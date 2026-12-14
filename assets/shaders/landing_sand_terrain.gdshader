shader_type canvas_item;
render_mode blend_mix;

// Dark Space — полноэкранный процедурный ландшафт песчаной/пустынной планеты
// (фон посадки/спуска, skybox-сцена, загрузочный экран, «ледяная пустыня»;
//  НЕ шейдер планеты в космосе — для сферы в полёте используется barren_planet.gdshader).
//
// Источник: референс владельца проекта «sandy/desert planet surface» (Shadertoy-реймарч дюн +
// ветровая рябь песка + пыль), docs/ref-sand-terrain.glsl.txt (docs/ref-barren-terrain.glsl.txt —
// стиль оформления полноэкранных landing_* шейдеров). Перенесённые формулы:
//   path(z) = vec2(4*sin(z*0.1), 0); surfFunc(p): p/=2.5, 3 слоя value-noise n2D:
//     layer1 = smoothstep(0, 1.05, n2D(q*0.2)*2 - 0.5)*0.7
//     layer2 = smoothstep(0.2, 1, (1 - abs(n2D(q*0.275) - 0.5)*2)^2)*0.25
//     layer3 = n2D(q*1.5)*0.05
//   map(p) = p.y + (0.5 - surfFunc(p))*2; raymarch t += h; FAR = 80;
//   нормаль — конечные разности; sandL/sand — 2 повёрнутых слоя ряби (pi/18 и -pi/20)
//     с warp q.y += (gradN2D(q*k) - 0.5)*0.05, волной grad() и кросс-узором
//     sin(q*12 - cos(q.yx*12)), смешанные через smoothstep(0.1, 0.9, gradN2D(q*4));
//   fBm = gradN2D(p)*0.57 + gradN2D(2p)*0.28 + gradN2D(4p)*0.15;
//   свет: тёплый mix((1,.95,.7) -> (.9,.6,.4)) по fbm(sp.xz*16), затемнение по fbm(sp.xz*32),
//     зерно hash(floor(sp*96)); небо: градиент (.8,.7,.5)->(.4,.6,.9) + свечение солнца pow16/pow32;
//   туман по дистанции; sun scattering pow(sd,16) (в порте 0.15 вместо 0.45 — иначе дымка выгорает);
//   камера: x = path(z), z = t*2 + start_z (по умолчанию 14), y = высота поверхности + cam_height,
//     взгляд вперёд-вниз, FOV = pi/2.5; пост: экспозиция, gamma sqrt, виньетка.
//
// Адаптация под Godot 4.7.2 Compatibility/ANGLE (RDP, PS1 640x480):
//   - нет iChannel/iMouse/TAA/текстур: n2D — value-noise на fract(sin)-хэшах, gradN2D — gradient noise
//     на hash22 из референса; рябь и туман полностью процедурные; всё в 2D-координатах xz;
//   - raymarch: 96 шагов -> 32 / 48 / 64 для quality = 1 / 2 / 3 (переопределяется iterations_override,
//     8..96); FAR = 80; шаг t += max(h, 0.05*t*smoothstep(24, 40, t)) — t += h референса вблизи
//     и ускорение только вдали, чтобы пологие лучи у горизонта успевали за 32–64 шага; порог
//     попадания 0.0015*(t*0.125 + 1); не попавшие лучи ниже горизонта = цвет пыльной дымки;
//   - нормаль: 4 тапа (тетраэдр) вместо 6, eps растёт с дистанцией;
//   - мягкая тень: 24 шага -> 4 / 8 / 12 (quality 1/2/3), k = 6; можно выключить use_shadows;
//   - AO: 5 тапов -> 0 / 3 / 5 (quality 1/2/3); можно выключить use_ao;
//   - getMist (24 шага noise3D) заменён аналитическим туманом по дистанции (smoothstep + exp) с
//     модуляцией 2–4 выборками 2D value-noise — тяжёлого 3D-шума и объёмного марша нет; рампа
//     тумана 0..0.68 от t/FAR (вместо 0..0.95), чтобы дальние гребни и промахи за FAR сходились
//     по цвету; сам туман охристый, а не почти белый; sun scattering 0.15 (в референсе 0.45);
//     тонемапа нет — прямая экспозиция + sqrt, чтобы пески не мылились;
//   - рябь: оба слоя sandL с warp сохранены; второй sandL (поворот pi/12, масштаб 1.25) считается
//     только при quality >= 2; на quality = 1 остаётся один sandL (2 слоя ряби); рябь затухает с
//     дистанцией 5..20 ед. и за пределами не вычисляется; bump — аналитическая производная волны
//     grad() (а не дополнительные вызовы 3D-градиентного шума); фаза ряби медленно дрейфует
//     (ripple_flow, по умолчанию очень слабо);
//   - fBm цвета: 2–3 октавы (quality), пыль: 2/3/4 выборки n2D, небо — без шума.
//
// Бюджет шумовых выборок на пиксель (1 n2D или 1 gradN2D = 1 выборка):
//   quality=1: марш <= 32x3 = 96; нормаль 12; тень 4x3 = 12; AO 0; рябь 2 gradN2D; цвет 3; пыль 2; камера 3.
//              Shade без марша/тени/AO: 12+2+3+2+3 = 22; с тенью ~ 34 + марш (типично ~ 80–130).
//   quality=2: марш <= 48x3 = 144 (типичное попадание 15–30 шагов = 45–90); нормаль 12; тень 8x3 = 24;
//              AO 3x3 = 9; рябь 5 gradN2D; цвет 4 gradN2D; пыль 3 n2D; камера 3 n2D.
//              Shade-часть без марша/тени/AO: 12+5+4+3+3 = 27 выборок (цель <= 20–30 выполнена);
//              с тенью и AO ~ 60 + марш: типично ~ 105–150, худший случай (дальний луч, 48 шагов) ~ 204.
//   quality=3: марш <= 64x3 = 192; нормаль 12; тень 12x3 = 36; AO 5x3 = 15; рябь 5; цвет 6; пыль 4; камера 3.
//              Shade без марша/тени/AO: 30; с тенью/AO ~ 81 + марш (типично ~ 135–200, худший ~ 273).
//   Небо: 3 n2D (только высота камеры). Референс в худшем случае делал 96 шагов + 6 нормалей + 24 тени +
//   5 AO + 24 шага noise3D-тумана + bump fbm, т.е. порт в 2–3 раза дешевле на ground-пикселе.
//   Для RDP рекомендуется quality = 1..2 и SubViewport 320x240 (растянутый на экран), либо 640x480.
//
// Использование: ColorRect на весь экран (CanvasLayer / Control) с ShaderMaterial; никаких текстур не нужно.
//   resolution = размер вьюпорта в пикселях (обязательно обновить при изменении размера / SubViewport);
//   seed — сдвиг дюн/ряби/пыли (детерминированный, камера идёт по тому же пути);
//   speed — множитель времени (0 останавливает полёт и дрейф ряби — удобно для скриншотов);
//   start_z — смещение старта камеры вдоль path(z) (по умолчанию 14 — сразу выразительная дюна);
//   time_override >= 0 — фиксированное время в секундах (детерминированные кадры), -1 — TIME*speed;
//   quality 1..3 — качество (шаги, тени, AO, слои ряби, октавы цвета, выборки пыли);
//   iterations_override > 0 — ручное число шагов марша (8..96).
// Цвета линейные (без source_color): на выходе экспозиция, gamma sqrt — COLOR уже sRGB.

uniform vec2 resolution = vec2(640.0, 480.0);
uniform float seed = 0.0;
uniform float speed = 1.0;
uniform float start_z : hint_range(0.0, 80.0) = 14.0; // стартовая точка камеры на path(z) (t = 0)
uniform int quality : hint_range(1, 3) = 2;
uniform int iterations_override = 0; // 0 — авто (32/48/64); >0 — ручное число шагов (8..96)
uniform float time_override = -1.0;  // >=0 — фиксированное время, -1 — TIME*speed
uniform float exposure : hint_range(0.2, 4.0) = 1.05;

uniform vec3 sun_dir = vec3(0.30, 0.22, 0.93);            // направление НА солнце (справа-впереди, низко)
uniform vec3 sun_color = vec3(1.00, 0.85, 0.58);         // тёплый свет (референс: (1,.95,.7))
uniform vec3 sun_deep_color = vec3(0.95, 0.55, 0.30);    // глубокий оранжевый (референс: (.9,.6,.4))
uniform vec3 sand_light = vec3(0.93, 0.72, 0.42);        // светлый песок
uniform vec3 sand_dark = vec3(0.62, 0.40, 0.20);         // тёмный (влажный/рудоносный) песок
uniform vec3 sky_horizon = vec3(0.88, 0.72, 0.46);       // горизонт (референс: (.8,.7,.5), чуть теплее)
uniform vec3 sky_zenith = vec3(0.28, 0.48, 0.86);        // зенит (референс: (.4,.6,.9), чуть глубже)
uniform vec3 ambient_color = vec3(0.24, 0.25, 0.34);     // небесная подсветка тени
uniform vec3 fog_color = vec3(0.68, 0.49, 0.30);         // тёплая пыльная дымка (охристая, темнее неба)
uniform float fog_density : hint_range(0.0, 2.0) = 1.08;
uniform float cam_height : hint_range(0.6, 4.0) = 1.45;  // высота камеры над поверхностью (референс 1.2)
uniform float look_down : hint_range(0.0, 0.6) = 0.11;   // наклон взгляда вниз (доля от LOOK_AHEAD)
uniform float ripple_scale : hint_range(0.25, 2.0) = 1.0;
uniform float ripple_flow : hint_range(0.0, 2.0) = 0.25; // скорость дрейфа фазы ряби
uniform float bump_strength : hint_range(0.0, 0.2) = 0.045;
uniform bool use_ripples = true;
uniform bool use_shadows = true;
uniform bool use_ao = true;

const float FAR = 80.0;
// PI и TAU — встроенные константы Godot Shading Language (переопределять нельзя).
const float LOOK_AHEAD = 8.0;
const float CAM_Z_SPEED = 2.0;      // z камеры = время * 2 (как в референсе)
const float CAM_PATH_AMP = 4.0;     // path(z).x = 4*sin(z*0.1)
const float WARP_AMOUNT = 0.05;
const float RIPPLE_FREQ = 80.0;
const float SAND_ROT45 = 0.70710678;

// ---------------------------------------------------------------------------------------------
// Хэши и шум (формулы владельческого референса)
// ---------------------------------------------------------------------------------------------

// hash(p) = fract(sin(dot(p, vec3(21.71, 157.97, 113.43))) * 45758.5453)
float sd_hash(vec3 p)
{
    return fract(sin(dot(p, vec3(21.71, 157.97, 113.43))) * 45758.5453);
}

// hash22(p) = fract(vec2(2097152, 262144) * sin(dot(p, vec2(113, 1)))) * 2 - 1
vec2 sd_hash22(vec2 p)
{
    return fract(vec2(2097152.0, 262144.0) * sin(dot(p, vec2(113.0, 1.0)))) * 2.0 - 1.0;
}

// n2D(p): билинейный value-noise через sin-хэш углов (4 «синуса» на выборку).
float sd_n2d(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    float base = dot(i, vec2(1.0, 113.0));
    vec4 h = fract(sin(mod(vec4(0.0, 1.0, 113.0, 114.0) + base, TAU)) * 43758.5453);
    return mix(mix(h.x, h.y, u.x), mix(h.z, h.w, u.x), u.y);
}

// gradN2D(p): градиентный шум (4 вызова hash22 + квинтическая интерполяция), результат 0..1.
float sd_grad_noise(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    float a = dot(sd_hash22(i), f);
    float b = dot(sd_hash22(i + vec2(1.0, 0.0)), f - vec2(1.0, 0.0));
    float c = dot(sd_hash22(i + vec2(0.0, 1.0)), f - vec2(0.0, 1.0));
    float d = dot(sd_hash22(i + vec2(1.0, 1.0)), f - vec2(1.0, 1.0));
    float v = mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
    return v * 0.5 + 0.5;
}

// fBm референса: веса 0.57 / 0.285 / 0.1425 (0.57, 0.28, 0.15); octaves = 1..3.
float sd_fbm(vec2 p, int octaves)
{
    float v = 0.0;
    float amp = 0.57;
    vec2 q = p;
    for (int i = 0; i < 3; i++)
    {
        if (i >= octaves)
        {
            break;
        }

        v += amp * sd_grad_noise(q);
        q = (q * 2.03) + vec2(13.7, 7.1);
        amp *= 0.5;
    }

    return v;
}

// grad(x, offs) референса: w = |fract(x/2pi + offs - 0.25) - 0.5|*2;
// w2 = clamp(w*w*(-1 + 2w), 0, 1); mix(smoothstep(0, 1, w), w2, 0.15) — значение 0..1.
// Здесь же аналитическая производная по x (x — фаза в радианах):
// x: значение 0..1; y: d(value)/dx. Нужна для bump-ряби без повторных вызовов sand().
vec2 sd_grad_wave_d(float x, float offs)
{
    float s = fract((x / TAU) + offs - 0.25);
    float w = abs(s - 0.5) * 2.0;
    float w2_raw = w * w * (-1.0 + 2.0 * w);
    float w2 = clamp(w2_raw, 0.0, 1.0);
    float sm = smoothstep(0.0, 1.0, w);
    float val = mix(sm, w2, 0.15);

    float dw = (s > 0.5) ? 2.0 : -2.0;
    float d_sm = 6.0 * w * (1.0 - w);
    float d_w2 = (w2_raw > 0.0 && w2_raw < 1.0) ? ((6.0 * w * w) - (2.0 * w)) : 0.0;
    float deriv = mix(d_sm, d_w2, 0.15) * dw / TAU;
    return vec2(val, deriv);
}

// ---------------------------------------------------------------------------------------------
// Рельеф дюн: 3 слоя value-noise (surfFunc референса)
// ---------------------------------------------------------------------------------------------

float sd_surf(vec2 p)
{
    // Сдвиг по seed — в координатах q (после /2.5), чтобы дюны двигались, а не камера.
    vec2 q = (p / 2.5) + vec2(seed * 13.7, seed * 7.3);

    // Слой 1: крупные дюны, smoothstep(0, 1.05, 2n - 0.5).
    float l1 = smoothstep(0.0, 1.05, (sd_n2d(q * 0.2) * 2.0) - 0.5);

    // Слой 2: гребни «шахматкой» (1 - |2n - 1|)^2.
    float n2 = sd_n2d((q * 0.275) + vec2(31.7, 17.3));
    float ridge = 1.0 - abs((n2 * 2.0) - 1.0);
    float l2 = smoothstep(0.2, 1.0, ridge * ridge);

    // Слой 3: мелкая рябь рельефа.
    float l3 = sd_n2d((q * 1.5) + vec2(5.1, 9.7));

    return (l1 * 0.7) + (l2 * 0.25) + (l3 * 0.05);
}

// Высота поверхности: (surfFunc - 0.5)*2.
float sd_height(vec2 xz)
{
    return (sd_surf(xz) - 0.5) * 2.0;
}

// Карта сцены референса: p.y + (0.5 - surfFunc)*2.
float sd_map(vec3 p)
{
    return p.y + ((0.5 - sd_surf(p.xz)) * 2.0);
}

// Нормаль по 4 конечным разностям (тетраэдральная схема; в референсе 6 тапов).
vec3 sd_normal(vec3 p, float t)
{
    float e = max(0.012, 0.0015 * t);
    const vec2 k = vec2(1.0, -1.0);
    return normalize(
        (k.xyy * sd_map(p + (k.xyy * e))) +
        (k.yyx * sd_map(p + (k.yyx * e))) +
        (k.yxy * sd_map(p + (k.yxy * e))) +
        (k.xxx * sd_map(p + (k.xxx * e))));
}

// ---------------------------------------------------------------------------------------------
// Ветровая рябь песка (sandL/sand референса) + аналитический градиент для bump
// ---------------------------------------------------------------------------------------------

// Один слой ряби: две повёрнутые на pi/18 и -pi/20 волны с warp, кросс-узором и смешиванием.
// p — уже повёрнутые/масштабированные координаты (см. sd_sand).
// Возвращает vec3(высота 0..1, d/dp.x, d/dp.y); производная кросс-узора отброшена (он низкочастотный).
vec3 sd_sand_l(vec2 p, float flow)
{
    // R(pi/18): c = cos(10°), s = sin(10°)
    const float C1 = 0.984807753;
    const float S1 = 0.173648178;
    // R(-pi/20): c = cos(-9°), s = sin(-9°)
    const float C2 = 0.987688341;
    const float S2 = -0.156434465;

    // Слой A: поворот pi/18, warp по градиентному шуму, волна grad(q.y*80), кросс-узор.
    vec2 q1 = vec2((C1 * p.x) - (S1 * p.y), (S1 * p.x) + (C1 * p.y));
    q1.y += (sd_grad_noise((q1 * 2.0) + vec2(3.1, 7.3)) - 0.5) * WARP_AMOUNT;
    vec2 gw1 = sd_grad_wave_d((q1.y * RIPPLE_FREQ) + flow, 0.0);
    float a2_1 = dot(sin((q1 * 12.0) - cos(q1.yx * 12.0)), vec2(0.25)) + 0.5;
    float a1_1 = 1.0 - a2_1;

    // Слой B: поворот -pi/20, свой warp, волна grad(q.y*80, offs), свой кросс-узор.
    vec2 q2 = vec2((C2 * p.x) - (S2 * p.y), (S2 * p.x) + (C2 * p.y));
    q2.y += (sd_grad_noise((q2 * 2.0) + vec2(7.7, 1.9)) - 0.5) * WARP_AMOUNT;
    vec2 gw2 = sd_grad_wave_d((q2.y * RIPPLE_FREQ) + flow, 0.5);
    float a2_2 = dot(sin((q2 * 12.0) - cos(q2.yx * 12.0)), vec2(0.25)) + 0.5;
    float a1_2 = 1.0 - a2_2;

    // c = 1 - (1 - g1*a1)*(1 - g2*a2)
    float val = 1.0 - ((1.0 - (gw1.x * a1_1)) * (1.0 - (gw2.x * a2_2)));

    // d/dq.y: производная волны (gw.y) * частота * кросс-вес * вклад соседнего слоя.
    float d1 = gw1.y * RIPPLE_FREQ * a1_1 * (1.0 - (gw2.x * a2_2));
    float d2 = gw2.y * RIPPLE_FREQ * a2_2 * (1.0 - (gw1.x * a1_1));
    vec2 g1 = vec2(-S1, C1) * d1;
    vec2 g2 = vec2(-S2, C2) * d2;
    return vec3(val, g1 + g2);
}

// sand(p) референса: p — мировые xz.
//   p = (p.y - p.x, p.x + p.y) * 0.7071 / 4;
//   смесь sandL(p) и sandL(rot2(pi/12) * p * 1.25) по smoothstep(0.1, 0.9, gradN2D(p*4)).
// Возвращает vec3(высота 0..1, d/dp.x, d/dp.y). При q <= 1 второй sandL не считается (RDP).
vec3 sd_sand(vec2 p, float flow, int q)
{
    const float M = SAND_ROT45 / 4.0;
    vec2 qp = vec2((p.y - p.x) * M, (p.x + p.y) * M);

    vec3 a = sd_sand_l(qp, flow);
    if (q <= 1)
    {
        // a.yz уже в системе qp; градиент по p получается той же матрицей M (см. ниже).
        vec2 gp_single = vec2(a.z - a.y, a.y + a.z) * M;
        return vec3(a.x, gp_single);
    }

    // Второй слой: поворот на pi/12 и масштаб 1.25.
    const float C12 = 0.965925826;
    const float S12 = 0.258819045;
    vec2 qr = vec2((C12 * qp.x) - (S12 * qp.y), (S12 * qp.x) + (C12 * qp.y)) * 1.25;
    vec3 b = sd_sand_l(qr, flow);
    float w = smoothstep(0.1, 0.9, sd_grad_noise((qp * 4.0) + vec2(11.3, 4.9)));

    // Градиент b в системе qp: (1/1.25)^-1 * R12^T * grad(qr) = 1.25 * R12^T * b.yz.
    vec2 gb = vec2((C12 * b.y) + (S12 * b.z), (-S12 * b.y) + (C12 * b.z)) * 1.25;
    vec2 gq = mix(a.yz, gb, w);

    // qp = M * (R45 * p), матрица M симметрична: grad_p = M * grad_qp.
    vec2 gp = vec2(gq.y - gq.x, gq.x + gq.y) * M;
    return vec3(mix(a.x, b.x, w), gp);
}

// ---------------------------------------------------------------------------------------------
// Тени, AO, туман, небо
// ---------------------------------------------------------------------------------------------

// Мягкая тень референса (k=6), сокращённое число шагов (4/8/12 вместо 24).
float sd_soft_shadow(vec3 ro, vec3 rd, float mint, float maxt, float k, int steps)
{
    float res = 1.0;
    float t = mint;
    for (int i = 0; i < 12; i++)
    {
        if (i >= steps)
        {
            break;
        }

        float h = sd_map(ro + (rd * t));
        res = min(res, (k * h) / t);
        t += clamp(h, 0.08, 1.5);
        if (res < 0.004 || t > maxt)
        {
            break;
        }
    }

    return clamp(res, 0.0, 1.0);
}

// AO по 3–5 пробам map() вдоль нормали (в референсе 5 тапов).
float sd_ao(vec3 pos, vec3 nor, int taps)
{
    float occ = 0.0;
    float sca = 1.0;
    for (int i = 0; i < 5; i++)
    {
        if (i >= taps)
        {
            break;
        }

        float h = 0.02 + (0.15 * float(i) / 4.0);
        float d = sd_map(pos + (nor * h));
        occ += (h - d) * sca;
        sca *= 0.9;
    }

    return clamp(1.0 - (2.4 * occ), 0.0, 1.0);
}

// Упрощённая пыль/дымка: 2–4 выборки 2D value-noise с дрейфом по ветру.
float sd_mist_dust(vec2 xz, float anim_t, int samples)
{
    vec2 q = (xz * 0.075) + vec2(seed * 4.1, seed * 1.7) + vec2(anim_t * 0.035, anim_t * 0.012);
    float v = 0.0;
    float amp = 0.56;
    float norm = 0.0;
    for (int i = 0; i < 4; i++)
    {
        if (i >= samples)
        {
            break;
        }

        v += amp * sd_n2d(q);
        norm += amp;
        q = (q * 2.17) + vec2(9.1, 3.7);
        amp *= 0.5;
    }

    return v / max(norm, 1e-4);
}

// Цвет пыльной дымки/дальнего тумана: тёплая база + sun scattering pow16*0.45 (референс).
vec3 sd_dust_color(vec3 rd, vec3 lgt, float dust)
{
    float sdr = max(dot(rd, lgt), 0.0);
    vec3 fc = mix(fog_color, mix(fog_color, sun_color, 0.55), 0.25 + (0.45 * pow(sdr, 3.0)));
    fc *= 0.84 + (0.24 * dust);
    // Sun scattering pow16 (в референсе *.45): ослаблено до *.15, чтобы дымка у солнца не выгорала в белый.
    fc += sun_color * pow(sdr, 16.0) * 0.15;
    return fc;
}

// Небо референса: градиент горизонт -> зенит + свечение солнца pow16/pow32 + маленький диск.
vec3 sd_sky(vec3 rd, vec3 lgt)
{
    float elev = max(rd.y, 0.0);
    vec3 col = mix(sky_horizon, sky_zenith, smoothstep(0.0, 0.55, elev));

    float sd = max(dot(rd, lgt), 0.0);
    // Тёплый ореол у горизонта в стороне солнца.
    col += vec3(1.00, 0.62, 0.32) * pow(sd, 4.0) * 0.12 * (1.0 - smoothstep(0.0, 0.50, elev));
    // Свечение pow16 / pow32 + тесный pow160 (как в референсе; интенсивности подобраны, чтобы небо
    // не выгорало в белый блин: при прямой гамме sqrt яркость > 1 клипуется).
    col += vec3(1.00, 0.68, 0.36) * pow(sd, 16.0) * 0.06;
    col += vec3(1.00, 0.82, 0.52) * pow(sd, 32.0) * 0.10;
    col += vec3(1.00, 0.92, 0.75) * pow(sd, 160.0) * 0.18;
    // Диск солнца (чуть ярче 1 — на выходе клипуется в белый; halo остаётся тёплым).
    col += vec3(1.00, 0.96, 0.86) * smoothstep(0.99935, 0.99968, sd) * 2.8;

    // Под горизонтом (промах луча вниз/дымка у горизонта) — та же пыль, что и вдали, а не «дыра».
    // Чем ниже смотрит луч, тем темнее охристая дымка (не плоское светлое «озеро»).
    if (rd.y < 0.0)
    {
        float hz = smoothstep(0.0, 0.025, -rd.y);
        float depth = smoothstep(-0.28, 0.0, rd.y);
        vec3 dust_col = sd_dust_color(rd, lgt, 0.55) * mix(0.80, 1.0, depth);
        col = mix(col, dust_col, hz);
    }

    return col;
}

// ---------------------------------------------------------------------------------------------
// Основной проход
// ---------------------------------------------------------------------------------------------

void fragment()
{
    vec2 res = max(resolution, vec2(1.0));
    // UV: (0,0) — левый верх; Y переворачиваем, чтобы верх кадра был +1 (небо), низ -1 (песок).
    vec2 ndc = ((UV * 2.0) - 1.0) * vec2(res.x / res.y, -1.0);

    float anim_t = (time_override >= 0.0) ? time_override : (TIME * speed);
    float flow = anim_t * ripple_flow * 2.0;

    // --- Камера: автопролёт вдоль дюнного пути path(z) = (4*sin(z*0.1), z) ---
    float zc = (anim_t * CAM_Z_SPEED) + start_z + (seed * 31.0);
    float px = CAM_PATH_AMP * sin(zc * 0.1);
    float cam_ground = sd_height(vec2(px, zc));
    float bob = 0.035 * sin(zc * 0.55);
    vec3 ro = vec3(px, cam_ground + cam_height + bob, zc);

    // Взгляд вперёд по траектории пути и чуть вниз; лёгкий крен на поворотах.
    float zl = zc + LOOK_AHEAD;
    float lx = CAM_PATH_AMP * sin(zl * 0.1);
    vec3 look_target = vec3(lx, ro.y - (LOOK_AHEAD * look_down), zl);
    vec3 fwd = normalize(look_target - ro);
    vec3 right = normalize(cross(fwd, vec3(0.0, 1.0, 0.0)));
    vec3 up = cross(right, fwd);
    float roll = 0.035 * sin((zc * 0.1) + 0.3);
    float cr = cos(roll);
    float sr = sin(roll);
    vec3 r_rolled = (right * cr) + (up * sr);
    vec3 u_rolled = (up * cr) - (right * sr);

    // FOV = pi/2.5 => focal = 1 / tan(pi/5).
    float focal = 1.0 / tan(PI / 5.0);
    vec3 rd = normalize((r_rolled * ndc.x) + (u_rolled * ndc.y) + (fwd * focal));

    // Солнце (направление НА солнце).
    float lgt_len = length(sun_dir);
    vec3 lgt = (lgt_len > 1e-4) ? (sun_dir / lgt_len) : normalize(vec3(0.30, 0.22, 0.93));

    // --- Параметры качества ---
    int iters = (quality <= 1) ? 32 : ((quality == 2) ? 48 : 64);
    if (iterations_override > 0)
    {
        iters = clamp(iterations_override, 8, 96);
    }

    int shadow_steps = (quality <= 1) ? 4 : ((quality == 2) ? 8 : 12);
    if (!use_shadows)
    {
        shadow_steps = 0;
    }

    int ao_taps = (quality <= 1) ? 0 : ((quality == 2) ? 3 : 5);
    if (!use_ao)
    {
        ao_taps = 0;
    }

    int big_oct = (quality <= 1) ? 2 : ((quality == 2) ? 2 : 3);
    int fine_oct = (quality <= 1) ? 1 : ((quality == 2) ? 2 : 3);
    int mist_samples = (quality <= 1) ? 2 : ((quality == 2) ? 3 : 4);

    // --- Реймарч рельефа ---
    float t_hit = -1.0;
    float t = 0.05;
    for (int i = 0; i < 96; i++)
    {
        if (i >= iters)
        {
            break;
        }

        vec3 p = ro + (rd * t);
        float h = sd_map(p);
        if (h < 0.0015 * ((t * 0.125) + 1.0))
        {
            t_hit = t;
            break;
        }

        // Шаг t += h как в референсе. Ускорять шаг у камеры (max(h, c*t)) нельзя: лучи перелетают
        // поверхность и дают террасы/оплывшие дюны. Поэтому пол шага включается только вдали
        // (t > 24..40): пологие лучи у горизонта успевают дойти до рельефа за 32–64 шага, а не
        // обрываются в дымке; вблизи геометрия дюн остаётся точной.
        float floor_step = 0.05 * t * smoothstep(24.0, 40.0, t);
        t += max(h, floor_step);
        if (t > FAR)
        {
            break;
        }
    }

    vec3 col;

    if (t_hit > 0.0)
    {
        vec3 p = ro + (rd * t_hit);

        // Нормаль (4 тапа) + bump ряби (аналитический градиент sand()).
        vec3 n = sd_normal(p, t_hit);

        // Рябь видна вблизи и в среднем плане; вдали не считается (экономия + меньше алиасинга).
        float rip_fade = 1.0 - smoothstep(5.0, 20.0, t_hit);
        float sand_v = 0.5;
        if (use_ripples && rip_fade > 0.004)
        {
            vec2 sand_p = (p.xz * ripple_scale) + vec2(seed * 17.3, seed * 5.9);
            vec3 sk = sd_sand(sand_p, flow, quality);
            sand_v = sk.x;
            vec2 sg = sk.yz * (ripple_scale * rip_fade);
            n = normalize(n + (vec3(-sg.x, 0.0, -sg.y) * bump_strength));
        }

        // Тень и AO (опционально по quality / флагам).
        float sh = 1.0;
        if (shadow_steps > 0)
        {
            sh = sd_soft_shadow(p + (n * 0.06), lgt, 0.12, 14.0, 6.0, shadow_steps);
        }

        float ao = 1.0;
        if (ao_taps > 0)
        {
            ao = sd_ao(p, n, ao_taps);
        }

        // --- Материал: тёмный/светлый песок по fBm(sp.xz*16) и fBm(sp.xz*32) ---
        vec2 so = vec2(seed * 5.3, seed * 2.9);
        float big = sd_fbm((p.xz * 16.0) + so, big_oct);
        float fine = sd_fbm((p.xz * 32.0) + so.yx + vec2(4.7, 1.3), fine_oct);

        vec3 albedo = mix(sand_light, sand_dark, smoothstep(0.32, 0.72, big));
        // Затемнение по fbm(sp.xz*32) (референс) — пятна тёмного песка/влажности.
        albedo *= 0.74 + (0.36 * fine);
        // Лёгкая светотень ряби в альбедо (гребни чуть светлее).
        albedo *= mix(1.0, 0.80 + (0.34 * sand_v), rip_fade * 0.75);
        // Зерно/блёстки: hash(floor(sp*96)).
        float grain = sd_hash(floor(p * 96.0));
        albedo *= 0.94 + (0.12 * grain);

        // Тёплый свет: mix((1,.95,.7) -> (.9,.6,.4)) по fbm(sp.xz*16).
        vec3 sun_tint = mix(sun_color, sun_deep_color, clamp(big, 0.0, 1.0));

        float ndl = dot(n, lgt);
        float dif = clamp((ndl + 0.12) / 1.12, 0.0, 1.0);
        float up_amb = 0.5 + (0.5 * n.y);
        vec3 amb = ambient_color * (0.55 + (0.45 * up_amb)) * ao;
        // Тёплый отскок от песка снизу.
        amb += vec3(0.16, 0.10, 0.06) * (1.0 - up_amb) * ao;

        col = albedo * ((sun_tint * dif * sh) + amb);

        // Спекуляр/глинт + небольшое небесное отражение по Френелю (Schlick).
        vec3 refl = reflect(rd, n);
        float spec = pow(max(dot(refl, lgt), 0.0), 24.0);
        float glint = spec * (0.05 + (0.45 * step(0.975, grain)));
        col += sun_tint * glint * sh * (0.35 + (0.65 * rip_fade));

        float fres = 0.04 + (0.96 * pow(1.0 - clamp(dot(n, -rd), 0.0, 1.0), 5.0));
        col += sd_sky(refl, lgt) * fres * 0.14 * ao;

        // --- Пыльная дымка: аналитический туман (smoothstep(0, 0.68, t/FAR)) + шумовая модуляция ---
        float fd = clamp(t_hit / FAR, 0.0, 1.0);
        float dust = sd_mist_dust(p.xz, anim_t, mist_samples);
        // Пыль гуще в низинах (экспоненциальный спад по высоте) и вдали.
        // Рамп 0..0.68 по t/FAR (в референсе 0..0.95): при 48 шагах и FAR=80 пологие лучи за
        // низкими долинами иногда вылетают за FAR и окрашиваются в цвет пыли; чтобы стык «дальний
        // рельеф / промах» не читался озером, туман становится плотным уже к t ~ 45 ед.
        float hfall = exp(-max(p.y + 0.6, 0.0) * 0.55);
        float fog = smoothstep(0.0, 0.68, fd) * fog_density * (0.68 + (0.55 * dust));
        fog = clamp(fog + (0.08 * dust * hfall * fog_density), 0.0, 1.0);

        // Цвет дымки + sun scattering pow(sd,16)*0.45 (референс) — тот же, что у промахов вниз.
        vec3 fog_col = sd_dust_color(rd, lgt, dust);
        col = mix(col, fog_col, fog);
    }
    else
    {
        col = sd_sky(rd, lgt);
    }

    // --- Пост: экспозиция, gamma sqrt (как в референсе; без tonemap, чтобы не мылить пески), виньетка ---
    col = sqrt(clamp(max(col, vec3(0.0)) * exposure, vec3(0.0), vec3(1.0)));

    vec2 vq = UV * (1.0 - UV);
    float vig = pow(clamp(16.0 * vq.x * vq.y, 0.0, 1.0), 0.0625) * 0.8 + 0.2;
    col *= vig;

    COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), 1.0);
}
