shader_type spatial;
render_mode cull_back, blend_mix, depth_draw_never, diffuse_lambert, specular_disabled;

// Dark Space — Base Transparent (Serious Engine BASE_TRANSLUCENT): альфа-смешивание.
//
// Стекло, дымка, вода, голограммы: слой ложится поверх кадра с обычной альфой
// (SRC_ALPHA, INV_SRC_ALPHA), глубина не пишется — прозрачное не прячет то, что за ним,
// и не «вырезает» себя из сортировки. Alpha-scissor работает до смешивания: почти
// непрозрачные пиксели отсекаются, чтобы не тянуть их в прозрачный проход зря.
//
// Туман Environment (fog) встроенный: render_mode fog_disabled НЕ ставится.
// Значения uniform-ов выставляет MaterialPresets.BaseTransparent(...).

uniform sampler2D base_texture : source_color, hint_default_white, repeat_enable, filter_nearest;
uniform vec4 base_color : source_color = vec4(1.0, 1.0, 1.0, 1.0);
uniform float overbright : hint_range(1.0, 2.0) = 1.0;
uniform bool full_bright = false;
uniform float alpha_scissor : hint_range(0.0, 1.0) = 0.5;

void fragment() {
    vec4 tint = texture(base_texture, UV) * base_color;

    // Решётки/листва на стекле: дырки вырезаются до смешивания.
    if (tint.a < alpha_scissor) {
        discard;
    }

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