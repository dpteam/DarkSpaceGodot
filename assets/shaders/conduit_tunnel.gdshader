shader_type canvas_item;

// «Гиперпространственный кондуит» Dark Space: полёт по шестигранному энергетическому туннелю.
//
// Портировано из DEMOMEME shaders/conduit.hlsl (автор — владелец проекта, разрешено к использованию).
// Что изменено при портировании:
//   * cbuffer (LT / P / Beat / Res) заменён юниформами time / progress / beat / resolution;
//   * хелперы (sat, sstep, hash*, noise01, rot, tonemap и т.д.) взяты из lib/common.gdshaderinc;
//   * экранные координаты считаются из UV и resolution — без привязки к SV_Position;
//   * финальный пасс (виньетка + зерно) вынесен в локальную conduit_finish().
//
// Шейдер полностью процедурный: без текстур и реймарчинга. Стена туннеля решается аналитически,
// 32 неоновых кольца-гейта идут циклом в глубину. TIME не используется: локальное время двигает
// C#-обёртка (ConduitBackdrop), поэтому пауза и скорость работают предсказуемо.

#include "res://assets/shaders/lib/common.gdshaderinc"

// Локальное время сцены в секундах (аналог LT из оригинала). Двигает ConduitBackdrop.
uniform float time : hint_range(0.0, 36000.0) = 0.0;

// Прогресс сцены/загрузки 0..1. В диапазоне 0.505..0.665 вспыхивает гиперпрыжок с лучами.
uniform float progress : hint_range(0.0, 1.0) = 0.0;

// Конверт бита 0..1: пульсация колец, ударная волна от камеры, дыхание ядра.
uniform float beat : hint_range(0.0, 1.0) = 0.0;

// Размер области отрисовки в пикселях: задаёт соотношение сторон и координату зерна.
uniform vec2 resolution = vec2(640.0, 480.0);

const int NRINGS = 32;
const vec3 CICE = vec3(0.16, 0.62, 1.00);
const vec3 CFIRE = vec3(1.00, 0.40, 0.06);
const vec3 CHOT = vec3(1.00, 0.97, 0.92);
const vec3 CWALL = vec3(0.12, 0.40, 0.80);

float sq(float x)
{
    return x * x;
}

// Аналитический интеграл smoothstep(a, b, x): нужен для плавного разгона/торможения.
float ssi(float x, float a, float b)
{
    float w = max(b - a, 1e-3);
    float u = ds_sat((x - a) / w);
    return w * ((u * u * u) - (0.5 * u * u * u * u)) + max(x - b, 0.0);
}

// Пройденный путь: медленный вход -> разгон -> сброс -> финальный рывок.
float travel(float t)
{
    return (0.60 * t) + (3.2 * (ssi(t, 2.5, 16.5) - ssi(t, 19.0, 25.0))) + (5.5 * ssi(t, 24.0, 34.0));
}

// Мгновенная скорость полёта (используется для смазывания колец и силы лучей).
float travel_speed(float t)
{
    return 0.60
        + (3.2 * (ds_sstep(2.5, 16.5, t) - ds_sstep(19.0, 25.0, t)))
        + (5.5 * ds_sstep(24.0, 34.0, t));
}

// Ось туннеля (мировые x, y) как функция глубины: туннель «змеится» во времени.
vec2 axis(float z, float t)
{
    return vec2(
        (0.62 * sin((z * 0.30) + (t * 0.52))) + (0.16 * sin((z * 0.79) - (t * 0.90))),
        (0.44 * sin((z * 0.23) - (t * 0.40) + 1.3)) + (0.13 * sin((z * 0.67) + (t * 0.77))));
}

// Знаковое расстояние до правильного шестиугольника с апофемой R (плоский верх).
float hex_sd(vec2 p, float R)
{
    const vec2 k = vec2(-0.8660254, 0.5);
    p = abs(p);
    p -= 2.0 * min(dot(k, p), 0.0) * k;
    p -= vec2(clamp(p.x, -R * 1.1547, R * 1.1547), R);
    return length(p) * sign(p.y);
}

// Трапециевидный импульс с гладкими фронтами (аналог pulse() из common.hlsl).
float smooth_pulse(float a, float b, float x)
{
    return smoothstep(a, b, x) * (1.0 - smoothstep(b, b + (b - a), x));
}

// Финальный пасс оригинала: мягкая виньетка + статичное зерно (см. finish() в common.hlsl).
vec3 conduit_finish(vec3 c, vec2 px)
{
    vec2 q = px / resolution;
    float box = max(16.0 * q.x * q.y * (1.0 - q.x) * (1.0 - q.y), 0.0);
    float vig = 0.5 + (0.5 * pow(box, 0.14));
    c *= vig;
    c += (ds_hash12(px + (fract(time) * 91.7)) - 0.5) / 160.0;
    return c;
}

