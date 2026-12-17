using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DarkSpace.Core.Diary;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON schema 1: round-trip, клампы, битые данные, культура и запрещённые API.</summary>
public sealed class DiaryJsonTests
{
    private const ulong WorldSeed = 777_001UL;

    [Fact]
    public void RoundTrip_PreservesEntriesSettingsHistoryAndCounters()
    {
        DiaryState state = PopulatedState();
        string json = state.ToJson();

        DiaryLoadStatus status = DiaryState.TryLoad(json, WorldSeed, out DiaryState restored);

        Assert.Equal(DiaryLoadStatus.Ok, status);
        Assert.Equal(state.Store.Count, restored.Store.Count);
        Assert.Equal(DiaryTone.Pirate, restored.Tone);
        Assert.Equal(DiaryVerbosity.Gossipy, restored.Verbosity);
        Assert.Equal(state.Store.Capacity, restored.Store.Capacity);
        Assert.Equal(state.Markov.Count, restored.Markov.Count);
        Assert.Equal(state.Store.NextId, restored.Store.NextId);

        DiaryEntry manual = restored.Store.Query(new DiaryQuery { Kind = DiaryEntryKind.Manual })[0];
        Assert.Equal("План на смену", manual.Title);
        Assert.Equal("Долг Архитектору", manual.Text);
        Assert.Equal(new[] { "план" }, manual.Tags.ToArray());
        Assert.Equal(new[] { "Ксения" }, manual.Participants.ToArray());
        Assert.Equal(Place(7, 2).CanonicalId, manual.Place.CanonicalId);
        Assert.Equal(DiaryImportance.Major, manual.Importance);

        DiaryEntry auto = restored.Store.Query(new DiaryQuery { Kind = DiaryEntryKind.Auto })[0];
        Assert.Equal(DiaryEventKind.CrewDeath, auto.EventKind);
        Assert.Equal(DiaryEventSource.World, auto.Source);
        Assert.Equal("death:1", auto.SourceNote);
        Assert.NotEqual(0UL, auto.Fingerprint);
        Assert.Equal(json, restored.ToJson());
    }

