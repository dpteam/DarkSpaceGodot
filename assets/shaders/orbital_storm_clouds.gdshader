shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_back, shadows_disabled;

#include "res://assets/shaders/lib/orbital_clouds.gdshaderinc"

// ============================================================================
// Dark Space — грозовой облачный слой на сфере планеты (вид с орбиты/в полёте).
//
// ИСТОЧНИК: референс владельца (Shadertoy, docs/ROADMAP «Грозы и штормовые облака»):
// объёмный луч-марш облаков по AABB с Perlin/fBm-плотностью, Henyey–Greenstein,
// Beer–Lambert, blue-noise дизерингом, ACES и молниями (три цилиндра с fBm-смещением,
// редкие удары по strikeFrequency = 0.1, засветка внутри облака, голубой boltColour).
//
// ЧТО ВЗЯТО, А ЧТО НЕТ:
//   * взято: fBm-плотность облаков (lib/orbital_clouds.gdshaderinc), порог по покрытию,
//     мягкое затухание света (аналог Beer–Lambert — через насыщение плотности и терминатор),
//     тёплый цвет у терминатора, голубые разряды с ореолом и засветкой окружающих облаков,
//     редкие удары (частота и позиции приходят из C#, не из шейдера);
//   * не взято: луч-марш по AABB (MAX_STEPS/STEPS_PRIMARY/STEPS_LIGHT), HG-фаза,
//     blue-noise дизеринг, ACES-тонмаппинг, AABB CLOUD_HEIGHT/CLOUD_EXTENT. Причины:
//     640×480 / Compatibility / Mali-G31 и бюджет полёта — на сфере вместо объёма
//     работают 1–3 слоя аналитического шума (oc_layers) и затенение ядер плотности.
//     Тона в display-referred (как остальные планетные шейдеры проекта), гамму делает рендерер.
//
// ГЕОМЕТРИЯ: дочерняя сфера планеты радиусом 1.015·R (масштаб наследуется от родителя).
// Нормаль в пространстве объекта n = normalize(VERTEX); всё поле — от направления на сфере,
// поэтому нет UV-швов и полюсных «иголок».
//
// ОСВЕЩЕНИЕ: unshaded, как earthlike_ocean/gas_giant_storm — материал сам считает свет звезды
// (sun_direction в МИРОВЫХ координатах), поэтому корректен в Compatibility/ANGLE и под RDP:
//   * день — диффуз с мягким терминатором, тёплая подсветка у терминатора;
//   * ночь — только «отражённый свет» (night_bounce) и подсветка снизу от планеты;
//   * молнии — аддитивно поверх облака, ярче ночью (NightContrast из C# продублирован здесь:
//     0.24 + 0.76·(1 − day)^1.6, значения обязаны совпадать с OrbitalStormModel.NightContrast).
//
// ПРОИЗВОДИТЕЛЬНОСТЬ (на пиксель): октавы 2/3/4 × слои 1..3, плюс до 4 ячеек закрутки
// (по 2 sin/cos + Родригес при попадании в пятно). LowSpec: 2 октавы, 1 слой, без ореола
// разряда (oc_glow = 0) и без свечения между разрядами. Тени облаков на поверхности —
// отдельный дешёвый multiply-проход (orbital_cloud_shadow.gdshader).
//
// Uniforms: oc_* — форма/анимация/ячейки (см. gdshaderinc); ниже — свет и молнии.
// ============================================================================

// --- Свет ---
uniform vec3 cloud_color : source_color = vec3(0.95, 0.96, 0.98);      // цвет облаков (днём)
uniform vec3 cloud_base_color : source_color = vec3(0.52, 0.54, 0.58); // плотные ядра/основание
uniform vec3 sunset_color : source_color = vec3(1.0, 0.62, 0.34);      // тёплый терминатор
uniform vec3 sun_direction = vec3(0.0, 0.0, 1.0);                      // МИРОВОЕ направление на звезду
uniform vec3 light_color : source_color = vec3(1.0, 0.96, 0.9);
uniform float ambient : hint_range(0.0, 0.5) = 0.06;                   // базовая подсветка ночи
uniform float night_bounce : hint_range(0.0, 1.0) = 0.22;              // отражённый свет планеты на облака
uniform float cloud_contrast : hint_range(0.0, 1.0) = 0.75;            // затенение ядер («объём»)

// --- Молнии (положение/яркость считает C#, здесь только рисуем) ---
uniform vec4 oc_bolt_a = vec4(0.0, 0.0, 0.0, 0.0);   // (lat rad, lon rad, intensity 0..1, seed 0..1)
uniform vec4 oc_bolt_b = vec4(0.0, 0.0, 0.0, 0.0);
uniform vec4 oc_bolt_c = vec4(0.0, 0.0, 0.0, 0.0);
uniform int oc_bolt_count : hint_range(0, 3) = 0;
uniform vec3 bolt_color : source_color = vec3(0.62, 0.82, 1.0);        // голубой разряд (референс)
uniform float bolt_power : hint_range(0.0, 4.0) = 1.5;                 // яркость разряда
uniform float bolt_width : hint_range(0.5, 3.0) = 1.0;                 // ширина линии разряда
uniform float sheet_glow : hint_range(0.0, 1.0) = 0.0;                 // свечение внутри облака без разряда
uniform int glow_quality : hint_range(0, 2) = 1;                       // 0 точка, 1 ореол, 2 ореол + засветка

