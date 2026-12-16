shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled;

#include "res://assets/shaders/lib/common.gdshaderinc"

// ============================================================================
// Dark Space — «богатая» землеподобная планета с океаном, спиральными
// облаками, солнечными бликами на воде и закатным отблеском (spatial-шейдер
// для MeshInstance3D со SphereMesh; экран системы / посадка).
//
// ИСТОЧНИК: Shadertoy-подобный референс владельца проекта «rich Earth-like
// planet» (docs/ref-earthlike-rich.glsl.txt, использование разрешено).
// Оригинал — реймарч сферы планеты радиусом 1 и атмосферной оболочкой 1.05
// с полным фоном (звёзды, Млечный Путь, линзовые блики), текстурами
// iChannel0..3 (iChannel0 — карта планеты/деталей, iChannel1 — маска суши в
// канале z, iChannel2 — случайный шум, iChannel3 — детали/Млечный Путь),
// двумя солнцами, спиральными облаками Spiral(), отражениями/бликами океана,
// закатным «взглядом», ледяными шапками, френелевским рассеянием атмосферы
// и внешним свечением (outer glow).
//
// ЧТО ЗАМЕНЕНО (текстур, сэмплеров, реймарча и оболочки 1.05 нет):
//   - реймарч сферы и пересечение с оболочкой 1.05 → готовая геометрия
//     SphereMesh; нормаль в пространстве объекта n = normalize(object_pos),
//     object_pos = VERTEX (как в planet_surface.gdshader);
//   - полярные координаты как в оригинале:
//         polar.x = (atan(n.x, n.z) + π) / 2π   ∈ [0, 1)  — долгота,
//         polar.y = acos(clamp(n.y, -1, 1)) / π ∈ [0, 1]  — широта от полюса;
//     медленное вращение поверхности: lon - drift_speed * TIME * speed + seed;
//   - iChannel1 (маска суши) → 3D-FBM по направлению на сфере (earth_fbm3 по
//     ds_noise3 из common.gdshaderinc, 4 октавы) с доменным искажением:
//     два «шумовых» поворота сферы (вокруг Y и вокруг X) на угол от
//     ds_noise3. Поворот сохраняет меру сферы, поэтому доля суши не зависит
//     от силы искажения и почти не зависит от seed (~36 % при sea_level 0.54).
//     Маска: smoothstep(sea_level ± 0.018, поле) — аналог
//     pow(max(0, mask - 0.25), 0.4) * 0.75 * detailMap.x из ref;
//   - iChannel0/iChannel3 (цвет суши, detailMap) → биомы из uniform-цветов:
//     land_low (трава/лес) → land_high (высокогорье/камень) по высоте рельефа
//     и крупному шуму; desert_color (тёплая охра, в ref landColor2
//     vec3(0.8, 0.4, 0.01)) в субтропическом поясе |n.y| ≈ 0.25..0.6 и по
//     пятнам шума; мелкая светотень рельефа — 2-октавный FBM detail.
//     Океан: ocean_deep → ocean_shallow у берегов (глубина по полю суши);
//   - ледяные шапки: iceFactor = abs(normal.y^2) из ref обобщён в
//     pow(abs(n.y), ice_power) с рваным краем от поля континентов; лёд
//     подмешивается к ice_color и на суше, и (слабее) на океане;
//   - iChannel0 в Spiral() (texBlurry.x) → ds_noise3 от направления сферы;
//     сам Spiral() портирован (eo_spiral): поворот смещения вокруг центра
//     ячейки 2×2 (offset = (delta.y, -delta.x)), сила спадает к границе
//     ячейки, поэтому поле непрерывно на стыках и по долготе (период 1);
//     полярные координаты после Spiral() снова переводятся в направление на
//     сфере, а облачная плотность — 4-октавный 3D-FBM (замена texS/texFlipS).
//     cloud_coverage 0..1 задаёт порог поля: 0 — облаков нет, 0.45 — ~30 %
//     неба, 1 — сплошной покров; дрейф облаков — cloud_speed;
//   - iChannel2 (noiseNormal океана) → возмущение нормали в касательной
//     плоскости сферы: градиент 2-октавного 3D-FBM по трём выборкам (в точке
//     и со сдвигом по двум касательным), наклон нормали масштабируется
//     wave_strength; отражённый луч refl = reflect(-view, world_wave);
//   - блик солнца: в ref GetSunColorReflection даёт sunCol * min(0.2/(1-dot), …)
//     у зеркальной точки; здесь — pow(clamp(dot(refl, sun)), specular_power) с
//     Френелем (0.45 + 0.55 * fre^3), мягким тёплым ореолом и рябью от волн;
//     маска воды: не суша, не лёд, не плотные облака (в ref (1 - landMask*3.5));
//     цвет блика — тёплый light_color (в ref sunCol = (258, 208, 100)/15);
//   - второй источник (двойные звёзды): sun2_direction + sun2_strength,
//     по умолчанию выключен (sun2_strength = 0); даёт второй диффуз и второй
//     блик на воде тем же pow-законом;
//   - закатный «взгляд»: glance = saturate(dot(refl, sun) * saturate(dot(sun, view) - 0.55…))
//     (в ref saturate(dot(refNorm, sunDir) * saturate(sunDir.z - 0.65)), где
//     z — ось к камере); тёплый оранжевый отблеск на воде у скользящих углов;
//     цвет ref vec3(3.75, 0.8, 0.02) — HDR, для display-referred вывода
//     приведён к sunset_color = (1.0, 0.45, 0.08) (см. ниже);
//   - атмосфера: френелевское рассеяние у кромки диска, ref:
//     atmosphereDensity = 1.45 + normal.z, цвет (0.075, 0.35, 0.99) * 0.45;
//     здесь rim = pow(fre, rim_power) * (1.2 + 0.6 * ndv) * atmosphere_strength
//     + узкое внешнее свечение pow(fre, 5.5) * outer_glow внутри диска сферы
//     (оболочка 1.05 и объёмное рассеяние за пределами сферы не портируются —
//     это делает planet_atmosphere.gdshader, если нужен ореол);
//   - освещение: dif = max(dot(world_normal, sun), 0) с мягким терминатором
//     (85 % ламберта + 15 % сглаженной ступени у границы), ambient floor;
//     world_normal = normalize(mat3(MODEL_MATRIX) * n), sun_direction — в
//     МИРОВЫХ координатах (как в planet_surface.gdshader), view — из VIEW
//     (view space) в мир через INV_VIEW_MATRIX (как в gas_giant_planet);
//   - фон: звёзды, Млечный Путь, линзовые блики, орбита камеры и т. д. — НЕ
//     портируются (обязанности сцены/фона);
//   - финальный sqrt(finalColor) оригинала (перевод HDR → экран) НЕ
//     применяется: в Compatibility/ANGLE рендерере значения ALBEDO и цветовых
//     uniform-ов идут на экран практически «как есть» (проверено кадром:
//     ALBEDO 0.5 → ~0.5), поэтому все цвета и свет подобраны сразу в
//     display-referred шкале; ручная гамма не нужна, иначе картинка вымывается.
//
// ПОЧЕМУ unshaded: освещение, блики и атмосфера портированы целиком, материал
// самодостаточен и не зависит от OmniLight3D сцены (как gas_giant_planet);
// корректно работает в Compatibility/ANGLE и под RDP.
//
// ПРОИЗВОДИТЕЛЬНОСТЬ: один вызов ds_noise3/eo_fbm3-октавы = 8 хэшей ds_hash13.
// На пиксель (quality): искажение континентов 2 + континенты (3/4/4) +
// биом 1 + detail (1/2/2) + blur облаков 1 + облака (2/3/4) + волны 3×(1/2/2).
//   quality = 0 → 13 вызовов (104 хэша); quality = 1 → 19 (152);
//   quality = 2 → 20 (160, по умолчанию).
// Считается только для пикселей сферы (cull_back + early-z). На слабом
// GPU/RDP ставьте quality = 0 или 1.
//
// Uniforms (значения по умолчанию — землеподобная планета с голубым океаном,
// зелёно-охристыми материками, белыми спиральными облаками, шапками льда,
// тёплым солнечным бликом на воде и синей каймой атмосферы; текстур нет).
// Рисунок детерминирован seed.
// ============================================================================

