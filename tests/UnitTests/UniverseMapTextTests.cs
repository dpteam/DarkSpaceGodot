using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using DarkSpace.Core.Data;
using DarkSpace.Core.UniverseMap;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты форматирования карты мироздания: дистанции, ETA, топливо, риск, причины и маршрут.</summary>
public sealed class UniverseMapTextTests
{
    private const ulong Seed = 0x51A7UL;

    [Fact]
    public void Distance_UsesHumanScaleSuffixes()
    {
        Assert.Equal("0 св. лет", UniverseMapText.Distance(0.0));
        Assert.Equal("0 св. лет", UniverseMapText.Distance(-5.0));
        Assert.Equal("0 св. лет", UniverseMapText.Distance(double.NaN));
        Assert.Equal("0.83 св. лет", UniverseMapText.Distance(0.83));
        Assert.Equal("9.5 св. лет", UniverseMapText.Distance(9.5));
        Assert.Equal("12 св. лет", UniverseMapText.Distance(12.0));
        Assert.Equal("12.5 св. лет", UniverseMapText.Distance(12.5));
        Assert.Equal("999 св. лет", UniverseMapText.Distance(999.0));
        Assert.Equal("1.5 тыс. св. лет", UniverseMapText.Distance(1_500.0));
        Assert.Equal("2.5 млн св. лет", UniverseMapText.Distance(2_500_000.0));
    }

    [Fact]
    public void Eta_SplitsSecondsMinutesHoursDays()
    {
        Assert.Equal("0 с", UniverseMapText.Eta(0.0));
        Assert.Equal("45 с", UniverseMapText.Eta(45.0));
        Assert.Equal("3 мин 20 с", UniverseMapText.Eta(200.0));
        Assert.Equal("1 ч 05 мин", UniverseMapText.Eta(3_900.0));
        Assert.Equal("1 сут 1 ч", UniverseMapText.Eta(90_000.0));
        Assert.Equal("0 с", UniverseMapText.Eta(double.NaN));
        Assert.Equal("0 с", UniverseMapText.Eta(-10.0));
    }

    [Fact]
    public void FuelAndRisk_AreClampedAndInvariant()
    {
        Assert.Equal("12 ед.", UniverseMapText.Fuel(12.0));
        Assert.Equal("0 ед.", UniverseMapText.Fuel(-1.0));
        Assert.Equal("1000 ед.", UniverseMapText.Fuel(1_000.2));
        Assert.Equal("4.23%", UniverseMapText.Risk(0.0423));
        Assert.Equal("100%", UniverseMapText.Risk(1.5));
        Assert.Equal("0%", UniverseMapText.Risk(double.NaN));
    }

    [Fact]
    public void LevelAndKind_HaveRussianNames_AndRejectUnknown()
    {
        Assert.Equal("вселенная", UniverseMapText.Level(UniverseMapLevel.Universe));
        Assert.Equal("скопления", UniverseMapText.Level(UniverseMapLevel.Clusters));
        Assert.Equal("местные группы", UniverseMapText.Level(UniverseMapLevel.LocalGroup));
        Assert.Equal("галактики", UniverseMapText.Level(UniverseMapLevel.Galaxy));
        Assert.Equal("окрестности звёзд", UniverseMapText.Level(UniverseMapLevel.LocalStars));
        Assert.Equal("системы", UniverseMapText.Level(UniverseMapLevel.System));
        Assert.Throws<ArgumentOutOfRangeException>(() => UniverseMapText.Level((UniverseMapLevel)99));

        Assert.Equal("вселенная", UniverseMapText.Kind(UniverseNodeKind.Universe));
        Assert.Equal("скопление", UniverseMapText.Kind(UniverseNodeKind.Cluster));
        Assert.Equal("местная группа", UniverseMapText.Kind(UniverseNodeKind.LocalGroup));
        Assert.Equal("галактика", UniverseMapText.Kind(UniverseNodeKind.Galaxy));
        Assert.Equal("окрестности звезды", UniverseMapText.Kind(UniverseNodeKind.LocalStars));
        Assert.Equal("звезда", UniverseMapText.Kind(UniverseNodeKind.Star));
        Assert.Throws<ArgumentOutOfRangeException>(() => UniverseMapText.Kind((UniverseNodeKind)99));

        Assert.Equal("локальный переход", UniverseMapText.LegKind(UniverseRouteLegKind.LocalStar));
        Assert.Equal("межзвёздный", UniverseMapText.LegKind(UniverseRouteLegKind.Interstellar));
        Assert.Equal("иерархический", UniverseMapText.LegKind(UniverseRouteLegKind.Hierarchy));
    }

