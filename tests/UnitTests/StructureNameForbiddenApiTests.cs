using System;
using System.IO;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Запрещённые API и culture-зависимые вызовы в ядре процедурных названий.</summary>
public sealed class StructureNameForbiddenApiTests
{
    private static string RepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(dir))
        {
            if (File.Exists(Path.Combine(dir, "DarkSpace.sln")))
            {
                return dir;
            }

            dir = Directory.GetParent(dir)?.FullName;
        }

        throw new InvalidOperationException("Не найден корень репозитория (DarkSpace.sln).");
    }

    [Fact]
    public void CoreNamingSources_DoNotUseForbiddenApisOrGodot()
    {
        string dir = Path.Combine(RepoRoot(), "src", "Core", "Naming");
        string[] files = Directory.GetFiles(dir, "*.cs");
        Assert.NotEmpty(files);
        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "System.Random",
            "new Random(",
            "Random.Shared",
            "Guid",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
            "GD.Print",
            "Thread.Sleep",
            "Stopwatch",
            "Environment.TickCount",
            "CurrentCulture",
            "CurrentUICulture",
            "ToLower(",
            "ToUpper(",
            "string.Compare(",
            "StringComparer.CurrentCulture",
            "DarkSpace.Core.Simulation",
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
    public void CoreNamingSources_DoNotContainAbsoluteUserPathsOrLinks()
    {
        string dir = Path.Combine(RepoRoot(), "src", "Core", "Naming");
        string[] forbidden = { "C:\\Users\\", "E:\\_DPT", "http://", "https://" };
        string[] files = Directory.GetFiles(dir, "*.cs");
        Assert.NotEmpty(files);
        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.OrdinalIgnoreCase);
            }
        }
    }
}
