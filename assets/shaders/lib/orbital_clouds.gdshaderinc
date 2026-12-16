// Общая библиотека грозового облачного слоя планетарной сферы Dark Space.
//
// Используется двумя шейдерами одного слоя:
//   * orbital_storm_clouds.gdshader — сами облака + молнии (blend_mix, unshaded);
//   * orbital_cloud_shadow.gdshader — тени облаков на поверхности (blend_mul, unshaded).
// Оба обязаны получать одинаковые oc_* uniform-ы, иначе тень «съедет» с облаком.
//
// ИСТОЧНИК: референс владельца проекта (Shadertoy, объёмный луч-марш облаков по AABB:
// Perlin/fBm, плотность, Henyey–Greenstein, Beer–Lambert, blue-noise дизеринг, ACES, молнии
// из трёх цилиндров с fBm-смещением, strikeFrequency = 0.1). Здесь НЕ портируется луч-марш:
// на сфере планетарного масштаба в Compatibility/ANGLE и на Mali-G31 он не окупается.
// Взяты идеи и константы образа: fBm-плотность, мягкое затухание света, тёплый терминатор,
// голубые разряды с ореолом и засветкой облака, редкие удары. Геометрия — готовая сфера,
// «объём» даётся слоями шума и затенением плотных ядер, а не шагами луча.
//
// Почему аналитическое поле, а не текстуры: в проекте нет текстурных ассетов, всё
// процедурное и детерминированное по сиду (см. AGENT.md, «Запреты» п.1).
//
// Соглашения:
//   * lat = asin(n.y), lon = atan(n.x, n.z) — как в planet_surface.gdshader;
//   * oc_cell_* приходят из C# (src/Core/Atmosphere/Storms) в радианах: (lat, lon, radius, strength);
//   * oc_detail 0/1/2 — 2/3/4 октавы шума; oc_layers 1..3 — слои «объёма»;
//   * время — TIME (секунды сцены); расписание вспышек считает C# (детерминизм по сиду и SimTime).

#include "res://assets/shaders/lib/common.gdshaderinc"

// --- Форма слоя и анимация ---
uniform float oc_seed = 0.0;
uniform float oc_speed : hint_range(-0.2, 0.2) = 0.010;       // дрейф облаков, оборотов/с
uniform float oc_band_speed : hint_range(-0.05, 0.05) = 0.006; // зональный сдвиг (полосы по широтам)
uniform float oc_coverage : hint_range(0.0, 1.0) = 0.55;      // покрытие сферы (порог поля)
uniform float oc_density : hint_range(0.0, 1.0) = 0.85;       // плотность ядер
uniform float oc_opacity : hint_range(0.0, 1.0) = 0.85;       // итоговая непрозрачность слоя
uniform float oc_storm : hint_range(0.0, 1.0) = 0.0;          // сила бурь (контраст ячеек)
uniform int oc_style : hint_range(0, 5) = 0;                  // 0 вода, 1 кислота, 2 метан/дымка, 3 полосы, 4 пыль, 5 пепел
uniform int oc_detail : hint_range(0, 2) = 1;
uniform int oc_layers : hint_range(1, 3) = 1;

// --- Ячейки бурь/циклонов (пятна с вращением) ---
uniform vec4 oc_cell_a = vec4(0.0, 0.0, 0.0, 0.0);
uniform vec4 oc_cell_b = vec4(0.0, 0.0, 0.0, 0.0);
uniform vec4 oc_cell_c = vec4(0.0, 0.0, 0.0, 0.0);
uniform vec4 oc_cell_d = vec4(0.0, 0.0, 0.0, 0.0);
uniform int oc_cell_count : hint_range(0, 4) = 0;
uniform float oc_cell_spin : hint_range(0.0, 2.0) = 0.05;     // оборотов/с (вихрь пятна)

const float OC_TAU = 6.28318530718;
const float OC_PI = 3.14159265359;

