shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled;

#include "res://assets/shaders/lib/common.gdshaderinc"

// ============================================================================
// Dark Space — процедурная землеподобная планета (океаны, континенты, облака,
// полярные шапки, океанский блик и френелевская кайма атмосферы) для
// MeshInstance3D со SphereMesh (экран системы / посадка).
//
// ИСТОЧНИК: Shadertoy-референс владельца проекта «Earth-like planet»
// (docs/ref-earthlike.glsl.txt, использование разрешено). Оригинал —
// полноэкранный реймарч сферы (doit) с 2x2 суперсэмплингом (4 вызова на
// пиксель): океан-основа, маска континентов и цвет суши из текстур
// iChannel1/iChannel0, облака из iChannel0, диффузный свет, блик океана,
// френелевская кайма; вне сферы — фон звёзд.
//
// ЧТО ЗАМЕНЕНО (текстур, сэмплеров, реймарча и суперсэмплинга нет):
//   - реймарч сферы и 2x2 суперсэмплинг → готовая геометрия SphereMesh;
//     нормаль в пространстве объекта n = normalize(object_pos),
//     object_pos = VERTEX (как в planet_surface.gdshader);
//   - сферические координаты как в оригинале:
//         lon = atan(n.x, n.z) / 2π            (доли оборота, [-0.5, 0.5])
//         lat = acos(clamp(n.y, -1, 1)) / π    ([0, 1]; 0 — северный полюс)
//         u   = lon - drift_speed * TIME * speed + seed   (ref: -0.03*iTime, -iMouse.x)
//         v   = lat * 0.5                                 (ref: uv.y *= 0.5)
//     Референс строил шум по uv.yx (широта, долгота). Здесь шум тоже идёт по
//     паре (долгота, v), но решётка value-noise замкнута по долготе
//     (mod(i.x, period_x)), поэтому на меридиане lon = ±π шва нет — иначе на
//     вращающейся планете была бы видна вертикальная «трещина»;
//   - iChannel1 (маска континентов/рельефа) → earth_fbm(): два слоя, как в
//     референсе, te = fbm(uv.yx) + 0.3*fbm(uv.yx) (частоты подняты и округлены
//     до целых ячеек на оборот ради бесшовности); хэш — ds_hash13 из
//     common.gdshaderinc. te нормируется в [0, 1] (среднее ≈ 0.52), суша =
//     smoothstep(sea_level ± 0.022, te) — аналог smoothstep(0.45, 0.5, te.x);
//   - iChannel0 (детальный шум суши и карта облаков) → fbm-слои:
//     detail = fbm(20 ячеек, 2 октавы) множит цвет суши и дробит биомы;
//     облака = fbm(8 ячеек, min(octaves+1, 4) октавы, контраст 1.30) со своим
//     медленным дрейфом (clouds_speed) и слабым искажением домена полем
//     континентов (te, fb); маска как в референсе: smoothstep(порог,
//     порог + 0.09, cl) с перекрытием cloud_amount (в ref окно 0.55..0.8);
//   - палитра: океан ocean_color (0.2, 0.3, 0.4) с мелководьем shallow_color
//     у берегов; суша — land_color_1 (зелёный в духе (0.2, 0.5, 0.1)) и
//     land_color_2 (сухая охра/предгорья) по «сухости» (субтропический пояс
//     по широте + внутренние области континента + detail), яркость суши
//     варьируется te и detail (аналог 0.55*green + 0.45*te + 0.5*detail);
//     полярные шапки ice_color добавлены по широте (ice_latitude), в
//     референсе их не было;
//   - освещение (порт нижней части doit):
//         dif    = max(dot(world_normal, sun), 0)      (ref: max(nor.x*2 + nor.z, 0))
//         albedo *= ambient + diffuse * dif            (ref: 0.03 + 0.75*dif)
//         блик   = pow(clamp(dot(n, normalize(sun + view)), 0, 1), specular_power)
//                  * (1 - land) * (1 - ice) * (1 - облака)   (ref: (1 - te.x))
//         fre    = 1 - clamp(dot(world_normal, view), 0, 1)  (ref: 1 - clamp(nor.z, 0, 1))
//         col   += mix(dusk, day, dif) * atmosphere_strength * fre
//         col   += mix(glow_low, glow_high, dif) * atmosphere_glow_strength
//                  * pow(fre, rim_power)                (ref: 2.5 * fre^3)
//     sun_direction — направление на звезду в МИРОВЫХ координатах (как в
//     planet_surface.gdshader: normalize(starPos - planetPos)); world_normal =
//     normalize(mat3(MODEL_MATRIX) * n); view — из VIEW (view space) в мир
//     через INV_VIEW_MATRIX, как в gas_giant_planet.gdshader;
//   - финальный подъём 0.5*(col + sqrt(col)) оригинала НЕ переносится:
//     проверка кадром в Compatibility/ANGLE показала, что ALBEDO и цветовые
//     uniform-ы (в т. ч. с hint source_color) идут на экран практически «как
//     есть» (ALBEDO 0.5 → ~0.5 в кадре), а не линеаризуются/гаммируются
//     движком. Поэтому все цвета и свет подобраны сразу в display-referred
//     шкале по фактическому кадру; ручная гамма не нужна и вымыла бы картинку;
//   - фон звёзд, орбита камеры, iTime / iMouse / iResolution, петля
//     суперсэмплинга — обязанности сцены, не материала.
//
// ПОЧЕМУ unshaded: doLighting оригинала (ambient floor, диффуз, блик,
// терминатор, френелевская кайма) портирован целиком, поэтому материал
// самодостаточен и не зависит от OmniLight3D сцены (как gas_giant_planet);
// корректно работает в Compatibility/ANGLE и под RDP. Чтобы согласовать
// оттенок света со звездой, передавайте light_color из PlanetVisuals.Star.
//
// ПРОИЗВОДИТЕЛЬНОСТЬ: один октенный вызов = один value-noise = 8 хэшей
// ds_hash13. На пиксель: континенты min(oct+1, 4) + второй слой
// clamp(oct, 1, 3) + detail min(oct, 2) + облака min(oct+1, 4).
//   octaves = 1 →  6 вызовов (48 хэшей); octaves = 2 → 10 (80 хэшей);
//   octaves = 3 → 13 (104 хэша, по умолчанию); octaves = 4 → 13 (104 хэша).
// Считается только для пикселей сферы (cull_back + early-z). На слабом
// GPU/RDP ставьте octaves = 2.
//
// Значения по умолчанию дают голубой океан, зелёно-охристые континенты,
// белые облака, полярные шапки и голубую кайму атмосферы без текстур.
// Рисунок детерминирован seed.
// ============================================================================

