using System;
using DarkSpace.Core.CosmicEvents;
using DarkSpace.Core.Secrets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Детерминизм секретных систем: сиды, координаты, лут и слухи не зависят от порядка вызовов,
/// часов, глобального ГПСЧ и культуры.
/// </summary>
public sealed class SecretSystemDeterminismTests
{
    [Fact]
    public void Seeds_RootIsStableAndSeedSensitive()
    {
        Assert.Equal(SecretSystemSeeds.Root(100UL), SecretSystemSeeds.Root(100UL));
        Assert.NotEqual(SecretSystemSeeds.Root(100UL), SecretSystemSeeds.Root(101UL));
        Assert.Equal("secrets", SecretSystemSeeds.DomainTag);
        Assert.True(SecretSystemSeeds.ContentVersion >= 1);
        Assert.True(SecretSystemSeeds.RulesetVersion >= 1);
    }

    [Fact]
    public void Seeds_ForDependsOnPurposeAndIndex()
    {
        ulong root = SecretSystemSeeds.Root(7UL);
        ulong first = SecretSystemSeeds.For(root, 3UL, SecretSystemSeeds.PurposeLootRoll, 0);
        Assert.Equal(first, SecretSystemSeeds.For(root, 3UL, SecretSystemSeeds.PurposeLootRoll, 0));
        Assert.NotEqual(first, SecretSystemSeeds.For(root, 3UL, SecretSystemSeeds.PurposeLootRoll, 1));
        Assert.NotEqual(first, SecretSystemSeeds.For(root, 3UL, SecretSystemSeeds.PurposeLootPick, 0));
        Assert.NotEqual(first, SecretSystemSeeds.For(root, 4UL, SecretSystemSeeds.PurposeLootRoll, 0));

        for (int i = 0; i < 500; i++)
        {
            ulong hash = SecretSystemSeeds.For(root, (ulong)i, SecretSystemSeeds.PurposeRumor, i);
            Assert.InRange(SecretSystemSeeds.Percent(hash), 0, 99);
            Assert.InRange(SecretSystemSeeds.Permille(hash), 0, 999);
        }
    }

    [Fact]
    public void Catalog_LocationsAreStableForSameWorld()
    {
        const ulong worldSeed = 197_457_255UL;
        foreach (SecretSystemDefinition definition in SecretSystemCatalog.All)
        {
            SecretSystemLocation first = definition.Location(worldSeed);
            SecretSystemLocation second = definition.Location(worldSeed);
            Assert.Equal(first.CanonicalId, second.CanonicalId);
            Assert.Equal(first.SystemNodeId, second.SystemNodeId);
            Assert.Equal(definition.SecretSlot, first.SecretSlot);
        }
    }

    [Fact]
    public void HintsAndRolls_AreStableAcrossRepeatedCalls()
    {
        const ulong worldSeed = 197_457_255UL;
        SecretSystemDefinition paradise = SecretSystemCatalog.ArchitectParadise;
        CosmicEventAddress observer = CosmicEventAddress.Body(0, 0, 1, 3, 12, 0);

        string rumorFirst = SecretHints.Rumor(paradise, worldSeed, observer, 4);
        string rumorSecond = SecretHints.Rumor(paradise, worldSeed, observer, 4);
        Assert.Equal(rumorFirst, rumorSecond);

        SecretRewardRoll rollFirst = SecretRewardResolver.Roll(paradise, 2, worldSeed, 3);
        SecretRewardRoll rollSecond = SecretRewardResolver.Roll(paradise, 2, worldSeed, 3);
        Assert.Equal(rollFirst.RollHash, rollSecond.RollHash);
        Assert.Equal(rollFirst.Credits, rollSecond.Credits);
    }

    [Fact]
    public void TextFormatting_IsCultureInvariant()
    {
        Assert.Equal("12000 кр.", SecretSystemText.FormatCredits(12_000));
        Assert.Equal("1.5 св. лет", SecretSystemText.FormatDistanceLy(1.5));
        Assert.Equal("0 св. лет", SecretSystemText.FormatDistanceLy(-5.0));
        Assert.Equal("0 св. лет", SecretSystemText.FormatDistanceLy(double.PositiveInfinity));
        Assert.Equal("1000 св. лет", SecretSystemText.FormatDistanceLy(1_000.0));
    }
}
