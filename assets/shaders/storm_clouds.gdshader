shader_type spatial;

#include "res://assets/shaders/lib/common.gdshaderinc"

render_mode unshaded, cull_disabled, depth_draw_never, blend_mix;

// ============================================================================
// Dark Space — штормовые облака поверхности (spatial, Compatibility/ANGLE).
//
// РЕФЕРЕНС (заказчик, Shadertoy-шейдер «storm clouds + lightning», GLSL):
//   - объёмные облака луч-маршем по AABB: Perlin/fBm-шум, плотность с множителем
//     densityMultiplier = 6.5, фазовая функция Хени-Гринштейна, закон Бера—Ламберта
//     (экстинкция + теневой проход к солнцу), дизеринг по blue-noise, ACES-тонмаппинг;
//   - молнии: три разряда sdCappedCylinder с fBm-смещением по y, редкие удары по
//     strikeFrequency = 0.1, вспышка/свечение внутри облака (getGlow), засветка сцены
//     и внутренняя частота internalFrequency;
//   - атмосферные цвета из sky/horizon, финальный ACES + гамма.
//   Константы референса: MAX_STEPS = 32, CLOUD_START = 20, CLOUD_HEIGHT = 20,
//   CLOUD_EXTENT = 20, STEPS_PRIMARY = 24, STEPS_LIGHT = 6, power = 6,
//   densityMultiplier = 6.5, boltColour = (0.3, 0.6, 1.0), strikeFrequency = 0.1.
//
// ЧТО ПЕРЕНЕСЕНО (идея и математика, не строки):
//   - луч-марш по AABB с шагом по бюджету steps (High — 12…32, LowSpec — 4…8);
//   - fBm-плотность с вертикальным профилем слоя (рваная нижняя кромка, плоский верх);
//   - теневой проход к солнцу (light_steps, на LowSpec выключен) и HG-фаза;
//   - дизеринг шага interleaved-gradient-noise + дизеринг альфы (полосы 8-бит);
//   - ACES-подобное плечо (storm_shoulder) на цвете облака: вспышка не срезается в белый,
//     полутени не выбеливаются (кадр Compatibility уже в экранном пространстве).
//
// ЧТО ИЗМЕНЕНО ПРИ ПОРТЕ:
//   - вместо полноэкранного шейдера — купол-сфера вокруг камеры (cull_disabled, без
//     записи глубины): луч на пиксель идёт от камеры в мир (INV_VIEW_MATRIX), поэтому
//     облака работают при любой камере поверхности и перекрываются рельефом;
//   - масштаб: метры сцены (box_center/box_half_size) вместо единичного AABB референса;
//     высота/плотность/цвет приходят из состава атмосферы (Core) через uniform'ы;
//   - сами разряды рисуются отдельной геометрией (storm_bolt.gdshader): в облаке остаются
//     свечение и засветка (lightning_glow/lightning_position), без марша по капсулам —
//     так дешевле на H700 и разряд читается силуэтом;
//   - дальняя стена тучи (far_wall) по цилиндру радиуса слоя закрывает разрыв между
//     нижней кромкой AABB и горизонтом, чтобы гроза доходила до линии горизонта;
//   - LowSpec: вместо 3D-марша — слоисто-спрайтовый режим (2D fBm на плоскости слоя),
//     без теневого прохода; 4–8 сэмплов вместо 12–32;
//   - ACES применяется к цвету облака (небо рисует surface_sky.gdshader), гамму делает движок.
//
// Производительность: не более 32 шагов марша × (1 + light_steps) сэмплов шума на пиксель,
// и только внутри силуэта купола; ниже горизонта и вне AABB пиксель выходит сразу.
// ============================================================================

uniform vec3 cloud_color : source_color = vec3(0.62, 0.66, 0.74);
uniform vec3 shadow_color : source_color = vec3(0.20, 0.23, 0.30);
uniform vec3 sun_color : source_color = vec3(1.0, 0.95, 0.86);
uniform vec3 flash_color : source_color = vec3(0.30, 0.60, 1.00);
uniform vec3 sky_horizon : source_color = vec3(0.62, 0.78, 0.92);
uniform vec3 sun_direction = vec3(0.35, 0.45, -0.82);

