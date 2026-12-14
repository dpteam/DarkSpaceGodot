shader_type canvas_item;
render_mode blend_mix;

// ============================================================================
// Dark Space — процедурная «камера лунного ровера» (PS1 640×480, concept HUD).
//
// ИСТОЧНИК: прототип владельца проекта «lunar rover camera» (Shadertoy),
// docs/ref-rover-camera.glsl.txt. Оригинал рисует низковысотный raymarch
// лунного рельефа от камеры, идущей по орбитальному пути, звёзды в небе и
// миникарту в левом нижнем углу. Текстур (iChannel) в порте нет — они
// заменены процедурной палитрой реголита; iMouse не используется.
//
// ЧТО ПЕРЕНЕСЕНО ИЗ РЕФЕРЕНСА:
//   c_timeMultiplier = 0.25; scaledTime = TIME * speed * 0.25;
//   c_maxVisibilityDistance = 7 (uniform max_visibility);
//   hash(n)   = fract(sin(n) * 43758.5453123);
//   noised(x) — 2D value noise с аналитическими производными: квинтическая
//     интерполяция u = f³(f(6f−15)+10), du/df = 30·f²(f(f−2)+1), 4 угла
//     решётки, тайл 1024 ячейки (координаты решётки заворачиваются mod 1024);
//   HeightAtPos(P): P *= .5; 3 октавы; M2 = mat2(1.6, −1.2, 1.2, 1.6);
//     n = noised(P); d += n.yz; height += mag * n.x / (1 + dot(d,d));
//     P = M2 * P; mag *= .5; return height * .5 + .5;
//   NormalAtPos(p): eps = .01; конечные разности HeightAtPos, normalize;
//   path(t) = vec2(cos(0.2 + 0.0525·t), sin(0.1 + 0.07425·t));
//   CameraPointInTime(t) = vec3(path(t).x·16, HeightAtPos(path(t)·16) + .2,
//                               path(t).y·16);
//   камера: pos = CameraPointInTime(t), at = CameraPointInTime(t + .01),
//     up = mix(NormalAtPos(pos.xz), (0,1,0), .75),
//     fwd2 = normalize(at − pos), left = normalize(cross(fwd2, up)),
//     fwd = normalize(cross(up, left));
//   вид: viewWidth = 6, viewHeight = 6·res.y/res.x, distance = 6;
//     percent = fragCoord/res − .5;
//     rayDir = normalize(fwd·6 − left·percent.x·viewWidth + up·percent.y·viewHeight);
//   ShadePoint: diffuse = mix(tex1, tex2, pos.y·2) → процедурная палитра;
//     reverseLightDir = normalize(1, 1, −1); light = 1; ambient = .1;
//     color = ambient + diffuse·light·dp; туман pow(t/7, 1) → в чёрный;
//   HandleRay: шаг deltaT = max(.01·t, (pos.y − height)·.5), t до 7; при
//     пересечении — линейная доводка t между предыдущим и текущим шагами;
//   DrawUI: borderX = int(res.x·.2)+1, borderY = int(res.y·.8)−1,
//     bufferX = int(res.x·.05), bufferY = int(res.y·.05),
//     pixelX = int(fragCoord.x) − bufferX, pixelY = int(fragCoord.y) + bufferY;
//     зелёная рамка, тёмно-зелёная сетка (mod(...) < 0.1), красно/жёлтые линии
//     цели, мигающий маркер ((sin(t·50)+1)·.5) в
//     minimapTarget = ((path(t)+1)·.1 + (0,.8))·res.xy; в миникарте
//     возвращается true — пиксель рисуется только цветом UI;
//   звёзды: starXf = (atan(rd.x, rd.z)+3.14)/6.28, starYf = asin(rd.y)/1.57,
//     дискретные ячейки, тест starTest = 7 + starX·starY·13,
//     value = abs(mod(starTest, 5000)); 0 < value < 1 → серый value·.5 + .5.
//
// ЧТО АДАПТИРОВАНО ПОД GODOT 4.7.2 (Compatibility / ANGLE, RDP, PS1 640×480):
//   - iResolution → uniform resolution; iTime → TIME·speed·0.25 (или
//     time_override ≥ 0 для фиксированных кадров); iChannel-текстуры заменены
//     функцией rc_terrain_color(): смесь двух серых тонов реголита
//     (ground_dark → ground_light) по pos.y·2 (высота в точке попадания =
//     HeightAtPos), крупному пятну/кратеру и зерну из noised, крутизна склона
//     (normal.y) слегка затемняет; всё умножается на exposure и gamma;
//   - 150 шагов референса снижены: quality 1/2/3 = 48/72/100 шагов
//     (MAX_STEPS = 150 — жёсткий потолок цикла); steps_override > 0 задаёт
//     ручное число шагов (1..150, например 150 = как в референсе); deltaT и
//     доводка попадания — как в референсе. На малом числе шагов пологие лучи
//     (идущие чуть выше гребня) тратят шаги на маленький gap и могут не дойти
//     до поверхности — образуются чёрные «щели» у горизонта (тогда звёзды/фон);
//     quality 3 и steps_override = 150 их убирают;
//   - камера: cameraUp дополнительно normalize — базис остаётся ортонормальным
//     (в референсе mix двух единичных векторов не нормировался);
//   - seed сдвигает рельеф (трансляция xz в HeightAtPos), фазу хэша и сетку
//     звёзд; детерминизм полный (никаких rand);
//   - звёзды: целочисленная арифметика (13·X·Y mod 20000, X = 2·cell.x+1,
//     Y = 2·cell.y+1) чтобы дробные четверти value не терялись во float32;
//     сетка 4096×2048 ячеек на полную сферу → ~1 px звёзды при 640×480;
//     seed-фаза 0.125 + seed·1234.5 даёт ~1/5000 ячеек (разреженное поле);
//   - UI: референс считает миникарту в пикселях с началом в ЛЕВОМ ВЕРХНЕМ углу
//     (minimapTarget = ((path+1)·.1+(0,.8))·res лежит в [0,.2res.x]×[.8res.y,res.y]).
//     Godot UV тоже идёт сверху вниз, поэтому pixel = floor(UV·res) — это
//     нативные пиксели 640×480 (эквивалент FRAGCOORD при рендере 1:1 и не
//     ломается при растяжении ColorRect). Миникарта занимает
//     [0, borderX]×[borderY, res.y−1] — левый нижний угол, как в референсе.
//     pixelY = int(fragCoord.y) + bufferY используется для фазы сетки;
//     линии цели — вертикальная красная (ix == int(target.x)) и горизонтальная
//     жёлтая (iy == int(target.y)); маркер — круг радиуса bufferX·.15 с
//     цветом/миганием mix(red, yellow, (sin(t·50)+1)·.5). UI выводится без
//     exposure/gamma, чтобы зелёный рамки оставался чистым (0,1,0);
//   - разрешение: сверху вниз UV, поэтому для сцены fragCoord = (UV.x, 1−UV.y)·res
//     (как в Shadertoy, y вверх). Цвета линейные (без source_color).
//
// ПРОИЗВОДИТЕЛЬНОСТЬ (Compatibility / ANGLE, RDP):
//   1 HeightAtPos = 3 noised = 3·4 = 12 sin-хэшей; NormalAtPos = 3 HeightAtPos
//   = 36 хэшей; камера на КАЖДЫЙ пиксель: 2 HeightAtPos (t и t+.01) + NormalAtPos
//   = 5 HeightAtPos = 60 хэшей; марш: до steps·12 хэшей; ShadePoint на попадании:
//   NormalAtPos (36) + палитра (2 noised = 8) = 44 хэша.
//   Итого на пиксель (худший случай, попадание):
//     q1 (48 шагов): 60 + 576 + 44 = 680 хэшей (~57 HeightAtPos);
//     q2 (72 шага):  60 + 864 + 44 = 968 хэшей (~81 HeightAtPos);
//     q3 (100 шагов): 60 + 1200 + 44 = 1304 хэша (~109 HeightAtPos);
//     steps_override = 150 (референс): 60 + 1800 + 44 = 1904 хэша (~159 HeightAtPos);
//   небо без попадания: 60 + steps·12 (q2: 924).
//   Для 640×480 (307 200 пикселей) q2 — это до ~297 млн sin-хэшей на кадр:
//   на программном растеризаторе ANGLE под RDP тяжело (ожидаемо единицы
//   кадров в секунду). Рекомендуется SubViewport 320×240 (в 4 раза меньше
//   пикселей, ~74 млн хэшей) с растягиванием nearest на экран и quality 1–2;
//   quality 3 — для стоп-кадра/скриншота или реального GPU.
//
// ИСПОЛЬЗОВАНИЕ: полноэкранный ColorRect (SubViewport 640×480 или 320×240) с
// ShaderMaterial; текстуры не нужны. Назначение — камера ровера/прототип
// обзора с камеры на Луне, концепт HUD посадочно-исследовательского модуля
// (миникарта с целью, трассой и сеткой).
//   resolution      — размер в пикселях (обязательно равен размеру рендера:
//                     SubViewport.size или размер вьюпорта в логических пикселях);
//   seed            — сдвиг рельефа, хэша и звёздной сетки (детерминизм);
//   speed           — множитель времени: scaledTime = TIME·speed·0.25;
//   quality         — 1/2/3 = 48/72/100 шагов марша (по умолчанию 2 = 72);
//   steps_override  — 0 = авто по quality; 1..150 = ручное число шагов марша
//                     (150 — ровно как в референсе, убирает «щели» на q2);
//   time_override   — ≥ 0 фиксирует scaledTime (кадры/отладка), −1 = авто;
//   max_visibility  — дальность видимости и дистанция тумана (референс: 7);
//   exposure, gamma — экспозиция и гамма сцены (террейн/звёзды; UI не трогают);
//   ground_dark / ground_light — два тона процедурного реголита;
//   ui_background / ui_border_color / ui_grid_color — фон, рамка и сетка миникарты;
//   ui_target_red / ui_target_yellow — цвета линий и мигающего маркера цели.
// ============================================================================

