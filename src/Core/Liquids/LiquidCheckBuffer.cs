using System;
using System.Collections.Generic;

namespace DarkSpace.Core.Liquids;

/// <summary>
/// Кольцевой буфер проверки клеток жидкости — порт <c>LiquidBuffer</c>/<c>checkingLiquid</c>
/// из DarkSpaceXna в 3D-ядро.
/// </summary>
/// <remarks>
/// <para>
/// В прототипе у каждой ячейки был счётчик <c>checkingLiquid</c>: изменённая клетка ставилась в
/// буфер, проверялась через кулдаун и не могла проверяться каждый тик. Здесь та же логика, но
/// состояние лежит вне сетки: очередь индексов в кольце фиксированной ёмкости плюс тик, начиная с
/// которого клетку снова разрешено проверять. Сетка остаётся неизменяемой по составу полей, а
/// снимок мира буфер не тянет (это рабочая очередь солвера, как и незавершённый пакет работы).
/// </para>
/// <para>
/// Правила:
/// <list type="bullet">
/// <item><description>повторная постановка уже стоящей в очереди клетки ничего не делает —
/// дедупликация по индексу, а не линейный поиск;</description></item>
/// <item><description>кулдаун отсчитывается от постановки: клетка готова на тике
/// <c>tick + CooldownTicks</c> (эквивалент счётчика, уменьшаемого раз в тик);</description></item>
/// <item><description>при переполнении вытесняется <b>самая старая</b> клетка (drop oldest): свежая
/// правка важнее давно ждущей; счётчик <see cref="DroppedCount"/> это фиксирует;</description></item>
/// <item><description>за тик забирается не больше бюджета (<see cref="TakeBatch"/>), поэтому
/// проверка порциями не выбивает кадр LowSpec.</description></item>
/// </list>
/// </para>
/// <para>
/// Очередь строго FIFO: самая старая клетка готова не позже остальных, поэтому на кулдаун
/// достаточно смотреть у головы кольца. Порядок и содержимое зависят только от
/// последовательности <see cref="Add(int,int,int,long)"/> и тиков — ни от хеш-таблиц, ни от
/// времени, ни от платформы.
/// </para>
/// <para>
/// Координаты — мировые воксели поверхности: оси <c>X/Z</c> горизонталь, <c>Y</c> вверх. Буфер
/// знает про сетку только границы и разметку индексов (<see cref="LiquidGrid3D"/>), чтобы не
/// хранить тройки координат в горячем кольце.
/// </para>
/// </remarks>
public sealed class LiquidCheckBuffer
{
    /// <summary>Ёмкость по умолчанию, клеток: столько же, сколько посещений солвера за тик.</summary>
    public const int DefaultCapacity = 4096;

    /// <summary>Кулдаун проверки по умолчанию, тиков — как <c>checkingLiquid</c> в прототипе.</summary>
    public const int DefaultCooldownTicks = 64;

    private readonly LiquidGrid3D _grid;
    private readonly int[] _indices;
    private readonly long[] _readyTicks;
    private readonly HashSet<int> _queued = new();

    private int _head;
    private int _count;
    private long _added;
    private long _deduplicated;
    private long _dropped;
    private long _checked;

    /// <summary>Создаёт пустой буфер проверки для сетки.</summary>
    /// <param name="grid">Сетка жидкости: даёт границы и разметку индексов.</param>
    /// <param name="capacity">Ёмкость кольца в клетках (не меньше единицы).</param>
    /// <param name="cooldownTicks">Кулдаун проверки в тиках (0 — проверять сразу).</param>
    /// <exception cref="ArgumentNullException">Если сетка равна <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если ёмкость меньше единицы или кулдаун отрицательный.</exception>
    public LiquidCheckBuffer(
        LiquidGrid3D grid,
        int capacity = DefaultCapacity,
        int cooldownTicks = DefaultCooldownTicks)
    {
        ArgumentNullException.ThrowIfNull(grid);
        if (capacity < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(capacity),
                capacity,
                "Ёмкость буфера должна быть не меньше одной клетки.");
        }

