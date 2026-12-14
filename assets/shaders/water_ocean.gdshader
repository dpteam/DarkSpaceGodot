shader_type canvas_item;
render_mode blend_mix;

// ============================================================================
// Dark Space — процедурная поверхность океана (полноэкранный canvas_item).
//
// ИСТОЧНИК: референс владельца проекта «Ocean water surface» (Shadertoy-стиль,
// docs/ref-water.glsl.txt, использование разрешено). Оригинал полностью
// процедурный: текстур и сэмплеров в нём нет, поэтому iChannel* не нужны —
// шейдер рисует всё сам по UV и времени.
//
// ЧТО СОХРАНЕНО ИЗ РЕФЕРЕНСА:
//   - итеративное поле направленных волн wavedx()/getwaves() с точными
//     константами: DRAG_MULT 0.38, frequency *= 1.18, timeMultiplier *= 1.07,
//     weight = mix(weight, 0.0, 0.2), iter += 1232.399963,
//     wavePhaseShift = length(position) * 0.1 (плюс сдвиг фазы от seed);
//   - реймарч по воде между плоскостями y = 0 (highPlane) и y = -water_depth
//     (lowPlane): height = getwaves(pos.xz) * depth - depth; попадание при
//     height + 0.01 > pos.y; шаг pos += dir * (pos.y - height);
//   - нормаль конечными разностями по высоте волн (3 вызова getwaves: центр,
//     +x, +z) и приглушение рельефа вдали:
//         N = mix(N, up, 0.8 * min(1, sqrt(dist * 0.01) * 1.1));
//   - френель 0.04 + 0.96 * (1 - dot(-N, ray))^5; отражение R = reflect(ray, N),
//     R.y = abs(R.y);
//   - дешёвая аналитическая атмосфера extra_cheap_atmosphere() + резкое солнце
//     getSun() = pow(max(0, dot(dir, sunDir)), 720) * 210;
//   - рассеяние scatter_color * 0.1 * (0.2 + (hitY + depth) / depth)
//     (по умолчанию vec3(0.0293, 0.0698, 0.1717) — цвет/тон воды);
//   - ACES с матрицами m1/m2 референса (числа из docs/ref-water.glsl.txt) +
//     гамма 1/2.2, экспозиция 2.0.
//
// ЧТО АДАПТИРОВАНО:
//   - iTime → TIME * speed (+ time_offset); iResolution → resolution (640×480);
//     iMouse → автоматическая камера: yaw = t * yaw_speed + yaw_offset,
//     фиксированный наклон pitch (по умолчанию -0.18 — взгляд чуть вниз,
//     горизонт в верхней трети кадра);
//   - направление на солнце — по формуле референса
//     normalize(vec3(-0.07735, 0.5 + sin(t * 0.2 + 2.6) * 0.45, 0.57735));
//     ненулевой sun_direction переопределяет его вручную;
//   - камера стартует как в референсе: (0.2 * t, camera_height, 1.0) плюс
//     смещение от seed; seed также сдвигает фазу волн;
//   - число итераций волн и шагов реймарча снижено пресетами quality
//     (см. «ПРОИЗВОДИТЕЛЬНОСТЬ»), ручные override-юниформы это отключают;
//   - почти горизонтальные лучи (ray.y >= -0.0015) считаются небом: так луч не
//     делится на ~0 и не даёт огромных XZ, где sin/exp теряют точность.
//
// СОЛНЦЕ В КАДРЕ: авто-солнце живёт в мировых координатах, а камера
// поворачивается (yaw_speed = 0.15 рад/с); период солнца 2π/0.2 ≈ 31.4 с, полный
// оборот камеры 2π/0.15 ≈ 41.9 с. При дефолтах примерно на t ≈ 42 с камера
// смотрит на солнце, и оно низко над горизонтом — видна дорожка бликов на воде;
// далее цикл повторяется каждые ~168 с. Для статичного кадра/скриншота удобно
// задать time_offset, yaw_speed = 0, yaw_offset, pitch или sun_direction.
//
// ГДЕ ПРИМЕНЯТЬ: водная поверхность океанической планеты (задник/панорама),
// вид моря при посадке (в паре с landing_descent.gdshader), фон меню или
// гайда. Это НЕ фон главного меню с планетой (там planet_background.gdshader).
// Подключение: ColorRect на весь экран (CanvasLayer) или SubViewport 320×240.
// Без #include: общие шумы/ACESNarkowicz из common.gdshaderinc здесь не нужны —
// в референсе свои матрицы ACES и нет шума.
//
// ПРОИЗВОДИТЕЛЬНОСТЬ (Compatibility/ANGLE, RDP): один вызов getwaves — это
// iterations × (sin, exp, cos), т.е. цена пикселя ≈ march_steps ×
// wave_iterations + 3 × normal_iterations волновых вычислений. В референсе
// цикл реймарча был на 64 шага (12 итераций волн) и нормаль на 36 итераций —
// до 64×12 + 3×36 = 876 волновых вычислений на пиксель. Пресеты quality:
//   quality 1:  6 шагов ×  6 итераций + нормаль 12 →  36 +  36 =  72;
//   quality 2: 10 шагов × 10 итераций + нормаль 20 → 100 +  60 = 160 (по умолчанию);
//   quality 3: 16 шагов × 14 итераций + нормаль 28 → 224 +  84 = 308.
// На слабом GPU/RDP рекомендуется quality 1 и SubViewport 320×240 (в 4 раза
// меньше пикселей), затем апскейл. Цвета линейные (без source_color), тонмаппинг
// и гамма свои — COLOR уже sRGB, как в референсе.
// ============================================================================

