shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled;

// Поверхность звезды: лимб-затемнение и конвективная грануляция.
// Всё процедурное, без текстур; цвет задаётся спектральным классом из C#.

uniform vec3 star_color : source_color = vec3(1.0, 0.55, 0.25);
uniform vec3 hot_color : source_color = vec3(1.0, 0.93, 0.80);
uniform float energy : hint_range(0.0, 8.0) = 2.0;
uniform float granulation : hint_range(0.0, 1.0) = 0.4;
uniform float seed = 0.0;

varying vec3 object_normal;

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

void vertex()
{
    // В вершинном шейдере NORMAL — в пространстве модели.
    object_normal = normalize(NORMAL);
}

void fragment()
{
    // NORMAL в пространстве вида, VIEW — направление на камеру.
    vec3 n_view = normalize(NORMAL);
    vec3 v = normalize(VIEW);
    float mu = clamp(dot(n_view, v), 0.0, 1.0);

    // Лимб-затемнение: к краю диск темнее и краснее. Показатель < 1 делает переход мягче.
    float limb = pow(mu, 0.45);

    // Грануляция и пятна — в пространстве объекта, иначе шум по view-space NORMAL
    // «прилипает» к камере и не вращается вместе со звездой.
    vec3 n = normalize(object_normal);
    float cells = noise3((n * 9.0) + vec3(seed));
    float fine = noise3((n * 27.0) - vec3(seed * 0.7));
    float texture = mix(1.0, (0.55 + (0.45 * cells)) * (0.78 + (0.22 * fine)), granulation);

    // Тёмные пятна: редкие области ниже среднего по крупному шуму.
    float spots = smoothstep(0.72, 0.88, noise3((n * 4.5) + vec3(seed * 1.7)));
    texture *= 1.0 - (spots * 0.35);

    vec3 color = mix(star_color * 0.45, hot_color, limb);
    color *= texture * energy * mix(0.35, 1.0, limb);

    // В unshaded-режиме итоговый цвет задаёт ALBEDO; EMISSION здесь удвоил бы яркость.
    ALBEDO = color;
}