        if (cooldownTicks < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(cooldownTicks),
                cooldownTicks,
                "Кулдаун не может быть отрицательным.");
        }

        _grid = grid;
        _indices = new int[capacity];
        _readyTicks = new long[capacity];
        CooldownTicks = cooldownTicks;
    }

    /// <summary>Сетка, к которой привязаны координаты буфера.</summary>
    public LiquidGrid3D Grid => _grid;

    /// <summary>Ёмкость кольца в клетках.</summary>
    public int Capacity => _indices.Length;

    /// <summary>Кулдаун проверки клетки в тиках.</summary>
    public int CooldownTicks { get; }

    /// <summary>Сколько клеток сейчас ждёт проверки.</summary>
    public int Count => _count;

    /// <summary>Буфер пуст.</summary>
    public bool IsEmpty => _count == 0;

    /// <summary>Сколько клеток поставлено в буфер за всё время (успешных постановок).</summary>
    public long AddedCount => _added;

    /// <summary>Сколько постановок отклонено дедупликацией (клетка уже ждала проверки).</summary>
    public long DeduplicatedCount => _deduplicated;

    /// <summary>Сколько клеток вытеснено переполнением (drop oldest).</summary>
    public long DroppedCount => _dropped;

    /// <summary>Сколько клеток забрано из буфера на проверку.</summary>
    public long CheckedCount => _checked;

    /// <summary>Тик, начиная с которого готова голова очереди (-1, если очередь пуста).</summary>
    public long HeadReadyTick => _count == 0 ? -1 : _readyTicks[_head];

    /// <summary>Сколько тиков осталось ждать голове очереди (0 — можно забирать).</summary>
    /// <param name="tick">Текущий тик симуляции.</param>
    public int HeadRemainingTicks(long tick)
    {
        if (_count == 0)
        {
            return 0;
        }

        long remaining = _readyTicks[_head] - tick;
        return remaining <= 0 ? 0 : (int)remaining;
    }

    /// <summary>Голова очереди готова к проверке на этом тике.</summary>
    /// <param name="tick">Текущий тик симуляции.</param>
    public bool IsReady(long tick) => _count > 0 && tick >= _readyTicks[_head];

    /// <summary>Проверяет, ждёт ли клетка проверки.</summary>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y.</param>
    /// <param name="z">Координата Z.</param>
    public bool Contains(int x, int y, int z)
        => _grid.Contains(x, y, z) && _queued.Contains(_grid.Index(x, y, z));

    /// <summary>
    /// Ставит клетку в очередь проверки с кулдауном.
    /// </summary>
    /// <remarks>
    /// Клетка вне границ игнорируется. Уже стоящая в очереди клетка повторно не добавляется и
    /// кулдаун не сдвигает: очередь остаётся FIFO, а «не чаще кулдауна» гарантируется тем, что
    /// забранная клетка попадёт в буфер снова только после нового изменения.
    /// </remarks>
    /// <param name="x">Координата X.</param>
    /// <param name="y">Координата Y.</param>
    /// <param name="z">Координата Z.</param>
    /// <param name="tick">Текущий тик симуляции.</param>
    /// <returns><see langword="true"/>, если клетка поставлена в очередь.</returns>
    public bool Add(int x, int y, int z, long tick)
    {
        if (!_grid.Contains(x, y, z))
        {
            return false;
        }

        return AddIndex(_grid.Index(x, y, z), tick);
    }

    /// <summary>Готовые клетки (не больше бюджета) в порядке очереди.</summary>
    /// <remarks>
    /// Неготовые клетки остаются в кольце: если голова ещё на кулдауне, метод вернёт 0 и
    /// ничего не потеряет.
    /// </remarks>
    /// <param name="destination">Куда сложить координаты клеток.</param>
    /// <param name="tick">Текущий тик симуляции.</param>
    /// <param name="budget">Сколько клеток максимум забрать за вызов.</param>
    /// <returns>Сколько клеток забрано.</returns>
    public int TakeBatch(Span<(int X, int Y, int Z)> destination, long tick, int budget)
    {
        if (budget <= 0)
        {
            return 0;
        }

        int limit = Math.Min(budget, destination.Length);
        int taken = 0;
        while (taken < limit && TryTakeReady(tick, out int x, out int y, out int z))
        {
            destination[taken] = (x, y, z);
            taken++;
        }

        return taken;
    }

    /// <summary>Забирает одну готовую клетку; координаты мировые.</summary>
    /// <param name="tick">Текущий тик симуляции.</param>
    /// <param name="x">Координата X забранной клетки.</param>
    /// <param name="y">Координата Y забранной клетки.</param>
    /// <param name="z">Координата Z забранной клетки.</param>
    /// <returns><see langword="true"/>, если клетка забрана.</returns>
    public bool TryTakeReady(long tick, out int x, out int y, out int z)
    {
        if (!IsReady(tick))
        {
            x = 0;
            y = 0;
            z = 0;
            return false;
        }

        int index = _indices[_head];
        _queued.Remove(index);
        _head = (_head + 1) % Capacity;
        _count--;
        _checked++;
        _grid.Coordinates(index, out x, out y, out z);
        return true;
    }

    /// <summary>Очищает очередь; счётчики статистики сохраняются.</summary>
    public void Clear()
    {
        _queued.Clear();
        _head = 0;
        _count = 0;
        Array.Clear(_readyTicks, 0, _readyTicks.Length);
    }

    /// <summary>Ставит в очередь индекс плоского массива (без проверки границ).</summary>
    /// <param name="index">Индекс клетки в сетке.</param>
    /// <param name="tick">Текущий тик симуляции.</param>
    /// <returns><see langword="true"/>, если клетка поставлена в очередь.</returns>
    private bool AddIndex(int index, long tick)
    {
        if (!_queued.Add(index))
        {
            _deduplicated++;
            return false;
        }

        if (_count == Capacity)
        {
            // Переполнение: вытесняем самую старую клетку, свежая правка важнее.
            _queued.Remove(_indices[_head]);
            _head = (_head + 1) % Capacity;
            _count--;
            _dropped++;
        }

        int tail = (_head + _count) % Capacity;
        _indices[tail] = index;
        _readyTicks[tail] = tick + CooldownTicks;
        _count++;
        _added++;
        return true;
    }
}