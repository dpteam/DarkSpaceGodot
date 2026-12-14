shader_type sky;

#include "res://assets/shaders/lib/common.gdshaderinc"

// ============================================================================
// Авроральное небо для космической системы Dark Space (shader_type sky).
//
// ИСТОЧНИК (код автора проекта, использование разрешено):
//   DEMOMEME3/PROMPT.md, строки 24909–25018 — Shadertoy-шейдер
//   «aurora over snowy field».
//
// ЧТО ПЕРЕНЕСЕНО ИЗ PROMPT.md (номера строк исходника):
//   - mm2, m2, tri, tri2, triNoise2d            — строки 24910–24934;
//   - hash21                                    — строка 24935;
//   - aurora(ro, rd)                            — строки 24936–24955;
//   - nmzHash33, stars(p)                       — строки 24956–24978;
//   - bg(rd) как основа фонового градиента      — строки 24979–24984.
//
// ЧТО ИЗМЕНЕНО ПРИ ПОРТЕ:
//   - mainImage (24985–25018) заменён на sky(): направление — normalize(EYEDIR),
//     результат пишется в COLOR;
//   - снежное поле и горы (ветка rd.y <= 0, строки 25006–25016) удалены; вместо них
//     у горизонта остаётся очень слабое бирюзово-фиолетовое свечение (horizon_glow);
//   - 50 итераций aurora() заменены на 20 (AURORA_STEPS); высота слоёв, затухание
//     и smoothstep-рампы пересчитаны через t = i / 19 (аналог i / 49), яркость
//     нормирована множителем AURORA_GAIN, чтобы сохранить плотность оригинала;
//   - sin-палитра (24949) заменена на color_low → color_mid → color_high по высоте слоя;
//   - iTime заменён на TIME * speed; iResolution в stars() — на константу STAR_GRID;
//     gl_FragCoord.xy (24942) — на hash21 от направления;
//   - iMouse-вращение камеры (24992–24996) убрано, вместо него поворот неба по seed;
//   - добавлены сидовые смещения, галактическая полоса/дымка (приём из space_sky.gdshader
//     и common.gdshaderinc), параметры star_density, star_brightness, band_strength и др.;
//   - у bg() в PROMPT.md пропущена закрывающая скобка — здесь функция закрыта.
//
// Производительность: не более AURORA_STEPS = 20 вызовов tri_noise2d() на пиксель
// (каждый — 5 октав), и только для направлений выше AURORA_CUTOFF_Y. Текстур нет.
// ============================================================================

uniform float seed = 0.0;
uniform float intensity : hint_range(0.0, 4.0) = 1.0;
uniform float speed : hint_range(0.0, 4.0) = 1.0;
uniform vec3 color_low : source_color = vec3(0.07, 0.90, 0.44);
uniform vec3 color_mid : source_color = vec3(0.08, 0.58, 0.74);
uniform vec3 color_high : source_color = vec3(0.52, 0.18, 0.92);
uniform float star_density : hint_range(0.0, 0.2) = 0.016;
uniform float star_brightness : hint_range(0.0, 4.0) = 1.0;
uniform vec3 space_color_low : source_color = vec3(0.05, 0.10, 0.20);
uniform vec3 space_color_high : source_color = vec3(0.10, 0.05, 0.20);
uniform vec3 band_color : source_color = vec3(0.16, 0.20, 0.42);
uniform float band_strength : hint_range(0.0, 2.0) = 0.55;
uniform float horizon_glow : hint_range(0.0, 2.0) = 0.22;

