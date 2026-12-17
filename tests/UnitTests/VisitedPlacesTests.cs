using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Attractors;
using DarkSpace.Core.MapUx;
using DarkSpace.Core.Navigation;
using DarkSpace.Core.UniverseMap;
using Xunit;
using UniverseMapModel = DarkSpace.Core.UniverseMap.UniverseMap;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты журнала посещённых мест: визиты, лимиты, заметки, поиск, группировка, закладки и JSON.</summary>
public sealed class VisitedPlacesTests
{
    private const ulong Seed = 0x51A7UL;

    private static PlaceVisitEvent SystemVisit(int system, string name, double time)
        => PlaceVisitRules.ForSystem(0, system, name, time);

    [Fact]
    public void Ledger_RecordVisit_CreatesAndIncrementsVisits()
    {
        var ledger = new VisitedPlaceLedger(Seed);
        VisitedPlace? first = ledger.RecordVisit(SystemVisit(0, "Дом", 10.0), out bool isNew);
        Assert.NotNull(first);
        Assert.True(isNew);
        Assert.Equal(1, first!.VisitCount);
        Assert.Equal(10.0, first.FirstVisitGameTime);
        Assert.Equal(10.0, first.LastVisitGameTime);
        Assert.Single(first.VisitHistory);
        Assert.Equal(VisitedPlaceKind.System, first.Kind);
        Assert.Equal(PlaceVisitRules.DefaultColorHex(VisitedPlaceKind.System), first.ColorHex);
        Assert.Equal(PlaceVisitRules.DefaultIconKey(VisitedPlaceKind.System), first.IconKey);
        Assert.NotEmpty(first.RegionKey);
        Assert.NotEmpty(first.AnchorKey);

        VisitedPlace? second = ledger.RecordVisit(SystemVisit(0, "Дом", 30.0), out bool secondNew);
        Assert.False(secondNew);
        Assert.Same(first, second);
        Assert.Equal(2, first.VisitCount);
        Assert.Equal(10.0, first.FirstVisitGameTime);
        Assert.Equal(30.0, first.LastVisitGameTime);
        Assert.Equal(new[] { 10.0, 30.0 }, first.VisitHistory);
        Assert.Single(ledger.Places);
    }

    [Fact]
    public void Ledger_RecordVisit_InvalidEventsReturnNull()
    {
        var ledger = new VisitedPlaceLedger(Seed);
        Assert.Null(ledger.RecordVisit(null, out bool a));
        Assert.False(a);
        Assert.Null(ledger.RecordVisit(new PlaceVisitEvent { Kind = VisitedPlaceKind.System, Name = "   " }, out _));
        Assert.Null(ledger.RecordVisit(new PlaceVisitEvent { Kind = (VisitedPlaceKind)99, Name = "X" }, out _));
        Assert.Empty(ledger.Places);
    }

    [Fact]
    public void Rules_EventKeys_AreDeterministicAndKindSpecific()
    {
        var map = new UniverseMapModel(Seed);
        PlaceVisitEvent sys = SystemVisit(0, "Дом", 1.0);
        string key1 = PlaceVisitRules.BuildEventKey(sys);
        string key2 = PlaceVisitRules.BuildEventKey(SystemVisit(0, "Дом", 99.0));
        Assert.Equal(key1, key2);
        Assert.Equal(key1, PlaceVisitRules.BuildPlaceId(sys));
        Assert.StartsWith("system:", key1, StringComparison.Ordinal);
        Assert.Contains(map.GetSystem(0, 0)!.Id, key1, StringComparison.Ordinal);

        PlaceVisitEvent planet = PlaceVisitRules.ForPlanet(0, 0, 2, "Марс", 1.0);
        Assert.StartsWith("planet:", PlaceVisitRules.BuildEventKey(planet), StringComparison.Ordinal);
        Assert.Contains("b2", PlaceVisitRules.BuildEventKey(planet), StringComparison.Ordinal);
        Assert.NotEqual(key1, PlaceVisitRules.BuildEventKey(planet));

        PlaceVisitEvent station = PlaceVisitRules.ForStation(0, 0, "Ковчег", 1.0);
        Assert.StartsWith("station:", PlaceVisitRules.BuildEventKey(station), StringComparison.Ordinal);

        PlaceVisitEvent shopA = PlaceVisitRules.ForPlace(VisitedPlaceKind.Shop, 0, 0, -1, "Лавка", 1.0);
        PlaceVisitEvent shopB = PlaceVisitRules.ForPlace(VisitedPlaceKind.Shop, 0, 0, -1, "Лавка", 2.0);
        PlaceVisitEvent shopC = PlaceVisitRules.ForPlace(VisitedPlaceKind.Shop, 0, 0, -1, "Другая", 2.0);
        Assert.Equal(PlaceVisitRules.BuildEventKey(shopA), PlaceVisitRules.BuildEventKey(shopB));
        Assert.NotEqual(PlaceVisitRules.BuildEventKey(shopA), PlaceVisitRules.BuildEventKey(shopC));

        PlaceVisitEvent attractor = PlaceVisitRules.ForAttractorIndex(-9, "Тень", 1.0);
        Assert.StartsWith("attractor:", PlaceVisitRules.BuildEventKey(attractor), StringComparison.Ordinal);
        Assert.Contains("-9", PlaceVisitRules.BuildEventKey(attractor), StringComparison.Ordinal);
        Assert.Equal(AttractorSeamless.AnchorStableKey(-9), attractor.AnchorKey);

        PlaceVisitEvent coords = PlaceVisitRules.ForCoordinates("Точка", 1.5, 2.25, -3.0, 1.0);
        Assert.StartsWith("coordinates:", PlaceVisitRules.BuildEventKey(coords), StringComparison.Ordinal);
        Assert.Contains("1.5,2.25,-3", PlaceVisitRules.BuildEventKey(coords), StringComparison.Ordinal);
        Assert.Equal(PlaceVisitRules.BuildEventKey(coords), PlaceVisitRules.BuildEventKey(PlaceVisitRules.ForCoordinates("Точка", 1.5, 2.25, -3.0, 5.0)));
        Assert.Throws<ArgumentNullException>(() => PlaceVisitRules.BuildEventKey(null!));
    }

