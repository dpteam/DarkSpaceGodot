using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;

namespace DarkSpace.Core.UniverseMap;

/// <summary>
/// Экранная точка узла карты мироздания: координаты в логических пикселях, радиус попадания и глубина.
/// </summary>
/// <param name="NodeId">Канонический идентификатор узла.</param>
/// <param name="X">Координата X в логическом кадре 640×480.</param>
/// <param name="Y">Координата Y в логическом кадре 640×480.</param>
/// <param name="RadiusPixels">Радиус маркера узла, пиксели.</param>
/// <param name="Depth">Глубина по оси взгляда (больше — дальше от наблюдателя).</param>
public readonly record struct UniverseMapScreenPoint(
    string NodeId,
    double X,
    double Y,
    double RadiusPixels,
    double Depth);

/// <summary>
/// Ортографическая проекция карты мироздания на квадратную область логического кадра 640×480.
/// </summary>
/// <remarks>
/// <para>
/// Проекция чисто детерминированная: результат зависит только от точки в пространстве, центра фокуса,
/// углов поворота (yaw вокруг оси Z, pitch — наклон), масштаба (св. лет на пиксель) и панорамы.
/// Никаких матриц движка, культуры или случайных чисел: одну и ту же точку можно проверить в тестах.
/// </para>
/// <para>
/// База камеры: <c>right = (-sin yaw, cos yaw, 0)</c>, <c>up = (-sin pitch·cos yaw, -sin pitch·sin yaw, cos pitch)</c>,
/// <c>forward = (cos pitch·cos yaw, cos pitch·sin yaw, sin pitch)</c>. Орты ортонормированы, поэтому
/// обратное преобразование (панорама мышью) не накапливает ошибку.
/// </para>
/// </remarks>
/// <param name="CenterX">Центр области карты по X, пиксели.</param>
/// <param name="CenterY">Центр области карты по Y, пиксели.</param>
/// <param name="SizePixels">Сторона квадратной области карты, пиксели (должна быть положительной).</param>
/// <param name="VisibleRadiusLy">Видимый радиус (половина стороны) в световых годах.</param>
/// <param name="YawDegrees">Поворот вокруг оси Z, градусы.</param>
/// <param name="PitchDegrees">Наклон камеры, градусы (0 — вид сбоку, ±90 — сверху/снизу).</param>
/// <param name="PanXPixels">Панорама по X, пиксели.</param>
/// <param name="PanYPixels">Панорама по Y, пиксели.</param>
/// <param name="PerspectiveDepthLy">
/// Глубина камеры в св. годах: 0 — ортографическая проекция (2D и прежнее поведение),
/// больше 0 — перспектива 3D. Обычно равна видимому радиусу, умноженному на
/// <see cref="UniverseMapViewModes.DefaultPerspectiveDepthFactor"/>.
/// </param>
public readonly record struct UniverseMapFrame(
    double CenterX,
    double CenterY,
    double SizePixels,
    double VisibleRadiusLy,
    double YawDegrees,
    double PitchDegrees,
    double PanXPixels,
    double PanYPixels,
    double PerspectiveDepthLy = 0.0)
{
    /// <summary>Минимальный видимый радиус, св. лет (защита от деления на ноль).</summary>
    public const double MinVisibleRadiusLy = 0.001;

    /// <summary>Масштаб проекции: пикселей на световой год.</summary>
    public double PixelsPerLightYear
        => (Math.Max(SizePixels, 1.0) * 0.5) / Math.Max(VisibleRadiusLy, MinVisibleRadiusLy);

    /// <summary>Включена ли перспектива (3D-режим).</summary>
    public bool IsPerspective
        => PerspectiveDepthLy > 0.0 && !double.IsNaN(PerspectiveDepthLy) && !double.IsInfinity(PerspectiveDepthLy);

    /// <summary>
    /// Множитель перспективы для глубины <paramref name="depth"/>: 1 в центре карты,
    /// больше 1 для ближних узлов, меньше 1 для дальних. В ортографическом режиме всегда 1.
    /// </summary>
    /// <param name="depth">Глубина по оси взгляда (результат <see cref="Project"/>), св. лет.</param>
    /// <returns>Детерминированный множитель в [<see cref="UniverseMapViewModes.MinPerspectiveScale"/>; <see cref="UniverseMapViewModes.MaxPerspectiveScale"/>].</returns>
    public double DepthFactor(double depth)
    {
        if (!IsPerspective || double.IsNaN(depth) || double.IsInfinity(depth))
        {
            return 1.0;
        }

        // Камера стоит на −PerspectiveDepthLy перед плоскостью фокуса. Знаменатель прижат,
        // чтобы узел «за камерой» не давал деление на ноль или отрицательный масштаб.
        double floor = PerspectiveDepthLy * 0.1;
        double denominator = PerspectiveDepthLy + depth;
        if (denominator < floor)
        {
            denominator = floor;
        }

        double factor = PerspectiveDepthLy / denominator;
        return Math.Clamp(
            factor,
            UniverseMapViewModes.MinPerspectiveScale,
            UniverseMapViewModes.MaxPerspectiveScale);
    }

    /// <summary>Проекция точки мира в экранные координаты относительно центра фокуса.</summary>
    /// <param name="point">Точка в абсолютных координатах карты, св. лет.</param>
    /// <param name="origin">Центр проекции (обычно позиция фокусного узла).</param>
    /// <returns>Экранные координаты и глубина; <c>Depth</c> больше у дальних узлов.</returns>
    public (double X, double Y, double Depth) Project(Vector3D point, Vector3D origin)
    {
        double yaw = YawDegrees * Math.PI / 180.0;
        double pitch = PitchDegrees * Math.PI / 180.0;
        double sinYaw = Math.Sin(yaw);
        double cosYaw = Math.Cos(yaw);
        double sinPitch = Math.Sin(pitch);
        double cosPitch = Math.Cos(pitch);

        double dx = point.X - origin.X;
        double dy = point.Y - origin.Y;
        double dz = point.Z - origin.Z;

        double right = (-sinYaw * dx) + (cosYaw * dy);
        double up = (-sinPitch * cosYaw * dx) - (sinPitch * sinYaw * dy) + (cosPitch * dz);
        double forward = (cosPitch * cosYaw * dx) + (cosPitch * sinYaw * dy) + (sinPitch * dz);

        // Перспектива масштабирует только поперечные оси; глубина остаётся знаковой
        // координатой вдоль взгляда и потому пригодна для сортировки и пикинга.
        double scale = PixelsPerLightYear * DepthFactor(forward);
        return (CenterX + PanXPixels + (right * scale), CenterY + PanYPixels - (up * scale), forward);
    }

    /// <summary>Попадает ли точка в область карты (с запасом внутрь).</summary>
    /// <param name="x">Координата X, пиксели.</param>
    /// <param name="y">Координата Y, пиксели.</param>
    /// <param name="paddingPixels">Отступ внутрь области, пиксели.</param>
    /// <returns><see langword="true"/>, если точка внутри области.</returns>
    public bool IsInside(double x, double y, double paddingPixels)
    {
        double half = (Math.Max(SizePixels, 1.0) * 0.5) - Math.Max(paddingPixels, 0.0);
        return Math.Abs(x - CenterX) <= half && Math.Abs(y - CenterY) <= half;
    }

    /// <summary>Переводит экранное смещение в мировое смещение в плоскости экрана.</summary>
    /// <param name="deltaX">Смещение по X, пиксели.</param>
    /// <param name="deltaY">Смещение по Y, пиксели.</param>
    /// <returns>Вектор в абсолютных координатах карты, св. лет.</returns>
    public Vector3D ScreenDeltaToWorld(double deltaX, double deltaY)
    {
        double yaw = YawDegrees * Math.PI / 180.0;
        double pitch = PitchDegrees * Math.PI / 180.0;
        double sinYaw = Math.Sin(yaw);
        double cosYaw = Math.Cos(yaw);
        double sinPitch = Math.Sin(pitch);
        double cosPitch = Math.Cos(pitch);
        double scale = PixelsPerLightYear;

        double right = deltaX / scale;
        double up = -deltaY / scale;

        return new Vector3D(
            (-sinYaw * right) - (sinPitch * cosYaw * up),
            (cosYaw * right) - (sinPitch * sinYaw * up),
            cosPitch * up);
    }
}

