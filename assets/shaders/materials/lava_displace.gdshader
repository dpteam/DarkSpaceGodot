shader_type spatial;

// Пресет LAVADISPLACE: вершинное смещение синусом по высоте и времени плюс «горящая» эмиссия.
// Амплитуда ограничена 0.75 (FlightMaterialCatalog.MaxAmplitude), на LowSpec приходит 0 —
// вершины не двигаются, остаётся плоская светящаяся жидкость. Без экранных текстур.
render_mode cull_disabled;

uniform sampler2D base_texture : source_color, filter_nearest, repeat_enable;
uniform sampler2D detail_texture : source_color, filter_nearest, repeat_enable;
uniform vec4 base_color : source_color = vec4(1.0);
uniform vec4 detail_color : source_color = vec4(1.0);
uniform vec4 emission_color : source_color = vec4(1.0);
uniform vec2 base_tiling = vec2(1.0);
uniform vec2 detail_tiling = vec2(2.0);
uniform float amplitude : hint_range(0.0, 0.75) = 0.0;
uniform float ripples = 2.4;
uniform float frequency = 0.55;
uniform float overbright = 1.0;
uniform float double_sided = 0.0;
uniform float full_bright = 1.0;
uniform float time_seconds = 0.0;

void vertex()
{
    // Serious LavaDisplace: sin((y + time·freq)·ripples)·amplitude — только по высоте.
    float wave = sin((VERTEX.y + time_seconds * frequency) * ripples);
    VERTEX.y += wave * amplitude;
}

void fragment()
{
    if (!FRONT_FACING && double_sided < 0.5)
    {
        discard;
    }

    float crust = 0.55 + 0.9 * texture(base_texture, UV * base_tiling).r;
    // Прожилки: узкая яркая полоса из второй маски, пульсирующая от того же времени.
    float vein_mask = texture(detail_texture, UV * detail_tiling + vec2(time_seconds * frequency * 0.05, 0.0)).r;
    float veins = smoothstep(0.55, 0.95, vein_mask);
    float pulse = 0.82 + 0.18 * sin(time_seconds * frequency * 3.0 + UV.x * 6.2831);
    vec3 hot = (emission_color.rgb * crust + detail_color.rgb * veins) * pulse;

    if (full_bright > 0.5)
    {
        ALBEDO = vec3(0.0);
        EMISSION = hot * overbright;
    }
    else
    {
        ALBEDO = base_color.rgb * crust * overbright;
        EMISSION = hot * 0.5;
        ROUGHNESS = 0.45;
    }
}