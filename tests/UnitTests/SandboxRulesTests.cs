using System;
using DarkSpace.Core.Sandbox;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class SandboxRulesTests
{
    [Fact]
    public void DefaultRules_AllowCoreSandboxFeaturesButNotDebugOverlays()
    {
        SandboxRules rules = SandboxRules.CreateDefault();

        Assert.True(rules.Allows(SandboxFeature.FreePurchases));
        Assert.True(rules.Allows(SandboxFeature.FreeCrafting));
        Assert.True(rules.Allows(SandboxFeature.AllRecipes));
        Assert.True(rules.Allows(SandboxFeature.AllBlueprints));
        Assert.True(rules.Allows(SandboxFeature.AllShipsAndModules));
        Assert.True(rules.Allows(SandboxFeature.AnyMission));
        Assert.True(rules.Allows(SandboxFeature.SpawnItems));
        Assert.True(rules.Allows(SandboxFeature.SpawnShips));
        Assert.True(rules.Allows(SandboxFeature.SpawnNpc));
        Assert.True(rules.Allows(SandboxFeature.Teleport));
        Assert.True(rules.Allows(SandboxFeature.FreeCredits));
        Assert.True(rules.Allows(SandboxFeature.FreeArchiCoin));
        Assert.True(rules.Allows(SandboxFeature.DisableHazards));
        Assert.True(rules.Allows(SandboxFeature.DisableWanted));
        Assert.True(rules.Allows(SandboxFeature.DisableHunger));
        Assert.True(rules.Allows(SandboxFeature.TimeAcceleration));
        Assert.False(rules.Allows(SandboxFeature.DebugOverlays));
        Assert.False(rules.Allows(SandboxFeature.None));
    }

    [Fact]
    public void EverythingPreset_AllowsAllFeaturesAndMaxLimits()
    {
        SandboxRules rules = SandboxRules.Everything;

        Assert.Equal(SandboxFeature.All, rules.Features);
        Assert.Equal(SandboxLimits.MaxCreditsPerGrant, rules.MaxCreditsPerGrant);
        Assert.Equal(SandboxLimits.MaxGrantQuantity, rules.MaxGrantQuantity);
        Assert.Equal(SandboxLimits.MaxSpawnCount, rules.MaxSpawnCount);
        Assert.Equal(SandboxLimits.MaxTimeScale, rules.MaxTimeScale);
        Assert.Empty(rules.Validate());
    }

    [Fact]
    public void NonePreset_DeniesEverything()
    {
        SandboxRules rules = SandboxRules.None;

        Assert.Equal(SandboxFeature.None, rules.Features);
        Assert.False(rules.Allows(SandboxFeature.FreePurchases));
        Assert.False(rules.AllowsAny(SandboxFeature.All));
        Assert.Empty(rules.Validate());
    }

    [Fact]
    public void Sanitized_ClampsLimitsAndDropsUnknownBits()
    {
        var raw = new SandboxRules
        {
            Features = SandboxFeature.All | (SandboxFeature)(1 << 30),
            MaxCreditsPerGrant = -5.0,
            MaxGrantQuantity = 0,
            MaxSpawnCount = 9_999,
            MaxTimeScale = double.NaN,
        };

        SandboxRules clean = raw.Sanitized();

        Assert.Equal(SandboxFeature.All, clean.Features);
        Assert.Equal(0.0, clean.MaxCreditsPerGrant);
        Assert.Equal(1, clean.MaxGrantQuantity);
        Assert.Equal(SandboxLimits.MaxSpawnCount, clean.MaxSpawnCount);
        Assert.Equal(1.0, clean.MaxTimeScale);
        Assert.Equal(-5.0, raw.MaxCreditsPerGrant);
    }

    [Fact]
    public void Validate_ReportsBrokenValues()
    {
        var raw = new SandboxRules
        {
            Features = (SandboxFeature)(1 << 30),
            MaxCreditsPerGrant = double.PositiveInfinity,
            MaxGrantQuantity = 0,
            MaxSpawnCount = 0,
            MaxTimeScale = 0.0,
        };

        var issues = raw.Validate();

        Assert.False(raw.IsValid);
        Assert.True(issues.Count >= 4);
        Assert.Contains(issues, issue => issue.Contains("флаг", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(issues, issue => issue.Contains("кредит", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(issues, issue => issue.Contains("выдачи", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(issues, issue => issue.Contains("спавна", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(issues, issue => issue.Contains("времени", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Allows_RequiresWholeMask()
    {
        var rules = new SandboxRules
        {
            Features = SandboxFeature.FreePurchases | SandboxFeature.FreeCrafting,
        };

        Assert.True(rules.Allows(SandboxFeature.FreePurchases | SandboxFeature.FreeCrafting));
        Assert.False(rules.Allows(SandboxFeature.FreePurchases | SandboxFeature.Teleport));
        Assert.True(rules.AllowsAny(SandboxFeature.Teleport | SandboxFeature.FreeCrafting));
        Assert.False(rules.AllowsAny(SandboxFeature.Teleport | SandboxFeature.DebugOverlays));
    }

    [Fact]
    public void SandboxConfig_EnabledRequiresReasonAndSanitizes()
    {
        SandboxConfig enabled = SandboxConfig.CreateEnabled(42UL);
        SandboxConfig disabled = SandboxConfig.CreateDisabled(42UL);

        Assert.True(enabled.IsEnabled);
        Assert.Contains(enabled.Validate(), issue => issue.Contains("причина", StringComparison.OrdinalIgnoreCase));
        Assert.False(disabled.IsEnabled);
        Assert.Empty(disabled.Validate());

        SandboxConfig withReason = SandboxConfig.CreateEnabled(42UL, SandboxRules.Everything, "ручная проверка QA");
        Assert.Empty(withReason.Validate());
        Assert.Equal(SandboxFeature.All, withReason.Rules.Features);
    }

    [Fact]
    public void SandboxConfig_RejectsUnknownMode()
    {
        var config = new SandboxConfig(
            (SandboxMode)99,
            SandboxRules.CreateDefault(),
            1UL,
            "проверка режима");

        Assert.Contains(config.Validate(), issue => issue.Contains("режим", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(SandboxMode.Off, config.Sanitized().Mode);
    }
}