shader_type canvas_item;
render_mode blend_mix;

// ============================================================================
// Dark Space — процедурный прототип «планетарного боя» (PS1 / vector retro).
//
// ИСТОЧНИК: прототип владельца проекта (docs/ref-planet-battle.glsl.txt,
// Shadertoy-сцена «planet battles»: PS1/векторный ретро-бой на планете).
// Оригинал полностью процедурный (без текстур), поэтому перенесён по формулам
// из референса и адаптирован под Godot 4.7.2 / Compatibility / ANGLE (RDP).
//
// ЧТО ПЕРЕНЕСЕНО ИЗ РЕФЕРЕНСА:
//   - рельеф: tri(x) = |fract(x) - .5|; tnoise() — 3 октавы (поворот m2,
//     шаг 1.8); map() = 6*tnoise(p.xz) + p.y + 20 + (tri(p.z*.001) - .4)*22,
//     карвинг каньона |x|·log|x|, земляная плоскость y = -30 (mat 2),
//     сам рельеф — mat 1; TERRAIN_COMPLEXITY = 4 (лёгкая ступенчатость высот);
//   - враг: октаэдр oct(p) = dot(vec3(.5773), abs(p)) с вращением вокруг Y
//     (material id 8); enpos() = (sin(t)*100+50, sin(t)*30+30,
//     300 + sin(t*.9 + sin(t*.88 + .2))*100), enp.z += time*50 — летит с той
//     же скоростью, что и камера;
//   - камера: ro = ((smoothstep(-2,2,sin(t*.7+1.57)) - .5)*50, sin(t)*5 - 1,
//     t*50), плавный доворот (mm2: yaw/pitch/крен), rd = (p.x*right + p.y*up)*.75
//     + eye (p — экранные координаты Shadertoy: центр в нуле, y вверх, полувысота 1);
//   - марш: d += h*1.4, порог precis .1, FAR = 700; нормаль — 4 тапа (eps .1);
//   - шейдинг: полосатый градиент фона, рельеф зелёный→коричневый по |x|,
//     палитра pal(x) = sin(vec3(.35,.4,.48)*x*PALETTE)*.5+.5 (фон 11.3, HUD 3.35,
//     враг — по материалу 8), диффуз + френель, дымка к горизонту;
//   - прицеливание: tgt = dot(eye, normalize(enp - ro)) > .987 — красные лазеры
//     от двух орудий (segm: луч против отрезка), вспышка попадания по палитре,
//     красный оттенок HUD (seek);
//   - HUD makeHud(): радиальная дисторсия p *= ll*-.3 + 1.29; p *= 2; прицел
//     crosshair (ромб-манхэттен + 3 вращающихся сектора) × 2 кольца; квадратная
//     тёмная панель со скан-линиями, blip врага, псевдо-текст text2 (7 ячеек ×
//     3 случайных отрезка), вертикальные деления, точечный счётчик, скобки цели;
//   - финальный CRT-воббл: col *= (sin(p.y*1.3*res.x)*.15)*(sin(p.y*10+t*410)*.4) + 1.
//
// ЧТО АДАПТИРОВАНО ПОД GODOT:
//   - iResolution → uniform resolution + UV полного экрана (p строится как в
//     Shadertoy, аспект — через resolution.x / resolution.y);
//   - iTime → TIME * speed с периодичностью time = mod(t, 500), как в референсе;
//     time_override >= 0 фиксирует время для кадров/отладки;
//   - iMouse и текстур в оригинале нет — ничего не добавлялось;
//   - ITR 100 → quality 1/2/3 = 32/52/76 шагов (жёсткий потолок цикла 76);
//     шаг 1.4 и FAR = 700 сохранены; порог попадания march_precision (.1)
//     слегка масштабируется числом шагов (sqrt(100/steps), ≤ ×1.6), чтобы
//     на quality = 1 меньше лучей не сходилось за отведённые шаги;
//   - HUD: все циклы constant-bound и не зависят от quality (text2 — 7 итераций
//     × 3 отрезка, счётчик — 4 цифры 3×5 по битовой таблице, crosshair — без
//     циклов); хэш — hash2 из референса (fract(p*vec2(5.3983,5.4427)) + dot),
//     поэтому в text2 нет 5 sin на итерацию — только 1 hash2 на ячейку;
//   - позиция врага и его время считаются один раз на пиксель и передаются
//     в map() параметрами (в оригинале enpos() звался внутри map на каждом шаге).
//
// ПРОИЗВОДИТЕЛЬНОСТЬ (Compatibility / ANGLE, RDP, 640×480):
//   марш 32/52/76 × map (tnoise ≈ 3 октавы tri, октаэдр — 1 sincos, log) +
//   4 map на нормаль + 2 × segm (только при захвате) + HUD (до 3 вызовов
//   text2 ≈ 21 line(), 2 × crosshair, счётчик по таблице). На 640×480 при
//   quality = 2 это верхняя граница разумного; если на RDP медленно —
//   рендерить в SubViewport 320×240 (Ps1Overlay всё равно пикселизирует ×2)
//   или снизить quality до 1; quality = 3 — для стоп-кадра/заставки.
//
// ИСПОЛЬЗОВАНИЕ: полноэкранный ColorRect с ShaderMaterial (canvas_item), UV
// растянут на весь экран; текстуры не нужны. Назначение — прототип режима
// «планетарный бой» (пролёт над каньоном, враг-октаэдр, захват цели лазерами)
// и концепт HUD (прицел, панель радара, псевдо-текст, счётчик) для будущего
// боевого режима.
//   resolution      — размер вьюпорта в пикселях (задавать из C# при resize);
//   quality         — 1/2/3 = 32/52/76 шагов марша (по умолчанию 2 = 52);
//   speed           — множитель времени (полёт, враг, HUD, лазеры);
//   time_override   — >= 0 фиксированное время (кадры/отладка), -1 = TIME*speed;
//   march_precision — базовый порог остановки марша (0.1 как в референсе).
// ============================================================================

