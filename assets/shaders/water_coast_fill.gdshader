shader_type canvas_item;
render_mode blend_mix;

// ============================================================================
// Dark Space — процедурный heightfield-вид «затопление низменностей / береговая линия»
// (полноэкранный canvas_item, без текстур, сэмплеров, iChannel и iMouse).
//
// ИСТОЧНИК: референс владельца проекта по water fill / coast-to-ocean blend
// (docs/ref-water-coastfill.glsl.txt; Shadertoy-стиль, 2D heightfield Barren→Oceanic).
//
// ЧТО СОХРАНЕНО ИЗ РЕФЕРЕНСА:
//   - height_map: fbm из 10 октав с поворотом/масштабом OCT_M (0.9563*1.4,
//     -0.2924*1.4, 0.2924*1.4, 0.9563*1.4), весами .6 .25 .1666 .0834 .0634
//     .0444 .0274 .0134 .0104 .0084, множителями частоты 1.10..1.17, p*=6;
//     FLAT_LEVEL=.525: f = ((f-FLAT)/(1-FLAT))^2 * (1-FLAT) * 2 + FLAT, clamp 0..10;
//   - level = water_level + .2 * water_map(p*15 + t*.1, waveheight),
//     waveheight = clamp(water_level*3 - 1.5, 0, 1);
//   - water_map: large_waveheight .5, large_wavesize 4, small_waveheight .6,
//     small_wavesize .5; крупная волна sin(p2.x*.622 + p2.y*.622 + shift2.x*4.269),
//     мелкие волны — 9-итерационный ridged-цикл p = OCT_M*p*.947, amp*=.59, s*=-1.329;
//   - nautic: p*=18, цикл p = OCT_M*p*1.2, amp*=.5, s*=-1.227, pow(1-f, 5);
//   - particles: p*=200, 3 октавы шума, pow(f*.35, 7) * particle_amount (70);
//   - свет: L = (0, sin(t*.5)*.5 + .35, 2.8) как точка над картой;
//     rd = normalize(L - vec3(p, height)), grad = dot(normal, rd);
//     specular = pow(grad, 15), specular2 = pow(grad, 120);
//     specular1 = smoothstep(0, 1, pow(dot(vec3(0,0,1), rd), 5));
//   - вода: coastfade = clamp((level-height)/coast_fade_depth, 0, 1),
//     coastfade2 = clamp((level-height)/deep_fade_depth, 0, 1);
//     color = mix(watercolor*luma(seafloor), watercolor2, smoothstep(0,1,coastfade2));
//     color *= 2.2 + watershade; color += (0.2 + 0.8*watershade)*((grad-1)*.5+specular)*.25;
//     color /= 1 + specular1*1.25; color += watershade*specular2*water_specularcolor;
//     color += watershade*coastfade*(1-coastfade2)*(vec3(.5,.6,.7)*nautic + particles);
//     col = mix(terrain_col, water_col, coastfade);
//   - суша: terrain_base (.7,.55,.4) + шумовая палитра, нормали по height_map,
//     col *= grad + pow(grad, 8), тень mix(col*.25, col, shadow);
//   - палитра: watercolor (.43,.60,.66), watercolor2 (.06,.07,.11),
//     water_specularcolor (1.3,1.3,.9), particle_amount 70.
//
// ЧТО АДАПТИРОВАНО ПОД GODOT 4.7.2 (Compatibility / ANGLE, RDP):
//   - текстовые noise-текстуры iChannel* заменены процедурным value noise noise1()
//     (4 sin-хэша на вызов); iTime → TIME*speed + time_offset; iResolution →
//     resolution; iMouse → uniform-параметры water_level / coast_fade_depth;
//   - координата карты центрированная и aspect-correct: p = (UV-.5)*vec2(aspect,1),
//     поэтому круглые волны и рельеф не растягиваются при 4:3 / 16:9;
//   - seed сдвигает домен рельефа, воды, пены и частиц (детерминированно);
//     значение по умолчанию 2.0 выбрано по кадрам — даёт крупный архипелаг
//     в кадре (0.0 — исходный домен референса);
//   - height_map: 10 октав в референсе → 5 / 7 / 10 для quality 1 / 2 / 3;
//     нормали рельефа — 4 вызова с 4 / 6 / 8 октавами (шаг .006, наклон .20):
//     полные 10 октав в разностях давали «металлический» микрорельеф;
//   - 25-шаговый test_shadow (25*10=250 вызовов height_map) сокращён до
//     6 / 7 / 8 шагов и 3 / 4 / 5 октав (18 / 28 / 40 вызовов): тень мягкая,
//     но в 6-14 раз дешевле; на воде тень считается только для уровня воды,
//     дно под водой не затеняется (иначе на воде «облачные» пятна);
//   - нормали воды: 4 вызова water_map (центральные разности, шаг .06 в
//     координатах water_map), масштаб наклона 3.2 — при сыром масштабе grad
//     почти везде ~1 и pow(grad,120) выбеливает всё море; цикл мелких волн
//     4 / 5 / 6 итераций вместо 9; level — ещё 1 вызов water_map;
//   - nautic: 2 / 3 / 3 итерации, particles: 2 / 2 / 3 (вместо 3); искры
//     домножаются на PARTICLE_STRENGTH .45 (particle_amount=70 как в референсе);
//   - калибровки по кадрам: рефракция дна WATER_UV_PERTURB .03 (в референсе
//     .002 — меньше пикселя на 640×480); вода уходит в глубину по
//     pow(coastfade2, .65) и смешивает luma дна с константой .5 (контраст дна
//     умеренный); пена сужается к берегу полосой coast_fade_depth*2.4 и получает
//     белые гребни smoothstep по nautic; свет суши ×.72, чтобы база совпадала
//     с terrain_base и не клиповала; particles/nautic не считаются на суше;
//   - вывод: как в референсе, цвет пишется напрямую (display-ish, без гаммы);
//     exposure по умолчанию 1.25 — подъём яркости после калибровок,
//     exposure=1.0 возвращает «сырую» яркость формулы референса.
//
// ПРОИЗВОДИТЕЛЬНОСТЬ (вызовов noise1() на пиксель, q1 / q2 / q3):
//   height_map (основной):                  5 /  7 / 10
//   нормали рельефа (4×4 / 4×6 / 4×8):     16 / 24 / 32
//   палитра суши (macro + 2 шума):           3 /  3 /  3
//   тень (6×3 / 7×4 / 8×5):                18 / 28 / 40
//   level: 3 + small_wave loops:          3+4 / 3+5 / 3+6
//   нормали воды (4 вызова):            4*(3+4) / 4*(3+5) / 4*(3+6)
//   nautic (2/3/3 цикла × 3):                6 /  9 /  9
//   particles (2/2/3 цикла × 3):             6 /  6 /  9
//   Итого суша (height+normal+палитра+тень): 42 / 62 / 85
//   Итого вода (всё, включая дно и level):   89 / 117 / 148
// Референс без сокращений: (1+4+25)*10 + (1+4)*(3+9) + 9 + 9 ≈ 380 шумовых
// выборок на пиксель воды (и это были выборки текстур, а здесь 4 sin на вызов).
// Основная цена — sin-хэши; на слабом GPU/RDP рекомендуется quality=2
// (по умолчанию) или quality=1 и вывод в SubViewport 320×240 (в 4 раза меньше
// пикселей), затем апскейл. На RTX 2060 SUPER через ANGLE (D3D11) шейдер
// компилируется и стабильно рисует 1280×960 в Movie Maker.
//
// ПОДКЛЮЧЕНИЕ: ColorRect на весь экран (CanvasLayer) или TextureRect/SubViewport;
// resolution = размер вьюпорта в пикселях (для 640×480 — vec2(640,480)).
// ============================================================================

