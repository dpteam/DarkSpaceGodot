using System;
using System.Collections.Generic;
using DarkSpace.Core.PhysicsTheory;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Инварианты древа исследований: ветки, стоимость, эффекты, отказы и детерминизм.</summary>
public sealed class PhysicsTheoryTreeTests
{
    [Fact]
    public void Tree_AllNodesAreValidAndUnique()
    {
        Assert.True(TheoryTree.Count >= 20);
        Assert.Equal(TheoryTree.Count, TheoryTree.All.Count);
        Assert.Equal(TheoryTree.Count, TheoryTree.ById.Count);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (TheoryTechNode node in TheoryTree.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(node.Id));
            Assert.False(string.IsNullOrWhiteSpace(node.Name));
            Assert.True(ids.Add(node.Id), $"Дублирующийся id узла: {node.Id}");
            Assert.True(Enum.IsDefined(typeof(TheoryBranch), node.Branch));
            Assert.True(Enum.IsDefined(typeof(TheoryRiskLevel), node.Risk));

            TheoryDefinition theory = TheoryCatalog.Get(node.TheoryId);
            Assert.Equal(theory.Branch, node.Branch);
            Assert.InRange(node.RequiredUnderstanding, 0, theory.MaxUnderstandingLevel);
            Assert.True(node.Cost.Credits >= 0.0 && double.IsFinite(node.Cost.Credits));
            Assert.True(node.Cost.DataPoints >= 0.0 && double.IsFinite(node.Cost.DataPoints));
            Assert.True(node.Cost.Artifacts >= 0);
            Assert.True(node.Cost.GameSeconds >= 0.0 && double.IsFinite(node.Cost.GameSeconds));
            Assert.True(double.IsFinite(node.Magnitude) && node.Magnitude >= 0.0);
            Assert.InRange(node.AccidentChance, 0.0, 1.0);
            Assert.True(node.SideEffects.Count >= 1, node.Id);
            Assert.False(string.IsNullOrWhiteSpace(node.Accident), node.Id);
            Assert.True(node.Unlocks.Count >= 1, node.Id);

            foreach (string prerequisite in node.Prerequisites)
            {
                Assert.NotEqual(node.Id, prerequisite);
                Assert.NotNull(TheoryTree.Find(prerequisite));
            }

            foreach (string sideEffect in node.SideEffects)
            {
                Assert.False(string.IsNullOrWhiteSpace(sideEffect));
            }

            foreach (string unlock in node.Unlocks)
            {
                Assert.False(string.IsNullOrWhiteSpace(unlock));
            }
        }
    }

    [Fact]
    public void Tree_PrerequisitesAreAcyclicAndReachableFromRoots()
    {
        var state = new Dictionary<string, int>(StringComparer.Ordinal);

        void Visit(string id)
        {
            TheoryTechNode node = TheoryTree.Get(id);
            state.TryGetValue(id, out int current);
            if (current == 2)
            {
                return;
            }

            Assert.NotEqual(1, current);
            state[id] = 1;
            foreach (string prerequisite in node.Prerequisites)
            {
                Visit(prerequisite);
            }

            state[id] = 2;
        }

        foreach (TheoryTechNode node in TheoryTree.All)
        {
            Visit(node.Id);
        }

        var reachable = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>();
        foreach (TheoryTechNode root in TheoryTree.Roots)
        {
            queue.Enqueue(root.Id);
        }

        while (queue.Count > 0)
        {
            string id = queue.Dequeue();
            if (!reachable.Add(id))
            {
                continue;
            }

            foreach (TheoryTechNode node in TheoryTree.All)
            {
                foreach (string prerequisite in node.Prerequisites)
                {
                    if (string.Equals(prerequisite, id, StringComparison.Ordinal))
                    {
                        queue.Enqueue(node.Id);
                    }
                }
            }
        }

        Assert.Equal(TheoryTree.Count, reachable.Count);
    }

    [Fact]
    public void Tree_RootsAreConsistent()
    {
        int expected = 0;
        foreach (TheoryTechNode node in TheoryTree.All)
        {
            if (!node.HasPrerequisites)
            {
                expected++;
            }
        }

        Assert.Equal(expected, TheoryTree.Roots.Count);
        Assert.Contains(TheoryTree.Roots, node => node.Id == TheoryTree.StringsBasicsNodeId);
        foreach (TheoryTechNode root in TheoryTree.Roots)
        {
            Assert.False(root.HasPrerequisites);
        }
    }

    [Fact]
    public void Tree_HasEveryBranchAndKeyEffects()
    {
        foreach (TheoryBranch branch in Enum.GetValues<TheoryBranch>())
        {
            Assert.True(TheoryTree.InBranch(branch).Count >= 2, branch.ToString());
        }

        Assert.True(TheoryTree.Get(TheoryTree.PartialLightNodeId).HasEffect(TheoryEffectFlags.PartialLightSpeedCheat));
        Assert.True(TheoryTree.Get(TheoryTree.PhysicsHackNodeId).HasEffect(TheoryEffectFlags.PhysicsHack));
        Assert.True(TheoryTree.Get(TheoryTree.GravityShieldNodeId).HasEffect(TheoryEffectFlags.GravityShield));
        Assert.True(TheoryTree.Get(TheoryTree.TidalShieldNodeId).HasEffect(TheoryEffectFlags.TidalShield));
        Assert.True(TheoryTree.Get(TheoryTree.WormholeStabilizationNodeId).HasEffect(TheoryEffectFlags.WormholeStabilization));
        Assert.True(TheoryTree.Get(TheoryTree.NewEnginesNodeId).HasEffect(TheoryEffectFlags.EngineUpgrade));
        Assert.True(TheoryTree.Get(TheoryTree.BraneScannerNodeId).HasEffect(TheoryEffectFlags.ScannerUpgrade));
        Assert.True(TheoryTree.Get(TheoryTree.MegastructuresNodeId).HasEffect(TheoryEffectFlags.Megastructure));
        Assert.True(TheoryTree.Get(TheoryTree.BranesNodeId).HasEffect(TheoryEffectFlags.BraneUnderstanding));
        Assert.True(TheoryTree.Get(TheoryTree.CalabiYauNodeId).HasEffect(TheoryEffectFlags.CalabiYauUnderstanding));
        Assert.True(TheoryTree.Get(TheoryTree.HolographyNodeId).HasEffect(TheoryEffectFlags.HolographicInsight));
        Assert.True(TheoryTree.Get(TheoryTree.TheoryOfEverythingNodeId).HasEffect(TheoryEffectFlags.UnifiedField));
        Assert.Equal(TheoryRiskLevel.Extreme, TheoryTree.Get(TheoryTree.PhysicsHackNodeId).Risk);
        Assert.True(TheoryTree.Get(TheoryTree.PhysicsHackNodeId).Cost.Credits > TheoryTree.Get(TheoryTree.StringsBasicsNodeId).Cost.Credits);
    }

    [Fact]
    public void Tree_LookupBehavesDeterministically()
    {
        TheoryTechNode basics = TheoryTree.Get(TheoryTree.StringsBasicsNodeId);
        Assert.Same(basics, TheoryTree.All[0]);
        Assert.Same(basics, TheoryTree.Find(TheoryTree.StringsBasicsNodeId));
        Assert.True(TheoryTree.TryGet(TheoryTree.MTheoryNodeId, out TheoryTechNode? mTheory));
        Assert.NotNull(mTheory);
        Assert.Equal(TheoryTree.MTheoryNodeId, mTheory!.Id);
        Assert.Null(TheoryTree.Find("no-such-node"));
        Assert.False(TheoryTree.TryGet("no-such-node", out TheoryTechNode? missing));
        Assert.Null(missing);
        Assert.Throws<KeyNotFoundException>(() => TheoryTree.Get("no-such-node"));
        Assert.Throws<ArgumentNullException>(() => TheoryTree.Get(null!));
        Assert.Throws<ArgumentNullException>(() => TheoryTree.Find(null!));
        Assert.Throws<ArgumentNullException>(() => TheoryTree.TryGet(null!, out _));
    }

    [Fact]
    public void Tree_Evaluate_UnknownNode_KeepsBudget()
    {
        TheoryBudget budget = PhysicsTheoryTestKit.RichBudget();
        TheoryUnlockResult result = TheoryTree.Evaluate("no-such-node", new TheoryProgress(), budget);
        Assert.False(result.Success);
        Assert.Equal(TheoryUnlockFailure.UnknownNode, result.Failure);
        Assert.Equal(budget, result.RemainingBudget);
        Assert.False(result.AccidentTriggered);
    }

    [Fact]
    public void Tree_Evaluate_PrerequisiteMissing_KeepsBudget()
    {
        TheoryProgress progress = PhysicsTheoryTestKit.MaxUnderstandingProgress();
        TheoryBudget budget = PhysicsTheoryTestKit.RichBudget();
        TheoryUnlockResult result = TheoryTree.Evaluate(TheoryTree.StringsTensionNodeId, progress, budget);
        Assert.False(result.Success);
        Assert.Equal(TheoryUnlockFailure.PrerequisiteMissing, result.Failure);
        Assert.Equal(budget, result.RemainingBudget);
        Assert.Equal(0, progress.UnlockedCount);
    }

    [Fact]
    public void Tree_Evaluate_UnderstandingTooLow()
    {
        var progress = new TheoryProgress();
        TheoryBudget budget = PhysicsTheoryTestKit.RichBudget();
        TheoryUnlockResult result = TheoryTree.Evaluate(TheoryTree.StringsBasicsNodeId, progress, budget);
        Assert.False(result.Success);
        Assert.Equal(TheoryUnlockFailure.UnderstandingTooLow, result.Failure);
        Assert.Equal(budget, result.RemainingBudget);
    }

    [Fact]
    public void Tree_Evaluate_AlreadyUnlocked()
    {
        TheoryProgress progress = PhysicsTheoryTestKit.WithStringsBasics();
        TheoryUnlockResult result = TheoryTree.Evaluate(
            TheoryTree.StringsBasicsNodeId,
            progress,
            PhysicsTheoryTestKit.RichBudget());
        Assert.False(result.Success);
        Assert.Equal(TheoryUnlockFailure.AlreadyUnlocked, result.Failure);
        Assert.Equal(1, progress.UnlockedCount);
    }

    [Fact]
    public void Tree_Evaluate_InsufficientCredits()
    {
        TheoryProgress progress = PhysicsTheoryTestKit.WithStringsBasics();
        var budget = new TheoryBudget(0.0, 1_000_000.0, 1_000, 1_000_000.0);
        TheoryUnlockResult result = TheoryTree.Evaluate(TheoryTree.StringsTensionNodeId, progress, budget);
        Assert.Equal(TheoryUnlockFailure.InsufficientCredits, result.Failure);
        Assert.Equal(budget, result.RemainingBudget);
    }

    [Fact]
    public void Tree_Evaluate_InsufficientData()
    {
        TheoryProgress progress = PhysicsTheoryTestKit.WithStringsBasics();
        var budget = new TheoryBudget(1_000_000.0, 0.0, 1_000, 1_000_000.0);
        TheoryUnlockResult result = TheoryTree.Evaluate(TheoryTree.StringsTensionNodeId, progress, budget);
        Assert.Equal(TheoryUnlockFailure.InsufficientData, result.Failure);
    }

    [Fact]
    public void Tree_Evaluate_InsufficientArtifacts()
    {
        TheoryProgress progress = PhysicsTheoryTestKit.WithStringsBasics();
        var budget = new TheoryBudget(1_000_000.0, 1_000_000.0, 0, 1_000_000.0);
        TheoryTechNode node = TheoryTree.Get(TheoryTree.StringsModesNodeId);
        Assert.True(node.Cost.Artifacts > 0);
        TheoryUnlockResult result = TheoryTree.Evaluate(node.Id, progress, budget);
        Assert.Equal(TheoryUnlockFailure.InsufficientArtifacts, result.Failure);
    }

    [Fact]
    public void Tree_Evaluate_InsufficientTime()
    {
        TheoryProgress progress = PhysicsTheoryTestKit.WithStringsBasics();
        var budget = new TheoryBudget(1_000_000.0, 1_000_000.0, 1_000, 0.0);
        TheoryUnlockResult result = TheoryTree.Evaluate(TheoryTree.StringsTensionNodeId, progress, budget);
        Assert.Equal(TheoryUnlockFailure.InsufficientTime, result.Failure);
    }

    [Fact]
    public void Tree_TryUnlock_SpendsExactlyNodeCost()
    {
        TheoryProgress progress = PhysicsTheoryTestKit.MaxUnderstandingProgress();
        TheoryTechNode node = TheoryTree.Get(TheoryTree.StringsBasicsNodeId);
        var budget = new TheoryBudget(1000.0, 1000.0, 10, 10_000.0);
        TheoryUnlockResult result = TheoryTree.TryUnlock(node.Id, progress, budget, attemptIndex: 3);

        Assert.True(result.Success);
        Assert.Equal(TheoryUnlockFailure.None, result.Failure);
        Assert.Equal(node.Id, result.NodeId);
        Assert.Equal(1000.0 - node.Cost.Credits, result.RemainingBudget.Credits);
        Assert.Equal(1000.0 - node.Cost.DataPoints, result.RemainingBudget.DataPoints);
        Assert.Equal(10 - node.Cost.Artifacts, result.RemainingBudget.Artifacts);
        Assert.Equal(10_000.0 - node.Cost.GameSeconds, result.RemainingBudget.GameSeconds);
        Assert.True(progress.IsUnlocked(node.Id));
        Assert.Equal(1, progress.UnlockedCount);
    }

    [Fact]
    public void Tree_TryUnlock_FailureDoesNotMutateProgressOrBudget()
    {
        TheoryProgress progress = PhysicsTheoryTestKit.MaxUnderstandingProgress();
        TheoryBudget budget = PhysicsTheoryTestKit.RichBudget();
        TheoryUnlockResult result = TheoryTree.TryUnlock(
            TheoryTree.StringsTensionNodeId,
            progress,
            budget,
            attemptIndex: 0);

        Assert.False(result.Success);
        Assert.Equal(TheoryUnlockFailure.PrerequisiteMissing, result.Failure);
        Assert.Equal(0, progress.UnlockedCount);
        Assert.Equal(budget, result.RemainingBudget);
        Assert.Equal(TheoryEffectFlags.None, progress.Effects);
    }

    [Fact]
    public void Tree_TryUnlock_AccumulatesEffectsAlongChain()
    {
        TheoryProgress progress = PhysicsTheoryTestKit.UnlockTarget(TheoryTree.PhysicsHackNodeId);

        Assert.True(progress.HasEffect(TheoryEffectFlags.PhysicsHack));
        Assert.True(progress.HasEffect(TheoryEffectFlags.PartialLightSpeedCheat));
        Assert.True(progress.HasEffect(TheoryEffectFlags.WormholeStabilization));
        Assert.True(progress.HasEffect(TheoryEffectFlags.HolographicInsight));
        Assert.True(progress.HasEffect(TheoryEffectFlags.ScannerUpgrade));
        Assert.True(progress.HasEffect(TheoryEffectFlags.BraneUnderstanding));
        Assert.True(progress.IsUnlocked(TheoryTree.MTheoryNodeId));
        Assert.True(progress.IsUnlocked(TheoryTree.QuantumGravityNodeId));
        Assert.True(progress.IsUnlocked(TheoryTree.E8CalibrationNodeId));

        TheoryUnlockResult again = TheoryTree.TryUnlock(TheoryTree.PhysicsHackNodeId, progress, PhysicsTheoryTestKit.RichBudget());
        Assert.False(again.Success);
        Assert.Equal(TheoryUnlockFailure.AlreadyUnlocked, again.Failure);
    }

    [Fact]
    public void Tree_PartialLightRequiresMTheoryAndQuantumGravity()
    {
        TheoryProgress progress = PhysicsTheoryTestKit.MaxUnderstandingProgress();
        TheoryUnlockResult direct = TheoryTree.TryUnlock(
            TheoryTree.PartialLightNodeId,
            progress,
            PhysicsTheoryTestKit.RichBudget());
        Assert.False(direct.Success);
        Assert.Equal(TheoryUnlockFailure.PrerequisiteMissing, direct.Failure);

        TheoryProgress complete = PhysicsTheoryTestKit.UnlockTarget(TheoryTree.PartialLightNodeId);
        Assert.True(complete.IsUnlocked(TheoryTree.PartialLightNodeId));
        Assert.True(complete.HasEffect(TheoryEffectFlags.PartialLightSpeedCheat));
    }

    [Fact]
    public void Tree_UnlockAllNodesReachesUnifiedFieldDeterministically()
    {
        TheoryProgress first = UnlockEverything();
        TheoryProgress second = UnlockEverything();

        Assert.Equal(TheoryTree.Count, first.UnlockedCount);
        Assert.Equal(first.UnlockedNodes, second.UnlockedNodes);
        Assert.Equal(first.Effects, second.Effects);

        TheoryEffectFlags expected = TheoryEffectFlags.None;
        foreach (TheoryTechNode node in TheoryTree.All)
        {
            expected |= node.Effects;
        }

        Assert.Equal(expected, first.Effects);
        Assert.True(first.HasEffect(TheoryEffectFlags.UnifiedField));
        Assert.True(first.HasEffect(TheoryEffectFlags.PhysicsHack));
    }

    [Fact]
    public void Tree_AccidentIsDeterministicForSameAttempt()
    {
        for (int attempt = 0; attempt < 4; attempt++)
        {
            TheoryProgress first = PhysicsTheoryTestKit.MaxUnderstandingProgress();
            PhysicsTheoryTestKit.UnlockPrerequisites(first, TheoryTree.PhysicsHackNodeId, PhysicsTheoryTestKit.RichBudget());
            TheoryUnlockResult firstResult = TheoryTree.TryUnlock(
                TheoryTree.PhysicsHackNodeId,
                first,
                PhysicsTheoryTestKit.RichBudget(),
                attempt);

            TheoryProgress second = PhysicsTheoryTestKit.MaxUnderstandingProgress();
            PhysicsTheoryTestKit.UnlockPrerequisites(second, TheoryTree.PhysicsHackNodeId, PhysicsTheoryTestKit.RichBudget());
            TheoryUnlockResult secondResult = TheoryTree.TryUnlock(
                TheoryTree.PhysicsHackNodeId,
                second,
                PhysicsTheoryTestKit.RichBudget(),
                attempt);

            Assert.True(firstResult.Success);
            Assert.True(secondResult.Success);
            Assert.Equal(firstResult.AccidentTriggered, secondResult.AccidentTriggered);
            Assert.Equal(firstResult.Risk, secondResult.Risk);
        }
    }

    [Fact]
    public void Tree_HashRollIsBoundedAndDeterministic()
    {
        for (int attempt = 0; attempt < 8; attempt++)
        {
            double first = TheoryHash.Unit("node-test", attempt);
            double second = TheoryHash.Unit("node-test", attempt);
            Assert.Equal(first, second);
            Assert.InRange(first, 0.0, 0.9999999999999999);
            Assert.False(TheoryHash.Roll("node-test", attempt, 0.0));
            Assert.True(TheoryHash.Roll("node-test", attempt, 1.0));
            Assert.False(TheoryHash.Roll("node-test", attempt, double.NaN));
        }

        Assert.Equal(TheoryHash.Fnv1a64("abc"), TheoryHash.Fnv1a64("abc"));
        Assert.NotEqual(TheoryHash.Fnv1a64("abc"), TheoryHash.Fnv1a64("abd"));
        Assert.Throws<ArgumentNullException>(() => TheoryHash.Fnv1a64(null!));
        Assert.Throws<ArgumentNullException>(() => TheoryHash.Unit(null!));
        Assert.Throws<ArgumentNullException>(() => TheoryHash.Roll(null!, 0, 0.5));
    }

    [Fact]
    public void Tree_InBranchAndEffectsOf_AreConsistent()
    {
        int total = 0;
        foreach (TheoryBranch branch in Enum.GetValues<TheoryBranch>())
        {
            IReadOnlyList<TheoryTechNode> nodes = TheoryTree.InBranch(branch);
            total += nodes.Count;
            foreach (TheoryTechNode node in nodes)
            {
                Assert.Equal(branch, node.Branch);
            }
        }

        Assert.Equal(TheoryTree.Count, total);

        TheoryEffectFlags effects = TheoryTree.EffectsOf(new[]
        {
            TheoryTree.PartialLightNodeId,
            TheoryTree.PhysicsHackNodeId,
            "no-such-node",
        });
        Assert.True((effects & TheoryEffectFlags.PartialLightSpeedCheat) != 0);
        Assert.True((effects & TheoryEffectFlags.PhysicsHack) != 0);
        Assert.Equal(TheoryEffectFlags.None, TheoryTree.EffectsOf(Array.Empty<string>()));
        Assert.Throws<ArgumentNullException>(() => TheoryTree.EffectsOf(null!));
        Assert.Throws<ArgumentException>(() => TheoryTree.EffectsOf(new string[] { null! }));
    }

    [Fact]
    public void Progress_StudyClampsAndIgnoresNonPositive()
    {
        var progress = new TheoryProgress();
        TheoryDefinition strings = TheoryCatalog.Get(TheoryCatalog.StringTheoryId);
        Assert.Equal(0, progress.UnderstandingOf(strings.Id));
        Assert.Equal(strings.MaxUnderstandingLevel, progress.Study(strings.Id, 99));
        Assert.Equal(strings.MaxUnderstandingLevel, progress.Study(strings.Id, 0));
        Assert.Equal(strings.MaxUnderstandingLevel, progress.Study(strings.Id, -3));
        Assert.Equal(0, progress.UnderstandingOf("no-such-theory"));
        Assert.Single(progress.Understanding);
        Assert.Throws<KeyNotFoundException>(() => progress.Study("no-such-theory"));
        Assert.Throws<ArgumentNullException>(() => progress.Study(null!));
        Assert.Throws<ArgumentNullException>(() => progress.UnderstandingOf(null!));
        Assert.Throws<ArgumentNullException>(() => progress.IsUnlocked(null!));
    }

    [Fact]
    public void Tree_CostAndBudget_ClampAndCover()
    {
        var cost = new TheoryCost(-5.0, double.NaN, -2, -10.0);
        Assert.Equal(0.0, cost.Credits);
        Assert.Equal(0.0, cost.DataPoints);
        Assert.Equal(0, cost.Artifacts);
        Assert.Equal(0.0, cost.GameSeconds);
        Assert.True(cost.IsFree);

        var budget = new TheoryBudget(double.PositiveInfinity, -1.0, -4, double.NaN);
        Assert.Equal(0.0, budget.Credits);
        Assert.Equal(0.0, budget.DataPoints);
        Assert.Equal(0, budget.Artifacts);
        Assert.Equal(0.0, budget.GameSeconds);

        var rich = new TheoryBudget(100.0, 50.0, 2, 10.0);
        var need = new TheoryCost(100.0, 50.0, 2, 10.0);
        Assert.True(rich.Covers(need));
        TheoryBudget remains = rich.Spend(need);
        Assert.Equal(TheoryBudget.Zero, remains);
        Assert.Throws<InvalidOperationException>(() => rich.Spend(new TheoryCost(101.0, 0.0, 0, 0.0)));
    }

    [Fact]
    public void Tree_NullArgumentsAreRejected()
    {
        var progress = new TheoryProgress();
        TheoryBudget budget = PhysicsTheoryTestKit.RichBudget();
        Assert.Throws<ArgumentNullException>(() => TheoryTree.Evaluate(null!, progress, budget));
        Assert.Throws<ArgumentNullException>(() => TheoryTree.Evaluate(TheoryTree.StringsBasicsNodeId, null!, budget));
        Assert.Throws<ArgumentNullException>(() => TheoryTree.TryUnlock(null!, progress, budget));
        Assert.Throws<ArgumentNullException>(() => TheoryTree.TryUnlock(TheoryTree.StringsBasicsNodeId, null!, budget));
    }

    private static TheoryProgress UnlockEverything()
    {
        TheoryProgress progress = PhysicsTheoryTestKit.MaxUnderstandingProgress();
        TheoryBudget budget = PhysicsTheoryTestKit.RichBudget();
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (TheoryTechNode node in TheoryTree.All)
            {
                if (progress.IsUnlocked(node.Id))
                {
                    continue;
                }

                TheoryUnlockResult result = TheoryTree.TryUnlock(node.Id, progress, budget, attemptIndex: 0);
                if (result.Success)
                {
                    budget = result.RemainingBudget;
                    changed = true;
                }
            }
        }

        return progress;
    }
}