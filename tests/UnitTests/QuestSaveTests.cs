using DarkSpace.Core.Npc;
using DarkSpace.Core.Quests;
using DarkSpace.Core.Sandbox;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON-сохранения журнала заданий (схема 1), ремонта битых данных и лимитов.</summary>
public sealed class QuestSaveTests
{
    private static QuestService PopulatedService()
    {
        var service = new QuestService(QuestTestKit.WorldSeed);
        // Завершённое с выбором.
        service.Offer(QuestTestKit.Offer("story-pilgrim-road", "pilgrim"), 100.0);
        service.Accept("pilgrim", 100.0);
        service.Advance("pilgrim", "collect-relic", 1, 110.0);
        service.Advance("pilgrim", "deliver-relic", 1, 111.0);
        service.Complete("pilgrim", 120.0, "keep");

        // Активное с частичным прогрессом и отслеживанием.
        service.Offer(QuestTestKit.Offer("side-lost-cargo", "cargo"), 130.0);
        service.Accept("cargo", 130.0);
        service.Advance("cargo", "find-container", 1, 140.0);
        service.Advance("cargo", "deliver-container", 1, 141.0);
        service.Track("cargo");

        // Предложение.
        service.Offer(PersonalQuestGenerator.Generate(QuestTestKit.PersonalRequest(slot: 2)), 150.0);

        // Проваленное.
        service.Offer(QuestTestKit.Offer("side-old-debt", "failed"), 160.0);
        service.Accept("failed", 160.0);
        service.Fail("failed", 170.0, "Тестовый провал");

        service.StartChain("ark-echo");
        return service;
    }

    [Fact]
    public void SaveState_RoundTripJson_PreservesJournalAndChains()
    {
        QuestService service = PopulatedService();
        QuestSaveState exported = service.ExportSaveState();
        string json = exported.ToJson();
        Assert.False(string.IsNullOrWhiteSpace(json));

        QuestSaveState restored = QuestSaveState.FromJson(json);
        Assert.Equal(QuestSaveState.CurrentSchemaVersion, restored.SchemaVersion);
        Assert.Equal(QuestTestKit.WorldSeed, restored.WorldSeed);
        Assert.Equal(exported.Entries.Count, restored.Entries.Count);
        Assert.Equal(exported.Chains.Count, restored.Chains.Count);
        Assert.Equal(exported.TotalCompleted, restored.TotalCompleted);
        Assert.Equal(exported.TotalFailed, restored.TotalFailed);
        foreach (QuestEntry original in exported.Entries)
        {
            QuestEntry? copy = restored.Entries.Find(e => e.InstanceId == original.InstanceId);
            Assert.NotNull(copy);
            Assert.Equal(original.Status, copy!.Status);
            Assert.Equal(original.DefinitionId, copy.DefinitionId);
            Assert.Equal(original.Definition.Title, copy.Definition.Title);
            Assert.Equal(original.SelectedChoiceId, copy.SelectedChoiceId);
            Assert.Equal(original.Tracked, copy.Tracked);
            Assert.Equal(original.Progress.Count, copy.Progress.Count);
            foreach (QuestObjectiveProgress p in original.Progress)
            {
                Assert.Equal(p.Current, copy.FindProgress(p.ObjectiveId)!.Current);
                Assert.Equal(p.Completed, copy.FindProgress(p.ObjectiveId)!.Completed);
            }
        }

        QuestChainState? chain = restored.Chains.Find(c => c.ChainId == "ark-echo");
        Assert.NotNull(chain);
        Assert.True(chain!.Started);
        Assert.Contains("ark-echo-1", chain.CurrentChapterIds);
    }

    [Fact]
    public void SaveState_Json_UsesCamelCaseStringEnumsAndSchemaVersion()
    {
        QuestSaveState state = PopulatedService().ExportSaveState();
        string json = state.ToJson();
        Assert.Contains("\"schemaVersion\": 1", json);
        Assert.Contains("\"contentVersion\":", json);
        Assert.Contains("\"entries\":", json);
        Assert.Contains("\"chains\":", json);
        Assert.Contains("\"status\": \"completed\"", json);
        Assert.Contains("\"type\": \"personalNpc\"", json);
        Assert.DoesNotContain("\"Status\"", json);
    }