    [Fact]
    public void Denial_HasShortRussianReasons()
    {
        foreach (RouteDenialReason reason in Enum.GetValues<RouteDenialReason>())
        {
            string text = UniverseMapText.Denial(reason);
            Assert.False(string.IsNullOrWhiteSpace(text));
        }

        Assert.Equal("не хватает топлива", UniverseMapText.Denial(RouteDenialReason.FuelInsufficient));
        Assert.Equal("нужна технология выше", UniverseMapText.Denial(RouteDenialReason.TechLocked));
        Assert.Throws<ArgumentOutOfRangeException>(() => UniverseMapText.Denial((RouteDenialReason)99));
    }

    [Fact]
    public void Status_MarksReachableAndDeniedDestinations()
    {
        var ok = new UniverseDestinationStatus(
            "u/a", "Звезда", UniverseMapLevel.System, 12.0, true, RouteDenialReason.None, 150.0, 12.0, "Маршрут построен.");
        Assert.StartsWith("✓", UniverseMapText.Status(ok), StringComparison.Ordinal);
        Assert.Contains("12 св. лет", UniverseMapText.Status(ok), StringComparison.Ordinal);
        Assert.Contains("2 мин 30 с", UniverseMapText.Status(ok), StringComparison.Ordinal);
        Assert.Equal("✓ «Звезда» · 12 св. лет · 2 мин 30 с", UniverseMapText.TargetLine(ok));

        var denied = new UniverseDestinationStatus(
            "u/b", "Далеко", UniverseMapLevel.Galaxy, 400.0, false, RouteDenialReason.FuelInsufficient, 0.0, 0.0, "…");
        Assert.Equal("× не хватает топлива", UniverseMapText.Status(denied));
        Assert.Equal("× «Далеко» · не хватает топлива", UniverseMapText.TargetLine(denied));
        Assert.Throws<ArgumentNullException>(() => UniverseMapText.Status(null!));
        Assert.Throws<ArgumentNullException>(() => UniverseMapText.TargetLine(null!));
    }

