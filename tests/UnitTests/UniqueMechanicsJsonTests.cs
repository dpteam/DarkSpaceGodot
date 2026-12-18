using System;
using System.Collections.Generic;
using System.IO;
using DarkSpace.Core.Unique;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// JSON schema 1 результатов необычных механик: camelCase, строковые перечисления, клампы,
/// отбрасывание неизвестных рисков/наград/тегов и отказ от повреждённого ввода.
/// </summary>
public sealed class UniqueMechanicsJsonTests
{
    [Fact]
    public void ToJson_UsesSchemaOneCamelCaseAndStringEnums()
    {
        UniqueMechanicResult result = Sample();
        string json = result.ToJson();

        Assert.Contains("\"schemaVersion\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"kind\": \"echoLocation\"", json, StringComparison.Ordinal);
        Assert.Contains("\"outcome\": \"success\"", json, StringComparison.Ordinal);
        Assert.Contains("\"score\": 640", json, StringComparison.Ordinal);
        Assert.DoesNotContain("SchemaVersion", json, StringComparison.Ordinal);
        Assert.DoesNotContain("InProgress", json, StringComparison.Ordinal);
    }

    [Fact]
    public void FromJson_RoundTripsNormalizedResult()
    {
        UniqueMechanicResult result = Sample();
        UniqueMechanicResult parsed = UniqueMechanicResult.FromJson(result.ToJson());

        Assert.Equal(UniqueMechanicResult.CurrentSchemaVersion, parsed.SchemaVersion);
        Assert.Equal(result.Kind, parsed.Kind);
        Assert.Equal(result.Seed, parsed.Seed);
        Assert.Equal(result.Difficulty, parsed.Difficulty);
        Assert.Equal(result.Variant, parsed.Variant);
        Assert.Equal(result.Outcome, parsed.Outcome);
        Assert.Equal(result.Score, parsed.Score);
        Assert.Equal(result.Steps, parsed.Steps);
        Assert.Equal(result.Summary, parsed.Summary);
        Assert.Equal(result.ToJson(), parsed.ToJson());
        Assert.NotEmpty(parsed.Rewards);
        Assert.NotEmpty(parsed.Tags);
    }

    [Fact]
    public void FromJson_RejectsNullEmptyMalformedAndWrongSchema()
    {
        Assert.Throws<ArgumentNullException>(() => UniqueMechanicResult.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => UniqueMechanicResult.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => UniqueMechanicResult.FromJson("   "));
        Assert.Throws<InvalidDataException>(() => UniqueMechanicResult.FromJson("{ this is not json"));
        Assert.Throws<InvalidDataException>(() => UniqueMechanicResult.FromJson("null"));

        string json = Sample().ToJson();
        string wrongVersion = json.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2", StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => UniqueMechanicResult.FromJson(wrongVersion));
    }

    [Fact]
    public void FromJson_RejectsInProgressAndUnknownEnums()
    {
        string json = Sample().ToJson();
        string inProgress = json.Replace("\"outcome\": \"success\"", "\"outcome\": \"inProgress\"", StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => UniqueMechanicResult.FromJson(inProgress));

        string unknownKind = json.Replace("\"kind\": \"echoLocation\"", "\"kind\": \"ufo\"", StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => UniqueMechanicResult.FromJson(unknownKind));

        string unknownOutcome = json.Replace("\"outcome\": \"success\"", "\"outcome\": \"exploded\"", StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => UniqueMechanicResult.FromJson(unknownOutcome));
    }

    [Fact]
    public void TryFromJson_ReturnsFalseInsteadOfThrowing()
    {
        Assert.False(UniqueMechanicResult.TryFromJson(null, out UniqueMechanicResult? none));
        Assert.Null(none);
        Assert.False(UniqueMechanicResult.TryFromJson(string.Empty, out _));
        Assert.False(UniqueMechanicResult.TryFromJson("{", out _));
        Assert.False(UniqueMechanicResult.TryFromJson("{}", out _));
        Assert.True(UniqueMechanicResult.TryFromJson(Sample().ToJson(), out UniqueMechanicResult? parsed));
        Assert.NotNull(parsed);
    }

    [Fact]
    public void Normalize_ClampsNumbersAndReplacesUnknowns()
    {
        var result = new UniqueMechanicResult
        {
            SchemaVersion = 99,
            Kind = (UniqueMechanicKind)77,
            Difficulty = 0,
            Variant = 5000,
            Outcome = (UniqueMechanicOutcome)42,
            Score = 99_999,
            Steps = -10,
            Summary = new string('x', 400),
        };

        result.Normalize();

        Assert.Equal(UniqueMechanicResult.CurrentSchemaVersion, result.SchemaVersion);
        Assert.Equal(UniqueMechanicKind.GravitySlingshot, result.Kind);
        Assert.Equal(1, result.Difficulty);
        Assert.Equal(999, result.Variant);
        Assert.Equal(UniqueMechanicOutcome.Fail, result.Outcome);
        Assert.Equal(UniqueMechanicResult.MaxScore, result.Score);
        Assert.Equal(0, result.Steps);
        Assert.Equal(UniqueMechanicResult.MaxTextLength, result.Summary.Length);
        Assert.Empty(result.Risks);
        Assert.Empty(result.Tags);
    }

