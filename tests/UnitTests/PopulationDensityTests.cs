using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DarkSpace.Core.Population;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Плотность населения 200×: масштаб, детерминизм, LOD-агрегаты, бюджеты и сохранение.
/// </summary>
/// <remarks>
/// Legacy-плотность (24/48/96 слотов) проверяют остальные тесты через <see cref="PopulationTestKit"/>;
/// здесь запросы собираются с <c>residentMultiplier = 0</c>, то есть с плотностью по умолчанию.
/// Golden-снимок мира не затрагивается: модуль населения не входит в <c>WorldSimulation</c>.
/// </remarks>
public sealed class PopulationDensityTests
{
    /// <summary>Плотная станция по умолчанию (~19 тысяч адресуемых жителей).</summary>
    private static readonly PopulationPlan DenseStation =
        PopulationRules.BuildPlan(PopulationTestKit.Station(residentMultiplier: 0));

    /// <summary>Та же станция в legacy-плотности (96 слотов) для сравнения масштаба.</summary>
    private static readonly PopulationPlan LegacyStation =
        PopulationRules.BuildPlan(PopulationTestKit.Station());

    [Fact]
    public void DefaultDensity_IsAboutTwoHundredTimesLegacy_AndDeterministic()
    {
        Assert.Equal(PopulationDensity.LegacyMultiplier, LegacyStation.DensityMultiplier);
        Assert.Equal(96, LegacyStation.SlotCount);
        Assert.Equal(PopulationDensity.DefaultMultiplier, DenseStation.DensityMultiplier);
        Assert.False(DenseStation.IsLegacyDensity);
        Assert.Equal(DenseStation.SlotCount, DenseStation.ResidentCount);
        Assert.True(DenseStation.ResidentCount >= LegacyStation.SlotCount * 150, "Ожидался рост ~200×.");
        Assert.InRange(DenseStation.ResidentCount, 10_000, PopulationSlotLimits.MaxSlots);

        PopulationPlan again = PopulationRules.BuildPlan(PopulationTestKit.Station(residentMultiplier: 0));
        Assert.Equal(DenseStation.ResidentCount, again.ResidentCount);
        Assert.Equal(PopulationTestKit.PlanFingerprint(DenseStation), PopulationTestKit.PlanFingerprint(again));
        Assert.Equal(DenseStation.DensityTierPermille, again.DensityTierPermille);
    }

    [Fact]
    public void DensityTier_ScalesResidents_ByWealthTradeTechMigration()
    {
        PopulationPlan poor = PopulationRules.BuildPlan(PopulationTestKit.Station(
            siteId: "station:poor",
            wealth: 15,
            trade: 10,
            migration: 10,
            techLevel: 2,
            residentMultiplier: 0));
        PopulationPlan rich = PopulationRules.BuildPlan(PopulationTestKit.Station(
            siteId: "station:rich",
            wealth: 95,
            trade: 95,
            migration: 90,
            techLevel: 10,
            residentMultiplier: 0));
        Assert.True(rich.DensityTierPermille > poor.DensityTierPermille);
        Assert.True(rich.ResidentCount > poor.ResidentCount);
        Assert.True(poor.ResidentCount > 5_000);
        Assert.True(rich.ResidentCount <= PopulationSlotLimits.MaxSlots);

        // Формула плотности без сидов: одинаковые входы дают одинаковый тир.
        Assert.Equal(PopulationDensity.TierPermille(rich.Request), rich.DensityTierPermille);
        Assert.Equal(
            PopulationDensity.ResidentCount(rich.SizeClass, rich.Request),
            rich.ResidentCount);
    }

    [Fact]
    public void DensePlan_DistrictSlotsCoverAllResidents_WithoutGaps()
    {
        int cursor = 0;
        int aggregated = 0;
        var planner = new PopulationPlanner(DenseStation);
        Assert.Equal(DenseStation.Districts.Count, planner.Cells.Count);
        foreach (PopulationDistrict district in DenseStation.Districts)
        {
            Assert.Equal(cursor, district.SlotStart);
            Assert.True(district.SlotCount > 100, "Квартал плотной станции должен быть населённым.");
            Assert.Equal(district.SlotCount, district.ResidentCount);
            cursor += district.SlotCount;
        }

        Assert.Equal(DenseStation.ResidentCount, cursor);
        foreach (PopulationCellAggregate aggregate in planner.BuildAggregates())
        {
            aggregated += aggregate.ResidentCount;
            Assert.Equal(aggregate.ResidentCount, aggregate.RaceCounts.Sum());
            Assert.Equal(aggregate.ResidentCount, aggregate.ArchetypeCounts.Sum());
            Assert.True(aggregate.DayCount + aggregate.EveningCount + aggregate.NightCount + aggregate.DawnCount + aggregate.RestCount > 0);
        }

        Assert.Equal(DenseStation.ResidentCount, aggregated);
    }

