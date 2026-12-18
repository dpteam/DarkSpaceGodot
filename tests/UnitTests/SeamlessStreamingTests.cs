using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Data;
using DarkSpace.Core.Seamless;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты бюджета стриминга, детерминированной очереди генерации и PlanFrame.</summary>
public sealed class SeamlessStreamingTests
{
    private const double EarthRadiusAu = 4.258750455597227e-5;
    private const double StationRadiusAu = 1.3369e-8;

    [Fact]
    public void StreamingBudget_ClampsAllFields_IncludingNonFinite()
    {
        Assert.Equal(SeamlessStreamingBudget.Default, SeamlessStreamingBudget.Default.Clamped());

        var raw = new SeamlessStreamingBudget
        {
            MaxObjectsPerFrame = -5,
            MaxChunksPerFrame = 999_999,
            MaxTrianglesPerFrame = -1,
            MaxMemoryBytesPerFrame = long.MaxValue,
            MaxCachedObjects = -2,
            MaxCachedChunks = 999_999,
            MaxCachedTriangles = 999_999_999,
            MaxCachedMemoryBytes = long.MaxValue,
            GenerationSpeedMultiplier = 123.0,
            LodDetailScale = -4.0,
        };
        SeamlessStreamingBudget clamped = raw.Clamped();
        Assert.Equal(0, clamped.MaxObjectsPerFrame);
        Assert.Equal(SeamlessStreamingBudget.MaxChunksPerFrameCap, clamped.MaxChunksPerFrame);
        Assert.Equal(0, clamped.MaxTrianglesPerFrame);
        Assert.Equal(SeamlessStreamingBudget.MaxMemoryBytesPerFrameCap, clamped.MaxMemoryBytesPerFrame);
        Assert.Equal(0, clamped.MaxCachedObjects);
        Assert.Equal(SeamlessStreamingBudget.MaxCachedChunksCap, clamped.MaxCachedChunks);
        Assert.Equal(SeamlessStreamingBudget.MaxCachedTrianglesCap, clamped.MaxCachedTriangles);
        Assert.Equal(SeamlessStreamingBudget.MaxCachedMemoryBytesCap, clamped.MaxCachedMemoryBytes);
        Assert.Equal(SeamlessStreamingBudget.MaxSpeedMultiplier, clamped.GenerationSpeedMultiplier);
        Assert.Equal(SeamlessStreamingBudget.MinLodDetailScale, clamped.LodDetailScale);

        SeamlessStreamingBudget nonFinite = new SeamlessStreamingBudget
        {
            GenerationSpeedMultiplier = double.NaN,
            LodDetailScale = double.NaN,
        }.Clamped();
        Assert.Equal(1.0, nonFinite.GenerationSpeedMultiplier);
        Assert.Equal(1.0, nonFinite.LodDetailScale);

        Assert.Equal(0.0, new SeamlessStreamingBudget { GenerationSpeedMultiplier = -3.0 }.Clamped().GenerationSpeedMultiplier);
        Assert.Equal(SeamlessStreamingBudget.MaxSpeedMultiplier, new SeamlessStreamingBudget { GenerationSpeedMultiplier = double.PositiveInfinity }.Clamped().GenerationSpeedMultiplier);
        Assert.Equal(SeamlessStreamingBudget.MaxLodDetailScale, new SeamlessStreamingBudget { LodDetailScale = 999.0 }.Clamped().LodDetailScale);
        Assert.Equal(0, new SeamlessStreamingBudget { MaxObjectsPerFrame = 0 }.Clamped().MaxObjectsPerFrame);
    }

    [Fact]
    public void GenerationQueue_OrdersByPriorityAndIsDeterministic()
    {
        SeamlessGenerationQueue first = BuildQueue(reverse: false);
        SeamlessGenerationQueue second = BuildQueue(reverse: true);

        var budget = new SeamlessStreamingBudget
        {
            MaxObjectsPerFrame = 10,
            MaxChunksPerFrame = 100,
            MaxTrianglesPerFrame = 100_000,
            MaxMemoryBytesPerFrame = 10_000_000,
        };
        SeamlessGenerationBatch batchFirst = first.Drain(budget, 7);
        SeamlessGenerationBatch batchSecond = second.Drain(budget, 7);
        Assert.Equal(7, batchFirst.Frame);
        Assert.Equal(4, batchFirst.UsedObjects);
        Assert.Equal(0, batchFirst.RemainingCount);
        Assert.Equal(new[] { new WorldAnchorId(10), new WorldAnchorId(20), new WorldAnchorId(30), new WorldAnchorId(40) }, Anchors(batchFirst.Started));
        Assert.Equal(Anchors(batchFirst.Started), Anchors(batchSecond.Started));
        Assert.Equal(4, batchFirst.UsedChunks);
        Assert.Equal(400, batchFirst.UsedTriangles);
        Assert.Equal(4_000, batchFirst.UsedMemoryBytes);
        Assert.Equal(0, first.Count);

        // Замена задачи того же якоря и отмена.
        Assert.True(first.Enqueue(MakeTask(10, 0.95, band: 2)));
        Assert.False(first.Enqueue(MakeTask(10, 0.96, band: 2)));
        Assert.True(first.Contains(new WorldAnchorId(10)));
        Assert.True(first.TryGetPending(new WorldAnchorId(10), out SeamlessGenerationTask pending));
        Assert.Equal(0.96, pending.Priority);
        Assert.Equal(2, pending.LodBand);
        Assert.Equal(1, first.Cancel(new WorldAnchorId(10)));
        Assert.Equal(0, first.Cancel(new WorldAnchorId(10)));
        Assert.False(first.Contains(new WorldAnchorId(10)));
        first.Clear();
        Assert.Equal(0, first.Count);
    }

