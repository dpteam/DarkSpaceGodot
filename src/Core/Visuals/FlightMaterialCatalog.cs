using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Visuals;

/// <summary>
/// Семейство пресетов в духе Seriously Engine: базовый слой, детальный слой, два слоя,
/// вершинное смещение лавы, аддитивное свечение, полупрозрачный и «невидимый» материал.
/// </summary>
public enum FlightMaterialPreset
{
    /// <summary>Непрозрачный базовый слой (корпус, панель): альбедо + необязательный блик.</summary>
    Base = 0,

    /// <summary>Базовый слой с второй текстурой детали (модуляция DST_COLOR · SRC_COLOR).</summary>
    Detail = 1,

    /// <summary>Два слоя с независимым тайлингом и alpha-смешиванием (кольца, обшивка).</summary>
    MultiLayer = 2,

    /// <summary>Лава/вулкан: вершинное смещение синусом и «горячая» эмиссия.</summary>
    LavaDisplace = 3,

    /// <summary>Аддитивное свечение (SRC_ALPHA, ONE) без записи глубины.</summary>
    Add = 4,

    /// <summary>Полупрозрачный слой (SRC_ALPHA, INV_SRC_ALPHA) без записи глубины.</summary>
    Translucent = 5,

    /// <summary>Не рисуется: служебные маркеры/прокси, у которых есть только трансформ.</summary>
    Invisible = 6,
}

/// <summary>
/// Дополнительные фейковые слои поверх основного пресета (Serious SPECULAR/REFLECTION):
/// рисуются в том же проходе, без cubemap и экранных текстур.
/// </summary>
[Flags]
public enum FlightMaterialLayer
{
    /// <summary>Дополнительных слоёв нет.</summary>
    None = 0,

    /// <summary>Блик: маска блика × цвет, гасится френелем (в шейдере, не физика).</summary>
    Specular = 1,

    /// <summary>Отражение: дешёвая «глянцевая» маска вместо настоящего cubemap.</summary>
    Reflection = 2,
}

/// <summary>
/// Поверхность полёта/космоса, для которой подбирается пресет материала.
/// </summary>
public enum FlightSurfaceKind
{
    /// <summary>Корпус корабля (Base + Specular).</summary>
    ShipHull = 0,

    /// <summary>Панели/тор/док станции (Detail).</summary>
    StationPanel = 1,

    /// <summary>Внутренние панели корабля (Detail).</summary>
    InteriorPanel = 2,

    /// <summary>Экраны/пульты интерьера (Add: светятся без света).</summary>
    InteriorScreen = 3,

    /// <summary>Астероид/проходящая скала (Detail).</summary>
    Asteroid = 4,

    /// <summary>Кольцо станции или планетарное кольцо (MultiLayer + Reflection).</summary>
    Ring = 5,

    /// <summary>Лавовое озеро/вулканическая поверхность (LavaDisplace).</summary>
    Lava = 6,

    /// <summary>Врата/стыковочная арка (Add).</summary>
    Gate = 7,

    /// <summary>Портал/переход (Translucent).</summary>
    Portal = 8,

    /// <summary>Простое свечение: маяки, угольки, витрины (Add).</summary>
    Glow = 9,

    /// <summary>Служебный маркер без отрисовки (Invisible).</summary>
    Marker = 10,
}

/// <summary>
/// План материала поверхности полёта: пресет, фейковые слои, флаги Serious-семантики и
/// параметры юниформов. Чистые данные без движковых типов — проверяются unit-тестами без движка.
/// </summary>
public sealed record FlightMaterialPlan
{
    /// <summary>Для какой поверхности построен план.</summary>
    public required FlightSurfaceKind Surface { get; init; }

    /// <summary>Основной пресет (какой шейдер брать из <c>assets/shaders/materials/</c>).</summary>
    public required FlightMaterialPreset Preset { get; init; }

    /// <summary>Фейковые слои поверх основного пресета.</summary>
    public FlightMaterialLayer Layers { get; init; } = FlightMaterialLayer.None;