    [Fact]
    public void Normalize_DropsUnknownAndDuplicateTagsRisksRewards()
    {
        var result = new UniqueMechanicResult
        {
            SchemaVersion = 1,
            Kind = UniqueMechanicKind.TradeIntuition,
            Outcome = UniqueMechanicOutcome.Partial,
            Tags = new List<string>
            {
                "correct-call",
                "correct-call",
                "BAD TAG",
                "UPPER",
                "ok-tag",
                "x",
                "y",
                "z",
                "t1",
                "t2",
                "t3",
            },
            Risks = new List<string>
            {
                UniqueRiskCatalog.BadForecast,
                UniqueRiskCatalog.BadForecast,
                "not-a-risk",
                "hull-loss",
            },
            Rewards = new List<UniqueRewardHook>
            {
                new() { Kind = UniqueRewardKinds.Credits, Id = "profit", Amount = 12 },
                new() { Kind = UniqueRewardKinds.Credits, Id = "profit", Amount = 99 },
                new() { Kind = "bogus", Id = "bad", Amount = 1 },
                new() { Kind = UniqueRewardKinds.Fuel, Id = "Bad Id", Amount = -5 },
                new() { Kind = UniqueRewardKinds.Fuel, Id = "fuel-saved", Amount = -5 },
            },
        };

        result.Normalize();

        Assert.Equal(
            new[] { "correct-call", "ok-tag", "x", "y", "z", "t1", "t2", "t3" },
            result.Tags.ToArray());
        Assert.Equal(new[] { UniqueRiskCatalog.BadForecast, UniqueRiskCatalog.HullLoss }, result.Risks.ToArray());
        Assert.Equal(2, result.Rewards.Count);
        Assert.Equal(12, result.Rewards[0].Amount);
        Assert.Equal(0, result.Rewards[1].Amount);
        Assert.Equal("fuel-saved", result.Rewards[1].Id);
    }

    [Fact]
    public void Clamped_DoesNotMutateOriginal()
    {
        var original = new UniqueMechanicResult
        {
            SchemaVersion = 0,
            Score = -50,
            Summary = new string('z', 300),
        };
        original.Tags.Add("BAD TAG");

        UniqueMechanicResult clamped = original.Clamped();

        Assert.Equal(0, original.SchemaVersion);
        Assert.Equal(-50, original.Score);
        Assert.Single(original.Tags);
        Assert.Equal(UniqueMechanicResult.CurrentSchemaVersion, clamped.SchemaVersion);
        Assert.Equal(0, clamped.Score);
        Assert.Empty(clamped.Tags);
        Assert.Equal(UniqueMechanicResult.MaxTextLength, clamped.Summary.Length);
    }

    [Fact]
    public void RunResults_SerializeWithSchemaOne()
    {
        GravitySlingshotRun slingshot = new(seed: 8, difficulty: 2, variant: 1, 5000.0, 156.4, -1);
        UniqueMechanicResult parsed = UniqueMechanicResult.FromJson(slingshot.BuildResult().ToJson());
        Assert.Equal(UniqueMechanicKind.GravitySlingshot, parsed.Kind);
        Assert.Equal(UniqueMechanicOutcome.Success, parsed.Outcome);
        Assert.True(parsed.Score > 0);
        Assert.Contains(parsed.Rewards, reward => reward.Kind == UniqueRewardKinds.ResearchPoints);

        EchoLocationRun echo = new(seed: 9);
        echo.Ping(0, 0);
        UniqueMechanicResult echoResult = UniqueMechanicResult.FromJson(echo.BuildResult().ToJson());
        Assert.Equal(UniqueMechanicKind.EchoLocation, echoResult.Kind);
        Assert.InRange(echoResult.Steps, 0, EchoLocationRun.MaxPings);

        TradeIntuitionRun trade = new(seed: 10);
        TradeDirection direction = trade.RealizedMovePercent >= 0.0
            ? TradeDirection.Bullish
            : TradeDirection.Bearish;
        UniqueMechanicResult tradeResult = UniqueMechanicResult.FromJson(trade.Commit(direction, 2).ToJson());
        Assert.Equal(UniqueMechanicKind.TradeIntuition, tradeResult.Kind);
        Assert.InRange(tradeResult.Score, 0, UniqueMechanicResult.MaxScore);
    }

    private static UniqueMechanicResult Sample() => new()
    {
        SchemaVersion = 1,
        Kind = UniqueMechanicKind.EchoLocation,
        Seed = 42UL,
        Difficulty = 2,
        Variant = 3,
        Outcome = UniqueMechanicOutcome.Success,
        Score = 640,
        Steps = 4,
        Summary = "Эхо-карта построена.",
        Tags = new List<string> { "cavity-found", "quiet-scan" },
        Risks = new List<string> { UniqueRiskCatalog.NoiseWake },
        Rewards = new List<UniqueRewardHook>
        {
            new()
            {
                Kind = UniqueRewardKinds.ResearchPoints,
                Id = "research_points",
                Amount = 120,
                Description = "Очки исследований",
            },
            new()
            {
                Kind = UniqueRewardKinds.Blueprint,
                Id = "cave-map",
                Amount = 1,
                Description = "Эхо-карта",
            },
        },
    };
}
