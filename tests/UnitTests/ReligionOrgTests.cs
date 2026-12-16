using System;
using System.Collections.Generic;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Religion;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты религиозных организаций: духовенство, экономика, политика, святость и скандалы.</summary>
public sealed class ReligionOrgTests
{
    [Fact]
    public void Generate_IsDeterministic()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.ArchitectCult);
        ReligionOrg first = ReligionTestKit.SampleOrg(religion, kind: ReligionOrganizationKind.Cathedral);
        ReligionOrg second = ReligionTestKit.SampleOrg(religion, kind: ReligionOrganizationKind.Cathedral);
        Assert.Equal(ReligionOrgCodec.ToJson(first), ReligionOrgCodec.ToJson(second));
        Assert.True(first.OrgId != 0UL);
        Assert.Equal(religion.Id, first.ReligionId);
        Assert.Equal(religion.Name, first.ReligionName);
        Assert.False(string.IsNullOrWhiteSpace(first.Name));
    }

    [Fact]
    public void Generate_ChangesWithSeedCityAndKind()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion();
        string baseline = ReligionOrgCodec.ToJson(ReligionTestKit.SampleOrg(religion, kind: ReligionOrganizationKind.Cathedral));
        string otherSeed = ReligionOrgCodec.ToJson(ReligionTestKit.SampleOrg(religion, orgSeed: 100UL, kind: ReligionOrganizationKind.Cathedral));
        string otherCity = ReligionOrgCodec.ToJson(ReligionTestKit.SampleOrg(religion, citySeed: 56UL, kind: ReligionOrganizationKind.Cathedral));
        string otherKind = ReligionOrgCodec.ToJson(ReligionTestKit.SampleOrg(religion, kind: ReligionOrganizationKind.Monastery));
        Assert.NotEqual(baseline, otherSeed);
        Assert.NotEqual(baseline, otherCity);
        Assert.NotEqual(baseline, otherKind);
    }

    [Fact]
    public void Generate_HonorsKindAndFactionOverride()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.VoidCult);
        foreach (ReligionOrganizationKind kind in Enum.GetValues<ReligionOrganizationKind>())
        {
            ReligionOrg org = ReligionTestKit.SampleOrg(religion, kind: kind, orgSeed: 300UL + (ulong)(int)kind);
            Assert.Equal(kind, org.Kind);
            ReligionOrganizationKindDefinition definition = ReligionCatalog.GetOrganizationKind(kind);
            Assert.InRange(org.Followers, definition.MinFollowers, definition.MaxFollowers);
            Assert.StartsWith(definition.Title, org.Name, StringComparison.Ordinal);
            Assert.Equal(religion.Faction, org.Faction);
        }

        ReligionOrg other = ReligionOrgGenerator.Generate(new ReligionOrgGenerationRequest
        {
            WorldSeed = ReligionTestKit.WorldSeed,
            Religion = religion,
            CitySeed = 1UL,
            OrgSeed = 2UL,
            Faction = FactionId.EmpireOfDawn,
        });
        Assert.Equal(FactionId.EmpireOfDawn, other.Faction);
    }

    [Fact]
    public void Clergy_HasAllRanksOrdered_AndMonotonicHierarchy()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.ArchitectCult);
        ReligionOrg org = ReligionTestKit.SampleOrg(religion, kind: ReligionOrganizationKind.Cathedral);
        Assert.Equal(6, org.Clergy.Count);
        int sum = 0;
        for (int i = 0; i < org.Clergy.Count; i++)
        {
            Assert.Equal((ClergyRank)i, org.Clergy[i].Rank);
            Assert.True(org.Clergy[i].Count >= 1);
            Assert.InRange(org.Clergy[i].Influence, 0, 1000);
            sum += org.Clergy[i].Count;
        }

        Assert.Equal(sum, org.TotalClergy);
        Assert.True(org.GetClergyCount(ClergyRank.Novice) > org.GetClergyCount(ClergyRank.Primate));
        Assert.Equal(0, org.GetClergyCount((ClergyRank)999));
        Assert.True(org.Novices >= 0);
        Assert.True(org.Followers > 0);
    }

    [Fact]
    public void Economy_IsConsistent_AndTitheRulesHold()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion();
        ReligionOrg org = ReligionTestKit.SampleOrg(religion, kind: ReligionOrganizationKind.Temple);
        Assert.Equal(org.Economy.DonationsPerMonth + org.Economy.TradeIncome - org.Economy.Upkeep, org.Economy.NetIncome);
        Assert.InRange(org.Economy.TithePermille, 0, 300);
        Assert.InRange(org.Economy.LandHoldings, 0, 1000);
        Assert.True(org.Economy.TreasuryCredits > 0);
        Assert.True(org.Economy.DonationsPerMonth > 0);
        Assert.True(org.Economy.Upkeep > 0);
        Assert.Equal(org.Economy.TreasuryCredits, org.Clone().Economy.TreasuryCredits);

        Assert.Equal(100, ReligionOrgRules.TitheAmount(1000, 100));
        Assert.Equal(0, ReligionOrgRules.TitheAmount(-50, 100));
        Assert.Equal(300, ReligionOrgRules.TitheAmount(1000, 900));
        Assert.Equal(1000, ReligionOrgRules.MonthlyDonations(1000, 100));
        Assert.Equal(0, ReligionOrgRules.MonthlyDonations(-5, 100));
    }

    [Fact]
    public void Politics_AndSanctity_AreWithinBounds_AndPolicyMatchesRules()
    {
        for (ulong seed = 1; seed <= 8; seed++)
        {
            ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.MachineCult, religionSeed: seed);
            ReligionOrg org = ReligionTestKit.SampleOrg(religion, orgSeed: seed);
            Assert.InRange(org.Politics.Influence, 0, 1000);
            Assert.InRange(org.Politics.CityInfluence, 0, 1000);
            Assert.InRange(org.Politics.FactionAlignment, -1000, 1000);
            Assert.InRange(org.Sanctity, 0, 1000);
            Assert.InRange(org.Corruption, 0, 1000);
            Assert.InRange(org.MissionaryActivity, 0, 1000);
            Assert.InRange(org.AttitudeToPlayer, -1000, 1000);
            Assert.Equal(ReligionOrgRules.WantedPolicyFor(religion, org.Sanctity), org.WantedPolicy);
        }
    }

    [Fact]
    public void WantedPolicy_RespondsToMilitancySanctityAndMysticism()
    {
        var religion = new ReligionDef { Name = "Тест", Militancy = 800, Mysticism = 200 };
        Assert.Equal(WantedFaithPolicy.Hunt, ReligionOrgRules.WantedPolicyFor(religion, 600));
        Assert.Equal(WantedFaithPolicy.Neutral, ReligionOrgRules.WantedPolicyFor(religion, 100));

        religion.Militancy = 550;
        Assert.Equal(WantedFaithPolicy.Report, ReligionOrgRules.WantedPolicyFor(religion, 350));

        religion.Militancy = 300;
        religion.Mysticism = 700;
        Assert.Equal(WantedFaithPolicy.Shelter, ReligionOrgRules.WantedPolicyFor(religion, 350));

        religion.Mysticism = 100;
        religion.Archetype = ReligionArchetype.VoidCult;
        Assert.Equal(WantedFaithPolicy.Shelter, ReligionOrgRules.WantedPolicyFor(religion, 350));

        religion.Archetype = ReligionArchetype.Monotheism;
        Assert.Equal(WantedFaithPolicy.Neutral, ReligionOrgRules.WantedPolicyFor(religion, 350));
    }

    [Fact]
    public void AttitudeToPlayer_SharedFaithRaises_WantedLowers()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion();
        var shared = new FaithProfile { ProfileId = 1UL, ReligionId = religion.Id, Devotion = 800, Tolerance = 500 };
        var stranger = new FaithProfile { ProfileId = 2UL, ReligionId = religion.Id + 1UL, Devotion = 800, Tolerance = 500 };
        var apostate = new FaithProfile { ProfileId = 3UL, ReligionId = religion.Id, Devotion = 800, Heresy = HeresyKind.Open, HeresySeverity = 500 };
        int sharedAttitude = ReligionOrgRules.AttitudeToPlayer(religion, shared, 0);
        int strangerAttitude = ReligionOrgRules.AttitudeToPlayer(religion, stranger, 0);
        int wantedAttitude = ReligionOrgRules.AttitudeToPlayer(religion, shared, 4);
        int heresyAttitude = ReligionOrgRules.AttitudeToPlayer(religion, apostate, 0);
        Assert.True(sharedAttitude > strangerAttitude);
        Assert.True(sharedAttitude > wantedAttitude);
        Assert.True(sharedAttitude > heresyAttitude);
    }

    [Fact]
    public void AddScandal_ReducesSanctity_RaisesCorruption_AndLimitsHistory()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion();
        ReligionOrg open = ReligionTestKit.SampleOrg(religion);
        open.Sanctity = 800;
        open.Corruption = 200;
        open.Scandals.Clear();
        open.AddScandal(new ReligionScandal { Title = "Растрата", Severity = 400, CoveredUp = false });
        Assert.Single(open.Scandals);
        Assert.Equal(600, open.Sanctity);
        Assert.Equal(333, open.Corruption);

        ReligionOrg covered = ReligionTestKit.SampleOrg(religion);
        covered.Sanctity = 800;
        covered.Corruption = 200;
        covered.Scandals.Clear();
        covered.AddScandal(new ReligionScandal { Title = "Тихая растрата", Severity = 400, CoveredUp = true });
        Assert.Equal(700, covered.Sanctity);
        Assert.Equal(400, covered.Corruption);

        for (int i = 0; i < ReligionOrgRules.MaxScandals + 5; i++)
        {
            covered.AddScandal(new ReligionScandal { Title = "Скандал " + i, Severity = 10 });
        }

        Assert.Equal(ReligionOrgRules.MaxScandals, covered.Scandals.Count);
        Assert.InRange(covered.Sanctity, 0, 1000);
        Assert.InRange(covered.Corruption, 0, 1000);
    }

    [Fact]
    public void SanctityAfter_ClampsAndSubtracts()
    {
        Assert.Equal(1000, ReligionOrgRules.SanctityAfter(1200, -100, -100));
        Assert.Equal(0, ReligionOrgRules.SanctityAfter(100, 1000, 1000));
        Assert.Equal(650, ReligionOrgRules.SanctityAfter(800, 200, 200));
    }

    [Fact]
    public void RaceViews_AreUnique_AndContainOwnRace()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion();
        ReligionOrg org = ReligionTestKit.SampleOrg(religion);
        Assert.Equal(4, org.RaceViews.Count);
        var indexes = new HashSet<int>();
        RaceFaithView? own = null;
        foreach (RaceFaithView view in org.RaceViews)
        {
            Assert.True(indexes.Add(view.RaceIndex));
            Assert.InRange(view.Attitude, -1000, 1000);
            Assert.False(string.IsNullOrWhiteSpace(view.RaceName));
            Assert.False(string.IsNullOrWhiteSpace(view.Note));
            if (view.RaceIndex == religion.RaceIndex)
            {
                own = view;
            }
        }

        Assert.NotNull(own);
        Assert.Equal(religion.RaceName, own!.RaceName);
    }

    [Fact]
    public void Clone_IsDeep_AndNormalizeFixesBrokenOrganization()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion();
        ReligionOrg org = ReligionTestKit.SampleOrg(religion);
        int treasury = org.Economy.TreasuryCredits;
        string name = org.Name;
        ReligionOrg clone = org.Clone();
        clone.Economy.TreasuryCredits = treasury + 12345;
        clone.Name = "Изменено";
        clone.Scandals.Add(new ReligionScandal { Id = "extra", Title = "Лишний", Severity = 100 });
        Assert.Equal(treasury, org.Economy.TreasuryCredits);
        Assert.Equal(name, org.Name);

        var broken = new ReligionOrg
        {
            Kind = (ReligionOrganizationKind)99,
            Faction = (FactionId)99,
            WantedPolicy = (WantedFaithPolicy)99,
            Name = " ",
            Followers = -10,
            Novices = -1,
            Sanctity = 5000,
            Corruption = -20,
            MissionaryActivity = 9999,
            AttitudeToPlayer = -5000,
            Economy = null!,
            Politics = null!,
            Clergy = new List<ClergySlot>
            {
                null!,
                new() { Rank = (ClergyRank)99, Count = -5, Influence = 5000 },
                new() { Rank = ClergyRank.Novice, Count = 10, Influence = -3 },
                new() { Rank = ClergyRank.Novice, Count = 999, Influence = 100 },
            },
            RaceViews = new List<RaceFaithView>
            {
                null!,
                new() { RaceIndex = -5, RaceName = "", Attitude = 9999, Note = "" },
                new() { RaceIndex = 0, RaceName = "Дубль", Attitude = 0 },
            },
            Scandals = new List<ReligionScandal> { null!, new() { Id = "", Title = "", Text = "", Day = 1, Severity = 9000, CoveredUp = false } },
        };

        broken.Normalize();

        Assert.Equal(ReligionOrganizationKind.Shrine, broken.Kind);
        Assert.Equal(FactionId.FreeTradersGuild, broken.Faction);
        Assert.Equal(WantedFaithPolicy.Neutral, broken.WantedPolicy);
        Assert.False(string.IsNullOrWhiteSpace(broken.Name));
        Assert.Equal(0, broken.Followers);
        Assert.Equal(0, broken.Novices);
        Assert.Equal(1000, broken.Sanctity);
        Assert.Equal(0, broken.Corruption);
        Assert.Equal(1000, broken.MissionaryActivity);
        Assert.Equal(-1000, broken.AttitudeToPlayer);
        Assert.NotNull(broken.Economy);
        Assert.NotNull(broken.Politics);
        Assert.Single(broken.Clergy);
        Assert.Equal(ClergyRank.Novice, broken.Clergy[0].Rank);
        Assert.Equal(0, broken.Clergy[0].Count);
        Assert.Equal(1000, broken.Clergy[0].Influence);
        Assert.Single(broken.RaceViews);
        Assert.Equal(0, broken.RaceViews[0].RaceIndex);
        Assert.Equal(1000, broken.RaceViews[0].Attitude);
        Assert.Equal("неизвестная раса", broken.RaceViews[0].RaceName);
        Assert.Single(broken.Scandals);
        Assert.Equal(1000, broken.Scandals[0].Severity);
        Assert.True(broken.OrgId != 0UL);
    }

    [Fact]
    public void DistributeClergy_WithZeroTotal_ProducesZeroCounts()
    {
        List<ClergySlot> slots = ReligionOrgRules.DistributeClergy(0, 500);
        Assert.Equal(6, slots.Count);
        Assert.All(slots, slot => Assert.Equal(0, slot.Count));
    }
}
