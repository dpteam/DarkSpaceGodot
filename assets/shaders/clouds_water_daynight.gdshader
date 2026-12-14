shader_type canvas_item;
render_mode blend_mix;

#include "res://assets/shaders/lib/common.gdshaderinc"

// ============================================================================
// Dark Space — процедурный полноэкранный цикл «день/ночь» над планетой-океаном:
// небо + объёмные облака + водная поверхность (чистый океан + облачный слой).
//
// ИСТОЧНИК (референс владельца проекта, использование разрешено):
//   docs/ref-daynight-atmosphere.glsl.txt — части CLOUDS, WATER, SUN/MOON и
//   POST. Для контекста сверялся docs/ref-water.glsl.txt (Fresnel + отражение
//   неба + диск солнца, гамма). Общие шумы/хэши/ACES — из common.gdshaderinc.
//
// ЧТО ПОРТИРОВАНО:
//   - геометрия референса: PLANET_RADIUS = 6371000, центр (0,-R,0), камера
//     ro = (0, CAM_HEIGHT = 1800, 0), луч rd = normalize(vec3(sp, CAM_Z = 1.4)),
//     WATER_HEIGHT = 100, CLOUD_PLANE_BOT = 3000, CLOUD_PLANE_TOP = 5000.
//     Камера под облачным слоем (1800 < 3000), поэтому лучи вверх входят в
//     облачную оболочку снизу, а вниз — попадают в сферу воды R+WATER_HEIGHT;
//   - CloudShape(x,y,params): anvil = 1-sq(|y-.5|*2);
//     saturate(x - anvil*params.x*params.y - y^(1/(1-params.y)));
//     профиль по умолчанию — кучевые (.4,.6), юнифором cloud_shape_params
//     можно задать кучево-дождевые (.7,.98);
//   - Cloud(p): y = (height-bot)/(top-bot); n = Noise(p.xz/1000 + снос);
//     d = CloudShape(n-1+COVERAGE*2, y); d = remap01(d,(1-n2)*.3,1);
//     d = remap01(d,(1-n3)*.1,1); d *= smoothstep(0,.75,y); плотность = sq(d);
//     n2 и n3 — детальные шумы ×8 и ×40 в ref; здесь ×~7 и ×~23 от более
//     крупной базовой ячейки (2.8 км), чтобы мелкая деталь не мерцала без TAA;
//   - марш по сферической оболочке облаков: 64 шага с ростом 1.05 в ref →
//     пресеты quality 12/20/32 шага, тот же рост 1.05 (шаги растут
//     геометрически и точно покрывают [t_in, t_out]); T < 0.02 — ранний выход;
//   - освещение Lum: 2 шага к светилу + 2 шага вверх (ambient occlusion);
//     одиночное рассеяние PhaseM(costh, g=.85)*exp(-le) + дешёвое
//     многократное PhaseR(costh)*exp(-le*.05), высотный градиент; ночью
//     роль светила играет луна (PhaseM с g=.70, свой цвет и шаги к луне);
//   - PhaseR(costh) = (1+sq(costh))*.06, PhaseM(costh,g) с g = min(g,.9381),
//     k = 1.55g-0.55g^3, a = 1-k^2, b = 12.57*sq(1-k*costh);
//   - GetSunDisc: A = cos(.00436*SUN_DISC_SIZE), disc = sqrt(smoothstep(A,1,dot));
//   - вода: сфера R+WATER_HEIGHT, нормаль волн из fbm с производными,
//     Fresnel 0.05 + 0.95*(1-dot)^5 (в ref pow(...,2)*.95+.05; взят
//     классический Шлик ^5), отражение = небо + диск солнца/луны + звёзды,
//     толща воды deep/shallow с освещением день/закат/ночь, блик-дорожка;
//   - пост: экспозиция, ACES (ds_aces), гамма 1/2, треугольный дизеринг.
//
// ЧТО УПРОЩЕНО / НЕ ПОРТИРОВАНО:
//   - все текстуры iChannel* (шум, Noised с производными) заменены
//     процедурными value-шумом ds_noise1 и noised2 (с производными);
//   - полный fast_atmosphere (реймарч плотности Рэлея/Ми/озона) — заменён
//     аналитическим градиентом неба (день/закат/ночь + Ми-ореол);
//   - тяжёлое временное накопление (TAA) и автоэкспозиция — удалены (без TAA
//     шейдер детерминирован по кадру); экспозиция — юниформ;
//   - 4 световых шага ref сокращены до 2 к светилу + 2 вверх, для них
//     считается облегчённая плотность (без n3 и без 2-й октавы);
//   - террейн/суша не портированы (нет текстур рельефа и реймарча 12 окт.):
//     сцена — чистый океан + облачный слой. Пробная маска суши по шуму давала
//     артефакты на горизонте (щели/«доски» у близких лучей), поэтому удалена;
//   - фаза луны (dot(sun,-moon) в ref) не считается: луна закреплена в кадре
//     юниформом moon_dir со своей яркостью moon_brightness (иначе при
//     авто-орбите солнца впереди луна почти всегда оказывалась бы «новой»);
//   - отражение облаков в воде не считается (потребовало бы второго марша) —
//     вода отражает небо, светила и звёзды;
//   - iMouse не нужен: солнце движется по авто-орбите, камера фиксирована.
//
// АВТО-СОЛНЦЕ: phase = (TIME + time_offset)*speed*sun_orbit_speed +
//   sun_phase_offset (по умолчанию 0.08 рад/с и π/2 → полный цикл ≈ 78.5 с,
//   t = 0 — полдень). sun_dir = normalize(cos(phase)*.42, sin(phase)*.30, 1):
//   закат (солнце слева у горизонта) — ~18.4 с (фаза π-0.1), полночь — ~39.3 с
//   (3π/2), рассвет (солнце справа) — ~60.2 с (2π+0.1). Для детерминированных
//   кадров задавайте time_offset и speed=1 (или speed=0 — полная заморозка
//   волн и облаков).
//
// ПРОИЗВОДИТЕЛЬНОСТЬ (Compatibility/ANGLE, RDP):
//   Число обращений к value-шуму на пиксель при quality = 2:
//     - небо выше облаков: 0–2 (облачный марш выходит сразу или отсеивает шаг
//       по базовой форме за 1–2 шума);
//     - вода: 3 окт. wave_fbm = 3 noised2 (по 4 хэша) + отражение неба
//       (аналитика); ночью + звёзды (2 слоя хэшей);
//     - пиксель с облаком: до 20 шагов × (n: 1–2 шума + n2: 1 + n3: 1),
//       реально меньше за счёт отсева d <= 0 после основной формы (1–2 шума)
//       и раннего выхода по T < 0.02; свет считается только для шагов с
//       плотностью > 0.003 (4 облегчённые выборки × 1–2 шума).
//     Порядок величины — 30–60 шумов на облачный пиксель, 3–6 на воду/ясное
//     небо. quality 1 (12 шагов, 2 окт. волн) — для слабых GPU/RDP;
//     quality 3 (32 шага) — для скриншотов/мощных GPU.
//   Замер (RTX 2060, ANGLE D3D11, кадр 640×480, 1800 кадров без vsync):
//     ~2.3 мс/кадр без облаков, ~3.0 (q1), ~3.6 (q2), ~4.7 (q3) мс/кадр —
//     облачный марш добавляет ~0.7 / 1.4 / 2.4 мс. На слабом GPU/RDP
//     (программный растеризатор) стоимость в разы выше.
//   Дополнительно: без TAA на 640×480 возможны мерцание мелких деталей n3 и
//   звёзд; для RDP рекомендуется рендер в SubViewport 320×240 с апскейлом
//   (в 4 раза меньше пикселей) и quality = 1..2.
//   Цвета юнифоров линейные (без source_color): тонмаппинг и гамма — в шейдере.
//
// ПОДКЛЮЧЕНИЕ: ColorRect на весь экран (CanvasLayer) или SubViewport;
//   material = ShaderMaterial с этим шейдером. Размер ColorRect/вьюпорта
//   продублируйте в uniform resolution (по умолчанию 640×480).
// ============================================================================

