using System;
using System.Collections.Generic;
using DarkSpace.Core.Liquids;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты кольцевого буфера проверки клеток (<see cref="LiquidCheckBuffer"/>) — порта
/// <c>checkingLiquid</c>/<c>LiquidBuffer</c> из DarkSpaceXna в 3D-ядро жидкости: дедупликация,
/// кулдаун, бюджет разбора, переполнение с вытеснением самой старой клетки, 3D-координаты,
/// детерминизм и совместимость с грязным набором солвера. Без Godot и без запуска движка.
/// </summary>
public class LiquidCheckBufferTests
{
    private const ulong Seed = 0x5EED_1234_ABCD_0002UL;

    // ------------------------------------------------------------------ хелперы

    private static LiquidGrid3D Grid(int sizeX, int sizeY, int sizeZ)
        => new(LiquidBounds.Create(0, 0, 0, sizeX, sizeY, sizeZ));

    private static LiquidSettings Water()
    {
        return new LiquidSettings
        {
            Id = LiquidId.Water,
            Title = "вода",
            Full = 8,
            OverflowFull = 10,
            Max = 12,
            DownSpeed = 1.0,
            SideSpeed = 0.6,
            UpSpeed = 0.5,
            PressurePerLevel = 0.5,
        };
    }

    private static LiquidFlowSolver Solver(
        LiquidGrid3D grid,
        int cellBudget = LiquidFlowSolver.DefaultCellBudgetPerTick,
        int checkBudget = LiquidFlowSolver.DefaultCheckBudgetPerTick,
        int checkCapacity = LiquidCheckBuffer.DefaultCapacity)
        => new(grid, LiquidCatalog.Default.With(Water()), Seed, null, cellBudget, checkBudget, checkCapacity);

    private static LiquidCell WaterCell(ushort level)
        => new() { LiquidId = LiquidId.Water, Level = level };

    /// <summary>Прокручивает солвер на заданное число тиков и возвращает статистику последнего.</summary>
    private static LiquidFlowStats Run(LiquidFlowSolver solver, int ticks)
    {
        LiquidFlowStats stats = LiquidFlowStats.Idle(solver.Tick);
        for (int i = 0; i < ticks; i++)
        {
            stats = solver.Step();
        }

        return stats;
    }

    // ------------------------------------------------------------------ дедупликация

    [Fact]
    public void Add_DeduplicatesSameCell_AndIgnoresOutsideBounds()
    {
        LiquidGrid3D grid = Grid(2, 2, 2);
        var buffer = new LiquidCheckBuffer(grid, capacity: 8);

        Assert.True(buffer.Add(0, 0, 0, 0L));
        Assert.False(buffer.Add(0, 0, 0, 0L), "Повторная постановка той же клетки — не новая работа.");
        Assert.False(buffer.Add(0, 0, 0, 5L));
        Assert.Equal(1, buffer.Count);
        Assert.Equal(1L, buffer.AddedCount);
        Assert.Equal(2L, buffer.DeduplicatedCount);
        Assert.True(buffer.Contains(0, 0, 0));

        // Вне границ — молча игнорируется, как MarkDirty у сетки.
        Assert.False(buffer.Add(-1, 0, 0, 0L));
        Assert.False(buffer.Add(2, 0, 0, 0L));
        Assert.False(buffer.Add(1, 2, 1, 0L));
        Assert.Equal(1, buffer.Count);

        // После проверки клетка ставится заново — это уже новое изменение.
        Assert.True(buffer.TryTakeReady(LiquidCheckBuffer.DefaultCooldownTicks, out _, out _, out _));
        Assert.False(buffer.Contains(0, 0, 0));
        Assert.True(buffer.Add(0, 0, 0, LiquidCheckBuffer.DefaultCooldownTicks));
        Assert.Equal(2L, buffer.AddedCount);
    }

    // ------------------------------------------------------------------ кулдаун/счётчик

    [Fact]
    public void Cooldown_KeepsCellWaitingUntilCounterExpires()
    {
        LiquidGrid3D grid = Grid(1, 1, 1);
        var buffer = new LiquidCheckBuffer(grid, capacity: 4);

        Assert.True(buffer.Add(0, 0, 0, 100L));

        Assert.Equal(100L + LiquidCheckBuffer.DefaultCooldownTicks, buffer.HeadReadyTick);
        Assert.Equal(64, buffer.HeadRemainingTicks(100L));
        Assert.Equal(1, buffer.HeadRemainingTicks(163L));
        Assert.Equal(0, buffer.HeadRemainingTicks(164L));

        Assert.False(buffer.IsReady(163L), "Кулдаун — 64 тика, как checkingLiquid в прототипе.");
        Assert.False(buffer.TryTakeReady(163L, out _, out _, out _));
        Assert.Equal(1, buffer.Count);
        Assert.Equal(0L, buffer.CheckedCount);

        Assert.True(buffer.IsReady(164L));
        Assert.True(buffer.TryTakeReady(164L, out int x, out int y, out int z));
        Assert.Equal((0, 0, 0), (x, y, z));
        Assert.True(buffer.IsEmpty);
        Assert.Equal(1L, buffer.CheckedCount);
    }

