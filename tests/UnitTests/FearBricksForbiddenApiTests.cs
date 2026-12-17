using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Запрещённые API и изоляция сидов в новых файлах «Страха и кирпичей»:
/// никаких системных часов, системного ГПСЧ, строковых хешей, Godot, консоли и текущей культуры.
/// </summary>
public sealed class FearBricksForbiddenApiTests
{
    [Fact]
    public void CoreFearBrickSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string directory = Path.Combine(root!, "src", "Core", "Horror");
        string[] all = Directory.GetFiles(directory, "*.cs");
        var files = new List<string>();
        foreach (string file in all)
        {
            string name = Path.GetFileName(file);
            if (name.StartsWith("FearBrick", StringComparison.Ordinal)
                || name.StartsWith("Brick", StringComparison.Ordinal))
            {
                files.Add(file);
            }
        }

        Assert.NotEmpty(files);
        Assert.Contains(files, file => Path.GetFileName(file) == "FearBrickDirector.cs");
        Assert.Contains(files, file => Path.GetFileName(file) == "FearBrickStateSave.cs");
        Assert.Contains(files, file => Path.GetFileName(file) == "BrickSpawnGenerator.cs");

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
    public void CoreFearBrickSources_UseIsolatedSeedTagAndDeterministicMix()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string seedsPath = Path.Combine(root!, "src", "Core", "Horror", "FearBrickSeeds.cs");
        string text = File.ReadAllText(seedsPath);

        Assert.Contains("\"fear-bricks\"", text, StringComparison.Ordinal);
        Assert.Contains("SeedHelper.Combine", text, StringComparison.Ordinal);
        Assert.Contains("worldSeed", text, StringComparison.Ordinal);
        Assert.Contains("playerId", text, StringComparison.Ordinal);
        Assert.Contains("tick", text, StringComparison.Ordinal);
        Assert.Contains("seedSalt", text, StringComparison.Ordinal);
        Assert.Contains("Mix(", text, StringComparison.Ordinal);
        Assert.DoesNotContain("GetHashCode", text, StringComparison.Ordinal);
        Assert.Contains("DeterministicRandom", File.ReadAllText(
            Path.Combine(root!, "src", "Core", "Horror", "BrickSpawnGenerator.cs")), StringComparison.Ordinal);
    }

    [Fact]
    public void CoreFearBrickSources_UseInvariantJsonOptionsAndInvariantFormatting()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string savePath = Path.Combine(root!, "src", "Core", "Horror", "FearBrickStateSave.cs");
        string saveText = File.ReadAllText(savePath);
        Assert.Contains("JsonNamingPolicy.CamelCase", saveText, StringComparison.Ordinal);
        Assert.Contains("JsonStringEnumConverter", saveText, StringComparison.Ordinal);
        Assert.Contains("CurrentSchemaVersion = 1", saveText, StringComparison.Ordinal);
        Assert.Contains("CultureInfo", File.ReadAllText(
            Path.Combine(root!, "src", "Core", "Horror", "FearBrickLines.cs")), StringComparison.Ordinal);
        Assert.Contains("CultureInfo.InvariantCulture", File.ReadAllText(
            Path.Combine(root!, "src", "Core", "Horror", "BrickSpawnGenerator.cs")), StringComparison.Ordinal);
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