    [Fact]
    public void Rules_SanitizeTextTimeCoordinateColor()
    {
        Assert.Equal("ab", PlaceVisitRules.SanitizeText("  a\u0001b c  ", 3));
        Assert.Equal(string.Empty, PlaceVisitRules.SanitizeText(null, 10));
        Assert.Equal(string.Empty, PlaceVisitRules.SanitizeText("x", 0));
        Assert.Equal(0.0, PlaceVisitRules.SanitizeTime(double.NaN));
        Assert.Equal(0.0, PlaceVisitRules.SanitizeTime(double.PositiveInfinity));
        Assert.Equal(0.0, PlaceVisitRules.SanitizeTime(-4.0));
        Assert.Equal(PlaceVisitRules.MaxGameTime, PlaceVisitRules.SanitizeTime(double.MaxValue));
        Assert.Equal(0.0, PlaceVisitRules.SanitizeCoordinate(double.NaN));
        Assert.Equal("#AABBCC", PlaceVisitRules.SanitizeColor("#aabbcc", "#000000"));
        Assert.Equal("#000000", PlaceVisitRules.SanitizeColor("red", "#000000"));
        Assert.Equal("#000000", PlaceVisitRules.SanitizeColor(null, "#000000"));
        Assert.Equal("#000000", PlaceVisitRules.SanitizeColor("#12g456", "#000000"));
    }

    [Fact]
    public void Ledger_SystemNameDeduplicates_IndependentOfTime()
    {
        var ledger = new VisitedPlaceLedger(Seed);
        ledger.RecordVisit(PlaceVisitRules.ForSystem(0, 1, "Первое имя", 1.0), out _);
        ledger.RecordVisit(PlaceVisitRules.ForSystem(0, 1, "Второе имя", 2.0), out bool isNew);
        Assert.False(isNew);
        Assert.Single(ledger.Places);
        Assert.Equal(2, ledger.Places[0].VisitCount);
    }

    [Fact]
    public void Ledger_VisitHistory_CapsAtMaxAndStaysSorted()
    {
        var ledger = new VisitedPlaceLedger(Seed);
        for (int i = 0; i < 25; i++)
        {
            ledger.RecordVisit(SystemVisit(3, "Система", i * 10.0), out _);
        }

        VisitedPlace place = ledger.Places[0];
        Assert.Equal(25, place.VisitCount);
        Assert.Equal(PlaceVisitRules.MaxHistory, place.VisitHistory.Count);
        Assert.Equal(0.0, place.FirstVisitGameTime);
        Assert.Equal(240.0, place.LastVisitGameTime);
        Assert.Equal(90.0, place.VisitHistory[0]);
        Assert.Equal(240.0, place.VisitHistory[^1]);
        Assert.True(place.VisitHistory.SequenceEqual(place.VisitHistory.OrderBy(v => v)));
    }

    [Fact]
    public void Ledger_History_DedupesSameTime()
    {
        var ledger = new VisitedPlaceLedger(Seed);
        ledger.RecordVisit(SystemVisit(4, "С", 5.0), out _);
        ledger.RecordVisit(SystemVisit(4, "С", 5.0), out _);
        Assert.Equal(2, ledger.Places[0].VisitCount);
        Assert.Single(ledger.Places[0].VisitHistory);
    }

    [Fact]
    public void Ledger_Offers_MergeFromVisitAndDedupe()
    {
        var ledger = new VisitedPlaceLedger(Seed);
        var visit = SystemVisit(2, "С", 1.0) with
        {
            Offers = new[]
            {
                new VisitedPlaceOffer { Kind = VisitedPlaceOfferKind.Trader, Text = "  Торговец Иван  " },
                new VisitedPlaceOffer { Kind = VisitedPlaceOfferKind.Resource, Text = "Руда", IsRemaining = true },
                new VisitedPlaceOffer { Kind = VisitedPlaceOfferKind.Resource, Text = "   " },
            },
        };
        VisitedPlace place = ledger.RecordVisit(visit, out _)!;
        Assert.Equal(2, place.Offers.Count);
        Assert.Equal("Торговец Иван", place.Offers[0].Text);
        Assert.True(place.HasRemainingOffers);

        Assert.True(ledger.AddOffer(place.Id, new VisitedPlaceOffer { Kind = VisitedPlaceOfferKind.Resource, Text = "Руда", IsRemaining = false }));
        Assert.Equal(2, place.Offers.Count);
        Assert.False(place.Offers[1].IsRemaining);
        Assert.False(ledger.AddOffer(place.Id, null));
        Assert.False(ledger.AddOffer("missing", new VisitedPlaceOffer { Kind = VisitedPlaceOfferKind.Npc, Text = "X" }));
        Assert.False(ledger.AddOffer(place.Id, new VisitedPlaceOffer { Kind = (VisitedPlaceOfferKind)99, Text = "X" }));
        Assert.False(ledger.AddOffer(place.Id, new VisitedPlaceOffer { Kind = VisitedPlaceOfferKind.Npc, Text = "  " }));
    }

