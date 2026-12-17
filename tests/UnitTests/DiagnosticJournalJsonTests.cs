using System;
using System.IO;
using DarkSpace.Core.Diagnostics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Тесты JSON-состояния журнала (schema 1): round-trip, битые данные, неизвестная схема,
/// терпимость к отдельным повреждённым записям и отсутствие запрещённых API в ядре.
/// </summary>
public sealed class DiagnosticJournalJsonTests
{
    private static DiagnosticJournal CreateJournal(int capacity = 64, double time = 2.0)
        => new(capacity, () => time);

    [Fact]
    public void ToJson_ThenImport_RestoresEntriesCoordinatesContextAndCounters()
    {
        var source = CreateJournal();
        source.Append(
            DiagnosticCategory.Save,
            DiagnosticLevel.Warning,
            "сохранение отклонено",
            new DiagnosticCoordinates("3", "8", "Сол", "Земля"),
            new[] { new KeyValuePair<string, string>("тик", "77") },
            timeSeconds: 12.5);
        source.Append(
            DiagnosticCategory.Error,
            DiagnosticLevel.Error,
            "сбой",
            exception: "InvalidOperationException: тест");
        string json = DiagnosticJournalState.ToJson(source);

        var target = CreateJournal();
        DiagnosticJournalLoadResult result = DiagnosticJournalState.Import(target, json);

        Assert.True(result.Success, result.Error);
        Assert.Equal(2, result.Imported);
        Assert.Equal(2, target.Count);
        DiagnosticEntry entry = target.Snapshot()[0];
        Assert.Equal(12.5, entry.TimeSeconds, 3);
        Assert.Equal("Сол", entry.Coordinates.System);
        Assert.Equal("77", entry.Context[0].Value);
        Assert.Contains("InvalidOperationException", target.Snapshot()[1].Exception);
    }

    [Fact]
    public void Import_EmptyJsonFails()
    {
        var journal = CreateJournal();
        Assert.False(DiagnosticJournalState.Import(journal, string.Empty).Success);
        Assert.False(DiagnosticJournalState.Import(journal, "   ").Success);
        Assert.False(DiagnosticJournalState.Import(journal, null).Success);
        Assert.Equal(0, journal.Count);
    }

    [Fact]
    public void Import_CorruptedJsonFailsWithoutThrowingOrChangingJournal()
    {
        var journal = CreateJournal();
        journal.Append(DiagnosticCategory.Game, DiagnosticLevel.Info, "было");

        DiagnosticJournalLoadResult result = DiagnosticJournalState.Import(journal, "{bad json");

        Assert.False(result.Success);
        Assert.NotNull(result.Error);
        Assert.Equal(1, journal.Count);
        Assert.Equal("было", journal.Snapshot()[0].Message);
    }

    [Fact]
    public void Import_UnknownSchemaFails()
    {
        var journal = CreateJournal();

        DiagnosticJournalLoadResult result = DiagnosticJournalState.Import(
            journal,
            "{\"schema\": 99, \"entries\": [{\"message\": \"x\"}]}");

        Assert.False(result.Success);
        Assert.Contains("схема", result.Error!, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, journal.Count);
    }

    [Fact]
    public void Import_SkipsBrokenEntriesAndNormalizesFields()
    {
        var journal = CreateJournal();
        string json = """
            {
              "schema": 1,
              "dropped": 2,
              "entries": [
                { "message": "" },
                null,
                {
                  "sequence": 5,
                  "time": -10,
                  "category": "неизвестно",
                  "level": "???",
                  "message": "ok",
                  "context": [ "a=1", "без равно" ],
                  "exception": " C:\\Users\\Alice\\err.txt ",
                  "system": "Сол"
                }
              ]
            }
            """;

        DiagnosticJournalLoadResult result = DiagnosticJournalState.Import(journal, json);

        Assert.True(result.Success, result.Error);
        Assert.Equal(1, result.Imported);
        DiagnosticEntry entry = journal.Snapshot()[0];
        Assert.Equal(0.0, entry.TimeSeconds, 3);
        Assert.Equal(DiagnosticCategory.Game, entry.Category);
        Assert.Equal(DiagnosticLevel.Info, entry.Level);
        Assert.Equal(2, entry.Context.Count);
        Assert.Equal("a", entry.Context[0].Key);
        Assert.Equal("ctx", entry.Context[1].Key);
        Assert.DoesNotContain("Alice", entry.Exception!, StringComparison.Ordinal);
        Assert.Equal("Сол", entry.Coordinates.System);
    }

    [Fact]
    public void Import_MasksPrivateDataFromJson()
    {
        var journal = CreateJournal();
        string json = """
            {
              "schema": 1,
              "entries": [
                {
                  "message": "token=abc123 /home/alice/x",
                  "galaxy": "C:\\Users\\bob\\g",
                  "context": [ "path=/Users/carol/y" ]
                }
              ]
            }
            """;

        Assert.True(DiagnosticJournalState.Import(journal, json).Success);
        DiagnosticEntry entry = journal.Snapshot()[0];
        Assert.DoesNotContain("abc123", entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("alice", entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("bob", entry.Coordinates.Galaxy!, StringComparison.Ordinal);
        Assert.DoesNotContain("carol", entry.Context[0].Value, StringComparison.Ordinal);
    }

    [Fact]
    public void Import_RespectsCapacityAndAddsDroppedCount()
    {
        var journal = CreateJournal(capacity: 32);
        string json = "{\"schema\":1,\"dropped\":3,\"entries\":[";
        for (int i = 0; i < 40; i++)
        {
            if (i > 0)
            {
                json += ",";
            }

            json += "{\"message\":\"m" + i + "\"}";
        }

        json += "]}";

        Assert.True(DiagnosticJournalState.Import(journal, json).Success);
        Assert.Equal(32, journal.Count);
        Assert.Equal(11, journal.DroppedCount);
        Assert.Equal("m8", journal.Snapshot()[0].Message);
    }

    [Fact]
    public void Import_MissingEntriesArrayIsEmptySuccess()
    {
        var journal = CreateJournal();
        journal.Append(DiagnosticCategory.Game, DiagnosticLevel.Info, "старое");

        DiagnosticJournalLoadResult result = DiagnosticJournalState.Import(
            journal, "{\"schema\": 1}");

        Assert.True(result.Success, result.Error);
        Assert.Equal(0, journal.Count);
    }

    [Fact]
    public void ToJson_IsDeterministicForSameState()
    {
        var journal = CreateJournal();
        journal.Append(DiagnosticCategory.Game, DiagnosticLevel.Info, "a", timeSeconds: 1.0);
        journal.Append(DiagnosticCategory.Save, DiagnosticLevel.Warning, "b", timeSeconds: 2.0);

        Assert.Equal(
            DiagnosticJournalState.ToJson(journal),
            DiagnosticJournalState.ToJson(journal));
    }

    [Fact]
    public void CoreDiagnosticsSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string directory = Path.Combine(root!, "src", "Core", "Diagnostics");
        string[] files = Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories);
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid.NewGuid",
            "Environment.TickCount",
            "Stopwatch",
            "Console.WriteLine",
            "GD.Print",
            "using Godot",
            "Thread.Sleep",
            "TODO: [TECH]",
        };

        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.False(
                    text.Contains(token, StringComparison.Ordinal),
                    $"{Path.GetFileName(file)} содержит запрещённый токен «{token}».");
            }
        }
    }

    private static string? FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DarkSpace.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }
}