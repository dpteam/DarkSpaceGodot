using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Diary;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты голоса/тонов и экспорта сводки Phase 1.</summary>
public sealed class DiaryVoiceExportTests
{
    private const ulong WorldSeed = 939_393UL;

    [Fact]
    public void Voice_AllTonesAndSlotsProduceSafeDeterministicLines()
    {
        foreach (DiaryTone tone in Enum.GetValues<DiaryTone>())
        {
            foreach (DiaryVoiceSlot slot in Enum.GetValues<DiaryVoiceSlot>())
            {
                Assert.True(DiaryVoice.Patterns(tone, slot).Count >= 4);

                string first = DiaryVoice.Line(tone, slot, WorldSeed, 12_345, 0);
                string again = DiaryVoice.Line(tone, slot, WorldSeed, 12_345, 0);
                Assert.Equal(first, again);
                Assert.False(string.IsNullOrWhiteSpace(first));
                Assert.True(first.Length <= DiaryEntry.MaxTitleLength);
                Assert.DoesNotContain("\n", first, StringComparison.Ordinal);
                foreach (char c in first)
                {
                    Assert.False(char.IsControl(c));
                }
            }
        }

        var greetings = new HashSet<string>(StringComparer.Ordinal);
        for (int salt = 0; salt < 12; salt++)
        {
            greetings.Add(DiaryVoice.Greeting(DiaryTone.Pirate, WorldSeed, 1_000, salt));
        }

        Assert.True(greetings.Count > 1, "Детерминированный выбор должен давать разные реплики при разных солях.");
    }

    [Fact]
    public void Voice_TonesDifferAndCycleThroughAllSix()
    {
        DiaryTone tone = DiaryTone.DryLog;
        var seen = new List<DiaryTone>();
        for (int i = 0; i < 6; i++)
        {
            seen.Add(tone);
            tone = DiaryVoice.CycleTone(tone, 1);
        }

        Assert.Equal(6, seen.Distinct().Count());
        Assert.Equal(DiaryTone.DryLog, tone);
        Assert.Equal(DiaryTone.Pirate, DiaryVoice.CycleTone(DiaryTone.DryLog, -1));

        string dry = DiaryVoice.Greeting(DiaryTone.DryLog, WorldSeed, 500);
        string mad = DiaryVoice.Greeting(DiaryTone.Tabloid, WorldSeed, 500);
        string architect = DiaryVoice.Greeting(DiaryTone.Architect, WorldSeed, 500);
        Assert.NotEqual(dry, mad);
        Assert.NotEqual(dry, architect);
        Assert.NotEqual(mad, architect);
        Assert.Contains(DiaryText.ToneShortLabel(DiaryTone.Pirate), DiaryVoice.Header(DiaryTone.Pirate, WorldSeed, 500), StringComparison.Ordinal);
    }