// --- Экран и качество ---
uniform vec2 resolution = vec2(640.0, 480.0);           // размер вьюпорта в px
uniform int quality : hint_range(1, 3) = 2;            // 1 — RDP, 2 — базовый, 3 — максимум

// --- Затопление и берег ---
uniform float water_level : hint_range(0.0, 2.0) = 0.94;      // уровень воды (как WATER_LEVEL референса)
uniform float coast_fade_depth : hint_range(0.01, 0.5) = 0.10; // глубина перехода суша→вода (coast2water_fadedepth)
uniform float deep_fade_depth : hint_range(0.05, 2.0) = 0.60;  // глубина перехода мелководье→глубина (.5 + coast)
uniform float seed = 2.0; // сдвиг домена: 2.0 — архипелаг по умолчанию, 0.0 — исходный домен
uniform float speed : hint_range(0.0, 4.0) = 1.0;               // множитель времени (0 — статичный кадр)
uniform float time_offset = 0.0;                                // сдвиг времени в секундах (кадры/скриншоты)

// --- Палитра и свет ---
uniform vec3 watercolor = vec3(0.43, 0.60, 0.66);         // цвет мелководья (без source_color, как в референсе)
uniform vec3 watercolor2 = vec3(0.06, 0.07, 0.11);        // цвет глубокой воды
uniform vec3 water_specularcolor = vec3(1.3, 1.3, 0.9);   // цвет глянцевого блика (HDR > 1, клипуется на выводе)
uniform vec3 terrain_base = vec3(0.7, 0.55, 0.4);         // базовый цвет суши
uniform float particle_amount : hint_range(0.0, 140.0) = 70.0; // яркость искр-частиц (particle_amount референса)
uniform float exposure : hint_range(0.2, 3.0) = 1.25;     // 1.0 — яркость референса, 1.25 — калибровка по кадрам

