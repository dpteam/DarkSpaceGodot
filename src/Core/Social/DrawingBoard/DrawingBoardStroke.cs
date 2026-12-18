using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DarkSpace.Core.Social.DrawingBoard;

/// <summary>Точка мазка в координатах сетки доски (0 — левый верхний угол).</summary>
/// <param name="X">Столбец 0..Width−1.</param>
/// <param name="Y">Строка 0..Height−1.</param>
public readonly record struct DrawingBoardPoint(int X, int Y);

/// <summary>
/// Мазок кистью: палитровый индекс пигмента и ломаная из точек сетки.
/// Индекс <see cref="DrawingBoardPalette.EmptyIndex"/> означает стирание (ластик).
/// </summary>
/// <remarks>
/// Класс неизменяемый: точки копируются в массив при создании, поэтому мазок можно спокойно
/// класть в журнал доски и сериализовать. Смежные точки растеризуются линией Брезенхема
/// (см. <see cref="DrawingBoard"/>), поэтому редкие события указателя не оставляют разрывов.
/// </remarks>
public sealed class DrawingStroke
{
    private readonly DrawingBoardPoint[] _points;

    /// <summary>Создаёт мазок.</summary>
    /// <param name="inkIndex">Индекс палитры 0..15 (0 — ластик).</param>
    /// <param name="points">Точки ломаной в координатах сетки (минимум одна).</param>
    /// <param name="authorId">PlayerId автора (0 — локальный/неизвестный).</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="points"/> равен <see langword="null"/>.</exception>
    public DrawingStroke(int inkIndex, IReadOnlyList<DrawingBoardPoint> points, int authorId = 0)
    {
        ArgumentNullException.ThrowIfNull(points);
        InkIndex = inkIndex;
        AuthorId = authorId;
        _points = new DrawingBoardPoint[points.Count];
        for (int i = 0; i < points.Count; i++)
        {
            _points[i] = points[i];
        }
    }

    /// <summary>Индекс палитры 0..15 (0 — стирание).</summary>
    public int InkIndex { get; }

    /// <summary>PlayerId автора (0 — локальный/неизвестный).</summary>
    public int AuthorId { get; }

    /// <summary>Точки ломаной (только чтение).</summary>
    public IReadOnlyList<DrawingBoardPoint> Points => _points;

    /// <summary>Мазок стирает, а не рисует.</summary>
    public bool IsEraser => InkIndex == DrawingBoardPalette.EmptyIndex;

    /// <summary>
    /// Проверяет мазок для конкретной сетки: индекс палитры, число точек и границы.
    /// </summary>
    /// <param name="width">Ширина сетки.</param>
    /// <param name="height">Высота сетки.</param>
    /// <param name="error">Причина отказа или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если мазок можно нанести.</returns>
    public bool IsValid(int width, int height, out string? error)
    {
        if (!DrawingBoardPalette.IsValidIndex(InkIndex))
        {
            error = "ink_out_of_range";
            return false;
        }

        if (_points.Length == 0)
        {
            error = "stroke_empty";
            return false;
        }

        if (_points.Length > DrawingBoard.MaxPointsPerStroke)
        {
            error = "stroke_too_long";
            return false;
        }

        for (int i = 0; i < _points.Length; i++)
        {
            DrawingBoardPoint point = _points[i];
            if (point.X < 0 || point.X >= width || point.Y < 0 || point.Y >= height)
            {
                error = "point_out_of_bounds";
                return false;
            }
        }

        error = null;
        return true;
    }
}

/// <summary>Тип действия над доской (общий для локального и сетевого пути).</summary>
public enum DrawingBoardActionKind
{
    /// <summary>Нанести мазок (рисование или стирание).</summary>
    Stroke,

    /// <summary>Очистить доску целиком.</summary>
    Clear,

    /// <summary>Отменить последний мазок журнала.</summary>
    Undo,
}

/// <summary>Сетевое/локальное действие над доской: мазок, очистка или отмена.</summary>
/// <param name="Kind">Тип действия.</param>
/// <param name="Stroke">Мазок для <see cref="DrawingBoardActionKind.Stroke"/>; иначе <see langword="null"/>.</param>
public sealed record DrawingBoardAction(DrawingBoardActionKind Kind, DrawingStroke? Stroke = null)
{
    /// <summary>Создаёт действие «нанести мазок».</summary>
    /// <param name="stroke">Мазок.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="stroke"/> равен <see langword="null"/>.</exception>
    public static DrawingBoardAction Paint(DrawingStroke stroke)
        => new(DrawingBoardActionKind.Stroke, stroke ?? throw new ArgumentNullException(nameof(stroke)));

    /// <summary>Создаёт действие «очистить доску».</summary>
    public static DrawingBoardAction ClearBoard() => new(DrawingBoardActionKind.Clear);

    /// <summary>Создаёт действие «отменить последний мазок».</summary>
    public static DrawingBoardAction UndoLast() => new(DrawingBoardActionKind.Undo);
}

