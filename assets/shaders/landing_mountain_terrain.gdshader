shader_type canvas_item;
render_mode blend_mix;

// Dark Space — полноэкранный процедурный облёт горного каньона (mountain/canyon flyover).
// canvas_item; без текстур, iChannel, iMouse, TAA и motion blur.
//
// Источник: референс владельца проекта «mountain/canyon flyover terrain»
// (docs/ref-mountain-terrain.glsl.txt). Перенесённые формулы:
//   hash31(p) = fract(sin(dot(p, (157, 113, 7))) * 45758.5453);
//   hash21(p) = fract(sin(dot(p, (41, 289))) * 45758.5453);
//   hash33(p) = fract(vec3(2097152, 262144, 32768) * sin(dot(p, (7, 157, 113))));
//   n3D / n2D — value noise (smoothstep-интерполяция углов);
//   terrain(p): p /= 8; p += 0.5; 5 октав res += n2D(p) * a;
//     p = mat2(1, -.75, .75, 1) * p * 2.72; sum += a; a *= -.5 / 1.7; return res / sum;
//   path(z) = vec2(sin(z * .075) * 8, cos(z * .1) * .75);
//   smax(a, b, s): h = clamp(.5 + .5 * (a - b) / s, 0, 1); mix(b, a, h) + h * (1 - h) * s;
//   map(p): trSf = terrain(p.xz); p.xy -= path(p.z);
//     ca = abs(p.xy * vec2(1, .7) + (0, -2.75));
//     n = smax(6 - mix(length(ca), max(ca.x, ca.y), .25), p.y - 1.75, 2) + (.5 - trSf) * 4;
//   trace: d = map; стоп при abs(d) < .001 * (t * .025 + 1) или t > FAR (80); t += d * .7;
//   getNormal — 4 тапа (тетраэдр); softShadow k = 16; calcAO sca *= .7, множитель 1.5;
//   fmap(p) = n3D(p * (1, 4, 1) / 400) * .57 + n3D(p * 4) * .28 + n3D(p * 8) * .15 (облака);
//   getSky: градиент неба + тёплый горизонт pow(1 - rd.y, 3) * .25 + солнечное гало pow5/pow64/pow512;
//     облака только при t >= FAR;
//   doColor: порода + зелёные вершины (smoothstep(.7, 1, n.y)), diff/spec pow64, AO * shadow, fresnel, atten;
//   камера: ro = (0, 0, T) + path(T), lk вперёд по пути, lp = ro + (8, FAR * .26, FAR * .52) * 3,
//     FOV = pi / 3, крен от пути; финальный туман smoothstep(0, .95, t / FAR) в небо;
//     виньетка pow(16 * uv.x * uv.y * (1 - uv.x) * (1 - uv.y), .125) * .75 + .25; sqrt-гамма.
//
// Адаптация под Godot 4.7.2 Compatibility/ANGLE (RDP, PS1 640x480):
//   - шаги марша: 28 / 48 / 72 для quality = 1 / 2 / 3 (вместо 160); t += d * .7, FAR = 80;
//     iterations_override > 0 задаёт ручное число шагов (8..72);
//   - softShadow: 8 / 12 / 16 шагов (вместо 48), k = 16; calcAO: 3 / 4 / 5 тапов (вместо 5 всегда);
//   - tex3D/texture(rock) заменены процедурной породой: слоистые пласты n3D (вытянуты по высоте) +
//     пятнистость/прожилки (n3D пластов + базовый h0) ; зелень на пологих верхах smoothstep(.7, 1, n.y + шум);
//   - texBump (трипланарный градиент яркости текстуры) заменён процедурным bump: 3 выборки n3D
//     (базовая h0 + два сдвига по касательным t1/t2 к нормали) — конечная разность шума без текстур;
//   - cloudLayers упрощён: вместо 4-шагового марша 2 сэмпла fmap (базовая плотность + сдвиг к солнцу
//     для самозатенения/подсветки) + 1 сэмпл n3D (рваный верхний слой); только для неба (t >= FAR),
//     с затуханием у горизонта и вдали; sun-forward glow через pow(dot(rd, sun))^6/^40;
//     в fmap две мелкие октавы (p*4, p*8) домножаются на LOD-коэффициент 0.012 (fmapLod): в референсе
//     они субпиксельны и усредняются 4 шагами марша с джиттером, без TAA это был бы просто шум;
//     координаты облаков — виртуальная палуба в 3× масштабе (большие массы/деталь читаются на 640×480);
//   - getSky: тёплый горизонт, ниже горизонта — дымка fog_color (чтобы «окна» каньона вниз читались
//     как дымка, а не чёрные дыры); солнечный диск + гало; цвета — линейные uniform'ы (без source_color),
//     на выходе экспозиция -> sqrt-гамма -> виньетка;
//   - seed сдвигает фазу полёта по z, рельеф (xz), шум породы/облаков; time_override >= 0 фиксирует время.
//
// Бюджет на пиксель (quality = 2, 48 шагов; n3D = 8 хэшей hash31, n2D = 4 хэша hash21):
//   рельеф: один map() = terrain() = 5 * n2D = 20 hash21; марш до 48 map (+ getNormal 4 map,
//     softShadow до 12 map, calcAO 4 map) — худший случай ~68 map, типично 15–35;
//   шейдинг попадания: 4 * n3D = 32 hash31 (пласты band + bump h0/h1/h2) — 4 вызова 3D-шума;
//   небо с облаками (t >= FAR): 2 * fmapLod + 1 * n3D = 7 * n3D = 56 hash31 (референс: 4 шага
//     облачного марша с fmap на каждый + текстуры);
//   суммарно 3D-шум: 4 вызова n3D (32 hash31) на попадание, 7 вызовов (56 hash31) на небо с облаками —
//     вместо triplanar tex3D/texBump (12+ текстурных выборок) и 48-шаговых теней; основная стоимость —
//     n2D-рельеф (20 hash21 на map) в марше/нормали/тенях/AO.
//   Для RDP/ANGLE рекомендуется SubViewport 320x240 (или quality = 1: 28 шагов, 8 теней, 3 AO);
//   на 640x480 при quality = 2 шейдер рассчитан на верхнюю границу разумного.
//
// Использование: ColorRect на весь экран с ShaderMaterial; текстуры не нужны.
//   resolution — размер вьюпорта (обновлять при изменении размера/SubViewport);
//   quality 1..3 — 28/48/72 шага марша, 8/12/16 теней, 3/4/5 AO; iterations_override — ручные шаги (8..72);
//   seed, speed, time_override (-1 = TIME * speed);
//   roll_amount — крен камеры в поворотах (0 = без крена);
//   cloud_altitude / cloud_amount / fog_amount / bump_strength — облака, дымка, рельефность породы;
//   rock_light_color / rock_dark_color / grass_green / sky_color / sky_horizon_color / sun_color /
//     fog_color / cloud_light_color / cloud_dark_color — палитра (линейные значения до sqrt-гаммы);
//   exposure, gamma (0.5 = sqrt), vignette (1.0 = виньетка референса).

