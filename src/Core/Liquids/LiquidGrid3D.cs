using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Liquids;

/// <summary>
/// Детерминированная 3D-сетка жидкости: оси X/Z горизонталь, Y вверх.
/// </summary>
/// <remarks>
/// <para>
/// Порт 2D-сетки <c>FlowingLiquidAgent</c> (DarkSpaceCpp) на объём. Ячейки лежат в плоском массиве
/// с фиксированной разметкой (Y → Z → X), поэтому обход и снимок не зависят от платформы.
/// </para>
/// <para>
/// Главная производительная особенность — <b>грязный набор</b>: сетка помнит только индексы
/// изменённых ячеек, и солвер обходит их, а не весь мир. Любая запись, реально изменившая ячейку,
/// увеличивает <see cref="Revision"/> и добавляет индекс в набор; повторная запись того же значения
/// ничего не делает (иначе грязный набор никогда не пустел бы).
/// </para>
/// <para>
/// Вне границ чтение возвращает <see cref="LiquidCell.Empty"/> (мир за пределами чанка — «воздух»),
/// запись вне границ — ошибка вызывающего кода.
/// </para>
/// </remarks>
public sealed class LiquidGrid3D
{
    private readonly LiquidCell[] _cells;
    private readonly HashSet<int> _dirty = new();
    private readonly int _sizeX;
    private readonly int _sizeZ;
    private readonly int _strideY;

    /// <summary>Создаёт пустую сетку в заданных границах.</summary>
    /// <param name="bounds">Границы сетки (не пустые).</param>
    /// <exception cref="ArgumentException">Если границы пусты или слишком велики для одного массива.</exception>
    public LiquidGrid3D(LiquidBounds bounds)
    {
        if (bounds.IsEmpty)
        {
            throw new ArgumentException("Границы сетки жидкости не должны быть пустыми.", nameof(bounds));
        }

        if (bounds.CellCount > int.MaxValue)
        {
            throw new ArgumentException("Сетка жидкости слишком велика для одного массива.", nameof(bounds));
        }

        Bounds = bounds;
        _sizeX = bounds.SizeX;
        _sizeZ = bounds.SizeZ;
        _strideY = _sizeX * _sizeZ;
        _cells = new LiquidCell[(int)bounds.CellCount];
    }

    /// <summary>Границы сетки.</summary>
    public LiquidBounds Bounds { get; }

    /// <summary>Число ячеек в сетке.</summary>
    public int CellCount => _cells.Length;

    /// <summary>Ревизия состояния: растёт при каждом фактическом изменении ячейки.</summary>
    public long Revision { get; private set; }

    /// <summary>Сколько ячеек ждут обработки в грязном наборе.</summary>
    public int DirtyCount => _dirty.Count;

    /// <summary>Проверяет попадание координат в сетку.</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y.</param>
    /// <param name="z">Координата Z.</param>
    public bool Contains(int x, int y, int z) => Bounds.Contains(x, y, z);

    /// <summary>Читает ячейку; вне границ — <see cref="LiquidCell.Empty"/>.</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y.</param>
    /// <param name="z">Координата Z.</param>
    public LiquidCell Read(int x, int y, int z)
    {
        if (!Bounds.Contains(x, y, z))
        {
            return LiquidCell.Empty;
        }

        return _cells[Index(x, y, z)];
    }

    /// <summary>Пытается прочитать ячейку в границах сетки.</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y.</param>
    /// <param name="z">Координата Z.</param>
    /// <param name="cell">Ячейка, если координаты внутри сетки.</param>
    public bool TryRead(int x, int y, int z, out LiquidCell cell)
    {
        if (!Bounds.Contains(x, y, z))
        {
            cell = LiquidCell.Empty;
            return false;
        }

        cell = _cells[Index(x, y, z)];
        return true;
    }

    /// <summary>Записывает ячейку и помечает её грязной, если значение изменилось.</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y.</param>
    /// <param name="z">Координата Z.</param>
    /// <param name="cell">Новое состояние ячейки.</param>
    /// <exception cref="ArgumentOutOfRangeException">Если координаты вне границ сетки.</exception>
    public void Write(int x, int y, int z, LiquidCell cell)
    {
        if (!Bounds.Contains(x, y, z))
        {
            throw new ArgumentOutOfRangeException(
                nameof(x),
                $"Ячейка ({x}; {y}; {z}) вне границ сетки {Bounds}.");
        }

        SetCell(Index(x, y, z), cell);
    }

    /// <summary>Уровень жидкости в точке; вне границ и для блоков — 0.</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y.</param>
    /// <param name="z">Координата Z.</param>
    public ushort LevelAt(int x, int y, int z) => Read(x, y, z).Level;

    /// <summary>Жидкость в точке; вне границ — <see cref="LiquidId.None"/>.</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y.</param>
    /// <param name="z">Координата Z.</param>
    public LiquidId LiquidAt(int x, int y, int z) => Read(x, y, z).LiquidId;

