using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkSpace.Core.PhysicsTheory;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>JSON-схема модуля: round-trip, клампы, битые данные и запрещённые API.</summary>
public sealed class PhysicsTheoryPersistenceTests
{
    [Fact]
    public void Save_EmptyStateRoundTrips()
    {
        var state = new PhysicsTheoryState();
        PhysicsTheorySaveState save = PhysicsTheorySaveState.FromState(state);
        Assert.Equal(PhysicsTheorySaveState.CurrentSchemaVersion, save.SchemaVersion);
        Assert.NotNull(save.Understanding);
        Assert.NotNull(save.UnlockedNodes);
        Assert.NotNull(save.Labs);
        Assert.Empty(save.Understanding!);
        Assert.Empty(save.UnlockedNodes!);
        Assert.Empty(save.Labs!);
        Assert.Null(save.ActiveLab);

        string json = save.ToJson();
        PhysicsTheorySaveState parsed = PhysicsTheorySaveState.FromJson(json);
        PhysicsTheoryState restored = parsed.ToState();
        Assert.Empty(restored.Progress.Understanding);
        Assert.Empty(restored.Progress.UnlockedNodes);
        Assert.Empty(restored.Labs);
        Assert.Null(restored.ActiveLab);
        Assert.Equal(TheoryEffectFlags.None, restored.Progress.Effects);
    }

    [Fact]
    public void Save_FullStateRoundTripsEveryField()
    {
        PhysicsTheoryState state = BuildRichState();
        PhysicsTheorySaveState save = PhysicsTheorySaveState.FromState(state);
        PhysicsTheoryState restored = PhysicsTheorySaveState.FromJson(save.ToJson()).ToState();

        Assert.Equal(state.Progress.Understanding, restored.Progress.Understanding);
        Assert.Equal(state.Progress.UnlockedNodes, restored.Progress.UnlockedNodes);
        Assert.Equal(state.Progress.Effects, restored.Progress.Effects);
        Assert.Equal(state.Labs, restored.Labs);
        Assert.Equal(state.ActiveLab, restored.ActiveLab);
        Assert.Equal(
            state.BestGrade(TheoryLabCatalog.StringResonatorLabId),
            restored.BestGrade(TheoryLabCatalog.StringResonatorLabId));
        Assert.True(restored.Progress.HasEffect(TheoryEffectFlags.CalabiYauUnderstanding));
    }