// 20 итераций внешнего цикла aurora(): каждая вызывает tri_noise2d() с 5 октавами.
const int AURORA_STEPS = 20;
// Высота слоёв: в оригинале 0.8 + 0.002 * i^1.4 при i = 0..49.
const float AURORA_HEIGHT_BASE = 0.8;
const float AURORA_HEIGHT_SPAN = 0.46484; // 0.002 * 49^1.4
// Затухание: в оригинале exp2(-0.065 * i - 2.5), здесь i заменён на t * 49.
const float AURORA_DECAY = 3.185; // 0.065 * 49
const float AURORA_RISE = 0.10204082; // 5 / 49: smoothstep(0, 5, i) оригинала
const float AURORA_DITHER_RAMP = 0.30612245; // 15 / 49: smoothstep(0, 15, i) оригинала
// Нормировка яркости на 20 шагов вместо 50 (подобрана численно под оригинал).
const float AURORA_GAIN = 3.0;
// Маска оригинала clamp(rd.y * 15 + 0.4, 0, 1) (строка 24953) равна нулю при -0.4 / 15.
const float AURORA_CUTOFF_Y = -0.026666667;
// Частота звёздной 3D-сетки: в оригинале 0.15 * iResolution.x (строка 24966).
const float STAR_GRID = 120.0;

// Сидовые смещения: seed может быть большим (например, WorldSeed % 100000),
// поэтому сначала заворачиваем его в дробную часть.
vec3 seed_vec3(float a, float b, float c)
{
    return vec3(fract(seed * a), fract(seed * b), fract(seed * c));
}

// Поворот из PROMPT.md (строка 24910): mm2(a) = mat2(c, s, -s, c).
mat2 mm2(float a)
{
    float c = cos(a);
    float s = sin(a);
    return mat2(vec2(c, s), vec2(-s, c));
}

// --- Шум авроры: PROMPT.md, строки 24912–24934 ---

float tri(float x)
{
    return clamp(abs(fract(x) - 0.5), 0.01, 0.49);
}

vec2 tri2(vec2 p)
{
    float tx = tri(p.x);
    return vec2(tx + tri(p.y), tri(p.y + tx));
}

// triNoise2d из PROMPT.md (24914–24934). Отличие: матрица вращения drift
// считается один раз в aurora() (в оригинале mm2(time * spd) вызывался на каждом шаге),
// а TIME * speed передаётся снаружи. Математика и константы те же.
float tri_noise2d(vec2 p, mat2 drift)
{
    float z = 1.8;
    float z2 = 2.5;
    float rz = 0.0;

    p *= mm2(p.x * 0.06);
    vec2 bp = p;

    for (int i = 0; i < 5; i++)
    {
        vec2 dg = tri2(bp * 1.85) * 0.75;
        dg *= drift;
        p -= dg / z2;
        bp *= 1.3;
        z2 *= 0.45;
        z *= 0.42;
        p *= 1.21 + (rz - 1.0) * 0.02;
        rz += tri(p.x + tri(p.y)) * z;
        // В оригинале p *= -m2, где m2 = mat2(0.95534, 0.29552, -0.29552, 0.95534).
        p *= mat2(vec2(-0.95534, -0.29552), vec2(0.29552, -0.95534));
    }

    // Основание pow в оригинале всегда положительно (rz > 0); max(..., 1e-5) страхует от 0.
    float base = max(rz * 29.0, 0.00001);
    return clamp(1.0 / pow(base, 1.3), 0.0, 0.55);
}

// hash21 из PROMPT.md (строка 24935); используется для дизеринга смещения слоёв.
float hash21(vec2 n)
{
    return fract(sin(dot(n, vec2(12.9898, 4.1414))) * 43758.5453);
}

// Палитра авроры по высоте слоя t (0 — низ, 1 — верх).
// Заменяет sin-палитру оригинала (строка 24949): зелёный → бирюзовый → фиолетовый.
vec3 aurora_palette(float t)
{
    float lower = smoothstep(0.0, 0.55, t);
    float upper = smoothstep(0.45, 1.0, t);
    vec3 c = mix(color_low, color_mid, lower);
    return mix(c, color_high, upper);
}