/// <summary>Геометрия маркеров карты мироздания (радиусы в логических пикселях).</summary>
public static class UniverseMapMarkers
{
    /// <summary>Радиус маркера узла на текущем масштабе.</summary>
    /// <param name="node">Узел карты.</param>
    /// <param name="pixelsPerLightYear">Масштаб проекции, пикселей на св. год.</param>
    /// <returns>Радиус маркера в пикселях (всегда положительный).</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="node"/> равен <see langword="null"/>.</exception>
    public static double RadiusPixels(UniverseNode node, double pixelsPerLightYear)
    {
        ArgumentNullException.ThrowIfNull(node);
        double scale = double.IsNaN(pixelsPerLightYear) || pixelsPerLightYear <= 0.0 ? 0.0 : pixelsPerLightYear;
        double radius = node.RadiusLy * scale;
        return node.Kind switch
        {
            UniverseNodeKind.Universe => 7.0,
            UniverseNodeKind.Cluster => Clamp(radius * 0.02, 5.0, 13.0),
            UniverseNodeKind.LocalGroup => Clamp(radius * 0.04, 4.5, 10.0),
            UniverseNodeKind.Galaxy => Clamp(radius * 0.08, 3.5, 8.0),
            UniverseNodeKind.Star => Clamp(radius, 2.0, 5.0),
            _ => 3.0,
        };
    }

