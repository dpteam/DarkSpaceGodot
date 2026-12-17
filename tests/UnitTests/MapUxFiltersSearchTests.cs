using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using DarkSpace.Core.Data;
using DarkSpace.Core.MapUx;
using DarkSpace.Core.UniverseMap;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты фильтров/слоёв, поиска, закладок и JSON-настроек UX-карты мироздания.</summary>
public sealed class MapUxFiltersSearchTests
{
    private const ulong Seed = 0x51A7UL;

    [Fact]
    public void Filters_Catalog_HasHonestStubsAndDefaults()
    {
        Assert.Equal(13, MapUxFilters.Catalog.Count);
        Assert.Equal(MapUxFilters.Catalog.Count, MapUxFilters.Catalog.Select(info => info.Filter).Distinct().Count());
        foreach (MapUxFilterInfo info in MapUxFilters.Catalog)
        {
            Assert.NotEmpty(info.Title);
            Assert.NotEmpty(info.Note);
            Assert.Equal(info.HasData, MapUxFilters.HasData(info.Filter));
            Assert.Equal(info, MapUxFilters.Find(info.Filter));
        }

        Assert.False(MapUxFilters.Find(MapUxFilter.Planets)!.Value.HasData);
        Assert.False(MapUxFilters.Find(MapUxFilter.Poi)!.Value.HasData);
        Assert.False(MapUxFilters.Find(MapUxFilter.Secrets)!.Value.HasData);
        Assert.True(MapUxFilters.Find(MapUxFilter.Stars)!.Value.HasData);
        Assert.True(MapUxFilters.HasData(MapUxFilter.Stars | MapUxFilter.Routes));
        Assert.False(MapUxFilters.HasData(MapUxFilter.None));
        Assert.False(MapUxFilters.HasData(MapUxFilter.Stars | MapUxFilter.Poi));
        Assert.Null(MapUxFilters.Find(MapUxFilter.None));

        Assert.True(MapUxFilters.IsEnabled(MapUxFilters.Default, MapUxFilter.Stars));
        Assert.True(MapUxFilters.IsEnabled(MapUxFilters.Default, MapUxFilter.Routes));
        Assert.True(MapUxFilters.IsEnabled(MapUxFilters.Default, MapUxFilter.Labels));
        Assert.True(MapUxFilters.IsEnabled(MapUxFilters.Default, MapUxFilter.UnknownFog));
        Assert.Equal(MapUxFilter.None, MapUxFilters.Default & MapUxFilters.NoData);
        Assert.Equal(7, MapUxFilters.CountEnabled(MapUxFilters.Default));
    }

    [Fact]
    public void Filters_Toggle_ProtectsLastStructuralLayerAndStubs()
    {
        MapUxFilter mask = MapUxFilters.Default;
        mask = MapUxFilters.Toggle(mask, MapUxFilter.Routes);
        Assert.False(MapUxFilters.IsEnabled(mask, MapUxFilter.Routes));
        mask = MapUxFilters.Toggle(mask, MapUxFilter.Routes);
        Assert.True(MapUxFilters.IsEnabled(mask, MapUxFilter.Routes));

        mask = MapUxFilters.Toggle(mask, MapUxFilter.Stars);
        Assert.False(MapUxFilters.IsEnabled(mask, MapUxFilter.Stars));
        mask = MapUxFilters.Toggle(mask, MapUxFilter.Poi);
        Assert.False(MapUxFilters.IsEnabled(mask, MapUxFilter.Poi));
        Assert.Equal(mask, MapUxFilters.Toggle(mask, MapUxFilter.None));
        Assert.Equal(mask, MapUxFilters.Toggle(mask, MapUxFilter.Stars | MapUxFilter.Routes));

        mask = MapUxFilters.Toggle(mask, MapUxFilter.Galaxies);
        mask = MapUxFilters.Toggle(mask, MapUxFilter.LocalGroups);
        MapUxFilter beforeLast = mask;
        mask = MapUxFilters.Toggle(mask, MapUxFilter.Clusters);
        Assert.Equal(beforeLast, mask);
        Assert.NotEqual(MapUxFilter.None, mask & MapUxFilters.Structural);

        Assert.Equal(MapUxFilters.Structural, MapUxFilters.Sanitize(MapUxFilter.None));
        MapUxFilter sanitized = MapUxFilters.Sanitize(
            (MapUxFilter)(1 << 20) | MapUxFilter.Stars | MapUxFilter.Planets | MapUxFilter.Labels);
        Assert.Equal(MapUxFilter.Stars | MapUxFilter.Labels, sanitized);
    }

