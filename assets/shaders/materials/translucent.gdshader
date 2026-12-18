shader_type spatial;
render_mode blend_mix, cull_disabled, depth_draw_never, shadows_disabled;

// Translucent — полупрозрачный слой Serious Engine (SRC_ALPHA, INV_SRC_ALPHA):
// стекло, дымка, щиты, пар. Глубина не пишется, сортировка — движком.
// Двусторонность — приближение через FRONT_FACING: одна выборка текстуры, без
// второго прохода; нормаль задней грани разворачивает сам движок (cull_disabled).
// full_bright переводит цвет в эмиссию (ALBEDO = 0).

uniform sampler2D base_texture : source_color, repeat_enable, filter_nearest;
uniform vec4 base_color : source_color = vec4(1.0);
uniform bool double_sided = false;
uniform bool full_bright = false;
uniform float overbright : hint_range(1.0, 2.0) = 1.0;

void fragment()
{
    if (!FRONT_FACING && !double_sided)
    {
        discard;
    }

    // Нормаль задней грани движок разворачивает сам (cull_disabled): второй раз не крутим.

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