    [Fact]
    public void DensePlan_MemberIds_AreUniqueAndReproducible_AcrossThousands()
    {
        var ids = new HashSet<ulong>();
        const int stride = 37;
        int sampled = 0;
        for (int slot = 0; slot < DenseStation.ResidentCount; slot += stride)
        {
            NpcPopulationMember member = PopulationMemberGenerator.Generate(DenseStation, slot);
            Assert.Equal(slot, member.Slot);
            Assert.True(ids.Add(member.MemberId), "id участника не должен повторяться.");
            Assert.Equal(
                PopulationTestKit.MemberFingerprint(member),
                PopulationTestKit.MemberFingerprint(PopulationMemberGenerator.Generate(DenseStation, slot)));
            Assert.NotNull(member.DistrictKey);
            Assert.NotNull(member.RoleTitle);
            Assert.NotEmpty(member.Schedule);
            sampled++;
        }

        Assert.True(sampled > 300);
    }

    [Fact]
    public void DensePlan_HighSlots_AreAddressableAndDistinct()
    {
        int last = DenseStation.ResidentCount - 1;
        NpcPopulationMember tail = PopulationMemberGenerator.Generate(DenseStation, last);
        Assert.Equal(last, tail.Slot);
        Assert.True(tail.Slot > 4095, "Слоты плотного места выходят за прежний предел 4095.");
        Assert.InRange(tail.DistrictId, 0, DenseStation.Districts.Count - 1);
        PopulationDistrict district = PopulationMemberGenerator.ResolveDistrict(DenseStation, last);
        Assert.Equal(tail.DistrictId, district.Id);
        Assert.Equal(tail.MemberId, PopulationMemberGenerator.Generate(DenseStation, last).MemberId);

        NpcPopulationMember head = PopulationMemberGenerator.Generate(DenseStation, 0);
        Assert.NotEqual(head.MemberId, tail.MemberId);
    }

    [Fact]
    public void Planner_Dense_RespectsBudgets_AndAggregatesFarCells()
    {
        var planner = new PopulationPlanner(DenseStation);
        PopulationDistrict district = DenseStation.Districts[0];
        PopulationFrame frame = planner.EvaluateFrame(new PopulationViewRequest
        {
            CurrentDistrictId = district.Id,
            CurrentFloor = district.Floor,
            GameHour = 12,
        });

        Assert.InRange(frame.Active.Count, 1, planner.Policy.MaxActive);
        Assert.True(frame.Visible.Count <= planner.Policy.MaxVisible);
        Assert.True(frame.Background.Count <= planner.Policy.MaxBackground);
        Assert.True(frame.CachedCount <= planner.Policy.MaxCached);
        Assert.True(frame.GeneratedCount <= planner.Policy.MaxGeneratedPerFrame);
        Assert.True(frame.EstimatedCacheBytes <= planner.Policy.MaxCached * PopulationPlanner.NpcCacheBytes);
        Assert.True(frame.SampledSlots <= planner.Cells.Count * planner.Policy.MaxCandidatesPerCell);
        Assert.True(frame.AccountedResidents <= DenseStation.ResidentCount);
        Assert.Equal(DenseStation.ResidentCount, frame.TotalSlots);

        // LOD-агрегаты покрывают все ячейки, включая отсечённые: тысяч объектов NPC нет.
        Assert.Equal(planner.Cells.Count, frame.Aggregates.Count);
        int aggregateTotal = 0;
        foreach (PopulationCellAggregate aggregate in frame.Aggregates)
        {
            aggregateTotal += aggregate.ResidentCount;
            Assert.InRange(aggregate.SampleSlot, 0, DenseStation.ResidentCount - 1);
            Assert.NotNull(aggregate.ShortLine);
        }

        Assert.Equal(DenseStation.ResidentCount, aggregateTotal);
        PopulationCellAggregate far = frame.Aggregates[frame.Aggregates.Count - 1];
        Assert.True(far.ResidentCount > 0);
        Assert.True(far.ArchetypeCounts.Sum() == far.ResidentCount);

        // Дальний кадр: NPC не материализуются, но агрегаты остаются полными.
        PopulationFrame distant = new PopulationPlanner(DenseStation).EvaluateFrame(new PopulationViewRequest
        {
            CameraX = 5000f,
            CameraY = 5000f,
            CameraZ = 5000f,
        });
        Assert.Empty(distant.Active);
        Assert.Empty(distant.Visible);
        Assert.Empty(distant.Background);
        Assert.Equal(DenseStation.ResidentCount, distant.CulledSlots);
        Assert.Equal(DenseStation.ResidentCount, distant.Aggregates.Sum(a => a.ResidentCount));
        Assert.Equal(0, distant.SampledSlots);
    }