// --- Экран, время, качество ---
uniform vec2 resolution = vec2(640.0, 480.0);             // размер вьюпорта, px (аспект луча)
uniform int quality : hint_range(1, 3) = 2;               // 1: 12 шагов облаков, 2: 20 (база), 3: 32
uniform float speed : hint_range(0.0, 4.0) = 1.0;         // общий множитель времени (0 — статичный кадр)
uniform float time_offset = 0.0;                          // сдвиг времени, с (детерминированные кадры)
uniform float sun_orbit_speed : hint_range(0.0, 1.0) = 0.08; // скорость орбиты солнца, рад/с (цикл ≈ 78.5 с)
uniform float sun_phase_offset = 1.5707963;               // начальная фаза солнца (π/2 — полдень при t = 0)
uniform float seed = 0.0;                                 // вариация: сдвиг поля облаков (старт не в узле сетки шума)

// --- Небо, светила, вывод ---
uniform float exposure : hint_range(0.2, 5.0) = 1.0;      // экспозиция до ACES
uniform float sun_glow : hint_range(0.0, 3.0) = 1.0;      // сила Ми-ореола и гало солнца
uniform float sun_disc_size : hint_range(0.5, 4.0) = 1.8; // размер диска солнца (в ref 1.0; 1.8 читаемее на 640×480)
uniform vec3 moon_dir = vec3(0.22, 0.26, 1.0);            // направление на луну (нормируется в шейдере; видна в кадре справа вверху)
uniform float moon_brightness : hint_range(0.0, 3.0) = 1.0; // яркость луны, её ореола и лунного света
uniform float star_brightness : hint_range(0.0, 3.0) = 1.0; // яркость звёзд (ночью)
uniform float dither : hint_range(0.0, 2.0) = 1.0;        // сила дизеринга (в долях 1/255)

// --- Облака ---
uniform float cloud_coverage : hint_range(0.0, 1.0) = 0.50; // покрытие неба (0 — ясно, 1 — сплошной покров)
uniform float cloud_density : hint_range(0.1, 3.0) = 1.0;   // плотность/непрозрачность облаков
uniform vec2 cloud_shape_params = vec2(0.4, 0.6);           // CloudShape: кучевые (.4,.6); ливневые (.7,.98)
uniform float cloud_speed : hint_range(0.0, 4.0) = 1.0;     // множитель скорости ветра

