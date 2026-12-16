shader_type sky;

// Небо бесшовной сцены: плавный переход «космос (звёзды/туманность) ↔ атмосфера планеты».
// Управляется юниформой atmo_density (0 — вакуум, 1 — плотная атмосфера у поверхности),
// локальным «верхом» up_direction (радиальная нормаль планеты в точке камеры) и
// направлением на звезду sun_direction (оба в мировых координатах сцены).
// Без TIME: анимация облаков/нагрева идёт от anim_time, детерминированного по демо-времени.

uniform float seed = 0.0;
uniform float atmo_density : hint_range(0.0, 1.0) = 0.0;
uniform vec3 atmo_color : source_color = vec3(0.30, 0.55, 0.95);
uniform vec3 zenith_color : source_color = vec3(0.10, 0.22, 0.45);
uniform vec3 horizon_color : source_color = vec3(0.55, 0.75, 1.0);
uniform vec3 sun_color : source_color = vec3(1.0, 0.85, 0.65);
uniform vec3 heat_color : source_color = vec3(1.0, 0.42, 0.12);
uniform vec3 up_direction = vec3(0.0, 1.0, 0.0);
uniform vec3 sun_direction = vec3(0.0, 0.0, 1.0);
uniform float cloud_amount : hint_range(0.0, 1.0) = 0.25;
uniform float star_brightness : hint_range(0.0, 3.0) = 1.0;
uniform float entry_heat : hint_range(0.0, 1.0) = 0.0;
uniform float anim_time = 0.0;
uniform float low_spec : hint_range(0.0, 1.0) = 0.0;

// Качество мира (пресеты из src/Core/UI/WorldQualitySettings.cs).
// Значения по умолчанию совпадают с прежним поведением шейдера: 800 звёзд (порог 0.972),
// две октавы туманности / Млечного Пути, три октавы облаков, полная плотность пыли.
uniform float star_threshold : hint_range(0.0, 1.0) = 0.972;
uniform float bright_threshold : hint_range(0.0, 1.0) = 0.993;
uniform float dust_amount : hint_range(0.0, 2.0) = 1.0;
uniform int nebula_octaves : hint_range(1, 3) = 2;
uniform int cloud_octaves : hint_range(1, 3) = 3;