uniform vec2 resolution = vec2(640.0, 480.0);
uniform int quality : hint_range(1, 3) = 2;
uniform float speed : hint_range(0.0, 4.0) = 1.0;
uniform float time_override = -1.0;
uniform float march_precision : hint_range(0.03, 0.4) = 0.1;

const float PALETTE = 6.8;          // период sin-палитры референса
const float TERRAIN_COMPLEXITY = 4.0;
const float REF_ITR = 100.0;        // эталонное число шагов референса
const int MAX_STEPS = 76;           // жёсткий потолок цикла марша (quality = 3)
const float FAR = 700.0;
const float AIM_THRESHOLD = 0.987;  // порог захвата цели из референса
const vec3 LIGHT_DIR = vec3(0.50, 0.70, -0.51); // нормализованный свет: справа-сверху-сзади

// Точечный шрифт счётчика: 10 цифр × 5 строк, 3 бита на строку (старший — левый столбец).
// 0:111 101 101 101 111, 1:010 110 010 010 111, ... 9:111 101 111 001 111.
const int DIGIT_ROWS[50] = int[50](
    7, 5, 5, 5, 7,
    2, 6, 2, 2, 7,
    7, 1, 7, 4, 7,
    7, 1, 7, 1, 7,
    5, 5, 7, 1, 1,
    7, 4, 7, 1, 7,
    7, 4, 7, 5, 7,
    7, 1, 2, 2, 2,
    7, 5, 7, 5, 7,
    7, 5, 7, 1, 7);

// ---------------------------------------------------------------------------
// Утилиты референса
// ---------------------------------------------------------------------------

// Матрица поворота mm2(a) = mat2(c, -s, s, c) (в Godot матрица собирается из колонок).
mat2 mm2(float a)
{
    float c = cos(a);
    float s = sin(a);
    return mat2(vec2(c, -s), vec2(s, c));
}

// Сглаженный «пол»: floor(x), но ступенька размазана на [w, 1-w].
float smoothfloor(float x, float w)
{
    return floor(x) + smoothstep(w, 1.0 - w, fract(x));
}

// Дешёвый хэш без sin: fract(p*vec2(5.3983,5.4427)) + dot-трюк.
vec2 hash2(vec2 p)
{
    p = fract(p * vec2(5.3983, 5.4427));
    p += dot(p, p.yx + 19.19);
    return fract((p.xx + p.yx) * p.xy);
}

// Синус-палитра референса: pal(11.3) — фон, pal(3.35) — HUD, pal(8) — враг.
vec3 palette(float x)
{
    return sin(vec3(0.35, 0.40, 0.48) * (x * PALETTE)) * 0.5 + 0.5;
}

// Пила 0..0.5: ломаная без производной в узлах — основа «low-poly» рельефа.
float tri(float x)
{
    return abs(fract(x) - 0.5);
}