    /// <summary>
    /// Радиус маркера с учётом перспективы и подсказки глубины: дальние маркеры меньше,
    /// ближние больше. Именно этот радиус использует и отрисовка, и пикинг.
    /// </summary>
    /// <param name="node">Узел карты.</param>
    /// <param name="frame">Текущая проекция (масштаб, перспектива).</param>
    /// <param name="depth">Глубина узла из <see cref="UniverseMapFrame.Project"/>.</param>
    /// <returns>Положительный радиус в логических пикселях.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="node"/> равен <see langword="null"/>.</exception>
    public static double RadiusPixels(UniverseNode node, in UniverseMapFrame frame, double depth)
    {
        double baseRadius = RadiusPixels(node, frame.PixelsPerLightYear);
        if (!frame.IsPerspective)
        {
            return baseRadius;
        }

        double scaled = baseRadius
            * frame.DepthFactor(depth)
            * UniverseMapDepthCue.SizeScale(depth, frame.VisibleRadiusLy);
        return Clamp(scaled, 1.2, 24.0);
    }

    private static double Clamp(double value, double min, double max)
        => double.IsNaN(value) ? min : value < min ? min : value > max ? max : value;
}

/// <summary>
/// Подсказки глубины для объёмной карты: дальние узлы тусклее и чуть меньше, ближние — ярче.
/// </summary>
/// <remarks>
/// Чистые функции без движка и времени: зависят только от глубины узла и видимого радиуса,
/// поэтому одинаковый кадр всегда даёт одинаковую яркость/размер. В 2D-режиме вызывающий
/// просто не применяет подсказки (или передаёт глубину 0).
/// </remarks>
public static class UniverseMapDepthCue
{
    /// <summary>Минимальная доля яркости для самого дальнего узла.</summary>
    public const double MinAlphaScale = 0.45;

    /// <summary>Минимальная доля размера маркера для самого дальнего узла.</summary>
    public const double MinSizeScale = 0.72;

    /// <summary>Максимальная доля размера маркера для самого ближнего узла.</summary>
    public const double MaxSizeScale = 1.12;

    /// <summary>Доля яркости маркера по глубине относительно видимого радиуса.</summary>
    /// <param name="depth">Глубина узла, св. лет (больше — дальше).</param>
    /// <param name="visibleRadiusLy">Видимый радиус карты, св. лет.</param>
    /// <returns>Множитель альфы в [<see cref="MinAlphaScale"/>; 1].</returns>
    public static double AlphaScale(double depth, double visibleRadiusLy)
    {
        double t = Normalized(depth, visibleRadiusLy);
        return t > 0.0 ? 1.0 - ((1.0 - MinAlphaScale) * t) : 1.0;
    }

