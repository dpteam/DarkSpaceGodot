using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Commands;
using DarkSpace.Core.Sandbox;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты состояния каталога: счётчики, JSON schema 1, нормализация и детерминизм.</summary>
public sealed class CommandCatalogStateTests
{
    [Fact]
    public void NewState_HasSafeDefaults()
    {
        var state = new CommandCatalogState();
        Assert.Equal(1, state.SchemaVersion);
        Assert.Empty(state.DisabledKeys);
        Assert.Empty(state.PinnedKeys);
        Assert.Empty(state.RecentKeys);
        Assert.Equal(0L, state.TotalEvaluations);
        Assert.True(state.IsEnabled("money"));
        Assert.False(state.IsPinned("money"));
    }

    [Fact]
    public void DisableAndEnable_WorkByAlias()
    {
        var state = new CommandCatalogState();
        Assert.True(state.Disable("кредиты"));
        Assert.False(state.IsEnabled("money"));
        Assert.True(state.Enable("MONEY"));
        Assert.True(state.IsEnabled("money"));
    }

    [Fact]
    public void PinAndUnpin_Work()
    {
        var state = new CommandCatalogState();
        Assert.True(state.Pin("flyto"));
        Assert.True(state.Pin("money"));
        Assert.True(state.IsPinned("лететь"));
        Assert.Equal(new[] { "flyto", "money" }, state.PinnedKeys);
        Assert.True(state.Unpin("flyto"));
        Assert.False(state.IsPinned("flyto"));
        Assert.True(state.IsPinned("money"));
    }

    [Fact]
    public void RecentKeys_AreDeduplicatedAndLimited()
    {
        var state = new CommandCatalogState
        {
            RecentKeys = new List<string>
            {
                "money", "MONEY", "nope", "flyto", string.Empty, "money",
                "day", "year", "zones", "trade", "rares", "debug", "dump", "reach",
                "vtune", "demo", "alex", "wildlife",
            },
        };
        state.Normalize();
        Assert.True(state.RecentKeys.Count <= CommandLimits.MaxRecentCommands);
        Assert.Equal("money", state.RecentKeys[0]);
        Assert.Equal("flyto", state.RecentKeys[1]);
        Assert.DoesNotContain("nope", state.RecentKeys);
    }

    [Fact]
    public void Normalize_DropsUnknownAndSortsLists()
    {
        var state = new CommandCatalogState
        {
            DisabledKeys = new List<string> { "MONEY", "nope", "flyto", "flyto" },
            PinnedKeys = new List<string> { "debugui", "nope" },
            LastCommandKey = "MONEY",
        };
        state.Normalize();
        Assert.Equal(new[] { "flyto", "money" }, state.DisabledKeys);
        Assert.Equal(new[] { "debugUI" }, state.PinnedKeys);
        Assert.Equal("money", state.LastCommandKey);
    }

    [Fact]
    public void Json_RoundTripsSchemaOne()
    {
        var state = new CommandCatalogState
        {
            WorldSeed = 123456UL,
            DisabledKeys = new List<string> { "planet" },
            PinnedKeys = new List<string> { "flyto" },
            RecentKeys = new List<string> { "money", "flyto" },
            LastCommandKey = "money",
            TotalEvaluations = 5L,
            AllowedCount = 3L,
            DeniedCount = 1L,
            ConfirmationCount = 1L,
        };

        string json = CommandCatalogState.ToJson(state);
        CommandCatalogState restored = CommandCatalogState.FromJson(json);
        Assert.Equal(1, restored.SchemaVersion);
        Assert.Equal(123456UL, restored.WorldSeed);
        Assert.Contains("planet", restored.DisabledKeys);
        Assert.Contains("flyto", restored.PinnedKeys);
        Assert.Equal("money", restored.LastCommandKey);
        Assert.Equal(5L, restored.TotalEvaluations);
        Assert.Equal(3L, restored.AllowedCount);
    }

    [Fact]
    public void Json_RejectsWrongSchema()
    {
        Assert.Throws<InvalidDataException>(
            () => CommandCatalogState.FromJson("{\"schemaVersion\":2}"));
        Assert.False(CommandCatalogState.TryFromJson("{\"schemaVersion\":2}", out _));
    }

    [Fact]
    public void TryFromJson_RejectsCorruptInput()
    {
        Assert.False(CommandCatalogState.TryFromJson("{ not json", out CommandCatalogState? state));
        Assert.Null(state);
        Assert.False(CommandCatalogState.TryFromJson(null, out _));
        Assert.False(CommandCatalogState.TryFromJson("   ", out _));
    }

    [Fact]
    public void Json_ClampsNegativeCounters()
    {
        const string json =
            "{\"schemaVersion\":1,\"totalEvaluations\":-5,\"allowedCount\":-1," +
            "\"deniedCount\":-2,\"confirmationCount\":-3}";
        CommandCatalogState state = CommandCatalogState.FromJson(json);
        Assert.Equal(0L, state.TotalEvaluations);
        Assert.Equal(0L, state.AllowedCount);
        Assert.Equal(0L, state.DeniedCount);
        Assert.Equal(0L, state.ConfirmationCount);
    }

    [Fact]
    public void Json_IsDeterministic()
    {
        var state = new CommandCatalogState
        {
            WorldSeed = 7UL,
            DisabledKeys = new List<string> { "money", "flyto" },
            PinnedKeys = new List<string> { "debugUI" },
            TotalEvaluations = 2L,
            AllowedCount = 2L,
        };
        string first = CommandCatalogState.ToJson(state);
        string second = CommandCatalogState.ToJson(state);
        Assert.Equal(first, second);
    }

    [Fact]
    public void Validate_ReportsIssues()
    {
        var state = new CommandCatalogState
        {
            SchemaVersion = 99,
            DisabledKeys = new List<string> { "nope" },
            TotalEvaluations = -1L,
            AllowedCount = -1L,
        };
        IReadOnlyList<string> issues = state.Validate();
        Assert.NotEmpty(issues);
    }

    }