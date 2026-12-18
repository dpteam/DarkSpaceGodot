shader_type canvas_item;

// PS1-постобработка Dark Space: пикселизация + квантование цвета + дизеринг Байера 4x4,
// плюс независимые CRT-эффекты (скан-линии, изгиб, виньетка, уголки экрана) и мягкие
// пост-эффекты (зерно, bloom, хроматическая аберрация, смаз движения).
//
// Идея: низкое эффективное разрешение, ограниченная палитра и упорядоченный дизеринг —
// как на PlayStation 1 и ранних 3D-ускорителях. Применяется поверх всей игры одним CanvasLayer.
//
// Важно: шейдер читает уже отрисованный экран (hint_screen_texture), поэтому он должен
// висеть в CanvasLayer с большим layer и быть последним в кадре.
//
// Значения uniform-ов выставляет Ps1Overlay.Apply() из VisualEffectsProfile: выключенный
// переключатель в настройках даёт 0 (эффект физически не рисуется), а не «спрятанное» значение.

uniform sampler2D screen_texture : hint_screen_texture, repeat_disable, filter_nearest;

// Главный выключатель: false — кадр копируется без изменений.
uniform bool enabled = true;

// Размер «пикселя» в экранных точках. При базовом разрешении 640×480:
// 2 → 320×240 (родное разрешение PS1), 4 → 160×120 (текст уже нечитаем).
uniform int pixel_size : hint_range(1, 16) = 2;

// Сколько уровней яркости на канал. 14 — заметные ступени без потери деталей.
// 0 или 1 — квантование выключено (палитра не ограничивается).
uniform float color_levels : hint_range(0.0, 64.0) = 14.0;

// Сила дизеринга относительно шага квантования. 0 — чистые полосы, 0.35 — мягко.
uniform float dither_strength : hint_range(0.0, 1.0) = 0.35;

// Горизонтальные скан-линии CRT (по эффективным строкам, как на 240p).
uniform float scanline_strength : hint_range(0.0, 0.25) = 0.03;

// Баррел-дисторсия кадра (выпуклый CRT). 0 — без изгиба.
uniform float curvature : hint_range(0.0, 1.0) = 0.0;

// Скругление углов и тень по краям — эффект «выпуклого экрана».
uniform bool screen_curvature = false;

// Виньетка по краям кадра (0 — выключена).
uniform float vignette_strength : hint_range(0.0, 0.8) = 0.16;

// Плёночное зерно: анимированный шум по кадру (0 — выключено).
uniform float grain_strength : hint_range(0.0, 1.0) = 0.0;

// Bloom: свечение ярких участков (0 — выключено).
uniform float bloom_strength : hint_range(0.0, 1.0) = 0.0;

// Хроматическая аберрация: расщепление RGB к краям кадра (0 — выключено).
uniform float chroma_strength : hint_range(0.0, 1.0) = 0.0;

// Смаз движения: радиальные выборки вдоль направления от центра (0 — выключено).
uniform float motion_blur : hint_range(0.0, 1.0) = 0.0;

const float bayer[16] = float[16](
     0.0 / 16.0,  8.0 / 16.0,  2.0 / 16.0, 10.0 / 16.0,
    12.0 / 16.0,  4.0 / 16.0, 14.0 / 16.0,  6.0 / 16.0,
     3.0 / 16.0, 11.0 / 16.0,  1.0 / 16.0,  9.0 / 16.0,
    15.0 / 16.0,  7.0 / 16.0, 13.0 / 16.0,  5.0 / 16.0);

// Сила баррел-дисторсии при curvature = 1. Держим маленькой: интерфейс остаётся читаемым.
const float CURVATURE_SCALE = 0.12;

// Сколько точек берём для смаза движения и bloom.
const int BLUR_TAPS = 3;
const int BLOOM_TAPS = 4;

// Порог яркости для bloom: всё темнее не светится.
const float BLOOM_THRESHOLD = 0.62;

// Амплитуда зерна при grain_strength = 1.
const float GRAIN_SCALE = 0.14;

// Смещение каналов R/B при chroma_strength = 1 (в долях экрана).
const float CHROMA_SCALE = 0.006;

// Радиус выборок bloom в пикселях экрана.
const float BLOOM_RADIUS = 2.5;

// Сглаживание кромки при экранном изгибе.
const float SCREEN_EDGE_SOFTNESS = 0.015;

vec3 sample_screen(vec2 uv) {
    return texture(screen_texture, clamp(uv, vec2(0.0), vec2(1.0))).rgb;
}

