using System;
using System.IO;
using Xunit;

namespace DarkSpace.Tests.Unit;

public class TtsGuardTests
{
    [Fact]
    public void CoreTtsSources_DoNotUseForbiddenApis()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root), "Не найден корень репозитория (DarkSpace.sln).");
        string directory = Path.Combine(root!, "src", "Core", "Audio", "Tts");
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
    public void CoreTtsSources_UseOnlyCoreAudioPrimitives()
    {
        string? root = FindRepoRoot();
        Assert.False(string.IsNullOrEmpty(root));
        string directory = Path.Combine(root!, "src", "Core", "Audio", "Tts");
        foreach (string file in Directory.GetFiles(directory, "*.cs"))
        {
            string text = File.ReadAllText(file);
            Assert.DoesNotContain("using Godot", text, StringComparison.Ordinal);
            Assert.DoesNotContain("AudioStreamPlayer", text, StringComparison.Ordinal);
            Assert.DoesNotContain("System.Speech", text, StringComparison.Ordinal);
        }
    }

    private static string? FindRepoRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "DarkSpace.sln")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}