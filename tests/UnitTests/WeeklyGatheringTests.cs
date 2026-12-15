using System;
using System.Collections.Generic;
using DarkSpace.Core.Social;
using DarkSpace.Core.Systems.Economy;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты «Сходки недели»: календарь ISO-недель, детерминизм генератора и отсутствие штрафов.</summary>
public sealed class WeeklyGatheringTests
{
    private static readonly DateOnly Midweek = new(2026, 12, 15);

    [Fact]
    public void Calendar_KnownDate_Is2026W51()
    {
        WeekStamp stamp = WeeklyGatheringCalendar.FromDate(Midweek);

        Assert.Equal(2026, stamp.IsoYear);
        Assert.Equal(51, stamp.IsoWeek);
        Assert.Equal("СХ-2026-W51", stamp.Code);
    }

    [Fact]
    public void Calendar_DaysOfSameWeek_ShareStamp_AndNextWeekDiffersByOne()
    {
        WeekStamp monday = WeeklyGatheringCalendar.FromDate(new DateOnly(2026, 12, 14));
        WeekStamp sunday = WeeklyGatheringCalendar.FromDate(new DateOnly(2026, 12, 20));
        WeekStamp nextMonday = WeeklyGatheringCalendar.FromDate(new DateOnly(2026, 12, 21));

        Assert.Equal(monday, sunday);
        Assert.Equal(monday.WeekNumber + 1, nextMonday.WeekNumber);
        Assert.Equal(52, nextMonday.IsoWeek);
        Assert.Equal("СХ-2026-W52", nextMonday.Code);
    }

    [Fact]
    public void Calendar_YearBoundary_2024Dec30_Is2025W01()
    {
        WeekStamp before = WeeklyGatheringCalendar.FromDate(new DateOnly(2024, 12, 29));
        WeekStamp after = WeeklyGatheringCalendar.FromDate(new DateOnly(2024, 12, 30));

        Assert.Equal(2024, before.IsoYear);
        Assert.Equal(52, before.IsoWeek);
        Assert.Equal("СХ-2024-W52", before.Code);
        Assert.Equal(2025, after.IsoYear);
        Assert.Equal(1, after.IsoWeek);
        Assert.Equal("СХ-2025-W01", after.Code);
        Assert.Equal(before.WeekNumber + 1, after.WeekNumber);
    }

    [Fact]
    public void Calendar_YearBoundary_2026Has53Weeks_Then2027W01()
    {
        WeekStamp dec31 = WeeklyGatheringCalendar.FromDate(new DateOnly(2026, 12, 31));
        WeekStamp jan1 = WeeklyGatheringCalendar.FromDate(new DateOnly(2027, 1, 1));
        WeekStamp jan4 = WeeklyGatheringCalendar.FromDate(new DateOnly(2027, 1, 4));

        Assert.Equal(2026, dec31.IsoYear);
        Assert.Equal(53, dec31.IsoWeek);
        Assert.Equal("СХ-2026-W53", dec31.Code);
        Assert.Equal(dec31, jan1);
        Assert.Equal(2027, jan4.IsoYear);
        Assert.Equal(1, jan4.IsoWeek);
        Assert.Equal("СХ-2027-W01", jan4.Code);
        Assert.Equal(dec31.WeekNumber + 1, jan4.WeekNumber);
    }

    [Fact]
    public void Calendar_Epoch_IsIso1970W01_AndRoundTrips()
    {
        WeekStamp epoch = WeeklyGatheringCalendar.FromWeekNumber(0);
        WeekStamp fromDate = WeeklyGatheringCalendar.FromDate(new DateOnly(1969, 12, 29));

        Assert.Equal(0, epoch.WeekNumber);
        Assert.Equal(1970, epoch.IsoYear);
        Assert.Equal(1, epoch.IsoWeek);
        Assert.Equal("СХ-1970-W01", epoch.Code);
        Assert.Equal(epoch, fromDate);
    }

