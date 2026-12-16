using System;
using System.Globalization;
using System.IO;
using DarkSpace.Core.Shipyard;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Unit-тесты детерминизма и отсутствия запрещённых API в ядре редактора кораблей.</summary>
public sealed class ShipyardDeterminismTests
{
    [Fact]
    public void Determinism_SameOperationsAndStats_ProduceIdenticalResults()
    {
        ShipBuild first = RunScenario();
        ShipBuild second = RunScenario();

        Assert.Equal(ShipyardSystem.ToJson(first), ShipyardSystem.ToJson(second));
        Assert.Equal(first.UtilityModuleIds, second.UtilityModuleIds);
        Assert.Equal(first.Paint, second.Paint);
        Assert.Equal(
            ShipyardSystem.ComputeStats(first),
            ShipyardSystem.ComputeStats(second));
        Assert.Equal(
            ShipyardSystem.Validate(first).Warnings,
            ShipyardSystem.Validate(second).Warnings);

        ShipyardEvaluation firstEvaluation = ShipyardSystem.Evaluate(first);
        ShipyardEvaluation secondEvaluation = ShipyardSystem.Evaluate(second);
        Assert.NotNull(firstEvaluation.Stats);
        Assert.NotNull(secondEvaluation.Stats);
        Assert.Equal(firstEvaluation.Stats!, secondEvaluation.Stats!);

        // Сохранение/загрузка сохраняет детерминизм.
        string json = ShipyardSystem.ToJson(first);
        ShipBuild restored = ShipyardSystem.ReadJson(json);
        Assert.Equal(json, ShipyardSystem.ToJson(restored));
        Assert.Equal(firstEvaluation.Stats!, ShipyardSystem.ComputeStats(restored));
    }

    [Fact]
    public void Messages_UseInvariantCulture_RegardlessOfCurrentCulture()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            ShipBuild ruBuild = ShipyardSystem.CreateDefault();
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            ShipyardOperationResult ruResult = ShipyardSystem.SetEngine(ruBuild, ShipyardCatalog.HeavyEngineId);

            ShipBuild enBuild = ShipyardSystem.CreateDefault();
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            ShipyardOperationResult enResult = ShipyardSystem.SetEngine(enBuild, ShipyardCatalog.HeavyEngineId);

            Assert.Equal(ruResult, enResult);
            Assert.Contains("несовместим", ruResult.Message);
            Assert.False(ruResult.Accepted);
            Assert.Equal(ShipyardSystem.ToJson(ruBuild), ShipyardSystem.ToJson(enBuild));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void ShipyardSources_DoNotUseForbiddenApis()
    {
        string root = FindRepositoryRoot();
        string directory = Path.Combine(root, "src", "Core", "Shipyard");
        string[] files = Directory.GetFiles(directory, "*.cs");
        Assert.NotEmpty(files);

        string[] forbidden =
        {
            "System.Random",
            "DateTime",
            "Guid",
            "NewGuid",
            "Random.Shared",
            "new Random",
            "Environment.TickCount",
            "GetHashCode",
            "Godot",
            "Console.WriteLine",
        };

        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            for (int i = 0; i < forbidden.Length; i++)
            {
                Assert.DoesNotContain(forbidden[i], text, StringComparison.Ordinal);
            }

            Assert.True(text.EndsWith("\n", StringComparison.Ordinal), $"Файл без завершающего перевода строки: {file}");
        }
    }

    private static ShipBuild RunScenario()
    {
        ShipBuild build = ShipyardSystem.CreateDefault();
        Assert.True(ShipyardSystem.SetEngine(build, ShipyardCatalog.LightEngineId).Accepted);
        Assert.True(ShipyardSystem.SetHull(build, ShipyardCatalog.ScoutHullId).Accepted);
        Assert.True(ShipyardSystem.InstallUtility(build, ShipyardCatalog.CargoPodId).Accepted);
        Assert.True(ShipyardSystem.InstallUtility(build, ShipyardCatalog.ScannerId).Accepted);
        Assert.True(ShipyardSystem.SetPaint(
            build,
            ShipyardCatalog.RustPaletteId,
            0,
            1,
            3,
            ShipyardCatalog.SyndicateEmblemId).Accepted);
        Assert.True(ShipyardSystem.SetCondition(build, 42.5).Accepted);
        Assert.True(ShipyardSystem.Rename(build, "Курьер-7").Accepted);
        return build;
    }

    private static string FindRepositoryRoot()
    {
        string? directory = AppContext.BaseDirectory;
        for (int depth = 0; depth < 12 && !string.IsNullOrEmpty(directory); depth++)
        {
            if (Directory.Exists(Path.Combine(directory, "src", "Core", "Shipyard")))
            {
                return directory;
            }

            directory = Directory.GetParent(directory)?.FullName;
        }

        throw new InvalidOperationException("Не найден корень репозитория с src/Core/Shipyard.");
    }
}