uniform vec2 resolution = vec2(640.0, 480.0);
uniform float seed = 0.0;
uniform float speed = 1.0;
uniform int quality : hint_range(1, 3) = 2;
uniform int iterations_override = 0; // 0 — авто (28/48/72); >0 — ручное число шагов (8..72)
uniform float time_override = -1.0;  // >=0 — фиксированное время (кадры/отладка), -1 — TIME*speed
uniform float roll_amount : hint_range(0.0, 1.0) = 1.0;
uniform float cloud_altitude : hint_range(8.0, 60.0) = 13.0;
uniform float cloud_amount : hint_range(0.0, 1.0) = 0.75;
uniform float fog_amount : hint_range(0.0, 1.0) = 1.0;
uniform float bump_strength : hint_range(0.0, 2.0) = 0.6;

uniform vec3 rock_light_color = vec3(0.58, 0.41, 0.26);
uniform vec3 rock_dark_color = vec3(0.19, 0.125, 0.10);
uniform vec3 grass_green = vec3(0.11, 0.31, 0.06);
uniform vec3 sky_color = vec3(0.045, 0.20, 0.60);
uniform vec3 sky_horizon_color = vec3(0.46, 0.60, 0.84);
uniform vec3 sun_color = vec3(1.0, 0.86, 0.62);
uniform vec3 fog_color = vec3(0.54, 0.65, 0.81);
uniform vec3 cloud_light_color = vec3(0.86, 0.84, 0.82);
uniform vec3 cloud_dark_color = vec3(0.22, 0.28, 0.42);

