shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;

// Invisible — пресет «ничего не рисует»: коллайдеры-якоря, зоны триггеров,
// служебные узлы бесшовного мира. Материал нужен, чтобы узел существовал в общей
// сцене, но не попадал в кадр, не писал глубину и не отбрасывал тени.

void fragment()
{
    discard;
}