using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Holidays;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты резолвера праздников: границы диапазонов, переход через год, приоритеты,
/// отключение, культуронезависимость, инъекция даты и отсутствие системных часов в ядре.
/// </summary>
public sealed class HolidayResolverTests
{
    public static IEnumerable<object[]> BoundaryCases()
    {
        yield return new object[] { 2026, 12, 19, HolidayIds.None };
        yield return new object[] { 2026, 12, 20, HolidayIds.NewYear };
        yield return new object[] { 2026, 12, 31, HolidayIds.NewYear };
        yield return new object[] { 2027, 1, 1, HolidayIds.NewYear };
        yield return new object[] { 2027, 1, 10, HolidayIds.NewYear };
        yield return new object[] { 2027, 1, 11, HolidayIds.None };

        yield return new object[] { 2026, 9, 19, HolidayIds.None };
        yield return new object[] { 2026, 9, 20, HolidayIds.Autumn };
        yield return new object[] { 2026, 10, 20, HolidayIds.Autumn };
        yield return new object[] { 2026, 10, 21, HolidayIds.None };

        yield return new object[] { 2026, 10, 24, HolidayIds.None };
        yield return new object[] { 2026, 10, 25, HolidayIds.Horror };
        yield return new object[] { 2026, 11, 2, HolidayIds.Horror };
        yield return new object[] { 2026, 11, 3, HolidayIds.None };

        yield return new object[] { 2026, 6, 15, HolidayIds.None };
        yield return new object[] { 2027, 2, 28, HolidayIds.None };
    }

    [Theory]
    [MemberData(nameof(BoundaryCases))]
    public void Resolve_BuiltinCalendar_BoundariesAreInclusive(int year, int month, int day, string expected)
    {
        var date = new DateOnly(year, month, day);
        Assert.Equal(expected, HolidayResolver.Resolve(date, HolidayConfig.BuiltinEnabled));
        Assert.Equal(expected, HolidayResolver.Resolve(new DateTime(year, month, day), HolidayConfig.BuiltinEnabled));
        Assert.Equal(expected, HolidayResolver.ResolveMonthDay(month, day, HolidayConfig.BuiltinEnabled));
    }

    [Fact]
    public void Resolve_EmptyOrDisabledConfig_ReturnsNone()
    {
        var newYearEve = new DateOnly(2026, 12, 31);
        var horrorNight = new DateOnly(2026, 10, 31);

        Assert.Equal(HolidayIds.None, HolidayResolver.Resolve(newYearEve, null));
        Assert.Equal(HolidayIds.None, HolidayResolver.Resolve(newYearEve, HolidayConfig.Disabled));
        Assert.Equal(HolidayIds.None, HolidayResolver.Resolve(newYearEve, new HolidayConfig()));
        Assert.Equal(HolidayIds.None, HolidayResolver.Resolve(newYearEve, new HolidayConfig { Enabled = false, Schedule = HolidayCalendar.CreateBuiltinSchedule() }));
        Assert.Equal(HolidayIds.None, HolidayResolver.Resolve(newYearEve, new HolidayConfig { Enabled = true }));
        Assert.Equal(HolidayIds.None, HolidayResolver.Resolve(newYearEve, new HolidayConfig { Enabled = true, Schedule = null! }));
        Assert.Equal(HolidayIds.None, HolidayResolver.Resolve(horrorNight, new HolidayConfig { Enabled = true, Schedule = Array.Empty<HolidayDefinition>() }));
    }

    [Fact]
    public void Resolve_InvalidMonthDay_ReturnsNone()
    {
        Assert.Equal(HolidayIds.None, HolidayResolver.ResolveMonthDay(13, 1, HolidayConfig.BuiltinEnabled));
        Assert.Equal(HolidayIds.None, HolidayResolver.ResolveMonthDay(0, 1, HolidayConfig.BuiltinEnabled));
        Assert.Equal(HolidayIds.None, HolidayResolver.ResolveMonthDay(2, 30, HolidayConfig.BuiltinEnabled));
        Assert.Equal(HolidayIds.None, HolidayResolver.ResolveMonthDay(1, 0, HolidayConfig.BuiltinEnabled));
    }

