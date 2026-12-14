shader_type canvas_item;
render_mode blend_mix;

// Dark Space — полноэкранный процедурный «красный»/марсианский ландшафт (биом красных пустошей:
// фон посадки, загрузочный экран, 2D-вставка; НЕ шейдер планеты в космосе).
//
// Источник: референс владельца проекта «red/Mars-like landscape» (docs/ref-red-terrain.glsl.txt):
// Shadertoy-реймарч по процедурному value-noise fbm + полный конвейер цветокоррекции. Перенесённые
// формулы (имена функций сохранены близко к референсу):
//   hash1_2(v): v3 = fract(vec3(v.x, v.y, v.x) * 0.1031); v3 += dot(v3, yzx(v3) + 33.33);
//               return fract((v3.x + v3.y) * v3.z);
//   hash2_1(v): v3 = fract(vec3(v.x, v.y, v.x) * vec3(0.1031, 0.103, 0.0973)); v3 += dot(...);
//               return fract((xx(v3) + yz(v3)) * zy(v3)); — вектор из двух хэшей для градиентов;
//   noise_value_1(p): билинейная смесь hash1_2 в углах cell с u = f*f*(3 - 2f);
//   noise_gradient_1(p): градиентный шум: dot(hash2_1(corner) - 0.5, f - corner), тот же u,
//               результат 0.5 + mix2(...);
//   fbm_terrain(p): 4 октавы noise_value_1, амплитуды 1, .5, .25, .125, p *= 2 на октаву;
//   map(p): h = fbm_terrain(p.xz) * 0.5; return (p.y + h * 0.75) * 0.5;
//     (высота поверхности y = -0.375 * fbm, т.е. всегда <= 0; камера референса на y = 0);
//   ray_march: 256 шагов, t += d, попадание при d < 0.003*t, предел t = 25;
//   camera_perspective: w = normalize(lookat - lookfrom); u = normalize(cross(w, up));
//     v = cross(u, w); wf = 1/tan(vfov * 0.00872664626); rd = normalize(uv.x*u + uv.y*v + wf*w);
//   камера: z = TIME; sc = (sin, cos)(TIME * 0.5); lookat = (sc.x*0.5, 0, z);
//     ro = (-sc.x*0.5, 0, z - 2); vfov = 45°;
//   небо/фон: back = mix(hor, hor*0.3, smootherstep(0, 0.25, rd.y));
//     back = mix(back, bou, max(0.1 - rd.y, 0)); sl = max(dot(rd, normalize(sun_dir)), 0);
//     back += sun*pow(sl, 2000) + 0.3*sun*pow(sl, 100) + vec3(0.3, 0.2, 0.1)*pow(sl, 4);
//   рельеф: col = mix(vec3(0), back, 1 - exp(-0.12*t)) — своей светотени/нормалей в референсе НЕТ,
//     только «пылевая» дымка: ближние гряды почти чёрные силуэты, дальние растворяются в красной мгле;
//   грейдинг: ACES (2.51/0.03/2.43/0.59/0.14) -> gamma_correction 1.12661*sqrt(c) - 0.12661*c ->
//     tone_1: pow(c, invgamma), (gain - lift)*c + lift -> saturate 0.7 ->
//     vignette: pow(16*uv.x*uv.y*(1-uv.x)*(1-uv.y), 0.25)*0.7 + 0.3 -> dither += white*0.01.
//
// Отличия от референса (адаптация под Godot 4.7.2 Compatibility/ANGLE, RDP, PS1 640x480):
//   - iMouse/iResolution/iTime -> resolution, TIME*speed (+ time_override для детерминированных
//     кадров); seed сдвигает домен fbm_terrain и облаков (детерминированно, без rand);
//   - чёрная полоса-леттербокс if (abs(coord.y) > 0.75) col = 0 в референсе — вероятный артефакт
//     обрезки кадра; в порте УБРАНА: рендерится обычный кадр на всю высоту;
//   - 256 шагов реймарча -> 32 / 48 / 72 для quality = 1 / 2 / 3 (steps_override 8..128);
//     tmax = 25, шаг t += d и порог d < 0.003*t — как в референсе. Если бюджет шагов исчерпан,
//     луч продолжается аналитически над локально плоским рельефом: t_est = th + 2*d_last/|rd.y|;
//     t_est < 25 — рельеф на t_est, иначе небо/дымка (как t >= 25 в референсе; дымка при t -> 25
//     равна 0.95, поэтому горизонт сходится с небом без ступеньки). Лучи выше y = 0 при rd.y > 0
//     сразу считаются небом (рельеф по формуле всегда <= 0);
//   - высота камеры: по умолчанию height_follow = true — камера идёт на cam_height (0.35 ≈ средний
//     клиренс референса) над fbm-рельефом, lookat на той же высоте через 2 ед. впереди; height_follow =
//     false даёт ровно референсную камеру на y = 0 (ro.y = lookat.y = 0);
//   - октавы fbm: terrain_octaves = 4 (как в референсе; hint 2..5; для RDP можно 3);
//   - облака: в референсе опциональны («altitude 1000, noise_gradient»); здесь — 2 октавы
//     noise_gradient_1 на плоскости высоты cloud_altitude (1000), проекция луча cp = ro.xz +
//     rd.xz * ((H - ro.y) / rd.y), плавное затухание у горизонта; только для неба (не для рельефа);
//     отключаются use_clouds = false / cloud_amount = 0;
//   - exposure (по умолчанию 1.0) умножает цвет до ACES; при 1.0 конвейер совпадает с референсом;
//     saturate использует luma Rec.709 (0.2126, 0.7152, 0.0722); dither — белый шум 0..1.
//
// Бюджет на пиксель (1 octave fbm_terrain = 4 вызова hash1_2; камера с height_follow = 2 вызова
// fbm_terrain = 32 хэша):
//   quality=1: до 32 шагов x 4 окт x 4 = 512 хэшей + 32 (камера); c terrain_octaves=3 -> 384 + 32.
//   quality=2 (по умолчанию): до 48 x 16 = 768 + 32; типичное попадание вблизи — 8–20 шагов (128–320).
//   quality=3: до 72 x 16 = 1152 + 32.
//   Небо: луч выходит выше y = 0 за несколько шагов; облака +8 вызовов hash2_1 (только rd.y > 0.03).
//   Референс в худшем случае делал 256 шагов (до 4096 хэшей), так что порт в 3–8 раз дешевле;
//   для RDP рекомендуется quality = 1..2, terrain_octaves = 3 и SubViewport 320x240 (в 4 раза
//   меньше пикселей), растянутый на экран.
//
// Использование: ColorRect на весь экран (CanvasLayer / Control) с ShaderMaterial; текстуры не нужны.
//   resolution = размер вьюпорта в пикселях (обновлять при изменении размера / SubViewport);
//   speed = 0 останавливает полёт (удобно для скриншотов), time_override >= 0 — ручное время;
//   speed = 1 — скорость референса (z = t, период «змейки» камеры 2*pi/0.5 ≈ 12.57 с).
// Цвета линейные (без source_color): на выходе ACES + грейдинг, поэтому COLOR уже sRGB.

