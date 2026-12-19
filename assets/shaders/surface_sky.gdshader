shader_type sky;

// Dark Space — процедурное небо поверхности планеты (sky, Compatibility/ANGLE, без текстур).
// Градиент зенит/горизонт/земля, солнце с диском и ореолом, звёзды (днём/в разрежённой атмосфере),
// процедурные облака/дымка. Палитра и sun_direction задаются по типу планеты из SurfaceWorldView.

uniform vec3 sky_top : source_color = vec3(0.14, 0.34, 0.68);
uniform vec3 sky_horizon : source_color = vec3(0.62, 0.78, 0.92);
uniform vec3 ground_color : source_color = vec3(0.20, 0.22, 0.24);
uniform vec3 sun_color : source_color = vec3(1.0, 0.93, 0.78);
uniform vec3 sun_direction = vec3(0.45, 0.55, -0.70);
uniform float star_density = 0.15;
uniform float cloud_amount = 0.45;
uniform float seed = 0.0;
uniform float low_spec = 0.0;

// Доля «космоса» в небе [0, 1]: 0 — обычное небо планеты, 1 — вакуум (тёмный зенит, звёзды).
// Приходит из LandingTransitionFrame.SkySpaceBlend01, поэтому небо переходит из космоса в
// атмосферу непрерывно (и обратно), без мгновенной подмены окружения на стыке слоёв посадки.
uniform float space_blend = 0.0;

// Состав атмосферы → небо (выставляет AtmosphereShaderBinding из AtmosphereShaderLook).
// Нулевые силы/нейтральный cloud_density сохраняют прежнее поведение неба (совместимость).
uniform vec3 haze_color : source_color = vec3(0.88, 0.92, 1.0);
uniform float haze_strength = 0.0;
uniform vec3 terminator_color : source_color = vec3(1.0, 0.55, 0.28);
uniform float terminator_strength = 0.0;
uniform vec3 cloud_tint : source_color = vec3(0.95, 0.97, 1.0);
uniform float cloud_density = 1.0;
uniform vec3 precip_tint : source_color = vec3(0.72, 0.84, 0.98);
uniform float precip_strength = 0.0;
// 0 — нет, 1 — кислотный дождь, 2 — вода, 3 — метан, 4 — снег, 5 — пепел.
uniform float precip_kind = 0.0;

