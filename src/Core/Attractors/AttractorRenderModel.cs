using System;
using System.Collections.Generic;
using System.Globalization;

namespace DarkSpace.Core.Attractors;

/// <summary>
/// Форма глифа инвертированной галактики на карте. Каждый тип гиперскопления рисуется
/// собственной геометрией, поэтому Аттракторы читаются как отдельные объекты, а не как
/// одинаковые пузыри.
/// </summary>
public enum AttractorGlyphShape
{
    /// <summary>Воронка: сходящиеся рукава и раскрытое устье.</summary>
    Funnel = 0,

    /// <summary>Зеркальная спираль: две вывернутые дуги.</summary>
    MirrorSpiral = 1,

    /// <summary>Разлом: зигзаг через ядро и осколки.</summary>
    ShatteredRift = 2,

    /// <summary>Коллапс ядра: пустые ромбы и перечёркнутый центр.</summary>
    CollapsedCore = 3,

    /// <summary>Эхо-решётка: вложенные углы-отражения.</summary>
    EchoLattice = 4,

    /// <summary>Приливный жёлоб: две вытянутые дуги и радиальные связи.</summary>
    TideTrench = 5,

    /// <summary>Тёмное течение: волна без ядра.</summary>
    DarkCurrent = 6,

    /// <summary>Плачущая пустота: шевроны и стекающая линия.</summary>
    WeepingVoid = 7,
}

/// <summary>Уровень детализации глифа Аттрактора, зависящий от зума карты.</summary>
public enum AttractorGlyphDetail
{
    /// <summary>Дальний план: только крест-засечка и точка ядра.</summary>
    Cluster = 0,

    /// <summary>Средний план: узнаваемая форма без тонкой структуры.</summary>
    Symbol = 1,

    /// <summary>Ближний план: полная геометрия, аномалии и разлом.</summary>
    Galaxy = 2,
}

/// <summary>Вид примитива глифа. Заливных фигур нет: только обводки и одиночные точки.</summary>
public enum AttractorGlyphPrimitiveKind
{
    /// <summary>Отрезок из двух точек.</summary>
    Line = 0,

    /// <summary>Ломаная из трёх и более точек.</summary>
    Polyline = 1,

    /// <summary>Дуга окружности вокруг центра глифа.</summary>
    Arc = 2,

    /// <summary>Одиночная точка (1 px), не заливной круг.</summary>
    Point = 3,
}

/// <summary>
/// Смысловая роль цвета примитива. Палитра хранится в модели, поэтому геометрия глифов
/// общая и не аллоцируется на каждый кадр.
/// </summary>
public enum AttractorGlyphInk
{
    /// <summary>Основной цвет формы (ядро).</summary>
    Core = 0,

    /// <summary>Акцентный цвет формы.</summary>
    Accent = 1,

    /// <summary>Цвет разлома/опасности.</summary>
    Rift = 2,

    /// <summary>Цвет сектора (кластерная группа).</summary>
    Ring = 3,
}

/// <summary>Нормализованная точка глифа: координаты в единицах радиуса глифа.</summary>
/// <param name="X">Смещение по X, в радиусах глифа.</param>
/// <param name="Y">Смещение по Y, в радиусах глифа.</param>
public readonly record struct AttractorGlyphPoint(double X, double Y);

/// <summary>
/// Примитив глифа в нормализованных координатах: представление масштабирует его на
/// <see cref="AttractorGlyphModel.RadiusPx"/> и поворачивает на
/// <see cref="AttractorGlyphModel.RotationDegrees"/>.
/// </summary>
/// <param name="Kind">Вид примитива.</param>
/// <param name="Points">Точки для <see cref="AttractorGlyphPrimitiveKind.Line"/> и <see cref="AttractorGlyphPrimitiveKind.Polyline"/>.</param>
/// <param name="Radius">Радиус дуги в единицах радиуса глифа.</param>
/// <param name="StartAngleDegrees">Начальный угол дуги, градусы.</param>
/// <param name="EndAngleDegrees">Конечный угол дуги, градусы.</param>
/// <param name="Width">Толщина обводки, логические пиксели.</param>
/// <param name="Ink">Роль цвета примитива.</param>
public readonly record struct AttractorGlyphPrimitive(
    AttractorGlyphPrimitiveKind Kind,
    IReadOnlyList<AttractorGlyphPoint> Points,
    double Radius,
    double StartAngleDegrees,
    double EndAngleDegrees,
    double Width,
    AttractorGlyphInk Ink);