vec3 oc_dir(float lat, float lon)
{
    float cl = cos(lat);
    return vec3(cl * sin(lon), sin(lat), cl * cos(lon));
}

vec3 oc_rotate_y(vec3 n, float a)
{
    float c = cos(a);
    float s = sin(a);
    return vec3((c * n.x) + (s * n.z), n.y, (-s * n.x) + (c * n.z));
}

// Поворот точки сферы вокруг оси center (Родригес): даёт закрутку пятна-циклона.
vec3 oc_rotate_axis(vec3 n, vec3 axis, float a)
{
    float c = cos(a);
    float s = sin(a);
    return (n * c) + (cross(axis, n) * s) + (axis * dot(axis, n) * (1.0 - c));
}

vec4 oc_cell_at(int index)
{
    if (index == 0)
    {
        return oc_cell_a;
    }

    if (index == 1)
    {
        return oc_cell_b;
    }

    if (index == 2)
    {
        return oc_cell_c;
    }

    return oc_cell_d;
}

// Закрутка домена вокруг ячеек бурь: чем ближе к центру пятна, тем сильнее вращение.
// Дешевле, чем считать угол: сравниваем 1 − dot с порогом (без acos на пиксель).
vec3 oc_cell_warp(vec3 n, float time)
{
    for (int i = 0; i < 4; i++)
    {
        if (i >= oc_cell_count)
        {
            break;
        }

        vec4 cell = oc_cell_at(i);
        float radius = max(cell.z, 0.02);
        vec3 center = oc_dir(cell.x, cell.y);
        float lim = 1.0 - cos(radius * 1.35);
        float d = 1.0 - dot(n, center);
        if (d >= lim || lim <= 1.0e-6)
        {
            continue;
        }

        float w = 1.0 - (d / lim);
        w *= w;
        float angle = cell.w * w * (1.6 + (oc_cell_spin * OC_TAU * time));
        n = oc_rotate_axis(n, center, angle);
    }

    return n;
}

// Октавы шума: одна октава — 8 хэшей ds_hash13 (см. lib/common.gdshaderinc).
float oc_fbm(vec3 p, int octaves)
{
    float value = 0.0;
    float amplitude = 0.55;
    float total = 0.0;
    for (int i = 0; i < 4; i++)
    {
        if (i >= octaves)
        {
            break;
        }

        value += amplitude * ds_noise3(p);
        total += amplitude;
        p = (p * 2.07) + vec3(11.3, 7.1, 5.7);
        amplitude *= 0.52;
    }

    return total > 0.0 ? value / total : 0.0;
}

int oc_octaves()
{
    if (oc_detail <= 0)
    {
        return 2;
    }

    if (oc_detail == 1)
    {
        return 3;
    }

    return 4;
}

// Частота поля и растяжение по осям зависят от химии облаков.
vec3 oc_frequency()
{
    if (oc_style == 1)
    {
        // Кислотная пелена Венеры: крупные медленные волны, почти без просветов.
        return vec3(1.6, 1.6, 1.6);
    }

    if (oc_style == 2)
    {
        // Метановые/ледяные/дымка: тонкая пелена с мелкой рябью.
        return vec3(2.2, 2.2, 2.2);
    }

    if (oc_style == 3)
    {
        // Полосы газового гиганта: сильное растяжение по долготе.
        return vec3(1.4, 4.6, 1.4);
    }

    if (oc_style == 4)
    {
        // Пыль/песок: вытянутые штрихи вдоль широт.
        return vec3(0.9, 3.4, 0.9);
    }

    if (oc_style == 5)
    {
        // Пепел: рваные тёмные клубы.
        return vec3(2.8, 2.8, 2.8);
    }

    // Вода: пухлые кучевые.
    return vec3(2.4, 1.9, 2.4);
}

// Порог поля по покрытию: больше покрытия — ниже порог (облака занимают больше сферы).
float oc_threshold()
{
    return mix(0.62, 0.16, clamp(oc_coverage, 0.0, 1.0));
}

