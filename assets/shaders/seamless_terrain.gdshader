shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;

// Низкополигональный рельеф поверхности (патч вокруг посадочной площадки).
// Цвет приходит из вершинных цветов (высота/склон, палитра планеты), шейдер
// добавляет микродеталь, направленный свет звезды и дымку горизонта.

uniform vec3 sun_direction = vec3(0.0, 0.0, 1.0);
uniform vec3 fog_color : source_color = vec3(0.55, 0.70, 0.90);
uniform float fog_start = 2.0;
uniform float fog_end = 85.0;
uniform float detail_strength : hint_range(0.0, 1.0) = 0.6;
uniform float anim_time = 0.0;
uniform float entry_heat : hint_range(0.0, 1.0) = 0.0;
uniform float low_spec : hint_range(0.0, 1.0) = 0.0;

varying vec3 v_color;
varying vec3 v_world_normal;
varying vec3 v_local_pos;

float hash12(vec2 p)
{
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

float noise2(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = hash12(i);
    float b = hash12(i + vec2(1.0, 0.0));
    float c = hash12(i + vec2(0.0, 1.0));
    float d = hash12(i + vec2(1.0, 1.0));
    return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

void vertex()
{
    v_color = COLOR.rgb;
    v_world_normal = normalize(mat3(MODEL_MATRIX) * NORMAL);
    v_local_pos = VERTEX;
}

void fragment()
{
    vec2 q = vec2(dot(v_local_pos, vec3(0.83, 0.31, 0.46)), dot(v_local_pos, vec3(-0.37, 0.52, 0.77)));
    float n1 = noise2(q * 0.85);
    float n2 = noise2((q * 3.1) + vec2(11.3, 5.7));
    float n3 = noise2((q * 9.7) + vec2(3.1, 17.4));
    float micro = 1.0 + (((n1 * 0.5) + (n2 * 0.35) + (n3 * 0.15)) - 0.5) * (0.24 + 0.20 * detail_strength);
    if (low_spec > 0.5)
    {
        micro = 1.0 + (n1 - 0.5) * (0.24 + 0.14 * detail_strength);
    }

    vec3 base = v_color * micro;
    vec3 n = normalize(v_world_normal);
    float ndl = dot(n, normalize(sun_direction));
    float lit = clamp((ndl * 0.95) + 0.28, 0.18, 1.12);
    vec3 col = base * lit;

    float dist = length(VERTEX);
    float fog_f = smoothstep(fog_start, fog_end, dist);
    col = mix(col, fog_color, fog_f);
    col = mix(col, vec3(1.0, 0.46, 0.16) * 0.7, entry_heat * 0.10 * (1.0 - fog_f));

    ALBEDO = col;
}