// --- Экран и качество ---
uniform vec2 resolution = vec2(640.0, 480.0);          // размер вьюпорта в px (аспект луча)
uniform int quality : hint_range(1, 3) = 2;            // пресет цена/качество: 1 лёгкий, 2 базовый, 3 высокий
uniform int march_steps : hint_range(0, 24) = 0;       // шагов реймарча; 0 — из пресета (6 / 10 / 16)
uniform int wave_iterations : hint_range(0, 36) = 0;   // итераций getwaves в реймарче; 0 — из пресета (6 / 10 / 14)
uniform int normal_iterations : hint_range(0, 36) = 0; // итераций getwaves в нормали; 0 — из пресета (12 / 20 / 28)

// --- Время и вариация ---
uniform float speed : hint_range(0.0, 4.0) = 1.0;      // множитель времени (0 — статичный кадр)
uniform float time_offset = 0.0;                       // сдвиг времени в секундах (для скриншотов/цикла)
uniform float seed = 0.0;                              // вариация: сдвиг фазы волн и точки старта камеры

// --- Вода и камера ---
uniform float water_depth : hint_range(0.2, 4.0) = 1.0;    // WATER_DEPTH: глубина плоскости и амплитуда волн
uniform float camera_height : hint_range(0.2, 10.0) = 1.5; // CAMERA_HEIGHT: высота камеры над y = 0
uniform vec3 scatter_color = vec3(0.0293, 0.0698, 0.1717);// цвет рассеяния/толщи воды (линейный, БЕЗ source_color)
uniform float yaw_speed = 0.15;                        // авто-поворот камеры вокруг Y, рад/с времени
uniform float yaw_offset = 0.0;                        // начальный азимут камеры, рад (0 — взгляд вдоль +Z)
uniform float pitch : hint_range(-1.2, 1.2) = -0.18;   // наклон камеры, рад (<0 — вниз, к воде)

// --- Свет и вывод ---
uniform vec3 sun_direction = vec3(0.0);                // (0,0,0) — авто по формуле референса; иначе направление на солнце
uniform float exposure : hint_range(0.2, 6.0) = 2.0;   // экспозиция до ACES (в референсе 2.0)

// --- Константы референса ---
const float DRAG_MULT = 0.38;
const float WAVE_FREQUENCY_STEP = 1.18;
const float WAVE_TIME_STEP = 1.07;
const float WAVE_WEIGHT_DECAY = 0.2;
const float WAVE_PHASE_SHIFT_K = 0.1;
const float WAVE_ITER_STEP = 1232.399963;
const float WATER_HIT_EPS = 0.01;
const float NORMAL_EPS = 0.01;        // шаг конечных разностей нормали, мировые единицы волн
const float FRESNEL_F0 = 0.04;
const float SUN_POWER = 720.0;
const float SUN_INTENSITY = 210.0;
const float SKY_HORIZON_EPS = 0.0015; // луч ниже горизонта, но почти горизонтальный → считаем небом (см. fragment)
const vec3 ATMOSPHERE_BASE = vec3(5.5, 13.0, 22.4);

