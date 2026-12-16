shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled;

#include "res://assets/shaders/lib/common.gdshaderinc"

// ============================================================================
// Dark Space — процедурная «кипящая» вулканическая планета (spatial, SphereMesh).
//
// ИСТОЧНИК: референс владельца проекта «Boiling / lava planet» для очень
// горячих планет рядом со звездой (docs/ref-boiling-planet.glsl.txt,
// использование разрешено). Оригинал — полноэкранный реймарч сферы за 250
// шагов: запечённые карты высот/цвета iChannel0/1, смещённая поверхность,
// объёмное свечение glow += pow(p, p+7) * square(square(1-k)) * 25 внутри
// сферы, свет w_i/B_i, внутренняя кайма-атмосфера, фон звёзд/туманности и
// блик звезды, в конце sqrt(L_o).
//
// ЧТО ЗАМЕНЕНО (текстур, сэмплеров и реймарча нет):
//   - реймарч 250 шагов и карты высот → готовая геометрия SphereMesh;
//     нормаль в пространстве объекта n = normalize(object_pos), где
//     object_pos = VERTEX (как в planet_surface.gdshader). Мировая нормаль —
//     normalize(mat3(MODEL_MATRIX) * n), sun_direction — МИРОВОЕ направление
//     на звезду, view — направление из точки на камеру, переведённое из
//     view-space (VIEW) в мир через INV_VIEW_MATRIX (конвенция
//     gas_giant_planet.gdshader);
//   - iChannel0/iChannel1 (запечённые карты высот и цвета) → процедурный шум
//     прямо в шейдере, в 3D по направлению на сфере (швов по долготе нет):
//       * domain-warped FBM (3 поля искажения + основное поле) — «моря»
//         магмы там, где основное поле ниже lava_threshold;
//       * гребневый (ridged) FBM — пики на изолиниях шума образуют сеть
//         светящихся трещин между охлаждёнными плитами базальта;
//       * мелкий FBM — зерно коры;
//     рисунок детерминирован seed;
//   - объёмное горячее гало оригинала → эмиссия расплавленных зон с
//     градиентом lava_dark → lava_mid → lava_hot и профилем яркости от
//     тёмно-красной кромки к жёлто-белому ядру (glow_strength * heat *
//     emission_strength) + лимбовое свечение раскалённой атмосферы
//     rim_color * rim_strength * pow(1 - ndv, rim_power);
//   - свет оригинала (material * (max(dot(normal, sunDir)+0.1, 0)*4 + ...))
//     → ламберт на тёмной коре (днём видна порода, на ночной стороне —
//     только светящиеся трещины) плюс небольшой ambient; сама лава светится
//     и на ночной стороне;
//   - фон звёзд/туманности, орбита камеры, блик звезды, iTime/iMouse/
//     iResolution — обязанности сцены и фона, а не материала: шейдер не
//     рисует ничего вне сферы;
//   - финальный sqrt(L_o) оригинала не переносится: в Godot spatial ALBEDO
//     задаётся в линейном пространстве (цвета с source_color тоже приходят
//     линеаризованными), а перевод в sRGB делает рендерер; ручная гамма
//     здесь вымыла бы картинку;
//   - анимация: iTime → TIME * speed * flow_speed. Поля искажения и основное
//     поле плывут с разными векторами адвекции, поэтому магма медленно
//     «кипит» и перемешивается, а не просто едет по сфере.
//
// ЧТО СОХРАНЕНО ИЗ ИДЕИ ОРИГИНАЛА: очень горячая планета с тёмной корой и
// раскалёнными недрами; градиент жёлто-белое ядро → оранжевый → тёмно-красный;
// свечение видно на ночной стороне; тёплый лимб; детерминизм по seed;
// отсутствие текстур.
//
// ПОЧЕМУ unshaded: материал сам считает эмиссию лавы, ламберт коры и лимб,
// поэтому не зависит от источников света сцены и одинаково работает в
// Compatibility/ANGLE под RDP. Цвет света можно брать из PlanetVisuals.Star.
//
// ПРОИЗВОДИТЕЛЬНОСТЬ: один вызов boil_fbm/boil_ridged = octaves итераций
// ds_noise3 (по 8 хэшей ds_hash13). На пиксель приходится 6 вызовов FBM:
//   3 × warp (min(octaves, 2) октавы) + основа (octaves) + трещины (octaves)
//   + зерно коры (min(octaves, 2)).
//   octaves = 3 (по умолчанию): 3*2 + 3 + 3 + 2 = 14 ds_noise3 = 112 хэшей;
//   octaves = 4 (максимум):      3*2 + 4 + 4 + 2 = 16 ds_noise3 = 128 хэшей;
//   octaves = 2 (эконом):        3*2 + 2 + 2 + 2 = 12 ds_noise3 = 96 хэшей;
//   octaves = 1:                 3*1 + 1 + 1 + 1 = 6  ds_noise3 = 48 хэшей.
// Это на порядки дешевле 250 шагов реймарча с 6-октавными fbm3/5/6.
// Считаются только пиксели сферы (cull_back + early-z), фон не затрагивается.
// На слабом GPU/RDP ставьте octaves = 2.
//
// Значения по умолчанию дают тёмные плиты базальта, сеть светящихся трещин и
// озёра магмы с жёлто-белыми ядрами и оранжево-красный лимб.
// ============================================================================

