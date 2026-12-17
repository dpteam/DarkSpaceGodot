using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Attractors;
using DarkSpace.Core.Seamless;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты бесшовного мира для Аттракторов: якоря, LOD, стриминг, бюджеты LowSpec, отсутствие сцен/телепортов.</summary>
public sealed class AttractorsSeamlessTests
{
    private const ulong Seed = 0x51A7UL;

    [Fact]
    public void Anchors_AreStableDeterministicAndUnique()
    {
        var seen = new HashSet<WorldAnchorId>();
        for (int i = 1; i <= 256; i++)
        {
            WorldAnchorId anchor = AttractorSeamless.AnchorId(-i);
            Assert.False(anchor.IsNone);
            Assert.Equal(anchor, AttractorSeamless.AnchorId(-i));
            Assert.Equal(anchor, WorldAnchorId.FromStableKey("attractor:" + (-i)));
            Assert.Equal("attractor:" + (-i), AttractorSeamless.AnchorStableKey(-i));
            Assert.True(seen.Add(anchor));
        }

        Assert.Equal(256, seen.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => AttractorSeamless.AnchorId(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => AttractorSeamless.AnchorStableKey(-257));
        Assert.Equal(63241.077, AttractorSeamless.AuPerLightYear);
        Assert.Equal(100.0, AttractorSeamless.AuToLy(AttractorSeamless.LyToAu(100.0)), 6);
    }

    [Fact]
    public void Transform_ConvertsLightYearsToAu()
    {
        AttractorNode node = AttractorGenerator.Generate(Seed, -50);
        WorldTransform transform = AttractorSeamless.Transform(node);
        Assert.True(transform.IsFinite);
        Assert.Equal(AttractorSeamless.LyToAu(node.X), transform.PositionAu.X, 3);
        Assert.Equal(AttractorSeamless.LyToAu(node.Y), transform.PositionAu.Y, 3);
        Assert.Equal(AttractorSeamless.LyToAu(node.Z), transform.PositionAu.Z, 3);
        Assert.Throws<ArgumentNullException>(() => AttractorSeamless.Transform(null!));
    }

    [Fact]
    public void LodPolicy_IsMonotonicAndCullsBeyondMaxDistance()
    {
        AttractorNode node = AttractorGenerator.Generate(Seed, -100);
        SeamlessLodDecision near = AttractorSeamless.EvaluateLod(node, 2000.0);
        SeamlessLodDecision mid = AttractorSeamless.EvaluateLod(node, 100000.0);
        SeamlessLodDecision far = AttractorSeamless.EvaluateLod(node, 900000.0);
        Assert.True(near.Visible);
        Assert.True(mid.Visible);
        Assert.False(far.Visible);
        Assert.True(near.Detail > mid.Detail);
        Assert.True(mid.Detail >= far.Detail);
        Assert.Equal(SeamlessLodClass.Exotic, near.Class);
        Assert.InRange(near.Detail, 0.0, 1.0);

        SeamlessLodDecision lowSpec = AttractorSeamless.EvaluateLod(node, 100000.0, 0.5);
        Assert.True(lowSpec.Detail <= mid.Detail + 1e-9);
        SeamlessLodDecision coarse = AttractorSeamless.EvaluateLod(node, 100000.0, 0.35);
        Assert.True(coarse.Detail <= lowSpec.Detail + 1e-9);
    }

    [Fact]
    public void StreamTarget_HasExoticClassAndBoundedBudgetEstimate()
    {
        AttractorNode node = AttractorGenerator.Generate(Seed, -200);
        SeamlessStreamTarget target = AttractorSeamless.StreamTarget(node, visible: false);
        Assert.Equal(AttractorSeamless.AnchorId(node.SignedIndex), target.AnchorId);
        Assert.Equal(SeamlessLodClass.Exotic, target.LodClass);
        Assert.True(target.RadiusAu > 0);
        Assert.InRange(target.Importance, 0.0, 1.0);
        Assert.False(target.Visible);
        Assert.Equal(1, target.ChunkCount);
        Assert.True(target.Triangles > 0);
        Assert.True(target.MemoryBytes > 0);
        Assert.Throws<ArgumentNullException>(() => AttractorSeamless.StreamTarget(null!));
    }

    [Fact]
    public void StreamingSetup_RegistersAll256AnchorsAndTargets()
    {
        var layer = new AttractorLayer(Seed);
        AttractorStreamingSetup setup = AttractorSeamless.CreateStreamingSetup(layer);
        Assert.Equal(256, setup.AnchorCount);
        Assert.Equal(257, setup.Graph.AnchorCount);
        Assert.Same(layer, setup.Layer);
        for (int i = 1; i <= 256; i++)
        {
            Assert.True(setup.TryGetAnchor(-i, out WorldAnchorId anchor));
            Assert.True(setup.Graph.Contains(anchor));
            Assert.NotNull(setup.FindNode(anchor));
            Assert.Equal(-i, setup.FindNode(anchor)!.SignedIndex);
            Assert.True(setup.Graph.TryGetAnchor(anchor, out WorldAnchorInfo info));
            Assert.Equal(AnchorKind.Exotic, info.Kind);
            Assert.Equal(setup.Graph.SystemRootId, info.ParentId);
            Assert.True(setup.Planner.TryGetTarget(anchor, out SeamlessStreamTarget? target));
            Assert.NotNull(target);
            Assert.Equal(SeamlessLodClass.Exotic, target!.LodClass);
        }

        Assert.False(setup.TryGetAnchor(0, out _));
        Assert.Null(setup.FindNode(WorldAnchorId.None));
        Assert.Equal(0, setup.Planner.ResidentCount);
        Assert.Equal(0, setup.Planner.PendingCount);
    }

    [Fact]
    public void PlanFrame_IsDeterministicAndRespectsBudget()
    {
        var setupA = AttractorSeamless.CreateStreamingSetup(new AttractorLayer(Seed));
        var setupB = AttractorSeamless.CreateStreamingSetup(new AttractorLayer(Seed));
        setupA.TryGetAnchor(-1, out WorldAnchorId camera);
        setupB.TryGetAnchor(-1, out WorldAnchorId cameraB);
        Assert.Equal(camera, cameraB);

        SeamlessFramePlan firstA = setupA.PlanFrame(camera, 0.0);
        SeamlessFramePlan firstB = setupB.PlanFrame(cameraB, 0.0);
        Assert.Equal(AttractorSeamlessBudget.Default.MaxObjectsPerFrame, firstA.Budget.MaxObjectsPerFrame);
        Assert.True(firstA.UsedObjects <= firstA.Budget.MaxObjectsPerFrame);
        Assert.True(firstA.ToGenerate.Count <= firstA.Budget.MaxObjectsPerFrame);
        Assert.NotEmpty(firstA.ToGenerate);
        Assert.Equal(firstA.ToGenerate.Select(t => t.AnchorId), firstB.ToGenerate.Select(t => t.AnchorId));
        Assert.Equal(firstA.ToGenerate.Count, firstB.ToGenerate.Count);
        Assert.Equal(firstA.Pending.Count, firstB.Pending.Count);

        for (int frame = 0; frame < 12; frame++)
        {
            SeamlessFramePlan plan = setupA.PlanFrame(camera, frame * 0.1);
            Assert.True(plan.UsedObjects <= plan.Budget.MaxObjectsPerFrame);
            Assert.True(plan.UsedChunks <= plan.Budget.MaxChunksPerFrame);
            Assert.True(plan.UsedTriangles <= plan.Budget.MaxTrianglesPerFrame);
            Assert.True(setupA.Planner.ResidentCount <= plan.Budget.MaxCachedObjects);
            Assert.All(plan.ToGenerate, t => Assert.Equal(SeamlessLodClass.Exotic, t.LodClass));
        }
    }

    [Fact]
    public void Budgets_LowSpecCapsAndNoSceneOrTeleportApis()
    {
        SeamlessStreamingBudget clampedDefault = AttractorSeamlessBudget.Clamp(null);
        Assert.Equal(AttractorSeamlessBudget.Default.MaxObjectsPerFrame, clampedDefault.MaxObjectsPerFrame);
        SeamlessStreamingBudget lowSpec = AttractorSeamlessBudget.Clamp(new SeamlessStreamingBudget
        {
            MaxObjectsPerFrame = 250,
            MaxCachedObjects = 4000,
            LodDetailScale = 4.0,
            MaxTrianglesPerFrame = 3_000_000,
        }, lowSpec: true);
        Assert.True(lowSpec.MaxObjectsPerFrame <= AttractorSeamlessBudget.LowSpec.MaxObjectsPerFrame);
        Assert.True(lowSpec.MaxObjectsPerFrame <= 2);
        Assert.True(lowSpec.MaxCachedObjects <= 16);
        Assert.True(lowSpec.LodDetailScale <= 0.5);
        Assert.True(lowSpec.MaxTrianglesPerFrame <= AttractorSeamlessBudget.LowSpec.MaxTrianglesPerFrame);

        var setup = AttractorSeamless.CreateStreamingSetup(new AttractorLayer(Seed));
        setup.TryGetAnchor(-1, out WorldAnchorId camera);
        SeamlessFramePlan plan = setup.PlanFrame(camera, 1.0, null, lowSpec: true);
        Assert.True(plan.UsedObjects <= 2);
        Assert.True(plan.Budget.LodDetailScale <= 0.5);

        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root));
        string[] files = System.IO.Directory.GetFiles(
            System.IO.Path.Combine(root!, "src", "Core", "Attractors"), "*.cs");
        string[] forbidden = { "ChangeScene", "Teleport", "LoadingScreen", "SceneTree" };
        foreach (string file in files)
        {
            string text = System.IO.File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }

        Assert.Contains(files, file => file.EndsWith("AttractorSeamless.cs", StringComparison.Ordinal));
    }

    private static string? FindRepoRoot()
    {
        System.IO.DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}
