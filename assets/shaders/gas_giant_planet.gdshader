shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled;

#include "res://assets/shaders/lib/common.gdshaderinc"

// ============================================================================
// Dark Space — процедурный газовый гигант (spatial-шейдер для SphereMesh).
//
// ИСТОЧНИК: Shadertoy-шейдер «Gas giant» из GLSL пользователя (автор — владелец
// проекта, использование разрешено; см. docs/ref-gas-giant.glsl.txt).
// Оригинал — полноэкранный реймарч сферы в начале координат; поверхность
// строится через domain-warped FBM в 2D-координатах (lon, lat), цвет берётся
// из 1D-текстуры iChannel0, освещение — lambert + лимбовый блик, в конце
// pow(c, 0.4545).
//
// ЧТО ЗАМЕНЕНО (текстур и сэмплеров нет вообще):
//   - реймарч сферы (doCastSphere) → готовая геометрия SphereMesh; нормаль в
//     пространстве объекта = normalize(VERTEX), lon = atan(x, z),
//     lat = asin(y);
//   - iChannel0 (1D-палитра) → gg_palette(): периодический градиент из
//     color_low / color_mid / color_high / color_storm с seed-зависимыми
//     полосами и «штормовыми» зонами; произведение на FBM, как в оригинале,
//     сохранено (palette * density * 2.5);
//   - hash(sin(n)*123.456789) из оригинала → ds_hash13 из common.gdshaderinc
//     (без тригонометрии, стабильнее на ANGLE/GLES3);
//   - fbm(p, t) оригинала (4 октавы 0.5/0.25/0.125/0.0625, множители
//     2.1/2.2/2.3) → gg_fbm(): те же веса, но множитель 2.0 на октаву —
//     это нужно, чтобы шум оставался строго периодичным по долготе;
//   - iTime → TIME * speed (TIME — встроенное время Godot, в секундах);
//     speed масштабирует всю анимацию, drift_speed — медленный снос полос по
//     долготе (в оригинале map(): uv.x += 0.01*iTime);
//   - iResolution / iMouse / фон звёзд / главная звезда / линзовые блики /
//     камера — НЕ портируются: это обязанности сцены и фона, а не материала;
//   - 5 итераций distort с фиксированным делителем → warp_iterations (0..4)
//     и warp_strength; на каждой итерации p += field(p) * warp_strength / N,
//     поэтому суммарное смещение сравнимо с оригиналом (field/5 * 5);
//   - doLighting(): направление на звезду в оригинале вычислялось из
//     pos_star камеры; у нас — uniform sun_direction в МИРОВЫХ координатах
//     (как в planet_surface.gdshader и planet_atmosphere.gdshader: родитель
//     передаёт туда normalize(starPos - planetPos)). Мировая нормаль —
//     normalize(mat3(MODEL_MATRIX) * n_obj). view — направление из точки
//     поверхности на камеру в мировых координатах (VIEW переводится из
//     view-space через INV_VIEW_MATRIX);
//   - гамма pow(c, 0.4545): в Godot spatial ALBEDO задаётся в ЛИНЕЙНОМ
//     пространстве (source_color-цвета тоже приходят линеаризованными), а
//     перевод в sRGB делает рендерер в конце кадра. Ручная гамма здесь
//     не применяется — иначе картинка вымывается.
//
// ПОЧЕМУ unshaded: doLighting портирован целиком (ламберт + мягкий
// терминатор + ambient floor + лимбовый блик + атмосферный лимб + эмиссия),
// поэтому материал самодостаточен и не зависит от OmniLight3D сцены; при этом
// он корректно смотрится в Compatibility/ANGLE и на RDP. Передавайте
// light_color из спектра звезды (PlanetVisuals.Star), если нужно согласовать
// оттенок света с planet_surface.gdshader.
//
// БЕСШОВНОСТЬ ПО ДОЛГОТЕ: atan(x, z) разрывен на меридиане lon = ±π. Чтобы
// шва не было, координата flow.x задаётся в целых ячейках шума
// period_x = round(2π * band_x_scale * flow_scale), а gg_noise_periodic()
// замыкает решётку по x через mod(i.x, period_x) на каждой октаве (период
// удваивается вместе с частотой). Все итерации warp и финальный fbm остаются
// строго периодичными по x, поэтому цвет на стыке lon = ±π совпадает.
//
// Uniforms (значения по умолчанию дают юпитероподобный tan/cream/brown гигант):
//   seed             — сдвиг рисунка (полосы, шум, палитра); детерминирован;
//   speed            — множитель скорости анимации (0 = статичная планета);
//   drift_speed      — медленный дрейф полос по долготе (как 0.01*iTime в ref);
//   band_x_scale     — масштаб долготы (≈ 5/(2π) = 0.8, как uv.x *= 5 в ref);
//   band_y_scale     — масштаб широты (≈ 15/π = 4.8, как uv.y *= 15 в ref);
//   flow_scale       — общий масштаб поля потока (частота полос и вихрей);
//                      больше → мельче детали;
//   tex_scale        — шаг выборки палитры по p.y (0.025 как в ref): чем
//                      больше, тем больше циклов «пояс → зона» по широте;
//   warp_strength    — сила искажения домена (0 — чистые широтные полосы);
//   warp_iterations  — число итераций warp, 0..4 (по умолчанию 3);
//   octaves          — октав FBM, 1..4 (по умолчанию 3);
//   color_low        — тёмный пояс (low);
//   color_mid        — промежуточный охра/беж (mid);
//   color_high       — светлая кремовая зона (high);
//   color_storm      — тёмный ржаво-коричневый шторм (storm);
//   sun_direction    — нормированное направление на звезду в МИРОВЫХ координатах;
//   light_color      — цвет света звезды (source_color);
//   ambient          — доля подсветки ночной стороны (0..1);
//   rim_power        — степень лимбового свечения атмосферы;
//   rim_strength     — сила лимбового свечения;
//   glint_strength   — сила лимбового блика (аналог g из doLighting);
//   emission_color   — цвет собственного свечения (горячие юпитеры);
//   emission_strength — сила свечения (0 — выключено).
//
// ПРОИЗВОДИТЕЛЬНОСТЬ (Compatibility/ANGLE, RDP): на фрагмент приходится
// (3 * warp_iterations + 1) вызовов gg_fbm, каждый — octaves * 8 хэшей ds_hash13.
//   octaves=3, warp_iterations=3 → 10 * 24 = 240 хэшей/пиксель (по умолчанию);
//   octaves=4, warp_iterations=4 → 13 * 32 = 416 хэшей/пиксель (максимум);
//   octaves=2, warp_iterations=2 →  7 * 16 = 112 хэшей/пиксель (экономный режим).
// Градиент field() считается прямыми разностями по 3 выборкам fbm (как в
// оригинале), а не по 4. Если на слабой машине/через RDP FPS проседает —
// сначала снижайте warp_iterations до 2 и octaves до 2: силуэт полос и
// крупные вихри сохраняются, теряется лишь мелкая рябь. Вычисления идут
// только для пикселей самой сферы (cull_back + early-z), фон не затрагивается.
// ============================================================================

