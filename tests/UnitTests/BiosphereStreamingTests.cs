using System;
using System.Collections.Generic;
using DarkSpace.Core.Atmosphere;
using DarkSpace.Core.Biosphere;
using DarkSpace.Core.Data;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты бюджетов стриминга/LOD флоры: LowSpec/Medium/High, отсечение, детерминизм.</summary>
public sealed class BiosphereStreamingTests
{
    [Fact]
    public void Budgets_LowSpec_LessThan_Medium_LessThan_High()
    {
        FloraStreamingBudget low = FloraBudgetCatalog.Get(FloraQualityTier.LowSpec);
        FloraStreamingBudget medium = FloraBudgetCatalog.Get(FloraQualityTier.Medium);
        FloraStreamingBudget high = FloraBudgetCatalog.Get(FloraQualityTier.High);
        Assert.Equal(3, FloraBudgetCatalog.All.Count);
        Assert.True(low.MaxActiveTrees < medium.MaxActiveTrees && medium.MaxActiveTrees < high.MaxActiveTrees);
        Assert.True(low.MaxActiveUnderstory < medium.MaxActiveUnderstory && medium.MaxActiveUnderstory < high.MaxActiveUnderstory);
        Assert.True(low.MaxActivePatches < medium.MaxActivePatches && medium.MaxActivePatches < high.MaxActivePatches);
        Assert.True(low.CullDistanceMeters < medium.CullDistanceMeters && medium.CullDistanceMeters < high.CullDistanceMeters);
        Assert.True(low.LodHighDistanceMeters < high.LodHighDistanceMeters);
        Assert.True(low.BudgetCostPerFrame < high.BudgetCostPerFrame);
        Assert.False(low.ShadowsEnabled);
        Assert.True(high.ShadowsEnabled);
        Assert.Same(low, FloraBudgetCatalog.GetForDevice(true));
        Assert.Same(high, FloraBudgetCatalog.GetForDevice(false));
        Assert.Throws<ArgumentOutOfRangeException>(() => FloraBudgetCatalog.Get((FloraQualityTier)999));
    }

    [Theory]
    [InlineData(FloraQualityTier.LowSpec)]
    [InlineData(FloraQualityTier.Medium)]
    [InlineData(FloraQualityTier.High)]
    public void StreamingPlan_StrictlyRespectsBudget_ForEveryTier(FloraQualityTier tier)
    {
        FloraRegion region = FloraGenerator.Generate(500, 600, PlanetType.Jungle);
        FloraStreamingFrame frame = FloraStreamingPlanner.Plan(region, 0.0, 0.0, tier);
        FloraStreamingBudget budget = FloraBudgetCatalog.Get(tier);
        Assert.Same(budget, frame.Budget);
        Assert.True(frame.WithinBudget);
        Assert.True(frame.ActiveTreeCount <= budget.MaxActiveTrees);
        Assert.True(frame.ActiveUnderstoryCount <= budget.MaxActiveUnderstory);
        Assert.True(frame.TotalCost <= budget.BudgetCostPerFrame);
        Assert.True(frame.ActivePatchIds.Count <= budget.MaxActivePatches);
        Assert.Equal(frame.ActiveTreeCount + frame.ActiveUnderstoryCount, frame.Entries.Count);
        int trees = 0;
        int understory = 0;
        int cost = 0;
        foreach (FloraStreamEntry entry in frame.Entries)
        {
            Assert.True(entry.DistanceMeters <= budget.CullDistanceMeters + 1e-6);
            Assert.Equal(FloraStreamingPlanner.LodFor(entry.DistanceMeters, budget), entry.Lod);
            Assert.Equal(budget.ShadowsEnabled && entry.Lod is FloraLodLevel.High or FloraLodLevel.Medium, entry.ShadowsEnabled);
            Assert.Contains(entry.PatchId, frame.ActivePatchIds);
            cost += entry.Cost;
            if (entry.IsUnderstory)
            {
                understory++;
            }
            else
            {
                trees++;
            }
        }

        Assert.Equal(frame.ActiveTreeCount, trees);
        Assert.Equal(frame.ActiveUnderstoryCount, understory);
        Assert.Equal(frame.TotalCost, cost);
        Assert.True(frame.CulledCount >= 0);
        Assert.Equal(region.Trees.Count - frame.Entries.Count, frame.CulledCount);
    }

