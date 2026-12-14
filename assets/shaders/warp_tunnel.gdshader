shader_type canvas_item;

// Гиперпространственный туннель Dark Space для перехода-варпа (0.6–1.5 с).
//
// Алгоритмическая основа (авторский GLSL из DEMOMEME3/PROMPT.md):
//  - 2D-полярный «туннель-червоточина» (строки ~22771–22798): радужные сектора по углу,
//    лучи-спицы и радиальный спад;
//  - классический объёмный звёздный туннель (строки ~17303–17342): ощущение полёта сквозь
//    звёздную пыль; здесь звёзды — радиальные полосы в лог-полярных координатах.
// Текстуры не используются, всё процедурное. Шейдер рисует полноэкранный ColorRect
// (canvas_item): альфа вывода равна intensity, поэтому оверлей плавно проявляется и гаснет
// поверх текущего кадра, а Ps1Overlay сверху пикселизирует и дизерит результат.
//
// Цена: 3 итерации цикла (слои звёзд) + аналитические лучи/сектора/ядро; на 320×240
// эффективного разрешения укладывается в бюджет Compatibility-рендерера (ANGLE/RDP).
//
// Uniforms:
//  progress          — прогресс перехода 0..1: скорость полёта, длина полос, размер ядра.
//  intensity         — общая непрозрачность 0..1 (альфа вывода; таймлайн ведёт C#).
//  resolution        — размер вьюпорта в пикселях (задаёт C# в _Ready и на resize).
//  travel_speed      — базовая скорость полёта по туннелю (ед. log(радиуса) в секунду).
//  streak_brightness — яркость звёздных полос.
//  ray_strength      — яркость острых лучей-спиц поверх радужных секторов.
//  band_strength     — яркость радужных секторов туннеля.
//  center_glow       — яркость белого ядра в центре.
//  streak_tint       — холодный оттенок звёздных полос (тёплые звёзды смешиваются с ним).
//  core_tint         — цвет ядра.

uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float intensity : hint_range(0.0, 1.0) = 0.0;
uniform vec2 resolution = vec2(640.0, 480.0);
uniform float travel_speed : hint_range(0.0, 12.0) = 3.0;
uniform float streak_brightness : hint_range(0.0, 4.0) = 1.7;
uniform float ray_strength : hint_range(0.0, 1.5) = 0.45;
uniform float band_strength : hint_range(0.0, 1.5) = 0.55;
uniform float center_glow : hint_range(0.0, 4.0) = 1.4;
uniform vec3 streak_tint : source_color = vec3(0.72, 0.88, 1.0);
uniform vec3 core_tint : source_color = vec3(1.0, 0.96, 0.88);

const float WARP_TAU = 6.28318530718;
const int STAR_LAYERS = 3;      // 3 слоя × 1 итерация = 3 итерации цикла на пиксель
const float ANGLE_CELLS = 13.0; // ячеек по окружности (целое — нет шва на ±PI)
const float RADIAL_CELLS = 2.3; // ячеек на единицу log(радиуса)

vec4 hash42(vec2 p)
{
    vec4 p4 = fract(vec4(p.xyxy) * vec4(0.1031, 0.1030, 0.0973, 0.1099));
    p4 += dot(p4, p4.wzxy + 33.33);
    return fract((p4.xxyz + p4.yzzw) * p4.zywx);
}

// Радужный сектор из референса: серый фон 0.25 + цикл R -> G -> B по x в [0, 3).
vec3 rainbow_band(float x)
{
    float seg = floor(x);
    float f = fract(x);
    vec3 c = vec3(0.25);
    if (seg < 0.5)
    {
        c.r += 1.0 - f;
        c.g += f;
    }
    else if (seg < 1.5)
    {
        c.g += 1.0 - f;
        c.b += f;
    }
    else
    {
        c.b += 1.0 - f;
        c.r += f;
    }
    return c;
}

