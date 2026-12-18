shader_type spatial;
render_mode cull_disabled, depth_draw_opaque, diffuse_lambert, specular_disabled;

// Dark Space — Base с двусторонней отрисовкой (Serious Engine BASE_DOUBLE_SIDED).
//
// Тот же непрозрачный одиночный слой, что и base.gdshader, но грань не отсекается:
// плоскости-«бумага» (листва, паруса, панели, сетки, флаги) видны с обеих сторон.
// Двух вариантов шейдера в рантайме не нужно: cull_disabled всегда, а флаг double_sided
// решает, рисовать ли обратную сторону (false — изнутри/сзади пиксель отбрасывается).
// Нормаль задней грани разворачивает сам движок (cull_disabled), поэтому мануально её
// переворачивать нельзя: двойной разворот отдаёт изнанке свет «в себя» и она чернеет.
//
// Туман Environment (fog) встроенный: render_mode fog_disabled НЕ ставится.
// Значения uniform-ов выставляет MaterialPresets.BaseDoubleSided(...).

uniform sampler2D base_texture : source_color, hint_default_white, repeat_enable, filter_nearest;
uniform vec4 base_color : source_color = vec4(1.0, 1.0, 1.0, 1.0);
uniform float overbright : hint_range(1.0, 2.0) = 1.0;
uniform bool full_bright = false;
uniform float alpha_scissor : hint_range(0.0, 1.0) = 0.5;

// Рисовать обе стороны. На cull_disabled-шейдере это единственный «переключатель сторон».
uniform bool double_sided = true;

void fragment() {
    // Обратную сторону можно выключить без смены материала.
    if (!FRONT_FACING && !double_sided) {
        discard;
    }

    vec4 tint = texture(base_texture, UV) * base_color;

    if (tint.a < alpha_scissor) {
        discard;
    }

    // Нормаль задней грани движок разворачивает сам (cull_disabled): второй раз не крутим.

    if (full_bright) {
        ALBEDO = vec3(0.0);
        EMISSION = tint.rgb * overbright;
    } else {
        ALBEDO = tint.rgb * overbright;
    }

    ROUGHNESS = 0.95;
    SPECULAR = 0.0;
}