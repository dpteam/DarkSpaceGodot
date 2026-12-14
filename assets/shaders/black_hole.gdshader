shader_type canvas_item;
render_mode blend_mix;

#include "res://assets/shaders/lib/common.gdshaderinc"

// ============================================================================
// Dark Space — процедурная чёрная дыра с гравитационно-линзированным диском
// (полноэкранный canvas_item, без единой текстуры).
//
// ИСТОЧНИК: много-проходный Shadertoy-шейдер «Black hole» из референса
// владельца проекта (docs/ref-blackhole.glsl.txt, использование разрешено).
// Оригинал состоял из 4 проходов: color (ray Marching), blur/bloom (бикубические
// октавы), composite (тонмаппинг/контраст) и main (200 шагов объёмного
// raymarch). Текстуры оригинала: iChannel0 — 3D-шум, iChannel1 — палитра,
// iChannel2 — предыдущий кадр (temporal AA).
//
// ЧТО ЗАМЕНЕНО ПРИ ПОРТЕ (текстур и сэмплеров нет вообще):
//   - 200 шагов → quality 1..4 = 12 / 20 / 32 / 48 шагов (по умолчанию 2 = 20).
//     Шаг = far / steps / radius_scale; при 640×480 и Compatibility/ANGLE (RDP)
//     200 шагов с шумом на каждом — нереальный бюджет. Здесь шум считается
//     только при пересечении плоскости диска (2–3 вызова ds_noise3 на
//     пересечение), а туманность/ореол — аналитически на каждом шаге;
//   - WarpSpace сохранён: на каждом шаге луч подтягивается к сингулярности
//     dir = normalize(dir + normalize(-p) * warp_strength / (dot(p,p)+eps) / steps).
//     Как и в оригинале, суммарный изгиб не зависит от числа шагов (множитель
//     1/steps компенсирует длину шага), но при малом quality интегрируется грубее;
//   - iChannel0 (3D-шум) → ds_noise3 из common.gdshaderinc: 2–3 вызова на
//     пересечение плоскости диска (крупные облака + кольцевые полосы; третий —
//     мелкая рябь при quality≥2) вместо произведения 5 + 6 октав оригинала;
//   - iChannel1 (палитра) → процедурный градиент color_hot → color_mid →
//     color_outer по нормализованному радиусу диска (t = 0 у inner, 1 у outer);
//   - iChannel2 / temporal AA → удалены: нет зависимости от предыдущего кадра,
//     нет дрожания и накопления (детерминированный кадр при том же TIME);
//   - отдельные проходы blur/bloom и composite → свёрнуты в один проход:
//     ореол тора (Haze) и мягкое свечение плоскости диска (bloom) копятся в
//     тех же шагах луча без шума и без второго рендера; фон — процедурные
//     звёзды по финальному (уже изогнутому) направлению луча;
//   - iTime → TIME * speed; iMouse → cam_yaw / cam_pitch / cam_height и
//     медленный авторотационный доворот cam_yaw + TIME * speed * cam_yaw_speed;
//   - UV полного экрана + resolution (aspect), а не FRAGCOORD/resolution:
//     при stretch canvas_items FRAGCOORD в физических пикселях окна, а
//     resolution — в логических 640×480 (см. опыт star_plasma.gdshader).
//
// КАК УСТРОЕН КАДР:
//   1. Камера: eyepos на орбите радиуса cam_distance вокруг начала координат,
//      eyevec = normalize(forward*6 + right*ndc.x + up*ndc.y) — как в ref;
//      ndc = (UV*2-1) с aspect по X и перевёрнутым Y (UV.y растёт вниз).
//   2. Луч шагает по 15 единицам (FAR) в нормированных координатах p/radius_scale.
//      Войдя в сферу тени (|p| < 0.45) или пересекши её на отрезке, луч
//      завершается: остаток фона чёрный. Иначе после шагов остаётся фон.
//   3. Диск: наклонная плоскость (disc_tilt вокруг X, локальная y = 0).
//      Если отрезок p→next пересёк плоскость в кольце [inner, outer], в точке
//      пересечения считаются газ, pcurve-покрытие, толщина слоя и цвет.
//      Это даёт чёткое кольцо и линзированные верхние/нижние дуги даже при
//      20 шагах, когда тонкий слой (thickness = 0.1) иначе был бы пропущен.
//   4. Туманность: на каждом шаге — расстояние до тора радиуса 1.0 (трубка
//      0.012) в плоскости диска; вклад 1/(d²+eps) копится как аддитивное
//      свечение glow_color (аналог Haze из ref). Дополнительно для escaped-лучей
//      один раз добавляется тонкое фотонное кольцо по минимальному приближению
//      луча к сфере фотонов (0.70) — оно не зависит от шага и не размазывается.
//   5. Постобработка: тонмаппинг в духе ref (exposure → pow 1.5 → x/(1+x) →
//      обратная степень → smoothstep-контраст → тёплый подъём → гамма 0.7/2.2)
//      и COLOR = vec4(clamp(col, 0, 1), 1.0). Альфа композитинга внутри луча
//      обычная: emission добавляется с весом (1 - alpha), alpha растёт.
//
// UNIFORMS:
//   seed              — сид рисунка газа, звёзд фона (сдвиг шума);
//   speed             — множитель времени: завихрение диска и авто-доворот камеры;
//   intensity         — яркость эмиссии диска/свечения до тонмаппинга;
//   exposure          — экспозиция в тонере (0.05..4.0);
//   quality           — 1..4 → 12/20/32/48 шагов (по умолчанию 2);
//   resolution        — логический размер кадра для aspect (640×480);
//   disc_inner        — внутренний радиус диска (0.55 в нормированных ед.);
//   disc_outer        — внешний радиус диска (5.85);
//   disc_tilt         — наклон плоскости диска вокруг X, радианы (0.25);
//   cam_distance      — расстояние камеры от центра (10.0; FAR=15 покрывает);
//   cam_height        — вертикальное смещение камеры (0.35);
//   cam_yaw           — детерминированный базовый азимут камеры, радианы;
//   cam_pitch         — детерминированный угол подъёма камеры, радианы;
//   cam_yaw_speed     — скорость авто-доворота камеры, рад/с (0.08);
//   color_hot         — горячий внутренний цвет (тёплый белый);
//   color_mid         — средний оранжевый цвет;
//   color_outer       — холодный внешний синий цвет;
//   glow_color        — цвет ореола/фотонного кольца (тёплый);
//   bloom_strength    — сила свёрнутых ореолов (тор + мягкое свечение диска +
//                       фотонное кольцо; 0 — полностью отключить их);
//   radius_scale      — масштаб всей чёрной дыры относительно камеры (1.0):
//                       масштабируются радиусы, тень, тор и сила линзирования;
//   warp_strength     — коэффициент изгиба луча (5.0 как в оригинале).
//
// ПРОИЗВОДИТЕЛЬНОСТЬ (Compatibility/ANGLE, RDP):
//   quality=1: 12 шагов, 2 вызова ds_noise3 на пересечение (≤ 5 пересечений);
//   quality=2 (по умолчанию): 20 шагов, 3 вызова ds_noise3 на пересечение,
//     не более 5 пересечений с шумом → строгий потолок 15 вызовов ds_noise3
//     на пиксель (типично 1–3 пересечения → 3–9 вызовов);
//   quality=3: 32 шага, 3 вызова × ≤ 8 пересечений = ≤ 24 вызова;
//   quality=4: 48 шагов, тот же потолок ≤ 24 вызова.
//   Шум (8 хэшей ds_hash13 + трилинейная интерполяция) — только на плоскости
//   диска; изгиб, тор, ореол, фотонное кольцо и звёзды фона — без шума.
//   Это укладывается в ориентир ≤ 25–35 шумовых выборок на пиксель и на
//   порядок дешевле оригинала с 200 шагами и шумом на каждом.
//   Для RDP рекомендуется рендерить в SubViewport 320×240 (или 320×180) и
//   растягивать nearest-фильтром: Ps1Overlay (пикселизация ×2) всё равно
//   квантует картинку до 320×240, а стоимость падает в 4 раза. При 640×480
//   используйте quality=1–2; quality=3–4 — для стоп-кадра/заставки.
//
// ГДЕ ИСПОЛЬЗОВАТЬ: фон события «прыжок через чёрную дыру»/сюжетной вставки,
// фон экрана путеводителя или меню, небо/оверлей системы с чёрной дырой.
// НЕ использовать как фон планеты главного меню (planet_background.gdshader).
// ============================================================================

