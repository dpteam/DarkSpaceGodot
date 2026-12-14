shader_type canvas_item;
render_mode blend_mix, unshaded;

#include "res://assets/shaders/lib/common.gdshaderinc"

// ============================================================================
// Dark Space — процедурное небо с реалистичной атмосферой день/ночь.
// Полноэкранный canvas_item (UV 0..1 + resolution), без текстур и iMouse.
//
// ИСТОЧНИК: docs/ref-daynight-atmosphere.glsl.txt — атмосферный и небесный
// пассы референса владельца проекта (Shadertoy: fast_atmosphere + солнце/луна/
// звёзды + ACES-тонмаппинг). Лицензия: автор — владелец проекта, порт разрешён.
//
// ЧТО СОХРАНЕНО ИЗ РЕФЕРЕНСА:
//   - константы атмосферы: PLANET_RADIUS=6371000, ATMOSPHERE_HEIGHT=100000,
//     PLANET_CENTER=(0,-R,0), C_RAYLEIGH/C_MIE/C_OZONE, RAYLEIGH_MAX_LUM=2.5,
//     MIE_MAX_LUM=.5, M_EXPOSURE_MUL=.23, M_FAKE_MS=.3, M_AERIAL=2.5,
//     M_TRANSMITTANCE=.25, M_LIGHT_TRANSMITTANCE=1e6, M_OZONE=1.5,
//     M_OZONE2=5.0, M_MIE=(.95,.85,.75), AERIAL_SCALE=3, NIGHT_LIGHT=2e-3;
//   - камера референса: ro=(0,1800,0), rd=normalize((uv-.5)*vec2(aspect,1),1.4);
//   - SphereIntersection / PlanetIntersection / AtmosphereIntersection,
//     PhaseR, PhaseM, GetLightTransmittance, GetRayleighMie, GetAtmosphere
//     (аналитическое однократное рассеяние + hbias/ly-хаки, без циклов);
//   - орбита солнца: time=-clock*0.2+3.5, sunPos=.5+vec2(cos(time)*.4,
//     sin(time)*.45); солнце/луна/затмение и диски через GetSunDisc;
//   - ACES + гамма 1/2 + дизеринг; звёзды на хэш-ячейках видны ночью.
//
// ЧТО УПРОЩЕНО / ДОБАВЛЕНО:
//   - НЕ портированы terrain/cloud/water/FXAA-пассы. Для нижней полусферы есть
//     только дешёвый «прокси поверхности планеты» (тёмный силуэт океана под
//     дымкой, uniform ground_enabled) — это заглушка, а не terrain-пасс; при
//     композитинге с настоящим рельефом/водой её можно выключить.
//   - GetAtmosphere для лучей в планету получает rayLength = расстояние до
//     пересечения, поэтому дымка внизу не заливает полкадра (как в референсе
//     с отдельным terrain-пассом).
//   - Прямой солнечный свет плавно гаснет при заходе солнца (sun_up), иначе
//     ext-формула даёт ненулевой свет даже под горизонтом и ночь не тёмная.
//     Для сумеречного свечения после захода солнца свет в GetLightTransmittance
//     оценивается при y не ниже -0.02 (иначе формула референса обрывает свет
//     уже при -3°), а высота подсветки растёт с rd.y: зенит в сумерках остаётся
//     синим, а горизонт у солнца — оранжево-красным.
//   - Экспозиция «auto-ish»: база днём/на закате, плавный подъём в сумерках
//     и ночью, а также при затмении (когда солнце погашено). Зависит от высоты
//     солнца, а не от пиксельной яркости; так солнце и звёзды не пересвечивают
//     друг друга. Можно выключить (auto_exposure=false) и задать exposure.
//   - Звёзды — две лёгкие хэш-сетки по сферическим углам луча (без текстур);
//     видны ночью, в поздних сумерках и при затмении, гаснут по transmittance.w.
//   - Луна — диск как GetSunDisc + слабая процедурная неоднородность внутри
//     диска (ветка выполняется только на пикселях диска).
//
// UNIFORMS:
//   resolution          — логический размер кадра (640×480) для aspect;
//   speed               — общий множитель скорости анимации (солнце, мерцание);
//   sun_azimuth_speed   — скорость хода солнца по орбите, рад/с (реф. 0.2);
//   time_offset         — сдвиг часов в секундах (детерминированные кадры при
//                         sun_azimuth_speed=0.2: полдень ≈ 9.646, закат ≈ 17.5,
//                         сумерки после заката ≈ 18.85, ночь ≈ 25.225,
//                         рассвет ≈ 1.792; speed=0 фиксирует орбиту);
//   use_sun_direction   — true: брать sun_direction напрямую (без орбиты);
//   sun_direction       — направление на солнце для ручного режима;
//   sun_intensity       — множитель radiance солнца (реф. vec3(1));
//   sun_disc_size       — размер солнечного диска (реф. 1.0);
//   moon_direction      — направление на луну (реф. normalize(.5,.25,1) чуть
//                         сдвинут внутрь кадра 4:3, иначе диск за правым краем);
//   moon_intensity      — radiance луны в полнолуние (реф. 0.05; здесь 0.18
//                         под экспозицию ~10, формула фазы та же);
//   moon_disc_size      — размер диска луны (2.0 — чуть крупнее солнца, чтобы
//                         луна читалась на 640×480; формула диска та же);
//   show_moon           — включить диск луны;
//   star_density        — плотность звёзд (0..1);
//   star_brightness     — яркость звёзд в HDR-единицах до экспозиции (0.025
//                         под ночную экспозицию ≈ 8.5 × 2.8 ≈ 23.8);
//   star_seed           — сид звёздного поля;
//   exposure            — базовая экспозиция (день/закат, 8.5);
//   auto_exposure       — авто-подъём экспозиции в сумерках/ночью/затмении;
//   night_exposure_gain — во сколько раз поднимать экспозицию ночью (2.8);
//   gamma               — гамма (реф. 2.0);
//   dither_strength     — амплитуда дизеринга в LSB (0 — выкл.);
//   ground_enabled      — рисовать тёмный прокси-силуэт планеты под дымкой;
//   ground_color        — линейный albedo прокси поверхности;
//   ground_brightness   — множитель яркости прокси поверхности.
//
// ПРОИЗВОДИТЕЛЬНОСТЬ (Compatibility/ANGLE, цель 60 fps при 640×480):
//   GetAtmosphere аналитичен: 2 пересечения со сферами, несколько exp/pow,
//   без циклов и сэмплов. Звёзды — 2 вызова ds_hash42 на пиксель неба;
//   шум луны — только внутри её диска. Шейдер рассчитан на 60 fps при 640×480;
//   при 4K/слабом GPU можно снизить разрешение (PS1-оверлей и так даёт 320×240).
// ============================================================================

