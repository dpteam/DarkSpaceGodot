using System;
using System.Collections.Generic;
using DarkSpace.Core.UniverseMap;

namespace DarkSpace.Core.MapUx;

/// <summary>Прямоугольник в логических пикселях 640×480 (чистая геометрия без движка).</summary>
/// <param name="X">Левый край.</param>
/// <param name="Y">Верхний край.</param>
/// <param name="Width">Ширина.</param>
/// <param name="Height">Высота.</param>
public readonly record struct MapUxRect(double X, double Y, double Width, double Height)
{
    /// <summary>Правый край.</summary>
    public double Right => X + Width;

    /// <summary>Нижний край.</summary>
    public double Bottom => Y + Height;

    /// <summary>Пустой прямоугольник (нулевая или отрицательная площадь).</summary>
    public bool IsEmpty => Width <= 0.0 || Height <= 0.0;

    /// <summary>Содержит ли прямоугольник точку.</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y.</param>
    /// <returns><see langword="true"/>, если точка внутри.</returns>
    public bool HasPoint(double x, double y)
        => x >= X && x <= Right && y >= Y && y <= Bottom;

    /// <summary>Пересекаются ли прямоугольники (касание не считается пересечением).</summary>
    /// <param name="other">Второй прямоугольник.</param>
    /// <returns><see langword="true"/>, если площади перекрываются.</returns>
    public bool Intersects(MapUxRect other)
        => !IsEmpty && !other.IsEmpty
           && X < other.Right && other.X < Right
           && Y < other.Bottom && other.Y < Bottom;

    /// <summary>Расширяет прямоугольник на одинаковый отступ со всех сторон.</summary>
    /// <param name="amount">Отступ, пиксели.</param>
    /// <returns>Расширенный прямоугольник.</returns>
    public MapUxRect Grow(double amount) => new(X - amount, Y - amount, Width + (2 * amount), Height + (2 * amount));
}

/// <summary>Запрос на размещение подписи узла карты.</summary>
/// <param name="NodeId">Идентификатор узла.</param>
/// <param name="X">Экранная координата маркера X.</param>
/// <param name="Y">Экранная координата маркера Y.</param>
/// <param name="RadiusPx">Радиус маркера, пиксели.</param>
/// <param name="TextWidthPx">Измеренная ширина текста подписи, пиксели.</param>
/// <param name="TextHeightPx">Высота текста подписи, пиксели.</param>
/// <param name="Priority">Приоритет: больше — важнее (выбранный/фокус/наведение/цель/закладка/тип).</param>
public readonly record struct MapUxLabelRequest(
    string NodeId,
    double X,
    double Y,
    double RadiusPx,
    double TextWidthPx,
    double TextHeightPx,
    int Priority);

/// <summary>Размещённая подпись узла (прямоугольник в логическом кадре).</summary>
/// <param name="NodeId">Идентификатор узла.</param>
/// <param name="X">Левый край текста.</param>
/// <param name="Y">Верхний край текста.</param>
/// <param name="Width">Ширина текста.</param>
/// <param name="Height">Высота текста.</param>
/// <param name="Priority">Приоритет запроса.</param>
public readonly record struct MapUxLabelPlacement(
    string NodeId,
    double X,
    double Y,
    double Width,
    double Height,
    int Priority);

/// <summary>
/// Детерминированное LOD-размещение подписей узлов карты: приоритет (выбранный, фокус,
/// наведение, цель, закладка, тип), лимит подписей по уровню, защита от наложения и
/// прижимание к границам области карты.
/// </summary>
public static class MapUxLabels
{
    /// <summary>Порог «важной» подписи (выбранный/фокус/наведение/цель/закладка).</summary>
    public const int ImportantPriority = 60;

    /// <summary>Максимальное число подписей по умолчанию.</summary>
    public const int DefaultMaxLabels = 12;

    /// <summary>Отступ подписи от маркера, пиксели.</summary>
    public const double LabelGapPixels = 4.0;

