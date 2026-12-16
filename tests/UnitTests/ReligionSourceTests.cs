using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Religion;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты изоляции религиозного модуля: запрещённые API и отсутствие интеграции.</summary>
public sealed class ReligionSourceTests
{
    [Fact]
    public void ReligionSources_HaveNoForbiddenApisOrGodotTypes()
    {
        string root = ReligionTestKit.FindRepositoryRoot();
        string directory = Path.Combine(root, "src", "Core", "Religion");
        string[] files = Directory.GetFiles(directory, "*.cs", SearchOption.AllDirectories);
        Assert.True(files.Length >= 10, $"Ожидалось минимум 10 файлов модуля, найдено {files.Length}.");
        string[] forbidden =
        {
            "DateTime.Now",
            "DateTime.UtcNow",
            "DateTimeOffset.Now",
            "DateTimeOffset.UtcNow",
            "DateTime",
            "System.Random",
            "new Random(",
            "Guid.NewGuid",
            "Guid",
            "GetHashCode",
            "Environment.TickCount",
            "Console.WriteLine",
            "GD.Print",
            "using Godot",
            "Node",
            "SimulationSnapshot",
            "WorldSimulation",
            "SaveGame",
            "TODO: [TECH]",
        };

        foreach (string file in files)
        {
            string text = File.ReadAllText(file);
            foreach (string token in forbidden)
            {
                Assert.False(
                    text.Contains(token, StringComparison.OrdinalIgnoreCase),
                    $"{Path.GetFileName(file)} содержит запрещённый токен «{token}».");
            }
        }
    }

    [Fact]
    public void ReligionModule_IsNotReferencedOutsideItsFolder()
    {
        string root = ReligionTestKit.FindRepositoryRoot();
        string src = Path.Combine(root, "src");
        var offenders = new List<string>();
        foreach (string file in Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories))
        {
            string normalized = file.Replace('\\', '/');
            if (normalized.Contains("/Core/Religion/", StringComparison.Ordinal))
            {
                continue;
            }

            string text = File.ReadAllText(file);
            if (text.Contains("DarkSpace.Core.Religion", StringComparison.Ordinal)
                || text.Contains("ReligionState", StringComparison.Ordinal)
                || text.Contains("ReligionGenerator", StringComparison.Ordinal))
            {
                offenders.Add(normalized);
            }
        }

        Assert.Empty(offenders);
    }

    [Fact]
    public void ReligionTypes_UseExpectedNamespace()
    {
        Assert.Equal("DarkSpace.Core.Religion", typeof(ReligionDef).Namespace);
        Assert.Equal("DarkSpace.Core.Religion", typeof(DeityDef).Namespace);
        Assert.Equal("DarkSpace.Core.Religion", typeof(RitualDef).Namespace);
        Assert.Equal("DarkSpace.Core.Religion", typeof(ReligionOrg).Namespace);
        Assert.Equal("DarkSpace.Core.Religion", typeof(FaithProfile).Namespace);
        Assert.Equal("DarkSpace.Core.Religion", typeof(ReligionRelations).Namespace);
        Assert.Equal("DarkSpace.Core.Religion", typeof(ReligionState).Namespace);
        Assert.Equal("DarkSpace.Core.Religion", typeof(ReligionSaveState).Namespace);
        Assert.Equal("DarkSpace.Core.Religion", typeof(RitualSystem).Namespace);
        Assert.Equal("DarkSpace.Core.Religion", typeof(ReligionCatalog).Namespace);
    }
}
