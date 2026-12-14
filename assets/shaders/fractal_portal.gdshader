shader_type canvas_item;

// ============================================================================
// Фрактальный портал Dark Space — процедурный полноэкранный портал для смены
// сцен меню и экранов загрузки (замена warp-туннеля WarpOverlay).
//
// Источник (референс владельца проекта): docs/ref-fractal-portal.glsl.txt —
// краткая запись авторского Shadertoy-шейдера «fractal tunnel portal».
// Лицензия в референсе не указана, поэтому перенесён только алгоритм (идеи и
// формулы), оригинальный текст не копировался. Формулы сверены построчно с
// docs/ref-fractal-portal.glsl.txt.
//
// Что изменено при порте в Godot Shading Language (GLSL ES 3.0, Compatibility):
//  - полноэкранный canvas_item: координаты берутся из UV + resolution, без
//    текстур и iMouse;
//  - mat2 R(a): в GLSL mat2(vec4) заполняет матрицу по столбцам, в Godot
//    mat2(vec2, vec2) тоже принимает векторы-столбцы, поэтому
//    mat2(vec2(cos(a), cos(a+33)), vec2(cos(a+11), cos(a))) — точный аналог;
//  - mat3(-X, cross(X,Z), Z) собран из vec3-столбцов; умножение row-vector на
//    mat3 в Godot совпадает с GLSL: D = Z - X*x + cross(X,Z)*y;
//  - vec3(Z.z, 0, -Z) из референса — это vec3(Z.z, 0, -Z.x) (правый вектор
//    камеры в горизонтальной плоскости);
//  - накопление света (light) в map() передаётся как inout-параметр: в шейдерах
//    Godot нет глобальных изменяемых переменных;
//  - число итераций марша задаётся uniform quality: 1..4 → 20/32/44/50 шагов
//    (по умолчанию 2 = 32 шага; 50 = эталон референса);
//  - T = TIME * speed * 6 + progress * 18 + seed * 37: совместимость с
//    таймлайном WarpOverlay + разгон камеры вдоль трассы и мягкое усиление
//    яркости к концу перехода;
//  - вывод: tanh(o*o/4e8) (tanh в Godot Shading Language есть) → экспозиция,
//    оттенок и clamp в [0,1]; альфа = intensity (оверлей проявляется и гаснет
//    поверх текущего кадра).
//
// Совместимость с WarpOverlay.cs (src/UI/Overlays/WarpOverlay.cs):
//  progress   — 0..1, прогресс перехода (C# двигает 0→1); сдвигает T на 18 и
//               к концу слегка усиливает яркость.
//  intensity  — 0..1, непрозрачность (альфа вывода); C# ведёт плавное
//               появление/затухание.
//  resolution — размер вьюпорта в пикселях (C# ставит в _Ready и на resize);
//               из него берётся аспект: coord = (UV - .5) * vec2(res.x/res.y, 1),
//               что эквивалентно (u - res/2)/res.y из референса.
//  Остальные uniform-ы при значениях по умолчанию (speed=1, exposure=1,
//  portal_tint=белый, seed=0, quality=2) дают картинку референса; из C# их
//  можно не задавать.
//
// Использование: полноэкранный ColorRect (FullRect, mouse_filter=Ignore) с
// ShaderMaterial на слое ниже Ps1Overlay (как у WarpOverlay, слой 90), чтобы
// PS1-постобработка пикселизировала и дизерила портал. Подходит и для меню
// (портал-фон), и для загрузки: C# просто ведёт progress/intensity.
//
// Производительность (оценка по коду): на пиксель до quality шагов марша,
// каждый шаг — один вызов map(): P(z) (2 cos), коридор, 2 слоя Menger
// (fract/abs/min/max), orb() (2 sin + sin + cos + tan + length) и накопление
// света. При quality=2 (32 шага) это до 32 вызовов map() на пиксель
// (цикл прерывается при d>=50) ≈ 9.8 млн map() на кадр 640×480; quality=4
// (50 шагов) ≈ 15.4 млн. Для RDP/ANGLE (программный рендер) рекомендуются
// quality=1–2 и/или отрисовка в SubViewport 320×240 с растяжением (PS1-стиль
// это допускает); quality=4 — эталон и мощные GPU.
//
// Uniforms:
//  progress    — прогресс перехода 0..1: сдвиг камеры (T += progress*18) и
//                усиление яркости до +35% к концу.
//  intensity   — общая непрозрачность 0..1 (альфа вывода).
//  resolution  — размер вьюпорта в пикселях (аспект).
//  quality     — качество 1..4: 20 / 32 / 44 / 50 шагов марша (по умолчанию 2).
//  speed       — множитель скорости полёта (T = TIME * speed * 6).
//  exposure    — экспозиция после tanh-тонмаппинга (1 = как в референсе).
//  portal_tint — цветовой множитель в выходном (дисплейном) пространстве,
//                (1,1,1) = оригинальная тёпло-холодная палитра референса.
//  seed        — фазовый сдвиг трассы/времени (T += seed * 37), 0 = без сдвига.

