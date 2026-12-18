using System;
using System.Collections.Generic;
using System.Text;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Social.DrawingBoard;

/// <summary>
/// Детерминированная сетка рисунка стенной доски: клетки палитры, журнал мазков, ревизия.
/// </summary>
/// <remarks>
/// <para>
/// Класс не знает ни о Godot, ни о времени: мазки растеризуются линией Брезенхема, отмена
/// восстанавливает клетки пересчётом журнала, а снимок зависит только от содержимого.
/// Одинаковая последовательность мазков всегда даёт одинаковые клетки, хеш и ревизию.
/// </para>
/// <para>
/// Журнал ограничен <see cref="MaxRetainedStrokes"/>: при переполнении старые мазки «запекаются»
/// в базовый слой (<c>baseCells</c>), поэтому отмена не теряет уже нарисованное.
/// </para>
/// </remarks>
public sealed class DrawingBoard
{
    /// <summary>Ширина доски по умолчанию (клетки).</summary>
    public const int DefaultWidth = 48;

    /// <summary>Высота доски по умолчанию (клетки).</summary>
    public const int DefaultHeight = 32;

    /// <summary>Минимальная сторона сетки (клетки).</summary>
    public const int MinSize = 8;

    /// <summary>Максимальная ширина сетки (клетки).</summary>
    public const int MaxWidth = 96;

    /// <summary>Максимальная высота сетки (клетки).</summary>
    public const int MaxHeight = 64;

    /// <summary>Сколько мазков журнал хранит для отмены.</summary>
    public const int MaxRetainedStrokes = 512;

    /// <summary>Максимум точек в одном мазке (защита от гигантских сетевых действий).</summary>
    public const int MaxPointsPerStroke = 256;

    /// <summary>
    /// Потолок ревизии: ревизия насыщается, а не переполняется. Снимок с отрицательной ревизией
    /// считается битым (<see cref="DrawingBoardSnapshot.IsValid"/>), поэтому переход через
    /// <see cref="int.MaxValue"/> сделал бы состояние хоста невалидным навсегда.
    /// </summary>
    public const int MaxRevision = int.MaxValue;

    private readonly byte[] _cells;
    private readonly byte[] _baseCells;
    private readonly List<DrawingStroke> _strokes = new(MaxRetainedStrokes);
    private int _revision;
    private int _inkedCells;

