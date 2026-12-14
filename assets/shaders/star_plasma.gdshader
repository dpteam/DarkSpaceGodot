shader_type canvas_item;
render_mode blend_mix;

#include "res://assets/shaders/lib/common.gdshaderinc"

// ============================================================================
// Dark Space — процедурная плазменная звезда (полноэкранный canvas_item).
//
// ИСТОЧНИК: Shadertoy-шейдер «Star» из GLSL пользователя (автор — владелец
// проекта, использование разрешено). Оригинал работает с двумя текстурами:
// iChannel0 (поверхность звезды) и iChannel1 (4 частоты для brightness).
//
// ЧТО ЗАМЕНЕНО (текстур и сэмплеров в шейдере нет вообще):
//   - iChannel1 → star_freqs(seed): четыре детерминированных псевдослучайных
//     значения [0,1] из ds_hash12 в тех же точках (0.01, 0.25), (0.07, 0.25),
//     (0.15, 0.25), (0.30, 0.25); brightness = freqs[1]*0.25 + freqs[2]*0.25
//     (+ brightness_bias, чтобы подстроить размер и яркость без смены seed);
//   - iChannel0 → star_sample(p): процедурная поверхность звезды на основе
//     domain-warped FBM (ds_noise3 / ds_fbm3 из common.gdshaderinc) — горячие
//     жёлто-белые ячейки, оранжевая плазма и тёмные прожилки. Второй отсчёт
//     (со сдвигом uOff по g-каналу первого) сохранён, как в оригинале;
//   - iTime → TIME * speed * 0.1; iResolution → UV полного экрана (0..1) +
//     resolution для соотношения сторон (FRAGCOORD/resolution не используется:
//     при stretch canvas_items FRAGCOORD задан в физических пикселях окна, а
//     resolution — в логических 640×480, и звезда уехала бы из центра);
//   - gl_FragColor → COLOR, альфа = 1.0 (непрозрачный фон);
//   - pow(fVal, 2.0) с возможным отрицательным основанием → c = max(..., 0),
//     затем c*c; деление на r в r ≈ 0 → max(r, 1e-3);
//   - 7 итераций цикла → quality (1..7, по умолчанию 4): амплитуды октав те же,
//     просто отбрасывается мелкая деталь; рекомендуется 3–4.
//
// Uniforms:
//   seed               — сид рисунка плазмы и псевдо-частот brightness;
//   speed              — множитель скорости анимации (1.0 = как в оригинале);
//   intensity          — общая яркость/экспозиция результата;
//   quality            — число октав шума короны, 1..7 (рекомендуется 3–4);
//   resolution         — логический размер кадра для соотношения сторон
//                        (640×480 по умолчанию; можно обновлять из C#);
//   color_orange       — основной оранжевый цвет (0.8, 0.65, 0.3);
//   color_orange_red   — красно-оранжевое свечение (0.8, 0.35, 0.1);
//   star_radius_base   — базовый радиус диска звезды (0.24, как в оригинале);
//   brightness_bias    — добавка к brightness из seed (по умолчанию 0.0);
//   use_aces           — 0: прямое ограничение [0,1] (цвета оригинала),
//                        1: тонмаппинг ds_aces (мягче пересветы короны).
//
// Использование: полноэкранный ColorRect (CanvasLayer/фон меню, заставки,
// экрана загрузки/гайда) либо квад в SubViewport 320×240 с соответствующим
// resolution. НЕ использовать как фон планеты главного меню (planet_background).
// При изменении размера вьюпорта обновляйте resolution из C#. Для Ps1Overlay
// (пикселизация ×2) эффективное разрешение 320×240 — этого достаточно.
//
// Производительность (Compatibility/ANGLE, RDP): на пиксель приходится
// 2 + 2*quality вызовов plasma_snoise (по 8 sin каждый): quality=4 → 10,
// quality=7 → 16. Два вызова star_sample (8 ds_noise3 каждый: FBM + domain warp)
// выполняются только внутри диска звезды (≈20% площади при brightness ≈ 0.23).
// ============================================================================

uniform float seed = 0.0;
uniform float speed : hint_range(0.0, 4.0) = 1.0;
uniform float intensity : hint_range(0.0, 4.0) = 1.0;
uniform int quality : hint_range(1, 7) = 4;
uniform vec2 resolution = vec2(640.0, 480.0);
uniform vec3 color_orange : source_color = vec3(0.8, 0.65, 0.3);
uniform vec3 color_orange_red : source_color = vec3(0.8, 0.35, 0.1);
uniform float star_radius_base : hint_range(0.05, 0.45) = 0.24;
uniform float brightness_bias : hint_range(-0.25, 0.5) = 0.0;
uniform bool use_aces = false;

// Четыре псевдо-значения iChannel1 в точках (0.01, 0.25), (0.07, 0.25),
// (0.15, 0.25), (0.30, 0.25). Сдвиг от seed детерминированно меняет набор.
vec4 star_freqs(float s)
{
    vec2 shift = vec2(s * 0.31, s * 0.17);
    return vec4(
        ds_hash12(vec2(0.01, 0.25) + shift),
        ds_hash12(vec2(0.07, 0.25) + shift),
        ds_hash12(vec2(0.15, 0.25) + shift),
        ds_hash12(vec2(0.30, 0.25) + shift));
}

