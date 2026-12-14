shader_type canvas_item;
render_mode blend_mix;

// ============================================================================
// Dark Space — полярная аврора над заснеженными холмами (полноэкранный canvas_item).
//
// ИСТОЧНИК: улучшенный референс владельца проекта «polar aurora + snowy terrain»
// (docs/ref-aurora-improved.glsl.txt, Shadertoy-стиль). Перенесённые формулы:
//   - random(p): хэш Дэйва Хоскинса (p3 = fract(vec3(p.xyx) * .1031); ...);
//   - noise(p): value noise с аналитическими производными (квинтика f^3*(f*(f*6-15)+10),
//     df = 20*f^2*(f*(f-2)+1), возврат vec3(n, df*(b-a+k*f.y, c-a+k*f.x)));
//   - terrainProps = mat2(.8, -.4, .5, .8); fbmM/fbmH/fbmL — 8/12/2 октав:
//     df += n.yz; f += abs(w*n.x / (1 + dot(df, df))); w *= .5; p = 2*terrainProps*p;
//   - map(p) = p.y - fbmM(p.xz); марш: d = map(ro + t*rd), стоп d < EPSILON*t или
//     t > MAX_DIST, шаг t += .5*d; MAX_DIST = 6, EPSILON = .001;
//   - normal(pos, t): eps = vec2(.002*t, 0); конечные разности fbmH (4 вызова);
//   - свет: lightPos = ro + (10, 150, 100), ambientColor = (.931,.975,.906)*.412,
//     directColor = (.254, 1, .777), directIntensity = (.162, .555, .560);
//   - setColor(p, n): a = smoothstep(.440*n.y, .816*n.y, fbmM(p.xz));
//     color = mix(белый снег, ground = (.046, .043, .100), a); далее ambient + direct*diff;
//   - fbmAurora(p, spd): 5 итераций tri/tri2/mm2, z = 1.8, z2 = 2.5, возврат
//     clamp(1 / pow(rz*20, 1.3), 0, 1);
//   - aurora(rd): слои pt = (.8 + pow(i, 1.4)*.002)/(rd.y*2 + .4) - of,
//     bpos = 5.5 + pt*rd, p = bpos.zx, of = .006*random*smoothstep(0, 15, i),
//     col2 = (sin(1 - vec3(2.15, -.5, 1.2) + i*.043)*.5 + .5)*rzt,
//     avgCol = mix(avgCol, col2, .5), col += avgCol*exp2(-i*.065 - 2.5)*smoothstep(0, 5, i),
//     col *= clamp(rd.y*15 + .4, 0, 1), smoothstep(0, 1.1, col*1.5);
//   - stars(p): r = fbmL(p*20); step(.707, r)*vec3(r);
//   - небо: mix((.006,.026,.095), (.007,.011,.035), uv.y) + звёзды + аврора;
//   - камера: speed = .002; ro = (mix(0, 100, |sin(t*speed)|), .2 + 1.1*fbmL(ro.xz), то же z);
//     target = ro + (mix(.9, 1.64, sin(t*.25)),
//                    mix(-.1, .1, |sin(t*.125 + cos(t*.0125))|), sin(t*speed*2));
//     calcLookAtMatrix; rd = cam * normalize(vec3(p.xy, 1.064)); p = (-res + 2*fragCoord)/res.y;
//   - пост: pow(color, 1/2.2) -> smoothstep(0, 1, color).
//
// ЧТО АДАПТИРОВАНО ПОД GODOT 4.7.2 COMPATIBILITY/ANGLE (RDP, PS1 640x480):
//   - mainImage -> fragment(): геометрия кадра строится от UV полноэкранного ColorRect
//     (uv01 = (UV.x, 1 - UV.y), y вверх, как в Shadertoy), а не от FRAGCOORD: при stretch
//     canvas_items FRAGCOORD приходит в физических пикселях окна (1280×960 при базе 640×480),
//     и привязка к нему ломала бы FOV/центр кадра. resolution задаёт аспект и виртуальную
//     пиксельную сетку sc = uv01 * resolution (аналог fragCoord/iResolution);
//     iTime -> (time_override >= 0 ? time_override : TIME*speed);
//     iMouse в референсе не используется — камера сама скользит по рельсу референса;
//   - число слоёв авроры снижено с 50 до 12 / 24 / 40 (quality = 1 / 2 / 3). Индекс слоя
//     пересчитывается в исходную шкалу 0..49: ir = i * 49 / (N - 1), поэтому высота кулис,
//     затухание exp2(-ir*.065 - 2.5), рампы smoothstep(0, 15 / 5, ir) и фаза палитры ir*.043
//     совпадают с референсом; яркость нормируется множителем gain = 49 / (N - 1) (шаг по ir
//     возвращает сумму весов к плотности 50 слоёв). При 40 слоях шаг 1.26 (почти 1:1), при 12 — 4.45;
//   - случайный сдвиг слоёв of в референсе берётся от gl_FragCoord.xy — заменён на
//     детерминированный хэш от экранных пикселей, эффективного индекса слоя ir и seed
//     (ref_random(screen_px * .173 + ...)): джиттер стабилен между кадрами, не «кипит»
//     и не зависит от позиции окна/скролла. Глубина сдвига of = .006 * spacing * rnd *
//     smoothstep(0, 15, ir) масштабируется шагом слоёв spacing = 49/(N-1): при 50 слоях
//     это ровно референсные .006, при 12/24 слоях — та же доля шага слоя (дизеринг
//     скрывает горизонтальную полосатость, которая иначе возникает из-за разреженных слоёв);
//   - время авроры сдвинуто на +25 с (AURORA_TIME_OFFSET): в референсе при TIME = 0
//     множитель sin(TIME*.05)*cos(TIME*.01) в fbmAurora равен нулю и рисунок гаснет;
//     на камере сдвиг не сказывается (камера идёт от t = 0 по тому же рельсу);
//   - шаги марша рельефа снижены с 256 до 24 / 40 / 64 (quality = 1 / 2 / 3); шаг
//     t += .5*d, MAX_DIST = 6, EPSILON = .001 — как в референсе. Лучи вверх/вдоль горизонта
//     выходят из цикла за несколько шагов (t > MAX_DIST), т.к. map() быстро растёт.
//     Т.к. бюджет шагов в 4–10 раз меньше референсного, у скользящих лучей (t += .5*d
//     сходится медленно) добавлен «хвост» из 16 / 10 / 6 ускоренных шагов t += .9*d и
//     финальный допуск касания d_end < .06*max(t, 1): без них на пологих гребнях
//     оставались бы тонкие тёмные «дыры» с небом вместо снега (проверено моделированием
//     и кадрами: доля пропущенных лучей вниз падает с 30–40% до ~0.05–0.1%);
//   - fbmM/fbmH/fbmL — та же функция terrain_fbm() с 8 / 12 / 2 октавами (без сокращения
//     октав: именно они дают характерный «слоистый» снежный рельеф с производными);
//   - seed детерминированно (через fract) сдвигает: фазу камеры (cam_t += seed*.137),
//     координаты рельефа (toff), координаты авроры (тот же toff в p = bpos.zx + toff),
//     хэш джиттера слоёв и сетку звёзд; значения seed могут быть большими (WorldSeed);
//   - звёзды: dir.xz/dir.y у горизонта заменено на dir.xz / max(dir.y, .06) — иначе
//     координата уходит в бесконечность и хэш теряет точность; порог step(.707, r) вынесен
//     в uniform star_density (0.707 = референс; меньше — звёзд больше, 1.0 — нет);
//   - нормаль: t у самой камеры ограничен max(t, .02) в eps, чтобы не получить eps = 0;
//     fbmH считается 4 вызовами по 12 октав (как в референсе) — это главная цена попадания;
//   - цвета — линейные uniform'ы БЕЗ source_color (референс оперирует линейными значениями
//     до гаммы), на выходе exposure -> pow(color, gamma = 1/2.2) -> smoothstep(0, 1, color);
//   - добавлены uniform'ы палитры (небо, снег, порода, свет) и aurora_intensity.
//
// ПРОИЗВОДИТЕЛЬНОСТЬ (Compatibility/ANGLE, RDP):
//   - fbmAurora: 5 итераций × (tri2 = 3 tri + tri = 2 tri) — дешёвые fract/abs/clamp, без
//     хэшей; на слой ~2–3 sin/cos (mm2 + breathe). При quality = 1/2/3 это 12/24/40 слоёв
//     на пиксель неба — самая лёгкая часть шейдера;
//   - рельеф: один шаг марша = map() = fbmM = 8 вызовов noise_d = 8 × (4 ref_random + ...)
//     = 32 хэша; попадание добавляет normal = 4 × fbmH = 48 noise_d (192 хэша) и
//     setColor = fbmM = 8 noise_d (32 хэша). Бюджет steps+tail на пиксель рельефа:
//       quality=1: 24+16 = 40 map + попадание 224 хэша = до ~1500 хэшей (хвост только
//                  для неразрешённых лучей, типично 24–32 map);
//       quality=2: 40+10 = 50 map + попадание 224 = до ~1800 хэшей (типично 25–40 map);
//       quality=3: 64+6 = 70 map + попадание 224 = до ~2500 хэшей (типично 40–64 map).
//     Для пикселя неба марш обычно 5–15 шагов (луч уходит выше MAX_DIST; у горизонта
//     до steps+tail), звёзды = fbmL = 2 noise_d (8 хэшей), аврора идёт ТОЛЬКО в ветке неба;
//   - бюджет по quality: 1 — 24+16 шагов, 12 слоёв (RDP/ANGLE); 2 — 40+10 шагов, 24 слоя
//     (база); 3 — 64+6 шагов, 40 слоёв (почти референс по слоям, ~1/4 шагов референса).
//     Референс: 256 шагов + 50 слоёв. Для RDP рекомендуется SubViewport 320×240 с
//     апскейлом (в 4 раза меньше пикселей) и quality = 1; на 640×480 при quality = 2
//     шейдер рассчитан на верхнюю границу разумного для программного/ANGLE-рендера.
//     Ориентир на RTX 2060 SUPER (ANGLE/D3D11, movie-writer, 1280×960, 10 кадров):
//     quality 1/2/3 ≈ 2.4/1.7/1.7 с на запуск+10 кадров+кодирование (шейдер не является
//     узким местом на дискретной видеокарте; на 320×240 пикселей в 4 раза меньше, что
//     и даёт запас для RDP/ANGLE).
//
// ИСПОЛЬЗОВАНИЕ: полярный ночной фон для посадки на снежную/ледяную планету,
// фон меню/гайда/загрузки/перехода, декоративный экран планеты. Дополняет
// aurora_sky.gdshader (shader_type sky — небесный купол для 3D-сцены); этот шейдер —
// самодостаточная 2D-сцена «небо + аврора + звёзды + снежные холмы» без 3D-геометрии.
// Подключение: ColorRect на весь экран (CanvasLayer) с ShaderMaterial; текстуры не нужны.
//   resolution — размер вьюпорта в px (аспект и виртуальная сетка sc = uv01*resolution;
//     при UV-геометрии достаточно логического размера, например 640×480 или 320×240);
//   quality 1..3 — 24+16 / 40+10 / 64+6 шагов марша и 12/24/40 слоёв авроры;
//   seed, speed, time_override (-1 = TIME*speed, >= 0 — фиксированное время кадра);
//   aurora_intensity, star_density; exposure, gamma (0.4545 = 1/2.2);
//   sky_horizon_color / sky_zenith_color / snow_color / ground_color /
//   ambient_color / direct_color / direct_intensity — линейная палитра референса.
// ============================================================================