/// <summary>Входные данные отрисовки одного Аттрактора (зум и состояние узла).</summary>
/// <param name="ZoomScale">Масштаб зума: 1.0 — обзорный уровень группы, больше — ближе.</param>
/// <param name="Visited">Узел посещён игроком.</param>
/// <param name="Selected">Узел выбран на карте.</param>
/// <param name="Fog">Включён фильтр «туман неизвестности».</param>
/// <param name="Creative">Включён креатив-режим.</param>
/// <param name="LowSpec">Включён профиль LowSpec (детализация не выше <see cref="AttractorGlyphDetail.Symbol"/>).</param>
public readonly record struct AttractorRenderContext(
    double ZoomScale = 1.0,
    bool Visited = false,
    bool Selected = false,
    bool Fog = false,
    bool Creative = false,
    bool LowSpec = false);

/// <summary>Готовое описание отрисовки одного Аттрактора на карте.</summary>
/// <param name="Index">Знаковый индекс узла.</param>
/// <param name="Shape">Форма глифа.</param>
/// <param name="Detail">Уровень детализации по зуму.</param>
/// <param name="RadiusPx">Радиус глифа, логические пиксели.</param>
/// <param name="RotationDegrees">Детерминированный поворот глифа, градусы.</param>
/// <param name="CoreHex">Основной цвет формы <c>#RRGGBB</c>.</param>
/// <param name="AccentHex">Акцентный цвет формы <c>#RRGGBB</c>.</param>
/// <param name="RiftHex">Цвет разлома и аномалий <c>#RRGGBB</c>.</param>
/// <param name="RingHex">Цвет сектора-кластера <c>#RRGGBB</c>.</param>
/// <param name="RingIndex">Индекс сектора-кластера 0…15.</param>
/// <param name="AnomalyTickCount">Число засечек аномалий вокруг глифа.</param>
/// <param name="AnomalyTickStartDegrees">Начальный угол засечек аномалий, градусы.</param>
/// <param name="RiftShard">Длина осколка разлома 0…1 (0 — разлома нет).</param>
/// <param name="IsUnknown">Узел скрыт туманом неизвестности (рисуется приглушённая засечка).</param>
/// <param name="Visited">Узел посещён игроком (рисуется в полную яркость).</param>
/// <param name="SelectionBrackets">Нужны угловые скобки выделения.</param>
/// <param name="CreativeHalo">Нужна креатив-дуга вокруг глифа.</param>
/// <param name="ClusterLinkVisible">Нужна связь с соседом по сектору (кластерная геометрия).</param>
/// <param name="LabelVisible">Нужна подпись узла.</param>
/// <param name="Primitives">Примитивы глифа в нормализованных координатах.</param>
public sealed record AttractorGlyphModel(
    AttractorIndex Index,
    AttractorGlyphShape Shape,
    AttractorGlyphDetail Detail,
    double RadiusPx,
    double RotationDegrees,
    string CoreHex,
    string AccentHex,
    string RiftHex,
    string RingHex,
    int RingIndex,
    int AnomalyTickCount,
    double AnomalyTickStartDegrees,
    double RiftShard,
    bool IsUnknown,
    bool Visited,
    bool SelectionBrackets,
    bool CreativeHalo,
    bool ClusterLinkVisible,
    bool LabelVisible,
    IReadOnlyList<AttractorGlyphPrimitive> Primitives);

/// <summary>
/// Чистая модель отрисовки слоя «Аттракторы»: форма, палитра, размер и детализация глифа
/// инвертированной галактики. Не зависит от движка, не использует случайность и не хранит
/// состояния — один и тот же узел и контекст дают идентичную модель.
/// </summary>
/// <remarks>
/// <para>
/// Замена прежней отрисовки «пузырями» (заливные круги + чёрный ореол + дуги вокруг) на
/// отдельные объекты: у каждого типа гиперскопления своя геометрия, а размер и детализация
/// зависят от зума. Заливных примитивов в модели нет по построению — только
/// <see cref="AttractorGlyphPrimitiveKind.Line"/>,
/// <see cref="AttractorGlyphPrimitiveKind.Polyline"/>,
/// <see cref="AttractorGlyphPrimitiveKind.Arc"/> и
/// <see cref="AttractorGlyphPrimitiveKind.Point"/>.
/// </para>
/// <para>
/// Бесшовный мир (AGENT.md §3.2): это слой представления карты — те же 256 якорей
/// <see cref="AttractorSeamless.AnchorId(int)"/>, без новых сцен, загрузочных экранов и
/// телепортов. Модель детерминирована и переиспользуется любым представлением (карта,
/// мини-обзор, будущий 3D-вид).
/// </para>
/// </remarks>
public static class AttractorRenderModel
{
    /// <summary>Опорный видимый радиус карты (уровень группы), св. лет.</summary>
    public const double ReferenceZoomLy = 60_000.0;

    /// <summary>Минимальный масштаб зума (максимальное отдаление).</summary>
    public const double MinZoomScale = 0.6;

    /// <summary>Максимальный масштаб зума (максимальное приближение).</summary>
    public const double MaxZoomScale = 2.0;