// Матрицы ACES референса (фит Stephen Hill; в GLSL/Godot mat3 задаётся по
// столбцам). Числа те же, что в docs/ref-water.glsl.txt; там они перечислены
// по строкам, поэтому здесь столбцы — это строки исходной записи: иначе
// матрицы транспонируются и белый цвет после тонмаппинга уходит в розовый.
// Сумма каждой строки m1 и m2 равна 1.0 — нейтраль остаётся нейтралью.
const mat3 ACES_IN = mat3(
    vec3(0.59719, 0.07600, 0.02840),
    vec3(0.35458, 0.90834, 0.13383),
    vec3(0.04823, 0.01566, 0.83777)
);
const mat3 ACES_OUT = mat3(
    vec3(1.60475, -0.10208, -0.00327),
    vec3(-0.53108, 1.10813, -0.07276),
    vec3(-0.07367, -0.00605, 1.07602)
);

// ---------------------------------------------------------------------------
// Луч камеры из UV (аналог getRay референса, без iMouse).
// UV: (0,0) — левый верх, +Y вниз; мир: +Y вверх. yaw — вокруг мировой Y,
// pitch < 0 — взгляд вниз. Вдали от центра — обычная перспектива с focal = 1.
// ---------------------------------------------------------------------------
vec3 water_camera_ray(vec2 uv, float aspect, float yaw, float pitch_angle)
{
    vec2 p = (uv - 0.5) * vec2(aspect, 1.0);
    vec3 rd = normalize(vec3(p.x, -p.y, 1.0));

    // Наклон камеры (вокруг X): центр (0,0,1) → (0, sin(pitch), cos(pitch)).
    float cp = cos(pitch_angle);
    float sp = sin(pitch_angle);
    rd = vec3(rd.x, (rd.y * cp) + (rd.z * sp), (-rd.y * sp) + (rd.z * cp));

    // Авто-поворот камеры (вокруг Y).
    float cy = cos(yaw);
    float sy = sin(yaw);
    rd = vec3((rd.x * cy) + (rd.z * sy), rd.y, (-rd.x * sy) + (rd.z * cy));
    return normalize(rd);
}

// ---------------------------------------------------------------------------
// Волны: одна направленная волна (порт wavedx).
// x — фаза, wave = exp(sin(x) - 1) ∈ [e^-2, 1] (острые гребни, плоские ложбины),
// dx = wave * cos(x); возврат (высота, -производная) для драга выборки.
// ---------------------------------------------------------------------------
vec2 water_wavedx(vec2 position, vec2 direction, float frequency, float timeshift)
{
    float x = (dot(direction, position) * frequency) + timeshift;
    float wave = exp(sin(x) - 1.0);
    float dx = wave * cos(x);
    return vec2(wave, -dx);
}

// Сумма направленных волн (порт getwaves). position — мировые XZ, iterations —
// число волн, t — время (уже умноженное на speed), wave_seed — сдвиг фазы.
// Направления p = (sin(iter), cos(iter)) с iter += 1232.399963 дают
// квазислучайный набор направлений; частота растёт ×1.18, время ×1.07,
// вес → 0 на 20% за шаг; каждая следующая волна искажает выборку (драг).
float water_getwaves(vec2 position, int iterations, float t, float wave_seed)
{
    float wave_phase_shift = (length(position) * WAVE_PHASE_SHIFT_K) + (wave_seed * 6.2831853);
    float iter = 0.0;
    float frequency = 1.0;
    float time_multiplier = 2.0;
    float weight = 1.0;
    float sum_of_values = 0.0;
    float sum_of_weights = 0.0;

    int count = max(iterations, 1);
    for (int i = 0; i < count; i++)
    {
        vec2 dir = vec2(sin(iter), cos(iter));
        vec2 res = water_wavedx(position, dir, frequency, (t * time_multiplier) + wave_phase_shift);
        position += dir * res.y * weight * DRAG_MULT;
        sum_of_values += res.x * weight;
        sum_of_weights += weight;
        weight = mix(weight, 0.0, WAVE_WEIGHT_DECAY);
        frequency *= WAVE_FREQUENCY_STEP;
        time_multiplier *= WAVE_TIME_STEP;
        iter += WAVE_ITER_STEP;
    }

    return sum_of_values / sum_of_weights;
}

