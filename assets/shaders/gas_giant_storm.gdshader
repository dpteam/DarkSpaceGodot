shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled;

// ============================================================================
// Dark Space — газовый гигант «штормовой» (spatial-шейдер для SphereMesh).
//
// ИСТОЧНИК: второй GLSL-референс владельца проекта («gas giant / makeJupiter»
// из Shadertoy-подобного полноэкранного шейдера). Оригинал рисует планету
// кругом на экране: makeJupiter() генерирует полосы итеративным синус/косинус
// искажением домена (9 итераций) без единой текстуры, затем цвет умножается
// на боковое освещение и френелевскую атмосферу, а вне круга рисуются звёзды
// и радиальное свечение.
//
// ЧТО ЗАМЕНЕНО (текстур и сэмплеров нет):
//   - экранный круг (dis < radius) → геометрия SphereMesh; нормаль в
//     пространстве объекта n = normalize(VERTEX), сферические координаты
//     lon = atan(n.x, n.z) / TAU + 0.5, lat = asin(n.y) / PI + 0.5.
//     Референс передавал в makeJupiter() переставленный texCoord.yx
//     (вертикаль экрана → ось X поля, горизонталь → ось Y), поэтому
//     uv = vec2(lat, lon): полосы идут вдоль долготы, с широтным градиентом;
//   - surfaceColor = makeJupiter(texCoord) → make_jupiter_bands(): тот же
//     цикл «point.x += warp_x*sin(i*point.y + t); point.y += warp_y*cos(i*point.x + t2)»
//     (9 итераций, константная граница цикла), та же цветовая формула
//     r = cos(s+2)*0.5+0.5, g = sin(s+2.2)*0.5+0.5,
//     b = (sin(s+1)+cos(s+1.5))*0.5+0.5, col = vec3(r,g,b) + 0.5;
//   - палитра: сырая «радуга» референса остаётся доступной (warm_mix = 0),
//     а по умолчанию (warm_mix = 0.65) цвет уводится в тёплую газогигантскую
//     палитру color_low → color_mid → color_high + ржавые полосы color_storm
//     (чтобы планета сочеталась с gas_giant_planet.gdshader и палитрой
//     PlanetVisuals.GasGiant). Вес тёплой палитры = sqrt(warm_mix), а остаток
//     «радуги» по мере прогрева обесцвечивается до яркости — см. fragment();
//   - iTime → TIME * speed (TIME — встроенное время Godot, в секундах):
//     x-искажение анимируется с time_scale (0.5, как в ref), y-искажение —
//     с фиксированным GG_Y_TIME_SCALE = 0.2 (как time*.2 в ref);
//   - освещение: в ref свет зависел от экранной координаты x и возводился в
//     степень 2*(cos(iTime*0.1+1)+1.5). У нас — sun_direction в МИРОВЫХ
//     координатах (как в planet_surface.gdshader / gas_giant_planet.gdshader),
//     ламберт с мягким терминатором и ambient floor; лёгкое «дыхание»
//     терминатора от cos(TIME*speed*0.1 + 1) сохранено отдельным множителем
//     terminator_animation (0 — выключено);
//   - fresnel: в ref pow(dis/radius, 3) — это доля радиуса на диске, для
//     сферы эквивалент pow(1 - ndv, 3), где ndv = dot(n, view). Микс
//     surface → atmosphere_color на освещённой стороне сохранён
//     (fresnel_power, fresnel_strength), плюс аддитивный лимбовый ореол
//     limb_glow;
//   - фон звёзд, внешнее радиальное свечение (ветка else), звёздное поле и
//     умножение на texCoord.x*2 (экранный градиент) — НЕ портируются: фон и
//     свечение принадлежат сцене (space_sky / star_corona), а не материалу;
//   - гамма: в ref цвета выводятся как есть (sRGB-подобные); в Godot spatial
//     ALBEDO линеен, поэтому сырая «радуга» линеаризуется pow(clamp(raw),
//     2.2) (эквивалент вывода ref с обрезкой на 1.0), а цвета палитры
//     приходят уже линеаризованными через source_color. Ручная гамма в
//     конце не применяется — sRGB делает рендерер.
//
// ПОЧЕМУ unshaded: как и gas_giant_planet.gdshader, материал сам считает
// свет от звезды и не зависит от OmniLight3D сцены; корректно работает в
// Compatibility/ANGLE и на RDP.
//
// БЕСШОВНОСТЬ ПО ДОЛГОТЕ: atan(x, z) разрывен на lon = ±π (сторона -Z).
// Итеративное искажение смешивает оси, поэтому единственный способ получить
// строгую периодичность по lon — целое число длин волн по долготе:
// band_zoom.y округляется до ближайшего целого, кратного TAU
// (5.5 → 1·2π ≈ 6.283; 11 → 2·2π ≈ 12.57), после чего весь цикл warp и
// цветовая формула автоматически периодичны по lon. band_zoom.x (широта) и
// band_offset не округляются.
//
// Uniforms:
//   seed                 — сдвиг поля point и фазы анимации; детерминирован;
//   speed                — множитель TIME (0 — статичная планета);
//   time_scale           — скорость x-искажения (ref timeScale = 0.5);
//   band_zoom            — масштаб поля (ref vec2(20, 5.5)); .y округляется
//                          до целых 2π-периодов по долготе;
//   band_offset          — сдвиг поля (ref vec2(2, 1));
//   warp_x / warp_y      — амплитуды синус/косинус искажения (ref 0.2 / 0.3);
//   warm_mix             — 0: сырая радуга референса, 1: тёплая палитра
//                          (по умолчанию 0.65);
//   color_low/mid/high   — тёплая палитра (коричневый → охра → кремовый);
//   color_storm          — ржавые штормовые полосы тёплой палитры;
//   atmosphere_color     — цвет френелевской атмосферы и лимбового ореола
//                          (ref 0.7, 0.6, 0.5);
//   sun_direction        — нормированное направление на звезду в МИРОВЫХ координатах;
//   light_color          — цвет света звезды (source_color);
//   ambient              — доля подсветки ночной стороны (0..1);
//   fresnel_power        — степень френеля (ref 3.0);
//   fresnel_strength     — сила микса поверхности с атмосферой (ref 1.0);
//   limb_glow            — сила аддитивного лимбового ореола;
//   terminator_animation — 0..1: «дыхание» мягкости терминатора
//                          (cos(TIME*speed*0.1 + 1), как в ref);
//   polar_darkening      — лёгкое затемнение у полюсов (против стягивания
//                          эквиректагруляции в точку);
//   emission_color / emission_strength — свечение горячего юпитера.
//
// ПРОИЗВОДИТЕЛЬНОСТЬ: на фрагмент — 9 итераций warp (18 sin/cos) + 3 sin/cos
// цветовой формулы + один pow; нет ни одного вызова шума/хэша, поэтому шейдер
// значительно дешевле gas_giant_planet.gdshader и безопасен для RDP/ANGLE.
// ============================================================================

