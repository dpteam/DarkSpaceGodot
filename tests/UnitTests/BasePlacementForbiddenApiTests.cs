using System;
using System.IO;
using System.Text;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Границы Phase 1 строительства базы: чистое детерминированное ядро без системных часов/ГПСЧ,
/// автономная PS1-панель без сцен/ассетов и отсутствие подключения панели к остальному UI.
/// </summary>
public sealed class BasePlacementForbiddenApiTests
{
    private static string FindRepoRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(directory))
        {
            if (File.Exists(Path.Combine(directory, "DarkSpace.sln")))
            {
                return directory;
            }

            DirectoryInfo? parent = Directory.GetParent(directory);
            directory = parent?.FullName;
        }

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }

    private static string StripComments(string source)
    {
        var builder = new StringBuilder(source.Length);
        bool inBlock = false;
        string[] lines = source.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        foreach (string line in lines)
        {
            string current = line;
            var kept = new StringBuilder();
            int i = 0;
            while (i < current.Length)
            {
                if (inBlock)
                {
                    int end = current.IndexOf("*/", i, StringComparison.Ordinal);
                    if (end < 0)
                    {
                        i = current.Length;
                    }
                    else
                    {
                        inBlock = false;
                        i = end + 2;
                    }

                    continue;
                }

                if (i + 1 < current.Length && current[i] == '/' && current[i + 1] == '/')
                {
                    break;
                }

                if (i + 1 < current.Length && current[i] == '/' && current[i + 1] == '*')
                {
                    inBlock = true;
                    i += 2;
                    continue;
                }

                kept.Append(current[i]);
                i++;
            }

            builder.Append(kept).Append('\n');
        }

        return builder.ToString();
    }

    [Fact]
    public void CorePlacementSources_ExistAndAvoidForbiddenApis()
    {
        string directory = Path.Combine(FindRepoRoot(), "src", "Core", "Bases");
        string[] expected =
        {
            "BasePlacementEnums.cs",
            "BasePlacementModels.cs",
            "BasePlacementCatalog.cs",
            "BasePlacementState.cs",
            "BasePlacementValidator.cs",
            "BasePlacementSystem.cs",
            "BasePlacementSaveState.cs",
            "BaseTerrainSampler.cs",
        };
        foreach (string file in expected)
        {
            Assert.True(File.Exists(Path.Combine(directory, file)), $"Нет файла {file}");
        }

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
            "res://",
            ".tscn",
            "PackedScene",
            "WorldSimulation",
            "SimulationSnapshot",
            "SnapshotDigest",
        };

        string[] files = Directory.GetFiles(directory, "BasePlacement*.cs");
        Assert.True(files.Length >= 7, $"Файлов размещения: {files.Length}");
        foreach (string file in files)
        {
            string code = StripComments(File.ReadAllText(file));
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, code, StringComparison.Ordinal);
            }
        }

        string terrain = StripComments(File.ReadAllText(Path.Combine(directory, "BaseTerrainSampler.cs")));
        foreach (string token in forbidden)
        {
            Assert.DoesNotContain(token, terrain, StringComparison.Ordinal);
        }

        Assert.Contains("SeedHelper.Combine", terrain, StringComparison.Ordinal);
        Assert.Contains("CurrentSchemaVersion = 1", File.ReadAllText(
            Path.Combine(directory, "BasePlacementSaveState.cs")), StringComparison.Ordinal);
    }

    [Fact]
    public void CorePlacement_UsesDeterministicSeedsAndPhase0Systems()
    {
        string directory = Path.Combine(FindRepoRoot(), "src", "Core", "Bases");
        string system = File.ReadAllText(Path.Combine(directory, "BasePlacementSystem.cs"));
        Assert.Contains("BaseSystem.StartConstruction", system, StringComparison.Ordinal);
        Assert.Contains("BaseSystem.Demolish", system, StringComparison.Ordinal);
        Assert.Contains("BaseSystem.StartUpgrade", system, StringComparison.Ordinal);

        string validator = File.ReadAllText(Path.Combine(directory, "BasePlacementValidator.cs"));
        Assert.Contains("Collision", validator, StringComparison.Ordinal);
        Assert.Contains("SlopeTooSteep", validator, StringComparison.Ordinal);
        Assert.Contains("NoPowerLink", validator, StringComparison.Ordinal);
        Assert.Contains("NoOxygenLink", validator, StringComparison.Ordinal);

        string saveState = File.ReadAllText(Path.Combine(directory, "BasePlacementSaveState.cs"));
        Assert.Contains("JsonNamingPolicy.CamelCase", saveState, StringComparison.Ordinal);
        Assert.Contains("CultureInfo.InvariantCulture", saveState, StringComparison.Ordinal);
        Assert.Contains("TryReadJson", saveState, StringComparison.Ordinal);
    }

    [Fact]
    public void UiBaseBuilderPanel_IsAutonomousSelfDrawn640x480()
    {
        string root = FindRepoRoot();
        string panelPath = Path.Combine(root, "src", "UI", "Gameplay", "BaseBuilderPanel.cs");
        Assert.True(File.Exists(panelPath), "Нет файла BaseBuilderPanel.cs");
        string panel = File.ReadAllText(panelPath);
        Assert.Contains("class BaseBuilderPanel", panel, StringComparison.Ordinal);
        Assert.Contains(": Control", panel, StringComparison.Ordinal);
        Assert.Contains("IUiHandTarget", panel, StringComparison.Ordinal);
        Assert.Contains("override void _Draw()", panel, StringComparison.Ordinal);
        Assert.Contains("DrawString(", panel, StringComparison.Ordinal);
        Assert.Contains("ThemeDB.FallbackFont", panel, StringComparison.Ordinal);
        Assert.Contains("640f", panel, StringComparison.Ordinal);
        Assert.Contains("480f", panel, StringComparison.Ordinal);
        Assert.Contains("InputEventKey", panel, StringComparison.Ordinal);
        Assert.Contains("InputEventMouseMotion", panel, StringComparison.Ordinal);
        Assert.Contains("InputEventMouseButton", panel, StringComparison.Ordinal);
        Assert.Contains("InputEventJoypadButton", panel, StringComparison.Ordinal);
        Assert.Contains("InputEventJoypadMotion", panel, StringComparison.Ordinal);
        Assert.Contains("\"ПОСТРОЙКА\"", panel, StringComparison.Ordinal);
        Assert.Contains("\"СНОС\"", panel, StringComparison.Ordinal);
        Assert.Contains("\"АПГРЕЙД\"", panel, StringComparison.Ordinal);
        Assert.Contains("ПОДТВЕРДИТЬ", panel, StringComparison.Ordinal);
        Assert.Contains("ОТМЕНА", panel, StringComparison.Ordinal);
        Assert.Contains("ПОВОРОТ", panel, StringComparison.Ordinal);
        Assert.Contains("BasePlacementValidator", panel, StringComparison.Ordinal);
        Assert.DoesNotContain("res://", panel, StringComparison.Ordinal);
        Assert.DoesNotContain(".tscn", panel, StringComparison.Ordinal);
        Assert.DoesNotContain("PackedScene", panel, StringComparison.Ordinal);
        Assert.DoesNotContain("GetNode", panel, StringComparison.Ordinal);
        Assert.DoesNotContain("System.Random", panel, StringComparison.Ordinal);
        Assert.DoesNotContain("DateTime", panel, StringComparison.Ordinal);
        Assert.DoesNotContain("Guid", panel, StringComparison.Ordinal);
        Assert.DoesNotContain("GetHashCode", panel, StringComparison.Ordinal);
        Assert.DoesNotContain("Console.WriteLine", panel, StringComparison.Ordinal);
        Assert.DoesNotContain("Thread.Sleep", panel, StringComparison.Ordinal);

        foreach (string file in Directory.GetFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories))
        {
            if (string.Equals(Path.GetFullPath(file), Path.GetFullPath(panelPath), StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Assert.DoesNotContain("BaseBuilderPanel", File.ReadAllText(file), StringComparison.Ordinal);
        }

        foreach (string file in Directory.GetFiles(Path.Combine(root, "src"), "*.tscn", SearchOption.AllDirectories))
        {
            Assert.DoesNotContain("BaseBuilderPanel", File.ReadAllText(file), StringComparison.Ordinal);
        }
    }
}