    [Fact]
    public void Resolve_DisabledIds_AreExcludedCaseInsensitively()
    {
        var newYearEve = new DateOnly(2026, 12, 31);
        var autumnDay = new DateOnly(2026, 10, 1);
        var horrorNight = new DateOnly(2026, 10, 31);

        HolidayConfig disabledNewYear = WithDisabled("newyear");
        Assert.Equal(HolidayIds.None, HolidayResolver.Resolve(newYearEve, disabledNewYear));
        Assert.Equal(HolidayIds.Autumn, HolidayResolver.Resolve(autumnDay, disabledNewYear));
        Assert.Equal(HolidayIds.Horror, HolidayResolver.Resolve(horrorNight, disabledNewYear));

        HolidayConfig disabledUpper = WithDisabled("  NEWYEAR ");
        Assert.Equal(HolidayIds.None, HolidayResolver.Resolve(newYearEve, disabledUpper));

        HolidayConfig disabledMany = WithDisabled("autumn", "horror", HolidayIds.None, "mystery-festival");
        Assert.Equal(HolidayIds.NewYear, HolidayResolver.Resolve(newYearEve, disabledMany));
        Assert.Equal(HolidayIds.None, HolidayResolver.Resolve(autumnDay, disabledMany));
        Assert.Equal(HolidayIds.None, HolidayResolver.Resolve(horrorNight, disabledMany));
    }

    [Fact]
    public void Resolve_MultipleMatches_UsesPriorityThenScheduleOrder()
    {
        var octoberThird = new DateOnly(2026, 10, 3);
        HolidayDefinition newYear = HolidayCalendar.Builtin[0] with { FromMonth = 10, FromDay = 1, ToMonth = 10, ToDay = 5 };
        HolidayDefinition autumn = HolidayCalendar.Builtin[1] with { FromMonth = 10, FromDay = 1, ToMonth = 10, ToDay = 5 };
        HolidayDefinition horror = HolidayCalendar.Builtin[2] with { FromMonth = 10, FromDay = 1, ToMonth = 10, ToDay = 5 };

        var forward = new HolidayConfig { Enabled = true, Schedule = new[] { autumn, horror, newYear } };
        var reverse = new HolidayConfig { Enabled = true, Schedule = new[] { newYear, horror, autumn } };

        Assert.Equal(HolidayIds.NewYear, HolidayResolver.Resolve(octoberThird, forward));
        Assert.Equal(HolidayIds.NewYear, HolidayResolver.Resolve(octoberThird, reverse));
        Assert.Equal(HolidayIds.NewYear, HolidayResolver.Resolve(octoberThird, forward));

        HolidayDefinition autumnHigh = autumn with { Priority = 50 };
        HolidayDefinition horrorHigh = horror with { Priority = 50 };
        var autumnFirst = new HolidayConfig { Enabled = true, Schedule = new[] { autumnHigh, horrorHigh } };
        var horrorFirst = new HolidayConfig { Enabled = true, Schedule = new[] { horrorHigh, autumnHigh } };

        Assert.Equal(HolidayIds.Autumn, HolidayResolver.Resolve(octoberThird, autumnFirst));
        Assert.Equal(HolidayIds.Horror, HolidayResolver.Resolve(octoberThird, horrorFirst));
        Assert.Equal(HolidayIds.Autumn, HolidayResolver.Resolve(octoberThird, autumnFirst));
    }

