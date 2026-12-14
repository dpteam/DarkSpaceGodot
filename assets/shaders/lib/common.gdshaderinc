// Общая библиотека процедурного шума и цвета для шейдеров Dark Space.
// Адаптировано из DEMOMEME common.hlsl (автор — владелец проекта, разрешено к использованию).
// Включать через: #include "res://assets/shaders/lib/common.gdshaderinc"

const float DS_PI = 3.14159265359;
const float DS_TAU = 6.28318530718;

float ds_sat(float x) { return clamp(x, 0.0, 1.0); }
vec2 ds_sat2(vec2 v) { return clamp(v, 0.0, 1.0); }
vec3 ds_sat3(vec3 v) { return clamp(v, 0.0, 1.0); }

float ds_lum(vec3 c) { return dot(c, vec3(0.2126, 0.7152, 0.0722)); }

vec2 ds_rot(vec2 p, float a)
{
    float c = cos(a);
    float s = sin(a);
    return vec2((c * p.x) - (s * p.y), (s * p.x) + (c * p.y));
}

mat2 ds_rot2(float a)
{
    float c = cos(a);
    float s = sin(a);
    return mat2(vec2(c, -s), vec2(s, c));
}

// --- Хэши без тригонометрии (Dave Hoskins) ---

float ds_hash11(float p)
{
    p = fract(p * 0.1031);
    p *= p + 33.33;
    p *= p + p;
    return fract(p);
}

float ds_hash12(vec2 p)
{
    vec3 p3 = fract(vec3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

float ds_hash13(vec3 p3)
{
    p3 = fract(p3 * 0.1031);
    p3 += dot(p3, p3.zyx + 31.32);
    return fract((p3.x + p3.y) * p3.z);
}

vec2 ds_hash22(vec2 p)
{
    vec3 p3 = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.xx + p3.yz) * p3.zy);
}

float ds_hash32(vec3 p3)
{
    p3 = fract(p3 * vec3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return fract((p3.x + p3.y) * p3.z);
}

vec4 ds_hash42(vec2 p)
{
    vec4 p4 = fract(vec4(p.xyxy) * vec4(0.1031, 0.1030, 0.0973, 0.1099));
    p4 += dot(p4, p4.wzxy + 33.33);
    return fract((p4.xxyz + p4.yzzw) * p4.zywx);
}

// --- Value noise ---

float ds_noise1(vec2 p)
{
    vec2 i = floor(p);
    vec2 f = fract(p);
    f = f * f * (3.0 - (2.0 * f));
    float a = ds_hash12(i);
    float b = ds_hash12(i + vec2(1.0, 0.0));
    float c = ds_hash12(i + vec2(0.0, 1.0));
    float d = ds_hash12(i + vec2(1.0, 1.0));
    return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

float ds_noise01(vec2 p)
{
    return ds_noise1(p);
}

float ds_noise3(vec3 p)
{
    vec3 i = floor(p);
    vec3 f = fract(p);
    f = f * f * (3.0 - (2.0 * f));

    float n000 = ds_hash13(i);
    float n100 = ds_hash13(i + vec3(1.0, 0.0, 0.0));
    float n010 = ds_hash13(i + vec3(0.0, 1.0, 0.0));
    float n110 = ds_hash13(i + vec3(1.0, 1.0, 0.0));
    float n001 = ds_hash13(i + vec3(0.0, 0.0, 1.0));
    float n101 = ds_hash13(i + vec3(1.0, 0.0, 1.0));
    float n011 = ds_hash13(i + vec3(0.0, 1.0, 1.0));
    float n111 = ds_hash13(i + vec3(1.0, 1.0, 1.0));

    float nx00 = mix(n000, n100, f.x);
    float nx10 = mix(n010, n110, f.x);
    float nx01 = mix(n001, n101, f.x);
    float nx11 = mix(n011, n111, f.x);
    float nxy0 = mix(nx00, nx10, f.y);
    float nxy1 = mix(nx01, nx11, f.y);
    return mix(nxy0, nxy1, f.z);
}

float ds_fbm2(vec2 p)
{
    return 0.54 * ds_noise01(p)
        + 0.26 * ds_noise01((p * 2.1) + vec2(17.3, 5.1))
        + 0.13 * ds_noise01((p * 4.3) + vec2(31.7, 11.9))
        + 0.07 * ds_noise01(p * 9.0);
}

float ds_fbm3(vec3 p)
{
    return 0.54 * ds_noise3(p)
        + 0.26 * ds_noise3((p * 2.07) + vec3(17.3, 5.1, 9.7))
        + 0.13 * ds_noise3((p * 4.31) + vec3(31.7, 11.9, 23.3))
        + 0.07 * ds_noise3(p * 8.9);
}

// --- Палитры и тонмаппинг ---

vec3 ds_pal(float t, vec3 a, vec3 b, vec3 c, vec3 d)
{
    return a + (b * cos(DS_TAU * ((c * t) + d)));
}

// ACES (Narkowicz) без гаммы — для линейных расчётов.
vec3 ds_aces(vec3 x)
{
    return clamp((x * ((2.51 * x) + 0.03)) / ((x * ((2.43 * x) + 0.59)) + 0.14), 0.0, 1.0);
}

vec3 ds_tonemap(vec3 x)
{
    return pow(ds_aces(x), vec3(1.0 / 2.2));
}

vec3 ds_tonemap_fast(vec3 x)
{
    return pow(clamp(x / (1.0 + x), 0.0, 1.0), vec3(1.0 / 2.2));
}

// --- Разное ---

float ds_sstep(float a, float b, float x)
{
    // Безопасный smoothstep: корректно работает и при a > b.
    float t = clamp((x - a) / (b - a), 0.0, 1.0);
    return t * t * (3.0 - (2.0 * t));
}

float ds_pulse(float a, float b, float x)
{
    return ds_sat((x - a) / (b - a)) - ds_sat((x - b) / (b - a));
}
