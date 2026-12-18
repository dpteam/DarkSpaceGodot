shader_type spatial;

// Detail-пресет в духе Serious Engine (BASE_DETAIL): базовый слой + мелкая деталь поверх него.
//
// Семантика Serious Engine: детальная текстура рисуется вторым проходом в режиме DST_COLOR * SRC_COLOR.
// Там деталь — карта со средней яркостью ~0.5, и удвоение в бленде возвращает её к 1.0. Здесь деталь
// процедурная и центрирована около 1.0 (зерно 0.93…1.0), поэтому скрытого ×2 нет: любая переяркость
// идёт только через uniform overbright (1…2). Иначе деталь удваивала бы альбедо и пол «выгорал».
//
// LowSpec: ровно две выборки текстуры, без SCREEN_TEXTURE/DEPTH_TEXTURE, без cubemap и циклов.
// Анимации не нужны; игровое время (time_seconds) тут не используется — шейдер статичный.
//
// Двусторонний режим без второго варианта шейдера: render_mode cull_disabled + отбраковка изнанки,
// когда double_sided == false. Так один материал обслуживает и односторонние, и двусторонние панели.
//
// uniform'ы совпадают с контрактом DarkSpace.UI.Rendering.MaterialPresets (см. MaterialPresets.cs).

render_mode cull_disabled, depth_prepass_alpha;

// Основная текстура (альбедо) — PS1-стиль: ближайшая фильтрация и повтор UV; без текстуры — белая.
uniform sampler2D base_texture : source_color, hint_default_white, repeat_enable, filter_nearest;

// Детальная текстура: белый по умолчанию, чтобы без назначенной текстуры материал оставался валидным.
uniform sampler2D detail_texture : source_color, hint_default_white, repeat_enable, filter_nearest;

// Тинт базового слоя.
uniform vec4 base_color : source_color = vec4(1.0);

// Тинт детали (обычно нейтральный: деталь только усиливает рельеф).
uniform vec4 detail_color : source_color = vec4(1.0);

// Тайлинг UV детали: 0.01…64 — тот же диапазон, что клампит MaterialPresets.ClampTiling.
uniform float detail_tiling : hint_range(0.01, 64.0) = 1.0;

// Рисовать обе стороны (аналог BASE_DOUBLE_SIDED).
uniform bool double_sided = false;

// Полная яркость: без расчёта света, только эмиссия (аналог BASE_FULL_BRIGHT).
uniform bool full_bright = false;

// Вершинный цвет как альбедо (плитка пола хаба: палитра плитки живёт в COLOR меша).
uniform bool use_vertex_color = false;

// PS1 overbright: множитель 1…2, применяется к итоговому цвету.
uniform float overbright : hint_range(1.0, 2.0) = 1.0;

// Ambient-пол читаемости (0 — выключен): доля тинта, уходящая в EMISSION. Ночная сторона
// панелей/корпуса не проваливается в чёрный силуэт, диффуз от звезды не меняется.
uniform float ambient_fill : hint_range(0.0, 0.35) = 0.0;

// Порог alpha-scissor для базы: пиксели прозрачнее отбрасываются, глубина пишется как у непрозрачных.
const float ALPHA_SCISSOR_CUTOFF = 0.5;

void fragment()
{
    // Двусторонний режим без двух вариантов материала.
    if (!FRONT_FACING && !double_sided) {
        discard;
    }

    // Нормаль задней грани движок разворачивает сам (cull_disabled): второй раз не крутим,
    // иначе изнанка получает инвертированную нормаль и светится «в себя» (чёрная панель).

    vec4 base_sample = texture(base_texture, UV);

    // Аналог DST_COLOR * SRC_COLOR: деталь модулирует базу со средним 1.0 (без скрытого удвоения).
    vec3 detail_rgb = texture(detail_texture, UV * detail_tiling).rgb * detail_color.rgb;

    vec3 tinted = base_sample.rgb * base_color.rgb * detail_rgb * overbright;

    // Плитка пола красится вершинными цветами: без этого пол теряет палитру и становится белым.
    if (use_vertex_color) {
        tinted *= COLOR.rgb;
    }

    // Alpha-scissor базы: деталь альфу не меняет, она только модулирует цвет.
    ALPHA = base_sample.a * base_color.a;
    ALPHA_SCISSOR_THRESHOLD = ALPHA_SCISSOR_CUTOFF;

    if (full_bright) {
        ALBEDO = vec3(0.0);
        EMISSION = tinted;
    } else {
        ALBEDO = tinted;
        EMISSION = clamp(base_color.rgb * ambient_fill, vec3(0.0), vec3(1.0));
    }

    // PS1: собственный блик движка выключен — блик/отражение делает соответствующая семья,
    // и настоящий specular не отбирает энергию у диффуза.
    ROUGHNESS = 0.95;
    SPECULAR = 0.0;
}