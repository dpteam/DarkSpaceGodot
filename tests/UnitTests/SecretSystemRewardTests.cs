using System;
using DarkSpace.Core.Secrets;
using Xunit;

namespace DarkSpace.Tests.Unit;

/// <summary>
/// Лут, награды и последствия секретных систем: детерминированные броски, фильтр по телу,
/// достижения, правила разрушения, терраформинга и осквернения.
/// </summary>
public sealed class SecretSystemRewardTests
{
    private const ulong WorldSeed = 197_457_255UL;

    [Fact]
    public void Roll_IsDeterministic()
    {
        SecretSystemDefinition solar = SecretSystemCatalog.SolarSystem;
        SecretRewardRoll first = SecretRewardResolver.Roll(solar, 3, WorldSeed, 0);
        SecretRewardRoll second = SecretRewardResolver.Roll(solar, 3, WorldSeed, 0);

        Assert.Equal(first.RollHash, second.RollHash);
        Assert.Equal(first.Credits, second.Credits);
        Assert.Equal(first.Loot.Count, second.Loot.Count);
        for (int i = 0; i < first.Loot.Count; i++)
        {
            Assert.Equal(first.Loot[i].Id, second.Loot[i].Id);
        }
    }

    [Fact]
    public void Roll_HashChangesWithVisitAndSeed()
    {
        SecretSystemDefinition solar = SecretSystemCatalog.SolarSystem;
        Assert.NotEqual(
            SecretRewardResolver.Roll(solar, 3, WorldSeed, 0).RollHash,
            SecretRewardResolver.Roll(solar, 3, WorldSeed, 1).RollHash);
        Assert.NotEqual(
            SecretRewardResolver.Roll(solar, 3, WorldSeed, 0).RollHash,
            SecretRewardResolver.Roll(solar, 3, WorldSeed + 1UL, 0).RollHash);
    }

    [Fact]
    public void Roll_FiltersLootByBody()
    {
        SecretSystemDefinition solar = SecretSystemCatalog.SolarSystem;
        Assert.Contains(SecretRewardResolver.Roll(solar, 0, WorldSeed, 0).Loot, item => item.Id == "solar-crown");
        Assert.Contains(SecretRewardResolver.Roll(solar, 3, WorldSeed, 0).Loot, item => item.Id == "earth-seed");
        Assert.Contains(SecretRewardResolver.Roll(solar, 6, WorldSeed, 0).Loot, item => item.Id == "belt-iron");
        Assert.DoesNotContain(SecretRewardResolver.Roll(solar, 0, WorldSeed, 0).Loot, item => item.Id == "earth-seed");
    }

    [Fact]
    public void Roll_NeverExceedsPoolOrPicks()
    {
        SecretSystemDefinition solar = SecretSystemCatalog.SolarSystem;
        for (int visit = 0; visit < 20; visit++)
        {
            SecretRewardRoll roll = SecretRewardResolver.Roll(solar, 0, WorldSeed, visit);
            Assert.InRange(roll.Loot.Count, 1, SecretRewardResolver.MaxPicksPerVisit);
            Assert.All(roll.Loot, item => Assert.Equal("sun", item.SourceBodyId));
        }
    }

    [Fact]
    public void Roll_RewardsFilteredByBodyAndAchievementsCollected()
    {
        SecretSystemDefinition solar = SecretSystemCatalog.SolarSystem;
        SecretRewardRoll earth = SecretRewardResolver.Roll(solar, 3, WorldSeed, 0);
        Assert.Contains(earth.Rewards, reward => reward.Id == "solar-manifest");
        Assert.Contains(earth.Rewards, reward => reward.Id == "solar-credits");
        Assert.DoesNotContain(earth.Rewards, reward => reward.Id == "solar-humanity");
        Assert.Contains("secret-sol-manifest-destiny", earth.AchievementIds);

        SecretRewardRoll mars = SecretRewardResolver.Roll(solar, 5, WorldSeed, 0);
        Assert.Contains(mars.Rewards, reward => reward.Id == "solar-humanity");
        Assert.Contains("secret-sol-oh-humanity", mars.AchievementIds);
    }