    [Fact]
    public void Ledger_Offers_LimitCompleteRemoveSet()
    {
        var ledger = new VisitedPlaceLedger(Seed);
        VisitedPlace place = ledger.RecordVisit(SystemVisit(2, "С", 1.0), out _)!;
        for (int i = 0; i < 20; i++)
        {
            ledger.AddOffer(place.Id, new VisitedPlaceOffer { Kind = VisitedPlaceOfferKind.Unfinished, Text = "Дело " + i });
        }

        Assert.Equal(PlaceVisitRules.MaxOffers, place.Offers.Count);
        Assert.True(ledger.CompleteOffer(place.Id, VisitedPlaceOfferKind.Unfinished, "Дело 0"));
        Assert.False(place.Offers[0].IsRemaining);
        Assert.False(ledger.CompleteOffer(place.Id, VisitedPlaceOfferKind.Unfinished, "Дело 0"));
        Assert.True(ledger.CompleteOffer(place.Id, VisitedPlaceOfferKind.Unfinished));
        Assert.False(place.HasRemainingOffers);
        Assert.True(ledger.RemoveOffer(place.Id, VisitedPlaceOfferKind.Unfinished, "Дело 1"));
        Assert.Equal(PlaceVisitRules.MaxOffers - 1, place.Offers.Count);
        Assert.True(ledger.RemoveOffer(place.Id, VisitedPlaceOfferKind.Unfinished));
        Assert.Empty(place.Offers);
        Assert.False(ledger.RemoveOffer(place.Id, VisitedPlaceOfferKind.Unfinished));
        Assert.True(ledger.SetOffers(place.Id, new[]
        {
            new VisitedPlaceOffer { Kind = VisitedPlaceOfferKind.ActiveMission, Text = "Контракт" },
            new VisitedPlaceOffer { Kind = VisitedPlaceOfferKind.ActiveMission, Text = "Контракт" },
        }));
        Assert.Single(place.Offers);
        Assert.False(ledger.SetOffers("missing", null));
    }

    [Fact]
    public void Ledger_NotesRenameStyle_DeleteClear()
    {
        var ledger = new VisitedPlaceLedger(Seed);
        VisitedPlace place = ledger.RecordVisit(SystemVisit(2, "Старое", 1.0), out _)!;
        Assert.True(ledger.SetNote(place.Id, "  Заметка\u0007 " + new string('x', 200)));
        Assert.True(place.Note.Length <= PlaceVisitRules.MaxNoteLength);
        Assert.DoesNotContain("\u0007", place.Note, StringComparison.Ordinal);
        Assert.True(ledger.SetNote(place.Id, null));
        Assert.Equal(string.Empty, place.Note);

        Assert.True(ledger.Rename(place.Id, "  Новое имя  "));
        Assert.Equal("Новое имя", place.Name);
        Assert.False(ledger.Rename(place.Id, "   "));
        Assert.False(ledger.Rename("missing", "X"));

        Assert.True(ledger.SetStyle(place.Id, "custom", "#a1b2c3"));
        Assert.Equal("custom", place.IconKey);
        Assert.Equal("#A1B2C3", place.ColorHex);
        Assert.True(ledger.SetStyle(place.Id, null, "bad"));
        Assert.Equal(PlaceVisitRules.DefaultIconKey(place.Kind), place.IconKey);
        Assert.Equal(PlaceVisitRules.DefaultColorHex(place.Kind), place.ColorHex);
        Assert.False(ledger.SetStyle("missing", null, null));

        Assert.True(ledger.SetPinned(place.Id, true));
        Assert.True(place.IsPinned);
        Assert.False(ledger.SetPinned("missing", true));
        Assert.True(ledger.Delete(place.Id));
        Assert.Empty(ledger.Places);
        Assert.False(ledger.Delete(place.Id));
        ledger.RecordVisit(SystemVisit(2, "X", 1.0), out _);
        ledger.Clear();
        Assert.Empty(ledger.Places);
    }

    [Fact]
    public void Ledger_ReturnPin_SetClearAndDelete()
    {
        var ledger = new VisitedPlaceLedger(Seed);
        VisitedPlace a = ledger.RecordVisit(SystemVisit(1, "А", 1.0), out _)!;
        VisitedPlace b = ledger.RecordVisit(SystemVisit(2, "Б", 2.0), out _)!;
        Assert.Null(ledger.ReturnPlace);
        Assert.Null(ledger.ReturnTarget);
        Assert.False(ledger.SetReturnPin("missing"));
        Assert.True(ledger.SetReturnPin(a.Id));
        Assert.Equal(a.Id, ledger.ReturnPinId);
        Assert.Same(a, ledger.ReturnPlace);
        Assert.NotNull(ledger.ReturnTarget);
        Assert.True(ledger.SetReturnPin(b.Id));
        Assert.Same(b, ledger.ReturnPlace);
        Assert.True(ledger.SetReturnPin(""));
        Assert.Equal(string.Empty, ledger.ReturnPinId);
        Assert.True(ledger.SetReturnPin(a.Id));
        Assert.True(ledger.Delete(a.Id));
        Assert.Equal(string.Empty, ledger.ReturnPinId);
        Assert.Null(ledger.ReturnPlace);
    }

    [Fact]
    public void Ledger_MaxPlaces_EvictsOldestUnpinnedAndProtectsPinnedAndReturn()
    {
        var ledger = new VisitedPlaceLedger(Seed);
        VisitedPlace? oldest = null;
        for (int i = 0; i < PlaceVisitRules.MaxPlaces; i++)
        {
            VisitedPlace? place = ledger.RecordVisit(SystemVisit(i, "С" + i, i), out _);
            if (i == 0)
            {
                oldest = place;
            }
        }

        Assert.Equal(PlaceVisitRules.MaxPlaces, ledger.Places.Count);
        Assert.True(ledger.SetPinned(oldest!.Id, true));
        Assert.True(ledger.SetReturnPin(ledger.Places[1].Id));
        VisitedPlace newPlace = ledger.RecordVisit(SystemVisit(999, "Новая", 1000.0), out bool isNew)!;
        Assert.True(isNew);
        Assert.Equal(PlaceVisitRules.MaxPlaces, ledger.Places.Count);
        Assert.NotNull(ledger.Find(oldest.Id));
        Assert.NotNull(ledger.Find(ledger.ReturnPinId));
        Assert.NotNull(ledger.Find(newPlace.Id));
        Assert.Null(ledger.Find(PlaceVisitRules.BuildPlaceId(SystemVisit(2, "С2", 2.0))));
    }

    [Fact]
    public void Ledger_WhenAllProtected_NewVisitReturnsNull()
    {
        var ledger = new VisitedPlaceLedger(Seed);
        for (int i = 0; i < PlaceVisitRules.MaxPlaces; i++)
        {
            ledger.RecordVisit(SystemVisit(i, "С" + i, i), out _);
            ledger.SetPinned(ledger.Places[^1].Id, true);
        }

        VisitedPlace? denied = ledger.RecordVisit(SystemVisit(500, "Лишняя", 999.0), out bool isNew);
        Assert.Null(denied);
        Assert.False(isNew);
        Assert.Equal(PlaceVisitRules.MaxPlaces, ledger.Places.Count);
    }