uniform float seed = 0.0;
uniform float speed : hint_range(0.0, 4.0) = 1.0;
uniform float intensity : hint_range(0.0, 4.0) = 1.0;
uniform float exposure : hint_range(0.05, 4.0) = 1.0;
uniform int quality : hint_range(1, 4) = 2;
uniform vec2 resolution = vec2(640.0, 480.0);

uniform float disc_inner : hint_range(0.25, 2.0) = 0.55;
uniform float disc_outer : hint_range(2.0, 10.0) = 5.85;
uniform float disc_tilt : hint_range(-1.2, 1.2) = 0.25;

uniform float cam_distance : hint_range(5.0, 14.0) = 10.0;
uniform float cam_height : hint_range(-4.0, 4.0) = 0.35;
uniform float cam_yaw = 0.0;
uniform float cam_pitch : hint_range(-0.8, 0.8) = 0.0;
uniform float cam_yaw_speed : hint_range(-1.0, 1.0) = 0.08;

uniform vec3 color_hot : source_color = vec3(1.0, 0.85, 0.65);
uniform vec3 color_mid : source_color = vec3(1.0, 0.45, 0.15);
uniform vec3 color_outer : source_color = vec3(0.35, 0.45, 1.0);
uniform vec3 glow_color : source_color = vec3(1.0, 0.72, 0.42);
uniform float bloom_strength : hint_range(0.0, 3.0) = 1.0;
uniform float radius_scale : hint_range(0.4, 2.5) = 1.0;
uniform float warp_strength : hint_range(0.0, 10.0) = 5.0;

