using System;
using System.IO;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Запрещённые API в ядре мыслей и разговоров: никаких системных часов, ГПСЧ, Guid,
/// строковых хешей, Godot, консоли, блокирующих вызовов и текущей культуры.
/// </summary>
public sealed class MarkovForbiddenApiTests
{
    [Fact]
    public void CoreMarkovSources_DoNotUseForbiddenApis()
    {
        string directory = Path.Combine(RequireRepoRoot(), "src", "Core", "MarkovReasoning");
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
    public void CoreMarkovTextAndState_UseInvariantCulture()
    {
        string directory = Path.Combine(RequireRepoRoot(), "src", "Core", "MarkovReasoning");
        string text = File.ReadAllText(Path.Combine(directory, "MarkovText.cs"));
        Assert.Contains("CultureInfo.InvariantCulture", text, StringComparison.Ordinal);
        string state = File.ReadAllText(Path.Combine(directory, "MarkovState.cs"));
        Assert.Contains("CultureInfo.InvariantCulture", state, StringComparison.Ordinal);
    }

    [Fact]
    public void CoreMarkovSeeds_UseSeedHelperAndSplitMix()
    {
        string seeds = File.ReadAllText(
            Path.Combine(RequireRepoRoot(), "src", "Core", "MarkovReasoning", "MarkovSeeds.cs"));
        Assert.Contains("SeedHelper.Combine", seeds, StringComparison.Ordinal);
        Assert.Contains("Mix(", seeds, StringComparison.Ordinal);
        Assert.DoesNotContain("GetHashCode", seeds, StringComparison.Ordinal);
        Assert.DoesNotContain("System.Random", seeds, StringComparison.Ordinal);
    }

    private static string RequireRepoRoot()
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

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }
}