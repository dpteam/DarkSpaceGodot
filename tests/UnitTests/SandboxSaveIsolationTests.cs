using System;
using System.IO;
using DarkSpace.Core.Sandbox;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class SandboxSaveIsolationTests
{
    private const string Session = "0123456789abcdef0123456789abcdef";
    private const string OtherSession = "fedcba9876543210fedcba9876543210";

    [Fact]
    public void SlotNames_ParseAndNormalize()
    {
        Assert.Equal("savegame-sandbox-1.json", SandboxSaveSpace.FileNameFor(1));
        Assert.Equal("ПЕСОЧНИЦА 2", SandboxSaveSpace.DisplayNameFor(2));
        Assert.True(SandboxSaveSpace.IsSandboxSlot("savegame-sandbox-3.json"));
        Assert.True(SandboxSaveSpace.IsSandboxSlot("saves/SAVEGAME-SANDBOX-2.JSON"));
        Assert.True(SandboxSaveSpace.TryParseSlot("savegame-sandbox-2.json", out int index));
        Assert.Equal(2, index);
        Assert.False(SandboxSaveSpace.TryParseSlot("savegame-sandbox-4.json", out _));
        Assert.False(SandboxSaveSpace.TryParseSlot("savegame-manual-1.json", out _));
        Assert.False(SandboxSaveSpace.TryParseSlot(null, out _));
        Assert.Equal("savegame-sandbox-1.json", SandboxSaveSpace.NormalizeSlot("savegame-sandbox-1.json"));
        Assert.Equal(string.Empty, SandboxSaveSpace.NormalizeSlot("savegame-quick.json"));
        Assert.Throws<ArgumentOutOfRangeException>(() => SandboxSaveSpace.FileNameFor(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => SandboxSaveSpace.DisplayNameFor(4));
    }

    [Fact]
    public void SaveFlags_NormalizeAndValidate()
    {
        SandboxSaveFlag normal = SandboxSaveFlag.Normal(42UL);
        SandboxSaveFlag sandbox = SandboxSaveFlag.Sandbox(Session, 42UL, -5L);
        SandboxSaveFlag broken = SandboxSaveFlag.Sandbox(string.Empty, 42UL, 1L);

        normal.Normalize();
        sandbox.Normalize();
        broken.Normalize();

        Assert.False(normal.IsSandbox);
        Assert.Empty(normal.SessionId);
        Assert.Empty(normal.Space);
        Assert.Empty(normal.Validate());
        Assert.True(sandbox.IsSandbox);
        Assert.Equal(Session, sandbox.SessionId);
        Assert.Equal(SandboxSaveSpace.Namespace, sandbox.Space);
        Assert.Equal(0L, sandbox.ActivatedAtSecond);
        Assert.Empty(sandbox.Validate());
        Assert.NotEmpty(broken.Validate());
    }

    [Fact]
    public void SaveFlagJson_RoundTripsAndRejectsBrokenData()
    {
        SandboxSaveFlag flag = SandboxSaveFlag.Sandbox(Session, 42UL, 10L);
        string json = SandboxSaveFlag.ToJson(flag);
        SandboxSaveFlag restored = SandboxSaveFlag.FromJson(json);

        Assert.Equal(json, SandboxSaveFlag.ToJson(restored));
        Assert.True(restored.IsSandbox);
        Assert.Equal(42UL, restored.WorldSeed);
        Assert.Equal(10L, restored.ActivatedAtSecond);

        Assert.Throws<ArgumentNullException>(() => SandboxSaveFlag.FromJson(null!));
        Assert.Throws<InvalidDataException>(() => SandboxSaveFlag.FromJson(string.Empty));
        Assert.Throws<InvalidDataException>(() => SandboxSaveFlag.FromJson("{"));
        string future = json.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 2", StringComparison.Ordinal);
        Assert.Throws<InvalidDataException>(() => SandboxSaveFlag.FromJson(future));
        Assert.False(SandboxSaveFlag.TryFromJson(null, out _));
        Assert.False(SandboxSaveFlag.TryFromJson(future, out _));
    }

    [Fact]
    public void ProgressIsolation_SandboxCountsNothingAndNormalCountsAll()
    {
        SandboxProgressIsolation sandbox = SandboxProgressIsolation.Sandbox;
        SandboxProgressIsolation normal = SandboxProgressIsolation.Normal;

        foreach (SandboxProgressKind kind in Enum.GetValues<SandboxProgressKind>())
        {
            Assert.False(sandbox.Counts(kind), kind.ToString());
            Assert.True(normal.Counts(kind), kind.ToString());
            Assert.Contains("не учитывается", sandbox.Describe(kind), StringComparison.Ordinal);
            Assert.Equal("учитывается", normal.Describe(kind));
        }

        Assert.True(sandbox.IsFullyIsolated);
        Assert.False(normal.IsFullyIsolated);
        Assert.True(sandbox.Clone().IsFullyIsolated);
    }

    [Fact]
    public void Compatibility_NormalSavesLoadInNormalMode()
    {
        SandboxSaveCompatibilityDecision missing = SandboxSaveRules.Evaluate(null, SandboxMode.Off, 7UL);
        SandboxSaveCompatibilityDecision normal = SandboxSaveRules.Evaluate(
            SandboxSaveFlag.Normal(7UL),
            SandboxMode.Off,
            7UL);

        Assert.True(missing.CanLoad);
        Assert.False(missing.RequiresSeparateSlot);
        Assert.Equal(SandboxSaveCompatibilityStatus.BothNormal, missing.Status);
        Assert.True(normal.CanLoad);
        Assert.Equal(SandboxSaveCompatibilityStatus.BothNormal, normal.Status);
    }

    [Fact]
    public void Compatibility_NormalSaveCannotOpenInSandbox()
    {
        SandboxSaveCompatibilityDecision missingFlag = SandboxSaveRules.Evaluate(null, SandboxMode.On, 7UL);
        SandboxSaveCompatibilityDecision normalFlag = SandboxSaveRules.Evaluate(
            SandboxSaveFlag.Normal(7UL),
            SandboxMode.On,
            7UL);

        Assert.False(missingFlag.CanLoad);
        Assert.True(missingFlag.RequiresSeparateSlot);
        Assert.Equal(SandboxSaveCompatibilityStatus.NormalToSandboxForbidden, missingFlag.Status);
        Assert.False(normalFlag.CanLoad);
        Assert.Contains("отдельный песочный слот", normalFlag.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Compatibility_SandboxSaveCannotOpenInNormalMode()
    {
        SandboxSaveFlag sandbox = SandboxSaveFlag.Sandbox(Session, 7UL, 10L);

        SandboxSaveCompatibilityDecision decision = SandboxSaveRules.Evaluate(sandbox, SandboxMode.Off, 7UL);

        Assert.False(decision.CanLoad);
        Assert.True(decision.RequiresSeparateSlot);
        Assert.Equal(SandboxSaveCompatibilityStatus.SandboxToNormalForbidden, decision.Status);
        Assert.Contains("изолирован", decision.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Compatibility_SandboxWorldAndSessionRules()
    {
        SandboxSaveFlag sandbox = SandboxSaveFlag.Sandbox(Session, 7UL, 10L);

        SandboxSaveCompatibilityDecision world = SandboxSaveRules.Evaluate(sandbox, SandboxMode.On, 8UL);
        SandboxSaveCompatibilityDecision other = SandboxSaveRules.Evaluate(
            sandbox,
            SandboxMode.On,
            7UL,
            OtherSession);
        SandboxSaveCompatibilityDecision same = SandboxSaveRules.Evaluate(
            sandbox,
            SandboxMode.On,
            7UL,
            Session);
        SandboxSaveCompatibilityDecision invalid = SandboxSaveRules.Evaluate(
            sandbox,
            (SandboxMode)99,
            7UL);

        Assert.False(world.CanLoad);
        Assert.Equal(SandboxSaveCompatibilityStatus.WorldSeedMismatch, world.Status);
        Assert.True(other.CanLoad);
        Assert.False(other.RequiresSeparateSlot);
        Assert.Equal(SandboxSaveCompatibilityStatus.SandboxSessionChanged, other.Status);
        Assert.True(same.CanLoad);
        Assert.Equal(SandboxSaveCompatibilityStatus.BothSandbox, same.Status);
        Assert.False(invalid.CanLoad);
        Assert.Equal(SandboxSaveCompatibilityStatus.Unknown, invalid.Status);
    }
}