    [Fact]
    public void Roll_CreditsIncludeLootAndRewards()
    {
        SecretSystemDefinition solar = SecretSystemCatalog.SolarSystem;
        SecretRewardRoll roll = SecretRewardResolver.Roll(solar, 3, WorldSeed, 0);
        SecretLootDefinition seed = solar.LootById("earth-seed")!;
        int expected = seed.ValueCredits * seed.MaxCount + 12_000;
        Assert.Equal(expected, roll.Credits);
        Assert.Contains("solar-system", SecretRewardResolver.FormatRoll(roll), StringComparison.Ordinal);
    }

    [Fact]
    public void Roll_OutOfRangeBodyThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SecretRewardResolver.Roll(SecretSystemCatalog.SolarSystem, 64, WorldSeed, 0));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SecretRewardResolver.Roll(SecretSystemCatalog.SolarSystem, -2, WorldSeed, 0));
        Assert.Throws<ArgumentNullException>(
            () => SecretRewardResolver.Roll(null!, 0, WorldSeed, 0));
    }

    [Fact]
    public void Destroy_EarthIsForbiddenButMarsIsAllowed()
    {
        SecretSystemDefinition solar = SecretSystemCatalog.SolarSystem;

        SecretConsequenceOutcome earth = SecretConsequenceResolver.Destroy(solar, 3);
        Assert.False(earth.Allowed);
        Assert.Empty(earth.Rules);
        Assert.Contains("запрещено", earth.Summary, StringComparison.Ordinal);

        SecretConsequenceOutcome mars = SecretConsequenceResolver.Destroy(solar, 5);
        Assert.True(mars.Allowed);
        Assert.NotEmpty(mars.Rules);
        Assert.True((mars.Kinds & SecretConsequenceKind.ReligionOutrage) != 0);
        Assert.True(mars.TotalMagnitude > 0);

        SecretConsequenceOutcome missing = SecretConsequenceResolver.Destroy(solar, 40);
        Assert.False(missing.Allowed);
        Assert.Equal("missing", missing.Body.Id);
        Assert.Contains("40", missing.Summary, StringComparison.Ordinal);
    }

    [Fact]
    public void Terraform_MarsAllowedJupiterForbidden()
    {
        SecretSystemDefinition solar = SecretSystemCatalog.SolarSystem;

        SecretConsequenceOutcome mars = SecretConsequenceResolver.Terraform(solar, 5);
        Assert.True(mars.Allowed);
        Assert.True((mars.Kinds & SecretConsequenceKind.SystemTerraformed) != 0);

        SecretConsequenceOutcome jupiter = SecretConsequenceResolver.Terraform(solar, 7);
        Assert.False(jupiter.Allowed);
        Assert.Empty(jupiter.Rules);
    }

    [Fact]
    public void Desecrate_SacredTempleHasConsequences_PlainBodyDoesNot()
    {
        SecretSystemDefinition paradise = SecretSystemCatalog.ArchitectParadise;
        SecretConsequenceOutcome temple = SecretConsequenceResolver.Desecrate(paradise, 2);
        Assert.True(temple.Allowed);
        Assert.NotEmpty(temple.Rules);
        Assert.True((temple.Kinds & SecretConsequenceKind.FactionWar) != 0);

        SecretConsequenceOutcome pluto = SecretConsequenceResolver.Desecrate(SecretSystemCatalog.SolarSystem, 11);
        Assert.True(pluto.Allowed);
        Assert.Empty(pluto.Rules);
        Assert.Equal(SecretConsequenceKind.None, pluto.Kinds);
    }

    [Fact]
    public void RollSystem_IncludesSystemWideRewardsOnly()
    {
        SecretRewardRoll roll = SecretRewardResolver.RollSystem(SecretSystemCatalog.SolarSystem, WorldSeed, 0);
        Assert.Equal(-1, roll.BodyIndex);
        Assert.Contains(roll.Rewards, reward => reward.Id == "solar-credits");
        Assert.DoesNotContain(roll.Rewards, reward => reward.Id == "solar-manifest");
    }
}
