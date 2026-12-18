shader_type spatial;

// Пресет ADD: аддитивное свечение (SRC_ALPHA, ONE) без записи глубины — Serious Add.
// Маяки станции, витрины, экраны интерьера, угольки лавы. Одна выборка текстуры-маски.
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;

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
    // Лёгкая пульсация «дыхания» света: амплитуда мала, чтобы не мигало в HUD-стиле.
    float breathe = 0.94 + 0.06 * sin(time_seconds * 1.7);

    ALBEDO = color * breathe;
    ALPHA = clamp(texel.a * base_color.a * emission_color.a, 0.0, 1.0);
}