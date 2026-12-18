shader_type spatial;

// Пресет INVISIBLE: узел существует в мире (трансформ, якорь, триггер), но пикселей не занимает.
// Serious Invisible = материал не рисуется: альфа 0, глубина не пишется, тени отключены,
// поэтому это дешевле, чем держать отдельный «пустой» вариант геометрии.
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;

uniform sampler2D base_texture : source_color, filter_nearest, repeat_enable;
uniform vec4 base_color : source_color = vec4(1.0);
uniform vec4 emission_color : source_color = vec4(1.0);
uniform vec2 base_tiling = vec2(1.0);
uniform float overbright = 1.0;
uniform float double_sided = 1.0;
uniform float full_bright = 0.0;
uniform float time_seconds = 0.0;

void fragment()
{
    // Маркер не рисуется ни с одной стороны: discard дешевле, чем прозрачный fragment.
    discard;
}