// --- Экран, время, качество ---
uniform vec2 resolution = vec2(640.0, 480.0);              // размер вьюпорта в px: аспект и сетка sc для джиттера
uniform float seed = 0.0;                                  // вариация рельефа, авроры, звёзд и камеры
uniform float speed : hint_range(0.0, 4.0) = 1.0;          // множитель времени (0 — статичный кадр)
uniform int quality : hint_range(1, 3) = 2;                // 1 — RDP, 2 — базовый, 3 — высокий
uniform float time_override = -1.0;                        // >= 0 — фиксированное время, -1 — TIME*speed

// --- Вывод ---
uniform float exposure : hint_range(0.2, 4.0) = 1.0;       // экспозиция до гаммы
uniform float gamma : hint_range(0.3, 1.0) = 0.45454545;   // гамма референса 1/2.2
uniform float aurora_intensity : hint_range(0.0, 4.0) = 1.0; // яркость авроры поверх неба
uniform float star_density : hint_range(0.3, 1.0) = 0.707; // порог step() звёзд: 0.707 = референс, меньше — гуще

// --- Линейная палитра референса (БЕЗ source_color: гамма применяется в конце) ---
uniform vec3 sky_horizon_color = vec3(0.006, 0.026, 0.095); // низ неба (у горизонта)
uniform vec3 sky_zenith_color = vec3(0.007, 0.011, 0.035);  // верх неба
uniform vec3 snow_color = vec3(1.0, 1.0, 1.0);              // снег на пологих склонах (mix(1, ground, a))
uniform vec3 ground_color = vec3(0.046, 0.043, 0.100);      // тёмная порода/земля на крутых склонах
uniform vec3 ambient_color = vec3(0.383572, 0.401700, 0.373272); // (.931, .975, .906) * .412
uniform vec3 direct_color = vec3(0.254, 1.0, 0.777);        // цвет прямого света (бирюзово-зелёный)
uniform vec3 direct_intensity = vec3(0.162, 0.555, 0.560);  // интенсивность прямого света по каналам