uniform float progress : hint_range(0.0, 1.0) = 0.0;
uniform float intensity : hint_range(0.0, 1.0) = 1.0;
uniform vec2 resolution = vec2(640.0, 480.0);
uniform int quality : hint_range(1, 4) = 2;
uniform float speed : hint_range(0.0, 4.0) = 1.0;
uniform float exposure : hint_range(0.0, 4.0) = 1.0;
uniform vec3 portal_tint = vec3(1.0);
uniform float seed = 0.0;

// Таблица шагов марша по уровням quality.
const int MARCH_STEPS_Q1 = 20;
const int MARCH_STEPS_Q2 = 32;
const int MARCH_STEPS_Q3 = 44;
const int MARCH_STEPS_Q4 = 50;
const int MARCH_STEPS_MAX = 50;   // верхняя граница цикла (эталон = 50)
const float MARCH_MAX_DIST = 50.0;
const float ORB_RADIUS = 0.01;

// Трасса камеры и орбиты: P(z) = (16 cos(z*.05), 8 cos(z*.1), z).
vec3 path_P(float z)
{
    return vec3(cos(z * 0.05) * 16.0, cos(z * 0.1) * 8.0, z);
}

// Матрица поворота камеры R(a). В GLSL mat2(vec4(ct, c(a+33), c(a+11), ct))
// заполняет столбцы; в Godot mat2(vec2, vec2) тоже принимает столбцы.
mat2 rot_R(float a)
{
    return mat2(vec2(cos(a), cos(a + 33.0)), vec2(cos(a + 11.0), cos(a)));
}

// Расстояние до светящейся сферы-ориентира, летящей впереди камеры.
float orb(vec3 p, float T)
{
    vec3 q = path_P(p.z);
    vec3 center = vec3(
        q.x + sin(p.z * 0.4) * 0.4,
        q.y + sin(sin(p.z * 0.3) + T) * 0.5,
        5.0 + T + tan(cos(T * 0.2) * 0.5) * 3.2);
    return length(p - center);
}

// Один слой Menger-решётки: крестовые полости в ячейках размера s,
// относительная ширина полости = 1/hole.
float menger_layer(vec3 q, float s, float hole)
{
    vec3 p = abs(fract(q / s) * s - s * 0.5);
    float cross_d = min(max(p.x, p.y), min(max(p.y, p.z), max(p.x, p.z)));
    return cross_d - s / hole;
}

// Фрактал из двух слоёв Menger (s=4; s/=scale; hole — делитель полости):
//  слой 1: scale=1, hole=6,   объединение (min) — крупные кубические рёбра;
//  слой 2: scale=4, hole=3.5, пересечение (max) — мелкая решётка внутри них.
float fractal(vec3 q)
{
    float s = 4.0;
    float d = 9.0e9;
    s /= 1.0;
    d = min(d, menger_layer(q, s, 6.0));
    s /= 4.0;
    d = max(d, menger_layer(q, s, 3.5));
    return d;
}