uniform vec2 resolution = vec2(640.0, 480.0);
uniform float seed = 0.0;
uniform float speed : hint_range(0.0, 4.0) = 1.0;
uniform int quality : hint_range(1, 3) = 2;
uniform int steps_override = 0; // 0 — авто (48/72/100); 1..150 — ручное число шагов (150 = референс)
uniform float time_override = -1.0; // >= 0 — фиксированное scaledTime, -1 — TIME*speed*0.25
uniform float max_visibility : hint_range(1.0, 30.0) = 7.0;
uniform float exposure : hint_range(0.2, 4.0) = 1.0;
uniform float gamma : hint_range(0.2, 3.0) = 1.0;

uniform vec3 ground_dark = vec3(0.28, 0.27, 0.26);   // тёмный реголит (низины/склоны)
uniform vec3 ground_light = vec3(0.80, 0.79, 0.76);  // светлый реголит (гребни/освещённые участки)

uniform vec3 ui_background = vec3(0.0, 0.04, 0.015); // подложка миникарты
uniform vec3 ui_border_color = vec3(0.0, 1.0, 0.0);  // зелёная рамка (референс: (0,1,0))
uniform vec3 ui_grid_color = vec3(0.0, 0.2, 0.0);    // тёмно-зелёная сетка (референс: (0,.2,0))
uniform vec3 ui_target_red = vec3(1.0, 0.0, 0.0);    // вертикальная линия цели
uniform vec3 ui_target_yellow = vec3(1.0, 1.0, 0.0); // горизонтальная линия цели