// Константы геометрии в нормированных единицах (до умножения на radius_scale).
const float BH_FAR = 15.0;          // длина луча в мире, как far в оригинале
const float BH_SHADOW_RADIUS = 0.45; // сфера тени (|p| < 0.45)
const float BH_EPS = 1e-4;           // сглаживание 1/r² в WarpSpace
const float BH_DISC_THICKNESS = 0.1; // толщина газового слоя из GasDisc
const float BH_TORUS_RADIUS = 1.0;   // большой радиус Haze-тора
const float BH_PHOTON_RADIUS = 0.70; // радиус сферы фотонов (1.5 × тень ≈ 0.675)
const float BH_TORUS_TUBE = 0.012;   // трубка тора (в ref 0.01)
const float BH_TORUS_Y = 0.04;       // сдвиг тора по нормали диска
const float BH_TORUS_FALLOFF = 0.02; // смягчение 1/(d²+eps) под грубый шаг

// Нормализованная координата радиуса диска: 0 — inner, 1 — outer.
float bh_disc_t(float radius, float inner, float outer)
{
    return clamp((radius - inner) / max(outer - inner, 0.001), 0.0, 1.0);
}

// Палитра диска: горячий белый → оранжевый → тёмный багровый → холодный
// синий. Тёмная багровая середина нужна, чтобы прямой микс оранжевого и
// синего не давал грязно-серый оттенок.
vec3 bh_palette(float t)
{
    vec3 c = mix(color_hot, color_mid, smoothstep(0.0, 0.15, t));
    vec3 ember = color_mid * vec3(0.55, 0.36, 0.75);
    c = mix(c, ember, smoothstep(0.16, 0.32, t));
    c = mix(c, color_outer, smoothstep(0.32, 0.66, t));
    return c;
}