// Один слой облачного поля в [0, 1]: 0 — чистый воздух, 1 — плотное ядро.
float oc_layer_field(vec3 n, float time, int layer)
{
    vec3 p = oc_cell_warp(n, time);

    // Дрейф по долготе + зональные ветры (сдвиг сильнее в средних широтах — полосы по широтам).
    float lat = asin(clamp(p.y, -1.0, 1.0));
    float drift = oc_speed * OC_TAU * time * (1.0 + (0.35 * float(layer)));
    p = oc_rotate_y(p, -drift);
    float shear = oc_band_speed * OC_TAU * time * sin((lat * 3.0) + oc_seed);
    p = oc_rotate_y(p, shear * float(layer + 1));

    vec3 q = (p * oc_frequency()) + vec3(oc_seed * 3.17, oc_seed * 1.91, oc_seed * 2.53) + (float(layer) * 4.7);
    float field = oc_fbm(q, oc_octaves());

    if (oc_style == 1)
    {
        // Кислотный слой Венеры: плотная пелена с полосами и завихрениями, редкие тонкие
        // просветы. Диапазон поля держим ниже порога насыщения, чтобы рисунок читался,
        // а не превращался в ровный диск (проверено кадром).
        float bands = (sin((lat * 12.0) + (field * 6.0) + (oc_seed * 2.0)) * 0.5) + 0.5;
        field = 0.26 + (0.38 * field) + (0.24 * bands);
    }
    else if (oc_style == 3)
    {
        // Полосы газового гиганта: синус по широте, искажённый турбулентностью.
        float bands = sin((lat * 14.0) + (field * 7.0) + (oc_seed * 2.0)) * 0.5 + 0.5;
        field = mix(field, bands, 0.55);
    }
    else if (oc_style == 4)
    {
        // Пыль: длинные штрихи + пылевая мгла между ними.
        field = mix(field, smoothstep(0.35, 0.85, field), 0.6);
    }
    else if (oc_style == 5)
    {
        // Пепел: резкие тёмные клубы с яркими краями.
        field = smoothstep(0.25, 0.72, field);
    }
    else if (oc_style == 2)
    {
        // Дымка: низкий контраст.
        field = mix(0.5, field, 0.6);
    }

    // Ячейки бурь добавляют плотности и контраста возле своего центра.
    for (int i = 0; i < 4; i++)
    {
        if (i >= oc_cell_count)
        {
            break;
        }

        vec4 cell = oc_cell_at(i);
        vec3 center = oc_dir(cell.x, cell.y);
        float lim = 1.0 - cos(max(cell.z, 0.02));
        float d = 1.0 - dot(n, center);
        if (d < lim && lim > 1.0e-6)
        {
            float w = 1.0 - (d / lim);
            field += w * w * cell.w * oc_storm * 0.55;
        }
    }

    return clamp(field, 0.0, 1.0);
}

// Итоговая плотность облаков в точке (0..1): сумма слоёв «объёма» с затуханием.
float oc_cloud_density(vec3 n, float time)
{
    float threshold = oc_threshold();
    float soft = mix(0.30, 0.12, oc_storm);
    float density = 0.0;
    float weight = 1.0;
    for (int layer = 0; layer < 3; layer++)
    {
        if (layer >= clamp(oc_layers, 1, 3))
        {
            break;
        }

        float field = oc_layer_field(n, time, layer);
        float band = smoothstep(threshold, threshold + soft, field);
        if (oc_style == 1)
        {
            // Кислотная пелена Венеры почти сплошная (порог низкий из-за покрытия 0.98),
            // поэтому видимый рисунок даём модуляцией плотности полосами поля.
            band *= 0.62 + (0.38 * smoothstep(0.30, 0.72, field));
        }

        density = max(density, band * weight);
        weight *= 0.72;
    }

    return clamp(density * oc_density, 0.0, 1.0);
}