    /// <summary>Зазор между подписями для антиколлизии, пиксели.</summary>
    public const double CollisionPaddingPixels = 1.0;

    /// <summary>Лимит подписей для уровня масштаба (LOD): на крупных масштабах подписей больше.</summary>
    /// <param name="level">Уровень LOD.</param>
    /// <returns>Максимальное число подписей.</returns>
    public static int MaxLabelsForLevel(UniverseMapLevel level) => level switch
    {
        UniverseMapLevel.Universe => 16,
        UniverseMapLevel.Clusters => 14,
        UniverseMapLevel.LocalGroup => 12,
        UniverseMapLevel.Galaxy => 10,
        UniverseMapLevel.LocalStars => 8,
        UniverseMapLevel.System => 6,
        _ => DefaultMaxLabels,
    };

    /// <summary>Базовый приоритет подписи по типу узла (до добавления важных статусов).</summary>
    /// <param name="kind">Тип узла.</param>
    /// <returns>Приоритет.</returns>
    public static int BasePriority(UniverseNodeKind kind) => kind switch
    {
        UniverseNodeKind.Universe => 50,
        UniverseNodeKind.LocalGroup => 45,
        UniverseNodeKind.Cluster => 40,
        UniverseNodeKind.Galaxy => 35,
        UniverseNodeKind.Star => 20,
        UniverseNodeKind.LocalStars => 10,
        _ => 0,
    };

    /// <summary>
    /// Размещает подписи без наложения: сортировка по приоритету и ordinal-id, попытка
    /// позиций справа → слева → сверху → снизу, прижатие к области, пропуск при конфликте.
    /// </summary>
    /// <param name="requests">Запросы подписей (порядок входа не влияет на результат).</param>
    /// <param name="bounds">Область карты, в которой разрешены подписи.</param>
    /// <param name="maxLabels">Максимум подписей; 0 — не размещать.</param>
    /// <returns>Размещённые подписи в порядке приоритета.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="requests"/> равен <see langword="null"/>.</exception>
    public static IReadOnlyList<MapUxLabelPlacement> Place(
        IReadOnlyList<MapUxLabelRequest> requests,
        MapUxRect bounds,
        int maxLabels = DefaultMaxLabels)
    {
        ArgumentNullException.ThrowIfNull(requests);
        int limit = maxLabels < 0 ? DefaultMaxLabels : maxLabels;
        if (limit == 0 || requests.Count == 0 || bounds.IsEmpty)
        {
            return Array.Empty<MapUxLabelPlacement>();
        }

        var ordered = new List<MapUxLabelRequest>(requests.Count);
        for (int i = 0; i < requests.Count; i++)
        {
            MapUxLabelRequest request = requests[i];
            if (string.IsNullOrEmpty(request.NodeId) || request.TextWidthPx <= 0.0 || request.TextHeightPx <= 0.0)
            {
                continue;
            }

            if (double.IsNaN(request.X) || double.IsNaN(request.Y)
                || request.X < bounds.X || request.X > bounds.Right
                || request.Y < bounds.Y || request.Y > bounds.Bottom)
            {
                continue;
            }

            if (request.TextWidthPx > bounds.Width || request.TextHeightPx > bounds.Height)
            {
                continue;
            }

            ordered.Add(request);
        }

        ordered.Sort((a, b) =>
        {
            int byPriority = b.Priority.CompareTo(a.Priority);
            if (byPriority != 0)
            {
                return byPriority;
            }

            int byId = string.CompareOrdinal(a.NodeId, b.NodeId);
            if (byId != 0)
            {
                return byId;
            }

            int byY = a.Y.CompareTo(b.Y);
            return byY != 0 ? byY : a.X.CompareTo(b.X);
        });

        var placed = new List<MapUxLabelPlacement>(Math.Min(limit, ordered.Count));
        var occupied = new List<MapUxRect>(placed.Capacity);
        Span<(double X, double Y)> candidates = stackalloc (double, double)[4];
        for (int i = 0; i < ordered.Count && placed.Count < limit; i++)
        {
            MapUxLabelRequest request = ordered[i];
            double width = request.TextWidthPx;
            double height = request.TextHeightPx;
            double gap = request.RadiusPx + LabelGapPixels;

            candidates[0] = (request.X + gap, request.Y - (height * 0.5));
            candidates[1] = (request.X - gap - width, request.Y - (height * 0.5));
            candidates[2] = (request.X - (width * 0.5), request.Y - gap - height);
            candidates[3] = (request.X - (width * 0.5), request.Y + gap);

            for (int c = 0; c < candidates.Length; c++)
            {
                double x = Math.Clamp(candidates[c].X, bounds.X, bounds.Right - width);
                double y = Math.Clamp(candidates[c].Y, bounds.Y, bounds.Bottom - height);
                var rect = new MapUxRect(x, y, width, height);
                if (IsBlocked(rect, occupied))
                {
                    continue;
                }

                occupied.Add(rect);
                placed.Add(new MapUxLabelPlacement(request.NodeId, x, y, width, height, request.Priority));
                break;
            }
        }

        return placed;
    }

