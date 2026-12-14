shader_type sky;

// Процедурное звёздное небо для 3D-интро станции (StationIntroView).
// Никаких текстур: градиент, дизеринг-туманности и мерцающие звёзды считаются из направления луча.
// Используется как фон WorldEnvironment в обеих сценах интро (вид из окна зала и старт корабля).

uniform float seed = 0.0;
uniform vec3 sky_top : source_color = vec3(0.012, 0.016, 0.045);
uniform vec3 sky_bottom : source_color = vec3(0.040, 0.070, 0.170);
uniform vec3 nebula_a : source_color = vec3(0.42, 0.24, 0.78);
uniform vec3 nebula_b : source_color = vec3(0.14, 0.38, 0.92);
uniform vec3 nebula_c : source_color = vec3(0.85, 0.30, 0.75);
uniform float star_density = 0.55;
uniform float nebula_strength = 1.0;

float hash13(vec3 p) {
    p = fract(p * vec3(0.1031, 0.1030, 0.0973));
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

float noise3(vec3 p) {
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
    return mix(mix(nx00, nx10, f.y), mix(nx01, nx11, f.y), f.z);
}

float fbm3(vec3 p) {
    float sum = noise3(p) * 0.55;
    sum += noise3((p * 2.07) + vec3(11.3, 4.7, 8.1)) * 0.30;
    sum += noise3((p * 4.13) + vec3(3.1, 9.2, 1.7)) * 0.15;
    return sum;
}

void sky() {
    vec3 d = normalize(EYEDIR);

    // Вертикальный градиент: тёмный верх, чуть более синий низ.
    float h = clamp((d.y * 0.5) + 0.5, 0.0, 1.0);
    vec3 col = mix(sky_bottom, sky_top, smoothstep(0.05, 0.85, h));

    // Туманности: три слоя доменного шума, сдвинутые сидом.
    vec3 q = vec3((d.x * 1.0) + (seed * 0.37), (d.y * 1.25) + (seed * 0.11), (d.z * 1.0) - (seed * 0.23));
    float n1 = fbm3((q * 2.3) + vec3(1.7, -0.4, 2.3));
    float n2 = fbm3((q * 3.6) + vec3(-4.1, 2.2, 0.7));
    float cloud_a = smoothstep(0.50, 0.78, n1);
    col = mix(col, (nebula_a * 0.70) + (col * 0.45), cloud_a * 0.55 * nebula_strength);
    float cloud_b = smoothstep(0.54, 0.82, n2) * smoothstep(0.10, 0.60, 0.55 - (d.x * 0.6));
    col += nebula_b * cloud_b * 0.42 * nebula_strength;
    col += nebula_c * smoothstep(0.60, 0.86, (n1 * 0.6) + (n2 * 0.55)) * 0.34 * nebula_strength;

    // Звёзды: решётка по направлению, в каждой ячейке максимум одна звезда.
    vec3 sp = (d * 150.0) + vec3(seed * 17.0, seed * 5.0, seed * 29.0);
    vec3 cell = floor(sp);
    float rnd = hash13(cell);
    float threshold = 0.9955 - (star_density * 0.008);
    if (rnd > threshold) {
        vec3 c = fract(sp) - 0.5;
        float dist = length(c);
        float big = step(0.9966, rnd);
        float radius = mix(0.46, 0.34, big);
        float twinkle = 0.62 + (0.38 * sin((TIME * (1.2 + (rnd * 26.0))) + (rnd * 91.0)));
        float s = (1.0 - smoothstep(0.05, radius, dist)) * twinkle;
        vec3 sc = mix(vec3(0.72, 0.86, 1.0), vec3(1.0, 0.85, 0.62), fract(rnd * 17.3));
        sc = mix(sc, vec3(0.55, 0.92, 1.0), step(0.998, rnd));
        col += sc * s * mix(1.15, 2.1, big);
    }

    COLOR = col;
}
