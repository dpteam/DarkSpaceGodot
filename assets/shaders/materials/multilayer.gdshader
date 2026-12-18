shader_type spatial;

// Пресет MULTILAYER: два слоя с независимым тайлингом и alpha-смешиванием (структура кольца +
// пыль/обшивка), плюс необязательное фейковое отражение звезды. Serious MULTILAYER-семантика.
// Текстуры — модуляционные маски вокруг 1.0; отражение включается альфой reflection_color.
render_mode cull_disabled;

uniform sampler2D base_texture : source_color, filter_nearest, repeat_enable;
uniform sampler2D detail_texture : source_color, filter_nearest, repeat_enable;
uniform sampler2D reflection_texture : source_color, filter_nearest, repeat_enable;
uniform vec4 base_color : source_color = vec4(1.0);
uniform vec4 detail_color : source_color = vec4(1.0);
uniform vec4 reflection_color : source_color = vec4(0.0);
uniform vec2 base_tiling = vec2(6.0);
uniform vec2 detail_tiling = vec2(2.0);
uniform float overbright = 1.0;
uniform float double_sided = 0.0;
uniform float full_bright = 0.0;
uniform float time_seconds = 0.0;

void fragment()
{
    if (!FRONT_FACING && double_sided < 0.5)
    {
        discard;
    }

    float grain = 0.55 + 0.9 * texture(base_texture, UV * base_tiling).r;
    float dust = 0.55 + 0.9 * texture(detail_texture, UV * detail_tiling).r;
    vec3 layer_a = base_color.rgb * grain;
    vec3 layer_b = detail_color.rgb * dust;
    // Альфа detail_color — доля второго слоя (0 — только структура, 1 — только пыль).
    vec3 albedo = mix(layer_a, layer_b, clamp(detail_color.a, 0.0, 1.0));

    float refl_strength = reflection_color.a;
    vec3 gloss = vec3(0.0);
    if (refl_strength > 0.001)
    {
        float mask = texture(reflection_texture, UV * detail_tiling).r;
        float rim = pow(1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), 3.0);
        gloss = reflection_color.rgb * mask * refl_strength * (0.20 + 0.80 * rim);
    }

    if (full_bright > 0.5)
    {
        ALBEDO = vec3(0.0);
        EMISSION = albedo * overbright + gloss;
    }
    else
    {
        ALBEDO = albedo * overbright;
        EMISSION = gloss;
        METALLIC = 0.10;
        ROUGHNESS = 0.70;
    }
}