// --- Вода ---
uniform float wave_strength : hint_range(0.0, 0.5) = 0.10;  // сила возмущения нормали волнами
uniform float wave_speed : hint_range(0.0, 4.0) = 1.0;      // скорость бега волн
uniform vec3 water_deep = vec3(0.008, 0.045, 0.085);        // глубокий цвет воды (линейный)
uniform vec3 water_shallow = vec3(0.02, 0.16, 0.20);        // приповерхностный/подповерхностный цвет (линейный)
uniform float haze : hint_range(0.0, 4.0) = 1.0;            // множитель плотности дымки горизонта

// --- Константы геометрии и модели (из референса) ---
const float PLANET_RADIUS = 6371000.0;                   // PLANET_RADIUS референса
const float CAM_HEIGHT = 1800.0;                         // CAM_HEIGHT: камера над уровнем океана, м
const float CAM_Z = 1.4;                                 // CAM_Z: фокусное расстояние луча
const float WATER_HEIGHT = 100.0;                        // WATER_HEIGHT: сфера воды R + 100
const float CLOUD_PLANE_BOT = 3000.0;                    // CLOUD_PLANE_BOT: низ облачного слоя, м
const float CLOUD_PLANE_TOP = 5000.0;                    // CLOUD_PLANE_TOP: верх облачного слоя, м
const float CLOUD_LAYER = CLOUD_PLANE_TOP - CLOUD_PLANE_BOT; // толщина слоя, м
const vec3 PLANET_CENTER = vec3(0.0, -PLANET_RADIUS, 0.0);   // PLANET_CENTER референса
const float SUN_DISC_ANGLE = 0.00436;                    // угловой радиус диска солнца (ref GetSunDisc)
const float SUN_DISC_GAIN = 26.0;                        // HDR-яркость диска солнца до ACES
const float SUN_LIGHT_GAIN = 1.2;                        // яркость прямого солнца для облаков и воды
const float CLOUD_ABSORPTION = 3.0;                      // коэффициент ослабления, 1/км при cloud_density = 1
const float CLOUD_NOISE_SCALE = 0.36;                    // частота основной погоды, 1/км (ячейка ≈ 2.8 км)
const float CLOUD_NOISE_CONTRAST = 2.2;                  // растяжка контраста value-шума (0.5 — центр)
const vec2 CLOUD_WIND = vec2(0.018, 0.006);              // снос основного слоя, км/с
const float HAZE_K = 1.15e-5;                            // плотность дымки горизонта, 1/м
const float WAVE_FREQ = 0.0105;                          // базовая частота волн, 1/м (ячейка ≈ 95 м)

// ---------------------------------------------------------------------------
// Мелкие математические помощники.
// ---------------------------------------------------------------------------
float sqf(float x)
{
    return x * x;
}

float satf(float x)
{
    return clamp(x, 0.0, 1.0);
}

// remap01(d, lo, 1) из ref: перенормировка [lo, 1] → [0, 1] с насыщением.
float remap01(float x, float lo, float hi)
{
    return satf((x - lo) / max(hi - lo, 1e-4));
}

// ---------------------------------------------------------------------------
// Фазовые функции референса (docs/ref-daynight-atmosphere.glsl.txt).
// ---------------------------------------------------------------------------
float phase_r(float costh)
{
    return (1.0 + (costh * costh)) * 0.06;
}

// Фаза Ми: g ограничен 0.9381 (устойчивость знаменателя), k = 1.55g - 0.55g³.
float phase_m(float costh, float g)
{
    g = min(g, 0.9381);
    float k = (1.55 * g) - (0.55 * g * g * g);
    float a = 1.0 - (k * k);
    float b = (12.57 * sqf(1.0 - (k * costh))) + 1e-4;
    return a / b;
}

// ---------------------------------------------------------------------------
// Веса времени суток по высоте солнца sun_h = sun_dir.y.
// day — солнце высоко; night — солнце заметно ниже горизонта; dusk — между
// ними (золотой час / сумерки). Сумма весов равна 1.
// ---------------------------------------------------------------------------
float sun_day_w(float sun_h)
{
    return smoothstep(0.03, 0.16, sun_h);
}

float sun_night_w(float sun_h)
{
    return 1.0 - smoothstep(-0.20, -0.03, sun_h);
}

// Прямой солнечный свет для облаков и воды: белый днём, оранжевый у
// горизонта, гаснет ниже -0.14.
vec3 sun_direct_color(float sun_h)
{
    float day = smoothstep(-0.02, 0.26, sun_h);
    float above = smoothstep(-0.14, 0.0, sun_h);
    // Низкое солнце: у самого горизонта глубокий оранжевый, чуть выше — золотистый
    // (иначе на «золотом часе» розовят и облака, и вся сцена).
    vec3 warm = mix(vec3(1.30, 0.46, 0.14), vec3(1.10, 0.92, 0.72), smoothstep(0.0, 0.10, sun_h));
    vec3 white = vec3(1.05, 1.00, 0.94);
    return mix(warm, white, day) * (above * SUN_LIGHT_GAIN);
}

