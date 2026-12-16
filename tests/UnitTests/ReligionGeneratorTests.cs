using System;
using System.Collections.Generic;
using DarkSpace.Core.Factions;
using DarkSpace.Core.Religion;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты детерминированной генерации религий от сида мира, расы, фракции и города.</summary>
public sealed class ReligionGeneratorTests
{
    private static ReligionGenerationRequest Request(
        ulong worldSeed = ReligionTestKit.WorldSeed,
        ulong religionSeed = 777UL,
        ulong citySeed = 55UL,
        int raceIndex = 3,
        FactionId faction = FactionId.GreatArchitectCult,
        ReligionArchetype? archetype = ReligionArchetype.Monotheism,
        int? deityCount = null,
        string raceName = "Аркани")
        => new()
        {
            WorldSeed = worldSeed,
            ReligionSeed = religionSeed,
            CitySeed = citySeed,
            RaceIndex = raceIndex,
            Faction = faction,
            Archetype = archetype,
            DeityCount = deityCount,
            RaceName = raceName,
        };

    [Fact]
    public void Generate_IsDeterministicFromSameRequest()
    {
        ReligionDef first = ReligionGenerator.Generate(Request());
        ReligionDef second = ReligionGenerator.Generate(Request());
        Assert.Equal(ReligionCodec.ToJson(first), ReligionCodec.ToJson(second));
        Assert.True(first.Id != 0UL);
        Assert.Equal(777UL, first.Seed);
        Assert.Equal("Аркани", first.RaceName);
        Assert.Equal(3, first.RaceIndex);
        Assert.Equal(ReligionTestKit.WorldSeed, first.WorldSeed);
        Assert.Equal(55UL, first.CitySeed);
    }

    [Fact]
    public void Generate_ChangesWithWorldRaceFactionCityAndSeed()
    {
        string baseline = ReligionCodec.ToJson(ReligionGenerator.Generate(Request()));
        string otherWorld = ReligionCodec.ToJson(ReligionGenerator.Generate(Request(worldSeed: 999UL)));
        string otherSeed = ReligionCodec.ToJson(ReligionGenerator.Generate(Request(religionSeed: 778UL)));
        string otherCity = ReligionCodec.ToJson(ReligionGenerator.Generate(Request(citySeed: 56UL)));
        string otherRace = ReligionCodec.ToJson(ReligionGenerator.Generate(Request(raceIndex: 4, raceName: "Иные")));
        string otherFaction = ReligionCodec.ToJson(ReligionGenerator.Generate(Request(faction: FactionId.VoidSyndicate)));

        Assert.NotEqual(baseline, otherWorld);
        Assert.NotEqual(baseline, otherSeed);
        Assert.NotEqual(baseline, otherCity);
        Assert.NotEqual(baseline, otherRace);
        Assert.NotEqual(baseline, otherFaction);
        Assert.True(ReligionGenerator.Generate(Request()).Id != ReligionGenerator.Generate(Request(worldSeed: 999UL)).Id);
    }

    [Fact]
    public void Generate_EmptyRaceName_IsProceduralAndRaceSensitive()
    {
        ReligionDef first = ReligionGenerator.Generate(Request(raceIndex: 0, raceName: string.Empty));
        ReligionDef second = ReligionGenerator.Generate(Request(raceIndex: 1, raceName: string.Empty));
        Assert.False(string.IsNullOrWhiteSpace(first.RaceName));
        Assert.False(string.IsNullOrWhiteSpace(second.RaceName));
        Assert.NotEqual(first.RaceName, second.RaceName);
        Assert.NotEqual(ReligionCodec.ToJson(first), ReligionCodec.ToJson(second));
    }

    [Fact]
    public void Generate_NegativeRaceIndex_ClampsToZero()
    {
        ReligionDef religion = ReligionGenerator.Generate(Request(raceIndex: -9, raceName: string.Empty));
        Assert.Equal(0, religion.RaceIndex);
        Assert.False(string.IsNullOrWhiteSpace(religion.RaceName));
    }

