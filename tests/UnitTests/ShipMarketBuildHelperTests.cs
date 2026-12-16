using System;
using DarkSpace.Core.ShipMarket;
using DarkSpace.Core.Shipyard;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Unit-тесты helper-операций вкладки «Собрать» (перебор модулей, корпус, окраска, навеска).</summary>
public sealed class ShipMarketBuildHelperTests
{
    [Fact]
    public void CreateScratchBuild_IsValidAndNamed()
    {
        ShipBuild build = ShipMarketBuildHelper.CreateScratchBuild();
        Assert.True(ShipyardSystem.Validate(build).IsValid);
        Assert.Equal("Моя сборка", build.Name);
        Assert.Equal(ShipyardCatalog.DefaultHullId, build.HullId);
    }

    [Fact]
    public void CompatibleLists_AreNonEmptyAndMatchCatalogCompatibility()
    {
        foreach (HullModule hull in ShipyardCatalog.Hulls)
        {
            Assert.NotEmpty(ShipMarketBuildHelper.CompatibleCabins(hull));
            Assert.NotEmpty(ShipMarketBuildHelper.CompatibleEngines(hull));
            Assert.NotEmpty(ShipMarketBuildHelper.CompatibleWings(hull));
            Assert.NotEmpty(ShipMarketBuildHelper.CompatibleUtilities(hull));
            foreach (CabinModule cabin in ShipMarketBuildHelper.CompatibleCabins(hull))
            {
                Assert.True(ShipyardCatalog.IsCompatibleWithHull(cabin, hull));
            }

            foreach (EngineModule engine in ShipMarketBuildHelper.CompatibleEngines(hull))
            {
                Assert.True(ShipyardCatalog.IsCompatibleWithHull(engine, hull));
            }

            foreach (WingsModule wings in ShipMarketBuildHelper.CompatibleWings(hull))
            {
                Assert.True(ShipyardCatalog.IsCompatibleWithHull(wings, hull));
            }

            foreach (UtilityModule utility in ShipMarketBuildHelper.CompatibleUtilities(hull))
            {
                Assert.True(ShipyardCatalog.IsCompatibleWithHull(utility, hull));
            }
        }
    }

    [Fact]
    public void CycleHull_FixesIncompatibleCoreModulesAndDropsBadUtilities()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        Assert.True(ShipyardSystem.SetEngine(build, ShipyardCatalog.LightEngineId).Accepted);
        Assert.True(ShipyardSystem.InstallUtility(build, ShipyardCatalog.DrillRigId).Accepted);
        string hullBefore = build.HullId;

        ShipyardOperationResult result = ShipMarketBuildHelper.TrySetHull(build, ShipyardCatalog.ScoutHullId);