// aurora(ro, rd) из PROMPT.md (строки 24936–24955), адаптированная под sky().
// - 50 итераций заменены на AURORA_STEPS = 20; t = i / (AURORA_STEPS - 1) — аналог i / 49;
// - высота слоя, затухание и smoothstep-рампы пересчитаны в t, чтобы сохранить форму кулис;
// - палитра берётся из aurora_palette(t);
// - of (строка 24942) использует dither — хэш от направления вместо gl_FragCoord.xy;
// - layer_offset — сидовый сдвиг, чтобы аврора менялась от системы к системе.
vec4 aurora(vec3 ro, vec3 rd, float dither, vec2 layer_offset)
{
    vec4 col = vec4(0.0);
    vec4 avg_col = vec4(0.0);
    float denom = rd.y * 2.0 + 0.4;
    // В оригинале mm2(time * 0.06) вычислялся в triNoise2d на каждой итерации.
    mat2 drift = mm2(TIME * speed * 0.06);

    for (int i = 0; i < AURORA_STEPS; i++)
    {
        float fi = float(i);
        float t = fi / float(AURORA_STEPS - 1);
        float of = 0.006 * dither * smoothstep(0.0, AURORA_DITHER_RAMP, t);
        float layer_y = AURORA_HEIGHT_BASE + AURORA_HEIGHT_SPAN * pow(max(t, 0.0), 1.4);
        float pt = (layer_y - ro.y) / denom - of;
        vec3 bpos = ro + pt * rd;
        vec2 p = bpos.zx + layer_offset;
        float rzt = tri_noise2d(p, drift);
        vec4 col2 = vec4(aurora_palette(t) * rzt, rzt);
        avg_col = mix(avg_col, col2, 0.5);
        float weight = exp2(-AURORA_DECAY * t - 2.5) * smoothstep(0.0, AURORA_RISE, t);
        col += avg_col * weight;
    }

    col *= clamp(rd.y * 15.0 + 0.4, 0.0, 1.0);
    return col * (AURORA_GAIN * 1.8);
}

// nmzHash33 из PROMPT.md (строки 24956–24962) — без изменений.
vec3 nmz_hash33(vec3 q)
{
    uvec3 p = uvec3(ivec3(q));
    p = p * uvec3(374761393U, 1103515245U, 668265263U) + p.zxy + p.yzx;
    p = p.yzx * (p.zxy ^ (p >> 3U));
    return vec3(p ^ (p >> 16U)) * (1.0 / vec3(0xffffffffU));
}

// stars(p) из PROMPT.md (строки 24963–24978).
// Отличия: 0.15 * iResolution.x заменено на STAR_GRID (не зависит от разрешения);
// порог появления звезды (0.0005 + i*i*0.001) масштабируется uniform star_density:
// star_density = 0.016 даёт в точности исходные пороги;
// добавлены сидовый сдвиг решётки и star_brightness.
vec3 stars(vec3 p)
{
    vec3 c = vec3(0.0);
    vec3 grid = p * STAR_GRID + seed_vec3(0.127, 0.311, 0.533) * 37.0;

    for (int i = 0; i < 4; i++)
    {
        float fi = float(i);
        vec3 q = fract(grid) - 0.5;
        vec3 id = floor(grid);
        vec2 rn = nmz_hash33(id).xy;
        float c2 = 1.0 - smoothstep(0.0, 0.6, length(q));
        float threshold = star_density * (0.03125 + 0.0625 * fi * fi);
        c2 *= step(rn.x, threshold);
        c += c2 * (mix(vec3(1.0, 0.49, 0.1), vec3(0.75, 0.9, 1.0), rn.y) * 0.1 + 0.9);
        grid *= 1.3;
    }

    return c * c * 0.8 * star_brightness;
}

// bg(rd) из PROMPT.md (строки 24979–24984): направленный градиент глубокого космоса.
// В PROMPT.md у функции пропущена закрывающая скобка — восстановлена.
// Цвета вынесены в source_color-uniform'ы (по умолчанию соответствуют оригиналу).
vec3 background(vec3 rd)
{
    float sd = dot(normalize(vec3(-0.5, -0.6, 0.9)), rd) * 0.5 + 0.5;
    sd = pow(clamp(sd, 0.0, 1.0), 5.0);
    vec3 col = mix(space_color_low, space_color_high, sd);
    return col * 0.63;
}