    [Fact]
    public void Resolve_InvalidAndUnknownDefinitions_AreSkipped()
    {
        var christmas = new DateOnly(2026, 12, 25);
        HolidayDefinition validNewYear = HolidayCalendar.Builtin[0] with { FromMonth = 12, FromDay = 24, ToMonth = 12, ToDay = 26 };

        HolidayDefinition unknownHighPriority = validNewYear with { Id = "mystery-festival", Priority = 999 };
        HolidayDefinition brokenDate = validNewYear with { FromMonth = 2, FromDay = 30, Priority = 999 };
        HolidayDefinition brokenName = validNewYear with { DisplayName = " ", Priority = 999 };
        HolidayDefinition wrongCase = validNewYear with { Id = "NewYear", Priority = 999 };

        var onlyBroken = new HolidayConfig
        {
            Enabled = true,
            Schedule = new[] { unknownHighPriority, brokenDate, brokenName, wrongCase },
        };
        Assert.Equal(HolidayIds.None, HolidayResolver.Resolve(christmas, onlyBroken));

        var mixed = new HolidayConfig
        {
            Enabled = true,
            Schedule = new[] { unknownHighPriority, brokenDate, validNewYear, brokenName, wrongCase },
        };
        Assert.Equal(HolidayIds.NewYear, HolidayResolver.Resolve(christmas, mixed));
        Assert.Null(HolidayResolver.ResolveDefinition(new DateOnly(2026, 12, 27), mixed));
    }

    [Fact]
    public void ResolveDefinition_AndContext_CarryDefinitionHints()
    {
        var date = new DateOnly(2026, 12, 31);
        HolidayDefinition? definition = HolidayResolver.ResolveDefinition(date, HolidayConfig.BuiltinEnabled);
        Assert.NotNull(definition);
        Assert.Equal(HolidayIds.NewYear, definition!.Id);
        Assert.Equal("newyear", definition.ThemeId);

        HolidayContext context = HolidayContext.Resolve(date, HolidayConfig.BuiltinEnabled);
        Assert.True(context.IsActive);
        Assert.False(context.IsNone);
        Assert.Equal(HolidayIds.NewYear, context.HolidayId);
        Assert.NotNull(context.Definition);
        Assert.Equal(HolidayIds.NewYear, context.Definition!.Id);

        HolidayContext none = HolidayContext.Resolve(new DateOnly(2026, 6, 15), HolidayConfig.BuiltinEnabled);
        Assert.True(none.IsNone);
        Assert.False(none.IsActive);
        Assert.Equal(HolidayIds.None, none.HolidayId);
        Assert.Null(none.Definition);
        Assert.Same(HolidayContext.None, HolidayContext.FromId("mystery-festival"));
        Assert.Equal(HolidayIds.Autumn, HolidayContext.FromId("AUTUMN").HolidayId);
    }