// --- Экран, время, качество ---
uniform vec2 resolution = vec2(640.0, 480.0);
uniform float seed = 0.0;                       // сдвиг рельефа/облаков (камера идёт по тому же пути)
uniform float speed = 1.0;                      // множитель TIME (0 — статичный кадр)
uniform float time_override = -1.0;             // >= 0 — фиксированное время, -1 — TIME * speed
uniform int quality : hint_range(1, 3) = 2;     // 1/2/3 -> 32/48/72 шага реймарча
uniform int steps_override = 0;                 // 0 — авто (32/48/72); >0 — вручную (8..128)
uniform int terrain_octaves : hint_range(2, 5) = 4; // октавы fbm_terrain (в референсе 4)

// --- Камера ---
uniform bool height_follow = true;              // true — камера следует за рельефом; false — как в референсе (y = 0)
uniform float cam_height : hint_range(0.05, 2.0) = 0.35; // клиренс над рельефом при height_follow (~средний в реф.)
uniform float vfov : hint_range(20.0, 90.0) = 45.0;      // вертикальный FOV, градусы (в референсе 45)
uniform float fog_density : hint_range(0.0, 1.0) = 0.12; // коэффициент дымки 1 - exp(-k*t) (в референсе 0.12)
uniform float exposure : hint_range(0.2, 4.0) = 1.0;     // экспозиция до ACES (1.0 — как в референсе)