    /// <summary>Щадящий режим: блик/отражение выключены, смещение вершин нулевое.</summary>
    public bool LowSpec { get; init; }

    /// <summary>Рисовать обе стороны (runtime-флаг шейдера, без второго варианта материала).</summary>
    public bool DoubleSided { get; init; }

    /// <summary>Полная яркость: <c>ALBEDO = 0</c>, цвет уходит в <c>EMISSION</c>.</summary>
    public bool FullBright { get; init; }

    /// <summary>Множитель переяркости текстуры (1 — обычный вид, 2 — PS1 overbright).</summary>
    public float Overbright { get; init; } = 1.0f;

    /// <summary>Тайлинг UV основного слоя.</summary>
    public float BaseTiling { get; init; } = 1.0f;

    /// <summary>Тайлинг UV слоя детали/отражения.</summary>
    public float DetailTiling { get; init; } = 1.0f;

    /// <summary>Амплитуда вершинного смещения (LavaDisplace, 0…<see cref="FlightMaterialCatalog.MaxAmplitude"/>).</summary>
    public float Amplitude { get; init; }

    /// <summary>
    /// Ambient-пол читаемости: доля тинта, уходящая в <c>EMISSION</c>
    /// (0…<see cref="FlightMaterialCatalog.MaxAmbientFill"/>, 0 — пол выключен).
    /// </summary>
    public float AmbientFill { get; init; }

    /// <summary>Плотность волн вершинного смещения.</summary>
    public float Ripples { get; init; }

    /// <summary>Скорость волн вершинного смещения (умножается на <c>time_seconds</c>).</summary>
    public float Frequency { get; init; }

    /// <summary>Рекомендуемое число подразбиений плоскости под вершинное смещение.</summary>
    public int VertexSubdivisions { get; init; } = 1;

    /// <summary>Есть ли фейковый блик.</summary>
    public bool SpecularEnabled => (Layers & FlightMaterialLayer.Specular) != 0;

    /// <summary>Есть ли фейковое отражение.</summary>
    public bool ReflectionEnabled => (Layers & FlightMaterialLayer.Reflection) != 0;

    /// <summary>Смещаются ли вершины (лава и не LowSpec).</summary>
    public bool DisplacementEnabled => Preset == FlightMaterialPreset.LavaDisplace && Amplitude > 0.0f;

    /// <summary>Аддитивный материал (SRC_ALPHA, ONE, без записи глубины).</summary>
    public bool Additive => Preset == FlightMaterialPreset.Add;

    /// <summary>Полупрозрачный материал (SRC_ALPHA, INV_SRC_ALPHA, без записи глубины).</summary>
    public bool Translucent => Preset == FlightMaterialPreset.Translucent;

    /// <summary>Материал не рисуется (служебный маркер).</summary>
    public bool Hidden => Preset == FlightMaterialPreset.Invisible;

    /// <summary>Пишет ли материал глубину (аддитивный/полупрозрачный/невидимый — нет).</summary>
    public bool WritesDepth => Preset is FlightMaterialPreset.Base
        or FlightMaterialPreset.Detail
        or FlightMaterialPreset.MultiLayer
        or FlightMaterialPreset.LavaDisplace;

    /// <summary>Имя файла шейдера без пути и расширения (внутри <c>assets/shaders/materials/</c>).</summary>
    public string ShaderName => FlightMaterialCatalog.ShaderName(Preset);

    /// <summary>Стабильная строка плана для журнала и регрессий.</summary>
    /// <returns>Однострочное описание плана в инвариантной культуре.</returns>
    public string Describe() => string.Format(
        CultureInfo.InvariantCulture,
        "{0}:{1}{2} LowSpec={3} ds={4} fb={5} ob={6:0.##} fill={7:0.##} base={8:0.##} detail={9:0.##} amp={10:0.##} sub={11}",
        Surface,
        Preset,
        Layers == FlightMaterialLayer.None ? string.Empty : "/" + Layers,
        LowSpec,
        DoubleSided,
        FullBright,
        Overbright,
        AmbientFill,
        BaseTiling,
        DetailTiling,
        Amplitude,
        VertexSubdivisions);
}

