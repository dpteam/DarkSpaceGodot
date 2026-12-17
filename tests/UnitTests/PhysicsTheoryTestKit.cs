using System;
using DarkSpace.Core.PhysicsTheory;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Общие помощники тестов модуля «Струнная физика».</summary>
internal static class PhysicsTheoryTestKit
{
    internal static TheoryBudget RichBudget() => new(1_000_000.0, 1_000_000.0, 1_000, 1_000_000.0);

    internal static TheoryProgress MaxUnderstandingProgress()
    {
        var progress = new TheoryProgress();
        foreach (TheoryDefinition theory in TheoryCatalog.All)
        {
            progress.Study(theory.Id, theory.MaxUnderstandingLevel);
        }

        return progress;
    }

    internal static TheoryProgress WithStringsBasics()
    {
        TheoryProgress progress = MaxUnderstandingProgress();
        TheoryUnlockResult result = TheoryTree.TryUnlock(
            TheoryTree.StringsBasicsNodeId,
            progress,
            RichBudget(),
            attemptIndex: 0);
        Assert.True(result.Success, $"Не удалось разблокировать базу: {result.Failure}");
        return progress;
    }

    internal static void UnlockPrerequisites(TheoryProgress progress, string nodeId, TheoryBudget budget)
    {
        foreach (string prerequisite in TheoryTree.Get(nodeId).Prerequisites)
        {
            if (progress.IsUnlocked(prerequisite))
            {
                continue;
            }

            UnlockPrerequisites(progress, prerequisite, budget);
            TheoryUnlockResult result = TheoryTree.TryUnlock(prerequisite, progress, budget, attemptIndex: 0);
            Assert.True(result.Success, $"Не удалось разблокировать {prerequisite}: {result.Failure}");
        }
    }

    internal static TheoryProgress UnlockTarget(string nodeId, int attemptIndex = 0)
    {
        TheoryProgress progress = MaxUnderstandingProgress();
        UnlockPrerequisites(progress, nodeId, RichBudget());
        TheoryUnlockResult result = TheoryTree.TryUnlock(nodeId, progress, RichBudget(), attemptIndex);
        Assert.True(result.Success, $"Не удалось разблокировать {nodeId}: {result.Failure}");
        return progress;
    }
}