// --- Палитра (линейные цвета, как константы референса) ---
uniform vec3 hor_col = vec3(0.7, 0.05, 0.01);   // горизонт (референс)
uniform vec3 sky_col = vec3(0.21, 0.015, 0.003); // верх неба = hor_col * 0.3 (референс)
uniform vec3 sun_col = vec3(0.9, 0.8, 0.7);     // солнце/диск (референс)
uniform vec3 bou_col = vec3(0.8, 0.3, 0.1);     // отскок под горизонтом (референс)
uniform vec3 sun_dir = vec3(0.3, 0.07, 1.0);    // направление НА солнце (нормируется в шейдере)

// --- Облака (опционально; в референсе — плоскость на высоте 1000 через noise_gradient) ---
uniform bool use_clouds = true;
uniform float cloud_amount : hint_range(0.0, 1.0) = 0.5;
uniform float cloud_altitude : hint_range(50.0, 2000.0) = 1000.0;
uniform float cloud_scale : hint_range(0.0005, 0.05) = 0.0022;
uniform float cloud_speed : hint_range(0.0, 2.0) = 0.06;

// --- Грейдинг (значения референса) ---
uniform vec3 gain = vec3(1.3, 0.9, 0.7);
uniform vec3 lift = vec3(0.05, 0.01, 0.01);     // (0.5, 0.1, 0.1) * 0.1
uniform vec3 invgamma = vec3(3.0, 2.0, 1.2);
uniform float saturation : hint_range(0.0, 2.0) = 0.7;
uniform float vignette_strength : hint_range(0.01, 2.0) = 0.25;
uniform float vignette_amount : hint_range(0.0, 1.0) = 0.7;
uniform float dither : hint_range(0.0, 0.1) = 0.01;

// --- Константы референса ---
const float TMAX = 25.0;              // предел реймарча
const float HIT_K = 0.003;            // порог попадания d < HIT_K * t
const float FBM_TERRAIN_AMP = 0.5;    // h = fbm_terrain(p.xz) * 0.5
const float FBM_TERRAIN_Y = 0.75;     // map = (p.y + h * 0.75) * 0.5
const float MAP_SCALE = 0.5;
const float CAM_PATH_RADIUS = 0.5;    // lookat.x = sin * 0.5, ro.x = -sin * 0.5
const float CAM_BACK = 2.0;           // ro.z = z - 2
const float CAM_WEAVE = 0.5;          // частота «змейки» камеры, рад/с
const float VFOV_SCALE = 0.00872664626; // pi / 360: vfov * VFOV_SCALE = vfov / 2 в радианах
const float SKY_FADE = 0.25;          // smootherstep(0, 0.25, rd.y) для горизонта -> верх неба
const float BOUNCE_DEPTH = 0.1;       // max(0.1 - rd.y, 0)

// ---------------------------------------------------------------------------------------------
// Хэши и шум (точные формулы референса)
// ---------------------------------------------------------------------------------------------