    [Fact]
    public void GenerationQueue_ValidatesInput()
    {
        var queue = new SeamlessGenerationQueue();
        Assert.Throws<ArgumentException>(() => queue.Enqueue(MakeTask(WorldAnchorId.None, 1.0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => queue.Enqueue(MakeTask(new WorldAnchorId(1), double.NaN)));
        Assert.Throws<ArgumentOutOfRangeException>(() => queue.Enqueue(MakeTask(new WorldAnchorId(1), double.PositiveInfinity)));
        Assert.Throws<ArgumentOutOfRangeException>(() => queue.Enqueue(MakeTask(new WorldAnchorId(1), 1.0, band: -1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => queue.Enqueue(MakeTask(new WorldAnchorId(1), 1.0, detail: 1.5)));
        Assert.Throws<ArgumentOutOfRangeException>(() => queue.Enqueue(MakeTask(new WorldAnchorId(1), 1.0, chunks: -1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => queue.Enqueue(MakeTask(new WorldAnchorId(1), 1.0, triangles: -1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => queue.Enqueue(MakeTask(new WorldAnchorId(1), 1.0, memory: -1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => queue.Enqueue(MakeTask(new WorldAnchorId(1), 1.0, lodClass: (SeamlessLodClass)999)));
        Assert.Throws<ArgumentNullException>(() => queue.Drain(null!, 0));
        Assert.Equal(0, queue.Cancel(WorldAnchorId.None));
    }

    [Fact]
    public void GenerationQueue_Drain_SkipsOversizedTasksAndScalesWithSpeed()
    {
        var queue = new SeamlessGenerationQueue();
        queue.Enqueue(MakeTask(1, 0.9, chunks: 1, triangles: 100, memory: 1_000));
        queue.Enqueue(MakeTask(2, 0.8, chunks: 1, triangles: 100, memory: 1_000));
        queue.Enqueue(MakeTask(3, 0.7, chunks: 1, triangles: 40, memory: 500));
        var budget = new SeamlessStreamingBudget
        {
            MaxObjectsPerFrame = 2,
            MaxChunksPerFrame = 2,
            MaxTrianglesPerFrame = 150,
            MaxMemoryBytesPerFrame = 2_000,
        };

        SeamlessGenerationBatch first = queue.Drain(budget, 1);
        Assert.Equal(new[] { new WorldAnchorId(1), new WorldAnchorId(3) }, Anchors(first.Started));
        Assert.Equal(2, first.UsedObjects);
        Assert.Equal(2, first.UsedChunks);
        Assert.Equal(140, first.UsedTriangles);
        Assert.Equal(1_500, first.UsedMemoryBytes);
        Assert.Equal(1, first.RemainingCount);

        SeamlessGenerationBatch second = queue.Drain(budget, 2);
        Assert.Equal(new[] { new WorldAnchorId(2) }, Anchors(second.Started));
        Assert.Equal(0, second.RemainingCount);

        // Задача, не влезающая в чанки, остаётся ждать.
        var chunkQueue = new SeamlessGenerationQueue();
        chunkQueue.Enqueue(MakeTask(1, 0.9, chunks: 2, triangles: 10, memory: 10));
        chunkQueue.Enqueue(MakeTask(2, 0.1, chunks: 1, triangles: 10, memory: 10));
        SeamlessGenerationBatch chunkBatch = chunkQueue.Drain(new SeamlessStreamingBudget
        {
            MaxObjectsPerFrame = 1,
            MaxChunksPerFrame = 1,
            MaxTrianglesPerFrame = 100,
            MaxMemoryBytesPerFrame = 1_000,
        }, 1);
        Assert.Equal(new[] { new WorldAnchorId(2) }, Anchors(chunkBatch.Started));
        Assert.Equal(1, chunkBatch.RemainingCount);

        // Память как ограничитель: большая задача пропускается, маленькая проходит.
        var memoryQueue = new SeamlessGenerationQueue();
        memoryQueue.Enqueue(MakeTask(1, 0.9, chunks: 1, triangles: 10, memory: 900));
        memoryQueue.Enqueue(MakeTask(2, 0.8, chunks: 1, triangles: 10, memory: 900));
        memoryQueue.Enqueue(MakeTask(3, 0.7, chunks: 1, triangles: 10, memory: 50));
        SeamlessGenerationBatch memoryBatch = memoryQueue.Drain(new SeamlessStreamingBudget
        {
            MaxObjectsPerFrame = 10,
            MaxChunksPerFrame = 10,
            MaxTrianglesPerFrame = 100,
            MaxMemoryBytesPerFrame = 1_000,
        }, 1);
        Assert.Equal(new[] { new WorldAnchorId(1), new WorldAnchorId(3) }, Anchors(memoryBatch.Started));
        Assert.Equal(950, memoryBatch.UsedMemoryBytes);

        // Множитель скорости генерации.
        var baseBudget = new SeamlessStreamingBudget
        {
            MaxObjectsPerFrame = 4,
            MaxChunksPerFrame = 20,
            MaxTrianglesPerFrame = 100_000,
            MaxMemoryBytesPerFrame = 1_000_000,
        };
        Assert.Equal(0, BuildFiveTaskQueue().Drain(baseBudget with { GenerationSpeedMultiplier = 0.0 }, 1).UsedObjects);
        Assert.Equal(2, BuildFiveTaskQueue().Drain(baseBudget with { GenerationSpeedMultiplier = 0.5 }, 1).UsedObjects);
        Assert.Equal(4, BuildFiveTaskQueue().Drain(baseBudget, 1).UsedObjects);
        Assert.Equal(5, BuildFiveTaskQueue().Drain(baseBudget with { GenerationSpeedMultiplier = 2.0 }, 1).UsedObjects);
    }

    [Fact]
    public void PlanFrame_GeneratesUpdatesUnloads_AndIsDeterministicAcrossRuns()
    {
        List<string> firstRun = RunPlannerScenario();
        List<string> secondRun = RunPlannerScenario();
        Assert.Equal(firstRun, secondRun);
        Assert.Equal(5, firstRun.Count);
        Assert.Equal("frame=1 gen=10,20 update=10,20 unload= pending= cancel= hits=0 misses=2 used=2/2/5000/150000", firstRun[0]);
        Assert.Equal("frame=2 gen= update=10,20 unload= pending= cancel= hits=2 misses=0 used=0/0/0/0", firstRun[1]);
        Assert.Equal("frame=3 gen= update= unload=10,20 pending= cancel= hits=0 misses=0 used=0/0/0/0", firstRun[2]);
        Assert.Equal("frame=4 gen=10,20 update=10,20 unload= pending= cancel= hits=0 misses=2 used=2/2/5000/150000", firstRun[3]);
        Assert.Equal("frame=5 gen= update=10,20 unload= pending= cancel= hits=2 misses=0 used=0/0/0/0", firstRun[4]);
    }

    [Fact]
    public void PlanFrame_PrioritizesVisibilityImportanceAndProximity()
    {
        // Видимая цель важнее близкой, но невидимой.
        {
            WorldAnchorGraph graph = NewCameraGraph(out WorldAnchorId camera);
            var nearInvisible = new WorldAnchorId(10);
            var fartherVisible = new WorldAnchorId(20);
            graph.AddAnchor(nearInvisible, AnchorKind.Planet, null, WorldTransform.FromPosition(new Vector3D(0.0001, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
            graph.AddAnchor(fartherVisible, AnchorKind.Planet, null, WorldTransform.FromPosition(new Vector3D(0.01, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
            var planner = new SeamlessStreamingPlanner(graph);
            planner.RegisterTarget(new SeamlessStreamTarget(nearInvisible, SeamlessLodClass.Planet, EarthRadiusAu, Importance: 0.5, Visible: false));
            planner.RegisterTarget(new SeamlessStreamTarget(fartherVisible, SeamlessLodClass.Planet, EarthRadiusAu, Importance: 0.5, Visible: true));
            SeamlessFramePlan plan = planner.PlanFrame(camera, 0, OneObjectBudget());
            Assert.Equal(new[] { fartherVisible }, Anchors(plan.ToGenerate));
            Assert.Single(plan.Pending);
            Assert.Equal(nearInvisible, plan.Pending[0].AnchorId);
        }

        // Важность важнее числового порядка идентификаторов.
        {
            WorldAnchorGraph graph = NewCameraGraph(out WorldAnchorId camera);
            var lowImportance = new WorldAnchorId(5);
            var highImportance = new WorldAnchorId(7);
            graph.AddAnchor(lowImportance, AnchorKind.Planet, null, WorldTransform.FromPosition(new Vector3D(0.001, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
            graph.AddAnchor(highImportance, AnchorKind.Planet, null, WorldTransform.FromPosition(new Vector3D(0.001, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
            var planner = new SeamlessStreamingPlanner(graph);
            planner.RegisterTarget(new SeamlessStreamTarget(lowImportance, SeamlessLodClass.Planet, EarthRadiusAu, Importance: 0.0));
            planner.RegisterTarget(new SeamlessStreamTarget(highImportance, SeamlessLodClass.Planet, EarthRadiusAu, Importance: 1.0));
            SeamlessFramePlan plan = planner.PlanFrame(camera, 0, OneObjectBudget());
            Assert.Equal(new[] { highImportance }, Anchors(plan.ToGenerate));
            Assert.Equal(lowImportance, plan.Pending[0].AnchorId);
        }

        // Близость важнее порядка идентификаторов.
        {
            WorldAnchorGraph graph = NewCameraGraph(out WorldAnchorId camera);
            var far = new WorldAnchorId(5);
            var near = new WorldAnchorId(9);
            graph.AddAnchor(far, AnchorKind.Planet, null, WorldTransform.FromPosition(new Vector3D(0.01, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
            graph.AddAnchor(near, AnchorKind.Planet, null, WorldTransform.FromPosition(new Vector3D(0.0001, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
            var planner = new SeamlessStreamingPlanner(graph);
            planner.RegisterTarget(new SeamlessStreamTarget(far, SeamlessLodClass.Planet, EarthRadiusAu, Importance: 0.5));
            planner.RegisterTarget(new SeamlessStreamTarget(near, SeamlessLodClass.Planet, EarthRadiusAu, Importance: 0.5));
            SeamlessFramePlan plan = planner.PlanFrame(camera, 0, OneObjectBudget());
            Assert.Equal(new[] { near }, Anchors(plan.ToGenerate));
            Assert.Equal(far, plan.Pending[0].AnchorId);
        }
    }

    [Fact]
    public void PlanFrame_CancelsPendingOnBandChange_AndEvictsOnUnload()
    {
        var graph = new WorldAnchorGraph();
        var camera = new WorldAnchorId(100);
        var planet = new WorldAnchorId(10);
        graph.AddAnchor(camera, AnchorKind.Ship, null, WorldTransform.Identity);
        graph.AddAnchor(planet, AnchorKind.Planet, null, WorldTransform.FromPosition(new Vector3D(0.001, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
        var planner = new SeamlessStreamingPlanner(graph);
        planner.RegisterTarget(new SeamlessStreamTarget(planet, SeamlessLodClass.Planet, EarthRadiusAu));
        SeamlessStreamingBudget noGeneration = OneObjectBudget() with { MaxObjectsPerFrame = 0 };

        SeamlessFramePlan first = planner.PlanFrame(camera, 0, noGeneration);
        Assert.Empty(first.ToGenerate);
        Assert.Single(first.Pending);
        int firstBand = first.Pending[0].LodBand;
        Assert.Equal(1, first.CacheMisses);
        Assert.Equal(0, planner.ResidentCount);

        // Смена полосы LOD отменяет старую ожидающую задачу и ставит новую.
        graph.SetLocalTransform(camera, WorldTransform.FromPosition(new Vector3D(-0.02, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
        SeamlessFramePlan second = planner.PlanFrame(camera, 0, noGeneration);
        Assert.Equal(new[] { planet }, second.CancelledAnchors);
        Assert.Single(second.Pending);
        Assert.NotEqual(firstBand, second.Pending[0].LodBand);
        Assert.Equal(1, planner.TotalCancelledTasks);
        Assert.Equal(2, planner.CacheMisses);

        // Выход за максимальную дистанцию отменяет ожидающую задачу.
        graph.SetLocalTransform(camera, WorldTransform.FromPosition(new Vector3D(-200, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
        SeamlessFramePlan third = planner.PlanFrame(camera, 0, noGeneration);
        Assert.Empty(third.Pending);
        Assert.Equal(new[] { planet }, third.CancelledAnchors);
        Assert.Equal(2, planner.TotalCancelledTasks);

        // Возврат в зону и генерация с бюджетом.
        graph.SetLocalTransform(camera, WorldTransform.Identity);
        SeamlessFramePlan fourth = planner.PlanFrame(camera, 0, OneObjectBudget());
        Assert.Equal(new[] { planet }, Anchors(fourth.ToGenerate));
        Assert.Single(fourth.ToUpdate);
        Assert.Equal(firstBand, fourth.ToGenerate[0].LodBand);
        Assert.Equal(1, planner.ResidentCount);
        Assert.Equal(0, fourth.CacheHits);
        Assert.Equal(1, fourth.CacheMisses);

        // Смена полосы у резидентного объекта: старая запись выгружается, новая генерируется.
        graph.SetLocalTransform(camera, WorldTransform.FromPosition(new Vector3D(-0.02, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
        SeamlessFramePlan fifth = planner.PlanFrame(camera, 0, OneObjectBudget());
        Assert.Single(fifth.ToUnload);
        Assert.Equal(planet, fifth.ToUnload[0].AnchorId);
        Assert.Equal(firstBand, fifth.ToUnload[0].LodBand);
        Assert.Equal(new[] { planet }, Anchors(fifth.ToGenerate));
        Assert.NotEqual(firstBand, fifth.ToGenerate[0].LodBand);
        Assert.Single(fifth.ToUpdate);
        Assert.NotEqual(firstBand, fifth.ToUpdate[0].LodBand);
        Assert.Equal(1, planner.ResidentCount);

        // Урезанный кеш вытесняет резидентную запись.
        SeamlessStreamingBudget tinyCache = OneObjectBudget() with { MaxCachedMemoryBytes = 1 };
        SeamlessFramePlan sixth = planner.PlanFrame(camera, 0, tinyCache);
        Assert.Empty(sixth.ToGenerate);
        Assert.Equal(1, sixth.CacheHits);
        Assert.Single(sixth.ToUnload);
        Assert.Equal(planet, sixth.ToUnload[0].AnchorId);
        Assert.Empty(sixth.ToUpdate);
        Assert.Equal(0, planner.ResidentCount);
    }

    [Fact]
    public void PlanFrame_EnforcesCacheLimits_EvictsLowestPriorityDeterministically()
    {
        WorldAnchorGraph graph = NewCameraGraph(out WorldAnchorId camera);
        var near = new WorldAnchorId(10);
        var middle = new WorldAnchorId(20);
        var far = new WorldAnchorId(30);
        graph.AddAnchor(near, AnchorKind.Planet, null, WorldTransform.FromPosition(new Vector3D(0.001, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
        graph.AddAnchor(middle, AnchorKind.Planet, null, WorldTransform.FromPosition(new Vector3D(0.003, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
        graph.AddAnchor(far, AnchorKind.Planet, null, WorldTransform.FromPosition(new Vector3D(0.009, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));

        SeamlessStreamingBudget budget = OneObjectBudget() with
        {
            MaxObjectsPerFrame = 3,
            MaxChunksPerFrame = 10,
            MaxTrianglesPerFrame = 100_000,
            MaxMemoryBytesPerFrame = 10_000_000,
            MaxCachedObjects = 2,
        };

        string first = RunCacheScenario(graph, camera, budget, near, middle, far);
        string second = RunCacheScenario(NewGraphForTargets(camera, near, middle, far), camera, budget, near, middle, far);
        Assert.Equal(first, second);
        Assert.Contains("resident=2", first, StringComparison.Ordinal);
        Assert.Contains("unload=30", first, StringComparison.Ordinal);
        Assert.Contains("updates=10,20", first, StringComparison.Ordinal);
    }

    [Fact]
    public void GenerationQueue_DrainCompactsInOnePass_AndKeepsSortedPendingSnapshot()
    {
        // Регресс: Drain удалял задачи через List.Remove(значение) — O(k·n) и опирался на
        // полное равенство полей record struct. Теперь удаление идёт по индексу якоря,
        // а оставшиеся задачи отдаются уже отсортированными (без второго Sort на плане).
        var queue = new SeamlessGenerationQueue();
        for (int i = 1; i <= 60; i++)
        {
            queue.Enqueue(MakeTask((ulong)i, 1.0 - (i * 0.005), chunks: 1, triangles: 10, memory: 10));
        }

        var budget = new SeamlessStreamingBudget
        {
            MaxObjectsPerFrame = 12,
            MaxChunksPerFrame = 100,
            MaxTrianglesPerFrame = 1_000,
            MaxMemoryBytesPerFrame = 1_000,
        };
        SeamlessGenerationBatch batch = queue.Drain(budget, 3);

        Assert.Equal(12, batch.UsedObjects);
        Assert.Equal(48, batch.RemainingCount);
        Assert.Equal(queue.Count, batch.RemainingCount);
        Assert.Equal(queue.Pending.Count, batch.RemainingTasks.Count);
        Assert.Equal(Anchors(queue.Pending), Anchors(batch.RemainingTasks));

        // Взятые задачи ушли из очереди, оставшиеся по-прежнему находятся по индексу якоря.
        Assert.False(queue.Contains(new WorldAnchorId(1)));
        Assert.True(queue.Contains(new WorldAnchorId(60)));
        Assert.True(queue.TryGetPending(new WorldAnchorId(60), out SeamlessGenerationTask last));
        Assert.Equal(60UL, last.AnchorId.Value);

        // Повторный слив продолжает с того же места и не теряет порядок приоритета.
        SeamlessGenerationBatch second = queue.Drain(budget, 4);
        Assert.Equal(12, second.UsedObjects);
        Assert.Equal(Anchors(batch.RemainingTasks).GetRange(0, 12), Anchors(second.Started));

        // Отмена и замена задачи продолжают работать после компакции индекса.
        Assert.Equal(1, queue.Cancel(new WorldAnchorId(60)));
        Assert.Equal(0, queue.Cancel(new WorldAnchorId(60)));
        Assert.False(queue.TryGetPending(new WorldAnchorId(60), out _));
        Assert.True(queue.Enqueue(MakeTask(60, 0.99, chunks: 1, triangles: 10, memory: 10)));
        Assert.Equal(0.99, queue.Pending[0].Priority);
    }

    [Fact]
    public void PlanFrame_EvictsOverLimitCacheInDeterministicEvictionOrder()
    {
        // Регресс: TrimCacheToLimits пересчитывал суммы и искал жертву заново на каждой
        // итерации (O(n²)). Порядок вытеснения остаётся прежним: давность → приоритет → якорь.
        WorldAnchorGraph BuildGraph(out WorldAnchorId camera, out WorldAnchorId[] anchors)
        {
            WorldAnchorGraph graph = NewCameraGraph(out camera);
            anchors = new[] { new WorldAnchorId(10), new WorldAnchorId(20), new WorldAnchorId(30), new WorldAnchorId(40), new WorldAnchorId(50), new WorldAnchorId(60) };
            for (int i = 0; i < anchors.Length; i++)
            {
                graph.AddAnchor(
                    anchors[i],
                    AnchorKind.Planet,
                    null,
                    WorldTransform.FromPosition(new Vector3D(0.001, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
            }

            return graph;
        }

        static string Run(WorldAnchorGraph graph, WorldAnchorId camera, WorldAnchorId[] anchors)
        {
            var planner = new SeamlessStreamingPlanner(graph);
            for (int i = 0; i < anchors.Length; i++)
            {
                planner.RegisterTarget(new SeamlessStreamTarget(
                    anchors[i],
                    SeamlessLodClass.Planet,
                    EarthRadiusAu,
                    Importance: 0.1 + (0.1 * i),
                    ChunkCount: 1,
                    Triangles: 1_000,
                    MemoryBytes: 50_000));
            }

            SeamlessStreamingBudget budget = OneObjectBudget() with
            {
                MaxObjectsPerFrame = 6,
                MaxCachedObjects = 2,
            };
            SeamlessFramePlan plan = planner.PlanFrame(camera, 0, budget);
            Assert.Equal(6, plan.ToGenerate.Count);
            Assert.Equal(2, planner.ResidentCount);
            return $"unload={Join(Anchors(plan.ToUnload))};updates={Join(Anchors(plan.ToUpdate))}";
        }

        WorldAnchorGraph firstGraph = BuildGraph(out WorldAnchorId firstCamera, out WorldAnchorId[] firstAnchors);
        string first = Run(firstGraph, firstCamera, firstAnchors);
        WorldAnchorGraph secondGraph = BuildGraph(out WorldAnchorId secondCamera, out WorldAnchorId[] secondAnchors);
        string second = Run(secondGraph, secondCamera, secondAnchors);

        Assert.Equal(first, second);
        Assert.Equal("unload=10,20,30,40;updates=60,50", first);
    }

    [Fact]
    public void PlanFrame_BandChangeWithTinyCache_UnloadsAnchorOnlyOnce()
    {
        // Регресс: смена полосы LOD добавляла старую резиденцию в выгрузку, а кеш в том же
        // кадре вытеснял только что сгенерированную запись — якорь попадал в ToUnload дважды.
        var graph = new WorldAnchorGraph();
        var camera = new WorldAnchorId(100);
        var planet = new WorldAnchorId(10);
        graph.AddAnchor(camera, AnchorKind.Ship, null, WorldTransform.Identity);
        graph.AddAnchor(planet, AnchorKind.Planet, null, WorldTransform.FromPosition(new Vector3D(0.001, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
        var planner = new SeamlessStreamingPlanner(graph);
        planner.RegisterTarget(new SeamlessStreamTarget(planet, SeamlessLodClass.Planet, EarthRadiusAu));

        SeamlessFramePlan filled = planner.PlanFrame(camera, 0, OneObjectBudget());
        Assert.Single(filled.ToGenerate);
        Assert.Empty(filled.ToUnload);
        int filledBand = filled.ToGenerate[0].LodBand;

        // Смена полосы: старая запись выгружается, новая генерируется и сразу вытесняется кешем.
        graph.SetLocalTransform(camera, WorldTransform.FromPosition(new Vector3D(-0.02, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
        SeamlessStreamingBudget tinyCache = OneObjectBudget() with { MaxCachedMemoryBytes = 1 };
        SeamlessFramePlan plan = planner.PlanFrame(camera, 0, tinyCache);

        Assert.Single(plan.ToUnload);
        Assert.Equal(planet, plan.ToUnload[0].AnchorId);
        Assert.Equal(0, planner.ResidentCount);
        SeamlessGenerationTask generated = Assert.Single(plan.ToGenerate);
        Assert.NotEqual(filledBand, generated.LodBand);

        // Оставлена более поздняя запись (последний кадр использования/новая полоса) — выбор детерминирован.
        Assert.Equal(generated.LodBand, plan.ToUnload[0].LodBand);
        Assert.Equal(generated.FrameEnqueued, plan.ToUnload[0].LastUsedFrame);
    }

    [Fact]
    public void PlanFrame_SpeedMultiplierScalesWork_AndLandLodFeedsBudget()
    {
        // Множитель скорости: 3 цели, лимит 4 объекта/кадр.
        int countHalf = GenerateCountForSpeed(0.5);
        int countFull = GenerateCountForSpeed(1.0);
        int countDouble = GenerateCountForSpeed(2.0);
        Assert.Equal(2, countHalf);
        Assert.Equal(3, countFull); // базовая цель + остальные три = 3 цели в сцене
        Assert.Equal(3, countDouble);

        // Land LOD поставляет чанки/треугольники в бюджет стриминга.
        var graph = NewCameraGraph(out WorldAnchorId camera);
        var pad = new WorldAnchorId(10);
        const double DistanceKm = 50.0;
        graph.AddAnchor(pad, AnchorKind.Planet, null, WorldTransform.FromPosition(new Vector3D(SeamlessUnits.KilometersToAu(DistanceKm), 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
        SeamlessQualityProfile profile = SeamlessQualityProfile.ForLevel(SeamlessQualityLevel.Medium);
        SeamlessTerrainLodSample terrain = SeamlessTerrainLodPolicy.Default.Evaluate(DistanceKm, profile.TerrainLodBias);
        Assert.True(terrain.Visible);
        Assert.Equal(3, terrain.BandIndex);

        var target = new SeamlessStreamTarget(
            pad,
            SeamlessLodClass.Surface,
            RadiusAu: SeamlessUnits.KilometersToAu(6371.0),
            Importance: 1.0,
            Visible: true,
            ChunkCount: terrain.ChunkCount,
            Triangles: terrain.TotalTriangles,
            MemoryBytes: 65_536);
        var planner = new SeamlessStreamingPlanner(graph);
        planner.RegisterTarget(target);
        SeamlessStreamingBudget budget = profile.ToBudget();
        SeamlessFramePlan tooSmall = planner.PlanFrame(camera, 0, budget with { MaxChunksPerFrame = terrain.ChunkCount - 1 });
        Assert.Empty(tooSmall.ToGenerate);
        Assert.Single(tooSmall.Pending);

        SeamlessFramePlan fits = planner.PlanFrame(camera, 0, budget with { MaxChunksPerFrame = terrain.ChunkCount });
        Assert.Single(fits.ToGenerate);
        Assert.Single(fits.ToUpdate);
        Assert.Equal(terrain.ChunkCount, fits.UsedChunks);
        Assert.Equal(terrain.TotalTriangles, fits.UsedTriangles);
        Assert.Equal(terrain.TotalTriangles, fits.ToGenerate[0].Triangles);
        Assert.Equal(terrain.ChunkCount, fits.ToGenerate[0].ChunkCount);
    }

    [Fact]
    public void Planner_ValidationAndTargetRemoval()
    {
        WorldAnchorGraph graph = NewCameraGraph(out WorldAnchorId camera);
        var planner = new SeamlessStreamingPlanner(graph);
        SeamlessFramePlan empty = planner.PlanFrame(camera, 0, SeamlessStreamingBudget.Default);
        Assert.Empty(empty.ToGenerate);
        Assert.Equal(1, empty.FrameIndex);
        Assert.Throws<ArgumentNullException>(() => planner.PlanFrame(camera, 0, null!));
        Assert.Throws<KeyNotFoundException>(() => planner.PlanFrame(new WorldAnchorId(999), 0, SeamlessStreamingBudget.Default));
        Assert.Throws<KeyNotFoundException>(() => planner.RegisterTarget(new SeamlessStreamTarget(new WorldAnchorId(999), SeamlessLodClass.Ship, 1e-8)));
        Assert.Throws<ArgumentOutOfRangeException>(() => planner.RegisterTarget(new SeamlessStreamTarget(camera, SeamlessLodClass.Ship, 0.0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => planner.RegisterTarget(new SeamlessStreamTarget(camera, SeamlessLodClass.Ship, 1e-8, Importance: double.NaN)));
        Assert.Throws<ArgumentOutOfRangeException>(() => planner.RegisterTarget(new SeamlessStreamTarget(camera, SeamlessLodClass.Ship, 1e-8, ChunkCount: 0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => planner.RegisterTarget(new SeamlessStreamTarget(camera, SeamlessLodClass.Ship, 1e-8, Triangles: -1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => planner.RegisterTarget(new SeamlessStreamTarget(camera, SeamlessLodClass.Ship, 1e-8, MemoryBytes: -1)));
        Assert.False(planner.RemoveTarget(new WorldAnchorId(999)));

        var targetAnchor = new WorldAnchorId(10);
        graph.AddAnchor(targetAnchor, AnchorKind.Planet, null, WorldTransform.FromPosition(new Vector3D(0.001, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
        var target = new SeamlessStreamTarget(targetAnchor, SeamlessLodClass.Planet, EarthRadiusAu);
        planner.RegisterTarget(target);
        Assert.True(planner.TryGetTarget(targetAnchor, out SeamlessStreamTarget? registered));
        Assert.NotNull(registered);
        SeamlessFramePlan pendingPlan = planner.PlanFrame(camera, 0, OneObjectBudget() with { MaxObjectsPerFrame = 0 });
        Assert.Equal(1, planner.PendingCount);
        Assert.True(planner.RemoveTarget(targetAnchor));
        Assert.Equal(0, planner.PendingCount);
        Assert.Equal(1, planner.TotalCancelledTasks);

        // Удаление резидентной цели увеличивает счётчик вытеснений.
        planner.RegisterTarget(target);
        Assert.Single(planner.PlanFrame(camera, 0, OneObjectBudget()).ToGenerate);
        Assert.Equal(1, planner.ResidentCount);
        Assert.True(planner.RemoveTarget(targetAnchor));
        Assert.Equal(0, planner.ResidentCount);
        Assert.Equal(1, planner.TotalEvictions);
        Assert.Equal(0, planner.PendingCount);

        // Замена цели допустима.
        planner.RegisterTarget(target with { Importance = 0.9 });
        Assert.True(planner.TryGetTarget(targetAnchor, out SeamlessStreamTarget? replaced));
        Assert.Equal(0.9, replaced!.Importance);
    }

    private static SeamlessStreamingBudget OneObjectBudget() => new()
    {
        MaxObjectsPerFrame = 1,
        MaxChunksPerFrame = 10,
        MaxTrianglesPerFrame = 100_000,
        MaxMemoryBytesPerFrame = 10_000_000,
        MaxCachedObjects = 32,
        MaxCachedChunks = 64,
        MaxCachedTriangles = 1_000_000,
        MaxCachedMemoryBytes = 64_000_000,
    };

    private static WorldAnchorGraph NewCameraGraph(out WorldAnchorId camera)
    {
        var graph = new WorldAnchorGraph();
        camera = new WorldAnchorId(100);
        graph.AddAnchor(camera, AnchorKind.Ship, null, WorldTransform.Identity);
        return graph;
    }

    private static WorldAnchorGraph NewGraphForTargets(WorldAnchorId camera, params WorldAnchorId[] targets)
    {
        WorldAnchorGraph graph = NewCameraGraph(out WorldAnchorId ignored);
        Assert.Equal(camera, ignored);
        double[] positions = { 0.001, 0.003, 0.009 };
        for (int i = 0; i < targets.Length; i++)
        {
            graph.AddAnchor(
                targets[i],
                AnchorKind.Planet,
                null,
                WorldTransform.FromPosition(new Vector3D(positions[i], 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
        }

        return graph;
    }

    private static string RunCacheScenario(
        WorldAnchorGraph graph,
        WorldAnchorId camera,
        SeamlessStreamingBudget budget,
        params WorldAnchorId[] targets)
    {
        var planner = new SeamlessStreamingPlanner(graph);
        foreach (WorldAnchorId id in targets)
        {
            planner.RegisterTarget(new SeamlessStreamTarget(id, SeamlessLodClass.Planet, EarthRadiusAu, Importance: 0.5, ChunkCount: 1, Triangles: 1_000, MemoryBytes: 50_000));
        }

        SeamlessFramePlan plan = planner.PlanFrame(camera, 0, budget);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"gen={Join(Anchors(plan.ToGenerate))};updates={Join(Anchors(plan.ToUpdate))};unload={Join(Anchors(plan.ToUnload))};resident={planner.ResidentCount}");
    }

    private static int GenerateCountForSpeed(double speed)
    {
        WorldAnchorGraph graph = NewCameraGraph(out WorldAnchorId camera);
        var planner = new SeamlessStreamingPlanner(graph);
        var ids = new[] { new WorldAnchorId(10), new WorldAnchorId(20), new WorldAnchorId(30) };
        double[] positions = { 0.001, 0.002, 0.003 };
        for (int i = 0; i < ids.Length; i++)
        {
            graph.AddAnchor(ids[i], AnchorKind.Planet, null, WorldTransform.FromPosition(new Vector3D(positions[i], 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
            planner.RegisterTarget(new SeamlessStreamTarget(ids[i], SeamlessLodClass.Planet, EarthRadiusAu));
        }

        SeamlessStreamingBudget budget = OneObjectBudget() with
        {
            MaxObjectsPerFrame = 4,
            GenerationSpeedMultiplier = speed,
        };
        return planner.PlanFrame(camera, 0, budget).ToGenerate.Count;
    }

    private static List<string> RunPlannerScenario()
    {
        var graph = new WorldAnchorGraph();
        var camera = new WorldAnchorId(100);
        var nearPlanet = new WorldAnchorId(10);
        var station = new WorldAnchorId(20);
        var farPlanet = new WorldAnchorId(30);
        graph.AddAnchor(camera, AnchorKind.Ship, null, WorldTransform.Identity);
        graph.AddAnchor(nearPlanet, AnchorKind.Planet, null, WorldTransform.FromPosition(new Vector3D(0.001, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
        graph.AddAnchor(station, AnchorKind.Station, null, WorldTransform.FromKilometers(new Vector3D(0, 0, 100)));
        graph.AddAnchor(farPlanet, AnchorKind.Planet, null, WorldTransform.FromPosition(new Vector3D(150, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));

        var planner = new SeamlessStreamingPlanner(graph);
        planner.RegisterTarget(new SeamlessStreamTarget(nearPlanet, SeamlessLodClass.Planet, EarthRadiusAu, Importance: 0.8, ChunkCount: 1, Triangles: 4_000, MemoryBytes: 100_000));
        planner.RegisterTarget(new SeamlessStreamTarget(station, SeamlessLodClass.Station, StationRadiusAu, Importance: 0.5, ChunkCount: 1, Triangles: 1_000, MemoryBytes: 50_000));
        planner.RegisterTarget(new SeamlessStreamTarget(farPlanet, SeamlessLodClass.Planet, EarthRadiusAu, Importance: 0.5, ChunkCount: 1, Triangles: 4_000, MemoryBytes: 100_000));
        var budget = new SeamlessStreamingBudget
        {
            MaxObjectsPerFrame = 4,
            MaxChunksPerFrame = 6,
            MaxTrianglesPerFrame = 16_000,
            MaxMemoryBytesPerFrame = 8_000_000,
        };

        var descriptions = new List<string>();
        descriptions.Add(Describe(planner.PlanFrame(camera, 0.0, budget)));
        descriptions.Add(Describe(planner.PlanFrame(camera, 0.0, budget)));
        graph.SetLocalTransform(camera, WorldTransform.FromPosition(new Vector3D(1000, 0, 0), SeamlessDistanceUnit.AstronomicalUnit));
        descriptions.Add(Describe(planner.PlanFrame(camera, 1.0, budget)));
        graph.SetLocalTransform(camera, WorldTransform.Identity);
        descriptions.Add(Describe(planner.PlanFrame(camera, 2.0, budget)));
        descriptions.Add(Describe(planner.PlanFrame(camera, 2.0, budget)));
        return descriptions;
    }

    private static string Describe(SeamlessFramePlan plan)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"frame={plan.FrameIndex} gen={Join(Anchors(plan.ToGenerate))} update={Join(Anchors(plan.ToUpdate))} unload={Join(Anchors(plan.ToUnload))} pending={Join(Anchors(plan.Pending))} cancel={Join(plan.CancelledAnchors)} hits={plan.CacheHits} misses={plan.CacheMisses} used={plan.UsedObjects}/{plan.UsedChunks}/{plan.UsedTriangles}/{plan.UsedMemoryBytes}");

    private static SeamlessGenerationQueue BuildQueue(bool reverse)
    {
        var queue = new SeamlessGenerationQueue();
        SeamlessGenerationTask[] tasks =
        {
            MakeTask(10, 0.9),
            MakeTask(20, 0.9),
            MakeTask(30, 0.5),
            MakeTask(40, 0.5),
            MakeTask(50, 0.2),
            MakeTask(60, 0.2),
            MakeTask(70, 0.95),
            MakeTask(80, 0.95),
        };
        if (reverse)
        {
            for (int i = tasks.Length - 1; i >= 0; i--)
            {
                queue.Enqueue(tasks[i]);
            }
        }
        else
        {
            for (int i = 0; i < tasks.Length; i++)
            {
                queue.Enqueue(tasks[i]);
            }
        }

        // Оставляем 4 самые приоритетные задачи.
        queue.Cancel(new WorldAnchorId(50));
        queue.Cancel(new WorldAnchorId(60));
        queue.Cancel(new WorldAnchorId(70));
        queue.Cancel(new WorldAnchorId(80));
        return queue;
    }

    private static SeamlessGenerationQueue BuildFiveTaskQueue()
    {
        var queue = new SeamlessGenerationQueue();
        for (int i = 1; i <= 5; i++)
        {
            queue.Enqueue(MakeTask((ulong)i, 1.0 - (i * 0.01), chunks: 1, triangles: 10, memory: 10));
        }

        return queue;
    }

    private static SeamlessGenerationTask MakeTask(
        ulong anchor,
        double priority,
        int band = 1,
        double detail = 0.5,
        int chunks = 1,
        int triangles = 100,
        long memory = 1_000,
        SeamlessLodClass lodClass = SeamlessLodClass.Planet)
        => new(
            new WorldAnchorId(anchor),
            lodClass,
            band,
            detail,
            priority,
            chunks,
            triangles,
            memory,
            1);

    private static SeamlessGenerationTask MakeTask(
        WorldAnchorId anchor,
        double priority,
        int band = 1,
        double detail = 0.5,
        int chunks = 1,
        int triangles = 100,
        long memory = 1_000,
        SeamlessLodClass lodClass = SeamlessLodClass.Planet)
        => MakeTask(anchor.Value, priority, band, detail, chunks, triangles, memory, lodClass);

    private static List<WorldAnchorId> Anchors(IReadOnlyList<SeamlessGenerationTask> tasks)
    {
        var anchors = new List<WorldAnchorId>(tasks.Count);
        for (int i = 0; i < tasks.Count; i++)
        {
            anchors.Add(tasks[i].AnchorId);
        }

        return anchors;
    }

    private static List<WorldAnchorId> Anchors(IReadOnlyList<SeamlessStreamingUpdate> updates)
    {
        var anchors = new List<WorldAnchorId>(updates.Count);
        for (int i = 0; i < updates.Count; i++)
        {
            anchors.Add(updates[i].AnchorId);
        }

        return anchors;
    }

    private static List<WorldAnchorId> Anchors(IReadOnlyList<SeamlessResidentEntry> entries)
    {
        var anchors = new List<WorldAnchorId>(entries.Count);
        for (int i = 0; i < entries.Count; i++)
        {
            anchors.Add(entries[i].AnchorId);
        }

        return anchors;
    }

    private static string Join(IReadOnlyList<WorldAnchorId> ids)
    {
        var parts = new string[ids.Count];
        for (int i = 0; i < ids.Count; i++)
        {
            parts[i] = ids[i].Value.ToString(CultureInfo.InvariantCulture);
        }

        return string.Join(',', parts);
    }
}
