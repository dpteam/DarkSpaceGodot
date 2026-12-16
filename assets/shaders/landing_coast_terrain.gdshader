shader_type canvas_item;
render_mode blend_mix;

// Dark Space — полноэкранный процедурный берег/побережье (скалы + море + светящаяся кромка прибоя)
// для фона посадки/снижения, загрузочного экрана или 2D-вставки (canvas_item; без текстур, без iChannel,
// без TAA/истории кадра и iMouse).
//
// Источник идеи: референс владельца проекта «coast/shores terrain» (Shadertoy raymarch rock + sea +
// shoreline glow, docs/ref-coast-terrain.glsl.txt):
//   - coast_noise(p): 3 октавы sin(p.x + sin(2*p.y)) с поворотом m2, p = m2*p*f + 0.6, f *= 1.2;
//   - coast_noised(p): то же + аналитическая производная (vec3(value, d/dx, d/dy));
//   - fbmabs(p): октавы abs(noise(p*f)+0.5)/f, f*=2, поворот im2; sky() — sin-палитра от fbmabs;
//   - sea(p): 8 октав (1-abs(noise(p*f+0.9*time)))/f с доменным сдвигом по r и time;
//   - terrainIq(p): 6 октав iq-эрозии: noised → d+=n.yz, a+=b*n.x/(1+dot(d,d)), b*=0.5, p=m2*p*2;
//   - map(p)=min(d1,d2): d1=p.y-0.1*p.z+0.2-rocks(p.xz), d2=p.y-0.4*sea(p.xz), dh=d2-d1;
//   - нормали rocks/sea конечными разностями, BRDF камня (r*k*k, r*k, r*0.8), светящаяся кромка
//     r+=0.5*exp(20*dh) при dh∈(-0.02,0), вода при dh<0.02: отражение/блик/тёплое свечение/небо;
//   - база 0.1; sky() при промахе.
//
// Упрощения под Godot 4.7.2 Compatibility (RDP/ANGLE, 640×480 или SubViewport 320×240):
//   - нет текстур/iChannel: coast_noise/coast_noised считаются прямо в шейдере (3 sin-октавы);
//   - число шагов марша: 36 / 56 / 80 для quality = 1 / 2 / 3 (вместо 128), max_distance = 28 (вместо 35),
//     iterations_override / max_distance можно переопределить;
//   - октавы уменьшены и вынесены в uniform: rock_octaves 1..6 (по умолчанию 4 вместо 6),
//     sea_octaves 1..8 (по умолчанию 4 вместо 8), sky_octaves 2..6 (по умолчанию 4 вместо 8);
//   - нет TAA/истории: камера движется медленно (ro=(0,2,-2+0.2*time)), для скриншотов time_override;
//   - бюджет (quality=2, rock_octaves=4, sea_octaves=4, sky_octaves=4): один map() = 4 noised + 4 noise
//     ≈ 24 sin-октавы; марш до 56 шагов + нормали (4+4 вызова rocks/sea) + sky; на пиксель рельефа
//     ориентировочно ~1300–1500 sin-октав (в 2–3 раза дешевле полной версии 128 шагов × (6+8) октав).
//     Для RDP: quality=1 (36 шагов), rock_octaves=3, sea_octaves=3, sky_octaves=2–3.
//   - sky_tint/exposure/gamma — мягкий пост; в референсе база 0.1 и сырой цвет, здесь добавлена
//     гамма-коррекция для консистентности с другими полноэкранными шейдерами.

uniform vec2 resolution = vec2(640.0, 480.0);
uniform float seed = 0.0;
uniform float speed = 1.0;
uniform int quality : hint_range(1, 3) = 2;
uniform int iterations_override = 0; // 0 — авто (36/56/80); >0 — ручное число шагов (8..128)
uniform int rock_octaves : hint_range(1, 6) = 4;
uniform int sea_octaves : hint_range(1, 8) = 4;
uniform int sky_octaves : hint_range(2, 6) = 4;
uniform float max_distance : hint_range(4.0, 60.0) = 28.0;
uniform float time_override = -1.0; // >=0 — фиксированное время (кадры/отладка), -1 — TIME*speed

uniform vec3 light_dir = vec3(-0.408248, 0.408248, -0.816497); // normalize(vec3(-2, 2, -4))
uniform vec3 shore_glow_color = vec3(0.9, 0.2, 0.05);
uniform vec3 specular_color = vec3(0.8);
uniform vec3 base_color = vec3(0.1);
uniform vec3 sky_tint = vec3(1.0);
uniform vec3 rock_color = vec3(1.0); // Множитель палитры скал (по умолчанию 1 — исходный референс)
uniform float exposure : hint_range(0.2, 4.0) = 1.0;
uniform float gamma = 0.4545;

