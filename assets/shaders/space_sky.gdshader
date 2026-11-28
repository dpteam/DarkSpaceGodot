shader_type sky;

// Процедурное звёздное небо Dark Space: звёзды, галактическая полоса и слабая туманность.
// Всё считается из направления взгляда и seed, без текстур и внешних ассетов.

uniform float seed = 0.0;
uniform float star_density : hint_range(0.0, 0.2) = 0.055;
uniform float star_brightness : hint_range(0.0, 4.0) = 1.35;
uniform vec3 nebula_color : source_color = vec3(0.10, 0.13, 0.28);
uniform float nebula_strength : hint_range(0.0, 1.0) = 0.32;
uniform float galaxy_strength : hint_range(0.0, 1.0) = 0.22;

float hash13(vec3 p)
{
    p = fract(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

float value_noise(vec3 p)
{
    vec3 i = floor(p);
    vec3 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);

    float n000 = hash13(i + vec3(0.0, 0.0, 0.0));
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
    float nxy0 = mix(nx00, nx10, f.y);
    float nxy1 = mix(nx01, nx11, f.y);
    return mix(nxy0, nxy1, f.z);
}

float fbm(vec3 p)
{
    float value = 0.0;
    float amplitude = 0.5;
    for (int octave = 0; octave < 5; octave++)
    {
        value += amplitude * value_noise(p);
        p *= 2.03;
        amplitude *= 0.5;
    }

    return value;
}

void sky()
{
    vec3 dir = normalize(EYEDIR);

    // Базовый градиент глубокого космоса.
    float horizon = smoothstep(-0.7, 0.9, dir.y);
    vec3 color = mix(vec3(0.003, 0.004, 0.010), vec3(0.010, 0.013, 0.026), horizon);

    // Галактическая полоса: наклонённая плоскость плюс крупный шум.
    float band = exp(-pow((dir.y - (dir.x * 0.28) + 0.10) / 0.26, 2.0));
    float clouds = fbm((dir * 3.1) + vec3(seed * 0.01, 0.0, 0.0));
    color += nebula_color * band * clouds * nebula_strength;
    color += nebula_color * 0.35 * band * galaxy_strength;

    // Звёзды: 3D-сетка направлений, точка внутри ячейки.
    vec3 grid = dir * 260.0;
    vec3 cell = floor(grid);
    vec3 local = fract(grid) - 0.5;
    float presence = hash13(cell + vec3(seed, seed * 0.7, seed * 1.3));
    float point = smoothstep(0.16, 0.02, length(local));

    if (presence > 1.0 - star_density && point > 0.0)
    {
        float magnitude = pow(hash13(cell + vec3(7.1, 3.7, 1.9) + seed), 5.0);
        float temperature = hash13(cell + vec3(13.0, 21.0, 5.0) + seed);
        vec3 star_color = mix(vec3(1.0, 0.82, 0.62), vec3(0.72, 0.86, 1.0), temperature);
        color += star_color * point * (0.35 + magnitude) * star_brightness;
    }

    // Очень редкие яркие звёзды с мягким ореолом.
    vec3 bright_grid = dir * 46.0;
    vec3 bright_cell = floor(bright_grid);
    vec3 bright_local = fract(bright_grid) - 0.5;
    float bright_presence = hash13(bright_cell + vec3(31.0, 17.0, 23.0) + seed);
    if (bright_presence > 0.9975)
    {
        float halo = smoothstep(0.34, 0.0, length(bright_local));
        color += vec3(0.75, 0.85, 1.0) * halo * halo * 1.6;
    }

    COLOR = color;
}