// --- Планета и анимация ---
uniform float seed = 0.0;
uniform float speed : hint_range(0.0, 10.0) = 1.0;           // множитель времени (0 — статичная планета)
uniform float drift_speed : hint_range(-0.5, 0.5) = 0.02;    // вращение поверхности, оборотов/с
uniform float cloud_speed : hint_range(-0.5, 0.5) = -0.015;  // доп. дрейф облаков относительно поверхности, оборотов/с
uniform int quality : hint_range(0, 2) = 2;                  // 0 — экономно, 1 — средне, 2 — максимум октав

// --- Суша и океан ---
uniform float sea_level : hint_range(0.3, 0.7) = 0.54;       // порог суши по полю FBM; больше — меньше суши
uniform float land_frequency : hint_range(0.5, 6.0) = 1.9;   // частота 3D-FBM континентов (больше — мельче материки)
uniform float land_warp : hint_range(0.0, 2.0) = 0.9;        // сила доменного искажения континентов (рад поворота)
uniform vec3 ocean_deep : source_color = vec3(0.02, 0.10, 0.26);     // глубокий океан
uniform vec3 ocean_shallow : source_color = vec3(0.05, 0.38, 0.52);  // мелководье у берегов
uniform vec3 land_low : source_color = vec3(0.14, 0.46, 0.11);       // трава/лес (ref: 0.13, 0.65, 0.01)
uniform vec3 land_high : source_color = vec3(0.38, 0.38, 0.24);      // высокогорье/камень
uniform vec3 desert_color : source_color = vec3(0.74, 0.56, 0.30);   // пустыни/сухие плато (ref landColor2: 0.8, 0.4, 0.01)
uniform vec3 ice_color : source_color = vec3(0.95, 0.97, 1.00);      // лёд/снег (ref: vec3(7) → белый)
uniform float ice_power : hint_range(1.0, 16.0) = 5.0;       // степень pow(abs(n.y), ice_power) для шапок