const mat2 M2 = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8));
const mat2 IM2 = mat2(vec2(0.8, -0.6), vec2(0.6, 0.8));

// --- noise(p): 3 октавы sin(p.x + sin(2*p.y)), поворот M2, f*=1.2 ---
float coast_noise(vec2 p)
{
    vec2 seed_offset = vec2(seed * 7.3, seed * 11.9);
    float f = 1.0;
    float res = 0.0;
    for (int i = 0; i < 3; i++)
    {
        p = (M2 * p * f) + 0.6;
        res += sin(p.x + sin(2.0 * p.y));
        f *= 1.2;
    }

    return res / 3.0;
}

// --- noised(p): значение + аналитическая производная (квинтические производные не нужны: sin-цепочка) ---
vec3 coast_noised(vec2 p)
{
    vec2 seed_offset = vec2(seed * 7.3, seed * 11.9);
    p += seed_offset * 0.15;
    float f = 1.0;
    float res = 0.0;
    vec2 dres = vec2(0.0);
    mat2 jac = mat2(1.0);

    for (int i = 0; i < 3; i++)
    {
        p = (M2 * p * f) + 0.6;
        float a = p.x + sin(2.0 * p.y);
        res += sin(a);
        jac = M2 * jac * f;
        vec2 g = vec2(1.0, 2.0 * cos(2.0 * p.y)) * jac; // производная a по исходному p (строка * матрица)
        dres += cos(a) * g;
        f *= 1.2;
    }

    return vec3(res, dres) / 3.0;
}

// --- fbmabs(p): октавы abs(noise+0.5)/f, f*=2, чередование поворота im2 ---
float coast_fbmabs(vec2 p)
{
    vec2 seed_offset = vec2(seed * 3.1, seed * 5.7);
    float f = 1.0;
    float r = 0.0;
    for (int i = 0; i < 6; i++)
    {
        if (i >= sky_octaves)
        {
            break;
        }

        r += abs(coast_noise(p * f + seed_offset) + 0.5) / f;
        f *= 2.0;
        p = IM2 * p;
    }

    return 1.0 - (r * 0.5);
}

// --- sky(p): sin-палитра от fbmabs ---
vec3 coast_sky(vec2 p, float time)
{
    float f = coast_fbmabs((p * 4.0) - (0.02 * time));
    return (sin(vec3(1.7, 1.5, 1.0) + 0.7 + (0.9 * f)) + 0.25) * sky_tint;
}

// --- sea(p): 8 октав (сокращаем до sea_octaves), 1-abs(noise(p*f+0.9*time)) ---
float coast_sea(vec2 p, float time)
{
    vec2 seed_offset = vec2(seed * 2.3, seed * 4.1);
    p += seed_offset * 0.2;
    float f = 1.0;
    float r = 0.0;
    for (int i = 0; i < 8; i++)
    {
        if (i >= sea_octaves)
        {
            break;
        }

        r += (1.0 - abs(coast_noise((p * f) + (0.9 * time) + seed_offset))) / f;
        f *= 2.0;
        p -= vec2(-0.01, 0.04) * (r - (0.2 * time) / (0.1 - f));
    }

    return (r / 4.0) + 0.5;
}

// --- terrainIq(x): 6 октав iq-эрозии (сокращаем до rock_octaves) ---
float coast_rocks(vec2 p)
{
    vec2 seed_offset = vec2(seed * 5.3, seed * 9.7);
    p += seed_offset * 0.1;
    float a = 0.0;
    float b = 1.0;
    vec2 d = vec2(0.0);
    for (int i = 0; i < 6; i++)
    {
        if (i >= rock_octaves)
        {
            break;
        }

        vec3 n = coast_noised(p);
        d += n.yz;
        a += b * n.x / (1.0 + dot(d, d));
        b *= 0.5;
        p = M2 * p * 2.0;
    }

    return (0.3 * a) + 0.5;
}

// --- map(p): min(rock, sea), dh = d2 - d1 ---
// z-слагаемое скалы инвертировано (+0.1*p.z вместо -0.1*p.z из референса): это эквивалент
// «z-x swap with -z» трансформа камеры референса — берег поднимается впереди по курсу (в −z),
// а камера стартует над водой и идёт к линии прибоя.
float coast_map(vec3 p, float time, out float dh)
{
    float d1 = p.y + (0.1 * p.z) + 0.2 - coast_rocks(p.xz);
    float d2 = p.y - (0.4 * coast_sea(p.xz, time));
    dh = d2 - d1;
    return min(d1, d2);
}