    [Fact]
    public void Cooldown_Zero_TakesCellImmediately()
    {
        LiquidGrid3D grid = Grid(1, 1, 1);
        var buffer = new LiquidCheckBuffer(grid, capacity: 1, cooldownTicks: 0);

        Assert.True(buffer.Add(0, 0, 0, 7L));
        Assert.True(buffer.IsReady(7L));
        Assert.True(buffer.TryTakeReady(7L, out _, out _, out _));
    }

    // ------------------------------------------------------------------ бюджет разбора

    [Fact]
    public void TakeBatch_RespectsBudget_AndKeepsRestForNextTicks()
    {
        LiquidGrid3D grid = Grid(4, 1, 1);
        var buffer = new LiquidCheckBuffer(grid, capacity: 8);
        for (int x = 0; x < 4; x++)
        {
            Assert.True(buffer.Add(x, 0, 0, 0L));
        }

        var destination = new (int X, int Y, int Z)[4];
        long tick = LiquidCheckBuffer.DefaultCooldownTicks;

        Assert.Equal(2, buffer.TakeBatch(destination, tick, budget: 2));
        Assert.Equal((0, 0, 0), destination[0]);
        Assert.Equal((1, 0, 0), destination[1]);
        Assert.Equal(2, buffer.Count);

        Assert.Equal(2, buffer.TakeBatch(destination, tick, budget: 2));
        Assert.Equal((2, 0, 0), destination[0]);
        Assert.Equal((3, 0, 0), destination[1]);

        Assert.Equal(0, buffer.TakeBatch(destination, tick, budget: 2));
        Assert.True(buffer.IsEmpty);
        Assert.Equal(4L, buffer.CheckedCount);

        // Нулевой и отрицательный бюджет — не ошибка, просто ничего не берём.
        Assert.True(buffer.Add(0, 0, 0, tick));
        Assert.Equal(0, buffer.TakeBatch(destination, tick, budget: 0));
        Assert.Equal(0, buffer.TakeBatch(destination, tick, budget: -3));
        Assert.Equal(1, buffer.Count);
    }

    [Fact]
    public void TakeBatch_NotReadyHead_TakesNothing()
    {
        LiquidGrid3D grid = Grid(2, 1, 1);
        var buffer = new LiquidCheckBuffer(grid, capacity: 4);
        buffer.Add(0, 0, 0, 0L);
        buffer.Add(1, 0, 0, 0L);

        var destination = new (int X, int Y, int Z)[2];
        Assert.Equal(0, buffer.TakeBatch(destination, 63L, budget: 2));
        Assert.Equal(2, buffer.Count);
        Assert.Equal(2, buffer.TakeBatch(destination, 64L, budget: 2));
    }

    // ------------------------------------------------------------------ переполнение

    [Fact]
    public void Overflow_DropsOldestCell_AndKeepsNewest()
    {
        LiquidGrid3D grid = Grid(4, 1, 1);
        var buffer = new LiquidCheckBuffer(grid, capacity: 3, cooldownTicks: 0);

        Assert.True(buffer.Add(0, 0, 0, 0L));
        Assert.True(buffer.Add(1, 0, 0, 0L));
        Assert.True(buffer.Add(2, 0, 0, 0L));
        Assert.Equal(3, buffer.Count);

        Assert.True(buffer.Add(3, 0, 0, 0L), "Свежая правка обязана встать в очередь.");
        Assert.Equal(3, buffer.Count);
        Assert.Equal(1L, buffer.DroppedCount);
        Assert.False(buffer.Contains(0, 0, 0), "Вытесняется самая старая клетка, а не новая.");
        Assert.True(buffer.Contains(3, 0, 0));

        var destination = new (int X, int Y, int Z)[3];
        Assert.Equal(3, buffer.TakeBatch(destination, 0L, budget: 3));
        Assert.Equal((1, 0, 0), destination[0]);
        Assert.Equal((2, 0, 0), destination[1]);
        Assert.Equal((3, 0, 0), destination[2]);
    }

