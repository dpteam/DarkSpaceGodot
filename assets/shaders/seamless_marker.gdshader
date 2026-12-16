shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;

// Бильборд-маркер для объектов, которые на орбитальной дистанции меньше пикселя:
// планеты (точка + ореол), станция (ромб-прицел), звезда (гало/блик).
// Масштаб узла задаётся из C# так, чтобы угловой размер был не меньше заданного.

uniform vec3 marker_color : source_color = vec3(1.0);
uniform float alpha : hint_range(0.0, 1.0) = 1.0;
// 0 — планета, 1 — станция, 2 — звезда.
uniform float marker_kind = 0.0;
uniform float anim_time = 0.0;

void vertex()
{
    MODELVIEW_MATRIX = VIEW_MATRIX * mat4(
        INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]);
    MODELVIEW_MATRIX = MODELVIEW_MATRIX * mat4(
        vec4(length(MODEL_MATRIX[0].xyz), 0.0, 0.0, 0.0),
        vec4(0.0, length(MODEL_MATRIX[1].xyz), 0.0, 0.0),
        vec4(0.0, 0.0, length(MODEL_MATRIX[2].xyz), 0.0),
        vec4(0.0, 0.0, 0.0, 1.0));
}

void fragment()
{
    vec2 p = (UV * 2.0) - 1.0;
    float r = length(p);
    vec3 col = vec3(0.0);
    float a = 0.0;

    if (marker_kind < 0.5)
    {
        // Планета: яркая точка + мягкий ореол.
        float core = smoothstep(0.20, 0.05, r);
        float halo = pow(clamp(1.0 - r, 0.0, 1.0), 2.4);
        col = marker_color * ((core * 1.7) + (halo * 0.55));
        a = clamp((core * 1.2) + (halo * 0.6), 0.0, 1.0);
    }
    else if (marker_kind < 1.5)
    {
        // Станция: ромб-прицел с пульсирующим центром.
        vec2 q = abs(p);
        float diamond = q.x + q.y;
        float ring = smoothstep(0.075, 0.0, abs(diamond - 0.62));
        float core = smoothstep(0.16, 0.03, r);
        float pulse = 0.75 + 0.25 * sin(anim_time * 2.4);
        col = marker_color * ((ring * 1.25) + (core * 1.8 * pulse));
        a = clamp((ring * 0.95) + (core * 0.9), 0.0, 1.0);
    }
    else
    {
        // Звезда: яркое ядро и широкое гало с лёгкими лучами.
        float core = smoothstep(0.30, 0.06, r);
        float halo = pow(clamp(1.0 - r, 0.0, 1.0), 3.2);
        float angle = atan(p.y, p.x);
        float rays = pow(abs(cos(angle * 2.0)), 18.0) * pow(clamp(1.0 - r, 0.0, 1.0), 4.0);
        col = marker_color * ((core * 1.6) + (halo * 0.85) + (rays * 0.5));
        a = clamp((core * 1.1) + (halo * 0.85) + (rays * 0.4), 0.0, 1.0);
    }

    ALBEDO = col * alpha;
    ALPHA = clamp(a * alpha, 0.0, 1.0);
}