// --- Константы атмосферы (из референса fast_atmosphere) ---
const float ATMOSPHERE_HEIGHT = 100000.0;
const float ATMOSPHERE_DENSITY = 1.0;
const float PLANET_RADIUS = 6371000.0;
const vec3 PLANET_CENTER = vec3(0.0, -PLANET_RADIUS, 0.0);
const vec3 C_RAYLEIGH = vec3(5.802, 13.558, 33.100) * 1e-6;
const vec3 C_MIE = vec3(3.996) * 1e-6;
const vec3 C_OZONE = vec3(0.650, 1.881, 0.085) * 1e-6;
const float RAYLEIGH_MAX_LUM = 2.5;
const float MIE_MAX_LUM = 0.5;
const float M_EXPOSURE_MUL = 0.23;
const float M_FAKE_MS = 0.3;
const float M_AERIAL = 2.5;
const float M_TRANSMITTANCE = 0.25;
const float M_LIGHT_TRANSMITTANCE = 1e6;
const float M_OZONE = 1.5;
const float M_OZONE2 = 5.0;
const vec3 M_MIE = vec3(0.95, 0.85, 0.75);
const float AERIAL_SCALE = 3.0;
const float NIGHT_LIGHT = 2e-3;

// --- Камера и небесные тела (из референса) ---
const float CAM_HEIGHT = 1800.0;
const float CAM_Z = 1.4;
const float SUN_DISC_ANGLE = 0.00436; // угловой радиус диска, рад
const float ORBIT_BASE_TIME = 3.5;     // time при TIME=0, time_offset=0
const float LIGHT_YEAR = 1.0e12;       // «бесконечная» длина луча для неба
const float ECLIPSE_EPS = 0.9999;      // порог затмения по dot(sun, moon)
const float ECLIPSE_MIX = 0.999;       // сила затмения в референсе
const float MIE_G = 0.88;
const float TWILIGHT_LY_FLOOR = -0.02; // пол y для света в сумерках
const float TWILIGHT_ALT_BOOST = 0.35; // добавка высоты подсветки (доли ATMOSPHERE_HEIGHT)
const float SUNSET_FADE_LOW = -0.28;   // sin высоты солнца: конец сумерек
const float SUNSET_FADE_HIGH = 0.02;   // sin высоты солнца: полный день