// 2D-шум референса: 3 октавы, каждая следующая повернута на m2 и масштабирована 1.8.
float tnoise(vec2 p)
{
    p *= 0.008;
    float rz = 0.0;
    float z = 2.0;
    for (int i = 0; i < 3; i++)
    {
        rz += tri(p.x + tri(p.y)) / z;
        z *= 2.0;
        p *= 1.8;
        p *= mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8));
    }
    return rz * 9.0;
}

// Октаэдр: манхэттенская норма, нормированная на 1/sqrt(3).
float oct(vec3 p)
{
    return dot(vec3(0.5773), abs(p));
}

// Поворот вокруг оси Y через mm2 (для вращения октаэдра-врага).
vec3 roty(vec3 p, float a)
{
    p.xz = mm2(a) * p.xz;
    return p;
}

// Траектория врага в локальных координатах камеры (z добавляется в fragment).
vec3 enpos(float t)
{
    return vec3(
        sin(t) * 100.0 + 50.0,
        sin(t) * 30.0 + 30.0,
        300.0 + sin((t * 0.9) + sin((t * 0.88) + 0.2)) * 100.0);
}

// Высота рельефа с лёгким квантованием (TERRAIN_COMPLEXITY = 4 → шаг 0.25)
// ради ступенчатого low-poly силуэта; среднее и амплитуда как в референсе.
float terrain_height(vec2 q)
{
    float h = 6.0 * tnoise(q);
    return floor((h * TERRAIN_COMPLEXITY) + 0.5) / TERRAIN_COMPLEXITY;
}

// ---------------------------------------------------------------------------
// Сцена: карта расстояний и марш
// ---------------------------------------------------------------------------

// map(p) референса: рельеф (mat 1), земляная плоскость y = -30 (mat 2),
// октаэдр-враг (mat 8). enp/time переданы снаружи, чтобы не звать enpos() зря.
vec2 map(vec3 p, vec3 enp, float time)
{
    // Рельеф: 6*tnoise(p.xz) + p.y + 20 + пила по z (длинные подъёмы вдоль полёта).
    float d = terrain_height(p.xz) + p.y + 20.0 + (tri(p.z * 0.001) - 0.4) * 22.0;
    float mat = 1.0;

    // Карвинг каньона вдоль коридора x ≈ 0: |x|·log|x| приподнимает стены по краям.
    // max(abs(p.x), 1e-4) защищает log(0) от -inf и 0*(-inf) = NaN в центре.
    float ax = max(abs(p.x), 1e-4);
    d -= abs(ax * 0.5 * log(ax)) * 0.05 - 8.0;

    // Земляная плоскость y = -30 (mat 2).
    float gp = p.y + 30.0;
    if (gp < d)
    {
        d = gp;
        mat = 2.0;
    }

    // Враг: октаэдр радиуса 6, вращается вокруг Y с угловой скоростью 2.5 рад/с.
    float de = (oct(roty(p - enp, time * 2.5)) - 6.0) * 0.66;
    if (de < d)
    {
        d = de;
        mat = 8.0;
    }

    return vec2(d, mat);
}

// Марш референса: d += h*1.4, остановка при h < precis или d > FAR.
// Шагов не больше steps (32/52/76), жёсткий потолок цикла — MAX_STEPS.
// Если луч не сошёлся за отведённые шаги или ушёл за FAR — mat = 0 (фон).
vec2 march(vec3 ro, vec3 rd, vec3 enp, float time, int steps, float precis)
{
    float d = 0.0;
    vec2 res = vec2(1.0, 0.0);
    for (int i = 0; i < MAX_STEPS; i++)
    {
        if (i >= steps)
        {
            break;
        }
        res = map(ro + rd * d, enp, time);
        if (res.x < precis)
        {
            break;
        }
        d += res.x * 1.4;
        if (d > FAR)
        {
            res.y = 0.0;
            break;
        }
    }
    if (res.x >= precis)
    {
        res.y = 0.0;
    }
    return vec2(d, res.y);
}

// Нормаль референса: 4 тапа (тетраэдр), eps = 0.1.
vec3 calc_normal(vec3 p, vec3 enp, float time)
{
    vec2 e = vec2(0.1, -0.1);
    return normalize(
        (e.xyy * map(p + e.xyy, enp, time).x) +
        (e.yyx * map(p + e.yyx, enp, time).x) +
        (e.yxy * map(p + e.yxy, enp, time).x) +
        (e.xxx * map(p + e.xxx, enp, time).x));
}