// --- Планета и анимация ---
uniform float seed = 0.0;
uniform float speed : hint_range(0.0, 10.0) = 1.0;           // множитель времени (0 — статичная планета)
uniform float drift_speed : hint_range(-0.5, 0.5) = 0.03;    // вращение поверхности, оборотов/с (ref: 0.03*iTime)
uniform int octaves : hint_range(1, 4) = 3;                  // октавы FBM: качество ↔ цена

// --- Поверхность ---
uniform float sea_level : hint_range(0.2, 0.8) = 0.55;       // порог суши по te (0..1); больше — меньше суши
uniform vec3 ocean_color : source_color = vec3(0.20, 0.30, 0.40);   // глубокий океан (ref: vec3(0.2, 0.3, 0.4))
uniform vec3 shallow_color : source_color = vec3(0.12, 0.42, 0.50); // мелководье у берегов
uniform vec3 land_color_1 : source_color = vec3(0.20, 0.50, 0.10);  // зелёные равнины/леса (ref: (0.2, 0.5, 0.1))
uniform vec3 land_color_2 : source_color = vec3(0.55, 0.45, 0.25);  // сухая охра/предгорья
uniform vec3 ice_color : source_color = vec3(0.90, 0.94, 0.99);     // полярные шапки (добавлено к ref)
uniform float ice_latitude : hint_range(0.5, 1.0) = 0.88;    // |n.y| начала шапок (0.88 ≈ 62° широты; 1.0 — выкл.)