// --- Анимация и качество ---
uniform float seed = 0.0;
uniform float speed : hint_range(0.0, 10.0) = 1.0;         // глобальный множитель времени (0 — статика)
uniform float flow_speed : hint_range(0.0, 4.0) = 1.0;     // скорость кипения/адвекции магмы
uniform float surface_scale : hint_range(0.5, 8.0) = 2.2;  // масштаб рисунка на сфере (больше — мельче)
uniform float warp_strength : hint_range(0.0, 3.0) = 1.2;  // сила доменного искажения (завихрения)
uniform int octaves : hint_range(1, 4) = 3;                // октавы FBM: качество ↔ цена

// --- Кора ---
uniform vec3 crust_color : source_color = vec3(0.08, 0.06, 0.05);   // остывший базальт в толще плит
uniform vec3 rock_color : source_color = vec3(0.22, 0.12, 0.08);    // прогретая порода у трещин

// --- Лава ---
uniform vec3 lava_dark : source_color = vec3(0.60, 0.05, 0.00);     // тёмно-красная кромка расплава
uniform vec3 lava_mid : source_color = vec3(1.00, 0.30, 0.02);      // оранжевая середина
uniform vec3 lava_hot : source_color = vec3(1.00, 0.85, 0.35);      // жёлто-белое ядро
uniform float lava_threshold : hint_range(0.2, 0.8) = 0.39;         // порог «моря» магмы (ниже — горячее)
uniform float lava_softness : hint_range(0.005, 0.15) = 0.028;      // мягкость кромки расплава
uniform float glow_strength : hint_range(0.0, 8.0) = 2.2;           // множитель эмиссии лавы
uniform float heat : hint_range(0.0, 2.0) = 1.0;                    // общая «температура» свечения
uniform float emission_strength : hint_range(0.0, 4.0) = 1.0;       // доп. множитель (затухание/вспышка)

// --- Атмосфера / лимб ---
uniform vec3 rim_color : source_color = vec3(1.0, 0.28, 0.05);
uniform float rim_power : hint_range(0.5, 8.0) = 3.0;
uniform float rim_strength : hint_range(0.0, 4.0) = 1.3;

// --- Свет звезды ---
uniform vec3 sun_direction = vec3(0.0, 0.0, 1.0);                    // МИРОВОЕ направление на звезду
uniform vec3 sun2_direction = vec3(0.0, 0.0, -1.0);                  // второе солнце (кратные системы)
uniform float sun2_strength : hint_range(0.0, 2.0) = 0.0;            // 0 — второе солнце выключено
uniform vec3 sun2_color : source_color = vec3(1.0, 1.0, 1.0);        // цвет второго солнца
uniform vec3 light_color : source_color = vec3(1.0, 0.92, 0.80);     // оттенок света звезды
uniform float light_energy : hint_range(0.0, 4.0) = 1.0;             // относительная энергия звезды
uniform float ambient : hint_range(0.0, 0.5) = 0.06;                 // подсветка ночной коры
uniform float terminator_softness : hint_range(0.25, 3.0) = 1.0;     // >1 — широкий терминатор (LowSpec)

