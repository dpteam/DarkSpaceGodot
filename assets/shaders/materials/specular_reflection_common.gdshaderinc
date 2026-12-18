// Общие помощники пресетов Specular/Reflection (Serious Engine-семантика).
// Подключается из assets/shaders/materials/specular*.gdshader и reflection*.gdshader:
//   #include "res://assets/shaders/materials/specular_reflection_common.gdshaderinc"
// Внешних ассетов и тяжёлых фич нет: функции дешёвые (Compatibility/ANGLE/LowSpec/H700).

const float SR_INV_PI = 0.31830988618;
const float SR_INV_TAU = 0.15915494309;
// Текстура считается «пустой» (не задана / процедурная белая), если все каналы >= порога.
const float SR_WHITE_EPSILON = 0.985;

// Блик Блинна-Фонга: N, V, L — в одном пространстве (view space), нормализованы снаружи.
// strength — сила (альфа specular_color * маска текстуры), power — ширина блика.
float sr_specular(vec3 n, vec3 v, vec3 l, float power, float strength)
{
    vec3 h = normalize(l + v);
    float ndl = max(dot(n, l), 0.0);
    float ndh = max(dot(n, h), 0.0);
    // Ширину зажимаем: power <= 0 превратил бы блик в плато, NaN испортил бы весь кадр.
    float width = clamp(power, 1.0, 256.0);
    return pow(ndh, width) * ndl * max(strength, 0.0);
}

// Эквиректангулярные (сферические) UV из вектора отражения во view space.
vec2 sr_reflection_uv(vec3 r)
{
    float lon = atan(r.z, r.x) * SR_INV_TAU + 0.5;
    float lat = acos(clamp(r.y, -1.0, 1.0)) * SR_INV_PI;
    return vec2(lon, lat);
}

// Процедурный fallback отражения: холодное небо + светлая полоса горизонта.
// Нужен, когда reflection_texture белая/не задана — ассетов в проекте нет по правилам.
vec3 sr_reflection_gradient(vec3 r)
{
    float up = clamp((r.y * 0.5) + 0.5, 0.0, 1.0);
    vec3 sky = mix(vec3(0.06, 0.08, 0.13), vec3(0.44, 0.55, 0.78), pow(up, 1.7));
    float horizon = exp(-abs(r.y) * 7.0);
    return clamp(sky + (vec3(0.30, 0.26, 0.18) * horizon), 0.0, 1.0);
}

// 1.0 — текстура «пустая» (заменяем на процедурный градиент), иначе 0.0.
float sr_blank_texture(vec3 c)
{
    return step(SR_WHITE_EPSILON, min(min(c.r, c.g), c.b));
}

// Гейт слоя отражения: quality <= 0 или LowSpec выключают слой целиком (экономим выборку).
float sr_reflection_layer_open(float quality, float low_spec)
{
    return (quality >= 0.5 && low_spec < 0.5) ? 1.0 : 0.0;
}

// Зажим эмиссии в 0..1: блик и отражение — фейковые слои, PS1-палитру не раздуваем.
vec3 sr_clamp_hdr(vec3 c)
{
    return clamp(c, vec3(0.0), vec3(1.0));
}