// ---------------------------------------------------------------------------
// Фон
// ---------------------------------------------------------------------------

// Полосатый градиент фона: ступенчатый переход палитры от тёплого горизонта
// (pal(11.3)) через пурпур к синему + горизонтальные полосы, бегущие вверх.
vec3 sky_color(vec3 rd, float t)
{
    float h = clamp(rd.y, 0.0, 1.0);

    // Ступенчатый градиент: smoothfloor размазывает ступени на [0.25, 0.75].
    float g = smoothfloor(h * 7.0, 0.25) / 7.0;
    vec3 col = mix(palette(11.3), palette(8.4), smoothstep(0.0, 0.28, g));
    col = mix(col, palette(4.4) * 0.72, smoothstep(0.20, 0.72, g));

    // Полосы: пила по h, сглаженная smoothstep, медленно ползёт со временем.
    float stripes = abs(fract((h * 16.0) + (t * 0.12)) - 0.5) * 2.0;
    col *= 0.78 + 0.22 * smoothstep(0.2, 0.5, stripes);

    // Тёплое свечение у горизонта.
    col += palette(11.3) * 0.30 * pow(1.0 - h, 8.0);
    return col;
}

// ---------------------------------------------------------------------------
// Прицеливание: луч против отрезка
// ---------------------------------------------------------------------------

// Ближайшее расстояние между лучом (ro + rd*t) и отрезком p1..p2.
// Возвращает (угловое расстояние dist/max(t, .01), параметр t на луче):
// угловое расстояние даёт линию постоянной толщины в экранных пикселях,
// а t нужен, чтобы не рисовать лазер сквозь рельеф.
vec2 segm(vec3 ro, vec3 rd, vec3 p1, vec3 p2)
{
    vec3 ba = p2 - p1;
    vec3 oa = ro - p1;
    float b = dot(rd, ba);
    float c = dot(ba, ba);
    float d = dot(rd, oa);
    float e = dot(ba, oa);
    float den = c - (b * b);
    float s = clamp((e - (b * d)) / max(den, 1e-5), 0.0, 1.0);
    float t = max((b * s) - d, 0.0);
    float dist = length(oa + (rd * t) - (ba * s));
    return vec2(dist / max(t, 0.01), t);
}

// ---------------------------------------------------------------------------
// HUD
// ---------------------------------------------------------------------------

// Расстояние от точки p до отрезка a..b (в 2D).
float line(vec2 a, vec2 b, vec2 p)
{
    vec2 pa = p - a;
    vec2 ba = b - a;
    float h = clamp(dot(pa, ba) / max(dot(ba, ba), 1e-6), 0.0, 1.0);
    return length(pa - (ba * h));
}

// Манхэттенская метрика референса: loz(p) = |x| + |y| (ромб прицела).
float loz_metric(vec2 p)
{
    return abs(p.x) + abs(p.y);
}

// Квадратная метрика референса: square(p) = max(|x|, |y|).
float square_metric(vec2 p)
{
    return max(abs(p.x), abs(p.y));
}

// Прицел референса: ромб по манхэттенской метрике loz(p) на расстоянии 0.5 +
// три вращающихся сектора sin(atan*3 + 1.59 - time*3.5 - rt).
float crosshair(vec2 p, float tk, float rt, float time)
{
    float d = loz_metric(p);
    float ring = 1.0 - smoothstep(0.03 * tk, 0.04 * tk, abs(d - 0.5));
    // +1e-6 в atan — защита от неопределённости atan(0, 0) в самом центре.
    float sw = sin((atan(p.y, p.x + 1e-6) * 3.0) + 1.59 - (time * 3.5) - rt);
    float arc = smoothstep(0.0, 0.07 * tk, sw);
    return ring * (1.0 + (0.9 * arc));
}