varying vec3 object_pos;

const int BOIL_MAX_OCTAVES = 4;

// FBM из octaves октав (1..4), нормированный в [0, 1] (среднее ≈ 0.5).
// Множитель 2.03 и сдвиги на октаву расходятся, чтобы решётки не совпадали.
float boil_fbm(vec3 p, int oct)
{
    float value = 0.0;
    float amp = 0.5;
    float norm = 0.0;
    for (int i = 0; i < BOIL_MAX_OCTAVES; i++)
    {
        if (i >= oct)
        {
            break;
        }

        value += amp * ds_noise3(p);
        norm += amp;
        p = (p * 2.03) + vec3(17.3, 5.1, 9.7);
        amp *= 0.5;
    }

    return value / max(norm, 1e-4);
}

// Гребневый FBM (1 - |2n - 1|)^2: максимум на изолиниях шума n ≈ 0.5.
// В сумме даёт сеть тонких извилистых «хребтов» — трещин между плитами.
float boil_ridged(vec3 p, int oct)
{
    float value = 0.0;
    float amp = 0.5;
    float norm = 0.0;
    for (int i = 0; i < BOIL_MAX_OCTAVES; i++)
    {
        if (i >= oct)
        {
            break;
        }

        float n = 1.0 - abs((ds_noise3(p) * 2.0) - 1.0);
        value += amp * n * n;
        norm += amp;
        p = (p * 2.07) + vec3(3.7, 13.1, 9.3);
        amp *= 0.5;
    }

    return value / max(norm, 1e-4);
}

void vertex()
{
    // VERTEX в вершинном шейдере — в пространстве объекта (модели).
    object_pos = VERTEX;
}

