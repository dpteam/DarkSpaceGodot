using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Diary;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON schema 1 Phase 1: round-trip, миграция старых записей, ремонт, повреждения и валидатор.</summary>
public sealed class DiaryMigrationTests
{
    private const ulong WorldSeed = 777_001UL;

    [Fact]
    public void JsonRoundTrip_PreservesPhaseOneFieldsAndReportsCleanLoad()
    {
        DiaryState state = PopulatedState();
        string json = DiaryMigration.Save(state);
        Assert.Equal(state.ToJson(), json);

        DiaryState restored = DiaryMigration.Load(json, WorldSeed, out DiaryMigrationReport report);

        Assert.Equal(DiaryLoadStatus.Ok, report.Status);
        Assert.Equal(1, report.FromSchemaVersion);
        Assert.Equal(DiarySaveState.CurrentSchemaVersion, report.ToSchemaVersion);
        Assert.False(report.Migrated);
        Assert.False(report.FutureSchemaClamped);
        Assert.False(report.LegacyEntriesUpgraded);
        Assert.Empty(report.Issues);
        Assert.Equal(2, report.Entries);
        Assert.Equal(json, restored.ToJson());

        DiaryEntry manual = restored.Store.Query(new DiaryQuery { Kind = DiaryEntryKind.Manual })[0];
        Assert.Equal(DiaryNoteColor.Violet, manual.Color);
        Assert.Equal("Глава 1", manual.Chapter);
        Assert.Equal("chat:7", manual.ChatRef);
        Assert.Equal("media:3", manual.MediaRef);
        Assert.Equal("ach_1", manual.AchievementId);
        Assert.Equal("shot:1", manual.ScreenshotRef);
        Assert.Equal("clip:2", manual.RecordingRef);
        Assert.True(manual.IsPinned);

        DiaryEntry auto = restored.Store.Query(new DiaryQuery { Kind = DiaryEntryKind.Auto })[0];
        Assert.Equal(DiaryEventKind.ContractSigned, auto.EventKind);
        Assert.Equal("contract:42:signed", auto.SourceNote);
        Assert.NotEqual(0UL, auto.Fingerprint);
        Assert.Contains("Ok v1->v1", report.Summary, StringComparison.Ordinal);
        Assert.Equal(report.Summary, DiaryMigration.Describe(report));
    }