// --- Облака ---
uniform vec3 cloud_color : source_color = vec3(0.90, 0.90, 0.90);   // ref: vec3(0.9)
uniform float cloud_amount : hint_range(0.0, 1.0) = 0.85;    // доля перекрытия (ref: 0.75)
uniform float clouds_speed : hint_range(-0.2, 0.2) = -0.012; // доп. дрейф облаков относительно поверхности, оборотов/с
uniform float cloud_threshold : hint_range(0.3, 0.8) = 0.55; // нижняя граница маски (ref: 0.55); верх = порог + 0.09

// --- Свет и атмосфера ---
uniform vec3 sun_direction = vec3(0.0, 0.0, 1.0);            // МИРОВОЕ направление на звезду (как в planet_surface)
uniform vec3 sun2_direction = vec3(0.0, 0.0, -1.0);          // второе солнце (кратные системы), МИРОВОЕ направление
uniform float sun2_strength : hint_range(0.0, 2.0) = 0.0;    // 0 — второе солнце выключено
uniform vec3 sun2_color : source_color = vec3(1.0, 1.0, 1.0); // цвет второго солнца
uniform vec3 light_color : source_color = vec3(1.0, 1.0, 1.0);      // оттенок света звезды
uniform float light_energy : hint_range(0.0, 4.0) = 1.0;     // относительная энергия звезды
uniform float ambient : hint_range(0.0, 0.5) = 0.03;         // подсветка ночной стороны (ref: 0.03)
uniform float terminator_softness : hint_range(0.25, 3.0) = 1.0; // >1 — широкий терминатор (LowSpec)
uniform float diffuse : hint_range(0.0, 2.0) = 0.75;         // сила диффуза (ref: 0.75)
uniform float specular_power : hint_range(4.0, 256.0) = 64.0; // степень блика океана (ref: 64.0)
uniform float specular_strength : hint_range(0.0, 4.0) = 1.0; // яркость блика океана (ref: 1.0)
uniform vec3 atmosphere_day_color : source_color = vec3(0.40, 0.70, 1.00);   // дневная кайма (ref: 0.4, 0.7, 1.0)
uniform vec3 atmosphere_dusk_color : source_color = vec3(0.20, 0.10, 0.05);  // закатная кайма (ref: 0.20, 0.10, 0.05)
uniform float atmosphere_strength : hint_range(0.0, 2.0) = 0.30;             // сила каймы (ref: 0.3*fre)
uniform vec3 atmosphere_glow_low_color : source_color = vec3(0.02, 0.10, 0.20);   // ночное свечение (ref: 0.02, 0.10, 0.20)
uniform vec3 atmosphere_glow_high_color : source_color = vec3(0.70, 0.90, 1.00);  // дневное свечение (ref: 0.7, 0.9, 1.0)
uniform float atmosphere_glow_strength : hint_range(0.0, 8.0) = 2.50;        // сила свечения (ref: 2.5)
uniform float rim_power : hint_range(1.0, 6.0) = 3.0;                        // степень свечения (ref: fre^3)

varying vec3 object_pos;

const int EL_MAX_OCTAVES = 4;