    /// <summary>Помечает ячейку грязной для следующего тика; вне границ — игнорируется.</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y.</param>
    /// <param name="z">Координата Z.</param>
    public void MarkDirty(int x, int y, int z)
    {
        if (Bounds.Contains(x, y, z))
        {
            _dirty.Add(Index(x, y, z));
        }
    }

    /// <summary>Проверяет, ждёт ли ячейка обработки.</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y.</param>
    /// <param name="z">Координата Z.</param>
    public bool IsDirty(int x, int y, int z)
        => Bounds.Contains(x, y, z) && _dirty.Contains(Index(x, y, z));

    /// <summary>Помечает грязной всю сетку (после загрузки региона или правки мира).</summary>
    public void MarkAllDirty()
    {
        for (int index = 0; index < _cells.Length; index++)
        {
            if (_cells[index].IsLiquid || _cells[index].Ocean)
            {
                _dirty.Add(index);
            }
        }
    }

    /// <summary>Суммарный объём жидкости в сетке, единиц.</summary>
    public long TotalVolume()
    {
        long total = 0;
        foreach (LiquidCell cell in _cells)
        {
            if (cell.IsLiquid)
            {
                total += cell.Level;
            }
        }

        return total;
    }

    /// <summary>Делает снимок состояния (глубокая копия ячеек и ревизии).</summary>
    public LiquidGridSnapshot CreateSnapshot() => new(Bounds, _cells, Revision);

    /// <summary>Восстанавливает состояние из снимка и помечает всю сетку грязной.</summary>
    /// <param name="snapshot">Снимок с теми же границами.</param>
    /// <exception cref="ArgumentNullException">Если снимок равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если границы или размер снимка не совпадают.</exception>
    public void Restore(LiquidGridSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.Bounds != Bounds)
        {
            throw new ArgumentException($"Границы снимка {snapshot.Bounds} не совпадают с сеткой {Bounds}.", nameof(snapshot));
        }

        LiquidCell[] source = snapshot.RawCells;
        if (source.Length != _cells.Length)
        {
            throw new ArgumentException("Число ячеек снимка не совпадает с сеткой.", nameof(snapshot));
        }

        Array.Copy(source, _cells, _cells.Length);
        Revision = snapshot.Revision;
        _dirty.Clear();
        MarkAllDirty();
    }

    /// <summary>Индекс ячейки в плоском массиве.</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y.</param>
    /// <param name="z">Координата Z.</param>
    internal int Index(int x, int y, int z)
        => ((y - Bounds.MinY) * _sizeZ * _sizeX) + ((z - Bounds.MinZ) * _sizeX) + (x - Bounds.MinX);

    /// <summary>Ячейка по индексу плоского массива.</summary>
    /// <param name="index">Индекс ячейки.</param>
    internal LiquidCell CellAt(int index) => _cells[index];

    /// <summary>Записывает ячейку по индексу; возвращает true, если значение изменилось.</summary>
    /// <param name="index">Индекс ячейки.</param>
    /// <param name="cell">Новое состояние.</param>
    internal bool SetCell(int index, LiquidCell cell)
    {
        if (_cells[index].Equals(cell))
        {
            return false;
        }

        _cells[index] = cell;
        Revision++;
        _dirty.Add(index);
        return true;
    }

    /// <summary>Забирает грязный набор в отсортированном по возрастанию индекса виде и очищает его.</summary>
    /// <param name="count">Число индексов в результате.</param>
    /// <returns>Массив индексов (может быть длиннее <paramref name="count"/>).</returns>
    internal int[] TakeDirtyIndices(out int count)
    {
        count = _dirty.Count;
        if (count == 0)
        {
            return [];
        }

        var list = new List<int>(count);
        list.AddRange(_dirty);
        _dirty.Clear();
        list.Sort();
        return list.ToArray();
    }

    /// <summary>Помечает ячейку грязной по индексу плоского массива.</summary>
    /// <param name="index">Индекс ячейки.</param>
    internal void MarkDirtyIndex(int index) => _dirty.Add(index);

    /// <summary>Координаты ячейки по индексу плоского массива.</summary>
    /// <param name="index">Индекс ячейки.</param>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y.</param>
    /// <param name="z">Координата Z.</param>
    internal void Coordinates(int index, out int x, out int y, out int z)
    {
        int perLayer = _strideY;
        y = Bounds.MinY + (index / perLayer);
        int rest = index % perLayer;
        z = Bounds.MinZ + (rest / _sizeX);
        x = Bounds.MinX + (rest % _sizeX);
    }

    /// <summary>Страйд по Y (число ячеек в горизонтальном слое).</summary>
    internal int LayerStride => _strideY;

    /// <summary>Сдвиг по Z в плоском индексе.</summary>
    internal int RowStride => _sizeX;
}