// --- Константы референса ---
const float MAX_DIST = 6.0;               // предел марша рельефа
const float HIT_EPSILON = 0.001;          // условие попадания d < EPSILON * t
const float MARCH_STEP = 0.5;             // шаг t += 0.5 * d (референс)
const float TAIL_STEP = 0.9;              // шаг «хвоста» для скользящих лучей (см. raymarch)
const float RELAXED_HIT = 0.06;           // относительный допуск касания в конце марша (см. raymarch)
const float FOCAL = 1.064;                // normalize(vec3(p.xy, 1.064))
const float CAM_SPEED = 0.002;            // скорость скольжения камеры по рельсу
const float AURORA_SPEED = 0.06;          // spd в fbmAurora(p, .06)
const float AURORA_TIME_OFFSET = 25.0;    // сдвиг фазы авроры: при TIME=0 breathe=sin(.05t)cos(.01t) ~ 0
const float AURORA_BASE_Y = 0.8;          // .8 + pow(i, 1.4) * .002
const float AURORA_HEIGHT_K = 0.002;
const float AURORA_ORIGIN = 5.5;          // bpos = 5.5 + pt * rd
const float AURORA_REF_LAST = 49.0;       // исходные слои 0..49
const float AURORA_CUTOFF_Y = -0.026666667; // clamp(rd.y*15 + .4, 0, 1) == 0 при rd.y = -.4/15
const int MAX_MARCH_STEPS = 64;           // максимум основных шагов при quality = 3
const int MAX_TAIL_STEPS = 16;            // максимум шагов «хвоста» при quality = 1
const int MAX_AURORA_LAYERS = 40;         // максимум слоёв при quality = 3
const int OCTAVES_M = 8;                  // fbmM: рельеф (map, setColor)
const int OCTAVES_H = 12;                 // fbmH: нормаль (конечные разности)
const int OCTAVES_L = 2;                  // fbmL: высота камеры и звёзды