    /// <summary>Доля размера маркера по глубине относительно видимого радиуса.</summary>
    /// <param name="depth">Глубина узла, св. лет (больше — дальше).</param>
    /// <param name="visibleRadiusLy">Видимый радиус карты, св. лет.</param>
    /// <returns>Множитель размера в [<see cref="MinSizeScale"/>; <see cref="MaxSizeScale"/>].</returns>
    public static double SizeScale(double depth, double visibleRadiusLy)
    {
        double t = Normalized(depth, visibleRadiusLy);
        if (t >= 0.0)
        {
            return 1.0 - ((1.0 - MinSizeScale) * t);
        }

        return 1.0 + ((MaxSizeScale - 1.0) * -t);
    }

    /// <summary>Нормирует глубину в [−1; 1]: 0 — центр, 1 — дальний край, −1 — ближний.</summary>
    /// <param name="depth">Глубина узла, св. лет.</param>
    /// <param name="visibleRadiusLy">Видимый радиус карты, св. лет.</param>
    /// <returns>Нормированная глубина; при некорректном радиусе — 0.</returns>
    public static double Normalized(double depth, double visibleRadiusLy)
    {
        if (double.IsNaN(depth) || double.IsNaN(visibleRadiusLy) || visibleRadiusLy <= 0.0)
        {
            return 0.0;
        }

        double t = depth / visibleRadiusLy;
        return t < -1.0 ? -1.0 : t > 1.0 ? 1.0 : t;
    }
}

/// <summary>Детерминированный выбор узла под указателем на карте мироздания.</summary>
public static class UniverseMapHitTest
{
    /// <summary>Запас попадания вокруг маркера, пиксели (наведение).</summary>
    public const double HitSlackPixels = 3.0;

    /// <summary>
    /// Запас «мягкого» попадания при клике, пиксели: маркеры на отдалении всего 2–3 px, и без
    /// этого запаса ЛКМ выглядела «непрожатой» (узел рядом, но не под пикселем).
    /// </summary>
    public const double ClickSlackPixels = 9.0;

    /// <summary>
    /// Выбирает индекс ближайшего маркера под указателем. Ничья разрешается по глубине (ближе к
    /// наблюдателю — раньше), затем по ordinal-идентификатору, поэтому результат не зависит от порядка
    /// перебора.
    /// </summary>
    /// <param name="points">Экранные точки видимых узлов.</param>
    /// <param name="x">Координата указателя X, пиксели.</param>
    /// <param name="y">Координата указателя Y, пиксели.</param>
    /// <param name="slackPixels">Запас попадания вокруг маркера, пиксели (по умолчанию <see cref="HitSlackPixels"/>).</param>
    /// <returns>Индекс в <paramref name="points"/> или −1, если попадания нет.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="points"/> равен <see langword="null"/>.</exception>
    public static int Pick(IReadOnlyList<UniverseMapScreenPoint> points, double x, double y, double slackPixels = HitSlackPixels)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (double.IsNaN(x) || double.IsNaN(y))
        {
            return -1;
        }

        double slack = double.IsNaN(slackPixels) || slackPixels < 0.0 ? HitSlackPixels : slackPixels;
        int best = -1;
        double bestGap = double.MaxValue;
        double bestDepth = double.MaxValue;

        for (int i = 0; i < points.Count; i++)
        {
            UniverseMapScreenPoint point = points[i];
            double dx = point.X - x;
            double dy = point.Y - y;
            double gap = Math.Sqrt((dx * dx) + (dy * dy)) - point.RadiusPixels;
            if (gap > slack)
            {
                continue;
            }

            if (best < 0
                || gap < bestGap - 1e-9
                || (Math.Abs(gap - bestGap) <= 1e-9
                    && (point.Depth < bestDepth - 1e-9
                        || (Math.Abs(point.Depth - bestDepth) <= 1e-9
                            && string.CompareOrdinal(point.NodeId, points[best].NodeId) < 0))))
            {
                best = i;
                bestGap = gap;
                bestDepth = point.Depth;
            }
        }

        return best;
    }
}