shader_type spatial;

// Пресет TRANSLUCENT: обычное alpha-смешивание (SRC_ALPHA, INV_SRC_ALPHA) без записи глубины —
// Serious Translucent. Портал/переход: сквозь плёнку виден мир, сортировка по глубине не ломается.
render_mode cull_disabled, blend_mix, depth_draw_never, shadows_disabled;

uniform sampler2D base_texture : source_color, filter_nearest, repeat_enable;
uniform vec4 base_color : source_color = vec4(1.0);
uniform vec4 emission_color : source_color = vec4(1.0);
uniform vec2 base_tiling = vec2(1.0);
uniform float overbright = 1.0;
uniform float double_sided = 1.0;
uniform float full_bright = 1.0;
uniform float time_seconds = 0.0;

void fragment()
{
    if (!FRONT_FACING && double_sided < 0.5)
    {
        discard;
    }

    vec4 texel = texture(base_texture, UV * base_tiling);
    float mask = 0.55 + 0.9 * texel.r;
    vec3 color = base_color.rgb * emission_color.rgb * mask * overbright;
    float alpha = clamp(texel.a * base_color.a * emission_color.a, 0.0, 1.0);

    if (full_bright > 0.5)
    {
        ALBEDO = vec3(0.0);
        EMISSION = color;
    }
    else
    {
        ALBEDO = color;
        ROUGHNESS = 0.35;
    }

    ALPHA = alpha;
}