// Псевдо-текст text2: 7 ячеек-символов, в каждой 3 случайных отрезка-штриха.
// p: x — номер ячейки 0..7, y — строка 0..1. seed меняет набор глифов.
float text2(vec2 p, float seed)
{
    if ((p.x < 0.0) || (p.x >= 7.0) || (p.y < 0.0) || (p.y > 1.0))
    {
        return 0.0;
    }
    float rz = 0.0;
    for (int i = 0; i < 7; i++)
    {
        float fi = float(i);
        vec2 q = vec2(p.x - fi, p.y);
        vec2 h = hash2(vec2((fi * 1.37) + (seed * 3.11) + 0.5, (seed * 1.73) + 2.3));
        float hx = h.x;
        float hy = h.y;

        // Три штриха: левая стойка → вершина, вершина → правый низ, перекладина.
        vec2 a1 = vec2(0.24, 0.10 + (0.30 * hx));
        vec2 b1 = vec2(0.28 + (0.22 * fract(hy * 5.3)), 0.55 + (0.35 * fract(hx * 7.1)));
        vec2 a2 = b1;
        vec2 b2 = vec2(0.54 + (0.24 * fract(hx * 3.7)), 0.10 + (0.40 * fract(hy * 9.7)));
        vec2 a3 = vec2(0.22, 0.30 + (0.40 * fract(hx * 11.3)));
        vec2 b3 = vec2(0.78, 0.30 + (0.40 * fract(hy * 6.1)));

        float g = 1.0 - smoothstep(0.04, 0.09, line(a1, b1, q));
        g = max(g, 1.0 - smoothstep(0.04, 0.09, line(a2, b2, q)));
        g = max(g, 1.0 - smoothstep(0.04, 0.09, line(a3, b3, q)));
        // Редкие пробелы, чтобы строка не выглядела сплошной.
        g *= step(0.22, fract((hx * 13.7) + (fi * 0.37)));
        rz = max(rz, g);
    }
    return rz;
}

// Точечный счётчик: 4 цифры 3×5, каждая включённая клетка — круглая точка.
// p — локальные координаты от нижнего левого угла счётчика (ось y вверх).
float counter_dots(vec2 p, float value)
{
    float cellw = 0.20;
    float cellh = 0.36;
    float dg = floor(p.x / cellw);
    float ry = 1.0 - (p.y / cellh);
    if ((dg < 0.0) || (dg > 3.0) || (ry < 0.0) || (ry >= 1.0))
    {
        return 0.0;
    }

    // Разряд цифры: 1000 / 100 / 10 / 1 (без pow, чтобы не ловить int/float).
    float place = 1.0;
    if (dg < 0.5)
    {
        place = 1000.0;
    }
    else if (dg < 1.5)
    {
        place = 100.0;
    }
    else if (dg < 2.5)
    {
        place = 10.0;
    }
    int digit = int(mod(floor(value / place), 10.0));

    vec2 g = vec2(fract(p.x / cellw) * 3.0, ry * 5.0);
    vec2 id = floor(g);
    vec2 f = fract(g) - 0.5;
    int row = int(id.y);
    int col = int(id.x);
    int bits = DIGIT_ROWS[(digit * 5) + row];
    float on = float((bits >> (2 - col)) & 1);
    return on * (1.0 - smoothstep(0.22, 0.36, length(f)));
}