float hash1_2(vec2 v)
{
    vec3 v3 = vec3(v.x, v.y, v.x);
    v3 = fract(v3 * 0.1031);
    v3 += dot(v3, v3.yzx + 33.33);
    return fract((v3.x + v3.y) * v3.z);
}

vec2 hash2_1(vec2 v)
{
    vec3 v3 = fract(vec3(v.x, v.y, v.x) * vec3(0.1031, 0.103, 0.0973));
    v3 += dot(v3, v3.yzx + 33.33);
    return fract((v3.xx + v3.yz) * v3.zy);
}

float noise_value_1(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - (2.0 * f));
    float a = hash1_2(i);
    float b = hash1_2(i + vec2(1.0, 0.0));
    float c = hash1_2(i + vec2(0.0, 1.0));
    float d = hash1_2(i + vec2(1.0, 1.0));
    return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

float noise_gradient_1(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = f * f * (3.0 - (2.0 * f));
    float a = dot(hash2_1(i) - 0.5, f);
    float b = dot(hash2_1(i + vec2(1.0, 0.0)) - 0.5, f - vec2(1.0, 0.0));
    float c = dot(hash2_1(i + vec2(0.0, 1.0)) - 0.5, f - vec2(0.0, 1.0));
    float d = dot(hash2_1(i + vec2(1.0, 1.0)) - 0.5, f - vec2(1.0, 1.0));
    return 0.5 + mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

// Белый шум для дизеринга (0..1), как white(coord) в референсе.
float white_noise(vec2 p)
{
    return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453);
}

// FBM рельефа референса: октавы value-noise, амплитуды 1, .5, .25, .125, p *= 2.
// seed — сдвиг домена (в референсе его нет; при seed = 0 формула 1:1).
float fbm_terrain(vec2 p)
{
    vec2 q = p + vec2(seed * 13.7, seed * 7.3);
    float value = 0.0;
    float amp = 1.0;
    for (int i = 0; i < 5; i++)
    {
        if (i >= terrain_octaves)
        {
            break;
        }

        value += amp * noise_value_1(q);
        q *= 2.0;
        amp *= 0.5;
    }

    return value;
}

// Карта высоты референса: d = (p.y + fbm(p.xz) * 0.5 * 0.75) * 0.5. Ноль — поверхность,
// d > 0 — над рельефом; шаг марша t += d консервативен (d — половина запаса по высоте).
float map(vec3 p)
{
    float h = fbm_terrain(p.xz) * FBM_TERRAIN_AMP;
    return (p.y + (h * FBM_TERRAIN_Y)) * MAP_SCALE;
}

// Высота поверхности рельефа (решение map(p) = 0 по y): y = -0.375 * fbm(p.xz) <= 0.
float terrain_surface_y(vec2 xz)
{
    return -(fbm_terrain(xz) * FBM_TERRAIN_AMP * FBM_TERRAIN_Y);
}

// ---------------------------------------------------------------------------------------------
// Камера и небо
// ---------------------------------------------------------------------------------------------

// camera_perspective референса: w — взгляд, u — вправо, v — вверх, wf = 1/tan(vfov/2).
vec3 camera_perspective(vec3 lookfrom, vec3 lookat, vec2 coord, float vfov_deg)
{
    vec3 w = normalize(lookat - lookfrom);
    vec3 u = normalize(cross(w, vec3(0.0, 1.0, 0.0)));
    vec3 v = cross(u, w);
    float wf = 1.0 / tan(vfov_deg * VFOV_SCALE);
    return normalize((coord.x * u) + (coord.y * v) + (wf * w));
}

// smootherstep(0, 1, x) — x уже нормирован (rd.y / 0.25).
float smootherstep01(float x)
{
    x = clamp(x, 0.0, 1.0);
    return x * x * x * ((x * ((x * 6.0) - 15.0)) + 10.0);
}