/// <summary>
/// Правила пресетов материалов для полёта/космоса: какая поверхность какой Serious-пресет
/// получает и что с ней делает LowSpec.
/// </summary>
/// <remarks>
/// <para>
/// <b>Зачем отдельный каталог.</b> Задача «корпус = Base+Specular, астероид = Detail,
/// лава = LavaDisplace, свечение = Add» — это правило, а не рендер. Правило живёт в ядре и
/// проверяется unit-тестами (AGENT.md §3), а слой представления (<c>FlightMaterialTheme</c>) только
/// собирает материал по плану и раскладывает юниформы.
/// </para>
/// <para>
/// <b>Детерминизм.</b> Плановые значения — константы и флаг LowSpec, без сидов и времени,
/// поэтому одинаковый вход всегда даёт одинаковый план.
/// </para>
/// <para>
/// <b>Бесшовный мир (AGENT.md §3.2).</b> Правило не зависит от «сцены»: и станция, и корабль
/// в космосе, и его интерьер, и лава на поверхности — это одни и те же поверхности одного мира,
/// к которым применяется один и тот же каталог. Никаких отдельных загрузочных вариантов.
/// </para>
/// </remarks>
public static class FlightMaterialCatalog
{
    /// <summary>Предел амплитуды вершинного смещения: больше — геометрия «взрывается».</summary>
    public const float MaxAmplitude = 0.75f;

    /// <summary>Нижняя граница переяркости (обычный вид).</summary>
    public const float MinOverbright = 1.0f;

    /// <summary>Верхняя граница переяркости (PS1 overbright).</summary>
    public const float MaxOverbright = 2.0f;

    /// <summary>Амплитуда лавовой ряби на обычных устройствах.</summary>
    public const float LavaAmplitude = 0.55f;

    /// <summary>Плотность лавовых волн.</summary>
    public const float LavaRipples = 2.4f;

    /// <summary>Скорость лавовых волн, Гц-подобная доля от <c>time_seconds</c>.</summary>
    public const float LavaFrequency = 0.55f;

    /// <summary>Подразбиения плоскости лавы, чтобы вершинное смещение было видно.</summary>
    public const int LavaSubdivisions = 24;

    /// <summary>Подразбиения без смещения (LowSpec): одна плоскость, ноль лишних вершин.</summary>
    public const int FlatSubdivisions = 1;

    /// <summary>Нижняя граница ambient-пола материала (0 — пол выключен).</summary>
    public const float MinAmbientFill = 0.0f;

    /// <summary>
    /// Верхняя граница ambient-пола: выше поверхность начинает светиться как экран и перестаёт
    /// отличаться от <c>Add</c>-эмиссии.
    /// </summary>
    public const float MaxAmbientFill = 0.35f;

    /// <summary>
    /// Пол читаемости корпуса корабля: 14 % тинта уходит в EMISSION. Без него ночная сторона
    /// (звезда за станцией) проваливается в чёрный силуэт: deep-space ambient слишком тёмен.
    /// </summary>
    public const float HullAmbientFill = 0.14f;

    /// <summary>Пол читаемости панелей/дока станции: тинт темнее корпуса, поэтому доля выше.</summary>
    public const float PanelAmbientFill = 0.24f;

    /// <summary>Пол читаемости внутренних панелей корабля (интерьер освещён слабее полётной сцены).</summary>
    public const float InteriorAmbientFill = 0.22f;

    /// <summary>Пол читаемости астероида: камень должен читаться силуэтом на фоне туманности.</summary>
    public const float AsteroidAmbientFill = 0.20f;

    /// <summary>Пол читаемости кольца станции/планеты (MultiLayer): тор темнее панелей.</summary>
    public const float RingAmbientFill = 0.22f;

