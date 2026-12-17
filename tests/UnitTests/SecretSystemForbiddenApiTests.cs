using System;
using System.IO;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Запрещённые API в ядре секретных систем: никаких системных часов, системного ГПСЧ, Guid,
/// строковых хешей, Godot, консоли, блокирующих вызовов и текущей культуры.
/// </summary>
public sealed class SecretSystemForbiddenApiTests
{
    [Fact]
    public void CoreSecretSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string directory = Path.Combine(root!, "src", "Core", "Secrets");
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
    public void CoreSecretSources_UseInvariantCultureForText()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string textFile = Path.Combine(root!, "src", "Core", "Secrets", "SecretSystemText.cs");
        string text = File.ReadAllText(textFile);
        Assert.Contains("CultureInfo.InvariantCulture", text, StringComparison.Ordinal);
    }

    [Fact]
    public void CoreSecretSources_UseSharedDeterministicSeedsAndStayIsolated()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string seedsFile = Path.Combine(root!, "src", "Core", "Secrets", "SecretSystemSeeds.cs");
        string text = File.ReadAllText(seedsFile);
        Assert.Contains("SeedHelper.Combine", text, StringComparison.Ordinal);
        Assert.Contains("Mix(", text, StringComparison.Ordinal);
        Assert.DoesNotContain("GetHashCode", text, StringComparison.Ordinal);

        string directory = Path.Combine(root!, "src", "Core", "Secrets");
        foreach (string file in Directory.GetFiles(directory, "*.cs"))
        {
            string name = Path.GetFileName(file);
            Assert.DoesNotContain("WorldSimulation", name, StringComparison.Ordinal);
            Assert.DoesNotContain("SimulationSnapshot", name, StringComparison.Ordinal);
        }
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