uniform vec2 resolution = vec2(640.0, 480.0);
uniform float speed : hint_range(0.0, 4.0) = 1.0;
uniform float sun_azimuth_speed : hint_range(0.0, 1.0) = 0.2;
uniform float time_offset : hint_range(0.0, 64.0) = 0.0;
uniform bool use_sun_direction = false;
uniform vec3 sun_direction = vec3(0.0, 0.35, 1.0);
uniform float sun_intensity : hint_range(0.0, 4.0) = 1.0;
uniform float sun_disc_size : hint_range(0.2, 5.0) = 1.0;
uniform vec3 moon_direction = vec3(0.34, 0.24, 1.0);
uniform float moon_intensity : hint_range(0.0, 0.5) = 0.18;
uniform float moon_disc_size : hint_range(0.2, 5.0) = 2.0;
uniform bool show_moon = true;
uniform float star_density : hint_range(0.0, 1.0) = 0.42;
uniform float star_brightness : hint_range(0.0, 0.1) = 0.025;
uniform float star_seed : hint_range(0.0, 64.0) = 0.0;
uniform float exposure : hint_range(0.0, 256.0) = 8.5;
uniform bool auto_exposure = true;
uniform float night_exposure_gain : hint_range(1.0, 4.0) = 2.8;
uniform float gamma : hint_range(1.6, 2.4) = 2.0;
uniform float dither_strength : hint_range(0.0, 2.0) = 1.0;
uniform bool ground_enabled = true;
uniform vec3 ground_color = vec3(0.007, 0.014, 0.024);
uniform float ground_brightness : hint_range(0.0, 4.0) = 1.0;

// ---------------------------------------------------------------------------
// Пересечения луча со сферами (как SphereIntersection в референсе).
// Возвращает (tNear, tFar); при промахе — (-1, -1).
// ---------------------------------------------------------------------------
vec2 sphere_intersection(vec3 ray_origin, vec3 ray_dir, vec3 center, float radius)
{
    vec3 oc = ray_origin - center;
    float b = dot(oc, ray_dir);
    float c = dot(oc, oc) - (radius * radius);
    float h = (b * b) - c;
    if (h < 0.0)
    {
        return vec2(-1.0, -1.0);
    }
    h = sqrt(h);
    return vec2(-b - h, -b + h);
}

vec2 planet_intersection(vec3 ray_origin, vec3 ray_dir)
{
    return sphere_intersection(ray_origin, ray_dir, PLANET_CENTER, PLANET_RADIUS);
}

vec2 atmosphere_intersection(vec3 ray_origin, vec3 ray_dir)
{
    return sphere_intersection(
        ray_origin, ray_dir, PLANET_CENTER, PLANET_RADIUS + ATMOSPHERE_HEIGHT);
}

// ---------------------------------------------------------------------------
// Фазовые функции рассеяния (референс).
// ---------------------------------------------------------------------------
float phase_rayleigh(float cos_theta)
{
    return (1.0 + (cos_theta * cos_theta)) * 0.06;
}

float phase_mie(float cos_theta, float g)
{
    // g <= .9381 из референса; ограничение снизу от 0/0 при g → .9381.
    float gc = min(g, 0.9381);
    float k = (1.55 * gc) - (0.55 * gc * gc * gc);
    float a = 1.0 - (k * k);
    float one_minus = 1.0 - (k * cos_theta);
    float b = 12.57 * one_minus * one_minus;
    return a / max(b, 1e-7);
}

