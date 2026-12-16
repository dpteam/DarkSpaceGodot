shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;

// Аддитивные линии орбит (вершинные цвета из ImmediateMesh) для орбитального обзора.

uniform float alpha : hint_range(0.0, 1.0) = 0.5;

varying vec3 v_color;

void vertex()
{
    v_color = COLOR.rgb;
}

void fragment()
{
    ALBEDO = v_color * alpha;
    ALPHA = 1.0;
}
