shader_type spatial;
render_mode unshaded, blend_mul, depth_draw_never, cull_back, shadows_disabled;

#include "res://assets/shaders/lib/orbital_clouds.gdshaderinc"

// ============================================================================
// Dark Space — тени грозового облачного слоя на поверхности планеты.
//
// Зачем отдельный проход: облака на сфере рисуются полупрозрачной сферой 1.015·R
// (orbital_storm_clouds.gdshader), а «тень облака на поверхности» — это другое место
// диска. Дешёвый способ без второго источника света и без теней-карт: multiply-сфера
// 1.004·R, которая в каждой точке поверхности смотрит, есть ли облако на пути луча
// звезды (та же функция поля oc_cloud_density из lib/orbital_clouds.gdshaderinc), и
// затемняет пиксель. Смещение выборки вдоль направления на звезду в пространстве объекта
// даёт правильный сдвиг тени от облака (облако «выше» поверхности).
//
// blend_mul: выход умножается на цвет сцены, поэтому ALBEDO = 1 — без изменений,
// ALBEDO < 1 — затемнение. Тот же приём, что у приборных стёкол/визоров в проекте.
//
// ЦЕНА: одна выборка поля на пиксель (2–4 октавы, зависит от oc_detail) — примерно как
// один слой облаков без света и молний. Включается только на High/DPR-тирах
// (OrbitalStormQuality.CloudShadows); на LowSpec/энергосбережении узел не создаётся вовсе.
//
// Uniforms: oc_* — форма слоя (общие с облаками, обязаны совпадать!),
//           sun_object — направление на звезду в ПРОСТРАНСТВЕ ОБЪЕКТА,
//           shadow_sharpness — насколько тёмная тень, shadow_offset — сдвиг выборки.
// ============================================================================

uniform vec3 sun_object = vec3(0.0, 0.0, 1.0);
uniform float shadow_strength : hint_range(0.0, 0.6) = 0.38;
uniform float shadow_offset : hint_range(0.0, 0.08) = 0.022;
uniform vec3 shadow_tint : source_color = vec3(0.44, 0.42, 0.38);

varying vec3 object_pos;

void vertex()
{
    object_pos = VERTEX;
}

void fragment()
{
    vec3 n_obj = normalize(object_pos);
    vec3 sun = normalize(sun_object);

    // Точка, где луч звезды протыкает облачный слой: сдвиг вдоль солнца в пространстве объекта.
    vec3 cloud_dir = normalize(n_obj + (sun * shadow_offset));
    float cloud = oc_cloud_density(cloud_dir, TIME);

    // Тень есть только на освещённой стороне; у терминатора она мягко гаснет.
    float daylight = smoothstep(-0.06, 0.28, dot(n_obj, sun));
    float amount = cloud * daylight * shadow_strength;

    // Небольшой голубоватый оттенок тени: рассеянный свет неба холоднее прямого.
    ALBEDO = vec3(1.0) - (shadow_tint * amount);
}