    [Fact]
    public void SaveState_BrokenJson_ThrowsOrReturnsFalse_AndEmptyValidJsonNormalizes()
    {
        Assert.False(QuestSaveState.TryFromJson(null, out QuestSaveState? a));
        Assert.Null(a);
        Assert.False(QuestSaveState.TryFromJson("", out _));
        Assert.False(QuestSaveState.TryFromJson("   ", out _));
        Assert.False(QuestSaveState.TryFromJson("{not json", out _));
        Assert.False(QuestSaveState.TryFromJson("[]", out _));
        Assert.False(QuestSaveState.TryFromJson("{\"schemaVersion\": 2}", out _));
        Assert.False(QuestSaveState.TryFromJson("{\"schemaVersion\": 0, \"entries\": []}", out _));
        Assert.False(QuestSaveState.TryFromJson("{\"schemaVersion\": 1, \"entries\": [{\"status\": \"nonsense\"}]}", out _));
        Assert.False(QuestSaveState.TryFromJson("null", out _));
        Assert.Throws<ArgumentNullException>(() => QuestSaveState.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => QuestSaveState.FromJson(""));
        Assert.Throws<InvalidDataException>(() => QuestSaveState.FromJson("{broken"));
        Assert.Throws<InvalidDataException>(() => QuestSaveState.FromJson("{\"schemaVersion\": 99}"));

        QuestSaveState empty = QuestSaveState.FromJson("{\"schemaVersion\": 1}");
        Assert.NotNull(empty.Entries);
        Assert.NotNull(empty.Chains);
        Assert.Empty(empty.Entries);
        Assert.Empty(empty.Chains);
        Assert.Equal(QuestSeeds.ContentVersion, empty.ContentVersion);
        Assert.Equal(1, empty.SchemaVersion);
    }

    [Fact]
    public void SaveState_Normalize_RepairsNullsInvalidEnumsAndTimers()
    {
        var entry = new QuestEntry
        {
            InstanceId = "",
            Definition = QuestCatalog.Get("side-lost-cargo")!.Clone(),
            Status = (QuestStatus)999,
            OfferedAtSimTime = double.NaN,
            AcceptedAtSimTime = -50.0,
            DeadlineSimTime = double.PositiveInfinity,
            CompletedAtSimTime = -1.0,
            RepeatAvailableAtSimTime = -2.0,
            Progress = null!,
            Hooks = null!,
            IssuerArchetype = (NpcArchetype)999,
            Theme = (PersonalQuestTheme)999,
        };
        var state = new QuestSaveState
        {
            SchemaVersion = 77,
            ContentVersion = 0,
            SimTime = double.NaN,
            TotalCompleted = -5,
            TotalFailed = 999_999_999,
            Entries = new List<QuestEntry> { null!, entry },
            Chains = new List<QuestChainState>
            {
                null!,
                new QuestChainState { ChainId = "ark-echo", CurrentChapterIds = null!, CompletedChapterIds = null!, Choices = null!, Flags = null! },
            },
        };
        QuestSaveState clamped = state.Clamped();
        Assert.Equal(QuestSaveState.CurrentSchemaVersion, clamped.SchemaVersion);
        Assert.Equal(QuestSeeds.ContentVersion, clamped.ContentVersion);
        Assert.Equal(0.0, clamped.SimTime);
        Assert.Equal(0, clamped.TotalCompleted);
        Assert.Equal(10_000_000, clamped.TotalFailed);
        Assert.Single(clamped.Entries);
        QuestEntry repaired = clamped.Entries[0];
        Assert.Equal("side-lost-cargo", repaired.InstanceId);
        Assert.Equal(QuestStatus.Offered, repaired.Status);
        Assert.Equal(0.0, repaired.OfferedAtSimTime);
        Assert.Equal(0.0, repaired.AcceptedAtSimTime);
        Assert.Equal(0.0, repaired.DeadlineSimTime);
        Assert.NotNull(repaired.Progress);
        Assert.NotEmpty(repaired.Progress);
        Assert.NotNull(repaired.Hooks);
        Assert.Null(repaired.IssuerArchetype);
        Assert.Null(repaired.Theme);
        Assert.Single(clamped.Chains);
        // Исходный объект не мутирован Clamped.
        Assert.Equal(77, state.SchemaVersion);
        Assert.Null(entry.Hooks);
    }

    [Fact]
    public void SaveState_Normalize_DropsNullDefinitionsDeduplicatesAndRepairsProgress()
    {
        QuestEntry good = QuestEntry.FromOffer(QuestTestKit.Offer("side-lost-cargo", "same"), QuestStatus.Offered, 10.0);
        QuestEntry duplicate = QuestEntry.FromOffer(QuestTestKit.Offer("side-old-debt", "same"), QuestStatus.Offered, 11.0);
        QuestEntry nullDef = new() { InstanceId = "broken", Definition = null! };
        var state = new QuestSaveState
        {
            SchemaVersion = 1,
            Entries = { good, duplicate, nullDef },
        };
        state.Normalize();
        Assert.Single(state.Entries);
        Assert.Equal("side-lost-cargo", state.Entries[0].DefinitionId);

        QuestDefinition def = QuestCatalog.Get("side-lost-cargo")!.Clone();
        var entry = new QuestEntry
        {
            InstanceId = "e1",
            DefinitionId = def.Id,
            Definition = def,
            Status = QuestStatus.Completed,
            Progress = new List<QuestObjectiveProgress>
            {
                new() { ObjectiveId = "find-container", Current = 0, Required = 1, Completed = false },
            },
        };
        var second = new QuestSaveState { SchemaVersion = 1, Entries = { entry } };
        second.Normalize();
        QuestEntry repaired = second.Entries[0];
        Assert.Equal(2, repaired.Progress.Count);
        Assert.All(repaired.Progress, p => Assert.True(p.Completed));
        Assert.Equal(1, repaired.FindProgress("find-container")!.Current);
        Assert.Equal(1, repaired.FindProgress("deliver-container")!.Current);
        Assert.False(repaired.Tracked);
    }

