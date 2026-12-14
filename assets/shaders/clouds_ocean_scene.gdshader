shader_type canvas_item;
render_mode blend_mix;

#include "res://assets/shaders/lib/common.gdshaderinc"

// ============================================================================
// Dark Space — процедурная сцена «облака и океан» (полноэкранный canvas_item).
//
// ИСТОЧНИК (референс владельца проекта, использование разрешено):
//   docs/ref-clouds-water.glsl.txt — Shadertoy-стиль «Clouds and water
//   alternative» (multi-pass): сферическая оболочка атмосферы с облаками,
//   Ми-фаза (численный фит), океан на sea_octave/mapWater, плавающий куб,
//   мягкие тени/преломление, отдельные bloom / TAA / виньетка.
//   docs/ref-water.glsl.txt — родственный референс воды; из него взяты только
//   идеи (ACES-тонмаппинг Narkowicz/Stephen Hill, Fresnel + отражение неба).
//   Общие хэши/шумы/ACES — из assets/shaders/lib/common.gdshaderinc.
//
// ЧТО УДАЛЕНО ПРИ ПОРТЕ:
//   - все текстуры iChannel0..3 (шумовые/объёмные LUT) — заменены
//     процедурными value-шумами ds_noise1/ds_noise3/ds_hash22;
//   - плавающий скруглённый куб: рейкаст, мягкие тени, преломление, каустика;
//   - сферическая оболочка атмосферы с EARTH_RADIUS = 6300e3, ATM_START/END;
//   - временное сглаживание (TAA YCoCg), отдельные bloom- и post-пассы,
//     хроматическая аберрация, фоновое звёздное небо;
//   - iMouse / «часы» солнца: камера и солнце управляются юниформами.
//
// ЧТО СВЁРНУТО В ОДИН ПРОХОД:
//   - bloom → два мягких ореола вокруг солнца (pow(mu, 300) + pow(mu, 48))
//     и Ми-ореол; свечение облаков к солнцу — через фазовую функцию;
//   - post (экспозиция, ACES, гамма, виньетка) — в конце fragment();
//   - небо/дымка — компактный градиент + Ми-фаза + HG-фаза тумана.
//
// КАК ПОРТИРОВАНЫ ФОРМУЛЫ:
//   - numericalMieFit → co_mie_phase(): 4 экспоненты с const-параметрами
//     референса (bp0..bp9), без таблиц;
//   - clouds(p) → co_cloud_weather() + co_cloud_sample(): два 2D-шума погоды
//     (крупный массив + окна, порог от cloud_cover; в ref погода линейна,
//     здесь обострена степенью 2.0 — см. комментарии в функции), профиль по
//     высоте smoothstep(0,0.5,h)*smoothstep(1,0.5,h), cloudShape = pow(weather,
//     0.3+1.5*smoothstep(0.2,0.5,h)), вычитание центрированного 3D-fbm
//     (2 окт.) и адвектируемой billow-детали. Вместо сферы Земли — локальный
//     слой над морем: высоты cloud_base .. cloud_base+cloud_thickness
//     (по умолчанию 100..130 ед. — камера 1.6 ед. над водой, ПОД облаками;
//     буквальные «1.0..2.0» над морем накрыли бы камеру с высотой 1.6).
//     h = (y - cloud_base)/cloud_thickness ∈ [0,1] — аналог cloudHeight из ref;
//   - свет к солнцу (сокращённый lightRay): 1..3 шага на расстояниях
//     (j+0.5)*0.35*cloud_thickness вдоль sun_dir; из их плотностей считается
//     light_avg, по которой exp(-2.8*light_avg) и высотный множитель дают
//     фактор освещённости s (в ref — 7/20 шагов с Beer-Lambert);
//   - skyRay → 2/3/5 первичных выборок вдоль луча (quality 1/2/3) сверху вниз
//     с накоплением T *= 1 - a, a = 1 - exp(-density*extinction*dt) и
//     albedo-подобным radiance (в референсе 13/35 шагов и интегрирование
//     (radiance - radiance*exp(-d*step))/d);
//   - sea_octave() → co_sea_octave(): domain-warp векторным шумом
//     co_sea_noise(), |sin|/|cos|-смесь и pow(..., choppy);
//   - mapWater() → co_map_water(): встречные бегущие волны (uv ± seaTime),
//     octave_m (масштаб ×2 + поворот), freq ×1.9, amp ×0.22, choppy → 1;
//   - пересечение с водой: аналитическое пересечение с y = 0 + 2–3 шага
//     смещения по высоте волны t = t_plane + h(xz)/|rd.y| (height
//     displacement); в референсе был secant/bisection на 8 итераций;
//     нормаль — конечные разности (2 вызова mapWater, центр переиспользуется
//     из трассировки), с приглушением рельефа по дистанции;
//   - getSeaColor(): Fresnel Schlick (F0 = 0.02), отражение = небо + диск
//     солнца, притенение толщи облаком (cloud shadow tint), подповерхностное
//     рассеяние по HG(mu, 0.5), блик GGX (roughness 0.105), пена на гребнях;
//     в конце — смешение с дымкой по экспоненте + HG-фаза тумана
//     (0.5*HG(mu,0.7) + 0.5*HG(mu,-0.6) из ref);
//   - тонмаппинг — ACES (ds_tonemap: ds_aces + гамма 1/2.2), экспозиция 1.0.
//
// ПРОИЗВОДИТЕЛЬНОСТЬ (Compatibility/ANGLE, RDP):
//   Пресеты quality (число выборок):
//     q 1: облака 2 осн. + 1 свет, форма 1 окт., деталь 1 окт.; волны 3 окт.,
//          трассировка 2 шага;
//     q 2: облака 3 осн. + 2 света, форма 2 окт., деталь 1 окт.; волны 4 окт.,
//          трассировка 2 шага (по умолчанию);
//     q 3: облака 5 осн. + 3 света, форма 2 окт., деталь 2 окт.; волны 5 окт.,
//          трассировка 3 шага.
//   Бюджет шумов на пиксель при quality 2 (считая каждый вызов шума/fbm):
//     - пиксель неба с облаком (худший случай): 3 осн. выборки × (2 шума 2D +
//       3 шума 3D = 5) = 15 + свет 3 × 2 шага × (2 шума 2D + 1 шум 3D = 3) =
//       18 → 33 вызова; ясное небо/разрывы: 6–12 (световые шаги и деталь не
//       считаются, если плотность нулевая); q 1: 2×(4+3) = 14; q 3: 5×(6+9) = 75;
//     - пиксель океана (худший случай): 4 вызова mapWater × 4 окт. × 2
//       sea_octave = 32 (векторный шум) + тень облака (2 шума 2D) +
//       пена (1×2D, только на гребне) → 35; q 1: 24+2+1 = 27;
//       q 3: 50+2+1 = 53.
//   Среднее по кадру заметно ниже: световые шаги, деталь и пена считаются
//   только при ненулевой плотности/высоком гребне. На слабом GPU/RDP:
//   quality = 1 и рендер в SubViewport 320×240 (в 4 раза меньше пикселей)
//   с апскейлом. Цвета юнифоров линейные (без source_color): тонмаппинг и
//   гамма делаются в шейдере, как в water_ocean.gdshader.
// ============================================================================

