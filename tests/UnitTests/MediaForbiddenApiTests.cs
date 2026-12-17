using System;
using System.IO;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Запрещённые API в ядре инопланетных СМИ: никаких системных часов, ГПСЧ, Guid, строковых
/// хешей, Godot, консоли, блокирующих вызовов и текущей культуры.
/// </summary>
public sealed class MediaForbiddenApiTests
{
    [Fact]
    public void CoreMediaSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string directory = Path.Combine(root!, "src", "Core", "Media");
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
    public void CoreMediaSources_UseInvariantCultureForText()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string textFile = Path.Combine(root!, "src", "Core", "Media", "MediaText.cs");
        string text = File.ReadAllText(textFile);
        Assert.Contains("CultureInfo.InvariantCulture", text, StringComparison.Ordinal);
        string addressFile = Path.Combine(root!, "src", "Core", "Media", "MediaAddressFormatter.cs");
        string address = File.ReadAllText(addressFile);
        Assert.Contains("CultureInfo.InvariantCulture", address, StringComparison.Ordinal);
    }

    [Fact]
    public void CoreMediaSeeds_HaveNoHiddenGuidOrHashDependency()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string seedsFile = Path.Combine(root!, "src", "Core", "Media", "MediaSeeds.cs");
        string text = File.ReadAllText(seedsFile);
        Assert.Contains("SeedHelper.Combine", text, StringComparison.Ordinal);
        Assert.Contains("Mix(", text, StringComparison.Ordinal);
        Assert.DoesNotContain("GetHashCode", text, StringComparison.Ordinal);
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