    [Fact]
    public void Ledger_RecordVisit_MergesOffersAndNotesOnRepeat()
    {
        var ledger = new VisitedPlaceLedger(Seed);
        ledger.RecordVisit(SystemVisit(5, "С", 1.0) with
        {
            Note = "первая",
            Offers = new[] { new VisitedPlaceOffer { Kind = VisitedPlaceOfferKind.Trader, Text = "Т1" } },
        }, out _);
        ledger.RecordVisit(SystemVisit(5, "С", 2.0) with
        {
            Offers = new[] { new VisitedPlaceOffer { Kind = VisitedPlaceOfferKind.ActiveMission, Text = "М1" } },
        }, out _);
        VisitedPlace place = ledger.Places[0];
        Assert.Equal("первая", place.Note);
        Assert.Equal(2, place.Offers.Count);
        Assert.Equal("Т1", place.Offers[0].Text);
        Assert.Equal("М1", place.Offers[1].Text);
    }

    [Fact]
    public void Query_FiltersByKindSearchPinReturnOffers()
    {
        var ledger = new VisitedPlaceLedger(Seed);
        VisitedPlace system = ledger.RecordVisit(SystemVisit(0, "Альфа", 1.0) with { Note = "тут рынок" }, out _)!;
        VisitedPlace planet = ledger.RecordVisit(PlaceVisitRules.ForPlanet(0, 0, 1, "Бета", 2.0), out _)!;
        VisitedPlace station = ledger.RecordVisit(PlaceVisitRules.ForStation(0, 0, "Гамма", 3.0), out _)!;
        ledger.AddOffer(planet.Id, new VisitedPlaceOffer { Kind = VisitedPlaceOfferKind.Resource, Text = "железо" });
        ledger.AddOffer(station.Id, new VisitedPlaceOffer { Kind = VisitedPlaceOfferKind.Trader, Text = "барыга" });
        ledger.SetPinned(system.Id, true);
        ledger.SetReturnPin(planet.Id);

        Assert.Equal(3, ledger.Query().MatchedCount);
        Assert.Single(ledger.Query(new VisitedPlacesQuery { Kind = VisitedPlaceKind.Planet }).Places);
        Assert.Single(ledger.Query(new VisitedPlacesQuery { ReturnOnly = true }).Places);
        Assert.Equal(planet.Id, ledger.Query(new VisitedPlacesQuery { ReturnOnly = true }).Places[0].Id);
        Assert.Single(ledger.Query(new VisitedPlacesQuery { PinnedOnly = true }).Places);
        Assert.Equal(2, ledger.Query(new VisitedPlacesQuery { WithOffersOnly = true }).MatchedCount);
        Assert.Single(ledger.Query(new VisitedPlacesQuery { Search = "рынок" }).Places);
        Assert.Single(ledger.Query(new VisitedPlacesQuery { Search = "гамма" }).Places);
        Assert.Single(ledger.Query(new VisitedPlacesQuery { Search = "железо" }).Places);
        Assert.Single(ledger.Query(new VisitedPlacesQuery { Search = "барыга" }).Places);
        Assert.Single(ledger.Query(new VisitedPlacesQuery { Search = "планета" }).Places);
        Assert.Single(ledger.Query(new VisitedPlacesQuery { Search = "альфа" }).Places);
        Assert.Equal("Альфа", ledger.Query(new VisitedPlacesQuery { Search = "альфа" }).Places[0].Name);
        Assert.Empty(ledger.Query(new VisitedPlacesQuery { Search = "нет такого" }).Places);
        Assert.Single(ledger.Query(new VisitedPlacesQuery { Kind = VisitedPlaceKind.Planet, ReturnOnly = true }).Places);
        Assert.Empty(ledger.Query(new VisitedPlacesQuery { Kind = VisitedPlaceKind.System, ReturnOnly = true }).Places);
    }

    [Fact]
    public void Query_SortOrdersAndLimitsResults()
    {
        var ledger = new VisitedPlaceLedger(Seed);
        VisitedPlace a = ledger.RecordVisit(SystemVisit(10, "Яблоко", 10.0), out _)!;
        VisitedPlace b = ledger.RecordVisit(SystemVisit(11, "Абрикос", 20.0), out _)!;
        ledger.RecordVisit(SystemVisit(10, "Яблоко", 30.0), out _);
        ledger.RecordVisit(SystemVisit(10, "Яблоко", 40.0), out _);
        VisitedPlace c = ledger.RecordVisit(PlaceVisitRules.ForPlanet(0, 12, 1, "Вишня", 25.0), out _)!;

        Assert.Equal(a.Id, ledger.Query(new VisitedPlacesQuery { Sort = VisitedPlacesSort.LastVisitDesc }).Places[0].Id);
        Assert.Equal(a.Id, ledger.Query(new VisitedPlacesQuery { Sort = VisitedPlacesSort.VisitCountDesc }).Places[0].Id);
        Assert.Equal(new[] { "Абрикос", "Вишня", "Яблоко" }, ledger.Query(new VisitedPlacesQuery { Sort = VisitedPlacesSort.NameAsc }).Places.Select(p => p.Name));
        Assert.Equal(b.Id, ledger.Query(new VisitedPlacesQuery { Sort = VisitedPlacesSort.KindAsc }).Places[0].Id);
        Assert.Equal(c.Id, ledger.Query(new VisitedPlacesQuery { Sort = VisitedPlacesSort.KindAsc }).Places[^1].Id);

        VisitedPlacesResult limited = ledger.Query(new VisitedPlacesQuery { MaxResults = 2 });
        Assert.Equal(3, limited.TotalCount);
        Assert.Equal(3, limited.MatchedCount);
        Assert.Equal(2, limited.Places.Count);
        Assert.Contains("показано: 2", limited.Summary, StringComparison.Ordinal);

        Assert.Single(ledger.Query(new VisitedPlacesQuery { MaxResults = 0 }).Places);
        Assert.Equal(3, ledger.Query(new VisitedPlacesQuery { MaxResults = 9999 }).Places.Count);
        Assert.Equal(3, ledger.Query(null).Places.Count);
    }