    private const float HullBaseTiling = 1.0f;
    private const float HullDetailTiling = 1.5f;
    private const float PanelDetailTiling = 2.0f;
    private const float InteriorDetailTiling = 1.5f;
    private const float AsteroidDetailTiling = 2.5f;
    private const float RingBaseTiling = 6.0f;
    private const float RingDetailTiling = 2.0f;
    private const float GlowOverbright = 1.2f;
    private const float ScreenOverbright = 1.15f;
    private const float PortalOverbright = 1.1f;
    private const float LavaOverbright = 1.1f;
    private const float LowSpecDetailScale = 0.5f;

    private static readonly FlightSurfaceKind[] SurfacesValue = (FlightSurfaceKind[])Enum.GetValues(typeof(FlightSurfaceKind));

    /// <summary>Все поддерживаемые поверхности (для тестов полноты каталога).</summary>
    public static IReadOnlyList<FlightSurfaceKind> AllSurfaces { get; } = Array.AsReadOnly(SurfacesValue);

    /// <summary>Имя файла шейдера материала по пресету.</summary>
    /// <param name="preset">Пресет.</param>
    /// <returns>Имя без пути и расширения, например <c>lava_displace</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Пресет вне перечисления.</exception>
    public static string ShaderName(FlightMaterialPreset preset) => preset switch
    {
        FlightMaterialPreset.Base => "base",
        FlightMaterialPreset.Detail => "detail",
        FlightMaterialPreset.MultiLayer => "multilayer",
        FlightMaterialPreset.LavaDisplace => "lava_displace",
        FlightMaterialPreset.Add => "add",
        FlightMaterialPreset.Translucent => "translucent",
        FlightMaterialPreset.Invisible => "invisible",
        _ => throw new ArgumentOutOfRangeException(nameof(preset), preset, "Неизвестный пресет материала полёта."),
    };

