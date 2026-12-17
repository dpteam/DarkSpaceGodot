using System;
using System.Collections.Generic;
using System.Linq;
using DarkSpace.Core.Diagnostics;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Юнит-тесты форматирования, маскирования, копирования и файлового экспорта через абстракции.
/// </summary>
public sealed class DiagnosticFormatterTests
{
    private static DiagnosticEntry Entry(
        string message,
        DiagnosticCategory category = DiagnosticCategory.Game,
        DiagnosticLevel level = DiagnosticLevel.Info,
        double time = 65.0,
        DiagnosticCoordinates? coordinates = null,
        IReadOnlyList<KeyValuePair<string, string>>? context = null,
        string? exception = null)
        => new()
        {
            Sequence = 1,
            TimeSeconds = time,
            Category = category,
            Level = level,
            Message = message,
            Coordinates = coordinates ?? DiagnosticCoordinates.Empty,
            Context = context ?? Array.Empty<KeyValuePair<string, string>>(),
            Exception = exception,
        };

    [Fact]
    public void FormatTime_HandlesMinutesHoursAndInvalidValues()
    {
        Assert.Equal("00:05", DiagnosticTitles.FormatTime(5.9));
        Assert.Equal("01:05", DiagnosticTitles.FormatTime(65.0));
        Assert.Equal("1:01:05", DiagnosticTitles.FormatTime(3665.0));
        Assert.Equal("00:00", DiagnosticTitles.FormatTime(-3.0));
        Assert.Equal("00:00", DiagnosticTitles.FormatTime(double.NaN));
        Assert.Equal("00:00", DiagnosticTitles.FormatTime(double.PositiveInfinity));
    }

    [Fact]
    public void FormatEntry_ContainsTimeLevelCategoryMessageCoordinatesAndContext()
    {
        DiagnosticEntry entry = Entry(
            "Посадка завершена",
            DiagnosticCategory.Game,
            DiagnosticLevel.Warning,
            time: 125.0,
            coordinates: new DiagnosticCoordinates("2", null, "Сол", "Земля"),
            context: new[] { new KeyValuePair<string, string>("тик", "42") });

        string line = DiagnosticFormatter.FormatEntry(entry);

        Assert.Contains("[02:05]", line);
        Assert.Contains("WARN", line);
        Assert.Contains("ИГРА", line);
        Assert.Contains("Посадка завершена", line);
        Assert.Contains("галактика 2", line);
        Assert.Contains("планета Земля", line);
        Assert.Contains("тик=42", line);
    }

    [Fact]
    public void FormatEntry_MasksPrivateDataAndIncludesException()
    {
        DiagnosticEntry entry = Entry(
            "C:\\Users\\Bob\\secret.dat",
            DiagnosticCategory.Error,
            DiagnosticLevel.Error,
            exception: "token=abc123");

        string line = DiagnosticFormatter.FormatEntry(entry);

        Assert.DoesNotContain("Bob", line, StringComparison.Ordinal);
        Assert.DoesNotContain("abc123", line, StringComparison.Ordinal);
        Assert.Contains("ИСКЛЮЧЕНИЕ", line);
    }