// Фон неба для затенённых частей (день — голубой, сумерки — лиловый, ночь —
// тёмно-синий + слабая подсветка луной).
vec3 sky_ambient(float sun_h)
{
    float day = sun_day_w(sun_h);
    float night = sun_night_w(sun_h);
    float dusk = satf(1.0 - day - night);
    vec3 a = (day * vec3(0.20, 0.32, 0.55))
        + (dusk * vec3(0.12, 0.090, 0.160))
        + (night * vec3(0.010, 0.018, 0.042));
    return a + (vec3(0.62, 0.72, 0.95) * (moon_brightness * 0.04 * night));
}

// ---------------------------------------------------------------------------
// Звёздное поле: две сетки ячеек по сферическим координатам направления.
// Только хэши (дёшево), вызывается лишь при заметной ночи.
// ---------------------------------------------------------------------------
vec3 stars(vec3 rd)
{
    vec3 acc = vec3(0.0);
    float lon = atan(rd.x, rd.z);
    float lat = asin(clamp(rd.y, -1.0, 1.0));
    for (int l = 0; l < 2; l++)
    {
        float fl = float(l);
        float sc = (l == 0) ? 56.0 : 109.0;
        vec2 g = vec2(lon, lat) * sc;
        vec2 id = floor(g);
        vec2 f = fract(g) - 0.5;
        float rnd = ds_hash12(id + vec2(13.1 + (fl * 7.7), 3.7));
        float presence = step(0.88, rnd);
        vec2 off = (vec2(ds_hash12(id + 1.7 + fl), ds_hash12(id + 5.3 + fl)) - 0.5) * 0.6;
        float d = length(f - off);
        float mag = 0.25 + (0.75 * ds_hash12(id + 9.1 + fl));
        float star = smoothstep(0.09, 0.0, d) * presence * mag;
        vec3 tint = mix(vec3(0.75, 0.85, 1.0), vec3(1.0, 0.90, 0.75), ds_hash12(id + 21.3));
        acc += tint * star;
    }
    return acc * 2.0;
}

// ---------------------------------------------------------------------------
// Аналитическое небо: градиент зенит → горизонт с весами день/закат/ночь,
// тёплый закатный сектор у горизонта со стороны солнца, Ми-ореол, диск
// солнца (GetSunDisc), ночью — луна с ореолом и звёзды.
// Используется и для прямых лучей, и для отражений в воде (rd = R, R.y ≥ 0).
// discs = 1 — полное небо (диск солнца, луна, звёзды); discs = 0 — только фон
// и ореолы (цвет дымки горизонта: без диска солнца, иначе дымка даёт яркую
// вертикальную полосу в азимуте светила).
// ---------------------------------------------------------------------------
vec3 sky_color(vec3 rd, vec3 sun_dir, float discs)
{
    float sun_h = sun_dir.y;
    float w_day = sun_day_w(sun_h);
    float w_night = sun_night_w(sun_h);
    float w_dusk = satf(1.0 - w_day - w_night);

    float up = max(rd.y, 0.0);
    float grad = pow(1.0 - up, 8.0); // 1 у горизонта, 0 в зените (узкая светлая полоса)

    // Палитра подобрана под пост ACES + гамма 1/2 (линейные значения до тонмаппинга).
    vec3 zen = (w_day * vec3(0.030, 0.090, 0.360))
        + (w_dusk * vec3(0.028, 0.040, 0.130))
        + (w_night * vec3(0.0010, 0.0020, 0.0090));

    vec2 rh = normalize(rd.xz + vec2(1e-5, 0.0));
    vec2 sh = normalize(sun_dir.xz + vec2(1e-5, 0.0));
    float az = max(dot(rh, sh), 0.0);
    vec3 hor_day = vec3(0.20, 0.42, 0.90);
    vec3 hor_dusk = vec3(0.075, 0.075, 0.165); // сумерки в стороне от солнца (тёмный сине-лиловый)
    vec3 hor_night = vec3(0.004, 0.009, 0.030);
    vec3 hor = (w_day * hor_day) + (w_dusk * hor_dusk) + (w_night * hor_night);
    // Тёплый закатный сектор у горизонта со стороны солнца: подмешивание (не
    // сложение: синий + оранжевый дают грязный розово-серый), узкий азимутальный
    // лепесток pow(az, 10) и «золотость» по высоте солнца (warm_w): низкое
    // солнце греет горизонт у себя, к полудню тепло исчезает, ночью — тоже.
    float lit = 1.0 - w_night;
    float warm_w = (1.0 - smoothstep(0.02, 0.24, sun_h)) * lit;
    float warm = satf(warm_w * pow(az, 10.0) * 1.5);
    hor = mix(hor, vec3(1.70, 0.42, 0.085), warm);
    // Чуть тёплого в сумерки по всему горизонту (послесвечение).
    hor += vec3(0.20, 0.07, 0.03) * w_dusk;

    vec3 col = mix(zen, hor, grad);

    // Ми-ореол + мягкое гало вокруг солнца (день — бело-жёлтое, закат — оранжевое).
    float mu = max(dot(rd, sun_dir), 0.0);
    vec3 glow_col = mix(vec3(0.80, 0.75, 0.64), vec3(1.10, 0.38, 0.08), warm_w) * lit;
    // g = 0.86: узкий венец у диска; pow(mu, 380) — компактное гало (≈3°), без засветки всего неба.
    float pm = phase_m(mu, 0.86);
    col += glow_col * (((pm * 0.035) + (pow(mu, 380.0) * 0.5) + (pow(mu, 24.0) * 0.015)) * sun_glow);

    // Диск солнца (GetSunDisc референса): гаснет вместе с lit за горизонтом.
    float sun_cos = cos(SUN_DISC_ANGLE * sun_disc_size);
    float disc = sqrt(smoothstep(sun_cos, 1.0, dot(rd, sun_dir)));
    vec3 disc_col = mix(vec3(1.0, 0.96, 0.88), vec3(1.0, 0.52, 0.20), warm_w) * lit;
    col += disc_col * (disc * SUN_DISC_GAIN * discs);

    // Ночь: звёзды и луна (диск + ореол). Звёзды гаснут у горизонта и за диском луны.
    if (w_night > 0.002)
    {
        vec3 mdir = normalize(moon_dir);
        float mdot = dot(rd, mdir);
        float mmu = max(mdot, 0.0);
        float moon_cos = cos(0.0125); // угловой радиус ≈ 0.72°
        float mdisc = smoothstep(moon_cos, moon_cos + 0.00018, mdot);
        vec3 mcol = vec3(0.62, 0.72, 0.95) * moon_brightness;
        col += mcol * (((mdisc * 2.4 * discs) + (pow(mmu, 260.0) * 0.40) + (pow(mmu, 18.0) * 0.07)) * w_night);
        col += stars(rd) * (star_brightness * discs * w_night * smoothstep(-0.01, 0.10, rd.y) * (1.0 - (0.8 * mdisc)));
    }
    return col;
}