// Объём слоя в метрах сцены поверхности (центр по XZ — площадка).
uniform vec3 box_center = vec3(0.0, 620.0, 0.0);
uniform vec3 box_half_size = vec3(1400.0, 260.0, 1400.0);

uniform float density : hint_range(0.0, 1.0) = 0.62;
uniform float coverage : hint_range(0.0, 1.0) = 0.55;
uniform float density_multiplier : hint_range(1.0, 12.0) = 6.5;
// Экстинкция на метр при плотности 1 и множителе 1: подобрана так, чтобы слой 250–400 м
// был оптически плотным (τ ≈ 2…4), но не чёрным.
uniform float light_absorption : hint_range(0.0002, 0.02) = 0.0022;
uniform float steps : hint_range(2.0, 32.0) = 24.0;
uniform float light_steps : hint_range(0.0, 8.0) = 6.0;
uniform float octaves : hint_range(1.0, 4.0) = 4.0;
uniform float low_spec = 0.0;
uniform float time_seconds = 0.0;
uniform vec2 wind = vec2(8.0, 3.0);
uniform float lightning_glow : hint_range(0.0, 4.0) = 0.0;
uniform vec3 lightning_position = vec3(0.0, 600.0, -200.0);
uniform float storm_darkness : hint_range(0.0, 1.0) = 0.5;
uniform float seed = 0.0;
uniform float sun_energy : hint_range(0.0, 2.0) = 1.0;
uniform float aces_strength : hint_range(0.0, 1.0) = 1.0;
uniform float blue_noise_strength : hint_range(0.0, 2.0) = 1.0;

const int MAX_MARCH_STEPS = 32;
const int MAX_LIGHT_STEPS = 8;
const float DH = 0.0000045;

// Направление луча на пиксель: точка купола в мире минус позиция камеры.
varying vec3 world_position;

