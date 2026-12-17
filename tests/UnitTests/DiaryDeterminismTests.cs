using System;
using System.Globalization;
using System.Linq;
using System.Text;
using DarkSpace.Core.Diary;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты детерминизма Phase 1: одинаковые миры, сиды, культура и игровое время.</summary>
public sealed class DiaryDeterminismTests
{
    private const ulong WorldSeed = 202_606UL;

    [Fact]
    public void IdenticalWorlds_ProduceIdenticalNotesHooksSearchExportAndJson()
    {
        DiaryState first = BuildWorld();
        DiaryState second = BuildWorld();

        Assert.Equal(first.ToJson(), second.ToJson());
        Assert.Equal(DiaryManualNotes.ListChapters(first), DiaryManualNotes.ListChapters(second));
        Assert.Equal(DiaryExport.BuildSummary(first, new DiaryExportOptions { NowSecond = 9_000 }), DiaryExport.BuildSummary(second, new DiaryExportOptions { NowSecond = 9_000 }));
        Assert.Equal(SnapshotSearch(first), SnapshotSearch(second));
        Assert.Equal(first.Store.CaptureEntries().Select(e => e.Seed).ToArray(), second.Store.CaptureEntries().Select(e => e.Seed).ToArray());
        Assert.Equal(first.Store.CaptureEntries().Select(e => e.Fingerprint).ToArray(), second.Store.CaptureEntries().Select(e => e.Fingerprint).ToArray());

        foreach (DiaryTone tone in Enum.GetValues<DiaryTone>())
        {
            foreach (DiaryVoiceSlot slot in Enum.GetValues<DiaryVoiceSlot>())
            {
                Assert.Equal(
                    DiaryVoice.Line(tone, slot, first.WorldSeed, 9_000, 0),
                    DiaryVoice.Line(tone, slot, second.WorldSeed, 9_000, 0));
            }
        }
    }

    [Fact]
    public void DifferentWorldSeeds_ChangeSeedsFingerprintsAndVoice()
    {
        DiaryState first = BuildWorld(WorldSeed);
        DiaryState second = BuildWorld(WorldSeed + 1UL);

        DiaryEntry noteA = first.Store.Query(new DiaryQuery { Tag = "план" })[0];
        DiaryEntry noteB = second.Store.Query(new DiaryQuery { Tag = "план" })[0];
        Assert.NotEqual(noteA.Seed, noteB.Seed);

        DiaryEntry autoA = first.Store.Query(new DiaryQuery { Kind = DiaryEntryKind.Auto })[0];
        DiaryEntry autoB = second.Store.Query(new DiaryQuery { Kind = DiaryEntryKind.Auto })[0];
        Assert.NotEqual(autoA.Fingerprint, autoB.Fingerprint);

        ulong rootA = DiarySeeds.Root(WorldSeed);
        ulong rootB = DiarySeeds.Root(WorldSeed + 1UL);
        Assert.Equal(DiarySeeds.ForEntity(rootA, DiarySeedPurpose.VoiceVariant, "same", 100, 0), DiarySeeds.ForEntity(rootA, DiarySeedPurpose.VoiceVariant, "same", 100, 0));
        Assert.NotEqual(DiarySeeds.ForEntity(rootA, DiarySeedPurpose.VoiceVariant, "same", 100, 0), DiarySeeds.ForEntity(rootB, DiarySeedPurpose.VoiceVariant, "same", 100, 0));
        Assert.NotEqual(DiarySeeds.ForEntity(rootA, DiarySeedPurpose.VoiceVariant, "a", 100, 0), DiarySeeds.ForEntity(rootA, DiarySeedPurpose.VoiceVariant, "b", 100, 0));
        Assert.NotEqual(DiarySeeds.ForEntity(rootA, DiarySeedPurpose.VoiceVariant, "a", 100, 0), DiarySeeds.ForEntity(rootA, DiarySeedPurpose.SummaryVariant, "a", 100, 0));

        var greetingsA = Enumerable.Range(0, 16).Select(i => DiaryVoice.Greeting(DiaryTone.TiredPilot, WorldSeed, 1_000, i)).ToArray();
        var greetingsB = Enumerable.Range(0, 16).Select(i => DiaryVoice.Greeting(DiaryTone.TiredPilot, WorldSeed + 1UL, 1_000, i)).ToArray();
        Assert.NotEqual(greetingsA, greetingsB);
    }

