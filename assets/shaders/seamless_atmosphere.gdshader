shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, cull_back, shadows_disabled;

// Атмосферная оболочка бесшовной планеты: аналитический Френель + фазы Rayleigh/Mie
// (упрощённая модель в духе planet_atmosphere.gdshader) плюс нагрев входа в атмосферу.
// Оболочка — ребёнок сферы планеты (радиус 1.045R); при заходе камеры внутрь
// отсекается cull_back, и атмосферу продолжает рисовать небо (seamless_sky).

uniform vec3 atmosphere_color : source_color = vec3(0.35, 0.60, 1.0);
uniform vec3 sunset_color : source_color = vec3(1.0, 0.45, 0.18);
uniform vec3 heat_color : source_color = vec3(1.0, 0.42, 0.12);
uniform float intensity : hint_range(0.0, 3.0) = 0.8;
uniform float rim_power : hint_range(0.5, 8.0) = 2.8;
uniform vec3 sun_direction = vec3(0.0, 0.0, 1.0);
uniform float entry_heat : hint_range(0.0, 1.0) = 0.0;

void fragment()
{
    vec3 n = normalize(NORMAL);
    vec3 v = normalize(VIEW);
    vec3 sun_view = normalize((VIEW_MATRIX * vec4(sun_direction, 0.0)).xyz);

    float mu = clamp(dot(n, v), 0.0, 1.0);
    float rim = pow(1.0 - mu, rim_power);
    float sun_dot = dot(n, sun_view);
    float daylight = smoothstep(-0.22, 0.45, sun_dot);
    float terminator = 1.0 - abs(sun_dot);
    float sunset = pow(clamp(terminator, 0.0, 1.0), 6.0) * smoothstep(-0.35, 0.05, sun_dot);

    float phase_r = 0.75 * (1.0 + (mu * mu));
    float forward = clamp(dot(-v, sun_view), 0.0, 1.0);
    float phase_m = pow(forward, 8.0) * 1.6;

    vec3 color = mix(atmosphere_color, sunset_color, sunset);
    color = mix(color, heat_color, entry_heat * 0.85);
    float amount = rim * daylight * (phase_r + phase_m) * intensity;
    amount += rim * entry_heat * 1.6;
    amount = clamp(amount, 0.0, 1.0);

    ALBEDO = color * 1.15;
    ALPHA = amount;
}