    [Fact]
    public void Save_JsonIsCamelCaseAndDeterministic()
    {
        PhysicsTheorySaveState save = PhysicsTheorySaveState.FromState(BuildRichState());
        string first = save.ToJson();
        string second = PhysicsTheorySaveState.ToJson(save);
        Assert.Equal(first, second);
        Assert.Contains("\"schemaVersion\":1", first, StringComparison.Ordinal);
        Assert.Contains("\"understanding\"", first, StringComparison.Ordinal);
        Assert.Contains("\"unlockedNodes\"", first, StringComparison.Ordinal);
        Assert.Contains("\"labs\"", first, StringComparison.Ordinal);
        Assert.Contains("\"activeLab\"", first, StringComparison.Ordinal);
        Assert.DoesNotContain("\"Understanding\"", first, StringComparison.Ordinal);
        Assert.DoesNotContain("effects", first, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Save_UnknownSchemaVersionIsRejected()
    {
        PhysicsTheorySaveState save = PhysicsTheorySaveState.FromState(new PhysicsTheoryState());
        save.SchemaVersion = 2;
        Assert.Throws<InvalidDataException>(() => save.Validate());
        Assert.Throws<InvalidDataException>(() => PhysicsTheorySaveState.FromJson(save.ToJson()));
        Assert.False(PhysicsTheorySaveState.TryFromJson(save.ToJson(), out PhysicsTheorySaveState? parsed));
        Assert.Null(parsed);
    }

    [Fact]
    public void Save_MissingListsAreRejected()
    {
        Assert.Throws<InvalidDataException>(() => PhysicsTheorySaveState.FromJson("{\"schemaVersion\":1}"));
    }

    [Fact]
    public void Save_UnknownTheoryIsRejected()
    {
        PhysicsTheorySaveState save = PhysicsTheorySaveState.FromState(new PhysicsTheoryState());
        save.Understanding!.Add(new TheoryUnderstandingSaveEntry { TheoryId = "no-such-theory", Level = 1 });
        Assert.Throws<InvalidDataException>(() => save.Validate());
        Assert.False(PhysicsTheorySaveState.TryFromJson(save.ToJson(), out _));
    }

    [Fact]
    public void Save_UnknownNodeIsRejected()
    {
        PhysicsTheorySaveState save = PhysicsTheorySaveState.FromState(new PhysicsTheoryState());
        save.UnlockedNodes!.Add("no-such-node");
        Assert.Throws<InvalidDataException>(() => save.Validate());
        Assert.False(PhysicsTheorySaveState.TryFromJson(save.ToJson(), out _));
    }

    [Fact]
    public void Save_UnknownLabIsRejected()
    {
        PhysicsTheorySaveState save = PhysicsTheorySaveState.FromState(new PhysicsTheoryState());
        save.Labs!.Add(new TheoryLabSaveEntry { LabId = "no-such-lab", BestGrade = 1 });
        Assert.Throws<InvalidDataException>(() => save.Validate());

        save.Labs![0] = new TheoryLabSaveEntry { LabId = TheoryLabCatalog.StringResonatorLabId };
        save.ActiveLab = new TheoryLabSessionSaveEntry { LabId = "no-such-lab" };
        Assert.Throws<InvalidDataException>(() => save.Validate());
    }

    [Fact]
    public void Save_DuplicateTheoryIsRejected()
    {
        PhysicsTheorySaveState save = PhysicsTheorySaveState.FromState(new PhysicsTheoryState());
        save.Understanding!.Add(new TheoryUnderstandingSaveEntry { TheoryId = TheoryCatalog.StringTheoryId, Level = 1 });
        save.Understanding.Add(new TheoryUnderstandingSaveEntry { TheoryId = TheoryCatalog.StringTheoryId, Level = 2 });
        Assert.Throws<InvalidDataException>(() => save.Validate());
    }

    [Fact]
    public void Save_DuplicateNodeAndLabAreRejected()
    {
        PhysicsTheorySaveState save = PhysicsTheorySaveState.FromState(new PhysicsTheoryState());
        save.UnlockedNodes!.Add(TheoryTree.StringsBasicsNodeId);
        save.UnlockedNodes.Add(TheoryTree.StringsBasicsNodeId);
        Assert.Throws<InvalidDataException>(() => save.Validate());

        PhysicsTheorySaveState labSave = PhysicsTheorySaveState.FromState(new PhysicsTheoryState());
        labSave.Labs!.Add(new TheoryLabSaveEntry { LabId = TheoryLabCatalog.StringResonatorLabId, BestGrade = 3 });
        labSave.Labs.Add(new TheoryLabSaveEntry { LabId = TheoryLabCatalog.StringResonatorLabId, BestGrade = 4 });
        Assert.Throws<InvalidDataException>(() => labSave.Validate());
    }

    [Fact]
    public void Save_NodeWithoutPrerequisiteIsRejected()
    {
        PhysicsTheorySaveState save = PhysicsTheorySaveState.FromState(new PhysicsTheoryState());
        save.UnlockedNodes!.Add(TheoryTree.StringsTensionNodeId);
        Assert.Throws<InvalidDataException>(() => save.Validate());

        PhysicsTheorySaveState consistent = PhysicsTheorySaveState.FromState(new PhysicsTheoryState());
        consistent.UnlockedNodes!.Add(TheoryTree.StringsBasicsNodeId);
        consistent.UnlockedNodes.Add(TheoryTree.StringsTensionNodeId);
        consistent.Validate();
    }

    [Fact]
    public void Save_ClampsUnderstandingGradesPhasesAndTime()
    {
        TheoryDefinition strings = TheoryCatalog.Get(TheoryCatalog.StringTheoryId);
        TheoryDefinition superstrings = TheoryCatalog.Get(TheoryCatalog.SuperstringTheoryId);
        TheoryLabActivity calabi = TheoryLabCatalog.Get(TheoryLabCatalog.CalabiYauLabId);
        var save = new PhysicsTheorySaveState
        {
            SchemaVersion = PhysicsTheorySaveState.CurrentSchemaVersion,
            Understanding = new List<TheoryUnderstandingSaveEntry>
            {
                new() { TheoryId = strings.Id, Level = 99 },
                new() { TheoryId = superstrings.Id, Level = -5 },
            },
            UnlockedNodes = new List<string> { TheoryTree.StringsBasicsNodeId },
            Labs = new List<TheoryLabSaveEntry>
            {
                new()
                {
                    LabId = TheoryLabCatalog.StringResonatorLabId,
                    BestGrade = 9,
                    Attempts = -3,
                    BestPerformance = 5.0,
                    LastSuccess = true,
                },
            },
            ActiveLab = new TheoryLabSessionSaveEntry
            {
                LabId = calabi.Id,
                PhaseIndex = 99,
                Performance = 5.0,
                AttemptIndex = -2,
                ElapsedGameSeconds = -4.0,
            },
        };

        PhysicsTheoryState state = save.ToState();
        Assert.Equal(strings.MaxUnderstandingLevel, state.Progress.UnderstandingOf(strings.Id));
        Assert.Equal(0, state.Progress.UnderstandingOf(superstrings.Id));
        Assert.Equal(TheoryLabScoring.MaximumGrade, state.BestGrade(TheoryLabCatalog.StringResonatorLabId));
        Assert.Equal(0, state.Labs[0].Attempts);
        Assert.Equal(1.0, state.Labs[0].BestPerformance);
        Assert.NotNull(state.ActiveLab);
        Assert.Equal(calabi.PhaseCount - 1, state.ActiveLab!.PhaseIndex);
        Assert.Equal(1.0, state.ActiveLab.Performance);
        Assert.Equal(0, state.ActiveLab.AttemptIndex);
        Assert.Equal(0.0, state.ActiveLab.ElapsedGameSeconds);
    }

    [Fact]
    public void Save_NonFiniteNumbersAreRejected()
    {
        PhysicsTheorySaveState save = PhysicsTheorySaveState.FromState(new PhysicsTheoryState());
        save.Labs!.Add(new TheoryLabSaveEntry
        {
            LabId = TheoryLabCatalog.StringResonatorLabId,
            BestPerformance = double.NaN,
        });
        Assert.Throws<InvalidDataException>(() => save.Validate());

        PhysicsTheorySaveState activeSave = PhysicsTheorySaveState.FromState(new PhysicsTheoryState());
        activeSave.ActiveLab = new TheoryLabSessionSaveEntry
        {
            LabId = TheoryLabCatalog.StringResonatorLabId,
            Performance = double.PositiveInfinity,
        };
        Assert.Throws<InvalidDataException>(() => activeSave.Validate());

        activeSave.ActiveLab.Performance = 0.5;
        activeSave.ActiveLab.ElapsedGameSeconds = double.NaN;
        Assert.Throws<InvalidDataException>(() => activeSave.Validate());
    }

    [Fact]
    public void Save_EmptyOrBrokenJsonIsRejected()
    {
        Assert.Throws<InvalidDataException>(() => PhysicsTheorySaveState.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => PhysicsTheorySaveState.FromJson("   "));
        Assert.Throws<InvalidDataException>(() => PhysicsTheorySaveState.FromJson("{"));
        Assert.Throws<InvalidDataException>(() => PhysicsTheorySaveState.FromJson("null"));
        Assert.Throws<InvalidDataException>(() => PhysicsTheorySaveState.FromJson("[]"));
        Assert.False(PhysicsTheorySaveState.TryFromJson(null, out PhysicsTheorySaveState? parsed));
        Assert.Null(parsed);
        Assert.False(PhysicsTheorySaveState.TryFromJson("{}", out _));
        Assert.False(PhysicsTheorySaveState.TryFromJson("{", out _));
    }

    [Fact]
    public void Save_EffectsAreDerivedOnlyFromUnlockedNodes()
    {
        TheoryProgress progress = PhysicsTheoryTestKit.MaxUnderstandingProgress();
        PhysicsTheoryTestKit.UnlockPrerequisites(progress, TheoryTree.CalabiYauNodeId, PhysicsTheoryTestKit.RichBudget());
        Assert.True(TheoryTree.TryUnlock(
            TheoryTree.CalabiYauNodeId,
            progress,
            PhysicsTheoryTestKit.RichBudget()).Success);

        var state = new PhysicsTheoryState(progress);
        string json = PhysicsTheorySaveState.FromState(state).ToJson();
        PhysicsTheorySaveState parsed = PhysicsTheorySaveState.FromJson(json);
        PhysicsTheoryState restored = parsed.ToState();
        Assert.True(restored.Progress.HasEffect(TheoryEffectFlags.CalabiYauUnderstanding));

        parsed.UnlockedNodes!.Remove(TheoryTree.CalabiYauNodeId);
        PhysicsTheoryState tampered = parsed.ToState();
        Assert.False(tampered.Progress.HasEffect(TheoryEffectFlags.CalabiYauUnderstanding));
        Assert.False(tampered.Progress.IsUnlocked(TheoryTree.CalabiYauNodeId));
    }

    [Fact]
    public void Save_TryFromJsonRoundTrips()
    {
        PhysicsTheorySaveState save = PhysicsTheorySaveState.FromState(BuildRichState());
        string json = save.ToJson();
        Assert.True(PhysicsTheorySaveState.TryFromJson(json, out PhysicsTheorySaveState? parsed));
        Assert.NotNull(parsed);
        Assert.Equal(json, parsed!.ToJson());
        Assert.Equal(save.UnlockedNodes, parsed.UnlockedNodes);
    }

    [Fact]
    public void CorePhysicsTheorySources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string directory = Path.Combine(root!, "src", "Core", "PhysicsTheory");
        string[] files = Directory.GetFiles(directory, "*.cs");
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
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "Environment.TickCount",
            "Thread.Sleep",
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

    private static PhysicsTheoryState BuildRichState()
    {
        TheoryProgress progress = PhysicsTheoryTestKit.MaxUnderstandingProgress();
        PhysicsTheoryTestKit.UnlockPrerequisites(progress, TheoryTree.CalabiYauNodeId, PhysicsTheoryTestKit.RichBudget());
        Assert.True(TheoryTree.TryUnlock(
            TheoryTree.CalabiYauNodeId,
            progress,
            PhysicsTheoryTestKit.RichBudget(),
            attemptIndex: 0).Success);

        var state = new PhysicsTheoryState(progress);
        Assert.True(state.StartLab(TheoryLabCatalog.StringResonatorLabId, 100.0, attemptIndex: 2));
        Assert.True(state.SetPerformance(1.0));
        Assert.NotNull(state.CompleteLab());

        Assert.True(state.StartLab(TheoryLabCatalog.CalabiYauLabId, 200.0, attemptIndex: 1));
        Assert.True(state.SetPerformance(0.6));
        Assert.True(state.AdvanceActiveLab(500.0));
        return state;
    }

    private static string? FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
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