    /// <summary>
    /// Строит план материала для поверхности.
    /// </summary>
    /// <param name="surface">Поверхность полёта/космоса.</param>
    /// <param name="lowSpec">Щадящий режим (выключает блик/отражение и смещение вершин).</param>
    /// <returns>План материала с флагами Serious-семантики.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Поверхность вне перечисления.</exception>
    /// <remarks>
    /// Детерминирован: вход — только поверхность и флаг LowSpec. Никаких сидов, времени
    /// и состояния — тот же вход всегда даёт тот же план.
    /// </remarks>
    public static FlightMaterialPlan For(FlightSurfaceKind surface, bool lowSpec)
    {
        FlightMaterialPlan plan = surface switch
        {
            // Корпус: непрозрачный базовый слой плюс фейковый блик (Base + Specular).
            FlightSurfaceKind.ShipHull => new FlightMaterialPlan
            {
                Surface = surface,
                Preset = FlightMaterialPreset.Base,
                Layers = FlightMaterialLayer.Specular,
                BaseTiling = HullBaseTiling,
                DetailTiling = HullDetailTiling,
                Overbright = MinOverbright,
                AmbientFill = HullAmbientFill,
            },

            // Панели станции: базовый слой с деталью (швы, заклёпки, потёки).
            FlightSurfaceKind.StationPanel => new FlightMaterialPlan
            {
                Surface = surface,
                Preset = FlightMaterialPreset.Detail,
                BaseTiling = HullBaseTiling,
                DetailTiling = PanelDetailTiling,
                Overbright = MinOverbright,
                AmbientFill = PanelAmbientFill,
            },

            // Внутренние панели: та же деталь, но мельче — интерьер ближе к камере.
            FlightSurfaceKind.InteriorPanel => new FlightMaterialPlan
            {
                Surface = surface,
                Preset = FlightMaterialPreset.Detail,
                BaseTiling = HullBaseTiling,
                DetailTiling = InteriorDetailTiling,
                Overbright = MinOverbright,
                AmbientFill = InteriorAmbientFill,
            },

            // Экраны/пульты: аддитивное свечение без расчёта света (цвет — эмиссия).
            // Односторонние: это тонкие боксы, видимые с лицевой стороны — задняя грань
            // дала бы двойную прибавку аддитива и вдвое более яркий «пересвет».
            FlightSurfaceKind.InteriorScreen => new FlightMaterialPlan
            {
                Surface = surface,
                Preset = FlightMaterialPreset.Add,
                FullBright = true,
                Overbright = ScreenOverbright,
            },

            // Астероид: грубая деталь поверх камня, двусторонней быть не нужно.
            FlightSurfaceKind.Asteroid => new FlightMaterialPlan
            {
                Surface = surface,
                Preset = FlightMaterialPreset.Detail,
                BaseTiling = HullBaseTiling,
                DetailTiling = AsteroidDetailTiling,
                Overbright = MinOverbright,
                AmbientFill = AsteroidAmbientFill,
            },

            // Кольцо: два слоя (структура + пыль) и фейковое отражение звезды.
            FlightSurfaceKind.Ring => new FlightMaterialPlan
            {
                Surface = surface,
                Preset = FlightMaterialPreset.MultiLayer,
                Layers = FlightMaterialLayer.Reflection,
                DoubleSided = true,
                BaseTiling = RingBaseTiling,
                DetailTiling = RingDetailTiling,
                Overbright = MinOverbright,
                AmbientFill = RingAmbientFill,
            },

            // Лава: вершинная рябь плюс горящая эмиссия без расчёта света.
            FlightSurfaceKind.Lava => new FlightMaterialPlan
            {
                Surface = surface,
                Preset = FlightMaterialPreset.LavaDisplace,
                FullBright = true,
                Overbright = LavaOverbright,
                BaseTiling = HullBaseTiling,
                DetailTiling = PanelDetailTiling,
                Amplitude = Math.Clamp(LavaAmplitude, 0.0f, MaxAmplitude),
                Ripples = LavaRipples,
                Frequency = LavaFrequency,
                VertexSubdivisions = LavaSubdivisions,
            },

            // Врата: аддитивная арка, видна с обеих сторон.
            FlightSurfaceKind.Gate => new FlightMaterialPlan
            {
                Surface = surface,
                Preset = FlightMaterialPreset.Add,
                DoubleSided = true,
                FullBright = true,
                Overbright = GlowOverbright,
            },

            // Портал: полупрозрачная плёнка (сквозь неё виден мир, без записи глубины).
            FlightSurfaceKind.Portal => new FlightMaterialPlan
            {
                Surface = surface,
                Preset = FlightMaterialPreset.Translucent,
                DoubleSided = true,
                FullBright = true,
                Overbright = PortalOverbright,
            },

            // Простое свечение: маяки станции, угольки лавы, витрины.
            FlightSurfaceKind.Glow => new FlightMaterialPlan
            {
                Surface = surface,
                Preset = FlightMaterialPreset.Add,
                DoubleSided = true,
                FullBright = true,
                Overbright = GlowOverbright,
            },

            // Служебный маркер: у узла есть трансформ, но пикселей он не занимает.
            FlightSurfaceKind.Marker => new FlightMaterialPlan
            {
                Surface = surface,
                Preset = FlightMaterialPreset.Invisible,
                DoubleSided = true,
            },

            _ => throw new ArgumentOutOfRangeException(nameof(surface), surface, "Неизвестная поверхность полёта."),
        };

        return lowSpec ? Downgrade(plan) : plan;
    }

    /// <summary>
    /// LowSpec-редакция плана: выключает блик и отражение, убирает вершинное смещение
    /// и вдвое снижает частоту слоя детали (меньше мерцания на слабом GPU).
    /// </summary>
    /// <remarks>
    /// Ambient-пол (<see cref="FlightMaterialPlan.AmbientFill"/>) сохраняется: на H700/LowSpec
    /// ночная сторона корпуса и станции должна читаться так же, как на High, иначе модель
    /// выглядит чёрным силуэтом именно на слабых машинах.
    /// </remarks>
    private static FlightMaterialPlan Downgrade(FlightMaterialPlan plan) => plan with
    {
        LowSpec = true,
        Layers = FlightMaterialLayer.None,
        Amplitude = 0.0f,
        VertexSubdivisions = FlatSubdivisions,
        DetailTiling = plan.DetailTiling > 1.0f ? plan.DetailTiling * LowSpecDetailScale : plan.DetailTiling,
    };
}