// Кривая pcurve(x, a, b) из оригинала: нормированная бета-функция,
// максимум в x = a/(a+b). Для (4.0, 0.9) пик при x ≈ 0.816.
float bh_pcurve(float x, float a, float b)
{
    float xc = clamp(x, 0.0, 1.0);
    float ab = a + b;
    float k = pow(ab, ab) / (pow(a, a) * pow(b, b));
    return k * pow(xc, a) * pow(max(1.0 - xc, 0.0), b);
}

// Наклонная система координат диска: локальная y = 0 — плоскость диска.
// Поворот вокруг X на disc_tilt: дальняя сторона (z > 0) поднимается вверх,
// поэтому камера с положительным cam_height видит диск слегка сверху.
vec3 bh_to_disc(vec3 p, float ct, float st)
{
    return vec3(p.x, (p.y * ct) - (p.z * st), (p.y * st) + (p.z * ct));
}

// Процедурный газ диска. Возвращает плотность 0..1; 2 вызова ds_noise3 при
// quality=1 и 3 — при quality ≥ 2. Никаких текстур: крупные облака в
// закрученных декартовых координатах + кольцевые полосы на цилиндре
// (cos угла, sin угла, log радиуса) дают спицы и кольца без шва на ±PI.
float bh_disc_gas(vec3 dp, float radius, float t, vec3 shift)
{
    // Дифференциальное вращение: внутренние слои обгоняют внешние,
    // поэтому газ закручивается спиралью. Статический закрут — логарифма.
    // Скорость подобрана как «медленное течение»: ~0.45 рад/с у inner и
    // ~0.16 рад/с у outer при speed=1 (полный оборот внутреннего края ~14 с).
    float swirl = (0.10 + (0.35 / (0.6 + radius))) * t;
    float spiral = (-1.15 * log(radius + 0.35)) + swirl;
    vec2 q = ds_rot(dp.xz, spiral);

    // 1) Крупные облака/клочья в закрученных координатах.
    float n_cloud = ds_noise3(
        vec3(q.x * 1.85, t * 0.12, q.y * 1.85) + shift);

    // 2) Полосы: угол на цилиндре (без разрыва на ±PI) и log-радиус.
    // Частоты подобраны под 320×240: витки читаются, но не превращаются в кашу.
    float ang = atan(q.y, q.x);
    float rad = log(radius + 0.25);
    vec2 ring = vec2(cos(ang), sin(ang));
    float n_band = ds_noise3(
        vec3(ring * 3.8, (rad * 7.4) + (t * 0.07)) + shift.yzx);

    float gas = (n_cloud * 0.56) + (n_band * 0.44);

    // Явные спиральные полосы, модулированные шумом: «bands» из референса,
    // где газ читается как слоистые витки вокруг дыры.
    float bands = 0.5 + (0.5 * sin((rad * 27.0) - (ang * 3.0) + (n_band * 6.5) - (t * 0.35)));
    bands = smoothstep(0.15, 0.85, bands);
    gas = mix(gas, (gas * 0.58) + (bands * 0.42), 0.55);

    // 3) Мелкая рябь: на quality=1 отключена, с quality=2 — 3-й вызов шума.
    if (quality >= 2)
    {
        float n_fine = ds_noise3(
            vec3(ring * 7.6, (rad * 14.5) - (t * 0.12)) + shift.zxy);
        gas = (gas * 0.76) + (n_fine * 0.24);
    }

    return smoothstep(0.38, 0.62, gas);
}