    [Fact]
    public void Overflow_DoesNotLoseQueuedCellWhenCapacityIsOne()
    {
        LiquidGrid3D grid = Grid(2, 1, 1);
        var buffer = new LiquidCheckBuffer(grid, capacity: 1, cooldownTicks: 0);

        Assert.True(buffer.Add(0, 0, 0, 0L));
        Assert.True(buffer.Add(1, 0, 0, 0L));
        Assert.Equal(1, buffer.Count);
        Assert.Equal(1L, buffer.DroppedCount);
        Assert.True(buffer.Contains(1, 0, 0));
    }

    // ------------------------------------------------------------------ 3D-координаты и соседи

    [Fact]
    public void Solver_ChangeTracksCellAndItsSixNeighbours_In3D()
    {
        // Сетка со сдвинутым минимумом: индексы плоские, а координаты — мировые.
        LiquidGrid3D grid = new(LiquidBounds.Create(5, 2, -3, 4, 4, 4));
        grid.Write(6, 5, -1, WaterCell(8));
        LiquidFlowSolver solver = Solver(grid);

        solver.Step();

        LiquidCheckBuffer checks = solver.CheckBuffer;
        Assert.True(checks.Contains(6, 5, -1), "Изменённая клетка обязана попасть в буфер.");
        Assert.True(checks.Contains(6, 4, -1), "Клетка, принявшая воду, тоже изменилась.");
        Assert.True(checks.Contains(7, 4, -1), "Сосед по X обязан ждать проверки.");
        Assert.True(checks.Contains(5, 4, -1), "Сосед по -X обязан ждать проверки.");
        Assert.True(checks.Contains(6, 4, 0), "Сосед по Z обязан ждать проверки.");
        Assert.True(checks.Contains(6, 4, -2), "Сосед по -Z обязан ждать проверки.");
        Assert.True(checks.Contains(6, 5, -1) && checks.Contains(6, 3, -1), "Соседи по Y тоже в буфере.");

        // Диагональ — не сосед: в буфер не попадает.
        Assert.False(checks.Contains(7, 5, 0));
        Assert.False(checks.Contains(5, 3, -2));

        // Забранные координаты — мировые (со сдвигом границ), а не индексы массива.
        long tick = LiquidCheckBuffer.DefaultCooldownTicks;
        var destination = new (int X, int Y, int Z)[16];
        int taken = checks.TakeBatch(destination, tick, budget: 16);
        Assert.True(taken > 0);
        for (int i = 0; i < taken; i++)
        {
            (int x, int y, int z) = destination[i];
            Assert.True(grid.Contains(x, y, z), $"Клетка ({x}; {y}; {z}) вне границ {grid.Bounds}.");
            Assert.True(x >= 5 && x <= 8 && y >= 2 && y <= 5 && z >= -3 && z <= 0);
        }
    }

    [Fact]
    public void Solver_RechecksCellOnlyAfterCooldown_AndFeedsDirtySet()
    {
        LiquidGrid3D grid = Grid(1, 2, 1);
        grid.Write(0, 1, 0, WaterCell(8));
        LiquidFlowSolver solver = Solver(grid);

        LiquidFlowStats first = solver.Step();
        Assert.True(first.CheckedCells == 0, "В тике изменения проверять ещё нечего.");
        Assert.True(solver.PendingChecks > 0, "Изменённые клетки обязаны встать в очередь.");

        // Кулдаун 64 тика: до него буфер не отдаёт ни одной клетки.
        for (int tick = 1; tick < LiquidCheckBuffer.DefaultCooldownTicks; tick++)
        {
            LiquidFlowStats stats = solver.Step();
            Assert.Equal(0, stats.CheckedCells);
            Assert.True(solver.PendingChecks > 0);
        }

        LiquidFlowStats atCooldown = solver.Step();
        Assert.Equal(2, atCooldown.CheckedCells);
        Assert.True(atCooldown.VisitedCells >= atCooldown.CheckedCells * 3,
            "Проверенные клетки вернулись в грязный набор.");
        Assert.True(solver.PendingChecks == 0,
            "Устоявшаяся лужа проверяется один раз и больше в очередь не встаёт.");
    }

    [Fact]
    public void Solver_CheckBudget_LimitsRechecksPerTick()
    {
        LiquidGrid3D grid = Grid(2, 2, 2);
        for (int x = 0; x < 2; x++)
        {
            for (int z = 0; z < 2; z++)
            {
                grid.Write(x, 1, z, WaterCell(8));
            }
        }

        LiquidFlowSolver solver = Solver(grid, checkBudget: 2, checkCapacity: 64);
        solver.Step();
        int queued = solver.PendingChecks;
        Assert.Equal(8, queued);

        LiquidFlowStats atCooldown = Run(solver, (int)LiquidCheckBuffer.DefaultCooldownTicks);
        Assert.Equal(2, atCooldown.CheckedCells);
        Assert.Equal(queued - 2, solver.PendingChecks);

        LiquidFlowStats next = solver.Step();
        Assert.Equal(2, next.CheckedCells);
        Assert.Equal(queued - 4, solver.PendingChecks);
    }