uniform float exposure : hint_range(0.2, 4.0) = 1.0;
uniform float gamma : hint_range(0.3, 1.0) = 0.5;
uniform float vignette : hint_range(0.0, 1.0) = 1.0;

const float FAR = 80.0;
const float FOV_HALF = 0.5235988; // pi / 6 (полный FOV = pi / 3)
const float CLOUD_LOD = 0.012;    // LOD-множитель мелких октав fmap (см. fmapLod)
const int MAX_STEPS = 72;

// ---------------------------------------------------------------------------------------------
// Хэши и шум референса
// ---------------------------------------------------------------------------------------------

float hash31(vec3 p)
{
    return fract(sin(dot(p, vec3(157.0, 113.0, 7.0))) * 45758.5453);
}

float hash21(vec2 p)
{
    return fract(sin(dot(p, vec2(41.0, 289.0))) * 45758.5453);
}

vec3 hash33(vec3 p)
{
    return fract(vec3(2097152.0, 262144.0, 32768.0) * sin(dot(p, vec3(7.0, 157.0, 113.0))));
}

// n3D: 3D value noise, 8 хэшей hash31, smoothstep-интерполяция.
float n3D(vec3 p)
{
    vec3 i = floor(p);
    vec3 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float n000 = hash31(i + vec3(0.0, 0.0, 0.0));
    float n100 = hash31(i + vec3(1.0, 0.0, 0.0));
    float n010 = hash31(i + vec3(0.0, 1.0, 0.0));
    float n110 = hash31(i + vec3(1.0, 1.0, 0.0));
    float n001 = hash31(i + vec3(0.0, 0.0, 1.0));
    float n101 = hash31(i + vec3(1.0, 0.0, 1.0));
    float n011 = hash31(i + vec3(0.0, 1.0, 1.0));
    float n111 = hash31(i + vec3(1.0, 1.0, 1.0));
    return mix(
        mix(mix(n000, n100, f.x), mix(n010, n110, f.x), f.y),
        mix(mix(n001, n101, f.x), mix(n011, n111, f.x), f.y),
        f.z);
}

