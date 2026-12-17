using System;
using System.Collections.Generic;
using DarkSpace.Core.Commands;
using DarkSpace.Core.Sandbox;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты каталога: уникальность, категории, права, опасность и автодополнение.</summary>
public sealed class CommandCatalogTests
{
    [Fact]
    public void Catalog_KeysAndAliasesAreUnique()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (CommandDefinition definition in CommandCatalog.All)
        {
            foreach (string name in definition.AllNames)
            {
                Assert.True(seen.Add(name), $"Повторяется имя команды: {name}");
            }
        }
    }

    [Fact]
    public void Catalog_AllDefinitionsDocumented()
    {
        foreach (CommandDefinition definition in CommandCatalog.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(definition.Key));
            Assert.False(string.IsNullOrWhiteSpace(definition.Description));
            Assert.False(string.IsNullOrWhiteSpace(definition.Example));
            Assert.StartsWith("/" + definition.Key, definition.Usage);
            AssertStartWithSlash(definition);
        }
    }

    [Fact]
    public void Catalog_ContainsRequestedCommands()
    {
        string[] keys =
        {
            "addCargo", "listSpecies", "listEmpires", "solarRollover", "picking", "debugUI",
            "debug", "trade", "rares", "flyto", "ourSystem", "money", "day", "siderealDay",
            "year", "zones", "setRelationship", "setArchetype", "setEmpireTrait", "startEvent",
            "rename", "planet", "addAllies", "clearPlanet", "runCinematic", "forceAdventure",
            "dump", "wildlife", "reach", "initStarRecords", "initPlanetRecords", "allEmpires",
            "speedUI", "vtune", "dumpEventTimes", "listComm", "forceAutoSave", "enableGetOut",
            "lateGame", "testTravel", "alex", "demo",
        };

        foreach (string key in keys)
        {
            Assert.NotNull(CommandCatalog.Find(key));
        }
    }

    [Fact]
    public void Catalog_CoversAllCategories()
    {
        var categories = new HashSet<CommandCategory>();
        foreach (CommandDefinition definition in CommandCatalog.All)
        {
            categories.Add(definition.Category);
        }

        Assert.Equal(6, categories.Count);
        Assert.Contains(CommandCategory.Spawn, categories);
        Assert.Contains(CommandCategory.Travel, categories);
        Assert.Contains(CommandCategory.Debug, categories);
        Assert.Contains(CommandCategory.World, categories);
        Assert.Contains(CommandCategory.Economy, categories);
        Assert.Contains(CommandCategory.Meta, categories);
    }

    [Fact]
    public void Catalog_CoversAllRoles()
    {
        var roles = new HashSet<PlayerRole>();
        foreach (CommandDefinition definition in CommandCatalog.All)
        {
            roles.Add(definition.MinimumRole);
        }

        Assert.Contains(PlayerRole.Player, roles);
        Assert.Contains(PlayerRole.Host, roles);
        Assert.Contains(PlayerRole.Admin, roles);
        Assert.Contains(PlayerRole.Developer, roles);
    }

    [Fact]
    public void Catalog_WorldChangingCommandsAreSandboxOnly()
    {
        foreach (CommandDefinition definition in CommandCatalog.All)
        {
            if (!definition.Safety.HasFlag(CommandSafety.ChangesWorld))
            {
                continue;
            }

            Assert.True(definition.RequiresSandbox, definition.Key);
            Assert.True(definition.Safety.HasFlag(CommandSafety.SandboxOnly), definition.Key);
            Assert.True(definition.Safety.HasFlag(CommandSafety.NoAchievements), definition.Key);
        }
    }

    [Fact]
    public void Catalog_DebugCommandsAreMarked()
    {
        foreach (CommandDefinition definition in CommandCatalog.All)
        {
            if (definition.Category == CommandCategory.Debug)
            {
                Assert.True(definition.Safety.HasFlag(CommandSafety.Debug), definition.Key);
            }
        }
    }

    [Fact]
    public void Catalog_QueriesAreReadOnly()
    {
        string[] keys = { "listSpecies", "listEmpires", "rares", "zones", "allEmpires", "listComm", "trade" };
        foreach (string key in keys)
        {
            CommandDefinition definition = CommandCatalog.Find(key)!;
            Assert.False(definition.RequiresSandbox);
            Assert.False(definition.RequiresConfirmation);
            Assert.Equal(PlayerRole.Player, definition.MinimumRole);
            Assert.Equal(CommandDanger.None, definition.Danger);
        }
    }

    [Fact]
    public void Catalog_AdminWorldCommandsRequireConfirmation()
    {
        string[] keys =
        {
            "setRelationship", "setArchetype", "setEmpireTrait", "startEvent", "rename",
            "addAllies", "clearPlanet",
        };
        foreach (string key in keys)
        {
            CommandDefinition definition = CommandCatalog.Find(key)!;
            Assert.Equal(PlayerRole.Admin, definition.MinimumRole);
            Assert.True(definition.RequiresSandbox);
            Assert.True(definition.RequiresConfirmation);
        }
    }

    [Fact]
    public void Catalog_DeveloperCommandsAreRestricted()
    {
        string[] keys =
        {
            "planet", "debugUI", "debug", "picking", "forceAdventure", "forceAutoSave",
            "lateGame", "testTravel", "alex", "demo",
        };
        foreach (string key in keys)
        {
            Assert.Equal(PlayerRole.Developer, CommandCatalog.Find(key)!.MinimumRole);
        }
    }

    [Fact]
    public void Catalog_FindIsCaseInsensitiveAndSupportsAliases()
    {
        Assert.Equal("money", CommandCatalog.Find("MONEY")!.Key);
        Assert.Equal("money", CommandCatalog.Find("кредиты")!.Key);
        Assert.Equal("flyto", CommandCatalog.Find("/flyto")!.Key);
        Assert.Null(CommandCatalog.Find("does-not-exist"));
        Assert.Null(CommandCatalog.Find(null));
    }

    [Fact]
    public void Catalog_CompleteFindsEnglishAndRussianAliases()
    {
        IReadOnlyList<CommandSuggestion> english = CommandCatalog.Complete("fly");
        IReadOnlyList<CommandSuggestion> russian = CommandCatalog.Complete("день");
        Assert.NotEmpty(english);
        Assert.Equal("flyto", english[0].Key);
        Assert.Contains(russian, suggestion => suggestion.Key == "day");
        Assert.Contains(russian, suggestion => suggestion.Key == "money");
    }

    [Fact]
    public void Catalog_CompleteArgumentsUsesChoices()
    {
        CommandDefinition flyto = CommandCatalog.Find("flyto")!;
        CommandDefinition addCargo = CommandCatalog.Find("addCargo")!;
        IReadOnlyList<string> targets = CommandCatalog.CompleteArguments(flyto, 0, "s");
        IReadOnlyList<string> cargoKinds = CommandCatalog.CompleteArguments(addCargo, 0, "an");
        Assert.Contains("sol", targets);
        Assert.Contains("star", targets);
        Assert.Contains("animal", cargoKinds);
    }

    [Fact]
    public void Catalog_FormatHelpFiltersCategory()
    {
        string travel = CommandCatalog.FormatHelp(CommandCategory.Travel);
        Assert.Contains("flyto", travel);
        Assert.Contains("ourSystem", travel);
        Assert.DoesNotContain("money", travel);
    }

    [Fact]
    public void Catalog_SandboxOperationsAreMapped()
    {
        Assert.Equal(SandboxOperationKind.GrantItem, CommandCatalog.Find("addCargo")!.SandboxOperation);
        Assert.Equal(SandboxOperationKind.Teleport, CommandCatalog.Find("flyto")!.SandboxOperation);
        Assert.Equal(SandboxOperationKind.GrantCredits, CommandCatalog.Find("money")!.SandboxOperation);
        Assert.Equal(SandboxOperationKind.Teleport, CommandCatalog.Find("testTravel")!.SandboxOperation);
    }

    private static void AssertStartWithSlash(CommandDefinition definition)
        => Assert.StartsWith("/", definition.Example);
}