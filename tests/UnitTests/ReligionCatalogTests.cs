using System;
using System.Collections.Generic;
using DarkSpace.Core.Religion;
using Xunit;
using static DarkSpace.Tests.Unit.ReligionTestKit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога религий: полнота, уникальность, инварианты данных.</summary>
public sealed class ReligionCatalogTests
{
    [Fact]
    public void ArchetypeDefinitions_CoverAllEnumValues_InOrder()
    {
        ReligionArchetype[] values = Enum.GetValues<ReligionArchetype>();
        Assert.Equal(12, values.Length);
        Assert.Equal(values.Length, ReligionCatalog.ArchetypeDefinitions.Count);
        for (int i = 0; i < values.Length; i++)
        {
            ReligionArchetypeDefinition definition = ReligionCatalog.ArchetypeDefinitions[i];
            Assert.Equal(values[i], definition.Archetype);
            Assert.False(string.IsNullOrWhiteSpace(definition.Title));
            Assert.False(string.IsNullOrWhiteSpace(definition.Description));
            Assert.True(ReligionCatalog.IsKnownArchetype(values[i]));
        }
    }

    [Fact]
    public void ArchetypeTitles_AreUnique()
    {
        var titles = new HashSet<string>(StringComparer.Ordinal);
        foreach (ReligionArchetypeDefinition definition in ReligionCatalog.ArchetypeDefinitions)
        {
            Assert.True(titles.Add(definition.Title), $"Дубликат названия архетипа: {definition.Title}");
        }
    }

    [Fact]
    public void ArchetypePools_AreNonEmptyAndUnique()
    {
        foreach (ReligionArchetypeDefinition definition in ReligionCatalog.ArchetypeDefinitions)
        {
            Assert.NotEmpty(definition.DeityKinds);
            Assert.NotEmpty(definition.Domains);
            Assert.NotEmpty(definition.Epithets);
            Assert.NotEmpty(definition.Dogmas);
            Assert.NotEmpty(definition.HolidayKinds);
            Assert.NotEmpty(definition.OrganizationKinds);
            Assert.NotEmpty(definition.SymbolMotifs);
            Assert.NotEmpty(definition.AffinityFactions);
            Assert.True(definition.NamePrefixes.Count >= 4);
            Assert.True(definition.NameSuffixes.Count >= 4);

            AssertUnique(definition.NamePrefixes, definition.Title + ".NamePrefixes");
            AssertUnique(definition.NameSuffixes, definition.Title + ".NameSuffixes");
            AssertUnique(definition.Epithets, definition.Title + ".Epithets");
            AssertUnique(definition.Dogmas, definition.Title + ".Dogmas");
            AssertUnique(definition.SymbolMotifs, definition.Title + ".SymbolMotifs");
            AssertUniqueEnum(definition.DeityKinds);
            AssertUniqueEnum(definition.Domains);
            AssertUniqueEnum(definition.HolidayKinds);
            AssertUniqueEnum(definition.OrganizationKinds);
            AssertUniqueEnum(definition.AffinityFactions);
        }
    }

    [Fact]
    public void ArchetypeAxes_AreWithinBounds()
    {
        foreach (ReligionArchetypeDefinition definition in ReligionCatalog.ArchetypeDefinitions)
        {
            Assert.InRange(definition.Purity, 0, 1000);
            Assert.InRange(definition.Militancy, 0, 1000);
            Assert.InRange(definition.Mysticism, 0, 1000);
            Assert.InRange(definition.Missionary, 0, 1000);
            Assert.InRange(definition.TithePermille, 0, 300);
            Assert.InRange(definition.DeityMin, 0, ReligionLimits.MaxDeities);
            Assert.InRange(definition.DeityMax, definition.DeityMin, ReligionLimits.MaxDeities);
        }

        Assert.Equal(1, ReligionCatalog.GetArchetype(ReligionArchetype.Monotheism).DeityMin);
        Assert.Equal(1, ReligionCatalog.GetArchetype(ReligionArchetype.Monotheism).DeityMax);
        Assert.Equal(0, ReligionCatalog.GetArchetype(ReligionArchetype.ScientificAtheism).DeityMax);
    }