// --- Облака ---
uniform vec3 cloud_color : source_color = vec3(0.95, 0.96, 0.98);    // цвет облаков
uniform float cloud_coverage : hint_range(0.0, 1.0) = 0.45;  // покрытие: 0 — нет, 0.45 — ~30 %, 1 — сплошь
uniform float cloud_twist : hint_range(0.0, 3.0) = 1.1;      // сила закрутки Spiral() (ref: 1.1 * texBlurry.x)

// --- Свет ---
uniform vec3 sun_direction = vec3(0.0, 0.0, 1.0);            // МИРОВОЕ направление на звезду (как в planet_surface)
uniform vec3 sun2_direction = vec3(0.0, 0.0, -1.0);          // второе солнце (двойные системы), МИРОВОЕ направление
uniform float sun2_strength : hint_range(0.0, 2.0) = 0.0;    // 0 — второе солнце выключено
uniform vec3 sun2_color : source_color = vec3(1.0, 1.0, 1.0); // цвет второго солнца (RenderLightPlan)
uniform vec3 light_color : source_color = vec3(1.00, 0.94, 0.84);    // тёплый цвет света (ref sunCol тёплый)
uniform float light_energy : hint_range(0.0, 4.0) = 1.0;     // относительная энергия звезды (RenderLightPlan)
uniform float ambient : hint_range(0.0, 0.5) = 0.05;         // ambient floor (ночная сторона)
uniform float terminator_softness : hint_range(0.25, 3.0) = 1.0; // >1 — широкий терминатор (LowSpec)
uniform float diffuse : hint_range(0.0, 2.0) = 0.95;         // сила диффузного света

