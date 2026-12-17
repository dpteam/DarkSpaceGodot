using System;
using DarkSpace.Core.Sandbox;
using Xunit;

namespace DarkSpace.Tests.Unit;

public sealed class SandboxEconomyTests
{
    [Fact]
    public void EffectivePrice_IsZeroOnlyWithFreePurchases()
    {
        SandboxRules free = SandboxRules.CreateDefault();
        SandboxRules paid = SandboxRules.None;

        Assert.Equal(0.0, SandboxEconomy.EffectivePrice(1_500.0, free, SandboxPriceKind.Ship));
        Assert.Equal(1_500.0, SandboxEconomy.EffectivePrice(1_500.0, paid, SandboxPriceKind.Ship));
        Assert.True(SandboxEconomy.IsPurchaseFree(free, SandboxPriceKind.Technology));
        Assert.False(SandboxEconomy.IsPurchaseFree(paid, SandboxPriceKind.Technology));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SandboxEconomy.EffectivePrice(-1.0, free, SandboxPriceKind.Commodity));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SandboxEconomy.EffectivePrice(double.NaN, free, SandboxPriceKind.Commodity));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SandboxEconomy.EffectivePrice(1.0, free, (SandboxPriceKind)99));
    }

    [Fact]
    public void CraftingRecipesAndBlueprints_FollowSandboxFlags()
    {
        SandboxRules free = SandboxRules.CreateDefault();
        SandboxRules paid = SandboxRules.None;

        Assert.True(SandboxEconomy.CanCraftWithoutResources(free));
        Assert.False(SandboxEconomy.CanCraftWithoutResources(paid));
        Assert.True(SandboxEconomy.IsRecipeUnlocked(free, unlockedNormally: false));
        Assert.True(SandboxEconomy.IsBlueprintUnlocked(free, unlockedNormally: false));
        Assert.False(SandboxEconomy.IsRecipeUnlocked(paid, unlockedNormally: false));
        Assert.False(SandboxEconomy.IsBlueprintUnlocked(paid, unlockedNormally: false));
        Assert.True(SandboxEconomy.IsRecipeUnlocked(paid, unlockedNormally: true));
        Assert.True(SandboxEconomy.IsBlueprintUnlocked(paid, unlockedNormally: true));
    }

    [Fact]
    public void ContentAndMissionAvailability_FollowSandboxFlags()
    {
        SandboxRules free = SandboxRules.CreateDefault();
        SandboxRules paid = SandboxRules.None;

        Assert.True(SandboxEconomy.IsShipAvailable(free, availableNormally: false));
        Assert.True(SandboxEconomy.IsModuleAvailable(free, availableNormally: false));
        Assert.True(SandboxEconomy.IsUpgradeAvailable(free, availableNormally: false));
        Assert.True(SandboxEconomy.IsMissionAvailable(free, availableNormally: false));
        Assert.False(SandboxEconomy.IsShipAvailable(paid, availableNormally: false));
        Assert.False(SandboxEconomy.IsModuleAvailable(paid, availableNormally: false));
        Assert.False(SandboxEconomy.IsUpgradeAvailable(paid, availableNormally: false));
        Assert.False(SandboxEconomy.IsMissionAvailable(paid, availableNormally: false));
        Assert.True(SandboxEconomy.IsMissionAvailable(paid, availableNormally: true));
    }

    [Fact]
    public void HazardsWantedHungerTimeAndSpawn_FollowSandboxFlags()
    {
        SandboxRules free = SandboxRules.CreateDefault();
        SandboxRules paid = SandboxRules.None;

        Assert.False(SandboxEconomy.AreHazardsActive(free));
        Assert.False(SandboxEconomy.IsWantedActive(free));
        Assert.False(SandboxEconomy.IsHungerActive(free));
        Assert.True(SandboxEconomy.AreHazardsActive(paid));
        Assert.True(SandboxEconomy.IsWantedActive(paid));
        Assert.True(SandboxEconomy.IsHungerActive(paid));

        Assert.Equal(free.MaxTimeScale, SandboxEconomy.EffectiveTimeScale(free, 100.0));
        Assert.Equal(1.0, SandboxEconomy.EffectiveTimeScale(free, 0.5));
        Assert.Equal(1.0, SandboxEconomy.EffectiveTimeScale(paid, 100.0));

        Assert.True(SandboxEconomy.IsSpawnAllowed(free, SandboxSpawnKind.Item));
        Assert.True(SandboxEconomy.IsSpawnAllowed(free, SandboxSpawnKind.Ship));
        Assert.True(SandboxEconomy.IsSpawnAllowed(free, SandboxSpawnKind.Npc));
        Assert.False(SandboxEconomy.IsSpawnAllowed(paid, SandboxSpawnKind.Item));
        Assert.False(SandboxEconomy.IsSpawnAllowed(paid, (SandboxSpawnKind)99));
    }
}