// Поле расстояний сцены + накопление света орба (light — inout-аккумулятор).
float map(vec3 q, float T, inout float light)
{
    vec3 p = q;
    p.xy -= path_P(p.z).xy;
    p.y += 0.1;
    // Извилистый коридор: s = max(1-|x|, 1-|y|).
    float s = max(1.0 - abs(p.x), 1.0 - abs(p.y));
    s = min(s, fractal(p));
    float o = orb(q, T) - ORB_RADIUS;
    s = min(s, o);
    light += 1.0 / max(o, 0.001);
    // Нижняя граница -q.y-5.35 отсекает пространство под коридором.
    return min(o, max(-q.y - 5.35, s));
}

// Число шагов марша по uniform quality (1..4 → 20/32/44/50).
int march_steps()
{
    if (quality <= 1)
    {
        return MARCH_STEPS_Q1;
    }
    if (quality == 2)
    {
        return MARCH_STEPS_Q2;
    }
    if (quality == 3)
    {
        return MARCH_STEPS_Q3;
    }
    return MARCH_STEPS_Q4;
}

void fragment()
{
    // Аспект из resolution (C# обновляет на resize); при 640×480 = 1.3333.
    float aspect = resolution.x / max(resolution.y, 1.0);
    // Координаты как в референсе: (u - res/2)/res.y = (UV - .5) * vec2(aspect, 1).
    vec2 coord = (UV - 0.5) * vec2(aspect, 1.0);

    // Время: в референсе T = TIME*6; speed — множитель, progress двигает камеру
    // вдоль трассы к финалу перехода, seed — фазовый сдвиг.
    float T = (TIME * speed * 6.0) + (progress * 18.0) + (seed * 37.0);

    // Камера: положение на трассе P(T), взгляд на P(T+3), правый вектор X.
    vec3 ro = path_P(T);
    vec3 Z = normalize(path_P(T + 3.0) - ro);
    vec3 X = normalize(vec3(Z.z, 0.0, -Z.x));

    // Луч: R(sin(T*.2)*.3) * coord — лёгкое покачивание камеры;
    // vec3(rc, 1) * mat3(-X, cross(X,Z), Z) = Z - X*rc.x + cross(X,Z)*rc.y.
    vec2 rc = rot_R(sin(T * 0.2) * 0.3) * coord;
    vec3 D = vec3(rc, 1.0) * mat3(-X, cross(X, Z), Z);

    // Марш: пока d<50 и не исчерпаны шаги quality;
    // s = .01 + .65*abs(map(p)); o копит цвет и свет орба как в референсе.
    int steps = march_steps();
    float d = 0.0;
    float light = 0.0;
    vec4 o = vec4(0.0);
    for (int i = 0; i < MARCH_STEPS_MAX; i++)
    {
        if (i >= steps || d >= MARCH_MAX_DIST)
        {
            break;
        }
        vec3 p = ro + D * d;
        float s = 0.01 + (0.65 * abs(map(p, T, light)));
        d += s;
        o += (vec4(2.0, 10.0, 4.0, 0.0) / s) + (60.0 * vec4(2.0, 1.0, 8.0, 0.0) * (light / d));
    }

    // Тонмаппинг референса: o = tanh(o*o/4e8).
    vec3 col = tanh(o.rgb * o.rgb / 4.0e8);

    // Экспозиция и оттенок; к концу перехода (progress→1) мягко разгораемся.
    col *= exposure * portal_tint * (1.0 + (0.35 * progress * progress));

    COLOR = vec4(clamp(col, 0.0, 1.0), clamp(intensity, 0.0, 1.0));
}
