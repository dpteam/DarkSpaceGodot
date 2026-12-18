using System;
using System.Collections.Generic;
using DarkSpace.Core.Liquids;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты 3D-ядра жидкости: сетка и грязный набор, детерминированное течение вниз/вверх/в стороны,
/// давление и уровни, сохранение объёма, океаны/Endless, твёрдые блоки, испарение, блокообразование,
/// взаимодействия и бюджет тика. Без Godot и без запуска движка.
/// </summary>
public class LiquidFlow3DTests
{
    private const ulong Seed = 0x5EED_1234_ABCD_0001UL;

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

    private static LiquidCatalog CatalogWithWater(Func<LiquidSettings, LiquidSettings>? configure = null)
        => LiquidCatalog.Default.With(configure is null ? Water() : configure(Water()));

    private static LiquidCell WaterCell(ushort level)
        => new() { LiquidId = LiquidId.Water, Level = level };

    private static LiquidCell LavaCell(ushort level)
        => new() { LiquidId = LiquidId.Lava, Level = level };

    private static LiquidCell AcidCell(ushort level)
        => new() { LiquidId = LiquidId.Acid, Level = level };

    private static LiquidCell OceanCell(ushort level, ushort pressure = 0)
        => new() { LiquidId = LiquidId.Water, Level = level, Ocean = true, OceanPressure = pressure };

    private static LiquidFlowSolver Solver(LiquidGrid3D grid, LiquidCatalog? catalog = null, ILiquidWorldSink? sink = null, int budget = LiquidFlowSolver.DefaultCellBudgetPerTick)
        => new(grid, catalog ?? CatalogWithWater(), Seed, sink, budget);

    private static void Run(LiquidFlowSolver solver, int ticks)
    {
        for (int i = 0; i < ticks; i++)
        {
            solver.Step();
        }
    }

    private sealed class RecorderSink : ILiquidWorldSink
    {
        public List<(int X, int Y, int Z, int MaterialId)> Tiles { get; } = new();

        public List<LiquidBounds> Regions { get; } = new();

        public void WriteTileMaterial(int x, int y, int z, int materialId) => Tiles.Add((x, y, z, materialId));

        public void VisitRegion(LiquidBounds bounds) => Regions.Add(bounds);
    }

    private static void AssertSameState(LiquidGrid3D left, LiquidGrid3D right)
    {
        IReadOnlyList<LiquidCell> a = left.CreateSnapshot().Cells;
        IReadOnlyList<LiquidCell> b = right.CreateSnapshot().Cells;
        Assert.Equal(a.Count, b.Count);
        for (int i = 0; i < a.Count; i++)
        {
            Assert.Equal(a[i], b[i]);
        }
    }

    // ------------------------------------------------------------------ сетка: границы, пустая сетка, ревизия