void vertex() {
    world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

// Interleaved gradient noise (Jimenez) — дёшево и без текстур, годится для ANGLE.
float ign(vec2 p) {
    return fract(52.9829189 * fract(dot(p, vec2(0.06711056, 0.00583715))));
}

// Замена деления на ноль для компонент луча, параллельных граням (без bvec-mix: ES 3.0/ANGLE).
vec3 safe_axis(vec3 d) {
    return vec3(
        abs(d.x) < 1e-5 ? (d.x < 0.0 ? -1e-5 : 1e-5) : d.x,
        abs(d.y) < 1e-5 ? (d.y < 0.0 ? -1e-5 : 1e-5) : d.y,
        abs(d.z) < 1e-5 ? (d.z < 0.0 ? -1e-5 : 1e-5) : d.z);
}

// Пересечение луча с AABB: возвращает (t_enter, t_exit), t_enter > t_exit — промах.
vec2 box_intersect(vec3 ro, vec3 rd, vec3 mn, vec3 mx) {
    vec3 inv = 1.0 / safe_axis(rd);
    vec3 ta = (mn - ro) * inv;
    vec3 tb = (mx - ro) * inv;
    vec3 tmin = min(ta, tb);
    vec3 tmax = max(ta, tb);
    return vec2(max(max(tmin.x, tmin.y), tmin.z), min(min(tmax.x, tmax.y), tmax.z));
}

// Дешёвый вариант fBm для теневого прохода: 2 октавы вместо 3–4 (цена луча к солнцу вдвое ниже).
float storm_fbm_light(vec3 p) {
    return (ds_noise3(p) * 0.62) + (ds_noise3((p * 2.07) + vec3(11.3, 4.7, 8.1)) * 0.38);
}

// fBm с бюджетом октав (LowSpec — 2, High — 3…4): референс использует 4+ октав Perlin.
float storm_fbm(vec3 p) {
    float value = ds_noise3(p) * 0.56;
    value += ds_noise3((p * 2.07) + vec3(11.3, 4.7, 8.1)) * 0.28;
    if (octaves > 2.5) {
        value += ds_noise3((p * 4.13) + vec3(3.1, 9.2, 1.7)) * 0.11;
    }
    if (octaves > 3.5) {
        value += ds_noise3(p * 8.9) * 0.05;
    }
    return value;
}

// Плотность штормового облака в точке p; height01 — доля высоты слоя (0 низ, 1 верх).
float cloud_density_core(vec3 p, float height01, bool cheap) {
    if (height01 <= 0.0 || height01 >= 1.0) {
        return 0.0;
    }
    // Нижняя кромка рваная (конвекция), верх плоский (наковальня), как в референсе.
    float vertical = smoothstep(0.0, 0.20, height01) * (1.0 - smoothstep(0.70, 1.0, height01));
    if (vertical <= 0.001) {
        return 0.0;
    }
    vec3 drift = vec3(wind.x, 0.0, wind.y) * time_seconds;
    vec3 offset = vec3(fract(seed * 0.37), fract(seed * 0.13), fract(seed * 0.71)) * 40.0;
    vec3 q = (p + drift + offset) * 0.0034;
    float n = cheap ? storm_fbm_light(q) : storm_fbm(q);
    // Больше покрытия — ниже порог: редкие окна или сплошная стена.
    float threshold = mix(0.60, 0.32, clamp(coverage, 0.0, 1.0));
    float shape = smoothstep(threshold, threshold + 0.28, n);
    return clamp(shape * vertical * density, 0.0, 1.0);
}

float cloud_density(vec3 p, float height01) {
    return cloud_density_core(p, height01, false);
}

// Фазовая функция Хени-Гринштейна (g > 0 — вперёд, к солнцу).
float hg_phase(float cos_theta, float g) {
    float g2 = g * g;
    float denom = max(1.0 + g2 - (2.0 * g * cos_theta), 0.0001);
    return (1.0 - g2) / (4.0 * DS_PI * pow(denom, 1.5));
}

// Солнечный свет в точке: теневой проход по слою (Бер—Ламберт) + HG-фаза.
float cloud_light(vec3 p, vec3 rd, vec3 sun_dir, float sigma) {
    if (light_steps < 0.5) {
        // LowSpec: вертикальная аппроксимация, без дополнительных сэмплов шума.
        float up = clamp((p.y - (box_center.y - box_half_size.y)) / (2.0 * box_half_size.y), 0.0, 1.0);
        return clamp((0.42 + 0.58 * (1.0 - up)) * sun_energy, 0.0, 1.4);
    }
    float step_len = (2.0 * box_half_size.y) / max(light_steps, 1.0);
    vec3 pos = p;
    float tau = 0.0;
    for (int i = 0; i < MAX_LIGHT_STEPS; i++) {
        if (float(i) >= light_steps) {
            break;
        }
        pos += sun_dir * step_len;
        float h = (pos.y - (box_center.y - box_half_size.y)) / (2.0 * box_half_size.y);
        if (h <= 0.0 || h >= 1.0) {
            break;
        }
        tau += cloud_density_core(pos, h, true) * sigma * step_len;
    }
    float phase = hg_phase(dot(rd, sun_dir), 0.55) * 3.2;
    return clamp(exp(-tau) * phase * sun_energy, 0.0, 1.6);
}

// Мягкое плечо тонмаппинга (ACES-подобное): середины не выбеливаются, вспышка не срезается
// в белый. Полный ds_aces здесь не используется: Compatibility-кадр уже в экранном пространстве
// без гамма-шага, и ACES заметно осветлял бы полутени облаков (PS1-стиль этого не любит).
vec3 storm_shoulder(vec3 c) {
    vec3 knee = vec3(0.55);
    vec3 over = max(c - knee, vec3(0.0));
    return min(c, knee) + (over / (1.0 + (over * 1.6)));
}

// Вспышка внутри облака: свечение вокруг канала разряда (аналог getGlow референса).
float flash_glow(vec3 p) {
    vec3 d = p - lightning_position;
    float dist = length(d);
    return lightning_glow * (0.05 + 0.70 * exp(-dist * dist / (2.0 * 160.0 * 160.0)));
}

// LowSpec: слоисто-спрайтовый режим — 2D fBm на плоскости слоя вместо 3D-марша.
vec4 low_spec_layer(vec3 ro, vec3 rd) {
    float plane_y = box_center.y;
    if (rd.y < 0.02) {
        return vec4(0.0);
    }
    float t = (plane_y - ro.y) / rd.y;
    if (t <= 0.0 || t > 8000.0) {
        return vec4(0.0);
    }
    vec3 p = ro + rd * t;
    float edge = min(box_half_size.x - abs(p.x), box_half_size.z - abs(p.z));
    if (edge <= 0.0) {
        return vec4(0.0);
    }
    float edge_fade = smoothstep(0.0, 320.0, edge);
    vec2 uv = (p.xz * 0.0032) + ((wind * time_seconds) * 0.0032);
    float n = ds_fbm2(uv + vec2(fract(seed * 0.31), fract(seed * 0.57)) * 24.0);
    float threshold = mix(0.62, 0.34, clamp(coverage, 0.0, 1.0));
    float shape = smoothstep(threshold, threshold + 0.28, n) * (0.45 + (0.55 * density));
    float alpha = clamp(shape * edge_fade, 0.0, 1.0) * 0.92;
    float phase = hg_phase(max(dot(rd, normalize(sun_direction)), 0.0), 0.55) * 3.2;
    vec3 lit = mix(shadow_color, cloud_color * sun_color, clamp(phase * sun_energy, 0.0, 1.0));
    lit *= 1.0 - (0.35 * storm_darkness);
    lit += flash_color * flash_glow(p + vec3(0.0, box_half_size.y, 0.0));
    return vec4(lit, alpha);
}

// Дальняя стена тучи по цилиндру радиуса слоя: закрывает разрыв между нижней кромкой AABB
// и горизонтом (дешёвый 2D fBm, 4 сэмпла). Всегда позади основного объёма.
vec4 far_wall(vec3 ro, vec3 rd) {
    float horizon = length(rd.xz);
    if (rd.y < 0.004 || horizon < 0.0001) {
        return vec4(0.0);
    }
    float radius = max(box_half_size.x, 1.0);
    float t = radius / horizon;
    float y = ro.y + (rd.y * t);
    float top = box_center.y + box_half_size.y;
    if (y > top || y < 0.0) {
        return vec4(0.0);
    }
    // Стена доходит почти до земли: вдали основание тучи сливается с горизонтом.
    float h = clamp(y / max(top, 1.0), 0.0, 1.0);
    float az = atan(rd.x, -rd.z);
    vec2 uv = vec2((az * 2.6) + (time_seconds * wind.x * 0.004), (h * 3.4) + (seed * 0.43));
    float n = ds_fbm2((uv * 1.6) + vec2(fract(seed * 0.23), fract(seed * 0.61)) * 31.0);
    float threshold = mix(0.58, 0.30, clamp(coverage, 0.0, 1.0));
    float shape = smoothstep(threshold, threshold + 0.26, n);
    float vertical = smoothstep(6.0, 80.0, y) * (1.0 - smoothstep(top * 0.80, top, y));
    float alpha = clamp(shape * vertical * (0.55 + (0.45 * density)), 0.0, 1.0) * 0.95;
    float phase = hg_phase(max(dot(rd, normalize(sun_direction)), 0.0), 0.55) * 3.2;
    vec3 lit = mix(shadow_color, cloud_color * sun_color, clamp(phase * sun_energy * 0.75, 0.0, 1.0));
    lit *= 1.0 - (0.45 * storm_darkness);
    // Ближе к горизонту стена темнее (толще слой по лучу зрения).
    lit *= mix(0.72, 1.0, smoothstep(0.0, 0.30, h));
    vec3 wall_point = box_center + vec3(sin(az) * radius, ((y - box_center.y)), -cos(az) * radius);
    lit += flash_color * flash_glow(wall_point);
    return vec4(lit, alpha);
}

void fragment() {
    vec3 ro = INV_VIEW_MATRIX[3].xyz;
    vec3 rd = normalize(world_position - ro);
    vec3 mn = box_center - box_half_size;
    vec3 mx = box_center + box_half_size;
    float dither = ign(FRAGCOORD.xy + vec2(seed * 97.0, seed * 53.0));
    vec3 out_color = vec3(0.0);
    float out_alpha = 0.0;

    // Без ранних return: Godot не разрешает return в fragment(), только ветвление.
    if (low_spec > 0.5) {
        // LowSpec: слоисто-спрайтовый режим (2D fBm на плоскости слоя), без 3D-марша.
        vec4 layer = low_spec_layer(ro, rd);
        if (layer.a >= 0.004) {
            out_color = storm_shoulder(layer.rgb);
            out_alpha = clamp(layer.a + ((dither - 0.5) * DH * 60.0 * blue_noise_strength), 0.0, 1.0);
        }
    } else {
        vec2 interval = box_intersect(ro, rd, mn, mx);
        float t0 = max(interval.x, 0.0);
        float t1 = interval.y;
        float span = t1 - t0;
        if (t1 > t0 && span >= 4.0) {
            float march_steps = max(steps, 1.0);
            float step_len = span / march_steps;
            float sigma = light_absorption * density_multiplier;
            vec3 sun_dir = normalize(sun_direction);
            vec3 scattered = vec3(0.0);
            float transmittance = 1.0;
            float t = t0 + (step_len * dither);

            for (int i = 0; i < MAX_MARCH_STEPS; i++) {
                if (float(i) >= march_steps || transmittance < 0.03) {
                    break;
                }
                vec3 p = ro + rd * t;
                float h = (p.y - mn.y) / (2.0 * box_half_size.y);
                float d = cloud_density(p, h);
                if (d > 0.002) {
                    float sunlit = cloud_light(p, rd, sun_dir, sigma);
                    float height_mix = clamp(h, 0.0, 1.0);
                    vec3 ambient = mix(shadow_color, sky_horizon * 0.85, 0.25 + (0.50 * height_mix));
                    vec3 c = mix(ambient, cloud_color * sun_color, clamp(sunlit, 0.0, 1.0));
                    c *= 1.0 - (0.40 * storm_darkness);
                    c += flash_color * flash_glow(p);
                    float dtau = d * sigma * step_len;
                    float absorb = 1.0 - exp(-dtau);
                    scattered += c * (absorb * transmittance);
                    transmittance *= exp(-dtau);
                }
                t += step_len;
            }

            float alpha = clamp(1.0 - transmittance, 0.0, 1.0);
            if (alpha >= 0.004) {
                // Края слоя растворяются в небе, чтобы силуэт AABB не читался как стена.
                vec3 entry_point = ro + rd * t0;
                float edge = min(box_half_size.x - abs(entry_point.x), box_half_size.z - abs(entry_point.z));
                float edge_fade = smoothstep(0.0, 300.0, edge);
                vec3 color = scattered / alpha;
                color = mix(color, storm_shoulder(color * 1.15), clamp(aces_strength, 0.0, 1.0));
                out_color = color;
                out_alpha = clamp(alpha * edge_fade + ((dither - 0.5) * DH * 90.0 * blue_noise_strength), 0.0, 1.0);
            }
        }
    }

    // Основной объём поверх дальней стены тучи (стена позади).
    vec4 wall = far_wall(ro, rd);
    float behind = wall.a * (1.0 - out_alpha);
    float final_alpha = out_alpha + behind;
    vec3 final_color = vec3(0.0);
    if (final_alpha > 0.0001) {
        final_color = ((out_color * out_alpha) + (wall.rgb * behind)) / final_alpha;
    }

    ALBEDO = final_color;
    ALPHA = clamp(final_alpha, 0.0, 1.0);
}