    [Fact]
    public void Query_GroupByKindAndRegion()
    {
        var ledger = new VisitedPlaceLedger(Seed);
        VisitedPlace s0 = ledger.RecordVisit(SystemVisit(0, "С0", 1.0), out _)!;
        VisitedPlace s1 = ledger.RecordVisit(SystemVisit(1, "С1", 2.0), out _)!;
        VisitedPlace p0 = ledger.RecordVisit(PlaceVisitRules.ForPlanet(0, 0, 1, "П0", 3.0), out _)!;
        ledger.SetReturnPin(s0.Id);

        VisitedPlacesResult byKind = ledger.Query(new VisitedPlacesQuery { GroupBy = VisitedPlacesGroupBy.Kind });
        Assert.Equal(2, byKind.Groups.Count);
        Assert.Equal("система", byKind.Groups[0].Title);
        Assert.Equal("планета", byKind.Groups[1].Title);
        Assert.Equal(2, byKind.Groups[0].Places.Count);
        Assert.Single(byKind.Groups[1].Places);

        VisitedPlacesResult byRegion = ledger.Query(new VisitedPlacesQuery { GroupBy = VisitedPlacesGroupBy.Region });
        Assert.True(byRegion.Groups.Count >= 2);
        Assert.All(byRegion.Groups, g => Assert.NotEmpty(g.Key));
        Assert.All(byRegion.Groups, g => Assert.NotEmpty(g.Title));
        Assert.Equal(s1.RegionKey, byRegion.Groups.First(g => g.Places.Any(p => p.Id == s1.Id)).Title);
        Assert.Equal(p0.RegionKey, byRegion.Groups.First(g => g.Places.Any(p => p.Id == p0.Id)).Title);
        Assert.Contains("возврат", byKind.Summary, StringComparison.Ordinal);

        VisitedPlacesResult empty = ledger.Query(new VisitedPlacesQuery { Search = "zzz", GroupBy = VisitedPlacesGroupBy.Kind });
        Assert.Empty(empty.Groups);
    }

    [Fact]
    public void ReturnTarget_FromVisitedPlace_MapsAllKindsAndAnchors()
    {
        var ledger = new VisitedPlaceLedger(Seed);
        VisitedPlace system = ledger.RecordVisit(SystemVisit(3, "Система", 1.0), out _)!;
        NavigationTarget sysTarget = NavigationTarget.FromVisitedPlace(system);
        Assert.Equal(NavigationTargetKind.System, sysTarget.Kind);
        Assert.Equal(system.GalaxyIndex, sysTarget.GalaxyIndex);
        Assert.Equal(system.SystemIndex, sysTarget.SystemIndex);
        Assert.Equal(system.SystemNodeId, sysTarget.NodeId);

        VisitedPlace planet = ledger.RecordVisit(PlaceVisitRules.ForPlanet(1, 2, 4, "Планета", 1.0), out _)!;
        NavigationTarget planetTarget = NavigationTarget.FromVisitedPlace(planet);
        Assert.Equal(NavigationTargetKind.Planet, planetTarget.Kind);
        Assert.Equal(4, planetTarget.BodyIndex);

        VisitedPlace station = ledger.RecordVisit(PlaceVisitRules.ForStation(1, 2, "Станция", 1.0), out _)!;
        Assert.Equal(NavigationTargetKind.Station, NavigationTarget.FromVisitedPlace(station).Kind);
        Assert.Equal(VisitedPlaceKind.Station, station.Kind);

        var layer = new AttractorLayer(Seed);
        AttractorNode node = layer.FindBySigned(-7)!;
        VisitedPlace attractor = ledger.RecordVisit(PlaceVisitRules.ForAttractor(node, 1.0), out _)!;
        NavigationTarget attTarget = NavigationTarget.FromVisitedPlace(attractor);
        Assert.Equal(NavigationTargetKind.Attractor, attTarget.Kind);
        Assert.Equal(-7, attTarget.AttractorIndex);
        Assert.Equal(AttractorSeamless.AnchorStableKey(-7), attTarget.AnchorKey);

        VisitedPlace coords = ledger.RecordVisit(PlaceVisitRules.ForCoordinates("Точка", 1.0, 2.0, 3.0, 1.0), out _)!;
        NavigationTarget coordTarget = NavigationTarget.FromVisitedPlace(coords);
        Assert.Equal(NavigationTargetKind.Coordinates, coordTarget.Kind);
        Assert.True(coordTarget.HasCoordinates);
        Assert.Equal(1.0, coordTarget.CoordinatesLy.X, 9);
        Assert.Equal("nav:coord:1,2,3", coordTarget.AnchorKey);

        ledger.SetReturnPin(planet.Id);
        Assert.Equal(planetTarget.Kind, ledger.ReturnTarget!.Kind);
        Assert.Equal(planetTarget.Id, ledger.BuildReturnTarget()!.Id);
        Assert.Equal(sysTarget.Id, ledger.BuildReturnTarget(system.Id)!.Id);
        Assert.Null(ledger.BuildReturnTarget("missing"));
    }

    [Fact]
    public void ReturnTarget_CanBeUsedWithTravelPlanner_AfterReturnPin()
    {
        var map = new UniverseMapModel(Seed);
        var ledger = new VisitedPlaceLedger(Seed);
        VisitedPlace place = ledger.RecordVisit(PlaceVisitRules.ForPlanet(0, 0, 2, "Дом", 5.0), out _)!;
        ledger.SetReturnPin(place.Id);
        var order = new MapTravelOrder
        {
            Target = ledger.ReturnTarget!,
            Capability = TravelCapabilityCatalog.Starter,
            GalaxyIndex = 0,
            SystemIndex = 0,
        };
        TravelPlan plan = TravelPlanner.Plan(map, order);
        Assert.True(plan.IsFeasible, plan.Message);
        Assert.Equal(NavigationTargetKind.Planet, plan.Target.Kind);
    }