    [Fact]
    public void Grid_ReadsOutsideBoundsAsEmpty_AndRejectsWriteOutside()
    {
        LiquidGrid3D grid = Grid(2, 2, 2);

        Assert.Equal(LiquidCell.Empty, grid.Read(-1, 0, 0));
        Assert.Equal(LiquidCell.Empty, grid.Read(0, 2, 0));
        Assert.Equal(LiquidCell.Empty, grid.Read(0, 0, 5));
        Assert.False(grid.TryRead(0, 0, 9, out LiquidCell cell));
        Assert.Equal(LiquidCell.Empty, cell);

        Assert.True(grid.TryRead(1, 1, 1, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.Write(2, 0, 0, WaterCell(1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.Write(0, -1, 0, WaterCell(1)));
    }

    [Fact]
    public void Grid_EmptyBounds_Throws()
    {
        Assert.Throws<ArgumentException>(() => new LiquidGrid3D(LiquidBounds.Empty));
        Assert.Throws<ArgumentException>(() => new LiquidGrid3D(new LiquidBounds(0, 0, 0, -1, 4, 4)));
        Assert.True(LiquidBounds.Empty.IsEmpty);
        Assert.Equal(0L, LiquidBounds.Empty.CellCount);
    }

    [Fact]
    public void Grid_WriteSameValue_DoesNotBumpRevision()
    {
        LiquidGrid3D grid = Grid(2, 1, 1);
        grid.Write(0, 0, 0, WaterCell(4));
        long afterFirst = grid.Revision;

        grid.Write(0, 0, 0, WaterCell(4));
        Assert.Equal(afterFirst, grid.Revision);
        Assert.True(grid.IsDirty(0, 0, 0));

        grid.Write(0, 0, 0, WaterCell(5));
        Assert.Equal(afterFirst + 1, grid.Revision);
    }

    [Fact]
    public void Grid_Snapshot_Restore_RoundTrips()
    {
        LiquidGrid3D grid = Grid(3, 3, 3);
        grid.Write(0, 0, 0, WaterCell(6));
        grid.Write(2, 1, 2, LavaCell(3));
        grid.Write(1, 1, 1, LiquidCell.SolidTile(background: true));

        LiquidGridSnapshot snapshot = grid.CreateSnapshot();
        long revision = grid.Revision;
        long volume = grid.TotalVolume();

        grid.Write(0, 0, 0, WaterCell(1));
        grid.Write(1, 1, 1, LiquidCell.Empty);
        Assert.NotEqual(volume, grid.TotalVolume());

        grid.Restore(snapshot);

        Assert.Equal(revision, grid.Revision);
        Assert.Equal(volume, grid.TotalVolume());
        Assert.Equal(WaterCell(6), grid.Read(0, 0, 0));
        Assert.Equal(LavaCell(3), grid.Read(2, 1, 2));
        Assert.True(grid.Read(1, 1, 1).Solid);
        Assert.True(grid.Read(1, 1, 1).Background);
        Assert.True(grid.DirtyCount > 0, "После восстановления сетка обязана быть грязной.");
    }

    // ------------------------------------------------------------------ солвер: пустая сетка и падение

    [Fact]
    public void Solver_EmptyGrid_IsIdle()
    {
        LiquidGrid3D grid = Grid(4, 4, 4);
        var sink = new RecorderSink();
        LiquidFlowSolver solver = Solver(grid, sink: sink);

        LiquidFlowStats stats = solver.Step();

        Assert.Equal(0, stats.VisitedCells);
        Assert.Equal(0, stats.MovedUnits);
        Assert.False(stats.HasChanges);
        Assert.False(stats.BudgetExhausted);
        Assert.Equal(1L, solver.Tick);
        Assert.Empty(sink.Regions);
        Assert.Empty(sink.Tiles);
    }

    [Fact]
    public void Water_FallsDown_AndStopsOnFloor()
    {
        LiquidGrid3D grid = Grid(1, 4, 1);
        grid.Write(0, 3, 0, WaterCell(8));
        LiquidFlowSolver solver = Solver(grid);

        solver.Step();
        Assert.Equal(0, grid.LevelAt(0, 3, 0));
        Assert.True(grid.LevelAt(0, 2, 0) + grid.LevelAt(0, 1, 0) == 8, "Вода обязана уйти вниз без потерь.");

        Run(solver, 6);

        // Дно: дальше падать некуда, уровень ниже OverflowFull — вверх не давит.
        Assert.Equal(8, grid.LevelAt(0, 0, 0));
        Assert.Equal(8L, grid.TotalVolume());
        for (int y = 1; y < 4; y++)
        {
            Assert.Equal(0, grid.LevelAt(0, y, 0));
        }
    }

    [Fact]
    public void Water_StopsOnSolidBlock()
    {
        LiquidGrid3D grid = Grid(1, 3, 1);
        grid.Write(0, 1, 0, LiquidCell.SolidTile());
        grid.Write(0, 2, 0, WaterCell(8));
        LiquidFlowSolver solver = Solver(grid);

        Run(solver, 10);

        Assert.Equal(8, grid.LevelAt(0, 2, 0));
        Assert.Equal(0, grid.LevelAt(0, 1, 0));
        Assert.Equal(0, grid.LevelAt(0, 0, 0));
        Assert.Equal(8L, grid.TotalVolume());
    }

    // ------------------------------------------------------------------ стороны

    [Fact]
    public void Water_SpreadsSideways_AndConservesVolume()
    {
        LiquidGrid3D grid = Grid(5, 1, 1);
        grid.Write(0, 0, 0, WaterCell(8));
        LiquidFlowSolver solver = Solver(grid);

        Run(solver, 40);

        Assert.Equal(8L, grid.TotalVolume());
        int wet = 0;
        int maxLevel = 0;
        for (int x = 0; x < 5; x++)
        {
            ushort level = grid.LevelAt(x, 0, 0);
            if (level > 0)
            {
                wet++;
            }

            maxLevel = Math.Max(maxLevel, level);
        }

        Assert.True(wet >= 4, $"Вода должна растечься по дну, а растеклась в {wet} ячейках.");
        Assert.True(maxLevel <= 8, "Обычный разлив не должен превышать Full.");
    }

    [Fact]
    public void Water_FlowsBetweenRows_WithoutEscapingBounds()
    {
        // Сетка 2 x 1 x 2: переток идёт строго в соседние ячейки и не выходит за границы,
        // даже когда сосед по строке уже занят.
        LiquidGrid3D grid = Grid(2, 1, 2);
        grid.Write(1, 0, 1, WaterCell(8));
        LiquidFlowSolver solver = Solver(grid);

        Run(solver, 20);

        Assert.Equal(8L, grid.TotalVolume());
        Assert.True(grid.LevelAt(0, 0, 1) > 0, "Вода должна перетечь в соседнюю ячейку по X.");
        Assert.True(grid.LevelAt(1, 0, 0) > 0 || grid.LevelAt(0, 0, 0) > 0, "Вода должна добраться и до соседней строки.");
    }

    // ------------------------------------------------------------------ давление и уровни

    [Fact]
    public void Water_DoesNotFlowUp_WithoutPressure()
    {
        LiquidGrid3D grid = Grid(1, 3, 1);
        grid.Write(0, 0, 0, WaterCell(8));
        LiquidFlowSolver solver = Solver(grid);

        Run(solver, 10);

        Assert.Equal(8, grid.LevelAt(0, 0, 0));
        Assert.Equal(0, grid.LevelAt(0, 1, 0));
        Assert.Equal(0, grid.LevelAt(0, 2, 0));
    }

    [Fact]
    public void Water_PushesUp_WhenOverflowing()
    {
        LiquidGrid3D grid = Grid(1, 3, 1);
        grid.Write(0, 0, 0, WaterCell(12));
        LiquidFlowSolver solver = Solver(grid);

        Run(solver, 6);

        Assert.True(grid.LevelAt(0, 1, 0) > 0, "Переполненная ячейка обязана выдавить жидкость вверх.");
        Assert.Equal(12L, grid.TotalVolume());
    }

    [Fact]
    public void Water_LevelsNeverExceedMax_AndVolumeIsConserved()
    {
        LiquidGrid3D grid = Grid(1, 2, 1);
        grid.Write(0, 1, 0, WaterCell(12));
        grid.Write(0, 0, 0, WaterCell(8));
        LiquidFlowSolver solver = Solver(grid);

        for (int tick = 0; tick < 10; tick++)
        {
            solver.Step();
            Assert.True(grid.LevelAt(0, 0, 0) <= 12);
            Assert.True(grid.LevelAt(0, 1, 0) <= 12);
            Assert.Equal(20L, grid.TotalVolume());
        }
    }

    [Fact]
    public void Volume_IsConserved_InClosedGrid()
    {
        LiquidGrid3D grid = Grid(5, 5, 5);
        grid.Write(0, 4, 0, WaterCell(8));
        grid.Write(1, 3, 2, WaterCell(6));
        grid.Write(4, 2, 4, WaterCell(3));

        LiquidFlowSolver solver = Solver(grid);
        Run(solver, 80);

        Assert.Equal(17L, grid.TotalVolume());
    }

    // ------------------------------------------------------------------ океан и Endless

    [Fact]
    public void Ocean_StaysFull_AndFeedsUpperCells()
    {
        LiquidGrid3D grid = Grid(1, 2, 1);
        grid.Write(0, 0, 0, OceanCell(8, pressure: 2));
        LiquidFlowSolver solver = Solver(grid);

        Run(solver, 3);

        Assert.Equal(8, grid.LevelAt(0, 0, 0));
        Assert.True(grid.LevelAt(0, 1, 0) >= 4, "Напор океана должен заполнять ячейку над ним.");
        Assert.True(grid.TotalVolume() > 8L, "Океан — источник: объём растёт.");
    }

    [Fact]
    public void EndlessLiquid_RefillsAfterDrain()
    {
        LiquidGrid3D grid = Grid(1, 2, 1);
        var endless = Water() with { Endless = true };
        LiquidCatalog catalog = LiquidCatalog.Default.With(endless);

        grid.Write(0, 0, 0, WaterCell(4));
        LiquidFlowSolver solver = Solver(grid, catalog);

        LiquidFlowStats first = solver.Step();
        Assert.Equal(8, grid.LevelAt(0, 0, 0));
        Assert.True(first.SourcedUnits >= 4);

        // Сверху подливаем воду: она падает вниз, но источник остаётся полным.
        grid.Write(0, 1, 0, WaterCell(8));
        Run(solver, 10);

        Assert.Equal(8, grid.LevelAt(0, 0, 0));
    }

    // ------------------------------------------------------------------ детерминизм

    [Fact]
    public void Determinism_SameSeed_ProducesSameSnapshot()
    {
        static LiquidGrid3D Build()
        {
            LiquidGrid3D grid = Grid(6, 4, 6);
            grid.Write(1, 3, 1, WaterCell(8));
            grid.Write(4, 3, 4, WaterCell(6));
            grid.Write(3, 2, 1, WaterCell(5));
            return grid;
        }

        LiquidGrid3D left = Build();
        LiquidGrid3D right = Build();
        LiquidFlowSolver solverLeft = Solver(left);
        LiquidFlowSolver solverRight = Solver(right);

        Run(solverLeft, 40);
        Run(solverRight, 40);

        AssertSameState(left, right);
        Assert.Equal(19L, left.TotalVolume());
        Assert.Equal(solverLeft.Tick, solverRight.Tick);
    }

    [Fact]
    public void Determinism_PreferredSide_DependsOnlyOnSeedAndCell()
    {
        for (int index = 0; index < 32; index++)
        {
            Assert.Equal(LiquidFlowSolver.PreferredSide(Seed, index), LiquidFlowSolver.PreferredSide(Seed, index));
        }

        // Соседние ячейки не обязаны смотреть в одну сторону — иначе струя шла бы ровным крестом.
        int differences = 0;
        for (int index = 0; index < 32; index++)
        {
            if (LiquidFlowSolver.PreferredSide(Seed, index) != LiquidFlowSolver.PreferredSide(Seed, index + 1))
            {
                differences++;
            }
        }

        Assert.True(differences > 0, "Предпочтение направления должно различаться по ячейкам.");

        // Другой сид обязан дать другую раскладку хотя бы в одной из проверенных ячеек.
        int seedDifferences = 0;
        for (int index = 0; index < 16; index++)
        {
            if (LiquidFlowSolver.PreferredSide(Seed, index) != LiquidFlowSolver.PreferredSide(Seed ^ 0xDEAD_BEEFUL, index))
            {
                seedDifferences++;
            }
        }

        Assert.True(seedDifferences > 0, "Другой сид должен менять предпочтительные направления.");
    }

    // ------------------------------------------------------------------ бюджет итераций

    [Fact]
    public void Budget_LimitsWorkPerTick_AndContinuesNextTick()
    {
        LiquidGrid3D grid = Grid(4, 4, 4);
        for (int x = 0; x < 4; x++)
        {
            for (int z = 0; z < 4; z++)
            {
                grid.Write(x, 3, z, WaterCell(8));
            }
        }

        long volume = grid.TotalVolume();
        LiquidFlowSolver solver = Solver(grid, budget: 4);

        LiquidFlowStats first = solver.Step();
        Assert.True(first.BudgetExhausted, "При малом бюджете работа обязана остаться на следующий тик.");
        Assert.True(first.VisitedCells <= 12, "Бюджет ограничивает посещения, а не весь мир.");
        Assert.True(solver.PendingWork > 0);

        bool finished = false;
        for (int tick = 0; tick < 3000 && !finished; tick++)
        {
            LiquidFlowStats stats = solver.Step();
            if (!stats.BudgetExhausted && solver.PendingWork == 0)
            {
                finished = true;
            }
        }

        Assert.True(finished, "Бюджетный солвер обязан доработать очередь без блокировки.");
        Assert.Equal(volume, grid.TotalVolume());
    }

    [Fact]
    public void DirtySet_VisitsOnlyAffectedCells()
    {
        LiquidGrid3D grid = Grid(32, 32, 32);
        grid.Write(16, 31, 16, WaterCell(8));
        var sink = new RecorderSink();
        LiquidFlowSolver solver = Solver(grid, sink: sink);

        LiquidFlowStats stats = solver.Step();

        Assert.True(stats.VisitedCells <= 3, $"Одинокая ячейка не должна тянуть весь мир: посещений {stats.VisitedCells}.");
        Assert.True(grid.DirtyCount <= 16, $"Грязный набор должен оставаться локальным: {grid.DirtyCount} из {grid.CellCount}.");
        Assert.False(stats.ChangedBounds.IsEmpty);
        Assert.Single(sink.Regions);
    }

    // ------------------------------------------------------------------ испарение и тривиальные уровни

    [Fact]
    public void Evaporation_RemovesOneUnitPerTick_WhenCertain()
    {
        LiquidGrid3D grid = Grid(1, 1, 1);
        grid.Write(0, 0, 0, WaterCell(8));
        LiquidFlowSolver solver = Solver(grid, CatalogWithWater(s => s with { EvaporationChance = 1.0 }));

        solver.Step();
        Assert.Equal(7, grid.LevelAt(0, 0, 0));

        Run(solver, 7);
        Assert.Equal(0, grid.LevelAt(0, 0, 0));
        Assert.True(grid.Read(0, 0, 0).LiquidId.IsNone, "Нулевой уровень обязан сбросить идентификатор жидкости.");
    }

    [Fact]
    public void TrivialLevels_AreCleared()
    {
        LiquidGrid3D grid = Grid(2, 1, 1);
        grid.Write(0, 0, 0, WaterCell(2));
        grid.Write(1, 0, 0, WaterCell(3));
        LiquidFlowSolver solver = Solver(grid, CatalogWithWater(s => s with { Trivial = 2 }));

        solver.Step();

        Assert.Equal(0, grid.LevelAt(0, 0, 0));
        Assert.Equal(3, grid.LevelAt(1, 0, 0));
    }

    [Fact]
    public void ZeroLevel_ClearsStaleLiquidId()
    {
        LiquidGrid3D grid = Grid(1, 1, 1);
        grid.Write(0, 0, 0, new LiquidCell { LiquidId = LiquidId.Water, Level = 0 });
        LiquidFlowSolver solver = Solver(grid);

        solver.Step();

        Assert.Equal(0, grid.LevelAt(0, 0, 0));
        Assert.True(grid.Read(0, 0, 0).LiquidId.IsNone);
        Assert.True(grid.Read(0, 0, 0).IsEmpty);
    }

    // ------------------------------------------------------------------ блоки и взаимодействия

    [Fact]
    public void BlockGeneration_IsDeterministic_AndWritesMaterial()
    {
        static (LiquidGrid3D Grid, List<(int X, int Y, int Z, int MaterialId)> Tiles) RunOnce()
        {
            LiquidGrid3D grid = Grid(1, 1, 1);
            grid.Write(0, 0, 0, LavaCell(2));
            LiquidCatalog catalog = LiquidCatalog.Default.With(new LiquidSettings
            {
                Id = LiquidId.Lava,
                Title = "лава",
                BlockGenerationChance = 1.0,
                MinBlockLevel = 3,
                BlockMaterialId = LiquidBlockMaterials.Basalt,
            });
            var sink = new RecorderSink();
            LiquidFlowSolver solver = Solver(grid, catalog, sink);
            solver.Step();
            return (grid, sink.Tiles);
        }

        (LiquidGrid3D firstGrid, List<(int X, int Y, int Z, int MaterialId)> firstTiles) = RunOnce();
        (LiquidGrid3D secondGrid, List<(int X, int Y, int Z, int MaterialId)> secondTiles) = RunOnce();

        Assert.True(firstGrid.Read(0, 0, 0).Solid, "Лужа лавы обязана застыть в блок.");
        Assert.Equal(0, firstGrid.LevelAt(0, 0, 0));
        Assert.Single(firstTiles);
        Assert.Equal((0, 0, 0, LiquidBlockMaterials.Basalt), firstTiles[0]);
        Assert.Equal(firstTiles, secondTiles);
        AssertSameState(firstGrid, secondGrid);
    }

    [Fact]
    public void LavaWater_Interaction_FormsStoneBlock()
    {
        LiquidGrid3D grid = Grid(2, 1, 1);
        grid.Write(0, 0, 0, WaterCell(4));
        grid.Write(1, 0, 0, LavaCell(4));
        var sink = new RecorderSink();
        LiquidFlowSolver solver = Solver(grid, LiquidCatalog.Default, sink);

        Run(solver, 3);

        Assert.True(grid.Read(1, 0, 0).Solid, "Лава + вода должны дать камень.");
        Assert.Equal(0, grid.LevelAt(0, 0, 0));
        Assert.Equal(0, grid.LevelAt(1, 0, 0));
        Assert.Contains((1, 0, 0, LiquidBlockMaterials.Stone), sink.Tiles);
    }

    [Fact]
    public void AcidWater_Interaction_ChangesLiquid()
    {
        LiquidGrid3D grid = Grid(2, 1, 1);
        grid.Write(0, 0, 0, WaterCell(4));
        grid.Write(1, 0, 0, AcidCell(4));
        LiquidFlowSolver solver = Solver(grid, LiquidCatalog.Default);

        LiquidFlowStats stats = solver.Step();

        Assert.Equal(LiquidId.Water, grid.LiquidAt(1, 0, 0));
        Assert.Equal(LiquidId.Water, grid.LiquidAt(0, 0, 0));
        Assert.Equal(4, grid.LevelAt(1, 0, 0) + grid.LevelAt(0, 0, 0));
        Assert.True(stats.ReactedUnits > 0);
        Assert.Equal(0, stats.BlocksFormed);
    }

    // ------------------------------------------------------------------ каталог

    [Fact]
    public void Catalog_Defaults_ContainWaterLavaAcid_AndResolveFlowsAs()
    {
        LiquidCatalog catalog = LiquidCatalog.Default;

        Assert.Equal(3, catalog.Count);
        Assert.True(catalog.TryGet(LiquidId.Water, out LiquidSettings water));
        Assert.True(catalog.TryGet(LiquidId.Lava, out LiquidSettings lava));
        Assert.True(catalog.TryGet(LiquidId.Acid, out LiquidSettings acid));
        Assert.Equal("вода", water.Title);
        Assert.Equal("лава", lava.Title);

        // Кислота течёт по профилю воды, но испаряется по-своему.
        LiquidSettings acidFlow = catalog.ResolveFlow(LiquidId.Acid);
        Assert.Equal(water.Full, acidFlow.Full);
        Assert.Equal(water.OverflowFull, acidFlow.OverflowFull);
        Assert.Equal(water.Max, acidFlow.Max);
        Assert.Equal(water.DownUnits, acidFlow.DownUnits);
        Assert.Equal(acid.EvaporationChance, acidFlow.EvaporationChance);

        Assert.Throws<KeyNotFoundException>(() => catalog.Get(new LiquidId(42)));
        Assert.False(catalog.TryGetInteraction(LiquidId.Water, LiquidId.Water, out _));

        // Порядок регистрации пар не важен, дубликат пары — ошибка.
        LiquidInteraction lavaWater = catalog.Interactions[0];
        Assert.True(catalog.TryGetInteraction(LiquidId.Water, LiquidId.Lava, out LiquidInteraction same));
        Assert.Equal(lavaWater.BlockMaterialId, same.BlockMaterialId);
        Assert.Throws<ArgumentException>(() => catalog.WithInteraction(new LiquidInteraction
        {
            First = LiquidId.Water,
            Second = LiquidId.Lava,
            ProducesSolid = true,
            BlockMaterialId = LiquidBlockMaterials.Stone,
        }));
    }

    [Fact]
    public void Catalog_RejectsBrokenSettings()
    {
        // Конструктор каталога «причёсывает» числа (Clamped), но явная проверка ловит ошибки данных.
        Assert.Throws<ArgumentException>(() => new LiquidSettings
        {
            Id = LiquidId.Water,
            Title = "вода",
            Full = 8,
            OverflowFull = 4,
            Max = 6,
        }.Validate());

        Assert.Throws<ArgumentException>(() => new LiquidSettings
        {
            Id = LiquidId.None,
            Title = "ничто",
        }.Validate());

        Assert.Throws<ArgumentException>(() => new LiquidCatalog(new[]
        {
            new LiquidSettings { Id = LiquidId.Water, Title = "вода" },
            new LiquidSettings { Id = LiquidId.Water, Title = "вода дважды" },
        }));

        Assert.Throws<ArgumentException>(() => new LiquidInteraction
        {
            First = LiquidId.Water,
            Second = LiquidId.Water,
            ProducesSolid = true,
            BlockMaterialId = LiquidBlockMaterials.Stone,
        }.Validate());
    }
}