    [Fact]
    public void Solver_CheckBufferOverflow_DropsOldest()
    {
        LiquidGrid3D grid = Grid(4, 2, 4);
        for (int x = 0; x < 4; x++)
        {
            for (int z = 0; z < 4; z++)
            {
                grid.Write(x, 1, z, WaterCell(8));
            }
        }

        LiquidFlowSolver solver = Solver(grid, checkCapacity: 4);
        solver.Step();

        Assert.Equal(4, solver.PendingChecks);
        Assert.True(solver.CheckBuffer.DroppedCount > 0, "При ёмкости 4 поток обязан вытеснить старые клетки.");
        Assert.Equal(4, solver.CheckBuffer.Capacity);
    }

    [Fact]
    public void Solver_DirtySet_KeepsWorkingAsBefore()
    {
        LiquidGrid3D grid = Grid(1, 3, 1);
        grid.Write(0, 2, 0, WaterCell(8));
        LiquidFlowSolver solver = Solver(grid);

        solver.Step();

        // Грязный набор остаётся основным списком работы: изменение пометило и саму клетку, и соседей.
        Assert.True(grid.IsDirty(0, 2, 0));
        Assert.True(grid.IsDirty(0, 1, 0));
        Assert.True(grid.IsDirty(0, 0, 0));
        Assert.True(solver.PendingWork > 0);

        // На кулдауне клетки возвращаются в тот же грязный набор, а не в отдельную ветку.
        LiquidFlowStats atCooldown = Run(solver, (int)LiquidCheckBuffer.DefaultCooldownTicks);
        Assert.True(atCooldown.CheckedCells > 0);
        Assert.Equal(8, grid.LevelAt(0, 0, 0));
        Assert.Equal(8L, grid.TotalVolume());
    }

    // ------------------------------------------------------------------ детерминизм

    [Fact]
    public void Determinism_SameEdits_ProduceSameCheckSequence()
    {
        static List<(long Tick, int Checked, int Visited, long Revision, long Volume, int Queued)> RunOnce()
        {
            LiquidGrid3D grid = Grid(4, 4, 4);
            grid.Write(0, 3, 0, WaterCell(8));
            grid.Write(3, 3, 3, WaterCell(6));
            grid.Write(2, 2, 1, WaterCell(5));
            var solver = new LiquidFlowSolver(grid, LiquidCatalog.Default.With(Water()), Seed);

            var log = new List<(long Tick, int Checked, int Visited, long Revision, long Volume, int Queued)>();
            for (int i = 0; i < 200; i++)
            {
                LiquidFlowStats stats = solver.Step();
                (long Tick, int Checked, int Visited, long Revision, long Volume, int Queued) row =
                    (
                        stats.Tick,
                        stats.CheckedCells,
                        stats.VisitedCells,
                        grid.Revision,
                        grid.TotalVolume(),
                        solver.PendingChecks);
                log.Add(row);
            }

            return log;
        }

        List<(long Tick, int Checked, int Visited, long Revision, long Volume, int Queued)> left = RunOnce();
        List<(long Tick, int Checked, int Visited, long Revision, long Volume, int Queued)> right = RunOnce();

        Assert.Equal(left.Count, right.Count);
        bool sawCheck = false;
        for (int i = 0; i < left.Count; i++)
        {
            Assert.Equal(left[i], right[i]);
            sawCheck |= left[i].Checked > 0;
        }

        Assert.True(sawCheck, "За 200 тиков кулдаун обязан хотя бы раз сработать.");
    }

    // ------------------------------------------------------------------ конфигурация

    [Fact]
    public void Buffer_RejectsBrokenConfiguration()
    {
        LiquidGrid3D grid = Grid(1, 1, 1);

        Assert.Throws<ArgumentNullException>(() => new LiquidCheckBuffer(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LiquidCheckBuffer(grid, capacity: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LiquidCheckBuffer(grid, capacity: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LiquidCheckBuffer(grid, cooldownTicks: -1));

        Assert.Equal(LiquidCheckBuffer.DefaultCapacity, new LiquidCheckBuffer(grid).Capacity);
        Assert.Equal(64, new LiquidCheckBuffer(grid).CooldownTicks);
    }

    [Fact]
    public void Solver_RejectsZeroCheckBudget()
    {
        LiquidGrid3D grid = Grid(1, 1, 1);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => new LiquidFlowSolver(grid, LiquidCatalog.Default, Seed, null, 4, 0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new LiquidFlowSolver(grid, LiquidCatalog.Default, Seed, null, 0));
    }
}