    [Fact]
    public void Calendar_InvalidWeekOrCodePart_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => WeeklyGatheringCalendar.FromWeekNumber(int.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => WeeklyGatheringCalendar.FromWeekNumber(int.MinValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => WeeklyGatheringCalendar.FormatCode(2026, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => WeeklyGatheringCalendar.FormatCode(2026, 54));
        Assert.Throws<ArgumentOutOfRangeException>(() => WeeklyGatheringCalendar.FormatCode(0, 1));
    }

    [Fact]
    public void Generator_SameWeekAndSeed_IsDeterministic()
    {
        int week = WeeklyGatheringCalendar.FromDate(Midweek).WeekNumber;
        const ulong seed = 0x4F4459414C555441UL;

        WeeklyGathering first = WeeklyGatheringGenerator.Generate(week, seed);
        WeeklyGathering second = WeeklyGatheringGenerator.Generate(week, seed);

        Assert.Equal(first, second);
        Assert.NotEqual(0UL, first.Seed);
    }

    [Fact]
    public void Generator_SameWeekDifferentDays_MatchesWeekNumberCall()
    {
        WeekStamp tuesday = WeeklyGatheringCalendar.FromDate(new DateOnly(2026, 12, 15));
        WeekStamp sunday = WeeklyGatheringCalendar.FromDate(new DateOnly(2026, 12, 20));
        const ulong seed = 12345UL;

        WeeklyGathering fromTuesday = WeeklyGatheringGenerator.Generate(tuesday.WeekNumber, seed);
        WeeklyGathering fromSunday = WeeklyGatheringGenerator.Generate(sunday.WeekNumber, seed);

        Assert.Equal(fromTuesday, fromSunday);
        Assert.Equal("СХ-2026-W51", fromTuesday.Code);
    }

    [Fact]
    public void Generator_DifferentWeeksOrSeeds_Differ()
    {
        int week = WeeklyGatheringCalendar.FromDate(Midweek).WeekNumber;
        const ulong seed = 777UL;

        WeeklyGathering origin = WeeklyGatheringGenerator.Generate(week, seed);
        WeeklyGathering nextWeek = WeeklyGatheringGenerator.Generate(week + 1, seed);
        WeeklyGathering otherWorld = WeeklyGatheringGenerator.Generate(week, seed + 1);

        Assert.NotEqual(origin.Seed, nextWeek.Seed);
        Assert.NotEqual(origin.Seed, otherWorld.Seed);
        Assert.NotEqual(origin.Code, nextWeek.Code);
    }

    [Fact]
    public void Generator_AcrossIsoYearBoundary_ProducesDifferentValidGatherings()
    {
        int week2026W53 = WeeklyGatheringCalendar.FromDate(new DateOnly(2026, 12, 31)).WeekNumber;
        int week2027W01 = WeeklyGatheringCalendar.FromDate(new DateOnly(2027, 1, 4)).WeekNumber;

        WeeklyGathering last = WeeklyGatheringGenerator.Generate(week2026W53, 42UL);
        WeeklyGathering first = WeeklyGatheringGenerator.Generate(week2027W01, 42UL);

        Assert.Equal("СХ-2026-W53", last.Code);
        Assert.Equal("СХ-2027-W01", first.Code);
        Assert.NotEqual(last.Seed, first.Seed);
        Assert.NotEqual(last.Title, first.Title);
    }

    [Fact]
    public void Generator_ContentIsComplete_AndMentionsLore()
    {
        ulong[] seeds = { 1UL, 42UL, 0x4F4459414C555441UL };
        for (int week = 0; week <= 30; week++)
        {
            foreach (ulong seed in seeds)
            {
                WeeklyGathering gathering = WeeklyGatheringGenerator.Generate(week, seed);

                Assert.Equal(week, gathering.WeekNumber);
                Assert.False(string.IsNullOrWhiteSpace(gathering.Code));
                Assert.False(string.IsNullOrWhiteSpace(gathering.Title));
                Assert.False(string.IsNullOrWhiteSpace(gathering.ThemeTitle));
                Assert.False(string.IsNullOrWhiteSpace(gathering.ModifierTitle));
                Assert.False(string.IsNullOrWhiteSpace(gathering.Description));
                Assert.Contains("Архитектор", gathering.Description);
                Assert.True(
                    gathering.Description.Contains("Орден", StringComparison.Ordinal)
                    || gathering.Description.Contains("Приход", StringComparison.Ordinal));
                Assert.False(string.IsNullOrWhiteSpace(gathering.TargetSystem));
                Assert.False(string.IsNullOrWhiteSpace(gathering.TargetPlanet));
                Assert.False(string.IsNullOrWhiteSpace(gathering.TargetCommodity));
                Assert.InRange(gathering.TargetCommodityId, 0, CommodityCatalog.Count - 1);
                Assert.Equal(
                    CommodityCatalog.GetById(gathering.TargetCommodityId).Name,
                    gathering.TargetCommodity);
                Assert.False(string.IsNullOrWhiteSpace(gathering.RewardGlyph));
                Assert.False(string.IsNullOrWhiteSpace(gathering.RewardTitle));
                Assert.False(string.IsNullOrWhiteSpace(gathering.RewardDescription));
                Assert.Contains("без кредитов", gathering.RewardDescription);
            }
        }
    }

    [Fact]
    public void Generator_AllThreeThemes_AreReachable()
    {
        var themes = new HashSet<GatheringTheme>();
        for (int week = 0; week < 200; week++)
        {
            themes.Add(WeeklyGatheringGenerator.Generate(week, 2026UL).Theme);
        }

        Assert.Contains(GatheringTheme.Trade, themes);
        Assert.Contains(GatheringTheme.Survey, themes);
        Assert.Contains(GatheringTheme.LongHaul, themes);
    }

    [Fact]
    public void Generator_MissedWeek_HasNoPenalty_AndCanBeReplayedLater()
    {
        const ulong seed = 0xCAFEUL;
        int oldWeek = WeeklyGatheringCalendar.FromDate(new DateOnly(2025, 1, 6)).WeekNumber;
        int currentWeek = WeeklyGatheringCalendar.FromDate(new DateOnly(2026, 12, 15)).WeekNumber;

        WeeklyGathering oldGathering = WeeklyGatheringGenerator.Generate(oldWeek, seed);
        WeeklyGathering replayedLater = WeeklyGatheringGenerator.Generate(oldWeek, seed);

        Assert.Equal(oldGathering, replayedLater);
        Assert.Equal("СХ-2025-W02", oldGathering.Code);
        Assert.True(currentWeek > oldWeek);
        Assert.True(oldGathering.IsCatchUpAvailable);
        Assert.False(WeeklyGathering.PenaltyForMissedWeek);
        Assert.Contains("не сгорает", WeeklyGathering.CatchUpNote);
    }

    [Fact]
    public void Generator_InvalidWeek_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => WeeklyGatheringGenerator.Generate(int.MaxValue, 1UL));
        Assert.Throws<ArgumentOutOfRangeException>(() => WeeklyGatheringGenerator.Generate(int.MinValue, 1UL));
    }
}