    /// <summary>Показатель степени зависимости размера глифа от зума.</summary>
    public const double ZoomRadiusExponent = 0.45;

    /// <summary>Показатель степени разлёта слоя по карте от зума.</summary>
    public const double ZoomSpreadExponent = 0.35;

    /// <summary>Минимальный разлёт слоя по карте.</summary>
    public const double MinProjectionSpread = 0.72;

    /// <summary>Максимальный разлёт слоя по карте.</summary>
    public const double MaxProjectionSpread = 1.08;

    /// <summary>Минимальный радиус глифа, логические пиксели.</summary>
    public const double MinRadiusPixels = 1.8;

    /// <summary>Максимальный радиус глифа, логические пиксели.</summary>
    public const double MaxRadiusPixels = 4.6;

    /// <summary>Верхняя граница радиуса для детализации <see cref="AttractorGlyphDetail.Cluster"/>.</summary>
    public const double ClusterDetailMaxPixels = 2.3;

    /// <summary>Верхняя граница радиуса для детализации <see cref="AttractorGlyphDetail.Symbol"/>.</summary>
    public const double SymbolDetailMaxPixels = 3.0;

    /// <summary>Радиус выделенного глифа прибавляется на эту величину, пиксели.</summary>
    public const double SelectionRadiusBonusPixels = 1.2;

    /// <summary>Порог тяжести разлома, ниже которого осколок не рисуется.</summary>
    public const double RiftShardThreshold = 0.45;

    /// <summary>Цвет скрытого туманом узла (приглушённая засечка).</summary>
    public const string UnknownHex = "#46536E";

    /// <summary>Цвет выделения (совпадает с акцентом выделения карты).</summary>
    public const string SelectionHex = "#FFD94D";

    /// <summary>Базовый цвет разлома и аномальных засечек.</summary>
    public const string RiftBaseHex = "#FF4433";

    /// <summary>Число секторов-кластеров слоя (колец по 16 узлов).</summary>
    public const int RingCount = 16;

    private const string FunnelCoreHex = "#8A6BFF";
    private const string FunnelAccentHex = "#CDBCFF";
    private const string MirrorSpiralCoreHex = "#35E0D0";
    private const string MirrorSpiralAccentHex = "#B8FFF5";
    private const string ShatteredRiftCoreHex = "#FF5B3A";
    private const string ShatteredRiftAccentHex = "#FFB79E";
    private const string CollapsedCoreCoreHex = "#FF3FA4";
    private const string CollapsedCoreAccentHex = "#FFAEDB";
    private const string EchoLatticeCoreHex = "#6DFF8A";
    private const string EchoLatticeAccentHex = "#C6FFD2";
    private const string TideTrenchCoreHex = "#3E8BFF";
    private const string TideTrenchAccentHex = "#B2CDFF";
    private const string DarkCurrentCoreHex = "#3B37D8";
    private const string DarkCurrentAccentHex = "#A5A3FF";
    private const string WeepingVoidCoreHex = "#D9C7FF";
    private const string WeepingVoidAccentHex = "#F6F0FF";

    private const double ShapeTintShare = 0.22;
    private const double AccentTintShare = 0.26;
    private const double RiftTintShare = 0.18;
    private const double RingSaturation = 0.55;
    private const double RingValue = 1.0;
    private const double RingHueStepDegrees = 360.0 / RingCount;
    private const double RingHueOffsetDegrees = 8.0;
    private const double AnomalyTickStartStepDegrees = 37.0;

    private static readonly IReadOnlyList<AttractorGlyphPoint> NoPoints = Array.Empty<AttractorGlyphPoint>();

    private static readonly IReadOnlyList<AttractorGlyphPrimitive>[][] GlyphTable = BuildGlyphTable();

    private static readonly IReadOnlyList<AttractorGlyphPrimitive> UnknownGlyph = Array.AsReadOnly(new[]
    {
        Primitives.Line(-0.62, 0.0, 0.62, 0.0, AttractorGlyphInk.Core, 0.8),
        Primitives.Line(0.0, -0.62, 0.0, 0.62, AttractorGlyphInk.Core, 0.8),
    });

    /// <summary>Форма глифа для типа гиперскопления.</summary>
    /// <param name="kind">Тип гиперскопления.</param>
    /// <returns>Форма глифа; неизвестный тип сводится к <see cref="AttractorGlyphShape.Funnel"/>.</returns>
    public static AttractorGlyphShape ShapeFor(AttractorHyperclusterKind kind) => kind switch
    {
        AttractorHyperclusterKind.Funnel => AttractorGlyphShape.Funnel,
        AttractorHyperclusterKind.MirrorSpiral => AttractorGlyphShape.MirrorSpiral,
        AttractorHyperclusterKind.ShatteredRift => AttractorGlyphShape.ShatteredRift,
        AttractorHyperclusterKind.CollapsedCore => AttractorGlyphShape.CollapsedCore,
        AttractorHyperclusterKind.EchoLattice => AttractorGlyphShape.EchoLattice,
        AttractorHyperclusterKind.TideTrench => AttractorGlyphShape.TideTrench,
        AttractorHyperclusterKind.DarkCurrent => AttractorGlyphShape.DarkCurrent,
        _ => AttractorGlyphShape.WeepingVoid,
    };

