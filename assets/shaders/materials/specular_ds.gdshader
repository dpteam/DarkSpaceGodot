shader_type spatial;
render_mode cull_disabled;

#include "res://assets/shaders/materials/specular_reflection_common.gdshaderinc"

// ============================================================================
// Dark Space — пресет Serious Engine «Specular_DS» (двусторонний блик).
//
// Отличается от specular.gdshader только дефолтом double_sided = true: материал двусторонний
// сразу после LoadShaderMaterial, без второго варианта геометрии. Рендер тот же:
// cull_disabled + discard задней грани, когда двусторонность выключена рантаймом.
// ============================================================================

uniform sampler2D base_texture : source_color, hint_default_white, filter_nearest, repeat_enable;
uniform vec4 base_color : source_color = vec4(1.0);

uniform sampler2D specular_texture : source_color, hint_default_white, filter_linear, repeat_enable;
uniform vec4 specular_color : source_color = vec4(0.85, 0.90, 1.0, 0.75);
uniform float specular_power : hint_range(1.0, 256.0) = 32.0;

uniform vec3 light_direction = vec3(0.35, 0.80, 0.45);

uniform bool full_bright = false;
uniform float overbright : hint_range(1.0, 2.0) = 1.0;
// DS-вариант: двусторонность включена по умолчанию.
uniform bool double_sided = true;
uniform float low_spec = 0.0;
// Ambient-пол читаемости (0 — выключен): доля тинта, уходящая в EMISSION. Ночная сторона
// корпуса не проваливается в чёрный силуэт, диффуз от звезды не меняется.
uniform float ambient_fill : hint_range(0.0, 0.35) = 0.0;

void fragment()
{
    // Рантайм-двусторонность: задняя грань гасится только если double_sided выключили.
    if (!FRONT_FACING && !double_sided)
    {
        discard;
    }

    vec4 base = texture(base_texture, UV);
    vec3 albedo = base.rgb * base_color.rgb * overbright;

    vec3 n = normalize(NORMAL);
    vec3 v = normalize(VIEW);
    // Нормаль задней грани движок разворачивает сам (cull_disabled): второй раз не крутим.
    vec3 l = normalize((VIEW_MATRIX * vec4(normalize(light_direction), 0.0)).xyz);

    vec3 specular_tint = vec3(1.0);
    float specular_mask = 1.0;
    if (low_spec < 0.5)
    {
        vec4 specular_tex = texture(specular_texture, UV);
        specular_tint = specular_tex.rgb;
        specular_mask = specular_tex.a;
    }

    float specular = sr_specular(n, v, l, specular_power, specular_color.a * specular_mask);
    vec3 emission = sr_clamp_hdr(specular_color.rgb * specular_tint * specular);

    ALPHA = clamp(base.a * base_color.a, 0.0, 1.0);
    ALPHA_SCISSOR_THRESHOLD = 0.5;
    // Ambient-пол читаемости поверх фейковых слоёв: ночная сторона остаётся видимой.
    ALBEDO = full_bright ? vec3(0.0) : albedo;
    vec3 fill = clamp(base_color.rgb * ambient_fill, vec3(0.0), vec3(1.0));
    EMISSION = clamp(full_bright ? albedo : emission + fill, vec3(0.0), vec3(1.0));
    // Настоящий спекуляр движка выключен: блик/отражение фейковые (EMISSION), диффуз не гасится.
    ROUGHNESS = 0.95;
    SPECULAR = 0.0;
}