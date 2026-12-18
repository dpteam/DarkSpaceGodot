using System;

namespace DarkSpace.Core.Station;

/// <summary>
/// Элемент 3D-хаба станции, для которого нужен материал-пресет в духе Serious Engine.
/// </summary>
/// <remarks>
/// Перечисление — единственный словарь «элемент → пресет»: и рендер хаба, и тесты берут
/// рецепт из <see cref="HubMaterialThemeMap"/>, поэтому таблица не может разъехаться между
/// кодом и проверками.
/// </remarks>
public enum HubSurfaceKind
{
    /// <summary>Корпус, переборки, потолок: обычный лит без слоёв.</summary>
    Bulkhead,

    /// <summary>Стены и панели отсеков: два слоя (MultiLayer) с разным тайлингом.</summary>
    WallPanel,

    /// <summary>Пол: плитка с процедурной детализацией (Detail).</summary>
    FloorTile,

    /// <summary>Контент CRT-экрана: full-bright, яркость 1:1 (см. примечание в <see cref="HubMaterialThemeMap"/>).</summary>
    CrtScreen,

    /// <summary>Свечение CRT: индикатор записи, ореолы, блики — аддитивный слой (Add).</summary>
    CrtGlow,

    /// <summary>Неон, вывески, LED: unshaded-цвет на полной яркости (Color full bright).</summary>
    NeonSign,

    /// <summary>Голограммы и билборд-глоу: аддитивный слой (Add) без записи глубины.</summary>
    Hologram,

    /// <summary>Окно/стекло: полупрозрачный слой (Translucent).</summary>
    WindowGlass,

    /// <summary>Невидимый якорь: меш не рисуется (Invisible).</summary>
    InvisibleAnchor,
}

/// <summary>Serious-подобный пресет материала, которым рисуется элемент хаба.</summary>
public enum HubSurfacePreset
{
    /// <summary>Opaque, освещённый (аналог BASE).</summary>
    Base,

    /// <summary>Аддитивный слой без записи глубины (аналог ADD).</summary>
    Add,

    /// <summary>Unshaded-цвет на полной яркости (аналог COLOR full bright).</summary>
    Color,

    /// <summary>Alpha-блендинг без записи глубины (аналог TRANSLUCENT).</summary>
    Translucent,

    /// <summary>Основная текстура + детализирующая (аналог DETAIL).</summary>
    Detail,

    /// <summary>Два слоя с тайлингом и смешиванием (аналог MULTILAYER).</summary>
    MultiLayer,

    /// <summary>Не рисуется вовсе (аналог INVISIBLE).</summary>
    Invisible,
}

