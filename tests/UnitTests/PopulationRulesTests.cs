using System;
using System.Collections.Generic;
using DarkSpace.Core.Data;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Language;
using DarkSpace.Core.Npc;
using DarkSpace.Core.Population;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class PopulationRulesTests
{
    [Fact]
    public void BuildPlan_NullRequest_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => PopulationRules.BuildPlan(null!));
        Assert.Throws<ArgumentNullException>(() => PopulationRules.NormalizeRequest(null!));
        Assert.Throws<ArgumentNullException>(() => PopulationRules.ComputeSiteSeed(null!));
    }

    [Fact]
    public void BuildPlan_SameRequest_ProducesIdenticalPlanAndMembers()
    {
        PopulationPlan first = PopulationRules.BuildPlan(PopulationTestKit.Station());
        PopulationPlan second = PopulationRules.BuildPlan(PopulationTestKit.Station());
        Assert.Equal(PopulationTestKit.PlanFingerprint(first), PopulationTestKit.PlanFingerprint(second));
        for (int slot = 0; slot < first.SlotCount; slot += 5)
        {
            NpcPopulationMember a = PopulationMemberGenerator.Generate(first, slot);
            NpcPopulationMember b = PopulationMemberGenerator.Generate(second, slot);
            Assert.Equal(PopulationTestKit.MemberFingerprint(a), PopulationTestKit.MemberFingerprint(b));
        }
    }

    [Fact]
    public void DifferentWorldOrSiteSeed_ChangesPlan()
    {
        PopulationPlan a = PopulationRules.BuildPlan(PopulationTestKit.Station(worldSeed: 1UL));
        PopulationPlan b = PopulationRules.BuildPlan(PopulationTestKit.Station(worldSeed: 2UL));
        PopulationPlan c = PopulationRules.BuildPlan(PopulationTestKit.Station(siteSeed: 987654321UL));
        Assert.NotEqual(PopulationTestKit.PlanFingerprint(a), PopulationTestKit.PlanFingerprint(b));
        Assert.NotEqual(PopulationTestKit.PlanFingerprint(a), PopulationTestKit.PlanFingerprint(c));
    }

    [Fact]
    public void SiteSeed_IsDerivedDeterministicallyOrTakenExplicitly()
    {
        PopulationSiteRequest request = PopulationTestKit.Station(siteSeed: 0UL);
        ulong derived = PopulationRules.ComputeSiteSeed(request);
        Assert.NotEqual(0UL, derived);
        Assert.Equal(derived, PopulationRules.ComputeSiteSeed(request));
        Assert.Equal(derived, PopulationRules.BuildPlan(request).Seed);

        PopulationPlan explicitPlan = PopulationRules.BuildPlan(PopulationTestKit.Station(siteSeed: 555UL));
        Assert.Equal(555UL, explicitPlan.Seed);
        Assert.NotEqual(PopulationTestKit.PlanFingerprint(PopulationRules.BuildPlan(request)), PopulationTestKit.PlanFingerprint(explicitPlan));
    }

    [Fact]
    public void LargeStation_IsLargeMultiRace_WithDocksLanguagesAndValidShares()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station());
        Assert.Equal(PopulationSizeClass.Large, plan.SizeClass);
        Assert.True(plan.SlotCount >= 48);
        Assert.True(plan.Races.Count >= 3);
        Assert.True(plan.Districts.Count >= 3);
        Assert.Equal(PopulationPresence.Local, plan.Races[0].Presence);
        Assert.Contains(plan.Districts, d => d.Kind == PopulationDistrictKind.Docking);
        Assert.Contains(plan.Districts, d => d.Kind == PopulationDistrictKind.Transit);
        Assert.Contains(plan.Districts, d => d.Kind == PopulationDistrictKind.Market);

        int shareSum = 0;
        for (int i = 0; i < plan.Races.Count; i++)
        {
            PopulationRaceShare race = plan.Races[i];
            shareSum += race.SharePermille;
            Assert.True(race.SharePermille >= 24);
            Assert.False(string.IsNullOrWhiteSpace(race.RaceName));
            Assert.False(string.IsNullOrWhiteSpace(race.Label));
            Assert.False(string.IsNullOrWhiteSpace(race.LanguageName));
            Assert.StartsWith("xeno-", race.LanguageTag, StringComparison.Ordinal);
            Assert.NotEmpty(race.PersonNames);
            Assert.Equal(AlienLanguage.SeedFor(PopulationTestKit.DefaultWorld, race.Archetype, race.RaceIndex), race.LanguageSeed);
            if (i > 0)
            {
                Assert.True(plan.Races[i - 1].SharePermille >= race.SharePermille);
                Assert.False(race.IsDominant);
            }
        }

        Assert.Equal(1000, shareSum);
        Assert.True(plan.Races[0].IsDominant);
    }

    [Fact]
    public void Capital_IsLargeWithAtLeastFourRacesAndEnclaves()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Capital());
        Assert.Equal(PopulationSizeClass.Large, plan.SizeClass);
        Assert.True(plan.Races.Count >= 4);
        Assert.True(plan.Districts.Count >= 5);
        Assert.NotEmpty(plan.Enclaves);
        Assert.Contains(PopulationNotableKind.Ambassador, plan.NotableKinds);
        Assert.Contains(PopulationNotableKind.HighPriest, plan.NotableKinds);
        Assert.Contains(plan.Districts, d => d.Kind == PopulationDistrictKind.Temple);
    }

    [Fact]
    public void LargeCity_HasMultipleRacesAndMultipleFloors()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.City());
        Assert.Equal(PopulationSizeClass.Large, plan.SizeClass);
        Assert.True(plan.Races.Count >= 3);
        Assert.True(plan.FloorCount >= 2);
        Assert.Contains(plan.Districts, d => d.Kind == PopulationDistrictKind.Residential);
        Assert.Contains(plan.Districts, d => d.Kind == PopulationDistrictKind.Market);
    }

    [Fact]
    public void SmallClosedSettlement_HasLocalSingleRaceComposition()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Settlement(isClosed: true));
        Assert.Equal(PopulationSizeClass.Small, plan.SizeClass);
        Assert.Single(plan.Races);
        Assert.Equal(1000, plan.Races[0].SharePermille);
        Assert.Equal(PopulationPresence.Local, plan.Races[0].Presence);
        Assert.Equal(24, plan.SlotCount);
        Assert.True(plan.Districts.Count >= 3 && plan.Districts.Count <= 4);
    }

    [Fact]
    public void SmallSettlement_LowMigrationAndTrade_StaysLocal()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Settlement(isClosed: false));
        Assert.Single(plan.Races);
        Assert.Equal(PopulationPresence.Local, plan.Races[0].Presence);
        Assert.Equal(PopulationSiteKind.Settlement, plan.SiteKind);
    }

    [Fact]
    public void SharesAndDistrictSlots_AreConsistentAcrossSiteKinds()
    {
        PopulationSiteRequest[] requests =
        {
            PopulationTestKit.Station(),
            PopulationTestKit.City(),
            PopulationTestKit.Capital(),
            PopulationTestKit.Settlement(),
            PopulationTestKit.Outpost(),
            PopulationTestKit.Caravan(),
        };
        foreach (PopulationSiteRequest request in requests)
        {
            PopulationPlan plan = PopulationRules.BuildPlan(request);
            Assert.Equal(1000, SumRaces(plan));
            Assert.Equal(1000, SumFactions(plan));
            Assert.Equal(1000, SumCultures(plan));
            Assert.Equal(1000, SumDistricts(plan));
            Assert.True(plan.Districts.Count >= 3);
            int cursor = 0;
            var kinds = new HashSet<PopulationDistrictKind>();
            foreach (PopulationDistrict district in plan.Districts)
            {
                Assert.True(kinds.Add(district.Kind));
                Assert.Equal(cursor, district.SlotStart);
                Assert.True(district.SlotCount >= 1);
                Assert.InRange(district.Floor, 0, plan.FloorCount - 1);
                cursor += district.SlotCount;
            }

            Assert.Equal(plan.SlotCount, cursor);
            Assert.True(plan.NotableKinds.Count > 0);
        }
    }

    [Fact]
    public void SizeAndFloorCount_ScaleWithSiteKind()
    {
        PopulationPlan small = PopulationRules.BuildPlan(PopulationTestKit.Settlement());
        PopulationPlan station = PopulationRules.BuildPlan(PopulationTestKit.Station());
        PopulationPlan capital = PopulationRules.BuildPlan(PopulationTestKit.Capital());
        Assert.Equal(24, small.SlotCount);
        Assert.Equal(1, small.FloorCount);
        Assert.Equal(96, station.SlotCount);
        Assert.True(station.FloorCount >= 3);
        Assert.Equal(96, capital.SlotCount);
        Assert.True(capital.FloorCount >= 3);
    }

    [Fact]
    public void BiomeOceanic_FavorsAmphibious()
    {
        int oceanic = 0;
        int rocky = 0;
        for (ulong seed = 1; seed <= 24; seed++)
        {
            PopulationPlan o = PopulationRules.BuildPlan(PopulationTestKit.Station(worldSeed: seed, biome: PlanetType.Oceanic));
            PopulationPlan r = PopulationRules.BuildPlan(PopulationTestKit.Station(worldSeed: seed, biome: PlanetType.Rocky));
            if (o.FindRace(RaceArchetype.Amphibious) is not null)
            {
                oceanic++;
            }

            if (r.FindRace(RaceArchetype.Amphibious) is not null)
            {
                rocky++;
            }
        }

        Assert.True(oceanic > rocky + 4, $"Oceanic={oceanic}, Rocky={rocky}");
    }

    [Fact]
    public void BiomeDesert_FavorsReptilian_AndToxic_FavorsFungoidOrInsectoid()
    {
        int desertReptileShare = 0;
        int rockyReptileShare = 0;
        int toxicFungoidInsectShare = 0;
        int rockyFungoidInsectShare = 0;
        for (ulong seed = 1; seed <= 20; seed++)
        {
            ulong siteSeed = 1000UL + seed;
            PopulationPlan desert = PopulationRules.BuildPlan(PopulationTestKit.Station(worldSeed: seed, siteId: "station:biome", biome: PlanetType.Desert, siteSeed: siteSeed));
            PopulationPlan rocky = PopulationRules.BuildPlan(PopulationTestKit.Station(worldSeed: seed, siteId: "station:biome", biome: PlanetType.Rocky, siteSeed: siteSeed));
            PopulationPlan toxic = PopulationRules.BuildPlan(PopulationTestKit.Station(worldSeed: seed, siteId: "station:biome", biome: PlanetType.Toxic, siteSeed: siteSeed));
            desertReptileShare += RaceShare(desert, RaceArchetype.Reptilian);
            rockyReptileShare += RaceShare(rocky, RaceArchetype.Reptilian);
            toxicFungoidInsectShare += RaceShare(toxic, RaceArchetype.Fungoid) + RaceShare(toxic, RaceArchetype.Insectoid);
            rockyFungoidInsectShare += RaceShare(rocky, RaceArchetype.Fungoid) + RaceShare(rocky, RaceArchetype.Insectoid);
        }

        Assert.True(desertReptileShare > rockyReptileShare, $"Desert={desertReptileShare}, Rocky={rockyReptileShare}");
        Assert.True(toxicFungoidInsectShare > rockyFungoidInsectShare, $"Toxic={toxicFungoidInsectShare}, Rocky={rockyFungoidInsectShare}");
    }

    private static int RaceShare(PopulationPlan plan, RaceArchetype archetype)
        => plan.FindRace(archetype)?.SharePermille ?? 0;

    [Fact]
    public void FactionCult_FavorsEnergyOrFungoid_AndRustRaiders_HasOutlawVisitors()
    {
        int cultXeno = 0;
        int empireXeno = 0;
        for (ulong seed = 1; seed <= 20; seed++)
        {
            PopulationPlan cult = PopulationRules.BuildPlan(PopulationTestKit.Station(
                worldSeed: seed,
                faction: FactionId.GreatArchitectCult,
                stationType: PopulationStationType.Religious));
            PopulationPlan empire = PopulationRules.BuildPlan(PopulationTestKit.Station(
                worldSeed: seed,
                faction: FactionId.EmpireOfDawn,
                stationType: PopulationStationType.Military));
            if (cult.FindRace(RaceArchetype.EnergyBeing) is not null || cult.FindRace(RaceArchetype.Fungoid) is not null)
            {
                cultXeno++;
            }

            if (empire.FindRace(RaceArchetype.EnergyBeing) is not null || empire.FindRace(RaceArchetype.Fungoid) is not null)
            {
                empireXeno++;
            }
        }

        Assert.True(cultXeno > empireXeno, $"Cult={cultXeno}, Empire={empireXeno}");

        PopulationPlan raiders = PopulationRules.BuildPlan(PopulationTestKit.Station(
            faction: FactionId.RustRaiders,
            stationType: PopulationStationType.Frontier));
        IReadOnlyList<PopulationVisitorGroup> hostile = raiders.VisitorGroupsOf(PopulationPresence.Hostile);
        Assert.NotEmpty(hostile);
        foreach (PopulationVisitorGroup group in hostile)
        {
            Assert.True(group.Count > 0);
            Assert.Contains("рас", group.Reason, StringComparison.Ordinal);
            Assert.DoesNotContain("ненавист", group.Reason, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void CultureAndReligion_AreReflectedInPlanAndNotes()
    {
        PopulationSiteRequest request = PopulationTestKit.Station(
            cultureId: 4,
            religionId: 1,
            faction: FactionId.GreatArchitectCult,
            stationType: PopulationStationType.Religious);
        PopulationPlan plan = PopulationRules.BuildPlan(request);
        Assert.Equal(4, plan.Cultures[0].CultureId);
        Assert.Equal(PopulationCatalog.CultureName(4), plan.Cultures[0].Name);
        Assert.True(plan.Cultures[0].IsDominant);
        Assert.Equal(FactionId.GreatArchitectCult, plan.Factions[0].Faction);
        Assert.True(plan.Factions[0].IsRuling);
        Assert.True(plan.Factions[0].SharePermille >= plan.Factions[plan.Factions.Count - 1].SharePermille);
        foreach (PopulationCultureShare culture in plan.Cultures)
        {
            Assert.False(string.IsNullOrWhiteSpace(culture.Name));
            Assert.False(string.IsNullOrWhiteSpace(culture.Note));
        }

        foreach (PopulationFactionShare faction in plan.Factions)
        {
            Assert.False(string.IsNullOrWhiteSpace(faction.Name));
            Assert.False(string.IsNullOrWhiteSpace(faction.Note));
        }
    }

    [Fact]
    public void Enclaves_HaveUniqueKeysValidDistrictsAndSafeDescriptions()
    {
        PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station(migration: 75, trade: 80));
        Assert.True(plan.Enclaves.Count >= 2);
        var keys = new HashSet<string>(StringComparer.Ordinal);
        bool hasTemple = false;
        bool hasMarket = false;
        foreach (PopulationEnclave enclave in plan.Enclaves)
        {
            Assert.True(keys.Add(enclave.Key));
            Assert.NotNull(plan.FindDistrict(enclave.DistrictId));
            Assert.False(string.IsNullOrWhiteSpace(enclave.Name));
            Assert.False(string.IsNullOrWhiteSpace(enclave.Description));
            Assert.InRange(enclave.Influence, 0, 100);
            hasTemple |= enclave.Kind == PopulationEnclaveKind.Temple;
            hasMarket |= enclave.Kind == PopulationEnclaveKind.Market;
        }

        Assert.True(hasTemple);
        Assert.True(hasMarket);
        Assert.NotNull(plan.FindEnclave(plan.Enclaves[0].Key));
        Assert.Null(plan.FindEnclave("missing"));
    }

    [Fact]
    public void Visitors_IncludePilgrimsTradersAndRareAcrossSites()
    {
        PopulationPlan religious = PopulationRules.BuildPlan(PopulationTestKit.Station(stationType: PopulationStationType.Religious));
        PopulationPlan trade = PopulationRules.BuildPlan(PopulationTestKit.Station(stationType: PopulationStationType.TradeHub));
        Assert.NotEmpty(religious.VisitorGroupsOf(PopulationPresence.Pilgrim));
        Assert.NotEmpty(trade.VisitorGroupsOf(PopulationPresence.Trader));

        bool rareSeen = false;
        for (ulong seed = 1; seed <= 30 && !rareSeen; seed++)
        {
            PopulationPlan plan = PopulationRules.BuildPlan(PopulationTestKit.Station(worldSeed: seed, siteId: "station:" + seed));
            rareSeen = plan.VisitorGroupsOf(PopulationPresence.Rare).Count > 0;
        }

        Assert.True(rareSeen);
        Assert.Contains(PopulationPresence.Pilgrim, PresenceSet(religious));
        Assert.Contains(PopulationPresence.Trader, PresenceSet(trade));
    }

    [Fact]
    public void TensionsAndTexts_AvoidStereotypesAndUseSafeCategories()
    {
        PopulationSiteRequest[] requests =
        {
            PopulationTestKit.Station(),
            PopulationTestKit.City(),
            PopulationTestKit.Capital(),
            PopulationTestKit.Settlement(),
            PopulationTestKit.Outpost(),
        };
        var categories = new HashSet<string>(StringComparer.Ordinal) { "Cultural", "Political", "Religious", "Economic" };
        foreach (PopulationSiteRequest request in requests)
        {
            PopulationPlan plan = PopulationRules.BuildPlan(request);
            Assert.InRange(plan.Tensions.Count, 1, 3);
            foreach (PopulationTension tension in plan.Tensions)
            {
                Assert.Contains(tension.SafeCategory, categories);
                Assert.InRange(tension.Severity, 0, 100);
                Assert.False(string.IsNullOrWhiteSpace(tension.Text));
                AssertSafe(tension.Text);
            }

            foreach (PopulationRaceShare race in plan.Races)
            {
                AssertSafe(race.CultureNote);
                AssertSafe(race.Note);
            }

            foreach (PopulationEnclave enclave in plan.Enclaves)
            {
                AssertSafe(enclave.Description);
                AssertSafe(enclave.Name);
            }

            foreach (PopulationVisitorGroup group in plan.VisitorGroups)
            {
                AssertSafe(group.Description);
                AssertSafe(group.Reason);
            }

            foreach (PopulationFactionShare faction in plan.Factions)
            {
                AssertSafe(faction.Note);
            }
        }
    }

    [Fact]
    public void RequestNormalization_ClampsRangesAndRepairsInvalidEnums()
    {
        var raw = new PopulationSiteRequest
        {
            WorldSeed = 1UL,
            SiteId = "  id-with-spaces  ",
            SiteName = "  name  ",
            SiteKind = (PopulationSiteKind)999,
            StationType = (PopulationStationType)999,
            FactionId = (FactionId)999,
            CultureId = -10,
            ReligionId = 99999,
            TechLevel = 99,
            Biome = (PlanetType)999,
            Atmosphere = (PopulationAtmosphere)999,
            Wealth = 500,
            Trade = -20,
            Migration = 900,
            PrimaryDistrictId = 9999,
        };
        PopulationSiteRequest normalized = PopulationRules.NormalizeRequest(raw);
        Assert.Equal("id-with-spaces", normalized.SiteId);
        Assert.Equal("name", normalized.SiteName);
        Assert.Equal(PopulationSiteKind.Station, normalized.SiteKind);
        Assert.Equal(PopulationStationType.None, normalized.StationType);
        Assert.Equal(FactionId.FreeTradersGuild, normalized.FactionId);
        Assert.Equal(0, normalized.CultureId);
        Assert.Equal(4095, normalized.ReligionId);
        Assert.Equal(10, normalized.TechLevel);
        Assert.Equal(PlanetType.Rocky, normalized.Biome);
        Assert.Equal(PopulationAtmosphere.Breathable, normalized.Atmosphere);
        Assert.Equal(100, normalized.Wealth);
        Assert.Equal(0, normalized.Trade);
        Assert.Equal(100, normalized.Migration);
        Assert.Equal(256, normalized.PrimaryDistrictId);
        PopulationPlan plan = PopulationRules.BuildPlan(raw);
        Assert.Equal(PopulationSiteKind.Station, plan.SiteKind);
        Assert.InRange(plan.TechLevel, 0, 10);
    }

    [Fact]
    public void SiteKeyAndName_FallBackAndSiteIdParticipatesInSeed()
    {
        var anon = new PopulationSiteRequest
        {
            WorldSeed = PopulationTestKit.DefaultWorld,
            SiteId = string.Empty,
            SiteName = string.Empty,
            SiteKind = PopulationSiteKind.Station,
            StationType = PopulationStationType.TradeHub,
            FactionId = FactionId.FreeTradersGuild,
            CultureId = 1,
            ReligionId = 1,
            TechLevel = 8,
            Biome = PlanetType.Rocky,
            Atmosphere = PopulationAtmosphere.Breathable,
            Wealth = 75,
            Trade = 75,
            Migration = 60,
        };
        PopulationPlan planA = PopulationRules.BuildPlan(anon);
        PopulationPlan planB = PopulationRules.BuildPlan(anon);
        Assert.StartsWith("site-station-", planA.SiteKey, StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(planA.SiteName));
        Assert.Equal(PopulationTestKit.PlanFingerprint(planA), PopulationTestKit.PlanFingerprint(planB));
        PopulationPlan named = PopulationRules.BuildPlan(PopulationTestKit.Station(siteId: "station:other"));
        Assert.Equal("station:other", named.SiteKey);
        Assert.NotEqual(planA.Seed, named.Seed);
    }

    [Fact]
    public void Catalog_CoversAllRacesRolesDistrictsWithNonEmptyPalettes()
    {
        Assert.Equal(8, PopulationCatalog.RaceProfiles.Count);
        Assert.Equal(14, PopulationCatalog.RoleProfiles.Count);
        Assert.Equal(9, PopulationCatalog.DistrictTemplates.Count);
        Assert.Equal(8, PopulationCatalog.AllRaces.Count);
        foreach (RaceArchetype archetype in PopulationCatalog.AllRaces)
        {
            PopulationRaceProfile profile = PopulationCatalog.Race(archetype);
            Assert.Equal(archetype, profile.Archetype);
            Assert.False(string.IsNullOrWhiteSpace(profile.Label));
            Assert.False(string.IsNullOrWhiteSpace(profile.CultureNote));
            Assert.NotEmpty(profile.SkinPalette);
            Assert.NotEmpty(profile.EyePalette);
            Assert.NotEmpty(profile.OutfitPalette);
            Assert.Contains(profile.SkinPalette, color => color != 0u);
            Assert.InRange(profile.MinHeightCm, 100, 230);
            Assert.True(profile.MaxHeightCm >= profile.MinHeightCm);
        }

        foreach (NpcArchetype role in Enum.GetValues<NpcArchetype>())
        {
            PopulationRoleProfile profile = PopulationCatalog.Role(role);
            Assert.Equal(role, profile.Archetype);
            Assert.False(string.IsNullOrWhiteSpace(profile.Profession));
            Assert.False(string.IsNullOrWhiteSpace(profile.Category));
            Assert.NotEmpty(profile.Outfits);
            Assert.InRange(profile.ShiftStartHour, 0, 23);
            Assert.InRange(profile.ShiftEndHour, 0, 24);
        }

        foreach (int kind in Enum.GetValues<PopulationDistrictKind>())
        {
            PopulationDistrictTemplate template = PopulationCatalog.DistrictTemplate((PopulationDistrictKind)kind);
            Assert.Equal((PopulationDistrictKind)kind, template.Kind);
            Assert.False(string.IsNullOrWhiteSpace(template.Name));
            Assert.False(string.IsNullOrWhiteSpace(template.Description));
            Assert.True(template.BaseShare > 0);
        }

        Assert.False(string.IsNullOrWhiteSpace(PopulationCatalog.CultureName(4)));
        Assert.False(string.IsNullOrWhiteSpace(PopulationCatalog.ReligionName(1)));
        Assert.NotEmpty(PopulationCatalog.Accessories);
        Assert.Throws<ArgumentOutOfRangeException>(() => PopulationCatalog.Race((RaceArchetype)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => PopulationCatalog.Role((NpcArchetype)99));
    }

    [Fact]
    public void PickWeighted_HandlesZeroAndIsDeterministic()
    {
        Assert.Equal(0, PopulationRules.PickWeighted(new[] { 0, 0, 0 }, 123UL));
        Assert.Equal(2, PopulationRules.PickWeighted(new[] { 0, 0, 5 }, 123UL));
        Assert.Equal(1, PopulationRules.PickWeighted(new[] { 1, 3, 1 }, 1UL));
        int first = PopulationRules.PickWeighted(new[] { 10, 20, 30, 40 }, 999UL);
        int second = PopulationRules.PickWeighted(new[] { 10, 20, 30, 40 }, 999UL);
        Assert.Equal(first, second);
        Assert.InRange(first, 0, 3);
    }

    private static int SumRaces(PopulationPlan plan)
    {
        int sum = 0;
        foreach (PopulationRaceShare race in plan.Races)
        {
            sum += race.SharePermille;
        }

        return sum;
    }

    private static int SumFactions(PopulationPlan plan)
    {
        int sum = 0;
        foreach (PopulationFactionShare faction in plan.Factions)
        {
            sum += faction.SharePermille;
        }

        return sum;
    }

    private static int SumCultures(PopulationPlan plan)
    {
        int sum = 0;
        foreach (PopulationCultureShare culture in plan.Cultures)
        {
            sum += culture.SharePermille;
        }

        return sum;
    }

    private static int SumDistricts(PopulationPlan plan)
    {
        int sum = 0;
        foreach (PopulationDistrict district in plan.Districts)
        {
            sum += district.SharePermille;
        }

        return sum;
    }

    private static HashSet<PopulationPresence> PresenceSet(PopulationPlan plan)
    {
        var set = new HashSet<PopulationPresence>();
        foreach (PopulationVisitorGroup group in plan.VisitorGroups)
        {
            set.Add(group.Presence);
        }

        return set;
    }

    private static void AssertSafe(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        foreach (string banned in PopulationTestKit.BannedStereotypeFragments)
        {
            Assert.DoesNotContain(banned, text, StringComparison.OrdinalIgnoreCase);
        }
    }
}