// ---------------------------------------------------------------------------
// Оптическая толщина света от солнца до точки (аппроксимация референса).
// y = высота солнца + нормированная высота точки: при закате y → 0,
// голубой канал выбивается первым → оранжевая/красная подсветка горизонта.
// ---------------------------------------------------------------------------
vec3 get_light_transmittance(
    vec3 pos, vec3 light_dir, float mult, float ozone_mult)
{
    float altitude = pos.y / ATMOSPHERE_HEIGHT;
    float y = light_dir.y + altitude;
    float ext = exp(-(clamp(y + 0.05, 0.0, 1.0) * 40.0))
        + (exp(-(clamp(y + 0.5, 0.0, 1.0) * 5.0)) * 0.4)
        + (pow(clamp(1.0 - y, 0.0, 1.0), 2.0) * 0.02)
        + 0.002;
    vec3 extinction = (C_RAYLEIGH + C_MIE + (C_OZONE * ozone_mult))
        * ext * ATMOSPHERE_DENSITY * mult * M_LIGHT_TRANSMITTANCE;
    return exp(-extinction);
}

// ---------------------------------------------------------------------------
// Насыщаемые оптические толщины Рэлея и Ми (референс GetRayleighMie).
// ---------------------------------------------------------------------------
void get_rayleigh_mie(
    float optical_depth, float density_r, float density_m, out vec3 out_r, out vec3 out_m)
{
    out_r = (1.0 - exp(-optical_depth * density_r * C_RAYLEIGH / RAYLEIGH_MAX_LUM))
        * RAYLEIGH_MAX_LUM;
    out_m = (1.0 - exp(-optical_depth * density_m * C_MIE / MIE_MAX_LUM))
        * MIE_MAX_LUM;
}

// ---------------------------------------------------------------------------
// Ядро атмосферы (порт GetAtmosphere): аналитическое однократное рассеяние.
//   ray_start       — точка старта (камера); y приподнимается до >= 1 м;
//   ray_dir         — нормированное направление луча;
//   ray_length      — ограничение длины трассы (для неба — LIGHT_YEAR,
//                     для лучей в планету — расстояние до поверхности);
//   light_dir       — направление на солнце;
//   light_color     — radiance солнца (уже с учётом затмения и заката);
//   occlusion       — 1.0 для неба (в референсе — затенение рельефом);
//   out_transmittance — пропускание фона (x,y,z), нужно для звёзд;
//   out_visibility  — скаляр из transmittance (аналог .w) для звёзд/ночи.
// Возвращает HDR-радиантность вписанного рассеяния (уже * M_EXPOSURE_MUL).
// ---------------------------------------------------------------------------
vec3 get_atmosphere(
    vec3 ray_start,
    vec3 ray_dir,
    float ray_length,
    vec3 light_dir,
    vec3 light_color,
    float occlusion,
    out vec3 out_transmittance,
    out float out_visibility)
{
    ray_start.y = max(ray_start.y, 1.0);
    vec2 t_planet = planet_intersection(ray_start, ray_dir);
    vec2 t_atmo = atmosphere_intersection(ray_start, ray_dir);
    out_transmittance = vec3(1.0);
    out_visibility = 0.0;
    if (t_atmo.y < 0.0)
    {
        return vec3(0.0);
    }

    // Если луч упирается в планету, вычитаем вход в планету из выхода из атмосферы.
    t_atmo.y -= max(0.0, t_planet.x);
    float optical_depth = (t_planet.x > 0.0) ? min(t_planet.x, t_atmo.y) : t_atmo.y;
    optical_depth = min(ray_length, min(optical_depth * M_AERIAL * AERIAL_SCALE, t_atmo.y));

    float norm_altitude = ray_start.y / ATMOSPHERE_HEIGHT;
    float hbias = 1.0 - (1.0 / (2.0 + (t_atmo.y * t_atmo.y * 1e-12)));
    hbias = pow(max(hbias, 0.0), 1.0 + (norm_altitude * 10.0));
    float sq_hbias = hbias * hbias;
    float density_r = sq_hbias;
    float density_m = sq_hbias * sq_hbias * hbias;

    // Множественное рассеяние у горизонта: при взгляде вниз подсветка идёт
    // «сверху» (ly растёт), поэтому дымка и терминатор выглядят мягче.
    float ly_raw = light_dir.y
        + (clamp(-ray_dir.y + 0.02, 0.0, 1.0) * clamp(ray_dir.y + 0.7, 0.0, 1.0));
    // В сумерках (солнце под горизонтом) пол ly не даёт ext-формуле полностью
    // погасить свет, а добавка высоты для верхних лучей сохраняет синий зенит.
    float ly = clamp(ly_raw, TWILIGHT_LY_FLOOR, 1.0);
    float tw_alt = max(ray_dir.y, 0.0) * TWILIGHT_ALT_BOOST
        * (1.0 - smoothstep(-0.02, 0.12, ly_raw));
    vec3 light_pos = ray_start + vec3(0.0, tw_alt * ATMOSPHERE_HEIGHT, 0.0);
    vec3 local_light = light_color * get_light_transmittance(
        light_pos, vec3(light_dir.x, ly, light_dir.z), hbias, M_OZONE2);

    // Оптическая толщина для фонового пропускания (степень 8 — хак референса
    // для быстрого поглощения у самого горизонта).
    vec3 e = (C_RAYLEIGH * density_r)
        + (C_MIE * density_m)
        + (C_OZONE * density_r * M_OZONE);
    e *= pow(clamp(1.0 - norm_altitude, 0.0, 1.0), 4.0) * M_TRANSMITTANCE;
    float od_term = optical_depth + pow(optical_depth * 4.5e-6, 8.0);
    vec3 transmittance = exp(-od_term * e);

    float cos_theta = dot(ray_dir, light_dir);
    float phase_r = phase_rayleigh(cos_theta);
    float phase_m = phase_mie(cos_theta, MIE_G);

    vec3 r_lum;
    vec3 m_lum;
    get_rayleigh_mie(optical_depth, density_r, density_m, r_lum, m_lum);

    // .3 = M_FAKE_MS: фейковое многократное рассеяние в фазе (референс).
    vec3 rayleigh = ((phase_r * occlusion) + (phase_r * M_FAKE_MS)) * local_light
        + (NIGHT_LIGHT * phase_r);
    vec3 mie = (((phase_m * occlusion) + (phase_r * M_FAKE_MS)) * local_light
        + (NIGHT_LIGHT * phase_r)) * M_MIE;

    vec3 scattering = (mie * m_lum) + (rayleigh * r_lum);

    out_transmittance = transmittance;
    // Аналог transmittance.w референса: яркость пропускания фона.
    out_visibility = clamp(dot(transmittance, vec3(0.2126, 0.7152, 0.0722)), 0.0, 1.0);
    return scattering * M_EXPOSURE_MUL;
}