    [Fact]
    public void SaveState_Normalize_DefersExcessActiveAndLimitsTracked()
    {
        var state = new QuestSaveState { SchemaVersion = 1 };
        for (int i = 0; i < QuestLimits.MaxActive + 3; i++)
        {
            QuestEntry entry = QuestEntry.FromOffer(QuestTestKit.Offer("side-lost-cargo", "active-" + i), QuestStatus.Active, 10.0 + i);
            entry.Tracked = true;
            state.Entries.Add(entry);
        }

        state.Normalize();
        int active = state.Entries.Count(e => e.Status == QuestStatus.Active);
        int deferred = state.Entries.Count(e => e.Status == QuestStatus.Deferred);
        int tracked = state.Entries.Count(e => e.Tracked);
        Assert.Equal(QuestLimits.MaxActive, active);
        Assert.Equal(3, deferred);
        Assert.Equal(QuestLimits.MaxTracked, tracked);
        Assert.All(state.Entries.Where(e => e.Status == QuestStatus.Deferred), e => Assert.False(e.Tracked));
    }

    [Fact]
    public void SaveState_Normalize_LimitsEntriesAndChains()
    {
        var state = new QuestSaveState { SchemaVersion = 1 };
        for (int i = 0; i < QuestLimits.MaxEntries + 10; i++)
        {
            state.Entries.Add(QuestEntry.FromOffer(QuestTestKit.Offer("side-lost-cargo", "e" + i), QuestStatus.Declined, 1.0));
        }

        for (int i = 0; i < QuestLimits.MaxChains + 5; i++)
        {
            state.Chains.Add(new QuestChainState { ChainId = "chain-" + i, Started = true });
        }

        state.Normalize();
        Assert.Equal(QuestLimits.MaxEntries, state.Entries.Count);
        Assert.Equal(QuestLimits.MaxChains, state.Chains.Count);
    }

    [Fact]
    public void Service_ImportSaveState_ReplacesLogAndContinuesProgress()
    {
        QuestService source = PopulatedService();
        string json = source.ExportSaveState().ToJson();
        QuestService restored = QuestService.FromJson(QuestTestKit.WorldSeed, json);
        Assert.Equal(source.Log.Entries.Count, restored.Log.Entries.Count);
        QuestEntry? cargo = restored.Log.Find("cargo");
        Assert.NotNull(cargo);
        Assert.Equal(QuestStatus.ReadyToReturn, cargo!.Status);
        Assert.Equal(1, cargo.FindProgress("find-container")!.Current);
        Assert.True(cargo.Tracked);
        QuestResult done = restored.Complete("cargo", 500.0);
        Assert.True(done.Success);
        Assert.Equal(2, restored.Log.TotalCompleted);
        Assert.Equal(1, source.Log.TotalCompleted);
    }

    [Fact]
    public void Service_ImportSaveState_PreservesSandboxIsolation()
    {
        QuestService sandboxService = new(QuestTestKit.WorldSeed, QuestTestKit.Sandbox());
        sandboxService.Offer(QuestTestKit.Offer("side-lost-cargo", "cargo"), 10.0);
        sandboxService.Accept("cargo", 10.0);
        QuestSaveState state = sandboxService.ExportSaveState();
        Assert.True(state.SandboxIsolated);
        QuestService restored = new(QuestTestKit.WorldSeed);
        restored.ImportSaveState(state);
        Assert.True(restored.Log.SandboxIsolated);
        restored.Advance("cargo", "find-container", 1, 20.0);
        restored.Advance("cargo", "deliver-container", 1, 21.0);
        QuestResult done = restored.Complete("cargo", 30.0);
        Assert.True(done.Reward!.SuppressedBySandbox);
        Assert.Equal(0, done.Reward.Credits);
    }

    [Fact]
    public void Service_ImportSaveState_NormalizesTamperedStateAndHandlesNullArgument()
    {
        QuestService service = new(QuestTestKit.WorldSeed);
        Assert.Throws<ArgumentNullException>(() => service.ImportSaveState(null!));
        var tampered = new QuestSaveState
        {
            SchemaVersion = 1,
            SimTime = -10.0,
            TotalCompleted = -3,
            Entries = null!,
            Chains = null!,
        };
        service.ImportSaveState(tampered);
        Assert.Empty(service.Log.Entries);
        Assert.Empty(service.Log.Chains);
        Assert.Equal(0.0, service.Log.SimTime);
        Assert.Equal(0, service.Log.TotalCompleted);
    }

    [Fact]
    public void SaveState_ExportIsDeterministic()
    {
        QuestService a = PopulatedService();
        QuestService b = PopulatedService();
        Assert.Equal(a.ExportSaveState().ToJson(), b.ExportSaveState().ToJson());
    }
}