// Вклад одного слоя звёзд в лог-полярной сетке (u = угол/TAU, v = log(r) - пройденный путь).
// Полоса тонкая по углу и вытянута по радиусу (stretch 0..1). Возвращает цвет с яркостью.
vec3 star_layer(vec2 polar, float layer, float stretch)
{
    float fi = float(layer);
    // Сдвиги на слой, чтобы сетки не совпадали и не давали колец.
    vec2 sp = vec2(
        (polar.x + (0.37 * fi)) * ANGLE_CELLS,
        (polar.y * RADIAL_CELLS) + (0.31 * fi));

    vec2 id = floor(sp);
    vec2 f = fract(sp) - 0.5;
    vec4 h = hash42(id + vec2(11.3 * fi, 5.7 * fi));

    // Разреженность: звезда есть не в каждой ячейке.
    float present = step(0.42, h.z);

    // Смещение центра малое по радиусу и большое по углу: полоса не упирается в границу ячейки.
    vec2 d = f - vec2((h.x - 0.5) * 0.6, (h.y - 0.5) * 0.12);
    float thin = 0.035 + (0.025 * h.w);
    float len = 0.10 + (0.22 * stretch);
    float nx = d.x / thin;
    float ny = d.y / len;

    float streak = exp(-(nx * nx) - (2.0 * ny * ny)) * present;
    float brightness = streak * (0.35 + (0.65 * h.w));
    return mix(vec3(1.0, 0.88, 0.72), streak_tint, h.x) * brightness;
}

void fragment()
{
    // Координаты кадра: центр в нуле, аспект учитывается через resolution.
    vec2 p = (UV * 2.0) - 1.0;
    p.x *= resolution.x / max(resolution.y, 1.0);

    float r = max(length(p), 0.0001);
    float ang = atan(p.y, p.x);
    float lr = log(r);

    // Полёт: с ростом progress туннель ускоряется, плюс рывок вперёд за счёт progress.
    float travel = (TIME * travel_speed * (0.65 + (1.5 * progress))) + (progress * 7.0);
    float stretch = 0.15 + (0.85 * progress);

    // --- Фон и звёздные полосы (звёздный туннель) ---
    vec3 col = vec3(0.010, 0.014, 0.040) + (streak_tint * 0.04 * (1.0 - smoothstep(0.0, 1.4, r)));

    vec2 polar = vec2(ang / WARP_TAU, lr - travel);
    vec3 starsRgb = vec3(0.0);
    for (int i = 0; i < STAR_LAYERS; i++)
    {
        starsRgb += star_layer(polar, float(i), stretch);
    }

    // У самого центра ячейки становятся субпиксельными — гасим, чтобы не мерцали.
    float starMask = smoothstep(0.03, 0.22, r);
    col += starsRgb * streak_brightness * (0.55 + (0.65 * progress)) * starMask;

    // --- Радужные сектора и лучи-спицы туннеля ---
    float bandPhase = fract((ang / WARP_TAU) - (travel * 0.12)) * 3.0;
    vec3 bandColor = rainbow_band(bandPhase);

    // 14 спиц (целое — нет шва на ±PI) с лёгкой закруткой по глубине туннеля.
    float rayWave = 0.5 + (0.5 * cos((ang * 14.0) + (1.6 * sin((lr * 1.3) - (travel * 0.6))) + (travel * 0.7)));
    float spokes = rayWave * rayWave * rayWave;
    // Рёбра туннеля, бегущие от центра к краям.
    float ribs = 0.55 + (0.45 * sin((lr * 9.0) - (travel * 4.0)));

    // Стены туннеля: гасим у центра и к краям кадра.
    float wall = smoothstep(0.04, 0.5, r) / (1.0 + (r * r * 0.9));
    float warpGain = 0.55 + (0.45 * progress);

    col += bandColor * (0.45 + (1.15 * spokes)) * ribs * band_strength * wall * warpGain;
    col += mix(streak_tint, vec3(1.0), 0.35) * (spokes * spokes) * ray_strength * wall * warpGain;

    // --- Яркое ядро в центре: растёт и разгорается к концу перехода ---
    float glowRadius = mix(0.14, 0.42, progress);
    float g2 = (r * r) / (glowRadius * glowRadius);
    float core = exp(-g2);
    float halo = exp(-g2 * 0.18);
    col += core_tint * (core * (0.9 + (0.5 * progress)) * center_glow);
    col += streak_tint * (halo * 0.35 * center_glow);

    COLOR = vec4(clamp(col, 0.0, 1.0), clamp(intensity, 0.0, 1.0));
}