    [Fact]
    public void ToText_HasHeaderAndPreservesOrder()
    {
        IReadOnlyList<DiagnosticEntry> entries = new[]
        {
            Entry("первая", time: 1.0),
            Entry("вторая", time: 2.0),
        };

        string text = DiagnosticFormatter.ToText(entries, droppedCount: 3);
        string[] lines = text.Split('\n');

        Assert.Contains("диагностический журнал", lines[0], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("schema 1", lines[0]);
        Assert.Contains("Записей: 2", lines[1]);
        Assert.Contains("вытеснено: 3", lines[1]);
        Assert.Contains("первая", lines[2]);
        Assert.Contains("вторая", lines[3]);
        Assert.DoesNotContain('\r', text);
    }

    [Fact]
    public void ToText_DeterministicForSameEntries()
    {
        IReadOnlyList<DiagnosticEntry> entries = new[]
        {
            Entry("a", time: 1.0),
            Entry("b", time: 2.0),
        };

        Assert.Equal(
            DiagnosticFormatter.ToText(entries),
            DiagnosticFormatter.ToText(entries));
    }

    [Fact]
    public void ToText_MasksPrivateValuesFromEntries()
    {
        IReadOnlyList<DiagnosticEntry> entries = new[]
        {
            Entry("/home/alice/save token=hunter2"),
        };

        string text = DiagnosticFormatter.ToText(entries);

        Assert.DoesNotContain("alice", text, StringComparison.Ordinal);
        Assert.DoesNotContain("hunter2", text, StringComparison.Ordinal);
        Assert.Contains(DiagnosticMasking.HiddenValue, text, StringComparison.Ordinal);
    }

    [Fact]
    public void Mask_ReplacesWindowsAndUnixUserPaths()
    {
        Assert.DoesNotContain(
            "Alice",
            DiagnosticMasking.Mask("C:\\Users\\Alice\\Documents\\save.dat"),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "bob",
            DiagnosticMasking.Mask("/home/bob/save.dat"),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "carol",
            DiagnosticMasking.Mask("/Users/carol/save.dat"),
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("token=abc")]
    [InlineData("password: qwerty")]
    [InlineData("secret = 42")]
    [InlineData("room code=ABCD")]
    [InlineData("код комнаты: 777")]
    public void Mask_HidesSecrets(string raw)
    {
        string masked = DiagnosticMasking.Mask(raw);

        Assert.Contains(DiagnosticMasking.HiddenValue, masked);
        Assert.DoesNotContain("abc", masked, StringComparison.Ordinal);
        Assert.DoesNotContain("qwerty", masked, StringComparison.Ordinal);
        Assert.DoesNotContain("42", masked, StringComparison.Ordinal);
        Assert.DoesNotContain("ABCD", masked, StringComparison.Ordinal);
        Assert.DoesNotContain("777", masked, StringComparison.Ordinal);
    }

    [Fact]
    public void Mask_RemovesControlCharsAndTruncates()
    {
        string masked = DiagnosticMasking.Mask("a\nb\tc\r\nd", maxLength: 20);
        Assert.DoesNotContain('\n', masked);
        Assert.DoesNotContain('\t', masked);
        Assert.DoesNotContain('\r', masked);

        string longText = new('x', 300);
        string truncated = DiagnosticMasking.Mask(longText, maxLength: 30);
        Assert.Equal(31, truncated.Length);
        Assert.EndsWith("…", truncated, StringComparison.Ordinal);
    }

    [Fact]
    public void MaskContext_KeepsOrderAndDropsEmptyKeys()
    {
        IReadOnlyList<KeyValuePair<string, string>> masked = DiagnosticMasking.MaskContext(new[]
        {
            new KeyValuePair<string, string>("тик", "5"),
            new KeyValuePair<string, string>("", "пусто"),
            new KeyValuePair<string, string>("путь", "/home/user/x"),
        });

        Assert.Equal(2, masked.Count);
        Assert.Equal("тик", masked[0].Key);
        Assert.Equal("путь", masked[1].Key);
        Assert.DoesNotContain("user", masked[1].Value, StringComparison.Ordinal);
    }

    [Fact]
    public void ToJson_ContainsSchemaAndEntryFields()
    {
        string json = DiagnosticFormatter.ToJson(new[]
        {
            Entry("событие", coordinates: new DiagnosticCoordinates("1", "2", "Сол", "Марс")),
        }, droppedCount: 4);

        Assert.Contains("\"schema\": 1", json);
        Assert.Contains("\"dropped\": 4", json);
        Assert.Contains("\"category\": \"Game\"", json);
        Assert.Contains("\"level\": \"Info\"", json);
        Assert.Contains("\"system\": \"Сол\"", json);
    }

    [Fact]
    public void Export_TextAndJsonUseUniqueNames()
    {
        var target = new FakeFileTarget();
        target.Files["diagnostics-001.txt"] = "занято";
        IReadOnlyList<DiagnosticEntry> entries = new[] { Entry("событие") };

        DiagnosticExportResult text = DiagnosticFormatter.Export(
            entries, target, DiagnosticExportFormat.Text);
        string baseName = System.IO.Path.GetFileNameWithoutExtension(text.FileName);
        DiagnosticExportResult json = DiagnosticFormatter.Export(
            entries, target, DiagnosticExportFormat.Json, baseName);

        Assert.True(text.Success);
        Assert.Equal("diagnostics-002.txt", text.FileName);
        Assert.True(json.Success);
        Assert.Equal("diagnostics-002.json", json.FileName);
        Assert.Contains("событие", target.Files[text.FileName]);
        Assert.Contains("\"schema\"", target.Files[json.FileName]);
    }

    [Fact]
    public void Export_EmptyJournalFailsWithoutWriting()
    {
        var target = new FakeFileTarget();

        DiagnosticExportResult result = DiagnosticFormatter.Export(
            Array.Empty<DiagnosticEntry>(), target, DiagnosticExportFormat.Text);

        Assert.False(result.Success);
        Assert.Empty(target.Files);
    }

    [Fact]
    public void Export_PropagatesTargetError()
    {
        var target = new FakeFileTarget { FailWrites = true, Failure = "диск переполнен" };
        IReadOnlyList<DiagnosticEntry> entries = new[] { Entry("событие") };

        DiagnosticExportResult result = DiagnosticFormatter.Export(
            entries, target, DiagnosticExportFormat.Text);

        Assert.False(result.Success);
        Assert.Equal("диск переполнен", result.Error);
        Assert.Equal(string.Empty, result.FileName);
    }

    [Fact]
    public void NextFileName_SkipsExistingNumbers()
    {
        var target = new FakeFileTarget();
        target.Files["diagnostics-001.txt"] = string.Empty;
        target.Files["diagnostics-002.txt"] = string.Empty;

        Assert.Equal("diagnostics-003.txt",
            DiagnosticFormatter.NextFileName(target, null, ".txt"));
    }

    [Fact]
    public void TryCopy_WritesTextAndRejectsEmptyJournal()
    {
        var clipboard = new FakeClipboard();
        IReadOnlyList<DiagnosticEntry> entries = new[] { Entry("копия") };

        Assert.True(DiagnosticFormatter.TryCopy(entries, clipboard, out string? error));
        Assert.Null(error);
        Assert.Contains("копия", clipboard.Text);

        Assert.False(DiagnosticFormatter.TryCopy(
            Array.Empty<DiagnosticEntry>(), clipboard, out string? emptyError));
        Assert.Equal("Журнал пуст.", emptyError);
    }

    [Fact]
    public void TryCopy_PropagatesClipboardError()
    {
        var clipboard = new FakeClipboard { Fail = true, Failure = "headless" };

        Assert.False(DiagnosticFormatter.TryCopy(
            new[] { Entry("копия") }, clipboard, out string? error));
        Assert.Equal("headless", error);
    }

    private sealed class FakeFileTarget : IDiagnosticFileTarget
    {
        public Dictionary<string, string> Files { get; } = new(StringComparer.Ordinal);

        public bool FailWrites { get; init; }

        public string? Failure { get; init; }

        public bool Exists(string fileName) => Files.ContainsKey(fileName);

        public bool TryWrite(string fileName, string content, out string? error)
        {
            if (FailWrites)
            {
                error = Failure;
                return false;
            }

            Files[fileName] = content;
            error = null;
            return true;
        }
    }

    private sealed class FakeClipboard : IDiagnosticClipboardTarget
    {
        public string Text { get; private set; } = string.Empty;

        public bool Fail { get; init; }

        public string? Failure { get; init; }

        public bool TrySetText(string text, out string? error)
        {
            if (Fail)
            {
                error = Failure;
                return false;
            }

            Text = text;
            error = null;
            return true;
        }
    }
}