// --- Океан: волны, блики, закатный отблеск ---
uniform float wave_scale : hint_range(1.0, 40.0) = 10.0;     // частота волнового FBM (рябь нормалей)
uniform float wave_strength : hint_range(0.0, 4.0) = 1.6;    // сила возмущения нормали океана (0 — зеркальный шар)
uniform float specular_power : hint_range(4.0, 512.0) = 96.0; // степень блика (резкость солнечной дорожки)
uniform float specular_strength : hint_range(0.0, 4.0) = 1.8; // яркость блика океана
uniform vec3 sunset_color : source_color = vec3(1.00, 0.45, 0.08);   // закатный отблеск (ref HDR: 3.75, 0.8, 0.02)
uniform float sunset_strength : hint_range(0.0, 3.0) = 0.9;  // сила закатного отблеска на воде

// --- Атмосфера ---
uniform vec3 atmosphere_color : source_color = vec3(0.075, 0.35, 0.99); // цвет рассеяния (как в ref)
uniform float atmosphere_strength : hint_range(0.0, 2.0) = 0.45;        // ref: * 0.45
uniform float rim_power : hint_range(1.0, 6.0) = 2.4;                   // степень френелевской каймы
uniform float outer_glow : hint_range(0.0, 4.0) = 1.0;                  // узкое свечение у лимба (внутри диска)

varying vec3 object_pos;

const int EO_MAX_OCTAVES = 4;

// 3D-FBM по value-noise ds_noise3 (8 хэшей на октаву, без тригонометрии).
// Веса 0.5, 0.25, 0.125, 0.0625 нормируются на сумму использованных октав →
// результат в [0, 1], среднее ≈ 0.5. Частота октав ×2.03, сдвиги 17.3/9.1/5.7
// разводят решётки октав. Используется на направлении сферы, поэтому швов по
// долготе и полюсов нет (в отличие от 2D-развёртки).
float eo_fbm3(vec3 p, int oct)
{
    float value = 0.0;
    float amp = 0.5;
    float norm = 0.0;

    for (int i = 0; i < EO_MAX_OCTAVES; i++)
    {
        if (i >= oct)
        {
            break;
        }

        value += amp * ds_noise3(p);
        p = (p * 2.03) + vec3(17.3, 9.1, 5.7);
        norm += amp;
        amp *= 0.5;
    }

    return value / max(norm, 1e-4);
}