// ---------------------------------------------------------------------------
// ОБЛАКА
// ---------------------------------------------------------------------------

// CloudShape(x, y, params) из референса.
// x — «погода» (n - 1 + coverage*2), y — нормированная высота слоя 0..1,
// params.x/y — форма: кучевые (0.4, 0.6), кучево-дождевые (0.7, 0.98).
float cloud_shape(float x, float y, vec2 params)
{
    params.x *= params.y;
    params.y = 1.0 / (1.0 - params.y);
    float anvil = 1.0 - sqf(abs(y - 0.5) * 2.0);
    return satf(x - (anvil * params.x) - pow(y, params.y));
}

// Основной fbm погоды (0..1): 1 или 2 октавы value-шума.
// При oct = 1 вторая октава заменяется её средним (0.5 * 0.38 = 0.19),
// чтобы шкала плотности совпадала с полной — так свет считается дешевле.
float cloud_noise_fbm(vec2 q, int oct)
{
    float n = ds_noise1(q) * 0.62;
    if (oct > 1)
    {
        n += ds_noise1((q * 2.13) + vec2(7.1, 3.7)) * 0.38;
    }
    else
    {
        n += 0.19;
    }
    return n;
}

// Плотность облака в точке p (мировые метры), y — высота слоя 0..1.
// lod = 0: полная выборка (погода 2 окт. + детали n2 ×~7 и n3 ×~23);
// lod = 1: облегчённая (погода 1 окт. + n2, без n3) — для световых шагов.
// Возвращает 0..cloud_density.
float cloud_field(vec3 p, float y, int lod)
{
    if ((y <= 0.0) || (y >= 1.0))
    {
        return 0.0;
    }
    float env = smoothstep(0.0, 0.75, y);
    if (env <= 0.0)
    {
        return 0.0;
    }

    float ct = (TIME + time_offset) * speed * cloud_speed;
    vec2 pk = p.xz * 0.001; // километры, как p.xz/1000 в ref
    vec2 seed_v = vec2(fract((seed * 0.371) + 0.11), fract((seed * 0.613) + 0.47)) * 40.0;
    // Сдвиг начала координат, чтобы t = 0 не попадало в узел сетки шума.
    vec2 origin = vec2(11.3, 4.7);

    // --- Основная форма: CloudShape(n - 1 + coverage*2, y) ---
    vec2 q = (pk * CLOUD_NOISE_SCALE) + (ct * CLOUD_WIND) + seed_v + origin;
    float n = cloud_noise_fbm(q, (lod == 0) ? 2 : 1);
    n = satf(((n - 0.5) * CLOUD_NOISE_CONTRAST) + 0.5);
    float x = n - 1.0 + (cloud_coverage * 2.0);
    float d = cloud_shape(x, y, cloud_shape_params);
    if (d <= 0.0)
    {
        return 0.0; // вне базовой формы детали не считаем (экономия шумов)
    }

    // --- Детализация краёв: n2 (×~7) и n3 (×~23), как remap01 в ref ---
    // Контраст детальных шумов растянут (иначе value-шум даёт слишком мягкие края).
    float n2 = ds_noise1((pk * 2.45) + (ct * vec2(0.022, 0.008)) + (seed_v.yx * 1.7) + vec2(31.7, 12.3));
    n2 = satf(((n2 - 0.5) * 1.7) + 0.5);
    d = remap01(d, (1.0 - n2) * 0.3, 1.0);
    if (d <= 0.0)
    {
        return 0.0;
    }
    if (lod == 0)
    {
        float n3 = ds_noise1((pk * 8.4) + (ct * vec2(0.027, 0.010)) + vec2(5.1, 27.9));
        n3 = satf(((n3 - 0.5) * 1.6) + 0.5);
        d = remap01(d, (1.0 - n3) * 0.1, 1.0);
    }
    else
    {
        d = remap01(d, 0.05, 1.0); // среднее (1 - n3) * 0.1
    }

    d *= env; // d *= smoothstep(0, .75, y)
    return d * d * cloud_density; // sq(d)
}

