shader_type canvas_item;

// PS1-постобработка Dark Space: пикселизация + квантование цвета + дизеринг Байера 4x4.
//
// Идея: низкое эффективное разрешение, ограниченная палитра и упорядоченный дизеринг —
// как на PlayStation 1 и ранних 3D-ускорителях. Применяется поверх всей игры одним CanvasLayer.
//
// Важно: шейдер читает уже отрисованный экран (hint_screen_texture), поэтому он должен
// висеть в CanvasLayer с большим layer и быть последним в кадре.

uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_nearest;

// Размер «пикселя» в экранных точках. При базовом разрешении 640×480:
// 2 → 320×240 (родное разрешение PS1), 4 → 160×120 (текст уже нечитаем).
uniform int pixel_size : hint_range(1, 16) = 2;

// Сколько уровней яркости на канал. 14 — заметные ступени без потери деталей.
uniform float color_levels : hint_range(2.0, 64.0) = 14.0;

// Сила дизеринга относительно шага квантования. 0 — чистые полосы, 0.35 — мягко.
uniform float dither_strength : hint_range(0.0, 1.0) = 0.35;

// Отключение эффекта без пересоздания материала (для скриншотов и отладки).
uniform bool enabled = true;

// Слабые горизонтальные скан-линии (по эффективным строкам, как на 240p CRT).
uniform float scanline_strength : hint_range(0.0, 0.2) = 0.03;

// Виньетка по краям кадра (0 — выключена).
uniform float vignette_strength : hint_range(0.0, 0.8) = 0.16;

const float bayer[16] = float[16](
     0.0 / 16.0,  8.0 / 16.0,  2.0 / 16.0, 10.0 / 16.0,
    12.0 / 16.0,  4.0 / 16.0, 14.0 / 16.0,  6.0 / 16.0,
     3.0 / 16.0, 11.0 / 16.0,  1.0 / 16.0,  9.0 / 16.0,
    15.0 / 16.0,  7.0 / 16.0, 13.0 / 16.0,  5.0 / 16.0);

void fragment() {
    vec3 col;
    if (!enabled) {
        col = texture(screen_texture, SCREEN_UV).rgb;
    } else {
        // Одна выборка на «клетку»: берём центр блока, чтобы не ловить края.
        vec2 cell = floor(FRAGCOORD.xy / float(pixel_size));
        vec2 uv = (cell * float(pixel_size) + 0.5) * SCREEN_PIXEL_SIZE;
        col = texture(screen_texture, uv).rgb;

        // Упорядоченный дизеринг: сдвигаем значение перед квантованием.
        int bx = int(mod(cell.x, 4.0));
        int by = int(mod(cell.y, 4.0));
        float threshold = bayer[by * 4 + bx] - 0.5;
        float dither = threshold * (dither_strength / color_levels);

        col = floor((col + dither) * color_levels + 0.5) / color_levels;

        // Скан-линии: чередуем яркость по «клеткам» (эффективным строкам),
        // чтобы полосы не размазывались пикселизацией.
        if (scanline_strength > 0.0) {
            float line = 0.5 + (0.5 * sin(cell.y * 3.14159265));
            col *= 1.0 - (scanline_strength * line);
        }
    }

    if (vignette_strength > 0.0) {
        vec2 v = SCREEN_UV - vec2(0.5);
        float edge = clamp(dot(v, v) * 2.2, 0.0, 1.0);
        col *= 1.0 - (vignette_strength * edge);
    }

    COLOR = vec4(clamp(col, 0.0, 1.0), 1.0);
}
