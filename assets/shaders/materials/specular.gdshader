shader_type spatial;
render_mode cull_disabled;

#include "res://assets/shaders/materials/specular_reflection_common.gdshaderinc"

// ============================================================================
// Dark Space — пресет Serious Engine «Specular» (BASE_SPECULAR).
//
// Opaque-база + фейковый блик Блинна-Фонга от нормали, вида и направления света
// (uniform light_direction). Реальных источников, кубмапов, SCREEN_TEXTURE и
// DEPTH_TEXTURE нет: под Compatibility/ANGLE/LowSpec это один pow и максимум одна
// выборка текстуры. Блик уходит в EMISSION и зажимается в 0..1 — PS1-палитра цела.
//
// double_sided включается рантаймом (cull_disabled + discard задней грани), поэтому
// отдельного шейдера под переключение сторон не нужно.
// ============================================================================

uniform sampler2D base_texture : source_color, hint_default_white, filter_nearest, repeat_enable;
uniform vec4 base_color : source_color = vec4(1.0);

// Текстура-маска блика: rgb тонирует, альфа маскирует. Без текстуры — белая единица.
uniform sampler2D specular_texture : source_color, hint_default_white, filter_linear, repeat_enable;
// rgb — тинт блика, a — сила (0 — блик погашен, 1 — полный).
uniform vec4 specular_color : source_color = vec4(0.85, 0.90, 1.0, 0.75);
uniform float specular_power : hint_range(1.0, 256.0) = 32.0;

// Мировое направление света для фейкового блика (нормализуется в шейдере).
uniform vec3 light_direction = vec3(0.35, 0.80, 0.45);

uniform bool full_bright = false;
uniform float overbright : hint_range(1.0, 2.0) = 1.0;
uniform bool double_sided = false;
// LowSpec: пропускаем выборку маски блика, блик считается по чистому цвету.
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
    // Нормаль задней грани движок разворачивает сам (cull_disabled): второй раз не крутим,
    // иначе блик на изнанке считается «внутрь» поверхности.
    // Мировое направление света переводим во view space — там же живут NORMAL и VIEW.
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
    // Full bright: альбедо выключено, текстура едет в эмиссию (аналог BASE_FULL_BRIGHT).
    // Ambient-пол читаемости поверх фейкового блика: ночная сторона корпуса остаётся видимой.
    ALBEDO = full_bright ? vec3(0.0) : albedo;
    vec3 fill = clamp(base_color.rgb * ambient_fill, vec3(0.0), vec3(1.0));
    EMISSION = clamp(full_bright ? albedo : emission + fill, vec3(0.0), vec3(1.0));
    // Настоящий спекуляр движка выключен: блик фейковый (EMISSION), диффуз не гасится.
    ROUGHNESS = 0.95;
    SPECULAR = 0.0;
}