shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_disabled, shadows_disabled;

// Процедурная корона звезды: радиальные лучи из FBM в полярных координатах.
//
// Алгоритмическая основа вдохновлена `corona_plane_proc.glsl` из SpaceEngine:
// шум в координатах (радиус, угол), порог + sqrt для «лучистости», мягкий спад к краю
// и аддитивное смешивание. Реализация оригинальная, под Godot Shading Language.

uniform vec3 corona_color : source_color = vec3(1.0, 0.62, 0.30);
uniform float intensity : hint_range(0.0, 4.0) = 0.9;
uniform float ray_density : hint_range(0.0, 4.0) = 1.4;
uniform float ray_curvature : hint_range(0.0, 2.0) = 0.55;
uniform float falloff : hint_range(0.5, 8.0) = 2.8;
uniform float core_ratio : hint_range(0.0, 1.0) = 0.17;
uniform float seed = 0.0;

float hash13(vec3 p)
{
    p = fract(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

float noise3(vec3 p)
{
    vec3 i = floor(p);
    vec3 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float n000 = hash13(i);
    float n100 = hash13(i + vec3(1.0, 0.0, 0.0));
    float n010 = hash13(i + vec3(0.0, 1.0, 0.0));
    float n110 = hash13(i + vec3(1.0, 1.0, 0.0));
    float n001 = hash13(i + vec3(0.0, 0.0, 1.0));
    float n101 = hash13(i + vec3(1.0, 0.0, 1.0));
    float n011 = hash13(i + vec3(0.0, 1.0, 1.0));
    float n111 = hash13(i + vec3(1.0, 1.0, 1.0));
    float nx00 = mix(n000, n100, f.x);
    float nx10 = mix(n010, n110, f.x);
    float nx01 = mix(n001, n101, f.x);
    float nx11 = mix(n011, n111, f.x);
    return mix(mix(nx00, nx10, f.y), mix(nx01, nx11, f.y), f.z);
}

float fbm_rays(vec2 p)
{
    float value = 0.0;
    float amplitude = 0.5;
    for (int i = 0; i < 5; i++)
    {
        value += (sin(noise3(vec3(p, seed)) * 3.4) * 0.5 + 0.5) * amplitude;
        p = p * vec2(1.6, 1.2) + vec2(-1.2, 1.6);
        amplitude *= 0.5;
    }

    return value;
}

void vertex()
{
    // Билборд с сохранением масштаба объекта.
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
    vec2 uv0 = (UV * 2.0) - 1.0;
    float radius = length(uv0);
    if (radius > 1.0)
    {
        discard;
    }

    // Полярные координаты: угол даёт лучи, радиус — их длину.
    vec2 dir = radius > 0.0001 ? uv0 / radius : vec2(0.0);
    float angle = atan(dir.y, dir.x);

    // Лучи «закручиваются» с радиусом (ray_curvature), как в референсе.
    float twist = angle + (ray_curvature * radius * 3.0);
    vec2 ray_coord = vec2(twist * ray_density, radius * 2.2);

    float rays = fbm_rays(ray_coord);
    rays = smoothstep(0.34, 0.72, rays);
    rays = sqrt(rays);

    // Спад от поверхности звезды к краю квада.
    float outer = pow(clamp(1.0 - radius, 0.0, 1.0), falloff);
    float inner = smoothstep(core_ratio - 0.02, core_ratio + 0.07, radius);

    // Небольшой «прожектор» у самой кромки, чтобы корона не выглядела плоской.
    float hotspot = pow(clamp(1.0 - radius / max(core_ratio + 0.25, 0.001), 0.0, 1.0), 2.0) * 0.35;

    float alpha = clamp((rays * outer * inner * 1.5) + (hotspot * inner), 0.0, 1.0);

    ALBEDO = corona_color * intensity;
    ALPHA = alpha;
}