    [Fact]
    public void CultureChange_DoesNotAffectSearchSortExportVoiceOrJson()
    {
        DiaryState state = BuildWorld();
        CultureInfo original = CultureInfo.CurrentCulture;
        CultureInfo originalUi = CultureInfo.CurrentUICulture;
        try
        {
            string? baselineJson = null;
            string? baselineExport = null;
            string? baselineSearch = null;
            string? baselineVoice = null;
            string? baselineStamp = null;
            foreach (string name in new[] { "en-US", "ru-RU", "de-DE", "fr-FR", "invariant" })
            {
                CultureInfo culture = name == "invariant" ? CultureInfo.InvariantCulture : new CultureInfo(name);
                CultureInfo.CurrentCulture = culture;
                CultureInfo.CurrentUICulture = culture;

                string json = state.ToJson();
                string export = DiaryExport.BuildSummary(state, new DiaryExportOptions { NowSecond = 9_000 });
                string search = SnapshotSearch(state);
                string voice = DiaryVoice.Greeting(DiaryTone.Tabloid, state.WorldSeed, 9_000) + "|" + DiaryVoice.Farewell(DiaryTone.Tabloid, state.WorldSeed, 9_000);
                DiaryEntry first = state.Store.CaptureEntries()[0];
                string stamp = DiaryExport.FormatEntryStamp(first);

                baselineJson ??= json;
                baselineExport ??= export;
                baselineSearch ??= search;
                baselineVoice ??= voice;
                baselineStamp ??= stamp;
                Assert.Equal(baselineJson, json);
                Assert.Equal(baselineExport, export);
                Assert.Equal(baselineSearch, search);
                Assert.Equal(baselineVoice, voice);
                Assert.Equal(baselineStamp, stamp);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
            CultureInfo.CurrentUICulture = originalUi;
        }
    }

    [Fact]
    public void TimeFormattingAndCooldowns_UseOnlyGameSeconds()
    {
        Assert.Equal("День 0, 00:00", DiaryText.FormatDate(-10));
        Assert.Equal("День 1, 02:03", DiaryText.FormatDate(86_400 + 2 * 3_600 + 3 * 60));
        Assert.Equal("Д12 14:05", DiaryText.FormatDateShort(12 * 86_400 + 14 * 3_600 + 5 * 60));

        DiaryState state = new(WorldSeed, new DiaryAutoWriterConfig { MaxEntriesPerHour = 0, Verbosity = DiaryVerbosity.Gossipy }, 64);
        var hooks = new DiaryEventHooks(state);
        Assert.True(hooks.FriendMet("f1", "Ася", 1_000, null).Written);
        Assert.Equal(DiaryWriteStatus.Cooldown, hooks.FriendMet("f2", "Борис", 4_599, null).Status);
        Assert.True(hooks.FriendMet("f3", "Вера", 4_600, null).Written);
        Assert.Equal("День 0, 01:16", DiaryText.FormatDate(state.Store.Get(2UL)!.GameSecond));
    }

    private static DiaryState BuildWorld(ulong worldSeed = WorldSeed)
    {
        DiaryState state = new(
            worldSeed,
            new DiaryAutoWriterConfig { MaxEntriesPerHour = 0, Verbosity = DiaryVerbosity.Gossipy },
            64)
        {
            Tone = DiaryTone.DryLog,
        };
        DiaryManualNotes.Create(state, new DiaryNoteDraft
        {
            Title = "Маяк на орбите",
            Body = "Долг Архитектору растёт",
            Tags = new[] { "план", "долг" },
            IsPinned = true,
            Color = DiaryNoteColor.Cyan,
            Chapter = "Глава 1",
            Importance = DiaryImportance.Major,
            GameSecond = 1_000,
            Place = Place(),
            Participants = new[] { "Ксения" },
            ChatRef = "chat:42",
        });
        DiaryManualNotes.Create(state, new DiaryNoteDraft
        {
            Title = "Заметка о рынке",
            Body = "Купил топливо и продал маяк",
            Tags = new[] { "торговля" },
            Chapter = "Глава 2",
            Importance = DiaryImportance.Minor,
            GameSecond = 2_000,
            Place = Place(),
        });
        var hooks = new DiaryEventHooks(state);
        Assert.True(hooks.PlanetVisited("sol-3", "Земля", 5_000, Place()).Written);
        Assert.True(hooks.AchievementUnlocked("first_steps", "Первые шаги", 8_000, Place()).Written);
        return state;
    }

    private static string SnapshotSearch(DiaryState state)
    {
        DiarySearchResult result = DiarySearchEngine.Search(state.Store, new DiarySearchRequest
        {
            Text = "маяк долг",
            Sort = DiarySortOrder.ImportanceFirst,
            GroupBy = DiaryGroupBy.Chapter,
        });
        var builder = new StringBuilder();
        foreach (DiarySearchHit hit in result.Hits)
        {
            builder.Append(hit.Entry.Id).Append(':').Append(hit.Score).Append(';');
        }

        builder.Append('#');
        foreach (DiarySearchGroup group in result.Groups)
        {
            builder.Append(group.Key).Append('=').Append(group.Title).Append(':').Append(group.Count).Append(';');
        }

        return builder.ToString();
    }

    private static DiaryPlace Place()
        => new(1, 3, 7, 2, -1, systemName: "Sol", planetName: "Земля");
}