uniform float seed = 0.0;
uniform float speed : hint_range(0.0, 10.0) = 1.0;
uniform float time_scale : hint_range(0.0, 2.0) = 0.5;
uniform vec2 band_zoom = vec2(20.0, 5.5);
uniform vec2 band_offset = vec2(2.0, 1.0);
uniform float warp_x : hint_range(0.0, 1.0) = 0.2;
uniform float warp_y : hint_range(0.0, 1.0) = 0.3;
uniform float warm_mix : hint_range(0.0, 1.0) = 0.65;

uniform vec3 color_low : source_color = vec3(0.32, 0.20, 0.12);
uniform vec3 color_mid : source_color = vec3(0.78, 0.60, 0.38);
uniform vec3 color_high : source_color = vec3(0.94, 0.88, 0.74);
uniform vec3 color_storm : source_color = vec3(0.50, 0.27, 0.16);
uniform vec3 atmosphere_color : source_color = vec3(0.70, 0.60, 0.50);

uniform vec3 sun_direction = vec3(0.0, 0.0, 1.0);
uniform vec3 sun2_direction = vec3(0.0, 0.0, -1.0);
uniform float sun2_strength : hint_range(0.0, 2.0) = 0.0;
uniform vec3 sun2_color : source_color = vec3(1.0, 1.0, 1.0);
uniform vec3 light_color : source_color = vec3(1.0, 0.96, 0.90);
uniform float light_energy : hint_range(0.0, 4.0) = 1.0;
uniform float ambient : hint_range(0.0, 1.0) = 0.07;
uniform float terminator_softness : hint_range(0.25, 3.0) = 1.0;
uniform float fresnel_power : hint_range(0.5, 8.0) = 3.0;
uniform float fresnel_strength : hint_range(0.0, 2.0) = 1.0;
uniform float limb_glow : hint_range(0.0, 2.0) = 0.25;
uniform float terminator_animation : hint_range(0.0, 1.0) = 0.35;
uniform float polar_darkening : hint_range(0.0, 0.6) = 0.12;
uniform vec3 emission_color : source_color = vec3(1.0, 0.45, 0.20);
uniform float emission_strength : hint_range(0.0, 4.0) = 0.0;