// Базовый фон референса: горизонт -> тёмный верх неба -> тёплый отскок под горизонтом.
vec3 sky_base(vec3 rd)
{
    vec3 back = mix(hor_col, sky_col, smootherstep01(rd.y / SKY_FADE));
    back = mix(back, bou_col, max(BOUNCE_DEPTH - rd.y, 0.0));
    return back;
}

// Солнечный диск и гало референса: pow 2000 (диск), pow 100 (ореол), pow 4 (широкое свечение).
vec3 sky_sun(float sun_lightness)
{
    vec3 glow = sun_col * pow(sun_lightness, 2000.0);
    glow += (0.3 * sun_col) * pow(sun_lightness, 100.0);
    glow += vec3(0.3, 0.2, 0.1) * pow(sun_lightness, 4.0);
    return glow;
}

// Опциональные облака: 2 октавы noise_gradient_1 на плоскости высоты cloud_altitude.
// Луч из ro в направлении rd пересекает плоскость на расстоянии (H - ro.y) / rd.y.
float cloud_layer(vec3 ro, vec3 rd, float anim_t)
{
    if (!use_clouds || (cloud_amount <= 0.0) || (rd.y <= 0.03))
    {
        return 0.0;
    }

    float dist = max(cloud_altitude - ro.y, 1.0) / rd.y;
    vec2 cp = ro.xz + (rd.xz * dist);
    vec2 q = (cp * cloud_scale) + vec2(seed * 3.7, seed * 1.9);
    q += vec2(anim_t * cloud_speed, anim_t * cloud_speed * 0.35);
    float n = (0.65 * noise_gradient_1(q)) + (0.35 * noise_gradient_1((q * 2.17) + vec2(11.3, 4.7)));
    float cover = smoothstep(0.55, 0.82, n);
    return cover * smoothstep(0.03, 0.16, rd.y);
}

// ---------------------------------------------------------------------------------------------
// Основной проход
// ---------------------------------------------------------------------------------------------