// --- Константы референса ---
const float FLAT_LEVEL = 0.525;          // полка низин в height_map
const float MAP_SCALE = 6.0;             // p *= 6 в height_map
const float HEIGHT_TO_LEVEL = 0.2;       // вклад water_map в уровень воды
const float LARGE_WAVEHEIGHT = 0.50;
const float LARGE_WAVESIZE = 4.0;
const float SMALL_WAVEHEIGHT = 0.60;
const float SMALL_WAVESIZE = 0.50;
const float WAVE_UV_SCALE = 15.0;        // water_map(p*15 + t*.1)
const float WAVE_TIME_SCALE = 0.1;
const float WATER_SOFTLIGHT_FACT = 15.0;
const float WATER_GLOSSYLIGHT_FACT = 120.0;
const float SHADOW_SOFT_LO = -0.02;      // порог мягкой тени: препятствие ниже луча
const float SHADOW_SOFT_HI = 0.06;       // ... и выше луча
const float TERRAIN_NORMAL_EPS = 0.006;  // шаг конечных разностей нормали суши (в координатах p)
const float TERRAIN_NORMAL_SCALE = 0.20; // масштаб наклона нормали суши (калибровка рельефа)
// Усиление света суши: 1.0 — чистый grad+grad^8 (клипует белым), 0.72 — база у terrain_base.
const float TERRAIN_LIGHT_GAIN = 0.72;
const float TERRAIN_SHADOW_FLOOR = 0.25; // тень суши: col *= mix(0.25, 1.0, shadow)
const float WATER_NORMAL_EPS = 0.06;     // шаг конечных разностей нормали воды (в координатах water_map)
const float WATER_NORMAL_SCALE = 3.20;   // масштаб наклона нормали воды (калибровка блеска: реже, но ярче глинты)
const float DEEP_CURVE = 0.65;           // ускорение ухода мелководья в глубину (0.65 ≈ корень)
const float SEABED_LUMA_MIX = 0.55;      // 0 — ровный цвет дна, 1 — luma(CalcTerrain) как в референсе
const float WATER_UV_PERTURB = 0.030;    // сдвиг дна волновой нормалью (референс .002 — невидим на 640×480)
const float FOAM_BAND_FACTOR = 2.4;      // ширина полосы пены у берега = coast_fade_depth * 2.4
const float FOAM_STRENGTH = 1.0;         // яркость пены nautic (калибровка читаемости береговой линии)
const float FOAM_LINE_STRENGTH = 0.65;   // яркость белых гребней пены (smoothstep по nautic)
const float PARTICLE_STRENGTH = 0.45;    // калибровка искр: particle_amount=70 остаётся как в референсе