    /// <summary>Цветовая пара типа гиперскопления (основной и акцентный цвета).</summary>
    /// <param name="kind">Тип гиперскопления.</param>
    /// <returns>Пара <c>#RRGGBB</c>: у каждого типа свой оттенок.</returns>
    public static (string CoreHex, string AccentHex) ShapePalette(AttractorHyperclusterKind kind) => kind switch
    {
        AttractorHyperclusterKind.Funnel => (FunnelCoreHex, FunnelAccentHex),
        AttractorHyperclusterKind.MirrorSpiral => (MirrorSpiralCoreHex, MirrorSpiralAccentHex),
        AttractorHyperclusterKind.ShatteredRift => (ShatteredRiftCoreHex, ShatteredRiftAccentHex),
        AttractorHyperclusterKind.CollapsedCore => (CollapsedCoreCoreHex, CollapsedCoreAccentHex),
        AttractorHyperclusterKind.EchoLattice => (EchoLatticeCoreHex, EchoLatticeAccentHex),
        AttractorHyperclusterKind.TideTrench => (TideTrenchCoreHex, TideTrenchAccentHex),
        AttractorHyperclusterKind.DarkCurrent => (DarkCurrentCoreHex, DarkCurrentAccentHex),
        _ => (WeepingVoidCoreHex, WeepingVoidAccentHex),
    };

    /// <summary>Цвет сектора-кластера (все узлы одного кольца окрашены в один тон).</summary>
    /// <param name="ringIndex">Индекс сектора 0…15.</param>
    /// <returns>Цвет <c>#RRGGBB</c>.</returns>
    public static string RingToneHex(int ringIndex)
    {
        int ring = Math.Clamp(ringIndex, 0, RingCount - 1);
        double hue = (ring * RingHueStepDegrees) + RingHueOffsetDegrees;
        return HueToHex(hue, RingSaturation, RingValue);
    }

    /// <summary>Масштаб зума карты от видимого радиуса (монотонно убывает с радиусом).</summary>
    /// <param name="visibleRadiusLy">Видимый радиус карты, св. лет.</param>
    /// <returns>Масштаб зума в диапазоне <see cref="MinZoomScale"/>…<see cref="MaxZoomScale"/>.</returns>
    public static double ZoomScaleFor(double visibleRadiusLy)
    {
        double radius = double.IsNaN(visibleRadiusLy) || visibleRadiusLy < 1e-6 || double.IsInfinity(visibleRadiusLy)
            ? ReferenceZoomLy
            : visibleRadiusLy;
        double scale = Math.Pow(ReferenceZoomLy / radius, ZoomSpreadExponent);
        return Math.Clamp(scale, MinZoomScale, MaxZoomScale);
    }

    /// <summary>Разлёт слоя по карте от масштаба зума (объекты расходятся при приближении).</summary>
    /// <param name="zoomScale">Масштаб зума.</param>
    /// <returns>Множитель радиуса раскладки слоя.</returns>
    public static double ProjectionSpread(double zoomScale)
    {
        double zoom = double.IsNaN(zoomScale) || zoomScale <= 0.0 ? 1.0 : zoomScale;
        double spread = Math.Pow(zoom, ZoomSpreadExponent);
        return Math.Clamp(spread, MinProjectionSpread, MaxProjectionSpread);
    }

    /// <summary>Радиус глифа в пикселях от опасности узла и зума.</summary>
    /// <param name="node">Узел Аттрактора.</param>
    /// <param name="zoomScale">Масштаб зума.</param>
    /// <returns>Радиус в логических пикселях в диапазоне <see cref="MinRadiusPixels"/>…<see cref="MaxRadiusPixels"/>.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="node"/> равен <see langword="null"/>.</exception>
    public static double RadiusPixels(AttractorNode node, double zoomScale)
    {
        ArgumentNullException.ThrowIfNull(node);
        double zoom = double.IsNaN(zoomScale) || zoomScale <= 0.0 ? 1.0 : zoomScale;
        double baseRadius = MinRadiusPixels + (node.DangerLevel * 0.18);
        double radius = baseRadius * Math.Pow(zoom, ZoomRadiusExponent);
        return Math.Clamp(radius, MinRadiusPixels, MaxRadiusPixels);
    }