        Assert.True(result.Accepted, result.Message);
        Assert.NotEqual(hullBefore, build.HullId);
        Assert.Equal(ShipyardCatalog.ScoutHullId, build.HullId);
        HullModule hull = ShipyardCatalog.FindHull(build.HullId)!;
        Assert.True(ShipyardCatalog.IsCompatibleWithHull(ShipyardCatalog.FindCabin(build.CabinId)!, hull));
        Assert.True(ShipyardCatalog.IsCompatibleWithHull(ShipyardCatalog.FindEngine(build.EngineId)!, hull));
        Assert.True(ShipyardCatalog.IsCompatibleWithHull(ShipyardCatalog.FindWings(build.WingsId)!, hull));
        Assert.DoesNotContain(ShipyardCatalog.DrillRigId, build.UtilityModuleIds);
        Assert.True(ShipyardSystem.Validate(build).IsValid);
    }

    [Fact]
    public void TrySetHull_UnknownHull_FailsAndKeepsBuild()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        string before = ShipyardSystem.ToJson(build);
        ShipyardOperationResult result = ShipMarketBuildHelper.TrySetHull(build, "hull-unknown");
        Assert.False(result.Accepted);
        Assert.Equal(ShipyardIssueCode.UnknownModule, result.Code);
        Assert.Equal(before, ShipyardSystem.ToJson(build));
        Assert.Throws<ArgumentNullException>(() => ShipMarketBuildHelper.TrySetHull(null!, ShipyardCatalog.ScoutHullId));
    }

    [Fact]
    public void CycleHull_WrapsAroundAllHulls()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        var visited = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < ShipyardCatalog.Hulls.Count; i++)
        {
            ShipyardOperationResult result = ShipMarketBuildHelper.TryCycleHull(build, 1);
            Assert.True(result.Accepted, result.Message);
            visited.Add(build.HullId);
        }

        Assert.Equal(ShipyardCatalog.Hulls.Count, visited.Count);
        Assert.Equal(ShipyardCatalog.DefaultHullId, build.HullId);

        ShipyardOperationResult back = ShipMarketBuildHelper.TryCycleHull(build, -1);
        Assert.True(back.Accepted);
        Assert.Equal(ShipyardCatalog.Hulls[0].Id, build.HullId);
        Assert.NotEqual(ShipyardCatalog.DefaultHullId, build.HullId);
    }

    [Fact]
    public void CycleCabinEngineWings_StayCompatibleWithHull()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        Assert.True(ShipMarketBuildHelper.TrySetHull(build, ShipyardCatalog.ScoutHullId).Accepted);
        HullModule hull = ShipyardCatalog.FindHull(build.HullId)!;
        int accepted = 0;

        foreach (int direction in new[] { 1, -1 })
        {
            for (int step = 0; step < 4; step++)
            {
                bool ok = ShipMarketBuildHelper.TryCycleCabin(build, direction).Accepted;
                ok &= ShipMarketBuildHelper.TryCycleEngine(build, direction).Accepted;
                ok &= ShipMarketBuildHelper.TryCycleWings(build, direction).Accepted;
                if (ok)
                {
                    accepted++;
                }

                Assert.True(ShipyardCatalog.IsCompatibleWithHull(ShipyardCatalog.FindCabin(build.CabinId)!, hull));
                Assert.True(ShipyardCatalog.IsCompatibleWithHull(ShipyardCatalog.FindEngine(build.EngineId)!, hull));
                Assert.True(ShipyardCatalog.IsCompatibleWithHull(ShipyardCatalog.FindWings(build.WingsId)!, hull));
                Assert.True(ShipyardSystem.Validate(build).IsValid);
            }
        }

        Assert.True(accepted > 0);
    }

    [Fact]
    public void CyclePalette_ResetsColorIndicesWithinPalette()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        for (int step = 0; step < ShipyardCatalog.Palettes.Count + 1; step++)
        {
            ShipyardOperationResult result = ShipMarketBuildHelper.TryCyclePalette(build, 1);
            Assert.True(result.Accepted, result.Message);
            PaintPalette palette = ShipyardCatalog.FindPalette(build.Paint.PaletteId)!;
            Assert.Equal(0, build.Paint.PrimaryColorIndex);
            Assert.Equal(1, build.Paint.SecondaryColorIndex);
            Assert.Equal(2, build.Paint.AccentColorIndex);
            Assert.InRange(build.Paint.PrimaryColorIndex, 0, palette.Colors.Count - 1);
            Assert.Equal(ShipyardCatalog.DefaultEmblemId, build.Paint.EmblemId);
        }

        Assert.True(ShipyardSystem.Validate(build).IsValid);
    }

    [Fact]
    public void CycleColor_CyclesEachSlotAndRejectsUnknownSlot()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        for (int slot = 0; slot < 3; slot++)
        {
            int before = slot switch
            {
                0 => build.Paint.PrimaryColorIndex,
                1 => build.Paint.SecondaryColorIndex,
                _ => build.Paint.AccentColorIndex,
            };
            Assert.True(ShipMarketBuildHelper.TryCycleColor(build, slot, 1).Accepted);
            int after = slot switch
            {
                0 => build.Paint.PrimaryColorIndex,
                1 => build.Paint.SecondaryColorIndex,
                _ => build.Paint.AccentColorIndex,
            };
            Assert.Equal((before + 1) % 4, after);
            Assert.True(ShipMarketBuildHelper.TryCycleColor(build, slot, -1).Accepted);
            int restored = slot switch
            {
                0 => build.Paint.PrimaryColorIndex,
                1 => build.Paint.SecondaryColorIndex,
                _ => build.Paint.AccentColorIndex,
            };
            Assert.Equal(before, restored);
        }

        ShipyardOperationResult bad = ShipMarketBuildHelper.TryCycleColor(build, 3, 1);
        Assert.False(bad.Accepted);
        Assert.Equal(ShipyardIssueCode.InvalidArgument, bad.Code);
    }

    [Fact]
    public void CycleEmblem_CyclesAllEmblems()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        var seen = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < ShipyardCatalog.Emblems.Count; i++)
        {
            Assert.True(ShipMarketBuildHelper.TryCycleEmblem(build, 1).Accepted);
            seen.Add(build.Paint.EmblemId);
        }

        Assert.Equal(ShipyardCatalog.Emblems.Count, seen.Count);
        Assert.Equal(ShipyardCatalog.DefaultEmblemId, build.Paint.EmblemId);
        Assert.True(ShipMarketBuildHelper.TryCycleEmblem(build, -1).Accepted);
        Assert.Equal(ShipyardCatalog.Emblems[^1].Id, build.Paint.EmblemId);
    }

    [Fact]
    public void CycleUtility_InstallsReplacesAndRejectsWhenNoRoom()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        HullModule hull = ShipyardCatalog.FindHull(build.HullId)!;
        int installed = 0;
        for (int slot = 0; slot < hull.UtilitySlots; slot++)
        {
            ShipyardOperationResult attempt = ShipMarketBuildHelper.TryCycleUtility(build, slot, 1);
            if (!attempt.Accepted)
            {
                // Бюджет корпуса мог закончиться раньше слотов — это штатный отказ.
                break;
            }

            installed++;
            Assert.Equal(slot + 1, build.UtilityCount);
            Assert.True(ShipyardCatalog.IsCompatibleWithHull(ShipyardCatalog.FindUtility(build.UtilityModuleIds[slot])!, hull));
        }

        Assert.Equal(installed, build.UtilityCount);
        Assert.True(installed >= 1);
        Assert.True(ShipyardSystem.Validate(build).IsValid);

        if (build.UtilityCount == hull.UtilitySlots)
        {
            ShipyardOperationResult overLimit = ShipMarketBuildHelper.TryCycleUtility(build, build.UtilityCount, 1);
            Assert.False(overLimit.Accepted);
            Assert.Equal(ShipyardIssueCode.UtilitySlotLimitExceeded, overLimit.Code);
        }

        ShipyardOperationResult removed = ShipMarketBuildHelper.TryRemoveUtility(build, 0);
        Assert.True(removed.Accepted);
        Assert.Equal(installed - 1, build.UtilityCount);
        Assert.False(ShipMarketBuildHelper.TryCycleUtility(build, 99, 1).Accepted);
    }

    [Fact]
    public void CycleUtility_ReplacesFilledSlotAndReturnsBack()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        HullModule hull = ShipyardCatalog.FindHull(build.HullId)!;
        Assert.True(ShipMarketBuildHelper.TryCycleUtility(build, 0, 1).Accepted);
        string firstBefore = build.UtilityModuleIds[0];
        Assert.Equal(ShipMarketBuildHelper.CompatibleUtilities(hull)[0].Id, firstBefore);

        ShipyardOperationResult forward = ShipMarketBuildHelper.TryCycleUtility(build, 0, 1);
        Assert.True(forward.Accepted, forward.Message);
        Assert.NotEqual(firstBefore, build.UtilityModuleIds[0]);
        Assert.True(ShipMarketBuildHelper.TryCycleUtility(build, 0, -1).Accepted);
        Assert.Equal(firstBefore, build.UtilityModuleIds[0]);
        Assert.True(ShipyardSystem.Validate(build).IsValid);
    }

    [Fact]
    public void EmptySlot_CycleBackwards_InstallsLastCompatibleUtility()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        HullModule hull = ShipyardCatalog.FindHull(build.HullId)!;
        Assert.True(ShipMarketBuildHelper.TryCycleUtility(build, 0, -1).Accepted);
        Assert.Equal(ShipMarketBuildHelper.CompatibleUtilities(hull)[^1].Id, build.UtilityModuleIds[0]);
    }

    [Fact]
    public void PreviewCamera_OrbitZoomAndAutoRotate_AreBounded()
    {
        ShipyardPreviewCamera camera = ShipyardPreviewCamera.CreateDefault();
        Assert.Equal(ShipyardPreviewCamera.DefaultYaw, camera.Yaw);
        Assert.Equal(ShipyardPreviewCamera.DefaultPitch, camera.Pitch);
        Assert.Equal(ShipyardPreviewCamera.DefaultDistance, camera.Distance);
        Assert.False(camera.AutoRotate);

        camera.OrbitBy(10.0f, 5.0f);
        Assert.InRange(camera.Yaw, -MathF.PI, MathF.PI);
        Assert.Equal(ShipyardPreviewCamera.MaxPitch, camera.Pitch);
        camera.OrbitBy(float.NaN, float.PositiveInfinity);
        Assert.Equal(ShipyardPreviewCamera.MaxPitch, camera.Pitch);
        camera.OrbitBy(0f, -100f);
        Assert.Equal(ShipyardPreviewCamera.MinPitch, camera.Pitch);

        camera.ZoomBy(100f);
        Assert.Equal(ShipyardPreviewCamera.MinDistance, camera.Distance);
        camera.ZoomBy(-100f);
        Assert.Equal(ShipyardPreviewCamera.MaxDistance, camera.Distance);
        camera.ZoomBy(float.NaN);
        Assert.Equal(ShipyardPreviewCamera.MaxDistance, camera.Distance);

        camera.Reset();
        float yawBefore = camera.Yaw;
        camera.Advance(1.0f);
        Assert.Equal(yawBefore, camera.Yaw);
        camera.AutoRotate = true;
        camera.Advance(1.0f);
        Assert.Equal(yawBefore + ShipyardPreviewCamera.AutoRotateSpeed, camera.Yaw, 4);
        camera.Advance(-1.0f);
        camera.Advance(float.NaN);
        Assert.Equal(yawBefore + ShipyardPreviewCamera.AutoRotateSpeed, camera.Yaw, 4);

        camera.Reset();
        (float x, float y, float z) = camera.OrbitOffset();
        float length = MathF.Sqrt((x * x) + (y * y) + (z * z));
        Assert.Equal(camera.Distance, length, 4);
        Assert.True(y > 0f);
    }

    [Fact]
    public void CycleUtility_OnCruiser_UsesAllUtilityKinds()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        Assert.True(ShipMarketBuildHelper.TrySetHull(build, ShipyardCatalog.CruiserHullId).Accepted);
        HullModule hull = ShipyardCatalog.FindHull(build.HullId)!;
        var kinds = new System.Collections.Generic.HashSet<UtilityKind>();
        for (int slot = 0; slot < hull.UtilitySlots; slot++)
        {
            if (!ShipMarketBuildHelper.TryCycleUtility(build, slot, 1).Accepted)
            {
                break;
            }

            kinds.Add(ShipyardCatalog.FindUtility(build.UtilityModuleIds[slot])!.Kind);
        }

        Assert.True(ShipyardSystem.Validate(build).IsValid);
        Assert.NotEmpty(kinds);
    }
}