    [Fact]
    public void Filters_MapToLayersAndBack()
    {
        Assert.Equal(
            UniverseMapLayer.Universe | UniverseMapLayer.Clusters | UniverseMapLayer.LocalGroups
                | UniverseMapLayer.Galaxies | UniverseMapLayer.Stars,
            MapUxFilters.ToLayers(MapUxFilters.Default));

        MapUxFilter allWithData = MapUxFilters.Default | MapUxFilter.BlackHoles | MapUxFilter.Pulsars | MapUxFilter.Settlements;
        UniverseMapLayer layers = MapUxFilters.ToLayers(allWithData);
        Assert.True(UniverseMapLayers.IsEnabled(layers, UniverseMapLayer.BlackHoles));
        Assert.True(UniverseMapLayers.IsEnabled(layers, UniverseMapLayer.Pulsars));
        Assert.True(UniverseMapLayers.IsEnabled(layers, UniverseMapLayer.Settlements));

        MapUxFilter roundTrip = MapUxFilters.FromLayers(layers, MapUxFilter.Routes | MapUxFilter.Labels);
        Assert.Equal(allWithData & ~MapUxFilter.UnknownFog, roundTrip);
        Assert.True(MapUxFilters.IsEnabled(roundTrip, MapUxFilter.Routes));
        Assert.False(MapUxFilters.IsEnabled(roundTrip, MapUxFilter.UnknownFog));
        Assert.Equal(MapUxFilters.Structural, MapUxFilters.FromLayers(UniverseMapLayer.Universe, MapUxFilter.None));
    }