// Процедурный фон: очень тёмный градиент + редкие звёзды. Направление луча
// уже изогнуто гравитацией, поэтому фон автоматически линзируется у дыры.
vec3 bh_background(vec3 dir, vec3 star_shift)
{
    vec3 col = mix(vec3(0.008, 0.011, 0.026), vec3(0.001, 0.002, 0.006),
        clamp(length(dir.xy) * 0.55, 0.0, 1.0));

    // Гномоническая проекция вблизи оси +Z: в пределах обзора нет шва.
    vec2 sp = (dir.xy / max(abs(dir.z), 0.22)) * 46.0;
    sp += star_shift.xy;
    vec2 cell = floor(sp);
    vec2 f = fract(sp) - 0.5;
    vec4 h = ds_hash42(cell);
    vec2 off = (h.xy - 0.5) * 0.72;
    float d = length(f - off);
    float star = smoothstep(0.09, 0.0, d) * step(0.86, h.z);
    vec3 tint = mix(vec3(0.62, 0.78, 1.0), vec3(1.0, 0.86, 0.68), h.w);
    col += tint * (star * (0.35 + (0.9 * h.w)));

    // Вторая, более редкая и мелкая сетка звёзд.
    vec2 sp2 = (sp * 1.73) + vec2(13.7, 7.1);
    vec2 cell2 = floor(sp2);
    vec2 f2 = fract(sp2) - 0.5;
    vec4 h2 = ds_hash42(cell2 + vec2(5.3, 2.9));
    float d2 = length(f2 - ((h2.xy - 0.5) * 0.72));
    float star2 = smoothstep(0.07, 0.0, d2) * step(0.90, h2.z);
    col += mix(vec3(0.72, 0.84, 1.0), vec3(1.0, 0.92, 0.8), h2.w)
        * (star2 * (0.3 + (0.7 * h2.w)) * 0.7);

    return col;
}

