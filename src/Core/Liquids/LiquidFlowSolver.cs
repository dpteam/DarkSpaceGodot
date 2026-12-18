using System;
using System.Collections.Generic;
using DarkSpace.Core.Utils;

namespace DarkSpace.Core.Liquids;

/// <summary>
/// Детерминированный 3D-солвер течения жидкости: вниз → вверх → в стороны, с давлением,
/// испарением, океанами и образованием блоков.
/// </summary>
/// <remarks>
/// <para>
/// Порт <c>FlowingLiquidAgent</c> (DarkSpaceCpp) с 2D на объём. Порядок обработки жёстко
/// зафиксирован и не зависит от хеш-таблиц, времени и платформы:
/// </para>
/// <list type="number">
/// <item><description>взять грязный набор сетки и отсортировать по индексу (Y → Z → X) — это
/// <b>пакет</b> работы;</description></item>
/// <item><description>перетоки вниз — обход пакета сверху вниз (сначала верхние слои, чтобы столб
/// успевал стечь);</description></item>
/// <item><description>перетоки вверх под давлением — обход снизу вверх;</description></item>
/// <item><description>горизонтальное растекание — обход снизу вверх, у каждой ячейки четыре соседа,
/// начиная с предпочтительного направления (<see cref="PreferredSide"/>) и далее по фиксированному
/// кругу восток → юг → запад → север;</description></item>
/// <item><description>источники (океан/Endless), затем старение: испарение, окаменение, отсечение
/// тривиальных капель — только по ячейкам, обработанным в этом тике.</description></item>
/// </list>
/// <para>
/// Пакет работы переживает тик: бюджет ограничивает число посещений на каждую фазу, курсоры фаз
/// продвигаются по пакету и на следующем тике продолжают с того же места — поэтому тяжёлый регион
/// не «заедает», нагрузка на кадр постоянна, а симуляция не блокирует поток. Пакет собирается
/// только из грязных ячеек, а не обходом всего мира.
/// </para>
/// <para>
/// Незавершённый пакет — это внутреннее состояние солвера, а не мира: снимок сетки его не содержит.
/// После восстановления работа начнётся с изменённых ячеек, что детерминировано, но может занять
/// на тик-два больше (см. TODO: [TECH] в конце класса).
/// </para>
/// <para>
/// Повторная проверка клеток идёт через <see cref="CheckBuffer"/> — порт <c>checkingLiquid</c> из
/// DarkSpaceXna: изменённая клетка и её соседи встают в кольцевую очередь с кулдауном
/// (<see cref="LiquidCheckBuffer.DefaultCooldownTicks"/> тиков) и возвращаются в грязный набор
/// порциями. Поэтому устоявшаяся лужа не пересчитывается каждый тик, а свежая правка мира всё
/// равно доживает до проверки. Грязный набор при этом остаётся основным списком работы: буфер
/// только откладывает повтор.
/// </para>
/// <para>
/// Формулы перетоков (адаптация прототипа):
/// <list type="bullet">
/// <item><description>вниз: <c>min(Level, свободное место, DownUnits)</c> — в обычную ячейку
/// наливаем до <c>Full</c>, в переполненную давим до <c>Max</c>;</description></item>
/// <item><description>вверх: при <c>Level &gt; OverflowFull</c> напор равен
/// <c>1 + (Level - OverflowFull - 1) * PressurePerLevel</c> плюс <c>OceanPressure</c> у океана,
/// но не больше <c>UpUnits</c> и свободного места до <c>Max</c>;</description></item>
/// <item><description>в сторону: <c>min((Level - LevelSide) / 2, SideUnits, свободное место)</c> —
/// ячейки выравниваются по уровню, а не переливаются целиком;</description></item>
/// <item><description>источники: океан и <c>Endless</c> доливаются до <c>Full</c> каждый тик.</description></item>
/// </list>
/// </para>
/// <para>
/// Солвер не потокобезопасен: один экземпляр — один поток тика. Взаимодействие с миром — только
/// через <see cref="ILiquidWorldSink"/>, без Godot и без прямых правок сцены.
/// </para>
/// </remarks>
public sealed class LiquidFlowSolver
{
    /// <summary>Бюджет посещений ячеек на каждую фазу тика по умолчанию (LowSpec-профиль).</summary>
    public const int DefaultCellBudgetPerTick = 4096;