    [Fact]
    public void GetArchetype_UnknownValue_FallsBackAndTryFails()
    {
        ReligionArchetypeDefinition fallback = ReligionCatalog.GetArchetype((ReligionArchetype)999);
        Assert.Equal(ReligionArchetype.Monotheism, fallback.Archetype);
        Assert.False(ReligionCatalog.TryGetArchetype((ReligionArchetype)(-5), out ReligionArchetypeDefinition? invalid));
        Assert.Null(invalid);
        Assert.True(ReligionCatalog.TryGetArchetype(ReligionArchetype.VoidCult, out ReligionArchetypeDefinition? valid));
        Assert.Equal(ReligionArchetype.VoidCult, valid!.Archetype);
        Assert.False(ReligionCatalog.IsKnownArchetype((ReligionArchetype)52));
    }

    [Fact]
    public void RitualTemplates_CoverAllKindsInOrder_WithValidRequirements()
    {
        RitualKind[] kinds = Enum.GetValues<RitualKind>();
        Assert.Equal(11, kinds.Length);
        Assert.Equal(kinds.Length, ReligionCatalog.RitualTemplates.Count);
        var names = new HashSet<string>(StringComparer.Ordinal);
        bool anyHoliday = false;
        bool anyTemple = false;
        for (int i = 0; i < kinds.Length; i++)
        {
            RitualTemplate template = ReligionCatalog.RitualTemplates[i];
            Assert.Equal(kinds[i], template.Kind);
            Assert.True(names.Add(template.Name));
            Assert.False(string.IsNullOrWhiteSpace(template.Description));
            Assert.NotEmpty(template.Effects);
            Assert.InRange(template.MinPiety, 0, 1000);
            Assert.InRange(template.MinParticipants, 1, 1000);
            Assert.InRange(template.MinGoods, 0, 1000);
            Assert.InRange(template.MinCredits, 0, 1_000_000);
            Assert.InRange(template.MinSanctity, 0, 1000);
            Assert.InRange(template.CooldownDays, 0, 360);
            anyHoliday |= template.NeedsHoliday;
            anyTemple |= template.NeedsTemple;
        }

        Assert.True(anyHoliday);
        Assert.True(anyTemple);
        Assert.False(ReligionCatalog.GetRitualTemplate(RitualKind.Prayer).NeedsTemple);
        Assert.True(ReligionCatalog.GetRitualTemplate(RitualKind.Festival).NeedsHoliday);
        Assert.True(ReligionCatalog.GetRitualTemplate(RitualKind.Inquisition).MinPiety >= 500);
        Assert.False(ReligionCatalog.TryGetRitualTemplate((RitualKind)99, out RitualTemplate? missing));
        Assert.Null(missing);
        Assert.True(ReligionCatalog.TryGetRitualTemplate(RitualKind.Wedding, out RitualTemplate? wedding));
        Assert.Equal(RitualKind.Wedding, wedding!.Kind);
    }

    [Fact]
    public void ClergyRanks_CoverAllRanks_AndSharesSumToPermille()
    {
        ClergyRank[] ranks = Enum.GetValues<ClergyRank>();
        Assert.Equal(6, ranks.Length);
        Assert.Equal(ranks.Length, ReligionCatalog.ClergyRanks.Count);
        int sum = 0;
        var titles = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < ranks.Length; i++)
        {
            ClergyRankDefinition definition = ReligionCatalog.ClergyRanks[i];
            Assert.Equal(ranks[i], definition.Rank);
            Assert.True(titles.Add(definition.Title));
            Assert.False(string.IsNullOrWhiteSpace(definition.Description));
            Assert.InRange(definition.SharePermille, 1, 1000);
            Assert.InRange(definition.InfluenceBias, -100, 100);
            sum += definition.SharePermille;
        }