    [Fact]
    public void DescribePlan_ReportsFeasibleNeighborStar()
    {
        UniverseMap map = new(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        UniverseNode host = map.GetChildren(galaxy)[0];
        UniverseNode bubble = map.GetChildren(host)[0];
        UniverseNode neighbor = map.GetChildren(bubble)[0];

        UniverseRoutePlan plan = UniverseRoutePlanner.Plan(map, host.Id, neighbor.Id, TravelCapabilityCatalog.Starter);
        Assert.True(plan.IsFeasible, plan.Message);

        UniverseRouteSummary summary = UniverseMapText.DescribePlan(plan);
        Assert.True(summary.IsFeasible);
        Assert.Empty(summary.Reason);
        Assert.StartsWith("МОЖНО:", summary.Headline, StringComparison.Ordinal);
        Assert.NotEmpty(summary.Details);
        Assert.Contains(summary.Details, line => line.StartsWith("риск: ", StringComparison.Ordinal));
        Assert.Contains(summary.Details, line => line.StartsWith("1. ", StringComparison.Ordinal));
    }

    [Fact]
    public void DescribePlan_ReportsFuelDenialInsideGalaxy()
    {
        UniverseMap map = new(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        IReadOnlyList<UniverseNode> systems = map.GetChildren(galaxy);
        UniverseNode host = systems[0];
        UniverseNode far = systems[^1];

        UniverseRoutePlan plan = UniverseRoutePlanner.Plan(map, host.Id, far.Id, TravelCapabilityCatalog.Starter);
        Assert.True(plan.IsDenied, plan.Message);
        Assert.Equal(RouteDenialReason.FuelInsufficient, plan.DenialReason);

        UniverseRouteSummary summary = UniverseMapText.DescribePlan(plan);
        Assert.False(summary.IsFeasible);
        Assert.Equal("НЕЛЬЗЯ: не хватает топлива", summary.Headline);
        Assert.Equal("не хватает топлива", summary.Reason);
        Assert.Contains(summary.Details, line => line.StartsWith("технология: ", StringComparison.Ordinal));
    }

    [Fact]
    public void DescribePlan_ReportsTechLockForIntergalacticRoute()
    {
        UniverseMap map = new(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        UniverseNode otherGalaxy = map.GetGalaxy(1)!;
        UniverseNode host = map.GetChildren(galaxy)[0];
        UniverseNode target = map.GetChildren(otherGalaxy)[0];

        UniverseRoutePlan plan = UniverseRoutePlanner.Plan(map, host.Id, target.Id, TravelCapabilityCatalog.Starter);
        Assert.Equal(RouteDenialReason.TechLocked, plan.DenialReason);
        Assert.Equal("нужна технология выше", UniverseMapText.DescribePlan(plan).Reason);

        UniverseRoutePlan hacked = UniverseRoutePlanner.Plan(
            map,
            host.Id,
            target.Id,
            TravelCapabilityCatalog.PhysicsHack);
        Assert.True(hacked.IsFeasible, hacked.Message);
        Assert.True(UniverseMapText.DescribePlan(hacked).IsFeasible);
    }

    [Fact]
    public void NumberAndCoordinates_AreInvariant()
    {
        Assert.Equal("1.5", UniverseMapText.Number(1.5, "0.##"));
        Assert.Equal("X 12.3 · Y -4.5 · Z 0", UniverseMapText.Coordinates(new Vector3D(12.34, -4.5, 0.0)));
    }

    [Fact]
    public void Formatting_IgnoresSystemCulture()
    {
        CultureInfo previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("ru-RU");
            Assert.Equal("0.83 св. лет", UniverseMapText.Distance(0.83));
            Assert.Equal("4.2%", UniverseMapText.Risk(0.042));
            Assert.Equal("1.5 тыс. св. лет", UniverseMapText.Distance(1_500.0));
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }

        var points = new List<UniverseMapScreenPoint>();
        Assert.Equal(-1, UniverseMapHitTest.Pick(points, 1.0, 1.0));
    }

    [Fact]
    public void NavigatorAndText_Sources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string dir = System.IO.Path.Combine(root!, "src", "Core", "UniverseMap");
        string[] files = System.IO.Directory.GetFiles(dir, "*.cs");
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "System.Random",
            "new Random(",
            "Guid.NewGuid",
            "HashCode.Combine",
            "Godot",
            "Console.WriteLine",
        };

        foreach (string file in files)
        {
            string text = System.IO.File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }

        Assert.Contains(files, file => file.EndsWith("UniverseMapNavigator.cs", StringComparison.Ordinal));
        Assert.Contains(files, file => file.EndsWith("UniverseMapText.cs", StringComparison.Ordinal));
        Assert.Contains(files, file => file.EndsWith("UniverseMapProjection.cs", StringComparison.Ordinal));
        Assert.Contains(files, file => file.EndsWith("UniverseMapLayers.cs", StringComparison.Ordinal));
    }

    private static string? FindRepoRoot()
    {
        System.IO.DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}