    [Fact]
    public void Export_PlainTextAndMarkdown_IncludeStatsVoiceEntriesLinksAndChapters()
    {
        DiaryState state = PopulatedState();
        const long now = 20_000;
        string plain = DiaryExport.BuildSummary(state, new DiaryExportOptions { NowSecond = now });
        string markdown = DiaryExport.BuildSummary(state, new DiaryExportOptions { Format = DiaryExportFormat.Markdown, NowSecond = now });
        string json = DiaryExport.BuildSummary(state, new DiaryExportOptions { Format = DiaryExportFormat.Json });

        Assert.Equal(plain, DiaryExport.BuildSummary(state, new DiaryExportOptions { NowSecond = now }));
        Assert.Equal(state.ToJson(), json);
        Assert.Contains("ДНЕВНИК ПИЛОТА", plain, StringComparison.Ordinal);
        Assert.Contains(DiaryText.ToneLabel(state.Tone).ToUpperInvariant(), plain, StringComparison.Ordinal);
        Assert.Contains(DiaryVoice.Greeting(state.Tone, WorldSeed, now), plain, StringComparison.Ordinal);
        Assert.Contains(DiaryVoice.Farewell(state.Tone, WorldSeed, now), plain, StringComparison.Ordinal);
        Assert.Contains("Период:", plain, StringComparison.Ordinal);
        Assert.Contains("Записи:", plain, StringComparison.Ordinal);
        Assert.Contains("ручных 2", plain, StringComparison.Ordinal);
        Assert.Contains("авто 1", plain, StringComparison.Ordinal);
        Assert.Contains("Глава 1", plain, StringComparison.Ordinal);
        Assert.Contains("План на смену", plain, StringComparison.Ordinal);
        Assert.Contains("Связи: чат: chat:42", plain, StringComparison.Ordinal);
        Assert.Contains("достижение: first_steps", plain, StringComparison.Ordinal);
        Assert.Contains("достижение", plain, StringComparison.Ordinal);

        Assert.StartsWith("# Дневник пилота", markdown, StringComparison.Ordinal);
        Assert.Contains("## Глава: Глава 1", markdown, StringComparison.Ordinal);
        Assert.Contains("### План на смену", markdown, StringComparison.Ordinal);
        Assert.Contains("> " + DiaryVoice.Greeting(DiaryTone.TiredPilot, WorldSeed, now), markdown, StringComparison.Ordinal);
        Assert.Contains("- Период:", markdown, StringComparison.Ordinal);
        Assert.Contains("Связи: чат: chat:42", markdown, StringComparison.Ordinal);
    }

    [Fact]
    public void Export_EntryOrderIsChronologicalAndSelectionPrefersPinnedAndImportant()
    {
        DiaryState state = NewState();
        DiaryEntry pinned = DiaryManualNotes.Create(state, new DiaryNoteDraft { Title = "Закреплённая ранняя", Body = "1", GameSecond = 100, IsPinned = true, Importance = DiaryImportance.Trivial });
        DiaryEntry major = DiaryManualNotes.Create(state, new DiaryNoteDraft { Title = "Крупная средняя", Body = "2", GameSecond = 200, Importance = DiaryImportance.Major });
        DiaryEntry skippedA = DiaryManualNotes.Create(state, new DiaryNoteDraft { Title = "Пропуск А", Body = "3", GameSecond = 300, Importance = DiaryImportance.Minor });
        DiaryEntry skippedB = DiaryManualNotes.Create(state, new DiaryNoteDraft { Title = "Пропуск Б", Body = "4", GameSecond = 400, Importance = DiaryImportance.Minor });
        DiaryEntry newest = DiaryManualNotes.Create(state, new DiaryNoteDraft { Title = "Новая заметка", Body = "5", GameSecond = 500, Importance = DiaryImportance.Minor });

        DiaryExportInfo info = DiaryExport.Export(state, new DiaryExportOptions { MaxEntries = 3, NowSecond = 600 }, out string summary);

        Assert.Equal(3, info.EntryCount);
        Assert.Equal(2, info.Skipped);
        Assert.True(summary.IndexOf(pinned.Title, StringComparison.Ordinal) >= 0);
        Assert.True(summary.IndexOf(major.Title, StringComparison.Ordinal) > summary.IndexOf(pinned.Title, StringComparison.Ordinal));
        Assert.True(summary.IndexOf(newest.Title, StringComparison.Ordinal) > summary.IndexOf(major.Title, StringComparison.Ordinal));
        Assert.DoesNotContain(skippedA.Title, summary, StringComparison.Ordinal);
        Assert.DoesNotContain(skippedB.Title, summary, StringComparison.Ordinal);
    }

