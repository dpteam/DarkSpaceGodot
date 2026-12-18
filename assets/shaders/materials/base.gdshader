shader_type spatial;

// Пресет BASE (+ опциональные фейковые слои SPECULAR/REFLECTION) в духе Seriously Engine.
// Один материал обслуживает корпус корабля и станции: базовый слой, блик и отражение включаются
// альфа-каналом своего цвета (0 — слой выключен), поэтому LowSpec не платит за лишние выборки.
// Никаких SCREEN_TEXTURE/DEPTH_TEXTURE и cubemap — Compatibility/ANGLE, PS1-бюджет.
//
// Текстура трактуется как модуляционная маска вокруг 1.0 (0.55 + 0.9·tex), а не как альбедо:
// процедурный шум не затемняет тинт и не требует подгонки средней яркости.
//
// Двусторонность — runtime-флаг: cull_disabled всегда, задние грани отбрасываются в fragment,
// чтобы не держать два варианта материала (Serious BASE_DOUBLE_SIDED).
render_mode cull_disabled;

uniform sampler2D base_texture : source_color, filter_nearest, repeat_enable;
uniform sampler2D specular_texture : source_color, filter_nearest, repeat_enable;
uniform sampler2D reflection_texture : source_color, filter_nearest, repeat_enable;
uniform vec4 base_color : source_color = vec4(1.0);
uniform vec4 specular_color : source_color = vec4(0.0);
uniform vec4 reflection_color : source_color = vec4(0.0);
uniform vec2 base_tiling = vec2(1.0);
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
    vec3 albedo = base_color.rgb * grain;

    // Фейковый блик: маска блика × цвет × сила; край ярче центра (дешёвый «френель»).
    vec3 gloss = vec3(0.0);
    float spec_strength = specular_color.a;
    if (spec_strength > 0.001)
    {
        float mask = texture(specular_texture, UV * detail_tiling).r;
        float rim = pow(1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), 2.0);
        gloss += specular_color.rgb * mask * spec_strength * (0.30 + 0.70 * rim);
    }

    // Фейковое отражение: та же маска, но шире и слабее — «глянец» обшивки без cubemap.
    float refl_strength = reflection_color.a;
    if (refl_strength > 0.001)
    {
        float mask = texture(reflection_texture, UV * base_tiling * 0.5).r;
        float rim = pow(1.0 - clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0), 3.0);
        gloss += reflection_color.rgb * mask * refl_strength * (0.15 + 0.85 * rim);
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
        METALLIC = 0.15;
        ROUGHNESS = 0.60;
    }
}