// ---------------------------------------------------------------------------
// Реймарч по воде (порт raymarchwater с сокращённым числом шагов).
// start — точка входа луча в плоскость y = 0, end — в плоскость y = -depth.
// Поверхность волн: height = getwaves(xz) * depth - depth ∈ [-depth, 0].
// Шаг pos += dir * (pos.y - height) — прыжок вниз по вертикальному зазору,
// сходится геометрически. Попадание: height + 0.01 > pos.y. Возвращает
// расстояние от камеры до воды; если не сошлось — distance(start, camera).
// ---------------------------------------------------------------------------
float water_raymarch(vec3 camera, vec3 start, vec3 end, float depth, int steps, int iterations, float t, float wave_seed)
{
    vec3 pos = start;
    vec3 dir = normalize(end - start);
    int count = max(steps, 1);
    for (int i = 0; i < count; i++)
    {
        float height = (water_getwaves(pos.xz, iterations, t, wave_seed) * depth) - depth;
        if (height + WATER_HIT_EPS > pos.y)
        {
            return distance(pos, camera);
        }
        pos += dir * (pos.y - height);
    }

    return distance(start, camera);
}

// ---------------------------------------------------------------------------
// Нормаль к поверхности волн (порт getNormal): прямые конечные разности
// высоты по X и Z, 3 вызова getwaves. Для графика y = h(x, z):
// N ∝ (-dh/dx, 1, -dh/dz), после умножения на eps: (h_c - h_x, eps, h_c - h_z).
// ---------------------------------------------------------------------------
vec3 water_normal(vec2 position, float eps, float depth, int iterations, float t, float wave_seed)
{
    float h_c = water_getwaves(position, iterations, t, wave_seed) * depth;
    float h_x = water_getwaves(position + vec2(eps, 0.0), iterations, t, wave_seed) * depth;
    float h_z = water_getwaves(position + vec2(0.0, eps), iterations, t, wave_seed) * depth;
    return normalize(vec3(h_c - h_x, eps, h_c - h_z));
}

// ---------------------------------------------------------------------------
// Дешёвая аналитическая атмосфера (порт extra_cheap_atmosphere).
// raydir.y >= 0 (небо или отражённый луч). special_trick усиливает яркость
// у горизонта, suncolor теплеет при низком солнце, mymie — светлый ореол (Mie)
// вокруг солнца. Формулы и константы — как в референсе.
// ---------------------------------------------------------------------------
vec3 water_atmosphere(vec3 raydir, vec3 sundir)
{
    float special_trick = 1.0 / (raydir.y + 0.1);
    float trick2 = 1.0 / ((sundir.y * 11.0) + 1.0);
    float sundot = dot(sundir, raydir);
    float raysundt = sundot * sundot;                    // ref: pow(abs(dot), 2)
    float sundt = pow(max(0.0, sundot), 8.0);
    float mymie = sundt * special_trick * 0.2;

    vec3 suncolor = mix(vec3(1.0), max(vec3(0.0), vec3(1.0) - (ATMOSPHERE_BASE / 22.4)), trick2);
    vec3 bluesky = (ATMOSPHERE_BASE / 22.4) * suncolor;
    vec3 bluesky2 = max(vec3(0.0), bluesky - (ATMOSPHERE_BASE * (0.002 * (special_trick - (6.0 * sundir.y * sundir.y)))));
    bluesky2 *= special_trick * (0.24 + (raysundt * 0.24));

    return (bluesky2 * (1.0 + pow(1.0 - raydir.y, 3.0))) + vec3(mymie);
}

// Резкое солнце (порт getSun): узкий диск 720-й степени, HDR-яркость 210
// (ACES с экспозицией 2.0 превращает его в белое пятно с ореолом).
vec3 water_sun(vec3 dir, vec3 sundir)
{
    return vec3(pow(max(0.0, dot(dir, sundir)), SUN_POWER) * SUN_INTENSITY);
}