/// <summary>
/// Готовый рецепт материала: чем и с какими флагами рисовать элемент хаба.
/// </summary>
/// <remarks>
/// Запись чистая и сравниваемая по значению, поэтому тесты проверяют флаги напрямую
/// (<c>Add</c> не пишет глубину, <c>Invisible</c> не рисуется, LowSpec не тянет отражения),
/// не поднимая движок.
/// </remarks>
/// <param name="Kind">Элемент хаба, для которого собран рецепт.</param>
/// <param name="Preset">Пресет Serious-стиля.</param>
/// <param name="ShaderName">Имя шейдера в <c>res://assets/shaders/materials/</c> (без расширения).</param>
/// <param name="FullBright">Не считать свет (ALBEDO/EMISSION = текстура × цвет).</param>
/// <param name="DoubleSided">Рисовать обе стороны (в шейдере — <c>double_sided</c>).</param>
/// <param name="AdditiveBlend">Аддитивное смешивание (SRC_ALPHA, ONE).</param>
/// <param name="AlphaBlend">Обычный alpha-блендинг (SRC_ALPHA, INV_SRC_ALPHA).</param>
/// <param name="WritesDepth">Пишет ли материал в буфер глубины.</param>
/// <param name="UsesDetailLayer">Есть ли второй слой с UV-тайлингом.</param>
/// <param name="UsesReflection">Тянет ли материал фейковый слой отражения.</param>
/// <param name="UsesBaseTexture">Нужна ли основная текстура (процедурная или из вьюпорта).</param>
/// <param name="Overbright">Множитель переяркости (1…2).</param>
/// <param name="BaseTiling">Тайлинг UV основного слоя.</param>
/// <param name="DetailTiling">Тайлинг UV второго слоя.</param>
/// <param name="DetailLayerStrength">
/// Доля второго слоя MultiLayer (0…1): сколько цвета слоя подмешивается к базе.
/// </param>
public readonly record struct HubSurfaceRecipe(
    HubSurfaceKind Kind,
    HubSurfacePreset Preset,
    string ShaderName,
    bool FullBright,
    bool DoubleSided,
    bool AdditiveBlend,
    bool AlphaBlend,
    bool WritesDepth,
    bool UsesDetailLayer,
    bool UsesReflection,
    bool UsesBaseTexture,
    float Overbright,
    float BaseTiling,
    float DetailTiling,
    float DetailLayerStrength)
{
    /// <summary>Рисуется ли элемент вообще (<see cref="HubSurfacePreset.Invisible"/> — нет).</summary>
    public bool IsDrawn => Preset != HubSurfacePreset.Invisible;

    /// <summary>Сколько выборок текстуры на слой делает материал (для бюджета LowSpec).</summary>
    public int TextureSampleCount => UsesBaseTexture ? (UsesDetailLayer ? 2 : 1) : 0;

    /// <summary>Имя шейдера вместе с расширением — как файл в <c>assets/shaders/materials</c>.</summary>
    public string ShaderFileName => ShaderName + ".gdshader";
}

/// <summary>
/// Чистая карта «элемент 3D-хаба → пресет материала» (Serious Engine-семантика).
/// </summary>
/// <remarks>
/// <para>
/// Таблица живёт в ядре, чтобы её можно было проверять unit-тестами без Godot:
/// <c>HubMaterialTheme</c> в <c>src/Gameplay/Station</c> только применяет рецепт к
/// <c>MeshInstance3D</c> (шейдер из общей фабрики <c>MaterialPresets</c>, а если шейдера нет —
/// <c>StandardMaterial3D</c>-эквивалент с теми же флагами).
/// </para>
/// <para>
/// Важная деталь по CRT: контент экрана — <see cref="HubSurfacePreset.Base"/> с
/// <c>FullBright</c> (текстура вьюпорта уходит в EMISSION 1:1), а
/// <see cref="HubSurfacePreset.Add"/> отдан слою свечения (<see cref="HubSurfaceKind.CrtGlow"/>).
/// Пресет <see cref="HubSurfacePreset.Color"/> текстуру не выбирает вообще, поэтому на экране он
/// дал бы белый прямоугольник вместо табло. Аддитивный слой на сам экран дал бы засветку чёрного:
/// за квадом на 1–2 см стоит подсвеченный корпус, и аддитивный блендинг прибавил бы к «чёрному»
/// его цвет — палитра и контраст CRT поехали бы. Add на ореоле/индикаторе даёт ровно то свечение,
/// ради которого он и нужен.
/// </para>
/// <para>
/// LowSpec: хаб и так собирается на Compatibility/ANGLE, поэтому фейковых отражений и блик-слоёв
/// здесь нет ни в одном профиле, а второй слой MultiLayer в LowSpec гаснет
/// (<see cref="NoLayerStrength"/>) — материал остаётся базовым, без второй текстуры и без новых
/// draw call'ов (число мешей и материалов не меняется).
/// </para>
/// </remarks>
public static class HubMaterialThemeMap
{
    /// <summary>Минимальный множитель переяркости (обычная яркость).</summary>
    public const float MinOverbright = 1.0f;

    /// <summary>Максимальный множитель переяркости (PS1 overbright).</summary>
    public const float MaxOverbright = 2.0f;