// ---------------------------------------------------------------------------
// Диск солнца/луны (порт GetSunDisc): мягкий край через smoothstep по косинусу.
// ---------------------------------------------------------------------------
float get_sun_disc(vec3 ray_dir, vec3 light_dir, float size)
{
    float a = cos(SUN_DISC_ANGLE * size);
    float d = clamp((dot(ray_dir, light_dir) - a) / max(1.0 - a, 1e-7), 0.0, 1.0);
    return sqrt(d * d * (3.0 - (2.0 * d)));
}

// ---------------------------------------------------------------------------
// Один слой звёзд: сферические углы → регулярные хэш-ячейки.
// rnd.x — наличие звезды, rnd.yz — позиция в ячейке, rnd.w — величина/радиус.
// Возвращает (яркость, температура 0..1 для цвета).
// ---------------------------------------------------------------------------
vec2 star_layer(
    vec2 angles, float scale, float density, float size_scale, vec2 seed_offset, float twinkle_t)
{
    vec2 p = (angles * scale) + seed_offset;
    vec2 cell = floor(p);
    vec2 f = fract(p);
    vec4 rnd = ds_hash42(cell + seed_offset + vec2(3.1, 7.7));
    float present = step(1.0 - density, rnd.x);
    vec2 center = 0.5 + ((rnd.yz - 0.5) * 0.62);
    float d = length(f - center);
    float radius = (0.055 + (0.06 * rnd.w * rnd.w)) * size_scale;
    float core = 1.0 - smoothstep(0.0, radius, d);
    core *= core;
    float magnitude = 0.35 + (2.5 * rnd.w * rnd.w * rnd.w);
    float twinkle = 0.9 + (0.1 * sin(twinkle_t + (rnd.x * 47.0)));
    float temp = fract((rnd.x * 31.7) + (rnd.y * 17.3) + (rnd.z * 11.1) + (rnd.w * 5.7));
    return vec2(present * core * magnitude * twinkle, temp);
}

vec3 star_color(float temp)
{
    vec3 cool = vec3(0.62, 0.78, 1.0);
    vec3 warm = vec3(1.0, 0.74, 0.50);
    return mix(warm, cool, temp);
}