// Нормали конечными разностями (rock: eps 0.004, вертикаль 0.008; sea: eps 0.002, вертикаль 0.004).
vec3 coast_normal_rocks(vec2 p)
{
    vec2 e = vec2(0.004, 0.0);
    return normalize(vec3(
        coast_rocks(p + e.xy) - coast_rocks(p - e.xy),
        0.008,
        coast_rocks(p + e.yx) - coast_rocks(p - e.yx)));
}

vec3 coast_normal_sea(vec2 p, float time)
{
    vec2 e = vec2(0.002, 0.0);
    return normalize(vec3(
        coast_sea(p + e.xy, time) - coast_sea(p - e.xy, time),
        0.004,
        coast_sea(p + e.yx, time) - coast_sea(p - e.yx, time)));
}

void fragment()
{
    vec2 res = max(resolution, vec2(1.0));
    // FRAGCOORD в canvas_item (Godot 4.7 Compatibility) идёт сверху вниз; переворачиваем Y.
    vec2 q = ((2.0 * FRAGCOORD.xy) - res) / res.y;
    q.y = -q.y;

    float t_anim = (time_override >= 0.0) ? time_override : (TIME * speed);
    // В референсе time = -iTime: волны/небо идут навстречу; камера медленно летит к берегу (−z).
    float time = -t_anim;

    vec3 ro = vec3(0.35 * sin(t_anim * 0.10), 2.2, 7.5 - (0.12 * t_anim));
    vec3 rd = normalize(vec3(q.x, q.y, -2.0));

    vec3 li = light_dir;
    float li_len = length(li);
    li = li_len > 1e-5 ? (li / li_len) : normalize(vec3(-2.0, 2.0, -4.0));

    int iters = (quality <= 1) ? 36 : ((quality == 2) ? 56 : 80);
    if (iterations_override > 0)
    {
        iters = clamp(iterations_override, 8, 128);
    }

    // --- Марш (sphere tracing: t += h), precis = 0.001 ---
    float t = 0.0;
    float dh = 0.0;
    float dh_hit = 0.0;
    bool hit = false;
    for (int i = 0; i < 128; i++)
    {
        if (i >= iters)
        {
            break;
        }

        vec3 p = ro + (rd * t);
        float h = coast_map(p, time, dh);
        if (h < 0.001)
        {
            hit = true;
            dh_hit = dh;
            break;
        }

        t += h;
        if (t > max_distance)
        {
            break;
        }
    }

    vec3 col;
    if (hit)
    {
        vec3 pos = ro + (rd * t);
        float k = coast_rocks(pos.xz) * 2.0;

        // --- Камень: нормаль, диффуз, светящаяся кромка у воды ---
        vec3 nor = coast_normal_rocks(pos.xz);
        float r = max(dot(nor, li), 0.05) / 2.0;
        if (dh_hit < 0.0 && dh_hit > -0.02)
        {
            r += 0.5 * exp(20.0 * dh_hit);
        }

        vec3 col1 = rock_color * vec3(r * k * k, r * k, r * 0.8);

        // --- Вода (dh < 0.02): отражение, тёплое свечение берега, блик, небо ---
        if (dh_hit < 0.02)
        {
            vec3 nor_sea = coast_normal_sea(pos.xz, time);
            vec3 refl = reflect(rd, nor_sea);
            col1 += shore_glow_color * (dh_hit * 0.4);
            col1 += pow(max(dot(li, refl), 0.0), 5.0) * specular_color;
            col1 += 0.2 * coast_sky(refl.xz / max(0.5 + refl.y, 0.1), time);
        }

        col = base_color + col1;
    }
    else
    {
        col = coast_sky(rd.xz * (0.1 + rd.y), time);
    }

    // --- Мягкий пост: экспозиция, гамма, лёгкая виньетка ---
    col = 1.0 - exp(-max(col, vec3(0.0)) * exposure);
    col = pow(max(col, vec3(0.0)), vec3(gamma));
    vec2 vq = FRAGCOORD.xy / res;
    float vig = pow(max(16.0 * vq.x * vq.y * (1.0 - vq.x) * (1.0 - vq.y), 0.0), 0.1) * 0.9 + 0.1;
    col *= vig;

    COLOR = vec4(clamp(col, 0.0, 1.0), 1.0);
}
