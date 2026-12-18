namespace DarkSpace.UI.Gameplay.Photo;

/// <summary>
/// Экранный шейдер фильтров фоторежима: без внешних ассетов, простые операции
/// <c>canvas_item</c>, совместимые с Compatibility/ANGLE и LowSpec (одна выборка, для CRT — три).
/// </summary>
/// <remarks>
/// Общий для полётного фоторежима и фотосессии вне полёта (станция/поверхность/интерьер),
/// чтобы фильтры выглядели одинаково в любом контексте и не дублировали код.
/// </remarks>
public static class PhotoFilterShader
{
    /// <summary>Исходник шейдера; параметр <c>mode</c> — числовое значение <c>PhotoFilter</c>.</summary>
    public const string Source = """
        shader_type canvas_item;

        uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_nearest;
        uniform int mode = 0;

        const float bayer[16] = float[16](
             0.0 / 16.0,  8.0 / 16.0,  2.0 / 16.0, 10.0 / 16.0,
            12.0 / 16.0,  4.0 / 16.0, 14.0 / 16.0,  6.0 / 16.0,
             3.0 / 16.0, 11.0 / 16.0,  1.0 / 16.0,  9.0 / 16.0,
            15.0 / 16.0,  7.0 / 16.0, 13.0 / 16.0,  5.0 / 16.0);

        void fragment() {
            vec2 uv = SCREEN_UV;
            vec3 col = texture(screen_texture, uv).rgb;
            if (mode == 1) {
                vec2 cell = floor(FRAGCOORD.xy / 2.0);
                vec2 puv = (cell * 2.0 + 0.5) * SCREEN_PIXEL_SIZE;
                col = texture(screen_texture, puv).rgb;
                int bx = int(mod(cell.x, 4.0));
                int by = int(mod(cell.y, 4.0));
                float threshold = bayer[by * 4 + bx] - 0.5;
                col = floor((col + threshold * (0.60 / 10.0)) * 10.0 + 0.5) / 10.0;
                col *= 1.0 - 0.14 * (0.5 + 0.5 * sin(cell.y * 3.14159265));
                vec2 v = uv - vec2(0.5);
                col *= 1.0 - 0.28 * clamp(dot(v, v) * 2.0, 0.0, 1.0);
            } else if (mode == 2) {
                float lum = dot(col, vec3(0.299, 0.587, 0.114));
                lum = clamp((lum - 0.5) * 1.16 + 0.5, 0.0, 1.0);
                col = vec3(lum) * vec3(0.94, 0.98, 1.04);
            } else if (mode == 3) {
                float lum = dot(col, vec3(0.299, 0.587, 0.114));
                col = vec3(lum) * vec3(1.07, 0.94, 0.74) + vec3(0.06, 0.03, 0.0);
            } else if (mode == 4) {
                float scan = 0.72 + 0.28 * step(0.5, fract(FRAGCOORD.y * 0.5));
                float shift = 1.3 * SCREEN_PIXEL_SIZE.x;
                vec3 r = texture(screen_texture, uv + vec2(shift, 0.0)).rgb;
                vec3 b = texture(screen_texture, uv - vec2(shift, 0.0)).rgb;
                col = vec3(r.r, col.g, b.b) * scan;
                vec2 v = uv - vec2(0.5);
                col *= 1.0 - 0.36 * clamp(dot(v, v) * 2.2, 0.0, 1.0);
            }

            COLOR = vec4(clamp(col, 0.0, 1.0), 1.0);
        }
        """;
}