    [Fact]
    public void Generate_ZeroReligionSeed_DerivesFromWorldSeed()
    {
        ReligionDef first = ReligionGenerator.Generate(Request(religionSeed: 0UL));
        ReligionDef second = ReligionGenerator.Generate(Request(religionSeed: 0UL));
        ReligionDef otherWorld = ReligionGenerator.Generate(Request(religionSeed: 0UL, worldSeed: 4242UL));
        Assert.True(first.Id != 0UL);
        Assert.Equal(ReligionCodec.ToJson(first), ReligionCodec.ToJson(second));
        Assert.NotEqual(first.Id, otherWorld.Id);
    }

    [Fact]
    public void Generate_HonorsEveryArchetypeOverride()
    {
        foreach (ReligionArchetype archetype in Enum.GetValues<ReligionArchetype>())
        {
            ReligionDef religion = ReligionTestKit.SampleReligion(archetype, religionSeed: 1000UL + (ulong)(int)archetype);
            Assert.Equal(archetype, religion.Archetype);
            Assert.False(string.IsNullOrWhiteSpace(religion.Name));
            Assert.False(string.IsNullOrWhiteSpace(religion.Epithet));
            Assert.False(string.IsNullOrWhiteSpace(religion.Description));
            Assert.False(string.IsNullOrWhiteSpace(religion.FoundingMyth));
            ReligionArchetypeDefinition definition = ReligionCatalog.GetArchetype(archetype);
            Assert.Contains(definition.Title, religion.Description, StringComparison.Ordinal);
            Assert.Equal(definition.OrganizationKinds.Count, religion.PreferredOrganizations.Count);
            for (int i = 0; i < definition.OrganizationKinds.Count; i++)
            {
                Assert.Equal(definition.OrganizationKinds[i], religion.PreferredOrganizations[i]);
            }
        }
    }

    [Fact]
    public void Generate_Monotheism_HasSingleDeity_AndAtheismHasNone()
    {
        for (int seed = 1; seed <= 8; seed++)
        {
            ReligionDef monotheism = ReligionTestKit.SampleReligion(ReligionArchetype.Monotheism, religionSeed: (ulong)seed);
            Assert.Single(monotheism.Deities);
            Assert.Equal(DeityKind.God, monotheism.Deities[0].Kind);
            Assert.Empty(monotheism.Deities[0].Relations);

            ReligionDef atheism = ReligionTestKit.SampleReligion(ReligionArchetype.ScientificAtheism, religionSeed: (ulong)seed);
            Assert.Empty(atheism.Deities);
        }
    }