    /// <summary>Детализация глифа по радиусу и профилю качества.</summary>
    /// <param name="radiusPixels">Радиус глифа, пиксели.</param>
    /// <param name="lowSpec">Профиль LowSpec (не выше <see cref="AttractorGlyphDetail.Symbol"/>).</param>
    /// <returns>Уровень детализации.</returns>
    public static AttractorGlyphDetail DetailFor(double radiusPixels, bool lowSpec)
    {
        AttractorGlyphDetail detail = radiusPixels <= ClusterDetailMaxPixels
            ? AttractorGlyphDetail.Cluster
            : radiusPixels <= SymbolDetailMaxPixels
                ? AttractorGlyphDetail.Symbol
                : AttractorGlyphDetail.Galaxy;
        return lowSpec && detail == AttractorGlyphDetail.Galaxy ? AttractorGlyphDetail.Symbol : detail;
    }

    /// <summary>Примитивы глифа по форме и детализации (общие, без аллокаций на кадр).</summary>
    /// <param name="shape">Форма глифа.</param>
    /// <param name="detail">Уровень детализации.</param>
    /// <returns>Неизменяемый список примитивов в нормализованных координатах.</returns>
    public static IReadOnlyList<AttractorGlyphPrimitive> PrimitivesFor(
        AttractorGlyphShape shape,
        AttractorGlyphDetail detail)
    {
        int shapeIndex = Math.Clamp((int)shape, 0, (int)AttractorGlyphShape.WeepingVoid);
        int detailIndex = Math.Clamp((int)detail, 0, (int)AttractorGlyphDetail.Galaxy);
        return GlyphTable[shapeIndex][detailIndex];
    }

    /// <summary>Строит модель отрисовки Аттрактора.</summary>
    /// <param name="node">Узел Аттрактора.</param>
    /// <param name="context">Зум и состояние узла.</param>
    /// <returns>Детерминированная модель отрисовки.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="node"/> равен <see langword="null"/>.</exception>
    public static AttractorGlyphModel Build(AttractorNode node, in AttractorRenderContext context)
    {
        ArgumentNullException.ThrowIfNull(node);
        bool selected = context.Selected;
        bool unknown = context.Fog && !context.Visited && !selected;
        double radius = RadiusPixels(node, context.ZoomScale) + (selected ? SelectionRadiusBonusPixels : 0.0);
        AttractorGlyphDetail detail = DetailFor(radius, context.LowSpec);
        AttractorGlyphShape shape = ShapeFor(node.Kind);
        int ring = RingIndexFor(node);

        if (unknown)
        {
            return new AttractorGlyphModel(
                node.Index,
                shape,
                AttractorGlyphDetail.Cluster,
                radius,
                RotationFor(node),
                UnknownHex,
                UnknownHex,
                UnknownHex,
                UnknownHex,
                ring,
                0,
                0.0,
                0.0,
                true,
                false,
                false,
                false,
                false,
                false,
                UnknownGlyph);
        }

        (string shapeCore, string shapeAccent) = ShapePalette(node.Kind);
        string core = BlendHex(shapeCore, node.ColorHex, ShapeTintShare);
        string accent = BlendHex(shapeAccent, node.AccentHex, AccentTintShare);
        string rift = BlendHex(RiftBaseHex, node.AccentHex, RiftTintShare);
        string ringHex = RingToneHex(ring);
        int tickCount = AnomalyTicksFor(node, detail);
        double riftShard = detail == AttractorGlyphDetail.Galaxy && node.RiftSeverity > RiftShardThreshold
            ? Math.Clamp(node.RiftSeverity, 0.0, 1.0)
            : 0.0;

        return new AttractorGlyphModel(
            node.Index,
            shape,
            detail,
            radius,
            RotationFor(node),
            core,
            accent,
            rift,
            ringHex,
            ring,
            tickCount,
            (node.Index.Ordinal * AnomalyTickStartStepDegrees) % 360.0,
            riftShard,
            false,
            context.Visited || selected,
            selected,
            context.Creative,
            detail != AttractorGlyphDetail.Cluster && node.Index.Ordinal % 2 == 0,
            selected,
            PrimitivesFor(shape, detail));
    }

    /// <summary>Число засечек аномалий вокруг глифа по детализации.</summary>
    /// <param name="node">Узел Аттрактора.</param>
    /// <param name="detail">Уровень детализации.</param>
    /// <returns>0 на дальнем плане, до 2 на среднем, все аномалии на ближнем.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="node"/> равен <see langword="null"/>.</exception>
    public static int AnomalyTicksFor(AttractorNode node, AttractorGlyphDetail detail)
    {
        ArgumentNullException.ThrowIfNull(node);
        int count = node.Anomalies.Count;
        return detail switch
        {
            AttractorGlyphDetail.Cluster => 0,
            AttractorGlyphDetail.Symbol => Math.Min(2, count),
            _ => count,
        };
    }