    [Fact]
    public void Bookmarks_SyncReturnAndRemove_UpdateMapPreferences()
    {
        var map = new UniverseMapModel(Seed);
        var ledger = new VisitedPlaceLedger(Seed);
        var prefs = new MapUxPreferences { WorldSeed = Seed };
        VisitedPlace system = ledger.RecordVisit(SystemVisit(0, "Дом", 1.0), out _)!;
        VisitedPlace mine = ledger.RecordVisit(PlaceVisitRules.ForPlace(VisitedPlaceKind.Mine, 0, 1, 1, "Рудник", 2.0), out _)!;
        VisitedPlace ruin = ledger.RecordVisit(PlaceVisitRules.ForPlace(VisitedPlaceKind.Ruin, 0, 2, 2, "Руины", 3.0), out _)!;

        Assert.True(ledger.SyncBookmark(prefs, system.Id, map));
        Assert.True(ledger.SyncBookmark(prefs, mine.Id, map));
        Assert.True(ledger.SyncBookmark(prefs, ruin.Id, map));
        Assert.True(MapUxBookmarks.IsBookmarked(prefs, system.SystemNodeId));
        MapUxBookmarkEntry? mineBookmark = MapUxBookmarks.Find(prefs, mine.SystemNodeId);
        Assert.NotNull(mineBookmark);
        Assert.Equal(MapUxBookmarkKind.Resource, mineBookmark!.Kind);
        Assert.Equal("Рудник", mineBookmark.Label);
        MapUxBookmarkEntry? ruinBookmark = MapUxBookmarks.Find(prefs, ruin.SystemNodeId);
        Assert.NotNull(ruinBookmark);
        Assert.Equal(MapUxBookmarkKind.Interesting, ruinBookmark!.Kind);

        Assert.True(ledger.SetReturnPin(system.Id));
        Assert.True(ledger.SyncReturnBookmark(prefs, map));
        Assert.True(MapUxBookmarks.IsBookmarked(prefs, system.SystemNodeId));
        Assert.True(ledger.RemoveBookmark(prefs, system.Id));
        Assert.False(MapUxBookmarks.IsBookmarked(prefs, system.SystemNodeId));
        Assert.False(ledger.SyncBookmark(prefs, "missing", map));
        Assert.True(ledger.SyncReturnBookmark(prefs, map));
        Assert.True(ledger.SetReturnPin(""));
        Assert.False(ledger.SyncReturnBookmark(prefs, map));
        Assert.False(ledger.SyncBookmark(prefs, ledger.RecordVisit(PlaceVisitRules.ForCoordinates("Т", 1, 2, 3, 4), out _)!.Id, map));

        Assert.Equal(MapUxBookmarkKind.Resource, VisitedPlaceLedger.BookmarkKindFor(VisitedPlaceKind.Oasis));
        Assert.Equal(MapUxBookmarkKind.Resource, VisitedPlaceLedger.BookmarkKindFor(VisitedPlaceKind.PowerPlace));
        Assert.Equal(MapUxBookmarkKind.Interesting, VisitedPlaceLedger.BookmarkKindFor(VisitedPlaceKind.Poi));
        Assert.Equal(MapUxBookmarkKind.Interesting, VisitedPlaceLedger.BookmarkKindFor(VisitedPlaceKind.Attractor));
        Assert.Equal(MapUxBookmarkKind.Note, VisitedPlaceLedger.BookmarkKindFor(VisitedPlaceKind.Station));
        Assert.Throws<ArgumentNullException>(() => ledger.SyncBookmark(null!, system.Id));
        Assert.Throws<ArgumentNullException>(() => ledger.SyncReturnBookmark(null!));
    }

    [Fact]
    public void Ledger_ToStateAndLoadState_RoundTripDeepCopy()
    {
        var ledger = new VisitedPlaceLedger(Seed);
        VisitedPlace place = ledger.RecordVisit(SystemVisit(7, "Семь", 12.5), out _)!;
        ledger.SetNote(place.Id, "важно");
        ledger.SetPinned(place.Id, true);
        ledger.AddOffer(place.Id, new VisitedPlaceOffer { Kind = VisitedPlaceOfferKind.Trader, Text = "Купец" });
        ledger.SetReturnPin(place.Id);

        VisitedPlacesState state = ledger.ToState();
        Assert.Equal(Seed, state.WorldSeed);
        Assert.Equal(place.Id, state.ReturnPinId);
        Assert.Single(state.Places);
        Assert.NotSame(place, state.Places[0]);

        var other = new VisitedPlaceLedger(Seed);
        other.LoadState(state, out VisitedPlacesReport report);
        Assert.Equal(0, report.DroppedPlaces);
        VisitedPlace loaded = other.Places[0];
        Assert.NotSame(place, loaded);
        Assert.Equal("важно", loaded.Note);
        Assert.True(loaded.IsPinned);
        Assert.Single(loaded.Offers);
        Assert.Equal(place.Id, other.ReturnPinId);
        loaded.Note = "изменено";
        Assert.Equal("важно", place.Note);
    }