// --- Экран, время и качество ---
uniform vec2 resolution = vec2(640.0, 480.0);           // размер вьюпорта, px (аспект луча)
uniform int quality : hint_range(1, 3) = 2;             // пресет: 1 лёгкий (RDP), 2 базовый, 3 высокий
uniform float seed = 0.0;                               // вариация: сдвиг облаков, волн и пены
uniform float speed : hint_range(0.0, 4.0) = 1.0;       // множитель времени (0 — статичный кадр)
uniform float time_offset = 0.0;                        // сдвиг времени, с (для скриншотов/цикла)
uniform float exposure : hint_range(0.2, 6.0) = 1.0;    // экспозиция до ACES
uniform float vignette : hint_range(0.0, 1.0) = 0.25;   // лёгкое затемнение углов (0 — выкл.)

// --- Камера ---
uniform float yaw_speed = 0.03;                         // скорость поворота камеры вокруг Y, рад/с
uniform float yaw_offset = 0.0;                         // начальный азимут взгляда, рад
uniform float pitch : hint_range(-1.2, 1.2) = -0.12;    // наклон взгляда, рад (<0 — вниз, к воде)
uniform float cam_height : hint_range(0.3, 20.0) = 1.6; // высота камеры над уровнем моря

// --- Солнце, небо, дымка ---
uniform float sun_azimuth = 0.30;                       // азимут солнца, рад (0 — вдоль +Z, + — вправо)
uniform float sun_elevation : hint_range(0.02, 1.5) = 0.13; // высота солнца над горизонтом, рад (низкое солнце)
uniform vec3 sun_color = vec3(1.0, 0.80, 0.55);         // цвет низкого солнца (линейный)
uniform float sun_glow : hint_range(0.0, 6.0) = 0.5;    // сила Ми-ореола и свёрнутого bloom
uniform vec3 sky_zenith = vec3(0.035, 0.16, 0.52);      // цвет зенита (линейный)
uniform vec3 sky_horizon = vec3(0.52, 0.71, 0.90);      // цвет горизонта, светло-голубой (линейный)
uniform float fog_density : hint_range(0.0, 0.01) = 0.0013; // плотность дымки, 1/ед. дистанции

// --- Облака ---
uniform float cloud_cover : hint_range(0.0, 1.0) = 0.50;    // покрытие неба (0 — ясно, 1 — сплошняк)
uniform float cloud_speed : hint_range(0.0, 4.0) = 1.0;     // множитель скорости ветра
uniform float cloud_base : hint_range(5.0, 200.0) = 100.0;  // нижняя граница слоя (h = 0)
uniform float cloud_thickness : hint_range(5.0, 200.0) = 30.0; // толщина слоя (h = 1)
uniform vec3 cloud_light = vec3(1.0, 0.99, 0.96);       // освещённая часть облака (линейный)
uniform vec3 cloud_shadow = vec3(0.13, 0.19, 0.33);     // теневая/рассеянная часть (линейный)

