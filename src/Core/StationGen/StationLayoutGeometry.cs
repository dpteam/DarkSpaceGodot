namespace DarkSpace.Core.StationGen;

/// <summary>Геометрические помощники для прямоугольников комнат и дверных проёмов.</summary>
internal static class StationLayoutGeometry
{
    /// <summary>Проверяет, что прямоугольники комнат не пересекаются.</summary>
    public static bool Overlaps(RoomNode a, RoomNode b)
        => a.X < b.X + b.Width
            && b.X < a.X + a.Width
            && a.Y < b.Y + b.Depth
            && b.Y < a.Y + a.Depth;

    /// <summary>
    /// Вычисляет общую стену двух соприкасающихся комнат и координату дверного проёма.
    /// </summary>
    /// <param name="a">Первая комната.</param>
    /// <param name="b">Вторая комната.</param>
    /// <param name="side">Сторона стены комнаты A, ведущая к комнате B.</param>
    /// <param name="cellX">Координата X ячейки проёма.</param>
    /// <param name="cellY">Координата Y ячейки проёма.</param>
    /// <returns>Истина, если комнаты имеют общую стену ненулевой длины.</returns>
    public static bool TryComputeDoor(RoomNode a, RoomNode b, out EdgeSide side, out int cellX, out int cellY)
    {
        side = EdgeSide.Internal;
        cellX = 0;
        cellY = 0;

        int overlapYStart = System.Math.Max(a.Y, b.Y);
        int overlapYEnd = System.Math.Min(a.Y + a.Depth, b.Y + b.Depth);
        int overlapY = overlapYEnd - overlapYStart;
        int overlapXStart = System.Math.Max(a.X, b.X);
        int overlapXEnd = System.Math.Min(a.X + a.Width, b.X + b.Width);
        int overlapX = overlapXEnd - overlapXStart;

        if (overlapY > 0 && a.X + a.Width == b.X)
        {
            side = EdgeSide.East;
            cellX = b.X;
            cellY = overlapYStart + (overlapY / 2);
            return true;
        }

        if (overlapY > 0 && b.X + b.Width == a.X)
        {
            side = EdgeSide.West;
            cellX = a.X;
            cellY = overlapYStart + (overlapY / 2);
            return true;
        }

        if (overlapX > 0 && a.Y + a.Depth == b.Y)
        {
            side = EdgeSide.South;
            cellX = overlapXStart + (overlapX / 2);
            cellY = b.Y;
            return true;
        }

        if (overlapX > 0 && b.Y + b.Depth == a.Y)
        {
            side = EdgeSide.North;
            cellX = overlapXStart + (overlapX / 2);
            cellY = a.Y;
            return true;
        }

        return false;
    }

    /// <summary>Проверяет, что комнаты на одном этаже имеют общую стену.</summary>
    public static bool AreAdjacent(RoomNode a, RoomNode b)
        => TryComputeDoor(a, b, out _, out _, out _);
}