    /// <summary>Создаёт пустую доску заданного размера.</summary>
    /// <param name="width">Ширина 8..96 (по умолчанию <see cref="DefaultWidth"/>).</param>
    /// <param name="height">Высота 8..64 (по умолчанию <see cref="DefaultHeight"/>).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если стороны вне допустимого диапазона.</exception>
    public DrawingBoard(int width = DefaultWidth, int height = DefaultHeight)
    {
        if (width < MinSize || width > MaxWidth)
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, $"Ширина доски должна быть в диапазоне {MinSize}..{MaxWidth}.");
        }

        if (height < MinSize || height > MaxHeight)
        {
            throw new ArgumentOutOfRangeException(nameof(height), height, $"Высота доски должна быть в диапазоне {MinSize}..{MaxHeight}.");
        }

        Width = width;
        Height = height;
        _cells = new byte[width * height];
        _baseCells = new byte[width * height];
    }

    /// <summary>Ширина сетки в клетках.</summary>
    public int Width { get; }

    /// <summary>Высота сетки в клетках.</summary>
    public int Height { get; }

    /// <summary>Текущая ревизия: растёт на каждый принятый мазок, отмену и очистку.</summary>
    public int Revision => _revision;

    /// <summary>Число мазков в журнале отмены.</summary>
    public int StrokeCount => _strokes.Count;

    /// <summary>Число непустых клеток.</summary>
    public int InkedCells => _inkedCells;

    /// <summary>Доска пуста (ни одной непустой клетки).</summary>
    public bool IsEmpty => _inkedCells == 0;

    /// <summary>Журнал мазков после базового слоя (только чтение).</summary>
    public IReadOnlyList<DrawingStroke> Strokes => _strokes;

    /// <summary>Клетка палитры по координатам.</summary>
    /// <param name="x">Столбец 0..Width−1.</param>
    /// <param name="y">Строка 0..Height−1.</param>
    /// <returns>Индекс палитры 0..15.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Если координаты вне сетки.</exception>
    public byte CellAt(int x, int y)
    {
        if (x < 0 || x >= Width || y < 0 || y >= Height)
        {
            throw new ArgumentOutOfRangeException(nameof(x), x, "Координата клетки вне сетки доски.");
        }

        return _cells[(y * Width) + x];
    }

    /// <summary>Строка клеток без разделителей (символы палитры).</summary>
    public string RowsText
    {
        get
        {
            var builder = new StringBuilder(_cells.Length);
            for (int i = 0; i < _cells.Length; i++)
            {
                builder.Append(DrawingBoardPalette.CharFor(_cells[i]));
            }

            return builder.ToString();
        }
    }

    /// <summary>FNV-1a хеш содержимого (одинаковый рисунок — одинаковый хеш).</summary>
    public ulong ContentHash => SeedHelper.FromString(RowsText);

    /// <summary>
    /// Наносит мазок: проверяет палитру/границы, растеризует ломаную и увеличивает ревизию.
    /// </summary>
    /// <param name="stroke">Мазок.</param>
    /// <param name="error">Причина отказа или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если мазок принят.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="stroke"/> равен <see langword="null"/>.</exception>
    public bool TryApplyStroke(DrawingStroke stroke, out string? error)
    {
        ArgumentNullException.ThrowIfNull(stroke);
        if (!stroke.IsValid(Width, Height, out error))
        {
            return false;
        }

        RasterizeInto(_cells, stroke);
        _strokes.Add(stroke);
        TrimJournal();
        AdvanceRevision();
        error = null;
        return true;
    }

    /// <summary>
    /// Отменяет последний мазок журнала и пересчитывает клетки из базового слоя.
    /// </summary>
    /// <param name="error">Причина отказа или <see langword="null"/>.</param>
    /// <returns><see langword="false"/>, если отменять нечего.</returns>
    public bool TryUndo(out string? error)
    {
        if (_strokes.Count == 0)
        {
            error = "nothing_to_undo";
            return false;
        }

        _strokes.RemoveAt(_strokes.Count - 1);
        RecalculateCells();
        AdvanceRevision();
        error = null;
        return true;
    }

    /// <summary>Очищает доску целиком и увеличивает ревизию (журнал и базовый слой стираются).</summary>
    public void Clear()
    {
        Array.Clear(_cells, 0, _cells.Length);
        Array.Clear(_baseCells, 0, _baseCells.Length);
        _strokes.Clear();
        _inkedCells = 0;
        AdvanceRevision();
    }

    /// <summary>Создаёт снимок текущего состояния.</summary>
    /// <param name="lastAuthorId">PlayerId автора последнего мазка (0 — неизвестно).</param>
    /// <returns>Снимок для UI и сети.</returns>
    public DrawingBoardSnapshot Capture(int lastAuthorId = 0)
    {
        string rows = RowsText;
        int author = lastAuthorId;
        if (author == 0 && _strokes.Count > 0)
        {
            author = _strokes[^1].AuthorId;
        }

        return new DrawingBoardSnapshot(
            DrawingBoardRules.SnapshotVersion,
            Width,
            Height,
            _revision,
            _strokes.Count,
            rows,
            SeedHelper.FromString(rows),
            author);
    }

    /// <summary>
    /// Применяет проверенный снимок (хост-авторитетное состояние) вместо текущего содержимого.
    /// Журнал мазков после этого пуст: отмену выполняет только хост.
    /// </summary>
    /// <param name="snapshot">Снимок.</param>
    /// <param name="error">Причина отказа или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если снимок принят.</returns>
    /// <exception cref="ArgumentNullException">Если <paramref name="snapshot"/> равен <see langword="null"/>.</exception>
    public bool TryAdoptSnapshot(DrawingBoardSnapshot snapshot, out string? error)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!snapshot.IsValid(out error))
        {
            return false;
        }

        if (snapshot.Width != Width || snapshot.Height != Height)
        {
            error = "size_mismatch";
            return false;
        }

        for (int i = 0; i < _cells.Length; i++)
        {
            int index = DrawingBoardPalette.IndexOf(snapshot.Rows[i]);
            _cells[i] = (byte)index;
        }

        Array.Copy(_cells, _baseCells, _cells.Length);
        _strokes.Clear();
        _inkedCells = 0;
        for (int i = 0; i < _cells.Length; i++)
        {
            if (_cells[i] != DrawingBoardPalette.EmptyIndex)
            {
                _inkedCells++;
            }
        }

        _revision = Math.Clamp(snapshot.Revision, 0, MaxRevision);
        error = null;
        return true;
    }

    /// <summary>Восстанавливает доску из снимка (в т. ч. другого размера).</summary>
    /// <param name="snapshot">Снимок.</param>
    /// <param name="board">Восстановленная доска или <see langword="null"/>.</param>
    /// <param name="error">Причина отказа или <see langword="null"/>.</param>
    /// <returns><see langword="true"/>, если снимок корректен.</returns>
    public static bool TryFromSnapshot(
        DrawingBoardSnapshot? snapshot,
        out DrawingBoard? board,
        out string? error)
    {
        board = null;
        if (snapshot is null)
        {
            error = "snapshot_missing";
            return false;
        }

        if (!snapshot.IsValid(out error))
        {
            return false;
        }

        var created = new DrawingBoard(snapshot.Width, snapshot.Height);
        if (!created.TryAdoptSnapshot(snapshot, out error))
        {
            return false;
        }

        board = created;
        error = null;
        return true;
    }

    /// <summary>Сериализует текущее состояние в JSON-документ.</summary>
    /// <returns>JSON-строка снимка.</returns>
    public string ToJson() => Capture().ToJson();

    /// <summary>
    /// Увеличивает ревизию на единицу, насыщаясь на <see cref="MaxRevision"/>: переполнение в
    /// отрицательное значение сделало бы снимок доски невалидным (см. <see cref="DrawingBoardSnapshot.IsValid"/>).
    /// </summary>
    private void AdvanceRevision()
    {
        if (_revision < MaxRevision)
        {
            _revision++;
        }
    }

    private void RecalculateCells()
    {
        Array.Copy(_baseCells, _cells, _cells.Length);
        for (int i = 0; i < _strokes.Count; i++)
        {
            RasterizeInto(_cells, _strokes[i]);
        }

        _inkedCells = 0;
        for (int i = 0; i < _cells.Length; i++)
        {
            if (_cells[i] != DrawingBoardPalette.EmptyIndex)
            {
                _inkedCells++;
            }
        }
    }

    private void TrimJournal()
    {
        if (_strokes.Count <= MaxRetainedStrokes)
        {
            return;
        }

        int cut = _strokes.Count - MaxRetainedStrokes;
        for (int i = 0; i < cut; i++)
        {
            RasterizeInto(_baseCells, _strokes[i]);
        }

        _strokes.RemoveRange(0, cut);
    }

    private void RasterizeInto(byte[] target, DrawingStroke stroke)
    {
        int ink = stroke.InkIndex;
        IReadOnlyList<DrawingBoardPoint> points = stroke.Points;
        if (points.Count == 1)
        {
            SetCell(target, points[0].X, points[0].Y, ink);
            return;
        }

        for (int i = 1; i < points.Count; i++)
        {
            DrawLine(target, points[i - 1].X, points[i - 1].Y, points[i].X, points[i].Y, ink);
        }
    }

    private void DrawLine(byte[] target, int x0, int y0, int x1, int y1, int ink)
    {
        int dx = Math.Abs(x1 - x0);
        int dy = -Math.Abs(y1 - y0);
        int stepX = x0 < x1 ? 1 : -1;
        int stepY = y0 < y1 ? 1 : -1;
        int error = dx + dy;
        while (true)
        {
            SetCell(target, x0, y0, ink);
            if (x0 == x1 && y0 == y1)
            {
                return;
            }

            int doubled = 2 * error;
            if (doubled >= dy)
            {
                error += dy;
                x0 += stepX;
            }

            if (doubled <= dx)
            {
                error += dx;
                y0 += stepY;
            }
        }
    }

    private void SetCell(byte[] target, int x, int y, int ink)
    {
        int offset = (y * Width) + x;
        byte previous = target[offset];
        byte next = (byte)ink;
        if (previous == next)
        {
            return;
        }

        target[offset] = next;
        if (ReferenceEquals(target, _cells))
        {
            if (previous == DrawingBoardPalette.EmptyIndex && next != DrawingBoardPalette.EmptyIndex)
            {
                _inkedCells++;
            }
            else if (previous != DrawingBoardPalette.EmptyIndex && next == DrawingBoardPalette.EmptyIndex)
            {
                _inkedCells--;
            }
        }
    }
}