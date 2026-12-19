using System;
using System.IO;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Запрещённые API и границы модуля населения: чистое ядро без Godot/часов/системного ГПСЧ,
/// без влияния на WorldSimulation/снимок/golden; UI-файлы существуют и поддерживают ввод.
/// </summary>
public sealed class PopulationForbiddenApiTests
{
    [Fact]
    public void CorePopulationSources_DoNotUseForbiddenApis()
    {
        string directory = Path.Combine(PopulationTestKit.RequireRepoRoot(), "src", "Core", "Population");
        string[] files = Directory.GetFiles(directory, "*.cs");
        Assert.True(files.Length >= 10, $"Файлов модуля населения: {files.Length}");
        string[] forbidden =
        {
            "DateTime",
            "DateTimeOffset",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "Thread.Sleep",
            "Stopwatch",
            "Environment.TickCount",
            "CultureInfo.CurrentCulture",
            "CultureInfo.CurrentUICulture",
            "WorldSimulation",
            "SimulationSnapshot",
            "SnapshotDigest",
            "SaveGame",
        };
        foreach (string file in files)
        {
            string code = PopulationTestKit.StripComments(File.ReadAllText(file));
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, code, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void CorePopulation_SeedsAndStateUseDeterministicApisAndInvariantCulture()
    {
        string directory = Path.Combine(PopulationTestKit.RequireRepoRoot(), "src", "Core", "Population");
        string seeds = File.ReadAllText(Path.Combine(directory, "PopulationSeeds.cs"));
        Assert.Contains("SeedHelper.Combine", seeds, StringComparison.Ordinal);
        Assert.Contains("Mix(", seeds, StringComparison.Ordinal);
        Assert.Contains("GoldenGamma", seeds, StringComparison.Ordinal);
        Assert.DoesNotContain("GetHashCode", PopulationTestKit.StripComments(seeds), StringComparison.Ordinal);

        string state = File.ReadAllText(Path.Combine(directory, "PopulationState.cs"));
        Assert.Contains("CurrentSchemaVersion = 1", state, StringComparison.Ordinal);
        Assert.Contains("CultureInfo.InvariantCulture", state, StringComparison.Ordinal);
        Assert.Contains("JsonNamingPolicy.CamelCase", state, StringComparison.Ordinal);
        Assert.Contains("JsonStringEnumConverter", state, StringComparison.Ordinal);
        Assert.Contains("public bool Clamped", state, StringComparison.Ordinal);
        Assert.Contains("public void Normalize()", state, StringComparison.Ordinal);
    }

    [Fact]
    public void CorePopulation_ContainsExpectedPublicContracts()
    {
        string directory = Path.Combine(PopulationTestKit.RequireRepoRoot(), "src", "Core", "Population");
        string[] expectedFiles =
        {
            "PopulationEnums.cs",
            "PopulationSeeds.cs",
            "PopulationModels.cs",
            "PopulationCatalog.cs",
            "PopulationRules.cs",
            "PopulationMember.cs",
            "PopulationMemberGenerator.cs",
            "PopulationReactionRules.cs",
            "PopulationPlanner.cs",
            "PopulationState.cs",
            "PopulationRosterModel.cs",
            "HubPopulationAdapter.cs",
            "PopulationDialogue.cs",
            "PopulationTrade.cs",
            "PopulationStateStore.cs",
        };
        foreach (string file in expectedFiles)
        {
            Assert.True(File.Exists(Path.Combine(directory, file)), $"Нет файла {file}");
        }

        string member = File.ReadAllText(Path.Combine(directory, "PopulationMemberGenerator.cs"));
        Assert.Contains("class NpcPopulationMember", File.ReadAllText(Path.Combine(directory, "PopulationMember.cs")), StringComparison.Ordinal);
        Assert.Contains("NpcPopulationMember", member, StringComparison.Ordinal);
        string planner = File.ReadAllText(Path.Combine(directory, "PopulationPlanner.cs"));
        Assert.Contains("class PopulationPlanner", planner, StringComparison.Ordinal);
        Assert.Contains("PopulationLodPolicy", planner, StringComparison.Ordinal);
        Assert.Contains("PopulationLod", planner, StringComparison.Ordinal);
        Assert.Contains("WorldAnchorId", planner, StringComparison.Ordinal);
        Assert.Contains("LowSpec", planner, StringComparison.Ordinal);
        string adapter = File.ReadAllText(Path.Combine(directory, "HubPopulationAdapter.cs"));
        Assert.Contains("HubPresenceRoster", adapter, StringComparison.Ordinal);
        Assert.Contains("NpcCatalog", adapter, StringComparison.Ordinal);
    }

    [Fact]
    public void UiHubPopulationPanelAndCompanion_ExistAndSupportKeyboardMouseTouchGamepad()
    {
        string root = PopulationTestKit.RequireRepoRoot();
        string panelPath = Path.Combine(root, "src", "UI", "Gameplay", "Hub", "PopulationRosterPanel.cs");
        string companionPath = Path.Combine(root, "src", "UI", "Gameplay", "Hub", "HubPopulationCompanion.cs");
        string adapterPath = Path.Combine(root, "src", "UI", "Gameplay", "Hub", "PopulationDialogueAdapter.cs");
        Assert.True(File.Exists(panelPath));
        Assert.True(File.Exists(companionPath));
        Assert.True(File.Exists(adapterPath));
        string panel = File.ReadAllText(panelPath);
        Assert.Contains("class PopulationRosterPanel", panel, StringComparison.Ordinal);
        Assert.Contains("PopulationRosterModel", panel, StringComparison.Ordinal);
        Assert.Contains("MemberConfirmed", panel, StringComparison.Ordinal);
        Assert.Contains("InputEventScreenTouch", panel, StringComparison.Ordinal);
        Assert.Contains("InputEventJoypadButton", panel, StringComparison.Ordinal);
        Assert.Contains("MouseButton.WheelUp", panel, StringComparison.Ordinal);
        Assert.Contains("HandleKey(", panel, StringComparison.Ordinal);
        Assert.Contains("HandleAction(", panel, StringComparison.Ordinal);
        Assert.Contains("CycleFloor", panel, StringComparison.Ordinal);
        Assert.Contains("DrawMiniPortrait", panel, StringComparison.Ordinal);
        // Горячая клавиша P и геймпадный RB открывают ростер без новых сцен/загрузок.
        Assert.Contains("HandleShortcut", panel, StringComparison.Ordinal);
        Assert.Contains("Key.P", panel, StringComparison.Ordinal);
        Assert.Contains("UiTabNext", panel, StringComparison.Ordinal);
        string adapter = File.ReadAllText(adapterPath);
        Assert.Contains("class PopulationDialogueAdapter", adapter, StringComparison.Ordinal);
        Assert.Contains("PopulationDialogueTree", adapter, StringComparison.Ordinal);
        Assert.Contains("StationDialoguePanel", adapter, StringComparison.Ordinal);
        Assert.Contains("StationNpcAction.PopulationBarter", adapter, StringComparison.Ordinal);
        string companion = File.ReadAllText(companionPath);
        Assert.Contains("class HubPopulationCompanion", companion, StringComparison.Ordinal);
        Assert.Contains("CreateStationRequest", companion, StringComparison.Ordinal);
        Assert.Contains("BuildStationPlan", companion, StringComparison.Ordinal);
        Assert.Contains("AtmosphereFor", companion, StringComparison.Ordinal);
    }
}