// Поворот fbm: mat2(.9563*1.4, -.2924*1.4, .2924*1.4, .9563*1.4) (по столбцам).
const mat2 OCT_M = mat2(vec2(1.33882, -0.40936), vec2(0.40936, 1.33882));

const float HEIGHT_WEIGHTS[10] = float[10](
    0.6, 0.25, 0.1666, 0.0834, 0.0634, 0.0444, 0.0274, 0.0134, 0.0104, 0.0084);
const float HEIGHT_FREQS[10] = float[10](
    1.10, 1.10, 1.15, 1.13, 1.12, 1.16, 1.17, 1.14, 1.16, 1.0);

// ---------------------------------------------------------------------------
// Процедурный value noise вместо textureLod(iChannel0, ...):
// hash(n) = fract(sin(n)*43758.5453123), сглаживание smoothstep, интерполяция билинейная.
// ---------------------------------------------------------------------------
float hash21(vec2 p)
{
    return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453123);
}

float noise1(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    vec2 u = (f * f) * (3.0 - (2.0 * f));
    float a = hash21(i);
    float b = hash21(i + vec2(1.0, 0.0));
    float c = hash21(i + vec2(0.0, 1.0));
    float d = hash21(i + vec2(1.0, 1.0));
    return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

// ---------------------------------------------------------------------------
// height_map(p, octaves): фрактальный рельеф 0..10 с полкой FLAT_LEVEL.
// octaves = 5 / 7 / 10 для quality 1 / 2 / 3; тень вызывает с 3 / 4 / 5.
// ---------------------------------------------------------------------------
float height_map(vec2 p, int octaves)
{
    vec2 q = (p + vec2(seed * 13.71, seed * 7.93)) * MAP_SCALE;
    float f = 0.0;
    for (int i = 0; i < 10; i++)
    {
        if (i >= octaves)
        {
            break;
        }

        f += HEIGHT_WEIGHTS[i] * noise1(q);
        q = (OCT_M * q) * HEIGHT_FREQS[i];
    }

    // Низины остаются пологими, склоны выше FLAT_LEVEL — круче (как в референсе).
    if (f > FLAT_LEVEL)
    {
        float t = (f - FLAT_LEVEL) / (1.0 - FLAT_LEVEL);
        f = (t * t) * (1.0 - FLAT_LEVEL) * 2.0 + FLAT_LEVEL;
    }

    return clamp(f, 0.0, 10.0);
}

// ---------------------------------------------------------------------------
// water_map(p, height, t, small_loops): одна крупная диагональная волна +
// ridged-мелковолновый цикл. p — уже масштабированная координата (p*15 + t*.1).
// small_loops = 4 / 5 / 6 для quality 1 / 2 / 3 (в референсе 9).
// ---------------------------------------------------------------------------
float water_map(vec2 p, float height, float t, int small_loops)
{
    p += vec2(seed * 2.7, seed * 4.3);

    vec2 p2 = p * LARGE_WAVESIZE;
    vec2 shift1 = vec2(0.32, 0.24) * t; // 0.001 * (160*2, 120*2) * t
    vec2 shift2 = vec2(0.38, -0.26) * t; // 0.001 * (190*2, -130*2) * t

    vec2 p_m = p * OCT_M;
    float f = 0.6 * noise1(p);
    f += 0.25 * noise1(p_m);
    f += 0.1666 * noise1(p_m * OCT_M);

    float wave = sin((p2.x * 0.622) + (p2.y * 0.622) + (shift2.x * 4.269));
    wave *= LARGE_WAVEHEIGHT * f * height * height;

    p *= SMALL_WAVESIZE;
    f = 0.0;
    float amp = 1.0;
    float s = 0.5;
    for (int i = 0; i < 9; i++)
    {
        if (i >= small_loops)
        {
            break;
        }

        p = (OCT_M * p) * 0.947;
        f -= amp * abs(sin((noise1(p + (shift1 * s)) - 0.5) * 2.0));
        amp *= 0.59;
        s *= -1.329;
    }

    return wave + (f * SMALL_WAVEHEIGHT);
}

// ---------------------------------------------------------------------------
// nautic(p, t, loops): прибрежная пена/рябь. p*=18, 2-3 итерации вместо 3.
// ---------------------------------------------------------------------------
float nautic(vec2 p, float t, int loops)
{
    vec2 q = p * 18.0 + vec2(seed * 5.1, seed * 2.3);
    float f = 0.0;
    float amp = 1.0;
    float s = 1.0;
    for (int i = 0; i < 3; i++)
    {
        if (i >= loops)
        {
            break;
        }

        q = (OCT_M * q) * 1.2;
        f += amp * abs(smoothstep(0.0, 1.0, noise1(q + vec2(t * s))) - 0.5);
        amp *= 0.5;
        s *= -1.227;
    }

    return pow(max(1.0 - f, 0.0), 5.0);
}

// ---------------------------------------------------------------------------
// particles(p, t, loops): редкие искры на воде. p*=200, 2-3 октавы вместо 3.
// ---------------------------------------------------------------------------
float particles(vec2 p, float t, int loops)
{
    vec2 q = p * 200.0 + vec2(seed * 9.1, seed * 3.7);
    float f = 0.0;
    float amp = 1.0;
    float s = 1.5;
    for (int i = 0; i < 3; i++)
    {
        if (i >= loops)
        {
            break;
        }

        q = (OCT_M * q) * 1.2;
        f += amp * noise1(q + vec2(t * s));
        amp *= 0.5;
        s *= -1.227;
    }

    return pow(max(f * 0.35, 0.0), 7.0) * particle_amount;
}

// ---------------------------------------------------------------------------
// test_shadow(p, height, light_pos, steps, octaves): мягкая тень heightfield.
// Луч идёт от точки (p, height) к источнику света; на 6-8 равноотстоящих
// выборках вдоль проекции на плоскость сравниваем высоту луча с рельефом.
// ---------------------------------------------------------------------------
float test_shadow(vec2 p, float height, vec3 light_pos, int steps, int octaves)
{
    vec2 to_light = light_pos.xy - p;
    float dist = length(to_light);
    if (dist < 1e-4)
    {
        return 1.0;
    }

    vec2 dir = to_light / dist;
    float res = 1.0;
    float inv_steps = 1.0 / float(steps);
    for (int i = 1; i <= 8; i++)
    {
        if (i > steps)
        {
            break;
        }

        float f = (float(i) - 0.5) * inv_steps;
        vec2 q = p + (dir * (dist * f));
        float ray_h = mix(height, light_pos.z, f);
        float ground_h = height_map(q, octaves);
        res = min(res, smoothstep(SHADOW_SOFT_LO, SHADOW_SOFT_HI, ray_h - ground_h));
    }

    return res;
}

// ---------------------------------------------------------------------------
// terrain_map: база terrain_base + шумовая палитра (тёплая бесплодная суша).
// ---------------------------------------------------------------------------
vec3 terrain_map(vec2 p, float height)
{
    float macro = noise1((p * 7.0) + vec2(4.1, 2.7) + vec2(seed * 4.3, seed * 1.9));
    float n1 = noise1((p * 19.0) + vec2(2.3, 7.1) + vec2(seed * 3.1, seed * 5.7));
    float n2 = noise1((p * 53.0) + vec2(9.2, 1.4) + vec2(seed * 1.7, seed * 2.9));

    // Крупные пятна: тёплый песчаник ↔ более холодный серо-бурый камень.
    vec3 warm = terrain_base * vec3(1.04, 0.99, 0.90);
    vec3 cool = terrain_base * vec3(0.86, 0.87, 0.86);
    vec3 col = mix(warm, cool, smoothstep(0.30, 0.70, macro));
    col += (n1 - 0.5) * vec3(0.26, 0.22, 0.16);
    col += (n2 - 0.5) * vec3(0.11, 0.095, 0.07);

    // Вершины светлее и «каменистее» (песчаник/светлый камень), низины темнее.
    float high = smoothstep(0.90, 1.25, height);
    vec3 rock = vec3(0.76, 0.67, 0.52) + ((n1 - 0.5) * vec3(0.16, 0.13, 0.10));
    col = mix(col, rock, high * 0.50);
    float low = 1.0 - smoothstep(0.50, 0.72, height);
    col *= mix(1.0, 0.86, low);
    return col;
}

// ---------------------------------------------------------------------------
// calc_terrain: цвет суши/дна + нормали по height_map + свет + тень.
// 4 вызова height_map на нормали (центральные разности, normal_octaves < height_octaves),
// 1 раз тень (только для суши: тени на дне давали бы «облачные» пятна на воде).
// Меньше октав в нормалях — меньше высокочастотного «металлического» блеска.
// ---------------------------------------------------------------------------
vec3 calc_terrain(
    vec2 p,
    float height,
    vec3 light_pos,
    int normal_octaves,
    int shadow_steps,
    int shadow_octaves,
    bool with_shadow)
{
    vec3 col = terrain_map(p, height);

    float hl = height_map(p - vec2(TERRAIN_NORMAL_EPS, 0.0), normal_octaves);
    float hr = height_map(p + vec2(TERRAIN_NORMAL_EPS, 0.0), normal_octaves);
    float hd = height_map(p - vec2(0.0, TERRAIN_NORMAL_EPS), normal_octaves);
    float hu = height_map(p + vec2(0.0, TERRAIN_NORMAL_EPS), normal_octaves);

    float inv_eps = TERRAIN_NORMAL_SCALE / (2.0 * TERRAIN_NORMAL_EPS);
    vec3 n = normalize(vec3((hl - hr) * inv_eps, (hd - hu) * inv_eps, 1.0));

    vec3 rd = normalize(light_pos - vec3(p, height));
    float grad = max(dot(n, rd), 0.0);
    col *= (grad + pow(grad, 8.0)) * TERRAIN_LIGHT_GAIN;

    if (with_shadow)
    {
        float shadow = test_shadow(p, height, light_pos, shadow_steps, shadow_octaves);
        col *= mix(TERRAIN_SHADOW_FLOOR, 1.0, shadow);
    }

    return col;
}

void fragment()
{
    vec2 res = max(resolution, vec2(1.0));
    float aspect = res.x / res.y;
    vec2 p = (UV - 0.5) * vec2(aspect, 1.0);

    float t = (TIME + time_offset) * speed;

    // --- Пресеты качества ---
    int q = clamp(quality, 1, 3);
    int height_octaves = (q == 1) ? 5 : ((q == 2) ? 7 : 10);
    int normal_octaves = (q == 1) ? 4 : ((q == 2) ? 6 : 8);
    int shadow_steps = (q == 1) ? 6 : ((q == 2) ? 7 : 8);
    int shadow_octaves = (q == 1) ? 3 : ((q == 2) ? 4 : 5);
    int small_wave_loops = (q == 1) ? 4 : ((q == 2) ? 5 : 6);
    int nautic_loops = (q == 1) ? 2 : 3;
    int particle_loops = (q == 3) ? 3 : 2;

    // Источник света над картой (как в референсе): медленно ходит по y.
    vec3 light_pos = vec3(0.0, (sin(t * 0.5) * 0.5) + 0.35, 2.8);

    // --- Высота рельефа и уровень воды (с волной) ---
    float height = height_map(p, height_octaves);
    float waveheight = clamp((water_level * 3.0) - 1.5, 0.0, 1.0);
    vec2 wave_uv = (p * WAVE_UV_SCALE) + vec2(t * WAVE_TIME_SCALE);
    float wave_center = water_map(wave_uv, waveheight, t, small_wave_loops);
    float level = water_level + (HEIGHT_TO_LEVEL * wave_center);

    vec3 col;
    if (height > level)
    {
        // --- Суша ---
        col = calc_terrain(p, height, light_pos, normal_octaves, shadow_steps, shadow_octaves, true);
    }
    else
    {
        // --- Вода ---
        // Нормаль воды: 4 вызова water_map (центральные разности).
        float wl = water_map(wave_uv - vec2(WATER_NORMAL_EPS, 0.0), waveheight, t, small_wave_loops);
        float wr = water_map(wave_uv + vec2(WATER_NORMAL_EPS, 0.0), waveheight, t, small_wave_loops);
        float wd = water_map(wave_uv - vec2(0.0, WATER_NORMAL_EPS), waveheight, t, small_wave_loops);
        float wu = water_map(wave_uv + vec2(0.0, WATER_NORMAL_EPS), waveheight, t, small_wave_loops);
        vec3 normwater = normalize(vec3(
            (wl - wr) * (WATER_NORMAL_SCALE / (2.0 * WATER_NORMAL_EPS)),
            (wd - wu) * (WATER_NORMAL_SCALE / (2.0 * WATER_NORMAL_EPS)),
            1.0));

        float depth = level - height;

        // Рефракция: волновая нормаль слегка сдвигает координату дна/берега.
        vec2 p_sea = p + (normwater.xy * (WATER_UV_PERTURB * depth));
        vec3 terrain_col = calc_terrain(p_sea, height, light_pos, normal_octaves, shadow_steps, shadow_octaves, false);

        float coastfade = clamp(depth / max(coast_fade_depth, 0.001), 0.0, 1.0);
        float deep_fade = max(deep_fade_depth, coast_fade_depth + 0.001);
        float coastfade2 = clamp(depth / deep_fade, 0.0, 1.0);

        // Мелководье окрашивается яркостью дна, глубина уходит в watercolor2.
        // SEABED_LUMA_MIX приглушает контраст дна, чтобы волновая рябь и глубина
        // читались как вода, а не как «облака»; при 1.0 — чистый luma(CalcTerrain).
        float seabed_luma = dot(terrain_col, vec3(0.299, 0.587, 0.114));
        float intensity = mix(0.50, seabed_luma, SEABED_LUMA_MIX);
        float deep_t = smoothstep(0.0, 1.0, pow(coastfade2, DEEP_CURVE));
        vec3 water_col = mix(watercolor * intensity, watercolor2, deep_t);

        vec3 rd = normalize(light_pos - vec3(p, level));
        float grad = max(dot(normwater, rd), 0.0);
        float specular = pow(grad, WATER_SOFTLIGHT_FACT);
        float specular2 = pow(grad, WATER_GLOSSYLIGHT_FACT);
        float facing = max(dot(vec3(0.0, 0.0, 1.0), rd), 0.0);
        float specular1 = smoothstep(0.0, 1.0, pow(facing, 5.0));

        float watershade = test_shadow(p, level, light_pos, shadow_steps, shadow_octaves);

        water_col *= 2.2 + watershade;
        water_col += (0.2 + (0.8 * watershade)) * (((grad - 1.0) * 0.5) + specular) * 0.25;
        water_col /= 1.0 + (specular1 * 1.25);
        water_col += watershade * specular2 * water_specularcolor;

        // Пена/рябь у берега и искры на мелководье. В референсе множитель
        // coastfade*(1-coastfade2) держит пену на всей глубине до deep_fade;
        // здесь он дополнительно сужается к берегу (FOAM_BAND_FACTOR), чтобы
        // читалась именно линия прибоя, а не «облака» по всему морю.
        float foam_band = 1.0 - smoothstep(0.0, coast_fade_depth * FOAM_BAND_FACTOR, depth);
        float foam_mask = watershade * (0.35 + (0.65 * coastfade)) * foam_band;
        float nautic_v = nautic(p, t, nautic_loops);
        vec3 foam = vec3(0.50, 0.60, 0.70) * (nautic_v * FOAM_STRENGTH);
        foam += vec3(0.86, 0.93, 0.97) * (smoothstep(0.16, 0.50, nautic_v) * FOAM_LINE_STRENGTH);
        float sparkle = particles(p, t, particle_loops) * PARTICLE_STRENGTH;
        water_col += foam_mask * foam;
        water_col += watershade * coastfade * vec3(1.0) * sparkle;

        col = mix(terrain_col, water_col, coastfade);
    }

    col = max(col, vec3(0.0)) * exposure;
    COLOR = vec4(clamp(col, 0.0, 1.0), 1.0);
}