    [Fact]
    public void StreamingPlan_LowSpec_ShowsNotMoreThanHigh()
    {
        FloraRegion region = FloraGenerator.Generate(510, 610, PlanetType.Jungle);
        FloraStreamingFrame low = FloraStreamingPlanner.Plan(region, 0.0, 0.0, FloraQualityTier.LowSpec);
        FloraStreamingFrame high = FloraStreamingPlanner.Plan(region, 0.0, 0.0, FloraQualityTier.High);
        Assert.True(low.ActiveTreeCount <= high.ActiveTreeCount);
        Assert.True(low.ActiveUnderstoryCount <= high.ActiveUnderstoryCount);
        Assert.True(low.TotalCost <= high.TotalCost);
        Assert.True(low.CulledCount >= high.CulledCount);
        Assert.True(high.Entries.Count > 0);
        Assert.True(high.ActiveTreeCount > low.ActiveTreeCount || high.ActiveUnderstoryCount > low.ActiveUnderstoryCount);
        Assert.All(low.Entries, e => Assert.False(e.ShadowsEnabled));
    }

    [Fact]
    public void LodFor_AssignsHighMediumLowBillboardByDistance()
    {
        FloraStreamingBudget high = FloraBudgetCatalog.Get(FloraQualityTier.High);
        Assert.Equal(FloraLodLevel.High, FloraStreamingPlanner.LodFor(0.0, high));
        Assert.Equal(FloraLodLevel.High, FloraStreamingPlanner.LodFor(high.LodHighDistanceMeters, high));
        Assert.Equal(FloraLodLevel.Medium, FloraStreamingPlanner.LodFor(high.LodHighDistanceMeters + 0.1, high));
        Assert.Equal(FloraLodLevel.Medium, FloraStreamingPlanner.LodFor(high.LodMediumDistanceMeters, high));
        Assert.Equal(FloraLodLevel.Low, FloraStreamingPlanner.LodFor(high.LodMediumDistanceMeters + 0.1, high));
        Assert.Equal(FloraLodLevel.Low, FloraStreamingPlanner.LodFor(high.LodLowDistanceMeters, high));
        Assert.Equal(FloraLodLevel.Billboard, FloraStreamingPlanner.LodFor(high.LodLowDistanceMeters + 0.1, high));
        Assert.Equal(FloraLodLevel.Billboard, FloraStreamingPlanner.LodFor(high.CullDistanceMeters, high));
        Assert.Throws<ArgumentNullException>(() => FloraStreamingPlanner.LodFor(1.0, null!));
    }

    [Fact]
    public void StreamingPlan_CullsDistantViewerCompletely()
    {
        FloraRegion region = FloraGenerator.Generate(1, 2, PlanetType.Jungle);
        Assert.True(region.Trees.Count > 0);
        FloraStreamingFrame frame = FloraStreamingPlanner.Plan(region, 5000.0, 5000.0, FloraQualityTier.High);
        Assert.Empty(frame.Entries);
        Assert.Empty(frame.ActivePatchIds);
        Assert.Equal(0, frame.ActiveTreeCount);
        Assert.Equal(0, frame.TotalCost);
        Assert.Equal(region.Trees.Count, frame.CulledCount);
        Assert.True(frame.WithinBudget);
    }

    [Fact]
    public void StreamingPlan_ActivatesNearestPatch_AndLimitsPatchCount()
    {
        FloraRegion region = FloraGenerator.Generate(5, 6, PlanetType.Jungle);
        FloraPatch? treePatch = null;
        foreach (FloraPatch patch in region.Patches)
        {
            if (patch.TreeCount > 0)
            {
                treePatch = patch;
                break;
            }
        }

        Assert.NotNull(treePatch);
        FloraStreamingFrame frame = FloraStreamingPlanner.Plan(region, treePatch!.CenterX, treePatch.CenterZ, FloraQualityTier.LowSpec);
        Assert.Contains(treePatch.Id, frame.ActivePatchIds);
        Assert.True(frame.ActivePatchIds.Count <= frame.Budget.MaxActivePatches);
        foreach (string patchId in frame.ActivePatchIds)
        {
            FloraPatch? patch = FindPatch(region, patchId);
            Assert.NotNull(patch);
            Assert.True(patch!.TreeCount + patch.UnderstoryCount > 0);
        }

        Assert.True(frame.Entries.Count > 0);
    }