// --- Океан ---
uniform float sea_height : hint_range(0.05, 2.0) = 0.6; // SEA_HEIGHT ref: амплитуда волн
uniform float sea_choppy : hint_range(1.0, 8.0) = 4.0;  // SEA_CHOPPY ref: «острота» гребней
uniform float sea_freq : hint_range(0.02, 1.0) = 0.16;  // SEA_FREQ ref: базовая частота волн
uniform vec3 sea_color = vec3(0.03, 0.15, 0.24);        // основной цвет воды (линейный)
uniform vec3 deep_color = vec3(0.006, 0.035, 0.075);    // глубина/ложбины волн (линейный)
uniform float foam_amount : hint_range(0.0, 1.0) = 0.35; // пена на гребнях (0 — выкл.)

// --- Константы сцены ---
const float CLOUD_EXTINCTION = 0.030;  // коэффициент ослабления на единицу длины луча
const float SUN_DISC_POWER = 6000.0;   // резкость диска солнца (угловой радиус ≈ 0.88°)
const float SUN_DISC_GAIN = 60.0;      // HDR-яркость диска до ACES
const float SEA_F0 = 0.02;             // Fresnel при нормальном падении (в ref 0.02)
const float SEA_GGX_ROUGH = 0.105;     // шероховатость GGX (в ref 0.05 — слишком узко для 640×480)
const float SEA_NORMAL_EPS = 0.012;    // шаг конечных разностей нормали волн
const float SEA_SSS_GAIN = 8.0;        // сила подповерхностного рассеяния (в ref 12 * 0.6 = 7.2)
const float HORIZON_EPS = 0.0015;      // лучи не ниже этого — рисуем как небо/дымку горизонта

// ---------------------------------------------------------------------------
// Ми-фаза: порт numericalMieFit(costh) из ref-clouds-water.glsl.txt.
// 4 экспоненты: bp1*c+bp2, bp5*p1², bp6*c, bp9*c; веса bp0, bp4, bp7, bp8;
// p1 = costh + bp3. Даёт узкий пик вперёд (≈5.1 при mu = 1), плавный фон
// ≈0.026 и слабый задний лепесток (≈0.25 при mu = -1).
// ---------------------------------------------------------------------------
float co_mie_phase(float mu)
{
    float p1 = mu + 0.8194068;
    vec4 e = exp(vec4((-65.0 * mu) - 55.0, -83.70334 * p1 * p1, 7.810083 * mu, -4.552125e-12 * mu));
    return dot(vec4(9.805233e-06, 0.1388198, 2.054747e-03, 2.600563e-02), e);
}

// Фаза Хеньи-Гринштейна с нормировкой 1/(4π); mu = cos угла рассеяния.
// Используется для подповерхностного рассеяния воды, облаков и дымки.
float co_hg_phase(float mu, float g)
{
    float g2 = g * g;
    float denom = max((1.0 + g2) - (2.0 * g * mu), 1e-4);
    return (1.0 - g2) / ((2.0 * DS_TAU) * pow(denom, 1.5));
}

// Фаза облака: 0.14*Ми-фит (венец у солнца) + двухлепестковый HG
// (0.5*HG(mu, 0.55) + 0.3*HG(mu, -0.25)). Даёт серебристую кайму на просвет
// у солнца (≈1.1 при mu = 1, ≈0.2 на 37°) и ровный фон ≈0.03 в тени.
float co_cloud_phase(float mu)
{
    return (0.14 * co_mie_phase(max(mu, 0.0))) + (0.5 * co_hg_phase(mu, 0.55)) + (0.3 * co_hg_phase(mu, -0.25));
}

// ---------------------------------------------------------------------------
// Базовое небо без диска солнца (используется и для отражений, и для дымки).
// Градиент зенит → светлый горизонт, тёплый горизонт со стороны солнца,
// Ми-ореол (численный фит) и мягкое свёрнутое свечение pow(mu, 48)
// (замена отдельного bloom-пасса).
// ---------------------------------------------------------------------------
vec3 co_sky_base(vec3 rd, vec3 sun_dir)
{
    float y = clamp(rd.y, 0.0, 1.0);
    float grad = pow(1.0 - y, 5.0);
    vec3 col = mix(sky_zenith, sky_horizon, grad);

    float mu = clamp(dot(rd, sun_dir), -1.0, 1.0);
    float mup = max(mu, 0.0);

    // Тёплый светлый сектор у горизонта со стороны солнца: подмешиваем цвет
    // низкого солнца к голубому горизонту (иначе добавка просто выбеливает).
    vec2 rh = normalize(rd.xz + vec2(1e-5, 0.0));
    vec2 sh = normalize(sun_dir.xz + vec2(1e-5, 0.0));
    float az = max(dot(rh, sh), 0.0);
    float warm = pow(az, 6.0) * pow(1.0 - y, 7.0);
    vec3 warm_col = (sun_color * 1.05) + (sky_horizon * 0.15);
    col = mix(col, warm_col, warm * 0.75);

    // Ми-ореол (сильный forward scatter) + два свёрнутых ореола (замена bloom):
    // широкий фит с малым весом 0.05 (не заливает всё небо), узкий венец
    // pow(mu, 300)*1.8 и мягкое свечение pow(mu, 48)*0.25 вокруг диска солнца.
    // Всё вместе умножается на sun_glow (0 — чистое небо без ореола).
    float glow = (co_mie_phase(mup) * 0.05) + (pow(mup, 300.0) * 1.8) + (pow(mup, 48.0) * 0.25);
    col += sun_color * (glow * sun_glow);
    return col;
}