// Порт Spiral(uv) из референса. В каждой из reps×reps ячеек точка смещается
// по касательной (поворот delta на 90°: (delta.y, -delta.x)); вес blend =
// pow(clamp((0.5 - dist) * 2, 0, 1), 1.5) обращается в 0 на границе ячейки,
// поэтому поле непрерывно на стыках ячеек и периодично по долготе (период 1
// по uv.x). twist = 1.1 * blur из оригинала (blur — низкочастотный шум).
vec2 eo_spiral(vec2 uv, float twist)
{
    const float reps = 2.0;
    vec2 cell = fract(uv * reps);
    vec2 delta = cell - 0.5;
    float dist = length(delta);
    vec2 offset = vec2(delta.y, -delta.x);
    float blend = clamp((0.5 - dist) * 2.0, 0.0, 1.0);
    blend = pow(blend, 1.5);
    return uv + (offset * blend * twist);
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
    vec3 sun2 = normalize(sun2_direction + vec3(1e-6));
    // VIEW в spatial-фрагменте — в view space; переводим в мир (как в gas_giant_planet).
    vec3 view_dir = normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz);

    float t = TIME * speed;
    float abs_y = abs(n.y);

    // Полярные координаты (порт polar из референса):
    // lon ∈ [0, 1) — долгота (0 на +Z, растёт к +X), lat ∈ [0, 1] — от северного полюса.
    float lon = atan(n.x, n.z) / DS_TAU + 0.5;
    float lat = acos(clamp(n.y, -1.0, 1.0)) / DS_PI;

    // Вращение поверхности: lon - drift_speed * t + seed (seed — фаза вращения).
    float lon_rot = lon - (drift_speed * t) + seed;

    // Сид для 3D-хэшей в ограниченном диапазоне: сырой seed может быть ~8000
    // (WorldSeed % 7919 + i*13.37), а fract(p * 0.1031) теряет точность.
    float sid = mod(seed, 97.0);

    // Октавы по quality (см. таблицу стоимости в шапке).
    int q = clamp(quality, 0, 2);
    int oct_land = (q == 0) ? 3 : 4;
    int oct_detail = (q == 0) ? 1 : 2;
    int oct_cloud = 2 + q;
    int oct_wave = (q == 0) ? 1 : 2;

    // --- Континенты: 3D-FBM по искажённому направлению (замена iChannel1) ---
    // Доменное искажение — два «шумовых» поворота сферы: wa вокруг Y, wb
    // вокруг X. Поворот сохраняет меру, поэтому доля суши задаётся только
    // sea_level, а берега становятся извилистыми; seed сдвигает и решётки
    // шума, и узор искажения.
    float wa = (ds_noise3((n * 1.6) + vec3((sid * 1.31) + 3.1, 7.7, 1.9)) - 0.5) * land_warp;
    float wb = (ds_noise3((n * 2.3) + vec3(5.3, (sid * 2.17) + 11.9, 8.1)) - 0.5) * (land_warp * 0.6);
    vec3 qd = n;
    float ca = cos(wa);
    float sa = sin(wa);
    qd = vec3((ca * qd.x) + (sa * qd.z), qd.y, (ca * qd.z) - (sa * qd.x));
    float cb = cos(wb);
    float sb = sin(wb);
    qd = vec3(qd.x, (cb * qd.y) - (sb * qd.z), (sb * qd.y) + (cb * qd.z));

    float land_field = eo_fbm3(
        (qd * land_frequency) + vec3(sid * 0.91, sid * 1.27, sid * 0.53), oct_land);

    // Маска суши и высота над уровнем моря (0 у берега → 1 на пиках).
    const float land_soft = 0.018;
    float land = smoothstep(sea_level - land_soft, sea_level + land_soft, land_field);
    float elevation = clamp((land_field - sea_level) / max(1.0 - sea_level, 1e-3), 0.0, 1.0);

    // Океан: глубокий ocean_deep → мелководье ocean_shallow у самого берега.
    float depth = clamp((sea_level - land_field) / 0.085, 0.0, 1.0);
    vec3 ocean = mix(ocean_shallow, ocean_deep, smoothstep(0.0, 1.0, depth));

    // --- Детальный шум суши (замена detailMap.x из iChannel3) ---
    float detail = eo_fbm3(
        (n * 13.0) + vec3((sid * 0.71) + 21.3, 4.9, (sid * 1.11) + 15.1), oct_detail);

    // --- Биомы суши: трава/лес → высокогорье/камень, пустыни по широте ---
    // Субтропический пояс сухости: |n.y| = sin(широты) ≈ 0.25..0.6 (±15..37°).
    // Крупный шум (biome) дробит пояса на пятна и меняет границу лес/камень;
    // высокие внутренние области (elevation) уходят в камень раньше пустынь.
    float biome = ds_noise3((n * 3.3) + vec3((sid * 1.73) + 40.1, 2.3, (sid * 0.63) + 9.7)) - 0.5;
    float subtropic = smoothstep(0.08, 0.34, abs_y) * (1.0 - smoothstep(0.52, 0.78, abs_y));
    float dryness = clamp(
        (subtropic * 0.85) + (biome * 1.2) + (smoothstep(0.58, 0.78, land_field) * 0.30), 0.0, 1.0);
    vec3 land_col = mix(land_low, land_high,
        smoothstep(0.18, 0.78, (elevation * 0.85) + (biome * 0.6) + 0.10));
    land_col = mix(land_col, desert_color, dryness * (1.0 - smoothstep(0.55, 0.88, elevation)));
    // Мелкая светотень рельефа и лёгкое высветление вершин.
    land_col *= 0.80 + (0.38 * detail) + (0.12 * elevation);

    vec3 surface = mix(ocean, land_col, land);

    // --- Полярные шапки ---
    // iceFactor = abs(normal.y^2) из ref обобщён в pow(abs(n.y), ice_power):
    // у полюса → 1, к экватору быстро → 0. Край «рваный» от поля континентов;
    // на океане лёд слабее (0.72), на суше плотный (1.0).
    float ice_raw = pow(abs_y, ice_power) * (1.0 + ((land_field - 0.5) * 0.8));
    float ice = smoothstep(0.32, 0.80, ice_raw);
    surface = mix(surface, ice_color, ice * mix(0.72, 1.0, land));

    // --- Облака: Spiral() + 3D-FBM (замена texS/texFlipS из iChannel0) ---
    // Долгота облаков = lon - (drift_speed + cloud_speed) * t + seed * 0.37:
    // облака вращаются вместе с планетой и медленно плывут относительно неё.
    float cl_lon = lon - ((drift_speed + cloud_speed) * t) + (seed * 0.37);
    vec2 cuv = vec2(cl_lon, lat);
    // Низкочастотный «завихритель» (ref: texBlurry.x): 0..1, им масштабируется twist.
    float blur = ds_noise3((n * 1.9) + vec3((sid * 1.19) + 7.3, 3.1, 5.5));
    vec2 suv = eo_spiral(cuv, cloud_twist * (0.35 + (0.65 * blur)));
    // Искажённые полярные координаты → снова направление на сфере (3D-FBM
    // не имеет швов и полюсных артефактов).
    float slon = (suv.x - 0.5) * DS_TAU;
    float slat = clamp(suv.y, 0.0, 1.0) * DS_PI;
    vec3 cdir = vec3(sin(slat) * sin(slon), cos(slat), sin(slat) * cos(slon));
    float cl = eo_fbm3(
        (cdir * 2.4) + vec3((sid * 0.83) + 13.7, (sid * 1.47) + 6.1, 2.9), oct_cloud);
    // cloud_coverage 0..1 → порог поля: 0.85 (облаков нет) … 0.20 (сплошь).
    // Окно 0.09 даёт плотные белые ядра с чёткими краями. При 0 — выключено.
    float cloud_th = mix(0.85, 0.20, clamp(cloud_coverage, 0.0, 1.0));
    float cloud = smoothstep(cloud_th - 0.09, cloud_th + 0.09, cl);
    cloud *= smoothstep(0.0, 0.06, cloud_coverage);
    surface = mix(surface, cloud_color, cloud * 0.94);

    // --- Нормаль океана: возмущение в касательной плоскости сферы ---
    // Замена noiseNormal из iChannel2: градиент волнового FBM по трём
    // выборкам (в точке n и со сдвигом 0.35 по касательным t1, t2).
    vec3 up = (abs_y > 0.98) ? vec3(1.0, 0.0, 0.0) : vec3(0.0, 1.0, 0.0);
    vec3 t1 = normalize(cross(up, n));
    vec3 t2 = cross(n, t1);
    vec3 wp = (n * wave_scale) + vec3((sid * 1.9) + 31.7, (sid * 0.7) + 12.3, 5.9);
    float w0 = eo_fbm3(wp, oct_wave);
    float w1 = eo_fbm3(wp + (t1 * 0.35), oct_wave);
    float w2 = eo_fbm3(wp + (t2 * 0.35), oct_wave);
    vec3 wave_n = normalize(n - (((w1 - w0) * t1) + ((w2 - w0) * t2)) * wave_strength);
    vec3 world_wave = normalize(mat3(MODEL_MATRIX) * wave_n);

    // --- Свет: солнце 1 и опциональное солнце 2 (двойные системы) ---
    float ndl = dot(world_normal, sun);
    float s2 = max(sun2_strength, 0.0);
    float ndl2 = dot(world_normal, sun2);
    // Мягкий терминатор: 85 % ламберта + 15 % сглаженной ступени у границы.
    // terminator_softness > 1 расширяет переход для LowSpec (один источник, без второго солнца).
    float soft = max(terminator_softness, 0.25);
    float dif = (max(ndl, 0.0) * 0.85) + (smoothstep(-0.18 * soft, 0.22 * soft, ndl) * 0.15);
    float dif2 = ((max(ndl2, 0.0) * 0.85) + (smoothstep(-0.18 * soft, 0.22 * soft, ndl2) * 0.15)) * s2;
    float energy = max(light_energy, 0.0);
    float light = ambient + (diffuse * dif * energy);
    vec3 color = surface * light_color * light;
    color += surface * sun2_color * (diffuse * dif2 * energy);

    // --- Отражения и блики океана ---
    float ndv = clamp(dot(world_normal, view_dir), 0.0, 1.0);
    float fres = 1.0 - ndv;
    vec3 refl = reflect(-view_dir, world_wave);

    // Маска воды: не суша, не лёд и не плотные облака (ref: 1 - saturate(landMask * 3.5)).
    float water = (1.0 - land) * (1.0 - (ice * 0.85)) * (1.0 - (cloud * 0.90));

    // Солнечный блик: отражённый луч против направления на солнце.
    // Резкое ядро pow(r, specular_power) усиливается к скользящим углам
    // Френелем (0.45 + 0.55 * fre^3), плюс широкий тёплый ореол (10 %).
    // У самого терминатора блик гаснет (smoothstep по ndl).
    float r1 = clamp(dot(refl, sun), 0.0, 1.0);
    float fres_gain = 0.45 + (0.55 * pow(fres, 3.0));
    float halo_pow = max(specular_power * 0.12, 2.0);
    float glint = (pow(r1, specular_power) * fres_gain) + (pow(r1, halo_pow) * 0.10);
    glint *= smoothstep(-0.08, 0.08, ndl);
    color += light_color * (specular_strength * water * glint);

    // Второе солнце: такой же блик, масштабированный sun2_strength (0 — выкл.).
    if (s2 > 0.001)
    {
        float r2 = clamp(dot(refl, sun2), 0.0, 1.0);
        float glint2 = (pow(r2, specular_power) * fres_gain) + (pow(r2, halo_pow) * 0.10);
        glint2 *= smoothstep(-0.08, 0.08, ndl2);
        color += sun2_color * (specular_strength * s2 * water * glint2);
    }

    // «Закатный взгляд» (ref: glance = saturate(dot(refNorm, sunDir) * saturate(sunDir.z - 0.65))):
    // тёплый оранжевый отблеск на воде, когда отражённый луч смотрит на
    // солнце, а солнце — со стороны камеры (dot(sun, view) > 0.55); у
    // скользящих углов вклад растёт (0.35 + 0.65 * fre). Цвет ref
    // vec3(3.75, 0.8, 0.02) — HDR, здесь display-referred sunset_color.
    float sun_front = clamp((dot(sun, view_dir) - 0.55) / 0.45, 0.0, 1.0);
    float glance = clamp(r1 * 1.25, 0.0, 1.0) * (sun_front * sun_front) * (0.35 + (0.65 * fres));
    color += sunset_color * (sunset_strength * water * glance);

    // --- Атмосфера: френелевское рассеяние у кромки диска ---
    // ref: atmosphereDensity = 1.45 + normal.z (normal.z = ndv), цвет
    // (0.075, 0.35, 0.99) * 0.45. Днём кайма ярче, на ночной стороне тусклее.
    float day = smoothstep(-0.22 * soft, 0.30 * soft, ndl + (max(ndl2, 0.0) * 0.5 * s2));
    vec3 atmo = atmosphere_color * atmosphere_strength;
    float rim = pow(fres, rim_power) * (1.20 + (0.60 * ndv));
    color += atmo * rim * (0.30 + (0.70 * day));
    // Внешнее свечение (outer glow из ref) — только внутри диска сферы:
    // узкая яркая кайма у самого лимба, днём сильнее.
    color += atmo * (outer_glow * pow(fres, 5.5) * (0.20 + (0.80 * day)));

    // ALBEDO в unshaded-режиме идёт на экран напрямую (display-referred,
    // см. шапку): ручная гамма/sqrt не применяется, только ограничение [0, 1].
    ALBEDO = clamp(color, 0.0, 1.0);
}