    [Fact]
    public void Resolve_DateTimeKindAndTimeOfDay_AreIgnored()
    {
        var utc = new DateTime(2026, 12, 31, 23, 59, 59, DateTimeKind.Utc);
        var local = new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Local);
        var unspecified = new DateTime(2026, 12, 31, 12, 30, 0, DateTimeKind.Unspecified);
        var nextYearUtc = new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        Assert.Equal(HolidayIds.NewYear, HolidayResolver.Resolve(utc, HolidayConfig.BuiltinEnabled));
        Assert.Equal(HolidayIds.NewYear, HolidayResolver.Resolve(local, HolidayConfig.BuiltinEnabled));
        Assert.Equal(HolidayIds.NewYear, HolidayResolver.Resolve(unspecified, HolidayConfig.BuiltinEnabled));
        Assert.Equal(HolidayIds.NewYear, HolidayResolver.Resolve(nextYearUtc, HolidayConfig.BuiltinEnabled));
        Assert.Equal(
            HolidayResolver.Resolve(new DateOnly(2026, 12, 31), HolidayConfig.BuiltinEnabled),
            HolidayResolver.Resolve(utc, HolidayConfig.BuiltinEnabled));
    }

    [Fact]
    public void Resolve_DateProvider_InjectionDrivesResult()
    {
        var provider = new FixedHolidayDateProvider(new DateOnly(2026, 12, 31));
        Assert.Equal(new DateOnly(2026, 12, 31), provider.UtcDate);
        Assert.Equal(HolidayIds.NewYear, HolidayResolver.Resolve(provider, HolidayConfig.BuiltinEnabled));

        var dateTimeProvider = new FixedHolidayDateProvider(new DateTime(2026, 10, 31, 18, 0, 0, DateTimeKind.Utc));
        Assert.Equal(new DateOnly(2026, 10, 31), dateTimeProvider.UtcDate);
        Assert.Equal(HolidayIds.Horror, HolidayResolver.Resolve(dateTimeProvider, HolidayConfig.BuiltinEnabled));
        Assert.Equal(HolidayIds.Horror, HolidayContext.Resolve(dateTimeProvider, HolidayConfig.BuiltinEnabled).HolidayId);

        var quietProvider = new FixedHolidayDateProvider(new DateOnly(2027, 1, 11));
        Assert.Equal(HolidayIds.None, HolidayResolver.Resolve(quietProvider, HolidayConfig.BuiltinEnabled));
        Assert.Equal(HolidayIds.None, HolidayResolver.Resolve(quietProvider, null));

        Assert.Throws<ArgumentNullException>(() => HolidayResolver.Resolve((IHolidayDateProvider)null!, HolidayConfig.BuiltinEnabled));
        Assert.Throws<ArgumentNullException>(() => HolidayResolver.ResolveDefinition((IHolidayDateProvider)null!, HolidayConfig.BuiltinEnabled));
    }

    [Fact]
    public void Resolve_IsIndependentOfCurrentCulture()
    {
        string[] cultures = { "ru-RU", "en-US", "fa-IR" };
        List<string> expected = new();
        foreach (object[] row in BoundaryCases())
        {
            var date = new DateOnly((int)row[0], (int)row[1], (int)row[2]);
            expected.Add(HolidayResolver.Resolve(date, HolidayConfig.BuiltinEnabled));
        }

        foreach (string culture in cultures)
        {
            HolidayTestKit.RunUnderCulture(culture, () =>
            {
                int cursor = 0;
                foreach (object[] row in BoundaryCases())
                {
                    var date = new DateOnly((int)row[0], (int)row[1], (int)row[2]);
                    Assert.Equal(expected[cursor++], HolidayResolver.Resolve(date, HolidayConfig.BuiltinEnabled));
                    Assert.Equal(expected[cursor - 1], HolidayResolver.ResolveMonthDay(date.Month, date.Day, HolidayConfig.BuiltinEnabled));
                }

                Assert.Equal(HolidayIds.NewYear, HolidayCalendar.NormalizeOrNone(" NEWYEAR "));
                Assert.Equal(HolidayIds.None, HolidayCalendar.NormalizeOrNone("mystery-festival"));
                Assert.False(HolidayCalendar.IsValidMonthDay(2, 30));
                Assert.True(HolidayCalendar.IsValidMonthDay(2, 29));
            });
        }
    }

    [Fact]
    public void CoreHolidaySources_DoNotReadSystemClockOrNondeterministicApis()
    {
        string repoRoot = FindRepoRoot();
        string directory = Path.Combine(repoRoot, "src", "Core", "Holidays");
        string[] files = Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories);
        Assert.NotEmpty(files);

        string[] forbiddenTokens =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTime.Today",
            "System.Random",
            "Guid.NewGuid",
            "Godot",
            "Environment.TickCount",
        };

        foreach (string file in files)
        {
            string source = File.ReadAllText(file);
            foreach (string token in forbiddenTokens)
            {
                Assert.False(
                    source.Contains(token, StringComparison.Ordinal),
                    $"Файл {Path.GetFileName(file)} не должен содержать {token}.");
            }
        }
    }

    private static HolidayConfig WithDisabled(params string[] disabledIds)
        => new()
        {
            Enabled = true,
            Schedule = HolidayCalendar.CreateBuiltinSchedule(),
            DisabledIds = disabledIds,
        };

    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "src", "Core", "Holidays")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Не найден корень репозитория с src/Core/Holidays.");
    }
}