const float c_timeMultiplier = 0.25;       // референс: c_timeMultiplier
const float c_heightScale = 0.5;           // HeightAtPos: P *= .5
const float c_octaveGain = 0.5;            // HeightAtPos: mag *= .5
const float c_normalEps = 0.01;            // NormalAtPos: eps
const float c_pathRadius = 16.0;           // path(t) * 16
const float c_cameraHeight = 0.2;          // HeightAtPos + 0.2
const float c_cameraAheadDt = 0.01;        // CameraPointInTime(t + 0.01)
const float c_upNormalMix = 0.75;          // mix(normal, up, .75)
const float c_viewWidth = 6.0;             // cameraViewWidth
const float c_viewDistance = 6.0;          // cameraDistance
const float c_seedTerrain = 17.3;          // трансляция рельефа по xz от seed
const float c_seedHashPhase = 137.0;       // фаза sin-хэша от seed
const float c_noiseTile = 1024.0;          // тайл решётки noised
const float c_stepRelax = 0.01;            // deltaT = max(.01*t, ...)
const float c_stepGap = 0.5;               // deltaT = max(..., gap*.5)
const float c_fogPower = 1.0;              // туман: pow(t/7, 1)
const float c_starTile = 20000.0;          // 4 * 5000 — учёт четвертей value
const int c_stepsLow = 48;                 // quality = 1
const int c_stepsMid = 72;                 // quality = 2 (по умолчанию)
const int c_stepsHigh = 100;               // quality = 3
const int c_maxSteps = 150;                // жёсткий потолок цикла марша (= шаги референса)
const vec2 c_starGrid = vec2(4096.0, 2048.0); // ячейки звёзд на полную сферу
// Матрица октав HeightAtPos: mat2(1.6, -1.2, 1.2, 1.6) из GLSL (столбцы — vec2).
const mat2 M2 = mat2(vec2(1.6, -1.2), vec2(1.2, 1.6));