float hash31(vec3 p) {
    p = fract(p * vec3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

float noise3(vec3 p) {
    vec3 i = floor(p);
    vec3 f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    float n000 = hash31(i);
    float n100 = hash31(i + vec3(1.0, 0.0, 0.0));
    float n010 = hash31(i + vec3(0.0, 1.0, 0.0));
    float n110 = hash31(i + vec3(1.0, 1.0, 0.0));
    float n001 = hash31(i + vec3(0.0, 0.0, 1.0));
    float n101 = hash31(i + vec3(1.0, 0.0, 1.0));
    float n011 = hash31(i + vec3(0.0, 1.0, 1.0));
    float n111 = hash31(i + vec3(1.0, 1.0, 1.0));
    float nx00 = mix(n000, n100, f.x);
    float nx10 = mix(n010, n110, f.x);
    float nx01 = mix(n001, n101, f.x);
    float nx11 = mix(n011, n111, f.x);
    return mix(mix(nx00, nx10, f.y), mix(nx01, nx11, f.y), f.z);
}

float fbm3(vec3 p) {
    float value = noise3(p) * 0.56;
    value += noise3((p * 2.07) + vec3(11.3, 4.7, 8.1)) * 0.29;
    if (low_spec < 0.5) {
        value += noise3((p * 4.13) + vec3(3.1, 9.2, 1.7)) * 0.15;
    }
    return value;
}

void sky() {
    vec3 d = normalize(EYEDIR);
    float up = d.y;

    vec3 col = mix(sky_horizon.rgb, sky_top.rgb, smoothstep(0.0, 0.55, up));
    if (up < 0.0) {
        col = mix(sky_horizon.rgb, ground_color.rgb, smoothstep(0.0, -0.28, up));
    }

    // Космос: зенит уходит в вакуум, у горизонта остаётся дымка/оптика атмосферы (там виден
    // планетарный диск). Звёзды ниже выводятся по яркости самого неба, поэтому в вакууме проступают.
    float space = clamp(space_blend, 0.0, 1.0);
    if (space > 0.001) {
        float zenith = smoothstep(-0.08, 0.55, up);
        vec3 void_color = mix(vec3(0.006, 0.009, 0.018), vec3(0.003, 0.005, 0.012), clamp(up, 0.0, 1.0));
        col = mix(col, void_color, space * mix(0.55, 0.94, zenith));
    }

    vec3 sd = normalize(sun_direction);
    float sun_dot = max(dot(d, sd), 0.0);

    // Терминатор: у низкого солнца горизонт теплеет (Венера/Марс/Титан сохраняют свой оттенок).
    // Сила 0 (по умолчанию) — прежнее небо без тёплой полосы.
    float low_sun = 1.0 - smoothstep(0.03, 0.38, sd.y);
    float horizon_weight = pow(1.0 - clamp(up, 0.0, 1.0), 3.0);
    float warm = clamp(low_sun * horizon_weight * terminator_strength * (1.0 - space), 0.0, 0.60);
    col = mix(col, terminator_color.rgb, warm);

    // Дымка состава (пепел/пыль/кислота/метан) садится на горизонт, не заливая зенит.
    float haze_mix = clamp(haze_strength * horizon_weight * 0.6, 0.0, 0.55);
    col = mix(col, haze_color.rgb, haze_mix);

    float sun_disc = smoothstep(0.9992, 0.9998, sun_dot);
    col += sun_color.rgb * sun_disc * 3.2;
    col += sun_color.rgb * pow(sun_dot, 16.0) * 0.32;
    col += sun_color.rgb * pow(sun_dot, 3.0) * 0.08;

    // Звёзды: редкая решётка, гаснут у горизонта и на светлом дневном небе. В вакууме (space_blend → 1)
    // решётка плотнее — иначе на «космическом» конце перехода небо было бы пустым, а не звёздным.
    float star_amount = clamp(star_density * (1.0 + (5.0 * space)), 0.0, 1.0);
    if (up > 0.03 && star_amount > 0.001) {
        vec3 sp = (d * 150.0) + vec3(seed * 17.0, seed * 5.0, seed * 29.0);
        vec3 cell = floor(sp);
        float rnd = hash31(cell);
        float threshold = 1.0 - (star_amount * 0.05);
        if (rnd > threshold) {
            vec3 c = fract(sp) - 0.5;
            float s = smoothstep(0.42, 0.06, length(c));
            float horizon_fade = smoothstep(0.03, 0.35, up);
            float day_fade = 1.0 - smoothstep(0.25, 0.75, dot(col, vec3(0.299, 0.587, 0.114)));
            col += vec3(0.82, 0.90, 1.0) * s * horizon_fade * day_fade * 1.15;
        }
    }

    // Облака/дымка: плоская проекция направления, медленный fbm.
    if (cloud_amount > 0.01 && up > 0.015) {
        vec2 cp = (d.xz / (up + 0.24)) * 1.55 + vec2(seed * 0.71, seed * 0.43);
        float n = fbm3(vec3(cp.x, cp.y, seed * 0.13));
        float cloud = smoothstep(0.50, 0.80, n) * cloud_amount * smoothstep(0.0, 0.22, up) * (1.0 - (0.92 * space));
        // Химия облаков: водные белые, кислотные жёлто-белые, метановые кремовые, пепельные тёмные.
        vec3 cloud_col = mix(mix(sky_horizon.rgb, vec3(0.95, 0.97, 1.0), 0.6), cloud_tint.rgb, 0.65);
        cloud_col += sun_color.rgb * pow(sun_dot, 4.0) * 0.22;
        col = mix(col, cloud_col, clamp(cloud * cloud_density, 0.0, 0.85));
    }

    // Осадки: редкие вертикальные штрихи в проекции неба, цвет — из состава (кислота/метан/пепел).
    // low_spec режет плотность штрихов, но не убирает их совсем.
    if (precip_strength > 0.01 && up > 0.02) {
        float fall = (precip_kind > 3.5) ? 0.35 : 1.0;
        vec2 pp = (d.xz / (up + 0.30)) * 9.0;
        pp.y += TIME * fall * 1.6;
        vec2 cell = floor(pp);
        float streak = smoothstep(0.78, 0.98, hash31(vec3(cell, (seed * 7.0) + precip_kind)));
        float fade = smoothstep(0.0, 0.25, up) * (1.0 - (0.92 * space));
        float density = mix(1.0, 0.55, low_spec);
        col = mix(col, precip_tint.rgb, clamp(streak * precip_strength * fade * density, 0.0, 0.55));
    }

    COLOR = clamp(col, vec3(0.0), vec3(4.0));
}