// Периодический 3D value-noise из оригинала (snoise): решётка res×res×res
// с заворотом по каждой оси, псевдослучайные узлы через fract(sin(...)),
// трилинейная интерполяция со сглаживанием f = f*f*(3 - 2*f).
float plasma_snoise(vec3 uv, float res)
{
    const vec3 lattice = vec3(1.0, 100.0, 10000.0);
    uv *= res;
    vec3 uv0 = floor(mod(uv, res)) * lattice;
    vec3 uv1 = floor(mod(uv + vec3(1.0), res)) * lattice;
    vec3 f = fract(uv);
    f = f * f * (3.0 - (2.0 * f));

    vec4 v = vec4(
        uv0.x + uv0.y + uv0.z,
        uv1.x + uv0.y + uv0.z,
        uv0.x + uv1.y + uv0.z,
        uv1.x + uv1.y + uv0.z);
    vec4 r = fract(sin(v * 1e-3) * 1e5);
    float r0 = mix(mix(r.x, r.y, f.x), mix(r.z, r.w, f.x), f.y);
    r = fract(sin((v + uv1.z - uv0.z) * 1e-3) * 1e5);
    float r1 = mix(mix(r.x, r.y, f.x), mix(r.z, r.w, f.x), f.y);
    return mix(r0, r1, f.z) * 2.0 - 1.0;
}

// Процедурная замена iChannel0: кипящая поверхность звезды без текстур.
// p — те же координаты, что newUv/starUV в оригинале (не ограничены [0,1],
// поэтому вместо повтора текстуры работает бесконечный непрерывный шум).
// Основа: domain-warped FBM (ds_fbm3 / ds_noise3 из common.gdshaderinc):
// горячие жёлто-белые гребни, оранжевая плазма и тёмные волокнистые прожилки.
vec3 star_sample(vec2 p)
{
    // Масштаб и сдвиг от seed: рисунок гранул уникален для каждой звезды.
    vec2 q = (p * 1.35) + vec2(seed * 0.37, seed * 0.73);

    // «Кипение»: третья координата шума плывёт вместе с p.x, поэтому при
    // сдвиге newUv по времени плазма не просто едет, а перестраивается.
    float flow = (p.x * 0.9) + (p.y * 0.5) + (seed * 0.13);

    // Двумерное доменное искажение: два поля value-noise изгибают координаты,
    // превращая обычный FBM в волокна и завихрения плазмы.
    vec2 warp = vec2(
        ds_noise3(vec3((q * 1.15) + vec2(1.7, 9.2), (flow * 0.45) + 3.1)),
        ds_noise3(vec3((q.yx * 1.15) + vec2(8.3, 2.8), (flow * 0.45) + 7.7)));
    vec2 wq = q + ((warp - 0.5) * 1.9);

    // Крупные конвективные ячейки (4 октавы ds_fbm3), поле прожилок и мелкая
    // грануляция. Мелкая деталь сдвинута на warp, чтобы не отставать от плазмы.
    float cells = ds_fbm3(vec3((wq * 2.15) + vec2(2.2, 5.4), (flow * 0.5) + 0.5));
    float lanes_n = ds_noise3(vec3((wq * 3.4) + (warp * 1.5), (flow * 0.8) + 11.0));
    float fine = ds_noise3(vec3((wq * 8.5) - (warp * 1.3), (flow * 1.4) + 23.0));

    // Контраст температуры: холодные оранжевые области и горячие гребни.
    float heat = smoothstep(
        0.34, 0.68, cells + ((lanes_n - 0.5) * 0.22) + ((fine - 0.5) * 0.12));
    // Тёмные прожилки — узкая полоса вокруг уровня lanes_n ≈ 0.5; cool — широкие
    // холодные области, где крупный FBM ниже среднего.
    float lane = 1.0 - smoothstep(0.0, 0.055, abs(lanes_n - 0.5));
    float cool = 1.0 - smoothstep(0.30, 0.46, cells);

    // В композиции к поверхности добавляются база и starGlow, поэтому палитра
    // здесь темнее итогового пикселя: так гранулы не выгорают в плоский жёлтый.
    vec3 deep = color_orange_red * 0.06;
    vec3 ember = color_orange_red * 0.55;
    vec3 mid = mix(color_orange_red, color_orange, 0.35) * 0.70;
    vec3 hot = vec3(0.95, 0.86, 0.66);

    vec3 col = mix(deep, ember, smoothstep(0.0, 0.35, heat));
    col = mix(col, mid, smoothstep(0.30, 0.65, heat));
    col = mix(col, hot, smoothstep(0.66, 0.94, heat));

    col *= 1.0 - (0.72 * lane);
    col *= 1.0 - (0.30 * cool);
    col *= 0.86 + (0.30 * fine);

    // Бело-жёлтые гребни самых горячих участков (не поверх тёмных прожилок).
    float crest = smoothstep(0.68, 0.93, cells) * smoothstep(0.50, 0.80, lanes_n)
        * (1.0 - lane);
    col += vec3(1.0, 0.90, 0.68) * crest * 0.55;

    return max(col, vec3(0.0));
}