// n2D: 2D value noise референса, 4 хэша hash21 (дешевле n3D в 2 раза — основной шум рельефа).
float n2D(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = hash21(i);
    float b = hash21(i + vec2(1.0, 0.0));
    float c = hash21(i + vec2(0.0, 1.0));
    float d = hash21(i + vec2(1.0, 1.0));
    return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

// terrain(p): 5 октав с поворотом mat2(1, -.75, .75, 1) * 2.72 и знакопеременной амплитудой a *= -.5 / 1.7.
float terrain(vec2 p)
{
    p = (p + vec2(seed * 37.3, seed * 19.1)) * 0.125 + 0.5;
    float res = 0.0;
    float a = 1.0;
    float sum = 0.0;
    // mat2(1, -.75, .75, 1) по столбцам: (1, -.75) и (.75, 1).
    const mat2 rot = mat2(vec2(1.0, -0.75), vec2(0.75, 1.0));
    for (int i = 0; i < 5; i++)
    {
        res += n2D(p) * a;
        p = (rot * p) * 2.72;
        sum += a;
        a *= -0.5 / 1.7;
    }
    return res / sum;
}

// Ось каньона в плоскости xy как функция z.
vec2 path(float z)
{
    return vec2(sin(z * 0.075) * 8.0, cos(z * 0.1) * 0.75);
}

// Плавный максимум референса.
float smax(float a, float b, float s)
{
    float h = clamp(0.5 + 0.5 * (a - b) / s, 0.0, 1.0);
    return mix(b, a, h) + h * (1.0 - h) * s;
}

// Сцена: положительное — воздух, отрицательное — порода. Каньон вырезается вдоль path(z).
float map(vec3 p)
{
    float trSf = terrain(p.xz);
    p.xy -= path(p.z);
    vec2 ca = abs(p.xy * vec2(1.0, 0.7) + vec2(0.0, -2.75));
    float n = smax(6.0 - mix(length(ca), max(ca.x, ca.y), 0.25), p.y - 1.75, 2.0) + (0.5 - trSf) * 4.0;
    return n;
}

// fmap референса: крупные массы (сжатие по y, /400) + два слоя мелкой детали (p*4, p*8).
// LOD-адаптация: мелкие октавы домножаются на lod_k (0.012), чтобы на 640×480 без TAA и 4-шагового
// джиттера они оставались разрешимыми облачными деталями, а не субпиксельным шумом.
float fmapLod(vec3 p, float lod_k)
{
    return n3D(p * vec3(1.0, 4.0, 1.0) / 400.0) * 0.57
        + n3D(p * (4.0 * lod_k)) * 0.28
        + n3D(p * (8.0 * lod_k)) * 0.15;
}

// Нормаль референса: 4 тапа (тетраэдр).
vec3 getNormal(vec3 p)
{
    vec2 k = vec2(1.0, -1.0) * 0.5773;
    float h = 0.012;
    return normalize(
        k.xyy * map(p + k.xyy * h) +
        k.yyx * map(p + k.yyx * h) +
        k.yxy * map(p + k.yxy * h) +
        k.xxx * map(p + k.xxx * h));
}

// Мягкие тени референса (k = 16), число шагов снижено до 8/12/16.
float softShadow(vec3 ro, vec3 rd, float tmax, int steps)
{
    float res = 1.0;
    float t = 0.03;
    for (int i = 0; i < 16; i++)
    {
        if (i >= steps)
        {
            break;
        }
        float h = map(ro + rd * t);
        res = min(res, 16.0 * h / t);
        t += clamp(h, 0.04, 0.9);
        if (res < 0.01 || t > tmax)
        {
            break;
        }
    }
    return clamp(res, 0.0, 1.0);
}

// Затенение окружения: 3–5 тапов с затуханием sca *= .7 и множителем 1.5.
float calcAO(vec3 p, vec3 n, int steps)
{
    float occ = 0.0;
    float sca = 1.0;
    for (int i = 0; i < 5; i++)
    {
        if (i >= steps)
        {
            break;
        }
        float h = 0.03 + 0.09 * float(i);
        float d = map(p + n * h);
        occ += (h - d) * sca;
        sca *= 0.7;
    }
    return clamp(1.0 - 1.5 * occ, 0.0, 1.0);
}

// ---------------------------------------------------------------------------------------------
// Небо и облака
// ---------------------------------------------------------------------------------------------

// Облака: 2 сэмпла fmap (базовая плотность + сдвиг к солнцу) и 1 сэмпл n3D (верхний рваный слой).
vec3 cloudLayers(vec3 col, vec3 ro, vec3 rd, vec3 sun_dir, float tsec)
{
    if (rd.y < 0.02 || cloud_amount <= 0.001)
    {
        return col;
    }

    // Плоскость облачной палубы на высоте cloud_altitude над камерой.
    float tc = (cloud_altitude - ro.y) / rd.y;
    if (tc < 0.0)
    {
        return col;
    }

    vec3 p = ro + rd * tc;
    // Виртуальные координаты палубы: высота фиксирована, xz в 3× масштабе (крупные массы fmap
    // и мелкие октавы читаются на 640×480); ветер и сид — через hash33 (детерминированно, без randf).
    vec3 hs = hash33(vec3((seed * 13.1) + 1.0, 2.0, 3.0));
    vec2 wind = vec2(tsec * 34.0, tsec * 11.0) + (hs.xy * 150.0);
    vec3 q0 = vec3(p.x * 3.0, (cloud_altitude * 3.0) + 8.0, p.z * 3.0) + vec3(wind.x, 0.0, wind.y);

    // Сэмпл 1: базовая плотность (fmapLod = 3 x n3D).
    float d0 = fmapLod(q0, CLOUD_LOD);
    // Сэмпл 2: плотность со сдвигом к солнцу (fmapLod = 3 x n3D) — самозатенение и подсветка краёв.
    vec3 qs = q0 + vec3(sun_dir.x, 0.0, sun_dir.z) * 45.0;
    float d1 = fmapLod(qs, CLOUD_LOD);
    // Сэмпл 3: верхний тонкий слой (1 x n3D) — рваные края и неоднородность.
    float d2 = n3D((q0 * vec3(0.02, 0.05, 0.02)) + vec3(7.7, 2.3, 5.1));

    float dens = d0 + ((d2 - 0.5) * 0.18);
    float thr = 0.62 - (0.20 * cloud_amount);
    float cover = smoothstep(thr, thr + 0.14, dens);

    // Освещение облака: разница плотности к солнцу (diff) + солнечный форвард-глоу (spec).
    float diff = clamp(0.50 + (2.4 * (d0 - d1)) + (0.5 * (d2 - 0.5)), 0.0, 1.0);
    vec3 ccol = mix(cloud_dark_color, cloud_light_color, diff);
    float sun_facing = max(dot(rd, sun_dir), 0.0);
    ccol += sun_color * vec3(1.0, 0.75, 0.5) * ((pow(sun_facing, 6.0) * 0.40) + (pow(sun_facing, 40.0) * 0.55)) * (0.40 + (0.60 * cover));

    // atten: у горизонта облака тоньше и растворяются в дымке; вдали — тоже.
    float atten = smoothstep(0.02, 0.16, rd.y);
    float far_fade = 1.0 - smoothstep(90.0, 240.0, tc);
    vec3 c = mix(fog_color, ccol, 0.25 + (0.75 * far_fade));
    return mix(col, c, clamp(cover * atten * far_fade * 1.25, 0.0, 0.95));
}

// Небо референса: градиент, тёплый горизонт, гало/диск солнца; облака — только при t >= FAR.
vec3 getSky(vec3 rd, float t, vec3 sun_dir, float tsec, vec3 ro)
{
    vec3 col = mix(sky_horizon_color, sky_color, smoothstep(0.0, 0.40, rd.y));

    // Тёплый горизонт: pow(1 - rd.y, 3) * .25.
    float hz = pow(clamp(1.0 - rd.y, 0.0, 1.0), 3.0) * 0.25;
    col += vec3(1.0, 0.55, 0.28) * hz;

    // Ниже горизонта — дымка (в каньоне вниз видны «окна» в небо).
    col = mix(col, fog_color, smoothstep(0.0, 0.14, -rd.y));

    // Солнечное гало: pow5 + pow64 + pow512 и диск (широкий pow5 приглушён, чтобы небо оставалось синим).
    float sd = max(dot(rd, sun_dir), 0.0);
    col += sun_color * ((pow(sd, 5.0) * 0.10) + (pow(sd, 64.0) * 0.45) + (pow(sd, 512.0) * 1.30));
    col += vec3(1.0, 0.96, 0.86) * smoothstep(0.9993, 0.9998, sd) * 1.6;

    if (t >= FAR)
    {
        col = cloudLayers(col, ro, rd, sun_dir, tsec);
    }
    return col;
}

// ---------------------------------------------------------------------------------------------
// Материал и освещение
// ---------------------------------------------------------------------------------------------

// doColor: процедурная порода (пласты + прожилки), зелень на пологих верхах, diff/spec pow64,
// мягкие тени, AO, fresnel, затухание с расстоянием.
vec3 doColor(vec3 pos, vec3 n, vec3 rd, float t, vec3 lig, int sh_steps, int ao_steps)
{
    vec2 so = vec2(seed * 31.7 + 3.1, seed * 13.3 + 7.7);

    // --- Процедурный bump: конечные разности n3D по касательным t1/t2 (замена texBump) ---
    vec3 up = (abs(n.y) < 0.95) ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0);
    vec3 t1 = normalize(cross(up, n));
    vec3 t2 = cross(n, t1);
    vec3 dp = pos * 1.5 + vec3(so.x, so.y, so.x * 0.7);
    float eb = 0.05;
    float h0 = n3D(dp);
    float h1 = n3D(dp + t1 * eb);
    float h2 = n3D(dp + t2 * eb);
    vec3 bump = (((h1 - h0) * t1) + ((h2 - h0) * t2)) * (bump_strength * 0.35 / eb);
    vec3 nb = normalize(n - bump);

    // --- Порода: слоистые пласты (n3D, координата y сжата на весь масштаб) + пятнистость h0 ---
    vec3 sp = vec3(pos.x * 0.22, pos.y * 0.95, pos.z * 0.22) + vec3(so.x, so.y, so.x * 0.7);
    float band = n3D(sp);
    float layers = (band * 0.70) + (h0 * 0.26) + ((pos.y - 1.6) * 0.05);
    vec3 rock = mix(rock_dark_color, rock_light_color, smoothstep(0.26, 0.72, layers));
    // Тёплые прожилки по границам пластов.
    float vein = smoothstep(0.46, 0.58, band) * (1.0 - smoothstep(0.58, 0.72, band));
    rock = mix(rock, rock_light_color * vec3(1.05, 0.84, 0.62), vein * 0.35);
    rock *= 0.80 + 0.40 * h0;

    // --- Зелень на пологих верхах: smoothstep(.7, 1, n.y) с шумовой модуляцией ---
    float gmask = smoothstep(0.70, 1.0, n.y + ((band - 0.5) * 0.14) + ((h0 - 0.5) * 0.10));
    vec3 grass = grass_green * (0.70 + 0.60 * h0 + 0.25 * band);
    vec3 alb = mix(rock, grass, gmask);

    // --- Освещение ---
    float dif = max(dot(nb, lig), 0.0);
    float sh = softShadow(pos + n * 0.03, lig, 24.0, sh_steps);
    float ao = calcAO(pos, n, ao_steps);
    float spec = pow(max(dot(reflect(rd, nb), lig), 0.0), 64.0) * (1.0 - 0.65 * gmask);
    float fre = pow(1.0 - max(dot(-rd, nb), 0.0), 5.0);

    // Полусферическое окружение: небо сверху, тёплый отражённый свет снизу.
    vec3 sky_amb = mix(fog_color * 0.85, sky_color + vec3(0.14, 0.12, 0.06), 0.5 + 0.5 * n.y);
    vec3 col = alb * ((sun_color * dif * sh * 1.9) + (sky_amb * ao * 0.92));
    col += sun_color * spec * sh * 0.55;
    // Френель: подсветка силуэтов небом на скользящих углах.
    col += sky_horizon_color * fre * ao * 0.16;

    // Затухание: дальние склоны теряют часть контраста (основную дымку даёт финальный туман).
    float atten = 1.0 - (0.32 * (1.0 - exp(-t * 0.010)));
    col *= atten;
    return col;
}

