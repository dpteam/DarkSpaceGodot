using System;
using System.Collections.Generic;
using DarkSpace.Core.Population;
using DarkSpace.Core.Station;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class PopulationAdapterAndRosterTests
{
    [Fact]
    public void Adapter_ConstructorAndNpcIdRange_AreSafe()
    {
        Assert.Throws<ArgumentNullException>(() => new HubPopulationAdapter(null!));
        Assert.Equal(HubPopulationAdapter.NpcIdBase, HubPopulationAdapter.NpcIdForSlot(0));
        Assert.Equal(HubPopulationAdapter.NpcIdBase + 5, HubPopulationAdapter.NpcIdForSlot(5));
        Assert.InRange(HubPopulationAdapter.NpcIdForSlot(-10), HubPopulationAdapter.NpcIdBase, HubPopulationAdapter.NpcIdBase + HubPopulationAdapter.MaxNpcSlots - 1);
        Assert.InRange(HubPopulationAdapter.NpcIdForSlot(99999), HubPopulationAdapter.NpcIdBase, HubPopulationAdapter.NpcIdBase + HubPopulationAdapter.MaxNpcSlots - 1);
    }

    [Fact]
    public void Adapter_BuildOccupants_FromFrame_IsSortedAndClampedToHub()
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
        var adapter = new HubPopulationAdapter(plan);
        IReadOnlyList<HubPopulationOccupant> occupants = adapter.BuildOccupants(frame);
        Assert.NotEmpty(occupants);
        int previousSlot = -1;
        foreach (HubPopulationOccupant occupant in occupants)
        {
            Assert.True(occupant.Member.Slot > previousSlot);
            previousSlot = occupant.Member.Slot;
            Assert.True(occupant.NpcId >= HubPopulationAdapter.NpcIdBase);
            Assert.Equal(HubPopulationAdapter.NpcIdForSlot(occupant.Member.Slot), occupant.NpcId);
            Assert.Equal(HubPopulationAdapter.NpcIdForSlot(occupant.Member.Slot), occupant.Sample.PlayerId);
            Assert.InRange(occupant.Sample.X, HubPresenceRoster.MinX, HubPresenceRoster.MaxX);
            Assert.InRange(occupant.Sample.Y, HubPresenceRoster.MinY, HubPresenceRoster.MaxY);
            Assert.InRange(occupant.Sample.Z, HubPresenceRoster.MinZ, HubPresenceRoster.MaxZ);
            Assert.True(occupant.Sample.Name!.Length <= HubPresenceRoster.MaxNameLength);
            Assert.NotEqual(PopulationLod.Background, occupant.Lod);
            Assert.Equal(occupant.Member.AnchorKey, occupant.AnchorKey);
        }

        IReadOnlyList<HubPopulationOccupant> withBackground = adapter.BuildOccupants(frame, includeBackground: true);
        Assert.True(withBackground.Count >= occupants.Count);
        Assert.Throws<ArgumentNullException>(() => adapter.BuildOccupants(null!));
    }

    [Fact]
    public void Adapter_PopulateRoster_SyncsOwnNpcIdsAndLeavesPlayersUntouched()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        var planner = new PopulationPlanner(plan);
        PopulationDistrict district = plan.Districts[0];
        var request = new PopulationViewRequest
        {
            CurrentDistrictId = district.Id,
            CurrentFloor = district.Floor,
            CameraX = 0f,
            CameraY = 0f,
            CameraZ = 0f,
        };
        var roster = new HubPresenceRoster();
        Assert.True(roster.Upsert(new HubPresenceSample(7, "Игрок", 1f, 0f, 1f, 0f), out _));
        var adapter = new HubPopulationAdapter(plan);
        PopulationFrame frame = planner.EvaluateFrame(request);
        HubPopulationSyncResult first = adapter.PopulateRoster(roster, frame);
        Assert.True(first.Added > 0);
        Assert.Equal(0, first.Removed);
        Assert.Equal(first.Occupants.Count, first.Count);
        Assert.True(roster.Contains(7));
        Assert.Equal(1 + first.Added, roster.Count);
        Assert.True(roster.TryGet(HubPopulationAdapter.NpcIdForSlot(first.Occupants[0].Member.Slot), out _));
        Assert.Equal(PopulationTestKit.MemberFingerprint(first.Occupants[0].Member), PopulationTestKit.MemberFingerprint(PopulationMemberGenerator.Generate(plan, first.Occupants[0].Member.Slot)));
        Assert.Throws<ArgumentNullException>(() => adapter.PopulateRoster(null!, frame));
        Assert.Throws<ArgumentNullException>(() => adapter.PopulateRoster(roster, null!));

        PopulationFrame far = planner.EvaluateFrame(new PopulationViewRequest { CameraX = 5000f, CameraY = 5000f, CameraZ = 5000f });
        HubPopulationSyncResult second = adapter.PopulateRoster(roster, far);
        Assert.True(second.Removed > 0);
        Assert.Equal(0, second.Count);
        Assert.True(roster.Contains(7));
        Assert.Equal(1, roster.Count);
    }

    [Fact]
    public void Adapter_ClearFromRoster_RemovesOnlyManaged()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        var planner = new PopulationPlanner(plan);
        var roster = new HubPresenceRoster();
        roster.Upsert(new HubPresenceSample(11, "Друг", 0f, 0f, 0f, 0f), out _);
        PopulationFrame frame = planner.EvaluateFrame(new PopulationViewRequest { CurrentDistrictId = 0, CurrentFloor = plan.Districts[0].Floor });
        var adapter = new HubPopulationAdapter(plan);
        adapter.PopulateRoster(roster, frame);
        Assert.True(adapter.ManagedCount > 0);
        int managed = adapter.ManagedCount;
        int removed = adapter.ClearFromRoster(roster);
        Assert.Equal(managed, removed);
        Assert.Equal(0, adapter.ManagedCount);
        Assert.False(roster.Contains(HubPopulationAdapter.NpcIdForSlot(0)));
        Assert.True(roster.Contains(11));
        Assert.Equal(0, adapter.ClearFromRoster(roster));
        Assert.Throws<ArgumentNullException>(() => adapter.ClearFromRoster(null!));
    }

    [Fact]
    public void Adapter_BuildSample_ClampsAndTruncatesName()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, 0);
        HubPresenceSample sample = HubPopulationAdapter.BuildSample(member, 999f, -999f, -999f, 100f);
        Assert.Equal(HubPresenceRoster.MaxX, sample.X);
        Assert.Equal(HubPresenceRoster.MinY, sample.Y);
        Assert.Equal(HubPresenceRoster.MinZ, sample.Z);
        Assert.InRange(sample.Yaw, -MathF.PI, MathF.PI);
        Assert.True(sample.Name!.Length <= HubPresenceRoster.MaxNameLength);
        Assert.Equal(HubPopulationAdapter.NpcIdForSlot(member.Slot), sample.PlayerId);
        Assert.Throws<ArgumentNullException>(() => HubPopulationAdapter.BuildSample(null!, 0f, 0f, 0f, 0f));
    }

    [Fact]
    public void Adapter_UsesExistingNpcCatalogAndBuildsPromptLines()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, 2);
        var definition = HubPopulationAdapter.CatalogArchetype(member);
        Assert.Equal(member.Archetype, definition.Archetype);
        Assert.Equal(member.Profile.Title, definition.Title);
        Assert.NotEmpty(definition.Lines);
        var adapter = new HubPopulationAdapter(plan);
        PopulationFrame frame = new PopulationPlanner(plan).EvaluateFrame(new PopulationViewRequest { CurrentDistrictId = 0, CurrentFloor = plan.Districts[0].Floor });
        HubPopulationOccupant occupant = adapter.BuildOccupants(frame)[0];
        Assert.Contains(occupant.Member.RaceLabel, occupant.Prompt, StringComparison.Ordinal);
        Assert.Contains(occupant.Member.RoleTitle, occupant.Prompt, StringComparison.Ordinal);
        Assert.Contains(occupant.DisplayName, occupant.Prompt, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(HubPopulationAdapter.HubAnchorLabel(member)));
        Assert.Contains(member.FactionName, HubPopulationAdapter.FactionLine(member), StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>(() => HubPopulationAdapter.CatalogArchetype(null!));
        Assert.Throws<ArgumentNullException>(() => HubPopulationAdapter.HubAnchorLabel(null!));
        Assert.Throws<ArgumentNullException>(() => HubPopulationAdapter.FactionLine(null!));
    }

    [Fact]
    public void Adapter_SamePlanAndView_ProducesIdenticalOccupants()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        var request = new PopulationViewRequest { CurrentDistrictId = 0, CurrentFloor = plan.Districts[0].Floor };
        HubPopulationSyncResult a = new HubPopulationAdapter(plan).PopulateRoster(
            new HubPresenceRoster(),
            new PopulationPlanner(plan).EvaluateFrame(request));
        HubPopulationSyncResult b = new HubPopulationAdapter(plan).PopulateRoster(
            new HubPresenceRoster(),
            new PopulationPlanner(plan).EvaluateFrame(request));
        Assert.Equal(a.Occupants.Count, b.Occupants.Count);
        for (int i = 0; i < a.Occupants.Count; i++)
        {
            Assert.Equal(a.Occupants[i].NpcId, b.Occupants[i].NpcId);
            Assert.Equal(a.Occupants[i].AnchorKey, b.Occupants[i].AnchorKey);
            Assert.Equal(a.Occupants[i].Sample.X, b.Occupants[i].Sample.X);
            Assert.Equal(a.Occupants[i].Sample.Y, b.Occupants[i].Sample.Y);
            Assert.Equal(a.Occupants[i].Sample.Z, b.Occupants[i].Sample.Z);
            Assert.Equal(a.Occupants[i].Sample.Yaw, b.Occupants[i].Sample.Yaw);
        }
    }

    [Fact]
    public void RosterModel_ForPlan_ValidatesArgumentsAndOrdersMembers()
    {
        Assert.Throws<ArgumentNullException>(() => new PopulationRosterModel(null!, Array.Empty<NpcPopulationMember>()));
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        Assert.Throws<ArgumentNullException>(() => new PopulationRosterModel(plan, null!));
        PopulationRosterModel model = PopulationRosterModel.ForPlan(plan, 20);
        Assert.Equal(20, model.AllMembers.Count);
        Assert.Equal(20, model.VisibleCount);
        for (int i = 0; i < model.AllMembers.Count; i++)
        {
            Assert.Equal(i, model.AllMembers[i].Slot);
        }

        PopulationRosterModel full = PopulationRosterModel.ForPlan(plan);
        Assert.Equal(plan.SlotCount, full.AllMembers.Count);
        Assert.Equal(PopulationFilterDimension.All, model.FilterDimension);
        Assert.Equal(-1, model.FilterKey);
        Assert.Equal("все", model.FilterLabel);
        Assert.NotNull(model.SelectedMember);
        Assert.Equal(0, model.SelectedIndex);
        IReadOnlyList<PopulationRosterFilterOption> all = model.OptionsFor(PopulationFilterDimension.All);
        Assert.Single(all);
        Assert.Equal(20, all[0].Count);
    }

    [Fact]
    public void RosterModel_FiltersByRaceDistrictRoleAndFloor()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        PopulationRosterModel model = PopulationRosterModel.ForPlan(plan);
        PopulationFilterDimension[] dimensions =
        {
            PopulationFilterDimension.Race,
            PopulationFilterDimension.District,
            PopulationFilterDimension.Role,
            PopulationFilterDimension.Floor,
        };
        foreach (PopulationFilterDimension dimension in dimensions)
        {
            IReadOnlyList<PopulationRosterFilterOption> options = model.OptionsFor(dimension);
            Assert.NotEmpty(options);
            foreach (PopulationRosterFilterOption option in options)
            {
                model.SetFilter(dimension, option.Key);
                Assert.Equal(option.Key, model.FilterKey);
                Assert.Equal(option.Label, model.FilterLabel);
                Assert.Equal(option.Count, model.VisibleCount);
                Assert.True(model.VisibleCount > 0);
                foreach (NpcPopulationMember member in model.VisibleMembers)
                {
                    bool match = dimension switch
                    {
                        PopulationFilterDimension.Race => (int)member.RaceArchetype == option.Key,
                        PopulationFilterDimension.District => member.DistrictId == option.Key,
                        PopulationFilterDimension.Role => (int)member.Archetype == option.Key,
                        _ => member.Floor == option.Key,
                    };
                    Assert.True(match);
                }
            }
        }
    }

    [Fact]
    public void RosterModel_CyclesDimensionAndValue_AndResets()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        PopulationRosterModel model = PopulationRosterModel.ForPlan(plan, 32);
        int allCount = model.VisibleCount;
        model.CycleDimension(1);
        Assert.Equal(PopulationFilterDimension.Race, model.FilterDimension);
        Assert.Equal(-1, model.FilterKey);
        model.CycleDimension(1);
        Assert.Equal(PopulationFilterDimension.District, model.FilterDimension);
        model.CycleDimension(1);
        Assert.Equal(PopulationFilterDimension.Role, model.FilterDimension);
        model.CycleDimension(1);
        Assert.Equal(PopulationFilterDimension.Floor, model.FilterDimension);
        model.CycleDimension(1);
        Assert.Equal(PopulationFilterDimension.All, model.FilterDimension);
        model.CycleDimension(-1);
        Assert.Equal(PopulationFilterDimension.Floor, model.FilterDimension);
        model.CycleFilterValue(1);
        Assert.NotEqual(-1, model.FilterKey);
        int count = model.VisibleCount;
        for (int i = 0; i < model.OptionsFor(PopulationFilterDimension.Floor).Count + 2; i++)
        {
            model.CycleFilterValue(1);
        }

        Assert.InRange(model.VisibleCount, 0, model.AllMembers.Count);
        _ = count;
        model.ResetFilter();
        Assert.Equal(PopulationFilterDimension.All, model.FilterDimension);
        Assert.Equal(-1, model.FilterKey);
        Assert.Equal(allCount, model.VisibleCount);
    }

    [Fact]
    public void RosterModel_SelectionWrapsMovesAndScrolls()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        PopulationRosterModel model = PopulationRosterModel.ForPlan(plan, 20);
        Assert.Equal(0, model.SelectedIndex);
        model.SelectPrevious();
        Assert.Equal(19, model.SelectedIndex);
        model.SelectNext();
        Assert.Equal(0, model.SelectedIndex);
        model.Select(999);
        Assert.Equal(19, model.SelectedIndex);
        model.Select(-5);
        Assert.Equal(0, model.SelectedIndex);
        model.MoveSelection(5);
        Assert.Equal(5, model.SelectedIndex);
        model.MoveSelection(-100);
        Assert.Equal(0, model.SelectedIndex);
        Assert.Equal(0, model.EnsureVisible(0, 10));
        model.Select(15);
        Assert.Equal(6, model.EnsureVisible(0, 10));
        model.Select(3);
        Assert.Equal(3, model.EnsureVisible(10, 10));
        Assert.Equal(3, model.EnsureVisible(3, 10));
        Assert.NotNull(model.SelectedMember);
        Assert.Equal(model.VisibleMembers[model.SelectedIndex].Slot, model.SelectedMember!.Slot);
    }

    [Fact]
    public void RosterModel_EmptyFilterAndAllDimensionCycles_AreSafe()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        PopulationRosterModel model = PopulationRosterModel.ForPlan(plan, 12);
        model.SetFilter(PopulationFilterDimension.District, 9999);
        Assert.Equal(0, model.VisibleCount);
        Assert.Null(model.SelectedMember);
        model.SelectNext();
        model.SelectPrevious();
        model.Select(3);
        model.MoveSelection(2);
        Assert.Equal(0, model.SelectedIndex);
        Assert.Equal(0, model.EnsureVisible(0, 10));
        model.SetFilter(PopulationFilterDimension.All, 999);
        Assert.Equal(-1, model.FilterKey);
        Assert.Equal(12, model.VisibleCount);
        model.CycleFilterValue(1);
        Assert.Equal(-1, model.FilterKey);
        model.SetFilter(PopulationFilterDimension.Race, -1);
        Assert.Equal(12, model.VisibleCount);
    }

    [Fact]
    public void RosterModel_NullEntriesAreIgnoredAndSorted()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        NpcPopulationMember a = PopulationMemberGenerator.Generate(plan, 4);
        NpcPopulationMember b = PopulationMemberGenerator.Generate(plan, 1);
        var model = new PopulationRosterModel(plan, new NpcPopulationMember[] { a, null!, b });
        Assert.Equal(2, model.AllMembers.Count);
        Assert.Equal(1, model.AllMembers[0].Slot);
        Assert.Equal(4, model.AllMembers[1].Slot);
    }
}
