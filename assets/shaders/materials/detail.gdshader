shader_type spatial;

// Пресет DETAIL: базовый слой плюс вторая текстура детали. Обе текстуры — модуляционные маски
// вокруг 1.0 (Serious-семантика DST_COLOR · SRC_COLOR), поэтому средняя яркость поверхности не
// «съедается» вторым слоем. Одна выборка на слой, без экранных текстур.
render_mode cull_disabled;

uniform sampler2D base_texture : source_color, filter_nearest, repeat_enable;
uniform sampler2D detail_texture : source_color, filter_nearest, repeat_enable;
uniform vec4 base_color : source_color = vec4(1.0);
uniform vec4 detail_color : source_color = vec4(1.0);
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
    float grime = 0.55 + 0.9 * texture(detail_texture, UV * detail_tiling).r;
    // Цвет детали подмешивается к тинту, а не умножает его целиком: швы темнее/светлее,
    // но панель не уходит в чёрный.
    vec3 tinted = base_color.rgb * mix(vec3(1.0), detail_color.rgb, 0.35);
    vec3 albedo = tinted * grain * grime;

    if (full_bright > 0.5)
    {
        ALBEDO = vec3(0.0);
        EMISSION = albedo * overbright;
    }
    else
    {
        ALBEDO = albedo * overbright;
        METALLIC = 0.05;
        ROUGHNESS = 0.85;
    }
}