// Диск солнца (резкий, HDR); добавляется только к прямым лучам неба и
// отражённым лучам воды — в дымку горизонта не входит.
vec3 co_sun_disc(vec3 rd, vec3 sun_dir)
{
    float mu = max(dot(rd, sun_dir), 0.0);
    return sun_color * (pow(mu, SUN_DISC_POWER) * SUN_DISC_GAIN);
}

// Цвет дымки горизонта в направлении rd: то же небо при y = 0 плюс добавка
// HG-фазы тумана (0.5*HG(mu,0.7) + 0.5*HG(mu,-0.6) как fogPhase из ref).
vec3 co_haze_col(vec3 rd, vec3 sun_dir)
{
    vec2 hd = normalize(rd.xz + vec2(1e-6, 0.0));
    vec3 hr = vec3(hd.x, 0.0, hd.y);
    float mu = clamp(dot(hr, sun_dir), -1.0, 1.0);
    float fog_phase = (0.5 * co_hg_phase(mu, 0.7)) + (0.5 * co_hg_phase(mu, -0.6));
    return co_sky_base(hr, sun_dir) + (sun_color * (fog_phase * 0.40));
}

// ---------------------------------------------------------------------------
// Погода слоя облаков (порт weather из clouds() референса).
// n1 (низкая частота) — крупные массивы, n2 — окна/разрывы внутри них.
// Оба шума возвращаются в диапазон -1..1, как noise2 в референсе.
// large_w — множитель крупного массива (0..2), возвращается через out.
// ---------------------------------------------------------------------------
float co_cloud_weather(vec2 xz, vec2 drift_big, vec2 drift_med, out float large_w)
{
    // Частоты подобраны под масштаб сцены: ячейка крупной погоды ≈ 310 ед.,
    // средней ≈ 95 ед. — в кадре видны несколько отдельных кучевых облаков
    // и чистые окна синего неба между ними.
    float n1 = (ds_noise1(((xz - drift_big) * 0.0032) + vec2(11.3, 4.7)) * 2.0) - 1.0;
    float n2 = (ds_noise1(((xz - drift_med) * 0.0105) + vec2(3.1, 9.2)) * 2.0) - 1.0;
    // Пороги подобрены под дисперсию нашего value-шума (у референса шум из
    // LUT: там (noise2D - 0.18)*5 и порог 0.28 при диапазоне -1..1).
    large_w = clamp((n1 + 0.45) * 4.0, 0.0, 2.0);
    // cloud_cover = 0.50 → порог ≈ -0.07; 0 → 0.36 (ясно); 1 → -0.50 (сплошняк).
    float thr = mix(0.36, -0.50, clamp(cloud_cover, 0.0, 1.0));
    float w = large_w * max(0.0, n2 - thr) / (1.0 - thr);
    // Степенное обострение (в ref погода линейна, но там 13–35 выборок на луч):
    // при 2–5 выборках вытягивает компактные кучевые «кочаны» из пологих
    // максимумов шума, оставляя между ними чистые окна синего неба.
    return pow(w, 2.0) * 1.6;
}