uniform float seed = 0.0;
uniform float speed : hint_range(0.0, 10.0) = 1.0;
uniform float drift_speed : hint_range(-1.0, 1.0) = 0.01;
uniform float band_x_scale : hint_range(0.05, 4.0) = 0.8;
uniform float band_y_scale : hint_range(0.5, 16.0) = 4.8;
uniform float flow_scale : hint_range(0.5, 12.0) = 4.0;
uniform float tex_scale : hint_range(0.005, 0.1) = 0.025;
uniform float warp_strength : hint_range(0.0, 3.0) = 1.0;
uniform int warp_iterations : hint_range(0, 4) = 3;
uniform int octaves : hint_range(1, 4) = 3;

uniform vec3 color_low : source_color = vec3(0.32, 0.20, 0.12);
uniform vec3 color_mid : source_color = vec3(0.78, 0.60, 0.38);
uniform vec3 color_high : source_color = vec3(0.94, 0.88, 0.74);
uniform vec3 color_storm : source_color = vec3(0.42, 0.17, 0.10);

uniform vec3 sun_direction = vec3(0.0, 0.0, 1.0);
uniform vec3 light_color : source_color = vec3(1.0, 0.96, 0.90);
uniform float ambient : hint_range(0.0, 1.0) = 0.07;
uniform float rim_power : hint_range(0.5, 8.0) = 3.0;
uniform float rim_strength : hint_range(0.0, 2.0) = 0.15;
uniform float glint_strength : hint_range(0.0, 2.0) = 0.8;
uniform vec3 emission_color : source_color = vec3(1.0, 0.45, 0.20);
uniform float emission_strength : hint_range(0.0, 4.0) = 0.0;

varying vec3 object_pos;

// Константы алгоритма (значения из оригинала, кроме явно оговорённых).
const float GG_TAU = 6.28318530718;
const float GG_FLOW_TIME_SCALE = 0.2;  // ref: t = time_scale * iTime в field()
const float GG_GRAD_EPS = 0.25;        // ref: e = 0.25 в field()
const float GG_PALETTE_FREQ = 4.0;     // циклов палитры на единицу (p.y * tex_scale)
const float GG_BRIGHTNESS = 2.5;       // ref: 2.5 * texture(iChannel0, ...) * fbm
const float GG_TERMINATOR_SOFT = 0.08; // мягкость терминатора (обёртка ламберта)
const int GG_MAX_WARP = 4;             // предел цикла warp_iterations
const int GG_MAX_OCTAVES = 4;          // предел цикла octaves

