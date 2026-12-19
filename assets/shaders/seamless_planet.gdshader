shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled;

// Единый процедурный шейдер планеты для бесшовной сцены.
// Один и тот же материал работает на орбите, в атмосфере и у поверхности:
// меняются только плавные юниформы detail / atmo_strength / octaves / fog_*.
// Всё процедурно (3D value-noise по направлению от центра), без текстур и TIME.

uniform float seed = 0.0;
// 0 — rocky/desert, 1 — oceanic, 2 — jungle, 3 — gas giant, 4 — ice,
// 5..8 — volcanic/toxic/radioactive/exotic (с эмиссией).
uniform int planet_kind = 0;
uniform vec3 color_deep : source_color = vec3(0.10, 0.12, 0.22);
uniform vec3 color_land : source_color = vec3(0.42, 0.46, 0.50);
uniform vec3 color_high : source_color = vec3(0.86, 0.90, 0.96);
uniform vec3 color_atmo : source_color = vec3(0.45, 0.65, 1.0);
uniform vec3 color_emissive : source_color = vec3(0.0);
uniform float emissive_strength : hint_range(0.0, 2.0) = 0.0;
uniform vec3 sun_direction = vec3(0.0, 0.0, 1.0);
uniform float cloud_cover : hint_range(0.0, 1.0) = 0.2;
uniform float sea_level : hint_range(0.0, 1.0) = 0.5;
uniform float detail : hint_range(0.0, 1.0) = 0.5;
uniform float atmo_strength : hint_range(0.0, 2.0) = 0.6;
uniform float anim_time = 0.0;
uniform float entry_heat : hint_range(0.0, 1.0) = 0.0;
uniform int octaves : hint_range(1, 5) = 3;
uniform float low_spec : hint_range(0.0, 1.0) = 0.0;
uniform vec3 fog_color : source_color = vec3(0.45, 0.6, 0.85);
uniform float fog_start = 1000000000.0;
uniform float fog_end = 2000000000.0;
// Состав атмосферы → диск планеты (выставляет AtmosphereShaderBinding из AtmosphereShaderLook).
// cloud_density = 1 и terminator_strength = 0 по умолчанию сохраняют прежний вид.
uniform vec3 cloud_color : source_color = vec3(0.88, 0.92, 0.98);
uniform float cloud_density : hint_range(0.0, 1.0) = 1.0;
uniform vec3 terminator_color : source_color = vec3(1.0, 0.55, 0.28);
uniform float terminator_strength : hint_range(0.0, 1.0) = 0.0;

varying vec3 v_dir;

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

float fbm(vec3 p, int oct)
{
    float value = 0.0;
    float amplitude = 0.5;
    float norm = 0.0;
    for (int i = 0; i < 5; i++)
    {
        if (i >= oct)
        {
            break;
        }

        value += noise3(p) * amplitude;
        norm += amplitude;
        p = p * 2.07 + vec3(13.1, 7.7, 4.9);
        amplitude *= 0.5;
    }

    return value / max(norm, 0.0001);
}

void vertex()
{
    v_dir = normalize(VERTEX);
}