// ---------------------------------------------------------------------------
// Хэш и шум с аналитическими производными
// ---------------------------------------------------------------------------

// hash(n) = fract(sin(n) * 43758.5453123); seed сдвигает фазу синуса.
float rc_hash(float n)
{
    return fract(sin(n + (seed * c_seedHashPhase)) * 43758.5453123);
}

// Хэш угла 2D-решётки: решётка тайлится с периодом 1024 ячейки, скалярный
// аргумент смешивается из (x, y) и подаётся в скалярный hash(n) референса.
float rc_hash2(vec2 p)
{
    p = mod(p, c_noiseTile);
    return rc_hash((p.x * 127.1) + (p.y * 311.7));
}

// noised(x): value noise с аналитическими производными (возвращает (value, d/dx, d/dy)).
// Квинтическая интерполяция: u = f³(f(6f−15)+10), du = 30·f²(f(f−2)+1).
vec3 rc_noised(vec2 x)
{
    vec2 p = floor(x);
    vec2 f = fract(x);
    vec2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    vec2 du = 30.0 * f * f * (f * (f - 2.0) + 1.0);

    float a = rc_hash2(p + vec2(0.0, 0.0));
    float b = rc_hash2(p + vec2(1.0, 0.0));
    float c = rc_hash2(p + vec2(0.0, 1.0));
    float d = rc_hash2(p + vec2(1.0, 1.0));

    float k1 = b - a;
    float k2 = c - a;
    float k4 = a - b - c + d;

    float value = a + (k1 * u.x) + (k2 * u.y) + (k4 * u.x * u.y);
    vec2 deriv = du * vec2(k1 + (k4 * u.y), k2 + (k4 * u.x));
    return vec3(value, deriv);
}

// ---------------------------------------------------------------------------
// Рельеф и нормаль (формулы HeightAtPos / NormalAtPos референса)
// ---------------------------------------------------------------------------

float rc_height(vec2 P)
{
    P = (P * c_heightScale) + (seed * vec2(c_seedTerrain, c_seedTerrain * 2.4));
    float height = 0.0;
    float mag = 1.0;
    vec2 d = vec2(0.0);

    for (int i = 0; i < 3; i++)
    {
        vec3 n = rc_noised(P);
        d += n.yz;
        height += mag * n.x / (1.0 + dot(d, d));
        P = M2 * P;
        mag *= c_octaveGain;
    }

    return (height * 0.5) + 0.5;
}

