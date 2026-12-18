using System;

namespace DarkSpace.Core.Liquids;

/// <summary>
/// Прямоугольные границы 3D-сетки жидкости (включительные по всем осям).
/// </summary>
/// <remarks>
/// <para>Оси: <c>X/Z</c> — горизонталь, <c>Y</c> — вверх. Мировые координаты ячеек — целые,
/// одна ячейка = один воксель поверхности; преобразование в метры делает представление.</para>
/// <para>Границы неизменяемы и участвуют в снимке мира как данные: сетка не «растёт» на лету,
/// стриминг создаёт новую сетку для нового региона (см. AGENT.md §3.2).</para>
/// </remarks>
public readonly record struct LiquidBounds
{
    /// <summary>Создаёт границы по включительным минимуму и максимуму.</summary>
    /// <param name="minX">Минимальный X.</param>
    /// <param name="minY">Минимальный Y.</param>
    /// <param name="minZ">Минимальный Z.</param>
    /// <param name="maxX">Максимальный X.</param>
    /// <param name="maxY">Максимальный Y.</param>
    /// <param name="maxZ">Максимальный Z.</param>
    public LiquidBounds(int minX, int minY, int minZ, int maxX, int maxY, int maxZ)
    {
        MinX = minX;
        MinY = minY;
        MinZ = minZ;
        MaxX = maxX;
        MaxY = maxY;
        MaxZ = maxZ;
    }

    /// <summary>Пустые границы (ни одной ячейки).</summary>
    public static LiquidBounds Empty => new(0, 0, 0, -1, -1, -1);

    /// <summary>Минимальный X.</summary>
    public int MinX { get; }

    /// <summary>Минимальный Y.</summary>
    public int MinY { get; }

    /// <summary>Минимальный Z.</summary>
    public int MinZ { get; }

    /// <summary>Максимальный X.</summary>
    public int MaxX { get; }

    /// <summary>Максимальный Y.</summary>
    public int MaxY { get; }

    /// <summary>Максимальный Z.</summary>
    public int MaxZ { get; }

    /// <summary>Размер по X (0 для пустых границ).</summary>
    public int SizeX => MaxX < MinX ? 0 : MaxX - MinX + 1;

    /// <summary>Размер по Y (0 для пустых границ).</summary>
    public int SizeY => MaxY < MinY ? 0 : MaxY - MinY + 1;

    /// <summary>Размер по Z (0 для пустых границ).</summary>
    public int SizeZ => MaxZ < MinZ ? 0 : MaxZ - MinZ + 1;

    /// <summary>Границы не содержат ни одной ячейки.</summary>
    public bool IsEmpty => SizeX == 0 || SizeY == 0 || SizeZ == 0;

    /// <summary>Общее число ячеек в границах.</summary>
    public long CellCount => (long)SizeX * SizeY * SizeZ;

    /// <summary>Создаёт границы по минимуму и размерам (удобно для чанков).</summary>
    /// <param name="minX">Минимальный X.</param>
    /// <param name="minY">Минимальный Y.</param>
    /// <param name="minZ">Минимальный Z.</param>
    /// <param name="sizeX">Размер по X (не меньше 1).</param>
    /// <param name="sizeY">Размер по Y (не меньше 1).</param>
    /// <param name="sizeZ">Размер по Z (не меньше 1).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если любой размер меньше единицы.</exception>
    public static LiquidBounds Create(int minX, int minY, int minZ, int sizeX, int sizeY, int sizeZ)
    {
        if (sizeX < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(sizeX), sizeX, "Размер по X должен быть не меньше 1.");
        }

        if (sizeY < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(sizeY), sizeY, "Размер по Y должен быть не меньше 1.");
        }

        if (sizeZ < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(sizeZ), sizeZ, "Размер по Z должен быть не меньше 1.");
        }

        return new LiquidBounds(minX, minY, minZ, minX + sizeX - 1, minY + sizeY - 1, minZ + sizeZ - 1);
    }

    /// <summary>Проверяет попадание целых координат ячейки в границы.</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y.</param>
    /// <param name="z">Координата Z.</param>
    public bool Contains(int x, int y, int z)
        => x >= MinX && x <= MaxX && y >= MinY && y <= MaxY && z >= MinZ && z <= MaxZ;

    /// <summary>Границы, расширенные на <paramref name="radius"/> ячеек по всем осям.</summary>
    /// <param name="radius">Радиус расширения (может быть отрицательным для сжатия).</param>
    public LiquidBounds Expand(int radius)
        => new(MinX - radius, MinY - radius, MinZ - radius, MaxX + radius, MaxY + radius, MaxZ + radius);

    /// <summary>Пересечение границ; если пересечения нет — пустые границы.</summary>
    /// <param name="other">Другие границы.</param>
    public LiquidBounds Intersect(LiquidBounds other)
    {
        int minX = Math.Max(MinX, other.MinX);
        int minY = Math.Max(MinY, other.MinY);
        int minZ = Math.Max(MinZ, other.MinZ);
        int maxX = Math.Min(MaxX, other.MaxX);
        int maxY = Math.Min(MaxY, other.MaxY);
        int maxZ = Math.Min(MaxZ, other.MaxZ);
        return maxX < minX || maxY < minY || maxZ < minZ
            ? new LiquidBounds(0, 0, 0, -1, -1, -1)
            : new LiquidBounds(minX, minY, minZ, maxX, maxY, maxZ);
    }

    /// <summary>Объединение границ (пустые границы игнорируются).</summary>
    /// <param name="other">Другие границы.</param>
    public LiquidBounds Union(LiquidBounds other)
    {
        if (IsEmpty)
        {
            return other;
        }

        if (other.IsEmpty)
        {
            return this;
        }

        return new LiquidBounds(
            Math.Min(MinX, other.MinX),
            Math.Min(MinY, other.MinY),
            Math.Min(MinZ, other.MinZ),
            Math.Max(MaxX, other.MaxX),
            Math.Max(MaxY, other.MaxY),
            Math.Max(MaxZ, other.MaxZ));
    }
}