void fragment()
{
    vec3 n = normalize(object_pos);
    vec3 world_normal = normalize(mat3(MODEL_MATRIX) * n);
    vec3 sun = normalize(sun_direction + vec3(1e-6));
    // VIEW в spatial-фрагменте — в view space; переводим в мир.
    vec3 view_dir = normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz);

    // Сид ограничен, чтобы fract(p * 0.1031) в хэше не терял точность на больших seed.
    float sid = mod(seed, 97.0);
    vec3 seed_offset = vec3(sid * 1.37, sid * 2.11, sid * 3.07);

    float t = TIME * speed;
    float flow_t = t * flow_speed;

    int oct = clamp(octaves, 1, BOIL_MAX_OCTAVES);
    int warp_oct = min(oct, 2);
    int grain_oct = min(oct, 2);

    // --- Координаты на сфере и общая адвекция потока ---
    vec3 p = (n * surface_scale) + seed_offset;
    vec3 flow = vec3(0.13, 0.08, 0.11) * flow_t;

    // --- Доменное искажение: три поля FBM, плывущие с разной скоростью ---
    // Разные векторы адвекции у warp-полей и у основного поля дают медленное
    // перемешивание («кипение»), а не жёсткий снос рисунка по сфере.
    vec3 w1 = p + vec3(flow_t * 0.23, flow_t * 0.11, -flow_t * 0.17);
    vec3 w2 = p.yzx + vec3(-flow_t * 0.13, flow_t * 0.21, flow_t * 0.09);
    vec3 w3 = p.zxy + vec3(flow_t * 0.15, -flow_t * 0.16, flow_t * 0.19);
    float wx = boil_fbm(w1 + vec3(1.7, 9.2, 3.8), warp_oct);
    float wy = boil_fbm(w2 + vec3(8.3, 2.6, 5.1), warp_oct);
    float wz = boil_fbm(w3 + vec3(4.4, 7.9, 1.2), warp_oct);
    vec3 warp_vec = (vec3(wx, wy, wz) - 0.5) * (2.0 * warp_strength);

    vec3 q = p + warp_vec + flow;

    // --- Основное поле: «моря» магмы (низкие значения FBM) ---
    float base = boil_fbm(q + vec3(3.1, 7.7, 1.3), oct);

    // --- Поле трещин: гребни ridged-FBM на изолиниях шума ---
    vec3 vein_drift = vec3(-0.09, 0.06, 0.10) * flow_t;
    float ridge = boil_ridged((q * 1.8) + vec3(11.2, 4.4, 8.8) + vein_drift, oct);

    // --- Зерно коры (мелкая фактура базальта) ---
    float grain = boil_fbm((q * 5.3) + vec3(19.3, 2.7, 14.1), grain_oct);

    // --- Маски расплава ---
    float thr = clamp(lava_threshold, 0.2, 0.8);
    float soft = max(lava_softness, 0.002);

    // Глубина «озера»: 0 на кромке (base = thr + soft), 1 в горячем ядре.
    float pool_t = clamp(((thr + soft) - base) / (4.0 * soft), 0.0, 1.0);

    // Порог трещин следует за lava_threshold: ниже порог — горячее планета.
    float vein_edge = clamp(0.655 + ((thr - 0.42) * 0.9), 0.35, 1.05);
    float vein_t = clamp((ridge - (vein_edge - soft)) / 0.30, 0.0, 1.0);

    float h = max(pool_t, vein_t);               // 0 — кора, 1 — ядро расплава
    float molten = smoothstep(0.0, 0.10, h);     // маска «расплавлено»
    float hot_ramp = smoothstep(0.08, 0.92, h);  // профиль яркости эмиссии

    // --- Цвет коры: тёмный базальт в толще плит, бурая порода у трещин ---
    float plate = smoothstep(thr + soft, thr + 0.30, base);
    vec3 crust_col = mix(rock_color, crust_color, plate);
    crust_col *= 0.72 + (0.56 * grain);

    // --- Цвет лавы: тёмно-красный край → оранжевый → жёлто-белое ядро ---
    vec3 lava_col = mix(lava_dark, lava_mid, smoothstep(0.08, 0.52, h));
    lava_col = mix(lava_col, lava_hot, smoothstep(0.58, 0.98, h));

    // --- Освещение ---
    float ndl = dot(world_normal, sun);
    vec3 sun2 = normalize(sun2_direction + vec3(1e-6));
    float s2 = max(sun2_strength, 0.0);
    float ndl2 = dot(world_normal, sun2);
    float ndv = clamp(dot(world_normal, view_dir), 0.0, 1.0);
    float soft = max(terminator_softness, 0.25);
    float day = mix(max(ndl, 0.0), smoothstep(-0.25 * soft, 0.25 * soft, ndl), clamp(soft - 1.0, 0.0, 1.0));
    float energy = max(light_energy, 0.0);
    float light = ambient + ((1.0 - ambient) * day * energy);

    // Кора освещается звездой (ламберт + малый ambient); лава — сама источник света.
    vec3 color = crust_col * (1.0 - molten) * light_color * light;
    color += crust_col * (1.0 - molten) * sun2_color * ((1.0 - ambient) * max(ndl2, 0.0) * s2 * energy);

    // Медленное «дыхание» жара, чтобы планета не выглядела статичной.
    float pulse = 0.94 + (0.06 * sin((flow_t * 0.9) + (sid * 1.7)));
    float emission = glow_strength * heat * emission_strength * pulse;
    color += lava_col * molten * (0.30 + (0.70 * hot_ramp)) * emission;

    // Тёплый лимб раскалённой атмосферы (виден по всему кругу, как в оригинале).
    float rim = pow(1.0 - ndv, rim_power);
    color += rim_color * (rim_strength * rim);

    // ALBEDO в spatial — линейный цвет; перевод в sRGB делает рендерер.
    ALBEDO = clamp(color, 0.0, 1.0);
}
