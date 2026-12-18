shader_type spatial;
render_mode blend_add, unshaded, cull_disabled, depth_draw_never, shadows_disabled;

// Add DS — тот же аддитивный слой, что и add.gdshader, но двусторонний по умолчанию.
// Оставлен отдельным файлом ради совместимости с Serious-пресетами Add/Add DS;
// реализация одна: cull_disabled + отсечение задней грани по FRONT_FACING во fragment.

uniform sampler2D base_texture : source_color, repeat_enable, filter_nearest;
uniform vec4 base_color : source_color = vec4(1.0);
uniform bool double_sided = true;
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