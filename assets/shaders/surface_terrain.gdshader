shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_disabled;

// Dark Space — низкополигональный рельеф посадочного участка (spatial, Compatibility/ANGLE).
// Геометрия и высоты строятся в Core (SurfaceLayout.HeightAt); шейдер только раскрашивает
// вершины по палитре типа планеты, добавляет процедурную зернистость, эмиссию (лава/токсины/
// кристаллы) и дымку к горизонту. Внешних текстур нет; low_spec=1 убирает вторую октаву шума.

uniform vec4 color_low : source_color = vec4(0.12, 0.11, 0.10, 1.0);
uniform vec4 color_mid : source_color = vec4(0.36, 0.31, 0.26, 1.0);
uniform vec4 color_high : source_color = vec4(0.58, 0.56, 0.52, 1.0);
uniform vec4 color_accent : source_color = vec4(0.24, 0.20, 0.18, 1.0);
uniform vec4 emissive_color : source_color = vec4(1.0, 0.35, 0.1, 1.0);
uniform float emissive_strength = 0.0;
uniform vec4 fog_color : source_color = vec4(0.45, 0.58, 0.72, 1.0);
uniform float fog_density = 0.009;
uniform float seed = 0.0;
uniform float low_spec = 0.0;

varying vec2 surface_uv;
varying vec4 vertex_tint;

float hash21(vec2 p) {
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

float vnoise(vec2 p) {
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - 2.0 * f);
    float a = hash21(i);
    float b = hash21(i + vec2(1.0, 0.0));
    float c = hash21(i + vec2(0.0, 1.0));
    float d = hash21(i + vec2(1.0, 1.0));
    return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

void vertex() {
    surface_uv = VERTEX.xz;
    vertex_tint = COLOR;
}

void fragment() {
    vec2 p = surface_uv;
    float n1 = vnoise((p * 0.075) + vec2(seed * 0.37, seed * 0.11));
    float detail = 0.5;
    if (low_spec < 0.5) {
        detail = (vnoise((p * 0.29) + vec2(seed * 0.7, -seed * 0.3)) * 0.65)
            + (vnoise((p * 0.71) - vec2(seed * 0.2, seed * 0.5)) * 0.35);
    } else {
        detail = vnoise((p * 0.29) + vec2(seed * 0.7, -seed * 0.3));
    }

    float height_factor = clamp(((n1 - 0.35) * 1.65) + ((detail - 0.5) * 0.35), 0.0, 1.0);
    vec3 col = mix(color_low.rgb, color_mid.rgb, smoothstep(0.0, 0.5, height_factor));
    col = mix(col, color_high.rgb, smoothstep(0.52, 1.0, height_factor));

    // vertex_tint.r — маска акцента (склоны/гребни/кромка площадки), .g — вариация тона.
    float accent = clamp(vertex_tint.r, 0.0, 1.0);
    col = mix(col, color_accent.rgb, accent * 0.62);
    col *= 0.86 + (0.28 * vertex_tint.g);

    // Крупная пиксельная зернистость (PS1): не шумит на 640×480.
    float grain = 0.92 + (0.16 * hash21(floor(p * 0.55)));
    col *= grain;

    ALBEDO = col;
    ROUGHNESS = 0.96;
    SPECULAR = 0.04;
    float glow_mask = clamp(accent + (0.25 * smoothstep(0.62, 1.0, height_factor)), 0.0, 1.0);
    EMISSION = emissive_color.rgb * emissive_strength * glow_mask;

    // Дымка к горизонту: сцена в view-space, VERTEX в fragment — позиция относительно камеры.
    float distance_to_camera = length(VERTEX);
    float fog = 1.0 - exp(-distance_to_camera * fog_density);
    fog = clamp(fog, 0.0, 0.9);
    ALBEDO = mix(ALBEDO, fog_color.rgb, fog);
    EMISSION += fog_color.rgb * fog * 0.18;
}
