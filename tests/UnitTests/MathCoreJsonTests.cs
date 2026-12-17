using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using DarkSpace.Core.MathCore;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты JSON-схемы состояния математического ядра, клампов и повреждённых данных.</summary>
public sealed class MathCoreJsonTests
{
    [Fact]
    public void Default_RoundTrips()
    {
        MathCoreState state = MathCoreState.CreateDefault();
        string json = MathCoreState.ToJson(state);
        MathCoreState restored = MathCoreState.FromJson(json);
        Assert.Equal(MathCoreState.CurrentSchemaVersion, restored.SchemaVersion);
        Assert.Equal(MathConstantCatalog.CatalogVersion, restored.CatalogVersion);
        Assert.Empty(restored.SelectedConstants!);
        Assert.Empty(restored.DiscoveredPuzzles!);
        Assert.Empty(restored.ResonanceKeys!);
    }

    [Fact]
    public void RoundTrip_PreservesLists()
    {
        var state = new MathCoreState
        {
            SelectedConstants = new List<string> { "phi", "pi", "apery" },
            DiscoveredPuzzles = new List<string> { "phi-value", "golden-angle" },
            ResonanceKeys = new List<string> { "key-phi" },
        };

        MathCoreState restored = MathCoreState.FromJson(MathCoreState.ToJson(state));
        Assert.Equal(state.SelectedConstants, restored.SelectedConstants);
        Assert.Equal(state.DiscoveredPuzzles, restored.DiscoveredPuzzles);
        Assert.Equal(state.ResonanceKeys, restored.ResonanceKeys);
    }

    [Fact]
    public void UnknownConstant_IsRejected()
    {
        string json = MathCoreState.ToJson(MathCoreState.CreateDefault())
            .Replace("\"selectedConstants\":[]", "\"selectedConstants\":[\"unknown\"]", StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => MathCoreState.FromJson(json));
    }

    [Fact]
    public void DuplicateConstant_IsRejected()
    {
        string json = MathCoreState.ToJson(MathCoreState.CreateDefault())
            .Replace("\"selectedConstants\":[]", "\"selectedConstants\":[\"phi\",\"PHI\"]", StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => MathCoreState.FromJson(json));
    }

    [Fact]
    public void Clamped_RemovesUnknownAndDuplicates()
    {
        var state = new MathCoreState
        {
            SelectedConstants = new List<string> { "phi", "PHI", "unknown", "pi" },
            DiscoveredPuzzles = new List<string> { "phi-value", "phi-value" },
            ResonanceKeys = new List<string> { "key-phi", "missing" },
        };

        MathCoreState clamped = state.Clamped();
        Assert.Equal(new[] { "phi", "pi" }, clamped.SelectedConstants);
        Assert.Equal(new[] { "phi-value" }, clamped.DiscoveredPuzzles);
        Assert.Equal(new[] { "key-phi" }, clamped.ResonanceKeys);
        Assert.Equal(MathConstantCatalog.CatalogVersion, clamped.CatalogVersion);
    }

    [Fact]
    public void Clamped_NullListsBecomeEmpty()
    {
        var state = new MathCoreState
        {
            SelectedConstants = null,
            DiscoveredPuzzles = null,
            ResonanceKeys = null,
        };

        MathCoreState clamped = state.Clamped();
        Assert.NotNull(clamped.SelectedConstants);
        Assert.NotNull(clamped.DiscoveredPuzzles);
        Assert.NotNull(clamped.ResonanceKeys);
        Assert.Empty(clamped.SelectedConstants!);
        Assert.Empty(clamped.DiscoveredPuzzles!);
        Assert.Empty(clamped.ResonanceKeys!);
    }

    [Fact]
    public void WrongSchemaVersion_IsRejected()
    {
        string json = MathCoreState.ToJson(MathCoreState.CreateDefault())
            .Replace("\"schemaVersion\":1", "\"schemaVersion\":2", StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => MathCoreState.FromJson(json));
    }

    [Fact]
    public void WrongCatalogVersion_IsRejected()
    {
        string json = MathCoreState.ToJson(MathCoreState.CreateDefault())
            .Replace("\"catalogVersion\":1", "\"catalogVersion\":99", StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => MathCoreState.FromJson(json));
    }

    [Fact]
    public void BrokenJson_IsRejected()
    {
        Assert.Throws<InvalidDataException>(() => MathCoreState.FromJson("{ broken"));
        Assert.Throws<InvalidDataException>(() => MathCoreState.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => MathCoreState.FromJson("null"));
    }

    [Fact]
    public void TryFromJson_HandlesInvalidInput()
    {
        Assert.False(MathCoreState.TryFromJson(null, out MathCoreState? state));
        Assert.Null(state);
        Assert.False(MathCoreState.TryFromJson("   ", out _));
        Assert.False(MathCoreState.TryFromJson("{ broken", out _));
        Assert.True(MathCoreState.TryFromJson(MathCoreState.ToJson(MathCoreState.CreateDefault()), out _));
    }

    [Fact]
    public void Json_IsCultureInvariant()
    {
        CultureInfo original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("ru-RU");
            var state = new MathCoreState
            {
                SelectedConstants = new List<string> { "phi", "gelfond" },
            };

            string json = MathCoreState.ToJson(state);
            MathCoreState restored = MathCoreState.FromJson(json);
            Assert.Equal(state.SelectedConstants, restored.SelectedConstants);
            Assert.Contains("\"selectedConstants\"", json, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }
}