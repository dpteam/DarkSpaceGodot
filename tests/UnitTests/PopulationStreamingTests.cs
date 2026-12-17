using System;
using System.Collections.Generic;
using DarkSpace.Core.Population;
using DarkSpace.Core.Seamless;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class PopulationStreamingTests
{
    [Fact]
    public void Planner_NullPlan_Throws_AndPolicyPresetsAreOrdered()
    {
        Assert.Throws<ArgumentNullException>(() => new PopulationPlanner(null!));
        PopulationLodPolicy normal = PopulationLodPolicy.Default;
        PopulationLodPolicy low = PopulationLodPolicy.LowSpec;
        Assert.True(normal.IsValid);
        Assert.True(low.IsValid);
        Assert.True(low.ActiveDistance < normal.ActiveDistance);
        Assert.True(low.VisibleDistance < normal.VisibleDistance);
        Assert.True(low.BackgroundDistance < normal.BackgroundDistance);
        Assert.True(low.MaxActive < normal.MaxActive);
        Assert.True(low.MaxVisible < normal.MaxVisible);
        Assert.True(low.MaxBackground < normal.MaxBackground);
        Assert.True(low.MaxCached < normal.MaxCached);
    }

    [Fact]
    public void Cells_MatchDistrictsWithFloorsAnchorsAndSlotRanges()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        var planner = new PopulationPlanner(plan);
        Assert.Equal(plan.Districts.Count, planner.Cells.Count);
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (PopulationCell cell in planner.Cells)
        {
            Assert.True(keys.Add(cell.Key));
            PopulationDistrict district = plan.FindDistrict(cell.DistrictId)!;
            Assert.Equal(district.Key, cell.DistrictKey);
            Assert.Equal(district.Floor, cell.Floor);
            Assert.Equal(district.SlotStart, cell.SlotStart);
            Assert.Equal(district.SlotCount, cell.SlotCount);
            Assert.InRange(cell.Floor, 0, plan.FloorCount - 1);
            Assert.True(cell.RadiusMeters > 0f);
            Assert.Equal(3, cell.AnchorKeys.Count);
            foreach (string anchor in cell.AnchorKeys)
            {
                Assert.StartsWith(plan.SiteKey, anchor, StringComparison.Ordinal);
                Assert.False(WorldAnchorId.FromStableKey(anchor).IsNone);
            }

            Assert.NotNull(planner.FindCell(cell.Key));
        }

        Assert.Null(planner.FindCell("missing"));
        Assert.Null(planner.FindCell(null));
    }

    [Fact]
    public void EvaluateFrame_NullRequest_Throws()
    {
        var planner = new PopulationPlanner(PopulationRules.BuildPlan(PopulationTestKit.Station()));
        Assert.Throws<ArgumentNullException>(() => planner.EvaluateFrame(null!));
    }

    [Fact]
    public void EvaluateFrame_CurrentDistrict_ProducesActiveMembersWithinBudget()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        var planner = new PopulationPlanner(plan);
        PopulationDistrict district = plan.Districts[0];
        PopulationFrame frame = planner.EvaluateFrame(new PopulationViewRequest
        {
            CurrentDistrictId = district.Id,
            CurrentFloor = district.Floor,
            GameHour = 12,
        });
        Assert.InRange(frame.Active.Count, 1, planner.Policy.MaxActive);
        Assert.True(frame.Visible.Count <= planner.Policy.MaxVisible);
        Assert.True(frame.Background.Count <= planner.Policy.MaxBackground);
        bool currentCellActive = false;
        foreach (PopulationPlacedMember placed in frame.Active)
        {
            Assert.Equal(PopulationLod.Active, placed.Lod);
            if (placed.Cell.DistrictId == district.Id)
            {
                currentCellActive = true;
            }
        }

        Assert.True(currentCellActive);
        Assert.Equal(1, frame.FrameIndex);
        Assert.False(frame.LowSpec);
        Assert.Equal(plan.SlotCount, frame.TotalSlots);
    }

    [Fact]
    public void EvaluateFrame_LowSpec_ReducesBudgets()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        PopulationDistrict district = plan.Districts[0];
        var request = new PopulationViewRequest
        {
            CurrentDistrictId = district.Id,
            CurrentFloor = district.Floor,
            CameraX = 0f,
            CameraY = 0f,
            CameraZ = 0f,
        };
        PopulationFrame normal = new PopulationPlanner(plan).EvaluateFrame(request);
        PopulationFrame low = new PopulationPlanner(plan).EvaluateFrame(new PopulationViewRequest
        {
            CurrentDistrictId = district.Id,
            CurrentFloor = district.Floor,
            CameraX = 0f,
            CameraY = 0f,
            CameraZ = 0f,
            LowSpec = true,
        });
        Assert.True(low.LowSpec);
        Assert.True(low.Active.Count <= PopulationLodPolicy.LowSpec.MaxActive);
        Assert.True(low.Visible.Count <= PopulationLodPolicy.LowSpec.MaxVisible);
        Assert.True(low.Background.Count <= PopulationLodPolicy.LowSpec.MaxBackground);
        Assert.True(low.CachedCount <= PopulationLodPolicy.LowSpec.MaxCached);
        Assert.True(low.Active.Count <= normal.Active.Count);
        Assert.True(low.ResidentCount <= normal.ResidentCount);
    }

    [Fact]
    public void EvaluateFrame_FarCamera_CullsEverythingAndEmptiesCache()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        var planner = new PopulationPlanner(plan);
        PopulationDistrict district = plan.Districts[0];
        PopulationFrame near = planner.EvaluateFrame(new PopulationViewRequest
        {
            CurrentDistrictId = district.Id,
            CurrentFloor = district.Floor,
        });
        Assert.True(near.CachedCount > 0);
        PopulationFrame far = planner.EvaluateFrame(new PopulationViewRequest
        {
            CameraX = 5000f,
            CameraY = 5000f,
            CameraZ = 5000f,
        });
        Assert.Empty(far.Active);
        Assert.Empty(far.Visible);
        Assert.Empty(far.Background);
        Assert.Equal(plan.SlotCount, far.CulledSlots);
        Assert.Equal(0, far.CachedCount);
        Assert.True(far.EvictedCount > 0);
    }

    [Fact]
    public void EvaluateFrame_RespectsBudgetsAndCacheLimit_AcrossLodModes()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        var planner = new PopulationPlanner(plan);
        foreach (PopulationDistrict district in plan.Districts)
        {
            PopulationFrame frame = planner.EvaluateFrame(new PopulationViewRequest
            {
                CurrentDistrictId = district.Id,
                CurrentFloor = district.Floor,
                CameraX = district.Id * 3f,
                CameraY = 1f,
                CameraZ = district.Id * 2f,
            });
            Assert.InRange(frame.Active.Count, 0, planner.Policy.MaxActive);
            Assert.InRange(frame.Visible.Count, 0, planner.Policy.MaxVisible);
            Assert.InRange(frame.Background.Count, 0, planner.Policy.MaxBackground);
            Assert.True(frame.CachedCount <= planner.Policy.MaxCached);
            Assert.True(frame.CacheHits >= 0 && frame.CacheMisses >= 0 && frame.GeneratedCount >= 0);
            var slots = new HashSet<int>();
            foreach (PopulationPlacedMember placed in frame.Active)
            {
                Assert.True(slots.Add(placed.Slot));
                Assert.Equal(PopulationLod.Active, placed.Lod);
            }

            foreach (PopulationPlacedMember placed in frame.Visible)
            {
                Assert.True(slots.Add(placed.Slot));
                Assert.Equal(PopulationLod.Visible, placed.Lod);
            }

            foreach (PopulationPlacedMember placed in frame.Background)
            {
                Assert.True(slots.Add(placed.Slot));
                Assert.Equal(PopulationLod.Background, placed.Lod);
                Assert.False(planner.TryGetCachedMember(placed.Slot, out _));
            }

            Assert.InRange(frame.CulledSlots + frame.ResidentCount, 0, plan.SlotCount);
        }
    }

    [Fact]
    public void EvaluateFrame_FreshPlanners_ProduceIdenticalFrames()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        var a = new PopulationPlanner(plan);
        var b = new PopulationPlanner(plan);
        var requests = new[]
        {
            new PopulationViewRequest { CurrentDistrictId = 0, CurrentFloor = plan.Districts[0].Floor },
            new PopulationViewRequest { CurrentDistrictId = 1, CurrentFloor = plan.Districts[1].Floor, LowSpec = true },
            new PopulationViewRequest { CameraX = 4f, CameraY = 0f, CameraZ = 2f, CameraYawRadians = 1.2f, GameHour = 21 },
            new PopulationViewRequest { CameraX = 400f, CameraY = 400f, CameraZ = 400f },
        };
        foreach (PopulationViewRequest request in requests)
        {
            PopulationFrame fa = a.EvaluateFrame(request);
            PopulationFrame fb = b.EvaluateFrame(request);
            Assert.Equal(PopulationTestKit.FrameFingerprint(fa), PopulationTestKit.FrameFingerprint(fb));
            Assert.Equal(fa.FrameIndex, fb.FrameIndex);
            Assert.Equal(fa.CachedCount, fb.CachedCount);
            Assert.Equal(fa.GeneratedCount, fb.GeneratedCount);
        }
    }

    [Fact]
    public void EvaluatedMembers_ReproduceByPlanSeedAndSlot_WithWorldAnchors()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        var planner = new PopulationPlanner(plan);
        PopulationFrame frame = planner.EvaluateFrame(new PopulationViewRequest
        {
            CurrentDistrictId = 0,
            CurrentFloor = plan.Districts[0].Floor,
            CameraX = 0f,
            CameraY = 0f,
            CameraZ = 0f,
        });
        var all = new List<PopulationPlacedMember>();
        all.AddRange(frame.Active);
        all.AddRange(frame.Visible);
        all.AddRange(frame.Background);
        Assert.NotEmpty(all);
        foreach (PopulationPlacedMember placed in all)
        {
            NpcPopulationMember direct = PopulationMemberGenerator.Generate(plan, placed.Slot);
            Assert.Equal(direct.MemberId, placed.Member.MemberId);
            Assert.Equal(PopulationTestKit.MemberFingerprint(direct), PopulationTestKit.MemberFingerprint(placed.Member));
            Assert.Equal(placed.Member.AnchorKey, placed.AnchorKey);
            Assert.Equal(WorldAnchorId.FromStableKey(placed.AnchorKey), placed.WorldAnchor);
            Assert.False(placed.WorldAnchor.IsNone);
            Assert.True(float.IsFinite(placed.X) && float.IsFinite(placed.Y) && float.IsFinite(placed.Z) && float.IsFinite(placed.YawRadians));
            Assert.True(placed.DistanceMeters >= 0f);
        }
    }

    [Fact]
    public void Cache_HitsOnRepeatFrame_EvictsOnLeave()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        var planner = new PopulationPlanner(plan);
        var request = new PopulationViewRequest
        {
            CurrentDistrictId = 0,
            CurrentFloor = plan.Districts[0].Floor,
        };
        PopulationFrame first = planner.EvaluateFrame(request);
        Assert.True(first.GeneratedCount > 0);
        Assert.True(first.CachedCount > 0);
        int cachedAfterFirst = planner.CachedCount;

        PopulationFrame second = planner.EvaluateFrame(request);
        Assert.True(second.CacheHits > 0);
        Assert.Equal(0, second.CacheMisses);
        Assert.Equal(second.Background.Count, second.GeneratedCount);
        Assert.Equal(cachedAfterFirst, planner.CachedCount);

        PopulationFrame far = planner.EvaluateFrame(new PopulationViewRequest { CameraX = 999f, CameraY = 999f, CameraZ = 999f });
        Assert.Equal(0, far.CachedCount);
        Assert.Equal(cachedAfterFirst, far.EvictedCount);
        Assert.Equal(0, planner.CachedCount);
    }

    [Fact]
    public void Cache_RespectsTinyMaxCached_AndBackgroundNeverCached()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        var policy = new PopulationLodPolicy
        {
            ActiveDistance = 4f,
            VisibleDistance = 10f,
            BackgroundDistance = 200f,
            CullDistance = 220f,
            MaxActive = 1,
            MaxVisible = 1,
            MaxBackground = 30,
            MaxCached = 2,
        };
        var planner = new PopulationPlanner(plan, policy);
        PopulationFrame frame = planner.EvaluateFrame(new PopulationViewRequest
        {
            CameraX = 0f,
            CameraY = 0f,
            CameraZ = 0f,
            GameHour = 12,
        });
        Assert.True(frame.CachedCount <= 2);
        Assert.Equal(planner.CachedCount, frame.CachedCount);
        Assert.True(frame.Background.Count > 0);
        foreach (PopulationPlacedMember placed in frame.Background)
        {
            Assert.False(planner.TryGetCachedMember(placed.Slot, out _));
        }
    }

    [Fact]
    public void ViewCone_FacingCell_MarksMembersInView()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        var policy = new PopulationLodPolicy
        {
            ActiveDistance = 10f,
            VisibleDistance = 30f,
            BackgroundDistance = 80f,
            CullDistance = 120f,
            MaxActive = 64,
            MaxVisible = 64,
            MaxBackground = 64,
            MaxCached = 200,
        };
        var planner = new PopulationPlanner(plan, policy);
        PopulationCell cell = planner.Cells[0];
        PopulationFrame facing = planner.EvaluateFrame(new PopulationViewRequest
        {
            CameraX = cell.CenterX,
            CameraY = cell.CenterY,
            CameraZ = cell.CenterZ - 5f,
            CameraYawRadians = 0f,
            FieldOfViewDegrees = 70f,
            GameHour = 14,
        });
        bool found = false;
        foreach (PopulationPlacedMember placed in facing.Active)
        {
            if (placed.Cell.Index == cell.Index)
            {
                found = true;
                Assert.True(placed.InView);
            }
        }

        Assert.True(found);
    }

    [Fact]
    public void CustomLargerBudget_AllowsMoreActiveMembers_ClearCacheResetsState()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        var policy = new PopulationLodPolicy
        {
            ActiveDistance = 10f,
            VisibleDistance = 30f,
            BackgroundDistance = 80f,
            CullDistance = 120f,
            MaxActive = 64,
            MaxVisible = 64,
            MaxBackground = 64,
            MaxCached = 200,
        };
        var planner = new PopulationPlanner(plan, policy);
        var request = new PopulationViewRequest
        {
            CurrentDistrictId = 0,
            CurrentFloor = plan.Districts[0].Floor,
        };
        PopulationFrame large = planner.EvaluateFrame(request);
        PopulationFrame small = new PopulationPlanner(plan).EvaluateFrame(request);
        Assert.True(large.Active.Count > small.Active.Count);
        Assert.True(large.Active.Count <= 64);
        Assert.True(planner.CachedCount > 0);
        planner.ClearCache();
        Assert.Equal(0, planner.CachedCount);
        Assert.Equal(0, planner.FrameIndex);
        Assert.Equal(0, planner.LastEvictedCount);
        Assert.False(planner.TryGetCachedMember(0, out _));
    }
}
