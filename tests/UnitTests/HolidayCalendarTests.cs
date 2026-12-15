using System;
using System.Collections.Generic;
using System.Globalization;
using DarkSpace.Core.Holidays;
using Xunit;

namespace DarkSpace.Tests.Unit;

internal static class HolidayTestKit
{
    public static void RunUnderCulture(string cultureName, Action action)
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        CultureInfo originalUiCulture = CultureInfo.CurrentUICulture;
        try
        {
            var culture = new CultureInfo(cultureName);
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
            action();
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUiCulture;
        }
    }
}

/// <summary>
/// Тесты календаря праздников: встроенные определения, валидация, нормализация id,
/// DTO сохранения и тематические фразы.
/// </summary>
public sealed class HolidayCalendarTests
{
    [Fact]
    public void BuiltinCalendar_HasExpectedDefinitionsAndOrder()
    {
        IReadOnlyList<HolidayDefinition> builtin = HolidayCalendar.Builtin;
        Assert.Equal(3, builtin.Count);

        Assert.Equal(HolidayIds.NewYear, builtin[0].Id);
        Assert.Equal("Новый год", builtin[0].DisplayName);
        Assert.Equal(12, builtin[0].FromMonth);
        Assert.Equal(20, builtin[0].FromDay);
        Assert.Equal(1, builtin[0].ToMonth);
        Assert.Equal(10, builtin[0].ToDay);
        Assert.Equal(HolidaySeason.Winter, builtin[0].Season);
        Assert.Equal("newyear", builtin[0].ThemeId);
        Assert.False(string.IsNullOrWhiteSpace(builtin[0].PaletteHint));
        Assert.False(string.IsNullOrWhiteSpace(builtin[0].VoiceWave));

        Assert.Equal(HolidayIds.Autumn, builtin[1].Id);
        Assert.Equal("Осень", builtin[1].DisplayName);
        Assert.Equal(9, builtin[1].FromMonth);
        Assert.Equal(20, builtin[1].FromDay);
        Assert.Equal(10, builtin[1].ToMonth);
        Assert.Equal(20, builtin[1].ToDay);
        Assert.Equal(HolidaySeason.Autumn, builtin[1].Season);
        Assert.Equal("autumn", builtin[1].ThemeId);

        Assert.Equal(HolidayIds.Horror, builtin[2].Id);
        Assert.Equal("Хоррор", builtin[2].DisplayName);
        Assert.Equal(10, builtin[2].FromMonth);
        Assert.Equal(25, builtin[2].FromDay);
        Assert.Equal(11, builtin[2].ToMonth);
        Assert.Equal(2, builtin[2].ToDay);
        Assert.Equal(HolidaySeason.Horror, builtin[2].Season);
        Assert.Equal("horror", builtin[2].ThemeId);

        foreach (HolidayDefinition definition in builtin)
        {
            Assert.True(HolidayCalendar.IsValidDefinition(definition));
            Assert.False(string.IsNullOrWhiteSpace(definition.DisplayName));
            Assert.False(string.IsNullOrWhiteSpace(definition.PaletteHint));
            Assert.False(string.IsNullOrWhiteSpace(definition.SkinHint));
            Assert.False(string.IsNullOrWhiteSpace(definition.VoiceWave));
            Assert.True(definition.ContentWeight > 0);
            Assert.True(definition.Priority >= 0);
        }
    }

    [Fact]
    public void CreateBuiltinSchedule_ReturnsIndependentListWithBuiltinItems()
    {
        IReadOnlyList<HolidayDefinition> schedule = HolidayCalendar.CreateBuiltinSchedule();
        Assert.Equal(HolidayCalendar.Builtin.Count, schedule.Count);
        for (int i = 0; i < schedule.Count; i++)
        {
            Assert.Same(HolidayCalendar.Builtin[i], schedule[i]);
        }

        var copy = Assert.IsType<HolidayDefinition[]>(schedule);
        copy[0] = HolidayCalendar.Builtin[2];
        Assert.Equal(HolidayIds.NewYear, HolidayCalendar.Builtin[0].Id);
        Assert.Equal(HolidayIds.NewYear, HolidayCalendar.CreateBuiltinSchedule()[0].Id);
    }

