using System;
using System.IO;
using System.Text;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Запрещённые API и границы валютного модуля: чистое детерминированное ядро без системных
/// часов/ГПСЧ/Godot, обязательные контракты и автономная PS1-панель без привязки к хабу.
/// </summary>
public sealed class CurrencyForbiddenApiTests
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
    public void CoreCurrencySources_DoNotUseForbiddenApis()
    {
        string root = FindRepoRoot();
        string directory = Path.Combine(root, "src", "Core", "Economy", "Currencies");
        string[] files = Directory.GetFiles(directory, "*.cs");
        Assert.True(files.Length >= 14, $"Файлов валютного модуля: {files.Length}");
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
            "WorldSimulation",
            "SimulationSnapshot",
            "SnapshotDigest",
            "SaveGame",
        };
        foreach (string file in files)
        {
            string code = StripComments(File.ReadAllText(file));
            foreach (string token in forbidden)
            {
                Assert.DoesNotContain(token, code, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void CoreCurrency_ContainsExpectedContractsAndDeterministicPrimitives()
    {
        string directory = Path.Combine(FindRepoRoot(), "src", "Core", "Economy", "Currencies");
        string[] expectedFiles =
        {
            "CurrencyEnums.cs",
            "CurrencyMath.cs",
            "CurrencyHash.cs",
            "CurrencyResult.cs",
            "CurrencySeeds.cs",
            "CurrencyDefinitions.cs",
            "CurrencyCatalog.cs",
            "CurrencySandboxPolicy.cs",
            "ExchangeRateModel.cs",
            "CurrencyWallet.cs",
            "CurrencyExchangeService.cs",
            "ArchicoinModels.cs",
            "ArchicoinLedger.cs",
            "CurrencyState.cs",
            "CurrencySaveState.cs",
            "CurrencySaveMigrations.cs",
        };
        foreach (string file in expectedFiles)
        {
            Assert.True(File.Exists(Path.Combine(directory, file)), $"Нет файла {file}");
        }

        string seeds = File.ReadAllText(Path.Combine(directory, "CurrencySeeds.cs"));
        Assert.Contains("SeedHelper.Combine", seeds, StringComparison.Ordinal);
        Assert.Contains("Mix(", seeds, StringComparison.Ordinal);
        Assert.Contains("GoldenGamma", seeds, StringComparison.Ordinal);
        Assert.DoesNotContain("GetHashCode", StripComments(seeds), StringComparison.Ordinal);

        string saveState = File.ReadAllText(Path.Combine(directory, "CurrencySaveState.cs"));
        Assert.Contains("CurrentSchemaVersion = 1", saveState, StringComparison.Ordinal);
        Assert.Contains("CultureInfo.InvariantCulture", saveState, StringComparison.Ordinal);
        Assert.Contains("JsonNamingPolicy.CamelCase", saveState, StringComparison.Ordinal);
        Assert.Contains("JsonStringEnumConverter", saveState, StringComparison.Ordinal);
        Assert.Contains("public void Normalize()", saveState, StringComparison.Ordinal);
        Assert.Contains("public List<string> Validate()", saveState, StringComparison.Ordinal);

        string hash = File.ReadAllText(Path.Combine(directory, "CurrencyHash.cs"));
        Assert.Contains("SHA256", hash, StringComparison.Ordinal);
        Assert.Contains("MeetsDifficulty", hash, StringComparison.Ordinal);

        string archicoin = File.ReadAllText(Path.Combine(directory, "ArchicoinLedger.cs"));
        Assert.Contains("MineBlock", archicoin, StringComparison.Ordinal);
        Assert.Contains("VerifyIntegrity", archicoin, StringComparison.Ordinal);
        Assert.Contains("SubmitStake", archicoin, StringComparison.Ordinal);
        Assert.Contains("SubmitUnstake", archicoin, StringComparison.Ordinal);
        Assert.Contains("TryReplay", archicoin, StringComparison.Ordinal);
    }

    [Fact]
    public void UiCurrencyExchangePanel_ExistsAndSupportsKeyboardMouseGamepad()
    {
        string root = FindRepoRoot();
        string panelPath = Path.Combine(root, "src", "UI", "Menus", "CurrencyExchangePanel.cs");
        Assert.True(File.Exists(panelPath), "Нет файла CurrencyExchangePanel.cs");
        string panel = File.ReadAllText(panelPath);
        Assert.Contains("class CurrencyExchangePanel", panel, StringComparison.Ordinal);
        Assert.Contains(": Control", panel, StringComparison.Ordinal);
        Assert.Contains("IUiHandTarget", panel, StringComparison.Ordinal);
        Assert.Contains("override void _Draw()", panel, StringComparison.Ordinal);
        Assert.Contains("DrawString(", panel, StringComparison.Ordinal);
        Assert.Contains("ThemeDB.FallbackFont", panel, StringComparison.Ordinal);
        Assert.Contains("InputEventKey", panel, StringComparison.Ordinal);
        Assert.Contains("InputEventMouseMotion", panel, StringComparison.Ordinal);
        Assert.Contains("InputEventMouseButton", panel, StringComparison.Ordinal);
        Assert.Contains("InputEventJoypadButton", panel, StringComparison.Ordinal);
        Assert.Contains("InputEventJoypadMotion", panel, StringComparison.Ordinal);
        Assert.Contains("\"КОШЕЛЁК\"", panel, StringComparison.Ordinal);
        Assert.Contains("\"КУРСЫ\"", panel, StringComparison.Ordinal);
        Assert.Contains("\"ОБМЕН\"", panel, StringComparison.Ordinal);
        Assert.Contains("\"АРХИКОИН\"", panel, StringComparison.Ordinal);
        Assert.DoesNotContain("res://", panel, StringComparison.Ordinal);
        Assert.DoesNotContain(".tscn", panel, StringComparison.Ordinal);
        Assert.DoesNotContain("PackedScene", panel, StringComparison.Ordinal);
        Assert.DoesNotContain("GetNode", panel, StringComparison.Ordinal);

        // Панель не тянет сцены/ассеты сама, а к хабу её подключает только интеграция
        // StationHubCurrency.cs (обменный терминал). За её пределами панель упоминаться не должна,
        // иначе она снова расползётся по сценам и меню.
        string sourceRoot = Path.Combine(root, "src");
        string[] wiringAllowList = { "StationHubCurrency.cs" };
        foreach (string file in Directory.GetFiles(sourceRoot, "*.cs", SearchOption.AllDirectories))
        {
            if (string.Equals(Path.GetFullPath(file), Path.GetFullPath(panelPath), StringComparison.OrdinalIgnoreCase)
                || wiringAllowList.Contains(Path.GetFileName(file), StringComparer.Ordinal))
            {
                continue;
            }

            Assert.DoesNotContain("CurrencyExchangePanel", File.ReadAllText(file), StringComparison.Ordinal);
        }

        foreach (string file in Directory.GetFiles(sourceRoot, "*.tscn", SearchOption.AllDirectories))
        {
            Assert.DoesNotContain("CurrencyExchangePanel", File.ReadAllText(file), StringComparison.Ordinal);
        }

        // Подключение к хабу: точка «Обменный терминал» в сцене станции и открытие панели интеграцией.
        string integration = File.ReadAllText(
            Path.Combine(sourceRoot, "UI", "Gameplay", "Hub", "StationHubCurrency.cs"));
        Assert.Contains("CurrencyExchangePanel", integration, StringComparison.Ordinal);
        Assert.Contains("OpenCurrencyExchange", integration, StringComparison.Ordinal);
        string controller = File.ReadAllText(
            Path.Combine(sourceRoot, "UI", "Gameplay", "Hub", "StationHubController.cs"));
        Assert.Contains("SetupCurrencyExchange()", controller, StringComparison.Ordinal);
        string world = File.ReadAllText(
            Path.Combine(sourceRoot, "Gameplay", "Station", "StationHubView.World.cs"));
        Assert.Contains("currency_terminal", world, StringComparison.Ordinal);
        Assert.Contains("HubInteractableKind.CurrencyTerminal", world, StringComparison.Ordinal);
    }
}