// makeHud референса: радиальная дисторсия, прицел, квадратная панель со
// скан-линиями, blip врага, псевдо-текст, вертикальные деления, счётчик,
// скобки цели; палитра HUD hcol = pal(3.35); при захвате (seek) — красный.
// Возвращает (rgb, a) в премультиплицированном виде:
//   итог = фон * (1 - a) + rgb
// (a — перекрытие сцены тёмной панелью и лёгкое подтемнение под линиями).
vec4 makeHud(vec2 p, float time, vec2 blip, vec2 target, float targetVis, float seek, float value)
{
    // Радиальная дисторсия кинескопа: p *= ll*-.3 + 1.29; затем p *= 2.
    float ll = length(p);
    p *= (ll * -0.3) + 1.29;
    p *= 2.0;

    // Палитра HUD из референса; при захвате — красный оттенок и пульсация.
    vec3 hcol = palette(3.35);
    hcol = mix(hcol, vec3(1.0, 0.10, 0.05), seek);
    hcol *= 1.0 + (0.35 * seek * sin(time * 26.0));

    float m = 0.0;          // суммарная маска линий/текста (0..~2)
    vec3 fill = vec3(0.0);  // цвет перекрытия (тёмная панель)
    float occ = 0.0;        // сила перекрытия сцены

    // 1) Прицел: два ромбовидных кольца с вращающимися секторами, центральная
    //    точка и короткие осевые засечки снаружи внутреннего кольца.
    float rz = crosshair(p, 1.0, 0.0, time);
    rz += 0.7 * crosshair(p * 0.56, 0.8, 2.1, time);
    rz += (1.0 - smoothstep(0.022, 0.04, loz_metric(p))) * 1.6;
    float axm = abs(p.x);
    float aym = abs(p.y);
    float ticks = (1.0 - smoothstep(0.012, 0.024, axm)) * step(0.56, aym) * (1.0 - step(0.72, aym));
    ticks += (1.0 - smoothstep(0.012, 0.024, aym)) * step(0.56, axm) * (1.0 - step(0.72, axm));
    rz += ticks;
    m += rz;

    // 2) Уголковые скобки цели вокруг врага на экране (если он в кадре).
    vec2 eq = abs(p - target);
    float bs = square_metric(eq);
    float br = (1.0 - smoothstep(0.016, 0.034, abs(bs - 0.30))) * step(0.12, min(eq.x, eq.y));
    m += br * targetVis * (0.85 + (0.15 * sin(time * 9.0)));

    // 3) Тёмная квадратная панель (радар/цель) со скан-линиями.
    vec2 pc = p - vec2(1.55, -1.0);
    float ps = square_metric(pc);
    float inside = 1.0 - smoothstep(0.47, 0.49, ps);
    float border = 1.0 - smoothstep(0.016, 0.030, abs(ps - 0.475));
    float scan = 0.62 + (0.38 * sin((pc.y * 85.0) - (time * 6.0)));
    float pocc = inside * 0.90;
    fill = vec3(0.022, 0.018, 0.045) * scan * pocc;
    occ = pocc;

    float plines = border * 0.9;
    // Перекрестие радара внутри панели.
    plines += inside * ((1.0 - smoothstep(0.006, 0.014, abs(pc.x))) + (1.0 - smoothstep(0.006, 0.014, abs(pc.y)))) * 0.30;
    // Blip врага: точка + пульсирующее кольцо.
    vec2 bp = pc - blip;
    float dbl = length(bp);
    plines += (1.0 - smoothstep(0.032, 0.052, dbl)) * 1.7;
    plines += (1.0 - smoothstep(0.010, 0.020, abs(dbl - 0.085))) * (0.55 + (0.45 * sin(time * 9.0)));
    // Подпись внутри панели (псевдо-текст, 7 ячеек).
    vec2 tp = vec2(((pc.x + 0.38) / 0.78) * 7.0, (pc.y + 0.40) / 0.17);
    plines += text2(tp, 2.0) * 0.9;
    m += plines;

    // 4) Верхняя строка псевдо-текста (статус) + мигающий курсор.
    vec2 t1 = vec2(((p.x + 2.05) / 0.98) * 7.0, (p.y - 1.26) / 0.22);
    m += text2(t1, 1.0);
    vec2 curp = p - vec2(-0.99, 1.37);
    m += (1.0 - smoothstep(0.05, 0.065, square_metric(curp))) * step(0.5, fract(time * 1.6));

    // 5) Вертикальная шкала слева: рейка, 10 делений (каждое 5-е длиннее),
    //    бегунок высоты цели.
    float tx = p.x + 2.2;
    float scaleM = (1.0 - smoothstep(0.010, 0.022, abs(tx))) * step(abs(p.y), 1.08);
    float ty = (p.y + 1.0) * 5.0;
    float fi2 = floor(ty);
    float tv = abs(fract(ty) - 0.5);
    float major = step(4.5, mod(fi2 + 1.0, 5.0));
    float tlen = mix(0.07, 0.16, major);
    scaleM += (1.0 - smoothstep(0.07, 0.14, tv)) * step(0.0, tx) * step(tx, tlen) * step(abs(p.y), 1.08);
    float py = clamp(blip.y * 2.6, -0.95, 0.95);
    scaleM += (1.0 - smoothstep(0.02, 0.035, abs(p.y - py))) * step(-0.02, tx) * step(tx, 0.16) * 1.3;
    m += scaleM;

    // 6) Подпись и точечный счётчик (4 цифры 3×5) внизу слева.
    vec2 t2 = vec2(((p.x + 1.74) / 0.84) * 7.0, (p.y + 1.08) / 0.20);
    m += text2(t2, 3.0) * 0.9;
    m += counter_dots(p - vec2(-1.72, -1.50), value) * 1.3;

    // Линии HUD слегка подтемняют сцену под собой (0.58), чтобы цвет hcol
    // читался и на ярком синем небе, и на панели; поверх панели действует
    // её собственное перекрытие pocc (0.90).
    occ = max(occ, clamp(m, 0.0, 1.0) * 0.58);
    return vec4(fill + (hcol * m), occ);
}