// Нормаль конечными разностями вперёд: y = Height(x,z) → n = normalize(-dh/dx, 1, -dh/dz).
vec3 rc_normal(vec3 p)
{
    float h = rc_height(p.xz);
    float hx = rc_height(p.xz + vec2(c_normalEps, 0.0));
    float hz = rc_height(p.xz + vec2(0.0, c_normalEps));
    return normalize(vec3(h - hx, c_normalEps, h - hz));
}

// ---------------------------------------------------------------------------
// Путь и камера
// ---------------------------------------------------------------------------

vec2 rc_path(float t)
{
    return vec2(cos(0.2 + (0.0525 * t)), sin(0.1 + (0.07425 * t)));
}

vec3 rc_camera_point_in_time(float t)
{
    vec2 p = rc_path(t) * c_pathRadius;
    return vec3(p.x, rc_height(p) + c_cameraHeight, p.y);
}

// ---------------------------------------------------------------------------
// Трассировка луча (HandleRay референса)
// ---------------------------------------------------------------------------

// Возвращает true и расстояние hitT при попадании в рельеф.
// deltaT = max(.01*t, (pos.y - height)*.5); t до max_visibility (7).
bool rc_march(vec3 rayPos, vec3 rayDir, int steps, out float hitT)
{
    float t = 0.0;
    float prevT = 0.0;
    float prevGap = 0.0;
    hitT = 0.0;

    for (int i = 0; i < c_maxSteps; i++)
    {
        if (i >= steps)
        {
            break;
        }

        vec3 pos = rayPos + (rayDir * t);
        float height = rc_height(pos.xz);
        float gap = pos.y - height; // > 0 над поверхностью, < 0 под ней

        if (gap < 0.0)
        {
            // Линейная доводка: prevGap/(prevGap - gap) — доля шага до пересечения.
            float denom = prevGap - gap;
            float frac = ((i == 0) || (denom <= 1e-6)) ? 1.0 : clamp(prevGap / denom, 0.0, 1.0);
            hitT = mix(prevT, t, frac);
            return true;
        }

        float deltaT = max(c_stepRelax * t, gap * c_stepGap);
        prevT = t;
        prevGap = gap;
        t += deltaT;
        if (t > max_visibility)
        {
            break;
        }
    }

    return false;
}

// ---------------------------------------------------------------------------
// Шейдинг точки попадания (ShadePoint референса, текстуры → процедурный реголит)
// ---------------------------------------------------------------------------

// Палитра реголита вместо mix(tex1, tex2, pos.y*2):
//   - pos.y*2 = высота в точке попадания (HeightAtPos), даёт базовый тон;
//   - крупное пятно + зерно из noised добавляют неоднородность;
//   - изолиния крупного шума даёт слабые тёмные кратеры-кольца;
//   - крутизна склона (normal.y) слегка затемняет обрывы.
vec3 rc_terrain_color(vec3 pos, vec3 normal)
{
    float base = clamp(pos.y * 2.0, 0.0, 1.0);
    float patch = rc_noised((pos.xz * 1.3) + vec2(11.3, 4.7)).x;
    float grain = rc_noised((pos.xz * 7.0) + vec2(3.7, 9.1)).x;
    float crater = 1.0 - smoothstep(0.0, 0.055, abs(patch - 0.5));
    float slope = clamp(normal.y, 0.0, 1.0);

    float tone = (base * 0.45) + ((pos.y * 0.5 + 0.5) * 0.25)
            + ((patch - 0.5) * 0.30) + ((grain - 0.5) * 0.22);
    vec3 col = mix(ground_dark, ground_light, clamp(tone, 0.0, 1.0));
    col *= mix(0.80, 1.0, smoothstep(0.45, 0.92, slope));
    col *= 1.0 - (crater * 0.20);
    return col;
}