varying vec3 object_pos;

// Константы алгоритма (значения из оригинала, кроме явно оговорённых).
const float GG_TAU = 6.28318530718;
const float GG_PI = 3.14159265359;
const float GG_Y_TIME_SCALE = 0.2;      // ref: time*.2 во втором уравнении warp
const float GG_TERMINATOR_SOFT = 0.08;  // базовая мягкость терминатора
const int GG_WARP_END = 10;             // ref: for (int i = 1; i < 10; i++)

// makeJupiter(): итеративное искажение домена синусами/косинусами и
// «радужная» цветовая формула. uv = vec2(lat01, lon01) (ref: texCoord.yx).
// Возвращает СЫРОЙ цвет референса (0.29..1.71, до линеаризации/палитры).
vec3 make_jupiter_bands(vec2 uv, float anim_time)
{
    // Целое число длин волн по долготе (см. «БЕСШОВНОСТЬ ПО ДОЛГОТЕ» в шапке).
    float lon_waves = max(1.0, floor((band_zoom.y / GG_TAU) + 0.5));
    vec2 point = vec2(uv.x * band_zoom.x, uv.y * (lon_waves * GG_TAU)) + band_offset;
    point += vec2(seed * 1.37, seed * 2.71);

    float anim_x = anim_time * time_scale;
    float anim_y = (anim_time * GG_Y_TIME_SCALE) + (seed * 0.53);
    for (int i = 1; i < GG_WARP_END; i++)
    {
        float fi = float(i);
        point.x += warp_x * sin((fi * point.y) + anim_x);
        point.y += warp_y * cos((fi * point.x) + anim_y);
    }

    float s = point.x + point.y;
    float r = (cos(s + 2.0) * 0.5) + 0.5;
    float g = (sin(s + 2.2) * 0.5) + 0.5;
    float b = ((sin(s + 1.0) + cos(s + 1.5)) * 0.5) + 0.5;
    return vec3(r, g, b) + vec3(0.5);
}

