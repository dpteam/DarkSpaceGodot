using System;
using System.IO;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Запрещённые API в ядре секретных кодов: никаких системных часов, системного ГПСЧ, Guid,
/// строковых хешей, Godot, консоли, блокирующих вызовов и текущей культуры.
/// </summary>
public sealed class SecretCodeForbiddenApiTests
{
    private static readonly string[] Forbidden =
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

    [Fact]
    public void CoreSecretCodeSources_DoNotUseForbiddenApis()
    {
        string root = FindRepoRoot();
        string directory = Path.Combine(root, "src", "Core", "Cheats", "SecretCodes");
        string[] files = Directory.GetFiles(directory, "*.cs");
        Assert.NotEmpty(files);

        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in Forbidden)
            {
                Assert.DoesNotContain(token, text, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void CoreSecretCodeSources_DoNotMutateWorldOrReferenceSimulation()
    {
        string root = FindRepoRoot();
        string directory = Path.Combine(root, "src", "Core", "Cheats", "SecretCodes");
        string[] files = Directory.GetFiles(directory, "*.cs");
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "WorldSimulation",
            "SimulationSnapshot",
            "IGameCommand",
            "ApplyToWorld",
            "MutateWorld",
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
    public void StateJson_UsesCamelCaseAndInvariantFormatting()
    {
        string root = FindRepoRoot();
        string jsonFile = Path.Combine(root, "src", "Core", "Cheats", "SecretCodes", "SecretCodesJson.cs");
        string stateFile = Path.Combine(root, "src", "Core", "Cheats", "SecretCodes", "SecretCodesState.cs");
        string jsonText = File.ReadAllText(jsonFile);
        Assert.Contains("JsonNamingPolicy.CamelCase", jsonText, StringComparison.Ordinal);
        Assert.Contains("CultureInfo.InvariantCulture", jsonText, StringComparison.Ordinal);
        string stateText = File.ReadAllText(stateFile);
        Assert.Contains("CultureInfo.InvariantCulture", stateText, StringComparison.Ordinal);
    }

    [Fact]
    public void StandaloneOverlay_ExistsAndUsesCoreModule()
    {
        string root = FindRepoRoot();
        string overlay = Path.Combine(root, "src", "UI", "Overlays", "SecretCodeOverlay.cs");
        Assert.True(File.Exists(overlay), "Оверлей секретных кодов не найден.");
        string text = File.ReadAllText(overlay);
        Assert.Contains("using DarkSpace.Core.Cheats.SecretCodes;", text, StringComparison.Ordinal);
        Assert.Contains("public partial class SecretCodeOverlay : Control", text, StringComparison.Ordinal);
        Assert.Contains("640", text, StringComparison.Ordinal);
        Assert.Contains("480", text, StringComparison.Ordinal);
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
