shader_type spatial;
render_mode cull_disabled, blend_mix, depth_draw_never, diffuse_lambert, specular_disabled;

// Dark Space — Base Transparent с двусторонней отрисовкой (BASE_TRANSLUCENT + double sided).
//
// Прозрачное стекло кабины, тенты, щиты, полупрозрачные плоскости: альфа-смешивание без
// записи глубины, грань не отсекается, а флаг double_sided позволяет выключить обратную
// сторону в рантайме. Нормаль задней грани разворачивает сам движок (cull_disabled) —
// мануально её не крутим, иначе двойной разворот делает изнанку тёмным пятном.
//
// Туман Environment (fog) встроенный: render_mode fog_disabled НЕ ставится.
// Значения uniform-ов выставляет MaterialPresets.BaseTransparentDoubleSided(...).

uniform sampler2D base_texture : source_color, hint_default_white, repeat_enable, filter_nearest;
uniform vec4 base_color : source_color = vec4(1.0, 1.0, 1.0, 1.0);
uniform float overbright : hint_range(1.0, 2.0) = 1.0;
uniform bool full_bright = false;
uniform float alpha_scissor : hint_range(0.0, 1.0) = 0.5;
uniform bool double_sided = true;

void fragment() {
    if (!FRONT_FACING && !double_sided) {
        discard;
    }

    vec4 tint = texture(base_texture, UV) * base_color;

    if (tint.a < alpha_scissor) {
        discard;
    }

    // Нормаль задней грани движок разворачивает сам (cull_disabled): второй раз не крутим.
    if (full_bright) {
        ALBEDO = vec3(0.0);
        EMISSION = tint.rgb * overbright;
    } else {
        ALBEDO = tint.rgb * overbright;
    }

    ALPHA = tint.a;
    ROUGHNESS = 0.95;
    SPECULAR = 0.0;
}