vec3 rc_shade_point(vec3 pos, float rayT)
{
    vec3 normal = rc_normal(pos);
    vec3 diffuseColor = rc_terrain_color(pos, normal);

    vec3 reverseLightDir = normalize(vec3(1.0, 1.0, -1.0)); // как в референсе
    vec3 light = vec3(1.0);
    vec3 ambient = vec3(0.1);

    float dp = max(dot(normal, reverseLightDir), 0.0);
    vec3 color = ambient + (diffuseColor * light * dp);

    // Туман: pow(t / 7, 1) → в чёрный (с max_visibility = 7 совпадает с референсом).
    float fogAmount = pow(clamp(rayT / max_visibility, 0.0, 1.0), c_fogPower);
    color = mix(color, vec3(0.0), fogAmount);
    return color;
}

// ---------------------------------------------------------------------------
// Звёзды (небо при промахе луча)
// ---------------------------------------------------------------------------

// P = mod(13 * X * Y, 20000) в целых числах: разбиение Y = bh*128 + bl держит
// все промежуточные произведения < 2^24, поэтому дробные четверти не теряются.
float rc_star_mod(float X, float Y)
{
    float A = mod(13.0 * X, c_starTile);
    float B = abs(Y);
    float bh = floor(B / 128.0);
    float bl = B - (bh * 128.0);
    float P = mod((mod(A * bh, c_starTile) * 128.0) + (A * bl), c_starTile);
    return (Y < 0.0) ? mod(c_starTile - P, c_starTile) : P;
}

vec3 rc_stars(vec3 rd)
{
    // Сферические координаты луча (формулы референса).
    float starXf = (atan(rd.x, rd.z) + 3.14) / 6.28;
    float starYf = asin(clamp(rd.y, -1.0, 1.0)) / 1.57;

    // Дискретные ячейки; seed сдвигает сетку звёзд детерминированно.
    vec2 starCoord = (vec2(starXf, starYf) * c_starGrid) + vec2(seed * 37.0, seed * 19.0);
    vec2 starCell = floor(starCoord);
    float starX = starCell.x + 0.5;
    float starY = starCell.y + 0.5;
    float X = 2.0 * starX;
    float Y = 2.0 * starY;

    // Тест референса: starTest = 7 + starX*starY*13; value = abs(mod(starTest, 5000)).
    // 4*starTest = 28 + 13*X*Y + 4*(0.125 + seed*1234.5) = 28.5 + P + seed-фаза.
    float P = rc_star_mod(X, Y);
    float value = abs(mod(P + 28.5 + (seed * 4938.0), c_starTile)) * 0.25;

    if ((value > 0.0) && (value < 1.0))
    {
        return vec3((value * 0.5) + 0.5); // серый звёздный пиксель
    }

    return vec3(0.0);
}

// ---------------------------------------------------------------------------
// UI: миникарта в левом нижнем углу (DrawUI референса)
// ---------------------------------------------------------------------------

// Возвращает true, если пиксель принадлежит миникарте; uiColor — готовый цвет UI.
// Пиксели нативные, начало координат — левый верхний угол (как UV в Godot).
bool rc_draw_ui(vec2 fragCoord, vec2 res, float iTime, out vec3 uiColor)
{
    int borderX = int(res.x * 0.2) + 1;
    int borderY = int(res.y * 0.8) - 1;
    int bufferX = int(res.x * 0.05);
    int bufferY = int(res.y * 0.05);
    int pixelX = int(fragCoord.x) - bufferX;
    int pixelY = int(fragCoord.y) + bufferY;

    int ix = int(fragCoord.x);
    int iy = int(fragCoord.y);
    int iyMax = int(res.y) - 1;

    // Прямоугольник миникарты: [0, borderX] × [borderY, res.y − 1] (левый нижний угол).
    if ((ix < 0) || (ix > borderX) || (iy < borderY) || (iy > iyMax))
    {
        return false;
    }

    // Подложка: внутри миникарты сцена не рисуется.
    uiColor = ui_background;

    // Сетка: тёмно-зелёные линии каждые buffer*.5 пикселей (mod(...) < 0.1).
    float stepX = max(float(bufferX) * 0.5, 1.0);
    float stepY = max(float(bufferY) * 0.5, 1.0);
    if ((mod(float(pixelX), stepX) < 0.1) || (mod(float(pixelY), stepY) < 0.1))
    {
        uiColor = ui_grid_color;
    }

    // Цель на миникарте: ((path(t)+1)*.1 + (0,.8)) * res.xy — top-left пиксели.
    vec2 target = ((rc_path(iTime) + 1.0) * 0.1 + vec2(0.0, 0.8)) * res;
    int targetX = clamp(int(target.x), 2, max(borderX - 2, 2));
    int targetY = clamp(int(target.y), min(borderY + 2, iyMax - 2), max(iyMax - 2, borderY + 2));

    // Линии цели: вертикальная — красная, горизонтальная — жёлтая.
    if (ix == targetX)
    {
        uiColor = ui_target_red;
    }
    if (iy == targetY)
    {
        uiColor = ui_target_yellow;
    }

    // Мигающий маркер цели: круг радиуса bufferX*.15, цвет мигает (sin(t*50)+1)*.5.
    float blink = (sin(iTime * 50.0) + 1.0) * 0.5;
    float radius = float(bufferX) * 0.15;
    if (length(fragCoord - target) < radius)
    {
        uiColor = mix(ui_target_red, ui_target_yellow, blink);
    }

    // Зелёная рамка миникарты (2 пикселя) поверх содержимого.
    if ((ix < 2) || (ix > borderX - 2) || (iy < borderY + 2) || (iy > iyMax - 2))
    {
        uiColor = ui_border_color;
    }

    return true;
}