    [Fact]
    public void Preferences_Json_RoundTripAndCultureInvariant()
    {
        var prefs = new MapUxPreferences
        {
            WorldSeed = Seed,
            Filters = MapUxFilters.Default & ~MapUxFilter.Labels | MapUxFilter.BlackHoles,
            VisibleRadiusLy = 1500.5,
        };
        Assert.True(MapUxBookmarks.Set(prefs, "u/c0/g0/x0/s0", "Дом", MapUxBookmarkKind.Interesting));
        Assert.True(MapUxBookmarks.Set(prefs, "u/c0/g0/x0/s1", "Опасно!", MapUxBookmarkKind.Danger));

        CultureInfo previous = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("ru-RU");
            string json = prefs.ToJson();
            Assert.Contains("1500.5", json, StringComparison.Ordinal);
            Assert.Contains("\"filters\"", json, StringComparison.Ordinal);
            Assert.Contains("\"bookmarks\"", json, StringComparison.Ordinal);
            Assert.Equal(json, prefs.ToJson());

            MapUxPreferences parsed = MapUxPreferences.FromJson(json);
            MapUxPreferences normalized = parsed.Normalize(null, out MapUxPreferencesReport report);
            Assert.Equal(Seed, normalized.WorldSeed);
            Assert.Equal(prefs.Filters, normalized.Filters);
            Assert.Equal(1500.5, normalized.VisibleRadiusLy, 9);
            Assert.Equal(2, normalized.Bookmarks.Count);
            Assert.Equal("Дом", normalized.Bookmarks[0].Label);
            Assert.Equal(MapUxBookmarkKind.Interesting, normalized.Bookmarks[0].Kind);
            Assert.Equal(0, report.DroppedBookmarks);
            Assert.Equal(0, report.DuplicateBookmarks);
            Assert.False(report.SchemaClamped);
            Assert.False(report.FiltersSanitized);
            Assert.False(report.RadiusClamped);
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Preferences_Normalize_DropsBrokenDuplicatesAndClamps()
    {
        var prefs = new MapUxPreferences
        {
            SchemaVersion = 99,
            WorldSeed = Seed,
            Filters = (MapUxFilter)(1 << 30) | MapUxFilter.Poi,
            VisibleRadiusLy = double.NaN,
            Bookmarks = new List<MapUxBookmarkEntry>
            {
                new() { NodeId = "u/c0/g0/x0/s0", Label = "  Очень  длинная подпись закладки  ", Kind = MapUxBookmarkKind.Danger },
                new() { NodeId = "u/c0/g0/x0/s0", Label = "дубль", Kind = MapUxBookmarkKind.Note },
                new() { NodeId = "не id", Label = "битый", Kind = MapUxBookmarkKind.Note },
                new() { NodeId = "u/c0/g0/x0/s9999", Label = "нет узла", Kind = MapUxBookmarkKind.Note },
                new() { NodeId = "u/c0/g0/x0/s1", Label = "ок", Kind = (MapUxBookmarkKind)99 },
                null!,
            },
        };

        var map = new UniverseMap(Seed);
        MapUxPreferences normalized = prefs.Normalize(map, out MapUxPreferencesReport report);
        Assert.Equal(MapUxPreferences.CurrentSchemaVersion, normalized.SchemaVersion);
        Assert.True(report.SchemaClamped);
        Assert.True(report.FiltersSanitized);
        Assert.True(report.RadiusClamped);
        Assert.Equal(MapUxFilters.Structural, normalized.Filters);
        Assert.Equal(UniverseMapFrame.MinVisibleRadiusLy, normalized.VisibleRadiusLy, 12);
        Assert.Equal(1, report.DuplicateBookmarks);
        Assert.Equal(3, report.DroppedBookmarks);
        Assert.Equal(2, normalized.Bookmarks.Count);
        Assert.Equal("u/c0/g0/x0/s0", normalized.Bookmarks[0].NodeId);
        Assert.True(normalized.Bookmarks[0].Label.Length <= MapUxPreferences.MaxLabelLength);
        Assert.StartsWith("Очень", normalized.Bookmarks[0].Label, StringComparison.Ordinal);
        Assert.Equal(MapUxBookmarkKind.Note, normalized.Bookmarks[1].Kind);

        // Переполнение закладок ограничивается.
        var many = new MapUxPreferences { WorldSeed = Seed, Filters = MapUxFilters.Default, VisibleRadiusLy = 1500.0 };
        for (int i = 0; i < MapUxPreferences.MaxBookmarks + 5; i++)
        {
            many.Bookmarks.Add(new MapUxBookmarkEntry { NodeId = "u/c0/g0/x0/s" + i.ToString(CultureInfo.InvariantCulture), Label = "x" });
        }

        MapUxPreferences trimmed = many.Normalize(map, out MapUxPreferencesReport trimReport);
        Assert.Equal(MapUxPreferences.MaxBookmarks, trimmed.Bookmarks.Count);
        Assert.Equal(5, trimReport.DroppedBookmarks);

        Assert.Throws<InvalidDataException>(() => MapUxPreferences.FromJson(""));
        Assert.Throws<InvalidDataException>(() => MapUxPreferences.FromJson("{not json"));
        Assert.Throws<InvalidDataException>(() => MapUxPreferences.FromJson("null"));
        Assert.Throws<InvalidDataException>(() => MapUxPreferences.FromJson("{\"schemaVersion\": 2}"));
    }

    [Fact]
    public void Bookmarks_SetRemoveToggleAndCycleKind()
    {
        var prefs = new MapUxPreferences { WorldSeed = Seed };
        var map = new UniverseMap(Seed);
        UniverseNode system = map.GetSystem(0, 0)!;

        Assert.False(MapUxBookmarks.IsBookmarked(prefs, system.Id));
        Assert.False(MapUxBookmarks.Set(prefs, "bad id", "x", MapUxBookmarkKind.Note));
        Assert.False(MapUxBookmarks.Set(prefs, "u/c0/g0/x0/s99999", "x", MapUxBookmarkKind.Note, map));
        Assert.True(MapUxBookmarks.Set(prefs, system.Id, null, MapUxBookmarkKind.Resource, map));
        MapUxBookmarkEntry? entry = MapUxBookmarks.Find(prefs, system.Id);
        Assert.NotNull(entry);
        Assert.Equal(MapUxBookmarkKind.Resource, entry!.Kind);
        Assert.Equal(system.Name, entry.Label);

        Assert.True(MapUxBookmarks.Set(prefs, system.Id, "Дом", MapUxBookmarkKind.Danger, map));
        Assert.Single(prefs.Bookmarks);
        Assert.Equal("Дом", entry.Label);

        Assert.True(MapUxBookmarks.CycleKind(prefs, system.Id, out MapUxBookmarkKind cycled));
        Assert.Equal(MapUxBookmarkKind.Interesting, cycled);
        Assert.True(MapUxBookmarks.CycleKind(prefs, system.Id, out cycled));
        Assert.Equal(MapUxBookmarkKind.Note, cycled);
        Assert.False(MapUxBookmarks.CycleKind(prefs, "u/c0", out _));

        Assert.False(MapUxBookmarks.Toggle(prefs, system.Id, "x", map));
        Assert.False(MapUxBookmarks.IsBookmarked(prefs, system.Id));
        Assert.True(MapUxBookmarks.Toggle(prefs, system.Id, "Метка", map));
        Assert.True(MapUxBookmarks.IsBookmarked(prefs, system.Id));
        Assert.True(MapUxBookmarks.Remove(prefs, system.Id));
        Assert.False(MapUxBookmarks.Remove(prefs, system.Id));
        Assert.Equal("закладок: 0", MapUxBookmarks.CountLabel(prefs));

        for (int i = 0; i < MapUxPreferences.MaxBookmarks; i++)
        {
            Assert.True(MapUxBookmarks.Set(prefs, "u/c0/g0/x0/s" + i.ToString(CultureInfo.InvariantCulture), "x", MapUxBookmarkKind.Note));
        }

        Assert.False(MapUxBookmarks.Set(prefs, "u/c0/g0/x0/s999", "лишняя", MapUxBookmarkKind.Note));
        Assert.Equal(MapUxPreferences.MaxBookmarks, prefs.Bookmarks.Count);
    }

    [Fact]
    public void Search_ParsesKindTokens()
    {
        Assert.True(MapUxSearch.TryParseKindToken("звезда:Вега", out UniverseNodeKind? kind, out string remaining));
        Assert.Equal(UniverseNodeKind.Star, kind);
        Assert.Equal("Вега", remaining);

        Assert.True(MapUxSearch.TryParseKindToken("галактика", out kind, out remaining));
        Assert.Equal(UniverseNodeKind.Galaxy, kind);
        Assert.Equal(string.Empty, remaining);

        Assert.True(MapUxSearch.TryParseKindToken("STAR m31", out kind, out remaining));
        Assert.Equal(UniverseNodeKind.Star, kind);
        Assert.Equal("m31", remaining);

        Assert.True(MapUxSearch.TryParseKindToken("скопления: c0", out kind, out remaining));
        Assert.Equal(UniverseNodeKind.Cluster, kind);
        Assert.Equal("c0", remaining);

        Assert.False(MapUxSearch.TryParseKindToken("Вега", out kind, out remaining));
        Assert.Null(kind);
        Assert.Equal("Вега", remaining);
        Assert.False(MapUxSearch.TryParseKindToken("   ", out _, out remaining));
        Assert.Equal(string.Empty, remaining);
    }

    [Fact]
    public void Search_RanksMatches_ByKindNameAndId_Deterministically()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        IReadOnlyList<UniverseNode> systems = map.GetChildren(galaxy);
        UniverseNode host = systems[0];
        var candidates = new List<UniverseNode> { galaxy, host };
        candidates.AddRange(systems);

        IReadOnlyList<MapUxSearchResult> exact = MapUxSearch.Search(candidates, host.Name);
        Assert.NotEmpty(exact);
        Assert.Equal(host.Id, exact[0].Node.Id);
        Assert.Equal(0, exact[0].Rank);

        IReadOnlyList<MapUxSearchResult> byId = MapUxSearch.Search(candidates, host.Id);
        Assert.Equal(host.Id, byId[0].Node.Id);
        Assert.Equal(0, byId[0].Rank);

        string prefix = host.Name[..Math.Min(3, host.Name.Length)];
        IReadOnlyList<MapUxSearchResult> byPrefix = MapUxSearch.Search(candidates, prefix, new MapUxSearchOptions(32));
        Assert.NotEmpty(byPrefix);
        Assert.All(byPrefix, result => Assert.True(result.Rank >= 0 && result.Rank <= 3));

        IReadOnlyList<MapUxSearchResult> lower = MapUxSearch.Search(candidates, host.Name.ToLowerInvariant());
        Assert.Equal(exact.Select(r => r.Node.Id), lower.Select(r => r.Node.Id).Take(exact.Count));

        IReadOnlyList<MapUxSearchResult> kindOnly = MapUxSearch.Search(candidates, "звезда:", new MapUxSearchOptions(32));
        Assert.Equal(Math.Min(systems.Count, 32), kindOnly.Count);
        Assert.All(kindOnly, result => Assert.Equal(UniverseNodeKind.Star, result.Node.Kind));
        Assert.Equal(0, kindOnly[0].Rank);
        Assert.True(kindOnly.Count <= 32);

        IReadOnlyList<MapUxSearchResult> typed = MapUxSearch.Search(candidates, "галактика:" + galaxy.Name);
        Assert.NotEmpty(typed);
        Assert.All(typed, result => Assert.Equal(UniverseNodeKind.Galaxy, result.Node.Kind));

        Assert.Empty(MapUxSearch.Search(candidates, ""));
        Assert.Empty(MapUxSearch.Search(candidates, "   "));
        Assert.Empty(MapUxSearch.Search(candidates, "нет-такого-имени-вообще"));
        Assert.True(MapUxSearch.Search(candidates, "", new MapUxSearchOptions(2, UniverseNodeKind.Star)).Count <= 2);
        Assert.Throws<ArgumentNullException>(() => MapUxSearch.Search(null!, "x"));
    }