void fragment()
{
    vec3 n = normalize(v_dir);
    vec3 off = vec3(fract(seed * 0.0173), fract(seed * 0.0411), fract(seed * 0.0777)) * 17.0;

    int main_oct = octaves;
    if (low_spec > 0.5)
    {
        main_oct = min(octaves, 2);
    }

    float f1 = fbm((n * 2.6) + off, main_oct);
    float f2 = fbm((n * 6.4) + off.zxy, max(1, main_oct - 1));
    float ridge = 1.0 - abs((2.0 * f2) - 1.0);

    vec3 surf = color_land;
    float water_mask = 0.0;
    float emissive_mask = 0.0;

    if (planet_kind == 3)
    {
        // Газовый гигант: полосы по широте с турбулентностью и штормом.
        float lat = (n.y * 7.5) + ((f1 - 0.5) * 4.2) + (sin((anim_time * 0.015) + (n.y * 4.0)) * 0.06);
        float bands = sin(lat) * 0.5 + 0.5;
        bands = smoothstep(0.18, 0.82, bands + ((f2 - 0.5) * 0.4));
        surf = mix(color_deep, color_land, bands);
        surf = mix(surf, color_high, smoothstep(0.52, 0.95, f2) * 0.55);
        float storm = smoothstep(0.76, 0.88, f1) * smoothstep(0.55, 0.22, abs(n.y - 0.22));
        surf = mix(surf, color_high * vec3(1.06, 0.84, 0.72), storm * 0.55);
    }
    else if (planet_kind == 1 || planet_kind == 2)
    {
        // Океанический / джунгли: континенты, океан, полярные шапки.
        float elev = (f1 * 0.78) + (f2 * 0.22);
        float land = smoothstep(sea_level - 0.025, sea_level + 0.025, elev);
        float depth = clamp((sea_level - elev) / max(sea_level, 0.04), 0.0, 1.0);
        vec3 shallow = mix(color_deep, color_atmo, 0.35);
        vec3 ocean = mix(shallow, color_deep * 0.42, depth);
        float h = clamp((elev - sea_level) / max(1.0 - sea_level, 0.05), 0.0, 1.0);
        vec3 land_col = mix(color_land, color_high, smoothstep(0.22, 0.85, h));
        land_col = mix(land_col, color_deep * 0.8, smoothstep(0.55, 0.82, ridge) * (1.0 - h) * 0.45);
        float ice = smoothstep(0.74, 0.9, abs(n.y)) * 0.85;
        land_col = mix(land_col, color_high, ice);
        surf = mix(ocean, land_col, land);
        water_mask = 1.0 - land;
    }
    else if (planet_kind == 4)
    {
        // Ледяной мир: тёмные разводья, льдины, снег и трещины.
        float elev = (f1 * 0.62) + (ridge * 0.42);
        float deep = smoothstep(0.46, 0.58, elev);
        float high = smoothstep(0.68, 0.90, elev);
        surf = mix(color_deep * 0.75, color_land, deep);
        surf = mix(surf, color_high, high);
        float crack = smoothstep(0.62, 0.88, ridge) * (1.0 - smoothstep(0.45, 0.72, f1));
        surf = mix(surf, color_deep * 0.45, crack * 0.75);
        float flats = smoothstep(0.52, 0.36, f1);
        surf = mix(surf, color_deep * 0.90, flats * (0.58 - (detail * 0.16)));
    }
    else if (planet_kind >= 5)
    {
        // Вулканические/токсичные/радиоактивные/экзотические: свечение прожилок.
        float elev = (f1 * 0.72) + (f2 * 0.28);
        surf = mix(color_deep, color_land, smoothstep(0.32, 0.62, elev));
        surf = mix(surf, color_high, smoothstep(0.62, 0.86, elev));
        surf = mix(surf, color_deep * 0.55, smoothstep(0.74, 0.9, f2) * 0.35);
        emissive_mask = smoothstep(0.6, 0.82, ridge) * smoothstep(0.32, 0.58, f1);
    }
    else
    {
        // Каменистые и пустынные миры.
        float elev = (f1 * 0.72) + (ridge * 0.28);
        surf = mix(color_deep, color_land, smoothstep(0.34, 0.58, elev));
        surf = mix(surf, color_high, smoothstep(0.58, 0.84, elev));
        float crater = smoothstep(0.7, 0.84, ridge) * (1.0 - smoothstep(0.45, 0.65, f1));
        surf = mix(surf, color_deep * 0.7, crater * 0.45);
        float ice = smoothstep(0.86, 0.96, abs(n.y)) * 0.5;
        surf = mix(surf, color_high, ice);
    }

    // Мелкая процедурная деталь: усиливается при приближении (detail 0..1).
    if (planet_kind != 3)
    {
        float micro = noise3((n * (16.0 + (detail * 26.0))) + off) - 0.5;
        surf *= 1.0 + (micro * (0.08 + (0.24 * detail)));
    }

    // Освещение направлением на звезду (мировое направление, задаёт C#).
    vec3 light_dir = normalize(sun_direction);
    float ndl = dot(n, light_dir);
    float day = smoothstep(-0.16, 0.24, ndl);
    float light = mix(0.12, 1.0, day);
    vec3 col = (surf * light) + (surf * color_atmo * (0.10 * (1.0 - day)));

    // Тёплая полоса терминатора: химия атмосферы задаёт цвет, сила 0 — прежний вид.
    float terminator_band = pow(clamp(1.0 - abs(ndl), 0.0, 1.0), 5.0) * smoothstep(-0.40, 0.05, ndl);
    col += terminator_color * (terminator_band * terminator_strength * 0.45);

    // Облака (кроме газовых гигантов): медленный дрейф по anim_time.
    if (planet_kind != 3 && cloud_cover > 0.01)
    {
        float rot = anim_time * 0.006;
        vec3 nc = vec3((n.x * cos(rot)) - (n.z * sin(rot)), n.y, (n.x * sin(rot)) + (n.z * cos(rot)));
        float cn = fbm((nc * 4.3) + off.yzx, max(1, main_oct - 1));
        float th = 0.74 - (cloud_cover * 0.36);
        float clouds = smoothstep(th, th + 0.14, cn);
        clouds = clamp(clouds * cloud_cover * 1.7, 0.0, 0.92);
        float cloud_light = mix(0.13, 1.0, day);
        col = mix(col, cloud_color * cloud_light, clouds * cloud_density);
    }

    vec3 vn = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
    vec3 vdir = normalize(VIEW);
    vec3 sun_view = normalize((VIEW_MATRIX * vec4(light_dir, 0.0)).xyz);

    // Блик воды.
    if (water_mask > 0.01)
    {
        float spec = pow(max(dot(reflect(-sun_view, vn), vdir), 0.0), 42.0);
        col += vec3(1.0, 0.95, 0.88) * spec * water_mask * day * 0.8;
    }

    // Френелевская кайма атмосферы на диске; при входе в атмосферу — горячая плазменная кромка.
    float mu = clamp(dot(vn, vdir), 0.0, 1.0);
    float rim = pow(1.0 - mu, 3.0) * atmo_strength * (0.16 + (0.84 * day));
    col += color_atmo * rim * 0.95;
    col += vec3(1.0, 0.44, 0.14) * pow(1.0 - mu, 2.4) * entry_heat * (0.35 + (0.65 * day)) * 1.1;

    // Эмиссия (лава/миазмы/радиация), сильнее на ночной стороне.
    col += color_emissive * emissive_strength * emissive_mask * (0.3 + (0.7 * (1.0 - day)));

    // Нагрев входа в атмосферу.
    col = mix(col, vec3(1.0, 0.46, 0.16) * 0.7, entry_heat * 0.12);

    // Дымка/туман у горизонта: по расстоянию в пространстве вида.
    float view_dist = length(VERTEX);
    float fog_f = smoothstep(fog_start, fog_end, view_dist);
    col = mix(col, fog_color, fog_f);

    ALBEDO = col;
}