    [Fact]
    public void Json_RoundTripIsDeterministicAndCultureIndependent()
    {
        var ledger = new VisitedPlaceLedger(Seed);
        VisitedPlace place = ledger.RecordVisit(PlaceVisitRules.ForPlanet(0, 1, 2, "Планета", 1234.5) with
        {
            Offers = new[] { new VisitedPlaceOffer { Kind = VisitedPlaceOfferKind.ActiveMission, Text = "Доставить груз" } },
        }, out _)!;
        ledger.SetNote(place.Id, "заметка");
        ledger.SetStyle(place.Id, "x", "#112233");
        ledger.SetReturnPin(place.Id);
        string json = ledger.ToJson();
        Assert.Contains("\"schemaVersion\":1", json, StringComparison.Ordinal);
        Assert.Contains("\"returnPinId\":", json, StringComparison.Ordinal);
        Assert.Contains("\"places\":", json, StringComparison.Ordinal);
        Assert.Contains("1234.5", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"$type\"", json, StringComparison.Ordinal);

        System.Globalization.CultureInfo previous = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("ru-RU");
            Assert.Equal(json, ledger.ToJson());
            Assert.True(VisitedPlacesState.TryFromJson(json, out VisitedPlacesState? state, out string error));
            Assert.Empty(error);
            VisitedPlacesState normalized = state!.Normalize(Seed, out VisitedPlacesReport report);
            Assert.Equal(0, report.DroppedPlaces);
            Assert.Equal(0, report.DuplicatePlaces);
            Assert.Equal(0, report.ClampedVisits);
            Assert.Equal(0, report.ClampedTimes);
            Assert.Single(normalized.Places);
            Assert.Equal(place.Id, normalized.ReturnPinId);
            Assert.Equal(1, normalized.Places[0].VisitCount);
            Assert.Equal(1234.5, normalized.Places[0].LastVisitGameTime, 9);
            Assert.Equal(json, normalized.ToJson());
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Json_BrokenAndFutureData_RejectedSafely()
    {
        Assert.Throws<ArgumentNullException>(() => VisitedPlacesState.FromJson(null!));
        Assert.Throws<System.IO.InvalidDataException>(() => VisitedPlacesState.FromJson(""));
        Assert.Throws<System.IO.InvalidDataException>(() => VisitedPlacesState.FromJson("   "));
        Assert.Throws<System.IO.InvalidDataException>(() => VisitedPlacesState.FromJson("{oops"));
        Assert.Throws<System.IO.InvalidDataException>(() => VisitedPlacesState.FromJson("null"));
        Assert.Throws<System.IO.InvalidDataException>(() => VisitedPlacesState.FromJson("{\"schemaVersion\":2}"));
        Assert.False(VisitedPlacesState.TryFromJson("[]", out VisitedPlacesState? state, out string error));
        Assert.Null(state);
        Assert.NotEmpty(error);
        var ledger = new VisitedPlaceLedger(Seed);
        Assert.False(ledger.TryLoadJson("{bad", out string loadError));
        Assert.NotEmpty(loadError);
        Assert.Empty(ledger.Places);
    }

    [Fact]
    public void Normalize_DropsBrokenDuplicatesAndClampsEverything()
    {
        var state = new VisitedPlacesState
        {
            SchemaVersion = 0,
            WorldSeed = 999,
            ReturnPinId = "missing",
            Places = new List<VisitedPlace>
            {
                null!,
                new VisitedPlace { Id = "", Kind = VisitedPlaceKind.Custom, Name = "" },
                new VisitedPlace { Id = "dup", Kind = (VisitedPlaceKind)999, Name = "плохой" },
                new VisitedPlace
                {
                    Id = "dup",
                    Kind = VisitedPlaceKind.Planet,
                    Name = "  Имя\u0002 ",
                    VisitCount = 0,
                    FirstVisitGameTime = double.NaN,
                    LastVisitGameTime = 9999999999999999.0,
                    VisitHistory = new List<double> { double.NaN, 5.0, -1.0, 5.0, 7.0 },
                    Note = new string('n', 500),
                    ColorHex = "bad",
                    IconKey = "",
                    Offers = new List<VisitedPlaceOffer>
                    {
                        null!,
                        new VisitedPlaceOffer { Kind = (VisitedPlaceOfferKind)999, Text = "x" },
                        new VisitedPlaceOffer { Kind = VisitedPlaceOfferKind.Trader, Text = " " },
                        new VisitedPlaceOffer { Kind = VisitedPlaceOfferKind.Trader, Text = "Т" },
                        new VisitedPlaceOffer { Kind = VisitedPlaceOfferKind.Trader, Text = "Т" },
                    },
                },
                new VisitedPlace { Id = "dup", Kind = VisitedPlaceKind.System, Name = "дубликат" },
                new VisitedPlace { Id = "coords", Kind = VisitedPlaceKind.Coordinates, Name = "Точка", X = double.NaN, Y = 2.0, Z = double.PositiveInfinity },
            },
        };
        VisitedPlacesState normalized = state.Normalize(Seed, out VisitedPlacesReport report);
        Assert.Equal(VisitedPlacesState.CurrentSchemaVersion, normalized.SchemaVersion);
        Assert.Equal(Seed, normalized.WorldSeed);
        Assert.True(report.SchemaClamped);
        Assert.True(report.ReturnPinCleared);
        Assert.Equal(string.Empty, normalized.ReturnPinId);
        Assert.True(report.DroppedPlaces >= 2);
        Assert.True(report.DuplicatePlaces >= 1);
        Assert.True(report.OffersTrimmed >= 3);
        Assert.Equal(2, normalized.Places.Count);
        VisitedPlace planet = normalized.Places.First(p => p.Kind == VisitedPlaceKind.Planet);
        Assert.Equal("Имя", planet.Name);
        Assert.Equal(1, planet.VisitCount);
        Assert.Equal(0.0, planet.FirstVisitGameTime, 9);
        Assert.Equal(PlaceVisitRules.MaxGameTime, planet.LastVisitGameTime, 9);
        Assert.True(planet.VisitHistory.Count <= PlaceVisitRules.MaxHistory);
        Assert.All(planet.VisitHistory, v => Assert.False(double.IsNaN(v)));
        Assert.Equal(PlaceVisitRules.MaxNoteLength, planet.Note.Length);
        Assert.Equal(PlaceVisitRules.DefaultColorHex(VisitedPlaceKind.Planet), planet.ColorHex);
        Assert.Equal(PlaceVisitRules.DefaultIconKey(VisitedPlaceKind.Planet), planet.IconKey);
        Assert.Single(planet.Offers);
        VisitedPlace coords = normalized.Places.First(p => p.Id == "coords");
        Assert.Equal(0.0, coords.X, 9);
        Assert.Equal(2.0, coords.Y, 9);
        Assert.Equal(0.0, coords.Z, 9);
        Assert.NotEmpty(normalized.Clamped().Places);
    }

    [Fact]
    public void Normalize_EnforcesMaxPlacesAndValidReturnPin()
    {
        var state = new VisitedPlacesState { WorldSeed = Seed, ReturnPinId = "keep-0" };
        for (int i = 0; i < PlaceVisitRules.MaxPlaces + 10; i++)
        {
            state.Places.Add(new VisitedPlace
            {
                Id = "keep-" + i,
                Kind = VisitedPlaceKind.System,
                Name = "С" + i,
                VisitCount = 1,
                FirstVisitGameTime = i,
                LastVisitGameTime = i,
                VisitHistory = new List<double> { i },
            });
        }

        VisitedPlacesState normalized = state.Normalize(Seed, out VisitedPlacesReport report);
        Assert.Equal(PlaceVisitRules.MaxPlaces, normalized.Places.Count);
        Assert.Equal(10, report.DroppedPlaces);
        Assert.Equal("keep-0", normalized.ReturnPinId);
        Assert.False(report.ReturnPinCleared);
    }

    [Fact]
    public void Ledger_TryLoadJson_LoadsNormalizedState()
    {
        var ledger = new VisitedPlaceLedger(Seed);
        VisitedPlace place = ledger.RecordVisit(SystemVisit(4, "Четыре", 5.0), out _)!;
        ledger.SetNote(place.Id, "заметка");
        ledger.SetReturnPin(place.Id);
        string json = ledger.ToJson();

        var loaded = new VisitedPlaceLedger(Seed);
        Assert.True(loaded.TryLoadJson(json, out string error));
        Assert.Empty(error);
        Assert.Single(loaded.Places);
        Assert.Equal(place.Id, loaded.ReturnPinId);
        Assert.Equal("заметка", loaded.Places[0].Note);
        Assert.Equal(1, loaded.Places[0].VisitCount);
    }

    [Fact]
    public void Attractors_VisitedPlaceUsesSeamlessAnchor()
    {
        var layer = new AttractorLayer(Seed);
        AttractorNode node = layer.FindBySigned(-33)!;
        PlaceVisitEvent visit = PlaceVisitRules.ForAttractor(node, 77.0);
        Assert.Equal(AttractorSeamless.AnchorStableKey(-33), visit.AnchorKey);
        Assert.Equal(AttractorSeamless.AnchorId(-33), DarkSpace.Core.Seamless.WorldAnchorId.FromStableKey(AttractorSeamless.AnchorStableKey(-33)));
        var ledger = new VisitedPlaceLedger(Seed);
        VisitedPlace place = ledger.RecordVisit(visit, out _)!;
        Assert.Equal(VisitedPlaceKind.Attractor, place.Kind);
        Assert.Equal(-33, place.AttractorIndex);
        Assert.Equal(AttractorSeamless.AnchorStableKey(-33), place.AnchorKey);
        Assert.Equal(77.0, place.LastVisitGameTime);
        Assert.Equal(node.X, place.X, 9);
    }

    [Fact]
    public void NavigationSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string dir = System.IO.Path.Combine(root!, "src", "Core", "Navigation");
        string[] files = System.IO.Directory.GetFiles(dir, "*.cs");
        Assert.NotEmpty(files);
        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "HashCode.Combine",
            "GetHashCode",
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

        Assert.Contains(files, f => f.EndsWith("NavigationTarget.cs", StringComparison.Ordinal));
        Assert.Contains(files, f => f.EndsWith("TravelPlan.cs", StringComparison.Ordinal));
        Assert.Contains(files, f => f.EndsWith("CreativeTravel.cs", StringComparison.Ordinal));
        Assert.Contains(files, f => f.EndsWith("NavigationSession.cs", StringComparison.Ordinal));
        Assert.Contains(files, f => f.EndsWith("VisitedPlace.cs", StringComparison.Ordinal));
        Assert.Contains(files, f => f.EndsWith("VisitedPlaceLedger.cs", StringComparison.Ordinal));
        Assert.Contains(files, f => f.EndsWith("VisitedPlacesState.cs", StringComparison.Ordinal));
    }