    [Fact]
    public void Generate_Polytheism_HasDeitiesInRange_WithUniqueNamesAndValidRelations()
    {
        for (ulong seed = 1; seed <= 12; seed++)
        {
            ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.Polytheism, religionSeed: seed);
            Assert.InRange(religion.Deities.Count, 3, 7);
            var names = new HashSet<string>(StringComparer.Ordinal);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < religion.Deities.Count; i++)
            {
                DeityDef deity = religion.Deities[i];
                Assert.True(names.Add(deity.Name), $"Повтор имени божества: {deity.Name}");
                Assert.True(ids.Add(deity.Id));
                Assert.False(string.IsNullOrWhiteSpace(deity.Epithet));
                Assert.InRange(deity.Domains.Count, 1, 3);
                Assert.InRange(deity.Sanctity, 200, 900);
                Assert.Equal(religion.Deities.Count - 1, deity.Relations.Count);
                foreach (DeityRelation relation in deity.Relations)
                {
                    Assert.InRange(relation.OtherIndex, 0, religion.Deities.Count - 1);
                    Assert.NotEqual(i, relation.OtherIndex);
                    Assert.False(string.IsNullOrWhiteSpace(relation.Reason));
                    Assert.True(Enum.IsDefined(relation.Kind));
                }
            }
        }
    }

    [Fact]
    public void Generate_ExplicitDeityCount_IsClampedAndHonored()
    {
        ReligionDef two = ReligionGenerator.Generate(Request(archetype: ReligionArchetype.ScientificAtheism, deityCount: 2));
        Assert.Equal(2, two.Deities.Count);
        Assert.All(two.Deities, deity => Assert.Equal(DeityKind.Concept, deity.Kind));

        ReligionDef none = ReligionGenerator.Generate(Request(archetype: ReligionArchetype.Polytheism, deityCount: -5));
        Assert.Empty(none.Deities);

        ReligionDef capped = ReligionGenerator.Generate(Request(archetype: ReligionArchetype.Polytheism, deityCount: 500));
        Assert.Equal(ReligionLimits.MaxDeities, capped.Deities.Count);
    }

    [Fact]
    public void Generate_Rituals_AreUniqueInRange_AndIncludePrayer()
    {
        for (ulong seed = 1; seed <= 12; seed++)
        {
            ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.ArchitectCult, religionSeed: seed);
            Assert.InRange(religion.Rituals.Count, 6, 9);
            Assert.NotNull(religion.FindRitual(RitualKind.Prayer));
            var kinds = new HashSet<RitualKind>();
            foreach (RitualDef ritual in religion.Rituals)
            {
                Assert.True(kinds.Add(ritual.Kind));
                Assert.False(string.IsNullOrWhiteSpace(ritual.Name));
                Assert.NotEmpty(ritual.Effects);
                Assert.InRange(ritual.MinPiety, 0, 1000);
                Assert.InRange(ritual.MinCredits, 0, 1_000_000);
                Assert.InRange(ritual.MinSanctity, 0, 1000);
                Assert.InRange(ritual.CooldownDays, 0, 360);
                Assert.True(ritual.MinParticipants >= 1);
            }
        }
    }

    [Fact]
    public void Generate_Holidays_HaveUniqueDaysInRange_AndAllowedKinds()
    {
        for (ulong seed = 1; seed <= 12; seed++)
        {
            ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.PilgrimWay, religionSeed: seed);
            ReligionArchetypeDefinition definition = ReligionCatalog.GetArchetype(religion.Archetype);
            Assert.InRange(religion.Holidays.Count, 2, ReligionLimits.MaxHolidays);
            var days = new HashSet<int>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            int previous = -1;
            foreach (HolidayDef holiday in religion.Holidays)
            {
                Assert.InRange(holiday.DayOfYear, 0, ReligionLimits.DaysPerYear - 1);
                Assert.True(days.Add(holiday.DayOfYear));
                Assert.True(ids.Add(holiday.Id));
                Assert.True(previous <= holiday.DayOfYear, "Праздники должны быть отсортированы по дню года.");
                previous = holiday.DayOfYear;
                Assert.InRange(holiday.DurationDays, 1, 5);
                Assert.False(string.IsNullOrWhiteSpace(holiday.Name));
                Assert.Contains(holiday.Kind, definition.HolidayKinds);
            }
        }
    }

    [Fact]
    public void Generate_DogmasValuesTaboos_RespectLimitsAndUniqueness()
    {
        for (ulong seed = 1; seed <= 12; seed++)
        {
            ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.Monotheism, religionSeed: seed);
            Assert.InRange(religion.Dogmas.Count, 2, ReligionLimits.MaxDogmas);
            var dogmaIds = new HashSet<string>(StringComparer.Ordinal);
            var dogmaTexts = new HashSet<string>(StringComparer.Ordinal);
            foreach (DogmaDef dogma in religion.Dogmas)
            {
                Assert.True(dogmaIds.Add(dogma.Id));
                Assert.True(dogmaTexts.Add(dogma.Text));
                Assert.False(string.IsNullOrWhiteSpace(dogma.Title));
                Assert.InRange(dogma.Severity, 0, 1000);
            }

            Assert.InRange(religion.Values.Count, 2, ReligionLimits.MaxValues);
            Assert.InRange(religion.Taboos.Count, 2, ReligionLimits.MaxTaboos);
            ReligionTestKit.AssertUnique(religion.Values, "Values");
            ReligionTestKit.AssertUnique(religion.Taboos, "Taboos");
        }
    }

    [Fact]
    public void Generate_Symbol_HasValidColorsGlyphAndMotif()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.VoidCult, religionSeed: 31UL);
        SacredSymbolDef symbol = religion.Symbol;
        Assert.Matches("^#[0-9A-F]{6}$", symbol.PrimaryColor);
        Assert.Matches("^#[0-9A-F]{6}$", symbol.SecondaryColor);
        Assert.NotEqual(symbol.PrimaryColor, symbol.SecondaryColor);
        Assert.False(string.IsNullOrWhiteSpace(symbol.Glyph));
        Assert.False(string.IsNullOrWhiteSpace(symbol.Motif));
        Assert.False(string.IsNullOrWhiteSpace(symbol.Meaning));
        ReligionArchetypeDefinition definition = ReligionCatalog.GetArchetype(religion.Archetype);
        Assert.Contains(symbol.Motif, definition.SymbolMotifs);
    }

    [Fact]
    public void Generate_TextsAndAxes_ArePopulated()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion(ReligionArchetype.ArchitectCult, religionSeed: 404UL);
        Assert.InRange(religion.Purity, 0, 1000);
        Assert.InRange(religion.Militancy, 0, 1000);
        Assert.InRange(religion.Mysticism, 0, 1000);
        Assert.InRange(religion.Missionary, 0, 1000);
        Assert.InRange(religion.TithePermille, 0, 300);
        Assert.DoesNotContain("{deity}", religion.FoundingMyth, StringComparison.Ordinal);
        Assert.DoesNotContain("{religion}", religion.FoundingMyth, StringComparison.Ordinal);
    }

    [Fact]
    public void GenerateBatch_IsDeterministic_AndIdsAreUnique()
    {
        var request = Request(religionSeed: 500UL, archetype: null);
        List<ReligionDef> first = ReligionGenerator.GenerateBatch(request, 10);
        List<ReligionDef> second = ReligionGenerator.GenerateBatch(request, 10);
        Assert.Equal(10, first.Count);
        var ids = new HashSet<ulong>();
        for (int i = 0; i < first.Count; i++)
        {
            Assert.True(ids.Add(first[i].Id));
            Assert.Equal(ReligionCodec.ToJson(first[i]), ReligionCodec.ToJson(second[i]));
        }

        Assert.Single(ReligionGenerator.GenerateBatch(request, 0));
        Assert.Equal(64, ReligionGenerator.GenerateBatch(request, 500).Count);
    }

    [Fact]
    public void AutoArchetype_RespondsToFactionAffinity()
    {
        int architectForCult = 0;
        int voidForSyndicate = 0;
        int machineForKeepers = 0;
        for (ulong seed = 1; seed <= 48; seed++)
        {
            ReligionDef cult = ReligionGenerator.Generate(Request(religionSeed: seed, archetype: null, faction: FactionId.GreatArchitectCult));
            Assert.True(Enum.IsDefined(cult.Archetype));
            if (cult.Archetype == ReligionArchetype.ArchitectCult)
            {
                architectForCult++;
            }

            ReligionDef syndicate = ReligionGenerator.Generate(Request(religionSeed: seed, archetype: null, faction: FactionId.VoidSyndicate));
            if (syndicate.Archetype == ReligionArchetype.VoidCult)
            {
                voidForSyndicate++;
            }

            ReligionDef keepers = ReligionGenerator.Generate(Request(religionSeed: seed, archetype: null, faction: FactionId.OrderOfKeepers));
            if (keepers.Archetype == ReligionArchetype.MachineCult)
            {
                machineForKeepers++;
            }
        }

        Assert.True(architectForCult >= 3, $"ArchitectCult для Прихода: {architectForCult}");
        Assert.True(voidForSyndicate >= 3, $"VoidCult для Синдиката: {voidForSyndicate}");
        Assert.True(machineForKeepers >= 3, $"MachineCult для Ордена: {machineForKeepers}");
    }

    [Fact]
    public void Normalize_FixesBrokenReligion()
    {
        var broken = new ReligionDef
        {
            Archetype = (ReligionArchetype)999,
            Faction = (FactionId)999,
            Purity = 99999,
            Militancy = -50,
            Mysticism = 5000,
            Missionary = -1,
            TithePermille = 900,
            RaceIndex = -7,
            Name = "  ",
            Symbol = new SacredSymbolDef { PrimaryColor = "bad", SecondaryColor = "123" },
            Deities = new List<DeityDef>
            {
                new() { Id = "d0", Name = "", Kind = (DeityKind)77, Domains = new List<DeityDomain> { (DeityDomain)55, DeityDomain.War, DeityDomain.War }, Relations = new List<DeityRelation> { new(0, ReligionRelationKind.Neutral, "self"), new(1, (ReligionRelationKind)77, "x") }, Sanctity = 4000 },
                new() { Id = "d0", Name = "Дубль", Kind = DeityKind.God },
            },
            Dogmas = new List<DogmaDef> { null!, new() { Id = "x", Title = "", Text = "текст", Severity = 5000 } },
            Values = new List<string> { "честь", "честь", "", "  " },
            Taboos = null!,
            Holidays = new List<HolidayDef> { null!, new() { Id = "h", Name = "День", Kind = (HolidayKind)99, DayOfYear = 1000, DurationDays = 50 } },
            Rituals = new List<RitualDef> { null!, new() { Id = "r0", Kind = RitualKind.Prayer, Effects = new List<RitualEffect> { null!, new((RitualEffectKind)55, 5000) } }, new() { Id = "r1", Kind = RitualKind.Prayer } },
            PreferredOrganizations = new List<ReligionOrganizationKind> { (ReligionOrganizationKind)99, ReligionOrganizationKind.Temple, ReligionOrganizationKind.Temple },
        };

        broken.Normalize();

        Assert.Equal(ReligionArchetype.Monotheism, broken.Archetype);
        Assert.Equal(FactionId.FreeTradersGuild, broken.Faction);
        Assert.InRange(broken.Purity, 0, 1000);
        Assert.Equal(0, broken.Militancy);
        Assert.Equal(1000, broken.Mysticism);
        Assert.Equal(0, broken.Missionary);
        Assert.Equal(300, broken.TithePermille);
        Assert.Equal(0, broken.RaceIndex);
        Assert.False(string.IsNullOrWhiteSpace(broken.Name));
        Assert.Equal("#E8C46A", broken.Symbol.PrimaryColor);
        Assert.Equal("#1F1F26", broken.Symbol.SecondaryColor);
        Assert.Single(broken.Deities);
        Assert.Equal("d0", broken.Deities[0].Id);
        Assert.Equal(DeityKind.Spirit, broken.Deities[0].Kind);
        Assert.Equal(1000, broken.Deities[0].Sanctity);
        Assert.Equal(new[] { DeityDomain.War }, broken.Deities[0].Domains);
        Assert.Empty(broken.Deities[0].Relations);
        Assert.Single(broken.Dogmas);
        Assert.Equal(1000, broken.Dogmas[0].Severity);
        Assert.Equal(new[] { "честь" }, broken.Values);
        Assert.Empty(broken.Taboos);
        Assert.Single(broken.Holidays);
        Assert.Equal(HolidayKind.HighHolyDay, broken.Holidays[0].Kind);
        Assert.Equal(359, broken.Holidays[0].DayOfYear);
        Assert.Equal(5, broken.Holidays[0].DurationDays);
        Assert.Single(broken.Rituals);
        Assert.Single(broken.Rituals[0].Effects);
        Assert.Equal(1000, broken.Rituals[0].Effects[0].Amount);
        Assert.Equal(new[] { ReligionOrganizationKind.Temple }, broken.PreferredOrganizations);
        Assert.True(broken.Id != 0UL);
    }

    [Fact]
    public void ReligionText_ReplacesKnownPlaceholders()
    {
        ReligionDef religion = ReligionTestKit.SampleReligion();
        string text = ReligionText.Format("{player} молится {deity} в {org} ({religion})", religion, "Архон", "Собор", "Иван");
        Assert.Equal("Иван молится Архон в Собор (" + religion.Name + ")", text);
        Assert.Equal("пилот молится " + religion.Name, ReligionText.Format("{player} молится {deity}", religion));
        Assert.Equal(string.Empty, ReligionText.Format("   "));
    }

    [Fact]
    public void ReligionSummary_DescribesReligion()
    {
        ReligionDef polytheism = ReligionTestKit.SampleReligion(ReligionArchetype.Polytheism, religionSeed: 7UL);
        string summary = ReligionSummary.Describe(polytheism);
        Assert.Contains(polytheism.Name, summary, StringComparison.Ordinal);
        Assert.Contains("Polytheism", summary, StringComparison.Ordinal);
        Assert.Contains("обрядов:", summary, StringComparison.Ordinal);

        ReligionDef atheism = ReligionTestKit.SampleReligion(ReligionArchetype.ScientificAtheism, religionSeed: 7UL);
        Assert.Contains("без божеств", ReligionSummary.Describe(atheism), StringComparison.Ordinal);
    }
}