// ---------------------------------------------------------------------------
// Одна выборка поля облаков (порт clouds(p, cloudHeight, fast) из ref).
// p — точка сцены (мировые единицы), h — нормированная высота слоя 0..1.
// shape_oct / detail_oct — число октав fbm (1..2), задаются пресетом quality.
// Возвращает vec2(плотность 0..1, large_w).
// ---------------------------------------------------------------------------
vec2 co_cloud_sample(vec3 p, float h, vec2 drift_big, vec2 drift_med, vec3 drift_shape, vec3 drift_detail, int shape_oct, int detail_oct)
{
    float large_w;
    float weather = co_cloud_weather(p.xz, drift_big, drift_med, large_w);

    // Профиль по высоте (как в ref): облако шире всего в середине слоя
    // и сходит на нет у основания и вершины.
    weather *= smoothstep(0.0, 0.5, h) * smoothstep(1.0, 0.5, h);
    if (weather <= 0.001)
    {
        return vec2(0.0, large_w);
    }

    // cloudShape = pow(weather, 0.3 + 1.5*smoothstep(0.2, 0.5, h)) из ref:
    // внизу облако широкое (степень 0.3), к середине/верху — выпуклые «кочаны».
    float shape = pow(weather, 0.3 + (1.5 * smoothstep(0.2, 0.5, h)));

    // Крупный 3D-fbm-разрез формы (в ref p*0.01, здесь ячейка ≈36 ед.).
    // ВАЖНО: шум центрируется в -1..1 (как noise3 в ref): в ref fbm имеет
    // нулевое среднее и амплитуду ±0.875, поэтому эрозия реально меняет
    // силуэт с высотой (объём), а не просто вычитает константу.
    vec3 ps = (p - drift_shape) * 0.028;
    float fb = 0.5 * ((ds_noise3(ps) * 2.0) - 1.0);
    if (shape_oct > 1)
    {
        fb += 0.25 * ((ds_noise3((ps * 2.03) + vec3(17.3, 5.1, 9.7)) * 2.0) - 1.0);
    }
    else
    {
        fb *= 1.5;   // одна октава: та же амплитуда ±0.75
    }
    float den = shape - (0.75 * fb);
    if (den <= 0.0)
    {
        return vec2(0.0, large_w);
    }

    // Мелкая адвектируемая деталь (в ref fbm(p*0.05) с отдельным сдвигом по y),
    // движется быстрее формы; для световых шагов не считается. «Биллоу»
    // 1 - |n| минус 0.5: округлые кочаны с резкими складками (нулевое среднее).
    if (detail_oct > 0)
    {
        vec3 pd = (p - drift_detail) * 0.085;
        float det = (1.0 - abs((2.0 * ds_noise3(pd)) - 1.0)) - 0.5;
        if (detail_oct > 1)
        {
            det += 0.5 * ((1.0 - abs((2.0 * ds_noise3((pd * 2.07) + vec3(9.1, 13.7, 3.3))) - 1.0)) - 0.5);
        }
        den -= 0.28 * det;
        if (den <= 0.0)
        {
            return vec2(0.0, large_w);
        }
    }

    // Финальная плотность как в ref: largeWeather * 0.2 * min(1, 5*den);
    // здесь 0.5 * clamp(2.4*den, 0, 1): плавное нарастание от края к ядру.
    float dens = clamp(large_w * 0.5 * clamp(den * 2.4, 0.0, 1.0), 0.0, 1.0);
    return vec2(dens, large_w);
}

// ---------------------------------------------------------------------------
// Тень от облаков на воде: вместо 7–20 сэмплов lightRay из ref — одна выборка
// крупной «погоды» (2D-шум, без 3D-эрозии) в точке пересечения луча к солнцу
// со средней высотой слоя. Это даёт широкие мягкие полутени (без резных
// границ) и экономит 3D-шум на пиксель океана.
// Возвращает 0..1: 1 — солнце, ≈0.25 — тень под мощным облачным массивом.
// ---------------------------------------------------------------------------
float co_cloud_shadow(vec3 p, vec3 sun_dir, vec3 cloud_shift, vec2 drift_big, vec2 drift_med)
{
    float sy = max(sun_dir.y, 0.02);
    float h = 0.45;
    float t = ((cloud_base + (cloud_thickness * h)) - p.y) / sy;
    vec2 xz = (p + (sun_dir * t) + cloud_shift).xz;
    float large_w;
    float w = co_cloud_weather(xz, drift_big, drift_med, large_w);
    return 1.0 - (0.75 * smoothstep(0.5, 3.0, w));
}

// ---------------------------------------------------------------------------
// Векторный value-шум (замена текстурного noise(uv) из sea_octave).
// ---------------------------------------------------------------------------
vec2 co_sea_noise(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - (2.0 * f));
    vec2 a = ds_hash22(i);
    vec2 b = ds_hash22(i + vec2(1.0, 0.0));
    vec2 c = ds_hash22(i + vec2(0.0, 1.0));
    vec2 d = ds_hash22(i + vec2(1.0, 1.0));
    return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

// Одна октава волн (порт sea_octave): domain-warp шумом, обострённая смесь
// |sin|/|cos| и степенная «заострённость» choppy. Диапазон 0..1.
float co_sea_octave(vec2 uv, float choppy)
{
    uv += co_sea_noise(uv);
    vec2 wv = 1.0 - abs(sin(uv));
    vec2 swv = abs(cos(uv));
    wv = mix(wv, swv, wv);
    float base = clamp(1.0 - pow(clamp(wv.x * wv.y, 0.0, 1.0), 0.65), 0.0, 1.0);
    return pow(base, choppy);
}

// Итеративная карта волн (порт mapWater): на октаву два вызова sea_octave
// (встречные бегущие волны (uv ± seaTime)*freq), затем uv *= octave_m
// (масштаб ×2 + поворот), freq ×1.9, amp ×0.22, choppy → 1.
// Высота ≥ 0: волны поднимаются только вверх от уровня y = 0.
float co_map_water(vec2 uv, float sea_time, int octaves)
{
    float freq = sea_freq;
    float amp = sea_height;
    float choppy = sea_choppy;
    mat2 octave_m = mat2(vec2(1.6, 1.2), vec2(-1.2, 1.6));
    uv.x *= 0.75;
    float h = 0.0;
    for (int i = 0; i < octaves; i++)
    {
        float d = co_sea_octave((uv + vec2(sea_time)) * freq, choppy);
        d += co_sea_octave((uv - vec2(sea_time)) * freq, choppy);
        h += d * amp;
        uv = octave_m * uv;
        freq *= 1.9;
        amp *= 0.22;
        choppy = mix(choppy, 1.0, 0.2);
    }
    return h;
}