// Освещение облака в точке p (y — высота слоя, dens — уже посчитанная плотность).
// 2 шага к светилу (солнцу днём, луне ночью) + 2 шага вверх (ambient occlusion).
// Одиночное рассеяние PhaseM(mu, .85)*exp(-le), многократное PhaseR(mu)*exp(-le*.05).
vec3 cloud_lighting(vec3 p, float y, float dens, vec3 rd, vec3 sun_dir)
{
    float sun_h = sun_dir.y;
    float night_w = sun_night_w(sun_h);
    // Ночью роль светила берёт луна (солнце ниже -0.14 не светит).
    bool use_sun = sun_h > -0.14;
    vec3 light_dir = use_sun ? sun_dir : normalize(moon_dir);
    vec3 light_col = use_sun
        ? sun_direct_color(sun_h)
        : (vec3(0.62, 0.72, 0.95) * (moon_brightness * 0.22 * night_w));
    vec3 amb_col = sky_ambient(sun_h);
    float mu = dot(rd, light_dir);
    float ph_m = phase_m(mu, use_sun ? 0.85 : 0.70);
    float ph_r = phase_r(mu);
    float inv_layer = 1.0 / CLOUD_LAYER;

    // --- 2 шага к светилу ---
    float od_sun = 0.0;
    float ly = light_dir.y;
    if (ly > -0.14)
    {
        float f1 = cloud_field(p + (light_dir * 300.0), y + (ly * 300.0 * inv_layer), 1);
        float f2 = cloud_field(p + (light_dir * 800.0), y + (ly * 800.0 * inv_layer), 1);
        od_sun = ((f1 * 0.30) + (f2 * 0.55) + (dens * 0.15)) * CLOUD_ABSORPTION;
    }

    // --- 2 шага вверх (сколько облака над точкой) ---
    float f3 = cloud_field(p + vec3(0.0, 180.0, 0.0), y + (180.0 * inv_layer), 1);
    float f4 = cloud_field(p + vec3(0.0, 460.0, 0.0), y + (460.0 * inv_layer), 1);
    float od_up = ((f3 * 0.22) + (f4 * 0.45)) * CLOUD_ABSORPTION;

    // Пик PhaseM у самого солнца ограничен, иначе тонкие края у диска выгорают в белое.
    float single = min(ph_m * exp(-od_sun), 0.45);
    float multi = ph_r * exp(-od_sun * 0.05) * 9.0;
    float hgrad = 0.25 + (0.75 * smoothstep(0.10, 0.85, y)); // вершины светлее основания
    vec3 direct = light_col * ((single + multi) * hgrad);

    float amb = exp(-od_up) * (0.10 + (0.90 * smoothstep(0.0, 0.70, y)));
    return direct + (amb_col * (amb * 0.75));
}

// Марш по сферической оболочке облаков [R+BOT, R+TOP] от камеры внутри неё.
// Вызывается только для лучей, не попавших в воду. Возвращает
// vec4(рассеянный свет rgb, пропускание T).
vec4 cloud_layer(vec3 ro, vec3 rd, float r0, int steps, vec3 sun_dir, vec3 haze_col)
{
    float r_bot = PLANET_RADIUS + CLOUD_PLANE_BOT;
    float r_top = PLANET_RADIUS + CLOUD_PLANE_TOP;
    float b = r0 * rd.y;
    float b2 = b * b;
    // Устойчивая форма: r² - r0²(1 - dy²) = (r - r0)(r + r0) + (r0·dy)².
    float t_in = -b + sqrt(max(((r_bot - r0) * (r_bot + r0)) + b2, 0.0));
    float t_out = -b + sqrt(max(((r_top - r0) * (r_top + r0)) + b2, 0.0));
    if (t_out <= t_in)
    {
        return vec4(0.0, 0.0, 0.0, 1.0);
    }

    // Геометрическая прогрессия шагов (ss *= 1.05 в ref): dt_i = dt0 * 1.05^i.
    float span = t_out - t_in;
    float g = 1.05;
    float gn = pow(g, float(steps));
    float dt = span * (g - 1.0) / (gn - 1.0);
    float t = t_in;

    vec3 acc = vec3(0.0);
    float T = 1.0;
    for (int i = 0; i < steps; i++)
    {
        float ts = t + (dt * 0.5);
        vec3 p = ro + (rd * ts);
        float alt = length(p - PLANET_CENTER) - PLANET_RADIUS;
        float y = (alt - CLOUD_PLANE_BOT) / CLOUD_LAYER;
        float dens = cloud_field(p, y, 0);
        if (dens > 0.003)
        {
            float a = 1.0 - exp(-dens * CLOUD_ABSORPTION * dt * 0.001);
            if (a > 0.001)
            {
                vec3 lit = cloud_lighting(p, y, dens, rd, sun_dir);
                // Дальние облака тают в дымке горизонта.
                float fog = 1.0 - exp(-ts * HAZE_K * haze);
                lit = mix(lit, haze_col, fog);
                acc += (T * a) * lit;
                T *= 1.0 - a;
                if (T < 0.02)
                {
                    break;
                }
            }
        }
        t += dt;
        dt *= g;
    }
    return vec4(acc, T);
}