    /// <summary>Второй слой выключен: остаётся только базовый (плоские пресеты, LowSpec).</summary>
    public const float NoLayerStrength = 0.0f;

    /// <summary>
    /// Доля второго слоя стен: заметное зерно поверх базы, но палитра стены сохраняется
    /// (слой крашен тем же тинтом, поэтому белым он стать не может).
    /// </summary>
    public const float WallLayerStrength = 0.55f;

    /// <summary>Тайлинг основного слоя у стен и панелей (два повтора на грань бокса).</summary>
    public const float WallBaseTiling = 2.0f;

    /// <summary>Тайлинг второго слоя у стен и панелей (мелкое зерно поверх крупного).</summary>
    public const float WallDetailTiling = 6.0f;

    /// <summary>Тайлинг плитки пола: одно зерно на метр (UV пола заданы в метрах).</summary>
    public const float FloorTiling = 1.0f;

    /// <summary>Рецепт для элемента хаба с учётом профиля производительности.</summary>
    /// <param name="kind">Элемент 3D-хаба.</param>
    /// <param name="lowSpec">
    /// Щадящий профиль (<c>PlatformProfile.LowSpec</c>): убирает второй слой там, где он не обязателен.
    /// </param>
    /// <returns>Полный рецепт материала; для неизвестного элемента — <see cref="HubSurfaceKind.Bulkhead"/>.</returns>
    public static HubSurfaceRecipe For(HubSurfaceKind kind, bool lowSpec)
    {
        return kind switch
        {
            HubSurfaceKind.Bulkhead => new HubSurfaceRecipe(
                HubSurfaceKind.Bulkhead, HubSurfacePreset.Base, "base",
                FullBright: false, DoubleSided: false, AdditiveBlend: false, AlphaBlend: false,
                WritesDepth: true, UsesDetailLayer: false, UsesReflection: false, UsesBaseTexture: false,
                Overbright: MinOverbright, BaseTiling: 1.0f, DetailTiling: 1.0f,
                DetailLayerStrength: NoLayerStrength),

            HubSurfaceKind.WallPanel => new HubSurfaceRecipe(
                HubSurfaceKind.WallPanel, HubSurfacePreset.MultiLayer, "multilayer",
                FullBright: false, DoubleSided: false, AdditiveBlend: false, AlphaBlend: false,
                WritesDepth: true, UsesDetailLayer: !lowSpec, UsesReflection: false, UsesBaseTexture: true,
                Overbright: MinOverbright, BaseTiling: WallBaseTiling, DetailTiling: WallDetailTiling,
                DetailLayerStrength: lowSpec ? NoLayerStrength : WallLayerStrength),

            HubSurfaceKind.FloorTile => new HubSurfaceRecipe(
                HubSurfaceKind.FloorTile, HubSurfacePreset.Detail, "detail",
                FullBright: false, DoubleSided: false, AdditiveBlend: false, AlphaBlend: false,
                WritesDepth: true, UsesDetailLayer: false, UsesReflection: false, UsesBaseTexture: true,
                Overbright: MinOverbright, BaseTiling: FloorTiling, DetailTiling: FloorTiling,
                DetailLayerStrength: NoLayerStrength),

            // Контент CRT: текстура вьюпорта на полной яркости (Preset Color её вообще не выбирает
            // и дал бы белый прямоугольник вместо табло), свечение — отдельный Add-слой.
            HubSurfaceKind.CrtScreen => new HubSurfaceRecipe(
                HubSurfaceKind.CrtScreen, HubSurfacePreset.Base, "base",
                FullBright: true, DoubleSided: false, AdditiveBlend: false, AlphaBlend: false,
                WritesDepth: true, UsesDetailLayer: false, UsesReflection: false, UsesBaseTexture: true,
                Overbright: MinOverbright, BaseTiling: 1.0f, DetailTiling: 1.0f,
                DetailLayerStrength: NoLayerStrength),

            HubSurfaceKind.CrtGlow => new HubSurfaceRecipe(
                HubSurfaceKind.CrtGlow, HubSurfacePreset.Add, "add",
                FullBright: true, DoubleSided: true, AdditiveBlend: true, AlphaBlend: false,
                WritesDepth: false, UsesDetailLayer: false, UsesReflection: false, UsesBaseTexture: false,
                Overbright: MinOverbright, BaseTiling: 1.0f, DetailTiling: 1.0f,
                DetailLayerStrength: NoLayerStrength),

            HubSurfaceKind.NeonSign => new HubSurfaceRecipe(
                HubSurfaceKind.NeonSign, HubSurfacePreset.Color, "color",
                FullBright: true, DoubleSided: false, AdditiveBlend: false, AlphaBlend: false,
                WritesDepth: true, UsesDetailLayer: false, UsesReflection: false, UsesBaseTexture: false,
                Overbright: MinOverbright, BaseTiling: 1.0f, DetailTiling: 1.0f,
                DetailLayerStrength: NoLayerStrength),

            HubSurfaceKind.Hologram => new HubSurfaceRecipe(
                HubSurfaceKind.Hologram, HubSurfacePreset.Add, "add",
                FullBright: true, DoubleSided: true, AdditiveBlend: true, AlphaBlend: false,
                WritesDepth: false, UsesDetailLayer: false, UsesReflection: false, UsesBaseTexture: true,
                Overbright: MinOverbright, BaseTiling: 1.0f, DetailTiling: 1.0f,
                DetailLayerStrength: NoLayerStrength),

            HubSurfaceKind.WindowGlass => new HubSurfaceRecipe(
                HubSurfaceKind.WindowGlass, HubSurfacePreset.Translucent, "translucent",
                FullBright: true, DoubleSided: true, AdditiveBlend: false, AlphaBlend: true,
                WritesDepth: false, UsesDetailLayer: false, UsesReflection: false, UsesBaseTexture: false,
                Overbright: MinOverbright, BaseTiling: 1.0f, DetailTiling: 1.0f,
                DetailLayerStrength: NoLayerStrength),

            HubSurfaceKind.InvisibleAnchor => new HubSurfaceRecipe(
                HubSurfaceKind.InvisibleAnchor, HubSurfacePreset.Invisible, "invisible",
                FullBright: false, DoubleSided: true, AdditiveBlend: false, AlphaBlend: false,
                WritesDepth: false, UsesDetailLayer: false, UsesReflection: false, UsesBaseTexture: false,
                Overbright: MinOverbright, BaseTiling: 1.0f, DetailTiling: 1.0f,
                DetailLayerStrength: NoLayerStrength),

            _ => For(HubSurfaceKind.Bulkhead, lowSpec),
        };
    }

