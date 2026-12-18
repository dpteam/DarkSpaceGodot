shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_opaque, shadows_disabled;

// Color — плоский незатенённый цвет Serious Engine (COLOR): маркеры, отладочная
// геометрия и простые заливки без текстуры. Текстура не выбирается вообще.
// base_color.a < 1 даёт мягкое затухание (blend_mix), double_sided — тот же
// приём с FRONT_FACING, без второго прохода и без второго варианта шейдера.

uniform vec4 base_color : source_color = vec4(1.0);
uniform bool double_sided = false;

void fragment()
{
    if (!FRONT_FACING && !double_sided)
    {
        discard;
    }

    ALBEDO = base_color.rgb;
    ALPHA = clamp(base_color.a, 0.0, 1.0);
}