void fragment()
{
    vec2 res = max(resolution, vec2(1.0));
    // FRAGCOORD в canvas_item (Compatibility) идёт сверху вниз; Y переворачиваем (ось Y вверх, как в Shadertoy).
    vec2 uv = ((2.0 * FRAGCOORD.xy) - res) / res.y;
    uv.y = -uv.y;

    // time_override >= 0 — фиксированное время; иначе TIME * speed. T = секунды * 5 + сдвиг от seed.
    float tsec = (time_override >= 0.0) ? time_override : (TIME * speed);
    float T = (tsec * 5.0) + (seed * 17.0);

    // Камера референса: ro = (0, 0, T) + path(T); взгляд вперёд по пути.
    vec3 ro = vec3(path(T), T);
    vec3 lk = ro + vec3(0.0, -0.04, 0.25) + vec3(path(T + 0.25) - path(T), 0.0);

    vec3 fwd = normalize(lk - ro);
    vec3 right = normalize(cross(fwd, vec3(0.0, 1.0, 0.0)));
    vec3 up = cross(right, fwd);

    // Крен от кривизны пути (наклон оси каньона по x): камера подруливает в поворотах.
    float slope_x = (path(T + 0.25).x - path(T).x) / 0.25;
    float roll = -atan(slope_x * 0.22) * roll_amount;
    vec3 rr = (right * cos(roll)) + (up * sin(roll));
    vec3 uu = (up * cos(roll)) - (right * sin(roll));

    // FOV = pi / 3 по вертикали (uv.y в [-1, 1] => focal = 1 / tan(FOV / 2)).
    float focal = 1.0 / tan(FOV_HALF);
    vec3 rd = normalize((fwd * focal) + (rr * uv.x) + (uu * uv.y));

    // Солнце референса: lp = ro + (8, FAR * .26, FAR * .52) * 3.
    vec3 sun_dir = normalize(vec3(8.0, FAR * 0.26, FAR * 0.52) * 3.0);

    // --- Качество: шаги марша / тени / AO ---
    int steps = (quality <= 1) ? 28 : ((quality == 2) ? 48 : 72);
    if (iterations_override > 0)
    {
        steps = clamp(iterations_override, 8, MAX_STEPS);
    }
    int sh_steps = (quality <= 1) ? 8 : ((quality == 2) ? 12 : 16);
    int ao_steps = (quality <= 1) ? 3 : ((quality == 2) ? 4 : 5);

    // --- Марш референса: остановка по abs(d) < .001 * (t * .025 + 1) или t > FAR; шаг t += d * .7 ---
    float t = 0.0;
    bool hit = false;
    for (int i = 0; i < MAX_STEPS; i++)
    {
        if (i >= steps)
        {
            break;
        }
        float d = map(ro + (rd * t));
        if (abs(d) < 0.001 * ((t * 0.025) + 1.0))
        {
            hit = true;
            break;
        }
        t += d * 0.7;
        if (t > FAR || t < 0.0)
        {
            break;
        }
    }
    if (t > FAR || t < 0.0)
    {
        hit = false;
    }

    vec3 col;
    if (hit)
    {
        vec3 pos = ro + (rd * t);
        vec3 n = getNormal(pos);
        col = doColor(pos, n, rd, t, sun_dir, sh_steps, ao_steps);
        // Финальный туман: smoothstep(0, .95, t / FAR) в небо (без облаков, т.к. t < FAR).
        vec3 skyc = getSky(rd, t, sun_dir, tsec, ro);
        float fog = smoothstep(0.0, 0.95, t / FAR) * fog_amount;
        col = mix(col, skyc, fog);
    }
    else
    {
        // Промах (в т.ч. непреодолённые за steps лучи): небо с облаками при t = FAR.
        col = getSky(rd, FAR, sun_dir, tsec, ro);
    }

    // --- Пост: экспозиция -> sqrt-гамма (gamma = .5) -> виньетка референса -> кламп ---
    col = max(col, vec3(0.0)) * exposure;
    col = pow(col, vec3(gamma));

    vec2 vq = FRAGCOORD.xy / res;
    float vig = (pow(max(16.0 * vq.x * vq.y * (1.0 - vq.x) * (1.0 - vq.y), 0.0), 0.125) * 0.75) + 0.25;
    vig = mix(1.0, vig, vignette);
    col *= vig;

    COLOR = vec4(clamp(col, 0.0, 1.0), 1.0);
}