// ---------------------------------------------------------------------------
// Кадр
// ---------------------------------------------------------------------------

void fragment()
{
    vec2 res = max(resolution, vec2(1.0));
    float aspect = res.x / res.y;

    // Экранные координаты как в Shadertoy: центр в нуле, y вверх, полувысота = 1
    // (UV.y в Godot растёт вниз, поэтому переворачиваем).
    vec2 p = vec2((UV.x * 2.0 - 1.0) * aspect, 1.0 - (UV.y * 2.0));

    // Время: периодичность 500 с как в референсе; time_override — для кадров/отладки.
    float tRaw = (time_override >= 0.0) ? time_override : (TIME * speed);
    float time = mod(tRaw, 500.0);

    // --- Камера: пролёт вдоль каньона (z = t*50) с плавным смещением по x/y ---
    vec3 ro = vec3(
        (smoothstep(-2.0, 2.0, sin((time * 0.7) + 1.57)) - 0.5) * 50.0,
        (sin(time) * 5.0) - 1.0,
        time * 50.0);

    // Плавный доворот: рыскание (держит каньон и цель в кадре), тангаж и
    // лёгкий крен в сторону бокового смещения; ориентация — через mm2.
    float yaw = sin((time * 0.23) + 0.4) * 0.35;
    float pitch = 0.09 + (sin((time * 0.41) + 0.7) * 0.08);
    float roll = cos((time * 0.7) + 1.57) * 0.045;
    vec2 fwd2 = mm2(yaw) * vec2(0.0, 1.0);
    vec3 eye = normalize(vec3(fwd2.x, pitch, fwd2.y));
    vec3 right = normalize(cross(vec3(0.0, 1.0, 0.0), eye));
    vec3 up = normalize(cross(eye, right));
    vec2 pp = mm2(roll) * p;
    vec3 rd = normalize(((pp.x * right) + (pp.y * up)) * 0.75 + eye);

    // --- Враг: та же скорость по z, что и у камеры, плюс синус-траектория ---
    vec3 enp = enpos(time);
    enp.z += time * 50.0;
    vec3 rel = enp - ro;
    float enDist = length(rel);
    float tgt = dot(eye, rel / max(enDist, 1e-3));
    float lock = step(AIM_THRESHOLD, tgt);

    // --- Марш: 32 / 52 / 76 шагов вместо ITR = 100 ---
    int steps = 52;
    if (quality <= 1)
    {
        steps = 32;
    }
    else if (quality >= 3)
    {
        steps = 76;
    }
    // Порог .1 слегка растёт при уменьшении числа шагов (sqrt(100/steps), ≤ ×1.6).
    float precis = march_precision * clamp(sqrt(REF_ITR / float(steps)), 1.0, 1.6);
    vec2 hit = march(ro, rd, enp, time, steps, precis);
    float d = hit.x;
    float mat = hit.y;

    // --- Шейдинг ---
    vec3 col;
    float dScene = 5000.0;
    if (mat > 0.5)
    {
        dScene = d;
        vec3 pos = ro + (rd * d);
        vec3 n = calc_normal(pos, enp, time);
        float dif = max(dot(n, LIGHT_DIR), 0.0);
        // Френель: 1 - dot(n, -rd) = 1 + dot(n, rd), т.к. rd смотрит в сцену.
        float fre = pow(clamp(1.0 + dot(n, rd), 0.0, 1.0), 3.0);

        if (mat > 7.5)
        {
            // Враг (material id 8): палитра по материалу + акценты + френель.
            vec3 e1 = palette(8.0);
            vec3 e2 = palette(6.0);
            vec3 e3 = palette(10.0);
            vec3 en = mix(e1 * 0.22, e1, 0.25 + (0.75 * dif));
            en = mix(en, e2 * (0.35 + (0.65 * dif)), smoothstep(0.15, 0.85, (n.x * 0.5) + 0.5));
            en += e3 * fre * 0.8;
            if (lock > 0.5)
            {
                // Вспышка попадания по палитре (пульсирует, пока цель захвачена).
                float fl = 0.5 + (0.5 * sin(time * 36.0));
                vec3 fcol = (palette(11.3) * 1.6) + (palette(3.35) * 0.20) + vec3(0.0, 0.0, 0.05);
                en = mix(en, fcol, 0.40 + (0.45 * fl));
                en += palette(11.3) * (0.30 + (0.40 * fl));
            }
            col = en;
        }
        else
        {
            // Рельеф (mat 1) и земляная плоскость (mat 2): зелёный → коричневый по |x|.
            vec3 grass = palette(5.2) * vec3(0.55, 0.85, 0.55);
            vec3 rock = palette(1.2);
            float xm = abs(pos.x);
            vec3 base = mix(grass, rock, smoothstep(10.0, 80.0, xm));
            if (mat > 1.5)
            {
                // Земляная плоскость: холоднее и с мягкими полосами по z (ощущение скорости).
                base *= vec3(0.72, 0.80, 0.82);
                float gb = abs(fract(pos.z * 0.05) - 0.5) * 2.0;
                base *= 0.86 + (0.14 * smoothstep(0.1, 0.4, gb));
            }
            col = base * (0.24 + (0.90 * dif));
            col *= mix(vec3(1.0), palette(3.2), 0.28 * dif);
            col += palette(11.3) * fre * 0.55;

            // Дымка к горизонту (только рельеф, враг остаётся чётким).
            vec3 fogCol = mix(palette(11.3), palette(8.4), 0.45) * 0.85;
            float fog = smoothstep(140.0, FAR, d);
            col = mix(col, fogCol, fog * 0.92);
        }
    }
    else
    {
        col = sky_color(rd, time);
    }

    // --- Захват цели: два красных лазера от орудий к врагу (segm) ---
    if (lock > 0.5)
    {
        // Два орудия по бокам от носа (старт внизу по центру кадра, вне зон HUD),
        // лучи сходятся к врагу крест-накрест.
        vec3 g1 = ro + (eye * 10.0) - (right * 2.4) - (up * 6.0);
        vec3 g2 = ro + (eye * 10.0) + (right * 2.4) - (up * 6.0);
        vec2 s1 = segm(ro, rd, g1, enp + (right * 1.6) + (up * 0.8));
        vec2 s2 = segm(ro, rd, g2, enp - (right * 1.6) - (up * 0.8));
        float pulse = 0.68 + (0.32 * sin(time * 42.0));
        // Лазер не виден, если рельеф ближе ближайшей точки луча.
        float v1 = step(s1.y, dScene + 8.0);
        float v2 = step(s2.y, dScene + 8.0);
        float l1 = (1.0 - smoothstep(0.007, 0.019, s1.x)) * v1;
        float l2 = (1.0 - smoothstep(0.007, 0.019, s2.x)) * v2;
        vec3 las = (vec3(1.0, 0.03, 0.02) * (l1 + l2) * 2.4) + (vec3(1.0, 0.28, 0.14) * ((l1 * l1) + (l2 * l2)) * 0.6);
        col += las * pulse;
        // Красная подсветка кадра при захвате (вспышка палитры).
        col += palette(11.3) * 0.07 * (0.5 + (0.5 * sin(time * 36.0)));
    }

    // --- HUD в экранном пространстве ---
    // Blip врага для радара: боковое/вертикальное смещение относительно камеры.
    vec2 blip = vec2(dot(rel, right), dot(rel, up) - 22.0) / 130.0;
    blip = clamp(blip, vec2(-0.37), vec2(0.37));
    if (length(blip) > 0.37)
    {
        blip = normalize(blip) * 0.37;
    }

    // Экранная позиция врага (как в референсе: rel / (0.75 * dot(rel, eye))),
    // с учётом крена; ew — она же в уже искажённых координатах HUD.
    float relEye = max(dot(rel, eye), 1.0);
    vec2 es = mm2(-roll) * (vec2(dot(rel, right), dot(rel, up)) / (0.75 * relEye));
    float ev = step(abs(es.x), aspect * 0.93) * step(abs(es.y), 0.92);
    vec2 ew = es * 2.0 * (1.29 - (0.3 * length(es)));

    float seek = lock * (0.62 + (0.38 * sin(time * 26.0)));
    vec4 hud = makeHud(p, time, blip, ew, ev, seek, floor(mod(enDist, 1000.0)));
    col = (col * (1.0 - hud.a)) + hud.rgb;

    // --- CRT: сканлайн-воббл в самом конце (формула референса) ---
    col *= 1.0 + ((sin(UV.y * 1.3 * res.x) * 0.15) * (sin((UV.y * 10.0) + (time * 410.0)) * 0.4));

    COLOR = vec4(clamp(col, 0.0, 1.0), 1.0);
}