// Нормализованное распределение GGX (Trowbridge-Reitz) для блика солнца.
float co_ggx_ndf(float NoH, float roughness)
{
    float a = roughness * roughness;
    float a2 = a * a;
    float d = (NoH * NoH * (a2 - 1.0)) + 1.0;
    return a2 / ((DS_PI * d * d) + 1e-7);
}

void fragment()
{
    vec2 res = max(resolution, vec2(1.0));
    float aspect = res.x / res.y;

    // Время и поворот камеры (без iMouse: yaw = yaw_offset + t * yaw_speed).
    float t = (TIME + time_offset) * speed;
    float yaw = yaw_offset + (t * yaw_speed);

    // Направление на солнце из азимута и высоты (низкое солнце по умолчанию).
    float se = max(sun_elevation, 0.02);
    vec3 sun_dir = normalize(vec3(cos(se) * sin(sun_azimuth), sin(se), cos(se) * cos(sun_azimuth)));

    // Луч камеры: UV (0,0) — левый верх, мир +Y вверх, focal = 1.
    vec2 p = (UV - 0.5) * vec2(aspect, 1.0);
    p.y = -p.y;
    vec3 rd = normalize(vec3(p, 1.0));

    // Наклон (вокруг X, pitch < 0 — вниз) и поворот (вокруг Y) — как в water_ocean.
    float cp = cos(pitch);
    float sp = sin(pitch);
    rd = vec3(rd.x, (rd.y * cp) + (rd.z * sp), (-rd.y * sp) + (rd.z * cp));
    float cy = cos(yaw);
    float sy = sin(yaw);
    rd = vec3((rd.x * cy) + (rd.z * sy), rd.y, (-rd.x * sy) + (rd.z * cy));
    rd = normalize(rd);

    // Камера над водой: лёгкое покачивание по высоте (порт «камеры на волнах»).
    vec3 cam = vec3(0.0, cam_height + (sin(t * 0.8) * 0.04), 0.0);

    // Пресеты качества: число выборок облаков и октав волн.
    int q = clamp(quality, 1, 3);
    int cloud_steps = (q == 1) ? 2 : ((q == 2) ? 3 : 5);
    int light_steps = (q == 1) ? 1 : ((q == 2) ? 2 : 3);
    int shape_oct = (q == 1) ? 1 : 2;
    int detail_oct = (q == 3) ? 2 : 1;
    int wave_oct = (q == 1) ? 3 : ((q == 2) ? 4 : 5);
    int trace_steps = (q == 3) ? 3 : 2;

    // Сид: сдвиг облаков, волн и пены (статистика сцены не меняется).
    vec2 seed2 = vec2(fract((seed * 0.371) + 0.13), fract((seed * 0.613) + 0.57)) * 500.0;
    vec3 cloud_shift = vec3(seed2.x, 0.0, seed2.y);

    // Дрейф слоёв облаков (мировые ед./с): погода → форма → деталь всё быстрее,
    // как разные сдвиги TIME в ref (10.3 / 8.3 / 12.3 / 15.2).
    float ws = t * cloud_speed;
    vec2 drift_big = vec2(-4.0, 1.5) * ws;
    vec2 drift_med = vec2(-5.5, 2.0) * ws;
    vec3 drift_shape = vec3(-2.5, 0.0, 0.9) * ws;
    vec3 drift_detail = vec3(-5.0, 0.35, 1.6) * ws;

    // Дымка горизонта общая для неба (дальние облака) и океана.
    vec3 haze_col = co_haze_col(rd, sun_dir);
    vec3 col;

    if (rd.y > -HORIZON_EPS)
    {
        // ================= НЕБО + ОБЪЁМНЫЕ ОБЛАКА =================
        vec3 sky_col = co_sky_base(rd, sun_dir) + co_sun_disc(rd, sun_dir);
        col = sky_col;

        // Луч в слой облаков: пересечения с нижней и верхней плоскостями слоя.
        float rdy = max(rd.y, 0.0008);
        float t0 = max(cloud_base - cam.y, 0.5) / rdy;
        float t1 = ((cloud_base + cloud_thickness) - cam.y) / rdy;
        float dt = (t1 - t0) / float(cloud_steps);

        float mu = dot(rd, sun_dir);
        float cphase = co_cloud_phase(mu);
        // Шаг к солнцу — 0.35 толщины слоя (≈10.5 ед. при слое 30): точки на
        // 5.25 / 15.75 / 26.25 ед. в сторону солнца для 1–3 шагов (аналог stepL
        // из lightRay, укорочен под 2–3 шага и слой 30 вместо 600/7).
        float light_len = cloud_thickness * 0.35;

        // Марш по слою: 2–5 выборок, накопление T и рассеянного света (skyRay ref).
        // Выборки распределены по h ∈ [0.06, 0.88] (где профиль слоя не обнулён)
        // и идут СВЕРХУ ВНИЗ: при 2–5 выборках это ставит светлые узкие вершины
        // перед широким тёмным основанием — облако читается объёмным, а не
        // плоской плитой (физический порядок снизу вверх требует 13+ выборок).
        float T = 1.0;
        vec3 acc = vec3(0.0);
        for (int i = 0; i < cloud_steps; i++)
        {
            float s = 0.88 - (0.82 * (float(i) + 0.5) / float(cloud_steps));
            float dist_c = t0 + ((t1 - t0) * s);
            vec3 pc = cam + (rd * dist_c);
            float h = (pc.y - cloud_base) / cloud_thickness;

            vec2 ds = co_cloud_sample(pc + cloud_shift, h, drift_big, drift_med, drift_shape, drift_detail, shape_oct, detail_oct);
            float dens = ds.x;
            if (dens > 0.01)
            {
                // Вклад шага: 1 - exp(-density * extinction * dt).
                float a = 1.0 - exp(-dens * CLOUD_EXTINCTION * dt);

                // Свет к солнцу: 1–3 шага вдоль sun_dir (сокращённый lightRay).
                // light_avg — средняя плотность на пути к солнцу; вместе с
                // собственной плотностью dens она задаёт оптическую толщину:
                // ядра темнеют, тонкие кромки и освещённые грани остаются яркими.
                float sun_od = 0.0;
                float sun_wsum = 0.0;
                for (int j = 0; j < light_steps; j++)
                {
                    float fj = float(j);
                    float wj = 1.0 - (0.3 * fj);
                    vec3 pl = pc + (sun_dir * (light_len * (fj + 0.5)));
                    float hl = (pl.y - cloud_base) / cloud_thickness;
                    vec2 dl = co_cloud_sample(pl + cloud_shift, hl, drift_big, drift_med, drift_shape, drift_detail, 1, 0);
                    sun_od += dl.x * wj;
                    sun_wsum += wj;
                }
                float light_avg = sun_od / sun_wsum;

                // Освещённость. В ref свет — это 7–20 шагов lightRay с Beer-Lambert;
                // здесь 1–3 шага, поэтому экспонента exp(-2.8*light_avg) подобрана
                // так, чтобы типичное облако (light_avg ≈ 0.45–0.7) оставалось
                // солнечным, а плотные ядра (≈ 0.8–0.95) уходили в сине-серую тень.
                // Высотный множитель 0.55..4.15: основание слоя (h ≤ 0.2) — в тени,
                // вершина (h ≥ 0.7) — на солнце (объём при 2–5 выборках).
                float hf = 0.55 + (3.6 * smoothstep(0.2, 0.7, h));
                float trans = exp(-1.1 * light_avg);   // пропускание тонкой кромки

                // Смесь тени (cloud_shadow) и солнца (cloud_light * sun_color * 1.15)
                // по s; forward-scatter фаза cphase добавляет серебристую кайму
                // к солнцу и экстра-яркость на просвет (замена многократного рассеяния).
                float raw_s = (exp(-2.8 * light_avg) * hf) + (cphase * 0.25 * trans);
                // Нижний порог 0.15: в линейном пространстве смесь тёплого солнца
                // и синей тени в середине даёт грязно-серый — тень держим синей.
                float s = smoothstep(0.15, 1.0, raw_s);
                vec3 lit = mix(cloud_shadow, cloud_light * sun_color * 1.15, s);
                lit += cloud_light * sun_color * (cphase * 0.20 * trans);

                // Аэрозольная дымка с расстоянием: дальние облака тают в горизонте
                // (ослаблена в 0.45 раза, чтобы облака не теряли контраст уже на 300 ед.).
                float fog = 1.0 - exp(-dist_c * fog_density * 0.45);
                lit = mix(lit, haze_col, fog);

                acc += T * a * lit;
                T *= 1.0 - a;
                if (T < 0.02)
                {
                    break;
                }
            }
        }
        col = (sky_col * T) + acc;
    }
    else
    {
        // ================= ОКЕАН =================
        float inv = 1.0 / max(-rd.y, 1e-4);
        float t_plane = cam.y * inv;                    // пересечение с плоскостью y = 0
        float sea_time = 1.0 + (t * 0.8);               // SEA_TIME: 1 + TIME*0.8 (ref)

        // Аналитическое пересечение с y = 0 + итерации смещения по высоте волны:
        // t = t_plane + h(xz) / |rd.y| (поверхность y = -h, h ≥ 0).
        // Последняя вычисленная точка и есть точка попадания; её же высота h_c
        // переиспользуется как центр для нормали (экономия одного mapWater).
        float t_hit = t_plane;
        float h_c = 0.0;
        for (int i = 0; i < trace_steps; i++)
        {
            vec2 xz_i = cam.xz + (rd.xz * t_hit);
            h_c = co_map_water(xz_i + seed2, sea_time, wave_oct);
            if (i < trace_steps - 1)
            {
                t_hit = t_plane + (h_c * inv);
            }
        }
        vec3 hit = cam + (rd * t_hit);
        float dist = t_hit;

        // Нормаль волн конечными разностями (порт getNormalWater):
        // N ∝ (h_c - h_x, eps, h_c - h_z); вдали рельеф приглушается, чтобы
        // не рябило на 640×480 без TAA.
        float h_x = co_map_water(hit.xz + vec2(SEA_NORMAL_EPS, 0.0) + seed2, sea_time, wave_oct);
        float h_z = co_map_water(hit.xz + vec2(0.0, SEA_NORMAL_EPS) + seed2, sea_time, wave_oct);
        float nfade = 1.0 / (1.0 + (dist * 0.007));
        vec3 n = normalize(vec3((h_c - h_x) * nfade, SEA_NORMAL_EPS, (h_c - h_z) * nfade));

        // Френель Шлика (F0 = 0.02) и отражённый луч (всегда вверх).
        float NoV = clamp(dot(n, -rd), 1e-4, 1.0);
        float fresnel = SEA_F0 + ((1.0 - SEA_F0) * pow(1.0 - NoV, 5.0));
        vec3 R = reflect(rd, n);
        R.y = abs(R.y) + 0.003;
        R = normalize(R);
        vec3 refl = co_sky_base(R, sun_dir) + co_sun_disc(R, sun_dir);

        // Нормированная высота волны (0 — ложбина, 1 — гребень) и тень облака.
        // Максимум mapWater ≈ 2*sea_height*(1+0.22+...) ≈ 2.5*sea_height, среднее
        // ≈ 1.17*sea_height, поэтому делим на 2.4*sea_height: crest ≈ 0.5 в
        // среднем, 0.85 на 90-м проценте, 1.0 — только на самых высоких гребнях.
        float crest = clamp(h_c / max(sea_height * 2.4, 1e-3), 0.0, 1.0);
        float shadow = co_cloud_shadow(hit, sun_dir, cloud_shift, drift_big, drift_med);

        // Толща воды: deep_color → sea_color по высоте волны, притенение облаком
        // (cloud shadow tint: mix(cloudShadow*SEA_BASE, ...) из ref).
        vec3 body = mix(deep_color, sea_color, crest) * (0.58 + (0.42 * shadow));

        // Подповерхностное рассеяние: 12*HG(mu,0.5)*0.6*... из ref — здесь
        // HG(mu_sss, 0.5) с усилением на гребнях и к солнцу (бирюзовый отлив).
        float mu_sss = dot(rd, sun_dir);
        float sss = co_hg_phase(mu_sss, 0.5) * SEA_SSS_GAIN * (0.12 + (0.88 * crest * crest));
        body += sea_color * vec3(0.75, 1.25, 1.05) * (sss * shadow);

        // Пена на самых высоких гребнях (опционально; один 2D-шум только при
        // crest > 0.86 — это верхние ~5% волн, поэтому пена редкая и не «заливает» море).
        if ((foam_amount > 0.001) && (crest > 0.86))
        {
            float fn = ds_noise1((hit.xz * 3.1) + seed2 + vec2(t * 1.1, -t * 0.7));
            float foam = smoothstep(0.86, 0.99, crest + ((fn - 0.5) * 0.14)) * foam_amount;
            vec3 foam_col = vec3(0.86, 0.93, 0.96) * (0.45 + (0.55 * shadow));
            body = mix(body, foam_col, foam);
        }

        // Солнечный блик: GGX (roughness 0.105) + Френель, притенён облаком.
        vec3 H = normalize(sun_dir - rd);
        float NoH = clamp(dot(n, H), 0.0, 1.0);
        float NoL = max(dot(n, sun_dir), 0.0);
        float D = co_ggx_ndf(NoH, SEA_GGX_ROUGH);
        float spec = (D * fresnel * shadow * smoothstep(0.0, 0.05, NoL)) / ((4.0 * NoV) + 0.15);

        vec3 water = mix(body, refl, fresnel) + (sun_color * (spec * 0.2));

        // Дымка: экспонента по дистанции + плавный уход в горизонт (fog = 1
        // при rd.y → 0), цвет — небо горизонта + HG-фаза тумана.
        float fog = 1.0 - exp(-dist * fog_density);
        fog = 1.0 - ((1.0 - fog) * smoothstep(0.0, 0.03, -rd.y));
        col = mix(water, haze_col, fog);
    }

    // Лёгкая виньетка (замена post-пасса): только углы, линейно до ACES.
    vec2 qv = UV - 0.5;
    float vig = 1.0 - (vignette * 0.5 * smoothstep(0.15, 0.75, 2.0 * dot(qv, qv)));
    col *= vig;

    // ACES (ds_aces) + гамма 1/2.2 + экспозиция (ref: exposure 0.06 в post-пассе;
    // здесь сцена сразу в линейных единицах, поэтому экспозиция по умолчанию 1.0).
    COLOR = vec4(ds_tonemap(col * exposure), 1.0);
}