    [Fact]
    public void LegacyJsonWithoutPhaseOneFields_LoadsDefaultsAndMarksUpgrade()
    {
        string legacy = LegacyJson();

        DiaryState state = DiaryMigration.Load(legacy, WorldSeed, out DiaryMigrationReport report);

        Assert.Equal(DiaryLoadStatus.Ok, report.Status);
        Assert.Equal(1, report.FromSchemaVersion);
        Assert.True(report.LegacyEntriesUpgraded);
        Assert.True(report.Migrated);
        Assert.Empty(report.Issues);
        Assert.Equal(1, state.Store.Count);
        DiaryEntry entry = state.Store.Get(1UL)!;
        Assert.Equal("Старая заметка", entry.Title);
        Assert.Equal("Текст", entry.Text);
        Assert.True(entry.IsPinned);
        Assert.Equal(DiaryNoteColor.Default, entry.Color);
        Assert.Equal(string.Empty, entry.Chapter);
        Assert.Equal(string.Empty, entry.ChatRef);
        Assert.Equal(string.Empty, entry.MediaRef);
        Assert.Equal(string.Empty, entry.AchievementId);
        entry.Validate();

        string upgraded = state.ToJson();
        Assert.Contains("\"chapter\":\"\"", upgraded, StringComparison.Ordinal);
        Assert.Contains("\"color\":0", upgraded, StringComparison.Ordinal);
        Assert.Contains("\"chatRef\":\"\"", upgraded, StringComparison.Ordinal);
        Assert.Contains("\"mediaRef\":\"\"", upgraded, StringComparison.Ordinal);
        Assert.Contains("\"achievementId\":\"\"", upgraded, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingSchemaVersion_IsTreatedAsSchemaZeroAndMigrated()
    {
        string json = PopulatedState().ToJson().Replace("\"schemaVersion\":1,", string.Empty, StringComparison.Ordinal);
        Assert.DoesNotContain("\"schemaVersion\"", json, StringComparison.Ordinal);

        DiaryState state = DiaryMigration.Load(json, WorldSeed, out DiaryMigrationReport report);

        Assert.Equal(DiaryLoadStatus.Ok, report.Status);
        Assert.Equal(0, report.FromSchemaVersion);
        Assert.Equal(DiarySaveState.CurrentSchemaVersion, report.ToSchemaVersion);
        Assert.True(report.Migrated);
        Assert.Equal(2, state.Store.Count);
        Assert.Empty(report.Issues);
    }

    [Fact]
    public void FutureSchema_IsClampedToCurrentAndReported()
    {
        string json = PopulatedState().ToJson().Replace("\"schemaVersion\":1", "\"schemaVersion\":99", StringComparison.Ordinal);

        DiaryState state = DiaryMigration.Load(json, WorldSeed, out DiaryMigrationReport report);

        Assert.Equal(DiaryLoadStatus.Repaired, report.Status);
        Assert.Equal(99, report.FromSchemaVersion);
        Assert.Equal(1, report.ToSchemaVersion);
        Assert.True(report.FutureSchemaClamped);
        Assert.True(report.Migrated);
        Assert.Equal(2, state.Store.Count);
        Assert.Contains("\"schemaVersion\":1", state.ToJson(), StringComparison.Ordinal);
    }

    [Fact]
    public void CorruptOrEmptyJson_ReturnsEmptyDiaryAndNeverThrows()
    {
        foreach (string? json in new[] { null, string.Empty, "   " })
        {
            DiaryState empty = DiaryMigration.Load(json, WorldSeed, out DiaryMigrationReport emptyReport);
            Assert.Equal(DiaryLoadStatus.Empty, emptyReport.Status);
            Assert.Equal(0, emptyReport.FromSchemaVersion);
            Assert.False(emptyReport.Migrated);
            Assert.Empty(emptyReport.Issues);
            Assert.Equal(0, empty.Store.Count);
            Assert.Equal(WorldSeed, empty.WorldSeed);
        }

        foreach (string json in new[] { "{", "null", "[]", "{\"schemaVersion\":1,", "не json" })
        {
            DiaryState damaged = DiaryMigration.Load(json, WorldSeed, out DiaryMigrationReport report);
            Assert.Equal(DiaryLoadStatus.Corrupt, report.Status);
            Assert.Equal(0, report.FromSchemaVersion);
            Assert.Equal(0, damaged.Store.Count);
            Assert.Equal(WorldSeed, damaged.WorldSeed);
            Assert.False(report.Migrated);

            IReadOnlyList<string> issues = DiaryMigration.ValidateJson(json, WorldSeed, out DiaryLoadStatus status);
            Assert.Equal(DiaryLoadStatus.Corrupt, status);
            Assert.NotEmpty(issues);

            DiaryEntry note = DiaryManualNotes.Create(damaged, new DiaryNoteDraft { Title = "После сбоя", Body = "Текст", GameSecond = 1 });
            Assert.Equal(1UL, note.Id);
        }
    }

    [Fact]
    public void InvalidColorOverlongChapterAndPrivateLink_AreRepairedOnLoad()
    {
        DiarySaveState data = DiarySaveState.FromJson(PopulatedState().ToJson());
        DiaryEntryData first = data.Entries[0];
        first.Color = (DiaryNoteColor)99;
        first.Chapter = new string('г', DiaryEntry.MaxChapterLength + 30);
        first.ChatRef = "C:\\Users\\Dart\\secret\\chat.txt";
        first.MediaRef = "   ";
        first.AchievementId = new string('a', DiaryEntry.MaxAchievementIdLength + 5);

        DiaryState state = DiaryMigration.Load(DiarySaveState.ToJson(data), WorldSeed, out DiaryMigrationReport report);

        Assert.Equal(DiaryLoadStatus.Repaired, report.Status);
        Assert.True(report.Migrated);
        DiaryEntry entry = state.Store.Get(first.Id)!;
        Assert.Equal(DiaryNoteColor.Default, entry.Color);
        Assert.Equal(DiaryEntry.MaxChapterLength, entry.Chapter.Length);
        Assert.DoesNotContain("C:\\Users", entry.ChatRef, StringComparison.Ordinal);
        Assert.Equal(string.Empty, entry.MediaRef);
        Assert.Equal(DiaryEntry.MaxAchievementIdLength, entry.AchievementId.Length);
        Assert.Empty(DiarySaveValidator.Validate(state));
    }

    [Fact]
    public void DuplicateAndBrokenEntries_AreRepairedAndSkipped()
    {
        DiaryState source = PopulatedState();
        DiarySaveState data = DiarySaveState.FromJson(source.ToJson());
        DiaryEntryData first = data.Entries[0];
        DiaryEntryData duplicate = DiaryEntryData.FromEntry(DiaryEntry.CreateManual(first.Id, "Дубль", "Тот же id", 999));
        DiaryEntryData broken = DiaryEntryData.FromEntry(DiaryEntry.CreateManual(50, "Битое место", string.Empty, 999));
        broken.Place = new DiaryPlaceData { GalaxyIndex = 1, SectorIndex = 2, SystemIndex = 999_999 };
        data.Entries.Add(duplicate);
        data.Entries.Add(broken);

        DiaryState restored = DiaryMigration.Load(DiarySaveState.ToJson(data), WorldSeed, out DiaryMigrationReport report);

        Assert.Equal(DiaryLoadStatus.Repaired, report.Status);
        Assert.True(report.Migrated);
        Assert.Equal(source.Store.Count, restored.Store.Count);
        Assert.DoesNotContain(restored.Store.CaptureEntries(), e => e.Title == "Дубль");
        Assert.DoesNotContain(restored.Store.CaptureEntries(), e => e.Title == "Битое место");
        Assert.True(restored.Store.NextId > restored.Store.CaptureEntries().Max(e => e.Id));
    }

    [Fact]
    public void Validator_HealthyStateIsClean_AndBrokenEntryIsReported()
    {
        DiaryState state = PopulatedState();
        Assert.Empty(DiarySaveValidator.Validate(state));
        Assert.True(DiarySaveValidator.IsHealthy(state.ToJson(), WorldSeed, out IReadOnlyList<string> healthyIssues));
        Assert.Empty(healthyIssues);
        Assert.NotNull(DiaryMigration.Load(state.ToJson(), WorldSeed, out _));
        Assert.NotEmpty(DiarySaveValidator.Validate(null));

        DiaryEntry broken = DiaryEntry.CreateManual(99, "С лишним отпечатком", "Текст", 100) with { Fingerprint = 7UL };
        state.Store.Add(broken);
        IReadOnlyList<string> issues = DiarySaveValidator.Validate(state);
        Assert.NotEmpty(issues);
        Assert.Contains(issues, issue => issue.Contains("Ручная запись 99", StringComparison.Ordinal));
        Assert.False(DiarySaveValidator.IsHealthy(state.ToJson(), WorldSeed, out _));
    }

    [Fact]
    public void SaveAndReport_AreDeterministicForIdenticalStates()
    {
        DiaryState first = PopulatedState();
        DiaryState second = PopulatedState();
        Assert.Equal(DiaryMigration.Save(first), DiaryMigration.Save(second));

        DiaryState loadedA = DiaryMigration.Load(first.ToJson(), WorldSeed, out DiaryMigrationReport reportA);
        DiaryState loadedB = DiaryMigration.Load(second.ToJson(), WorldSeed, out DiaryMigrationReport reportB);
        Assert.Equal(reportA, reportB);
        Assert.Equal(loadedA.ToJson(), loadedB.ToJson());
        Assert.Equal(DiaryMigration.Save(loadedA), DiaryMigration.Save(loadedA));
    }

    private static DiaryState PopulatedState()
    {
        DiaryState state = new(
            WorldSeed,
            new DiaryAutoWriterConfig { MaxEntriesPerHour = 0, Verbosity = DiaryVerbosity.Gossipy },
            64)
        {
            Tone = DiaryTone.Architect,
        };
        DiaryManualNotes.Create(state, new DiaryNoteDraft
        {
            Title = "План на смену",
            Body = "Долг Архитектору",
            Tags = new[] { "план" },
            IsPinned = true,
            Color = DiaryNoteColor.Violet,
            Chapter = "Глава 1",
            Importance = DiaryImportance.Major,
            Mood = DiaryMood.Proud,
            GameSecond = 500,
            Place = Place(7, 2),
            Participants = new[] { "Ксения" },
            ScreenshotRef = "shot:1",
            RecordingRef = "clip:2",
            ChatRef = "chat:7",
            MediaRef = "media:3",
            AchievementId = "ach_1",
        });

        DiaryWriteResult auto = new DiaryEventHooks(state).ContractSigned("42", "Доставка", 1_500, Place(9, 1), 5_000, "Гильдия");
        Assert.True(auto.Written, "Auto: " + auto.Status);
        return state;
    }

    private static string LegacyJson()
        => "{\"schemaVersion\":1,\"contentVersion\":1,\"rulesetVersion\":1,\"worldSeed\":777001,\"tone\":0,"
            + "\"verbosity\":1,\"capacity\":400,\"nextEntryId\":2,\"addedTotal\":1,\"droppedTotal\":0,"
            + "\"maxEntriesPerHour\":6,\"dedupWindowSeconds\":21600,\"entries\":[{\"id\":1,\"kind\":0,"
            + "\"title\":\"Старая заметка\",\"text\":\"Текст\",\"tags\":[\"старое\"],\"isPinned\":true,"
            + "\"importance\":1,\"importanceScore\":30,\"tone\":0,\"mood\":0,\"gameSecond\":500,"
            + "\"place\":{\"galaxyIndex\":-1,\"sectorIndex\":-1,\"systemIndex\":-1,\"planetIndex\":-1,"
            + "\"bodyIndex\":-1,\"galaxyName\":\"\",\"sectorName\":\"\",\"systemName\":\"\","
            + "\"planetName\":\"\",\"bodyName\":\"\"},\"participants\":[],\"source\":11,\"sourceEventId\":0,"
            + "\"eventKind\":null,\"sourceNote\":\"\",\"screenshotRef\":\"\",\"recordingRef\":\"\","
            + "\"interest01\":1.0,\"fingerprint\":0,\"seed\":42}],\"recentKinds\":[],\"cooldowns\":[],"
            + "\"recentFingerprints\":[],\"writeSeconds\":[]}";

    private static DiaryPlace Place(int system, int planet)
        => new(1, 3, system, planet, -1, systemName: "Sol", planetName: "Земля");
}