// ---------------------------------------------------------------------------
// ВОДА
// ---------------------------------------------------------------------------

// Value-шум с аналитическими производными: x — значение 0..1, yz — (dv/dx, dv/dy).
// Замена текстуры Noised референса (там нормаль волн бралась из fbm с производными).
vec3 noised2(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - (2.0 * f));
    vec2 du = 6.0 * f * (1.0 - f);
    float a = ds_hash12(i);
    float b = ds_hash12(i + vec2(1.0, 0.0));
    float c = ds_hash12(i + vec2(0.0, 1.0));
    float d = ds_hash12(i + vec2(1.0, 1.0));
    float k1 = b - a;
    float k2 = c - a;
    float k4 = a - b - c + d;
    float v = a + (k1 * u.x) + (k2 * u.y) + (k4 * u.x * u.y);
    vec2 g = du * vec2(k1 + (k4 * u.y), k2 + (k4 * u.x));
    return vec3(v, g);
}

// Волновой fbm 2–3 октавы с производной: x — высота 0..1, yz — суммарный наклон
// (d/dqx, d/dqz) в единицах базовой октавы. Октавы разнесены по масштабу и
// анизотропии, бегут в разных направлениях (имитация ветрового волнения).
// dist — дистанция до точки (м): мелкие октавы гаснут вдали (антиалиасинг без TAA).
vec3 wave_fbm(vec2 p, float t, int oct, float dist)
{
    float ct = t * wave_speed;
    vec2 q = p * WAVE_FREQ; // ячейка ≈ 95 м
    vec3 n1 = noised2(q + (ct * vec2(0.026, 0.010)));
    vec3 acc = vec3(n1.x, n1.yz);
    if (oct > 1)
    {
        vec2 s2 = vec2(1.93, 1.61);
        float w2 = 0.42 / (1.0 + (dist * (1.0 / 14000.0)));
        vec3 n2 = noised2((q * s2) + (ct * vec2(-0.040, 0.028)) + vec2(13.7, 4.1));
        acc += vec3(n2.x, n2.yz * s2) * w2;
    }
    if (oct > 2)
    {
        vec2 s3 = vec2(3.3, 3.9);
        float w3 = 0.20 / (1.0 + (dist * (1.0 / 4500.0)));
        vec3 n3 = noised2((q * s3) + (ct * vec2(0.062, -0.050)) + vec2(2.3, 19.4));
        acc += vec3(n3.x, n3.yz * s3) * w3;
    }
    return acc;
}

// Затенение воды: сфера R+WATER_HEIGHT, волновая нормаль, Fresnel Шлика,
// отражение неба (с солнцем/луной/звёздами), толща воды и блик-дорожка, дымка.
vec3 shade_water(vec3 ro, vec3 rd, float t, vec3 sun_dir, vec3 haze_col)
{
    vec3 p = ro + (rd * t);
    vec3 up = normalize(p - PLANET_CENTER); // нормаль сферы воды
    float ct = (TIME + time_offset) * speed;

    // Нормаль волн: градиент fbm с производными; вдали волны гаснут (антиалиасинг без TAA).
    int oct = (quality <= 1) ? 2 : 3;
    float dist_fade = 1.0 / (1.0 + (t * (1.0 / 9000.0)));
    vec3 w = wave_fbm(p.xz, ct, oct, t);
    vec3 tan_x = normalize(cross(up, vec3(0.0, 0.0, 1.0))); // ≈ +X
    vec3 tan_z = cross(tan_x, up);                          // ≈ +Z
    vec3 n = normalize(up - ((tan_x * w.y + tan_z * w.z) * (wave_strength * dist_fade)));

    // Френель Шлика: F0 = 0.05, степень 5.
    float nov = max(dot(n, -rd), 0.0);
    float g = 1.0 - nov;
    float g2 = g * g;
    float fres = 0.05 + (0.95 * g2 * g2 * g);

    // Отражённый луч всегда уходит выше сферы (в ref: R.y = abs(R.y)).
    vec3 R = reflect(rd, n);
    float rh = dot(R, up);
    if (rh < 0.004)
    {
        R += up * (0.004 - rh);
    }
    R = normalize(R);
    vec3 refl = sky_color(R, sun_dir, 1.0);

    // Толща воды: deep → shallow по «гребню» шума, освещение днём/закатом/ночью.
    float sun_h = sun_dir.y;
    vec3 sun_col = sun_direct_color(sun_h);
    vec3 amb = sky_ambient(sun_h);
    vec3 lit = (amb * 0.9) + (sun_col * (0.25 + (0.35 * max(sun_h, 0.0))));
    float crest = satf((w.x - 0.25) * 2.0);
    vec3 body = mix(water_deep, water_shallow, 0.25 + (0.45 * crest)) * lit;

    // Подповерхностное рассеяние на просвет к солнцу (бирюзовый/закатный отлив на гребнях).
    float sss = pow(max((dot(rd, sun_dir) * 0.5) + 0.5, 0.0), 4.0);
    body += water_shallow * sun_col * (sss * (0.25 + (0.5 * crest)) * 0.6);

    // Широкий блик-дорожка (узкий диск солнца/луны приходит из sky_color(R)).
    float rsun = max(dot(R, sun_dir), 0.0);
    float rs2 = rsun * rsun;
    float rs4 = rs2 * rs2;
    vec3 glint = sun_col * ((pow(rsun, 64.0) * 0.9) + (pow(rsun, 600.0) * 1.6) + (rs4 * rs4 * 0.05));
    vec3 mdir = normalize(moon_dir);
    float rmon = max(dot(R, mdir), 0.0);
    glint += vec3(0.62, 0.72, 0.95) * (moon_brightness * sun_night_w(sun_h)
        * ((pow(rmon, 90.0) * 0.5) + (pow(rmon, 500.0) * 1.2)));

    vec3 col = mix(body, refl, fres) + (glint * fres);

    // Дымка горизонта: вода вдали растворяется в цвете неба у горизонта.
    float fog = 1.0 - exp(-t * HAZE_K * haze);
    return mix(col, haze_col, fog);
}

