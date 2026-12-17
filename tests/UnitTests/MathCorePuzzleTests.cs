using System;
using System.Collections.Generic;
using DarkSpace.Core.MathCore;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>Тесты головоломок, подсказок, наград и резонансных ключей.</summary>
public sealed class MathCorePuzzleTests
{
    [Fact]
    public void Catalog_ContainsAtLeastTenPuzzles()
    {
        Assert.True(MathPuzzleCatalog.Count >= 10);
        Assert.NotEmpty(MathPuzzleCatalog.All);
    }

    [Fact]
    public void Catalog_HasUniqueIds()
    {
        Assert.True(MathPuzzleCatalog.HasUniqueIds());
    }

    [Fact]
    public void Catalog_DefinitionsAreValid()
    {
        foreach (MathPuzzleDefinition puzzle in MathPuzzleCatalog.All)
        {
            Assert.True(double.IsFinite(puzzle.Answer), puzzle.Id);
            Assert.True(puzzle.Tolerance > 0.0, puzzle.Id);
            Assert.InRange(puzzle.Difficulty, 1, MathPuzzleCatalog.MaxDifficulty);
            Assert.NotEmpty(puzzle.Hints);
            Assert.False(string.IsNullOrWhiteSpace(puzzle.Title));
            Assert.False(string.IsNullOrWhiteSpace(puzzle.Prompt));
            Assert.True(puzzle.Reward.Credits > 0, puzzle.Id);
        }
    }

    [Fact]
    public void GetAndTryGet_Work()
    {
        Assert.Equal("phi-value", MathPuzzleCatalog.Get("PHI-VALUE").Id);
        Assert.False(MathPuzzleCatalog.TryGet("missing", out MathPuzzleDefinition? puzzle));
        Assert.Null(puzzle);
        Assert.Throws<KeyNotFoundException>(() => MathPuzzleCatalog.Get("missing"));
    }

    [Fact]
    public void CheckAnswer_AcceptsValueWithinTolerance()
    {
        MathPuzzleDefinition puzzle = MathPuzzleCatalog.Get("phi-value");
        Assert.True(puzzle.CheckAnswer(puzzle.Answer));
        Assert.True(puzzle.CheckAnswer(puzzle.Answer + (puzzle.Tolerance * 0.5)));
        Assert.True(puzzle.CheckAnswer(puzzle.Answer - (puzzle.Tolerance * 0.5)));
    }

    [Fact]
    public void CheckAnswer_RejectsWrongOrNonFinite()
    {
        MathPuzzleDefinition puzzle = MathPuzzleCatalog.Get("phi-value");
        Assert.False(puzzle.CheckAnswer(puzzle.Answer + 1.0));
        Assert.False(puzzle.CheckAnswer(double.NaN));
        Assert.False(puzzle.CheckAnswer(double.PositiveInfinity));
    }

    [Fact]
    public void Generate_ReturnsRequestedCount()
    {
        IReadOnlyList<MathPuzzleDefinition> deck = MathPuzzleCatalog.Generate(12345UL, 5);
        Assert.Equal(5, deck.Count);
    }

    [Fact]
    public void Generate_IsDeterministic()
    {
        IReadOnlyList<MathPuzzleDefinition> first = MathPuzzleCatalog.Generate(777UL, 9UL, 6);
        IReadOnlyList<MathPuzzleDefinition> second = MathPuzzleCatalog.Generate(777UL, 9UL, 6);
        Assert.Equal(Ids(first), Ids(second));
    }

    [Fact]
    public void Generate_DifferentSeedsGiveDifferentDecks()
    {
        IReadOnlyList<MathPuzzleDefinition> first = MathPuzzleCatalog.Generate(1UL, 0UL, 7);
        IReadOnlyList<MathPuzzleDefinition> second = MathPuzzleCatalog.Generate(2UL, 0UL, 7);
        Assert.NotEqual(Ids(first), Ids(second));
    }

    [Fact]
    public void Generate_HasNoDuplicates()
    {
        IReadOnlyList<MathPuzzleDefinition> deck = MathPuzzleCatalog.Generate(42UL, MathPuzzleCatalog.Count);
        var seen = new List<string>();
        foreach (MathPuzzleDefinition puzzle in deck)
        {
            Assert.DoesNotContain(puzzle.Id, seen);
            seen.Add(puzzle.Id);
        }
    }

    [Fact]
    public void Generate_FiltersByDifficulty()
    {
        IReadOnlyList<MathPuzzleDefinition> deck = MathPuzzleCatalog.Generate(5UL, 6, 2);
        Assert.Equal(6, deck.Count);
        Assert.All(deck, puzzle => Assert.InRange(puzzle.Difficulty, 1, 2));
    }

    [Fact]
    public void Generate_InvalidArgumentsThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => MathPuzzleCatalog.Generate(1UL, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MathPuzzleCatalog.Generate(1UL, 1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => MathPuzzleCatalog.Generate(1UL, 1, 6));
        Assert.Throws<ArgumentException>(() => MathPuzzleCatalog.Generate(1UL, MathPuzzleCatalog.Count + 1));
    }

    [Fact]
    public void ResonanceKeys_AreUniqueAndLinkedToConstants()
    {
        Assert.True(MathResonanceCatalog.HasUniqueIds());
        foreach (ArchitectKeyDefinition key in MathResonanceCatalog.All)
        {
            Assert.True(MathConstantCatalog.TryGet(key.ConstantId, out _), key.Id);
            Assert.False(string.IsNullOrWhiteSpace(key.KeyCode));
            Assert.False(string.IsNullOrWhiteSpace(key.Hint));
        }
    }

    [Fact]
    public void ResonanceKeys_HavePositiveFrequency()
    {
        Assert.NotEmpty(MathResonanceCatalog.All);
        foreach (ArchitectKeyDefinition key in MathResonanceCatalog.All)
        {
            Assert.True(double.IsFinite(key.FrequencyHz));
            Assert.True(key.FrequencyHz > 0.0);
        }
    }

    [Fact]
    public void ResonanceKeys_FindByConstant()
    {
        IReadOnlyList<ArchitectKeyDefinition> phiKeys = MathResonanceCatalog.FindByConstant("phi");
        Assert.Contains(phiKeys, key => key.Id == "key-phi");
        Assert.Empty(MathResonanceCatalog.FindByConstant("catalan"));
    }

    private static string Ids(IReadOnlyList<MathPuzzleDefinition> deck)
    {
        var ids = new List<string>(deck.Count);
        foreach (MathPuzzleDefinition puzzle in deck)
        {
            ids.Add(puzzle.Id);
        }

        return string.Join(",", ids);
    }
}