varying vec3 object_pos;

// Ломаная линия разряда в касательной плоскости пятна: два синуса с разной частотой
// (аналог fBm-смещения цилиндра из референса, но в 2D и без шагов луча).
vec2 oc_bolt_line(vec2 local, float seed01)
{
    float zig = (0.030 * sin((local.y * 46.0) + (seed01 * 6.2831)))
        + (0.014 * sin((local.y * 101.0) + (seed01 * 13.7)));
    return vec2(zig, local.y);
}

void vertex()
{
    object_pos = VERTEX;
}

void fragment()
{
    vec3 n_obj = normalize(object_pos);
    vec3 world_normal = normalize(mat3(MODEL_MATRIX) * n_obj);
    vec3 sun = normalize(sun_direction);

    float density = oc_cloud_density(n_obj, TIME);
    float alpha = clamp(density * oc_opacity, 0.0, 1.0);
    if (alpha <= 0.003)
    {
        // Полный просвет: не тратим полосу на прозрачный пиксель.
        ALBEDO = vec3(0.0);
        ALPHA = 0.0;
    }
    else
    {
        float ndl = dot(world_normal, sun);
        float day = smoothstep(-0.18, 0.34, ndl);
        float terminator = 1.0 - smoothstep(0.0, 0.42, abs(ndl));

        // «Объём»: плотные ядра светлее сверху и темнее по краю (без шагов луча).
        float core = smoothstep(0.25, 0.95, density);
        vec3 color = mix(cloud_base_color, cloud_color, mix(0.55, 1.0, core) * cloud_contrast + (1.0 - cloud_contrast));
        color = mix(color, sunset_color, terminator * day * 0.55);

        float lit = ambient + ((1.0 - ambient) * day);
        vec3 lit_color = color * light_color * lit;

        // Отражённый свет планеты: ночью облака не чёрные — видно, что слой есть.
        float night = 1.0 - day;
        lit_color += color * night_bounce * night * (0.25 + (0.75 * core));

        // Молнии: точка + ореол + (на High) засветка соседних облаков.
        float night_boost = 0.24 + (0.76 * pow(night, 1.6));
        float bolt_dot = 0.0;
        for (int i = 0; i < 3; i++)
        {
            if (i >= oc_bolt_count)
            {
                break;
            }

            vec4 bolt = i == 0 ? oc_bolt_a : (i == 1 ? oc_bolt_b : oc_bolt_c);
            if (bolt.z <= 0.01)
            {
                continue;
            }

            vec3 center = oc_dir(bolt.x, bolt.y);
            float vis = bolt.z * bolt_power * night_boost;
            float angular2 = 1.0 - dot(n_obj, center);

            // Гаснет за пределами пятна (около 0.16 рад): разряд виден как короткая вспышка.
            float halo = exp(-angular2 * 420.0 / max(bolt_width, 0.4));
            if (glow_quality >= 2)
            {
                bolt_dot += halo * 0.55;
            }

            // Ломаная линия: локальные координаты в касательной плоскости пятна.
            vec3 ref = abs(center.y) > 0.92 ? vec3(1.0, 0.0, 0.0) : vec3(0.0, 1.0, 0.0);
            vec3 right = normalize(cross(ref, center));
            vec3 up = cross(center, right);
            vec3 rel = n_obj - (center * dot(n_obj, center));
            vec2 local = vec2(dot(rel, right), dot(rel, up));
            vec2 line = oc_bolt_line(local, bolt.w);
            float width = 0.0045 * max(bolt_width, 0.5);
            float core_line = exp(-pow((local.x - line.x) / width, 2.0));
            float vertical = smoothstep(0.115, 0.085, abs(local.y));
            bolt_dot += (core_line * vertical) + (halo * 0.30 * step(1.0, float(glow_quality)));

            // Короткая ветвь (как «тройной разряд» референса, но одним штрихом).
            float fork_origin = local.y + 0.02;
            float fork = exp(-pow((local.x - line.x + (fork_origin * 0.55)) / (width * 1.4), 2.0))
                * smoothstep(0.055, 0.02, abs(local.y + 0.02));
            bolt_dot += fork * 0.55;
        }

        vec3 lightning = bolt_color * (bolt_dot * 0.9);
        lit_color += lightning;

        // Свечение внутри облака между разрядами (sheet lightning) — только Medium+.
        if (glow_quality >= 1 && sheet_glow > 0.001)
        {
            lit_color += bolt_color * sheet_glow * (0.25 + (0.75 * core)) * 0.45;
        }

        ALBEDO = clamp(lit_color, 0.0, 1.0);

        // Разряд не должен «гаснуть» полупрозрачной кромкой облака: поднимаем альфу под ним.
        ALPHA = clamp(max(alpha, bolt_dot * 0.85), 0.0, 1.0);
    }
}