void fragment()
{
    // Координаты кадра и время в масштабе оригинала (iTime * 0.1).
    // UV полного экрана всегда даёт [0,1] и центр (0.5, 0.5), в том числе при
    // растяжении canvas_items (там FRAGCOORD измеряется в физических пикселях
    // окна 1280×960, а resolution — логический размер 640×480). resolution
    // задаёт соотношение сторон; при необходимости его обновляет C#.
    vec2 res = max(resolution, vec2(1.0));
    vec2 uv = UV;
    float time = TIME * speed * 0.1;

    // Замена iChannel1: brightness = freqs[1] * 0.25 + freqs[2] * 0.25.
    vec4 freqs = star_freqs(seed);
    float brightness = ((freqs.y + freqs.z) * 0.25) + brightness_bias;
    brightness = clamp(brightness, 0.0, 1.0);

    float radius = star_radius_base + (brightness * 0.2);
    float inv_radius = 1.0 / max(radius, 1e-3);

    float aspect = res.x / res.y;
    vec2 p = uv - 0.5;
    p.x *= aspect;

    // fade: 0 в центре, 1 на окружности радиуса 0.5 высоты кадра.
    float fade = sqrt(max(length(2.0 * p), 0.0));
    float f_val1 = 1.0 - fade;
    float f_val2 = 1.0 - fade;
    float dist = length(p);
    float angle = atan(p.x, p.y) / 6.28318530718;
    vec3 coord = vec3(angle, dist, time * 0.1);

    // Две «модулирующие» октавы, задающие частоты ряби короны.
    float new_time1 = abs(plasma_snoise(
        coord + vec3(0.0, -time * (0.35 + (brightness * 0.001)), time * 0.015), 15.0));
    float new_time2 = abs(plasma_snoise(
        coord + vec3(0.0, -time * (0.15 + (brightness * 0.001)), time * 0.015), 45.0));

    // 7 октав оригинала; quality отсекает хвост цикла через break.
    vec3 swirl_coord = coord + vec3(0.0, -time, time * 0.2);
    for (int i = 1; i <= 7; i++)
    {
        if (i > quality)
        {
            break;
        }
        float power = pow(2.0, float(i + 1));
        f_val1 += (0.5 / power) * plasma_snoise(
            swirl_coord, power * 10.0 * (new_time1 + 1.0));
        f_val2 += (0.5 / power) * plasma_snoise(
            swirl_coord, power * 25.0 * (new_time2 + 1.0));
    }

    // Корона: максимум с нулём до возведения в квадрат (в оригинале pow от
    // отрицательного основания не определён), поэтому c*c вместо pow(c, 2.0).
    float fade_mask = max(1.1 - fade, 0.0);
    float c1 = max(f_val1 * fade_mask, 0.0);
    float c2 = max(f_val2 * fade_mask, 0.0);
    float corona = ((c1 * c1) + (c2 * c2)) * 50.0;
    corona *= 1.2 - new_time1;

    // --- Сферическая проекция для поверхности звезды (как в оригинале) ---
    vec2 sp = (-1.0 + (2.0 * uv));
    sp.x *= aspect;
    sp *= 2.0 - brightness;
    float r = dot(sp, sp);
    // При r → 0 предел (1 - sqrt(1 - r)) / r равен 0.5; max(r, 1e-3) убирает 0/0.
    float f = ((1.0 - sqrt(abs(1.0 - r))) / max(r, 1e-3)) + (brightness * 0.5);

    // --- Диск звезды: заменяем два сэмпла iChannel0 процедурой ---
    vec3 star_sphere = vec3(0.0);
    if (dist < radius)
    {
        // Корона внутри диска видна только у самого лимба.
        corona *= pow(clamp(dist * inv_radius, 0.0, 1.0), 24.0);

        vec2 new_uv = (sp * f) + vec2(time, 0.0);
        vec3 tex_sample = star_sample(new_uv);
        // Сдвиг второго образца по g-каналу первого — фирменный приём оригинала.
        float u_off = (tex_sample.g * brightness * 4.5) + time;
        vec2 star_uv = new_uv + vec2(u_off, 0.0);
        star_sphere = star_sample(star_uv);
    }

    float star_glow = clamp(1.0 - (dist * (1.0 - brightness)), 0.0, 1.0);

    // Финальная композиция 1-в-1 с оригиналом:
    // база сферы + поверхность + корона + красно-оранжевое свечение.
    vec3 col = vec3(f * (0.75 + (brightness * 0.3)) * color_orange);
    col += star_sphere;
    col += corona * color_orange;
    col += star_glow * color_orange_red;

    col *= intensity;
    col = max(col, vec3(0.0));
    if (use_aces)
    {
        col = ds_aces(col);
    }
    else
    {
        col = clamp(col, 0.0, 1.0);
    }

    // Полноэкранный непрозрачный фон: альфа всегда 1.0.
    COLOR = vec4(col, 1.0);
}
