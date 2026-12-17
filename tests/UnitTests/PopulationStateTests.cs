using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Population;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class PopulationStateTests
{
    [Fact]
    public void NewState_DefaultsToSchemaOneAndCleanClampedFlag()
    {
        var state = new PopulationState();
        Assert.Equal(PopulationState.CurrentSchemaVersion, state.SchemaVersion);
        Assert.Equal(1, PopulationState.CurrentSchemaVersion);
        Assert.False(state.Clamped);
        Assert.Empty(state.Sites);
        Assert.Empty(state.Members);
        Assert.Empty(state.Enclaves);
        Assert.Empty(state.RareEncounters);
        Assert.Empty(state.Relations);
        Assert.Null(state.FindSite("missing"));
        Assert.Null(state.FindMember("missing", 0));
        Assert.Null(state.FindRelation("missing", FactionId.FreeTradersGuild));
    }

    [Fact]
    public void VisitSiteAndDistrict_RecordVisitsDistrictsAndFloorsDeterministically()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        var state = new PopulationState { WorldSeed = plan.Request.WorldSeed };
        state.VisitSite(plan, 100);
        state.VisitDistrict(plan, 0, 120);
        state.VisitDistrict(plan, 0, 130);
        state.VisitDistrict(plan, 2, 140);
        state.VisitDistrict(plan, 999, 150);
        PopulationVisitedSiteEntry? site = state.FindSite(plan.SiteKey);
        Assert.NotNull(site);
        Assert.Equal(5, site!.Visits);
        Assert.Equal(100, site.FirstVisitSecond);
        Assert.Equal(150, site.LastVisitSecond);
        Assert.Equal(plan.Seed, site.SiteSeed);
        Assert.Equal(plan.SiteKind, site.SiteKind);
        Assert.Equal(new[] { 0, 2 }, site.VisitedDistrictIds);
        Assert.Equal(new[] { plan.FindDistrict(0)!.Floor, plan.FindDistrict(2)!.Floor }, site.VisitedFloors.Distinct().OrderBy(x => x).ToArray());
        state.VisitSite(plan, 50);
        Assert.Equal(50, site.FirstVisitSecond);
        Assert.Equal(150, site.LastVisitSecond);
    }

    [Fact]
    public void DiscoverEnclave_IsIdempotentAndUpdatesSiteKeys()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station(migration: 75, trade: 80));
        Assert.NotEmpty(plan.Enclaves);
        PopulationEnclave enclave = plan.Enclaves[0];
        var state = new PopulationState { WorldSeed = plan.Request.WorldSeed };
        state.DiscoverEnclave(plan, enclave, 200);
        state.DiscoverEnclave(plan, enclave, 150);
        Assert.Single(state.Enclaves);
        Assert.Equal(150, state.Enclaves[0].DiscoveredSecond);
        Assert.Equal(enclave.Key, state.Enclaves[0].EnclaveKey);
        Assert.Equal(enclave.Race, state.Enclaves[0].Race);
        PopulationVisitedSiteEntry? site = state.FindSite(plan.SiteKey);
        Assert.NotNull(site);
        Assert.Contains(enclave.Key, site!.KnownEnclaveKeys);
        Assert.Single(site.KnownEnclaveKeys);
    }

    [Fact]
    public void MeetMember_RecordsTalksAndClampsStanding()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, 3);
        var state = new PopulationState { WorldSeed = plan.Request.WorldSeed };
        state.MeetMember(plan, member, 10, 50);
        state.MeetMember(plan, member, 20, 5000);
        PopulationMemberMemoryEntry? entry = state.FindMember(plan.SiteKey, member.Slot);
        Assert.NotNull(entry);
        Assert.True(entry!.Met);
        Assert.Equal(2, entry.Talks);
        Assert.Equal(1000, entry.Standing);
        Assert.Equal(20, entry.LastTalkSecond);
        Assert.Equal(member.MemberId, entry.MemberId);
        Assert.Equal(member.RaceArchetype, entry.Race);
        state.MeetMember(plan, member, 30, -5000);
        Assert.Equal(0, entry.Standing);
        state.MeetMember(plan, member, 40, -5000);
        Assert.Equal(-1000, entry.Standing);
        Assert.Equal(4, state.FindSite(plan.SiteKey)!.Visits);
    }

    [Fact]
    public void RecordRareEncounter_AndSiteStanding_AreDeduplicatedAndClamped()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, 7);
        var state = new PopulationState { WorldSeed = plan.Request.WorldSeed };
        state.RecordRareEncounter(plan, member, 300);
        state.RecordRareEncounter(plan, member, 200);
        Assert.Single(state.RareEncounters);
        Assert.True(state.RareEncounters[0].Discovered);
        Assert.Equal(200, state.RareEncounters[0].EncounterSecond);
        Assert.Equal(member.MemberId, state.RareEncounters[0].MemberId);
        state.AddSiteStanding(plan, plan.FactionId, 300, 400);
        state.AddSiteStanding(plan, plan.FactionId, 3000, 450);
        PopulationSiteStandingEntry? relation = state.FindRelation(plan.SiteKey, plan.FactionId);
        Assert.NotNull(relation);
        Assert.Equal(1000, relation!.Standing);
        Assert.Equal(450, relation.LastUpdatedSecond);
    }

    [Fact]
    public void JsonRoundTrip_PreservesFullState()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        NpcPopulationMember member = PopulationMemberGenerator.Generate(plan, 5);
        var state = new PopulationState { WorldSeed = 42UL };
        state.VisitDistrict(plan, 0, 10);
        state.DiscoverEnclave(plan, plan.Enclaves[0], 11);
        state.MeetMember(plan, member, 12, 30);
        state.RecordRareEncounter(plan, member, 13);
        state.AddSiteStanding(plan, plan.FactionId, 25, 14);
        string json = PopulationState.ToJson(state);
        Assert.Contains("\"schemaVersion\"", json, StringComparison.Ordinal);
        Assert.Contains("\"station\"", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("clamped", json, StringComparison.OrdinalIgnoreCase);
        Assert.True(PopulationState.TryFromJson(json, out PopulationState? restored));
        Assert.NotNull(restored);
        Assert.False(restored!.Clamped);
        Assert.Equal(json, restored.ToJson());
        Assert.Equal(state.Members[0].Standing, restored.Members[0].Standing);
        Assert.Equal(state.Sites[0].VisitedDistrictIds.Count, restored.Sites[0].VisitedDistrictIds.Count);
    }

    [Fact]
    public void FromJson_CleansBrokenDataAndMarksClamped()
    {
        const string json = """
        {
          "schemaVersion": 1,
          "worldSeed": 5,
          "sites": [
            null,
            {
              "siteKey": " site:a ",
              "siteSeed": 1,
              "siteKind": "Station",
              "visits": -5,
              "firstVisitSecond": -10,
              "lastVisitSecond": 2,
              "visitedDistrictIds": [3, 1, 3, 99999],
              "visitedFloors": [2, -1],
              "knownEnclaveKeys": [" k1 ", "", "k1", "k2"]
            }
          ],
          "members": null,
          "enclaves": [null],
          "rareEncounters": [],
          "relations": null
        }
        """;
        PopulationState state = PopulationState.FromJson(json);
        Assert.True(state.Clamped);
        Assert.Single(state.Sites);
        PopulationVisitedSiteEntry site = state.Sites[0];
        Assert.Equal("site:a", site.SiteKey);
        Assert.Equal(0, site.Visits);
        Assert.Equal(0, site.FirstVisitSecond);
        Assert.Equal(new[] { 1, 3, 4096 }, site.VisitedDistrictIds);
        Assert.Equal(new[] { 0, 2 }, site.VisitedFloors);
        Assert.Equal(new[] { "k1", "k2" }, site.KnownEnclaveKeys);
        Assert.NotNull(state.Members);
        Assert.Empty(state.Members);
        Assert.NotNull(state.Enclaves);
        Assert.Empty(state.Enclaves);
        Assert.NotNull(state.Relations);
    }

    [Fact]
    public void FromJson_InvalidJsonOrSchema_ThrowsAndTryReturnsFalse()
    {
        Assert.Throws<ArgumentNullException>(() => PopulationState.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => PopulationState.FromJson(""));
        Assert.Throws<InvalidDataException>(() => PopulationState.FromJson("   "));
        Assert.Throws<InvalidDataException>(() => PopulationState.FromJson("{not json"));
        Assert.Throws<InvalidDataException>(() => PopulationState.FromJson("null"));
        Assert.Throws<InvalidDataException>(() => PopulationState.FromJson("{\"schemaVersion\": 2}"));
        Assert.False(PopulationState.TryFromJson(null, out _));
        Assert.False(PopulationState.TryFromJson("", out _));
        Assert.False(PopulationState.TryFromJson("{not json", out _));
        Assert.False(PopulationState.TryFromJson("{\"schemaVersion\": 99}", out _));
        Assert.True(PopulationState.TryFromJson("{\"schemaVersion\": 1}", out PopulationState? state));
        Assert.NotNull(state);
    }

    [Fact]
    public void Normalize_DedupesAndSortsAllCollections()
    {
        var state = new PopulationState
        {
            Sites = new List<PopulationVisitedSiteEntry>
            {
                new() { SiteKey = "b", SiteSeed = 2, SiteKind = PopulationSiteKind.City, Visits = 1 },
                new() { SiteKey = "a", SiteSeed = 1, SiteKind = PopulationSiteKind.Station, Visits = 1 },
                new() { SiteKey = "a", SiteSeed = 1, SiteKind = PopulationSiteKind.Station, Visits = 2, VisitedDistrictIds = new List<int> { 2 } },
            },
            Members = new List<PopulationMemberMemoryEntry>
            {
                new() { SiteKey = "a", Slot = 2, Name = "B", Standing = 100 },
                new() { SiteKey = "a", Slot = 2, Name = "B", Standing = 150 },
                new() { SiteKey = "a", Slot = 1, Name = "A", Standing = 10 },
            },
            Enclaves = new List<PopulationEnclaveDiscoveryEntry>
            {
                new() { SiteKey = "a", EnclaveKey = "e2", RaceName = "R" },
                new() { SiteKey = "a", EnclaveKey = "e1", RaceName = "R" },
                new() { SiteKey = "a", EnclaveKey = "e1", RaceName = "R" },
            },
            RareEncounters = new List<PopulationRareEncounterEntry>
            {
                new() { SiteKey = "a", Slot = 5, Name = "X" },
                new() { SiteKey = "a", Slot = 5, Name = "X" },
                new() { SiteKey = "a", Slot = 1, Name = "Y" },
            },
            Relations = new List<PopulationSiteStandingEntry>
            {
                new() { SiteKey = "a", Faction = FactionId.RustRaiders, Standing = 10 },
                new() { SiteKey = "a", Faction = FactionId.EmpireOfDawn, Standing = 20 },
                new() { SiteKey = "a", Faction = FactionId.EmpireOfDawn, Standing = 20 },
            },
        };
        state.Normalize();
        Assert.True(state.Clamped);
        Assert.Equal(new[] { "a", "b" }, state.Sites.ConvertAll(x => x.SiteKey));
        Assert.Equal(3, state.Sites[0].Visits);
        Assert.Contains(2, state.Sites[0].VisitedDistrictIds);
        Assert.Equal(new[] { 1, 2 }, state.Members.ConvertAll(x => x.Slot));
        Assert.Equal(250, state.Members[1].Standing);
        Assert.Equal(new[] { "e1", "e2" }, state.Enclaves.ConvertAll(x => x.EnclaveKey));
        Assert.Equal(new[] { 1, 5 }, state.RareEncounters.ConvertAll(x => x.Slot));
        Assert.Equal(new[] { FactionId.EmpireOfDawn, FactionId.RustRaiders }, state.Relations.ConvertAll(x => x.Faction));
        Assert.Equal(40, state.Relations[0].Standing);
    }

    [Fact]
    public void Normalize_EnforcesCollectionLimits()
    {
        var state = new PopulationState();
        for (int i = 0; i < 300; i++)
        {
            string key = "site-" + i.ToString("D3", System.Globalization.CultureInfo.InvariantCulture);
            state.Sites.Add(new PopulationVisitedSiteEntry { SiteKey = key, SiteKind = PopulationSiteKind.Station });
            state.Members.Add(new PopulationMemberMemoryEntry { SiteKey = key, Slot = i, Name = "N" });
            state.Enclaves.Add(new PopulationEnclaveDiscoveryEntry { SiteKey = key, EnclaveKey = "e" + i, RaceName = "R" });
            state.RareEncounters.Add(new PopulationRareEncounterEntry { SiteKey = key, Slot = i, Name = "N" });
            state.Relations.Add(new PopulationSiteStandingEntry { SiteKey = key, Faction = (FactionId)(i % 6), Standing = 1 });
            state.Relations.Add(new PopulationSiteStandingEntry { SiteKey = key + "-x", Faction = FactionId.RustRaiders, Standing = 1 });
        }

        state.Normalize();
        Assert.True(state.Clamped);
        Assert.Equal(PopulationState.MaxSites, state.Sites.Count);
        Assert.Equal(PopulationState.MaxMembers, state.Members.Count);
        Assert.Equal(PopulationState.MaxEnclaves, state.Enclaves.Count);
        Assert.Equal(PopulationState.MaxRareEncounters, state.RareEncounters.Count);
        Assert.Equal(PopulationState.MaxRelations, state.Relations.Count);
    }

    [Fact]
    public void Clone_IsDeepAndIndependent()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        var state = new PopulationState { WorldSeed = 9UL };
        state.VisitDistrict(plan, 0, 1);
        PopulationState clone = state.Clone();
        clone.VisitDistrict(plan, 1, 2);
        clone.AddSiteStanding(plan, plan.FactionId, 100, 3);
        Assert.NotEqual(state.Sites[0].VisitedDistrictIds.Count, clone.Sites[0].VisitedDistrictIds.Count);
        Assert.Null(state.FindRelation(plan.SiteKey, plan.FactionId));
        Assert.NotNull(clone.FindRelation(plan.SiteKey, plan.FactionId));
    }

    [Fact]
    public void StateMutations_DoNotChangePlanOrMemberDeterminism()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        string planBefore = PopulationTestKit.PlanFingerprint(plan);
        NpcPopulationMember memberBefore = PopulationMemberGenerator.Generate(plan, 4);
        string memberBeforeFp = PopulationTestKit.MemberFingerprint(memberBefore);
        var state = new PopulationState { WorldSeed = plan.Request.WorldSeed };
        state.VisitDistrict(plan, 0, 10);
        state.MeetMember(plan, memberBefore, 11, 75);
        state.RecordRareEncounter(plan, memberBefore, 12);
        state.AddSiteStanding(plan, plan.FactionId, -40, 13);
        Assert.Equal(planBefore, PopulationTestKit.PlanFingerprint(PopulationRules.BuildPlan(PopulationTestKit.Station())));
        Assert.Equal(memberBeforeFp, PopulationTestKit.MemberFingerprint(PopulationMemberGenerator.Generate(plan, 4)));
    }

    [Fact]
    public void SiteLimit_WhenFull_MarksClampedAndKeepsExisting()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        var state = new PopulationState { WorldSeed = plan.Request.WorldSeed };
        for (int i = 0; i < PopulationState.MaxSites; i++)
        {
            state.Sites.Add(new PopulationVisitedSiteEntry { SiteKey = "s" + i, SiteKind = PopulationSiteKind.Station });
        }

        state.VisitSite(plan, 5);
        Assert.True(state.Clamped);
        Assert.Equal(PopulationState.MaxSites, state.Sites.Count);
        Assert.Null(state.FindSite(plan.SiteKey));
    }
}