// Value-noise 3D на решётке, периодичной по x с периодом period_x ячеек.
// Нужна для бесшовного стыка долготы lon = ±π (см. шапку файла).
float gg_noise_periodic(vec3 p, float period_x)
{
    vec3 i = floor(p);
    vec3 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);

    // Замыкаем индекс ячейки по x; значения на краях period_x - 1 и 0 сшиваются.
    float x0 = mod(i.x, period_x);
    float x1 = mod(i.x + 1.0, period_x);

    float n000 = ds_hash13(vec3(x0, i.y, i.z));
    float n100 = ds_hash13(vec3(x1, i.y, i.z));
    float n010 = ds_hash13(vec3(x0, i.y + 1.0, i.z));
    float n110 = ds_hash13(vec3(x1, i.y + 1.0, i.z));
    float n001 = ds_hash13(vec3(x0, i.y, i.z + 1.0));
    float n101 = ds_hash13(vec3(x1, i.y, i.z + 1.0));
    float n011 = ds_hash13(vec3(x0, i.y + 1.0, i.z + 1.0));
    float n111 = ds_hash13(vec3(x1, i.y + 1.0, i.z + 1.0));

    float nx00 = mix(n000, n100, f.x);
    float nx10 = mix(n010, n110, f.x);
    float nx01 = mix(n001, n101, f.x);
    float nx11 = mix(n011, n111, f.x);
    return mix(mix(nx00, nx10, f.y), mix(nx01, nx11, f.y), f.z);
}

// FBM из 4 октав с весами оригинала (0.5, 0.25, 0.125, 0.0625) в 3D:
// (p.x, p.y, t). Множитель октавы ровно 2.0 (в оригинале 2.1/2.2/2.3) —
// чтобы период решётки по x удваивался вместе с частотой.
float gg_fbm(vec2 p, float t, int oct, float period_x)
{
    float value = 0.0;
    float amp = 0.5;
    float period = period_x;
    vec3 q = vec3(p.x, p.y, t);
    for (int i = 0; i < GG_MAX_OCTAVES; i++)
    {
        if (i >= oct)
        {
            break;
        }

        value += amp * gg_noise_periodic(q, period);
        q = q * 2.0 + vec3(0.0, 17.3, 9.7);
        amp *= 0.5;
        period *= 2.0;
    }

    return value;
}

// Векторное поле искажения (порт field()): градиент FBM по (p.x, p.y),
// посчитанный тремя выборками (прямые разности, как в оригинале).
// p.x += t — адвекция потока во времени (оригинал: p.x += t внутри field()).
vec2 gg_field(vec2 p, float t, int oct, float period_x)
{
    vec2 ps = vec2(p.x + t, p.y);
    float n = gg_fbm(ps, t, oct, period_x);
    float nx = gg_fbm(ps + vec2(GG_GRAD_EPS, 0.0), t, oct, period_x);
    float ny = gg_fbm(ps + vec2(0.0, GG_GRAD_EPS), t, oct, period_x);
    return vec2(n - ny, nx - n) / GG_GRAD_EPS;
}

// Процедурная замена iChannel0: периодический градиент из 4 цветов.
// y — warped-координата p.y (по сути широта), s — seed.
// Возвращает цвет полосы; storm_zone (0..1) показывает, относится ли пояс к
// «штормовым» зонам (используется для тёмных вихрей-пятен в fragment()).
vec3 gg_palette(float y, float s, out float storm_zone)
{
    float band = fract(((y * tex_scale) + (s * 0.173)) * GG_PALETTE_FREQ);

    // Медленная синусоида по широте: какие пояса становятся штормовыми.
    float zone = sin((((y * tex_scale) * 1.37) + (s * 0.61)) * GG_TAU);
    storm_zone = smoothstep(0.05, 0.70, zone);

    // Тёмный пояс: обычный коричневый (color_low) или ржавый шторм (color_storm).
    vec3 belt = mix(color_low, color_storm, storm_zone);

    // Цикл: пояс → mid → светлая зона (high) → mid → пояс (периодичен на [0,1)).
    vec3 c = mix(belt, color_mid, smoothstep(0.02, 0.22, band));
    c = mix(c, color_high, smoothstep(0.26, 0.44, band));
    c = mix(c, color_mid, smoothstep(0.54, 0.70, band));
    c = mix(c, belt, smoothstep(0.80, 0.98, band));
    return c;
}

