using System;
using System.IO;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Запрещённые API и архитектурные границы срезов необычных механик: детерминированное ядро без
/// системных часов/ГПСЧ/Guid/Godot, панель — только presentation-оверлей без новых сцен и загрузок.
/// </summary>
public sealed class UniqueMechanicsForbiddenApiTests
{
    private static readonly string[] CoreForbidden =
    {
        "DateTime",
        "DateTimeOffset",
        "System.Random",
        "new Random(",
        "Random.Shared",
        "Guid",
        "GetHashCode",
        "Godot",
        "Console.",
        "Thread.Sleep",
        "Stopwatch",
        "Environment.TickCount",
        "CultureInfo.CurrentCulture",
        "CultureInfo.CurrentUICulture",
        "WorldSimulation",
        "SimulationSnapshot",
        "IGameCommand",
        "ApplyToWorld",
        "MutateWorld",
        "ChangeScene",
        "PackedScene",
    };

    [Fact]
    public void CoreUniqueSources_ExistAndDoNotUseForbiddenApis()
    {
        string root = FindRepoRoot();
        string directory = Path.Combine(root, "src", "Core", "Unique");
        string[] files = Directory.GetFiles(directory, "*.cs");

        Assert.True(files.Length >= 10, "Ожидалось не менее 10 файлов ядра необычных механик.");
        Assert.True(File.Exists(Path.Combine(directory, "UniqueMechanicResult.cs")));
        Assert.True(File.Exists(Path.Combine(directory, "GravitySlingshotRun.cs")));
        Assert.True(File.Exists(Path.Combine(directory, "EchoLocationRun.cs")));
        Assert.True(File.Exists(Path.Combine(directory, "TradeIntuitionRun.cs")));
        Assert.True(File.Exists(Path.Combine(directory, "UniquePanelModel.cs")));

        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in CoreForbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void CoreUniqueSources_UseDeterministicSeedsOnly()
    {
        string root = FindRepoRoot();
        string directory = Path.Combine(root, "src", "Core", "Unique");
        string noise = File.ReadAllText(Path.Combine(directory, "UniqueNoise.cs"));
        Assert.Contains("SeedHelper.Combine", noise, StringComparison.Ordinal);
        Assert.Contains("DeterministicRandom", noise, StringComparison.Ordinal);

        foreach (string file in Directory.GetFiles(directory, "*.cs"))
        {
            string text = File.ReadAllText(file);
            if (text.Contains("SeedHelper.Combine", StringComparison.Ordinal))
            {
                continue;
            }

            Assert.DoesNotContain("NextDouble(", text, StringComparison.Ordinal);
            Assert.DoesNotContain("NextInt(", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void UniqueMechanicsPanel_IsPresentationOnly640x480Overlay()
    {
        string root = FindRepoRoot();
        string panel = Path.Combine(root, "src", "UI", "Gameplay", "UniqueMechanicsPanel.cs");
        Assert.True(File.Exists(panel), "Панель необычных механик не найдена.");

        string text = File.ReadAllText(panel);
        Assert.Contains("public partial class UniqueMechanicsPanel : Control", text, StringComparison.Ordinal);
        Assert.Contains("using DarkSpace.Core.Unique;", text, StringComparison.Ordinal);
        Assert.Contains("640", text, StringComparison.Ordinal);
        Assert.Contains("480", text, StringComparison.Ordinal);
        Assert.Contains("UniquePanelModel", text, StringComparison.Ordinal);
        Assert.Contains("public void Present(", text, StringComparison.Ordinal);
        Assert.Contains("DrawRect(", text, StringComparison.Ordinal);

        string[] forbidden =
        {
            "ChangeScene",
            "PackedScene",
            "ResourceLoader",
            "FileAccess",
            "HttpRequest",
            "GetTree().",
            "WorldSimulation",
            "SimulationSnapshot",
            "IGameCommand",
            "GD.Print",
            "System.Random",
            "DateTime",
            "Thread.Sleep",
        };
        foreach (string token in forbidden)
        {
            Assert.DoesNotContain(token, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void UniqueMechanics_DoNotAddScenesOrLoadingScreens()
    {
        string root = FindRepoRoot();
        string[] scenes = Directory.GetFiles(root, "*.tscn", SearchOption.AllDirectories);
        foreach (string scene in scenes)
        {
            string name = Path.GetFileName(scene);
            Assert.DoesNotContain("UniqueMechanics", name, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("EchoLocation", name, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Slingshot", name, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("TradeIntuition", name, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void UniqueMechanics_DoNotTouchGoldenOrSnapshotFiles()
    {
        string root = FindRepoRoot();
        string[] golden = Directory.GetFiles(root, "*golden*", SearchOption.AllDirectories);
        foreach (string file in golden)
        {
            Assert.DoesNotContain("Unique", Path.GetFileName(file), StringComparison.OrdinalIgnoreCase);
        }

        string directory = Path.Combine(root, "src", "Core", "Unique");
        foreach (string file in Directory.GetFiles(directory, "*.cs"))
        {
            string text = File.ReadAllText(file);
            Assert.DoesNotContain("SnapshotDigest", text, StringComparison.Ordinal);
            Assert.DoesNotContain("golden", text, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static string FindRepoRoot()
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

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }
}