// Галактическая полоса и дымка — не из PROMPT.md: приём перенесён из space_sky.gdshader
// (наклонная плоскость) и common.gdshaderinc (ds_fbm3, ds_noise3). Без текстур.
vec3 galaxy_haze(vec3 rd)
{
    vec3 offset = seed_vec3(0.173, 0.317, 0.433) * 9.0;
    float plane = rd.y - rd.x * 0.28 + 0.10;
    float band = exp(-(plane * plane) / 0.1352);
    float clouds = ds_fbm3(rd * 3.1 + offset);
    float dust = ds_noise3(rd * 11.0 + offset * 1.7);
    float density = smoothstep(0.22, 0.82, clouds) * (0.35 + 0.65 * dust);
    return band_color * band * density * band_strength;
}

// Покомпонентный smoothstep(0, 1.5, v) из PROMPT.md (строка 25002).
vec4 smoothstep4(float edge0, float edge1, vec4 v)
{
    return vec4(
        smoothstep(edge0, edge1, v.x),
        smoothstep(edge0, edge1, v.y),
        smoothstep(edge0, edge1, v.z),
        smoothstep(edge0, edge1, v.w));
}

// Мягкое свечение у горизонта (замена удалённого снежного поля).
float horizon_band(vec3 rd)
{
    float h = rd.y / 0.085;
    return exp(-h * h);
}

void sky()
{
    vec3 rd = normalize(EYEDIR);

    // Сидовый поворот вокруг вертикали: меняет ориентацию авроры, полосы и фона,
    // не меняя положение горизонта (аналог поворота камеры из строк 24992–24996).
    float yaw = fract(seed * 0.61803398875) * 6.28318530718;
    rd.xz *= mm2(yaw);

    // Фон: градиент из bg() плюс галактическая полоса/дымка.
    vec3 color = background(rd);
    color += galaxy_haze(rd);

    // Очень слабый ореол у горизонта: бирюзово-фиолетовый, с шумом по азимуту.
    float hb = horizon_band(rd);
    if (hb > 0.002)
    {
        vec3 glow_p = vec3(rd.x * 2.6, rd.y * 6.0, rd.z * 2.6) + seed_vec3(0.23, 0.47, 0.71) * 5.0;
        float glow_noise = ds_noise3(glow_p);
        vec3 glow_col = mix(color_mid, color_high, 0.30 + 0.20 * glow_noise);
        color += glow_col * (hb * (0.65 + 0.35 * glow_noise) * horizon_glow);
    }

    // Звёзды из nmzHash33; видны и под горизонтом, и в тёмных разрывах авроры.
    color += stars(rd);

    // Аврора: считаем только там, где вертикальная маска оригинала (строка 24953)
    // ещё не равна нулю. При rd.y = AURORA_CUTOFF_Y маска = 0, поэтому переход непрерывен.
    if (rd.y > AURORA_CUTOFF_Y)
    {
        // gl_FragCoord.xy из строки 24942 недоступен в sky-шейдере — берём хэш от направления.
        vec2 dither_base = vec2(rd.x * 713.0 + rd.y * 271.0, rd.z * 713.0 - rd.y * 193.0);
        vec2 dither_offset = vec2(fract(seed * 0.29), fract(seed * 0.61)) * 53.0;
        float dither = hash21(dither_base + dither_offset);
        vec2 layer_offset = vec2(fract(seed * 0.213), fract(seed * 0.413)) * 23.0;

        vec3 ro = vec3(0.0, 0.0, -6.7);
        vec4 aur = smoothstep4(0.0, 1.5, aurora(ro, rd, dither, layer_offset));
        // intensity управляет и яркостью, и плотностью перекрытия звёзд.
        aur *= intensity;
        aur.a = clamp(aur.a, 0.0, 1.0);

        color = color * (1.0 - aur.a) + aur.rgb;
    }

    COLOR = color;
}
