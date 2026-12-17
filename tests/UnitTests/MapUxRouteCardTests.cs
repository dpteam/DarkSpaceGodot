using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Data;
using DarkSpace.Core.Generation;
using DarkSpace.Core.MapUx;
using DarkSpace.Core.UniverseMap;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты цепочки маршрута, карточки объекта, LOD-подписей, мини-карты, компаса и справки.</summary>
public sealed class MapUxRouteCardTests
{
    private const ulong Seed = 0x51A7UL;

    [Fact]
    public void Route_SanitizeWaypoints_DropsInvalidAndConsecutiveDuplicatesAndCaps()
    {
        IReadOnlyList<string> sanitized = MapUxRoutePlanner.SanitizeWaypoints(new[]
        {
            "u", "u", "не id", null, "u/c0", "u/c0", "  u/c0  ", "u",
        });
        Assert.Equal(new[] { "u", "u/c0", "u" }, sanitized);

        var many = new List<string?>();
        for (int i = 0; i < 12; i++)
        {
            many.Add("u/c0/g0/x0/s" + i);
        }

        IReadOnlyList<string> capped = MapUxRoutePlanner.SanitizeWaypoints(many);
        Assert.Equal(MapUxRoutePlanner.MaxWaypoints, capped.Count);
        Assert.Empty(MapUxRoutePlanner.SanitizeWaypoints(null));
        Assert.Empty(MapUxRoutePlanner.SanitizeWaypoints(Array.Empty<string?>()));
    }