    [Fact]
    public void Determinism_SameOperationsProduceSameJson()
    {
        string Build()
        {
            var ledger = new VisitedPlaceLedger(Seed);
            ledger.RecordVisit(PlaceVisitRules.ForSystem(0, 0, "Дом", 1.5) with { Note = "старт" }, out _);
            ledger.RecordVisit(PlaceVisitRules.ForPlanet(0, 0, 1, "Планета", 2.5) with
            {
                Offers = new[] { new VisitedPlaceOffer { Kind = VisitedPlaceOfferKind.Resource, Text = "лёд" } },
            }, out _);
            ledger.RecordVisit(PlaceVisitRules.ForSystem(0, 0, "Дом", 3.5), out _);
            VisitedPlace place = ledger.Places[1];
            ledger.SetReturnPin(place.Id);
            ledger.SetPinned(place.Id, true);
            ledger.RecordVisit(PlaceVisitRules.ForCoordinates("Точка", 2.0, 4.0, 6.0, 4.5), out _);
            return ledger.ToJson();
        }

        Assert.Equal(Build(), Build());
    }

    [Fact]
    public void Planning_FromReturnPin_CreatesCancelableSession()
    {
        var map = new UniverseMapModel(Seed);
        var ledger = new VisitedPlaceLedger(Seed);
        VisitedPlace place = ledger.RecordVisit(PlaceVisitRules.ForPlanet(0, 0, 2, "Вернуться", 9.0), out _)!;
        ledger.SetReturnPin(place.Id);
        var order = new MapTravelOrder
        {
            Target = ledger.ReturnTarget!,
            Capability = TravelCapabilityCatalog.Starter,
            GalaxyIndex = 0,
            SystemIndex = 0,
            Source = "visited",
            GameTime = 20.0,
        };
        NavigationIntent intent = NavigationIntent.FromOrder(order, TravelPlanner.Plan(map, order));
        var session = new NavigationSession(intent);
        Assert.Equal("visited", intent.Source);
        Assert.StartsWith("nav:", intent.IntentId, StringComparison.Ordinal);
        Assert.NotNull(intent.Target.NodeId);
        Assert.True(session.Plan.IsFeasible, session.Plan.Message);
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