// ACES референса (RRT+ODT fit) с точными матрицами и гаммой 1/2.2.
// clamp до pow обязателен: иначе отрицательные каналы дают NaN.
vec3 water_aces(vec3 color)
{
    vec3 v = ACES_IN * color;
    vec3 a = (v * (v + 0.0245786)) - 0.000090537;
    vec3 b = (v * ((0.983729 * v) + 0.4329510)) + 0.238081;
    return pow(clamp(ACES_OUT * (a / b), 0.0, 1.0), vec3(1.0 / 2.2));
}

void fragment()
{
    vec2 res = max(resolution, vec2(1.0));
    float aspect = res.x / res.y;

    // Время (с учётом speed/time_offset), общий поворот камеры.
    float t = (TIME + time_offset) * speed;
    float yaw = (t * yaw_speed) + yaw_offset;

    // Солнце: ручное направление, если задано, иначе авто по формуле референса.
    vec3 sun_dir;
    if (dot(sun_direction, sun_direction) > 1e-6)
    {
        sun_dir = normalize(sun_direction);
    }
    else
    {
        sun_dir = normalize(vec3(-0.07735, 0.5 + (sin((t * 0.2) + 2.6) * 0.45), 0.57735));
    }

    // Разрешение качества: 0 в override-юниформе — взять значение пресета.
    int q = clamp(quality, 1, 3);
    int preset_steps = (q == 1) ? 6 : ((q == 2) ? 10 : 16);
    int preset_wave = (q == 1) ? 6 : ((q == 2) ? 10 : 14);
    int preset_norm = (q == 1) ? 12 : ((q == 2) ? 20 : 28);
    int steps = (march_steps > 0) ? clamp(march_steps, 1, 24) : preset_steps;
    int wave_it = (wave_iterations > 0) ? clamp(wave_iterations, 1, 36) : preset_wave;
    int norm_it = (normal_iterations > 0) ? clamp(normal_iterations, 1, 36) : preset_norm;

    vec3 ray = water_camera_ray(UV, aspect, yaw, pitch);

    vec3 col;
    // Луч выше горизонта (или почти горизонтальный — чтобы не делить на ~0 и
    // не терять точность sin/exp на бесконечных XZ) — рисуем небо.
    if (ray.y >= -SKY_HORIZON_EPS)
    {
        col = water_atmosphere(ray, sun_dir) + water_sun(ray, sun_dir);
    }
    else
    {
        // Камера как в референсе: origin = (0.2 * t, camera_height, 1.0) + сдвиг от seed.
        vec3 cam = vec3((t * 0.2) + (seed * 13.7), camera_height, 1.0 + (seed * 7.3));
        float depth = max(water_depth, 0.05);

        // Пересечения луча с highPlane (y = 0) и lowPlane (y = -depth).
        vec3 start = cam + (ray * (-cam.y / ray.y));
        vec3 end = cam + (ray * ((-depth - cam.y) / ray.y));

        // Реймарч до волновой поверхности; dist — путь от камеры до точки попадания.
        float dist = water_raymarch(cam, start, end, depth, steps, wave_it, t, seed);
        vec3 hit = cam + (ray * dist);

        // Нормаль волн + приглушение рельефа вдали (как в референсе).
        vec3 n = water_normal(hit.xz, NORMAL_EPS, depth, norm_it, t, seed);
        n = normalize(mix(n, vec3(0.0, 1.0, 0.0), 0.8 * min(1.0, sqrt(dist * 0.01) * 1.1)));

        // Френель Шлика (F0 = 0.04) и отражённый луч, всегда уходящий вверх.
        float ndv = max(0.0, dot(-n, ray));
        float fresnel = FRESNEL_F0 + ((1.0 - FRESNEL_F0) * pow(1.0 - ndv, 5.0));
        vec3 refl = reflect(ray, n);
        refl.y = abs(refl.y);

        vec3 reflection = water_atmosphere(refl, sun_dir) + water_sun(refl, sun_dir);
        // Рассеяние в толще: ярче на гребнях (hit.y ближе к 0), темнее в ложбинах.
        vec3 scattering = scatter_color * (0.1 * (0.2 + ((hit.y + depth) / depth)));

        col = (fresnel * reflection) + scattering;
    }

    COLOR = vec4(water_aces(col * exposure), 1.0);
}