// ---------------------------------------------------------------------------
// Два слоя звёзд: частые мелкие и редкие крупные/яркие.
// ---------------------------------------------------------------------------
vec3 star_field(vec2 angles, float t)
{
    float d1 = clamp(star_density, 0.0, 1.0);
    vec2 s1 = star_layer(
        angles, 52.0, d1, 1.0, vec2(0.0, 0.0) + vec2(star_seed * 7.31, star_seed * 1.73), t);
    vec2 s2 = star_layer(
        angles, 26.0, d1 * 0.22, 1.55, vec2(13.7, 5.2) + vec2(star_seed * 3.17, star_seed * 9.11), t + 1.7);
    vec3 col = (star_color(s1.y) * s1.x) + (star_color(s2.y) * s2.x * 1.35);
    return col;
}

void fragment()
{
    vec2 res = max(resolution, vec2(1.0));
    float aspect = res.x / res.y;

    // GL-ориентация UV (y вверх), чтобы камера референса смотрела в +y.
    // rd = normalize((uv - .5) * vec2(aspect, 1), CAM_Z): горизонт около центра,
    // верх кадра — небо, низ — планета.
    vec2 uv = vec2(UV.x, 1.0 - UV.y);
    vec3 ro = vec3(0.0, CAM_HEIGHT, 0.0);
    vec3 rd = normalize(vec3((uv - 0.5) * vec2(aspect, 1.0), CAM_Z));

    // --- Орбита солнца из референса (детерминированная через time_offset) ---
    float clock = (TIME * speed) + time_offset;
    float phase = -(clock * sun_azimuth_speed) + ORBIT_BASE_TIME;
    vec2 sun_pos = 0.5 + vec2(cos(phase) * 0.4, sin(phase) * 0.45);
    vec3 orbit_sun_dir = normalize(vec3((sun_pos - 0.5) * vec2(aspect, 1.0), CAM_Z));
    vec3 sun_dir = use_sun_direction ? normalize(sun_direction) : orbit_sun_dir;
    vec3 moon_dir = normalize(moon_direction);

    // --- Солнце, затмение и фаза луны (референс) ---
    float sun_elevation = sun_dir.y;
    // Плавное гашение прямого света под горизонтом: сумерки длятся до ~-16°
    // по синусу высоты солнца, затем ночь становится тёмной.
    float sun_up = smoothstep(SUNSET_FADE_LOW, SUNSET_FADE_HIGH, sun_elevation);
    // Луна: radiance = moon_intensity * (dot(sun, -moon) * .5 + .5);
    // в референсе коэффициент .05, здесь .18 под нашу экспозицию.
    float moon_phase = clamp((dot(sun_dir, -moon_dir) * 0.5) + 0.5, 0.0, 1.0);
    // eclipse: 0 при совпадении дисков (затмение), 1 — без затмения.
    // smoothstep(1, .9999, x) из референса переписан в безопасном порядке краёв.
    float eclipse = 1.0 - smoothstep(ECLIPSE_EPS, 1.0, dot(sun_dir, moon_dir));
    float eclipse_dim = 1.0 - mix(1.0, eclipse, ECLIPSE_MIX);
    vec3 sun_radiance = vec3(1.0) * sun_intensity;
    sun_radiance *= mix(1.0, eclipse, ECLIPSE_MIX);
    vec3 moon_radiance = vec3(moon_intensity) * moon_phase;
    // Прямой свет для атмосферы гаснет при заходе солнца.
    vec3 sun_light = sun_radiance * sun_up;

    // --- Атмосфера ---
    vec2 t_planet = planet_intersection(ro, rd);
    bool hits_ground = t_planet.x > 0.0;
    float ray_length = (hits_ground && ground_enabled) ? t_planet.x : LIGHT_YEAR;
    vec3 transmittance;
    float sky_visibility;
    vec3 scattering = get_atmosphere(
        ro, rd, ray_length, sun_dir, sun_light, 1.0, transmittance, sky_visibility);
    vec3 radiance = scattering;

    if (hits_ground && ground_enabled)
    {
        // Прокси поверхности (не terrain-пасс): тёмный гладкий силуэт планеты,
        // освещённый тем же затухающим солнцем + слабый ambient ночью.
        vec3 hit_pos = ro + (rd * t_planet.x);
        vec3 n = normalize(hit_pos - PLANET_CENTER);
        float ndl = max(dot(n, sun_dir), 0.0);
        vec3 ground_light = get_light_transmittance(ro, sun_dir, 1.0, M_OZONE2);
        vec3 ambient = vec3(0.35, 0.5, 0.8) * NIGHT_LIGHT * 0.5;
        // При низком солнце прямой свет на прокси-поверхность не попадает:
        // на закате и в сумерках это тёмный силуэт, а не светящееся поле.
        float ground_sun = smoothstep(0.0, 0.15, sun_elevation);
        vec3 surface = ground_color * ground_brightness
            * ((ground_light * sun_light * (ground_sun * ndl * 2.2)) + ambient);
        radiance = (surface * transmittance) + scattering;
    }
    else
    {
        // --- Небо: звёзды, солнце, луна (только для лучей мимо планеты) ---
        // Ночью и при полном затмении (когда солнце погашено) звёзды видны.
        float star_fade = max(
            1.0 - smoothstep(-0.20, -0.02, sun_elevation), eclipse_dim);
        if (star_fade > 0.001 && star_brightness > 0.0 && star_density > 0.0)
        {
            vec2 angles = vec2(atan(rd.x, rd.z), asin(clamp(rd.y, -1.0, 1.0)));
            // Аттенюация атмосферой: у горизонта звёзды гаснут (transmittance.w).
            float star_ext = smoothstep(0.02, 0.75, sky_visibility);
            vec3 stars = star_field(angles, TIME * speed * 2.3);
            radiance += stars * (star_brightness * star_fade * (0.2 + (0.8 * star_ext)));
        }

        // Диск солнца: цвет слегка краснеет у горизонта через пропускание.
        if (sun_elevation > -0.04)
        {
            float sun_disc = get_sun_disc(rd, sun_dir, sun_disc_size);
            vec3 sun_tint = get_light_transmittance(ro, sun_dir, 1.0, M_OZONE2);
            float disc_fade = smoothstep(-0.03, 0.01, sun_elevation);
            radiance += sun_radiance * sun_tint * (sun_disc * disc_fade);
        }

        // Диск луны (референс: тот же GetSunDisc, радиантность с фазой).
        if (show_moon)
        {
            float moon_disc = get_sun_disc(rd, moon_dir, moon_disc_size);
            if (moon_disc > 0.0)
            {
                // Лёгкие «моря» и лимб-затемнение только внутри диска луны.
                vec3 right = normalize(cross(vec3(0.0, 1.0, 0.0), moon_dir));
                vec3 up = cross(moon_dir, right);
                vec3 off = rd - moon_dir;
                float inv_r = 1.0 / max(SUN_DISC_ANGLE * moon_disc_size, 1e-5);
                vec2 local = vec2(dot(off, right), dot(off, up)) * inv_r;
                local = clamp(local, vec2(-1.0), vec2(1.0));
                float r2 = clamp(dot(local, local), 0.0, 1.0);
                float limb = sqrt(max(1.0 - r2, 0.0));
                float maria = ds_noise3(vec3((local * 2.6) + vec2(4.2, 1.7), 0.3));
                float albedo = 0.72 + (0.28 * limb) - (0.28 * smoothstep(0.42, 0.68, maria));
                radiance += moon_radiance * (moon_disc * albedo * vec3(0.92, 0.96, 1.0));
            }
        }
    }

    // --- Экспозиция: база днём/на закате, подъём в сумерках и ночью ---
    // Подъём начинается у горизонта (s ≈ 0), чтобы закатное солнце и его
    // ореол не выгорали в белое; к s ≈ -0.12 экспозиция выходит на ночную.
    float night_mix = max(
        1.0 - smoothstep(-0.12, 0.04, sun_elevation), eclipse_dim);
    float effective_exposure = exposure;
    if (auto_exposure)
    {
        effective_exposure *= mix(1.0, night_exposure_gain, night_mix);
    }
    vec3 hdr = max(radiance * effective_exposure, vec3(0.0));

    // --- Пост: ACES (как в референсе/общем модуле) + гамма 1/2 + дизеринг ---
    vec3 col = ds_aces(hdr);
    col = pow(max(col, vec3(0.0)), vec3(1.0 / max(gamma, 0.001)));
    if (dither_strength > 0.0)
    {
        vec2 dp = floor(UV * res);
        float n = ds_hash12(dp + vec2(11.3, 37.7));
        col += (n - 0.5) * (dither_strength / 255.0);
    }
    COLOR = vec4(clamp(col, 0.0, 1.0), 1.0);
}
