using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Holidays;
using DarkSpace.Core.Utils;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты детерминированных сидов и модификаторов праздников: legacy-эквивалентность для None,
/// воспроизводимость для активных праздников, нейтральные значения и культуронезависимость.
/// </summary>
public sealed class HolidaySeedTests
{
    private const ulong WorldSeed = 0x51A7UL;

    [Theory]
    [InlineData(HolidayIds.None)]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("NONE")]
    [InlineData("mystery-festival")]
    public void DeriveSeed_NoneAndUnknown_EqualLegacySeed(string? holidayId)
    {
        foreach (string kind in new[] { "mission", "planet", "contract", "station" })
        {
            for (int index = 0; index < 5; index++)
            {
                ulong expected = SeedHelper.Combine(WorldSeed, kind, (ulong)(uint)index);
                Assert.Equal(expected, HolidaySeeds.LegacySeed(WorldSeed, kind, index));
                Assert.Equal(expected, HolidaySeeds.DeriveSeed(WorldSeed, kind, index, holidayId));
            }
        }
    }

    [Fact]
    public void DeriveSeed_ActiveHoliday_MatchesExplicitFormula()
    {
        ulong expected = SeedHelper.Combine(
            WorldSeed,
            SeedHelper.FromString("mission"),
            3UL,
            SeedHelper.FromString(HolidaySeeds.HolidaySeedTag),
            SeedHelper.FromString(HolidayIds.NewYear));

        Assert.Equal(expected, HolidaySeeds.DeriveSeed(WorldSeed, "mission", 3, HolidayIds.NewYear));
        Assert.Equal(expected, HolidaySeeds.DeriveSeed(WorldSeed, "mission", 3, " NEWYEAR "));
        Assert.NotEqual(HolidaySeeds.LegacySeed(WorldSeed, "mission", 3), expected);
    }

    [Fact]
    public void DeriveSeed_IsDeterministicAndSeparatedBySeedKindIndexHoliday()
    {
        ulong autumn = HolidaySeeds.DeriveSeed(WorldSeed, "mission", 1, HolidayIds.Autumn);
        Assert.Equal(autumn, HolidaySeeds.DeriveSeed(WorldSeed, "mission", 1, HolidayIds.Autumn));
        Assert.Equal(autumn, HolidaySeeds.DeriveSeed(WorldSeed, "mission", 1, "AUTUMN"));

        ulong horror = HolidaySeeds.DeriveSeed(WorldSeed, "mission", 1, HolidayIds.Horror);
        ulong newYear = HolidaySeeds.DeriveSeed(WorldSeed, "mission", 1, HolidayIds.NewYear);
        Assert.NotEqual(autumn, horror);
        Assert.NotEqual(autumn, newYear);
        Assert.NotEqual(horror, newYear);

        Assert.NotEqual(autumn, HolidaySeeds.DeriveSeed(WorldSeed + 1, "mission", 1, HolidayIds.Autumn));
        Assert.NotEqual(autumn, HolidaySeeds.DeriveSeed(WorldSeed, "planet", 1, HolidayIds.Autumn));
        Assert.NotEqual(autumn, HolidaySeeds.DeriveSeed(WorldSeed, "mission", 2, HolidayIds.Autumn));
        Assert.NotEqual(autumn, HolidaySeeds.LegacySeed(WorldSeed, "mission", 1));
    }

    [Fact]
    public void CreateRandom_SameSeedGivesSameSequence_ActiveDiffersFromLegacy()
    {
        var first = HolidaySeeds.CreateRandom(WorldSeed, "mission", 0, HolidayIds.NewYear);
        var second = HolidaySeeds.CreateRandom(WorldSeed, "mission", 0, "newyear");
        var legacy = new DeterministicRandom(HolidaySeeds.LegacySeed(WorldSeed, "mission", 0));

        bool anyDifference = false;
        for (int i = 0; i < 8; i++)
        {
            ulong a = first.NextUInt64();
            ulong b = second.NextUInt64();
            ulong c = legacy.NextUInt64();
            Assert.Equal(a, b);
            if (a != c)
            {
                anyDifference = true;
            }
        }

        Assert.True(anyDifference);
    }

    [Fact]
    public void Context_DeriveSeed_DelegatesToHolidaySeeds()
    {
        HolidayContext context = HolidayContext.FromId(HolidayIds.Horror);
        Assert.Equal(
            HolidaySeeds.DeriveSeed(WorldSeed, "contract", 4, HolidayIds.Horror),
            context.DeriveSeed(WorldSeed, "contract", 4));
        Assert.Equal(
            HolidaySeeds.LegacySeed(WorldSeed, "contract", 4),
            HolidayContext.None.DeriveSeed(WorldSeed, "contract", 4));
        Assert.Equal(
            HolidaySeeds.LegacySeed(WorldSeed, "contract", 4),
            HolidayContext.FromId("mystery-festival").DeriveSeed(WorldSeed, "contract", 4));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(HolidayIds.None)]
    [InlineData("mystery-festival")]
    public void Modifiers_NoneAndUnknown_AreNeutralAndIdenticalToLegacyDefaults(string? holidayId)
    {
        HolidayModifiers modifiers = HolidayModifiers.For(WorldSeed, holidayId);
        Assert.Same(HolidayModifiers.Neutral, modifiers);

        Assert.True(modifiers.IsNeutral);
        Assert.Equal(HolidayIds.None, modifiers.HolidayId);
        Assert.Equal(HolidaySeason.None, modifiers.Season);
        Assert.Equal(HolidayModifiers.BaseThemeId, modifiers.ThemeId);
        Assert.Equal(HolidayModifiers.BaseThemeId, modifiers.PaletteId);
        Assert.Equal(HolidayModifiers.BaseThemeId, modifiers.SkinId);
        Assert.Equal(0, modifiers.SnowIcePlanetBiasPermille);
        Assert.Equal(0, modifiers.GiftBoxBiasPermille);
        Assert.Equal(HolidayModifiers.BaseContentWeight, modifiers.MissionContentWeight);
        Assert.Empty(modifiers.MissionTagWeights);
        Assert.Empty(modifiers.GreetingLines);
        Assert.Equal(0, modifiers.VoiceTranspose);
        Assert.Equal(HolidayModifiers.BaseVoiceDecayPermille, modifiers.VoiceDecayPermille);
        Assert.Equal(0, modifiers.VoiceWobblePermille);
    }

    [Fact]
    public void Modifiers_ActiveHolidays_AreDeterministicAndMatchDefinitions()
    {
        foreach (HolidayDefinition definition in HolidayCalendar.Builtin)
        {
            HolidayModifiers first = HolidayModifiers.For(WorldSeed, definition.Id);
            HolidayModifiers second = HolidayModifiers.For(WorldSeed, definition.Id.ToUpperInvariant());

            Assert.False(first.IsNeutral);
            Assert.Equal(definition.Id, first.HolidayId);
            Assert.Equal(definition.Id, second.HolidayId);
            Assert.Equal(definition.Season, first.Season);
            Assert.Equal(definition.ThemeId, first.ThemeId);
            Assert.Equal(definition.PaletteHint, first.PaletteId);
            Assert.Equal(definition.SkinHint, first.SkinId);
            Assert.Equal(definition.ContentWeight, first.MissionContentWeight);
            Assert.Equal(definition.VoiceTranspose, first.VoiceTranspose);
            Assert.Equal(definition.VoiceDecayPermille, first.VoiceDecayPermille);
            Assert.Equal(definition.VoiceWobblePermille, first.VoiceWobblePermille);

            Assert.Equal(first.SnowIcePlanetBiasPermille, second.SnowIcePlanetBiasPermille);
            Assert.Equal(first.GiftBoxBiasPermille, second.GiftBoxBiasPermille);

            Assert.NotEmpty(first.MissionTagWeights);
            Assert.Equal(first.MissionTagWeights.Count, second.MissionTagWeights.Count);
            foreach (HolidayTagWeight weight in first.MissionTagWeights)
            {
                Assert.False(string.IsNullOrWhiteSpace(weight.Tag));
                Assert.True(weight.WeightPermille > 0);
            }

            Assert.NotEmpty(first.GreetingLines);
            Assert.Equal(2, first.GreetingLines.Count);
            Assert.NotEqual(first.GreetingLines[0], first.GreetingLines[1]);
            foreach (string line in first.GreetingLines)
            {
                Assert.False(string.IsNullOrWhiteSpace(line));
                Assert.True(line.Length <= HolidayPhrases.MaxLineLength);
            }

            Assert.Equal(first.GreetingLines[0], second.GreetingLines[0]);
            Assert.Equal(first.GreetingLines[1], second.GreetingLines[1]);
            Assert.Contains(first.GreetingLines[0], HolidayPhrases.Get(definition.Id));
            Assert.Contains(first.GreetingLines[1], HolidayPhrases.Get(definition.Id));
        }
    }

    [Fact]
    public void Modifiers_NewYear_PrefersSnowIceAndDiffersBySeed()
    {
        HolidayModifiers newYear = HolidayModifiers.For(WorldSeed, HolidayIds.NewYear);
        Assert.True(newYear.SnowIcePlanetBiasPermille > 0);
        Assert.Contains(newYear.MissionTagWeights, w => w.Tag == "snow-ice");

        HolidayModifiers autumn = HolidayModifiers.For(WorldSeed, HolidayIds.Autumn);
        HolidayModifiers horror = HolidayModifiers.For(WorldSeed, HolidayIds.Horror);
        Assert.Equal(0, autumn.SnowIcePlanetBiasPermille);
        Assert.Equal(0, horror.SnowIcePlanetBiasPermille);

        var signatures = new HashSet<string>(StringComparer.Ordinal);
        for (ulong seed = 1; seed <= 16; seed++)
        {
            signatures.Add(Signature(HolidayModifiers.For(seed, HolidayIds.NewYear)));
        }

        Assert.True(signatures.Count > 1, "Модификаторы Нового года должны зависеть от мирового сида.");
        Assert.NotEqual(
            Signature(HolidayModifiers.For(WorldSeed, HolidayIds.NewYear)),
            Signature(HolidayModifiers.For(WorldSeed, HolidayIds.Autumn)));
        Assert.NotEqual(
            Signature(HolidayModifiers.For(WorldSeed, HolidayIds.Autumn)),
            Signature(HolidayModifiers.For(WorldSeed, HolidayIds.Horror)));
    }

    [Fact]
    public void Modifiers_AreIndependentOfCurrentCulture()
    {
        string[] holidayIds = { HolidayIds.None, HolidayIds.NewYear, HolidayIds.Autumn, HolidayIds.Horror };
        var baseline = new List<string>();
        foreach (string id in holidayIds)
        {
            baseline.Add(Signature(HolidayModifiers.For(WorldSeed, id)));
        }

        foreach (string culture in new[] { "ru-RU", "en-US", "fa-IR" })
        {
            HolidayTestKit.RunUnderCulture(culture, () =>
            {
                for (int i = 0; i < holidayIds.Length; i++)
                {
                    Assert.Equal(baseline[i], Signature(HolidayModifiers.For(WorldSeed, holidayIds[i])));
                }
            });
        }
    }

    [Fact]
    public void NonePath_MatchesLegacySeedAndNeutralModifiers()
    {
        const string kind = "mission";
        const int index = 7;
        ulong legacy = SeedHelper.Combine(WorldSeed, kind, (ulong)(uint)index);
        ulong derivedNone = HolidaySeeds.DeriveSeed(WorldSeed, kind, index, HolidayIds.None);
        ulong derivedActive = HolidaySeeds.DeriveSeed(WorldSeed, kind, index, HolidayIds.Horror);

        Assert.Equal(legacy, derivedNone);
        Assert.NotEqual(legacy, derivedActive);

        HolidayModifiers none = HolidayModifiers.For(WorldSeed, HolidayIds.None);
        Assert.Same(HolidayModifiers.Neutral, none);
        Assert.Equal(HolidayIds.None, none.HolidayId);
        Assert.Equal(HolidayModifiers.BaseContentWeight, none.MissionContentWeight);
        Assert.Equal(HolidayModifiers.BaseThemeId, none.ThemeId);
    }

    private static string Signature(HolidayModifiers modifiers)
        => string.Create(
            CultureInfo.InvariantCulture,
            $"{modifiers.HolidayId}|{modifiers.Season}|{modifiers.ThemeId}|{modifiers.PaletteId}|{modifiers.SkinId}|{modifiers.SnowIcePlanetBiasPermille}|{modifiers.GiftBoxBiasPermille}|{modifiers.MissionContentWeight}|{modifiers.VoiceTranspose}|{modifiers.VoiceDecayPermille}|{modifiers.VoiceWobblePermille}|{string.Join(",", modifiers.GreetingLines)}|{TagSignature(modifiers.MissionTagWeights)}");

    private static string TagSignature(IReadOnlyList<HolidayTagWeight> tags)
    {
        var builder = new System.Text.StringBuilder();
        for (int i = 0; i < tags.Count; i++)
        {
            if (i > 0)
            {
                builder.Append(';');
            }

            builder.Append(tags[i].Tag);
            builder.Append('=');
            builder.Append(tags[i].WeightPermille.ToString(CultureInfo.InvariantCulture));
        }

        return builder.ToString();
    }
}