    [Fact]
    public void StreamingPlan_UnderstoryShare_IsLimitedInLowSpec()
    {
        FloraRegion region = FloraGenerator.Generate(9, 10, PlanetType.Jungle);
        Assert.True(region.UnderstoryCount > 0);
        FloraStreamingFrame low = FloraStreamingPlanner.Plan(region, 0.0, 0.0, FloraQualityTier.LowSpec);
        int lowShareLimit = (int)Math.Floor(low.Budget.MaxActiveUnderstory * low.Budget.UnderstoryShare01);
        Assert.True(low.ActiveUnderstoryCount <= lowShareLimit);
        Assert.True(low.ActiveUnderstoryCount <= low.ActiveTreeCount + low.Budget.MaxActiveUnderstory);

        FloraStreamingFrame high = FloraStreamingPlanner.Plan(region, 0.0, 0.0, FloraQualityTier.High);
        Assert.True(high.ActiveUnderstoryCount >= low.ActiveUnderstoryCount);
        Assert.True(high.ActiveUnderstoryCount <= high.Budget.MaxActiveUnderstory);
    }

    [Fact]
    public void StreamingPlan_EmptyRegion_AndInvalidArguments()
    {
        var empty = new FloraRegion();
        FloraStreamingFrame frame = FloraStreamingPlanner.Plan(empty, 0.0, 0.0, FloraQualityTier.High);
        Assert.Empty(frame.Entries);
        Assert.Empty(frame.ActivePatchIds);
        Assert.Equal(0, frame.ActiveTreeCount);
        Assert.Equal(0, frame.CulledCount);
        Assert.Equal(0, frame.TotalCost);
        Assert.True(frame.WithinBudget);

        FloraRegion region = FloraGenerator.Generate(1, 2, PlanetType.Oceanic);
        Assert.Throws<ArgumentNullException>(() => FloraStreamingPlanner.Plan(null!, 0, 0, FloraQualityTier.High));
        Assert.Throws<ArgumentOutOfRangeException>(() => FloraStreamingPlanner.Plan(region, 0, 0, (FloraQualityTier)42));
        FloraStreamingFrame nanViewer = FloraStreamingPlanner.Plan(region, double.NaN, double.PositiveInfinity, FloraQualityTier.High);
        Assert.True(nanViewer.WithinBudget);
        Assert.Equal(FloraStreamingPlanner.Plan(region, 0.0, 0.0, FloraQualityTier.High).Entries.Count, nanViewer.Entries.Count);
    }

    [Fact]
    public void StreamingPlan_IsDeterministic()
    {
        FloraRegion region = FloraGenerator.Generate(123, 456, PlanetType.Jungle);
        FloraStreamingFrame first = FloraStreamingPlanner.Plan(region, 10.5, -20.25, FloraQualityTier.High);
        FloraStreamingFrame second = FloraStreamingPlanner.Plan(region, 10.5, -20.25, FloraQualityTier.High);
        Assert.Equal(first.Entries.Count, second.Entries.Count);
        Assert.Equal(first.TotalCost, second.TotalCost);
        Assert.Equal(first.ActiveTreeCount, second.ActiveTreeCount);
        Assert.Equal(first.ActiveUnderstoryCount, second.ActiveUnderstoryCount);
        for (int i = 0; i < first.Entries.Count; i++)
        {
            Assert.Equal(first.Entries[i], second.Entries[i]);
        }
    }

    [Fact]
    public void StreamingPlan_HandlesSparseRegion_AndClampsUnderstory()
    {
        FloraRegion sparse = FloraGenerator.Generate(
            33,
            44,
            PlanetType.Desert,
            AtmosphereBiome.Desert,
            BiosphereTestKit.Earthlike(DarkSpace.Core.Data.PlanetType.Desert, 288.15));
        FloraStreamingFrame frame = FloraStreamingPlanner.Plan(sparse, 0.0, 0.0, FloraQualityTier.High);
        Assert.True(frame.WithinBudget);
        Assert.True(frame.ActiveTreeCount <= sparse.TreeCount);
        Assert.Equal(sparse.Trees.Count, frame.Entries.Count + frame.CulledCount);
        Assert.All(frame.ActivePatchIds, id => Assert.NotNull(FindPatch(sparse, id)));
    }

    private static FloraPatch? FindPatch(FloraRegion region, string id)
    {
        for (int i = 0; i < region.Patches.Count; i++)
        {
            if (region.Patches[i].Id == id)
            {
                return region.Patches[i];
            }
        }

        return null;
    }
}