    [Fact]
    public void Route_EmptyWaypoints_ReportsFriendlyEmptyState()
    {
        var map = new UniverseMap(Seed);
        UniverseNode home = map.GetSystem(0, 0)!;
        MapUxRouteResult result = MapUxRoutePlanner.Plan(map, home.Id, Array.Empty<string>(), TravelCapabilityCatalog.Starter);
        Assert.True(result.IsEmpty);
        Assert.False(result.IsFeasible);
        Assert.Equal(RouteDenialReason.None, result.DenialReason);
        Assert.Equal(-1, result.FailedStepIndex);
        Assert.Empty(result.Steps);
        Assert.Equal(0.0, result.DistanceLy, 9);
        Assert.Equal(0, result.JumpCount);
        Assert.Contains("не задан", result.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>(() => MapUxRoutePlanner.Plan(null!, home.Id, Array.Empty<string>(), TravelCapabilityCatalog.Starter));
    }

    [Fact]
    public void Route_SingleFeasibleNeighbor_MatchesSinglePlan()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        UniverseNode host = map.GetChildren(galaxy)[0];
        UniverseNode bubble = map.GetChildren(host)[0];
        UniverseNode neighbor = map.GetChildren(bubble)[0];
        UniverseRoutePlan direct = UniverseRoutePlanner.Plan(map, host.Id, neighbor.Id, TravelCapabilityCatalog.Starter);

        MapUxRouteResult result = MapUxRoutePlanner.Plan(
            map,
            host.Id,
            new[] { neighbor.Id, neighbor.Id },
            TravelCapabilityCatalog.Starter);

        Assert.True(result.IsFeasible, result.Message);
        Assert.False(result.IsEmpty);
        Assert.Single(result.WaypointIds);
        Assert.Single(result.Steps);
        Assert.Equal(-1, result.FailedStepIndex);
        Assert.Equal(RouteDenialReason.None, result.DenialReason);
        Assert.True(result.Steps[0].IsFeasible);
        Assert.Equal(host.Id, result.Steps[0].FromId);
        Assert.Equal(neighbor.Id, result.Steps[0].ToId);
        Assert.Equal(host.Name, result.Steps[0].FromName);
        Assert.Equal(neighbor.Name, result.Steps[0].ToName);
        Assert.Equal(direct.Route!.DistanceLy, result.DistanceLy, 9);
        Assert.Equal(direct.Route.EtaSeconds, result.EtaSeconds, 9);
        Assert.Equal(direct.Route.FuelCost, result.FuelCost, 9);
        Assert.Equal(direct.Route.Risk, result.Risk, 9);
        Assert.Equal(direct.Route.JumpCount, result.JumpCount);
        Assert.StartsWith("маршрут:", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Route_MultiWaypoint_SumsLegsAndCombinesRisk()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        UniverseNode host = map.GetChildren(galaxy)[0];
        UniverseNode bubble = map.GetChildren(host)[0];
        IReadOnlyList<UniverseNode> neighbors = map.GetChildren(bubble);
        UniverseNode first = neighbors[0];
        UniverseNode second = neighbors[1];

        UniverseRoutePlan leg1 = UniverseRoutePlanner.Plan(map, host.Id, first.Id, TravelCapabilityCatalog.Starter);
        UniverseRoutePlan leg2 = UniverseRoutePlanner.Plan(map, first.Id, second.Id, TravelCapabilityCatalog.Starter);
        Assert.True(leg1.IsFeasible, leg1.Message);
        Assert.True(leg2.IsFeasible, leg2.Message);

        MapUxRouteResult result = MapUxRoutePlanner.Plan(
            map,
            host.Id,
            new[] { first.Id, second.Id },
            TravelCapabilityCatalog.Starter);

        Assert.True(result.IsFeasible, result.Message);
        Assert.Equal(2, result.WaypointIds.Count);
        Assert.Equal(2, result.Steps.Count);
        Assert.Equal(leg1.Route!.DistanceLy + leg2.Route!.DistanceLy, result.DistanceLy, 9);
        Assert.Equal(leg1.Route.EtaSeconds + leg2.Route.EtaSeconds, result.EtaSeconds, 9);
        Assert.Equal(leg1.Route.FuelCost + leg2.Route.FuelCost, result.FuelCost, 9);
        Assert.Equal(leg1.Route.JumpCount + leg2.Route.JumpCount, result.JumpCount);
        double expectedRisk = 1.0 - ((1.0 - leg1.Route.Risk) * (1.0 - leg2.Route.Risk));
        Assert.Equal(expectedRisk, result.Risk, 9);
        Assert.Equal(second.Id, result.Steps[1].ToId);
        Assert.Equal(first.Id, result.Steps[1].FromId);
        Assert.Contains("2 точк.", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Route_Failure_ReportsFailedStepAndKeepsFeasibleTotals()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        UniverseNode host = map.GetChildren(galaxy)[0];
        IReadOnlyList<UniverseNode> systems = map.GetChildren(galaxy);
        UniverseNode far = systems[^1];
        UniverseNode bubble = map.GetChildren(host)[0];
        UniverseNode neighbor = map.GetChildren(bubble)[0];

        MapUxRouteResult direct = MapUxRoutePlanner.Plan(map, host.Id, new[] { far.Id }, TravelCapabilityCatalog.Starter);
        Assert.False(direct.IsFeasible);
        Assert.Equal(0, direct.FailedStepIndex);
        Assert.Equal(RouteDenialReason.FuelInsufficient, direct.DenialReason);
        Assert.Equal(0.0, direct.DistanceLy, 9);
        Assert.Contains("участок 1", direct.Message, StringComparison.Ordinal);
        Assert.Contains("не хватает топлива", direct.Message, StringComparison.Ordinal);
        Assert.Contains("бак", direct.Message, StringComparison.Ordinal);

        MapUxRouteResult chain = MapUxRoutePlanner.Plan(
            map,
            host.Id,
            new[] { neighbor.Id, far.Id },
            TravelCapabilityCatalog.Starter);
        Assert.False(chain.IsFeasible);
        Assert.Equal(1, chain.FailedStepIndex);
        Assert.Equal(2, chain.Steps.Count);
        Assert.True(chain.Steps[0].IsFeasible);
        Assert.False(chain.Steps[1].IsFeasible);
        Assert.Equal(chain.Steps[1].Plan.DenialReason, chain.DenialReason);
        Assert.Equal(chain.Steps[0].Plan.Route!.DistanceLy, chain.DistanceLy, 9);
        Assert.Equal(chain.Steps[0].Plan.Route!.EtaSeconds, chain.EtaSeconds, 9);
        Assert.Contains("участок 2", chain.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Route_UnknownWaypoint_IsDeniedWithReason()
    {
        var map = new UniverseMap(Seed);
        UniverseNode host = map.GetSystem(0, 0)!;
        MapUxRouteResult result = MapUxRoutePlanner.Plan(
            map,
            host.Id,
            new[] { "u/c0/g0/x0/s9999" },
            TravelCapabilityCatalog.Starter);
        Assert.False(result.IsFeasible);
        Assert.False(result.IsEmpty);
        Assert.Equal(0, result.FailedStepIndex);
        Assert.Equal(RouteDenialReason.UnknownNode, result.DenialReason);
        Assert.Single(result.Steps);
        Assert.Equal("u/c0/g0/x0/s9999", result.Steps[0].ToId);
        Assert.Contains("узел не найден", result.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Route_TryAddWaypoint_EnforcesLimitAndDuplicates()
    {
        var waypoints = new List<string>();
        Assert.False(MapUxRoutePlanner.TryAddWaypoint(waypoints, null));
        Assert.False(MapUxRoutePlanner.TryAddWaypoint(waypoints, "bad id"));
        Assert.True(MapUxRoutePlanner.TryAddWaypoint(waypoints, "u/c0"));
        Assert.False(MapUxRoutePlanner.TryAddWaypoint(waypoints, "u/c0"));
        for (int i = 1; i < MapUxRoutePlanner.MaxWaypoints; i++)
        {
            Assert.True(MapUxRoutePlanner.TryAddWaypoint(waypoints, "u/c0/g" + i));
        }

        Assert.Equal(MapUxRoutePlanner.MaxWaypoints, waypoints.Count);
        Assert.False(MapUxRoutePlanner.TryAddWaypoint(waypoints, "u/c0/g99"));
        Assert.Throws<ArgumentNullException>(() => MapUxRoutePlanner.TryAddWaypoint(null!, "u"));
    }

    [Fact]
    public void Card_Unknown_HidesNameBehindQuestionMarks()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        MapUxCard card = MapUxCardBuilder.Build(new MapUxCardInput
        {
            Node = galaxy,
            DistanceToFocusLy = 123.0,
            DistanceToHomeLy = 456.0,
            IsKnown = false,
        });

        Assert.Equal("???", card.Title);
        Assert.False(card.IsKnown);
        Assert.Equal(MapUxDangerLevel.Unknown, card.Danger);
        Assert.Single(card.Sections);
        Assert.Equal("ОБЪЕКТ", card.Sections[0].Title);
        Assert.Contains(card.Sections[0].Lines, line => line.Label == "статус" && line.Value == "не исследовано");
        Assert.DoesNotContain(card.Sections.SelectMany(section => section.Lines), line => line.Value.Contains(galaxy.Name, StringComparison.Ordinal));

        MapUxCard empty = MapUxCardBuilder.Build(new MapUxCardInput { Node = galaxy, IsKnown = true });
        Assert.Equal(galaxy.Name, empty.Title);
        Assert.Contains(empty.Sections, section => section.Title == "ОБЪЕКТ");
        Assert.Contains(empty.Sections[0].Lines, line => line.Label == "опасность");
        Assert.Throws<ArgumentNullException>(() => MapUxCardBuilder.Build(null!));
    }

    [Fact]
    public void Card_Star_ShowsClassStationFactionEconomyBookmarkAndHome()
    {
        var map = new UniverseMap(Seed);
        UniverseNode system = map.GetSystem(0, 0)!;
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(Seed, 0);
        StarSystemData data = StarSystemGenerator.GenerateSystem(galaxy, 0);
        MapUxCard card = MapUxCardBuilder.Build(new MapUxCardInput
        {
            Node = system,
            DistanceToFocusLy = 0.0,
            DistanceToHomeLy = 0.0,
            IsHome = true,
            Breadcrumb = "Вселенная / группа / галактика / «" + system.Name + "»",
            Bookmark = new MapUxBookmarkEntry { NodeId = system.Id, Label = "Дом", Kind = MapUxBookmarkKind.Interesting },
            System = data,
        });

        Assert.Equal(system.Name, card.Title);
        Assert.Equal("звезда · системы", card.Subtitle);
        Assert.True(card.IsKnown);
        Assert.Equal(MapUxDangerLevel.Low, card.Danger);
        MapUxCardSection objectSection = card.Sections[0];
        Assert.Equal("ОБЪЕКТ", objectSection.Title);
        Assert.Contains(objectSection.Lines, line => line.Label == "статус" && line.Value == "ЗДЕСЬ КОРАБЛЬ");
        Assert.Contains(objectSection.Lines, line => line.Label == "закладка" && line.Value.Contains("интересно", StringComparison.Ordinal));
        Assert.Contains(objectSection.Lines, line => line.Label == "опасность" && line.Value == "низкая");
        Assert.Contains(objectSection.Lines, line => line.Label == "путь" && line.Value.Contains("Вселенная", StringComparison.Ordinal));

        MapUxCardSection details = card.Sections.First(section => section.Title == "СИСТЕМА");
        Assert.Contains(details.Lines, line => line.Label == "класс" && line.Value.Contains("планет: " + data.PlanetCount, StringComparison.Ordinal));
        Assert.Contains(details.Lines, line => line.Label == "станция" && line.Value == (data.HasStation ? "есть" : "нет"));
        Assert.Contains(details.Lines, line => line.Label == "фракция" && line.Value == MapUxText.FactionLabel(data.ControllingFaction));
        Assert.Contains(details.Lines, line => line.Label == "экономика" && line.Value == MapUxText.EconomyLabel(data.Economy));
    }

    [Fact]
    public void Card_GalaxyAndSpecialStars_DeriveDangerFromKnownData()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxyNode = map.GetGalaxy(0)!;
        GalaxyData galaxy = GalaxyGenerator.GenerateGalaxy(Seed, 0);
        MapUxCard card = MapUxCardBuilder.Build(new MapUxCardInput
        {
            Node = galaxyNode,
            DistanceToHomeLy = 500.0,
            Galaxy = galaxy,
        });
        Assert.Equal(galaxy.HasCentralBlackHole ? MapUxDangerLevel.High : MapUxDangerLevel.Low, card.Danger);
        MapUxCardSection details = card.Sections.First(section => section.Title == "СИСТЕМА");
        Assert.Contains(details.Lines, line => line.Label == "ЧД в ядре" && line.Value == (galaxy.HasCentralBlackHole ? "да" : "нет"));
        Assert.Contains(details.Lines, line => line.Label == "систем" && line.Value.Contains(galaxy.StarCount.ToString(), StringComparison.Ordinal));

        Assert.Equal(MapUxDangerLevel.Extreme, MapUxCardBuilder.EvaluateDanger(SyntheticStar("u/bh", SpectralClass.BlackHole), null));
        Assert.Equal(MapUxDangerLevel.High, MapUxCardBuilder.EvaluateDanger(SyntheticStar("u/ns", SpectralClass.NeutronStar), null));
        Assert.Equal(MapUxDangerLevel.Moderate, MapUxCardBuilder.EvaluateDanger(SyntheticStar("u/bin", SpectralClass.Binary), null));
        Assert.Equal(MapUxDangerLevel.Low, MapUxCardBuilder.EvaluateDanger(SyntheticStar("u/g", SpectralClass.G), null));
        Assert.Equal(MapUxDangerLevel.High, MapUxCardBuilder.EvaluateDanger(galaxyNode, galaxy with { HasCentralBlackHole = true }));
        Assert.Equal(MapUxDangerLevel.Unknown, MapUxCardBuilder.EvaluateDanger(galaxyNode, null));

        UniverseNode cluster = map.GetChildren(map.Root)[0];
        MapUxCard clusterCard = MapUxCardBuilder.Build(new MapUxCardInput { Node = cluster });
        Assert.Contains(clusterCard.Sections.First(s => s.Title == "СИСТЕМА").Lines, line => line.Label == "радиус");
    }

    [Fact]
    public void Card_RouteSection_ShowsFeasibleDeniedAndEmptyStates()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        IReadOnlyList<UniverseNode> systems = map.GetChildren(galaxy);
        UniverseNode host = systems[0];
        UniverseNode far = systems[^1];
        UniverseNode bubble = map.GetChildren(host)[0];
        UniverseNode neighbor = map.GetChildren(bubble)[0];

        MapUxRouteResult ok = MapUxRoutePlanner.Plan(map, host.Id, new[] { neighbor.Id }, TravelCapabilityCatalog.Starter);
        MapUxCard okCard = MapUxCardBuilder.Build(new MapUxCardInput { Node = neighbor, Route = ok });
        MapUxCardSection okSection = okCard.Sections.First(s => s.Title == "МАРШРУТ");
        Assert.Contains(okSection.Lines, line => line.Label == "можно" && line.Tone == MapUxCardTone.Good);
        Assert.Contains(okSection.Lines, line => line.Label == "1." && line.Value.Contains("✓", StringComparison.Ordinal));

        MapUxRouteResult denied = MapUxRoutePlanner.Plan(map, host.Id, new[] { far.Id }, TravelCapabilityCatalog.Starter);
        MapUxCard deniedCard = MapUxCardBuilder.Build(new MapUxCardInput { Node = far, Route = denied });
        MapUxCardSection deniedSection = deniedCard.Sections.First(s => s.Title == "МАРШРУТ");
        Assert.Contains(deniedSection.Lines, line => line.Label == "нельзя" && line.Tone == MapUxCardTone.Danger);
        Assert.Contains(deniedSection.Lines, line => line.Label == "совет" && line.Value.Length > 0);

        MapUxRouteResult empty = MapUxRoutePlanner.Plan(map, host.Id, Array.Empty<string>(), TravelCapabilityCatalog.Starter);
        MapUxCard emptyCard = MapUxCardBuilder.Build(new MapUxCardInput { Node = host, Route = empty });
        MapUxCardSection emptySection = emptyCard.Sections.First(s => s.Title == "МАРШРУТ");
        Assert.Contains(emptySection.Lines, line => line.Label == "маршрут" && line.Value.Contains("не задан", StringComparison.Ordinal));
    }

    [Fact]
    public void Labels_Place_RespectsPriorityCollisionBoundsAndLodLimits()
    {
        var bounds = new MapUxRect(0.0, 0.0, 200.0, 100.0);
        var requests = new List<MapUxLabelRequest>
        {
            new("u/low", 100.0, 50.0, 3.0, 40.0, 12.0, 10),
            new("u/high", 100.0, 50.0, 3.0, 40.0, 12.0, 100),
            new("u/off", 500.0, 50.0, 3.0, 40.0, 12.0, 200),
            new("u/wide", 50.0, 50.0, 3.0, 500.0, 12.0, 300),
            new("u/empty", 50.0, 50.0, 3.0, 0.0, 12.0, 300),
        };

        IReadOnlyList<MapUxLabelPlacement> placed = MapUxLabels.Place(requests, bounds, 2);
        Assert.Equal(2, placed.Count);
        Assert.Equal("u/high", placed[0].NodeId);
        Assert.True(placed[0].Priority >= MapUxLabels.ImportantPriority);
        Assert.All(placed, placement =>
        {
            Assert.InRange(placement.X, bounds.X, bounds.Right - placement.Width);
            Assert.InRange(placement.Y, bounds.Y, bounds.Bottom - placement.Height);
        });
        Assert.DoesNotContain(placed, p => p.NodeId is "u/off" or "u/wide" or "u/empty");

        // Порядок входа не влияет на результат.
        var reversed = requests.AsEnumerable().Reverse().ToList();
        IReadOnlyList<MapUxLabelPlacement> placedReversed = MapUxLabels.Place(reversed, bounds, 2);
        Assert.Equal(placed.Select(p => p.NodeId), placedReversed.Select(p => p.NodeId));

        // В тесной области вторая подпись не накладывается на первую.
        var tight = new MapUxRect(0.0, 0.0, 46.0, 12.0);
        var clash = new List<MapUxLabelRequest>
        {
            new("u/a", 23.0, 6.0, 1.0, 40.0, 12.0, 10),
            new("u/b", 23.0, 6.0, 1.0, 40.0, 12.0, 9),
        };
        IReadOnlyList<MapUxLabelPlacement> one = MapUxLabels.Place(clash, tight, 8);
        Assert.Single(one);
        Assert.Equal("u/a", one[0].NodeId);

        Assert.Empty(MapUxLabels.Place(requests, bounds, 0));
        Assert.Empty(MapUxLabels.Place(Array.Empty<MapUxLabelRequest>(), bounds));
        Assert.Throws<ArgumentNullException>(() => MapUxLabels.Place(null!, bounds));

        Assert.Equal(6, MapUxLabels.MaxLabelsForLevel(UniverseMapLevel.System));
        Assert.Equal(8, MapUxLabels.MaxLabelsForLevel(UniverseMapLevel.LocalStars));
        Assert.Equal(10, MapUxLabels.MaxLabelsForLevel(UniverseMapLevel.Galaxy));
        Assert.Equal(16, MapUxLabels.MaxLabelsForLevel(UniverseMapLevel.Universe));
        Assert.True(MapUxLabels.BasePriority(UniverseNodeKind.Universe) > MapUxLabels.BasePriority(UniverseNodeKind.Galaxy));
        Assert.True(MapUxLabels.BasePriority(UniverseNodeKind.Galaxy) > MapUxLabels.BasePriority(UniverseNodeKind.Star));
    }

    [Fact]
    public void MiniMap_Project_ClampsAndMapsCenterAndCorners()
    {
        var source = new MapUxRect(22.0, 54.0, 372.0, 372.0);
        var destination = new MapUxRect(28.0, 88.0, 64.0, 64.0);
        (double cx, double cy) = MapUxMiniMap.Project(208.0, 240.0, source, destination);
        Assert.Equal(60.0, cx, 6);
        Assert.Equal(120.0, cy, 6);

        (double lx, double ly) = MapUxMiniMap.Project(0.0, 0.0, source, destination);
        Assert.Equal(destination.X, lx, 6);
        Assert.Equal(destination.Y, ly, 6);

        (double rx, double ry) = MapUxMiniMap.Project(999.0, 999.0, source, destination);
        Assert.Equal(destination.Right, rx, 6);
        Assert.Equal(destination.Bottom, ry, 6);

        (double unclampedX, _) = MapUxMiniMap.Project(source.Right + source.Width, source.Y, source, destination, clamp: false);
        Assert.True(unclampedX > destination.Right);
        (double emptyX, double emptyY) = MapUxMiniMap.Project(1.0, 1.0, new MapUxRect(0, 0, 0, 0), destination);
        Assert.Equal(destination.X, emptyX);
        Assert.Equal(destination.Y, emptyY);
    }

    [Fact]
    public void Compass_MapsEightDirectionsAndCenter()
    {
        Assert.Equal("•", MapUxCompass.DirectionGlyph(0.0, 0.0));
        Assert.Equal("•", MapUxCompass.DirectionGlyph(double.NaN, 1.0));
        Assert.Equal("→", MapUxCompass.DirectionGlyph(10.0, 0.0));
        Assert.Equal("↘", MapUxCompass.DirectionGlyph(10.0, 10.0));
        Assert.Equal("↓", MapUxCompass.DirectionGlyph(0.0, 10.0));
        Assert.Equal("↙", MapUxCompass.DirectionGlyph(-10.0, 10.0));
        Assert.Equal("←", MapUxCompass.DirectionGlyph(-10.0, 0.0));
        Assert.Equal("↖", MapUxCompass.DirectionGlyph(-10.0, -10.0));
        Assert.Equal("↑", MapUxCompass.DirectionGlyph(0.0, -10.0));
        Assert.Equal("↗", MapUxCompass.DirectionGlyph(10.0, -10.0));
    }

    [Fact]
    public void Hotkeys_CoverEveryAction_AndHintsAreBuiltForBothDevices()
    {
        foreach (MapUxAction action in Enum.GetValues<MapUxAction>())
        {
            MapUxHotkeyInfo? info = MapUxHotkeys.Find(action);
            Assert.NotNull(info);
            Assert.NotEmpty(info!.Keys);
            Assert.NotEmpty(info.Pad);
            Assert.NotEmpty(info.Description);
            Assert.NotEmpty(info.Group);
            Assert.Equal(info.Keys, MapUxHotkeys.KeysFor(action));
            Assert.Equal(info.Pad, MapUxHotkeys.PadFor(action));
        }

        Assert.Null(MapUxHotkeys.Find((MapUxAction)999));
        Assert.Equal(MapUxHotkeys.Catalog.Count, MapUxHints.HelpRows().Count);
        Assert.Equal(MapUxHotkeys.Catalog.Count, MapUxHints.HelpRows(gamepad: true).Count);

        foreach (MapUxHintContext context in Enum.GetValues<MapUxHintContext>())
        {
            (string firstKb, string secondKb) = MapUxHints.Footer(context, gamepad: false);
            Assert.NotEmpty(firstKb);
            Assert.NotEmpty(secondKb);
            (string firstPad, string secondPad) = MapUxHints.Footer(context, gamepad: true);
            Assert.NotEmpty(firstPad);
            Assert.NotEmpty(secondPad);
            Assert.Contains("{", firstPad + secondPad, StringComparison.Ordinal);
        }
    }

    private static UniverseNode SyntheticStar(string id, SpectralClass spectral) => new(
        id,
        null,
        UniverseMapLevel.System,
        UniverseNodeKind.Star,
        "тестовая звезда",
        Vector3D.Zero,
        UniverseMapConfig.SystemRadiusLy,
        1UL,
        spectral,
        -1,
        -1,
        -1,
        -1,
        -1,
        0,
        false);
}