// ---------------------------------------------------------------------------
// Основной проход
// ---------------------------------------------------------------------------

void fragment()
{
    vec2 res = max(resolution, vec2(1.0));
    float t = (time_override >= 0.0) ? time_override : (TIME * speed * c_timeMultiplier);

    // Нативные пиксели сверху вниз (UV Godot уже с началом в левом верхнем углу).
    vec2 pixelTL = floor(UV * res);
    vec3 uiColor;
    vec3 col = vec3(0.0);
    bool uiHandled = rc_draw_ui(pixelTL, res, t, uiColor);
    if (uiHandled)
    {
        // Только цвет UI: без exposure/gamma, зелёный рамки остаётся (0,1,0).
        col = clamp(uiColor, vec3(0.0), vec3(1.0));
    }
    else
    {
        // fragCoord как в Shadertoy: начало в левом нижнем углу, y вверх.
        vec2 fragCoord = vec2(UV.x, 1.0 - UV.y) * res;
        vec2 percent = (fragCoord / res) - 0.5;

        // --- Камера на пути ---
        vec3 camPos = rc_camera_point_in_time(t);
        vec3 camAt = rc_camera_point_in_time(t + c_cameraAheadDt);
        vec3 camUp = normalize(mix(rc_normal(camPos), vec3(0.0, 1.0, 0.0), c_upNormalMix));
        vec3 camFwd2 = normalize(camAt - camPos);
        vec3 camLeft = normalize(cross(camFwd2, camUp));
        vec3 camFwd = normalize(cross(camUp, camLeft));

        float viewWidth = c_viewWidth;
        float viewHeight = c_viewWidth * res.y / res.x;
        vec3 rayTarget = (camFwd * c_viewDistance) - (camLeft * percent.x * viewWidth)
                + (camUp * percent.y * viewHeight);
        vec3 rayDir = normalize(rayTarget);

        // --- Число шагов марша по quality (steps_override > 0 — ручное) ---
        int steps = (quality <= 1) ? c_stepsLow : ((quality == 2) ? c_stepsMid : c_stepsHigh);
        if (steps_override > 0)
        {
            steps = clamp(steps_override, 1, c_maxSteps);
        }

        float hitT = 0.0;
        if (rc_march(camPos, rayDir, steps, hitT))
        {
            vec3 hitPos = camPos + (rayDir * hitT);
            col = rc_shade_point(hitPos, hitT);
        }
        else
        {
            col = rc_stars(rayDir);
        }

        // Экспозиция и гамма сцены (UI их не получает).
        col = max(col * exposure, vec3(0.0));
        col = pow(col, vec3(1.0 / max(gamma, 0.01)));
    }

    COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), 1.0);
}