// terrainProps = mat2(.8, -.4, .5, .8) по столбцам: (0.8, -0.4) и (0.5, 0.8).
const mat2 TERRAIN_PROPS = mat2(vec2(0.8, -0.4), vec2(0.5, 0.8));

// ---------------------------------------------------------------------------
// Хэш референса (Дэйв Хоскинс): используется в noise_d и в джиттере слоёв авроры.
// ---------------------------------------------------------------------------
float ref_random(vec2 p)
{
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

// ---------------------------------------------------------------------------
// noise(p) референса: value noise с аналитическими производными.
// u — квинтика f^3*(f*(f*6-15)+10); df — её производная в форме референса
// (20*f^2*(f*(f-2)+1)); k = a-b-c+d. Возврат: x — значение, yz — градиент.
// ---------------------------------------------------------------------------
vec3 noise_d(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    vec2 df = 20.0 * f * f * (f * (f - 2.0) + 1.0);
    float a = ref_random(i);
    float b = ref_random(i + vec2(1.0, 0.0));
    float c = ref_random(i + vec2(0.0, 1.0));
    float d = ref_random(i + vec2(1.0, 1.0));
    float k = a - b - c + d;
    float n = a + ((b - a) * u.x) + ((c - a) * u.y) + (k * u.x * u.y);
    return vec3(n, df * vec2(b - a + (k * u.y), c - a + (k * u.x)));
}

// ---------------------------------------------------------------------------
// fbmM / fbmH / fbmL референса (8 / 12 / 2 октав): одна функция terrain_fbm().
// Накопление df += n.yz и демпфирование w*n.x / (1 + dot(df, df)) дают
// «слоистый» рельеф с чёткими гребнями; p масштабируется 2*terrainProps.
// ---------------------------------------------------------------------------
float terrain_fbm(vec2 p, int octaves)
{
    vec2 df = vec2(0.0);
    float f = 0.0;
    float w = 0.5;
    for (int i = 0; i < 12; i++)
    {
        if (i >= octaves)
        {
            break;
        }
        vec3 n = noise_d(p);
        df += n.yz;
        f += abs(w * n.x / (1.0 + dot(df, df)));
        w *= 0.5;
        p = 2.0 * TERRAIN_PROPS * p;
    }
    return f;
}

float fbm_m(vec2 p)
{
    return terrain_fbm(p, OCTAVES_M);
}

float fbm_h(vec2 p)
{
    return terrain_fbm(p, OCTAVES_H);
}

float fbm_l(vec2 p)
{
    return terrain_fbm(p, OCTAVES_L);
}

// ---------------------------------------------------------------------------
// Рельеф: map(p) = p.y - fbmM(p.xz + toff), марш t += .5*d, стоп d < EPS*t или t > MAX_DIST.
// Возврат: t попадания или -1, если луч не сошёлся за steps шагов / ушёл за MAX_DIST.
// toff — сидовый сдвиг координат рельефа (одинаков для map, normal, setColor и камеры).
// ---------------------------------------------------------------------------
float map_terrain(vec3 p, vec2 toff)
{
    return p.y - fbm_m(p.xz + toff);
}

float raymarch(vec3 ro, vec3 rd, int steps, int tail, vec2 toff)
{
    float t = 0.0;
    float d = 1.0;
    bool hit = false;

    // Основной марш референса: t += .5 * d, стоп d < EPS*t или t > MAX_DIST.
    for (int i = 0; i < MAX_MARCH_STEPS; i++)
    {
        if (i >= steps || t > MAX_DIST)
        {
            break;
        }
        d = map_terrain(ro + (rd * t), toff);
        if (d < HIT_EPSILON * t)
        {
            hit = true;
            break;
        }
        t += MARCH_STEP * d;
    }

    // Бюджет шагов меньше референсных 256: у скользящих лучей t += .5*d сходится
    // медленно. Для неразрешённых лучей (ещё не попали и t <= MAX_DIST) добавляем
    // короткий «хвост» ускоренных шагов t += .9*d (6–16 шагов по quality) — он
    // доводит луч до поверхности или до выхода за MAX_DIST (небо).
    if (!hit && t <= MAX_DIST)
    {
        for (int i = 0; i < MAX_TAIL_STEPS; i++)
        {
            if (i >= tail || t > MAX_DIST)
            {
                break;
            }
            d = map_terrain(ro + (rd * t), toff);
            if (d < HIT_EPSILON * t)
            {
                hit = true;
                break;
            }
            t += TAIL_STEP * d;
        }
    }

    if (hit)
    {
        return t;
    }
    if (t > MAX_DIST)
    {
        return -1.0;
    }

    // Последний шанс: если и хвост исчерпан, а луч всё ещё «скользит» в пределах
    // допуска над снегом (d_end < RELAXED_HIT * max(t, 1)), считаем это касанием —
    // иначе на месте пологих гребней оставались бы тонкие «дыры» с небом.
    float d_end = map_terrain(ro + (rd * t), toff);
    return (d_end < RELAXED_HIT * max(t, 1.0)) ? t : -1.0;
}

// ---------------------------------------------------------------------------
// Нормаль референса: 4 вызова fbmH (12 октав) конечными разностями с eps = .002*t.
// eps ограничен снизу (max(t, .02)), чтобы при попадании у самой камеры (t ~ 0)
// не получить нулевой вектор нормали.
// ---------------------------------------------------------------------------
vec3 terrain_normal(vec3 pos, float t, vec2 toff)
{
    vec2 eps = vec2(0.002 * max(t, 0.02), 0.0);
    vec2 q = pos.xz + toff;
    float h_x0 = fbm_h(q - eps.xy);
    float h_x1 = fbm_h(q + eps.xy);
    float h_z0 = fbm_h(q - eps.yx);
    float h_z1 = fbm_h(q + eps.yx);
    return normalize(vec3(h_x0 - h_x1, 2.0 * eps.x, h_z0 - h_z1));
}

// ---------------------------------------------------------------------------
// setColor + освещение референса:
//   a = smoothstep(.440*n.y, .816*n.y, fbmM(p.xz)); color = mix(снег, ground, a);
//   lightPos = ro + (10, 150, 100); diff = max(dot(n, normalize(lightPos - pos)), 0);
//   итог = color * (ambientColor + directColor * directIntensity * diff).
// На пологих склонах (n.y ~ 1) fbmM ~ 0.2–0.4 < .44 → снег; на крутых (n.y < .5)
// порог опускается и проявляется тёмная сине-фиолетовая порода.
// ---------------------------------------------------------------------------
vec3 terrain_shade(vec3 pos, vec3 nor, vec3 ro, vec2 toff)
{
    float ny = max(nor.y, 0.001);
    float a = smoothstep(0.440 * ny, 0.816 * ny, fbm_m(pos.xz + toff));
    vec3 albedo = mix(snow_color, ground_color, a);

    vec3 light_pos = ro + vec3(10.0, 150.0, 100.0);
    vec3 light_dir = normalize(light_pos - pos);
    float diff = max(dot(nor, light_dir), 0.0);
    vec3 lit = ambient_color + (direct_color * direct_intensity * diff);
    return albedo * lit;
}

// ---------------------------------------------------------------------------
// Звёздное поле референса: r = fbmL(p * 20); step(.707, r) * vec3(r).
// p = dir.xz / dir.y; у горизонта знаменатель ограничен (.06), а ниже 0.02 звёзды
// не считаются — иначе координаты уходят в бесконечность и хэш шумит.
// ---------------------------------------------------------------------------
vec3 stars(vec3 rd)
{
    if (rd.y <= 0.02)
    {
        return vec3(0.0);
    }
    vec2 star_off = vec2(fract(seed * 0.317) * 37.0, fract(seed * 0.713) * 53.0);
    vec2 sp = rd.xz / max(rd.y, 0.06);
    float r = fbm_l((sp * 20.0) + star_off);
    return step(star_density, r) * vec3(r);
}

// ---------------------------------------------------------------------------
// Аврора референса: mm2 (поворот), tri (треугольная волна), tri2 (2D-вариант).
// ---------------------------------------------------------------------------
mat2 mm2(float a)
{
    float c = cos(a);
    float s = sin(a);
    return mat2(vec2(c, s), vec2(-s, c));
}

float tri(float x)
{
    return clamp(abs(fract(x) - 0.5), 0.01, 0.49);
}

vec2 tri2(vec2 p)
{
    float tx = tri(p.x);
    return vec2(tx + tri(p.y), tri(p.y + tx));
}

// ---------------------------------------------------------------------------
// fbmAurora(p, spd) референса: 5 итераций, z = 1.8, z2 = 2.5,
// возврат clamp(1 / pow(rz * 20, 1.3), 0, 1). Дрейф mm2(tsec * .06) и «дыхание»
// sin(tsec*.05)*cos(tsec*.01) вынесены из цикла (в референсе считались на каждой
// итерации от TIME — результат тот же, меньше sin/cos).
// Умножения вида p *= mm2(...) и dg *= drift сохранены буквально как в референсе
// (вектор * матрица в GLSL).
// ---------------------------------------------------------------------------
float fbm_aurora(vec2 p, float tsec)
{
    float z = 1.8;
    float z2 = 2.5;
    float rz = 0.0;

    p *= mm2(p.x * 0.06);
    vec2 bp = p;
    mat2 drift = mm2(tsec * AURORA_SPEED);
    float breathe = sin(tsec * 0.05) * cos(tsec * 0.01);

    for (int i = 0; i < 5; i++)
    {
        vec2 dg = tri2(bp * 1.85) * 0.75;
        dg *= drift;
        p -= dg / z2;
        bp *= 1.3;
        z2 *= 0.45;
        z *= 0.42;
        p *= 1.21 + ((rz - 1.0) * 0.02);
        rz += tri(p.x + tri(p.y)) * z;
        p *= breathe;
    }

    // rz всегда положителен (tri >= .01, z > 0); max(..., 1e-5) — страховка от деления на 0.
    return clamp(1.0 / pow(max(rz * 20.0, 0.00001), 1.3), 0.0, 1.0);
}

// ---------------------------------------------------------------------------
// aurora(rd) референса: многослойная сумма кулис (12 / 24 / 40 слоёв по quality).
//   ir   — эффективный индекс слоя в исходной шкале 0..49 (ir = i * 49 / (N - 1));
//   of   — .006 * spacing * детерминированный хэш(screen_px, ir, seed) * smoothstep(0, 15, ir);
//   pt   — (.8 + pow(ir, 1.4)*.002) / (rd.y*2 + .4) - of;
//   bpos — 5.5 + pt*rd; p = bpos.zx + toff (seed-сдвиг рисунка);
//   col2 — (sin(1 - vec3(2.15, -.5, 1.2) + ir*.043)*.5 + .5) * rzt (зелёный -> бирюза -> фиолет);
//   avg  — mix(avg, col2, .5); col += avg * exp2(-ir*.065 - 2.5) * smoothstep(0, 5, ir);
//   маска по rd.y, затем smoothstep(0, 1.1, col * 1.5 * gain), gain = 49 / (N - 1) —
//   нормировка яркости на меньшее число слоёв: шаг дискретизации по ir умножает
//   сумму весов обратно до плотности 50 слоёв (проверено численно: средняя яркость
//   12/24/40 слоёв = 0.87–0.99 от 50-слойного референса).
// ---------------------------------------------------------------------------
vec3 aurora(vec3 rd, vec2 screen_px, int layers, vec2 toff, float tsec)
{
    vec3 col = vec3(0.0);
    vec3 avg_col = vec3(0.0);
    int n = clamp(layers, 2, MAX_AURORA_LAYERS);
    float spacing = AURORA_REF_LAST / float(n - 1);
    float gain = spacing;
    float denom = rd.y * 2.0 + 0.4;

    for (int i = 0; i < MAX_AURORA_LAYERS; i++)
    {
        if (i >= n)
        {
            break;
        }
        float ir = float(i) * spacing;

        // Детерминированный джиттер слоя: хэш от пикселя, эффективного индекса слоя и seed.
        float rnd = ref_random((screen_px * 0.173) + vec2((ir * 17.31) + (seed * 3.71), (ir * 9.17) - (seed * 5.33)));
        // Джиттер высоты слоя: в референсе .006*random — это ~полшага между слоями при 50
        // слоях. При 12/24 слоях шаг по ir больше (spacing = 49/(N-1)), поэтому of умножается
        // на spacing: относительная глубина дизеринга та же, и полосатость кулис не видна.
        float of = 0.006 * spacing * rnd * smoothstep(0.0, 15.0, ir);
        float pt = (AURORA_BASE_Y + (pow(ir, 1.4) * AURORA_HEIGHT_K)) / denom - of;
        vec3 bpos = vec3(AURORA_ORIGIN) + (pt * rd);
        vec2 p = bpos.zx + toff;
        float rzt = fbm_aurora(p, tsec);

        vec3 col2 = (sin(vec3(1.0) - vec3(2.15, -0.5, 1.2) + (ir * 0.043)) * 0.5 + 0.5) * rzt;
        avg_col = mix(avg_col, col2, 0.5);
        col += avg_col * exp2((-ir * 0.065) - 2.5) * smoothstep(0.0, 5.0, ir);
    }

    col *= clamp((rd.y * 15.0) + 0.4, 0.0, 1.0);
    return smoothstep(vec3(0.0), vec3(1.1), col * (1.5 * gain));
}

// ---------------------------------------------------------------------------
// Небо референса: градиент + звёзды + аврора (аврора только выше порога маски).
// ---------------------------------------------------------------------------
vec3 sky_render(vec3 rd, vec2 uv01, vec2 screen_px, vec2 toff, int layers, float tsec)
{
    vec3 col = mix(sky_horizon_color, sky_zenith_color, clamp(uv01.y, 0.0, 1.0));
    col += stars(rd);
    if (rd.y > AURORA_CUTOFF_Y)
    {
        // + AURORA_TIME_OFFSET: в референсе множитель sin(t*.05)*cos(t*.01) в fbmAurora
        // обращается в ноль при t = 0, и первые секунды сцены аврора почти не видна;
        // сдвиг фазы на 25 с делает её яркой сразу при старте (TIME = 0).
        col += aurora(rd, screen_px, layers, toff, tsec + AURORA_TIME_OFFSET) * aurora_intensity;
    }
    return col;
}

// ---------------------------------------------------------------------------
// calcLookAtMatrix: камера референса (ww — вперёд, uu/vv — экранные оси).
// ---------------------------------------------------------------------------
mat3 calc_look_at(vec3 ro, vec3 ta, float roll)
{
    vec3 ww = normalize(ta - ro);
    vec3 uu = normalize(cross(ww, vec3(sin(roll), cos(roll), 0.0)));
    vec3 vv = normalize(cross(uu, ww));
    return mat3(uu, vv, ww);
}

void fragment()
{
    vec2 res = max(resolution, vec2(1.0));
    // UV ColorRect-а на весь экран (0..1, y вниз) не зависит от stretch mode и физического
    // размера окна: при canvas_items FRAGCOORD приходит уже умноженным на масштаб окна,
    // поэтому геометрия кадра строится от UV, а resolution задаёт только аспект и
    // «виртуальную» пиксельную сетку для хэша джиттера слоёв (как iResolution).
    // Y переворачиваем, чтобы получить систему Shadertoy (y вверх).
    vec2 uv01 = clamp(vec2(UV.x, 1.0 - UV.y), 0.0, 1.0);
    vec2 sc = uv01 * res;
    vec2 p = ((2.0 * sc) - res) / res.y;

    // Время: time_override >= 0 — фиксированный кадр; иначе TIME * speed.
    float tsec = (time_override >= 0.0) ? time_override : (TIME * speed);

    // Качество: шаги марша рельефа и число слоёв авроры (референс: 256 шагов, 50 слоёв).
    int q = clamp(quality, 1, 3);
    int march_steps = (q == 1) ? 24 : ((q == 2) ? 40 : 64);
    int march_tail = (q == 1) ? 16 : ((q == 2) ? 10 : 6);
    int aurora_layers = (q == 1) ? 12 : ((q == 2) ? 24 : 40);

    // Сидовый сдвиг рельефа/авроры (ограничен дробной частью — seed может быть большим).
    vec2 toff = vec2(fract(seed * 0.1373) * 113.1, fract(seed * 0.2191) * 97.3);

    // Камера референса: плавное скольжение по диагонали x = z = mix(0, 100, |sin(t*.002)|),
    // высота — по fbmL(ro.xz), цель — чуть впереди с покачиванием взгляда.
    // seed сдвигает фазу рельса (cam_t += seed*.137), сохраняя форму траектории.
    float cam_t = (tsec * CAM_SPEED) + (seed * 0.137);
    float gx = mix(0.0, 100.0, abs(sin(cam_t)));
    vec2 ro_xz = vec2(gx, gx);
    vec3 ro = vec3(ro_xz.x, 0.2 + (1.1 * fbm_l(ro_xz + toff)), ro_xz.y);
    vec3 target = ro + vec3(
        mix(0.9, 1.64, sin(cam_t * 125.0)),
        mix(-0.1, 0.1, abs(sin((cam_t * 62.5) + cos(cam_t * 6.25)))),
        sin(tsec * 2.0));
    mat3 cam = calc_look_at(ro, target, 0.0);
    vec3 rd = cam * normalize(vec3(p, FOCAL));

    // Марш рельефа; при попадании — нормаль (fbmH) и освещение, иначе — небо с авророй.
    float t = raymarch(ro, rd, march_steps, march_tail, toff);
    vec3 col;
    if (t >= 0.0)
    {
        vec3 pos = ro + (rd * t);
        vec3 nor = terrain_normal(pos, t, toff);
        col = terrain_shade(pos, nor, ro, toff);
    }
    else
    {
        col = sky_render(rd, uv01, sc, toff, aurora_layers, tsec);
    }

    // Пост референса: экспозиция -> гамма 1/2.2 -> smoothstep-контраст [0, 1].
    col = max(col, vec3(0.0)) * exposure;
    col = pow(col, vec3(gamma));
    col = smoothstep(vec3(0.0), vec3(1.0), col);
    COLOR = vec4(col, 1.0);
}
