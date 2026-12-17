using System;
using System.IO;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class MultiStarUiAndForbiddenApiTests
{
    [Fact]
    public void CoreMultiStarSources_DoNotUseForbiddenApis()
    {
        string directory = Path.Combine(MultiStarTestKit.RequireRepoRoot(), "src", "Core", "Systems", "MultiStar");
        string[] files = Directory.GetFiles(directory, "*.cs");
        Assert.True(files.Length >= 10, $"Файлов модуля MultiStar: {files.Length}");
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
            string code = MultiStarTestKit.StripComments(File.ReadAllText(file));
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, code, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void CoreMultiStar_UsesDeterministicSeedsSchemaAndNewtonsoftFreeJsonOptions()
    {
        string directory = Path.Combine(MultiStarTestKit.RequireRepoRoot(), "src", "Core", "Systems", "MultiStar");
        string seeds = File.ReadAllText(Path.Combine(directory, "MultiStarSeeds.cs"));
        Assert.Contains("SeedHelper.Combine", seeds, StringComparison.Ordinal);
        Assert.Contains("SystemTag = \"multistar\"", seeds, StringComparison.Ordinal);

        string models = File.ReadAllText(Path.Combine(directory, "MultiStarModels.cs"));
        Assert.Contains("CurrentSchemaVersion = 1", models, StringComparison.Ordinal);
        Assert.Contains("public void Normalize()", models, StringComparison.Ordinal);
        Assert.Contains("public bool Clamped", models, StringComparison.Ordinal);

        string json = File.ReadAllText(Path.Combine(directory, "MultiStarJson.cs"));
        Assert.Contains("JsonNamingPolicy.CamelCase", json, StringComparison.Ordinal);
        Assert.Contains("JsonStringEnumConverter", json, StringComparison.Ordinal);
        Assert.Contains("InvalidDataException", json, StringComparison.Ordinal);
        Assert.Contains("SchemaVersion = 1", json, StringComparison.Ordinal);

        string[] expectedFiles =
        {
            "MultiStarEnums.cs",
            "MultiStarSeeds.cs",
            "MultiStarPalette.cs",
            "MultiStarCatalog.cs",
            "MultiStarModels.cs",
            "KeplerMechanics.cs",
            "MultiStarPlanetZones.cs",
            "MultiStarEclipses.cs",
            "MultiStarStability.cs",
            "MultiStarGenerator.cs",
            "MultiStarLighting.cs",
            "MultiStarSummary.cs",
            "MultiStarJson.cs",
        };
        foreach (string file in expectedFiles)
        {
            Assert.True(File.Exists(Path.Combine(directory, file)), $"Нет файла {file}");
        }
    }

    [Fact]
    public void UiPanel_ExistsAndSupportsKeyboardMouseGamepadAndDraw()
    {
        string root = MultiStarTestKit.RequireRepoRoot();
        string panelPath = Path.Combine(root, "src", "UI", "Gameplay", "MultiStarSystemPanel.cs");
        Assert.True(File.Exists(panelPath));
        Assert.False(File.Exists(Path.ChangeExtension(panelPath, ".tscn")), "Панель не должна иметь отдельную сцену.");
        string panel = File.ReadAllText(panelPath);
        string[] required =
        {
            "class MultiStarSystemPanel : Control",
            "public void Open(MultiStarSystem system",
            "public void Close()",
            "public void HandleKey(Key key)",
            "public void HandleAction(InputAction action)",
            "public override void _Draw()",
            "DrawString(",
            "DrawRect(",
            "DrawLine(",
            "DrawArc(",
            "DrawCircle(",
            "InputEventKey",
            "InputEventMouseButton",
            "InputEventMouseMotion",
            "InputEventJoypadButton",
            "MouseButton.WheelUp",
            "MultiStarSummary.Build",
            "MultiStarDisplaySummary",
            "MultiStarEclipses.ComputeSchedule",
            "MultiStarLighting.Describe",
            "DrawHierarchyTab",
            "DrawOrbitsTab",
            "DrawZonesTab",
            "DrawEclipsesTab",
            "DrawPreviewTab",
        };
        foreach (string token in required)
        {
            Assert.Contains(token, panel, StringComparison.Ordinal);
        }

        string code = MultiStarTestKit.StripComments(panel);
        string[] forbidden = { "res://", "GD.Load", "PackedScene", "System.Random", "new Random(", "DateTime", "Guid", "GetHashCode", "Console.WriteLine" };
        foreach (string token in forbidden)
        {
            Assert.DoesNotContain(token, code, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("new MultiStarSystemPanel", File.ReadAllText(Path.Combine(root, "src", "Core", "Systems", "MultiStar", "MultiStarGenerator.cs")), StringComparison.Ordinal);
    }

    [Fact]
    public void GoldenGenerationSource_IsNotReferencedOrModifiedByMultiStarCore()
    {
        string root = MultiStarTestKit.RequireRepoRoot();
        string directory = Path.Combine(root, "src", "Core", "Systems", "MultiStar");
        foreach (string file in Directory.GetFiles(directory, "*.cs"))
        {
            string code = MultiStarTestKit.StripComments(File.ReadAllText(file));
            Assert.DoesNotContain("StarSystemGenerator", code, StringComparison.Ordinal);
            Assert.DoesNotContain("GalaxyGenerator", code, StringComparison.Ordinal);
            Assert.DoesNotContain("PlanetGenerator", code, StringComparison.Ordinal);
        }
    }
}
