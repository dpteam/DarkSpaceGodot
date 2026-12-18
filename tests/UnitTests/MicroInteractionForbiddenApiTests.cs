using System;
using System.IO;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Запрещённые API в ядре микро-взаимодействий: никаких системных часов, системного ГПСЧ,
/// глобальных идентификаторов, строковых хешей, Godot, консоли, блокирующих вызовов, текущей
/// культуры, смены сцен и телепортов. Golden и снимок симуляции не затрагиваются.
/// </summary>
public sealed class MicroInteractionForbiddenApiTests
{
    [Fact]
    public void CoreMicroInteractionSources_DoNotUseForbiddenApis()
    {
        string directory = CoreDirectory();
        string[] files = Directory.GetFiles(directory, "*.cs");
        Assert.NotEmpty(files);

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
            "ChangeScene",
            "res://",
            "Teleport",
            "WorldSimulation",
            "SimulationSnapshot",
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

    [Fact]
    public void CoreMicroInteractionSources_UseDeterministicSeedsAndInvariantText()
    {
        string directory = CoreDirectory();

        string seeds = File.ReadAllText(Path.Combine(directory, "MicroInteractionSeeds.cs"));
        Assert.Contains("SeedHelper.Combine", seeds, StringComparison.Ordinal);
        Assert.Contains("Mix(", seeds, StringComparison.Ordinal);
        Assert.Contains("micro-interactions", seeds, StringComparison.Ordinal);

        string text = File.ReadAllText(Path.Combine(directory, "MicroInteractionText.cs"));
        Assert.Contains("CultureInfo.InvariantCulture", text, StringComparison.Ordinal);

        string state = File.ReadAllText(Path.Combine(directory, "MicroInteractionState.cs"));
        Assert.Contains("CultureInfo.InvariantCulture", state, StringComparison.Ordinal);
        Assert.Contains("JsonNamingPolicy.CamelCase", state, StringComparison.Ordinal);
    }

    [Fact]
    public void CoreMicroInteractionSources_AreIsolatedFromFlightAndGolden()
    {
        string directory = CoreDirectory();
        foreach (string file in Directory.GetFiles(directory, "*.cs"))
        {
            string name = Path.GetFileName(file);
            Assert.DoesNotContain("WorldSimulation", name, StringComparison.Ordinal);
            Assert.DoesNotContain("SimulationSnapshot", name, StringComparison.Ordinal);
            Assert.DoesNotContain("SnapshotDigest", name, StringComparison.Ordinal);
        }
    }

    private static string CoreDirectory()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string directory = Path.Combine(root!, "src", "Core", "Interaction", "MicroInteractions");
        Assert.True(Directory.Exists(directory), "Не найдена папка ядра микро-взаимодействий.");
        return directory;
    }

    private static string? FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory != null)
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