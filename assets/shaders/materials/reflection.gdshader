shader_type spatial;
render_mode cull_disabled;

#include "res://assets/shaders/materials/specular_reflection_common.gdshaderinc"

// ============================================================================
// Dark Space — пресет Serious Engine «Reflection» (BASE_REFLECTION).
//
// Opaque-база + фейковое отражение: эквиректангулярная (сферическая) выборка
// reflection_texture по вектору отражения взгляда. Кубмапа нет, SCREEN_TEXTURE и
// DEPTH_TEXTURE не используются — только один tex2D по reflection_quality/LowSpec.
// Если текстура белая или не задана, слой берёт процедурный градиент (ассетов нет).
//
// Слой отражения выключается целиком при reflection_quality = 0 и при low_spec = 1.
// double_sided включается рантаймом (cull_disabled + discard задней грани).
// ============================================================================

uniform sampler2D base_texture : source_color, hint_default_white, filter_nearest, repeat_enable;
uniform vec4 base_color : source_color = vec4(1.0);

uniform sampler2D reflection_texture : source_color, hint_default_white, filter_linear, repeat_enable;
// rgb — тинт отражения, a — отражательная способность (0 — слоя нет, 1 — полная).
uniform vec4 reflection_color : source_color = vec4(0.70, 0.82, 1.0, 0.35);
// 0 — постоянный вес, 1 — только скользящие углы (дешёвый Френель).
uniform float reflection_fresnel : hint_range(0.0, 1.0) = 0.5;
// 0 — слой выключен, 1 — без Френеля (дешевле), 2 — с Френелем.
uniform int reflection_quality : hint_range(0, 2) = 2;

uniform bool full_bright = false;
uniform float overbright : hint_range(1.0, 2.0) = 1.0;
uniform bool double_sided = false;
uniform float low_spec = 0.0;
// Ambient-пол читаемости (0 — выключен): доля тинта, уходящая в EMISSION. Ночная сторона
// корпуса не проваливается в чёрный силуэт, диффуз от звезды не меняется.
uniform float ambient_fill : hint_range(0.0, 0.35) = 0.0;

void fragment()
{
    // Рантайм-двусторонность: один вариант шейдера на оба случая.
    if (!FRONT_FACING && !double_sided)
    {
        discard;
    }

    vec4 base = texture(base_texture, UV);
    vec3 albedo = base.rgb * base_color.rgb * overbright;

    vec3 n = normalize(NORMAL);
    vec3 v = normalize(VIEW);
    // Нормаль задней грани движок разворачивает сам (cull_disabled): второй раз не крутим.

    vec3 emission = vec3(0.0);
    if (sr_reflection_layer_open(float(reflection_quality), low_spec) > 0.5)
    {
        vec3 r = reflect(-v, n);
        vec4 reflected = texture(reflection_texture, sr_reflection_uv(r));
        // Белая/незаданная текстура → процедурный градиент вместо ассета.
        vec3 reflection = mix(reflected.rgb, sr_reflection_gradient(r), sr_blank_texture(reflected.rgb));
        float weight = clamp(reflection_color.a * reflected.a, 0.0, 1.0);
        if (reflection_quality >= 2)
        {
            // Скользящие углы отражают сильнее: Френель без второй выборки текстуры.
            weight *= mix(1.0, pow(1.0 - clamp(dot(n, v), 0.0, 1.0), 4.0), reflection_fresnel);
        }
        emission = sr_clamp_hdr(reflection_color.rgb * reflection * weight);
    }

    ALPHA = clamp(base.a * base_color.a, 0.0, 1.0);
    ALPHA_SCISSOR_THRESHOLD = 0.5;
    // Full bright: альбедо выключено, текстура едет в эмиссию (аналог BASE_FULL_BRIGHT).
    // Ambient-пол читаемости поверх фейковых слоёв: ночная сторона остаётся видимой.
    ALBEDO = full_bright ? vec3(0.0) : albedo;
    vec3 fill = clamp(base_color.rgb * ambient_fill, vec3(0.0), vec3(1.0));
    EMISSION = clamp(full_bright ? albedo : emission + fill, vec3(0.0), vec3(1.0));
    // Настоящий спекуляр движка выключен: блик/отражение фейковые (EMISSION), диффуз не гасится.
    ROUGHNESS = 0.95;
    SPECULAR = 0.0;
}