void fragment()
{
    float aspect = max(resolution.x, 1.0) / max(resolution.y, 1.0);
    vec2 px = UV * resolution;
    // Центрированные координаты с поправкой на соотношение сторон, y направлен вверх.
    vec2 uv = (UV - vec2(0.5)) * vec2(aspect, -1.0);

    float t = max(time, 0.0);
    float pp = ds_sat(progress);
    float bt = ds_sat(beat);

    // ---- вспышка гиперпрыжка (пик на 58.5 % прогресса) ---------------------
    float jump = smooth_pulse(0.505, 0.585, pp);

    // ---- камера: крен + наклон в поворот + удар на бит ----------------------
    float bank = 0.55 * ((0.186 * cos(0.60 + (t * 0.52))) + (0.126 * cos(1.58 - (t * 0.90))));
    float roll = (0.19 * sin(t * 0.37)) + (0.10 * sin((t * 0.81) + 1.7)) + (0.035 * sin(t * 1.9))
        + bank + (0.030 * bt) + (0.20 * jump * sin(t * 3.1));
    float zoom = 1.0 + (0.012 * bt) + (0.10 * jump);
    uv = ds_rot(uv, roll) * zoom;

    float tr = travel(t);
    float fr = fract(tr);
    vec2 cam_xy = axis(0.0, t);
    float spd = travel_speed(t);
    float smear = 1.0 + (0.30 * ds_sat((spd - 1.4) * 0.65));

    vec3 col = vec3(0.0);

    // ======================================================================
    //  стена кондуита: шестигранная труба решается аналитически (без итераций)
    //  вокруг одной точки изгиба, поэтому шесть швов-граней сходятся в точности
    //  в точку схода. Глубина берётся из видимой апофемы: z = RW / apothem.
    // ======================================================================
    float RW = 1.95;
    vec2 cw = 0.30 * axis(7.0, t);
    vec2 qw = uv - cw;
    float rw = max(length(qw), 0.004);
    float aw = atan(qw.y, qw.x);
    float fw = fract((aw * 0.95493) + 0.5) - 0.5;      // |fw| = 0.5 в углу
    float ap = rw * max(cos(fw * 1.0472), 0.34);
    float zw = clamp(RW / max(ap, 0.004), 1.0, 55.0);

    float wf = exp(-zw * 0.115);
    float edge_w = exp(-fw * fw * 150.0);              // шесть длинных швов-граней
    float seams = exp(-fw * fw * 3000.0);              // их раскалённые сердцевины
    float facet = 0.30 + (0.70 * ds_sat(abs(fw) * 2.2));
    float panel = ds_noise01(vec2((zw * 0.38) - (tr * 1.10), (aw * 1.6) + 4.0));

    // Поперечные обручи: труба гофрирована, поэтому они проносятся мимо камеры.
    float hp = fract((zw * 0.62) - (tr * 1.85));
    float hoop = pow(ds_sat(1.0 - (abs(hp - 0.5) * 2.0)), 3.0);
    float hoop2 = pow(ds_sat(1.0 - (abs(fract((zw * 1.55) - (tr * 4.6)) - 0.5) * 2.0)), 6.0);

    // Затенение по граням, чтобы шесть стенок читались как отдельные плоскости.
    float fsh = 0.55 + (0.45 * cos((aw + 0.55) * 3.0));

    col += CWALL * wf * facet * fsh * (0.08 + (0.45 * panel)) * 0.26;
    col += CWALL * wf * facet * hoop * 0.72;                          // основные обручи
    col += vec3(0.55, 0.80, 1.00) * wf * facet * hoop2 * 0.16;        // тонкие обручи
    col += vec3(0.32, 0.68, 1.00) * edge_w * wf * (0.22 + (0.78 * hoop)) * 0.85;
    col += vec3(0.78, 0.94, 1.00) * seams * wf * (0.30 + (0.70 * hoop)) * 0.95;
    col += vec3(0.95, 0.55, 0.14) * (1.0 - edge_w) * wf * panel * 0.16;

    // ======================================================================
    //  стопка врат: 32 неоновых шестигранных кольца, уходящих в глубину
    // ======================================================================
    for (int i = 0; i < NRINGS; i++)
    {
        float fi = float(i);
        float z = (fi + 1.0 - fr) * 1.75;          // разносим врата по глубине
        if (z < 0.55)
        {
            continue;
        }

        // --- индивидуальность кольца ----------------------------------------
        float k = ds_hash11((fi * 5.31) + 2.7);
        vec3 rc = mix(CICE, CFIRE, step(0.55, k));
        rc = mix(rc, CHOT, step(0.96, k) * 0.5);
        float rc_lum = ds_lum(rc);
        rc = ds_sat3(mix(vec3(rc_lum), rc, 1.45));    // насыщенный цвет

        float R = 1.46 + (0.40 * ds_hash11((fi * 9.17) + 13.0)) + (0.035 * sin((t * 1.7) + (fi * 2.3)));
        R *= 1.0 + (0.05 * bt);                       // кольцо «выдыхается» на бит

        // --- перспективное размещение ---------------------------------------
        vec2 c = (axis(z, t) - cam_xy) / z;
        c += vec2(0.05 * sin(t * 0.29), 0.035 * cos(t * 0.23));

        vec2 q = ds_rot((uv - c) * z, (fi * 0.19) + (t * 0.33) + (0.55 * sin(fi * 0.7)));
        float a = atan(q.y, q.x);

        // Точное расстояние до шестиугольника -> равномерная толщина трубки.
        float fold = fract((a * 0.95493) + 0.5) - 0.5;  // 0 на середине ребра
        float sd = abs(hex_sd(q, R));

        // --- сплошная неоновая трубка ---------------------------------------
        float wh = z * (0.0225 + (0.0060 * ds_hash11((fi * 6.13) + 1.1))) * smear;
        float u = sd / wh;
        float body = 1.0 - ds_sstep(0.50, 1.00, u);   // плато: у трубки есть объём
        float core = exp(-sq(u * 2.6));               // белокалёная осевая линия
        float rim = exp(-sq((u - 0.75) * 5.0));       // яркая оболочка
        float halo = exp(-u * 2.6) * 0.10;            // плотный аддитивный ореол

        // --- бегущий блик по периметру шестиугольника -----------------------
        float ph = (t * 1.9) + (fi * 1.13);
        float da = fract((a / DS_TAU) - ph) - 0.5;
        float da2 = fract((a / DS_TAU) + (ph * 0.63)) - 0.5;
        float chase = exp(-da * da * 40.0) + (0.5 * exp(-da2 * da2 * 200.0));

        // --- ударная волна от бита, убегающая от камеры ---------------------
        float sz = 34.0 * (1.0 - bt);
        float shock = exp(-sq((z - sz) * 0.14)) * bt;

        float fog = exp(-0.185 * z);
        float nw = ds_sstep(0.55, 2.0, z);
        float bright = 0.62 + (0.50 * ds_hash11((fi * 3.77) + 8.2));
        float heat = exp(-z * 0.85);                  // только ближние врата белеют
        float b = (0.62 + (1.20 * chase) + (0.55 * bt) + (2.20 * shock)) * bright;
        b *= 1.0 + (1.60 * exp(-z * 0.55));           // ближние врата доминируют

        vec3 tube = mix(rc, CHOT, heat * 0.45);
        vec3 e = (tube * ((body * 0.34) + (rim * 0.55)))
            + (mix(rc, CHOT, 0.78) * core * (0.22 + (0.55 * heat)))
            + (rc * halo * 0.70);

        col += e * b * fog * nw;

        // --- продольная нить вдоль шести углов ------------------------------
        float beads = 0.30 + (0.70 * ds_sat(sin((z * 1.4) - (t * 6.0) + (fi * 1.7))));
        float fil = ds_sstep(0.34, 0.50, abs(fold));  // шесть углов
        col += rc * fil * beads * 0.020 * fog * nw;
    }

    // ======================================================================
    //  дальняя дымка + раскалённое ядро: глубина, а не чернота
    // ======================================================================
    float rr = length(uv);
    float hz = exp(-rr * 3.2);
    col += vec3(0.10, 0.24, 0.55) * hz * 0.006 * (0.85 + (0.30 * bt));
    col += vec3(0.68, 0.88, 1.00) * exp(-rr * 34.0) * 2.10 * (0.82 + (0.55 * bt));

    // ======================================================================
    //  радиальные штрихи: всегда шёпот, на прыжке — крик
    // ======================================================================
    float strk = (jump * 1.15) + (0.070 * ds_sat((spd - 1.7) * 0.85));
    float an = atan(uv.y, uv.x);
    float cell = floor(an * 76.0);
    float sn = ds_hash12(vec2(cell, floor(t * 13.0)));
    float sn2 = ds_hash12(vec2(cell + 5.0, floor(t * 13.0) + 3.0));
    float sl = exp(-rr * (1.2 + (2.4 * sn2)));
    col += vec3(0.55, 0.74, 1.00) * (pow(sn, 6.0) * sl) * strk;

    COLOR = vec4(ds_sat3(conduit_finish(ds_tonemap(col), px)), 1.0);
}