float hash13(vec3 p)
{
    p = fract(p * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

float noise3(vec3 p)
{
    vec3 i = floor(p);
    vec3 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float n000 = hash13(i);
    float n100 = hash13(i + vec3(1.0, 0.0, 0.0));
    float n010 = hash13(i + vec3(0.0, 1.0, 0.0));
    float n110 = hash13(i + vec3(1.0, 1.0, 0.0));
    float n001 = hash13(i + vec3(0.0, 0.0, 1.0));
    float n101 = hash13(i + vec3(1.0, 0.0, 1.0));
    float n011 = hash13(i + vec3(0.0, 1.0, 1.0));
    float n111 = hash13(i + vec3(1.0, 1.0, 1.0));
    float nx00 = mix(n000, n100, f.x);
    float nx10 = mix(n010, n110, f.x);
    float nx01 = mix(n001, n101, f.x);
    float nx11 = mix(n011, n111, f.x);
    float nxy0 = mix(nx00, nx10, f.y);
    float nxy1 = mix(nx01, nx11, f.y);
    return mix(nxy0, nxy1, f.z);
}

float fbm2d(vec2 p)
{
    // Число октав задаётся пресетом качества (cloud_octaves); вес нормируется, чтобы яркость
    // облаков не «прыгала» при смене качества.
    float v = noise3(vec3(p, 3.7)) * 0.58;
    float weight = 0.58;
    if (cloud_octaves > 1)
    {
        v += noise3(vec3((p * 2.03) + vec2(7.1, 2.3), 9.1)) * 0.28;
        weight += 0.28;
    }

    if (cloud_octaves > 2)
    {
        v += noise3(vec3((p * 4.11) + vec2(1.7, 5.9), 4.3)) * 0.14;
        weight += 0.14;
    }

    return v / weight;
}

vec3 space_background(vec3 dir)
{
    vec3 sOff = fract(vec3(seed * 0.0137, seed * 0.0271, seed * 0.0419)) * 31.0;
    vec3 seed3 = vec3(fract(seed * 0.0071), fract(seed * 0.0113), fract(seed * 0.0197)) * 53.0;

    // Глубокий космос: лёгкий градиент и туманность из 3D-шума по направлению.
    vec3 col = mix(vec3(0.004, 0.006, 0.014), vec3(0.012, 0.016, 0.030), dir.y * 0.5 + 0.5);
    int nebOct = nebula_octaves;
    if (low_spec > 0.5)
    {
        nebOct = min(nebOct, 1);
    }

    float neb = noise3((dir * 2.25) + sOff);
    if (nebOct > 1)
    {
        neb = (neb * 0.62) + (noise3((dir * 4.9) + sOff.yzx) * 0.38);
    }

    if (nebOct > 2)
    {
        neb = (neb * 0.82) + (noise3((dir * 9.3) + sOff.zxy) * 0.18);
    }

    float region = smoothstep(0.42, 0.72, noise3((dir * 0.9) + sOff.zxy));
    float wisp = smoothstep(0.46, 0.68, neb) * region;
    vec3 nebCol = mix(vec3(0.10, 0.26, 0.38), vec3(0.38, 0.16, 0.42), smoothstep(0.35, 0.75, neb + dir.x * 0.1));
    col += nebCol * wisp * 0.45 * dust_amount;

    // Млечный Путь: широкая наклонная полоса с зернистостью.
    vec3 mwN = normalize(vec3(0.52 + (fract(seed * 0.0173) - 0.5) * 0.4, 0.70, 0.49 + (fract(seed * 0.0291) - 0.5) * 0.4));
    float lat = dot(dir, mwN);
    float band = exp(-(lat * lat) / 0.075);
    float halo = exp(-(lat * lat) / 0.45);
    float mwCloud = smoothstep(0.34, 0.66, neb + (region * 0.25));
    col += vec3(0.46, 0.56, 0.86) * ((band * (0.25 + 0.75 * mwCloud)) + (halo * 0.12)) * 0.30 * dust_amount;

    // Звёзды: две хэш-сетки направлений (мелкие и редкие яркие).
    vec3 grid = (dir * 230.0) + seed3;
    vec3 cell = floor(grid);
    vec3 local = fract(grid) - 0.5;
    float presence = hash13(cell);
    float point = smoothstep(0.20, 0.03, length(local));
    if (presence > star_threshold && point > 0.0)
    {
        float mag = hash13(cell + vec3(7.1, 3.7, 1.9));
        float temp = hash13(cell + vec3(13.0, 21.0, 5.0));
        vec3 scol = mix(vec3(1.0, 0.82, 0.64), vec3(0.74, 0.86, 1.0), temp);
        col += scol * point * (0.45 + (mag * 1.1)) * star_brightness;
    }

    vec3 brightGrid = (dir * 44.0) + seed3.zxy;
    vec3 bcell = floor(brightGrid);
    vec3 blocal = fract(brightGrid) - 0.5;
    if (hash13(bcell) > bright_threshold)
    {
        float halo2 = smoothstep(0.34, 0.0, length(blocal));
        col += vec3(0.78, 0.88, 1.0) * halo2 * halo2 * 1.4 * star_brightness;
    }

    return col;
}

void sky()
{
    vec3 dir = normalize(EYEDIR);
    vec3 up = normalize(up_direction);
    vec3 sun_dir = normalize(sun_direction);

    float d = clamp(atmo_density, 0.0, 1.0);
    float space_weight = 1.0 - smoothstep(0.0, 0.28, d);

    // --- Космос ---
    vec3 col = space_background(dir) * space_weight;

    // --- Звёздный диск/ореол (виден и из атмосферы, приглушается дымкой) ---
    float sd = clamp(dot(dir, sun_dir), 0.0, 1.0);
    float sun_vis = smoothstep(0.015, 0.65, d);
    float sun_disk = smoothstep(0.99975, 0.99992, sd);
    float sun_glow = (pow(sd, 260.0) * 0.55) + (pow(sd, 24.0) * 0.10 * d);
    col += sun_color * (((sun_disk * 2.4) + sun_glow) * sun_vis + (pow(sd, 520.0) * 0.06 * (1.0 - d)));

    // --- Атмосфера ---
    if (d > 0.001)
    {
        float elev = dot(dir, up);
        float up01 = clamp(elev, 0.0, 1.0);
        float grad = pow(up01, 0.42);
        vec3 atmo = mix(horizon_color, zenith_color, grad);
        // Ниже горизонта — плотная дымка горизонта.
        float below = smoothstep(0.0, -0.18, elev);
        atmo = mix(atmo, horizon_color * 0.92, below);

        // Солнечное рассеяние у горизонта и тёплый отсвет.
        float sun_h = pow(sd, 6.0);
        float horizon_glow = pow(1.0 - up01, 3.0) * (0.25 + 0.75 * sun_h);
        atmo += mix(horizon_color, sun_color, 0.45) * horizon_glow * 0.35;
        atmo += sun_color * pow(sd, 90.0) * 0.45 * (1.0 - below);

        // Облачный слой в небе: проекция направления на касательную плоскость.
        if (cloud_amount > 0.02 && elev > -0.02)
        {
            vec3 t1 = normalize(cross(up, abs(up.y) < 0.9 ? vec3(0.0, 1.0, 0.0) : vec3(1.0, 0.0, 0.0)));
            vec3 t2 = cross(up, t1);
            vec2 cp = vec2(dot(dir, t1), dot(dir, t2)) / max(elev + 0.28, 0.16);
            cp = (cp * 1.45) + vec2(anim_time * 0.004, anim_time * 0.0015);
            float cn = fbm2d(cp + vec2(3.1, 7.4));
            float cloud_th = 0.62 - (cloud_amount * 0.22);
            float clouds = smoothstep(cloud_th, cloud_th + 0.16, cn);
            clouds *= smoothstep(0.0, 0.22, elev) * cloud_amount * 1.45;
            float day_warm = 0.72 + (0.28 * sun_h);
            vec3 cloud_col = mix(horizon_color, vec3(0.95, 0.97, 1.0), 0.65) * day_warm;
            atmo = mix(atmo, cloud_col, clamp(clouds, 0.0, 0.85));
        }

        // Нагрев входа: оранжевая плазменная дымка у горизонта и по краям взгляда.
        float rim = pow(1.0 - abs(elev), 2.2);
        vec3 hot = mix(heat_color, vec3(1.0, 0.86, 0.52), pow(clamp(1.0 - d, 0.0, 1.0), 2.0) * 0.45);
        atmo = mix(atmo, hot * (0.95 + 0.45 * rim), entry_heat * (0.26 + 0.42 * rim));

        col = mix(col, atmo * mix(0.62, 1.0, d), smoothstep(0.0, 0.55, d));
        // Верхняя часть неба при d<1 ещё просвечивает космосом.
        col = mix(col, atmo * 0.6, d * 0.20 * smoothstep(0.3, 1.0, up01));
    }

    COLOR = col;
}