    [Fact]
    public void Search_CollectCandidates_IsDeterministicAndFindsFarSystemsAndIds()
    {
        var map = new UniverseMap(Seed);
        UniverseNode galaxy = map.GetGalaxy(0)!;
        IReadOnlyList<UniverseNode> systems = map.GetChildren(galaxy);
        UniverseNode focus = systems[0];
        UniverseNode far = systems[^1];
        IReadOnlyList<UniverseNode> visible = Array.Empty<UniverseNode>();

        IReadOnlyList<UniverseNode> first = MapUxSearch.CollectCandidates(map, focus, visible, far.Id);
        IReadOnlyList<UniverseNode> second = MapUxSearch.CollectCandidates(map, focus, visible, far.Id);
        Assert.Equal(first.Select(n => n.Id), second.Select(n => n.Id));
        Assert.Contains(first, node => node.Id == focus.Id);
        Assert.Contains(first, node => node.Id == far.Id);
        Assert.Contains(first, node => node.Id == galaxy.Id);
        Assert.Contains(first, node => node.Id == map.GetChildren(focus)[0].Id);
        Assert.All(first, node => Assert.Contains(node.Id, first.Select(other => other.Id), StringComparer.Ordinal));
        Assert.Equal(first.Count, first.Select(n => n.Id).Distinct().Count());

        IReadOnlyList<UniverseNode> limited = MapUxSearch.CollectCandidates(map, focus, visible, null, 5);
        Assert.Equal(5, limited.Count);

        IReadOnlyList<UniverseNode> rootCandidates = MapUxSearch.CollectCandidates(map, null, visible, null, 64);
        Assert.Equal(UniverseNodeId.RootId, rootCandidates[0].Id);
        Assert.Contains(rootCandidates, node => node.Kind == UniverseNodeKind.Cluster);
        Assert.Throws<ArgumentNullException>(() => MapUxSearch.CollectCandidates(null!, null, visible));
    }