    /// <summary>Бюджет разбора буфера проверки за тик по умолчанию (LowSpec-профиль).</summary>
    public const int DefaultCheckBudgetPerTick = 64;

    /// <summary>Предел кеша предпочтительных направлений (ячеек), чтобы кеш не рос бесконечно.</summary>
    private const int PreferredCacheLimit = 4096;

    private const ulong GoldenGamma = 0x9E3779B97F4A7C15UL;
    private const ulong Mix1 = 0xBF58476D1CE4E5B9UL;
    private const ulong Mix2 = 0x94D049BB133111EBUL;

    /// <summary>Масштаб для приведения старших 53 бит хеша к [0; 1).</summary>
    private const double UnitScale = 1.0 / 9007199254740992.0;

    /// <summary>Соль для броска испарения.</summary>
    private const ulong EvaporationSalt = 0x4556_4150_4F52_0001UL;

    /// <summary>Соль для броска окаменения.</summary>
    private const ulong PetrifySalt = 0x5045_5452_4946_0002UL;

    private static readonly int[] SideDx = [1, 0, -1, 0];
    private static readonly int[] SideDz = [0, 1, 0, -1];

    private readonly LiquidGrid3D _grid;
    private readonly LiquidCatalog _catalog;
    private readonly ILiquidWorldSink _sink;
    private readonly ulong _seed;
    private readonly Dictionary<int, LiquidSide> _preferred = new();

    /// <summary>Кольцевая очередь повторной проверки клеток (порт <c>checkingLiquid</c>).</summary>
    private readonly LiquidCheckBuffer _checks;

    /// <summary>Буфер под забранные из очереди координаты: без аллокаций в горячем цикле.</summary>
    private (int X, int Y, int Z)[] _checkScratch = [];

    /// <summary>Пакет работы: отсортированные индексы ячеек, которые надо обработать.</summary>
    private int[] _batch = [];

    /// <summary>Сколько ячеек в текущем пакете.</summary>
    private int _batchCount;

    /// <summary>Курсор фазы «вниз» (идёт от конца пакета к началу; -1 — фаза закончена).</summary>
    private int _downCursor = -1;

    /// <summary>Курсор фазы «вверх».</summary>
    private int _upCursor;

    /// <summary>Курсор фазы «в стороны».</summary>
    private int _sideCursor;

    /// <summary>Ячейки, обработанные в текущем тике (для источников и старения без повторов).</summary>
    private int[] _tickCells = [];

    /// <summary>Набор тех же ячеек для дедупликации без линейного поиска.</summary>
    private readonly HashSet<int> _tickCellSet = new();

    private int _tickCellCount;

    private long _tick;
    private int _budget;
    private int _visited;
    private int _moved;
    private int _sourced;
    private int _evaporated;
    private int _reacted;
    private int _blocks;
    private int _rechecked;
    private bool _exhausted;
    private LiquidBounds _changed = LiquidBounds.Empty;