    [Theory]
    [InlineData("newyear", "newyear")]
    [InlineData("NEWYEAR", "newyear")]
    [InlineData("  autumn  ", "autumn")]
    [InlineData("Horror", "horror")]
    [InlineData("none", "none")]
    [InlineData("", "none")]
    [InlineData("   ", "none")]
    [InlineData(null, "none")]
    [InlineData("mystery-festival", "none")]
    [InlineData("summer", "none")]
    public void NormalizeOrNone_MapsKnownIdsAndFallsBackToNone(string? input, string expected)
    {
        Assert.Equal(expected, HolidayCalendar.NormalizeOrNone(input));
    }

    [Fact]
    public void Find_ReturnsNullForNoneAndUnknown()
    {
        Assert.Null(HolidayCalendar.Find(null));
        Assert.Null(HolidayCalendar.Find(""));
        Assert.Null(HolidayCalendar.Find(HolidayIds.None));
        Assert.Null(HolidayCalendar.Find("mystery-festival"));
        Assert.False(HolidayCalendar.IsKnownId("mystery-festival"));
        Assert.False(HolidayCalendar.IsKnownId(HolidayIds.None));
        Assert.True(HolidayCalendar.IsKnownId("NewYear"));
        Assert.Same(HolidayCalendar.Builtin[2], HolidayCalendar.Find("HORROR"));
    }

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(1, 31, true)]
    [InlineData(2, 28, true)]
    [InlineData(2, 29, true)]
    [InlineData(2, 30, false)]
    [InlineData(4, 30, true)]
    [InlineData(4, 31, false)]
    [InlineData(12, 31, true)]
    [InlineData(0, 10, false)]
    [InlineData(13, 1, false)]
    [InlineData(1, 0, false)]
    public void IsValidMonthDay_ValidatesCalendarDates(int month, int day, bool expected)
    {
        Assert.Equal(expected, HolidayCalendar.IsValidMonthDay(month, day));
    }

    [Fact]
    public void IsValidDefinition_RejectsBrokenOrUnknownDefinitions()
    {
        HolidayDefinition valid = HolidayCalendar.Builtin[0];
        Assert.True(HolidayCalendar.IsValidDefinition(valid));

        Assert.False(HolidayCalendar.IsValidDefinition(null));
        Assert.False(HolidayCalendar.IsValidDefinition(valid with { Id = "" }));
        Assert.False(HolidayCalendar.IsValidDefinition(valid with { Id = "NewYear" }));
        Assert.False(HolidayCalendar.IsValidDefinition(valid with { Id = "mystery-festival" }));
        Assert.False(HolidayCalendar.IsValidDefinition(valid with { Id = HolidayIds.None }));
        Assert.False(HolidayCalendar.IsValidDefinition(valid with { DisplayName = "  " }));
        Assert.False(HolidayCalendar.IsValidDefinition(valid with { FromMonth = 2, FromDay = 30 }));
        Assert.False(HolidayCalendar.IsValidDefinition(valid with { ToMonth = 13, ToDay = 1 }));
        Assert.False(HolidayCalendar.IsValidDefinition(valid with { ToDay = 0 }));
        Assert.False(HolidayCalendar.IsValidDefinition(valid with { ContentWeight = 0 }));
        Assert.False(HolidayCalendar.IsValidDefinition(valid with { Priority = -1 }));
        Assert.False(HolidayCalendar.IsValidDefinition(valid with { VoiceDecayPermille = 0 }));
        Assert.False(HolidayCalendar.IsValidDefinition(valid with { VoiceWobblePermille = 1001 }));
        Assert.False(HolidayCalendar.IsValidDefinition(valid with { VoiceWobblePermille = -1 }));
        Assert.False(HolidayCalendar.IsValidDefinition(valid with { ThemeId = null! }));
        Assert.False(HolidayCalendar.IsValidDefinition(valid with { Season = (HolidaySeason)99 }));
    }

    [Fact]
    public void SaveTag_NormalizesKnownAndUnknownIds()
    {
        Assert.Equal(HolidayIds.NewYear, new HolidaySaveTag("newyear").HolidayId);
        Assert.Equal(HolidayIds.Autumn, new HolidaySaveTag("AUTUMN").HolidayId);
        Assert.Equal(HolidayIds.Horror, new HolidaySaveTag(" horror ").HolidayId);

        Assert.Equal(HolidayIds.None, new HolidaySaveTag().HolidayId);
        Assert.Equal(HolidayIds.None, new HolidaySaveTag((string?)null).HolidayId);
        Assert.Equal(HolidayIds.None, new HolidaySaveTag("").HolidayId);
        Assert.Equal(HolidayIds.None, new HolidaySaveTag("mystery-festival").HolidayId);
        Assert.Equal(HolidayIds.None, new HolidaySaveTag(HolidayIds.None).HolidayId);

        var initialized = new HolidaySaveTag { HolidayId = "unknown-id" };
        Assert.Equal(HolidayIds.None, initialized.HolidayId);
        Assert.True(initialized.IsNone);

        var known = new HolidaySaveTag { HolidayId = "NewYear" };
        Assert.Equal(HolidayIds.NewYear, known.HolidayId);
        Assert.False(known.IsNone);

        Assert.True(HolidaySaveTag.None.IsNone);
        Assert.Equal(HolidaySaveTag.None, new HolidaySaveTag("none"));

        var roundTrip = new HolidaySaveTag { HolidayId = new HolidaySaveTag("horror").HolidayId };
        Assert.Equal(HolidayIds.Horror, roundTrip.HolidayId);
    }

    [Fact]
    public void Phrases_AreNonEmptyBoundedAndUniquePerHoliday()
    {
        foreach (string id in new[] { HolidayIds.NewYear, HolidayIds.Autumn, HolidayIds.Horror })
        {
            IReadOnlyList<string> lines = HolidayPhrases.Get(id);
            Assert.NotEmpty(lines);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string line in lines)
            {
                Assert.False(string.IsNullOrWhiteSpace(line));
                Assert.True(line.Length <= HolidayPhrases.MaxLineLength, $"Слишком длинная фраза ({line.Length}): {line}");
                Assert.True(seen.Add(line), $"Дубликат фразы: {line}");
            }
        }
    }

    [Fact]
    public void Phrases_NoneAndUnknownAreEmpty()
    {
        Assert.Empty(HolidayPhrases.Get(HolidayIds.None));
        Assert.Empty(HolidayPhrases.Get(null));
        Assert.Empty(HolidayPhrases.Get(""));
        Assert.Empty(HolidayPhrases.Get("mystery-festival"));

        Assert.Equal(string.Empty, HolidayPhrases.Pick(HolidayIds.None, 0x51A7UL, 0));
        Assert.Equal(string.Empty, HolidayPhrases.Pick("mystery-festival", 0x51A7UL, 0));
        Assert.Equal(string.Empty, HolidayPhrases.Pick(null, 42UL, 3));
    }

    [Fact]
    public void Phrases_PickIsDeterministicAndWithinList()
    {
        IReadOnlyList<string> lines = HolidayPhrases.NewYear;
        for (int index = 0; index < 8; index++)
        {
            string first = HolidayPhrases.Pick(HolidayIds.NewYear, 0x51A7UL, index);
            string second = HolidayPhrases.Pick("NEWYEAR", 0x51A7UL, index);
            Assert.Equal(first, second);
            Assert.Contains(first, lines);
        }

        Assert.Equal(
            HolidayPhrases.Pick(HolidayIds.Horror, 123UL, 7),
            HolidayPhrases.Pick(HolidayIds.Horror, 123UL, 7));
    }

    [Fact]
    public void Phrases_AreIndependentOfCurrentCulture()
    {
        string[] cultures = { "ru-RU", "en-US", "fa-IR" };
        string[] holidayIds = { HolidayIds.NewYear, HolidayIds.Autumn, HolidayIds.Horror };
        var baseline = new List<string>();
        foreach (string id in holidayIds)
        {
            baseline.AddRange(HolidayPhrases.Get(id));
            for (int index = 0; index < 4; index++)
            {
                baseline.Add(HolidayPhrases.Pick(id, 0x51A7UL, index));
            }
        }

        foreach (string culture in cultures)
        {
            HolidayTestKit.RunUnderCulture(culture, () =>
            {
                int cursor = 0;
                foreach (string id in holidayIds)
                {
                    IReadOnlyList<string> lines = HolidayPhrases.Get(id);
                    foreach (string line in lines)
                    {
                        Assert.Equal(baseline[cursor++], line);
                    }

                    for (int index = 0; index < 4; index++)
                    {
                        Assert.Equal(baseline[cursor++], HolidayPhrases.Pick(id, 0x51A7UL, index));
                    }
                }
            });
        }
    }
}