// Тёплая газогигантская палитра для сырого цвета референса:
// яркость (luminance) ведёт по ramp storm → mid → high, а красное смещение
// (raw.r - raw.b) добавляет ржавые полосы color_storm.
vec3 warm_palette(vec3 raw)
{
    float lum = dot(raw, vec3(0.299, 0.587, 0.114));
    float t = clamp((lum - 0.50) / 0.90, 0.0, 1.0);

    vec3 warm = mix(color_low, color_mid, smoothstep(0.05, 0.55, t));
    warm = mix(warm, color_high, smoothstep(0.55, 0.98, t));

    float rust = smoothstep(0.25, 0.75, raw.r - raw.b) * (1.0 - smoothstep(0.75, 1.0, t));
    warm = mix(warm, color_storm, rust * 0.35);
    return warm;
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

    float anim_time = TIME * speed;

    // Сферические координаты (0..1) в пространстве объекта; lon сдвинут в 0..1,
    // чтобы совпасть с texCoord референса (uv = vec2(вертикаль, горизонталь)).
    float lon01 = (atan(n_obj.x, n_obj.z) / GG_TAU) + 0.5;
    float lat01 = (asin(clamp(n_obj.y, -1.0, 1.0)) / GG_PI) + 0.5;
    vec2 uv = vec2(lat01, lon01);

    // --- Поверхность: makeJupiter + тёплая палитра ---------------------------
    vec3 raw = make_jupiter_bands(uv, anim_time);

    // Сырая «радуга» референса в линейном пространстве: эквивалент вывода ref
    // (sRGB, обрезка на 1.0), чтобы при warm_mix = 0 выглядеть как оригинал.
    vec3 raw_lin = pow(clamp(raw, 0.0, 1.0), vec3(2.2));

    vec3 warm = warm_palette(raw);

    // Микс «сырая радуга → тёплая палитра»: при warm_mix = 0 остаётся точная
    // радуга референса, при 1 — чистая тёплая палитра. Чтобы на промежуточных
    // значениях (по умолчанию 0.65) бирюзово-красная радуга не давала зелёно-
    // ржавую «марбл»-окраску, остаток радуги по мере прогрева обесцвечивается
    // до её яркости, а вес тёплой палитры берётся sqrt(warm_mix).
    float warm_w = sqrt(warm_mix);
    float raw_lum = dot(raw_lin, vec3(0.2126, 0.7152, 0.0722));
    vec3 raw_soft = mix(raw_lin, vec3(raw_lum), 0.65 * warm_w);
    vec3 surface = mix(raw_soft, warm, warm_w);

    // --- Освещение (порт doLighting/light референса) -------------------------
    float ndl = dot(world_normal, sun);
    vec3 sun2 = normalize(sun2_direction + vec3(1e-6));
    float s2 = max(sun2_strength, 0.0);
    float ndl2 = dot(world_normal, sun2);
    float ndv = clamp(dot(world_normal, view), 0.0, 1.0);

    // Мягкий терминатор с лёгким «дыханием» (ref: степень от cos(iTime*0.1+1)).
    float wobble = cos((anim_time * 0.1) + 1.0);
    float soft = (GG_TERMINATOR_SOFT + (0.06 * terminator_animation * wobble)) * max(terminator_softness, 0.25);
    float diffuse = clamp((ndl + soft) / (1.0 + soft), 0.0, 1.0);
    float energy = max(light_energy, 0.0);
    float light_amount = ambient + ((1.0 - ambient) * diffuse * energy);

    // Экранный градиент ref (fragColor *= texCoord.x*2) не портируется;
    // вместо него — лёгкое затемнение у полюсов против стягивания координат.
    float polar = 1.0 - (polar_darkening * smoothstep(0.72, 1.0, abs(n_obj.y)));
    vec3 lit = surface * light_color * light_amount * polar;
    lit += surface * sun2_color * ((1.0 - ambient) * max(ndl2, 0.0) * s2 * energy) * polar;

    // --- Френелевская атмосфера (ref: pow(dis/radius, 3) ≈ pow(1 - ndv, 3)) ---
    float rim = pow(1.0 - ndv, fresnel_power);
    // В ref атмосфера проявлялась только на освещённой стороне (lightAtmosphere).
    float lit_atmo = clamp((ndl + 0.15) / 1.15, 0.0, 1.0);
    float atmo_mix = clamp(rim * fresnel_strength * lit_atmo, 0.0, 1.0);
    vec3 atmo_lit = atmosphere_color * light_color * (ambient + ((1.0 - ambient) * lit_atmo));
    vec3 color = mix(lit, atmo_lit, atmo_mix);

    // Аддитивный лимбовый ореол (чуть ярче к самому краю диска).
    color += atmosphere_color * light_color * rim * limb_glow * (0.15 + (0.85 * diffuse));

    // Эмиссия горячего юпитера: собственное свечение, видимое и на ночной стороне.
    color += emission_color * emission_strength * (0.35 + (0.65 * surface));

    // ALBEDO в spatial — линейный цвет; перевод в sRGB делает рендерер.
    ALBEDO = clamp(color, 0.0, 1.0);
}