void fragment()
{
    // --- Координаты кадра и аспект (UV полного экрана, не FRAGCOORD) ---
    vec2 res = max(resolution, vec2(1.0));
    float aspect = res.x / res.y;
    // UV.y растёт вниз, поэтому для мировой оси up переворачиваем знак.
    vec2 ndc = vec2((UV.x * 2.0) - 1.0, 1.0 - (UV.y * 2.0));
    ndc.x *= aspect;

    float t = TIME * speed;
    float scale = max(radius_scale, 0.05);

    // --- Число шагов из quality (12 / 20 / 32 / 48 вместо 200) ---
    int steps = 12;
    if (quality >= 4)
    {
        steps = 48;
    }
    else if (quality == 3)
    {
        steps = 32;
    }
    else if (quality == 2)
    {
        steps = 20;
    }
    float fsteps = float(steps);
    float inv_steps = 1.0 / fsteps;

    // --- Камера: орбита вокруг начала координат (в мире), марш в p/scale ---
    float yaw = cam_yaw + (t * cam_yaw_speed);
    float pitch = cam_pitch;
    float cp = cos(pitch);
    vec3 eyepos_world = vec3(
        sin(yaw) * cp * cam_distance,
        cam_height + (sin(pitch) * cam_distance),
        -cos(yaw) * cp * cam_distance);
    vec3 eyepos = eyepos_world / scale;

    vec3 forward = normalize(-eyepos_world);
    vec3 right = normalize(cross(vec3(0.0, 1.0, 0.0), forward));
    vec3 up = cross(forward, right);
    vec3 dir = normalize((forward * 6.0) + (right * ndc.x) + (up * ndc.y));

    // --- Наклон диска и общие константы ---
    float ct = cos(disc_tilt);
    float st = sin(disc_tilt);
    float inner = max(disc_inner, 0.1);
    float outer = max(disc_outer, inner + 0.2);
    float shadow_r2 = BH_SHADOW_RADIUS * BH_SHADOW_RADIUS;
    vec3 shift = vec3(seed * 0.37, seed * 0.71, seed * 1.13);

    // Длина шага в нормированных единицах: в мире луч проходит ровно FAR.
    float step_len = (BH_FAR * inv_steps) / scale;

    vec3 p = eyepos;
    float prev_y = bh_to_disc(p, ct, st).y;

    // Пре-мультиплицированное накопление: col — уже умноженное на alpha,
    // trans — оставшаяся прозрачность (1 - alpha).
    vec3 col = vec3(0.0);
    vec3 glow_acc = vec3(0.0); // ореолы (bloom/Haze), видны только вне тени
    float trans = 1.0;
    float min_r = 1e9; // минимальное приближение луча к центру (для фотонного кольца)
    bool captured = false;

    // Жёсткий потолок числа шумовых выборок на пиксель: у лучей, закрученных
    // вокруг фотонной сферы, пересечений плоскости может быть много, но после
    // нескольких слоёв газа trans уже мал. quality=1: ≤ 5 × 2 = 10 вызовов;
    // quality=2: ≤ 5 × 3 = 15; quality=3–4: ≤ 8 × 3 = 24 (ориентир ≤ 25–35).
    int gas_hits = 0;
    int max_gas_hits = (quality >= 3) ? 8 : 5;

    for (int i = 0; i < 48; i++)
    {
        if (i >= steps)
        {
            break;
        }

        // --- WarpSpace: тот же закон изгиба, что в оригинале ---
        float r2 = dot(p, p);
        float inv_r = inversesqrt(max(r2, 1e-8));
        vec3 bend = (-p * inv_r) * (warp_strength * inv_steps / (r2 + BH_EPS));
        dir = normalize(dir + bend);

        vec3 next_p = p + (dir * step_len);
        vec3 mid = (p + next_p) * 0.5;
        float mid_r2 = dot(mid, mid);

        // --- 1) Пересечение плоскости диска на отрезке p → next_p ---
        vec3 dn = bh_to_disc(next_p, ct, st);
        float next_y = dn.y;
        bool crossed = ((prev_y < 0.0) && (next_y >= 0.0))
            || ((prev_y > 0.0) && (next_y <= 0.0));
        if (crossed)
        {
            float frac = clamp(prev_y / (prev_y - next_y), 0.0, 1.0);
            vec3 cpnt = mix(p, next_p, frac);
            vec3 dp = bh_to_disc(cpnt, ct, st);
            dp.y = 0.0;
            float radius = length(dp.xz);

            if ((radius > inner) && (radius < outer) && (gas_hits < max_gas_hits))
            {
                gas_hits++;
                float rt = bh_disc_t(radius, inner, outer);
                float rg = 1.0 - rt;

                // Толщина слоя: наклонный луч проходит сквозь газ дольше.
                vec3 ddir = bh_to_disc(dir, ct, st);
                float inc = max(abs(ddir.y), 0.18);
                float slab = BH_DISC_THICKNESS / inc;

                float gas = bh_disc_gas(dp, radius, t, shift);
                float profile = bh_pcurve(rg, 4.0, 0.9);

                // Оптическая толщина: pcurve * газ * путь в слое * 0.7 (ref).
                float tau = profile * (0.15 + (0.85 * gas)) * slab * 5.6;
                float alpha = 1.0 - exp(-tau);

                // Цвет: палитра + горячий внутренний ореол (dustGlow из ref,
                // смягчённый конечной константой вместо полюса 1/(1-rg)^2).
                vec3 base = bh_palette(rt);
                float inner_glow = 1.0 / ((rt * rt * 260.0) + 0.16);
                vec3 hot_core = mix(color_hot, vec3(1.0), 0.25);
                vec3 dust = base * (0.35 + (1.55 * gas))
                    + hot_core * (inner_glow * (0.20 + (0.80 * gas)) * 0.8);
                // Внешние холодные края тусклее, чтобы не заливать весь кадр.
                dust *= 1.0 - (0.38 * smoothstep(0.55, 1.0, rt));

                // 0.27 — калибровка яркости под тонмаппинг (exposure=1 нейтрален).
                col += trans * alpha * dust * (intensity * 0.27);
                glow_acc *= 1.0 - alpha;
                trans *= 1.0 - alpha;
            }
        }

        // --- 2) Аналитический ореол диска (свёрнутый bloom из ref) ---
        // Считается по расстоянию до плоскости диска; шум не нужен.
        if (!captured && (bloom_strength > 0.0) && (mid_r2 > shadow_r2))
        {
            vec3 bdp = bh_to_disc(mid, ct, st);
            float br = length(bdp.xz);
            if ((br > (inner - 0.25)) && (br < (outer + 0.75)))
            {
                float bt = bh_disc_t(br, inner, outer);
                float fade = pow(abs(br - inner) + 0.4, 4.0) * 0.04;
                float bloom_factor = 1.0 / ((bdp.y * bdp.y * 28.0) + fade + 0.03);
                float halo = pow(bloom_factor, 1.25) * inv_steps * 0.055;
                vec3 hcol = bh_palette(bt);
                hcol = mix(hcol, color_hot, 0.35 / (1.0 + (bt * 5.0)));
                glow_acc += trans * hcol * (halo * bloom_strength * intensity);
            }
        }

        // --- 3) Туманность-тор (Haze): тонкое кольцо вокруг дыры ---
        if (!captured && (bloom_strength > 0.0) && (mid_r2 > shadow_r2))
        {
            vec3 hdp = bh_to_disc(mid, ct, st);
            float ring_rad = length(hdp.xz) - BH_TORUS_RADIUS;
            float torus_d = abs(length(vec2(ring_rad, hdp.y - BH_TORUS_Y)) - BH_TORUS_TUBE);
            float bloom_disc = 1.0 / ((torus_d * torus_d) + BH_TORUS_FALLOFF);
            // Аналог color += col * bloomDisc * (2.9 / ITERATIONS) * (1-alpha),
            // но с нормировкой на 1/steps и мягким ядром под грубый шаг.
            float haze = bloom_disc * (2.2 * inv_steps);
            glow_acc += trans * glow_color * (haze * bloom_strength * intensity * 0.03);
        }

        p = next_p;
        prev_y = next_y;

        // --- 4) Терминация: сфера тени (проверка точки и отрезка) ---
        // Отрезок ловит горизонт и при quality=1, когда шаг больше диаметра.
        vec3 seg = next_p - mid;
        float seg_len2 = max(dot(seg, seg), 1e-8);
        float tc = clamp(-dot(mid, seg) / seg_len2, -1.0, 1.0);
        // Ближайшая к центру точка на отрезке p→next: mid + seg*tc, |tc| ≤ 1.
        vec3 closest = mid + (seg * tc);
        float closest_r2 = dot(closest, closest);
        min_r = min(min_r, sqrt(closest_r2));
        if ((closest_r2 < shadow_r2) || (dot(next_p, next_p) < shadow_r2))
        {
            captured = true;
            break;
        }
    }

    // --- Фон и фотонное кольцо: только для лучей, не попавших в тень ---
    if (!captured)
    {
        // Ореолы копятся отдельно и попадают в кадр только для escaped-лучей:
        // иначе для лучей, канувших в тень, гладкое свечение заливало бы центр
        // чёрного диска серым пятном (особенно заметно на quality=3–4).
        col += glow_acc;

        // Фотонное кольцо: узкий ореол для лучей с минимальным приближением
        // к сфере фотонов (0.70). Добавляется один раз на весь луч (а не на
        // каждый шаг), поэтому не зависит от дискретизации и не размазывается
        // по толще диска; это аналитическая замена части Haze/bloom-проходов.
        float ring_d = (min_r - BH_PHOTON_RADIUS) / 0.10;
        float photon_ring = exp(-(ring_d * ring_d)) * 0.75;
        col += trans * glow_color * (photon_ring * bloom_strength * intensity * 0.27);

        col += trans * bh_background(dir, shift) * intensity;
    }

    // --- Тонмаппинг в духе composite-прохода оригинала ---
    // Свёрнутые bloom/Haze уже в col; exposure заменяет масштаб 0.0001/200.
    col = max(col * exposure, vec3(0.0));
    col = pow(col, vec3(1.5));
    col = col / (1.0 + col);
    col = pow(col, vec3(1.0 / 1.5));
    col = clamp(col, 0.0, 1.0);
    col = col * col * (3.0 - (2.0 * col));
    col = pow(col, vec3(1.30, 1.20, 1.0));
    col = clamp(col * 1.01, 0.0, 1.0);
    col = pow(col, vec3(0.7 / 2.2));

    COLOR = vec4(clamp(col, 0.0, 1.0), 1.0);
}