    [Fact]
    public void Export_FiltersByKindPinAndChapter()
    {
        DiaryState state = PopulatedState();
        DiaryEntry autoEntry = state.Store.Query(new DiaryQuery { Kind = DiaryEntryKind.Auto })[0];

        DiaryExportInfo manualInfo = DiaryExport.Export(state, new DiaryExportOptions { IncludeAuto = false, NowSecond = 20_000 }, out string manualOnly);
        Assert.Equal(2, manualInfo.EntryCount);
        Assert.Contains("План на смену", manualOnly, StringComparison.Ordinal);
        Assert.Contains("Секретная заметка", manualOnly, StringComparison.Ordinal);
        Assert.DoesNotContain(autoEntry.Title, manualOnly, StringComparison.Ordinal);

        DiaryExportInfo autoInfo = DiaryExport.Export(state, new DiaryExportOptions { IncludeManual = false, NowSecond = 20_000 }, out string autoOnly);
        Assert.Equal(1, autoInfo.EntryCount);
        Assert.DoesNotContain("План на смену", autoOnly, StringComparison.Ordinal);
        Assert.Contains(autoEntry.Title, autoOnly, StringComparison.Ordinal);

        string pinnedOnly = DiaryExport.BuildSummary(state, new DiaryExportOptions { PinnedOnly = true, NowSecond = 20_000 });
        Assert.Contains("План на смену", pinnedOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("Секретная заметка", pinnedOnly, StringComparison.Ordinal);

        string chapterOnly = DiaryExport.BuildSummary(state, new DiaryExportOptions { Chapter = "глава 2", NowSecond = 20_000 });
        Assert.Contains("Секретная заметка", chapterOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("План на смену", chapterOnly, StringComparison.Ordinal);
    }

    [Fact]
    public void Export_TruncatesLongTextAndMasksPrivateData()
    {
        DiaryState state = NewState();
        string body = new string('т', 200) + " ХВОСТ_КОТОРЫЙ_НЕ_ПОПАДЁТ C:\\Users\\Dart\\secret.txt pilot@example.com token=abc123";
        DiaryEntry entry = DiaryManualNotes.Create(state, new DiaryNoteDraft
        {
            Title = "Личное",
            Body = body,
            GameSecond = 100,
            ChatRef = "C:\\Users\\Dart\\chat.log",
        });

        string summary = DiaryExport.BuildSummary(state, new DiaryExportOptions { MaxTextPerEntry = 64, NowSecond = 100 });

        Assert.Contains("…", summary, StringComparison.Ordinal);
        Assert.DoesNotContain("ХВОСТ_КОТОРЫЙ_НЕ_ПОПАДЁТ", summary, StringComparison.Ordinal);
        Assert.DoesNotContain("C:\\Users", summary, StringComparison.Ordinal);
        Assert.DoesNotContain("pilot@example.com", summary, StringComparison.Ordinal);
        Assert.DoesNotContain("token=abc123", summary, StringComparison.Ordinal);
        Assert.DoesNotContain("Dart", summary, StringComparison.Ordinal);
        Assert.True(entry.Id > 0UL);
    }

    [Fact]
    public void Export_ShareExcerpt_IsSafeDeterministicAndSupportsFormats()
    {
        DiaryState state = PopulatedState();
        DiaryEntry note = state.Store.Query(new DiaryQuery { Tag = "план" })[0];
        var options = new DiaryExportOptions { NowSecond = 20_000 };

        string excerpt = DiaryExport.BuildShareExcerpt(state, note.Id, options);
        string again = DiaryExport.BuildShareExcerpt(state, note.Id, options);

        Assert.Equal(excerpt, again);
        Assert.Contains(note.Title, excerpt, StringComparison.Ordinal);
        Assert.Contains(note.Text, excerpt, StringComparison.Ordinal);
        Assert.Contains("Заметка", excerpt, StringComparison.Ordinal);
        Assert.Contains("чат: chat:42", excerpt, StringComparison.Ordinal);
        Assert.Contains(DiaryVoice.Farewell(state.Tone, WorldSeed, 20_000, 1), excerpt, StringComparison.Ordinal);
        Assert.DoesNotContain("C:\\Users", excerpt, StringComparison.Ordinal);

        string markdown = DiaryExport.BuildShareExcerpt(state, note.Id, new DiaryExportOptions { Format = DiaryExportFormat.Markdown, NowSecond = 20_000 });
        Assert.StartsWith("## " + note.Title, markdown, StringComparison.Ordinal);

        string json = DiaryExport.BuildShareExcerpt(state, note.Id, new DiaryExportOptions { Format = DiaryExportFormat.Json });
        Assert.StartsWith("{\"id\":", json, StringComparison.Ordinal);
        Assert.Contains("\"title\":\"" + note.Title + "\"", json, StringComparison.Ordinal);
        Assert.Contains("\"color\":", json, StringComparison.Ordinal);
        Assert.Contains("\"isPinned\":", json, StringComparison.Ordinal);

        Assert.Equal(string.Empty, DiaryExport.BuildShareExcerpt(state, 404UL, options));
    }

    [Fact]
    public void Export_EmptyDiary_UsesEmptyHintAndZeroStats()
    {
        DiaryState state = NewState();
        string summary = DiaryExport.BuildSummary(state, new DiaryExportOptions { NowSecond = 0 });

        Assert.Contains("записей пока нет", summary, StringComparison.Ordinal);
        Assert.Contains("всего 0", summary, StringComparison.Ordinal);
        Assert.Contains(DiaryVoice.EmptyHint(state.Tone, WorldSeed, 0), summary, StringComparison.Ordinal);
        Assert.Equal(summary, DiaryExport.BuildSummary(state, new DiaryExportOptions { NowSecond = 0 }));
    }

    [Fact]
    public void FormatEntryStamp_IncludesDatePlaceImportancePinAndChapter()
    {
        DiaryState state = PopulatedState();
        DiaryEntry note = state.Store.Query(new DiaryQuery { Tag = "план" })[0];
        string stamp = DiaryExport.FormatEntryStamp(note);

        Assert.Contains(DiaryText.FormatDate(note.GameSecond), stamp, StringComparison.Ordinal);
        Assert.Contains(note.Place.FormatShort(), stamp, StringComparison.Ordinal);
        Assert.Contains(DiaryText.ImportanceLabel(note.Importance), stamp, StringComparison.Ordinal);
        Assert.Contains("★", stamp, StringComparison.Ordinal);
        Assert.Contains("Глава 1", stamp, StringComparison.Ordinal);
    }

    private static DiaryState PopulatedState()
    {
        DiaryState state = NewState();
        state.Tone = DiaryTone.TiredPilot;
        DiaryManualNotes.Create(state, new DiaryNoteDraft
        {
            Title = "План на смену",
            Body = "Вернуть долг Архитектору",
            Tags = new[] { "план" },
            IsPinned = true,
            Color = DiaryNoteColor.Cyan,
            Chapter = "Глава 1",
            Importance = DiaryImportance.Major,
            GameSecond = 500,
            Place = Place(),
            Participants = new[] { "Ксения" },
            ChatRef = "chat:42",
            AchievementId = "first_steps",
        });
        DiaryManualNotes.Create(state, new DiaryNoteDraft
        {
            Title = "Секретная заметка",
            Body = "Не забыть про маяк",
            Tags = new[] { "секрет" },
            Chapter = "Глава 2",
            GameSecond = 1_500,
            Place = Place(),
        });
        DiaryWriteResult auto = state.RecordEvent(DiaryEvent.Create(
            DiaryEventKind.CrewDeath,
            2_000,
            Place(),
            participants: new[] { "Пилот" },
            source: DiaryEventSource.World,
            sourceKey: "crew:death:1"));
        Assert.True(auto.Written);
        return state;
    }

    private static DiaryState NewState(int capacity = 64)
        => new(
            WorldSeed,
            new DiaryAutoWriterConfig { MaxEntriesPerHour = 0, Verbosity = DiaryVerbosity.Gossipy },
            capacity);

    private static DiaryPlace Place()
        => new(1, 3, 7, 2, -1, systemName: "Sol", planetName: "Земля");
}