        Assert.Equal(1000, sum);
        Assert.Equal(ClergyRank.Novice, ReligionCatalog.GetClergyRank((ClergyRank)(-1)).Rank);
        Assert.Equal(ClergyRank.Primate, ReligionCatalog.GetClergyRank(ClergyRank.Primate).Rank);
    }

    [Fact]
    public void OrganizationKinds_CoverAllKinds_InOrder_WithValidRanges()
    {
        ReligionOrganizationKind[] kinds = Enum.GetValues<ReligionOrganizationKind>();
        Assert.Equal(8, kinds.Length);
        Assert.Equal(kinds.Length, ReligionCatalog.OrganizationKinds.Count);
        var titles = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < kinds.Length; i++)
        {
            ReligionOrganizationKindDefinition definition = ReligionCatalog.OrganizationKinds[i];
            Assert.Equal(kinds[i], definition.Kind);
            Assert.True(titles.Add(definition.Title));
            Assert.False(string.IsNullOrWhiteSpace(definition.Description));
            Assert.InRange(definition.MinFollowers, 0, definition.MaxFollowers);
            Assert.InRange(definition.InfluenceBias, -200, 200);
            Assert.InRange(definition.TitheBonusPermille, -100, 200);
        }

        Assert.Equal(ReligionOrganizationKind.Shrine, ReligionCatalog.GetOrganizationKind((ReligionOrganizationKind)77).Kind);
        Assert.Equal(ReligionOrganizationKind.Cathedral, ReligionCatalog.GetOrganizationKind(ReligionOrganizationKind.Cathedral).Kind);
    }

    [Fact]
    public void SharedPools_AreNonEmptyAndUnique_AndColorsAreHex()
    {
        AssertUnique(ReligionCatalog.Values, "Values");
        AssertUnique(ReligionCatalog.Taboos, "Taboos");
        AssertUnique(ReligionCatalog.DogmaTitles, "DogmaTitles");
        AssertUnique(ReligionCatalog.DeityNamePrefixesList, "DeityNamePrefixes");
        AssertUnique(ReligionCatalog.DeityNameSuffixesList, "DeityNameSuffixes");
        AssertUnique(ReligionCatalog.ClergyNamePrefixesList, "ClergyNamePrefixes");
        AssertUnique(ReligionCatalog.DeityEpithetPool, "DeityEpithetPool");
        AssertUnique(ReligionCatalog.SymbolColors, "SymbolColors");
        Assert.True(ReligionCatalog.Values.Count >= 12);
        Assert.True(ReligionCatalog.Taboos.Count >= 12);
        Assert.True(ReligionCatalog.SymbolColors.Count >= 8);
        foreach (string color in ReligionCatalog.SymbolColors)
        {
            Assert.Matches("^#[0-9A-F]{6}$", color);
        }
    }

    [Fact]
    public void HolidayNames_AreNonEmptyUnique_ForEveryKind()
    {
        foreach (HolidayKind kind in Enum.GetValues<HolidayKind>())
        {
            IReadOnlyList<string> names = ReligionCatalog.HolidayNames(kind);
            Assert.NotEmpty(names);
            AssertUnique(names, kind.ToString());
            Assert.False(string.IsNullOrWhiteSpace(ReligionCatalog.HolidayDescription(kind)));
        }
    }

    [Fact]
    public void DeityEpithets_AreNonEmptyAndDeterministic_ForEveryDomain()
    {
        ulong root = ReligionSeeds.Root(ReligionTestKit.WorldSeed);
        foreach (DeityDomain domain in Enum.GetValues<DeityDomain>())
        {
            string first = ReligionNameGenerator.GenerateDeityEpithet(root, 777UL, 0, domain);
            string second = ReligionNameGenerator.GenerateDeityEpithet(root, 777UL, 0, domain);
            Assert.False(string.IsNullOrWhiteSpace(first));
            Assert.Equal(first, second);
        }
    }
}