    /// <summary>
    /// Зажимает множитель переяркости в <see cref="MinOverbright"/>…<see cref="MaxOverbright"/>.
    /// </summary>
    /// <param name="factor">Желаемый множитель (NaN/∞ — обычная яркость).</param>
    /// <returns>Множитель, безопасный для шейдера и встроенного материала.</returns>
    public static float ClampOverbright(float factor)
        => float.IsFinite(factor) ? Math.Clamp(factor, MinOverbright, MaxOverbright) : MinOverbright;

    /// <summary>Доля второго слоя MultiLayer для рецепта (0 — слоя нет или он выключен LowSpec).</summary>
    /// <param name="recipe">Рецепт материала элемента хаба.</param>
    /// <returns>Вес слоя в диапазоне 0…1.</returns>
    public static float LayerStrength(HubSurfaceRecipe recipe)
        => recipe.UsesDetailLayer ? Math.Clamp(recipe.DetailLayerStrength, 0.0f, 1.0f) : NoLayerStrength;

    /// <summary>Все элементы хаба, для которых объявлен рецепт (для полноты таблицы в тестах).</summary>
    /// <returns>Массив значений <see cref="HubSurfaceKind"/> в порядке объявления.</returns>
    public static HubSurfaceKind[] AllKinds() => Enum.GetValues<HubSurfaceKind>();
}