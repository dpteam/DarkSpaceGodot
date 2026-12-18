shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never, shadows_disabled;

// Add — аддитивный слой Serious Engine (SRC_ALPHA, ONE): свечение, блики, лазеры,
// голограммы и прочие «светящиеся» поверхности. Глубина не пишется, обе стороны
// укладываются в один проход: задняя грань отсекается в fragment по FRONT_FACING,
// поэтому отдельный вариант шейдера для double-sided не нужен.

uniform sampler2D base_texture : source_color, repeat_enable, filter_nearest;
uniform vec4 base_color : source_color = vec4(1.0);
uniform bool double_sided = false;
uniform bool full_bright = true;
uniform float overbright : hint_range(1.0, 2.0) = 1.0;

void fragment()
{
    if (!FRONT_FACING && !double_sided)
    {
        discard;
    }

    vec4 tex = texture(base_texture, UV);
    vec3 col = tex.rgb * base_color.rgb * overbright;
    if (full_bright)
    {
        ALBEDO = vec3(0.0);
        EMISSION = col;
    }
    else
    {
        ALBEDO = col;
        EMISSION = vec3(0.0);
    }

    ALPHA = clamp(tex.a * base_color.a, 0.0, 1.0);
}