// Value-noise 3D, замкнутый по оси X с периодом period_x ячеек (целое ≥ 1):
// p.x — долгота в ячейках, p.y — широта в ячейках, p.z — слой/сид.
// Замыкание mod(i.x, period_x) даёт бесшовность на меридиане lon = ±π
// (см. шапку файла). 8 хэшей ds_hash13 на вызов, без тригонометрии.
float earth_noise_lon(vec3 p, float period_x)
{
    vec3 i = floor(p);
    vec3 f = fract(p);
    f = f * f * (3.0 - (2.0 * f));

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

// FBM по паре (долгота, v), где v — как uv.y референса ([0, 0.5]).
// lon — доля оборота (любое число: шум периодичен с периодом 1 по lon).
// cells_lon округляется до целого числа ячеек на оборот (нижняя октава),
// cells_y — число ячеек по v. Октавы удваивают частоту (2.0), поэтому период
// по долготе удваивается вместе с ней и остаётся целым. Вес первой октавы
// amp0, каждой следующей — в decay раз меньше; веса нормируются на сумму
// использованных → результат в [0, 1]. Пологий decay (0.67–0.80 вместо 0.5)
// для континентов/облаков нужен, чтобы среднее поля по сфере и форма берегов
// почти не зависели от seed (иначе одна грубая октава делает планету то
// сплошь сушей, то сплошь океаном, а берега — гладкими овалами).
float earth_fbm(float lon, float y, float cells_lon, float cells_y, float s, int oct, float amp0, float decay)
{
    float period = max(floor(cells_lon + 0.5), 1.0);
    vec2 q = vec2(lon * period, y * cells_y);
    float value = 0.0;
    float amp = amp0;
    float norm = 0.0;

    for (int i = 0; i < EL_MAX_OCTAVES; i++)
    {
        if (i >= oct)
        {
            break;
        }

        value += amp * earth_noise_lon(vec3(q, s + (float(i) * 7.31)), period);
        q = (q * 2.0) + vec2(0.0, 13.7);
        period *= 2.0;
        norm += amp;
        amp *= decay;
    }

    return value / max(norm, 1e-4);
}

void vertex()
{
    object_pos = VERTEX;
}

void fragment()
{
    vec3 n = normalize(object_pos);
    vec3 world_normal = normalize(mat3(MODEL_MATRIX) * n);
    vec3 sun = normalize(sun_direction + vec3(1e-6));
    // VIEW в spatial-фрагменте — в view space; переводим в мир (как в gas_giant_planet).
    vec3 view_dir = normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz);

    float t = TIME * speed;

    // Сферические координаты (порт uv из doit).
    float lon = atan(n.x, n.z) / DS_TAU;
    float lat = acos(clamp(n.y, -1.0, 1.0)) / DS_PI;
    float u = lon - (drift_speed * t) + seed;
    float v = lat * 0.5;

    // Долгота в долях оборота [0, 1): сдвиг seed остаётся внутри периода и
    // на бесшовность не влияет.
    float lon01 = u + 0.5;

    // Сид для третьей координаты хэша в ограниченном диапазоне: сырой seed
    // может быть ~8000 (WorldSeed % 7919 + i*13.37), а fract(p * 0.1031)
    // при больших p теряет точность во float.
    float sid = mod(seed, 97.0);

    int oct = clamp(octaves, 1, EL_MAX_OCTAVES);
    int oct_a = min(oct + 1, EL_MAX_OCTAVES);   // 4 октавы континентов уже при octaves = 3
    int oct_b = clamp(oct, 1, 3);
    int oct_detail = min(oct, 2);
    int oct_cloud = min(oct + 1, EL_MAX_OCTAVES);   // 4 октавы облаков уже при octaves = 3

    // --- Континенты: te = fbm(0.5*uv.yx) + 0.3*fbm(2.5*uv.yx) из референса ---
    // Частоты по долготе округлены до целых ячеек на оборот ради бесшовности:
    // слой A — 6 ячеек (6, 12, 24, 48), слой B — 11 (11, 22, 44); по v — 3.5 и
    // 6.0 ячеек. Масштабы выше, чем 0.5/2.5 у текстур референса: процедурный
    // шум без запечённых деталей иначе даёт 1–2 гигантских пятна на планету.
    // Пологие веса (decay 0.80/0.667) дают изрезанные фрактальные берега.
    float fa = earth_fbm(lon01, v, 6.0, 3.5, (sid * 1.37) + 3.1, oct_a, 0.34, 0.80);
    float fb = earth_fbm(lon01, v, 11.0, 6.0, (sid * 1.37) + 47.9, oct_b, 0.60, 0.667);
    float te = (fa + (0.35 * fb)) / 1.35;   // [0, 1], среднее ≈ 0.52

    // Маска суши (ref: smoothstep(0.45, 0.5, te.x)). У нас te нормирован и
    // центрирован около 0.5, поэтому порог sea_level = 0.55 даёт в среднем
    // ~35 % суши (разброс по seed ≈ 20–55 % — планеты-океаны и планеты-материки).
    const float sea_half = 0.022;
    float land = smoothstep(sea_level - sea_half, sea_level + sea_half, te);

    // Океан: у берега мелководье shallow_color, дальше глубокий ocean_color.
    float depth = clamp((sea_level - te) / 0.07, 0.0, 1.0);
    vec3 ocean = mix(shallow_color, ocean_color, depth);

    // --- Детальный шум (замена texture(iChannel0, 15.5*uv.yx)) ---
    float detail = earth_fbm(lon01, v, 20.0, 18.0, (sid * 2.11) + 71.3, oct_detail, 0.60, 0.667);

    // --- Суша: зелёная база + сухие биомы (по широте, рельефу и detail) ---
    // Субтропический пояс сухости: |n.y| = sin(широты) ≈ 0.42..0.57 (±25..35°).
    // Внутренние области континентов (высокое te) суше прибрежных, detail
    // дробит биомы на пятна, seed слегка меняет общую «аридность» планеты.
    float abs_y = abs(n.y);
    float desert_band = smoothstep(0.18, 0.42, abs_y) * (1.0 - smoothstep(0.56, 0.78, abs_y));
    float dry = (desert_band * 0.75)
        + (smoothstep(0.56, 0.78, te) * 0.65)
        + ((detail - 0.5) * 1.10)
        + ((fract(sid * 0.37) - 0.5) * 0.30);
    dry = clamp(dry, 0.0, 1.0);
    vec3 land_col = mix(land_color_1, land_color_2, dry);
    // Вариация яркости как в ref (0.55*green + 0.45*te + 0.5*detail):
    // светлее вглубь континента, темнее у берега, плюс мелкая рябь detail.
    land_col *= 0.72 + (0.36 * te) + (0.55 * (detail - 0.5));

    vec3 surface = mix(ocean, land_col, land);

    // --- Полярные шапки (добавлено к референсу) ---
    // Край шапок слегка «рваный» от поля континентов te. ice_latitude = 1.0
    // полностью отключает шапки.
    float ice_edge = abs_y + ((te - 0.5) * 0.10);
    float ice = smoothstep(ice_latitude, ice_latitude + 0.08, ice_edge);
    ice *= 1.0 - smoothstep(0.995, 1.0, ice_latitude);
    surface = mix(surface, ice_color, ice * 0.92);

    // --- Облака (замена texture(iChannel0, 2.0*uv)) ---
    // Свой медленный дрейф относительно поверхности (clouds_speed) и слабое
    // искажение домена полем континентов: облачные массы изгибаются и не
    // выдают регулярную решётку шума.
    float cl_lon = lon - ((drift_speed + clouds_speed) * t) + (seed * 0.73) + 0.21;
    const float cloud_warp = 0.16;
    float cl_x = (cl_lon + 0.5) + ((te - 0.5) * cloud_warp);
    float cl_y = v + ((fb - 0.5) * cloud_warp * 0.5);
    // 8 ячеек по долготе (8, 16, 32, 64) и пологие веса октав (decay 0.80)
    // дают рваные «кучевые» облака с волнистыми краями, распределённые по
    // всей планете, а не одну облачную шапку на полушарие. Контраст 1.30
    // растягивает поле относительно 0.5: у fbm разброс меньше, чем у
    // запечённой текстуры iChannel0, и без растяжения облака вырождались в
    // редкие полосы.
    float cl = earth_fbm(cl_x, cl_y, 8.0, 5.0, (sid * 3.07) + 5.7, oct_cloud, 0.36, 0.80);
    cl = ((cl - 0.5) * 1.30) + 0.5;
    // Маска как в ref: cloud_amount * smoothstep(порог, порог + 0.09, cl);
    // в ref 0.75 * smoothstep(0.55, 0.8, cl) — здесь окно уже, чтобы облака
    // читались плотными белыми пятнами с чёткими краями, а не молочной дымкой.
    float cloud_alpha = cloud_amount * smoothstep(cloud_threshold, cloud_threshold + 0.09, cl);
    surface = mix(surface, cloud_color, cloud_alpha);

    // --- Освещение (порт нижней части doit) ---
    vec3 sun2 = normalize(sun2_direction + vec3(1e-6));
    float s2 = max(sun2_strength, 0.0);
    float soft = max(terminator_softness, 0.25);
    float ndl = dot(world_normal, sun);
    float ndl2 = dot(world_normal, sun2);
    float dif = max(ndl, 0.0);
    // При terminator_softness = 1 кривая прежняя; LowSpec расширяет переход к ночи.
    float soft_mix = clamp(soft - 1.0, 0.0, 1.0);
    dif = mix(dif, (max(ndl, 0.0) * 0.75) + (smoothstep(-0.20 * soft, 0.24 * soft, ndl) * 0.25), soft_mix);
    float energy = max(light_energy, 0.0);
    float light = ambient + (diffuse * dif * energy);
    vec3 color = surface * light_color * light;
    color += surface * sun2_color * (diffuse * max(ndl2, 0.0) * s2 * energy);

    // Френель по кромке диска: ref fre = 1 - clamp(nor.z, 0, 1), где nor.z —
    // проекция нормали на направление к камере (ось Z камеры).
    float ndv = clamp(dot(world_normal, view_dir), 0.0, 1.0);
    float fre = 1.0 - ndv;

    // Блик океана: полувектор H = normalize(sun + view) (в ref — фиксированный
    // vec3(0.4, 0.3, 1.0)). Маска воды: не суша, не лёд и не плотные облака
    // (лёд и облака — добавка к ref, где маска была только (1 - te.x)).
    vec3 half_sum = sun + view_dir;
    vec3 half_dir = half_sum * inversesqrt(max(dot(half_sum, half_sum), 1e-6));
    float spe = clamp(dot(world_normal, half_dir), 0.0, 1.0);
    float water = (1.0 - land) * (1.0 - ice) * (1.0 - (cloud_alpha * 0.85));
    color += light_color * (specular_strength * water * pow(spe, specular_power));

    // Кайма атмосферы: тёплый закатный → голубой дневной оттенок по dif
    // (ref: mix(vec3(0.20,0.10,0.05), vec3(0.4,0.7,1.0), dif) * 0.3 * fre).
    vec3 rim_color = mix(atmosphere_dusk_color, atmosphere_day_color, dif);
    color += rim_color * (atmosphere_strength * fre);

    // Внешнее свечение: fre^rim_power (ref: 2.5 * fre^3), тёмно-синее ночью и
    // почти белое на дневной стороне.
    vec3 glow_color = mix(atmosphere_glow_low_color, atmosphere_glow_high_color, dif);
    color += glow_color * (atmosphere_glow_strength * pow(fre, rim_power));

    // В unshaded-режиме Compatibility/ANGLE ALBEDO идёт на экран «как есть»
    // (display-referred, см. шапку): гамма не применяется, только clamp.
    ALBEDO = clamp(color, 0.0, 1.0);
}
