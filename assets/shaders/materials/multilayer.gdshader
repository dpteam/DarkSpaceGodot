shader_type spatial;

// MultiLayer-пресет в духе Serious Engine (BASE_MULTILAYER): два слоя с независимым тайлингом UV,
// второй слой накладывается на первый по своей альфе (alpha-mix).
//
// Отличие от detail: там деталь только умножает цвет (DST_COLOR * SRC_COLOR), а здесь слой реально
// заменяет базу пропорционально весу слоя. Вес = альфа текстуры слоя × альфа detail_color: у
// процедурного зерна альфа всегда 1, поэтому сила слоя задаётся из материала (detail_color.a).
// Без этого множителя непрозрачный второй слой заменял базу целиком, и крашеные стены хаба
// становились бело-серыми, теряя палитру.
//
// LowSpec: две выборки текстуры на весь материал, без SCREEN_TEXTURE/DEPTH_TEXTURE, cubemap и циклов.
// Шейдер статичный: анимаций нет, time_seconds не используется.
//
// Двусторонний режим без второго варианта шейдера: cull_disabled + отбраковка изнанки при double_sided == false.
//
// uniform'ы совпадают с контрактом DarkSpace.UI.Rendering.MaterialPresets (см. MaterialPresets.cs).

render_mode cull_disabled, depth_prepass_alpha;

// Базовый слой.
uniform sampler2D base_texture : source_color, hint_default_white, repeat_enable, filter_nearest;

// Второй слой (деталь/декаль); белый по умолчанию, чтобы материал оставался валидным без текстуры.
uniform sampler2D detail_texture : source_color, hint_default_white, repeat_enable, filter_nearest;

// Тинт базового слоя.
uniform vec4 base_color : source_color = vec4(1.0);

// Тинт второго слоя; альфа — доля слоя (0 — слой выключен, 1 — полная замена базы).
uniform vec4 detail_color : source_color = vec4(1.0);

// Тайлинг UV базы: 0.01…64 — тот же диапазон, что клампит MaterialPresets.ClampTiling.
uniform float base_tiling : hint_range(0.01, 64.0) = 1.0;

// Тайлинг UV второго слоя: 0.01…64.
uniform float detail_tiling : hint_range(0.01, 64.0) = 1.0;

// Рисовать обе стороны (аналог BASE_DOUBLE_SIDED).
uniform bool double_sided = false;

// Полная яркость: без расчёта света, только эмиссия (аналог BASE_FULL_BRIGHT).
uniform bool full_bright = false;

// PS1 overbright: множитель 1…2, применяется к итоговому цвету.
uniform float overbright : hint_range(1.0, 2.0) = 1.0;

// Ambient-пол читаемости (0 — выключен): доля тинта, уходящая в EMISSION. Тор/кольцо станции
// остаётся читаемым с ночной стороны, диффуз от звезды не меняется.
uniform float ambient_fill : hint_range(0.0, 0.35) = 0.0;

// Порог alpha-scissor для базы: прозрачные пиксели отбрасываются, глубина пишется как у непрозрачных.
const float ALPHA_SCISSOR_CUTOFF = 0.5;

void fragment()
{
    // Двусторонний режим без двух вариантов материала.
    if (!FRONT_FACING && !double_sided) {
        discard;
    }

    // Нормаль задней грани движок разворачивает сам (cull_disabled): второй раз не крутим,
    // иначе изнанка тора получает инвертированную нормаль и светится «в себя» (чёрное кольцо).

    // У каждого слоя свой тайлинг: UV масштабируется отдельно, чтобы слой жил в своей частоте.
    vec4 base_sample = texture(base_texture, UV * base_tiling);
    vec4 layer_sample = texture(detail_texture, UV * detail_tiling);

    vec3 base_rgb = base_sample.rgb * base_color.rgb;
    vec3 layer_rgb = layer_sample.rgb * detail_color.rgb;

    // Вес слоя: альфа текстуры × альфа тинта (0 — база как есть, 1 — полная замена).
    float layer_weight = clamp(layer_sample.a * detail_color.a, 0.0, 1.0);

    // Alpha-mix: второй слой проявляется пропорционально своему весу.
    vec3 tinted = mix(base_rgb, layer_rgb, layer_weight) * overbright;

    // Alpha-scissor базы: слой не меняет силуэт, он только перекрашивает непрозрачные пиксели.
    ALPHA = base_sample.a * base_color.a;
    ALPHA_SCISSOR_THRESHOLD = ALPHA_SCISSOR_CUTOFF;

    if (full_bright) {
        ALBEDO = vec3(0.0);
        EMISSION = tinted;
    } else {
        ALBEDO = tinted;
        EMISSION = clamp(base_color.rgb * ambient_fill, vec3(0.0), vec3(1.0));
    }

    // PS1: собственный блик движка выключен (отражение — фейковый слой семьи Reflection).
    ROUGHNESS = 0.95;
    SPECULAR = 0.0;
}