    [Fact]
    public void Planner_Dense_LowSpec_IsTighterThanNormal()
    {
        PopulationDistrict district = DenseStation.Districts[0];
        var request = new PopulationViewRequest
        {
            CurrentDistrictId = district.Id,
            CurrentFloor = district.Floor,
            CameraX = 0f,
            CameraY = 0f,
            CameraZ = 0f,
        };
        PopulationFrame normal = new PopulationPlanner(DenseStation).EvaluateFrame(request);
        var lowPlanner = new PopulationPlanner(DenseStation);
        PopulationFrame low = lowPlanner.EvaluateFrame(new PopulationViewRequest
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
        Assert.True(low.GeneratedCount <= PopulationLodPolicy.LowSpec.MaxGeneratedPerFrame);
        Assert.True(low.ResidentCount <= normal.ResidentCount);
        Assert.True(low.SampledSlots <= normal.SampledSlots);
        Assert.True(lowPlanner.EstimatedCacheBytes <= PopulationLodPolicy.LowSpec.MaxCached * PopulationPlanner.NpcCacheBytes);
    }

    [Fact]
    public void Planner_Dense_TickBudget_CapsMaterialization()
    {
        var policy = new PopulationLodPolicy
        {
            ActiveDistance = 40f,
            VisibleDistance = 120f,
            BackgroundDistance = 400f,
            CullDistance = 500f,
            MaxActive = 32,
            MaxVisible = 32,
            MaxBackground = 32,
            MaxCached = 64,
            MaxCandidatesPerCell = 32,
            MaxGeneratedPerFrame = 6,
        };
        PopulationFrame frame = new PopulationPlanner(DenseStation, policy).EvaluateFrame(new PopulationViewRequest
        {
            CurrentDistrictId = 0,
            CurrentFloor = DenseStation.Districts[0].Floor,
        });
        Assert.True(frame.GeneratedCount <= 6);
        Assert.True(frame.ResidentCount <= 6);
        Assert.True(frame.SkippedByBudget > 0, "Бюджет тика должен откладывать материализацию.");
    }

    [Fact]
    public void Planner_RoomStreaming_MaterializesOnlyRequestedRoom()
    {
        var planner = new PopulationPlanner(DenseStation);
        PopulationCell room = planner.Cells[0];
        PopulationFrame frame = planner.EvaluateFrame(new PopulationViewRequest
        {
            CurrentDistrictId = room.DistrictId,
            CurrentFloor = room.Floor,
            OnlyCellKey = room.Key,
        });
        Assert.Equal(room.Key, frame.OnlyCellKey);
        Assert.NotEmpty(frame.Active);
        foreach (PopulationPlacedMember placed in frame.Active)
        {
            Assert.Equal(room.Key, placed.Cell.Key);
        }

        foreach (PopulationPlacedMember placed in frame.Visible)
        {
            Assert.Equal(room.Key, placed.Cell.Key);
        }

        foreach (PopulationPlacedMember placed in frame.Background)
        {
            Assert.Equal(room.Key, placed.Cell.Key);
        }

        Assert.Equal(DenseStation.ResidentCount - room.SlotCount, frame.CulledSlots);
        Assert.True(frame.Aggregates.Count == planner.Cells.Count);

        PopulationFrame wholePlace = new PopulationPlanner(DenseStation).EvaluateFrame(new PopulationViewRequest
        {
            CurrentDistrictId = room.DistrictId,
            CurrentFloor = room.Floor,
        });
        Assert.True(wholePlace.CulledSlots < frame.CulledSlots);
    }

    [Fact]
    public void Roster_DensePlan_ReportsCoverageAndAggregates()
    {
        PopulationRosterModel model = PopulationRosterModel.ForPlan(DenseStation, 24);
        Assert.Equal(24, model.ListedCount);
        Assert.Equal(DenseStation.ResidentCount, model.ResidentCount);
        Assert.True(model.ResidentCount > model.ListedCount);
        Assert.Contains("из", model.CoverageText, StringComparison.Ordinal);
        Assert.Equal(DenseStation.Districts.Count, model.Aggregates.Count);
        Assert.NotNull(model.AggregateForDistrict(DenseStation.Districts[0].Id));
        Assert.NotNull(model.SelectedMember);
        Assert.Equal(24, model.VisibleCount);
    }

    [Fact]
    public void State_DensePlan_RoundTripsHighSlotMemory()
    {
        Assert.True(DenseStation.ResidentCount > 4096);
        NpcPopulationMember member = PopulationMemberGenerator.Generate(DenseStation, DenseStation.ResidentCount - 1);
        Assert.True(member.Slot > 4095);

        var state = new PopulationState { WorldSeed = DenseStation.Request.WorldSeed };
        state.VisitSite(DenseStation, 10L);
        state.MeetMember(DenseStation, member, 11L, 40);
        state.RecordRareEncounter(DenseStation, member, 12L);
        state.AddSiteStanding(DenseStation, DenseStation.FactionId, 15, 13L);

        string json = state.ToJson();
        PopulationState restored = PopulationState.FromJson(json);
        Assert.False(restored.Clamped);
        Assert.Equal(DenseStation.ResidentCount, restored.Sites[0].ResidentCount);
        PopulationMemberMemoryEntry? entry = restored.FindMember(DenseStation.SiteKey, member.Slot);
        Assert.NotNull(entry);
        Assert.Equal(member.MemberId, entry!.MemberId);
        Assert.True(entry.Talks >= 1);
        Assert.Equal(member.Name, entry.Name);
        Assert.Contains(restored.RareEncounters, r => r.Slot == member.Slot);
        Assert.Equal(json, restored.ToJson());
    }

    [Fact]
    public void State_SlotAboveLimit_IsClampedAndFlagged()
    {
        var state = new PopulationState
        {
            Sites = new List<PopulationVisitedSiteEntry>
            {
                new() { SiteKey = "a", ResidentCount = PopulationSlotLimits.MaxSlots * 4 },
            },
            Members = new List<PopulationMemberMemoryEntry>
            {
                new() { SiteKey = "a", Slot = PopulationSlotLimits.MaxSlot * 4, Name = "X" },
            },
        };
        state.Normalize();
        Assert.True(state.Clamped);
        Assert.Equal(PopulationSlotLimits.MaxSlot, state.Members[0].Slot);
        Assert.Equal(PopulationSlotLimits.MaxSlots, state.Sites[0].ResidentCount);
    }

    [Fact]
    public void DensityRequest_NormalizationClampsMultiplier_AndKeepsLegacy()
    {
        PopulationSiteRequest dense = PopulationRules.NormalizeRequest(new PopulationSiteRequest
        {
            SiteKind = PopulationSiteKind.Station,
            ResidentMultiplier = 0,
        });
        Assert.Equal(PopulationDensity.DefaultMultiplier, dense.ResidentMultiplier);

        PopulationSiteRequest legacy = PopulationRules.NormalizeRequest(new PopulationSiteRequest
        {
            SiteKind = PopulationSiteKind.Station,
            ResidentMultiplier = PopulationDensity.LegacyMultiplier,
        });
        Assert.Equal(PopulationDensity.LegacyMultiplier, legacy.ResidentMultiplier);

        PopulationSiteRequest huge = PopulationRules.NormalizeRequest(new PopulationSiteRequest
        {
            SiteKind = PopulationSiteKind.Station,
            ResidentMultiplier = 100_000,
        });
        Assert.Equal(PopulationDensity.MaxMultiplier, huge.ResidentMultiplier);

        PopulationPlan capped = PopulationRules.BuildPlan(new PopulationSiteRequest
        {
            WorldSeed = 7UL,
            SiteId = "station:capped",
            SiteKind = PopulationSiteKind.Capital,
            Wealth = 100,
            Trade = 100,
            TechLevel = 10,
            Migration = 100,
            ResidentMultiplier = PopulationDensity.MaxMultiplier,
        });
        Assert.InRange(capped.ResidentCount, 1, PopulationSlotLimits.MaxSlots);
        Assert.True(capped.ResidentCount > DenseStation.ResidentCount);
    }

    [Fact]
    public void FrameFingerprint_DensePlanners_AreIdentical()
    {
        PopulationDistrict district = DenseStation.Districts[1];
        var request = new PopulationViewRequest
        {
            CurrentDistrictId = district.Id,
            CurrentFloor = district.Floor,
            CameraX = 2f,
            CameraY = 1f,
            CameraZ = -3f,
            CameraYawRadians = 0.7f,
            GameHour = 18,
        };
        PopulationFrame a = new PopulationPlanner(DenseStation).EvaluateFrame(request);
        PopulationFrame b = new PopulationPlanner(DenseStation).EvaluateFrame(request);
        Assert.Equal(PopulationTestKit.FrameFingerprint(a), PopulationTestKit.FrameFingerprint(b));
        Assert.Equal(a.CulledSlots, b.CulledSlots);
        Assert.Equal(a.SampledSlots, b.SampledSlots);
        Assert.Equal(a.SkippedByBudget, b.SkippedByBudget);
        Assert.Equal(
            a.Aggregates.Count.ToString(CultureInfo.InvariantCulture),
            b.Aggregates.Count.ToString(CultureInfo.InvariantCulture));
    }
}