    /// <summary>Индекс сектора-кластера (кольцо из 16 узлов).</summary>
    /// <param name="node">Узел Аттрактора.</param>
    /// <returns>Индекс 0…15.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="node"/> равен <see langword="null"/>.</exception>
    public static int RingIndexFor(AttractorNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return Math.Clamp((node.Index.Ordinal - 1) / 16, 0, RingCount - 1);
    }

    /// <summary>Детерминированный поворот глифа (узор слоя не повторяется один в один).</summary>
    /// <param name="node">Узел Аттрактора.</param>
    /// <returns>Угол поворота 0…359 градусов.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="node"/> равен <see langword="null"/>.</exception>
    public static double RotationFor(AttractorNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return (node.Index.Ordinal * 23) % 360;
    }

    /// <summary>Смешивает два цвета <c>#RRGGBB</c> (детерминированно, без культуры).</summary>
    /// <param name="fromHex">Исходный цвет.</param>
    /// <param name="toHex">Цвет примеси.</param>
    /// <param name="share">Доля примеси 0…1.</param>
    /// <returns>Результат <c>#RRGGBB</c>; некорректные входы заменяются безопасным цветом.</returns>
    public static string BlendHex(string? fromHex, string? toHex, double share)
    {
        (int r1, int g1, int b1) = ParseHex(fromHex, (255, 255, 255));
        (int r2, int g2, int b2) = ParseHex(toHex, (r1, g1, b1));
        double t = double.IsNaN(share) ? 0.0 : Math.Clamp(share, 0.0, 1.0);
        return ToHex(
            (int)Math.Round(r1 + ((r2 - r1) * t), MidpointRounding.AwayFromZero),
            (int)Math.Round(g1 + ((g2 - g1) * t), MidpointRounding.AwayFromZero),
            (int)Math.Round(b1 + ((b2 - b1) * t), MidpointRounding.AwayFromZero));
    }

    private static string HueToHex(double hueDegrees, double saturation, double value)
    {
        double hue = hueDegrees % 360.0;
        if (hue < 0.0)
        {
            hue += 360.0;
        }

        double c = value * saturation;
        double x = c * (1.0 - Math.Abs(((hue / 60.0) % 2.0) - 1.0));
        double m = value - c;
        (double r, double g, double b) = hue switch
        {
            < 60.0 => (c, x, 0.0),
            < 120.0 => (x, c, 0.0),
            < 180.0 => (0.0, c, x),
            < 240.0 => (0.0, x, c),
            < 300.0 => (x, 0.0, c),
            _ => (c, 0.0, x),
        };

        return ToHex(
            (int)Math.Round((r + m) * 255.0, MidpointRounding.AwayFromZero),
            (int)Math.Round((g + m) * 255.0, MidpointRounding.AwayFromZero),
            (int)Math.Round((b + m) * 255.0, MidpointRounding.AwayFromZero));
    }

    private static (int R, int G, int B) ParseHex(string? hex, (int R, int G, int B) fallback)
    {
        if (string.IsNullOrEmpty(hex) || hex.Length != 7 || hex[0] != '#')
        {
            return fallback;
        }

        if (!int.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb))
        {
            return fallback;
        }