void vertex()
{
    // VERTEX в вершинном шейдере — в пространстве объекта (модели).
    object_pos = VERTEX;
}

void fragment()
{
    vec3 n_obj = normalize(object_pos);
    vec3 world_normal = normalize(mat3(MODEL_MATRIX) * n_obj);
    vec3 sun = normalize(sun_direction);
    // VIEW в spatial-шейдере — в view-space; переводим в мировые координаты.
    vec3 view = normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz);

    float flow_time = TIME * speed;

    // Целое число ячеек шума по долготе: period_x = round(2π * band_x_scale * flow_scale).
    // Округление до целого — плата за бесшовность (см. шапку файла).
    float period_x = max(2.0, floor((GG_TAU * band_x_scale * flow_scale) + 0.5));

    // Сферические координаты в пространстве объекта (как doMaterial в оригинале).
    float lon = atan(n_obj.x, n_obj.z);           // [-π, π]
    float lat = asin(clamp(n_obj.y, -1.0, 1.0));  // [-π/2, π/2]

    // map(): долгота → flow.x (с медленным дрейфом), широта → flow.y.
    vec2 p;
    p.x = ((lon / GG_TAU) + 0.5) * period_x;
    p.x = mod(p.x + (flow_time * drift_speed * flow_scale) + (seed * 3.17), period_x);
    p.y = (lat * band_y_scale * flow_scale) + (seed * 1.73);

    // distort(): итеративное искажение домена. Суммарный сдвиг ~ warp_strength * field,
    // поэтому число итераций меняет характер вихрей, но не «уносит» рисунок.
    int warp_count = clamp(warp_iterations, 0, GG_MAX_WARP);
    float t_flow = flow_time * GG_FLOW_TIME_SCALE;
    float inv_warp = 1.0 / float(max(warp_count, 1));
    for (int i = 0; i < GG_MAX_WARP; i++)
    {
        if (i >= warp_count)
        {
            break;
        }

        p += gg_field(p, t_flow, octaves, period_x) * (warp_strength * inv_warp);
        // Держим p.x в пределах периода: шум периодичен, точность float не страдает.
        p.x = mod(p.x, period_x);
    }

    // Плотность «облачности» — fbm(p, 0.0) из оригинала (умножается на палитру).
    float density = gg_fbm(p, 0.0, octaves, period_x);

    // Палитра (вместо texture(iChannel0, vec2(0.0, p.y * tex_scale))).
    float storm_zone;
    vec3 pal = gg_palette(p.y, seed, storm_zone);

    // Тёмные вихри внутри штормовых зон: там, где плотность мала, а зона штормовая.
    float storm_spot = storm_zone * (1.0 - smoothstep(0.28, 0.44, density));
    pal = mix(pal, color_storm, storm_spot * 0.85);

    // Альбедо: pal * 2.5 * fbm — как 2.5 * texture(iChannel0, ...) * fbm(p, 0.0).
    vec3 albedo = clamp(pal * (GG_BRIGHTNESS * density), 0.0, 1.0);

    // --- Освещение (порт doLighting) ----------------------------------------
    float ndl = dot(world_normal, sun);
    float ndv = clamp(dot(world_normal, view), 0.0, 1.0);

    // Ламберт с мягким терминатором (обёртка ±GG_TERMINATOR_SOFT) и ambient floor.
    float diffuse = clamp((ndl + GG_TERMINATOR_SOFT) / (1.0 + GG_TERMINATOR_SOFT), 0.0, 1.0);
    float light_amount = ambient + ((1.0 - ambient) * diffuse);
    vec3 color = albedo * light_color * light_amount;

    // Лимбовый блик (аналог g из оригинала): smoothstep(0, 0.1, ndr) * pow(1 - ndr, 10)
    // на освещённой кромке, когда звезда позади камеры (dot(sun, view) > 0).
    float limb_glint = smoothstep(0.0, 0.1, ndv) * pow(1.0 - ndv, 10.0);
    float glint = max(dot(sun, view), 0.0) * limb_glint;
    color += light_color * glint * glint_strength;

    // Тонкий атмосферный лимб: подсветка края диска на дневной стороне.
    float daylight = smoothstep(-0.25, 0.30, ndl);
    float rim = pow(1.0 - ndv, rim_power) * rim_strength * daylight;
    color += ((light_color * 0.6) + (albedo * 0.4)) * rim;

    // Эмиссия горячего юпитера: собственное свечение, видимое и на ночной стороне.
    color += emission_color * emission_strength * (0.35 + (0.65 * albedo));

    // ALBEDO в spatial — линейный цвет; перевод в sRGB делает рендерер.
    ALBEDO = clamp(color, 0.0, 1.0);
}
