using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Liquids;

/// <summary>
/// Снимок сетки жидкости для сейва/реплея/сети: границы, все ячейки и ревизия.
/// </summary>
/// <remarks>
/// <para>
/// Снимок — чистые данные без ссылок на солвер: его можно сериализовать, сравнить побайтово
/// и восстановить на другой машине. Порядок ячеек фиксирован разметкой сетки
/// (Y → Z → X), поэтому одинаковое состояние даёт одинаковый массив.
/// </para>
/// <para>
/// Снимок не меняет golden-снимков мира: он живёт внутри своего контейнера и подключается
/// к общему снимку отдельной фазой (AGENT.md §3.2, детерминированный стриминг).
/// </para>
/// </remarks>
public sealed class LiquidGridSnapshot
{
    private readonly LiquidCell[] _cells;

    /// <summary>Создаёт снимок из готового массива ячеек.</summary>
    /// <param name="bounds">Границы сетки, которой принадлежит массив.</param>
    /// <param name="cells">Ячейки в порядке разметки сетки.</param>
    /// <param name="revision">Ревизия состояния на момент снимка.</param>
    /// <exception cref="ArgumentNullException">Если <paramref name="cells"/> равен <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Если число ячеек не совпадает с границами.</exception>
    public LiquidGridSnapshot(LiquidBounds bounds, LiquidCell[] cells, long revision)
    {
        ArgumentNullException.ThrowIfNull(cells);
        if (bounds.IsEmpty)
        {
            throw new ArgumentException("Снимок пустых границ не имеет смысла.", nameof(bounds));
        }

        if (cells.LongLength != bounds.CellCount)
        {
            throw new ArgumentException(
                $"Ожидалось {bounds.CellCount} ячеек, получено {cells.LongLength}.",
                nameof(cells));
        }

        Bounds = bounds;
        _cells = (LiquidCell[])cells.Clone();
        Revision = revision;
    }

    /// <summary>Границы сетки.</summary>
    public LiquidBounds Bounds { get; }

    /// <summary>Ревизия состояния на момент снимка.</summary>
    public long Revision { get; }

    /// <summary>Ячейки в порядке разметки сетки (только чтение).</summary>
    public IReadOnlyList<LiquidCell> Cells => _cells;

    /// <summary>Суммарный объём жидкости в снимке, единиц.</summary>
    public long Volume
    {
        get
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
    }

    /// <summary>Копия массива ячеек (для сериализации адаптером сейвов).</summary>
    public LiquidCell[] ToArray() => (LiquidCell[])_cells.Clone();

    /// <summary>Внутренний массив для восстановления сетки (без копии).</summary>
    internal LiquidCell[] RawCells => _cells;
}