    private static bool IsBlocked(MapUxRect rect, List<MapUxRect> occupied)
    {
        MapUxRect padded = rect.Grow(CollisionPaddingPixels);
        for (int i = 0; i < occupied.Count; i++)
        {
            if (padded.Intersects(occupied[i].Grow(CollisionPaddingPixels)))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>Маленькая обзорная карта (mini-map): проекция экранных точек основной карты в прямоугольник обзора.</summary>
public static class MapUxMiniMap
{
    /// <summary>Проецирует точку из области основной карты в область обзора с прижатием к границам.</summary>
    /// <param name="x">Координата X в основной карте.</param>
    /// <param name="y">Координата Y в основной карте.</param>
    /// <param name="source">Прямоугольник основной карты.</param>
    /// <param name="destination">Прямоугольник мини-карты.</param>
    /// <param name="clamp">Прижимать ли точку к границам мини-карты.</param>
    /// <returns>Точка в логическом кадре.</returns>
    public static (double X, double Y) Project(double x, double y, MapUxRect source, MapUxRect destination, bool clamp = true)
    {
        if (source.Width <= 0.0 || source.Height <= 0.0 || destination.Width <= 0.0 || destination.Height <= 0.0)
        {
            return (destination.X, destination.Y);
        }

        double nx = (x - source.X) / source.Width;
        double ny = (y - source.Y) / source.Height;
        if (clamp)
        {
            nx = Math.Clamp(nx, 0.0, 1.0);
            ny = Math.Clamp(ny, 0.0, 1.0);
        }

        return (destination.X + (nx * destination.Width), destination.Y + (ny * destination.Height));
    }
}

/// <summary>Компас/стрелка направления в экранных координатах для мини-обзора и подсказок.</summary>
public static class MapUxCompass
{
    /// <summary>Возвращает стрелку направления от центра к точке в экранных координатах (Y вниз).</summary>
    /// <param name="dx">Смещение по X.</param>
    /// <param name="dy">Смещение по Y.</param>
    /// <returns>Стрелка из восьми направлений или «•» в центре.</returns>
    public static string DirectionGlyph(double dx, double dy)
    {
        if (double.IsNaN(dx) || double.IsNaN(dy) || (Math.Abs(dx) < 1e-9 && Math.Abs(dy) < 1e-9))
        {
            return "•";
        }

        double angle = Math.Atan2(dy, dx) * 180.0 / Math.PI;
        if (angle < 0.0)
        {
            angle += 360.0;
        }

        int sector = (int)Math.Floor(((angle + 22.5) % 360.0) / 45.0);
        return sector switch
        {
            0 => "→",
            1 => "↘",
            2 => "↓",
            3 => "↙",
            4 => "←",
            5 => "↖",
            6 => "↑",
            _ => "↗",
        };
    }
}