    [Fact]
    public void Json_UsesSchemaOneCamelCaseAndNoTypeNames()
    {
        string json = PopulatedState().ToJson();
        Assert.Contains("\"schemaVersion\":1", json, StringComparison.Ordinal);
        Assert.Contains("\"worldSeed\":777001", json, StringComparison.Ordinal);
        Assert.Contains("\"entries\":[", json, StringComparison.Ordinal);
        Assert.Contains("\"recentKinds\":[", json, StringComparison.Ordinal);
        Assert.Contains("\"isPinned\":", json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"SchemaVersion\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("$type", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Json_IsCultureInvariant()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        CultureInfo originalUi = CultureInfo.CurrentUICulture;
        try
        {
            DiaryState state = PopulatedState();
            string? baseline = null;
            foreach (string name in new[] { "en-US", "ru-RU", "de-DE", "fr-FR" })
            {
                var culture = new CultureInfo(name);
                CultureInfo.CurrentCulture = culture;
                CultureInfo.CurrentUICulture = culture;
                string json = state.ToJson();
                baseline ??= json;
                Assert.Equal(baseline, json);
                Assert.Contains("\"interest01\":", json, StringComparison.Ordinal);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
            CultureInfo.CurrentUICulture = originalUi;
        }
    }

    [Fact]
    public void TryLoad_EmptyOrNullGivesEmptyState()
    {
        foreach (string? json in new[] { null, string.Empty, "   " })
        {
            DiaryLoadStatus status = DiaryState.TryLoad(json, WorldSeed, out DiaryState state);
            Assert.Equal(DiaryLoadStatus.Empty, status);
            Assert.Equal(0, state.Store.Count);
            Assert.Equal(WorldSeed, state.WorldSeed);
        }
    }

    [Fact]
    public void TryLoad_CorruptJsonGivesCorruptAndEmptyState()
    {
        foreach (string json in new[] { "{", "null", "[]", "{\"schemaVersion\":1," })
        {
            DiaryLoadStatus status = DiaryState.TryLoad(json, WorldSeed, out DiaryState state);
            Assert.Equal(DiaryLoadStatus.Corrupt, status);
            Assert.Equal(0, state.Store.Count);
        }
    }

    [Fact]
    public void TryLoad_RepairsOutOfRangeValues()
    {
        DiaryState state = PopulatedState();
        string json = SetJsonProperty(state.ToJson(), "capacity", "1");
        json = SetJsonProperty(json, "maxEntriesPerHour", "9999");
        json = SetJsonProperty(json, "dedupWindowSeconds", "-100");

        DiaryLoadStatus status = DiaryState.TryLoad(json, WorldSeed, out DiaryState restored);

        Assert.Equal(DiaryLoadStatus.Repaired, status);
        Assert.Equal(DiaryStore.MinCapacity, restored.Store.Capacity);
        Assert.Equal(240, restored.Writer.Config.MaxEntriesPerHour);
        Assert.Equal(0L, restored.Writer.Config.DedupWindowSeconds);
    }

    [Fact]
    public void TryLoad_SkipsDuplicateAndBrokenEntries()
    {
        DiaryState state = PopulatedState();
        DiarySaveState data = DiarySaveState.FromJson(state.ToJson());
        DiaryEntryData first = data.Entries[0];
        DiaryEntryData duplicate = DiaryEntryData.FromEntry(DiaryEntry.CreateManual(
            first.Id,
            "Дубль",
            "Тот же id",
            999,
            place: Place(7, 2)));
        DiaryEntryData brokenPlace = DiaryEntryData.FromEntry(DiaryEntry.CreateManual(
            50,
            "Битое место",
            string.Empty,
            999,
            place: Place(7, 2)));
        brokenPlace.Place = new DiaryPlaceData { GalaxyIndex = 1, SectorIndex = 2, SystemIndex = 999_999 };
        data.Entries.Add(duplicate);
        data.Entries.Add(brokenPlace);

        DiaryLoadStatus status = DiaryState.TryLoad(DiarySaveState.ToJson(data), WorldSeed, out DiaryState restored);

        Assert.Equal(DiaryLoadStatus.Repaired, status);
        Assert.Equal(state.Store.Count, restored.Store.Count);
        Assert.DoesNotContain(restored.Store.CaptureEntries(), e => e.Title == "Дубль");
        Assert.DoesNotContain(restored.Store.CaptureEntries(), e => e.Title == "Битое место");
    }

    [Fact]
    public void TryLoad_RestoresMarkovHistoryAndCooldowns()
    {
        DiaryState state = new(WorldSeed, new DiaryAutoWriterConfig { MaxEntriesPerHour = 0 }, 64);
        DiaryEvent first = DiaryEvent.Create(DiaryEventKind.Meeting, 100, Place(7, 2), sourceKey: "npc:a");
        Assert.True(state.RecordEvent(first).Written);
        string json = state.ToJson();

        DiaryLoadStatus status = DiaryState.TryLoad(json, WorldSeed, out DiaryState restored);
        Assert.Equal(DiaryLoadStatus.Ok, status);
        Assert.Equal(1, restored.Markov.Count);
        Assert.Equal(DiaryEventKind.Meeting, restored.Markov.LastKind);

        DiaryWriteResult blocked = restored.RecordEvent(DiaryEvent.Create(
            DiaryEventKind.Meeting,
            200,
            Place(7, 3),
            sourceKey: "npc:b"));
        Assert.Equal(DiaryWriteStatus.Cooldown, blocked.Status);
    }

    [Fact]
    public void TryLoad_KeepsNextIdAboveExistingEntries()
    {
        DiaryState state = PopulatedState();
        DiaryLoadStatus status = DiaryState.TryLoad(state.ToJson(), WorldSeed, out DiaryState restored);
        Assert.Equal(DiaryLoadStatus.Ok, status);

        ulong maxId = restored.Store.CaptureEntries().Max(e => e.Id);
        Assert.True(restored.Store.NextId > maxId);

        DiaryEntry added = restored.AddManual("После загрузки", "Текст", 2_000);
        Assert.True(added.Id > maxId);
    }

    [Fact]
    public void Clamped_ClampsSchemaAndLimits()
    {
        var data = new DiarySaveState
        {
            SchemaVersion = 99,
            Capacity = -10,
            MaxEntriesPerHour = -5,
            DedupWindowSeconds = long.MaxValue,
            Tone = (DiaryTone)99,
            Verbosity = (DiaryVerbosity)99,
            AddedTotal = -1,
            DroppedTotal = -2,
        };

        DiarySaveState clamped = data.Clamped();
        Assert.Equal(DiarySaveState.CurrentSchemaVersion, clamped.SchemaVersion);
        Assert.Equal(DiaryStore.MinCapacity, clamped.Capacity);
        Assert.Equal(0, clamped.MaxEntriesPerHour);
        Assert.Equal(90L * 86_400L, clamped.DedupWindowSeconds);
        Assert.Equal(DiaryTone.DryLog, clamped.Tone);
        Assert.Equal(DiaryVerbosity.Normal, clamped.Verbosity);
        Assert.Equal(0L, clamped.AddedTotal);
        Assert.Equal(0L, clamped.DroppedTotal);
    }

    [Fact]
    public void EntryAndPlaceData_RejectUnknownValues()
    {
        var place = new DiaryPlaceData { GalaxyIndex = 1, SectorIndex = 2, SystemIndex = 3 };
        Assert.True(place.TryToPlace(out DiaryPlace? parsed));
        Assert.NotNull(parsed);

        var badPlace = new DiaryPlaceData { GalaxyIndex = 1, SectorIndex = 2, SystemIndex = 9_999 };
        Assert.False(badPlace.TryToPlace(out _));

        DiaryEntryData entry = DiaryEntryData.FromEntry(DiaryEntry.CreateManual(1, "Запись", "Текст", 10, place: Place(7, 2)));
        Assert.True(entry.TryToEntry(out DiaryEntry? restored));
        Assert.NotNull(restored);

        entry.Tone = (DiaryTone)77;
        Assert.False(entry.TryToEntry(out _));
        entry.Tone = DiaryTone.DryLog;
        entry.EventKind = (DiaryEventKind)77;
        Assert.False(entry.TryToEntry(out _));
        entry.EventKind = null;
        entry.Place = null;
        Assert.False(entry.TryToEntry(out _));
    }

    [Fact]
    public void ToJson_IsDeterministic()
    {
        DiaryState state = PopulatedState();
        Assert.Equal(state.ToJson(), state.ToJson());
        Assert.Equal(state.ToJson(), PopulatedState().ToJson());
    }

    [Fact]
    public void CoreDiary_DoesNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string diaryDir = Path.Combine(root!, "src", "Core", "Diary");
        string[] files = Directory.GetFiles(diaryDir, "*.cs");
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset",
            "DateTime",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "Guid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "Thread.Sleep",
            "Stopwatch",
            "Environment.TickCount",
        };
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    private static DiaryState PopulatedState()
    {
        var state = new DiaryState(
            WorldSeed,
            new DiaryAutoWriterConfig
            {
                MaxEntriesPerHour = 0,
                Verbosity = DiaryVerbosity.Gossipy,
            },
            64);
        state.Tone = DiaryTone.Pirate;
        state.AddManual(
            "План на смену",
            "Долг Архитектору",
            500,
            DiaryImportance.Major,
            DiaryMood.Neutral,
            Place(7, 2),
            new[] { "план" },
            new[] { "Ксения" });

        DiaryWriteResult result = state.RecordEvent(DiaryEvent.Create(
            DiaryEventKind.CrewDeath,
            1_000,
            Place(9, 1),
            participants: new[] { "Пилот" },
            source: DiaryEventSource.World,
            sourceKey: "death:1"));
        Assert.True(result.Written);
        return state;
    }

    private static DiaryPlace Place(int system, int planet)
        => new(1, 3, system, planet, -1, systemName: "Sol", planetName: "Земля");

    private static string SetJsonProperty(string json, string propertyName, string rawValue)
    {
        string token = "\"" + propertyName + "\":";
        int start = json.IndexOf(token, StringComparison.Ordinal);
        Assert.True(start >= 0, $"Свойство {propertyName} не найдено в JSON.");
        int valueStart = start + token.Length;
        int end = valueStart;
        while (end < json.Length && json[end] != ',' && json[end] != '}')
        {
            end++;
        }

        return json.Substring(0, valueStart) + rawValue + json.Substring(end);
    }

    private static string? FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}