    [Fact]
    public void Text_UsesRussianLabelsAndDenialHints()
    {
        Assert.Equal("низкая", MapUxText.DangerLabel(MapUxDangerLevel.Low));
        Assert.Equal("экстремальная", MapUxText.DangerLabel(MapUxDangerLevel.Extreme));
        Assert.Equal("нет данных", MapUxText.DangerLabel(MapUxDangerLevel.Unknown));
        Assert.Equal("чёрная дыра", MapUxText.StarClassLabel(SpectralClass.BlackHole));
        Assert.Equal("нейтронная", MapUxText.StarClassLabel(SpectralClass.NeutronStar));
        Assert.Equal("G", MapUxText.StarClassLabel(SpectralClass.G));
        Assert.Equal("спиральная", MapUxText.GalaxyTypeLabel(GalaxyType.Spiral));
        Assert.Equal("Империя Зари", MapUxText.FactionLabel(FactionType.EmpireOfDawn));
        Assert.Equal("Свободные Кланы", MapUxText.FactionLabel(FactionType.FreeClans));
        Assert.Equal("пиратская", MapUxText.EconomyLabel(EconomyType.Pirate));
        Assert.Equal("заметка", MapUxText.BookmarkKindLabel(MapUxBookmarkKind.Note));
        Assert.Equal("опасность", MapUxText.BookmarkKindLabel(MapUxBookmarkKind.Danger));
        Assert.NotEmpty(MapUxText.BookmarkKindGlyph(MapUxBookmarkKind.Interesting));
        Assert.NotEmpty(MapUxText.NodeKindGlyph(UniverseNodeKind.Galaxy));

        foreach (RouteDenialReason reason in Enum.GetValues<RouteDenialReason>())
        {
            string hint = MapUxText.DenialHint(reason);
            if (reason == RouteDenialReason.None)
            {
                Assert.Equal(string.Empty, hint);
            }
            else
            {
                Assert.NotEmpty(hint);
            }
        }
    }
}