void fragment() {
    vec3 col = sample_screen(SCREEN_UV);

    if (enabled) {
        // 1. Изгиб CRT: растягиваем центр и поджимаем края кадра.
        vec2 uv = SCREEN_UV;
        if (curvature > 0.0) {
            vec2 centered = (uv * 2.0) - 1.0;
            float r2 = dot(centered, centered);
            centered *= 1.0 + (CURVATURE_SCALE * curvature * r2);
            uv = (centered * 0.5) + 0.5;
        }

        // 2. Пикселизация: одна выборка на «клетку», берём её центр.
        vec2 px = uv / SCREEN_PIXEL_SIZE;
        vec2 cell = floor(px / float(pixel_size));
        vec2 pixel_uv = ((cell * float(pixel_size)) + 0.5) * SCREEN_PIXEL_SIZE;

        // 3. Смаз движения: усредняем несколько выборок вдоль радиального направления.
        if (motion_blur > 0.0) {
            vec2 direction = (pixel_uv - vec2(0.5)) * SCREEN_PIXEL_SIZE * motion_blur * 12.0;
            col = vec3(0.0);
            for (int i = 0; i < BLUR_TAPS; i++) {
                float t = (float(i) / float(BLUR_TAPS - 1)) - 0.5;
                col += sample_screen(pixel_uv + (direction * t));
            }
            col /= float(BLUR_TAPS);
        } else {
            col = sample_screen(pixel_uv);
        }

        // 4. Дизеринг + квантование палитры.
        if (color_levels > 1.0) {
            int bx = int(mod(cell.x, 4.0));
            int by = int(mod(cell.y, 4.0));
            float threshold = bayer[by * 4 + bx] - 0.5;
            float dither = threshold * (dither_strength / color_levels);
            col = floor((col + dither) * color_levels + 0.5) / color_levels;
        }

        // 5. Скан-линии: чередуем яркость по «клеткам», чтобы полосы не размывались.
        if (scanline_strength > 0.0) {
            float line = 0.5 + (0.5 * sin(cell.y * 3.14159265));
            col *= 1.0 - (scanline_strength * line);
        }

        // 6. Bloom: четыре диагональные выборки ярких участков.
        if (bloom_strength > 0.0) {
            vec2 radius = SCREEN_PIXEL_SIZE * BLOOM_RADIUS;
            vec3 glow = vec3(0.0);
            glow += max(sample_screen(pixel_uv + vec2(radius.x, radius.y)) - BLOOM_THRESHOLD, vec3(0.0));
            glow += max(sample_screen(pixel_uv + vec2(-radius.x, radius.y)) - BLOOM_THRESHOLD, vec3(0.0));
            glow += max(sample_screen(pixel_uv + vec2(radius.x, -radius.y)) - BLOOM_THRESHOLD, vec3(0.0));
            glow += max(sample_screen(pixel_uv + vec2(-radius.x, -radius.y)) - BLOOM_THRESHOLD, vec3(0.0));
            col += (glow / float(BLOOM_TAPS)) * bloom_strength;
        }

        // 7. Хроматическая аберрация: разводим красный и синий каналы к краям.
        if (chroma_strength > 0.0) {
            vec2 offset = (pixel_uv - vec2(0.5)) * CHROMA_SCALE * chroma_strength;
            col.r = sample_screen(pixel_uv + offset).r;
            col.b = sample_screen(pixel_uv - offset).b;
        }

        // 8. Зерно: шум, меняющийся со временем.
        if (grain_strength > 0.0) {
            vec2 seed = FRAGCOORD.xy + vec2(TIME * 60.0);
            float noise = fract(sin(dot(seed, vec2(12.9898, 78.233))) * 43758.5453);
            col += (noise - 0.5) * grain_strength * GRAIN_SCALE;
        }

        // 9. Виньетка по квадрату расстояния от центра.
        if (vignette_strength > 0.0) {
            vec2 v = uv - vec2(0.5);
            float edge = clamp(dot(v, v) * 2.2, 0.0, 1.0);
            col *= 1.0 - (vignette_strength * edge);
        }

        // 10. Экранный изгиб: срезаем углы и мягко затемняем кромку.
        if (screen_curvature) {
            vec2 q = abs((uv * 2.0) - 1.0);
            float corner = pow(q.x * q.y, 4.0);
            col *= 1.0 - (corner * 0.9);
            float edge = smoothstep(1.0 - SCREEN_EDGE_SOFTNESS, 1.0, max(q.x, q.y));
            col *= 1.0 - (edge * 0.45);
        }

        col = clamp(col, 0.0, 1.0);
    }

    COLOR = vec4(col, 1.0);
}