/// <summary>
/// Компактный строковый кодек действий доски для сетевого протокола (поле <c>action</c>).
/// </summary>
/// <remarks>
/// Формат заморожен и версионируется вместе с <see cref="DrawingBoardRules.SnapshotVersion"/>:
/// <list type="bullet">
/// <item><description>мазок: <c>s|&lt;ink&gt;|x,y|x,y|…</c> (ink 0 — стирание);</description></item>
/// <item><description>очистка: <c>c</c>;</description></item>
/// <item><description>отмена: <c>u</c>.</description></item>
/// </list>
/// Кодек не доверяет входу: длина строки, число точек, диапазоны и границы проверяются и
/// нормализуются до нанесения (хост обязан вызвать <see cref="DrawingStroke.IsValid"/> ещё раз).
/// </remarks>
public static class DrawingBoardActionCodec
{
    /// <summary>Максимальная длина строки действия (защита от мусора в сети).</summary>
    public const int MaxWireLength = 8192;

    /// <summary>Кодирует действие в строку.</summary>
    /// <param name="action">Действие.</param>
    /// <returns>Строка протокола.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="action"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если действие некорректно (мазок без точек и т. п.).</exception>
    public static string Encode(DrawingBoardAction action)
    {
        ArgumentNullException.ThrowIfNull(action);
        switch (action.Kind)
        {
            case DrawingBoardActionKind.Clear:
                return "c";
            case DrawingBoardActionKind.Undo:
                return "u";
            case DrawingBoardActionKind.Stroke:
                DrawingStroke stroke = action.Stroke
                    ?? throw new ArgumentException("Мазок не задан.", nameof(action));
                var builder = new StringBuilder(16 + (stroke.Points.Count * 8));
                builder.Append("s|");
                builder.Append(stroke.InkIndex.ToString(CultureInfo.InvariantCulture));
                for (int i = 0; i < stroke.Points.Count; i++)
                {
                    DrawingBoardPoint point = stroke.Points[i];
                    builder.Append('|');
                    builder.Append(point.X.ToString(CultureInfo.InvariantCulture));
                    builder.Append(',');
                    builder.Append(point.Y.ToString(CultureInfo.InvariantCulture));
                }

                return builder.ToString();
            default:
                throw new ArgumentException("Неизвестный тип действия.", nameof(action));
        }
    }

    /// <summary>
    /// Разбирает строку действия, проверяя длину, формат и границы сетки.
    /// </summary>
    /// <param name="wire">Строка протокола.</param>
    /// <param name="width">Ширина сетки для проверки точек.</param>
    /// <param name="height">Высота сетки для проверки точек.</param>
    /// <param name="action">Разобранное действие или <see langword="null"/>.</param>
    /// <param name="error">Причина отказа или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если действие корректно.</returns>
    public static bool TryDecode(
        string? wire,
        int width,
        int height,
        out DrawingBoardAction? action,
        out string? error)
    {
        action = null;
        if (string.IsNullOrWhiteSpace(wire))
        {
            error = "action_empty";
            return false;
        }

        if (wire.Length > MaxWireLength)
        {
            error = "action_too_long";
            return false;
        }

        string text = wire.Trim();
        if (string.Equals(text, "c", StringComparison.OrdinalIgnoreCase))
        {
            action = DrawingBoardAction.ClearBoard();
            error = null;
            return true;
        }

        if (string.Equals(text, "u", StringComparison.OrdinalIgnoreCase))
        {
            action = DrawingBoardAction.UndoLast();
            error = null;
            return true;
        }

        string[] parts = text.Split('|');
        if (parts.Length < 2 || !string.Equals(parts[0], "s", StringComparison.OrdinalIgnoreCase))
        {
            error = "action_unknown";
            return false;
        }

        if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int ink)
            || !DrawingBoardPalette.IsValidIndex(ink))
        {
            error = "ink_out_of_range";
            return false;
        }

        int pointCount = parts.Length - 2;
        if (pointCount <= 0)
        {
            error = "stroke_empty";
            return false;
        }

        if (pointCount > DrawingBoard.MaxPointsPerStroke)
        {
            error = "stroke_too_long";
            return false;
        }

        var points = new List<DrawingBoardPoint>(pointCount);
        for (int i = 2; i < parts.Length; i++)
        {
            string[] pair = parts[i].Split(',');
            if (pair.Length != 2
                || !int.TryParse(pair[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x)
                || !int.TryParse(pair[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y))
            {
                error = "point_malformed";
                return false;
            }

            if (x < 0 || x >= width || y < 0 || y >= height)
            {
                error = "point_out_of_bounds";
                return false;
            }

            points.Add(new DrawingBoardPoint(x, y));
        }

        action = DrawingBoardAction.Paint(new DrawingStroke(ink, points));
        error = null;
        return true;
    }
}