// ---------------------------------------------------------------------------
// Основной проход
// ---------------------------------------------------------------------------
void fragment()
{
    vec2 res = max(resolution, vec2(1.0));
    float aspect = res.x / res.y;
    float t = (TIME + time_offset) * speed;

    // Луч камеры: UV (0,0) — левый верх; мир +Y вверх; фокус CAM_Z = 1.4.
    vec2 sp = (UV - 0.5) * vec2(aspect, 1.0);
    sp.y = -sp.y;
    vec3 rd = normalize(vec3(sp, CAM_Z));

    // Камера: (0, CAM_HEIGHT, 0) над поверхностью планеты.
    vec3 ro = vec3(0.0, CAM_HEIGHT, 0.0);
    vec3 oc = ro - PLANET_CENTER;
    float r0 = length(oc); // PLANET_RADIUS + CAM_HEIGHT

    // Авто-солнце: эллиптическая орбита день → закат → ночь → рассвет.
    float phase = (t * sun_orbit_speed) + sun_phase_offset;
    // Вертикальная амплитуда 0.30: в полдень солнце в верхней части кадра (sp.y ≈ 0.42).
    vec3 sun_dir = normalize(vec3(cos(phase) * 0.42, sin(phase) * 0.30, 1.0));

    // Дымка горизонта в азимуте луча (общая для воды и дальних облаков).
    vec3 hdir = normalize(vec3(rd.x, 0.02, rd.z));
    vec3 haze_col = sky_color(hdir, sun_dir, 0.0);

    int q = clamp(quality, 1, 3);
    int steps = (q == 1) ? 12 : ((q == 2) ? 20 : 32);

    // --- Пересечение с водой: сфера R + WATER_HEIGHT (камера снаружи сферы) ---
    float r_w = PLANET_RADIUS + WATER_HEIGHT;
    float b = r0 * rd.y;
    // Дискриминант: b² + (r_w - r0)(r_w + r0) = b² + r_w² - r0² (устойчиво к сокращению).
    float disc_w = (b * b) + ((r_w - r0) * (r_w + r0));
    float t_water = -1.0;
    if ((disc_w > 0.0) && (b < 0.0))
    {
        t_water = -b - sqrt(disc_w);
    }

    vec3 col;
    if (t_water > 0.0)
    {
        // Вода: волны, Френель, отражение неба, толща воды, блик, дымка.
        col = shade_water(ro, rd, t_water, sun_dir, haze_col);
    }
    else
    {
        // Небо + объёмные облака: небо просвечивает сквозь T, облака добавляют acc.
        // Лучи ниже горизонта воды, но мимо сферы (узкая полоса у горизонта),
        // тоже уходят в небо/облака — цвет неба там уже равен цвету горизонта.
        vec3 sky = sky_color(rd, sun_dir, 1.0);
        vec4 cl = cloud_layer(ro, rd, r0, steps, sun_dir, haze_col);
        col = (sky * cl.a) + cl.rgb;
    }

    // --- Пост (ref POST): экспозиция → ACES → гамма 1/2 → лёгкий дизеринг ---
    col = ds_aces(max(col * exposure, vec3(0.0)));
    col = pow(col, vec3(0.5));
    vec2 px = floor(UV * res);
    float dn = ds_hash12(px + vec2(0.37, 0.71)) + ds_hash12(px + vec2(11.3, 5.9)) - 1.0;
    col += vec3(dn * (dither / 255.0));
    COLOR = vec4(clamp(col, 0.0, 1.0), 1.0);
}
