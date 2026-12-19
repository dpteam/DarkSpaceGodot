shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_back, shadows_disabled;

// Атмосферный ореол планеты: упрощённое однократное рассеяние (Rayleigh + Mie).
//
// Алгоритмическая основа вдохновлена моделью атмосферного рассеяния SpaceEngine
// (`atmo_common.glh`, `ag_inscatter1.glsl`) — фазы Rayleigh/Mie, зависимость от
// зенитного угла и терминатора. Здесь используется аналитическая аппроксимация
// без предвычисленных LUT, поэтому она дешёвая и работает в Compatibility-рендере.
// Реализация оригинальная, не дословный порт.

uniform vec3 atmosphere_color : source_color = vec3(0.35, 0.60, 1.0);
uniform vec3 sunset_color : source_color = vec3(1.0, 0.45, 0.18);
uniform float intensity : hint_range(0.0, 3.0) = 0.75;
uniform float rim_power : hint_range(0.5, 8.0) = 2.6;
uniform float density : hint_range(0.0, 3.0) = 1.0;
uniform vec3 sun_direction = vec3(0.0, 0.0, 1.0);
uniform vec3 light_tint : source_color = vec3(1.0, 1.0, 1.0);   // оттенок звезды (RenderLightPlan)
uniform float light_energy : hint_range(0.0, 4.0) = 1.0;         // относительная энергия звезды
// Состав атмосферы → ореол (AtmosphereShaderBinding): сила закатной полосы и плотная дымка.
// sunset_strength = 1 и haze_strength = 0 сохраняют прежнее поведение.
uniform float sunset_strength : hint_range(0.0, 2.0) = 1.0;
uniform vec3 haze_color : source_color = vec3(0.88, 0.92, 1.0);
uniform float haze_strength : hint_range(0.0, 1.0) = 0.0;

void fragment()
{
    vec3 n = normalize(NORMAL);
    vec3 v = normalize(VIEW);
    vec3 sun_view = normalize((VIEW_MATRIX * vec4(sun_direction, 0.0)).xyz);

    float mu = clamp(dot(n, v), 0.0, 1.0);

    // Френель по кромке диска: чем более скользящий угол, тем толще слой газа.
    float rim = pow(1.0 - mu, rim_power);

    // Освещённость: мягкий терминатор вместо резкой границы дня и ночи.
    float sun_dot = dot(n, sun_view);
    float daylight = smoothstep(-0.22, 0.45, sun_dot);

    // Закатное усиление: у терминатора путь луча длиннее, красный рассеивается сильнее.
    float terminator = 1.0 - abs(sun_dot);
    float sunset = pow(clamp(terminator, 0.0, 1.0), 6.0) * smoothstep(-0.35, 0.05, sun_dot) * sunset_strength;

    // Фаза Rayleigh (симметричная) и Mie (сильный forward-scatter у края к звезде).
    float phase_r = 0.75 * (1.0 + mu * mu);
    float forward = clamp(dot(-v, sun_view), 0.0, 1.0);
    float phase_m = pow(forward, 8.0) * 1.6;

    vec3 color = mix(atmosphere_color, sunset_color, clamp(sunset, 0.0, 1.0)) * light_tint;
    color = mix(color, haze_color, clamp(haze_strength * (0.30 + (0.70 * daylight)), 0.0, 0.85));
    float amount = (rim * daylight * (phase_r + phase_m)) * intensity * density * max(light_energy, 0.0);

    ALBEDO = color;
    ALPHA = clamp(amount, 0.0, 1.0);
}