    /// <summary>Создаёт солвер для сетки и каталога жидкостей.</summary>
    /// <param name="grid">Сетка жидкости (владелец — мир, солвер её не создаёт).</param>
    /// <param name="catalog">Каталог настроек и взаимодействий.</param>
    /// <param name="seed">Сид предпочтительных направлений и бросков (испарение, блоки).</param>
    /// <param name="sink">Приёмник изменений мира; по умолчанию — пустой.</param>
    /// <param name="cellBudgetPerTick">Бюджет посещений ячеек на каждую фазу тика (не меньше 1).</param>
    /// <param name="checkBudgetPerTick">Бюджет разбора буфера проверки за тик (не меньше 1).</param>
    /// <param name="checkBufferCapacity">Ёмкость кольцевого буфера проверки (не меньше 1).</param>
    /// <exception cref="ArgumentNullException">Если сетка или каталог равны <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Если бюджет или ёмкость меньше единицы.</exception>
    public LiquidFlowSolver(
        LiquidGrid3D grid,
        LiquidCatalog catalog,
        ulong seed,
        ILiquidWorldSink? sink = null,
        int cellBudgetPerTick = DefaultCellBudgetPerTick,
        int checkBudgetPerTick = DefaultCheckBudgetPerTick,
        int checkBufferCapacity = LiquidCheckBuffer.DefaultCapacity)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(catalog);
        if (cellBudgetPerTick < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(cellBudgetPerTick),
                cellBudgetPerTick,
                "Бюджет должен быть не меньше одной ячейки на фазу.");
        }

        if (checkBudgetPerTick < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(checkBudgetPerTick),
                checkBudgetPerTick,
                "Бюджет проверки должен быть не меньше одной клетки за тик.");
        }

        _grid = grid;
        _catalog = catalog;
        _seed = seed;
        _sink = sink ?? NullLiquidWorldSink.Instance;
        CellBudgetPerTick = cellBudgetPerTick;
        CheckBudgetPerTick = checkBudgetPerTick;
        _checks = new LiquidCheckBuffer(grid, checkBufferCapacity);
    }

    /// <summary>Сетка, которой владеет солвер.</summary>
    public LiquidGrid3D Grid => _grid;

    /// <summary>Каталог жидкостей.</summary>
    public LiquidCatalog Catalog => _catalog;

    /// <summary>Сид предпочтительных направлений и вероятностных бросков.</summary>
    public ulong Seed => _seed;

    /// <summary>Бюджет посещений ячеек на каждую фазу тика.</summary>
    public int CellBudgetPerTick { get; }

    /// <summary>Бюджет разбора кольцевого буфера проверки за тик.</summary>
    public int CheckBudgetPerTick { get; }

    /// <summary>Кольцевая очередь повторной проверки изменённых клеток и их соседей.</summary>
    public LiquidCheckBuffer CheckBuffer => _checks;

    /// <summary>Сколько клеток ждёт повторной проверки (не путать с <see cref="PendingWork"/>).</summary>
    public int PendingChecks => _checks.Count;

    /// <summary>Номер следующего тика (нумерация с нуля).</summary>
    public long Tick => _tick;

    /// <summary>Сколько ячеек ждёт обработки: грязный набор сетки плюс незавершённый пакет.</summary>
    public int PendingWork
    {
        get
        {
            int down = _downCursor + 1;
            int up = _batchCount - _upCursor;
            int side = _batchCount - _sideCursor;
            int batch = Math.Max(down, Math.Max(up, side));
            return _grid.DirtyCount + (batch > 0 ? batch : 0);
        }
    }

    /// <summary>
    /// Предпочтительное горизонтальное направление ячейки.
    /// </summary>
    /// <remarks>
    /// Зависит только от сида и индекса ячейки, поэтому не зависит от порядка обхода и от того,
    /// сколько тиков уже прошло. Так струя у одного и того же места всегда бежит в одну сторону,
    /// а снимки на клиенте и сервере совпадают.
    /// </remarks>
    /// <param name="seed">Сид симуляции.</param>
    /// <param name="cellIndex">Индекс ячейки в плоском массиве сетки.</param>
    public static LiquidSide PreferredSide(ulong seed, int cellIndex)
        => (LiquidSide)new DeterministicRandom(SeedHelper.Combine(seed, (ulong)(uint)cellIndex)).NextInt(4);

    /// <summary>Выполняет один тик с бюджетом по умолчанию.</summary>
    public LiquidFlowStats Step() => Step(CellBudgetPerTick);

    /// <summary>Выполняет один тик с явным бюджетом посещений на фазу.</summary>
    /// <remarks>
    /// Не бросает исключений на «переполнении»: если бюджета не хватило, остаток пакета
    /// переносится на следующий тик, а в статистике поднимается <see cref="LiquidFlowStats.BudgetExhausted"/>.
    /// </remarks>
    /// <param name="cellBudget">Сколько ячеек разрешено посетить в каждой фазе (не меньше 1).</param>
    /// <exception cref="ArgumentOutOfRangeException">Если бюджет меньше единицы.</exception>
    public LiquidFlowStats Step(int cellBudget)
    {
        if (cellBudget < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(cellBudget), cellBudget, "Бюджет должен быть не меньше одной ячейки.");
        }

        long tick = _tick;
        _budget = cellBudget;
        _visited = 0;
        _moved = 0;
        _sourced = 0;
        _evaporated = 0;
        _reacted = 0;
        _blocks = 0;
        _rechecked = 0;
        _exhausted = false;
        _changed = LiquidBounds.Empty;
        _tickCellCount = 0;
        _tickCellSet.Clear();

        // Клетки, чей кулдаун проверки истёк, возвращаются в грязный набор порциями: устоявшаяся
        // лужа не пересчитывается каждый тик, но и не забывается навсегда.
        DrainChecks();

        if (_batchCount == 0)
        {
            BuildBatch();
        }

        if (_batchCount == 0)
        {
            _tick++;
            return LiquidFlowStats.Idle(tick);
        }

        RunDownPhase();
        RunUpPhase();
        RunSidePhase();

        // Источники и старение — только по ячейкам этого тика: пакет может быть больше бюджета,
        // и повторная обработка испаряла бы одну и ту же воду дважды.
        RefillSources();
        AgeCells();

        if (_batchCount == 0)
        {
            _exhausted = _grid.DirtyCount > 0;
        }
        else
        {
            _exhausted = true;
        }

        if (!_changed.IsEmpty)
        {
            _sink.VisitRegion(_changed);
        }

        _tick++;
        return new LiquidFlowStats(
            tick,
            _visited,
            _moved,
            _sourced,
            _evaporated,
            _reacted,
            _blocks,
            _exhausted,
            _changed,
            _rechecked);
    }

    /// <summary>Возвращает в грязный набор готовые клетки из кольцевого буфера проверки.</summary>
    private void DrainChecks()
    {
        if (_checks.IsEmpty)
        {
            return;
        }

        int budget = CheckBudgetPerTick;
        if (_checkScratch.Length < budget)
        {
            _checkScratch = new (int X, int Y, int Z)[budget];
        }

        int taken = _checks.TakeBatch(_checkScratch.AsSpan(0, budget), _tick, budget);
        for (int i = 0; i < taken; i++)
        {
            (int x, int y, int z) = _checkScratch[i];
            _grid.MarkDirty(x, y, z);
        }

        _rechecked += taken;
    }

    /// <summary>Собирает новый пакет работы из грязного набора сетки.</summary>
    private void BuildBatch()
    {
        _batch = _grid.TakeDirtyIndices(out int count);
        _batchCount = count;
        _downCursor = count - 1;
        _upCursor = 0;
        _sideCursor = 0;
    }

    /// <summary>Освобождает законченный пакет.</summary>
    private void CompleteBatch()
    {
        _batch = [];
        _batchCount = 0;
        _downCursor = -1;
        _upCursor = 0;
        _sideCursor = 0;
    }

    /// <summary>Фаза «вниз»: обход пакета сверху вниз (по убыванию индекса).</summary>
    private void RunDownPhase()
    {
        int visits = 0;
        while (_downCursor >= 0 && visits < _budget)
        {
            int index = _batch[_downCursor];
            _downCursor--;
            visits++;
            _visited++;
            ProcessDown(index);
            NoteTickCell(index);
        }

        CheckBatchCompleted();
    }

    /// <summary>Фаза «вверх»: обход пакета снизу вверх (по возрастанию индекса).</summary>
    private void RunUpPhase()
    {
        int visits = 0;
        while (_upCursor < _batchCount && visits < _budget)
        {
            int index = _batch[_upCursor];
            _upCursor++;
            visits++;
            _visited++;
            ProcessUp(index);
            NoteTickCell(index);
        }

        CheckBatchCompleted();
    }

    /// <summary>Фаза «в стороны»: обход снизу вверх, фиксированный порядок соседей.</summary>
    private void RunSidePhase()
    {
        int visits = 0;
        while (_sideCursor < _batchCount && visits < _budget)
        {
            int index = _batch[_sideCursor];
            _sideCursor++;
            visits++;
            _visited++;
            ProcessSide(index);
            NoteTickCell(index);
        }

        CheckBatchCompleted();
    }

    /// <summary>Если все три фазы прошли пакет — пакет закрывается.</summary>
    private void CheckBatchCompleted()
    {
        if (_batchCount == 0)
        {
            return;
        }

        if (_downCursor < 0 && _upCursor >= _batchCount && _sideCursor >= _batchCount)
        {
            CompleteBatch();
        }
    }

    /// <summary>Запоминает ячейку, обработанную в этом тике (без повторов).</summary>
    private void NoteTickCell(int index)
    {
        if (!_tickCellSet.Add(index))
        {
            return;
        }

        if (_tickCellCount == _tickCells.Length)
        {
            Array.Resize(ref _tickCells, Math.Max(16, _tickCells.Length * 2));
        }

        _tickCells[_tickCellCount++] = index;
    }

    /// <summary>Переток вниз из ячейки.</summary>
    private void ProcessDown(int index)
    {
        LiquidCell cell = _grid.CellAt(index);
        if (!cell.IsLiquid)
        {
            return;
        }

        int belowIndex = index - _grid.LayerStride;
        if (belowIndex < 0)
        {
            return;
        }

        LiquidSettings settings = _catalog.ResolveFlow(cell.LiquidId);
        if (settings.DownUnits <= 0)
        {
            return;
        }

        LiquidCell below = _grid.CellAt(belowIndex);
        if (below.Solid)
        {
            return;
        }

        if (below.IsLiquid && below.LiquidId.Value != cell.LiquidId.Value)
        {
            TryInteract(index, belowIndex);
            return;
        }

        bool pressure = cell.Level > settings.Full;
        int room = RoomFor(below, settings, pressure);
        int flow = Min3(cell.Level, room, settings.DownUnits);
        if (flow <= 0)
        {
            return;
        }

        Transfer(index, cell, belowIndex, below, flow);
    }

    /// <summary>Выдавливание вверх под давлением столба или напором океана.</summary>
    private void ProcessUp(int index)
    {
        LiquidCell cell = _grid.CellAt(index);
        if (!cell.IsLiquid)
        {
            return;
        }

        int aboveIndex = index + _grid.LayerStride;
        if (aboveIndex >= _grid.CellCount)
        {
            return;
        }

        LiquidSettings settings = _catalog.ResolveFlow(cell.LiquidId);
        int head = PressureHead(cell, settings);
        if (head <= 0)
        {
            return;
        }

        LiquidCell above = _grid.CellAt(aboveIndex);
        if (above.Solid)
        {
            return;
        }

        if (above.IsLiquid && above.LiquidId.Value != cell.LiquidId.Value)
        {
            TryInteract(index, aboveIndex);
            return;
        }

        int room = RoomFor(above, settings, pressure: true);
        int flow = Min3(head, room, settings.UpUnits);
        if (flow <= 0)
        {
            return;
        }

        Transfer(index, cell, aboveIndex, above, flow);
    }

    /// <summary>Горизонтальное растекание по четырём соседям.</summary>
    private void ProcessSide(int index)
    {
        LiquidCell cell = _grid.CellAt(index);
        if (!cell.IsLiquid)
        {
            return;
        }

        LiquidSettings settings = _catalog.ResolveFlow(cell.LiquidId);
        int budget = settings.SideUnits;
        if (budget <= 0)
        {
            return;
        }

        _grid.Coordinates(index, out int x, out int y, out int z);
        LiquidSide preferred = Preferred(index);
        for (int step = 0; step < 4 && budget > 0; step++)
        {
            int side = ((int)preferred + step) & 3;
            int nx = x + SideDx[side];
            int nz = z + SideDz[side];
            if (!_grid.Bounds.Contains(nx, y, nz))
            {
                continue;
            }

            int neighborIndex = _grid.Index(nx, y, nz);
            LiquidCell neighbor = _grid.CellAt(neighborIndex);
            if (neighbor.Solid)
            {
                continue;
            }

            if (neighbor.IsLiquid && neighbor.LiquidId.Value != cell.LiquidId.Value)
            {
                TryInteract(index, neighborIndex);
                cell = _grid.CellAt(index);
                if (!cell.IsLiquid)
                {
                    return;
                }

                continue;
            }

            int difference = cell.Level - neighbor.Level;
            if (difference <= 0)
            {
                continue;
            }

            bool pressure = cell.Level > settings.OverflowFull;
            int room = RoomFor(neighbor, settings, pressure);
            int flow = Min3(difference / 2, budget, room);
            if (flow <= 0)
            {
                continue;
            }

            Transfer(index, cell, neighborIndex, neighbor, flow);
            cell = _grid.CellAt(index);
            budget -= flow;
            if (!cell.IsLiquid)
            {
                return;
            }
        }
    }

    /// <summary>Океан и жидкости с <c>Endless</c> доливаются до обычной вместимости.</summary>
    private void RefillSources()
    {
        for (int i = 0; i < _tickCellCount; i++)
        {
            int index = _tickCells[i];
            LiquidCell cell = _grid.CellAt(index);
            if (cell.LiquidId.IsNone || cell.Solid)
            {
                continue;
            }

            LiquidSettings settings = _catalog.ResolveFlow(cell.LiquidId);
            if (!cell.Ocean && !settings.Endless)
            {
                continue;
            }

            if (cell.Level >= settings.Full)
            {
                continue;
            }

            int added = settings.Full - cell.Level;
            _grid.SetCell(index, cell.WithLevel(settings.Full));
            _sourced += added;
            MarkNeighbors(index);
            NoteChanged(index);
        }
    }

    /// <summary>Старение ячеек: отсечение капель, испарение, окаменение.</summary>
    private void AgeCells()
    {
        for (int i = 0; i < _tickCellCount; i++)
        {
            int index = _tickCells[i];
            LiquidCell cell = _grid.CellAt(index);
            if (cell.Solid)
            {
                continue;
            }

            if (cell.Level == 0)
            {
                // Отсечение нулевых уровней: пустая ячейка не должна носить чужой LiquidId.
                if (!cell.LiquidId.IsNone)
                {
                    _grid.SetCell(index, cell.WithLevel(0));
                }

                continue;
            }

            if (!cell.IsLiquid)
            {
                continue;
            }

            LiquidSettings settings = _catalog.ResolveFlow(cell.LiquidId);
            bool source = cell.Ocean || settings.Endless;

            if (cell.Level <= settings.Trivial)
            {
                // Капля-мусор: обнуляем, иначе она «мигает» на экране вечно.
                _evaporated += cell.Level;
                _grid.SetCell(index, cell.WithLevel(0));
                MarkNeighbors(index);
                NoteChanged(index);
                continue;
            }

            if (settings.Evaporates && !source && Roll(index, EvaporationSalt) < settings.EvaporationChance)
            {
                ushort next = (ushort)(cell.Level - 1);
                _evaporated++;
                _grid.SetCell(index, cell.WithLevel(next <= settings.Trivial ? (ushort)0 : next));
                MarkNeighbors(index);
                NoteChanged(index);
                continue;
            }

            if (settings.GeneratesBlocks
                && !source
                && cell.Level <= settings.MinBlockLevel
                && Roll(index, PetrifySalt) < settings.BlockGenerationChance)
            {
                Petrify(index, cell, settings);
            }
        }
    }

    /// <summary>Замораживает лужу в твёрдый блок и сообщает материал представлению.</summary>
    private void Petrify(int index, LiquidCell cell, LiquidSettings settings)
    {
        _grid.SetCell(index, LiquidCell.SolidTile(cell.Background));
        _grid.Coordinates(index, out int x, out int y, out int z);
        _sink.WriteTileMaterial(x, y, z, settings.BlockMaterialId);
        _blocks++;
        MarkNeighbors(index);
        NoteChanged(index);
    }

    /// <summary>Реакция двух разных жидкостей: блок или превращение.</summary>
    private void TryInteract(int fromIndex, int toIndex)
    {
        LiquidCell from = _grid.CellAt(fromIndex);
        LiquidCell to = _grid.CellAt(toIndex);
        if (!from.IsLiquid || !to.IsLiquid)
        {
            return;
        }

        if (!_catalog.TryGetInteraction(from.LiquidId, to.LiquidId, out LiquidInteraction interaction))
        {
            return;
        }

        int contact = Math.Min(from.Level, to.Level);
        if (contact <= 0)
        {
            return;
        }

        _grid.SetCell(fromIndex, from.WithLevel((ushort)(from.Level - contact)));
        if (interaction.ProducesSolid)
        {
            _grid.SetCell(toIndex, LiquidCell.SolidTile(to.Background));
            _grid.Coordinates(toIndex, out int x, out int y, out int z);
            _sink.WriteTileMaterial(x, y, z, interaction.BlockMaterialId);
            _blocks++;
        }
        else
        {
            LiquidSettings result = _catalog.ResolveFlow(interaction.ResultLiquid);
            int level = Math.Min(contact, (int)result.Max);
            _grid.SetCell(toIndex, to.WithLiquid(interaction.ResultLiquid).WithLevel((ushort)level));
        }

        _reacted += contact;
        MarkNeighbors(fromIndex);
        MarkNeighbors(toIndex);
        NoteChanged(fromIndex);
        NoteChanged(toIndex);
    }

    /// <summary>Переносит объём между ячейками и помечает соседей грязными.</summary>
    private void Transfer(int fromIndex, LiquidCell from, int toIndex, LiquidCell to, int flow)
    {
        if (flow <= 0)
        {
            return;
        }

        LiquidCell target = to.Level == 0 ? to.WithLiquid(from.LiquidId) : to;
        _grid.SetCell(toIndex, target.WithLevel((ushort)(target.Level + flow)));
        _grid.SetCell(fromIndex, from.WithLevel((ushort)(from.Level - flow)));
        _moved += flow;
        MarkNeighbors(fromIndex);
        MarkNeighbors(toIndex);
        NoteChanged(fromIndex);
        NoteChanged(toIndex);
    }

    /// <summary>Свободное место в ячейке: до <c>Full</c> без давления, до <c>Max</c> под давлением.</summary>
    private static int RoomFor(LiquidCell target, LiquidSettings settings, bool pressure)
    {
        int capacity = pressure ? settings.Max : settings.Full;
        if (capacity <= target.Level)
        {
            return 0;
        }

        return capacity - target.Level;
    }

    /// <summary>Напор вверх за тик: переполнение сверх <c>OverflowFull</c> плюс напор океана.</summary>
    private static int PressureHead(LiquidCell cell, LiquidSettings settings)
    {
        int head = 0;
        if (cell.Level > settings.OverflowFull)
        {
            int excess = cell.Level - settings.OverflowFull - 1;
            head = 1 + (int)(excess * settings.PressurePerLevel);
        }

        if (cell.Ocean && cell.OceanPressure > 0)
        {
            head += cell.OceanPressure;
        }

        return head;
    }

    /// <summary>Минимум из трёх целых значений без LINQ и аллокаций.</summary>
    private static int Min3(int a, int b, int c)
    {
        int min = a < b ? a : b;
        return min < c ? min : c;
    }

    /// <summary>
    /// Помечает шесть соседей ячейки грязными, чтобы волна продолжалась следующим тиком,
    /// и ставит их в кольцевой буфер проверки с кулдауном.
    /// </summary>
    private void MarkNeighbors(int index)
    {
        _grid.Coordinates(index, out int x, out int y, out int z);
        MarkNeighbor(x + 1, y, z);
        MarkNeighbor(x - 1, y, z);
        MarkNeighbor(x, y + 1, z);
        MarkNeighbor(x, y - 1, z);
        MarkNeighbor(x, y, z + 1);
        MarkNeighbor(x, y, z - 1);
    }

    /// <summary>Помечает одну клетку грязной и ставит в очередь проверки; вне границ — игнор.</summary>
    private void MarkNeighbor(int x, int y, int z)
    {
        _grid.MarkDirty(x, y, z);
        _checks.Add(x, y, z, _tick);
    }

    /// <summary>Расширяет границы изменённого за тик региона и ставит саму клетку в очередь проверки.</summary>
    private void NoteChanged(int index)
    {
        _grid.Coordinates(index, out int x, out int y, out int z);
        _changed = _changed.Union(new LiquidBounds(x, y, z, x, y, z));
        _checks.Add(x, y, z, _tick);
    }

    /// <summary>Предпочтительное направление ячейки с небольшим кешем (значение зависит только от индекса).</summary>
    private LiquidSide Preferred(int index)
    {
        if (_preferred.TryGetValue(index, out LiquidSide side))
        {
            return side;
        }

        if (_preferred.Count >= PreferredCacheLimit)
        {
            _preferred.Clear();
        }

        side = PreferredSide(_seed, index);
        _preferred[index] = side;
        return side;
    }

    /// <summary>Детерминированный бросок вероятности для ячейки в текущем тике.</summary>
    private double Roll(int index, ulong salt)
        => ToUnit(Mix(SeedHelper.Combine(_seed, salt), (ulong)(uint)index, (ulong)_tick));

    /// <summary>Финализатор SplitMix64: перемешивает сид, индекс ячейки и тик.</summary>
    private static ulong Mix(ulong seed, ulong a, ulong b)
    {
        ulong z = seed + GoldenGamma;
        z ^= a * Mix1;
        z = (z ^ (z >> 30)) * Mix1;
        z ^= b * Mix2;
        z = (z ^ (z >> 27)) * Mix2;
        return z ^ (z >> 31);
    }

    /// <summary>Приводит старшие 53 бита хеша к [0; 1).</summary>
    private static double ToUnit(ulong hash) => (hash >> 11) * UnitScale;

    // TODO: [TECH] Незавершённый пакет работы не входит в снимок сетки: после загрузки региона
    // солвер начнёт с изменённых ячеек. Для побайтового реплея сохранять курсоры фаз вместе с
    // состоянием жидкости (следующая фаза — подключение к снимку мира и сейвам).
}