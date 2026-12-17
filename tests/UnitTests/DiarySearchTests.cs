using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using DarkSpace.Core.Diary;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты полнотекстового поиска, фильтров, сортировок и группировок дневника Phase 1.</summary>
public sealed class DiarySearchTests
{
    private const ulong WorldSeed = 515_151UL;

    [Fact]
    public void FullText_RequiresAllTermsAndIgnoresCase()
    {
        DiaryStore store = BuildStore();

        DiarySearchResult both = DiarySearchEngine.Search(store, new DiarySearchRequest { Text = "МАЯК долг" });
        Assert.Equal(new[] { 1UL, 4UL }.OrderBy(id => id).ToArray(), both.Hits.Select(h => h.Entry.Id).OrderBy(id => id).ToArray());
        Assert.Equal(2, both.TotalMatched);
        Assert.Contains("маяк", both.Terms, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("долг", both.Terms, StringComparer.OrdinalIgnoreCase);

        DiarySearchResult missing = DiarySearchEngine.Search(store, new DiarySearchRequest { Text = "маяк несуществующееслово" });
        Assert.Empty(missing.Hits);
        Assert.Equal(0, missing.TotalMatched);
        Assert.Empty(missing.Groups);
    }

    [Fact]
    public void FullText_QuotedPhraseMatchesExactOrderAndSkipsControlCharacters()
    {
        DiaryStore store = BuildStore();

        DiarySearchResult forward = DiarySearchEngine.Search(store, new DiarySearchRequest { Text = "\"долг архитектору\"" });
        Assert.Single(forward.Hits);
        Assert.Equal(1UL, forward.Hits[0].Entry.Id);

        DiarySearchResult reversed = DiarySearchEngine.Search(store, new DiarySearchRequest { Text = "\"архитектору долг\"" });
        Assert.Empty(reversed.Hits);

        DiarySearchResult combined = DiarySearchEngine.Search(store, new DiarySearchRequest { Text = "маяк \"долг архитектору\"" });
        Assert.Single(combined.Hits);
        Assert.Equal(1UL, combined.Hits[0].Entry.Id);
    }

    [Fact]
    public void Relevance_RanksTitleMatchesHigherAndTieBreaksBySort()
    {
        DiaryStore store = BuildStore();

        DiarySearchResult ranked = DiarySearchEngine.Search(store, new DiarySearchRequest { Text = "маяк" });
        Assert.Equal(3, ranked.Hits.Count);
        Assert.Equal(1UL, ranked.Hits[0].Entry.Id);
        Assert.True(ranked.Hits[0].Score > ranked.Hits[1].Score);
        Assert.True(ranked.Hits[0].Score > ranked.Hits[2].Score);

        DiarySearchResult newest = DiarySearchEngine.Search(store, new DiarySearchRequest
        {
            Text = "маяк",
            RankByRelevance = false,
            Sort = DiarySortOrder.NewestFirst,
        });
        Assert.Equal(4UL, newest.Hits[0].Entry.Id);
        Assert.Equal(2UL, newest.Hits[1].Entry.Id);
        Assert.Equal(1UL, newest.Hits[2].Entry.Id);
    }

    [Fact]
    public void Filters_ApplyKindPinColorChapterToneParticipantPlaceAndRange()
    {
        DiaryStore store = BuildStore();

        Assert.Equal(new[] { 3UL }, Ids(store, new DiarySearchRequest { Kind = DiaryEntryKind.Auto }));
        Assert.Equal(new[] { 1UL }, Ids(store, new DiarySearchRequest { Pinned = true }));
        Assert.Equal(new[] { 4UL, 2UL }, Ids(store, new DiarySearchRequest { Pinned = false, Kind = DiaryEntryKind.Manual }));
        Assert.Equal(new[] { 4UL, 1UL }, Ids(store, new DiarySearchRequest { Color = DiaryNoteColor.Cyan }));
        Assert.Equal(new[] { 4UL, 1UL }, Ids(store, new DiarySearchRequest { Chapter = "  глава 1 " }));
        Assert.Equal(new[] { 4UL, 1UL }, Ids(store, new DiarySearchRequest { Tone = DiaryTone.DryLog, Kind = DiaryEntryKind.Manual }));
        Assert.Equal(new[] { 2UL }, Ids(store, new DiarySearchRequest { Tone = DiaryTone.TiredPilot }));
        Assert.Equal(new[] { 1UL }, Ids(store, new DiarySearchRequest { Participant = "ксения" }));
        Assert.Equal(new[] { 3UL, 1UL }, Ids(store, new DiarySearchRequest { SystemIndex = 7, PlanetIndex = 2 }));
        Assert.Equal(new[] { 3UL, 2UL }, Ids(store, new DiarySearchRequest { FromSecond = 2_000, ToSecond = 3_000 }));
        Assert.Equal(new[] { 1UL }, Ids(store, new DiarySearchRequest { MinImportance = DiaryImportance.Major, Kind = DiaryEntryKind.Manual, Pinned = true }));
        Assert.Equal(new[] { 4UL }, Ids(store, new DiarySearchRequest { MinImportance = DiaryImportance.Notable, Kind = DiaryEntryKind.Manual, Pinned = false }));
        Assert.Equal(new[] { 4UL, 1UL }, Ids(store, new DiarySearchRequest { Tag = "ДОЛГ" }).Concat(Ids(store, new DiarySearchRequest { Tag = "секрет" })).OrderByDescending(id => id).ToArray());
    }

    [Fact]
    public void Sorts_OrderByNewestOldestImportanceAndTitle()
    {
        DiaryStore store = BuildStore();
        var manual = new DiarySearchRequest { Kind = DiaryEntryKind.Manual, RankByRelevance = false };

        Assert.Equal(new[] { 4UL, 2UL, 1UL }, Ids(store, manual));
        Assert.Equal(new[] { 1UL, 2UL, 4UL }, Ids(store, new DiarySearchRequest { Kind = DiaryEntryKind.Manual, Sort = DiarySortOrder.OldestFirst }));
        Assert.Equal(new[] { 1UL, 4UL, 2UL }, Ids(store, new DiarySearchRequest { Kind = DiaryEntryKind.Manual, Sort = DiarySortOrder.ImportanceFirst }));
        Assert.Equal(new[] { 2UL, 1UL, 4UL }, Ids(store, new DiarySearchRequest { Kind = DiaryEntryKind.Manual, Sort = DiarySortOrder.TitleFirst }));

        Assert.Equal(new[] { 4UL, 3UL, 2UL, 1UL }, Ids(store, new DiarySearchRequest { Sort = DiarySortOrder.NewestFirst }));
        Assert.Equal(new[] { 3UL, 1UL, 4UL, 2UL }, Ids(store, new DiarySearchRequest { Sort = DiarySortOrder.ImportanceFirst }));
    }

    [Fact]
    public void Grouping_BuildsDeterministicGroupsInFirstAppearanceOrder()
    {
        DiaryStore store = BuildStore();

        DiarySearchResult chapters = DiarySearchEngine.Search(store, new DiarySearchRequest
        {
            Kind = DiaryEntryKind.Manual,
            GroupBy = DiaryGroupBy.Chapter,
        });
        Assert.Equal(new[] { "Глава 1", "Глава 2" }, chapters.Groups.Select(g => g.Title).ToArray());
        Assert.Equal(new[] { 4UL, 1UL }, chapters.Groups[0].Hits.Select(h => h.Entry.Id).ToArray());
        Assert.Equal(new[] { 2UL }, chapters.Groups[1].Hits.Select(h => h.Entry.Id).ToArray());

        DiarySearchResult days = DiarySearchEngine.Search(store, new DiarySearchRequest { GroupBy = DiaryGroupBy.Day });
        Assert.Equal(new[] { "День 1", "День 0" }, days.Groups.Select(g => g.Title).ToArray());
        Assert.Equal(new[] { 4UL }, days.Groups[0].Hits.Select(h => h.Entry.Id).ToArray());
        Assert.Equal(new[] { 3UL, 2UL, 1UL }, days.Groups[1].Hits.Select(h => h.Entry.Id).ToArray());

        DiarySearchResult places = DiarySearchEngine.Search(store, new DiarySearchRequest
        {
            Kind = DiaryEntryKind.Manual,
            GroupBy = DiaryGroupBy.Place,
        });
        Assert.Equal(3, places.Groups.Count);
        Assert.Equal(Places.At(12, 0).FormatShort(), places.Groups[0].Title);
        Assert.Equal(Places.At(9, 1).FormatShort(), places.Groups[1].Title);
        Assert.Equal(Places.At(7, 2).FormatShort(), places.Groups[2].Title);

        DiarySearchResult importance = DiarySearchEngine.Search(store, new DiarySearchRequest
        {
            Kind = DiaryEntryKind.Manual,
            GroupBy = DiaryGroupBy.Importance,
        });
        Assert.Equal(new[] { "Важное", "Заметка", "Крупное" }, importance.Groups.Select(g => g.Title).ToArray());

        DiarySearchResult kinds = DiarySearchEngine.Search(store, new DiarySearchRequest { GroupBy = DiaryGroupBy.Kind });
        Assert.Equal(new[] { "Ручные записи", "Автозаписи" }, kinds.Groups.Select(g => g.Title).ToArray());

        DiarySearchResult tones = DiarySearchEngine.Search(store, new DiarySearchRequest
        {
            Kind = DiaryEntryKind.Manual,
            GroupBy = DiaryGroupBy.Tone,
        });
        Assert.Equal(new[] { DiaryText.ToneLabel(DiaryTone.DryLog), DiaryText.ToneLabel(DiaryTone.TiredPilot) }, tones.Groups.Select(g => g.Title).ToArray());

        DiarySearchResult tags = DiarySearchEngine.Search(store, new DiarySearchRequest
        {
            Kind = DiaryEntryKind.Manual,
            GroupBy = DiaryGroupBy.Tag,
        });
        Assert.Equal(new[] { "#секрет", "#торговля", "#план" }, tags.Groups.Select(g => g.Title).ToArray());
    }

    [Fact]
    public void Limit_AppliesToHitsAndGroupsButKeepsTotalMatched()
    {
        DiaryStore store = BuildStore();

        DiarySearchResult limited = DiarySearchEngine.Search(store, new DiarySearchRequest
        {
            Limit = 2,
            GroupBy = DiaryGroupBy.Kind,
        });

        Assert.Equal(2, limited.Returned);
        Assert.Equal(4, limited.TotalMatched);
        Assert.Equal(new[] { 4UL, 3UL }, limited.Hits.Select(h => h.Entry.Id).ToArray());
        Assert.Equal(2, limited.Groups.Count);
        Assert.All(limited.Groups, group => Assert.Equal(1, group.Count));
    }

    [Fact]
    public void EmptyStore_AndNoMatch_ReturnEmptyResult()
    {
        var store = new DiaryStore();
        DiarySearchResult empty = DiarySearchEngine.Search(store, new DiarySearchRequest { Text = "что-то", GroupBy = DiaryGroupBy.Chapter, Limit = 5 });
        Assert.False(empty.HasResults);
        Assert.Empty(empty.Hits);
        Assert.Empty(empty.Groups);
        Assert.Equal(0, empty.TotalMatched);
        Assert.Equal(0, empty.Returned);

        DiarySearchResult none = DiarySearchEngine.Search(BuildStore(), new DiarySearchRequest { Text = "абракадабра" });
        Assert.False(none.HasResults);
        Assert.Empty(none.Groups);
    }

    [Fact]
    public void ParseTerms_HandlesQuotesWhitespaceControlAndMaxTerms()
    {
        Assert.Empty(DiarySearchEngine.ParseTerms(null));
        Assert.Empty(DiarySearchEngine.ParseTerms("   "));
        Assert.Equal(new[] { "маяк", "долг" }, DiarySearchEngine.ParseTerms("  маяк\tдолг ").ToArray());
        Assert.Equal(new[] { "долг архитектору", "маяк" }, DiarySearchEngine.ParseTerms("\"долг архитектору\" маяк").ToArray());
        Assert.Equal(new[] { "без кавычек" }, DiarySearchEngine.ParseTerms("\"без кавычек").ToArray());
        Assert.Single(DiarySearchEngine.ParseTerms("маяк\u0001\u0002").ToArray());

        string many = string.Join(" ", Enumerable.Range(0, DiarySearchEngine.MaxTerms + 5).Select(i => "t" + i));
        IReadOnlyList<string> terms = DiarySearchEngine.ParseTerms(many);
        Assert.Equal(DiarySearchEngine.MaxTerms, terms.Count);
    }

    [Fact]
    public void Search_IsDeterministicAcrossCultures()
    {
        DiaryStore store = BuildStore();
        CultureInfo original = CultureInfo.CurrentCulture;
        CultureInfo originalUi = CultureInfo.CurrentUICulture;
        try
        {
            string? baseline = null;
            foreach (string name in new[] { "en-US", "ru-RU", "de-DE", "fr-FR" })
            {
                var culture = new CultureInfo(name);
                CultureInfo.CurrentCulture = culture;
                CultureInfo.CurrentUICulture = culture;
                DiarySearchResult result = DiarySearchEngine.Search(store, new DiarySearchRequest
                {
                    Text = "маяк долг",
                    GroupBy = DiaryGroupBy.Day,
                    Sort = DiarySortOrder.NewestFirst,
                });
                string snapshot = string.Join("|", result.Hits.Select(h => h.Entry.Id + ":" + h.Score))
                    + "#" + string.Join("|", result.Groups.Select(g => g.Key + ":" + g.Title + ":" + g.Count))
                    + "#" + result.TotalMatched.ToString(CultureInfo.InvariantCulture);
                baseline ??= snapshot;
                Assert.Equal(baseline, snapshot);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
            CultureInfo.CurrentUICulture = originalUi;
        }
    }

    private static ulong[] Ids(DiaryStore store, DiarySearchRequest request)
        => DiarySearchEngine.Search(store, request).Hits.Select(h => h.Entry.Id).ToArray();

    private static DiaryStore BuildStore()
    {
        var state = new DiaryState(WorldSeed, new DiaryAutoWriterConfig { MaxEntriesPerHour = 0, Verbosity = DiaryVerbosity.Gossipy }, 64);

        state.Tone = DiaryTone.DryLog;
        DiaryManualNotes.Create(state, new DiaryNoteDraft
        {
            Title = "Маяк на орбите",
            Body = "Долг Архитектору растёт, а маяк всё ещё горит",
            Tags = new[] { "план", "долг" },
            IsPinned = true,
            Color = DiaryNoteColor.Cyan,
            Chapter = "Глава 1",
            Importance = DiaryImportance.Major,
            Mood = DiaryMood.Neutral,
            Place = Places.At(7, 2),
            Participants = new[] { "Ксения" },
            GameSecond = 1_000,
        });

        state.Tone = DiaryTone.TiredPilot;
        DiaryManualNotes.Create(state, new DiaryNoteDraft
        {
            Title = "Заметка о рынке",
            Body = "Купил маяк и продал топливо, снова в минусе",
            Tags = new[] { "торговля" },
            Color = DiaryNoteColor.Rose,
            Chapter = "Глава 2",
            Importance = DiaryImportance.Minor,
            Place = Places.At(9, 1),
            Participants = new[] { "Торговец" },
            GameSecond = 2_000,
        });

        state.Tone = DiaryTone.Pirate;
        DiaryWriteResult auto = state.RecordEvent(DiaryEvent.Create(
            DiaryEventKind.CrewDeath,
            3_000,
            Places.At(7, 2),
            participants: new[] { "Пилот" },
            source: DiaryEventSource.World,
            sourceKey: "crew:1"));
        Assert.True(auto.Written);

        state.Tone = DiaryTone.DryLog;
        DiaryManualNotes.Create(state, new DiaryNoteDraft
        {
            Title = "Секретная система",
            Body = "Маяк погас, но долг остался в журнале",
            Tags = new[] { "секрет" },
            Color = DiaryNoteColor.Cyan,
            Chapter = "Глава 1",
            Importance = DiaryImportance.Notable,
            Place = Places.At(12, 0),
            GameSecond = 90_000,
        });

        return state.Store;
    }

    private static class Places
    {
        public static DiaryPlace At(int system, int planet)
            => new(1, 3, system, planet, -1, systemName: "Система " + system, planetName: "Планета " + planet);
    }
}