        return ((rgb >> 16) & 0xFF, (rgb >> 8) & 0xFF, rgb & 0xFF);
    }

    private static string ToHex(int r, int g, int b)
        => "#"
            + Math.Clamp(r, 0, 255).ToString("X2", CultureInfo.InvariantCulture)
            + Math.Clamp(g, 0, 255).ToString("X2", CultureInfo.InvariantCulture)
            + Math.Clamp(b, 0, 255).ToString("X2", CultureInfo.InvariantCulture);

    private static IReadOnlyList<AttractorGlyphPrimitive>[][] BuildGlyphTable()
    {
        var table = new IReadOnlyList<AttractorGlyphPrimitive>[8][];
        for (int shape = 0; shape < table.Length; shape++)
        {
            GlyphStroke[] strokes = Templates((AttractorGlyphShape)shape);
            table[shape] = new IReadOnlyList<AttractorGlyphPrimitive>[3];
            for (int detail = 0; detail < 3; detail++)
            {
                var visible = new List<AttractorGlyphPrimitive>(strokes.Length);
                for (int i = 0; i < strokes.Length; i++)
                {
                    GlyphStroke stroke = strokes[i];
                    if ((int)stroke.MinDetail <= detail && detail <= (int)stroke.MaxDetail)
                    {
                        visible.Add(stroke.Primitive);
                    }
                }

                table[shape][detail] = Array.AsReadOnly(visible.ToArray());
            }
        }

        return table;
    }

    private static GlyphStroke[] Templates(AttractorGlyphShape shape)
    {
        var strokes = new List<GlyphStroke>(10)
        {
            // Дальний план: крест-засечка и точка ядра — «объект», а не пузырь.
            new(Primitives.Line(-0.78, 0.0, 0.78, 0.0, AttractorGlyphInk.Accent, 0.9),
                AttractorGlyphDetail.Cluster, AttractorGlyphDetail.Cluster),
            new(Primitives.Line(0.0, -0.78, 0.0, 0.78, AttractorGlyphInk.Accent, 0.9),
                AttractorGlyphDetail.Cluster, AttractorGlyphDetail.Cluster),
            new(Primitives.Point(AttractorGlyphInk.Core), AttractorGlyphDetail.Cluster, AttractorGlyphDetail.Galaxy),
        };

        switch (shape)
        {
            case AttractorGlyphShape.Funnel:
                Add(strokes, Primitives.Line(0.86, 0.58, 0.06, 0.02, AttractorGlyphInk.Accent, 0.9), AttractorGlyphDetail.Symbol);
                Add(strokes, Primitives.Line(0.86, -0.58, 0.06, -0.02, AttractorGlyphInk.Accent, 0.9), AttractorGlyphDetail.Symbol);
                Add(strokes, Primitives.Arc(0.7, -46, 46, AttractorGlyphInk.Core, 1.0), AttractorGlyphDetail.Symbol);
                Add(strokes, Primitives.Line(-0.3, 0.36, -0.66, 0.66, AttractorGlyphInk.Core, 0.8), AttractorGlyphDetail.Galaxy);
                Add(strokes, Primitives.Line(-0.3, -0.36, -0.66, -0.66, AttractorGlyphInk.Core, 0.8), AttractorGlyphDetail.Galaxy);
                break;

            case AttractorGlyphShape.MirrorSpiral:
                Add(strokes, Primitives.Arc(0.82, 18, 200, AttractorGlyphInk.Accent, 0.9), AttractorGlyphDetail.Symbol);
                Add(strokes, Primitives.Arc(0.5, 198, 16, AttractorGlyphInk.Core, 1.0), AttractorGlyphDetail.Symbol);
                Add(strokes, Primitives.Arc(0.36, 40, 300, AttractorGlyphInk.Rift, 0.7), AttractorGlyphDetail.Galaxy);
                break;

            case AttractorGlyphShape.ShatteredRift:
                Add(strokes, Primitives.Polyline(AttractorGlyphInk.Rift, 1.0, (0.82, 0.72), (-0.06, 0.02), (-0.72, -0.78)), AttractorGlyphDetail.Symbol);
                Add(strokes, Primitives.Line(-0.62, 0.5, 0.34, 0.16, AttractorGlyphInk.Core, 0.8), AttractorGlyphDetail.Symbol);
                Add(strokes, Primitives.Polyline(AttractorGlyphInk.Core, 0.8, (0.34, -0.2), (0.86, -0.5)), AttractorGlyphDetail.Galaxy);
                Add(strokes, Primitives.Line(-0.86, -0.32, -0.34, -0.08, AttractorGlyphInk.Core, 0.8), AttractorGlyphDetail.Galaxy);
                break;

            case AttractorGlyphShape.CollapsedCore:
                Add(strokes, Primitives.Polyline(AttractorGlyphInk.Core, 0.9, (0.0, 0.8), (0.8, 0.0), (0.0, -0.8), (-0.8, 0.0), (0.0, 0.8)), AttractorGlyphDetail.Symbol);
                Add(strokes, Primitives.Polyline(AttractorGlyphInk.Accent, 0.8, (0.0, 0.4), (0.4, 0.0), (0.0, -0.4), (-0.4, 0.0), (0.0, 0.4)), AttractorGlyphDetail.Symbol);
                Add(strokes, Primitives.Line(-0.16, 0.0, 0.16, 0.0, AttractorGlyphInk.Rift, 0.7), AttractorGlyphDetail.Galaxy);
                Add(strokes, Primitives.Line(0.0, -0.16, 0.0, 0.16, AttractorGlyphInk.Rift, 0.7), AttractorGlyphDetail.Galaxy);
                break;

            case AttractorGlyphShape.EchoLattice:
                Add(strokes, Primitives.Polyline(AttractorGlyphInk.Core, 0.9, (-0.8, 0.6), (-0.8, -0.62), (0.8, -0.62)), AttractorGlyphDetail.Symbol);
                Add(strokes, Primitives.Polyline(AttractorGlyphInk.Accent, 0.8, (-0.46, 0.3), (-0.46, -0.32), (0.46, -0.32)), AttractorGlyphDetail.Symbol);
                Add(strokes, Primitives.Line(-0.14, 0.08, 0.14, 0.08, AttractorGlyphInk.Rift, 0.7), AttractorGlyphDetail.Galaxy);
                Add(strokes, Primitives.Point(0.0, 0.08, AttractorGlyphInk.Accent), AttractorGlyphDetail.Galaxy);
                break;

            case AttractorGlyphShape.TideTrench:
                Add(strokes, Primitives.Arc(0.9, 204, 336, AttractorGlyphInk.Accent, 0.9), AttractorGlyphDetail.Symbol);
                Add(strokes, Primitives.Arc(0.58, 204, 336, AttractorGlyphInk.Core, 1.0), AttractorGlyphDetail.Symbol);
                Add(strokes, Primitives.Line(-0.58, 0.4, -0.58, 0.7, AttractorGlyphInk.Rift, 0.7), AttractorGlyphDetail.Galaxy);
                Add(strokes, Primitives.Line(0.58, 0.4, 0.58, 0.7, AttractorGlyphInk.Rift, 0.7), AttractorGlyphDetail.Galaxy);
                break;

            case AttractorGlyphShape.DarkCurrent:
                Add(strokes, Primitives.Polyline(AttractorGlyphInk.Core, 0.9, (-0.86, 0.3), (-0.42, -0.4), (0.02, 0.3), (0.44, -0.4), (0.86, 0.3)), AttractorGlyphDetail.Symbol);
                Add(strokes, Primitives.Line(-0.68, -0.62, -0.3, -0.46, AttractorGlyphInk.Accent, 0.8), AttractorGlyphDetail.Symbol);
                Add(strokes, Primitives.Line(0.3, -0.46, 0.68, -0.62, AttractorGlyphInk.Accent, 0.8), AttractorGlyphDetail.Symbol);
                Add(strokes, Primitives.Arc(0.26, 30, 200, AttractorGlyphInk.Rift, 0.7), AttractorGlyphDetail.Galaxy);
                break;

            default:
                Add(strokes, Primitives.Polyline(AttractorGlyphInk.Core, 0.9, (-0.74, 0.1), (0.0, 0.7), (0.74, 0.1)), AttractorGlyphDetail.Symbol);
                Add(strokes, Primitives.Polyline(AttractorGlyphInk.Accent, 0.8, (-0.44, -0.32), (0.0, 0.12), (0.44, -0.32)), AttractorGlyphDetail.Symbol);
                Add(strokes, Primitives.Line(0.0, 0.7, 0.0, -0.1, AttractorGlyphInk.Rift, 0.7), AttractorGlyphDetail.Galaxy);
                Add(strokes, Primitives.Line(-0.18, -0.52, 0.02, -0.76, AttractorGlyphInk.Rift, 0.6), AttractorGlyphDetail.Galaxy);
                break;
        }

        return strokes.ToArray();
    }

    private static void Add(List<GlyphStroke> strokes, AttractorGlyphPrimitive primitive, AttractorGlyphDetail minDetail)
        => strokes.Add(new GlyphStroke(primitive, minDetail, AttractorGlyphDetail.Galaxy));

    private readonly record struct GlyphStroke(
        AttractorGlyphPrimitive Primitive,
        AttractorGlyphDetail MinDetail,
        AttractorGlyphDetail MaxDetail);

    /// <summary>Фабрики примитивов: только обводки и точки, заливных фигур нет.</summary>
    private static class Primitives
    {
        public static AttractorGlyphPrimitive Line(
            double x1,
            double y1,
            double x2,
            double y2,
            AttractorGlyphInk ink,
            double width)
            => new(
                AttractorGlyphPrimitiveKind.Line,
                Array.AsReadOnly(new[] { new AttractorGlyphPoint(x1, y1), new AttractorGlyphPoint(x2, y2) }),
                0.0,
                0.0,
                0.0,
                width,
                ink);

        public static AttractorGlyphPrimitive Polyline(
            AttractorGlyphInk ink,
            double width,
            params (double X, double Y)[] points)
        {
            var buffer = new AttractorGlyphPoint[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                buffer[i] = new AttractorGlyphPoint(points[i].X, points[i].Y);
            }

            return new AttractorGlyphPrimitive(
                AttractorGlyphPrimitiveKind.Polyline,
                Array.AsReadOnly(buffer),
                0.0,
                0.0,
                0.0,
                width,
                ink);
        }

        public static AttractorGlyphPrimitive Arc(
            double radius,
            double startAngleDegrees,
            double endAngleDegrees,
            AttractorGlyphInk ink,
            double width)
            => new(
                AttractorGlyphPrimitiveKind.Arc,
                NoPoints,
                radius,
                startAngleDegrees,
                endAngleDegrees,
                width,
                ink);

        public static AttractorGlyphPrimitive Point(AttractorGlyphInk ink)
            => new(AttractorGlyphPrimitiveKind.Point, NoPoints, 0.0, 0.0, 0.0, 1.0, ink);

        public static AttractorGlyphPrimitive Point(double x, double y, AttractorGlyphInk ink)
            => new(
                AttractorGlyphPrimitiveKind.Point,
                Array.AsReadOnly(new[] { new AttractorGlyphPoint(x, y) }),
                0.0,
                0.0,
                0.0,
                1.0,
                ink);
    }
}