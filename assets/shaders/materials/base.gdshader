shader_type spatial;
render_mode cull_back, depth_draw_opaque, diffuse_lambert, specular_disabled;

// Dark Space — семейство Base (Serious Engine BASE_*): непрозрачный одиночный слой.
//
// Один слой diffuse-текстуры (Color = текстурой, тинт через base_color), PS1-совместимый
// ламберт без спекуляра и без затенения по пикселю «как в модных движках». Alpha-scissor
// нужен листве, сеткам, решёткам и прочим «дырявым» плоскостям: обрезка идёт в opaque-проходе,
// поэтому сортировка прозрачности не требуется, глубина пишется как обычно.
//
// Туман Environment (fog) встроенный: render_mode fog_disabled НЕ ставится, дымка дистанции
// работает как везде в игре. Overbright — множитель PS1-переяркости (1…2), full_bright
// выключает расчёт света и уводит цвет в EMISSION.
//
// Значения uniform-ов выставляет MaterialPresets.Base(...) (src/UI/Rendering/MaterialPresets.Base.cs).
// Никаких SCREEN_TEXTURE/DEPTH_TEXTURE/cubemap и циклов: одна выборка текстуры на пиксель,
// чтобы материал держал 640×480 + LowSpec/H700.

// Альбедо слоя. Текстуры процедурные (генерируются в рантайме по сиду), не ассеты.
// filter_nearest — пиксельный PS1-вид; не назначенная текстура читается как белая.
uniform sampler2D base_texture : source_color, hint_default_white, repeat_enable, filter_nearest;

// Тинт слоя: цвет материала Serious Engine.
uniform vec4 base_color : source_color = vec4(1.0, 1.0, 1.0, 1.0);

// Множитель переяркости: 1 — обычный, 2 — «выжженный» PS1-вид.
uniform float overbright : hint_range(1.0, 2.0) = 1.0;

// Полная яркость: свет не считается, цвет уходит в EMISSION.
uniform bool full_bright = false;

// Порог alpha-отсечения для листвы/сеток (0 — листва непрозрачная, 1 — всё отсекается).
uniform float alpha_scissor : hint_range(0.0, 1.0) = 0.5;

// Ambient-пол читаемости (0 — выключен): доля тинта, уходящая в EMISSION. Ночная сторона
// корпуса/станции не проваливается в чёрный силуэт, диффуз от звезды при этом не меняется.
uniform float ambient_fill : hint_range(0.0, 0.35) = 0.0;

void fragment() {
    vec4 tint = texture(base_texture, UV) * base_color;

    // Alpha-scissor: либо пиксель есть целиком, либо его нет. Без этого листва
    // превращается в полупрозрачные прямоугольники и лезет в сортировку прозрачности.
    if (tint.a < alpha_scissor) {
        discard;
    }

    if (full_bright) {
        // Full bright: вклад света нулевой, цвет — самосветящийся (лампы, экраны, знаки).
        ALBEDO = vec3(0.0);
        EMISSION = tint.rgb * overbright;
    } else {
        ALBEDO = tint.rgb * overbright;
        EMISSION = clamp(base_color.rgb * ambient_fill, vec3(0.0), vec3(1.0));
    }

    ROUGHNESS = 0.95;
    SPECULAR = 0.0;
}