void fragment()
{
    vec2 res = max(resolution, vec2(1.0));
    // coord референса: (2*(frag - res/2))/res.y; FRAGCOORD в canvas_item идёт сверху вниз,
    // поэтому Y переворачиваем — вверху кадра coord.y > 0 (небо), внизу < 0 (рельеф).
    vec2 coord = ((2.0 * FRAGCOORD.xy) - res) / res.y;
    coord.y = -coord.y;

    float anim_t = (time_override >= 0.0) ? time_override : (TIME * speed);

    // Камера референса: z = t; sc = (sin, cos)(t * 0.5); lookat = (sc.x*0.5, 0, z);
    // ro = (-sc.x*0.5, 0, z - 2). При height_follow высота обоих векторов — рельеф + cam_height.
    vec2 sc = vec2(sin(anim_t * CAM_WEAVE), cos(anim_t * CAM_WEAVE));
    vec3 lookat = vec3(sc.x * CAM_PATH_RADIUS, 0.0, anim_t);
    vec3 ro = vec3(-sc.x * CAM_PATH_RADIUS, 0.0, anim_t - CAM_BACK);
    if (height_follow)
    {
        ro.y = terrain_surface_y(ro.xz) + cam_height;
        lookat.y = terrain_surface_y(lookat.xz) + cam_height;
    }

    vec3 rd = camera_perspective(ro, lookat, coord, vfov);

    float sd_len = length(sun_dir);
    vec3 sun_n = (sd_len > 1e-5) ? (sun_dir / sd_len) : normalize(vec3(0.3, 0.07, 1.0));
    float sun_lightness = max(dot(rd, sun_n), 0.0);

    // --- Число шагов реймарча по quality ---
    int iters = (quality <= 1) ? 32 : ((quality == 2) ? 48 : 72);
    if (steps_override > 0)
    {
        iters = clamp(steps_override, 8, 128);
    }

    // --- Реймарч референса: t += d, попадание d < 0.003*t, предел t = 25 ---
    float th = 0.0;
    float d_last = 0.0;
    float t_hit = -1.0;
    bool sky_ray = false;
    for (int i = 0; i < 128; i++)
    {
        if (i >= iters)
        {
            // Бюджет шагов исчерпан. Оцениваем продолжение над локально плоским рельефом: зазор
            // 2*d_last закрывается со скоростью |rd.y|. Не успевает до TMAX (или луч идёт вверх) —
            // значит, как t >= 25 в референсе, это небо/дымка; успевает — рельеф на t_est < TMAX
            // (при t_est -> TMAX дымка 1 - exp(-k*t) непрерывно стремится к 0.95, ступеньки нет).
            float t_est = (rd.y < -1e-4) ? (th + ((2.0 * d_last) / -rd.y)) : TMAX;
            if (t_est < TMAX)
            {
                t_hit = t_est;
            }
            else
            {
                sky_ray = true;
            }
            break;
        }

        vec3 p = ro + (rd * th);
        // Рельеф по формуле всегда <= 0: луч, поднявшийся выше y = 0 и идущий вверх, попасть не может.
        if ((rd.y > 0.0) && (p.y > 0.0))
        {
            sky_ray = true;
            break;
        }

        float d = map(p);
        if (d < (HIT_K * th))
        {
            t_hit = th;
            break;
        }

        d_last = d;
        th += d;
        if (th >= TMAX)
        {
            sky_ray = true;
            break;
        }
    }

    if ((t_hit < 0.0) && !sky_ray)
    {
        t_hit = th;
    }

    vec3 col;
    if (t_hit >= 0.0)
    {
        // Рельеф референса: только дымка/силуэт, без явной светотени.
        vec3 back = sky_base(rd) + sky_sun(sun_lightness);
        col = back * (1.0 - exp(-fog_density * t_hit));
    }
    else
    {
        col = sky_base(rd);

        // Облака только на небе (мешаются в базовый фон до солнечного свечения).
        float cl = cloud_layer(ro, rd, anim_t);
        if (cl > 0.0)
        {
            vec3 cloud_lit = (hor_col * 1.15) + vec3(0.10, 0.05, 0.02);
            vec3 cloud_col = mix(cloud_lit, sun_col * 0.8, 0.2 + (0.55 * pow(sun_lightness, 6.0)));
            col = mix(col, cloud_col, cl * cloud_amount);
        }

        col += sky_sun(sun_lightness);
    }

    // --- Грейдинг референса ---
    // 1) Экспозиция (при 1.0 не меняет), ACES (Narkowicz).
    col = max(col, vec3(0.0)) * exposure;
    col = clamp((col * ((2.51 * col) + 0.03)) / ((col * ((2.43 * col) + 0.59)) + 0.14), 0.0, 1.0);

    // 2) gamma_correction: 1.12661*sqrt(col) - 0.12661*col.
    col = (1.12661 * sqrt(col)) - (0.12661 * col);

    // 3) tone_1: pow(col, invgamma), затем (gain - lift) * col + lift.
    col = pow(max(col, vec3(0.0)), invgamma);
    col = ((gain - lift) * col) + lift;

    // 4) saturate 0.7 (luma Rec.709).
    float luma = dot(col, vec3(0.2126, 0.7152, 0.0722));
    col = mix(vec3(luma), col, saturation);

    // 5) Виньетка: pow(16*uv.x*uv.y*(1-uv.x)*(1-uv.y), 0.25) * 0.7 + 0.3.
    vec2 vq = UV * (1.0 - UV);
    float vig = pow(clamp(16.0 * vq.x * vq.y, 0.0, 1.0), vignette_strength);
    col *= (1.0 - vignette_amount) + (vignette_amount * vig);

    // 6) Дизеринг белым шумом (0..1) * 0.01.
    col += vec3(white_noise(FRAGCOORD.xy)) * dither;

    COLOR = vec4(clamp(col, vec3(0.0), vec3(1.0)), 1.0);
}
